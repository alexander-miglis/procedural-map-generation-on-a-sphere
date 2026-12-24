using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Civilization;

public enum SettlementRank { Town, City, Capital }

public enum RoadGrade
{
    /// <summary>Cart ruts between two small places.</summary>
    Track,
    /// <summary>A maintained gravel road.</summary>
    Road,
    /// <summary>A paved trunk road between cities.</summary>
    Highway
}

/// <summary>A town or city: a real place on the drawn ground, not a mesh cell.</summary>
public sealed class Settlement
{
    public required int Id { get; init; }
    public required int Region { get; init; }
    /// <summary>Where its market square is.</summary>
    public required Vec3 Position { get; init; }
    public required SettlementRank Rank { get; init; }
    public required int Population { get; init; }
    public required int Realm { get; init; }
    public required string Name { get; init; }
    /// <summary>How its people build.</summary>
    public Culture Culture { get; init; }
    /// <summary>Points from the square to the nearest water, for a port; zero otherwise.</summary>
    public Vec3 Seaward { get; init; }
    public bool IsPort => Seaward.LengthSquared > 0;
    /// <summary>Points from the square to the river it stands on, if it does; zero otherwise.</summary>
    public Vec3 Riverward { get; init; }
    public bool OnRiver => Riverward.LengthSquared > 0;
}

/// <summary>
/// A route between two settlements as a chain of mesh regions. This is the plan, at the mesh's
/// scale. A cell is tens of kilometres across, so the path on the ground is found from it later.
/// </summary>
public sealed class Route
{
    public required int Id { get; init; }
    public required int From { get; init; }
    public required int To { get; init; }
    /// <summary>Regions from one end to the other, both included.</summary>
    public required int[] Regions { get; init; }
    public required double LengthKm { get; init; }
    /// <summary>Relative traffic, 0..1 over the planet. Decides the surface, and how busy it is.</summary>
    public double Traffic { get; internal set; }
    public RoadGrade Grade { get; internal set; }
}

public sealed class Realm
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required int Capital { get; init; }
    public Culture Culture { get; init; }
    /// <summary>Banner colours, 0xRRGGBB.</summary>
    public required uint Primary { get; init; }
    public required uint Secondary { get; init; }
}

public sealed class CivilizationOptions
{
    /// <summary>How thickly the land is settled. 1 puts a town every hundred kilometres or so of good land.</summary>
    public double SettlementDensity { get; set; } = 1.0;

    /// <summary>
    /// How direct the road network is. Low leaves long detours through the next town; high links
    /// almost every pair of neighbours.
    /// </summary>
    public double RoadDensity { get; set; } = 1.0;

    /// <summary>How many ports trade with each other by sea.</summary>
    public double SeaTrade { get; set; } = 1.0;

    public CivilizationOptions Clone() => (CivilizationOptions)MemberwiseClone();
}

/// <summary>Everyone who lives on a planet, and how they get about. Deterministic in the planet's seed.</summary>
public sealed class Civilization
{
    public required Planet Planet { get; init; }
    public required IReadOnlyList<Realm> Realms { get; init; }
    public required IReadOnlyList<Settlement> Settlements { get; init; }
    public required IReadOnlyList<Route> Roads { get; init; }
    public required IReadOnlyList<Route> SeaLanes { get; init; }
    /// <summary>Realm of every region, or -1 where nobody rules.</summary>
    public required int[] RegionRealm { get; init; }
    /// <summary>How well every region would feed people, 0..1.</summary>
    public required double[] RegionFertility { get; init; }
    /// <summary>Wall-clock cost of each stage.</summary>
    public required IReadOnlyList<(string Stage, TimeSpan Elapsed)> StageTimings { get; init; }

    public static Civilization Build(Planet planet, IGround ground, RiverNetwork rivers, CivilizationOptions? options = null)
        => new CivilizationBuilder(planet, ground, rivers, options ?? new CivilizationOptions()).Build();
}
