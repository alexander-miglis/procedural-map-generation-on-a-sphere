using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The heavy cattle: wisent, buffalo, musk ox.</summary>
internal static partial class Mammals
{
    private static readonly Cut[] OxHead =
    [
        new(-0.05f, 0.18f, -0.19f, 0.20f), new(0.10f, 0.225f, -0.24f, 0.245f), new(0.25f, 0.215f, -0.255f, 0.245f), new(0.39f, 0.180f, -0.24f, 0.205f),
        new(0.53f, 0.155f, -0.215f, 0.168f), new(0.67f, 0.145f, -0.195f, 0.155f), new(0.81f, 0.135f, -0.18f, 0.165f), new(0.93f, 0.110f, -0.155f, 0.165f),
        new(1.0f, 0.070f, -0.105f, 0.130f)
    ];

    private static Form Ox => new()
    {
        Size = 1.6f,
        Trunk =
        [
            new(-0.60f, 0.80f, 0.60f, 0.09f), new(-0.53f, 0.90f, 0.49f, 0.15f), new(-0.38f, 0.93f, 0.42f, 0.185f), new(-0.15f, 0.93f, 0.385f, 0.205f),
            new(0.09f, 0.955f, 0.36f, 0.215f), new(0.28f, 0.99f, 0.345f, 0.20f), new(0.42f, 1.0f, 0.36f, 0.17f, 1.2f), new(0.55f, 0.92f, 0.42f, 0.135f),
            new(0.64f, 0.79f, 0.52f, 0.07f)
        ],
        Neck =
        [
            new(0.42f, 0.76f, 0.21f, 0.27f, 0.145f), new(0.57f, 0.80f, 0.185f, 0.24f, 0.130f), new(0.71f, 0.835f, 0.155f, 0.20f, 0.115f),
            new(0.82f, 0.86f, 0.12f, 0.14f, 0.10f)
        ],
        Head = OxHead, HeadLong = 0.40f, HeadDown = 0.80f, NoseEnd = 0.3f, Chin = 0.04f,
        Tail =
        [
            new(-0.59f, 0.82f, 0.028f, 0.028f, 0.028f), new(-0.64f, 0.73f, 0.022f, 0.022f, 0.022f), new(-0.655f, 0.56f, 0.017f, 0.017f, 0.017f),
            new(-0.65f, 0.40f, 0.030f, 0.030f, 0.030f), new(-0.64f, 0.26f, 0.010f, 0.010f, 0.010f)
        ],
        Fore = new(new(0.38f, 0.74f), new(0.33f, 0.435f), new(0.36f, 0.245f), new(0.35f, 0.085f), new(0.40f, 0), 0.105f, 0.13f, HoofFore) { Muscle = 1.3f, Bone = 1.35f },
        Hind = new(new(-0.41f, 0.75f), new(-0.32f, 0.475f), new(-0.52f, 0.295f), new(-0.485f, 0.09f), new(-0.435f, 0), 0.105f, 0.13f, HoofHind) { Muscle = 1.2f, Bone = 1.35f },
        Walk = 1.45f, Run = 2.8f, RunLift = 0.13f, Dewclaws = true, LieDrop = 0.35f, LieBow = 0.05f, RunBow = -0.05f, RunHead = 0.1f, FeedHead = 0.35f, Toe = new(0.095f, 0.100f, 0.055f),
        Hair = 0.9f, Heavy = true, NeckJoin = 0.18f, TailRun = 0.9f
    };

    private static Form Wisent(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.52f, 0.39f, 0.27f), 3 => Tint.Rgb(0.64f, 0.45f, 0.28f), _ => Tint.Rgb(0.46f, 0.33f, 0.23f) }, dark = Tint.Rgb(0.22f, 0.16f, 0.12f);
        bool bull = who == 1;
        Form f = Ox with
        {
            Trunk =
            [
                new(-0.58f, 0.74f, 0.58f, 0.08f), new(-0.52f, 0.82f, 0.50f, 0.13f), new(-0.38f, 0.85f, 0.45f, 0.155f), new(-0.17f, 0.86f, 0.41f, 0.175f),
                new(0.05f, 0.915f, 0.36f, 0.195f, 1.1f), new(0.23f, 0.985f, 0.325f, 0.195f, 1.35f), new(0.37f, 1.0f, 0.325f, 0.175f, 1.5f), new(0.51f, 0.91f, 0.38f, 0.145f, 1.3f),
                new(0.61f, 0.76f, 0.48f, 0.08f)
            ],
            Neck =
            [
                new(0.40f, 0.70f, 0.24f, 0.28f, 0.15f), new(0.55f, 0.715f, 0.20f, 0.27f, 0.14f), new(0.68f, 0.72f, 0.165f, 0.22f, 0.125f),
                new(0.78f, 0.72f, 0.125f, 0.15f, 0.105f)
            ],
            HeadLong = 0.36f, HeadDown = 0.98f, FeedHead = 0.25f, Shag = 0.02f, NeckShag = 0.05f,
            Fore = Ox.Fore with { Root = new(0.34f, 0.72f), Upper = new(0.295f, 0.42f), Middle = new(0.325f, 0.245f), Lower = new(0.315f, 0.085f), Tip = new(0.36f, 0), Muscle = 1.15f, Bone = 1.15f },
            Hind = Ox.Hind with { Root = new(-0.40f, 0.70f), Upper = new(-0.31f, 0.47f), Middle = new(-0.505f, 0.30f), Lower = new(-0.47f, 0.09f), Tip = new(-0.42f, 0), Outer = 0.115f, Muscle = 1.02f, Bone = 1.15f },
            Tail =
            [
                new(-0.57f, 0.75f, 0.025f, 0.025f, 0.025f), new(-0.62f, 0.67f, 0.020f, 0.020f, 0.020f), new(-0.635f, 0.53f, 0.022f, 0.022f, 0.022f),
                new(-0.63f, 0.38f, 0.034f, 0.034f, 0.032f), new(-0.62f, 0.23f, 0.010f, 0.010f, 0.010f)
            ],
            Walk = 1.55f, Run = 3.1f, LieDrop = 0.32f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.95f), Belly = Tint.Scale(side, 0.62f), Neck = Tint.Scale(side, 0.80f), Throat = dark, Crown = Tint.Scale(side, 0.62f), Cheek = Tint.Scale(side, 0.55f), Muzzle = Tint.Mix(dark, side, 0.25f),
                Chin = dark, Lower = dark, Sock = 1.35f, Tail = Tint.Scale(side, 0.8f), TailTip = dark, Nose = Tint.Rgb(0.18f, 0.155f, 0.15f), Rump = side
            },
            Dress = b =>
            {
                b.Eyes(0.32f, 1.08f, 0.0190f, Tint.Scale(side, 0.5f));
                b.Ears(0.09f, 1.20f, 0.135f, new(0.95f, 0.15f, -0.20f), new(0.25f, 0.3f, 1), [0.18f, 0.29f, 0.31f, 0.24f, 0.08f]);
                b.Snout(new(0.95f, 1.0f, 0.017f, 0.010f), [new(0.70f, 1.95f), new(0.81f, 1.95f), new(0.91f, 2.0f), new(0.99f, 2.2f)], 0.003f);
                if (who != 3)
                    b.Horns(0.08f, 0.85f, [new(-0.02f, 0, 0), new(0.05f, 0.015f, 0), new(0.10f, 0.05f, 0.005f), new(0.115f, 0.11f, 0.01f), new(0.09f, 0.16f, 0.01f)],
                            bull ? [0.029f, 0.027f, 0.022f, 0.014f, 0.003f] : [0.021f, 0.019f, 0.015f, 0.010f, 0.002f], _ => Tint.Rgb(0.17f, 0.15f, 0.14f), 8, 0, 7);
                float k = who == 3 ? 0.4f : bull ? 1 : 0.75f;
                // Hair between the horns, a beard, and more of it down the throat to the breast.
                b.Mane(b.Head, new(0.7f, 1.9f), new(0.1f, 0.5f), 3, 2, 0.09f * k, 0.05f, new(-0.6f, 0.55f, 0.4f), (_, _) => Tint.Scale(side, 0.62f), 0.4f);
                b.Mane(b.Head, new(2.2f, 5.2f), new(2.75f, 3.1f), 4, 2, 0.17f * k, 0.05f, new(0.3f, 0.05f, 1), (_, _) => dark, 0.1f);
                b.Mane(b.Neck, new(1.2f, 4.0f), new(2.6f, 3.1f), 6, 3, 0.17f * k, 0.055f, new(0.35f, 0.05f, 1), (u, _) => Tint.Mix(Tint.Scale(side, 0.6f), dark, u), 0.1f);
                b.Mane(b.Trunk, new(6.2f, 7.8f), new(2.5f, 3.05f), 4, 2, 0.12f * k, 0.055f, new(0.4f, 0.05f, 1), (_, _) => Tint.Scale(side, 0.5f), 0.1f);
            }
        };
        return who == 3 ? Young(f, 1.0f) : f with { Size = bull ? 1.85f : 1.62f };
    }

    private static Form Buffalo(int who)
    {
        uint side = who switch { 1 => Tint.Rgb(0.25f, 0.22f, 0.21f), 2 => Tint.Rgb(0.36f, 0.27f, 0.21f), 3 => Tint.Rgb(0.42f, 0.30f, 0.22f), _ => Tint.Rgb(0.29f, 0.25f, 0.23f) };
        Form f = Ox with
        {
            HeadDown = 0.72f,
            Neck =
            [
                new(0.42f, 0.76f, 0.21f, 0.27f, 0.145f), new(0.57f, 0.82f, 0.185f, 0.24f, 0.130f), new(0.71f, 0.88f, 0.155f, 0.20f, 0.115f),
                new(0.82f, 0.93f, 0.12f, 0.14f, 0.10f)
            ],
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.85f), Belly = Tint.Scale(side, 1.15f), Neck = side, Throat = Tint.Scale(side, 1.15f), Crown = Tint.Scale(side, 0.9f), Cheek = side, Muzzle = Tint.Scale(side, 0.8f), Lower = Tint.Scale(side, 0.8f),
                Nose = Tint.Rgb(0.11f, 0.10f, 0.10f), Rump = side, TailTip = Tint.Scale(side, 0.55f), Ear = side, EarIn = Tint.Rgb(0.44f, 0.36f, 0.31f)
            },
            Dress = b =>
            {
                b.Eyes(0.32f, 1.08f, 0.0180f, Tint.Scale(side, 1.1f));
                b.Ears(0.10f, 1.35f, 0.24f, new(0.95f, -0.32f, -0.12f), new(0.2f, 0.45f, 1), [0.16f, 0.27f, 0.31f, 0.26f, 0.08f], curve: 0.05f);
                b.Snout(new(0.95f, 1.0f, 0.018f, 0.011f), [new(0.70f, 1.95f), new(0.81f, 1.95f), new(0.91f, 2.0f), new(0.99f, 2.2f)], 0.003f);
                b.Mane(b.Neck, new(1.6f, 4.4f), new(2.9f, 3.1f), 5, 1, 0.07f, 0.04f, new(0.35f, 0.05f, 1), (_, _) => Tint.Scale(side, 0.7f), 0.1f);
                if (who == 3) return;
                bool bull = who == 1;
                uint Horn(float t) => Tint.Mix(Tint.Rgb(0.36f, 0.32f, 0.29f), Tint.Rgb(0.13f, 0.12f, 0.12f), Ease((t - 0.35f) / 0.5f));
                float k = bull ? 1 : 0.86f, m = bull ? 1 : 0.62f;
                // They meet on the brow in a shield, sink beside the ears and hook up.
                b.Horns(0.12f, 0.20f, [new(-0.035f, -0.012f, 0), new(0.06f * k, 0.005f, 0), new(0.155f * k, -0.065f, -0.01f), new(0.245f * k, -0.115f, -0.015f), new(0.315f * k, -0.05f, -0.01f), new(0.315f * k, 0.06f, 0), new(0.265f * k, 0.125f, 0.01f)],
                        [0.060f * m, 0.062f * m, 0.046f * m, 0.032f, 0.024f, 0.015f, 0.003f], Horn, 13, bull ? 0.03f : 0, 8);
            }
        };
        return who == 3 ? Young(f, 0.95f) : f with { Size = who == 1 ? 1.58f : 1.45f };
    }

    private static Form MuskOx(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.46f, 0.35f, 0.25f), 3 => Tint.Rgb(0.40f, 0.30f, 0.22f), _ => Tint.Rgb(0.36f, 0.27f, 0.20f) }, pale = Tint.Rgb(0.80f, 0.70f, 0.54f), white = Tint.Rgb(0.84f, 0.78f, 0.67f);
        float k = who == 3 ? 0.55f : 1;
        Form f = Ox with
        {
            // The hair hangs so far that the body seems to reach to the hocks.
            Trunk =
            [
                new(-0.62f, 0.76f, 0.44f, 0.12f), new(-0.55f, 0.88f, 0.34f, 0.195f), new(-0.39f, 0.93f, 0.30f, 0.235f), new(-0.15f, 0.94f, 0.28f, 0.250f),
                new(0.10f, 0.965f, 0.27f, 0.250f), new(0.29f, 0.995f, 0.27f, 0.235f, 1.1f), new(0.43f, 1.0f, 0.29f, 0.205f, 1.2f), new(0.56f, 0.90f, 0.34f, 0.165f),
                new(0.65f, 0.75f, 0.46f, 0.09f)
            ],
            Neck =
            [
                new(0.42f, 0.71f, 0.24f, 0.29f, 0.18f), new(0.57f, 0.72f, 0.20f, 0.29f, 0.17f), new(0.70f, 0.72f, 0.165f, 0.24f, 0.15f),
                new(0.80f, 0.715f, 0.125f, 0.15f, 0.115f)
            ],
            HeadLong = 0.37f, HeadDown = 1.02f, FeedHead = 0.20f, Shag = 0.06f, NeckShag = 0.10f, Hair = 0.75f, Tail = [],
            Fore = Ox.Fore with { Root = new(0.36f, 0.66f), Upper = new(0.32f, 0.38f), Middle = new(0.35f, 0.21f), Lower = new(0.34f, 0.08f), Tip = new(0.39f, 0), Outer = 0.145f, Muscle = 1.1f },
            Hind = Ox.Hind with { Root = new(-0.40f, 0.68f), Upper = new(-0.32f, 0.42f), Middle = new(-0.49f, 0.26f), Lower = new(-0.46f, 0.085f), Tip = new(-0.41f, 0), Outer = 0.15f, Muscle = 1.05f },
            Toe = new(0.105f, 0.115f, 0.055f), Walk = 1.10f, Run = 2.2f, WalkLift = 0.05f, RunLift = 0.10f, LieDrop = 0.26f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.85f), Belly = Tint.Scale(side, 0.62f), Neck = Tint.Scale(side, 0.88f), Throat = Tint.Scale(side, 0.62f), Crown = Tint.Scale(side, 0.75f), Cheek = Tint.Scale(side, 0.70f),
                Muzzle = Tint.Mix(side, white, 0.45f), Chin = Tint.Mix(side, white, 0.35f), Upper = Tint.Scale(side, 0.7f), Lower = white, Sock = 1.9f, Nose = Tint.Rgb(0.20f, 0.17f, 0.16f), Rump = Tint.Scale(side, 0.9f), Ear = side,
                // The saddle.
                More = (p, c) => p.Kind == Kind.Trunk && who != 3 ? Tint.Mix(c, pale, 0.75f * Ease((0.75f - p.Phi) / 0.45f) * Ease(1.6f - MathF.Abs(p.S - 0.48f) / 0.13f)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.34f, 1.10f, 0.0165f, Tint.Scale(side, 0.65f));
                b.Ears(0.10f, 1.35f, 0.09f, new(0.95f, -0.1f, -0.35f), new(0.25f, 0.3f, 1), [0.24f, 0.36f, 0.38f, 0.28f, 0.10f]);
                b.Snout(new(0.95f, 1.0f, 0.014f, 0.008f), [new(0.72f, 1.95f), new(0.82f, 1.95f), new(0.92f, 2.0f), new(0.99f, 2.2f)], 0.0025f);
                uint low = Tint.Scale(side, 0.62f);
                b.Mane(b.Trunk, new(0.8f, 7.2f), new(1.95f, 2.65f), 11, 2, 0.21f * k, 0.095f, new(0.12f, 0.10f, 1), (u, _) => Tint.Mix(side, low, 0.4f + 0.6f * u), 0.05f);
                b.Mane(b.Trunk, new(1.0f, 7.0f), new(1.68f, 1.80f), 8, 1, 0.20f * k, 0.105f, new(0.25f, 0.22f, 1), (_, _) => Tint.Scale(side, 0.9f), 0.1f);
                b.Mane(b.Neck, new(1.4f, 4.2f), new(1.7f, 3.0f), 5, 3, 0.20f * k, 0.085f, new(0.25f, 0.10f, 1), (u, _) => Tint.Mix(side, low, u), 0.05f);
                b.Mane(b.Head, new(1.6f, 4.0f), new(2.6f, 3.1f), 3, 2, 0.14f * k, 0.05f, new(0.3f, 0.05f, 1), (_, _) => low, 0.05f);
                if (who == 3) return;
                float m = who == 1 ? 1 : 0.70f;
                b.Horns(0.13f, 0.18f, [new(-0.03f, -0.01f, 0), new(0.055f, 0.0f, 0), new(0.125f, -0.07f, 0.0f), new(0.155f, -0.175f, 0.02f), new(0.185f, -0.225f, 0.08f), new(0.215f, -0.175f, 0.135f), new(0.225f, -0.115f, 0.15f)],
                        [0.050f * m, 0.050f * m, 0.036f * m, 0.028f * m, 0.021f, 0.012f, 0.002f], t => Tint.Mix(Tint.Rgb(0.72f, 0.64f, 0.50f), Tint.Rgb(0.16f, 0.14f, 0.13f), Ease((t - 0.68f) / 0.25f)), 11, 0, 7);
            }
        };
        return who == 3 ? Young(f, 0.68f) : f with { Size = who == 1 ? 1.35f : 1.18f };
    }
}
