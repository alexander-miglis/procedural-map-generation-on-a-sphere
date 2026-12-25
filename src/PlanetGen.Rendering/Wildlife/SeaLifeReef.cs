using System.Numerics;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Fish of coral reefs.</summary>
internal static class SeaLifeReef
{
    public static Fish? Of(Species species, int who) => species switch
    {
        Species.Clownfish => Clownfish(who),
        Species.Angelfish => who == 3 ? YoungAngelfish() : Angelfish(who),
        Species.Butterflyfish => Butterflyfish(),
        Species.Parrotfish => Parrotfish(who),
        Species.BlueTang => BlueTang(),
        Species.Snapper => Snapper(),
        Species.Grouper => Grouper(who),
        Species.Lionfish => Lionfish(),
        Species.Pufferfish => Pufferfish(),
        Species.MorayEel => MorayEel(who),
        Species.Barracuda => Barracuda(),
        _ => null
    };

    private static Fish Clownfish(int who) => new()
    {
        Length = 0.105,
        Top = new(0, 0.002, 0.02, 0.040, 0.08, 0.092, 0.2, 0.158, 0.38, 0.196, 0.55, 0.176, 0.7, 0.118, 0.8, 0.078, 0.88, 0.074),
        Bottom = new(0, -0.012, 0.02, -0.046, 0.08, -0.092, 0.2, -0.150, 0.38, -0.190, 0.55, -0.172, 0.7, -0.112, 0.8, -0.074, 0.88, -0.070),
        Wide = new(0, 0.010, 0.03, 0.038, 0.1, 0.070, 0.22, 0.092, 0.4, 0.094, 0.58, 0.070, 0.75, 0.036, 0.82, 0.020, 0.87, 0),
        Stock = 0.81, Rows = 13, Sides = 10,
        Stations = [0.03, 0.08, 0.13, 0.164, 0.175, 0.235, 0.246, 0.34, 0.432, 0.443, 0.507, 0.518, 0.63, 0.748, 0.759, 0.791, 0.802],
        FarStations = [0.08, 0.175, 0.235, 0.34, 0.443, 0.507, 0.63, 0.759, 0.791],
        LastStations = [0.11, 0.205, 0.30, 0.40, 0.475, 0.55, 0.68, 0.775],
        // The first bar follows the gill cover, the middle one bulges forward.
        Skew = (s, h) => s < 0.3f ? (0.012f * h - 0.022f * h * h) * Smooth(0, 0.16f, s) : -0.040f * MathF.Exp(-7 * (h + 0.05f) * (h + 0.05f)) * Smooth(0.33f, 0.43f, s) * Smooth(0.70f, 0.52f, s),
        Back = 0xE2620F, Flank = 0xF0761A, Belly = 0xF28F35, BackTo = 0.6, Blend = 0.4,
        Fins = 0xEE7418, FinTips = 0xF08A30, Scales = 0.0021, Iris = 0xD9762A, Pupil = 0.62,
        Eye = (0.095, 0.24, 0.030), Mouth = (0.045, -0.022, 0.006), Gill = 0, Lips = 0xD9691A,
        Median =
        [
            new(0.25, 0.76, new(0, 0.040, 0.15, 0.085, 0.35, 0.090, 0.52, 0.062, 0.75, 0.110, 0.92, 0.095, 1, 0.045)) { Lean = 0.45, Columns = 13, Rim = 0x15100E, RimFrom = 0.80 },
            new(0.55, 0.76, new(0, 0.050, 0.3, 0.095, 0.75, 0.100, 1, 0.045)) { Lean = 0.6, Columns = 7, Below = true, Rim = 0x15100E, RimFrom = 0.80 }
        ],
        Pectoral = new(0.27, -0.20, 0.17, 0.155) { Out = 55, Droop = 6, Shape = Paddle.Fan, Row = 30, Strokes = 2, Rim = 0x15100E, RimFrom = 0.82 },
        Pelvic = new(0.28, -0.88, 0.13, 0.085) { Out = 14, Droop = 40, Shape = Paddle.Fan, Columns = 5, Rim = 0x15100E, RimFrom = 0.82 },
        Caudal = new(0.115, -0.0) { Round = 0.045, Flare = 0.8, Columns = 9, Rim = 0x15100E, RimFrom = 0.80 },
        Swing = 0.075, Head = 0.35, Bends = 0.05, Waves = 0.8, Reach = 0.45,
        Marks = (m, _) =>
        {
            // Three white bars with black edges.
            foreach (var (from, to) in (ReadOnlySpan<(float, float)>)[(0.175f, 0.235f), (0.443f, 0.507f), (0.759f, 0.791f)])
            {
                if (m.Lod == 0) m.Paint(Hex(0x17100E), p => p.Row > from - 0.011f && p.Row < to + 0.011f);
                m.Paint(Hex(0xF8F5EE), p => p.Row > from && p.Row < to);
            }
        }
    };

    private static Fish BlueTang() => new()
    {
        Length = 0.26,
        Top = new(0, 0.004, 0.02, 0.036, 0.07, 0.100, 0.16, 0.180, 0.32, 0.235, 0.5, 0.222, 0.66, 0.145, 0.78, 0.062, 0.88, 0.052),
        Bottom = new(0, -0.014, 0.02, -0.036, 0.07, -0.080, 0.16, -0.150, 0.32, -0.215, 0.5, -0.210, 0.66, -0.138, 0.78, -0.058, 0.88, -0.048),
        Wide = new(0, 0.008, 0.03, 0.024, 0.1, 0.048, 0.24, 0.066, 0.42, 0.066, 0.6, 0.048, 0.76, 0.022, 0.82, 0.014, 0.87, 0),
        Ridge = 1.25, Keel = 1.25, Stock = 0.815, Rows = 16, Sides = 14,
        Back = 0x1236B0, Flank = 0x1D4BD2, Belly = 0x2E62DC, Blend = 0.5,
        Fins = 0x1B44C4, FinTips = 0x2A58D0, Scales = 0.002, Iris = 0x26324A, Pupil = 0.6,
        Eye = (0.135, 0.42, 0.0215), Mouth = (0.022, -0.012, 0.005), Gill = 0.215,
        Median =
        [
            new(0.17, 0.75, new(0, 0.030, 0.1, 0.055, 0.6, 0.072, 0.9, 0.068, 1, 0.025)) { Lean = 0.6, Columns = 13, Rim = 0x0B0F1E, RimFrom = 0.84 },
            new(0.42, 0.75, new(0, 0.025, 0.12, 0.050, 0.6, 0.064, 0.9, 0.060, 1, 0.022)) { Lean = 0.6, Columns = 9, Below = true, Rim = 0x0B0F1E, RimFrom = 0.84 }
        ],
        Pectoral = new(0.245, -0.12, 0.14, 0.095) { Out = 50, Droop = 4, Shape = Paddle.Leaf, Row = 34, Strokes = 2, Level = 20, Root = 0x1B44C4, Tip = 0xE9C22A },
        Pelvic = new(0.27, -0.92, 0.10, 0.035) { Out = 10, Droop = 26, Shape = Paddle.Leaf, Columns = 4 },
        Caudal = new(0.150, 0.045) { Bay = 1.6, Columns = 11, Flare = 0.75, Root = 0xF2C81E, Tip = 0xF6D437 },
        Swing = 0.07, Head = 0.12, Bends = 0.35, Waves = 0.8, Reach = 0.5,
        Marks = (m, _) =>
        {
            // The painter's palette: black from the eye along the back, round a blue thumb hole, to the tail.
            float High(Spot p) => p.P.Y / 0.26f;
            float Black(Spot p)
            {
                float s = p.S, h = High(p);
                float upper = 0.02f + 0.155f * Smooth(0.10f, 0.32f, s) - 0.135f * Smooth(0.52f, 0.80f, s);
                float lower = 0.095f - 0.17f * Smooth(0.20f, 0.42f, s) + 0.055f * Smooth(0.55f, 0.80f, s);
                float hole = (s - 0.405f) * (s - 0.405f) / 0.0150f + (h - 0.055f) * (h - 0.055f) / 0.0030f - 1;
                return MathF.Min(MathF.Min(upper + 0.012f - h, h - lower), MathF.Min(0.055f * hole, s - 0.145f));
            }
            if (m.Lod == 0) m.Patch(Black, Hex(0x090B16));
            else if (m.Lod == 2) m.Paint(Hex(0x090B16), p => p.S is > 0.2f and < 0.8f && MathF.Abs(p.H) < 0.8f && (p.H > 0.1f || p.S > 0.45f));
            // The wedge of yellow that runs into the tail.
            m.Patch(p => p.S - 0.775f - 0.9f * MathF.Abs(High(p)), Hex(0xF2C81E), p => p.S > 0.7f);
        },
        More = (m, hull, _) =>
        {
            // With fewer corners the palette is laid on: one arm over the thumb hole and one under it.
            if (m.Lod != 1) return;
            Inlay.Stripe(m, hull, new Line(0.195, 0.48, 0.25, 0.52, 0.32, 0.60, 0.405, 0.64, 0.5, 0.62, 0.56, 0.59, 0.65, 0.56, 0.78, 0.50), 0.19f, 0.775f,
                         new Line(0, 0.004, 0.1, 0.036, 0.22, 0.045, 0.36, 0.038, 0.53, 0.048, 0.63, 0.062, 0.79, 0.045, 1, 0.022), Hex(0x090B16), 14);
            Inlay.Stripe(m, hull, new Line(0.30, 0.10, 0.35, -0.06, 0.42, -0.17, 0.5, -0.13, 0.56, -0.06, 0.65, -0.05, 0.78, 0), 0.30f, 0.775f,
                         new Line(0, 0.003, 0.1, 0.020, 0.25, 0.037, 0.42, 0.048, 0.55, 0.060, 0.74, 0.048, 1, 0.022), Hex(0x090B16), 12);
        }
    };

    /// <summary>The emperor among them.</summary>
    private static Fish Angelfish(int who) => new()
    {
        Length = 0.36,
        Top = new(0, 0.002, 0.02, 0.028, 0.07, 0.086, 0.16, 0.176, 0.32, 0.252, 0.5, 0.250, 0.66, 0.185, 0.78, 0.088, 0.88, 0.072),
        Bottom = new(0, -0.012, 0.02, -0.032, 0.07, -0.076, 0.16, -0.150, 0.32, -0.225, 0.5, -0.232, 0.66, -0.176, 0.78, -0.082, 0.88, -0.066),
        Wide = new(0, 0.008, 0.03, 0.024, 0.1, 0.050, 0.24, 0.068, 0.42, 0.068, 0.6, 0.050, 0.76, 0.024, 0.83, 0.015, 0.87, 0),
        Ridge = 1.25, Keel = 1.25, Stock = 0.82, Rows = 15, Sides = 14,
        FarStations = [0.05, 0.095, 0.165, 0.180, 0.235, 0.30, 0.42, 0.55, 0.68], LastStations = [0.05, 0.13, 0.20, 0.27, 0.42, 0.62],
        Skew = (s, h) => -0.022f * h * Smooth(0, 0.09f, s) * Smooth(0.4f, 0.3f, s),
        Back = 0x2A46A4, Flank = 0x2E50B4, Belly = 0x26408F, Blend = 0.5,
        Fins = 0x2C4AA8, FinTips = 0x3E66C4, Scales = 0.0042, Iris = 0x2A2A3C, Pupil = 0.55,
        Eye = (0.135, 0.42, 0.0195), Mouth = (0.028, -0.010, 0.0055), Lips = 0xF2EFE2, Gill = 0,
        Median =
        [
            new(0.23, 0.80, new(0, 0.030, 0.1, 0.046, 0.55, 0.058, 0.82, 0.100, 1, 0.055)) { Lean = 0.75, Columns = 13, Root = 0x2E50B4, Tip = 0x7FA8DC },
            new(0.48, 0.79, new(0, 0.030, 0.15, 0.052, 0.55, 0.066, 0.82, 0.092, 1, 0.050)) { Lean = 0.75, Columns = 9, Below = true, Root = 0x22397F, Tip = 0x5B8FD6 }
        ],
        Pectoral = new(0.27, -0.10, 0.13, 0.095) { Out = 50, Droop = 4, Shape = Paddle.Fan, Row = 34, Strokes = 2, Level = 15, Columns = 5, Root = 0x1A2348, Tip = 0x39539C },
        Pelvic = new(0.29, -0.92, 0.14, 0.045) { Out = 10, Droop = 34, Shape = Paddle.Leaf, Columns = 4, Root = 0x22397F, Tip = 0x4B7CCB },
        Caudal = new(0.115, 0) { Round = 0.03, Flare = 0.85, Columns = 9, Root = 0xF0B81C, Tip = 0xF6C836 },
        Swing = 0.055, Head = 0.12, Bends = 0.35, Waves = 0.8, Reach = 0.45,
        Marks = (m, _) =>
        {
            float High(Spot p) => p.P.Y / 0.36f;
            // A white face, a black mask over the eye and a black saddle behind the gills, both edged with blue.
            if (m.Lod > 0)
            {
                m.Paint(Hex(0xE9E6D6), p => p.Row < 0.095f);
                m.Paint(Hex(0x0C0F1E), p => p.Row is > 0.095f and < 0.165f);
                m.Paint(Hex(0x3E78E0), p => p.Row is > 0.165f and < 0.180f);
                m.Paint(Hex(0x0E1430), p => p.Row is > 0.235f and < 0.30f && p.H < 0.35f);
                return;
            }
            m.Patch(p => 0.105f - p.S - 0.10f * High(p), Hex(0xE9E6D6));
            float Mask(Spot p) => p.S - 0.135f + 0.10f * High(p) - 0.12f * MathF.Max(0, High(p) - 0.04f);
            m.Band(Mask, -0.037f, 0.039f, Hex(0x3E78E0), p => MathF.Abs(Mask(p)) < 0.08f && High(p) > -0.10f);
            m.Band(Mask, -0.027f, 0.029f, Hex(0x0C0F1E), p => MathF.Abs(Mask(p)) < 0.08f && High(p) > -0.10f);
            float Saddle(Spot p) => p.S - 0.262f - 0.06f * High(p) - 0.5f * High(p) * High(p);
            m.Patch(p => MathF.Min(0.038f - MathF.Abs(Saddle(p)), 0.4f * (0.07f - High(p))), Hex(0x0E1430));
        },
        More = (m, hull, _) =>
        {
            // Yellow stripes that climb towards the tail.
            int count = m.Lod == 0 ? 11 : 5;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count, high = 0.90f - 1.66f * t, from = 0.32f + 0.07f * MathF.Abs(high) * (high > 0 ? 1 : 0.2f);
                double thick = m.Lod == 0 ? 0.0052 : 0.010;
                Inlay.Stripe(m, hull, new Line(0.3, high * 0.92, 0.55, high * 0.97 + 0.10, 0.8, high * 0.86 + 0.10), from, 0.80f,
                             new Line(0, thick * 0.5, 0.2, thick, 0.8, thick * 0.8, 1, thick * 0.4), Hex(who == 2 ? 0xE9BE3Au : 0xF0C62Eu), 7);
            }
        }
    };

    /// <summary>A young emperor looks nothing like its parents: white rings on midnight blue.</summary>
    private static Fish YoungAngelfish() => Angelfish(1) with
    {
        Back = 0x101B52, Flank = 0x122062, Belly = 0x101B52, Fins = 0x122062, FinTips = 0x4C7ACB, More = null, FarStations = null, LastStations = null, Skew = null,
        Caudal = new(0.10, 0) { Round = 0.03, Flare = 0.85, Columns = 9, Root = 0x8FB4E8, Tip = 0xD9E6F6 },
        Marks = (m, _) =>
        {
            float Ring(Spot p) => new Vector2(p.S - 0.70f, p.P.Y / 0.36f).Length();
            for (int i = 0; i < 5; i++)
            {
                float r = 0.05f + 0.105f * i;
                m.Band(Ring, r, r + 0.021f, Hex(i % 2 == 0 ? 0xF1F4FAu : 0x5C95E6u), p => MathF.Abs(Ring(p) - r) < 0.12f);
            }
        }
    };

    private static Fish Butterflyfish() => new()
    {
        Length = 0.18,
        Top = new(0, 0.004, 0.03, 0.014, 0.08, 0.052, 0.16, 0.150, 0.3, 0.250, 0.48, 0.262, 0.66, 0.190, 0.78, 0.078, 0.88, 0.060),
        Bottom = new(0, -0.012, 0.03, -0.024, 0.08, -0.060, 0.16, -0.128, 0.3, -0.216, 0.48, -0.236, 0.66, -0.170, 0.78, -0.070, 0.88, -0.054),
        Wide = new(0, 0.007, 0.04, 0.016, 0.1, 0.038, 0.24, 0.056, 0.42, 0.056, 0.6, 0.042, 0.76, 0.020, 0.83, 0.013, 0.87, 0),
        Ridge = 1.25, Keel = 1.25, Stock = 0.82, Sides = 10,
        Stations = [0.03, 0.065, 0.105, 0.165, 0.23, 0.32, 0.42, 0.52, 0.62, 0.70, 0.745],
        FarStations = [0.06, 0.105, 0.165, 0.30, 0.45, 0.62, 0.72],
        // The bar over the eye leans forward to the nape.
        Skew = (s, h) => 0.045f * h * Smooth(0.03f, 0.10f, s) * Smooth(0.30f, 0.17f, s),
        Back = 0xF2C21C, Flank = 0xF6E9BE, Belly = 0xF8F4E4, BackTo = 0.42, BellyFrom = -0.55, Blend = 0.35,
        Fins = 0xF2C01E, FinTips = 0xF6D03C, Scales = 0.0042, Iris = 0x1A1614, Pupil = 0.62,
        Eye = (0.137, 0.26, 0.026), Mouth = (0.022, -0.007, 0.004), Gill = 0,
        Median =
        [
            new(0.23, 0.78, new(0, 0.045, 0.2, 0.066, 0.6, 0.072, 0.88, 0.090, 1, 0.040)) { Lean = 0.65, Columns = 11, Rim = 0x1C1814, RimFrom = 0.90 },
            new(0.48, 0.77, new(0, 0.045, 0.2, 0.066, 0.6, 0.076, 0.88, 0.080, 1, 0.035)) { Lean = 0.65, Columns = 7, Below = true, Rim = 0x1C1814, RimFrom = 0.92 }
        ],
        Pectoral = new(0.27, -0.12, 0.14, 0.085) { Out = 48, Droop = 4, Shape = Paddle.Leaf, Row = 30, Strokes = 2, Columns = 4, Rows = 3, Root = 0xEFE2B4, Tip = 0xF4EED6 },
        Pelvic = new(0.29, -0.92, 0.12, 0.042) { Out = 10, Droop = 34, Shape = Paddle.Leaf, Columns = 3, Rows = 3, Root = 0xF4EED6, Tip = 0xF6F1DE },
        Caudal = new(0.105, 0.012) { Bay = 1.6, Flare = 0.85, Columns = 7, Rim = 0xF3EFE4, RimFrom = 0.78 },
        Swing = 0.055, Bends = 0.35, Waves = 0.8, Reach = 0.42,
        Marks = (m, _) => m.Paint(Hex(0x17130F), p => p.Row is > 0.105f and < 0.165f || (p.Row > 0.745f && m.Lod == 0)),
        More = (m, hull, _) =>
        {
            // Two sets of thin lines that meet at right angles.
            if (m.Lod > 0) return;
            for (int i = 0; i < 4; i++)
                Inlay.Stripe(m, hull, new Line(0.24, 0.30 + 0.16 * i, 0.52, 0.86 + 0.04 * i), 0.235f, 0.33f + 0.03f * (3 - i), new Line(0, 0.0036, 1, 0.0022), Hex(0x4A4438), 3);
            for (int i = 0; i < 4; i++)
                Inlay.Stripe(m, hull, new Line(0.24, 0.12 - 0.20 * i, 0.72, 0.62 - 0.40 * i), 0.24f, 0.70f, new Line(0, 0.0022, 0.3, 0.0036, 1, 0.0018), Hex(0x4A4438), 5);
        }
    };

    private static Fish Parrotfish(int who)
    {
        // Females are brick red and grey, males turquoise and pink.
        bool male = who == 1;
        const uint pink = 0xE8788A;
        return new Fish
        {
            Length = male ? 0.55 : 0.46,
            Top = new(0, 0.012, 0.012, 0.040, 0.05, 0.078, 0.12, 0.120, 0.24, 0.156, 0.4, 0.164, 0.56, 0.138, 0.7, 0.086, 0.8, 0.056, 0.89, 0.056),
            Bottom = new(0, -0.016, 0.012, -0.042, 0.05, -0.070, 0.12, -0.100, 0.24, -0.138, 0.4, -0.150, 0.56, -0.126, 0.7, -0.076, 0.8, -0.050, 0.89, -0.050),
            Wide = new(0, 0.012, 0.015, 0.030, 0.06, 0.050, 0.14, 0.068, 0.26, 0.078, 0.42, 0.078, 0.58, 0.058, 0.75, 0.030, 0.83, 0.017, 0.88, 0),
            Ridge = 1.05, Stock = 0.835, Rows = 16, Sides = 12,
            Back = male ? 0x1E8C8Au : 0x7A4038u, Flank = male ? 0x35B4A2u : 0xA85A4Cu, Belly = male ? 0x7ED0B8u : 0xC9A296u, BackTo = 0.5, Blend = 0.4,
            Fins = male ? 0x2FA8A6u : 0x9A4C40u, FinTips = male ? pink : 0xC08072, Scales = 0.021, Iris = male ? 0xE8A050u : 0xC87848u, Pupil = 0.5,
            Eye = (0.125, 0.50, 0.0145), Mouth = (0.026, -0.008, 0.0035), Gill = 0.225,
            Median =
            [
                new(0.23, 0.79, new(0, 0.036, 0.1, 0.054, 0.8, 0.056, 1, 0.026)) { Lean = 0.55, Columns = 13, Rim = male ? 0x2B66C6u : null, RimFrom = 0.82, Root = male ? 0xDE7488u : null, Tip = male ? 0xE88E9Au : null },
                new(0.53, 0.79, new(0, 0.034, 0.2, 0.050, 0.8, 0.050, 1, 0.022)) { Lean = 0.6, Columns = 8, Below = true, Rim = male ? 0x2B66C6u : null, RimFrom = 0.82, Root = male ? 0xDE7488u : null, Tip = male ? 0xE88E9Au : null }
            ],
            Pectoral = new(0.255, -0.02, 0.15, 0.115) { Out = 62, Droop = 2, Shape = Paddle.Leaf, Row = 42, Strokes = 2, Level = 30, Root = male ? pink : null, Tip = male ? 0x38A0BCu : null },
            Pelvic = new(0.27, -0.90, 0.10, 0.045) { Out = 12, Droop = 28, Shape = Paddle.Leaf, Columns = 4 },
            Caudal = male ? new(0.125, 0.050) { Bay = 2.0, Flare = 0.75, Columns = 11, Root = 0x2FA8A6, Tip = pink, Rim = 0x2B66C6, RimFrom = 0.88 }
                          : new(0.105, 0.0) { Round = 0.01, Flare = 0.85, Columns = 9 },
            Swing = 0.045, Bends = 0.5, Reach = 0.4,
            Marks = (m, _) =>
            {
                // Its teeth have grown together to a beak.
                m.Patch(p => 0.021f - p.S, Hex(male ? 0x9FD8CCu : 0xE8DCC8u));
                if (male) m.Paint((p, c) => Mix(c, Hex(0xE9C25A), 0.5f * Smooth(0.13f, 0.05f, MathF.Abs(p.S - 0.42f)) * Smooth(0.6f, 0.1f, MathF.Abs(p.H + 0.1f))));
            },
            More = (m, hull, _) =>
            {
                // A pink stripe from the beak past the eye, and one along the jaw.
                if (male)
                {
                    Inlay.Stripe(m, hull, new Line(0.02, 0.30, 0.08, 0.26, 0.13, 0.37, 0.205, 0.40), 0.036f, 0.200f, new Line(0, 0.0035, 0.3, 0.0062, 0.8, 0.0055, 1, 0.0018), Hex(pink), 9);
                    Inlay.Stripe(m, hull, new Line(0.02, -0.42, 0.10, -0.40, 0.19, -0.22), 0.028f, 0.185f, new Line(0, 0.0025, 0.4, 0.0048, 1, 0.0014), Hex(pink), 8);
                }
                else
                    Inlay.Spots(m, hull, 26, 0.017f, Hex(0xDCC2B4), (s, h) => MathF.Abs(h) < 0.7f && s is > 0.3f and < 0.78f ? 1 : 0, 3, 6, 0.4f);
            }
        };
    }

    /// <summary>The blue-striped one, that hangs over reefs in shoals.</summary>
    private static Fish Snapper() => new()
    {
        Length = 0.32,
        Top = new(0, 0.000, 0.02, 0.022, 0.08, 0.070, 0.18, 0.126, 0.32, 0.156, 0.48, 0.138, 0.66, 0.084, 0.8, 0.044, 0.89, 0.044),
        Bottom = new(0, -0.016, 0.02, -0.034, 0.08, -0.062, 0.18, -0.092, 0.32, -0.116, 0.48, -0.112, 0.66, -0.068, 0.8, -0.038, 0.89, -0.038),
        Wide = new(0, 0.008, 0.03, 0.024, 0.1, 0.046, 0.22, 0.062, 0.38, 0.064, 0.56, 0.048, 0.76, 0.022, 0.84, 0.012, 0.88, 0),
        Stock = 0.845, Rows = 14, Sides = 12,
        Back = 0xD9A21A, Flank = 0xF2C424, Belly = 0xF5EEDC, BackTo = 0.6, BellyFrom = -0.48, Blend = 0.28,
        Fins = 0xECBC26, FinTips = 0xF2CC48, Scales = 0.0058, Iris = 0xE8D67A, Pupil = 0.6,
        Eye = (0.115, 0.32, 0.0225), Mouth = (0.076, -0.030, 0.0038), Gill = 0.235,
        Median =
        [
            new(0.27, 0.73, new(0, 0.040, 0.18, 0.078, 0.5, 0.055, 0.75, 0.062, 1, 0.024)) { Lean = 0.45, Spines = 8, Notch = 0.18 },
            new(0.60, 0.72, new(0, 0.045, 0.3, 0.068, 1, 0.024)) { Lean = 0.6, Columns = 6, Below = true }
        ],
        Pectoral = new(0.255, -0.35, 0.16, 0.055) { Out = 32, Droop = 8, Shape = Paddle.Sickle, Row = 12, Columns = 5, Rows = 3, Root = 0xF0D884, Tip = 0xF4E8B4 },
        Pelvic = new(0.29, -0.90, 0.11, 0.045) { Out = 14, Droop = 28, Shape = Paddle.Leaf, Columns = 4, Rows = 3 },
        Caudal = new(0.105, 0.045) { Bay = 1.35, Flare = 0.85, Columns = 9 },
        Swing = 0.085, Bends = 0.2, Reach = 0.62,
        More = (m, hull, _) =>
        {
            for (int i = 0; i < 4; i++)
            {
                double high = 0.62 - 0.30 * i;
                Inlay.Stripe(m, hull, new Line(0.1, high * 0.8 + 0.02, 0.3, high, 0.8, high * 0.9 + 0.12), 0.232f, i == 3 ? 0.70f : 0.80f,
                             new Line(0, 0.004, 0.15, 0.0095, 0.7, 0.0075, 1, 0.003), Hex(0x4F93D8), 8);
            }
        }
    };

    private static Fish Grouper(int who) => new()
    {
        Length = 1.1,
        Top = new(0, 0.000, 0.015, 0.024, 0.06, 0.056, 0.14, 0.100, 0.26, 0.142, 0.4, 0.150, 0.56, 0.130, 0.7, 0.090, 0.8, 0.066, 0.89, 0.066),
        Bottom = new(0, -0.030, 0.015, -0.052, 0.06, -0.080, 0.14, -0.112, 0.26, -0.140, 0.4, -0.144, 0.56, -0.120, 0.7, -0.080, 0.8, -0.058, 0.89, -0.058),
        Wide = new(0, 0.022, 0.015, 0.042, 0.07, 0.068, 0.16, 0.088, 0.28, 0.096, 0.44, 0.088, 0.6, 0.064, 0.76, 0.034, 0.84, 0.020, 0.88, 0),
        Ridge = 1, Keel = 0.95, Stock = 0.84, Rows = 18, Sides = 14,
        Back = who == 2 ? 0x6E3A28u : 0x5A4632u, Flank = who == 2 ? 0x9A5A40u : 0x866C4Cu, Belly = who == 2 ? 0xC49A80u : 0xB9A482u, Blend = 0.45,
        Fins = who == 2 ? 0x7A4430u : 0x664F38u, FinTips = who == 2 ? 0x9C6248u : 0x84694Au, Scales = 0.0085, Iris = 0xB07C3A, Pupil = 0.5,
        Eye = (0.115, 0.55, 0.0145), Mouth = (0.115, -0.050, 0.0065), Lips = 0xA08A68, Gill = 0.265,
        Median =
        [
            new(0.27, 0.78, new(0, 0.030, 0.12, 0.066, 0.5, 0.054, 0.8, 0.078, 1, 0.040)) { Lean = 0.45, Spines = 11, Notch = 0.24 },
            new(0.60, 0.76, new(0, 0.036, 0.35, 0.074, 0.75, 0.074, 1, 0.034)) { Lean = 0.6, Columns = 8, Below = true }
        ],
        Pectoral = new(0.285, -0.35, 0.135, 0.120) { Out = 44, Droop = 8, Shape = Paddle.Fan, Row = 18 },
        Pelvic = new(0.285, -0.90, 0.11, 0.060) { Out = 16, Droop = 28, Shape = Paddle.Leaf, Columns = 5 },
        Caudal = new(0.105, 0) { Round = 0.045, Flare = 0.8, Columns = 11 },
        Swing = 0.07, Bends = 0.3, Reach = 0.5,
        Marks = (m, _) =>
        {
            // Broad smoky bands and pale clouds.
            m.Paint((p, c) => Dim(c, 1.30f - 0.62f * Smooth(0.25f, 0.75f, Noise(p.P * 11 + new Vector3(3)))));
            m.Paint((p, c) => Dim(c, 1 - 0.32f * Smooth(0.2f, 0.9f, MathF.Sin(p.S * 34 + 1.5f * p.H)) * Smooth(-0.7f, 0, p.H)), p => p.S > 0.15f);
        },
        More = (m, hull, _) => Inlay.Spots(m, hull, 150, 0.0070f, Hex(who == 2 ? 0x4A2218u : 0x3E2E20u), (s, h) => h > -0.6f && s is > 0.13f and < 0.8f ? 1 : 0, 2, 5, 0.6f)
    };

    private static Fish Lionfish() => new()
    {
        Length = 0.36,
        Top = new(0, 0.006, 0.02, 0.034, 0.07, 0.072, 0.15, 0.108, 0.28, 0.122, 0.42, 0.110, 0.56, 0.080, 0.66, 0.052, 0.72, 0.042, 0.82, 0.042),
        Bottom = new(0, -0.018, 0.02, -0.046, 0.07, -0.078, 0.15, -0.100, 0.28, -0.112, 0.42, -0.106, 0.56, -0.072, 0.66, -0.044, 0.72, -0.036, 0.82, -0.036),
        Wide = new(0, 0.014, 0.02, 0.036, 0.08, 0.062, 0.18, 0.076, 0.32, 0.070, 0.48, 0.048, 0.66, 0.022, 0.76, 0.014, 0.8, 0),
        Stock = 0.755, Sides = 10,
        Stations = [0.03, 0.05, 0.075, 0.09, 0.115, 0.135, 0.17, 0.185, 0.225, 0.245, 0.29, 0.31, 0.355, 0.375, 0.42, 0.44, 0.485, 0.505, 0.55, 0.57, 0.62, 0.645, 0.69],
        FarStations = [0.05, 0.085, 0.125, 0.165, 0.21, 0.25, 0.30, 0.35, 0.40, 0.45, 0.51, 0.56, 0.62],
        LastStations = [0.05, 0.10, 0.17, 0.24, 0.32, 0.41, 0.52, 0.64],
        Skew = (s, h) => 0.018f * h * h * Smooth(0.02f, 0.1f, s) + 0.012f * MathF.Sin(s * 40) * h * Smooth(0.05f, 0.15f, s),
        Back = 0x8E3A26, Flank = 0x9E4630, Belly = 0xB0644C, Blend = 0.5,
        Fins = 0x7E3424, FinTips = 0x9A4632, Scales = 0.0034, Iris = 0x8A3E28, Pupil = 0.5,
        Eye = (0.095, 0.55, 0.018), Mouth = (0.055, -0.026, 0.0055), Lips = 0xB8745C, Gill = 0,
        Median =
        [
            // Long single spines, the membrane only at their feet.
            new(0.19, 0.50, new(0, 0.18, 0.15, 0.27, 0.5, 0.29, 0.85, 0.20, 1, 0.12)) { Lean = 0.40, Spines = 11, Notch = 0.80, Root = 0x9C4630, Tip = 0xD9B09A, Thick = 0.005 },
            new(0.53, 0.68, new(0, 0.11, 0.35, 0.17, 0.75, 0.145, 1, 0.06)) { Lean = 0.65, Columns = 7, Root = 0xA85A42, Tip = 0xD8B8A4 },
            new(0.52, 0.67, new(0, 0.09, 0.35, 0.15, 0.75, 0.130, 1, 0.05)) { Lean = 0.65, Columns = 7, Below = true, Root = 0xA85A42, Tip = 0xD8B8A4 }
        ],
        Pectoral = new(0.235, -0.18, 0.46, 0.50)
        {
            Out = 58, Droop = -4, Shape = new(0, 0.16, 0.4, 0.62, 1, 1.35), Notch = 0.40, Columns = 13, Rows = 7, Blunt = 0.30, Row = 10, Level = 10, Thick = 0.004,
            Marks = m =>
            {
                if (m.Lod == 0) m.Paint(Hex(0xEBD3C2), p => ((int)(p.H * 6) & 1) == 1);
                else m.Paint((p, c) => Mix(c, Hex(0xEBD3C2), 0.15f + 0.45f * p.H));
            }
        },
        Pelvic = new(0.26, -0.90, 0.20, 0.10) { Out = 18, Droop = 40, Shape = Paddle.Leaf, Columns = 5, Root = 0x7E3424, Tip = 0xC08A74 },
        Caudal = new(0.115, 0) { Round = 0.045, Flare = 0.8, Columns = 9, Root = 0xB8705A, Tip = 0xE0C8B8 },
        Swing = 0.045, Bends = 0.35, Reach = 0.3,
        Marks = (m, _) =>
        {
            // Every other pair of rows holds a white bar.
            float[] bars = m.Lod == 0 ? [0.03f, 0.05f, 0.075f, 0.09f, 0.115f, 0.135f, 0.17f, 0.185f, 0.225f, 0.245f, 0.29f, 0.31f, 0.355f, 0.375f, 0.42f, 0.44f, 0.485f, 0.505f, 0.55f, 0.57f, 0.62f, 0.645f]
                         : m.Lod == 1 ? [0.05f, 0.085f, 0.125f, 0.165f, 0.21f, 0.25f, 0.30f, 0.35f, 0.40f, 0.45f, 0.51f, 0.56f] : [0.09f, 0.11f, 0.23f, 0.25f, 0.40f, 0.42f, 0.63f, 0.65f];
            m.Paint(Hex(0xF0E2D4), p =>
            {
                for (int i = 0; i + 1 < bars.Length; i += 2)
                    if (p.Row > bars[i] && p.Row < bars[i + 1]) return true;
                return false;
            });
        },
        More = (m, hull, _) =>
        {
            if (m.Lod > 0) return;
            // Feelers over the eyes, and tassels round the mouth.
            m.Begin(Medieval.KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 brow = hull.On(0.085f, 0.85f, side), lip = hull.On(0.03f, -0.35f, side), chin = hull.On(0.045f, -0.85f, side);
                m.Spike(brow, brow + new Vector3(0.012f * side, 0.036f, 0.006f), 0.0022f);
                m.Spike(lip, lip + new Vector3(0.008f * side, -0.012f, 0.010f), 0.0022f);
                m.Spike(chin, chin + new Vector3(0.004f * side, -0.018f, 0.008f), 0.0022f);
            }
            m.Paint(Hex(0xB8664C));
        }
    };

    private static Fish Pufferfish() => new()
    {
        Length = 0.38,
        Top = new(0, 0.008, 0.015, 0.032, 0.06, 0.076, 0.15, 0.122, 0.3, 0.146, 0.45, 0.138, 0.6, 0.100, 0.72, 0.062, 0.8, 0.048, 0.89, 0.048),
        Bottom = new(0, -0.022, 0.015, -0.046, 0.06, -0.086, 0.15, -0.142, 0.3, -0.182, 0.45, -0.172, 0.6, -0.112, 0.72, -0.058, 0.8, -0.040, 0.89, -0.040),
        Wide = new(0, 0.014, 0.015, 0.034, 0.06, 0.074, 0.14, 0.114, 0.28, 0.140, 0.44, 0.128, 0.6, 0.080, 0.74, 0.038, 0.83, 0.020, 0.88, 0),
        Ridge = 0.9, Keel = 0.9, Stock = 0.84, Rows = 15, Sides = 14,
        Back = 0x7E6A34, Flank = 0xC9AE62, Belly = 0xF2EEE0, BackTo = 0.45, BellyFrom = -0.25, Blend = 0.22,
        Fins = 0xC0A45A, FinTips = 0xD6C088, Scales = 0, Iris = 0xD8A83C, Pupil = 0.5,
        Eye = (0.135, 0.62, 0.0265), Mouth = (0.026, -0.010, 0.008), Lips = 0xE6D6B0, Gill = 0,
        Median =
        [
            new(0.62, 0.70, new(0, 0.060, 0.5, 0.110, 1, 0.070)) { Lean = 0.5, Columns = 6, Scull = 0.35 },
            new(0.64, 0.71, new(0, 0.055, 0.5, 0.095, 1, 0.060)) { Lean = 0.5, Columns = 6, Scull = 0.35, Below = true }
        ],
        Pectoral = new(0.30, -0.10, 0.105, 0.125) { Out = 60, Droop = 0, Shape = Paddle.Fan, Row = 34, Strokes = 2, Level = 10 },
        Caudal = new(0.085, 0) { Round = 0.03, Flare = 0.9, Columns = 9 },
        Swing = 0.045, Bends = 0.55, Reach = 0.25,
        More = (m, hull, _) => Inlay.Spots(m, hull, 120, 0.0165f, Hex(0x3A2E18), (s, h) => h > -0.15f && s is > 0.05f and < 0.82f ? 1 - 0.35f * MathF.Max(0, -h) : 0, 4, 6, 0.6f)
    };

    private static Fish MorayEel(int who)
    {
        // The honeycomb kind, and the plain green one.
        bool comb = who != 2;
        return new Fish
        {
            Length = 1.5,
            Top = new(0, 0.012, 0.012, 0.019, 0.04, 0.026, 0.09, 0.044, 0.15, 0.050, 0.4, 0.044, 0.7, 0.030, 0.9, 0.015, 1, 0.003),
            Bottom = new(0, -0.022, 0.012, -0.027, 0.04, -0.031, 0.09, -0.038, 0.15, -0.046, 0.4, -0.040, 0.7, -0.026, 0.9, -0.013, 1, -0.003),
            Wide = new(0, 0.007, 0.012, 0.012, 0.04, 0.019, 0.09, 0.027, 0.15, 0.029, 0.4, 0.026, 0.7, 0.016, 0.9, 0.006, 0.98, 0.001, 1.0, 0),
            Ridge = 0.95, Keel = 0.95, Stock = 0.96, Rows = 26, Sides = 12,
            Back = comb ? 0xFFFFFFu : 0x4A5A20u, Flank = comb ? 0xFFFFFFu : 0x62742Au, Belly = comb ? 0xF4EEE0u : 0x7C8A3Eu,
            Fins = comb ? 0x8A6A3Cu : 0x566824u, FinTips = comb ? 0xD8C89Cu : 0x6E8030u, Scales = 0,
            Hide = comb ? Medieval.KitMaterial.FurGiraffe : Medieval.KitMaterial.Skin, Grain = comb ? 6.5 : 2, Iris = 0xD8CFA8, Pupil = 0.45,
            Eye = (0.038, 0.55, 0.0050), Gape = 0.048, Throat = comb ? 0xC9A9A0u : 0xB08C84u, Gill = 0,
            Median =
            [
                new(0.13, 0.985, new(0, 0.004, 0.08, 0.022, 0.5, 0.026, 0.9, 0.020, 1, 0.010)) { Lean = 0.5, Columns = 20, Rows = 2, Thick = 0.004 },
                new(0.42, 0.985, new(0, 0.004, 0.08, 0.014, 0.5, 0.018, 0.9, 0.016, 1, 0.010)) { Lean = 0.5, Columns = 13, Rows = 2, Below = true, Thick = 0.004 }
            ],
            Swing = 0.085, Head = 0.30, Bends = 0.03, Waves = 1.55, Reach = 0.45,
            Marks = (m, _) =>
            {
                if (!comb) m.Paint((p, c) => Dim(c, 1.15f - 0.3f * Noise(p.P * 14)));
            },
            More = (m, hull, _) =>
            {
                if (m.Lod > 0) return;
                Teeth(m, hull, 9, 0.0085f, 0.0016f, 0.62f);
                // The hole its gills open through.
                m.Begin(Medieval.KitMaterial.Skin);
                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    m.Patch(hull.On(0.125f, 0, side) + hull.Normal(0.125f, 0, side) * 0.003f, hull.Normal(0.125f, 0, side), Vector3.UnitZ, 0.010f, 0.007f, 6);
                m.Paint(Hex(0x1C1510));
            }
        };
    }

    /// <summary>Needles round the rim of an open mouth.</summary>
    /// <param name="count">On each jaw.</param>
    /// <param name="high">In lengths, as is how thick they are.</param>
    /// <param name="round">How far round the jaws towards the corners they stand, 0..1.</param>
    public static void Teeth(Flesh m, Hull hull, int count, float high, float thick, float round, uint ink = 0xEFE8D4, Func<int, float>? size = null)
    {
        m.Begin(Medieval.KitMaterial.Skin);
        for (int jaw = 0; jaw < 2; jaw++)
            for (int i = 0; i < count; i++)
            {
                float t = ((i + 0.5f) / count * 2 - 1) * round * 0.5f, turn = jaw == 0 ? t : t >= 0 ? 1 - t : -1 - t;
                Vector3 root = hull.Lip(turn == 0 ? 1e-4f : turn), tip = (jaw == 0 ? -1 : 1) * Vector3.UnitY;
                root = root with { X = root.X * 0.97f };
                float k = (size?.Invoke(i) ?? 1) * hull.Length;
                m.Spike(root - tip * (1.6f * thick * k), root + (tip * high + new Vector3(0, 0, -0.25f * high)) * k, thick * k);
            }
        m.Paint(Hex(ink));
    }

    private static Fish Barracuda() => new()
    {
        Length = 1.35,
        Top = new(0, -0.004, 0.02, 0.006, 0.08, 0.021, 0.15, 0.040, 0.26, 0.055, 0.42, 0.060, 0.6, 0.053, 0.75, 0.036, 0.85, 0.024, 0.92, 0.024),
        Bottom = new(0, -0.020, 0.02, -0.028, 0.08, -0.040, 0.15, -0.052, 0.26, -0.062, 0.42, -0.064, 0.6, -0.055, 0.75, -0.036, 0.85, -0.023, 0.92, -0.023),
        Wide = new(0, 0.006, 0.02, 0.013, 0.08, 0.023, 0.16, 0.034, 0.28, 0.043, 0.44, 0.046, 0.62, 0.038, 0.78, 0.021, 0.87, 0.010, 0.91, 0),
        Ridge = 0.95, Keel = 0.95, Stock = 0.875, Rows = 20, Sides = 12,
        Back = 0x4C5C60, Flank = 0xC3CCCC, Belly = 0xF0F1EC, BackTo = 0.46, BellyFrom = -0.5, Blend = 0.24,
        Fins = 0x3E474A, FinTips = 0x5B6568, Scales = 0.0085, Iris = 0xD6D2B4, Pupil = 0.5,
        Eye = (0.112, 0.42, 0.0125), Mouth = (0.100, -0.020, 0.0042), Lips = 0x8E9A9A, Gill = 0.225,
        Median =
        [
            new(0.415, 0.485, new(0, 0.040, 0.25, 0.070, 1, 0.012)) { Lean = 0.8, Spines = 4 },
            new(0.685, 0.765, new(0, 0.050, 0.25, 0.072, 0.7, 0.034, 1, 0.024)) { Lean = 0.8, Columns = 7, Tip = 0xB6BCB8 },
            new(0.690, 0.770, new(0, 0.048, 0.25, 0.068, 0.7, 0.032, 1, 0.022)) { Lean = 0.8, Columns = 7, Below = true, Tip = 0xB6BCB8 }
        ],
        Pectoral = new(0.245, -0.28, 0.080, 0.034) { Out = 24, Droop = 10, Shape = Paddle.Leaf },
        Pelvic = new(0.36, -0.88, 0.060, 0.028) { Out = 14, Droop = 24, Shape = Paddle.Leaf, Columns = 4 },
        Caudal = new(0.105, 0.075) { Bay = 1.25, Flare = 0.8, Columns = 11 },
        Swing = 0.07, Bends = 0.35, Reach = 0.75,
        More = (m, hull, _) =>
        {
            if (m.Lod > 0) return;
            // Dusky bars over the back, ink blots low on the flank, and the teeth.
            for (int i = 0; i < 15; i++) Inlay.Slits(m, hull, 1, 0.27f + 0.038f * i, 0, 0.18f, 0.80f, 0.0065f, Hex(0x66757A));
            Inlay.Spots(m, hull, 70, 0.010f, Hex(0x20282A), (s, h) => h is > -0.75f and < 0 && s is > 0.42f and < 0.85f ? 1 : 0, 6, 6, 0.7f);
            m.Begin(Medieval.KitMaterial.Skin);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int i = 0; i < 7; i++)
                {
                    float s = 0.008f + 0.012f * i, y = -0.012f - 0.008f * s / 0.1f, up = i % 2 == 0 ? 1 : -1;
                    float high = Math.Clamp((y - hull.Middle(s)) / ((y > hull.Middle(s) ? hull.Top[s] : -hull.Bottom[s]) - hull.Middle(s) * (y > hull.Middle(s) ? 1 : -1)), -0.9f, 0.9f);
                    Vector3 root = hull.On(s, high, side) + new Vector3(0.001f * side, -0.0025f * up * hull.Length, 0);
                    m.Spike(root, root + new Vector3(0, up * 0.0085f * hull.Length, 0), 0.0016f * hull.Length);
                }
            m.Paint(Hex(0xF2EEDF));
        }
    };
}
