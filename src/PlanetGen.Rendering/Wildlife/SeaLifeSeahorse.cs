using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A seahorse: upright in its rings of bone, driven by the fin on its back that flutters faster than the eye can follow.</summary>
internal static class SeaLifeSeahorse
{
    public static KitMesh Draw(int who, int lod, float phase)
    {
        var m = new Flesh(lod);
        float size = who switch { 0 => 1.0f, 1 => 1.08f, 2 => 0.95f, _ => 0.4f }, beat = MathF.Tau * phase;
        uint ground = who switch { 0 => 0xC9A24A, 1 => 0xB4683A, 2 => 0x6E6450, _ => 0xD2B878 }, pale = who switch { 0 => 0xEEDCA0, 1 => 0xE0AC7C, 2 => 0xB8AC90, _ => 0xF0E4BC }, dark = who == 2 ? 0x38322Au : 0x7A4A28u;

        // Down the neck, over the belly, and into a tail that rolls up forwards. The father has the pouch.
        float roll = 0.10f * MathF.Sin(beat);
        Vector3[] spine =
        [
            new(0, 0.052f, 0.004f), new(0, 0.040f, -0.006f), new(0, 0.022f, -0.004f), new(0, 0.002f, 0.004f), new(0, -0.018f, 0.002f), new(0, -0.038f, -0.008f),
            new(0, -0.056f, -0.008f + 0.02f * roll), new(0, -0.068f, 0.004f + 0.03f * roll), new(0, -0.064f, 0.016f + 0.03f * roll), new(0, -0.054f, 0.015f + 0.02f * roll), new(0, -0.053f, 0.007f + 0.01f * roll)
        ];
        int rows = SeaLifeFish.Fewer(lod, 37, 13, 7), sides = SeaLifeFish.Fewer(lod, 7, 5, 3);
        Vector3[] path = Flesh.Smooth(spine, rows - 1);
        Line round = new(0, 0.0072, 0.10, 0.0075, 0.20, 0.0102, 0.30, who == 1 ? 0.0148 : 0.0132, 0.40, who == 1 ? 0.0140 : 0.0110, 0.48, 0.0078, 0.60, 0.0056, 0.80, 0.0036, 0.95, 0.0022, 1, 0);
        var radius = new float[rows];
        // Every other row is the ridge of a ring.
        for (int i = 1; i < rows; i++) radius[i] = round[i / (rows - 1f)] * (lod == 0 ? i % 2 == 0 ? 1.10f : 0.93f : 1);
        var bag = new Bag(path, radius, Vector3.UnitX);
        m.Begin(KitMaterial.Skin);
        bag.Draw(m, sides, 1.0f, 6);
        m.Paint((p, _) =>
        {
            // H is 0 on the left side and 1 on the right.
            float ring = lod == 0 ? 0.82f + 0.26f * (0.5f + 0.5f * MathF.Cos(MathF.PI * p.S * (rows - 1))) : 0.95f, blotch = Noise(new Vector3(p.S * 13, 1.5f + MathF.Abs(p.H - 0.5f) * 3, who * 4));
            Vector4 c = Mix(Hex(ground), Hex(pale), 0.65f * Smooth(0.55f, 0.8f, blotch));
            if (who == 2) c = Mix(c, Hex(dark), 0.75f * Smooth(0.2f, 0.7f, MathF.Sin(p.S * 62)));
            return Dim(Mix(c, Hex(dark), 0.45f * Smooth(0.42f, 0.2f, blotch)), ring);
        });

        // The head: a horse's, on the neck at a right angle, with a snout like a pipe.
        float nod = 0.05f * MathF.Sin(beat + 1);
        var hull = new Hull
        {
            Length = 0.046f, Centre = 0.72f,
            Top = new(0, 0.050, 0.04, 0.062, 0.10, 0.045, 0.34, 0.052, 0.44, 0.110, 0.54, 0.200, 0.68, 0.245, 0.82, 0.225, 0.93, 0.150, 1, 0.040),
            Bottom = new(0, -0.050, 0.04, -0.070, 0.10, -0.055, 0.34, -0.060, 0.46, -0.110, 0.58, -0.190, 0.72, -0.235, 0.86, -0.205, 0.95, -0.120, 1, -0.040),
            Wide = new(0, 0.040, 0.04, 0.052, 0.10, 0.042, 0.34, 0.046, 0.46, 0.095, 0.58, 0.148, 0.72, 0.160, 0.86, 0.138, 0.95, 0.080, 1, 0)
        };
        Matrix4x4 place = Matrix4x4.CreateRotationX(0.42f + nod) * Matrix4x4.CreateTranslation(0, 0.0555f, 0.0035f);
        m.Begin(KitMaterial.Skin);
        hull.Draw(m, 1, SeaLifeFish.Fewer(lod, 14, 7, 4), SeaLifeFish.Fewer(lod, 9, 6, 4), 6, 1, lod == 2 ? [0.36f, 0.70f] : null);
        m.Paint((p, _) => Dim(Mix(Mix(Hex(ground), Hex(pale), 0.3f), Hex(dark), 0.35f * Smooth(0.10f, 0.02f, p.S) + (who == 2 ? 0.3f : 0.12f) * Smooth(0.5f, 0.75f, Noise(p.P * 420))), 0.95f));
        m.Move(place);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
            SeaLifeFish.Eye(m, Vector3.Transform(hull.On(0.565f, 0.38f, side), place), Vector3.TransformNormal(hull.Normal(0.565f, 0.38f, side), place), 0.0030f, Hex(0xD8B860), 0.5f, 0.6f);
        if (lod < 2)
        {
            m.Begin(KitMaterial.Skin);
            // A crown on the head, a spine over each eye and a row of them down the back.
            Vector3 On(float s, float h, int side) => Vector3.Transform(side == 0 ? hull.At(s, 0) : hull.On(s, h, side), place);
            Vector3 up = Vector3.TransformNormal(Vector3.UnitY, place), back = Vector3.TransformNormal(-Vector3.UnitZ, place);
            for (int i = 0; i < SeaLifeFish.Fewer(lod, 5, 1, 0); i++)
            {
                float a = MathF.Tau * i / 5;
                Vector3 root = On(0.84f, 0, 0) - up * 0.0008f;
                m.Spike(root, root + up * 0.0072f + back * 0.0028f + new Vector3(MathF.Sin(a), 0, 0) * 0.0030f + back * (MathF.Cos(a) * 0.0030f), 0.0016f, 4);
            }
            if (lod == 0)
            {
                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    m.Spike(On(0.62f, 0.86f, side), On(0.62f, 0.86f, side) + up * 0.0034f + new Vector3(side * 0.0014f, 0, 0), 0.0011f, 4);
                for (int i = 2; i < 20; i += 2)
                {
                    // The tube runs down: a quarter turn from its left is behind it.
                    var (at, out_) = bag.Skin(i / (rows - 1f), 0.75f);
                    if (out_.Z > 0) (at, out_) = bag.Skin(i / (rows - 1f), 0.25f);
                    m.Spike(at - out_ * 0.0006f, at + out_ * 0.0024f, 0.0010f, 4);
                }
            }
            m.Paint(Dim(Hex(dark), 1.1f));
        }

        // The fin on the back, and a small one behind each cheek.
        m.Begin(KitMaterial.Fur);
        Vector3 Root(float s) => new(0, 0.012f - 0.020f * s, -0.0125f + 0.0050f * s);
        m.Leaf(SeaLifeFish.Fewer(lod, 11, 5, 3), SeaLifeFish.Fewer(lod, 3, 2, 2), (s, h) => Root(s) + new Vector3(0, 0.003f * h * (0.5f - s), -h * 0.0155f * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * (0.12f + 0.78f * s))), 0.5f)),
               (s, h) => 0.0004f * (s is <= 0 or >= 1 || h is <= 0 or >= 1 ? 0 : 1), Vector3.UnitX, 8);
        m.Paint((p, _) => Dim(Mix(Hex(ground), Hex(pale), 0.4f + 0.5f * p.H), 0.92f + 0.1f * MathF.Cos(MathF.PI * p.S * 10)));
        m.Move((p, at) => at + new Vector3(0.0042f * p.H * MathF.Sin(2 * beat - 7 * p.S), 0, 0));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            if (lod == 2) break;
            m.Begin(KitMaterial.Fur);
            var root = new Vector3(side * 0.0062f, 0.0475f, -0.0035f);
            m.Leaf(SeaLifeFish.Fewer(lod, 5, 3, 2), 3, (s, h) => root + new Vector3(side * 0.0030f * h, (s - 0.5f) * (0.0045f + 0.0040f * h), -0.0070f * h * (1 - 0.5f * (2 * s - 1) * (2 * s - 1) * h)),
                   (s, h) => 0.0003f * (s is <= 0 or >= 1 || h is <= 0 or >= 1 ? 0 : 1), Vector3.UnitX, 8);
            m.Paint(Mix(Hex(ground), Hex(pale), 0.7f));
            m.Move((p, at) => at + new Vector3(side * 0.0018f * p.H * MathF.Sin(2 * beat - 5 * p.S + 1), 0, 0));
        }

        // It leans the way it goes, and bobs.
        Matrix4x4 whole = Matrix4x4.CreateRotationX(0.16f) * Matrix4x4.CreateTranslation(0, 0.008f + 0.0016f * MathF.Sin(beat), 0) * Matrix4x4.CreateScale(size);
        m.MoveAll(p => Vector3.Transform(p, whole));
        return m.Finish("Seahorse");
    }
}
