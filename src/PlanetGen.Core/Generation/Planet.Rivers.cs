using PlanetGen.Core.Geometry;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

/// <summary>
/// One drawable river: triangle-centre points from source to mouth, with a 0..1 strength for each
/// point (larger where more discharge has accumulated).
/// </summary>
public sealed record RiverPolyline(Vec3[] Points, double[] Strength);

public sealed partial class Planet
{
    /// <summary>
    /// Rivers run along Voronoi cell edges, i.e. from one Delaunay triangle centre to the next.
    ///
    /// Drainage is assigned by flooding outward from the ocean in order of increasing elevation.
    /// Because every land triangle is first reached from something lower than itself, the result
    /// is a spanning forest rooted in the sea with no local minima to trap water -- no separate
    /// depression-filling pass is needed.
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
                queue.Enqueue(neighbor, TriangleElevation[neighbor]);
            }
        }

        TriangleOrder = order.ToArray();

        // Accumulate discharge upstream-to-downstream by walking the visit order backwards.
        TriangleFlow = new double[numTriangles];
        SideFlow = new double[mesh.SideCount];

        for (int t = 0; t < numTriangles; t++)
            TriangleFlow[t] = TriangleElevation[t] >= 0 ? Options.RiverFlowFactor * triangleMoisture[t] : 0;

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
            if (flow < threshold) continue;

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
