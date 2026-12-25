// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Landmarks that every culture has, each in its own stone: statues, columns, fountains. They stand free
/// on squares and in parks, so none of them has a back.
/// </summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> Monuments(Culture culture) =>
    [
        new(Structure.Statue, (s, _, l) => MonumentStatue(culture, s, l), 2600, 560, 110),
        new(Structure.RiderStatue, (s, _, l) => MonumentRiderStatue(culture, s, l), 3000, 700, 150),
        new(Structure.Obelisk, (s, _, l) => MonumentObelisk(culture, s, l), 4600, 1600, 300),
        new(Structure.Column, (s, _, l) => MonumentColumn(culture, s, l), 5200, 950, 280),
        new(Structure.WaysideCross, (s, _, l) => MonumentWaysideCross(culture, s, l), 1500, 440, 140),
        new(Structure.Fountain, (s, _, l) => MonumentFountain(culture, s, l), 5200, 1700, 360),
        new(Structure.Pavilion, (s, _, l) => MonumentPavilion(culture, s, l), 4800, 1700, 330),
        new(Structure.TriumphalArch, (s, _, l) => MonumentArch(culture, s, l), 8000, 2900, 520),
    ];

    /// <summary>What the monuments of one culture are made of.</summary>
    /// <param name="Dressed">The finer stone of mouldings, steps and capitals.</param>
    /// <param name="Accent">The colour its painters like best; <paramref name="Second"/> goes beside it.</param>
    private sealed record MonumentTaste(Culture Culture, KitMaterial Wall, uint Tint, KitMaterial Trim, uint Dressed, uint Accent, uint Second,
                                        uint Timber, KitMaterial Roof, uint RoofTint, MonumentFinish Figure, MonumentFinish Metal);

    private static MonumentTaste MonumentTasteOf(Culture culture, Rng rng)
    {
        bool cast = Chance(rng, 0.5f);
        float shade = Draw(rng, 0.92f, 1);
        uint S(float r, float g, float b) => Times(Rgb(r, g, b), shade);
        return culture switch
        {
            Culture.Norse => new(culture, KitMaterial.Rubble, S(0.80f, 0.84f, 0.90f), KitMaterial.Ashlar, S(0.66f, 0.69f, 0.74f), Rgb(0.62f, 0.15f, 0.10f), Rgb(0.86f, 0.62f, 0.22f),
                                 Times(Rgb(0.40f, 0.32f, 0.27f), shade), KitMaterial.Planks, Rgb(0.42f, 0.36f, 0.32f), cast ? MonumentBronze : MonumentGranite, MonumentGilt),
            Culture.French => new(culture, KitMaterial.Ashlar, S(1.00f, 0.96f, 0.85f), KitMaterial.Ashlar, S(1.00f, 0.98f, 0.92f), Rgb(0.20f, 0.28f, 0.62f), Rgb(0.94f, 0.74f, 0.28f),
                                  Rgb(0.60f, 0.48f, 0.38f), KitMaterial.Slate, Rgb(0.76f, 0.86f, 1.00f), cast ? MonumentBronze : MonumentLimestone, MonumentGilt),
            Culture.Slavic => new(culture, KitMaterial.Brick, S(1.00f, 0.86f, 0.80f), KitMaterial.Plaster, S(0.98f, 0.97f, 0.94f), Rgb(0.70f, 0.18f, 0.13f), Rgb(0.20f, 0.46f, 0.36f),
                                  Rgb(0.72f, 0.54f, 0.38f), KitMaterial.Slate, Rgb(0.46f, 0.74f, 0.58f), cast ? MonumentGilt : MonumentBronze, MonumentGilt),
            Culture.Iberian => new(culture, KitMaterial.Ashlar, S(1.00f, 0.85f, 0.60f), KitMaterial.Ashlar, S(1.00f, 0.92f, 0.74f), Rgb(0.18f, 0.40f, 0.70f), Rgb(0.92f, 0.66f, 0.22f),
                                   Rgb(0.62f, 0.44f, 0.32f), KitMaterial.RoofTile, Rgb(1.00f, 0.92f, 0.82f), cast ? MonumentBronze : MonumentMarble, MonumentBronze),
            _ => new(culture, KitMaterial.Ashlar, S(0.95f, 0.93f, 0.87f), KitMaterial.Ashlar, S(1.00f, 0.99f, 0.95f), Rgb(0.68f, 0.14f, 0.12f), Rgb(0.93f, 0.74f, 0.28f),
                     Rgb(0.56f, 0.46f, 0.40f), KitMaterial.Slate, Rgb(0.82f, 0.84f, 0.88f), cast ? MonumentBronze : MonumentLimestone, MonumentGilt)
        };
    }

    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>
    /// A body with four or eight flat sides about the local origin. Unlike a lathe's its profile gives the
    /// distance from the middle to a side, which is what one builds with.
    /// </summary>
    private static void MonumentPrism(Mason m, KitMaterial material, uint tint, int sides, ReadOnlySpan<Vector2> profile, float x = 0, float z = 0)
    {
        float reach = 1 / MathF.Cos(MathF.PI / sides);
        Span<Vector2> p = stackalloc Vector2[profile.Length];
        for (int i = 0; i < p.Length; i++) p[i] = new(profile[i].X * reach, profile[i].Y);
        m.Lathe(material, tint, x, z, sides, p, false, 0.5f);
    }

    /// <summary>Steps all round, the lowest as wide as given, closed on top. Returns the height reached.</summary>
    private static float MonumentSteps(Mason m, KitMaterial material, uint tint, int sides, float half, int count, float rise, float tread)
    {
        if (m.Far)
        {
            MonumentPrism(m, material, tint, sides, [new(half - tread * (count - 1) * 0.4f, 0), new(half - tread * (count - 1) * 0.4f, count * rise), new(0.02f, count * rise)]);
            return count * rise;
        }
        for (int i = 0; i < count; i++)
        {
            float a = half - i * tread, y = i * rise;
            // Each tread runs a little way under the next step; the last one is a floor.
            MonumentPrism(m, material, i % 2 == 0 ? tint : Times(tint, 0.95f), sides, [new(a, y), new(a, y + rise), new(i == count - 1 ? 0.02f : a - tread - 0.05f, y + rise)]);
        }
        return count * rise;
    }

    /// <summary>A frame standing on a wall: x along it, y up, z out of it.</summary>
    private static Matrix4x4 MonumentFrameOf(in Facade f, float x, float y, float z = 0)
    {
        Vector3 at = f.At(x, y, z);
        return new(f.Right.X, f.Right.Y, f.Right.Z, 0, 0, 1, 0, 0, f.Out.X, f.Out.Y, f.Out.Z, 0, at.X, at.Y, at.Z, 1);
    }

    /// <summary>A painted shield on a wall, parted down the middle or crossed.</summary>
    private static void MonumentShield(Mason m, in Facade f, float x, float y, float w, float h, float proud, uint field, uint charge, int design)
    {
        if (m.Far) return;
        float a = w / 2, waist = y + h * 0.42f, low = y + h * 0.16f;
        ReadOnlySpan<Vector2> right = [new(x, y), new(x + a * 0.62f, low), new(x + a, waist), new(x + a, y + h), new(x, y + h)];
        Span<Vector3> p = stackalloc Vector3[5];
        for (int i = 0; i < 5; i++) p[i] = f.At(right[i], proud);
        m.Poly(KitMaterial.Plaster, field, p);
        for (int i = 0; i < 5; i++) p[4 - i] = f.At(2 * x - right[i].X, right[i].Y, proud);
        m.Poly(KitMaterial.Plaster, design == 0 ? charge : field, p);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = f.At(x + s * (right[i].X - x), right[i].Y), d = f.At(x + s * (right[i + 1].X - x), right[i + 1].Y), o = f.Out * proud;
                if (s > 0) m.Quad(KitMaterial.Plaster, field, c, d, d + o, c + o);
                else m.Quad(KitMaterial.Plaster, field, d, c, c + o, d + o);
            }
        if (design == 0 || !m.Near) return;
        // A cross, or a chevron.
        float t = w * 0.11f, over = proud + 0.006f;
        if (design == 1)
        {
            m.Quad(KitMaterial.Plaster, charge, f.At(x - t, y + h * 0.10f, over), f.At(x + t, y + h * 0.10f, over), f.At(x + t, y + h, over), f.At(x - t, y + h, over));
            float bar = y + h * 0.60f;
            m.Quad(KitMaterial.Plaster, charge, f.At(x + t, bar - t, over), f.At(x + a, bar - t, over), f.At(x + a, bar + t, over), f.At(x + t, bar + t, over));
            m.Quad(KitMaterial.Plaster, charge, f.At(x - a, bar - t, over), f.At(x - t, bar - t, over), f.At(x - t, bar + t, over), f.At(x - a, bar + t, over));
        }
        else
        {
            float peak = y + h * 0.72f, foot = y + h * 0.40f;
            m.Quad(KitMaterial.Plaster, charge, f.At(x, peak - 2 * t, over), f.At(x + a * 0.95f, foot, over), f.At(x + a * 0.95f, foot + 2 * t, over), f.At(x, peak, over));
            m.Quad(KitMaterial.Plaster, charge, f.At(x - a * 0.95f, foot, over), f.At(x, peak - 2 * t, over), f.At(x, peak, over), f.At(x - a * 0.95f, foot + 2 * t, over));
        }
    }

    /// <summary>A raised border round a panel of a plinth.</summary>
    private static void MonumentFrame(Mason m, in Facade f, float x0, float x1, float y0, float y1, float wide, float proud, KitMaterial material, uint tint)
    {
        if (!m.Near) return;
        m.Slab(f, material, tint, x0, x1, y0, y0 + wide, proud);
        m.Slab(f, material, tint, x0, x1, y1 - wide, y1, proud);
        m.Slab(f, material, tint, x0, x0 + wide, y0 + wide, y1 - wide, proud * 0.9f);
        m.Slab(f, material, tint, x1 - wide, x1, y0 + wide, y1 - wide, proud * 0.9f);
    }

    /// <summary>A smooth tablet with lines of letters, too worn to read.</summary>
    private static void MonumentLetters(Mason m, in Facade f, float x0, float x1, float y0, float y1, uint stone)
    {
        if (!m.Near) return;
        const float proud = 0.05f;
        m.Slab(f, KitMaterial.Plaster, stone, x0 - 0.08f, x1 + 0.08f, y0 - 0.08f, y1 + 0.08f, proud - 0.0025f);
        uint tint = Times(stone, 0.40f);
        int lines = Math.Max(3, (int)((y1 - y0) / 0.15f));
        float step = (y1 - y0) / lines;
        for (int i = 0; i < lines; i++)
        {
            float y = y1 - (i + 0.5f) * step, x = x0;
            for (int k = 0; x < x1 - 0.05f; k++)
            {
                float word = Math.Min(x1 - x, 0.05f + 0.13f * ((k * 7 + i * 5) % 4) / 3f);
                m.Quad(KitMaterial.Plaster, tint, f.At(x, y - step * 0.22f, proud), f.At(x + word, y - step * 0.22f, proud), f.At(x + word, y + step * 0.22f, proud), f.At(x, y + step * 0.22f, proud));
                x += word + 0.035f;
            }
        }
    }

    /// <summary>
    /// A boulder split from the rock and left as it was, flat enough on top to stand something on, with a
    /// band of runes cut round it and painted red.
    /// </summary>
    private static void MonumentBoulder(Mason m, in MonumentTaste t, float rx, float rz, float h, int seed)
    {
        const int around = 12, up = 5;
        var rng = new Rng(seed * 5 + 1);
        var rough = new float[around, up];
        for (int i = 0; i < around; i++) for (int j = 0; j < up; j++) rough[i, j] = Draw(rng, -0.09f, 0.08f);
        Vector2[] profile = [new(1, 0), new(1.0f, 0.24f), new(0.93f, 0.62f), new(0.76f, 0.90f), new(0.55f, 1)];
        int step = m.Pick(1, 2, 3), rows = m.Far ? 2 : up;
        uint rock = Times(t.Tint, 0.66f);
        Vector3 P(int k, int row, float grow = 1)
        {
            k %= around;
            float a = MathF.Tau * (k + rough[k, 0] * 3) / around, r = profile[row].X * (1 + (row == up - 1 ? 0 : rough[k, row])) * grow;
            return new(MathF.Sin(a) * rx * r, (profile[row].Y + (row is 0 or up - 1 ? 0 : rough[k, up - 1] * 0.7f)) * h, MathF.Cos(a) * rz * r);
        }
        for (int i = 0; i < around; i += step)
            for (int j = 0; j < rows; j++)
            {
                int low = m.Far ? j * (up - 1) : j, high = m.Far ? up - 1 : j + 1;
                uint tint = Mix(Times(rock, 0.93f + 0.07f * ((i * 7 + j * 5) % 4) / 3f), Rgb(0.42f, 0.48f, 0.30f), j == 0 ? 0.25f : (i * 3 + j) % 4 == 0 ? 0.16f : 0.04f);
                Vector3 a = P(i, low), b = P(i + step, low);
                if (high == up || m.Far && j == 1) { m.Poly(KitMaterial.Plaster, rock, [a, b, new(0, h, 0)]); continue; }
                Vector3 c = P(i + step, high), d = P(i, high);
                if (m.Near && j == 1)
                {
                    // The band is part of the rock's own faces, in both halves of each.
                    Vector3 On(float x, float y) => y > x ? a + (d - a) * y + (c - d) * x : a + (b - a) * x + (c - b) * y;
                    m.Poly(KitMaterial.Plaster, tint, [a, b, On(1, 0.18f), On(0.18f, 0.18f)]);
                    m.Poly(KitMaterial.Plaster, t.Accent, [On(0.18f, 0.18f), On(1, 0.18f), On(1, 0.70f), On(0.70f, 0.70f)]);
                    m.Poly(KitMaterial.Plaster, tint, [On(0.70f, 0.70f), On(1, 0.70f), c]);
                    m.Poly(KitMaterial.Plaster, tint, [a, On(0.18f, 0.18f), On(0, 0.18f)]);
                    m.Poly(KitMaterial.Plaster, t.Accent, [On(0, 0.18f), On(0.18f, 0.18f), On(0.70f, 0.70f), On(0, 0.70f)]);
                    m.Poly(KitMaterial.Plaster, tint, [On(0, 0.70f), On(0.70f, 0.70f), c, d]);
                    Vector3 under = Vector3.Normalize(Vector3.Cross(b - a, c - a)), above = Vector3.Normalize(Vector3.Cross(c - a, d - a));
                    uint bone = Rgb(0.90f, 0.86f, 0.74f);
                    for (int k = 0; k < 4; k++)
                    {
                        float x = (k + 0.5f) / 4, over = k % 2 == 0 ? 1.4f : 1.75f, lean = ((i * 5 + k * 3) % 3 - 1) * 0.05f;
                        void Stroke(float x0, float y0, float x1, float y1)
                        {
                            bool upper = y0 + y1 > x0 + x1;
                            Vector3 lift = (upper ? above : under) * 0.005f, wide = Vector3.Normalize(upper ? c - d : b - a) * 0.022f;
                            m.Quad(KitMaterial.Plaster, bone, On(x0, y0) + lift - wide, On(x0, y0) + lift + wide, On(x1, y1) + lift + wide, On(x1, y1) + lift - wide);
                        }
                        // A long stroke that crosses the fold in the face bends there, or it would sink into the rock.
                        float fold = (x - lean - 0.27f) / (0.34f - 2 * lean);
                        if (fold is > 0.03f and < 0.97f)
                        {
                            float fx = x - lean + 2 * lean * fold, fy = 0.27f + 0.34f * fold;
                            Stroke(x - lean, 0.27f, fx, fy);
                            Stroke(fx, fy, x + lean, 0.61f);
                        }
                        else Stroke(x - lean, 0.27f, x + lean, 0.61f);
                        if ((i + k) % 3 == 0) continue;
                        // The twig points to the side where it stays on one half of the face.
                        Vector3 twig = (k < 2 ? above : under) * (0.005f * over);
                        if (k == 1) m.Quad(KitMaterial.Plaster, bone, On(x - 0.10f, 0.40f) + twig, On(x, 0.50f) + twig, On(x, 0.56f) + twig, On(x - 0.10f, 0.46f) + twig);
                        else m.Quad(KitMaterial.Plaster, bone, On(x, 0.50f) + twig, On(x + 0.10f, 0.36f) + twig, On(x + 0.10f, 0.42f) + twig, On(x, 0.56f) + twig);
                    }
                    continue;
                }
                m.Poly(KitMaterial.Plaster, tint, [a, b, c]);
                m.Poly(KitMaterial.Plaster, tint, [a, c, d]);
            }
    }

    // ---- Statues ----------------------------------------------------------------------------------

    /// <summary>
    /// A king, saint, warrior or scholar on a plinth, five to six metres high all told.
    /// </summary>
    private static KitMesh MonumentStatue(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 101);
        var m = new Mason("statue", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        var who = (Likeness)(seed % 4);
        if (culture == Culture.English && seed % 8 == 1) who = Likeness.Queen;
        if (culture == Culture.Norse && who == Likeness.Saint) who = Likeness.Warrior;
        float scale = Draw(rng, 1.58f, 1.72f), high = Draw(rng, 2.0f, 2.6f);
        int design = rng.NextInt(3), sides = culture is Culture.English or Culture.French && Chance(rng, 0.5f) ? 8 : 4;
        float top;
        if (culture == Culture.Norse && Chance(rng, 0.6f))
        {
            // The rock itself, with a ring of stones about it.
            MonumentPrism(m, KitMaterial.Cobble, t.Tint, 8, [new(1.65f, 0), new(1.60f, 0.16f), new(0.02f, 0.17f)]);
            top = Math.Min(high, 2.1f);
            MonumentBoulder(m, t, 1.35f, 1.25f, top, seed);
            top -= 0.03f;
        }
        else
        {
            float foot = MonumentSteps(m, t.Trim == KitMaterial.Plaster ? KitMaterial.Ashlar : t.Trim, t.Dressed, sides, 1.66f, 2, 0.19f, 0.33f);
            top = foot + high;
            float half = sides == 8 ? 0.70f : 0.66f;
            if (m.Far) MonumentPrism(m, t.Wall, t.Tint, 4, [new(half + 0.05f, foot), new(half + 0.05f, top), new(0.02f, top)]);
            else
            {
                MonumentPrism(m, t.Trim, t.Dressed, sides, [new(half + 0.24f, foot), new(half + 0.24f, foot + 0.18f), new(half + 0.12f, foot + 0.30f), new(half, foot + 0.38f)]);
                MonumentPrism(m, t.Wall, t.Tint, sides, [new(half, foot + 0.36f), new(half, top - 0.36f)]);
                MonumentPrism(m, t.Trim, t.Dressed, sides, [new(half, top - 0.38f), new(half + 0.10f, top - 0.26f), new(half + 0.20f, top - 0.18f), new(half + 0.20f, top - 0.06f), new(half + 0.10f, top), new(0.02f, top)]);
                float wide = sides == 8 ? half * 0.78f : half * 1.72f, y0 = foot + 0.50f, y1 = top - 0.48f;
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -half, half, -half, half);
                    if (sides == 4) MonumentFrame(m, f, -wide / 2, wide / 2, y0, y1, 0.07f, 0.045f, t.Trim, t.Dressed);
                    float sw = sides == 8 ? 0.46f : 0.68f, sh = Math.Min(sw * 1.25f, y1 - y0 - 0.3f);
                    if (s % 2 == 0 || sides == 8) MonumentShield(m, f, 0, (y0 + y1 - sh) / 2, sw, sh, 0.055f, s % 2 == 0 ? t.Accent : t.Second, s % 2 == 0 ? t.Second : t.Accent, design);
                    else MonumentLetters(m, f, -wide / 2 + 0.22f, wide / 2 - 0.22f, y0 + 0.22f, y1 - 0.22f, t.Dressed);
                }
            }
        }
        // The slab the figure was cast or carved with.
        if (!m.Far) MonumentPrism(m, t.Figure.Material, t.Figure.Tint, 8, [new(0.60f, top - 0.02f), new(0.57f, top + 0.10f), new(0.02f, top + 0.10f)]);
        Sculpt(m, MonumentPerson(who, culture, seed, lod), t.Figure, new(0, top + (m.Far ? 0 : 0.08f), 0), 0, scale);
        m.Mesh.Footprint = new(1.7f, 1.7f);
        return m.Mesh;
    }

    /// <summary>A horseman on a high plinth, seven to eight metres to the top of his head.</summary>
    private static KitMesh MonumentRiderStatue(Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 211);
        var m = new Mason("rider statue", seed, lod);
        MonumentTaste t = MonumentTasteOf(culture, rng);
        float scale = Draw(rng, 1.52f, 1.62f), high = Draw(rng, 2.7f, 3.3f), hw = 1.02f, hd = 2.05f;
        int design = rng.NextInt(3);
        KitMaterial step = t.Trim == KitMaterial.Plaster ? KitMaterial.Ashlar : t.Trim;
        float top;
        if (culture == Culture.Norse && Chance(rng, 0.5f))
        {
            m.Taper(KitMaterial.Cobble, t.Tint, 0, 0, 0, 4.2f, 6.2f, 4.0f, 6.0f, 0.18f);
            top = high - 0.2f;
            MonumentBoulder(m, t, 1.85f, 2.95f, top, seed);
            top -= 0.04f;
        }
        else
        {
            const float rise = 0.2f;
            for (int i = 0; i < (m.Far ? 1 : 2); i++)
                m.Block(step, i == 0 ? t.Dressed : Times(t.Dressed, 0.95f), 0, m.Far ? 0 : i * rise, 0, 4.3f - i * 0.7f, m.Far ? 2 * rise : rise, 6.3f - i * 0.7f);
            float foot = 2 * rise;
            top = foot + high;
            void Moulding(float low, float up, float a, float b) => m.Taper(t.Trim, t.Dressed, 0, low, 0, 2 * (hw + a), 2 * (hd + a), 2 * (hw + b), 2 * (hd + b), up - low, false, true);
            if (m.Far) m.Block(t.Wall, t.Tint, 0, foot, 0, 2 * hw + 0.1f, high, 2 * hd + 0.1f);
            else
            {
                m.Block(t.Trim, t.Dressed, 0, foot, 0, 2 * hw + 0.5f, 0.24f, 2 * hd + 0.5f);
                Moulding(foot + 0.24f, foot + 0.44f, 0.19f, 0.003f);
                m.Block(t.Wall, t.Tint, 0, foot + 0.4f, 0, 2 * hw, high - 0.8f, 2 * hd, Sides.Bottom | Sides.Top);
                Moulding(top - 0.42f, top - 0.24f, 0.003f, 0.22f);
                m.Block(t.Trim, t.Dressed, 0, top - 0.24f, 0, 2 * hw + 0.5f, 0.24f, 2 * hd + 0.5f, Sides.None);
                float y0 = foot + 0.62f, y1 = top - 0.60f;
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                    float w = s % 2 == 0 ? hw : hd;
                    // Pilasters at the corners hold the panels between them.
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                        m.Slab(f, t.Trim, t.Dressed, k > 0 ? w - 0.26f : -w - (s % 2 == 0 ? 0.06f : 0), k > 0 ? w + (s % 2 == 0 ? 0.06f : 0) : -w + 0.26f, foot + 0.42f, top - 0.40f, 0.06f);
                    if (s % 2 == 0)
                    {
                        MonumentFrame(m, f, -w + 0.34f, w - 0.34f, y0, y1, 0.07f, 0.045f, t.Trim, t.Dressed);
                        if (s == 0) MonumentShield(m, f, 0, (y0 + y1 - 1.08f) / 2, 0.88f, 1.08f, 0.07f, t.Accent, t.Second, design);
                        else MonumentLetters(m, f, -w + 0.55f, w - 0.55f, y0 + 0.22f, y1 - 0.22f, t.Dressed);
                        continue;
                    }
                    MonumentFrame(m, f, -w + 0.34f, w - 0.34f, y0, y1, 0.08f, 0.05f, t.Trim, t.Dressed);
                    if (!m.Near) continue;
                    // The host that followed him, in low relief on smooth stone.
                    m.Slab(f, KitMaterial.Plaster, Times(t.Dressed, 0.86f), -w + 0.42f, w - 0.42f, y0 + 0.08f, y1 - 0.08f, 0.02f);
                    using var _ = m.Within(MonumentFrameOf(f, 0, y0 + 0.1f, 0.02f));
                    for (int i = 0; i < 9; i++)
                    {
                        float x = (2 * w - 1.05f) * ((i + 0.5f) / 9 - 0.5f), tall = (y1 - y0 - 0.2f) * (0.66f + 0.06f * ((i * 5 + seed) % 3));
                        m.Taper(KitMaterial.Plaster, t.Dressed, x, 0, 0, 0.25f, 0.13f, 0.19f, 0.15f, tall * 0.76f);
                        m.Taper(KitMaterial.Plaster, t.Dressed, x, tall * 0.76f, 0.02f, 0.10f, 0.10f, 0.13f, 0.14f, tall * 0.24f);
                        if (i % 2 == 0) m.Block(KitMaterial.Plaster, t.Dressed, x + 0.17f, 0, 0, 0.035f, y1 - y0 - 0.24f, 0.09f);
                    }
                }
            }
        }
        if (!m.Far) m.Block(t.Figure.Material, t.Figure.Tint, 0, top - 0.02f, 0.02f, 1.35f, 0.12f, 3.5f, Sides.None);
        Sculpt(m, MonumentRider(culture, seed, lod), t.Figure, new(0, top + (m.Far ? 0 : 0.09f), 0.02f), 0, scale);
        m.Mesh.Footprint = new(2.15f, 3.15f);
        return m.Mesh;
    }
}
