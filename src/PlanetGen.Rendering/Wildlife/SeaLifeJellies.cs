using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// Jellyfish. They pulse upwards and ahead: the top of the bell leans the way they go, and what hangs from it follows late.
/// Nothing here can be seen through, so they are pale and shine a little by themselves instead.
/// </summary>
internal static class SeaLifeJellies
{
    private const float Shine = 0.16f;

    /// <summary>A bell as it opens and shuts. Places run from the top, 0, to the rim, 1, and once round.</summary>
    /// <param name="Round">Metres to the rim.</param>
    /// <param name="High">Its height against that.</param>
    /// <param name="Lobes">How many times its rim is notched, and how deep.</param>
    private sealed record Bell(float Round, float High, int Lobes, float Notch)
    {
        /// <param name="shut">0 is wide open, 1 pressed together.</param>
        /// <param name="inside">On the hollow side.</param>
        public Vector3 At(float s, float round, float shut, bool inside)
        {
            float a = MathF.Tau * round, u = s * (1 - Notch * (0.5f - 0.5f * MathF.Cos(a * Lobes)) * Smooth(0.6f, 1, s));
            // The rim closes further than the rest, and curls in.
            float wide = MathF.Sin(1.62f * u) * (1 - 0.10f * shut - 0.26f * shut * u * u), high = High * (1 + 0.30f * shut) * (MathF.Cos(1.42f * u) - 0.15f - 0.10f * shut * u * u * u);
            // Shut, the bell turns in at its rim, and the hollow must turn in further.
            if (inside) (wide, high) = (wide * (1 - (0.05f + 0.35f * shut) * (1 - s)), high - High * 0.42f * (1 - s * s));
            return new Vector3(MathF.Cos(a) * wide, high, MathF.Sin(a) * wide) * Round;
        }

        public void Draw(Flesh m, int rows, int columns, float shut, Brush above, Brush below)
        {
            foreach (bool inside in (ReadOnlySpan<bool>)[false, true])
            {
                m.Begin(KitMaterial.Skin);
                int n = inside ? Math.Max(3, rows * 2 / 3) : rows;
                m.Grid(n, columns, (r, c) => At(r / (n - 1f), c / (float)columns, 0, inside), (r, c) => new(r * 0.05f, MathF.Abs(1 - 2f * c / columns) * 0.4f), (r, c) => new(r / (n - 1f), c / (float)columns),
                       wrap: true, flip: !inside);
                m.Paint(inside ? below : above);
                m.Move((p, at) => p.S <= 0 ? At(0, 0, shut, inside) : At(p.S, MathF.Atan2(at.Z, at.X) / MathF.Tau, shut, inside));
            }
        }
    }

    /// <summary>A soft band with a wavy edge that hangs down: two faces, a little apart.</summary>
    /// <param name="wide">Half its width along it.</param>
    private static void Frill(Flesh m, Vector3[] path, Vector3 across, Func<float, float> wide, float ruffle, float seed)
    {
        m.Begin(KitMaterial.Skin);
        int n = path.Length;
        Vector3 out_ = Vector3.Normalize(Vector3.Cross(across, Vector3.UnitY));
        foreach (int face in (ReadOnlySpan<int>)[1, -1])
            m.Grid(n, 3, (r, c) =>
                   {
                       float t = r / (n - 1f), w = wide(t);
                       return path[r] + across * ((c - 1) * w) + out_ * ((c == 1 ? 0 : ruffle * w * MathF.Sin(r * 2.1f + seed + c * 1.6f)) + (c == 1 ? face * 0.04f * w : 0));
                   },
                   (r, c) => new(r * 0.04f, c * 0.02f), (r, c) => new(r / (n - 1f), c - 1), flip: face < 0, still: false, cross: (_, _) => false);
    }

    /// <summary>The bell goes up and leans ahead; the origin is in its middle.</summary>
    private static KitMesh Lean(Flesh m, string name, float lean, float size, Vector3 shift)
    {
        Matrix4x4 turn = Matrix4x4.CreateTranslation(shift) * Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateScale(size);
        m.MoveAll(p => Vector3.Transform(p, turn));
        return m.Finish(name);
    }

    /// <summary>A quick squeeze and a slow opening.</summary>
    private static float Pulse(float phase)
    {
        phase -= MathF.Floor(phase);
        return phase < 0.35f ? Smooth(0, 0.35f, phase) : Smooth(1, 0.35f, phase);
    }

    public static KitMesh Moon(int who, int lod, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.1f, 1 => 1, 2 => 0.85f, _ => 0.4f }, shut = Pulse(phase), beat = MathF.Tau * phase;
        var bell = new Bell(0.155f, 0.62f, 8, 0.055f);
        Vector4 milk = Hex(who == 2 ? 0xDCD0E0u : 0xCFDDE8u, Shine), rim = Hex(0xEAF2F6, Shine), thread = Hex(0xE4EEF4, Shine);
        // Fine channels run from the middle to the rim.
        bell.Draw(m, SeaLifeFish.Fewer(lod, 9, 5, 4), SeaLifeFish.Fewer(lod, 32, 12, 7), shut,
                  (p, _) => Dim(Mix(milk, rim, Smooth(0.72f, 1, p.S)), 0.93f + 0.07f * MathF.Cos(p.H * MathF.Tau * 16) * Smooth(0.25f, 0.7f, p.S)),
                  (p, _) => Dim(milk, 0.86f + 0.08f * MathF.Cos(p.H * MathF.Tau * 16)));

        if (lod < 2)
        {
            // Four horseshoes of eggs that show through the top.
            Vector4 violet = Hex(who switch { 0 => 0xB06A9A, 1 => 0xA47CB4, 2 => 0xC08A9E, _ => 0xC4B0CC }, Shine);
            for (int k = 0; k < 4; k++)
            {
                m.Begin(KitMaterial.Skin);
                int n = SeaLifeFish.Fewer(lod, 11, 6, 3);
                float middle = (k + 0.5f) / 4;
                m.Grid(n, 2, (r, c) =>
                       {
                           // Open towards the middle of the bell.
                           float a = (r / (n - 1f) - 0.5f) * 1.45f * MathF.PI, q = c == 0 ? 0.105f : 0.170f;
                           if (r == 0 || r == n - 1) q = c == 0 ? 0.120f : 0.155f;
                           float x = 0.275f + q * MathF.Cos(a), y = q * MathF.Sin(a), s = MathF.Sqrt(x * x + y * y), round = middle + MathF.Atan2(y, x) / MathF.Tau;
                           Vector3 p = bell.At(s, round, shut, false), n0 = Vector3.Normalize(p + new Vector3(0, 0.12f, 0));
                           return p + n0 * 0.0012f;
                       },
                       (r, c) => new(r * 0.01f, c * 0.01f), (r, c) => new(r / (n - 1f), c), flip: false, still: false);
                m.Paint((p, _) => Dim(violet, p.H > 0.5f ? 1.08f : 0.86f));
            }
            // A fringe of short threads.
            m.Begin(KitMaterial.Skin);
            int threads = SeaLifeFish.Fewer(lod, 64, 20, 0);
            for (int i = 0; i < threads; i++)
            {
                float round = (i + 0.5f) / threads;
                Vector3 root = bell.At(0.985f, round, shut, false), out_ = Vector3.Normalize(new Vector3(root.X, 0, root.Z));
                // They trail: out when the rim comes in.
                float swing = 0.35f * MathF.Sin(beat - 0.9f), length = 0.040f * (0.7f + 0.6f * Noise(new Vector3(i * 1.3f, 2, who)));
                m.Spike(root, root + Vector3.Normalize(-Vector3.UnitY + out_ * swing + new Vector3(0, 0, -0.25f)) * length, 0.0009f);
            }
            m.Paint(thread);
        }

        // Four arms with ruffled edges round the mouth.
        for (int k = 0; k < 4; k++)
        {
            float a = MathF.Tau * k / 4;
            var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            int n = SeaLifeFish.Fewer(lod, 10, 5, 3);
            var path = new Vector3[n];
            float top = bell.At(0, 0, shut, true).Y;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                path[i] = o * (0.010f + 0.055f * MathF.Pow(t, 0.8f) * (1 - 0.35f * shut) + 0.010f * t * MathF.Sin(beat - 4 * t + k)) + new Vector3(0, top + 0.004f - 0.175f * t, -0.028f * t * t);
            }
            Frill(m, path, new Vector3(-o.Z, 0, o.X), t => 0.013f * MathF.Sin(MathF.PI * MathF.Min(1, 0.25f + 0.75f * t)) + 0.0012f, 0.75f, k * 1.3f);
            m.Paint((p, _) => Dim(Mix(Hex(0xDDE4EC, Shine), Hex(0xF0EEF4, Shine), MathF.Abs(p.H)), p.H == 0 ? 0.86f : 1));
        }
        return Lean(m, "MoonJelly", 0.62f, size, new Vector3(0, -0.02f, 0));
    }

    public static KitMesh LionsMane(int who, int lod, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.15f, 1 => 1, 2 => 0.8f, _ => 0.35f }, shut = Pulse(phase), beat = MathF.Tau * phase;
        var bell = new Bell(0.42f, 0.50f, 8, 0.20f);
        Vector4 light = Hex(who switch { 0 => 0xD88A48, 1 => 0xD0743C, 2 => 0xDDA860, _ => 0xE2B474 }, Shine * 0.8f), deep = Hex(who switch { 0 => 0x9A3A22, 1 => 0x8A2E1E, 2 => 0xA85A2C, _ => 0xB06A3A }, Shine * 0.8f);
        // Dark in the middle, a paler ring, and dark ribs that run out to the notches.
        bell.Draw(m, SeaLifeFish.Fewer(lod, 8, 5, 4), SeaLifeFish.Fewer(lod, 32, 16, 8), shut,
                  (p, _) => Dim(Mix(Mix(deep, light, Smooth(0.18f, 0.55f, p.S)), Mix(light, deep, 0.45f), Smooth(0.75f, 1, p.S)), 0.92f + 0.10f * MathF.Cos(p.H * MathF.Tau * 16) * Smooth(0.3f, 0.6f, p.S)),
                  (p, _) => Mix(deep, light, 0.25f * p.S));

        // Frilled curtains under the mouth.
        int curtains = SeaLifeFish.Fewer(lod, 8, 4, 2);
        for (int k = 0; k < curtains; k++)
        {
            float a = MathF.Tau * (k + 0.5f) / curtains, far = 0.62f + 0.35f * Noise(new Vector3(k * 2.1f, 3, who));
            var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            int n = SeaLifeFish.Fewer(lod, 11, 5, 3);
            var path = new Vector3[n];
            float top = bell.At(0.12f, 0, shut, true).Y;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                path[i] = o * (0.045f + 0.085f * MathF.Sin(MathF.PI * 0.75f * t) + 0.035f * t * MathF.Sin(beat - 4.5f * t + k)) + new Vector3(0, top + 0.01f - far * t, -0.22f * t * t);
            }
            Frill(m, path, new Vector3(-o.Z, 0, o.X), t => 0.062f * MathF.Pow(1 - t, 0.5f) + 0.003f, 0.8f, k * 1.7f);
            m.Paint((p, _) => Dim(Mix(deep, Hex(0xE6B48C, Shine), 0.35f + 0.55f * MathF.Abs(p.H)), 0.85f + 0.2f * Noise(new Vector3(p.S * 14, p.H * 2, k))));
        }

        // The mane: eight sheaves of long threads.
        int threads = SeaLifeFish.Fewer(lod, 56, 24, 8), joints = SeaLifeFish.Fewer(lod, 6, 4, 3);
        for (int i = 0; i < threads; i++)
        {
            int sheaf = i % 8;
            float round = (sheaf + 0.5f + 0.75f * (Noise(new Vector3(i * 1.37f, 8, 0)) - 0.5f)) / 8, far = 1.05f + 1.25f * Noise(new Vector3(i * 0.77f, 1, who));
            float s = 0.66f + 0.18f * Noise(new Vector3(i * 2.9f, 4, 4));
            Vector3 root = bell.At(s, round, shut, true), out_ = Vector3.Normalize(new Vector3(root.X, 0, root.Z));
            var path = new Vector3[joints];
            var radius = new float[joints];
            for (int j = 0; j < joints; j++)
            {
                float t = j / (joints - 1f), late = beat - 5 * t + sheaf * 0.4f;
                path[j] = root + new Vector3(0, 0.012f * (1 - t) - far * t, -0.42f * far * t * t) + out_ * (0.10f * MathF.Sin(MathF.PI * 0.8f * t) + 0.05f * t * MathF.Sin(late))
                          + new Vector3(-out_.Z, 0, out_.X) * (0.06f * t * MathF.Cos(late + i));
                radius[j] = j == joints - 1 ? 0 : 0.0045f * (1 - 0.6f * t);
            }
            m.Begin(KitMaterial.Skin);
            m.Tube(path, radius, 3, Vector3.UnitX);
            float shade = 0.8f + 0.35f * Noise(new Vector3(i * 3.1f, 0, 0));
            m.Paint((p, _) => Dim(Mix(deep, Hex(0xEBC08E, Shine), 0.25f + 0.7f * p.S), shade));
        }
        // The origin is in the bell, near its rim: the threads hang far below it.
        return Lean(m, "LionsMane", 0.55f, size, new Vector3(0, 0.05f, 0));
    }

    /// <summary>A comb jelly: a glass barrel that eight rows of beating combs drive mouth first; the light breaks into colours on them.</summary>
    public static KitMesh Comb(int who, int lod, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.1f, 1 => 1, 2 => 0.85f, _ => 0.5f }, beat = MathF.Tau * phase, swell = 1 + 0.025f * MathF.Sin(beat);
        const float half = 0.058f;
        Line round = new(0, 0, 0.03, 0.013, 0.10, 0.026, 0.25, 0.038, 0.45, 0.043, 0.65, 0.040, 0.82, 0.030, 0.93, 0.019, 1, 0.010);
        Vector3 At(float s, float turn, float off)
        {
            // Between the combs it is a little hollow.
            float a = MathF.Tau * turn, r = round[s] * (1 + 0.045f * MathF.Cos(8 * a)) * swell + off;
            return new Vector3(MathF.Cos(a) * r * 0.90f, MathF.Sin(a) * r, half * (2 * s - 1));
        }
        int rows = SeaLifeFish.Fewer(lod, 14, 7, 5), columns = SeaLifeFish.Fewer(lod, 24, 8, 5);
        Vector4 glass = Hex(who == 2 ? 0xD8D0E6u : 0xC4D6E4u, 0.3f), dark = Hex(0x8FA6BC, 0.3f);
        m.Begin(KitMaterial.Skin);
        m.Grid(rows, columns, (r, c) => At(r / (rows - 1f), c / (float)columns, 0), (r, c) => new(r * 0.02f, MathF.Abs(1 - 2f * c / columns) * 0.1f), (r, c) => new(r / (rows - 1f), c / (float)columns), wrap: true, flip: true, still: false);
        m.Paint((p, _) => Mix(glass, dark, 0.45f * (0.5f - 0.5f * MathF.Cos(p.H * MathF.Tau * 8)) + 0.25f * Smooth(0.75f, 1, p.S)));
        // The mouth, a slit at the front end.
        m.Begin(KitMaterial.Skin);
        m.Grid(2, columns, (r, c) => r == 1 ? new Vector3(0, 0, half * 0.80f) : At(1, c / (float)columns, 0), (r, c) => new(r * 0.01f, c * 0.004f), (r, c) => new(r, c), wrap: true, flip: true, still: false);
        m.Paint((p, _) => p.S > 0.5f ? Hex(0x5C7088, 0.2f) : glass);
        if (lod == 2) return Turned();

        // The combs: each plate shines in the next colour of the rainbow.
        uint[] rainbow = [0xFF5A50, 0xFFB040, 0xE8F060, 0x60F090, 0x50C8FF, 0x7078FF, 0xD060F0];
        int plates = SeaLifeFish.Fewer(lod, 20, 6, 0);
        for (int k = 0; k < 8; k++)
            for (int i = 0; i < plates; i++)
            {
                m.Begin(KitMaterial.Skin);
                // The colours run down the row, and fade towards its ends.
                float s = 0.13f + 0.72f * i / plates, step = 0.72f / plates, stand = 0.0009f + 0.0011f * (0.5f + 0.5f * MathF.Sin(beat * 2 - i * 1.3f));
                float along = i / (plates - 1f), hue = along * 9 + k * 0.7f;
                int colour = (int)hue % 7;
                Vector4 shine = Mix(Hex(rainbow[colour], 0.7f), Hex(rainbow[(colour + 1) % 7], 0.7f), hue - (int)hue);
                m.Grid(2, 2, (r, c) => At(s + step * 0.62f * r, k / 8f + (c - 0.5f) * (r == 0 ? 0.034f : 0.030f), r == 0 ? stand : 0.0007f), (r, c) => new(r * 0.004f, c * 0.004f), (r, c) => new(r, c), flip: true, still: false);
                m.Paint(Mix(Hex(0xDCEAF4, 0.45f), shine, 0.15f + 0.6f * MathF.Sin(MathF.PI * (0.08f + 0.84f * along))));
            }
        // Two fishing lines out of their pockets, with side threads.
        int joints = SeaLifeFish.Fewer(lod, 12, 5, 3);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var path = new Vector3[joints];
            var radius = new float[joints];
            for (int j = 0; j < joints; j++)
            {
                float t = j / (joints - 1f);
                path[j] = new Vector3(side * (0.026f + 0.045f * MathF.Sin(1.8f * t)), -0.055f * t * t + 0.012f * t * MathF.Sin(beat - 5 * t + side), -0.022f - 0.26f * t);
                radius[j] = j == joints - 1 ? 0 : 0.0011f * (1 - 0.5f * t);
            }
            m.Begin(KitMaterial.Skin);
            m.Tube(path, radius, 3, Vector3.UnitY);
            if (lod == 0)
                for (int j = 2; j < joints - 1; j++)
                    m.Spike(path[j], path[j] + new Vector3(side * 0.010f, -0.030f, -0.016f + 0.008f * MathF.Sin(beat - j)), 0.0006f);
            m.Paint(Hex(0xE8D8DC, 0.25f));
        }
        return Turned();

        KitMesh Turned()
        {
            // It rolls a little as it goes.
            Matrix4x4 roll = Matrix4x4.CreateRotationZ(0.12f * MathF.Sin(beat)) * Matrix4x4.CreateRotationX(-0.12f) * Matrix4x4.CreateScale(size);
            m.MoveAll(p => Vector3.Transform(p, roll));
            return m.Finish("CombJelly");
        }
    }
}
