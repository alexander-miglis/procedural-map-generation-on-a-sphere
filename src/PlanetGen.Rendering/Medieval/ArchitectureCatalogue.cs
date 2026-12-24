// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>The generators that every culture shares, with ordinary arguments, taking (seed, lod).</summary>
    private static readonly Entry[] Common =
    [
        new("cottage", "Houses", (s, l) => Cottage(s, l), 1200, 300, 60),
        new("town house", "Houses", (s, l) => TownHouse(s, lod: l), 2700, 600, 50),
        new("terraced house", "Houses", (s, l) => TownHouse(s, 5 + s % 5 * 0.5f, 2 + s % 3 % 2, true, l), 2000, 400, 50),
        new("merchant house", "Houses", (s, l) => MerchantHouse(s, l), 4200, 720, 160),
        new("longhouse", "Houses", (s, l) => Longhouse(s, l), 1000, 150, 30),
        new("plaster house", "Houses", (s, l) => PlasterHouse(s, l), 1600, 220, 60),
        new("barn", "Houses", (s, l) => Barn(s, l), 700, 130, 50),
        new("smithy", "Houses", (s, l) => Smithy(s, l), 750, 180, 60),
        new("inn", "Houses", (s, l) => Inn(s, l), 2900, 480, 60),
        new("warehouse", "Houses", (s, l) => Warehouse(s, l), 4600, 500, 95),
        new("parish church", "Civic", (s, l) => ParishChurch(s, l), 3500, 850, 190),
        new("chapel", "Civic", (s, l) => Chapel(s, l), 1300, 280, 60),
        new("cathedral", "Civic", (s, l) => Cathedral(s, l), 16000, 3200, 600),
        new("market hall", "Civic", (s, l) => MarketHall(s, l), 3100, 1000, 90),
        new("guildhall", "Civic", (s, l) => Guildhall(s, l), 6000, 1400, 250),
        new("market stall", "Civic", (s, l) => MarketStall(s, l), 1250, 300, 30),
        new("well", "Civic", (s, l) => Well(s, l), 560, 260, 110),
        new("curtain wall", "Fortification", (s, l) => CurtainWall(s, 4 + s % 7 * 4, l), 800, 200, 30),
        new("round tower", "Fortification", (s, l) => RoundTower(s, lod: l), 1000, 600, 95),
        new("square tower", "Fortification", (s, l) => SquareTower(s, lod: l), 1450, 370, 70),
        new("gatehouse", "Fortification", (s, l) => Gatehouse(s, l), 2500, 1150, 290),
        new("keep", "Fortification", (s, l) => Keep(s, l), 6300, 1500, 300),
        new("palisade", "Fortification", (s, l) => Palisade(s, 3 + s % 5, l), 500, 150, 12),
        new("watchtower", "Fortification", (s, l) => Watchtower(s, l), 900, 240, 110),
        new("quay", "Water", (s, l) => Quay(s, 6 + s % 5 * 4, lod: l), 2300, 210, 20),
        new("jetty", "Water", (s, l) => Jetty(s, 8 + s % 4 * 4, lod: l), 1900, 350, 100),
        new("canal lock", "Water", (s, l) => CanalLock(s, lod: l), 1000, 380, 130),
        new("harbour crane", "Work", (s, l) => HarbourCrane(s, l), 1000, 530, 135),
        new("lighthouse", "Work", (s, l) => Lighthouse(s, l), 1400, 750, 220),
        new("windmill", "Work", (s, l) => Windmill(s, l), 620, 300, 150),
        new("windmill sails", "Work", (s, l) => WindmillSails(s, l), 700, 280, 70),
        new("watermill", "Work", (s, l) => Watermill(s, l), 1550, 290, 60),
        new("watermill wheel", "Work", (s, l) => WatermillWheel(s, l), 660, 410, 275),
        new("stone well", "Work", (s, l) => StoneWell(s, l), 360, 215, 115),
        new("haystack", "Work", (s, l) => Haystack(s, l), 210, 70, 24),
        new("fence", "Work", (s, l) => Fence(s, 2 + s % 4 * 2, l), 760, 190, 35),
        new("hedge", "Work", (s, l) => Hedge(s, 2 + s % 4 * 2, l), 200, 85, 10),
        new("dry-stone wall", "Work", (s, l) => DryStoneWall(s, 2 + s % 4 * 2, l), 400, 30, 30),
        new("timber bridge", "Bridges", (s, l) => Bridge(s, new(14 + s % 7 * 5, 3 + s % 3, 2.4f + s % 4, 1.2f + s % 2, 1.5f, BridgeStyle.Timber), l), 3200, 1900, 530),
        new("stone bridge", "Bridges", (s, l) => Bridge(s, new(12 + s % 8 * 11, 3.5f + s % 3, 3.2f + s % 5, 1.6f, 1.6f + s % 3 * 0.5f, BridgeStyle.Stone), l), 4400, 2300, 1000),
        new("city bridge", "Bridges", (s, l) => Bridge(s, new(70 + s % 5 * 20, 9 + s % 2, 6.5f + s % 3, 4, 4.5f, BridgeStyle.City), l), 56000, 13000, 3400),
    ];
}
