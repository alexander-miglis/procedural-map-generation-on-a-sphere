using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Horse, zebra, giraffe and the camels.</summary>
internal static partial class Mammals
{
    private static readonly Cut[] HorseHead =
    [
        new(-0.04f, 0.12f, -0.15f, 0.12f), new(0.09f, 0.155f, -0.20f, 0.145f), new(0.23f, 0.165f, -0.225f, 0.155f), new(0.37f, 0.150f, -0.205f, 0.140f),
        new(0.52f, 0.120f, -0.160f, 0.108f), new(0.67f, 0.100f, -0.130f, 0.088f), new(0.81f, 0.095f, -0.125f, 0.088f), new(0.93f, 0.080f, -0.120f, 0.092f),
        new(1.0f, 0.045f, -0.085f, 0.070f)
    ];

    private static readonly float[] HorseEar = [0.17f, 0.24f, 0.24f, 0.15f, 0.03f];

    private static Form Horse => new()
    {
        Size = 1.35f,
        Trunk =
        [
            new(-0.52f, 0.86f, 0.69f, 0.08f), new(-0.46f, 0.955f, 0.60f, 0.145f), new(-0.33f, 0.995f, 0.545f, 0.180f), new(-0.13f, 0.955f, 0.525f, 0.180f),
            new(0.08f, 0.94f, 0.500f, 0.190f), new(0.23f, 0.970f, 0.490f, 0.170f), new(0.34f, 1.0f, 0.505f, 0.135f, 1.25f), new(0.46f, 0.92f, 0.555f, 0.115f),
            new(0.53f, 0.80f, 0.63f, 0.065f)
        ],
        Neck =
        [
            new(0.35f, 0.79f, 0.18f, 0.19f, 0.10f), new(0.48f, 0.92f, 0.165f, 0.175f, 0.090f), new(0.60f, 1.07f, 0.140f, 0.145f, 0.076f),
            new(0.70f, 1.20f, 0.105f, 0.11f, 0.062f), new(0.76f, 1.28f, 0.055f, 0.07f, 0.047f)
        ],
        Head = HorseHead, HeadLong = 0.43f, HeadDown = 0.86f, NoseEnd = 0.4f,
        Tail =
        [
            new(-0.49f, 0.90f, 0.034f, 0.034f, 0.032f), new(-0.55f, 0.83f, 0.036f, 0.040f, 0.038f), new(-0.60f, 0.70f, 0.045f, 0.045f, 0.045f),
            new(-0.605f, 0.50f, 0.058f, 0.058f, 0.052f), new(-0.60f, 0.32f, 0.046f, 0.046f, 0.040f), new(-0.595f, 0.21f, 0.012f, 0.012f, 0.012f)
        ],
        Fore = new(new(0.32f, 0.80f), new(0.27f, 0.545f), new(0.30f, 0.315f), new(0.29f, 0.095f), new(0.335f, 0), 0.080f, 0.095f, HoofFore) { Muscle = 1.12f, Bone = 1.15f },
        Hind = new(new(-0.34f, 0.84f), new(-0.255f, 0.595f), new(-0.465f, 0.385f), new(-0.435f, 0.10f), new(-0.385f, 0), 0.080f, 0.100f, HoofHind) { Muscle = 1.12f, Bone = 1.15f },
        Foot = Foot.Hoof, Toe = new(0.098f, 0.088f, 0.050f), Walk = 1.55f, Run = 4.1f, RunLift = 0.17f, LieDrop = 0.485f, LieBow = 0.02f, RunBow = -0.22f, RunHead = 0.12f, FeedHead = 0.45f, TailRun = 0.75f,
        TailLie = 0.4f
    };

    private static Form WildHorse(int who)
    {
        // Dun, with a pale muzzle and belly, and a dark mane that stands up.
        uint side = who switch { 2 => Tint.Rgb(0.76f, 0.62f, 0.45f), 3 => Tint.Rgb(0.80f, 0.64f, 0.46f), 1 => Tint.Rgb(0.68f, 0.49f, 0.31f), _ => Tint.Rgb(0.72f, 0.54f, 0.35f) };
        uint pale = Tint.Rgb(0.92f, 0.83f, 0.69f), dark = Tint.Rgb(0.17f, 0.13f, 0.11f);
        Form f = Horse with
        {
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.86f), Belly = pale, Neck = Tint.Scale(side, 0.94f), Throat = Tint.Mix(side, pale, 0.45f), Crown = Tint.Scale(side, 0.84f), Cheek = Tint.Scale(side, 0.92f), Muzzle = pale, Chin = pale,
                Lower = Tint.Mix(dark, side, 0.18f), Sock = 1.9f, Tail = Tint.Mix(side, dark, 0.45f), TailTip = dark, Nose = Tint.Rgb(0.55f, 0.46f, 0.40f), Rump = side, Ear = Tint.Scale(side, 0.8f), EarIn = pale,
                More = (p, c) => p.Kind switch
                {
                    // A stripe down the back, a few faint ones across the upper legs, a dark edge before the pale muzzle.
                    Kind.Trunk => Tint.Mix(c, dark, 0.8f * Ease((0.16f - p.Phi) / 0.12f)),
                    Kind.Tail => Tint.Mix(c, dark, Ease((p.S - 0.25f) / 0.25f)),
                    Kind.Fore or Kind.Hind => p.At is > 1.1f and < 2.0f ? Tint.Mix(c, dark, 0.35f * Ease(MathF.Sin(p.At * 24) * 1.5f)) : c,
                    Kind.Head => Tint.Mix(c, Tint.Scale(side, 0.55f), 0.45f * Ease(1 - MathF.Abs(p.S - 0.72f) / 0.10f) * Ease((2.2f - p.Phi) / 0.4f)),
                    _ => c
                }
            },
            Dress = b =>
            {
                b.Eyes(0.31f, 1.12f, 0.0180f, Tint.Scale(side, 0.75f));
                b.Ears(0.05f, 0.62f, 0.140f, new(0.34f, 0.95f, -0.10f), new(0.5f, 0.05f, 1), HorseEar, Tint.Mix(side, dark, 0.7f));
                b.Snout(new(0.94f, 1.05f, 0.015f, 0.008f), [new(0.78f, 2.0f), new(0.86f, 2.0f), new(0.94f, 2.05f), new(0.98f, 2.2f)], 0.0024f);
                float k = who == 3 ? 0.55f : 1;
                b.Mane(b.Head, new(0.3f, 0.9f), new(0.05f, 0.30f), 2, 2, 0.085f * k, 0.03f, new(-1, 0.10f, 0.15f), (_, _) => dark, 0.2f);
                b.Crest(b.Neck, 1.2f, b.Neck.Last - 0.5f, 18, t => b.Size * 0.080f * k * MathF.Min(1, MathF.Min(0.45f + 2.5f * t, 0.35f + 4 * (1 - t))), 0.020f, t => Tint.Scale(dark, 1.1f), 0.14f, lean: 0.12f);
            }
        };
        return who == 3 ? Young(f, 0.88f) : f with { Size = who == 1 ? 1.36f : 1.30f };
    }

    private static Form Zebra(int who)
    {
        uint white = who == 3 ? Tint.Rgb(0.93f, 0.82f, 0.68f) : Tint.Rgb(0.95f, 0.92f, 0.86f), black = Tint.Rgb(0.13f, 0.11f, 0.10f);
        Form f = Horse with
        {
            Skin = KitMaterial.FurZebra, NeckSkin = KitMaterial.FurZebra, HeadSkin = KitMaterial.FurZebra, LegSkin = KitMaterial.FurZebra, TailSkin = KitMaterial.Fur, Hair = 0.75f, HeadHair = 1.9f,
            HeadLong = 0.415f,
            Neck = [.. Horse.Neck.Select((r, i) => i is 0 or 4 ? r : r with { Half = r.Half * 1.08f })],
            Tail =
            [
                new(-0.50f, 0.90f, 0.022f, 0.022f, 0.024f), new(-0.555f, 0.83f, 0.020f, 0.020f, 0.022f), new(-0.575f, 0.68f, 0.018f, 0.018f, 0.018f),
                new(-0.575f, 0.52f, 0.028f, 0.028f, 0.026f), new(-0.57f, 0.36f, 0.030f, 0.030f, 0.028f), new(-0.565f, 0.25f, 0.008f, 0.008f, 0.008f)
            ],
            Walk = 1.45f, Run = 3.9f,
            Coat = new Coat
            {
                Side = white, Back = white, Belly = white, Neck = white, Throat = white, Crown = white, Cheek = white, Muzzle = Tint.Mix(white, black, 0.72f), Chin = Tint.Mix(white, black, 0.6f), Upper = white, Lower = white, Inner = white,
                Rump = white, Tail = white, TailTip = black, Nose = black, Ear = white, EarIn = Tint.Mix(white, black, 0.25f), Lid = black,
                More = (p, c) => p.Kind == Kind.Tail ? Tint.Mix(white, black, p.S > 0.5f ? 1 : Ease(MathF.Sin(p.S * 60) * 1.5f)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.31f, 1.12f, 0.0180f, Tint.Rgb(0.30f, 0.26f, 0.23f));
                b.Ears(0.05f, 0.66f, 0.150f, new(0.42f, 0.95f, -0.12f), new(0.5f, 0.05f, 1), [0.22f, 0.31f, 0.32f, 0.22f, 0.06f], black);
                b.Snout(new(0.94f, 1.05f, 0.015f, 0.008f), [new(0.78f, 2.0f), new(0.86f, 2.0f), new(0.94f, 2.05f), new(0.99f, 2.2f)], 0.0024f);
                // The stripes of the neck go on into the mane.
                b.Crest(b.Neck, 1.2f, b.Neck.Last - 0.5f, 26, t => b.Size * 0.078f * MathF.Min(1, MathF.Min(0.45f + 2.5f * t, 0.35f + 4 * (1 - t))), 0.020f, t => MathF.Sin(t * 26 * MathF.PI / 2) > 0.1f ? black : white, 0.08f, lean: 0.10f);
            }
        };
        return who == 3 ? Young(f, 0.88f) : f with { Size = who == 1 ? 1.34f : 1.28f };
    }

    // ---- giraffe ----

    private static Form Giraffe(int who)
    {
        uint ground = who switch { 2 => Tint.Rgb(0.98f, 0.96f, 0.92f), 3 => Tint.Rgb(1f, 0.99f, 0.96f), 1 => Tint.Rgb(0.80f, 0.79f, 0.78f), _ => Tint.Rgb(0.90f, 0.89f, 0.87f) };
        uint pale = Tint.Rgb(0.90f, 0.82f, 0.68f), dark = Tint.Rgb(0.20f, 0.14f, 0.10f), brown = Tint.Rgb(0.56f, 0.36f, 0.21f);
        Form f = Horse with
        {
            Trunk =
            [
                new(-0.335f, 0.74f, 0.62f, 0.05f), new(-0.295f, 0.80f, 0.565f, 0.090f), new(-0.20f, 0.835f, 0.545f, 0.110f), new(-0.07f, 0.865f, 0.550f, 0.118f),
                new(0.07f, 0.915f, 0.540f, 0.122f), new(0.17f, 0.975f, 0.545f, 0.112f, 1.2f), new(0.245f, 1.0f, 0.565f, 0.092f, 1.35f), new(0.32f, 0.93f, 0.615f, 0.075f),
                new(0.365f, 0.84f, 0.68f, 0.042f)
            ],
            Neck =
            [
                new(0.21f, 0.84f, 0.14f, 0.15f, 0.072f), new(0.30f, 0.97f, 0.115f, 0.125f, 0.062f), new(0.385f, 1.13f, 0.083f, 0.093f, 0.050f), new(0.46f, 1.30f, 0.065f, 0.073f, 0.041f),
                new(0.525f, 1.46f, 0.052f, 0.060f, 0.034f), new(0.575f, 1.58f, 0.030f, 0.036f, 0.026f)
            ],
            Head =
            [
                new(-0.05f, 0.15f, -0.16f, 0.13f), new(0.09f, 0.205f, -0.20f, 0.165f), new(0.23f, 0.225f, -0.21f, 0.185f), new(0.37f, 0.200f, -0.195f, 0.165f),
                new(0.52f, 0.130f, -0.165f, 0.118f), new(0.67f, 0.095f, -0.140f, 0.090f), new(0.82f, 0.085f, -0.130f, 0.088f), new(0.93f, 0.075f, -0.120f, 0.088f),
                new(1.0f, 0.045f, -0.080f, 0.066f)
            ],
            HeadLong = 0.205f, HeadDown = 0.60f, NoseEnd = 0.45f,
            Tail =
            [
                new(-0.33f, 0.755f, 0.012f, 0.012f, 0.013f), new(-0.355f, 0.70f, 0.010f, 0.010f, 0.010f), new(-0.365f, 0.58f, 0.007f, 0.007f, 0.007f), new(-0.365f, 0.48f, 0.008f, 0.008f, 0.008f),
                new(-0.365f, 0.41f, 0.019f, 0.019f, 0.017f), new(-0.36f, 0.31f, 0.005f, 0.005f, 0.005f)
            ],
            Fore = new(new(0.215f, 0.80f), new(0.18f, 0.595f), new(0.205f, 0.335f), new(0.20f, 0.075f), new(0.235f, 0), 0.052f, 0.066f, HoofFore) { Muscle = 0.86f, Bone = 0.92f },
            Hind = new(new(-0.21f, 0.75f), new(-0.155f, 0.565f), new(-0.285f, 0.345f), new(-0.262f, 0.078f), new(-0.225f, 0), 0.055f, 0.070f, HoofHind) { Muscle = 0.80f, Bone = 0.90f },
            Skin = KitMaterial.FurGiraffe, NeckSkin = KitMaterial.FurGiraffe, LegSkin = KitMaterial.FurGiraffe, PlainBelow = 1.9f, Foot = Foot.Cloven, Toe = new(0.066f, 0.062f, 0.036f), Hair = 0.72f, HeadHair = 2.2f,
            NeckJoin = 0.12f, Join = 0.05f, Browses = true, Heavy = true, Walk = 3.1f, Run = 5.4f, RunLift = 0.09f, WalkLift = 0.045f, LieDrop = 0.53f, LieBow = 0.05f, RunBow = -0.15f, RunHead = 0.05f, Curious = 0.8f, TailRun = 1.2f, Root = 0.7f,
            LieThick = 0.026f,
            Coat = new Coat
            {
                Side = ground, Back = Tint.Scale(ground, 0.92f), Belly = Tint.Scale(ground, 1.05f), Neck = ground, Throat = ground, Crown = brown, Cheek = Tint.Mix(pale, brown, 0.2f), Muzzle = Tint.Mix(pale, brown, 0.35f), Chin = pale,
                Upper = ground, Lower = pale, Sock = 1.9f, Inner = ground, Rump = ground, Tail = Tint.Mix(pale, brown, 0.4f), TailTip = dark, Nose = Tint.Rgb(0.42f, 0.34f, 0.29f), Ear = pale, EarIn = pale,
                Foot = Tint.Rgb(0.30f, 0.25f, 0.21f)
            },
            Dress = b =>
            {
                b.Eyes(0.35f, 1.05f, 0.0240f, Tint.Rgb(0.34f, 0.25f, 0.18f));
                b.Ears(0.08f, 1.15f, 0.20f, new(0.95f, 0.30f, -0.15f), new(0.3f, 0.1f, 1), LeafEar);
                b.Snout(new(0.95f, 1.05f, 0.017f, 0.007f), [new(0.74f, 1.95f), new(0.84f, 1.95f), new(0.93f, 2.0f), new(0.99f, 2.2f)], 0.003f);
                float k = who == 3 ? 0.6f : 1;
                b.Horns(0.13f, 0.36f, [new(0, -0.01f, 0), new(0.005f, 0.030f * k, -0.012f), new(0.010f, 0.062f * k, -0.022f)], who == 1 ? [0.012f, 0.0105f, 0.0135f] : [0.010f, 0.008f, 0.010f],
                        t => Tint.Mix(brown, dark, Ease((t - 0.45f) / 0.3f)), 4, 0, 7);
                if (who == 1) b.Horns(0.33f, 0, [new(0, -0.022f, -0.010f), new(0, -0.004f, 0), new(0, 0.008f, 0.005f)], [0.016f, 0.015f, 0.009f], _ => Tint.Mix(pale, brown, 0.7f), 2, 0, 7, one: true);
                b.Crest(b.Neck, 1.2f, b.Neck.Last - 1.4f, 20, t => b.Size * 0.024f * MathF.Min(1, MathF.Min(0.4f + 3 * t, 0.3f + 4 * (1 - t))), 0.018f, _ => Tint.Rgb(0.42f, 0.26f, 0.15f), 0.15f, lean: 0.15f);
            }
        };
        return who == 3 ? Young(f, 1.75f) with { Neck = [.. f.Neck.Select((r, i) => new Rod(0.19f + (r.Z - 0.21f) * 0.82f, 0.82f + (r.Y - 0.84f) * 0.80f, r.Up, r.Down, r.Half))], HeadLong = 0.235f } : f with { Size = who == 1 ? 3.15f : 2.75f };
    }

    // ---- camels ----

    private static readonly Cut[] CamelHead =
    [
        new(-0.05f, 0.14f, -0.15f, 0.13f), new(0.09f, 0.190f, -0.19f, 0.165f), new(0.23f, 0.200f, -0.205f, 0.185f), new(0.37f, 0.170f, -0.20f, 0.170f),
        new(0.52f, 0.125f, -0.180f, 0.130f), new(0.67f, 0.115f, -0.165f, 0.115f), new(0.81f, 0.120f, -0.165f, 0.120f), new(0.93f, 0.095f, -0.165f, 0.115f),
        new(1.0f, 0.045f, -0.120f, 0.085f)
    ];

    private static Form Camel => new()
    {
        Size = 1.8f,
        Trunk =
        [
            new(-0.45f, 0.80f, 0.66f, 0.065f), new(-0.40f, 0.89f, 0.61f, 0.110f), new(-0.28f, 0.94f, 0.585f, 0.140f), new(-0.10f, 0.965f, 0.55f, 0.165f),
            new(0.08f, 0.97f, 0.505f, 0.175f), new(0.22f, 0.985f, 0.480f, 0.165f), new(0.33f, 0.965f, 0.485f, 0.140f), new(0.44f, 0.88f, 0.53f, 0.11f),
            new(0.51f, 0.78f, 0.60f, 0.06f)
        ],
        // It dips before it rises.
        Neck =
        [
            new(0.36f, 0.76f, 0.16f, 0.19f, 0.095f), new(0.52f, 0.72f, 0.125f, 0.145f, 0.078f), new(0.66f, 0.745f, 0.100f, 0.115f, 0.066f), new(0.77f, 0.85f, 0.083f, 0.092f, 0.057f),
            new(0.835f, 0.995f, 0.072f, 0.080f, 0.050f), new(0.865f, 1.12f, 0.045f, 0.050f, 0.040f)
        ],
        Head = CamelHead, HeadLong = 0.275f, HeadDown = 0.30f, NoseEnd = 0.4f,
        Tail =
        [
            new(-0.44f, 0.80f, 0.018f, 0.018f, 0.020f), new(-0.475f, 0.72f, 0.014f, 0.014f, 0.016f), new(-0.485f, 0.60f, 0.014f, 0.014f, 0.016f),
            new(-0.48f, 0.50f, 0.018f, 0.018f, 0.018f), new(-0.475f, 0.42f, 0.006f, 0.006f, 0.006f)
        ],
        Fore = new(new(0.29f, 0.80f), new(0.25f, 0.575f), new(0.28f, 0.335f), new(0.275f, 0.075f), new(0.34f, 0.022f), 0.080f, 0.095f, HoofFore) { Muscle = 1.02f, Bone = 1.18f },
        Hind = new(new(-0.30f, 0.82f), new(-0.215f, 0.60f), new(-0.395f, 0.37f), new(-0.375f, 0.078f), new(-0.31f, 0.022f), 0.075f, 0.095f, HoofHind) { Muscle = 0.88f, Bone = 1.10f },
        Foot = Foot.Pad, Toe = new(0.092f, 0.060f, 0.060f), Pace = Pace.Amble, Walk = 2.1f, Run = 3.4f, WalkLift = 0.06f, RunLift = 0.12f, LieDrop = 0.47f, LieBow = 0.02f, RunBow = -0.35f, RunHead = 0.25f, WalkBow = -0.05f,
        FeedHead = 0.75f, FeedMost = 3.0f, TailRun = 0.6f, Hair = 1.0f, Join = 0.05f, NeckJoin = 0.13f, ToeOff = 0.7f, Root = 0.8f
    };

    private static void CamelFace(Builder b, uint lid, float eye)
    {
        b.Eyes(0.34f, 1.05f, eye, lid);
        b.Ears(0.06f, 0.95f, 0.105f, new(0.62f, 0.75f, -0.45f), new(0.5f, 0.05f, 1), [0.20f, 0.31f, 0.33f, 0.25f, 0.08f]);
        // Slits for a nose, and a lip that is split.
        b.Snout(new(0.95f, 0.75f, 0.018f, 0.0045f), [new(0.62f, 1.9f), new(0.74f, 1.95f), new(0.86f, 1.95f), new(0.97f, 2.2f)], 0.003f);
        if (b.Lod == 0) b.Line(b.Head, [new(b.Head.Last + 0.25f, 0.02f), new(b.Head.Last + 0.55f, 0.02f), new(b.Head.Last + 0.9f, 0.02f)], 0.0022f, Tint.Rgb(0.25f, 0.19f, 0.15f));
    }

    private static Form Dromedary(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.88f, 0.76f, 0.59f), 3 => Tint.Rgb(0.88f, 0.74f, 0.55f), 1 => Tint.Rgb(0.72f, 0.54f, 0.36f), _ => Tint.Rgb(0.80f, 0.62f, 0.42f) }, dark = Tint.Scale(side, 0.62f);
        Form f = Camel with
        {
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.90f), Belly = Tint.Mix(side, Tint.Rgb(0.90f, 0.80f, 0.66f), 0.4f), Neck = side, Throat = Tint.Scale(side, 0.88f), Crown = Tint.Scale(side, 0.92f), Cheek = side, Muzzle = Tint.Mix(side, Tint.Rgb(0.86f, 0.76f, 0.64f), 0.4f),
                Lower = Tint.Mix(side, Tint.Rgb(0.86f, 0.76f, 0.62f), 0.35f), Tail = side, TailTip = dark, Nose = Tint.Rgb(0.46f, 0.36f, 0.29f), Rump = side, Foot = Tint.Rgb(0.24f, 0.19f, 0.16f),
                More = (p, c) => p.Kind is Kind.Fore or Kind.Hind && MathF.Abs(p.At - 2) < 0.12f && p.Phi < 0.8f && p.Kind == Kind.Fore ? Tint.Scale(side, 0.6f) : c
            },
            Dress = b =>
            {
                CamelFace(b, Tint.Scale(side, 0.75f), 0.0190f);
                float k = who == 3 ? 0.45f : 1;
                b.Hump(new(-0.05f, 0.84f), new(-0.065f, 0.94f + 0.21f * k), 0.225f, 0.140f, t => Tint.Mix(side, dark, 0.55f * Ease(t * 1.2f)));
                b.Mane(b.Head, new(0.4f, 1.3f), new(0.05f, 0.5f), 2, 2, 0.045f, 0.025f, new(0.5f, 0.6f, 0), (_, _) => dark, 0.3f);
                if (who == 1) b.Mane(b.Neck, new(1.4f, 4.6f), new(2.7f, 3.1f), 7, 2, 0.09f, 0.04f, new(0.35f, 0.06f, 1), (_, _) => dark, 0.1f);
            }
        };
        return who == 3 ? Young(f, 1.15f) : f with { Size = who == 1 ? 1.85f : 1.74f };
    }

    private static Form BactrianCamel(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.76f, 0.60f, 0.42f), 3 => Tint.Rgb(0.72f, 0.56f, 0.39f), 1 => Tint.Rgb(0.50f, 0.34f, 0.22f), _ => Tint.Rgb(0.62f, 0.44f, 0.29f) }, dark = Tint.Scale(side, 0.55f);
        float k = who == 3 ? 0.4f : 1;
        Form f = Camel with
        {
            Trunk = [.. Camel.Trunk.Select(s => s with { Half = s.Half * 1.08f, Bottom = s.Bottom - 0.02f })],
            Neck = [.. Camel.Neck.Select((r, i) => i is 0 or 5 ? r : r with { Up = r.Up * 1.1f, Down = r.Down * 1.35f, Half = r.Half * 1.2f })],
            Fore = Camel.Fore with { Root = new(0.29f, 0.78f), Upper = new(0.25f, 0.545f), Middle = new(0.28f, 0.315f), Muscle = 1.45f, Bone = 1.32f, Outer = 0.10f },
            Hind = Camel.Hind with { Upper = new(-0.215f, 0.58f), Middle = new(-0.395f, 0.35f), Muscle = 1.05f, Bone = 1.22f },
            Shag = 0.05f, NeckShag = 0.10f, LieDrop = 0.455f, Walk = 1.95f, Run = 3.2f, Hair = 0.9f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.92f), Belly = Tint.Scale(side, 0.85f), Neck = Tint.Scale(side, 0.92f), Throat = dark, Crown = dark, Cheek = side, Muzzle = Tint.Mix(side, Tint.Rgb(0.80f, 0.70f, 0.58f), 0.45f),
                Upper = Tint.Scale(side, 0.72f), Lower = Tint.Mix(side, Tint.Rgb(0.80f, 0.68f, 0.52f), 0.4f), Tail = side, TailTip = dark, Nose = Tint.Rgb(0.40f, 0.31f, 0.26f), Rump = side, Foot = Tint.Rgb(0.22f, 0.18f, 0.15f)
            },
            Dress = b =>
            {
                CamelFace(b, Tint.Scale(side, 0.7f), 0.0195f);
                uint Hump(float t) => Tint.Mix(side, dark, Ease(t * 1.5f - 0.3f));
                b.Hump(new(0.16f, 0.84f), new(0.17f, 0.95f + 0.22f * k), 0.135f, 0.120f, Hump);
                b.Hump(new(-0.21f, 0.82f), new(-0.22f, 0.93f + 0.23f * k), 0.140f, 0.120f, Hump);
                b.Mane(b.Head, new(0.3f, 1.4f), new(0.05f, 0.6f), 2, 2, 0.06f, 0.03f, new(0.3f, 0.7f, 0), (_, _) => dark, 0.4f);
                b.Mane(b.Neck, new(1.2f, 5.2f), new(2.6f, 3.1f), 6, 2, 0.16f * MathF.Sqrt(k), 0.080f, new(0.3f, 0.06f, 1), (_, _) => dark, 0.05f);
                foreach (Part leg in b.Legs)
                    if (leg.Kind == Kind.Fore)
                        b.Mane(leg, new(1.6f, 2.7f), new(1.7f, 2.0f), 2, 1, 0.13f * MathF.Sqrt(k), 0.07f, new(-0.2f, 0.20f, 1), (_, _) => Tint.Scale(side, 0.7f), 0.05f);
            }
        };
        return who == 3 ? Young(f, 1.20f) : f with { Size = who == 1 ? 1.88f : 1.76f };
    }
}
