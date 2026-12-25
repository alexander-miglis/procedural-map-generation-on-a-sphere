using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Fish of the open sea.</summary>
internal static class SeaLifeOcean
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.FlyingFish => FlyingFish(),
        Species.Tuna => Tuna(),
        Species.Mahi => Mahi(who),
        Species.Swordfish => Swordfish(),
        Species.Sunfish => Sunfish(),
        _ => null
    };

    /// <summary>In the water, with its wings half folded. In the air: <see cref="Gliding"/>.</summary>
    private static Fish FlyingFish() => new()
    {
        Length = 0.33,
        Top = new(0, 0.002, 0.02, 0.022, 0.08, 0.048, 0.18, 0.066, 0.35, 0.072, 0.55, 0.066, 0.7, 0.046, 0.8, 0.028, 0.9, 0.028),
        Bottom = new(0, -0.012, 0.02, -0.030, 0.08, -0.050, 0.18, -0.066, 0.35, -0.078, 0.55, -0.070, 0.7, -0.044, 0.8, -0.026, 0.9, -0.026),
        Wide = new(0, 0.006, 0.03, 0.028, 0.1, 0.046, 0.2, 0.056, 0.4, 0.056, 0.6, 0.042, 0.76, 0.022, 0.84, 0.011, 0.88, 0),
        Ridge = 0.85, Keel = 0.95, Stock = 0.835, Rows = 13, Sides = 10,
        Back = 0x24508C, Flank = 0xC2D0DC, Belly = 0xF2F5F6, BackTo = 0.25, Blend = 0.2,
        Fins = 0x6E8CAA, FinTips = 0xA9C0D2, Scales = 0.0066, Iris = 0xD6D6C4, Pupil = 0.55,
        Eye = (0.085, 0.22, 0.0275), Mouth = (0.036, -0.008, 0.004), Gill = 0.21,
        Median =
        [
            new(0.61, 0.73, new(0, 0.050, 0.2, 0.070, 1, 0.020)) { Lean = 0.7, Columns = 6, Rows = 2 },
            new(0.63, 0.73, new(0, 0.040, 0.2, 0.052, 1, 0.018)) { Lean = 0.7, Columns = 5, Rows = 2, Below = true }
        ],
        Pectoral = Wing(20, 4, 4),
        Pelvic = Fore(16, 4),
        Caudal = new(0.125, 0.120) { Bay = 1.1, Flare = 0.8, Columns = 9, Upper = 0.75, Lower = 1.1, Skew = -0.03 },
        Swing = 0.09, Reach = 0.9
    };

    private static Paddle Wing(double open, double droop, double beat) => new(0.225, 0.42, 0.52, 0.24)
    {
        Out = open, Droop = droop, Level = 72, Shape = new(0, 0.22, 0.25, 0.55, 0.6, 0.95, 0.85, 0.80, 1, 0.34), Sweep = -0.12, Row = beat, Columns = 9, Rows = 5, Blunt = 0.1,
        Root = 0x5E7FA6, Tip = 0x9DB9D2
    };

    private static Paddle Fore(double open, double beat) => new(0.54, -0.55, 0.25, 0.13)
    {
        Out = open, Droop = 8, Level = 72, Shape = Paddle.Fan, Row = beat, Columns = 5, Rows = 3, Root = 0x7C99B4, Tip = 0xB4C8D8
    };

    /// <summary>Above the waves on all four wings.</summary>
    public static Fish Gliding(Fish f) => f with { Pectoral = Wing(76, -8, 1.5), Pelvic = Fore(66, 1.5) };

    private static Fish Tuna() => new()
    {
        Length = 2.3,
        Top = new(0, 0, 0.015, 0.016, 0.06, 0.048, 0.14, 0.088, 0.26, 0.120, 0.4, 0.126, 0.55, 0.104, 0.7, 0.062, 0.82, 0.024, 0.88, 0.011, 0.93, 0.010),
        Bottom = new(0, -0.008, 0.015, -0.024, 0.06, -0.056, 0.14, -0.094, 0.26, -0.126, 0.4, -0.130, 0.55, -0.108, 0.7, -0.064, 0.82, -0.025, 0.88, -0.011, 0.93, -0.010),
        Wide = new(0, 0.006, 0.015, 0.018, 0.06, 0.044, 0.14, 0.072, 0.26, 0.094, 0.4, 0.096, 0.55, 0.076, 0.7, 0.044, 0.82, 0.020, 0.88, 0.017, 0.915, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.905, Rows = 20, Sides = 14,
        Back = 0x16263E, Flank = 0x8FA0AE, Belly = 0xE4E9EA, BackTo = 0.30, Blend = 0.15, BellyFrom = -0.35,
        Fins = 0x2A3A4C, FinTips = 0x46586A, Scales = 0, Iris = 0xC4C2A8, Pupil = 0.6,
        Eye = (0.072, 0.10, 0.0115), Mouth = (0.060, -0.020, 0.0030), Lips = 0x54626E, Gill = 0.235, Fleshy = true,
        Median =
        [
            new(0.285, 0.44, new(0, 0.060, 0.1, 0.082, 0.35, 0.046, 1, 0.006)) { Lean = 0.8, Spines = 7, Notch = 0.15, Root = 0x3C4C5C, Tip = 0x5E6E7C },
            new(0.475, 0.545, new(0, 0.095, 0.12, 0.130, 0.3, 0.070, 0.6, 0.026, 1, 0.010)) { Lean = 0.85, Columns = 8, Thick = 0.006, Tip = 0x8A7C3C },
            new(0.525, 0.595, new(0, 0.090, 0.12, 0.125, 0.3, 0.066, 0.6, 0.026, 1, 0.010)) { Lean = 0.85, Columns = 8, Thick = 0.006, Tip = 0x9C8E4C, Below = true },
            .. SeaLifeColdWater.Finlets(8, 0.60, 0.865, 0.022, 0xE2B41E, 0xD0A018)
        ],
        Pectoral = new(0.245, 0.06, 0.155, 0.050) { Out = 22, Droop = 6, Shape = Paddle.Sickle, Row = 3, Sweep = 0.35, Thick = 0.005, Columns = 5 },
        Pelvic = new(0.275, -0.92, 0.060, 0.028) { Out = 10, Droop = 14, Shape = Paddle.Leaf, Columns = 4 },
        Caudal = new(0.150, 0.090) { Bay = 0.75, Flare = 0.42, Columns = 15, Thick = 0.007 },
        Swing = 0.075, Head = 0.05, Bends = 0.45, Waves = 0.75, Reach = 0.75,
        Marks = (m, _) =>
        {
            // The dark of the back ends in a clean line.
            m.Patch(p => p.H - 0.33f - 0.12f * Smooth(0.25f, 0.6f, p.S) + 0.3f * Smooth(0.1f, 0, p.S), (_, c) => Mix(c, Hex(0x14233A), 0.75f));
        },
        More = (m, hull, _) =>
        {
            // A keel on either side of the root of the tail.
            if (m.Lod > 0) return;
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                m.Begin(KitMaterial.Skin);
                float w = 0.014f * hull.Length;
                m.Leaf(5, 2, (s, h) => new Vector3(side * (hull.Wide[0.87f] * hull.Length * 0.6f + w * h * 4 * s * (1 - s)), hull.Middle(0.88f) * hull.Length, hull.Z(0.840f + 0.068f * s)),
                       (s, h) => 0.006f * (s is <= 0 or >= 1 || h >= 1 ? 0 : 1), Vector3.UnitY);
                m.Paint(Hex(0x26323E));
            }
        }
    };

    private static Fish Mahi(int who)
    {
        // A bull's forehead goes straight up.
        double brow = who == 1 ? 1 : 0.55;
        return new Fish
        {
            Length = who == 1 ? 1.35 : 1.15,
            Top = new(0, 0.004 + 0.012 * brow, 0.01, 0.024 + 0.026 * brow, 0.03, 0.050 + 0.034 * brow, 0.07, 0.078 + 0.026 * brow, 0.15, 0.106, 0.26, 0.108, 0.42, 0.090, 0.6, 0.062, 0.75, 0.036, 0.84, 0.022, 0.92, 0.022),
            Bottom = new(0, -0.020, 0.01, -0.036, 0.03, -0.052, 0.07, -0.070, 0.15, -0.092, 0.26, -0.098, 0.42, -0.084, 0.6, -0.056, 0.75, -0.032, 0.84, -0.020, 0.92, -0.020),
            Wide = new(0, 0.010, 0.01, 0.016, 0.04, 0.026, 0.1, 0.038, 0.2, 0.046, 0.36, 0.044, 0.55, 0.032, 0.72, 0.018, 0.83, 0.010, 0.87, 0.006, 0.89, 0),
            Ridge = 1.15, Stock = 0.845, Rows = 18, Sides = 12,
            Back = 0x146E78, Flank = 0x7FB43C, Belly = 0xEBD25A, BackTo = 0.45, BellyFrom = -0.45, Blend = 0.34,
            Fins = 0x1C6C94, FinTips = 0x2C8CB8, Scales = 0.0046, Iris = 0xD8C870, Pupil = 0.55,
            Eye = (0.066, -0.02, 0.0115), Mouth = (0.058, -0.030, 0.0036), Lips = 0xA9B04A, Gill = 0.165,
            Median =
            [
                new(0.065, 0.80, new(0, 0.030, 0.08, 0.074, 0.25, 0.082, 0.6, 0.050, 1, 0.018)) { Lean = 0.6, Columns = 19 },
                new(0.44, 0.80, new(0, 0.030, 0.1, 0.044, 0.5, 0.032, 1, 0.014)) { Lean = 0.7, Columns = 10, Below = true, Root = 0xB9B84A, Tip = 0x7FA2A0 }
            ],
            Pectoral = new(0.185, -0.15, 0.115, 0.045) { Out = 34, Droop = 8, Shape = Paddle.Sickle, Row = 8, Root = 0xC9C24C, Tip = 0x3D8FB4, Sweep = 0.2 },
            Pelvic = new(0.19, -0.92, 0.105, 0.036) { Out = 12, Droop = 20, Shape = Paddle.Leaf, Columns = 4, Root = 0x2C7C9C, Tip = 0x4BA0BC },
            Caudal = new(0.145, 0.135) { Bay = 0.95, Flare = 0.72, Columns = 11, Root = 0xB4B83E, Tip = 0xD6C94C },
            Swing = 0.09, Bends = 0.2, Reach = 0.75,
            More = (m, hull, _) => Inlay.Spots(m, hull, 150, 0.0068f, Hex(0x1E6FC0), (s, h) => MathF.Abs(h) < 0.85f && s is > 0.17f and < 0.82f ? 1 : 0, 3, 5, 0.5f)
        };
    }

    private static Fish Swordfish() => new()
    {
        Length = 3.3,
        // A third of it is sword.
        Top = new(0, 0.002, 0.1, 0.005, 0.24, 0.010, 0.28, 0.020, 0.33, 0.046, 0.4, 0.076, 0.48, 0.084, 0.6, 0.072, 0.74, 0.044, 0.85, 0.016, 0.89, 0.010, 0.93, 0.010),
        Bottom = new(0, -0.002, 0.1, -0.004, 0.24, -0.008, 0.28, -0.026, 0.33, -0.048, 0.4, -0.070, 0.48, -0.078, 0.6, -0.068, 0.74, -0.042, 0.85, -0.016, 0.89, -0.010, 0.93, -0.010),
        Wide = new(0, 0.003, 0.1, 0.011, 0.24, 0.015, 0.29, 0.026, 0.35, 0.044, 0.42, 0.056, 0.5, 0.060, 0.62, 0.050, 0.76, 0.028, 0.85, 0.018, 0.89, 0.014, 0.915, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.905, Rows = 22, Sides = 14,
        Stations = [0.10, 0.20, 0.25, 0.27, 0.29, 0.305, 0.32, 0.335, 0.35, 0.37, 0.40, 0.44, 0.49, 0.55, 0.61, 0.67, 0.73, 0.78, 0.83],
        FarStations = [0.15, 0.25, 0.30, 0.35, 0.42, 0.55, 0.70, 0.80],
        Back = 0x2B2A36, Flank = 0x565868, Belly = 0xC2C2C2, BackTo = 0.35, BellyFrom = -0.45, Blend = 0.3,
        Fins = 0x24232E, FinTips = 0x343440, Scales = 0, Iris = 0x4C6A8C, Pupil = 0.62,
        Eye = (0.322, 0.10, 0.0125), Mouth = (0, 0, 0), Gill = 0.415, Fleshy = true,
        Median =
        [
            new(0.425, 0.505, new(0, 0.110, 0.15, 0.150, 0.35, 0.085, 0.65, 0.040, 1, 0.012)) { Lean = 0.72, Columns = 9, Thick = 0.006 },
            new(0.845, 0.865, new(0, 0.020, 1, 0.014)) { Lean = 1.2, Columns = 3, Rows = 2 },
            new(0.690, 0.755, new(0, 0.060, 0.2, 0.084, 0.45, 0.040, 1, 0.012)) { Lean = 0.8, Columns = 7, Thick = 0.005, Below = true },
            new(0.850, 0.868, new(0, 0.016, 1, 0.012)) { Lean = 1.2, Columns = 3, Rows = 2, Below = true }
        ],
        Pectoral = new(0.425, -0.72, 0.155, 0.045) { Out = 34, Droop = 26, Shape = Paddle.Sickle, Row = 4, Sweep = 0.35, Thick = 0.006, Level = 30, Columns = 5 },
        Caudal = new(0.165, 0.085) { Bay = 0.75, Flare = 0.45, Columns = 15, Thick = 0.007 },
        Swing = 0.075, Head = 0.05, Bends = 0.5, Waves = 0.7, Reach = 0.7,
        Marks = (m, _) =>
        {
            if (m.Lod > 0) return;
            float Lip(Spot p) => p.P.Y / 3.3f + 0.011f + 0.16f * MathF.Max(0, p.S - 0.27f);
            m.Band(Lip, -0.0016f, 0.0016f, Hex(0x15131A), p => p.S is > 0.245f and < 0.325f);
        }
    };

    /// <summary>A head with fins on. It has no tail: a stiff rudder closes it off, and the two tall fins drive it.</summary>
    private static Fish Sunfish() => new()
    {
        Length = 2.0,
        Top = new(0, 0.010, 0.02, 0.050, 0.08, 0.130, 0.18, 0.215, 0.34, 0.285, 0.52, 0.305, 0.68, 0.290, 0.8, 0.262, 0.89, 0.235, 0.95, 0.22),
        Bottom = new(0, -0.034, 0.02, -0.070, 0.08, -0.135, 0.18, -0.210, 0.34, -0.280, 0.52, -0.300, 0.68, -0.285, 0.8, -0.258, 0.89, -0.230, 0.95, -0.22),
        Wide = new(0, 0.020, 0.02, 0.042, 0.08, 0.072, 0.18, 0.094, 0.34, 0.102, 0.52, 0.086, 0.7, 0.054, 0.84, 0.026, 0.9, 0.012, 0.93, 0),
        Ridge = 1.2, Keel = 1.2, Stock = 0.90, Rows = 16, Sides = 16,
        Back = 0x5C6468, Flank = 0x9AA2A2, Belly = 0xC4C8C4, BackTo = 0.4, BellyFrom = -0.4, Blend = 0.5,
        Fins = 0x5E6668, FinTips = 0x747C7E, Scales = 0, Iris = 0x5C5444, Pupil = 0.6,
        Eye = (0.125, 0.22, 0.0165), Mouth = (0.022, -0.012, 0.012), Lips = 0xB8B4A8, Gill = 0, Fleshy = true,
        Median =
        [
            new(0.66, 0.84, new(0, 0.18, 0.18, 0.36, 0.4, 0.42, 0.62, 0.34, 0.85, 0.14, 1, 0.03)) { Lean = 0.22, Columns = 9, Rows = 5, Thick = 0.016, Scull = 0.42 },
            new(0.66, 0.84, new(0, 0.18, 0.18, 0.36, 0.4, 0.42, 0.62, 0.34, 0.85, 0.14, 1, 0.03)) { Lean = 0.22, Columns = 9, Rows = 5, Thick = 0.016, Scull = 0.42, Below = true }
        ],
        Pectoral = new(0.30, -0.02, 0.10, 0.10) { Out = 40, Droop = -30, Shape = Paddle.Fan, Row = 22, Strokes = 2 },
        Caudal = new(0.24, 0) { Round = 0.05, Flare = 1, Columns = 13, Thick = 0.010 },
        Swing = 0.02, Head = 0.3, Bends = 0.3, Waves = 0.5, Reach = 0.5,
        Marks = (m, _) => m.Paint((p, c) => Dim(c, 1.22f - 0.45f * Noise(p.P * 5.5f) - 0.12f * Noise(p.P * 14)))
    };
}
