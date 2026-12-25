using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Rocks and what has settled on them.</summary>
internal static class SeabedRocks
{
    /// <summary>
    /// A stone: the room between a dozen planes, its edges worn round, and rough. Points are given by their
    /// direction from the middle, which is on the ground.
    /// </summary>
    internal static Func<Vector3, Vector3> Stone(Vector3 size, int salt, float worn, float rough)
    {
        var rng = new MoverRng(salt, 0x57014E);
        var planes = new (Vector3 N, float H)[13];
        for (int i = 0; i < planes.Length; i++)
        {
            float y = 1 - 1.5f * (i + 0.5f) / planes.Length, a = i * 2.39996f + rng.Range(-0.4f, 0.4f), flat = MathF.Sqrt(1 - y * y);
            planes[i] = (new Vector3(MathF.Sin(a) * flat, y, MathF.Cos(a) * flat), rng.Range(0.76f, 1));
        }
        return d =>
        {
            float sum = 0;
            foreach ((Vector3 n, float h) in planes)
            {
                float facing = Vector3.Dot(d, n) / h;
                if (facing > 0.05f) sum += MathF.Pow(facing, worn);
            }
            float r = MathF.Pow(sum, -1 / worn) * (1 + rough * Growing.Rough(d * 2.6f, salt));
            // Cracks and steps of a finer grain.
            r *= 1 + rough * 0.45f * Growing.Rough(d * 6.5f, salt + 1);
            return d * size * r;
        };
    }

    /// <summary>The way out of a surface that is given by directions.</summary>
    internal static Vector3 Out(Func<Vector3, Vector3> shape, Vector3 d)
    {
        Vector3 a = Vector3.Normalize(Vector3.Cross(MathF.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, d)), b = Vector3.Cross(d, a), p = shape(d);
        Vector3 n = Vector3.Cross(shape(Vector3.Normalize(d + a * 0.08f)) - p, shape(Vector3.Normalize(d + b * 0.08f)) - p);
        return n.LengthSquared() < 1e-12f ? d : Vector3.Normalize(n);
    }

    // ---- boulder with weed ----

    public static void WeedyBoulder(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        (Vector3 size, uint stone, uint dark) = individual switch
        {
            0 => (new Vector3(0.75f, 0.85f, 0.62f), Hue.Of(0.62f, 0.59f, 0.53f), Hue.Of(0.40f, 0.38f, 0.36f)),
            1 => (new Vector3(1.10f, 1.05f, 0.90f), Hue.Of(0.52f, 0.52f, 0.52f), Hue.Of(0.34f, 0.35f, 0.36f)),
            2 => (new Vector3(0.62f, 0.50f, 0.78f), Hue.Of(0.66f, 0.56f, 0.46f), Hue.Of(0.44f, 0.36f, 0.30f)),
            _ => (new Vector3(1.25f, 1.75f, 1.05f), Hue.Of(0.56f, 0.55f, 0.50f), Hue.Of(0.36f, 0.36f, 0.32f))
        };
        int salt = 1000 + individual * 17;
        Func<Vector3, Vector3> shape = Stone(size, salt, 26, 0.15f);
        uint green = Hue.Of(0.44f, 0.50f, 0.26f), pink = Hue.Of(0.84f, 0.56f, 0.60f);
        m.With(KitMaterial.Plaster);
        int fine = lod switch { 0 => 6, 1 => 3, _ => 2 };
        m.Rock(fine, shape, (d, p) =>
        {
            float n = Growing.Noise(p * 2.7f, salt + 1), crust = Growing.Noise(p * 3.6f, salt + 2);
            uint c = Hue.Mix(dark, stone, 0.30f + 0.55f * n + 0.35f * d.Y + 0.5f * Growing.Rough(p * 9, salt + 7));
            c = Hue.Mix(c, green, Growing.Step(0.45f, 0.62f, crust) * Growing.Step(-0.1f, 0.5f, d.Y) * 0.8f);
            return Hue.Mix(c, pink, Growing.Step(0.60f, 0.70f, Growing.Noise(p * 4.4f, salt + 3)) * 0.8f);
        }, -0.38f, 0.86f);
        if (lod == 2) return;

        // Weed in beds of one kind each, on the top and the shoulders, hanging down with the swell.
        ReadOnlySpan<uint> kinds = [Hue.Of(0.66f, 0.56f, 0.24f), Hue.Of(0.80f, 0.32f, 0.34f), Hue.Of(0.58f, 0.76f, 0.34f), Hue.Of(0.60f, 0.46f, 0.20f)];
        float mean = (size.X + size.Y + size.Z) / 3;
        m.With(KitMaterial.Weed, 2.5f);
        int beds = lod == 0 ? 5 : 4, tufts = lod == 0 ? 6 : 3, blades = lod == 0 ? 4 : 2;
        for (int bed = 0; bed < beds; bed++)
        {
            uint tone = kinds[(bed + individual) % kinds.Length];
            Vector3 middle = Growing.Towards(bed * 2.39996f + individual + 0.6f, 1.25f - 0.24f * bed);
            for (int i = 0; i < tufts; i++)
            {
                float far = 0.36f * MathF.Sqrt(i / (float)tufts);
                Vector3 d = Vector3.Normalize(middle + Growing.Towards(i * 2.4f, 0.2f) * far), n = Out(shape, d), root = SeabedMesh.OnRock(fine, shape, d).At - n * 0.01f;
                for (int k = 0; k < blades; k++)
                {
                    float b = MathF.Tau * (k + rng.Range(-0.35f, 0.35f)) / blades, l = mean * rng.Range(0.24f, 0.42f);
                    Vector3 side = Vector3.Normalize(Vector3.TransformNormal(Growing.Towards(b, 0.35f), SeabedMesh.Upright(n)) + new Vector3(0, -0.15f, 0.25f));
                    Vector3 wide = Vector3.Normalize(Vector3.Cross(side, n + new Vector3(0.01f, 0.02f, 0.03f))) * l * (lod == 0 ? 0.105f : 0.20f);
                    Vector3 end = root + side * l * 0.9f + n * l * 0.10f + new Vector3(0, -l * 0.30f, l * 0.12f);
                    uint c = Hue.Vary(tone, ref rng, 0.16f);
                    m.Blade([root, Vector3.Lerp(root, end, 0.5f) + n * l * 0.20f, end], [wide * 0.55f, wide, default], q => q == 0 ? Hue.Shade(c, 0.6f) : q == 1 ? c : Hue.Shade(c, 1.2f), 0.0006f);
                }
            }
        }

        // Barnacles sit together where the water is strong.
        m.With(KitMaterial.Coral, 5);
        uint lime = Hue.Of(0.88f, 0.86f, 0.78f);
        int barnacles = lod == 0 ? 30 : 6;
        Vector3 patch = default;
        for (int i = 0; i < barnacles; i++)
        {
            if (i % 8 == 0) patch = Growing.Towards(rng.Range(0, 6.28f), rng.Range(0.1f, 0.9f));
            Vector3 d = Vector3.Normalize(patch + new Vector3(rng.Range(-0.17f, 0.17f), rng.Range(-0.15f, 0.15f), rng.Range(-0.17f, 0.17f)));
            (Vector3 at, Vector3 n) = SeabedMesh.OnRock(fine, shape, d);
            float r = rng.Range(0.022f, 0.042f) * (0.7f + 0.3f * mean) * (lod == 1 ? 2.2f : 1);
            uint c = Hue.Vary(lime, ref rng);
            m.Push(at - n * r * 0.45f, n, rng.Range(0, 6));
            if (lod == 0) m.Turned([new(r, 0), new(r * 0.48f, r * 1.15f), new(0, r * 0.65f)], 5, (k, _) => k == 0 ? Hue.Shade(c, 0.7f) : k == 1 ? c : Hue.Shade(c, 0.25f), endPoint: true);
            else m.Turned([new(r, 0), new(0, r)], 4, (_, _) => c, endPoint: true);
            m.Pop();
        }
        if (lod > 0 || individual % 2 == 0) return;
        m.Still = true;
        Vector3 low = Growing.Towards(2.2f, 0.15f);
        (Vector3 seat, Vector3 off) = SeabedMesh.OnRock(fine, shape, low);
        m.Push(seat, off, 1);
        Seabed.Draw(m, Growth.Starfish, individual == 1 ? 0 : 2, 1, 0);
        m.Pop();
    }

    // ---- coral head ----

    private readonly record struct Guest(Growth What, int Which, float Bearing, float Rise, float Scale);

    /// <param name="Waist">How far it is drawn in at the foot, where the sand grinds it.</param>
    private readonly record struct HeadForm(float Wide, float Tall, float Waist, Guest[] Guests);

    private static readonly HeadForm[] Heads =
    [
        new(1.35f, 2.5f, 0.30f,
        [
            new(Growth.StaghornCoral, 0, 0.3f, 1.35f, 1.05f), new(Growth.BrainCoral, 1, 2.3f, 0.95f, 1.0f), new(Growth.SeaFan, 0, 4.4f, 0.85f, 0.95f), new(Growth.SoftCoral, 0, 1.2f, 0.62f, 0.85f),
            new(Growth.TubeSponge, 0, 5.4f, 0.70f, 0.95f), new(Growth.TableCoral, 3, 3.4f, 0.50f, 1.1f), new(Growth.BrainCoral, 3, 0.2f, 0.30f, 1.2f), new(Growth.Anemone, 0, 2.7f, 0.30f, 1.2f),
            new(Growth.SoftCoral, 3, 4.9f, 0.20f, 0.8f), new(Growth.StaghornCoral, 1, 6.0f, 0.35f, 0.6f)
        ]),
        new(1.60f, 3.2f, 0.42f,
        [
            new(Growth.TableCoral, 1, 0.9f, 1.30f, 1.25f), new(Growth.StaghornCoral, 3, 3.4f, 1.10f, 1.2f), new(Growth.SeaFan, 1, 1.9f, 0.70f, 0.95f), new(Growth.BrainCoral, 0, 5.3f, 0.85f, 1.05f),
            new(Growth.TubeSponge, 1, 4.3f, 0.60f, 0.95f), new(Growth.SoftCoral, 1, 0.3f, 0.45f, 0.95f), new(Growth.BarrelSponge, 3, 2.7f, 0.42f, 1.1f), new(Growth.SoftCoral, 0, 5.8f, 0.20f, 0.85f),
            new(Growth.SeaFan, 2, 3.6f, 0.30f, 0.9f), new(Growth.Anemone, 3, 1.3f, 0.15f, 1.2f), new(Growth.BrainCoral, 1, 4.7f, 0.10f, 0.9f)
        ]),
        new(1.45f, 3.9f, 0.34f,
        [
            new(Growth.SeaFan, 3, 0.6f, 1.30f, 1.25f), new(Growth.PillarCoral, 3, 2.9f, 1.05f, 1.1f), new(Growth.BrainCoral, 2, 4.6f, 0.80f, 0.85f), new(Growth.SoftCoral, 3, 1.7f, 0.75f, 1.05f),
            new(Growth.StaghornCoral, 2, 6.0f, 0.65f, 0.85f), new(Growth.TubeSponge, 3, 3.6f, 0.50f, 1.1f), new(Growth.TableCoral, 2, 0.4f, 0.30f, 0.9f), new(Growth.SeaFan, 0, 2.4f, 0.20f, 0.95f),
            new(Growth.TubeSponge, 2, 5.2f, 0.15f, 1.0f), new(Growth.SoftCoral, 1, 4.0f, 0.10f, 0.9f), new(Growth.Anemone, 1, 1.2f, 0.15f, 1.4f)
        ]),
        new(1.75f, 2.0f, 0.18f,
        [
            new(Growth.TableCoral, 0, 0.6f, 0.80f, 0.95f), new(Growth.StaghornCoral, 1, 4.2f, 1.00f, 1.15f), new(Growth.BrainCoral, 0, 2.7f, 0.70f, 0.95f), new(Growth.TubeSponge, 0, 5.6f, 0.70f, 1.0f),
            new(Growth.SeaFan, 2, 0.2f, 0.50f, 1.1f), new(Growth.SoftCoral, 0, 3.5f, 0.35f, 0.9f), new(Growth.PillarCoral, 2, 1.8f, 1.05f, 0.7f), new(Growth.GiantClam, 0, 5.0f, 0.40f, 0.7f),
            new(Growth.Anemone, 0, 0.8f, 0.15f, 1.3f), new(Growth.BrainCoral, 3, 4.5f, 0.10f, 1.2f)
        ])
    ];

    /// <summary>
    /// The centre piece of a reef: a block of old coral rock, crusted in every colour, with whole colonies
    /// standing on it. They are the ones a coral of its own shows from a little further away.
    /// </summary>
    public static void CoralHead(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        HeadForm f = Heads[individual];
        int salt = 1200 + individual * 23;
        Func<Vector3, Vector3> stone = Stone(Vector3.One, salt, 9, 0.30f);
        Vector3 Shape(Vector3 d)
        {
            Vector3 p = stone(d);
            // Widest above the middle, with hollows that a fish can stand in.
            float y = Math.Clamp(p.Y, -0.3f, 1), k = 1 - f.Waist * MathF.Pow(1 - Math.Clamp((y + 0.1f) / 0.75f, 0, 1), 1.5f);
            k *= 1 - 0.20f * Growing.Step(0.62f, 0.85f, Growing.Noise(d * 3.1f, salt + 9)) * Growing.Step(0.8f, 0.4f, d.Y);
            return new Vector3(p.X * f.Wide * k, y * f.Tall, p.Z * f.Wide * k * 0.9f);
        }
        uint lime = Hue.Of(0.76f, 0.70f, 0.58f), shade = Hue.Of(0.52f, 0.47f, 0.42f);
        uint[] crust = [Hue.Of(0.90f, 0.54f, 0.62f), Hue.Of(0.66f, 0.48f, 0.72f), Hue.Of(0.94f, 0.70f, 0.36f), Hue.Of(0.58f, 0.66f, 0.42f), Hue.Of(0.90f, 0.48f, 0.32f)];
        m.Still = true;
        m.With(KitMaterial.Coral, 0.9f);
        int fine = lod switch { 0 => 7, 1 => 4, _ => 2 };
        m.Rock(fine, Shape, (d, p) =>
        {
            uint c = Hue.Mix(shade, lime, 0.45f + 0.5f * Growing.Noise(p * 2.1f, salt + 1) + 0.25f * d.Y);
            for (int i = 0; i < crust.Length; i++)
                c = Hue.Mix(c, crust[i], Growing.Step(0.60f, 0.66f, Growing.Noise(p * 1.7f + new Vector3(i * 7.7f), salt + 2 + i)) * 0.95f);
            return c;
        }, -0.36f, 0.72f);

        // Corals that grow as shelves, one above the other, where the wall is steep.
        int shelves = lod switch { 0 => 10, 1 => 5, _ => 0 };
        for (int i = 0; i < shelves; i++)
        {
            float a = (i / 3) * 2.1f + individual + rng.Range(-0.35f, 0.35f), rise = 0.12f + 0.30f * (i % 3) + rng.Range(-0.05f, 0.05f), r = f.Wide * rng.Range(0.20f, 0.33f);
            Vector3 d = Growing.Towards(a, rise), at = SeabedMesh.OnRock(fine, Shape, d).At;
            uint c = Hue.Vary(crust[(i / 3 + individual) % crust.Length], ref rng, 0.1f), rim = Hue.Mix(c, Hue.Of(1, 0.96f, 0.88f), 0.6f);
            int own = salt + 90 + i;
            m.With(KitMaterial.Coral, 1.8f);
            m.Push(at, Vector3.Normalize(new Vector3(d.X * 0.35f, 1, d.Z * 0.35f)), 0);
            m.Turned([new(0, -r * 0.42f), new(r, -r * 0.03f), new(r * 1.03f, r * 0.04f), new(0, r * 0.05f)], lod == 0 ? 8 : 6, (q, _) => q switch { 0 => Hue.Shade(c, 0.6f), 1 => Hue.Shade(c, 0.8f), 2 => rim, _ => c },
                     (q, k, p) => new Vector3(p.X, 0, p.Z) * (0.80f + 0.45f * Growing.Noise(new Vector3(k * 1.4f, 0, 0), own)) + new Vector3(0, p.Y + (q is 1 or 2 ? r * 0.12f * Growing.Rough(new Vector3(k * 1.1f, 3, 0), own) : 0), 0), startPoint: true, endPoint: true);
            m.Pop();
        }

        // Low mounds of young coral fill in between the large colonies.
        int mounds = lod switch { 0 => 6, 1 => 4, _ => 2 };
        for (int i = 0; i < mounds; i++)
        {
            float a = i * 2.39996f + 0.9f, rise = 1.25f - 1.2f * i / mounds, r = f.Wide * rng.Range(0.12f, 0.22f) * (lod == 2 ? 2 : 1);
            Vector3 d = Growing.Towards(a, rise), n = Out(Shape, d), at = SeabedMesh.OnRock(fine, Shape, d).At - n * r * 0.30f;
            uint c = Hue.Vary(crust[i % crust.Length], ref rng, 0.12f), low = Hue.Shade(c, 0.62f), high = Hue.Mix(c, Hue.Of(1, 0.95f, 0.85f), 0.35f);
            m.With(i % 3 == 0 && lod < 2 ? KitMaterial.Reptile : KitMaterial.Coral, i % 3 == 0 ? 1.6f : 2.2f);
            Matrix4x4 up = SeabedMesh.Upright(n);
            int own = salt + 60 + i;
            m.Lump(lod == 0 ? 2 : 1, q => at + Vector3.TransformNormal(new Vector3(q.X, q.Y * 0.8f, q.Z) * (r * (1 + 0.5f * Growing.Rough(q * 1.8f, own))), up), (q, _) => q.Y > 0.35f ? high : q.Y > -0.1f ? c : low, -0.6f);
        }

        foreach (Guest g in f.Guests)
        {
            if (lod == 2 && g.Rise < 1.08f) continue;
            Vector3 d = Growing.Towards(g.Bearing, g.Rise), n = Out(Shape, d);
            // They grow out from the wall and then up to the light. A fan keeps square to the swell.
            bool flat = g.What is Growth.BrainCoral or Growth.Anemone or Growth.GiantClam or Growth.BarrelSponge or Growth.PillarCoral;
            Vector3 up = Vector3.Normalize(n * 0.75f + new Vector3(0, flat ? 0.25f : 0.8f, 0));
            float turn = g.What == Growth.SeaFan ? 0.15f : g.Bearing;
            m.Push(SeabedMesh.OnRock(fine, Shape, d).At - n * (g.What is Growth.Anemone or Growth.SoftCoral or Growth.GiantClam ? 0.04f : g.What == Growth.TableCoral ? 0.22f : 0.12f), up, turn, g.Scale);
            Seabed.Draw(m, g.What, g.Which, Math.Min(2, lod + 1), 0);
            m.Pop();
        }
    }
}
