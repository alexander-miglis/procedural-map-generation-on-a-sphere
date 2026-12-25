namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The ground each building takes, metres: width along the street, then depth away from it. The one
/// place that knows, so that the planner and the models can be brought into step.
/// </summary>
public static class Footprint
{
    /// <summary>Thickness of what is made to measure; its width is the placement's length.</summary>
    public const double WallThickness = 2.2, PalisadeThickness = 0.5, QuayThickness = 6, JettyWidth = 4;

    public static (double Width, double Depth) Of(Structure what) => what switch
    {
        Structure.Cottage => (7, 5.5),
        Structure.TownHouse => (6.5, 10),
        Structure.TerracedHouse => (5.5, 10),
        Structure.MerchantHouse => (9, 13),
        Structure.Longhouse => (18, 6),
        Structure.PlasterHouse => (8, 9),
        Structure.Farmhouse => (11, 6.5),
        Structure.Barn => (14, 8),
        Structure.Shed => (4, 3),
        Structure.Smithy => (8, 7),
        Structure.Inn => (14, 11),
        Structure.Warehouse => (11, 18),
        Structure.Windmill => (8, 8),
        Structure.Watermill => (9, 9),
        Structure.Haystack => (4, 4),
        Structure.Church => (12, 28),
        Structure.Chapel => (7, 12),
        Structure.Cathedral => (34, 85),
        Structure.MarketHall => (11, 18),
        Structure.MarketStall => (2.6, 2),
        Structure.Guildhall => (12, 18),
        Structure.Well => (2.5, 2.5),
        Structure.TownHall => (28, 20),
        Structure.Palace => (46, 32),
        Structure.College => (38, 36),
        Structure.Abbey => (48, 46),
        Structure.BellTower => (10, 10),
        Structure.TriumphalArch => (16, 8),
        Structure.Statue => (3.4, 3.4),
        Structure.RiderStatue => (4.4, 6.4),
        Structure.Obelisk or Structure.Column => (6.4, 6.4),
        Structure.Fountain => (10, 10),
        Structure.WaysideCross => (4, 4),
        Structure.Pavilion => (7.6, 7.6),
        Structure.RoundTower or Structure.SquareTower => (9, 9),
        Structure.Gatehouse => (14, 11),
        Structure.Keep => (22, 22),
        Structure.Watchtower => (6, 6),
        Structure.Crane => (6, 8),
        Structure.Lighthouse => (9, 9),
        Structure.CanalLock => (15, 26),
        Structure.Tent => (3, 4),
        Structure.CommandTent => (7, 7),
        Structure.CampFire => (2.4, 2.4),
        Structure.WeaponRack => (2.6, 1),
        Structure.WarBanner => (1, 1),
        Structure.Stakes => (4, 1.6),
        Structure.SupplyWagon => (2.4, 5),
        Structure.HorseLine => (10, 4),
        Structure.CargoCrates or Structure.Barrels or Structure.Sacks or Structure.WoolBales => (3, 2),
        Structure.TimberStack => (6, 2),
        Structure.FishRack => (5, 1.6),
        Structure.Pillory => (2.4, 2.4),
        Structure.Bench => (2.2, 0.6),
        Structure.LeanTo => (3, 2.2),
        Structure.Signpost => (1, 1),
        Structure.HandCart => (1.4, 2.6),
        Structure.Pyramid => (90, 90),
        Structure.StepPyramid => (44, 40),
        Structure.RockTomb => (14, 9),
        Structure.Sphinx => (9, 28),
        Structure.Pylon => (32, 9),
        Structure.ColumnHall => (26, 34),
        Structure.Colossus => (6, 8),
        Structure.BrokenObelisk => (4, 4),
        Structure.TemplePyramid => (36, 36),
        Structure.TempleTower => (22, 22),
        Structure.TempleGallery => (26, 7),
        Structure.MossGate => (9, 5),
        Structure.GuardianStatue or Structure.StoneHead => (3.4, 3.4),
        Structure.Stela => (1.6, 1),
        Structure.RuinedKeep => (20, 20),
        Structure.RuinedTower => (9, 9),
        Structure.RuinedGate => (14, 10),
        Structure.BrokenWall => (9, 2.4),
        Structure.RuinedAbbey => (20, 46),
        Structure.RuinedChapel => (8, 14),
        Structure.ColumnTemple => (17, 34),
        Structure.Colonnade => (24, 3),
        Structure.Amphitheatre => (64, 52),
        Structure.AqueductSpan => (24, 4),
        Structure.StoneCircle => (26, 26),
        Structure.Dolmen => (5, 6),
        Structure.Barrow => (18, 18),
        Structure.StoneShip => (9, 32),
        Structure.RuneStone => (1.6, 1),
        Structure.Rubble => (6, 5),
        Structure.FallenColumn => (8, 2.4),
        _ => (0, 0)
    };

    /// <summary>
    /// The rectangle a placement covers. A jetty runs out from its front, everything else made to
    /// measure runs along it.
    /// </summary>
    public static (double Width, double Depth) Of(Structure what, double length) => what switch
    {
        Structure.CurtainWall => (length, WallThickness),
        Structure.Palisade => (length, PalisadeThickness),
        Structure.Quay => (length, QuayThickness),
        Structure.Jetty => (JettyWidth, length),
        _ => Of(what)
    };
}
