namespace PlanetGen.Core.Landscape;

/// <summary>What can be said of a sort of building without looking at one. For everybody who plans, peoples or draws a town.</summary>
public static class StructureKinds
{
    /// <summary>Families live in it.</summary>
    public static bool IsHouse(this Structure what) => what is >= Structure.Cottage and <= Structure.Farmhouse or >= Structure.NarrowHouse and <= Structure.Tenement;

    /// <summary>A house of people with money: servants, a counting room, children who learn Latin.</summary>
    public static bool IsRich(this Structure what) => what is Structure.MerchantHouse or Structure.TowerHouse or Structure.CourtyardHouse;

    /// <summary>Of use to a whole quarter: bread, beer, hot water, work, corn, a bed for the old and stalls for the horses.</summary>
    public static bool Serves(this Structure what) => what is >= Structure.Bakery and <= Structure.Stables;

    /// <summary>People go in and out of it.</summary>
    public static bool HasDoor(this Structure what) => what.IsHouse() || what.Serves() || what is Structure.Barn or Structure.Smithy or Structure.Inn or Structure.Warehouse or Structure.Windmill or Structure.Watermill
        or Structure.Church or Structure.Chapel or Structure.Cathedral or Structure.MarketHall or Structure.Guildhall
        or Structure.TownHall or Structure.Palace or Structure.College or Structure.Abbey or Structure.BellTower or Structure.Pavilion or Structure.Keep or Structure.Lighthouse;

    /// <summary>Left by those who lived here before.</summary>
    public static bool IsRuin(this Structure what) => what is >= Structure.Pyramid and <= Structure.FallenColumn;

    /// <summary>Carried about by an army, or standing about in a street.</summary>
    public static bool IsFieldKit(this Structure what) => what is >= Structure.Tent and <= Structure.HandCart;

    /// <summary>How many live in one, where a town is neither crowded nor empty. 0 for what is no home.</summary>
    public static double RoomFor(this Structure what) => what switch
    {
        Structure.Cottage => 4, Structure.TownHouse => 6, Structure.TerracedHouse => 5, Structure.MerchantHouse => 9, Structure.Longhouse => 8,
        Structure.PlasterHouse => 5.5, Structure.Farmhouse => 6.5, Structure.NarrowHouse => 5, Structure.WideHouse => 10, Structure.CornerHouse => 7,
        Structure.TowerHouse => 8, Structure.ArcadeHouse => 7, Structure.CourtyardHouse => 13, Structure.Tenement => 17, _ => 0
    };

    /// <summary>How many models of it a town has to choose from. Rows of houses need the most.</summary>
    public static int Variants(this Structure what) => what switch
    {
        Structure.TownHouse or Structure.TerracedHouse or Structure.NarrowHouse or Structure.WideHouse or Structure.PlasterHouse or Structure.Cottage or Structure.Longhouse => 16,
        _ when what.IsHouse() => 12,
        <= Structure.Warehouse => 12,
        _ => 5
    };
}
