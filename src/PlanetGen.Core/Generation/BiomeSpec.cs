namespace PlanetGen.Core.Generation;

/// <summary>
/// Everything the world needs to know about a biome beyond its name (PLAN.md 3.1).
///
/// The point of promoting biomes from an enum-plus-colour to a table is that trees, grass, waves
/// and gameplay all need to ask the same questions of the same answer. A forest's density, the
/// energy its shore breaks with, and the colour it paints are properties of the biome, not of
/// whichever renderer happens to be asking -- so they live here once, and
/// <see cref="Biomes.Classify"/> stays the single classifier that decides which biome applies.
///
/// Colour is stored as plain bytes rather than a Skia type so that this table can live in Core
/// alongside the classifier, where gameplay code can reach it without a graphics dependency.
/// </summary>
public sealed class BiomeSpec
{
    public Biome Id { get; init; }
    public string Name { get; init; } = "";

    public byte ColorR { get; init; }
    public byte ColorG { get; init; }
    public byte ColorB { get; init; }

    /// <summary>
    /// How readily this biome accepts each terrain archetype, 0..1, in the order alpine, dunes,
    /// mesa, badlands. Feeds the archetype classifier (2.1): a rainforest has no business being
    /// a dune sea however dry the noise mask says it is.
    /// </summary>
    public double[] ArchetypeAffinities { get; init; } = { 1, 1, 1, 1 };

    /// <summary>Micro-relief of the ground surface, 0 = billiard smooth, 1 = broken rock.</summary>
    public double GroundRoughness { get; init; } = 0.5;

    /// <summary>How much the ground colour varies within the biome, 0..1.</summary>
    public double AlbedoNoise { get; init; } = 0.3;

    /// <summary>Trees per hectare at full canopy. Zero means the scatter never places any.</summary>
    public double TreeDensity { get; init; }

    /// <summary>Species drawn from, in the scatter's own preference order.</summary>
    public string[] TreeSpecies { get; init; } = Array.Empty<string>();

    public double GrassDensity { get; init; }
    public double RockDensity { get; init; }

    /// <summary>
    /// How hard the sea works this coast, 0..1. Scales breaker strength and wash run-up, so an
    /// ice shelf and a tropical beach do not surf identically.
    /// </summary>
    public double ShoreWaveEnergy { get; init; } = 1.0;

    /// <summary>True for the water biomes; the scatter and the shore systems both need it.</summary>
    public bool IsWater => Biomes.IsWater(Id);
}

/// <summary>The biome table. One entry per <see cref="Biome"/>, looked up by id.</summary>
public static class BiomeTable
{
    private static readonly BiomeSpec[] Specs = Build();

    public static BiomeSpec Of(Biome b) => Specs[(int)b];

    public static IReadOnlyList<BiomeSpec> All => Specs;

    private static BiomeSpec[] Build()
    {
        // Colours follow Red Blob Games' mapgen2 palette, which is where they have always lived;
        // moving them here rather than copying keeps one source of truth.
        var specs = new BiomeSpec[Enum.GetValues<Biome>().Length];

        void Add(Biome id, string name, uint rgb,
                 double[] affinity, double rough, double albedo,
                 double trees, string[] species, double grass, double rock, double waveEnergy)
        {
            specs[(int)id] = new BiomeSpec
            {
                Id = id,
                Name = name,
                ColorR = (byte)(rgb >> 16),
                ColorG = (byte)(rgb >> 8),
                ColorB = (byte)rgb,
                ArchetypeAffinities = affinity,
                GroundRoughness = rough,
                AlbedoNoise = albedo,
                TreeDensity = trees,
                TreeSpecies = species,
                GrassDensity = grass,
                RockDensity = rock,
                ShoreWaveEnergy = waveEnergy
            };
        }

        // affinity order: alpine, dunes, mesa, badlands
        double[] none = { 0, 0, 0, 0 };
        double[] any = { 1, 1, 1, 1 };
        double[] dry = { 0.4, 1.0, 1.0, 1.0 };
        double[] wet = { 1.0, 0.0, 0.2, 0.2 };
        double[] cold = { 1.0, 0.0, 0.3, 0.3 };

        Add(Biome.DeepOcean, "Deep ocean", 0x1E2850, none, 0, 0.05, 0, Array.Empty<string>(), 0, 0, 1.0);
        Add(Biome.Ocean, "Ocean", 0x2C3E73, none, 0, 0.05, 0, Array.Empty<string>(), 0, 0, 1.0);
        Add(Biome.ShallowWater, "Shallow water", 0x3F5A91, none, 0, 0.05, 0, Array.Empty<string>(), 0, 0, 1.0);
        Add(Biome.SeaIce, "Sea ice", 0xD5EAF2, none, 0.2, 0.05, 0, Array.Empty<string>(), 0, 0, 0.15);
        Add(Biome.Beach, "Beach", 0xA09077, dry, 0.15, 0.20, 0.4, new[] { "palm" }, 0.15, 0.10, 1.0);
        Add(Biome.Ice, "Ice", 0xE8FAFA, cold, 0.25, 0.08, 0, Array.Empty<string>(), 0, 0.05, 0.2);
        Add(Biome.Snow, "Snow", 0xFFFFFF, cold, 0.30, 0.10, 0.3, new[] { "spruce" }, 0, 0.15, 0.4);
        Add(Biome.Tundra, "Tundra", 0xBBBBAA, cold, 0.45, 0.25, 0.5, new[] { "birch" }, 0.35, 0.30, 0.6);
        Add(Biome.Bare, "Bare", 0x888888, any, 0.75, 0.30, 0, Array.Empty<string>(), 0.05, 0.65, 0.8);
        Add(Biome.Scorched, "Scorched", 0x555555, any, 0.85, 0.35, 0, Array.Empty<string>(), 0, 0.75, 0.8);
        Add(Biome.Taiga, "Taiga", 0x99AA77, cold, 0.40, 0.25, 22, new[] { "spruce", "pine" }, 0.45, 0.20, 0.7);
        Add(Biome.Shrubland, "Shrubland", 0x889977, dry, 0.45, 0.30, 4, new[] { "juniper" }, 0.55, 0.25, 0.9);
        Add(Biome.TemperateDesert, "Temperate desert", 0xC9D29B, dry, 0.50, 0.35, 0.5, new[] { "juniper" }, 0.20, 0.40, 0.9);
        Add(Biome.TemperateRainForest, "Temperate rainforest", 0x448855, wet, 0.30, 0.20, 34, new[] { "fir", "cedar" }, 0.70, 0.10, 0.8);
        Add(Biome.TemperateDeciduousForest, "Deciduous forest", 0x679459, wet, 0.30, 0.22, 26, new[] { "oak", "beech" }, 0.75, 0.10, 0.8);
        Add(Biome.Grassland, "Grassland", 0x88AA55, any, 0.25, 0.20, 2, new[] { "oak" }, 0.95, 0.08, 0.9);
        Add(Biome.SubtropicalDesert, "Subtropical desert", 0xD2B98B, dry, 0.45, 0.30, 0.2, new[] { "palm" }, 0.10, 0.35, 1.0);
        Add(Biome.TropicalRainForest, "Tropical rainforest", 0x337755, wet, 0.28, 0.18, 42, new[] { "kapok", "palm" }, 0.60, 0.08, 0.85);
        Add(Biome.TropicalSeasonalForest, "Seasonal forest", 0x559944, wet, 0.30, 0.22, 18, new[] { "acacia", "palm" }, 0.80, 0.10, 0.9);

        return specs;
    }
}
