using System.Numerics;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Fish of cold and temperate seas and of fresh water.</summary>
internal static class SeaLifeColdWater
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.Herring => Herring(),
        Species.Mackerel => Mackerel(),
        Species.Cod => Cod(who),
        Species.Pollack => Pollack(),
        Species.SeaBass => SeaBass(),
        Species.Wrasse => Wrasse(who),
        Species.Flounder => Flounder(who),
        Species.Salmon => Salmon(who),
        Species.PolarCod => PolarCod(),
        Species.Sardine => Sardine(),
        _ => null
    };

    private static Fish Herring() => new()
    {
        Length = 0.29,
        Top = new(0, 0.002, 0.02, 0.018, 0.08, 0.042, 0.2, 0.075, 0.38, 0.098, 0.55, 0.086, 0.72, 0.055, 0.84, 0.030, 0.9, 0.030),
        Bottom = new(0, -0.004, 0.02, -0.020, 0.08, -0.048, 0.2, -0.082, 0.38, -0.108, 0.55, -0.096, 0.72, -0.056, 0.84, -0.029, 0.9, -0.029),
        Wide = new(0, 0.002, 0.03, 0.014, 0.1, 0.030, 0.22, 0.042, 0.4, 0.047, 0.6, 0.036, 0.78, 0.017, 0.86, 0.008, 0.89, 0),
        Keel = 1.45, Ridge = 1.05, Waist = 0.6, Stock = 0.85, Rows = 13, Sides = 10,
        Back = 0x2C5560, Flank = 0xDCE6E8, Belly = 0xF4F6F4, BackTo = 0.42, Blend = 0.20, BellyFrom = -0.5,
        Fins = 0x8E9A98, FinTips = 0xA9B3AF, Scales = 0.0048, Iris = 0xCFCBB4,
        Eye = (0.066, 0.12, 0.0215), Mouth = (0.042, -0.022, 0.0040), Gill = 0.195,
        Median =
        [
            new(0.43, 0.55, new(0, 0.05, 0.12, 0.088, 0.5, 0.055, 1, 0.022)) { Lean = 0.55, Columns = 7 },
            new(0.68, 0.81, new(0, 0.018, 0.15, 0.032, 1, 0.012)) { Below = true, Columns = 6, Rows = 2 }
        ],
        Pectoral = new(0.215, -0.72, 0.115, 0.045) { Out = 24, Droop = 14, Shape = Paddle.Sickle, Columns = 4, Rows = 3 },
        Pelvic = new(0.5, -0.86, 0.06, 0.03) { Out = 14, Droop = 24, Shape = Paddle.Leaf, Columns = 3, Rows = 3 },
        Caudal = new(0.105, 0.115) { Bay = 1.05, Columns = 9, Flare = 0.9 },
        Swing = 0.085, Reach = 0.7
    };

    private static Fish Mackerel() => new()
    {
        Length = 0.42,
        Top = new(0, 0, 0.03, 0.018, 0.1, 0.045, 0.22, 0.072, 0.4, 0.084, 0.58, 0.066, 0.76, 0.032, 0.87, 0.013, 0.92, 0.013),
        Bottom = new(0, -0.004, 0.03, -0.018, 0.1, -0.044, 0.22, -0.072, 0.4, -0.086, 0.58, -0.070, 0.76, -0.034, 0.87, -0.013, 0.92, -0.013),
        Wide = new(0, 0.003, 0.04, 0.018, 0.12, 0.036, 0.25, 0.052, 0.42, 0.058, 0.6, 0.044, 0.78, 0.019, 0.87, 0.009, 0.91, 0),
        Ridge = 1, Keel = 1.05, Stock = 0.885, Rows = 18, Sides = 12,
        Stations = [0.02, 0.05, 0.09, 0.13, .. Bars(11, 0.17, 0.86, 0.5)], FarStations = [0.07, .. Bars(6, 0.17, 0.86, 0.5)], Skew = Wander,
        Back = 0x2F8583, Flank = 0xDDE5E1, Belly = 0xF4F5F0, BackTo = 0.26, Blend = 0.10, BellyFrom = -0.5,
        Fins = 0x6D7C7A, FinTips = 0x93A09B, Scales = 0.0028, Iris = 0xD6CFA4,
        Eye = (0.078, 0.18, 0.0175), Mouth = (0.062, -0.014, 0.003), Gill = 0.205,
        Median =
        [
            new(0.31, 0.44, new(0, 0.055, 0.15, 0.072, 0.5, 0.045, 1, 0.004)) { Lean = 0.7, Spines = 5 },
            new(0.60, 0.70, new(0, 0.030, 0.15, 0.044, 0.5, 0.022, 1, 0.012)) { Lean = 0.8, Columns = 5, Rows = 2 },
            new(0.61, 0.71, new(0, 0.030, 0.15, 0.044, 0.5, 0.022, 1, 0.012)) { Lean = 0.8, Columns = 5, Rows = 2, Below = true },
            .. Finlets(5, 0.725, 0.86, 0.016, 0x5E7270)
        ],
        Pectoral = new(0.225, 0.12, 0.085, 0.040) { Out = 26, Droop = 6, Shape = Paddle.Sickle, Columns = 4, Rows = 3 },
        Pelvic = new(0.29, -0.82, 0.06, 0.028) { Out = 12, Droop = 16, Shape = Paddle.Leaf, Columns = 3, Rows = 3 },
        Caudal = new(0.115, 0.105) { Bay = 0.95, Columns = 9, Flare = 0.72 },
        Swing = 0.085, Bends = 0.3, Head = 0.1, Reach = 0.75,
        Marks = (m, _) =>
        {
            // Dark bars that wander down from the back, and end in points in the pale of the side.
            var dark = Hex(0x12292F);
            if (m.Lod == 2) m.Paint((p, c) => Mix(c, dark, 0.45f), p => p.H > 0.22f && p.S > 0.17f);
            float step = (0.86f - 0.17f) / (m.Lod == 0 ? 11 : 6);
            if (m.Lod < 2) m.Paint(dark, p => p.H > 0.22f && p.Row is > 0.17f and < 0.86f && (p.Row - 0.17f) % step < step * 0.5f);
        }
    };

    /// <summary>Rows along the edges of so many bars.</summary>
    /// <param name="share">How much of each step is bar.</param>
    private static double[] Bars(int count, double from, double to, double share)
    {
        var at = new double[count * 2 + 1];
        for (int i = 0; i < at.Length; i++) at[i] = from + (to - from) / count * (i / 2 + (i & 1) * share);
        return at;
    }

    private static float Wander(float s, float h) =>
        s is < 0.15f or > 0.88f ? 0 : 0.020f * MathF.Sin(5.2f * h + 9 * s) * Smooth(-0.4f, 0.2f, h) * Smooth(0.15f, 0.2f, s) * Smooth(0.9f, 0.8f, s);

    /// <summary>The row of small fins behind the last ones of a mackerel or a tunny, above and below.</summary>
    public static Fin[] Finlets(int count, double from, double to, double high, uint ink, uint? tip = null)
    {
        var fins = new Fin[count * 2];
        double step = (to - from) / count;
        for (int i = 0; i < count * 2; i++)
            fins[i] = new Fin(from + step * (i / 2), from + step * (i / 2 + 0.55), new(0, high * 0.7, 1, high * 0.35))
            {
                Below = (i & 1) == 1, Lean = 1.3, Columns = 3, Rows = 2, Small = true, Root = ink, Tip = tip ?? ink
            };
        return fins;
    }

    private static Fish Cod(int who) => new()
    {
        Length = 1.0,
        Top = new(0, 0.004, 0.02, 0.026, 0.07, 0.050, 0.15, 0.080, 0.28, 0.106, 0.42, 0.098, 0.6, 0.066, 0.78, 0.034, 0.87, 0.026, 0.93, 0.028),
        Bottom = new(0, -0.012, 0.02, -0.032, 0.07, -0.056, 0.15, -0.084, 0.28, -0.118, 0.42, -0.106, 0.6, -0.062, 0.78, -0.030, 0.87, -0.022, 0.93, -0.024),
        Wide = new(0, 0.010, 0.03, 0.034, 0.1, 0.058, 0.2, 0.074, 0.34, 0.076, 0.52, 0.050, 0.72, 0.024, 0.87, 0.011, 0.92, 0),
        Ridge = 0.95, Keel = 0.9, Waist = 0.48, Stock = 0.89, Rows = 18, Sides = 14,
        Back = who == 2 ? 0x6E4A2Eu : 0x6A6240u, Flank = who == 2 ? 0xA67C50u : 0x9E9568u, Belly = 0xDDD8C6, BackTo = 0.35, Blend = 0.32, BellyFrom = -0.42,
        Fins = 0x7C7350, FinTips = 0x8F8966, Scales = 0.0042, Iris = 0xBDA878,
        Eye = (0.088, 0.40, 0.0185), Mouth = (0.085, -0.034, 0.0045), Lips = 0xB9AE8C, Gill = 0.235,
        Lateral = new(0.2, 0.55, 0.35, 0.50, 0.5, 0.20, 0.6, 0.02, 0.9, 0), LateralInk = 0xE4DFC8,
        Median =
        [
            new(0.285, 0.41, new(0, 0.05, 0.25, 0.092, 0.6, 0.066, 1, 0.012)) { Lean = 0.5, Columns = 9 },
            new(0.435, 0.625, new(0, 0.040, 0.15, 0.070, 0.6, 0.045, 1, 0.010)) { Lean = 0.6, Columns = 9 },
            new(0.65, 0.80, new(0, 0.035, 0.2, 0.052, 0.7, 0.038, 1, 0.012)) { Lean = 0.6, Columns = 7 },
            new(0.47, 0.655, new(0, 0.030, 0.2, 0.058, 0.6, 0.042, 1, 0.010)) { Lean = 0.6, Columns = 8, Below = true, Tip = 0xB6B095 },
            new(0.68, 0.80, new(0, 0.030, 0.2, 0.045, 0.7, 0.034, 1, 0.012)) { Lean = 0.6, Columns = 6, Below = true, Tip = 0xB6B095 }
        ],
        Pectoral = new(0.25, -0.08, 0.115, 0.070) { Out = 32, Droop = 8, Shape = Paddle.Fan },
        Pelvic = new(0.205, -0.86, 0.085, 0.032) { Out = 18, Droop = 22, Shape = Paddle.Leaf, Columns = 4 },
        Caudal = new(0.088, 0.012) { Round = 0.02, Flare = 0.95, Columns = 11 },
        Swing = 0.095, Bends = 0.22, Reach = 0.62,
        Marks = (m, _) =>
        {
            m.Paint((p, c) => Dim(c, 1.18f - 0.45f * Noise(p.P * 17) * Smooth(-0.6f, 0.1f, p.H)));
        },
        More = (m, hull, _) =>
        {
            if (m.Lod > 0) return;
            Inlay.Spots(m, hull, 230, 0.0070f, Hex(who == 2 ? 0x7A4E30u : 0x6A5F3Cu), (s, h) => h > -0.3f && s is > 0.11f and < 0.84f ? 1 - 0.4f * h : 0, sides: 4, uneven: 0.8f);
            // The whisker under its chin.
            m.Begin(Medieval.KitMaterial.Skin);
            Vector3 chin = hull.On(0.045f, -0.98f, 1);
            m.Spike(chin with { X = 0, Y = chin.Y + 0.004f }, chin + new Vector3(0, -0.032f, -0.018f), 0.0035f);
            m.Paint(Hex(0xC9BE9A));
        }
    };

    private static Fish SeaBass() => new()
    {
        Length = 0.62,
        Top = new(0, 0.004, 0.02, 0.020, 0.08, 0.044, 0.18, 0.078, 0.33, 0.108, 0.5, 0.098, 0.68, 0.062, 0.82, 0.036, 0.9, 0.036),
        Bottom = new(0, -0.008, 0.02, -0.026, 0.08, -0.052, 0.18, -0.082, 0.33, -0.106, 0.5, -0.096, 0.68, -0.058, 0.82, -0.034, 0.9, -0.034),
        Wide = new(0, 0.006, 0.03, 0.024, 0.1, 0.042, 0.22, 0.060, 0.38, 0.064, 0.56, 0.048, 0.74, 0.022, 0.84, 0.012, 0.89, 0),
        Stock = 0.855, Rows = 17, Sides = 12,
        Back = 0x55626A, Flank = 0xB4BDBE, Belly = 0xE7E8E2, BackTo = 0.42, Blend = 0.25, BellyFrom = -0.45,
        Fins = 0x7E888A, FinTips = 0xA2AAA8, Scales = 0.0085, Iris = 0xCFC79C,
        Eye = (0.082, 0.24, 0.0165), Mouth = (0.078, -0.024, 0.0035), Lips = 0x9CA5A4, Gill = 0.225,
        Lateral = new(0.2, 0.42, 0.45, 0.32, 0.7, 0.12, 0.9, 0.05), LateralInk = 0x5D686C,
        Median =
        [
            new(0.31, 0.49, new(0, 0.030, 0.25, 0.082, 0.6, 0.070, 1, 0.014)) { Lean = 0.45, Spines = 8 },
            new(0.525, 0.68, new(0, 0.050, 0.15, 0.075, 0.6, 0.050, 1, 0.026)) { Lean = 0.6, Columns = 9 },
            new(0.60, 0.70, new(0, 0.035, 0.25, 0.066, 0.6, 0.046, 1, 0.022)) { Lean = 0.65, Columns = 7, Below = true }
        ],
        Pectoral = new(0.24, -0.30, 0.11, 0.055) { Out = 30, Droop = 12, Shape = Paddle.Leaf },
        Pelvic = new(0.30, -0.86, 0.095, 0.045) { Out = 18, Droop = 26, Shape = Paddle.Leaf, Columns = 5 },
        Caudal = new(0.115, 0.055) { Bay = 1.3, Columns = 11 },
        Swing = 0.09, Reach = 0.68
    };

    private static Fish Pollack() => new()
    {
        Length = 0.8,
        Top = new(0, -0.006, 0.02, 0.014, 0.07, 0.036, 0.16, 0.070, 0.3, 0.092, 0.45, 0.084, 0.62, 0.056, 0.78, 0.030, 0.87, 0.024, 0.93, 0.026),
        Bottom = new(0, -0.018, 0.02, -0.036, 0.07, -0.058, 0.16, -0.084, 0.3, -0.106, 0.45, -0.092, 0.62, -0.056, 0.78, -0.028, 0.87, -0.021, 0.93, -0.023),
        Wide = new(0, 0.008, 0.03, 0.026, 0.1, 0.046, 0.2, 0.060, 0.34, 0.062, 0.52, 0.044, 0.72, 0.022, 0.87, 0.010, 0.92, 0),
        Waist = 0.5, Stock = 0.88, Rows = 17, Sides = 12,
        Back = 0x3F4A32, Flank = 0xA58F55, Belly = 0xD9D6C4, BackTo = 0.42, Blend = 0.24, BellyFrom = -0.55,
        Fins = 0x6A6843, FinTips = 0x85815A, Scales = 0.0044, Iris = 0xC2B27C,
        Eye = (0.085, 0.36, 0.0185), Mouth = (0.072, -0.030, 0.0036), Lips = 0x8C845E, Gill = 0.225,
        Lateral = new(0.2, 0.36, 0.28, 0.52, 0.38, 0.34, 0.5, 0.04, 0.9, 0), LateralInk = 0x2F3524,
        Median =
        [
            new(0.29, 0.40, new(0, 0.045, 0.25, 0.082, 0.6, 0.055, 1, 0.010)) { Lean = 0.6, Columns = 8 },
            new(0.425, 0.60, new(0, 0.040, 0.15, 0.068, 0.6, 0.040, 1, 0.010)) { Lean = 0.7, Columns = 9 },
            new(0.635, 0.79, new(0, 0.030, 0.2, 0.046, 0.7, 0.032, 1, 0.012)) { Lean = 0.6, Columns = 7 },
            new(0.36, 0.60, new(0, 0.030, 0.2, 0.058, 0.6, 0.036, 1, 0.010)) { Lean = 0.6, Columns = 9, Below = true },
            new(0.645, 0.79, new(0, 0.028, 0.2, 0.042, 0.7, 0.030, 1, 0.012)) { Lean = 0.6, Columns = 6, Below = true }
        ],
        Pectoral = new(0.24, 0.02, 0.105, 0.050) { Out = 28, Droop = 8, Shape = Paddle.Leaf },
        Pelvic = new(0.205, -0.86, 0.05, 0.022) { Out = 18, Droop = 22, Shape = Paddle.Leaf, Columns = 4 },
        Caudal = new(0.095, 0.035) { Bay = 1.5, Flare = 0.9, Columns = 11 },
        Swing = 0.09, Bends = 0.22, Reach = 0.66
    };

    private static Fish Wrasse(int who)
    {
        bool male = who == 1;
        const uint blue = 0x2A62C8;
        return new Fish
        {
            Length = 0.34,
            Top = new(0, 0.004, 0.02, 0.022, 0.08, 0.052, 0.18, 0.094, 0.33, 0.124, 0.5, 0.118, 0.68, 0.082, 0.8, 0.056, 0.89, 0.056),
            Bottom = new(0, -0.012, 0.02, -0.030, 0.08, -0.058, 0.18, -0.092, 0.33, -0.120, 0.5, -0.114, 0.68, -0.076, 0.8, -0.050, 0.89, -0.050),
            Wide = new(0, 0.008, 0.03, 0.024, 0.1, 0.044, 0.22, 0.060, 0.4, 0.062, 0.58, 0.046, 0.76, 0.024, 0.83, 0.014, 0.88, 0),
            Stock = 0.835, Rows = 15, Sides = 12,
            Back = male ? 0xC9601Cu : 0xC05A30u, Flank = male ? 0xF08826u : 0xE88A58u, Belly = male ? 0xF4AE4Eu : 0xF3CDB0u, Blend = 0.4,
            Fins = male ? 0xE07A20u : 0xDE8A5Cu, FinTips = male ? blue : 0xE9A680, Scales = 0.0052, Iris = 0xD8822E, Pupil = 0.6,
            Eye = (0.115, 0.42, 0.0165), Mouth = (0.045, -0.016, 0.0055), Lips = male ? 0x6E8FD0u : 0xE9A284, Gill = 0.235,
            Median =
            [
                new(0.24, 0.79, new(0, 0.030, 0.1, 0.046, 0.6, 0.050, 0.85, 0.068, 1, 0.022)) { Lean = 0.5, Spines = 9, Notch = 0.14, Root = male ? 0xEE8A22u : null },
                new(0.55, 0.79, new(0, 0.026, 0.3, 0.048, 0.85, 0.062, 1, 0.020)) { Lean = 0.6, Columns = 8, Below = true }
            ],
            Pectoral = new(0.25, -0.18, 0.125, 0.105) { Out = 58, Droop = 4, Shape = Paddle.Fan, Row = 36, Strokes = 2, Level = 15 },
            Pelvic = new(0.27, -0.88, 0.08, 0.035) { Out = 14, Droop = 24, Shape = Paddle.Leaf, Columns = 4 },
            Caudal = new(0.092, 0) { Round = 0.02, Flare = 0.9, Columns = 9 },
            Swing = 0.045, Bends = 0.4, Reach = 0.4,
            Marks = (m, hull) =>
            {
                if (male)
                {
                    // Blue comes over the head in a mask and runs down the side in tongues.
                    m.Paint((p, c) => Mix(c, Hex(blue), 0.92f * Smooth(0.27f, 0.17f, p.S + 0.05f * p.H * p.H)), p => p.S < 0.35f);
                }
                else if (m.Lod == 0)
                    foreach (float at in (ReadOnlySpan<float>)[0.60f, 0.70f, 0.79f])
                        m.Band(p => MathF.Abs(p.S - at), -1, 0.026f, Hex(0x241A18), p => p.H > 0.6f && MathF.Abs(p.S - at) < 0.09f);
            },
            More = (m, hull, _) =>
            {
                if (!male) return;
                Inlay.Stripe(m, hull, new Line(0.2, 0.45, 0.8, 0.40), 0.24f, 0.80f, new Line(0, 0.013, 0.7, 0.008, 1, 0.002), Hex(blue), 7);
                Inlay.Stripe(m, hull, new Line(0.2, 0.02, 0.8, 0.02), 0.24f, 0.70f, new Line(0, 0.012, 0.6, 0.007, 1, 0.001), Hex(blue), 6);
            }
        };
    }

    private static Fish Flounder(int who) => new()
    {
        Length = 0.38, Flat = true,
        Top = new(0, 0.012, 0.02, 0.030, 0.08, 0.085, 0.2, 0.175, 0.38, 0.225, 0.55, 0.205, 0.7, 0.125, 0.8, 0.055, 0.88, 0.045),
        Bottom = new(0, -0.010, 0.02, -0.030, 0.08, -0.080, 0.2, -0.175, 0.38, -0.225, 0.55, -0.200, 0.7, -0.120, 0.8, -0.050, 0.88, -0.042),
        Wide = new(0, 0.006, 0.03, 0.018, 0.1, 0.032, 0.25, 0.038, 0.45, 0.036, 0.65, 0.026, 0.8, 0.014, 0.88, 0),
        Ridge = 1.3, Keel = 1.3, Stock = 0.82, Rows = 15, Sides = 14,
        Back = who == 2 ? 0x7A6A46u : 0x6E5C3Cu, Flank = who == 2 ? 0x8E7D55u : 0x7E6A45u, Belly = who == 2 ? 0x7A6A46u : 0x6E5C3Cu, Blend = 0.3,
        Fins = 0x7C6A48, FinTips = 0x93815B, Scales = 0.0040, Iris = 0xB5964E, Pupil = 0.5,
        Eye = (0.085, 0.36, 0.0185), Mouth = (0.035, -0.024, 0.004), Gill = 0.23,
        Lateral = new(0.2, 0.30, 0.32, 0.06, 0.9, 0), LateralInk = 0x57462C,
        Median =
        [
            new(0.09, 0.80, new(0, 0.020, 0.25, 0.050, 0.6, 0.078, 0.85, 0.050, 1, 0.012)) { Lean = 0.45, Columns = 15 },
            new(0.24, 0.80, new(0, 0.030, 0.2, 0.052, 0.5, 0.078, 0.85, 0.050, 1, 0.012)) { Lean = 0.45, Columns = 12, Below = true }
        ],
        Pectoral = new(0.245, -0.10, 0.09, 0.045) { Out = 16, Droop = 4, Shape = Paddle.Leaf, Row = 3, Columns = 5 },
        Pelvic = new(0.21, -0.95, 0.055, 0.03) { Out = 6, Droop = 34, Shape = Paddle.Leaf, Columns = 3 },
        Caudal = new(0.085, 0) { Round = 0.03, Flare = 0.8, Columns = 9 },
        Swing = 0.075, Head = 0.35, Bends = 0.0, Waves = 1.15, Reach = 0.55,
        Marks = (m, _) =>
        {
            m.Paint((p, c) => Dim(c, 1.25f - 0.55f * Noise(p.P * 34)));
            // The side it lies on.
            m.Paint((_, _) => Hex(0xE4DFD2), p => p.P.X > 0);
        },
        More = (m, hull, _) =>
        {
            void Up(int count, float size, uint ink, int seed) =>
                Inlay.Spots(m, hull, count, size, Hex(ink), (s, h) => MathF.Abs(h) < 0.86f && s is > 0.17f and < 0.8f ? 1 : 0, seed, 6, 0.5f, side: -1);
            Up(26, 0.0125f, 0xC4622A, 2);
            Up(34, 0.0085f, 0x4C3C26, 5);
        }
    };

    /// <summary>The fleshy nub in front of the tail of a salmon or a trout.</summary>
    private static Fin Adipose(double from, uint ink) => new(from, from + 0.028, new(0, 0.026, 0.6, 0.030, 1, 0.016)) { Lean = 1.1, Columns = 4, Rows = 2, Root = ink, Tip = ink, Thick = 0.006 };

    private static Fish Salmon(int who)
    {
        // The male has a hook to his jaw and some copper on him.
        bool male = who == 1;
        return new Fish
        {
            Length = 0.88,
            Top = new(0, male ? 0.004 : 0.002, 0.02, 0.016, 0.08, 0.038, 0.18, 0.070, 0.34, 0.100, 0.5, 0.094, 0.68, 0.062, 0.82, 0.036, 0.91, 0.037),
            Bottom = new(0, male ? -0.020 : -0.008, 0.02, -0.026, 0.08, -0.046, 0.18, -0.080, 0.34, -0.112, 0.5, -0.104, 0.68, -0.066, 0.82, -0.036, 0.91, -0.037),
            Wide = new(0, 0.005, 0.03, 0.020, 0.1, 0.038, 0.22, 0.054, 0.38, 0.060, 0.56, 0.048, 0.74, 0.024, 0.86, 0.012, 0.9, 0),
            Stock = 0.865, Rows = 16, Sides = 12,
            Back = male ? 0x55604Au : 0x47606Au, Flank = male ? 0xC2A68Eu : 0xCBD4D6u, Belly = 0xEDECE6, BackTo = 0.42, Blend = 0.24, BellyFrom = -0.5,
            Fins = 0x6E7574, FinTips = 0x8A9190, Scales = 0.0085, Iris = 0xC9BE93,
            Eye = (male ? 0.098 : 0.085, 0.26, 0.0125), Mouth = (0.092, -0.026, 0.0035), Lips = 0xA7AAA2, Gill = 0.215,
            Median =
            [
                new(0.41, 0.52, new(0, 0.050, 0.15, 0.086, 0.6, 0.058, 1, 0.024)) { Lean = 0.55, Columns = 8 },
                Adipose(0.735, 0x6E7574),
                new(0.68, 0.765, new(0, 0.040, 0.2, 0.066, 0.6, 0.044, 1, 0.020)) { Lean = 0.6, Columns = 7, Below = true }
            ],
            Pectoral = new(0.225, -0.70, 0.115, 0.045) { Out = 28, Droop = 14, Shape = Paddle.Leaf },
            Pelvic = new(0.48, -0.88, 0.075, 0.036) { Out = 14, Droop = 26, Shape = Paddle.Leaf, Columns = 4 },
            Caudal = new(0.105, 0.032) { Bay = 1.5, Flare = 0.85, Columns = 11 },
            Swing = 0.09, Reach = 0.7,
            More = (m, hull, _) =>
            {
                Inlay.Spots(m, hull, 150, 0.0062f, Hex(0x20262A), (s, h) => h > 0.22f && s is > 0.09f and < 0.82f ? 0.7f + 0.4f * h : 0, sides: 4, uneven: 0.6f);
            }
        };
    }

    private static Fish PolarCod() => new()
    {
        Length = 0.25,
        Top = new(0, 0, 0.02, 0.022, 0.07, 0.044, 0.16, 0.070, 0.3, 0.084, 0.45, 0.072, 0.62, 0.046, 0.78, 0.022, 0.86, 0.015, 0.92, 0.016),
        Bottom = new(0, -0.014, 0.02, -0.032, 0.07, -0.054, 0.16, -0.080, 0.3, -0.094, 0.45, -0.078, 0.62, -0.046, 0.78, -0.021, 0.86, -0.014, 0.92, -0.015),
        Wide = new(0, 0.008, 0.03, 0.028, 0.1, 0.046, 0.2, 0.058, 0.34, 0.058, 0.52, 0.038, 0.72, 0.018, 0.86, 0.008, 0.9, 0),
        Stock = 0.87, Rows = 13, Sides = 10,
        Back = 0x5E5A52, Flank = 0xB9B6B4, Belly = 0xE8E9E8, BackTo = 0.35, Blend = 0.3, BellyFrom = -0.4,
        Fins = 0x55545A, FinTips = 0x77767C, Scales = 0.0026, Iris = 0xC8C6B4, Pupil = 0.62,
        Eye = (0.085, 0.30, 0.027), Mouth = (0.066, -0.024, 0.0045), Gill = 0.22,
        Median =
        [
            new(0.29, 0.39, new(0, 0.040, 0.3, 0.072, 1, 0.010)) { Lean = 0.6, Columns = 6, Rows = 2 },
            new(0.45, 0.60, new(0, 0.030, 0.2, 0.060, 1, 0.010)) { Lean = 0.7, Columns = 6, Rows = 2 },
            new(0.65, 0.78, new(0, 0.030, 0.2, 0.050, 1, 0.010)) { Lean = 0.7, Columns = 5, Rows = 2 },
            new(0.45, 0.60, new(0, 0.030, 0.2, 0.054, 1, 0.010)) { Lean = 0.7, Columns = 6, Rows = 2, Below = true },
            new(0.65, 0.78, new(0, 0.028, 0.2, 0.046, 1, 0.010)) { Lean = 0.7, Columns = 5, Rows = 2, Below = true }
        ],
        Pectoral = new(0.235, -0.10, 0.12, 0.055) { Out = 30, Droop = 8, Shape = Paddle.Leaf, Columns = 5, Rows = 3 },
        Pelvic = new(0.20, -0.86, 0.07, 0.022) { Out = 16, Droop = 24, Shape = Paddle.Leaf, Columns = 3, Rows = 3 },
        Caudal = new(0.080, 0.060) { Bay = 1.2, Flare = 0.8, Columns = 9 },
        Swing = 0.09, Bends = 0.2, Reach = 0.62,
        Marks = (m, _) => m.Paint((p, c) => Dim(c, 1.12f - 0.30f * Noise(p.P * 90) * Smooth(-0.5f, 0.3f, p.H)))
    };

    private static Fish Sardine() => Herring() with
    {
        Length = 0.2,
        Top = new(0, 0.002, 0.02, 0.018, 0.08, 0.040, 0.2, 0.066, 0.38, 0.080, 0.55, 0.070, 0.72, 0.045, 0.84, 0.026, 0.9, 0.026),
        Bottom = new(0, -0.004, 0.02, -0.018, 0.08, -0.042, 0.2, -0.070, 0.38, -0.088, 0.55, -0.078, 0.72, -0.046, 0.84, -0.025, 0.9, -0.025),
        Wide = new(0, 0.002, 0.03, 0.016, 0.1, 0.032, 0.22, 0.044, 0.4, 0.047, 0.6, 0.036, 0.78, 0.017, 0.86, 0.008, 0.89, 0),
        Keel = 1.2, Rows = 12,
        Back = 0x2F5F58, Flank = 0xDCDCC4, Belly = 0xF4F5F2, BackTo = 0.40, Blend = 0.16,
        Scales = 0.0050, Eye = (0.070, 0.12, 0.0235), Gill = 0.205,
        More = (m, hull, _) =>
        {
            if (m.Lod > 0) return;
            // A row of dark spots down the side.
            m.Begin(Medieval.KitMaterial.Skin);
            for (int i = 0; i < 14; i++)
            {
                int side = (i & 1) == 0 ? 1 : -1;
                float s = 0.25f + 0.075f * (i / 2), h = 0.30f;
                m.Patch(hull.On(s, h, side) + hull.Normal(s, h, side) * (0.0022f * hull.Length), hull.Normal(s, h, side), Vector3.UnitZ,
                        0.0085f * hull.Length, 0.0075f * hull.Length, 5);
            }
            m.Paint(Hex(0x2B4A4C));
        }
    };
}
