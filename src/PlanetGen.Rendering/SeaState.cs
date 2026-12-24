namespace PlanetGen.Rendering;

/// <summary>
/// The condition of the sea. The weather sets its wind and waves (see <see cref="Sky.Sea"/>).
///
/// Everything about the ocean's *character* lives here and nothing about its *implementation*, so
/// a calm morning and a storm front are two values of this class rather than two code paths. The
/// wave field itself is regenerated deterministically from these numbers plus the world seed (see
/// <see cref="OceanWaveSystem"/>), so a given sea state always produces the same ocean.
/// </summary>
public sealed class SeaState
{
    /// <summary>Where the wind blows towards, degrees clockwise from north.</summary>
    public double WindDirectionDegrees { get; set; } = 25;

    /// <summary>Wind speed, m/s. Drives wave height through a Pierson-Moskowitz-style fetch law.</summary>
    public double WindSpeed { get; set; } = 11;

    /// <summary>0 = fair, 1 = full storm. Biases foam, whitecapping and breaker violence.</summary>
    public double StormStrength { get; set; }

    /// <summary>Direction the dominant swell travels, degrees clockwise from north. Swell outlives
    /// the wind that made it, so this is deliberately separate from <see cref="WindDirectionDegrees"/>.</summary>
    public double PrimarySwellDirectionDegrees { get; set; } = 25;

    /// <summary>Period of the dominant swell, seconds. Sets the whole wavelength ladder through
    /// the deep-water dispersion relation, so this is the single strongest character knob.</summary>
    public double PrimarySwellPeriod { get; set; } = 11;

    /// <summary>Scales the significant wave height the wind law produces.</summary>
    public double WaveHeightMultiplier { get; set; } = 1;

    /// <summary>How readily steep crests turn white, and how much foam they shed.</summary>
    public double WhitecapAmount { get; set; } = 1;

    /// <summary>Multiplier on how long foam survives once made. Storms make longer-lived foam.</summary>
    public double FoamPersistence { get; set; } = 1;

    /// <summary>Strength of the shallow-water breakers.</summary>
    public double BreakerStrength { get; set; } = 1;

    /// <summary>How far up the beach the wash runs, and how much foam it leaves.</summary>
    public double ShoreWashStrength { get; set; } = 1;

    public static SeaState Calm => new()
    {
        WindSpeed = 4.5,
        StormStrength = 0,
        PrimarySwellPeriod = 12,
        WaveHeightMultiplier = 0.8,
        WhitecapAmount = 0.35,
        FoamPersistence = 0.7,
        BreakerStrength = 0.6,
        ShoreWashStrength = 0.6
    };

    public static SeaState Moderate => new();

    public static SeaState Storm => new()
    {
        WindSpeed = 21,
        StormStrength = 1,
        PrimarySwellPeriod = 9,
        WaveHeightMultiplier = 1.15,
        WhitecapAmount = 2.2,
        FoamPersistence = 1.9,
        BreakerStrength = 1.8,
        ShoreWashStrength = 1.7
    };

    /// <summary>
    /// Blends two sea states. Weather crossfades through this rather than switching, so the sea
    /// builds and lays down over minutes instead of changing between frames. Directions are
    /// interpolated the short way round so a wind backing through north does not spin the swell
    /// the long way about.
    /// </summary>
    public static SeaState Lerp(SeaState a, SeaState b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        static double L(double x, double y, double k) => x + (y - x) * k;
        static double A(double x, double y, double k)
        {
            double d = ((y - x) % 360 + 540) % 360 - 180;
            return x + d * k;
        }
        return new SeaState
        {
            WindDirectionDegrees = A(a.WindDirectionDegrees, b.WindDirectionDegrees, t),
            WindSpeed = L(a.WindSpeed, b.WindSpeed, t),
            StormStrength = L(a.StormStrength, b.StormStrength, t),
            PrimarySwellDirectionDegrees = A(a.PrimarySwellDirectionDegrees, b.PrimarySwellDirectionDegrees, t),
            PrimarySwellPeriod = L(a.PrimarySwellPeriod, b.PrimarySwellPeriod, t),
            WaveHeightMultiplier = L(a.WaveHeightMultiplier, b.WaveHeightMultiplier, t),
            WhitecapAmount = L(a.WhitecapAmount, b.WhitecapAmount, t),
            FoamPersistence = L(a.FoamPersistence, b.FoamPersistence, t),
            BreakerStrength = L(a.BreakerStrength, b.BreakerStrength, t),
            ShoreWashStrength = L(a.ShoreWashStrength, b.ShoreWashStrength, t)
        };
    }

    /// <summary>Significant wave height, metres: the classic 0.021 U^2 fetch-limited estimate.</summary>
    public double SignificantHeightMeters =>
        Math.Clamp(0.021 * WindSpeed * WindSpeed * WaveHeightMultiplier, 0.05, 18.0);

    /// <summary>
    /// A value that changes whenever the generated wave field would change. The wave set is only
    /// rebuilt when this moves, so dragging an unrelated slider costs nothing.
    /// </summary>
    public double Signature =>
        WindDirectionDegrees * 7.13 + WindSpeed * 131.7 + StormStrength * 907.1
        + PrimarySwellDirectionDegrees * 3.37 + PrimarySwellPeriod * 1571.3
        + WaveHeightMultiplier * 51.9;

    public SeaState Clone() => (SeaState)MemberwiseClone();
}

/// <summary>
/// Where the ocean stops behaving like deep water. These are the depth zones from the shoreline
/// design, kept configurable rather than baked into the shader: a steep volcanic coast and a
/// shallow sandy bay want very different breaker geometry out of the same sea state.
/// </summary>
public sealed class OceanTuning
{
    /// <summary>Depth (m) above which waves are untouched deep-water Gerstner.</summary>
    public double DeepDepth { get; set; } = 10;

    /// <summary>Depth (m) at which shoaling is fully applied.</summary>
    public double ShallowDepth { get; set; } = 1.5;

    /// <summary>Depth (m) around which waves break. The breaker band straddles this.</summary>
    public double BreakingDepth { get; set; } = 2.2;

    /// <summary>Depth (m) below which wave amplitude has fallen to nothing and the wash takes over.</summary>
    public double WashDepth { get; set; } = 1.6;

    /// <summary>Amplitude multiplier at full shoaling: waves stand up as they feel the bottom.</summary>
    public double ShoalingAmplitude { get; set; } = 1.9;

    /// <summary>Steepness multiplier at full shoaling: the front face pitches forward.</summary>
    public double ShoalingSteepness { get; set; } = 2.4;

    /// <summary>
    /// Phase advance (radians) applied across the shoaling ramp. This is how the wavelength
    /// shortening and slowing are expressed: a phase that varies with depth adds its own gradient
    /// to the local wavenumber, which is exactly what shoaling does, while keeping the field a
    /// single-valued function of position -- rescaling the wavenumber directly would tear the
    /// wave apart between neighbouring pixels.
    /// </summary>
    public double ShoalingPhase { get; set; } = 2.4;

    /// <summary>How strongly waves swing to face the beach as they shoal, 0..1.</summary>
    public double RefractionStrength { get; set; } = 0.75;

    /// <summary>
    /// Slope (as a fraction of the folding limit) beyond which open water turns white. Has to sit
    /// below the field's total steepness -- 0.52 fair, 0.86 in a storm -- or the sea can never
    /// reach it and no crest ever breaks.
    /// </summary>
    public double WhitecapThreshold { get; set; } = 0.40;

    /// <summary>Slope beyond which a shoaling wave is considered to be breaking.</summary>
    public double BreakingThreshold { get; set; } = 0.34;

    /// <summary>Seconds of foam half-life in fair weather; storms extend it.</summary>
    public double FoamLifetime { get; set; } = 5.5;

    /// <summary>Seconds wet sand takes to dry.</summary>
    public double WetSandDryTime { get; set; } = 9;

    /// <summary>
    /// How high above still water a wave climbs the beach in a 2 m sea, metres, scaled by the actual
    /// wave height at render time. The beach's gradient (<see cref="Landforms.BeachSlope"/>) turns it
    /// into distance: half a metre is about nine metres of sand.
    /// </summary>
    public double MaxRunupHeight { get; set; } = 0.5;

    /// <summary>Scales the height of the waves that run in over the last hundred metres.</summary>
    public double SurfHeight { get; set; } = 1;

    /// <summary>Scales how much white water they leave, on the sea and on the sand.</summary>
    public double SurfFoam { get; set; } = 1;

    public OceanTuning Clone() => (OceanTuning)MemberwiseClone();
}
