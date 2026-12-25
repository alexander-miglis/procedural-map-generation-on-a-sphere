using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The corals, hard and soft.</summary>
internal static class SeabedCorals
{
    // ---- brain coral ----

    /// <param name="Fine">How narrow its grooves are: 1 makes them two centimetres apart.</param>
    private readonly record struct BrainForm(float Radius, float Height, float Lobes, float Fine, uint Ridge, uint Low);

    private static readonly BrainForm[] Brains =
    [
        new(0.62f, 0.62f, 0.07f, 0.75f, Hue.Of(0.98f, 0.82f, 0.46f), Hue.Of(0.70f, 0.56f, 0.28f)),
        new(0.48f, 0.40f, 0.10f, 0.95f, Hue.Of(0.72f, 0.86f, 0.50f), Hue.Of(0.50f, 0.52f, 0.28f)),
        new(0.86f, 0.70f, 0.12f, 0.55f, Hue.Of(0.96f, 0.70f, 0.54f), Hue.Of(0.62f, 0.42f, 0.36f)),
        new(0.36f, 0.30f, 0.05f, 1.15f, Hue.Of(0.94f, 0.76f, 0.88f), Hue.Of(0.62f, 0.46f, 0.56f))
    ];

    /// <summary>
    /// A dome with winding grooves. The grooves are the seams of a skin of plates, drawn out into long ridges
    /// and led astray: it is laid on along lines that turn this way and that.
    /// </summary>
    public static void Brain(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        BrainForm f = Brains[individual];
        int salt = 40 + individual * 7;
        m.With(KitMaterial.Reptile, f.Fine);
        Vector3 At(Vector3 d)
        {
            float swell = 1 + f.Lobes * 2.2f * Growing.Rough(d * 1.9f, salt);
            var p = new Vector3(d.X * f.Radius, d.Y * f.Height, d.Z * f.Radius * 0.94f) * swell;
            // Drawn in where it stands on the rock.
            if (d.Y < 0.12f) p = p with { X = p.X * (1 + (d.Y - 0.12f) * 0.75f), Z = p.Z * (1 + (d.Y - 0.12f) * 0.75f) };
            return p + new Vector3(0, 0.10f * f.Height, 0);
        }
        Vector2 Uv(Vector3 d, Vector3 p)
        {
            float flat = MathF.Sqrt(d.X * d.X + d.Z * d.Z), angle = MathF.Atan2(flat, d.Y);
            Vector2 q = flat < 1e-5f ? default : new Vector2(d.X, d.Z) * (angle * f.Radius / flat);
            Vector3 at = p * (1.9f / f.Radius);
            q += new Vector2(0, Growing.Noise(at, salt) + 0.45f * Growing.Noise(at * 2.2f, salt + 5)) * (f.Radius * 0.75f);
            return new Vector2(q.X * 0.13f, q.Y);
        }
        m.Lump(lod switch { 0 => 9, 1 => 4, _ => 2 }, At, (d, p) =>
        {
            float up = Growing.Step(-0.1f, 0.55f, d.Y + 0.25f * Growing.Rough(p * 6, salt + 3));
            return Hue.Mix(f.Low, f.Ridge, up);
        }, -0.42f, Uv);
    }

    // ---- staghorn ----

    /// <summary>A thicket: long branches out of one foot, each with others along it, all of them turning up to the light.</summary>
    public static void Staghorn(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float reach, float tall, uint low, uint high, uint tip) = individual switch
        {
            0 => (0.80f, 0.85f, Hue.Of(0.60f, 0.42f, 0.24f), Hue.Of(0.94f, 0.74f, 0.40f), Hue.Of(1f, 0.95f, 0.82f)),
            1 => (0.65f, 0.75f, Hue.Of(0.36f, 0.34f, 0.56f), Hue.Of(0.60f, 0.58f, 0.92f), Hue.Of(0.88f, 0.90f, 1f)),
            2 => (0.95f, 0.65f, Hue.Of(0.48f, 0.50f, 0.24f), Hue.Of(0.80f, 0.82f, 0.44f), Hue.Of(0.96f, 0.98f, 0.74f)),
            _ => (0.55f, 0.60f, Hue.Of(0.66f, 0.34f, 0.36f), Hue.Of(0.98f, 0.62f, 0.60f), Hue.Of(1f, 0.88f, 0.84f))
        };
        m.With(KitMaterial.Coral, 1.6f);
        int mains = lod switch { 0 => 11, 1 => 8, _ => 7 }, sides = lod == 0 ? 5 : lod == 1 ? 4 : 3;
        for (int i = 0; i < mains; i++)
        {
            float bearing = i * 2.39996f + rng.Range(-0.3f, 0.3f), out_ = MathF.Sqrt((i + 0.35f) / mains);
            Vector3 side = Growing.Towards(bearing, 0), foot = side * (out_ * reach * 0.30f) - new Vector3(0, 0.15f, 0);
            Vector3 end = side * (reach * out_ * rng.Range(0.85f, 1.12f)) + new Vector3(0, tall * (1.05f - 0.45f * out_ * out_) * rng.Range(0.82f, 1.08f), 0);
            Vector3 middle = Vector3.Lerp(foot, end, 0.5f) + side * (reach * 0.10f) - new Vector3(0, tall * 0.07f, 0) + Growing.Towards(bearing + 1.57f, 0) * rng.Range(-0.08f, 0.08f);
            float thick = 0.040f * (0.7f + 0.4f * tall) * (lod == 2 ? 1.6f : 1);
            Limb(foot, middle, end, thick, lod == 0 ? 3 : 2, sides);
            if (lod == 2) continue;

            int twigs = lod == 0 ? 4 : 2;
            for (int k = 0; k < twigs; k++)
            {
                float t = 0.30f + 0.58f * (k + rng.Range(0.1f, 0.9f)) / twigs, turn = bearing + (k % 2 == 0 ? 1 : -1) * rng.Range(0.7f, 1.9f);
                Vector3 root = Along(foot, middle, end, t), d = Growing.Towards(turn, rng.Range(0.25f, 0.75f));
                float l = reach * rng.Range(0.30f, 0.46f) * (1.15f - 0.5f * t);
                Vector3 to = root + d * l + new Vector3(0, l * 0.45f, 0);
                Vector3 bend = Vector3.Lerp(root, to, 0.5f) + d * l * 0.10f - new Vector3(0, l * 0.10f, 0);
                Limb(root, bend, to, thick * (0.80f - 0.22f * t), 2, lod == 0 ? 4 : 3);
                if (lod > 0 || k > 1) continue;
                Vector3 r2 = Along(root, bend, to, rng.Range(0.45f, 0.62f)), d2 = Growing.Towards(turn + rng.Range(0.6f, 1.2f) * (k % 2 == 0 ? -1 : 1), 0.7f);
                Vector3 e2 = r2 + d2 * l * 0.48f;
                Limb(r2, Vector3.Lerp(r2, e2, 0.5f) - new Vector3(0, l * 0.03f, 0), e2, thick * 0.55f, 1, 3);
            }
        }

        static Vector3 Along(Vector3 a, Vector3 b, Vector3 c, float t) =>
            Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        void Limb(Vector3 a, Vector3 b, Vector3 c, float r, int pieces, int around)
        {
            var path = new Vector3[pieces + 2];
            for (int i = 0; i <= pieces; i++) path[i] = Along(a, b, c, i / (float)pieces * 0.90f);
            path[^1] = c;
            uint Tone(float y) => Hue.Mix(low, high, Growing.Step(-0.05f, tall * 0.7f, y));
            m.Stem(path, i => i == pieces ? r * 0.60f : r * (1 - 0.32f * i / pieces),
                   i => i == pieces + 1 ? tip : i == pieces ? Hue.Mix(Tone(path[i].Y), tip, 0.62f) : Tone(path[i].Y), around);
        }
    }

    // ---- table coral ----

    /// <summary>Plates on a stem, spread to the light, their tops a turf of short twigs and their rims pale where they grow.</summary>
    public static void Table(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (float radius, float height, int plates, uint top, uint rim) = individual switch
        {
            0 => (0.95f, 0.62f, 1, Hue.Of(0.62f, 0.56f, 0.38f), Hue.Of(0.96f, 0.90f, 0.70f)),
            1 => (0.72f, 0.80f, 2, Hue.Of(0.42f, 0.52f, 0.66f), Hue.Of(0.82f, 0.90f, 0.98f)),
            2 => (0.62f, 0.70f, 3, Hue.Of(0.70f, 0.46f, 0.34f), Hue.Of(0.98f, 0.80f, 0.64f)),
            _ => (0.50f, 0.36f, 1, Hue.Of(0.46f, 0.58f, 0.36f), Hue.Of(0.84f, 0.94f, 0.66f))
        };
        uint below = Hue.Shade(top, 0.62f);
        int around = lod switch { 0 => plates > 2 ? 22 : 26, 1 => 13, _ => 8 };
        Vector3 at = default;
        float turn = rng.Range(0, 6);
        for (int k = 0; k < plates; k++)
        {
            float r = radius * (1 - 0.20f * k), y = height * (plates == 1 ? 1 : 0.55f + 0.45f * k / (plates - 1f) * 1.25f);
            Vector3 off = k == 0 ? default : Growing.Towards(turn + k * 2.4f, 0) * radius * 0.42f;
            Vector3 centre = new Vector3(0, y, 0) + off;
            int salt = 60 + individual * 9 + k;
            Vector3 lean = Growing.Towards(turn + k * 2.4f, 0) * rng.Range(0.03f, 0.10f);

            m.With(KitMaterial.Coral, 1.5f);
            Vector3 foot = k == 0 ? new Vector3(0, -0.15f, 0) : new Vector3(off.X * 0.35f, at.Y - 0.06f, off.Z * 0.35f);
            // It meets the plate upright, or one side of its flare would come out on top.
            m.Stem(lod == 2 ? [foot, centre - new Vector3(0, r * 0.09f, 0)] : [foot, Vector3.Lerp(foot, centre, 0.45f), centre - new Vector3(0, r * 0.24f, 0), centre - new Vector3(0, r * 0.10f, 0)],
                   i => i == 0 ? r * 0.17f : i == 1 && lod < 2 ? r * 0.12f : r * (lod == 2 ? 0.14f : i == 2 ? 0.17f : 0.33f), i => i == 0 ? below : Hue.Shade(top, 0.75f), lod == 0 ? 8 : lod == 1 ? 6 : 4, Tip.Open);

            // Rows from the middle out to the rim, and the same underneath.
            float Edge(int c)
            {
                float a = MathF.Tau * c / around;
                var q = new Vector3(MathF.Sin(a), k, MathF.Cos(a));
                return r * (0.94f + 0.34f * Growing.Rough(q * 1.7f, salt) + (lod == 0 ? 0.05f * (c % 2) : 0));
            }
            Vector3 Point(float s, int c, float lift)
            {
                float a = MathF.Tau * c / around, e = Edge(c) * s;
                var q = new Vector3(MathF.Sin(a) * e, 0, MathF.Cos(a) * e);
                float dish = r * (0.16f * s * s - 0.05f) + r * 0.09f * Growing.Rough(q * 3.1f / r + centre, salt + 3) * s;
                return centre + q + new Vector3(0, dish + lift + Vector3.Dot(lean, q) / r, 0);
            }
            float[] s_ = lod switch { 0 => [0, 0.36f, 0.72f, 0.93f, 1], 1 => [0, 0.6f, 1], _ => [0, 1] };
            float thick = r * 0.050f;
            int rows = s_.Length;
            m.Skin(rows, around + 1, (i, c) => Point(s_[i], c, i == rows - 1 ? 0 : thick * 0.5f), (i, c) => i == rows - 1 ? rim : i == rows - 2 && lod == 0 ? Hue.Mix(top, rim, 0.45f)
                       : Hue.Shade(top, 0.92f + 0.16f * Growing.Noise(new Vector3(i * 1.7f, c * 0.6f, k), salt)), startPoint: true);
            float[] u_ = lod == 0 ? [1, 0.80f, 0.28f] : lod == 1 ? [1, 0.3f] : [1, 0];
            m.Skin(u_.Length, around + 1, (i, c) => Point(u_[i], c, i == 0 ? 0 : -thick - r * 0.10f * (1 - u_[i])),
                   (i, c) => i == 0 ? Hue.Mix(below, rim, 0.5f) : Hue.Shade(below, c % 2 == 0 ? 1 : 0.78f), endPoint: lod == 2);

            int twigs = lod == 0 ? 282 / plates - 26 : lod == 1 ? 40 / plates : 0;
            for (int i = 0; i < twigs; i++)
            {
                float s = MathF.Sqrt((i + 0.5f) / twigs) * (lod == 0 ? 0.95f : 0.82f), a = i * 2.39996f + rng.Range(-0.1f, 0.1f);
                float c = (a / MathF.Tau - MathF.Floor(a / MathF.Tau)) * around;
                int c0 = Math.Min(around - 1, (int)c);
                Vector3 p = Vector3.Lerp(Point(s, c0, thick * 0.3f), Point(s, (c0 + 1) % around, thick * 0.3f), c - c0);
                float h = r * rng.Range(0.06f, 0.11f) * (lod == 1 ? 1.5f : 1);
                Vector3 d = Vector3.Normalize(new Vector3(0, 1, 0) + (p - centre) / r * 0.55f + new Vector3(rng.Range(-0.2f, 0.2f), 0, rng.Range(-0.2f, 0.2f)));
                m.Stem(p - d * (h * 0.15f), p + d * h, h * (lod == 1 ? 0.42f : 0.32f), 0, Hue.Shade(top, 0.95f), Hue.Mix(top, rim, 0.55f + 0.4f * s), 3);
            }
            at = centre;
        }
    }

    // ---- pillar coral ----

    public static void Pillar(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (int pillars, float tall, float thick, uint low, uint high) = individual switch
        {
            0 => (8, 1.45f, 0.115f, Hue.Of(0.50f, 0.40f, 0.24f), Hue.Of(0.86f, 0.74f, 0.46f)),
            1 => (6, 1.95f, 0.150f, Hue.Of(0.44f, 0.38f, 0.30f), Hue.Of(0.74f, 0.66f, 0.54f)),
            2 => (8, 0.95f, 0.095f, Hue.Of(0.34f, 0.42f, 0.28f), Hue.Of(0.62f, 0.76f, 0.48f)),
            _ => (7, 0.70f, 0.085f, Hue.Of(0.50f, 0.32f, 0.44f), Hue.Of(0.82f, 0.60f, 0.76f))
        };
        m.With(KitMaterial.Coral, 1.4f);
        int sides = lod switch { 0 => 9, 1 => 6, _ => 4 }, pieces = lod switch { 0 => 6, 1 => 2, _ => 1 };
        if (lod == 2) pillars = 4;
        for (int i = 0; i < pillars; i++)
        {
            float a = i * 2.39996f + rng.Range(-0.3f, 0.3f), out_ = MathF.Sqrt(i / (float)pillars), h = tall * (1.02f - 0.55f * out_) * rng.Range(0.85f, 1.12f), r = thick * rng.Range(0.85f, 1.2f);
            Vector3 side = Growing.Towards(a, 0), foot = side * (out_ * thick * 4.2f) - new Vector3(0, 0.15f, 0);
            Vector3 end = foot + side * (out_ * h * 0.20f) + new Vector3(rng.Range(-0.05f, 0.05f), h + 0.15f, rng.Range(-0.05f, 0.05f));
            Vector3[] path = Growing.Curve([foot, Vector3.Lerp(foot, end, 0.5f) + side * h * 0.05f, end], pieces);
            int salt = 90 + individual * 20 + i;
            uint dark = Hue.Vary(low, ref rng), pale = Hue.Vary(high, ref rng);
            m.Stem(path, k => r * (k == 0 ? 0.95f : k == pieces ? 0.88f : 1.0f + 0.16f * (Growing.Noise(new Vector3(k * 1.3f, 0, 0), salt) - 0.4f)),
                   k => Hue.Mix(dark, pale, k / (float)pieces), sides, Tip.Round,
                   (k, c) => lod == 0 ? 1 + 0.20f * (Growing.Noise(new Vector3(k * 0.9f, c * 1.1f, 3), salt) - 0.5f) : 1);
            if (lod > 0 || h < tall * 0.5f || i % 2 == 1) continue;
            // A young one budding from its side.
            Vector3 root = Vector3.Lerp(path[2], path[3], 0.3f), d = Growing.Towards(a + rng.Range(-1.4f, 1.4f), 0.5f);
            m.Stem([root, root + d * r * 1.5f, root + d * r * 1.9f + new Vector3(0, h * 0.24f, 0)], k => r * (0.75f - 0.06f * k), k => Hue.Mix(dark, pale, 0.4f + 0.3f * k), 7, Tip.Round);
        }
        if (lod == 2) return;
        // They stand on a common crust.
        float wide = thick * 5.6f;
        m.Lump(lod == 0 ? 3 : 2, d => new Vector3(d.X * wide, (d.Y > 0 ? MathF.Pow(d.Y, 1.5f) : d.Y) * thick * 1.9f, d.Z * wide) * (1 + 0.30f * Growing.Rough(d * 2, 77)), (_, _) => Hue.Shade(low, 0.9f), -0.45f);
    }

    // ---- soft coral ----

    /// <summary>A fleshy little tree hung with bright tufts of polyps. The third is a leather coral, a mushroom with a frilled cap.</summary>
    public static void Soft(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (float tall, uint flesh, uint bright) = individual switch
        {
            0 => (0.72f, Hue.Of(0.96f, 0.78f, 0.74f), Hue.Of(1f, 0.44f, 0.54f)),
            1 => (0.90f, Hue.Of(0.90f, 0.82f, 0.92f), Hue.Of(0.72f, 0.38f, 0.90f)),
            2 => (0.48f, Hue.Of(0.74f, 0.62f, 0.46f), Hue.Of(0.86f, 0.80f, 0.58f)),
            _ => (0.58f, Hue.Of(0.98f, 0.84f, 0.66f), Hue.Of(1f, 0.62f, 0.24f))
        };
        Func<Vector3, Vector3> surge = Growing.Surge(phase, tall, tall * 0.13f, 0.2f, 1.4f);
        m.Water = surge;
        if (individual == 2) { Leather(m, ref rng, tall, flesh, bright, lod, surge, phase); return; }

        float crown = tall * 0.44f;
        var places = new List<Vector3>();
        int count = lod switch { 0 => 20, 1 => 14, _ => 8 };
        for (int i = 0; i < count; i++)
        {
            // Mostly near the outside of an egg, and none low down on the trunk.
            float y = 1 - 1.72f * (i + 0.5f) / count, flat = MathF.Sqrt(MathF.Max(0, 1 - y * y)), a = i * 2.39996f, r = rng.Range(0.72f, 1);
            places.Add(new Vector3(MathF.Sin(a) * flat * crown * r, tall * 0.56f + y * tall * 0.42f * r, MathF.Cos(a) * flat * crown * 0.85f * r));
        }
        float step = tall * (lod == 0 ? 0.15f : 0.20f);
        List<Growing.Node> nodes = Growing.Fill(places, [new Vector3(0, -0.12f, 0)], step, step * 0.9f, 10, lod == 0 ? 90 : 26, new Vector3(0, 0.2f, 0));
        (List<int[]> runs, float[] radius) = Growing.Limbs(nodes, tall * 0.014f, 2.3f);
        m.With(KitMaterial.Skin, 4);
        if (lod == 2) m.Stem(new Vector3(0, -0.12f, 0), new Vector3(0, tall * 0.7f, 0), tall * 0.10f, tall * 0.05f, flesh, flesh, 4);
        else
            foreach (int[] run in runs)
                m.Stem([.. run.Select(i => nodes[i].P)], i => i == 0 && run.Length > 1 && run[0] != 0 ? radius[run[1]] : radius[run[i]],
                       i => Hue.Mix(flesh, bright, 0.10f + 0.4f * MathF.Max(0, nodes[run[i]].P.Y / tall - 0.35f)), run[0] == 0 ? lod == 0 ? 8 : 5 : lod == 0 ? 4 : 3);

        m.With(KitMaterial.Coral, 4);
        var middle = new Vector3(0, tall * 0.50f, 0);
        for (int i = 0; i < places.Count; i++)
        {
            Vector3 p = places[i], away = Vector3.Normalize(p - middle);
            float size = tall * rng.Range(0.075f, 0.100f) * (lod switch { 0 => 1, 1 => 1.5f, _ => 2.7f });
            uint tone = Hue.Vary(bright, ref rng, 0.16f), dark = Hue.Shade(tone, 0.62f), pale = Hue.Mix(tone, flesh, 0.4f);
            if (lod == 2) { m.Bead(p, away * size, size, dark, pale); continue; }
            // Bunches, one large tuft with smaller ones beside it, like the florets of a cauliflower.
            float round = rng.Range(0, 6);
            Matrix4x4 turn = SeabedMesh.Upright(away);
            for (int k = 0; k < (lod == 0 ? 3 : 1); k++)
            {
                float r = size * (k == 0 ? 0.92f : 0.66f);
                Vector3 c = p + (k == 0 ? default : Vector3.TransformNormal(Growing.Towards(round + 2.4f * k, 0.25f), turn) * size * 1.02f);
                int salt = 200 + i * 3 + k;
                m.Lump(lod == 0 && k == 0 ? 3 : 2, d => c + d * (r * (0.74f + 0.52f * Growing.Noise(d * 2.4f, salt))), (d, _) => Hue.Mix(dark, pale, 0.36f + 0.60f * Vector3.Dot(d, away) + 0.7f * (Growing.Noise(d * 3, salt) - 0.5f)));
            }
        }
    }

    private static void Leather(SeabedMesh m, ref MoverRng rng, float tall, uint flesh, uint bright, int lod, Func<Vector3, Vector3> surge, float phase)
    {
        int around = lod switch { 0 => 28, 1 => 14, _ => 7 };
        float r = tall * 0.78f;
        // The stalk goes over into the underside of the cap, that into its frilled rim, and that into the top.
        (float R, float Y, float Frill)[] rows = lod == 0
            ? [(0.30f, -0.12f / tall, 0), (0.24f, 0.30f, 0), (0.34f, 0.62f, 0), (0.78f, 0.80f, 0.4f), (1, 0.92f, 1), (0.88f, 1.00f, 0.75f), (0.45f, 0.90f, 0.15f), (0, 0.86f, 0)]
            : lod == 1 ? [(0.30f, -0.12f / tall, 0), (0.27f, 0.5f, 0), (1, 0.90f, 1), (0.5f, 0.92f, 0.2f), (0, 0.86f, 0)]
            : [(0.30f, -0.12f / tall, 0), (1, 0.9f, 0.5f), (0, 0.95f, 0)];
        m.With(KitMaterial.Skin, 4);
        Vector3 At(int i, int c)
        {
            (float R, float Y, float frill) = rows[i];
            float a = MathF.Tau * c / around, wave = MathF.Sin(a * 6 + 1.2f * MathF.Sin(a * 2));
            float k = r * R * (1 + 0.12f * MathF.Sin(a * 2 + 1) * MathF.Min(1, R * 1.4f));
            return new Vector3(MathF.Sin(a) * k, tall * (Y + 0.11f * frill * wave), MathF.Cos(a) * k);
        }
        m.Skin(rows.Length, around + 1, At, (i, _) => i <= 1 ? Hue.Shade(flesh, 0.85f + 0.1f * i) : i == 2 && lod == 0 ? flesh : Hue.Mix(flesh, bright, 0.65f), endPoint: true, inside: true);
        if (lod == 2) return;
        // Its polyps, out to feed.
        int polyps = lod == 0 ? 130 : 24;
        for (int i = 0; i < polyps; i++)
        {
            float s = MathF.Sqrt((i + 0.5f) / polyps), a = i * 2.39996f, wave = MathF.Sin(a * 6 + 1.2f * MathF.Sin(a * 2));
            float k = r * s * 0.97f * (1 + 0.12f * MathF.Sin(a * 2 + 1)), f = Growing.Step(0.3f, 1, s);
            var p = new Vector3(MathF.Sin(a) * k, tall * (float.Lerp(0.85f, 0.95f, f) + 0.10f * f * wave), MathF.Cos(a) * k);
            float h = tall * rng.Range(0.10f, 0.16f);
            Vector3 d = Vector3.Normalize(new Vector3(MathF.Sin(a) * s * 0.8f, 1, MathF.Cos(a) * s * 0.8f));
            m.Water = Growing.Trail(surge, p, h, new Vector3(0, 0, h * 0.35f), phase - 0.1f * s);
            m.Stem(p, p + d * h, h * 0.10f, 0, Hue.Mix(flesh, bright, 0.5f), Hue.Mix(bright, Hue.Of(1, 1, 0.9f), 0.5f), 3);
        }
    }

    // ---- sea fan ----

    /// <summary>A flat net of twigs, spread along X, square to the swell.</summary>
    public static void Fan(SeabedMesh m, ref MoverRng rng, int individual, int lod, float phase)
    {
        (float wide, float tall, uint stem, uint twig) = individual switch
        {
            0 => (0.62f, 1.15f, Hue.Of(0.42f, 0.22f, 0.42f), Hue.Of(0.74f, 0.46f, 0.78f)),
            1 => (0.80f, 1.45f, Hue.Of(0.56f, 0.18f, 0.12f), Hue.Of(0.92f, 0.40f, 0.26f)),
            2 => (0.52f, 0.85f, Hue.Of(0.60f, 0.42f, 0.14f), Hue.Of(0.96f, 0.80f, 0.36f)),
            _ => (0.70f, 1.05f, Hue.Of(0.50f, 0.30f, 0.30f), Hue.Of(0.96f, 0.70f, 0.70f))
        };
        m.Water = Growing.Surge(phase, tall, tall * 0.15f, 0.12f, 1.5f);
        int salt = 300 + individual * 11;
        // A shallow bowl, as they grow.
        Vector3 Bowl(Vector3 p) => p with { Z = p.Z + 0.22f * p.X * p.X / wide + 0.10f * tall * (Growing.Noise(p * 2.2f / tall, salt) - 0.5f) * MathF.Min(1, MathF.Max(0, p.Y / tall * 3)) };
        float Rim(float a) => 0.90f + 0.36f * (Growing.Noise(new Vector3(a * 1.6f, 0, 7), salt) - 0.4f);
        m.With(KitMaterial.Coral, 3);
        if (lod == 2)
        {
            const int n = 9;
            foreach (float s in (ReadOnlySpan<float>)[1, -1])
                m.Skin(2, n, (i, c) =>
                {
                    int k = s > 0 ? c : n - 1 - c;
                    float a = (k / (n - 1f) - 0.5f) * 3.9f, r = i == 0 ? 0 : Rim(a) * (k % 2 == 0 ? 1 : 0.88f);
                    return Bowl(new Vector3(MathF.Sin(a) * wide * r, tall * 0.52f + MathF.Cos(a) * tall * 0.47f * r - (i == 0 ? tall * 0.45f : 0), 0)) + new Vector3(0, 0, s * 0.0005f);
                }, (i, _) => Hue.Shade(i == 0 ? stem : twig, 0.8f), wrap: false, startPoint: true, inside: true);
            m.Stem(new Vector3(0, -0.15f, 0), new Vector3(0, tall * 0.2f, 0), 0.03f, 0.02f, stem, stem, 3);
            return;
        }
        float gap = tall * (lod == 0 ? 0.054f : 0.092f);
        var places = new List<Vector3>();
        for (float y = tall * 0.12f; y < tall; y += gap)
            for (float x = -wide; x < wide; x += gap)
            {
                var p = new Vector3(x + rng.Range(-0.45f, 0.45f) * gap, y + rng.Range(-0.45f, 0.45f) * gap, 0);
                float dx = p.X / wide, dy = (p.Y - tall * 0.54f) / (tall * 0.46f);
                if (MathF.Sqrt(dx * dx + dy * dy) < Rim(MathF.Atan2(dx, dy))) places.Add(p);
            }
        List<Growing.Node> nodes = Growing.Fill(places, [new Vector3(0, -0.15f, 0)], gap * 1.05f, gap * 0.80f, 10, lod == 0 ? 300 : 68, new Vector3(0, 0.35f, 0));
        (List<int[]> runs, float[] radius) = Growing.Limbs(nodes, tall * (lod == 0 ? 0.0044f : 0.0085f), 2.6f);
        foreach (int[] run in runs)
        {
            Vector3[] path = [.. run.Select(i => Bowl(nodes[i].P))];
            bool main = radius[run[^1]] < radius[run[Math.Min(1, run.Length - 1)]] * 0.45f;
            float R(int i) => i == 0 && run[0] != 0 ? radius[run[1]] : radius[run[i]];
            uint Tone(int i) => Hue.Mix(stem, twig, Growing.Step(tall * 0.030f, tall * 0.006f, R(i)));
            if (main) { m.Stem(path, R, Tone, lod == 0 && run[0] == 0 ? 4 : 3); continue; }
            var across = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 d = Vector3.Normalize(path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(0, i - 1)]);
                across[i] = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitZ)) * R(i) * 1.15f;
            }
            m.Blade(path, across, Tone, lit: 0.4f);
        }
        // Short side twigs close the net between the long ones.
        for (int i = 3; i < nodes.Count; i++)
        {
            if (radius[i] > tall * 0.016f || lod > 0 && i % 2 == 0) continue;
            Vector3 p = nodes[i].P, d = Vector3.Normalize(p - nodes[nodes[i].From].P), w = new(d.Y, -d.X, 0);
            foreach (float s in (ReadOnlySpan<float>)[1, -1])
            {
                if ((i + (s > 0 ? 1 : 0)) % 2 == 0 && i % 5 > 0) continue;
                Vector3 e = p + Vector3.Normalize(d + w * (s * rng.Range(0.8f, 1.4f))) * (gap * rng.Range(0.8f, 1.3f));
                m.Blade([Bowl(p), Bowl(e)], [Vector3.Normalize(d - w * s) * (tall * (lod == 0 ? 0.0052f : 0.012f)), default], _ => twig, lit: 0.4f);
            }
        }
    }
}
