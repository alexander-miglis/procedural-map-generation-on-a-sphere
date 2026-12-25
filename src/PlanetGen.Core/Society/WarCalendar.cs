using System.Collections.Concurrent;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>Who comes against a town in one fortnight, when they are met, and how it ends.</summary>
/// <param name="Comes">The day of the fortnight the enemy arrives.</param>
/// <param name="Fights">The day they are met.</param>
/// <param name="Hour">And the hour.</param>
/// <param name="Winner">0 for the town, 1 for the enemy.</param>
internal sealed record WarRaid(Settlement Enemy, Theatre Theatre, int Comes, int Fights, double Hour, int Winner, int Strength, long Seed);

/// <summary>
/// The captains' plans. A fortnight is planned at a time, for each town by itself, from hashes and from who
/// is at war with whom; nothing that is planned for one fortnight reaches into another.
/// </summary>
internal sealed class WarCalendar
{
    public const int Fortnight = 14, Smallest = 3000;
    /// <summary>A slot on the rolls for the company an enemy raises against a town, for their patrol, and for those who are escorted.</summary>
    private const int Raiders = 8, Prowlers = 9, Merchants = 20;
    private const double Farthest = 4_500_000;

    private readonly SettledLand _land;
    private readonly WarRelations _relations;
    private readonly SphereIndex<Settlement> _towns = new(200_000);
    private readonly Settlement[] _keeping;
    private readonly ConcurrentDictionary<int, WarTown> _known = new();
    private readonly ConcurrentDictionary<int, Settlement[]> _others = new();
    private readonly ConcurrentDictionary<(int, int, bool), Lazy<WarRaid?>> _raids = new();
    private readonly ConcurrentDictionary<(int, int, bool), Lazy<Operation[]>> _planned = new();

    public WarCalendar(SettledLand land, WarRelations relations)
    {
        _land = land;
        _relations = relations;
        _keeping = land.People.Settlements.Where(Keeps).ToArray();
        foreach (Settlement s in _keeping) _towns.Add(s.Position, s);
    }

    public static bool Keeps(Settlement s) => s.Population > Smallest && s.Realm >= 0;
    public IEnumerable<Settlement> TownsNear(Vec3 p, double meters) => _towns.Near(p, meters).Select(t => t.Item).OrderBy(t => t.Id);
    public WarTown Of(Settlement s) => _known.GetOrAdd(s.Id, _ => new WarTown(_land, s));

    // ---------------------------------------------------------------- the rolls

    /// <summary>
    /// A soldier's number: whose service, against whom, since when, and the place on the roll. When
    /// somebody falls the place goes to a recruit in the next fortnight, who has a number of their own.
    /// </summary>
    private static long IdOf(int town, int slot, int against, int joined, int man)
        => 0x2L << 60 | (long)(joined + (1 << 19) & 0xFFFFF) << 40 | (long)(against & 0x3FFF) << 26 | (long)(town & 0x3FFF) << 12 | (long)(slot & 0x1F) << 7 | (long)(man & 0x7F);

    public static int Companies(Settlement s) => s.Rank == SettlementRank.Capital ? 3 + (int)(Geo.Hash(s.Id, 0x51) * 2) : 1;
    public static int StrengthOf(Settlement s) => Math.Clamp((int)(13 + s.Population / 620.0 + 9 * Geo.Hash(s.Id, 0x52)), 16, 60);
    private static long CompanySeed(int town, int slot, int against) => town * 65537L + slot * 131 + against * 7919L * 64;
    public string CompanyName(Settlement s, int slot, int against = 0) => WarNames.Company(s.Culture, CompanySeed(s.Id, slot, against));

    /// <summary>In the order they march: the captain and the standard, the drum, a sergeant, the foot, the bows, a sergeant at the tail.</summary>
    private static Role RoleOf(int man, int strength)
    {
        if (man < 3) return man == 0 ? Role.Captain : man == 1 ? Role.StandardBearer : Role.Drummer;
        int bows = (int)Math.Round(strength * 0.24), last = strength - 1;
        if (man == 3 || man == last || strength > 34 && man == strength / 2) return Role.Sergeant;
        return man >= last - bows ? Role.Archer : Role.Soldier;
    }

    /// <summary>How long a place on the roll is held for: a year, or two.</summary>
    private static int Term(int town, int slot, int man) => 26 + (int)(27 * Geo.Hash(CompanySeed(town, slot, 0), man, 0x53));

    private static int TermBegan(int town, int slot, int man, int fortnight)
    {
        int term = Term(town, slot, man), off = (int)(term * Geo.Hash(CompanySeed(town, slot, 0), man, 0x54));
        return (int)Math.Floor((fortnight + off) / (double)term) * term - off;
    }

    /// <summary>The fortnight that whoever holds a place now came in.</summary>
    private int Joined(Settlement s, int slot, int man, int fortnight)
    {
        int joined = TermBegan(s.Id, slot, man, fortnight);
        for (int f = Math.Max(joined, fortnight - 60); f < fortnight; f++)
            if (Falls(s, slot, man, f) == Fate.Dead) joined = f + 1;
        return joined;
    }

    private Muster Sworn(Settlement s, int slot, int against, int man, int strength, int joined, Role? role = null)
    {
        long id = IdOf(s.Id, slot, against, joined, man);
        return new Muster(id, role ?? RoleOf(man, strength), IsWoman(s, id), (int)(Geo.Hash(id, 0x55) * 1e6), s.Realm);
    }

    private static bool IsWoman(Settlement s, long id) => Geo.Hash(id, 0x56) < (s.Culture == Culture.Norse ? 0.14 : 0.05);

    /// <summary>What a fortnight's fighting does to somebody of the town's own.</summary>
    private Fate Falls(Settlement s, int slot, int man, int fortnight)
    {
        if (slot != 0) return Fate.Unhurt;                  // the others hold the walls meanwhile
        Fate worst = Fate.Unhurt;
        foreach (bool skirmish in (ReadOnlySpan<bool>)[false, true])
            if (RaidOn(s, fortnight, skirmish) is { } raid && Squad(s, raid, skirmish).IndexOf(man) is >= 0 and var place)
                worst = (Fate)Math.Max((int)worst, (int)FateIn(raid, 0, place, RoleOf(man, StrengthOf(s))));
        return worst;
    }

    private static Fate FateIn(WarRaid raid, int side, int man, Role role)
    {
        double luck = Geo.Hash(raid.Seed, side * 128 + man, 0x57);
        bool won = raid.Winner == side;
        var (dead, wounded) = role switch
        {
            Role.Captain => won ? (0.02, 0.10) : (0.09, 0.18),
            Role.StandardBearer => won ? (0.0, 0.0) : (0.5, 0.0),
            Role.Drummer => (0.0, 0.0),
            Role.Archer => won ? (0.02, 0.06) : (0.05, 0.09),
            Role.Merchant => (0, 0),
            // Most of those who go down get up again: mail and quilting are good for that much.
            _ => won ? (0.05, 0.16) : (0.13, 0.24)
        };
        return luck < dead ? Fate.Dead : luck < dead + wounded ? Fate.Wounded : Fate.Unhurt;
    }

    /// <summary>Those of the first company who go: everybody against an army, a dozen against a patrol.</summary>
    private static List<int> Squad(Settlement s, WarRaid raid, bool skirmish)
    {
        int strength = StrengthOf(s);
        return skirmish ? Detail(strength, raid.Strength, raid.Seed) : Enumerable.Range(0, strength).ToList();
    }

    /// <summary>A sergeant and some men, not the same ones every time.</summary>
    private static List<int> Detail(int strength, int count, long seed)
    {
        var men = Enumerable.Range(4, Math.Max(0, strength - 5)).OrderBy(i => Geo.Hash(seed, i, 0x58)).Take(Math.Max(0, count - 1)).Order().ToList();
        men.Insert(0, 3);
        return men;
    }

    // ---------------------------------------------------------------- the enemy

    /// <summary>
    /// The nearest town whose people have a quarrel with this one, their own or an ally's. Realms lie a
    /// thousand kilometres apart and more, so whoever comes has been weeks on the road or come by sea, and
    /// how far that was does not matter as long as there is somebody nearer than <see cref="Farthest"/>.
    /// </summary>
    private Settlement? EnemyOf(Settlement s, int day)
    {
        // The nearest town of each other realm is all that matters.
        Settlement[] others = _others.GetOrAdd(s.Id, _ => _keeping.Where(t => t.Realm != s.Realm)
            .Select(t => (Town: t, Meters: Geo.Meters(t.Position, s.Position))).Where(t => t.Meters < Farthest)
            .OrderBy(t => t.Meters).DistinctBy(t => t.Town.Realm).Select(t => t.Town).ToArray());
        foreach (Settlement o in others) if (_relations.Between(s.Realm, o.Realm, day) == Relation.War) return o;
        // An ally's enemy is an enemy too, if there is nobody nearer to hand.
        foreach (Settlement o in others.Take(5))
            foreach (Settlement friend in others)
                if (_relations.Between(s.Realm, friend.Realm, day) == Relation.Allied && _relations.Between(friend.Realm, o.Realm, day) == Relation.War) return o;
        return null;
    }

    public WarRaid? RaidOn(Settlement s, int fortnight, bool skirmish)
        => _raids.GetOrAdd((s.Id, fortnight, skirmish), _ => new Lazy<WarRaid?>(() => PlanRaid(s, fortnight, skirmish))).Value;

    private WarRaid? PlanRaid(Settlement s, int fortnight, bool skirmish)
    {
        long seed = s.Id * 1_000_003L + fortnight * 4L + (skirmish ? 1 : 0);
        double H(int k) => Geo.Hash(seed, k, 0x59);
        WarRaid? battle = skirmish ? RaidOn(s, fortnight, false) : null;
        if (H(1) >= (skirmish ? battle == null ? 0.7 : 0.4 : 0.86)) return null;
        if (EnemyOf(s, fortnight * Fortnight + 6) is not { } enemy) return null;
        int comes = skirmish ? 1 + (int)(12 * H(2)) : 2 + (int)(7 * H(2)), fights = skirmish ? comes : comes + (H(3) < 0.4 ? 2 : 1);
        // They do not cross each other's path twice in the same days.
        if (battle != null && comes >= battle.Comes - 2 && comes <= battle.Fights + 2)
        {
            comes = fights = battle.Comes - 3 >= 1 ? battle.Comes - 3 : battle.Fights + 3;
            if (comes > 12) return null;
        }
        if (Of(s).TheatreToward(enemy, skirmish) is not { } theatre) return null;
        int own = StrengthOf(s), strength = skirmish ? 8 + (int)(5 * H(4)) : Math.Clamp((int)(own * (0.85 + 0.4 * H(4))), 16, 60);
        return new WarRaid(enemy, theatre, comes, fights, skirmish ? 10.5 + 5 * H(5) : 14.2 + 1.8 * H(5), H(6) < 0.58 ? 0 : 1, strength, seed);
    }

    // ---------------------------------------------------------------- a fortnight

    /// <summary>
    /// Whether the clock goes so fast that a day is too short for what is planned for one: a march of a mile
    /// takes half of it. Then everybody has a day at home before and after whatever they do.
    /// </summary>
    public static bool Hurried(in WorldTime now) => Operation.Steady(now).Pace > 31.0 / 3600;

    /// <summary>Everything a town's captains and their enemies are up to in one fortnight about it.</summary>
    public Operation[] Planned(Settlement s, int fortnight, bool hurried)
    {
        var made = _planned.GetOrAdd((s.Id, fortnight, hurried), _ => new Lazy<Operation[]>(() => Plan(s, fortnight, hurried)));
        if (_planned.Count > 260) Forget(fortnight);
        return made.Value;
    }

    /// <summary>A clock that has run on for years would otherwise fill the memory with old wars.</summary>
    private void Forget(int now)
    {
        foreach (var key in _planned.Keys) if (Math.Abs(key.Item2 - now) > 2) _planned.TryRemove(key, out _);
        if (_planned.Count > 220) foreach (var key in _planned.Keys.Take(60)) _planned.TryRemove(key, out _);
    }

    /// <summary>
    /// Which gates are in use on which days, and what ground is taken: two companies are not sent to the same
    /// meadow, nor through the same gate on the same day.
    /// </summary>
    private sealed class Grounds(WarTown town, int rest)
    {
        private readonly HashSet<(int Gate, int Day)> _gates = new();
        private readonly List<(P2 At, double Round, int From, int To)> _held = new();

        public int Rest => rest;
        /// <summary>Whether a town has nothing better to offer than poor ground.</summary>
        public bool PoorCamps { get; } = Enumerable.Range(0, town.Roads.Length).All(r => town.CampOn(r, false) == null);
        public bool PoorDrill { get; } = Enumerable.Range(0, town.Roads.Length).All(r => town.DrillOn(r, false) == null);
        public bool Open(int road, int day)
        {
            for (int d = day - rest; d <= day + rest; d++) if (_gates.Contains((town.GateOf(road), d))) return false;
            return true;
        }
        public void Take(int road, int day) => _gates.Add((town.GateOf(road), day));
        public bool Clear(P2 at, int from, int to) => !_held.Any(h => h.From <= to && h.To >= from && (h.At - at).Length < h.Round);
        public void Hold(P2 at, double round, int from, int to) => _held.Add((at, round, from, to));

        /// <summary>Nobody of the town's goes out for pleasure where the enemy is.</summary>
        public void Hold(Theatre theatre, int from, int to)
        {
            Hold(theatre.Field.Middle, 900, from, to);
            for (int d = from; d <= to; d++) Take(Array.IndexOf(town.Roads, theatre.Road), d);
        }
    }

    private Operation[] Plan(Settlement s, int fortnight, bool hurried)
    {
        WarTown town = Of(s);
        if (town.Roads.Length == 0) return [];
        var plans = new List<Operation?>();
        long seed = s.Id * 7919L + fortnight * 104729L;
        double H(int a, int b) => Geo.Hash(seed, a, b + 0x600);
        int first = fortnight * Fortnight, companies = Companies(s), roads = town.Roads.Length;
        int rest = hurried ? 1 : 0;
        var grounds = new Grounds(town, rest);
        var away = new bool[companies, Fortnight];
        void Send(int company, int from, int to) { for (int d = Math.Max(0, from); d <= Math.Min(to, Fortnight - 1); d++) away[company, d] = true; }
        bool Home(int company, int from, int to)
        {
            for (int d = Math.Max(0, from - rest); d <= Math.Min(to + rest, Fortnight - 1); d++) if (away[company, d]) return false;
            return true;
        }

        if (RaidOn(s, fortnight, false) is { } raid)
        {
            AddFight(plans, town, raid, fortnight, false, hurried);
            grounds.Hold(raid.Theatre, raid.Comes, raid.Fights + 1);
            Send(0, raid.Fights - 1, raid.Fights + 1);
        }
        if (RaidOn(s, fortnight, true) is { } brush)
        {
            AddFight(plans, town, brush, fortnight, true, hurried);
            grounds.Hold(brush.Theatre, brush.Fights, brush.Fights);
            Send(0, brush.Fights, brush.Fights);
        }

        // One company after another goes into camp, so that on most days there is one out.
        int turn = (int)(H(1, 1) * companies);
        for (int d = H(2, 1) < 0.6 ? rest : 1; d < Fortnight - 2;)
        {
            int stays = Math.Min(3 + (int)(3 * H(d, 2)), Fortnight - 1 - d);
            Operation? camp = null;
            for (; stays >= 2 && camp == null; stays--)
                for (int k = 0; k < companies && camp == null; k++)
                {
                    int c = (turn + k) % companies;
                    if (!Home(c, d, d + stays) || (camp = Camp(town, grounds, c, fortnight, d, d + stays, H(d, 3))) == null) continue;
                    Send(c, d, d + stays);
                    turn = c + 1;
                    stays++;                                // the loop takes it off again
                }
            plans.Add(camp);
            // Whoever is the only company there is has a town to see to as well.
            d += camp == null ? 1 : companies == 1 ? stays + 2 : stays + rest;
        }

        // The rest drill and patrol, as far as there are gates to go out by; and on Sunday they go to church.
        for (int d = rest; d < Fortnight; d++)
        {
            if (WorldTime.WeekdayOf(d) == Weekday.Sunday) continue;
            int begins = (int)(H(d, 4) * companies);
            for (int k = 0; k < companies; k++)
            {
                int c = (begins + k) % companies;
                if (!Home(c, d, d)) continue;
                double luck = H(c * 100 + d, 5);
                if (luck < 0.42 && Exercise(town, grounds, c, first + d, fortnight, H(c * 100 + d, 6)) is { } drill)
                {
                    plans.Add(drill);
                    Send(c, d, d);
                    continue;
                }
                // A small garrison has two parties out, by different gates.
                int from = (int)(H(c * 100 + d, 7) * roads), men = Math.Clamp(StrengthOf(s) / 3, 7, 13);
                for (int party = 0, r = 0; party < (companies == 1 ? 2 : 1); party++)
                    for (; r < roads; r++)
                    {
                        int road = (from + r) % roads;
                        if (!grounds.Open(road, d) || Patrol(town, c, first + d, fortnight, road, men, party, party == 0 && luck > 0.72, hurried) is not { } patrol) continue;
                        plans.Add(patrol);
                        Send(c, d, d);
                        grounds.Take(road, d);
                        break;
                    }
            }
        }
        return plans.OfType<Operation>().ToArray();
    }

    private List<Muster> Roll(Settlement s, int slot, int fortnight, IEnumerable<int> men)
    {
        int strength = StrengthOf(s);
        return men.Select(m => Sworn(s, slot, 0, m, strength, Joined(s, slot, m, fortnight))).ToList();
    }

    /// <summary>The roll at a day of the fortnight: without those who fell or were hurt in it before.</summary>
    private IEnumerable<int> Fit(Settlement s, int slot, int fortnight, int day)
    {
        int strength = StrengthOf(s);
        for (int m = 0; m < strength; m++)
        {
            bool fit = true;
            if (slot == 0)
                foreach (bool skirmish in (ReadOnlySpan<bool>)[false, true])
                    if (RaidOn(s, fortnight, skirmish) is { } raid && raid.Fights < day && Squad(s, raid, skirmish).IndexOf(m) is >= 0 and var place)
                        fit &= FateIn(raid, 0, place, RoleOf(m, strength)) == Fate.Unhurt;
            if (fit) yield return m;
        }
    }

    // ---------------------------------------------------------------- in time of peace

    /// <summary>Global hours at midnight of a day by the sun of a town.</summary>
    private static double Midnight(Settlement s, int day) => day * 24.0 - s.Position.Longitude * 12 / Math.PI;

    private static double ReachOf(WarTown town, P2 middle, params WarWay?[] ways)
    {
        double far = 60;
        foreach (WarWay? way in ways)
            if (way != null) foreach (P2 p in way.Points) far = Math.Max(far, (p - middle).Length + 30);
        return far;
    }

    private Operation? Camp(WarTown town, Grounds grounds, int slot, int fortnight, int arrives, int leaves, double luck)
    {
        Settlement s = town.Town;
        CampGround? ground = null;
        int roads = town.Roads.Length, from = (int)(luck * roads), by_ = 0;
        for (int k = 0; k < roads && ground == null; k++)
        {
            by_ = (from + k) % roads;
            if (grounds.Open(by_, arrives) && grounds.Open(by_, leaves) && town.CampOn(by_, grounds.PoorCamps) is { } found && grounds.Clear(found.Site.Middle, arrives, leaves)) ground = found;
        }
        if (ground == null) return null;
        int first = fortnight * Fortnight;
        var men = Roll(s, slot, fortnight, Fit(s, slot, fortnight, arrives));
        if (men.Count < 8) return null;
        grounds.Take(by_, arrives);
        grounds.Take(by_, leaves);
        grounds.Hold(ground.Site.Middle, 130, arrives, leaves);
        long seed = s.Id * 31337L + fortnight * 977L + slot * 64 + arrives;
        string company = CompanyName(s, slot), by = $"by {ground.Road.Name}", where = Place(ground.Road, ground.Joins);
        double hour = 15.4 + 1.4 * Geo.Hash(seed, 1);
        WarRoad road = ground.Road;
        Score Write(double pace)
        {
            var d = new WarDirector(men, pace, seed);
            d.On(town.Map);
            var camp = new WarCamp(ground.Site, men.Count, road.Look(ground.Joins, out _));
            (d.ToWater, d.ToWood, d.ToScout) = (ground.ToWater, ground.ToWood, ground.ToScout);
            double head = town.HeadStart(road), way = (ground.In.Length - head) / WarDirector.Pace;
            // If it is far and the clock hurries they set out at dawn all the same, and pitch their tents late.
            double arrive = Math.Max(d.At(hour), Math.Min(d.At(19.5), d.At(5.6) + way)), departs = arrive - way, strikes = d.At((leaves - arrives) * 24 + 8.3);
            d.FallInAt(ground.In, road.Door, head, departs);
            d.March(ground.In, head, ground.In.Length, departs);
            double stands = d.Pitch(camp, town.Levels(ground.Site.Middle), arrive + 2, strikes, s.Culture);
            d.Live(stands, strikes);
            double ready = d.Strike(strikes, ground.Out, d.Column + 0.5), off = Math.Max(ready + 5, strikes + 165);
            d.MarchClosed(ground.Out, d.Column + 0.5, ground.Out.Length, off);
            double home = off + (ground.Out.Length - d.Column - 0.5) / WarDirector.Pace;
            d.FallOutTo(ground.Out, road.Door, home + 4);
            d.Say(double.MinValue, $"are falling in by the gate to {road.Name}");
            d.Say(departs, $"are marching out along {road.Name}");
            d.Say(arrive, $"are pitching camp {by}");
            Days(d, stands, strikes, leaves - arrives, by);
            d.Say(strikes, $"are striking their camp {by}");
            d.Say(off, $"are marching home along {road.Name}");
            return d.Finish();
        }
        return new Operation(OpId(s, fortnight, slot * 32 + arrives, grounds.Rest > 0), Mission.Camp, $"Field camp of {company}", company, $"{WarNames.Count(men.Count)} men of {s.Name}", s.Realm, s.Id, town.Map,
            men.Count, ground.Site.Middle, ReachOf(town, ground.Site.Middle, ground.In, ground.Out, ground.ToScout), Clearings(town, ground.Site), Midnight(s, first + arrives), Write, score => new[]
            {
                (score.Phases[1].From, road.Look(road.Gate, out _), false, $"{Upper(company)} marches out of {s.Name} by {road.Name}."),
                (score.Phases[2].From, ground.Site.Middle, false, $"{Upper(company)} of {s.Name} pitches camp {where}."),
                (score.Phases.First(p => p.Said.StartsWith("are striking")).From, ground.Site.Middle, false, $"{Upper(company)} breaks camp and marches home to {s.Name}.")
            }) { Days = (first + arrives, first + leaves + 1) };
    }

    /// <summary>What a camp is about, hour by hour.</summary>
    private static void Days(WarDirector d, double from, double to, int days, string by)
    {
        (double Hour, string Said)[] day =
        {
            (0, $"are asleep in their tents {by}, all but the watch"), (6, $"are stirring in their camp {by}"), (7, $"sit over their porridge in camp {by}"),
            (8.5, $"are at drill before their camp {by}"), (11.8, $"are at their dinner in camp {by}"), (13.4, $"are fetching water, cutting wood and mending in camp {by}"),
            (15.8, $"have an hour to themselves in camp {by}"), (18, $"sit round the fires of their camp {by}"), (21.6, $"are asleep in their tents {by}, all but the watch")
        };
        string last = $"are settling into their camp {by}";
        for (int k = 0; k <= days; k++)
            foreach (var (hour, said) in day)
            {
                double at = d.At(k * 24 + hour);
                if (at <= from) last = k == 0 && hour < 18 ? last : said;
                else if (at < to) d.Say(at, said);
            }
        d.Say(from, last);
    }

    private Operation? Exercise(WarTown town, Grounds grounds, int slot, int day, int fortnight, double luck)
    {
        Settlement s = town.Town;
        DrillGround? ground = null;
        int roads = town.Roads.Length, from = (int)(luck * roads), by = 0, date = day - fortnight * Fortnight;
        for (int k = 0; k < roads && ground == null; k++)
        {
            by = (from + k) % roads;
            if (grounds.Open(by, date) && town.DrillOn(by, grounds.PoorDrill) is { } found && grounds.Clear(found.Site.To(0, -23), date, date)) ground = found;
        }
        if (ground == null) return null;
        var men = Roll(s, slot, fortnight, Fit(s, slot, fortnight, date));
        if (men.Count < 8) return null;
        grounds.Take(by, date);
        grounds.Hold(ground.Site.To(0, -23), 130, date, date);
        long seed = s.Id * 31337L + day * 977L + slot * 64 + 7;
        string company = CompanyName(s, slot);
        WarRoad road = ground.Road;
        Score Write(double pace)
        {
            var d = new WarDirector(men, pace, seed);
            d.On(town.Map);
            var camp = new WarCamp(ground.Site, 3, road.Look(ground.Site.At, out _));
            double head = town.HeadStart(road), way = (ground.In.Length - head) / WarDirector.Pace, arrive = Math.Max(d.At(8.2), d.At(6.2) + way), departs = arrive - way, leaves = Math.Max(d.At(15.6), arrive + 260);
            d.FallInAt(ground.In, road.Door, head, departs);
            d.March(ground.In, head, ground.In.Length, departs);
            d.Exercise(camp, town.Levels(ground.Site.To(0, -23)), arrive + 3, leaves, s.Culture);
            double off = d.FallInFromCamp(leaves, ground.Out, d.Column + 0.5) + 5;
            d.MarchClosed(ground.Out, d.Column + 0.5, ground.Out.Length, off);
            d.FallOutTo(ground.Out, road.Door, off + (ground.Out.Length - d.Column - 0.5) / WarDirector.Pace + 4);
            d.Say(double.MinValue, $"are falling in by the gate to {road.Name}");
            d.Say(departs, "are marching out to exercise");
            d.Say(arrive, $"are at exercise by the walls of {s.Name}");
            d.Say(off, "are marching home from exercise");
            return d.Finish();
        }
        P2 middle = ground.Site.To(0, -23);
        return new Operation(OpId(s, fortnight, slot * 32 + date + 1024, grounds.Rest > 0), Mission.Drill, $"{Upper(company)} at drill", company, $"{WarNames.Count(men.Count)} men of {s.Name}", s.Realm, s.Id, town.Map,
            men.Count, middle, ReachOf(town, middle, ground.In, ground.Out), [], Midnight(s, day), Write,
            score => new[] { (score.Phases[2].From, middle, false, $"{Upper(company)} is at drill by the walls of {s.Name}, beside {road.Name}.") }) { Days = (day, day + 1) };
    }

    private Operation? Patrol(WarTown town, int slot, int day, int fortnight, int which, int count, int party, bool escort, bool hurried)
    {
        Settlement s = town.Town;
        WarRoad road = town.Roads[which];
        long seed = s.Id * 31337L + day * 977L + slot * 64 + 11 + party;
        double H(int k) => Geo.Hash(seed, k, 0x5B);
        double start = WarTown.Start(road), turns = road.Gate + (escort ? 850 : 650) + 450 * H(1);
        if (turns > road.Length - 30) turns = road.Length - 30;
        if (turns < road.Gate + 250) return null;
        int strength = StrengthOf(s);
        var fit = Fit(s, slot, fortnight, day - fortnight * Fortnight).ToHashSet();
        // The two parties of a day are different men.
        var pick = Enumerable.Range(4, Math.Max(0, strength - 5)).Where(fit.Contains).OrderBy(i => Geo.Hash(seed - party, i, 0x58)).Skip(party * (count - 1)).Take(count - 1).Order().ToList();
        int leader = party == 0 ? 3 : strength - 1;
        if (fit.Contains(leader)) pick.Insert(0, leader);
        if (pick.Count < 5) return null;
        var men = Roll(s, slot, fortnight, pick);
        int soldiers = men.Count;
        if (escort)
        {
            int merchants = 2 + (int)(3 * H(2));
            var with = Enumerable.Range(0, merchants).Select(k => Sworn(s, Merchants, slot, k + party * 8, strength, day, k == 0 || H(3 + k) < 0.4 ? Role.Merchant : Role.Labourer)).ToList();
            men.InsertRange(men.Count / 2 / 2 * 2, with);
        }

        var line = road.March(start, turns);
        P2 round = road.Look(turns + 4, out P2 ahead);
        line.Add(round);
        var back = road.March(turns, start);
        line.AddRange(back);
        var way = new WarWay(line);
        double turnAt = way.Nearest(round, out _);
        var on = escort ? new WarWay(road.March(turns, WarTown.Farthest(road))) : null;
        string company = CompanyName(s, slot), after = escort ? "with merchants in their keeping " : "";
        Score Write(double pace)
        {
            var d = new WarDirector(men, pace, seed);
            d.On(town.Map);
            double head = town.HeadStart(road), halt = turnAt - 6, out_ = (halt - head) / WarDirector.Pace, there = Math.Max(d.At(11 + H(4)), d.At(5.4) + out_), departs = there - out_, rests = 70 + 60 * H(5);
            d.FallInAt(way, road.Door, head, departs);
            d.March(way, head, halt, departs);
            double off = d.Halt(way, halt, there, there + rests, town.Map, m => m.Role is Role.Merchant or Role.Labourer ? on : null);
            d.MarchClosed(way, halt, way.Length, off);
            double home = off + (way.Length - halt) / WarDirector.Pace + 4;
            d.FallOutTo(way, road.Door, home);
            d.Say(double.MinValue, $"are falling in by the gate to {road.Name}");
            d.Say(departs, escort ? $"are seeing merchants safely along {road.Name}" : $"are on patrol along {road.Name}");
            d.Say(there, $"are resting beside {road.Name}");
            d.Say(off, $"are on their way back along {road.Name}");
            if (escort) d.Say(home + 45, $"are home again, and the merchants go on alone along {road.Name}");
            return d.Finish();
        }
        P2 middle = road.Look((road.Gate + turns) / 2, out _);
        return new Operation(OpId(s, fortnight, slot * 32 + day - fortnight * Fortnight + 2048 + party * 1024, hurried), escort ? Mission.Escort : Mission.Patrol,
            escort ? $"Escort on {road.Name}" : $"Patrol on {road.Name}", company, $"{WarNames.Count(soldiers)} men of {s.Name}", s.Realm, s.Id, town.Map, soldiers, middle,
            ReachOf(town, middle, way, on), [], Midnight(s, day), Write,
            score => new[] { (score.Phases[1].From, road.Look(road.Gate, out _), false, $"A dozen men of {company} set out {after}along {road.Name} from {s.Name}.") }) { Days = (day, day + 1) };
    }

    // ---------------------------------------------------------------- in time of war

    /// <summary>Both sides of a fight, as two operations that share one battle.</summary>
    private void AddFight(List<Operation?> plans, WarTown town, WarRaid raid, int fortnight, bool skirmish, bool hurried)
    {
        Settlement s = town.Town, enemy = raid.Enemy;
        int strength = StrengthOf(s), first = fortnight * Fortnight;
        List<int> squad = skirmish ? Squad(s, raid, true) : Fit(s, 0, fortnight, raid.Fights).ToList();
        var ours = Roll(s, 0, fortnight, squad);
        var theirs = Enumerable.Range(0, raid.Strength).Select(m => Sworn(enemy, skirmish ? Prowlers : Raiders, s.Id, m, raid.Strength, fortnight, skirmish ? m == 0 ? Role.Sergeant : m % 5 == 4 ? Role.Archer : Role.Soldier : null)).ToList();
        List<int> places = Squad(s, raid, skirmish);
        Fate[][] fates =
        {
            squad.Select(m => FateIn(raid, 0, places.IndexOf(m), RoleOf(m, strength))).ToArray(),
            theirs.Select((m, i) => FateIn(raid, 1, i, m.Role)).ToArray()
        };
        Theatre t = raid.Theatre;
        WarRoad road = t.Road;
        var clash = new Lazy<WarClash>(() => new WarClash(t.Field, new IReadOnlyList<Muster>[] { ours, theirs }, fates, raid.Winner, raid.Seed));
        string us = CompanyName(s, 0), them = CompanyName(enemy, skirmish ? Prowlers : Raiders, s.Id), on = $"on {road.Name}", beside = Place(road, t.Field.At);
        // Head of the column on the field's edge that long before the hour, and time enough for the tail to come up and spread out.
        const double before = 128;
        double pace_ = WarDirector.Pace;
        int days = raid.Fights - raid.Comes;

        Score Sally(double pace)
        {
            WarClash c = clash.Value;
            var d = new WarDirector(ours, pace, raid.Seed + 21);
            d.On(town.Map);
            double at = d.At(raid.Hour), head = town.HeadStart(road), departs = at - before - (t.In.Length - head) / pace_, over = at + c.Over;
            d.FallInAt(t.In, road.Door, head, departs);
            d.Deploy(t.In, head, departs, c, 0);
            d.Fight(c, 0, at);
            d.Beside(c, 1, at);
            d.Say(double.MinValue, $"are arming by the gate to {road.Name}");
            d.Say(departs, skirmish ? $"are on patrol along {road.Name}" : $"are marching out along {road.Name} to meet the enemy");
            d.Say(at - 60, skirmish ? $"have come upon a patrol of {enemy.Name} {on}" : $"are drawn up against the men of {enemy.Name} {on}");
            d.Say(at + c.Meets, $"are fighting the men of {enemy.Name} {on}");
            d.Say(at + c.Breaks, raid.Winner == 0 ? $"have beaten the men of {enemy.Name} {on}" : $"are running from the men of {enemy.Name} {on}");
            d.Bury(c, 0, Math.Max(d.At(20.6), over + 90));
            if (raid.Winner == 0)
            {
                double column = d.Column + 0.5, off = Math.Max(d.FallInBy(t.Home, column, at + c.Breaks + 98, 1.5) + 4, over);
                d.MarchClosed(t.Home, column, t.Home.Length, off, false, Homeward);
                d.FallOutTo(t.Home, road.Door, off + (t.Home.Length - column) / Homeward + 4);
                d.Say(off, $"are marching home from the fight {on}");
            }
            else
            {
                d.Flee(c, 0, t.Home, road.Door);
                d.Limp(c, t.Home, road.Door, at + c.Breaks + 60);
                d.Say(at + c.Breaks + 60, $"are making their way home, beaten, along {road.Name}");
            }
            return d.Finish();
        }

        Score Raid(double pace)
        {
            WarClash c = clash.Value;
            var d = new WarDirector(theirs, pace, raid.Seed + 22);
            d.On(town.Map);
            double at = d.At(days * 24 + raid.Hour), over = at + c.Over, struck = d.At(days * 24 + 19.3);
            WarCamp? camp = null;
            if (t.Camp is { } ground && !skirmish)
            {
                camp = new WarCamp(ground.Site, theirs.Count, road.Look(ground.Joins, out _));
                (d.ToWater, d.ToWood, d.ToScout) = (ground.ToWater, ground.ToWood, ground.ToScout);
                double arrive = d.At(15.5 + 1.5 * Geo.Hash(raid.Seed, 23)), column = d.Column + 0.5;
                double begins = arrive - ground.In.Length / pace_;
                d.ComeInto(ground.In, begins);
                d.March(ground.In, -1, ground.In.Length, begins);
                double leaves = d.At((days + 1) * 24 + 8.3), strikes = raid.Winner == 1 ? leaves : Math.Max(struck, over + 60);
                double stands = d.Pitch(camp, town.Levels(ground.Site.Middle), arrive + 2, strikes, enemy.Culture);
                double departs = at - before - (t.ToField!.Length - column) / pace_, falls = departs - 105;
                d.Live(stands, falls);
                d.FallInFromCamp(falls, t.ToField, column);
                d.Deploy(t.ToField, column, departs, c, 1);
                string by = $"by {road.Name}, before {s.Name}";
                d.Say(double.MinValue, $"are coming up {road.Name} against {s.Name}");
                d.Say(arrive, $"are pitching camp {by}");
                Days(d, stands, falls, days, by);
                d.Say(falls, "are falling in for battle");
            }
            else
            {
                double begins = at - before - t.From.Length / pace_;
                d.ComeInto(t.From, begins);
                d.Deploy(t.From, 0, begins, c, 1);
                d.Say(double.MinValue, $"are prowling along {road.Name} toward {s.Name}");
            }
            d.Fight(c, 1, at);
            d.Beside(c, 0, at);
            d.Say(at - 60, skirmish ? $"have come upon a patrol of {s.Name} {on}" : $"are drawn up against the men of {s.Name} {on}");
            d.Say(at + c.Meets, $"are fighting the men of {s.Name} {on}");
            d.Say(at + c.Breaks, raid.Winner == 1 ? $"have beaten the men of {s.Name} {on}" : $"are running from the men of {s.Name} {on}");
            d.Bury(c, 1, Math.Max(d.At(days * 24 + 20.6), over + 90));
            if (raid.Winner == 0)
            {
                d.Flee(c, 1, t.Away, null);
                int left = fates[0].Count(f => f != Fate.Dead);
                d.Follow(c, t.Home, road.Door, (left - 1) / 2 * WarDirector.Rank + 0.5, left, at + c.Breaks + 100, over, Homeward);
                d.Say(at + c.Breaks + 60, $"are scattered along {road.Name}, running for home");
            }
            else if (camp != null && t.Camp is { } own)
            {
                double column = d.Column + 0.5, off = Math.Max(d.FallInBy(t.ToCamp!, column, at + c.Breaks + 98, 1.5) + 4, over);
                d.MarchClosed(t.ToCamp!, column, t.ToCamp!.Length, off, false, Homeward);
                double back = off + (t.ToCamp!.Length - column) / Homeward, leaves = d.At((days + 1) * 24 + 8.3);
                d.BackInCamp(camp);
                d.Live(back + 2, leaves);
                double ready = d.Strike(leaves, own.Out, column), away = Math.Max(ready + 5, leaves + 165);
                d.MarchClosed(own.Out, column, 0, away, true);
                d.Say(off, $"are going back to their camp {on}, singing");
                d.Say(back + 60, $"are resting in their camp by {road.Name}, before {s.Name}");
                d.Say(leaves, $"are striking their camp by {road.Name}");
                d.Say(away, $"are marching away down {road.Name} with what they came for");
            }
            else
            {
                double column = d.Column + 0.5, off = Math.Max(d.FallInBy(t.Away, column, at + c.Breaks + 98, 1.5) + 4, over);
                d.MarchClosed(t.Away, column, 0, off, true, Homeward);
                d.Say(off, $"are going back the way they came along {road.Name}");
            }
            return d.Finish();
        }

        P2 middle = t.Field.Middle;
        IReadOnlyList<Patch> clear = Clearings(town, t.Field), clearCamp = t.Camp == null ? clear : clear.Concat(Clearings(town, t.Camp.Site)).ToArray();
        plans.Add(new Operation(OpId(s, fortnight, 8000 + (skirmish ? 1 : 0), hurried), skirmish ? Mission.Skirmish : Mission.Sally,
            skirmish ? $"Skirmish {on}" : $"The battle {on}", us, $"{WarNames.Count(ours.Count)} men of {s.Name}", s.Realm, s.Id, town.Map, ours.Count, middle, ReachOf(town, middle, t.In, t.Home), clear,
            Midnight(s, first + raid.Fights), Sally, score => new[]
            {
                (score.Phases[1].From, road.Look(road.Gate, out _), false, skirmish ? $"A dozen men of {us} go out along {road.Name} from {s.Name}." : $"{Upper(us)} marches out of {s.Name} to give battle to the men of {enemy.Name}."),
                (score.Phases[2].From + 60, middle, true, skirmish ? $"Patrols of {s.Name} and {enemy.Name} fall foul of each other {beside}." : $"{Upper(us)} of {s.Name} meets {them} of {enemy.Name} {beside}.")
            }) { Days = (first + raid.Fights, first + raid.Fights + 1) });
        plans.Add(new Operation(OpId(s, fortnight, 8002 + (skirmish ? 1 : 0), hurried), skirmish ? Mission.Skirmish : Mission.Raid,
            skirmish ? $"A patrol of {enemy.Name} {on}" : $"The raid of {them}", them, $"{WarNames.Count(theirs.Count)} men of {enemy.Name}", enemy.Realm, enemy.Id, town.Map, theirs.Count, middle,
            ReachOf(town, middle, t.From, t.Away, t.Home), clearCamp, Midnight(s, first + raid.Comes), Raid, score => skirmish ? [] : new[]
            {
                (score.Phases[1].From, t.Camp!.Site.Middle, false, $"{Upper(them)} of {enemy.Name} comes up {road.Name} and pitches camp before {s.Name}.")
            }) { Days = (first + raid.Comes, first + raid.Fights + 2) });
    }

    /// <summary>How fast a column goes that has wounded with it.</summary>
    private const double Homeward = 1.3;

    private static IReadOnlyList<Patch> Clearings(WarTown town, WarSite site) => town.ClearingFor(site) is { } patch ? [patch] : [];
    private static long OpId(Settlement s, int fortnight, int number, bool hurried) => ((long)s.Id << 40) ^ ((long)(fortnight + (1 << 19)) << 14) ^ (uint)(number + (hurried ? 8192 : 0));
    private static string Upper(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    private static string Place(WarRoad road, double at)
    {
        double km = (at - road.Gate) / 1000;
        return $"beside {road.Name}, {(km < 1.25 ? "a kilometre" : km < 1.75 ? "a kilometre and a half" : km < 2.25 ? "two kilometres" : "a good two kilometres")} from the gate";
    }

    // ---------------------------------------------------------------- somebody

    public Soldier? Who(long id)
    {
        if (id >> 60 != 0x2) return null;
        int man = (int)(id & 0x7F), slot = (int)(id >> 7 & 0x1F), at = (int)(id >> 12 & 0x3FFF), against = (int)(id >> 26 & 0x3FFF), joined = (int)(id >> 40 & 0xFFFFF) - (1 << 19);
        var towns = _land.People.Settlements;
        if (at >= towns.Count || against >= towns.Count) return null;
        Settlement s = towns[at];
        bool woman = IsWoman(s, id);
        string name = WarNames.Person(s.Culture, woman, s.Name, id);
        int age = 17 + (int)(26 * Geo.Hash(id, 0x5D) * Geo.Hash(id, 0x5E) + 5 * Geo.Hash(id, 0x5F));
        if (slot == Merchants)
            return new Soldier(id, name, woman, Role.Merchant, "Merchant", "travelling under escort", age + 12, WarNames.Temper(id), s.Name, s.Realm, "Sold what there was to sell and came home by sea.");

        bool own = slot < Raiders;
        int strength = StrengthOf(s);
        Settlement foe = towns[against];
        string fate = "";
        Role role;
        if (own)
        {
            role = RoleOf(man, strength);
            int ends = TermBegan(s.Id, slot, man, joined) + Term(s.Id, slot, man);
            string hurt = "";
            for (int f = joined; f < ends && fate == ""; f++)
                switch (Falls(s, slot, man, f))
                {
                    case Fate.Dead: fate = $"{hurt}Fell in the fight on {(FoughtOn(s, f, man) ?? "the road")}, {Service(f - joined)}."; break;
                    case Fate.Wounded when hurt == "": hurt = $"Took a wound on {FoughtOn(s, f, man) ?? "the road"} and mended. "; break;
                }
            if (fate == "") fate = hurt + WarNames.Afterward(id);
        }
        else
        {
            bool skirmish = slot == Prowlers;
            WarRaid? raid = RaidOn(foe, joined, skirmish);
            int count = raid?.Strength ?? strength;
            role = skirmish ? man == 0 ? Role.Sergeant : man % 5 == 4 ? Role.Archer : Role.Soldier : RoleOf(man, count);
            Fate end = raid == null ? Fate.Unhurt : FateIn(raid, 1, man, role);
            string where = raid == null ? foe.Name : $"{raid.Theatre.Road.Name} before {foe.Name}";
            fate = end switch
            {
                Fate.Dead => $"Fell on {where}, and is buried there.",
                Fate.Wounded when raid!.Winner == 0 => $"Was taken, wounded, on {where}, and ransomed in the spring.",
                Fate.Wounded => $"Took a wound on {where} and mended. {WarNames.Afterward(id)}",
                _ => raid is { Winner: 0 } ? $"Ran at {foe.Name} and does not speak of it. {WarNames.Afterward(id)}" : WarNames.Afterward(id)
            };
        }
        if (role is Role.Captain) age += 12; else if (role is Role.Sergeant) age += 8;
        string rank = role switch { Role.StandardBearer => "Standard bearer", Role.Soldier => "Man-at-arms", _ => role.ToString() };
        return new Soldier(id, name, woman, role, rank, CompanyName(s, slot, own ? 0 : against), age, WarNames.Temper(id), s.Name, s.Realm, fate);
    }

    private string? FoughtOn(Settlement s, int fortnight, int man)
    {
        foreach (bool skirmish in (ReadOnlySpan<bool>)[false, true])
            if (RaidOn(s, fortnight, skirmish) is { } raid && Squad(s, raid, skirmish).IndexOf(man) is >= 0 and var place && FateIn(raid, 0, place, RoleOf(man, StrengthOf(s))) != Fate.Unhurt)
                return $"{raid.Theatre.Road.Name} against {raid.Enemy.Name}";
        return null;
    }

    private static string Service(int fortnights) => fortnights < 1 ? "in the first weeks of service" : fortnights < 3 ? "in the second month of service"
        : fortnights < 24 ? $"after {WarNames.Number(Math.Max(2, fortnights / 2))} months of service" : "after more than a year of service";
}
