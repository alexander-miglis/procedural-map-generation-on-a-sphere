using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Goods on the quay and in the yard, and the small furniture of streets.
public static partial class Architecture
{
    // ---- Cargo -----------------------------------------------------------------------------------------

    private static void CargoCrates(Mason m, Rng rng, int form)
    {
        uint Board() => Times(Choose(rng, [Rgb(1, 0.92f, 0.78f), Rgb(0.90f, 0.86f, 0.80f), Rgb(0.88f, 0.74f, 0.58f), Rgb(0.98f, 0.94f, 0.88f)]), Draw(rng, 0.86f, 1));
        uint a = Board(), b = Board(), c = Board(), d = Board();
        switch (form)
        {
            case 0:
                // A heap of them, put down in a hurry.
                CampCrate(m, a, -0.72f, 0, -0.28f, 1.1f, 0.78f, 0.86f, 0.05f);
                CampCrate(m, b, 0.52f, 0, -0.32f, 0.95f, 0.66f, 0.8f, -0.09f);
                CampCrate(m, c, -0.18f, 0.785f, -0.34f, 0.78f, 0.56f, 0.62f, 0.28f);
                if (!m.Far) CampCrate(m, d, 0.72f, 0, 0.55f, 0.62f, 0.45f, 0.5f, 0.45f, false);
                if (m.Near) CampFullSack(m, Sacking(rng), -0.62f, 0, 0.62f, 0.22f, 0.58f, false, White);
                break;
            case 1:
                // A merchant's own things: chest, long box, bale and jar.
                CampChest(m, Rgb(0.76f, 0.52f, 0.38f), -0.75f, 0, 0.1f, 1.15f, 0.72f, 0.66f, 0.08f);
                CampCrate(m, a, 0.55f, 0, -0.42f, 1.55f, 0.46f, 0.62f, -0.04f);
                CampSack(m, KitMaterial.Cloth, Times(Dye(rng), 0.9f), new(0.42f, 0.465f, -0.42f), 1.05f, 0.42f, 0.34f, QuarterTurn - 0.06f, 0.7f, 0.7f, 3);
                CampJar(m, 0.55f, 0.36f, 0.21f, 0.62f, Rgb(0.86f, 0.58f, 0.42f));
                CampJar(m, 1.05f, 0.48f, 0.18f, 0.54f, Rgb(0.78f, 0.60f, 0.44f));
                break;
            case 2:
            {
                // Under a tarpaulin, roped down, one corner thrown back.
                if (!m.Far) CampCrate(m, a, 0.78f, 0, 0.12f, 0.92f, 0.72f, 0.82f, 0);
                if (!m.Far) CampCrate(m, b, 0.80f, 0.725f, 0.08f, 0.66f, 0.46f, 0.58f, 0.16f);
                float Height(float x, float z)
                {
                    float top = x < -0.62f ? 0.86f : x < 0.12f ? 1.24f : 0.84f;
                    bool on = x is > -1.22f and < 0.34f && MathF.Abs(z) < 0.52f;
                    return on ? top + 0.02f * MathF.Sin(x * 9 + z * 7) : MathF.Abs(z) > 0.7f || x < -1.35f || x > 0.5f ? 0.0f + (m.Near ? 0.03f * (1 + MathF.Sin(x * 13 + z * 5)) : 0) : top * 0.72f;
                }
                CampTarp(m, KitMaterial.Canvas, Rgb(0.74f, 0.68f, 0.54f), -1.45f, m.Far ? 1.2f : 0.56f, -0.86f, 0.86f, m.Pick(9, 5, 2), m.Pick(7, 4, 3), Height);
                if (m.Near)
                    foreach (float x in (ReadOnlySpan<float>)[-0.95f, -0.25f])
                    {
                        float h = Height(x, 0) + 0.05f;
                        CampRope(m, new(x, h, 0.50f), new(x, h, -0.50f), 0, 0.013f);
                        CampRope(m, new(x, h, 0.50f), new(x, 0.02f, 0.93f), 0, 0.013f);
                        CampRope(m, new(x, h, -0.50f), new(x, 0.02f, -0.93f), 0, 0.013f);
                    }
                break;
            }
            case 3:
                // Opened for the customs man.
                CampCrate(m, a, -0.62f, 0, -0.1f, 1.25f, 0.66f, 0.95f, 0.04f, false);
                if (m.Near)
                {
                    // Its lid leans against it, and what it holds looks out of the straw.
                    using (m.Within(Matrix4x4.CreateRotationX(-0.32f) * Matrix4x4.CreateRotationY(0.04f) * Matrix4x4.CreateTranslation(-0.60f, 0, 0.64f)))
                        m.Box(KitMaterial.Planks, a, new(-0.62f, 0, -0.02f), new(0.62f, 0.84f, 0.02f), Sides.None, Vector3.UnitX);
                    for (int i = 0; i < 3; i++) m.Lathe(KitMaterial.Plaster, i == 1 ? Rgb(0.62f, 0.72f, 0.58f) : Rgb(0.92f, 0.64f, 0.46f), -1.0f + 0.38f * i, -0.16f + 0.05f * (i % 2), 8, [new(0.11f, 0.55f), new(0.14f, 0.66f), new(0.06f, 0.76f), new(0.075f, 0.82f), new(0.01f, 0.80f)]);
                }
                CampCrate(m, b, 0.72f, 0, -0.36f, 0.98f, 0.82f, 0.86f, -0.06f);
                CampCrate(m, c, 0.66f, 0.825f, -0.40f, 0.66f, 0.42f, 0.56f, 0.22f);
                if (!m.Far) CampBasket(m, Rgb(0.92f, 0.80f, 0.62f), 0.72f, 0, 0.55f, 0.27f, 0.34f, KitMaterial.Plaster, Rgb(0.78f, 0.22f, 0.14f), 8);
                break;
            default:
                // Stacked high by somebody tidy.
                for (int i = 0; i < 3; i++) if (i < 2 || !m.Far) CampCrate(m, i % 2 == 0 ? a : b, -0.92f + 0.92f * i, 0, -0.22f, 0.88f, 0.66f, 0.92f, 0.02f * (i - 1));
                CampCrate(m, c, -0.62f, 0.665f, -0.24f, 0.90f, 0.62f, 0.84f, 0.05f);
                if (!m.Far) CampCrate(m, d, 0.48f, 0.665f, -0.22f, 0.84f, 0.50f, 0.78f, -0.07f);
                if (m.Near) CampRopeCoil(m, 0.42f, 1.165f, -0.2f, 0.21f);
                if (!m.Far) CampCask(m, Rgb(0.86f, 0.68f, 0.50f), 0.98f, 0, 0.62f, 0.23f, 0.52f, false);
                break;
        }
    }

    /// <summary>An earthen jar for oil or wine, stoppered.</summary>
    private static void CampJar(Mason m, float x, float z, float r, float h, uint clay, float y = 0)
    {
        if (m.Far) return;
        int sides = m.Pick(11, 6, 4);
        m.Lathe(KitMaterial.Plaster, clay, x, z, sides, m.Near
            ? [new(r * 0.55f, y), new(r * 0.92f, y + h * 0.28f), new(r, y + h * 0.52f), new(r * 0.78f, y + h * 0.76f), new(r * 0.36f, y + h * 0.88f), new(r * 0.48f, y + h * 0.98f), new(r * 0.34f, y + h), new(0.01f, y + h * 0.985f)]
            : [new(r * 0.6f, y), new(r, y + h * 0.5f), new(r * 0.36f, y + h * 0.9f), new(0.01f, y + h)]);
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            CampTube(m, KitMaterial.Plaster, clay, [new(x + s * r * 0.40f, y + h * 0.93f, z), new(x + s * r * 0.85f, y + h * 0.90f, z), new(x + s * r * 0.84f, y + h * 0.70f, z)], [0.016f], 4, Cut.Open);
    }

    /// <summary>A rope lying coiled: three turns on top of one another.</summary>
    private static void CampRopeCoil(Mason m, float x, float y, float z, float r)
    {
        const float t = 0.024f;
        for (int k = 0; k < 3; k++)
        {
            float o = r - 0.012f * k, at = y + k * 1.7f * t;
            m.Lathe(KitMaterial.Rope, Times(White, 0.9f + 0.05f * k), x + 0.008f * k, z, 10, [new(o - t, at), new(o, at + t), new(o - t, at + 2 * t), new(o - 2 * t, at + t), new(o - t, at)]);
        }
    }

    private static void Barrels(Mason m, Rng rng, int form)
    {
        uint Stave() => Times(Choose(rng, [Rgb(0.90f, 0.72f, 0.54f), Rgb(0.80f, 0.64f, 0.50f), Rgb(0.95f, 0.88f, 0.78f), Rgb(0.74f, 0.54f, 0.40f)]), Draw(rng, 0.88f, 1));
        uint a = Stave(), b = Stave(), c = Stave(), d = Stave();
        // Lying down with the head to the front.
        IDisposable Lying(float x, float y, float z, float turn = 0) => m.Within(Matrix4x4.CreateRotationZ(0.3f) * Matrix4x4.CreateRotationX(QuarterTurn) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(x, y, z));
        switch (form)
        {
            case 0:
                CampCask(m, a, -0.72f, 0, -0.25f, 0.36f, 0.92f);
                CampCask(m, b, 0.06f, 0, -0.38f, 0.35f, 0.90f);
                if (!m.Far) CampCask(m, c, 0.80f, 0, -0.12f, 0.33f, 0.84f, true, false, Rgb(0.09f, 0.12f, 0.13f));
                if (m.Near) CampCask(m, d, -0.20f, 0, 0.50f, 0.22f, 0.48f, false);
                break;
            case 1:
            {
                // A pyramid of them on two beams, wedged.
                const float r = 0.33f, len = 0.86f, y0 = 0.1f;
                foreach (float z in (ReadOnlySpan<float>)[-0.27f, 0.27f]) if (!m.Far) m.Box(KitMaterial.Timber, Rgb(0.7f, 0.62f, 0.54f), new(-1.35f, 0, z - 0.06f), new(1.35f, y0, z + 0.06f), Sides.Bottom, Vector3.UnitX);
                if (m.Far)
                {
                    // Three below and two above, seen as one body with rounded shoulders.
                    Vector3[] face = [new(-1.02f, 0, 0.42f), new(1.02f, 0, 0.42f), new(1.0f, 0.62f, 0.42f), new(0.52f, 1.3f, 0.42f), new(-0.52f, 1.3f, 0.42f), new(-1.0f, 0.62f, 0.42f)];
                    m.Poly(KitMaterial.Planks, Times(a, 0.8f), face);
                    m.Poly(KitMaterial.Planks, Times(a, 0.8f), face.Select(p => p with { Z = -0.42f }).Reverse().ToArray());
                    for (int i = 1; i < 6; i++) { Vector3 p = face[i], q = face[(i + 1) % 6]; Vector3 back = new(0, 0, -0.84f); m.Quad(KitMaterial.Planks, i % 2 == 0 ? a : b, p, p + back, q + back, q, Vector3.UnitZ); }
                    break;
                }
                for (int i = 0; i < 5; i++)
                {
                    float x = i < 3 ? (i - 1) * 2.04f * r : (i - 3.5f) * 2.04f * r, y = y0 + r + (i < 3 ? 0 : 1.73f * r);
                    using (Lying(x, y, -len / 2 + 0.015f * (i % 3)))
                        CampCask(m, (i % 4) switch { 0 => a, 1 => b, 2 => c, _ => d }, 0, 0, 0, r, len, false, true);
                }
                break;
            }
            case 2:
                // Two tuns for the wine trade, a keg and a jug on one of them.
                CampCask(m, a, -0.62f, 0, -0.2f, 0.52f, 1.22f);
                CampCask(m, b, 0.55f, 0, -0.26f, 0.46f, 1.10f);
                if (m.Near) CampCask(m, c, 0.12f, 0, 0.55f, 0.24f, 0.50f, false);
                if (m.Near) CampJar(m, 0.60f, -0.18f, 0.11f, 0.32f, Rgb(0.80f, 0.55f, 0.40f), 1.075f);
                break;
            case 3:
            {
                // One tapped on a stand, two waiting.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    if (m.Far) break;
                    m.Beam(KitMaterial.Timber, Rgb(0.8f, 0.7f, 0.6f), new(-0.62f - 0.34f, -0.02f, s * 0.26f), new(-0.62f + 0.24f, 0.62f, s * 0.26f), 0.08f, 0.09f);
                    m.Beam(KitMaterial.Timber, Rgb(0.8f, 0.7f, 0.6f), new(-0.62f + 0.34f, -0.02f, s * 0.262f), new(-0.62f - 0.24f, 0.62f, s * 0.262f), 0.075f, 0.09f);
                }
                using (Lying(-0.62f, 0.70f, -0.48f)) CampCask(m, a, 0, 0, 0, 0.34f, 0.92f, true, true);
                if (m.Near)
                {
                    CampTube(m, KitMaterial.Timber, Sapwood, [new(-0.62f, 0.50f, 0.42f), new(-0.62f, 0.49f, 0.56f)], [0.022f, 0.018f], 5);
                    CampPot(m, KitMaterial.Planks, Rgb(0.86f, 0.70f, 0.54f), new(-0.62f, 0, 0.58f), 0.16f, 0.26f, Rgb(0.32f, 0.08f, 0.09f), false);
                }
                CampCask(m, b, 0.50f, 0, -0.34f, 0.34f, 0.88f, false);
                if (!m.Far) CampCask(m, c, 1.05f, 0, 0.28f, 0.31f, 0.82f, false, false, Rgb(0.60f, 0.62f, 0.62f));
                break;
            }
            default:
                // Kegs of herring, two layers, and one that rolled away.
                for (int i = 0; i < m.Pick(3, 3, 1); i++) CampCask(m, i % 2 == 0 ? a : b, -0.98f + 0.56f * i, 0, -0.28f + 0.04f * (i % 2), 0.265f, 0.62f, false);
                if (!m.Far) CampCask(m, c, -0.70f, 0.62f, -0.27f, 0.255f, 0.60f, false);
                if (m.Near)
                {
                    using (m.Within(Matrix4x4.CreateRotationZ(0.2f) * Matrix4x4.CreateRotationX(QuarterTurn) * Matrix4x4.CreateRotationY(0.9f) * Matrix4x4.CreateTranslation(0.66f, 0.255f, 0.05f)))
                        CampCask(m, d, 0, 0, 0, 0.262f, 0.62f, false, true);
                    CampStone(m, Rgb(0.6f, 0.58f, 0.55f), 0.66f, 0.40f, 0.07f);
                }
                else CampCask(m, d, 0.85f, 0, 0.1f, 0.265f, 0.6f, false);
                break;
        }
    }

    private static void Sacks(Mason m, Rng rng, int form)
    {
        uint a = Sacking(rng), b = Sacking(rng), c = Sacking(rng), grain = Rgb(1.0f, 0.86f, 0.58f), flour = Rgb(1, 0.97f, 0.9f);
        uint Pick(int i) => (i % 3) switch { 0 => a, 1 => b, _ => c };
        switch (form)
        {
            case 0:
            {
                // Dropped in a heap: three below, two across them, one on top.
                if (m.Far) { CampSack(m, KitMaterial.Canvas, a, new(0, 0, -0.1f), 1.5f, 2.3f, 0.40f, 0); CampSack(m, KitMaterial.Canvas, b, new(0, 0.38f, -0.1f), 1.0f, 1.2f, 0.42f, 0); break; }
                for (int i = 0; i < 3; i++) CampSack(m, KitMaterial.Canvas, Pick(i), new(-0.82f + 0.80f * i, 0, -0.1f), 1.02f, 0.72f, 0.40f, 0.12f * (i - 1) + 0.06f);
                for (int i = 0; i < 2; i++) CampSack(m, KitMaterial.Canvas, Pick(i + 1), new(-0.40f + 0.78f * i, 0.33f, -0.14f), 1.0f, 0.70f, 0.38f, 0.25f - 0.4f * i);
                CampSack(m, KitMaterial.Canvas, c, new(0.02f, 0.65f, -0.15f), 0.98f, 0.66f, 0.36f, QuarterTurn + 0.2f);
                if (m.Near) CampFullSack(m, b, 1.12f, 0, 0.62f, 0.25f, 0.66f, false, White);
                break;
            }
            case 1:
                // Standing open for the buyer to put a hand in.
                CampFullSack(m, a, -0.95f, 0, 0.18f, 0.33f, 0.80f, true, grain);
                CampFullSack(m, b, -0.18f, 0, 0.28f, 0.32f, 0.72f, true, Rgb(0.78f, 0.86f, 0.52f));
                if (!m.Far) CampFullSack(m, c, 0.55f, 0, 0.16f, 0.33f, 0.78f, true, flour);
                CampFullSack(m, b, -0.60f, 0, -0.50f, 0.34f, 1.02f, false, White);
                if (!m.Far) CampFullSack(m, a, 0.18f, 0, -0.52f, 0.33f, 0.98f, false, White);
                if (m.Near) CampSack(m, KitMaterial.Canvas, c, new(1.02f, 0, -0.35f), 0.95f, 0.6f, 0.36f, 0.35f);
                break;
            case 2:
            {
                // Laid like bricks on boards, out of the wet.
                uint board = Rgb(0.85f, 0.78f, 0.70f);
                if (m.Near) foreach (float x in (ReadOnlySpan<float>)[-0.95f, 0, 0.95f]) m.Box(KitMaterial.Timber, board, new(x - 0.06f, 0, -0.62f), new(x + 0.06f, 0.1f, 0.62f), Sides.Bottom, Vector3.UnitZ);
                m.Box(KitMaterial.Planks, board, new(-1.22f, m.Near ? 0.1f : 0, -0.66f), new(1.22f, 0.135f, 0.66f), m.Near ? Sides.None : Sides.Bottom, Vector3.UnitX);
                if (m.Far) { CampSack(m, KitMaterial.Canvas, a, new(0, 0.13f, 0), 2.2f, 1.2f, 0.72f, QuarterTurn, 0.6f); break; }
                for (int layer = 0; layer < m.Pick(3, 2, 1); layer++)
                    for (int i = 0; i < (layer == 2 ? 2 : 3); i++)
                    {
                        float high = m.Near ? 0.27f : 0.38f, y = 0.13f + layer * high * 0.88f;
                        CampSack(m, KitMaterial.Canvas, Pick(i + layer), new((i - (layer == 2 ? 0.5f : 1)) * 0.76f + (layer % 2) * 0.05f, y, 0.02f * (i - 1)), 1.18f, 0.76f, high, 0.04f * (i - 1) + (layer % 2) * 0.05f, 0.7f, 0.5f, 0, White, m.Pick(8, 5, 4));
                    }
                break;
            }
            case 3:
            {
                // A sledge of flour with a blanket half over it.
                uint oak = Rgb(0.80f, 0.68f, 0.56f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    if (m.Near) CampTube(m, KitMaterial.Timber, oak, [new(-1.25f, 0.045f, s * 0.42f), new(0.95f, 0.045f, s * 0.42f), new(1.28f, 0.16f, s * 0.42f), new(1.40f, 0.36f, s * 0.42f)], [0.05f, 0.05f, 0.045f, 0.04f], 5);
                    else if (!m.Far) m.Box(KitMaterial.Timber, oak, new(-1.25f, 0, s * 0.42f - 0.05f), new(1.25f, 0.11f, s * 0.42f + 0.05f), Sides.Bottom, Vector3.UnitX);
                m.Box(KitMaterial.Planks, oak, new(-1.2f, m.Far ? 0 : 0.10f, -0.56f), new(1.05f, 0.15f, 0.56f), m.Far ? Sides.Bottom : Sides.None, Vector3.UnitZ);
                for (int i = 0; i < m.Pick(3, 3, 1); i++) CampSack(m, KitMaterial.Canvas, i == 1 ? flour : Pick(i), new(m.Far ? 0 : -0.82f + 0.70f * i, 0.145f, 0), 1.02f, m.Far ? 2.0f : 0.66f, 0.40f, 0.05f * (i - 1));
                if (!m.Far) CampSack(m, KitMaterial.Canvas, b, new(-0.45f, 0.48f, 0.0f), 1.0f, 0.64f, 0.36f, 0.12f);
                if (m.Near) CampFullSack(m, flour, 0.62f, 0.50f, 0.0f, 0.25f, 0.58f, false, White);
                if (m.Near) CampRope(m, new(1.40f, 0.34f, -0.42f), new(1.40f, 0.34f, 0.42f), 0.06f, 0.016f);
                break;
            }
            default:
                // Two rows leaning on each other, a scoop's worth spilt.
                for (int i = 0; i < m.Pick(4, 3, 2); i++) CampFullSack(m, Pick(i), -1.05f + (m.Near ? 0.62f : m.Middle ? 0.9f : 1.5f) * i, 0, -0.32f, 0.31f, 0.92f - 0.05f * (i % 2), false, White);
                if (!m.Far) CampSack(m, KitMaterial.Canvas, b, new(-0.60f, 0, 0.42f), 1.0f, 0.62f, 0.38f, QuarterTurn - 0.15f);
                if (m.Near)
                {
                    CampFullSack(m, a, 0.60f, 0, 0.38f, 0.27f, 0.56f, true, grain);
                    CampHeap(m, KitMaterial.Plaster, grain, 1.02f, 0.62f, 0.30f, 0.24f, 0.06f, 0.2f, 0, 8);
                }
                break;
        }
    }

    // ---- Timber and wool ------------------------------------------------------------------------------

    /// <summary>Timber on 6 x 2 m, lying along x: trunks, sawn boards, squared beams, firewood, or a saw pit's trestles.</summary>
    private static void TimberStack(Mason m, Rng rng, int form)
    {
        uint bark = Times(Choose(rng, [Rgb(0.70f, 0.60f, 0.50f), Rgb(0.82f, 0.74f, 0.66f), Rgb(0.60f, 0.50f, 0.42f)]), Draw(rng, 0.9f, 1)), sawn = Rgb(1, 0.90f, 0.74f);
        float Off(float by) => m.Near ? (float)m.Trim.Range(-by, by) : 0;
        switch (form)
        {
            case 0:
            {
                // Trunks between stakes.
                if (m.Far)
                {
                    // One body, sloping in towards the top.
                    Vector2[] line = [new(-0.80f, 0), new(-0.86f, 0.3f), new(-0.30f, 1.24f), new(0.30f, 1.24f), new(0.86f, 0.3f), new(0.80f, 0)];
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                        m.Poly(KitMaterial.Plaster, Times(Sapwood, 0.75f), (e < 0 ? line.Reverse() : line).Reverse().Select(p => new Vector3(e * 2.72f, p.Y, -p.X)).ToArray());
                    for (int i = 0; i < 5; i++)
                        m.Quad(KitMaterial.Timber, Times(bark, i % 2 == 0 ? 0.9f : 1), new(2.72f, line[i].Y, line[i].X), new(-2.72f, line[i].Y, line[i].X), new(-2.72f, line[i + 1].Y, line[i + 1].X), new(2.72f, line[i + 1].Y, line[i + 1].X), Vector3.UnitX);
                    break;
                }
                int rows = m.Pick(4, 3, 2), foot = m.Pick(5, 3, 2);
                float r = m.Near ? 0.175f : 0.26f;
                for (int row = 0; row < rows; row++)
                    for (int i = 0; i < foot - row; i++)
                    {
                        float z = (i - (foot - row - 1) / 2f) * 2.03f * r, y = r + row * 1.73f * r, cut = 0.12f * MathF.Sin(i * 2.1f + row * 4.3f);
                        float thick = r * (1 + Off(0.06f) - 0.03f);
                        CampLog(m, Times(bark, 0.86f + 0.14f * MathF.Abs(MathF.Sin(i * 3.7f + row))), new(-2.7f + cut, y - (row == 0 ? r - thick : 0), z), new(2.7f + cut + Off(0.1f), y - (row == 0 ? r - thick * 0.92f : 0), z), thick, thick * 0.92f, m.Pick(8, 5, 4));
                    }
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, bark, new(s * 1.7f, 0, t * 0.96f), new(s * 1.7f, 1.05f, t * 0.98f), 0.045f, 0.04f, m.Pick(6, 3, 3), Sapwood);
                break;
            }
            case 1:
            {
                // Sawn boards drying, laths between the layers so that the wind gets in.
                int layers = m.Pick(7, 4, 1), wide = m.Pick(3, 1, 1);
                float gap = 0.13f, thick = m.Near ? 0.06f : 0.09f;
                if (m.Far) { m.Box(KitMaterial.Planks, sawn, new(-2.75f, 0, -0.8f), new(2.75f, 1.05f, 0.8f), Sides.Bottom, Vector3.UnitX); break; }
                if (!m.Near) gap = 0.24f;
                foreach (float x in (ReadOnlySpan<float>)[-2.1f, 0, 2.1f]) m.Box(KitMaterial.Timber, bark, new(x - 0.09f, 0, -0.82f), new(x + 0.09f, 0.18f, 0.82f), Sides.Bottom, Vector3.UnitZ);
                for (int k = 0; k < layers; k++)
                {
                    float y = 0.18f + k * gap;
                    for (int i = 0; i < wide; i++)
                    {
                        float w = 1.6f / wide, z = -0.8f + (i + 0.5f) * w, end = Off(0.12f);
                        m.Box(KitMaterial.Planks, Times(sawn, 0.80f + 0.05f * ((i * 2 + k * 3) % 5)), new(-2.72f + end, y, z - w * 0.47f), new(2.72f + end, y + thick, z + w * 0.47f), Sides.None, Vector3.UnitX);
                    }
                    if (k + 1 < layers) foreach (float x in (ReadOnlySpan<float>)[-2.1f, 0, 2.1f]) m.Box(KitMaterial.Timber, Times(sawn, 0.7f), new(x - 0.03f, y + thick, -0.79f), new(x + 0.03f, y + gap, 0.79f), Sides.Bottom, Vector3.UnitZ);
                }
                break;
            }
            case 2:
            {
                // Squared beams for a roof, laid crosswise, an axe left in one.
                int n = m.Pick(5, 4, 1);
                if (m.Far) { m.Box(KitMaterial.Timber, sawn, new(-2.6f, 0, -0.75f), new(2.6f, 0.62f, 0.75f), Sides.Bottom, Vector3.UnitX); m.Box(KitMaterial.Timber, sawn, new(-2.3f, 0.62f, -0.4f), new(2.0f, 0.88f, 0.4f), Sides.Bottom, Vector3.UnitX); break; }
                foreach (float x in (ReadOnlySpan<float>)[-1.9f, 1.7f]) m.Box(KitMaterial.Timber, bark, new(x - 0.1f, 0, -0.85f), new(x + 0.1f, 0.16f, 0.85f), Sides.Bottom, Vector3.UnitZ);
                for (int layer = 0; layer < 3; layer++)
                {
                    int count = n - layer;
                    for (int i = 0; i < count; i++)
                    {
                        float s = 0.26f, w = 1.62f / n, z = (i - (count - 1) / 2f) * w, y = 0.16f + layer * (s + 0.004f), end = 0.16f * MathF.Sin(i * 3.3f + layer * 2);
                        m.Box(KitMaterial.Timber, Times(Rgb(1, 0.92f, 0.78f), 0.74f + 0.085f * ((i + layer * 2) % 4)), new(-2.6f + end, y, z - s / 2), new(2.45f + end + 0.1f * layer, y + s, z + s / 2), Sides.Left | Sides.Right | Sides.Bottom, Vector3.UnitX);
                        foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                        {
                            float x = e < 0 ? -2.6f + end : 2.45f + end + 0.1f * layer;
                            m.Quad(KitMaterial.Plaster, Times(Sapwood, 0.9f), new(x, y, z + e * s / 2), new(x, y, z - e * s / 2), new(x, y + s, z - e * s / 2), new(x, y + s, z + e * s / 2));
                        }
                    }
                }
                if (m.Near)
                {
                    float y = 0.16f + 3 * 0.264f;
                    CampTube(m, KitMaterial.Timber, Rgb(1, 0.85f, 0.66f), [new(0.5f, y + 0.42f, 0.1f), new(0.78f, y + 0.09f, 0.06f)], [0.018f, 0.021f], 5);
                    m.Both(KitMaterial.Iron, Steel, new(0.72f, y + 0.12f, 0.06f), new(0.68f, y - 0.01f, 0.06f), new(0.86f, y - 0.01f, 0.06f), new(0.82f, y + 0.13f, 0.06f));
                }
                break;
            }
            case 3:
            {
                // Firewood in a long pile: only the outer billets are more than their ends.
                float len = 5.3f, deep = 0.55f, high = 1.25f;
                float w2 = len / 2 - (m.Far ? 0.1f : 0.12f), h2 = high - (m.Far ? 0.1f : 0.16f), ahead = m.Far ? deep / 2 : deep / 2 - 0.05f;
                m.Box(KitMaterial.Timber, Times(bark, m.Far ? 0.9f : 0.55f), new(-w2, 0, -deep / 2), new(w2, h2, ahead), Sides.Bottom | Sides.Back | (m.Far ? Sides.Front : Sides.None), Vector3.UnitZ);
                // The far side shows the other ends, one board of them.
                m.Quad(KitMaterial.Plaster, Times(Sapwood, m.Far ? 0.75f : 0.6f), new(w2, 0, -deep / 2), new(-w2, 0, -deep / 2), new(-w2, h2, -deep / 2), new(w2, h2, -deep / 2));
                if (m.Far) { m.Quad(KitMaterial.Plaster, Times(Sapwood, 0.75f), new(-w2, 0, ahead), new(w2, 0, ahead), new(w2, h2, ahead), new(-w2, h2, ahead)); break; }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, bark, new(s * (len / 2 - 0.02f), 0, t * 0.16f), new(s * (len / 2 + 0.02f), high + 0.12f, t * 0.16f), 0.04f, 0.035f, m.Pick(5, 3, 3), Sapwood);
                int columns = m.Pick(17, 9, 1), lines = m.Pick(5, 3, 1);
                float step = (len - 0.2f) / columns, rise = (high - 0.06f) / lines;
                for (int i = 0; i < columns; i++)
                    for (int j = 0; j < lines; j++)
                    {
                        float x = -len / 2 + 0.1f + (i + 0.5f + (j % 2 == 0 ? 0 : 0.25f)) * step, y = (j + 0.5f) * rise, r = MathF.Min(step, rise) * (0.56f + Off(0.09f)), proud = deep / 2 + 0.05f + Off(0.035f);
                        int sides = m.Near ? 5 + (i * 7 + j * 3) % 2 : 4;
                        uint cut = Times(Sapwood, 0.72f + 0.05f * ((i * 5 + j * 3) % 6)), skin = Times(bark, 0.9f);
                        // Billets: a face each to the front. Those on top and at both ends of the pile are whole.
                        bool whole = j == lines - 1 || i == 0 || i == columns - 1;
                        var ring = new Vector3[sides];
                        float phase = i * 1.3f + j;
                        for (int k = 0; k < sides; k++) { var (sin, cos) = MathF.SinCos(phase + MathF.Tau * k / sides); ring[k] = new(x + cos * r, Math.Max(0, y + sin * r), proud); }
                        m.Poly(KitMaterial.Plaster, cut, ring);
                        if (!whole) continue;
                        m.Poly(KitMaterial.Plaster, Times(cut, 0.8f), ring.Reverse().Select(p => p with { Z = -proud }).ToArray());
                        for (int k = 0; k < sides; k++) { Vector3 p = ring[k], q = ring[(k + 1) % sides], back = new(0, 0, -2 * proud); m.Quad(KitMaterial.Timber, skin, p, p + back, q + back, q, Vector3.UnitZ); }
                    }
                break;
            }
            default:
            {
                // One trunk on trestles half squared, more waiting beside it.
                if (m.Far)
                {
                    m.Box(KitMaterial.Timber, Mix(bark, sawn, 0.4f), new(-2.75f, 0.78f, 0.23f), new(2.7f, 1.10f, 0.57f), Sides.None, Vector3.UnitX);
                    m.Box(KitMaterial.Timber, bark, new(-2.4f, 0, -0.93f), new(2.4f, 0.45f, 0.1f), Sides.Bottom, Vector3.UnitX);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, bark, new(s * 1.5f, 0, 0.6f), new(s * 1.5f, 0.95f, 0.4f), 0.06f, 0.05f);
                    break;
                }
                foreach (float x in (ReadOnlySpan<float>)[-1.5f, 1.3f])
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                        // Crossed below it, so that it lies in the fork.
                        CampPole(m, bark, new(x + 0.05f * s, 0, 0.40f + s * 0.42f), new(x + 0.05f * s, 1.12f, 0.40f - s * 0.34f), 0.05f, 0.045f, m.Pick(5, 3, 3), Sapwood);
                CampLog(m, bark, new(-2.75f, 0.94f, 0.40f), new(0.2f, 0.94f, 0.40f), 0.19f, 0.18f, m.Pick(10, 5, 4));
                m.Box(KitMaterial.Timber, sawn, new(0.2f, 0.80f, 0.26f), new(2.7f, 1.07f, 0.54f), Sides.None, Vector3.UnitX);
                for (int i = 0; i < m.Pick(3, 2, 1); i++) CampLog(m, Times(bark, 0.85f + 0.05f * i), new(-2.4f + 0.2f * i, 0.17f, -0.78f + 0.36f * i), new(2.5f - 0.15f * i, 0.17f, -0.78f + 0.36f * i), 0.17f, 0.16f, m.Pick(8, 5, 4));
                if (m.Near)
                {
                    CampLog(m, bark, new(-2.1f, 0.47f, -0.59f), new(2.3f, 0.47f, -0.59f), 0.16f, 0.15f, 8);
                    // Chips and dust below, a two-handed saw against the trestle.
                    for (int i = 0; i < 3; i++) CampHeap(m, KitMaterial.Straw, Rgb(1, 0.92f, 0.78f), 0.1f + 0.8f * i, 0.45f + 0.12f * (i % 2), 0.55f, 0.36f, 0.07f, 0.3f, 0, 8);
                    m.Both(KitMaterial.Iron, Steel, new(-0.95f, 0.12f, 0.74f), new(0.55f, 0.10f, 0.72f), new(0.55f, 0.24f, 0.69f), new(-0.95f, 0.24f, 0.71f));
                    foreach (float x in (ReadOnlySpan<float>)[-0.98f, 0.58f]) CampTube(m, KitMaterial.Timber, sawn, [new(x, 0.10f, 0.735f), new(x, 0.48f, 0.66f)], [0.017f], 4);
                }
                break;
            }
        }
    }

    /// <summary>Wool in its long sacks, roped: what half the ships in the harbour are here for.</summary>
    private static void WoolBales(Mason m, Rng rng, int form)
    {
        uint a = Times(Rgb(0.98f, 0.92f, 0.80f), Draw(rng, 0.92f, 1)), b = Times(Rgb(0.86f, 0.80f, 0.68f), Draw(rng, 0.92f, 1)), fleece = Rgb(0.98f, 0.95f, 0.88f), mark = Livery(form).Field;
        void Bale(uint cloth, float x, float y, float z, float length, float width, float height, float turn, int ropes = 3) => CampSack(m, KitMaterial.Canvas, cloth, new(x, y, z), length, width, height, turn, 0.55f, 0.72f, ropes, Rgb(0.86f, 0.74f, 0.58f), m.Pick(8, 6, 4));
        // Shorn wool lies in locks: one low mound and smaller ones all over it.
        void Fleece(float x, float z, float r, float y = 0)
        {
            CampHeap(m, KitMaterial.Cloth, fleece, x, z, r, r * 0.8f, r * 0.55f, 0.1f, y, m.Pick(9, 5, 4));
            if (!m.Near) return;
            for (int i = 0; i < 6; i++)
            {
                var (s, c) = MathF.SinCos(i * 1.257f + r * 9);
                float off = i == 5 ? 0.1f : 0.60f, size = r * (0.36f + 0.05f * (i % 3));
                CampHeap(m, KitMaterial.Cloth, Times(fleece, 0.93f + 0.035f * (i % 3)), x + s * r * off, z + c * r * 0.8f * off, size, size * 0.9f, size * 0.8f, 0.12f, y + (i == 5 ? r * 0.42f : r * 0.10f), 6);
            }
        }
        // The merchant's mark, painted on the end or the side.
        void Mark(float x, float y, float z, float s)
        {
            if (!m.Near) return;
            m.Both(KitMaterial.Canvas, mark, new(x - s, y, z), new(x, y - s, z), new(x + s, y, z), new(x, y + s, z));
        }
        switch (form)
        {
            case 0:
                Bale(a, -0.72f, 0, -0.12f, 1.55f, 0.74f, 0.66f, 0.04f);
                Bale(b, 0.10f, 0, -0.10f, 1.60f, 0.76f, 0.68f, -0.05f);
                if (!m.Far) Bale(a, 0.96f, 0, -0.14f, 1.50f, 0.72f, 0.64f, 0.06f);
                Bale(b, -0.28f, 0.62f, -0.14f, 1.52f, 0.74f, 0.62f, 0.10f);
                break;
            case 1:
                Bale(a, -0.05f, 0, -0.52f, 2.35f, 0.80f, 0.74f, QuarterTurn, 4);
                Bale(b, 0.0f, 0, 0.36f, 2.10f, 0.72f, 0.66f, QuarterTurn + 0.03f, 4);
                Bale(b, 0.1f, 0.66f, -0.20f, 1.95f, 0.74f, 0.62f, QuarterTurn - 0.04f, 4);
                Mark(0.55f, 0.34f, 0.742f, 0.13f);
                break;
            case 2:
                // Fleeces as they came off the sheep, each rolled up by itself, before they go into the sack.
                Bale(a, -0.80f, 0, -0.1f, 1.60f, 0.86f, 0.80f, 0.05f);
                Bale(b, 0.35f, 0, -0.45f, 1.55f, 0.74f, 0.66f, QuarterTurn - 0.08f);
                if (m.Far) Fleece(0.35f, 0.42f, 0.46f);
                else
                    foreach (var (x, y, z, turn, shade) in (ReadOnlySpan<(float, float, float, float, float)>)[(0.12f, 0, 0.42f, 0.2f, 1), (0.50f, 0, 0.40f, -0.15f, 0.93f), (0.90f, 0, 0.36f, 0.5f, 0.97f), (0.32f, 0.255f, 0.40f, 0.1f, 0.96f)])
                        CampSack(m, KitMaterial.Cloth, Times(fleece, shade), new(x, y, z), 0.46f, 0.36f, 0.28f, turn, 0.95f, 0.72f, m.Near && shade < 1 ? 1 : 0, Times(fleece, 0.8f), m.Pick(8, 5, 4));
                if (m.Near) { CampSack(m, KitMaterial.Canvas, a, new(0.35f, 0.62f, -0.45f), 0.9f, 0.62f, 0.34f, QuarterTurn + 0.2f, 0.7f, 0.5f); }
                break;
            case 3:
            {
                // Square packs in two layers on a pallet.
                uint board = Rgb(0.85f, 0.78f, 0.70f);
                m.Box(KitMaterial.Planks, board, new(-1.35f, 0, -0.72f), new(1.35f, 0.1f, 0.72f), Sides.Bottom, Vector3.UnitX);
                for (int i = 0; i < m.Pick(3, 3, 1); i++) Bale(i % 2 == 0 ? a : b, m.Far ? 0 : -0.88f + 0.88f * i, 0.095f, 0, 1.35f, m.Far ? 2.5f : 0.84f, 0.62f, 0, 2);
                if (!m.Far) for (int i = 0; i < 2; i++) Bale(i % 2 == 0 ? b : a, -0.45f + 0.88f * i, 0.69f, 0, 1.30f, 0.82f, 0.56f, 0.05f * (1 - 2 * i), 1);
                break;
            }
            default:
                // Standing sacks taller than a boy, sewn shut with ears, and a basket of combed wool.
                CampFullSack(m, a, -0.95f, 0, -0.1f, 0.46f, 1.45f, false, White);
                CampFullSack(m, b, 0.02f, 0, -0.28f, 0.45f, 1.32f, false, White);
                if (!m.Far) Bale(a, 0.98f, 0, -0.1f, 1.45f, 0.72f, 0.62f, 0.08f);
                if (!m.Far) CampBasket(m, Rgb(0.92f, 0.80f, 0.62f), 0.12f, 0, 0.62f, 0.30f, 0.36f, KitMaterial.Cloth, fleece, 5);
                if (m.Near) Fleece(0.98f, -0.05f, 0.30f, 0.58f);
                break;
        }
    }

    // ---- The fish rack --------------------------------------------------------------------------------

    /// <summary>Split fish drying in the wind, on poles, 5 m along x.</summary>
    private static void FishRack(Mason m, Rng rng, int form)
    {
        uint wood = Times(Rgb(0.95f, 0.93f, 0.90f), Draw(rng, 0.88f, 1)), cod = Rgb(0.86f, 0.80f, 0.70f), herring = Rgb(0.66f, 0.70f, 0.74f);

        // A cod by its tail, split down to the bone and without its head: two halves folded back from the spine,
        // bellied out and cut off broad at the shoulders, seen from both sides.
        void Fish(float x, float y, float z, float length, float width, uint skin, float shade, float turn)
        {
            var (s, c) = MathF.SinCos(turn);
            Vector3 across = new Vector3(c, 0, s) * (width / 2), fold = new Vector3(-s, 0, c) * (width * 0.22f), at = new(x, y, z), down = -Vector3.UnitY * length;
            Vector3 tail = at, neck = at + down * 0.94f;
            foreach (int e in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector3 belly = at + down * 0.42f + across * (0.72f * e) - fold * 0.7f, shoulder = at + down * 0.80f + across * e - fold, end = at + down + across * (0.74f * e) - fold * 0.7f;
                uint half = Times(skin, e < 0 ? shade : 0.9f * shade);
                Vector3[] side = m.Middle ? [tail, shoulder, neck] : skin == herring ? [tail, shoulder, end, neck] : [tail, belly, shoulder, end, neck];
                if (e > 0) side = side.Reverse().ToArray();
                m.Poly(KitMaterial.Plaster, half, side);
                m.Poly(KitMaterial.Plaster, Times(half, 0.8f), side.Reverse().ToArray());
            }
            if (!m.Near) return;
            Vector3 fin = across * 0.55f, up = Vector3.UnitY * length * 0.13f;
            m.Poly(KitMaterial.Plaster, Times(skin, 0.75f * shade), [tail - fin + up, tail, tail + fin + up]);
            m.Poly(KitMaterial.Plaster, Times(skin, 0.75f * shade), [tail + fin + up, tail, tail - fin + up]);
        }
        // A pole full of them. From farther off a row runs together into a fringe.
        void Row(float x0, float x1, float y, float z, int count, float length, uint skin)
        {
            if (!m.Far || form != 3) CampLog(m, wood, new(x0 - 0.12f, y, z), new(x1 + 0.12f, y, z), 0.027f, 0.023f, m.Pick(5, 3, 3));
            if (m.Far)
            {
                m.Both(KitMaterial.Plaster, Times(skin, 0.8f), new(x0, y - length * 0.8f, z), new(x1, y - length * 0.8f, z), new(x1, y - 0.02f, z), new(x0, y - 0.02f, z));
                return;
            }
            count = m.Pick(count, count / 2, 0);
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count, n = m.Near ? (float)m.Trim.Range(-1, 1) : 0;
                Fish(float.Lerp(x0, x1, t) + 0.02f * n, y - 0.02f, z + 0.03f * (i % 2 == 0 ? 1 : -1), length * (1 + 0.12f * n), length * (skin == herring ? 0.28f : 0.36f), skin, 0.84f + 0.08f * (i % 3), 0.5f * n + (i % 2 == 0 ? 0.25f : -0.25f));
            }
        }
        void Legs(float x, float half, float high, float cross)
        {
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(x + 0.035f * s, 0, s * half), new(x + 0.035f * s, high + 0.18f, -s * cross), 0.036f, 0.026f, m.Pick(5, 3, 3));
        }

        switch (form)
        {
            case 0:
                // A row of trestles, three poles high.
                foreach (float x in m.Far ? (ReadOnlySpan<float>)[-2.1f, 2.1f] : [-2.1f, 0, 2.1f]) Legs(x, 0.66f, 1.95f, 0.07f);
                Row(-2.1f, 2.1f, 1.92f, 0, 13, 0.52f, cod);
                if (!m.Far) { Row(-2.1f, 2.1f, 1.22f, 0.29f, 13, 0.48f, Times(cod, 0.95f)); Row(-2.1f, 2.1f, 1.24f, -0.29f, 11, 0.48f, cod); }
                break;
            case 1:
                // Two high posts and long bars for the big cod.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    CampPole(m, wood, new(s * 2.1f, 0, 0), new(s * 2.1f, 2.45f, 0), 0.055f, 0.042f);
                    if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(s * 2.1f, 0, t * 0.72f), new(s * 2.1f, 1.55f, t * 0.04f), 0.03f, 0.026f, 4);
                }
                Row(-2.1f, 2.1f, 2.30f, 0.045f, 12, 0.82f, cod);
                Row(-2.1f, 2.1f, 1.28f, 0.045f, 13, 0.70f, Times(cod, 0.93f));
                if (!m.Far) CampCask(m, Rgb(0.82f, 0.70f, 0.58f), -1.35f, 0, 0.5f, 0.27f, 0.62f, false, false, Rgb(0.75f, 0.76f, 0.76f));
                break;
            case 2:
                // A flat top of many thin poles, herring in four lines.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) CampPole(m, wood, new(s * 2.0f, 0, t * 0.62f), new(s * 2.0f, 1.92f, t * 0.60f), 0.045f, 0.036f, m.Pick(6, 3, 3));
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampLog(m, wood, new(s * 2.0f + 0.05f, 1.80f, -0.74f), new(s * 2.0f + 0.05f, 1.80f, 0.74f), 0.03f, 0.03f, m.Pick(5, 3, 3));
                for (int i = 0; i < m.Pick(4, 3, 1); i++) Row(-2.05f, 2.05f, 1.86f, m.Far ? 0 : -0.54f + (m.Near ? 0.36f : 0.54f) * i, 12, 0.36f, herring);
                if (m.Near) CampBasket(m, Rgb(0.90f, 0.78f, 0.60f), 0.8f, 0, 0.2f, 0.28f, 0.30f, KitMaterial.Plaster, Times(herring, 0.9f), 6);
                break;
            case 3:
            {
                // Fish at one end, a tanned sail hung out to dry at the other.
                foreach (float x in m.Far ? (ReadOnlySpan<float>)[-2.15f, 2.15f] : [-2.15f, 0.1f, 2.15f]) Legs(x, 0.55f, 1.85f, 0.06f);
                if (m.Far) CampLog(m, wood, new(-2.3f, 1.84f, 0), new(2.3f, 1.84f, 0), 0.03f, 0.03f, 3);
                Row(0.2f, 2.15f, m.Far ? 1.80f : 1.84f, 0, 7, 0.56f, cod);
                if (!m.Far) { CampLog(m, wood, new(-2.32f, 1.84f, 0), new(0.1f, 1.84f, 0), 0.028f, 0.026f, m.Pick(5, 3, 3)); Row(0.2f, 2.15f, 1.16f, 0.26f, 7, 0.46f, Times(cod, 0.95f)); }
                int n = m.Pick(7, 3, 1);
                foreach (int s in (ReadOnlySpan<int>)[1, -1])
                {
                    var p = new Vector3[n + 1, 3];
                    for (int i = 0; i <= n; i++)
                    {
                        float t = i / (float)n, x = s > 0 ? float.Lerp(-2.2f, 0.0f, t) : float.Lerp(0.0f, -2.2f, t), k = s > 0 ? i : n - i, low = 0.42f + (m.Near ? 0.16f * MathF.Sin(k * 1.9f) : 0);
                        p[i, 0] = new(x, low, s * (0.34f + (m.Near ? 0.05f * MathF.Sin(k * 2.7f) : 0)));
                        p[i, 1] = new(x, 1.15f, s * (0.19f + (m.Near ? 0.035f * MathF.Sin(k * 3.1f) : 0)));
                        p[i, 2] = new(x, 1.875f, s * 0.02f);
                    }
                    if (m.Far) { if (s > 0) m.Both(KitMaterial.Canvas, Rgb(0.74f, 0.42f, 0.27f), p[0, 0], p[1, 0], p[1, 2], p[0, 2]); }
                    else CampCloth(m, KitMaterial.Canvas, Rgb(0.78f, 0.44f, 0.28f), Rgb(0.52f, 0.29f, 0.19f), p);
                }
                break;
            }
            default:
                // A ridge of poles like a tent without its cloth.
                foreach (float x in m.Far ? (ReadOnlySpan<float>)[-2.0f, 2.0f] : [-2.0f, -0.67f, 0.67f, 2.0f]) Legs(x, 0.74f, 2.05f, 0.09f);
                if (!m.Far) CampLog(m, wood, new(-2.25f, 2.07f, 0), new(2.25f, 2.07f, 0), 0.03f, 0.026f, m.Pick(5, 3, 3));
                Row(-2.05f, 2.05f, 1.72f, m.Far ? 0 : 0.20f, 12, 0.44f, cod);
                if (!m.Far) { Row(-2.05f, 2.05f, 1.70f, -0.20f, 11, 0.44f, herring); Row(-2.05f, 2.05f, 1.02f, 0.44f, 12, 0.40f, herring); }
                break;
        }
    }

    // ---- Shame ----------------------------------------------------------------------------------------

    /// <summary>Where a town shows its wrongdoers, on a platform a step or two up: pillory, stocks, whipping post, cage.</summary>
    private static void Pillory(Mason m, Rng rng, int form)
    {
        uint wood = Times(Choose(rng, [Rgb(0.80f, 0.68f, 0.56f), Rgb(0.92f, 0.88f, 0.82f), Rgb(0.70f, 0.58f, 0.48f)]), Draw(rng, 0.9f, 1)), plank = Times(wood, 1.0f), dark = Times(wood, 0.8f);
        float deck = form switch { 1 => 0.22f, 2 => 0.62f, 3 => 0.40f, 4 => 0.50f, _ => 0.45f }, half = 1.0f, front = 0.72f;

        if (m.Far) { Outline(); return; }

        // Boards on a frame, or stone below them; the steps come up at the front.
        if (form == 2)
        {
            m.Lathe(KitMaterial.Rubble, Rgb(0.95f, 0.93f, 0.90f), 0, -0.1f, m.Pick(8, 8, 4), [new(1.12f, 0), new(1.05f, deck - 0.08f)], false, 0.5f);
            m.Lathe(KitMaterial.Planks, plank, 0, -0.1f, m.Pick(8, 8, 4), [new(1.05f, deck - 0.08f), new(1.16f, deck - 0.08f), new(1.16f, deck), new(0.01f, deck)], false, 0.5f);
        }
        else
        {
            m.Box(KitMaterial.Planks, plank, new(-half - 0.05f, deck - 0.05f, -1.05f), new(half + 0.05f, deck, front), m.Near ? Sides.None : Sides.Bottom, Vector3.UnitX);
            if (m.Near)
                for (int k = 0; k < 4; k++)
                {
                    Facade f = Facade.Around(k, -half, half, -1.0f, front - 0.05f);
                    float w = k % 2 == 0 ? half : (front + 0.95f) / 2;
                    m.Quad(KitMaterial.Planks, dark, f.At(-w, 0), f.At(w, 0), f.At(w, deck - 0.05f), f.At(-w, deck - 0.05f));
                }
            else m.Box(KitMaterial.Planks, dark, new(-half, 0, -1.0f), new(half, deck - 0.05f, front - 0.05f), Sides.Bottom | Sides.Top);
            if (m.Near)
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1]) foreach (float z in (ReadOnlySpan<float>)[-0.98f, front - 0.07f]) m.Block(KitMaterial.Timber, dark, sx * (half - 0.02f), 0, z, 0.13f, deck - 0.05f, 0.13f, Sides.Bottom | Sides.Top);
        }
        int steps = deck > 0.3f ? 2 : 1;
        if (!m.Far)
            for (int i = 0; i < steps; i++)
            {
                float z0 = form == 2 ? 0.82f : front + 0.05f, high = deck * (steps - i) / (steps + 1);
                m.Box(KitMaterial.Planks, plank, new(-0.42f, 0, i == 0 ? front - 0.1f : z0 + 0.22f * i), new(0.42f, high, z0 + 0.22f * (i + 1)), Sides.Bottom | Sides.Back, Vector3.UnitX);
            }

        switch (form)
        {
            case 0:
                Frame(0, -0.15f, 0, 1.0f, false);
                break;
            case 1:
            {
                // Stocks: sitting on a bench with the feet through the board.
                Board(new Facade(new(0, deck, 0.18f), Vector3.UnitX), 1.62f, 0.10f, 0.58f, 0.08f, [(-0.52f, 0.34f, 0.06f), (-0.24f, 0.34f, 0.06f), (0.24f, 0.34f, 0.06f), (0.52f, 0.34f, 0.06f)]);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, dark, s * 0.86f, deck, 0.14f, 0.14f, 0.74f, 0.16f);
                m.Box(KitMaterial.Planks, plank, new(-0.85f, deck + 0.38f, -0.72f), new(0.85f, deck + 0.44f, -0.40f), Sides.None, Vector3.UnitX);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far) m.Block(KitMaterial.Timber, dark, s * 0.68f, deck, -0.56f, 0.10f, 0.38f, 0.26f, Sides.Bottom | Sides.Top);
                if (m.Near)
                {
                    // Lock and hasp, and what was thrown.
                    m.Box(KitMaterial.Iron, Wrought, new(0.72f, deck + 0.26f, 0.185f), new(0.79f, deck + 0.42f, 0.215f), Sides.None);
                    foreach (var (x, z) in ((float, float)[])[(-0.5f, 0.45f), (0.2f, 0.5f), (0.62f, 0.38f)]) m.Lathe(KitMaterial.Plaster, x < 0 ? Rgb(0.62f, 0.72f, 0.36f) : Rgb(0.78f, 0.26f, 0.14f), x, z, 6, [new(0.026f, deck), new(0.05f, deck + 0.028f), new(0.043f, deck + 0.066f), new(0.01f, deck + 0.082f)]);
                }
                break;
            }
            case 2:
                // Two frames back to back on one post, under a little roof.
                m.Block(KitMaterial.Timber, wood, 0, deck, -0.1f, 0.2f, 2.35f, 0.2f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (m.At(0, 0, -0.1f, s > 0 ? 0 : MathF.PI))
                        if (!m.Far || s > 0) Board(new Facade(new(0, deck + 1.12f, 0.19f), Vector3.UnitX), 1.45f, 0, 0.42f, 0.07f, [(-0.46f, 0.21f, 0.062f), (0, 0.21f, 0.10f), (0.46f, 0.21f, 0.062f)]);
                using (m.At(0, 0, -0.1f)) m.Lathe(KitMaterial.Slate, Rgb(0.95f, 0.88f, 0.80f), 0, 0, m.Pick(8, 8, 4), [new(0.01f, deck + 2.10f), new(0.98f, deck + 2.05f), new(0.98f, deck + 2.11f), new(0.34f, deck + 2.52f), new(0.01f, deck + 3.02f)], false, 0.5f);
                if (m.Near) { m.Lathe(KitMaterial.Iron, Wrought, 0, -0.1f, 6, [new(0.03f, deck + 2.95f), new(0.05f, deck + 3.05f), new(0.012f, deck + 3.32f), new(0.01f, deck + 3.33f)]); for (int i = 0; i < 4; i++) { var (s, c) = MathF.SinCos(QuarterTurn * i + 0.785f); m.Beam(KitMaterial.Timber, dark, new(s * 0.08f, deck + 1.66f, c * 0.08f - 0.1f), new(s * 0.52f, deck + 2.09f, c * 0.52f - 0.1f), 0.07f, 0.08f, false); } }
                break;
            case 3:
            {
                // The whipping post: rings, chains, and a cap against the rain.
                m.Block(KitMaterial.Timber, wood, 0, deck, -0.2f, 0.26f, 2.05f, 0.26f, Sides.Bottom | Sides.Top);
                m.Taper(KitMaterial.Timber, dark, 0, deck + 2.05f, -0.2f, 0.36f, 0.36f, 0.02f, 0.02f, 0.24f, true, true);
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, dark, new(s * 0.62f, deck - 0.01f, -0.2f), new(s * 0.08f, deck + 0.66f, -0.2f), 0.1f, 0.1f, false);
                if (m.Near)
                {
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        CampRope(m, new(s * 0.135f, deck + 1.72f, -0.13f), new(s * 0.20f, deck + 1.12f, 0.0f), 0, 0.013f, KitMaterial.Iron, Wrought);
                        m.Lathe(KitMaterial.Iron, Wrought, s * 0.20f, 0.0f, 7, [new(0.055f, deck + 1.03f), new(0.068f, deck + 1.07f), new(0.055f, deck + 1.11f), new(0.045f, deck + 1.07f), new(0.055f, deck + 1.03f)]);
                    }
                    m.Box(KitMaterial.Iron, Wrought, new(-0.14f, deck + 1.66f, -0.34f), new(0.14f, deck + 1.75f, -0.06f), Sides.None);
                    m.Box(KitMaterial.Planks, Rgb(1, 0.9f, 0.72f), new(-0.27f, deck + 1.26f, -0.069f), new(0.27f, deck + 1.52f, -0.045f), Sides.None, Vector3.UnitX);
                }
                break;
            }
            default:
            {
                // A cage of oak bars, too low to stand in.
                float w = 0.62f, d = 0.55f, h = 1.38f, zc = -0.2f;
                m.Box(KitMaterial.Planks, dark, new(-w - 0.06f, deck + h, zc - d - 0.06f), new(w + 0.06f, deck + h + 0.09f, zc + d + 0.06f), Sides.None, Vector3.UnitX);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1]) foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, wood, sx * w, deck, zc + sz * d, m.Far ? 0.2f : 0.12f, h, m.Far ? 0.2f : 0.12f, Sides.Bottom | Sides.Top);
                if (m.Far) break;
                int bars = m.Pick(5, 3, 0);
                for (int k = 0; k < 4; k++)
                {
                    Facade f = Facade.Around(k, -w, w, zc - d, zc + d, deck);
                    float span = k % 2 == 0 ? w : d;
                    for (int i = 0; i < bars; i++) { float x = span * (2f * (i + 1) / (bars + 1) - 1); Vector3 a = f.At(x, 0), b = f.At(x, h); CampTube(m, m.Near ? KitMaterial.Iron : KitMaterial.Timber, m.Near ? Wrought : wood, [a, b], [m.Near ? 0.016f : 0.03f], m.Pick(4, 3, 3), Cut.Open); }
                    if (m.Near) { m.Beam(KitMaterial.Timber, wood, f.At(-span, h * 0.5f, 0.005f), f.At(span, h * 0.5f, 0.005f), 0.05f, 0.09f, false); }
                }
                if (m.Near) { m.Box(KitMaterial.Iron, Wrought, new(0.10f, deck + 0.62f, zc + d + 0.03f), new(0.24f, deck + 0.80f, zc + d + 0.065f), Sides.None); CampHeap(m, KitMaterial.Straw, White, 0, zc, 0.52f, 0.45f, 0.07f, 0.2f, deck, 8); }
                break;
            }
        }

        // From across the town: a stage, and against the sky what stands on it.
        void Outline()
        {
            if (form == 2) m.Lathe(KitMaterial.Planks, plank, 0, -0.1f, 4, [new(1.10f, 0), new(1.16f, deck), new(0.01f, deck)], false, 0.5f);
            else m.Box(KitMaterial.Planks, plank, new(-half - 0.05f, 0, -1.05f), new(half + 0.05f, deck, front), Sides.Bottom, Vector3.UnitX);
            void Plate(float w, float y0, float y1, float z) => m.Both(KitMaterial.Planks, plank, new(-w, y0, z), new(w, y0, z), new(w, y1, z), new(-w, y1, z), Vector3.UnitX);
            switch (form)
            {
                case 0:
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampTube(m, KitMaterial.Timber, wood, [new(s * 0.80f, deck, -0.15f), new(s * 0.80f, deck + 1.88f, -0.15f)], [0.11f], 3, Cut.Tip);
                    Plate(0.76f, deck + 1.12f, deck + 1.58f, -0.12f);
                    break;
                case 1:
                    m.Box(KitMaterial.Planks, wood, new(-0.92f, deck, 0.06f), new(0.92f, deck + 0.70f, 0.20f), Sides.Bottom, Vector3.UnitX);
                    m.Both(KitMaterial.Planks, dark, new(-0.85f, deck + 0.44f, -0.38f), new(0.85f, deck + 0.44f, -0.38f), new(0.85f, deck + 0.44f, -0.72f), new(-0.85f, deck + 0.44f, -0.72f));
                    break;
                case 2:
                    CampTube(m, KitMaterial.Timber, wood, [new(0, deck, -0.1f), new(0, deck + 2.12f, -0.1f)], [0.13f], 3, Cut.Open);
                    Plate(0.72f, deck + 1.12f, deck + 1.54f, 0.09f);
                    m.Lathe(KitMaterial.Slate, Rgb(0.95f, 0.88f, 0.80f), 0, -0.1f, 4, [new(0.01f, deck + 2.08f), new(1.05f, deck + 2.08f), new(0.01f, deck + 3.0f)], false, 0.5f);
                    break;
                case 3:
                    m.Block(KitMaterial.Timber, wood, 0, deck, -0.2f, 0.28f, 2.05f, 0.28f, Sides.Bottom | Sides.Top);
                    m.Lathe(KitMaterial.Timber, dark, 0, -0.2f, 4, [new(0.01f, deck + 2.05f), new(0.27f, deck + 2.05f), new(0.01f, deck + 2.3f)], false, 0.5f);
                    break;
                default:
                    m.Block(KitMaterial.Timber, Times(wood, 0.45f), 0, deck, -0.2f, 1.24f, 1.38f, 1.10f, Sides.Bottom | Sides.Top);
                    m.Block(KitMaterial.Planks, wood, 0, deck + 1.38f, -0.2f, 1.40f, 0.12f, 1.26f, Sides.None);
                    break;
            }
        }

        // Two posts and between them the board, in two halves, that shuts about neck and wrists.
        void Frame(float x, float z, float turn, float reach, bool _)
        {
            using (m.At(x, deck, z, turn))
            {
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Block(KitMaterial.Timber, wood, s * 0.80f, 0, 0, 0.15f, 1.78f, 0.15f, Sides.Bottom | Sides.Top);
                    m.Taper(KitMaterial.Timber, dark, s * 0.80f, 1.78f, 0, 0.19f, 0.19f, 0.02f, 0.02f, 0.13f, true, true);
                    if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, dark, new(s * 0.80f, -0.01f, t * 0.5f), new(s * 0.80f, 0.62f, t * 0.05f), 0.09f, 0.09f, false);
                }
                Board(new Facade(new(0, 1.12f, 0.04f), Vector3.UnitX), 1.46f, 0, 0.46f, 0.08f, [(-0.46f, 0.23f, 0.062f), (0, 0.23f, 0.10f), (0.46f, 0.23f, 0.062f)]);
                if (!m.Far) m.Beam(KitMaterial.Timber, dark, new(-0.73f, 0.32f, 0), new(0.73f, 0.32f, 0), 0.08f, 0.1f, false);
                if (!m.Near) return;
                m.Box(KitMaterial.Iron, Wrought, new(0.60f, 1.24f, 0.045f), new(0.67f, 1.46f, 0.07f), Sides.None);
                foreach (float at in (ReadOnlySpan<float>)[-0.70f, -0.24f, 0.24f]) m.Box(KitMaterial.Iron, Wrought, new(at - 0.02f, 1.27f, 0.045f), new(at + 0.02f, 1.43f, 0.058f), Sides.None);
            }
        }

        // A board on edge with round holes right through, and the line where its halves part.
        void Board(Facade f, float width, float foot, float height, float thick, (float X, float Y, float R)[] holes)
        {
            Facade g = new(f.At(0, 0), f.Right), rear = new(f.At(0, 0, -thick), -f.Right);
            if (!m.Near)
            {
                float w = width / 2;
                Vector3 P(float x, float y, float z) => f.At(x, foot + y, z);
                m.Quad(KitMaterial.Planks, plank, P(-w, 0, 0), P(w, 0, 0), P(w, height, 0), P(-w, height, 0), f.Right);
                m.Quad(KitMaterial.Planks, plank, P(w, 0, -thick), P(-w, 0, -thick), P(-w, height, -thick), P(w, height, -thick), f.Right);
                m.Quad(KitMaterial.Planks, plank, P(-w, height, 0), P(w, height, 0), P(w, height, -thick), P(-w, height, -thick), f.Right);
                m.Quad(KitMaterial.Planks, plank, P(-w, 0, -thick), P(w, 0, -thick), P(w, 0, 0), P(-w, 0, 0), f.Right);
                m.Quad(KitMaterial.Planks, plank, P(w, 0, 0), P(w, 0, -thick), P(w, height, -thick), P(w, height, 0));
                m.Quad(KitMaterial.Planks, plank, P(-w, 0, -thick), P(-w, 0, 0), P(-w, height, 0), P(-w, height, -thick));
                if (m.Middle)
                    foreach (var (x, y, r) in holes)
                    {
                        var ring = new Vector3[6];
                        for (int k = 0; k < 6; k++) { var (s, c) = MathF.SinCos(MathF.Tau * k / 6); ring[k] = f.At(x + c * r, y + s * r, 0.012f); }
                        m.Poly(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), ring);
                    }
                return;
            }
            Opening Hole(float x, float y, float r, float depth) => new(x, y - r, 2 * r, 2 * r, Head.Circle, Fill.Open) { Frame = 0, Depth = depth };
            Vector2[] shape = [new(-width / 2, foot), new(width / 2, foot), new(width / 2, foot + height), new(-width / 2, foot + height)];
            m.Wall(g, shape, holes.Select(h => Hole(h.X, h.Y, h.R, thick)).ToArray(), KitMaterial.Planks, plank, false);
            m.Wall(rear, shape, holes.Select(h => Hole(-h.X, h.Y, h.R, 0)).ToArray(), KitMaterial.Planks, Times(plank, 0.9f), false);
            float x1 = width / 2;
            m.Quad(KitMaterial.Planks, plank, f.At(-x1, foot + height), f.At(x1, foot + height), f.At(x1, foot + height, -thick), f.At(-x1, foot + height, -thick), f.Right);
            m.Quad(KitMaterial.Planks, plank, f.At(-x1, foot, -thick), f.At(x1, foot, -thick), f.At(x1, foot), f.At(-x1, foot), f.Right);
            m.Quad(KitMaterial.Planks, plank, f.At(x1, foot), f.At(x1, foot, -thick), f.At(x1, foot + height, -thick), f.At(x1, foot + height));
            m.Quad(KitMaterial.Planks, plank, f.At(-x1, foot, -thick), f.At(-x1, foot), f.At(-x1, foot + height), f.At(-x1, foot + height, -thick));
            // The joint: a dark line between one hole and the next.
            float from = -x1;
            foreach (var (x, y, r) in holes.Append((x1 + 0.001f, holes[0].Y, 0f)))
            {
                float to = x - r;
                if (to - from > 0.02f) m.Quad(KitMaterial.Iron, Rgb(0.25f, 0.22f, 0.2f), f.At(from, y - 0.006f, 0.004f), f.At(to, y - 0.006f, 0.004f), f.At(to, y + 0.006f, 0.004f), f.At(from, y + 0.006f, 0.004f));
                from = x + r;
            }
        }
    }

    // ---- Street furniture -----------------------------------------------------------------------------

    /// <summary>Somewhere to sit, its front to +z.</summary>
    private static void Bench(Mason m, Rng rng, int form)
    {
        uint wood = CampWood(rng), dark = Times(wood, 0.8f), stone = Rgb(0.74f, 0.72f, 0.67f);
        switch (form)
        {
            case 0:
                // A plank on two cut-out ends.
                m.Box(KitMaterial.Planks, wood, new(-1.05f, 0.42f, -0.19f), new(1.05f, 0.475f, 0.19f), Sides.None, Vector3.UnitX);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * 0.80f;
                    if (m.Near)
                        // Splayed feet: a triangle has been sawn out below.
                        foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                            using (m.At(x, 0, 0))
                            {
                                Vector2[] leg = t > 0 ? [new(0.05f, 0), new(0.19f, 0), new(0.15f, 0.42f), new(0, 0.42f), new(0, 0.16f)] : [new(-0.19f, 0), new(-0.05f, 0), new(0, 0.16f), new(0, 0.42f), new(-0.15f, 0.42f)];
                                // x of the drawing runs backwards along z on the right side.
                                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                                {
                                    var face = leg.Select(p => new Vector3(e * 0.028f, p.Y, p.X)).ToArray();
                                    m.Poly(KitMaterial.Planks, dark, e > 0 ? face.Reverse().ToArray() : face);
                                }
                                for (int i = 0; i < 5; i++)
                                {
                                    Vector2 p = leg[i], q = leg[(i + 1) % 5];
                                    if (p.Y + q.Y < 0.01f || p.Y + q.Y > 0.8f || p.X == 0 && q.X == 0) continue;
                                    m.Quad(KitMaterial.Planks, Times(dark, 0.9f), new(0.028f, p.Y, p.X), new(0.028f, q.Y, q.X), new(-0.028f, q.Y, q.X), new(-0.028f, p.Y, p.X));
                                }
                            }
                    else m.Box(KitMaterial.Planks, dark, new(x - 0.028f, 0, -0.17f), new(x + 0.028f, 0.42f, 0.17f), Sides.Bottom | Sides.Top);
                }
                if (!m.Far) m.Box(KitMaterial.Planks, dark, new(-0.77f, 0.26f, -0.02f), new(0.77f, 0.36f, 0.02f), Sides.Left | Sides.Right, Vector3.UnitX);
                break;
            case 1:
            {
                // Half a trunk, flat side up, on four pegs.
                int n = m.Pick(9, 4, 2);
                var skin = new Vector3[2, n + 1];
                for (int j = 0; j <= n; j++) { var (s, c) = MathF.SinCos(MathF.PI * j / n); for (int i = 0; i < 2; i++) skin[i, j] = new(i == 0 ? -1.02f : 1.06f, 0.47f - s * 0.17f, -c * (0.23f + (i == 0 ? 0.02f : 0))); }
                m.Sheet(KitMaterial.Timber, dark, skin);
                m.Quad(KitMaterial.Timber, Times(wood, 1.0f), skin[0, n], skin[1, n], skin[1, 0], skin[0, 0], Vector3.UnitX);
                foreach (int e in (ReadOnlySpan<int>)[0, 1])
                {
                    var end = new Vector3[n + 1];
                    for (int j = 0; j <= n; j++) end[j] = skin[e, e == 0 ? j : n - j];
                    m.Poly(KitMaterial.Plaster, Times(Sapwood, 0.85f), end);
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far || s == t) CampPole(m, dark, new(s * 0.86f, 0, t * 0.24f), new(s * 0.74f, 0.38f, t * 0.10f), 0.038f, 0.034f, m.Pick(6, 3, 3));
                break;
            }
            case 2:
            {
                // One slab of smooth stone, hollowed by those who sat there.
                m.Box(KitMaterial.Plaster, stone, new(-1.08f, 0.33f, -0.24f), new(1.08f, 0.46f, 0.24f), m.Near ? Sides.Top : Sides.None);
                if (m.Near)
                {
                    var top = new Vector3[7, 4];
                    for (int i = 0; i < 7; i++) for (int j = 0; j < 4; j++) { float u = i / 6f, v = j / 3f, dip = MathF.Pow(MathF.Sin(u * MathF.PI), 1) * MathF.Sin(v * MathF.PI); top[i, j] = new(-1.08f + 2.16f * u, 0.46f - 0.022f * dip, 0.24f - 0.48f * v); }
                    m.Sheet(KitMaterial.Plaster, stone, top);
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Taper(KitMaterial.Plaster, Times(stone, 0.9f), s * 0.74f, 0, 0, 0.30f, 0.40f, 0.24f, 0.32f, 0.33f, false);
                    if (m.Near) m.Box(KitMaterial.Plaster, stone, new(s * 0.74f - 0.17f, 0.26f, -0.20f), new(s * 0.74f + 0.17f, 0.33f, 0.20f), Sides.Top);
                }
                break;
            }
            case 3:
                // With a back, for before the inn.
                if (m.Far)
                {
                    m.Box(KitMaterial.Planks, wood, new(-1.05f, 0.40f, -0.20f), new(1.05f, 0.48f, 0.27f), Sides.None, Vector3.UnitX);
                    m.Both(KitMaterial.Planks, wood, new(-0.98f, 0.55f, -0.20f), new(0.98f, 0.55f, -0.20f), new(0.98f, 0.98f, -0.26f), new(-0.98f, 0.98f, -0.26f), Vector3.UnitX);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Both(KitMaterial.Planks, dark, new(s * 0.94f, 0, 0.24f), new(s * 0.94f, 0, -0.2f), new(s * 0.94f, 0.70f, -0.22f), new(s * 0.94f, 0.70f, 0.24f));
                    break;
                }
                m.Box(KitMaterial.Planks, wood, new(-1.05f, 0.42f, -0.18f), new(1.05f, 0.47f, 0.27f), Sides.None, Vector3.UnitX);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Beam(KitMaterial.Timber, dark, new(s * 0.94f, -0.01f, -0.16f), new(s * 0.94f, 0.98f, -0.27f), 0.08f, 0.07f);
                    if (m.Far) continue;
                    m.Block(KitMaterial.Timber, dark, s * 0.94f, 0, 0.20f, 0.08f, 0.70f, 0.07f);
                    m.Beam(KitMaterial.Timber, dark, new(s * 0.94f, 0.71f, -0.25f), new(s * 0.94f, 0.71f, 0.27f), 0.09f, 0.05f);
                }
                if (m.Far) m.Box(KitMaterial.Planks, wood, new(-0.95f, 0.55f, -0.25f), new(0.95f, 0.95f, -0.21f), Sides.None, Vector3.UnitX);
                else
                    for (int i = 0; i < 2; i++)
                    {
                        float y = 0.58f + 0.22f * i, z = -0.185f - 0.024f * i;
                        m.Box(KitMaterial.Planks, Times(wood, 0.95f), new(-0.98f, y, z - 0.015f), new(0.98f, y + 0.15f, z + 0.015f), Sides.None, Vector3.UnitX);
                    }
                break;
            default:
                // A board across two kegs.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (m.Far) m.Block(KitMaterial.Planks, dark, s * 0.72f, 0, 0, 0.33f, 0.445f, 0.33f, Sides.Bottom | Sides.Top); else CampCask(m, Rgb(0.84f, 0.66f, 0.50f), s * 0.72f, 0, 0, 0.205f, 0.44f, false);
                m.Box(KitMaterial.Planks, wood, new(-1.08f, 0.441f, -0.17f), new(1.06f, 0.495f, 0.18f), Sides.None, Vector3.UnitX);
                if (m.Near) { CampJar(m, 0.62f, -0.02f, 0.075f, 0.2f, Rgb(0.84f, 0.58f, 0.42f), 0.495f); m.Lathe(KitMaterial.Planks, dark, 0.42f, 0.03f, 7, [new(0.035f, 0.495f), new(0.042f, 0.58f), new(0.034f, 0.58f), new(0.01f, 0.57f)]); }
                break;
        }
    }

    /// <summary>
    /// A finger post where roads part. Its arms point every way, so whoever sets it up need not know which.
    /// </summary>
    private static void Signpost(Mason m, Rng rng, int form)
    {
        uint wood = CampWood(rng), dark = Times(wood, 0.78f), board = Times(Rgb(1, 0.92f, 0.78f), Draw(rng, 0.85f, 1));
        float tall = form switch { 0 => 2.9f, 1 => 2.5f, 2 => 3.2f, 3 => 2.7f, _ => 2.6f }, lean = form is 1 or 4 ? 0.09f : 0.03f, turn = Draw(rng, 0, 6);
        float thick = 0.075f;
        using (m.Within(Shear(lean, -lean * 0.5f)))
        {
            if (form is 1 or 4 || m.Far) CampPole(m, wood, new(0, 0, 0), new(0, tall, 0), 0.08f, 0.06f, m.Pick(8, 4, 3), Sapwood);
            else m.Block(KitMaterial.Timber, wood, 0, 0, 0, 2 * thick, tall, 2 * thick);

            int arms = m.Pick(form switch { 0 => 3, 1 => 2, 2 => 4, 3 => 3, _ => 3 }, 3, 2);
            if (form == 1) arms = 2;
            for (int i = 0; i < arms; i++)
            {
                float a = turn + i * (form == 1 ? 2.5f : 2.05f), y = tall - 0.42f - 0.27f * i, len = 0.92f - 0.07f * (i % 3), h = 0.105f;
                using (m.Within(Matrix4x4.CreateRotationZ(form is 1 or 4 ? (i % 2 == 0 ? 0.07f : -0.05f) : 0.0f) * Matrix4x4.CreateRotationY(a) * Matrix4x4.CreateTranslation(0, y, 0)))
                {
                    // A board with a pointed end, nailed to one side of the post.
                    float x0 = -0.2f, x1 = len - 0.17f, z = thick + 0.004f, d = 0.03f;
                    if (m.Far) { m.Both(KitMaterial.Planks, board, new(x0, -h, z), new(len - 0.06f, -h, z), new(len - 0.06f, h, z), new(x0, h, z), Vector3.UnitX); continue; }
                    Vector3[] face = [new(x0, -h, z + d), new(x1, -h, z + d), new(len, 0, z + d), new(x1, h, z + d), new(x0, h, z + d)];
                    m.Poly(KitMaterial.Planks, Times(board, 0.92f + 0.08f * (i % 2)), face, Vector3.UnitX);
                    m.Poly(KitMaterial.Planks, Times(board, 0.85f), face.Select(p => p with { Z = z }).Reverse().ToArray(), Vector3.UnitX);
                    for (int k = 0; k < 5; k++) { Vector3 p = face[k], q = face[(k + 1) % 5]; m.Quad(KitMaterial.Planks, Times(board, 0.75f), p with { Z = z }, q with { Z = z }, q, p, q - p); }
                    if (!m.Near) continue;
                    // Cut into the board and blackened: a stroke or two for those who cannot read.
                    for (int k = 0; k < 2 + i; k++) m.Quad(KitMaterial.Plaster, Rgb(0.20f, 0.16f, 0.13f), new(0.12f + 0.09f * k, -0.045f, z + d + 0.004f), new(0.145f + 0.09f * k, -0.045f, z + d + 0.004f), new(0.145f + 0.09f * k, 0.045f, z + d - 0.0005f), new(0.12f + 0.09f * k, 0.045f, z + d - 0.0005f));
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Box(KitMaterial.Iron, Wrought, new(-0.02f, s * 0.05f - 0.014f, z + d), new(0.008f, s * 0.05f + 0.014f, z + d + 0.012f), Sides.Back);
                }
            }
            switch (form)
            {
                case 0:
                    m.Taper(KitMaterial.Timber, dark, 0, tall, 0, 0.23f, 0.23f, 0.02f, 0.02f, 0.18f, true, true);
                    break;
                case 2:
                {
                    // A small roof against the rain, as over a wayside saint.
                    float y = tall - 0.04f, w = 0.27f, d = 0.22f;
                    Vector3 ridge = new(0, y + 0.30f, 0), along = Vector3.UnitZ * d;
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3 low = new(s * w, y, 0);
                        m.Quad(KitMaterial.Planks, dark, low + along * s, low - along * s, ridge - along * s, ridge + along * s, ridge - low);
                        m.Poly(KitMaterial.Planks, wood, [new(-s * w, y, s * d), new(s * w, y, s * d), new(0, y + 0.30f, s * d)]);
                    }
                    m.Quad(KitMaterial.Planks, dark, new(-w, y, -d), new(w, y, -d), new(w, y, d), new(-w, y, d));
                    break;
                }
                case 3:
                    // A cross on top, as at a pilgrims' road.
                    if (m.Far)
                    {
                        m.Both(KitMaterial.Timber, wood, new(-0.05f, tall - 0.2f, 0), new(0.05f, tall - 0.2f, 0), new(0.05f, tall + 0.52f, 0), new(-0.05f, tall + 0.52f, 0));
                        m.Both(KitMaterial.Timber, wood, new(-0.20f, tall + 0.24f, 0.01f), new(0.20f, tall + 0.24f, 0.01f), new(0.20f, tall + 0.35f, 0.01f), new(-0.20f, tall + 0.35f, 0.01f));
                        break;
                    }
                    m.Block(KitMaterial.Timber, wood, 0, tall, 0, 0.09f, 0.52f, 0.07f);
                    m.Box(KitMaterial.Timber, wood, new(-0.19f, tall + 0.25f, -0.034f), new(0.19f, tall + 0.34f, 0.034f), Sides.None, Vector3.UnitX);
                    break;
            }
        }
        // Stones wedge the foot.
        int stones = form is 2 or 3 ? 0 : m.Pick(6, 3, 0);
        for (int i = 0; i < stones; i++) { var (s, c) = MathF.SinCos(MathF.Tau * i / stones + form); CampStone(m, Times(Rgb(0.68f, 0.66f, 0.62f), 0.85f + 0.05f * (i % 4)), s * 0.23f, c * 0.23f, 0.14f); }
        if (form == 2) m.Taper(KitMaterial.Ashlar, White, 0, 0, 0, 0.62f, 0.62f, 0.46f, 0.46f, 0.3f);
        if (form == 3)
        {
            m.Taper(KitMaterial.Rubble, White, 0, 0, 0, 0.9f, 0.9f, 0.8f, 0.8f, 0.2f);
            if (!m.Far) m.Taper(KitMaterial.Ashlar, White, 0, 0.2f, 0, 0.56f, 0.56f, 0.42f, 0.42f, 0.2f);
        }
    }

    /// <summary>A cart for one man, 1.4 x 2.6 m, its handles to the back: empty, loaded, tipped, or on one wheel.</summary>
    private static void HandCart(Mason m, Rng rng, int form)
    {
        uint wood = CampWood(rng), frame = Times(wood, 0.8f);
        if (form == 4) { Barrow(); return; }
        const float r = 0.40f;
        float hub = 0.52f, axle = 0.18f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) CampWheel(m, wood, new(s * hub, r, axle), r, 8, 12);
        // Level on its prop; tipped forward onto its nose; or resting on its handles.
        float tilt = form switch { 0 => -0.30f, 3 => 0.26f, _ => 0 };
        const float half = 0.38f, z0 = -0.62f, z1 = 0.68f, floor = 0.13f;
        float side = form == 2 ? 0.16f : 0.26f;
        using (m.Within(Matrix4x4.CreateRotationX(tilt) * Matrix4x4.CreateTranslation(0, r, axle)))
        {
            if (m.Far) m.Box(KitMaterial.Planks, wood, new(-half, floor - 0.06f, z0), new(half, floor + side, z1), tilt == 0 ? Sides.Bottom : Sides.None, Vector3.UnitZ);
            else
            {
                m.Box(KitMaterial.Planks, wood, new(-half - 0.014f, floor - 0.03f, z0), new(half + 0.014f, floor, z1), Sides.None, Vector3.UnitZ);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Box(KitMaterial.Planks, wood, new(s * half - 0.014f, floor, z0), new(s * half + 0.014f, floor + side, z1), Sides.Bottom, Vector3.UnitZ);
                    if (m.Near) foreach (float z in (ReadOnlySpan<float>)[z0 + 0.1f, 0.03f, z1 - 0.1f]) m.Box(KitMaterial.Timber, frame, new(s * (half + 0.025f) - 0.012f, floor - 0.04f, z - 0.025f), new(s * (half + 0.025f) + 0.012f, floor + side + 0.05f, z + 0.025f), Sides.None);
                }
                foreach (float z in form == 0 ? (ReadOnlySpan<float>)[z1 - 0.014f] : [z0 + 0.014f, z1 - 0.014f]) m.Box(KitMaterial.Planks, wood, new(-half + 0.014f, floor, z - 0.014f), new(half - 0.014f, floor + side * 0.92f, z + 0.014f), Sides.Bottom | Sides.Left | Sides.Right, Vector3.UnitX);
                m.Beam(KitMaterial.Timber, frame, new(-hub + 0.06f, 0, 0), new(hub - 0.06f, 0, 0), 0.07f, 0.07f, !m.Near);
                if (m.Near) m.Box(KitMaterial.Timber, frame, new(-0.3f, 0.03f, -0.05f), new(0.3f, floor - 0.03f, 0.05f), Sides.Top | Sides.Bottom);
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                if (!m.Far) CampTube(m, KitMaterial.Timber, frame, m.Near ? [new(s * 0.27f, floor - 0.06f, z1 - 0.08f), new(s * 0.27f, floor - 0.05f, z0), new(s * 0.26f, floor + 0.10f, -1.40f)] : [new(s * 0.27f, floor - 0.06f, z1 - 0.08f), new(s * 0.26f, floor + 0.04f, -1.40f)], [0.032f, 0.03f, 0.021f], m.Pick(5, 3, 3), Cut.Both);
            if (m.Near) CampTube(m, KitMaterial.Timber, frame, [new(-0.30f, floor + 0.075f, -1.28f), new(0.30f, floor + 0.075f, -1.28f)], [0.018f], 4);
            switch (form)
            {
                case 1:
                    // To market.
                    if (m.Far) { CampHeap(m, KitMaterial.Canvas, Sacking(rng), 0, 0.03f, 0.37f, 0.62f, 0.36f, 0, floor + side); break; }
                    CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0.02f, floor, 0.32f), 0.72f, 0.46f, 0.34f, QuarterTurn);
                    if (!m.Far) CampSack(m, KitMaterial.Canvas, Sacking(rng), new(-0.01f, floor, -0.22f), 0.70f, 0.48f, 0.36f, QuarterTurn + 0.1f);
                    if (m.Near) CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0.03f, floor + 0.30f, 0.06f), 0.70f, 0.44f, 0.30f, 0.2f, 0.8f, 0.35f);
                    break;
                case 2:
                    {
                    // Hay fills it to the boards and stands up out of them.
                    uint hay = Rgb(0.90f, 0.88f, 0.64f);
                    float lid = floor + side * 0.92f - 0.025f;
                    if (!m.Far) m.Quad(KitMaterial.Straw, hay, new(-half + 0.01f, lid, z1 - 0.01f), new(half - 0.01f, lid, z1 - 0.01f), new(half - 0.01f, lid, z0 + 0.01f), new(-half + 0.01f, lid, z0 + 0.01f));
                    CampHeap(m, KitMaterial.Straw, hay, 0, 0.03f, 0.365f, 0.63f, 0.60f, 0.04f, floor + side - 0.03f, m.Pick(12, 7, 4), true);
                }
                    if (m.Near) CampPole(m, frame, new(0.12f, floor + 0.35f, 0.5f), new(-0.20f, floor + 0.80f, -0.85f), 0.016f, 0.015f, 4);
                    break;
                case 3:
                    if (m.Near) CampBasket(m, Rgb(0.92f, 0.80f, 0.62f), 0.0f, floor, 0.38f, 0.22f, 0.24f, KitMaterial.Plaster, Rgb(0.52f, 0.66f, 0.34f), 6);
                    break;
            }
        }
        // The prop under the handles when it stands level.
        if (tilt == 0 && m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, frame, new(s * 0.27f, -0.005f, -0.62f), new(s * 0.27f, r + floor - 0.05f, -0.52f), 0.045f, 0.045f, false);
        if (form == 0 && m.Near) { CampBasket(m, Rgb(0.92f, 0.80f, 0.62f), 0.38f, 0, -1.0f, 0.20f, 0.28f, KitMaterial.Plaster, Rgb(0.52f, 0.66f, 0.34f), 6); }

        // The barrow: one wheel in front, two handles, a rail to load against.
        void Barrow()
        {
            const float wheel = 0.27f, wz = 0.92f;
            CampWheel(m, wood, new(0.0001f, wheel, wz), wheel, 6, 10);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector3 nose = new(s * 0.11f, wheel, wz + 0.05f), tail = new(s * 0.33f, 0.60f, -1.22f);
                if (m.Near) m.Beam(KitMaterial.Timber, frame, nose, tail, 0.05f, 0.06f);
                else if (!m.Far) CampTube(m, KitMaterial.Timber, frame, [nose, tail], [0.04f], 3);
                if (!m.Far) CampPole(m, frame, new(s * 0.34f, 0, -0.55f), new(s * 0.27f, 0.50f, -0.42f), 0.028f, 0.026f, m.Pick(5, 3, 3));
            }
            using (m.Within(Matrix4x4.CreateRotationX(0.152f) * Matrix4x4.CreateTranslation(0, 0.455f, 0.02f)))
            {
                m.Box(KitMaterial.Planks, wood, new(-0.33f, 0, -0.62f), new(0.33f, 0.035f, 0.56f), Sides.None, Vector3.UnitZ);
                if (m.Far) { CampHeap(m, KitMaterial.Canvas, Sacking(rng), 0, 0, 0.30f, 0.50f, 0.50f, 0, 0.035f); return; }
                // The rail in front, leaning over the wheel.
                if (!m.Far) for (int i = 0; i < m.Pick(5, 2, 0); i++) { float x = m.Near ? -0.28f + 0.14f * i : -0.28f + 0.56f * i; m.Beam(KitMaterial.Timber, frame, new(x, 0.02f, 0.54f), new(x * 1.08f, 0.44f, 0.64f), 0.03f, 0.03f, false); }
                m.Beam(KitMaterial.Timber, frame, new(-0.36f, 0.45f, 0.645f), new(0.36f, 0.45f, 0.645f), 0.05f, 0.05f);
                CampSack(m, KitMaterial.Canvas, Sacking(rng), new(0.0f, 0.033f, 0.22f), 0.72f, 0.44f, 0.32f, QuarterTurn);
                if (!m.Far) CampFullSack(m, Sacking(rng), 0.0f, 0.035f, -0.28f, 0.22f, 0.56f, true, Rgb(0.88f, 0.62f, 0.34f));
            }
        }
    }
}
