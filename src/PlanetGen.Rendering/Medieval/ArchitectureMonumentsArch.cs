// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The arch over the main street, which everybody who comes to town has to pass under.
public static partial class Architecture
{
    /// <summary>Cloth hung from a rod on a wall, parted in two colours or with a stripe, its end cut like a swallow's tail.</summary>
    private static void MonumentBanner(Mason m, in Facade f, float x, float top, float w, float h, uint field, uint charge, int design)
    {
        if (m.Far)
        {
            m.Quad(KitMaterial.Cloth, field, f.At(x - w / 2, top - h, 0.05f), f.At(x + w / 2, top - h, 0.05f), f.At(x + w / 2, top, 0.05f), f.At(x - w / 2, top, 0.05f));
            return;
        }
        const float proud = 0.14f;
        float tail = h * 0.16f;
        m.Slab(f, KitMaterial.Cloth, field, x - w / 2, x + w / 2, top - h + tail, top, proud);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector3 a = f.At(x + s * w / 2, top - h, proud), b = f.At(x + s * w / 2, top - h + tail, proud), c = f.At(x, top - h + tail, proud);
            m.Poly(KitMaterial.Cloth, design == 0 && s > 0 ? charge : field, s > 0 ? [a, b, c] : [a, c, b]);
        }
        if (design == 0) m.Quad(KitMaterial.Cloth, charge, f.At(x, top - h + tail, proud + 0.006f), f.At(x + w / 2, top - h + tail, proud + 0.006f), f.At(x + w / 2, top, proud + 0.006f), f.At(x, top, proud + 0.006f));
        else
        {
            m.Quad(KitMaterial.Cloth, charge, f.At(x - w / 2, top - h * 0.46f, proud + 0.006f), f.At(x + w / 2, top - h * 0.46f, proud + 0.006f), f.At(x + w / 2, top - h * 0.34f, proud + 0.006f), f.At(x - w / 2, top - h * 0.34f, proud + 0.006f));
            if (design == 1) m.Quad(KitMaterial.Cloth, charge, f.At(x - w * 0.09f, top - h + tail, proud + 0.009f), f.At(x + w * 0.09f, top - h + tail, proud + 0.009f), f.At(x + w * 0.09f, top, proud + 0.009f), f.At(x - w * 0.09f, top, proud + 0.009f));
        }
        if (m.Near) m.Beam(KitMaterial.Timber, Rgb(0.5f, 0.4f, 0.32f), f.At(x - w / 2 - 0.12f, top, proud - 0.01f), f.At(x + w / 2 + 0.12f, top, proud - 0.01f), 0.07f, 0.07f);
    }

    /// <summary>Merlons cut in two steps, as the Moors built them.</summary>
    private static void MonumentStepMerlons(Mason m, in Facade f, float x0, float x1, float y, KitMaterial material, uint tint)
    {
        if (m.Far)
        {
            m.Slab(f, material, tint, x0, x1, y, y + 0.7f, 0, default, -0.4f);
            m.Quad(material, tint, f.At(x1, y, -0.4f), f.At(x0, y, -0.4f), f.At(x0, y + 0.7f, -0.4f), f.At(x1, y + 0.7f, -0.4f));
            return;
        }
        int count = Math.Max(1, (int)((x1 - x0) / 1.15f));
        float pitch = (x1 - x0) / count;
        using var _ = m.Within(MonumentFrameOf(f, 0, y, -0.2f));
        for (int i = 0; i < count; i++)
        {
            float x = x0 + pitch * (i + 0.5f);
            m.Block(material, tint, x, 0, 0, pitch * 0.74f, 0.42f, 0.40f);
            m.Block(material, tint, x, 0.42f, 0, pitch * 0.40f, 0.40f, 0.392f);
            if (m.Near) m.Taper(material, tint, x, 0.82f, 0, pitch * 0.40f, 0.392f, 0.05f, 0.05f, 0.22f);
        }
    }

    /// <summary>
    /// A gate that shuts nothing out: it stands over the street in honour of somebody. The passage along z is six metres
    /// and a half wide and more than seven high, so that a cart of hay and a rider with a lance go through together.
    /// </summary>
    private static KitMesh MonumentArch(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 907);
        var m = new Mason("triumphal arch", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(7.9f, 3.9f);
        bool norse = culture == Culture.Norse, slav = culture == Culture.Slavic, french = culture == Culture.French, iberian = culture == Culture.Iberian, english = culture == Culture.English;
        const float wide = 6.6f, hx = 6.35f, hz = 2.35f, tower = 0.95f;
        KitMaterial wall = slav || iberian && seed % 2 == 1 ? KitMaterial.Plaster : t.Wall;
        uint tint = wall != KitMaterial.Plaster ? t.Tint : slav ? t.Dressed : Rgb(0.98f, 0.92f, 0.80f), gold = MonumentGilt.Tint;
        KitMaterial trim = slav ? KitMaterial.Brick : t.Trim;
        uint dressed = slav ? t.Tint : t.Dressed;
        bool pointed = english || french;
        float apex = pointed ? Draw(rng, 7.7f, 8.0f) : 7.6f, body = norse ? 8.7f : apex + Draw(rng, 3.4f, 4.0f), course = apex + 0.55f;
        int design = seed % 3;

        var gate = new Opening(0, 0, wide, apex, pointed ? Head.Pointed : Head.Round, Fill.Open) { FrameMaterial = trim, FrameTint = dressed, Frame = iberian ? 0 : 0.42f, Depth = 2 * hz };
        var niche = new Opening(0, 2.5f, 1.2f, 3.35f, pointed ? Head.Pointed : Head.Round, Fill.Dark) { FrameMaterial = trim, FrameTint = dressed, Frame = 0.13f, Depth = 0.5f, Landmark = true };
        var light = new Opening(0, course + 0.55f, 0.72f, 1.55f, pointed ? Head.Pointed : Head.Round) { FrameMaterial = trim, FrameTint = dressed, Frame = 0.13f, Depth = 0.28f, Uprights = 0, Levels = 2, Landmark = true };
        const float pier = 4.56f;
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz);
            var holes = new List<Opening> { s == 0 ? gate : gate with { Depth = 0, Frame = 0 }, niche with { X = -pier }, niche with { X = pier } };
            if (!norse) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) holes.Add(light with { X = k * 1.75f });
            m.Wall(f, 2 * hx, body, holes, wall, tint);
            float edge = hx - (norse || iberian ? 0 : tower);
            if (!m.Far)
            {
                // Plinth, string course and cornice.
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    float a = k > 0 ? wide / 2 + 0.44f : -edge, b = k > 0 ? edge : -wide / 2 - 0.44f;
                    m.Slab(f, trim, dressed, a, b, 0, 0.85f, 0.14f);
                    m.Slab(f, trim, dressed, a, b, 0.85f, 0.98f, 0.23f);
                }
                if (!norse) m.Slab(f, trim, dressed, -edge, edge, course - 0.14f, course + 0.08f, 0.12f);
                if (!norse) m.Slab(f, trim, dressed, -edge, edge, body - 0.32f, body, 0.18f);
            }
            if (s == 2 && !m.Far && !iberian)
                // The frame of the arch again, on the far side of the passage.
                foreach (Opening o in (ReadOnlySpan<Opening>)[gate])
                {
                    Vector2[] line = o.Outline(m.Pick(6, 3, 2));
                    for (int i = 1; i < line.Length; i++)
                    {
                        Vector2 a = line[i], b = line[(i + 1) % line.Length], mid = new(0, 4), oa = a + Vector2.Normalize(a.Y < 0.01f ? new(a.X, 0) : a - mid) * 0.42f, ob = b + Vector2.Normalize(b.Y < 0.01f ? new(b.X, 0) : b - mid) * 0.42f;
                        m.Quad(trim, dressed, f.At(oa, 0.045f), f.At(ob, 0.045f), f.At(b, 0.045f), f.At(a, 0.045f));
                        m.Quad(trim, dressed, f.At(oa), f.At(ob), f.At(ob, 0.045f), f.At(oa, 0.045f));
                        m.Quad(trim, Times(dressed, 0.8f), f.At(a, 0.045f), f.At(b, 0.045f), f.At(b), f.At(a));
                    }
                }
            if (iberian)
            {
                // Red and white stones by turns, and a frame of tiles round the whole.
                MonumentVoussoirs(m, f, 0, apex - wide / 2, wide / 2 + 0.005f, wide / 2 + 0.85f, m.Pick(21, 13, 5), Rgb(0.72f, 0.24f, 0.17f), Rgb(0.97f, 0.92f, 0.82f), 0.02f);
                int tiles = m.Pick(12, 6, 0);
                for (int i = 0; i < tiles; i++)
                {
                    float w = 8.4f / tiles, x = -4.2f + w * (i + 0.5f), r = Math.Min(w, 0.62f) * 0.46f, y = course + 2.45f;
                    m.Quad(KitMaterial.Plaster, i % 2 == 0 ? t.Accent : t.Second, f.At(x - r, y - r, 0.02f), f.At(x + r, y - r, 0.02f), f.At(x + r, y + r, 0.02f), f.At(x - r, y + r, 0.02f));
                    if (m.Near) m.Quad(KitMaterial.Plaster, i % 2 == 0 ? t.Second : t.Accent, f.At(x, y - r * 0.8f, 0.026f), f.At(x + r * 0.8f, y, 0.026f), f.At(x, y + r * 0.8f, 0.026f), f.At(x - r * 0.8f, y, 0.026f));
                }
            }

            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector3 stand = f.At(k * pier, 2.5f, 0.12f);
                if (!m.Far)
                {
                    using (m.Within(MonumentFrameOf(f, k * pier, 0, 0)))
                    {
                        m.Taper(trim, dressed, 0, 1.95f, 0, 0.35f, 0.40f, 1.0f, 1.10f, 0.45f, false, true);
                        m.Block(trim, dressed, 0, 2.40f, 0, 1.06f, 0.14f, 1.16f, Sides.None);
                    }
                    var who = (Likeness)((seed + k + s + 5) % (norse ? 1 : 4) + (norse ? 2 : 0));
                    Sculpt(m, MonumentPerson(who, culture, seed * 4 + s + k + 1, 1), norse ? new MonumentFinish(KitMaterial.Timber, Rgb(0.80f, 0.64f, 0.46f), Rgb(0.84f, 0.72f, 0.56f)) : slav ? MonumentGilt : t.Figure.Tint == MonumentBronze.Tint ? MonumentBronze : MonumentLimestone,
                           stand + new Vector3(0, 0.03f, 0), s == 0 ? 0 : MathF.PI, 1.42f);
                }
                if (!norse) MonumentBanner(m, f, k * pier, body - 0.55f, 0.95f, body - 7.0f, k > 0 ? t.Accent : t.Second, k > 0 ? t.Second : t.Accent, design);
                m.Anchor("torch", f.At(k * 3.98f, 1.95f, 0.42f), f.Out);
                if (m.Near) m.Beam(KitMaterial.Iron, White, f.At(k * 3.98f, 1.40f, -0.02f), f.At(k * 3.98f, 1.90f, 0.42f), 0.06f, 0.06f);
            }
            float sh = norse ? 0.95f : 1.45f, sy = norse ? apex + 0.06f : course + 0.55f;
            MonumentShield(m, f, 0, sy, sh * 0.8f, sh, 0.12f, t.Accent, t.Second, design);
        }
        for (int s = 1; s <= 3; s += 2)
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz);
            // The stair to the chamber goes up inside one pier.
            m.Wall(f, 2 * hz, body, s == 1 ? [new Opening(0, 0, 0.95f, 2.05f, pointed ? Head.Pointed : Head.Round, Fill.Door) { FrameMaterial = trim, FrameTint = dressed, Frame = 0.16f, Depth = 0.25f, Tint = t.Timber }, Loop(0, 4.6f), Loop(0, 7.4f)]
                : [Loop(0, 3.2f), Loop(0, 6.4f)], wall, tint);
            if (m.Near && !norse) m.Slab(f, trim, dressed, -hz + tower, hz - tower, body - 0.32f, body, 0.18f);
        }
        m.Quad(KitMaterial.Cobble, t.Tint, new(-hx, body + (norse ? -0.02f : 0.02f), hz), new(hx, body + (norse ? -0.02f : 0.02f), hz), new(hx, body + (norse ? -0.02f : 0.02f), -hz), new(-hx, body + (norse ? -0.02f : 0.02f), -hz));

        if (norse)
        {
            MonumentArchGallery(m, t, hx, hz, body, seed);
            return m.Mesh;
        }

        // Four turrets hold the corners.
        int around = iberian ? 4 : 8;
        float high = body + (iberian ? 1.1f : 1.5f);
        for (int c = 0; c < 4; c++)
        {
            float x = (c % 2 == 0 ? -1 : 1) * hx, z = (c < 2 ? 1 : -1) * hz;
            if (m.Far) MonumentPrism(m, wall, tint, around, [new(tower, 0), new(tower, high)], x, z);
            else
            {
                MonumentPrism(m, trim, dressed, around, [new(tower + 0.22f, 0), new(tower + 0.20f, 0.85f), new(tower, 1.0f)], x, z);
                MonumentPrism(m, wall, tint, around, [new(tower, 0.95f), new(tower, high)], x, z);
                foreach (float y in (ReadOnlySpan<float>)[course - 0.16f, body - 0.34f])
                    MonumentPrism(m, trim, dressed, around, [new(tower - 0.01f, y - 0.05f), new(tower + 0.14f, y + 0.03f), new(tower + 0.14f, y + 0.22f), new(tower - 0.01f, y + 0.30f)], x, z);
            }
            if (english)
            {
                MonumentPrism(m, trim, dressed, 8, [new(tower - 0.01f, high - 0.25f), new(tower + 0.16f, high), new(0.3f, high + 0.01f)], x, z);
                RingBattlement(m, x, z, tower + 0.15f, high, 0.24f, 4, wall, tint, dressed, 0.45f, 0.50f);
                float tip = high + Draw(rng, 2.7f, 3.0f);
                MonumentPrism(m, KitMaterial.Slate, t.RoofTint, 8, m.Far ? [new(0.75f, high + 0.4f), new(0.04f, tip)] : [new(0.88f, high + 0.02f), new(0.80f, high + 0.5f), new(0.40f, high + 1.1f), new(0.04f, tip)], x, z);
                m.Lathe(KitMaterial.Plaster, gold, x, z, m.Pick(6, 4, 3), [new(0.04f, tip - 0.15f), new(0.16f, tip + 0.05f), new(0.14f, tip + 0.18f), new(0.02f, tip + 0.55f)]);
            }
            else if (french || slav)
            {
                float tip = high + (french ? 3.4f : 2.7f), eave = tower + 0.26f;
                if (!m.Far) MonumentPrism(m, trim, dressed, 8, [new(tower - 0.01f, high - 0.35f), new(tower + 0.15f, high - 0.12f), new(tower + 0.15f, high + 0.02f)], x, z);
                MonumentPrism(m, slav ? KitMaterial.Planks : KitMaterial.Slate, slav ? Mix(t.Second, Rgb(0.5f, 0.5f, 0.45f), 0.2f) : t.RoofTint, 8, m.Far ? [new(0.5f, high), new(eave, high), new(0.04f, tip)] : [new(0.3f, high + 0.12f), new(eave, high), new(eave, high + 0.08f), new(eave * 0.66f, high + 0.75f), new(0.04f, tip)], x, z);
                m.Lathe(KitMaterial.Plaster, gold, x, z, m.Pick(8, 5, 3), [new(0.05f, tip - 0.2f), new(0.20f, tip + 0.08f), new(0.16f, tip + 0.28f), new(0.02f, tip + 0.75f)]);
            }
            else
            {
                MonumentPrism(m, trim, dressed, 4, [new(tower - 0.01f, high - 0.2f), new(tower + 0.16f, high - 0.05f), new(tower + 0.16f, high + 0.08f), new(tower - 0.1f, high + 0.08f)], x, z);
                float tip = high + 1.75f;
                MonumentPrism(m, KitMaterial.RoofTile, seed % 2 == 0 ? Rgb(0.42f, 0.72f, 0.50f) : t.RoofTint, 4, [new(tower + 0.06f, high + 0.06f), new(0.05f, tip)], x, z);
                m.Lathe(KitMaterial.Plaster, gold, x, z, m.Pick(8, 5, 3), [new(0.05f, tip - 0.15f), new(0.18f, tip + 0.08f), new(0.18f, tip + 0.20f), new(0.05f, tip + 0.36f), new(0.11f, tip + 0.5f), new(0.02f, tip + 0.85f)]);
            }
        }

        float inner = hx - tower + 0.02f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz, body);
            float w = s % 2 == 0 ? inner : hz - tower + 0.02f;
            if (english) Battlement(m, f, -w, w, 0, 0.4f, wall, tint, dressed, 0.55f, 0.65f, false);
            if (iberian) MonumentStepMerlons(m, f, -w, w, 0, wall, tint);
            if (slav && !m.Far && s % 2 == 0)
                for (int i = 0; i < 3; i++)
                {
                    // Rounded gables, the largest in the middle.
                    float r = i == 1 ? 1.85f : 1.45f, x = (i - 1) * 3.45f;
                    using var _ = m.Within(MonumentFrameOf(f, x, 0));
                    var arc = new Vector2[m.Near ? 9 : 5];
                    void Fill(Span<Vector2> arc, float by) { for (int k = 0; k < arc.Length; k++) { float a = MathF.PI * k / (arc.Length - 1); arc[k] = new(r * by * MathF.Cos(a), r * by * MathF.Sin(a) * (k == arc.Length / 2 ? 1.16f : 1)); } }
                    Fill(arc, 1);
                    MonumentCut(m, trim, dressed, arc, -0.45f, 0.12f, true);
                    Fill(arc, 0.76f);
                    var field = new Vector3[arc.Length];
                    for (int k = 0; k < arc.Length; k++) field[k] = new(arc[k].X, arc[k].Y + 0.06f, 0.13f);
                    m.Poly(KitMaterial.Plaster, i == 1 ? t.Accent : t.Second, field);
                    for (int k = 0; k < 8 && m.Near; k++)
                    {
                        // A gilded sun.
                        float a = MathF.Tau * k / 8, b = MathF.Tau * (k + 0.5f) / 8, c = MathF.Tau * (k + 1) / 8, y = 0.10f + r * 0.36f;
                        Vector3 P(float at, float reach) => new(reach * MathF.Cos(at), y + reach * MathF.Sin(at), 0.14f);
                        m.Poly(KitMaterial.Plaster, gold, [new(0, y, 0.14f), P(a, r * 0.13f), P(b, r * 0.30f), P(c, r * 0.13f)]);
                    }
                }
            else if (slav) using (m.Within(MonumentFrameOf(f, 0, 0, -0.2f))) m.Block(trim, dressed, 0, 0, 0, 2 * w, m.Far ? 1.0f : 0.5f, 0.42f);
        }
        if (french)
        {
            float rise = Draw(rng, 3.4f, 4.0f);
            using (m.At(0, 0, 0, QuarterTurn)) m.Hip(KitMaterial.Slate, t.RoofTint, 2 * hz - 0.5f, 2 * hx - 1.2f, body + 0.05f, rise, 0.20f, 0.12f, 0.3f);
            float ridge = hx - hz - 0.4f, y = body + rise;
            if (!m.Far) m.Beam(KitMaterial.Plaster, gold, new(-ridge, y + 0.06f, 0), new(ridge, y + 0.06f, 0), 0.16f, 0.16f);
            for (int i = 0; i < 7 && m.Near; i++) using (m.At(ridge * (i - 3) / 3.2f, y + 0.12f, 0)) MonumentLilyTop(m, 0.24f);
        }
        if (slav)
        {
            // The gilded helmet that gives such gates their name.
            float y = body + 0.02f, r = 1.45f, neck = y + 2.5f;
            int sides = m.Pick(16, 10, 8);
            m.Lathe(KitMaterial.Plaster, t.Dressed, 0, 0, sides, m.Far ? [new(r, y), new(r, neck)] : [new(r + 0.2f, y), new(r + 0.2f, y + 0.3f), new(r, y + 0.4f), new(r, neck - 0.3f), new(r + 0.16f, neck - 0.15f), new(r + 0.16f, neck)], true, 0.5f);
            for (int i = 0; i < 8 && m.Near; i++) MonumentBlindArch(m, MonumentSide(i, 8, r * MathF.Cos(MathF.PI / 16), y), 0, 0.65f, 0.42f, 1.35f, t.Dressed);
            m.Lathe(KitMaterial.Plaster, gold, 0, 0, sides, m.Far ? [new(r - 0.05f, neck - 0.2f), new(r + 0.25f, neck + 0.4f), new(0.04f, neck + 2.6f)] : [new(r + 0.1f, neck), new(r + 0.32f, neck + 0.35f), new(r + 0.28f, neck + 0.85f), new(r * 0.78f, neck + 1.45f), new(r * 0.38f, neck + 1.95f), new(0.05f, neck + 2.7f)]);
            using (m.At(0, neck + 2.5f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 1.6f, 0.12f, 2);
        }
        if (english || iberian)
        {
            Flagpole(m, 0, body + 0.02f, 0, 4.6f, t.Timber);
            if (english && !m.Far)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) 
                {
                    m.Block(trim, dressed, s * 2.0f, body, hz - 0.2f, 0.66f, 1.32f, 0.86f);
                    Sculpt(m, MonumentLion(m.Near ? 0 : 2), MonumentGilt, new(s * 2.0f, body + 1.30f, hz - 0.12f), 0, 0.78f);
                }
        }
        else foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Flagpole(m, s * (inner - 0.5f), body + 0.02f, 0, french ? 5.0f : 4.2f, t.Timber);
        return m.Mesh;
    }

    /// <summary>In the North a hall of tarred timber rides on the stone, with a steep roof and a dragon at either end.</summary>
    private static void MonumentArchGallery(Mason m, in MonumentTaste t, float hx, float hz, float y, int seed)
    {
        uint tar = Times(t.Timber, 0.92f), dark = Times(t.Timber, 0.72f);
        float gx = hx + 0.35f, gz = hz + 0.55f, h = 2.5f, rise = 4.0f;
        if (!m.Far)
            foreach (int cx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int cz in (ReadOnlySpan<int>)[-1, 1])
                    // Corners of cut stone.
                    m.Block(KitMaterial.Ashlar, t.Dressed, cx * (hx - 0.30f), 0, cz * (hz - 0.30f), 1.0f, y, 1.0f, Sides.Bottom | Sides.Top);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -gx, gx, -gz, gz, y);
            float w = s % 2 == 0 ? gx : gz;
            var holes = new List<Opening>();
            if (s % 2 == 0) for (int i = 0; i < 7; i++) holes.Add(new Opening((i - 3) * 1.72f, 0.95f, 0.95f, 1.15f, Head.Round, i % 3 == 0 ? Fill.Glass : Fill.Dark) { FrameTint = i % 2 == 0 ? t.Accent : t.Second, Frame = 0.12f, Depth = 0.2f, Uprights = 0, Levels = 1, Landmark = true });
            if (s % 2 == 0) m.Wall(f, 2 * w, h, holes, KitMaterial.Planks, tar);
            else m.Gable(f, 2 * w, h, rise, [new Opening(0, 0.95f, 0.95f, 1.15f, Head.Round, Fill.Dark) { FrameTint = t.Accent, Frame = 0.12f, Depth = 0.2f }, new Opening(0, 3.3f, 0.7f, 0.9f, Head.Round, Fill.Dark) { FrameTint = t.Second, Frame = 0.12f, Depth = 0.2f }], KitMaterial.Planks, tar);
            if (m.Far) continue;
            m.Slab(f, KitMaterial.Timber, t.Accent, -w - 0.03f, w + 0.03f, -0.02f, 0.26f, 0.07f - 0.01f * (s % 2));
            m.Slab(f, KitMaterial.Timber, dark, -w - 0.03f, w + 0.03f, 0.58f, 0.78f, 0.06f - 0.01f * (s % 2));
            if (!m.Near) continue;
            int posts = s % 2 == 0 ? 8 : 3;
            for (int i = 0; i <= posts; i++) m.Slab(f, KitMaterial.Timber, dark, -w + 2 * w * i / posts - 0.10f, -w + 2 * w * i / posts + 0.10f, 0.26f + 0.02f * (s % 2), h - 0.05f - 0.02f * (s % 2), 0.09f);
            for (int i = 0; i < posts; i++)
            {
                // Struts from the stone to the edge of the floor.
                float x = -w + 2 * w * (i + 0.5f) / posts;
                if (s % 2 == 0) m.Beam(KitMaterial.Timber, dark, f.At(x, -0.95f, -0.58f), f.At(x, -0.02f, -0.05f), 0.16f, 0.18f, false);
            }
        }
        m.Quad(KitMaterial.Planks, dark, new(-gx, y, -gz), new(gx, y, -gz), new(gx, y, gz), new(-gx, y, gz));
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(2 * gz, -gx, gx, y + h, rise) { Eave = 0.5f, VergeFront = 0.45f, VergeBack = 0.45f, Thick = 0.14f, Material = KitMaterial.Planks, Tint = t.RoofTint, EdgeTint = t.Accent, GableMaterial = KitMaterial.Planks, GableTint = tar });
        var hide = new MonumentFinish(KitMaterial.Timber, Times(t.Timber, 1.0f), Times(t.Timber, 1.25f));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            Sculpt(m, MonumentDragon(m.Near ? 0 : 1), seed % 2 == 0 ? MonumentGilt : hide, new(s * (gx + 0.1f), y + h + rise - 0.25f, 0), s * QuarterTurn, 0.9f);
        Flagpole(m, 0, y + h + rise - 0.1f, 0, 2.6f, t.Timber);
    }
}
