using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// Ships that never came home: a cog on her side, a longship of which hardly more than the ribs are left, a
/// carrack broken in two and a fishing boat. +Z was forward.
/// </summary>
internal static class SeabedWreck
{
    public static void Draw(SeabedMesh m, ref MoverRng rng, int individual, int lod)
    {
        switch (individual)
        {
            case 0: Cog(m, ref rng, lod); break;
            case 1: Longship(m, ref rng, lod); break;
            case 2: Carrack(m, ref rng, lod); break;
            default: Boat(m, ref rng, lod); break;
        }
    }

    // ---- the ships ----

    private static readonly HullForm CogForm = new()
    {
        HalfBeam = 3.2f,
        KeelLine = u => 0.25f * u * u * u * u,
        SheerLine = u => 4.0f + (u > 0 ? 1.5f : 1.2f) * MathF.Pow(MathF.Abs(u), 2.2f),
        Stern = y => -8.2f - y * 0.30f,
        Bow = y => 6.4f + y * 0.70f,
        Section = [new(0, 0.05f), new(0.10f, 0.55f), new(0.25f, 0.82f), new(0.5f, 0.96f), new(0.8f, 1), new(1, 0.98f)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(u), float.Lerp(2, 3.2f, h))), float.Lerp(1, 0.66f, h))
    };

    /// <summary>She went over to port; her deck looks out over the sand and there is a hole in what is now her roof.</summary>
    private static void Cog(SeabedMesh m, ref MoverRng rng, int lod)
    {
        Matrix4x4 turn = Matrix4x4.CreateRotationZ(-1.10f) * Matrix4x4.CreateRotationX(-0.05f);
        var hulk = new Hulk(m, CogForm, Hulk.Settle(CogForm, turn, 0.85f, new Vector3(-1.4f, 0, 0)), 10, 21, lod)
        {
            Holes = [new(-1, -0.12f, 0.50f, 0.27f, 0.34f), new(-1, 0.62f, 0.55f, 0.12f, 0.24f), new(1, 0.30f, 0.95f, 0.20f, 0.25f)], Clinker = true, Loose = 0.05f
        };
        hulk.Planks();
        hulk.Backbone(0.19f);
        if (lod < 2) hulk.Ribs(1.15f, 0.085f, 0.8f);
        hulk.Deck(2.75f, -0.97f, -0.42f, 0.75f, 4, 0.22f);
        hulk.Deck(2.75f, 0.40f, 0.92f, 0.55f, 3, 0.22f);
        if (lod < 2) hulk.Deck(2.75f, -0.32f, 0.32f, -1, 2, 0.22f);
        foreach (float side in (ReadOnlySpan<float>)[1, -1])
        {
            hulk.Along(1, -0.98f, side > 0 ? 0.08f : 0.97f, side, 0.03f, 0.10f);
            if (lod == 0) hulk.Along(0.70f, -0.95f, 0.94f, side, -0.06f, 0.08f);
        }

        m.Push(hulk.Place);
        // The castle aft: posts, a frame and what is left of its floor.
        m.With(KitMaterial.Timber);
        float[] xs = [-2.1f, 2.1f], zs = [-9.3f, -7.4f, -5.4f];
        if (lod < 2)
        {
            foreach (float x in xs)
            {
                foreach (float z in zs)
                {
                    if (x > 0 && z > -6) continue;
                    m.Bar(new Vector3(x, 3.6f, z), new Vector3(x, z < -7 && x < 0 ? 7.0f : 6.3f, z), new Vector3(0.09f, 0, 0), new Vector3(0, 0, 0.09f), Wood(m, new Vector3(x, 5, z)));
                }
                m.Bar(new Vector3(x, 5.9f, -9.5f), new Vector3(x, 5.9f, x > 0 ? -6.9f : -5.1f), new Vector3(0.09f, 0, 0), new Vector3(0, 0.11f, 0), Wood(m, new Vector3(x, 6, -7)));
            }
            m.Bar(new Vector3(-2.2f, 6.95f, -9.5f), new Vector3(-2.2f, 6.9f, -7.2f), new Vector3(0.07f, 0, 0), new Vector3(0, 0.07f, 0), Wood(m, new Vector3(-2, 7, -8)));
            foreach (float z in zs) m.Bar(new Vector3(-2.3f, 5.75f, z), new Vector3(z > -6 ? 0.4f : 2.3f, 5.75f, z), new Vector3(0, 0, 0.09f), new Vector3(0, 0.09f, 0), Wood(m, new Vector3(0, 6, z)));
        }
        m.With(KitMaterial.Planks);
        for (int i = 0; i < (lod == 0 ? 9 : lod == 1 ? 4 : 2); i++)
        {
            float w = lod == 0 ? 0.42f : lod == 1 ? 0.9f : 1.7f, x = -2.0f + i * (lod == 0 ? 0.46f : lod == 1 ? 0.98f : 1.8f);
            if (lod == 0 && i is 5 or 8) continue;
            m.Bar(new Vector3(x, 6.02f, -9.5f), new Vector3(x + rng.Range(-0.05f, 0.05f), 6.02f, rng.Range(-7.6f, -5.1f)), new Vector3(w / 2, 0, 0), new Vector3(0, 0.03f, 0), Wood(m, new Vector3(x, 6, -8)));
        }
        // The rudder still hangs from its irons.
        m.Bar(new Vector3(0, 0.1f, -8.75f), new Vector3(0, 4.6f, -10.05f), new Vector3(0.06f, 0, 0), new Vector3(0, 0, 0.52f), Wood(m, new Vector3(0, 2, -9)), 0.55f);
        if (lod == 0)
        {
            m.With(KitMaterial.Iron);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.8f + 1.3f * i, z = -8.3f - y * 0.30f;
                m.Bar(new Vector3(0, y, z + 0.4f), new Vector3(0, y - 0.04f, z - 0.75f), new Vector3(0.085f, 0, 0), new Vector3(0, 0.05f, 0), Rust);
            }
        }
        // What stands of the mast.
        Spar(m, [new(0, 0.2f, 0.4f), new(0.05f, 2.9f, 0.4f), new(0.0f, 5.6f, 0.3f)], 0.27f, 0.23f, lod, true);
        m.Pop();

        // The rest of it lies on the sand, with the yard across it and the stay trailing.
        Spar(m, [new(5.6f, 0.30f, 1.6f), new(7.0f, 0.24f, -2.6f), new(8.5f, 0.05f, -7.4f)], 0.23f, 0.13f, lod, false, true);
        Spar(m, [new(4.6f, 0.05f, -4.6f), new(7.4f, 0.52f, -3.6f), new(10.6f, 0.10f, -2.7f)], 0.10f, 0.07f, lod, false);
        if (lod < 2)
        {
            Line(m, [new(8.4f, 0.10f, -7.2f), new(9.4f, 0.03f, -5.6f), new(8.9f, 0.03f, -4.0f), new(9.9f, 0.04f, -2.9f), new(8.8f, 0.03f, -0.8f), new(7.2f, 0.04f, 0.6f)], lod);
            Line(m, [new(3.3f, 2.9f, 0.4f), new(4.6f, 1.2f, 1.6f), new(5.4f, 0.05f, 2.9f), new(6.6f, 0.03f, 3.3f)], lod);
            Anchor(m, Matrix4x4.CreateRotationZ(1.45f) * Matrix4x4.CreateRotationY(0.5f) * Matrix4x4.CreateTranslation(4.9f, 0.16f, 6.4f), lod);
        }
        for (int i = 0; i < (lod == 0 ? 6 : lod == 1 ? 4 : 0); i++)
        {
            float a = i * 2.4f + 0.4f;
            Cask(m, new Vector3(4.0f + 1.2f * MathF.Sin(a) + 0.2f * i, i == 3 ? 0.02f : 0.24f, -0.4f + 1.5f * MathF.Cos(a)), i == 3 ? 0.15f : 1.45f, a * 1.7f, i % 3 == 1, lod);
        }
        Strewn(m, ref rng, lod switch { 0 => 22, 1 => 8, _ => 3 }, new Vector3(4.5f, 0, -1), 5.0f, 7.0f);
        Overgrow(m, hulk, lod,
        [
            new(Growth.SeaFan, 1, 0.22f, 0.42f, -1, 1.1f), new(Growth.SoftCoral, 0, -0.45f, 0.45f, -1, 1.2f), new(Growth.TubeSponge, 0, -0.66f, 0.62f, -1, 1.1f), new(Growth.Anemone, 1, 0.40f, 0.60f, -1, 1.4f),
            new(Growth.SoftCoral, 1, 0.74f, 0.30f, -1, 1.0f), new(Growth.RedWeed, 0, 0.35f, 0.98f, -1, 1.5f), new(Growth.RedWeed, 1, -0.35f, 0.98f, -1, 1.5f), new(Growth.Bladderwrack, 0, 0.05f, 0.95f, -1, 1.3f),
            new(Growth.SeaFan, 2, -0.80f, 0.25f, -1, 1.0f), new(Growth.TableCoral, 3, 0.05f, 0.10f, -1, 0.9f), new(Growth.BrainCoral, 1, 0.52f, 0.25f, -1, 0.9f)
        ], [new(Growth.SeaFan, 0, 3.6f, 3.4f, 1), new(Growth.TubeSponge, 2, 5.6f, -7.6f, 1), new(Growth.Bladderwrack, 1, 6.9f, -1.2f, 1.2f)]);
    }

    private static readonly HullForm LongshipForm = new()
    {
        HalfBeam = 2.35f,
        KeelLine = u => 0.8f * u * u * u * u,
        SheerLine = u => 1.75f + 1.9f * MathF.Pow(MathF.Abs(u), 3),
        Stern = y => -9.2f - 1.15f * MathF.Sqrt(MathF.Max(0, y)),
        Bow = y => 9.2f + 1.15f * MathF.Sqrt(MathF.Max(0, y)),
        Section = [new(0, 0.05f), new(0.14f, 0.40f), new(0.34f, 0.74f), new(0.6f, 0.92f), new(1, 1)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(u), float.Lerp(1.8f, 2.4f, h))), 0.85f)
    };

    /// <summary>The sand has kept the bottom of her; above it the ribs stand bare between two proud ends.</summary>
    private static void Longship(SeabedMesh m, ref MoverRng rng, int lod)
    {
        Matrix4x4 turn = Matrix4x4.CreateRotationZ(0.16f) * Matrix4x4.CreateRotationX(0.02f);
        var hulk = new Hulk(m, LongshipForm, Hulk.Settle(LongshipForm, turn, 0.50f, default), 8, 57, lod)
        {
            Top = u => 0.30f + 0.70f * u * u * u * u + (u is > 0.25f and < 0.5f ? 0.35f : 0), Thick = 0.045f, Clinker = true, Loose = 0.10f, Wood = Hue.Of(0.88f, 0.94f, 1)
        };
        hulk.Planks();
        hulk.Backbone(0.13f);
        hulk.Ribs(0.88f, 0.062f, 0.62f);
        hulk.Along(0.60f, -0.62f, 0.50f, 1, 0.09f, 0.055f);
        hulk.Along(0.60f, -0.30f, 0.78f, -1, 0.09f, 0.055f);
        hulk.Along(1, 0.18f, 0.70f, 1, 0.02f, 0.06f);
        if (lod < 2) hulk.Along(1, -0.74f, -0.38f, -1, 0.02f, 0.06f);

        m.Push(hulk.Place);
        // Stem and stern run up into scrolls; the one aft has lost its head.
        foreach (float end in (ReadOnlySpan<float>)[1, -1])
        {
            int n = lod switch { 0 => 20, 1 => 11, _ => 6 };
            Vector3 foot = LongshipForm.At(end, 1) with { X = 0 };
            var path = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                if (t < 0.35f) { path.Add(foot + new Vector3(0, 2.0f * t / 0.35f - 0.5f, end * (0.10f + 0.35f * MathF.Sin(t / 0.35f * 1.5f)))); continue; }
                if (end < 0) break;
                // Rolled up inwards.
                float a = (t - 0.35f) / 0.65f * 7.2f, r = 0.52f * (1 - 0.105f * a);
                path.Add(foot + new Vector3(0, 1.5f + MathF.Sin(a) * r, 0.45f - 0.52f + MathF.Cos(a) * r));
            }
            m.With(KitMaterial.Timber);
            m.Stem([.. path], k => 0.15f * (1 - 0.45f * k / n), k => Wood(m, path[k]), lod == 0 ? 6 : 4, startPoint: true);
        }
        // Keelson with the step of the mast, and thwarts that have come loose.
        m.With(KitMaterial.Timber);
        m.Bar(new Vector3(0, 0.22f, -6.5f), new Vector3(0, 0.22f, 6.2f), new Vector3(0.13f, 0, 0), new Vector3(0, 0.10f, 0), Wood(m, new Vector3(0, 0.3f, 0)));
        m.Bar(new Vector3(0, 0.40f, -1.2f), new Vector3(0, 0.40f, 1.1f), new Vector3(0.30f, 0, 0), new Vector3(0, 0.17f, 0), Wood(m, new Vector3(0, 0.5f, 0)));
        for (int i = 0; i < (lod == 0 ? 6 : lod == 1 ? 3 : 0); i++)
        {
            float z = -5.6f + 2.2f * i * (lod == 0 ? 1 : 2) + rng.Range(-0.2f, 0.2f), x = LongshipForm.AtHeight(LongshipForm.Station(z, 1.1f), 1.1f).X - 0.1f, drop = i % 3 == 1 ? 0.85f : 0.05f;
            m.Bar(new Vector3(x, 1.12f, z), new Vector3(i % 3 == 2 ? -x * 0.2f : -x, 1.10f - drop, z + rng.Range(-0.4f, 0.4f)), new Vector3(0, 0, 0.13f), new Vector3(0, 0.03f, 0), Wood(m, new Vector3(0, 1, z)));
        }
        m.Pop();

        // Mast, oars and shields.
        Spar(m, [new(-0.6f, 0.55f, -1.6f), new(-2.7f, 0.95f, 2.0f), new(-5.4f, 0.10f, 6.6f)], 0.17f, 0.11f, lod, true);
        for (int i = 0; i < (lod == 0 ? 5 : lod == 1 ? 2 : 0); i++)
        {
            float s = i % 2 == 0 ? 1 : -1;
            Vector3 a = new(s * rng.Range(2.9f, 3.6f), 0.06f, rng.Range(-6, 4)), b = a + new Vector3(s * rng.Range(-0.5f, 1.6f), 0, 4.2f);
            m.With(KitMaterial.Timber);
            m.Stem(a, b, 0.04f, 0.035f, Wood(m, a), Wood(m, b), lod == 0 ? 5 : 3);
            Vector3 d = Vector3.Normalize(a - b);
            m.With(KitMaterial.Planks);
            m.Bar(a - d * 0.1f, a + d * 0.9f, Vector3.Normalize(Vector3.Cross(Vector3.UnitY, d)) * 0.10f, new Vector3(0, 0.015f, 0), Wood(m, a));
        }
        ReadOnlySpan<uint> paints = [Hue.Of(0.86f, 0.36f, 0.28f), Hue.Of(0.92f, 0.80f, 0.42f), Hue.Of(0.42f, 0.52f, 0.66f), Hue.Of(0.90f, 0.90f, 0.84f)];
        for (int i = 0; i < (lod == 0 ? 7 : lod == 1 ? 4 : 0); i++)
        {
            float s = i % 2 == 0 ? 1 : -1, z = -5 + 1.75f * i;
            Vector3 at = new(s * rng.Range(2.6f, 3.9f), i % 3 == 0 ? 0.26f : 0.05f, z), up = i % 3 == 0 ? new Vector3(s, 0.45f, 0.2f) : new Vector3(rng.Range(-0.2f, 0.2f), 1, rng.Range(-0.2f, 0.2f));
            Shield(m, at, up, paints[i % paints.Length], lod);
        }
        Strewn(m, ref rng, lod switch { 0 => 16, 1 => 6, _ => 2 }, default, 4.2f, 9);
        Overgrow(m, hulk, lod,
        [
            new(Growth.Bladderwrack, 0, 0.36f, 0.62f, 1, 1.2f), new(Growth.RedWeed, 0, -0.55f, 0.30f, 1, 1.5f), new(Growth.Anemone, 0, 0.80f, 0.92f, 1, 1.1f), new(Growth.SoftCoral, 3, -0.86f, 0.78f, -1, 0.9f),
            new(Growth.RedWeed, 2, 0.66f, 0.42f, -1, 1.5f), new(Growth.Bladderwrack, 2, -0.72f, 0.45f, 1, 1.2f)
        ],
        [
            new(Growth.SeaFan, 2, 1.0f, -3.4f, 0.9f), new(Growth.SoftCoral, 0, -1.1f, 3.0f, 1), new(Growth.Seagrass, 0, 3.4f, 1.5f, 1), new(Growth.Seagrass, 1, -3.2f, -2.4f, 1.1f), new(Growth.Seagrass, 2, 2.9f, -7.0f, 1),
            new(Growth.Anemone, 3, -0.9f, -4.6f, 1.2f), new(Growth.Mussels, 0, 0.7f, 5.6f, 1.6f), new(Growth.Bladderwrack, 3, -2.8f, 7.6f, 1.2f)
        ]);
    }

    private static readonly HullForm CarrackForm = new()
    {
        HalfBeam = 3.3f,
        KeelLine = u => 0.15f * u * u * u * u,
        SheerLine = u => 4.4f + (u > 0 ? 2.1f : 2.7f) * MathF.Pow(MathF.Abs(u), 2.4f),
        Stern = y => -8.6f - y * 0.14f,
        Bow = y => 6.9f + 1.5f * MathF.Sqrt(MathF.Max(0, y)),
        Section = [new(0, 0.05f), new(0.10f, 0.50f), new(0.26f, 0.86f), new(0.42f, 1), new(0.70f, 0.93f), new(1, 0.78f)],
        Plan = (u, h) => u > 0 ? MathF.Pow(MathF.Max(0, 1 - MathF.Pow(u, float.Lerp(2.2f, 3.4f, h))), 0.72f)
                               : float.Lerp(MathF.Max(0, 1 - MathF.Pow(-u, 2.4f)), 1 + 0.30f * u * u * u, Growing.Step(0.36f, 0.62f, h))
    };

    /// <summary>Her back broke on a rock: two halves that have slid apart, so that one looks into her decks as into a cut loaf.</summary>
    private static void Carrack(SeabedMesh m, ref MoverRng rng, int lod)
    {
        uint wood = Hue.Of(0.92f, 0.92f, 0.94f);
        Matrix4x4 aftTurn = Matrix4x4.CreateRotationZ(-0.36f) * Matrix4x4.CreateRotationX(0.05f);
        Matrix4x4 foreTurn = Matrix4x4.CreateRotationZ(0.62f) * Matrix4x4.CreateRotationX(-0.08f) * Matrix4x4.CreateRotationY(0.55f);
        var aft = new Hulk(m, CarrackForm, Hulk.Settle(CarrackForm, aftTurn, 0.70f, new Vector3(0, 0, -1.0f), -1, 0), 9, 83, lod)
        {
            To = 0.10f, Holes = [new(1, -0.50f, 0.62f, 0.13f, 0.17f), new(-1, -0.62f, 0.45f, 0.10f, 0.14f)], Loose = 0.04f, Wood = wood
        };
        var fore = new Hulk(m, CarrackForm, Hulk.Settle(CarrackForm, foreTurn, 0.75f, new Vector3(0.6f, 0, 2.6f), 0, 1), 9, 89, lod)
        {
            From = 0.06f, Holes = [new(-1, 0.56f, 0.52f, 0.13f, 0.20f), new(1, 0.42f, 0.80f, 0.12f, 0.25f)], Loose = 0.05f, Wood = wood
        };
        foreach (Hulk half in (ReadOnlySpan<Hulk>)[aft, fore])
        {
            half.Planks();
            half.Backbone(0.20f);
            if (lod < 2) half.Ribs(1.6f, 0.105f, 0.85f);
        }
        aft.Transom();
        aft.Deck(1.55f, -0.80f, 0.02f, 0.45f, 4);
        aft.Deck(3.25f, -0.97f, 0.04f, 0.72f, 5);
        aft.Deck(5.15f, -0.98f, -0.55f, 0.80f, 3);
        fore.Deck(1.55f, 0.14f, 0.70f, 0.40f, 3);
        fore.Deck(3.25f, 0.12f, 0.86f, 0.70f, 4);
        fore.Deck(5.05f, 0.62f, 0.94f, 0.80f, 2);
        foreach (float side in (ReadOnlySpan<float>)[1, -1])
        {
            aft.Along(1, -0.99f, -0.06f, side, 0.02f, 0.11f);
            fore.Along(1, 0.24f, 0.99f, side, 0.02f, 0.11f);
            if (lod > 0) continue;
            aft.Along(0.50f, -0.96f, 0, side, -0.05f, 0.10f);
            fore.Along(0.50f, 0.18f, 0.97f, side, -0.05f, 0.10f);
        }

        // The rail of the castle aft, the stump of the main mast, and the bowsprit.
        m.Push(aft.Place);
        m.With(KitMaterial.Timber);
        for (int i = 0; i < (lod == 0 ? 6 : lod == 1 ? 3 : 0); i++)
            foreach (float side in (ReadOnlySpan<float>)[1, -1])
            {
                Vector3 p = CarrackForm.At(-0.97f + 0.08f * i * (lod == 0 ? 1 : 2), 1);
                p.X = (p.X - 0.05f) * side;
                m.Bar(p, p + new Vector3(0, i == 4 ? 0.4f : 0.95f, 0), new Vector3(0.05f, 0, 0), new Vector3(0, 0, 0.05f), Wood(m, p), 0.8f, 1);
            }
        Spar(m, [new(0, 0.3f, -0.9f), new(0, 3.6f, -0.95f), new(0.1f, 6.4f, -1.1f)], 0.34f, 0.30f, lod, true);
        Spar(m, [new(0, 4.9f, -7.3f), new(0.05f, 7.4f, -7.5f), new(0, 9.6f, -7.8f)], 0.17f, 0.12f, lod, true);
        m.With(KitMaterial.Timber);
        m.Bar(new Vector3(0, 0, -8.85f), new Vector3(0, 4.4f, -9.45f), new Vector3(0.07f, 0, 0), new Vector3(0, 0, 0.55f), Wood(m, new Vector3(0, 2, -9)), 0.6f);
        m.Pop();
        m.Push(fore.Place);
        Spar(m, [new(0, 4.9f, 6.6f), new(0, 6.9f, 10.8f), new(0.1f, 8.6f, 14.0f)], 0.20f, 0.13f, lod, true);
        Spar(m, [new(0, 3.4f, 5.6f), new(0, 6.0f, 5.7f), new(0, 7.9f, 5.9f)], 0.19f, 0.16f, lod, true);
        m.Pop();

        // The main mast fell to starboard and took its fighting top with it.
        Spar(m, [new(-4.6f, 0.35f, -3.0f), new(-7.2f, 0.38f, 1.2f), new(-9.8f, 0.30f, 5.6f)], 0.31f, 0.20f, lod, true, true);
        Matrix4x4 lie = SeabedMesh.Upright(new Vector3(-2.6f, 0.1f, 4.4f)) * Matrix4x4.CreateTranslation(-8.9f, 0.52f, 4.1f);
        m.Push(lie);
        m.With(KitMaterial.Planks);
        int staves = lod switch { 0 => 12, 1 => 8, _ => 5 };
        m.Turned([new(0, 0), new(0.62f, 0.05f), new(0.95f, 0.90f)], staves, (r, c) => Hue.Shade(Wood(m, new Vector3(c, r, 0)), c % 2 == 0 ? 0.85f : 1), startPoint: true);
        m.Turned([new(0, 0.06f), new(0.58f, 0.10f), new(0.90f, 0.90f)], staves, (r, _) => Hue.Shade(Wood(m, new Vector3(0, r, 0)), r == 2 ? 0.9f : 0.5f), startPoint: true, inside: true);
        m.With(KitMaterial.Timber);
        m.Turned([new(0.90f, 0.86f), new(1.03f, 0.86f), new(1.03f, 0.98f), new(0.90f, 0.98f), new(0.90f, 0.86f)], staves, (_, _) => Wood(m, new Vector3(0, 1, 0)));
        m.Pop();
        if (lod < 2)
        {
            Line(m, [new(-9.6f, 0.36f, 5.4f), new(-8.4f, 0.05f, 6.6f), new(-6.4f, 0.03f, 5.8f), new(-5.2f, 0.04f, 7.0f), new(-3.4f, 0.03f, 6.4f)], lod);
            Line(m, [new(-7.2f, 0.62f, 1.2f), new(-6.0f, 0.10f, 2.0f), new(-5.6f, 0.03f, 3.6f), new(-4.3f, 0.03f, 3.4f)], lod);
            Anchor(m, Matrix4x4.CreateRotationZ(0.5f) * Matrix4x4.CreateRotationX(0.2f) * Matrix4x4.CreateTranslation(6.2f, 0.30f, 7.4f), lod);
        }
        for (int i = 0; i < (lod == 0 ? 5 : lod == 1 ? 3 : 0); i++)
        {
            float a = i * 2.4f;
            Cask(m, new Vector3(1.0f + 2.3f * MathF.Sin(a), 0.24f, 0.9f + 1.4f * MathF.Cos(a)), 1.5f, a * 1.3f, i % 3 == 2, lod);
        }
        Strewn(m, ref rng, lod switch { 0 => 18, 1 => 7, _ => 2 }, new Vector3(0, 0, 0.8f), 5.5f, 4.5f);
        Overgrow(m, aft, lod,
        [
            new(Growth.SeaFan, 1, -0.30f, 0.99f, 1, 1.0f), new(Growth.RedWeed, 0, -0.45f, 0.99f, -1, 1.5f), new(Growth.TubeSponge, 1, -0.12f, 0.45f, -1, 1.0f),
            new(Growth.Bladderwrack, 0, -0.90f, 0.99f, 1, 1.3f), new(Growth.Anemone, 0, -0.55f, 0.35f, -1, 1.4f)
        ], [new(Growth.SeaFan, 0, 4.0f, -4.2f, 1.1f)]);
        Overgrow(m, fore, lod,
        [
            new(Growth.SoftCoral, 1, 0.55f, 0.99f, 1, 1.1f), new(Growth.SeaFan, 3, 0.80f, 0.60f, 1, 1.0f), new(Growth.TubeSponge, 0, 0.36f, 0.50f, 1, 1.0f), new(Growth.RedWeed, 1, 0.86f, 0.99f, 1, 1.4f), new(Growth.BrainCoral, 1, 0.58f, 0.40f, 1, 0.8f)
        ], [new(Growth.Bladderwrack, 1, -1.8f, 3.6f, 1.2f)]);
    }

    private static readonly HullForm BoatForm = new()
    {
        HalfBeam = 1.15f,
        KeelLine = u => 0.10f * u * u * u * u,
        SheerLine = u => 0.95f + 0.45f * MathF.Pow(MathF.Abs(u), 2.2f),
        Stern = y => -2.9f - y * 0.22f,
        Bow = y => 2.9f + y * 0.45f,
        Section = [new(0, 0.05f), new(0.16f, 0.52f), new(0.40f, 0.84f), new(0.7f, 0.97f), new(1, 1)],
        Plan = (u, h) => MathF.Pow(MathF.Max(0, 1 - MathF.Pow(MathF.Abs(u), float.Lerp(2, 2.8f, h))), 0.8f)
    };

    /// <summary>A fishing boat with a plank stove in, and all she had aboard.</summary>
    private static void Boat(SeabedMesh m, ref MoverRng rng, int lod)
    {
        Matrix4x4 turn = Matrix4x4.CreateRotationZ(-0.42f) * Matrix4x4.CreateRotationX(0.07f);
        var hulk = new Hulk(m, BoatForm, Hulk.Settle(BoatForm, turn, 0.32f, default), 6, 113, lod)
        {
            Holes = [new(-1, 0.20f, 0.50f, 0.24f, 0.30f), new(1, -0.55f, 0.95f, 0.18f, 0.28f)], Clinker = true, Thick = 0.028f, Loose = 0.05f
        };
        hulk.Planks();
        hulk.Backbone(0.065f);
        if (lod < 2) hulk.Ribs(0.55f, 0.030f, 0.8f);
        hulk.Along(1, -0.96f, 0.97f, -1, 0.01f, 0.038f);
        hulk.Along(1, -0.30f, 0.97f, 1, 0.01f, 0.038f);
        m.Push(hulk.Place);
        m.With(KitMaterial.Planks);
        for (int i = 0; i < 3; i++)
        {
            float z = -1.7f + 1.6f * i, x = BoatForm.AtHeight(BoatForm.Station(z, 0.68f), 0.68f).X - 0.03f;
            m.Bar(new Vector3(x, 0.68f, z), new Vector3(i == 2 ? -x * 0.1f : -x, i == 2 ? 0.30f : 0.68f, z), new Vector3(0, 0, 0.13f), new Vector3(0, 0.02f, 0), Wood(m, new Vector3(0, 0.7f, z)));
        }
        for (int i = 0; i < (lod == 0 ? 4 : 0); i++) m.Bar(new Vector3(-0.42f + 0.28f * i, 0.13f, -1.9f + 0.1f * i), new Vector3(-0.42f + 0.28f * i, 0.13f, 1.5f - 0.3f * (i % 2)), new Vector3(0.12f, 0, 0), new Vector3(0, 0.012f, 0), Wood(m, new Vector3(i, 0, 0)));
        Spar(m, [new(0, 0.10f, 0.95f), new(0, 0.9f, 0.95f), new(0.02f, 1.7f, 0.90f)], 0.065f, 0.055f, lod, true);
        m.Pop();

        Spar(m, [new(2.3f, 0.07f, 1.9f), new(2.7f, 0.10f, 0.1f), new(3.2f, 0.02f, -2.2f)], 0.055f, 0.035f, lod, true);
        m.With(KitMaterial.Timber);
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            if (lod == 2) break;
            Vector3 a = new(s > 0 ? 1.5f : -1.7f, 0.05f, s * 1.6f), d = Vector3.Normalize(new Vector3(0.35f * s, 0, -1));
            m.Stem(a, a + d * 2.3f, 0.028f, 0.022f, Wood(m, a), Wood(m, a + d), lod == 0 ? 5 : 3);
            m.Bar(a + d * 0.05f, a - d * 0.65f, Vector3.Cross(d, Vector3.UnitY) * 0.075f, new Vector3(0, 0.012f, 0), Wood(m, a));
        }
        if (lod < 2)
        {
            Line(m, [new(0.2f, 0.95f, 3.1f), new(0.9f, 0.25f, 3.7f), new(1.5f, 0.02f, 4.2f), new(2.4f, 0.02f, 3.8f), new(2.9f, 0.03f, 3.0f)], lod, 0.022f);
            // The stone she lay to.
            m.With(KitMaterial.Plaster);
            Func<Vector3, Vector3> stone = SeabedRocks.Stone(new Vector3(0.19f, 0.16f, 0.24f), 7, 12, 0.1f);
            m.Rock(lod == 0 ? 2 : 1, d => stone(d) + new Vector3(2.95f, 0.06f, 2.9f), (d, _) => Hue.Shade(Hue.Of(0.66f, 0.66f, 0.60f), 0.8f + 0.25f * d.Y), -0.6f);
            m.Push(new Vector3(1.45f, 0.05f, -0.8f), 0.4f);
            m.With(KitMaterial.Rope);
            // A fish trap of wickerwork.
            m.Turned([new(0.02f, 0.02f), new(0.30f, 0.03f), new(0.33f, 0.20f), new(0.20f, 0.44f), new(0.12f, 0.46f), new(0, 0.30f)], lod == 0 ? 10 : 6, (r, c) => Hue.Shade(Hue.Of(0.76f, 0.80f, 0.66f), r == 5 ? 0.4f : c % 2 == 0 ? 0.86f : 1), endPoint: true);
            m.Pop();
            Cask(m, new Vector3(-1.75f, 0.15f, -0.5f), 1.5f, 0.6f, true, lod, 0.62f);
        }
        Strewn(m, ref rng, lod switch { 0 => 8, 1 => 4, _ => 0 }, new Vector3(-0.8f, 0, 0), 1.8f, 2.6f, 0.45f);
        Overgrow(m, hulk, lod,
        [
            new(Growth.RedWeed, 0, 0.55f, 0.99f, -1, 0.9f), new(Growth.Bladderwrack, 1, -0.40f, 0.99f, -1, 0.7f), new(Growth.Anemone, 1, -0.60f, 0.55f, -1, 0.7f), new(Growth.RedWeed, 2, -0.10f, 0.40f, -1, 0.8f), new(Growth.Anemone, 0, 0.80f, 0.60f, -1, 0.6f)
        ], [new(Growth.Seagrass, 0, -1.7f, 1.6f, 0.9f), new(Growth.Seagrass, 2, 1.6f, -2.2f, 0.9f), new(Growth.Mussels, 1, -1.35f, -2.2f, 0.9f), new(Growth.SoftCoral, 3, 1.9f, 2.6f, 0.6f)]);
    }

    // ---- fittings ----

    private static readonly uint Rust = Hue.Of(0.92f, 0.56f, 0.38f);

    private static uint Wood(SeabedMesh m, Vector3 local) => Hulk.Aged(m.ToModel(local), new Vector3(0, 0.3f, 0), Hulk.Pale);

    /// <summary>A mast or a yard, whose broken ends are all splinters.</summary>
    private static void Spar(SeabedMesh m, Vector3[] through, float ra, float rb, int lod, bool brokenEnd, bool brokenStart = false)
    {
        m.With(KitMaterial.Timber);
        Vector3[] path = Growing.Curve(through, lod switch { 0 => 4, 1 => 2, _ => 1 });
        int n = path.Length, sides = lod switch { 0 => 8, 1 => 5, _ => 3 };
        Vector3 fore = Vector3.Normalize(path[^1] - path[^2]), aft = Vector3.Normalize(path[0] - path[1]);
        // A low cone closes either end, and round it the splinters stand.
        Vector3[] whole = [path[0] + aft * ra * (brokenStart ? 0.6f : 0.15f), .. path, path[^1] + fore * rb * (brokenEnd ? 0.6f : 0.15f)];
        m.Stem(whole, k => ra + (rb - ra) * Math.Clamp((k - 1) / (n - 1f), 0, 1), k => Wood(m, whole[k]), sides, startPoint: true);
        if (lod > 0) return;
        if (brokenEnd) Splinters(path[^1], fore, rb);
        if (brokenStart) Splinters(path[0], aft, ra);

        void Splinters(Vector3 p, Vector3 d, float r)
        {
            uint fresh = Hue.Shade(Wood(m, p), 1.1f);
            Vector3 x = Vector3.Normalize(Vector3.Cross(MathF.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, d)), y = Vector3.Cross(d, x);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + 0.3f, l = r * (0.9f + 2.6f * Growing.Noise(new Vector3(i * 1.9f, p.X, p.Z), 3));
                Vector3 q = p + (x * MathF.Cos(a) + y * MathF.Sin(a)) * r * 0.58f - d * r * 0.4f;
                m.Stem(q, q + d * (l + r * 0.4f), r * 0.36f, 0, fresh, Hue.Shade(fresh, 1.2f), 3);
            }
        }
    }

    private static void Line(SeabedMesh m, Vector3[] through, int lod, float thick = 0.032f)
    {
        m.With(KitMaterial.Rope);
        Vector3[] path = Growing.Curve(through, lod == 0 ? 15 : 5);
        m.Stem(path, _ => thick * (lod == 0 ? 1 : 1.4f), k => Hue.Mix(Hue.Of(0.72f, 0.80f, 0.66f), Hue.Of(0.50f, 0.66f, 0.46f), Growing.Noise(path[k] * 2, 5)), 3, startPoint: true);
    }

    private static void Anchor(SeabedMesh m, Matrix4x4 place, int lod)
    {
        m.Push(place);
        m.With(KitMaterial.Iron);
        int sides = lod == 0 ? 6 : 3;
        uint light = Hue.Of(1, 0.74f, 0.54f);
        m.Stem([new(0, 0, 0), new(0, 1.2f, 0), new(0, 2.5f, 0)], k => 0.085f - 0.015f * k, k => k == 1 ? light : Rust, sides, startPoint: true);
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            m.Stem([new(s * -0.06f, 0.01f, 0), new(s * 0.50f, 0.14f, 0), new(s * 0.88f, 0.58f, 0)], k => 0.08f - 0.02f * k, _ => Rust, sides, startPoint: true);
            m.Bar(new Vector3(s * 0.62f, 0.30f, 0), new Vector3(s * 0.90f, 0.66f, 0), new Vector3(0, 0, 0.17f), new Vector3(0.025f, -0.02f * s, 0), light, 0.2f);
        }
        if (lod == 0)
        {
            var ring = new Vector3[9];
            for (int i = 0; i < ring.Length; i++) ring[i] = new Vector3(0, 2.66f + 0.17f * MathF.Sin(MathF.Tau * i / 8), 0.17f * MathF.Cos(MathF.Tau * i / 8));
            m.Stem(ring, _ => 0.026f, _ => Rust, 4, Tip.Open);
        }
        m.With(KitMaterial.Timber);
        m.Bar(new Vector3(0, 2.25f, -0.95f), new Vector3(0, 2.25f, 0.95f), new Vector3(0.09f, 0, 0), new Vector3(0, 0.09f, 0), Wood(m, new Vector3(0, 2, 0)));
        m.Pop();
    }

    private static void Cask(SeabedMesh m, Vector3 at, float tip, float turn, bool open, int lod, float size = 1)
    {
        m.Push(Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(0, -0.45f * size, 0) * Matrix4x4.CreateRotationX(tip) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at));
        int sides = lod == 0 ? 10 : 6;
        uint oak = Wood(m, new Vector3(0, 0.45f, 0));
        m.With(KitMaterial.Planks);
        uint Stave(int r, int c) => Hue.Shade(oak, c % 2 == 0 ? 0.88f : 1.02f);
        if (lod == 0) m.Turned([new(0.255f, 0), new(0.32f, 0.27f), new(0.32f, 0.63f), new(0.255f, 0.90f)], sides, Stave);
        else m.Turned([new(0.27f, 0), new(0.33f, 0.45f), new(0.27f, 0.90f)], sides, Stave);
        m.Turned([new(0, 0.04f), new(0.255f, 0)], sides, (_, _) => Hue.Shade(oak, 0.8f), startPoint: true);
        if (open) m.Turned([new(0, 0.10f), new(0.29f, 0.40f), new(0.255f, 0.90f)], sides, (r, _) => Hue.Shade(oak, r == 2 ? 0.9f : 0.35f), startPoint: true, inside: true);
        else m.Turned([new(0.255f, 0.90f), new(0, 0.86f)], sides, (_, _) => Hue.Shade(oak, 0.8f), endPoint: true);
        if (lod == 0)
        {
            m.With(KitMaterial.Iron);
            foreach (float y in (ReadOnlySpan<float>)[0.10f, 0.73f])
                m.Turned([new(y < 0.5f ? 0.283f : 0.300f, y), new(y < 0.5f ? 0.300f : 0.283f, y + 0.07f)], sides, (_, _) => Rust);
        }
        m.Pop();
    }

    private static void Shield(SeabedMesh m, Vector3 at, Vector3 up, uint paint, int lod)
    {
        int sides = lod == 0 ? 12 : 7;
        paint = Hue.Mix(paint, Hue.Of(0.60f, 0.72f, 0.56f), 0.35f);
        uint bare = Hue.Of(0.84f, 0.88f, 0.80f);
        m.Push(at, up, 0.7f);
        m.With(KitMaterial.Planks);
        m.Turned([new(0, -0.012f), new(0.45f, -0.012f)], sides, (_, _) => Hue.Shade(bare, 0.7f), startPoint: true);
        m.Turned([new(0.45f, -0.012f), new(0.45f, 0.012f)], sides, (_, _) => Rust);
        m.Turned([new(0.45f, 0.012f), new(0, 0.030f)], sides, (r, c) => c * 4 / sides % 2 == 0 ? paint : bare, endPoint: true);
        m.With(KitMaterial.Iron);
        m.Turned([new(0.095f, 0.02f), new(0.075f, 0.075f), new(0, 0.10f)], lod == 0 ? 7 : 4, (_, _) => Rust, endPoint: true);
        m.Pop();
    }

    /// <summary>Planks and frames that the current has carried a little way.</summary>
    private static void Strewn(SeabedMesh m, ref MoverRng rng, int count, Vector3 middle, float x, float z, float size = 1)
    {
        for (int i = 0; i < count; i++)
        {
            float far = MathF.Sqrt((i + 0.5f) / count), a = i * 2.39996f + rng.Range(-0.3f, 0.3f), l = rng.Range(0.8f, 3.4f) * size, lift = rng.Range(-0.10f, 0.13f);
            Vector3 at = middle + new Vector3(MathF.Sin(a) * x * far * 1.15f, 0.05f * size, MathF.Cos(a) * z * far * 1.15f), d = Vector3.Normalize(Growing.Towards(rng.Range(0, 6.28f), lift));
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, d)), up = Vector3.Normalize(Vector3.Cross(d, side) + side * rng.Range(-0.25f, 0.25f));
            side = Vector3.Cross(up, d);
            uint tone = Hue.Shade(Hulk.Aged(at, up, Hulk.Pale), rng.Range(0.8f, 1.1f));
            if (i % 4 == 3)
            {
                // A frame, bent as it grew.
                m.With(KitMaterial.Timber);
                m.Stem([at - d * l * 0.40f, at - d * l * 0.39f, at + side * l * 0.10f, at + d * l * 0.37f + side * l * 0.03f, at + d * l * 0.38f + side * l * 0.03f], k => (0.080f - 0.008f * k) * size, _ => tone, 4, startPoint: true);
                continue;
            }
            m.With(KitMaterial.Planks);
            m.Bar(at - d * l / 2, at + d * l / 2, side * (rng.Range(0.11f, 0.20f) * size), up * (0.032f * size), tone, rng.Range(0.5f, 1));
        }
    }

    /// <summary>Something that has settled on the hull, by station, height and side.</summary>
    private readonly record struct Settler(Growth What, int Which, float U, float H, float Side, float Scale);

    /// <summary>Something that grows beside it.</summary>
    private readonly record struct Neighbour(Growth What, int Which, float X, float Z, float Scale);

    private static void Overgrow(SeabedMesh m, Hulk hulk, int lod, Settler[] settlers, Neighbour[] neighbours)
    {
        if (lod == 2) return;
        bool still = m.Still;
        m.Still = true;
        for (int i = 0; i < settlers.Length; i++)
        {
            if (lod == 1 && i % 2 == 1) continue;
            Settler s = settlers[i];
            // It needs wood to sit on, so it slides down to where there is some.
            float h = s.H;
            while (h > 0.1f && hulk.Missing(s.U, h, s.Side)) h -= 0.05f;
            if (h <= 0.1f) continue;
            (Vector3 at, Vector3 out_) = hulk.Outside(s.U, h, s.Side);
            // At the sheer it sits on the edge and grows up from it.
            Vector3 up = s.H > 0.9f ? Vector3.UnitY + out_ * 0.35f : out_ * 0.8f + new Vector3(0, 0.6f, 0);
            // Its foot stays inside the planks, or one would see it from within the ship.
            m.Push(at + Vector3.Normalize(up) * (s.H > 0.9f ? -0.02f : 0.13f * s.Scale - hulk.Thick * 0.8f), up, s.What == Growth.SeaFan ? 0.2f : s.U * 9, s.Scale);
            Seabed.Draw(m, s.What, s.Which, lod + 1, 0);
            m.Pop();
        }
        for (int i = 0; i < neighbours.Length; i++)
        {
            if (lod == 1 && i % 2 == 1) continue;
            Neighbour n = neighbours[i];
            m.Push(new Vector3(n.X, 0, n.Z), n.What == Growth.SeaFan ? 0.1f : n.X * 3, n.Scale);
            Seabed.Draw(m, n.What, n.Which, lod + 1, 0);
            m.Pop();
        }
        if (lod == 0) Crusts(m, hulk);
        m.Still = still;
    }

    /// <summary>Sponges and corals that lie flat on the wood, and weed that hangs from its edges.</summary>
    private static void Crusts(SeabedMesh m, Hulk hulk)
    {
        uint[] hues = [Hue.Of(0.94f, 0.58f, 0.62f), Hue.Of(0.96f, 0.74f, 0.38f), Hue.Of(0.72f, 0.54f, 0.78f), Hue.Of(0.94f, 0.90f, 0.80f), Hue.Of(0.92f, 0.48f, 0.30f)];
        var rng = new MoverRng(hues.Length, (int)(hulk.Size * 100));
        for (int i = 0; i < 20 * (hulk.To - hulk.From); i++)
        {
            float u = rng.Range(hulk.From, hulk.To) * 0.95f, h = rng.Range(0.15f, 0.97f), side = i % 2 == 0 ? 1 : -1, r = hulk.Size * rng.Range(0.05f, 0.11f), du = r * 0.14f / hulk.Size;
            if (hulk.Missing(u, h, side) || hulk.Missing(u - du, h, side) || hulk.Missing(u + du, h, side) || hulk.Missing(u, h - 0.08f, side)) continue;
            (Vector3 at, Vector3 out_) = hulk.Outside(u, h, side);
            if (at.Y < r) continue;
            m.Push(at, out_, i);
            if (i % 3 > 0)
            {
                uint c = hues[(int)(3 + u * 3 + side + 5) % hues.Length];
                m.With(KitMaterial.Coral, 2.5f);
                int own = i;
                m.Lump(1, d => new Vector3(d.X, d.Y * 0.15f, d.Z) * (r * (0.5f + 1.2f * Growing.Noise(d * 1.9f, own))), (d, _) => Hue.Shade(c, d.Y > 0.3f ? 1.05f : 0.8f), -0.2f);
            }
            m.Pop();
            if (i % 3 != 0) continue;
            m.With(KitMaterial.Weed, 2);
            uint weed = i % 2 == 0 ? Hue.Of(0.62f, 0.56f, 0.24f) : Hue.Of(0.44f, 0.60f, 0.28f);
            for (int k = 0; k < 3; k++)
            {
                float l = hulk.Size * rng.Range(0.16f, 0.36f);
                Vector3 a = at + out_ * 0.01f, b = a + out_ * l * 0.22f + new Vector3(rng.Range(-0.2f, 0.2f) * l, -l * 0.35f, l * (0.2f + 0.2f * k)), e = b + out_ * l * 0.05f + new Vector3(0, -l * 0.55f, l * 0.25f);
                Vector3 wide = Vector3.Normalize(Vector3.Cross(e - a, out_)) * l * 0.04f;
                m.Blade([a, b, e], [wide * 0.5f, wide, default], q => q == 0 ? Hue.Shade(weed, 0.7f) : weed);
            }
        }
    }
}
