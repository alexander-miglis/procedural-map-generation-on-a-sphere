using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Everything that gets built. The renderer has a model, or a family of them, for each.</summary>
public enum Structure
{
    // Homes and work
    Cottage, TownHouse, TerracedHouse, MerchantHouse, Longhouse, PlasterHouse, Farmhouse,
    Barn, Shed, Smithy, Inn, Warehouse, Windmill, Watermill, Haystack,
    // Civic
    Church, Chapel, Cathedral, MarketHall, MarketStall, Guildhall, Well,
    // What a city shows off with
    TownHall, Palace, College, Abbey, BellTower, TriumphalArch,
    // Landmarks on squares, at crossings and in parks
    Statue, RiderStatue, Obelisk, Column, Fountain, WaysideCross, Pavilion,
    // Fortification
    CurtainWall, RoundTower, SquareTower, Gatehouse, Keep, Palisade, Watchtower,
    // Waterside
    Quay, Jetty, Crane, Lighthouse, CanalLock,
    // Enclosures, drawn along a line
    Fence, Hedge, StoneWall,
    // An army in the field
    Tent, CommandTent, CampFire, WeaponRack, WarBanner, Stakes, SupplyWagon, HorseLine,
    // Goods and small things about a town
    CargoCrates, Barrels, Sacks, TimberStack, WoolBales, FishRack, Pillory, Bench, LeanTo, Signpost, HandCart,
    // What was there before. In the deserts
    Pyramid, StepPyramid, RockTomb, Sphinx, Pylon, ColumnHall, Colossus, BrokenObelisk,
    // in the jungles
    TemplePyramid, TempleTower, TempleGallery, MossGate, GuardianStatue, StoneHead, Stela,
    // where castles stand today
    RuinedKeep, RuinedTower, RuinedGate, BrokenWall, RuinedAbbey, RuinedChapel,
    // round warm seas
    ColumnTemple, Colonnade, Amphitheatre, AqueductSpan,
    // and in the north
    StoneCircle, Dolmen, Barrow, StoneShip, RuneStone,
    // Lying about at any of them
    Rubble, FallenColumn,

    // More homes, for a town of any size: one room wide and four high, long side to the street, with fronts on two
    // streets, a family's own tower, over an arcade, about a yard, and shared by many with stairs outside
    NarrowHouse, WideHouse, CornerHouse, TowerHouse, ArcadeHouse, CourtyardHouse, Tenement,
    // and more places to work, to wash and to be looked after
    Bakery, Brewery, Bathhouse, Workshop, Granary, Almshouse, Stables
}

/// <summary>Who built what is now a ruin.</summary>
public enum RuinStyle : byte { Desert, Jungle, Castle, Antique, North }

/// <summary>One thing standing on the ground.</summary>
/// <param name="What">What it is.</param>
/// <param name="At">Middle of its foot, as a unit vector.</param>
/// <param name="Heading">Which way its front faces, radians clockwise from north.</param>
/// <param name="Level">Height of its foot, metres above the sea.</param>
/// <param name="Length">For things made to measure (walls, quays, jetties): metres along the front. Else 0.</param>
/// <param name="Seed">Which variant.</param>
/// <param name="Culture">Whose way of building.</param>
public readonly record struct Placement(Structure What, Vec3 At, double Heading, double Level, double Length, int Seed, Culture Culture = Culture.English);

/// <summary>What covers a piece of worked ground.</summary>
public enum Cover : byte
{
    /// <summary>As nature left it; but somebody keeps the trees off it.</summary>
    Wild,
    // Fields
    Wheat, Barley, Stubble, Ploughed, Fallow, Pasture, Meadow, Beans, Flax, Rice, Vineyard, Orchard, Garden,
    // Trodden and paved
    Dirt, Cobbles, Flagstones, Mud,
    // In a town, for pleasure
    Park, Gravel
}

/// <summary>A piece of ground under one cover: a convex polygon, counter-clockwise from above.</summary>
/// <param name="Cover">What grows or lies there.</param>
/// <param name="Corners">Three to eight unit vectors.</param>
/// <param name="Heading">The way the rows, furrows or paving run, radians clockwise from north.</param>
/// <param name="Seed">Which shade and how far grown.</param>
public sealed record Patch(Cover Cover, Vec3[] Corners, double Heading, int Seed);

/// <summary>A hedge, fence or wall along a line, or a gap in it for a gate.</summary>
public readonly record struct Boundary(Structure What, Vec3 A, Vec3 B, int Seed);

/// <summary>An unlevelled way worn or paved into the ground: a farm lane, a street.</summary>
public sealed record Lane(Vec3[] Points, double HalfWidth, Cover Surface);

/// <summary>Animals grazing about a point.</summary>
public readonly record struct Herd(bool Cattle, Vec3 At, double Radius, int Count, int Seed);

public enum PlaceKind { Farm, Hamlet, Town, City, Capital }

/// <summary>Somewhere people live, from a lone farm to a capital.</summary>
/// <param name="Kind">How large it is.</param>
/// <param name="Position">The square, or the farmyard.</param>
/// <param name="Population">People inside it, not counting outlying farms.</param>
/// <param name="Temperature">0 frozen .. 1 hottest.</param>
/// <param name="Moisture">0 desert .. 1 rainforest.</param>
/// <param name="Settlement">The town it is, or null for a hamlet or farm.</param>
/// <param name="Seed">Same place, same seed.</param>
public sealed record Place(PlaceKind Kind, Vec3 Position, int Population, double Temperature, double Moisture,
                           Settlement? Settlement, int Seed)
{
    /// <summary>How its people build.</summary>
    public Culture Culture { get; init; }

    /// <summary>
    /// Mean radius of the built-up ground, metres. Behind walls people lived about 120 to the
    /// hectare; without them, spread along the street, a quarter of that.
    /// </summary>
    public double BuiltRadius => Math.Sqrt(Population / (Walled ? 120.0 : 30.0) * 10_000 / Math.PI);

    public bool Walled => Kind >= PlaceKind.City || (Kind == PlaceKind.Town && Population >= 1500);
}
