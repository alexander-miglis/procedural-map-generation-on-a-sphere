using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>A place and the land it works.</summary>
public sealed record Holding(
    Place Place, double FieldRadius,
    IReadOnlyList<Patch> Fields, IReadOnlyList<Boundary> Boundaries,
    IReadOnlyList<Placement> Buildings, IReadOnlyList<Earthwork> Earthworks,
    IReadOnlyList<Carriageway> Byways, IReadOnlyList<Herd> Herds);

/// <summary>How one gets away from a lone house: the tracks, and the landing at the end of them where no road can be reached.</summary>
public sealed record WayOut(IReadOnlyList<Carriageway> Tracks, Landing? Landing);

/// <summary>
/// Farmland. Every town feeds itself from the fields around it; hamlets are strung along the roads
/// between, each with fields of its own; and here and there, far from anything, someone has cleared
/// a farm.
///
/// Fields are laid out as medieval ones were: blocks bent to the lie of the land, each cut into
/// strips that share a direction, three great fields taking turns at wheat, barley and lying fallow.
/// Steep blocks are grazed or, where it is warm, planted with vines. What nobody works stays wild,
/// so the wood comes right down between the furlongs.
/// </summary>
public sealed partial class Countryside
{
    private const double FarthestField = 5200, HamletSpacing = 2400, FarmSpacing = 1500;

    /// <summary>Radius of the smallest island anyone lives on, metres, and of the largest one that is only settled from the sea.</summary>
    private const double SmallestPeopled = 450, LargestIsland = 60_000;

    private readonly Civilization.Civilization _people;
    private readonly IGround _ground;
    private readonly RiverNetwork _rivers;
    private readonly RoadNetwork _roads;
    private readonly CanalNetwork _canals;
    private readonly SphereIndex<Place> _towns = new(60_000);
    private readonly SphereIndex<int> _regions = new(120_000);
    private readonly SphereIndex<int> _islands = new(120_000);
    private readonly Dictionary<int, Lazy<Place[]>> _ashore = new();
    private readonly Dictionary<(double, double, double), Lazy<Holding>> _known = new();
    private readonly Seamarks _lights;
    private readonly Byways _byways;
    private readonly Dictionary<(double, double, double), Lazy<WayOut?>> _waysOut = new();
    private readonly int _seed;

    public Countryside(Civilization.Civilization people, IGround ground, RiverNetwork rivers, RoadNetwork roads, CanalNetwork canals, Seamarks lights, Ruins ruins)
    {
        _lights = lights;
        _ruins = ruins;
        ruins.Country = this;
        _roadsBy = new Lazy<SphereIndex<int>>(IndexRoads);
        _byways = new Byways(ground, roads, canals);
        _people = people;
        _ground = ground;
        _rivers = rivers;
        _roads = roads;
        _canals = canals;
        _seed = people.Planet.Options.Seed;
        Vec3[] centers = people.Planet.Mesh.RegionXyz;
        for (int r = 0; r < centers.Length; r++) _regions.Add(centers[r], r);
        foreach (Settlement s in people.Settlements) _towns.Add(s.Position, PlaceOf(s));
        // Nobody stays under a smoking mountain, or where there is no room for a field.
        Landmark[] marks = people.Planet.Landmarks;
        for (int i = 0; i < marks.Length; i++)
            if (marks[i] is { AtSea: true, Radius: >= SmallestPeopled } m && (m.Kind == LandmarkKind.Island || (m.IsVolcanic && m.Activity < 0.45)))
                _islands.Add(m.Center, i);
    }

    private Place PlaceOf(Settlement s) => new(
        s.Rank switch { SettlementRank.Capital => PlaceKind.Capital, SettlementRank.City => PlaceKind.City, _ => PlaceKind.Town },
        s.Position, s.Population, _people.Planet.RegionTemperature[s.Region], _people.Planet.RegionMoisture[s.Region],
        s, unchecked(_seed * 31 + s.Id * 7919)) { Culture = s.Culture };

    /// <summary>How far out a place's fields go, metres. The bigger the town, the farther its people walk.</summary>
    public static double FieldRadiusOf(Place place) => place.Kind switch
    {
        PlaceKind.Farm => 150 + 200 * Geo.Hash(place.Seed, 3),
        PlaceKind.Hamlet => place.BuiltRadius + 55 * Math.Sqrt(place.Population),
        _ => Math.Min(FarthestField, place.BuiltRadius + 36 * Math.Sqrt(place.Population))
    };

    /// <summary>Whether a town or its fields may reach within a distance of a spot. This asks next to nothing: no town is laid out for it.</summary>
    public bool MayBeWorked(Vec3 p, double meters)
    {
        foreach (var town in _towns.Near(p, meters + FarthestField))
            if (town.Meters < meters + FieldRadiusOf(town.Item) * 1.1) return true;
        return false;
    }

    /// <summary>Everywhere people live within a distance, from capitals down to lone farms.</summary>
    public List<Place> PlacesNear(Vec3 p, double meters)
    {
        var places = _towns.Near(p, meters).Select(t => t.Item).ToList();
        List<Place> hamlets = HamletsNear(p, meters + FarmSpacing);
        places.AddRange(hamlets.Where(h => Geo.Meters(h.Position, p) <= meters));
        places.AddRange(FarmsNear(p, meters, hamlets));
        return places;
    }

    /// <summary>The places whose land reaches within a distance, worked out as needed.</summary>
    public List<Holding> Near(Vec3 p, double meters)
    {
        Place[] places = PlacesNear(p, meters + FarthestField)
            .Where(x => Geo.Meters(x.Position, p) < meters + FieldRadiusOf(x) * 1.3).ToArray();
        var result = new Holding[places.Length];
        Parallel.For(0, places.Length, i =>
        {
            Vec3 at = places[i].Position;
            result[i] = Kept((at.X, at.Y, at.Z), () => LayOut(places[i]));
        });
        return result.Concat(_lights.Near(p, meters).Select(light => Kept(new(light.At.X, light.At.Y, light.At.Z), () => LayOut(light))))
                     // A path begins well before what it leads to.
                     .Concat(_ruins.Near(p, meters + 4000).Select(ruin => Kept(new(ruin.At.X, ruin.At.Y, ruin.At.Z), () => LayOut(ruin)))).ToList();
    }

    private Holding Kept((double, double, double) key, Func<Holding> make)
    {
        Lazy<Holding>? holding;
        lock (_known)
            if (!_known.TryGetValue(key, out holding))
                _known[key] = holding = new Lazy<Holding>(make);
        return holding.Value;
    }

    // ---------------------------------------------------------------- who lives where

    internal int RegionAt(Vec3 p)
    {
        for (double reach = 90_000; reach < 3_000_000; reach *= 2)
        {
            var near = _regions.Near(p, reach).ToList();
            if (near.Count > 0) return near.MinBy(x => x.Meters).Item;
        }
        return 0;
    }

    private double ToNearestTown(Vec3 p, out Place? town)
    {
        var near = _towns.Near(p, 60_000).OrderBy(t => t.Meters).FirstOrDefault();
        town = near.Item;
        return town == null ? double.PositiveInfinity : near.Meters;
    }

    private List<Place> HamletsNear(Vec3 p, double meters)
    {
        var wanted = new List<(Vec3 At, double Claim)>();
        foreach (Carriageway way in _roads.Near(p, meters + HamletSpacing + 1200))
        {
            int middle = way.Points.Length / 2;
            if (way.OffGround[middle]) continue;
            Vec3 at = way.Points[middle];
            if (Geo.Meters(at, p) > meters + HamletSpacing) continue;
            // From where it stands and not from which road it is on: two roads may share the way.
            long key = (long)(at.X * 4e6) * 92821 ^ (long)(at.Y * 4e6) * 689287 ^ (long)(at.Z * 4e6);
            double town = ToNearestTown(at, out Place? near);
            if (near != null && town < FieldRadiusOf(near) * 0.85 + 500) continue;
            double chance = _people.RegionFertility[RegionAt(at)] * (0.22 + 0.65 * Math.Exp(-town / 9000));
            if (Geo.Hash(key, _seed, 11) < chance) wanted.Add((at, Geo.Hash(key, _seed, 12)));
        }
        return wanted
            .Where(h => !wanted.Any(o => (o.Claim > h.Claim || (o.Claim == h.Claim && o.At.X > h.At.X))
                                         && (o.At - h.At).LengthSquared > 0 && Geo.Meters(o.At, h.At) < HamletSpacing))
            .DistinctBy(h => (h.At.X, h.At.Y, h.At.Z))
            .Where(h => Geo.Meters(h.At, p) <= meters && Buildable(h.At, 120, 0.16))
            .Select(h => Settle(PlaceKind.Hamlet, h.At, (int)(40 + 190 * h.Claim * h.Claim), (long)(h.Claim * 1e9)))
            .Concat(IslandersNear(p, meters))
            .ToList();
    }

    /// <summary>
    /// The fishing hamlets of the islands. No road leads there: people came by boat, and settled where
    /// one can be drawn up and the land behind is level.
    /// </summary>
    private IEnumerable<Place> IslandersNear(Vec3 p, double meters)
    {
        foreach (var (_, i, _) in _islands.Near(p, meters + LargestIsland * 1.6))
        {
            Lazy<Place[]>? places;
            lock (_ashore)
                if (!_ashore.TryGetValue(i, out places))
                {
                    int id = i;
                    _ashore[i] = places = new Lazy<Place[]>(() => Land(id));
                }
            foreach (Place place in places.Value)
                if (Geo.Meters(place.Position, p) <= meters) yield return place;
        }
    }

    private Place[] Land(int island)
    {
        Landmark m = _people.Planet.Landmarks[island];
        if (m.Radius > LargestIsland || _people.Planet.RegionTemperature[RegionAt(m.Center)] < 0.2) return [];
        int hamlets = Math.Clamp((int)Math.Round(0.7 + m.Radius / 4200 + Geo.Hash(island, _seed, 41) - 0.5), 0, 9);
        var found = new List<Place>();
        for (int k = 0; k < hamlets; k++)
        {
            Vec3? best = null;
            double least = 0.15;
            for (int i = 0; i < 6; i++)
            {
                double bearing = 2 * Math.PI * (k + 0.1 + 0.8 * Geo.Hash(island, k * 6 + i, 42)) / hamlets;
                if (ShoreOf(m, bearing) is not { } shore) continue;
                foreach (double back in (ReadOnlySpan<double>)[100, 150, 220])
                {
                    Vec3 at = Geo.Offset(m.Center, bearing, shore - back);
                    double steep = Steepness(at, 90, out double height);
                    if (height is < 2.5 or > 40 || steep >= least || Wet(at)) continue;
                    if (found.Any(o => Geo.Meters(o.Position, at) < HamletSpacing)) continue;
                    least = steep;
                    best = at;
                }
            }
            double size = Geo.Hash(island, k, 43);
            if (best is { } place) found.Add(Settle(PlaceKind.Hamlet, place, (int)(35 + 160 * size * size), island * 31L + k));
        }
        return found.ToArray();
    }

    /// <summary>How far from the middle of an island its shore lies in one direction, or null if it is no island after all.</summary>
    private double? ShoreOf(in Landmark m, double bearing)
    {
        const int Steps = 26;
        double last = 0;
        for (int i = 0; i <= Steps; i++)
        {
            double d = 1.9 * m.Radius * i / Steps;
            if (_ground.At(Geo.Offset(m.Center, bearing, d), 90).HeightMeters > 0) { last = d; continue; }
            if (i == 0) return null;
            double dry = last, wet = d;
            while (wet - dry > 6)
            {
                double half = (dry + wet) / 2;
                if (_ground.At(Geo.Offset(m.Center, bearing, half), 30).HeightMeters > 0) dry = half; else wet = half;
            }
            return dry;
        }
        return null;
    }

    private IEnumerable<Place> FarmsNear(Vec3 p, double meters, List<Place> hamlets)
    {
        List<RuinSite> ruins = _ruins.Near(p, meters + 1200);
        foreach (var (at, key) in Geo.Strewn(p, meters, 2300, _seed ^ 0x5f3))
        {
            double town = ToNearestTown(at, out Place? near);
            if (near != null && town < FieldRadiusOf(near)) continue;
            double chance = _people.RegionFertility[RegionAt(at)] * (0.05 + 0.45 * Math.Exp(-town / 11_000));
            if (Geo.Hash(key, _seed, 21) >= chance) continue;
            if (hamlets.Any(h => Geo.Meters(h.Position, at) < FieldRadiusOf(h) + 350)) continue;
            // Someone clearing a farm looks about for level ground first.
            Vec3? yard = null;
            double best = 0.16;
            for (int i = 0; i < 7; i++)
            {
                Vec3 q = Geo.Offset(at, 2 * Math.PI * Geo.Hash(key, i, 22), 90 * i);
                double steep = Steepness(q, 60, out double height);
                if (height < 3 || steep >= best || Wet(q)) continue;
                best = steep;
                yard = q;
            }
            if (yard is { } place && _lights.Near(place, 120).Count == 0 && ruins.All(r => Geo.Meters(r.At, place) > r.Extent + 70)) yield return Settle(PlaceKind.Farm, place, 5 + (int)(9 * Geo.Hash(key, _seed, 23)), key);
        }
    }

    private Place Settle(PlaceKind kind, Vec3 at, int people, long key)
    {
        int region = RegionAt(at);
        return new Place(kind, at, people, _people.Planet.RegionTemperature[region], _people.Planet.RegionMoisture[region],
                         null, (int)(Geo.Hash(key, _seed, 31) * int.MaxValue)) { Culture = CultureOf(region) };
    }

    /// <summary>Whoever rules the land; where nobody does, whoever would feel at home in its weather.</summary>
    internal Culture CultureOf(int region)
    {
        int realm = _people.RegionRealm[region];
        if (realm >= 0) return _people.Realms[realm].Culture;
        double t = _people.Planet.RegionTemperature[region];
        return t < 0.30 ? Culture.Norse : t > 0.66 ? Culture.Iberian : Culture.English;
    }

    private bool Buildable(Vec3 p, double radius, double steepest)
        => Steepness(p, radius, out double height) < steepest && height > 2 && !Wet(p);

    private double Steepness(Vec3 p, double radius, out double height)
    {
        double here = height = _ground.At(p, radius).HeightMeters, most = 0;
        for (int i = 0; i < 4; i++)
            most = Math.Max(most, Math.Abs(_ground.At(Geo.Offset(p, i * Math.PI / 2 + 0.6, radius), radius).HeightMeters - here));
        return most / radius;
    }

    private bool Wet(Vec3 p)
    {
        if (_rivers.LakesNear(p, 60).Any(l => Geo.Meters(l.Center, p) < l.Radius * 1.7 + 60)) return true;
        foreach (var (at, _, half) in _rivers.WatersideNear(p, 9000))
            if (Geo.Meters(at, p) < half + 60) return true;
        foreach (Channel c in _rivers.ChannelsNear(p, 100))
            for (int i = 0; i < c.Points.Length; i++)
                if (Geo.Meters(c.Points[i], p) < c.HalfWidth[i] + 60) return true;
        return false;
    }

    // ---------------------------------------------------------------- laying out the fields

    private Holding LayOut(Place place)
    {
        double radius = FieldRadiusOf(place), reach = radius * 1.35;
        var wet = new List<Earthwork>();
        wet.AddRange(_rivers.ChannelsNear(place.Position, reach).SelectMany(LocalWorks.WorksOf));
        wet.AddRange(_rivers.LakesNear(place.Position, reach).Select(l => l.Basin));
        wet.AddRange(_canals.Near(place.Position, reach).SelectMany(LocalWorks.WorksOf));
        var ground = new WorkedGround(_ground, wet);

        var ways = new SphereIndex<double>(60);
        foreach (Carriageway way in _roads.Near(place.Position, reach))
            foreach (Vec3 q in way.Points)
                if (Geo.Meters(q, place.Position) < reach) ways.Add(q, way.HalfWidth);

        // Nobody clears land that nothing can be brought to or taken away from.
        WayOut? wayOut = WayFrom(place);
        if (wayOut == null && place.Kind == PlaceKind.Farm) return new Holding(place, radius, [], [], [], [], [], []);

        // Whose field is it? Neighbours divide the land between them in proportion to their size.
        Place[] neighbours = PlacesNear(place.Position, reach + FarthestField)
            .Where(o => (o.Position - place.Position).LengthSquared > 0).ToArray();
        foreach (Place o in neighbours.Append(place))
            if (Geo.Meters(o.Position, place.Position) < reach + 600)
                foreach (Vec3 q in (WayFrom(o)?.Tracks ?? []).SelectMany(t => t.Points))
                    if (Geo.Meters(q, place.Position) < reach) ways.Add(q, Byways.HalfWidth);
        foreach (Vec3 q in RuinWays(place.Position, reach + 6000).SelectMany(t => t.Points))
            if (Geo.Meters(q, place.Position) < reach) ways.Add(q, Byways.HalfWidth);
        var rivals = neighbours
            .Select(o => (o.Position, Radius: FieldRadiusOf(o)))
            .Where(o => Geo.Meters(o.Position, place.Position) < reach + o.Radius * 1.3).ToArray();

        var made = new Made();
        if (place.Kind == PlaceKind.Farm) BuildFarm(place, ground, made);
        if (wayOut?.Landing is { } landing) BuildLanding(landing, place.Culture, made);
        LayFields(place, radius, ground, ways, rivals, made);
        return new Holding(place, radius, made.Fields, made.Boundaries, made.Buildings, made.Earthworks, wayOut?.Tracks ?? [], made.Herds);
    }

    // ---------------------------------------------------------------- the way to the door

    /// <summary>
    /// How one gets from a place to a road, or to the sea if it has none; null if there is no way at all.
    /// Nothing to walk for a place that is on a road already.
    /// </summary>
    public WayOut? WayFrom(Place place)
    {
        Vec3 at = place.Position;
        return Way((at.X, at.Y, at.Z), () =>
        {
            if (place.Settlement != null) return new WayOut([], null);
            if (place.Kind == PlaceKind.Hamlet) return OnRoad(at) ? new WayOut([], null) : FindWay(at, at, PlaceKind.Hamlet, 0);
            return FindWay(at, Geo.Offset(at, FacingOf(at), 24), PlaceKind.Farm, 24);
        });
    }

    /// <summary>The same for a light on a headland.</summary>
    public WayOut? WayFrom(Seamark light) => Way((light.At.X, light.At.Y, light.At.Z), () =>
        FindWay(Geo.Offset(light.At, light.Seaward + Math.PI, 6), Geo.Offset(light.At, light.Seaward + Math.PI, 24), PlaceKind.Farm, 12));

    /// <summary>The tracks that come into a place no road goes to.</summary>
    public List<Carriageway> TracksInto(Place place)
    {
        if (OnRoad(place.Position)) return [];
        var tracks = PlacesNear(place.Position, Neighbourly).Where(o => o.Settlement == null).Select(WayFrom)
            .Concat(_lights.Near(place.Position, Neighbourly).Select(WayFrom)).Concat(_ruins.Near(place.Position, Neighbourly).Select(WayFrom))
            .SelectMany(w => w?.Tracks ?? []);
        return tracks.Where(t => Geo.Meters(t.Points[0], place.Position) < 5 || Geo.Meters(t.Points[^1], place.Position) < 5).DistinctBy(t => t.Road).ToList();
    }

    private const double Neighbourly = 6000;

    private bool OnRoad(Vec3 p) => _byways.RoadGap(p, 60) < 60;

    private WayOut? Way((double, double, double) key, Func<WayOut?> find)
    {
        Lazy<WayOut?>? way;
        lock (_waysOut)
            if (!_waysOut.TryGetValue(key, out way)) _waysOut[key] = way = new Lazy<WayOut?>(find);
        return way.Value;
    }

    /// <param name="door">Where it begins.</param>
    /// <param name="gate">Where it leaves the yard, at a distance <paramref name="yard"/> from the middle of it.</param>
    private WayOut? FindWay(Vec3 door, Vec3 gate, PlaceKind kind, double yard)
    {
        double gap = _byways.RoadGap(door, 3500);
        if (double.IsInfinity(gap)) gap = _byways.RoadGap(door, 9000);
        // A neighbour nearer the road has a way there already. On an island all ways lead to the hamlet,
        // and of two hamlets one has to be the first. So nobody waits for somebody who waits for them.
        var joins = new List<(Vec3, Func<bool>)>();
        foreach (Place o in PlacesNear(door, Neighbourly))
        {
            if ((o.Position - door).LengthSquared == 0) continue;
            if (o.Kind == PlaceKind.Farm)
            {
                if (kind == PlaceKind.Farm && _byways.RoadGap(o.Position, 9000) < gap - 60)
                    joins.Add((Geo.Offset(o.Position, FacingOf(o.Position), 24), () => WayFrom(o) != null));
            }
            else if (!OnRoad(o.Position) && (kind == PlaceKind.Farm || o.Settlement != null || o.Position.X > door.X))
                joins.Add((o.Position, () => WayFrom(o) != null));
        }
        if (_byways.From(door, gate, yard, gap, joins) is not { } found) return null;
        var tracks = new List<Carriageway> { found.Track };
        // Goods come over the water even where the next village can be walked to.
        Landing? landing = found.Landing;
        if (landing == null && kind == PlaceKind.Hamlet && _byways.From(door, gate, yard, double.PositiveInfinity, []) is { Landing: { } own } down)
        {
            tracks.Add(down.Track);
            landing = own;
        }
        return new WayOut(tracks, landing);
    }

    /// <summary>A farmyard opens downhill, where the light and the way out are.</summary>
    private double FacingOf(Vec3 yard)
    {
        double low = double.MaxValue, facing = 0;
        for (int i = 0; i < 8; i++)
        {
            double h = _ground.At(Geo.Offset(yard, i * Math.PI / 4, 45), 20).HeightMeters;
            if (h < low) { low = h; facing = i * Math.PI / 4; }
        }
        return facing;
    }

    /// <summary>A jetty, and somewhere dry to leave what came over it.</summary>
    private void BuildLanding(Landing landing, Culture culture, Made made)
    {
        int seed = (int)(Geo.Hash((long)(landing.Head.X * 1e8), (long)(landing.Head.Y * 1e8), 95) * 1e8);
        made.Buildings.Add(new Placement(Structure.Jetty, Geo.Offset(landing.Head, landing.Seaward, landing.Length / 2 - 1.5), landing.Seaward, 0, landing.Length, seed, culture));
        double side = Geo.Hash(seed, 96) < 0.5 ? 1 : -1, inland = landing.Seaward + Math.PI;
        Vec3 hut = Geo.Offset(landing.Head, inland + side * 0.75, 11);
        double level = _ground.At(hut, 5).HeightMeters;
        if (level is < 1 or > 8) return;
        made.Earthworks.Add(new Earthwork(EarthworkKind.Terrace, hut, hut, level, level, 5, 5, 0.25, 8));
        made.Buildings.Add(new Placement(Structure.Shed, hut, landing.Seaward - side * 0.7, level, 0, seed + 1, culture));
    }

    private sealed class Made
    {
        public readonly List<Patch> Fields = new();
        public readonly List<Boundary> Boundaries = new();
        public readonly List<Placement> Buildings = new();
        public readonly List<Earthwork> Earthworks = new();
        public readonly List<Herd> Herds = new();
    }

    private void LayFields(Place place, double radius, WorkedGround ground, SphereIndex<double> ways,
                           (Vec3 Position, double Radius)[] rivals, Made made)
    {
        int seed = place.Seed;
        bool farm = place.Kind == PlaceKind.Farm;
        double across = farm ? 95 : 215, along = farm ? 80 : 160;      // of a block, metres

        // Furrows run level, so that rain stands in them instead of washing the soil downhill.
        double span = Math.Max(200, radius * 0.6);
        Vec3.TangentFrame(place.Position, out Vec3 east, out Vec3 north);
        double gx = _ground.At(Geo.Offset(place.Position, Math.PI / 2, span), span).HeightMeters
                  - _ground.At(Geo.Offset(place.Position, -Math.PI / 2, span), span).HeightMeters;
        double gy = _ground.At(Geo.Offset(place.Position, 0, span), span).HeightMeters
                  - _ground.At(Geo.Offset(place.Position, Math.PI, span), span).HeightMeters;
        Vec3 level = Math.Abs(gx) + Math.Abs(gy) > 1 ? east * -gy + north * gx : east + north * 0.4;
        var frame = new LocalFrame(place.Position, level);
        double turn = Math.Atan2(frame.X.Dot(east), frame.X.Dot(north));      // heading of the frame's x

        var bend = new SimplexNoise3D(seed);
        double sway = farm ? 10 : 120, swayScale = farm ? 1 / 260.0 : 1 / 1100.0;
        (double X, double Y) Corner(int i, int j)
        {
            double x = (i + 0.30 * (Geo.Hash(seed, i, j * 4 + 1) - 0.5)) * across;
            double y = (j + 0.30 * (Geo.Hash(seed, i, j * 4 + 2) - 0.5)) * along;
            return (x + sway * bend.Noise(x * swayScale, y * swayScale, 0.5), y + sway * bend.Noise(x * swayScale, y * swayScale, 7.5));
        }

        double limit = radius * 1.3;
        List<Seamark> lights = _lights.Near(place.Position, limit + across);
        List<RuinSite> ruins = _ruins.Near(place.Position, limit + across + 250);
        int ni = (int)Math.Ceiling(limit / across) + 1, nj = (int)Math.Ceiling(limit / along) + 1;
        double inner = farm ? 34 : place.BuiltRadius * 1.12 + 25;
        var kept = new bool[2 * ni, 2 * nj];
        var grazed = new bool[2 * ni, 2 * nj];
        var steepness = new double[2 * ni, 2 * nj];

        Parallel.For(0, 2 * ni, a =>
        {
            for (int b = 0; b < 2 * nj; b++)
            {
                int i = a - ni, j = b - nj;
                var c = Quad(Corner, i, j);
                double mx = (c[0].X + c[1].X + c[2].X + c[3].X) / 4, my = (c[0].Y + c[1].Y + c[2].Y + c[3].Y) / 4;
                double r = Math.Sqrt(mx * mx + my * my), angle = Math.Atan2(my, mx);
                double edge = radius * (1 + 0.22 * Math.Cos(2 * angle + seed % 7) + 0.14 * Math.Cos(3 * angle + seed % 11)
                                          + 0.10 * Math.Cos(5 * angle + seed % 13));
                if (r > edge || c.Any(q => q.X * q.X + q.Y * q.Y < inner * inner)) continue;
                // The nearer ground is all taken up; farther out there is wood and heath between.
                if (0.5 + 0.5 * bend.Noise(mx / 700, my / 700, 21) < 0.62 * Math.Pow(r / edge, 2.5)) continue;

                Vec3 middle = frame.ToWorld(mx, my);
                bool ours = true;
                foreach (var o in rivals)
                    if (Geo.Meters(o.Position, middle) / o.Radius < r / radius * 1.06) { ours = false; break; }
                foreach (Seamark light in lights) ours &= Geo.Meters(light.At, middle) > across;
                foreach (RuinSite ruin in ruins) ours &= Geo.Meters(ruin.At, middle) > 0.8 * across + ruin.Extent;
                if (!ours) continue;

                double low = double.MaxValue, high = double.MinValue;
                bool dry = true;
                for (int k = 0; k <= 4 && dry; k++)
                {
                    Vec3 q = k == 4 ? middle : frame.ToWorld(c[k].X, c[k].Y);
                    double h = ground.At(q, 90, out double water).HeightMeters;
                    if (h < 1.5 || (k == 4 && !double.IsNegativeInfinity(water))) dry = false;
                    low = Math.Min(low, h);
                    high = Math.Max(high, h);
                }
                double steep = (high - low) / Math.Sqrt(across * across + along * along);
                if (!dry || steep > 0.24) continue;
                kept[a, b] = true;
                steepness[a, b] = steep;
            }
        });

        for (int a = 0; a < 2 * ni; a++)
        for (int b = 0; b < 2 * nj; b++)
        {
            if (!kept[a, b]) continue;
            int i = a - ni, j = b - nj;
            var c = Quad(Corner, i, j);
            double mx = (c[0].X + c[2].X) / 2, my = (c[0].Y + c[2].Y) / 2, r = Math.Sqrt(mx * mx + my * my);
            // The three great fields, each a third of the way round, with a ragged edge between.
            int turnOf = (int)Math.Floor(3 * ((Math.Atan2(my, mx) + 0.7 * bend.Noise(mx / 900, my / 900, 33)) / (2 * Math.PI) + 2)) % 3;
            double luck = Geo.Hash(seed, i * 5 + 1, j * 5 + 1);
            bool wide = Geo.Hash(seed, i, j * 4 + 3) < 0.72;     // strips cut along the furrows, or across
            Cover main = Crop(place, turnOf, steepness[a, b], (r - inner) / Math.Max(radius - inner, 1), luck);
            bool open = main is Cover.Pasture or Cover.Meadow or Cover.Orchard or Cover.Vineyard or Cover.Garden;
            grazed[a, b] = main is Cover.Pasture;

            int strips = open ? 1 : farm ? 1 + (int)(2 * luck) : 3 + (int)(4 * Geo.Hash(seed, i * 3, j * 3 + 2));
            for (int s = 0; s < strips; s++)
            {
                double t0 = s / (double)strips, t1 = (s + 1) / (double)strips;
                var quad = wide
                    ? new[] { Mix(c[0], c[3], t0), Mix(c[1], c[2], t0), Mix(c[1], c[2], t1), Mix(c[0], c[3], t1) }
                    : new[] { Mix(c[0], c[1], t0), Mix(c[0], c[1], t1), Mix(c[3], c[2], t1), Mix(c[3], c[2], t0) };
                // Each strip is another family's, so here and there one goes its own way.
                Cover cover = !open && Geo.Hash(seed, i * 8 + s, j * 8 + 5) < 0.3
                    ? Crop(place, (turnOf + 1) % 3, 0.02, 0.5, Geo.Hash(seed, i * 8 + s, j * 8 + 6)) : main;
                var (p0, p1) = wide ? (quad[0], quad[1]) : (quad[0], quad[3]);
                double heading = turn - Math.Atan2(p1.Y - p0.Y, p1.X - p0.X);
                made.Fields.Add(new Patch(cover, quad.Select(q => frame.ToWorld(q.X, q.Y)).ToArray(), heading,
                                          (int)(Geo.Hash(seed, i * 8 + s, j * 8 + 7) * 1e6)));
                if (cover is Cover.Stubble or Cover.Meadow && Geo.Hash(seed, i * 8 + s, j * 8 + 4) < 0.35)
                    AddStacks(quad, frame, ground, ways, made, seed ^ (i * 977 + j * 131 + s));
            }
            if (main is Cover.Pasture or Cover.Fallow && Geo.Hash(seed, i, j * 4 + 9) < 0.45)
            {
                int herdSeed = (int)(Geo.Hash(seed, i, j * 4 + 10) * 1e6);
                bool cattle = Geo.Hash(herdSeed, 1) < 0.4;
                made.Herds.Add(new Herd(cattle, frame.ToWorld(mx, my), Math.Min(across, along) * 0.36,
                                        cattle ? 3 + herdSeed % 6 : 7 + herdSeed % 16, herdSeed));
            }
        }

        // Something along the edges: always round the beasts, often round the outside, seldom between
        // the strips of a common field.
        Structure kind = place.Temperature < 0.35 || place.Moisture < 0.33 ? Structure.StoneWall
                       : place.Moisture > 0.45 ? Structure.Hedge : Structure.Fence;
        bool Kept(int a, int b) => a >= 0 && b >= 0 && a < 2 * ni && b < 2 * nj && kept[a, b];
        bool Grazed(int a, int b) => Kept(a, b) && grazed[a, b];
        for (int a = 0; a <= 2 * ni; a++)
        for (int b = 0; b <= 2 * nj; b++)
            for (int side = 0; side < 2; side++)
            {
                var (oa, ob) = side == 0 ? (a, b - 1) : (a - 1, b);
                bool one = Kept(a, b), two = Kept(oa, ob);
                if (!one && !two) continue;
                double chance = Grazed(a, b) || Grazed(oa, ob) ? 1 : one != two ? 0.65 : farm ? 0.75 : 0.22;
                int i = a - ni, j = b - nj;
                if (Geo.Hash(seed, i * 2 + side, j * 7 + 3) >= chance) continue;
                var p = Corner(i, j);
                var q = side == 0 ? Corner(i + 1, j) : Corner(i, j + 1);
                AddBoundary(kind, p, q, frame, ground, ways, made, (int)(Geo.Hash(seed, i * 2 + side, j) * 1e6));
            }
    }

    private static Cover Crop(Place place, int turn, double steep, double outward, double luck)
    {
        double t = place.Temperature, m = place.Moisture;
        if (outward < 0.10) return luck < 0.55 ? Cover.Garden : luck < 0.85 ? Cover.Orchard : Cover.Pasture;
        if (steep > 0.12) return t > 0.55 && m < 0.6 && luck < 0.6 ? Cover.Vineyard : Cover.Pasture;
        if (t > 0.74 && m > 0.55)
            return luck < 0.62 && steep < 0.06 ? Cover.Rice : luck < 0.8 ? Cover.Orchard : luck < 0.9 ? Cover.Garden : Cover.Fallow;
        if (t > 0.6 && m < 0.45 && luck > 0.72) return luck > 0.86 ? Cover.Vineyard : Cover.Orchard;
        if (t < 0.35 && luck > 0.5) return Cover.Pasture;
        if (outward > 0.75 && luck > 0.55) return luck > 0.8 ? Cover.Meadow : Cover.Pasture;
        return turn switch
        {
            0 => t < 0.35 ? Cover.Barley : luck < 0.72 ? Cover.Wheat : Cover.Stubble,
            1 => luck < 0.55 ? Cover.Barley : luck < 0.78 ? Cover.Beans : luck < 0.88 ? Cover.Flax : Cover.Wheat,
            _ => luck < 0.45 ? Cover.Fallow : luck < 0.8 ? Cover.Ploughed : Cover.Pasture
        };
    }

    private static (double X, double Y)[] Quad(Func<int, int, (double, double)> corner, int i, int j)
        => new[] { corner(i, j), corner(i + 1, j), corner(i + 1, j + 1), corner(i, j + 1) };

    private static (double X, double Y) Mix((double X, double Y) a, (double X, double Y) b, double t)
        => (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static void AddBoundary(Structure kind, (double X, double Y) a, (double X, double Y) b, LocalFrame frame,
                                    WorkedGround ground, SphereIndex<double> ways, Made made, int seed)
    {
        double length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        int pieces = Math.Max(1, (int)Math.Round(length / 24));
        int gate = (int)(Geo.Hash(seed, 41) * pieces * 1.6);
        for (int k = 0; k < pieces; k++)
        {
            if (k == gate) continue;
            var p = Mix(a, b, k / (double)pieces);
            var q = Mix(a, b, (k + 1) / (double)pieces);
            Vec3 middle = frame.ToWorld((p.X + q.X) / 2, (p.Y + q.Y) / 2);
            if (ways.Near(middle, 18).Any()) continue;
            ground.At(middle, 90, out double water);
            if (!double.IsNegativeInfinity(water)) continue;
            made.Boundaries.Add(new Boundary(kind, frame.ToWorld(p.X, p.Y), frame.ToWorld(q.X, q.Y), seed + k));
        }
    }

    private static void AddStacks((double X, double Y)[] quad, LocalFrame frame, WorkedGround ground,
                                  SphereIndex<double> ways, Made made, int seed)
    {
        int count = 1 + (int)(4 * Geo.Hash(seed, 51));
        for (int k = 0; k < count; k++)
        {
            var p = Mix(Mix(quad[0], quad[1], 0.15 + 0.7 * Geo.Hash(seed, k, 52)),
                        Mix(quad[3], quad[2], 0.15 + 0.7 * Geo.Hash(seed, k, 52)), 0.2 + 0.6 * Geo.Hash(seed, k, 53));
            Vec3 at = frame.ToWorld(p.X, p.Y);
            if (ways.Near(at, 8).Any()) continue;
            made.Buildings.Add(new Placement(Structure.Haystack, at, 0, ground.At(at, 1).HeightMeters, 0, seed + k));
        }
    }

    // ---------------------------------------------------------------- a farm by itself

    private void BuildFarm(Place place, WorkedGround natural, Made made)
    {
        int seed = place.Seed;
        double facing = FacingOf(place.Position);
        double level = natural.At(place.Position, 20).HeightMeters;
        made.Earthworks.Add(new Earthwork(EarthworkKind.Terrace, place.Position, place.Position, level, level, 27, 27, 0.25, 30));
        var ground = new WorkedGround(natural, made.Earthworks);

        void Put(Structure what, double right, double forward, double front)
        {
            Vec3 at = Geo.Offset(place.Position, facing + Math.Atan2(right, forward), Math.Sqrt(right * right + forward * forward));
            made.Buildings.Add(new Placement(what, at, facing + front, ground.At(at, 1).HeightMeters, 0, seed + made.Buildings.Count, place.Culture));
        }
        Structure home = place.Temperature < 0.30 ? Structure.Longhouse
                       : place.Temperature > 0.72 && place.Moisture < 0.35 ? Structure.PlasterHouse : Structure.Farmhouse;
        Put(home, 0, -15, 0);
        double side = Geo.Hash(seed, 61) < 0.5 ? 1 : -1;
        Put(Structure.Barn, 17 * side, 1, -side * Math.PI / 2);
        if (Geo.Hash(seed, 62) < 0.7) Put(Structure.Shed, -14 * side, -6, side * Math.PI / 2);
        if (Geo.Hash(seed, 63) < 0.4) Put(Structure.Barn, -17 * side, 8, side * Math.PI / 2);
        Put(Structure.Well, -4 * side, 3, 0);
        for (int k = 0; k < 1 + (int)(3 * Geo.Hash(seed, 64)); k++) Put(Structure.Haystack, (12 + 6 * k) * side, 16 + 2 * k, 0);

        var yard = new Vec3[8];
        for (int i = 0; i < 8; i++) yard[i] = Geo.Offset(place.Position, -i * Math.PI / 4, 12 + 2 * Geo.Hash(seed, i, 65));
        made.Fields.Add(new Patch(Cover.Dirt, yard, 0, seed));
    }

    // ---------------------------------------------------------------- a light on a headland

    /// <summary>The tower on its levelled top, the keeper's fuel and boat gear beside it, and a path to the nearest road.</summary>
    private Holding LayOut(Seamark light)
    {
        const double Level = 15;
        int region = RegionAt(light.At);
        var place = new Place(PlaceKind.Farm, light.At, 3, _people.Planet.RegionTemperature[region], _people.Planet.RegionMoisture[region], null, light.Seed)
            { Culture = light.Port.Culture };
        var made = new Made();
        made.Earthworks.Add(new Earthwork(EarthworkKind.Terrace, light.At, light.At, light.Level, light.Level, Level, Level, 0.25, 26));
        // The door is on the landward side, out of the spray.
        double inland = light.Seaward + Math.PI, side = Geo.Hash(light.Seed, 91) < 0.5 ? 1 : -1;
        made.Buildings.Add(new Placement(Structure.Lighthouse, light.At, inland, light.Level, 0, light.Seed, place.Culture));
        made.Buildings.Add(new Placement(Structure.Shed, Geo.Offset(light.At, inland + side * 0.95, 13.5), inland + side * 0.95 + Math.PI, light.Level, 0, light.Seed + 1, place.Culture));

        // Kept clear all round, so that no tree stands between the fire and the sea.
        var clear = new Vec3[8];
        for (int i = 0; i < 8; i++) clear[i] = Geo.Offset(light.At, -i * Math.PI / 4, 44 + 10 * Geo.Hash(light.Seed, i, 92));
        made.Fields.Add(new Patch(Cover.Pasture, clear, 0, light.Seed));

        WayOut? wayOut = WayFrom(light);
        if (wayOut?.Landing is { } landing) BuildLanding(landing, place.Culture, made);
        return new Holding(place, 40, made.Fields, made.Boundaries, made.Buildings, made.Earthworks, wayOut?.Tracks ?? [], made.Herds);
    }
}
