using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Nature;

/// <summary>
/// Where people and water leave no room for wild plants, and where people have planted some.
///
/// Trees cannot ask the ground maps on the graphics card, because those are coarser far away than near
/// and a tree at the edge of a field would come and go. So the same shapes are kept here, and every
/// plant is tested against them once, when its piece of country is sown.
/// </summary>
public sealed class WorkedLand
{
    private const double Cell = 128;

    public enum What { Way, River, Canal, Pool, Lake, Building }

    /// <summary>A strip, or a round thing where both ends are one. Metres in the frame of <see cref="Near"/>.</summary>
    public readonly record struct Strip(What What, double Ax, double Ay, double Bx, double By, double HalfA, double HalfB,
                                        double Quick, int Seed)
    {
        /// <summary>Metres from the edge, negative inside.</summary>
        public double Edge(double x, double y)
        {
            double dx = Bx - Ax, dy = By - Ay, span = dx * dx + dy * dy;
            double t = span > 1e-6 ? Math.Clamp(((x - Ax) * dx + (y - Ay) * dy) / span, 0, 1) : 0;
            double ex = x - Ax - dx * t, ey = y - Ay - dy * t, half = HalfA + (HalfB - HalfA) * t;
            if (What == What.Lake) half *= Earthwork.Outline(Math.Atan2(ey, ex), Seed);
            return Math.Sqrt(ex * ex + ey * ey) - half;
        }
    }

    /// <summary>Ground under one cover, or a whole town.</summary>
    public sealed record Area(Cover Cover, bool Town, double[] X, double[] Y, Patch? Patch)
    {
        public bool Holds(double x, double y, double margin = 0)
        {
            bool inside = false;
            int n = X.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
                if (Y[i] > y != Y[j] > y && x < (X[j] - X[i]) * (y - Y[i]) / (Y[j] - Y[i]) + X[i]) inside = !inside;
            if (inside || margin <= 0) return inside;
            for (int i = 0, j = n - 1; i < n; j = i++)
                if (new Strip(What.Way, X[j], Y[j], X[i], Y[i], margin, margin, 0, 0).Edge(x, y) < 0) return true;
            return false;
        }
    }

    private readonly Dictionary<(int, int), (List<int> Strips, List<int> Areas, List<int> Hedges)> _cells = new();
    private readonly List<Strip> _strips = new();
    private readonly List<Area> _areas = new();
    private readonly List<Boundary> _hedges = new();

    public LocalFrame Frame { get; }
    /// <summary>How far from the origin of the frame it is complete, metres.</summary>
    public double Range { get; }
    public IReadOnlyList<Swamp> Swamps { get; }

    public WorkedLand(LocalFrame frame, double range, IEnumerable<Holding> holdings, IEnumerable<TownPlan> plans, IEnumerable<Carriageway> roads,
                      IEnumerable<Canal> canals, IEnumerable<Channel> channels, IEnumerable<Mere> lakes, IReadOnlyList<Swamp> swamps,
                      IEnumerable<Patch>? cleared = null)
    {
        Frame = frame;
        Range = range;
        Swamps = swamps;
        void Line(What what, Vec3 a, Vec3 b, double halfA, double halfB, double quick = 0, int seed = 0)
        {
            var (ax, ay) = frame.ToLocal(a);
            var (bx, by) = frame.ToLocal(b);
            int id = _strips.Count;
            _strips.Add(new Strip(what, ax, ay, bx, by, halfA, halfB, quick, seed));
            double r = Math.Max(halfA, halfB) * (what == What.Lake ? 1.75 : 1) + 12;
            Enter(Math.Min(ax, bx) - r, Math.Min(ay, by) - r, Math.Max(ax, bx) + r, Math.Max(ay, by) + r, c => c.Strips.Add(id));
        }
        void Ground(Cover cover, bool town, Vec3[] corners, Patch? patch)
        {
            if (corners.Length < 3) return;
            var at = corners.Select(frame.ToLocal).ToArray();
            int id = _areas.Count;
            _areas.Add(new Area(cover, town, at.Select(p => p.X).ToArray(), at.Select(p => p.Y).ToArray(), patch));
            Enter(at.Min(p => p.X) - 8, at.Min(p => p.Y) - 8, at.Max(p => p.X) + 8, at.Max(p => p.Y) + 8, c => c.Areas.Add(id));
        }
        void Building(Placement b)
        {
            var (w, d) = Footprint.Of(b.What, b.Length);
            Vec3.TangentFrame(b.At, out Vec3 east, out Vec3 north);
            Vec3 front = east * Math.Cos(b.Heading) - north * Math.Sin(b.Heading);
            double half = Math.Max(0, 0.5 * (w - d)) / Geo.Radius;
            Line(What.Building, (b.At - front * half).Normalized(), (b.At + front * half).Normalized(), 0.5 * d + 2, 0.5 * d + 2);
        }
        void Street(Lane lane)
        {
            for (int i = 1; i < lane.Points.Length; i++) Line(What.Way, lane.Points[i - 1], lane.Points[i], lane.HalfWidth, lane.HalfWidth);
        }
        void Edges(IEnumerable<Boundary> boundaries)
        {
            foreach (Boundary b in boundaries.Where(b => b.What == Structure.Hedge))
            {
                var (ax, ay) = frame.ToLocal(b.A);
                var (bx, by) = frame.ToLocal(b.B);
                int id = _hedges.Count;
                _hedges.Add(b);
                Enter(Math.Min(ax, bx), Math.Min(ay, by), Math.Max(ax, bx), Math.Max(ay, by), c => c.Hedges.Add(id));
            }
        }

        foreach (Carriageway road in roads.Concat(holdings.SelectMany(h => h.Byways)))
            for (int i = 1; i < road.Points.Length; i++) Line(What.Way, road.Points[i - 1], road.Points[i], road.HalfWidth + 0.8, road.HalfWidth + 0.8);
        foreach (Canal canal in canals)
            for (int i = 1; i < canal.Points.Length; i++) Line(What.Canal, canal.Points[i - 1], canal.Points[i], canal.HalfWidth, canal.HalfWidth);
        foreach (Channel c in channels)
            for (int i = 1; i < c.Points.Length; i++)
            {
                if (c.Drowned[i - 1] && c.Drowned[i]) continue;
                double fall = (c.Level[i - 1] - c.Level[i]) / Math.Max(1, Geo.Meters(c.Points[i - 1], c.Points[i]));
                Line(What.River, c.Points[i - 1], c.Points[i], c.HalfWidth[i - 1], c.HalfWidth[i], Math.Clamp(fall * 60, 0, 1));
            }
        foreach (Mere lake in lakes) Line(What.Lake, lake.Center, lake.Center, lake.Radius, lake.Radius, 0, lake.Seed);
        foreach (Pool pool in swamps.SelectMany(s => s.Pools)) Line(What.Pool, pool.A, pool.B, pool.Half, pool.Half);

        // First, for the first to claim a spot has it: no crops stand where a camp is to be.
        foreach (Patch p in cleared ?? []) Ground(p.Cover, false, p.Corners, p);
        foreach (Holding h in holdings)
        {
            foreach (Patch p in h.Fields) Ground(p.Cover, false, p.Corners, p);
            foreach (Placement b in h.Buildings) Building(b);
            Edges(h.Boundaries);
        }
        foreach (TownPlan plan in plans)
        {
            foreach (Patch p in plan.Patches) Ground(p.Cover, false, p.Corners, p);
            foreach (Placement b in plan.Buildings) Building(b);
            foreach (Lane lane in plan.Streets) Street(lane);
            Edges(plan.Boundaries);
            foreach (Earthwork w in plan.Earthworks.Where(w => w.Kind == EarthworkKind.Lake)) Line(What.Lake, w.A, w.A, w.HalfA, w.HalfA, 0, w.Seed);
            Ground(Cover.Dirt, true, plan.Outline, null);
        }
        // Last, so that whatever else is there has the better claim.
        foreach (Patch p in plans.SelectMany(t => t.Pastures)) Ground(p.Cover, false, p.Corners, p);
    }

    private void Enter(double x0, double y0, double x1, double y1, Action<(List<int> Strips, List<int> Areas, List<int> Hedges)> put)
    {
        for (int x = (int)Math.Floor(x0 / Cell); x <= (int)Math.Floor(x1 / Cell); x++)
        for (int y = (int)Math.Floor(y0 / Cell); y <= (int)Math.Floor(y1 / Cell); y++)
        {
            if (!_cells.TryGetValue((x, y), out var cell)) _cells[(x, y)] = cell = (new(), new(), new());
            put(cell);
        }
    }

    /// <summary>Everything within a square about a point.</summary>
    public Neighbourhood Near(Vec3 at, double half)
    {
        var (x, y) = Frame.ToLocal(at);
        var strips = new SortedSet<int>();
        var areas = new SortedSet<int>();
        var hedges = new SortedSet<int>();
        for (int i = (int)Math.Floor((x - half) / Cell); i <= (int)Math.Floor((x + half) / Cell); i++)
        for (int j = (int)Math.Floor((y - half) / Cell); j <= (int)Math.Floor((y + half) / Cell); j++)
            if (_cells.TryGetValue((i, j), out var cell))
            {
                strips.UnionWith(cell.Strips);
                areas.UnionWith(cell.Areas);
                hedges.UnionWith(cell.Hedges);
            }
        return new Neighbourhood(Frame, strips.Select(i => _strips[i]).ToArray(), areas.Select(i => _areas[i]).ToArray(),
                                 hedges.Select(i => _hedges[i]).ToArray(),
                                 Swamps.Where(s => Geo.Meters(s.Center, at) < s.Radius * 1.4 + half * 1.5).ToArray());
    }

    /// <summary>What a plant might stand in.</summary>
    /// <param name="Way">Metres to the edge of a road, a lane, a street or a house.</param>
    /// <param name="Water">Metres to the edge of the nearest fresh water, negative in it.</param>
    /// <param name="Quick">0 still water .. 1 rapids, for that water.</param>
    /// <param name="Pool">Whether that water is a swamp's.</param>
    /// <param name="Field">A field, a yard or a town.</param>
    public readonly record struct Spot(double Way, double Water, double Quick, bool Pool, Area? Field);

    public sealed record Neighbourhood(LocalFrame Frame, Strip[] Strips, Area[] Areas, Boundary[] Hedges, Swamp[] Swamps)
    {
        public Spot At(Vec3 p, double margin = 1.5)
        {
            if (Strips.Length == 0 && Areas.Length == 0) return new Spot(1000, 1000, 0, false, null);
            var (x, y) = Frame.ToLocal(p);
            double way = 1000, water = 1000, quick = 0;
            bool pool = false;
            foreach (Strip s in Strips)
            {
                double edge = s.Edge(x, y);
                if (s.What is What.Way or What.Building) way = Math.Min(way, edge);
                else if (edge < water) (water, quick, pool) = (edge, s.Quick, s.What == What.Pool);
            }
            Area? field = null;
            foreach (Area a in Areas)
                if (a.Holds(x, y, margin) && (field is null || field.Town)) field = a;
            return new Spot(way, water, quick, pool, field);
        }
    }
}
