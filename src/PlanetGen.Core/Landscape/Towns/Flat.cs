namespace PlanetGen.Core.Landscape.Towns;

/// <summary>A point or a direction on the drawing board: metres east and north of the market square.</summary>
internal readonly record struct P2(double X, double Y)
{
    public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
    public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
    public static P2 operator -(P2 a) => new(-a.X, -a.Y);
    public static P2 operator *(P2 a, double s) => new(a.X * s, a.Y * s);

    public double Dot(P2 b) => X * b.X + Y * b.Y;
    public double Cross(P2 b) => X * b.Y - Y * b.X;
    public double Length => Math.Sqrt(X * X + Y * Y);
    public double Angle => Math.Atan2(Y, X);

    /// <summary>A quarter turn counter-clockwise.</summary>
    public P2 Left => new(-Y, X);

    public P2 Unit
    {
        get
        {
            double l = Length;
            return l > 1e-12 ? new P2(X / l, Y / l) : new P2(1, 0);
        }
    }

    public static P2 Polar(double angle, double r) => new(Math.Cos(angle) * r, Math.Sin(angle) * r);
    public static P2 Lerp(P2 a, P2 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}

/// <summary>A footprint: a rectangle turned to face somewhere.</summary>
internal readonly struct Box2
{
    public readonly P2 Middle;
    /// <summary>The way the front faces, and the way along the front, to the left of someone looking out.</summary>
    public readonly P2 Front, Side;
    public readonly double HalfWidth, HalfDepth;

    public Box2(P2 middle, P2 front, double width, double depth)
    {
        Middle = middle;
        Front = front;
        Side = front.Left;
        HalfWidth = width / 2;
        HalfDepth = depth / 2;
    }

    public double Radius => Math.Sqrt(HalfWidth * HalfWidth + HalfDepth * HalfDepth);

    public P2 At(double side, double front) => Middle + Side * side + Front * front;

    /// <summary>Counter-clockwise from the front right.</summary>
    public P2 Corner(int i) => (i & 3) switch
    {
        0 => At(-HalfWidth, HalfDepth),
        1 => At(HalfWidth, HalfDepth),
        2 => At(HalfWidth, -HalfDepth),
        _ => At(-HalfWidth, -HalfDepth)
    };

    public P2[] Corners() => new[] { Corner(0), Corner(1), Corner(2), Corner(3) };

    public Box2 Grown(double by) => new(Middle, Front, 2 * (HalfWidth + by), 2 * (HalfDepth + by));

    public bool Contains(P2 p, double margin = 0)
    {
        P2 d = p - Middle;
        return Math.Abs(d.Dot(Side)) < HalfWidth + margin && Math.Abs(d.Dot(Front)) < HalfDepth + margin;
    }

    /// <summary>Whether two rectangles run into each other by more than a little.</summary>
    public bool Overlaps(in Box2 o, double slack = 0.02)
    {
        P2 d = o.Middle - Middle;
        double c = Math.Abs(Side.Dot(o.Side)), s = Math.Abs(Side.Dot(o.Front));
        return Math.Abs(d.Dot(Side)) < HalfWidth + o.HalfWidth * c + o.HalfDepth * s - slack
            && Math.Abs(d.Dot(Front)) < HalfDepth + o.HalfWidth * s + o.HalfDepth * c - slack
            && Math.Abs(d.Dot(o.Side)) < o.HalfWidth + HalfWidth * c + HalfDepth * s - slack
            && Math.Abs(d.Dot(o.Front)) < o.HalfDepth + HalfWidth * s + HalfDepth * c - slack;
    }

    /// <summary>Metres from the rectangle to a line between two points; zero if they touch.</summary>
    public double DistanceTo(P2 a, P2 b)
    {
        double ax = (a - Middle).Dot(Side), ay = (a - Middle).Dot(Front);
        double bx = (b - Middle).Dot(Side), by = (b - Middle).Dot(Front);
        // Clip the line to the rectangle: if anything is left, it goes through.
        double dx = bx - ax, dy = by - ay, t0 = 0, t1 = 1;
        if (Clip(-dx, ax + HalfWidth, ref t0, ref t1) && Clip(dx, HalfWidth - ax, ref t0, ref t1)
            && Clip(-dy, ay + HalfDepth, ref t0, ref t1) && Clip(dy, HalfDepth - ay, ref t0, ref t1)) return 0;

        double best = Math.Min(Outside(ax, ay), Outside(bx, by));
        double span = dx * dx + dy * dy;
        for (int i = 0; i < 4; i++)
        {
            double cx = (i & 1) == 0 ? -HalfWidth : HalfWidth, cy = (i & 2) == 0 ? -HalfDepth : HalfDepth;
            double t = span > 1e-12 ? Math.Clamp(((cx - ax) * dx + (cy - ay) * dy) / span, 0, 1) : 0;
            double ex = cx - ax - dx * t, ey = cy - ay - dy * t;
            best = Math.Min(best, ex * ex + ey * ey);
        }
        return Math.Sqrt(best);
    }

    private double Outside(double x, double y)
    {
        double ox = Math.Max(0, Math.Abs(x) - HalfWidth), oy = Math.Max(0, Math.Abs(y) - HalfDepth);
        return ox * ox + oy * oy;
    }

    private static bool Clip(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) < 1e-12) return q >= 0;
        double r = q / p;
        if (p < 0) { if (r > t1) return false; t0 = Math.Max(t0, r); }
        else { if (r < t0) return false; t1 = Math.Min(t1, r); }
        return t0 <= t1;
    }
}

/// <summary>A square of ground cut into cells, each with a list of what lies in it.</summary>
internal sealed class Buckets
{
    private readonly List<int>?[] _cells;
    private readonly double _cell, _min;
    public int Size { get; }

    public Buckets(double extent, double cell)
    {
        _cell = cell;
        _min = -extent;
        Size = Math.Max(1, (int)Math.Ceiling(2 * extent / cell));
        _cells = new List<int>?[Size * Size];
    }

    public int Index(double v) => Math.Clamp((int)((v - _min) / _cell), 0, Size - 1);
    public List<int>? this[int x, int y] => _cells[y * Size + x];

    public void Add(int id, double x0, double y0, double x1, double y1)
    {
        int cx1 = Index(x1), cy1 = Index(y1);
        for (int y = Index(y0); y <= cy1; y++)
            for (int x = Index(x0); x <= cx1; x++)
                (_cells[y * Size + x] ??= new List<int>(4)).Add(id);
    }
}

/// <summary>Many short lines with a width, and quick answers about which is nearest.</summary>
internal sealed class Lines
{
    public readonly record struct Piece(P2 A, P2 B, double HalfA, double HalfB, double LevelA, double LevelB, int Owner);

    private readonly List<Piece> _pieces = new();
    private readonly Buckets _at;

    public Lines(double extent, double cell = 24) => _at = new Buckets(extent, cell);

    public int Count => _pieces.Count;
    public Piece this[int i] => _pieces[i];

    public void Add(in Piece p)
    {
        double h = Math.Max(p.HalfA, p.HalfB);
        _at.Add(_pieces.Count, Math.Min(p.A.X, p.B.X) - h, Math.Min(p.A.Y, p.B.Y) - h, Math.Max(p.A.X, p.B.X) + h, Math.Max(p.A.Y, p.B.Y) + h);
        _pieces.Add(p);
    }

    public void Add(IReadOnlyList<P2> line, double half, int owner, bool closed = false)
    {
        for (int i = 1; i < line.Count; i++) Add(new Piece(line[i - 1], line[i], half, half, 0, 0, owner));
        if (closed && line.Count > 2) Add(new Piece(line[^1], line[0], half, half, 0, 0, owner));
    }

    /// <summary>
    /// Metres from a point to the edge of the nearest line, negative on one. Anything farther than
    /// <paramref name="within"/> is not looked for, and the answer is then that.
    /// </summary>
    public double Gap(P2 p, double within, out int nearest, out double along, int except = -1)
    {
        nearest = -1;
        along = 0;
        double best = within;
        int x1 = _at.Index(p.X + within), y1 = _at.Index(p.Y + within);
        for (int y = _at.Index(p.Y - within); y <= y1; y++)
            for (int x = _at.Index(p.X - within); x <= x1; x++)
            {
                if (_at[x, y] is not { } list) continue;
                foreach (int i in list)
                {
                    Piece s = _pieces[i];
                    if (s.Owner == except) continue;
                    double dx = s.B.X - s.A.X, dy = s.B.Y - s.A.Y, px = p.X - s.A.X, py = p.Y - s.A.Y;
                    double span = dx * dx + dy * dy;
                    double t = span > 1e-12 ? Math.Clamp((px * dx + py * dy) / span, 0, 1) : 0;
                    double ex = px - dx * t, ey = py - dy * t;
                    double half = s.HalfA + (s.HalfB - s.HalfA) * t, room = best + half;
                    double d2 = ex * ex + ey * ey;
                    if (room <= 0 || d2 >= room * room) continue;
                    best = Math.Sqrt(d2) - half;
                    nearest = i;
                    along = t;
                }
            }
        return best;
    }

    public double Gap(P2 p, double within, int except = -1) => Gap(p, within, out _, out _, except);

    /// <summary>Whether a footprint keeps a distance from every line.</summary>
    public bool Clear(in Box2 box, double distance, int except = -1)
    {
        double r = box.Radius + distance;
        P2 m = box.Middle;
        int x1 = _at.Index(m.X + r), y1 = _at.Index(m.Y + r);
        for (int y = _at.Index(m.Y - r); y <= y1; y++)
            for (int x = _at.Index(m.X - r); x <= x1; x++)
            {
                if (_at[x, y] is not { } list) continue;
                foreach (int i in list)
                {
                    Piece s = _pieces[i];
                    if (s.Owner == except) continue;
                    double need = Math.Max(s.HalfA, s.HalfB) + distance;
                    if (Shape.Distance(m, s.A, s.B) >= need + box.Radius) continue;
                    if (box.DistanceTo(s.A, s.B) < need) return false;
                }
            }
        return true;
    }

    /// <summary>The first line met on the way from one point to another.</summary>
    public bool Meets(P2 a, P2 b, out double at, out int piece, int except = -1)
    {
        at = 2;
        piece = -1;
        int x0 = _at.Index(Math.Min(a.X, b.X)), x1 = _at.Index(Math.Max(a.X, b.X));
        int y0 = _at.Index(Math.Min(a.Y, b.Y)), y1 = _at.Index(Math.Max(a.Y, b.Y));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (_at[x, y] is not { } list) continue;
                foreach (int i in list)
                {
                    Piece s = _pieces[i];
                    if (s.Owner == except || !Shape.Cross(a, b, s.A, s.B, out double t, out _) || t >= at) continue;
                    at = t;
                    piece = i;
                }
            }
        return piece >= 0;
    }

    public void Visit(P2 p, double within, Action<Piece> look)
    {
        var seen = new HashSet<int>();
        int x1 = _at.Index(p.X + within), y1 = _at.Index(p.Y + within);
        for (int y = _at.Index(p.Y - within); y <= y1; y++)
            for (int x = _at.Index(p.X - within); x <= x1; x++)
                if (_at[x, y] is { } list)
                    foreach (int i in list)
                        if (seen.Add(i)) look(_pieces[i]);
    }
}

/// <summary>Lines and outlines on the drawing board.</summary>
internal static class Shape
{
    public static double Distance(P2 p, P2 a, P2 b) => (p - Nearest(p, a, b)).Length;

    public static P2 Nearest(P2 p, P2 a, P2 b)
    {
        P2 d = b - a;
        double span = d.Dot(d);
        return a + d * (span > 1e-12 ? Math.Clamp((p - a).Dot(d) / span, 0, 1) : 0);
    }

    public static bool Cross(P2 a, P2 b, P2 c, P2 d, out double t, out double u)
    {
        P2 r = b - a, s = d - c;
        double den = r.Cross(s);
        t = u = 0;
        if (Math.Abs(den) < 1e-12) return false;
        t = (c - a).Cross(s) / den;
        u = (c - a).Cross(r) / den;
        return t >= 0 && t <= 1 && u >= 0 && u <= 1;
    }

    public static double Length(IReadOnlyList<P2> line)
    {
        double sum = 0;
        for (int i = 1; i < line.Count; i++) sum += (line[i] - line[i - 1]).Length;
        return sum;
    }

    /// <summary>The point some way along a line, and the way the line runs there.</summary>
    public static P2 Along(IReadOnlyList<P2> line, double s, out P2 way)
    {
        for (int i = 1; i < line.Count; i++)
        {
            P2 d = line[i] - line[i - 1];
            double l = d.Length;
            if (s <= l || i == line.Count - 1)
            {
                way = d.Unit;
                return line[i - 1] + way * Math.Min(s, l);
            }
            s -= l;
        }
        way = new P2(1, 0);
        return line[0];
    }

    /// <summary>Drops the points a line can do without: what is left bends, in straight runs, as a street does.</summary>
    public static List<P2> Simplify(IReadOnlyList<P2> line, double tolerance)
    {
        var keep = new bool[line.Count];
        keep[0] = keep[^1] = true;
        var todo = new Stack<(int, int)>();
        todo.Push((0, line.Count - 1));
        while (todo.TryPop(out var span))
        {
            var (a, b) = span;
            double worst = tolerance;
            int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                double d = Distance(line[i], line[a], line[b]);
                if (d <= worst) continue;
                worst = d;
                at = i;
            }
            if (at < 0) continue;
            keep[at] = true;
            todo.Push((a, at));
            todo.Push((at, b));
        }
        var result = new List<P2>();
        for (int i = 0; i < line.Count; i++) if (keep[i]) result.Add(line[i]);
        return result;
    }

    public static double Area(IReadOnlyList<P2> ring)
    {
        double sum = 0;
        for (int i = 0; i < ring.Count; i++) sum += ring[i].Cross(ring[(i + 1) % ring.Count]);
        return sum / 2;
    }

    public static P2 Middle(IReadOnlyList<P2> ring)
    {
        P2 sum = default;
        foreach (P2 p in ring) sum += p;
        return sum * (1.0 / ring.Count);
    }

    /// <summary>For a convex, counter-clockwise ring. A positive margin asks for that much more room.</summary>
    public static bool Inside(IReadOnlyList<P2> ring, P2 p, double margin = 0)
    {
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], d = ring[(i + 1) % ring.Count] - a;
            if (d.Cross(p - a) < margin * d.Length) return false;
        }
        return true;
    }

    /// <summary>The convex outline around some points, counter-clockwise.</summary>
    public static List<P2> Hull(IEnumerable<P2> points)
    {
        var p = points.OrderBy(q => q.X).ThenBy(q => q.Y).ToArray();
        if (p.Length < 3) return p.ToList();
        var hull = new List<P2>();
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            foreach (P2 q in p)
            {
                while (hull.Count >= start + 2 && (hull[^1] - hull[^2]).Cross(q - hull[^2]) <= 1e-9) hull.RemoveAt(hull.Count - 1);
                hull.Add(q);
            }
            hull.RemoveAt(hull.Count - 1);
            Array.Reverse(p);
        }
        return hull;
    }

    /// <summary>A convex ring with no more corners than asked for, dropping those that matter least.</summary>
    public static List<P2> Fewer(List<P2> ring, int most)
    {
        ring = new List<P2>(ring);
        while (ring.Count > most)
        {
            int least = 0;
            double small = double.MaxValue;
            for (int i = 0; i < ring.Count; i++)
            {
                P2 a = ring[(i + ring.Count - 1) % ring.Count], b = ring[i], c = ring[(i + 1) % ring.Count];
                double area = Math.Abs((b - a).Cross(c - a));
                if (area >= small) continue;
                small = area;
                least = i;
            }
            ring.RemoveAt(least);
        }
        return ring;
    }

    /// <summary>A convex ring moved in (or, negative, out) by the same distance all round.</summary>
    public static List<P2> Inset(IReadOnlyList<P2> ring, double by)
    {
        var result = new List<P2>();
        int n = ring.Count;
        for (int i = 0; i < n; i++)
        {
            P2 u = (ring[i] - ring[(i + n - 1) % n]).Unit, v = (ring[(i + 1) % n] - ring[i]).Unit;
            P2 half = u.Left + v.Left;
            double k = Math.Max(half.Dot(v.Left), 0.35);
            result.Add(ring[i] + half * (by / k));
        }
        return result;
    }

    /// <summary>What is left of a convex ring on the left of a line.</summary>
    public static List<P2> Cut(IReadOnlyList<P2> ring, P2 on, P2 way)
    {
        var result = new List<P2>();
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], b = ring[(i + 1) % ring.Count];
            double da = way.Cross(a - on), db = way.Cross(b - on);
            if (da >= 0) result.Add(a);
            if (da >= 0 != db >= 0) result.Add(P2.Lerp(a, b, da / (da - db)));
        }
        return result;
    }
}
