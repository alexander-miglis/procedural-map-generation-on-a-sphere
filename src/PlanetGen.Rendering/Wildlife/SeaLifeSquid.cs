using System.Numerics;
using PlanetGen.Rendering.Medieval;
using static PlanetGen.Rendering.Wildlife.Ink;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Squid, the small one of the shoals and the giant. They go tail first: the fins lead and the arms trail.</summary>
internal static class SeaLifeSquid
{
    /// <summary>Measurements in lengths of the mantle.</summary>
    /// <param name="Mantle">Metres.</param>
    /// <param name="Finned">How far down the mantle the fins reach, and how far out.</param>
    private sealed record Build(float Mantle, float Round, float Arm, float Tentacle, (float To, float Out) Finned, float Eye, uint Back, uint Belly, uint Speck);

    private static readonly Build Common = new(0.27f, 0.125f, 0.42f, 0.72f, (0.50f, 0.29f), 0.036f, 0xB0705A, 0xEBDCD2, 0x7A3226),
        Giant = new(2.1f, 0.135f, 1.25f, 3.1f, (0.36f, 0.20f), 0.062f, 0x8C3B2C, 0xB07A66, 0x54201A);

    public static KitMesh Draw(Species species, int who, int lod, float phase)
    {
        Build b = species == Species.GiantSquid ? Giant : Common;
        float size = who switch { 0 => 1.08f, 1 => 1, 2 => 0.9f, _ => 0.5f }, l = b.Mantle, beat = MathF.Tau * phase, jet = 0.5f + 0.5f * MathF.Sin(beat);
        if (who == 2) b = b with { Back = species == Species.GiantSquid ? 0x9A5040u : 0xC49A84u };
        var m = new Flesh(lod);
        const float head = 0.17f;
        float whole = 1 + head + b.Arm, r = b.Round;
        // The middle of mantle, head and arms is the origin; the long tentacles hang out behind.
        var hull = new Hull
        {
            Length = l, Centre = whole / 2, Ridge = 1, Keel = 1,
            Top = new(0, 0, 0.012, 0.012, 0.08, 0.38 * r, 0.22, 0.72 * r, 0.42, 0.95 * r, 0.62, r, 0.84, 0.96 * r, 0.955, 0.90 * r, 1, 0.60 * r),
            Bottom = new(0, 0, 0.012, -0.012, 0.08, -0.38 * r, 0.22, -0.72 * r, 0.42, -0.95 * r, 0.62, -r, 0.84, -0.96 * r, 0.955, -0.90 * r, 1, -0.60 * r),
            Wide = new(0, 0, 0.012, 0.012, 0.08, 0.38 * r, 0.22, 0.74 * r, 0.42, 0.97 * r, 0.62, 1.02 * r, 0.84, 0.98 * r, 0.955, 0.92 * r, 1, 0.60 * r)
        };
        float grain = b.Mantle > 1 ? 0.8f : 3;
        Vector4 back = Hex(b.Back), belly = Hex(b.Belly);
        Vector4 Skin(float high, Vector3 p) => Dim(Mix(belly, back, Smooth(-0.7f, 0.55f, high)), 0.86f + 0.28f * Noise(p * (5 / l)));

        m.Begin(KitMaterial.Skin);
        hull.Draw(m, 1, SeaLifeFish.Fewer(lod, 15, 7, 5), SeaLifeFish.Fewer(lod, 14, 7, 4), grain, 1.1f, shoulder: 0.955f);
        m.Paint((p, _) => Skin(p.H, p.P));
        // Specks of colour that it can open and shut: thickest along the back.
        if (lod == 0) Inlay.Spots(m, hull, b.Mantle > 1 ? 150 : 95, 0.0095f, Hex(b.Speck), (s, h) => s is > 0.05f and < 0.93f && h > -0.5f + 0.6f * Noise(new Vector3(s * 9, h * 5, who)) ? 0.6f + 0.7f * Noise(new Vector3(s * 31, h * 17, 4)) : 0, who + 2, 6, 0.6f, off: 0.0008f);

        // The head sits in the mantle like a cork.
        m.Begin(KitMaterial.Skin);
        int rows = SeaLifeFish.Fewer(lod, 8, 4, 3);
        var path = new Vector3[rows];
        var radius = new float[rows];
        for (int i = 0; i < rows; i++)
        {
            float t = i / (rows - 1f);
            path[i] = new Vector3(0, 0, hull.Z(0.93f + (head + 0.09f) * t));
            radius[i] = l * r * (i == 0 ? 0.55f : 0.66f + 0.10f * MathF.Sin(MathF.PI * t) - 0.16f * t * t);
        }
        var bag = new Bag(path, radius, Vector3.UnitX);
        bag.Draw(m, SeaLifeFish.Fewer(lod, 12, 7, 4), 0.92f, grain);
        m.Paint((p, _) => Mix(Skin(p.P.Y / (0.6f * r * l), p.P), belly, 0.15f));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var (at, out_) = bag.Skin(0.55f, side > 0 ? 0.985f : 0.515f);
            SeaLifeFish.Eye(m, at - out_ * (0.012f * l), out_, b.Eye * l, Hex(b.Mantle > 1 ? 0xB9B2A2u : 0xC2D2CEu), 0.62f, 0.42f);
        }
        if (lod == 0)
        {
            // The spout it steers with, under the chin.
            m.Begin(KitMaterial.Skin);
            var spout = new Vector3[] { new(0, -0.55f * r * l, hull.Z(0.94f)), new(0, -0.74f * r * l, hull.Z(1.03f)), new(0, -0.78f * r * l, hull.Z(1.09f)), new(0, -0.76f * r * l, hull.Z(1.07f)) };
            m.Tube(spout, [0.30f * r * l, 0.24f * r * l, 0.16f * r * l, 0.05f * r * l], 7, Vector3.UnitX);
            m.Paint((p, _) => p.S > 0.8f ? Hex(0x3A201C) : Dim(belly, 0.95f));
        }

        // Fins that run a wave from front to back.
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            m.Begin(KitMaterial.Skin);
            float from = 0.015f, to = b.Finned.To, wide = b.Finned.Out;
            Vector3 At(float s, float h)
            {
                float at = from + (to - from) * s, edge = wide * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * MathF.Pow(s, 0.80f))), 0.85f);
                return new Vector3(side * (hull.Wide[at] * 0.62f + (edge + 0.004f) * h), hull.Top[at] * 0.45f, hull.Centre - at - 0.16f * h * s * (1 - s)) * l;
            }
            m.Leaf(SeaLifeFish.Fewer(lod, 12, 6, 3), SeaLifeFish.Fewer(lod, 4, 3, 2), At, (s, h) => 0.011f * l * MathF.Sin(MathF.PI * s) * (s is <= 0 or >= 1 || h is <= 0 or >= 1 ? 0 : 1 - 0.8f * h), Vector3.UnitY, grain);
            m.Paint((p, _) => Dim(Mix(back, belly, 0.25f + 0.45f * p.H), 0.92f + 0.12f * MathF.Cos(p.S * 60)));
            m.Move((p, at) => at + new Vector3(0, 0.075f * l * p.H * MathF.Sin(MathF.PI * MathF.Min(1, p.S * 1.1f)) * MathF.Sin(beat - 5.2f * p.S), 0));
        }

        // Eight arms and two long tentacles with a club at the end of each.
        int along = SeaLifeFish.Fewer(lod, 9, 5, 3), far = SeaLifeFish.Fewer(lod, 16, 8, 4);
        for (int k = 0; k < 10; k++)
        {
            bool tentacle = k >= 8;
            if (tentacle && lod == 2 && b.Mantle < 1) break;
            if (!tentacle && lod == 2 && k % 2 == 1) continue;
            float a = tentacle ? (k == 8 ? 0.10f : 0.40f) * -MathF.Tau : MathF.Tau * (k + 0.5f) / 8;
            var o = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            int n = tentacle ? far : along;
            float length = (tentacle ? b.Tentacle : b.Arm * (0.86f + 0.14f * MathF.Abs(MathF.Cos(a * 0.5f)))) * l;
            var p = new Vector3[n];
            var w = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), swing = MathF.Sin(beat - (tentacle ? 6 : 3.5f) * t + k * 0.35f);
                p[i] = new Vector3(0, -0.05f * t * t * length, hull.Z(1 + head - 0.02f) - length * t) + o * (r * l * (0.32f + (0.30f + 0.55f * (1 - jet)) * MathF.Sin(MathF.PI * MathF.Pow(t, 0.75f)) * (tentacle ? 0.4f : 1)))
                       + new Vector3(0.045f * swing * t * length, 0.03f * MathF.Cos(beat - 4 * t + k) * t * length, 0);
                float club = tentacle ? 0.13f * Smooth(0.80f, 0.90f, t) * Smooth(1.01f, 0.93f, t) : 0;
                w[i] = i == n - 1 ? 0 : r * l * (tentacle ? 0.105f + club : 0.25f * MathF.Pow(1 - t, 0.75f) + 0.02f);
            }
            m.Begin(KitMaterial.Skin);
            m.Tube(p, w, SeaLifeFish.Fewer(lod, 5, 4, 3), -o, 0.85f, grain);
            Vector4 under = Hex(0xE6D2C6);
            m.Paint((q, _) => Dim(Mix(Mix(under, back, 0.15f), back, Smooth(0.1f, 0.6f, q.H)), 0.82f + 0.18f * MathF.Abs(MathF.Cos(MathF.PI * 0.5f * q.S * (n - 1)))));
        }

        // The mantle fills slowly and is squeezed at once.
        float behind = hull.Z(1);
        m.MoveAll(p =>
        {
            float s = hull.Along(p.Z), squeeze = 1 - 0.13f * jet * Smooth(0.10f, 0.45f, s) * Smooth(1.0f, 0.90f, s);
            bool body = p.Z > behind && MathF.Abs(p.X) < 1.1f * r * l && MathF.Abs(p.Y) < 1.1f * r * l;
            return (body ? new Vector3(p.X * squeeze, p.Y * squeeze, p.Z) : p) * size;
        });
        return m.Finish(species.ToString());
    }
}
