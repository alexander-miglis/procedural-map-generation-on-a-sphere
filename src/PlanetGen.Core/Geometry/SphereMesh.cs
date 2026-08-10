using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Geometry;

/// <summary>
/// A Delaunay/Voronoi dual mesh wrapped onto a sphere.
///
/// Terminology follows Red Blob Games' dual-mesh library:
///   region (r)   -- an input point; the seed of a Voronoi cell, i.e. one "tile" of the map
///   triangle (t) -- a Delaunay triangle; its centre is a Voronoi cell corner
///   side (s)     -- a half-edge of a Delaunay triangle; sides 3t, 3t+1, 3t+2 belong to triangle t
///
/// Every side has exactly one opposite side (the mesh is closed), so all circulations terminate.
/// </summary>
public sealed class SphereMesh
{
    /// <summary>Unit-sphere position of every region.</summary>
    public Vec3[] RegionXyz { get; }

    /// <summary>Region index for every side; sides 3t..3t+2 form triangle t.</summary>
    public int[] Triangles { get; }

    /// <summary>Opposite side for every side. Never -1: the mesh is closed.</summary>
    public int[] Halfedges { get; }

    /// <summary>Unit-sphere position of every triangle centre (a Voronoi corner).</summary>
    public Vec3[] TriangleXyz { get; }

    /// <summary>One outgoing side per region (a side <c>s</c> with <c>Triangles[s] == r</c>).</summary>
    public int[] RegionInSide { get; }

    /// <summary>CSR offsets into <see cref="RegionNeighbors"/> / <see cref="RegionTriangles"/>.</summary>
    public int[] RegionOffset { get; }

    /// <summary>Neighbouring regions of every region, in rotational order.</summary>
    public int[] RegionNeighbors { get; }

    /// <summary>Triangles around every region, in rotational order. These are its Voronoi corners.</summary>
    public int[] RegionTriangles { get; }

    /// <summary>Outgoing sides of every region, in rotational order.</summary>
    public int[] RegionSides { get; }

    public int RegionCount => RegionXyz.Length;
    public int TriangleCount => Triangles.Length / 3;
    public int SideCount => Triangles.Length;

    public static int NextSide(int s) => (s % 3 == 2) ? s - 2 : s + 1;
    public static int PrevSide(int s) => (s % 3 == 0) ? s + 2 : s - 1;
    public static int SideInnerTriangle(int s) => s / 3;

    public int SideBeginRegion(int s) => Triangles[s];
    public int SideEndRegion(int s) => Triangles[NextSide(s)];
    public int SideOppositeSide(int s) => Halfedges[s];
    public int SideOuterTriangle(int s) => Halfedges[s] / 3;

    /// <summary>Number of neighbours of region r.</summary>
    public int RegionDegree(int r) => RegionOffset[r + 1] - RegionOffset[r];

    public ReadOnlySpan<int> NeighborsOf(int r)
        => RegionNeighbors.AsSpan(RegionOffset[r], RegionOffset[r + 1] - RegionOffset[r]);

    public ReadOnlySpan<int> TrianglesOf(int r)
        => RegionTriangles.AsSpan(RegionOffset[r], RegionOffset[r + 1] - RegionOffset[r]);

    public ReadOnlySpan<int> SidesOf(int r)
        => RegionSides.AsSpan(RegionOffset[r], RegionOffset[r + 1] - RegionOffset[r]);

    private SphereMesh(Vec3[] regionXyz, int[] triangles, int[] halfedges)
    {
        RegionXyz = regionXyz;
        Triangles = triangles;
        Halfedges = halfedges;

        // Triangle centres. Using the centroid rather than the true circumcentre keeps
        // adjacent Voronoi cells sharing exactly the same corners, so the tiling stays watertight.
        var centres = new Vec3[triangles.Length / 3];
        TriangleXyz = centres;
        Work.ForRanges(centres.Length, (from, to) =>
        {
            for (int t = from; t < to; t++)
            {
                Vec3 a = regionXyz[triangles[3 * t]];
                Vec3 b = regionXyz[triangles[3 * t + 1]];
                Vec3 c = regionXyz[triangles[3 * t + 2]];
                centres[t] = ((a + b + c) / 3.0).Normalized();
            }
        });

        int numRegions = regionXyz.Length;
        RegionInSide = new int[numRegions];
        Array.Fill(RegionInSide, -1);
        for (int s = 0; s < triangles.Length; s++) RegionInSide[triangles[s]] = s;

        // Adjacency, built straight into exactly sized arrays. Every side starts at exactly one
        // region, so counting sides per region gives each region's degree without walking the
        // mesh first, and the walk below then fills the slots in rotational order.
        RegionOffset = new int[numRegions + 1];
        for (int s = 0; s < triangles.Length; s++) RegionOffset[triangles[s] + 1]++;
        for (int r = 0; r < numRegions; r++) RegionOffset[r + 1] += RegionOffset[r];

        int total = RegionOffset[numRegions];
        RegionSides = new int[total];
        RegionNeighbors = new int[total];
        RegionTriangles = new int[total];

        for (int r = 0; r < numRegions; r++)
        {
            int start = RegionInSide[r];
            if (start < 0) continue;

            int write = RegionOffset[r];
            int limit = RegionOffset[r + 1];
            int s = start;
            do
            {
                if (write >= limit)
                    throw new InvalidOperationException($"Region {r} circulation did not close.");
                RegionSides[write] = s;
                RegionNeighbors[write] = Triangles[NextSide(s)];
                RegionTriangles[write] = SideInnerTriangle(s);
                write++;
                s = NextSide(halfedges[s]);
            } while (s != start);

            if (write != limit)
                throw new InvalidOperationException($"Region {r} circulation visited {write - RegionOffset[r]} of {limit - RegionOffset[r]} sides.");
        }
    }

    /// <summary>
    /// Builds a spherical dual mesh from an evenly spaced point set.
    /// </summary>
    /// <param name="pointCount">Number of regions (map tiles).</param>
    /// <param name="jitter">0 = perfect Fibonacci lattice, 1 = fully jittered (more organic, less regular).</param>
    /// <param name="seed">Seed for the jitter and the final random orientation.</param>
    public static SphereMesh Build(int pointCount, double jitter, int seed)
    {
        if (pointCount < 8) pointCount = 8;
        var rng = new Rng(seed ^ 0x5EED0001);

        Vec3[] points = FibonacciSphere(pointCount, jitter, rng);

        // The stereographic projection below cannot represent its own pole, so rotate the
        // point set until region 0 sits exactly on it and leave that one region out of the
        // planar triangulation. It gets stitched back in afterwards.
        RotatePointToNorthPole(points);
        points[0] = Vec3.UnitZ;

        int n = points.Length;
        var projected = new double[(n - 1) * 2];
        for (int r = 1; r < n; r++)
        {
            Vec3 p = points[r];
            double k = 1.0 / (1.0 - p.Z);
            projected[2 * (r - 1)] = p.X * k;
            projected[2 * (r - 1) + 1] = p.Y * k;
        }

        var delaunay = new Delaunator(projected);

        // Shift the local (pole-excluded) indices back into region indices.
        int[] tris = new int[delaunay.Triangles.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = delaunay.Triangles[i] + 1;
        int[] halfedges = (int[])delaunay.Halfedges.Clone();

        StitchPole(ref tris, ref halfedges, poleRegion: 0);

        // A random final orientation so the stitched pole is not always at the top of the map.
        RandomlyOrient(points, rng);

        return new SphereMesh(points, tris, halfedges);
    }

    /// <summary>
    /// Fibonacci (golden-angle) spiral lattice: the cheapest way to spread N points near-evenly
    /// over a sphere. Optional jitter breaks up the visible spiral regularity.
    /// </summary>
    private static Vec3[] FibonacciSphere(int n, double jitter, Rng rng)
    {
        var pts = new Vec3[n];
        double goldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));
        double spacing = 2.0 / Math.Sqrt(n); // approximate angular distance between neighbours

        for (int i = 0; i < n; i++)
        {
            double z = 1.0 - (2.0 * i + 1.0) / n;
            double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            double theta = goldenAngle * i;
            var p = new Vec3(r * Math.Cos(theta), r * Math.Sin(theta), z);

            if (jitter > 0)
            {
                Vec3 tangent = rng.NextUnitVector().TangentTo(p);
                if (tangent.LengthSquared > 1e-12)
                    p = (p + tangent.Normalized() * (jitter * spacing * 0.7 * rng.NextDouble())).Normalized();
            }

            pts[i] = p;
        }
        return pts;
    }

    private static void RotatePointToNorthPole(Vec3[] points)
    {
        Vec3 v = points[0];
        Vec3 axis = v.Cross(Vec3.UnitZ);
        double s = axis.Length, c = v.Dot(Vec3.UnitZ);

        if (s < 1e-12)
        {
            if (c > 0) return;                       // already at the pole
            for (int i = 0; i < points.Length; i++)  // antipodal: flip
                points[i] = new Vec3(points[i].X, -points[i].Y, -points[i].Z);
            return;
        }

        axis /= s;
        double angle = Math.Atan2(s, c);
        for (int i = 0; i < points.Length; i++)
            points[i] = points[i].RotatedAround(axis, angle).Normalized();
    }

    private static void RandomlyOrient(Vec3[] points, Rng rng)
    {
        Vec3 axis = rng.NextUnitVector();
        double angle = rng.Range(0, 2 * Math.PI);
        for (int i = 0; i < points.Length; i++)
            points[i] = points[i].RotatedAround(axis, angle).Normalized();
    }

    /// <summary>
    /// Closes the triangulation by fanning the unpaired hull sides onto the one region that was
    /// left out of the stereographic projection. After this every side has an opposite side.
    /// </summary>
    private static void StitchPole(ref int[] triangles, ref int[] halfedges, int poleRegion)
    {
        int numSides = triangles.Length;

        // Boundary half-edges form a single closed loop; index them by their starting region.
        var sideStartingAt = new Dictionary<int, int>();
        int firstUnpaired = -1;
        int unpairedCount = 0;
        for (int s = 0; s < numSides; s++)
        {
            if (halfedges[s] == -1)
            {
                sideStartingAt[triangles[s]] = s;
                firstUnpaired = s;
                unpairedCount++;
            }
        }
        if (unpairedCount == 0) return;

        var newTriangles = new int[numSides + 3 * unpairedCount];
        var newHalfedges = new int[numSides + 3 * unpairedCount];
        Array.Copy(triangles, newTriangles, numSides);
        Array.Copy(halfedges, newHalfedges, numSides);

        int side = firstUnpaired;
        for (int i = 0; i < unpairedCount; i++)
        {
            int a = triangles[side];
            int b = triangles[NextSide(side)];

            // New triangle (b, a, pole). Its side 0 pairs with the hull side a->b.
            int ns = numSides + 3 * i;
            newTriangles[ns] = b;
            newTriangles[ns + 1] = a;
            newTriangles[ns + 2] = poleRegion;

            newHalfedges[side] = ns;
            newHalfedges[ns] = side;

            // Side 2 (pole -> b) pairs with side 1 (b -> pole) of the next fan triangle.
            int k = numSides + (3 * i + 4) % (3 * unpairedCount);
            newHalfedges[ns + 2] = k;
            newHalfedges[k] = ns + 2;

            if (!sideStartingAt.TryGetValue(b, out side))
                throw new InvalidOperationException("Convex hull boundary loop is not closed.");
        }

        triangles = newTriangles;
        halfedges = newHalfedges;
    }
}
