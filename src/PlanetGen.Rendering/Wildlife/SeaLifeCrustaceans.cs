using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>What walks on the sea floor in armour: a crab, that goes sideways, and a lobster.</summary>
internal static class SeaLifeCrustaceans
{
    public const float CrabStride = 0.10f, LobsterStride = 0.09f;

    /// <summary>A leg in armour: pieces that swell and are drawn in at the joints. The last one is a point.</summary>
    private static void Leg(Flesh m, Vector3[] joint, float thick, float flat, Vector3 side, Vector4 colour, Vector4 tip, float point = 0.10f, int sides = 5)
    {
        m.Begin(KitMaterial.Skin);
        if (m.Lod == 2)
        {
            m.Tube([joint[0], joint[1], joint[^1]], [thick, thick * 0.8f, 0], 3, side, flat);
            m.Paint((p, _) => p.S > 0.9f ? tip : colour);
            return;
        }
        var path = new List<Vector3> { joint[0] };
        var radius = new List<float> { 0 };
        for (int i = 0; i + 1 < joint.Length; i++)
        {
            Vector3 a = joint[i], b = joint[i + 1];
            float r = thick * (1 - 0.22f * i);
            bool last = i + 2 == joint.Length;
            if (m.Lod == 0)
            {
                path.Add(Vector3.Lerp(a, b, 0.04f));
                radius.Add(r * 0.72f);
                path.Add(Vector3.Lerp(a, b, last ? 0.30f : 0.45f));
                radius.Add(r * (last ? 0.80f : 1));
                if (last) continue;
                path.Add(Vector3.Lerp(a, b, 0.95f));
                radius.Add(r * 0.80f);
            }
            else
            {
                path.Add(a);
                radius.Add(r);
            }
        }
        path.Add(joint[^1]);
        radius.Add(0);
        m.Tube([.. path], [.. radius], SeaLifeFish.Fewer(m.Lod, sides, 3, 3), side, flat, 4);
        m.Paint((p, _) => Mix(Dim(colour, 0.86f + 0.22f * (1 - p.H)), tip, Smooth(1 - 2.2f * point, 1 - point, p.S)));
    }

    /// <summary>A claw: a swollen hand with one finger that is fixed and one that opens.</summary>
    /// <param name="along">Where it points, and which way its fingers open.</param>
    private static void Claw(Flesh m, Vector3 at, Vector3 along, Vector3 open, float length, float deep, float thick, float gape, Vector4 colour, Vector4 finger, Vector4 under)
    {
        along = Vector3.Normalize(along);
        open = Vector3.Normalize(open - along * Vector3.Dot(open, along));
        Vector3 aside = Vector3.Cross(along, open);
        int rows = SeaLifeFish.Fewer(m.Lod, 9, 5, 4), sides = SeaLifeFish.Fewer(m.Lod, 9, 5, 4);
        Line hand = new(0, 0, 0.05, 0.42, 0.12, 0.58, 0.30, 0.92, 0.52, 1, 0.66, 0.72, 0.85, 0.40, 1, 0.02), lean = new(0, 0, 0.5, 0, 0.66, -0.26, 0.85, -0.32, 1, -0.12);
        m.Begin(KitMaterial.Skin);
        m.Grid(rows, sides, (r, c) =>
               {
                   float t = r / (rows - 1f), a = MathF.Tau * c / sides, w = hand[t];
                   return at + along * (length * t) + open * (deep * (lean[t] + 0.5f * w * MathF.Sin(a))) + aside * (thick * 0.5f * MathF.Pow(w, 0.8f) * MathF.Cos(a));
               },
               (r, c) => new Vector2(r * 0.12f, MathF.Abs(1 - 2f * c / sides) * 0.2f) * 1.5f, (r, c) => new(r / (rows - 1f), MathF.Sin(MathF.Tau * c / sides)), wrap: true, flip: false, still: false);
        m.Paint((p, _) => Mix(Mix(colour, under, 0.5f * Smooth(0, -0.9f, p.H)), finger, Smooth(0.62f, 0.72f, p.S)));

        if (m.Lod == 2) return;
        m.Begin(KitMaterial.Skin);
        int joints = SeaLifeFish.Fewer(m.Lod, 6, 4, 3);
        var path = new Vector3[joints];
        var radius = new float[joints];
        Vector3 hinge = at + along * (length * 0.54f) + open * (deep * 0.24f);
        for (int i = 0; i < joints; i++)
        {
            float t = i / (joints - 1f), a = gape * (1 - 0.75f * t);
            path[i] = hinge + (along * MathF.Cos(a) + open * MathF.Sin(a)) * (length * 0.47f * t) + open * (deep * 0.13f * MathF.Sin(MathF.PI * t));
            radius[i] = i == joints - 1 ? 0 : deep * 0.20f * (1 - 0.55f * t);
        }
        m.Tube(path, radius, SeaLifeFish.Fewer(m.Lod, 6, 4, 3), aside, 1.1f, 4);
        m.Paint((p, _) => Mix(colour, finger, Smooth(0.05f, 0.25f, p.S)));
        if (m.Lod > 0) return;
        // Teeth between the fingers.
        m.Begin(KitMaterial.Skin);
        for (int i = 0; i < 4; i++)
        {
            float t = 0.62f + 0.075f * i;
            Vector3 root = at + along * (length * t) + open * (deep * (lean[t] + 0.42f * hand[t]));
            m.Spike(root, root + open * (deep * 0.13f), deep * 0.05f, 4);
        }
        m.Paint(Dim(Mix(finger, Hex(0xD8CDB4), 0.35f), 1.1f));
    }

    /// <summary>An edible crab. Its front is to the left of where it goes.</summary>
    public static KitMesh Crab(int who, int lod, Motion motion, float phase)
    {
        var m = new Flesh(lod);
        bool walks = motion == Motion.Walk, young = who == 3;
        float size = who switch { 0 => 1, 1 => 1.12f, 2 => 0.62f, _ => 0.35f }, beat = MathF.Tau * phase;
        Vector4 shell = Hex(who switch { 0 => 0x9A5F42, 1 => 0x8E5238, 2 => 0x5E6A42, _ => 0xB47A50 }), under = Hex(who == 2 ? 0xC2B47Cu : 0xE2C8A0u), limb = who == 2 ? Hex(0x707A4A) : Dim(shell, 1.06f),
                claw = Hex(who switch { 2 => 0x8A8450, 3 => 0x6A4A3A, _ => 0x1E1A1A });
        // Built with its front ahead, x to its left, and turned at the end.
        const float half = 0.092f, deep = 0.060f, high = 0.052f;
        float sway = walks ? 0.003f * MathF.Sin(2 * beat) : 0.0015f * MathF.Sin(beat);

        int columns = SeaLifeFish.Fewer(lod, 40, 14, 6), rows = SeaLifeFish.Fewer(lod, 7, 4, 3);
        // An oval, wider in front, crimped along the front edge like a pie.
        Vector3 Rim(float round)
        {
            float a = MathF.Tau * round, x = MathF.Cos(a), z = MathF.Sin(a), crimp = lod == 0 && z > -0.15f && MathF.Abs(x) > 0.22f ? 0.022f * MathF.Cos(a * 20) : 0;
            float narrow = z < 0 ? 1 - 0.20f * z * z : 1;
            return new Vector3(MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 0.92f) * half * narrow, 0, (z > 0 ? 0.78f * MathF.Pow(z, 0.85f) : z) * deep) * (1 + crimp);
        }
        foreach (int up in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            m.Grid(rows, columns, (r, c) =>
                   {
                       float q = r / (rows - 1f);
                       q = up > 0 ? 1 - MathF.Pow(1 - q, 1.4f) : q;
                       Vector3 e = Rim(c / (float)columns);
                       // Two swellings over the gills and a hollow between them.
                       float dome = up > 0 ? 0.030f * MathF.Pow(1 - q * q, 0.75f) * (1 + 0.10f * MathF.Sin(MathF.PI * MathF.Min(1, MathF.Abs(e.X * q) / 0.045f))) : -0.022f * MathF.Pow(1 - q * q * q, 0.8f);
                       return new Vector3(e.X * q, high + dome, e.Z * q);
                   },
                   (r, c) => new(r * 0.08f, MathF.Abs(1 - 2f * c / columns) * 0.5f), (r, c) => new(r / (rows - 1f), c / (float)columns), wrap: true, flip: up > 0);
            if (up > 0)
                m.Paint((p, _) => Dim(Mix(shell, Mix(shell, under, 0.55f), 0.7f * Smooth(0.84f, 1, p.S)), 0.80f + 0.34f * Noise(p.P * 70 + new Vector3(who * 7))));
            else m.Paint((p, _) => Dim(Mix(under, shell, 0.8f * Smooth(0.75f, 1, p.S)), 0.92f + 0.1f * Noise(p.P * 60)));
        }
        if (lod == 0)
        {
            // Face: two stalks, the short feelers between them, and the doors of the mouth.
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                var root = new Vector3(side * 0.0165f, high + 0.002f, 0.043f);
                Vector3 top = root + new Vector3(side * 0.003f, 0.0085f, 0.007f);
                m.Begin(KitMaterial.Skin);
                m.Tube([root, Vector3.Lerp(root, top, 0.6f), top, top + new Vector3(0, 0.0022f, 0.0012f)], [0.0030f, 0.0026f, 0.0032f, 0], 6, Vector3.UnitX);
                m.Paint(limb);
                SeaLifeFish.Eye(m, top + new Vector3(side * 0.0006f, 0.0006f, 0.0010f), Vector3.Normalize(new Vector3(side * 0.35f, 0.45f, 1)), 0.0034f, Hex(0x141210), 0.8f, 0.8f);
                float feel = 0.25f * MathF.Sin(beat * 2 + side);
                m.Begin(KitMaterial.Skin);
                m.Spike(new Vector3(side * 0.007f, high, 0.045f), new Vector3(side * (0.011f + 0.002f * feel), high + 0.006f + 0.003f * feel, 0.066f), 0.0011f);
                m.Paint(Hex(0x8A4A34));
                m.Begin(KitMaterial.Skin);
                m.Patch(new Vector3(side * 0.0068f, high - 0.0085f, 0.0445f), Vector3.Normalize(new Vector3(side * 0.12f, -0.35f, 1)), Vector3.UnitY, 0.0085f, 0.0062f, 6);
                m.Paint(Dim(Mix(under, shell, 0.4f), 0.9f));
            }
        }

        // Its left legs lead or follow: it travels to its right.
        var travel = new Vector3(-1, 0, 0);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            for (int k = 0; k < 4; k++)
            {
                if (lod == 2 && k == 1) continue;
                float spread = (k - 1.3f) * -0.42f, z = 0.022f - 0.0165f * k;
                var hip = new Vector3(side * 0.060f, high - 0.010f, z);
                var (ahead, swing, _) = walks ? Limbs.Step(phase + (k % 2 == 0 ? 0 : 0.5f) + (side > 0 ? 0.125f : 0) + k * 0.0625f - (k * 0.0625f) % 0.125f, CrabStride, 0.625f) : (0, 0, 0);
                float reach = k == 3 ? 0.108f : 0.128f - 0.004f * MathF.Abs(k - 1);
                Vector3 foot = hip + new Vector3(side * MathF.Cos(spread) * reach, 0, MathF.Sin(spread) * reach) + travel * ahead;
                foot.Y = 0.001f + 0.022f * MathF.Sin(MathF.PI * swing);
                Vector3 flatwise = Vector3.Normalize(new Vector3(foot.X - hip.X, 0, foot.Z - hip.Z)), body = new(0, sway, 0);
                Vector3 from = hip + body, knee = Vector3.Lerp(from, foot, 0.42f);
                knee.Y = MathF.Max(high + 0.020f, foot.Y + 0.045f);
                Vector3 shin = Vector3.Lerp(knee, foot, 0.42f) + flatwise * 0.012f + new Vector3(0, 0.010f, 0);
                Vector3 square = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, flatwise));
                Leg(m, [from, knee, shin, foot], 0.0088f, 1.35f, square, limb, claw);
            }
            // The arm is folded before the face, the claw tucked inward.
            float lift = 0.004f * MathF.Sin(beat + (side > 0 ? 0 : 1.4f)), gape = 0.22f + 0.10f * MathF.Max(0, MathF.Sin(beat + side));
            var shoulder = new Vector3(side * 0.050f, high - 0.008f + sway, 0.030f);
            var elbow = new Vector3(side * 0.088f, high + 0.002f + lift, 0.058f);
            var wrist = new Vector3(side * 0.078f, high - 0.002f + lift, 0.082f);
            Leg(m, [shoulder, elbow, wrist, wrist + new Vector3(-side * 0.012f, 0, 0.004f)], 0.0135f, 1, Vector3.UnitY, limb, limb);
            Claw(m, wrist + new Vector3(side * 0.004f, 0, -0.004f), new Vector3(-side * 0.94f, -0.12f, 0.34f), new Vector3(0, 1, 0.25f), (side > 0 ? 0.076f : 0.070f) * (young ? 0.8f : 1), 0.038f * (young ? 0.8f : 1), 0.027f * (young ? 0.8f : 1), gape, limb, claw, under);
        }

        // Ahead for the crab becomes left of the way it goes.
        m.MoveAll(p => new Vector3(p.Z, p.Y, -p.X) * size);
        return Grounded(m, "Crab");
    }

    private static KitMesh Grounded(Flesh m, string name)
    {
        float lowest = m.Lowest();
        m.MoveAll(p => p - new Vector3(0, lowest, 0));
        return m.Finish(name);
    }

    public static KitMesh Lobster(int who, int lod, Motion motion, float phase)
    {
        var m = new Flesh(lod);
        bool walks = motion == Motion.Walk;
        float size = who switch { 0 => 1, 1 => 1.12f, 2 => 0.92f, _ => 0.4f }, beat = MathF.Tau * phase;
        Vector4 shell = Hex(who switch { 0 => 0x232E4A, 1 => 0x1E2A44, 2 => 0x4E3A24, _ => 0x3A4A68 }), pale = Hex(who == 2 ? 0xB8743Au : 0xB49A74u), joint = Hex(who == 2 ? 0xC8642Eu : 0xB85A34u), feeler = Hex(0xA83A26);
        const float ride = 0.052f;
        float sway = walks ? 0.002f * MathF.Sin(2 * beat) : 0.001f * MathF.Sin(beat);

        // Head and chest in one shield, with a groove across it.
        var hull = new Hull
        {
            Length = 0.170f, Centre = 0.16f, Ridge = 0.92f, Keel = 0.8f,
            Top = new(0, 0.050, 0.03, 0.085, 0.15, 0.125, 0.35, 0.160, 0.50, 0.166, 0.53, 0.150, 0.56, 0.166, 0.80, 0.170, 0.975, 0.158, 1, 0.060),
            Bottom = new(0, -0.010, 0.03, -0.045, 0.15, -0.080, 0.4, -0.110, 0.8, -0.110, 0.975, -0.100, 1, -0.040),
            Wide = new(0, 0.030, 0.03, 0.062, 0.15, 0.105, 0.35, 0.140, 0.6, 0.152, 0.85, 0.150, 0.975, 0.140, 1, 0.050)
        };
        var lift = Matrix4x4.CreateTranslation(0, ride + sway, 0.055f);
        Brush armour = (p, _) => Dim(Mix(Mix(shell, pale, 0.85f * Smooth(-0.15f, -0.75f, p.H)), joint, 0.30f * Smooth(0.62f, 0.85f, Noise(p.P * 160))), 0.78f + 0.42f * Noise(p.P * 60));
        m.Begin(KitMaterial.Skin);
        hull.Draw(m, 1, SeaLifeFish.Fewer(lod, 15, 6, 4), SeaLifeFish.Fewer(lod, 14, 7, 4), 3, 1.05f, shoulder: 0.975f);
        m.Paint(armour);
        m.Move(lift);
        if (lod < 2)
        {
            m.Begin(KitMaterial.Skin);
            m.Spike(new Vector3(0, 0.0125f, 0.018f), new Vector3(0, 0.0185f, 0.058f), 0.0052f, 5);
            m.Paint(shell);
            m.Move(lift);
        }

        // Six rings, each lying over the next, and a tail that is held low.
        m.Begin(KitMaterial.Skin);
        int rings = 6, per = SeaLifeFish.Fewer(lod, 3, 1, 1), rows = rings * per + 1, sides = SeaLifeFish.Fewer(lod, 14, 7, 4);
        if (lod == 2) rows = 3;
        Vector3 Spine(float t) => new(0, 0.006f - 0.018f * t * t, -0.132f - 0.150f * t);
        m.Grid(rows, sides, (r, c) =>
               {
                   int ring = Math.Min(r / per, rings - 1), part = r % per;
                   float t = lod == 0 ? Math.Min(1, (ring + (part switch { 0 => 0, 1 => 0.12f, _ => 0.86f })) / rings) : r / (rows - 1f);
                   if (r == rows - 1) return Spine(1);
                   float wide = 0.0215f * (1 - 0.34f * t) * (lod == 0 ? part == 1 ? 1.06f : part == 2 ? 1.03f : 0.90f : 1), a = MathF.Tau * c / sides, y = MathF.Sin(a);
                   return Spine(t) + new Vector3(MathF.Cos(a) * wide * 1.06f, y * wide * (y > 0 ? 1.02f : 0.42f), 0);
               },
               (r, c) => new(r * 0.02f, MathF.Abs(1 - 2f * c / sides) * 0.2f), (r, c) => new(r / (float)per, MathF.Sin(MathF.Tau * c / sides)), wrap: true, flip: false);
        m.Paint(armour);
        if (lod == 0) m.Paint((_, c) => Mix(c, joint, 0.65f), p => p.S - MathF.Floor(p.S) < 0.30f && p.H > -0.5f);
        m.Move(lift);

        // The fan at its end: a middle plate and two on either side.
        for (int k = -2; k <= 2; k++)
        {
            if (lod == 2 && k % 2 != 0) continue;
            m.Begin(KitMaterial.Skin);
            float a = k * 0.46f;
            Vector3 root = Spine(1) + new Vector3(k * 0.0045f, -0.001f - 0.0012f * Math.Abs(k), 0.004f), along = new(MathF.Sin(a), -0.10f, -MathF.Cos(a)), across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along));
            m.Leaf(SeaLifeFish.Fewer(lod, 5, 3, 2), SeaLifeFish.Fewer(lod, 5, 3, 2), (s, h) => root + along * (0.050f * h * (1 - 0.22f * (2 * s - 1) * (2 * s - 1) * h)) + across * ((s - 0.5f) * (0.012f + 0.018f * MathF.Sin(1.9f * h))),
                   (s, h) => 0.0022f * (s is <= 0 or >= 1 || h is <= 0 or >= 1 ? 0 : 1 - 0.5f * h), Vector3.UnitY, 4);
            m.Paint((p, _) => Mix(shell, joint, 0.75f * Smooth(0.72f, 1, p.H) + 0.08f));
            m.Move(lift);
        }

        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            for (int k = 0; k < 4; k++)
            {
                if (lod == 2 && k == 1) continue;
                var hip = new Vector3(side * 0.017f, ride - 0.012f, 0.022f - 0.021f * k);
                float spread = 0.55f - 0.42f * k;
                var (ahead, swing, _) = walks ? Limbs.Step(phase + (k % 2 == 0 ? 0 : 0.5f) + (side > 0 ? 0 : 0.5f) + k / 2 * 0.125f, LobsterStride, 0.625f) : (0, 0, 0);
                Vector3 foot = hip + new Vector3(side * MathF.Cos(spread) * 0.082f, 0, MathF.Sin(spread) * 0.082f + ahead);
                foot.Y = 0.0008f + 0.014f * MathF.Sin(MathF.PI * swing);
                Vector3 from = hip + new Vector3(0, sway, 0), knee = Vector3.Lerp(from, foot, 0.50f), away = Vector3.Normalize(new Vector3(foot.X - hip.X, 0, foot.Z - hip.Z));
                knee.Y = MathF.Max(ride + 0.010f, foot.Y + 0.03f);
                Leg(m, [from, knee, Vector3.Lerp(knee, foot, 0.5f) + away * 0.006f, foot], 0.0046f, 1.1f, Vector3.Normalize(Vector3.Cross(Vector3.UnitY, away)), Mix(shell, joint, 0.25f), joint, sides: 4);
            }
            // One claw crushes and one cuts.
            float raise = 0.004f * MathF.Sin(beat + side), gape = 0.16f + 0.10f * MathF.Max(0, MathF.Sin(beat + side * 1.2f));
            bool crusher = side > 0;
            var shoulder = new Vector3(side * 0.017f, ride - 0.008f + sway, 0.052f);
            var elbow = new Vector3(side * 0.044f, ride - 0.004f + raise, 0.080f);
            var wrist = new Vector3(side * 0.042f, ride - 0.010f + raise, 0.118f);
            Leg(m, [shoulder, elbow, wrist, wrist + new Vector3(0, 0, 0.012f)], 0.0088f, 1, Vector3.UnitY, shell, joint, 0.02f);
            Claw(m, wrist + new Vector3(0, 0, 0.002f), new Vector3(-side * 0.10f, -0.10f, 1), new Vector3(-side, 0.18f, 0), crusher ? 0.118f : 0.126f, crusher ? 0.058f : 0.044f, crusher ? 0.034f : 0.025f, gape, shell, Mix(shell, joint, 0.3f), pale);
            if (lod == 2) continue;

            // Feelers as long as the lobster, that search the water in turn.
            m.Begin(KitMaterial.Skin);
            int n = SeaLifeFish.Fewer(lod, 13, 6, 3);
            var path = new Vector3[n];
            var radius = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), search = MathF.Sin(beat + (side > 0 ? 0 : 1.9f) - 1.5f * t);
                path[i] = new Vector3(side * (0.0085f + 0.030f * t + 0.150f * t * t + 0.035f * t * search), ride + 0.010f + 0.105f * MathF.Sin(2.2f * t) + 0.02f * t * search, 0.070f + 0.150f * MathF.Sin(2.4f * t) - 0.10f * t * t);
                radius[i] = i == n - 1 ? 0 : 0.0027f * MathF.Pow(1 - t, 1.2f) + 0.0005f;
            }
            m.Tube(path, radius, SeaLifeFish.Fewer(lod, 5, 3, 3), Vector3.UnitY);
            m.Paint(feeler);
            if (lod > 0) continue;
            m.Begin(KitMaterial.Skin);
            m.Spike(new Vector3(side * 0.004f, ride + 0.008f, 0.076f), new Vector3(side * 0.012f, ride + 0.030f + 0.003f * MathF.Sin(beat * 2), 0.112f), 0.0010f);
            m.Spike(new Vector3(side * 0.004f, ride + 0.007f, 0.076f), new Vector3(side * 0.018f, ride + 0.016f, 0.116f + 0.003f * MathF.Sin(beat * 2 + 1)), 0.0010f);
            m.Paint(feeler);
            Vector3 eye = Vector3.Transform(hull.On(0.045f, 0.70f, side), lift);
            m.Begin(KitMaterial.Skin);
            m.Spike(eye - new Vector3(side * 0.003f, 0.001f, 0.002f), eye + new Vector3(side * 0.006f, 0.0028f, 0.003f), 0.0030f, 6);
            m.Paint(shell);
            SeaLifeFish.Eye(m, eye + new Vector3(side * 0.0022f, 0.0020f, 0.0020f), Vector3.Normalize(new Vector3(side, 0.45f, 0.55f)), 0.0040f, Hex(0x100E0E), 0.8f, 0.8f);
        }
        m.MoveAll(p => p * size);
        return Grounded(m, "Lobster");
    }
}
