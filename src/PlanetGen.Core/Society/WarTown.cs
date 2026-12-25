using System.Collections.Concurrent;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>Where a company camps, and the ways there and back. The ways begin at the far end of the parade ground or end there.</summary>
internal sealed record CampGround(WarRoad Road, WarSite Site, P2 Entry, P2 Far, double Joins, List<P2> Path, WarWay In, WarWay Out)
{
    public WarWay? ToWater { get; init; }
    public WarWay? ToWood { get; init; }
    public WarWay? ToScout { get; init; }
}

/// <summary>Ground for exercise by the walls.</summary>
internal sealed record DrillGround(WarRoad Road, WarSite Site, WarWay In, WarWay Out);

/// <summary>Where an enemy who comes by one road is met: the field, their camp beyond it, and everybody's ways.</summary>
/// <param name="In">From the gate to the garrison's end of the field.</param>
/// <param name="Home">And back.</param>
/// <param name="From">From far down the road to the enemy's camp, or to their end of the field if they have none.</param>
/// <param name="Away">From the enemy's end of the field out along the road.</param>
internal sealed record Theatre(WarRoad Road, WarSite Field, CampGround? Camp, WarWay In, WarWay Home, WarWay From, WarWay Away, WarWay? ToField, WarWay? ToCamp);

/// <summary>What a town's captains know of the country: its roads, the places to camp, where to give battle.</summary>
internal sealed class WarTown
{
    /// <summary>Metres inside the gate at which the first rank falls in, and at which the ways begin.</summary>
    private const double HeadInside = 24, TailInside = 78;

    private readonly SettledLand _land;
    private readonly Lazy<WarMap> _map;
    private readonly Lazy<WarRoad[]> _roads;
    private readonly ConcurrentDictionary<(int, bool), Lazy<CampGround?>> _camps = new();
    private readonly ConcurrentDictionary<(int, bool), Lazy<DrillGround?>> _drills = new();
    private readonly ConcurrentDictionary<(int, bool, bool), Lazy<Theatre?>> _theatres = new();

    public Settlement Town { get; }
    public WarMap Map => _map.Value;
    /// <summary>The roads out of it that an army can use, the longest known first.</summary>
    public WarRoad[] Roads => _roads.Value;

    /// <summary>How far from its square anything of a town's wars can be, metres.</summary>
    public static double ReachOf(Settlement town) => Radius(town) + 5600;
    private static double Radius(Settlement town) => Math.Sqrt(town.Population / 120.0 * 10_000 / Math.PI);

    public WarTown(SettledLand land, Settlement town)
    {
        _land = land;
        Town = town;
        _map = new Lazy<WarMap>(() => new WarMap(land, town, Radius(town) * 1.1 + 3900));
        _roads = new Lazy<WarRoad[]>(() =>
        {
            var routes = land.People.Roads.Where(r => r.From == town.Id || r.To == town.Id).ToArray();
            WarMap map = Map;
            return routes.Select(r => new WarRoad(map, r, land.People)).Where(r => r.Length > r.Gate + 700).ToArray();
        });
    }

    /// <summary>The first of the roads that go out by the same gate as one of them: whoever uses the one is in the way of whoever uses the other.</summary>
    public int GateOf(int road)
    {
        P2 gate = Roads[road].Look(Roads[road].Gate, out _);
        return Array.FindIndex(Roads, r => (r.Look(r.Gate, out _) - gate).Length < 120);
    }

    private static T Once<TKey, T>(ConcurrentDictionary<TKey, Lazy<T>> known, TKey key, Func<T> make) where TKey : notnull
        => known.GetOrAdd(key, _ => new Lazy<T>(make)).Value;

    /// <param name="poor">Whether ground will do that is steeper or further off than anybody would choose who had better by another road.</param>
    public CampGround? CampOn(int road, bool poor) => Once(_camps, (road, poor), () => FindCamp(Roads[road], 1000, 2900, 1350, false, poor, null));
    /// <param name="poor">As for a camp.</param>
    public DrillGround? DrillOn(int road, bool poor) => Once(_drills, (road, poor), () => FindDrill(Roads[road], poor));

    public double HeadStart(WarRoad road) => Math.Min(TailInside, road.Gate - 12) - HeadInside;
    /// <summary>Where the road is lost to sight: strangers come and go there.</summary>
    public static double Farthest(WarRoad road) => Math.Min(road.Length, road.Gate + 5200);
    public static double Start(WarRoad road) => Math.Max(12, road.Gate - TailInside);

    /// <summary>The road an enemy from there would come by, and what can be made of it.</summary>
    /// <param name="skirmish">For a dozen men instead of an army.</param>
    public Theatre? TheatreToward(Settlement enemy, bool skirmish)
    {
        if (Roads.Length == 0) return null;
        P2 way = Map.Local(enemy.Position).Unit;
        // Behind the horizon the flat map turns inside out, but the bearing at the town still holds.
        if (enemy.Position.Dot(Town.Position) < 0.05) way = -way;
        int[] nearest = Enumerable.Range(0, Roads.Length).OrderByDescending(i => Roads[i].Leads.Id == enemy.Id ? 2 : Roads[i].Look(Roads[i].Length, out _).Unit.Dot(way)).ToArray();
        for (int poor = 0; poor < 2; poor++)
            foreach (int i in nearest)
                if (Once(_theatres, (i, skirmish, poor == 1), () => FindTheatre(Roads[i], skirmish, poor == 1)) is { } found) return found;
        return null;
    }

    // ---------------------------------------------------------------- looking for places

    private static readonly double[] CampOffs = { 48, 62, 85, 115, 150, 200 }, FieldOffs = { 42, 58, 80, 110, 150 }, NearOffs = { 24, 32, 45, 65 };

    private CampGround? FindCamp(WarRoad road, double from, double to, double ideal, bool enemy, bool poor, Func<P2, bool>? but)
    {
        double gate = road.Gate;
        // In the mountains one has to look further, and lie less well.
        WarSite? site = poor ? road.Find(gate + from, gate + to + 1300, gate + ideal, WarCamp.Width, WarCamp.Depth, CampOffs, enemy ? -1 : 1, 0.16, true, but) : road.Find(gate + from, gate + to, gate + ideal, WarCamp.Width, WarCamp.Depth, CampOffs, enemy ? -1 : 1, 0.075, false, but)
                     ?? road.Find(gate + from, gate + to, gate + ideal, WarCamp.Width, WarCamp.Depth, CampOffs, enemy ? -1 : 1, 0.11, false, but)
                     ?? road.Find(gate + from, gate + to, gate + ideal, WarCamp.Width, WarCamp.Depth, CampOffs, enemy ? -1 : 1, 0.10, true, but);
        if (site == null) return null;
        var (entry, far) = WarCamp.Ends(site, road.Look(site.At, out _));
        Box2 quarters = WarCamp.QuartersOf(site);
        if (road.ToRoad(entry, site.At, out double joins, quarters) is not { } path) return null;
        double other = enemy ? Farthest(road) : Start(road);
        var ground = new CampGround(road, site, entry, far, joins, path, Marched(road, other, joins, path, far), Leaving(road, far, path, joins, other));
        // Water within a morning's walk, a tree to fell, and somewhere to look out from.
        WarWay? water = null, wood = null, scout = null;
        if (Map.Bank(entry, 260) is { } bank && Map.Way(entry, p => (p - bank).Length < 6 ? 0 : -1, 60, bank, quarters) is { } wet) water = Off(wet, 1.5);
        if (Map.Way(entry, p => (p - entry).Length > 25 && !site.Wild && Map.CoverAt(p, out _) == Cover.Wild && Map.RoadGap(p, 12) > 9 ? 0 : -1, 170, null, quarters) is { } trees) wood = Off(trees, 0);
        double beyond = enemy ? Math.Max(road.Gate + 150, joins - 650) : Math.Min(Farthest(road), joins + 650);
        if (Math.Abs(beyond - joins) > 120) scout = Leaving(road, entry, path, joins, beyond, false);
        return ground with { ToWater = water, ToWood = wood, ToScout = scout };

        static WarWay? Off(List<P2> way, double shorter)
        {
            var line = new WarWay(way);
            return line.Length < 20 || line.Length > 330 ? null : line;
        }
    }

    private DrillGround? FindDrill(WarRoad road, bool poor)
    {
        // The parade ground of a camp without the camp: its own middle is that much behind the middle of one.
        WarSite? site = !poor ? road.Find(road.Gate + 90, road.Gate + 900, road.Gate + 200, 72, 34, NearOffs, 1, 0.08, false)
                      : road.Find(road.Gate + 90, road.Gate + 1300, road.Gate + 200, 72, 34, CampOffs, 1, 0.12, false);
        if (site == null) return null;
        WarSite camp = site with { Middle = site.To(0, 23) };
        var (entry, far) = WarCamp.Ends(camp, road.Look(site.At, out _));
        if (road.ToRoad(entry, site.At, out double joins) is not { } path) return null;
        return new DrillGround(road, camp, Marched(road, Start(road), joins, path, far), Leaving(road, far, path, joins, Start(road)));
    }

    private Theatre? FindTheatre(WarRoad road, bool skirmish, bool poor)
    {
        double gate = road.Gate;
        WarSite? field = null;
        ReadOnlySpan<double> offs = skirmish ? NearOffs : FieldOffs;
        for (int k = poor ? 4 : 0; k < (poor ? 5 : 4) && field == null; k++)
        {
            // Rather a narrower field than none, and rather any field than a wood.
            double width = skirmish ? 40 : k is 0 or 2 ? 62 : 52, depth = skirmish ? 74 : k is 0 or 2 ? 124 : 104;
            field = road.Find(gate + (skirmish ? 450 : 750), gate + (k == 4 ? 3400 : 2300), gate + (skirmish ? 800 : 1150), width, depth, offs, 1, k == 0 ? 0.08 : k == 4 ? 0.17 : 0.12, k >= 2);
        }
        if (field == null) return null;
        P2 ours = WarClash.Rear(field, 0), theirs = WarClash.Rear(field, 1);
        double half = field.Box.HalfDepth;
        Box2 grass = new(field.Middle, field.Front, 2 * field.Box.HalfWidth, 2 * half - 14);
        if (road.ToRoad(ours, field.At - half, out double near, grass) is not { } back || road.ToRoad(theirs, field.At + half, out double beyond, grass) is not { } out_) return null;
        WarWay @in = Marched(road, Start(road), near, back, null), home = Leaving(road, ours, back, near, Start(road)), away = Leaving(road, theirs, out_, beyond, Farthest(road));
        if (skirmish) return new Theatre(road, field, null, @in, home, Marched(road, Farthest(road), beyond, out_, null), away, null, null);

        CampGround? camp = FindCamp(road, field.At - gate + 120, field.At - gate + 1500, field.At - gate + 330, true, poor, p => (p - field.Middle).Length > half + 62);
        if (camp == null) return null;
        if (Map.Way(camp.Entry, p => (p - theirs).Length < 3 ? 0 : -1, 140, theirs, WarCamp.QuartersOf(camp.Site)) is not { } across) return null;
        var there = new List<P2> { camp.Far };
        there.AddRange(across);
        var toCamp = Enumerable.Reverse(there).ToList();
        return new Theatre(road, field, camp, @in, home, camp.In, away, new WarWay(there), new WarWay(toCamp));
    }

    /// <summary>Along the road, off it, and to a place in the country.</summary>
    /// <param name="path">From that place to the road.</param>
    /// <param name="to">Where they halt, past the end of the path, or null for the end itself.</param>
    private static WarWay Marched(WarRoad road, double from, double joins, List<P2> path, P2? to)
    {
        double leaves = joins + Math.Sign(from - joins) * Math.Min(9, Math.Abs(from - joins) / 2);
        var line = road.March(from, leaves);
        line.AddRange(Enumerable.Reverse(Country(road, path)));
        if (to is { } end) line.Add(end);
        return new WarWay(line);
    }

    private static WarWay Leaving(WarRoad road, P2 from, List<P2> path, double joins, double to, bool first = true)
    {
        var line = new List<P2>();
        if (first && (from - path[0]).Length > 0.5) line.Add(from);
        line.AddRange(Country(road, path));
        line.AddRange(road.March(joins + Math.Sign(to - joins) * Math.Min(9, Math.Abs(to - joins) / 2), to));
        return new WarWay(line);
    }

    /// <summary>The part of a path that is not on the road yet.</summary>
    private static List<P2> Country(WarRoad road, List<P2> path)
    {
        int last = path.Count - 1;
        while (last > 0) { road.Nearest(path[last], out double off); if (off > 5) break; last--; }
        return path.GetRange(0, last + 1);
    }

    // ---------------------------------------------------------------- for whoever draws it

    /// <summary>The ground as it is, roads and rivers dug into it, about a place.</summary>
    public Func<P2, double> Levels(P2 middle)
    {
        var worked = new WorkedGround(_land.Ground, _land.Around(Map.World(middle), 130).Earthworks);
        return p => worked.At(Map.World(p), 1).HeightMeters;
    }

    /// <summary>What has to be cleared for a site, or null if it is open already.</summary>
    public Patch? ClearingFor(WarSite site)
    {
        if (!site.Wild) return null;
        // Laid counter-clockwise, a little rounder than the ground itself.
        var c = new Vec3[8];
        for (int i = 0; i < 4; i++)
        {
            P2 a = site.Box.Corner(i), b = site.Box.Corner(i + 1);
            c[2 * i] = Map.World(P2.Lerp(a, b, 0.12));
            c[2 * i + 1] = Map.World(P2.Lerp(a, b, 0.88));
        }
        P2 one = Map.Local(c[0]), two = Map.Local(c[1]), three = Map.Local(c[2]);
        if ((two - one).Cross(three - two) < 0) Array.Reverse(c);
        return new Patch(Cover.Pasture, c, WarMap.Heading(site.Front), (int)(Geo.Hash((long)(site.Middle.X * 10), (long)(site.Middle.Y * 10)) * 1e6));
    }
}
