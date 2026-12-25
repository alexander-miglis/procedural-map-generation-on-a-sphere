using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The hot springs of the deep: chimneys, and the worms that live off them.</summary>
internal static class SeabedVents
{
    // ---- tube worms ----

    public static void TubeWorms(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (int worms, float tall, float spread) = individual switch { 0 => (17, 1.25f, 0.42f), 1 => (17, 0.85f, 0.48f), 2 => (13, 1.70f, 0.34f), _ => (15, 0.60f, 0.36f) };
        m.With(KitMaterial.Skin, 4);
        Worms(m, ref rng, worms, tall, spread, lod, phase);
    }

    private static void Worms(SeabedMesh m, ref MoverRng rng, int worms, float tall, float spread, int lod, float phase)
    {
        Func<Vector3, Vector3>? surge = phase < 0 ? null : Growing.Surge(phase, tall, tall * 0.07f, 0.18f, 1.6f);
        uint tube = Hue.Of(0.92f, 0.90f, 0.84f), stained = Hue.Of(0.60f, 0.52f, 0.40f), plume = Hue.Of(0.84f, 0.15f, 0.12f), tip = Hue.Of(0.98f, 0.38f, 0.30f);
        if (lod > 0) worms = lod == 1 ? worms * 3 / 4 : worms * 2 / 5;
        for (int i = 0; i < worms; i++)
        {
            float a = i * 2.39996f + rng.Range(-0.4f, 0.4f), out_ = MathF.Sqrt((i + 0.4f) / worms), l = tall * (1.05f - 0.55f * out_) * rng.Range(0.75f, 1.15f), r = 0.020f + 0.008f * rng.Next();
            Vector3 side = Growing.Towards(a, 0), foot = side * (out_ * spread * 0.45f) - new Vector3(0, 0.15f, 0);
            Vector3 bend = Growing.Towards(a + rng.Range(-1.2f, 1.2f), 0) * (l * rng.Range(0.05f, 0.22f));
            Vector3 At(float t) => foot + new Vector3(0, (l + 0.15f) * t * (1 - 0.10f * out_ * t), 0) + side * (out_ * spread * 0.9f * t * t) + bend * MathF.Sin(t * 3);
            if (surge != null) m.Water = surge;
            uint white = Hue.Vary(tube, ref rng, 0.06f);
            Vector3 top = At(1), way = Vector3.Normalize(At(1) - At(0.85f));
            if (lod == 2)
            {
                m.Stem([foot, top, top + way * 0.003f], _ => r * 1.6f, k => k == 0 ? stained : white, 3);
                m.Bead(top + way * 0.05f, way * 0.08f, 0.05f, plume, tip, 0.4f, 3);
                continue;
            }
            if (lod == 0)
                m.Stem([At(0), At(0.34f), At(0.68f), top, top + way * 0.003f], k => k switch { 0 => r * 0.8f, 3 => r * 1.18f, _ => r }, k => k switch { 0 => stained, 1 => Hue.Mix(stained, white, 0.6f), 4 => Hue.Shade(plume, 0.5f), _ => white }, 5);
            else
                m.Stem([At(0), At(0.55f), top, top + way * 0.003f], _ => r * 1.15f, k => k == 0 ? stained : white, 3);
            // One in eight has drawn in its plume.
            if (i % 8 == 5) { m.Bead(top, way * r, r * 0.9f, plume, Hue.Shade(plume, 0.6f)); continue; }
            float h = rng.Range(0.10f, 0.16f) * (0.7f + 0.25f * tall);
            if (surge != null) m.Water = Growing.Trail(surge, top, h * 1.4f, new Vector3(0, 0, h * 0.30f), phase - 0.2f + 0.05f * (i % 3));
            m.Stem([top - way * 0.015f, top + way * h * 0.42f, top + way * h], k => k == 0 ? r * 0.8f : r * 1.35f, k => k == 0 ? Hue.Shade(plume, 0.7f) : k == 1 ? plume : tip, lod == 0 ? 5 : 3);
            if (lod > 0) continue;
            // Two flaps of gills stand off from it.
            Vector3 s = Vector3.Normalize(Vector3.Cross(way, Growing.Towards(a + 0.7f, 0)));
            foreach (float k in (ReadOnlySpan<float>)[1, -1])
                m.Blade([top + s * (k * r * 0.5f), top + way * h * 0.55f + s * (k * r * 1.9f), top + way * h * 1.08f + s * (k * r * 1.5f)],
                        [Vector3.Cross(way, s) * r * 0.9f, Vector3.Cross(way, s) * r * 1.5f, default], q => q == 0 ? plume : tip);
        }
        m.Water = null;
    }

    // ---- black smoker ----

    private readonly record struct Chimney(float X, float Z, float Tall, float Thick, float Lean, int Ledges);

    private static readonly Chimney[][] Fields =
    [
        [new(0, 0, 6.6f, 0.62f, 0.10f, 2), new(1.25f, 0.5f, 4.1f, 0.44f, 0.16f, 1), new(-1.0f, 0.8f, 3.0f, 0.40f, 0.14f, 1), new(0.3f, -1.2f, 2.2f, 0.36f, 0.20f, 0), new(-1.6f, -0.7f, 1.3f, 0.28f, 0.1f, 0)],
        [new(0.1f, 0.1f, 3.3f, 0.42f, 0.12f, 1), new(0.9f, -0.3f, 2.6f, 0.34f, 0.18f, 0), new(-0.7f, 0.5f, 2.2f, 0.36f, 0.12f, 1), new(-0.4f, -0.9f, 1.7f, 0.28f, 0.22f, 0), new(1.0f, 0.9f, 1.2f, 0.26f, 0.1f, 0), new(-1.4f, -0.2f, 0.9f, 0.24f, 0.1f, 0)],
        [new(0, 0, 8.0f, 0.95f, 0.05f, 4), new(1.5f, -0.4f, 2.7f, 0.42f, 0.14f, 0), new(-1.3f, -0.9f, 1.9f, 0.36f, 0.16f, 0)],
        [new(-0.65f, 0, 5.2f, 0.58f, 0.13f, 2), new(0.75f, 0.2f, 4.5f, 0.52f, 0.16f, 2), new(0.2f, 1.3f, 1.8f, 0.32f, 0.1f, 0), new(0.1f, -1.4f, 1.5f, 0.30f, 0.14f, 0)]
    ];

    /// <summary>
    /// Chimneys of ore on a mound of their own rubble: black where they are young, rusty and ochre where they
    /// are old, white and yellow round the mouths, which glow. Ledges like brackets stand out from the tall ones.
    /// </summary>
    public static void BlackSmoker(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        Chimney[] field = Fields[individual];
        uint black = Hue.Of(0.26f, 0.24f, 0.25f), rust = Hue.Of(0.62f, 0.34f, 0.18f), ochre = Hue.Of(0.82f, 0.62f, 0.28f), white = Hue.Of(0.90f, 0.88f, 0.80f), green = Hue.Of(0.38f, 0.44f, 0.34f);
        int salt = 900 + individual * 13;
        float wide = 2.0f + 0.12f * field[0].Tall;
        uint Ore(Vector3 p, float t)
        {
            // Streaks run down, so the noise is drawn out upright.
            float a = Growing.Noise(new Vector3(p.X * 3.2f, p.Y * 0.8f, p.Z * 3.2f), salt), b = Growing.Noise(new Vector3(p.X * 4.1f + 9, p.Y * 1.3f, p.Z * 4.1f), salt + 1);
            uint c = Hue.Mix(black, rust, Growing.Step(0.50f, 0.74f, a) * (1 - 0.4f * t));
            c = Hue.Mix(c, ochre, Growing.Step(0.62f, 0.82f, b) * 0.9f);
            c = Hue.Mix(c, green, Growing.Step(0.62f, 0.8f, Growing.Noise(p * 1.7f, salt + 2)) * 0.6f);
            return Hue.Mix(c, white, Growing.Step(0.82f, 1, t) * 0.7f);
        }

        // The mound.
        m.With(KitMaterial.Plaster, 0.45f);
        m.Lump(lod switch { 0 => 6, 1 => 3, _ => 2 }, d =>
        {
            float k = 1 + 0.34f * Growing.Rough(d * 2.3f, salt + 4);
            return new Vector3(d.X * wide * k, (d.Y > 0 ? MathF.Pow(d.Y, 1.5f) : d.Y) * 1.0f * k - 0.06f, d.Z * wide * k);
        }, (_, p) => Hue.Shade(Ore(p, 0), 0.9f), -0.12f);

        foreach (Chimney c in field)
        {
            if (lod == 2 && c.Tall < field[0].Tall * 0.3f) continue;
            int rows = lod switch { 0 => 6 + (int)(c.Tall * 1.6f), 1 => 4 + (int)(c.Tall * 0.45f), _ => 3 }, sides = lod switch { 0 => 10, 1 => 6, _ => 4 }, own = salt + (int)(c.X * 100) + 50;
            float bearing = rng.Range(0, 6.28f), mouth = c.Thick * 0.34f;
            Vector3 lean = Growing.Towards(bearing, 0) * c.Lean, foot = new(c.X, 0, c.Z);
            Vector3 Axis(float y) => foot + new Vector3(0, y, 0) + lean * (y * y / c.Tall) + new Vector3(Growing.Noise(new Vector3(0, y * 0.7f, 0), own) - 0.5f, 0, Growing.Noise(new Vector3(5, y * 0.7f, 0), own) - 0.5f) * (c.Thick * MathF.Min(1, y));
            float Thick(float t) => c.Thick * (1.30f - 1.05f * MathF.Pow(t, 0.6f)) + mouth * 0.75f * t;

            // Up the outside, over the lip and down the throat.
            var line = new List<Vector2>();
            for (int r = 0; r < rows; r++) line.Add(new Vector2(Thick(r / (rows - 1f)), -0.15f + (c.Tall + 0.15f) * MathF.Pow(r / (rows - 1f), 0.9f)));
            int lip = line.Count - 1;
            line.Add(new Vector2(mouth * 0.80f, c.Tall + 0.01f));
            line.Add(new Vector2(mouth * 0.62f, c.Tall - mouth * 0.9f));
            line.Add(new Vector2(0, c.Tall - mouth * 1.7f));
            uint heat = Hue.Glow(1, 0.55f, 0.20f, 150), core = Hue.Glow(1, 0.72f, 0.36f, 150);
            m.With(KitMaterial.Plaster, 0.7f);
            m.Turned([.. line], sides, (r, k) =>
            {
                if (r > lip + 1) return r == lip + 2 ? heat : core;
                float t = r / (float)lip;
                return r == lip + 1 ? Hue.Mix(white, ochre, 0.5f) : Hue.Shade(Ore(foot + new Vector3(MathF.Cos(k), line[r].Y, MathF.Sin(k)), t), 0.86f + 0.3f * Growing.Noise(new Vector3(k * 1.3f, r * 0.9f, 2), own));
            }, (r, k, p) =>
            {
                float rough = r > lip ? 1 : 1 + (r == lip ? 0.4f : 1.15f) * (Growing.Noise(new Vector3(k * 1.15f, line[r].Y * 2.3f, 1), own) - 0.42f) * (lod == 2 ? 0 : 1);
                Vector3 up = r is > 0 && r < lip && lod == 0 ? new Vector3(0, 0.30f * (Growing.Noise(new Vector3(k * 1.7f, r * 1.7f, 4), own) - 0.5f), 0) : default;
                return Axis(line[r].Y) + new Vector3(p.X * rough, 0, p.Z * rough) + up;
            }, endPoint: true);
            m.Anchor("smoke", Axis(c.Tall), new Vector3(0, 1, 0) + lean);
            if (lod == 2) continue;

            // Ledges: hot water pools under them.
            for (int k = 0; k < c.Ledges; k++)
            {
                float y = c.Tall * (0.34f + 0.42f * k / MathF.Max(1, c.Ledges - 1) + rng.Range(-0.04f, 0.04f)), at = rng.Range(0, 6.28f), r = Thick(y / c.Tall) * rng.Range(1.0f, 1.3f);
                m.Push(Axis(y) + Growing.Towards(at, 0) * r * 0.75f, at);
                m.Turned([new(0, -r * 0.60f), new(r * 1.02f, -r * 0.14f), new(r * 1.05f, r * 0.02f), new(0, r * 0.16f)], lod == 0 ? 9 : 5, (q, j) => q switch { 0 => black, 1 => Hue.Mix(white, ochre, 0.4f), 2 => ochre, _ => rust },
                         (q, j, p) => p + new Vector3(p.X, 0, p.Z) * (0.45f * (Growing.Noise(new Vector3(j * 1.3f, q, k), own + 3) - 0.5f)), startPoint: true, endPoint: true);
                m.Pop();
            }
            if (lod > 0) continue;
            // Spires that have started on its flanks.
            for (int k = 0; k < (int)(2 + c.Tall * 1.5f); k++)
            {
                float y = c.Tall * rng.Range(0.12f, 0.80f), at = rng.Range(0, 6.28f), h = rng.Range(0.35f, 0.9f) * (0.6f + 0.1f * c.Tall), r = Thick(y / c.Tall);
                Vector3 root = Axis(y) + Growing.Towards(at, 0) * r * 0.72f, d = Growing.Towards(at, 0.9f);
                uint tone = Ore(root, 0.2f);
                m.Stem([root, root + d * h * 0.45f, root + d * h * 0.75f + new Vector3(0, h * 0.4f, 0)], q => h * (0.22f - 0.05f * q), q => q == 2 ? white : q == 1 ? Hue.Mix(tone, ochre, 0.3f) : tone, 5);
            }
        }
        if (lod == 2) return;

        // Fallen pieces and, where it is warm, worms.
        m.With(KitMaterial.Plaster, 0.7f);
        for (int i = 0; i < (lod == 0 ? 12 : 5); i++)
        {
            float a = i * 2.39996f + rng.Range(-0.3f, 0.3f), r = wide * rng.Range(0.75f, 1.2f), s = rng.Range(0.14f, 0.34f);
            Vector3 p = Growing.Towards(a, 0) * r + new Vector3(0, s * 0.25f, 0);
            uint tone = Ore(p * 3, 0.1f);
            int k = i;
            m.Lump(lod == 0 ? 2 : 1, d => p + new Vector3(d.X, d.Y * 0.7f, d.Z) * (s * (0.8f + 0.7f * (Growing.Noise(d * 1.5f, salt + 30 + k) - 0.3f))), (d, _) => Hue.Shade(tone, 0.8f + 0.25f * d.Y), -0.6f);
        }
        m.With(KitMaterial.Skin, 4);
        for (int i = 0; i < (lod == 0 ? 3 : 2); i++)
        {
            float a = rng.Range(0, 6.28f);
            m.Push(Growing.Towards(a, 0) * wide * 0.62f + new Vector3(0, 0.45f, 0));
            Worms(m, ref rng, lod == 0 ? 7 : 5, 0.55f, 0.30f, lod == 0 ? 1 : 2, -1);
            m.Pop();
        }
    }
}
