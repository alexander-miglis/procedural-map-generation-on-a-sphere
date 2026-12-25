using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The cats.</summary>
internal static partial class Mammals
{
    private static readonly Cut[] CatHead =
    [
        new(-0.06f, 0.24f, -0.23f, 0.24f), new(0.10f, 0.335f, -0.32f, 0.345f), new(0.27f, 0.360f, -0.345f, 0.385f), new(0.44f, 0.335f, -0.34f, 0.360f),
        new(0.58f, 0.250f, -0.33f, 0.280f), new(0.70f, 0.195f, -0.32f, 0.240f), new(0.82f, 0.175f, -0.305f, 0.230f), new(0.92f, 0.145f, -0.270f, 0.200f),
        new(1.0f, 0.085f, -0.195f, 0.135f)
    ];

    private static Form Cat => new()
    {
        Size = 1.0f,
        Trunk =
        [
            new(-0.66f, 0.82f, 0.66f, 0.06f), new(-0.58f, 0.895f, 0.58f, 0.115f), new(-0.42f, 0.935f, 0.52f, 0.145f), new(-0.18f, 0.93f, 0.52f, 0.135f),
            new(0.06f, 0.93f, 0.47f, 0.145f), new(0.26f, 0.965f, 0.435f, 0.145f), new(0.42f, 1.0f, 0.44f, 0.130f), new(0.55f, 0.93f, 0.51f, 0.110f),
            new(0.64f, 0.82f, 0.60f, 0.06f)
        ],
        Neck =
        [
            new(0.42f, 0.80f, 0.17f, 0.18f, 0.12f), new(0.57f, 0.89f, 0.145f, 0.16f, 0.12f), new(0.69f, 0.965f, 0.120f, 0.13f, 0.108f),
            new(0.79f, 1.02f, 0.070f, 0.080f, 0.075f)
        ],
        Head = CatHead, HeadLong = 0.268f, HeadDown = 0.30f, NoseEnd = 0.42f, Chin = 0.045f,
        Tail =
        [
            new(-0.63f, 0.83f, 0.034f, 0.034f, 0.034f), new(-0.75f, 0.73f, 0.032f, 0.032f, 0.032f), new(-0.83f, 0.56f, 0.029f, 0.029f, 0.029f),
            new(-0.89f, 0.38f, 0.027f, 0.027f, 0.027f), new(-0.99f, 0.25f, 0.026f, 0.026f, 0.026f), new(-1.13f, 0.23f, 0.018f, 0.018f, 0.018f)
        ],
        Fore = new(new(0.42f, 0.80f), new(0.33f, 0.50f), new(0.37f, 0.20f), new(0.40f, 0.055f), new(0.475f, 0.030f), 0.080f, 0.092f, PawFore) { Muscle = 1.12f, Bone = 1.18f },
        Hind = new(new(-0.46f, 0.78f), new(-0.35f, 0.52f), new(-0.57f, 0.245f), new(-0.525f, 0.055f), new(-0.45f, 0.030f), 0.075f, 0.090f, PawHind) { Muscle = 1.10f, Bone = 1.18f },
        Foot = Foot.Paw, Toe = new(0.060f, 0.026f, 0.027f), Paws = true, Tears = true, TailEnd = 0.8f,
        Pace = Pace.Sprint, Flex = 0.32f, Walk = 1.15f, Run = 2.9f, RunLift = 0.17f, WalkLift = 0.05f, LieDrop = 0.425f, LieBow = 0.05f, RunBow = -0.25f, RunHead = -0.05f, WalkBow = -0.18f, FeedHead = 0.75f,
        TailRun = 0.75f, TailWalk = 0.1f, TailLie = 0.55f, TailSwing = 1.3f, Hair = 1.0f, FeedMost = 2.4f, LieOut = 0.06f
    };

    private static readonly Vector2[] CatMouth = [new(0.58f, 2.05f), new(0.70f, 1.98f), new(0.82f, 2.0f), new(0.91f, 2.05f), new(0.98f, 2.2f)];

    /// <summary>The upright line from the nose to the lips.</summary>
    private static void CatLip(Builder b, float width)
    {
        if (b.Lod == 0) b.Line(b.Head, [new(b.Head.Last + 0.55f, 0.9f), new(b.Head.Last + 0.75f, 1.6f), new(b.Head.Last + 0.60f, 2.4f)], width * b.Little, Tint.Rgb(0.25f, 0.16f, 0.13f));
    }

    // A long straight nose over a broad muzzle.
    private static readonly Cut[] LionHead =
    [
        new(-0.06f, 0.24f, -0.24f, 0.25f), new(0.10f, 0.315f, -0.33f, 0.340f), new(0.27f, 0.330f, -0.36f, 0.365f), new(0.44f, 0.310f, -0.355f, 0.335f),
        new(0.58f, 0.258f, -0.345f, 0.285f), new(0.70f, 0.228f, -0.34f, 0.265f), new(0.82f, 0.208f, -0.33f, 0.258f), new(0.92f, 0.175f, -0.300f, 0.225f),
        new(1.0f, 0.105f, -0.215f, 0.150f)
    ];

    private static Form Lion(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.84f, 0.68f, 0.45f), 3 => Tint.Rgb(0.84f, 0.70f, 0.50f), _ => Tint.Rgb(0.80f, 0.62f, 0.39f) }, pale = Tint.Rgb(0.95f, 0.88f, 0.75f);
        uint mane = Tint.Rgb(0.46f, 0.29f, 0.16f), dark = Tint.Rgb(0.26f, 0.17f, 0.11f), rim = Tint.Rgb(0.60f, 0.40f, 0.22f);
        bool male = who == 1;
        Form f = Cat with
        {
            Tail = [.. Cat.Tail.Select((r, i) => i == 5 ? new Rod(-1.10f, 0.23f, 0.040f, 0.040f, 0.038f) : i == 4 ? r with { Up = 0.020f, Down = 0.020f, Half = 0.020f } : r), new Rod(-1.20f, 0.22f, 0.012f, 0.012f, 0.012f)],
            TailRings = [4.4f], Head = LionHead, HeadLong = 0.298f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.88f), Belly = pale, Neck = male ? mane : side, Throat = male ? dark : pale, Crown = male ? Tint.Mix(side, rim, 0.4f) : side, Cheek = Tint.Mix(side, pale, 0.25f),
                Muzzle = Tint.Mix(side, pale, 0.70f), Chin = pale, Nose = Tint.Rgb(0.36f, 0.20f, 0.17f), Pad = 0.95f, Lower = Tint.Mix(side, pale, 0.25f), Tail = side, TailTip = dark, Ear = Tint.Mix(side, dark, 0.45f), EarIn = pale,
                More = (p, c) => p.Kind == Kind.Tail ? p.S > 0.735f ? dark : side
                    : male && p.Kind == Kind.Trunk && p.S > 0.70f ? Tint.Mix(c, mane, Ease((p.S - 0.72f) / 0.12f)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.46f, 0.80f, 0.0165f, Tint.Mix(side, pale, 0.5f), 0.85f, Tint.Rgb(0.58f, 0.38f, 0.12f));
                b.Ears(0.09f, 0.78f, 0.088f, new(0.72f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.6f);
                b.Snout(new(0.995f, 0.95f, 0.009f, 0.005f), CatMouth, 0.003f);
                if (!male) return;
                // A wreath round the face, then row on row down to the breast.
                b.Mane(b.Head, new(0.3f, 1.1f), new(0.5f, 2.9f), 2, 6, 0.19f, 0.085f, new(0.8f, 0.65f, 0.35f), (u, v) => Tint.Mix(rim, mane, v < 0.5f ? 0.7f : 0.15f + 0.5f * u), 0.5f);
                b.Mane(b.Neck, new(3.2f, 3.6f), new(0.15f, 2.9f), 2, 7, 0.17f, 0.09f, new(0.9f, 0.5f, 0.35f), (u, v) => Tint.Mix(rim, mane, 0.35f + 0.6f * u - 0.2f * v), 0.5f);
                b.Mane(b.Neck, new(3.7f, 4.2f), new(1.9f, 3.0f), 2, 3, 0.19f, 0.085f, new(0.2f, 0.45f, 1), (u, _) => Tint.Mix(mane, dark, 0.3f + 0.5f * u), 0.2f);
                b.Mane(b.Neck, new(1.5f, 3.2f), new(0.1f, 3.0f), 4, 5, 0.24f, 0.10f, new(0.9f, 0.32f, 0.55f), (u, v) => Tint.Mix(Tint.Mix(mane, dark, 0.25f + 0.6f * u), rim, 0.3f * v), 0.4f);
            }
        };
        if (male)
            f = f with
            {
                Neck = [new(0.40f, 0.76f, 0.24f, 0.31f, 0.175f), new(0.56f, 0.86f, 0.245f, 0.32f, 0.205f), new(0.70f, 0.955f, 0.215f, 0.27f, 0.195f), new(0.80f, 1.02f, 0.12f, 0.16f, 0.13f)],
                NeckShag = 0.12f
            };
        return who == 3 ? Young(f, 0.42f, 0.8f) with { Skin = KitMaterial.Fur } : f with { Size = male ? 1.12f : 0.98f };
    }

    private static Form Tiger(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.92f, 0.62f, 0.32f) : Tint.Rgb(0.94f, 0.56f, 0.22f), white = Tint.Rgb(0.98f, 0.95f, 0.88f);
        Form f = Cat with
        {
            Trunk = [.. Cat.Trunk.Select(s => s with { Half = s.Half * 1.08f, Z = s.Z * 1.06f })], HeadLong = 0.285f,
            Skin = KitMaterial.FurTiger, NeckSkin = KitMaterial.FurTiger, HeadSkin = KitMaterial.FurTiger, LegSkin = KitMaterial.FurTiger, TailSkin = KitMaterial.FurTiger, Hair = 1.15f, PlainBelow = 2.5f, HeadHair = 2.1f,
            Fore = Cat.Fore with { Muscle = 1.22f, Bone = 1.28f }, Hind = Cat.Hind with { Muscle = 1.16f, Bone = 1.24f }, Run = 3.0f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.88f), Belly = white, Neck = side, Throat = white, Crown = side, Cheek = Tint.Mix(side, white, 0.35f), Muzzle = white, Chin = white, Nose = Tint.Rgb(0.76f, 0.46f, 0.41f), Pad = 0.95f, Upper = side, Lower = Tint.Mix(side, white, 0.35f), Inner = white,
                Tail = side, TailTip = Tint.Rgb(0.16f, 0.12f, 0.10f), Ear = Tint.Rgb(0.14f, 0.11f, 0.10f), EarIn = white,
                More = (p, c) => p.Kind == Kind.Head && p.S is > 0.30f and < 0.48f && p.Phi is > 0.45f and < 1.0f ? white
                    : p.Kind == Kind.Head && p.Phi > 1.45f ? white : p.Kind == Kind.Head && p.S > 0.45f && p.Phi < 0.6f && p.S < 0.95f ? side : c
            },
            Dress = b =>
            {
                b.Eyes(0.46f, 0.80f, 0.0155f, 0, 0.85f, Tint.Rgb(0.62f, 0.44f, 0.14f));
                b.Ears(0.09f, 0.72f, 0.090f, new(0.62f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.6f);
                b.Snout(new(0.995f, 0.95f, 0.008f, 0.0045f), CatMouth, 0.0028f);
                b.Mane(b.Head, new(0.6f, 1.7f), new(1.5f, 2.6f), 2, 3, 0.10f, 0.045f, new(1, 0.35f, 0.4f), (u, _) => Tint.Mix(side, white, 0.6f + 0.4f * u), 0.3f);
            }
        };
        return who == 3 ? Young(f, 0.42f, 0.8f) with { Hair = 1.8f, HeadHair = 3.4f } : f with { Size = who == 1 ? 1.02f : 0.90f };
    }

    private static Form Leopard(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.90f, 0.72f, 0.44f) : Tint.Rgb(0.92f, 0.70f, 0.38f), white = Tint.Rgb(0.98f, 0.95f, 0.88f);
        Form f = Cat with
        {
            Skin = KitMaterial.FurRosettes, NeckSkin = KitMaterial.FurSpots, HeadSkin = KitMaterial.FurSpots, LegSkin = KitMaterial.FurSpots, TailSkin = KitMaterial.FurSpots, Hair = 1.75f, HeadHair = 2.8f, HeadLong = 0.285f,
            Walk = 0.82f, Run = 2.2f, RunLift = 0.19f, Claws = 0,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.90f), Belly = white, Throat = white, Cheek = Tint.Mix(side, white, 0.3f), Muzzle = Tint.Mix(side, white, 0.75f), Chin = white, Nose = Tint.Rgb(0.50f, 0.28f, 0.25f), Pad = 0.95f, Lower = Tint.Mix(side, white, 0.3f), Inner = white,
                Tail = side, Ear = Tint.Rgb(0.14f, 0.11f, 0.10f), EarIn = white
            },
            Dress = b =>
            {
                b.Eyes(0.46f, 0.80f, 0.0125f, 0, 0.85f, Tint.Rgb(0.52f, 0.46f, 0.18f));
                b.Ears(0.09f, 0.72f, 0.068f, new(0.62f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.6f);
                b.Snout(new(0.995f, 0.95f, 0.006f, 0.0035f), CatMouth, 0.0022f);
            }
        };
        return who == 3 ? Young(f, 0.32f, 0.8f) with { Hair = 1.9f, HeadHair = 3.6f } : f with { Size = who == 1 ? 0.70f : 0.61f };
    }

    private static Form SnowLeopard(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.84f, 0.80f, 0.74f) : Tint.Rgb(0.86f, 0.86f, 0.84f), white = Tint.Rgb(0.98f, 0.98f, 0.96f);
        Form f = Leopard(1) with
        {
            Trunk = [.. Cat.Trunk.Select(s => s with { Half = s.Half * 1.12f, Bottom = s.Bottom - 0.02f })],
            Neck = [.. Cat.Neck.Select((r, i) => i == 3 ? r : r with { Down = r.Down * 1.12f, Half = r.Half * 1.12f })],
            Tail =
            [
                new(-0.63f, 0.83f, 0.045f, 0.045f, 0.045f), new(-0.77f, 0.72f, 0.056f, 0.056f, 0.056f), new(-0.88f, 0.54f, 0.062f, 0.062f, 0.062f),
                new(-0.98f, 0.36f, 0.064f, 0.064f, 0.064f), new(-1.14f, 0.23f, 0.062f, 0.062f, 0.062f), new(-1.34f, 0.19f, 0.058f, 0.058f, 0.058f), new(-1.50f, 0.24f, 0.035f, 0.035f, 0.035f)
            ],
            Fore = Cat.Fore with { Bone = 1.35f }, Hind = Cat.Hind with { Bone = 1.35f }, Hair = 1.45f, Shag = 0.03f, NeckShag = 0.03f, Walk = 0.72f, Run = 2.1f, Flex = 0.36f, LieDrop = 0.405f, Toe = new(0.066f, 0.031f, 0.030f),
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.92f), Belly = white, Throat = white, Cheek = side, Muzzle = white, Chin = white, Nose = Tint.Rgb(0.55f, 0.38f, 0.36f), Pad = 0.95f, Lower = Tint.Mix(side, white, 0.4f), Inner = white, Tail = side, TailTip = Tint.Scale(side, 0.55f),
                Ear = Tint.Rgb(0.30f, 0.28f, 0.27f), EarIn = white
            },
            Dress = b =>
            {
                b.Eyes(0.46f, 0.80f, 0.0122f, 0, 0.85f, Tint.Rgb(0.62f, 0.66f, 0.56f));
                b.Ears(0.10f, 0.78f, 0.052f, new(0.72f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.6f);
                b.Snout(new(0.995f, 0.95f, 0.0055f, 0.0035f), CatMouth, 0.002f);
            }
        };
        return who == 3 ? Young(f, 0.30f, 0.8f) with { Hair = 1.7f, HeadHair = 3.6f } : f with { Size = who == 1 ? 0.60f : 0.55f };
    }

    private static Form Cheetah(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.92f, 0.78f, 0.54f) : Tint.Rgb(0.93f, 0.75f, 0.46f), white = Tint.Rgb(0.98f, 0.95f, 0.88f), black = Tint.Rgb(0.10f, 0.08f, 0.07f);
        Form f = Cat with
        {
            Trunk =
            [
                new(-0.55f, 0.84f, 0.70f, 0.05f), new(-0.49f, 0.905f, 0.64f, 0.085f), new(-0.35f, 0.945f, 0.60f, 0.105f), new(-0.15f, 0.93f, 0.61f, 0.095f),
                new(0.05f, 0.925f, 0.545f, 0.110f), new(0.22f, 0.96f, 0.50f, 0.115f), new(0.34f, 1.0f, 0.51f, 0.100f), new(0.45f, 0.94f, 0.57f, 0.085f),
                new(0.53f, 0.84f, 0.65f, 0.05f)
            ],
            Neck =
            [
                new(0.34f, 0.83f, 0.14f, 0.15f, 0.090f), new(0.48f, 0.95f, 0.110f, 0.12f, 0.082f), new(0.59f, 1.05f, 0.090f, 0.095f, 0.075f),
                new(0.67f, 1.12f, 0.052f, 0.060f, 0.055f)
            ],
            HeadLong = 0.222f, HeadDown = 0.32f,
            Tail =
            [
                new(-0.53f, 0.84f, 0.028f, 0.028f, 0.028f), new(-0.64f, 0.74f, 0.026f, 0.026f, 0.026f), new(-0.72f, 0.58f, 0.025f, 0.025f, 0.025f),
                new(-0.79f, 0.41f, 0.025f, 0.025f, 0.025f), new(-0.89f, 0.29f, 0.026f, 0.026f, 0.026f), new(-1.02f, 0.27f, 0.020f, 0.020f, 0.020f)
            ],
            Fore = new(new(0.33f, 0.82f), new(0.26f, 0.555f), new(0.295f, 0.225f), new(0.315f, 0.050f), new(0.375f, 0.026f), 0.062f, 0.070f, PawFore) { Muscle = 0.86f, Bone = 0.88f },
            Hind = new(new(-0.37f, 0.80f), new(-0.27f, 0.575f), new(-0.49f, 0.285f), new(-0.45f, 0.050f), new(-0.385f, 0.026f), 0.060f, 0.070f, PawHind) { Muscle = 0.95f, Bone = 0.90f },
            Toe = new(0.050f, 0.019f, 0.021f), Claws = 0.012f, Airy = true, Walk = 1.0f, Run = 5.6f, Flex = 0.46f, RunLift = 0.22f, LieDrop = 0.495f, RunBow = -0.35f, FeedMost = 2.6f,
            Skin = KitMaterial.FurSpots, NeckSkin = KitMaterial.FurSpots, HeadSkin = KitMaterial.FurSpots, LegSkin = KitMaterial.FurSpots, TailSkin = KitMaterial.FurSpots, Hair = 1.65f, HeadHair = 3.2f, PlainBelow = 2.6f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.92f), Belly = white, Throat = white, Cheek = Tint.Mix(side, white, 0.25f), Muzzle = Tint.Mix(side, white, 0.7f), Chin = white, Lower = Tint.Mix(side, white, 0.3f), Inner = white, Tail = side,
                TailTip = white, Ear = black, EarIn = white, Nose = black, Pad = 0.95f, More = (p, c) => p.Kind == Kind.Tail && p.S is > 0.68f and < 0.74f or > 0.82f and < 0.90f ? black : c
            },
            Dress = b =>
            {
                b.Eyes(0.48f, 0.80f, 0.0130f, 0, 0.85f, Tint.Rgb(0.72f, 0.46f, 0.14f));
                b.Ears(0.11f, 0.80f, 0.060f, new(0.80f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.6f);
                b.Snout(new(0.995f, 0.95f, 0.005f, 0.003f), CatMouth, 0.002f);
                if (b.Lod == 0)
                    foreach (float side2 in (ReadOnlySpan<float>)[1, -1])
                        b.Line(b.Head, [new(Builder.Place(b.Head, 0.54f), side2 * 0.72f), new(Builder.Place(b.Head, 0.62f), side2 * 0.85f), new(Builder.Place(b.Head, 0.72f), side2 * 1.20f), new(Builder.Place(b.Head, 0.80f), side2 * 1.75f)], 0.0042f, black);
            }
        };
        return who == 3 ? Young(f, 0.42f, 0.8f) with { Hair = 2f, HeadHair = 4f } : f with { Size = who == 1 ? 0.84f : 0.79f };
    }

    private static Form Lynx(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.74f, 0.60f, 0.45f), _ => Tint.Rgb(0.74f, 0.66f, 0.55f) }, white = Tint.Rgb(0.96f, 0.94f, 0.90f), black = Tint.Rgb(0.10f, 0.08f, 0.07f);
        Form f = Cat with
        {
            Trunk =
            [
                new(-0.52f, 0.89f, 0.70f, 0.07f), new(-0.46f, 0.98f, 0.61f, 0.115f), new(-0.32f, 1.02f, 0.56f, 0.145f), new(-0.12f, 0.99f, 0.55f, 0.145f),
                new(0.08f, 0.965f, 0.51f, 0.150f), new(0.24f, 0.98f, 0.485f, 0.145f), new(0.35f, 0.99f, 0.49f, 0.130f), new(0.46f, 0.92f, 0.55f, 0.110f),
                new(0.54f, 0.82f, 0.63f, 0.07f)
            ],
            Neck =
            [
                new(0.34f, 0.81f, 0.16f, 0.17f, 0.115f), new(0.48f, 0.91f, 0.135f, 0.15f, 0.118f), new(0.59f, 0.99f, 0.115f, 0.13f, 0.112f),
                new(0.67f, 1.05f, 0.065f, 0.075f, 0.075f)
            ],
            HeadLong = 0.258f, HeadDown = 0.26f,
            Tail = [new(-0.51f, 0.88f, 0.040f, 0.040f, 0.040f), new(-0.58f, 0.80f, 0.045f, 0.045f, 0.045f), new(-0.62f, 0.68f, 0.046f, 0.046f, 0.046f), new(-0.63f, 0.59f, 0.028f, 0.028f, 0.028f)],
            Fore = new(new(0.34f, 0.80f), new(0.27f, 0.545f), new(0.31f, 0.225f), new(0.335f, 0.060f), new(0.41f, 0.034f), 0.075f, 0.088f, PawFore) { Bone = 1.22f },
            Hind = new(new(-0.35f, 0.84f), new(-0.24f, 0.60f), new(-0.47f, 0.30f), new(-0.425f, 0.060f), new(-0.35f, 0.034f), 0.075f, 0.088f, PawHind) { Bone = 1.22f, Muscle = 1.1f },
            Toe = new(0.066f, 0.030f, 0.031f), Walk = 0.75f, Run = 1.95f, Flex = 0.32f, LieDrop = 0.475f, RunLift = 0.2f, TailSwing = 0.6f, TailRun = 0.3f, Shag = 0.03f, NeckShag = 0.05f,
            Skin = KitMaterial.FurSpots, LegSkin = KitMaterial.FurSpots, Hair = 1.5f, HeadHair = 2.4f, PlainBelow = 2.6f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.86f), Belly = white, Throat = white, Cheek = Tint.Mix(side, white, 0.45f), Muzzle = Tint.Mix(side, white, 0.7f), Chin = white, Nose = Tint.Rgb(0.55f, 0.35f, 0.31f), Pad = 0.95f, Lower = Tint.Mix(side, white, 0.25f), Inner = white, Tail = side, TailTip = black,
                Ear = Tint.Mix(side, black, 0.6f), EarIn = white
            },
            Dress = b =>
            {
                b.Eyes(0.47f, 0.80f, 0.0120f, 0, 0.85f, Tint.Rgb(0.56f, 0.42f, 0.16f));
                b.Ears(0.09f, 0.68f, 0.078f, new(0.48f, 1, -0.05f), new(0.4f, 0, 1), PointEar, black);
                b.Snout(new(0.995f, 0.95f, 0.005f, 0.003f), CatMouth, 0.002f);
                // Brushes on the ears, whiskers down to the breast.
                if (b.Lod < 2 && who != 3)
                    foreach (float s in (ReadOnlySpan<float>)[1, -1])
                    {
                        Vector3 tip = b.Rig.Rest[(int)(s > 0 ? Row.EarLeft : Row.EarRight)]![1];
                        b.Stick(s > 0 ? Row.EarLeft : Row.EarRight, 0.9f, [tip - new Vector3(s * 0.004f, 0.012f, 0), tip + new Vector3(s * 0.008f, 0.040f, -0.006f)], [0.0035f, 0.0006f], 4, _ => black, KitMaterial.Fur);
                    }
                b.Mane(b.Head, new(0.7f, 1.7f), new(1.45f, 2.6f), 2, 4, 0.15f, 0.05f, new(0.55f, 0.35f, 0.9f), (u, _) => Tint.Mix(side, white, 0.25f + 0.75f * u), 0.2f);
            }
        };
        return who == 3 ? Young(f, 0.32f, 0.8f) : f with { Size = who == 1 ? 0.66f : 0.60f };
    }
}
