using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Wild boar and warthog.</summary>
internal static partial class Mammals
{
    /// <summary>The flat end of a pig's nose, with both holes in it.</summary>
    private static void Disc(Builder b, uint skin, float hole)
    {
        if (b.Lod > 0) return;
        foreach (float side in (ReadOnlySpan<float>)[1, -1])
            b.Blot(b.Head, b.Head.Last + 0.52f, side * 1.25f, hole * b.Little, hole * 0.75f * b.Little, Tint.Scale(skin, 0.28f), 6, 0.0015f, 0, KitMaterial.Skin);
    }

    /// <summary>A pair of tusks, given like horns.</summary>
    private static void Tusks(Builder b, float a, float phi, Vector3[] path, float[] radius, int pieces = 5) =>
        b.Horns(a, phi, path, radius, t => Tint.Mix(Tint.Rgb(0.74f, 0.66f, 0.50f), Tint.Rgb(0.92f, 0.87f, 0.76f), t), pieces, 0, 6);

    private static Form WildBoar(int who)
    {
        bool boar = who == 1, piglet = who == 3;
        uint side = who switch { 1 => Tint.Rgb(0.34f, 0.28f, 0.23f), 2 => Tint.Rgb(0.46f, 0.37f, 0.29f), 3 => Tint.Rgb(0.62f, 0.44f, 0.28f), _ => Tint.Rgb(0.40f, 0.33f, 0.27f) };
        uint dark = piglet ? Tint.Rgb(0.34f, 0.23f, 0.15f) : Tint.Rgb(0.17f, 0.145f, 0.13f), pale = Tint.Rgb(0.86f, 0.72f, 0.52f), snout = Tint.Rgb(0.42f, 0.33f, 0.30f);
        float[] seams = [0.42f, 0.62f, 0.86f, 1.06f, 1.32f, 1.52f, 1.80f, 2.0f];
        Form f = new()
        {
            Size = 0.90f,
            Trunk =
            [
                new(-0.62f, 0.74f, 0.53f, 0.08f), new(-0.56f, 0.83f, 0.42f, 0.135f), new(-0.42f, 0.885f, 0.355f, 0.165f), new(-0.20f, 0.915f, 0.325f, 0.185f),
                new(0.04f, 0.955f, 0.31f, 0.195f, 1.1f), new(0.23f, 0.995f, 0.305f, 0.190f, 1.25f), new(0.39f, 0.985f, 0.325f, 0.170f, 1.35f), new(0.54f, 0.91f, 0.38f, 0.145f, 1.2f),
                new(0.64f, 0.79f, 0.47f, 0.08f)
            ],
            Neck =
            [
                new(0.42f, 0.70f, 0.25f, 0.29f, 0.155f), new(0.56f, 0.69f, 0.225f, 0.26f, 0.150f), new(0.69f, 0.67f, 0.19f, 0.22f, 0.140f),
                new(0.78f, 0.655f, 0.14f, 0.16f, 0.115f)
            ],
            Head =
            [
                new(-0.05f, 0.165f, -0.19f, 0.185f), new(0.10f, 0.205f, -0.225f, 0.215f), new(0.25f, 0.195f, -0.225f, 0.205f), new(0.40f, 0.150f, -0.205f, 0.165f),
                new(0.55f, 0.108f, -0.175f, 0.125f), new(0.70f, 0.088f, -0.145f, 0.095f), new(0.85f, 0.082f, -0.118f, 0.082f), new(0.955f, 0.085f, -0.098f, 0.082f),
                new(1.0f, 0.088f, -0.094f, 0.084f)
            ],
            HeadLong = 0.50f, HeadDown = 0.50f, NoseEnd = 0.10f, Chin = 0.045f,
            Tail =
            [
                new(-0.60f, 0.76f, 0.018f, 0.018f, 0.018f), new(-0.645f, 0.69f, 0.013f, 0.013f, 0.013f), new(-0.655f, 0.57f, 0.010f, 0.010f, 0.010f),
                new(-0.65f, 0.48f, 0.018f, 0.018f, 0.016f), new(-0.645f, 0.40f, 0.004f, 0.004f, 0.004f)
            ],
            Fore = new(new(0.36f, 0.68f), new(0.31f, 0.395f), new(0.34f, 0.225f), new(0.33f, 0.075f), new(0.37f, 0), 0.095f, 0.115f, HoofFore) { Muscle = 1.15f, Bone = 1.12f },
            Hind = new(new(-0.40f, 0.68f), new(-0.32f, 0.44f), new(-0.505f, 0.285f), new(-0.475f, 0.08f), new(-0.43f, 0), 0.095f, 0.115f, HoofHind) { Muscle = 1.08f, Bone = 1.10f },
            Walk = 0.88f, Run = 1.9f, Pace = Pace.Gallop, RunLift = 0.13f, Dewclaws = true, LieDrop = 0.30f, FeedHead = 0.30f, FeedMost = 1.6f, Toe = new(0.070f, 0.066f, 0.045f), Hair = 1.1f, Shag = 0.05f, NeckShag = 0.07f,
            NeckJoin = 0.16f, TailRun = 0.9f, Heavy = true, RunBow = 0.02f, TrunkSeams = piglet ? seams : [], Curious = 0.6f,
            Coat = new Coat
            {
                Side = side, Back = piglet ? dark : Tint.Scale(side, 0.70f), Belly = piglet ? pale : Tint.Scale(side, 0.85f), Neck = side, Throat = Tint.Scale(side, 0.8f), Crown = Tint.Scale(side, 0.85f), Cheek = Tint.Mix(side, Tint.Rgb(0.62f, 0.55f, 0.47f), 0.35f),
                Muzzle = Tint.Mix(side, snout, 0.5f), Chin = Tint.Scale(side, 0.9f), Upper = piglet ? side : Tint.Scale(side, 0.62f), Lower = piglet ? side : dark, Sock = 1.5f, Nose = snout, Pad = 4, Tail = side, TailTip = dark, Rump = side, Ear = Tint.Scale(side, 0.75f), EarIn = Tint.Mix(side, snout, 0.6f),
                // Little ones are striped along the body.
                More = (p, c) => piglet && p.Kind == Kind.Trunk && p.S is > 0.05f and < 0.93f && p.Phi is > 0.42f and < 2.0f
                    ? ((p.Phi > 0.62f && p.Phi < 0.86f) || (p.Phi > 1.06f && p.Phi < 1.32f) || (p.Phi > 1.52f && p.Phi < 1.80f) ? dark : pale) : c
            },
            Dress = b =>
            {
                b.Eyes(0.36f, 1.0f, 0.0110f, Tint.Scale(side, 0.6f));
                b.Ears(0.08f, 0.72f, 0.135f, new(0.50f, 0.95f, -0.10f), new(0.45f, 0.05f, 1), [0.28f, 0.38f, 0.37f, 0.24f, 0.05f]);
                b.Snout(new(0.9f, 1.0f, 0, 0), [new(0.52f, 1.95f), new(0.66f, 2.0f), new(0.80f, 2.05f), new(0.93f, 2.2f)], 0.0028f);
                Disc(b, snout, 0.0125f);
                if (boar)
                {
                    Tusks(b, 0.72f, 1.85f, [new(-0.01f, -0.01f, 0), new(0.022f, 0.012f, 0.004f), new(0.034f, 0.055f, -0.005f), new(0.030f, 0.090f, -0.025f)], [0.013f, 0.012f, 0.009f, 0.0015f]);
                    if (b.Lod == 0) Tusks(b, 0.68f, 1.65f, [new(-0.01f, -0.01f, 0), new(0.018f, 0.010f, 0), new(0.022f, 0.035f, -0.008f)], [0.011f, 0.009f, 0.002f], 2);
                }
                if (piglet) return;
                float k = boar ? 1 : 0.7f;
                // Bristles from the poll to the middle of the back.
                b.Crest(b.Neck, 1.6f, b.Neck.Last - 0.6f, 8, t => b.Size * 0.055f * k, 0.025f, _ => dark, 0.25f, lean: 1.2f);
                b.Crest(b.Trunk, 2.6f, b.Trunk.Last - 0.9f, 13, t => b.Size * 0.058f * k * MathF.Min(1, 0.2f + 2.2f * t), 0.025f, _ => dark, 0.25f, lean: 1.2f);
                b.Mane(b.Trunk, new(3.6f, 6.6f), new(0.12f, 0.55f), 5, 2, 0.13f * k, 0.05f, new(0.9f, 0.50f, 0.15f), (_, _) => Tint.Mix(dark, side, 0.4f), 0.25f);
                b.Mane(b.Neck, new(1.8f, 4.2f), new(1.6f, 2.8f), 3, 3, 0.09f * k, 0.045f, new(0.7f, 0.45f, 0.6f), (_, _) => Tint.Scale(side, 0.9f), 0.15f);
            }
        };
        return piglet ? Young(f, 0.32f, 0.72f, 1.05f) with { NeckShag = 0, Shag = 0.02f, Hair = 1.8f } : f with { Size = boar ? 0.92f : 0.78f };
    }

    private static Form Warthog(int who)
    {
        bool boar = who == 1;
        uint side = who switch { 2 => Tint.Rgb(0.58f, 0.48f, 0.40f), 3 => Tint.Rgb(0.62f, 0.50f, 0.40f), _ => Tint.Rgb(0.50f, 0.44f, 0.40f) }, hair = Tint.Rgb(0.32f, 0.22f, 0.15f), snout = Tint.Rgb(0.44f, 0.37f, 0.34f);
        Form f = WildBoar(0) with
        {
            Trunk =
            [
                new(-0.60f, 0.80f, 0.60f, 0.08f), new(-0.54f, 0.89f, 0.50f, 0.135f), new(-0.40f, 0.935f, 0.445f, 0.160f), new(-0.18f, 0.935f, 0.405f, 0.175f),
                new(0.05f, 0.945f, 0.385f, 0.185f), new(0.23f, 0.985f, 0.375f, 0.175f, 1.1f), new(0.38f, 1.0f, 0.395f, 0.150f, 1.25f), new(0.52f, 0.92f, 0.45f, 0.125f, 1.2f),
                new(0.61f, 0.80f, 0.54f, 0.07f)
            ],
            Neck =
            [
                new(0.40f, 0.73f, 0.23f, 0.26f, 0.135f), new(0.54f, 0.75f, 0.195f, 0.225f, 0.125f), new(0.66f, 0.755f, 0.165f, 0.19f, 0.118f),
                new(0.75f, 0.755f, 0.125f, 0.145f, 0.105f)
            ],
            // Long and flat, broad over the eyes and again at the snout.
            Head =
            [
                new(-0.05f, 0.145f, -0.17f, 0.17f), new(0.09f, 0.180f, -0.20f, 0.195f), new(0.22f, 0.185f, -0.205f, 0.205f), new(0.36f, 0.135f, -0.19f, 0.180f),
                new(0.51f, 0.100f, -0.165f, 0.140f), new(0.66f, 0.090f, -0.140f, 0.122f), new(0.81f, 0.090f, -0.122f, 0.128f), new(0.945f, 0.092f, -0.108f, 0.118f),
                new(1.0f, 0.088f, -0.102f, 0.110f)
            ],
            HeadLong = 0.52f, HeadDown = 0.72f, Shag = 0, NeckShag = 0, Skin = KitMaterial.Skin, NeckSkin = KitMaterial.Skin, HeadSkin = KitMaterial.Skin, LegSkin = KitMaterial.Skin, TailSkin = KitMaterial.Skin,
            Face = [new(4.5f, 1.35f, 0.5f, 0.32f, 0.42f), new(2.6f, 0.95f, 0.6f, 0.40f, 0.18f)],
            Tail =
            [
                new(-0.58f, 0.82f, 0.016f, 0.016f, 0.016f), new(-0.625f, 0.74f, 0.011f, 0.011f, 0.011f), new(-0.635f, 0.60f, 0.009f, 0.009f, 0.009f),
                new(-0.63f, 0.48f, 0.020f, 0.020f, 0.018f), new(-0.625f, 0.39f, 0.004f, 0.004f, 0.004f)
            ],
            Fore = new(new(0.34f, 0.73f), new(0.29f, 0.455f), new(0.32f, 0.26f), new(0.31f, 0.08f), new(0.35f, 0), 0.090f, 0.105f, HoofFore) { Muscle = 1.0f, Bone = 1.02f },
            Hind = new(new(-0.38f, 0.75f), new(-0.30f, 0.495f), new(-0.495f, 0.315f), new(-0.465f, 0.085f), new(-0.42f, 0), 0.088f, 0.105f, HoofHind) { Muscle = 0.98f, Bone = 1.02f },
            Walk = 0.80f, Run = 1.75f, Pace = Pace.Trot, TailRun = 2.7f, TailSwing = 0.5f, FeedHead = 0.10f, LieDrop = 0.37f, Hair = 1.3f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.80f), Belly = Tint.Scale(side, 1.12f), Neck = side, Throat = side, Crown = Tint.Scale(side, 0.92f), Cheek = side, Muzzle = Tint.Scale(side, 0.92f), Nose = snout, Pad = 4, Upper = side, Lower = Tint.Scale(side, 0.82f),
                Tail = Tint.Scale(side, 0.85f), TailTip = hair, Rump = side, Ear = Tint.Scale(side, 0.8f), EarIn = Tint.Mix(side, snout, 0.6f)
            },
            Dress = b =>
            {
                b.Eyes(0.22f, 0.78f, 0.0105f, Tint.Scale(side, 0.8f));
                b.Ears(0.05f, 0.85f, 0.115f, new(0.65f, 0.85f, -0.15f), new(0.45f, 0.05f, 1), [0.24f, 0.33f, 0.33f, 0.23f, 0.06f]);
                b.Snout(new(0.9f, 1.0f, 0, 0), [new(0.52f, 1.95f), new(0.66f, 2.0f), new(0.80f, 2.05f), new(0.93f, 2.2f)], 0.0028f);
                Disc(b, snout, 0.0115f);
                float k = who switch { 1 => 1, 3 => 0, _ => 0.6f };
                if (k > 0)
                {
                    Tusks(b, 0.70f, 1.45f, [new(-0.02f, -0.01f, 0), new(0.055f * k, 0.0f, 0.012f), new(0.125f * k, 0.04f * k, 0.02f), new(0.135f * k, 0.13f * k, 0.01f), new(0.075f * k, 0.195f * k, -0.005f)], [0.022f, 0.021f, 0.018f, 0.012f, 0.0015f], 7);
                    // The warts under the eyes, and the boar's second pair before the tusks.
                    if (b.Lod == 0)
                    {
                        b.Horns(0.34f, 1.22f, [new(-0.02f, 0, 0), new(0.045f * k, -0.012f, 0), new(0.070f * k, -0.022f, 0)], [0.036f * k, 0.026f * k, 0.012f * k], _ => Tint.Scale(side, 0.88f), 3, 0, 6);
                        if (boar) b.Horns(0.56f, 0.95f, [new(-0.015f, 0, 0), new(0.022f, 0.012f, 0), new(0.032f, 0.018f, 0)], [0.024f, 0.017f, 0.007f], _ => Tint.Scale(side, 0.88f), 3, 0, 6);
                    }
                }
                float m = who == 3 ? 0.4f : 1;
                b.Crest(b.Neck, 1.1f, b.Neck.Last - 0.4f, 9, _ => b.Size * 0.06f * m, 0.02f, _ => hair, 0.4f, lean: 1.2f);
                if (who != 3)
                {
                    b.Mane(b.Neck, new(1.6f, 4.4f), new(0.08f, 0.35f), 6, 2, 0.24f * m, 0.05f, new(0.75f, 0.45f, 0.35f), (_, _) => hair, 0.40f);
                    b.Mane(b.Trunk, new(4.2f, 7.0f), new(0.06f, 0.30f), 5, 2, 0.21f * m, 0.05f, new(0.75f, 0.45f, 0.30f), (_, _) => hair, 0.40f);
                }
                // White whiskers along the jaw.
                b.Mane(b.Head, new(1.6f, 3.6f), new(2.0f, 2.15f), 3, 1, 0.10f * m, 0.028f, new(1, 0.12f, 0.35f), (_, _) => Tint.Rgb(0.74f, 0.68f, 0.60f), 0.05f);
            }
        };
        return who == 3 ? Young(f, 0.34f, 0.78f, 1.05f) : f with { Size = boar ? 0.76f : 0.66f };
    }
}
