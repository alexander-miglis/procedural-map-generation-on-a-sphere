using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Sharks. Their fins are flesh, their skin is bare, and the upper lobe of the tail is the longer.</summary>
internal static class SeaLifeSharks
{
    private static readonly Line Triangle = new(0, 0.010, 0.2, 0.036, 0.42, 0.076, 0.56, 0.092, 0.66, 0.070, 0.8, 0.034, 1, 0.012);

    public static Fish? Of(Species species, int who) => species switch
    {
        Species.ReefShark => ReefShark(),
        Species.BlueShark => BlueShark(),
        Species.GreatWhiteShark => GreatWhite(who),
        Species.Hammerhead => Hammerhead(),
        Species.WhaleShark => WhaleShark(),
        _ => null
    };

    private static Line Taller(double k) => new(0, 0.010 * k, 0.2, 0.036 * k, 0.42, 0.076 * k, 0.56, 0.092 * k, 0.66, 0.070 * k, 0.8, 0.034 * k, 1, 0.012 * k);

    /// <summary>The mouth under the snout: a dark crescent, open towards the tail.</summary>
    private static void Mouth(Flesh m, Hull hull, float lip, float corner, float half, float gape, uint tint = 0x2A1A1C)
    {
        if (m.Lod > 0) return;
        // From the middle of the lip, back to the corners on either side.
        float Arc(Spot p)
        {
            float x = MathF.Abs(p.P.X) / hull.Length / half;
            return p.S - lip - (corner - lip) * x * x;
        }
        bool Under(Spot p) => p.H < -0.25f && MathF.Abs(p.P.X) < half * hull.Length && MathF.Abs(Arc(p)) < 0.05f;
        m.Cut(Arc, 0, Under);
        m.Cut(Arc, gape, Under);
        m.Paint(Hex(tint), p => Under(p) && Arc(p) > 0 && Arc(p) < gape);
    }

    private static Fish BlueShark() => new()
    {
        Length = 2.9,
        Top = new(0, -0.004, 0.015, 0.010, 0.06, 0.024, 0.14, 0.043, 0.26, 0.058, 0.38, 0.062, 0.52, 0.052, 0.66, 0.034, 0.76, 0.021, 0.83, 0.018, 0.9, 0.020),
        Bottom = new(0, -0.012, 0.015, -0.020, 0.06, -0.034, 0.14, -0.050, 0.26, -0.062, 0.38, -0.062, 0.52, -0.050, 0.66, -0.030, 0.76, -0.018, 0.83, -0.015, 0.9, -0.014),
        Wide = new(0, 0.006, 0.015, 0.018, 0.06, 0.032, 0.14, 0.042, 0.26, 0.052, 0.38, 0.053, 0.52, 0.042, 0.66, 0.026, 0.76, 0.014, 0.82, 0.009, 0.86, 0),
        Ridge = 0.95, Keel = 0.85, Stock = 0.80, Rows = 20, Sides = 14,
        Back = 0x1E3C74, Flank = 0x3E6AA4, Belly = 0xEDEFEE, BackTo = 0.45, BellyFrom = -0.36, Blend = 0.26,
        Fins = 0x24447C, FinTips = 0x223A66, Scales = 0, Iris = 0x1C1C20, Pupil = 0.7,
        Eye = (0.075, 0.08, 0.0085), Mouth = (0, 0, 0), Gill = 0, Fleshy = true,
        Median =
        [
            new(0.385, 0.475, Triangle) { Lean = 0.55, Columns = 9, Thick = 0.007 },
            new(0.655, 0.700, Taller(0.36)) { Lean = 0.8, Columns = 6, Rows = 2, Thick = 0.004 },
            new(0.640, 0.690, Taller(0.40)) { Lean = 0.8, Columns = 6, Rows = 2, Thick = 0.004, Below = true }
        ],
        // Very long, like the wings of an albatross.
        Pectoral = new(0.245, -0.60, 0.225, 0.072) { Out = 58, Droop = 16, Level = 84, Shape = Paddle.Sickle, Sweep = 0.75, Row = 4, Thick = 0.009, Columns = 7, Rows = 6, Blunt = 0 },
        Pelvic = new(0.52, -0.85, 0.055, 0.045) { Out = 45, Droop = 18, Level = 80, Shape = Paddle.Sickle, Sweep = 0.4, Row = 0, Columns = 4, Rows = 3 },
        Caudal = new(0.150, 0.150) { Upper = 1.05, Lower = 0.50, Skew = 0.09, Bay = 0.85, Flare = 0.80, Columns = 15, Thick = 0.006 },
        Swing = 0.10, Bends = 0.12, Head = 0.18, Waves = 0.95, Reach = 0.65,
        Marks = (m, hull) =>
        {
            // White below, with a clean edge.
            m.Patch(p => -0.30f - p.H, Hex(0xF2F4F2));
            Mouth(m, hull, 0.060f, 0.095f, 0.030f, 0.0065f);
        },
        More = (m, hull, _) => Inlay.Slits(m, hull, 5, 0.180f, 0.0135f, -0.45f, 0.18f, 0.0018f, Hex(0x14223C))
    };

    private static Fish GreatWhite(int who) => new()
    {
        Length = who == 1 ? 4.2 : 4.8,
        Top = new(0, -0.002, 0.015, 0.014, 0.06, 0.038, 0.14, 0.070, 0.26, 0.098, 0.4, 0.108, 0.54, 0.092, 0.68, 0.058, 0.8, 0.026, 0.86, 0.018, 0.92, 0.020),
        Bottom = new(0, -0.012, 0.015, -0.026, 0.06, -0.050, 0.14, -0.080, 0.26, -0.108, 0.4, -0.112, 0.54, -0.090, 0.68, -0.054, 0.8, -0.022, 0.86, -0.015, 0.92, -0.016),
        Wide = new(0, 0.006, 0.015, 0.022, 0.06, 0.046, 0.14, 0.070, 0.26, 0.090, 0.4, 0.092, 0.54, 0.074, 0.68, 0.046, 0.8, 0.026, 0.86, 0.022, 0.90, 0.010, 0.92, 0),
        Ridge = 0.95, Keel = 0.9, Stock = 0.875, Rows = 21, Sides = 16,
        Back = 0x55595C, Flank = 0x74797C, Belly = 0xE9E9E4, BackTo = 0.4, BellyFrom = -0.95, Blend = 0.3,
        Fins = 0x55595C, FinTips = 0x43474A, Scales = 0, Iris = 0x101012, Pupil = 0.8,
        Eye = (0.074, 0.18, 0.0080), Mouth = (0, 0, 0), Gill = 0, Fleshy = true,
        Median =
        [
            new(0.365, 0.480, Taller(1.10)) { Lean = 0.55, Columns = 9, Rows = 4, Thick = 0.010 },
            new(0.735, 0.762, Taller(0.22)) { Lean = 1, Columns = 5, Rows = 2 },
            new(0.755, 0.782, Taller(0.22)) { Lean = 1, Columns = 5, Rows = 2, Below = true }
        ],
        Pectoral = new(0.285, -0.55, 0.200, 0.105)
        {
            Out = 60, Droop = 22, Level = 84, Shape = Paddle.Sickle, Sweep = 0.55, Row = 3, Thick = 0.012, Columns = 7, Rows = 6, Blunt = 0,
            // Pale below, black at the tips.
            Marks = m => m.Paint((p, c) => Mix(c, Hex(0x1C1D20), Smooth(0.75f, 0.95f, p.H)))
        },
        Pelvic = new(0.60, -0.85, 0.052, 0.050) { Out = 45, Droop = 20, Level = 80, Shape = Paddle.Sickle, Sweep = 0.4, Row = 0, Columns = 4, Rows = 3 },
        // Nearly even, as in all that swim fast.
        Caudal = new(0.160, 0.095) { Upper = 1.05, Lower = 0.86, Skew = 0.025, Bay = 0.8, Flare = 0.55, Columns = 15, Thick = 0.009 },
        Swing = 0.085, Bends = 0.25, Head = 0.10, Waves = 0.8, Reach = 0.65,
        Marks = (m, hull) =>
        {
            // The grey ends in a ragged line.
            float Edge(Spot p) => -0.16f + 0.07f * MathF.Sin(p.S * 31) + 0.05f * MathF.Sin(p.S * 67 + 1) - 0.22f * Smooth(0.10f, 0.02f, p.S) - 0.35f * Smooth(0.62f, 0.8f, p.S) - p.H;
            m.Patch(Edge, Hex(0xEDEDE8));
            Mouth(m, hull, 0.045f, 0.105f, 0.046f, 0.016f, 0x4A1E22);
        },
        More = (m, hull, _) =>
        {
            Inlay.Slits(m, hull, 5, 0.205f, 0.0165f, -0.55f, 0.35f, 0.0024f, Hex(0x2E3134));
            if (m.Lod > 0) return;
            m.Begin(KitMaterial.Skin);
            for (int i = 0; i < 13; i++)
            {
                float x = (i / 12f * 2 - 1) * 0.92f, s = 0.045f + 0.060f * x * x;
                Vector3 root = Under(hull, s + 0.001f, x * 0.046f), inner = Under(hull, s + 0.016f, x * 0.046f);
                float size = hull.Length * (0.0095f - 0.004f * MathF.Abs(x));
                m.Spike(root + new Vector3(0, size * 0.5f, 0), root + new Vector3(0, -size, -size * 0.35f), size * 0.40f, 3);
                if (i % 2 == 0) m.Spike(inner + new Vector3(0, size * 0.4f, -size * 0.2f), inner + new Vector3(0, -size * 0.4f, size * 0.7f), size * 0.32f, 3);
            }
            m.Paint(Hex(0xF4F2EA));
        }
    };

    /// <summary>A place on the underside, so far to the side of the middle.</summary>
    private static Vector3 Under(Hull hull, float s, float x)
    {
        float t = MathF.Asin(Math.Clamp(MathF.Pow(MathF.Abs(x) / MathF.Max(hull.Wide[s], 1e-4f), 1 / hull.Keel), 0, 1)) / MathF.PI;
        return hull.At(s, x >= 0 ? 1 - t : -1 + t);
    }

    /// <summary>The black that its fins are dipped in.</summary>
    private const uint Dip = 0x18161A;

    private static Fish ReefShark() => new()
    {
        Length = 1.65,
        Top = new(0, 0, 0.012, 0.012, 0.05, 0.030, 0.12, 0.052, 0.24, 0.074, 0.38, 0.080, 0.52, 0.064, 0.66, 0.040, 0.76, 0.024, 0.82, 0.020, 0.9, 0.022),
        Bottom = new(0, -0.012, 0.012, -0.022, 0.05, -0.036, 0.12, -0.054, 0.24, -0.072, 0.38, -0.076, 0.52, -0.060, 0.66, -0.036, 0.76, -0.021, 0.82, -0.017, 0.9, -0.016),
        Wide = new(0, 0.012, 0.012, 0.028, 0.05, 0.046, 0.12, 0.058, 0.24, 0.066, 0.38, 0.064, 0.52, 0.050, 0.66, 0.030, 0.76, 0.017, 0.82, 0.011, 0.86, 0),
        Ridge = 0.95, Keel = 0.85, Stock = 0.80, Rows = 19, Sides = 14,
        Back = 0x6A6350, Flank = 0x938A72, Belly = 0xEDEAE0, BackTo = 0.45, BellyFrom = -0.36, Blend = 0.26,
        Fins = 0x7E755E, FinTips = 0x8A8068, Scales = 0, Iris = 0xB8AC84, Pupil = 0.4,
        Eye = (0.068, 0.20, 0.0100), Mouth = (0, 0, 0), Gill = 0, Fleshy = true,
        Median =
        [
            new(0.335, 0.435, Taller(1.05)) { Lean = 0.6, Columns = 9, Thick = 0.008, Marks = m => m.Patch(p => p.P.Y / 1.65f - 0.128f, Hex(Dip)) },
            new(0.625, 0.680, Taller(0.46)) { Lean = 0.8, Columns = 6, Thick = 0.005, Marks = m => m.Patch(p => p.P.Y / 1.65f - 0.055f, Hex(Dip)) },
            new(0.620, 0.675, Taller(0.46)) { Lean = 0.8, Columns = 6, Thick = 0.005, Below = true, Marks = m => m.Patch(p => -0.052f - p.P.Y / 1.65f, Hex(Dip)) }
        ],
        Pectoral = new(0.235, -0.62, 0.165, 0.080) { Out = 58, Droop = 18, Level = 84, Shape = Paddle.Sickle, Sweep = 0.55, Row = 4, Thick = 0.009, Columns = 7, Rows = 6, Blunt = 0, Rim = Dip, RimFrom = 0.80 },
        Pelvic = new(0.50, -0.85, 0.060, 0.050) { Out = 45, Droop = 20, Level = 80, Shape = Paddle.Sickle, Sweep = 0.4, Row = 0, Columns = 4, Rows = 3, Rim = Dip, RimFrom = 0.7 },
        Caudal = new(0.140, 0.145) { Upper = 1.05, Lower = 0.55, Skew = 0.08, Bay = 0.85, Flare = 0.80, Columns = 15, Thick = 0.006, Rim = Dip, RimFrom = 0.90 },
        Swing = 0.10, Bends = 0.1, Head = 0.2, Waves = 0.95, Reach = 0.62,
        Marks = (m, hull) =>
        {
            // White belly, and a white wedge that runs forward along the flank from the tail.
            m.Patch(p => -0.34f + 0.42f * Smooth(0.42f, 0.56f, p.S) * Smooth(0.64f, 0.57f, p.S) - p.H, Hex(0xF0EDE4));
            Mouth(m, hull, 0.045f, 0.080f, 0.036f, 0.0065f);
        },
        More = (m, hull, _) => Inlay.Slits(m, hull, 5, 0.170f, 0.0140f, -0.45f, 0.25f, 0.0020f, Hex(0x3E3A30))
    };

    private static Fish Hammerhead() => new()
    {
        Length = 3.5,
        Top = new(0, 0.000, 0.015, 0.010, 0.05, 0.020, 0.12, 0.046, 0.24, 0.076, 0.38, 0.082, 0.52, 0.064, 0.66, 0.038, 0.76, 0.022, 0.82, 0.018, 0.9, 0.020),
        Bottom = new(0, -0.006, 0.015, -0.014, 0.05, -0.026, 0.12, -0.048, 0.24, -0.070, 0.38, -0.072, 0.52, -0.056, 0.66, -0.033, 0.76, -0.019, 0.82, -0.015, 0.9, -0.014),
        Wide = new(0, 0.020, 0.015, 0.046, 0.05, 0.052, 0.12, 0.046, 0.24, 0.058, 0.38, 0.058, 0.52, 0.045, 0.66, 0.027, 0.76, 0.015, 0.82, 0.010, 0.86, 0),
        Ridge = 0.95, Keel = 0.85, Stock = 0.80, Rows = 20, Sides = 14,
        Back = 0x5E6054, Flank = 0x868877, Belly = 0xE6E6DC, BackTo = 0.45, BellyFrom = -0.4, Blend = 0.28,
        Fins = 0x66685C, FinTips = 0x50524A, Scales = 0, Eye = (0, 0, 0), Mouth = (0, 0, 0), Gill = 0, Fleshy = true,
        Median =
        [
            // Tall as a sickle.
            new(0.315, 0.405, Taller(1.45)) { Lean = 0.55, Columns = 9, Rows = 4, Thick = 0.008 },
            new(0.625, 0.670, Taller(0.45)) { Lean = 0.9, Columns = 6, Thick = 0.005, Rows = 2 },
            new(0.610, 0.665, Taller(0.50)) { Lean = 0.9, Columns = 6, Thick = 0.005, Rows = 2, Below = true }
        ],
        Pectoral = new(0.235, -0.62, 0.135, 0.075) { Out = 58, Droop = 20, Level = 84, Shape = Paddle.Sickle, Sweep = 0.5, Row = 4, Thick = 0.009, Columns = 7, Rows = 5, Blunt = 0 },
        Pelvic = new(0.49, -0.85, 0.058, 0.050) { Out = 45, Droop = 20, Level = 80, Shape = Paddle.Sickle, Sweep = 0.4, Row = 0, Columns = 4, Rows = 3 },
        Caudal = new(0.155, 0.155) { Upper = 1.08, Lower = 0.48, Skew = 0.09, Bay = 0.85, Flare = 0.80, Columns = 15, Thick = 0.006 },
        Swing = 0.10, Bends = 0.1, Head = 0.24, Waves = 0.95, Reach = 0.62,
        Marks = (m, hull) =>
        {
            m.Patch(p => -0.36f - p.H, Hex(0xEAEAE0));
            Mouth(m, hull, 0.075f, 0.100f, 0.030f, 0.0060f);
        },
        More = (m, hull, _) =>
        {
            Inlay.Slits(m, hull, 5, 0.170f, 0.0135f, -0.45f, 0.20f, 0.0018f, Hex(0x34362E));
            Hammer(m, hull);
        }
    };

    /// <summary>The head: a wing across the front, with an eye at either end of it.</summary>
    private static void Hammer(Flesh m, Hull hull)
    {
        const float half = 0.135f;
        float l = hull.Length;
        m.Begin(KitMaterial.Skin);
        int across = SeaLifeFish.Fewer(m.Lod, 15, 7, 5), round = SeaLifeFish.Fewer(m.Lod, 10, 6, 4);
        // Sections from the right end to the left one.
        Vector3 At(int r, int c)
        {
            float x = (r / (across - 1f) * 2 - 1), a = MathF.Abs(x), turn = MathF.Tau * c / round;
            bool end = r == 0 || r == across - 1;
            // Its front edge is scalloped: a notch in the middle and one on each side.
            float front = 0.004f + 0.030f * a * a + 0.006f * MathF.Exp(-90 * x * x) + 0.007f * MathF.Exp(-60 * (a - 0.72f) * (a - 0.72f)), back = 0.066f + 0.018f * a * a - 0.012f * Smooth(0.3f, 0, a);
            float thick = end ? 0 : 0.0135f * (1 - 0.35f * a * a) + (a > 0.8f ? 0.0025f : 0), middle = (front + back) / 2;
            float along = end ? 0 : (back - front) / 2;
            return new Vector3(x * half, -0.003f + thick * MathF.Sin(turn), hull.Centre - (middle - along * MathF.Cos(turn))) * l;
        }
        m.Grid(across, round, At, (r, c) => new((r / (across - 1f)) * half * 2 * l, MathF.Min(c, round - c) * 0.012f * l),
               (r, c) => new(MathF.Abs(r / (across - 1f) * 2 - 1), MathF.Sin(MathF.Tau * c / round)), wrap: true, flip: false);
        m.Paint((p, _) => Mix(Hex(0x6E7064), Hex(0x5C5E52), p.H));
        m.Patch(p => -0.10f - p.H, Hex(0xE6E6DC));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 at = new Vector3(side * half * 0.965f, -0.001f, hull.Centre - 0.053f) * l;
            SeaLifeFish.Eye(m, at, Vector3.Normalize(new Vector3(side, 0.05f, 0.25f)), 0.0095f * l, Hex(0xA8A078), 0.45f, 0.6f);
        }
    }

    private static Fish WhaleShark() => new()
    {
        Length = 10,
        Top = new(0, 0.014, 0.008, 0.022, 0.05, 0.040, 0.14, 0.066, 0.26, 0.090, 0.38, 0.096, 0.52, 0.080, 0.66, 0.052, 0.77, 0.030, 0.84, 0.026, 0.92, 0.028),
        Bottom = new(0, -0.018, 0.008, -0.028, 0.05, -0.052, 0.14, -0.074, 0.26, -0.088, 0.38, -0.086, 0.52, -0.066, 0.66, -0.040, 0.77, -0.022, 0.84, -0.018, 0.92, -0.018),
        // The mouth goes right across the front.
        Wide = new(0, 0.062, 0.008, 0.078, 0.04, 0.090, 0.12, 0.096, 0.24, 0.098, 0.38, 0.088, 0.52, 0.066, 0.66, 0.042, 0.77, 0.026, 0.84, 0.016, 0.88, 0),
        Ridge = 0.8, Keel = 0.85, Stock = 0.835, Rows = 24, Sides = 20,
        Back = 0x34485A, Flank = 0x4E6478, Belly = 0xE4E4DC, BackTo = 0.4, BellyFrom = -0.42, Blend = 0.22,
        Fins = 0x3A4E60, FinTips = 0x44586A, Scales = 0, Iris = 0x1A1A1C, Pupil = 0.7,
        Eye = (0.034, -0.10, 0.0040), Mouth = (0, 0, 0), Gill = 0, Fleshy = true,
        Median =
        [
            new(0.415, 0.520, Taller(0.92)) { Lean = 0.6, Columns = 9, Rows = 4, Thick = 0.009 },
            new(0.625, 0.680, Taller(0.42)) { Lean = 0.8, Columns = 6, Thick = 0.005 },
            new(0.625, 0.680, Taller(0.36)) { Lean = 0.8, Columns = 6, Thick = 0.005, Below = true }
        ],
        Pectoral = new(0.225, -0.45, 0.170, 0.092) { Out = 56, Droop = 22, Level = 84, Shape = Paddle.Sickle, Sweep = 0.6, Row = 4, Thick = 0.011, Columns = 7, Rows = 6, Blunt = 0, Marks = m => Dotted(m, 3) },
        Pelvic = new(0.53, -0.85, 0.050, 0.040) { Out = 45, Droop = 20, Level = 80, Shape = Paddle.Sickle, Sweep = 0.4, Row = 0, Columns = 4, Rows = 3 },
        Caudal = new(0.165, 0.110) { Upper = 1.10, Lower = 0.62, Skew = 0.06, Bay = 0.9, Flare = 0.68, Columns = 15, Thick = 0.008 },
        Swing = 0.075, Bends = 0.18, Head = 0.12, Waves = 0.85, Reach = 0.6,
        Marks = (m, hull) =>
        {
            m.Patch(p => -0.34f - p.H, Hex(0xE8E8E0));
            if (m.Lod > 0) return;
            // A slot of a mouth, a hand above the chin.
            float Slot(Spot p) => p.P.Y / hull.Length + 0.002f + 0.10f * p.S;
            m.Cut(Slot, -0.0045f, p => p.S < 0.03f);
            m.Cut(Slot, 0.0015f, p => p.S < 0.03f);
            m.Paint(Hex(0x1A2026), p => p.S < 0.026f && Slot(p) is > -0.0045f and < 0.0015f);
        },
        More = (m, hull, _) =>
        {
            Inlay.Slits(m, hull, 5, 0.165f, 0.0165f, -0.40f, 0.42f, 0.0016f, Hex(0x1E2A34));
            if (m.Lod == 2) return;
            // Pale spots in rows between pale bars: a chequered board. Small ones crowd on the head.
            m.Begin(KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                void Dot(float s, float h, float r, int corners)
                {
                    Vector3 n = hull.Normal(s, h, side);
                    m.Patch(hull.On(s, h, side) + n * (0.0014f * hull.Length), n, Vector3.UnitZ, r * hull.Length, r * hull.Length, corners, 0.3f);
                }
                if (m.Lod == 0)
                    for (int i = 0; i < 42; i++)
                    {
                        float a = i * 0.7548777f, b = i * 0.5698403f;
                        Dot(0.030f + 0.13f * (a - MathF.Floor(a)), -0.12f + 1.05f * (b - MathF.Floor(b)), 0.0034f, 4);
                    }
                int columns = m.Lod == 0 ? 15 : 8, rows = m.Lod == 0 ? 5 : 3;
                for (int i = 0; i < columns; i++)
                    for (int k = 0; k < rows; k++)
                        Dot(0.265f + 0.55f * (i + 0.5f * (k & 1)) / columns, 0.86f - 1.02f * k / (rows - 1f), (m.Lod == 0 ? 0.0066f : 0.009f) * (1 - 0.35f * i / columns), m.Lod == 0 ? 5 : 4);
            }
            m.Paint(Hex(0xC6D0D4));
            if (m.Lod > 0) return;
            for (int i = 0; i < 14; i++) Inlay.Slits(m, hull, 1, 0.240f + 0.0385f * i, 0, -0.10f, 0.94f, 0.0012f, Hex(0xA9B6BE), 0.003f);
            // Ridges down the flanks.
            Inlay.Stripe(m, hull, new Line(0.2, 0.60, 0.8, 0.45), 0.24f, 0.82f, new Line(0, 0.001, 0.3, 0.0016, 1, 0.001), Hex(0x6A8094), 9);
            Inlay.Stripe(m, hull, new Line(0.2, 0.12, 0.8, 0.02), 0.28f, 0.86f, new Line(0, 0.001, 0.3, 0.0018, 1, 0.0014), Hex(0x6A8094), 9);
        }
    };

    /// <summary>Pale spots on a fin: whole faces would be too coarse, so just a lighter shade towards some corners.</summary>
    private static void Dotted(Flesh m, int seed) => m.Paint((p, c) => Mix(c, Hex(0xB9C6CE), 0.45f * Noise(p.P * 3.5f + new Vector3(seed))));
}
