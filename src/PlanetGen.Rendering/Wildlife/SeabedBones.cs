using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>What is left of a great whale that sank, head at +Z.</summary>
internal static class SeabedBones
{
    /// <param name="Roll">How it came to rest: 0 on its belly, a half turn on its back.</param>
    /// <param name="Left">Share of the ribs that still stand.</param>
    /// <param name="Rise">Height of the middle of the backbone above the mud at the chest.</param>
    private readonly record struct Rest(float Roll, float Left, float Rise, float Curve, float Strewn);

    private static readonly Rest[] Rests =
    [
        new(0.06f, 1, 1.45f, 0.5f, 0.15f), new(MathF.PI - 0.12f, 0.95f, 0.10f, -0.8f, 0.2f), new(1.05f, 0.85f, 0.75f, 0.9f, 0.3f), new(0.15f, 0.55f, 0.95f, -0.4f, 0.8f)
    ];

    public static void Whale(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        Rest f = Rests[individual];
        int salt = 1700 + individual * 31;
        uint bone = Hue.Of(0.98f, 0.94f, 0.82f), old = Hue.Of(0.76f, 0.70f, 0.56f), mat = Hue.Of(0.94f, 0.93f, 0.88f), rust = Hue.Of(0.66f, 0.38f, 0.26f), moss = Hue.Of(0.46f, 0.48f, 0.34f);
        // Stained where it comes out of the mud, whitened by a film higher up.
        uint Tone(Vector3 local)
        {
            Vector3 p = m.ToModel(local);
            float n = Growing.Noise(p * 1.7f, salt), up = p.Y;
            uint c = Hue.Mix(old, bone, 0.25f + 0.9f * n + 0.25f * up);
            c = Hue.Mix(c, moss, Growing.Step(0.55f, -0.05f, up) * 0.7f);
            c = Hue.Mix(c, rust, Growing.Step(0.66f, 0.82f, Growing.Noise(p * 2.6f, salt + 1)) * 0.6f);
            return Hue.Mix(c, mat, Growing.Step(0.64f, 0.8f, Growing.Noise(p * 1.3f, salt + 2)) * 0.8f);
        }
        m.With(KitMaterial.Skin, 1.6f);

        // The backbone, from the neck to the tail; it sinks in towards both ends.
        const float neck = 4.2f, tail = -9.2f;
        Vector3 Spine(float z)
        {
            float t = (neck - z) / (neck - tail);
            return new Vector3(f.Curve * MathF.Sin(t * 3.4f) * (0.3f + t), f.Rise * (1 - 1.15f * MathF.Pow(MathF.Max(0, t - 0.25f) / 0.75f, 1.3f)) * (0.80f + 0.20f * MathF.Min(1, t * 5)) + 0.05f, z);
        }
        Matrix4x4 Frame(float z, float roll)
        {
            Vector3 p = Spine(z), fore = Vector3.Normalize(Spine(z + 0.1f) - Spine(z - 0.1f));
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, fore)), up = Vector3.Cross(fore, side);
            return Matrix4x4.CreateRotationZ(roll) * new Matrix4x4(side.X, side.Y, side.Z, 0, up.X, up.Y, up.Z, 0, fore.X, fore.Y, fore.Z, 0, p.X, p.Y, p.Z, 1);
        }

        if (lod == 2)
        {
            Vector3[] line = [.. Enumerable.Range(0, 6).Select(i => Spine(neck + (tail - neck) * i / 5f))];
            m.Stem(line, i => 0.34f - 0.05f * i, i => Tone(line[i]), 4, startPoint: true);
        }
        else
        {
            int bones = lod == 0 ? 33 : 16;
            for (int i = 0; i < bones; i++)
            {
                float t = (i + 0.5f) / bones, z = neck + (tail - neck) * t, size = t < 0.12f ? 0.19f : 0.255f - 0.17f * MathF.Pow(MathF.Max(0, t - 0.4f) / 0.6f, 1.3f);
                float strew = rng.Next() < f.Strewn * (0.25f + t) ? 1 : 0;
                Matrix4x4 at = Frame(z, f.Roll + rng.Range(-0.06f, 0.06f));
                if (strew > 0) at = Matrix4x4.CreateFromYawPitchRoll(rng.Range(-2, 2), rng.Range(-0.6f, 0.6f), rng.Range(0, 3)) * Matrix4x4.CreateTranslation(Spine(z) with { Y = size * 0.5f } + new Vector3(rng.Range(-1.1f, 1.1f), 0, 0));
                m.Push(at);
                Vertebra(m, size, (neck - tail) / bones * (lod == 0 ? 0.74f : 0.8f), t, Tone, lod);
                m.Pop();
            }
        }

        // The ribs, thirteen to a side.
        int pairs = lod switch { 0 => 13, 1 => 11, _ => 7 };
        for (int i = 0; i < pairs; i++)
        {
            float t = i / (pairs - 1f), z = 3.6f - 5.0f * t, length = 2.55f * (0.62f + 0.62f * MathF.Sin(0.35f + t * 2.3f)) * 0.86f;
            foreach (float s in (ReadOnlySpan<float>)[1, -1])
            {
                bool down = rng.Next() > f.Left;
                float bend = rng.Range(-0.08f, 0.08f), back = rng.Range(0.10f, 0.26f);
                if (down && lod == 2) continue;
                Matrix4x4 at = Frame(z, f.Roll);
                // One that has fallen lies flat beside the others.
                if (down) at = Matrix4x4.CreateRotationZ(-s * 0.4f) * Matrix4x4.CreateRotationX(MathF.PI / 2 + rng.Range(-0.12f, 0.12f)) * Matrix4x4.CreateRotationY(rng.Range(-0.9f, 0.9f)) * Matrix4x4.CreateTranslation(new Vector3(Spine(z).X + s * rng.Range(1.4f, 2.4f), 0.12f, z + rng.Range(-0.4f, 0.4f)));
                m.Push(at);
                int pieces = lod switch { 0 => 6, 1 => 3, _ => 2 };
                var path = new Vector3[pieces + 1];
                for (int k = 0; k <= pieces; k++)
                {
                    // Out from the backbone, then round and down, closing in again at the end.
                    float a = -0.30f + (2.35f + bend) * k / pieces, r = length * 0.60f;
                    path[k] = new Vector3(s * (0.16f + r * 0.92f * (MathF.Sin(a) + MathF.Sin(0.30f))), 0.08f - r * 1.10f * (MathF.Cos(-0.30f) - MathF.Cos(a)), -back * length * k / pieces * (0.4f + 0.6f * t));
                }
                float thick = 0.070f * (lod == 2 ? 1.7f : lod == 1 ? 1.25f : 1);
                m.Stem(path, k => thick * (0.80f + 0.75f * MathF.Sin(0.5f + 2.2f * k / pieces) * 0.6f), k => Tone(path[k]), lod == 0 ? 5 : 3, startPoint: true);
                m.Pop();
            }
        }

        Skull(m, ref rng, Frame(neck, f.Roll * 0.85f), f, Tone, lod);

        if (lod > 0) return;
        // Shoulder blades, slipped to the ground.
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            m.Push(Matrix4x4.CreateRotationZ(s * 0.25f) * Matrix4x4.CreateRotationY(s * 0.5f) * Matrix4x4.CreateTranslation(new Vector3(Spine(3).X + s * 1.9f, 0.14f, 2.7f)));
            var fan = new Vector3[8];
            for (int k = 0; k < 8; k++) fan[k] = k == 0 ? new Vector3(0, 0, 0.55f) : new Vector3(0.62f * MathF.Sin((k - 4) * 0.36f), 0.012f * MathF.Cos(k), 0.1f - 0.55f * MathF.Cos((k - 4) * 0.36f));
            Array.Reverse(fan, 1, 7);
            Vector3 low = new(0, -0.05f, 0);
            Vector3 n = Vector3.Cross(fan[1] - fan[0], fan[2] - fan[0]);
            if (n.Y < 0) Array.Reverse(fan, 1, 7);
            m.Flat(fan, Tone(default));
            m.Flat([.. fan.Reverse().Select(q => q + low)], Hue.Shade(Tone(default), 0.6f));
            for (int k = 0; k < 8; k++) m.Flat([fan[k], fan[k] + low, fan[(k + 1) % 8] + low, fan[(k + 1) % 8]], Hue.Shade(Tone(default), 0.8f));
            m.Pop();
        }
        // What lives on it.
        m.Still = true;
        for (int i = 0; i < 5; i++)
        {
            float z = rng.Range(-5, 5);
            m.Push(Spine(z) with { Y = 0 } + new Vector3(rng.Range(0.7f, 1.8f) * (i % 2 == 0 ? 1 : -1), 0, 0), rng.Range(0, 6), rng.Range(0.7f, 1.2f));
            Seabed.Draw(m, i switch { 0 or 3 => Growth.Anemone, 1 => Growth.SeaCucumber, 2 => Growth.Starfish, _ => Growth.SeaPen }, i % 4, 1, 0);
            m.Pop();
        }
    }

    private static void Vertebra(SeabedMesh m, float r, float length, float t, Func<Vector3, uint> tone, int lod)
    {
        float half = length / 2;
        int sides = lod == 0 ? 6 : 4;
        // A drum, waisted, its ends a little hollow.
        (float R, float Z)[] rows = lod == 0 ? [(0, -half * 0.9f), (r, -half), (r * 0.84f, 0), (r, half), (0, half * 0.9f)] : [(0, -half), (r, -half), (r, half), (0, half)];
        m.Skin(rows.Length, sides + 1, (k, c) => new Vector3(MathF.Cos(MathF.Tau * c / sides) * rows[k].R, MathF.Sin(MathF.Tau * c / sides) * rows[k].R, rows[k].Z),
               (k, c) => tone(new Vector3(MathF.Cos(MathF.Tau * c / sides) * rows[k].R, MathF.Sin(MathF.Tau * c / sides) * rows[k].R, rows[k].Z)), startPoint: true, endPoint: true, inside: true);
        if (t > 0.88f) return;
        // The spine on top leans back; the wings at its sides grow shorter towards the tail.
        float high = r * (t < 0.12f ? 1.6f : 3.1f - 2.0f * t), wing = r * (t < 0.12f ? 1.7f : 3.0f - 2.3f * t);
        float thin = lod == 0 ? 0.13f : 0.2f;
        m.Bar(new Vector3(0, r * 0.8f, 0), new Vector3(0, r + high, -length * 0.45f), new Vector3(r * thin, 0, 0), new Vector3(0, 0, half * 0.72f), tone(new Vector3(0, r + high * 0.6f, 0)), 0.95f, 1);
        if (lod > 0 && t > 0.5f) return;
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
            m.Bar(new Vector3(s * r * 0.8f, -r * 0.05f, 0), new Vector3(s * (r + wing), -r * 0.25f, -length * 0.12f), new Vector3(0, r * thin, 0), new Vector3(0, 0, half * 0.62f), tone(new Vector3(s * (r + wing * 0.6f), 0, 0)), 0.8f, 1);
    }

    /// <summary>
    /// The skull of a whale with baleen: a broad cranium from which the narrow upper jaw runs forward in a long
    /// arch, and the two lower jaws bowed out like the staves of a cask.
    /// </summary>
    private static void Skull(SeabedMesh m, ref MoverRng rng, Matrix4x4 at, Rest f, Func<Vector3, uint> tone, int lod)
    {
        float roll = f.Roll > 2 ? MathF.PI - 0.1f : f.Roll * 0.6f;
        // It has come off the neck and tilts down into the mud.
        Vector3 p = at.Translation with { Y = f.Roll > 2 ? 0.85f : 0.62f } + new Vector3(0, 0, 0.25f);
        m.Push(Matrix4x4.CreateRotationX(f.Roll > 2 ? 0.03f : 0.05f) * Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateRotationY(rng.Range(-0.12f, 0.12f)) * Matrix4x4.CreateTranslation(p));
        // Rows along Z: where, half the width, top, bottom.
        (float Z, float Half, float Top, float Low)[] rows = lod switch
        {
            0 => [(0, 0.30f, 0.30f, -0.30f), (0.12f, 0.78f, 0.62f, -0.52f), (0.55f, 1.02f, 0.78f, -0.50f), (0.95f, 1.12f, 0.66f, -0.28f), (1.25f, 0.72f, 0.60f, -0.17f), (1.9f, 0.52f, 0.56f, -0.03f), (2.8f, 0.38f, 0.42f, 0.02f), (3.7f, 0.22f, 0.12f, -0.08f), (4.3f, 0.06f, -0.18f, -0.28f)],
            1 => [(0, 0.40f, 0.35f, -0.35f), (0.5f, 1.02f, 0.78f, -0.50f), (1.1f, 0.95f, 0.62f, -0.2f), (2.4f, 0.44f, 0.48f, 0.1f), (4.3f, 0.06f, -0.18f, -0.28f)],
            _ => [(0, 0.40f, 0.35f, -0.35f), (0.7f, 1.05f, 0.75f, -0.45f), (4.3f, 0.06f, -0.18f, -0.28f)]
        };
        int sides = lod switch { 0 => 12, 1 => 7, _ => 4 };
        Vector3 Point(int r, int c)
        {
            (float z, float half, float top, float low) = rows[r];
            if (r == rows.Length - 1) return new Vector3(0, (top + low) / 2, z);
            float a = MathF.Tau * c / sides, x = MathF.Cos(a), y = MathF.Sin(a);
            // Flat below, a ridge along the top, sockets where the brow stands out.
            float h = y > 0 ? top * MathF.Pow(y, 0.8f) : -low * y;
            if (lod == 0 && r is 3 or 4 && MathF.Abs(x) > 0.7f) h -= 0.12f;
            return new Vector3(half * x * (y > 0.3f ? 1 - 0.24f * Growing.Step(0.8f, 1.9f, z) : 1), h + 0.08f * Growing.Step(0.5f, 1.9f, z), z);
        }
        m.Skin(rows.Length, sides + 1, Point, (r, c) => Hue.Shade(tone(Point(r, c)), r is 3 or 4 && lod == 0 && c % (sides / 2) == 0 ? 0.55f : 1), endPoint: true, inside: true);
        // The back of it is closed.
        var disc = new Vector3[sides];
        for (int c = 0; c < sides; c++) disc[c] = Point(0, sides - 1 - c);
        m.Flat(disc, Hue.Shade(tone(default), 0.75f));
        if (lod == 0)
            // The arch of the cheek runs from the brow back to the joint of the jaw.
            foreach (float s in (ReadOnlySpan<float>)[1, -1])
            {
                Vector3[] arch = [new(s * 0.85f, 0.18f, 1.10f), new(s * 1.28f, 0.02f, 0.75f), new(s * 1.18f, -0.10f, 0.25f), new(s * 0.70f, -0.12f, 0.10f)];
                m.Stem(arch, _ => 0.11f, k => tone(arch[k]), 5, startPoint: true);
            }
        m.Pop();

        int pieces = lod switch { 0 => 8, 1 => 4, _ => 2 };
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            // The lower jaws have opened out and lie on the floor.
            float open = rng.Range(0.05f, 0.35f);
            m.Push(Matrix4x4.CreateRotationY(s * open) * Matrix4x4.CreateTranslation(p with { Y = 0.10f } + new Vector3(s * 0.95f, 0, 0.25f)));
            var path = new Vector3[pieces + 1];
            for (int k = 0; k <= pieces; k++)
            {
                float t = k / (float)pieces;
                path[k] = new Vector3(s * (1.05f * MathF.Sin(t * 2.7f) - 0.35f * t), 0.16f + 0.22f * MathF.Sin(t * 3.1f) - 0.10f * t, 4.5f * t);
            }
            m.Stem(path, k => (0.20f - 0.09f * k / pieces) * (k == 0 ? 0.8f : 1), k => tone(path[k]), lod == 0 ? 7 : lod == 1 ? 4 : 3, startPoint: true);
            if (lod == 0) m.Bar(path[1], path[1] + new Vector3(0, 0.42f, -0.12f), new Vector3(0.05f, 0, 0), new Vector3(0, 0, 0.20f), tone(path[1]), 0.5f);
            m.Pop();
        }
    }
}
