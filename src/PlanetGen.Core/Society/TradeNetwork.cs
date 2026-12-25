using System.Diagnostics;
using System.Runtime.CompilerServices;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>One road or sea lane that goods go along.</summary>
/// <param name="Sea">Whether <paramref name="Id"/> is one of <see cref="SeaWays.Lanes"/> and not one of the civilisation's roads.</param>
/// <param name="Outward">From the settlement the road or lane is said to start at to the one it ends at.</param>
public readonly record struct TradeLeg(bool Sea, int Id, bool Outward);

/// <summary>What one place sells another, year in, year out.</summary>
/// <param name="Tonnes">In a year.</param>
/// <param name="Price">Pennies a kilogram, delivered.</param>
/// <param name="Km">The whole way.</param>
/// <param name="BySea">Some of the way is by ship.</param>
public readonly record struct TradeFlow(int Id, Good Good, int From, int To, double Tonnes, double Price, double Km, bool BySea)
{
    /// <summary>Pennies' worth in a year.</summary>
    public double Worth => Tonnes * 1000 * Price;
}

/// <summary>What one cart or ship has aboard, and whose it is.</summary>
/// <param name="From">Settlement the goods come from, which may lie well behind where this road or lane starts.</param>
/// <param name="To">Settlement they are meant for.</param>
/// <param name="Home">Where the merchant lives. Their realm's colours are the ones to fly.</param>
/// <param name="Ship">The ship's name, or null on land.</param>
/// <param name="Share">How much of the goods going this way are of this kind and for this buyer, 0..1.</param>
/// <param name="Laden">False for one going home with nothing but the takings. The good is then what they deal in.</param>
public readonly record struct TradeLoad(Good Good, double Kilograms, int From, int To, int Home, string Merchant, bool Woman,
                                        Carrier Carrier, string? Ship, double Share, bool Laden);

/// <summary>What something fetches in one town.</summary>
/// <param name="Price">Pennies a kilogram.</param>
/// <param name="Ratio">Over what it fetches in the middling town of the world: 2 is twice as dear.</param>
public readonly record struct TownPrice(Good Good, double Price, double Ratio);

/// <summary>
/// Who sells what to whom, by which roads and over which seas.
///
/// Everybody buys where it comes cheapest, freight included. Freight is by weight, a ship is eight times cheaper
/// than a cart, and shifting goods from one to the other costs something too, so stone stays at home, corn goes
/// by water and silk goes anywhere. A small town gets what is not made nearby from the city whose market it goes
/// to, and the city gets it from wherever it is made. Weavers want wool and smiths want iron before they have
/// anything to sell, and that strings the towns together into chains.
///
/// Working it out takes a fraction of a second once the roads and lanes are known, and it never changes after.
/// </summary>
public sealed partial class TradeNetwork
{
    private const int Goods = 26;

    private static readonly ConditionalWeakTable<SettledLand, Lazy<TradeNetwork>> Kept = new();

    /// <summary>The trade of a settled planet, worked out the first time anybody asks. Safe from any thread.</summary>
    public static TradeNetwork Of(SettledLand land)
        => Kept.GetValue(land, l => new Lazy<TradeNetwork>(() => new TradeNetwork(l.People, l.Sea, l.Ground))).Value;

    /// <summary>The same if it is at hand, and null rather than working it out.</summary>
    public static TradeNetwork? Known(SettledLand land)
        => Kept.TryGetValue(land, out var lazy) && lazy.IsValueCreated ? lazy.Value : null;

    private readonly Civilization.Civilization _people;
    private readonly IReadOnlyList<Settlement> _towns;
    private readonly IReadOnlyList<SeaLane> _lanes;
    private readonly double[] _laneKm;
    private readonly bool[] _open;              // by way: roads first, then lanes
    private readonly int _roads, _ways;

    // The ways as a graph. A port is two places, the market and the quay, with porters between them.
    private readonly int[] _quayOf;             // settlement -> node of its quay, or -1
    private readonly int[] _townOf;             // node -> settlement
    private readonly int[] _first, _to, _along; // arcs of a node; _along is twice the way, plus one if against it, or -1 between market and quay
    private readonly float[] _land, _sea, _porters, _dues;

    private readonly TradeProduce _produce;
    private readonly List<TradeFlow> _flows = new();
    private readonly List<int> _pathAt = new() { 0 };
    private readonly List<int> _path = new();   // directed ways, end to end
    private readonly int[] _flowsAt, _flowsOf;
    private readonly int[] _loadsAt, _loads;    // flows on each directed way
    private readonly float[] _picks;            // running total of how many carts each comes to
    private readonly double[] _tonnes, _carts;  // by directed way
    private readonly float[] _share, _through;
    private readonly Good[] _main;
    private readonly float[] _prices;
    private readonly double[] _middling;
    private readonly List<(string Stage, TimeSpan Elapsed)> _timings = new();

    /// <param name="people">Who trades, and the roads they have.</param>
    /// <param name="sea">The lanes their ships sail.</param>
    /// <param name="ground">If given, roads that turn out to have the sea in the way are left out.</param>
    public TradeNetwork(Civilization.Civilization people, SeaWays sea, IGround? ground = null)
    {
        _people = people;
        _towns = people.Settlements;
        _lanes = sea.Lanes;
        _roads = people.Roads.Count;
        _ways = _roads + _lanes.Count;
        _open = new bool[_ways];
        _laneKm = new double[_lanes.Count];
        int n = _towns.Count;

        Time("Lanes", () => Parallel.For(0, _lanes.Count, i =>
        {
            Vec3[] stages = sea.StagesOf(i);
            for (int k = 1; k < stages.Length; k++) _laneKm[i] += Geo.Meters(stages[k - 1], stages[k]) / 1000;
            _open[_roads + i] = stages.Length > 1;
        }));
        Time("Roads", () => Parallel.For(0, _roads, i =>
            _open[i] = ground == null || Passable(people, ground, people.Roads[i])));

        // ---- the graph
        _quayOf = new int[n];
        Array.Fill(_quayOf, -1);
        var towns = Enumerable.Range(0, n).ToList();
        foreach (SeaLane lane in _lanes)
        {
            if (!_open[_roads + lane.Id]) continue;
            foreach (int port in new[] { lane.From, lane.To })
                if (_quayOf[port] < 0)
                {
                    _quayOf[port] = towns.Count;
                    towns.Add(port);
                }
        }
        _townOf = towns.ToArray();
        var arcs = new List<(int From, int To, int Along, double Land, double Sea, double Porters, double Dues)>();
        foreach (Route road in people.Roads)
        {
            if (!_open[road.Id]) continue;
            double km = road.LengthKm * road.Grade switch { RoadGrade.Highway => 0.85, RoadGrade.Road => 1, _ => 1.3 };
            arcs.Add((road.From, road.To, 2 * road.Id, km * Wares.Freight, 0, 0, 1));
            arcs.Add((road.To, road.From, 2 * road.Id + 1, km * Wares.Freight, 0, 0, 1));
        }
        foreach (SeaLane lane in _lanes)
        {
            if (!_open[_roads + lane.Id]) continue;
            // Harbour dues, and the days spent waiting for a wind.
            double freight = (_laneKm[lane.Id] + 60) * Wares.Freight / Wares.SeaCheaper;
            double risk = 0.4 + _laneKm[lane.Id] / 600;
            arcs.Add((_quayOf[lane.From], _quayOf[lane.To], 2 * (_roads + lane.Id), 0, freight, 0, risk));
            arcs.Add((_quayOf[lane.To], _quayOf[lane.From], 2 * (_roads + lane.Id) + 1, 0, freight, 0, risk));
        }
        for (int i = 0; i < n; i++)
        {
            if (_quayOf[i] < 0) continue;
            arcs.Add((i, _quayOf[i], -1, 0, 0, Wares.Handling, 0));
            arcs.Add((_quayOf[i], i, -1, 0, 0, Wares.Handling, 0));
        }
        _first = new int[_townOf.Length + 1];
        foreach (var arc in arcs) _first[arc.From + 1]++;
        for (int i = 0; i < _townOf.Length; i++) _first[i + 1] += _first[i];
        var next = (int[])_first.Clone();
        _to = new int[arcs.Count];
        _along = new int[arcs.Count];
        _land = new float[arcs.Count];
        _sea = new float[arcs.Count];
        _porters = new float[arcs.Count];
        _dues = new float[arcs.Count];
        foreach (var arc in arcs)
        {
            int at = next[arc.From]++;
            (_to[at], _along[at]) = (arc.To, arc.Along);
            (_land[at], _sea[at], _porters[at], _dues[at]) = ((float)arc.Land, (float)arc.Sea, (float)arc.Porters, (float)arc.Dues);
        }

        int[] group = Groups();
        _produce = Time("Makers", () => new TradeProduce(people, group));

        // ---- buying and selling, every good for itself
        _prices = new float[n * Goods];
        var hub = Time("Markets", NearestCity);
        var books = new Ledger[Goods + 1];
        Time("Buying", () => Parallel.For(0, Goods + 1, g => books[g] = g < Goods ? Sell((Good)g, hub) : Fairs()));
        var known = new Dictionary<(Good, int, int), int>();
        foreach (Ledger book in books) Enter(book, known);
        Time("Neighbours", () => Enter(Neighbours(), known));

        // ---- what is on each way
        (_flowsAt, _flowsOf) = Time("Accounts", FileByTown);
        _tonnes = new double[2 * _ways];
        _carts = new double[2 * _ways];
        _share = new float[_ways];
        _through = new float[_ways];
        _main = new Good[_ways];
        (_loadsAt, _loads, _picks) = Time("Loads", LoadWays);
        _middling = Middling();
        Routes = Time("Great routes", () => GreatRoutes.Find(this));
        _stops = new Lazy<List<TradeRoute>[]>(() =>
        {
            var at = new List<TradeRoute>[n];
            for (int i = 0; i < n; i++) at[i] = new();
            foreach (TradeRoute route in Routes) foreach (int stop in route.Stops) at[stop].Add(route);
            return at;
        });
    }

    private readonly Lazy<List<TradeRoute>[]> _stops;

    private T Time<T>(string name, Func<T> work)
    {
        var clock = Stopwatch.StartNew();
        T result = work();
        _timings.Add((name, clock.Elapsed));
        return result;
    }

    private void Time(string name, Action work) => Time<object?>(name, () => { work(); return null; });

    // ---------------------------------------------------------------- questions

    public Civilization.Civilization People => _people;

    /// <summary>Wall-clock cost of each stage. "Lanes" and "Roads" are finding out which of them can be used at all.</summary>
    public IReadOnlyList<(string Stage, TimeSpan Elapsed)> StageTimings => _timings;

    /// <summary>Everything that is sold, in no order that means anything.</summary>
    public IReadOnlyList<TradeFlow> AllFlows => _flows;

    /// <summary>The busiest chains of trade on the planet, the greatest first.</summary>
    public IReadOnlyList<TradeRoute> Routes { get; }

    /// <summary>How many flows had to be made up so that nobody with a way out was left without a partner.</summary>
    internal int MadeUp { get; private set; }

    /// <summary>What a settlement makes to sell, its main trade first.</summary>
    public IReadOnlyList<Produce> Makes(int settlement) => _produce.Makes[settlement];

    /// <summary>What it has to buy, the dearest bill first.</summary>
    public IReadOnlyList<Good> Lacks(int settlement)
        => Enumerable.Range(0, Goods).Where(g => _produce.Needs[settlement * Goods + g] > 0)
                     .OrderByDescending(g => _produce.Needs[settlement * Goods + g] * Wares.All[g].Worth).Select(g => (Good)g).ToList();

    /// <summary>Everything a settlement buys and sells, the greatest worth first.</summary>
    public IReadOnlyList<TradeFlow> Flows(int settlement)
    {
        var result = new TradeFlow[_flowsAt[settlement + 1] - _flowsAt[settlement]];
        for (int i = 0; i < result.Length; i++) result[i] = _flows[_flowsOf[_flowsAt[settlement] + i]];
        return result;
    }

    /// <summary>Which great routes stop at a settlement.</summary>
    public IReadOnlyList<TradeRoute> RoutesOf(int settlement) => _stops.Value[settlement];

    /// <summary>The roads and lanes that a flow goes by, in order.</summary>
    public IReadOnlyList<TradeLeg> WayOf(TradeFlow flow)
        => _path.GetRange(_pathAt[flow.Id], _pathAt[flow.Id + 1] - _pathAt[flow.Id]).Select(LegOf).ToList();

    /// <summary>Whether goods can go by a road at all, or the sea turned out to lie across it.</summary>
    public bool IsOpen(int road) => _open[road];

    /// <summary>Whether there is a course that ships can sail on a lane.</summary>
    public bool IsOpenAtSea(int lane) => _open[_roads + lane];

    /// <summary>
    /// How busy a road is beside the busiest on the planet, 0..1, evened out so that it can be used for how
    /// many carts to show: 1 for the best of the highways, about a fifth for a middling road.
    /// </summary>
    public double RoadShare(int road) => _share[road];

    /// <summary>The same for a sea lane, beside the busiest lane.</summary>
    public double LaneShare(int lane) => _share[_roads + lane];

    /// <summary>
    /// The same again, but by worth, and only of what has come more than five hundred kilometres or has them
    /// before it. This is what joins up into trunk roads across a continent.
    /// </summary>
    public double ThroughRoad(int road) => _through[road];

    /// <summary>The far trade on a sea lane, beside the lane that has most of it.</summary>
    public double ThroughLane(int lane) => _through[_roads + lane];

    /// <summary>Tonnes a year on a road each way.</summary>
    public (double Outward, double Homeward) RoadTonnes(int road) => (_tonnes[2 * road], _tonnes[2 * road + 1]);

    /// <summary>Tonnes a year on a sea lane each way.</summary>
    public (double Outward, double Homeward) LaneTonnes(int lane) => RoadTonnes(_roads + lane);

    /// <summary>Laden carts, droves and pack trains that set out along a road in a day, both ways together.</summary>
    public double CartsADay(int road) => (_carts[2 * road] + _carts[2 * road + 1]) / 300;

    /// <summary>Laden ships that leave on a lane in a year, both ways together.</summary>
    public double ShipsAYear(int lane) => _carts[2 * (_roads + lane)] + _carts[2 * (_roads + lane) + 1];

    /// <summary>What is worth most of all that goes along a road.</summary>
    public Good MainGoodOn(int road) => _main[road];

    /// <summary>What is worth most of all that goes along a sea lane.</summary>
    public Good MainGoodAtSea(int lane) => _main[_roads + lane];

    /// <summary>What the k-th cart on a road has aboard. The same cart keeps its merchant out and home.</summary>
    public TradeLoad CargoOn(int road, int k, bool outward) => Cargo(road, k, outward);

    /// <summary>What the k-th ship on a lane has aboard. The same ship keeps its name and master out and home.</summary>
    public TradeLoad CargoAtSea(int lane, int k, bool outward) => Cargo(_roads + lane, k, outward);

    private TradeLoad Cargo(int way, int k, bool outward)
    {
        bool sea = way >= _roads;
        double H(int c) => Geo.Hash(way * 4099L + 17, k, c);
        // The master's own trade is whichever way more goes. The other way they take what they can get.
        float there = Total(2 * way), back = Total(2 * way + 1);
        bool mine = there + back <= 0 || H(1) * (there + back) < there;
        int own = Pick(2 * way + (mine ? 0 : 1), H(2)), other = Pick(2 * way + (mine ? 1 : 0), H(3));
        var (start, end) = Ends(way);

        int home;
        if (own >= 0) home = H(4) < 0.65 ? _flows[own].From : _flows[own].To;
        else home = H(4) < 0.5 ? start : end;
        Settlement town = _towns[home];
        long person = way * 7001L + k;
        var (merchant, woman) = TradeNames.Merchant(town.Culture, person, town.Name);
        string? ship = sea ? TradeNames.Ship(town.Culture, way, k) : null;

        // The cart, too, is the same both ways, and is the right one for their own trade.
        Ware trade = Wares.Of(own >= 0 ? _flows[own].Good : _produce.Makes[home][0].Good);
        Carrier carrier = CarrierFor(way, trade, town, H(7));
        var (from, to) = outward ? (start, end) : (end, start);
        Good good = trade.Good;
        double share = 0;
        bool laden = own < 0;
        // Of those going the other way some find nothing worth the carriage, and a drover has no cart to put it in.
        int flow = outward == mine ? own : carrier != Carrier.Drove && H(5) < 0.8 ? other : -1;
        // Besides what the great merchants send there is always somebody taking his own to the next town.
        int buyers = _loadsAt[2 * way + 2] - _loadsAt[2 * way];
        if (carrier != Carrier.Drove && H(9 + (outward ? 0 : 1)) < (buyers < 12 ? 0.55 : 0.12))
        {
            Produce[] makes = _produce.Makes[from];
            Good homely = makes[(int)(H(11) * makes.Length * 0.999)].Good;
            if (homely != Good.Horses) (flow, good, laden) = (-1, homely, true);
        }
        if (flow >= 0 && (_flows[flow].Good != Good.Horses || carrier == Carrier.Drove || sea))
        {
            TradeFlow f = _flows[flow];
            (good, from, to, laden) = (f.Good, f.From, f.To, true);
            share = f.Tonnes / Math.Max(_tonnes[2 * way + (outward ? 0 : 1)], 1e-9);
        }
        Ware ware = Wares.Of(good);
        double full = carrier switch
        {
            Carrier.Carrack => 2.2 * ware.ShipKg,
            Carrier.Longship => 0.25 * ware.ShipKg,
            Carrier.Coaster => 0.12 * ware.ShipKg,
            Carrier.Cog => ware.ShipKg,
            Carrier.PackTrain => Math.Min(ware.CartKg, 600),
            _ => ware.CartKg
        };
        return new TradeLoad(good, full * (0.6 + 0.45 * H(8)), from, to, home, merchant, woman, carrier, ship, share, laden);
    }

    private Carrier CarrierFor(int way, Ware ware, Settlement home, double roll)
    {
        if (way < _roads)
        {
            if (ware.Best == Carrier.Drove) return Carrier.Drove;
            bool track = _people.Roads[way].Grade == RoadGrade.Track;
            if (ware.Best == Carrier.PackTrain) return roll < (track ? 0.9 : 0.6) ? Carrier.PackTrain : Carrier.Cart;
            return track && ware.UnitKg < 200 && roll < 0.35 ? Carrier.PackTrain : Carrier.Cart;
        }
        double km = _laneKm[way - _roads];
        if (km < 160 && roll < 0.45 && home.Rank == SettlementRank.Town) return Carrier.Coaster;
        if (home.Culture == Culture.Norse && roll < 0.55) return Carrier.Longship;
        return roll > (km > 500 ? 0.62 : 0.85) && home.Rank != SettlementRank.Town ? Carrier.Carrack : Carrier.Cog;
    }

    private float Total(int directed) => _loadsAt[directed + 1] > _loadsAt[directed] ? _picks[_loadsAt[directed + 1] - 1] : 0;

    /// <summary>One of the flows on a way, those with more carts on the road more often; -1 if there are none.</summary>
    private int Pick(int directed, double roll)
    {
        int from = _loadsAt[directed], count = _loadsAt[directed + 1] - from;
        if (count == 0) return -1;
        int at = Array.BinarySearch(_picks, from, count, (float)(roll * _picks[from + count - 1]));
        return _loads[Math.Min(at < 0 ? ~at : at, from + count - 1)];
    }

    /// <summary>What everything fetches here, dearest first beside what it fetches elsewhere. Leaves out what cannot be had.</summary>
    public IReadOnlyList<TownPrice> Prices(int settlement)
        => Enumerable.Range(0, Goods).Where(g => _prices[settlement * Goods + g] > 0)
                     .Select(g => new TownPrice((Good)g, _prices[settlement * Goods + g], _prices[settlement * Goods + g] / _middling[g]))
                     .OrderByDescending(p => p.Ratio).ToList();

    /// <summary>What is dear in this town and what is cheap, worst and best first.</summary>
    public (IReadOnlyList<TownPrice> Dear, IReadOnlyList<TownPrice> Cheap) Market(int settlement, int most = 4)
    {
        IReadOnlyList<TownPrice> all = Prices(settlement);
        return (all.Where(p => p.Ratio > 1.12 && _produce.Needs[settlement * Goods + (int)p.Good] > 0).Take(most).ToList(), all.Reverse().Where(p => p.Ratio < 0.9).Take(most).ToList());
    }

    // ---------------------------------------------------------------- in words

    /// <summary>"Cog Saint Olaf of Havsund, 60 tuns of wine for Almar".</summary>
    public string Describe(TradeLoad load)
    {
        string home = _towns[load.Home].Name;
        string who = load.Ship != null
            ? $"{(load.Carrier == Carrier.Coaster ? "Smack" : load.Carrier.ToString())} {load.Ship} of {home}"
            : load.Carrier switch { Carrier.PackTrain => "Pack train of ", Carrier.Drove => "Drover ", _ => "Cart of " }
              + load.Merchant + (load.Merchant.EndsWith(TradeNames.Plain(home)) ? "" : " of " + home);
        if (!load.Laden) return $"{who}, {(load.Ship != null ? "in ballast" : load.Carrier == Carrier.Drove ? "horses sold" : "empty")}, bound for {_towns[load.To].Name}";
        return $"{who}, {Wares.Of(load.Good).Count(load.Kilograms)} for {_towns[load.To].Name}";
    }

    /// <summary>"Almar sells Havsund 1,200 tonnes of grain a year, 310 km by sea".</summary>
    public string Describe(TradeFlow flow)
        => $"{_towns[flow.From].Name} sells {_towns[flow.To].Name} {(flow.Tonnes < 10 ? flow.Tonnes.ToString("0.0") : flow.Tonnes.ToString("N0"))} tonnes of {Wares.Of(flow.Good).Name} a year, " +
           $"{flow.Km:N0} km {(flow.BySea ? "by sea" : "by road")}";

    /// <summary>A line for a town's card: what it lives by, what is dear there and what is cheap.</summary>
    public string Describe(int settlement)
    {
        var (dear, cheap) = Market(settlement, 3);
        string text = $"Makes {Wares.List(Makes(settlement).Select(p => p.Good))}.";
        if (dear.Count > 0) text += $" Dear: {Wares.List(dear.Select(p => p.Good))}.";
        if (cheap.Count > 0) text += $" Cheap: {Wares.List(cheap.Select(p => p.Good))}.";
        return text;
    }

    // ---------------------------------------------------------------- the ways

    internal IReadOnlyList<Settlement> Towns => _towns;
    internal int WayCount => _ways;
    internal double KmOf(int way) => way < _roads ? _people.Roads[way].LengthKm : _laneKm[way - _roads];
    internal bool IsSea(int way) => way >= _roads;
    internal (int From, int To) Ends(int way) => way < _roads ? (_people.Roads[way].From, _people.Roads[way].To) : (_lanes[way - _roads].From, _lanes[way - _roads].To);
    internal TradeLeg LegOf(int directed) => new(directed / 2 >= _roads, directed / 2 >= _roads ? directed / 2 - _roads : directed / 2, directed % 2 == 0);
    internal ReadOnlySpan<int> LoadsOn(int directed) => _loads.AsSpan(_loadsAt[directed], _loadsAt[directed + 1] - _loadsAt[directed]);

    /// <summary>
    /// Whether a road can be laid out on the ground at all. <see cref="RoadNetwork.StagesOf"/> says the same, but it
    /// looks for the best way and at the neighbouring roads besides, and there are ten thousand of them. Most run
    /// between towns with dry land all along the straight line. The others are searched for on the grid that the
    /// road would be laid out on.
    /// </summary>
    private static bool Passable(Civilization.Civilization people, IGround ground, Route road)
    {
        const double stage = 2000;
        Vec3 a = people.Settlements[road.From].Position, b = people.Settlements[road.To].Position;
        bool Wet(Vec3 p) => ground.At(p, 700).HeightMeters < 1.5;
        var frame = new LocalFrame(a, b - a);
        double length = frame.ToLocal(b).X;
        int steps = Math.Max(1, (int)Math.Round(length / stage));
        bool dry = !Wet(b);
        if (!dry) return false;
        for (int i = steps - 1; i >= 1 && dry; i--) dry = !Wet(frame.ToWorld(i * length / steps, 0));
        if (dry) return true;

        double aside = 0;
        foreach (int region in road.Regions) aside = Math.Max(aside, Math.Abs(frame.ToLocal(people.Planet.Mesh.RegionXyz[region]).Y));
        return PathFinder.Find(a, b, stage, Math.Clamp(aside + 20_000, 12_000, 0.5 * Geo.Meters(a, b) + 25_000),
                               p => new PathFinder.Spot(p, 0, Wet(p) ? double.PositiveInfinity : 0), (_, _, m) => m) != null;
    }

    /// <summary>Numbers the settlements so that those who can reach each other have the same number.</summary>
    private int[] Groups()
    {
        int[] up = Enumerable.Range(0, _towns.Count).ToArray();
        int Root(int i)
        {
            while (up[i] != i) i = up[i] = up[up[i]];
            return i;
        }
        for (int way = 0; way < _ways; way++)
        {
            if (!_open[way]) continue;
            var (a, b) = Ends(way);
            up[Root(a)] = Root(b);
        }
        var number = new Dictionary<int, int>();
        var group = new int[up.Length];
        for (int i = 0; i < up.Length; i++)
        {
            int root = Root(i);
            if (!number.TryGetValue(root, out group[i])) number[root] = group[i] = number.Count;
        }
        return group;
    }
}
