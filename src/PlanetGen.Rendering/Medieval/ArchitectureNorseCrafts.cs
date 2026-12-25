// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

// What a craftsman has about him in his open front, for the workshops of both peoples of the north.
public static partial class Architecture
{
    private enum NorseTrade { Weaver, Dyer, Tanner, Potter, Cooper, Carpenter }

    private static NorseEmblem NorseEmblemOf(NorseTrade trade) => trade switch
    {
        NorseTrade.Weaver => NorseEmblem.Spindle, NorseTrade.Dyer => NorseEmblem.Tub, NorseTrade.Tanner => NorseEmblem.Boot, NorseTrade.Potter => NorseEmblem.Jug, NorseTrade.Cooper => NorseEmblem.Cask, _ => NorseEmblem.Hammer
    };

    /// <summary>
    /// The work of a trade in an open front between two depths; <paramref name="z1"/> is the line of the posts, and the
    /// finished wares stand a little way beyond it.
    /// </summary>
    private static void NorseCraft(Mason m, NorseTrade trade, float x0, float x1, float z0, float z1, float h, uint wood, int seed)
    {
        if (m.Far) return;
        float w = x1 - x0, zc = (z0 + z1) / 2, xc = (x0 + x1) / 2;
        ReadOnlySpan<uint> dyes = [Rgb(0.80f, 0.22f, 0.17f), Rgb(0.24f, 0.36f, 0.64f), Rgb(0.92f, 0.72f, 0.26f), Rgb(0.34f, 0.52f, 0.28f), Rgb(0.62f, 0.28f, 0.42f), Rgb(0.88f, 0.50f, 0.22f)];
        switch (trade)
        {
            case NorseTrade.Weaver:
                for (int i = 0; i < 2; i++)
                {
                    // An upright loom with a cloth half woven.
                    float x = x0 + w * (0.27f + 0.46f * i), z = z0 + 0.7f;
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, new(x + s * 0.8f, 0, z + 0.2f), new(x + s * 0.8f, 2.1f, z), 0.12f, 0.12f, false);
                    m.Beam(KitMaterial.Timber, wood, new(x - 0.95f, 2.1f, z), new(x + 0.95f, 2.1f, z), 0.14f, 0.14f, m.Near);
                    m.Both(KitMaterial.Cloth, dyes[(seed + i * 2) % dyes.Length], new(x - 0.7f, 1.0f, z + 0.13f), new(x + 0.7f, 1.0f, z + 0.13f), new(x + 0.7f, 2.05f, z + 0.03f), new(x - 0.7f, 2.05f, z + 0.03f));
                    m.Both(KitMaterial.Canvas, Rgb(1, 0.96f, 0.86f), new(x - 0.7f, 0.3f, z + 0.2f), new(x + 0.7f, 0.3f, z + 0.2f), new(x + 0.7f, 1.0f, z + 0.13f), new(x - 0.7f, 1.0f, z + 0.13f));
                }
                for (int i = 0; i < 4; i++) m.Block(KitMaterial.Cloth, dyes[(seed + i) % dyes.Length], xc - 0.6f + i % 2 * 0.62f, 0.85f + i / 2 * 0.22f, z1 - 0.15f, 0.56f, 0.21f, 0.5f);
                m.Box(KitMaterial.Planks, wood, new(xc - 1.1f, 0.78f, z1 - 0.5f), new(xc + 0.6f, 0.85f, z1 + 0.2f), Sides.None, Vector3.UnitX);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, wood, xc - 0.25f + s * 0.7f, 0, z1 - 0.15f, 0.1f, 0.78f, 0.5f, Sides.Bottom | Sides.Top);
                break;
            case NorseTrade.Dyer:
                for (int i = 0; i < 3; i++) Vat(x0 + w * (0.2f + 0.3f * i), zc - 0.2f + i % 2 * 0.5f, 0.52f, 0.95f, dyes[(seed + i) % dyes.Length]);
                Vat(x1 - 0.75f, z1 + 0.15f, 0.42f, 0.7f, dyes[(seed + 3) % dyes.Length]);
                break;
            case NorseTrade.Tanner:
                for (int i = 0; i < 2; i++)
                {
                    // A hide stretched in a frame, leaning.
                    float x = x0 + w * (0.24f + 0.40f * i), z = i == 0 ? z1 - 0.1f : zc;
                    Vector3 P(float a, float b) => new(x + a, b, z + 0.45f - b * 0.24f);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, P(s * 0.75f, 0), P(s * 0.75f, 2.0f), 0.08f, 0.08f, false);
                    foreach (float y in (ReadOnlySpan<float>)[0.25f, 1.9f]) m.Beam(KitMaterial.Timber, wood, P(-0.85f, y), P(0.85f, y), 0.08f, 0.08f, false);
                    uint hide = i == 0 ? Rgb(0.95f, 0.78f, 0.60f) : Rgb(0.78f, 0.56f, 0.42f);
                    Vector3[] skin = [P(-0.55f, 0.4f), P(-0.15f, 0.55f), P(0.3f, 0.5f), P(0.62f, 0.4f), P(0.5f, 1.1f), P(0.62f, 1.7f), P(0.12f, 1.8f), P(-0.6f, 1.7f), P(-0.45f, 1.1f)];
                    m.Poly(KitMaterial.Hide, hide, [skin[0], skin[1], skin[4], skin[7], skin[8]]); m.Poly(KitMaterial.Hide, hide, [skin[1], skin[2], skin[3], skin[4]]); m.Poly(KitMaterial.Hide, hide, [skin[4], skin[5], skin[6], skin[7]]);
                    m.Poly(KitMaterial.Hide, hide, [skin[8], skin[7], skin[4], skin[1], skin[0]]); m.Poly(KitMaterial.Hide, hide, [skin[4], skin[3], skin[2], skin[1]]); m.Poly(KitMaterial.Hide, hide, [skin[7], skin[6], skin[5], skin[4]]);
                }
                Vat(x1 - 0.95f, zc, 0.62f, 0.7f, Rgb(0.34f, 0.24f, 0.16f)); Vat(x1 - 0.8f, z1 + 0.05f, 0.45f, 0.62f, Rgb(0.42f, 0.32f, 0.22f));
                break;
            case NorseTrade.Potter:
                // The wheel, and boards full of what is drying.
                m.Lathe(KitMaterial.Planks, wood, xc, zc + 0.4f, m.Pick(10, 6, 0), [new(0.08f, 0), new(0.08f, 0.7f), new(0.42f, 0.7f), new(0.42f, 0.77f), new(0.01f, 0.78f)]);
                Pot(xc, 0.78f, zc + 0.4f, 0.2f, Rgb(0.66f, 0.46f, 0.36f));
                for (int k = 0; k < 2; k++)
                {
                    float x = k == 0 ? x0 + 0.95f : x1 - 0.95f;
                    for (int j = 0; j < 3; j++)
                    {
                        float y = 0.45f + j * 0.62f, z = z0 + 0.6f;
                        m.Box(KitMaterial.Planks, wood, new(x - 0.75f, y - 0.05f, z - 0.2f), new(x + 0.75f, y, z + 0.25f), m.Near ? Sides.None : Sides.Back, Vector3.UnitX);
                        for (int i = 0; i < (m.Near ? 4 : 1); i++) Pot(x - 0.55f + i * 0.37f, y, z, 0.13f + (i + j + seed) % 3 * 0.02f, (i + j) % 3 == 0 ? Rgb(0.44f, 0.52f, 0.34f) : Rgb(0.76f, 0.44f, 0.28f));
                    }
                }
                for (int i = 0; i < m.Pick(3, 2, 0); i++) Pot(x0 + 0.5f + i * 0.5f, 0, z1 + 0.1f + i % 2 * 0.15f, 0.22f - i * 0.03f, i == 1 ? Rgb(0.42f, 0.50f, 0.32f) : Rgb(0.74f, 0.42f, 0.27f));
                break;
            case NorseTrade.Cooper:
                for (int i = 0; i < 3; i++) NorseCask(m, x0 + 0.65f + i * 0.82f, 0, z1 - 0.05f - i % 2 * 0.3f, 0.36f, 0.95f, Rgb(1, 0.9f, 0.76f));
                NorseCask(m, x0 + 1.05f, 0.95f, z1 - 0.2f, 0.34f, 0.9f, Rgb(0.95f, 0.82f, 0.66f));
                // One in the making: staves held by a single hoop.
                for (int i = 0; i < 9; i++)
                {
                    float a = MathF.Tau * i / 9;
                    m.Beam(KitMaterial.Timber, Rgb(1, 0.92f, 0.78f), new(xc + 0.9f + MathF.Sin(a) * 0.3f, 0, zc + MathF.Cos(a) * 0.3f), new(xc + 0.9f + MathF.Sin(a) * 0.52f, 1.05f, zc + MathF.Cos(a) * 0.52f), 0.17f, 0.04f, m.Near, new(MathF.Sin(a), 0, MathF.Cos(a)));
                }
                if (m.Near) for (int i = 0; i < 4; i++) m.Lathe(KitMaterial.Timber, Rgb(0.8f, 0.6f, 0.4f), x1 - 0.7f, z0 + 0.5f, 8, [new(0.46f, 1.1f + i * 0.12f), new(0.48f, 1.15f + i * 0.12f), new(0.455f, 1.1f + i * 0.12f)]);
                break;
            default:
                // A beam on trestles, planks against the wall, a wheel.
                for (int i = 0; i < 2; i++)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, new(xc - 1.1f + i * 2.2f, 0, zc + 0.5f + s * 0.38f), new(xc - 1.1f + i * 2.2f, 0.78f, zc + 0.5f + s * 0.06f), 0.09f, 0.09f, false);
                m.Beam(KitMaterial.Timber, Rgb(1, 0.90f, 0.74f), new(xc - 1.9f, 0.9f, zc + 0.5f), new(xc + 1.9f, 0.9f, zc + 0.5f), 0.26f, 0.24f);
                for (int i = 0; i < 5; i++) m.Beam(KitMaterial.Planks, Times(Rgb(1, 0.92f, 0.78f), 0.8f + 0.04f * i), new(x0 + 0.5f + i * 0.3f, 0, z0 + 0.85f), new(x0 + 0.55f + i * 0.3f, 2.4f + i % 2 * 0.25f, z0 + 0.15f), 0.26f, 0.05f, m.Near);
                using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2 - 0.2f) * Matrix4x4.CreateTranslation(x1 - 0.8f, 0.62f, z1 - 0.1f)))
                {
                    m.Lathe(KitMaterial.Timber, wood, 0, 0, m.Pick(12, 7, 0), [new(0.6f, -0.04f), new(0.6f, 0.05f), new(0.48f, 0.05f), new(0.48f, -0.04f), new(0.6f, -0.04f)]);
                    m.Lathe(KitMaterial.Timber, wood, 0, 0, m.Pick(6, 4, 0), [new(0.01f, -0.1f), new(0.1f, -0.1f), new(0.1f, 0.12f), new(0.01f, 0.12f)]);
                    for (int i = 0; i < 4 && m.Near; i++) { float a = MathF.PI * i / 4; Vector3 d = new(MathF.Cos(a) * 0.5f, 0, MathF.Sin(a) * 0.5f); m.Beam(KitMaterial.Timber, wood, -d, d, 0.05f, 0.05f, false); }
                }
                break;
        }

        void Vat(float x, float z, float r, float high, uint dye)
        {
            m.Lathe(KitMaterial.Planks, wood, x, z, m.Pick(10, 6, 0), [new(r * 0.9f, 0), new(r, high), new(r - 0.05f, high), new(r - 0.05f, high - 0.12f)]);
            m.Lathe(KitMaterial.Plaster, dye, x, z, m.Pick(10, 6, 0), [new(r - 0.04f, high - 0.12f), new(0.01f, high - 0.12f)]);
            if (m.Near) m.Lathe(KitMaterial.Iron, Wrought, x, z, 10, [new(r * 0.965f, high * 0.55f), new(r * 0.985f, high * 0.63f)]);
        }
        void Pot(float x, float y, float z, float r, uint clay) =>
            m.Lathe(KitMaterial.Plaster, clay, x, z, m.Pick(7, 4, 0), m.Middle ? [new(r * 0.7f, y), new(r, y + r), new(0.01f, y + r * 2)] : [new(r * 0.55f, y), new(r, y + r * 1.0f), new(r * 0.5f, y + r * 1.9f), new(r * 0.62f, y + r * 2.2f), new(0.01f, y + r * 1.8f)]);
    }

    /// <summary>
    /// What hangs in the drying loft of a trade, on a pole along x: dyed cloths, hides, or hanks of yarn.
    /// </summary>
    private static void NorseHangings(Mason m, NorseTrade trade, float x0, float x1, float y, float z, float drop, int seed)
    {
        if (trade is NorseTrade.Potter or NorseTrade.Cooper or NorseTrade.Carpenter) return;
        ReadOnlySpan<uint> dyes = [Rgb(0.82f, 0.22f, 0.17f), Rgb(0.24f, 0.38f, 0.68f), Rgb(0.95f, 0.76f, 0.28f), Rgb(0.34f, 0.54f, 0.30f), Rgb(0.98f, 0.95f, 0.86f), Rgb(0.64f, 0.28f, 0.44f)];
        int n = Math.Max(2, (int)((x1 - x0) / (trade == NorseTrade.Dyer ? 1.0f : 0.85f)));
        if (!m.Far) m.Beam(KitMaterial.Timber, Rgb(0.8f, 0.7f, 0.6f), new(x0, y, z), new(x1, y, z), 0.07f, 0.07f, false);
        for (int i = 0; i < n; i++)
        {
            float a = x0 + (x1 - x0) * (i + 0.06f) / n, b = x0 + (x1 - x0) * (i + 0.94f) / n, long_ = drop * (0.72f + (i * 5 + seed) % 4 * 0.09f);
            uint tint = trade switch { NorseTrade.Dyer => dyes[(seed + i) % dyes.Length], NorseTrade.Tanner => (i + seed) % 2 == 0 ? Rgb(0.95f, 0.76f, 0.58f) : Rgb(0.72f, 0.50f, 0.38f), _ => i % 2 == 0 ? Rgb(1, 0.97f, 0.88f) : dyes[(seed + i) % dyes.Length] };
            KitMaterial cloth = trade == NorseTrade.Tanner ? KitMaterial.Hide : KitMaterial.Cloth;
            if (m.Far) { if (trade == NorseTrade.Dyer && i < 4) m.Both(cloth, tint, new(a, y - long_, z), new(b, y - long_, z), new(b, y, z), new(a, y, z)); continue; }
            // It falls in two leaves over the pole.
            m.Both(cloth, tint, new(a, y - long_, z + 0.1f), new(b, y - long_, z + 0.1f), new(b, y + 0.04f, z), new(a, y + 0.04f, z));
            if (m.Near) m.Both(cloth, Times(tint, 0.85f), new(b, y - long_ * 0.8f, z - 0.1f), new(a, y - long_ * 0.8f, z - 0.1f), new(a, y + 0.04f, z), new(b, y + 0.04f, z));
        }
    }
}
