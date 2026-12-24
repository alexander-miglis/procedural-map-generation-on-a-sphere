using System.Diagnostics;
using PlanetGen.Core.Geometry;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

/// <summary>
/// A generated planet: the spherical dual mesh plus every per-region and per-triangle field
/// produced by the generation pipeline.
///
/// The pipeline follows Amit Patel's "Procedural map generation on a sphere"
/// (https://www.redblobgames.com/x/1843-planet-generation/):
///   1. spread points evenly over a sphere
///   2. Delaunay-triangulate them (via stereographic projection) and take the Voronoi dual
///   3. grow tectonic plates, drift them, and derive elevation from plate collisions
///   4. blow moisture around with wind and rain it out over rising terrain
///   5. route rivers downhill across the triangle mesh
///   6. classify biomes from elevation, temperature and rainfall
/// </summary>
public sealed partial class Planet
{
    public required PlanetOptions Options { get; init; }
    public required SphereMesh Mesh { get; init; }

    // ---- tectonics ----
    /// <summary>Plate index (0..PlateCount-1) for every region.</summary>
    public int[] RegionPlate { get; private set; } = Array.Empty<int>();
    /// <summary>Seed region of every plate.</summary>
    public int[] PlateRootRegion { get; private set; } = Array.Empty<int>();
    /// <summary>Whether each plate is oceanic crust.</summary>
    public bool[] PlateIsOceanic { get; private set; } = Array.Empty<bool>();
    /// <summary>Rotation axis of every plate; drift velocity at p is axis x p.</summary>
    public Vec3[] PlateAxis { get; private set; } = Array.Empty<Vec3>();
    /// <summary>True for regions that touch a different plate.</summary>
    public bool[] RegionIsPlateBoundary { get; private set; } = Array.Empty<bool>();
    /// <summary>Convergence rate at plate boundaries: positive = colliding, negative = rifting.</summary>
    public double[] RegionCompression { get; private set; } = Array.Empty<double>();

    // ---- surface fields ----
    /// <summary>Signed elevation, roughly -1..1. Negative is ocean.</summary>
    public double[] RegionElevation { get; private set; } = Array.Empty<double>();
    /// <summary>Rainfall, 0..1.</summary>
    public double[] RegionMoisture { get; private set; } = Array.Empty<double>();
    /// <summary>Surface temperature, 0..1.</summary>
    public double[] RegionTemperature { get; private set; } = Array.Empty<double>();
    public Biome[] RegionBiome { get; private set; } = Array.Empty<Biome>();
    /// <summary>Tangential elevation gradient per region, used for hill shading.</summary>
    public Vec3[] RegionGradient { get; private set; } = Array.Empty<Vec3>();
    /// <summary>Unit wind direction per region (tangent to the sphere).</summary>
    public Vec3[] RegionWind { get; private set; } = Array.Empty<Vec3>();

    // ---- hydrology (on the triangle mesh) ----
    public double[] TriangleElevation { get; private set; } = Array.Empty<double>();
    /// <summary>Side each triangle drains through, or -1 for a sink / ocean.</summary>
    public int[] TriangleDownflowSide { get; private set; } = Array.Empty<int>();
    /// <summary>Triangles in drainage order (downstream first).</summary>
    public int[] TriangleOrder { get; private set; } = Array.Empty<int>();
    public double[] TriangleFlow { get; private set; } = Array.Empty<double>();
    /// <summary>Accumulated discharge along each side. Rivers are drawn from this.</summary>
    public double[] SideFlow { get; private set; } = Array.Empty<double>();
    public double MaxSideFlow { get; private set; }
    /// <summary>Triangles where rivers rise, all in high ground.</summary>
    public int[] RiverSources { get; private set; } = Array.Empty<int>();
    /// <summary>True for every triangle a river passes through on its way from a source to the sea.</summary>
    public bool[] TriangleIsRiver { get; private set; } = Array.Empty<bool>();
    /// <summary>Lakes along the rivers.</summary>
    public Lake[] Lakes { get; private set; } = Array.Empty<Lake>();

    // ---- statistics ----
    public double LandFraction { get; private set; }
    public double MinElevation { get; private set; }
    public double MaxElevation { get; private set; }
    public TimeSpan GenerationTime { get; private set; }

    /// <summary>Wall-clock cost of each pipeline stage, in order. Useful for profiling.</summary>
    public IReadOnlyList<(string Stage, TimeSpan Elapsed)> StageTimings => _stageTimings;
    private readonly List<(string Stage, TimeSpan Elapsed)> _stageTimings = new();

    public int RegionCount => Mesh.RegionCount;

    public static Planet Generate(PlanetOptions options, Action<string>? progress = null)
    {
        var total = Stopwatch.StartNew();
        var stage = new Stopwatch();
        List<(string, TimeSpan)> timings = new();

        T Time<T>(string name, Func<T> work)
        {
            progress?.Invoke(name);
            stage.Restart();
            T result = work();
            timings.Add((name, stage.Elapsed));
            return result;
        }

        var mesh = Time("Sphere mesh", () => SphereMesh.Build(options.PointCount, options.Jitter, options.Seed));
        var planet = new Planet { Options = options, Mesh = mesh };

        void Step(string name, Action work) => Time<object?>(name, () => { work(); return null; });

        Step("Tectonic plates", planet.AssignPlates);
        Step("Elevation", planet.AssignElevation);
        Step("Temperature", planet.AssignTemperature);
        Step("Moisture", planet.AssignMoisture);
        Step("Rivers", planet.AssignRivers);
        Step("Volcanoes and islands", planet.PlaceLandmarks);
        Step("Biomes", planet.AssignBiomes);
        Step("Shading gradients", planet.ComputeGradients);

        planet.ComputeStatistics();
        planet._stageTimings.AddRange(timings);
        planet.GenerationTime = total.Elapsed;

        progress?.Invoke($"Done in {planet.GenerationTime.TotalMilliseconds:0} ms");
        return planet;
    }

    private void AssignBiomes()
    {
        int n = Mesh.RegionCount;
        RegionBiome = new Biome[n];
        for (int r = 0; r < n; r++)
            RegionBiome[r] = Biomes.Classify(RegionElevation[r], RegionMoisture[r], RegionTemperature[r]);
    }

    /// <summary>
    /// Tangential elevation gradient per region, averaged over neighbours. The renderer turns this
    /// into a shading normal.
    /// </summary>
    private void ComputeGradients()
    {
        int n = Mesh.RegionCount;
        var gradient = new Vec3[n];
        RegionGradient = gradient;

        Work.ForRanges(n, (from, to) =>
        {
            for (int r = from; r < to; r++)
            {
                Vec3 p = Mesh.RegionXyz[r];
                var neighbors = Mesh.NeighborsOf(r);
                Vec3 g = Vec3.Zero;
                foreach (int nb in neighbors)
                {
                    Vec3 d = (Mesh.RegionXyz[nb] - p).TangentTo(p);
                    double len = d.Length;
                    if (len < 1e-9) continue;
                    g += (d / len) * ((RegionElevation[nb] - RegionElevation[r]) / len);
                }
                gradient[r] = neighbors.Length > 0 ? g / neighbors.Length : Vec3.Zero;
            }
        });
    }

    private void ComputeStatistics()
    {
        int land = 0;
        double min = double.MaxValue, max = double.MinValue;
        for (int r = 0; r < RegionElevation.Length; r++)
        {
            double e = RegionElevation[r];
            if (e >= 0) land++;
            if (e < min) min = e;
            if (e > max) max = e;
        }
        LandFraction = RegionElevation.Length > 0 ? (double)land / RegionElevation.Length : 0;
        MinElevation = min;
        MaxElevation = max;
    }

    /// <summary>
    /// Breadth-first distance field over regions, expanded in randomised order so the resulting
    /// coastlines look organic instead of hexagonally regular.
    /// </summary>
    internal double[] DistanceField(IEnumerable<int> seeds, bool[]? blocked, Rng rng)
    {
        int n = Mesh.RegionCount;
        var distance = new double[n];
        Array.Fill(distance, double.PositiveInfinity);

        var queue = new List<int>(n);
        foreach (int r in seeds)
        {
            if (distance[r] != double.PositiveInfinity) continue;
            distance[r] = 0;
            queue.Add(r);
        }

        for (int head = 0; head < queue.Count; head++)
        {
            // Swap in a random element from the remaining frontier -- a randomised BFS.
            int pos = head + rng.NextInt(queue.Count - head);
            (queue[head], queue[pos]) = (queue[pos], queue[head]);
            int current = queue[head];

            foreach (int nb in Mesh.NeighborsOf(current))
            {
                if (distance[nb] != double.PositiveInfinity) continue;
                if (blocked != null && blocked[nb]) continue;
                distance[nb] = distance[current] + 1;
                queue.Add(nb);
            }
        }

        return distance;
    }
}
