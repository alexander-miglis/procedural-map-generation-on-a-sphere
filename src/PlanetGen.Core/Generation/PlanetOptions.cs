namespace PlanetGen.Core.Generation;

public enum WindModel
{
    /// <summary>Alternating easterly/westerly latitude bands, like Earth's trade winds.</summary>
    LatitudeBands,
    /// <summary>One constant wind direction in the local tangent frame everywhere.</summary>
    Uniform
}

/// <summary>
/// Every knob that changes the planet itself. Rendering options live in PlanetGen.Rendering.
/// Instances are plain data and round-trip through System.Text.Json, so presets are easy.
/// </summary>
public sealed class PlanetOptions
{
    // ---------------- mesh ----------------

    /// <summary>Master seed. Everything downstream derives from this.</summary>
    public int Seed { get; set; } = 12345;

    /// <summary>
    /// Number of Voronoi regions (map tiles). 1k is coarse, 20k is detailed. The 120k default is the
    /// regime the surface view and the golden set are tuned for -- it is where the terrain atlas is
    /// stretched thinnest -- and costs roughly 0.6 s to generate.
    /// </summary>
    public int PointCount { get; set; } = 120_000;

    /// <summary>0 = clean Fibonacci lattice (visible spiral), 1 = heavily jittered (organic).</summary>
    public double Jitter { get; set; } = 0.45;

    // ---------------- tectonics ----------------

    /// <summary>Number of tectonic plates. Few large plates give big continents.</summary>
    public int PlateCount { get; set; } = 26;

    /// <summary>Fraction of plates that start as oceanic crust.</summary>
    public double OceanicPlateFraction { get; set; } = 0.55;

    /// <summary>Plate drift speed. Higher means stronger collisions and more mountains.</summary>
    public double PlateSpeed { get; set; } = 1.0;

    /// <summary>How much convergence counts as a collision. Higher = fewer mountain ranges.</summary>
    public double CollisionThreshold { get; set; } = 0.55;

    // ---------------- elevation ----------------

    /// <summary>Strength of the fractal noise added on top of the tectonic elevation field.</summary>
    public double NoiseAmplitude { get; set; } = 0.22;

    /// <summary>Noise frequency in cycles per planet radius. Higher = smaller features.</summary>
    public double NoiseFrequency { get; set; } = 2.2;

    /// <summary>Number of noise octaves summed. More adds finer detail at more cost.</summary>
    public int NoiseOctaves { get; set; } = 5;

    /// <summary>Frequency multiplier between successive noise octaves.</summary>
    public double NoiseLacunarity { get; set; } = 2.0;

    /// <summary>Amplitude multiplier between successive noise octaves. Higher is rougher.</summary>
    public double NoiseGain { get; set; } = 0.5;

    /// <summary>Shifts the shoreline. Positive floods the planet, negative drains it.</summary>
    public double SeaLevel { get; set; } = 0.12;

    /// <summary>Exponent applied to land elevation. &gt;1 flattens plains and sharpens peaks.</summary>
    public double ElevationContrast { get; set; } = 1.15;

    // ---------------- climate ----------------

    /// <summary>Earth-like alternating wind bands, or one constant direction everywhere.</summary>
    public WindModel WindModel { get; set; } = WindModel.LatitudeBands;

    /// <summary>Number of alternating wind bands per pole-to-pole sweep (LatitudeBands only).</summary>
    public double WindBands { get; set; } = 3.0;

    /// <summary>Wind direction in the local tangent frame, degrees clockwise from east (Uniform only).</summary>
    public double WindAngleDegrees { get; set; } = 0.0;

    /// <summary>Poleward (+) or equatorward (-) component added to the banded wind.</summary>
    public double WindPolewardTilt { get; set; } = 0.15;

    /// <summary>Humidity that air over open water is topped back up to, 0..1.</summary>
    public double Evaporation { get; set; } = 0.9;

    /// <summary>Background rainout per radian travelled. Higher dries continental interiors out faster.</summary>
    public double BaseRainRate { get; set; } = 1.2;

    /// <summary>Extra rain per unit of uphill gain. This is what carves rain shadows.</summary>
    public double OrographicRain { get; set; } = 3.0;

    /// <summary>Advection steps; 0 picks a value from the mesh resolution. Each step moves air one region.</summary>
    public int MoistureIterations { get; set; }

    /// <summary>Contrast curve applied to the final moisture field. Below 1 lifts the dry end.</summary>
    public double MoistureGamma { get; set; } = 1.0;

    /// <summary>Temperature at the equator at sea level, 0..1.</summary>
    public double EquatorTemperature { get; set; } = 1.0;

    /// <summary>Temperature at the poles at sea level, 0..1 (may go negative for a snowball).</summary>
    public double PoleTemperature { get; set; } = -0.15;

    /// <summary>Shape of the equator-to-pole falloff. Higher = a wider warm tropical belt.</summary>
    public double TemperatureLatitudeFalloff { get; set; } = 1.3;

    /// <summary>Temperature lost per unit of elevation. This is what puts snow on mountains.</summary>
    public double TemperatureLapseRate { get; set; } = 0.85;

    /// <summary>Global offset added to every temperature.</summary>
    public double TemperatureOffset { get; set; } = 0.0;

    // ---------------- rivers ----------------

    /// <summary>Rainfall-to-discharge multiplier. Higher makes every river bigger.</summary>
    public double RiverFlowFactor { get; set; } = 0.5;

    public PlanetOptions Clone() => (PlanetOptions)MemberwiseClone();
}
