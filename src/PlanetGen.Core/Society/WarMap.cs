using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>
/// The country round one town the way a captain sees it: what can be walked over, what stands in the way,
/// and what grows there. Metres east and north of the market square.
/// </summary>
internal sealed class WarMap
{
    /// <summary>Metres a cell of the grid that ways are felt out on. Hedges are marked wide enough that no step goes over one.</summary>
    private const double Cell = 2, HedgeKept = 1.5, WaterKept = 2.5, WallKept = 1.1;

    private static readonly (int X, int Y, double Cost)[] Steps =
    {
        (1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142), (1, -1, 1.4142), (-1, 1, 1.4142), (-1, -1, 1.4142)
    };

    private readonly SettledLand _land;
    private readonly Lines _hedges, _water, _roads;
    private readonly List<Mere> _lakes;
    private readonly List<Box2> _boxes = new();
    private readonly Buckets _boxAt, _fieldAt;
    private readonly List<(P2[] Corners, Cover Cover, double Heading)> _fields = new();
    private readonly List<(P2 At, double Radius)> _places = new();
    private readonly List<P2> _banks = new();

    public Settlement Town { get; }
    public TownPlan Plan { get; }
    public LocalFrame Frame { get; }
    public double Reach { get; }
    public P2[] Outline { get; }
    public IReadOnlyList<Carriageway> Carriageways { get; }

    public WarMap(SettledLand land, Settlement town, double reach)
    {
        _land = land;
        Town = town;
        Reach = reach;
        Frame = new LocalFrame(town.Position);
        TownPlan? plan = null;
        List<Holding> holdings = null!;
        List<Channel> channels = null!;
        List<Canal> canals = null!;
        List<Carriageway> roads = null!;
        List<Place> places = null!;
        Parallel.Invoke(
            () => plan = land.Towns.Near(town.Position, 10).FirstOrDefault(p => p.Place.Settlement?.Id == town.Id),
            () => holdings = land.Country.Near(town.Position, reach * 0.8),
            () => { channels = land.Rivers.ChannelsNear(town.Position, reach); canals = land.Canals.Near(town.Position, reach); },
            () => roads = land.Roads.Near(town.Position, reach + 1800),
            () => places = land.Country.PlacesNear(town.Position, reach));
        Plan = plan ?? throw new InvalidOperationException($"No plan of {town.Name}.");
        Carriageways = roads;
        _lakes = land.Rivers.LakesNear(town.Position, reach).ToList();
        _hedges = new Lines(reach, 40);
        _water = new Lines(reach, 60);
        _roads = new Lines(reach, 60);
        _boxAt = new Buckets(reach, 40);
        _fieldAt = new Buckets(reach, 80);
        Outline = Plan.Outline.Select(Local).ToArray();

        foreach (Channel c in channels)
            for (int i = 1; i < c.Points.Length; i++)
            {
                if (c.Drowned[i - 1] && c.Drowned[i]) continue;
                P2 a = Local(c.Points[i - 1]), b = Local(c.Points[i]);
                if (!Within(a) && !Within(b)) continue;
                _water.Add(new Lines.Piece(a, b, c.HalfWidth[i - 1], c.HalfWidth[i], c.Level[i - 1], c.Level[i], 0));
                if (i % 2 == 0) { P2 side = (b - a).Unit.Left * (c.HalfWidth[i] + 1); _banks.Add(b + side); _banks.Add(b - side); }
            }
        foreach (Canal c in canals)
            for (int i = 1; i < c.Points.Length; i++)
            {
                P2 a = Local(c.Points[i - 1]), b = Local(c.Points[i]);
                if (Within(a) || Within(b)) _water.Add(new Lines.Piece(a, b, c.HalfWidth, c.HalfWidth, 0, 0, 1));
                P2 side = (b - a).Unit.Left * (c.HalfWidth + 1);
                _banks.Add(b + side);
                _banks.Add(b - side);
            }
        foreach (Carriageway r in roads)
            for (int i = 1; i < r.Points.Length; i++)
            {
                P2 a = Local(r.Points[i - 1]), b = Local(r.Points[i]);
                // A bridge is a way over, and a ferry none.
                if (Within(a) || Within(b)) _roads.Add(new Lines.Piece(a, b, r.HalfWidth, r.HalfWidth, 0, 0, r.Road));
            }
        foreach (Holding h in holdings)
        {
            foreach (Patch p in h.Fields) AddField(p);
            foreach (Boundary b in h.Boundaries) AddHedge(b);
            foreach (Placement b in h.Buildings) AddBox(b);
        }
        foreach (Boundary b in Plan.Boundaries) AddHedge(b);
        foreach (Placement b in Plan.Buildings) AddBox(b);
        foreach (Place p in places)
            if (p.Settlement?.Id != town.Id && p.Kind != PlaceKind.Farm) _places.Add((Local(p.Position), p.BuiltRadius));
    }

    public P2 Local(Vec3 p)
    {
        var (x, y) = Frame.ToLocal(p);
        return new P2(x, y);
    }

    public Vec3 World(P2 p) => Frame.ToWorld(p.X, p.Y);
    public double Height(P2 p, double detail = 12) => _land.Ground.At(World(p), detail).HeightMeters;
    private bool Within(P2 p) => Math.Abs(p.X) < Reach && Math.Abs(p.Y) < Reach;

    private void AddField(Patch p)
    {
        var c = p.Corners.Select(Local).ToArray();
        double x0 = c.Min(q => q.X), x1 = c.Max(q => q.X), y0 = c.Min(q => q.Y), y1 = c.Max(q => q.Y);
        if (x1 < -Reach || x0 > Reach || y1 < -Reach || y0 > Reach) return;
        _fieldAt.Add(_fields.Count, x0, y0, x1, y1);
        _fields.Add((c, p.Cover, p.Heading));
    }

    private void AddHedge(in Boundary b)
    {
        P2 p = Local(b.A), q = Local(b.B);
        if (Within(p) || Within(q)) _hedges.Add(new Lines.Piece(p, q, 0.25, 0.25, 0, 0, 0));
    }

    private void AddBox(in Placement b)
    {
        var (w, d) = Footprint.Of(b.What, b.Length);
        P2 at = Local(b.At);
        if (w <= 0 || !Within(at)) return;
        var box = new Box2(at, Facing(b.Heading), w, d);
        _boxAt.Add(_boxes.Count, at.X - box.Radius, at.Y - box.Radius, at.X + box.Radius, at.Y + box.Radius);
        _boxes.Add(box);
    }

    /// <summary>The direction of a compass heading.</summary>
    public static P2 Facing(double heading) => new(Math.Sin(heading), Math.Cos(heading));
    public static double Heading(P2 way) => Math.Atan2(way.X, way.Y);

    // ---------------------------------------------------------------- what is at a point

    public Cover CoverAt(P2 p, out double heading)
    {
        heading = 0;
        if (Within(p) && _fieldAt[_fieldAt.Index(p.X), _fieldAt.Index(p.Y)] is { } list)
            foreach (int i in list)
            {
                P2[] c = _fields[i].Corners;
                bool inside = true;
                for (int k = 0; k < c.Length && inside; k++)
                {
                    P2 a = c[k], b = c[(k + 1) % c.Length];
                    inside = (b - a).Cross(p - a) >= 0;
                }
                if (!inside) continue;
                heading = _fields[i].Heading;
                return _fields[i].Cover;
            }
        return Cover.Wild;
    }

    /// <summary>Ground that nobody minds an army on, and where no tree stands.</summary>
    public static bool Open(Cover c) => c is Cover.Pasture or Cover.Meadow or Cover.Fallow or Cover.Stubble or Cover.Ploughed or Cover.Dirt;

    public bool Built(P2 p, double margin)
    {
        int x0 = _boxAt.Index(p.X - margin), x1 = _boxAt.Index(p.X + margin), y1 = _boxAt.Index(p.Y + margin);
        for (int y = _boxAt.Index(p.Y - margin); y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (_boxAt[x, y] is { } list)
                    foreach (int i in list) if (_boxes[i].Contains(p, margin)) return true;
        return false;
    }

    public bool Wet(P2 p, double margin)
    {
        if (_water.Gap(p, margin + 0.1) < margin) return true;
        foreach (Mere lake in _lakes)
        {
            P2 d = Local(lake.Center) - p;
            if (d.Length > lake.Radius * 1.7 + margin) continue;
            lake.Basin.Limits(World(p), out _, out _, out double edge);
            if (edge < margin) return true;
        }
        return false;
    }

    public double RoadGap(P2 p, double within) => _roads.Gap(p, within);
    public double HedgeGap(P2 p, double within) => _hedges.Gap(p, within);

    /// <summary>Whether somebody on foot cannot be there. The sea is left to whoever knows how high the ground lies.</summary>
    private bool Shut(P2 p)
    {
        if (_hedges.Gap(p, HedgeKept) < HedgeKept || Built(p, WallKept)) return true;
        return Wet(p, WaterKept) && _roads.Gap(p, 1) > -0.4;
    }

    /// <summary>Whether a piece of ground is free of houses, hedges, roads and water.</summary>
    public bool Free(in Box2 box, double fromRoad)
    {
        if (!Within(box.Middle) || !_hedges.Clear(box, 0.6) || !_water.Clear(box, 10) || !_roads.Clear(box, fromRoad)) return false;
        double r = box.Radius;
        int x1 = _boxAt.Index(box.Middle.X + r), y1 = _boxAt.Index(box.Middle.Y + r);
        for (int y = _boxAt.Index(box.Middle.Y - r); y <= y1; y++)
            for (int x = _boxAt.Index(box.Middle.X - r); x <= x1; x++)
                if (_boxAt[x, y] is { } list)
                    foreach (int i in list) if (_boxes[i].Overlaps(box, -3)) return false;
        foreach (var (at, radius) in _places) if ((at - box.Middle).Length < radius + 160) return false;
        foreach (Mere lake in _lakes) if ((Local(lake.Center) - box.Middle).Length < lake.Radius * 1.7 + r) return false;
        return !InTown(box.Middle, 45 + r);
    }

    /// <summary>Whether a point is inside the wall, or less than some metres outside it.</summary>
    public bool InTown(P2 p, double margin = 0)
    {
        bool inside = false;
        for (int i = 0, j = Outline.Length - 1; i < Outline.Length; j = i++)
        {
            P2 a = Outline[i], b = Outline[j];
            if (margin > 0 && Shape.Distance(p, a, b) < margin) return true;
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    // ---------------------------------------------------------------- finding a way

    /// <summary>The nearest place to draw water, or null.</summary>
    public P2? Bank(P2 from, double within)
    {
        P2? best = null;
        double least = within;
        foreach (P2 b in _banks)
        {
            double d = (b - from).Length;
            if (d < least && !Built(b, 1) && HedgeGap(b, 2) > 1.6) (best, least) = (b, d);
        }
        return best;
    }

    /// <summary>
    /// Feels out a way across country, through the gaps in the hedges and round what grows, from a point to
    /// wherever the search is told to stop. Null if there is none.
    /// </summary>
    /// <param name="goal">Whether a point is the end of it, and what stopping there costs, metres; negative where it is not.</param>
    /// <param name="toward">For a search that knows where it is going: what is left cannot be less than the straight line there.</param>
    /// <param name="around">Something of the army's own to go round.</param>
    public List<P2>? Way(P2 from, Func<P2, double> goal, double margin, P2? toward = null, Box2? around = null)
    {
        double far = margin;
        P2 middle = toward is { } t ? P2.Lerp(from, t, 0.5) : from;
        if (toward is { } end) far += (end - from).Length / 2;
        int n = (int)Math.Ceiling(far / Cell), size = 2 * n + 1;
        var best = new float[size * size];
        var parent = new int[size * size];
        var weight = new float[size * size];          // 0 not looked at yet, infinity shut
        Array.Fill(best, float.PositiveInfinity);
        P2 At(int i) => new(middle.X + (i % size - n) * Cell, middle.Y + (i / size - n) * Cell);
        int start = ((int)Math.Round((from.Y - middle.Y) / Cell) + n) * size + (int)Math.Round((from.X - middle.X) / Cell) + n;
        double Left(int i) => toward is { } to ? (At(i) - to).Length : 0;
        var queue = new PriorityQueue<int, double>();
        best[start] = 0;
        parent[start] = -1;
        queue.Enqueue(start, Left(start));
        var done = new bool[size * size];
        int finish = -1;
        while (queue.TryDequeue(out int i, out _))
        {
            if (done[i]) continue;
            done[i] = true;
            P2 here = At(i);
            if (goal(here) >= 0) { finish = i; break; }
            int x = i % size, y = i / size;
            foreach (var (dx, dy, cost) in Steps)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= size || yy >= size) continue;
                int j = yy * size + xx;
                if (done[j]) continue;
                if (weight[j] == 0) weight[j] = Weigh(At(j));
                float next = best[i] + (float)(cost * Cell) * weight[j];
                if (!(next < best[j])) continue;
                best[j] = next;
                parent[j] = i;
                queue.Enqueue(j, next + Left(j));
            }
        }
        if (finish < 0) return null;
        var path = new List<P2>();
        for (int i = finish; i >= 0; i = parent[i]) path.Add(At(i));
        path.Reverse();
        path[0] = from;
        if (toward is { } last) path[^1] = last;
        return Tighten(path, around);

        float Weigh(P2 p)
        {
            if (around is { } camp && camp.Contains(p) || Shut(p)) return float.PositiveInfinity;
            if (_roads.Gap(p, 2) < 0.4) return 1;
            Cover c = CoverAt(p, out _);
            return Open(c) ? 1.25f : c == Cover.Wild ? 3.2f : 1.9f;
        }
    }

    /// <summary>Pulls a way felt out on the grid straight wherever nothing stands between.</summary>
    private List<P2> Tighten(List<P2> path, Box2? around)
    {
        var result = new List<P2> { path[0] };
        for (int i = 0; i < path.Count - 1;)
        {
            int next = i + 1;
            for (int j = Math.Min(path.Count - 1, i + 40); j > i + 1; j--)
                if (Clear(path[i], path[j]) && !(around is { } camp && camp.DistanceTo(path[i], path[j]) <= 0)) { next = j; break; }
            result.Add(path[next]);
            i = next;
        }
        return result;
    }

    /// <summary>Whether somebody can walk straight from one point to another.</summary>
    public bool Clear(P2 a, P2 b)
    {
        double length = (b - a).Length;
        int steps = Math.Max(1, (int)Math.Ceiling(length / 1.2));
        for (int i = 0; i <= steps; i++) if (Shut(P2.Lerp(a, b, i / (double)steps))) return false;
        return true;
    }

    // ---------------------------------------------------------------- how level it is

    /// <summary>How steep a piece of ground is as a whole, and the lowest point of it.</summary>
    public double Slope(in Box2 box, out double lowest, out double rough)
    {
        Span<double> h = stackalloc double[9];
        lowest = double.MaxValue;
        for (int i = 0; i < 9; i++)
        {
            h[i] = Height(box.At((i % 3 - 1) * box.HalfWidth, (i / 3 - 1) * box.HalfDepth), 14);
            lowest = Math.Min(lowest, h[i]);
        }
        double across = (h[2] + h[5] + h[8] - h[0] - h[3] - h[6]) / 3 / (2 * box.HalfWidth);
        double along = (h[6] + h[7] + h[8] - h[0] - h[1] - h[2]) / 3 / (2 * box.HalfDepth);
        double middle = 0;
        for (int i = 0; i < 9; i++) middle += h[i] / 9;
        rough = 0;
        for (int i = 0; i < 9; i++)
            rough = Math.Max(rough, Math.Abs(h[i] - middle - across * (i % 3 - 1) * box.HalfWidth - along * (i / 3 - 1) * box.HalfDepth));
        return Math.Sqrt(across * across + along * along);
    }
}
