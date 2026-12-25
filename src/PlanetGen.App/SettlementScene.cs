using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.App;

/// <summary>
/// Everything built in the country around, as models standing in place: houses, walls, bridges, locks,
/// and the hedges between the fields. Put together off the frame thread; drawing it is a matter of
/// looking through the few cells that are in view.
/// </summary>
public sealed class SettlementScene
{
    private const double Cell = 220;

    /// <summary>How far these are drawn, metres. Beyond it they are thinner than a pixel.</summary>
    private const double HedgeRange = 1500, StoneRange = 700, FenceRange = 320;

    // These are rows in a few arrays and not objects of their own. A city has a hundred thousand of them, and every
    // object that is still in use has to be moved, with everything halted, when memory is cleared.
    private struct Item
    {
        public KitModel Model;
        public KitPlace Place;
        public double Range;
        public double Spin;          // turns about its own front, radians a second
    }

    /// <summary>What may have a fire in it.</summary>
    private struct House
    {
        public KitModel Model;
        public KitPlace Place;
        public Core.Society.TownLife? Home;     // whose it is, and which of theirs
        public int Building;
        public float[]? Fires;       // under each of its chimneys
        public double Lit;
    }

    private sealed class Patch
    {
        public Vec3 Middle;
        public double Level, Radius, Range;
        /// <summary>What was put there, until it is packed.</summary>
        public List<Item> Items = new();

        /// <summary>The same, those that are drawn farthest first: a fence is soon too small to see.</summary>
        public Standing[] Standing = [];
        public float[] Described = [];
        /// <summary>The first of them again, without the fences.</summary>
        public House[] Houses = [];
        public Item[] Turning = [];

        public void Pack()
        {
            Item[] still = Items.Where(i => i.Spin == 0).OrderByDescending(i => i.Range).ToArray();
            Turning = Items.Where(i => i.Spin != 0).ToArray();
            Described = GC.AllocateUninitializedArray<float>(still.Length * KitRenderer.InstanceFloats, pinned: true);
            Standing = new Standing[still.Length];
            Houses = new House[still.Count(i => i.Range > HedgeRange)];
            for (int i = 0; i < still.Length; i++)
            {
                KitRenderer.Describe(still[i].Place, Described.AsSpan(i * KitRenderer.InstanceFloats, KitRenderer.InstanceFloats));
                Standing[i] = PlanetGen.App.Standing.Of(still[i].Model, still[i].Place, still[i].Range);
                if (i < Houses.Length) Houses[i] = new House { Model = still[i].Model, Place = still[i].Place, Lit = double.NaN };
            }
            Items = [];
        }
    }

    private readonly List<Patch> _patches = new();

    public int Count => _patches.Sum(p => p.Items.Count + p.Standing.Length + p.Turning.Length);

    /// <summary>Tells the houses who lives in them, so that there is smoke when somebody feeds a fire.</summary>
    public void Kindle(IReadOnlyList<Core.Society.Inhabited> places)
    {
        var homes = new Dictionary<Vec3, (Core.Society.TownLife, int)>();
        foreach (var place in places)
            for (int i = 0; i < place.Buildings.Count; i++) homes.TryAdd(place.Buildings[i].At, (place.Life, i));
        foreach (Patch patch in _patches)
            foreach (ref House house in patch.Houses.AsSpan())
                if (homes.TryGetValue(house.Place.At, out var home)) (house.Home, house.Building) = home;
    }

    /// <summary>How many houses may look after their fires in one picture. All of a city at once can be felt.</summary>
    private const int Stoking = 250;

    /// <param name="chill">0 on a mild day .. 1 in hard frost.</param>
    /// <param name="all">Whether every fire has to be right in this very picture.</param>
    public void Queue(KitRenderer kit, double seconds, Core.Society.WorldTime now, double chill, bool all)
    {
        int stoking = all ? int.MaxValue : Stoking;
        foreach (Patch patch in _patches)
        {
            double distance = kit.Sees(patch.Middle, patch.Level, patch.Radius, 40);
            if (distance < 0 || distance - patch.Radius > patch.Range) continue;
            bool near = distance < 1400 + patch.Radius, inside = kit.SeesAllOf(patch.Middle, patch.Level, patch.Radius);
            Standing[] standing = patch.Standing;
            for (int k = 0; k < standing.Length; k++)
            {
                ref readonly Standing it = ref standing[k];
                if (distance - patch.Radius > it.Range) break;
                if (k < patch.Houses.Length && (it.Model.Shines || near && it.Model.Chimneys.Length > 0))
                {
                    ref House house = ref patch.Houses[k];
                    float[] fires = house.Fires ?? [];
                    if (near && house.Home != null && stoking > 0
                        && (fires.Length != house.Model.Chimneys.Length || !(Math.Abs(now.Hours - house.Lit) < 0.02)))
                    {
                        stoking--;
                        if (fires.Length != house.Model.Chimneys.Length) house.Fires = fires = new float[house.Model.Chimneys.Length];
                        for (int i = 0; i < fires.Length; i++) fires[i] = (float)house.Home.Smoke(house.Building, i, now, chill);
                        house.Lit = now.Hours;
                    }
                    kit.Burn(house.Model, house.Place, fires);
                }
                kit.Add(it, patch.Described.AsSpan(k * KitRenderer.InstanceFloats, KitRenderer.InstanceFloats), inside);
            }
            foreach (Item item in patch.Turning)
            {
                KitPlace turned = item.Place;
                turned.Up = item.Place.Up.RotatedAround(item.Place.Forward, item.Spin * seconds + item.Place.Seed);
                kit.Add(item.Model, turned, item.Range);
            }
        }
    }

    public static SettlementScene Compose(KitRenderer kit, Vec3 center, IReadOnlyList<Holding> holdings, IReadOnlyList<TownPlan> plans,
                                          IReadOnlyList<Carriageway> roads)
    {
        var scene = new SettlementScene();
        var frame = new LocalFrame(center);
        var cells = new Dictionary<(int, int), Patch>();
        void Add(KitModel model, in KitPlace place, double range = 30_000, double spin = 0)
        {
            var (x, y) = frame.ToLocal(place.At);
            var key = ((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));
            if (!cells.TryGetValue(key, out Patch? patch))
            {
                cells[key] = patch = new Patch { Middle = place.At, Level = place.Level };
                scene._patches.Add(patch);
            }
            patch.Items.Add(new Item { Model = model, Place = place, Range = range, Spin = spin });
            patch.Range = Math.Max(patch.Range, range);
            patch.Radius = Math.Max(patch.Radius, Geo.Meters(patch.Middle, place.At) + Math.Abs(patch.Level - place.Level) + model.Radius);
        }

        foreach (Placement p in holdings.SelectMany(h => h.Buildings).Concat(plans.SelectMany(Mixed)))
            Build(kit, p, Add);

        foreach (var (holding, hedges) in holdings.Select(h => (h, h.Boundaries)))
            foreach (Boundary b in hedges)
                Enclose(kit, b, holding.Place.Position, Add);
        foreach (TownPlan plan in plans)
            foreach (Boundary b in plan.Boundaries)
                Enclose(kit, b, plan.Place.Position, Add);

        var crossed = new HashSet<(long, long)>();
        foreach (Bridge b in roads.Concat(holdings.SelectMany(h => h.Byways)).SelectMany(r => r.Bridges).OrderByDescending(b => b.HalfWidth))
        {
            // Two roads that share their way share the bridge as well.
            Vec3 middle = Vec3.Lerp(b.A, b.B, 0.5).Normalized();
            var (x, y) = frame.ToLocal(middle);
            if (!crossed.Add(((long)Math.Round(x / 12), (long)Math.Round(y / 12)))) continue;
            Span(kit, b, middle, Add);
        }

        return scene;
    }

    private delegate void Placer(KitModel model, in KitPlace place, double range = 30_000, double spin = 0);

    private static int SeedAt(Vec3 p) => (int)((uint)(p.X * 8e6).GetHashCode() * 31u + (uint)(p.Y * 8e6).GetHashCode()) & 0xFFFFFF;

    private static double Bearing(Vec3 from, Vec3 to)
    {
        var (x, y) = new LocalFrame(from).ToLocal(to);
        return Math.Atan2(x, y);
    }

    // ---------------------------------------------------------------- one building

    /// <summary>What to draw for something that stands somewhere, and how it stands there.</summary>
    internal static (KitModel Model, KitPlace Place) ModelOf(KitRenderer kit, in Placement p)
    {
        int variant = VariantOf(p);
        int length = Math.Max(1, (int)Math.Round(p.Length));
        double seed = (p.Seed & 1023) / 1024.0;
        KitPlace at = KitPlace.On(p.At, p.Heading, p.Level, (float)seed);
        Structure what = p.What;

        bool measured = what is Structure.CurtainWall or Structure.Palisade or Structure.Quay or Structure.Jetty;
        if (measured) variant %= 3;
        if (what is Structure.Quay or Structure.Jetty or Structure.CanalLock) at.Ground = -1;
        // A piece a few centimetres too short would leave a gap in the wall.
        if (measured && what != Structure.Jetty && p.Length > 0) at.StretchX = (float)(p.Length / length);
        if (what.IsHouse() || what.Serves() || what is Structure.Inn or Structure.Smithy or Structure.Warehouse or Structure.Barn) at.Tint = Wash(p.Seed);

        Culture culture = p.Culture;
        KitModel model = kit.Model((what, culture, variant, measured ? length : 0), lod => Make(what, culture, variant, length, lod), RadiusOf(what, length));
        return (model, at);
    }

    /// <summary>
    /// The shade of one house, 0xBBGGRR: ochre or rose in the limewash, soot, or a few winters more than next door. So
    /// two of the same model in a street are not taken for the same house.
    /// </summary>
    private static uint Wash(int seed)
    {
        ReadOnlySpan<(int R, int G, int B)> washes = [(255, 255, 255), (255, 240, 205), (255, 228, 214), (228, 238, 255), (238, 250, 222), (224, 219, 209), (255, 248, 232), (216, 209, 200)];
        var (r, g, b) = washes[(int)(Geo.Hash(seed, 41) * washes.Length)];
        double much = 0.45 + 0.55 * Geo.Hash(seed, 42), light = 0.94 + 0.06 * Geo.Hash(seed, 43);
        uint Part(int of) => (uint)Math.Round((255 + (of - 255) * much) * light);
        return Part(b) << 16 | Part(g) << 8 | Part(r);
    }

    private static void Build(KitRenderer kit, in Placement p, Placer add)
    {
        var (model, at) = ModelOf(kit, p);
        int variant = VariantOf(p);
        Structure what = p.What;
        // Stones that lie in the grass are soon too small to see.
        add(model, at, what is Structure.Rubble or Structure.FallenColumn or Structure.Stela or Structure.RuneStone ? 6000 : 30_000);

        if (what == Structure.Windmill) Hang(kit, at, variant, "sail", lod => Architecture.WindmillSails(variant, lod), 0.9, Architecture.Windmill(variant, 2), add);
        else if (what == Structure.Watermill) Hang(kit, at, variant, "wheel", lod => Architecture.WatermillWheel(variant, lod), 0.7, Architecture.Watermill(variant, 2), add);
    }

    /// <summary>
    /// The buildings of a town, so that no house has the same model as another of its kind close by, as long as there
    /// are enough of them. Goes by nothing but the plan: the houses must not change when the camera has come nearer.
    /// </summary>
    private static IEnumerable<Placement> Mixed(TownPlan plan)
    {
        const double Near = 75;
        var frame = new LocalFrame(plan.Place.Position);
        var stand = new Dictionary<(Structure, int, int), List<(double X, double Y, int Variant)>>();
        foreach (Placement p in plan.Buildings)
        {
            if (!p.What.IsHouse()) { yield return p; continue; }
            var (x, y) = frame.ToLocal(p.At);
            int cx = (int)Math.Floor(x / Near), cy = (int)Math.Floor(y / Near), n = p.What.Variants(), low = p.Seed & 0xFFFF, variant = low % n, taken = 0;
            for (int i = 0; i < 9; i++)
                if (stand.TryGetValue((p.What, cx + i % 3 - 1, cy + i / 3 - 1), out var others))
                    foreach (var o in others)
                        if ((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) < Near * Near) taken |= 1 << o.Variant;
            int free = variant;
            for (int i = 0; i < n && (taken >> free & 1) != 0; i++) free = (free + 5) % n;
            if ((taken >> free & 1) != 0) free = variant;
            if (!stand.TryGetValue((p.What, cx, cy), out var here)) stand[(p.What, cx, cy)] = here = new();
            here.Add((x, y, free));
            low += free - variant;
            yield return free == variant ? p : p with { Seed = p.Seed & ~0xFFFF | (low > 0xFFFF ? low - n : low < 0 ? low + n : low) };
        }
    }

    private static int VariantOf(in Placement p) => (p.Seed & 0xFFFF) % p.What.Variants();

    /// <summary>Sails and water wheels: a turning part, hung where the building says.</summary>
    private static void Hang(KitRenderer kit, KitPlace at, int variant, string kind, Func<int, KitMesh> make, double spin, KitMesh body, Placer add)
    {
        foreach (KitAnchor anchor in body.Anchors.Where(a => a.Kind == kind))
        {
            Vec3 side = at.Up.Cross(at.Forward);
            Vec3 World(System.Numerics.Vector3 v) => side * v.X + at.Up * v.Y + at.Forward * v.Z;
            KitPlace part = at;
            part.At = (at.At + World(anchor.Position with { Y = 0 }) / Geo.Radius).Normalized();
            part.Level = at.Level + anchor.Position.Y;
            part.Forward = World(anchor.Direction).Normalized();
            part.Up = Math.Abs(part.Forward.Dot(at.Up)) < 0.9 ? at.Up : side;
            add(kit.Model((kind, variant), make, 9), part, spin: spin);
        }
    }

    private static float RadiusOf(Structure what, int length)
    {
        var (w, d) = Footprint.Of(what, length);
        // A colossus or a broken tower is taller than it is wide.
        return (float)Math.Max(6, Math.Sqrt(w * w + d * d) * 0.6 + (what.IsRuin() ? 14 : what is Structure.NarrowHouse or Structure.TowerHouse or Structure.Tenement ? 8 : 4));
    }

    private static KitMesh Make(Structure what, Culture culture, int variant, int length, int lod)
    {
        KitMesh mesh = Architecture.Build(what, culture, variant, length, lod);
        // Ground is never as level as a drawing.
        return what is Structure.Quay or Structure.Jetty or Structure.CanalLock or Structure.Fence or Structure.Hedge
            ? mesh : Architecture.WithFooting(mesh, what is Structure.CurtainWall or Structure.Keep or Structure.Cathedral or Structure.Palace or Structure.Abbey or Structure.College ? 4f : 2.2f);
    }

    // ---------------------------------------------------------------- lines and spans

    private static void Enclose(KitRenderer kit, in Boundary b, Vec3 home, Placer add)
    {
        double length = Geo.Meters(b.A, b.B);
        if (length < 0.6) return;
        int piece = b.What == Structure.Hedge ? 6 : 5, n = Math.Max(1, (int)Math.Round(length / piece));
        double heading = Bearing(b.A, b.B) + Math.PI / 2;       // they run along x, facing across
        Structure what = b.What;
        for (int i = 0; i < n; i++)
        {
            int variant = (int)(Geo.Hash(b.Seed, i, 5) * 4);
            KitPlace at = KitPlace.On(Vec3.Lerp(b.A, b.B, (i + 0.5) / n).Normalized(), heading, 0);
            at.Ground = 1;
            // Good enough to tell whether it can be seen; the ground it lies on is found when it is drawn.
            at.Level = double.NaN;
            at.StretchX = (float)(length / n / piece);
            add(kit.Model((what, variant, piece), lod => Make(what, Culture.English, variant, piece, lod), 4), at,
                what == Structure.Hedge ? HedgeRange : what == Structure.StoneWall ? StoneRange : FenceRange);
        }
    }

    /// <summary>The bridge as it is built, in whole decimetres so that one met again is the same one.</summary>
    internal static BridgeSpec SpecOf(Bridge b)
    {
        static float Tenths(double m) => (float)(Math.Round(m * 10) / 10);
        double span = b.Span;
        var style = b.Grade == RoadGrade.Track && span < 45 ? BridgeStyle.Timber : BridgeStyle.Stone;
        double arch = Math.Max(Math.Max(b.DeckA, b.DeckB) - b.Water, style == BridgeStyle.Timber ? 2.2 : 2.6 + Math.Min(span, 90) * 0.02);
        return new BridgeSpec(Tenths(span + 0.6), Math.Max(b.Grade == RoadGrade.Highway ? 4.2f : 2.6f, Tenths(b.HalfWidth * 2)),
                              Tenths(arch), Tenths(b.DeckA - b.Water), Tenths(b.DeckB - b.Water), style);
    }

    private static void Span(KitRenderer kit, Bridge b, Vec3 middle, Placer add)
    {
        if (b.Span < 3) return;
        int seed = SeedAt(middle);
        BridgeSpec spec = SpecOf(b);
        add(kit.Model(("bridge", seed, spec), lod => Architecture.Bridge(seed, spec, lod), (float)b.Span / 2 + 6),
            KitPlace.On(middle, Bearing(b.A, b.B), b.Water) with { Ground = -1 });
    }

    /// <summary>Gives hedges a height to be found at: that of the nearest building or holding. Nothing is drawn before this.</summary>
    public void Settle(IGround ground)
    {
        Parallel.ForEach(_patches, patch =>
        {
            double level = double.NaN;
            foreach (ref Item item in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(patch.Items))
            {
                if (!double.IsNaN(item.Place.Level)) continue;
                if (double.IsNaN(level)) level = ground.At(patch.Middle, 30).HeightMeters;
                item.Place.Level = level;
            }
            if (double.IsNaN(patch.Level)) patch.Level = double.IsNaN(level) ? 0 : level;
            patch.Radius = patch.Items.Max(i => Geo.Meters(patch.Middle, i.Place.At) + Math.Abs(patch.Level - i.Place.Level) + i.Model.Radius) + 15;
            patch.Pack();
        });
    }
}
