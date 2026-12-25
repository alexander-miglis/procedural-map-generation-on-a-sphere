using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>A lake that has found its place on the ground.</summary>
public sealed record Mere(Vec3 Center, double Level, double Radius, double Depth, int Seed)
{
    /// <summary>What the country around makes the shores like.</summary>
    public Valley Shore { get; init; } = new(0.22, 0.06, Math.Clamp(Radius * 0.5, 80, 900));

    public Earthwork Basin => new(EarthworkKind.Lake, Center, Center, Level, Level, Radius, Radius,
                                  Depth, Shore.Reach, Seed, Shore.Bank, Shore.Bank, Shore.Levee);
}

/// <summary>
/// How the land beside water is shaped to meet it: how steeply it may rise, how steeply it may fall
/// away, how wide the meadows are before it does, and how far out it is touched. Taken from the land that is there, because the same easy
/// slope everywhere ends in a cliff wherever a river runs below a hillside.
/// </summary>
public readonly record struct Valley(double Bank, double Levee, double Reach, double Plain = 0)
{
    private const double Beside = 110;

    /// <summary>From the height above the water, on the worse side, a hundred metres off.</summary>
    /// <param name="slope">
    /// How steeply the land goes on rising behind that. A hillside keeps its slope down to the water; a
    /// plain the river lies deep below has been worn back to easy valley sides, not cut with a knife.
    /// </param>
    public static Valley Of(double rise, double fall, double least, double plain = 0, double slope = 1.3)
    {
        // The easy side, unless that would not reach the top before the works end.
        double easy = Math.Max(0.30 + 1.1 * Math.Max(0, slope), 3.3 * rise / Math.Max(1250 - 2 * plain, 500));
        double bank = Math.Clamp(Math.Min(rise / Beside, easy), 0.30, 1.3), levee = Math.Clamp(fall / Beside, 0.10, 0.8);
        // The limits steepen towards the reach. Far enough out, they are still easy where the land meets them.
        return new Valley(bank, levee, Math.Clamp(Math.Max(3.3 * rise / bank + 2 * plain, 2.2 * fall / levee), least + plain, 1300), plain);
    }

    public static Valley At(IGround ground, Vec3 p, Vec3 ahead, double level, double half, double least, double plain)
    {
        Vec3 side = p.Cross(ahead - p);
        if (side.LengthSquared < 1e-24) return new Valley(0.30, 0.10, least + plain, plain);
        side = side.Normalized() * ((half + plain + Beside) / Geo.Radius);
        double left = ground.At((p + side).Normalized(), 120).HeightMeters - level;
        double right = ground.At((p - side).Normalized(), 120).HeightMeters - level;
        // The higher side decides. Behind it, does the land go on up, or was that the edge of a plain?
        double rise = Math.Max(left, right), slope = 0;
        if (rise > 12)
        {
            const double Behind = 420;
            Vec3 far = (left > right ? side : side * -1.0) * ((half + plain + Beside + Behind) / (half + plain + Beside));
            slope = (ground.At((p + far).Normalized(), 160).HeightMeters - level - rise) / Behind;
        }
        return Of(Math.Max(0, rise), Math.Max(0, -Math.Min(left, right)), least, plain, slope);
    }
}

/// <summary>
/// A few kilometres of river as it runs on the ground, upstream end first. Where it is drowned it has
/// reached the sea, or an arm of it, and there is nothing to dig and no bank to raise.
/// </summary>
public sealed record Channel(int River, Vec3[] Points, double[] Level, double[] HalfWidth, bool[] Drowned, Valley[] Valley);

/// <summary>
/// Every river on the planet, with a surface that only ever goes down.
///
/// Known everywhere at waypoints a few kilometres apart, because where a river stands at one place
/// depends on everything upstream of it. The course between two waypoints is found when asked for.
/// </summary>
public sealed class RiverNetwork
{
    private sealed class River
    {
        public required Vec3[] Points;
        public required double[] Level;
        public required double[] Half;
        public int Seed;
        public (int River, int Point) Joins = (-1, 0);
    }

    private readonly IGround _ground;
    private readonly List<River> _rivers = new();
    private readonly SphereIndex<(int River, int Reach)> _reaches = new(60_000);
    private readonly SphereIndex<Mere> _lakes = new(60_000);
    private readonly List<(int River, int Point)> _sinks = new();
    private readonly Dictionary<(int, int), Lazy<List<Vec3>>> _paths = new();
    private readonly Dictionary<(int, int), Lazy<Channel>> _traced = new();
    private readonly SimplexNoise3D _bends;

    public int RiverCount => _rivers.Count;
    public IReadOnlyList<Mere> Lakes { get; }

    /// <param name="planet">The planet the rivers are on.</param>
    /// <param name="ground">The drawn ground they have to run over.</param>
    /// <param name="polylines">
    /// Source-to-mouth chains. One that ends at a junction must come after the river it joins, which
    /// is the order <see cref="Planet.BuildRiverPolylines"/> gives them in.
    /// </param>
    public RiverNetwork(Planet planet, IReadOnlyList<RiverPolyline> polylines, IGround ground)
    {
        _ground = ground;
        _bends = new SimplexNoise3D(planet.Options.Seed * 53 + 9);
        var settled = new (Vec3[] Points, double[] Ground)[polylines.Count];
        Parallel.For(0, polylines.Count, i => settled[i] = FindLowGround(polylines[i].Points));

        var known = new SphereIndex<(int River, int Point)>(40_000);
        for (int i = 0; i < polylines.Count; i++)
        {
            var (points, floor) = settled[i];
            int n = points.Length;

            // Water that has come down to the sea has arrived. The planet's own rivers do not know of
            // every bay, and used to climb out on the other side.
            for (int k = 1; k + 1 < n; k++)
                if (floor[k] < -1)
                {
                    n = k + 1;
                    points = points[..n];
                    floor = floor[..n];
                    break;
                }

            // Coming within reach of a river that lies lower, it runs into that one there, and does
            // not go on beside it to a mouth of its own.
            for (int k = 3; k + 1 < n; k++)
            {
                double own = floor[k] - 1.2;
                if (!known.Near(points[k], 5000).Any(x => _rivers[x.Item.River].Level[x.Item.Point] <= own)) continue;
                n = k + 1;
                points = points[..n];
                floor = floor[..n];
                break;
            }
            var half = new double[n];
            for (int k = 0; k < n; k++)
                half[k] = 0.5 * (4 + 420 * Math.Pow(polylines[i].Strength[Math.Min(k, polylines[i].Strength.Length - 1)], 1.6))
                        * Geo.Smooth(-3, 5, k);

            // Join the river this one runs into, at the water level it has there.
            double mouth = 0;
            double above = n > 1 ? Math.Max(floor[^1], floor[^2]) : floor[^1];
            var join = known.Near(points[^1], 25_000).Where(x => _rivers[x.Item.River].Level[x.Item.Point] <= above)
                            .OrderBy(x => x.Meters).FirstOrDefault();
            if (join.At.LengthSquared > 0)
            {
                points[^1] = join.At;
                mouth = _rivers[join.Item.River].Level[join.Item.Point];
            }
            else if (floor[^1] > 0 && NearestSea(points[^1]) is { } sea)
            {
                points = points.Append(sea).ToArray();
                floor = floor.Append(0).ToArray();
                half = half.Append(half[^1]).ToArray();
                n++;
            }

            var level = new double[n];
            double left = 0;
            var remaining = new double[n];
            const double fall = 0.00004;                    // 4 cm a kilometre, a lazy lowland river
            for (int k = n - 2; k >= 0; k--)
            {
                // A hollow that lies lower than where the water has to get to is a trap: it would have
                // to be carried across on a dike. Then it keeps to the lowest ground that is high enough.
                double need = mouth + fall * (left + Geo.Meters(points[k], points[k + 1])) + 1.2;
                if (mouth > 0 && floor[k] < need - 3) (points[k], floor[k]) = LeastAbove(need, points[k], floor[k]);
                remaining[k] = left += Geo.Meters(points[k], points[k + 1]);
            }

            // Sometimes there is no such ground, because the river has come down into a basin far below
            // the one it was to join. Then it ends there, in a lake without an outlet.
            int trap = -1;
            for (int k = 1; k + 1 < n && trap < 0; k++)
                if (mouth > 0 && floor[k] > 2 && floor[k] < mouth + fall * remaining[k] - 15) trap = k;
            if (trap > 0)
            {
                while (trap + 2 < n && floor[trap + 1] < floor[trap] && floor[trap + 1] > 2) trap++;
                n = trap + 1;
                points = points[..n];
                floor = floor[..n];
                half = half[..n];
                level = new double[n];
                for (int k = 0; k < n; k++) remaining[k] -= remaining[trap];
                mouth = floor[^1] - 1.2;
                join = default;
                _sinks.Add((_rivers.Count, trap));
            }
            bool tidal = false;
            for (int k = 0; k < n; k++)
            {
                // Once through ground that lies under the sea, the rest of the way is an inlet.
                if (tidal |= floor[k] < -1) { level[k] = 0; continue; }
                double here = floor[k] - 1.2;
                if (k > 0) here = Math.Min(here, level[k - 1] - fall * (remaining[k - 1] - remaining[k]));
                level[k] = Math.Max(here, mouth + fall * remaining[k]);
            }
            level[^1] = mouth;

            var river = new River { Points = points, Level = level, Half = half, Seed = planet.Options.Seed * 97 + i };
            if (join.At.LengthSquared > 0) river.Joins = join.Item;
            _rivers.Add(river);
            for (int k = 0; k < n; k++) known.Add(points[k], (i, k));
        }

        Lakes = PlaceLakes(planet, known);
        foreach (Mere lake in Lakes) _lakes.Add(lake.Center, lake);
        for (int i = 0; i < _rivers.Count; i++)
            for (int k = 0; k + 1 < _rivers[i].Points.Length; k++)
                _reaches.Add((_rivers[i].Points[k] + _rivers[i].Points[k + 1]).Normalized(), (i, k));
    }

    /// <summary>Moves each waypoint to the lowest ground nearby: water would have found it.</summary>
    private (Vec3[], double[]) FindLowGround(Vec3[] course)
    {
        var points = (Vec3[])course.Clone();
        var floor = new double[course.Length];
        for (int k = 0; k < course.Length; k++)
        {
            double room = 0.30 * Math.Min(k > 0 ? Geo.Meters(course[k], course[k - 1]) : double.MaxValue,
                                          k + 1 < course.Length ? Geo.Meters(course[k], course[k + 1]) : double.MaxValue);
            floor[k] = _ground.At(course[k], 150).HeightMeters;
            const int Tries = 32;
            for (int i = 0; i < Tries; i++)
            {
                Vec3 p = Geo.Offset(course[k], i * 2.399963, room * Math.Sqrt((i + 0.5) / Tries));
                double h = _ground.At(p, 150).HeightMeters;
                // Below sea level is a bay, not a valley floor. Only the mouth belongs there.
                if (h >= floor[k] || (h < 1 && k + 2 < course.Length)) continue;
                floor[k] = h;
                points[k] = p;
            }
        }
        return (points, floor);
    }

    /// <summary>The nearest and lowest ground around a point that is no lower than need be, or the point itself if there is none.</summary>
    private (Vec3, double) LeastAbove(double need, Vec3 around, double there)
    {
        var best = (At: around, Height: there);
        double least = double.MaxValue;
        var tries = new (Vec3 At, double Away, double Height)[72];
        Parallel.For(0, tries.Length, i =>
        {
            double away = 9000 * Math.Sqrt((i + 0.5) / 72);
            Vec3 p = Geo.Offset(around, i * 2.399963, away);
            tries[i] = (p, away, _ground.At(p, 150).HeightMeters);
        });
        foreach (var (p, away, h) in tries)
        {
            double cost = h - need + 0.006 * away;
            if (h < need || cost >= least) continue;
            least = cost;
            best = (p, h);
        }
        return best;
    }

    private Vec3? NearestSea(Vec3 from)
    {
        var ring = new (Vec3 At, bool Sea)[20];
        for (double r = 2000; r <= 90_000; r *= 1.35)
        {
            double far = r;
            Parallel.For(0, ring.Length, i =>
            {
                Vec3 p = Geo.Offset(from, i * Math.PI / 10 + far, far);
                ring[i] = (p, _ground.At(p, 400).HeightMeters < -3);
            });
            foreach (var (at, sea) in ring) if (sea) return at;
        }
        return null;
    }

    private List<Mere> PlaceLakes(Planet planet, SphereIndex<(int River, int Point)> known)
    {
        var lakes = new List<Mere>();
        var placed = new SphereIndex<double>(30_000);
        // Rivers that end inland come first: they cannot do without theirs.
        var wishes = _sinks.Select(s => (s.River, s.Point, Radius: 700 + 5000 * Math.Pow(Geo.Hash(planet.Options.Seed, s.River, 23), 2), Seed: s.River * 31 + 7, Must: true)).ToList();
        foreach (Lake lake in planet.Lakes)
        {
            var at = known.Near(lake.Position, 30_000).OrderBy(x => x.Meters).FirstOrDefault();
            if (at.At.LengthSquared == 0) continue;
            wishes.Add((at.Item.River, lake.IsSource ? 0 : at.Item.Point,
                        Math.Min(lake.RadiusKm * 1000, 9000) * (0.12 + 0.88 * Math.Pow(Geo.Hash(planet.Options.Seed, lake.Triangle, 17), 1.3)),
                        lake.Triangle, false));
        }
        // The lowest and the usual height of the ground round about a place.
        (double Lowest, double Second, double Usual) Around(Vec3 at, double r)
        {
            var h = new double[20];
            for (int i = 0; i < h.Length; i++)
                h[i] = Math.Min(_ground.At(Geo.Offset(at, i * Math.PI / 10, r + 60), 60).HeightMeters,
                                _ground.At(Geo.Offset(at, i * Math.PI / 10, r * 1.12 + 110), 60).HeightMeters);
            Array.Sort(h);
            return (h[0], h[1], h[14]);
        }
        // Nor does a lake lie at the bottom of a quarry: where most of its shore would be higher than
        // this, the river runs in a gorge.
        const double Sunk = 40;
        static bool Holds((double Lowest, double Second, double Usual) rim, double level, double radius)
            => rim.Lowest - level > -(6 + 0.02 * radius) && rim.Second - level > -(4 + 0.012 * radius) && rim.Usual - level < Sunk;

        // Whether there is room for a lake depends on those placed before it, so they are placed one after
        // another. The ground round each does not, and looking at that is nearly all of the work, so it is
        // done first and for all of them at once.
        var seen = new Dictionary<double, (double, double, double)>[wishes.Count];
        Parallel.For(0, wishes.Count, w =>
        {
            var (at, level) = (_rivers[wishes[w].River].Points[wishes[w].Point], _rivers[wishes[w].River].Level[wishes[w].Point]);
            seen[w] = new();
            if (level is < 2 or > 7500) return;
            for (double r = wishes[w].Radius; r >= 150; r *= 0.72)
                if (Holds(seen[w][r] = Around(at, r), level, r)) break;
        });

        foreach (var (wish, looked) in wishes.Zip(seen))
        {
            River river = _rivers[wish.River];
            int k = wish.Point;
            double level = river.Level[k];
            if (level < 2) continue;                        // the sea is already there
            // Above the snow line it would be a glacier.
            if (level > 7500) continue;
            // Water lies where the ground holds it. On a mountainside a lake the size the plan asks for
            // would need a dam as high as a cathedral, so it is made as small as the hollow is, or not at
            // all. Most lakes are small ones in any case.
            double radius = wish.Radius;
            if (lakes.Count > 0) foreach (var other in placed.Near(river.Points[k], 30_000)) radius = Math.Min(radius, other.Meters / 1.35 - other.Item);
            for (; radius >= 150; radius *= 0.72)
                if (Holds(looked.TryGetValue(radius, out var rim) ? rim : Around(river.Points[k], radius), level, radius)) break;
            if (radius < 150 && !wish.Must) continue;
            radius = Math.Max(radius, Math.Min(150, wish.Radius));
            // The river comes in and leaves at the lake's level.
            for (int j = 0; j < river.Points.Length; j++)
                if (Geo.Meters(river.Points[j], river.Points[k]) < radius * 1.2 && (j < k || river.Level[j] > level))
                    river.Level[j] = level;
            for (int j = k - 1; j >= 0; j--) river.Level[j] = Math.Max(river.Level[j], river.Level[j + 1]);
            placed.Add(river.Points[k], radius);
            var rises = Enumerable.Range(0, 12).Select(i => _ground.At(Geo.Offset(river.Points[k], i * Math.PI / 6, radius + 110), 120).HeightMeters - level)
                                  .OrderBy(h => h).ToArray();
            lakes.Add(new Mere(river.Points[k], level, radius, 3 + 0.9 * Math.Sqrt(radius), planet.Options.Seed ^ wish.Seed)
            {
                Shore = Valley.Of(Math.Max(0, rises[9]), Math.Max(0, -rises[2]), Math.Clamp(radius * 0.4, 80, 700))
            });
        }
        return lakes;
    }

    /// <summary>Points on rivers around a place: where, the water level, and half the width.</summary>
    public IEnumerable<(Vec3 At, double Level, double Half)> WatersideNear(Vec3 p, double meters)
        => _reaches.Near(p, meters + 6000)
                   .Select(x => (River: _rivers[x.Item.River], K: x.Item.Reach))
                   .Select(x => (x.River.Points[x.K], x.River.Level[x.K], x.River.Half[x.K]))
                   .Where(x => Geo.Meters(x.Item1, p) < meters);

    public IEnumerable<Mere> LakesNear(Vec3 p, double meters)
        => _lakes.Near(p, meters + 15_000).Where(x => x.Meters < meters + x.Item.Radius * 1.7).Select(x => x.Item);

    /// <summary>The rivers' courses around a point, worked out as needed. Safe to call from several threads.</summary>
    public List<Channel> ChannelsNear(Vec3 p, double meters)
    {
        var wanted = _reaches.Near(p, meters + 12_000).Select(x => x.Item).OrderBy(x => x).ToArray();
        var result = new Channel[wanted.Length];
        Parallel.For(0, wanted.Length, i => result[i] = Traced(wanted[i]));
        return result.ToList();
    }

    /// <summary>
    /// Whether any river runs closer to a point than this, counted from its bank. Only the reaches that
    /// could come that near are looked for: a course keeps within a corridor about the line it was given.
    /// This takes the course before its corners are rounded off, which spares finding the valley around it.
    /// </summary>
    public bool RunsWithin(Vec3 p, double meters)
    {
        foreach (var (river, reach) in _reaches.Near(p, meters + 12_000).Select(x => x.Item).OrderBy(x => x))
        {
            River r = _rivers[river];
            Vec3 a = r.Points[reach], b = r.Points[reach + 1], ab = b - a;
            double t = Math.Clamp((p - a).Dot(ab) / Math.Max(ab.LengthSquared, 1e-18), 0, 1);
            double half = Math.Max(r.Half[reach], r.Half[reach + 1]) * 1.15;
            double stray = Geo.Meters(a, b) * 0.35 + 260;
            if (Geo.Meters(a + ab * t, p) > stray + half + meters) continue;
            List<Vec3> course = Raw(river, reach);
            for (int i = 1; i < course.Count; i++)
            {
                Vec3 from = course[i - 1], step = course[i] - from;
                double u = Math.Clamp((p - from).Dot(step) / Math.Max(step.LengthSquared, 1e-18), 0, 1);
                if (Geo.Meters(from + step * u, p) < half + meters) return true;
            }
        }
        return false;
    }

    // A river may ask for the one it joins, which always has a lower number, so nobody waits in a ring.
    private Channel Traced((int River, int Reach) which)
    {
        Lazy<Channel>? channel;
        lock (_traced)
            if (!_traced.TryGetValue(which, out channel))
                _traced[which] = channel = new Lazy<Channel>(() => Trace(which.River, which.Reach));
        return channel.Value;
    }

    private Channel Trace(int index, int reach)
    {
        River river = _rivers[index];
        double half = river.Half[reach];
        var path = Course.Smooth(Raw(index, reach - 1), Raw(index, reach), Raw(index, reach + 1),
                                 Math.Max(260, half * 5), Math.Clamp(half * 1.5, 25, 90), atJoints: 1100);
        double top = river.Level[reach], bottom = river.Level[reach + 1];

        // The last of it ends where it meets the bank of the river it joins, not at the waypoint
        // both of them pass, which is often some way further along.
        if (reach + 2 == river.Points.Length && river.Joins.River >= 0)
        {
            var main = new List<(Vec3 At, double Level, double Half)>();
            foreach (int r in new[] { river.Joins.Point - 1, river.Joins.Point })
                if (r >= 0 && r + 1 < _rivers[river.Joins.River].Points.Length)
                {
                    Channel c = Traced((river.Joins.River, r));
                    for (int i = 0; i < c.Points.Length; i++) main.Add((c.Points[i], c.Level[i], c.HalfWidth[i]));
                }
            for (int i = 4; i < path.Count - 1 && main.Count > 0; i++)
            {
                var near = main.MinBy(q => (q.At - path[i]).LengthSquared);
                if (Geo.Meters(near.At, path[i]) > near.Half + half * 0.6 + 20 || near.Level > top) continue;
                path.RemoveRange(i + 1, path.Count - i - 1);
                path.Add(near.At);
                bottom = near.Level;
                break;
            }
        }
        int n = path.Count;
        var level = new double[n];
        var width = new double[n];
        var drowned = new bool[n];
        // Follow the ground down where it falls, so that a drop comes out as rapids at the step in
        // the land and not as an even ramp through it.
        double here = top;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)(n - 1);
            double land = _ground.At(path[i], 120).HeightMeters - 1.2;
            drowned[i] = land < -1.7;
            here = Math.Clamp(Math.Min(here, Math.Max(land, top + (bottom - top) * t - 6)), bottom, top);
            level[i] = here;
            width[i] = river.Half[reach] + (river.Half[reach + 1] - river.Half[reach]) * t;
            width[i] *= 0.85 + 0.3 * Geo.Hash(river.Seed, reach, i / 6);
        }
        level[0] = top;
        level[^1] = bottom;
        width[0] = river.Half[reach];
        width[^1] = river.Half[reach + 1];

        // Taken now and then and drawn out between, so that the valley sides do not flutter.
        var valley = new Valley[n];
        const int Every = 4;
        double least = Math.Clamp(60 + 6 * half, 90, 420);
        // A lazy river has worn itself a flat floor, wider here and narrower there. A steep one has not.
        double length = 0;
        for (int i = 1; i < n; i++) length += Geo.Meters(path[i - 1], path[i]);
        double floor = half * 7 * (1 - Geo.Smooth(0.003, 0.018, (top - bottom) / Math.Max(length, 1)));
        double Plain(int i) => Math.Min(floor, 260) * Math.Clamp(1 + 0.9 * _bends.Noise(path[i].X * 5300, path[i].Y * 5300, path[i].Z * 5300), 0.25, 1.8);
        Valley from = Valley.At(_ground, path[0], path[Math.Min(1, n - 1)], level[0], width[0], least, Plain(0));
        for (int i = 0; i < n; i += Every)
        {
            int to = Math.Min(i + Every, n - 1);
            Valley next = to > i ? Valley.At(_ground, path[to], path[to] + path[to] - path[to - 1], level[to], width[to], least, Plain(to)) : from;
            for (int j = i; j < Math.Min(i + Every, n); j++)
            {
                double t = (j - i) / (double)Every;
                valley[j] = new Valley(from.Bank + (next.Bank - from.Bank) * t, from.Levee + (next.Levee - from.Levee) * t,
                                       from.Reach + (next.Reach - from.Reach) * t, from.Plain + (next.Plain - from.Plain) * t);
            }
            from = next;
        }
        return new Channel(index, path.ToArray(), level, width, drowned, valley);
    }

    private List<Vec3> Raw(int index, int reach)
    {
        River river = _rivers[index];
        if (reach < 0 || reach + 1 >= river.Points.Length) return new List<Vec3>();
        Lazy<List<Vec3>> path;
        lock (_paths)
        {
            if (!_paths.TryGetValue((index, reach), out path!))
                _paths[(index, reach)] = path = new Lazy<List<Vec3>>(() => Seek(river, reach));
        }
        return path.Value;
    }

    private List<Vec3> Seek(River river, int reach)
    {
        Vec3 a = river.Points[reach], b = river.Points[reach + 1];
        double length = Geo.Meters(a, b);
        if (length < 400) return new List<Vec3> { a, b };
        double top = river.Level[reach], bottom = river.Level[reach + 1];
        Vec3 along = (b - a) / (b - a).LengthSquared;
        double wide = Math.Max(river.Half[reach + 1] * 2, 12);
        // A river on a steep slope goes straight down it. On the flat it swings, in bends about
        // eleven widths long, and in slower ones where the bends themselves wander.
        double lazy = 1 - Geo.Smooth(0.004, 0.03, (top - bottom) / length);
        double swing = Geo.Radius / Math.Clamp(wide * 11, 420, 3200), drift = Geo.Radius / 4200;
        PathFinder.Spot Look(Vec3 p)
        {
            double h = _ground.At(p, 200).HeightMeters;
            // Leaving the valley floor is what costs: a metre of cutting is as bad as going round it, and
            // so is a metre of bank to carry the water over a hollow.
            double valley = top + (bottom - top) * Math.Clamp((p - a).Dot(along), 0, 1);
            double bend = Math.Abs(_bends.Noise(p.X * swing, p.Y * swing, p.Z * swing))
                        + 0.8 * Math.Abs(_bends.Noise(p.X * drift, p.Y * drift, p.Z * drift + 40));
            return new PathFinder.Spot(p, h, (Math.Max(0, h - valley) + Math.Max(0, valley - 5 - h)) / 22 + (1.6 + 4 * lazy) * bend);
        }
        return PathFinder.Find(a, b, Math.Clamp(length / 40, 90, 260), length * 0.35, Look, (_, _, m) => m)
               ?? new List<Vec3> { a, b };
    }
}
