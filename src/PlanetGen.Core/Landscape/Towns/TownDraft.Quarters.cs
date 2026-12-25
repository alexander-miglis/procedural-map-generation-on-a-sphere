namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// What sort of house goes where. A street has a character of its own, by who settled there: weavers and
/// dyers with their lofts, old families in towers, the poor many to a house. The market has the best fronts.
/// </summary>
internal sealed partial class TownDraft
{
    private enum Quarter { Mixed, Market, Main, Crafts, Poor, Old }

    /// <param name="Weight">How often, against the others in the same list.</param>
    /// <param name="Most">How many alike may stand side by side.</param>
    private readonly record struct Sort(Structure What, double Weight, int Most = 1);

    private static readonly Sort[] AtMarket =
    [
        new(Structure.ArcadeHouse, 26, 3), new(Structure.MerchantHouse, 24, 2), new(Structure.NarrowHouse, 17, 3), new(Structure.WideHouse, 12), new(Structure.TownHouse, 14, 2), new(Structure.TowerHouse, 7)
    ];
    private static readonly Sort[] OnMain =
    [
        new(Structure.NarrowHouse, 20, 3), new(Structure.TownHouse, 20, 2), new(Structure.MerchantHouse, 14, 2), new(Structure.ArcadeHouse, 13, 2), new(Structure.WideHouse, 12),
        new(Structure.TerracedHouse, 11, 3), new(Structure.Workshop, 6), new(Structure.TowerHouse, 4)
    ];
    private static readonly Sort[] Ordinary =
    [
        new(Structure.TownHouse, 24, 2), new(Structure.TerracedHouse, 21, 4), new(Structure.NarrowHouse, 18, 3), new(Structure.WideHouse, 11), new(Structure.Workshop, 8),
        new(Structure.Tenement, 7), new(Structure.MerchantHouse, 4), new(Structure.Cottage, 5, 2), new(Structure.TowerHouse, 2)
    ];
    private static readonly Sort[] OfCrafts =
    [
        new(Structure.Workshop, 34, 3), new(Structure.TownHouse, 20, 2), new(Structure.TerracedHouse, 16, 3), new(Structure.NarrowHouse, 12, 2), new(Structure.WideHouse, 9), new(Structure.Tenement, 9)
    ];
    private static readonly Sort[] OfThePoor =
    [
        new(Structure.TerracedHouse, 32, 4), new(Structure.Cottage, 26, 3), new(Structure.Tenement, 20, 2), new(Structure.NarrowHouse, 12, 3), new(Structure.Workshop, 10)
    ];
    private static readonly Sort[] OfOldFamilies =
    [
        new(Structure.TownHouse, 26, 2), new(Structure.MerchantHouse, 20), new(Structure.WideHouse, 17), new(Structure.NarrowHouse, 16, 2), new(Structure.TowerHouse, 13), new(Structure.ArcadeHouse, 8)
    ];
    // Where it is bitterly cold or bone dry, what the countryside builds is seen in town too.
    private static readonly Sort[] InTheCold =
    [
        new(Structure.Longhouse, 30), new(Structure.TownHouse, 20, 2), new(Structure.WideHouse, 13), new(Structure.TerracedHouse, 10, 3), new(Structure.NarrowHouse, 9, 2), new(Structure.Workshop, 9), new(Structure.Tenement, 5),
        new(Structure.MerchantHouse, 4)
    ];
    private static readonly Sort[] InTheHeat =
    [
        new(Structure.PlasterHouse, 38, 3), new(Structure.WideHouse, 13), new(Structure.NarrowHouse, 13, 3), new(Structure.TownHouse, 10, 2), new(Structure.ArcadeHouse, 7, 2), new(Structure.Workshop, 7), new(Structure.TowerHouse, 6),
        new(Structure.Tenement, 6)
    ];

    private Quarter QuarterOf(Street street)
    {
        if (street.Way == Way.Square) return Quarter.Market;
        double who = Geo.Hash(_place.Seed, street.Id, 61);
        if (street.Way == Way.Bank) return who < 0.55 ? Quarter.Crafts : Quarter.Main;
        if (street.Way == Way.Road) return Quarter.Main;
        return who < 0.20 ? Quarter.Crafts : who < 0.36 ? Quarter.Poor : who < 0.50 ? Quarter.Old : Quarter.Mixed;
    }

    /// <summary>What to build next in a walled town, and how many of them in a row.</summary>
    /// <param name="far">0 at the square, 1 by the wall.</param>
    /// <param name="corner">It would stand where two streets meet.</param>
    private (Structure, int) InTown(Street street, double far, bool corner)
    {
        if (corner && Chance(0.5)) return (Structure.CornerHouse, 1);
        Quarter quarter = QuarterOf(street);
        // The farther from the market, the poorer.
        if (quarter != Quarter.Market && Chance(Math.Clamp((far - 0.55) * 1.7, 0, 0.75) * (quarter == Quarter.Main ? 0.35 : 0.7))) quarter = Quarter.Poor;
        Sort[] from = quarter switch
        {
            Quarter.Market => AtMarket, Quarter.Main => OnMain, Quarter.Crafts => OfCrafts, Quarter.Poor => OfThePoor, Quarter.Old => OfOldFamilies, _ => Ordinary
        };
        if (_climate == Climate.Cold && Chance(quarter == Quarter.Market ? 0.35 : 0.6)) from = InTheCold;
        else if (_climate == Climate.Hot && Chance(quarter == Quarter.Market ? 0.35 : 0.65)) from = InTheHeat;

        double pick = _rng.NextDouble() * from.Sum(s => s.Weight);
        foreach (Sort s in from)
            if ((pick -= s.Weight) < 0) return (s.What, 1 + _rng.NextInt(s.Most));
        return (from[0].What, 1);
    }

    /// <summary>How many households a house counts for, against the number there have to be.</summary>
    private static int Homes(Structure what) => what switch
    {
        Structure.Tenement => 3, Structure.WideHouse or Structure.CourtyardHouse => 2, _ => IsHome(what) ? 1 : 0
    };

    /// <summary>
    /// Bread for every few streets, beer, hot water, a roof for the old, stalls for the carriers' horses, corn against a
    /// siege, and the great houses behind their gates: so many for so many people, each in a street of its own.
    /// </summary>
    private void BuildTrades()
    {
        if (_place.Population < 350) return;
        int people = _place.Population;
        var streets = _streets.Where(s => !s.Outside && s.Way is Way.Road or Way.Street or Way.Lane or Way.Bank && Shape.Length(s.Line) > 40).ToList();
        if (streets.Count == 0) return;

        Some(Structure.Bakery, 1 + people / 1500, 71, s => s.Way != Way.Bank);
        if (people >= 900) Some(Structure.Brewery, 1 + people / 11_000, 72, s => s.Way is Way.Bank or Way.Street);
        if (people >= 1500) Some(Structure.Stables, 1 + people / 9_000, 73, s => s.Way == Way.Road);
        if (!_walled) return;
        if (people >= 2500) Some(Structure.Bathhouse, 1 + people / 15_000, 74, s => s.Way is Way.Street or Way.Bank);
        Some(Structure.Granary, 1 + people / 12_000, 75, s => s.Way is Way.Road or Way.Bank);
        if (people >= 2000) Some(Structure.Almshouse, 1 + people / 14_000, 76, s => s.Way is Way.Street or Way.Lane);
        if (people >= 4000) Some(Structure.CourtyardHouse, 1 + people / 5_000, 77, s => s.Way is Way.Road or Way.Street);

        void Some(Structure what, int many, int salt, Func<Street, bool> where)
        {
            many = Math.Min(many, 45);
            foreach (Street s in streets.Where(where).OrderBy(s => Geo.Hash(_place.Seed, s.Id, salt)))
            {
                if (many <= 0) break;
                double length = Shape.Length(s.Line);
                if (One(s, Geo.Hash(_place.Seed, s.Id, salt + 100) < 0.5, what, (0.2 + 0.6 * Geo.Hash(_place.Seed, s.Id, salt + 200)) * length, Math.Min(what is Structure.Stables or Structure.Granary ? 220 : 90, length / 2))) many--;
            }
        }
    }
}
