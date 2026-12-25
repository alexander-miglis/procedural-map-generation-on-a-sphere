using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

/// <summary>
/// The soldiers of the whole world: which realms are at war, what every company is out doing, where every
/// man of it stands at any moment, and who he is.
///
/// Every settlement of more than three thousand keeps a company, a capital three or four. They drill,
/// patrol, see merchants on their way and go into camp; and where there is war an enemy company comes up
/// the road, camps, and is met in the field. All of it follows from the time alone. Whatever is asked
/// about a place is worked out then and kept. Safe to ask from several threads.
/// </summary>
public sealed class Campaigns
{
    private readonly WarRelations _relations;
    private readonly WarCalendar _calendar;

    public Campaigns(SettledLand land)
    {
        _relations = new WarRelations(land.People);
        _calendar = new WarCalendar(land, _relations);
    }

    /// <summary>How two realms stand to each other on a day.</summary>
    public Standing Relation(int realmA, int realmB, int day) => _relations.Of(realmA, realmB, day);

    /// <summary>What companies a settlement keeps, by name; none for a small one.</summary>
    public IReadOnlyList<(string Name, int Strength)> Companies(Settlement s)
        => WarCalendar.Keeps(s) ? Enumerable.Range(0, WarCalendar.Companies(s)).Select(c => (_calendar.CompanyName(s, c), WarCalendar.StrengthOf(s))).ToArray() : [];

    /// <summary>Everything under way at a moment of which any part may be within reach of a point.</summary>
    public IReadOnlyList<Operation> Near(Vec3 p, double meters, WorldTime now)
    {
        var maybe = new List<Operation>();
        foreach (Operation op in About(p, meters, now.Local(p) / 24, now.Local(p) / 24, WarCalendar.Hurried(now))) maybe.Add(op);
        if (maybe.Count == 0) return maybe;
        // Writing them out is most of the work the first time.
        if (maybe.Count > 1) Parallel.ForEach(maybe, op => op.Active(now));
        return maybe.Where(op => op.Active(now)).ToArray();
    }

    /// <summary>What is going to happen within some kilometres of a point in the days ahead, soonest first: where and when to go and watch.</summary>
    public IReadOnlyList<News> Coming(Vec3 p, WorldTime now, double days)
    {
        double from = now.Local(p) / 24;
        var ops = About(p, 4000, from, from + days, WarCalendar.Hurried(now)).ToArray();
        var news = new News[ops.Length][];
        Parallel.For(0, ops.Length, i => news[i] = ops[i].Events(now).ToArray());
        return news.SelectMany(n => n).Where(n => n.Hours >= now.Hours && n.Hours <= now.Hours + days * 24).OrderBy(n => n.Hours).ToArray();
    }

    /// <summary>Who somebody in a <see cref="Figure"/> is, or null if it is no soldier's number.</summary>
    public Soldier? Who(long id) => _calendar.Who(id);

    /// <summary>
    /// All ground about a place that is ever cleared for a camp or a battle in the fortnight of a moment, so
    /// that whoever plants the trees need not plant them twice. The same at any rate of the clock.
    /// </summary>
    public IReadOnlyList<Patch> Clearings(Vec3 p, double meters, WorldTime now)
        => new[] { false, true }.SelectMany(hurried => About(p, meters, now.Local(p) / 24 - 7, now.Local(p) / 24 + 7, hurried)).SelectMany(o => o.Clearing).DistinctBy(c => c.Seed).ToArray();

    /// <summary>Operations that could be going on between two days, near enough, without writing any of them out.</summary>
    private IEnumerable<Operation> About(Vec3 p, double meters, double from, double to, bool hurried)
    {
        int first = (int)Math.Floor((from - 2) / WarCalendar.Fortnight), last = (int)Math.Floor((to + 2) / WarCalendar.Fortnight);
        Settlement[] towns = _calendar.TownsNear(p, meters + 7300).Where(s => Geo.Meters(s.Position, p) < meters + WarTown.ReachOf(s)).ToArray();
        var planned = new List<(Settlement Town, int Fortnight)>();
        foreach (Settlement s in towns) for (int f = first; f <= last; f++) planned.Add((s, f));
        if (planned.Count > 1) Parallel.ForEach(planned, x => _calendar.Planned(x.Town, x.Fortnight, hurried));
        foreach (var (town, fortnight) in planned)
            foreach (Operation op in _calendar.Planned(town, fortnight, hurried))
                if (Geo.Meters(op.At, p) < meters + op.Reach && op.Days.From - 2 < to && op.Days.To + 2 > from) yield return op;
    }
}
