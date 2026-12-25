using PlanetGen.Core.Civilization;

namespace PlanetGen.Core.Society;

/// <summary>What merchants carry.</summary>
public enum Good : byte
{
    Grain, Flour, Ale, Wine, OliveOil, SaltFish, Salt, Honey, Spices,
    Wool, Cloth, Linen, Silk, Dyes, Furs, Hides,
    Timber, Tar, Stone, Iron, Copper, Silver, Tools, Pottery, Books, Horses
}

/// <summary>What a load goes by.</summary>
public enum Carrier : byte
{
    /// <summary>Two wheels or four, and up to a tonne.</summary>
    Cart,
    /// <summary>A string of horses or mules with packs, for dear goods and bad roads.</summary>
    PackTrain,
    /// <summary>Goes on its own feet, with a drover behind.</summary>
    Drove,
    /// <summary>One mast, round and slow: the carthorse of the sea.</summary>
    Cog,
    /// <summary>Three masts, for long hauls between big ports.</summary>
    Carrack,
    Longship,
    /// <summary>A fishing smack or the like with a few casks in it, from one small harbour to the next.</summary>
    Coaster
}

/// <summary>One kind of goods, and how it is bought and carried.</summary>
/// <param name="Name">As in "sixty tuns of wine".</param>
/// <param name="Unit">What it is counted in, one and several.</param>
/// <param name="UnitKg">Weight of one of those.</param>
/// <param name="Worth">Silver pennies for a kilogram where it is made, about as in the England of 1300.</param>
/// <param name="Best">What it goes by when there is a choice.</param>
/// <param name="CartKg">A usual load by land.</param>
/// <param name="ShipKg">A usual cargo in one hold; dear goods share it with others.</param>
/// <param name="ByLand">Trouble it gives on the road, 1 for sacks and barrels.</param>
/// <param name="BySea">The same afloat.</param>
/// <param name="PerHead">Kilograms a townsman gets through in a year.</param>
/// <param name="City">How many times that in a city.</param>
/// <param name="Craft">Made by townspeople in workshops, not won from the land.</param>
public sealed record Ware(Good Good, string Name, string Unit, string Units, double UnitKg, double Worth, Carrier Best,
                          double CartKg, double ShipKg, double ByLand, double BySea, double PerHead, double City, bool Craft)
{
    /// <summary>"60 tuns of wine", in round numbers as a clerk would say it.</summary>
    public string Count(double kilograms)
    {
        double n = kilograms / UnitKg;
        double step = n < 12 ? 1 : n < 60 ? 2 : n < 150 ? 5 : n < 600 ? 10 : 50;
        long count = Math.Max(1, (long)(Math.Round(n / step) * step));
        if (Good == Good.Horses) return count == 1 ? "a horse" : $"{count} horses";
        return count == 1 ? $"{Article(Unit)} {Unit} of {Name}" : $"{count} {Units} of {Name}";
    }

    private static string Article(string word) => "aeiou".Contains(word[0]) ? "an" : "a";
}

/// <summary>The list of goods.</summary>
public static class Wares
{
    // A penny carries a tonne a kilometre by cart, so what a thing is worth by weight decides how far it goes:
    // stone hardly leaves the parish and silk crosses the world.
    private static readonly Ware[] Table =
    {
        new(Good.Grain, "grain", "quarter", "quarters", 217, 0.30, Carrier.Cog, 870, 90_000, 1, 1, 60, 3.6, false),
        new(Good.Flour, "flour", "sack", "sacks", 127, 0.45, Carrier.Cart, 760, 60_000, 1.1, 1.2, 14, 2, true),
        new(Good.Ale, "ale", "barrel", "barrels", 160, 0.26, Carrier.Cart, 800, 50_000, 1.3, 1.1, 25, 2.2, true),
        new(Good.Wine, "wine", "tun", "tuns", 1150, 0.90, Carrier.Cog, 1150, 70_000, 1.1, 0.9, 16, 2.6, false),
        new(Good.OliveOil, "olive oil", "jar", "jars", 45, 3.5, Carrier.Cog, 720, 40_000, 1.1, 1, 2, 2.2, false),
        new(Good.SaltFish, "salt fish", "barrel", "barrels", 118, 0.70, Carrier.Cog, 830, 60_000, 1, 1, 12, 1.8, false),
        new(Good.Salt, "salt", "sack", "sacks", 90, 0.25, Carrier.Cog, 900, 80_000, 1, 1, 9, 1.3, false),
        new(Good.Honey, "honey and wax", "cask", "casks", 60, 5, Carrier.Cart, 540, 20_000, 1, 1, 0.5, 2.6, false),
        new(Good.Spices, "spices", "chest", "chests", 50, 26, Carrier.PackTrain, 250, 5_000, 1, 1, 0.03, 7, false),
        new(Good.Wool, "wool", "sack", "sacks", 165, 11, Carrier.Cart, 660, 40_000, 1.1, 1.1, 0.12, 1, false),
        new(Good.Cloth, "cloth", "bale", "bales", 100, 26, Carrier.PackTrain, 500, 25_000, 1, 1, 0.9, 2, true),
        new(Good.Linen, "linen", "bale", "bales", 100, 15, Carrier.PackTrain, 500, 20_000, 1, 1, 0.5, 1.8, true),
        new(Good.Silk, "silk", "bolt", "bolts", 12, 400, Carrier.PackTrain, 96, 900, 1, 1, 0.0008, 22, true),
        new(Good.Dyes, "dyestuffs", "ball", "balls", 30, 9, Carrier.PackTrain, 360, 12_000, 1, 1, 0.05, 2, false),
        new(Good.Furs, "furs", "bundle", "bundles", 28, 70, Carrier.PackTrain, 220, 5_000, 1, 1, 0.012, 8, false),
        new(Good.Hides, "hides", "bundle", "bundles", 80, 2.4, Carrier.Cart, 640, 30_000, 1, 1, 1, 2.6, false),
        new(Good.Timber, "timber", "load", "loads", 1000, 0.08, Carrier.Cog, 1000, 100_000, 1.2, 1, 40, 4, false),
        new(Good.Tar, "tar", "barrel", "barrels", 150, 0.6, Carrier.Cog, 750, 50_000, 1, 1, 0.8, 1.6, false),
        new(Good.Stone, "building stone", "block", "blocks", 450, 0.04, Carrier.Cog, 900, 90_000, 1.2, 1, 6, 28, false),
        new(Good.Iron, "iron", "bar", "bars", 20, 1.2, Carrier.Cart, 800, 50_000, 1, 1, 1.6, 1.5, false),
        new(Good.Copper, "copper", "ingot", "ingots", 25, 9, Carrier.Cart, 500, 25_000, 1, 1, 0.06, 3.5, false),
        new(Good.Silver, "silver", "coffer", "coffers", 20, 690, Carrier.PackTrain, 60, 500, 1, 1, 0.0006, 14, false),
        new(Good.Tools, "tools and arms", "crate", "crates", 80, 7, Carrier.Cart, 560, 25_000, 1, 1, 1.4, 1.6, true),
        new(Good.Pottery, "pottery", "crate", "crates", 60, 0.9, Carrier.Cart, 480, 25_000, 1.5, 0.9, 3, 1.6, true),
        new(Good.Books, "books", "chest", "chests", 40, 150, Carrier.PackTrain, 80, 400, 1, 1, 0.0004, 16, true),
        new(Good.Horses, "horses", "horse", "horses", 450, 2.6, Carrier.Drove, 3600, 13_500, 0.45, 3, 1.2, 2.4, false)
    };

    public static int Count => Table.Length;

    public static IReadOnlyList<Ware> All => Table;

    public static Ware Of(Good good) => Table[(int)good];

    /// <summary>Freight for one kilogram over one kilometre of made road by cart, in pennies.</summary>
    public const double Freight = 0.001;

    /// <summary>How much farther the same penny goes afloat.</summary>
    public const double SeaCheaper = 8;

    /// <summary>What it costs to shift a kilogram between cart and hold, in pennies. As much as forty kilometres of road.</summary>
    public const double Handling = 0.04;

    /// <summary>"salt, wine and cloth".</summary>
    public static string List(IEnumerable<Good> goods)
    {
        string[] names = goods.Select(g => Of(g).Name).ToArray();
        return names.Length switch { 0 => "nothing", 1 => names[0], _ => string.Join(", ", names[..^1]) + " and " + names[^1] };
    }

    /// <summary>How much more than its share each people makes of what it is known for.</summary>
    internal static double Known(Culture people, Good good) => (people, good) switch
    {
        (Culture.English, Good.Wool or Good.Ale) => 1.4,
        (Culture.English, Good.Cloth or Good.Copper) => 1.2,
        (Culture.Norse, Good.SaltFish or Good.Furs) => 1.5,
        (Culture.Norse, Good.Tar or Good.Timber or Good.Iron) => 1.3,
        (Culture.French, Good.Wine) => 1.5,
        (Culture.French, Good.Cloth or Good.Linen or Good.Books or Good.Salt) => 1.25,
        (Culture.Slavic, Good.Honey or Good.Furs) => 1.6,
        (Culture.Slavic, Good.Hides or Good.Tar or Good.Grain or Good.Horses) => 1.25,
        (Culture.Iberian, Good.OliveOil or Good.Silk) => 1.6,
        (Culture.Iberian, Good.Dyes or Good.Horses or Good.Tools or Good.Pottery) => 1.3,
        _ => 1
    };
}
