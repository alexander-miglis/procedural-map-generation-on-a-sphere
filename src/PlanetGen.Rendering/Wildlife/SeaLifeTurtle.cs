using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A green turtle: it flies through the water on its front flippers and steers with the hind ones.</summary>
internal static class SeaLifeTurtle
{
    /// <summary>Metres from the front of the shell to its end.</summary>
    private const float Shell = 1.0f;

    // The shell is a heart: half its width, and how high its rim lies, from the neck to the tail.
    private static readonly Line Half = new(0, 0.085, 0.03, 0.175, 0.10, 0.275, 0.22, 0.365, 0.38, 0.405, 0.55, 0.385, 0.72, 0.300, 0.88, 0.165, 0.97, 0.055, 1, 0.012),
        Dome = new(0, 0, 0.02, 0.040, 0.06, 0.090, 0.18, 0.160, 0.35, 0.200, 0.52, 0.190, 0.72, 0.130, 0.9, 0.060, 1, 0),
        Belly = new(0, 0, 0.02, 0.040, 0.08, 0.075, 0.25, 0.100, 0.6, 0.095, 0.85, 0.050, 1, 0);

    // Seams across the shell: between the plates of the spine, and between those of the ribs.
    private static readonly float[] Spine = [0.155f, 0.335f, 0.520f, 0.705f, 0.865f], Ribs = [0.240f, 0.430f, 0.615f, 0.785f];
    private const float Seam = 0.0075f, Rim = 0.865f;

    /// <summary>The plates of the spine are six-sided: their edge goes in and out.</summary>
    private static float SpineEdge(float s)
    {
        float edge = 0.30f, nearest = 1;
        foreach (float x in Spine) nearest = MathF.Min(nearest, MathF.Abs(s - x));
        foreach (float x in Ribs)
            if (MathF.Abs(s - x) < nearest) nearest = -MathF.Abs(s - x);
        // Widest where the seams of the ribs meet it.
        return edge + 0.085f * (nearest < 0 ? 1 - MathF.Min(1, -nearest / 0.09f) : -0.35f * (1 - MathF.Min(1, nearest / 0.09f)));
    }

    public static KitMesh Draw(int who, int lod, float phase)
    {
        float size = who switch { 0 => 1.0f, 1 => 0.96f, 2 => 0.88f, _ => 0.36f };
        var m = new Flesh(lod);
        Carapace(m, who);
        Head(m, who, phase);
        Flippers(m, who, phase);

        // The whole of it sinks as the flippers rise, and noses up as they press down.
        float beat = MathF.Tau * phase, pitch = 0.045f * MathF.Sin(beat + 0.4f), heave = -0.030f * MathF.Sin(beat);
        Matrix4x4 whole = Matrix4x4.CreateRotationX(pitch) * Matrix4x4.CreateTranslation(0, heave, 0) * Matrix4x4.CreateScale(size);
        m.MoveAll(p => Vector3.Transform(p, whole));
        return m.Finish("SeaTurtle");
    }

    private static void Carapace(Flesh m, int who)
    {
        // Rows and columns run along the seams, each seam a thin row of its own.
        var s = new List<float> { 0, 0.05f };
        var q = new List<float>();
        if (m.Lod == 0)
        {
            foreach (float x in Spine.Concat(Ribs).Order())
            {
                s.Add(x - Seam);
                s.Add(x + Seam);
            }
            s.AddRange([0.945f, 1]);
            s.Sort();
            q.AddRange([-1, -Rim - 0.022f, -Rim + 0.022f, -0.60f, -2.0f, -1.9f, 0, 1.9f, 2.0f, 0.60f, Rim - 0.022f, Rim + 0.022f, 1]);
        }
        else if (m.Lod == 1)
        {
            s.AddRange([0.2f, 0.4f, 0.65f, 0.88f, 1]);
            q.AddRange([-1, -0.8f, -0.4f, 0, 0.4f, 0.8f, 1]);
        }
        else
        {
            s = [0, 0.3f, 0.75f, 1];
            q.AddRange([-1, 0, 1]);
        }
        // 2 stands for the edge of the plates of the spine.
        float Q(int r, int c)
        {
            float x = q[c];
            if (MathF.Abs(x) < 1.5f) return x;
            return MathF.Sign(x) * (SpineEdge(s[r]) + (MathF.Abs(x) > 1.95f ? 0.013f : -0.013f));
        }
        m.Begin(KitMaterial.Skin);
        int rows = s.Count, columns = q.Count;
        // The rim is scalloped behind.
        Vector3 At(int r, int c, float up)
        {
            float x = Q(r, c), a = MathF.Abs(x), half = Half[s[r]] * (1 + (a >= 1 && r % 2 == 1 && s[r] > 0.45f && m.Lod == 0 ? 0.035f : 0));
            float high = up > 0 ? Dome[s[r]] * MathF.Pow(MathF.Max(0, 1 - a * a), 0.62f) : -Belly[s[r]] * MathF.Pow(MathF.Max(0, 1 - MathF.Pow(a, 4)), 0.5f);
            return new Vector3(-x * half, high, 0.5f - s[r]) * Shell;
        }
        m.Grid(rows, columns, (r, c) => At(r, c, 1), (r, c) => new(s[r], Q(r, c) * 0.4f), (r, c) => new(s[r], Q(r, c)));
        Vector4 dark = Hex(who switch { 0 => 0x4A4028, 1 => 0x3E3A28, 2 => 0x5A4426, _ => 0x2A2C2C }), light = Hex(who == 3 ? 0x40423Eu : 0xA88C4Cu), seam = Hex(who == 3 ? 0x5C5E58u : 0xC8B27Au);
        m.Paint((p, _) =>
        {
            // Every plate is streaked, fanwise from the middle of its hind edge.
            float a = MathF.Abs(p.H), edge = SpineEdge(p.S), centre = 0, back = 1;
            int plate = 0;
            foreach (float x in a < edge ? Spine : Ribs)
                if (p.S > x) plate++;
            float[] seams = a < edge ? Spine : Ribs;
            back = plate < seams.Length ? seams[plate] : 1;
            if (a >= edge) centre = 0.60f;
            if (a > Rim) (centre, back) = (1, MathF.Ceiling(p.S * 12) / 12);
            float fan = MathF.Atan2((a - centre) * MathF.Sign(p.H == 0 ? 1 : p.H) * 0.40f, back + 0.02f - p.S);
            float streak = Noise(new Vector3(fan * 5.5f, plate * 3.1f + (a < edge ? 0 : 20), p.H > 0 ? 3 : 9));
            return Dim(Mix(dark, light, Smooth(0.35f, 0.75f, streak)), 0.85f + 0.3f * Noise(p.P * 14));
        });
        if (m.Lod == 0)
            m.Paint(seam, p =>
            {
                float a = MathF.Abs(p.H), edge = SpineEdge(p.S);
                if (MathF.Abs(a - Rim) < 0.021f) return true;
                if (MathF.Abs(a - edge) < 0.012f && a < Rim) return p.S > 0.045f;
                foreach (float x in a < edge ? Spine : Ribs)
                    if (MathF.Abs(p.S - x) < Seam * 0.99f && a < Rim) return true;
                // The plates of the rim.
                return a > Rim && MathF.Abs(p.S - Spine[1]) < Seam || a > Rim && Ribs.Concat(Spine).Any(x => MathF.Abs(p.S - x) < Seam * 0.99f);
            });
        m.Begin(KitMaterial.Skin);
        m.Grid(rows, columns, (r, c) => At(r, c, -1), (r, c) => new(s[r], Q(r, c) * 0.4f), (r, c) => new(s[r], Q(r, c)), flip: true);
        m.Paint((p, _) => Dim(Mix(Hex(who == 3 ? 0xE8E6DEu : 0xE2D49Cu), Hex(0x9C8656), 0.6f * Smooth(0.75f, 1, MathF.Abs(p.H))), 0.92f + 0.12f * Noise(p.P * 9)));
        if (m.Lod == 0) m.Paint((_, c) => Dim(c, 0.80f), p => Ribs.Any(x => MathF.Abs(p.S - x) < Seam * 0.99f) && MathF.Abs(p.H) < Rim);
    }

    private static Vector4 Dark(int who) => Hex(who switch { 0 => 0x4E4430, 1 => 0x443E2E, 2 => 0x5E4A30, _ => 0x2C2E2E });

    private static readonly Vector4 Pale = Hex(0xD6C89C);

    private static void Head(Flesh m, int who, float phase)
    {
        var hull = new Hull
        {
            Length = 0.40f,
            Top = new(0, 0.030, 0.02, 0.070, 0.08, 0.115, 0.18, 0.162, 0.32, 0.188, 0.45, 0.180, 0.55, 0.150, 0.72, 0.130, 1, 0.050),
            Bottom = new(0, -0.040, 0.02, -0.075, 0.08, -0.100, 0.18, -0.122, 0.32, -0.140, 0.45, -0.140, 0.55, -0.130, 0.72, -0.130, 1, -0.060),
            Wide = new(0, 0.030, 0.02, 0.060, 0.08, 0.095, 0.18, 0.128, 0.32, 0.160, 0.44, 0.162, 0.55, 0.140, 0.72, 0.140, 1, 0.060),
            Ridge = 0.9f, Keel = 0.95f, Centre = 0.72f
        };
        m.Begin(KitMaterial.Skin);
        hull.Draw(m, 1, SeaLifeFish.Fewer(m.Lod, 17, 6, 4), SeaLifeFish.Fewer(m.Lod, 16, 7, 4), 1, 1.1f, m.Lod == 2 ? [0.14f, 0.42f] : null);
        Vector4 dark = Dark(who), pale = Hex(0xDCCFA4);
        // Each corner takes one colour or the other, so the plates of the head have to be cut out.
        m.Paint((p, _) => Mix(Mix(dark, Hex(0x7A6844), 0.5f), pale, Smooth(0.05f, -0.75f, p.H)));
        if (m.Lod < 2) m.Paint((p, c) => Mix(c, Dim(Pale, 0.9f), 0.5f * Smooth(0.45f, 0.62f, p.S)));
        if (m.Lod == 0)
        {
            float Mouth(Spot p) => p.H + 0.30f + 1.1f * p.S;
            m.Band(Mouth, -0.045f, 0.045f, Hex(0x2A2218), p => p.S < 0.24f && MathF.Abs(Mouth(p)) < 0.5f);
        }
        Matrix4x4 place = Matrix4x4.CreateTranslation(0, 0.012f, 0.465f);
        if (m.Lod == 0)
        {
            // Plates: a pair before the eyes, a large one on the crown, a ring of others behind the eyes and down the cheeks.
            m.Move(place);
            m.Begin(KitMaterial.Skin);
            void Plate(float s, float h, float side, float along, float across, int sides)
            {
                Vector3 n = side == 0 ? Vector3.UnitY : hull.Normal(s, h, side), at = side == 0 ? hull.At(s, 0) : hull.On(s, h, side);
                m.Patch(at + n * 0.0014f, n, Vector3.UnitZ, along, across, sides, 0.35f);
            }
            Plate(0.30f, 1, 0, 0.026f, 0.017f, 7);
            Plate(0.42f, 1, 0, 0.017f, 0.015f, 6);
            Plate(0.17f, 1, 0, 0.014f, 0.010f, 5);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Plate(0.105f, 0.93f, side, 0.014f, 0.008f, 5);
                Plate(0.225f, 0.90f, side, 0.014f, 0.010f, 6);
                Plate(0.34f, 0.80f, side, 0.016f, 0.012f, 6);
                Plate(0.43f, 0.72f, side, 0.014f, 0.013f, 6);
                Plate(0.33f, 0.42f, side, 0.012f, 0.013f, 6);
                Plate(0.415f, 0.35f, side, 0.013f, 0.014f, 6);
                Plate(0.34f, 0.08f, side, 0.013f, 0.012f, 6);
                Plate(0.42f, -0.02f, side, 0.012f, 0.012f, 6);
                Plate(0.29f, -0.22f, side, 0.013f, 0.010f, 5);
                Plate(0.38f, -0.32f, side, 0.013f, 0.011f, 6);
                Plate(0.13f, 0.30f, side, 0.012f, 0.012f, 5);
            }
            m.Paint((p, _) => Dim(dark, 0.9f + 0.35f * Noise(p.P * 40)));
        }
        m.Move(place);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            SeaLifeFish.Eye(m, Vector3.Transform(hull.On(0.215f, 0.42f, side), place), Vector3.Normalize(hull.Normal(0.215f, 0.42f, side) + new Vector3(0, 0, 0.2f)), 0.0155f, Hex(0x1E1812), 0.75f, 0.45f);
            if (m.Lod > 0) continue;
            // A heavy lid over it, and a nostril high up on the beak.
            m.Begin(KitMaterial.Skin);
            m.Patch(Vector3.Transform(hull.On(0.022f, 0.75f, side), place) + new Vector3(0, 0.001f, 0.003f), Vector3.Normalize(new Vector3(side * 0.3f, 0.6f, 1)), Vector3.UnitY, 0.0042f, 0.0026f, 5);
            m.Paint(Hex(0x14100C));
        }
        // The head keeps level while the body nods.
        float nod = 0.05f * MathF.Sin(MathF.Tau * phase + 0.4f);
        var neck = new Vector3(0, 0, 0.44f);
        m.MoveAll(p => p.Z < 0.44f ? p : neck + Vector3.Transform(p - neck, Matrix4x4.CreateRotationX(nod * Smooth(0.44f, 0.56f, p.Z))));
    }

    private static void Flippers(Flesh m, int who, float phase)
    {
        Vector4 dark = Dark(who);
        float beat = MathF.Tau * phase;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            // Front: a blade bent back at the wrist.
            m.Begin(KitMaterial.Skin);
            int columns = SeaLifeFish.Fewer(m.Lod, 7, 4, 2), rows = SeaLifeFish.Fewer(m.Lod, 15, 6, 3);
            Line chord = new(0, 0.135, 0.12, 0.150, 0.3, 0.190, 0.45, 0.185, 0.65, 0.140, 0.85, 0.085, 1, 0.030), back = new(0, 0, 0.25, -0.02, 0.45, 0.02, 0.7, 0.13, 1, 0.33);
            const float reach = 0.60f;
            var root = new Vector3(side * 0.225f, -0.012f, 0.350f);
            m.Leaf(columns, rows, (s, h) => root + new Vector3(side * reach * h, 0, -back[h] - chord[h] * (s - 0.42f)),
                   (s, h) => 0.027f * (1 - 0.72f * h) * (s is <= 0 or >= 1 || h >= 1 ? 0 : MathF.Pow(4 * s * (1 - s), 0.4f)), Vector3.UnitY);
            m.Paint((p, _) => Mix(Dim(Pale, 0.80f), Pale, p.H), p => p.P.Y < root.Y);
            if (m.Lod == 0)
            {
                // Large plates along the leading edge, small ones behind.
                m.Paint(Pale, p => p.P.Y >= root.Y);
                Plates(m, dark, (s, h) => root + new Vector3(side * reach * h, 0.0014f + 0.027f * (1 - 0.72f * h) * MathF.Pow(MathF.Max(0.02f, 4 * s * (1 - s)), 0.4f), -back[h] - chord[h] * (s - 0.42f)), 13, 4);
            }
            else m.Paint(Mix(dark, Pale, 0.25f), p => p.P.Y >= root.Y);
            // Down hard with the front edge low, up slowly with it raised, and the tip late.
            m.Move((_, at) =>
            {
                float t = (at.X - root.X) * side / reach;
                float up = 0.18f + 0.62f * MathF.Sin(beat - 0.75f * t), twist = -0.55f * MathF.Cos(beat - 0.9f * t) * Smooth(0, 0.5f, t), sweep = 0.20f * MathF.Cos(beat - 0.4f) * t;
                Vector3 q = at - root;
                float middle = -back[MathF.Max(0, t)];
                (float y, float z) = (q.Y * MathF.Cos(twist) + (q.Z - middle) * MathF.Sin(twist), middle + (q.Z - middle) * MathF.Cos(twist) - q.Y * MathF.Sin(twist));
                float bend = up * (0.7f + 0.3f * t);
                return root + new Vector3(side * (t * reach * MathF.Cos(bend)) - side * y * MathF.Sin(bend), t * reach * MathF.Sin(bend) + y * MathF.Cos(bend), z + sweep * reach);
            });

            // Hind: short paddles that trail and steer.
            m.Begin(KitMaterial.Skin);
            var hip = new Vector3(side * 0.165f, -0.012f, -0.330f);
            Line paddle = new(0, 0.095, 0.35, 0.130, 0.7, 0.175, 0.9, 0.150, 1, 0.080);
            Vector3 along = Vector3.Normalize(new Vector3(side * 0.62f, -0.06f, -1)), across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along)) * -side;
            columns = SeaLifeFish.Fewer(m.Lod, 6, 3, 2);
            rows = SeaLifeFish.Fewer(m.Lod, 7, 4, 2);
            m.Leaf(columns, rows, (s, h) => hip + along * (0.285f * h) + across * (paddle[h] * (s - 0.5f)),
                   (s, h) => 0.019f * (1 - 0.7f * h) * (s is <= 0 or >= 1 || h >= 1 ? 0 : MathF.Pow(4 * s * (1 - s), 0.4f)), Vector3.UnitY);
            m.Paint(Dim(Pale, 0.9f));
            if (m.Lod > 0) m.Paint(Mix(dark, Pale, 0.25f), p => p.P.Y > hip.Y - 0.01f);
            else Plates(m, dark, (s, h) => hip + along * (0.285f * h) + across * (paddle[h] * (s - 0.5f)) + Vector3.UnitY * (0.0014f + 0.019f * (1 - 0.7f * h) * MathF.Pow(MathF.Max(0.02f, 4 * s * (1 - s)), 0.4f)), 6, 4);
            float steer = 0.10f * MathF.Sin(beat + 1.2f);
            m.Move((_, at) => hip + Vector3.Transform(at - hip, Matrix4x4.CreateFromAxisAngle(across, steer)));
        }
        if (m.Lod > 0) return;
        m.Begin(KitMaterial.Skin);
        m.Spike(new Vector3(0, -0.02f, -0.44f), new Vector3(0, -0.035f, who == 1 ? -0.66f : -0.55f), 0.030f, 7);
        m.Paint(Mix(dark, Pale, 0.4f));
    }

    /// <summary>What tells the plates from the skin that they lie on: their S begins here.</summary>
    private const float Laid = 2;

    /// <summary>Dark plates laid over a flipper, with the pale skin between them.</summary>
    private static void Plates(Flesh m, Vector4 dark, Func<float, float, Vector3> on, int along, int across)
    {
        bool under = Vector3.Cross(on(0.5f, 0.6f) - on(0.5f, 0.5f), on(0.6f, 0.5f) - on(0.5f, 0.5f)).Y < 0;
        for (int i = 0; i < along; i++)
            for (int k = 0; k < across; k++)
            {
                // The front row is the largest; the others lie between each other like bricks.
                float from = k == 0 ? 0.05f : 0.34f + 0.21f * (k - 1), to = k == 0 ? 0.32f : from + 0.185f, shift = k % 2 * 0.5f;
                float a = (i + shift + 0.07f) / (along + 0.6f), b = (i + shift + 0.93f) / (along + 0.6f);
                if (b > 0.985f || k == across - 1 && b > 0.86f) continue;
                m.Grid(2, 2, (r, c) => on(c == 0 ? from : to, r == 0 ? a : b), (r, c) => new(r * 0.03f, c * 0.03f), (r, c) => new(Laid + c, r), flip: under);
            }
        m.Paint((p, _) => Dim(dark, 0.85f + 0.4f * Noise(p.P * 30)), p => p.S >= Laid);
    }
}
