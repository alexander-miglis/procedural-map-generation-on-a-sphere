using System.Numerics;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Fish of rivers and lakes.</summary>
internal static class SeaLifeFreshWater
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.Trout => Trout(),
        Species.Pike => Pike(),
        Species.Perch => Perch(),
        Species.Carp => Carp(who),
        _ => null
    };

    private static Fish Trout() => new()
    {
        Length = 0.42,
        Top = new(0, 0.002, 0.02, 0.022, 0.08, 0.050, 0.18, 0.082, 0.34, 0.108, 0.5, 0.102, 0.68, 0.070, 0.82, 0.046, 0.91, 0.047),
        Bottom = new(0, -0.010, 0.02, -0.030, 0.08, -0.056, 0.18, -0.088, 0.34, -0.116, 0.5, -0.108, 0.68, -0.072, 0.82, -0.046, 0.91, -0.047),
        Wide = new(0, 0.006, 0.03, 0.024, 0.1, 0.044, 0.22, 0.060, 0.38, 0.064, 0.56, 0.050, 0.74, 0.027, 0.86, 0.014, 0.9, 0),
        Stock = 0.865, Rows = 15, Sides = 12,
        Back = 0x5C4B28, Flank = 0xB08A45, Belly = 0xE6D7A6, BackTo = 0.50, Blend = 0.36, BellyFrom = -0.5,
        Fins = 0x9C7A40, FinTips = 0xB8975A, Scales = 0.0034, Iris = 0xC9A24E,
        Eye = (0.090, 0.30, 0.0175), Mouth = (0.088, -0.026, 0.004), Lips = 0x9B7C48, Gill = 0.225,
        Median =
        [
            new(0.40, 0.52, new(0, 0.050, 0.15, 0.084, 0.6, 0.066, 1, 0.034)) { Lean = 0.5, Columns = 8 },
            new(0.735, 0.765, new(0, 0.030, 0.6, 0.036, 1, 0.018)) { Lean = 1.1, Columns = 4, Rows = 2, Root = 0x9C6A38, Tip = 0xC0562E, Thick = 0.006 },
            new(0.67, 0.76, new(0, 0.044, 0.2, 0.074, 0.6, 0.052, 1, 0.024)) { Lean = 0.6, Columns = 7, Below = true }
        ],
        Pectoral = new(0.235, -0.66, 0.125, 0.060) { Out = 32, Droop = 14, Shape = Paddle.Leaf },
        Pelvic = new(0.47, -0.88, 0.085, 0.045) { Out = 14, Droop = 28, Shape = Paddle.Leaf, Columns = 5 },
        Caudal = new(0.105, 0.012) { Bay = 1.6, Flare = 0.8, Columns = 11 },
        Swing = 0.095, Reach = 0.65,
        More = (m, hull, _) =>
        {
            // Black ones over the back; red ones down the side, each in a pale ring.
            Inlay.Spots(m, hull, 130, 0.0088f, Hex(0x2A2214), (s, h) => h > 0.18f && s is > 0.09f and < 0.83f ? 1 : 0, 1, 5, 0.5f);
            if (m.Lod > 0) return;
            for (int layer = 0; layer < 2; layer++)
            {
                m.Begin(Medieval.KitMaterial.Skin);
                for (int i = 0; i < 18; i++)
                {
                    int side = (i & 1) == 0 ? 1 : -1;
                    float s = 0.27f + 0.063f * (i / 2) + 0.01f * side, h = 0.02f + 0.13f * ((i / 2 * 5 % 3) - 1), r = (layer == 0 ? 0.0135f : 0.0078f) * hull.Length;
                    Vector3 n = hull.Normal(s, h, side);
                    m.Patch(hull.On(s, h, side) + n * ((0.0022f + 0.0012f * layer) * hull.Length), n, Vector3.UnitZ, r, r, 6);
                }
                m.Paint(Hex(layer == 0 ? 0xDCC78Cu : 0xA8301Cu));
            }
        }
    };

    private static Fish Pike() => new()
    {
        Length = 0.95,
        Top = new(0, 0.004, 0.02, 0.011, 0.08, 0.020, 0.14, 0.036, 0.22, 0.056, 0.4, 0.068, 0.6, 0.066, 0.74, 0.052, 0.84, 0.028, 0.91, 0.028),
        Bottom = new(0, -0.012, 0.02, -0.022, 0.08, -0.034, 0.14, -0.044, 0.22, -0.058, 0.4, -0.072, 0.6, -0.068, 0.74, -0.050, 0.84, -0.027, 0.91, -0.027),
        // A snout like a duck's bill.
        Wide = new(0, 0.017, 0.02, 0.026, 0.07, 0.027, 0.13, 0.036, 0.22, 0.045, 0.42, 0.050, 0.6, 0.045, 0.76, 0.028, 0.86, 0.011, 0.9, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.865, Rows = 19, Sides = 12,
        Back = 0x3E4A26, Flank = 0x74803C, Belly = 0xE4E2C6, BackTo = 0.55, Blend = 0.34, BellyFrom = -0.62,
        Fins = 0x8E7440, FinTips = 0xA98E52, Scales = 0.0052, Iris = 0xC9AE4A,
        Eye = (0.132, 0.62, 0.0115), Mouth = (0.118, -0.020, 0.0035), Lips = 0x9AA06A, Gill = 0.235,
        Median =
        [
            new(0.70, 0.815, new(0, 0.040, 0.25, 0.082, 0.7, 0.076, 1, 0.026)) { Lean = 0.5, Columns = 9 },
            new(0.715, 0.815, new(0, 0.038, 0.25, 0.072, 0.7, 0.066, 1, 0.022)) { Lean = 0.5, Columns = 8, Below = true }
        ],
        Pectoral = new(0.245, -0.80, 0.075, 0.040) { Out = 28, Droop = 12, Shape = Paddle.Fan },
        Pelvic = new(0.50, -0.90, 0.070, 0.038) { Out = 14, Droop = 26, Shape = Paddle.Fan, Columns = 5 },
        Caudal = new(0.092, 0.050) { Bay = 1.5, Flare = 0.8, Columns = 11 },
        Swing = 0.085, Bends = 0.35, Reach = 0.6,
        More = (m, hull, _) =>
        {
            // Pale beans in slanting rows.
            if (m.Lod > 0) return;
            m.Begin(Medieval.KitMaterial.Skin);
            for (int i = 0; i < 88; i++)
            {
                int side = (i & 1) == 0 ? 1 : -1, k = i / 2, row = k % 4;
                float s = 0.26f + 0.050f * (k / 4) + 0.012f * row + 0.012f * Noise(new Vector3(i * 1.3f, 0, 0)), h = 0.52f - 0.27f * row + 0.10f * Noise(new Vector3(0, i * 1.7f, 0));
                Vector3 n = hull.Normal(s, h, side);
                if (s < 0.84f) m.Patch(hull.On(s, h, side) + n * (0.0022f * hull.Length), n, Vector3.Normalize(new Vector3(0, 0.25f, -1)), 0.0125f * hull.Length, 0.0052f * hull.Length, 5, 0.4f);
            }
            m.Paint(Hex(0xC9C782));
        }
    };

    private static Fish Perch() => new()
    {
        Length = 0.3,
        Top = new(0, 0.004, 0.02, 0.024, 0.08, 0.058, 0.18, 0.112, 0.32, 0.146, 0.48, 0.128, 0.66, 0.076, 0.8, 0.044, 0.89, 0.044),
        Bottom = new(0, -0.012, 0.02, -0.030, 0.08, -0.060, 0.18, -0.096, 0.32, -0.122, 0.48, -0.112, 0.66, -0.066, 0.8, -0.038, 0.89, -0.038),
        Wide = new(0, 0.008, 0.03, 0.026, 0.1, 0.048, 0.22, 0.066, 0.36, 0.070, 0.54, 0.052, 0.74, 0.025, 0.84, 0.013, 0.88, 0),
        Stock = 0.845, Sides = 10,
        Stations = [0.03, 0.08, 0.14, 0.20, 0.265, 0.30, 0.365, 0.40, 0.465, 0.50, 0.565, 0.60, 0.665, 0.70, 0.755, 0.785],
        FarStations = [0.08, 0.20, 0.265, 0.33, 0.395, 0.46, 0.525, 0.59, 0.655, 0.72, 0.775], LastStations = [0.10, 0.23, 0.33, 0.43, 0.56, 0.69],
        Skew = (s, h) => 0.016f * h * Smooth(0.1f, 0.25f, s) * Smooth(0.86f, 0.8f, s),
        Back = 0x55602C, Flank = 0xAAA452, Belly = 0xEDE8CC, BackTo = 0.50, Blend = 0.34, BellyFrom = -0.55,
        Fins = 0x7E7B48, FinTips = 0x97935E, Scales = 0.0046, Iris = 0xD0A63E,
        Eye = (0.095, 0.30, 0.022), Mouth = (0.070, -0.024, 0.0045), Lips = 0x9C9A62, Gill = 0.225,
        Median =
        [
            new(0.26, 0.52, new(0, 0.050, 0.25, 0.098, 0.6, 0.080, 1, 0.012)) { Lean = 0.4, Spines = 7, Root = 0x6E7048, Tip = 0x5C603C },
            new(0.55, 0.69, new(0, 0.050, 0.2, 0.074, 0.7, 0.052, 1, 0.020)) { Lean = 0.55, Columns = 7 },
            new(0.60, 0.70, new(0, 0.050, 0.25, 0.078, 0.7, 0.056, 1, 0.022)) { Lean = 0.6, Columns = 6, Below = true, Root = 0xD2521E, Tip = 0xDE6A2C }
        ],
        Pectoral = new(0.25, -0.30, 0.12, 0.070) { Out = 36, Droop = 8, Shape = Paddle.Leaf, Row = 14, Root = 0xB89A4C, Tip = 0xCBB26A, Columns = 5, Rows = 3 },
        Pelvic = new(0.29, -0.90, 0.11, 0.055) { Out = 14, Droop = 30, Shape = Paddle.Leaf, Columns = 5, Root = 0xD2521E, Tip = 0xE0702E },
        Caudal = new(0.105, 0.035) { Bay = 1.4, Flare = 0.85, Columns = 9, Root = 0xB85A28, Tip = 0xD9622A },
        Swing = 0.085, Reach = 0.62,
        Marks = (m, _) =>
        {
            // Dark bars from the back, that end in points on the side: six, and fewer where they would run together.
            double[] bars = m.Lod switch { 0 => [0.20, 0.30, 0.40, 0.50, 0.60, 0.70], 1 => [0.20, 0.33, 0.46, 0.59, 0.72], _ => [0.20, 0.40, 0.66] };
            m.Paint((p, c) => Mix(c, Hex(0x262C16), 0.82f), p => p.H > 0 && bars.Any(b => p.Row > b && p.Row < b + (b == 0.72 ? 0.055 : 0.065)));
        }
    };

    private static Fish Carp(int who) => new()
    {
        Length = 0.72,
        Top = new(0, 0.002, 0.02, 0.022, 0.08, 0.062, 0.18, 0.118, 0.32, 0.152, 0.48, 0.136, 0.66, 0.088, 0.8, 0.056, 0.89, 0.056),
        Bottom = new(0, -0.014, 0.02, -0.032, 0.08, -0.064, 0.18, -0.100, 0.32, -0.128, 0.48, -0.122, 0.66, -0.080, 0.8, -0.048, 0.89, -0.048),
        Wide = new(0, 0.010, 0.03, 0.030, 0.1, 0.056, 0.22, 0.078, 0.38, 0.084, 0.56, 0.066, 0.74, 0.034, 0.84, 0.017, 0.88, 0),
        Ridge = 1.05, Keel = 0.9, Stock = 0.845, Rows = 15, Sides = 12,
        Back = who == 2 ? 0x4C4A2Au : 0x5E4A24u, Flank = who == 2 ? 0x94844Cu : 0xAE8640u, Belly = 0xE0C988, BackTo = 0.5, Blend = 0.36, BellyFrom = -0.55,
        Fins = 0x7E6034, FinTips = 0x94733E, Scales = 0.024, Iris = 0xC79A44,
        Eye = (0.098, 0.28, 0.0135), Mouth = (0.030, -0.030, 0.007), Lips = 0xC49A58, Gill = 0.225,
        Median =
        [
            new(0.36, 0.70, new(0, 0.060, 0.06, 0.096, 0.25, 0.062, 0.7, 0.050, 1, 0.022)) { Lean = 0.5, Columns = 12 },
            new(0.65, 0.73, new(0, 0.050, 0.2, 0.078, 0.6, 0.050, 1, 0.024)) { Lean = 0.6, Columns = 6, Below = true, Tip = 0xA9643A }
        ],
        Pectoral = new(0.235, -0.72, 0.115, 0.060) { Out = 32, Droop = 12, Shape = Paddle.Leaf },
        Pelvic = new(0.38, -0.92, 0.095, 0.052) { Out = 14, Droop = 28, Shape = Paddle.Leaf, Columns = 5, Tip = 0xA9643A },
        Caudal = new(0.125, 0.060) { Bay = 1.35, Flare = 0.85, Columns = 11, Tip = 0xA0683A },
        Swing = 0.085, Reach = 0.55,
        More = (m, hull, _) =>
        {
            if (m.Lod > 0) return;
            // Two whiskers at each corner of the mouth.
            m.Begin(Medieval.KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 lip = hull.On(0.030f, -0.30f, side), top = hull.On(0.022f, 0.10f, side);
                m.Spike(lip, lip + new Vector3(0.010f * side, -0.028f, -0.006f), 0.003f);
                m.Spike(top, top + new Vector3(0.008f * side, -0.016f, 0.004f), 0.0025f);
            }
            m.Paint(Hex(0xC09858));
        }
    };
}
