using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Colours of the sea floor: mixing and shading that leave the alpha, which is the glow, alone.</summary>
internal static class Hue
{
    public static uint Of(float r, float g, float b) => Tint.Rgb(r, g, b);

    /// <summary>One that shines by itself.</summary>
    /// <param name="alpha">255 not at all, 0 altogether.</param>
    public static uint Glow(float r, float g, float b, byte alpha) => Tint.Rgb(r, g, b) & 0xFFFFFF | (uint)alpha << 24;

    public static uint Shade(uint c, float k) => Tint.Scale(c, k) & 0xFFFFFF | c & 0xFF000000;

    public static uint Mix(uint a, uint b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        float alpha = (a >> 24) + ((b >> 24) - (float)(a >> 24)) * t;
        return Tint.Mix(a, b, t) & 0xFFFFFF | (uint)MathF.Round(alpha) << 24;
    }

    /// <summary>A little off, as no two of a kind have quite the same colour.</summary>
    public static uint Vary(uint c, ref MoverRng rng, float by = 0.08f)
    {
        float k = rng.Range(1 - by, 1 + by), warm = rng.Range(-by, by) * 0.5f;
        return Tint.Rgb(Tint.R(c) * k * (1 + warm), Tint.G(c) * k, Tint.B(c) * k * (1 - warm)) & 0xFFFFFF | c & 0xFF000000;
    }
}
