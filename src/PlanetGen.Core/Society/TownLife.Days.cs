using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What everybody does all day. Mondays to Saturdays there is work, on Sundays church and the tavern.</summary>
public sealed partial class TownLife
{
    /// <summary>
    /// The share of those who would be out of doors for whom there is room in the streets. In a village
    /// that is nearly everybody; a city of tall houses would otherwise stand shoulder to shoulder.
    /// </summary>
    private double Room => _room ??= Math.Clamp(1.1 * _ways.Count / Math.Max(1, People.Count), 0.12, 0.75);
    private double? _room;

    /// <summary>The share of what is done on doorsteps that is not done indoors for want of room.</summary>
    private double Doorsteps => 0.85 * Room;

    /// <summary>Whether they, together, go out this time.</summary>
    private bool Out(long who, int day, long what) => H(who, 58, day * 64L + what) < Room;

    private static readonly double[] MealFrom = [6.0, 11.1, 17.0], MealTo = [7.1, 12.8, 19.1];

    /// <summary>When a household cooks: at daybreak, before noon and at the end of the day, each by its own habit.</summary>
    private (double From, double To) Meal(int household, int which)
    {
        double late = (H(household, 60, which) - 0.5) * 0.9;
        return (MealFrom[which] + late, MealTo[which] + late);
    }

    /// <summary>When it sits down to what has been cooked, all of them together.</summary>
    private double TableAt(Itinerary p, int which) => p.T0 + Meal(Math.Max(0, p.Who.Home), which).To - 0.7;

    /// <summary>The shifts of the watch: from, to. The last goes on into the next morning.</summary>
    private static readonly (double From, double To)[] Shifts = [(6, 14), (14, 22), (22, 30)];

    private void PlanDay(Citizen c, int day, double pace, Itinerary p)
    {
        int i = c.Index;
        p.Of(c, day);
        double t0 = p.T0;
        double speed = 1.25 * (0.86 + 0.3 * H(i, 61)) * (c.Role is Role.Elder or Role.Beggar ? 0.72 : c.Age < Grown ? 0.68 + 0.025 * c.Age : 1);
        double lane = 0.35 + 1.5 * H(i, 62);
        Trouble? trouble = TroubleOf(c, day);

        // ---- where three in the morning finds them
        if (c.Thief && TroubleOf(c, day - 1) is { Caught: true }) p.Begin(_gaol!, t0 + Dawn, Doing.Lie, "locked up for thieving", pace, speed, lane);
        else if (c.Living == Living.Beg) p.Begin(c.House, t0 + Dawn, Doing.Lie, "asleep, wrapped in rags", pace, speed, lane);
        else if (c.Shift == 2 && c.Living is (Living.Gate or Living.Patrol)) p.Begin(c.Work, t0 + Dawn, Doing.Guard, "on the night watch", pace, speed, lane);
        else p.Begin(c.House, t0 + Dawn, Doing.Lie, "asleep", pace, speed, lane);

        if (c.Age < FirstOut)
        {
            p.Free = t0 + 6.4 + 0.5 * p.R(63);
            p.Fill(c.Age < 3 ? Small.Cradle : Small.Toddler, c.House, t0 + 19 + 0.5 * p.R(64), 0.75);
            p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);
            return;
        }

        switch (c.Living)
        {
            case Living.Gate: OnTheGate(c, day, p, t0); return;
            case Living.Patrol: OnPatrol(c, day, p, t0, trouble); return;
            case Living.Beg: Drift(c, day, p, t0, trouble); return;
            case Living.Steal: Prowl(c, day, p, t0, trouble); return;
            case Living.Cloister: InTheCloister(c, p); return;
            case Living.Altar: AtTheAltar(c, p); return;
            case Living.Play: Childhood(c, day, pace, p, t0); return;
            case Living.Apprentice: LearnTrade(c, day, p, t0); return;
            case Living.Urchin: RunWild(c, day, p, t0); return;
        }

        bool baker = c.Role == Role.Baker && !p.Sunday;
        double wake = t0 + (baker ? 3.2 + 0.4 * p.R(63) : 5.9 + 0.8 * p.R(63) + (c.Is(Temper.Early) ? -0.7 : 0) + (c.Is(Temper.Late) ? 0.9 : 0) + (c.Is(Temper.Lazy) ? 0.5 : 0));
        double bed = t0 + (baker ? 20 + 0.5 * p.R(102) : 21 + 1.2 * p.R(102) + (c.Is(Temper.Late) ? 1 : 0) - (c.Is(Temper.Early) ? 0.6 : 0));
        if (p.Sunday && c.Church != null && (c.Is(Temper.Pious) || p.R(64) < (c.Is(Temper.Worldly) ? 0.35 : 0.8))) HearMass(c, p, wake);
        switch (c.Living)
        {
            case Living.House: KeepHouse(c, p, wake); break;
            case Living.Rest: TakeTheAir(c, p, wake); break;
            case Living.Leisure: Promenade(c, p, wake); break;
            case Living.School: Study(c, p, wake); break;
            case Living.Play4Pay: Sing(c, p, wake); break;
            case Living.Inn: KeepTheInn(c, p, wake); break;
            case Living.Haul when !p.Sunday: Haul(c, p, wake); break;
            default:
                if (p.Sunday) RestOnSunday(c, p, wake);
                else Work(c, p, wake);
                break;
        }
        Evening(c, p, bed);
    }

    // ---------------------------------------------------------------- what every day has

    /// <summary>For each of <see cref="Hours.Rising"/>, how many of the others are thought more needful.</summary>
    private static readonly int[] Spared = [0, 3, 6, 4, 2, 1, 7, 5];

    /// <summary>From the bed to the door by an hour, and up in time for that.</summary>
    private static void Rise(Itinerary p, double wake, double until)
    {
        if (p.Legs.Count > 1) return;
        double from = p.Free = Math.Max(p.Free, Math.Min(wake, until - 0.4));
        int n = Math.Clamp((int)((until - from) / 0.115), 1, Spared.Length), done = 0;
        for (int k = 0; k < Spared.Length; k++)
            if (Spared[k] < n) p.One(Hours.Rising[k], p.Who.House, from + (until - from) * ++done / n);
    }

    /// <summary>At their own table, from an hour or whenever they get there.</summary>
    private static void Table(Itinerary p, double from, double until)
    {
        Spot home = p.Who.House;
        double back = Math.Max(from, p.Free + p.Walk(home));
        if (!(until - back > 0.25)) return;
        p.Free = Math.Max(p.Free, from - p.Walk(home));
        p.One(Hours.BeforeTable, home, back + 0.18 * (until - back));
        p.One(Hours.Dinner, home, back + 0.7 * (until - back));
        p.One(Hours.AfterTable, home, until);
    }

    private void HearMass(Citizen c, Itinerary p, double wake)
    {
        double at = p.T0 + 8.7 + 0.35 * p.R(65), leave = at - p.Walk(c.Church!);
        if (double.IsInfinity(leave)) return;
        Rise(p, wake, Math.Min(leave, wake + 1.2));
        if (!p.Go(c.Church!, at, at + 0.6, Doing.Kneel, "hearing mass")) return;
        p.Fill(Hours.Mass, c.Church!, p.T0 + 11.05 + 0.2 * p.R(66), 0.7);
        if (c.Circle >= 0) Chat(c, p, p.T0 + 11.3, p.T0 + 11.9, Hours.AfterChurch, c.Church!);
    }

    private void Evening(Citizen c, Itinerary p, double bed)
    {
        if (c.Living == Living.Inn) { p.Go(c.House, 0, p.T0 + 26.9, Doing.Lie, "asleep", must: true); return; }
        double supper = TableAt(p, 2);
        p.Fill(Hours.DayEnd, c.House, supper, 0.35, Hours.DayEnd, 0.3);
        p.One(Hours.Supper, c.House, Math.Max(supper, p.Free) + 0.45);
        if (c.Front != null && p.R(108) < (p.Sunday ? 0.3 : 0.6) * Room * Room) p.Fill(Hours.Dusk, c.Front, p.Free + 0.5 + 0.5 * p.R(109), 0.4);
        double thirst = (c.Is(Temper.FondOfDrink) ? 0.75 : 0) + (c.Is(Temper.Sociable) ? 0.2 : 0) + (p.Sunday ? 0.2 : 0) + (c.Is(Temper.Pious) ? -0.15 : 0) + 0.06, night = bed - 0.45;
        bool out_ = false;
        if (c.Tavern != null && p.R(103) < thirst)
        {
            // The first few find room at the door; the rest are inside, where the noise comes from.
            int place = (int)(p.R(104) * 14);
            Spot seat = place < 4 && c.Tavern.Node >= 0 ? By(c.Tavern.Building, place * 1.1 - 4.6, 7.2 + 0.3 * place, 0.5 - place * 0.4, "the inn") : c.Tavern;
            seat = _tables.GetOrAdd((c.Tavern.Building, place < 4 ? place : 4), seat);
            double from = p.T0 + 19.3 + 0.8 * p.R(105);
            if (from - p.Walk(seat) > p.Free + 0.2) p.One(Hours.Evenings, c.House, from - p.Walk(seat));
            out_ = p.Take(Hours.AtTheInn, out Bit bit) && p.Go(seat, from, from + 0.5, bit.How, bit.What);
            if (out_)
            {
                p.Fill(Hours.AtTheInn, seat, bed, 0.55);
                p.Do(new Bit("saying one more, and then home", Doing.Drink), seat, p.Free + 0.3);
                night = p.Free + p.Walk(c.House) + 0.35;
                p.One(Hours.LateHome, c.House, night - 0.18);
                p.One(Hours.Night[^1], c.House, night);
            }
        }
        else if (c.Circle >= 0 && p.R(106) < 0.3) Chat(c, p, p.T0 + 19.4, p.T0 + 20.4, Hours.Chatting, c.House);
        if (!out_)
        {
            if ((c.Facts & If.Unwed) != 0 && p.R(107) < 0.2) p.Do(new Bit(CourtingToday(p), Doing.Talk, Where.Step), c.House, p.Free + 0.4);
            p.Fill(Hours.Evenings, c.House, night, 0.5, Hours.Evenings, 0.45);
            p.Each(Hours.Night, c.House, Math.Max(bed, p.Free + 0.35));
        }
        p.Go(c.House, 0, p.T0 + 26.9, Doing.Lie, "asleep", must: true);
    }

    private static string CourtingToday(Itinerary p) => p.Take(Hours.Courting, out Bit bit) ? bit.What : "talking by the well with somebody";

    private readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), Spot> _tables = new();

    // ---------------------------------------------------------------- work

    private void Work(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0;
        bool baker = c.Role == Role.Baker;
        double start = Math.Max(wake + 0.8, t0 + (baker ? 3.9 : 6.9)) + (c.Is(Temper.Lazy) ? 0.8 : 0) - (c.Is(Temper.Hardworking) ? 0.3 : 0);
        double end = t0 + 17.2 + 0.7 * p.R(67) + (c.Is(Temper.Hardworking) ? 0.9 : 0) - (c.Is(Temper.Lazy) ? 0.8 : 0);
        Spot at = c.Work;
        Pack steps = c.Craft?.Steps ?? Livings.Housework;
        switch (c.Living)
        {
            case Living.Bench:
                // A few have their bench out in the street; the others are heard and not seen.
                if (baker || !AtTheDoor(c)) at = c.Work.Building == c.House.Building ? c.House : _doors[c.Work.Building] ?? c.House;
                break;
            case Living.Stall:
                if (Shut(c.Work.Building, p.Day, p.Market)) (at, steps) = (c.House, Trade.StallShut);
                else (start, end) = (t0 + 7.2 + 0.5 * p.R(72), t0 + 16.3 + p.R(73));
                break;
            case Living.Desk: (start, end) = (start + 0.6, end - 0.4); break;
            case Living.Quay: start -= 0.8; break;
            case Living.Field:
                steps = Livings.OnTheLand(c.Work.Name, SeasonOf(p.Day));
                // Too far to be there and back: there is enough to do about the house.
                if (!(OnFoot(c.House, c.Work) < 1e9) || p.Walk(c.Work) > 1.4) (at, steps) = (c.House, Livings.Yard);
                break;
        }

        double way = p.Walk(at);
        if (double.IsInfinity(way)) (at, way) = (c.House, 0);
        Rise(p, wake, Math.Max(start - way, wake + 0.6));
        if (c.Church != null && c.Is(Temper.Pious) && p.R(64) < 0.4 && p.Walk(c.Church) is < 0.6 and var pray)
            p.Go(c.Church, 0, p.Free + pray + 0.35, Doing.Kneel, "at morning prayer");
        if (Feast(p.Day)) end = TableAt(p, 1);

        const double Each = 0.6;
        Pack between = c.Living is Living.Bench or Living.Forge ? Hours.InTheShop : Hours.Pauses;
        double noon = TableAt(p, 1);
        bool far = way > 0.55;
        if (p.R(245) < 0.3)
        {
            p.Fill(steps, at, p.Free + (noon - p.Free) * (0.35 + 0.3 * p.R(246)), Each, between, 0.28);
            p.Errand(Hours.Errands, noon - 0.2, 0.15);
        }
        p.Fill(steps, at, noon, Each, between, 0.28);
        if (!far) Table(p, noon, noon + 0.9);
        else
        {
            if (c.Living == Living.Quay && c.Tavern != null && p.R(79) < 0.5 && p.Take(Hours.AtTheInn, out Bit mug)) p.Go(c.Tavern, noon, noon + 0.9, mug.How, mug.What);
            else p.One(Hours.Afield, at, noon + 0.4);
        }
        if (Feast(p.Day)) { AtTheFair(c, p); return; }

        if (c.Role == Role.Merchant && _stalls.Count > 0 && p.R(74) < 0.4)
        {
            Counter s = _stalls[(int)(p.R(75) * _stalls.Count)];
            if (Between(s.Keeper, c.House) < 420) p.Go(On(Math.Max(0, s.Keeper.Node), 3 + c.Index % (3 * Rounds)), noon + 1, noon + 1.5, Doing.Talk, "talking business");
        }
        else if (c.Craft != null && p.R(70) < 0.5) p.Errand(c.Craft.Brings, end - 1, 0.15);
        if (p.R(247) < 0.35)
        {
            p.Fill(steps, at, p.Free + (end - p.Free) * (0.35 + 0.3 * p.R(248)), Each, between, 0.28);
            p.Errand(Hours.Errands, end - 0.2, 0.15);
        }
        p.Fill(steps, at, end, Each, between, 0.28);
    }

    /// <summary>To and fro all day, loaded one way.</summary>
    private void Haul(Citizen c, Itinerary p, double wake)
    {
        double start = Math.Max(wake + 0.8, p.T0 + 6.9) + (c.Is(Temper.Lazy) ? 0.8 : 0) - (c.Is(Temper.Hardworking) ? 0.3 : 0);
        double end = p.T0 + 17.2 + 0.7 * p.R(67) + (c.Is(Temper.Hardworking) ? 0.9 : 0) - (c.Is(Temper.Lazy) ? 0.8 : 0), noon = TableAt(p, 1);
        Spot from = c.Work, to = LoadsTo(c, p.Day);
        // Not by the long way round, over some bridge.
        for (int k = 0; k < 3 && !(p.Walk(from, to) < 0.8); k++) to = Around(from.X, from.Y, 60 - 20 * k, c.Index, p.Day, 5 + k) is >= 0 and var node ? On(node, 0) : c.House;
        double way = p.Walk(from);
        if (double.IsInfinity(way)) return;
        Rise(p, wake, Math.Max(start - way, wake + 0.6));
        var (up, down) = Livings.LoadsOf(c.Trade);
        bool eaten = false, feast = Feast(p.Day);
        // With a short way to go they take their time at both ends of it.
        double stay = Math.Max(0.12, 0.38 - p.Walk(from, to));
        for (int k = 0; k < 30 && p.Free < (feast ? noon : end) - 0.3; k++)
        {
            double before = p.Free;
            if (!eaten && p.Free > noon - 0.3)
            {
                eaten = true;
                if (way < 0.55) Table(p, noon, noon + 0.8);
                else p.One(Hours.Afield, from, p.Free + p.Walk(from) + 0.5);
                continue;
            }
            p.One(up, from, p.Free + p.Walk(from) + stay + 0.08 * p.R(76, k));
            if (p.R(249, k) < 0.4) p.One(p.R(250, k) < 0.5 ? Hours.Pauses : up, from, p.Free + 0.2);
            if (p.Take(down, out Bit bit)) p.Next(to, stay + 0.08 * p.R(77, k), bit.How, bit.What, Doing.Carry, 1.05);
            if (p.R(251, k) < 0.3) p.One(down, to, p.Free + 0.2);
            if (p.Free <= before) break;
        }
        if (feast) AtTheFair(c, p);
    }

    /// <summary>Where a porter's loads go.</summary>
    private Spot LoadsTo(Citizen c, int day)
    {
        if (c.Trade == "porter")
        {
            Spot? quay = _quays.Count == 0 ? null : _quays.Where((_, k) => k % 3 == c.Index % 3).DefaultIfEmpty(_quays[0]).MinBy(q => Between(q, c.Work));
            if (quay != null && Between(quay, c.Work) < 150) return On(Math.Max(0, quay.Node), 0);
            if (_stalls.Count > 0 && _stalls[c.Index % _stalls.Count].Keeper is var stall && Between(stall, c.Work) < 150) return On(Math.Max(0, stall.Node), 0);
        }
        int to = Around(c.Work.X, c.Work.Y, 110, c.Index, day, 2);
        return to < 0 ? c.House : On(to, 0);
    }

    private void KeepTheInn(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0;
        bool serves = c.Role == Role.Servant;
        Spot front = c.Front ?? c.House;
        Pack work = c.Craft?.Steps ?? Livings.Serving;
        Rise(p, wake, wake + 0.8);
        if (serves && c.Well >= 0) FetchWater(c, p, work);
        double out_ = t0 + 8.2 + p.R(80);
        p.Fill(work, c.House, out_, 0.6);
        p.Go(front, out_, out_ + 0.5, serves ? Doing.Sweep : Doing.Stand, serves ? "sweeping the step" : "looking who is about");
        double noon = t0 + 14 + 0.5 * p.R(81);
        p.Fill(work, c.House, noon, 0.65, Hours.Pauses, 0.15);
        Table(p, noon, noon + 0.6);
        if (serves) p.Errand(Hours.Errands, t0 + 16, 0.15);
        else
        {
            p.Fill(work, c.House, t0 + 16, 0.6);
            p.Go(front, t0 + 16, t0 + 16.6, Doing.Talk, "greeting guests");
        }
        p.Fill(work, c.House, t0 + 18, 0.7);
        p.One(Hours.Supper, c.House, t0 + 18.4);
        p.Fill(work, c.House, t0 + 23.2, 0.7);
        p.Each(Hours.Night, c.House, t0 + 23.8);
    }

    // ---------------------------------------------------------------- at home and about

    private void KeepHouse(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0, dinner = TableAt(p, 1), supper = TableAt(p, 2), cook = Math.Min(t0 + Meal(Math.Max(0, c.Home), 1).From, dinner - 0.6);
        bool serves = c.Role == Role.Servant && c.Trade != "keeps house", up = false;
        Pack own = serves ? Livings.Serving : Livings.Week[(int)WorldTime.WeekdayOf(p.Day)];
        void Busy(double until)
        {
            if (!up) Rise(p, wake, Math.Min(until, wake + 0.95));
            up = true;
            p.Fill(own, c.House, until, 0.55, Livings.Housework, 0.5);
        }

        // Whatever has its hour, one after the other: the well, a stall, the baker's door.
        Household? home = c.Home < 0 ? null : _homes[c.Home];
        bool keeper = home?.Keeper == c.Index;
        var water = WaterAt(c, p.Day);
        var stall = p.Sunday ? null : ShopAt(c, p);
        var later = stall?.At > dinner ? stall : null;
        if (later != null) stall = null;
        var bread = keeper && !p.Sunday ? TurnAt(home!.Bread, home.BreadTurn, p.Day) : null;
        for (int k = 0; k < 3; k++)
        {
            double a = water?.At ?? double.MaxValue, b = stall?.At ?? double.MaxValue, d = bread?.At ?? double.MaxValue, at = Math.Min(a, Math.Min(b, d));
            // Who comes home from the market with half an hour to spare can still have dinner ready.
            if (at > (at == b ? dinner - StallsATrip * StallTurn - 0.3 : cook - 0.2)) break;
            Spot there = at == a ? water!.Value.There : at == b ? BuyerAt(stall!.Value.Place, 0).At : bread!.Value.There;
            Busy(at - p.Walk(c.House, there));
            if (at == a)
            {
                if (p.Go(there, at, at + WellTurn - 0.03, Doing.Stand, "drawing water")) p.Next(c.House, 0.1, Doing.Stand, "bringing the water in");
                water = null;
            }
            else if (at == b)
            {
                GoShopping(p, stall!.Value);
                stall = null;
            }
            else
            {
                p.Go(there, at, at + Queue.Turn - 0.03, Doing.Stand, "queueing for a warm loaf");
                bread = null;
            }
        }
        if (!up) Busy(Math.Min(wake + 0.95, cook));
        if (!p.Sunday && p.R(81) < 0.3)
        {
            Busy(p.Free + (cook - p.Free) * 0.5);
            p.Errand(Hours.Errands, cook - 0.1, 0.15);
        }
        Busy(cook);
        if (serves) Busy(dinner);
        else p.Fill(Livings.Cooking, c.House, dinner, 0.33);
        Table(p, dinner, dinner + 0.9);

        // ---- after noon
        if (Feast(p.Day)) AtTheFair(c, p);
        else if (p.Sunday) Idle(c, p);
        else
        {
            void Market()
            {
                Busy(later!.Value.At - p.Walk(BuyerAt(later.Value.Place, 0).At));
                GoShopping(p, later.Value);
                later = null;
            }
            if (later?.At < t0 + 15) Market();
            if (p.Free < t0 + 14.2)
            {
                Busy(t0 + 14.1);
                if (c.Circle >= 0 && !c.Is(Temper.Hardworking)) Chat(c, p, t0 + 14, t0 + 15, Hours.Chatting, c.House);
            }
            if (later != null) Market();
            if (keeper && TurnAt(home!.Ale, home.AleTurn, p.Day) is { } ale && ale.At > p.Free)
            {
                Busy(ale.At - p.Walk(ale.There));
                p.Go(ale.There, ale.At, ale.At + Queue.Turn - 0.03, Doing.Stand, "having a jug filled at the brewery");
            }
            else if (p.R(83) < 0.4)
            {
                Busy(p.Free + 0.8 * p.R(84));
                p.Errand(Hours.Errands, supper - 1, 0.15);
            }
        }
        Busy(serves ? supper - 0.5 : supper - 1);
        if (!serves) p.Fill(Livings.Suppering, c.House, supper, 0.35);
    }

    /// <summary>Whose turn it is out of so many, on days before the first one too.</summary>
    private static long InTurn(long n, int all) => ((n % Math.Max(all, 1)) + Math.Max(all, 1)) % Math.Max(all, 1);

    private const double WellTurn = 0.22, StallTurn = 0.3;

    /// <summary>Water, each in their turn: so many at a time, a quarter of an hour each, from six on.</summary>
    private (double At, Spot There)? WaterAt(Citizen c, int day)
    {
        if (c.Well < 0) return null;
        Spot[] round = _wells[c.Well];
        int turns = 26 * round.Length, mine = (int)InTurn(c.WellTurn + (long)day * 17, _drawers[c.Well]);
        return mine >= turns ? null : (day * 24.0 + 6 + mine / round.Length * WellTurn, round[mine % round.Length]);
    }

    private void FetchWater(Citizen c, Itinerary p, Pack until)
    {
        if (WaterAt(c, p.Day) is not { } turn || turn.At > p.T0 + 11) return;
        p.Fill(until, c.House, turn.At - p.Walk(turn.There), 0.5);
        if (p.Go(turn.There, turn.At, turn.At + WellTurn - 0.03, Doing.Stand, "drawing water")) p.Next(c.House, 0.1, Doing.Stand, "bringing the water in");
    }

    /// <summary>When people set out for the market, in the morning and after dinner, and how many stalls they go along then.</summary>
    private static readonly double[] Trips = [8, 9.2, 10.4, 13.5, 14.7];
    private const int StallsATrip = 4;

    /// <summary>Not every stall is open on days that are no market days.</summary>
    private bool Shut(int stall, int day, bool market) => !market && H(stall, 71, day) > 0.8;

    /// <summary>The hour somebody is to be at the market, and the first of the places at the counters they have there.</summary>
    private (double At, int Place)? ShopAt(Citizen c, Itinerary p)
    {
        if (c.MarketTurn < 0 || p.R(252) > (p.Market ? 0.95 : 0.7)) return null;
        int places = _stalls.Count * 3, mine = (int)InTurn(c.MarketTurn + (long)p.Day * 101, _shoppers), one = mine / Trips.Length;
        // All over the market, however few they are; the step is a prime, so that no two get the same place.
        return one >= places ? null : (p.T0 + Trips[mine % Trips.Length], (int)(one * 7919L % places));
    }

    /// <summary>
    /// Where they stand at each stall of their trip. Everybody goes on by one stall and one place at the same
    /// moment, so nobody finds somebody else in theirs.
    /// </summary>
    private (Spot At, int Stall) BuyerAt(int place, int stop)
    {
        Counter stall = _stalls[(place / 3 + stop) % _stalls.Count];
        return (stall.Buyers[(place + stop) % 3], stall.Building);
    }

    private void GoShopping(Itinerary p, (double At, int Place) trip)
    {
        for (int k = 0; k < StallsATrip; k++)
        {
            var (at, stall) = BuyerAt(trip.Place, k);
            if (!Shut(stall, p.Day, p.Market) && p.Take(Hours.Shopping, out Bit bit)) p.Go(at, trip.At + k * StallTurn, trip.At + (k + 1) * StallTurn - 0.04, bit.How, bit.What);
        }
    }

    /// <summary>With those of one's circle, somewhere near, at an hour that suits them all.</summary>
    private bool Chat(Citizen c, Itinerary p, double from, double to, Pack about, Spot near)
    {
        int hour = (int)(from % 24);
        long circle = c.Circle + 1_000_000L;
        if (c.Circle < 0 || !Out(circle, p.Day, hour) || Around(near.X, near.Y, 70, circle, p.Day, hour) is not (>= 0 and var node) || !p.Take(about, out Bit bit)) return false;
        double at = from + (to - from) * 0.4 * H(c.Circle, 86, p.Day);
        Spot there = On(node, Among(c));
        // Something short until it is time to go, if there is room for it.
        double leave = at - p.Walk(there);
        if (leave > p.Free + 0.25) p.Fill(Hours.Evenings, c.House, leave, 0.5, Hours.AfterTable, 0.5);
        if (!p.Go(there, at, Math.Min(to, at + 0.4), bit.How, bit.What)) return false;
        p.Fill(about, there, to, 0.35);
        return true;
    }

    private void TakeTheAir(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0, noon = TableAt(p, 1);
        Pack own = c.Role == Role.Pilgrim ? Livings.Pilgrim : Livings.Grey;
        Rise(p, wake, wake + 1);
        if (c.School >= 0) AtSchool(c, p.Day, p, 0);
        if (c.Bench is { } bench)
        {
            double out_ = t0 + 9 + p.R(93);
            p.Fill(own, c.House, out_ - p.Walk(bench), 0.6);
            if (!p.Sunday || p.Free < t0 + 11) p.Fill(Livings.OnTheBench, bench, t0 + 11.7, 0.6);
            Table(p, noon, noon + 1);
            p.Fill(own, c.House, t0 + 14 + p.R(94) - p.Walk(bench), 0.6);
            p.Fill(Livings.OnTheBench, bench, t0 + 16.8 + p.R(95), 0.6);
        }
        else
        {
            p.Fill(own, c.House, t0 + 10 + p.R(93), 0.6);
            if (Around(c.House.X, c.House.Y, 90, c.Index, p.Day, 3) is >= 0 and var to) p.Go(On(to, 0), t0 + 10 + p.R(93), t0 + 10.4 + p.R(93), Doing.Stand, "stretching their legs");
            p.Fill(own, c.House, noon, 0.6);
            Table(p, noon, noon + 1);
            p.Fill(own, c.House, t0 + 15, 0.6);
            if (c.Circle >= 0) Chat(c, p, t0 + 15, t0 + 16.2, Hours.Chatting, c.House);
            else if (p.R(96) < 0.5) p.Errand(Hours.Errands, t0 + 17, 0.2);
        }
        p.Fill(own, c.House, TableAt(p, 2) - 0.3, 0.6);
    }

    private void Promenade(Citizen c, Itinerary p, double wake)
    {
        // A turn about the square, a visit, and another turn when it is cooler. Families walk together.
        long party = c.Home + 7_000_000L;
        Rise(p, wake + 0.6, wake + 1.4);
        for (int half = 0; half < 2; half++)
        {
            double from = p.T0 + (half == 0 ? 10 : 15.6) + 0.5 * H(party, 96, p.Day * 2 + half);
            Spot near = Between(c.House, Middle) < 500 ? Middle : c.House;
            for (int k = 0; k < 4; k++)
            {
                if (Around(near.X, near.Y, 70, party, p.Day, half * 10 + k) is not (>= 0 and var node) || !p.Take(Livings.Promenade, out Bit bit)) continue;
                Spot at = On(node, 3 + (c.Home % Rounds) * 3 + c.Index % 3);
                if (k == 0) p.Fill(Livings.Leisure, c.House, from - p.Walk(at), 0.6);
                p.Go(at, k == 0 ? from : 0, k == 0 ? from + 0.2 : p.Free + 0.8, bit.How, bit.What);
            }
            if (half == 0) Table(p, p.Free, p.Free + p.Walk(c.House) + 1);
        }
        p.Fill(Livings.Leisure, c.House, TableAt(p, 2), 0.5);
    }

    private Spot? _middle;
    private Spot Middle => _middle ??= On(Math.Max(0, _ways.Nearest(0, 0, 300).Node), 0);

    private void Study(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0;
        Pack own = c.Role == Role.Student ? Livings.Student : Livings.Master;
        Rise(p, wake, Math.Max(wake + 0.4, t0 + 7));
        p.Fill(own, c.House, t0 + 11, 0.5);
        Chat(c, p, t0 + 11.3, t0 + 12.4, Hours.Disputing, c.House);
        Table(p, p.Free, p.Free + p.Walk(c.House) + 0.8);
        if (p.Sunday) Idle(c, p);
        p.Fill(own, c.House, t0 + 16, 0.5);
        if (c.Role == Role.Student && p.R(97) < 0.6 && c.Circle >= 0) Chat(c, p, t0 + 16.4, t0 + 18, Hours.Disputing, Middle);
    }

    private void Sing(Citizen c, Itinerary p, double wake)
    {
        double t0 = p.T0;
        Rise(p, wake + 1, wake + 1.8);
        if (p.Market || p.Sunday || p.R(98) < 0.5)
            for (int k = 0; k < 3; k++)
            {
                if (Around(Middle.X, Middle.Y, 40, c.Index, (long)t0, k) is not (>= 0 and var node)) continue;
                double from = t0 + 10 + 2.1 * k;
                Spot at = On(node, 0);
                if (k == 0) p.Fill(Livings.Singer, c.House, from - p.Walk(at), 0.6);
                if (p.Take(Livings.Performing, out Bit bit) && p.Go(at, from, from + 0.6, bit.How, bit.What)) p.Fill(Livings.Performing, at, from + 1.7, 0.55);
            }
        p.Fill(Livings.Singer, c.House, t0 + 17.6, 0.6);
        p.One(Hours.Supper, c.House, t0 + 18);
        p.Go(c.Front ?? c.House, t0 + 18, t0 + 19.5, Doing.Stand, "tuning up by the inn door");
        p.Fill(Livings.AtTheInnSinging, c.House, t0 + 23.5, 0.7);
        p.Each(Hours.Night.AsSpan(2), c.House, t0 + 24);
    }

    // ---------------------------------------------------------------- Sundays and saints' days

    private void RestOnSunday(Citizen c, Itinerary p, double wake)
    {
        Rise(p, wake + 0.3, wake + 1.3);
        double noon = TableAt(p, 1);
        p.Fill(Hours.AtRest, c.House, noon, 0.7, Hours.AtRest, 0.4);
        Table(p, noon, noon + 1);
        Idle(c, p);
    }

    /// <summary>An afternoon that nobody has a claim to.</summary>
    private void Idle(Citizen c, Itinerary p)
    {
        double t0 = p.T0;
        if (c.Butt >= 0)
        {
            // Six at a time shoot, and the next six are there when those have done.
            Spot at = _butts[c.Butt % _butts.Length];
            double from = t0 + 13.6 + c.Butt / _butts.Length * 0.9;
            p.Fill(Hours.AtRest, c.House, from - p.Walk(at), 0.7, Hours.AtRest, 0.4);
            if (p.Take(Hours.AtTheButts, out Bit bit) && p.Go(at, from, from + 0.4, bit.How, bit.What)) p.Fill(Hours.AtTheButts, at, from + 0.85, 0.4);
        }
        else if (c.Circle >= 0 && p.R(100) < 0.8) Chat(c, p, t0 + 14.2, t0 + 16.4, Hours.Chatting, c.House);
        p.Fill(Hours.AtRest, c.House, TableAt(p, 2) - 0.6, 0.75, Hours.AtRest, 0.4);
    }

    /// <summary>Among the others in the streets, as far as there is room, and else at home with the door open.</summary>
    private void AtTheFair(Citizen c, Itinerary p)
    {
        double until = TableAt(p, 2) - 0.8;
        Spot near = Between(c.House, Middle) < 130 ? Middle : c.House;
        if (Out(c.Index, p.Day, 3))
            for (int k = 0; k < 3 && p.Free < until - 1; k++)
            {
                if (Around(near.X, near.Y, 60, c.Index, p.Day, 110 + k) is not (>= 0 and var node)) break;
                Spot at = On(node, 3 + c.Index % (3 * Rounds));
                if (!p.Take(Hours.AtTheFair, out Bit bit) || !p.Next(at, 0.45, bit.How, bit.What)) break;
                p.Fill(Hours.AtTheFair, at, Math.Min(until, p.Free + 1), 0.45);
            }
        p.Fill(Hours.AtRest, c.House, until, 0.6);
    }

    // ---------------------------------------------------------------- those who serve God

    private void InTheCloister(Citizen c, Itinerary p)
    {
        // The same hours every day of the year, and twice a day out into the air, two by two.
        int pair = c.Index / 2, day = p.Day;
        double t0 = p.T0;
        p.Free = t0 + 4;
        p.Go(c.House, 0, t0 + 5, Doing.Kneel, "singing matins");
        p.Fill(Livings.Monk, c.House, t0 + 7, 0.7);
        p.One(Livings.Offices, c.House, t0 + 7.6);
        for (int half = 0; half < 2; half++)
        {
            double from = t0 + (half == 0 ? 9.6 : 15.2) + 0.7 * H(pair, 110, day * 2 + half);
            for (int k = 0; k < 3; k++)
            {
                if (Around(c.House.X, c.House.Y, 90, pair + 9_000_000L, day, half * 10 + k) is not (>= 0 and var node)) continue;
                Spot at = On(node, 1 + c.Index % 2);
                if (k == 0) p.Fill(Livings.Monk, c.House, from - p.Walk(at), 0.7);
                p.Go(at, k == 0 ? from : 0, k == 0 ? from + 0.05 : p.Free + 0.5, k == 1 ? Doing.Kneel : Doing.Stand, k == 1 ? "praying at a wayside cross" : "walking and telling beads", lane: c.Index % 2 == 0 ? 0.45f : -0.45f);
            }
            p.One(Livings.Offices, c.House, p.Free + p.Walk(c.House) + 0.6);
            if (half == 0) p.Go(c.House, 0, p.Free + 0.6, Doing.Sit, "at dinner, in silence", must: true);
            p.Fill(Livings.Monk, c.House, half == 0 ? t0 + 14.6 : t0 + 17.8, 0.7);
            p.One(Livings.Offices, c.House, p.Free + 0.5);
        }
        p.Go(c.House, 0, t0 + 18.8, Doing.Sit, "at supper: bread, beer and a reading", must: true);
        p.Go(c.House, 0, t0 + 19.3, Doing.Kneel, "singing compline", must: true);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep until matins", must: true);
    }

    private void AtTheAltar(Citizen c, Itinerary p)
    {
        double t0 = p.T0;
        bool sexton = c.Role == Role.Servant;
        Spot front = c.Front ?? c.House;
        Pack own = sexton ? Livings.Sexton : Livings.Priest;
        Rise(p, t0 + 5.6 + 0.5 * p.R(63), t0 + 6.6);
        if (p.Sunday)
        {
            p.Fill(own, c.House, t0 + 8.1, 0.5);
            p.Go(front, t0 + 8.1, t0 + 8.7, sexton ? Doing.Sweep : Doing.Talk, sexton ? "sweeping the porch" : "greeting the parish");
            p.Go(c.House, 0, t0 + 9.6, Doing.Kneel, sexton ? "ringing for mass" : "saying mass", must: true);
            p.Go(c.House, 0, t0 + 10.4, Doing.Kneel, sexton ? "carrying the candles at mass" : "preaching", must: true);
            p.Go(c.House, 0, t0 + 11.1, Doing.Kneel, sexton ? "going round with the plate" : "giving the blessing", must: true);
        }
        else if (c.School >= 0)
        {
            p.Fill(own, c.House, t0 + LessonFrom - 0.2, 0.5);
            for (int half = 0; half < 3; half++)
            {
                if (half == 2) p.One(Hours.Dinner, c.House, t0 + 12.8);
                AtSchool(c, p.Day, p, half == 0 ? 0 : 3 - half);
            }
        }
        else p.Fill(own, c.House, t0 + 11.4, 0.55);
        double noon = t0 + 12.2;
        if (p.Free < noon + 0.3) Table(p, noon, noon + 0.8);
        if (!p.Sunday && Around(c.House.X, c.House.Y, 200, c.Index, p.Day, 4) is >= 0 and var sick)
        {
            Spot at = On(sick, 0);
            p.Fill(own, c.House, t0 + 13.5 + p.R(111) - p.Walk(at), 0.55);
            p.Go(at, t0 + 13.5 + p.R(111), t0 + 14.3 + p.R(111), Doing.Talk, sexton ? "collecting for the roof" : "visiting the sick");
        }
        p.Fill(own, c.House, t0 + 15.6 + p.R(112), 0.55);
        p.Go(front, t0 + 15.6 + p.R(112), t0 + 16.3 + p.R(112), sexton ? Doing.Sweep : Doing.Stand, sexton ? "sweeping the porch" : "taking the air by the door");
        p.Go(c.House, 0, t0 + 17.8, Doing.Kneel, sexton ? "ringing for evening prayer" : "at evening prayer", must: true);
        p.One(Hours.Supper, c.House, t0 + 18.5);
        p.Fill(own, c.House, t0 + 20.4, 0.6);
        p.Each(Hours.Night, c.House, t0 + 21);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);
    }
}
