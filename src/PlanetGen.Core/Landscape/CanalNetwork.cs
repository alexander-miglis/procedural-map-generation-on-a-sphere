using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>A lock: the canal's level steps here. Upper end first.</summary>
public sealed record Lock(Vec3 At, Vec3 Downstream, double Upper, double Lower, double HalfWidth);

/// <summary>A canal from a town to the nearest water that boats use.</summary>
public sealed record Canal(int Settlement, Vec3[] Points, double[] Level, double HalfWidth, IReadOnlyList<Lock> Locks);

/// <summary>
/// Canals of two sorts. A town on a river cuts one past its bend: it leaves the river upstream, runs
/// by the mills and warehouses, and drops back in below. A town a little way off digs one to the
/// nearest water, if the ground between is level enough. Water does not climb, so each is a flight
/// of level pounds with a lock between.
/// </summary>
public sealed class CanalNetwork
{
    private const double Rise = 2.4, Farthest = 26_000, DeepestCut = 13;

    private readonly Civilization.Civilization _people;
    private readonly IGround _ground;
    private readonly RiverNetwork _rivers;
    private readonly SphereIndex<Settlement> _towns = new(80_000);
    private readonly Dictionary<int, Lazy<Canal?>> _dug = new();

    public CanalNetwork(Civilization.Civilization people, IGround ground, RiverNetwork rivers)
    {
        _people = people;
        _ground = ground;
        _rivers = rivers;
        foreach (Settlement s in people.Settlements)
            if (!s.IsPort && (s.Rank != SettlementRank.Town || s.Population > 1800)) _towns.Add(s.Position, s);
    }

    public List<Canal> Near(Vec3 p, double meters)
    {
        Settlement[] towns = _towns.Near(p, meters + Farthest).Select(t => t.Item).OrderBy(t => t.Id).ToArray();
        var result = new Canal?[towns.Length];
        Parallel.For(0, towns.Length, i =>
        {
            Lazy<Canal?>? canal;
            lock (_dug)
                if (!_dug.TryGetValue(towns[i].Id, out canal)) _dug[towns[i].Id] = canal = new Lazy<Canal?>(() => Dig(towns[i]));
            result[i] = canal.Value;
        });
        return result.Where(c => c != null).Select(c => c!).ToList();
    }

    private Canal? Dig(Settlement town)
    {
        double home = _ground.At(town.Position, 200).HeightMeters;
        if (town.OnRiver) return CutPast(town);
        Vec3? target = null;
        double targetLevel = 0, nearest = Farthest;
        foreach (Channel river in _rivers.ChannelsNear(town.Position, Farthest))
            for (int i = 0; i < river.Points.Length; i += 4)
            {
                double d = Geo.Meters(river.Points[i], town.Position);
                if (river.HalfWidth[i] < 7 || d >= nearest || Math.Abs(river.Level[i] - home) > 48) continue;
                nearest = d;
                target = river.Points[i];
                targetLevel = river.Level[i];
            }
        // A town already on the river has its wharf there.
        if (target is not { } mouth || nearest < 1800) return null;

        PathFinder.Spot Look(Vec3 p)
        {
            double h = _ground.At(p, 150).HeightMeters;
            return new PathFinder.Spot(p, h, h < 0.5 ? 20 : 0);
        }
        double lo = Math.Min(home, targetLevel) - 4, hi = Math.Max(home, targetLevel) + 5;
        double Step(PathFinder.Spot a, PathFinder.Spot b, double m)
        {
            // Along the contour, and never through a hill: a cutting costs by its depth.
            double outside = Math.Max(0, Math.Max(lo - b.Height, b.Height - hi));
            return m * (1 + 0.35 * outside + 60 * Math.Abs(b.Height - a.Height) / m);
        }
        Vec3 basin = Geo.Offset(town.Position, Bearing(town.Position, mouth), 380);
        var raw = PathFinder.Find(basin, mouth, 160, Math.Clamp(nearest * 0.4, 800, 6000), Look, Step);
        if (raw == null) return null;
        var points = Course.Smooth(new(), raw, new(), 240, 22);
        double length = 0;
        for (int i = 1; i < points.Count; i++) length += Geo.Meters(points[i - 1], points[i]);
        if (length > nearest * 1.9) return null;

        return Fill(_ground, town, points, targetLevel, double.NegativeInfinity, double.PositiveInfinity, 5.5, 16);
    }

    /// <summary>A side cut: out of the river above the town and back into it below.</summary>
    private Canal? CutPast(Settlement town)
    {
        var channels = _rivers.ChannelsNear(town.Position, 9000);
        // The valley as the river has shaped it, meadows and all.
        var valley = new WorkedGround(_ground, channels.SelectMany(LocalWorks.WorksOf));
        var course = channels.GroupBy(c => c.River)
            .Select(g => g.SelectMany(c => c.Points.Zip(c.Level, c.HalfWidth)).ToArray())
            .MinBy(c => c.Min(p => (p.First - town.Position).LengthSquared));
        if (course == null) return null;
        int at = 0;
        for (int i = 1; i < course.Length; i++)
            if ((course[i].First - town.Position).LengthSquared < (course[at].First - town.Position).LengthSquared) at = i;
        if (course[at].Third < 4 || Geo.Meters(course[at].First, town.Position) > 1500) return null;

        int up = at, down = at;
        for (double m = 0; up > 0 && m < 1500; up--) m += Geo.Meters(course[up].First, course[up - 1].First);
        for (double m = 0; down + 1 < course.Length && m < 1300; down++) m += Geo.Meters(course[down].First, course[down + 1].First);
        if (at - up < 8 || down - at < 8) return null;
        double top = course[up].Second, bottom = course[down].Second;
        if (top - bottom > 34) return null;                 // a torrent, not a navigation
        // Where the river has already met the tide, boats have no need of a canal.
        for (int i = up; i <= down; i += 3)
            if (_ground.At(course[i].First, 150).HeightMeters < 1) return null;

        // Between the river and the square, as near the square as the ground stays low.
        double gap = Geo.Meters(course[at].First, town.Position), wide0 = course[at].Third;
        double nearest = Math.Clamp(170 / gap, 0.15, 0.7), farthest = Math.Clamp(1 - (wide0 + 60) / gap, 0.1, 0.9);
        Vec3 middle = default;
        for (double t = nearest; middle.LengthSquared == 0; t += 0.06)
        {
            Vec3 p = Vec3.Lerp(town.Position, course[at].First, t).Normalized();
            if (valley.At(p, 150).HeightMeters < top + 5) middle = p;
            else if (t > farthest)
            {
                // The town stands on a bluff: the cut goes through the meadows across the water.
                p = Geo.Offset(course[at].First, Bearing(town.Position, course[at].First), wide0 + 110);
                if (valley.At(p, 150).HeightMeters > top + 5) return null;
                middle = p;
            }
        }
        PathFinder.Spot Look(Vec3 p)
        {
            double h = valley.At(p, 150).HeightMeters, near = double.MaxValue, wide = 0;
            for (int i = up; i <= down; i += 2)
            {
                double d = Geo.Meters(course[i].First, p);
                if (d < near) { near = d; wide = course[i].Third; }
            }
            return new PathFinder.Spot(p, h, 7 * (1 - Geo.Smooth(wide + 25, wide + 90, near))
                                           + 0.5 * Math.Max(0, Math.Max(bottom - h, h - top - 3)));
        }
        static double Step(PathFinder.Spot a, PathFinder.Spot b, double m) => m + 6 * Math.Abs(b.Height - a.Height);
        var first = PathFinder.Find(course[up].First, middle, 60, 700, Look, Step);
        var second = PathFinder.Find(middle, course[down].First, 60, 700, Look, Step);
        if (first == null || second == null) return null;
        var points = Course.Smooth(new(), first.Concat(second.Skip(1)).ToList(), new(), 130, 14);
        return Fill(valley, town, points, bottom, bottom, top, 3.6, 22);
    }

    /// <summary>Works out the pounds, from the bottom end up.</summary>
    private static Canal? Fill(IGround ground, Settlement town, List<Vec3> points, double bottom, double least, double most, double half, double worstAllowed)
    {
        int n = points.Count;
        var level = new double[n];
        var locks = new List<Lock>();
        double pound = bottom;
        level[n - 1] = pound;
        double worst = 0;
        int sinceLock = 1000;
        for (int i = n - 2; i >= 0; i--)
        {
            double height = ground.At(points[i], 150).HeightMeters - 1.0, land = Math.Clamp(height, least, most);
            sinceLock++;
            // A lock when the ground has really changed, and room for a boat to lie between two.
            if (Math.Abs(land - pound) > Rise * 0.8 && sinceLock > 5 && i > 3)
            {
                double next = pound + Math.Sign(land - pound) * Rise;
                locks.Add(new Lock(points[i], next > pound ? points[i + 1] : points[i - 1],
                                   Math.Max(next, pound), Math.Min(next, pound), half));
                pound = next;
                sinceLock = 0;
            }
            level[i] = pound;
            worst = Math.Max(worst, Math.Abs(land - pound));
            // Nobody digs through a hill. Next to the river the ground is the river's own bank.
            if (i > 8 && i < n - 9 && Math.Abs(height - pound) > DeepestCut) return null;
        }
        return worst > worstAllowed || locks.Count > 26 ? null : new Canal(town.Id, points.ToArray(), level, half, locks);
    }

    private static double Bearing(Vec3 from, Vec3 to)
    {
        var (x, y) = new LocalFrame(from).ToLocal(to);
        return Math.Atan2(x, y);
    }
}
