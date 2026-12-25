using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Two ports that ships go between.</summary>
/// <param name="Traffic">0..1, how busy.</param>
public sealed record SeaLane(int Id, int From, int To, double Traffic);

/// <summary>One leg of a sea lane as ships sail it, clear of the shore.</summary>
/// <param name="Lane">Which of the civilisation's sea lanes.</param>
/// <param name="Leg">Which leg of it, counted from the port it starts at.</param>
/// <param name="Points">Every sixty metres or so.</param>
public sealed record Fairway(int Lane, int Leg, Vec3[] Points);

/// <summary>
/// Sea lanes on the water.
///
/// The civilisation's own lanes run from the middle of one ocean cell of the planet's mesh to the next.
/// The coast as drawn is bent and broken up from the one on the mesh, by tens of kilometres in places,
/// so those points may be hills and some of those seas do not join up. Here the lanes are planned again
/// on the real sea bed: every port feels its way out to open water, and trades with the nearest others
/// that did.
/// </summary>
public sealed class SeaWays
{
    private const double Farthest = 1_500_000;

    private readonly Civilization.Civilization _people;
    private readonly IGround _ground;
    private readonly Lazy<(IReadOnlyList<SeaLane> Lanes, Lazy<Vec3[]>[] Stages)> _plan;
    private readonly Dictionary<int, Lazy<Vec3?>> _roads = new(), _offings = new();
    private readonly Dictionary<(int, int), Lazy<List<Vec3>>> _raw = new();
    private readonly Dictionary<(int, int), Lazy<Fairway?>> _known = new();

    public SeaWays(Civilization.Civilization people, IGround ground)
    {
        _people = people;
        _ground = ground;
        _plan = new(() =>
        {
            IReadOnlyList<SeaLane> lanes = Plan();
            return (lanes, lanes.Select(lane => new Lazy<Vec3[]>(() => StagesFor(lane))).ToArray());
        });
    }

    public IReadOnlyList<SeaLane> Lanes => _plan.Value.Lanes;

    private List<SeaLane> Plan()
    {
        Settlement[] ports = _people.Settlements.Where(s => s.IsPort).ToArray();
        var outside = new Vec3?[ports.Length];
        Parallel.For(0, ports.Length, i => outside[i] = OffingOf(ports[i]));
        int[] open = Enumerable.Range(0, ports.Length).Where(i => outside[i] != null).ToArray();
        double largest = Math.Max(1, open.Select(i => ports[i].Population).DefaultIfEmpty(1).Max());

        var pairs = new HashSet<(int, int)>();
        foreach (int i in open)
        {
            // The nearest few whatever they are, and the nearest few great ones.
            var others = open.Where(k => k != i).Select(k => (Port: k, Meters: Geo.Meters(outside[i]!.Value, outside[k]!.Value)))
                             .Where(x => x.Meters is > 12_000 and < Farthest).OrderBy(x => x.Meters).ToList();
            foreach (var (k, _) in others.Take(4).Concat(others.Where(x => ports[x.Port].Rank != SettlementRank.Town).Take(2)))
                pairs.Add((Math.Min(i, k), Math.Max(i, k)));
        }
        return pairs.OrderBy(x => x).Select((x, id) => new SeaLane(id, ports[x.Item1].Id, ports[x.Item2].Id,
            Math.Pow((double)ports[x.Item1].Population * ports[x.Item2].Population, 0.25) / Math.Sqrt(largest))).ToList();
    }

    /// <summary>Where the legs of a lane join, both ends included.</summary>
    public Vec3[] StagesOf(int lane) => _plan.Value.Stages[lane].Value;

    /// <summary>Where ships lie at anchor off a port, or null if there is no deep water within reach of it.</summary>
    public Vec3? RoadsOff(Settlement port) => Once(_roads, port.Id, () => OpenWater.Roads(_ground, port.Position, port.Seaward));

    /// <summary>Every leg passing within a distance of a point, sounded as needed.</summary>
    public List<Fairway> Near(Vec3 p, double meters)
    {
        int[] lanes = Lanes.Where(lane =>
        {
            // A course goes round things, but not further round than this.
            Vec3 a = _people.Settlements[lane.From].Position, b = _people.Settlements[lane.To].Position;
            return Geo.Meters(a, p) + Geo.Meters(b, p) < Geo.Meters(a, b) * 1.35 + 60_000 + 2 * meters;
        }).Select(lane => lane.Id).ToArray();
        var wanted = new List<(int, int)>();
        Parallel.ForEach(lanes, lane => _ = StagesOf(lane));
        foreach (int lane in lanes)
        {
            Vec3[] stages = StagesOf(lane);
            for (int k = 0; k + 1 < stages.Length; k++)
                if (FromSegment(p, stages[k], stages[k + 1]) < meters + 12_000) wanted.Add((lane, k));
        }
        var result = new Fairway?[wanted.Count];
        Parallel.For(0, result.Length, i => result[i] = Once(_known, wanted[i], () => Sound(wanted[i].Item1, wanted[i].Item2)));
        return result.Where(f => f != null).Select(f => f!).ToList();
    }

    private static double FromSegment(Vec3 p, Vec3 a, Vec3 b)
    {
        Vec3 ab = b - a;
        double t = Math.Clamp((p - a).Dot(ab) / Math.Max(ab.LengthSquared, 1e-18), 0, 1);
        return Geo.Meters(p, a + ab * t);
    }

    /// <summary>The whole way at strides of fifteen kilometres; nothing if there is no way.</summary>
    private Vec3[] StagesFor(SeaLane lane)
    {
        Settlement home = _people.Settlements[lane.From], away = _people.Settlements[lane.To];
        if (RoadsOff(home) is not { } from || RoadsOff(away) is not { } to || OffingOf(home) is not { } outside || OffingOf(away) is not { } beyond) return Array.Empty<Vec3>();
        double length = Geo.Meters(outside, beyond);
        double spacing = Math.Clamp(length / 110, 3000, 14_000);
        PathFinder.Spot Look(Vec3 p)
        {
            double depth = Depth(p, spacing * 0.4);
            return new PathFinder.Spot(p, 0, depth < 14 ? double.PositiveInfinity : 0.8 * (1 - Geo.Smooth(14, 80, depth)));
        }
        List<Vec3>? path = PathFinder.Find(outside, beyond, spacing, Math.Clamp(length * 0.45, 40_000, 260_000), Look, (_, _, m) => m);
        if (path == null) return Array.Empty<Vec3>();

        var stages = new List<Vec3> { from };
        foreach (Vec3 p in path)
            if (stages.Count == 1 || Geo.Meters(stages[^1], p) > 15_000) stages.Add(p);
        if (stages.Count > 2 && Geo.Meters(stages[^1], beyond) < 8000) stages[^1] = beyond;
        else stages.Add(beyond);
        stages.Add(to);
        return stages.ToArray();
    }

    /// <summary>The nearest open water that can be reached from a port, or null.</summary>
    private Vec3? OffingOf(Settlement port)
        => Once(_offings, port.Id, () => RoadsOff(port) is { } roads ? OpenWater.Offing(_ground, roads, port.Seaward) : null);

    private double Depth(Vec3 p, double detail) => -_ground.At(p, detail).HeightMeters;

    private List<Vec3> Raw(int lane, int leg)
    {
        Vec3[] stages = StagesOf(lane);
        if (leg < 0 || leg + 1 >= stages.Length) return new List<Vec3>();
        return Once(_raw, (lane, leg), () =>
        {
            Vec3 a = stages[leg], b = stages[leg + 1];
            double length = Geo.Meters(a, b);
            PathFinder.Spot Look(Vec3 p)
            {
                double depth = Depth(p, 350);
                return new PathFinder.Spot(p, 0, depth < OpenWater.Safe ? double.PositiveInfinity : 6 * (1 - Geo.Smooth(OpenWater.Safe, 30, depth)));
            }
            return PathFinder.Find(a, b, Math.Clamp(length / 70, 200, 600), Math.Clamp(length * 0.35, 4000, 26_000), Look, (_, _, m) => m)
                   ?? new List<Vec3>();
        });
    }

    private Fairway? Sound(int lane, int leg)
    {
        List<Vec3> path = Raw(lane, leg);
        if (path.Count < 2) return null;
        return new Fairway(lane, leg, Course.Smooth(Raw(lane, leg - 1), path, Raw(lane, leg + 1), 900, 60, 1800).ToArray());
    }

    private static T Once<TKey, T>(Dictionary<TKey, Lazy<T>> cache, TKey key, Func<T> make) where TKey : notnull
    {
        Lazy<T>? value;
        lock (cache)
            if (!cache.TryGetValue(key, out value)) cache[key] = value = new Lazy<T>(make);
        return value.Value;
    }
}
