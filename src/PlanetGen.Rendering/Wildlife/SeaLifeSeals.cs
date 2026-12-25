using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Seal and walrus: under water, asleep on the beach, and humping along on their bellies.</summary>
internal static class SeaLifeSeals
{
    public static bool Is(Species species) => species is Species.Seal or Species.Walrus;

    /// <summary>What a grown one covers in a cycle, in its own lengths.</summary>
    public static float Reach(Motion motion) => motion switch { Motion.Swim => 0.8f, Motion.Walk => 0.24f, _ => 0 };

    public static Fish Of(Species species, int who) => species == Species.Walrus ? Walrus(who) : Seal(who);

    public static KitMesh Draw(Species species, int who, int lod, Motion motion, float phase)
    {
        Fish f = Of(species, who);
        bool walrus = species == Species.Walrus;
        if (motion == Motion.Swim) return SeaLifeFish.Draw(species.ToString(), f with { Pectoral = f.Pectoral! with { Row = 16 } }, lod, phase);

        // On land it lies on its belly, the head up and the hind flippers off the ground.
        float length = (float)f.Length, turn = MathF.Tau * phase;
        bool walk = motion == Motion.Walk;
        float Spine(float s)
        {
            float head = (walrus ? 0.10f : 0.13f) * Smooth(0.30f, 0.02f, s), tail = (walk ? 0.02f : walrus ? 0.015f : 0.05f) * Smooth(0.72f, 1, s);
            if (!walk) return head * (1 + 0.05f * MathF.Sin(turn)) + tail;
            // The hump runs forward from the hips to the chest, and then the chest is thrown ahead.
            float hump = MathF.Max(0, MathF.Sin(turn + MathF.Tau * (0.85f * s - 0.1f)));
            return head * (1 + 0.35f * MathF.Sin(turn + 0.6f)) + tail + (walrus ? 0.045f : 0.062f) * hump * hump * Smooth(0.12f, 0.40f, s) * Smooth(0.98f, 0.72f, s);
        }
        var bend = new Wave(length, 0.5f, Spine, upright: true, skull: 0.075f);
        float under = (float)f.Bottom[0.42f] * length, breath = walk ? 0 : 0.012f * MathF.Sin(turn);
        // How far it lunges ahead of its even pace.
        float lunge = walk ? 0.03f * length * MathF.Sin(turn) : 0;
        Vector3 Rest(Vector3 p)
        {
            float s = 0.5f - p.Z / length, chest = Smooth(0.15f, 0.35f, s) * Smooth(0.75f, 0.5f, s);
            // The weight spreads the belly on the ground.
            float floor = under * 0.80f, low = floor - p.Y;
            if (low > 0) p = new Vector3(p.X * (1 + 0.2f * MathF.Min(low / length, 0.06f) / 0.06f), floor - low * 0.18f, p.Z);
            return new Vector3(p.X * (1 + breath * chest), p.Y + breath * chest * (p.Y - floor), p.Z + lunge);
        }
        Paddle arm = f.Pectoral! with { Out = walk ? 72 : 48, Droop = walk ? 16 : 18, Level = 74, Row = walk ? 20 : 1.5, H = -0.62 };
        KitMesh mesh = SeaLifeFish.Draw(species.ToString(), f with { Pectoral = arm }, lod, phase, bend: bend, rest: Rest);
        float lowest = mesh.Vertices.Min(v => v.Position.Y);
        for (int i = 0; i < mesh.Vertices.Count; i++)
        {
            KitVertex v = mesh.Vertices[i];
            mesh.Vertices[i] = v with { Position = v.Position - new Vector3(0, lowest, 0) };
        }
        return mesh;
    }

    private static Fish Seal(int who)
    {
        bool pup = who == 3;
        uint back = who switch { 0 => 0x5E5F5Cu, 1 => 0x565654, 2 => 0x8A8272, _ => 0xE4DFD0 }, flank = who switch { 0 => 0x868680u, 1 => 0x7A7A75, 2 => 0xA99F8A, _ => 0xEFEBDFu },
             belly = who switch { 0 => 0xB9B7ACu, 1 => 0x98968C, 2 => 0xC9C0AA, _ => 0xF2EFE6 };
        return new Fish
        {
            Length = who switch { 0 => 1.5, 1 => 1.75, 2 => 1.55, _ => 0.85 }, Fleshy = true, Scales = 0, Hide = pup ? KitMaterial.Fur : KitMaterial.Skin, Grain = pup ? 2.2 : 1.0,
            Top = pup ? new(0, -0.006, 0.01, 0.014, 0.035, 0.026, 0.05, 0.040, 0.075, 0.066, 0.12, 0.080, 0.17, 0.078, 0.23, 0.080, 0.34, 0.110, 0.46, 0.120, 0.6, 0.104, 0.74, 0.066, 0.84, 0.036, 0.92, 0.020)
                      : new(0, -0.008, 0.008, 0.006, 0.03, 0.017, 0.043, 0.027, 0.06, 0.044, 0.09, 0.056, 0.13, 0.058, 0.18, 0.060, 0.27, 0.086, 0.4, 0.104, 0.54, 0.098, 0.68, 0.070, 0.8, 0.042, 0.92, 0.018),
            Bottom = pup ? new(0, -0.020, 0.01, -0.036, 0.04, -0.050, 0.08, -0.060, 0.14, -0.070, 0.22, -0.094, 0.34, -0.124, 0.46, -0.130, 0.6, -0.106, 0.74, -0.064, 0.84, -0.034, 0.92, -0.018)
                         : new(0, -0.018, 0.008, -0.032, 0.03, -0.043, 0.06, -0.050, 0.1, -0.056, 0.16, -0.070, 0.26, -0.102, 0.4, -0.122, 0.54, -0.110, 0.68, -0.076, 0.8, -0.043, 0.92, -0.018),
            Wide = pup ? new(0, 0.014, 0.01, 0.032, 0.035, 0.044, 0.055, 0.058, 0.09, 0.076, 0.13, 0.080, 0.19, 0.078, 0.3, 0.106, 0.44, 0.128, 0.58, 0.112, 0.72, 0.072, 0.84, 0.040, 0.9, 0.026, 0.93, 0)
                       : new(0, 0.012, 0.008, 0.026, 0.03, 0.036, 0.045, 0.043, 0.07, 0.056, 0.11, 0.059, 0.17, 0.062, 0.27, 0.094, 0.4, 0.120, 0.54, 0.108, 0.68, 0.078, 0.8, 0.049, 0.9, 0.028, 0.93, 0),
            Ridge = 1, Keel = 0.95, Stock = 0.90, Rows = 28, Sides = 18,
            Back = back, Flank = flank, Belly = belly, BackTo = 0.35, Blend = 0.4, BellyFrom = -0.45,
            Fins = pup ? 0xB9B2A2 : Darker(back), FinTips = pup ? 0x9C9484u : 0x34332Fu, Iris = 0x100C0A, Pupil = 0.8,
            Eye = (0.066, pup ? 0.36 : 0.40, pup ? 0.0135 : 0.0098), Mouth = (0.046, -0.026, 0.0011), Gill = 0,
            Pectoral = new(0.265, -0.52, pup ? 0.135 : 0.120, 0.062) { Out = 38, Droop = 28, Level = 45, Shape = new(0, 0.62, 0.4, 1, 0.75, 0.95, 1, 0.55), Sweep = 0.12, Row = 8, Thick = 0.012, Columns = 6, Rows = 5, Blunt = 0.3 },
            Swing = 0.085, Head = 0.10, Bends = 0.34, Waves = 0.7,
            Marks = (m, _) =>
            {
                if (pup) m.Paint((p, c) => Dim(c, 0.92f + 0.12f * Noise(p.P * 9)));
                else m.Paint((p, c) => Dim(c, 0.86f + 0.26f * Noise(p.P * 7)));
                m.Paint((p, c) => Mix(c, Hex(0x2A2624), Smooth(0.016f, 0.004f, p.S) * Smooth(-0.5f, 0.1f, p.H)));
            },
            More = (m, hull, phase) =>
            {
                if (!pup)
                {
                    Inlay.Spots(m, hull, 230, 0.0095f, Hex(who == 2 ? 0x5C5446u : 0x2E2E2Cu), (s, h) => s is > 0.09f and < 0.86f && h > -0.5f ? 0.5f + 0.7f * Noise(new Vector3(s * 17, h * 4, 2)) : 0, 3, 6, 0.9f, off: 0.0006f);
                    if (who != 1) Inlay.Spots(m, hull, 90, 0.0070f, Hex(0xBDB9AC), (s, h) => s is > 0.12f and < 0.8f && h > -0.2f ? 1 : 0, 6, 6, 0.9f, off: 0.0006f);
                }
                Face(m, hull, 9, 0.052f, 0.0010f, 0xCFC9B8, 0.030f, -0.30f, 0.018f);
                HindFlippers(m, hull, phase, 0.135f, 0.056f, pup ? 0xB0A898u : Darker(back), pup ? 0x8E8676u : 0x34332Fu);
                if (m.Lod > 0) return;
                Brows(m, hull);
            }
        };
    }

    private static uint Darker(uint c) => ((c >> 1) & 0x7F7F7F) + ((c >> 2) & 0x3F3F3F);

    /// <summary>Whiskers, and the slits of the nose.</summary>
    private static void Face(Flesh m, Hull hull, int whiskers, float length, float thick, uint ink, float s, float h, float spread, float nose = 0.42f)
    {
        if (m.Lod > 0) return;
        float l = hull.Length;
        m.Begin(KitMaterial.Skin);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            for (int i = 0; i < whiskers; i++)
            {
                float at = s - spread * 0.5f + spread * (i % 3) / 2f, up = h + 0.18f * (i / 3);
                Vector3 root = hull.On(at, up, side), n = hull.Normal(at, up, side);
                Vector3 to = Vector3.Normalize(n + new Vector3(0, -0.35f + 0.18f * (i / 3), 0.25f - 0.35f * (i % 3)));
                m.Spike(root - n * (0.002f * l), root + to * (length * l * (0.75f + 0.25f * Noise(new Vector3(i * 2.3f, side, 0)))), thick * l);
            }
        m.Paint(Hex(ink));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            Vector3 n = Vector3.Normalize(hull.Normal(0.007f, nose, side) + new Vector3(0, 0, 1.2f));
            m.Patch(hull.On(0.004f, nose, side) + n * (0.0016f * l), n, Vector3.Normalize(new Vector3(side * 0.6f, 1, 0)), 0.0055f * l, 0.0020f * l, 6);
            m.Paint(Hex(0x0C0A0A));
        }
    }

    /// <summary>Two fans with their soles together, that push the water aside in turn.</summary>
    private static void HindFlippers(Flesh m, Hull hull, float phase, float length, float half, uint root, uint tip)
    {
        float l = hull.Length;
        int columns = SeaLifeFish.Fewer(m.Lod, 9, 5, 3), rows = SeaLifeFish.Fewer(m.Lod, 5, 3, 2);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            Vector3 start = new Vector3(side * 0.014f, 0, hull.Centre - 0.872f) * l;
            Vector3 At(float s, float h)
            {
                float q = 1 - 2 * s, a = MathF.Abs(q);
                // Five toes, the outer ones the longest.
                float toe = m.Lod == 0 && ((int)MathF.Round(s * (columns - 1)) & 1) == 1 ? 1 - 0.10f * h : 1;
                float reach = length * (0.78f + 0.22f * a) * h * toe, wide = q * (0.017f + (half - 0.017f) * MathF.Pow(h, 0.85f));
                return start + new Vector3(side * (0.020f * h), wide, -reach) * l;
            }
            float thick = 0.0060f * l;
            m.Leaf(columns, rows, At, (s, h) => thick * (h >= 1 || h <= 0 || s is <= 0 or >= 1 ? 0 : 1 - 0.6f * h), Vector3.UnitX, 0.8f);
            m.Paint((p, _) => Dim(Mix(Hex(root), Hex(tip), p.H), 0.9f + 0.1f * MathF.Cos(MathF.PI * p.S * (columns - 1))));
            float swing = 0.22f * MathF.Sin(MathF.Tau * (phase + (side > 0 ? 0 : 0.12f)) + 1.0f);
            m.Move((p, at) => new Vector3(at.X + (start.Z - at.Z) * swing * p.H * 0.5f, at.Y, at.Z));
        }
    }

    /// <summary>The long hairs over the eyes.</summary>
    private static void Brows(Flesh m, Hull hull)
    {
        float l = hull.Length;
        m.Begin(KitMaterial.Skin);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = hull.On(0.056f + 0.006f * i, 0.62f, side), n = hull.Normal(0.058f, 0.62f, side);
                m.Spike(at - n * (0.002f * l), at + Vector3.Normalize(n + new Vector3(0, 0.8f, 0.2f)) * (0.024f * l), 0.0008f * l);
            }
        m.Paint(Hex(0xCFC9B8));
    }

    private static Fish Walrus(int who)
    {
        bool bull = who == 1, calf = who == 3;
        uint back = who switch { 0 => 0x7A5A44u, 1 => 0x8E6B54, 2 => 0x946A50, _ => 0x54443A }, belly = who switch { 0 => 0x8E6C54u, 1 => 0xA88672, 2 => 0xA67C64, _ => 0x6A564A };
        return new Fish
        {
            Length = who switch { 0 => 2.7, 1 => 3.4, 2 => 2.8, _ => 1.4 }, Fleshy = true, Scales = 0, Grain = 0.8,
            Top = new(0, 0.010, 0.006, 0.026, 0.025, 0.036, 0.05, 0.042, 0.065, 0.054, 0.1, 0.068, 0.14, 0.074, 0.2, 0.094, 0.3, 0.128, 0.42, 0.138, 0.56, 0.126, 0.7, 0.088, 0.82, 0.048, 0.92, 0.020),
            Bottom = new(0, -0.020, 0.006, -0.038, 0.025, -0.050, 0.05, -0.054, 0.09, -0.064, 0.15, -0.096, 0.24, -0.138, 0.36, -0.156, 0.5, -0.146, 0.64, -0.110, 0.78, -0.060, 0.92, -0.020),
            Wide = new(0, 0.024, 0.006, 0.042, 0.025, 0.054, 0.05, 0.052, 0.08, 0.055, 0.12, 0.068, 0.19, 0.102, 0.3, 0.140, 0.42, 0.152, 0.56, 0.136, 0.7, 0.094, 0.82, 0.056, 0.9, 0.030, 0.93, 0),
            Ridge = 0.95, Keel = 0.9, Stock = 0.90, Rows = 30, Sides = 20,
            Back = back, Flank = back, Belly = belly, Blend = 0.5,
            Fins = Darker(back), FinTips = 0x3E322C, Iris = 0x2A1A14, Pupil = 0.65,
            Eye = (0.070, 0.42, 0.0058), Mouth = (0, 0, 0), Gill = 0,
            Pectoral = new(0.255, -0.55, 0.150, 0.092) { Out = 40, Droop = 28, Level = 50, Shape = new(0, 0.6, 0.4, 1, 0.75, 0.95, 1, 0.6), Sweep = 0.15, Row = 8, Thick = 0.013, Columns = 7, Rows = 5, Blunt = 0.3 },
            Swing = 0.07, Head = 0.10, Bends = 0.34, Waves = 0.65,
            Marks = (m, _) =>
            {
                // Bulls have lumps on the neck and folds round it, and go pale in the cold water.
                if (m.Lod == 0)
                    m.Raise(p => MathF.Max(0.2f, 1 - MathF.Abs(p.S - 0.3f) * 3) * (0.006f * MathF.Sin(p.S * 95 + 2.6f * Noise(p.P * 3)) + (bull && p.S is > 0.13f and < 0.36f ? 0.034f * (Noise(p.P * 9) - 0.5f) : 0)) * Smooth(0.09f, 0.16f, p.S));
                m.Paint((p, c) => Dim(c, 0.80f + 0.40f * Noise(new Vector3(p.P.X * 4, p.P.Y * 4, p.P.Z * 9))));
                m.Paint((p, c) => Mix(c, Hex(0xB59A82), 0.6f * Smooth(0.045f, 0.02f, p.S)));
            },
            More = (m, hull, phase) =>
            {
                float l = hull.Length;
                Face(m, hull, 9, 0.030f, 0.0016f, 0xD9CDB2, 0.016f, -0.55f, 0.022f, 0.80f);
                HindFlippers(m, hull, phase, 0.125f, 0.060f, Darker(back), 0x3E322C);
                if (calf || m.Lod == 2) return;
                m.Begin(KitMaterial.Skin);
                int n = SeaLifeFish.Fewer(m.Lod, 8, 4, 3), sides = SeaLifeFish.Fewer(m.Lod, 7, 4, 3);
                float tusk = (bull ? 0.150f : 0.095f) * l, thick = (bull ? 0.0125f : 0.0090f) * l;
                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                {
                    var path = new Vector3[n];
                    var radius = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (n - 1f);
                        path[i] = new Vector3(side * (0.026f + 0.010f * t) * l, -0.030f * l - tusk * t, (hull.Centre - 0.020f) * l + 0.10f * tusk * MathF.Sin(t * 2.4f) - 0.14f * tusk * t);
                        radius[i] = i == n - 1 ? 0 : thick * (1 - 0.55f * t);
                    }
                    m.Tube(path, radius, sides, Vector3.UnitX);
                }
                m.Paint((p, _) => Mix(Hex(0xD6C49C), Hex(0xEDE4CC), p.S));
            }
        };
    }
}
