using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.App;

/// <summary>
/// Everyone and everything that moves: carts, riders and walkers on the roads, townspeople in the
/// streets, cattle in the pastures, ships at sea and boats on the rivers and at the quays.
///
/// Where each one is follows from the time alone. Nothing is stepped from frame to frame, so there is
/// no state to lose when the camera flies off and comes back, and a still picture of any moment can be
/// taken without playing up to it.
/// </summary>
public sealed class TrafficScene
{
    private const double RoadStage = 2000;

    /// <summary>How far off a cart and somebody on foot are still more than a speck, metres.</summary>
    private const double FarthestCart = 2600, FarthestWalker = 750;

    /// <summary>One figure or cart of a party, ready to draw.</summary>
    private sealed record Figure(KitModel Moving, KitModel Still, double Stride, double Ahead, double Left, double Turn, double Phase,
                                 bool Pitches, (KitModel Model, WheelSpec Spec)[] Wheels);

    private sealed record Company(Figure[] Figures, double Radius, double Speed, double HalfWidth, double Range);

    private readonly record struct Traveller(Company Who, Trail.Journey Journey, float Hours, int Road = -1, int Number = 0);

    /// <summary>Everyone on one way. Most ways are out of sight, and are passed over in one step.</summary>
    private sealed record Crowd(Trail Trail, Vec3 Middle, double Radius, double Footing, List<Traveller> Travellers);

    /// <summary>A vessel under way on a trail.</summary>
    private readonly record struct Sailer(Trail Trail, KitModel UnderWay, KitModel AtRest, double Stride, Trail.Journey Journey, bool AtSea, float Seed, float Length, float Beam, int Lane = -1, int Number = 0);

    /// <summary>A boat going round and round over a fishing ground.</summary>
    private readonly record struct Fisher(KitModel Model, Vec3 Center, double Level, double Radius, double Squash, double Speed, double Start, double Stride, bool AtSea, float Length, float Beam);

    private readonly record struct Shuttle(KitModel Model, Vec3 A, Vec3 B, double Level, double Speed, double Wait, double Start);

    private readonly record struct Beast(KitModel Walking, KitModel Standing, Vec3 Home, double Level, double Roam, double Speed, double Stride, int Seed);

    /// <summary>A lock, and which of the sailers use the canal it is in.</summary>
    private readonly record struct Gates(KitModel Model, KitPlace Place, int First, int Count);

    private readonly record struct Fixture(KitModel Model, KitPlace Place, float Hours);

    private readonly List<Crowd> _crowds = new();
    private readonly List<Sailer> _sailers = new();
    private readonly List<Fisher> _fishers = new();
    private readonly List<Shuttle> _shuttles = new();
    private readonly List<(Vec3 Middle, double Level, double Radius, List<Beast> Beasts)> _herds = new();
    private readonly List<Fixture> _fixtures = new();
    private readonly List<Gates> _gates = new();
    private readonly List<Hauler> _met = new();
    /// <summary>Carts and ships near enough to be pointed at in the last frame.</summary>
    public IReadOnlyList<Hauler> Met => _met;
    private Vec3[] _sailing = [];           // where each sailer is in this frame

    public string Census => $"{_crowds.Sum(c => c.Travellers.Count)} parties, {_sailers.Count} vessels under way, {_fishers.Count} fishing, "
                          + $"{_shuttles.Count} ferries, {_herds.Sum(h => h.Beasts.Count)} cattle and sheep, {_fixtures.Count} standing or moored";

    // ---------------------------------------------------------------- one frame

    /// <param name="kit">Between Begin and End.</param>
    /// <param name="seconds">Time.</param>
    /// <param name="sun">Toward the sun: most people are indoors after dark.</param>
    /// <param name="anyone">False for the locks alone, all of them shut.</param>
    public void Queue(KitRenderer kit, double seconds, Vec3 sun, bool anyone = true)
    {
        _met.Clear();
        if (!anyone)
        {
            foreach (Gates g in _gates) kit.Add(g.Model, g.Place);
            return;
        }

        foreach (Crowd crowd in _crowds)
        {
            Trail trail = crowd.Trail;
            if (kit.Sees(crowd.Middle, crowd.Footing, crowd.Radius, 40) is var away && (away < 0 || away - crowd.Radius > FarthestCart)) continue;
            foreach (Traveller t in crowd.Travellers)
            {
                if (!Awake(crowd.Middle, sun, t.Hours) || !trail.Find(t.Journey, seconds, out Trail.Head head)) continue;
                Trail.Spot front = trail.Look(head.Way * Math.Min(head.Along, head.End));
                if (kit.Sees(front.At, front.Level + crowd.Footing, t.Who.Radius, 40) is var far && (far < 0 || far > t.Who.Range)) continue;
                if (t.Road >= 0 && far < 700)
                    _met.Add(new Hauler(front.At, front.Level + crowd.Footing, Math.Min(t.Who.Radius * 2, 7), 2.4, false, t.Road, t.Number, head.Way > 0));
                foreach (Figure f in t.Who.Figures) Draw(kit, crowd, t, head, f);
            }
        }

        if (_sailing.Length != _sailers.Count) _sailing = new Vec3[_sailers.Count];
        for (int i = 0; i < _sailers.Count; i++)
        {
            Sailer v = _sailers[i];
            _sailing[i] = Vec3.Zero;
            if (!v.Trail.Find(v.Journey, seconds, out Trail.Head head)) continue;
            Trail.Spot spot = v.Trail.Follow(v.Journey, head, 0, 0);
            _sailing[i] = spot.At;
            if (v.Lane >= 0 && kit.Sees(spot.At, spot.Level, v.Length) is >= 0 and < 6000)
                _met.Add(new Hauler(spot.At, spot.Level, v.Length * 0.8, v.Length * 0.9, true, v.Lane, v.Number, head.Way > 0));
            kit.Add(head.Moving ? v.UnderWay : v.AtRest, new KitPlace
            {
                At = spot.At, Level = spot.Level, Forward = spot.Forward, Up = spot.At, Scale = 1, StretchX = 1, Tint = 0xFFFFFF,
                Ground = v.AtSea ? KitPlace.Afloat : -1, Seed = v.Seed, Pose = v.Stride > 0 ? Pose(head.Along / v.Stride) : 0
            });
            if (head.Moving) Wake(kit, spot.At, spot.Forward, spot.Level, v.Length, v.Beam, v.Journey.Speed, v.AtSea, v.Seed);
        }

        foreach (Gates g in _gates)
        {
            // The keeper has them open by the time a boat is there, and shuts them behind her.
            double open = 0;
            for (int i = g.First; i < g.First + g.Count; i++)
                open = Math.Max(open, 1 - Geo.Smooth(24, 38, Geo.Meters(_sailing[i], g.Place.At)));
            kit.Add(g.Model, g.Place with { Pose = (float)(open * 7) });
        }

        foreach (var b in _fishers)
        {
            double turn = b.Speed / b.Radius, a = seconds * turn + b.Start;
            Vec3.TangentFrame(b.Center, out Vec3 east, out Vec3 north);
            Vec3 at = b.Center + (east * Math.Cos(a) + north * (Math.Sin(a) * b.Squash)) * (b.Radius / Geo.Radius);
            // Round one way or the other, bows first.
            Vec3 ahead = (north * (Math.Cos(a) * b.Squash) - east * Math.Sin(a)).Normalized() * Math.Sign(b.Speed);
            Wake(kit, at.Normalized(), ahead, b.Level, b.Length, b.Beam, Math.Abs(b.Speed), b.AtSea, (float)b.Start);
            kit.Add(b.Model, new KitPlace
            {
                At = at.Normalized(), Level = b.Level, Forward = ahead, Up = b.Center,
                Scale = 1, StretchX = 1, Tint = 0xFFFFFF, Ground = b.AtSea ? KitPlace.Afloat : -1, Pose = b.Stride > 0 ? Pose(a * b.Radius / b.Stride) : 0
            });
        }

        foreach (var f in _shuttles)
        {
            double across = Geo.Meters(f.A, f.B) / f.Speed, t = (seconds + f.Start) % (2 * (across + f.Wait));
            double u = t < across ? t / across : t < across + f.Wait ? 1 : t < 2 * across + f.Wait ? 1 - (t - across - f.Wait) / across : 0;
            Vec3 at = Vec3.Lerp(f.A, f.B, Geo.Smooth(0, 1, u) * 0.25 + u * 0.75).Normalized();
            kit.Add(f.Model, new KitPlace { At = at, Level = f.Level, Forward = (f.B - f.A).Normalized(), Up = at, Scale = 1, StretchX = 1, Tint = 0xFFFFFF, Ground = -1 });
        }

        foreach (var herd in _herds)
            if (kit.Sees(herd.Middle, herd.Level, herd.Radius + 20, 20) is >= 0 and < 1800)
                foreach (Beast b in herd.Beasts) Graze(kit, b, seconds);

        foreach (var f in _fixtures)
            if (Awake(f.Place.At, sun, f.Hours)) kit.Add(f.Model, f.Place);
    }

    private static void Wake(KitRenderer kit, Vec3 at, Vec3 forward, double level, double length, double beam, double speed, bool atSea, float seed)
        => kit.Vapour?.Wake((at + forward * (length * 0.47 / Geo.Radius)).Normalized(), level, forward, length * 0.92, beam, speed, atSea, seed);

    private static float Pose(double cycles) => (float)((cycles - Math.Floor(cycles)) * 8);

    /// <summary>Whether somebody is about. Each keeps hours of their own around dusk and dawn.</summary>
    private static bool Awake(Vec3 at, Vec3 sun, float hours) => hours < 0.1 + 0.9 * Geo.Smooth(-0.16, 0.10, sun.Dot(at));

    private static void Draw(KitRenderer kit, Crowd crowd, in Traveller t, in Trail.Head head, Figure f)
    {
        Trail.Spot spot = crowd.Trail.Follow(t.Journey, head, f.Ahead, f.Left);
        if (spot.InGap) return;
        double walked = crowd.Trail.SinceJoint(Math.Clamp(head.Way * head.Along, 0, crowd.Trail.Length)) * head.Way + (head.Along > head.End ? head.Along - head.End : 0) + f.Ahead;
        Vec3 forward = spot.Forward, up = spot.At;
        if (f.Pitches) (forward, up) = ((forward + up * spot.Slope).Normalized(), (up - forward * spot.Slope).Normalized());
        if (f.Turn != 0) forward = forward.RotatedAround(up, f.Turn);
        var place = new KitPlace
        {
            At = spot.At, Level = spot.Level + crowd.Footing, Forward = forward, Up = up, Scale = 1, StretchX = 1, Tint = 0xFFFFFF,
            Ground = spot.OnBridge ? -1 : KitPlace.Afoot, Pose = f.Stride > 0 && head.Moving ? Pose(walked / f.Stride + f.Phase) : 0
        };
        kit.Add(head.Moving ? f.Moving : f.Still, place);

        if (f.Wheels.Length == 0) return;
        Vec3 side = up.Cross(forward);
        foreach (var (model, spec) in f.Wheels)
        {
            KitPlace wheel = place;
            wheel.At = (place.At + (side * spec.Hub.X + forward * spec.Hub.Z) / Geo.Radius).Normalized();
            double roll = walked / spec.Radius, c = Math.Cos(roll), s = Math.Sin(roll);
            double ahead = spec.Turn == 0 ? 1 : -1;
            wheel.Up = up * c + forward * s;
            wheel.Forward = (forward * c - up * s) * ahead;
            wheel.Lift = spec.Hub.Y;
            wheel.Level = place.Level + spec.Hub.Y + (spot.OnBridge ? spot.Slope * spec.Hub.Z : 0);
            kit.Add(model, wheel);
        }
    }

    /// <summary>An animal at pasture: some steps, a long while with its head down, some steps again.</summary>
    private static void Graze(KitRenderer kit, in Beast b, double seconds)
    {
        double period = 26 + 40 * Geo.Hash(b.Seed, 1), t = seconds / period + Geo.Hash(b.Seed, 2) * 97;
        long k = (long)Math.Floor(t);
        double since = (t - k) * period;
        (double X, double Y) Rest(long n, int seed, double roam)
        {
            double a = Geo.Hash(seed, n, 3) * 2 * Math.PI, r = roam * Math.Sqrt(Geo.Hash(seed, n, 4));
            return (Math.Cos(a) * r, Math.Sin(a) * r);
        }
        var before = Rest(k - 2, b.Seed, b.Roam);
        var from = Rest(k - 1, b.Seed, b.Roam);
        var to = Rest(k, b.Seed, b.Roam);
        double dx = to.X - from.X, dy = to.Y - from.Y, d = Math.Sqrt(dx * dx + dy * dy), walk = d / b.Speed, u = Math.Min(since / Math.Max(walk, 1e-3), 1);
        double heading = Math.Atan2(dx, dy), was = Math.Atan2(from.X - before.X, from.Y - before.Y);
        heading = was + Math.IEEERemainder(heading - was, 2 * Math.PI) * Geo.Smooth(0, 1.6, since);
        Vec3 at = new LocalFrame(b.Home).ToWorld(from.X + dx * u, from.Y + dy * u);
        kit.Add(u < 1 ? b.Walking : b.Standing,
                KitPlace.On(at, heading, b.Level) with { Ground = KitPlace.Afoot, Pose = u < 1 ? Pose(d * u / b.Stride + Geo.Hash(b.Seed, 5)) : 0 });
    }

    // ---------------------------------------------------------------- putting it together

    public static TrafficScene Compose(KitRenderer kit, SettledLand land, Vec3 center, IReadOnlyList<Holding> holdings, IReadOnlyList<TownPlan> plans,
                                       IReadOnlyList<Carriageway> roads, IReadOnlyList<Canal> canals, IReadOnlyList<Channel> channels, IReadOnlyList<Mere> lakes)
    {
        var scene = new TrafficScene();
        var casting = new Casting(kit);
        scene.OnTheRoads(casting, land, roads);
        scene.InTheStreets(casting, land, plans, roads);
        scene.AtPasture(casting, land, holdings);
        scene.OnInlandWater(casting, land, [.. roads, .. holdings.SelectMany(h => h.Byways)], canals, channels, lakes);
        scene.AtSea(casting, land, center, plans);
        return scene;
    }

    /// <summary>A realm's own colours, as its people and ships wear them.</summary>
    internal static RealmColours ColoursOf(SettledLand land, int realm)
    {
        if (realm < 0 || realm >= land.People.Realms.Count) return RealmColours.FromSeed(realm);
        Realm r = land.People.Realms[realm];
        static uint Flip(uint rgb) => 0xFF000000 | (rgb & 0xFF) << 16 | (rgb & 0xFF00) | (rgb >> 16 & 0xFF);
        return new RealmColours(Flip(r.Primary), Flip(r.Secondary), (SailPattern)(1 + r.Id % 8));
    }

    /// <summary>Hands out the figures. Equal ones are the same models.</summary>
    private sealed class Casting
    {
        private readonly Dictionary<(PartyType, int, RealmColours), Company> _companies = new();
        public KitRenderer Kit { get; }
        public Casting(KitRenderer kit) => Kit = kit;

        public Company Party(PartyType type, int seed, RealmColours colours)
        {
            seed = (int)((uint)seed % 20);
            if (_companies.TryGetValue((type, seed, colours), out Company? known)) return known;
            Party party = Convoys.Create(type, seed);
            var figures = new List<Figure>();
            for (int i = 0; i < party.Members.Count; i++)
            {
                PartyMember m = party.Members[i];
                if (m.RigidTo >= 0) continue;
                if (m.Model.Kind == MoverKind.Vehicle)
                {
                    PartyMember[] aboard = party.Members.Where(o => o.RigidTo == i).ToArray();
                    KitModel cart = Kit.Model(("cart", m.Model, colours, string.Join('|', aboard.Select(o => o.ToString()))), lod =>
                    {
                        KitMesh body = Convoys.Build(m.Model, colours, lod)[0];
                        foreach (PartyMember o in aboard) body.Append(Convoys.Build(o.Model, colours, lod)[0], o.Offset, o.Turn);
                        return body;
                    }, 5);
                    var wheels = Vehicles.Wheels(m.Model.Vehicle).Select(w =>
                        (Kit.Model(("wheel", m.Model.Vehicle, w.Model), lod => lod < 2 ? Vehicles.Wheel(m.Model.Vehicle, w.Model, lod) : new KitMesh(), w.Radius), w)).ToArray();
                    figures.Add(new Figure(cart, cart, 0, m.Offset.Z, m.Offset.X, m.Turn, 0, true, wheels));
                }
                else
                {
                    var (moving, still, stride) = Mover(m.Model, colours, party.Gait);
                    figures.Add(new Figure(moving, still, stride, m.Offset.Z, m.Offset.X, m.Turn, m.Phase, false, Array.Empty<(KitModel, WheelSpec)>()));
                }
            }
            return _companies[(type, seed, colours)] = new Company(figures.ToArray(), Math.Max(party.Ahead, party.Behind) + 3, party.Speed, party.HalfWidth,
                                                                  party.Members.Any(m => m.Model.Kind is MoverKind.Vehicle or MoverKind.Mounted) ? FarthestCart : FarthestWalker);
        }

        public (KitModel Moving, KitModel Still, double Stride) Mover(MoverModel model, RealmColours colours, Gait gait)
        {
            // Beasts wear nobody's colours.
            RealmColours worn = model.Kind == MoverKind.Animal ? default : colours;
            KitModel moving = Kit.Cycle(("moving", model, worn, gait), lod => Convoys.Build(model, worn, lod, gait));
            KitModel still = Kit.Model(("still", model, worn), lod => model.Kind switch
            {
                MoverKind.Animal => Creatures.Animal(model.Animal, model.Variant, lod),
                MoverKind.Mounted => Creatures.Mounted(model.Person, model.Animal, model.Variant, worn, lod),
                _ => Creatures.Person(model.Person, model.Variant, worn, lod)
            }, 2);
            return (moving, still, Convoys.MetresPerCycle(model, gait));
        }

        public KitModel Standing(PersonType who, int seed, RealmColours colours)
            => Mover(new MoverModel(MoverKind.Person, (int)((uint)seed % Convoys.Variants)) { Person = who, Posture = Posture.Walk }, colours, Gait.Walk).Still;

        public KitModel Vessel(VesselType type, int seed, VesselStyle style)
        {
            seed = (int)((uint)seed % 4);
            VesselInfo info = Vessels.Info(type);
            return Kit.Model(("vessel", type, seed, style), lod => Vessels.Build(type, seed, style, lod), MathF.Sqrt(info.Length * info.Length / 4 + info.Height * info.Height));
        }

        public KitModel Rowed(VesselType type, int seed, VesselStyle style)
        {
            seed = (int)((uint)seed % 2);
            VesselInfo info = Vessels.Info(type);
            return Kit.Cycle(("rowed", type, seed, style), lod => Vessels.RowingCycle(type, seed, style, lod), MathF.Sqrt(info.Length * info.Length / 4 + info.Height * info.Height));
        }
    }

    private static PartyType Pick(double roll, ReadOnlySpan<(PartyType Type, double Share)> from)
    {
        double sum = 0;
        foreach (var (_, share) in from) sum += share;
        roll *= sum;
        foreach (var (type, share) in from)
            if ((roll -= share) < 0) return type;
        return from[^1].Type;
    }

    private static readonly (PartyType, double)[] OnHighways =
    {
        (PartyType.Travellers, 20), (PartyType.LoneRider, 14), (PartyType.FarmWagon, 12), (PartyType.MerchantWagon, 13), (PartyType.MerchantCaravan, 5),
        (PartyType.OxCart, 10), (PartyType.Coach, 4), (PartyType.Pilgrims, 5), (PartyType.PackTrain, 6), (PartyType.Pedlar, 5), (PartyType.Patrol, 4), (PartyType.Shepherd, 3), (PartyType.Drovers, 3)
    };

    private static readonly (PartyType, double)[] OnRoads =
    {
        (PartyType.Travellers, 24), (PartyType.LoneRider, 13), (PartyType.FarmWagon, 14), (PartyType.MerchantWagon, 8), (PartyType.OxCart, 14),
        (PartyType.Pilgrims, 5), (PartyType.PackTrain, 7), (PartyType.Pedlar, 7), (PartyType.Shepherd, 5), (PartyType.Drovers, 4), (PartyType.Patrol, 2)
    };

    private static readonly (PartyType, double)[] OnTracks =
    {
        (PartyType.Travellers, 34), (PartyType.LoneRider, 11), (PartyType.OxCart, 17), (PartyType.PackTrain, 12), (PartyType.Pedlar, 8), (PartyType.Shepherd, 9), (PartyType.Drovers, 7)
    };

    /// <summary>What drives and rides through a town. Those on foot live there: see <see cref="PeopleScene"/>.</summary>
    private static readonly (PartyType, double)[] InTown =
    {
        (PartyType.LoneRider, 24), (PartyType.FarmWagon, 19), (PartyType.OxCart, 17), (PartyType.MerchantWagon, 15), (PartyType.Coach, 10), (PartyType.PackTrain, 11), (PartyType.Patrol, 4)
    };

    // ---------------------------------------------------------------- on land

    /// <summary>A new crowd for a way.</summary>
    private List<Traveller> CrowdOn(Trail trail, double footing)
    {
        Vec3 middle = trail.Look(trail.Length / 2).At;
        double radius = 0;
        for (int i = 0; i <= 24; i++) radius = Math.Max(radius, Geo.Meters(middle, trail.Look(trail.Length * i / 24).At));
        var crowd = new Crowd(trail, middle, radius + trail.Length / 48 + 10, footing, new List<Traveller>());
        _crowds.Add(crowd);
        return crowd.Travellers;
    }

    private void OnTheRoads(Casting cast, SettledLand land, IReadOnlyList<Carriageway> roads)
    {
        foreach (var road in roads.GroupBy(r => r.Road))
        {
            Route route = land.People.Roads[road.Key];
            if (land.Roads.StagesOf(route.Id) is not { } stages) continue;
            double nominal = (stages.Length - 1) * RoadStage;
            RealmColours colours = ColoursOf(land, land.People.Settlements[route.From].Realm);
            double half = road.First().HalfWidth;
            Core.Society.TradeNetwork trade = Core.Society.TradeNetwork.Of(land);

            var pieces = road.OrderBy(r => r.Stretch).ToList();
            for (int i = 0; i < pieces.Count;)
            {
                int n = 1;
                while (i + n < pieces.Count && pieces[i + n].Stretch == pieces[i].Stretch + n) n++;
                Trail trail = AlongRoad(pieces.GetRange(i, n), nominal);
                i += n;

                double gap = route.Grade switch { RoadGrade.Highway => 150, RoadGrade.Road => 260, _ => 620 } / (0.7 + 0.6 * Math.Min(route.Traffic, 1));
                int count = Math.Max(2, (int)(nominal / gap));
                List<Traveller> crowd = CrowdOn(trail, 0);
                for (int k = 0; k < count; k++)
                {
                    double H(int c) => Geo.Hash(route.Id * 7919L + 13, k, c);
                    PartyType type = Pick(H(1), route.Grade switch { RoadGrade.Highway => OnHighways, RoadGrade.Road => OnRoads, _ => OnTracks });
                    // Those who trade go with what suits the goods.
                    bool trades = type is PartyType.OxCart or PartyType.MerchantWagon or PartyType.PackTrain or PartyType.Drovers;
                    if (trades)
                        type = trade.CargoOn(route.Id, k, true).Carrier switch
                        {
                            Core.Society.Carrier.PackTrain => PartyType.PackTrain,
                            Core.Society.Carrier.Drove => PartyType.Drovers,
                            _ => type == PartyType.OxCart ? type : PartyType.MerchantWagon
                        };
                    Company who = cast.Party(type, (int)(H(2) * 1e6), colours);
                    // Slow ones by the verge, fast ones near the middle, so that who overtakes has room to.
                    double lane = half * (who.Speed < 1.2 ? 0.60 : who.Speed < 1.6 ? 0.45 : 0.24);
                    var journey = new Trail.Journey
                    {
                        From = 45 + 120 * H(3), To = nominal - 45 - 120 * H(4), Speed = who.Speed * (0.92 + 0.16 * H(5)), Wait = 60 + 400 * H(6),
                        Start = 0, Lane = lane, Turn = Math.Max(lane, who.Radius > 6 ? 3.6 : 0.8)
                    };
                    if (journey.To - journey.From < 200) continue;
                    crowd.Add(new Traveller(who, journey with { Start = H(7) * journey.Round }, (float)H(8), trades ? route.Id : -1, k));
                }
            }

            foreach (Ferry f in road.SelectMany(r => r.Ferries))
            {
                int seed = (int)(Geo.Hash(route.Id, (long)(f.A.X * 1e7)) * 1e6) % 4;
                KitModel raft = cast.Kit.Model(("ferry", seed, colours), lod =>
                {
                    KitMesh m = Vessels.Build(VesselType.FerryRaft, seed, new VesselStyle(colours), lod);
                    float deck = Vessels.Info(VesselType.FerryRaft).DryHeight;
                    m.Append(Creatures.Person(PersonType.Pilgrim, seed, colours, lod), new Vector3(0.9f, deck, 0.6f), 0.5f);
                    m.Append(Creatures.Person(PersonType.PeasantWoman, seed, colours, lod), new Vector3(1.1f, deck, -0.7f), 2.4f);
                    if (seed % 2 == 0) m.Append(Creatures.Animal(AnimalType.PackHorse, seed, lod), new Vector3(-0.5f, deck, 0.2f));
                    return m;
                }, 6);
                _shuttles.Add(new Shuttle(raft, f.A, f.B, f.Water, 0.7, 90, Geo.Hash(route.Id, 77) * 500));
            }
        }
    }

    private static Trail AlongRoad(List<Carriageway> pieces, double nominal)
    {
        var points = new List<Vec3>();
        var level = new List<double>();
        var joints = new List<int> { 0 };
        foreach (Carriageway c in pieces)
        {
            points.AddRange(points.Count == 0 ? c.Points : c.Points.Skip(1));
            level.AddRange(level.Count == 0 ? c.Level : c.Level.Skip(1));
            joints.Add(points.Count - 1);
        }
        var bare = new Trail(points.ToArray(), level.ToArray(), joints.ToArray(),
                             Enumerable.Range(0, joints.Count).Select(i => (pieces[0].Stretch + i) * RoadStage).ToArray(), nominal);
        var bridges = new List<Trail.Crossing>();
        foreach (Bridge b in pieces.SelectMany(c => c.Bridges))
        {
            var (from, offA) = bare.Nearest(b.A);
            var (to, offB) = bare.Nearest(b.B);
            if (offA < 1 && offB < 1 && to - from > 2) bridges.Add(new Trail.Crossing(from, to, b.A, b.B, b.Water, SettlementScene.SpecOf(b)));
        }
        var gaps = pieces.SelectMany(c => c.Ferries).Select(f => (bare.Nearest(f.A).At, bare.Nearest(f.B).At)).Where(g => g.Item2 > g.Item1).ToList();
        return new Trail(points.ToArray(), level.ToArray(), joints.ToArray(),
                         Enumerable.Range(0, joints.Count).Select(i => (pieces[0].Stretch + i) * RoadStage).ToArray(), nominal) { Bridges = bridges, Gaps = gaps };
    }

    /// <summary>Ways narrower than this are left to people on foot, metres from the middle to the edge.</summary>
    private const double Drivable = 2.1;

    /// <summary>
    /// Riders, carts and coaches between the gates, the market, the inns, the warehouses and the quays,
    /// by whatever streets are wide enough.
    /// </summary>
    private void InTheStreets(Casting cast, SettledLand land, IReadOnlyList<TownPlan> plans, IReadOnlyList<Carriageway> roads)
    {
        foreach (TownPlan plan in plans)
        {
            Place place = plan.Place;
            if (place.Kind == PlaceKind.Hamlet) continue;
            RealmColours colours = ColoursOf(land, place.Settlement?.Realm ?? 0);
            double footing = land.Ground.At(place.Position, 60).HeightMeters, reach = place.BuiltRadius * 1.4 + 150;
            var wide = plan.Streets.Where(l => l.HalfWidth >= Drivable).Select(l => ((IReadOnlyList<Vec3>)l.Points, l.HalfWidth))
                           .Concat(roads.Where(r => !r.Worn).Select(r => (Line: Within(r, place.Position, reach), r.HalfWidth)).Where(r => r.Line.Count > 1).Select(r => (r.Line, r.HalfWidth))).ToList();
            if (wide.Count == 0) continue;
            var ways = new WayGraph(place.Position, wide);

            // Where there is something to fetch or bring.
            var ends = new List<int>();
            foreach (Placement p in plan.Buildings)
                if (p.What is Structure.Gatehouse or Structure.Warehouse or Structure.Inn or Structure.MarketHall or Structure.Quay or Structure.TownHall or Structure.Palace or Structure.Watermill
                        or Structure.Brewery or Structure.Granary or Structure.Stables
                    && ways.Nearest(p.At, 45) is { Node: >= 0 } near && !ends.Exists(e => Geo.Meters(ways.At(e), ways.At(near.Node)) < 30)) ends.Add(near.Node);
            foreach (var (line, _) in wide)
                foreach (Vec3 end in new[] { line[0], line[^1] })
                    if (Geo.Meters(end, place.Position) > reach * 0.55 && ways.Nearest(end, 5) is { Node: >= 0 } out_ && !ends.Exists(e => Geo.Meters(ways.At(e), end) < 60)) ends.Add(out_.Node);
            if (ends.Count < 2) continue;

            int trips = Math.Clamp(place.Population / 260, 4, 120), driven = 0;
            for (int id = 0; id < trips * 4 && driven < trips; id++)
            {
                double H(int c) => Geo.Hash(place.Seed * 31L + id, c, 77);
                int from = ends[(int)(H(1) * ends.Count)], to = ends[(int)(H(2) * ends.Count)];
                double apart = Geo.Meters(ways.At(from), ways.At(to));
                if (apart < 90 || apart > 1400 || ways.Path(from, to) is not { Count: > 4 } path) continue;
                Vec3[] line = Rounded(path.Select(ways.At).ToArray());
                Trail trail = Trail.Whole(line, new double[line.Length]);
                double half = path.Min(ways.HalfWidth);
                List<Traveller> crowd = CrowdOn(trail, footing);
                int many = 1 + (int)(trail.Length / 420 * H(3) + 0.5);
                for (int k = 0; k < many; k++, driven++)
                {
                    Company who = cast.Party(Pick(Geo.Hash(id, k, place.Seed), InTown), (int)(Geo.Hash(id, k, 5) * 1e6), colours);
                    if (who.HalfWidth > half) who = cast.Party(PartyType.LoneRider, id, colours);
                    double lane = Math.Max(0.1, (half - who.HalfWidth) * 0.6), speed = who.Speed * (0.8 + 0.2 * Geo.Hash(id, k, 6));
                    var journey = new Trail.Journey
                    {
                        From = trail.Length * 0.02, To = trail.Length * 0.98, Speed = speed, Wait = 25 + 150 * Geo.Hash(id, k, 7), Start = 0,
                        Lane = lane, Turn = who.Radius > 6 ? Math.Max(lane, 1.8) : lane
                    };
                    crowd.Add(new Traveller(who, journey with { Start = Geo.Hash(id, k, 8) * journey.Round }, (float)Geo.Hash(id, k, 9)));
                }
            }

            foreach (Placement p in plan.Buildings)
            {
                double H(int c) => Geo.Hash(p.Seed, (int)p.What, c + 40);
                if (p.What == Structure.Crane) Stand(cast, colours, PersonType.Sailor, p, 2.2, 0.6, 0.4, H);
            }
        }
    }

    /// <summary>The part of a road that is inside or near a town.</summary>
    private static IReadOnlyList<Vec3> Within(Carriageway road, Vec3 middle, double meters)
    {
        int first = Array.FindIndex(road.Points, p => Geo.Meters(p, middle) < meters), last = Array.FindLastIndex(road.Points, p => Geo.Meters(p, middle) < meters);
        return first < 0 ? [] : road.Points[first..(last + 1)];
    }

    /// <summary>No team of horses turns on the spot: takes the corners off a line.</summary>
    private static Vec3[] Rounded(Vec3[] line)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            var next = (Vec3[])line.Clone();
            for (int i = 1; i + 1 < line.Length; i++) next[i] = (line[i - 1] + line[i] * 2 + line[i + 1]).Normalized();
            line = next;
        }
        return line;
    }

    /// <summary>Planks of a jetty above the water.</summary>
    internal const double JettyDeck = 1.4;

    /// <summary>Somebody on their feet beside a building; x is to its left and z in front of it.</summary>
    private void Stand(Casting cast, RealmColours colours, PersonType who, in Placement by, double x, double z, double turn, Func<int, double> roll, double? deck = null)
    {
        var frame = new LocalFrame(by.At);
        double s = Math.Sin(by.Heading), c = Math.Cos(by.Heading);
        // Forward is (sin, cos) on the map; left of that is (-cos, sin).
        Vec3 at = frame.ToWorld(s * z - c * x, c * z + s * x);
        KitPlace place = KitPlace.On(at, by.Heading + turn + (roll(50) - 0.5) * 0.7, deck ?? by.Level) with { Ground = deck != null ? -1 : KitPlace.Afoot };
        _fixtures.Add(new Fixture(cast.Standing(who, (int)(roll(51) * 1e4) + (int)(x * 10), colours), place, (float)roll(52)));
    }

    private void AtPasture(Casting cast, SettledLand land, IReadOnlyList<Holding> holdings)
    {
        foreach (Holding h in holdings)
        {
            RealmColours colours = ColoursOf(land, h.Place.Settlement?.Realm ?? h.Place.Seed % Math.Max(1, land.People.Realms.Count));
            foreach (Herd herd in h.Herds)
            {
                double level = land.Ground.At(herd.At, 40).HeightMeters;
                var beasts = new List<Beast>();
                Gait gait = Gait.Walk;
                for (int i = 0; i < herd.Count; i++)
                {
                    double a = Geo.Hash(herd.Seed, i, 1) * 2 * Math.PI, r = herd.Radius * Math.Sqrt(Geo.Hash(herd.Seed, i, 2));
                    AnimalType type = herd.Cattle ? AnimalType.Cow : AnimalType.Sheep;
                    var (moving, still, stride) = cast.Mover(new MoverModel(MoverKind.Animal, i % Convoys.Variants) { Animal = type }, colours, gait);
                    beasts.Add(new Beast(moving, still, Geo.Offset(herd.At, a, r), level, herd.Cattle ? 6 : 4, Creatures.Speed(type, gait) * 0.7, stride, herd.Seed * 131 + i));
                }
                _herds.Add((herd.At, level, herd.Radius + 10, beasts));
                if (!herd.Cattle)
                    _fixtures.Add(new Fixture(cast.Standing(PersonType.Shepherd, herd.Seed, colours),
                                              KitPlace.On(Geo.Offset(herd.At, 1, herd.Radius * 0.8), Geo.Hash(herd.Seed, 9) * 6, level) with { Ground = KitPlace.Afoot }, (float)Geo.Hash(herd.Seed, 8)));
            }

            // Somebody is always out working one strip or another.
            foreach (Patch field in h.Fields)
            {
                double roll = Geo.Hash(field.Seed, (long)(field.Corners[0].X * 1e8), 6);
                if (field.Cover is not (Cover.Wheat or Cover.Barley or Cover.Stubble or Cover.Ploughed or Cover.Beans or Cover.Garden or Cover.Vineyard) || roll > 0.10) continue;
                Vec3 middle = field.Corners.Aggregate(Vec3.Zero, (sum, corner) => sum + corner).Normalized();
                double level = land.Ground.At(middle, 40).HeightMeters;
                for (int i = 0; i < 1 + (int)(roll * 30); i++)
                {
                    Vec3 at = Geo.Offset(middle, field.Heading, (Geo.Hash(field.Seed, i, 7) - 0.5) * 24);
                    _fixtures.Add(new Fixture(cast.Standing(i % 2 == 0 ? PersonType.PeasantMan : PersonType.PeasantWoman, field.Seed + i, colours),
                                              KitPlace.On(at, field.Heading + (i % 3) * 0.4, level) with { Ground = KitPlace.Afoot }, (float)(0.25 + 0.7 * Geo.Hash(field.Seed, i, 8))));
                }
            }
        }
    }

    // ---------------------------------------------------------------- on the water

    private void OnInlandWater(Casting cast, SettledLand land, IReadOnlyList<Carriageway> roads, IReadOnlyList<Canal> canals, IReadOnlyList<Channel> channels, IReadOnlyList<Mere> lakes)
    {
        RealmColours colours = ColoursOf(land, 0);
        Vec3[] bridges = roads.SelectMany(r => r.Bridges).SelectMany(b => new[] { b.A, Vec3.Lerp(b.A, b.B, 0.5).Normalized(), b.B }).ToArray();
        foreach (Channel river in channels)
        {
            // Masts do not go under bridges: a sailing barge works the water between two of them.
            foreach (bool tall in new[] { true, false })
            {
                double needed = tall ? 13 : 6;
                for (int i = 0; i < river.Points.Length;)
                {
                    bool Good(int k) => river.HalfWidth[k] >= needed && !river.Drowned[k] && !(tall && bridges.Any(b => Geo.Meters(b, river.Points[k]) < 30))
                                        && (k == 0 || river.Level[k - 1] - river.Level[k] < 0.006 * Geo.Meters(river.Points[k - 1], river.Points[k]) + 0.02);
                    if (!Good(i)) { i++; continue; }
                    int from = i;
                    while (i < river.Points.Length && Good(i)) i++;
                    if (i - from < 4) continue;
                    var trail = Trail.Whole(river.Points[from..i], river.Level[from..i]);
                    if (trail.Length < 260) continue;
                    double half = river.HalfWidth[from..i].Min();
                    int count = Math.Max(1, (int)(trail.Length / (tall ? 1300 : 900)));
                    for (int k = 0; k < count; k++)
                    {
                        double H(int c) => Geo.Hash((long)(river.Points[from].X * 1e8) + (tall ? 5 : 0), k, c);
                        VesselType type = tall ? VesselType.RiverBarge : H(1) < 0.6 ? VesselType.RowingBoat : VesselType.CanalBoat;
                        Set(cast, trail, type, colours, Math.Min(half * 0.35, 14), Math.Min(half * 0.5, 22), 60 + 300 * H(2), false, H);
                    }
                }
            }
        }

        foreach (Canal canal in canals)
        {
            var points = new List<Vec3> { canal.Points[0] };
            var level = new List<double> { canal.Level[Math.Min(1, canal.Level.Length - 1)] };
            for (int i = 1; i < canal.Points.Length; i++)
            {
                // The level belongs to the pound, so it steps at a lock: let the boat down over its length.
                double length = Geo.Meters(canal.Points[i - 1], canal.Points[i]);
                if (Math.Abs(canal.Level[i] - level[^1]) > 0.02 && length > 24)
                {
                    points.Add(Vec3.Lerp(canal.Points[i - 1], canal.Points[i], 11 / length).Normalized());
                    level.Add(canal.Level[i]);
                }
                points.Add(canal.Points[i]);
                level.Add(canal.Level[i]);
            }
            var trail = Trail.Whole(points.ToArray(), level.ToArray());
            if (trail.Length < 200) { Shut(cast, canal, _sailers.Count); continue; }
            RealmColours own = ColoursOf(land, land.People.Settlements[canal.Settlement].Realm);
            int first = _sailers.Count;
            for (int k = 0; k < Math.Max(1, (int)(trail.Length / 420)); k++)
            {
                double H(int c) => Geo.Hash(canal.Settlement, k, c + 60);
                Set(cast, trail, H(1) < 0.75 ? VesselType.CanalBoat : VesselType.RowingBoat, own, Math.Max(0, canal.HalfWidth - 1.6) * 0.5, 1.2, 90 + 300 * H(2), false, H);
            }
            Shut(cast, canal, first);
        }

        foreach (Mere lake in lakes)
            for (int k = 0; k < Math.Clamp((int)(lake.Radius / 220), 1, 8); k++)
            {
                double a = Geo.Hash(lake.Seed, k, 1) * 2 * Math.PI, r = lake.Radius * 0.42 * Math.Sqrt(Geo.Hash(lake.Seed, k, 2)), around = Math.Min(lake.Radius * 0.22, 90);
                if (around < 15) continue;
                Fish(cast, colours, Geo.Offset(lake.Center, a, r), lake.Level, around, k % 3 == 0, false, lake.Seed + k);
            }
    }

    /// <summary>Puts the gates in the locks of a canal, for the boats queued since <paramref name="first"/>.</summary>
    private void Shut(Casting cast, Canal canal, int first)
    {
        foreach (var l in canal.Locks)
        {
            int rise = (int)Math.Round((l.Upper - l.Lower) * 10), width = (int)Math.Round(l.HalfWidth * 20), seed = (int)(Geo.Hash((long)(l.At.X * 8e6), (long)(l.At.Y * 8e6)) * 3);
            KitModel model = cast.Kit.Cycle(("lock", seed, rise, width), lod => Enumerable.Range(0, 8)
                .Select(i => Architecture.CanalLock(seed, 22, width / 10f, rise / 10f, 2, lod, i / 7f)).ToArray(), 18);
            Vec3.TangentFrame(l.At, out Vec3 east, out Vec3 north);
            Vec3 on = l.Downstream - l.At;
            _gates.Add(new Gates(model, KitPlace.On(l.At, Math.Atan2(on.Dot(east), on.Dot(north)), l.Lower) with { Ground = -1 }, first, _sailers.Count - first));
        }
    }

    private void Set(Casting cast, Trail trail, VesselType type, RealmColours colours, double lane, double turn, double wait, bool atSea, Func<int, double> roll)
    {
        VesselInfo info = Vessels.Info(type);
        var style = new VesselStyle(colours);
        int seed = (int)(roll(20) * 1e5);
        double margin = Math.Min(info.Length, trail.Nominal * 0.1);
        var journey = new Trail.Journey { From = margin, To = trail.Nominal - margin, Speed = info.CruiseSpeed * (0.85 + 0.3 * roll(21)), Wait = wait, Start = 0, Lane = lane, Turn = Math.Max(turn, lane) };
        bool rowed = info.MetresPerStroke > 0 && type == VesselType.RowingBoat;
        _sailers.Add(new Sailer(trail, rowed ? cast.Rowed(type, seed, style) : cast.Vessel(type, seed, style), cast.Vessel(type, seed, style.Moored),
                                rowed ? info.MetresPerStroke : 0, journey with { Start = roll(22) * journey.Round }, atSea, (float)roll(23), (float)info.Length, (float)info.Beam));
    }

    private void Fish(Casting cast, RealmColours colours, Vec3 at, double level, double radius, bool rowed, bool atSea, int seed)
    {
        VesselType type = rowed ? VesselType.RowingBoat : VesselType.FishingBoat;
        VesselInfo info = Vessels.Info(type);
        var style = new VesselStyle(colours);
        _fishers.Add(new Fisher(rowed ? cast.Rowed(type, seed, style) : cast.Vessel(type, seed, style), at, level, radius, 0.55 + 0.4 * Geo.Hash(seed, 31),
                                info.CruiseSpeed * (0.5 + 0.4 * Geo.Hash(seed, 32)) * (seed % 2 == 0 ? 1 : -1), Geo.Hash(seed, 33) * 6.28, rowed ? info.MetresPerStroke : 0, atSea, (float)info.Length, (float)info.Beam));
    }

    private void AtSea(Casting cast, SettledLand land, Vec3 center, IReadOnlyList<TownPlan> plans)
    {
        // On passage.
        foreach (var lane in land.Sea.Near(center, 14_000).GroupBy(f => f.Lane))
        {
            SeaLane route = land.Sea.Lanes[lane.Key];
            Vec3[] stages = land.Sea.StagesOf(route.Id);
            var starts = new double[stages.Length];
            for (int i = 1; i < stages.Length; i++) starts[i] = starts[i - 1] + Geo.Meters(stages[i - 1], stages[i]);
            RealmColours from = ColoursOf(land, land.People.Settlements[route.From].Realm), to = ColoursOf(land, land.People.Settlements[route.To].Realm);

            var legs = lane.OrderBy(f => f.Leg).ToList();
            for (int i = 0; i < legs.Count;)
            {
                int n = 1;
                while (i + n < legs.Count && legs[i + n].Leg == legs[i].Leg + n) n++;
                var points = new List<Vec3>(legs[i].Points);
                var joints = new List<int> { 0, points.Count - 1 };
                foreach (Fairway f in legs.Skip(i + 1).Take(n - 1)) { points.AddRange(f.Points.Skip(1)); joints.Add(points.Count - 1); }
                var trail = new Trail(points.ToArray(), new double[points.Count], joints.ToArray(), starts[legs[i].Leg..(legs[i].Leg + n + 1)], starts[^1]);
                i += n;
                int count = Math.Max(2, (int)(starts[^1] / (5200 / (0.55 + 0.9 * Math.Min(route.Traffic, 1)))));
                for (int k = 0; k < count; k++)
                {
                    double H(int c) => Geo.Hash(route.Id * 104729L + 3, k, c + 80);
                    VesselType type = Core.Society.TradeNetwork.Of(land).CargoAtSea(route.Id, k, true).Carrier switch
                    {
                        Core.Society.Carrier.Carrack => VesselType.Carrack,
                        Core.Society.Carrier.Longship => VesselType.Longship,
                        Core.Society.Carrier.Coaster => VesselType.FishingBoat,
                        _ => VesselType.Cog
                    };
                    // Out and home by different sides, and no two in the same water.
                    Set(cast, trail, type, H(3) < 0.5 ? from : to, 60 + 420 * H(4), 70, 600 + 3000 * H(2), true, H);
                    _sailers[^1] = _sailers[^1] with { Lane = lane.Key, Number = k };
                }
            }
        }

        // Off the ports and the fishing hamlets.
        var grounds = new System.Collections.Concurrent.ConcurrentBag<(Vec3 At, double Radius, bool Rowed, int Seed, RealmColours Colours)>();
        var roads = new System.Collections.Concurrent.ConcurrentBag<(Vec3 At, int Seed, RealmColours Colours, int Size)>();
        Parallel.ForEach(plans, plan =>
        {
            Place place = plan.Place;
            RealmColours colours = ColoursOf(land, place.Settlement?.Realm ?? 0);
            double Depth(Vec3 p) => -land.Ground.At(p, 60).HeightMeters;
            int boats = place.Kind switch { PlaceKind.Hamlet => 3, PlaceKind.Town => 7, _ => 12 };
            for (int k = 0, found = 0; k < 60 && found < boats; k++)
            {
                double a = Geo.Hash(place.Seed, k, 91) * 2 * Math.PI, r = 250 + 4200 * Math.Pow(Geo.Hash(place.Seed, k, 92), 1.6);
                Vec3 p = Geo.Offset(place.Position, a, r);
                double depth = Depth(p), around = 45 + 110 * Geo.Hash(place.Seed, k, 93);
                if (depth < 1.6 || depth > 70 || Enumerable.Range(0, 8).Any(i => Depth(Geo.Offset(p, i * Math.PI / 4, around + 12)) < 1.4)) continue;
                grounds.Add((p, around, depth < 8 && Geo.Hash(place.Seed, k, 94) < 0.4, place.Seed * 61 + k, colours));
                found++;
            }
            if (place.Settlement is not { IsPort: true } port || land.Sea.RoadsOff(port) is not { } off) return;
            for (int k = 0, found = 0; k < 24 && found < place.Kind switch { PlaceKind.Town => 2, PlaceKind.City => 4, _ => 7 }; k++)
            {
                Vec3 p = Geo.Offset(off, Geo.Hash(place.Seed, k, 95) * 6.28, 60 + 700 * Geo.Hash(place.Seed, k, 96));
                if (Depth(p) < 4.5 || Enumerable.Range(0, 6).Any(i => Depth(Geo.Offset(p, i * Math.PI / 3, 40)) < 3.5)) continue;
                roads.Add((p, place.Seed * 7 + k, colours, (int)place.Kind));
                found++;
            }
        });
        foreach (var g in grounds.OrderBy(g => g.Seed)) Fish(cast, g.Colours, g.At, 0, g.Radius, g.Rowed, true, g.Seed);
        foreach (var g in roads.OrderBy(g => g.Seed))
        {
            VesselType type = Geo.Hash(g.Seed, 1) < 0.35 ? VesselType.Carrack : VesselType.Cog;
            // At anchor they all lie to the same wind, more or less.
            _fixtures.Add(new Fixture(cast.Vessel(type, g.Seed, new VesselStyle(g.Colours).Moored),
                                      KitPlace.On(g.At, 0.6 + 0.35 * Geo.Hash(g.Seed, 2), 0) with { Ground = KitPlace.Afloat }, 0));
        }

        foreach (TownPlan plan in plans)
        {
            MoorAt(cast, land, plan.Buildings, ColoursOf(land, plan.Place.Settlement?.Realm ?? 0));
            if (plan.Place.Kind == PlaceKind.Hamlet) DrawUp(cast, land, plan.Place);
        }
    }

    /// <summary>A fishing hamlet has no quay. Its boats lie side by side on the sand, bows to the sea.</summary>
    private void DrawUp(Casting cast, SettledLand land, Place place)
    {
        double Height(Vec3 p) => land.Ground.At(p, 4).HeightMeters;
        // The nearest water, by looking round in widening rings.
        for (double r = 60; r <= 330; r += 30)
        for (int i = 0; i < 16; i++)
        {
            double bearing = i * Math.PI / 8;
            Vec3 wet = Geo.Offset(place.Position, bearing, r);
            if (land.Ground.At(wet, 30).HeightMeters > -0.3) continue;
            RealmColours colours = ColoursOf(land, land.People.Settlements.MinBy(s => (s.Position - place.Position).LengthSquared)!.Realm);
            Vec3.TangentFrame(wet, out Vec3 east, out Vec3 north);
            Vec3 seaward = north * Math.Cos(bearing) + east * Math.Sin(bearing), along = seaward.Cross(wet);
            int boats = 3 + (int)(4 * Geo.Hash(place.Seed, 1, 140));
            for (int k = 0; k < boats; k++)
            {
                double H(int n) => Geo.Hash(place.Seed, k, n + 141);
                Vec3 at = (wet + along * ((k - boats / 2.0) * 6.5 + 2 * H(1)) / Geo.Radius).Normalized();
                // Up the beach to where the waves do not reach.
                double want = 0.75 + 0.5 * H(2);
                int tries = 0;
                while (Height(at) < want && tries++ < 40) at = (at - seaward * (1.5 / Geo.Radius)).Normalized();
                VesselType type = H(3) < 0.55 ? VesselType.RowingBoat : VesselType.FishingBoat;
                VesselInfo info = Vessels.Info(type);
                double here = Height(at), reach = info.Length * 0.35;
                double slope = (Height((at + seaward * (reach / Geo.Radius)).Normalized()) - Height((at - seaward * (reach / Geo.Radius)).Normalized())) / (2 * reach);
                if (tries > 40 || Math.Abs(slope) > 0.22) continue;
                Vec3 forward = (seaward + along * (0.5 * (H(4) - 0.5))).Normalized();
                _fixtures.Add(new Fixture(cast.Vessel(type, (int)(H(5) * 1e4), new VesselStyle(colours).Moored with { Crew = false }), new KitPlace
                {
                    At = at, Level = here + info.Draught * 0.8, Forward = (forward + at * slope).Normalized(), Up = (at - forward * slope + along * (0.16 * (H(6) - 0.5))).Normalized(),
                    Scale = 1, StretchX = 1, Tint = 0xFFFFFF, Ground = -1
                }, 0));
            }
            return;
        }
    }

    /// <summary>Boats alongside the quays and jetties, where there is water enough for them.</summary>
    private void MoorAt(Casting cast, SettledLand land, IReadOnlyList<Placement> buildings, RealmColours colours)
    {
        foreach (Placement p in buildings)
        {
            if (p.What is not (Structure.Quay or Structure.Jetty)) continue;
            bool atSea = Math.Abs(p.Level) < 0.05, jetty = p.What == Structure.Jetty;
            var frame = new LocalFrame(p.At);
            double s = Math.Sin(p.Heading), c = Math.Cos(p.Heading);
            for (int k = 0; k < (jetty ? 6 : 1); k++)
            {
                double H(int n) => Geo.Hash(p.Seed, k, n + 120);
                if (H(1) > (jetty ? 0.75 : 0.4)) continue;
                // Biggest at the end of the jetty, where it is deepest.
                int row = k / 2, side = k % 2 == 0 ? 1 : -1;
                VesselType[] fits = atSea ? row == 0 ? new[] { VesselType.Cog, VesselType.Longship, VesselType.FishingBoat } : new[] { VesselType.FishingBoat, VesselType.Longship, VesselType.RowingBoat }
                                          : new[] { VesselType.RiverBarge, VesselType.CanalBoat, VesselType.RowingBoat };
                foreach (VesselType type in fits)
                {
                    VesselInfo info = Vessels.Info(type);
                    double x, z, heading;
                    if (jetty)
                    {
                        z = p.Length / 2 - info.Length / 2 - row * 19 + 1;
                        if (z - info.Length / 2 < -p.Length / 2 + 2) continue;
                        x = side * (Footprint.JettyWidth / 2 + info.Beam / 2 + 0.35);
                        heading = p.Heading + (H(2) < 0.5 ? 0 : Math.PI);
                    }
                    else
                    {
                        if (info.Length > p.Length + 6) continue;
                        z = Footprint.QuayThickness / 2 + info.Beam / 2 + 0.4;
                        x = 0;
                        heading = p.Heading + (H(2) < 0.5 ? 1 : -1) * Math.PI / 2;
                    }
                    Vec3 at = frame.ToWorld(s * z - c * x, c * z + s * x);
                    // Boats of the time took the ground at low water; a little less than she draws will do.
                    if (atSea && -land.Ground.At(at, 6).HeightMeters < info.Draught * 0.65) continue;
                    _fixtures.Add(new Fixture(cast.Vessel(type, (int)(H(3) * 1e4), new VesselStyle(colours).Moored with { Crew = H(4) < 0.35 }),
                                              KitPlace.On(at, heading, p.Level) with { Ground = atSea ? KitPlace.Afloat : -1 }, 0));
                    break;
                }
            }
        }
    }
}
