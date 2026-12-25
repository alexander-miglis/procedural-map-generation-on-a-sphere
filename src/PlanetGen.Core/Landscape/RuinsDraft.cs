using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>
/// The drawing board for one ruin. Metres from the middle: x to the right and y forward for somebody
/// who stands in the middle and looks out of the gate; turns are clockwise from there.
///
/// Whatever is put down has to find ground it can stand on, dry and not too steep, and free of what was
/// put there before. What has a floor gets the ground evened out under it.
/// </summary>
internal sealed class RuinDraft
{
    /// <summary>How deep the renderer carries walls below their foot, less a little.</summary>
    private const double Footing = 2.0;

    /// <summary>A rectangle on the board.</summary>
    internal readonly record struct Plot(double X, double Y, double Turn, double HalfWidth, double HalfDepth)
    {
        public (double X, double Y) Corner(double across, double along)
        {
            double s = Math.Sin(Turn), c = Math.Cos(Turn), a = across * HalfWidth, b = along * HalfDepth;
            return (X + a * c + b * s, Y - a * s + b * c);
        }

        public double Reach => Math.Sqrt(HalfWidth * HalfWidth + HalfDepth * HalfDepth);

        /// <summary>Whether two come closer than a gap. Separating axes: the sides of either.</summary>
        public bool Meets(in Plot o, double gap)
        {
            double dx = o.X - X, dy = o.Y - Y, reach = Reach + o.Reach + gap;
            return dx * dx + dy * dy < reach * reach && !Parted(this, o, dx, dy, gap) && !Parted(o, this, dx, dy, gap);
        }

        private static bool Parted(in Plot a, in Plot b, double dx, double dy, double gap)
        {
            double s = Math.Sin(a.Turn), c = Math.Cos(a.Turn), turn = b.Turn - a.Turn, ts = Math.Abs(Math.Sin(turn)), tc = Math.Abs(Math.Cos(turn));
            return Math.Abs(dx * c - dy * s) > a.HalfWidth + b.HalfWidth * tc + b.HalfDepth * ts + gap
                || Math.Abs(dx * s + dy * c) > a.HalfDepth + b.HalfWidth * ts + b.HalfDepth * tc + gap;
        }
    }

    private sealed record Piece(Structure What, Plot Plot, double Level, bool Evened, bool Main, int Seed, int Dug);

    private readonly WorkedGround _ground;
    private readonly bool _wooded;
    private readonly List<Piece> _pieces = new();
    private readonly List<Plot> _trodden = new();
    private LocalFrame _frame;

    public Vec3 Middle { get; }
    public int Seed { get; }
    public double Facing { get; private set; }

    /// <summary>What was dug for it.</summary>
    public List<Earthwork> Earthworks { get; } = new();
    public List<Patch> Grounds { get; } = new();
    /// <summary>Where one walks about in it.</summary>
    public List<(double X, double Y)[]> Walks { get; } = new();
    /// <summary>Where the way from outside arrives.</summary>
    public (double X, double Y) Gate { get; private set; }

    /// <param name="ground">With the rivers and lakes in it. This digs in it as well.</param>
    /// <param name="wooded">Whether trees would stand there if nobody kept them off.</param>
    public RuinDraft(Vec3 middle, int seed, WorkedGround ground, bool wooded)
    {
        Middle = middle;
        Seed = seed;
        _ground = ground;
        _wooded = wooded;
        Face(0);
    }

    public int Count => _pieces.Count;

    public double Luck(int n) => Geo.Hash(Seed, n, 611);

    /// <summary>Turns the board. Only before anything stands on it.</summary>
    public void Face(double heading)
    {
        Facing = heading;
        _frame = new LocalFrame(Middle, Geo.Offset(Middle, heading + Math.PI / 2, 1000) - Middle);
    }

    public Vec3 World(double x, double y) => _frame.ToWorld(x, y);

    public double Height(double x, double y, double detail = 6) => _ground.At(World(x, y), detail).HeightMeters;

    public bool Dry(double x, double y)
        => _ground.At(World(x, y), 4, out double water).HeightMeters > 1 && double.IsNegativeInfinity(water);

    // ---------------------------------------------------------------- putting things down

    /// <summary>These have floors to walk on, or stand so square that a slope under them would show.</summary>
    private static bool Floored(Structure what) => what is Structure.Pyramid or Structure.StepPyramid or Structure.Pylon or Structure.ColumnHall
        or Structure.TemplePyramid or Structure.TempleTower or Structure.TempleGallery or Structure.RuinedKeep or Structure.RuinedGate or Structure.RuinedAbbey
        or Structure.RuinedChapel or Structure.RuinedTower or Structure.ColumnTemple or Structure.Amphitheatre or Structure.StoneCircle or Structure.StoneShip
        or Structure.MossGate or Structure.Colonnade;

    /// <summary>The most the ground may differ under one, metres.</summary>
    private static double MostUneven(Structure what, in Plot plot) => what switch
    {
        Structure.RockTomb => 7,
        Structure.Rubble or Structure.FallenColumn => 1.3,
        Structure.Barrow => 2.6,
        Structure.Sphinx => 1.9,
        _ when Floored(what) => Math.Clamp(0.14 * (plot.HalfWidth + plot.HalfDepth), 2.2, 6),
        _ => Footing
    };

    /// <summary>Puts something down if it can stand there.</summary>
    /// <param name="turn">Which way its front faces, clockwise from straight out of the gate.</param>
    /// <param name="main">Whether the place is nothing without it.</param>
    /// <param name="gap">Least distance to its neighbours, metres.</param>
    /// <param name="set">Height of its foot, for what has to line up with the next one whatever the ground does.</param>
    public bool Put(Structure what, double x, double y, double turn = 0, bool main = false, double gap = 0.5, double? set = null)
    {
        var (width, depth) = Footprint.Of(what);
        var plot = new Plot(x, y, turn, width / 2, depth / 2);
        foreach (Piece o in _pieces) if (o.Plot.Meets(plot, gap)) return false;
        foreach (Plot walk in _trodden) if (walk.Meets(plot, 0.2)) return false;
        if (!Feel(plot, out double low, out double high, out double middle)) return false;
        if (set is { } line ? low < line - Footing || high > line + 1.5 : high - low > MostUneven(what, plot)) return false;

        double level = set ?? Math.Min(middle, low + Footing - 0.3);
        bool evened = set == null && Floored(what) && high - low > 0.4;
        if (what == Structure.RockTomb)
        {
            // Cut into the hillside: the doorway stands at the foot of it.
            var (fx, fy) = plot.Corner(0, 1);
            level = Height(fx, fy, 3) + 0.1;
        }
        else if (evened)
        {
            level = (low + high) / 2;
            // Next to another floor it has to be nearly as high, or the lower one would undermine it.
            foreach (Piece o in _pieces)
            {
                if (!o.Evened) continue;
                double between = Math.Max(0, Math.Sqrt((o.Plot.X - x) * (o.Plot.X - x) + (o.Plot.Y - y) * (o.Plot.Y - y)) - o.Plot.Reach - plot.Reach - 3), most = 0.7 + 0.2 * between;
                level = Math.Clamp(level, o.Level - most, o.Level + most);
            }
            if (Math.Abs(level - (low + high) / 2) > 2.5) return false;
            double half = Math.Min(plot.HalfWidth, plot.HalfDepth), longer = Math.Abs(plot.HalfWidth - plot.HalfDepth);
            var (ax, ay) = plot.HalfWidth > plot.HalfDepth ? plot.Corner(-longer / plot.HalfWidth, 0) : plot.Corner(0, -longer / plot.HalfDepth);
            var (bx, by) = plot.HalfWidth > plot.HalfDepth ? plot.Corner(longer / plot.HalfWidth, 0) : plot.Corner(0, longer / plot.HalfDepth);
            // Round at both ends, so wide enough that the corners are on it.
            double across = half * 1.42 + 1.2;
            var terrace = new Earthwork(EarthworkKind.Terrace, World(ax, ay), World(bx, by), level, level, across, across, 0.2, 12 + 5 * (high - low));
            Earthworks.Add(terrace);
            _ground.Add(terrace);
        }
        else if (set == null && Floored(what)) level = high;
        _pieces.Add(new Piece(what, plot, level, evened, main, Seed + _pieces.Count * 7919, Earthworks.Count));
        return true;
    }

    /// <summary>The first of several places that will do, and where one stands before its door; null if none does.</summary>
    public (double X, double Y)? PutAt(Structure what, ReadOnlySpan<(double X, double Y, double Turn)> places, bool main = false)
    {
        double before = Footprint.Of(what).Depth / 2 + 1.5;
        foreach (var (x, y, turn) in places)
            if (Put(what, x, y, turn, main)) return (x + before * Math.Sin(turn), y + before * Math.Cos(turn));
        return null;
    }

    /// <summary>What has come down since, lying about in a ring.</summary>
    public void Strew(Structure what, int count, double inner, double outer, int salt, double x = 0, double y = 0)
    {
        for (int i = 0; i < count; i++)
            for (int again = 0; again < 3; again++)
            {
                double a = 2 * Math.PI * Geo.Hash(Seed, salt * 64 + i * 4 + again, 612), r = inner + (outer - inner) * Math.Sqrt(Geo.Hash(Seed, salt * 64 + i * 4 + again, 613));
                if (Put(what, x + r * Math.Sin(a), y + r * Math.Cos(a), 2 * Math.PI * Geo.Hash(Seed, salt * 64 + i, 614))) break;
            }
    }

    /// <summary>How far forward any of a kind reaches.</summary>
    public double Farthest(Structure what) => _pieces.Where(p => p.What == what).Select(p => p.Plot.Y + p.Plot.HalfDepth).DefaultIfEmpty(0).Max();

    private bool Feel(in Plot plot, out double low, out double high, out double middle)
    {
        (low, high, middle) = (double.MaxValue, double.MinValue, 0);
        int n = Math.Max(plot.HalfWidth, plot.HalfDepth) > 9 ? 4 : 2;
        int count = 0;
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                // Corners and middle will do for the small; the large are felt all over.
                if ((i + j) % 2 != 0) continue;
                var (x, y) = plot.Corner(2.0 * i / n - 1, 2.0 * j / n - 1);
                double h = _ground.At(World(x, y), 2, out double water).HeightMeters;
                if (h < 1 || !double.IsNegativeInfinity(water)) return false;
                low = Math.Min(low, h);
                high = Math.Max(high, h);
                middle += h;
                count++;
            }
        middle /= count;
        return true;
    }

    // ---------------------------------------------------------------- walking about

    /// <summary>A trodden path. Nothing put down later will stand on it.</summary>
    public void Walk(params (double X, double Y)[] line)
    {
        Walks.Add(line);
        for (int i = 1; i < line.Length; i++)
        {
            double dx = line[i].X - line[i - 1].X, dy = line[i].Y - line[i - 1].Y;
            _trodden.Add(new Plot((line[i].X + line[i - 1].X) / 2, (line[i].Y + line[i - 1].Y) / 2, Math.Atan2(dx, dy), 0.9, Math.Sqrt(dx * dx + dy * dy) / 2));
        }
    }

    /// <summary>Where one comes in. The first walk should begin there.</summary>
    public void Enter(double x, double y) => Gate = (x, y);

    public void Cover(Cover cover, double x0, double y0, double x1, double y1)
        => Grounds.Add(new Patch(cover, [World(x0, y0), World(x1, y0), World(x1, y1), World(x0, y1)], Facing, Seed + Grounds.Count));

    /// <summary>Ground kept open by sheep: no trees on it. Where there is little to keep back it is left as it is but for those, or it would show as a patch.</summary>
    public void Clearing(double radius)
    {
        if (radius <= 0) return;
        // Grazing leaves off by and by, nowhere in a corner.
        var edge = new Vec3[28];
        double p = 6.28 * Luck(900), q = 6.28 * Luck(901), s = 6.28 * Luck(902);
        for (int i = 0; i < edge.Length; i++)
        {
            double a = -i * 2 * Math.PI / edge.Length, r = radius * (1 + 0.10 * Math.Sin(2 * a + p) + 0.07 * Math.Sin(3 * a + q) + 0.05 * Math.Sin(5 * a + s));
            edge[i] = World(r * Math.Sin(a), r * Math.Cos(a));
        }
        // Under whatever paving there is.
        Grounds.Insert(0, new Patch(_wooded ? Landscape.Cover.Pasture : Landscape.Cover.Wild, edge, Facing, Seed));
    }

    // ---------------------------------------------------------------- handing it over

    /// <summary>Radius of a circle about the middle with everything in it.</summary>
    public double Extent => _pieces.Count == 0 ? 0 : _pieces.Max(p => Math.Sqrt(p.Plot.X * p.Plot.X + p.Plot.Y * p.Plot.Y) + p.Plot.Reach);

    /// <summary>
    /// Everything as it will stand. Later digging may have taken the ground from under something; a stone
    /// more or less is no matter, but null if it was what the place is about.
    /// </summary>
    public List<Placement>? Finish(Culture culture)
    {
        var standing = new List<Placement>();
        foreach (Piece p in _pieces)
        {
            // Only what was dug after it can have made a difference.
            bool settled = Earthworks.Skip(p.Dug).All(w => Geo.Meters((w.A + w.B).Normalized(), World(p.Plot.X, p.Plot.Y)) > w.Extent + p.Plot.Reach);
            bool firm = settled || (Feel(p.Plot, out double low, out double high, out _) && p.Level - low < Footing + 0.1
                                    && high - p.Level < (p.What == Structure.RockTomb ? 7 : Floored(p.What) ? 1.2 : 1.6));
            if (firm) standing.Add(new Placement(p.What, World(p.Plot.X, p.Plot.Y), Facing + p.Plot.Turn, p.Level, 0, p.Seed & 0xFFFFFF, culture));
            else if (p.Main) return null;
        }
        return standing;
    }

    /// <summary>The walks as tracks that lie on the ground as it is.</summary>
    public List<Carriageway> Tracks(double half)
    {
        var tracks = new List<Carriageway>();
        foreach (var line in Walks)
        {
            var points = new List<Vec3> { World(line[0].X, line[0].Y) };
            for (int i = 1; i < line.Length; i++)
            {
                double dx = line[i].X - line[i - 1].X, dy = line[i].Y - line[i - 1].Y;
                int steps = Math.Max(1, (int)Math.Round(Math.Sqrt(dx * dx + dy * dy) / 9));
                for (int k = 1; k <= steps; k++) points.Add(World(line[i - 1].X + dx * k / steps, line[i - 1].Y + dy * k / steps));
            }
            int road = -2 - (int)(Geo.Hash(Seed, tracks.Count, 615) * 2e9);
            tracks.Add(new Carriageway(road, 0, points.ToArray(), points.Select(p => _ground.At(p, 4).HeightMeters).ToArray(), new bool[points.Count], half, RoadGrade.Track, [], []));
        }
        return tracks;
    }
}
