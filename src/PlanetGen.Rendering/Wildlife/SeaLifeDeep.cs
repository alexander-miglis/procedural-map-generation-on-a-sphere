using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Fish of the deep, where no light comes but their own.</summary>
internal static class SeaLifeDeep
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.Lanternfish => Lanternfish(),
        Species.Hatchetfish => Hatchetfish(),
        Species.Anglerfish => Anglerfish(),
        Species.Viperfish => Viperfish(),
        Species.GulperEel => GulperEel(),
        Species.Coelacanth => Coelacanth(who),
        _ => null
    };

    /// <summary>Rows of small lamps along both sides.</summary>
    /// <param name="at">s and h of each, in turn.</param>
    private static void Lamps(Flesh m, Hull hull, float size, uint ink, params ReadOnlySpan<float> at)
    {
        if (m.Lod == 2) return;
        m.Begin(KitMaterial.Skin);
        for (int i = 0; i + 1 < at.Length; i += 2)
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 n = hull.Normal(at[i], at[i + 1], side);
                m.Patch(hull.On(at[i], at[i + 1], side) + n * (0.003f * hull.Length), n, Vector3.UnitZ, size * hull.Length, size * hull.Length, m.Lod == 0 ? 5 : 3);
            }
        m.Paint(Hex(ink, 0.92f));
    }

    /// <summary>A lamp that hangs free: a small ball.</summary>
    private static void Ball(Flesh m, Vector3 at, float r, uint ink, float glow = 0.95f)
    {
        m.Begin(KitMaterial.Skin);
        int rings = m.Lod == 0 ? 5 : 3, sides = m.Lod == 0 ? 7 : 4;
        m.Grid(rings, sides, (i, k) =>
               {
                   float a = MathF.PI * i / (rings - 1f), b = MathF.Tau * k / sides;
                   return at + new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)) * r;
               },
               (i, k) => new(i * 0.002f, k * 0.002f), (i, _) => new(i / (rings - 1f), 0), wrap: true, flip: true);
        m.Paint(Hex(ink, glow));
    }

    private static Fish Lanternfish() => new()
    {
        Length = 0.1,
        Top = new(0, 0.010, 0.02, 0.040, 0.08, 0.074, 0.18, 0.094, 0.32, 0.096, 0.5, 0.080, 0.68, 0.050, 0.8, 0.034, 0.89, 0.034),
        Bottom = new(0, -0.026, 0.02, -0.052, 0.08, -0.082, 0.18, -0.100, 0.32, -0.100, 0.5, -0.080, 0.68, -0.046, 0.8, -0.030, 0.89, -0.030),
        Wide = new(0, 0.012, 0.03, 0.036, 0.1, 0.052, 0.22, 0.058, 0.4, 0.050, 0.6, 0.034, 0.76, 0.018, 0.83, 0.012, 0.88, 0),
        Stock = 0.84, Rows = 11, Sides = 10,
        Back = 0x23282E, Flank = 0x6E7C86, Belly = 0x8A959A, BackTo = 0.3, Blend = 0.3,
        Fins = 0x5E666A, FinTips = 0x8A9296, Scales = 0.0034, Iris = 0x9FB4B8, Pupil = 0.62,
        Eye = (0.090, 0.18, 0.042), Mouth = (0.120, -0.040, 0.0045), Gill = 0.24,
        Median =
        [
            new(0.42, 0.56, new(0, 0.060, 0.25, 0.105, 1, 0.024)) { Lean = 0.6, Columns = 6, Rows = 2 },
            new(0.55, 0.70, new(0, 0.050, 0.25, 0.080, 1, 0.022)) { Lean = 0.6, Columns = 6, Rows = 2, Below = true }
        ],
        Pectoral = new(0.26, -0.40, 0.16, 0.05) { Out = 30, Droop = 8, Shape = Paddle.Leaf, Columns = 4, Rows = 3 },
        Pelvic = new(0.40, -0.90, 0.09, 0.04) { Out = 14, Droop = 26, Shape = Paddle.Leaf, Columns = 3, Rows = 3 },
        Caudal = new(0.115, 0.080) { Bay = 1.2, Columns = 7 },
        Swing = 0.095, Reach = 0.65,
        More = (m, hull, _) => Lamps(m, hull, 0.0095f, 0x7FE8E0, 0.10f, -0.62f, 0.17f, -0.78f, 0.24f, -0.80f, 0.30f, -0.80f, 0.36f, -0.80f, 0.42f, -0.80f, 0.49f, -0.78f,
                                     0.56f, -0.74f, 0.62f, -0.70f, 0.68f, -0.66f, 0.74f, -0.60f, 0.80f, -0.52f, 0.28f, -0.30f, 0.38f, -0.24f, 0.47f, -0.34f, 0.60f, -0.20f)
    };

    private static Fish Hatchetfish() => new()
    {
        Length = 0.075,
        // The body is the blade, the tail the handle.
        Top = new(0, 0.060, 0.02, 0.095, 0.08, 0.140, 0.2, 0.185, 0.34, 0.200, 0.5, 0.165, 0.62, 0.110, 0.72, 0.075, 0.82, 0.062, 0.9, 0.060),
        Bottom = new(0, -0.010, 0.015, -0.090, 0.07, -0.200, 0.18, -0.290, 0.32, -0.310, 0.44, -0.235, 0.54, -0.095, 0.62, -0.020, 0.72, 0.006, 0.82, 0.012, 0.9, 0.012),
        Wide = new(0, 0.016, 0.03, 0.040, 0.1, 0.060, 0.24, 0.068, 0.42, 0.058, 0.6, 0.032, 0.76, 0.016, 0.83, 0.011, 0.88, 0),
        Keel = 1.5, Waist = 0.68, Stock = 0.83, Rows = 12, Sides = 10,
        Back = 0x2A3238, Flank = 0xB2BEC4, Belly = 0xD6DEE0, BackTo = 0.55, Blend = 0.22,
        Fins = 0x7E888C, FinTips = 0xAAB2B4, Scales = 0, Iris = 0xC4D8C8, Pupil = 0.6,
        // The eyes look up.
        Eye = (0.105, 0.62, 0.050), Mouth = (0, 0, 0), Gill = 0.27,
        Median =
        [
            new(0.40, 0.55, new(0, 0.100, 0.3, 0.110, 1, 0.030)) { Lean = 0.7, Columns = 5, Rows = 2 },
            new(0.57, 0.74, new(0, 0.050, 0.3, 0.065, 1, 0.025)) { Lean = 0.6, Columns = 5, Rows = 2, Below = true }
        ],
        Pectoral = new(0.29, -0.35, 0.18, 0.055) { Out = 30, Droop = -6, Shape = Paddle.Leaf, Columns = 4, Rows = 3, Row = 12 },
        Caudal = new(0.135, 0.085) { Bay = 1.2, Columns = 7 },
        Swing = 0.08, Bends = 0.3, Reach = 0.5,
        Marks = (m, _) =>
        {
            // A steep mouth.
            if (m.Lod == 0) m.Band(p => p.S - 0.018f - 0.10f * (0.06f - p.P.Y / 0.075f), -0.005f, 0.006f, Hex(0x1C1E22), p => p.S < 0.09f && p.P.Y / 0.075f is > -0.13f and < 0.055f);
        },
        More = (m, hull, _) => Lamps(m, hull, 0.0135f, 0x86D8FF, 0.09f, -0.80f, 0.13f, -0.84f, 0.17f, -0.86f, 0.21f, -0.87f, 0.25f, -0.87f, 0.29f, -0.87f, 0.33f, -0.86f, 0.37f, -0.85f, 0.41f, -0.82f,
                                     0.46f, -0.76f, 0.60f, -0.50f, 0.66f, -0.45f, 0.72f, -0.45f, 0.78f, -0.45f)
    };

    private static Fish Anglerfish() => new()
    {
        Length = 0.42,
        Top = new(0, 0.115, 0.03, 0.150, 0.1, 0.185, 0.22, 0.215, 0.38, 0.215, 0.54, 0.170, 0.66, 0.105, 0.74, 0.068, 0.84, 0.060),
        Bottom = new(0, -0.165, 0.03, -0.195, 0.1, -0.225, 0.22, -0.245, 0.38, -0.230, 0.54, -0.170, 0.66, -0.100, 0.74, -0.062, 0.84, -0.054),
        Wide = new(0, 0.105, 0.03, 0.130, 0.1, 0.155, 0.22, 0.175, 0.38, 0.165, 0.54, 0.110, 0.66, 0.056, 0.76, 0.024, 0.80, 0.012, 0.82, 0),
        Ridge = 0.95, Keel = 0.9, Stock = 0.77, Rows = 16, Sides = 16,
        Back = 0x2A211E, Flank = 0x3A2D28, Belly = 0x42342E, Blend = 0.5,
        Fins = 0x30241F, FinTips = 0x5C4840, Scales = 0, Iris = 0x8FA0A0, Pupil = 0.55,
        Eye = (0.150, 0.70, 0.0125), Gape = 0.135, Throat = 0x120A0A, Gill = 0,
        Median =
        [
            new(0.60, 0.75, new(0, 0.070, 0.4, 0.125, 1, 0.075)) { Lean = 0.8, Spines = 4, Notch = 0.3 },
            new(0.62, 0.75, new(0, 0.060, 0.4, 0.105, 1, 0.065)) { Lean = 0.8, Spines = 3, Notch = 0.3, Below = true }
        ],
        Pectoral = new(0.46, -0.20, 0.11, 0.09) { Out = 52, Droop = 0, Shape = Paddle.Fan, Row = 26, Columns = 7, Notch = 0.25 },
        Caudal = new(0.130, 0) { Round = 0.05, Flare = 0.8, Columns = 11 },
        Swing = 0.05, Bends = 0.45, Reach = 0.25,
        Marks = (m, _) => m.Paint((p, c) => Dim(c, 1.35f - 0.7f * Noise(p.P * 38))),
        More = (m, hull, phase) =>
        {
            float l = hull.Length;
            if (m.Lod == 0)
                SeaLifeReef.Teeth(m, hull, 10, 0.062f, 0.0065f, 0.80f, 0xD8D6C4, i => 0.62f + 0.38f * MathF.Abs(MathF.Sin(i * 2.4f)));
            // The rod grows out of its forehead, and nods.
            float nod = 0.022f * MathF.Sin(MathF.Tau * phase);
            Vector3 root = new Vector3(0, 0.180f, hull.Centre - 0.11f) * l, knee = root + new Vector3(0, 0.115f, 0.050f + nod * 0.4f) * l,
                    bend = knee + new Vector3(0, 0.030f, 0.110f + nod * 0.3f) * l, end = bend + new Vector3(0, -0.055f, 0.085f) * l + new Vector3(0, nod, 0) * l;
            m.Begin(KitMaterial.Skin);
            if (m.Lod < 2) m.Tube(Flesh.Smooth([root, knee, bend, end], m.Lod == 0 ? 8 : 3), m.Lod == 0 ? [0.010f * l, 0.008f * l, 0.007f * l, 0.006f * l, 0.0055f * l, 0.005f * l] : [0.008f * l], m.Lod == 0 ? 5 : 3, Vector3.UnitX);
            m.Paint(Hex(0x3A2C26));
            Ball(m, end - new Vector3(0, 0.020f * l, 0), 0.024f * l, 0x9FF4E4);
        }
    };

    private static Fish Viperfish() => new()
    {
        Length = 0.32,
        Top = new(0, 0.020, 0.02, 0.036, 0.06, 0.052, 0.12, 0.056, 0.2, 0.052, 0.4, 0.045, 0.6, 0.036, 0.76, 0.024, 0.84, 0.018, 0.92, 0.018),
        Bottom = new(0, -0.075, 0.02, -0.078, 0.06, -0.070, 0.12, -0.060, 0.2, -0.056, 0.4, -0.050, 0.6, -0.038, 0.76, -0.022, 0.84, -0.016, 0.92, -0.016),
        Wide = new(0, 0.016, 0.02, 0.026, 0.06, 0.032, 0.14, 0.032, 0.3, 0.031, 0.5, 0.026, 0.7, 0.017, 0.84, 0.008, 0.89, 0),
        Waist = 0.55, Stock = 0.86, Rows = 17, Sides = 12,
        Back = 0x181C22, Flank = 0x38505A, Belly = 0x26363E, BackTo = 0.45, Blend = 0.3,
        Fins = 0x2E3A40, FinTips = 0x5A6A70, Scales = 0.009, Iris = 0xAFC6BE, Pupil = 0.55,
        Eye = (0.070, 0.62, 0.0165), Gape = 0.090, Throat = 0x1C0E10, Gill = 0.145,
        Median =
        [
            new(0.215, 0.275, new(0, 0.090, 0.5, 0.060, 1, 0.020)) { Lean = 0.9, Columns = 5 },
            new(0.70, 0.735, new(0, 0.030, 1, 0.014)) { Lean = 0.8, Columns = 3, Rows = 2 },
            new(0.74, 0.83, new(0, 0.040, 0.4, 0.050, 1, 0.014)) { Lean = 0.7, Columns = 5, Rows = 2, Below = true }
        ],
        Pectoral = new(0.165, -0.55, 0.085, 0.030) { Out = 34, Droop = 12, Shape = Paddle.Leaf, Columns = 4, Rows = 3, Row = 14 },
        Pelvic = new(0.36, -0.90, 0.10, 0.030) { Out = 14, Droop = 30, Shape = Paddle.Leaf, Columns = 3, Rows = 3 },
        Caudal = new(0.080, 0.070) { Bay = 1.1, Columns = 9, Lower = 1.1 },
        Swing = 0.09, Bends = 0.1, Waves = 1.1, Reach = 0.5,
        More = (m, hull, phase) =>
        {
            float l = hull.Length;
            if (m.Lod == 0)
            {
                // Fangs so long that they do not fit into the mouth.
                m.Begin(KitMaterial.Skin);
                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                {
                    void Fang(float turn, float high, int up, float lean)
                    {
                        Vector3 root = hull.Lip(turn * side);
                        m.Spike(root - new Vector3(0, up * 0.004f * l, 0), root + new Vector3(0.002f * side, up * high, lean) * l, 0.0042f * l);
                    }
                    Fang(0.92f, 0.086f, 1, -0.018f);
                    Fang(0.82f, 0.052f, 1, -0.010f);
                    Fang(0.72f, 0.032f, 1, -0.006f);
                    Fang(0.08f, 0.062f, -1, 0.004f);
                    Fang(0.18f, 0.044f, -1, 0);
                    Fang(0.28f, 0.026f, -1, 0);
                }
                m.Paint(Hex(0xD6DEDC));
            }
            if (m.Lod < 2)
            {
                // The first ray of the back is a fishing rod.
                float nod = 0.02f * MathF.Sin(MathF.Tau * phase);
                Vector3 root = new Vector3(0, 0.050f, hull.Centre - 0.215f) * l, top = root + new Vector3(0, 0.15f, -0.02f + nod) * l, end = top + new Vector3(0, 0.02f, 0.15f + nod) * l;
                m.Begin(KitMaterial.Skin);
                m.Tube(Flesh.Smooth([root, (root + top) / 2 + new Vector3(0, 0.02f, -0.02f) * l, top, end], m.Lod == 0 ? 7 : 3), [0.0034f * l, 0.0028f * l, 0.0022f * l], 3, Vector3.UnitX);
                m.Paint(Hex(0x3E5058));
                Ball(m, end, 0.010f * l, 0x9FE6FF);
            }
            Lamps(m, hull, 0.0052f, 0x86DCFF, 0.15f, -0.86f, 0.19f, -0.86f, 0.23f, -0.86f, 0.27f, -0.86f, 0.31f, -0.86f, 0.35f, -0.86f, 0.39f, -0.86f, 0.43f, -0.86f, 0.47f, -0.86f,
                  0.51f, -0.86f, 0.55f, -0.86f, 0.59f, -0.86f, 0.63f, -0.86f, 0.68f, -0.84f, 0.74f, -0.80f, 0.80f, -0.76f, 0.20f, -0.40f, 0.28f, -0.40f, 0.36f, -0.40f, 0.44f, -0.40f, 0.52f, -0.40f);
        }
    };

    private static Fish GulperEel() => new()
    {
        Length = 0.85,
        // A mouth with a tail to it.
        Top = new(0, 0.020, 0.01, 0.025, 0.05, 0.031, 0.12, 0.037, 0.2, 0.038, 0.27, 0.030, 0.36, 0.021, 0.55, 0.013, 0.8, 0.006, 1, 0.0022),
        Bottom = new(0, -0.115, 0.01, -0.122, 0.05, -0.120, 0.12, -0.104, 0.2, -0.074, 0.27, -0.042, 0.36, -0.023, 0.55, -0.013, 0.8, -0.006, 1, -0.0022),
        Wide = new(0, 0.030, 0.01, 0.038, 0.05, 0.046, 0.12, 0.049, 0.2, 0.038, 0.27, 0.023, 0.36, 0.015, 0.55, 0.009, 0.8, 0.0045, 0.97, 0.0016, 1.0, 0),
        Waist = 0.72, Ridge = 0.95, Keel = 1.05, Stock = 0.96, Rows = 24, Sides = 12,
        Back = 0x17151A, Flank = 0x242128, Belly = 0x2E2A30, Blend = 0.4,
        Fins = 0x2C2830, FinTips = 0x4A444E, Scales = 0, Iris = 0x7E98A0, Pupil = 0.5,
        Eye = (0.048, 0.86, 0.0046), Gape = 0.165, Throat = 0x3A2226, Gill = 0,
        Median = [new(0.22, 0.92, new(0, 0.004, 0.15, 0.020, 0.7, 0.013, 1, 0.003)) { Lean = 0.5, Columns = 12, Rows = 2 },
                  new(0.36, 0.92, new(0, 0.004, 0.15, 0.015, 0.7, 0.010, 1, 0.003)) { Lean = 0.5, Columns = 9, Rows = 2, Below = true }],
        Swing = 0.07, Head = 0.10, Bends = 0.2, Waves = 1.7, Reach = 0.4,
        More = (m, hull, _) =>
        {
            Ball(m, new Vector3(0, 0, hull.Z(0.988f)), 0.0062f * hull.Length, 0xFF7E9C);
            if (m.Lod == 0) SeaLifeReef.Teeth(m, hull, 9, 0.007f, 0.0018f, 0.85f, 0xCFC8C0);
            Inlay.Stripe(m, hull, new Line(0.3, 0.55, 0.9, 0.5), 0.30f, 0.90f, new Line(0, 0.0012, 1, 0.0007), Hex(0x8FB6E8, 0.55f), 8);
        }
    };

    private static Fish Coelacanth(int who) => new()
    {
        Length = 1.75,
        Top = new(0, 0.002, 0.015, 0.024, 0.06, 0.056, 0.14, 0.094, 0.26, 0.122, 0.42, 0.124, 0.58, 0.108, 0.72, 0.086, 0.82, 0.066, 0.9, 0.034, 0.95, 0.018),
        Bottom = new(0, -0.024, 0.015, -0.044, 0.06, -0.070, 0.14, -0.100, 0.26, -0.126, 0.42, -0.126, 0.58, -0.108, 0.72, -0.084, 0.82, -0.064, 0.9, -0.032, 0.95, -0.016),
        Wide = new(0, 0.014, 0.015, 0.032, 0.07, 0.056, 0.16, 0.074, 0.3, 0.080, 0.46, 0.070, 0.62, 0.050, 0.78, 0.028, 0.88, 0.014, 0.93, 0.008, 0.95, 0),
        Ridge = 1, Keel = 0.95, Stock = 0.93, Rows = 18, Sides = 12,
        Back = who == 2 ? 0x3C3C46u : 0x2C3E5Au, Flank = who == 2 ? 0x5A5A62u : 0x42587Au, Belly = who == 2 ? 0x76726Eu : 0x5A7090u, Blend = 0.5,
        Fins = 0x30425E, FinTips = 0x546A88, Scales = 0.026, Iris = 0xD6D8A0, Pupil = 0.55,
        Eye = (0.095, 0.42, 0.0150), Mouth = (0.090, -0.034, 0.0055), Lips = 0x5C7090, Gill = 0.235,
        Median =
        [
            new(0.33, 0.42, new(0, 0.090, 0.3, 0.115, 0.7, 0.090, 1, 0.035)) { Lean = 0.5, Spines = 5, Notch = 0.2 },
            new(0.575, 0.625, new(0, 0.030, 0.3, 0.125, 0.7, 0.130, 1, 0.060)) { Lean = 0.85, Columns = 7, Rows = 4, Thick = 0.012 },
            new(0.620, 0.670, new(0, 0.030, 0.3, 0.115, 0.7, 0.120, 1, 0.055)) { Lean = 0.85, Columns = 7, Rows = 4, Thick = 0.012, Below = true },
            // The tail: a long fringe above, another below, and a tuft between them.
            new(0.72, 0.925, new(0, 0.050, 0.25, 0.110, 0.6, 0.110, 1, 0.050)) { Lean = 0.55, Columns = 11 },
            new(0.72, 0.925, new(0, 0.050, 0.25, 0.110, 0.6, 0.110, 1, 0.050)) { Lean = 0.55, Columns = 11, Below = true }
        ],
        // Fins on stalks, that it moves like legs.
        Pectoral = new(0.265, -0.30, 0.170, 0.085) { Out = 48, Droop = 14, Shape = new(0, 0.34, 0.35, 0.36, 0.6, 0.85, 0.85, 0.95, 1, 0.5), Thick = 0.014, Row = 26, Rows = 6 },
        Pelvic = new(0.44, -0.80, 0.150, 0.075) { Out = 40, Droop = 34, Shape = new(0, 0.34, 0.35, 0.36, 0.6, 0.85, 0.85, 0.95, 1, 0.5), Thick = 0.013, Row = -22, Rows = 5 },
        Caudal = new(0.035, 0) { Round = 0.02, Flare = 0.8, Columns = 7 },
        Swing = 0.045, Bends = 0.5, Reach = 0.35,
        More = (m, hull, _) => Inlay.Spots(m, hull, 110, 0.0135f, Hex(who == 2 ? 0xB8B0A6u : 0xB4C2D0u), (s, h) => MathF.Abs(h) < 0.88f && s is > 0.05f and < 0.88f && (s > 0.14f || h < 0.05f) ? 1 : 0, 7, 6, 0.8f)
    };
}
