namespace PlanetGen.Rendering.Nature;

/// <summary>Everything that is sown over the wild ground. Each has a model, or a few that differ.</summary>
public enum Plant : byte
{
    // Trees
    Spruce, Pine, Oak, Beech, Birch, Kapok, Jungle, Palm, Acacia, Willow, SwampCypress, Snag, StonePine, Cypress, Apple, Olive,
    // Knee to head high, and what lies in the woods
    Bush, Heath, BroadBush, Brushwood, Vine, Log, Stump, Reeds, Cattails,
    // Underfoot
    Fern, Sedge, Grass, Herb,
    // Stone
    Boulder, Erratic, Slab, Stones
}

/// <summary>How many models each plant has, and which numbers they go by.</summary>
public static class Plants
{
    public static int VariantsOf(Plant plant) => plant switch
    {
        Plant.Spruce or Plant.Oak or Plant.Jungle or Plant.Snag or Plant.Log or Plant.Boulder or Plant.Grass or Plant.Stones => 3,
        Plant.StonePine or Plant.Cypress or Plant.Olive or Plant.Brushwood => 1,
        _ => 2
    };

    private static readonly int[] First = Enum.GetValues<Plant>().Select(p => Enum.GetValues<Plant>().Where(q => q < p).Sum(VariantsOf)).ToArray();

    public static readonly int Models = Enum.GetValues<Plant>().Sum(VariantsOf);

    /// <summary>The model for a plant, by a number of its own.</summary>
    public static byte ModelOf(Plant plant, double luck) => (byte)(First[(int)plant] + Math.Min((int)(luck * VariantsOf(plant)), VariantsOf(plant) - 1));

    public static (Plant Plant, int Variant) Of(int model)
    {
        int p = Array.FindLastIndex(First, f => f <= model);
        return ((Plant)p, model - First[p]);
    }

    public static bool IsStone(Plant p) => p >= Plant.Boulder;
}
