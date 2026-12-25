using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What everybody does all day. Mondays to Saturdays there is work, on Sundays church and the tavern.</summary>
public sealed partial class TownLife
{
    /// <summary>A day being drawn up, one thing after another.</summary>
    private sealed class Itinerary(TownLife town)
    {
        public readonly List<Leg> Legs = new(24);
        public Spot Here = null!;
        /// <summary>When they are done with the last thing.</summary>
        public double Free;
        private double _pace, _speed;
        private float _lane;

        public void Begin(Spot at, double when, Doing doing, string why, double pace, double speed, double lane)
        {
            Legs.Clear();
            (Here, Free, _pace, _speed, _lane) = (at, when, pace, speed, (float)lane);
            Legs.Add(new Leg(when - 1, when - 1, at, at, Doing.Walk, doing, _lane, why));
        }

        public double Walk(Spot to, double speed = 0) => town.OnFoot(Here, to) / (speed > 0 ? speed : _speed) * _pace;
        public double Seconds(double seconds) => seconds * _pace;

        /// <summary>
        /// Off to do something, arriving at an hour if the way allows. Not if it would be all but over
        /// by the time they were there, unless it must be.
        /// </summary>
        public bool Go(Spot to, double arrive, double until, Doing then, string why, Doing going = Doing.Walk, bool must = false, double speed = 0, float lane = float.NaN)
        {
            double walk = ReferenceEquals(to, Here) ? 0 : Walk(to, speed);
            if (double.IsInfinity(walk))
            {
                if (!must) return false;
                walk = Between(Here, to) / (speed > 0 ? speed : _speed) * _pace;
            }
            double depart = Math.Max(Free, arrive - walk), there = depart + walk;
            if (!must && (there > until - 0.05 || there > arrive + 1.2 && arrive > 0)) return false;
            Legs.Add(new Leg(depart, there, Here, to, going, then, float.IsNaN(lane) ? _lane : lane, why));
            Here = to;
            Free = Math.Max(until, there);
            return true;
        }

        /// <summary>Straight there, and stay for so long.</summary>
        public bool Next(Spot to, double stay, Doing then, string why, Doing going = Doing.Walk, double speed = 0, float lane = float.NaN)
        {
            double walk = ReferenceEquals(to, Here) ? 0 : Walk(to, speed);
            return !double.IsInfinity(walk) && Go(to, 0, Free + walk + stay, then, why, going, false, speed, lane);
        }
    }

    /// <summary>
    /// The share of those who would be out of doors for whom there is room in the streets. In a village
    /// that is nearly everybody; a city of tall houses would otherwise stand shoulder to shoulder.
    /// </summary>
    private double Room => _room ??= Math.Clamp(1.1 * _ways.Count / Math.Max(1, People.Count), 0.12, 0.75);
    private double? _room;

    /// <summary>Whether they, together, go out this time.</summary>
    private bool Out(long who, int day, long what) => H(who, 58, day * 64L + what) < Room;

    private static readonly double[] MealFrom = [6.0, 11.1, 17.0], MealTo = [7.1, 12.8, 19.1];

    /// <summary>When a household cooks: at daybreak, before noon and at the end of the day, each by its own habit.</summary>
    private (double From, double To) Meal(int household, int which)
    {
        double late = (H(household, 60, which) - 0.5) * 0.9;
        return (MealFrom[which] + late, MealTo[which] + late);
    }

    /// <summary>The shifts of the watch: from, to. The last goes on into the next morning.</summary>
    private static readonly (double From, double To)[] Shifts = [(6, 14), (14, 22), (22, 30)];

    private void PlanDay(Citizen c, int day, double pace, Itinerary p)
    {
        int i = c.Index;
        double R(int what, int which = 0) => H(((long)day << 24) | (uint)i, what, which);
        double t0 = day * 24.0;
        double speed = 1.25 * (0.86 + 0.3 * H(i, 61)) * (c.Role is Role.Elder or Role.Beggar ? 0.72 : c.Age < 9 ? 0.8 : 1);
        double lane = 0.35 + 1.5 * H(i, 62);
        Trouble? trouble = TroubleOf(c, day);

        // ---- where three in the morning finds them
        if (c.Thief && TroubleOf(c, day - 1) is { Caught: true }) p.Begin(_gaol!, t0 + Dawn, Doing.Lie, "locked up for thieving", pace, speed, lane);
        else if (c.Living == Living.Beg) p.Begin(c.House, t0 + Dawn, Doing.Lie, "asleep, wrapped in rags", pace, speed, lane);
        else if (c.Shift == 2 && c.Living is (Living.Gate or Living.Patrol)) p.Begin(c.Work, t0 + Dawn, Doing.Guard, "on the night watch", pace, speed, lane);
        else p.Begin(c.House, t0 + Dawn, Doing.Lie, "asleep", pace, speed, lane);

        double wake = 5.9 + 0.8 * R(63) + (c.Is(Temper.Early) ? -0.7 : 0) + (c.Is(Temper.Late) ? 0.9 : 0) + (c.Is(Temper.Lazy) ? 0.5 : 0);
        Weekday week = WorldTime.WeekdayOf(day);
        bool sunday = week == Weekday.Sunday, market = week is Weekday.Wednesday or Weekday.Saturday;

        if (c.Age < 5) { p.Go(c.House, t0 + 6.5, t0 + 27, Doing.Sit, "too small to go out alone"); return; }

        switch (c.Living)
        {
            case Living.Gate: OnTheGate(c, day, p, t0); return;
            case Living.Patrol: OnPatrol(c, day, p, t0, trouble); return;
            case Living.Beg: Drift(c, day, p, t0, trouble, R); return;
            case Living.Steal: Prowl(c, day, p, t0, trouble, R); return;
            case Living.Cloister: InTheCloister(c, day, p, t0); return;
            case Living.Altar: AtTheAltar(c, day, p, t0, sunday, R); return;
        }

        if (sunday && c.Church != null && (c.Is(Temper.Pious) || R(64) < (c.Is(Temper.Worldly) ? 0.35 : 0.8)))
        {
            p.Go(c.Church, t0 + 8.7 + 0.35 * R(65), t0 + 11 + 0.1 * R(66), Doing.Kneel, "hearing mass");
            if (c.Circle >= 0) Chat(c, day, p, t0 + 11.2, t0 + 11.9, "talking after church", c.Church);
        }
        else if (!sunday && c.Church != null && c.Is(Temper.Pious) && R(64) < 0.4)
            p.Go(c.Church, t0 + wake + 0.4, t0 + wake + 1, Doing.Kneel, "at morning prayer");

        switch (c.Living)
        {
            case Living.House: KeepHouse(c, day, p, t0, sunday, R); break;
            case Living.Play: Play(c, day, p, t0, sunday, R); break;
            case Living.Rest: TakeTheAir(c, day, p, t0, R); break;
            case Living.Leisure: Promenade(c, day, p, t0, R); break;
            case Living.School: Study(c, day, p, t0, sunday, R); break;
            case Living.Play4Pay: Sing(c, p, t0, market || sunday, R); break;
            default: if (!sunday) Work(c, day, p, t0, wake, market, R); break;
        }
        Evening(c, day, p, t0, sunday, R);
    }

    // ---------------------------------------------------------------- work

    private void Work(Citizen c, int day, Itinerary p, double t0, double wake, bool market, Func<int, int, double> R)
    {
        double start = t0 + Math.Max(wake + 0.8, c.Role == Role.Baker ? 3.4 : 6.9) + (c.Is(Temper.Lazy) ? 0.8 : 0) - (c.Is(Temper.Hardworking) ? 0.3 : 0);
        double end = t0 + 17.2 + 0.7 * R(67, 0) + (c.Is(Temper.Hardworking) ? 0.9 : 0) - (c.Is(Temper.Lazy) ? 0.8 : 0);
        double noon = t0 + 11.9 + 0.5 * R(68, 0);
        bool far = Between(c.House, c.Work) > 170;
        void Dinner()
        {
            if (!far) p.Go(c.House, noon, noon + 0.8, Doing.Sit, "at dinner");
            else if (!c.Work.Indoors) p.Go(c.Work, noon, noon + 0.6, Doing.SitGround, "eating bread and cheese");
        }

        switch (c.Living)
        {
            case Living.Bench:
            {
                // A third of them have their bench out in the street; the others are heard and not seen.
                bool outside = H(c.Index, 69) < 0.5 * Room;
                Spot at = outside ? c.Work : c.House;
                Doing how = c.Trade is "spinner" or "lacemaker" or "seamstress" or "embroiderer" or "basket maker" or "cobbler" ? Doing.SitGround : c.Trade is "carpenter" or "cooper" or "wheelwright" or "tinker" or "joiner" or "locksmith" ? Doing.Hammer : Doing.Stand;
                if (c.Role == Role.Baker) (at, how) = (c.House, Doing.Stand);
                p.Go(at, start, noon - 0.1, how, "at work, a " + c.Trade);
                Dinner();
                if (R(70, 0) < 0.55 && Around(c.House.X, c.House.Y, 150, c.Index, day, 1) is >= 0 and var to)
                    p.Go(On(to, 0), noon + 1.1, noon + 1.25, Doing.Talk, "bringing somebody what they ordered", Doing.Carry);
                p.Go(at, noon + 1.6, end, how, "at work, a " + c.Trade);
                break;
            }
            case Living.Forge:
                p.Go(c.Work, start, noon, Doing.Hammer, "at the anvil");
                Dinner();
                p.Go(c.Work, noon + 1, end, Doing.Hammer, "at the anvil");
                break;
            case Living.Stall:
            {
                int stall = c.Work.Building;
                if (!market && H(stall, 71, day) > 0.5) { p.Go(c.House, noon, end, Doing.Sit, "making ready for the next market"); break; }
                p.Go(c.Work, t0 + 7.2 + 0.5 * R(72, 0), t0 + 16.3 + R(73, 0), Doing.Talk, "crying their wares");
                break;
            }
            case Living.Desk:
            {
                p.Go(c.Work, start + 0.8, noon, Doing.Stand, c.Trade == "miller" ? "minding the stones" : "over the accounts");
                Dinner();
                if (_stalls.Count > 0 && c.Role == Role.Merchant && R(74, 0) < 0.4)
                {
                    Counter s = _stalls[(int)(R(75, 0) * _stalls.Count)];
                    if (Between(s.Keeper, c.House) < 420) p.Go(On(Math.Max(0, s.Keeper.Node), 3 + c.Index % (3 * Rounds)), noon + 1, noon + 1.5, Doing.Talk, "talking business");
                }
                p.Go(c.Work, noon + 1.2, end - 0.4, Doing.Stand, c.Trade == "miller" ? "minding the stones" : "over the accounts");
                break;
            }
            case Living.Field:
            {
                p.Go(c.Work, start, noon, Doing.Sweep, "working in " + c.Work.Name);
                Dinner();
                p.Go(c.Work, noon + 0.7, end, Doing.Sweep, "working in " + c.Work.Name);
                break;
            }
            case Living.Haul:
            {
                // To and fro all day, loaded one way.
                Spot from = c.Work, to = Errand(c, day);
                for (int k = 0; k < 24 && p.Free < end - 0.3; k++)
                {
                    if (p.Free > noon && p.Free < noon + 0.9 && k > 0) p.Next(from, 0.6, Doing.SitGround, "resting their back");
                    double before = p.Free;
                    if (k == 0) p.Go(from, start, start + 0.05, Doing.Stand, "taking up a load");
                    else p.Next(from, 0.04 + 0.05 * R(76, k), Doing.Stand, "taking up a load");
                    p.Next(to, 0.04 + 0.05 * R(77, k), Doing.Stand, "setting down a load", Doing.Carry, 1.05);
                    if (p.Free <= before) break;
                }
                break;
            }
            case Living.Quay:
                p.Go(c.Work, start - 0.8, noon, H(c.Index, 78) < 0.4 ? Doing.Hammer : Doing.Stand, c.Role == Role.Fisher ? "seeing to the nets" : "working on the boat");
                if (R(79, 0) < 0.5 && c.Tavern != null) p.Go(c.Tavern, noon, noon + 1, Doing.Drink, "at the inn");
                p.Go(c.Work, noon + 1.2, end, Doing.Stand, c.Role == Role.Fisher ? "mending nets" : "waiting for the tide");
                break;
            case Living.Inn:
            {
                if (_wells.Count > 0 && c.Role == Role.Servant && c.Well >= 0) Draw(c, day, p, t0);
                Spot front = _fronts[c.House.Building] ?? c.House;
                p.Go(front, t0 + 8 + R(80, 0), t0 + 8.7 + R(80, 0), c.Role == Role.Servant ? Doing.Sweep : Doing.Stand, c.Role == Role.Servant ? "sweeping the step" : "looking who is about");
                p.Go(c.House, t0 + 10, t0 + 15, Doing.Stand, "serving at the inn");
                if (c.Role == Role.Innkeeper) p.Go(front, t0 + 16, t0 + 16.6, Doing.Talk, "greeting guests");
                p.Go(c.House, t0 + 17, t0 + 24, Doing.Stand, "serving at the inn");
                break;
            }
        }
    }

    /// <summary>Where a porter's loads go.</summary>
    private Spot Errand(Citizen c, int day)
    {
        if (c.Trade == "porter")
        {
            Spot? quay = _quays.Count == 0 ? null : _quays.Where((_, k) => k % 3 == c.Index % 3).DefaultIfEmpty(_quays[0]).MinBy(q => Between(q, c.Work));
            if (quay != null && Between(quay, c.Work) < 350) return On(Math.Max(0, quay.Node), 0);
            if (_stalls.Count > 0 && Between(_stalls[0].Keeper, c.Work) < 420) return On(Math.Max(0, _stalls[c.Index % _stalls.Count].Keeper.Node), 0);
        }
        int to = Around(c.Work.X, c.Work.Y, 130, c.Index, day, 2);
        return to < 0 ? c.House : On(to, 0);
    }

    // ---------------------------------------------------------------- at home and about

    private void KeepHouse(Citizen c, int day, Itinerary p, double t0, bool sunday, Func<int, int, double> R)
    {
        Spot front = c.Front ?? (c.Home >= 0 ? _homes[c.Home].Front : c.House);
        if (c.Well >= 0) Draw(c, day, p, t0);
        if (!sunday && R(81, 0) < 0.6 * Room) p.Go(front, t0 + 8 + 1.5 * R(82, 0), t0 + 8.6 + 1.5 * R(82, 0), Doing.Sweep, "sweeping the doorstep");
        if (c.MarketTurn >= 0 && !sunday) Shop(c, day, p, t0);
        var (from, to) = Meal(Math.Max(0, c.Home), 1);
        p.Go(c.House, t0 + from, t0 + to, Doing.Stand, "cooking dinner");
        if (c.Circle >= 0 && !c.Is(Temper.Hardworking)) Chat(c, day, p, t0 + 14, t0 + 15, c.Is(Temper.Gossip) ? "trading gossip" : "passing the time of day", c.House);
        else if (!sunday && R(83, 0) < 0.5 * Room) p.Go(front, t0 + 14, t0 + 15.6, Doing.Sweep, "beating out the rushes");
        var (supper, done) = Meal(Math.Max(0, c.Home), 2);
        p.Go(c.House, t0 + supper, t0 + done, Doing.Stand, "cooking supper");
    }

    /// <summary>Whose turn it is out of so many, on days before the first one too.</summary>
    private static long InTurn(long n, int all) => ((n % Math.Max(all, 1)) + Math.Max(all, 1)) % Math.Max(all, 1);

    /// <summary>Water, each in their turn: so many at a time, a quarter of an hour each, from six on.</summary>
    private void Draw(Citizen c, int day, Itinerary p, double t0)
    {
        Spot[] round = _wells[c.Well];
        const double Turn = 0.22;
        int turns = 26 * round.Length, all = _drawers[c.Well], mine = (int)InTurn(c.WellTurn + (long)day * 17, all);
        if (mine >= turns) return;
        double at = t0 + 6 + mine / round.Length * Turn;
        p.Go(round[mine % round.Length], at, at + Turn - 0.03, Doing.Stand, "drawing water");
        p.Next(c.House, 0.1, Doing.Stand, "bringing the water in");
    }

    private void Shop(Citizen c, int day, Itinerary p, double t0)
    {
        Weekday week = WorldTime.WeekdayOf(day);
        bool market = week is Weekday.Wednesday or Weekday.Saturday;
        const double Turn = 0.3;
        int places = _stalls.Count * 3, turns = places * (market ? 26 : 12), mine = (int)InTurn(c.MarketTurn + (long)day * 101, _shoppers);
        if (mine >= turns) return;
        Counter stall = _stalls[mine / 3 % _stalls.Count];
        if (!market && H(stall.Building, 71, day) > 0.5) return;
        double at = t0 + 8.2 + mine / places * Turn;
        p.Go(stall.Buyers[mine % 3], at, at + Turn - 0.04, H(mine, 84, day) < 0.5 ? Doing.Talk : Doing.Stand, H(mine, 85, day) < 0.4 ? "haggling" : "buying what the house needs");
    }

    /// <summary>With those of one's circle, somewhere near, at an hour that suits them all.</summary>
    private void Chat(Citizen c, int day, Itinerary p, double from, double to, string why, Spot near)
    {
        int node = Around(near.X, near.Y, 70, c.Circle + 1_000_000L, day, (int)(from % 24));
        if (node < 0) return;
        if (!Out(c.Circle + 1_000_000L, day, (long)(from % 24))) return;
        double at = from + (to - from) * 0.4 * H(c.Circle, 86, day);
        p.Go(On(node, Among(c)), at, to, Doing.Talk, why);
    }

    private void Play(Citizen c, int day, Itinerary p, double t0, bool sunday, Func<int, int, double> R)
    {
        bool school = c.Church != null && !c.Woman && H(c.Index, 87) < 0.18 && !sunday && c.Age > 7;
        if (school) p.Go(c.Church!, t0 + 8, t0 + 11, Doing.Sit, "learning letters from the priest");
        // The children of a few houses run together, from one end of the street to the other.
        long band = c.Home / 3 + 5_000_000L;
        for (int half = school ? 1 : 0; half < 2; half++)
        {
            double from = t0 + (half == 0 ? 8.6 : 13.6), to = t0 + (half == 0 ? 11.2 : 17.2);
            Spot home = c.House;
            if (!Out(band, day, half)) { p.Go(home, to - 1, to + 0.8, Doing.Sit, "playing indoors"); continue; }
            for (int k = 0; k < 14; k++)
            {
                int node = Around(home.X, home.Y, 60, band, day, half * 100 + k);
                if (node < 0) break;
                double at = from + (to - from) * (k + 0.5 * H(band, 88, k)) / 14 + 0.02 * R(89, half * 100 + k);
                int stand = 3 + (c.Index + k) % (3 * Rounds);
                p.Go(On(node, stand), at, at + 0.05, R(91, half * 100 + k) < 0.5 ? Doing.Cheer : Doing.Stand, "at play", R(92, half * 100 + k) < 0.7 ? Doing.Run : Doing.Walk, speed: 2.4);
            }
            p.Go(c.House, to, to + 0.8, Doing.Sit, half == 0 ? "at dinner" : "at supper");
        }
    }

    private void TakeTheAir(Citizen c, int day, Itinerary p, double t0, Func<int, int, double> R)
    {
        if (c.Bench is { } bench)
        {
            p.Go(bench, t0 + 9 + R(93, 0), t0 + 11.6, Doing.Sit, "sitting in the sun");
            p.Go(c.House, t0 + 12, t0 + 13, Doing.Sit, "at dinner");
            p.Go(bench, t0 + 14 + R(94, 0), t0 + 16.8 + R(95, 0), Doing.Sit, "watching the world go by");
        }
        else
        {
            if (Around(c.House.X, c.House.Y, 90, c.Index, day, 3) is >= 0 and var to) p.Go(On(to, 0), t0 + 10 + R(93, 0), t0 + 10.4 + R(93, 0), Doing.Stand, "stretching their legs");
            p.Go(c.House, t0 + 11.5, t0 + 14, Doing.Sit, "at dinner");
            if (c.Circle >= 0) Chat(c, day, p, t0 + 15, t0 + 16.2, "telling how it used to be", c.House);
        }
    }

    private void Promenade(Citizen c, int day, Itinerary p, double t0, Func<int, int, double> R)
    {
        // A turn about the square, a visit, and another turn when it is cooler. Families walk together.
        long party = c.Home + 7_000_000L;
        for (int half = 0; half < 2; half++)
        {
            double from = t0 + (half == 0 ? 10 : 15.6) + 0.5 * H(party, 96, day * 2 + half);
            Spot near = Between(c.House, Middle) < 500 ? Middle : c.House;
            for (int k = 0; k < 4; k++)
            {
                int node = Around(near.X, near.Y, 70, party, day, half * 10 + k);
                if (node >= 0) p.Go(On(node, 3 + (c.Home % Rounds) * 3 + c.Index % 3), k == 0 ? from : 0, k == 0 ? from + 0.2 : p.Free + 0.8, k % 2 == 0 ? Doing.Talk : Doing.Stand, "taking a turn about the town");
            }
            p.Go(c.House, p.Free, p.Free + 1.4, Doing.Sit, half == 0 ? "at dinner" : "receiving guests");
        }
    }

    private Spot? _middle;
    private Spot Middle => _middle ??= On(Math.Max(0, _ways.Nearest(0, 0, 300).Node), 0);

    private void Study(Citizen c, int day, Itinerary p, double t0, bool sunday, Func<int, int, double> R)
    {
        if (!sunday) p.Go(c.House, t0 + 7, t0 + 11, Doing.Sit, "at lectures");
        Chat(c, day, p, t0 + 11.3, t0 + 12.4, c.Role == Role.Student ? "disputing the lecture" : "talking with colleagues", c.House);
        p.Go(c.House, t0 + 12.7, t0 + (sunday ? 14 : 16), Doing.Sit, "over a book");
        if (c.Role == Role.Student && R(97, 0) < 0.6 && c.Circle >= 0) Chat(c, day, p, t0 + 16.4, t0 + 18, "putting off going back to their books", Middle);
    }

    private void Sing(Citizen c, Itinerary p, double t0, bool crowd, Func<int, int, double> R)
    {
        if (crowd || R(98, 0) < 0.5)
            for (int k = 0; k < 3; k++)
                if (Around(Middle.X, Middle.Y, 40, c.Index, (long)t0, k) is >= 0 and var node)
                    p.Go(On(node, 0), t0 + 10 + 2.1 * k, t0 + 11.4 + 2.1 * k, Doing.Stand, "singing for pennies");
        p.Go(_fronts[c.House.Building] ?? c.House, t0 + 18, t0 + 19.5, Doing.Stand, "tuning up by the inn door");
        p.Go(c.House, t0 + 19.7, t0 + 23.5, Doing.Stand, "singing at the inn");
    }

    private void Evening(Citizen c, int day, Itinerary p, double t0, bool sunday, Func<int, int, double> R)
    {
        if (c.Age < 14 || c.Living is Living.Inn or Living.Play4Pay) { p.Go(c.House, Math.Max(p.Free, t0 + 17.5), t0 + 26.9, Doing.Lie, c.Age < 14 ? "in bed" : "asleep", must: true); return; }
        if (sunday && c.Circle >= 0 && R(100, 0) < 0.5) Chat(c, day, p, t0 + 14.2, t0 + 16.4, "making the most of Sunday", c.House);
        if (c.Living != Living.House) p.Go(c.House, t0 + 17.8 + 0.6 * R(101, 0), t0 + 19, Doing.Sit, "at supper");
        double thirst = (c.Is(Temper.FondOfDrink) ? 0.75 : 0) + (c.Is(Temper.Sociable) ? 0.2 : 0) + (sunday ? 0.2 : 0) + (c.Is(Temper.Pious) ? -0.15 : 0) + 0.06;
        double bed = t0 + 21 + 1.2 * R(102, 0) + (c.Is(Temper.Late) ? 1 : 0) - (c.Is(Temper.Early) ? 0.6 : 0);
        if (c.Tavern != null && R(103, 0) < thirst)
        {
            // The first few find room at the door; the rest are inside, where the noise comes from.
            int place = (int)(R(104, 0) * 14);
            Spot seat = place < 4 && c.Tavern.Node >= 0 ? By(c.Tavern.Building, place * 1.1 - 4.6, 7.2 + 0.3 * place, 0.5 - place * 0.4, "the inn") : c.Tavern;
            seat = _tables.GetOrAdd((c.Tavern.Building, place < 4 ? place : 4), seat);
            p.Go(seat, t0 + 19.3 + 0.8 * R(105, 0), bed + 0.8, Doing.Drink, "drinking at the inn");
        }
        else if (c.Circle >= 0 && R(106, 0) < 0.3) Chat(c, day, p, t0 + 19.4, t0 + 20.4, "enjoying the evening", c.House);
        p.Go(c.House, bed, t0 + 26.9, Doing.Lie, "asleep", must: true);
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), Spot> _tables = new();

    // ---------------------------------------------------------------- those who serve God

    private void InTheCloister(Citizen c, int day, Itinerary p, double t0)
    {
        // The same hours every day of the year, and twice a day out into the air, two by two.
        int pair = c.Index / 2;
        for (int half = 0; half < 2; half++)
        {
            double from = t0 + (half == 0 ? 9.6 : 15.2) + 0.7 * H(pair, 110, day * 2 + half);
            for (int k = 0; k < 3; k++)
            {
                int node = Around(c.House.X, c.House.Y, 90, pair + 9_000_000L, day, half * 10 + k);
                if (node >= 0) p.Go(On(node, 1 + c.Index % 2), k == 0 ? from : 0, k == 0 ? from + 0.05 : p.Free + 0.5, k == 1 ? Doing.Kneel : Doing.Stand, "walking and telling beads", lane: c.Index % 2 == 0 ? 0.45f : -0.45f);
            }
            p.Go(c.House, p.Free, p.Free + 2, Doing.Kneel, "singing the office", must: true);
        }
        p.Go(c.House, t0 + 19, t0 + 26.9, Doing.Lie, "asleep until matins", must: true);
    }

    private void AtTheAltar(Citizen c, int day, Itinerary p, double t0, bool sunday, Func<int, int, double> R)
    {
        Spot front = _fronts[c.House.Building] ?? c.House;
        if (sunday) p.Go(front, t0 + 8.1, t0 + 8.7, c.Role == Role.Servant ? Doing.Sweep : Doing.Talk, c.Role == Role.Servant ? "sweeping the porch" : "greeting the parish");
        p.Go(c.House, t0 + 8.8, t0 + 11, Doing.Kneel, sunday ? "saying mass" : "at prayer");
        if (!sunday && Around(c.House.X, c.House.Y, 200, c.Index, day, 4) is >= 0 and var sick) p.Go(On(sick, 0), t0 + 13.5 + R(111, 0), t0 + 14.3 + R(111, 0), Doing.Talk, "visiting the sick");
        p.Go(front, t0 + 15.6 + R(112, 0), t0 + 16.3 + R(112, 0), c.Role == Role.Servant ? Doing.Sweep : Doing.Stand, c.Role == Role.Servant ? "sweeping the porch" : "taking the air by the door");
        p.Go(c.House, t0 + 17, t0 + 26.9, Doing.Lie, "at evening prayer, and then to bed", must: true);
    }
}
