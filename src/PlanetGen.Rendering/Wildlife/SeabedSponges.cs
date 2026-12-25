using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The sponges: pipes, barrels, and the glass ones of the deep.</summary>
internal static class SeabedSponges
{
    /// <summary>A clump of pipes, open at the top and dark inside.</summary>
    public static void Tubes(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (int pipes, float tall, float thick, float flare, uint skin, uint lip) = individual switch
        {
            0 => (7, 0.70f, 0.060f, 1.05f, Hue.Of(0.94f, 0.78f, 0.26f), Hue.Of(1f, 0.92f, 0.52f)),
            1 => (5, 1.15f, 0.072f, 1.10f, Hue.Of(0.56f, 0.44f, 0.74f), Hue.Of(0.78f, 0.70f, 0.92f)),
            2 => (9, 0.48f, 0.042f, 0.92f, Hue.Of(0.92f, 0.46f, 0.26f), Hue.Of(1f, 0.70f, 0.48f)),
            _ => (4, 0.56f, 0.075f, 1.65f, Hue.Of(0.92f, 0.58f, 0.68f), Hue.Of(1f, 0.82f, 0.86f))
        };
        m.With(KitMaterial.Coral, 3);
        int sides = lod switch { 0 => 8, 1 => 5, _ => 4 };
        for (int i = 0; i < pipes; i++)
        {
            if (lod == 2 && i >= 4) break;
            float a = i * 2.39996f + rng.Range(-0.3f, 0.3f), out_ = MathF.Sqrt(i / (float)pipes), h = tall * (1 - 0.5f * out_) * rng.Range(0.8f, 1.15f), r = thick * rng.Range(0.85f, 1.15f);
            Vector3 side = Growing.Towards(a, 0), foot = side * (out_ * thick * 3.4f);
            Vector3 lean = side * (0.10f + 0.35f * out_) + new Vector3(rng.Range(-0.08f, 0.08f), 0, rng.Range(-0.08f, 0.08f));
            int salt = 20 + individual * 16 + i;
            uint tone = Hue.Vary(skin, ref rng), low = Hue.Shade(tone, 0.66f), dark = Hue.Shade(tone, 0.24f);
            Vector3 Bend(int row, int c, Vector3 p)
            {
                float t = MathF.Max(0, p.Y / h), k = 1 + (lod == 0 ? 0.20f * (Growing.Noise(new Vector3(row * 1.4f, c * 0.9f, 0), salt) - 0.5f) : 0);
                return foot + new Vector3(p.X * k, p.Y, p.Z * k) + lean * (h * t * t * 0.6f + h * t * 0.25f);
            }
            if (lod == 0)
                m.Turned([new(r * 0.85f, -0.15f), new(r * 0.95f, h * 0.30f), new(r * 1.08f, h * 0.68f), new(r * flare, h * 0.97f), new(r * (flare - 0.16f), h), new(r * (flare * 0.74f), h * 0.93f), new(0, h * 0.55f)],
                         sides, (row, _) => row switch { 0 => low, 1 => Hue.Mix(low, tone, 0.6f), 2 => tone, 3 or 4 => lip, 5 => Hue.Mix(dark, lip, 0.3f), _ => dark }, Bend, endPoint: true);
            else if (lod == 1)
            {
                m.Turned([new(r * 0.9f, -0.15f), new(r * flare, h)], sides, (row, _) => row == 0 ? low : lip, Bend);
                m.Turned([new(r * flare, h), new(0, h * 0.7f)], sides, (row, _) => row == 0 ? lip : dark, Bend, endPoint: true);
            }
            else
                m.Turned([new(r, -0.15f), new(r * flare * 1.1f, h), new(0, h * 0.97f)], sides, (row, _) => row == 0 ? low : tone, Bend, endPoint: true);
        }
    }

    /// <summary>A great ribbed tub that a child could stand in.</summary>
    public static void Barrel(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float tall, float wide, uint skin, uint lip) = individual switch
        {
            0 => (1.10f, 0.52f, Hue.Of(0.66f, 0.36f, 0.27f), Hue.Of(0.90f, 0.62f, 0.50f)),
            1 => (1.45f, 0.62f, Hue.Of(0.56f, 0.34f, 0.32f), Hue.Of(0.80f, 0.58f, 0.52f)),
            2 => (0.80f, 0.56f, Hue.Of(0.70f, 0.42f, 0.44f), Hue.Of(0.94f, 0.70f, 0.70f)),
            _ => (0.62f, 0.32f, Hue.Of(0.74f, 0.50f, 0.32f), Hue.Of(0.94f, 0.76f, 0.54f))
        };
        m.With(KitMaterial.Coral, 1.2f);
        int sides = lod switch { 0 => 32, 1 => 14, _ => 7 }, salt = 500 + individual * 7;
        uint low = Hue.Shade(skin, 0.66f), dark = Hue.Shade(skin, 0.26f);
        // Radius as a share of the width, height as a share of the height, how strong the ribs are.
        (float R, float Y, float Rib, uint Tint)[] rows = lod switch
        {
            0 => [(0.62f, -0.15f / tall, 0.4f, low), (0.80f, 0.14f, 0.8f, low), (0.98f, 0.38f, 1, skin), (1.00f, 0.62f, 1, skin), (0.90f, 0.84f, 0.9f, skin), (0.78f, 0.99f, 0.7f, lip),
                  (0.68f, 1.00f, 0.2f, lip), (0.60f, 0.80f, 0, Hue.Mix(dark, skin, 0.4f)), (0.50f, 0.45f, 0, dark), (0, 0.32f, 0, dark)],
            1 => [(0.66f, -0.15f / tall, 0.5f, low), (0.98f, 0.45f, 1, skin), (0.78f, 1, 0.6f, lip), (0.60f, 0.8f, 0, Hue.Mix(dark, skin, 0.3f)), (0, 0.4f, 0, dark)],
            _ => [(0.75f, -0.15f / tall, 0, low), (1, 0.5f, 0, skin), (0.72f, 1, 0, lip), (0, 0.6f, 0, dark)]
        };
        Vector2[] line = [.. rows.Select(q => new Vector2(q.R * wide, q.Y * tall))];
        m.Turned(line, sides, (r, c) => rows[r].Rib > 0.3f && c % 2 == 1 && lod < 2 ? Hue.Shade(rows[r].Tint, 0.72f) : rows[r].Tint, (r, c, p) =>
        {
            var q = new Vector3(MathF.Cos(MathF.Tau * c / sides), r * 0.35f, MathF.Sin(MathF.Tau * c / sides));
            float rib = rows[r].Rib * (c % 2 == 0 ? 0.075f : -0.075f) * (lod == 0 ? 0.7f + 0.8f * Growing.Noise(q * 3, salt + 1) : 1);
            float k = 1 + rib + 0.16f * Growing.Rough(q * 1.4f, salt);
            float ragged = r >= 4 && rows[r].Y > 0.9f ? tall * 0.07f * Growing.Rough(q * 2.6f, salt + 2) : 0;
            return new Vector3(p.X * k, p.Y + ragged, p.Z * k);
        }, endPoint: true);
        if (lod > 0) return;
        // Little ones that have settled at its foot.
        for (int i = 0; i < 3; i++)
        {
            float a = rng.Range(0, 6.28f), r = wide * rng.Range(0.13f, 0.20f), h = tall * rng.Range(0.14f, 0.24f);
            m.Push(Growing.Towards(a, 0) * wide * rng.Range(0.95f, 1.1f));
            m.Turned([new(r * 0.7f, -0.1f), new(r, h * 0.55f), new(r * 0.8f, h), new(0, h * 0.5f)], 7, (k, _) => k switch { 0 => low, 1 => skin, 2 => lip, _ => dark }, endPoint: true);
            m.Pop();
        }
    }

    /// <summary>
    /// A lattice of glass threads one can see through: a basket, a funnel, a pair of baskets, a tulip on a long
    /// stalk.
    /// </summary>
    public static void Glass(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        uint pale = individual switch { 0 => Hue.Of(0.90f, 0.94f, 0.96f), 1 => Hue.Of(0.96f, 0.94f, 0.84f), 2 => Hue.Of(0.86f, 0.94f, 0.94f), _ => Hue.Of(0.94f, 0.92f, 0.94f) };
        m.With(KitMaterial.Skin, 6);
        switch (individual)
        {
            case 0: Basket(m, default, [new(0.05f, 0), new(0.085f, 0.16f), new(0.120f, 0.42f), new(0.125f, 0.66f), new(0.095f, 0.86f)], 0.20f, true, pale, lod == 0 ? 9 : 6, lod); break;
            case 1: Basket(m, default, [new(0.04f, 0), new(0.07f, 0.12f), new(0.13f, 0.28f), new(0.24f, 0.44f), new(0.33f, 0.54f)], 0.05f, false, pale, lod == 0 ? 11 : 7, lod); break;
            case 2:
                Basket(m, new Vector3(-0.09f, 0, 0), [new(0.04f, 0), new(0.075f, 0.16f), new(0.095f, 0.36f), new(0.075f, 0.58f)], 0.14f, true, pale, lod == 0 ? 7 : 5, lod);
                Basket(m, new Vector3(0.10f, 0, 0.05f), [new(0.03f, 0), new(0.060f, 0.10f), new(0.075f, 0.24f), new(0.060f, 0.38f)], -0.12f, true, pale, lod == 0 ? 7 : 5, lod);
                break;
            default:
                m.Stem([new Vector3(0, -0.15f, 0), new Vector3(0.02f, 0.30f, 0), new Vector3(0, 0.62f, 0.03f)], i => 0.016f - 0.003f * i, _ => Hue.Shade(pale, 0.85f), lod == 0 ? 5 : 3, Tip.Open);
                Basket(m, new Vector3(0, 0.60f, 0.03f), [new(0.02f, 0), new(0.12f, 0.08f), new(0.165f, 0.22f), new(0.150f, 0.38f), new(0.115f, 0.46f)], 0.02f, false, pale, lod == 0 ? 9 : 6, lod);
                break;
        }
    }

    private static void Basket(SeabedMesh m, Vector3 foot, Vector2[] profile, float lean, bool lid, uint pale, int around, int lod)
    {
        float tall = profile[^1].Y;
        int rows = lod == 0 ? around > 7 ? 8 : 6 : 4;
        // The profile, and the lean that grows with height.
        Vector3 At(float t, float turn)
        {
            float k = t * (profile.Length - 1);
            int i = Math.Min((int)k, profile.Length - 2);
            Vector2 q = Vector2.Lerp(profile[i], profile[i + 1], k - i);
            float a = MathF.Tau * turn;
            return foot + new Vector3(MathF.Cos(a) * q.X + lean * t * t * tall, q.Y, MathF.Sin(a) * q.X);
        }
        uint deep = Hue.Shade(pale, 0.72f);
        if (lod == 2)
        {
            m.Skin(3, 6, (r, c) => At(r / 2f, c / 5f), (r, _) => r == 0 ? deep : pale);
            if (lid) m.Skin(2, 6, (r, c) => r == 0 ? At(1, c / 5f) : At(1, 0) with { X = foot.X + lean * tall, Y = foot.Y + tall * 1.08f, Z = foot.Z }, (_, _) => pale, endPoint: true);
            else m.Skin(2, 6, (r, c) => r == 0 ? At(1, c / 5f) : foot + new Vector3(0, tall * 0.4f, 0), (_, _) => Hue.Shade(pale, 0.4f), endPoint: true);
            return;
        }
        float half = profile.Max(q => q.X) * (lod == 0 ? 0.085f : 0.13f);
        for (int c = 0; c < around; c++)
        {
            // Threads that go up, winding a little.
            var path = new Vector3[rows + 1];
            var wide = new Vector3[rows + 1];
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows, turn = (c + 0.35f * t) / around;
                path[r] = At(t, turn);
                wide[r] = Vector3.Normalize(At(t, turn + 0.02f) - At(t, turn - 0.02f)) * half * (0.45f + 0.55f * t);
            }
            m.Blade(path, wide, r => Hue.Mix(deep, pale, r / (float)rows));
        }
        for (int r = lod == 0 ? 1 : 2; r <= rows; r++)
        {
            float t = r / (float)rows;
            var path = new Vector3[around + 1];
            var wide = new Vector3[around + 1];
            for (int c = 0; c <= around; c++)
            {
                float turn = (c % around + 0.35f * t) / around;
                path[c] = At(t, turn);
                wide[c] = Vector3.Normalize(At(MathF.Min(1, t + 0.02f), turn) - At(t - 0.04f, turn)) * half * (r == rows ? 1.5f : 0.8f);
            }
            m.Blade(path, wide, _ => Hue.Mix(deep, pale, t));
        }
        Vector3 top = foot + new Vector3(lean * tall, tall, 0);
        if (lid)
            foreach (bool inside in (ReadOnlySpan<bool>)[false, true])
                m.Skin(3, around + 1, (r, c) => r == 2 ? top + new Vector3(0, tall * 0.07f, 0) : Vector3.Lerp(At(1, (c + 0.35f) / around), top + new Vector3(0, tall * 0.055f, 0), r * 0.55f),
                       (r, c) => c % 2 == 0 ? pale : Hue.Shade(pale, 0.8f), endPoint: true, inside: inside);
        // Its beard, by which it holds on in the mud.
        if (lod > 0 || foot.Y > 0.1f) return;
        for (int i = 0; i < 10; i++)
        {
            Vector3 d = Growing.Towards(i * 0.63f, 0);
            m.Stem([foot + d * 0.015f + new Vector3(0, 0.055f, 0), foot + d * 0.02f + new Vector3(0, 0.05f, 0), foot + d * (0.07f + 0.03f * (i % 3)) - new Vector3(0, 0.10f, 0)], k => k == 1 ? 0.008f : 0, k => k == 2 ? deep : pale, 3);
        }
    }
}
