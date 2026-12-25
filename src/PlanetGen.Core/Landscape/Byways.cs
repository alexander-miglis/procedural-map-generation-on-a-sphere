using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Where boats land that has no town: a jetty out to water deep enough for a small ship.</summary>
/// <param name="Head">The landward end of the jetty, where the track comes down to it.</param>
/// <param name="Seaward">Which way it runs out, radians clockwise from north.</param>
public sealed record Landing(Vec3 Head, double Seaward, double Length);

/// <summary>
/// The tracks that nobody planned: from the door of a farm, a lighthouse or a lone hamlet to wherever its
/// people have to go. On the mainland that is the nearest road, or a neighbour who has a way there already;
/// on an island it is the hamlet, or else the nearest place a boat can land, and then there is a jetty.
///
/// The search spreads out from the door over the ground, as somebody would who walks round a hill and an
/// inlet, so what it arrives at is the nearest on foot and not on the map.
/// </summary>
internal sealed class Byways
{
    /// <summary>Half the width of one, metres.</summary>
    public const double HalfWidth = 1.3;

    private const int MostSpots = 12_000;

    private readonly IGround _ground;
    private readonly RoadNetwork _roads;
    private readonly CanalNetwork _canals;

    public Byways(IGround ground, RoadNetwork roads, CanalNetwork canals)
    {
        _ground = ground;
        _roads = roads;
        _canals = canals;
    }

    /// <summary>A way that was found, and the landing at the end of it if that is where it goes.</summary>
    public sealed record Found(Carriageway Track, Landing? Landing);

    /// <summary>The nearest road to a point as the crow flies, metres; infinite if there is none within reach.</summary>
    public double RoadGap(Vec3 p, double within)
    {
        double best = double.PositiveInfinity;
        foreach (Carriageway way in _roads.Near(p, within))
            for (int i = 0; i < way.Points.Length; i++)
                if (!way.OffGround[i]) best = Math.Min(best, Geo.Meters(way.Points[i], p));
        return best <= within ? best : double.PositiveInfinity;
    }

    /// <summary>The way from a door to the road, to one of some other places, or to the water.</summary>
    /// <param name="door">Where it begins.</param>
    /// <param name="gate">Where it leaves the yard. It does not come back over the yard, whichever way it turns then.</param>
    /// <param name="yard">Size of the yard, metres; zero if door and gate are the same.</param>
    /// <param name="gap">How far the nearest road is, if there is one.</param>
    /// <param name="joins">Places it may as well end at, and whether that would lead anywhere.</param>
    /// <returns>Null if there is no way out of there, or none within a few hours' walk.</returns>
    public Found? From(Vec3 door, Vec3 gate, double yard, double gap, IReadOnlyList<(Vec3 At, Func<bool> Leads)> joins, double half = HalfWidth)
    {
        // Strides to suit the distance, so that a near road is found by a path that is worth looking at.
        double near = joins.Select(j => Geo.Meters(j.At, door)).Append(gap).Min();
        const double Finest = 34;
        for (double stride = Math.Clamp(near / 18, 22, double.IsInfinity(near) ? Finest : 110); stride <= 260; stride *= 2.2)
        {
            var (path, landing, penned) = Spread(door, gate, yard, gap, joins, stride, false);
            if (path != null) return new Found(Tread(path, stride, half), landing);
            if (penned || double.IsInfinity(near)) break;
        }
        // Then there has to be some way off, if it takes steps in the rock or a jetty over the shallows.
        var (poor, place, _) = Spread(door, gate, yard, gap, joins, Finest, true);
        return poor == null ? null : new Found(Tread(poor, Finest, half), place);
    }

    private (List<Vec3>? Path, Landing? Landing, bool Penned) Spread(Vec3 door, Vec3 gate, double yard, double gap,
        IReadOnlyList<(Vec3 At, Func<bool> Leads)> joins, double stride, bool anywhere)
    {
        var frame = new LocalFrame(gate);
        double reach = stride * Math.Sqrt(MostSpots / Math.PI);
        var (yardX, yardY) = frame.ToLocal(Geo.Meters(door, gate) < 1 ? gate : Geo.Offset(gate, Bearing(gate, door), yard));
        var goals = new Dictionary<(int, int), (Vec3 At, Func<bool>? Leads)>();
        (int X, int Y) CellOf(Vec3 p)
        {
            var (x, y) = frame.ToLocal(p);
            return ((int)Math.Round(x / stride), (int)Math.Round(y / stride));
        }
        if (gap < reach)
            foreach (Carriageway way in _roads.Near(gate, Math.Min(reach, gap * 2.5 + 600)))
                for (int i = 0; i < way.Points.Length; i++)
                    if (!way.OffGround[i]) goals.TryAdd(CellOf(way.Points[i]), (way.Points[i], null));
        foreach (var join in joins)
            if (Geo.Meters(join.At, gate) < reach) goals.TryAdd(CellOf(join.At), join);

        WorkedGround ground = _roads.WetGround(gate, Math.Min(reach, 9000));
        var seen = new Dictionary<(int, int), (double Land, bool Wet)>();
        (double Land, bool Wet) Look((int X, int Y) c)
        {
            if (seen.TryGetValue(c, out var known)) return known;
            double h = ground.At(frame.ToWorld(c.X * stride, c.Y * stride), Math.Max(stride, 30), out double water).HeightMeters;
            return seen[c] = (h, !double.IsNegativeInfinity(water));
        }

        var best = new Dictionary<(int, int), double> { [(0, 0)] = 0 };
        var from = new Dictionary<(int, int), (int, int)>();
        var done = new HashSet<(int, int)>();
        var queue = new PriorityQueue<(int X, int Y), double>();
        queue.Enqueue((0, 0), 0);
        var refused = new List<Vec3>();
        ((int, int) End, Landing Place)? shore = null;
        while (done.Count < MostSpots && queue.TryDequeue(out var at, out _))
        {
            if (!done.Add(at)) continue;
            if (goals.TryGetValue(at, out var goal) && (goal.Leads == null || goal.Leads())) return (Back(at, goal.At), null, false);
            var (land, wet) = Look(at);
            bool coast = false;
            foreach (var (dx, dy) in Moves)
            {
                (int X, int Y) next = (at.X + dx, at.Y + dy);
                if (done.Contains(next)) continue;
                var (there, under) = Look(next);
                if (there < 0.8) { coast = true; continue; }
                double meters = stride * Math.Sqrt(dx * dx + dy * dy), grade = Math.Abs(there - land) / meters;
                double x = next.X * stride - yardX, y = next.Y * stride - yardY;
                bool inYard = yard > 0 && x * x + y * y < yard * yard;
                double cost = best[at] + meters * (1 + 45 * grade * grade + (grade > 0.45 ? 25 : 0) + (wet || under ? 7 : 0) + (inYard ? 20 : 0));
                if (best.TryGetValue(next, out double was) && was <= cost) continue;
                best[next] = cost;
                from[next] = at;
                queue.Enqueue(next, cost);
            }
            if (!coast || shore != null || wet || land > (anywhere ? 40 : 14) || refused.Count > 45) continue;
            Vec3 here = frame.ToWorld(at.X * stride, at.Y * stride);
            if (refused.Any(r => Geo.Meters(r, here) < 1.6 * stride)) continue;
            if (LandingBy(here, stride, anywhere) is { } place) shore = (at, place); else refused.Add(here);
        }
        // No road within a few hours' walk of the landing: then it is by boat that they go.
        if (shore is { } end) return (Back(end.End, end.Place.Head), end.Place, false);
        return (null, null, done.Count < MostSpots);

        List<Vec3> Back((int X, int Y) end, Vec3 last)
        {
            var path = new List<Vec3> { last };
            for (var c = end; from.TryGetValue(c, out var before); c = before)
                if (c != end) path.Add(frame.ToWorld(c.X * stride, c.Y * stride));
            path.Add(gate);
            if (Geo.Meters(gate, door) > 1) path.Add(door);
            path.Reverse();
            return path;
        }
    }

    private static readonly (int, int)[] Moves =
    {
        (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1),
        (2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2)
    };

    private static double Bearing(Vec3 from, Vec3 to)
    {
        Vec3.TangentFrame(from, out Vec3 east, out Vec3 north);
        return Math.Atan2(to.Dot(east), to.Dot(north));
    }

    /// <summary>A jetty near a point of the shore, if the beach is low there and deep water not too far out.</summary>
    /// <param name="anywhere">Whether a poor place will do, for want of a better one.</param>
    internal Landing? LandingBy(Vec3 near, double within, bool anywhere)
    {
        double enough = anywhere ? 0.55 : 1.15, longest = anywhere ? 150 : 72;
        double Height(Vec3 p, double detail = 8) => _ground.At(p, detail).HeightMeters;
        double far = Math.Max(2.5 * within, 90), nearest = far, way = 0;
        for (int i = 0; i < 16; i++)
            for (double d = 6; d < nearest; d += 6)
                if (Height(Geo.Offset(near, i * Math.PI / 8, d), 12) < 0) { nearest = d; way = i * Math.PI / 8; break; }
        if (nearest >= far) return null;
        Vec3 edge = Geo.Offset(near, way, nearest);
        // Square to the shore, which is seldom square to where one came from.
        double x = 0, y = 0;
        for (int i = 0; i < 16; i++)
            if (Height(Geo.Offset(edge, i * Math.PI / 8, 26), 12) < 0) { x += Math.Sin(i * Math.PI / 8); y += Math.Cos(i * Math.PI / 8); }
        if (x * x + y * y > 1) way = Math.Atan2(x, y);

        Vec3 head = edge;
        for (double back = 2; Height(head, 6) < 0.75; back += 2)
        {
            if (back > 36) return null;
            head = Geo.Offset(edge, way + Math.PI, back);
        }
        if (Height(Geo.Offset(head, way + Math.PI, 14)) > (anywhere ? 30 : 6.5)) return null;
        for (double d = 4; d <= longest; d += 4)
        {
            if (-Height(Geo.Offset(head, way, d), 6) < enough) continue;
            // Out to sea it has to stay water, or it is a pool behind a bar.
            if (Height(Geo.Offset(head, way, d + 60), 30) > (anywhere ? -0.4 : -enough) || Height(Geo.Offset(head, way, d + 220), 60) > (anywhere ? -0.5 : -2)) return null;
            return new Landing(head, way, Math.Max(d + 9, 16));
        }
        return null;
    }

    /// <summary>The path as a track: smooth, lying on the ground as it is, with bridges where it has to have them.</summary>
    /// <param name="levelled">Dug and filled as a road is, and not only trodden.</param>
    internal Carriageway Tread(List<Vec3> path, double stride, double half = HalfWidth, bool levelled = false, double spacing = 9)
    {
        List<Vec3> points = Course.Smooth(new(), path, new(), Math.Clamp(stride * 1.1, 25, 120), spacing);
        Vec3 middle = points[points.Count / 2], door = points[0], end = points[^1];
        double reach = points.Max(p => Geo.Meters(p, middle)) + 200;
        // A number of its own, below those that towns give to their streets.
        double own = Geo.Hash((long)(door.X * 1e8) ^ (long)(end.X * 1e8), (long)(door.Y * 1e8), (long)(end.Z * 1e8));
        // One that is levelled has it far above those of the roads between towns.
        int road = levelled ? 1_500_000_000 + (int)(own * 6e8) : -2 - (int)(own * 2e9);
        return RoadNetwork.Lay(road, 0, points, 0, points.Count - 1, RoadGrade.Track, half, _roads.WetGround(middle, reach), _canals.Near(middle, reach));
    }
}
