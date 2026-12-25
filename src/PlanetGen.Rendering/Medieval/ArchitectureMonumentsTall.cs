// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Landmarks that stand up over the roofs, so that one can find the square by them: obelisks, columns, crosses.
public static partial class Architecture
{
    /// <summary>A convex outline in the plane of x and y cut out of a slab between two depths. Counter-clockwise seen from +z.</summary>
    private static void MonumentCut(Mason m, KitMaterial material, uint tint, ReadOnlySpan<Vector2> outline, float back, float front, bool standing = false)
    {
        int n = outline.Length;
        Span<Vector3> face = stackalloc Vector3[n];
        for (int i = 0; i < n; i++) face[i] = new(outline[i], front);
        m.Poly(material, tint, face);
        for (int i = 0; i < n; i++) face[n - 1 - i] = new(outline[i], back);
        m.Poly(material, tint, face);
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % n];
            // Nobody sees what it stands on.
            if (standing && a.Y < 0.002f && b.Y < 0.002f) continue;
            m.Quad(material, tint, new(a, back), new(b, back), new(b, front), new(a, front));
        }
    }

    /// <summary>A slender square shaft with a spike on it: the finger every Gothic mason ends a pier with.</summary>
    private static void MonumentPinnacle(Mason m, KitMaterial material, uint tint, float x, float y, float z, float width, float height)
    {
        float r = width * 0.7071f, neck = y + height * 0.34f;
        if (m.Far) m.Lathe(material, tint, x, z, 4, [new(r, y), new(r, neck), new(0.02f, y + height)], false, 0.5f);
        else if (m.Middle) m.Lathe(material, tint, x, z, 4, [new(r, y), new(r, neck), new(r * 0.9f, neck + 0.01f), new(0.02f, y + height)], false, 0.5f);
        else m.Lathe(material, tint, x, z, 4, [new(r, y), new(r, neck), new(r * 1.35f, neck + height * 0.03f), new(r * 1.35f, neck + height * 0.07f), new(r * 0.85f, neck + height * 0.09f), new(0.02f, y + height)], false, 0.5f);
    }

    /// <summary>
    /// A cross with its foot at the local origin, facing +z. Style 0 has spreading arms, 1 a ring behind them,
    /// 2 the three bars of the East, 3 lilies at the ends.
    /// </summary>
    private static void MonumentCross(Mason m, KitMaterial material, uint tint, float height, float thick, int style)
    {
        float t = height * 0.075f, cy = height * 0.66f, reach = height * 0.30f, d = thick / 2;
        if (style == 2)
        {
            m.Block(material, tint, 0, 0, 0, 2 * t, height, thick, Sides.None);
            m.Block(material, tint, 0, height * 0.62f, 0, height * 0.62f, 1.8f * t, thick * 0.86f, Sides.None);
            if (m.Far) return;
            m.Block(material, tint, 0, height * 0.82f, 0, height * 0.32f, 1.6f * t, thick * 0.84f, Sides.None);
            m.Beam(material, tint, new(-height * 0.17f, height * 0.39f, 0), new(height * 0.17f, height * 0.29f, 0), thick * 0.82f, 1.6f * t);
            return;
        }
        if (m.Far)
        {
            m.Block(material, tint, 0, 0, 0, 2.2f * t, height, thick, Sides.None);
            m.Block(material, tint, 0, cy - 1.1f * t, 0, 2 * reach, 2.2f * t, thick * 0.9f, Sides.None);
            return;
        }
        float flare = style == 3 ? 0.9f : 1.9f;
        MonumentCut(m, material, tint, [new(-t, cy - t), new(t, cy - t), new(t, cy + t), new(-t, cy + t)], -d, d);
        MonumentCut(m, material, tint, [new(-t * 1.5f, 0), new(t * 1.5f, 0), new(t, cy - t), new(-t, cy - t)], -d, d);
        MonumentCut(m, material, tint, [new(-t, cy + t), new(t, cy + t), new(t * flare, height), new(-t * flare, height)], -d, d);
        MonumentCut(m, material, tint, [new(t, cy - t), new(reach, cy - t * flare), new(reach, cy + t * flare), new(t, cy + t)], -d, d);
        MonumentCut(m, material, tint, [new(-reach, cy - t * flare), new(-t, cy - t), new(-t, cy + t), new(-reach, cy + t * flare)], -d, d);
        if (style == 3 && m.Near)
            foreach (Vector2 at in (ReadOnlySpan<Vector2>)[new(0, height + t * 0.6f), new(reach + t * 0.6f, cy), new(-reach - t * 0.6f, cy)])
                MonumentCut(m, material, tint, [at + new Vector2(0, -2 * t), at + new Vector2(2 * t, 0), at + new Vector2(0, 2 * t), at + new Vector2(-2 * t, 0)], -d * 0.8f, d * 0.8f);
        if (style != 1) return;
        int parts = m.Pick(16, 8, 0);
        float r0 = reach * 0.62f, r1 = reach * 0.84f, h = d * 0.7f;
        for (int i = 0; i < parts; i++)
        {
            float a = MathF.Tau * i / parts, b = MathF.Tau * (i + 1) / parts;
            Vector2 P(float r, float at) => new(r * MathF.Cos(at), cy + r * MathF.Sin(at));
            Vector2 a0 = P(r0, a), a1 = P(r1, a), b0 = P(r0, b), b1 = P(r1, b);
            m.Quad(material, tint, new(a1, h), new(b1, h), new(b0, h), new(a0, h));
            m.Quad(material, tint, new(a0, -h), new(b0, -h), new(b1, -h), new(a1, -h));
            m.Quad(material, tint, new(a1, -h), new(b1, -h), new(b1, h), new(a1, h));
            m.Quad(material, tint, new(b0, -h), new(a0, -h), new(a0, h), new(b0, h));
        }
    }

    /// <summary>One side of a body with many, the first towards +z and the rest against the clock.</summary>
    private static Facade MonumentSide(int i, int sides, float apothem, float y = 0)
    {
        float a = MathF.Tau * i / sides;
        Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
        return new(way * apothem + new Vector3(0, y, 0), new(way.Z, 0, -way.X));
    }

    /// <summary>A pinnacle on every corner of such a body, or on every other one.</summary>
    private static void MonumentPinnacles(Mason m, uint tint, int sides, float apothem, float y, float width, float height, int step = 1)
    {
        float reach = apothem / MathF.Cos(MathF.PI / sides);
        for (int i = 0; i < sides; i += step)
        {
            float a = MathF.Tau * (i + 0.5f) / sides;
            using var _ = m.At(MathF.Sin(a) * reach, 0, MathF.Cos(a) * reach, a);
            MonumentPinnacle(m, KitMaterial.Ashlar, tint, 0, y, 0, width, height);
        }
    }

    /// <summary>A pointed arch in low relief: a rib round a field cut back into the shade.</summary>
    private static void MonumentBlindArch(Mason m, in Facade f, float x, float y, float w, float h, uint stone, KitMaterial material = KitMaterial.Plaster)
    {
        if (m.Far) return;
        Vector2[] edge = new Opening(x, y, w, h, Head.Pointed).Outline(m.Pick(3, 2, 1));
        var field = new Vector3[edge.Length];
        for (int i = 0; i < edge.Length; i++) field[i] = f.At(edge[i], 0.012f);
        m.Poly(material, Times(stone, 0.55f), field);
        if (!m.Near) return;
        for (int i = 1; i < edge.Length; i++)
        {
            Vector2 a = edge[i], b = edge[(i + 1) % edge.Length];
            m.Bar(f, stone, a.X, a.Y, b.X, b.Y, 0.07f, 0.06f + 0.002f * (i % 2), true, material);
        }
    }

    // ---- The standing stones and posts of the North -----------------------------------------------

    /// <summary>
    /// A raised stone with a serpent of runes round its edge and a cross in the middle, the same on both faces.
    /// </summary>
    private static void MonumentRuneStone(Mason m, in MonumentTaste t, float w, float h, float d, int seed)
    {
        var rng = new Rng(seed * 11 + 5);
        Vector2[] shape = [new(-0.45f, 0), new(0.45f, 0), new(0.50f, 0.34f), new(0.45f, 0.70f), new(0.26f, 0.93f), new(-0.02f, 1), new(-0.33f, 0.90f), new(-0.49f, 0.52f)];
        for (int i = 2; i < shape.Length; i++) shape[i] += new Vector2(Draw(rng, -0.018f, 0.018f), Draw(rng, -0.012f, 0.012f));
        for (int i = 0; i < shape.Length; i++) shape[i] *= new Vector2(w, h);
        uint rock = Times(t.Tint, 0.70f);
        MonumentCut(m, KitMaterial.Plaster, rock, shape, -d / 2, d / 2, true);
        if (m.Far)
        {
            // The painted ring still shows as a red shimmer.
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 P(float x, float y) => new(s * x * w, y * h, s * (d / 2 + 0.02f));
                m.Quad(KitMaterial.Plaster, Mix(t.Accent, rock, 0.45f), P(-0.32f, 0.12f), P(0.32f, 0.12f), P(0.26f, 0.80f), P(-0.26f, 0.80f));
            }
            return;
        }
        float cx = 0, cy = h * 0.52f, band = Math.Min(w * 0.13f, 0.44f);
        Vector2 In(int i, float by)
        {
            // Every edge is moved in by the same width, so the band keeps its breadth round the corners.
            int n = shape.Length;
            i = (i + n) % n;
            Vector2 a = shape[(i + n - 1) % n], b = shape[i], c = shape[(i + 1) % n];
            Vector2 e0 = Vector2.Normalize(b - a), e1 = Vector2.Normalize(c - b), n0 = new(-e0.Y, e0.X), n1 = new(-e1.Y, e1.X), mid = n0 + n1;
            return b + mid * (2 * by / Math.Max(0.4f, mid.LengthSquared()));
        }
        uint bone = Rgb(0.90f, 0.86f, 0.76f);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            var f = new Facade(new(0, 0, s * d / 2), new(s, 0, 0));
            for (int i = 1; i < shape.Length; i++)
            {
                // It runs from the lower right corner over the top to the lower left.
                Vector2 a0 = In(i, band * 0.7f), b0 = In(i + 1, band * 0.7f), a1 = In(i, band * 1.7f), b1 = In(i + 1, band * 1.7f);
                m.Quad(KitMaterial.Plaster, t.Accent, f.At(a0, 0.010f), f.At(b0, 0.010f), f.At(b1, 0.010f), f.At(a1, 0.010f));
                if (!m.Near) continue;
                int runes = Math.Min(9, Math.Max(2, (int)(Vector2.Distance(a0, b0) / (band * 0.75f))));
                for (int k = 0; k < runes; k++)
                {
                    float u = (k + 0.5f) / runes;
                    Vector2 low = Vector2.Lerp(a0, b0, u), high = Vector2.Lerp(a1, b1, u), up = high - low, along = Vector2.Normalize(b0 - a0) * band;
                    Vector2 p = low + up * 0.12f, q = low + up * 0.88f;
                    m.Bar(f, bone, p.X, p.Y, q.X, q.Y, band * 0.13f, 0.034f + 0.004f * (i % 2), false, KitMaterial.Plaster, true);
                    if ((k * 5 + i * 3) % 4 == 0) continue;
                    p = low + up * ((k + i) % 2 == 0 ? 0.75f : 0.5f);
                    q = p + along * 0.30f - up * 0.26f;
                    m.Bar(f, bone, p.X, p.Y, q.X, q.Y, band * 0.12f, 0.043f + 0.004f * (i % 2), false, KitMaterial.Plaster, true);
                }
            }
            // The head of the serpent bites the end of its tail.
            Vector2 nose = In(1, band * 1.2f) + new Vector2(-band * 0.4f, -band * 0.1f);
            m.Quad(KitMaterial.Plaster, t.Second, f.At(nose + new Vector2(-band * 1.3f, 0.02f * band), 0.024f), f.At(nose + new Vector2(0, -band * 0.55f), 0.024f), f.At(nose + new Vector2(band * 0.8f, 0.2f * band), 0.024f), f.At(nose + new Vector2(0, band * 0.8f), 0.024f));

            // Below the cross two beasts, long as ropes, wind through one another.
            float inner = w * 0.5f - band * 2.6f, y0 = h * 0.13f, y1 = h * 0.52f;
            int pieces = m.Pick(18, 8, 0);
            for (int beast = 0; beast < 2; beast++)
                for (int i = 0; i < pieces; i++)
                {
                    float X(float u) => (beast == 0 ? 1 : -1) * inner * 0.72f * MathF.Sin(u * MathF.PI * (h > 8 ? 4 : 2.5f) + 0.5f);
                    float a = i / (float)pieces, b = (i + 1) / (float)pieces, over = ((i / 3 + beast) % 2 == 0 ? 0.030f : 0.046f) + 0.005f * (i % 2);
                    m.Bar(f, beast == 0 ? t.Accent : t.Second, X(a), y0 + (y1 - y0) * a, X(b), y0 + (y1 - y0) * b, band * 0.42f, m.Near ? over * 2 : over, false, KitMaterial.Plaster, true);
                }
            float cross = h * 0.24f, arm = Math.Min(cross * 0.40f, w * 0.44f - band * 1.9f), bar = arm * 0.21f, at = h * 0.55f;
            cx = -0.01f * w;
            cy = at + cross * 0.5f;
            void Arm(Vector2 to, float lift)
            {
                Vector2 way = Vector2.Normalize(to), side = new(-way.Y, way.X), c = new(cx, cy);
                m.Quad(KitMaterial.Plaster, bone, f.At(c - side * bar, lift), f.At(c + to - side * bar * 2.1f, lift), f.At(c + to + side * bar * 2.1f, lift), f.At(c + side * bar, lift));
            }
            Arm(new(arm, 0), 0.020f);
            Arm(new(-arm, 0), 0.022f);
            Arm(new(0, arm), 0.024f);
            Arm(new(0, -arm), 0.026f);
        }
    }

    /// <summary>A post of tarred pine as thick as a mast, carved from foot to top, with a dragon looking out over the roofs.</summary>
    private static void MonumentDragonPost(Mason m, in MonumentTaste t, float high, int seed)
    {
        uint tar = Times(t.Timber, 0.78f), stone = t.Tint;
        MonumentPrism(m, KitMaterial.Rubble, stone, 8, m.Far ? [new(2.2f, 0), new(1.5f, 1.5f), new(0.02f, 1.5f)] : [new(2.75f, 0), new(2.55f, 0.55f), new(1.7f, 1.35f), new(1.55f, 1.6f), new(0.02f, 1.62f)]);
        const float foot = 1.5f, a = 0.60f, b = 0.40f;
        float Half(float y) => a + (b - a) * (y - foot) / (high - foot);
        MonumentPrism(m, KitMaterial.Timber, tar, 4, [new(a, foot), new(b, high), new(0.02f, high)]);
        if (!m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[0, 1, 2, 3])
                using (m.At(0, 0, 0, s * QuarterTurn + MathF.PI / 4))
                    m.Beam(KitMaterial.Timber, tar, new(0, 0.7f, 2.15f), new(0, 4.6f, 0.45f), 0.26f, 0.30f, false);
            // Bands of paint between the carvings.
            int fields = 5;
            for (int i = 0; i <= fields; i++)
            {
                float y = foot + 2.9f + (high - foot - 3.3f) * i / fields, h = Half(y);
                MonumentPrism(m, KitMaterial.Timber, i % 2 == 0 ? t.Accent : t.Second, 4, [new(h - 0.03f, y - 0.03f), new(h + 0.05f, y), new(h + 0.045f, y + 0.30f), new(h - 0.03f, y + 0.33f)]);
                if (i == fields) break;
                float y0 = y + 0.42f, y1 = foot + 2.9f + (high - foot - 3.3f) * (i + 1) / fields - 0.1f;
                for (int s = 0; s < 4; s++)
                    for (int beast = 0; beast < 2; beast++)
                    {
                        int pieces = m.Pick(8, 3, 0);
                        for (int k = 0; k < pieces; k++)
                        {
                            float u = k / (float)pieces, v = (k + 1) / (float)pieces, lift = ((k / 2 + beast) % 2 == 0 ? 0.008f : 0.014f) + 0.002f * (k % 2), broad = 0.055f;
                            Vector3 P(float at, float side)
                            {
                                float py = y0 + (y1 - y0) * at, x = (beast == 0 ? 1 : -1) * Half(py) * 0.62f * MathF.Sin(at * MathF.PI * 2 + 0.2f) + side;
                                float hh = Half(py);
                                return Facade.Around(s, -hh, hh, -hh, hh).At(x, py, lift);
                            }
                            m.Quad(KitMaterial.Timber, beast == 0 ? t.Second : Times(t.Timber, 1.6f), P(u, -broad), P(u, broad), P(v, broad), P(v, -broad), Vector3.UnitY);
                        }
                    }
            }
        }
        var hide = new MonumentFinish(KitMaterial.Timber, Times(t.Timber, 1.05f), Times(t.Timber, 1.25f));
        Sculpt(m, MonumentDragon(m.Lod), seed % 4 == 1 ? MonumentGilt : hide, new(0, high - 0.1f, 0), 0, 1.45f);
    }

    // ---- Obelisks ---------------------------------------------------------------------------------

    /// <summary>
    /// The landmark of a square, sixteen to twenty-four metres high: a tapering shaft with a gilded point, or
    /// what a people puts up in its place. The English also raise crosses in three stages for a dead queen,
    /// the Norse a painted stone or a dragon post.
    /// </summary>
    private static KitMesh MonumentObelisk(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 307);
        var m = new Mason("obelisk", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(3.15f, 3.15f);
        if (culture == Culture.Norse)
        {
            if (seed % 2 == 1)
            {
                MonumentDragonPost(m, t, Draw(rng, 15, 18), seed);
                return m.Mesh;
            }
            float tall = Draw(rng, 14.5f, 17), wide = Draw(rng, 3.2f, 3.8f);
            MonumentPrism(m, KitMaterial.Cobble, t.Tint, 8, [new(3.1f, 0), new(3.0f, 0.22f), new(0.02f, 0.24f)]);
            MonumentRuneStone(m, t, wide, tall, 1.15f, seed);
            if (!m.Far)
                for (int i = 0; i < 7; i++)
                {
                    // Wedged upright with stones from the shore.
                    float a = MathF.Tau * (i + 0.3f) / 7, r = 0.62f + 0.12f * (i * 3 % 4);
                    using var _ = m.At(MathF.Sin(a) * 1.95f, 0.15f, MathF.Cos(a) * (1.25f + 0.2f * (i % 2)), i * 1.7f);
                    m.Lathe(KitMaterial.Plaster, Times(t.Tint, 0.52f + 0.05f * (i % 3)), 0, 0, 6, [new(r, 0), new(r * 0.94f, r * 0.45f), new(r * 0.55f, r * 0.85f), new(0.02f, r * 0.92f)], false);
                }
            return m.Mesh;
        }
        if (culture == Culture.English && seed % 2 == 1)
        {
            MonumentQueensCross(m, t, rng, seed);
            return m.Mesh;
        }

        KitMaterial step = t.Trim == KitMaterial.Plaster ? KitMaterial.Ashlar : t.Trim;
        float foot = MonumentSteps(m, step, t.Dressed, culture == Culture.French ? 8 : 4, 3.1f, 3, 0.28f, 0.48f), die = Draw(rng, 2.3f, 2.9f), top = foot + die, half = 1.25f;
        MonumentPlinth(m, t, foot, top, half, rng.NextInt(3));
        float y0 = top + 0.45f, y1 = top + Draw(rng, 12.5f, 16.5f), a0 = 0.90f, a1 = 0.55f, tip = y1 + 1.55f;
        float Half(float y) => a0 + (a1 - a0) * (y - y0) / (y1 - y0);
        Vector3 On(int s, float x, float y, float lift)
        {
            float h = Half(y);
            return Facade.Around(s, -h, h, -h, h).At(x, y, lift);
        }
        MonumentPrism(m, t.Trim, t.Dressed, 4, [new(1.12f, top - 0.02f), new(1.12f, y0), new(a0 - 0.05f, y0)]);
        // One stone, or joints too fine to see.
        const KitMaterial body = KitMaterial.Plaster;
        uint bodyTint = culture == Culture.Iberian ? MonumentMarble.Tint : t.Dressed;
        MonumentPrism(m, body, bodyTint, 4, [new(a0, y0 - 0.02f), new(a1, y1)]);
        // The point catches the sun before anything else in the town does.
        uint gold = culture == Culture.Iberian ? Rgb(0.86f, 0.52f, 0.28f) : MonumentGilt.Tint;
        MonumentPrism(m, KitMaterial.Plaster, gold, 4, m.Far ? [new(a1 + 0.004f, y1 - 0.02f), new(0.02f, tip)] : [new(a1 - 0.02f, y1 - 0.22f), new(a1 + 0.06f, y1 - 0.18f), new(a1 + 0.06f, y1 - 0.02f), new(a1, y1), new(0.02f, tip)]);
        if (m.Far) return m.Mesh;

        int panels = 3;
        for (int i = 0; i <= panels; i++)
        {
            // Painted bands tie the shaft together.
            float y = i == panels ? y1 - 0.75f : y0 + 0.15f + (y1 - y0 - 0.9f) * i / panels, h = Half(y), deep = 0.42f;
            MonumentPrism(m, KitMaterial.Plaster, t.Accent, 4, [new(h - 0.02f, y), new(h + 0.045f, y + 0.02f), new(h + 0.035f, y + deep), new(h - 0.04f, y + deep + 0.02f)]);
            if (m.Near)
                foreach (float e in (ReadOnlySpan<float>)[y - 0.07f, y + deep + 0.01f])
                {
                    float he = Half(e);
                    MonumentPrism(m, KitMaterial.Plaster, gold, 4, [new(he - 0.02f, e - 0.01f), new(he + 0.075f, e), new(he + 0.072f, e + 0.07f), new(he - 0.03f, e + 0.08f)]);
                }
            if (i == panels) break;
            float low = y + deep + 0.35f, high = (i == panels - 1 ? y1 - 0.75f : y0 + 0.15f + (y1 - y0 - 0.9f) * (i + 1) / panels) - 0.3f;
            int cells = culture == Culture.English ? 5 : 2;
            for (int s = 0; s < 4; s++)
                for (int k = 0; k < cells; k++)
                {
                    float size = (high - low) / cells, at = low + size * k, w = Half(at) * 0.72f;
                    if (culture == Culture.French)
                    {
                        foreach (Vector2[] leaf in m.Near ? MonumentLily : MonumentLily.Take(4))
                        {
                            var p = new Vector3[leaf.Length];
                            for (int c = 0; c < p.Length; c++) p[c] = On(s, leaf[c].X * w, at + leaf[c].Y * size, ReferenceEquals(leaf, MonumentLily[0]) ? 0.012f : 0.007f);
                            m.Poly(KitMaterial.Plaster, gold, p);
                        }
                        continue;
                    }
                    if (culture == Culture.Iberian)
                    {
                        // The star of the tile-makers: two squares, one turned, and a small one in the middle.
                        uint blue = (k + i) % 2 == 0 ? t.Accent : t.Second, other = (k + i) % 2 == 0 ? t.Second : t.Accent;
                        float mid = at + size * 0.5f, r = Math.Min(w, size * 0.46f);
                        Vector3 Point(int c, float by) => On(s, by * MathF.Cos(MathF.PI * c / 8), mid + by * MathF.Sin(MathF.PI * c / 8), 0.002f);
                        for (int c = 0; c < 16; c += 2) m.Quad(KitMaterial.Plaster, blue, On(s, 0, mid, 0.002f), Point(c - 1, r * 0.765f), Point(c, r), Point(c + 1, r * 0.765f));
                        if (!m.Near) continue;
                        r *= 0.52f;
                        m.Quad(KitMaterial.Plaster, MonumentMarble.Tint, On(s, 0, mid - r, 0.006f), On(s, r, mid, 0.006f), On(s, 0, mid + r, 0.005f), On(s, -r, mid, 0.005f));
                        r *= 0.62f;
                        m.Quad(KitMaterial.Plaster, other, On(s, -r * 0.71f, mid - r * 0.71f, 0.008f), On(s, r * 0.71f, mid - r * 0.71f, 0.008f), On(s, r * 0.71f, mid + r * 0.71f, 0.008f), On(s, -r * 0.71f, mid + r * 0.71f, 0.008f));
                        continue;
                    }
                    int stroke = 0;
                    foreach (Vector4 line in MonumentMotif(culture, m.Lod))
                    {
                        Vector2 p = new(line.X, line.Y), q = new(line.Z, line.W), along = Vector2.Normalize((q - p) * new Vector2(w, size));
                        Vector2 side = new Vector2(-along.Y, along.X) * (culture == Culture.English ? 0.055f : 0.06f);
                        Vector3 P(Vector2 c, Vector2 off, float lift) => On(s, c.X * w + off.X, at + c.Y * size + off.Y, lift);
                        uint paint = culture == Culture.English ? Times(bodyTint, 0.66f) : (k + i) % 2 == 0 ? t.Accent : t.Second;
                        // Strokes that cross lie one over the other.
                        float lift = (m.Near ? 0.045f : 0.007f) + 0.003f * (stroke++ % 8);
                        m.Quad(KitMaterial.Plaster, paint, P(p, -side, lift), P(q, -side, lift), P(q, side, lift), P(p, side, lift));
                        if (!m.Near) continue;
                        m.Quad(KitMaterial.Plaster, Times(paint, 0.75f), P(p, -side, 0), P(q, -side, 0), P(q, -side, lift), P(p, -side, lift));
                        m.Quad(KitMaterial.Plaster, Times(paint, 0.9f), P(q, side, 0), P(p, side, 0), P(p, side, lift), P(q, side, lift));
                        m.Quad(KitMaterial.Plaster, Times(paint, 0.8f), P(p, side, 0), P(p, -side, 0), P(p, -side, lift), P(p, side, lift));
                        m.Quad(KitMaterial.Plaster, Times(paint, 0.8f), P(q, -side, 0), P(q, side, 0), P(q, side, lift), P(q, -side, lift));
                    }
                }
        }
        for (int c = 0; c < 4; c++)
        {
            // Four beasts, or four balls, carry it at the corners.
            float x = (c % 2 == 0 ? -1 : 1) * 1.16f, z = (c < 2 ? -1 : 1) * 1.16f;
            if (culture is Culture.English or Culture.Iberian) Sculpt(m, MonumentLion(m.Near ? 1 : 2), t.Metal, new(x, top, z), MathF.Atan2(x, z), 0.62f);
            else m.Lathe(KitMaterial.Plaster, gold, x, z, m.Pick(8, 5, 4), [new(0.05f, top), new(0.2f, top + 0.08f), new(0.24f, top + 0.24f), new(0.18f, top + 0.40f), new(0.02f, top + 0.48f)]);
        }
        using (m.At(0, tip - 0.12f, 0))
        {
            if (culture == Culture.Slavic) MonumentCross(m, KitMaterial.Plaster, gold, 1.5f, 0.10f, 2);
            else
            {
                m.Lathe(KitMaterial.Plaster, gold, 0, 0, m.Pick(8, 5, 4), [new(0.03f, 0), new(0.14f, 0.10f), new(0.14f, 0.24f), new(0.02f, 0.34f)]);
                if (m.Near && culture != Culture.Iberian) using (m.At(0, 0.3f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 0.8f, 0.07f, 3);
            }
        }
        return m.Mesh;
    }

    /// <summary>The lily of France, gilded, in a cell from -1 to 1 across and 0 to 1 up. First the bar that ties it.</summary>
    private static readonly Vector2[][] MonumentLily =
    [
        [new(-0.36f, 0.27f), new(0.36f, 0.27f), new(0.36f, 0.36f), new(-0.36f, 0.36f)],
        [new(-0.07f, 0.30f), new(0.07f, 0.30f), new(0.24f, 0.64f), new(0, 0.95f), new(-0.24f, 0.64f)],
        [new(0.12f, 0.34f), new(0.52f, 0.50f), new(0.84f, 0.76f), new(0.44f, 0.72f)],
        [new(-0.52f, 0.50f), new(-0.12f, 0.34f), new(-0.44f, 0.72f), new(-0.84f, 0.76f)],
        [new(0.84f, 0.76f), new(0.62f, 0.58f), new(0.80f, 0.52f), new(0.98f, 0.60f)],
        [new(-0.62f, 0.58f), new(-0.84f, 0.76f), new(-0.98f, 0.60f), new(-0.80f, 0.52f)],
        [new(0, 0.05f), new(0.12f, 0.28f), new(-0.12f, 0.28f)],
        [new(0.46f, 0.08f), new(0.56f, 0.20f), new(0.24f, 0.28f), new(0.14f, 0.24f)],
        [new(-0.14f, 0.24f), new(-0.24f, 0.28f), new(-0.56f, 0.20f), new(-0.46f, 0.08f)]
    ];

    /// <summary>What is carved on the shaft, as strokes in a cell from -1 to 1 across and 0 to 1 up.</summary>
    private static Vector4[] MonumentMotif(Culture culture, int lod) => culture switch
    {
        // Zigzags, as round the doors of Durham.
        Culture.English => [new(-1, 0.10f, 0, 0.72f), new(0, 0.72f, 1, 0.10f)],
        // A flower of eight rays, as on a Russian window frame.
        _ => lod > 0 ? [new(0, 0.1f, 0, 0.9f), new(-0.8f, 0.5f, 0.8f, 0.5f)]
            : [new(0, 0.12f, 0, 0.88f), new(-0.82f, 0.5f, 0.82f, 0.5f), new(-0.55f, 0.24f, 0.55f, 0.76f), new(-0.55f, 0.76f, 0.55f, 0.24f)]
    };

    /// <summary>The square block under an obelisk or a column, with shields on two sides and words on the others.</summary>
    private static void MonumentPlinth(Mason m, in MonumentTaste t, float foot, float top, float half, int design)
    {
        if (m.Far)
        {
            MonumentPrism(m, t.Wall, t.Tint, 4, [new(half + 0.06f, foot), new(half + 0.06f, top), new(0.02f, top)]);
            return;
        }
        MonumentPrism(m, t.Trim, t.Dressed, 4, [new(half + 0.30f, foot), new(half + 0.30f, foot + 0.24f), new(half + 0.14f, foot + 0.42f), new(half, foot + 0.48f)]);
        MonumentPrism(m, t.Wall, t.Tint, 4, [new(half, foot + 0.46f), new(half, top - 0.46f)]);
        MonumentPrism(m, t.Trim, t.Dressed, 4, [new(half, top - 0.48f), new(half + 0.10f, top - 0.36f), new(half + 0.25f, top - 0.26f), new(half + 0.25f, top - 0.06f), new(half + 0.18f, top), new(0.02f, top)]);
        float y0 = foot + 0.60f, y1 = top - 0.58f, h = Math.Min(1.15f, y1 - y0 - 0.3f);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half);
            MonumentFrame(m, f, -half + 0.14f, half - 0.14f, y0, y1, 0.09f, 0.06f, t.Trim, t.Dressed);
            if (s % 2 == 0) MonumentShield(m, f, 0, (y0 + y1 - h) / 2, h * 0.8f, h, 0.07f, t.Accent, t.Second, design);
            else MonumentLetters(m, f, -half + 0.42f, half - 0.42f, y0 + 0.26f, y1 - 0.26f, t.Dressed);
        }
    }

    /// <summary>
    /// A cross in three stages, such as a king set up wherever his queen's coffin rested for a night:
    /// shields below, four queens under canopies, and a spire of pinnacles over them.
    /// </summary>
    private static void MonumentQueensCross(Mason m, in MonumentTaste t, Rng rng, int seed)
    {
        const KitMaterial stone = KitMaterial.Ashlar;
        uint tint = t.Tint, dressed = t.Dressed;
        float y = MonumentSteps(m, stone, dressed, 8, 3.1f, 4, 0.27f, 0.36f), h1 = Draw(rng, 4.0f, 4.7f), h2 = 3.7f, h3 = 2.9f, r1 = 1.42f, r3 = 0.62f;
        float y1 = y + h1, y2 = y1 + h2, y3 = y2 + h3, tip = y3 + Draw(rng, 4.2f, 5.2f);

        Facade Side(int i, float apothem, float at) => MonumentSide(i, 8, apothem, at);
        void Corners(float apothem, float at, float width, float height, int step = 1) => MonumentPinnacles(m, dressed, 8, apothem, at, width, height, step);

        MonumentPrism(m, stone, tint, 8, m.Far ? [new(r1 + 0.1f, y), new(r1 + 0.1f, y1), new(0.02f, y1 + 0.1f)]
            : [new(r1 + 0.28f, y), new(r1 + 0.26f, y + 0.4f), new(r1, y + 0.62f), new(r1, y1 - 0.4f), new(r1 + 0.18f, y1 - 0.25f), new(r1 + 0.18f, y1), new(0.02f, y1 + 0.02f)]);
        if (!m.Far) Corners(r1, y + 0.3f, 0.26f, h1 + 1.0f);
        float side = 2 * r1 * MathF.Tan(MathF.PI / 8);
        for (int i = 0; i < 8 && !m.Far; i++)
        {
            Facade f = Side(i, r1, y);
            MonumentBlindArch(m, f, -side * 0.22f, 0.8f, side * 0.34f, h1 - 1.5f, dressed);
            MonumentBlindArch(m, f, side * 0.22f, 0.8f, side * 0.34f, h1 - 1.5f, dressed);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                if (m.Near && i % 2 == 0) MonumentShield(m, f, k * side * 0.22f, h1 * 0.48f, side * 0.24f, side * 0.30f, 0.07f, k > 0 ? t.Accent : t.Second, k > 0 ? t.Second : t.Accent, i % 3);
        }

        MonumentNiches(m, t, y1, h2, seed, _ => Likeness.Queen);
        if (!m.Far) Corners(1.0f, y2 - 0.35f, 0.17f, 2.0f, m.Near ? 1 : 2);

        MonumentPrism(m, stone, tint, 8, [new(r3, y2), new(r3, y3 - 0.2f), new(r3 + 0.12f, y3 - 0.1f), new(r3 + 0.12f, y3), new(r3 - 0.05f, y3 + 0.05f), new(0.05f, tip)]);
        for (int i = 0; i < 8 && m.Near; i++) MonumentBlindArch(m, Side(i, r3, y2), 0, 0.35f, 0.32f, h3 - 0.95f, dressed);
        if (!m.Far) Corners(r3 + 0.05f, y3 - 0.3f, 0.13f, 1.7f, 2);
        if (m.Near)
            // Crockets climb the edges of the spire.
            for (int i = 0; i < 4; i++)
                for (int k = 1; k < 5; k++)
                {
                    float u = k / 5.5f, a = MathF.Tau * (i * 2 + 0.5f) / 8, r = (r3 - 0.05f) * (1 - u) / MathF.Cos(MathF.PI / 8);
                    using var _ = m.At(MathF.Sin(a) * r, y3 + (tip - y3) * u, MathF.Cos(a) * r, a);
                    m.Taper(stone, dressed, 0, 0, 0.02f, 0.12f, 0.16f, 0.05f, 0.05f, 0.18f, true, true);
                }
        using (m.At(0, tip - 0.15f, 0)) MonumentCross(m, KitMaterial.Plaster, MonumentGilt.Tint, 1.15f, 0.11f, 3);
    }

    /// <summary>Four figures round a slender core, each between two posts and under a gable of its own.</summary>
    private static void MonumentNiches(Mason m, in MonumentTaste t, float y1, float h2, int seed, Func<int, Likeness> who)
    {
        const KitMaterial stone = KitMaterial.Ashlar;
        const float r2 = 0.52f, r3 = 0.62f;
        uint tint = t.Tint, dressed = t.Dressed;
        float y2 = y1 + h2;
        MonumentPrism(m, stone, Times(tint, 0.86f), 8, [new(r2, y1), new(r2, y2)]);
        for (int i = 0; i < 4; i++)
        {
            float a = i * QuarterTurn;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            if (!m.Far) Sculpt(m, MonumentPerson(who(i), t.Culture, seed + i, 1), MonumentLimestone, way * (r2 + 0.42f) + new Vector3(0, y1 + 0.12f, 0), a, 1.36f);
            else Sculpt(m, MonumentPerson(who(i), t.Culture, seed + i, 3), MonumentLimestone, way * (r2 + 0.36f) + new Vector3(0, y1, 0), a, 1.4f);
            using var _ = m.At(0, 0, 0, a);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                if (!m.Far) m.Block(stone, dressed, k * 0.62f, y1, r2 + 0.62f, 0.15f, h2 - 0.75f, 0.15f, Sides.Bottom | Sides.Top);
            // A gable for each, as steep as a church's.
            if (m.Far) continue;
            var front = new Facade(new(0, y2 - 0.85f, r2 + 0.72f), Vector3.UnitX);
            using (m.At(0, y2 - 0.85f + 0.015f * (i % 2), 0)) MonumentCut(m, stone, dressed, [new(-0.74f, 0), new(0.74f, 0), new(0.70f, 0.16f), new(0, 1.75f), new(-0.70f, 0.16f)], r2 - 0.1f, r2 + 0.72f);
            if (m.Near) m.Quad(KitMaterial.Plaster, Times(tint, 0.55f), front.At(-0.36f, 0.22f, 0.01f), front.At(0.36f, 0.22f, 0.01f), front.At(0.04f, 1.10f, 0.01f), front.At(-0.04f, 1.10f, 0.01f));
        }
        MonumentPrism(m, stone, tint, 8, m.Far ? [new(r2, y2 - 0.7f), new(1.0f, y2 - 0.5f), new(0.9f, y2), new(0.02f, y2 + 0.05f)] : [new(r2, y2 - 0.55f), new(1.02f, y2 - 0.35f), new(1.02f, y2 - 0.12f), new(r3 + 0.1f, y2), new(0.02f, y2 + 0.02f)]);
    }

    // ---- Columns ----------------------------------------------------------------------------------

    /// <summary>
    /// A column for a victory, eighteen to twenty-eight metres high. A ribbon of carving winds up the shaft with
    /// the host marching between its turns, and what the people is proudest of stands on top.
    /// </summary>
    private static KitMesh MonumentColumn(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 401);
        var m = new Mason("column", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(3.15f, 3.15f);
        bool norse = culture == Culture.Norse;
        float r = Draw(rng, 0.88f, 1.05f), shaft = Draw(rng, 11.5f, 16.5f);
        if (norse) (r, shaft) = (r * 0.72f, shaft * 0.95f);
        float top;
        if (norse)
        {
            float foot = MonumentSteps(m, KitMaterial.Ashlar, t.Dressed, 8, 3.1f, 2, 0.26f, 0.5f);
            top = foot + 1.6f;
            MonumentPrism(m, KitMaterial.Rubble, t.Tint, 8, [new(1.75f, foot), new(1.45f, top - 0.2f), new(1.45f, top), new(0.02f, top)]);
        }
        else
        {
            float foot = MonumentSteps(m, t.Trim == KitMaterial.Plaster ? KitMaterial.Ashlar : t.Trim, t.Dressed, culture is Culture.English or Culture.French ? 8 : 4, 3.1f, 3, 0.28f, 0.48f);
            top = foot + Draw(rng, 2.4f, 3.0f);
            MonumentPlinth(m, t, foot, top, 1.32f, rng.NextInt(3));
        }
        (KitMaterial body, uint tint, uint ribbon) = culture switch
        {
            Culture.Norse => (KitMaterial.Timber, Times(t.Timber, 0.85f), t.Accent),
            Culture.Slavic => (KitMaterial.Brick, t.Tint, t.Dressed),
            Culture.French => (KitMaterial.Plaster, t.Dressed, MonumentGilt.Tint),
            Culture.Iberian => (KitMaterial.Plaster, Rgb(0.98f, 0.93f, 0.82f), t.Accent),
            _ => (KitMaterial.Plaster, Times(t.Dressed, 0.95f), Times(t.Dressed, 0.80f))
        };
        KitMaterial line = norse ? KitMaterial.Timber : KitMaterial.Plaster;
        int sides = m.Pick(16, 8, 6);
        float y0 = top + 0.75f, y1 = y0 + shaft, taper = 0.86f;
        float Radius(float y) => r * (1 - (1 - taper) * (y - y0) / shaft);
        if (m.Far) m.Lathe(t.Trim, t.Dressed, 0, 0, sides, [new(r + 0.3f, top), new(r, y0)]);
        else m.Lathe(t.Trim, t.Dressed, 0, 0, sides, [new(r + 0.34f, top), new(r + 0.34f, top + 0.16f), new(r + 0.40f, top + 0.28f), new(r + 0.30f, top + 0.42f), new(r + 0.16f, top + 0.50f), new(r + 0.20f, top + 0.62f), new(r, y0 + 0.02f)]);
        m.Lathe(body, m.Far ? Mix(tint, ribbon, culture == Culture.Iberian ? 0.12f : 0.3f) : tint, 0, 0, sides, [new(r, y0), new(r * taper, y1)]);

        if (!m.Far)
        {
            float pitch = Draw(rng, 1.45f, 1.8f), broad = 0.30f;
            int turns = (int)((shaft - 0.5f) / pitch), around = m.Pick(12, 8, 0), parts = turns * around;
            pitch = (shaft - 0.5f) / turns;
            float lift = m.Near ? 0.075f : 0.008f;
            Vector3 P(float turn, float y, float out1)
            {
                float a = MathF.Tau * turn, rr = Radius(y) + out1;
                return new(MathF.Sin(a) * rr, y, MathF.Cos(a) * rr);
            }
            for (int i = 0; i < parts; i++)
            {
                float a = i / (float)around, b = (i + 1) / (float)around, ya = y0 + 0.08f + a * pitch, yb = y0 + 0.08f + b * pitch;
                m.Quad(line, ribbon, P(a, ya, lift), P(b, yb, lift), P(b, yb + broad, lift), P(a, ya + broad, lift), norse ? P(b, yb, lift) - P(a, ya, lift) : default);
                if (!m.Near) continue;
                m.Quad(line, Times(ribbon, 0.7f), P(a, ya, -0.03f), P(b, yb, -0.03f), P(b, yb, lift), P(a, ya, lift));
                m.Quad(line, ribbon, P(a, ya + broad, lift), P(b, yb + broad, lift), P(b, yb + broad, -0.03f), P(a, ya + broad, -0.03f));
            }
            if (m.Near)
            {
                // Its ends are cut off square.
                m.Quad(line, ribbon, P(0, y0 + 0.08f, -0.03f), P(0, y0 + 0.08f, lift), P(0, y0 + 0.08f + broad, lift), P(0, y0 + 0.08f + broad, -0.03f));
                float ye = y0 + 0.08f + turns * pitch;
                m.Quad(line, ribbon, P(turns, ye, lift), P(turns, ye, -0.03f), P(turns, ye + broad, -0.03f), P(turns, ye + broad, lift));
                int march = Math.Min(92, (int)(turns * MathF.Tau * r / (norse ? 0.75f : 0.55f)));
                for (int i = 1; i < march - 1; i++)
                {
                    float a = (i + 0.35f) * turns / march, y = y0 + 0.08f + a * pitch + broad, tall = (pitch - broad) * (0.62f + 0.09f * ((i * 7 + seed) % 4));
                    if (y + tall > y1) break;
                    float turn = MathF.Tau * a;
                    // Far enough in that the soles stay inside the ribbon.
                    float stand = Radius(y) - 0.035f;
                    using var _ = m.At(MathF.Sin(turn) * stand, y - 0.05f, MathF.Cos(turn) * stand, turn);
                    uint man = norse ? t.Second : Times(culture == Culture.Slavic ? t.Dressed : tint, 0.88f);
                    m.Taper(line, man, 0, 0, 0, 0.24f, 0.13f, 0.17f, 0.15f, tall * 0.74f);
                    m.Taper(line, man, 0, tall * 0.74f, 0, 0.09f, 0.12f, 0.12f, 0.14f, tall * 0.26f);
                }
            }
        }

        // Capital, and the block the figure stands on.
        float cap = y1 + 1.15f, neck = r * taper, ab = neck * 1.62f;
        if (m.Far) m.Lathe(t.Trim, t.Dressed, 0, 0, sides, [new(neck, y1), new(neck * 1.5f, cap)]);
        else
        {
            m.Lathe(t.Trim == KitMaterial.Plaster ? KitMaterial.Plaster : t.Trim, t.Dressed, 0, 0, sides, [new(neck, y1 - 0.02f), new(neck + 0.10f, y1 + 0.06f), new(neck + 0.10f, y1 + 0.16f), new(neck + 0.01f, y1 + 0.24f), new(neck * 1.10f, y1 + 0.62f), new(neck * 1.48f, cap)]);
            for (int i = 0; i < 8 && m.Near; i++)
            {
                // Leaves that curl over at the top.
                float a = MathF.Tau * (i + 0.5f) / 8;
                using var _ = m.At(0, y1 + 0.24f, 0, a);
                uint leaf = culture is Culture.French or Culture.Norse ? MonumentGilt.Tint : Times(t.Dressed, 0.9f);
                Vector3 l0 = new(-0.16f, 0, neck + 0.01f), l1 = new(0.16f, 0, neck + 0.01f), h0 = new(-0.20f, 0.62f, neck * 1.22f + 0.08f), h1 = new(0.20f, 0.62f, neck * 1.22f + 0.08f), e0 = new(-0.10f, 0.70f, neck * 1.42f + 0.10f), e1 = new(0.10f, 0.70f, neck * 1.42f + 0.10f);
                m.Quad(KitMaterial.Plaster, leaf, l0, l1, h1, h0);
                m.Quad(KitMaterial.Plaster, leaf, h0, h1, e1, e0);
                m.Quad(KitMaterial.Plaster, Times(leaf, 0.7f), e0, e1, new(0.16f, 0.52f, neck * 1.05f), new(-0.16f, 0.52f, neck * 1.05f));
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector3 M(Vector3 p) => new(p.X * k, p.Y, p.Z);
                    Vector3 root = M(new(0.16f, 0.52f, neck * 1.05f)), low = M(l1), mid = M(h1), end = M(e1);
                    m.Poly(KitMaterial.Plaster, Times(leaf, 0.75f), k > 0 ? [low, root, mid] : [low, mid, root]);
                    m.Poly(KitMaterial.Plaster, Times(leaf, 0.75f), k > 0 ? [mid, root, end] : [mid, end, root]);
                }
            }
        }
        MonumentPrism(m, t.Trim, t.Dressed, 4, [new(0.05f, cap - 0.04f), new(ab, cap - 0.03f), new(ab, cap + 0.24f), new(ab * 0.86f, cap + 0.32f), new(0.02f, cap + 0.32f)]);
        float at = cap + 0.31f;
        MonumentPrism(m, t.Trim, t.Dressed, 8, [new(0.72f, at), new(0.62f, at + 0.42f), new(0.02f, at + 0.42f)]);
        at += 0.40f;
        int figure = seed % 3;
        switch (culture)
        {
            case Culture.English when figure != 1: Sculpt(m, MonumentLion(lod), MonumentGilt, new(0, at, 0), 0, 1.45f); break;
            case Culture.English: Sculpt(m, MonumentPerson(Likeness.Warrior, culture, seed, lod), t.Figure, new(0, at, 0), 0, 1.6f); break;
            case Culture.Norse when figure == 2:
                Sculpt(m, MonumentDragon(lod), MonumentGilt, new(0, at - 0.2f, 0), 0, 1.15f);
                break;
            case Culture.Norse: Sculpt(m, MonumentEagle(lod, false), figure == 0 ? MonumentGilt : MonumentBronze, new(0, at, 0), 0, 1.7f); break;
            case Culture.French when figure == 0: Sculpt(m, MonumentPerson(Likeness.King, culture, seed, lod), MonumentGilt, new(0, at, 0), 0, 1.6f); break;
            case Culture.French when figure == 1: Sculpt(m, MonumentPerson(Likeness.Queen, culture, seed, lod), MonumentGilt, new(0, at, 0), 0, 1.65f); break;
            case Culture.French:
            {
                using var _ = m.At(0, at, 0);
                MonumentLilyTop(m);
                break;
            }
            case Culture.Slavic when figure == 1:
                using (m.At(0, at, 0))
                {
                    m.Lathe(KitMaterial.Plaster, MonumentGilt.Tint, 0, 0, m.Pick(12, 8, 5), m.Far ? [new(0.2f, -0.05f), new(0.6f, 0.42f), new(0.2f, 1.08f)] : [new(0.1f, -0.05f), new(0.52f, 0.20f), new(0.62f, 0.52f), new(0.52f, 0.84f), new(0.12f, 1.10f), new(0.02f, 1.14f)]);
                    using (m.At(0, 1.05f, 0)) MonumentCross(m, KitMaterial.Plaster, MonumentGilt.Tint, 2.0f, 0.13f, 2);
                }
                break;
            case Culture.Slavic: Sculpt(m, MonumentEagle(lod, true), MonumentGilt, new(0, at, 0), 0, 1.75f); break;
            default:
                if (figure == 0) Sculpt(m, MonumentLion(lod), MonumentBronze, new(0, at, 0), 0, 1.45f);
                else Sculpt(m, MonumentPerson(figure == 1 ? Likeness.Saint : Likeness.King, culture, seed, lod), t.Figure, new(0, at, 0), 0, 1.6f);
                break;
        }
        return m.Mesh;
    }

    /// <summary>A lily of gilded copper on the local origin, two metres and a half high at full size.</summary>
    private static void MonumentLilyTop(Mason m, float size = 1)
    {
        uint gold = MonumentGilt.Tint;
        void Leaf(float thick, params ReadOnlySpan<Vector2> right)
        {
            Span<Vector2> p = stackalloc Vector2[right.Length];
            for (int i = 0; i < p.Length; i++) p[i] = right[i] * size;
            MonumentCut(m, KitMaterial.Plaster, gold, p, -thick * size, thick * size);
            if (right[0].X < 0) return;
            for (int i = 0; i < p.Length; i++) p[p.Length - 1 - i] = new Vector2(-right[i].X, right[i].Y) * size;
            MonumentCut(m, KitMaterial.Plaster, gold, p, -thick * size, thick * size);
        }
        Leaf(0.13f, new(-0.10f, 0), new(0.10f, 0), new(0.34f, 1.55f), new(0, 2.55f), new(-0.34f, 1.55f));
        m.Block(KitMaterial.Plaster, gold, 0, 0.72f * size, 0, 1.0f * size, 0.2f * size, 0.36f * size, Sides.None);
        Leaf(0.10f, new(0.10f, 0.92f), new(0.62f, 1.20f), new(0.82f, 1.62f), new(0.52f, 1.72f));
        if (m.Far) return;
        Leaf(0.08f, new(0.82f, 1.62f), new(1.02f, 1.36f), new(1.08f, 1.52f), new(0.90f, 1.80f));
        Leaf(0.08f, new(0.12f, 0.36f), new(0.50f, 0.10f), new(0.58f, 0.30f), new(0.12f, 0.70f));
    }

    // ---- Crosses ----------------------------------------------------------------------------------

    /// <summary>
    /// The cross of a market or a parting of ways, five to eight metres high. In the North it is a rune stone,
    /// in the East a post with a little roof over it.
    /// </summary>
    private static KitMesh MonumentWaysideCross(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 503);
        var m = new Mason("wayside cross", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(1.95f, 1.95f);
        if (culture == Culture.Norse)
        {
            float h = Draw(rng, 4.6f, 5.8f);
            MonumentPrism(m, KitMaterial.Cobble, t.Tint, 8, [new(1.9f, 0), new(1.75f, 0.24f), new(0.02f, 0.30f)]);
            MonumentRuneStone(m, t, Draw(rng, 1.9f, 2.4f), h, 0.55f, seed);
            for (int i = 0; i < 5 && !m.Far; i++)
            {
                float a = MathF.Tau * (i + 0.2f) / 5, r = 0.30f + 0.07f * (i * 3 % 4);
                using var _ = m.At(MathF.Sin(a) * 1.05f, 0.18f, MathF.Cos(a) * 0.62f, i * 1.7f);
                m.Lathe(KitMaterial.Plaster, Times(t.Tint, 0.52f + 0.05f * (i % 3)), 0, 0, 6, [new(r, 0), new(r * 0.94f, r * 0.45f), new(r * 0.55f, r * 0.85f), new(0.02f, r * 0.92f)], false);
            }
            return m.Mesh;
        }
        if (culture == Culture.Slavic)
        {
            float high = Draw(rng, 5.4f, 6.4f);
            uint oak = t.Timber;
            MonumentPrism(m, KitMaterial.Rubble, Rgb(0.90f, 0.88f, 0.84f), 8, [new(1.6f, 0), new(1.45f, 0.35f), new(0.85f, 0.75f), new(0.02f, 0.80f)]);
            m.Block(KitMaterial.Timber, oak, 0, 0.6f, 0, 0.34f, high - 0.6f, 0.30f, Sides.Bottom, Vector3.UnitY);
            m.Block(KitMaterial.Timber, oak, 0, high * 0.66f, 0, 1.9f, 0.28f, 0.24f, Sides.None, Vector3.UnitX);
            m.Block(KitMaterial.Timber, oak, 0, high * 0.81f, 0, 1.05f, 0.22f, 0.22f, Sides.None, Vector3.UnitX);
            if (!m.Far) m.Beam(KitMaterial.Timber, oak, new(-0.62f, high * 0.48f, 0), new(0.62f, high * 0.41f, 0), 0.22f, 0.22f);
            // Two boards for a roof, their ends cut into teeth, and a gilded cupola where they meet.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector3 ridge = new(s * -0.04f, high + 0.12f, 0), eave = new(s * 1.42f, high * 0.70f, 0);
                m.Beam(KitMaterial.Planks, Times(t.Accent, 0.9f), ridge, eave, s > 0 ? 0.95f : 0.93f, 0.09f);
                if (!m.Near) continue;
                Vector3 along = Vector3.Normalize(eave - ridge);
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 p = Vector3.Lerp(ridge, eave, (i + 0.7f) / 6.4f) + new Vector3(0, -0.02f, e * 0.48f);
                        m.Beam(KitMaterial.Planks, t.Dressed, p - along * 0.06f, p + along * 0.06f, 0.05f, 0.24f);
                    }
            }
            m.Lathe(KitMaterial.Plaster, MonumentGilt.Tint, 0, 0, m.Pick(10, 6, 4), [new(0.12f, high + 0.02f), new(0.12f, high + 0.22f), new(0.24f, high + 0.40f), new(0.22f, high + 0.56f), new(0.08f, high + 0.80f), new(0.02f, high + 1.10f)]);
            if (m.Far) return m.Mesh;
            // A saint in a box on either side, and white cloths with red ends over the arms of the cross.
            m.Block(KitMaterial.Planks, t.Accent, 0, high * 0.50f, 0, 0.54f, 0.66f, 0.50f, Sides.None);
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var f = new Facade(new(0, high * 0.50f, s * 0.25f), new(s, 0, 0));
                m.Quad(KitMaterial.Plaster, MonumentGilt.Tint, f.At(-0.21f, 0.06f, 0.006f), f.At(0.21f, 0.06f, 0.006f), f.At(0.21f, 0.60f, 0.006f), f.At(-0.21f, 0.60f, 0.006f));
                if (!m.Near) continue;
                m.Quad(KitMaterial.Plaster, Rgb(0.42f, 0.14f, 0.12f), f.At(-0.10f, 0.06f, 0.012f), f.At(0.10f, 0.06f, 0.012f), f.At(0.06f, 0.38f, 0.012f), f.At(-0.06f, 0.38f, 0.012f));
                m.Quad(KitMaterial.Plaster, Rgb(0.80f, 0.56f, 0.40f), f.At(-0.055f, 0.38f, 0.012f), f.At(0.055f, 0.38f, 0.012f), f.At(0.05f, 0.50f, 0.012f), f.At(-0.05f, 0.50f, 0.012f));
                m.Block(KitMaterial.Cloth, Rgb(0.96f, 0.95f, 0.92f), s * 0.62f, high * 0.66f + 0.02f, 0, 0.22f, 0.28f, 0.27f, Sides.None);
                foreach (int k in (ReadOnlySpan<int>)[1, -1])
                {
                    m.Block(KitMaterial.Cloth, Rgb(0.96f, 0.95f, 0.92f), s * 0.62f, high * 0.66f - 0.50f, k * 0.13f, 0.215f, 0.53f, 0.018f, Sides.None);
                    m.Block(KitMaterial.Cloth, t.Accent, s * 0.62f, high * 0.66f - 0.42f, k * 0.13f, 0.225f, 0.15f, 0.028f, Sides.None);
                }
            }
            return m.Mesh;
        }

        bool english = culture == Culture.English, iberian = culture == Culture.Iberian;
        KitMaterial stone = KitMaterial.Ashlar;
        int count = english ? 5 : 4;
        float y = MonumentSteps(m, stone, t.Dressed, iberian ? 4 : 8, 1.92f, count, 0.25f, english ? 0.27f : 0.30f), half = 0.44f, block = 0.95f, shaft = Draw(rng, 2.5f, 3.4f);
        MonumentPrism(m, stone, t.Tint, iberian ? 4 : 8, m.Far ? [new(half, y), new(half * 0.8f, y + block), new(0.02f, y + block)]
            : [new(half + 0.08f, y), new(half + 0.08f, y + 0.14f), new(half, y + 0.20f), new(half, y + block - 0.18f), new(half + 0.07f, y + block - 0.12f), new(half + 0.07f, y + block - 0.02f), new(0.22f, y + block + 0.10f), new(0.02f, y + block + 0.10f)]);
        for (int s = 0; s < 4 && m.Near; s++) MonumentShield(m, Facade.Around(s, -half, half, -half, half), 0, y + 0.28f, 0.32f, 0.42f, 0.04f, t.Accent, t.Second, (seed + s) % 3);
        y += block;
        float r0 = english ? 0.19f : 0.17f, top = y + shaft;
        if (english) MonumentPrism(m, stone, t.Dressed, m.Far ? 4 : 8, [new(r0, y), new(r0 * 0.78f, top)]);
        else m.Lathe(KitMaterial.Plaster, t.Dressed, 0, 0, m.Pick(12, 7, 4), [new(r0, y), new(r0 * 0.85f, top)]);
        if (english)
        {
            // The head is a little shrine with a saint in every side.
            float w = 0.34f;
            MonumentPrism(m, stone, t.Dressed, 4, [new(r0 * 0.7f, top - 0.05f), new(w + 0.10f, top + 0.18f), new(w + 0.10f, top + 0.28f), new(w, top + 0.32f), new(w, top + 1.15f)]);
            for (int s = 0; s < 4; s++)
            {
                using var _ = m.At(0, top + 0.32f, 0, s * QuarterTurn);
                MonumentBlindArch(m, new Facade(new(0, 0, w), Vector3.UnitX), 0, 0.05f, 0.40f, 0.86f, t.Dressed);
                if (m.Near) m.Taper(KitMaterial.Plaster, t.Dressed, 0, 0.06f, w + 0.02f, 0.20f, 0.12f, 0.13f, 0.12f, 0.46f);
                if (m.Near) m.Block(KitMaterial.Plaster, t.Dressed, 0, 0.52f, w + 0.02f, 0.10f, 0.14f, 0.11f);
                if (!m.Far) using (m.At(0, 0.80f + 0.012f * (s % 2), 0)) MonumentCut(m, stone, t.Dressed, [new(-w - 0.03f, 0), new(w + 0.03f, 0), new(0, 0.64f)], w - 0.1f, w + 0.10f);
                if (m.Near) using (m.At(0, 0, 0, MathF.PI / 4)) MonumentPinnacle(m, stone, t.Dressed, 0, 0, w * 1.34f, 0.11f, 1.35f);
            }
            MonumentPrism(m, stone, t.Tint, 4, [new(w + 0.005f, top + 1.12f), new(0.05f, top + 2.15f)]);
            using (m.At(0, top + 2.0f, 0)) MonumentCross(m, seed % 2 == 0 ? KitMaterial.Plaster : stone, seed % 2 == 0 ? MonumentGilt.Tint : t.Dressed, 0.95f, 0.10f, 0);
            return m.Mesh;
        }
        // A capital, and a crucifix with somebody on it.
        if (m.Far) m.Block(KitMaterial.Plaster, t.Dressed, 0, top - 0.02f, 0, 0.5f, 0.4f, 0.5f, Sides.None);
        else
        {
            m.Lathe(KitMaterial.Plaster, t.Dressed, 0, 0, m.Pick(12, 7, 4), [new(r0 * 0.85f, top - 0.02f), new(r0 + 0.05f, top + 0.05f), new(r0 * 0.9f, top + 0.12f), new(0.27f, top + 0.34f)]);
            m.Block(KitMaterial.Plaster, t.Dressed, 0, top + 0.33f, 0, 0.56f, 0.13f, 0.56f, Sides.None);
        }
        float cross = Draw(rng, 1.7f, 2.0f);
        using (m.At(0, top + 0.42f, 0))
        {
            MonumentCross(m, KitMaterial.Plaster, t.Dressed, cross, 0.18f, iberian ? 0 : seed % 3 == 0 ? 1 : 3);
            if (!m.Near) return m.Mesh;
            uint body = Times(t.Dressed, 0.86f);
            float at = cross * 0.66f;
            m.Beam(KitMaterial.Plaster, body, new(0, at - 0.72f, 0.13f), new(0, at - 0.02f, 0.15f), 0.13f, 0.10f, true, Vector3.UnitZ);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Plaster, body, new(s * 0.03f, at - 0.05f, 0.14f), new(s * cross * 0.26f, at + 0.06f, 0.12f), 0.055f, 0.055f);
            m.Block(KitMaterial.Plaster, body, 0.02f, at, 0.16f, 0.10f, 0.14f, 0.11f, Sides.None);
        }
        return m.Mesh;
    }
}
