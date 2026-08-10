namespace PlanetGen.Core.Geometry;

/// <summary>
/// A C# port of Mapbox's Delaunator: an incremental, sweep-hull 2D Delaunay triangulation
/// running in O(n log n). Used here on the stereographic projection of the sphere points --
/// stereographic projection maps circles to circles, so the planar Delaunay triangulation of
/// the projected points is also the spherical Delaunay triangulation of the originals.
/// </summary>
public sealed class Delaunator
{
    private const double Epsilon = 1.1102230246251565e-16;

    private readonly double[] _coords;
    private readonly int[] _triangles;
    private readonly int[] _halfedges;
    private readonly int _hashSize;
    private readonly int[] _hullPrev;
    private readonly int[] _hullNext;
    private readonly int[] _hullTri;
    private readonly int[] _hullHash;
    private readonly int[] _ids;
    private readonly double[] _dists;
    private readonly int[] _stack = new int[512];

    private double _cx, _cy;
    private int _hullStart;
    private int _trianglesLen;

    /// <summary>Vertex indices, three per triangle, counter-clockwise.</summary>
    public int[] Triangles { get; private set; } = Array.Empty<int>();

    /// <summary>For each half-edge, the index of the opposite half-edge, or -1 on the convex hull.</summary>
    public int[] Halfedges { get; private set; } = Array.Empty<int>();

    /// <summary>Vertex indices forming the convex hull, counter-clockwise.</summary>
    public int[] Hull { get; private set; } = Array.Empty<int>();

    /// <param name="coords">Flat x,y pairs.</param>
    public Delaunator(double[] coords)
    {
        if (coords.Length % 2 != 0) throw new ArgumentException("coords must contain x,y pairs", nameof(coords));
        int n = coords.Length >> 1;
        if (n < 3) throw new ArgumentException("need at least 3 points", nameof(coords));

        _coords = coords;
        int maxTriangles = Math.Max(2 * n - 5, 0);
        _triangles = new int[maxTriangles * 3];
        _halfedges = new int[maxTriangles * 3];
        _hashSize = (int)Math.Ceiling(Math.Sqrt(n));
        _hullPrev = new int[n];
        _hullNext = new int[n];
        _hullTri = new int[n];
        _hullHash = new int[_hashSize];
        _ids = new int[n];
        _dists = new double[n];

        Update();
    }

    private void Update()
    {
        double[] coords = _coords;
        int n = coords.Length >> 1;

        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            double x = coords[2 * i], y = coords[2 * i + 1];
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
            _ids[i] = i;
        }
        double ccx = (minX + maxX) / 2, ccy = (minY + maxY) / 2;

        // Seed point: the one nearest the centre of the bounding box.
        int i0 = 0, i1 = 0, i2 = 0;
        double minDist = double.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            double d = Dist(ccx, ccy, coords[2 * i], coords[2 * i + 1]);
            if (d < minDist) { i0 = i; minDist = d; }
        }
        double i0x = coords[2 * i0], i0y = coords[2 * i0 + 1];

        // Second point: nearest to the seed.
        minDist = double.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (i == i0) continue;
            double d = Dist(i0x, i0y, coords[2 * i], coords[2 * i + 1]);
            if (d < minDist && d > 0) { i1 = i; minDist = d; }
        }
        double i1x = coords[2 * i1], i1y = coords[2 * i1 + 1];

        // Third point: the one forming the smallest circumcircle with the first two.
        double minRadius = double.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (i == i0 || i == i1) continue;
            double r = Circumradius(i0x, i0y, i1x, i1y, coords[2 * i], coords[2 * i + 1]);
            if (r < minRadius) { i2 = i; minRadius = r; }
        }
        double i2x = coords[2 * i2], i2y = coords[2 * i2 + 1];

        if (double.IsPositiveInfinity(minRadius))
            throw new InvalidOperationException("All input points are collinear; no triangulation exists.");

        // Order the seed triangle counter-clockwise.
        if (Orient(i0x, i0y, i1x, i1y, i2x, i2y))
        {
            (i1, i2) = (i2, i1);
            (i1x, i2x) = (i2x, i1x);
            (i1y, i2y) = (i2y, i1y);
        }

        Circumcenter(i0x, i0y, i1x, i1y, i2x, i2y, out _cx, out _cy);

        for (int i = 0; i < n; i++)
            _dists[i] = Dist(coords[2 * i], coords[2 * i + 1], _cx, _cy);

        // Add points in order of distance from the seed circumcentre.
        Quicksort(_ids, _dists, 0, n - 1);

        _hullStart = i0;
        int hullSize = 3;

        _hullNext[i0] = _hullPrev[i2] = i1;
        _hullNext[i1] = _hullPrev[i0] = i2;
        _hullNext[i2] = _hullPrev[i1] = i0;

        _hullTri[i0] = 0;
        _hullTri[i1] = 1;
        _hullTri[i2] = 2;

        Array.Fill(_hullHash, -1);
        _hullHash[HashKey(i0x, i0y)] = i0;
        _hullHash[HashKey(i1x, i1y)] = i1;
        _hullHash[HashKey(i2x, i2y)] = i2;

        _trianglesLen = 0;
        AddTriangle(i0, i1, i2, -1, -1, -1);

        double xp = 0, yp = 0;
        for (int k = 0; k < _ids.Length; k++)
        {
            int i = _ids[k];
            double x = coords[2 * i], y = coords[2 * i + 1];

            if (k > 0 && Math.Abs(x - xp) <= Epsilon && Math.Abs(y - yp) <= Epsilon) continue;
            xp = x; yp = y;

            if (i == i0 || i == i1 || i == i2) continue;

            // Find a visible edge on the convex hull using the angular hash.
            int start = 0;
            for (int j = 0, key = HashKey(x, y); j < _hashSize; j++)
            {
                start = _hullHash[(key + j) % _hashSize];
                if (start != -1 && start != _hullNext[start]) break;
            }

            start = _hullPrev[start];
            int e = start, q;
            while (true)
            {
                q = _hullNext[e];
                if (Orient(x, y, coords[2 * e], coords[2 * e + 1], coords[2 * q], coords[2 * q + 1])) break;
                e = q;
                if (e == start) { e = -1; break; }
            }
            if (e == -1) continue; // near-duplicate point

            int t = AddTriangle(e, i, _hullNext[e], -1, -1, _hullTri[e]);

            _hullTri[i] = Legalize(t + 2);
            _hullTri[e] = t;
            hullSize++;

            // Walk forward along the hull adding triangles.
            int nx = _hullNext[e];
            while (true)
            {
                q = _hullNext[nx];
                if (!Orient(x, y, coords[2 * nx], coords[2 * nx + 1], coords[2 * q], coords[2 * q + 1])) break;
                t = AddTriangle(nx, i, q, _hullTri[i], -1, _hullTri[nx]);
                _hullTri[i] = Legalize(t + 2);
                _hullNext[nx] = nx; // mark removed
                hullSize--;
                nx = q;
            }

            // Walk backward along the hull adding triangles.
            if (e == start)
            {
                while (true)
                {
                    q = _hullPrev[e];
                    if (!Orient(x, y, coords[2 * q], coords[2 * q + 1], coords[2 * e], coords[2 * e + 1])) break;
                    t = AddTriangle(q, i, e, -1, _hullTri[e], _hullTri[q]);
                    Legalize(t + 2);
                    _hullTri[q] = t;
                    _hullNext[e] = e; // mark removed
                    hullSize--;
                    e = q;
                }
            }

            _hullStart = _hullPrev[i] = e;
            _hullNext[e] = _hullPrev[nx] = i;
            _hullNext[i] = nx;

            _hullHash[HashKey(x, y)] = i;
            _hullHash[HashKey(coords[2 * e], coords[2 * e + 1])] = e;
        }

        Hull = new int[hullSize];
        for (int i = 0, e = _hullStart; i < hullSize; i++)
        {
            Hull[i] = e;
            e = _hullNext[e];
        }

        Triangles = _triangles[.._trianglesLen];
        Halfedges = _halfedges[.._trianglesLen];
    }

    private int HashKey(double x, double y)
    {
        int key = (int)Math.Floor(PseudoAngle(x - _cx, y - _cy) * _hashSize);
        return ((key % _hashSize) + _hashSize) % _hashSize;
    }

    private int Legalize(int a)
    {
        int i = 0, ar = 0;

        while (true)
        {
            int b = _halfedges[a];

            //     pl                    pl
            //    /||\                  /  \
            // al/ || \bl            al/    \a
            //  /  ||  \              /      \
            // /  a||b  \    flip    /___ar___\
            // p0\  ||  /p1   =>   p0\---bl---/p1
            //    \ || /              \      /
            //  ar\ || /br             b\    /br
            //     \||/                  \  /
            //      pr                    pr
            int a0 = a - a % 3;
            ar = a0 + (a + 2) % 3;

            if (b == -1)
            {
                if (i == 0) break;
                a = _stack[--i];
                continue;
            }

            int b0 = b - b % 3;
            int al = a0 + (a + 1) % 3;
            int bl = b0 + (b + 2) % 3;

            int p0 = _triangles[ar];
            int pr = _triangles[a];
            int pl = _triangles[al];
            int p1 = _triangles[bl];

            bool illegal = InCircle(
                _coords[2 * p0], _coords[2 * p0 + 1],
                _coords[2 * pr], _coords[2 * pr + 1],
                _coords[2 * pl], _coords[2 * pl + 1],
                _coords[2 * p1], _coords[2 * p1 + 1]);

            if (illegal)
            {
                _triangles[a] = p1;
                _triangles[b] = p0;

                int hbl = _halfedges[bl];

                // Rare case: the edge swapped was on the hull, so fix up the hull reference.
                if (hbl == -1)
                {
                    int e = _hullStart;
                    do
                    {
                        if (_hullTri[e] == bl) { _hullTri[e] = a; break; }
                        e = _hullPrev[e];
                    } while (e != _hullStart);
                }

                Link(a, hbl);
                Link(b, _halfedges[ar]);
                Link(ar, bl);

                int br = b0 + (b + 1) % 3;

                if (i < _stack.Length) _stack[i++] = br;
            }
            else
            {
                if (i == 0) break;
                a = _stack[--i];
            }
        }

        return ar;
    }

    private void Link(int a, int b)
    {
        _halfedges[a] = b;
        if (b != -1) _halfedges[b] = a;
    }

    private int AddTriangle(int i0, int i1, int i2, int a, int b, int c)
    {
        int t = _trianglesLen;
        _triangles[t] = i0;
        _triangles[t + 1] = i1;
        _triangles[t + 2] = i2;
        Link(t, a);
        Link(t + 1, b);
        Link(t + 2, c);
        _trianglesLen += 3;
        return t;
    }

    // ---- geometric predicates ----

    private static double PseudoAngle(double dx, double dy)
    {
        double denom = Math.Abs(dx) + Math.Abs(dy);
        if (denom == 0) return 0;
        double p = dx / denom;
        return (dy > 0 ? 3 - p : 1 + p) / 4; // [0..1]
    }

    private static double Dist(double ax, double ay, double bx, double by)
    {
        double dx = ax - bx, dy = ay - by;
        return dx * dx + dy * dy;
    }

    /// <summary>Semi-robust orientation test, stable under permutation of the arguments.</summary>
    private static bool Orient(double rx, double ry, double qx, double qy, double px, double py)
    {
        double v = OrientIfSure(px, py, rx, ry, qx, qy);
        if (v == 0) v = OrientIfSure(rx, ry, qx, qy, px, py);
        if (v == 0) v = OrientIfSure(qx, qy, px, py, rx, ry);
        return v < 0;
    }

    private static double OrientIfSure(double px, double py, double rx, double ry, double qx, double qy)
    {
        double l = (ry - py) * (qx - px);
        double r = (rx - px) * (qy - py);
        return Math.Abs(l - r) >= 3.3306690738754716e-16 * Math.Abs(l + r) ? l - r : 0;
    }

    private static bool InCircle(double ax, double ay, double bx, double by,
                                 double cx, double cy, double px, double py)
    {
        double dx = ax - px, dy = ay - py;
        double ex = bx - px, ey = by - py;
        double fx = cx - px, fy = cy - py;

        double ap = dx * dx + dy * dy;
        double bp = ex * ex + ey * ey;
        double cp = fx * fx + fy * fy;

        return dx * (ey * cp - bp * fy)
             - dy * (ex * cp - bp * fx)
             + ap * (ex * fy - ey * fx) < 0;
    }

    private static double Circumradius(double ax, double ay, double bx, double by, double cx, double cy)
    {
        double dx = bx - ax, dy = by - ay;
        double ex = cx - ax, ey = cy - ay;
        double bl = dx * dx + dy * dy;
        double cl = ex * ex + ey * ey;
        double det = dx * ey - dy * ex;
        if (det == 0) return double.PositiveInfinity;
        double d = 0.5 / det;
        double x = (ey * bl - dy * cl) * d;
        double y = (dx * cl - ex * bl) * d;
        return x * x + y * y;
    }

    private static void Circumcenter(double ax, double ay, double bx, double by,
                                     double cx, double cy, out double x, out double y)
    {
        double dx = bx - ax, dy = by - ay;
        double ex = cx - ax, ey = cy - ay;
        double bl = dx * dx + dy * dy;
        double cl = ex * ex + ey * ey;
        double d = 0.5 / (dx * ey - dy * ex);
        x = ax + (ey * bl - dy * cl) * d;
        y = ay + (dx * cl - ex * bl) * d;
    }

    private static void Quicksort(int[] ids, double[] dists, int left, int right)
    {
        while (true)
        {
            if (right - left <= 20)
            {
                for (int i = left + 1; i <= right; i++)
                {
                    int temp = ids[i];
                    double tempDist = dists[temp];
                    int j = i - 1;
                    while (j >= left && dists[ids[j]] > tempDist) ids[j + 1] = ids[j--];
                    ids[j + 1] = temp;
                }
                return;
            }

            int median = (left + right) >> 1;
            int i2 = left + 1;
            int j2 = right;
            Swap(ids, median, i2);
            if (dists[ids[left]] > dists[ids[right]]) Swap(ids, left, right);
            if (dists[ids[i2]] > dists[ids[right]]) Swap(ids, i2, right);
            if (dists[ids[left]] > dists[ids[i2]]) Swap(ids, left, i2);

            int temp2 = ids[i2];
            double tempDist2 = dists[temp2];
            while (true)
            {
                do i2++; while (dists[ids[i2]] < tempDist2);
                do j2--; while (dists[ids[j2]] > tempDist2);
                if (j2 < i2) break;
                Swap(ids, i2, j2);
            }
            ids[left + 1] = ids[j2];
            ids[j2] = temp2;

            if (right - i2 + 1 >= j2 - left)
            {
                Quicksort(ids, dists, left, j2 - 1);
                left = i2;
            }
            else
            {
                Quicksort(ids, dists, i2, right);
                right = j2 - 1;
            }
        }
    }

    private static void Swap(int[] arr, int i, int j) => (arr[i], arr[j]) = (arr[j], arr[i]);
}
