using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Shellfish.</summary>
internal static class SeabedShells
{
    /// <summary>
    /// It sits on its hinge and gapes upward. Both lips run in the same deep waves, X along them, and the mantle
    /// wells out between them.
    /// </summary>
    public static void GiantClam(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float length, uint rim, uint deep, uint bright, KitMaterial skin) = individual switch
        {
            0 => (0.95f, Hue.Of(0.10f, 0.26f, 0.52f), Hue.Of(0.16f, 0.48f, 0.62f), Hue.Of(0.34f, 0.84f, 0.78f), KitMaterial.FurRosettes),
            1 => (1.20f, Hue.Of(0.20f, 0.30f, 0.20f), Hue.Of(0.32f, 0.50f, 0.32f), Hue.Of(0.62f, 0.80f, 0.46f), KitMaterial.FurSpots),
            2 => (0.60f, Hue.Of(0.24f, 0.16f, 0.46f), Hue.Of(0.38f, 0.30f, 0.70f), Hue.Of(0.52f, 0.66f, 0.96f), KitMaterial.FurRosettes),
            _ => (0.72f, Hue.Of(0.36f, 0.24f, 0.14f), Hue.Of(0.58f, 0.44f, 0.24f), Hue.Of(0.42f, 0.78f, 0.74f), KitMaterial.FurSpots)
        };
        uint shell = Hue.Of(0.88f, 0.85f, 0.76f), moss = Hue.Of(0.54f, 0.54f, 0.40f);
        float tall = length * 0.50f, wide = length * 0.27f;
        int columns = lod switch { 0 => 23, 1 => 11, _ => 7 }, rows = lod switch { 0 => 6, 1 => 3, _ => 2 }, salt = 800 + individual;
        // Folds: +1 on a rib, -1 between two.
        float Fold(float u) => lod == 2 ? 0 : MathF.Cos(u * MathF.PI * 2.75f);
        Vector3 Valve(float u, float v, float side)
        {
            float f = Fold(u), end = MathF.Sqrt(MathF.Max(0, 1 - 0.86f * u * u * u * u)), shut = MathF.Sqrt(MathF.Max(0, 1 - u * u * u * u * 1.0001f)), round = MathF.Sin(MathF.PI * 0.5f * MathF.Min(1, v * 1.25f + 0.06f));
            float x = MathF.Sin(u * 1.45f) * length * 0.5f * (0.42f + 0.58f * MathF.Pow(v, 0.7f));
            float y = -0.10f + (tall + 0.10f) * MathF.Pow(v, 0.85f) * (0.70f + 0.30f * end) + f * tall * 0.13f * v * v;
            float z = wide * round * shut * (1 - 0.30f * v * v) * (1 + 0.16f * f * v);
            // The lip of one side goes into the wave of the other.
            z += side * f * wide * 0.10f * v * v * shut;
            return new Vector3(x, y, side * z);
        }
        m.With(KitMaterial.Coral, 1.5f);
        foreach (float side in (ReadOnlySpan<float>)[1, -1])
            m.Skin(rows, columns, (r, c) => Valve(c * 2f / (columns - 1) - 1, r / (rows - 1f), side), (r, c) =>
            {
                float v = r / (rows - 1f), u = c * 2f / (columns - 1) - 1, grown = Growing.Noise(new Vector3(u * 5, v * 4, side), salt);
                uint t = Hue.Mix(shell, moss, 0.75f * Growing.Step(0.35f, 0.75f, grown) * (1 - v * 0.7f));
                // Bands where it stopped growing, and a clean new edge.
                return Hue.Shade(t, (r % 2 == 0 ? 1 : 0.84f) * (0.86f + 0.14f * Fold(u)) * (r == rows - 1 ? 1.1f : 1));
            }, wrap: false, inside: side > 0);

        // A point of the shell as it is drawn, between two of its rows.
        Vector3 Drawn(float u, float v, float side)
        {
            float at = v * (rows - 1);
            return Vector3.Lerp(Valve(u, MathF.Floor(at) / (rows - 1), side), Valve(u, MathF.Ceiling(at) / (rows - 1), side), at - MathF.Floor(at));
        }
        // The mantle, from lip to lip: over the edge, up, and down into the middle.
        m.With(skin, 9);
        (float Z, float Up, int Colour)[] across = lod switch
        {
            0 => [(1.06f, -0.09f, 0), (1.04f, 0.035f, 0), (0.70f, 0.085f, 2), (0.30f, 0.02f, 1), (0, -0.03f, 1), (-0.30f, 0.02f, 1), (-0.70f, 0.085f, 2), (-1.04f, 0.035f, 0), (-1.06f, -0.09f, 0)],
            1 => [(1.06f, 0, 0), (1.04f, 0.035f, 0), (0.55f, 0.08f, 2), (0, -0.02f, 1), (-0.55f, 0.08f, 2), (-1.04f, 0.035f, 0), (-1.06f, 0, 0)],
            _ => [(1, 0, 0), (0, 0.05f, 2), (-1, 0, 0)]
        };
        m.Skin(across.Length, columns, (r, c) =>
        {
            float u = c * 2f / (columns - 1) - 1;
            bool corner = c == 0 || c == columns - 1;
            float ruffle = lod == 0 && !corner ? 0.03f * MathF.Sin(u * 31 + r) : 0;
            if (MathF.Abs(across[r].Z) > 1.045f)
            {
                // The hem goes into the shell, so that no gap shows below it.
                Vector3 hem = Drawn(u, 0.78f, MathF.Sign(across[r].Z));
                return hem with { X = hem.X * 0.985f, Z = hem.Z * 0.96f };
            }
            Vector3 a = Valve(u, 1, 1), b = Valve(u, 1, -1), p = Vector3.Lerp(b, a, (across[r].Z + 1) / 2);
            float end = MathF.Sqrt(MathF.Max(0.15f, 1 - u * u));
            // At the two corners of the mouth all the rows come together.
            return p with { X = p.X * (lod == 2 ? 1 : 1.02f) } + new Vector3(0, tall * ((corner && lod < 2 ? 0.035f : across[r].Up) * 1.5f * end + (MathF.Abs(across[r].Z) > 0.9f ? ruffle : 0)), 0);
        }, (r, c) => across[r].Colour switch { 0 => rim, 1 => deep, _ => Hue.Mix(deep, bright, 0.55f + 0.45f * Growing.Noise(new Vector3(c * 0.8f, r, 0), salt + 2)) }, wrap: false, inside: true);
        if (lod == 2) return;
        // Where it breathes out.
        float s = length * 0.045f;
        m.Push(new Vector3(length * 0.13f, Valve(0.25f, 1, 1).Y - tall * 0.03f, 0));
        m.Turned([new(s * 1.3f, -s * 0.6f), new(s, s * 0.9f), new(s * 0.7f, s * 1.0f), new(0, 0)], lod == 0 ? 8 : 5, (k, _) => k switch { 0 => deep, 1 => bright, 2 => rim, _ => Hue.Shade(rim, 0.3f) }, endPoint: true);
        m.Pop();
    }

    /// <summary>A stone overgrown with blue mussels, points down, crowded till hardly any of it shows.</summary>
    public static void Mussels(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float wide, float tall, int count) = individual switch { 0 => (0.13f, 0.11f, 28), 1 => (0.16f, 0.11f, 32), 2 => (0.10f, 0.15f, 27), _ => (0.17f, 0.06f, 30) };
        int salt = 850 + individual * 5;
        uint stone = Hue.Of(0.52f, 0.50f, 0.46f), weed = Hue.Of(0.40f, 0.44f, 0.28f), blue = Hue.Of(0.33f, 0.37f, 0.52f);
        Vector3 Stone(Vector3 d) => new Vector3(d.X * wide, d.Y * tall, d.Z * wide * 0.8f) * (1 + 0.32f * Growing.Rough(d * 1.6f, salt));
        m.With(KitMaterial.Plaster, 2);
        if (lod == 2)
        {
            m.Lump(1, d => Stone(d) * 1.35f, (d, _) => d.Y > 0 ? blue : Hue.Shade(weed, 0.7f), -0.45f);
            return;
        }
        m.Lump(lod == 0 ? 2 : 1, Stone, (d, _) => Hue.Mix(stone, weed, Growing.Noise(d * 3, salt + 3)), -0.45f);
        if (lod == 1) count = count * 2 / 5;
        m.With(KitMaterial.Skin, 6);
        for (int i = 0; i < count; i++)
        {
            float y = 1 - 0.98f * (i + 0.5f) / count, flat = MathF.Sqrt(1 - y * y), a = i * 2.39996f + rng.Range(-0.2f, 0.2f);
            var d = new Vector3(MathF.Sin(a) * flat, y, MathF.Cos(a) * flat);
            Vector3 up = Vector3.Normalize(new Vector3(d.X / wide, d.Y / tall, d.Z / wide) * wide + new Vector3(rng.Range(-0.5f, 0.5f), 0.5f, 0.5f + rng.Range(-0.5f, 0.5f)));
            float l = rng.Range(0.105f, 0.142f) * (lod == 1 ? 1.4f : 1), w = l * 0.29f;
            uint dark = Hue.Vary(rng.Chance(0.15f) ? Hue.Of(0.46f, 0.36f, 0.26f) : blue, ref rng, 0.16f), pale = Hue.Mix(dark, Hue.Of(0.78f, 0.76f, 0.80f), 0.6f);
            // Seen from above a mussel is a pointed oval; the seam runs the long way.
            m.Push(Matrix4x4.CreateScale(0.60f, 1, 1) * Matrix4x4.CreateRotationY(rng.Range(0, 6.28f)) * SeabedMesh.Upright(up) * Matrix4x4.CreateTranslation(Stone(d) - up * l * 0.42f));
            if (lod == 0)
                m.Turned([new(0, l * 0.1f), new(w * 1.02f, l * 0.60f), new(w * 0.80f, l * 0.88f), new(0, l)], 6, (r, c) => r switch { 0 => pale, 1 => Hue.Mix(dark, pale, c % 3 == 0 ? 0.05f : 0.3f), 2 => dark, _ => Hue.Shade(dark, 0.7f) }, startPoint: true, endPoint: true);
            else
                m.Bead(new Vector3(0, l * 0.5f, 0), new Vector3(0, l * 0.5f, 0), w, pale, dark, 0.66f);
            m.Pop();
        }
    }
}
