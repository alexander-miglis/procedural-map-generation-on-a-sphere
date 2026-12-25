using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>What a way is for. Decides its width, and who builds along it.</summary>
internal enum Way { Road, Square, Close, Ring, Bank, Street, Lane, Alley }

/// <summary>A way through the town, or the edge of an open place, that houses can face.</summary>
internal sealed class Street
{
    public required int Id;
    public required Way Way;
    public required List<P2> Line;
    public required double Half;
    /// <summary>The same in straight runs, which is how houses stand.</summary>
    public required List<P2> Runs;
    /// <summary>Whether anybody may build on the left and on the right, going along it.</summary>
    public bool Left = true, Right = true;
    public bool Closed, Outside;
    /// <summary>A road that nobody but this town has drawn.</summary>
    public bool Own;
    /// <summary>An end that joins nothing.</summary>
    public bool LooseStart, LooseEnd;
    /// <summary>The street each end runs into, or -1.</summary>
    public int StartsOn = -1, EndsOn = -1;
    /// <summary>The level it is to have, every few metres along it.</summary>
    public double[]? Levels;
    public double Stride;
    public readonly List<P2> Joints = new();
    /// <summary>For a road: stretches, in metres along it, that lie on a bridge or the way up to one.</summary>
    public readonly List<(double From, double To)> Raised = new();
    /// <summary>For a bank: the level of the water beside it.</summary>
    public double? Water;
}

/// <summary>Something standing on the drawing board, not yet at its level.</summary>
internal sealed class Building
{
    public required Structure What;
    public required Box2 Box;
    public double Length, Level;
    public int Seed;
    /// <summary>The street and the straight run of it this faces, or -1; and on which side.</summary>
    public int Street = -1, Run;
    public bool OnLeft;
    /// <summary>Metres from the axis of the street to its front.</summary>
    public double Setback;
    /// <summary>The level of a flat dug for this one alone, where it is too long for the slope of its street.</summary>
    public double? Flat;
    /// <summary>0 at the square, 1 at the edge of town.</summary>
    public double Out;
    /// <summary>Its level is not the ground's: it stands in water, or on a road.</summary>
    public bool Leveled;
    /// <summary>Stays even where the ground is not quite what one would wish.</summary>
    public bool Keep;
    public bool Gone;
}

/// <summary>A plot taken before any street is drawn.</summary>
internal sealed record Lot(LotKind Kind, Box2 Box, List<P2> Outline);

internal enum LotKind { Square, Green, Church, Cathedral, Castle, Grand, Park, Pond, Yard }

internal enum Climate { Timber, Cold, Hot }

/// <summary>
/// The drawing board for one town. The parts, in the order they are done: how far it reaches
/// (<see cref="Growth"/>), what stands apart (Landmarks), the wall (Walls), the ways through
/// (Streets), the water front (Harbour), the houses (Houses), and what lies outside (Outskirts).
/// </summary>
internal sealed partial class TownDraft
{
    private readonly Place _place;
    private readonly IReadOnlyList<Canal> _canals;
    private readonly Rng _rng;
    private readonly Site _site;
    private readonly Growth _growth;
    private readonly Rim _rim;
    private readonly double _radius;
    private readonly bool _walled;
    private readonly Climate _climate;

    private readonly List<Street> _streets = new();
    /// <summary>All streets, with the street's number as owner.</summary>
    private Lines _ways;
    private readonly List<Lot> _lots = new();
    private readonly List<Building> _buildings = new();
    private readonly Buckets _taken;
    private readonly List<Earthwork> _terraces = new();
    private readonly List<Patch> _patches = new();
    private readonly List<Boundary> _boundaries = new();
    private readonly List<Lane> _lanes = new();
    private readonly List<P2[]> _wards = new();

    public TownDraft(Place place, IReadOnlyList<Carriageway> roads, IReadOnlyList<Channel> rivers,
                     IReadOnlyList<Mere> lakes, IReadOnlyList<Canal> canals, IGround ground)
    {
        _place = place;
        _canals = canals;
        _rng = new Rng(place.Seed);
        _pride = new Rng(place.Seed ^ 0x5A17C3);
        _walled = place.Walled;
        _radius = Math.Max(place.BuiltRadius, 40);
        _climate = place.Temperature < 0.30 ? Climate.Cold
                 : place.Temperature > 0.72 && place.Moisture < 0.35 ? Climate.Hot : Climate.Timber;
        double extent = TownPlanner.RangeOf(place) + 60, area = Math.PI * _radius * _radius;
        int rays = (int)Math.Clamp(2 * Math.PI * _radius / 20, 48, 440);
        double toWater = place.Settlement?.IsPort == true ? 130 : 45, most = 1.7 * _radius + 40;

        var hubs = Hubs(place, roads, rivers, lakes, ground);
        (_site, _growth, _rim, _reach) = Settled(hubs.First());
        // Penned in between a river and a canal there is no room for a city, whatever the map says.
        if (_walled && _rim.Area < 0.6 * area)
            foreach (Vec3 hub in hubs.Skip(1).Take(_radius > 900 ? 2 : 4))
            {
                var other = Settled(hub);
                if (other.Rim.Area > _rim.Area * 1.3) (_site, _growth, _rim, _reach) = other;
                if (_rim.Area > 0.8 * area) break;
            }
        _ways = new Lines(extent);
        _taken = new Buckets(extent, 16);
        _tracks = Stitch(roads);
        if (!_tracks.Any(t => t.FromSquare)) TreadPaths();

        (Site Site, Growth Growth, Rim Rim, double Reach) Settled(Vec3 hub)
        {
            var site = new Site(hub, extent, Math.Clamp(_radius / 13, place.Kind == PlaceKind.Hamlet ? 11 : 9, 26), ground, roads, rivers, lakes, canals);
            // What lies beyond the river may be out of sight of the square, and then more is wanted on this side.
            for (double more = 1; ; more *= 1.9)
            {
                var growth = new Growth(site, area * more, _walled ? 0.75 : place.Population < 400 ? 0.34 : 0.45);
                double reach = growth.Reach;
                Rim rim = growth.Trace(reach, rays, toWater, most);
                for (int i = 0; i < 2; i++)
                {
                    double off = area / Math.Max(rim.Area, 1);
                    if (Math.Abs(off - 1) < 0.04) break;
                    reach = Math.Min(reach * Math.Pow(off, 0.5), growth.Reach * 1.25);
                    rim = growth.Trace(reach, rays, toWater, most);
                }
                if (!_walled || rim.Area > 0.72 * area || more > 1) return (site, growth, rim, reach);
            }
        }
    }

    private readonly double _reach;

    /// <summary>
    /// Where the market could be, which is the middle of the drawing board. That is where the place is
    /// said to be; but a town at a crossing may have been put down in the river, or so near it that no
    /// market fits, and then it is the nearest dry place on a road. Others farther along the roads
    /// follow, in case there turns out to be no room for the town there.
    /// </summary>
    private static List<Vec3> Hubs(Place place, IReadOnlyList<Carriageway> roads, IReadOnlyList<Channel> rivers, IReadOnlyList<Mere> lakes, IGround ground)
    {
        bool Wet(Vec3 p, double margin)
        {
            foreach (Channel c in rivers)
                for (int i = 0; i < c.Points.Length; i++)
                    if (Geo.Meters(c.Points[i], p) < c.HalfWidth[i] + margin) return true;
            foreach (Mere lake in lakes)
                if (lake.Basin.Limits(p, out _, out _, out double edge) && edge < margin) return true;
            return ground.At(p, 20).HeightMeters < 1;
        }
        double margin = place.Walled ? 20 : 12, far = Math.Max(320, 0.6 * place.BuiltRadius);
        var found = new List<Vec3>();
        if (!Wet(place.Position, margin)) found.Add(place.Position);
        double apart = found.Count > 0 ? 0.25 * place.BuiltRadius : 0;
        foreach (var (at, _) in roads.SelectMany(r => r.Points.Zip(r.OffGround)).Where(p => !p.Second && Geo.Meters(p.First, place.Position) < far)
                                     .OrderBy(p => Geo.Meters(p.First, place.Position)))
        {
            if (found.Count > 0 && !place.Walled || found.Count > 4) break;
            if (found.Any(f => Geo.Meters(f, at) < apart) || Wet(at, margin + 12)) continue;
            found.Add(at);
            apart = 0.25 * place.BuiltRadius;
        }
        if (found.Count == 0) found.Add(place.Position);
        return found;
    }

    public TownPlan Finish()
    {
        PlanSquare();
        PlanMarketFront();
        PlanLandmarks();
        PlanGrand();
        PlanWall();
        _site.Settle(_flats);
        LayRoads();
        BuildLocks();
        BuildWall();
        LayRing();
        LayLanes();
        Profile();
        TakeBlocks();
        FillSquare();
        BuildGrand();
        BuildHarbour();
        BuildHouses();
        BuildCrosses();
        BuildOutskirts();
        Terrace();
        Level();
        LayPaving();
        LayApproaches();
        LayYards();
        LayPastures();
        Furnish();
        return Issue();
    }

    // ---- Room to build ----------------------------------------------------------------------------

    private Building Put(Structure what, Box2 box, double length = 0)
    {
        var b = new Building { What = what, Box = box, Length = length, Seed = _rng.NextInt(1 << 30), Out = _rim.Out(box.Middle) };
        // Long thin things would claim a great circle of cells.
        P2 c = box.Middle;
        double x = Math.Abs(box.Side.X) * box.HalfWidth + Math.Abs(box.Front.X) * box.HalfDepth;
        double y = Math.Abs(box.Side.Y) * box.HalfWidth + Math.Abs(box.Front.Y) * box.HalfDepth;
        _taken.Add(_buildings.Count, c.X - x, c.Y - y, c.X + x, c.Y + y);
        _buildings.Add(b);
        return b;
    }

    private static Box2 BoxOf(Structure what, P2 middle, P2 front)
    {
        var (w, d) = Footprint.Of(what);
        return new Box2(middle, front, w, d);
    }

    /// <summary>Whether nothing built so far is in the way.</summary>
    private bool Free(in Box2 box, double slack = 0.02)
    {
        double r = box.Radius;
        P2 m = box.Middle;
        int x1 = _taken.Index(m.X + r), y1 = _taken.Index(m.Y + r);
        for (int y = _taken.Index(m.Y - r); y <= y1; y++)
            for (int x = _taken.Index(m.X - r); x <= x1; x++)
                if (_taken[x, y] is { } list)
                    foreach (int i in list)
                        if (!_buildings[i].Gone && box.Overlaps(_buildings[i].Box, slack)) return false;
        return true;
    }

    /// <summary>Whether a footprint is clear of water by a margin.</summary>
    private bool Dry(in Box2 box, double margin)
    {
        if (!_site.Water.Clear(box, margin)) return false;
        for (int i = 0; i < 4; i++)
        {
            P2 c = box.Corner(i);
            if (_site.Height(c) < 0.9 || _site.LakeGap(c, out _) < margin) return false;
        }
        return true;
    }

    private bool InLot(in Box2 box, double margin = 0)
    {
        foreach (Lot lot in _lots)
        {
            if (!lot.Box.Grown(margin + 4).Overlaps(box)) continue;
            if (lot.Kind is not (LotKind.Square or LotKind.Green)) { if (lot.Box.Grown(margin).Overlaps(box)) return true; continue; }
            // The square is as crooked as it is drawn, and houses stand right up to it.
            double off = Math.Min(margin, 0.2);
            for (int i = 0; i < 4; i++)
                if (Shape.Inside(lot.Outline, box.Corner(i), -off) || Shape.Inside(lot.Outline, (box.Corner(i) + box.Corner(i + 1)) * 0.5, -off)) return true;
            foreach (P2 p in lot.Outline) if (box.Contains(p, off)) return true;
        }
        return false;
    }

    /// <summary>Whether something could stand here that faces no street in particular.</summary>
    private bool Open(in Box2 box, double fromStreets, double fromWater)
        => Free(box) && _site.Roads.Clear(box, Math.Max(fromStreets, 0.5)) && _ways.Clear(box, fromStreets) && Dry(box, fromWater);

    // ---- Handing it over --------------------------------------------------------------------------

    private TownPlan Issue()
    {
        var placed = new List<Placement>(_buildings.Count);
        foreach (Building b in _buildings)
            if (!b.Gone)
                placed.Add(new Placement(b.What, _site.World(b.Box.Middle), _site.Heading(b.Box.Middle, b.Box.Front), b.Level, b.Length, b.Seed, _place.Culture));
        return new TownPlan(_place, placed, _patches, _lanes, _boundaries, _terraces,
                            _wards.Select(World).ToList(), World(_rim.Points())) { Commons = _commons, Pastures = _pastures };
    }

    private Vec3[] World(IReadOnlyList<P2> line)
    {
        var result = new Vec3[line.Count];
        for (int i = 0; i < result.Length; i++) result[i] = _site.World(line[i]);
        return result;
    }

    private void AddPatch(Cover cover, IReadOnlyList<P2> convex, P2 rows)
    {
        // Moving the sides of a crooked block inwards can turn a short one inside out.
        if (convex.Count != 4) convex = Shape.Hull(convex);
        if (convex.Count < 3 || Shape.Area(convex) < 6) return;
        P2 middle = Shape.Middle(convex);
        _patches.Add(new Patch(cover, World(convex), _site.Heading(middle, rows), _rng.NextInt(1 << 30)));
    }

    private void AddBoundary(Structure what, P2 a, P2 b)
        => _boundaries.Add(new Boundary(what, _site.World(a), _site.World(b), _rng.NextInt(1 << 30)));

    /// <summary>A slow wander between -1 and 1 over the board, a bend every so many metres.</summary>
    private double Wander(P2 p, double scale, int which)
    {
        double x = p.X / scale, y = p.Y / scale;
        long i = (long)Math.Floor(x), j = (long)Math.Floor(y);
        double u = x - i, v = y - j;
        u = u * u * (3 - 2 * u);
        v = v * v * (3 - 2 * v);
        long seed = _place.Seed * 31L + which;
        double a = Geo.Hash(i, j, seed), b = Geo.Hash(i + 1, j, seed), c = Geo.Hash(i, j + 1, seed), d = Geo.Hash(i + 1, j + 1, seed);
        return 2 * ((a + (b - a) * u) * (1 - v) + (c + (d - c) * u) * v) - 1;
    }

    private bool Chance(double p) => _rng.NextDouble() < p;
}
