using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Something a place makes to sell.</summary>
/// <param name="Tonnes">What it can part with in a year.</param>
/// <param name="Price">Pennies a kilogram at the gate.</param>
public readonly record struct Produce(Good Good, double Tonnes, double Price);

/// <summary>
/// What every settlement lives by, and what it has to buy.
///
/// The land decides most of it: vines want warmth and a slope, sheep want grass, furs want winter. On top
/// of that every trade has its own country, a few hundred kilometres across, because one weaver teaches the
/// next; without that every town of a climate would make the same things and have nothing to sell its
/// neighbour. Ores lie where they lie.
/// </summary>
internal sealed class TradeProduce
{
    private const int Goods = 26;

    /// <summary>Pennies' worth that one inhabitant can turn out in a year, at the outside.</summary>
    internal const double MostPerHead = 700;

    /// <summary>What is made is this much more than what is wanted, so that a buyer has a choice.</summary>
    private const double Plenty = 1.3;

    private readonly Civilization.Civilization _people;
    private readonly Planet _planet;
    private readonly int[] _group;

    /// <summary>What each place makes, its main trade first.</summary>
    public Produce[][] Makes { get; }

    /// <summary>Tonnes a year that each place wants and does not make, by settlement and then by good.</summary>
    public float[] Needs { get; }

    /// <param name="group">Which settlements can reach each other at all: the same number for those that can.</param>
    public TradeProduce(Civilization.Civilization people, int[] group)
    {
        _people = people;
        _planet = people.Planet;
        _group = group;
        IReadOnlyList<Settlement> all = people.Settlements;
        int n = all.Count;
        Makes = new Produce[n][];
        Needs = new float[n * Goods];

        var noise = new SimplexNoise3D[Goods];
        for (int g = 0; g < Goods; g++) noise[g] = new SimplexNoise3D(_planet.Options.Seed * 31 + 977 * (g + 1));

        // How well each good would do in each place, by the land alone and then with everything else.
        var suits = new float[n * Goods];
        var score = new float[n * Goods];
        Parallel.For(0, n, i =>
        {
            for (int g = 0; g < Goods; g++)
            {
                double suit = Suit(all[i], (Good)g, noise[g]);
                double country = Math.Clamp(0.55 + 1.25 * noise[g].Fbm(all[i].Position, 2, 7), 0.1, 1.25);
                suits[i * Goods + g] = (float)suit;
                score[i * Goods + g] = (float)(suit * country * Wares.Known(all[i].Culture, (Good)g) * TownWork(all[i], (Good)g)
                                               * (0.8 + 0.4 * Geo.Hash(all[i].Id, g, 0x7A1)));
            }
        });

        var made = new List<(Good Good, float Score)>[n];
        for (int i = 0; i < n; i++)
        {
            double wanted = 2.1 + 3.3 * Math.Log10(all[i].Population / 1200.0);
            int count = Math.Clamp((int)(wanted + Geo.Hash(all[i].Id, 0x7A2)), 2, 8);
            made[i] = Enumerable.Range(0, Goods).Select(g => ((Good)g, score[i * Goods + g]))
                                .OrderByDescending(x => x.Item2).ThenBy(x => x.Item1).Take(count)
                                .Where((x, rank) => rank < 2 || x.Item2 > 0.12).ToList();
        }
        FillGaps(all, made, suits, score);

        for (int i = 0; i < n; i++)
            for (int g = 0; g < Goods; g++)
                if (!made[i].Any(m => (int)m.Good == g)) Needs[i * Goods + g] = (float)Want(all[i], (Good)g);

        Price(all, made);
    }

    // ---------------------------------------------------------------- what the land gives

    private double Suit(Settlement s, Good good, SimplexNoise3D noise)
    {
        double t = _planet.RegionTemperature[s.Region], m = _planet.RegionMoisture[s.Region], high = _planet.RegionElevation[s.Region];
        double steep = _planet.RegionGradient[s.Region].Length, fertile = _people.RegionFertility[s.Region];
        double wood = Geo.Smooth(0.42, 0.68, m) * Geo.Smooth(0.10, 0.24, t);
        double grass = Around(m, 0.40, 0.17) * Around(t, 0.58, 0.25);
        double hills = Geo.Smooth(0.6, 1.8, steep);
        double upland = Math.Max(Geo.Smooth(0.06, 0.28, high), Geo.Smooth(0.9, 2.6, steep));
        double sea = s.IsPort ? 1 : 0, river = s.OnRiver ? 1 : 0;
        // Veins are smaller than countries, and most of the world has none.
        double Vein(double rare) => Geo.Smooth(rare, rare + 0.22, noise.Fbm(s.Position, 2, 17));

        return good switch
        {
            Good.Grain => 1.15 * fertile * Around(t, 0.6, 0.32),
            Good.Flour => (0.25 + 0.45 * river) * fertile,
            Good.Ale => 0.6 * Around(t, 0.48, 0.17) * (0.3 + fertile),
            Good.Wine => 1.1 * Around(t, 0.70, 0.10) * Around(m, 0.42, 0.17) * (0.65 + 0.35 * hills),
            Good.OliveOil => 1.1 * Around(t, 0.80, 0.09) * Around(m, 0.34, 0.14),
            Good.SaltFish => sea * (0.55 + 0.75 * (1 - Geo.Smooth(0.35, 0.75, t))),
            // Pans on a hot dry shore, or a mine.
            Good.Salt => Math.Max(sea * Geo.Smooth(0.5, 0.75, t) * (1 - Geo.Smooth(0.4, 0.62, m)) * 1.2, 0.9 * Vein(0.30)),
            Good.Honey => 0.75 * wood * Around(t, 0.45, 0.17),
            Good.Spices => 1.5 * Geo.Smooth(0.78, 0.90, t) * Geo.Smooth(0.55, 0.78, m),
            Good.Wool => 1.05 * grass * (0.75 + 0.25 * hills),
            Good.Cloth => 0.75 * (0.6 + 0.4 * river) * Around(t, 0.55, 0.3),
            Good.Linen => 0.75 * Around(t, 0.48, 0.17) * Around(m, 0.64, 0.16),
            Good.Silk => 1.2 * Around(t, 0.76, 0.09) * Around(m, 0.58, 0.15),
            Good.Dyes => 0.55 * Around(t, 0.68, 0.2) * Around(m, 0.5, 0.2),
            Good.Furs => 1.3 * (1 - Geo.Smooth(0.28, 0.48, t)) * (0.35 + 0.65 * wood),
            Good.Hides => 0.55 * Math.Max(grass, 0.8 * Around(t, 0.8, 0.15) * Around(m, 0.4, 0.15)),
            Good.Timber => 0.72 * wood * (0.7 + 0.3 * Math.Max(river, sea)),
            Good.Tar => 0.95 * wood * Around(t, 0.30, 0.15),
            Good.Stone => 0.6 * upland * Geo.Smooth(-0.15, 0.35, noise.Fbm(s.Position, 2, 23)),
            Good.Iron => 1.1 * Vein(0.12) * (0.35 + 0.65 * upland),
            Good.Copper => 1.1 * Vein(0.28) * (0.25 + 0.75 * upland),
            Good.Silver => 1.2 * Vein(0.36) * upland,
            Good.Tools => 0.75 * (0.7 + 0.3 * river),
            Good.Pottery => 0.42 * (1 - 0.6 * upland) * (0.6 + 0.4 * river),
            Good.Books => 0.9,
            Good.Horses => 0.95 * Around(m, 0.34, 0.12) * Around(t, 0.6, 0.22) * (1 - 0.5 * hills),
            _ => 0
        };
    }

    private static double Around(double v, double best, double wide)
    {
        double d = (v - best) / wide;
        return Math.Exp(-d * d);
    }

    /// <summary>Workshops gather in cities, and the land is worked from small places.</summary>
    private static double TownWork(Settlement s, Good good)
    {
        double city = Geo.Smooth(Math.Log(1800), Math.Log(26000), Math.Log(s.Population));
        double least = good switch { Good.Books => 17000, Good.Silk => 5000, Good.Tools => 2200, Good.Cloth => 1500, _ => 0 };
        if (s.Population < least) return 0;
        // Flax is spun and woven in farmhouses.
        if (good == Good.Linen) return 1;
        return Wares.Of(good).Craft ? 0.35 + 0.95 * city : good is Good.SaltFish or Good.Wine ? 1 - 0.25 * city : 1 - 0.6 * city;
    }

    /// <summary>
    /// What nobody in a country makes, those best placed for it take up. Only what will not grow there at all
    /// stays wanting.
    /// </summary>
    private void FillGaps(IReadOnlyList<Settlement> all, List<(Good Good, float Score)>[] made, float[] suits, float[] score)
    {
        foreach (var country in Enumerable.Range(0, all.Count).GroupBy(i => _group[i]))
        {
            int[] who = country.ToArray();
            if (who.Length < 12) continue;
            for (int g = 0; g < Goods; g++)
            {
                int least = 1 + who.Length / 220, have = who.Count(i => made[i].Any(m => (int)m.Good == g));
                if (have >= least) continue;
                foreach (int i in who.Where(i => suits[i * Goods + g] > 0.03 && !made[i].Any(m => (int)m.Good == g))
                                     .OrderByDescending(i => suits[i * Goods + g] * (0.3 + score[i * Goods + g])).ThenBy(i => i).Take(least - have))
                {
                    // In the place of the least of its trades, if it has as many as it can keep up.
                    if (made[i].Count >= 3) made[i].RemoveAt(made[i].Count - 1);
                    made[i].Insert(1, ((Good)g, Math.Max(0.4f, score[i * Goods + g])));
                }
            }
        }
    }

    // ---------------------------------------------------------------- what people want

    private double Want(Settlement s, Good good)
    {
        Ware ware = Wares.Of(good);
        // A small town mills and brews for itself, and builds with what it digs up.
        if (s.Rank == SettlementRank.Town && good is (Good.Flour or Good.Ale or Good.Stone)) return 0;
        double t = _planet.RegionTemperature[s.Region];
        double city = s.Rank == SettlementRank.Town ? 1 : s.Rank == SettlementRank.City ? ware.City : ware.City * 1.35;
        double kilograms = ware.PerHead * city * s.Population * good switch
        {
            Good.Grain or Good.Flour => 1.5 - _people.RegionFertility[s.Region],
            Good.Timber => 1.5 - Geo.Smooth(0.42, 0.68, _planet.RegionMoisture[s.Region]),
            Good.Tar => s.IsPort ? 8 : 0.5,
            Good.Furs => 1.8 - 1.6 * Geo.Smooth(0.35, 0.8, t),
            Good.Ale => s.Culture is Culture.French or Culture.Iberian ? 0.4 : 1.2,
            Good.Wine => s.Culture is Culture.French or Culture.Iberian ? 1.6 : 0.7,
            Good.OliveOil => s.Culture is Culture.Iberian ? 2.5 : s.Culture is Culture.French ? 1.2 : 0.5,
            _ => 1
        };
        return kilograms * ware.Worth < 90 ? 0 : kilograms / 1000;
    }

    /// <summary>
    /// Settles how much everybody makes: about as much as is wanted within reach, shared out by size and
    /// aptitude. Then what the workshops use up is wanted too.
    /// </summary>
    private void Price(IReadOnlyList<Settlement> all, List<(Good Good, float Score)>[] made)
    {
        int n = all.Count, groups = _group.Length == 0 ? 0 : _group.Max() + 1;
        var tonnes = new double[n * Goods];
        var wanted = new double[groups * Goods];
        var weight = new double[groups * Goods];
        double Share(int i, int rank) => Math.Pow(all[i].Population, 0.85) * (0.3 + made[i][rank].Score) / (1 + 0.45 * rank);

        void ShareOut(IEnumerable<Good> goods)
        {
            foreach (Good good in goods)
            {
                int g = (int)good;
                for (int i = 0; i < n; i++) wanted[_group[i] * Goods + g] += Needs[i * Goods + g];
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < made[i].Count; k++)
                        if (made[i][k].Good == good) weight[_group[i] * Goods + g] += Share(i, k);
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < made[i].Count; k++)
                        if (made[i][k].Good == good)
                        {
                            int at = _group[i] * Goods + g;
                            double fair = Plenty * wanted[at] * Share(i, k) / weight[at];
                            tonnes[i * Goods + g] = Math.Min(fair, MostPerHead * all[i].Population / Wares.Of(good).Worth / 1000);
                        }
            }
        }

        void UseUp(Good made, params (Good From, double Tonnes)[] stuff)
        {
            for (int i = 0; i < n; i++)
            {
                double output = tonnes[i * Goods + (int)made];
                if (output <= 0) continue;
                // Whoever also makes the raw stuff takes it out of their own sheds.
                foreach (var (from, each) in stuff)
                    if (tonnes[i * Goods + (int)from] <= 0) Needs[i * Goods + (int)from] += (float)(output / Plenty * each);
            }
        }

        // Those that grow their own must be known before the workshops ask for it.
        for (int i = 0; i < n; i++) foreach (var (good, _) in made[i]) tonnes[i * Goods + (int)good] = 1e-9;
        Good[] first = { Good.Cloth, Good.Tools, Good.SaltFish, Good.Flour, Good.Ale, Good.Books, Good.Silk };
        ShareOut(first);
        UseUp(Good.Cloth, (Good.Wool, 1.3), (Good.Dyes, 0.07));
        UseUp(Good.Silk, (Good.Dyes, 0.1));
        UseUp(Good.Tools, (Good.Iron, 1.1), (Good.Copper, 0.05));
        UseUp(Good.SaltFish, (Good.Salt, 0.25));
        UseUp(Good.Flour, (Good.Grain, 1.2));
        UseUp(Good.Ale, (Good.Grain, 0.25));
        UseUp(Good.Books, (Good.Hides, 3));
        ShareOut(Enumerable.Range(0, Goods).Select(g => (Good)g).Except(first));

        for (int i = 0; i < n; i++)
            Makes[i] = made[i].Select(m =>
            {
                // Those with a name for something sell it for less than they might, there being so much of it.
                double worth = Wares.Of(m.Good).Worth, name = Math.Min(1, 0.6 * m.Score + 0.4 * Geo.Hash(all[i].Id, (int)m.Good, 0x7A3));
                // On a lonely island nobody may be asking for it. They make a little all the same.
                double output = Math.Max(tonnes[i * Goods + (int)m.Good], 20 * all[i].Population / worth / 1000);
                return new Produce(m.Good, output, worth - name * Math.Min(0.3 * worth, 0.35));
            }).ToArray();
    }
}
