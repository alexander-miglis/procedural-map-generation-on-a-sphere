using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>
/// The ruins as the people round about know them: where there is room for one, and the way that leads
/// there. Near a village somebody still fetches stone or drives sheep to it, and it has a proper road;
/// elsewhere only the curious go, and their feet have made a path.
/// </summary>
public sealed partial class Countryside
{
    /// <summary>Half the width of a path that is only walked, and of the road where a village is near, metres.</summary>
    private const double PathHalf = 0.7, RoadHalf = 1.7;

    /// <summary>So near a village has made a road of it, metres.</summary>
    private const double Village = 4000;

    /// <summary>The longest path anybody would tread to a road, and between two ruins, metres.</summary>
    private const double LongestWalk = 45_000, LongestTrail = 27_000;

    private readonly Ruins _ruins;
    private readonly Lazy<SphereIndex<int>> _roadsBy;

    private SphereIndex<int> IndexRoads()
    {
        var index = new SphereIndex<int>(80_000);
        for (int i = 0; i < _people.Roads.Count; i++)
            foreach (int region in _people.Roads[i].Regions) index.Add(_people.Planet.Mesh.RegionXyz[region], i);
        return index;
    }

    // ---------------------------------------------------------------- room for one

    /// <summary>Whether a circle is clear of towns, hamlets, roads, canals and lighthouses.</summary>
    internal bool Free(Vec3 at, double radius)
    {
        foreach (var (_, town, meters) in _towns.Near(at, radius + 6000))
            if (meters < town.BuiltRadius * 1.6 + radius + 150) return false;
        foreach (Place hamlet in HamletsNear(at, radius + 700))
            if (Geo.Meters(hamlet.Position, at) < hamlet.BuiltRadius * 1.4 + radius + 60) return false;
        foreach (Carriageway way in _roads.Near(at, radius + 100))
            foreach (Vec3 q in way.Points)
                if (Geo.Meters(q, at) < radius + way.HalfWidth + 14) return false;
        foreach (Canal canal in _canals.Near(at, radius + 100))
            foreach (Vec3 q in canal.Points)
                if (Geo.Meters(q, at) < radius + canal.HalfWidth + 14) return false;
        return _lights.Near(at, radius + 150).Count == 0;
    }

    // ---------------------------------------------------------------- the way there

    /// <summary>How one gets to a ruin: the tracks from its gate, and the landing at the end of them if one has to come by boat.</summary>
    public WayOut? WayFrom(RuinSite ruin) => Way((ruin.At.X, ruin.At.Y, ruin.At.Z), () => FindWay(ruin));

    private WayOut? FindWay(RuinSite ruin)
    {
        Vec3 gate = ruin.Gate;
        List<Place> hamlets = HamletsNear(gate, Neighbourly + FarmSpacing);
        List<Place> places = [.. _towns.Near(gate, Neighbourly).Select(t => t.Item), .. hamlets, .. FarmsNear(gate, 2600, hamlets)];
        bool cart = places.Any(o => o.Kind != PlaceKind.Farm && Geo.Meters(o.Position, gate) < Village + o.BuiltRadius);
        List<(Vec3 At, double Meters)> roads = RoadsFrom(gate, places);
        double gap = roads.Count > 0 ? roads[0].Meters : double.PositiveInfinity;

        // Wherever else there is a way already, if that is nearer.
        var goals = new List<(Vec3 At, double Meters, Func<bool>? Leads, RuinSite? Ruin)>();
        foreach (var (at, meters) in roads) goals.Add((at, meters, null, null));
        foreach (Place o in places)
        {
            double meters = Geo.Meters(o.Position, gate);
            if (o.Settlement != null || meters > gap * 0.6 || (o.Kind == PlaceKind.Hamlet && OnRoad(o.Position))) continue;
            goals.Add((o.Kind == PlaceKind.Farm ? Geo.Offset(o.Position, FacingOf(o.Position), 24) : o.Position, meters, () => WayFrom(o) != null, null));
        }
        // Only toward one that is nearer a road, so that following them from one to the next leads out in the end.
        List<RuinSite> others = [];
        bool onward = false;
        foreach (double far in (ReadOnlySpan<double>)[8000, 14_000, 20_000, LongestTrail])
        {
            if (onward || gap < far * 1.2) break;
            others = _ruins.Near(gate, far).Where(o => o.Id != ruin.Id).ToList();
            foreach (RuinSite o in others)
                if (RoadGap(o.Gate) < gap - 60) { goals.Add((o.Gate, Geo.Meters(o.Gate, gate), null, o)); onward = true; }
        }

        Path? best = null;
        int tries = 0;
        // Whether a neighbour has a way takes long to find out, so they come last.
        foreach (var (at, meters, leads, other) in goals.OrderBy(g => g.Leads == null ? 0 : 1).ThenBy(g => g.Meters))
        {
            if (best != null && meters > best.Length * (leads == null ? 1 : 0.6)) continue;
            if (tries >= 5) break;
            tries++;
            if (Trail(ruin, at, cart, places, other) is { } found && (best == null || found.Length < best.Length) && (leads == null || leads())) best = found;
        }
        if (best != null) return new WayOut([Tread(best, cart)], null);

        // No road to be had: down to the water, and if that is too far, on to the next ruin.
        if (Ashore(ruin, places) is { } landing) return landing;
        foreach (RuinSite o in others.OrderBy(o => Geo.Meters(o.Gate, gate)).Take(3))
        {
            // Of two that lead to each other there is one path, whichever is asked.
            var (from, to) = o.Id < ruin.Id ? (o, ruin) : (ruin, o);
            if (Trail(from, to.Gate, false, places, to) is { } between) return new WayOut([Tread(between, false)], null);
        }
        // An island with cliffs all round has some gully that a goat would know.
        return _byways.From(ruin.At, gate, Geo.Meters(ruin.At, gate), double.PositiveInfinity, [], PathHalf) is { } gully ? new WayOut([gully.Track], gully.Landing) : null;
    }

    /// <summary>A way that was found in strides of some length, and how to look at it again more closely.</summary>
    private sealed record Path(List<Vec3> Points, double Length, Func<List<Vec3>>? Closer);

    private Carriageway Tread(Path found, bool cart)
    {
        List<Vec3> path = found.Closer?.Invoke() ?? found.Points;
        if (cart)
        {
            Carriageway road = _byways.Tread(path, 40, RoadHalf, true);
            // Where it would lie in a cutting deeper than a village digs, they have left it as it was.
            double deepest = 0;
            for (int i = 0; i < road.Points.Length; i += 2)
                if (!road.OffGround[i]) deepest = Math.Max(deepest, _ground.At(road.Points[i], 40).HeightMeters - road.Level[i]);
            if (deepest < 5) return road;
        }
        return _byways.Tread(path, 30, cart ? Byways.HalfWidth : PathHalf, spacing: found.Length > 5000 ? 13 : 9);
    }

    /// <summary>Metres to the nearest road, near enough; infinite if there is none for a day's ride.</summary>
    private double RoadGap(Vec3 p) => FarRoad(p, 85_000)?.Meters ?? double.PositiveInfinity;

    /// <summary>Which way the nearest road lies, radians clockwise from north, if there is one within a distance.</summary>
    internal double? Roadward(Vec3 p, double within)
    {
        if (FarRoad(p, within) is not { } road) return null;
        var (x, y) = new LocalFrame(p).ToLocal(road.At);
        return Math.Atan2(x, y);
    }

    /// <summary>The nearest road from its two-kilometre stages, without surveying it.</summary>
    private (Vec3 At, double Meters)? FarRoad(Vec3 p, double within)
    {
        (Vec3 At, double Meters)? best = null;
        foreach (int road in _roadsBy.Value.Near(p, within + 50_000).Select(x => x.Item).Distinct())
        {
            if (_roads.StagesOf(road) is not { } stages) continue;
            for (int i = 1; i < stages.Length; i++)
            {
                Vec3 a = stages[i - 1], along = stages[i] - a;
                double t = Math.Clamp((p - a).Dot(along) / Math.Max(along.LengthSquared, 1e-18), 0, 1);
                Vec3 q = (a + along * t).Normalized();
                if (Geo.Meters(q, p) is var meters && meters < within && (best == null || meters < best.Value.Meters)) best = (q, meters);
            }
        }
        return best;
    }

    /// <summary>The nearest points of the roads about, not in the middle of a town. More than one, since the nearest may be over a river.</summary>
    private List<(Vec3 At, double Meters)> RoadsFrom(Vec3 gate, List<Place> places)
    {
        double reach = 4500;
        Vec3 about = gate;
        if (_byways.RoadGap(gate, reach) > reach)
        {
            if (FarRoad(gate, LongestWalk) is not { } far) return [];
            (about, reach) = (far.At, 1500);
        }
        var points = new List<(Vec3 At, double Meters)>();
        foreach (Carriageway way in _roads.Near(about, reach))
            for (int i = 0; i < way.Points.Length; i++)
                if (!way.OffGround[i] && !places.Any(o => o.Kind != PlaceKind.Farm && Geo.Meters(o.Position, way.Points[i]) < Math.Max(o.BuiltRadius * 1.25, 60)))
                    points.Add((way.Points[i], Geo.Meters(way.Points[i], gate)));
        var picked = new List<(Vec3 At, double Meters)>();
        foreach (var point in points.OrderBy(q => q.Meters))
        {
            if (picked.Count == 3) break;
            if (picked.All(o => Geo.Meters(o.At, point.At) > Math.Max(700, 0.5 * o.Meters))) picked.Add(point);
        }
        return picked;
    }

    /// <summary>
    /// The path between two points that somebody on foot would find, or with a cart; null if there is none.
    /// A long one is found in large strides first and then looked at again more closely.
    /// </summary>
    private Path? Trail(RuinSite ruin, Vec3 to, bool cart, List<Place> places, RuinSite? other = null)
    {
        Vec3 from = ruin.Gate;
        double length = Geo.Meters(from, to);
        if (length < 40) return new Path([from, to], length, null);
        // Some steps straight on from the gate, before it turns to where it is going.
        Vec3 ahead = Geo.Offset(from, ruin.Facing, 16);
        bool straight = _ground.At(ahead, 16).HeightMeters > 1;
        if (straight) from = ahead;
        Vec3 middle = (from + to).Normalized();
        double stride = cart ? Math.Clamp(length / 26, 20, 90) : Math.Clamp(length / 34, 18, 260), aside = Math.Clamp(length * 0.45, 260, 7000);
        WorkedGround ground = _roads.WetGround(middle, length * 0.55 + Math.Min(aside, 2500));
        var shun = places.Where(o => Geo.Meters(o.Position, to) > 60).Select(o => (o.Position, Radius: o.Kind == PlaceKind.Farm ? 50 : o.BuiltRadius * 1.15))
            .Concat(new[] { from, to }.SelectMany(p => _ruins.Near(p, 1500)).Distinct().Select(r => (Position: r.At, Radius: r.Extent + 6))).ToArray();
        List<Vec3>? Find(Vec3 a, Vec3 b, double step, double corridor)
        {
            PathFinder.Spot Look(Vec3 p)
            {
                double h = ground.At(p, Math.Max(step * 0.8, 24), out double water).HeightMeters, dear = double.IsNegativeInfinity(water) ? 0 : 9;
                if (h < 0.8) return new PathFinder.Spot(p, h, double.PositiveInfinity);
                foreach (var (at, radius) in shun) if (Geo.Meters(at, p) < radius) dear += 8;
                return new PathFinder.Spot(p, h, dear);
            }
            double Step(PathFinder.Spot s, PathFinder.Spot t, double m)
            {
                double grade = Math.Abs(t.Height - s.Height) / m;
                return cart ? m * (1 + grade * grade / 0.0064 + (grade > 0.16 ? 14 : 0)) : m * (1 + grade * grade / 0.045 + (grade > 0.55 ? 14 : 0));
            }
            return PathFinder.Find(a, b, step, corridor, Look, Step);
        }
        if (Find(from, to, stride, aside) is not { } path) return null;
        double walked = 0;
        for (int i = 1; i < path.Count; i++) walked += Geo.Meters(path[i - 1], path[i]);
        List<Vec3> Whole(IEnumerable<Vec3> points) => straight ? [ruin.Gate, .. points] : [.. points];
        return new Path(Whole(path), walked, Closer);

        List<Vec3> Closer()
        {
            List<Vec3> whole = Skirt(stride > 60 ? Again() : Whole(path), ruin);
            if (other == null) return whole;
            whole.Reverse();
            whole = Skirt(whole, other);
            whole.Reverse();
            return whole;
        }
        List<Vec3> Again()
        {
            int each = Math.Max(2, (int)Math.Round(1100 / stride)), parts = (path.Count - 2) / each + 1;
            var closer = new List<Vec3>?[parts];
            Parallel.For(0, parts, i =>
            {
                Vec3 a = path[i * each], b = path[Math.Min((i + 1) * each, path.Count - 1)];
                closer[i] = Find(a, b, 55, 280) ?? path.GetRange(i * each, Math.Min(each, path.Count - 1 - i * each) + 1);
            });
            return Whole(closer.SelectMany((part, i) => i == 0 ? part! : part!.Skip(1)));
        }
    }

    /// <summary>
    /// The first of a path that begins at a ruin's gate, taken round the stones if it is going the other
    /// way. The strides it was found in are longer than most of them are wide.
    /// </summary>
    private List<Vec3> Skirt(List<Vec3> path, RuinSite ruin)
    {
        var frame = new LocalFrame(ruin.At);
        // Rounding its corners takes it closer in again.
        const double Clear = 5;
        var stones = ruin.Pieces.Select(p =>
        {
            var (width, depth) = Towns.Footprint.Of(p.What);
            var (x, y) = frame.ToLocal(p.At);
            return (X: x, Y: y, Sin: Math.Sin(p.Heading), Cos: Math.Cos(p.Heading), Width: width / 2 + Clear, Depth: depth / 2 + Clear);
        }).ToArray();
        bool Stony(Vec3 p)
        {
            var (x, y) = frame.ToLocal(p);
            foreach (var s in stones)
                if (Math.Abs((x - s.X) * s.Cos - (y - s.Y) * s.Sin) < s.Width && Math.Abs((x - s.X) * s.Sin + (y - s.Y) * s.Cos) < s.Depth) return true;
            return false;
        }
        int end = 1;
        while (end < path.Count - 1 && Geo.Meters(path[end], ruin.At) < ruin.Extent + 30) end++;
        int start = path.Count > 2 && Geo.Meters(path[0], path[1]) < 20 ? 1 : 0;
        if (start >= end) return path;
        bool clear = true;
        for (int i = start + 1; i <= end && clear; i++)
            for (int k = 1; k < 12 && clear; k++) clear = !Stony(Vec3.Lerp(path[i - 1], path[i], k / 12.0).Normalized());
        if (clear) return path;
        double step = Math.Clamp(ruin.Extent / 9, 5, 14);
        var round = PathFinder.Find(path[start], path[end], step, ruin.Extent * 1.3 + 40, p =>
        {
            double h = _ground.At(p, 16).HeightMeters;
            return new PathFinder.Spot(p, h, h < 0.8 ? double.PositiveInfinity : Stony(p) ? 60 : 0);
        }, (s, t, m) => m * (1 + (t.Height - s.Height) * (t.Height - s.Height) / (m * m * 0.05)));
        return round == null ? path : [.. path.Take(start), .. round, .. path.Skip(end + 1)];
    }

    /// <summary>The nearest place on the shore where a boat can lie, and the path down to it.</summary>
    private WayOut? Ashore(RuinSite ruin, List<Place> places)
    {
        Vec3 gate = ruin.Gate;
        var shores = new List<(Vec3 At, double Meters)>();
        double dry = 0;
        foreach (double far in (ReadOnlySpan<double>)[60, 130, 230, 380, 600, 900, 1300, 1900, 2700, 3800, 5200, 7000, 9500, 12_500])
        {
            for (int i = 0; i < 16; i++)
            {
                double way = i * Math.PI / 8;
                if (_ground.At(Geo.Offset(gate, way, far), 60).HeightMeters > -0.5) continue;
                double near = dry, wet = far;
                while (wet - near > 8)
                {
                    double half = (near + wet) / 2;
                    if (_ground.At(Geo.Offset(gate, way, half), 12).HeightMeters > 0.4) near = half; else wet = half;
                }
                shores.Add((Geo.Offset(gate, way, near), near));
            }
            dry = far;
            if (shores.Count >= 5) break;
        }
        foreach (bool anywhere in (ReadOnlySpan<bool>)[false, true])
            foreach (var (at, _) in shores.OrderBy(s => s.Meters).Take(20))
                if (_byways.LandingBy(at, 34, anywhere) is { } landing && Trail(ruin, landing.Head, false, places) is { } path)
                    return new WayOut([Tread(path, false)], landing);
        return null;
    }

    // ---------------------------------------------------------------- as it lies there

    /// <summary>A ruin as a holding that nobody holds: the stones, the paths, and sheep if anybody has any.</summary>
    private Holding LayOut(RuinSite ruin)
    {
        int region = RegionAt(ruin.At);
        double warmth = _people.Planet.RegionTemperature[region], damp = _people.Planet.RegionMoisture[region];
        var place = new Place(PlaceKind.Farm, ruin.At, 0, warmth, damp, null, ruin.Seed) { Culture = ruin.Culture };
        var made = new Made();
        WayOut? way = WayFrom(ruin);
        // What lay loose on the path has been kicked aside.
        made.Buildings.AddRange(ruin.Pieces.Where(p => p.What is not (Structure.Rubble or Structure.FallenColumn) || way?.Tracks.Any(t => Across(t, p)) != true));
        made.Earthworks.AddRange(ruin.Earthworks);
        made.Fields.AddRange(ruin.Grounds);
        if (way?.Landing is { } landing) BuildLanding(landing, ruin.Culture, made);
        return new Holding(place, ruin.Extent + 20, made.Fields, made.Boundaries, made.Buildings, made.Earthworks, [.. ruin.Walks, .. way?.Tracks ?? []], made.Herds);
    }

    private static bool Across(Carriageway way, Placement piece)
    {
        var (width, depth) = Towns.Footprint.Of(piece.What);
        double reach = Math.Max(width, depth) / 2 + way.HalfWidth;
        for (int i = 0; i < way.Points.Length; i++)
            if (Geo.Meters(way.Points[i], piece.At) < reach || i > 0 && Geo.Meters((way.Points[i - 1] + way.Points[i]).Normalized(), piece.At) < reach) return true;
        return false;
    }

    /// <summary>The ways to the ruins about, for whoever has to leave a gap in a hedge for them.</summary>
    private IEnumerable<Carriageway> RuinWays(Vec3 p, double meters)
        => _ruins.Near(p, meters).SelectMany(r => WayFrom(r)?.Tracks ?? []);
}
