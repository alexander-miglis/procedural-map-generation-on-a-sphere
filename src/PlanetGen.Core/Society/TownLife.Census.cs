using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Who lives there: households in the houses, and a living for everybody who can work.</summary>
public sealed partial class TownLife
{
    private sealed class Household
    {
        public required int Building;
        public required Spot Door, Front;
        public readonly List<int> Members = new();
        /// <summary>Who of them goes for water and bread, or -1.</summary>
        public int Keeper = -1;
        /// <summary>The nearest of each that is near enough, from the inn to the smithy in the order that <see cref="Where"/> has them.</summary>
        public Spot?[] Services = [];
        /// <summary>Where they wait for bread and for ale, and as the how manieth.</summary>
        public Queue? Bread, Ale;
        public int BreadTurn, AleTurn;
    }

    private static readonly string[] Crafts =
        ["weaver", "cobbler", "cooper", "tailor", "potter", "carpenter", "saddler", "candlemaker", "tanner", "ropemaker", "glover", "wheelwright", "basket maker", "dyer", "hatter", "turner", "tinker", "bowyer", "joiner", "locksmith"];
    private static readonly string[] Chores = ["seamstress", "spinner", "laundress", "brewster", "lacemaker", "midwife", "herbalist", "embroiderer"];
    private static readonly string[] Labours = ["porter", "digger", "carter's man", "woodcutter", "water carrier", "mason's labourer", "night-soil man", "thatcher's lad"];
    private static readonly string[] Wares = ["cloth", "spices", "fish", "cheese", "pots", "ribbons and pins", "bread", "apples", "candles", "knives", "eggs and fowl", "honey", "leather", "salt", "herbs"];

    private void Settle()
    {
        bool farm = Place.Kind == PlaceKind.Farm;
        double room = 0;
        int staff = 0;
        foreach (Placement b in _buildings) (room, staff) = (room + b.What.RoomFor(), staff + Staff(b.What));
        double crowding = room == 0 ? 0 : Math.Clamp((Place.Population - staff) / room, 0.55, 1.9);
        _clear = new Clearance(_buildings, _frame);

        var men = new Pool();
        var women = new Pool();
        for (int b = 0; b < _buildings.Count; b++)
        {
            Structure what = _buildings[b].What;
            double size = what.RoomFor() * crowding;
            if (size == 0 || _doors[b] is not { } door) continue;
            int n = Math.Max(1, (int)(size * (0.65 + 0.7 * H(b, 21)) + H(b, 22)));
            Household home = At(b, door);
            int house = _homes.Count - 1;
            bool rich = what.IsRich();
            int parents = 24 + (int)(30 * H(b, 23));
            // Man and wife, with now and then one of them gone; then children, the old, and whoever serves or is learning the trade.
            double alone = H(b, 24);
            for (int k = 0; k < n; k++)
            {
                double roll = H(b, 25, k);
                bool woman = k == 0 ? alone < 0.14 : k == 1 ? alone < 0.9 : H(b, 26, k) < 0.5;
                int age = k == 0 ? parents + 2 : k == 1 ? parents
                    : roll < 0.66 ? 1 + (int)(Math.Min(parents - 18, 17) * H(b, 27, k))
                    : roll < 0.78 ? Math.Min(84, parents + 24 + (int)(8 * H(b, 28, k)))
                    : 16 + (int)(20 * H(b, 28, k));
                Role role = age < 14 ? Role.Child : age > 61 ? Role.Elder : rich && k > 1 ? Role.Servant : woman ? Role.Servant : Role.Labourer;
                Living living = age < 14 ? Living.Play : age > 61 ? Living.Rest : Living.House;
                Citizen c = Enrol(house, role, woman, age, door, door, living);
                // Each has a piece of the doorstep to themselves.
                if (age >= 14) c.Front = home.Front;
                if (home.Front.Building >= 0 && age >= 14 && k > 0)
                    c.Front = By(b, 1.6 + (k % 3) * 0.95, Landscape.Towns.Footprint.Of(what).Depth / 2 + 1.1 + 0.9 * (k / 3), (H(b, 29, k) - 0.5) * 1.6, "home");
                c.Trade = age < 14 ? "child" : age > 61 ? "too old to work" : woman && k <= 1 ? "keeps house" : rich && k > 1 ? "servant" : "day labourer";
                home.Members.Add(c.Index);
                if (living != Living.House || (woman && k <= 1) || (rich && k > 1)) continue;
                (woman ? women : men).Add(c, door);
            }
        }

        // ---- those who live where they work
        for (int b = 0; b < _buildings.Count; b++)
        {
            if (_doors[b] is not { } door) continue;
            switch (_buildings[b].What)
            {
                case Structure.Abbey:
                    Live(b, door, 20, (k, _) => (Role.Monk, false, 18 + (int)(50 * H(b, 31, k)), Living.Cloister, k == 0 ? "abbot" : k < 4 ? "monk, keeper of the garden" : "monk"));
                    break;
                case Structure.College:
                    Live(b, door, 26, (k, r) => k < 4 ? (Role.Priest, false, 35 + (int)(30 * r), Living.School, "master of the college") : (Role.Student, false, 15 + (int)(9 * r), Living.School, "student"));
                    break;
                case Structure.Palace:
                    Live(b, door, 16, (k, r) => k < 5 ? (Role.Noble, k % 2 == 1, k < 2 ? 40 + (int)(15 * r) : 17 + (int)(16 * r), Living.Leisure, k == 0 ? "lord of the palace" : k == 1 ? "lady of the palace" : "of the lord's family")
                                                         : (Role.Servant, r < 0.5, 16 + (int)(40 * r), Living.House, "servant at the palace"));
                    break;
                case Structure.Keep:
                    Live(b, door, 7, (k, r) => k < 2 ? (Role.Noble, k == 1, 32 + (int)(20 * r), Living.Leisure, k == 0 ? "castellan" : "the castellan's wife") : (Role.Servant, r < 0.5, 16 + (int)(40 * r), Living.House, "servant at the castle"));
                    break;
                case Structure.Inn:
                    Live(b, door, Place.Population > 500 ? 6 : 3, (k, r) => k == 0 ? (Role.Innkeeper, r < 0.35, 30 + (int)(28 * r), Living.Inn, "innkeeper")
                        : k < 3 ? (Role.Servant, r < 0.6, 16 + (int)(18 * r), Living.Inn, "potboy")
                        : k == 3 ? (Role.Bard, r < 0.25, 20 + (int)(25 * r), Living.Play4Pay, "wandering singer")
                        : (Role.Pilgrim, r < 0.4, 22 + (int)(35 * r), Living.Rest, "pilgrim, resting on the way"));
                    break;
                case Structure.Church or Structure.Chapel or Structure.Cathedral:
                    Live(b, door, _buildings[b].What switch { Structure.Cathedral => 7, Structure.Church => 2, _ => 1 },
                         (k, r) => (k < 5 && k != 1 ? Role.Priest : Role.Servant, false, 26 + (int)(40 * r), Living.Altar, k == 1 ? "sexton" : _buildings[b].What == Structure.Cathedral && k == 0 ? "bishop" : "priest"));
                    break;
                default:
                    Staff(b, door);
                    break;
            }
        }

        // ---- places to be filled, the ones that need a certain somebody first
        int inhabitants = _people.Count;
        if (!farm && Place.Population >= 400) Watch(men);
        for (int b = 0; b < _buildings.Count; b++)
        {
            Spot? door = _doors[b], front = _fronts[b];
            switch (_buildings[b].What)
            {
                case Structure.Smithy:
                    Hire(men, front!, 2, Role.Smith, Living.Forge, k => k == 0 ? "smith" : "smith's journeyman");
                    break;
                case Structure.Windmill or Structure.Watermill:
                    Hire(men, door!, 1, Role.Craftsman, Living.Desk, _ => "miller");
                    Hire(men, front!, 1, Role.Labourer, Living.Haul, _ => "miller's man");
                    break;
                case Structure.Warehouse:
                    Hire(men, front!, 3, Role.Labourer, Living.Haul, _ => "porter");
                    Hire(men, door!, 1, Role.Merchant, Living.Desk, _ => "factor");
                    break;
                case Structure.MarketHall or Structure.Guildhall:
                    Hire(men, door!, 4, Role.Merchant, Living.Desk, k => k == 0 ? "master of the guild" : "merchant");
                    break;
                case Structure.TownHall:
                    Hire(men, door!, 7, Role.Merchant, Living.Desk, k => k == 0 ? "mayor" : k < 3 ? "alderman" : "clerk");
                    break;
                case Structure.Workshop:
                    // One more at the bench who has a home of his own.
                    Hire(men, FrontOf(b, 6), 1, Role.Craftsman, Living.Bench, _ => "journeyman " + CraftOf(b));
                    break;
                case Structure.Barn:
                    if (_fields.Count > 0 && NearestField(door!, b) is { } land) Hire(men, land, 1, Role.Farmer, Living.Field, _ => "farmhand");
                    break;
            }
        }
        for (int i = 0; i < _stalls.Count; i++)
        {
            string ware = Wares[(int)(H(i, 33) * Wares.Length)];
            Hire(H(i, 32) < 0.45 ? women : men, _stalls[i].Keeper, 1, Role.Merchant, Living.Stall, _ => "sells " + ware);
        }
        foreach (Spot q in _quays) Hire(men, q, 1, H((long)(q.X * 100), 34) < 0.5 ? Role.Sailor : Role.Fisher, Living.Quay, _ => q.Name == "the jetty" ? "fisherman" : "sailor");

        // Bread for a hundred and fifty, then the land, then whatever else hands can do.
        int left = men.Count;
        double onTheLand = _fields.Count == 0 ? 0 : farm ? 1 : Place.Kind == PlaceKind.Hamlet ? 0.8 : Math.Clamp(0.62 - 0.11 * Math.Log2(Math.Max(1, Place.Population / 600.0)), 0.08, 0.62);
        for (int i = 0; i < inhabitants; i++)
        {
            Citizen c = _people[i];
            if (c.Living != Living.House || c.Home < 0 || c.Trade is "keeps house" or "servant" || c.Trade.Contains(" at the ")) continue;
            Household home = _homes[c.Home];
            double roll = H(i, 35);
            bool rich = _buildings[home.Building].What.IsRich();
            if (rich && !c.Woman)
            {
                bool lord = Place.Kind >= PlaceKind.City && H(home.Building, 36) < 0.12;
                Employ(c, lord ? Role.Noble : Role.Merchant, lord ? Living.Leisure : Living.Desk, home.Door, lord ? "gentleman" : "merchant");
            }
            else if (!farm && H(i, 37) < 0.02 && Place.Population > 200) Employ(c, Role.Baker, Living.Bench, c.Front ?? home.Front, "baker");
            else if (roll < onTheLand * (c.Woman ? 0.6 : 1) && NearestField(c.House, i) is { } field) Employ(c, Role.Farmer, Living.Field, field, farm ? "farmer" : c.Woman ? "works on the land" : "husbandman");
            else if (c.Woman) Employ(c, H(i, 38) < 0.5 ? Role.Servant : Role.Craftsman, Living.Bench, c.Front ?? home.Front, Chores[(int)(H(i, 39) * Chores.Length)]);
            else if (roll < 0.72 || farm) Employ(c, Role.Craftsman, Living.Bench, c.Front ?? home.Front, Crafts[(int)(H(home.Building, 40) * Crafts.Length)]);
            else Employ(c, Role.Labourer, Living.Haul, c.Front ?? home.Front, Labours[(int)(H(i, 41) * Labours.Length)]);
        }

        // ---- those without a roof, and those with something to hide
        if (!farm && Place.Population >= 600 && _shelters.Count > 0 && _begging.Count > 0)
        {
            int poor = Math.Min((int)(inhabitants * 0.012) + 1, _shelters.Count * 2);
            _poor = poor;
            for (int k = 0; k < poor; k++)
            {
                Spot bed = _shelters[k % _shelters.Count];
                if (k >= _shelters.Count) bed = new Spot { X = bed.X + 0.9, Y = bed.Y + 0.5, Heading = bed.Heading + 0.4, Node = bed.Node, Building = bed.Building, Name = bed.Name };
                Citizen c = Enrol(-1, Role.Beggar, H(k, 42) < 0.35, 19 + (int)(50 * H(k, 43)), bed, _begging[k % _begging.Count], Living.Beg);
                c.Patrol = k;
                c.Trade = "has no roof over their head";
            }
        }
        if (!farm && Place.Population >= 500)
            for (int k = 0, want = (int)(inhabitants * 0.006) + 1; k < want; k++)
            {
                int i = (int)(H(k, 44) * inhabitants);
                Citizen c = _people[i];
                if (c.Living is Living.Haul or Living.Bench && c.Age < 45 && _buildings[_homes[c.Home].Building].What.IsHouse()) Employ(c, Role.Thief, Living.Steal, c.House, c.Trade + ", so they say");
            }

        Allot();
        TakeStock();
    }

    private Household At(int building, Spot door)
    {
        var home = new Household { Building = building, Door = door, Front = _fronts[building] ?? door };
        _homes.Add(home);
        return home;
    }

    private void Live(int building, Spot door, int many, Func<int, double, (Role, bool, int, Living, string)> who)
    {
        Household home = At(building, door);
        for (int k = 0; k < many; k++)
        {
            var (role, woman, age, living, trade) = who(k, H(building, 30, k));
            Citizen c = Enrol(_homes.Count - 1, role, woman, age, door, door, living);
            c.Trade = trade;
            // Where dozens live under one roof there is no room on the step for all of them.
            if (k < 6 && age >= Grown) c.Front = k == 0 ? home.Front : FrontOf(building, k);
            if (living == Living.Bench) c.Work = c.Front ?? door;
            home.Members.Add(c.Index);
        }
    }

    private Citizen Enrol(int home, Role role, bool woman, int age, Spot house, Spot work, Living living)
    {
        int i = _people.Count;
        var c = new Citizen { Index = i, Home = home, Role = role, Woman = woman, Age = age, Temper = TemperOf(i), House = house, Work = work, Living = living };
        _people.Add(c);
        return c;
    }

    private static void Employ(Citizen c, Role role, Living living, Spot work, string trade) => (c.Role, c.Living, c.Work, c.Trade) = (role, living, work, trade);

    /// <summary>Takes on whoever lives nearest and has nothing yet.</summary>
    private void Hire(Pool from, Spot work, int many, Role role, Living living, Func<int, string> trade)
    {
        for (int k = 0; k < many; k++)
        {
            if (from.Take(work.X, work.Y) is not { } c) return;
            Employ(c, role, living, k == 0 || work.Indoors ? work : Near(work, work.Building * 7L + k, 1.9), trade(k));
        }
    }

    /// <summary>A pair in the streets round the clock first, then two at every gate, then more pairs.</summary>
    private void Watch(Pool men)
    {
        int many = Math.Max(4, Place.Population / 220), gates = Place.Walled ? _gates.Count : 0, patrols = 0;
        var posts = new List<(int Post, int Shift, bool Gate)>();
        for (int s = 0; s < 3; s++) posts.Add((patrols, s, false));
        patrols++;
        for (int s = 0; s < 3; s++)
            for (int g = 0; g < gates; g++) posts.Add((g, s, true));
        while (posts.Count * 2 < many)
        {
            for (int s = 0; s < 3; s++) posts.Add((patrols, s, false));
            patrols++;
        }
        for (int k = 0; k * 2 + 1 < many && k < posts.Count && _ways.Count > 0; k++)
        {
            var (post, shift, gate) = posts[k];
            for (int side = 0; side < 2; side++)
            {
                Spot at = gate ? side == 0 ? _gates[post].A : _gates[post].B : On(Beat(post, 0, shift), 1 + side);
                if (men.Take(at.X, at.Y) is not { } c) return;
                Employ(c, side == 0 && !gate ? Role.Sergeant : Role.Guard, gate ? Living.Gate : Living.Patrol, at, side == 0 && !gate ? "sergeant of the watch" : "town guard");
                (c.Patrol, c.Shift, c.Side) = (post, shift, side);
            }
        }
    }

    private Spot? NearestField(Spot home, int who)
    {
        // Somewhere among the nearer ones: not everybody in a street ploughs the same strip.
        double best = double.MaxValue;
        Spot? spot = null;
        for (int tries = 0; tries < 14; tries++)
        {
            var (x, y, at) = _fields[(int)(H(who, 45, tries) * _fields.Count)];
            double d = (x - home.X) * (x - home.X) + (y - home.Y) * (y - home.Y);
            if (d < best) (best, spot) = (d, at[who % at.Length]);
        }
        return best < 1100.0 * 1100 ? Near(spot!, who, 7) : null;
    }

    /// <summary>
    /// Shares out what there is only so much of: turns at the well and the stalls, seats on the benches,
    /// friends to talk to. Everybody has a number in the queue and nobody two at once, so no two ever
    /// stand on one spot.
    /// </summary>
    private void Allot()
    {
        var churches = Doors(Structure.Church, Structure.Chapel, Structure.Cathedral);
        var inns = Doors(Structure.Inn);
        List<Spot>[] services = [inns, Doors(Structure.Bakery), Doors(Structure.Brewery), Doors(Structure.Bathhouse), Doors(Structure.Granary), Doors(Structure.Almshouse), Doors(Structure.Stables), Doors(Structure.Smithy)];
        var atWell = new int[_wells.Count];
        int shoppers = 0;
        foreach (Household h in _homes)
        {
            Spot? church = Nearest(churches, h.Door, 900), inn = Nearest(inns, h.Door, 420);
            int well = -1;
            double near = 260 * 260;
            for (int w = 0; w < _wells.Count; w++)
            {
                double dx = _wells[w][0].X - h.Door.X, dy = _wells[w][0].Y - h.Door.Y;
                if (dx * dx + dy * dy < near) (near, well) = (dx * dx + dy * dy, w);
            }
            bool market = _stalls.Count > 0 && Between(_stalls[_stalls.Count / 2].Keeper, h.Door) < 420;
            foreach (int i in h.Members)
            {
                Citizen c = _people[i];
                c.Church = church;
                if (c.Age > 15 && (c.Is(Temper.FondOfDrink) || c.Is(Temper.Sociable) || H(i, 46) < 0.25)) c.Tavern = inn;
            }
            h.Services = [.. services.Select(s => Nearest(s, h.Door, 170))];
            // One of each household goes for water and for bread.
            foreach (int i in h.Members)
                if (_people[i] is { Living: Living.House } c)
                {
                    h.Keeper = i;
                    if (h.Services[Where.Bakery - Where.Tavern] is { } baker && baker.Building != h.Building)
                    {
                        h.Bread = QueueAt(baker.Building, 4, 6.8, 11);
                        h.BreadTurn = h.Bread.Customers++;
                    }
                    if (h.Services[Where.Brewery - Where.Tavern] is { } brewer && brewer.Building != h.Building)
                    {
                        h.Ale = QueueAt(brewer.Building, 2, 15.3, 17.7);
                        h.AleTurn = h.Ale.Customers++;
                    }
                    if (well >= 0) (c.Well, c.WellTurn) = (well, atWell[well]++);
                    if (market) c.MarketTurn = shoppers++;
                    break;
                }
        }
        _shoppers = shoppers;
        _drawers = atWell;

        // Neighbours by the way they were counted: house by house.
        int circle = 0, seat = 0;
        foreach (Citizen c in _people)
        {
            if (c.Age < 14 || c.Is(Temper.Shy) || c.Living is Living.Gate or Living.Patrol or Living.Beg or Living.Steal or Living.Cloister) continue;
            (c.Circle, c.Seat) = (circle, seat);
            if (++seat == 3) (circle, seat) = (circle + 1, 0);
        }

        var taken = new bool[_benches.Count];
        foreach (Citizen c in _people)
        {
            if (c.Role is not (Role.Elder or Role.Pilgrim)) continue;
            int best = -1;
            double least = 320 * 320;
            for (int b = 0; b < taken.Length; b++)
            {
                double dx = _benches[b].X - c.House.X, dy = _benches[b].Y - c.House.Y, d = dx * dx + dy * dy;
                if (!taken[b] && d < least) (least, best) = (d, b);
            }
            if (best < 0) continue;
            taken[best] = true;
            c.Bench = _benches[best];
        }
        SetUpButts();

        List<Spot> Doors(params Structure[] which)
        {
            var found = new List<Spot>();
            for (int b = 0; b < _buildings.Count; b++) if (_doors[b] is { } d && which.Contains(_buildings[b].What)) found.Add(d);
            return found;
        }
        static Spot? Nearest(List<Spot> of, Spot to, double within) => of.Where(s => Between(s, to) < within).MinBy(s => Between(s, to));
    }

    private Spot[] _butts = [];

    /// <summary>A straw man in the field that most men have before their doors, and those who shoot at it on Sundays.</summary>
    private void SetUpButts()
    {
        const double Near = 120;
        bool Shoots(Citizen c) => !c.Woman && c.Age is > 15 and < 56 && c.Living is Living.Bench or Living.Forge or Living.Haul or Living.Field or Living.Quay;
        int best = -1, most = 5;
        for (int f = 0; f < _fields.Count; f += 1 + _fields.Count / 60)
        {
            var (x, y, _) = _fields[f];
            int many = _people.Count(c => Shoots(c) && Math.Abs(c.House.X - x) < Near && Math.Abs(c.House.Y - y) < Near);
            if (many > most) (most, best) = (many, f);
        }
        if (best < 0) return;
        var (bx, by, at) = _fields[best];
        double way = at[0].Heading, s = Math.Sin(way), k = Math.Cos(way);
        _butts = [.. Enumerable.Range(0, 6).Select(n => (n - 2.5) * 1.4).Select(aside => new Spot { X = bx + k * aside, Y = by - s * aside, Heading = way, Node = at[0].Node, Name = "the butts" })];
        short next = 0;
        foreach (Citizen c in _people)
            if (next < 24 && Shoots(c) && H(c.Index, 202) < 0.5 && Between(c.House, _butts[0]) < Near) c.Butt = next++;
    }

    private int _shoppers, _poor;
    private int[] _drawers = [];

    private Temper TemperOf(int i)
    {
        Temper t = Temper.None;
        // One or neither of each pair, so that nobody is both.
        (Temper, Temper)[] pairs = [(Temper.Cheerful, Temper.Gloomy), (Temper.Sociable, Temper.Shy), (Temper.Pious, Temper.Worldly), (Temper.Hardworking, Temper.Lazy),
                                    (Temper.Early, Temper.Late), (Temper.Generous, Temper.Greedy), (Temper.Brave, Temper.Timid), (Temper.HotTempered, Temper.Gentle)];
        for (int k = 0; k < pairs.Length; k++)
        {
            double roll = H(i, 47, k);
            t |= roll < 0.24 ? pairs[k].Item1 : roll < 0.48 ? pairs[k].Item2 : Temper.None;
        }
        if (H(i, 48) < 0.2) t |= Temper.FondOfDrink;
        if (H(i, 49) < 0.15) t |= Temper.Curious;
        if (H(i, 50) < 0.15) t |= Temper.Gossip;
        if (H(i, 51) < 0.12) t |= Temper.Restless;
        return t;
    }

    /// <summary>Hands not yet put to anything, by where they live.</summary>
    private sealed class Pool
    {
        private const double Cell = 70;
        private readonly Dictionary<(int, int), List<Citizen>> _at = new();
        public int Count { get; private set; }

        public void Add(Citizen c, Spot home)
        {
            var key = ((int)Math.Floor(home.X / Cell), (int)Math.Floor(home.Y / Cell));
            if (!_at.TryGetValue(key, out var here)) _at[key] = here = new();
            here.Add(c);
            Count++;
        }

        public Citizen? Take(double x, double y)
        {
            if (Count == 0) return null;
            int cx = (int)Math.Floor(x / Cell), cy = (int)Math.Floor(y / Cell);
            for (int ring = 0; ring < 14; ring++)
                for (int i = -ring; i <= ring; i++)
                    for (int j = -ring; j <= ring; j++)
                        if (Math.Max(Math.Abs(i), Math.Abs(j)) == ring && _at.TryGetValue((cx + i, cy + j), out var here) && here.Count > 0)
                        {
                            Citizen c = here[^1];
                            here.RemoveAt(here.Count - 1);
                            Count--;
                            return c;
                        }
            return null;
        }
    }
}
