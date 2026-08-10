namespace PlanetGen.Core.Generation;

public enum Biome
{
    DeepOcean,
    Ocean,
    ShallowWater,
    SeaIce,
    Beach,
    Ice,
    Snow,
    Tundra,
    Bare,
    Scorched,
    Taiga,
    Shrubland,
    TemperateDesert,
    TemperateRainForest,
    TemperateDeciduousForest,
    Grassland,
    SubtropicalDesert,
    TropicalRainForest,
    TropicalSeasonalForest
}

public static class Biomes
{
    // Whittaker-style lookup, rows = temperature zone (cold -> hot), columns = moisture zone (dry -> wet).
    private static readonly Biome[,] Table =
    {
        // polar
        { Biome.Bare, Biome.Bare, Biome.Tundra, Biome.Snow, Biome.Snow, Biome.Snow },
        // subpolar
        { Biome.Bare, Biome.Tundra, Biome.Tundra, Biome.Taiga, Biome.Taiga, Biome.Taiga },
        // temperate
        { Biome.TemperateDesert, Biome.TemperateDesert, Biome.Grassland, Biome.TemperateDeciduousForest, Biome.TemperateDeciduousForest, Biome.TemperateRainForest },
        // subtropical
        { Biome.TemperateDesert, Biome.Grassland, Biome.Grassland, Biome.Shrubland, Biome.TemperateDeciduousForest, Biome.TemperateRainForest },
        // tropical
        { Biome.SubtropicalDesert, Biome.SubtropicalDesert, Biome.Grassland, Biome.TropicalSeasonalForest, Biome.TropicalSeasonalForest, Biome.TropicalRainForest }
    };

    /// <summary>Below this temperature the surface is permanently frozen.</summary>
    public const double IceTemperature = 0.06;

    private static readonly double[] TemperatureBands = { 0.15, 0.30, 0.58, 0.78 };
    private static readonly double[] MoistureBands = { 0.16, 0.33, 0.50, 0.66, 0.83 };

    private static int Band(double value, double[] thresholds)
    {
        int i = 0;
        while (i < thresholds.Length && value >= thresholds[i]) i++;
        return i;
    }

    /// <param name="elevation">Signed elevation; negative is below sea level.</param>
    /// <param name="moisture">0..1 rainfall.</param>
    /// <param name="temperature">0..1 surface temperature.</param>
    public static Biome Classify(double elevation, double moisture, double temperature)
    {
        if (elevation < 0)
        {
            if (temperature < 0.08) return Biome.SeaIce;
            if (elevation < -0.35) return Biome.DeepOcean;
            if (elevation < -0.06) return Biome.Ocean;
            return Biome.ShallowWater;
        }

        if (temperature < IceTemperature) return Biome.Ice;
        if (elevation < 0.015) return Biome.Beach;

        return Table[Band(temperature, TemperatureBands), Band(moisture, MoistureBands)];
    }

    public static bool IsWater(Biome b)
        => b is Biome.DeepOcean or Biome.Ocean or Biome.ShallowWater or Biome.SeaIce;

    public static string DisplayName(Biome b) => b switch
    {
        Biome.DeepOcean => "Deep ocean",
        Biome.ShallowWater => "Shallow water",
        Biome.SeaIce => "Sea ice",
        Biome.TemperateRainForest => "Temperate rainforest",
        Biome.TemperateDeciduousForest => "Deciduous forest",
        Biome.TemperateDesert => "Temperate desert",
        Biome.SubtropicalDesert => "Subtropical desert",
        Biome.TropicalRainForest => "Tropical rainforest",
        Biome.TropicalSeasonalForest => "Seasonal forest",
        _ => b.ToString()
    };
}
