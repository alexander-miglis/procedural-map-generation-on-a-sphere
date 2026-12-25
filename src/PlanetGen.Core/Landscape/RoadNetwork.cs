using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>A bridge between two abutments. The road deck runs straight from one to the other.</summary>
public sealed record Bridge(int Road, Vec3 A, Vec3 B, double DeckA, double DeckB, double Water,
                            double HalfWidth, RoadGrade Grade)
{
    public double Span => Geo.Meters(A, B);
}

/// <summary>A crossing too wide to bridge, worked by a boat.</summary>
public sealed record Ferry(int Road, Vec3 A, Vec3 B, double Water);

/// <summary>A couple of kilometres of road on the ground, with every point about ten metres from the next.</summary>
public sealed record Carriageway(int Road, int Stretch, Vec3[] Points, double[] Level, bool[] OffGround,
                                 double HalfWidth, RoadGrade Grade, IReadOnlyList<Bridge> Bridges, IReadOnlyList<Ferry> Ferries)
{
    /// <summary>A track that feet and wheels have made: it lies on the ground as the ground is. See <see cref="Byways"/>.</summary>
    public bool Worn => Road < -1;

    /// <summary>The strips to level for it. None where it is on a bridge.</summary>
    public IEnumerable<Earthwork> Earthworks()
    {
        for (int i = 1; i < Points.Length && !Worn; i++)
            if (!OffGround[i - 1] || !OffGround[i])
                yield return new Earthwork(EarthworkKind.Road, Points[i - 1], Points[i], Level[i - 1], Level[i],
                                           HalfWidth + 0.4, HalfWidth + 0.4, 0, 26);
        // The ramps up to a bridge cross the river's own meadows, which are kept low.
        const int ramp = 11;
        for (int i = 1; i < Points.Length; i++)
        {
            if (OffGround[i - 1] && OffGround[i]) continue;
            bool near = false;
            for (int k = Math.Max(0, i - ramp); k <= Math.Min(Points.Length - 1, i + ramp) && !near; k++) near = OffGround[k];
            if (near) yield return new Earthwork(EarthworkKind.Causeway, Points[i - 1], Points[i], Level[i - 1], Level[i], HalfWidth + 0.5, HalfWidth + 0.5, 0, 14);
        }
    }
}

/// <summary>
/// The roads as they lie on the ground.
///
/// The whole of a road is first laid out at two-kilometre steps, which is cheap and enough to go
/// round a mountain or an inlet. Each stretch between two of those points is then surveyed closely
/// when someone comes near.
/// </summary>
public sealed class RoadNetwork
{
    private const double Stage = 2000, Spacing = 10;
    /// <summary>Nobody digs a road deeper than this into a hill, metres.</summary>
    private const double DeepestCutting = 7;

    private readonly Civilization.Civilization _people;
    private readonly IGround _ground;
    private readonly RiverNetwork _rivers;
    private readonly CanalNetwork _canals;
    private readonly Lazy<Vec3[]?>[] _survey, _stages;
    private readonly List<int>[] _roadsAt;
    private readonly SphereIndex<int> _corridors = new(80_000);
    private readonly Dictionary<(int, int), Lazy<List<Vec3>>> _raw = new(), _smooth = new();
    private readonly Dictionary<(int, int), Lazy<Carriageway>> _built = new();

    public RoadNetwork(Civilization.Civilization people, IGround ground, RiverNetwork rivers, CanalNetwork canals)
    {
        _people = people;
        _ground = ground;
        _rivers = rivers;
        _canals = canals;
        _survey = new Lazy<Vec3[]?>[people.Roads.Count];
        _stages = new Lazy<Vec3[]?>[people.Roads.Count];
        _roadsAt = people.Settlements.Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < _stages.Length; i++)
        {
            Route road = people.Roads[i];
            _survey[i] = new Lazy<Vec3[]?>(() => LayOut(road));
            _stages[i] = new Lazy<Vec3[]?>(() => ShareWay(road));
            _roadsAt[road.From].Add(i);
            _roadsAt[road.To].Add(i);
            foreach (int region in road.Regions) _corridors.Add(people.Planet.Mesh.RegionXyz[region], i);
        }
    }

    /// <summary>
    /// The road at two-kilometre steps, or null where the sea turned out to lie in the way. The mesh
    /// that promised a land route is coarser than the coast.
    /// </summary>
    public Vec3[]? StagesOf(int road) => _stages[road].Value;

    /// <summary>Every carriageway passing within a distance of a point, surveyed as needed.</summary>
    public List<Carriageway> Near(Vec3 p, double meters)
    {
        int[] roads = _corridors.Near(p, meters + 130_000).Select(x => x.Item).Distinct().OrderBy(x => x).ToArray();
        Parallel.ForEach(roads, r => _ = _stages[r].Value);
        var wanted = new List<(int, int)>();
        foreach (int r in roads)
        {
            if (_stages[r].Value is not { } stages) continue;
            for (int k = 0; k + 1 < stages.Length; k++)
            {
                // A stretch strays from the straight line by at most half its length; see Survey.
                double length = Geo.Meters(stages[k], stages[k + 1]);
                if (Geo.Meters((stages[k] + stages[k + 1]).Normalized(), p) < meters + length * 0.72 + 300) wanted.Add((r, k));
            }
        }
        var result = new Carriageway[wanted.Count];
        Parallel.For(0, result.Length, i => result[i] = Once(_built, wanted[i], () => Build(wanted[i].Item1, wanted[i].Item2)));
        return result.ToList();
    }

    public static double HalfWidthOf(RoadGrade grade) => grade switch
    {
        RoadGrade.Highway => 3.6,
        RoadGrade.Road => 2.6,
        _ => 1.7
    };

    private Vec3[]? LayOut(Route road)
    {
        Vec3 a = _people.Settlements[road.From].Position, b = _people.Settlements[road.To].Position;
        double length = Geo.Meters(a, b);
        double aside = 0;
        var frame = new LocalFrame(a, b - a);
        foreach (int region in road.Regions)
            aside = Math.Max(aside, Math.Abs(frame.ToLocal(_people.Planet.Mesh.RegionXyz[region]).Y));

        PathFinder.Spot Look(Vec3 p)
        {
            double h = _ground.At(p, 700).HeightMeters;
            return new PathFinder.Spot(p, h, h < 1.5 ? double.PositiveInfinity : InLake(p) ? 60 : 0);
        }
        static double Step(PathFinder.Spot from, PathFinder.Spot to, double m)
        {
            double grade = (to.Height - from.Height) / m;
            return m * (1 + Sq(grade / 0.045));
        }
        return PathFinder.Find(a, b, Stage, Math.Clamp(aside + 20_000, 12_000, 0.5 * length + 25_000), Look, Step)?.ToArray();
    }

    /// <summary>
    /// Two roads out of a town that go the same way for a while are one road that forks. The lesser
    /// takes over the busier one's points where the two run close.
    /// </summary>
    private Vec3[]? ShareWay(Route road)
    {
        if (_survey[road.Id].Value is not { } own) return null;
        var stages = (Vec3[])own.Clone();
        var busier = _roadsAt[road.From].Concat(_roadsAt[road.To]).Distinct()
            .Where(o => o != road.Id && (_people.Roads[o].Traffic, -o).CompareTo((road.Traffic, -road.Id)) > 0)
            .OrderBy(o => _people.Roads[o].Traffic).ThenByDescending(o => o);
        foreach (int other in busier)
        {
            if (_survey[other].Value is not { } points) continue;
            for (int i = 1; i + 1 < stages.Length; i++)
            {
                Vec3 near = points.MinBy(q => (q - own[i]).LengthSquared);
                if (Geo.Meters(near, own[i]) < Stage * 1.6) stages[i] = near;
            }
        }
        // Several points may have landed on the same one, or gone back along it.
        var result = new List<Vec3> { stages[0] };
        foreach (Vec3 p in stages.Skip(1))
        {
            int seen = result.IndexOf(p);
            if (seen >= 0) result.RemoveRange(seen + 1, result.Count - seen - 1);
            else result.Add(p);
        }
        return result.Count > 1 ? result.ToArray() : null;
    }

    private bool InLake(Vec3 p) => _rivers.LakesNear(p, 100).Any(l => Geo.Meters(l.Center, p) < l.Radius * 1.25);

    private List<Vec3> Raw(int road, int stretch)
    {
        Vec3[] stages = _stages[road].Value!;
        if (stretch < 0 || stretch + 1 >= stages.Length) return new List<Vec3>();
        return Once(_raw, (road, stretch), () => Survey(stages[stretch], stages[stretch + 1]));
    }

    private List<Vec3> Points(int road, int stretch)
    {
        Vec3[] stages = _stages[road].Value!;
        if (stretch < 0 || stretch + 1 >= stages.Length) return new List<Vec3>();
        return Once(_smooth, (road, stretch), () => Course.Smooth(Raw(road, stretch - 1), Raw(road, stretch),
                                                                  Raw(road, stretch + 1), 190, Spacing));
    }

    private List<Vec3> Survey(Vec3 a, Vec3 b)
    {
        double length = Geo.Meters(a, b);
        if (length < 250) return new List<Vec3> { a, b };
        WorkedGround ground = WetGround((a + b).Normalized(), length);
        PathFinder.Spot Look(Vec3 p)
        {
            // Coarse on purpose. A road climbs a hillside; it does not answer to every hummock on it.
            double h = ground.At(p, 260, out double water).HeightMeters;
            // Water can be bridged, so it is dear and not forbidden: the road crosses where it is
            // narrow, and square on.
            return new PathFinder.Spot(p, h, double.IsNegativeInfinity(water) ? 0 : 16);
        }
        static double Step(PathFinder.Spot from, PathFinder.Spot to, double m)
        {
            if (from.Penalty > 0 || to.Penalty > 0) return m;
            double grade = Math.Abs(to.Height - from.Height) / m;
            return m * (1 + Sq(grade / 0.075) + (grade > 0.3 ? 30 : 0));
        }
        return PathFinder.Find(a, b, 110, Math.Max(600, length * 0.45), Look, Step) ?? new List<Vec3> { a, b };
    }

    /// <summary>The ground with rivers, canals and lakes cut into it, but no roads.</summary>
    internal WorkedGround WetGround(Vec3 center, double meters)
        => new(_ground, _rivers.ChannelsNear(center, meters).SelectMany(LocalWorks.WorksOf)
                               .Concat(_canals.Near(center, meters).SelectMany(LocalWorks.WorksOf))
                               .Concat(_rivers.LakesNear(center, meters).Select(l => l.Basin)));

    private static bool OverCanal(Vec3 p, IReadOnlyList<Canal> canals)
        => canals.Any(c => c.Points.Any(q => Geo.Meters(q, p) < c.HalfWidth + 14));

    private Carriageway Build(int road, int stretch)
    {
        Route route = _people.Roads[road];
        double half = HalfWidthOf(route.Grade);

        // Worked out over the neighbouring stretches too, so that both sides of a joint agree about
        // the level there and a bridge may straddle one.
        List<Vec3> before = Points(road, stretch - 1), here = Points(road, stretch), after = Points(road, stretch + 1);
        var all = new List<Vec3>(before);
        if (all.Count > 0) all.RemoveAt(all.Count - 1);
        int first = all.Count, last = first + here.Count - 1;
        all.AddRange(here);
        all.AddRange(after.Skip(1));
        int stretches = _stages[road].Value!.Length - 1;
        return Lay(road, stretch, all, first, last, route.Grade, half, WetGround(here[here.Count / 2], Stage * 2.2), _canals.Near(here[here.Count / 2], Stage * 2.2),
                   leavesTown: stretch <= 1, entersTown: stretch + 2 >= stretches);
    }

    /// <summary>Gives a line across country its levels, and bridges or ferries where it meets water.</summary>
    /// <param name="all">The line, with some of what goes before and after it.</param>
    /// <param name="first">Where the part that is asked for begins in it.</param>
    /// <param name="last">And where it ends.</param>
    /// <param name="leavesTown">Whether the line begins in the middle of a town.</param>
    /// <param name="entersTown">Whether it ends in one.</param>
    internal static Carriageway Lay(int road, int stretch, List<Vec3> all, int first, int last, RoadGrade grade, double half,
                                    WorkedGround ground, IReadOnlyList<Canal> canals, bool leavesTown = false, bool entersTown = false)
    {
        int n = all.Count;
        var s = new double[n];
        var land = new double[n];
        var water = new double[n];
        for (int i = 0; i < n; i++)
        {
            if (i > 0) s[i] = s[i - 1] + Geo.Meters(all[i - 1], all[i]);
            land[i] = ground.At(all[i], 40, out water[i]).HeightMeters;
        }

        var spans = new List<(int From, int To)>();
        for (int i = 0; i < n; i++)
        {
            if (double.IsNegativeInfinity(water[i])) continue;
            int from = i;
            // Banks a stride apart are one crossing, and so is a gravel bar in midstream.
            int lastWet = i;
            for (int j = i; j < n && j <= lastWet + 2; j++) if (!double.IsNegativeInfinity(water[j])) lastWet = j;
            i = lastWet;
            spans.Add((Math.Max(from - 1, 0), Math.Min(lastWet + 1, n - 1)));
        }

        foreach (var (a, b) in spans)
            for (int i = a; i <= b; i++) land[i] = land[a] + (land[b] - land[a]) * (b > a ? (i - a) / (double)(b - a) : 0);

        bool worn = road < -1;
        var even = worn ? land : Even(land, s, 85);
        var level = even.ToArray();
        for (int i = 1; i < n && !worn; i++) level[i] = Math.Min(level[i], level[i - 1] + 0.13 * (s[i] - s[i - 1]));
        for (int i = n - 2; i >= 0 && !worn; i--) level[i] = Math.Min(level[i], level[i + 1] + 0.13 * (s[i + 1] - s[i]));
        for (int i = 0; i < n && !worn; i++) level[i] = Math.Max(level[i], even[i] - Cutting(i));

        var offGround = new bool[n];
        var bridges = new List<Bridge>();
        var ferries = new List<Ferry>();
        foreach (var (a, b) in spans)
        {
            double span = s[b] - s[a], surface = double.NegativeInfinity;
            for (int i = a; i <= b; i++) surface = Math.Max(surface, water[i]);
            bool mine = (a + b) / 2 >= first && (a + b) / 2 < last;
            double longest = grade switch { RoadGrade.Highway => 420, RoadGrade.Road => 220, _ => 70 };
            for (int i = a; i <= b; i++) offGround[i] = true;
            if (span > longest)
            {
                if (mine) ferries.Add(new Ferry(road, all[a], all[b], surface));
                level[a] = Math.Max(level[a], surface + 0.5);
                level[b] = Math.Max(level[b], surface + 0.5);
                continue;
            }
            double clear = surface + 1.6 + Math.Min(4.5, 0.035 * span);
            // Somebody stands at the tiller of a canal boat.
            if (span < 60 && OverCanal((all[a] + all[b]).Normalized(), canals)) clear = surface + 3.1;
            double deckA = Math.Max(level[a], clear), deckB = Math.Max(level[b], clear);
            for (int i = a; i <= b; i++) level[i] = deckA + (deckB - deckA) * (s[i] - s[a]) / Math.Max(span, 1);
            for (int i = a - 1; i >= 0; i--) level[i] = Math.Max(level[i], deckA - 0.07 * (s[a] - s[i]));
            for (int i = b + 1; i < n; i++) level[i] = Math.Max(level[i], deckB - 0.07 * (s[i] - s[b]));
            if (mine) bridges.Add(new Bridge(road, all[a], all[b], deckA, deckB, surface, half + 0.4, grade));
        }

        return new Carriageway(road, stretch, all.GetRange(first, last - first + 1).ToArray(), level[first..(last + 1)], offGround[first..(last + 1)],
                               half, grade, bridges, ferries);

        // How deep it may be dug to spare the horses. Beyond that a road is as steep as the land: one down into
        // a gorge would otherwise begin as a trench far behind the edge, in the middle of whatever town is there.
        double Cutting(int i)
        {
            double town = Math.Min(leavesTown ? s[i] : double.MaxValue, entersTown ? s[^1] - s[i] : double.MaxValue);
            return Math.Min(DeepestCutting, 0.8 + 0.009 * town);
        }
    }

    private static double[] Even(double[] v, double[] s, double window)
    {
        var result = new double[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            double sum = 0, weight = 0;
            for (int j = i; j >= 0 && s[i] - s[j] < window; j--) Add(j);
            for (int j = i + 1; j < v.Length && s[j] - s[i] < window; j++) Add(j);
            result[i] = sum / weight;
            void Add(int j)
            {
                double g = 1 - Sq((s[j] - s[i]) / window);
                sum += v[j] * g;
                weight += g;
            }
        }
        return result;
    }

    private static T Once<T>(Dictionary<(int, int), Lazy<T>> cache, (int, int) key, Func<T> make)
    {
        Lazy<T>? value;
        lock (cache)
            if (!cache.TryGetValue(key, out value)) cache[key] = value = new Lazy<T>(make);
        return value.Value;
    }

    private static double Sq(double v) => v * v;
}
