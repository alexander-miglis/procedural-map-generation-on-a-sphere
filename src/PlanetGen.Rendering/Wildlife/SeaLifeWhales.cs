using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Whales and dolphins: built like the fish, but their tails lie level and beat up and down.</summary>
internal static class SeaLifeWhales
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.Dolphin => Dolphin(),
        Species.Porpoise => Porpoise(),
        Species.Orca => Orca(who),
        Species.HumpbackWhale => Humpback(),
        Species.SpermWhale => SpermWhale(who),
        Species.BlueWhale => BlueWhale(),
        Species.Narwhal => Narwhal(who),
        Species.Beluga => Beluga(who),
        _ => null
    };

    /// <summary>A back fin that is bent like a sickle.</summary>
    private static Line Bent(double high) =>
        new(0, 0.10 * high, 0.2, 0.40 * high, 0.4, 0.78 * high, 0.5, 0.94 * high, 0.6, high, 0.7, 0.62 * high, 0.8, 0.34 * high, 0.9, 0.17 * high, 1, 0.08 * high);

    private static void Blowhole(Flesh m, Hull hull, float s, float size, float aside = 0)
    {
        if (m.Lod > 0) return;
        m.Begin(KitMaterial.Skin);
        Vector3 at = hull.At(s, 1e-4f + aside), n = Vector3.Normalize(hull.Normal(s, 0.99f, 1) * new Vector3(0, 1, 1));
        m.Patch(at + n * (0.0012f * hull.Length), n, Vector3.UnitZ, size * hull.Length, size * 0.55f * hull.Length, 6);
        m.Paint(Hex(0x101012));
    }

    /// <summary>The folds of a throat that can swell: from the chin to the navel.</summary>
    private static void Folds(Flesh m, Hull hull, int count, float from, float to, float top, uint ink)
    {
        if (m.Lod > 0) return;
        for (int i = 0; i < count; i++)
        {
            float h = top + (-0.985f - top) * i / (count - 1f);
            // The upper ones begin at the corner of the mouth, the lower ones at the chin.
            float begin = from + 0.13f * (1 - i / (count - 1f)) * (1 - i / (count - 1f));
            Inlay.Stripe(m, hull, new Line(from, h - 0.10 * (1 - i / (count - 1.0)), 0.3, h, to, h - 0.05), begin, to - 0.05f * MathF.Abs(MathF.Sin(i * 2.1f)),
                         new Line(0, 0.0004, 0.1, 0.0012, 0.8, 0.0012, 1, 0.0003), Hex(ink), 9, 0.0008f);
        }
    }

    private static Fish Dolphin() => new()
    {
        Length = 2.3, Whale = true, Fleshy = true, Scales = 0,
        Top = new(0, 0.002, 0.012, 0.007, 0.055, 0.012, 0.064, 0.018, 0.08, 0.037, 0.11, 0.053, 0.18, 0.072, 0.3, 0.088, 0.42, 0.090, 0.55, 0.075, 0.68, 0.052, 0.8, 0.033, 0.88, 0.021, 0.94, 0.012),
        Bottom = new(0, -0.007, 0.012, -0.012, 0.055, -0.019, 0.08, -0.030, 0.14, -0.053, 0.22, -0.071, 0.34, -0.083, 0.46, -0.080, 0.6, -0.060, 0.72, -0.041, 0.84, -0.025, 0.94, -0.012),
        Wide = new(0, 0.005, 0.012, 0.010, 0.055, 0.015, 0.07, 0.024, 0.1, 0.041, 0.16, 0.057, 0.26, 0.072, 0.38, 0.075, 0.5, 0.064, 0.64, 0.041, 0.78, 0.022, 0.88, 0.011, 0.93, 0.007, 0.95, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.925, Rows = 28, Sides = 18,
        Back = 0x2E3A48, Flank = 0x7E8C98, Belly = 0xE9E9E4, BackTo = 0.50, Blend = 0.18, BellyFrom = -0.42,
        Fins = 0x2C3642, FinTips = 0x262F3A, Iris = 0x1C1612, Pupil = 0.7,
        Eye = (0.104, -0.10, 0.0052), Mouth = (0.094, -0.0135, 0.0011), Gill = 0,
        Median = [new(0.415, 0.525, Bent(0.098)) { Lean = 0.62, Columns = 11, Rows = 5, Thick = 0.008 }],
        Pectoral = new(0.215, -0.55, 0.135, 0.052) { Out = 48, Droop = 32, Level = 84, Shape = Paddle.Sickle, Sweep = 0.6, Row = 7, Thick = 0.007, Columns = 7, Rows = 6, Blunt = 0 },
        Caudal = new(0.115, 0.024) { Flare = 0.72, Bay = 0.45, Round = 0.004, Columns = 15, Thick = 0.006 },
        Swing = 0.075, Head = 0.16, Bends = 0.22, Waves = 0.62, Reach = 0.85,
        Marks = (m, _) =>
        {
            // The hourglass: a dark cape that comes down in a V under the fin, ochre ahead of it, grey behind it, and white below.
            float Cape(float s) => 0.62f - 0.62f * MathF.Exp(-MathF.Abs(s - 0.47f) / 0.105f) + 0.7f * Smooth(0.80f, 0.72f, s) * Smooth(0.58f, 0.66f, s);
            float Low(float s) => -0.50f + 0.30f * MathF.Exp(-MathF.Abs(s - 0.47f) / 0.09f) - 0.55f * Smooth(0.60f, 0.78f, s) + 0.34f * Smooth(0.20f, 0.08f, s);
            m.Paint((p, _) => Hex(p.S < 0.47f ? 0xBBA478u : 0x8D979Eu));
            m.Patch(p => p.H - Cape(p.S), Hex(0x2B3644));
            m.Patch(p => Low(p.S) - p.H, Hex(0xEDEDE8));
            if (m.Lod > 0) return;
            // Black lips, a mask from the eye to the brow, and a line down to the flipper.
            m.Paint(Hex(0x2B3340), p => p.S < 0.058f && p.H > -0.1f);
            float Mask(Spot p) => 0.013f - MathF.Abs(p.H + 0.08f) * 0.045f - 0.25f * MathF.Max(0, MathF.Abs(p.S - 0.098f) - 0.022f);
            m.Patch(Mask, Hex(0x222A34), p => p.S is > 0.05f and < 0.15f);
        },
        More = (m, hull, _) => Blowhole(m, hull, 0.112f, 0.007f)
    };

    private static Fish Porpoise() => new()
    {
        Length = 1.6, Whale = true, Fleshy = true, Scales = 0,
        Top = new(0, 0.006, 0.012, 0.028, 0.04, 0.054, 0.09, 0.078, 0.18, 0.100, 0.32, 0.112, 0.46, 0.104, 0.6, 0.078, 0.74, 0.048, 0.86, 0.025, 0.94, 0.013),
        Bottom = new(0, -0.012, 0.012, -0.030, 0.04, -0.050, 0.09, -0.074, 0.18, -0.098, 0.32, -0.110, 0.46, -0.100, 0.6, -0.072, 0.74, -0.042, 0.86, -0.022, 0.94, -0.012),
        Wide = new(0, 0.010, 0.012, 0.028, 0.04, 0.050, 0.09, 0.070, 0.18, 0.088, 0.32, 0.096, 0.46, 0.082, 0.6, 0.056, 0.74, 0.031, 0.86, 0.014, 0.93, 0.008, 0.95, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.925, Rows = 22, Sides = 16,
        Back = 0x353A42, Flank = 0x7A828A, Belly = 0xE9E9E6, BackTo = 0.22, Blend = 0.28, BellyFrom = -0.34,
        Fins = 0x343A42, FinTips = 0x2C3138, Iris = 0x1C1612, Pupil = 0.7,
        Eye = (0.082, -0.02, 0.0065), Mouth = (0.066, 0.004, 0.0013), Gill = 0,
        // Low, and straight behind.
        Median = [new(0.45, 0.60, new(0, 0.006, 0.3, 0.032, 0.6, 0.066, 0.72, 0.072, 0.82, 0.052, 1, 0.010)) { Lean = 0.5, Columns = 9, Rows = 4, Thick = 0.008 }],
        Pectoral = new(0.225, -0.60, 0.125, 0.058) { Out = 45, Droop = 34, Level = 84, Shape = Paddle.Leaf, Sweep = 0.4, Row = 7, Thick = 0.008, Columns = 6, Rows = 5 },
        Caudal = new(0.125, 0.022) { Flare = 0.72, Bay = 0.45, Round = 0.004, Columns = 13, Thick = 0.006 },
        Swing = 0.08, Head = 0.16, Bends = 0.22, Waves = 0.62, Reach = 0.85,
        Marks = (m, hull) =>
        {
            if (m.Lod > 0) return;
            m.Band(p => p.H + 0.50f + 0.25f * Smooth(0.21f, 0.07f, p.S), -0.026f, 0.026f, Hex(0x5C636B), p => p.S is > 0.075f and < 0.215f);
        },
        More = (m, hull, _) => Blowhole(m, hull, 0.085f, 0.009f)
    };

    private static Fish Orca(int who)
    {
        // A bull's fin stands as tall as a man, a cow's is half that and bent.
        bool bull = who == 1;
        return new Fish
        {
            Length = bull ? 7.4 : 6.2, Whale = true, Fleshy = true, Scales = 0,
            Top = new(0, 0.004, 0.01, 0.020, 0.04, 0.038, 0.09, 0.060, 0.16, 0.082, 0.28, 0.101, 0.42, 0.103, 0.56, 0.087, 0.7, 0.058, 0.82, 0.034, 0.9, 0.020, 0.95, 0.012),
            Bottom = new(0, -0.012, 0.01, -0.026, 0.04, -0.043, 0.09, -0.062, 0.16, -0.080, 0.28, -0.098, 0.42, -0.095, 0.56, -0.076, 0.7, -0.049, 0.82, -0.028, 0.9, -0.017, 0.95, -0.011),
            Wide = new(0, 0.012, 0.01, 0.028, 0.04, 0.047, 0.09, 0.063, 0.16, 0.079, 0.28, 0.092, 0.42, 0.089, 0.56, 0.069, 0.7, 0.043, 0.82, 0.023, 0.9, 0.013, 0.94, 0.008, 0.96, 0),
            Ridge = 0.92, Keel = 0.92, Stock = 0.935, Rows = 30, Sides = 20,
            Back = 0x15171B, Flank = 0x1A1C21, Belly = 0x202329, Blend = 0.5,
            Fins = 0x15171B, FinTips = 0x111317, Iris = 0x241C16, Pupil = 0.7,
            Eye = (0.092, -0.12, 0.0042), Mouth = (0.088, -0.022, 0.0012), Gill = 0,
            Median =
            [
                bull ? new(0.395, 0.515, new(0, 0.020, 0.2, 0.120, 0.42, 0.205, 0.58, 0.235, 0.72, 0.170, 0.88, 0.060, 1, 0.012)) { Lean = 0.30, Columns = 11, Rows = 6, Thick = 0.009 }
                     : new(0.405, 0.515, Bent(0.118)) { Lean = 0.55, Columns = 11, Rows = 5, Thick = 0.008 }
            ],
            Pectoral = new(0.215, -0.55, bull ? 0.185 : 0.150, bull ? 0.098 : 0.080) { Out = 52, Droop = 30, Level = 84, Shape = new(0, 0.5, 0.3, 0.9, 0.6, 1, 0.85, 0.94, 1, 0.78), Sweep = 0.12, Blunt = 0.42, Row = 7, Thick = 0.011, Columns = 7, Rows = 6 },
            Caudal = new(0.130, 0.030) { Flare = 0.72, Bay = 0.5, Round = 0.004, Columns = 15, Thick = 0.007 },
            Swing = 0.07, Head = 0.14, Bends = 0.25, Waves = 0.6, Reach = 0.9,
            Marks = (m, _) =>
            {
                var white = Hex(0xF2F2EE);
                // White from the chin to the vent, waisted at the flippers, with a flame up either flank.
                float Edge(float s) => -0.32f - 0.34f * Smooth(0.11f, 0.21f, s) + 0.08f * Smooth(0.30f, 0.45f, s)
                                       + 0.72f * Smooth(0.50f, 0.68f, s) * Smooth(0.755f, 0.69f, s) - 0.75f * Smooth(0.71f, 0.80f, s);
                m.Patch(p => Edge(p.S) - p.H, white);
                // A grey saddle behind the fin.
                m.Patch(p => MathF.Min(p.H - 0.60f - 3.4f * MathF.Max(0, p.S - 0.55f), 6 * (p.S - 0.505f) + 0.5f * (p.H - 0.8f)), Hex(0x6C737B), p => p.S < 0.75f);
            },
            More = (m, hull, _) =>
            {
                // The patch behind the eye, tilted.
                Inlay.Oval(m, hull, 0.135f, 0.28f, 0.038f, 0.19f, 1.6f, Hex(0xF2F2EE));
                Blowhole(m, hull, 0.098f, 0.006f);
            }
        };
    }

    private static Fish Humpback() => new()
    {
        Length = 13.5, Whale = true, Fleshy = true, Scales = 0, Grain = 0.4,
        Top = new(0, 0.006, 0.012, 0.014, 0.05, 0.023, 0.11, 0.033, 0.17, 0.047, 0.26, 0.066, 0.38, 0.076, 0.5, 0.070, 0.62, 0.056, 0.74, 0.038, 0.85, 0.022, 0.94, 0.011),
        Bottom = new(0, -0.012, 0.012, -0.030, 0.05, -0.054, 0.12, -0.080, 0.22, -0.098, 0.34, -0.098, 0.46, -0.085, 0.6, -0.060, 0.74, -0.036, 0.86, -0.019, 0.94, -0.010),
        Wide = new(0, 0.010, 0.012, 0.024, 0.05, 0.040, 0.11, 0.054, 0.18, 0.068, 0.28, 0.081, 0.38, 0.082, 0.5, 0.069, 0.62, 0.051, 0.76, 0.030, 0.87, 0.016, 0.935, 0.009, 0.955, 0),
        Ridge = 0.95, Keel = 0.9, Waist = 0.55, Stock = 0.93, Rows = 30, Sides = 20,
        Back = 0x383E46, Flank = 0x474E57, Belly = 0xA0A4A6, BackTo = 0.1, BellyFrom = -0.72, Blend = 0.3,
        Fins = 0x2E333A, FinTips = 0x2A2F36, Iris = 0x1C1816, Pupil = 0.7,
        Eye = (0.195, -0.22, 0.0030), Mouth = (0, 0, 0), Gill = 0,
        // The hump that it is named for.
        Median = [new(0.585, 0.70, new(0, 0.004, 0.25, 0.013, 0.45, 0.026, 0.6, 0.028, 0.72, 0.014, 1, 0.003)) { Lean = 0.7, Columns = 10, Thick = 0.009 }],
        // As long as a third of the whale, knobbly in front, and white.
        Pectoral = new(0.255, -0.42, 0.30, 0.070)
        {
            Out = 60, Droop = 26, Level = 84, Shape = new(0, 0.62, 0.10, 0.90, 0.20, 0.86, 0.30, 1, 0.40, 0.90, 0.52, 0.94, 0.62, 0.80, 0.74, 0.80, 0.86, 0.56, 1, 0.12),
            Sweep = 0.75, Row = 11, Thick = 0.010, Columns = 6, Rows = 12, Blunt = 0, Root = 0x9EA2A2, Tip = 0xDCDCD6
        },
        Caudal = new(0.155, 0.035) { Flare = 0.70, Bay = 0.45, Round = 0.004, Columns = 17, Thick = 0.006 },
        Swing = 0.07, Head = 0.12, Bends = 0.28, Waves = 0.58, Reach = 0.95,
        Marks = (m, hull) =>
        {
            m.Paint((p, c) => Dim(c, 1.12f - 0.28f * Noise(p.P * 0.8f)));
            Gape(m, hull, 0.0f, 0.205f, -0.036f, 0.0016f);
        },
        More = (m, hull, _) =>
        {
            Folds(m, hull, 10, 0.02f, 0.52f, -0.36f, 0x23272C);
            Blowhole(m, hull, 0.165f, 0.0045f);
            if (m.Lod > 0) return;
            // Knobs on the jaws, each with a hair in it, and barnacles on the chin.
            m.Begin(KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int i = 0; i < 13; i++)
                {
                    float s = 0.018f + 0.0115f * i, h = i % 2 == 0 ? 0.62f : 0.18f;
                    Vector3 n = hull.Normal(s, h, side), at = hull.On(s, h, side);
                    m.Spike(at - n * 0.03f, at + n * 0.075f, 0.075f, 5);
                }
            for (int i = 0; i < 5; i++)
            {
                Vector3 at = hull.At(0.03f + 0.022f * i, 1e-3f);
                m.Spike(at - Vector3.UnitY * 0.03f, at + Vector3.UnitY * 0.07f, 0.075f, 5);
            }
            m.Paint(Hex(0x4A5058));
            Inlay.Spots(m, hull, 60, 0.0030f, Hex(0xB9B7AC), (s, h) => h < -0.45f && s is > 0.02f and < 0.12f || h is > -0.8f and < -0.2f && s is > 0.8f and < 0.9f ? 1 : 0, 3, 6, 0.4f, off: 0.0007f);
        }
    };

    /// <summary>The line of a great mouth, that dips at its corner.</summary>
    private static void Gape(Flesh m, Hull hull, float from, float corner, float drop, float half, uint ink = 0x14161A)
    {
        if (m.Lod > 0) return;
        float front = hull.Middle(0);
        float Off(Spot p)
        {
            float t = Math.Clamp((p.S - from) / (corner - from), 0, 1.2f);
            return p.P.Y / hull.Length - front - drop * MathF.Pow(t, 3.2f);
        }
        bool Near(Spot p) => p.S < corner * 1.04f && MathF.Abs(Off(p)) < 0.03f;
        m.Cut(Off, -half, Near);
        m.Cut(Off, half, Near);
        m.Paint(Hex(ink), p => p.S < corner && MathF.Abs(Off(p)) < half);
    }

    private static Fish SpermWhale(int who) => new()
    {
        Length = who == 1 ? 16.5 : 11.5, Whale = true, Fleshy = true, Scales = 0, Grain = 0.35,
        // A third of it is head, and the head is a block.
        Top = new(0, 0.050, 0.006, 0.066, 0.03, 0.078, 0.1, 0.084, 0.22, 0.087, 0.33, 0.085, 0.44, 0.081, 0.56, 0.072, 0.68, 0.054, 0.8, 0.034, 0.9, 0.019, 0.95, 0.011),
        Bottom = new(0, -0.012, 0.006, -0.030, 0.03, -0.042, 0.1, -0.048, 0.2, -0.056, 0.28, -0.074, 0.36, -0.088, 0.48, -0.088, 0.6, -0.070, 0.72, -0.047, 0.84, -0.026, 0.95, -0.011),
        Wide = new(0, 0.026, 0.006, 0.042, 0.03, 0.053, 0.1, 0.060, 0.22, 0.066, 0.33, 0.074, 0.46, 0.074, 0.58, 0.058, 0.72, 0.037, 0.84, 0.021, 0.93, 0.010, 0.955, 0),
        Ridge = 0.72, Keel = 0.80, Stock = 0.93, Rows = 28, Sides = 20,
        Back = 0x47423F, Flank = 0x534D49, Belly = 0x6A635E, Blend = 0.5,
        Fins = 0x453F3C, FinTips = 0x3C3734, Iris = 0x1C1816, Pupil = 0.7,
        Eye = (0.262, -0.42, 0.0030), Mouth = (0, 0, 0), Gill = 0,
        Median =
        [
            new(0.60, 0.70, new(0, 0.004, 0.4, 0.022, 0.65, 0.024, 1, 0.004)) { Lean = 0.6, Columns = 7, Thick = 0.012 },
            // Knuckles along the ridge of the tail.
            new(0.71, 0.75, new(0, 0.002, 0.5, 0.009, 1, 0.002)) { Lean = 0.6, Columns = 4, Rows = 2, Thick = 0.009 },
            new(0.765, 0.80, new(0, 0.002, 0.5, 0.007, 1, 0.002)) { Lean = 0.6, Columns = 4, Rows = 2, Thick = 0.008 },
            new(0.815, 0.845, new(0, 0.002, 0.5, 0.005, 1, 0.002)) { Lean = 0.6, Columns = 4, Rows = 2, Thick = 0.007 }
        ],
        Pectoral = new(0.325, -0.62, 0.085, 0.062) { Out = 46, Droop = 30, Level = 84, Shape = Paddle.Leaf, Sweep = 0.2, Row = 6, Thick = 0.009, Columns = 7, Rows = 5 },
        Caudal = new(0.145, 0.020) { Flare = 0.80, Bay = 0.35, Round = 0.002, Columns = 15, Thick = 0.007 },
        Swing = 0.065, Head = 0.10, Bends = 0.34, Waves = 0.55, Reach = 0.85,
        Marks = (m, _) => m.Paint((p, c) => Dim(c, 1.18f - 0.36f * Noise(new Vector3(p.P.X * 0.9f, p.P.Y * 0.9f, p.P.Z * 2.2f)))),
        More = (m, hull, _) =>
        {
            float l = hull.Length;
            // The jaw: a rod under the block, with pale lips and a row of pegs.
            m.Begin(KitMaterial.Skin);
            int n = SeaLifeFish.Fewer(m.Lod, 9, 5, 3), sides = SeaLifeFish.Fewer(m.Lod, 8, 5, 4);
            var path = new Vector3[n];
            var radius = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), s = 0.045f + 0.245f * t;
                path[i] = new Vector3(0, hull.Bottom[s] - 0.0085f + 0.012f * t * t * t + (i == n - 1 ? 0.018f : 0), hull.Centre - s) * l;
                radius[i] = (0.0055f + 0.012f * MathF.Pow(t, 1.6f)) * l * (i == 0 ? 0.3f : 1);
            }
            m.Tube(path, radius, sides, Vector3.UnitX, 0.8f, 0.3f);
            m.Paint(Hex(0x57504B));
            m.Paint((p, c) => Mix(c, Hex(0xC9C2B8), Smooth(0.62f, 0.2f, p.S)), p => p.S < 0.7f);
            // The nostril is at the front, on the left.
            Blowhole(m, hull, 0.022f, 0.0055f, 0.12f);
            if (m.Lod > 0) return;
            m.Begin(KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int i = 0; i < 9; i++)
                {
                    float s = 0.055f + 0.017f * i;
                    Vector3 root = new Vector3(side * (0.004f + 0.025f * MathF.Max(0, s - 0.05f)), hull.Bottom[s] - 0.007f, hull.Centre - s) * l;
                    m.Spike(root, root + new Vector3(side * 0.02f, 0.115f, 0), 0.035f, 4);
                }
            m.Paint(Hex(0xE4DCC8));
            // Scars of old fights with squid.
            Inlay.Spots(m, hull, 70, 0.0046f, Hex(0x7E7670), (s, h) => s < 0.26f && h > -0.6f ? 1 : 0, 5, 6, 0.6f);
        }
    };

    private static Fish BlueWhale() => new()
    {
        Length = 25, Whale = true, Fleshy = true, Scales = 0, Grain = 0.3,
        Top = new(0, 0.002, 0.008, 0.008, 0.04, 0.014, 0.1, 0.022, 0.16, 0.031, 0.26, 0.042, 0.4, 0.048, 0.54, 0.045, 0.68, 0.035, 0.8, 0.023, 0.9, 0.012, 0.95, 0.007),
        Bottom = new(0, -0.006, 0.008, -0.017, 0.04, -0.034, 0.1, -0.050, 0.2, -0.062, 0.32, -0.064, 0.44, -0.057, 0.58, -0.044, 0.72, -0.028, 0.84, -0.016, 0.95, -0.007),
        // From above its head is as broad and flat as a boat.
        Wide = new(0, 0.012, 0.008, 0.024, 0.04, 0.038, 0.1, 0.047, 0.2, 0.053, 0.32, 0.056, 0.44, 0.052, 0.58, 0.041, 0.72, 0.026, 0.84, 0.014, 0.93, 0.007, 0.955, 0),
        Ridge = 0.95, Keel = 0.9, Waist = 0.58, Stock = 0.93, Rows = 32, Sides = 20,
        Back = 0x4E6678, Flank = 0x5F788A, Belly = 0x8496A2, BellyFrom = -0.7, Blend = 0.45,
        Fins = 0x4C6476, FinTips = 0x5A7284, Iris = 0x1C1816, Pupil = 0.7,
        Eye = (0.180, -0.18, 0.0020), Mouth = (0, 0, 0), Gill = 0,
        Median = [new(0.735, 0.775, Bent(0.013)) { Lean = 0.9, Columns = 7, Thick = 0.003 }],
        Pectoral = new(0.245, -0.55, 0.120, 0.034) { Out = 46, Droop = 26, Level = 84, Shape = Paddle.Sickle, Sweep = 0.6, Row = 7, Thick = 0.005, Columns = 6, Rows = 7, Blunt = 0, Tip = 0x7E929E },
        Caudal = new(0.115, 0.022) { Flare = 0.72, Bay = 0.45, Round = 0.002, Columns = 15, Thick = 0.004 },
        Swing = 0.06, Head = 0.10, Bends = 0.30, Waves = 0.58, Reach = 0.95,
        Marks = (m, hull) =>
        {
            // Clouded with paler grey, like light on water.
            m.Paint((p, c) => Mix(Dim(c, 0.86f), Hex(0x9DB0BC), 0.60f * Smooth(0.42f, 0.80f, 0.6f * Noise(p.P * 0.75f) + 0.4f * Noise(p.P * 1.9f)) * Smooth(0.12f, 0.24f, p.S)));
            Gape(m, hull, 0, 0.190f, -0.026f, 0.0010f);
        },
        More = (m, hull, _) =>
        {
            Folds(m, hull, 13, 0.02f, 0.56f, -0.30f, 0x3E5262);
            Inlay.Spots(m, hull, 300, 0.0027f, Hex(0x8FA4B2), (s, h) => h > -0.5f && s is > 0.22f and < 0.88f ? 1 : 0, 2, 6, 0.9f, off: 0.0007f);
            Blowhole(m, hull, 0.150f, 0.0034f);
            // The ridge from the tip of the snout to the nostrils.
            if (m.Lod > 0) return;
            m.Begin(KitMaterial.Skin);
            m.Leaf(9, 2, (s, h) => new Vector3(0, hull.Top[0.008f + 0.138f * s] + 0.0032f * h * MathF.Sin(MathF.PI * MathF.Min(1, s * 1.2f)) - 0.001f, hull.Centre - 0.008f - 0.138f * s) * hull.Length,
                   (_, h) => 0.0030f * hull.Length * (1 - h), Vector3.UnitX, 0.3f);
            m.Paint(Hex(0x566E80));
        }
    };

    private static Fish Narwhal(int who)
    {
        bool tusk = who == 1, young = who == 3;
        return new Fish
        {
            Length = tusk ? 4.6 : 4.0, Whale = true, Fleshy = true, Scales = 0,
            Top = new(0, 0.022, 0.01, 0.044, 0.04, 0.064, 0.09, 0.076, 0.18, 0.092, 0.32, 0.106, 0.46, 0.102, 0.6, 0.080, 0.74, 0.051, 0.86, 0.027, 0.95, 0.012),
            Bottom = new(0, -0.022, 0.01, -0.040, 0.04, -0.056, 0.09, -0.070, 0.18, -0.092, 0.32, -0.106, 0.46, -0.098, 0.6, -0.074, 0.74, -0.045, 0.86, -0.023, 0.95, -0.011),
            Wide = new(0, 0.018, 0.01, 0.038, 0.04, 0.056, 0.09, 0.068, 0.18, 0.086, 0.32, 0.097, 0.46, 0.088, 0.6, 0.063, 0.74, 0.036, 0.86, 0.017, 0.93, 0.008, 0.95, 0),
            Ridge = 0.95, Keel = 0.95, Stock = 0.925, Rows = 24, Sides = 18,
            Back = young ? 0x4E565Eu : 0x5A605Eu, Flank = young ? 0x5C646Cu : 0xA9ABA2u, Belly = young ? 0x70787Eu : 0xE2E0D4u, BackTo = 0.62, BellyFrom = -0.4, Blend = 0.36,
            Fins = young ? 0x4E565Eu : 0x565A58u, FinTips = young ? 0x4A5259u : 0x3C403F, Iris = 0x1C1612, Pupil = 0.7,
            Eye = (0.092, -0.08, 0.0052), Mouth = (0.050, -0.004, 0.0014), Gill = 0,
            // No fin on its back, only a low ridge: ice is over its head.
            Median = [new(0.46, 0.64, new(0, 0.001, 0.5, 0.008, 1, 0.001)) { Lean = 0.3, Columns = 7, Rows = 2, Thick = 0.010 }],
            Pectoral = new(0.225, -0.60, 0.100, 0.060) { Out = 48, Droop = 22, Level = 84, Shape = Paddle.Leaf, Sweep = 0.15, Row = 8, Thick = 0.009, Columns = 6, Rows = 5 },
            // The flukes are rounded behind.
            Caudal = new(0.115, -0.006) { Flare = 0.66, Bay = 0.4, Round = 0.050, Columns = 15, Thick = 0.006 },
            Swing = 0.07, Head = 0.14, Bends = 0.26, Waves = 0.6, Reach = 0.8,
            More = (m, hull, _) =>
            {
                float l = hull.Length;
                if (!young)
                    Inlay.Spots(m, hull, 520, 0.0088f, Hex(0x3E4242), (s, h) => h > -0.55f && s is > 0.02f and < 0.9f && Noise(new Vector3(s * 40, h * 9, 0)) < 0.34f + 0.42f * h ? 1 : 0, 4, 6, 0.9f, off: 0.0006f);
                Blowhole(m, hull, 0.082f, 0.008f);
                if (!tusk) return;
                // A tooth that has grown through the upper lip, on the left, twisted like a rope.
                m.Begin(KitMaterial.Skin);
                int rows = SeaLifeFish.Fewer(m.Lod, 26, 6, 2), sides = SeaLifeFish.Fewer(m.Lod, 6, 4, 3);
                Vector3 root = new Vector3(0.010f, 0.004f, hull.Centre - 0.012f) * l;
                const float length = 2.3f;
                m.Grid(rows, sides, (r, c) =>
                       {
                           float t = r / (rows - 1f), a = MathF.Tau * c / sides - (m.Lod == 0 ? 26 * t : 0), thick = 0.036f * (1 - 0.86f * t) * (r == rows - 1 ? 0 : 1);
                           // Two ridges wind round it.
                           thick *= m.Lod == 0 ? 1 + 0.16f * MathF.Cos(3 * MathF.Tau * c / sides) : 1;
                           return root + new Vector3(MathF.Cos(a) * thick, MathF.Sin(a) * thick, length * t);
                       },
                       (r, c) => new(r * 0.08f, c * 0.03f), (r, c) => new(r / (rows - 1f), c % 2), wrap: true, flip: true);
                m.Paint((p, _) => Dim(Mix(Hex(0xC9B98E), Hex(0xEFE8D2), p.S), m.Lod > 0 || p.H > 0.5f ? 1 : 0.72f));
            }
        };
    }

    private static Fish Beluga(int who)
    {
        // Calves are grey.
        bool young = who == 3;
        return new Fish
        {
            Length = who == 1 ? 4.5 : 3.9, Whale = true, Fleshy = true, Scales = 0,
            // A round brow over a short beak, and a neck.
            Top = new(0, 0.000, 0.008, 0.012, 0.02, 0.020, 0.028, 0.048, 0.045, 0.074, 0.08, 0.088, 0.13, 0.082, 0.2, 0.094, 0.33, 0.112, 0.46, 0.106, 0.6, 0.083, 0.74, 0.053, 0.86, 0.028, 0.95, 0.012),
            Bottom = new(0, -0.014, 0.008, -0.026, 0.03, -0.040, 0.07, -0.056, 0.13, -0.072, 0.2, -0.096, 0.33, -0.114, 0.46, -0.106, 0.6, -0.080, 0.74, -0.048, 0.86, -0.025, 0.95, -0.011),
            Wide = new(0, 0.012, 0.008, 0.024, 0.03, 0.042, 0.06, 0.058, 0.1, 0.064, 0.14, 0.068, 0.22, 0.090, 0.34, 0.101, 0.47, 0.092, 0.6, 0.067, 0.74, 0.038, 0.86, 0.018, 0.93, 0.008, 0.95, 0),
            Ridge = 0.95, Keel = 0.95, Stock = 0.925, Rows = 26, Sides = 18,
            Back = young ? 0x8A929Au : 0xEDEEEAu, Flank = young ? 0x989FA6u : 0xF4F4F0u, Belly = young ? 0xA8AEB3u : 0xF2F1ECu, Blend = 0.5,
            Fins = young ? 0x868E96u : 0xE8E8E2u, FinTips = young ? 0x7E868Eu : 0xCFCEC6u, Iris = 0x1C1612, Pupil = 0.7,
            Eye = (0.082, -0.12, 0.0050), Mouth = (0.062, 0.001, 0.0016), Gill = 0,
            Median = [new(0.44, 0.64, new(0, 0.001, 0.5, 0.010, 1, 0.001)) { Lean = 0.3, Columns = 7, Rows = 2, Thick = 0.010 }],
            Pectoral = new(0.225, -0.60, 0.105, 0.075) { Out = 50, Droop = 22, Level = 84, Shape = Paddle.Fan, Sweep = 0.1, Row = 9, Thick = 0.010, Columns = 6, Rows = 5 },
            Caudal = new(0.120, 0.016) { Flare = 0.68, Bay = 0.45, Round = 0.030, Columns = 15, Thick = 0.006 },
            Swing = 0.075, Head = 0.16, Bends = 0.24, Waves = 0.62, Reach = 0.75,
            Marks = (m, _) => m.Paint((p, c) => Dim(c, 1.04f - 0.10f * Noise(p.P * 2.4f))),
            More = (m, hull, _) => Blowhole(m, hull, 0.150f, 0.008f)
        };
    }
}
