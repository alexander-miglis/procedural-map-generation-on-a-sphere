using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

public sealed partial class Planet
{
    /// <summary>
    /// Elevation comes from plate tectonics, not from noise. Plate boundaries are classified into
    /// mountain / coastline / ocean-trench seeds depending on whether the two plates are colliding
    /// or rifting and whether they carry continental or oceanic crust. Elevation everywhere else is
    /// interpolated from the graph distance to those three seed sets, then perturbed with fractal
    /// noise so the interiors are not featureless.
    /// </summary>
    private void AssignElevation()
    {
        int n = Mesh.RegionCount;

        FindCollisions(out var mountains, out var coastlines, out var oceans);

        // Every plate interior needs something to interpolate towards, so seed the plate roots too.
        for (int p = 0; p < PlateRootRegion.Length; p++)
        {
            int root = PlateRootRegion[p];
            if (PlateIsOceanic[p]) oceans.Add(root); else coastlines.Add(root);
        }

        // Flat lookups rather than hash sets: these are probed once per neighbour of every region
        // in each of the three flood fills, which is the bulk of this stage's work.
        var isMountain = Mark(n, mountains);
        var isCoastline = Mark(n, coastlines);
        var isOcean = Mark(n, oceans);

        // Three distance fields, each blocked by one of the other seed sets so the fields do not
        // leak past a boundary they should respect.
        double[] toMountain = DistanceField(mountains, isOcean, new Rng(Options.Seed ^ 0x111));
        double[] toOcean = DistanceField(oceans, isCoastline, new Rng(Options.Seed ^ 0x222));
        double[] toCoast = DistanceField(coastlines, isMountain, new Rng(Options.Seed ^ 0x333));

        var noise = new SimplexNoise3D(Options.Seed ^ 0x4D015E);

        var elevation = new double[n];
        RegionElevation = elevation;
        const double eps = 1e-7;

        double amplitude = Options.NoiseAmplitude;
        int octaves = Options.NoiseOctaves;
        double frequency = Options.NoiseFrequency;
        double lacunarity = Options.NoiseLacunarity;
        double gain = Options.NoiseGain;
        double seaLevel = Options.SeaLevel;
        double contrast = Math.Max(0.05, Options.ElevationContrast);

        Work.ForRanges(n, (from, to) =>
        {
            for (int r = from; r < to; r++)
            {
                double a = toMountain[r] + eps;
                double b = toOcean[r] + eps;
                double c = toCoast[r] + eps;

                double e;
                if (double.IsInfinity(a) && double.IsInfinity(b)) e = 0.1;
                else e = (1 / a - 1 / b) / (1 / a + 1 / b + 1 / c);

                if (amplitude > 0)
                    e += amplitude * noise.Fbm(Mesh.RegionXyz[r], octaves, frequency, lacunarity, gain);

                e -= seaLevel;
                e = Math.Sign(e) * Math.Pow(Math.Min(1.0, Math.Abs(e)), contrast);

                elevation[r] = Math.Clamp(e, -1.0, 1.0);
            }
        });
    }

    private static bool[] Mark(int count, List<int> members)
    {
        var flags = new bool[count];
        foreach (int r in members) flags[r] = true;
        return flags;
    }

    /// <summary>
    /// Walks every region that touches a different plate and measures how fast the two plates are
    /// closing. The sign of that convergence plus the crust types decide what the boundary becomes.
    /// </summary>
    private void FindCollisions(out List<int> mountains, out List<int> coastlines, out List<int> oceans)
    {
        int n = Mesh.RegionCount;
        mountains = new List<int>();
        coastlines = new List<int>();
        oceans = new List<int>();

        RegionIsPlateBoundary = new bool[n];
        RegionCompression = new double[n];

        const double dt = 1e-2;

        for (int r = 0; r < n; r++)
        {
            int plate = RegionPlate[r];
            Vec3 p = Mesh.RegionXyz[r];
            Vec3 v = PlateVelocity(r);

            double bestConvergence = double.NegativeInfinity;
            int bestNeighbor = -1;

            foreach (int nb in Mesh.NeighborsOf(r))
            {
                if (RegionPlate[nb] == plate) continue;

                Vec3 q = Mesh.RegionXyz[nb];
                Vec3 vq = PlateVelocity(nb);

                double before = (q - p).Length;
                double after = ((q + vq * dt) - (p + v * dt)).Length;
                double convergence = (before - after) / dt;

                if (convergence > bestConvergence)
                {
                    bestConvergence = convergence;
                    bestNeighbor = nb;
                }
            }

            if (bestNeighbor < 0) continue;

            RegionIsPlateBoundary[r] = true;
            RegionCompression[r] = bestConvergence;

            bool collided = bestConvergence > Options.CollisionThreshold;
            bool thisOceanic = PlateIsOceanic[plate];
            bool otherOceanic = PlateIsOceanic[RegionPlate[bestNeighbor]];

            if (thisOceanic && otherOceanic)
            {
                // Ocean meets ocean: collision throws up an island arc, rifting deepens the basin.
                (collided ? coastlines : oceans).Add(r);
            }
            else if (!thisOceanic && !otherOceanic)
            {
                // Continent meets continent: collision builds mountains, rifting does little.
                if (collided) mountains.Add(r);
            }
            else
            {
                // Subduction: collision builds a coastal range, rifting leaves a passive margin.
                (collided ? mountains : coastlines).Add(r);
            }
        }
    }
}
