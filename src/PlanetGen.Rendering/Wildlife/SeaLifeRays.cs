using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Rays: a flat body whose sides are wings. The manta beats them like a bird, the stingray runs a wave along their edge.</summary>
internal static class SeaLifeRays
{
    /// <summary>What a ray looks like from above. All in metres; places across it go from the middle, 0, to the wing tip, 1.</summary>
    private sealed record Disc(float Half, Line Front, Line Back, Line Thick)
    {
        public Vector3 At(float across, float chord)
        {
            float u = MathF.Abs(across);
            return new Vector3(across * Half, 0, Front[u] + (Back[u] - Front[u]) * chord);
        }

        /// <summary>Half how thick it is: thickest a third of the way back.</summary>
        public float Deep(float across, float chord) => Thick[MathF.Abs(across)] * 2.0f * MathF.Pow(chord, 0.55f) * (1 - chord);

        /// <summary>On its back, or under it.</summary>
        public Vector3 Skin(float across, float z, bool top)
        {
            float u = MathF.Abs(across), chord = Math.Clamp((z - Front[u]) / (Back[u] - Front[u]), 0.001f, 0.999f);
            return new Vector3(across * Half, (top ? 1 : -1) * Deep(across, chord), z);
        }
    }

    /// <summary>A sheet with a back and a belly. S goes across it, -1 to 1 (left is above nothing); H is 1 on the back, -1 on the belly.</summary>
    private static void Sheet(Flesh m, Disc d, float[] across, float[] chord, float grain)
    {
        m.Begin(KitMaterial.Skin);
        int n = across.Length, k = chord.Length;
        foreach (int up in (ReadOnlySpan<int>)[1, -1])
            m.Grid(k, n, (r, c) => d.At(across[c], chord[r]) + Vector3.UnitY * (up * (r == 0 || r == k - 1 || c == 0 || c == n - 1 ? 0 : d.Deep(across[c], chord[r]))),
                   (r, c) => new Vector2(-d.At(across[c], chord[r]).Z, across[c] * d.Half) * grain, (_, c) => new(across[c], up), flip: up > 0,
                   cross: (r, c) => (r == 0, r == k - 2, c == 0, c == n - 2) switch
                   {
                       (true, _, true, _) or (_, true, _, true) => false,
                       (true, _, _, true) or (_, true, true, _) => true,
                       _ => null
                   });
    }

    private static float[] Even(int n, float from, float to, float ease = 1)
    {
        var x = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f);
            if (ease != 1) t = t < 0.5f ? 0.5f * MathF.Pow(2 * t, ease) : 1 - 0.5f * MathF.Pow(2 - 2 * t, ease);
            x[i] = from + (to - from) * t;
        }
        return x;
    }

    /// <summary>Wings that bend all along: each piece turns a little more than the one inside it, and none gets longer.</summary>
    /// <param name="lift">Radians that the wing has turned at (out along it, ahead).</param>
    private static Vector3 Beat(Vector3 p, float half, float still, Func<float, float, float> lift)
    {
        const int steps = 10;
        float side = MathF.Sign(p.X), out_ = MathF.Abs(p.X), begin = still * half, x = MathF.Min(out_, begin), y = 0, turn = 0;
        if (out_ > begin)
        {
            float step = (out_ - begin) / steps;
            for (int i = 0; i < steps; i++)
            {
                turn = lift((begin + step * (i + 0.5f)) / half, p.Z);
                x += MathF.Cos(turn) * step;
                y += MathF.Sin(turn) * step;
            }
            turn = lift(out_ / half, p.Z);
        }
        return new Vector3(side * (x - MathF.Sin(turn) * p.Y), y + MathF.Cos(turn) * p.Y, p.Z);
    }

    public static KitMesh Manta(int who, int lod, float phase)
    {
        float size = who switch { 0 => 1.1f, 1 => 1, 2 => 0.95f, _ => 0.5f };
        var m = new Flesh(lod);
        var d = new Disc(2.25f,
                         new Line(0, 0.98, 0.105, 0.97, 0.135, 0.90, 0.2, 0.76, 0.35, 0.60, 0.55, 0.36, 0.72, 0.10, 0.88, -0.20, 1, -0.56),
                         new Line(0, -1.02, 0.06, -1.00, 0.12, -0.84, 0.2, -0.60, 0.35, -0.33, 0.5, -0.22, 0.7, -0.24, 0.88, -0.38, 1, -0.60),
                         new Line(0, 0.20, 0.10, 0.18, 0.2, 0.125, 0.4, 0.065, 0.7, 0.030, 1, 0.012));
        float[] across = lod switch
        {
            0 => [-1, -0.94f, -0.84f, -0.72f, -0.60f, -0.48f, -0.36f, -0.26f, -0.18f, -0.135f, -0.105f, -0.05f, 0, 0.05f, 0.105f, 0.135f, 0.18f, 0.26f, 0.36f, 0.48f, 0.60f, 0.72f, 0.84f, 0.94f, 1],
            1 => [-1, -0.8f, -0.5f, -0.25f, -0.12f, 0, 0.12f, 0.25f, 0.5f, 0.8f, 1],
            _ => [-1, -0.45f, -0.12f, 0.12f, 0.45f, 1]
        };
        float[] chord = lod switch { 0 => [0, 0.03f, 0.10f, 0.22f, 0.36f, 0.50f, 0.64f, 0.78f, 0.90f, 1], 1 => [0, 0.12f, 0.4f, 0.75f, 1], _ => [0, 0.4f, 1] };
        Sheet(m, d, across, chord, 0.55f);

        // Black above, with two pale hooks on the shoulders; white below, smudged with grey along the wing's hind edge.
        Vector4 black = Hex(who == 2 ? 0x24262Cu : 0x17191Eu), white = Hex(0xE8E9E6), grey = Hex(0x7C8288);
        m.Paint((p, _) => Dim(black, 0.92f + 0.22f * Noise(p.P * 3)), p => p.H > 0);
        m.Paint((p, _) => Mix(white, grey, 0.85f * Smooth(0.30f, 0.02f, p.P.Z - d.Back[MathF.Abs(p.S)]) * Smooth(0.2f, 0.45f, MathF.Abs(p.S)) + 0.7f * Smooth(0.75f, 1, MathF.Abs(p.S))), p => p.H < 0);
        if (lod < 2)
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                m.Begin(KitMaterial.Skin);
                int n = SeaLifeFish.Fewer(lod, 12, 6, 2);
                m.Grid(n, 3, (r, c) =>
                       {
                           // Broad at the neck, drawn out along the front of the wing and bent back at its end.
                           float t = r / (n - 1f), u = 0.045f + 0.33f * t, wide = 0.115f * MathF.Pow(1 - t, 0.7f) * MathF.Min(1, 0.45f + 5 * t) + 0.004f;
                           return d.Skin(side * u, 0.52f - 0.30f * t + 0.10f * MathF.Sin(MathF.PI * t) + (c - 1) * wide, true) + Vector3.UnitY * 0.0045f;
                       },
                       (r, c) => new(r * 0.05f, c * 0.05f), (r, c) => new(r, c), flip: side > 0);
                m.Paint(Hex(who == 2 ? 0xA8ACB0u : 0xD4D6D4u));
            }

        // The mouth is as wide as the head and stands open at the front.
        if (lod < 2)
        {
            m.Begin(KitMaterial.Skin);
            int n = SeaLifeFish.Fewer(lod, 9, 5, 3);
            m.Grid(3, n, (r, c) =>
                   {
                       float u = -0.098f + 0.196f * c / (n - 1f), edge = c == 0 || c == n - 1 ? 0 : 1;
                       return new Vector3(u * d.Half, 0.004f + (r - 1) * 0.052f * edge - 0.012f, d.Front[u] + 0.008f - 0.028f * MathF.Abs(r - 1) * edge);
                   },
                   (r, c) => new(r * 0.05f, c * 0.05f), (r, c) => new(c / (n - 1f), r), flip: true);
            m.Paint(Hex(0x1C1416));
        }
        Vector3 Under(float u, float z) => d.Skin(u, z, false) - Vector3.UnitY * 0.0035f;
        if (lod == 0)
        {
            // Five gill slits on either side, and blotches that tell one manta from another.
            m.Begin(KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int i = 0; i < 5; i++)
                {
                    int slit = i;
                    m.Grid(4, 2, (r, c) =>
                           {
                               float t = r / 3f, z = 0.60f - 0.105f * slit - 0.05f * MathF.Sin(MathF.PI * t) + (c - 0.5f) * 0.024f * (r is 0 or 3 ? 0.2f : 1);
                               return Under(side * (0.030f + (0.070f - 0.006f * slit) * t), z);
                           },
                           (r, c) => new(r * 0.02f, c * 0.02f), (r, c) => new(r, c), flip: side < 0);
                }
            m.Paint(Hex(0x33363A));
            m.Begin(KitMaterial.Skin);
            for (int i = 0; i < 26; i++)
            {
                float u = 0.20f * (2 * Noise(new Vector3(i * 1.71f, who * 3, 0)) - 1), z = -0.55f + 0.75f * Noise(new Vector3(i * 2.33f, 7, who));
                m.Patch(Under(u, z), -Vector3.UnitY, Vector3.UnitZ, 0.045f * (0.4f + Noise(new Vector3(i, 1, 1))), 0.034f * (0.4f + Noise(new Vector3(i, 5, 1))), 6, 0.8f);
            }
            m.Paint(Hex(0x26282C));
        }

        // Two lobes of the head that steer food into the mouth.
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            var root = new Vector3(side * 0.118f * d.Half, 0.01f, 0.93f);
            m.Leaf(SeaLifeFish.Fewer(lod, 5, 3, 2), SeaLifeFish.Fewer(lod, 6, 3, 2),
                   (s, h) => root + new Vector3(side * (0.015f - 0.055f * h * h), 0.085f * (0.5f - s) * (1 - 0.45f * h * h) - 0.075f * h * h, -0.06f + 0.36f * h - 0.05f * h * (2 * s - 1) * (2 * s - 1)),
                   (s, h) => 0.020f * (s is <= 0 or >= 1 || h is <= 0 or >= 1 ? 0 : 1 - 0.6f * h), Vector3.UnitX);
            m.Paint((p, _) => p.P.X * side > MathF.Abs(root.X) - 0.02f ? black : Hex(0x4A4E54));
        }
        // A whip of a tail and a small fin before it.
        m.Begin(KitMaterial.Skin);
        Whip(m, SeaLifeFish.Fewer(lod, 10, 5, 3), SeaLifeFish.Fewer(lod, 6, 4, 3), t => new Vector3(0, 0.030f - 0.028f * t, -0.86f - 1.37f * t), t => 0.032f * (1 - 0.85f * t));
        m.Paint(black);
        if (lod < 2)
        {
            m.Begin(KitMaterial.Skin);
            m.Leaf(5, 3, (s, h) => new Vector3(0, 0.045f + 0.115f * h * MathF.Min(1, 0.25f + 1.4f * s) * (s >= 1 ? 0.7f : 1), -0.86f - 0.20f * s - 0.075f * h), (s, h) => 0.010f * (s is <= 0 or >= 1 || h >= 1 ? 0 : 1), Vector3.UnitX);
            m.Paint(black);
        }
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            SeaLifeFish.Eye(m, new Vector3(side * 0.140f * d.Half, 0.015f, 0.865f), Vector3.Normalize(new Vector3(side, 0.15f, 0.35f)), 0.033f, Hex(0x2A2624), 0.7f, 0.5f);

        // The wing goes up faster than it comes down, and its tip follows late.
        float beat = MathF.Tau * phase, heave = -0.075f * MathF.Sin(beat - 0.3f);
        m.MoveAll(p =>
        {
            Vector3 q = Beat(p, d.Half, 0.10f, (u, z) => 0.62f * Smooth(0.08f, 0.45f, u) * (0.55f + 0.75f * u) * MathF.Sin(beat - 1.35f * u + 0.45f * z) + 0.05f);
            if (p.Z < -0.9f)
            {
                float t = (-0.9f - p.Z) / 1.3f;
                q += new Vector3(0, 0.10f * t * t * MathF.Sin(beat - 2.2f * t), 0);
            }
            return (q + new Vector3(0, heave, 0)) * size;
        });
        return m.Finish("MantaRay");
    }

    public static KitMesh Stingray(int who, int lod, float phase)
    {
        float size = who switch { 0 => 1.15f, 1 => 1, 2 => 0.95f, _ => 0.45f };
        var m = new Flesh(lod);
        // A diamond with rounded corners.
        var d = new Disc(0.40f,
                         new Line(0, 0.385, 0.08, 0.375, 0.25, 0.32, 0.5, 0.20, 0.75, 0.085, 0.92, -0.015, 1, -0.10),
                         new Line(0, -0.345, 0.12, -0.350, 0.25, -0.335, 0.45, -0.29, 0.7, -0.225, 0.9, -0.165, 1, -0.11),
                         new Line(0, 0.052, 0.15, 0.047, 0.35, 0.028, 0.7, 0.010, 1, 0.004));
        float[] across = lod switch { 0 => Even(19, -1, 1, 1), 1 => Even(9, -1, 1), _ => Even(5, -1, 1) };
        float[] chord = lod switch { 0 => [0, 0.06f, 0.16f, 0.28f, 0.42f, 0.56f, 0.70f, 0.84f, 0.94f, 1], 1 => [0, 0.15f, 0.4f, 0.75f, 1], _ => [0, 0.4f, 1] };
        Sheet(m, d, across, chord, 2.2f);
        Vector4 sand = Hex(who switch { 0 => 0x8E7C5C, 1 => 0x7C7356, 2 => 0x6B6A5A, _ => 0x9C8A68 }), under = Hex(0xE9E4DA);
        m.Paint((p, _) => Dim(Mix(sand, Hex(0x55493A), 0.35f * Smooth(0.35f, 0.05f, MathF.Abs(p.S))), 0.72f + 0.55f * Noise(p.P * 16)), p => p.H > 0);
        m.Paint((p, _) => Mix(under, Hex(0x9C8E78), 0.8f * Smooth(0.86f, 1, MathF.Max(MathF.Abs(p.S), 0))), p => p.H < 0);

        if (lod == 0)
        {
            Vector3 Under(float u, float z) => d.Skin(u, z, false) - Vector3.UnitY * 0.0014f;
            m.Begin(KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                for (int i = 0; i < 5; i++) m.Patch(Under(side * (0.17f - 0.012f * i), 0.12f - 0.030f * i), -Vector3.UnitY, new Vector3(1, 0, 0.3f * side), 0.013f, 0.0024f, 6);
                m.Patch(Under(side * 0.075f, 0.255f), -Vector3.UnitY, new Vector3(1, 0, 0.5f * side), 0.012f, 0.005f, 6);
            }
            // The mouth.
            m.Patch(Under(0, 0.215f), -Vector3.UnitY, Vector3.UnitX, 0.034f, 0.006f, 8);
            m.Paint(Hex(0x4C3A34));
            // Pale spots, strewn over the back.
            m.Begin(KitMaterial.Skin);
            for (int i = 0; i < 70; i++)
            {
                float u = 1.5f * (Fraction(i * 0.7548777f + 0.3f) - 0.5f), z = -0.28f + 0.52f * Fraction(i * 0.5698403f + 0.6f);
                if (z > d.Front[MathF.Abs(u)] - 0.05f || z < d.Back[MathF.Abs(u)] + 0.03f || MathF.Abs(u) < 0.12f && z > 0.1f) continue;
                m.Patch(d.Skin(u, z, true) + Vector3.UnitY * 0.0012f, Vector3.Normalize(new Vector3(MathF.Sign(u) * 0.12f, 1, 0)), Vector3.UnitZ, 0.0062f, 0.0056f, 6, 0.6f);
            }
            m.Paint(Dim(Mix(sand, Hex(0xE6DCC0), 0.55f), 1.02f));
        }

        // The tail is a whip half as long again as the ray, with a barbed spine a third of the way down it.
        m.Begin(KitMaterial.Skin);
        Whip(m, SeaLifeFish.Fewer(lod, 15, 6, 3), SeaLifeFish.Fewer(lod, 7, 4, 3), t => new Vector3(0, 0.004f + 0.006f * MathF.Sin(MathF.PI * t), -0.25f - 0.90f * t),
             t => 0.0175f * MathF.Pow(1 - t, 1.3f) + 0.0022f);
        m.Paint((p, _) => Dim(Mix(sand, Hex(0x3A342A), Smooth(0.1f, 0.7f, p.S)), 0.75f + 0.45f * Noise(p.P * 22)));
        if (lod == 0)
        {
            m.Begin(KitMaterial.Skin);
            m.Spike(new Vector3(0, 0.016f, -0.555f), new Vector3(0, 0.034f, -0.700f), 0.0045f, 4);
            m.Paint(Hex(0xCFC4A4));
        }
        // Eyes on two knobs on top of the head, and a hole to breathe through behind each.
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            if (lod == 2) break;
            Vector3 at = d.Skin(side * 0.115f, 0.205f, true);
            m.Begin(KitMaterial.Skin);
            int round = SeaLifeFish.Fewer(lod, 8, 4, 3);
            float[] ring = lod == 0 ? [1.5f, 1, 0.6f, 0] : [1.3f, 0];
            m.Grid(ring.Length, round, (r, c) =>
                   {
                       float a = MathF.Tau * c / round, k = ring[r];
                       return at + new Vector3(MathF.Cos(a) * k * 0.016f, k > 1.2f ? -0.012f : 0.017f * MathF.Sqrt(MathF.Max(0, 1 - k * k)), MathF.Sin(a) * k * 0.024f);
                   }, (r, c) => new(r * 0.01f, c * 0.01f), (r, _) => new(0, ring[r]), wrap: true, flip: false);
            m.Paint(Dim(sand, 0.82f));
            SeaLifeFish.Eye(m, at + new Vector3(side * 0.0125f, 0.0085f, 0.004f), Vector3.Normalize(new Vector3(side, 0.35f, 0.25f)), 0.0085f, Hex(0xB59A54), 0.6f, 0.4f);
            if (lod > 0) continue;
            m.Begin(KitMaterial.Skin);
            m.Patch(d.Skin(side * 0.135f, 0.163f, true) + Vector3.UnitY * 0.0016f, Vector3.Normalize(new Vector3(side * 0.25f, 1, 0)), new Vector3(side * 0.4f, 0, 1), 0.0135f, 0.0085f, 8);
            m.Paint(Hex(0x1E1814));
        }

        float beat = MathF.Tau * phase;
        m.MoveAll(p =>
        {
            Vector3 q = Beat(p, d.Half, 0.25f, (u, z) => 0.80f * Smooth(0.25f, 1, u) * MathF.Sin(beat + 11.5f * z) + 0.05f);
            if (p.Z < -0.3f)
            {
                float t = (-0.3f - p.Z) / 0.86f;
                q.X += 0.055f * t * MathF.Sin(beat - 3.4f * t);
                q.Y += 0.02f * t * MathF.Sin(beat - 2.4f * t + 1);
            }
            return (q + new Vector3(0, 0.004f * MathF.Sin(beat), 0)) * size;
        });
        return m.Finish("Stingray");
    }

    /// <summary>A tail, pointed at the end and closed at the root.</summary>
    private static void Whip(Flesh m, int joints, int sides, Func<float, Vector3> at, Func<float, float> thick)
    {
        var path = new Vector3[joints];
        var radius = new float[joints];
        for (int i = 0; i < joints; i++)
        {
            float t = i <= 1 ? 0.02f * i : 0.02f + 0.98f * (i - 1) / (joints - 2f);
            (path[i], radius[i]) = (at(t), i == 0 || i == joints - 1 ? 0 : thick(t));
        }
        m.Tube(path, radius, sides, Vector3.UnitX);
    }

    private static float Fraction(float x) => x - MathF.Floor(x);
}
