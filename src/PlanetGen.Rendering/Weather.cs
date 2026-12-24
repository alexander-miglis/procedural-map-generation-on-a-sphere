namespace PlanetGen.Rendering;

/// <summary>The weather to show. Everything but the first is a choice that overrules the climate.</summary>
public enum WeatherKind
{
    /// <summary>What the climate brings to this place at this time: fronts come and go.</summary>
    Climate,
    Sunny,
    Fair,
    Overcast,
    Rain,
    Thunderstorm,
    Snowfall,
    Snowstorm,
    Fog
}

/// <summary>What the user has asked of the weather.</summary>
public sealed class WeatherOptions
{
    /// <summary>Off: a clear sky and none of the cost.</summary>
    public bool Enabled { get; set; } = true;

    public WeatherKind Kind { get; set; } = WeatherKind.Climate;

    /// <summary>How much of it: 1 is the weather as it is meant, 0 barely any of it.</summary>
    public double Strength { get; set; } = 1;

    /// <summary>How fast fronts come and go when the climate decides, as a multiple of the default.</summary>
    public double Pace { get; set; } = 1;

    /// <summary>Whether wind and waves follow the weather, or stay as they are set by hand.</summary>
    public bool DrivesSea { get; set; } = true;

    public WeatherOptions Clone() => (WeatherOptions)MemberwiseClone();
}

/// <summary>
/// The weather over one place. Rain and snow are one number, how wet the air is, plus whether it is
/// cold enough to freeze: a front that crosses from a valley into the hills turns from one to the other.
/// </summary>
/// <param name="Cover">Share of the sky under cloud, 0..1.</param>
/// <param name="Depth">How deep the clouds stand, 0 a thin sheet .. 1 a thunderhead.</param>
/// <param name="Damp">0..1. The ground is wet from 0.35, and rain falls from 0.5.</param>
/// <param name="Frozen">0 rain .. 1 snow.</param>
/// <param name="Mist">Fog that lies on the ground, 0..1.</param>
/// <param name="Wind">Metres a second.</param>
public readonly record struct Sky(double Cover, double Depth, double Damp, double Frozen, double Mist, double Wind)
{
    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // The same ramps stand in WeatherGlsl. The ground is wet at the edge of a shower before and
    // after it passes, with nothing having to remember that it rained.
    public double Falling => Smooth(0.50, 0.92, Damp);
    public double Rain => Falling * (1 - Frozen);
    public double Snow => Falling * Frozen;
    public double Wet => Smooth(0.35, 0.55, Damp) * (1 - Frozen);
    public double Lying => Smooth(0.35, 0.72, Damp) * Frozen;

    /// <summary>How dark it is under the cloud, 0..1.</summary>
    public double Gloom => Cover * Smooth(0.25, 1.0, Depth);

    /// <summary>Strokes of lightning a minute within some ten kilometres.</summary>
    public double Strokes => Frozen > 0.5 ? 0 : 11 * Smooth(0.72, 1.0, Depth) * Smooth(0.6, 0.9, Damp);

    public static Sky Clear => new(0, 0.2, 0, 0, 0, 5);

    public static Sky Of(WeatherKind kind) => kind switch
    {
        WeatherKind.Sunny => new(0.10, 0.16, 0, 0, 0, 4),
        WeatherKind.Fair => new(0.44, 0.30, 0, 0, 0, 8),
        WeatherKind.Overcast => new(0.94, 0.42, 0.20, 0, 0.02, 9),
        WeatherKind.Rain => new(0.97, 0.66, 0.78, 0, 0.06, 11),
        WeatherKind.Thunderstorm => new(0.95, 1.00, 0.97, 0, 0.05, 19),
        WeatherKind.Snowfall => new(0.97, 0.45, 0.76, 1, 0.10, 4),
        WeatherKind.Snowstorm => new(1.00, 0.72, 1.00, 1, 0.25, 21),
        WeatherKind.Fog => new(0.42, 0.20, 0.30, 0, 1.00, 1.5),
        _ => Clear
    };

    public static Sky Lerp(Sky a, Sky b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        double L(double x, double y) => x + (y - x) * t;
        return new Sky(L(a.Cover, b.Cover), L(a.Depth, b.Depth), L(a.Damp, b.Damp), L(a.Frozen, b.Frozen), L(a.Mist, b.Mist), L(a.Wind, b.Wind));
    }

    /// <summary>The sea such a wind raises. The swell is left alone: it comes from far off and outlives the wind.</summary>
    public SeaState Sea(SeaState set)
    {
        double storm = Smooth(12, 21, Wind), breeze = Smooth(2, 12, Wind);
        double Of(double calm, double fresh, double gale) => (calm + (fresh - calm) * breeze) * (1 - storm) + gale * storm;
        SeaState sea = set.Clone();
        sea.WindSpeed = Math.Max(Wind, 3);
        sea.StormStrength = storm;
        sea.WaveHeightMultiplier = Of(0.8, 1.0, 1.15);
        sea.WhitecapAmount = Of(0.35, 1.0, 2.2);
        sea.FoamPersistence = Of(0.7, 1.0, 1.9);
        sea.BreakerStrength = Of(0.6, 1.0, 1.8);
        sea.ShoreWashStrength = Of(0.6, 1.0, 1.7);
        return sea;
    }
}
