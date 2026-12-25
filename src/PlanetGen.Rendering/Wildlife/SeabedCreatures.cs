using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Animals that sit on the floor and hardly ever leave their place.</summary>
internal static class SeabedCreatures
{
    // ---- anemone ----

    private readonly record struct AnemoneForm(float Radius, float Tall, float Arm, float Thick, int[] Rings, uint Foot, uint Arms, uint Tip);

    private static readonly AnemoneForm[] Anemones =
    [
        new(0.17f, 0.16f, 0.20f, 0.0115f, [16, 13, 9], Hue.Of(0.62f, 0.30f, 0.46f), Hue.Of(0.66f, 0.72f, 0.48f), Hue.Of(0.86f, 0.56f, 0.86f)),
        new(0.13f, 0.13f, 0.12f, 0.0150f, [15, 12, 8], Hue.Of(0.72f, 0.34f, 0.32f), Hue.Of(0.94f, 0.70f, 0.70f), Hue.Of(1f, 0.92f, 0.88f)),
        new(0.12f, 0.30f, 0.11f, 0.0085f, [17, 14, 10], Hue.Of(0.88f, 0.56f, 0.32f), Hue.Of(0.98f, 0.80f, 0.60f), Hue.Of(1f, 0.94f, 0.82f)),
        new(0.22f, 0.12f, 0.26f, 0.0125f, [17, 13, 9], Hue.Of(0.42f, 0.36f, 0.24f), Hue.Of(0.52f, 0.62f, 0.40f), Hue.Of(0.62f, 0.94f, 0.82f))
    ];

    public static void Anemone(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        AnemoneForm f = Anemones[individual];
        float whole = f.Tall + f.Arm;
        Func<Vector3, Vector3> surge = Growing.Surge(phase, whole, whole * 0.10f, 0.15f, 1.5f);
        m.With(KitMaterial.Skin, 5).Water = surge;
        int sides = lod switch { 0 => 10, 1 => 6, _ => 5 };
        float r = f.Radius;
        uint disc = Hue.Mix(f.Foot, f.Arms, 0.55f);
        if (lod < 2)
            m.Turned([new(r * 0.95f, -0.12f), new(r * 0.70f, f.Tall * 0.35f), new(r * 0.95f, f.Tall * 0.95f), new(r * 0.45f, f.Tall * 1.02f), new(0, f.Tall * 0.90f)], sides,
                     (k, c) => k switch { 0 => Hue.Shade(f.Foot, 0.8f), 1 => c % 2 == 0 ? f.Foot : Hue.Shade(f.Foot, 0.86f), 2 => Hue.Mix(f.Foot, f.Arms, 0.3f), 3 => disc, _ => Hue.Shade(f.Foot, 0.5f) }, endPoint: true);
        else
        {
            // From afar a tuft: the arms are its rim.
            m.Turned([new(r * 0.8f, -0.12f), new(r + f.Arm * 0.85f, f.Tall + f.Arm * 0.45f), new(0, f.Tall + f.Arm * 0.15f)], 8, (k, c) => k == 0 ? f.Foot : k == 1 ? c % 2 == 0 ? f.Tip : f.Arms : disc,
                     (k, c, p) => k == 1 && c % 2 == 1 ? new Vector3(p.X * 0.55f, p.Y - f.Arm * 0.25f, p.Z * 0.55f) : p, endPoint: true);
            return;
        }
        for (int ring = 0; ring < 3; ring++)
        {
            int count = lod == 0 ? f.Rings[ring] : f.Rings[ring] * 2 / 5;
            float out_ = ring switch { 0 => 0.80f, 1 => 0.68f, _ => 0.42f }, rise = ring switch { 0 => 0.25f, 1 => 0.75f, _ => 1.2f };
            for (int i = 0; i < count; i++)
            {
                float a = MathF.Tau * (i + 0.5f * (ring % 2) + rng.Range(-0.25f, 0.25f)) / count, up = rise + rng.Range(-0.2f, 0.2f), l = f.Arm * rng.Range(0.8f, 1.15f), late = rng.Range(-0.12f, 0.12f);
                Vector3 side = Growing.Towards(a, 0), root = side * (r * out_) + new Vector3(0, f.Tall * (ring == 0 ? 0.90f : 0.97f) - f.Thick, 0), d = Growing.Towards(a, up);
                Vector3 droop = side * (l * 0.16f) - new Vector3(0, l * (ring == 0 ? 0.35f : 0.10f), 0), twist = Vector3.Cross(Vector3.UnitY, side) * (l * rng.Range(-0.18f, 0.18f));
                Vector3 At(float t) => root + d * (l * t) + droop * (t * t) + twist * MathF.Sin(t * 3);
                m.Water = Growing.Trail(surge, root, l, new Vector3(l * 0.10f, 0, l * 0.24f), phase - 0.08f * ring + late);
                uint tone = Hue.Vary(f.Arms, ref rng);
                if (lod == 0)
                    m.Stem([At(0), At(0.45f), At(0.86f), At(1)], k => f.Thick * (k switch { 0 => 1.1f, 1 => 0.85f, _ => 0.72f }), k => k switch { 0 => Hue.Shade(tone, 0.75f), 1 => tone, _ => f.Tip }, 3);
                else
                    m.Stem([At(0), At(0.6f), At(1)], k => f.Thick * 1.9f, k => k == 2 ? f.Tip : tone, 3);
            }
        }
    }

    // ---- sea pen ----

    /// <summary>A quill stuck in the mud: a stalk, and on either side of it a row of leaves edged with polyps.</summary>
    public static void SeaPen(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (float tall, float wide, uint stalk, uint leaf, uint edge) = individual switch
        {
            0 => (0.62f, 0.135f, Hue.Of(0.94f, 0.66f, 0.42f), Hue.Of(0.90f, 0.46f, 0.24f), Hue.Of(1f, 0.84f, 0.62f)),
            1 => (0.95f, 0.150f, Hue.Of(0.92f, 0.88f, 0.86f), Hue.Of(0.66f, 0.46f, 0.70f), Hue.Of(0.96f, 0.88f, 0.98f)),
            2 => (0.48f, 0.120f, Hue.Of(0.92f, 0.86f, 0.70f), Hue.Of(0.92f, 0.80f, 0.50f), Hue.Of(1f, 0.96f, 0.82f)),
            _ => (0.78f, 0.105f, Hue.Of(0.86f, 0.50f, 0.48f), Hue.Of(0.72f, 0.26f, 0.28f), Hue.Of(0.98f, 0.78f, 0.74f))
        };
        m.Water = Growing.Surge(phase, tall, tall * 0.16f, 0.16f, 1.4f);
        m.With(KitMaterial.Skin, 5);
        float bow = rng.Range(0.10f, 0.18f);
        Vector3 At(float t) => new(0, -0.15f + (tall + 0.15f) * t, -tall * bow * MathF.Sin(t * 2.6f) + tall * 0.05f * t);
        int pieces = lod switch { 0 => 7, 1 => 4, _ => 2 };
        m.Stem([.. Enumerable.Range(0, pieces + 1).Select(i => At(i / (float)pieces))], i => tall * 0.026f * (i == 1 ? 1.35f : 1 - 0.55f * i / pieces), i => Hue.Mix(stalk, leaf, 0.35f * i / pieces), lod == 0 ? 6 : 3);
        int leaves = lod switch { 0 => 19, 1 => 8, _ => 3 };
        for (int i = 0; i < leaves; i++)
        {
            float s = (i + 0.5f) / leaves, t = 0.32f + 0.66f * s, half = wide * MathF.Pow(MathF.Sin(MathF.PI * (0.13f + 0.80f * s)), 0.8f);
            Vector3 root = At(t), along = Vector3.Normalize(At(t + 0.02f) - At(t - 0.02f)), back = Vector3.Cross(Vector3.UnitX, along);
            float deep = tall * 0.66f / leaves * (lod == 0 ? 1.05f : lod == 1 ? 0.95f : 0.8f);
            uint low = Hue.Shade(leaf, 0.85f + 0.15f * (i % 2));
            foreach (float side in (ReadOnlySpan<float>)[1, -1])
            {
                // Each leaf is set slantwise, like the slat of a blind, and its rim is frilled.
                Vector3 out_ = Vector3.Normalize(new Vector3(side, 0, 0) + along * 0.55f - back * 0.25f), wide_ = Vector3.Normalize(along * 0.75f + back * 0.65f) * deep;
                Vector3 mid = root + out_ * (half * 0.62f), end = root + out_ * half + along * (half * 0.22f);
                if (lod == 0) m.Blade([root, mid, end], [wide_ * 0.55f, wide_ * 0.95f, wide_ * 0.42f], k => k switch { 0 => low, 1 => Hue.Mix(low, edge, 0.35f), _ => edge });
                else m.Blade([root, end], [wide_ * 0.9f, wide_ * 0.7f], k => k == 0 ? low : edge);
            }
        }
    }

    // ---- urchin ----

    public static void Urchin(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float test, float spine, float thick, int count, uint skin, uint root, uint tip) = individual switch
        {
            0 => (0.055f, 0.20f, 0.0030f, 110, Hue.Of(0.16f, 0.13f, 0.17f), Hue.Of(0.17f, 0.14f, 0.19f), Hue.Of(0.32f, 0.27f, 0.36f)),
            1 => (0.075f, 0.060f, 0.0042f, 120, Hue.Of(0.40f, 0.26f, 0.44f), Hue.Of(0.52f, 0.34f, 0.60f), Hue.Of(0.86f, 0.74f, 0.90f)),
            2 => (0.050f, 0.085f, 0.0085f, 46, Hue.Of(0.42f, 0.24f, 0.18f), Hue.Of(0.62f, 0.28f, 0.20f), Hue.Of(0.88f, 0.62f, 0.50f)),
            _ => (0.085f, 0.045f, 0.0040f, 120, Hue.Of(0.72f, 0.46f, 0.36f), Hue.Of(0.84f, 0.60f, 0.48f), Hue.Of(0.98f, 0.92f, 0.84f))
        };
        var middle = new Vector3(0, test * 0.62f, 0);
        Vector3 Shape(Vector3 d) => middle + new Vector3(d.X, d.Y * 0.72f, d.Z) * test;
        m.With(KitMaterial.Coral, 5);
        if (lod == 2)
        {
            float r = test + spine * 0.55f;
            m.Lump(1, d => middle + d * (r * (individual == 0 ? 0.8f : 1)), (d, _) => d.Y > 0.3f ? Hue.Mix(root, tip, 0.5f) : root);
            return;
        }
        m.Lump(lod == 0 ? 3 : 1, Shape, (d, _) => skin, lod == 0 ? -0.7f : -2);
        count = lod == 0 ? count : count / 4;
        for (int i = 0; i < count; i++)
        {
            float y = 1 - 1.45f * (i + 0.5f) / count, flat = MathF.Sqrt(MathF.Max(0, 1 - y * y)), a = i * 2.39996f;
            var d = new Vector3(MathF.Sin(a) * flat, y, MathF.Cos(a) * flat);
            Vector3 way = Vector3.Normalize(d + new Vector3(rng.Range(-0.18f, 0.18f), 0.10f, rng.Range(-0.18f, 0.18f))), from = Shape(d) - d * test * (lod == 0 ? 0.05f : 0.22f);
            float l = spine * rng.Range(0.75f, 1.12f), r = thick * (lod == 0 ? 1 : 2.4f);
            if (from.Y + way.Y * l < -0.03f) l *= 0.45f;
            // The blunt ones are pencils, the others needles.
            if (individual == 2 && lod == 0) m.Stem([from, from + way * l * 0.92f, from + way * l * 1.04f], k => k == 0 ? r * 0.75f : r, k => k == 0 ? root : tip, 4);
            else m.Stem(from, from + way * l, r, 0, root, tip, 3);
        }
    }

    // ---- starfish ----

    public static void Starfish(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (int arms, float reach, float thick, float slim, uint back, uint mark) = individual switch
        {
            0 => (5, 0.17f, 0.046f, 0.30f, Hue.Of(0.94f, 0.48f, 0.22f), Hue.Of(1f, 0.78f, 0.52f)),
            1 => (5, 0.18f, 0.026f, 0.72f, Hue.Of(0.30f, 0.44f, 0.82f), Hue.Of(0.50f, 0.62f, 0.92f)),
            2 => (11, 0.19f, 0.034f, 0.34f, Hue.Of(0.80f, 0.26f, 0.22f), Hue.Of(0.98f, 0.86f, 0.72f)),
            _ => (5, 0.16f, 0.064f, 0.22f, Hue.Of(0.90f, 0.80f, 0.62f), Hue.Of(0.52f, 0.20f, 0.16f))
        };
        m.With(KitMaterial.Coral, 6);
        uint belly = Hue.Mix(back, Hue.Of(0.96f, 0.88f, 0.74f), 0.6f);
        float middle = arms > 6 ? 0.42f : individual == 3 ? 0.34f : 0.20f, high = thick * 0.55f;
        int sides = lod == 0 ? 6 : 4;
        for (int i = 0; i < arms; i++)
        {
            float a = MathF.Tau * i / arms, curl = rng.Range(-0.35f, 0.35f), lift = rng.Range(0, 0.02f), l = reach * rng.Range(0.9f, 1.06f);
            Vector3 At(float t) => Growing.Towards(a + curl * t * t, 0) * (l * t) + new Vector3(0, high * (1 - 0.72f * t) + lift * MathF.Pow(t, 5), 0);
            float R(float t) => thick * (1 - (1 - slim) * MathF.Pow(t, 0.9f));
            uint Tone(int k) => individual == 2 ? k % 2 == 1 ? mark : back : k == 0 ? back : Hue.Mix(back, mark, 0.10f + 0.10f * k);
            if (lod == 2)
            {
                // Two faces from the middle to the tip, with a ridge between.
                Vector3 tip = At(1) with { Y = 0.004f }, side = Vector3.Cross(Vector3.UnitY, Growing.Towards(a, 0)) * thick * 1.3f, ridge = new Vector3(0, high * 2, 0), foot = new(0, -0.02f, 0);
                m.Flat([tip, ridge, foot - side], back);
                m.Flat([tip, foot + side, ridge], back);
                continue;
            }
            float[] steps = lod == 0 ? [0.02f, 0.34f, 0.66f, 0.92f] : [0.02f, 0.55f, 0.92f];
            Vector3[] path = [.. steps.Select(At)];
            Vector3 up = Vector3.UnitY;
            // Flatter than wide. Its lower half lies in the sand.
            m.Skin(steps.Length + 1, sides + 1, (r, c) =>
            {
                if (r == steps.Length) return At(1);
                Vector3 d = Vector3.Normalize(path[Math.Min(r + 1, path.Length - 1)] - path[Math.Max(0, r - 1)]) with { Y = 0 }, w = Vector3.Normalize(Vector3.Cross(d, up));
                float b = MathF.Tau * c / sides, k = R(steps[r]);
                return path[r] + w * (MathF.Cos(b) * k) + up * (MathF.Sin(b) * k * (MathF.Sin(b) > 0 ? 0.72f : 0.95f));
            }, (r, c) => c > sides / 2 ? belly : Tone(Math.Min(r, 3)), endPoint: true);
            if (lod > 0 || individual == 1) continue;
            // Knobs along the ridge, or spines at the rim.
            int knobs = arms > 6 ? 2 : 4;
            for (int k = 0; k < knobs; k++)
            {
                float t = (k + 0.6f) / (knobs + 0.3f), s = individual == 3 ? 0.017f * (1 - 0.6f * t) : 0.007f;
                m.Bead(At(t) + new Vector3(0, R(t) * 0.72f, 0), new Vector3(0, s, 0), s * 0.85f, individual == 3 ? mark : back, mark, 0.4f);
            }
        }
        if (lod < 2) m.Lump(lod == 0 ? 2 : 1, d => new Vector3(d.X * reach * middle, high + d.Y * thick * (individual == 1 ? 0.52f : 0.80f), d.Z * reach * middle), (d, _) => d.Y > 0.7f ? Hue.Mix(back, mark, 0.35f) : back, -0.2f);
    }

    // ---- sea cucumber ----

    public static void Cucumber(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float length, float thick, uint back, uint belly, uint wart, KitMaterial skin) = individual switch
        {
            0 => (0.38f, 0.046f, Hue.Of(0.46f, 0.32f, 0.22f), Hue.Of(0.72f, 0.58f, 0.42f), Hue.Of(0.84f, 0.62f, 0.40f), KitMaterial.Skin),
            1 => (0.44f, 0.055f, Hue.Of(0.86f, 0.76f, 0.56f), Hue.Of(0.94f, 0.88f, 0.74f), Hue.Of(0.62f, 0.44f, 0.28f), KitMaterial.FurRosettes),
            2 => (0.30f, 0.050f, Hue.Of(0.26f, 0.23f, 0.24f), Hue.Of(0.46f, 0.36f, 0.36f), Hue.Of(0.38f, 0.32f, 0.32f), KitMaterial.Skin),
            _ => (0.40f, 0.042f, Hue.Of(0.78f, 0.30f, 0.26f), Hue.Of(0.92f, 0.60f, 0.46f), Hue.Of(0.98f, 0.76f, 0.50f), KitMaterial.Skin)
        };
        m.With(skin, 5);
        float bend = rng.Range(0.10f, 0.22f) * (individual % 2 == 0 ? 1 : -1);
        int rows = lod switch { 0 => 9, 1 => 6, _ => 4 }, sides = lod switch { 0 => 9, 1 => 6, _ => 4 }, salt = 700 + individual;
        Vector3 Line(float t) => new(bend * length * MathF.Sin(t * 3.6f), thick * 0.66f, (t - 0.5f) * length);
        float R(float t) => thick * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(t * 2 - 1), 3.2f)), 0.5f);
        m.Skin(rows, sides + 1, (r, c) =>
        {
            float t = 0.5f - 0.5f * MathF.Cos(MathF.PI * r / (rows - 1)), a = MathF.Tau * c / sides, k = R(t) * (lod == 0 ? 0.92f + 0.20f * Growing.Noise(new Vector3(t * 9, c, 0), salt) : 1);
            // Flat below, where it creeps.
            return Line(t) + new Vector3(MathF.Cos(a) * k * 1.12f, MathF.Sin(a) * k * (MathF.Sin(a) < 0 ? 0.85f : 0.95f), 0);
        }, (r, c) =>
        {
            float up = MathF.Sin(MathF.Tau * c / sides);
            return Hue.Mix(belly, back, Growing.Step(-0.5f, 0.25f, up));
        }, startPoint: true, endPoint: true, inside: true);
        if (lod == 2) return;
        m.With(KitMaterial.Skin, 5);
        int warts = lod == 0 ? 34 : 8;
        for (int i = 0; i < warts; i++)
        {
            float t = 0.10f + 0.80f * (i + rng.Range(0, 1)) / warts, a = MathF.PI * (0.06f + 0.88f * (i * 0.618f - MathF.Floor(i * 0.618f)));
            var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            Vector3 p = Line(t) + d * (R(t) * 0.80f);
            float h = thick * rng.Range(0.32f, 0.54f);
            m.Stem(p, p + (d + new Vector3(0, 0, 0.3f)) * h, h * 0.42f, 0, back, wart, 3);
        }
        // The feelers round its mouth.
        for (int i = 0; i < (lod == 0 ? 9 : 4); i++)
        {
            float a = MathF.Tau * i / (lod == 0 ? 9 : 4);
            Vector3 d = Vector3.Normalize(new Vector3(MathF.Cos(a), MathF.Sin(a) * 0.8f, 0.8f)), p = Line(0.95f) + d * thick * 0.15f;
            Vector3 e = p + d * thick * 0.75f;
            m.Stem(p, e, thick * 0.07f, thick * 0.10f, belly, wart, 3, Tip.Open);
            m.Bead(e, d * thick * 0.18f, thick * 0.24f, wart, Hue.Mix(wart, belly, 0.5f), 0.6f);
        }
    }
}
