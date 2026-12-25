using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>One of the great routes: a chain of roads and lanes with one main thing going along it.</summary>
/// <param name="Good">What it is named for.</param>
/// <param name="BySea">Most of it is water.</param>
/// <param name="Stops">The settlements along it, from where the goods come to where they go.</param>
/// <param name="Legs">The roads and lanes between them, one fewer.</param>
/// <param name="Worth">Pennies' worth of its good that go along it in a year, on the average of its length.</param>
public sealed record TradeRoute(int Id, string Name, Good Good, bool BySea, IReadOnlyList<int> Stops, IReadOnlyList<TradeLeg> Legs, double Km, double Worth);

/// <summary>Finds the busiest chains and names them.</summary>
internal static class GreatRoutes
{
    private const int Most = 28, Goods = 26;

    /// <summary>A route goes on for as long as this much of what it carries at its busiest is still aboard.</summary>
    private const double Tail = 0.25;

    /// <summary>Nobody has a name for anything longer, kilometres. A day at sea counts for little.</summary>
    private const double LongestByLand = 2600;

    /// <summary>How far apart two of them are when neither takes anything from the other's fame, metres.</summary>
    private const double Elbow = 2_500_000;

    private sealed record Chain(int[] Ways, int[] Stops, Good Good, double Km, double SeaKm, double Score, double Worth);

    public static IReadOnlyList<TradeRoute> Find(TradeNetwork net)
    {
        int ways = net.WayCount;
        // Pennies a year of each good on each directed way.
        var load = new double[Goods][];
        for (int g = 0; g < Goods; g++) load[g] = new double[2 * ways];
        Parallel.For(0, 2 * ways, d =>
        {
            foreach (int f in net.LoadsOn(d)) load[(int)net.AllFlows[f].Good][d] += net.AllFlows[f].Worth;
        });
        var outOf = new List<int>[net.Towns.Count];
        for (int i = 0; i < outOf.Length; i++) outOf[i] = new();
        for (int way = 0; way < ways; way++)
        {
            var (from, to) = net.Ends(way);
            outOf[from].Add(2 * way);
            outOf[to].Add(2 * way + 1);
        }

        var candidates = new Chain?[Goods][];
        Parallel.For(0, Goods, g => candidates[g] = Chains(net, (Good)g, load[g], outOf).ToArray());

        var taken = new HashSet<int>();
        var ofGood = new int[Goods];
        var chosen = new List<Chain>();
        var left = candidates.SelectMany(c => c).OfType<Chain>().OrderByDescending(c => c.Score).ThenBy(c => c.Ways[0]).ThenBy(c => c.Good).ToList();
        while (chosen.Count < Most && left.Count > 0)
        {
            // Every country has its own great road, and does not care that there are ten greater ones elsewhere.
            double Fame(Chain c)
            {
                double alone = chosen.Select(o => Geo.Meters(Middle(net, o), Middle(net, c))).DefaultIfEmpty(Elbow).Min();
                return c.Score * Math.Sqrt(Math.Clamp(alone / Elbow, 0.05, 1));
            }
            Chain best = left.MaxBy(Fame)!;
            left.Remove(best);
            if (ofGood[(int)best.Good] >= 2 || best.Ways.Count(w => taken.Contains(w / 2)) > 0.25 * best.Ways.Length) continue;
            if (chosen.Any(c => c.Good == best.Good && c.Stops.Intersect(best.Stops).Count() > 2)) continue;
            ofGood[(int)best.Good]++;
            foreach (int w in best.Ways) taken.Add(w / 2);
            chosen.Add(best);
        }
        chosen = chosen.OrderByDescending(c => c.Score).ToList();

        var names = new HashSet<string>();
        return chosen.Select((c, id) => new TradeRoute(id, Christen(net, c, names), c.Good, c.SeaKm > 0.5 * c.Km, c.Stops,
                                                       c.Ways.Select(net.LegOf).ToArray(), c.Km, c.Worth)).ToList();
    }

    private static Vec3 Middle(TradeNetwork net, Chain chain) => net.Towns[chain.Stops[chain.Stops.Length / 2]].Position;

    /// <summary>The chains of one good, each grown both ways from the busiest stretch that is left.</summary>
    private static IEnumerable<Chain> Chains(TradeNetwork net, Good good, double[] load, List<int>[] outOf)
    {
        var used = new HashSet<int>();
        int[] order = Enumerable.Range(0, load.Length).Where(d => load[d] > 0)
                                .OrderByDescending(d => load[d] * net.KmOf(d / 2)).ThenBy(d => d).Take(1200).ToArray();
        int found = 0;
        foreach (int seed in order)
        {
            if (found == 14) yield break;
            if (used.Contains(seed / 2)) continue;
            var ways = new LinkedList<int>();
            ways.AddFirst(seed);
            var (a, b) = EndsOf(net, seed);
            var seen = new HashSet<int> { a, b };
            var stops = new LinkedList<int>();
            stops.AddFirst(a);
            stops.AddLast(b);
            double least = Tail * load[seed], length = Tiring(seed);
            double Tiring(int d) => net.KmOf(d / 2) * (net.IsSea(d / 2) ? 0.35 : 1);
            while (length < LongestByLand)
            {
                int next = outOf[b].Where(d => load[d] >= least && !seen.Contains(EndsOf(net, d).To)).OrderByDescending(d => load[d]).ThenBy(d => d).FirstOrDefault(-1);
                if (next < 0) break;
                b = EndsOf(net, next).To;
                length += Tiring(next);
                seen.Add(b);
                ways.AddLast(next);
                stops.AddLast(b);
            }
            while (length < LongestByLand)
            {
                // Against the stream: the ways out of here, turned about.
                int next = outOf[a].Select(d => d ^ 1).Where(d => load[d] >= least && !seen.Contains(EndsOf(net, d).From)).OrderByDescending(d => load[d]).ThenBy(d => d).FirstOrDefault(-1);
                if (next < 0) break;
                a = EndsOf(net, next).From;
                length += Tiring(next);
                seen.Add(a);
                ways.AddFirst(next);
                stops.AddFirst(a);
            }
            foreach (int w in ways) used.Add(w / 2);
            double km = ways.Sum(w => net.KmOf(w / 2)), sea = ways.Where(w => net.IsSea(w / 2)).Sum(w => net.KmOf(w / 2));
            if (km < 350 || ways.Count < 3) continue;
            found++;
            double carried = ways.Sum(w => load[w] * net.KmOf(w / 2));
            // Corn is worth more than all the silk in the world put together, but nobody sings about it.
            double fame = Math.Pow(Wares.Of(good).Worth, 0.3);
            yield return new Chain(ways.ToArray(), stops.ToArray(), good, km, sea, Math.Pow(carried, 0.6) * fame, carried / km);
        }
    }

    private static (int From, int To) EndsOf(TradeNetwork net, int directed)
    {
        var (from, to) = net.Ends(directed / 2);
        return directed % 2 == 0 ? (from, to) : (to, from);
    }

    private static string Christen(TradeNetwork net, Chain chain, HashSet<string> names)
    {
        var (land, sea) = TradeNames.RouteNames(chain.Good);
        string[] plain = chain.SeaKm > 0.5 * chain.Km ? sea : land;
        Settlement greatest = chain.Stops.Select(s => net.Towns[s]).MaxBy(s => s.Population)!;
        int turn = Geo.Hash(chain.Stops[0], chain.Stops[^1]) < 0.5 ? 0 : 1;
        IEnumerable<string> ideas = Enumerable.Range(0, plain.Length).Select(i => plain[(i + turn) % plain.Length])
            .Concat(plain.Select(p => $"{greatest.Name} {p}")).Append($"Old {greatest.Name} {plain[0]}");
        foreach (string name in ideas) if (names.Add(name)) return name;
        return plain[0];
    }
}
