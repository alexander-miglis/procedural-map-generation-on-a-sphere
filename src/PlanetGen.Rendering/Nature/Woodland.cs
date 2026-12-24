using System.Globalization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Nature;

/// <summary>
/// Where the woods are.
///
/// The climate says how much of the country is wooded; noise at nine sizes, from 15 km down to 60 m,
/// says which parts. The noise is cut off sharply at the height that leaves the right share standing,
/// so a wood has an edge one can walk along, bays and headlands in that edge, and glades inside it,
/// while a dry country has the same shapes reduced to copses.
///
/// Trees are planted by this class on the processor; the ground under and beyond them is shaded by
/// <see cref="Glsl"/>, which is the same function. Change one, change the other.
/// </summary>
public static class Woodland
{
    public const int Octaves = 9;

    /// <summary>
    /// Size of the largest swings between open and wooded country, metres. Without some this large the
    /// clearings look dealt out evenly when seen from a height.
    /// </summary>
    public const double CoarsestCell = 15000;

    /// <summary>The first octave that a tile of country must have at every tree, and not only on its grid.</summary>
    public const int Fine = 5;

    /// <summary>How strongly each size of clearing counts, coarsest first.</summary>
    internal static readonly double[] Weight = { 0.46, 0.42, 0.40, 0.34, 0.28, 0.22, 0.165, 0.115, 0.075 };

    /// <summary>The same for the age of the stands, and for what grows in them.</summary>
    internal static readonly double[] AgeWeight = { 0, 0.5, 0, 0.6, 1, 1, 0, 0, 0 }, MixWeight = { 0.7, 0, 0.8, 0.7, 0.6, 0.5, 0.4, 0, 0 };

    /// <summary>Standard deviation of one octave of gradient noise.</summary>
    internal const double NoiseSpread = 0.191;

    internal static readonly (float X, float Y, float Z) CoverSalt = (53, 17, 89), AgeSalt = (101, 7, 31), MixSalt = (11, 211, 67);

    internal static readonly double TotalSpread = Spread(Weight), AgeSpread = Spread(AgeWeight), MixSpread = Spread(MixWeight);

    private static double Spread(double[] weight) => NoiseSpread * Math.Sqrt(weight.Sum(w => w * w));

    /// <summary>The share of the ground that is wooded, 0..1.</summary>
    /// <param name="coast">Metres to the waterline.</param>
    /// <param name="rocky">0 a beach, 1 a cliffed coast, which trees come closer to.</param>
    /// <param name="valley">1 in the valley of a river, where even dry country has trees.</param>
    public static double Share(double t, double m, double slope, double coast, double rocky, double ash, double valley)
    {
        double share = Smooth(0.08, 0.30, m) * (0.14 + 0.74 * Smooth(0.26, 0.66, m));
        share += (1 - share) * 0.45 * valley * Smooth(0.08, 0.22, m);
        share *= Smooth(0.12, 0.23, t);
        share *= 1 - 0.45 * Smooth(0.72, 0.84, t) * (1 - Smooth(0.45, 0.62, m));
        share *= 1 - Smooth(0.75, 1.20, slope);
        share *= Smooth(22 - 12 * rocky, 90 - 60 * rocky, coast);
        return share * (1 - Smooth(0.05, 0.24, ash));
    }

    /// <summary>How far above or below the noise the edge of the woods lies, in standard deviations.</summary>
    public static double Threshold(double share)
    {
        // Tukey's shortcut to the inverse of the normal distribution.
        share = Math.Clamp(share, 0.0005, 0.9995);
        return 4.91 * (Math.Pow(share, 0.14) - Math.Pow(1 - share, 0.14));
    }

    /// <summary>1 inside a wood, 0 outside; between them a hem about ten metres wide.</summary>
    public static double Cover(double share, double noise) => Smooth(-0.07, 0.07, Threshold(share) - noise);

    /// <summary>What part of the trees are conifers. They hold the cold; farther south they keep to stands of their own.</summary>
    public static double Conifers(double t, double m)
        => 0.92 - 0.80 * Smooth(0.33, 0.52, t) + 0.12 * Smooth(0.45, 0.25, m) * Smooth(0.6, 0.4, t);

    /// <summary>1 where jungle trees grow.</summary>
    public static double Tropical(double t, double m) => Smooth(0.68, 0.80, t) * Smooth(0.40, 0.58, m);

    internal static double Smooth(double a, double b, double x)
    {
        double k = Math.Clamp((x - a) / (b - a), 0, 1);
        return k * k * (3 - 2 * k);
    }

    private static string F(double v) => v.ToString("0.0#######", CultureInfo.InvariantCulture);
    private static string V((float X, float Y, float Z) s) => $"vec3({F(s.X)}, {F(s.Y)}, {F(s.Z)})";

    /// <summary>The same for a shader. Needs the renderer's noise. <c>uWoodOct</c> is the octave of <see cref="CoarsestCell"/>.</summary>
    public static string Glsl => $$"""

        uniform int uWoodOct;
        const float WOOD_WEIGHT[{{Octaves}}] = float[]({{string.Join(", ", Weight.Select(F))}});
        const float WOOD_AGE[{{Octaves}}] = float[]({{string.Join(", ", AgeWeight.Select(F))}});
        const float WOOD_MIX[{{Octaves}}] = float[]({{string.Join(", ", MixWeight.Select(F))}});

        float woodShare(float t, float m, float slope, float coast, float rocky, float ash, float valley) {
            float share = smoothstep(0.08, 0.30, m) * (0.14 + 0.74 * smoothstep(0.26, 0.66, m));
            share += (1.0 - share) * 0.45 * valley * smoothstep(0.08, 0.22, m);
            share *= smoothstep(0.12, 0.23, t);
            share *= 1.0 - 0.45 * smoothstep(0.72, 0.84, t) * (1.0 - smoothstep(0.45, 0.62, m));
            share *= 1.0 - smoothstep(0.75, 1.20, slope);
            share *= smoothstep(22.0 - 12.0 * rocky, 90.0 - 60.0 * rocky, coast);
            return share * (1.0 - smoothstep(0.05, 0.24, ash));
        }

        float woodConifers(float t, float m) {
            return 0.92 - 0.80 * smoothstep(0.33, 0.52, t) + 0.12 * (1.0 - smoothstep(0.25, 0.45, m)) * (1.0 - smoothstep(0.4, 0.6, t));
        }
        float woodTropical(float t, float m) { return smoothstep(0.68, 0.80, t) * smoothstep(0.40, 0.58, m); }

        float woodThreshold(float share) {
            share = clamp(share, 0.0005, 0.9995);
            return 4.91 * (pow(share, 0.14) - pow(1.0 - share, 0.14));
        }

        // Cover, then age and mixture in standard deviations. Clearings too small for the texels are
        // not left out but averaged: the edge widens by as much as they would have moved it.
        vec3 woodland(vec3 sd, float share, float spacing) {
            vec3 dq = sd * detailFreq;
            float sum = 0.0, lost = 0.0, age = 0.0, mixed = 0.0, cell = EARTH_M / detailFreq;
            for (int i = 0; i < TERRAIN_OCT; i++) {
                int k = i - uWoodOct;
                if (k >= {{Octaves}}) break;
                if (k >= 0) {
                    float w = smoothstep(1.6, 4.0, cell / spacing);
                    if (w > 0.0) sum += w * WOOD_WEIGHT[k] * gnoiseV(anchorCell[i] + {{V(CoverSalt)}}, anchorFrac[i] + dq);
                    lost += (1.0 - w * w) * WOOD_WEIGHT[k] * WOOD_WEIGHT[k];
                    if (w * WOOD_AGE[k] > 0.0) age += w * WOOD_AGE[k] * gnoiseV(anchorCell[i] + {{V(AgeSalt)}}, anchorFrac[i] + dq);
                    if (w * WOOD_MIX[k] > 0.0) mixed += w * WOOD_MIX[k] * gnoiseV(anchorCell[i] + {{V(MixSalt)}}, anchorFrac[i] + dq);
                }
                cell *= 0.5;
                dq = OCT_ROT * dq * 2.0;
            }
            const float SPREAD = {{F(TotalSpread)}};
            float hem = 0.07 + 1.7 * sqrt(lost) * {{F(NoiseSpread)}} / SPREAD;
            return vec3(smoothstep(-hem, hem, woodThreshold(share) - sum / SPREAD),
                        age / {{F(AgeSpread)}}, mixed / {{F(MixSpread)}});
        }

        // WoodNoise.Patches: one size of noise, on the lattice a salt picks.
        float woodPatches(vec3 sd, int octave, float salt) {
            vec3 dq = sd * detailFreq;
            for (int i = 0; i < uWoodOct + octave; i++) dq = OCT_ROT * dq * 2.0;
            return gnoiseV(anchorCell[uWoodOct + octave] + vec3(29.0 + salt, 151.0 - salt, 7.0 * salt), anchorFrac[uWoodOct + octave] + dq) / {{F(NoiseSpread)}};
        }
        """;
}

/// <summary>
/// The woodland noise around one anchor. Setting an anchor up costs as much as a hundred points, so
/// one serves a whole tile of country.
/// </summary>
public sealed class WoodNoise
{
    private readonly Vec3 _anchor;
    private readonly float[] _cell, _frac;

    // The way from the anchor, in the turned and scaled lattice of each octave.
    private readonly Vec3[] _x = new Vec3[Woodland.Octaves], _y = new Vec3[Woodland.Octaves], _z = new Vec3[Woodland.Octaves];
    private readonly int _first;

    public WoodNoise(SurfaceQuery surface, Vec3 anchor)
    {
        _anchor = anchor;
        ContinuousTerrain.ComputeAnchors(anchor, surface.DetailFrequency, surface.Seed, out _cell, out _frac, out _, out _);
        _first = FirstOctave(surface.DetailFrequency);
        double f = surface.DetailFrequency;
        Vec3 x = new(f, 0, 0), y = new(0, f, 0), z = new(0, 0, f);
        for (int i = 0; i < _first + Woodland.Octaves; i++)
        {
            if (i >= _first) (_x[i - _first], _y[i - _first], _z[i - _first]) = (x, y, z);
            // OCT_ROT of the shaders, and twice as fine.
            (x, y, z) = ((x * 0.62161 - y * 0.78333) * 2, (x * 0.64647 + y * 0.51305 - z * 0.56464) * 2,
                         (x * 0.44229 + y * 0.35101 + z * 0.82534) * 2);
        }
    }

    /// <summary>Octave of <see cref="Woodland.CoarsestCell"/>.</summary>
    public static int FirstOctave(double detailFrequency) => Math.Max(0, Landforms.OctaveForCell(detailFrequency, Woodland.CoarsestCell));

    /// <summary>
    /// Cover noise of the sizes <paramref name="from"/> up to <paramref name="to"/>, in standard deviations
    /// of the whole sum. The coarse ones vary so slowly that a tile only needs them on its grid.
    /// </summary>
    public double Cover(Vec3 at, int from, int to)
    {
        double sum = 0;
        for (int k = from; k < to; k++) sum += Woodland.Weight[k] * Get(k, Woodland.CoverSalt, at);
        return sum / Woodland.TotalSpread;
    }

    /// <summary>How old a stand is and what grows in it, both in standard deviations.</summary>
    public (double Age, double Mix) Stand(Vec3 at)
    {
        double age = 0, mix = 0;
        for (int k = 0; k < Woodland.Octaves; k++)
        {
            if (Woodland.AgeWeight[k] > 0) age += Woodland.AgeWeight[k] * Get(k, Woodland.AgeSalt, at);
            if (Woodland.MixWeight[k] > 0) mix += Woodland.MixWeight[k] * Get(k, Woodland.MixSalt, at);
        }
        return (age / Woodland.AgeSpread, mix / Woodland.MixSpread);
    }

    /// <summary>One size of noise on a lattice of its own, in standard deviations.</summary>
    public double Patches(Vec3 at, int octave, int salt) => Get(octave, (29 + salt, 151 - salt, 7 * salt), at) / Woodland.NoiseSpread;

    private double Get(int k, (float, float, float) salt, Vec3 at)
    {
        Vec3 d = at - _anchor;
        return SurfaceQuery.Octave(_cell, _frac, _first + k, salt, new Vec3(_x[k].Dot(d), _y[k].Dot(d), _z[k].Dot(d)));
    }
}
