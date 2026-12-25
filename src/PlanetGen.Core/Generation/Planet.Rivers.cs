using PlanetGen.Core.Geometry;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

/// <summary>
/// One drawable river: triangle-centre points from source to mouth, with a 0..1 strength for each
/// point (larger where more discharge has accumulated).
/// </summary>
public sealed record RiverPolyline(Vec3[] Points, double[] Strength);

/// <summary>A lake on the course of a river, or the tarn it rises from.</summary>
/// <param name="Triangle">The mesh triangle it lies in.</param>
/// <param name="Position">Its middle.</param>
/// <param name="RadiusKm">Rough size; the shoreline is anything but a circle.</param>
/// <param name="IsSource">True for a mountain tarn with nothing flowing in.</param>
public sealed record Lake(int Triangle, Vec3 Position, double RadiusKm, bool IsSource);

public sealed partial class Planet
{
    /// <summary>
    /// Rivers run along Voronoi cell edges, i.e. from one Delaunay triangle centre to the next.
    ///
    /// Drainage is assigned by flooding outward from the ocean in order of increasing elevation.
    /// Because every land triangle is first reached from something lower than itself, the result
    /// is a spanning forest rooted in the sea with no local minima to trap water -- no separate
    /// depression-filling pass is needed.
    ///
    /// Drainage covers all land, but a river is only what flows down from a spring in high ground.
    /// Drawing every channel with enough rain behind it put sources on beaches.
    /// </summary>
    private void AssignRivers()
    {
        var mesh = Mesh;
        int numTriangles = mesh.TriangleCount;

        // Triangle elevation is the mean of its three regions.
        TriangleElevation = new double[numTriangles];
        var triangleMoisture = new double[numTriangles];
        for (int t = 0; t < numTriangles; t++)
        {
            int a = mesh.Triangles[3 * t], b = mesh.Triangles[3 * t + 1], c = mesh.Triangles[3 * t + 2];
            TriangleElevation[t] = (RegionElevation[a] + RegionElevation[b] + RegionElevation[c]) / 3.0;
            triangleMoisture[t] = (RegionMoisture[a] + RegionMoisture[b] + RegionMoisture[c]) / 3.0;
        }

        TriangleDownflowSide = new int[numTriangles];
        Array.Fill(TriangleDownflowSide, -999);

        // Level the water would stand at: its own ground, or the lip it has to spill over.
        var waterLevel = (double[])TriangleElevation.Clone();

        var queue = new PriorityQueue<int, double>();
        var order = new List<int>(numTriangles);

        int seeded = 0;
        for (int t = 0; t < numTriangles; t++)
        {
            if (TriangleElevation[t] < 0)
            {
                TriangleDownflowSide[t] = -1; // the sea is where water stops
                queue.Enqueue(t, TriangleElevation[t]);
                seeded++;
            }
        }

        if (seeded == 0)
        {
            // A planet with no ocean still needs a sink: use the lowest triangle.
            int lowest = 0;
            for (int t = 1; t < numTriangles; t++)
                if (TriangleElevation[t] < TriangleElevation[lowest]) lowest = t;
            TriangleDownflowSide[lowest] = -1;
            queue.Enqueue(lowest, TriangleElevation[lowest]);
        }

        while (queue.TryDequeue(out int current, out _))
        {
            order.Add(current);
            for (int j = 0; j < 3; j++)
            {
                int s = 3 * current + j;
                int neighbor = mesh.SideOuterTriangle(s);
                if (TriangleDownflowSide[neighbor] != -999) continue;
                // The side leading from the neighbour back to us is our opposite half-edge.
                TriangleDownflowSide[neighbor] = mesh.SideOppositeSide(s);
                waterLevel[neighbor] = Math.Max(TriangleElevation[neighbor], waterLevel[current]);
                queue.Enqueue(neighbor, TriangleElevation[neighbor]);
            }
        }

        TriangleOrder = order.ToArray();

        // Accumulate discharge upstream-to-downstream by walking the visit order backwards.
        TriangleFlow = new double[numTriangles];
        SideFlow = new double[mesh.SideCount];

        for (int t = 0; t < numTriangles; t++)
            TriangleFlow[t] = TriangleElevation[t] >= 0 ? Options.RiverFlowFactor * triangleMoisture[t] : 0;

        TriangleIsRiver = new bool[numTriangles];
        RiverSources = FindSprings(triangleMoisture);
        foreach (int spring in RiverSources)
        {
            // Snowmelt: a mountain sheds more water than falls on it in the wet season alone, and
            // it is what makes a stream worth drawing from its very first reach.
            TriangleFlow[spring] += Options.RiverFlowFactor;
            for (int t = spring; TriangleDownflowSide[t] >= 0 && !TriangleIsRiver[t];
                 t = mesh.SideOuterTriangle(TriangleDownflowSide[t])) TriangleIsRiver[t] = true;
        }

        for (int i = TriangleOrder.Length - 1; i >= 0; i--)
        {
            int tributary = TriangleOrder[i];
            int flowSide = TriangleDownflowSide[tributary];
            if (flowSide < 0) continue;

            int trunk = mesh.SideOuterTriangle(flowSide);
            TriangleFlow[trunk] += TriangleFlow[tributary];
            SideFlow[flowSide] += TriangleFlow[tributary];
        }

        double max = 0;
        for (int s = 0; s < SideFlow.Length; s++)
            if (SideFlow[s] > max) max = SideFlow[s];
        MaxSideFlow = max;

        Lakes = FindLakes(waterLevel);
    }

    /// <summary>
    /// Where rivers rise: high ground, best first and spaced apart. A drainage basin without any
    /// mountains still gets one spring, in its highest hills, if enough rain falls on it.
    /// </summary>
    private int[] FindSprings(double[] moisture)
    {
        var mesh = Mesh;
        int n = mesh.TriangleCount;
        var land = new List<double>();
        for (int t = 0; t < n; t++) if (TriangleElevation[t] >= 0) land.Add(TriangleElevation[t]);
        if (land.Count == 0) return Array.Empty<int>();
        land.Sort();
        double mountain = land[(int)(land.Count * 0.74)], hill = land[(int)(land.Count * 0.40)];

        // Basins, by the triangle where each reaches the sea. Downstream comes first in the order,
        // so every triangle's outlet is known before it is asked for.
        var outlet = new int[n];
        var rain = new double[n];
        var summit = new int[n];
        foreach (int t in TriangleOrder)
        {
            int side = TriangleDownflowSide[t];
            int down = side >= 0 ? mesh.SideOuterTriangle(side) : -1;
            outlet[t] = down >= 0 && TriangleElevation[down] >= 0 ? outlet[down] : t;
            if (TriangleElevation[t] < 0) continue;
            int o = outlet[t];
            if (rain[o] == 0) summit[o] = t;
            rain[o] += moisture[t];
            if (CanRise(t) && (TriangleElevation[t] > TriangleElevation[summit[o]] || !CanRise(summit[o]))) summit[o] = t;
        }

        bool CanRise(int t)
        {
            // Not under an ice sheet, and not in a desert where nothing falls.
            if (moisture[t] < 0.10) return false;
            for (int j = 0; j < 3; j++)
                if (RegionTemperature[mesh.Triangles[3 * t + j]] < Biomes.IceTemperature) return false;
            return true;
        }

        var candidates = new List<(int Triangle, double Score)>();
        for (int t = 0; t < n; t++)
            if (TriangleElevation[t] >= mountain && CanRise(t))
                candidates.Add((t, TriangleElevation[t] + 0.35 * moisture[t]));
        candidates.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.Triangle.CompareTo(b.Triangle));

        var springs = new List<int>();
        var served = new bool[n];
        var crowded = new HashSet<int>();
        foreach (var (t, _) in candidates)
        {
            if (crowded.Contains(t)) continue;
            springs.Add(t);
            served[outlet[t]] = true;
            // Two triangles out in every direction is about a hundred kilometres on the default mesh.
            var ring = new List<int> { t };
            crowded.Add(t);
            for (int step = 0; step < 3; step++)
            {
                var next = new List<int>();
                foreach (int c in ring)
                    for (int j = 0; j < 3; j++)
                    {
                        int nb = mesh.SideOuterTriangle(3 * c + j);
                        if (crowded.Add(nb)) next.Add(nb);
                    }
                ring = next;
            }
        }
        for (int t = 0; t < n; t++)
        {
            if (outlet[t] != t || TriangleElevation[t] < 0 || served[t] || rain[t] < 4) continue;
            if (CanRise(summit[t]) && TriangleElevation[summit[t]] >= hill) springs.Add(summit[t]);
        }
        return springs.ToArray();
    }

    /// <summary>
    /// Lakes form where a river has to fill a hollow before it can go on. Some of its springs are
    /// tarns as well.
    /// </summary>
    private Lake[] FindLakes(double[] waterLevel)
    {
        var mesh = Mesh;
        var rng = new Rng(Options.Seed * 6151 + 29);
        double cellKm = Math.Sqrt(4 * Math.PI / mesh.RegionCount) * 6371.0;
        var lakes = new List<Lake>();
        var spring = new HashSet<int>(RiverSources);
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            double chance = rng.NextDouble(), size = rng.NextDouble();
            if (!TriangleIsRiver[t] || TriangleElevation[t] < 0) continue;
            double fill = waterLevel[t] - TriangleElevation[t];
            bool rises = spring.Contains(t);
            double radius;
            if (fill > 1e-4) radius = 2.0 + 0.16 * cellKm * Math.Min(1, Math.Sqrt(fill / 0.03)) * (0.5 + size);
            else if (rises && chance < 0.45) radius = 0.25 + 0.6 * size;
            else if (chance < 0.05) radius = 1.0 + 3.5 * size * size;
            else continue;
            lakes.Add(new Lake(t, mesh.TriangleXyz[t], radius, rises && fill <= 1e-4));
        }
        return lakes.ToArray();
    }

    /// <summary>
    /// Chains the per-side river segments into connected source-to-mouth polylines. Renderers can
    /// then smooth and subdivide whole rivers instead of drawing disjoint mesh edges, which is
    /// what makes rivers read as rivers when zoomed in.
    /// </summary>
    public List<RiverPolyline> BuildRiverPolylines(double threshold)
    {
        var mesh = Mesh;
        int numTriangles = mesh.TriangleCount;
        var drawn = new bool[numTriangles];
        var strength = new double[numTriangles];

        foreach ((int side, double s) in Rivers(threshold))
        {
            int t = SphereMesh.SideInnerTriangle(side);
            drawn[t] = true;
            strength[t] = s;
        }

        // Drainage is a forest, so walking downstream from every source visits each reach once.
        var inflow = new int[numTriangles];
        for (int t = 0; t < numTriangles; t++)
            if (drawn[t]) inflow[mesh.SideOuterTriangle(TriangleDownflowSide[t])]++;

        var consumed = new bool[numTriangles];
        var result = new List<RiverPolyline>();

        void Walk(int start)
        {
            var points = new List<Vec3> { mesh.TriangleXyz[start] };
            var str = new List<double> { strength[start] };
            int current = start;
            while (drawn[current] && !consumed[current])
            {
                consumed[current] = true;
                double s = strength[current];
                current = mesh.SideOuterTriangle(TriangleDownflowSide[current]);
                points.Add(mesh.TriangleXyz[current]);
                // A tributary ending at a bigger river inherits the larger strength at the junction.
                str.Add(drawn[current] ? Math.Max(s, strength[current]) : s);
            }
            if (points.Count >= 2) result.Add(new RiverPolyline(points.ToArray(), str.ToArray()));
        }

        for (int t = 0; t < numTriangles; t++) if (drawn[t] && inflow[t] == 0) Walk(t);
        // Reaches fed only by below-threshold flow have no source above; start chains there too.
        for (int t = 0; t < numTriangles; t++) if (drawn[t] && !consumed[t]) Walk(t);
        return result;
    }

    /// <summary>Enumerates the river segments worth drawing, with a 0..1 magnitude for line width.</summary>
    public IEnumerable<(int side, double strength)> Rivers(double threshold)
    {
        if (MaxSideFlow <= 0) yield break;
        for (int s = 0; s < SideFlow.Length; s++)
        {
            double flow = SideFlow[s];
            if (flow < threshold || !TriangleIsRiver[s / 3]) continue;

            // A river runs along the Voronoi edge between two regions, so both of them have to be
            // land. Testing the triangle's mean elevation instead lets rivers stray out to sea on
            // coarse meshes, where one land region can outvote two ocean ones.
            int a = Mesh.SideBeginRegion(s), b = Mesh.SideEndRegion(s);
            if (RegionElevation[a] < 0 || RegionElevation[b] < 0) continue;

            // Permanently frozen ground carries ice sheets, not rivers.
            if (RegionTemperature[a] < Biomes.IceTemperature ||
                RegionTemperature[b] < Biomes.IceTemperature) continue;

            yield return (s, Math.Sqrt(flow / MaxSideFlow));
        }
    }
}
