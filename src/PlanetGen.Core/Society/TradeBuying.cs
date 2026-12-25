using System.Runtime.InteropServices;
using PlanetGen.Core.Civilization;

namespace PlanetGen.Core.Society;

public sealed partial class TradeNetwork
{
    /// <summary>What a townsman pays, a kilogram, rather than send for something himself: he buys at the nearest city's market.</summary>
    private const double Retail = 0.05;

    /// <summary>
    /// Taken of what goods are worth by every town that a road goes through. Freight is nothing to a bale of silk;
    /// this is what keeps it from going round the world, and what sends it by sea.
    /// </summary>
    private const double Toll = 0.02;

    /// <summary>Sales as they are struck, each with the ways it goes by.</summary>
    private sealed class Ledger
    {
        public readonly List<(Good Good, int From, int To, double Tonnes, double Price, int Ways)> Sales = new();
        public readonly List<int> Path = new();
    }

    /// <summary>How far it is, in pennies a kilogram, from the best of several places to everywhere else.</summary>
    private sealed class Reach
    {
        public readonly float[] Cost;
        public readonly int[] Arc, Before, Source;
        private readonly TradeNetwork _net;
        private readonly PriorityQueue<int, float> _queue = new();

        public Reach(TradeNetwork net)
        {
            _net = net;
            int nodes = net._townOf.Length;
            Cost = new float[nodes];
            Arc = new int[nodes];
            Before = new int[nodes];
            Source = new int[nodes];
        }

        /// <param name="starts">The places, and what the goods cost there.</param>
        /// <param name="byLand">How much more trouble than corn they are by road.</param>
        /// <param name="bySea">The same afloat.</param>
        /// <param name="toll">Pennies a kilogram taken at every town on the road, and for the risk at sea.</param>
        /// <param name="most">Where to give up.</param>
        /// <param name="visit">Told of every town as it is reached, nearest first; says whether to go on.</param>
        public void From(IEnumerable<(int Town, double Start)> starts, double byLand = 1, double bySea = 1, double toll = 0,
                         double most = double.PositiveInfinity, Func<int, float, bool>? visit = null)
        {
            Array.Fill(Cost, float.PositiveInfinity);
            _queue.Clear();
            foreach (var (town, start) in starts)
            {
                if (start >= Cost[town]) continue;
                (Cost[town], Arc[town], Before[town], Source[town]) = ((float)start, -1, -1, town);
                _queue.Enqueue(town, (float)start);
            }
            float land = (float)byLand, sea = (float)bySea, due = (float)toll;
            while (_queue.TryDequeue(out int at, out float cost))
            {
                if (cost > Cost[at]) continue;
                if (visit != null && at < _net._towns.Count && !visit(at, cost)) return;
                for (int a = _net._first[at]; a < _net._first[at + 1]; a++)
                {
                    float total = cost + _net._land[a] * land + _net._sea[a] * sea + _net._porters[a] + _net._dues[a] * due;
                    int next = _net._to[a];
                    if (total >= Cost[next] || total > most) continue;
                    (Cost[next], Arc[next], Before[next], Source[next]) = (total, a, at, Source[at]);
                    _queue.Enqueue(next, total);
                }
            }
        }

        /// <summary>Writes down the directed ways from the source to a town.</summary>
        /// <returns>How many there are.</returns>
        public int Trace(int town, List<int> path)
        {
            int start = path.Count;
            for (int at = town; Before[at] >= 0; at = Before[at])
                if (_net._along[Arc[at]] >= 0) path.Add(_net._along[Arc[at]]);
            path.Reverse(start, path.Count - start);
            return path.Count - start;
        }
    }

    /// <summary>Whose market each small town goes to.</summary>
    private Reach NearestCity()
    {
        var reach = new Reach(this);
        reach.From(_towns.Where(s => s.Rank != SettlementRank.Town).Select(s => (s.Id, 0.0)));
        return reach;
    }

    /// <summary>
    /// Finds everybody who wants one kind of goods a seller. Whoever can be served cheapest goes first. When a
    /// maker has sold out, those left over look for the next cheapest among the rest.
    /// </summary>
    private Ledger Sell(Good good, Reach market)
    {
        int n = _towns.Count, g = (int)good;
        Ware ware = Wares.Of(good);
        double toll = Toll * ware.Worth;
        var book = new Ledger();
        var stock = new double[n];
        var gate = new double[n];
        var makers = new List<(int Town, double Start)>();
        for (int i = 0; i < n; i++)
            foreach (Produce p in _produce.Makes[i])
                if (p.Good == good)
                {
                    (stock[i], gate[i]) = (p.Tonnes, p.Price);
                    makers.Add((i, p.Price));
                }
        if (makers.Count == 0) return book;

        var reach = new Reach(this);
        reach.From(makers, ware.ByLand, ware.BySea, toll);
        for (int i = 0; i < n; i++)
            _prices[i * Goods + g] = gate[i] > 0 ? (float)gate[i] : float.IsInfinity(reach.Cost[i]) ? 0 : reach.Cost[i];

        // Small towns with no maker nearer than their market leave it to the city to send for the stuff.
        var need = new double[n];
        var shops = new List<int>();
        var resale = new double[n];
        for (int i = 0; i < n; i++)
        {
            need[i] = _produce.Needs[i * Goods + g];
            if (need[i] <= 0 || float.IsInfinity(reach.Cost[i])) continue;
            if (_towns[i].Rank != SettlementRank.Town || float.IsInfinity(market.Cost[i])) continue;
            double direct = reach.Cost[i] - gate[reach.Source[i]];
            if (direct <= market.Cost[i] + Retail) continue;
            shops.Add(i);
            resale[market.Source[i]] += need[i];
            need[i] = 0;
        }
        for (int i = 0; i < n; i++) need[i] += resale[i];

        // A trade grows with the custom at its door, as far as there are hands for it.
        var custom = new double[n];
        for (int i = 0; i < n; i++) if (need[i] > 0) custom[reach.Source[i]] += need[i];
        foreach (var (i, _) in makers)
            stock[i] = Math.Min(0.6 * stock[i] + 0.75 * custom[i], TradeProduce.MostPerHead * _towns[i].Population / ware.Worth / 1000);
        var sold = new double[n];

        // Nobody pays any price for a cartload of stone.
        double most = 1.8 * ware.Worth + 0.15 + Math.Min(ware.Worth, 0.3);
        var wanted = (double[])need.Clone();
        var paid = new double[n];
        var struck = new Dictionary<(int, int), int>();
        const int rounds = 8;
        for (int round = 0; round < rounds; round++)
        {
            // The last of them take whatever is nearest; its makers will have to work late.
            bool last = round == rounds - 1;
            if (round > 0) reach.From(makers.Where(m => last || stock[m.Town] > 0), ware.ByLand, ware.BySea, toll);
            int[] buyers = Enumerable.Range(0, n).Where(i => need[i] > 0 && reach.Cost[i] <= most).ToArray();
            if (buyers.Length == 0) break;
            Array.Sort(buyers.Select(i => (reach.Cost[i], i)).ToArray(), buyers);
            foreach (int i in buyers)
            {
                int maker = reach.Source[i];
                double take = last ? need[i] : Math.Min(need[i], stock[maker]);
                // Not worth harnessing a horse for.
                if (take <= 0 || (take < need[i] && take < 0.08 * wanted[i])) continue;
                stock[maker] = Math.Max(0, stock[maker] - take);
                sold[maker] += take;
                if (stock[maker] < 0.01 * take) stock[maker] = 0;
                need[i] = take >= need[i] * 0.97 ? 0 : need[i] - take;
                paid[i] += take * reach.Cost[i];
                // Coming back for more to the same maker is the same trade.
                if (struck.TryGetValue((maker, i), out int sale)) book.Sales[sale] = book.Sales[sale] with { Tonnes = book.Sales[sale].Tonnes + take };
                else
                {
                    struck[(maker, i)] = book.Sales.Count;
                    book.Sales.Add((good, maker, i, take, reach.Cost[i], reach.Trace(i, book.Path)));
                }
            }
        }
        for (int i = 0; i < n; i++)
            if (wanted[i] > 0 && need[i] < wanted[i]) _prices[i * Goods + g] = (float)(paid[i] / (wanted[i] - need[i]));

        // The books of the year say what was really made. Something is always left in the barn.
        foreach (var (i, _) in makers)
            for (int k = 0; k < _produce.Makes[i].Length; k++)
                if (_produce.Makes[i][k] is var p && p.Good == good) _produce.Makes[i][k] = p with { Tonnes = Math.Max(sold[i] * 1.1, 0.1 * p.Tonnes) };

        foreach (int i in shops)
        {
            int city = market.Source[i];
            double had = 1 - need[city] / wanted[city];
            if (had < 0.05) continue;
            double price = _prices[city * Goods + g] * 1.08 + market.Cost[i];
            _prices[i * Goods + g] = (float)price;
            book.Sales.Add((good, city, i, _produce.Needs[i * Goods + g] * had, price, market.Trace(i, book.Path)));
        }
        return book;
    }

    /// <summary>
    /// Trade for the sake of what is made better elsewhere. Every city deals with the greatest of those within
    /// reach whether it could do without them or not, and every port with the ports its lanes lead to.
    /// </summary>
    private Ledger Fairs()
    {
        int n = _towns.Count;
        var dealings = new List<(int To, float Cost, int[] Path)>[n];
        using var spare = new ThreadLocal<Reach>(() => new Reach(this));
        Parallel.For(0, n, i =>
        {
            Settlement home = _towns[i];
            var found = dealings[i] = new();
            if (home.Rank != SettlementRank.Town)
            {
                Reach reach = spare.Value!;
                var met = new List<(int Town, float Cost)>();
                reach.From(new[] { (i, 0.0) }, most: 2.5, visit: (town, cost) =>
                {
                    if (town != i && _towns[town].Rank != SettlementRank.Town) met.Add((town, cost));
                    return met.Count < 18;
                });
                foreach (var (town, cost) in met.OrderByDescending(m => Math.Sqrt(_towns[m.Town].Population) / (0.12 + m.Cost)).ThenBy(m => m.Town)
                                                .Take(home.Rank == SettlementRank.Capital ? 7 : 3))
                {
                    var path = new List<int>();
                    reach.Trace(town, path);
                    found.Add((town, cost, path.ToArray()));
                }
            }
            if (_quayOf[i] < 0) return;
            foreach (int a in Enumerable.Range(_first[_quayOf[i]], _first[_quayOf[i] + 1] - _first[_quayOf[i]]).Where(a => _along[a] >= 0)
                                        .OrderByDescending(a => Math.Sqrt(_towns[_townOf[_to[a]]].Population) / (0.03 + _sea[a])).ThenBy(a => a).Take(3))
                found.Add((_townOf[_to[a]], _sea[a] + 2 * (float)Wares.Handling, new[] { _along[a] }));
        });

        var book = new Ledger();
        var done = new HashSet<(int, int, bool)>();
        for (int i = 0; i < n; i++)
            foreach (var (to, cost, path) in dealings[i])
                if (done.Add((Math.Min(i, to), Math.Max(i, to), IsSea(path[0] / 2)))) Exchange(book, i, to, cost, path, 12, false);
        return book;
    }

    /// <summary>Each sends the other the best of what it makes and they do not.</summary>
    private void Exchange(Ledger book, int a, int b, float cost, int[] path, double penniesEach, bool needy)
    {
        double bill = penniesEach * Math.Sqrt((double)_towns[a].Population * _towns[b].Population);
        void Send(int from, int to, IEnumerable<int> ways)
        {
            Produce[] own = _produce.Makes[from], theirs = _produce.Makes[to];
            var fit = own.Where(p => theirs.All(q => q.Good != p.Good) && Wares.Of(p.Good).Worth > 0.7 * cost)
                         .OrderByDescending(p => Math.Min(Wares.Of(p.Good).Worth, 30)).ToList();
            if (fit.Count == 0)
            {
                // Two of a kind. One of them will always have had the better year.
                if (!needy && from == b) return;
                fit.Add(own.MaxBy(p => Wares.Of(p.Good).Worth));
            }
            // Not always the dearest, or a city would send nothing but silk.
            Produce sent = fit[(int)(Landscape.Geo.Hash(from, to, 0xFA1) * Math.Min(fit.Count, 3) * 0.999)];
            Ware ware = Wares.Of(sent.Good);
            double tonnes = bill / ware.Worth / 1000 * (ware.Worth < 0.5 ? 0.3 : 1);
            int count = book.Path.Count;
            book.Path.AddRange(ways);
            book.Sales.Add((sent.Good, from, to, tonnes, sent.Price + cost, book.Path.Count - count));
        }
        Send(a, b, path);
        Send(b, a, path.Reverse().Select(w => w ^ 1));
    }

    /// <summary>
    /// Sees to it that nobody with a way out of town is without a partner, and that every city has some trade
    /// by road.
    /// </summary>
    private Ledger Neighbours()
    {
        int n = _towns.Count;
        var some = new bool[n];
        var byRoad = new bool[n];
        foreach (TradeFlow f in _flows)
        {
            some[f.From] = some[f.To] = true;
            if (!IsSea(_path[_pathAt[f.Id]] / 2)) byRoad[f.From] = true;
            if (!IsSea(_path[_pathAt[f.Id + 1] - 1] / 2)) byRoad[f.To] = true;
        }
        var book = new Ledger();
        for (int i = 0; i < n; i++)
        {
            if (some[i] && (byRoad[i] || _towns[i].Rank == SettlementRank.Town)) continue;
            int best = -1;
            for (int a = _first[i]; a < _first[i + 1]; a++)
                if (_along[a] >= 0 && (best < 0 || _land[a] < _land[best])) best = a;
            if (best < 0) continue;
            Exchange(book, i, _townOf[_to[best]], _land[best], new[] { _along[best] }, 6, true);
            MadeUp++;
        }
        return book;
    }

    private void Enter(Ledger book, Dictionary<(Good, int, int), int> known)
    {
        int at = 0;
        foreach (var (good, from, to, tonnes, price, ways) in book.Sales)
        {
            double km = 0;
            bool sea = false;
            for (int k = at; k < at + ways; k++)
            {
                km += KmOf(book.Path[k] / 2);
                sea |= IsSea(book.Path[k] / 2);
            }
            at += ways;
            if (ways == 0) continue;
            if (known.TryGetValue((good, from, to), out int same)
                && CollectionsMarshal.AsSpan(_path)[_pathAt[same].._pathAt[same + 1]].SequenceEqual(CollectionsMarshal.AsSpan(book.Path).Slice(at - ways, ways)))
            {
                _flows[same] = _flows[same] with { Tonnes = _flows[same].Tonnes + tonnes };
                continue;
            }
            known[(good, from, to)] = _flows.Count;
            _flows.Add(new TradeFlow(_flows.Count, good, from, to, tonnes, price, km, sea));
            _path.AddRange(book.Path.GetRange(at - ways, ways));
            _pathAt.Add(_path.Count);
        }
    }

    private (int[], int[]) FileByTown()
    {
        int n = _towns.Count;
        var at = new int[n + 1];
        foreach (TradeFlow f in _flows)
        {
            at[f.From + 1]++;
            at[f.To + 1]++;
        }
        for (int i = 0; i < n; i++) at[i + 1] += at[i];
        var next = (int[])at.Clone();
        var filed = new int[at[n]];
        foreach (TradeFlow f in _flows)
        {
            filed[next[f.From]++] = f.Id;
            filed[next[f.To]++] = f.Id;
        }
        double[] worth = _flows.Select(f => f.Worth).ToArray();
        var greatest = Comparer<int>.Create((a, b) => worth[a] != worth[b] ? worth[b].CompareTo(worth[a]) : a - b);
        Parallel.For(0, n, i => Array.Sort(filed, at[i], at[i + 1] - at[i], greatest));
        return (at, filed);
    }

    private (int[], int[], float[]) LoadWays()
    {
        var at = new int[2 * _ways + 1];
        foreach (int way in _path) at[way + 1]++;
        for (int i = 0; i < 2 * _ways; i++) at[i + 1] += at[i];
        var next = (int[])at.Clone();
        var loads = new int[_path.Count];
        for (int f = 0; f < _flows.Count; f++)
            for (int k = _pathAt[f]; k < _pathAt[f + 1]; k++) loads[next[_path[k]]++] = f;

        const double far = 500;
        var picks = new float[loads.Length];
        var through = new double[_ways];
        Parallel.For(0, _ways, way =>
        {
            Span<double> worth = stackalloc double[Goods];
            for (int d = 2 * way; d < 2 * way + 2; d++)
            {
                double total = 0;
                for (int k = at[d]; k < at[d + 1]; k++)
                {
                    TradeFlow f = _flows[loads[k]];
                    Ware ware = Wares.Of(f.Good);
                    double trips = f.Tonnes * 1000 / (IsSea(way) ? ware.ShipKg : ware.CartKg);
                    _tonnes[d] += f.Tonnes;
                    // A chest of silk has the hold to itself in the reckoning but not at sea.
                    _carts[d] += IsSea(way) ? f.Tonnes * 1000 / Math.Max(ware.ShipKg, 25_000) : trips;
                    worth[(int)f.Good] += f.Worth;
                    if (f.Km > far) through[way] += f.Worth;
                    // Were it by the number of carts alone, there would be nothing to be seen but corn.
                    total += Math.Pow(trips, 0.45);
                    picks[k] = (float)total;
                }
            }
            int main = 0;
            for (int g = 1; g < Goods; g++) if (worth[g] > worth[main]) main = g;
            _main[way] = (Good)main;
        });

        // The cube root, or nearly, since the busiest carries hundreds of times as much as the middling.
        void Rank(Func<int, double> size, float[] into)
        {
            foreach (var (from, to) in new[] { (0, _roads), (_roads, _ways) })
            {
                double busiest = 1e-9;
                for (int way = from; way < to; way++) busiest = Math.Max(busiest, size(way));
                for (int way = from; way < to; way++) into[way] = (float)Math.Pow(size(way) / busiest, 0.33);
            }
        }
        Rank(way => _carts[2 * way] + _carts[2 * way + 1], _share);
        Rank(way => through[way], _through);
        return (at, loads, picks);
    }

    /// <summary>What each good fetches in the middling town.</summary>
    private double[] Middling()
    {
        var result = new double[Goods];
        Parallel.For(0, Goods, g =>
        {
            float[] all = Enumerable.Range(0, _towns.Count).Select(i => _prices[i * Goods + g]).Where(p => p > 0).Order().ToArray();
            result[g] = all.Length > 0 ? all[all.Length / 2] : Wares.All[g].Worth;
        });
        return result;
    }
}
