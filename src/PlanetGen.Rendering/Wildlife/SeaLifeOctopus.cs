using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A soft bag along a bent line, and what is needed to set something on it.</summary>
/// <param name="measure">The radius that its texture is laid out for.</param>
internal sealed class Bag(Vector3[] path, float[] radius, Vector3 side, float? measure = null)
{
    public int Count => path.Length;

    /// <summary>The middle at a place along it, 0..1, and which way it goes there.</summary>
    public (Vector3 At, Vector3 Along, float Radius) Middle(float t)
    {
        float f = Math.Clamp(t, 0, 1) * (path.Length - 1);
        int i = Math.Min((int)f, path.Length - 2);
        return (Vector3.Lerp(path[i], path[i + 1], f - i), Vector3.Normalize(path[i + 1] - path[i]), radius[i] + (radius[i + 1] - radius[i]) * (f - i));
    }

    /// <summary>A place on its skin and which way is out.</summary>
    /// <param name="turn">Turns round it: 0 on the side it was given.</param>
    public (Vector3 At, Vector3 Out) Skin(float t, float turn)
    {
        var (at, along, r) = Middle(t);
        Vector3 x = Vector3.Normalize(side - along * Vector3.Dot(side, along)), y = Vector3.Cross(along, x);
        Vector3 out_ = x * MathF.Cos(MathF.Tau * turn) + y * MathF.Sin(MathF.Tau * turn);
        return (at + out_ * r, out_);
    }

    public void Draw(Flesh m, int sides, float flat = 1, float grain = 1) => m.Tube(path, radius, sides, side, flat, grain, measure);

    /// <summary>Gives the far end a round cap in place of a point.</summary>
    public Bag Rounded(float cap)
    {
        int n = path.Length;
        if (n < 7) return this;
        Vector3 tip = path[^1], back = Vector3.Normalize(path[^3] - tip);
        (path[^2], radius[^2]) = (tip + back * (0.12f * cap), 0.50f * cap);
        (path[^3], radius[^3]) = (tip + back * (0.45f * cap), 0.86f * cap);
        return this;
    }
}

/// <summary>Octopuses: the common one, that swims with its arms behind it, creeps and sits, and the dumbo of the deep sea.</summary>
internal static class SeaLifeOctopus
{
    /// <summary>Metres that it creeps in a cycle.</summary>
    public const float Crawl = 0.14f;

    private const int Arms = 8;

    /// <summary>The colours of soft skin: they are decided by where on the skin a place is, never by where the pose has put it.</summary>
    private static Brush Mottled(uint ground, uint pale, uint dark, float seed, float along, float round) => (p, _) =>
    {
        float n = Noise(new Vector3(p.S * along, p.H * round, seed)), k = Noise(new Vector3(p.S * along * 2.7f, p.H * round * 2.7f, seed + 9));
        Vector4 c = Mix(Hex(ground), Hex(pale), 0.75f * Smooth(0.55f, 0.8f, n));
        return Dim(Mix(c, Hex(dark), 0.6f * Smooth(0.45f, 0.2f, n)), 0.84f + 0.32f * k);
    };

    /// <summary>Eight arms and the web between their roots.</summary>
    /// <param name="arm">Where an arm is: its number and a row along it.</param>
    /// <param name="inward">Where the suckers of an arm point.</param>
    /// <param name="web">How many rows of an arm the web reaches down.</param>
    private static void DrawArms(Flesh m, Func<int, Vector3[]> arm, Func<int, Vector3> inward, Func<float, float> thick, int web, float sag, Brush skin, uint suckers, Vector3 mouth)
    {
        int sides = SeaLifeFish.Fewer(m.Lod, 5, 4, 3);
        var paths = new Vector3[Arms][];
        for (int k = 0; k < Arms; k++)
        {
            m.Begin(KitMaterial.Skin);
            Vector3[] path = paths[k] = arm(k);
            var radius = new float[path.Length];
            for (int i = 0; i < path.Length; i++) radius[i] = i == path.Length - 1 ? 0 : thick(i / (path.Length - 1f));
            m.Tube(path, radius, sides, inward(k), 0.85f, 2);
            int seed = k * 3;
            m.Paint((p, c) => skin(p with { S = 0.3f + p.S * 1.4f + seed }, c));
            // The underside is pale, with the suckers in two rows on it.
            if (m.Lod == 2) continue;
            int rows = path.Length - 1;
            m.Paint((p, c) => Mix(Dim(Hex(suckers), 0.72f + 0.28f * MathF.Abs(MathF.Cos(MathF.PI * 0.5f * p.S * rows))), c, Smooth(0.12f, 0.42f, p.H)), p => p.H < 0.4f);
        }
        // Two skins, a little apart; between two arms the web hangs in.
        int columns = m.Lod == 2 ? Arms : Arms * 2;
        for (int face = 0; face < 2; face++)
        {
            m.Begin(KitMaterial.Skin);
            float off = face == 0 ? 0 : 0.0035f;
            // The inner one closes over the mouth, and the two share their rim.
            Vector3 beak = Vector3.Zero;
            foreach (Vector3[] path in paths) beak += path[0] / Arms;
            beak += Vector3.Normalize(mouth - beak) * 0.006f;
            m.Grid(web + 1, columns, (r, c) =>
                   {
                       if (face == 1 && r == 0) return beak;
                       int k = m.Lod == 2 ? c : c / 2;
                       Vector3 p = paths[k][r];
                       if (m.Lod < 2 && c % 2 == 1)
                       {
                           p = (p + paths[(k + 1) % Arms][r]) / 2;
                           p = Vector3.Lerp(p, paths[k][Math.Max(0, r - 1)] * 0.5f + paths[(k + 1) % Arms][Math.Max(0, r - 1)] * 0.5f, sag * r / web);
                       }
                       return r == web ? p : p + (mouth - p) * (off / MathF.Max(0.01f, Vector3.Distance(mouth, p)));
                   },
                   (r, c) => new(r * 0.03f, c * 0.03f), (r, c) => new(r / (float)web, MathF.Abs(1 - 2f * c / columns)), wrap: true, flip: face == 1, still: false);
            if (face == 0) m.Paint((p, c) => Dim(skin(p with { S = 2.2f + p.S * 0.4f }, c), 0.95f));
            else m.Paint(Dim(Hex(suckers), 0.85f));
        }
    }

    /// <summary>A knob with an eye in it. The pupil is a level slit.</summary>
    private static void Eye(Flesh m, Vector3 at, Vector3 out_, Vector3 up, float r, uint lid, uint iris, bool slit)
    {
        if (m.Lod == 2) return;
        up = Vector3.Normalize(up - out_ * Vector3.Dot(up, out_));
        Vector3 x = Vector3.Cross(up, out_);
        m.Begin(KitMaterial.Skin);
        int round = SeaLifeFish.Fewer(m.Lod, 10, 5, 4);
        float[] ring = m.Lod == 0 ? [2.1f, 1.55f, 1.0f, 0.7f] : [1.9f, 0.9f];
        m.Grid(ring.Length, round, (i, c) =>
               {
                   float a = MathF.Tau * c / round, q = ring[i], lift = q > 2 ? -0.7f : q > 1.8f ? -0.4f : q > 1.2f ? 0.25f : q > 0.95f ? 0.72f : 0.70f;
                   return at + (x * MathF.Cos(a) + up * MathF.Sin(a)) * (q * r) + out_ * (lift * r);
               },
               (i, c) => new(i * 0.004f, c * 0.004f), (i, _) => new(ring[i], 0), wrap: true, flip: true, still: false);
        m.Paint((p, _) => Dim(Hex(lid), p.S < 1.2f ? 0.72f : 1));
        SeaLifeFish.Eye(m, at + out_ * (0.62f * r), out_, r * 0.86f, Hex(iris), slit ? 0.12f : 0.7f, 0.4f);
        if (!slit || m.Lod > 0) return;
        m.Begin(KitMaterial.Skin);
        m.Patch(at + out_ * (r * (0.62f + 0.36f * 0.86f)), out_, x, r * 0.60f, r * 0.17f, 8);
        m.Paint(Hex(0x0A0A0C));
    }

    public static KitMesh Octopus(int who, int lod, Motion motion, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.05f, 1 => 1.2f, 2 => 0.95f, _ => 0.45f }, reach = who == 3 ? 0.40f : 0.52f, beat = MathF.Tau * phase;
        uint ground = who switch { 0 => 0x9C5A42, 1 => 0x8A4836, 2 => 0x8E7A60, _ => 0xA8765A }, pale = who == 2 ? 0xD0C2A4u : 0xD9B798u, dark = who == 2 ? 0x54483Au : 0x4E261Eu;
        Brush skin = Mottled(ground, pale, dark, who * 5, 9, 4.5f);
        bool swims = motion == Motion.Swim, walks = motion == Motion.Walk;
        // How far the bag is squeezed: water shoots out, and the arms are swept together.
        float jet = 0.5f + 0.5f * MathF.Sin(beat), breath = swims ? 1 - 0.17f * jet : 1 + 0.045f * MathF.Sin(beat);

        float sway = walks ? 0.008f * MathF.Sin(beat) : 0;
        Vector3[] spine = swims
            ? [new(0, 0, -0.055f), new(0, 0.005f, -0.012f), new(0, 0.007f, 0.030f), new(0, 0.004f, 0.105f), new(0, -0.004f, 0.185f)]
            : walks
                ? [new(0, 0.034f, 0), new(0, 0.074f, 0.006f), new(sway, 0.106f, -0.012f), new(sway * 2, 0.132f, -0.072f), new(sway * 3, 0.104f + sway, -0.148f)]
                : [new(0, 0.024f, 0), new(0, 0.056f, 0.008f), new(0, 0.080f, -0.010f), new(0, 0.090f, -0.066f), new(0.004f, 0.056f, -0.132f)];
        int rows = SeaLifeFish.Fewer(lod, 18, 8, 5);
        Vector3[] path = Flesh.Smooth(spine, rows - 1);
        Line round = new(0, 0.036, 0.14, 0.044, 0.26, 0.042, 0.40, 0.037, 0.54, 0.055, 0.72, 0.067, 0.86, 0.058, 0.95, 0.034, 1, 0);
        var radius = new float[rows];
        for (int i = 0; i < rows; i++)
        {
            float t = i / (rows - 1f);
            radius[i] = round[t] * (1 + (breath - 1) * Smooth(0.35f, 0.6f, t));
        }
        Bag bag = new Bag(path, radius, Vector3.UnitX, 0.067f).Rounded(0.046f * breath);
        m.Begin(KitMaterial.Skin);
        bag.Draw(m, SeaLifeFish.Fewer(lod, 14, 8, 4), 1, 2);
        m.Paint(skin);

        // Warts on the bag, and a horn over each eye.
        if (lod == 0)
        {
            m.Begin(KitMaterial.Skin);
            for (int i = 0; i < 16; i++)
            {
                float t = 0.44f + 0.40f * Noise(new Vector3(i * 1.7f, 3, 1)), turn = (swims ? 0 : 0.5f) + 0.5f * ((i * 0.618f) % 1);
                var (at, out_) = bag.Skin(t, turn);
                m.Spike(at - out_ * 0.002f, at + out_ * (swims ? 0.003f : 0.0075f), 0.0042f, 5);
            }
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                var (at, out_) = bag.Skin(0.29f, swims ? side > 0 ? 0.17f : 0.33f : side > 0 ? -0.06f : 0.56f);
                m.Spike(at, at + out_ * (swims ? 0.006f : 0.017f), 0.005f, 5);
            }
            m.Paint((p, _) => Dim(Mix(Hex(ground), Hex(pale), 0.35f), 0.9f + 0.2f * p.H));
        }
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var (at, out_) = bag.Skin(0.225f, swims ? side > 0 ? 0.09f : 0.41f : side > 0 ? -0.06f : 0.56f);
            Eye(m, at - out_ * 0.004f, out_, swims ? Vector3.UnitY : bag.Middle(0.225f).Along, 0.0118f, ground, 0xC9A65A, slit: true);
        }

        int along = SeaLifeFish.Fewer(lod, swims ? 15 : 19, 8, 3);
        Vector3 Out(int k) => swims
            ? new Vector3(MathF.Cos(MathF.Tau * (k + 0.5f) / Arms), MathF.Sin(MathF.Tau * (k + 0.5f) / Arms), 0)
            : new Vector3(MathF.Sin(MathF.Tau * (k + 0.5f) / Arms), 0, MathF.Cos(MathF.Tau * (k + 0.5f) / Arms));
        Vector3[] Arm(int k)
        {
            Vector3 o = Out(k);
            if (swims)
            {
                Vector3 aside = Vector3.Cross(Vector3.UnitZ, o);
                float flare = 0.012f + 0.075f * (1 - jet), length = reach * (0.94f + 0.10f * Noise(new Vector3(k * 1.9f, 1, 2)));
                var p = new Vector3[along];
                for (int i = 0; i < along; i++)
                {
                    float t = i / (along - 1f), out_ = 0.026f + flare * MathF.Sin(MathF.PI * MathF.Pow(t, 0.7f)) * (1 - 0.35f * t) - 0.008f * t;
                    p[i] = new Vector3(0, -0.030f * t * t, -0.045f - length * t) + o * out_ + aside * (0.030f * t * MathF.Sin(beat - 5.5f * t + k * 0.8f) + 0.02f * t * (k % 2 == 0 ? 1 : -1));
                }
                return p;
            }
            // On the ground: out over the knee of the web, down, and along the floor to a tip that curls.
            float hand = k % 2 == 0 ? 1 : -1, coil = walks ? 1 : 1.9f, far = reach * (walks ? 0.56f : 0.34f) * (0.85f + 0.3f * Noise(new Vector3(k * 2.7f, 5, who)));
            var (ahead, swing, _) = Limbs.Step(phase + k * 0.375f, Crawl, 0.625f);
            float lift = walks ? 0.030f * MathF.Sin(MathF.PI * swing) : 0, feel = walks ? 0 : 0.012f * MathF.Sin(beat + k * 2.1f);
            if (!walks) ahead = 0;
            Vector3 Turned(float a) => new(o.X * MathF.Cos(a) + o.Z * MathF.Sin(a), 0, o.Z * MathF.Cos(a) - o.X * MathF.Sin(a));
            float high = walks ? 0.050f : 0.036f;
            Vector3 go = Vector3.UnitZ * ahead, knee = o * 0.078f + new Vector3(0, high, 0) + go * 0.15f, down = o * (far * 0.62f) + new Vector3(0, 0.0105f + lift, 0) + go * 0.8f;
            Vector3 mid = o * far + Turned(0.6f * hand) * 0.02f + new Vector3(0, 0.0075f + lift * 0.8f, 0) + go;
            Vector3 bend = mid + Turned(0.75f * hand * coil) * (0.17f * reach), curl = bend + Turned(1.7f * hand * coil) * (0.11f * reach + feel), tip = curl + Turned(3.0f * hand * coil) * (0.07f * reach) + new Vector3(0, 0.004f + (walks ? 0 : 0.003f + feel * 0.2f), 0);
            bend.Y = 0.0055f + lift * 0.6f;
            curl.Y = 0.0040f + lift * 0.6f;
            if (lod == 2) return [o * 0.026f + new Vector3(0, high, 0), down, bend];
            return Flesh.Smooth([o * 0.026f + new Vector3(0, high - 0.004f, 0), knee, down, mid, bend, curl, tip], along - 1);
        }
        DrawArms(m, Arm, k => swims ? -Out(k) : -Vector3.UnitY, t => 0.0155f * MathF.Pow(1 - t, 0.85f) + 0.0016f, SeaLifeFish.Fewer(lod, 4, 2, 1), 0.55f, skin, 0xDCC4AE, swims ? new Vector3(0, 0, -0.30f) : new Vector3(0, -0.10f, 0));

        m.MoveAll(p => p * size);
        if (swims) return m.Finish("Octopus");
        float lowest = m.Lowest();
        m.MoveAll(p => p - new Vector3(0, lowest, 0));
        return m.Finish("Octopus");
    }

    /// <summary>It rows with two ears, and opens and shuts its arms like an umbrella.</summary>
    public static KitMesh Dumbo(int who, int lod, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.1f, 1 => 1, 2 => 0.9f, _ => 0.5f }, beat = MathF.Tau * phase, open = 0.5f + 0.5f * MathF.Sin(beat + 0.8f);
        uint ground = who switch { 0 => 0xE0A88A, 1 => 0xDE9C7C, 2 => 0xD8B4A8, _ => 0xECC0A6 }, pale = 0xF2DCCB, dark = 0xB87860;
        Brush skin = Mottled(ground, pale, dark, who * 7, 5, 3);
        int rows = SeaLifeFish.Fewer(lod, 15, 7, 4);
        Vector3[] path = Flesh.Smooth([new(0, 0, -0.045f), new(0, 0.002f, -0.010f), new(0, 0.004f, 0.026f), new(0, 0.004f, 0.062f), new(0, 0, 0.096f)], rows - 1);
        Line round = new(0, 0.040, 0.15, 0.051, 0.35, 0.053, 0.6, 0.051, 0.8, 0.043, 0.93, 0.028, 1, 0);
        var radius = new float[rows];
        for (int i = 0; i < rows; i++) radius[i] = round[i / (rows - 1f)];
        Bag bag = new Bag(path, radius, Vector3.UnitX).Rounded(0.034f);
        m.Begin(KitMaterial.Skin);
        bag.Draw(m, SeaLifeFish.Fewer(lod, 14, 7, 4), 0.94f, 3);
        m.Paint(skin);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var (at, out_) = bag.Skin(0.20f, side > 0 ? 0.03f : 0.47f);
            Eye(m, at - out_ * 0.003f, out_, Vector3.UnitY, 0.0096f, ground, 0x2A2224, slit: false);

            m.Begin(KitMaterial.Skin);
            var root = new Vector3(side * 0.036f, 0.024f, 0.046f);
            Vector3 outward = Vector3.Normalize(new Vector3(side, 0.35f, 0.05f)), chord = -Vector3.UnitZ, normal = Vector3.Normalize(Vector3.Cross(chord, outward)) * side;
            Line ear = new(0, 0.026, 0.3, 0.044, 0.65, 0.050, 0.9, 0.034, 1, 0.018);
            m.Leaf(SeaLifeFish.Fewer(lod, 6, 3, 2), SeaLifeFish.Fewer(lod, 7, 4, 2), (s, h) => root + outward * (0.105f * h * (1 - 0.3f * (2 * s - 1) * (2 * s - 1) * h)) + chord * (ear[h] * (s - 0.5f) + 0.012f * h * h),
                   (s, h) => 0.0042f * (s is <= 0 or >= 1 || h >= 1 ? 0 : 1 - 0.6f * h), normal, 3);
            m.Paint((p, _) => Mix(Hex(ground), Hex(pale), 0.2f + 0.5f * p.H));
            m.Move((_, at_) =>
            {
                float far = Math.Clamp(Vector3.Dot(at_ - root, outward) / 0.105f, 0, 1), turn = side * (0.80f * MathF.Sin(beat - 1.3f * far) * (0.5f + 0.5f * far) + 0.15f);
                return root + Vector3.Transform(at_ - root, Matrix4x4.CreateFromAxisAngle(Vector3.UnitZ, turn));
            });
        }
        int along = SeaLifeFish.Fewer(lod, 9, 5, 3);
        Vector3 Out(int k) => new(MathF.Cos(MathF.Tau * (k + 0.5f) / Arms), MathF.Sin(MathF.Tau * (k + 0.5f) / Arms), 0);
        DrawArms(m, k =>
                 {
                     var p = new Vector3[along];
                     for (int i = 0; i < along; i++)
                     {
                         float t = i / (along - 1f);
                         p[i] = Out(k) * (0.032f + (0.030f + 0.055f * open) * MathF.Sin(1.9f * MathF.Pow(t, 0.8f))) + new Vector3(0, -0.012f * t * t, -0.035f - 0.135f * t * (1 - 0.18f * open));
                     }
                     return p;
                 },
                 k => -Out(k), t => 0.0088f * (1 - t) + 0.0012f, SeaLifeFish.Fewer(lod, 7, 3, 1), 0.35f, skin, 0xEBD0C0, new Vector3(0, 0, -0.14f));
        float rise = 0.006f * MathF.Sin(beat + 2.2f);
        m.MoveAll(p => new Vector3(p.X, p.Y + rise, p.Z + 0.03f) * size);
        return m.Finish("DumboOctopus");
    }
}
