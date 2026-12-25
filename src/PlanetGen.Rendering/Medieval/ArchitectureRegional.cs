using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Which model stands for a structure, and in whose manner. A culture only has to say what it builds
/// its own way; for the rest it borrows, first from what everybody builds alike and then from the English.
/// </summary>
public static partial class Architecture
{
    /// <summary>Makes a model from its seed, its length where it is made to measure (else 0), and the level of detail.</summary>
    public delegate KitMesh Maker(int seed, float length, int lod);

    /// <param name="What">The structure it stands for. It has to fit <see cref="Footprint"/>, front to +z.</param>
    /// <param name="Near">The most triangles it may use at each level of detail, as are the two after it.</param>
    private readonly record struct Regional(Structure What, Maker Make, int Near, int Middle, int Far);

    private static readonly Lazy<Dictionary<(Culture, Structure), Regional>> Manners = new(() =>
    {
        var all = new Dictionary<(Culture, Structure), Regional>();
        foreach (Culture c in Enum.GetValues<Culture>())
        {
            // What all have in common, in this culture's stone; its own work may take the place of any of it.
            foreach (Regional r in Monuments(c)) all[(c, r.What)] = r;
            foreach (Regional r in c switch
                     {
                         Culture.Norse => Norse(),
                         Culture.French => French(),
                         Culture.Slavic => Slavic(),
                         Culture.Iberian => Iberian(),
                         _ => English()
                     }) all[(c, r.What)] = r;
        }
        return all;
    });

    /// <summary>Every generator under a name: the shared ones, then those of each culture.</summary>
    public static IReadOnlyList<Entry> All => Everything.Value;

    private static readonly Lazy<IReadOnlyList<Entry>> Everything = new(() =>
    [
        .. Common,
        .. Manners.Value.Select(m => new Entry($"{m.Key.Item1} {m.Key.Item2}", m.Key.Item1.ToString(),
                                               (seed, lod) => m.Value.Make(seed, Measured(m.Key.Item2) ? 4 + seed % 7 * 4 : 0, lod),
                                               m.Value.Near, m.Value.Middle, m.Value.Far))
    ]);

    private static bool Measured(Structure what) => what is Structure.CurtainWall or Structure.Palisade or Structure.Quay or Structure.Jetty;

    /// <summary>A structure in the manner of a culture.</summary>
    public static KitMesh Build(Structure what, Culture culture, int seed, int length, int lod)
    {
        if (Manners.Value.TryGetValue((culture, what), out Regional own)) return own.Make(seed, length, lod);
        return what switch
        {
            Structure.Cottage => Cottage(seed, lod),
            Structure.TownHouse => TownHouse(seed, lod: lod),
            Structure.TerracedHouse => TownHouse(seed, (float)Footprint.Of(what).Width, 2 + seed % 2, true, lod),
            Structure.MerchantHouse => MerchantHouse(seed, lod),
            Structure.Longhouse or Structure.Farmhouse => Longhouse(seed, lod),
            Structure.PlasterHouse => IberianRowHouse("iberian plaster house", seed, lod, 7.8f, 9, IberianPlasterPack, 60),
            Structure.NarrowHouse => TownHouse(seed, (float)Footprint.Of(what).Width, 3 + seed % 2, true, lod),
            Structure.WideHouse or Structure.Tenement or Structure.CourtyardHouse => MerchantHouse(seed, lod),
            Structure.CornerHouse or Structure.TowerHouse or Structure.ArcadeHouse => TownHouse(seed, lod: lod),
            Structure.Bakery or Structure.Workshop or Structure.Bathhouse or Structure.Almshouse => Smithy(seed, lod),
            Structure.Brewery or Structure.Granary => Warehouse(seed, lod),
            Structure.Stables => Barn(seed, lod),
            Structure.Barn => Barn(seed, lod),
            Structure.Shed => MarketStall(seed, lod),
            Structure.Smithy => Smithy(seed, lod),
            Structure.Inn => Inn(seed, lod),
            Structure.Warehouse => Warehouse(seed, lod),
            Structure.Windmill => Windmill(seed, lod),
            Structure.Watermill => Watermill(seed, lod),
            Structure.Haystack => Haystack(seed, lod),
            Structure.Church => ParishChurch(seed, lod),
            Structure.Chapel => Chapel(seed, lod),
            Structure.Cathedral => Cathedral(seed, lod),
            Structure.MarketHall => MarketHall(seed, lod),
            Structure.MarketStall => MarketStall(seed, lod),
            Structure.Guildhall => Guildhall(seed, lod),
            Structure.Well => seed % 2 == 0 ? Well(seed, lod) : StoneWell(seed, lod),
            Structure.CurtainWall => CurtainWall(seed, length, lod),
            Structure.RoundTower => RoundTower(seed, lod: lod),
            Structure.SquareTower => SquareTower(seed, lod: lod),
            Structure.Gatehouse => Gatehouse(seed, lod),
            Structure.Keep => Keep(seed, lod),
            Structure.Palisade => Palisade(seed, length, lod),
            Structure.Watchtower => Watchtower(seed, lod),
            Structure.Quay => Quay(seed, length, lod: lod),
            Structure.Jetty => Jetty(seed, length, (float)Footprint.JettyWidth, lod: lod),
            Structure.Crane => HarbourCrane(seed, lod),
            Structure.Lighthouse => Lighthouse(seed, lod),
            Structure.CanalLock => CanalLock(seed, lod: lod),
            Structure.Fence => Fence(seed, length, lod),
            Structure.Hedge => Hedge(seed, length, lod),
            Structure.StoneWall => DryStoneWall(seed, length, lod),
            // Until there is one, the largest thing of its sort.
            Structure.TownHall => Guildhall(seed, lod),
            Structure.Palace or Structure.College => MerchantHouse(seed, lod),
            Structure.Abbey => ParishChurch(seed, lod),
            Structure.BellTower => SquareTower(seed, lod: lod),
            _ when what.IsRuin() => Ruin(what, seed, lod),
            _ when what.IsFieldKit() => FieldKit(what, seed, lod),
            _ => StoneWell(seed, lod)
        };
    }
}
