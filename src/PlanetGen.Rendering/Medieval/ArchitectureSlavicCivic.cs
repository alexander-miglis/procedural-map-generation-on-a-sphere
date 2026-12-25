// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What stands by the road and on the square: roofed crosses, shrines, garden houses, and the golden gate.
public static partial class Architecture
{
    // ---- Wayside cross ----------------------------------------------------------------------------

    /// <summary>A little roof of two boarded slopes over x = 0, its ridge along z, open below.</summary>
    private static void SlavicHood(Mason m, float x, float y, float hw, float rise, float z0, float z1, SlavicSkin skin, uint edge)
    {
        const float thick = 0.06f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector3 lo0 = new(x + s * hw, y, z0), lo1 = new(x + s * hw, y, z1), hi0 = new(x, y + rise, z0), hi1 = new(x, y + rise, z1), up = Vector3.UnitY * (m.Far ? 0 : thick);
            // Turned over for the other side, so that both face outwards.
            void Face(KitMaterial material, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 grain)
            {
                if (s > 0) m.Quad(material, tint, a, b, c, d, grain); else m.Quad(material, tint, d, c, b, a, grain);
            }
            Face(skin.Material, skin.Tint, lo1 + up, lo0 + up, hi0 + up, hi1 + up, hi0 - lo0);
            Face(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), lo0, lo1, hi1, hi0, hi0 - lo0);
            if (m.Far) continue;
            Face(SlavicPaintwork, edge, lo1, lo0, lo0 + up, lo1 + up, Vector3.UnitZ);
            Face(SlavicPaintwork, edge, hi1, lo1, lo1 + up, hi1 + up, Vector3.UnitX);
            Face(SlavicPaintwork, edge, lo0, hi0, hi0 + up, lo0 + up, Vector3.UnitX);
        }
    }

    /// <summary>A low picket fence round a holy place, open for a step in the middle of its front.</summary>
    private static void SlavicPickets(Mason m, float half, float gap, float h, uint tint)
    {
        if (m.Far) return;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half);
            foreach (int t in (ReadOnlySpan<int>)(s == 0 ? [-1, 1] : [0]))
            {
                float a = t > 0 ? gap : -half + 0.06f, b = t < 0 ? -gap : half - 0.06f;
                foreach (float y in (ReadOnlySpan<float>)[h * 0.32f, h * 0.76f]) m.Beam(KitMaterial.Timber, tint, f.At(a, y, -0.05f), f.At(b, y, -0.05f), 0.05f, 0.07f, false);
                if (t != 0) m.Block(KitMaterial.Timber, tint, f.At(t * gap, 0).X, 0, f.At(0, 0, -0.05f).Z, 0.12f, h + 0.15f, 0.12f);
                int count = Math.Max(1, (int)((b - a) / 0.27f));
                for (int i = 0; i < count && m.Near; i++)
                {
                    float x = a + (b - a) * (i + 0.5f) / count;
                    Vector3 l = f.At(x - 0.05f, 0.06f), r = f.At(x + 0.05f, 0.06f), up = Vector3.UnitY * (h - 0.16f), tip = f.At(x, h);
                    m.Poly(KitMaterial.Planks, tint, [l, r, r + up, tip, l + up]);
                    m.Poly(KitMaterial.Planks, tint, [r, l, l + up, tip, r + up]);
                }
            }
            Vector3 corner = f.At(-half, 0);
            m.Block(KitMaterial.Timber, tint, corner.X, 0, corner.Z, 0.13f, h + 0.18f, 0.13f, Sides.Bottom);
        }
    }

    /// <summary>A flat shape cut from stone or board and stood up in the plane of a facade. Convex, counter-clockwise from the front.</summary>
    private static void SlavicCut(Mason m, in Facade f, KitMaterial material, uint tint, float z0, float z1, ReadOnlySpan<Vector2> shape)
    {
        int n = shape.Length;
        var front = new Vector3[n];
        var back = new Vector3[n];
        for (int i = 0; i < n; i++) { front[i] = f.At(shape[i], z1); back[n - 1 - i] = f.At(shape[i], z0); }
        m.Poly(material, tint, front);
        m.Poly(material, tint, back);
        for (int i = 0; i < n; i++) { Vector2 a = shape[i], b = shape[(i + 1) % n]; m.Quad(material, Times(tint, 0.9f), f.At(a, z1), f.At(a, z0), f.At(b, z0), f.At(b, z1)); }
    }

    /// <summary>
    /// What stands at a crossroads: 0 a wooden cross with a slanting foot-bar under a roof of boards, 1 a pillar
    /// of brick with icons under a tent and an onion, 2 a carved post with a little house for the icon, 3 a
    /// cross of white stone in a ring, as before Novgorod.
    /// </summary>
    private static KitMesh SlavicWaysideCross(int seed, int lod)
    {
        var rng = new Rng(seed * 1667 + 5);
        var m = new Mason("slavic wayside cross", seed, lod);
        SlavicSkin scales = SlavicShingle(rng);
        SlavicLook look = SlavicPainted(rng) with { Roof = scales };
        SlavicCoat c = SlavicChurchCoat(rng, Chance(rng, 0.5f)) with { Roof = scales };
        var front = new Facade(Vector3.Zero, Vector3.UnitX);
        uint wood = Times(look.Log, 0.95f), stone = Stone(rng);
        // One looks down on these, so their little crosses have to be closed on top.
        void Tip(float z, float y)
        {
            const float t = 0.0193f;
            if (m.Near) m.Quad(KitMaterial.Plaster, SlavicGoldTint, new(-t, y + 0.65f, z + t), new(t, y + 0.65f, z + t), new(t, y + 0.65f, z - t), new(-t, y + 0.65f, z - t));
        }
        switch (seed % 4)
        {
            case 0:
            {
                float h = Draw(rng, 3.9f, 4.5f), arm = Draw(rng, 0.95f, 1.15f), at = h * 0.70f;
                m.Lathe(KitMaterial.Rubble, stone, 0, 0, m.Pick(9, 7, 5), [new(1.15f, 0), new(1.0f, 0.28f), new(0.42f, 0.48f), new(0.05f, 0.5f)], true);
                m.Block(KitMaterial.Timber, wood, 0, 0, 0, 0.27f, h, 0.21f, Sides.Bottom);
                m.Box(KitMaterial.Timber, wood, new(-arm, at, -0.09f), new(arm, at + 0.23f, 0.09f), Sides.None, Vector3.UnitX);
                m.Beam(KitMaterial.Timber, wood, new(-0.50f, h * 0.45f, 0), new(0.50f, h * 0.38f, 0), 0.16f, 0.16f);
                if (!m.Far) m.Box(KitMaterial.Timber, wood, new(-0.40f, h * 0.84f, -0.08f), new(0.40f, h * 0.84f + 0.17f, 0.08f), Sides.None, Vector3.UnitX);
                float eave = h * 0.86f, hw = arm + 0.32f;
                SlavicHood(m, 0, eave, hw, h + 0.12f - eave, -0.36f, 0.36f, scales, look.Accent);
                if (m.Near)
                {
                    // The verge is sawn to teeth, front and back.
                    for (int s = -1; s <= 1; s += 2)
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i / 6f, b = (i + 1) / 6f, up = h + 0.12f - eave;
                            Vector3 P(float t, float z, float down) => new(s * hw * (1 - t), eave + up * t - down, z);
                            foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                            {
                                Vector3 p = P(a, e * 0.352f, 0), q = P(b, e * 0.352f, 0), r = P((a + b) / 2, e * 0.352f, 0.17f);
                                m.Poly(SlavicPaintwork, look.Paint, [p, q, r]);
                                m.Poly(SlavicPaintwork, look.Paint, [r, q, p]);
                            }
                        }
                }
                // The board on which the icon is painted.
                if (!m.Far) m.Box(KitMaterial.Planks, wood, new(-0.36f, at - 0.40f, 0.07f), new(0.36f, at + 0.64f, 0.115f), Sides.None);
                SlavicIcon(m, new Facade(new(0, 0, 0.112f), Vector3.UnitX), at - 0.32f, 0.5f, 0.85f, c with { TrimWork = SlavicPaintwork, Trim = look.Accent });
                // An embroidered cloth hangs over the arms.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    for (int e = 0; e < 2 && m.Near; e++)
                    {
                        float z = e == 0 ? 0.11f : -0.11f, x = s * arm * 0.68f, low = at - 0.55f;
                        m.Both(KitMaterial.Plaster, White, new(x - 0.12f, low, z), new(x + 0.12f, low, z), new(x + 0.12f, at + 0.24f, z), new(x - 0.12f, at + 0.24f, z));
                        foreach (float y in (ReadOnlySpan<float>)[0.05f, 0.21f])
                            m.Both(KitMaterial.Plaster, Rgb(0.72f, 0.12f, 0.10f), new(x - 0.12f, low + y, z + MathF.Sign(z) * 0.012f), new(x + 0.12f, low + y, z + MathF.Sign(z) * 0.012f), new(x + 0.12f, low + y + 0.1f, z + MathF.Sign(z) * 0.012f), new(x - 0.12f, low + y + 0.1f, z + MathF.Sign(z) * 0.012f));
                    }
                SlavicPickets(m, 1.65f, 0.45f, 0.85f, Times(look.Log, 0.9f));
                break;
            }
            case 1:
            {
                float half = Draw(rng, 0.62f, 0.72f), foot = Draw(rng, 1.0f, 1.3f), h = foot + Draw(rng, 1.7f, 2.0f);
                m.Block(KitMaterial.Ashlar, stone, 0, 0, 0, half * 2 + 1.3f, 0.2f, half * 2 + 1.3f);
                m.Block(KitMaterial.Ashlar, stone, 0, m.Far ? 0 : 0.2f, 0, half * 2 + 0.75f, m.Far ? 0.4f : 0.2f, half * 2 + 0.75f, m.Far ? Sides.Bottom : Sides.Bottom);
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -half - 0.12f, half + 0.12f, -half - 0.12f, half + 0.12f, 0.4f), g = Facade.Around(s, -half, half, -half, half, foot);
                    m.Wall(f, 2 * half + 0.24f, foot - 0.4f, [], c.Wall, c.Tint, false);
                    m.Wall(g, 2 * half, h - foot, [], c.Wall, c.Tint);
                    if (m.Far && s == 0) m.Both(KitMaterial.Plaster, SlavicGoldTint, g.At(-half * 0.48f, 0.2f, 0.02f), g.At(half * 0.48f, 0.2f, 0.02f), g.At(half * 0.48f, h - foot - 0.6f, 0.02f), g.At(-half * 0.48f, h - foot - 0.6f, 0.02f));
                    if (m.Far) continue;
                    SlavicCourse(m, f, half + 0.12f, foot - 0.56f, 0.16f, 0.09f, c, s % 2 == 0);
                    SlavicCourse(m, g, half, h - foot - 0.2f, 0.2f, 0.13f, c, s % 2 == 0);
                    if (s == 0 || s != 2 && m.Near) SlavicIcon(m, new Facade(g.At(0, 0, m.Near ? 0.012f : -0.007f), g.Right), 0.2f, half * 0.95f, h - foot - 0.62f, c);
                    if (m.Middle && s == 0)
                    {
                        // Seen along the wall the icon has to have a back.
                        float x = half * 0.95f * 0.56f, y0 = 0.2f, y1 = h - foot - 0.42f - half * 0.95f * 0.55f;
                        m.Quad(c.TrimWork, c.Trim, g.At(x, y0, 0.011f), g.At(-x, y0, 0.011f), g.At(-x, y1, 0.011f), g.At(x, y1, 0.011f));
                    }
                    if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, g, t * (half - 0.09f) - 0.08f, t * (half - 0.09f) + 0.08f, 0, h - foot - 0.2f, 0.06f, c, t);
                    SlavicKokoshnik(m, new Facade(g.At(0, h - foot + 0.012f), g.Right), 0, 0, half * 1.7f, half * 1.0f, SlavicArch.Keel, half * 0.36f, c, c.Tint);
                }
                // The step between the foot and the pillar, and the top under the tent.
                m.Quad(c.TrimWork, c.Trim, new(-half - 0.12f, foot, half + 0.12f), new(half + 0.12f, foot, half + 0.12f), new(half + 0.12f, foot, -half - 0.12f), new(-half - 0.12f, foot, -half - 0.12f));
                m.Quad(c.TrimWork, c.Trim, new(-half, h, half), new(half, h, half), new(half, h, -half), new(-half, h, -half));
                float flat = half * 0.72f, k = 1 / MathF.Cos(MathF.PI / 8), up = h + half * 0.75f, tent = Draw(rng, 1.7f, 2.2f);
                m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(flat * k, h), new(flat * k, up)], false, 0.5f);
                m.Lathe(scales.Material, scales.Tint, 0, 0, 8, m.Far ? [new(flat * k, up), new(0.02f, up + tent + 0.2f)] : [new((flat - 0.05f) * k, up - 0.02f), new((flat + 0.14f) * k, up - 0.03f), new((flat + 0.14f) * k, up + 0.03f), new(0.1f, up + tent)], false, 0.5f);
                Tip(0, SlavicPoppy(m, 0, up + tent - 0.55f, 0, 0.21f, 0.6f, look, SlavicGold));
                // A lamp burns before the icon.
                m.Anchor("torch", new(0, foot + 0.35f, half + 0.3f), Vector3.UnitZ);
                if (m.Near)
                {
                    m.Beam(KitMaterial.Iron, White, new(0, foot + 0.1f, half + 0.1f), new(0, foot + 0.1f, half + 0.34f), 0.04f, 0.04f);
                    m.Lathe(KitMaterial.Plaster, Rgb(0.75f, 0.18f, 0.12f), 0, half + 0.3f, 6, [new(0.03f, foot + 0.12f), new(0.08f, foot + 0.2f), new(0.06f, foot + 0.3f), new(0.02f, foot + 0.301f)]);
                }
                break;
            }
            case 2:
            {
                float h = Draw(rng, 1.9f, 2.4f), w = Draw(rng, 0.44f, 0.52f), box = Draw(rng, 0.95f, 1.1f), top = h + box;
                m.Lathe(KitMaterial.Rubble, stone, 0, 0, m.Pick(9, 7, 5), [new(0.95f, 0), new(0.8f, 0.22f), new(0.36f, 0.36f), new(0.05f, 0.38f)], true);
                if (m.Far) m.Block(KitMaterial.Timber, wood, 0, 0, 0, 0.3f, h, 0.3f, Sides.Bottom | Sides.Top); else SlavicPost(m, 0, 0, 0.1f, h - 0.1f, 0.17f, look.Paint == White ? wood : look.Paint);
                // The house of the icon: a box with an open front, on brackets.
                float ridge = top - 0.13f + w * 1.5f, eaves = top - 0.13f + w * 1.5f * 0.34f / (w + 0.34f);
                m.Box(KitMaterial.Planks, wood, new(-w, h, -w * 0.8f), new(w, eaves, w * 0.8f), Sides.Top);
                var face = new Facade(new(0, 0, w * 0.8f), Vector3.UnitX);
                m.Quad(KitMaterial.Iron, Rgb(0.30f, 0.24f, 0.22f), face.At(-w + 0.09f, h + 0.1f, 0.012f), face.At(w - 0.09f, h + 0.1f, 0.012f), face.At(w - 0.09f, top - 0.06f, 0.012f), face.At(-w + 0.09f, top - 0.06f, 0.012f));
                SlavicIcon(m, new Facade(face.At(0, 0, 0.014f), Vector3.UnitX), h + 0.14f, w * 0.95f, box * 0.74f, c with { TrimWork = SlavicPaintwork, Trim = look.Accent });
                if (m.Far) m.Quad(KitMaterial.Plaster, SlavicGoldTint, face.At(-w * 0.45f, h + 0.16f, 0.03f), face.At(w * 0.45f, h + 0.16f, 0.03f), face.At(w * 0.45f, h + box * 0.8f, 0.03f), face.At(-w * 0.45f, h + box * 0.8f, 0.03f));
                if (m.Near)
                {
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        m.Beam(KitMaterial.Timber, wood, new(s * 0.1f, h - 0.55f, 0), new(s * w * 0.9f, h + 0.02f, 0), 0.1f, 0.12f, false);
                        SlavicPost(m, s * (w + 0.02f), w * 0.8f + 0.12f, h, eaves + 0.02f - h, 0.05f, look.Paint);
                        m.Beam(KitMaterial.Timber, wood, new(0, h - 0.5f, s * 0.1f), new(0, h + 0.02f, s * w * 0.7f), 0.1f, 0.12f, false);
                    }
                    m.Box(KitMaterial.Planks, wood, new(-w - 0.1f, h - 0.06f, -w * 0.8f - 0.06f), new(w + 0.1f, h, w * 0.8f + 0.2f), Sides.None, Vector3.UnitX);
                }
                SlavicHood(m, 0, top - 0.12f, w + 0.34f, w * 1.5f, -w * 0.8f - 0.2f, w * 0.8f + 0.34f, scales, look.Accent);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector3 a = new(-w, eaves, s * w * 0.8f), b = new(w, eaves, s * w * 0.8f), p = new(0, ridge, s * w * 0.8f);
                    m.Poly(KitMaterial.Planks, wood, s > 0 ? [a, b, p] : [b, a, p]);
                }
                Tip(0.05f, SlavicPoppy(m, 0, top - 0.2f + w * 1.5f, 0.05f, 0.2f, 0.25f, look, Chance(rng, 0.5f) ? SlavicGold : scales));
                m.Anchor("torch", new(0, h + 0.3f, w * 0.8f + 0.2f), Vector3.UnitZ);
                SlavicPickets(m, 1.5f, 0.4f, 0.8f, Times(look.Log, 0.9f));
                break;
            }
            default:
            {
                float h = Draw(rng, 2.7f, 3.2f), arm = Draw(rng, 0.85f, 1.0f), y = h * 0.66f, z = 0.15f;
                uint pale = Times(stone, 1);
                for (int i = 0; i < 3; i++)
                {
                    float r = 1.75f - i * 0.42f;
                    if (m.Far && i == 1) continue;
                    m.Block(KitMaterial.Ashlar, Times(pale, 1 - i * 0.03f), 0, m.Far ? 0 : i * 0.2f, 0, r * 2, m.Far ? 0.2f + i * 0.2f : 0.2f, r * 2);
                }
                var f = new Facade(new(0, 0.5f, 0), Vector3.UnitX);
                float mid = y - 0.5f, n = 0.15f, wide = 0.30f;
                // Four arms that widen outwards, and a ring that ties them together.
                SlavicCut(m, f, KitMaterial.Ashlar, pale, -z, z, [new(-wide, 0), new(wide, 0), new(n, mid), new(-n, mid)]);
                SlavicCut(m, f, KitMaterial.Ashlar, pale, -z, z, [new(-n, mid), new(n, mid), new(wide, h - 0.5f), new(-wide, h - 0.5f)]);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    SlavicCut(m, f, KitMaterial.Ashlar, pale, -z, z, s > 0 ? [new(n, mid - n), new(arm, mid - wide), new(arm, mid + wide), new(n, mid + n)] : [new(-arm, mid - wide), new(-n, mid - n), new(-n, mid + n), new(-arm, mid + wide)]);
                int parts = m.Pick(16, 8, 0);
                float r0 = arm * 0.60f, r1 = arm * 0.80f, d = 0.10f;
                for (int i = 0; i < parts; i++)
                {
                    float a = MathF.Tau * i / parts, b = MathF.Tau * (i + 1) / parts;
                    Vector2 At(float t, float r) => new(MathF.Cos(t) * r, mid + MathF.Sin(t) * r);
                    m.Quad(KitMaterial.Ashlar, pale, f.At(At(a, r0), d), f.At(At(a, r1), d), f.At(At(b, r1), d), f.At(At(b, r0), d));
                    m.Quad(KitMaterial.Ashlar, pale, f.At(At(a, r1), -d), f.At(At(a, r0), -d), f.At(At(b, r0), -d), f.At(At(b, r1), -d));
                    m.Quad(KitMaterial.Ashlar, Times(pale, 0.9f), f.At(At(a, r1), d), f.At(At(a, r1), -d), f.At(At(b, r1), -d), f.At(At(b, r1), d));
                    m.Quad(KitMaterial.Ashlar, Times(pale, 0.9f), f.At(At(b, r0), d), f.At(At(b, r0), -d), f.At(At(a, r0), -d), f.At(At(a, r0), d));
                }
                // The Orthodox cross cut into it, filled with red.
                if (!m.Far)
                {
                    uint red = Rgb(0.60f, 0.24f, 0.18f);
                    void Mark(float x0, float y0, float x1, float y1) => m.Quad(KitMaterial.Plaster, red, f.At(x0, y0, z + 0.012f), f.At(x1, y0, z + 0.012f), f.At(x1, y1, z + 0.012f), f.At(x0, y1, z + 0.012f));
                    Mark(-0.035f, mid * 0.35f, 0.035f, mid - 0.04f);
                    Mark(-0.035f, mid + 0.04f, 0.035f, h - 0.68f);
                    Mark(-arm * 0.82f, mid - 0.04f, arm * 0.82f, mid + 0.04f);
                    Mark(-0.13f, mid + (h - 0.5f - mid) * 0.52f, 0.13f, mid + (h - 0.5f - mid) * 0.52f + 0.06f);
                    if (m.Near) m.Quad(KitMaterial.Plaster, red, f.At(-0.15f, mid * 0.60f, z + 0.014f), f.At(0.15f, mid * 0.52f, z + 0.014f), f.At(0.15f, mid * 0.57f, z + 0.014f), f.At(-0.15f, mid * 0.65f, z + 0.014f));
                }
                SlavicHood(m, 0, h - 0.16f, 0.62f, 0.45f, -0.32f, 0.32f, scales, look.Accent);
                break;
            }
        }
        m.Mesh.Footprint = new(2, 2);
        return m.Mesh;
    }

    // ---- Pavilion ---------------------------------------------------------------------------------

    /// <summary>
    /// The open body of a garden house: a deck, turned posts with keeled boards between them, a balustrade that
    /// leaves the front open, a ceiling.
    /// </summary>
    /// <param name="sides">Four, with three bays each, or eight with one.</param>
    /// <param name="flat">From the middle to the posts of a side.</param>
    /// <param name="eaves">How far from the middle the far model of the roof reaches, which the ceiling has to close; 0 if it has a bottom of its own.</param>
    private static void SlavicArbour(Mason m, int sides, float flat, float deck, float h, in SlavicLook look, float eaves)
    {
        SlavicLook l = look;
        float k = 1 / MathF.Cos(MathF.PI / sides), reach = flat + 0.32f, wide = 2 * flat * MathF.Tan(MathF.PI / sides), top = deck + h;
        m.Lathe(look.Base, look.BaseTint, 0, 0, sides, [new((reach - 0.06f) * k, 0), new((reach - 0.06f) * k, deck - (m.Far ? 0 : 0.12f))], false, 0.5f);
        m.Lathe(KitMaterial.Planks, look.Log, 0, 0, sides, m.Far ? [new((reach - 0.06f) * k, deck), new(0.05f, deck + 0.001f)] : [new((reach - 0.08f) * k, deck - 0.12f), new(reach * k, deck - 0.12f), new(reach * k, deck), new(0.05f, deck + 0.001f)], false, 0.5f);
        int bays = sides == 4 ? 3 : 1;
        float bay = wide / bays;
        for (int i = 0; i < sides; i++)
        {
            Facade f = SlavicFacet(0, deck, 0, flat, MathF.Tau * i / sides);
            Facade g = f;
            for (int b = 0; b < bays; b++)
            {
                float x0 = -wide / 2 + b * bay, x1 = x0 + bay, mid = (x0 + x1) / 2;
                Vector3 at = f.At(x0, 0);
                if (!m.Far) SlavicPost(m, at.X, at.Z, deck, h, 0.115f, look.Paint);
                else if (b == 0) m.Block(SlavicPaintwork, look.Paint, at.X, deck, at.Z, 0.24f, h, 0.24f, Sides.Top | Sides.Bottom);
                // The boards under the eaves are sawn to a keel.
                if (!m.Far)
                {
                    // The boards reach a finger past their edging, or its back would show.
                    Vector2[] edging = SlavicCurve(SlavicArch.Keel, bay - 0.2f, Math.Min(0.72f, bay * 0.42f), m.Pick(4, 2, 1)), curve = m.Near ? SlavicOutside(edging, -0.012f) : edging;
                    float spring = h - 0.16f - curve[curve.Length / 2].Y;
                    for (int e = 0; e + 1 < curve.Length; e++)
                    {
                        Vector2 p = curve[e] + new Vector2(mid, spring), q = curve[e + 1] + new Vector2(mid, spring);
                        m.Both(SlavicPaintwork, l.Accent, g.At(q), g.At(p), g.At(p.X, h), g.At(q.X, h));
                    }
                    // Between the foot of the keel and the post.
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float post = mid + e * bay / 2, foot = mid + e * (bay / 2 - 0.112f), a = Math.Min(post, foot), z = Math.Max(post, foot);
                        if (m.Near) m.Both(SlavicPaintwork, l.Accent, g.At(a, spring - 0.03f), g.At(z, spring - 0.03f), g.At(z, h), g.At(a, h));
                    }
                    if (m.Near) SlavicMould(m, f, SlavicLegs(edging, mid, spring, spring - 0.02f), 0.06f, 0.05f, SlavicPaintwork, look.Paint, 0.01f, 1);
                }
                if (i == 0 && b == bays / 2) continue;
                if (m.Far) continue;
                // The balustrade, sawn boards under a rail.
                m.Beam(SlavicPaintwork, look.Paint, f.At(x0 + 0.08f, 0.92f), f.At(x1 - 0.08f, 0.92f), 0.12f, 0.08f, false);
                if (m.Middle) { m.Both(SlavicPaintwork, Times(look.Accent, 0.95f), f.At(x0, 0.12f), f.At(x1, 0.12f), f.At(x1, 0.88f), f.At(x0, 0.88f)); continue; }
                m.Beam(SlavicPaintwork, look.Paint, f.At(x0 + 0.08f, 0.14f), f.At(x1 - 0.08f, 0.14f), 0.08f, 0.06f, false);
                int count = Math.Max(3, (int)(bay / 0.3f));
                for (int j = 0; j < count; j++)
                {
                    float x = x0 + 0.1f + (bay - 0.2f) * (j + 0.5f) / count;
                    m.Both(SlavicPaintwork, j % 2 == 0 ? l.Accent : l.Paint, f.At(x - 0.08f, 0.16f), f.At(x + 0.08f, 0.16f), f.At(x + 0.05f, 0.89f), f.At(x - 0.05f, 0.89f));
                }
                // A bench along it; at the corners it makes room for the next one.
                float room = sides != 4 ? 0.24f : i % 2 == 1 ? 0.54f : 0.12f, from = -bay / 2 + (b == bays - 1 ? room : 0.12f), to = bay / 2 - (b == 0 ? room : 0.12f);
                m.Slab(new Facade(f.At(mid, 0, -0.1f), -f.Right), KitMaterial.Planks, look.Log, from, to, 0.42f, 0.48f, 0.42f, f.Right);
                m.Quad(KitMaterial.Planks, look.Log, f.At(mid - to, 0.42f, -0.1f), f.At(mid - from, 0.42f, -0.1f), f.At(mid - from, 0.48f, -0.1f), f.At(mid - to, 0.48f, -0.1f), f.Right);
            }
            if (m.Far) m.Both(SlavicPaintwork, look.Accent, f.At(-wide / 2, h - 0.45f), f.At(wide / 2, h - 0.45f), f.At(wide / 2, h), f.At(-wide / 2, h));
        }
        // The ceiling, and a beam all round on which the roof lies.
        if (!m.Far || eaves > 0) m.Lathe(KitMaterial.Planks, Rgb(0.72f, 0.62f, 0.5f), 0, 0, sides, m.Far ? [new(0.05f, top - 0.011f), new(eaves * k, top)] : [new(0.05f, top - 0.011f), new((flat + 0.09f) * k, top - 0.01f)], false, 0.5f);
        if (!m.Far) m.Lathe(SlavicPaintwork, look.Paint, 0, 0, sides, [new((flat + 0.09f) * k, top - 0.01f), new((flat + 0.09f) * k, top + 0.16f)], false, 0.5f);
        // Steps to the front.
        int steps = m.Far ? 0 : Math.Max(1, (int)MathF.Round(deck / 0.2f) - 1);
        float way = sides == 4 ? bay * 0.5f : wide * 0.36f, face = reach - 0.02f;
        for (int i = 0; i < steps; i++) m.Box(KitMaterial.Planks, Times(look.Log, 0.92f), new(-way, 0, face + i * 0.28f), new(way, deck * (steps - i) / (steps + 1), face + (i + 1) * 0.28f), Sides.Bottom | Sides.Back, Vector3.UnitX);
        if (!m.Near) return;
        // A round table inside.
        m.Lathe(KitMaterial.Planks, look.Log, 0, 0, 10, [new(0.3f, deck), new(0.1f, deck + 0.25f), new(0.12f, deck + 0.72f), new(0.75f, deck + 0.73f), new(0.75f, deck + 0.8f), new(0.03f, deck + 0.801f)]);
    }

    /// <summary>
    /// A garden house of carved and painted wood: 0 eight sides under a tent, 1 four barrel gables crossed under
    /// an onion, 2 a bellied roof with a gilded apple, 3 an octagon with a lantern and two roofs.
    /// </summary>
    private static KitMesh SlavicPavilion(int seed, int lod)
    {
        var rng = new Rng(seed * 1723 + 13);
        var m = new Mason("slavic pavilion", seed, lod);
        SlavicSkin roof = Chance(rng, 0.5f) ? SlavicShingle(rng) : new(KitMaterial.Plaster, Choose(rng, [Rgb(0.26f, 0.50f, 0.38f), Rgb(0.60f, 0.24f, 0.18f), Rgb(0.24f, 0.40f, 0.62f)]));
        SlavicLook look = SlavicPainted(rng) with { Roof = roof };
        SlavicSkin top = Chance(rng, 0.6f) ? SlavicGold : roof;
        float deck = Draw(rng, 0.45f, 0.75f), h = Draw(rng, 2.7f, 3.0f), y = deck + h;
        SlavicCoat c = new(KitMaterial.Planks, look.Log, SlavicPaintwork, look.Paint, roof, top, top);
        switch (seed % 4)
        {
            case 0:
                SlavicArbour(m, 8, 2.95f, deck, h, look, 0);
                SlavicTent(m, 0, y + (m.Far ? 0.05f : 0.12f), 0, 3.0f, Draw(rng, 4.6f, 6.0f), c, roof, 0, true, top, 0.5f);
                break;
            case 1:
            {
                const float half = 2.7f;
                SlavicArbour(m, 4, half, deck, h, look, half + 0.085f);
                float rise = Draw(rng, 2.7f, 3.2f);
                // From near the roof bulges past its gables; the far one is flat there and takes the colour of the roof.
                uint field = !m.Far ? look.Accent : roof.Material == KitMaterial.Plaster ? roof.Tint : Rgb(0.55f, 0.57f, 0.60f);
                for (int s = 0; s < 2; s++)
                {
                    using var at = m.At(0, 0, 0, s * QuarterTurn);
                    // The second a hair lower, or their ridges would lie in one another.
                    SlavicBarrelRoof(m, 2 * half + 0.17f, y + (m.Far ? 0 : 0.14f - s * 0.012f), -half - 0.085f, half + 0.085f, rise - s * 0.02f, SlavicArch.Barrel, look, field, false, 0.35f);
                }
                SlavicPoppy(m, 0, y + rise - 0.45f, 0, 0.72f, 0.9f, look, top);
                break;
            }
            case 2:
            {
                const float half = 2.75f;
                SlavicArbour(m, 4, half, deck, h, look, half + 0.085f);
                float rise = Draw(rng, 3.2f, 4.0f);
                SlavicKub(m, 0, y + (m.Far ? 0 : 0.14f), 0, half + 0.085f, half + 0.085f, rise, roof);
                if (m.Far) SlavicTurned(m, top, 0, y + rise - 0.3f, 0, 4, [new(0.2f, 0), new(0.3f, 0.5f), new(0, 1.2f)]);
                SlavicApple(m, 0, y + rise + 0.1f, 0, 0.24f);
                break;
            }
            default:
            {
                float flat = 2.95f, k = 1 / MathF.Cos(MathF.PI / 8), inner = 1.25f, low = y + 1.5f, up = low + 1.1f, tent = Draw(rng, 2.6f, 3.4f);
                SlavicArbour(m, 8, flat, deck, h, look, 0);
                m.Lathe(roof.Material, roof.Tint, 0, 0, 8, m.Far ? [new(0.05f, y - 0.01f), new((flat + 0.4f) * k, y), new((inner - 0.03f) * k, low)] : [new((flat - 0.1f) * k, y + 0.12f), new((flat + 0.55f) * k, y - 0.02f), new((flat + 0.55f) * k, y + 0.08f), new(flat * 0.75f * k, y + 0.72f), new((inner - 0.03f) * k, low)], false, 0.5f);
                m.Lathe(SlavicPaintwork, look.Accent, 0, 0, 8, [new((inner - 0.03f) * k, low - 0.1f), new((inner - 0.03f) * k, up)], false, 0.5f);
                for (int i = 0; i < 8; i++) SlavicPane(m, SlavicFacet(0, low, 0, inner - 0.03f, MathF.Tau * i / 8), 0, 0.28f, 0.42f, 0.55f, look);
                m.Lathe(roof.Material, roof.Tint, 0, 0, 8, m.Far ? [new(0.05f, up - 0.01f), new((inner + 0.25f) * k, up), new(0.02f, up + tent + 0.3f)] : [new((inner - 0.1f) * k, up - 0.02f), new((inner + 0.32f) * k, up - 0.06f), new((inner + 0.32f) * k, up + 0.03f), new(inner * 0.8f * k, up + 0.5f), new(0.2f, up + tent)], false, 0.5f);
                SlavicPoppy(m, 0, up + tent - 0.15f, 0, 0.38f, 0.4f, look, top);
                break;
            }
        }
        m.Mesh.Footprint = new(3.8f, 3.8f);
        return m.Mesh;
    }

    // ---- The golden gate --------------------------------------------------------------------------

    /// <summary>
    /// A gateway one can walk through, with a parapet or a row of keels on top and a small domed church on it.
    /// </summary>
    /// <param name="half">Half the width of the block, <paramref name="deep"/> half its depth.</param>
    /// <param name="gate">Width of the arch, <paramref name="high"/> its height.</param>
    /// <param name="church">Half the width of the church on top; 0 for a single dome.</param>
    private static void SlavicGoldenGate(Mason m, float zc, float half, float deep, float h, float gate, float high, float church, float storey, SlavicArch kind, SlavicHat hat, SlavicSkin dome, in SlavicCoat c, bool merlons)
    {
        var arch = new Opening(0, 0, gate, high, Head.Round, Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0, Depth = 2 * deep };
        float side = (half + gate / 2) / 2;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, zc - deep, zc + deep);
            float w = s % 2 == 0 ? 2 * half : 2 * deep;
            m.Wall(f, w, h, s switch { 0 => [arch], 2 => [arch with { Depth = 0 }], _ => [] }, c.Wall, c.Tint);
            if (m.Far && church <= 0) continue;
            if (m.Far) { m.Quad(c.TrimWork, c.Trim, f.At(-w / 2, h - 0.45f, 0.02f), f.At(w / 2, h - 0.45f, 0.02f), f.At(w / 2, h, 0.02f), f.At(-w / 2, h, 0.02f)); continue; }
            SlavicCourse(m, f, w / 2, h - 0.4f, 0.4f, 0.28f, c, s % 2 == 0);
            if (s != 2) SlavicTeeth(m, f, -w / 2 + 0.1f, w / 2 - 0.1f, h - 0.78f, 0.36f, c.TrimWork, c.Trim);
            if (m.Near || s == 0 || church > 0) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, f, t * (w / 2 - 0.36f) - 0.35f, t * (w / 2 - 0.36f) + 0.35f, 0, h - 0.4f, 0.18f, c, t);
            if (s % 2 == 1) { SlavicNiche(m, f, 0, h * 0.42f, deep * 0.7f, h * 0.36f, kind, c, true, true); continue; }
            // The arch steps back in rings; above it an icon, beside it blind arches in two rows.
            SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Round, gate + 0.02f, gate / 2 + 0.01f, m.Pick(6, 3, 1)), 0, high - gate / 2, 0), 0.42f, 0.24f, c.TrimWork, c.Trim);
            if (s == 2) continue;
            if (m.Near) SlavicMould(m, f, SlavicLegs(SlavicCurve(kind == SlavicArch.Round ? SlavicArch.Round : SlavicArch.Keel, gate + 1.5f, gate / 2 + 0.9f, 6), 0, high - gate / 2, 0), 0.32f, 0.42f, c.Wall, Times(c.Tint, 0.92f));
            float room = half - gate / 2 - 1.5f;
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                if (room < 0.7f) break;
                float x = t * (gate / 2 + 0.75f + room / 2);
                SlavicNiche(m, f, x, 0.8f, Math.Min(1.5f, room * 0.8f), h * 0.36f, kind, c);
                SlavicNiche(m, f, x, h * 0.36f + 1.4f, Math.Min(1.3f, room * 0.7f), h * 0.32f, kind, c, true, true);
            }
        }
        var front = new Facade(new(0, 0, zc + deep), Vector3.UnitX);
        if (h - high > 2.2f) SlavicIcon(m, front, high + 0.55f, 1.1f, h - high - 1.2f, c);
        foreach (int t in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Anchor("window", front.At(t * side, h * 0.55f, 0.1f), Vector3.UnitZ);
            m.Anchor("torch", new(t * (gate / 2 + 0.55f), 2.6f, zc + deep + 0.45f), Vector3.UnitZ);
            if (m.Near) m.Beam(KitMaterial.Iron, White, new(t * (gate / 2 + 0.55f), 2.1f, zc + deep + 0.2f), new(t * (gate / 2 + 0.55f), 2.5f, zc + deep + 0.45f), 0.07f, 0.07f);
        }
        // The gilded leaves stand open against the sides of the passage.
        if (!m.Far)
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = t * (gate / 2 - 0.12f), z1 = zc + deep - 0.5f, z0 = Math.Max(zc - deep + 0.4f, z1 - gate * 0.48f), up = high - gate / 2 - 0.1f;
                var leaf = new Facade(new(x, 0, (z0 + z1) / 2), new(0, 0, t));
                float w = z1 - z0;
                m.Slab(leaf, KitMaterial.Planks, Rgb(0.8f, 0.6f, 0.4f), -w / 2, w / 2, 0.05f, up, 0.012f, default, -0.12f);
                int from = m.Mesh.Vertices.Count;
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < m.Pick(4, 2, 0); j++)
                    {
                        float rows = m.Pick(4, 2, 1), a = -w / 2 + w * (i + 0.09f) / 2, b = -w / 2 + w * (i + 0.91f) / 2, lo = 0.05f + (up - 0.05f) * (j + 0.07f) / rows, hi = 0.05f + (up - 0.05f) * (j + 0.93f) / rows;
                        m.Quad(KitMaterial.Plaster, SlavicGoldTint, leaf.At(a, lo, 0.03f), leaf.At(b, lo, 0.03f), leaf.At(b, hi, 0.03f), leaf.At(a, hi, 0.03f));
                    }
                SlavicSheen(m, from);
            }
        // The platform, its edge and the church.
        float o = m.Far && church > 0 ? 0.02f : 0;
        m.Quad(KitMaterial.Ashlar, White, new(-half - o, h, zc + deep + o), new(half + o, h, zc + deep + o), new(half + o, h, zc - deep - o), new(-half - o, h, zc - deep - o));
        if (merlons)
        {
            float past = m.Far ? 0 : 0.24f;
            for (int s = 0; s < 4 && (!m.Far || church > 0); s++)
            {
                Facade f = Facade.Around(s, -half - past, half + past, zc - deep - past, zc + deep + past);
                float run = s % 2 == 0 ? half + past : deep + past - 0.4f;
                SlavicMerlons(m, f, -run, run, h, 0.4f, c.Wall, c.Tint, 0.6f, 0.78f, 1.9f, s % 2 == 0);
            }
        }
        else
            for (int s = 0; s < 4 && !m.Far; s++)
            {
                Facade f = Facade.Around(s, -half, half, zc - deep, zc + deep, h + 0.04f);
                float w = s % 2 == 0 ? 2 * half : 2 * deep;
                int count = Math.Max(1, (int)MathF.Round(w / 2.3f));
                for (int i = 0; i < count; i++) SlavicKokoshnik(m, f, w * ((i + 0.5f) / count - 0.5f), 0, w / count * 0.95f, w / count * 0.62f, SlavicArch.Keel, 0.8f, c, c.Tint);
            }
        if (church <= 0)
        {
            // Over a lesser gate only a dome, on a block with a keel to each side.
            float half1 = 1.35f, up = 1.5f, ro = 1.0f;
            m.Block(c.Wall, c.Tint, 0, h, zc, 2 * half1, up, 2 * half1);
            for (int s = 0; s < 4 && m.Near; s++) SlavicKokoshnik(m, Facade.Around(s, -half1, half1, zc - half1, zc + half1, h + up + 0.012f), 0, 0, 2 * half1 * 0.96f, half1 * 1.05f, kind, 0.7f, c, c.Tint);
            SlavicTurret(m, 0, h + up + 0.7f, zc, ro, ro * 2.0f, 0.7f, hat, dome, c, 6, false);
            return;
        }
        SlavicCube(m, -church, church, zc - Math.Min(church, deep - 0.5f), zc + Math.Min(church, deep - 0.5f), h, storey, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], kind, c, false, false, 1, 0.9f);
        float r = church * 0.36f;
        SlavicTurret(m, 0, h + storey + church * (kind == SlavicArch.Round ? 0.38f : 0.40f), zc, r, r * 1.9f, church * 0.38f, hat, dome, c, 6, false);
    }

    /// <summary>
    /// The gate through which a prince rides home: 0 Vladimir, white stone between round towers, 1 Kiev, brick
    /// in courses with a stair tower, 2 Moscow, brick under rows of keels and a tent, 3 logs, two tents and a
    /// chapel over the way.
    /// </summary>
    private static KitMesh SlavicTriumphalArch(int seed, int lod)
    {
        var rng = new Rng(seed * 1801 + 23);
        var m = new Mason("slavic golden gate", seed, lod);
        switch (seed % 4)
        {
            case 0:
            {
                SlavicCoat c = SlavicChurchCoat(rng, false) with { Wall = KitMaterial.Ashlar, Tint = Rgb(1, 0.99f, 0.95f), Dome = SlavicGold, Roof = new(KitMaterial.Plaster, Rgb(0.42f, 0.56f, 0.48f)) };
                float h = Draw(rng, 8.6f, 9.6f), half = 5.2f, deep = 2.9f;
                SlavicGoldenGate(m, 0, half, deep, h, 4.2f, 6.2f, 2.35f, 3.6f, SlavicArch.Round, SlavicHat.Helmet, SlavicGold, c, true);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = sx * (half + 0.55f), r = 1.75f, top = h - Draw(rng, 0.6f, 1.4f);
                    int sides = m.Pick(12, 8, 6);
                    m.Lathe(c.Wall, c.Tint, x, 0, sides, m.Far ? [new(r + 0.12f, 0), new(r, top)] : [new(r + 0.3f, 0), new(r + 0.02f, 1.2f), new(r, top - 0.4f), new(r + 0.25f, top - 0.1f), new(r + 0.25f, top), new(r - 0.1f, top + 0.01f)], true, 0.5f);
                    SlavicSpire(m, x, top + 0.02f, 0, m.Far ? 6 : 8, m.Far ? r * 0.868f : r - 0.05f, 2.6f, 0.4f, c.Roof, 0, true);
                    if (m.Near) SlavicSlit(m, SlavicFacet(x, 0, 0, (r + 0.01f) * MathF.Cos(MathF.PI / sides), 0), 0, 3.4f, 1.0f, c);
                    if (m.Near) SlavicSlit(m, SlavicFacet(x, 0, 0, (r + 0.01f) * MathF.Cos(MathF.PI / sides), 0), 0, 5.8f, 1.0f, c);
                }
                break;
            }
            case 1:
            {
                SlavicCoat c = SlavicChurchCoat(rng, true) with { Tint = Rgb(1, 0.84f, 0.72f), Trim = Rgb(1, 0.95f, 0.86f), Roof = new(KitMaterial.Plaster, Rgb(0.34f, 0.50f, 0.42f)) };
                float h = Draw(rng, 9.4f, 10.6f), half = 4.9f, deep = 3.3f, x = half + 1.35f, r = 1.45f, top = h + Draw(rng, 1.6f, 2.6f);
                SlavicGoldenGate(m, 0, half, deep, h, 4.4f, 7.0f, 2.5f, 3.6f, SlavicArch.Round, SlavicHat.Onion, SlavicGold, c, true);
                // The stair to the chapel, in a tower of its own.
                int sides = m.Pick(12, 8, 6), way = Chance(rng, 0.5f) ? 1 : -1;
                m.Lathe(c.Wall, c.Tint, way * x, -0.6f, sides, m.Far ? [new(r, 0), new(r, top)] : [new(r + 0.18f, 0), new(r, 0.8f), new(r, top - 0.3f), new(r + 0.18f, top - 0.1f), new(r + 0.18f, top), new(r - 0.1f, top + 0.01f)], true, 0.5f);
                SlavicSpire(m, way * x, top + 0.02f, -0.6f, m.Far ? 6 : 8, m.Far ? r * 0.868f : r - 0.05f, 3.4f, 0.35f, c.Roof, 0, true);
                for (int i = 0; i < 3 && m.Near; i++) SlavicSlit(m, SlavicFacet(way * x, 0, -0.6f, r * MathF.Cos(MathF.PI / sides), 0), 0, 2.4f + i * 2.8f, 0.9f, c);
                // The other side leans on a buttress.
                float b = -way * half, e = -way * (half + 1.7f), up = h * 0.62f;
                m.Box(c.Wall, c.Tint, new(Math.Min(b, e), 0, -1.9f), new(Math.Max(b, e), up, 1.9f), Sides.Bottom | Sides.Top | (way < 0 ? Sides.Left : Sides.Right));
                SlavicSlope(b, e, up);
                break;

                void SlavicSlope(float inner, float outer, float y)
                {
                    float rise = 1.7f;
                    Vector3 a0 = new(outer, y, 1.9f), a1 = new(outer, y, -1.9f), i0 = new(inner, y + rise, 1.9f), i1 = new(inner, y + rise, -1.9f), q0 = new(inner, y, 1.9f), q1 = new(inner, y, -1.9f);
                    if (outer > inner) { m.Quad(c.Roof.Material, c.Roof.Tint, a0, a1, i1, i0, i0 - a0); m.Poly(c.Wall, c.Tint, [q0, a0, i0]); m.Poly(c.Wall, c.Tint, [a1, q1, i1]); }
                    else { m.Quad(c.Roof.Material, c.Roof.Tint, a1, a0, i0, i1, i0 - a0); m.Poly(c.Wall, c.Tint, [a0, q0, i0]); m.Poly(c.Wall, c.Tint, [q1, a1, i1]); }
                }
            }
            case 2:
            {
                SlavicCoat c = SlavicChurchCoat(rng, true) with { Roof = new(KitMaterial.Plaster, Rgb(0.36f, 0.54f, 0.44f)) };
                float h = Draw(rng, 8.2f, 9.0f), half = 7.1f, deep = 2.9f;
                SlavicGoldenGate(m, 0, half, deep, h, 4.4f, 6.0f, 2.35f, 3.8f, SlavicArch.Keel, SlavicHat.Onion, SlavicGold, c, false);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    SlavicTurret(m, s * 5.0f, h + 1.4f, 0, 0.8f, 1.9f, 1.3f, SlavicHat.Onion, c.Dome, c, 5, false);
                break;
            }
            default:
            {
                SlavicSkin scales = SlavicShingle(rng);
                SlavicLook look = SlavicChurchLook(rng, scales) with { Thick = 0.5f };
                float half = 7.0f, inner = 2.3f, deep = 2.35f, low = 4.8f, h = low + Draw(rng, 2.6f, 3.0f), tent = Draw(rng, 5.6f, 7.0f);
                var glass = new Opening(0, 1.0f, 0.6f, 0.9f) { Uprights = 1, Levels = 1 };
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x0 = t > 0 ? inner : -half, x1 = t > 0 ? half : -inner, x = (x0 + x1) / 2;
                    if (!m.Far) m.Box(look.Base, look.BaseTint, new(x0 + 0.06f, 0, -deep + 0.06f), new(x1 - 0.06f, 0.4f, deep - 0.06f), m.Near ? Sides.Bottom : Sides.Bottom | Sides.Top);
                    SlavicRoom(m, x0, x1, -deep, deep, 0.4f, h, look, 0, s => s == 0 ? [glass with { Y = h - 2.4f }] : [], false, 0.4f);
                    float flat = (x1 - x0) / 2;
                    SlavicSpire(m, x, h, 0, 4, flat, tent, 0.45f, scales, 0.9f);
                    SlavicPoppy(m, x, h + tent - 0.5f, 0, 0.3f, 0.35f, look, SlavicGold);
                    m.Anchor("torch", new(t * (inner + 0.4f), 2.6f, deep + 0.45f), Vector3.UnitZ);
                    if (m.Near) m.Beam(KitMaterial.Iron, White, new(t * (inner + 0.4f), 2.1f, deep), new(t * (inner + 0.4f), 2.5f, deep + 0.45f), 0.07f, 0.07f);
                }
                // The chapel over the way: its floor, its walls between the towers, and a barrel each way.
                m.Box(KitMaterial.Planks, look.Log, new(-inner, low - 0.3f, -deep + 0.25f), new(inner, low, deep - 0.25f), Sides.Left | Sides.Right, Vector3.UnitX);
                foreach (int s in (ReadOnlySpan<int>)[0, 2])
                    SlavicLogs(m, Facade.Around(s, -inner, inner, -deep + 0.25f, deep - 0.25f, low), 2 * inner, h - 0.6f - low, s == 0 ? [glass with { X = -1.3f, Y = 0.7f }, glass with { X = 1.3f, Y = 0.7f }] : [glass with { Y = 0.7f }], look, 0);
                SlavicVault2(h - 0.6f, 3.1f);
                SlavicPoppy(m, 0, h + 1.7f, 0, 0.85f, 1.1f, look, Chance(rng, 0.5f) ? SlavicGold : scales);
                SlavicIcon(m, new Facade(new(0, 0, deep - 0.24f), Vector3.UnitX), low + 0.35f, 0.9f, h - low - 1.3f, SlavicChurchCoat(rng, false));
                // Braces make an arch of the way.
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        if (!m.Far) m.Beam(KitMaterial.Timber, look.Log, new(t * (inner + 0.02f), low - 1.9f, e * (deep - 0.5f)), new(t * 0.55f, low - 0.28f, e * (deep - 0.5f)), 0.28f, 0.3f, false);
                break;

                void SlavicVault2(float y, float rise)
                {
                    SlavicBarrelRoof(m, 2 * inner - 0.02f, y, -deep + 0.25f, deep - 0.25f, rise, SlavicArch.Barrel, look, look.Log, false, 0.5f);
                }
            }
        }
        m.Mesh.Footprint = new(8, 4);
        return m.Mesh;
    }
}
