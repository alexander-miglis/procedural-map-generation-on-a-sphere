using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The weeds: kelp, wrack, grass and the red ones of deeper water.</summary>
internal static class SeabedWeeds
{
    // ---- kelp ----

    private readonly record struct KelpForm(float Height, int Stipes, float Spread, uint Stipe, uint Blade, uint Young);

    private static readonly KelpForm[] Kelps =
    [
        new(12.0f, 4, 0.55f, Hue.Of(0.50f, 0.42f, 0.18f), Hue.Of(0.72f, 0.60f, 0.22f), Hue.Of(0.94f, 0.80f, 0.36f)),
        new(15.5f, 4, 0.75f, Hue.Of(0.46f, 0.36f, 0.15f), Hue.Of(0.66f, 0.52f, 0.20f), Hue.Of(0.92f, 0.74f, 0.32f)),
        new(10.0f, 5, 0.65f, Hue.Of(0.44f, 0.42f, 0.17f), Hue.Of(0.60f, 0.58f, 0.24f), Hue.Of(0.82f, 0.78f, 0.36f)),
        new(8.0f, 3, 0.35f, Hue.Of(0.54f, 0.46f, 0.20f), Hue.Of(0.78f, 0.64f, 0.26f), Hue.Of(0.98f, 0.86f, 0.44f))
    ];

    /// <summary>
    /// Giant kelp: stipes out of one holdfast, a blade at every knot and at the root of each blade the float
    /// that carries it. What reaches the top lies over and trails along Z.
    /// </summary>
    public static void Kelp(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        KelpForm f = Kelps[individual];
        Func<Vector3, Vector3> surge = Growing.Surge(phase, f.Height, 0.10f * f.Height, 0.32f, 1.3f);
        m.Water = surge;
        int blades = lod == 0 ? 176 : 104;

        for (int s = 0; s < f.Stipes; s++)
        {
            float around = MathF.Tau * (s + rng.Range(-0.25f, 0.25f)) / f.Stipes, out_ = f.Spread * rng.Range(0.7f, 1.2f);
            float tall = f.Height * (s == 0 ? 1 : rng.Range(0.72f, 0.98f)), over = tall * rng.Range(0.16f, 0.26f);
            Vector3 side = Growing.Towards(around, 0), foot = side * 0.10f - new Vector3(0, 0.15f, 0);
            // Up, a little apart, and near the top over and along with the current.
            float twist = rng.Range(-0.5f, 0.5f);
            Vector3[] knots =
            [
                foot, side * out_ * 0.7f + new Vector3(twist * 0.3f, tall * 0.22f, 0), side * out_ + new Vector3(-twist * 0.4f, tall * 0.48f, 0.1f),
                side * out_ * 0.8f + new Vector3(twist * 0.6f, tall * 0.74f, 0.3f), side * out_ * 0.7f + new Vector3(twist, tall * 0.94f, 0.9f),
                side * out_ * 0.6f + new Vector3(twist * 1.6f, tall, 0.9f + over * 0.55f), side * out_ * 0.6f + new Vector3(twist * 2.4f, tall * 0.985f, 0.9f + over * 1.3f)
            ];
            if (lod == 2)
            {
                // A ragged streamer, broad enough to stand for the blades.
                Vector3[] coarse = Growing.Curve(knots, 6);
                Vector3 flat = Growing.Towards(s * 2.1f, 0);
                m.With(KitMaterial.Weed, 0.7f);
                m.Blade(coarse, [.. coarse.Select((_, i) => (i > 4 ? Vector3.UnitX * (flat.X < 0 ? -1 : 1) : flat) * (i == 6 ? 0 : i == 0 ? 0.05f : i % 2 == 0 ? 0.34f : 0.18f))],
                        i => Hue.Mix(f.Blade, f.Young, MathF.Pow(i / 6f, 2)), 0.001f);
                continue;
            }

            int pieces = lod == 0 ? 10 : 5;
            Vector3[] path = Growing.Curve(knots, pieces);
            m.With(KitMaterial.Weed, 1.6f);
            float thick = lod == 0 ? 0.022f : 0.035f;
            m.Stem(path, i => thick * (1 - 0.55f * i / pieces), i => Hue.Mix(f.Stipe, f.Young, 0.5f * i / pieces), 3);

            int mine = blades * (s == 0 ? 5 : 4) / (f.Stipes * 4 + 1);
            Vector3[] fine = Growing.Curve(knots, 60);
            for (int b = 0; b < mine; b++)
            {
                // Bare for the first metre or two, crowded where the light is.
                float t = 0.10f + 0.90f * MathF.Pow((b + rng.Range(0.2f, 0.8f)) / mine, 0.80f);
                int at = Math.Min(59, (int)(t * 60));
                Vector3 root = Vector3.Lerp(fine[at], fine[at + 1], t * 60 - at);
                float bearing = b * 2.4f + rng.Range(-0.5f, 0.5f), young = MathF.Pow(t, 3);
                float length = float.Lerp(0.98f, 0.70f, young) * rng.Range(0.72f, 1.2f) * (0.82f + 0.02f * f.Height);
                bool top = root.Y > tall * 0.93f;
                Vector3 dir = Growing.Towards(bearing, top ? rng.Range(-0.25f, 0.1f) : rng.Range(0.05f, 0.75f));
                dir = Vector3.Normalize(dir * 0.7f + Vector3.UnitZ * (top ? 0.7f : 0.15f));
                Vector3 across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir));
                // Turned about its own length, so that some show their edge and some their face.
                across = Vector3.Normalize(across + Vector3.Cross(dir, across) * rng.Range(-1.3f, 1.3f));
                float half = length * rng.Range(0.066f, 0.096f);
                Vector3 droop = -Vector3.UnitY * length * (top ? 0.12f : 0.42f) + Vector3.UnitZ * length * 0.16f;
                Vector3 At(float x) => root + dir * (length * x) + droop * (x * x);
                uint deep = Hue.Vary(Hue.Mix(f.Blade, f.Young, young * 0.8f), ref rng, 0.15f), light = Hue.Mix(deep, f.Young, 0.45f);

                m.Water = Growing.Trail(surge, root, length, across * (length * 0.10f) + Vector3.UnitY * (length * 0.09f), phase - 0.32f * root.Y / f.Height + 0.13f * b);
                bool floats = lod == 0 && b % 5 < 2;
                if (floats) m.Bead(root + dir * 0.10f, dir * 0.095f, 0.036f, light, deep, 0.6f, 3);
                if (lod == 1)
                {
                    m.Blade([root, At(1)], [across * half * 1.15f, default], i => i == 0 ? light : deep, 0.001f);
                    m.Water = surge;
                    continue;
                }
                // Broadest a third of the way along, and rippled, because its edges grow faster than its middle.
                Vector3 facing = Vector3.Normalize(Vector3.Cross(dir, across));
                Vector3 Wavy(float x) => At(x) + facing * (length * 0.034f * MathF.Sin(9.5f * x + b * 1.7f) * x);
                float from = floats ? 0.12f : 0, ripple = 0.10f * (b % 3 - 1);
                m.Blade([At(from), Wavy(0.24f), Wavy(0.46f), Wavy(0.70f), Wavy(1)], [across * half * 0.26f, across * half * (0.96f + ripple), across * half * (0.98f - ripple), across * half * (0.64f + ripple), default],
                        i => i == 0 ? light : i == 4 ? Hue.Shade(deep, 0.86f) : i == 2 ? Hue.Mix(deep, light, 0.25f) : deep, 0.0008f);
                m.Water = surge;
            }
        }

        // The holdfast: a knot of roots that grips the rock.
        m.With(KitMaterial.Weed);
        uint root_ = Hue.Of(0.36f, 0.27f, 0.13f);
        int roots = lod == 0 ? 9 : lod == 1 ? 4 : 0;
        for (int i = 0; i < roots; i++)
        {
            Vector3 d = Growing.Towards(MathF.Tau * (i + rng.Range(-0.3f, 0.3f)) / roots, 0);
            float r = rng.Range(0.24f, 0.40f);
            m.Stem([new Vector3(0, 0.22f, 0) + d * 0.02f, d * r * 0.55f + new Vector3(0, 0.12f, 0), d * r - new Vector3(0, 0.12f, 0)],
                   k => 0.045f - 0.012f * k, k => Hue.Shade(root_, 1.15f - 0.15f * k), 3, Tip.Open);
        }
        if (lod > 0) m.Bead(new Vector3(0, 0.05f, 0), new Vector3(0, 0.22f, 0), 0.22f, root_, root_);
    }

    // ---- bladderwrack ----

    /// <summary>Straps that fork and fork again, with bladders in pairs, and swollen yellow tips when they are ripe.</summary>
    public static void Bladderwrack(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        uint strap = individual switch
        {
            0 => Hue.Of(0.56f, 0.50f, 0.22f), 1 => Hue.Of(0.50f, 0.38f, 0.19f), 2 => Hue.Of(0.64f, 0.56f, 0.26f), _ => Hue.Of(0.46f, 0.48f, 0.22f)
        };
        uint tip = Hue.Mix(strap, Hue.Of(0.94f, 0.82f, 0.40f), 0.7f);
        float tall = individual switch { 0 => 0.62f, 1 => 0.78f, 2 => 0.50f, _ => 0.68f };
        Func<Vector3, Vector3> surge = Growing.Surge(phase, tall, tall * 0.26f, 0.22f, 1.4f);
        m.With(KitMaterial.Weed, 4).Water = surge;
        int fronds = lod == 0 ? 8 : lod == 1 ? 6 : 4;
        for (int i = 0; i < fronds; i++)
        {
            float bearing = MathF.Tau * (i + rng.Range(-0.3f, 0.3f)) / fronds, rise = rng.Range(0.85f, 1.35f);
            Vector3 up = Growing.Towards(bearing, rise), foot = Growing.Towards(bearing, 0) * 0.03f - new Vector3(0, 0.12f, 0);
            Vector3 flat = Vector3.Normalize(Vector3.Cross(up, Growing.Towards(bearing + rng.Range(-0.9f, 0.9f), 0)));
            if (lod == 2)
            {
                float l = tall * rng.Range(0.8f, 1);
                m.Blade([foot, up * (l * 0.55f), up * l - Vector3.UnitY * 0.06f], [flat * 0.02f, flat * 0.11f, default], k => k == 2 ? tip : strap);
                continue;
            }
            Fork(m, ref rng, foot, up, flat, tall * rng.Range(0.36f, 0.46f), 0, lod, strap, tip);
        }
        if (lod == 0) m.Bead(new Vector3(0, -0.02f, 0), new Vector3(0, 0.07f, 0), 0.07f, Hue.Shade(strap, 0.6f), strap);
    }

    private static void Fork(SeabedMesh m, ref MoverRng rng, Vector3 from, Vector3 dir, Vector3 flat, float length, int level, int lod, uint strap, uint tip)
    {
        int deepest = lod == 0 ? 2 : 1;
        bool last = level == deepest;
        float half = (level switch { 0 => 0.012f, 1 => 0.016f, _ => 0.015f }) * (lod == 1 ? 1.7f : 1);
        Vector3 normal = Vector3.Cross(dir, flat);
        // The straps hang over with their own weight.
        Vector3 to = from + dir * length - new Vector3(0, length * 0.10f * (level + 1), 0);
        uint a = Hue.Mix(strap, tip, level * 0.18f), b = Hue.Mix(strap, tip, last ? 0.75f : (level + 1) * 0.18f);
        if (last) m.Blade([from, Vector3.Lerp(from, to, 0.7f) + normal * 0.01f, to], [flat * half, flat * half * 1.25f, flat * half * 0.35f], k => k == 0 ? a : b);
        else m.Blade([from, to], [flat * half * 0.8f, flat * half], k => k == 0 ? a : b);
        if (lod == 0 && level > 0 && rng.Chance(level == 1 ? 0.7f : 0.3f))
        {
            Vector3 at = Vector3.Lerp(from, to, 0.45f), along = Vector3.Normalize(to - from) * 0.021f;
            uint bladder = Hue.Mix(strap, tip, 0.45f);
            m.Bead(at + flat * half, along, 0.013f, bladder, bladder, sides: 3);
            m.Bead(at - flat * half, along, 0.013f, bladder, bladder, sides: 3);
        }
        if (last) return;
        float open = rng.Range(0.38f, 0.55f), roll = rng.Range(-0.5f, 0.5f);
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            Vector3 d = Vector3.Normalize(Vector3.Normalize(to - from) * MathF.Cos(open) + flat * (s * MathF.Sin(open)) + normal * roll * 0.3f);
            Vector3 w = Vector3.Normalize(flat - d * Vector3.Dot(flat, d) + normal * roll * s);
            w = Vector3.Normalize(w - d * Vector3.Dot(w, d));
            Fork(m, ref rng, to - Vector3.Normalize(to - from) * 0.004f, d, w, length * rng.Range(0.72f, 0.98f), level + 1, lod, strap, tip);
        }
    }

    // ---- grass ----

    /// <summary>A tuft for a meadow. The blades thin out towards the rim, so that tufts run into one another.</summary>
    public static void Seagrass(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (float tall, uint low, uint high) = individual switch
        {
            0 => (0.62f, Hue.Of(0.28f, 0.46f, 0.18f), Hue.Of(0.58f, 0.80f, 0.34f)),
            1 => (0.82f, Hue.Of(0.24f, 0.42f, 0.20f), Hue.Of(0.50f, 0.72f, 0.36f)),
            2 => (0.48f, Hue.Of(0.34f, 0.48f, 0.17f), Hue.Of(0.72f, 0.82f, 0.36f)),
            _ => (0.70f, Hue.Of(0.29f, 0.42f, 0.18f), Hue.Of(0.64f, 0.70f, 0.34f))
        };
        Func<Vector3, Vector3> surge = Growing.Surge(phase, tall, tall * 0.42f, 0.18f, 1.5f);
        m.With(KitMaterial.Weed, 3);
        int blades = lod switch { 0 => 66, 1 => 24, _ => 9 };
        float half = lod switch { 0 => 0.0085f, 1 => 0.018f, _ => 0.050f };
        for (int i = 0; i < blades; i++)
        {
            float r = 0.60f * MathF.Pow((i + 0.5f) / blades, 0.62f), a = i * 2.39996f + rng.Range(-0.3f, 0.3f), length = tall * rng.Range(0.6f, 1.1f);
            var foot = new Vector3(MathF.Sin(a) * r, -0.12f, MathF.Cos(a) * r);
            Vector3 lean = Growing.Towards(rng.Range(0, MathF.Tau), 0) * rng.Range(0.05f, 0.28f) + new Vector3(0, 0, 0.12f);
            Vector3 flat = Growing.Towards(rng.Range(0, MathF.Tau), 0) * half * rng.Range(0.8f, 1.2f);
            uint root = Hue.Vary(low, ref rng, 0.14f), end = Hue.Vary(high, ref rng, 0.14f);
            // Old blades go brown from the tip.
            if (rng.Chance(0.16f)) end = Hue.Mix(end, Hue.Of(0.62f, 0.48f, 0.26f), 0.8f);
            Vector3 At(float t) => foot + new Vector3(0, (length + 0.12f) * t * (1 - 0.16f * t), 0) + lean * (length * t * t);
            float late = rng.Range(-0.06f, 0.06f);
            m.Water = p => surge(p) + (Growing.Surge(phase - late, tall, tall * 0.05f, 0.5f)(p) - p);
            if (lod == 0 && i % 5 < 2) m.Blade([At(0), At(0.38f), At(0.72f), At(1)], [flat * 0.8f, flat, flat * 0.85f, default], k => Hue.Mix(root, end, k / 3f));
            else m.Blade([At(0), At(0.58f), At(1)], [flat, flat, default], k => Hue.Mix(root, end, k / 2f));
        }
    }

    // ---- red weed ----

    /// <summary>Even ones have broad leaves, thin as paper, with a rib; odd ones are finely feathered.</summary>
    public static void RedWeed(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (float tall, uint low, uint high) = individual switch
        {
            0 => (0.42f, Hue.Of(0.60f, 0.15f, 0.20f), Hue.Of(0.94f, 0.38f, 0.42f)),
            1 => (0.36f, Hue.Of(0.64f, 0.18f, 0.26f), Hue.Of(0.98f, 0.52f, 0.56f)),
            2 => (0.52f, Hue.Of(0.46f, 0.13f, 0.18f), Hue.Of(0.76f, 0.28f, 0.34f)),
            _ => (0.46f, Hue.Of(0.56f, 0.18f, 0.16f), Hue.Of(0.94f, 0.54f, 0.40f))
        };
        Func<Vector3, Vector3> surge = Growing.Surge(phase, tall, tall * 0.24f, 0.22f, 1.4f);
        m.With(KitMaterial.Weed, 4).Water = surge;
        bool leafy = individual % 2 == 0;
        int fronds = lod switch { 0 => leafy ? 18 : 10, 1 => leafy ? 10 : 6, _ => 4 };
        for (int i = 0; i < fronds; i++)
        {
            float bearing = i * 2.39996f + rng.Range(-0.2f, 0.2f), rise = 1.45f - 0.85f * MathF.Sqrt((i + 0.3f) / fronds) + rng.Range(-0.1f, 0.1f);
            float length = tall * rng.Range(0.75f, 1.05f) * (0.8f + 0.2f * MathF.Sin(rise));
            Vector3 dir = Growing.Towards(bearing, rise), out_ = Growing.Towards(bearing, 0), foot = out_ * 0.02f - new Vector3(0, 0.10f, 0);
            Vector3 flat = Vector3.Normalize(Vector3.Cross(dir, out_ + Growing.Towards(bearing + 1.57f, 0) * rng.Range(-0.6f, 0.6f)));
            Vector3 face = Vector3.Cross(dir, flat);
            float wave = rng.Range(0, 6);
            Vector3 At(float t) => foot + dir * ((length + 0.1f) * t) + out_ * (length * 0.22f * t * t) - Vector3.UnitY * (length * 0.14f * t * t)
                + face * (MathF.Sin(t * 8f + wave) * 0.07f * length * t);
            uint a = Hue.Vary(low, ref rng, 0.12f), b = Hue.Vary(high, ref rng, 0.12f);
            if (leafy || lod == 2)
            {
                float half = length * (lod == 2 ? 0.26f : rng.Range(0.12f, 0.17f));
                Vector3 W(float k, float roll) => Vector3.Normalize(flat + face * roll) * (half * k);
                if (lod > 0)
                {
                    m.Blade([At(0), At(0.55f), At(1)], [W(0.15f, 0), W(1.05f, 0), default], k => Hue.Mix(a, b, k / 2f));
                    continue;
                }
                // It broadens from a narrow foot and then parts into fingers with wavy edges.
                float split = rng.Range(0.42f, 0.56f), roll = rng.Range(-0.3f, 0.3f);
                m.Blade([At(0), At(split * 0.6f), At(split)], [W(0.10f, 0), W(0.50f, roll), W(0.95f, -roll)], k => Hue.Mix(a, b, k * 0.2f));
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 from = At(split) + W(0.62f, -roll) * k, way = Vector3.Normalize(dir + flat * (k * rng.Range(0.35f, 0.60f)) + face * rng.Range(-0.35f, 0.35f));
                    float l = length * (1 - split) * (k == 0 ? 1.05f : rng.Range(0.65f, 0.95f));
                    Vector3 wide = Vector3.Normalize(flat - dir * (k * 0.45f)), over = out_ * (l * 0.20f) - Vector3.UnitY * (l * 0.25f);
                    m.Blade([from - way * (l * 0.08f), from + way * (l * 0.5f) + face * (l * rng.Range(-0.10f, 0.10f)), from + way * l + over],
                            [wide * (half * 0.36f), Vector3.Normalize(wide + face * rng.Range(-0.9f, 0.9f)) * (half * 0.50f), wide * (half * 0.13f)], q => Hue.Mix(a, b, 0.4f + 0.3f * q));
                }
                continue;
            }
            // A stalk with side shoots, longest in the middle, each of them forked at its end.
            m.Blade([At(0), At(0.5f), At(1)], [flat * 0.006f, flat * 0.005f, default], k => Hue.Mix(a, b, k / 2f));
            int shoots = lod == 0 ? 6 : 3;
            for (int s = 0; s < shoots; s++)
            {
                float t = 0.20f + 0.72f * s / (shoots - 1f), side = s % 2 == 0 ? 1 : -1, l = length * 0.42f * MathF.Sin(0.5f + t * 2.3f);
                Vector3 root = At(t), d = Vector3.Normalize(dir * 0.75f + flat * side + face * rng.Range(-0.35f, 0.35f));
                Vector3 w = Vector3.Normalize(flat * 0.75f - dir * side);
                Vector3 end = root + d * l - Vector3.UnitY * l * 0.12f;
                uint c = Hue.Mix(a, b, 0.35f + 0.65f * t);
                m.Blade([root, Vector3.Lerp(root, end, 0.55f), end], [w * (l * 0.05f), w * (l * (lod == 0 ? 0.13f : 0.30f)), default], k => k == 0 ? Hue.Mix(a, b, t * 0.5f) : c);
                if (lod > 0) continue;
                foreach (float q in (ReadOnlySpan<float>)[1, -1])
                {
                    Vector3 r2 = Vector3.Lerp(root, end, q > 0 ? 0.45f : 0.62f), d2 = Vector3.Normalize(d + w * (q * 0.95f));
                    m.Blade([r2, r2 + d2 * (l * 0.44f)], [Vector3.Cross(d2, face) * (l * 0.06f), default], _ => c);
                }
            }
        }
    }
}
