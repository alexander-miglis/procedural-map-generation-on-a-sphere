using PlanetGen.Core.Generation;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>Colour ramps. The biome colours follow Red Blob Games' mapgen2 palette.</summary>
public static class Palette
{
    private static readonly Dictionary<Biome, SKColor> BiomeColors = new()
    {
        [Biome.DeepOcean] = new SKColor(0x1E, 0x28, 0x50),
        [Biome.Ocean] = new SKColor(0x2C, 0x3E, 0x73),
        [Biome.ShallowWater] = new SKColor(0x3F, 0x5A, 0x91),
        [Biome.SeaIce] = new SKColor(0xD5, 0xEA, 0xF2),
        [Biome.Beach] = new SKColor(0xA0, 0x90, 0x77),
        [Biome.Ice] = new SKColor(0xE8, 0xFA, 0xFA),
        [Biome.Snow] = new SKColor(0xFF, 0xFF, 0xFF),
        [Biome.Tundra] = new SKColor(0xBB, 0xBB, 0xAA),
        [Biome.Bare] = new SKColor(0x88, 0x88, 0x88),
        [Biome.Scorched] = new SKColor(0x55, 0x55, 0x55),
        [Biome.Taiga] = new SKColor(0x99, 0xAA, 0x77),
        [Biome.Shrubland] = new SKColor(0x88, 0x99, 0x77),
        [Biome.TemperateDesert] = new SKColor(0xC9, 0xD2, 0x9B),
        [Biome.TemperateRainForest] = new SKColor(0x44, 0x88, 0x55),
        [Biome.TemperateDeciduousForest] = new SKColor(0x67, 0x94, 0x59),
        [Biome.Grassland] = new SKColor(0x88, 0xAA, 0x55),
        [Biome.SubtropicalDesert] = new SKColor(0xD2, 0xB9, 0x8B),
        [Biome.TropicalRainForest] = new SKColor(0x33, 0x77, 0x55),
        [Biome.TropicalSeasonalForest] = new SKColor(0x55, 0x99, 0x44)
    };

    /// <summary>
    /// The ground itself, as it looks when stood on: turf, leaf litter, dry soil. The biome colours above
    /// are for maps, where a rain forest is the blue-green of its canopy. A meadow of that colour looks
    /// like mint ice cream.
    /// </summary>
    private static readonly Dictionary<Biome, SKColor> GroundColors = new()
    {
        [Biome.Tundra] = new SKColor(0x8F, 0x8A, 0x6C),
        [Biome.Taiga] = new SKColor(0x6B, 0x74, 0x47),
        [Biome.Shrubland] = new SKColor(0x8A, 0x87, 0x59),
        [Biome.TemperateDesert] = new SKColor(0xB9, 0xA9, 0x7C),
        [Biome.TemperateRainForest] = new SKColor(0x50, 0x68, 0x30),
        [Biome.TemperateDeciduousForest] = new SKColor(0x66, 0x7B, 0x39),
        [Biome.Grassland] = new SKColor(0x88, 0x91, 0x4B),
        [Biome.SubtropicalDesert] = new SKColor(0xCB, 0xAD, 0x7C),
        [Biome.TropicalRainForest] = new SKColor(0x48, 0x61, 0x2B),
        [Biome.TropicalSeasonalForest] = new SKColor(0x6C, 0x7F, 0x36)
    };

    /// <summary>Colour of the bare ground and turf of a biome, for the surface seen up close.</summary>
    public static SKColor GroundOf(Biome b) => GroundColors.TryGetValue(b, out var c) ? c : Of(b);

    /// <summary>Biomes in a sensible legend order.</summary>
    public static readonly Biome[] LegendOrder =
    {
        Biome.DeepOcean, Biome.Ocean, Biome.ShallowWater, Biome.SeaIce, Biome.Beach,
        Biome.Snow, Biome.Ice, Biome.Tundra, Biome.Bare, Biome.Scorched, Biome.Taiga,
        Biome.Shrubland, Biome.TemperateDesert, Biome.Grassland,
        Biome.TemperateDeciduousForest, Biome.TemperateRainForest,
        Biome.SubtropicalDesert, Biome.TropicalSeasonalForest, Biome.TropicalRainForest
    };

    public static SKColor Of(Biome b) => BiomeColors.TryGetValue(b, out var c) ? c : SKColors.Magenta;

    private static readonly (double stop, SKColor color)[] LandRamp =
    {
        (0.00, new SKColor(0x4A, 0x8A, 0x4A)),
        (0.15, new SKColor(0x86, 0xA6, 0x4B)),
        (0.35, new SKColor(0xCB, 0xB8, 0x6A)),
        (0.55, new SKColor(0xA8, 0x7B, 0x50)),
        (0.75, new SKColor(0x8A, 0x74, 0x6B)),
        (0.90, new SKColor(0xC8, 0xC4, 0xC0)),
        (1.00, new SKColor(0xFF, 0xFF, 0xFF))
    };

    private static readonly (double stop, SKColor color)[] SeaRamp =
    {
        (0.00, new SKColor(0x0B, 0x14, 0x33)),
        (0.45, new SKColor(0x1B, 0x2F, 0x63)),
        (0.80, new SKColor(0x33, 0x59, 0x94)),
        (1.00, new SKColor(0x5C, 0x8C, 0xC0))
    };

    private static readonly (double stop, SKColor color)[] MoistureRamp =
    {
        (0.00, new SKColor(0xB5, 0x6B, 0x2A)),
        (0.35, new SKColor(0xDD, 0xCE, 0x8A)),
        (0.60, new SKColor(0x8F, 0xC1, 0x8F)),
        (1.00, new SKColor(0x14, 0x4F, 0x8A))
    };

    private static readonly (double stop, SKColor color)[] TemperatureRamp =
    {
        (0.00, new SKColor(0x2B, 0x3D, 0x8F)),
        (0.30, new SKColor(0x53, 0xB0, 0xCF)),
        (0.55, new SKColor(0xF2, 0xE3, 0x8C)),
        (0.78, new SKColor(0xE8, 0x8A, 0x35)),
        (1.00, new SKColor(0xA3, 0x1E, 0x1E))
    };

    public static SKColor Ramp((double stop, SKColor color)[] ramp, double t)
    {
        t = Math.Clamp(t, 0, 1);
        for (int i = 1; i < ramp.Length; i++)
        {
            if (t <= ramp[i].stop)
            {
                double span = ramp[i].stop - ramp[i - 1].stop;
                double f = span <= 0 ? 0 : (t - ramp[i - 1].stop) / span;
                return Lerp(ramp[i - 1].color, ramp[i].color, f);
            }
        }
        return ramp[^1].color;
    }

    /// <summary>Hypsometric tint: blue below sea level, green-to-white above.</summary>
    public static SKColor Elevation(double e)
        => e < 0 ? Ramp(SeaRamp, 1.0 + Math.Clamp(e, -1, 0)) : Ramp(LandRamp, Math.Clamp(e, 0, 1));

    public static SKColor Moisture(double m) => Ramp(MoistureRamp, m);
    public static SKColor Temperature(double t) => Ramp(TemperatureRamp, t);

    /// <summary>Distinct, evenly spread hues for plate colouring.</summary>
    public static SKColor PlateColor(int index, bool oceanic)
    {
        double hue = (index * 137.508) % 360.0;
        return SKColor.FromHsl((float)hue, oceanic ? 45f : 62f, oceanic ? 38f : 62f);
    }

    public static SKColor Lerp(SKColor a, SKColor b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new SKColor(
            (byte)Math.Round(a.Red + (b.Red - a.Red) * t),
            (byte)Math.Round(a.Green + (b.Green - a.Green) * t),
            (byte)Math.Round(a.Blue + (b.Blue - a.Blue) * t),
            (byte)Math.Round(a.Alpha + (b.Alpha - a.Alpha) * t));
    }

    /// <summary>Multiplies a colour by a light factor, clamped.</summary>
    public static SKColor Shade(SKColor c, double light)
    {
        light = Math.Clamp(light, 0, 2);
        return new SKColor(
            (byte)Math.Clamp(c.Red * light, 0, 255),
            (byte)Math.Clamp(c.Green * light, 0, 255),
            (byte)Math.Clamp(c.Blue * light, 0, 255),
            c.Alpha);
    }
}
