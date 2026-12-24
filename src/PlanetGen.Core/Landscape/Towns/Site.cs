using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The ground a town is laid out on, as metres on a flat board around its square.
///
/// Asking the planet for a height is what costs time here, so the lie of the land is taken on a
/// coarse grid, one point at a time as somebody needs it. What is built in the end is levelled
/// against the real thing: see <see cref="Finished"/>.
/// </summary>
internal sealed class Site
{
    /// <summary>Owner of a canal's pieces in <see cref="Water"/>; rivers have their number, which is small.</summary>
    public const int FirstCanal = 1_000_000;

    public readonly LocalFrame Frame;
    public readonly double Extent, Step;
    /// <summary>Rivers and canals, as wide as their water.</summary>
    public readonly Lines Water;
    /// <summary>The same, a reach at a time, from the upstream end.</summary>
    public readonly List<(int Owner, P2[] Line, double[] Half)> Courses = new();
    /// <summary>The carriageways as they are, with the level of the finished road; not a number on a bridge.</summary>
    public readonly Lines Roads;

    private readonly IGround _ground;
    private readonly List<Mere> _lakes = new();
    private readonly List<Earthwork> _works = new();
    private readonly Buckets _worksAt;
    private readonly int _middle, _given;
    private readonly double[] _natural, _worked;
    private double[]? _design;

    /// <summary>Points of the grid along one side.</summary>
    public int Size { get; }

    public Site(Vec3 origin, double extent, double step, IGround ground, IReadOnlyList<Carriageway> roads,
                IReadOnlyList<Channel> rivers, IReadOnlyList<Mere> lakes, IReadOnlyList<Canal> canals)
    {
        Frame = new LocalFrame(origin);
        Extent = extent;
        Step = step;
        _ground = ground;
        _middle = (int)Math.Ceiling(extent / step) + 1;
        Size = 2 * _middle + 1;
        _natural = new double[Size * Size];
        _worked = new double[Size * Size];
        Array.Fill(_natural, double.NaN);
        Array.Fill(_worked, double.NaN);
        Water = new Lines(extent, 32);
        Roads = new Lines(extent, 24);
        _worksAt = new Buckets(extent, 32);

        foreach (Channel c in rivers)
        {
            Courses.Add((c.River, c.Points.Select(Local).ToArray(), c.HalfWidth));
            for (int i = 1; i < c.Points.Length; i++) Course(c.Points, c.Level, c.HalfWidth[i - 1], c.HalfWidth[i], i, c.River);
            foreach (Earthwork w in LocalWorks.WorksOf(c)) Dig(w);
        }
        for (int k = 0; k < canals.Count; k++)
        {
            Canal c = canals[k];
            Courses.Add((FirstCanal + k, c.Points.Select(Local).ToArray(), Enumerable.Repeat(c.HalfWidth, c.Points.Length).ToArray()));
            for (int i = 1; i < c.Points.Length; i++) Course(c.Points, c.Level, c.HalfWidth, c.HalfWidth, i, FirstCanal + k);
            foreach (Earthwork w in LocalWorks.WorksOf(c)) Dig(w);
        }
        foreach (Mere lake in lakes)
            if (Geo.Meters(lake.Center, origin) < extent * 1.5 + lake.Radius * 1.8 + 100) _lakes.Add(lake);
        foreach (Carriageway r in roads)
        {
            for (int i = 1; i < r.Points.Length; i++)
            {
                P2 a = Local(r.Points[i - 1]), b = Local(r.Points[i]);
                if (!Near(a, 60) && !Near(b, 60)) continue;
                // On a bridge the road's level says nothing about the ground.
                double hung = r.OffGround[i - 1] && r.OffGround[i] ? double.NaN : 0;
                Roads.Add(new Lines.Piece(a, b, r.HalfWidth, r.HalfWidth, r.Level[i - 1] + hung, r.Level[i] + hung, r.Road));
            }
            foreach (Earthwork w in r.Earthworks()) Dig(w);
        }
        _given = _works.Count;

        void Course(Vec3[] points, double[] level, double halfA, double halfB, int i, int owner)
        {
            P2 a = Local(points[i - 1]), b = Local(points[i]);
            if (Near(a, 200) || Near(b, 200)) Water.Add(new Lines.Piece(a, b, halfA, halfB, level[i - 1], level[i], owner));
        }
        bool Near(P2 p, double margin) => Math.Abs(p.X) < extent + margin && Math.Abs(p.Y) < extent + margin;
    }

    public P2 Local(Vec3 v)
    {
        var (x, y) = Frame.ToLocal(v);
        return new P2(x, y);
    }

    public Vec3 World(P2 p) => Frame.ToWorld(p.X, p.Y);

    /// <summary>A direction on the board as radians clockwise from north at a point: the two part company near the poles.</summary>
    public double Heading(P2 at, P2 way)
    {
        Vec3.TangentFrame(World(at), out Vec3 east, out Vec3 north);
        Vec3 d = Frame.X * way.X + Frame.Y * way.Y;
        return Math.Atan2(d.Dot(east), d.Dot(north));
    }

    public void Dig(in Earthwork w)
    {
        P2 a = Local(w.A), b = Local(w.B);
        double r = Math.Max(w.HalfA, w.HalfB) + w.Reach;
        double x0 = Math.Min(a.X, b.X) - r, x1 = Math.Max(a.X, b.X) + r, y0 = Math.Min(a.Y, b.Y) - r, y1 = Math.Max(a.Y, b.Y) + r;
        if (x1 < -Extent || y1 < -Extent || x0 > Extent || y0 > Extent) return;
        _worksAt.Add(_works.Count, x0, y0, x1, y1);
        _works.Add(w);
    }

    // ---- The lie of the land ----------------------------------------------------------------------

    public P2 NodeAt(int node) => new((node % Size - _middle) * Step, (node / Size - _middle) * Step);

    public int NodeNear(P2 p)
        => Math.Clamp((int)Math.Round(p.Y / Step) + _middle, 0, Size - 1) * Size + Math.Clamp((int)Math.Round(p.X / Step) + _middle, 0, Size - 1);

    /// <summary>Height at a grid point before anybody or any river touched it.</summary>
    public double Natural(int node)
    {
        Sample(node);
        return _natural[node];
    }

    /// <summary>Height at a grid point with rivers, canals and roads in it.</summary>
    public double Worked(int node)
    {
        Sample(node);
        return _worked[node];
    }

    private void Sample(int node)
    {
        if (!double.IsNaN(_natural[node])) return;
        P2 p = NodeAt(node);
        Vec3 at = World(p);
        double h = _natural[node] = _ground.At(at, Step).HeightMeters;
        Limits(p, at, out double floor, out double ceiling, out _);
        _worked[node] = Math.Min(Math.Max(h, floor), ceiling);
    }

    /// <summary>Roughly how high the ground is.</summary>
    public double Height(P2 p) => Between(p, null);

    /// <summary>How high the ground should be once the town is built: see <see cref="Settle"/>.</summary>
    public double Design(P2 p)
    {
        double level = Between(p, _design);
        // Near a road the road decides, and between two roads both have a say.
        const double reach = 60;
        double sum = 0, weight = 0;
        _near.Clear();
        Roads.Visit(p, reach, piece =>
        {
            if (double.IsNaN(piece.LevelA)) return;
            P2 d = piece.B - piece.A;
            double span = d.Dot(d), t = span > 1e-9 ? Math.Clamp((p - piece.A).Dot(d) / span, 0, 1) : 0;
            double far = (p - piece.A - d * t).Length;
            if (far > reach) return;
            if (!_near.TryGetValue(piece.Owner, out var best) || far < best.Far)
                _near[piece.Owner] = (far, piece.LevelA + (piece.LevelB - piece.LevelA) * t);
        });
        foreach (var (far, road) in _near.Values)
        {
            double fade = 1 - Geo.Smooth(25, reach, far), w = fade / (far * far + 0.5);
            sum += road * w;
            weight += w;
        }
        const double land = 1.0 / (30 * 30);
        return (sum + level * land) / (weight + land);
    }

    private readonly SortedDictionary<int, (double Far, double Level)> _near = new();

    private double Between(P2 p, double[]? grid)
    {
        double x = p.X / Step + _middle, y = p.Y / Step + _middle;
        int i = Math.Clamp((int)x, 0, Size - 2), j = Math.Clamp((int)y, 0, Size - 2);
        double u = Math.Clamp(x - i, 0, 1), v = Math.Clamp(y - j, 0, 1);
        int n = j * Size + i;
        return (At(n) * (1 - u) + At(n + 1) * u) * (1 - v) + (At(n + Size) * (1 - u) + At(n + Size + 1) * u) * v;

        double At(int node) => grid != null && !double.IsNaN(grid[node]) ? grid[node] : Worked(node);
    }

    /// <summary>Whether the sea may begin somewhere around here, so that only the ground itself can tell.</summary>
    public bool Shore(P2 p)
    {
        int i = Math.Clamp((int)(p.X / Step + _middle), 0, Size - 2), j = Math.Clamp((int)(p.Y / Step + _middle), 0, Size - 2), n = j * Size + i;
        return Math.Min(Math.Min(Worked(n), Worked(n + 1)), Math.Min(Worked(n + Size), Worked(n + Size + 1))) < 3;
    }

    /// <summary>Uphill, as metres of climb per metre.</summary>
    public P2 Slope(P2 p, bool design = true)
    {
        double d = Step;
        double[]? grid = design ? _design : null;
        return new P2((Between(p + new P2(d, 0), grid) - Between(p - new P2(d, 0), grid)) / (2 * d),
                      (Between(p + new P2(0, d), grid) - Between(p - new P2(0, d), grid)) / (2 * d));
    }

    /// <summary>
    /// Decides the shape the town's ground is to have: the lie of the land with its bumps evened
    /// out, over the grid points seen so far.
    /// </summary>
    /// <param name="flats">Yards that have to be level: a middle, a radius, and how far around it eases off.</param>
    public void Settle(IReadOnlyList<(P2 Middle, double Radius, double Ease)> flats)
    {
        const double most = 3.5;                            // of cut or fill
        var grid = (double[])_worked.Clone();
        var next = new double[grid.Length];
        int passes = Math.Clamp((int)Math.Round(1600 / (Step * Step)), 2, 10);
        for (int pass = 0; pass < passes; pass++)
        {
            for (int n = 0; n < grid.Length; n++)
            {
                double h = grid[n];
                next[n] = h;
                int x = n % Size, y = n / Size;
                if (double.IsNaN(h) || h < 0.8 || x == 0 || y == 0 || x == Size - 1 || y == Size - 1) continue;
                double sum = 0, weight = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        double q = grid[n + dy * Size + dx];
                        if (double.IsNaN(q) || q < 0.8) continue;
                        double w = (2 - Math.Abs(dx)) * (2 - Math.Abs(dy));
                        sum += q * w;
                        weight += w;
                    }
                next[n] = Math.Clamp(sum / weight, _worked[n] - most, _worked[n] + most);
            }
            (grid, next) = (next, grid);
        }
        // Water at the door is one thing, water over the doorstep another.
        for (int n = 0; n < grid.Length; n++)
            if (grid[n] >= 0.8) grid[n] = Math.Max(grid[n], 1.5);

        _design = grid;
        foreach (var (middle, radius, ease) in flats)
        {
            double level = Between(middle, grid);
            for (int y = Row(middle.Y - radius - ease); y <= Row(middle.Y + radius + ease); y++)
                for (int x = Row(middle.X - radius - ease); x <= Row(middle.X + radius + ease); x++)
                {
                    int n = y * Size + x;
                    double t = 1 - Geo.Smooth(radius, radius + ease, (NodeAt(n) - middle).Length);
                    if (t > 0 && !double.IsNaN(grid[n]) && grid[n] >= 0.8) grid[n] += (level - grid[n]) * t;
                }
        }
        int Row(double v) => Math.Clamp((int)Math.Round(v / Step) + _middle, 0, Size - 1);
    }

    // ---- Water ------------------------------------------------------------------------------------

    /// <summary>Metres to a lake's edge, negative in it; no more than its surroundings are worked.</summary>
    public double LakeGap(P2 p, out double level)
    {
        double gap = double.MaxValue;
        level = 0;
        if (_lakes.Count == 0) return gap;
        Vec3 at = World(p);
        foreach (Mere lake in _lakes)
            if (lake.Basin.Limits(at, out _, out _, out double edge) && edge < gap)
            {
                gap = edge;
                level = lake.Level;
            }
        return gap;
    }

    /// <summary>In a river, a canal, a lake or the sea, or closer to one than a margin.</summary>
    public bool Wet(P2 p, double margin = 0)
        => Height(p) < 0.4 || Water.Gap(p, margin + 0.01) < margin || LakeGap(p, out _) < margin;

    // ---- What people will stand on ----------------------------------------------------------------

    private void Limits(P2 p, Vec3 at, out double floor, out double ceiling, out double water, int most = int.MaxValue)
    {
        floor = double.NegativeInfinity;
        ceiling = double.PositiveInfinity;
        water = double.NegativeInfinity;
        if (_worksAt[_worksAt.Index(p.X), _worksAt.Index(p.Y)] is { } list)
            foreach (int i in list)
                if (i < most) Apply(_works[i], at, ref floor, ref ceiling, ref water);
        foreach (Mere lake in _lakes) Apply(lake.Basin, at, ref floor, ref ceiling, ref water);

        static void Apply(in Earthwork w, Vec3 at, ref double floor, ref double ceiling, ref double water)
        {
            if (!w.Limits(at, out double lowest, out double highest, out double edge)) return;
            floor = Math.Max(floor, lowest);
            ceiling = Math.Min(ceiling, highest);
            if (edge < 0 && w.Kind is EarthworkKind.River or EarthworkKind.Canal or EarthworkKind.Lake)
                water = Math.Max(water, Math.Min(w.LevelA, w.LevelB));
        }
    }

    /// <summary>
    /// The ground as it will be, by the rules of <see cref="WorkedGround"/> and with every earthwork
    /// dug so far. Where the works leave it no choice the planet need not be asked.
    /// </summary>
    /// <param name="p">Where.</param>
    /// <param name="water">Level of the water standing here, or negative infinity on dry land.</param>
    public double Finished(P2 p, out double water)
    {
        Vec3 at = World(p);
        Limits(p, at, out double floor, out double ceiling, out water);
        double height = floor >= ceiling ? ceiling : Math.Min(Math.Max(_ground.At(at, 1).HeightMeters, floor), ceiling);
        if (height < 0) water = Math.Max(water, 0);
        if (water <= height) water = double.NegativeInfinity;
        return height;
    }

    /// <summary>
    /// How much earth has to go, or to be brought, for the ground to lie at a level: against the land with
    /// its rivers and roads, but before the town. Where the land is even the grid knows whether that is little.
    /// </summary>
    public double Dug(P2 p, double level, bool strict = false)
    {
        double here = Height(p), about = Math.Abs(level - here);
        if (about < 2)
        {
            // A ridge and a gully both look level to a slope, so ask how far the ground strays all round.
            double stray = 0;
            for (int side = -1; side <= 1; side += 2)
                stray = Math.Max(stray, Math.Max(Math.Abs(Height(p + new P2(side * Step, 0)) - here), Math.Abs(Height(p + new P2(0, side * Step)) - here)));
            if (stray < (strict ? 2.5 : 5)) return about;
        }
        return Math.Abs(level - Before(p));
    }

    /// <summary>The ground exactly, with its rivers and roads, but before the town.</summary>
    public double Before(P2 p)
    {
        Vec3 at = World(p);
        Limits(p, at, out double floor, out double ceiling, out _, _given);
        return Math.Min(Math.Max(_ground.At(at, 1).HeightMeters, floor), ceiling);
    }

    /// <summary>The highest and lowest the ground can be at a point, whatever the planet has there.</summary>
    public void Bounds(P2 p, out double lowest, out double highest)
    {
        Limits(p, World(p), out double floor, out highest, out _);
        lowest = Math.Min(floor, highest);
    }
}
