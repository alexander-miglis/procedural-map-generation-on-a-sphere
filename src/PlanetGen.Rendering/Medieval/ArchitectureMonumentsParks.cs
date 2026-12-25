// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What people gather at and pass under: fountains, garden pavilions and the arch over the main street.
public static partial class Architecture
{
    // ---- Fountains --------------------------------------------------------------------------------

    // Not Glass, tempting as it is: at night candles are lit behind most panes.
    private static readonly uint MonumentPool = Rgb(0.20f, 0.42f, 0.44f), MonumentShallow = Rgb(0.34f, 0.60f, 0.60f), MonumentSpray = Rgb(0.80f, 0.92f, 0.94f);

    /// <summary>Still water in a basin, lighter towards the middle where it is stirred.</summary>
    private static void MonumentWater(Mason m, int sides, float half, float y)
    {
        MonumentPrism(m, KitMaterial.Plaster, MonumentPool, sides, [new(half, y), new(half * 0.62f, y)]);
        MonumentPrism(m, KitMaterial.Plaster, MonumentShallow, sides, [new(half * 0.62f, y), new(0.02f, y)]);
    }

    /// <summary>A thread of water that leaves a spout level, falls as water falls, and foams where it lands.</summary>
    private static void MonumentJet(Mason m, Vector3 from, Vector3 way, float speed, float level, float wide = 0.055f)
    {
        if (m.Far) return;
        int parts = m.Pick(5, 3, 0);
        float fall = MathF.Sqrt((from.Y - level) / 4.9f);
        Vector3 P(float u) => from + way * (speed * fall * u) - Vector3.UnitY * (4.9f * fall * fall * u * u);
        for (int i = 0; i < parts; i++)
        {
            float u = i / (float)parts, v = (i + 1) / (float)parts;
            m.Beam(KitMaterial.Plaster, Mix(MonumentSpray, MonumentShallow, 0.35f * (1 - u)), P(u), P(v), wide * (1 - 0.45f * u), wide * (1 - 0.45f * u), m.Near || i == 0);
        }
        if (!m.Near) return;
        Vector3 end = P(1);
        m.Lathe(KitMaterial.Plaster, MonumentSpray, end.X, end.Z, 6, [new(wide * 3.4f, level + 0.008f), new(wide * 2, level + 0.04f), new(0.02f, level + 0.05f)], false);
    }

    /// <summary>A stone bowl on a stem, full to a hand below its rim, that runs over through spouts. Returns where the next stem begins.</summary>
    private static float MonumentBowl(Mason m, KitMaterial material, uint tint, uint gold, float y, float stem, float radius, int spouts, float level, float phase)
    {
        float deep = 0.30f + radius * 0.22f, top = y + deep;
        int sides = m.Pick(16, 8, 6);
        if (m.Far) m.Lathe(material, tint, 0, 0, sides, [new(stem, y), new(radius, top), new(radius, top + 0.08f)]);
        else
            m.Lathe(material, tint, 0, 0, sides, [new(stem, y - 0.02f), new(stem + 0.09f, y + 0.03f), new(stem + 0.02f, y + 0.09f), new(radius * 0.62f, y + deep * 0.42f), new(radius * 0.94f, top - 0.05f), new(radius + 0.05f, top),
                                                new(radius + 0.05f, top + 0.09f), new(radius - 0.08f, top + 0.09f), new(radius - 0.10f, top - 0.02f)]);
        m.Lathe(KitMaterial.Plaster, MonumentShallow, 0, 0, sides, [new(radius - (m.Far ? 0 : 0.09f), top + (m.Far ? 0.08f : 0)), new(0.02f, top + (m.Far ? 0.08f : 0))]);
        for (int i = 0; i < spouts && !m.Far; i++)
        {
            float a = MathF.Tau * (i + phase) / spouts;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            if (m.Near) m.Beam(KitMaterial.Plaster, gold, way * (radius - 0.04f) + new Vector3(0, top + 0.03f, 0), way * (radius + 0.20f) + new Vector3(0, top + 0.03f, 0), 0.12f, 0.14f);
            MonumentJet(m, way * (radius + 0.17f) + new Vector3(0, top + 0.03f, 0), way, radius > 1.2f ? 0.95f : 0.55f, level, radius > 1.2f ? 0.055f : 0.045f);
        }
        return top - 0.02f;
    }

    /// <summary>
    /// A fountain on a square: a basin on steps, and out of its middle rises what the people like to look at while
    /// the pails fill.
    /// </summary>
    private static KitMesh MonumentFountain(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 701);
        var m = new Mason("fountain", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(4.9f, 4.9f);
        int sides = culture == Culture.Slavic && seed % 2 == 0 ? 4 : 8, kind = seed % 2;
        float half = Draw(rng, 3.35f, 3.75f), foot = MonumentSteps(m, KitMaterial.Ashlar, t.Dressed, sides, 4.88f, 2, 0.17f, 0.45f), rim = foot + Draw(rng, 0.78f, 0.92f), level = rim - 0.20f;
        KitMaterial wall = culture == Culture.Norse ? KitMaterial.Rubble : culture == Culture.Iberian ? KitMaterial.Plaster : t.Trim;
        uint tint = culture == Culture.Iberian ? MonumentMarble.Tint : culture == Culture.Norse ? t.Tint : t.Dressed, gold = MonumentGilt.Tint;
        KitMaterial cope = culture == Culture.Norse ? KitMaterial.Ashlar : t.Trim;
        const float thick = 0.42f;
        if (m.Far) MonumentPrism(m, wall, tint, sides, [new(half, foot), new(half, rim), new(half - thick, rim), new(half - thick, level)]);
        else
        {
            MonumentPrism(m, cope, t.Dressed, sides, [new(half + 0.16f, foot), new(half + 0.16f, foot + 0.12f), new(half, foot + 0.20f)]);
            MonumentPrism(m, wall, tint, sides, [new(half, foot + 0.18f), new(half, rim - 0.15f)]);
            MonumentPrism(m, cope, t.Dressed, sides, [new(half, rim - 0.17f), new(half + 0.12f, rim - 0.10f), new(half + 0.12f, rim - 0.02f), new(half + 0.08f, rim), new(half - thick, rim), new(half - thick, level - 0.02f)]);
        }
        MonumentWater(m, sides, half - thick + 0.01f, level);

        // The sides of the basin.
        float width = 2 * half * MathF.Tan(MathF.PI / sides), y0 = 0.24f, y1 = rim - foot - 0.19f;
        for (int i = 0; i < sides && !m.Far; i++)
        {
            Facade f = MonumentSide(i, sides, half, foot);
            if (culture == Culture.Iberian)
            {
                // Tiles, blue and yellow by turns.
                int tiles = m.Pick(6, 3, 0);
                for (int k = 0; k < tiles; k++)
                {
                    float w = (width - 0.2f) / tiles, x = -width / 2 + 0.1f + w * (k + 0.5f), mid = (y0 + y1) / 2, r = Math.Min(w, y1 - y0) * 0.46f;
                    uint one = (k + i) % 2 == 0 ? t.Accent : t.Second, two = (k + i) % 2 == 0 ? t.Second : t.Accent;
                    m.Quad(KitMaterial.Plaster, one, f.At(x - r, mid - r, 0.006f), f.At(x + r, mid - r, 0.006f), f.At(x + r, mid + r, 0.006f), f.At(x - r, mid + r, 0.006f));
                    if (m.Near) m.Quad(KitMaterial.Plaster, two, f.At(x, mid - r * 0.8f, 0.010f), f.At(x + r * 0.8f, mid, 0.010f), f.At(x, mid + r * 0.8f, 0.010f), f.At(x - r * 0.8f, mid, 0.010f));
                }
            }
            else if (culture == Culture.Norse)
            {
                if (m.Near && i % 2 == 0) MonumentShield(m, f, 0, y0, 0.36f, y1 - y0, 0.05f, t.Accent, t.Second, 1);
            }
            else
            {
                int panels = sides == 4 ? 4 : 2;
                for (int k = 0; k < panels; k++)
                {
                    float w = (width - 0.3f) / panels, x = -width / 2 + 0.15f + w * (k + 0.5f);
                    MonumentFrame(m, f, x - w / 2 + 0.06f, x + w / 2 - 0.06f, y0, y1, 0.05f, 0.035f, cope, t.Dressed);
                    if (m.Near && (k + i) % 2 == 0) MonumentShield(m, f, x, y0 + 0.07f, 0.22f, y1 - y0 - 0.14f, 0.04f, t.Accent, t.Second, i % 3);
                    else if (m.Near) m.Quad(KitMaterial.Plaster, Times(t.Dressed, 0.72f), f.At(x, y0 + 0.08f, 0.012f), f.At(x + w * 0.22f, (y0 + y1) / 2, 0.012f), f.At(x, y1 - 0.08f, 0.012f), f.At(x - w * 0.22f, (y0 + y1) / 2, 0.012f));
                }
            }
        }

        Vector3 Way(float turn) => new(MathF.Sin(MathF.Tau * turn), 0, MathF.Cos(MathF.Tau * turn));
        void Spout(float turn, float y, float r, uint metal)
        {
            // A beast's head with the pipe in its mouth.
            Vector3 way = Way(turn);
            if (m.Near)
                using (m.At(0, 0, 0, MathF.Tau * turn))
                {
                    m.Beam(KitMaterial.Plaster, metal, new(0, y + 0.02f, r - 0.06f), new(0, y + 0.02f, r + 0.13f), 0.30f, 0.30f);
                    m.Beam(KitMaterial.Plaster, metal, new(0, y - 0.03f, r + 0.10f), new(0, y - 0.03f, r + 0.25f), 0.16f, 0.13f);
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Plaster, metal, e * 0.12f, y + 0.15f, r + 0.03f, 0.08f, 0.09f, 0.07f, Sides.None);
                }
            MonumentJet(m, way * (r + 0.22f) + new Vector3(0, y - 0.03f, 0), way, 1.25f, level, 0.06f);
        }

        if (culture == Culture.English && kind == 0)
        {
            // A conduit house in the shape of a spire: kings below, pinnacles above.
            float y = level - 0.02f, y2 = y + 2.05f, r = 1.12f, y3 = y2 + 3.3f;
            MonumentPrism(m, KitMaterial.Ashlar, t.Tint, 8, m.Far ? [new(r, y), new(r + 0.1f, y2), new(0.02f, y2)]
                : [new(r + 0.2f, y), new(r + 0.18f, y + 0.25f), new(r, y + 0.40f), new(r, y2 - 0.35f), new(r + 0.20f, y2 - 0.2f), new(r + 0.20f, y2), new(0.02f, y2 + 0.01f)]);
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                if (i % 2 == 0) Spout(i / 8f, y + 1.05f, r, t.Metal.Tint);
                else MonumentShield(m, MonumentSide(i, 8, r, y), 0, 0.75f, 0.46f, 0.60f, 0.06f, i % 4 == 1 ? t.Accent : t.Second, i % 4 == 1 ? t.Second : t.Accent, (i / 2 + seed) % 3);
            }
            MonumentNiches(m, t, y2, 3.3f, seed, i => (Likeness)((i + seed / 2) % 4));
            if (!m.Far) MonumentPinnacles(m, t.Dressed, 8, 1.0f, y3 - 0.35f, 0.17f, 1.7f, m.Near ? 1 : 2);
            float tip = y3 + Draw(rng, 3.0f, 3.8f);
            MonumentPrism(m, KitMaterial.Ashlar, t.Tint, 8, [new(0.60f, y3 - 0.02f), new(0.60f, y3 + 0.5f), new(0.70f, y3 + 0.58f), new(0.55f, y3 + 0.70f), new(0.05f, tip)]);
            using (m.At(0, tip - 0.12f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 0.9f, 0.09f, 3);
        }
        else if (culture == Culture.Norse)
        {
            float y = level - 0.02f, high = level + Draw(rng, 3.4f, 4.4f);
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Far ? [new(0.8f, y), new(0.7f, y + 1), new(0.02f, y + 1)] : [new(0.95f, y), new(0.85f, y + 0.5f), new(0.70f, y + 0.62f), new(0.70f, y + 1.0f), new(0.02f, y + 1.02f)]);
            uint oak = Times(t.Timber, 0.9f);
            MonumentPrism(m, KitMaterial.Timber, oak, 4, [new(0.34f, y + 0.9f), new(0.24f, high), new(0.02f, high)]);
            for (int i = 0; i < 3 && !m.Far; i++)
            {
                float at = y + 1.15f + (high - y - 1.6f) * i / 2, h = 0.34f - 0.10f * (at - y - 0.9f) / (high - y - 0.9f);
                MonumentPrism(m, KitMaterial.Timber, i % 2 == 0 ? t.Accent : t.Second, 4, [new(h - 0.02f, at), new(h + 0.05f, at + 0.03f), new(h + 0.045f, at + 0.24f), new(h - 0.03f, at + 0.27f)]);
            }
            var hide = new MonumentFinish(KitMaterial.Timber, Times(t.Timber, 1.15f), Times(t.Timber, 1.35f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Way(i / 4f);
                float at = y + 1.0f;
                // Four necks grow out of the post and spit into the basin.
                if (!m.Far) Sculpt(m, MonumentDragon(lod), hide, way * 0.42f + new Vector3(0, at - 0.05f, 0), MathF.Tau * i / 4, 0.62f);
                MonumentJet(m, way * 1.12f + new Vector3(0, at + 1.02f, 0), way, 1.05f, level, 0.06f);
            }
            if (kind == 0) Sculpt(m, MonumentEagle(lod, false), MonumentGilt, new(0, high - 0.02f, 0), 0, 0.85f);
            else Sculpt(m, MonumentPerson(Likeness.Warrior, culture, seed, Math.Max(1, lod)), MonumentOak, new(0, high - 0.02f, 0), 0, 1.0f);
        }
        else if (culture == Culture.Iberian && kind == 0)
        {
            // Lions carry the bowl on their backs, as in the palace of the Moors.
            float y = level - 0.02f, r = 1.02f;
            MonumentPrism(m, KitMaterial.Plaster, tint, 8, m.Far ? [new(1.45f, y), new(1.40f, y + 0.25f), new(0.02f, y + 0.25f)] : [new(1.55f, y), new(1.55f, y + 0.20f), new(1.45f, y + 0.25f), new(0.02f, y + 0.26f)]);
            m.Lathe(KitMaterial.Plaster, tint, 0, 0, m.Pick(10, 6, 5), [new(m.Far ? 0.9f : 0.40f, y + 0.25f), new(m.Far ? 0.9f : 0.34f, y + 1.35f)]);
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                Vector3 way = Way(i / 8f);
                Sculpt(m, MonumentLion(m.Near ? 1 : 2), MonumentMarble, way * r + new Vector3(0, y + 0.25f, 0), MathF.Tau * i / 8, 0.62f);
                MonumentJet(m, way * (r + 0.42f) + new Vector3(0, y + 0.95f, 0), way, 0.9f, level, 0.045f);
            }
            float next = MonumentBowl(m, KitMaterial.Plaster, tint, gold, y + 1.12f, 0.55f, 1.62f, 0, level, 0);
            m.Lathe(KitMaterial.Plaster, tint, 0, 0, m.Pick(10, 6, 4), [new(0.22f, next - 0.05f), new(0.13f, next + 0.18f), new(0.17f, next + 0.55f), new(0.12f, next + 0.80f)]);
            next = MonumentBowl(m, KitMaterial.Plaster, tint, gold, next + 0.78f, m.Far ? 0.2f : 0.12f, 0.70f, 6, next + 0.01f, 0.5f);
            for (int i = 0; i < 3; i++) MonumentJet(m, new(0, next + 0.42f, 0), Way(i / 3f), 0.9f, next, 0.04f);
            if (!m.Far) m.Lathe(KitMaterial.Plaster, MonumentSpray, 0, 0, m.Pick(6, 4, 3), [new(0.07f, next - 0.01f), new(0.02f, next + 0.46f)]);
        }
        else
        {
            KitMaterial body = KitMaterial.Plaster;
            uint stone = culture == Culture.Slavic ? t.Dressed : tint;
            float y = level - 0.02f, big = half * Draw(rng, 0.44f, 0.50f), stem = 0.42f, y2 = y + Draw(rng, 1.35f, 1.7f);
            int around = m.Pick(12, 8, 5);
            if (m.Far) m.Lathe(body, stone, 0, 0, around, [new(0.65f, y), new(stem, y2)]);
            else m.Lathe(body, stone, 0, 0, around, [new(0.95f, y), new(0.92f, y + 0.16f), new(0.62f, y + 0.30f), new(0.42f, y + 0.55f), new(0.36f, y2 - 0.35f), new(stem, y2)]);
            float next = MonumentBowl(m, body, stone, gold, y2, stem, big, 8, level, 0.5f), y3 = next + Draw(rng, 1.0f, 1.3f);
            m.Lathe(body, stone, 0, 0, around, m.Far ? [new(0.3f, next), new(0.26f, y3)] : [new(0.50f, next - 0.03f), new(0.44f, next + 0.12f), new(0.24f, next + 0.28f), new(0.30f, next + 0.6f), new(0.22f, y3 - 0.1f), new(0.26f, y3)]);
            if (culture == Culture.Slavic && kind == 0)
            {
                // A little house for the spring: four posts and a cupola.
                m.Lathe(body, stone, 0, 0, around, [new(0.26f, y3 - 0.02f), new(0.78f, y3 + 0.18f), new(0.78f, y3 + 0.30f), new(0.02f, y3 + 0.30f)]);
                for (int i = 0; i < 4 && !m.Far; i++)
                {
                    Vector3 p = Way((i + 0.5f) / 4) * 0.56f;
                    m.Lathe(body, t.Accent, p.X, p.Z, m.Pick(8, 5, 0), [new(0.09f, y3 + 0.30f), new(0.13f, y3 + 0.65f), new(0.07f, y3 + 0.80f), new(0.10f, y3 + 1.2f)]);
                }
                if (m.Far) m.Block(body, stone, 0, y3 + 0.3f, 0, 0.7f, 0.9f, 0.7f);
                m.Lathe(KitMaterial.Slate, t.RoofTint, 0, 0, m.Pick(14, 8, 6), m.Far ? [new(0.2f, y3 + 1.18f), new(0.85f, y3 + 1.5f), new(0.02f, y3 + 2.6f)]
                    : [new(0.1f, y3 + 1.20f), new(0.82f, y3 + 1.18f), new(0.80f, y3 + 1.30f), new(0.62f, y3 + 1.38f), new(0.78f, y3 + 1.66f), new(0.74f, y3 + 1.92f), new(0.46f, y3 + 2.22f), new(0.16f, y3 + 2.50f), new(0.05f, y3 + 2.78f)]);
                using (m.At(0, y3 + 2.65f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 0.95f, 0.08f, 2);
            }
            else
            {
                next = MonumentBowl(m, body, stone, gold, y3, 0.26f, big * 0.56f, 6, next + 0.01f, 0);
                m.Lathe(body, stone, 0, 0, around, m.Far ? [new(0.3f, next), new(0.3f, next + 0.7f), new(0.02f, next + 0.7f)] : [new(0.30f, next - 0.03f), new(0.24f, next + 0.14f), new(0.15f, next + 0.30f), new(0.24f, next + 0.62f), new(0.24f, next + 0.72f), new(0.02f, next + 0.73f)]);
                Vector3 top = new(0, next + 0.71f, 0);
                switch (culture)
                {
                    case Culture.French when kind == 0: using (m.At(0, top.Y, 0)) MonumentLilyTop(m, 0.62f); break;
                    case Culture.Slavic: Sculpt(m, MonumentEagle(lod, true), MonumentGilt, top, 0, 0.85f); break;
                    case Culture.English: Sculpt(m, MonumentLion(lod), MonumentGilt, top, 0, 0.72f); break;
                    default: Sculpt(m, MonumentPerson(culture == Culture.French ? Likeness.Queen : Likeness.Saint, culture, seed, Math.Max(1, lod)), culture == Culture.French ? MonumentGilt : t.Figure, top, 0, 0.95f); break;
                }
            }
        }
        return m.Mesh;
    }

    // ---- Pavilions --------------------------------------------------------------------------------

    /// <summary>
    /// Arches on all sides of a small open house. The walls start at the ground, with the floor inside them, so
    /// that the passages need no threshold.
    /// </summary>
    private static void MonumentArcade(Mason m, int sides, float half, float thick, float height, Opening arch, KitMaterial material, uint tint)
    {
        float turn = MathF.Tan(MathF.PI / sides);
        for (int i = 0; i < sides; i++)
        {
            m.Wall(MonumentSide(i, sides, half), 2 * half * turn, height, [arch with { Depth = thick }], material, tint);
            m.Wall(MonumentSide(i + sides / 2, sides, -(half - thick)), 2 * (half - thick) * turn, height, [arch with { Depth = 0, Frame = 0 }], material, Times(tint, 0.9f));
        }
    }

    /// <summary>Beams from post to post and from the posts up to the middle, and the boards on them seen from below.</summary>
    private static void MonumentTent(Mason m, KitMaterial material, uint tint, uint oak, int sides, float half, float reach, float eave, ReadOnlySpan<Vector2> profile)
    {
        Span<Vector2> all = stackalloc Vector2[profile.Length + 2];
        all[0] = new(0.05f, eave + (reach - 0.05f) * 0.42f);
        all[1] = new(reach, eave - 0.02f);
        profile.CopyTo(all[2..]);
        MonumentPrism(m, material, tint, sides, all);
        if (!m.Near) return;
        float corner = reach / MathF.Cos(MathF.PI / sides) - 0.1f;
        for (int i = 0; i < sides; i++)
        {
            float a = MathF.Tau * (i + 0.5f) / sides;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            m.Beam(KitMaterial.Timber, oak, way * corner + new Vector3(0, eave - 0.05f, 0), way * 0.15f + new Vector3(0, eave + (reach - 0.1f) * 0.42f - 0.09f, 0), 0.10f, 0.14f);
        }
    }

    /// <summary>
    /// A shelter in a park, open on every side: stone arches and pinnacles for the English, columns under a blue cone for
    /// the French, tarred posts under shingles in the North, a tent roof with its cupola in the East, white arches and
    /// tiles in the South.
    /// </summary>
    private static KitMesh MonumentPavilion(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 809);
        var m = new Mason("pavilion", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        m.Mesh.Footprint = new(3.75f, 3.75f);
        bool other = seed % 2 == 1;
        int n = other && culture is Culture.Iberian or Culture.Slavic ? 4 : 8;
        if (culture == Culture.Slavic && !other) n = 8;
        uint gold = MonumentGilt.Tint, oak = t.Timber;
        float foot = MonumentSteps(m, culture == Culture.Norse ? KitMaterial.Cobble : KitMaterial.Ashlar, t.Dressed, n, 3.72f, 2, 0.17f, 0.36f);
        float half = n == 4 ? 2.55f : 2.72f, turn = MathF.Tan(MathF.PI / n), side = 2 * half * turn, corner = half / MathF.Cos(MathF.PI / n);
        Vector3 Post(int i) { float a = MathF.Tau * (i + 0.5f) / n; return new(MathF.Sin(a) * corner, 0, MathF.Cos(a) * corner); }

        if (culture == Culture.English && !other)
        {
            float high = foot + Draw(rng, 3.7f, 4.1f), wide = side - 0.62f;
            uint stone = t.Dressed;
            if (m.Far) for (int i = 0; i < n; i++) m.Block(KitMaterial.Ashlar, stone, Post(i).X * 0.93f, foot, Post(i).Z * 0.93f, 0.5f, high - foot, 0.5f, Sides.Bottom | Sides.Top);
            else MonumentArcade(m, n, half, 0.42f, high, new Opening(0, 0, wide, foot + 3.0f, Head.Pointed, Fill.Open) { Frame = 0.12f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone }, KitMaterial.Ashlar, t.Tint);
            MonumentPrism(m, KitMaterial.Ashlar, stone, n, m.Far ? [new(0.05f, high - 0.6f), new(half + 0.1f, high - 0.6f), new(half + 0.1f, high), new(0.02f, high)]
                : [new(half - 0.01f, high - 0.22f), new(half + 0.16f, high - 0.10f), new(half + 0.16f, high + 0.12f), new(half - 0.35f, high + 0.12f)]);
            for (int i = 0; i < n && !m.Far; i++)
            {
                // A pier with a pinnacle at each corner, a gable over each arch.
                float a = MathF.Tau * (i + 0.5f) / n;
                using (m.At(MathF.Sin(a) * (corner + 0.05f), 0, MathF.Cos(a) * (corner + 0.05f), a))
                {
                    m.Block(KitMaterial.Ashlar, stone, 0, foot, 0, 0.44f, 1.9f, 0.50f);
                    m.Taper(KitMaterial.Ashlar, stone, 0, foot + 1.9f, 0, 0.44f, 0.50f, 0.34f, 0.36f, 0.28f, false);
                    m.Block(KitMaterial.Ashlar, stone, 0, foot + 2.18f, 0, 0.34f, high - foot - 2.13f, 0.36f, Sides.Bottom | Sides.Top);
                    MonumentPinnacle(m, KitMaterial.Ashlar, stone, 0, high + 0.05f, 0, 0.34f, 1.7f);
                }
                using var _ = m.At(0, high + 0.10f, 0, MathF.Tau * i / n);
                MonumentCut(m, KitMaterial.Ashlar, t.Tint, [new(-side * 0.36f, 0), new(side * 0.36f, 0), new(0, 1.05f)], half - 0.28f, half + 0.04f, true);
                if (m.Near) MonumentShield(m, new Facade(new(0, 0, half + 0.04f), Vector3.UnitX), 0, 0.14f, 0.34f, 0.44f, 0.05f, i % 2 == 0 ? t.Accent : t.Second, i % 2 == 0 ? t.Second : t.Accent, (i + seed) % 3);
            }
            // The vault inside, the lead on top of it, and a lantern with a spire.
            float crown = high + 1.35f, lantern = crown + 1.35f, tip = lantern + Draw(rng, 2.0f, 2.7f);
            if (!m.Far) MonumentPrism(m, KitMaterial.Ashlar, Times(stone, 0.8f), n, [new(0.05f, high + 0.35f), new(half * 0.6f, high + 0.05f), new(half - 0.40f, high - 0.7f)]);
            MonumentPrism(m, KitMaterial.Slate, t.RoofTint, n, m.Far ? [new(half, high), new(0.75f, crown)] : [new(half - 0.30f, high + 0.06f), new(half * 0.62f, high + 0.85f), new(0.80f, crown)]);
            MonumentPrism(m, KitMaterial.Ashlar, stone, n, m.Far ? [new(0.72f, crown - 0.1f), new(0.72f, lantern)] : [new(0.86f, crown - 0.08f), new(0.86f, crown + 0.06f), new(0.68f, crown + 0.12f), new(0.68f, lantern - 0.1f), new(0.80f, lantern), new(0.80f, lantern + 0.08f)]);
            for (int i = 0; i < n; i++) MonumentBlindArch(m, MonumentSide(i, n, 0.68f, crown), 0, 0.22f, 0.34f, 0.92f, stone);
            MonumentPrism(m, KitMaterial.Slate, t.RoofTint, n, m.Far ? [new(0.72f, lantern), new(0.43f, lantern + 0.6f), new(0.04f, tip)] : [new(0.60f, lantern + 0.05f), new(0.82f, lantern + 0.07f), new(0.43f, lantern + 0.6f), new(0.04f, tip)]);
            using (m.At(0, tip - 0.1f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 0.9f, 0.08f, 3);
            return m.Mesh;
        }

        if (culture == Culture.Iberian)
        {
            float high = foot + Draw(rng, 3.7f, 4.0f), wide = n == 4 ? side - 1.5f : side - 0.60f, thick = 0.40f;
            uint white = Rgb(0.98f, 0.96f, 0.91f);
            if (m.Far) for (int i = 0; i < n; i++) m.Block(KitMaterial.Plaster, white, Post(i).X * 0.95f, foot, Post(i).Z * 0.95f, n == 4 ? 0.8f : 0.5f, high - foot, n == 4 ? 0.8f : 0.5f, Sides.Bottom | Sides.Top);
            else MonumentArcade(m, n, half, thick, high, new Opening(0, 0, wide, foot + 3.05f, Head.Round, Fill.Open) { Frame = 0 }, KitMaterial.Plaster, white);
            for (int i = 0; i < n && !m.Far; i++)
            {
                Facade f = MonumentSide(i, n, half);
                MonumentVoussoirs(m, f, 0, foot + 3.05f - wide / 2, wide / 2 + 0.005f, wide / 2 + 0.26f, m.Pick(11, 7, 0), t.Accent, white, 0.004f);
                // Tiles up to the height of a bench on both sides of every arch.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float a = wide / 2 + 0.035f, b = side / 2 - 0.035f, mid = (a + b) / 2, r = Math.Min(b - a, 0.6f) * 0.42f;
                    m.Quad(KitMaterial.Plaster, t.Accent, f.At(s > 0 ? a : -b, foot, 0.002f), f.At(s > 0 ? b : -a, foot, 0.002f), f.At(s > 0 ? b : -a, foot + 1.0f, 0.002f), f.At(s > 0 ? a : -b, foot + 1.0f, 0.002f));
                    for (int k = 0; k < 2 && m.Near; k++)
                    {
                        float c = foot + 0.27f + 0.46f * k;
                        m.Quad(KitMaterial.Plaster, t.Second, f.At(s * mid, c - r, 0.005f), f.At(s * mid + r, c, 0.005f), f.At(s * mid, c + r, 0.005f), f.At(s * mid - r, c, 0.005f));
                    }
                }
            }
            float reach = half + 0.55f, peak = high + reach * Draw(rng, 0.55f, 0.70f);
            if (!m.Far) MonumentPrism(m, KitMaterial.Plaster, white, n, [new(half, high - 0.02f), new(half + 0.10f, high + 0.04f), new(half + 0.10f, high + 0.12f), new(half - thick, high + 0.14f), new(half - thick, high)]);
            MonumentTent(m, KitMaterial.RoofTile, t.RoofTint, oak, n, half, reach, high + 0.06f, m.Far ? [new(0.05f, peak)] : [new(reach, high + 0.14f), new(0.55f, peak - 0.18f)]);
            MonumentPrism(m, KitMaterial.Plaster, white, n, m.Far ? [new(0.60f, peak - 0.60f), new(0.60f, peak + 0.36f), new(0.05f, peak + 0.85f)]
                : [new(0.56f, peak - 0.30f), new(0.56f, peak + 0.25f), new(0.66f, peak + 0.32f), new(0.66f, peak + 0.40f), new(0.05f, peak + 0.85f)]);
            m.Lathe(KitMaterial.Plaster, gold, 0, 0, m.Pick(8, 5, 4), [new(0.04f, peak + 0.72f), new(0.15f, peak + 0.90f), new(0.15f, peak + 1.05f), new(0.05f, peak + 1.18f), new(0.10f, peak + 1.30f), new(0.02f, peak + 1.62f)]);
            return m.Mesh;
        }

        // The others stand on posts.
        bool norse = culture == Culture.Norse, slav = culture == Culture.Slavic, french = culture == Culture.French;
        float eave = foot + (norse ? 2.7f : 3.1f) + Draw(rng, 0, 0.3f), beam = eave - 0.30f;
        uint post = norse ? Times(oak, 0.85f) : slav ? t.Dressed : french ? t.Dressed : oak, paint = slav && other ? t.Second : t.Accent;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Post(i), q = Post(i + n - 1);
            if (french || slav)
            {
                float r = french ? 0.15f : 0.19f;
                KitMaterial cut = french || slav ? KitMaterial.Plaster : KitMaterial.Timber;
                int round = m.Pick(10, 6, 4);
                if (m.Far) m.Lathe(cut, post, p.X, p.Z, round, [new(r, foot), new(r, beam)]);
                else if (french) m.Lathe(cut, post, p.X, p.Z, round, [new(r + 0.14f, foot), new(r + 0.14f, foot + 0.18f), new(r + 0.02f, foot + 0.30f), new(r, foot + 0.34f), new(r * 0.86f, beam - 0.42f), new(r + 0.04f, beam - 0.36f), new(r * 0.9f, beam - 0.28f), new(r + 0.13f, beam - 0.06f), new(r + 0.13f, beam + 0.01f), new(0.02f, beam + 0.01f)]);
                else
                    // Turned like the leg of a table: a melon, a neck, another melon.
                    m.Lathe(cut, post, p.X, p.Z, round, m.Middle ? [new(r + 0.07f, foot), new(r + 0.07f, foot + 0.35f), new(r * 1.3f, foot + 0.95f), new(r * 0.62f, foot + 1.52f), new(r * 1.2f, beam - 0.55f), new(r * 0.65f, beam + 0.01f)]
                        : [new(r + 0.07f, foot), new(r + 0.07f, foot + 0.35f), new(r * 0.6f, foot + 0.42f), new(r * 1.35f, foot + 0.95f), new(r * 0.62f, foot + 1.50f), new(r * 0.9f, foot + 1.56f), new(r * 0.62f, foot + 1.62f), new(r * 1.2f, beam - 0.55f), new(r * 0.65f, beam - 0.12f), new(r + 0.05f, beam - 0.06f), new(r + 0.05f, beam + 0.01f), new(0.02f, beam + 0.01f)]);
                if (m.Near) m.Lathe(KitMaterial.Plaster, french ? gold : paint, p.X, p.Z, round, french ? [new(r + 0.01f, beam - 0.40f), new(r + 0.07f, beam - 0.36f), new(r + 0.01f, beam - 0.32f)] : [new(r * 0.75f, foot + 1.52f), new(r * 1.05f, foot + 1.56f), new(r * 0.75f, foot + 1.60f)]);
            }
            else m.Block(KitMaterial.Timber, post, p.X, foot, p.Z, norse ? 0.30f : 0.26f, beam - foot + 0.02f, norse ? 0.30f : 0.26f, Sides.Bottom | Sides.Top, Vector3.UnitY);

            // The plate from post to post, and what holds or hangs under it.
            Vector3 along = Vector3.Normalize(p - q), outward = Vector3.Normalize(new Vector3(p.X + q.X, 0, p.Z + q.Z));
            m.Beam(french ? KitMaterial.Plaster : KitMaterial.Timber, french ? t.Accent : slav ? paint : post, q + new Vector3(0, beam + 0.15f, 0) - along * 0.1f, p + new Vector3(0, beam + 0.15f, 0) + along * 0.1f, 0.24f - 0.006f * (i % 2), 0.32f - 0.008f * (i % 2), true, Vector3.UnitY);
            if (m.Far) continue;
            var f = new Facade((p + q) / 2 + outward * 0.12f, new(outward.Z, 0, -outward.X));
            float gap = Vector3.Distance(p, q);
            if (french)
            {
                for (int k = 0; k < 5 && m.Near; k++)
                {
                    using var _ = m.Within(MonumentFrameOf(f, gap * (k - 2) / 5.2f, beam + 0.02f, -0.002f * (i % 2)));
                    foreach (Vector2[] leaf in MonumentLily) { var c = new Vector3[leaf.Length]; for (int e = 0; e < c.Length; e++) c[e] = new(leaf[e].X * 0.10f, leaf[e].Y * 0.26f, ReferenceEquals(leaf, MonumentLily[0]) ? 0.009f : 0.005f); m.Poly(KitMaterial.Plaster, gold, c); }
                }
            }
            else if (slav)
            {
                // Boards cut like lace.
                int teeth = m.Pick(n == 4 ? 14 : 7, 3, 0);
                float w = (gap - 0.3f) / teeth;
                for (int k = 0; k < teeth; k++)
                    using (m.Within(MonumentFrameOf(f, -gap / 2 + 0.15f + w * (k + 0.5f), beam - 0.28f, -0.02f)))
                        MonumentCut(m, KitMaterial.Planks, k % 2 == 0 ? White : paint, [new(0, 0), new(w * 0.44f, 0.16f), new(w * 0.44f, 0.36f), new(-w * 0.44f, 0.36f), new(-w * 0.44f, 0.16f)], 0, 0.04f);
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                if (french || slav) break;
                // Curved braces: together they make an arch.
                Vector3 b0 = s < 0 ? q : p;
                Vector3 In(float u, float down) => b0 - along * (s * (0.12f + u)) + new Vector3(0, beam - down, 0);
                float r = Math.Min(0.85f, gap * 0.42f);
                m.Beam(KitMaterial.Timber, post, In(0, r), In(r * 0.38f, r * 0.34f), 0.12f, 0.15f, m.Near);
                m.Beam(KitMaterial.Timber, post, In(r * 0.38f, r * 0.34f), In(r, -0.03f), 0.118f, 0.148f, m.Near);
            }
            // Railings on the slanting sides; one walks in from the four others. A square one has them beside a gap.
            bool rail = n == 8 ? i % 2 == 1 : false;
            if (!rail) continue;
            m.Beam(french ? KitMaterial.Plaster : KitMaterial.Timber, slav ? paint : post, q + new Vector3(0, foot + 0.92f, 0), p + new Vector3(0, foot + 0.92f, 0), 0.14f, 0.09f, false);
            for (int k = 1; k < 7 && m.Near; k++)
            {
                Vector3 c = Vector3.Lerp(q, p, k / 7f);
                if (norse && k < 6)
                {
                    Vector3 e = Vector3.Lerp(q, p, (k + 1) / 7f);
                    m.Beam(KitMaterial.Timber, k % 2 == 0 ? t.Accent : post, c + new Vector3(0, foot + (k % 2 == 0 ? 0.06f : 0.88f), 0), e + new Vector3(0, foot + (k % 2 == 0 ? 0.88f : 0.06f), 0), 0.07f - 0.004f * (k % 2), 0.07f, false);
                }
                else if (!norse) m.Lathe(french ? KitMaterial.Plaster : KitMaterial.Timber, slav && k % 2 == 0 ? paint : post, c.X, c.Z, 6, [new(0.05f, foot), new(0.075f, foot + 0.28f), new(0.04f, foot + 0.55f), new(0.05f, foot + 0.89f)]);
            }
        }

        float over = half + (norse ? 0.72f : 0.62f);
        KitMaterial cover = norse || slav ? KitMaterial.Planks : french ? KitMaterial.Slate : seed % 4 == 1 ? KitMaterial.Thatch : KitMaterial.RoofTile;
        uint coat = norse ? t.RoofTint : slav ? Mix(Rgb(0.62f, 0.56f, 0.50f), t.Second, other ? 0.55f : 0.15f) : french ? t.RoofTint : seed % 4 == 1 ? Reed(rng) : Tiles(rng);
        if (french)
        {
            float peak = eave + over * Draw(rng, 1.45f, 1.8f);
            if (other)
            {
                // A low skirt, a drum with windows, and the cone on that.
                float y1 = eave + 1.45f, y2 = y1 + 1.25f;
                peak = y2 + Draw(rng, 2.3f, 2.8f);
                MonumentTent(m, cover, coat, oak, n, half, over, eave, m.Far ? [new(1.1f, y1)] : [new(over, eave + 0.08f), new(over * 0.62f, eave + 0.72f), new(1.06f, y1 + 0.02f)]);
                MonumentPrism(m, KitMaterial.Plaster, t.Dressed, n, [new(1.10f, y1 - 0.12f), new(1.10f, y2 - 0.12f), new(1.24f, y2), new(1.24f, y2 + 0.05f)]);
                for (int i = 0; i < n; i++) MonumentBlindArch(m, MonumentSide(i, n, 1.10f, y1), 0, 0.12f, 0.46f, 0.88f, t.Dressed);
                MonumentPrism(m, cover, coat, n, m.Far ? [new(0.9f, y2), new(1.42f, y2), new(0.04f, peak)] : [new(0.3f, y2 + 0.2f), new(1.42f, y2 - 0.01f), new(1.42f, y2 + 0.06f), new(0.88f, y2 + 0.72f), new(0.05f, peak)]);
            }
            else MonumentTent(m, cover, coat, oak, n, half, over, eave, m.Far ? [new(0.04f, peak)] : [new(over, eave + 0.08f), new(over * 0.62f, eave + (peak - eave) * 0.26f), new(0.05f, peak)]);
            m.Lathe(KitMaterial.Plaster, gold, 0, 0, m.Pick(8, 5, 4), [new(0.10f, peak - 0.25f), new(0.05f, peak + 0.10f), new(0.17f, peak + 0.28f), new(0.15f, peak + 0.42f), new(0.02f, peak + 0.60f)]);
            if (!m.Far) using (m.At(0, peak + 0.5f, 0)) MonumentLilyTop(m, 0.36f);
        }
        else if (norse)
        {
            // Two roofs, one above the other, and dragons at the four corners that face the winds.
            float y1 = eave + 1.35f, y2 = y1 + 0.85f, peak = y2 + Draw(rng, 2.5f, 3.2f);
            MonumentTent(m, cover, coat, oak, n, half, over, eave, m.Far ? [new(1.28f, y1)] : [new(over, eave + 0.07f), new(1.28f, y1 + 0.03f)]);
            MonumentPrism(m, KitMaterial.Timber, post, n, [new(1.32f, y1 - 0.1f), new(1.32f, y2 + 0.05f)]);
            for (int i = 0; i < n && !m.Far; i++) m.Slab(MonumentSide(i, n, 1.32f, y1), KitMaterial.Timber, i % 2 == 0 ? t.Accent : t.Second, -0.36f, 0.36f, 0.22f, 0.58f, 0.05f);
            MonumentTent(m, cover, coat, oak, n, 1.32f, 1.82f, y2, m.Far ? [new(0.04f, peak)] : [new(1.82f, y2 + 0.06f), new(0.95f, y2 + 1.0f), new(0.05f, peak)]);
            var hide = new MonumentFinish(KitMaterial.Timber, Times(oak, 0.95f), Times(oak, 1.2f));
            for (int i = 0; i < 4 && !m.Far; i++)
            {
                float a = MathF.Tau * (i + 0.25f + (other ? 0.25f : 0)) / 4, r = over / MathF.Cos(MathF.PI / n) - 0.30f;
                Sculpt(m, MonumentDragon(m.Near ? 1 : 2), hide, new(MathF.Sin(a) * r, eave - 0.12f, MathF.Cos(a) * r), a, 0.46f);
            }
            if (other) Sculpt(m, MonumentDragon(lod), MonumentGilt, new(0, peak - 0.35f, 0), 0, 0.62f);
            else Flagpole(m, 0, peak - 0.1f, 0, 1.7f, oak);
        }
        else if (slav)
        {
            float peak = eave + Draw(rng, 3.4f, 4.2f);
            MonumentTent(m, cover, coat, oak, n, half, over, eave, m.Far ? [new(0.20f, peak)] : [new(over, eave + 0.08f), new(over * 0.70f, eave + 0.55f), new(0.24f, peak)]);
            for (int i = 0; i < n && !m.Far; i++)
            {
                // Rounded gables stand round the foot of the tent.
                float w = Math.Min(side * 0.40f, 0.95f);
                using var _ = m.Within(MonumentFrameOf(MonumentSide(i, n, half + 0.02f, eave + 0.25f), 0, 0));
                MonumentCut(m, KitMaterial.Planks, paint, [new(-w, 0), new(w, 0), new(w * 0.94f, w * 0.42f), new(w * 0.52f, w * 0.88f), new(0, w * 1.22f), new(-w * 0.52f, w * 0.88f), new(-w * 0.94f, w * 0.42f)], -0.55f, 0.08f);
                m.Poly(KitMaterial.Plaster, gold, [new(-w * 0.62f, w * 0.12f, 0.085f), new(w * 0.62f, w * 0.12f, 0.085f), new(w * 0.44f, w * 0.58f, 0.085f), new(0, w * 0.90f, 0.085f), new(-w * 0.44f, w * 0.58f, 0.085f)]);
            }
            uint dome = other ? gold : t.Second;
            m.Lathe(KitMaterial.Plaster, t.Dressed, 0, 0, m.Pick(10, 6, 5), [new(0.29f, peak - 0.15f), new(0.27f, peak + 0.42f), new(0.34f, peak + 0.48f), new(0.2f, peak + 0.5f)]);
            m.Lathe(KitMaterial.Plaster, dome, 0, 0, m.Pick(12, 8, 5), m.Far ? [new(0.2f, peak + 0.45f), new(0.5f, peak + 0.85f), new(0.03f, peak + 1.6f)] : [new(0.24f, peak + 0.46f), new(0.46f, peak + 0.68f), new(0.50f, peak + 0.88f), new(0.38f, peak + 1.14f), new(0.14f, peak + 1.40f), new(0.04f, peak + 1.66f)]);
            using (m.At(0, peak + 1.55f, 0)) MonumentCross(m, KitMaterial.Plaster, gold, 0.95f, 0.07f, 2);
        }
        else
        {
            float y1 = eave + 1.75f, peak = y1 + 2.3f;
            MonumentTent(m, cover, coat, oak, n, half, over, eave, m.Far ? [new(0.7f, y1)] : [new(over, eave + (cover == KitMaterial.Thatch ? 0.22f : 0.08f)), new(0.60f, y1 + 0.06f)]);
            MonumentPrism(m, KitMaterial.Timber, oak, n, [new(0.66f, y1 - 0.1f), new(0.66f, y1 + 0.75f)]);
            for (int i = 0; i < n; i++) if (m.Near) m.Quad(KitMaterial.Iron, Rgb(0.25f, 0.23f, 0.21f), MonumentSide(i, n, 0.66f, y1).At(-0.17f, 0.12f, 0.008f), MonumentSide(i, n, 0.66f, y1).At(0.17f, 0.12f, 0.008f), MonumentSide(i, n, 0.66f, y1).At(0.17f, 0.62f, 0.008f), MonumentSide(i, n, 0.66f, y1).At(-0.17f, 0.62f, 0.008f));
            MonumentPrism(m, cover, coat, n, [new(0.05f, y1 + 0.85f), new(1.0f, y1 + 0.62f), new(1.0f, y1 + 0.70f), new(0.05f, peak)]);
            Flagpole(m, 0, peak - 0.1f, 0, 1.5f, oak);
        }
        return m.Mesh;
    }

    /// <summary>The stones of a round arch, one of each colour by turns, on a wall.</summary>
    private static void MonumentVoussoirs(Mason m, in Facade f, float x, float y, float inner, float outer, int count, uint one, uint two, float proud)
    {
        for (int i = 0; i < count; i++)
        {
            float a = MathF.PI * i / count, b = MathF.PI * (i + 1) / count;
            Vector3 P(in Facade g, float r, float at) => g.At(x + r * MathF.Cos(at), y + r * MathF.Sin(at), proud);
            m.Quad(KitMaterial.Plaster, i % 2 == 0 ? one : two, P(f, inner, a), P(f, outer, a), P(f, outer, b), P(f, inner, b));
        }
    }
}
