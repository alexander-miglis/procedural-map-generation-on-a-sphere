using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Dogs, bears, the hyena and the badger.</summary>
internal static partial class Mammals
{
    private static readonly Shank[] PawFore =
    [
        new(0, 0.070f, 0.080f, 0.020f), new(0.5f, 0.080f, 0.090f, 0.050f), new(1, 0.055f, 0.064f, 0.044f), new(1.3f, 0.042f, 0.046f, 0.037f),
        new(1.65f, 0.034f, 0.035f, 0.031f), new(1.95f, 0.033f, 0.035f, 0.033f), new(2.25f, 0.029f, 0.031f, 0.030f), new(2.7f, 0.029f, 0.033f, 0.034f),
        new(3.05f, 0.032f, 0.034f, 0.043f), new(3.5f, 0.030f, 0.028f, 0.049f), new(4, 0.022f, 0.022f, 0.042f)
    ];

    private static readonly Shank[] PawHind =
    [
        new(0, 0.09f, 0.11f, 0.030f), new(0.5f, 0.122f, 0.155f, 0.070f), new(1, 0.080f, 0.132f, 0.060f), new(1.35f, 0.052f, 0.082f, 0.044f),
        new(1.7f, 0.031f, 0.040f, 0.028f), new(1.95f, 0.028f, 0.036f, 0.028f), new(2.1f, 0.027f, 0.034f, 0.029f), new(2.6f, 0.026f, 0.029f, 0.029f),
        new(3.05f, 0.030f, 0.032f, 0.040f), new(3.5f, 0.029f, 0.027f, 0.046f), new(4, 0.021f, 0.021f, 0.040f)
    ];

    private static readonly Shank[] BearFore =
    [
        new(0, 0.10f, 0.11f, 0.03f), new(0.5f, 0.11f, 0.12f, 0.075f), new(1, 0.085f, 0.098f, 0.074f), new(1.35f, 0.074f, 0.078f, 0.068f),
        new(1.7f, 0.063f, 0.064f, 0.060f), new(2, 0.058f, 0.060f, 0.059f), new(2.5f, 0.052f, 0.055f, 0.063f), new(3, 0.048f, 0.050f, 0.070f),
        new(3.5f, 0.043f, 0.042f, 0.078f), new(4, 0.034f, 0.030f, 0.068f)
    ];

    private static readonly Shank[] BearHind =
    [
        new(0, 0.12f, 0.12f, 0.03f), new(0.5f, 0.15f, 0.16f, 0.090f), new(1, 0.11f, 0.14f, 0.085f), new(1.4f, 0.080f, 0.095f, 0.068f),
        new(1.8f, 0.060f, 0.065f, 0.057f), new(2, 0.056f, 0.066f, 0.056f), new(2.4f, 0.052f, 0.054f, 0.062f), new(3, 0.046f, 0.046f, 0.070f),
        new(3.5f, 0.042f, 0.040f, 0.074f), new(4, 0.032f, 0.030f, 0.064f)
    ];

    private static readonly Cut[] DogHead =
    [
        new(-0.05f, 0.16f, -0.17f, 0.17f), new(0.10f, 0.22f, -0.225f, 0.235f), new(0.25f, 0.235f, -0.235f, 0.250f), new(0.38f, 0.215f, -0.225f, 0.215f),
        new(0.50f, 0.150f, -0.205f, 0.150f), new(0.62f, 0.115f, -0.190f, 0.126f), new(0.76f, 0.104f, -0.174f, 0.114f), new(0.90f, 0.094f, -0.148f, 0.103f),
        new(1.0f, 0.060f, -0.085f, 0.066f)
    ];

    private static readonly float[] PointEar = [0.32f, 0.36f, 0.31f, 0.19f, 0.03f], RoundEar = [0.36f, 0.48f, 0.52f, 0.42f, 0.16f];

    private static Form Dog => new()
    {
        Size = 0.80f,
        Trunk =
        [
            new(-0.53f, 0.86f, 0.70f, 0.06f), new(-0.46f, 0.93f, 0.62f, 0.10f), new(-0.32f, 0.965f, 0.57f, 0.125f), new(-0.12f, 0.955f, 0.565f, 0.12f),
            new(0.08f, 0.96f, 0.50f, 0.135f), new(0.24f, 0.985f, 0.455f, 0.135f), new(0.36f, 1.0f, 0.46f, 0.125f), new(0.47f, 0.95f, 0.53f, 0.11f),
            new(0.55f, 0.85f, 0.62f, 0.07f)
        ],
        Neck =
        [
            new(0.34f, 0.82f, 0.17f, 0.19f, 0.12f), new(0.48f, 0.92f, 0.155f, 0.175f, 0.130f), new(0.60f, 1.00f, 0.13f, 0.145f, 0.118f),
            new(0.70f, 1.07f, 0.075f, 0.085f, 0.080f)
        ],
        Head = DogHead, HeadLong = 0.36f, HeadDown = 0.25f,
        Tail =
        [
            new(-0.50f, 0.87f, 0.035f, 0.035f, 0.035f), new(-0.59f, 0.79f, 0.050f, 0.050f, 0.045f), new(-0.65f, 0.66f, 0.063f, 0.063f, 0.057f),
            new(-0.68f, 0.51f, 0.060f, 0.060f, 0.055f), new(-0.69f, 0.38f, 0.025f, 0.025f, 0.025f)
        ],
        Fore = new(new(0.34f, 0.80f), new(0.27f, 0.53f), new(0.30f, 0.20f), new(0.325f, 0.05f), new(0.385f, 0.026f), 0.075f, 0.085f, PawFore),
        Hind = new(new(-0.36f, 0.80f), new(-0.27f, 0.55f), new(-0.47f, 0.26f), new(-0.43f, 0.05f), new(-0.365f, 0.026f), 0.070f, 0.080f, PawHind),
        Foot = Foot.Paw, Toe = new(0.055f, 0.021f, 0.023f), Claws = 0.012f, Paws = true, Tears = true,
        Pace = Pace.Sprint, Flex = 0.26f, Walk = 0.95f, Run = 2.2f, LieDrop = 0.45f, LieBow = 0.05f, RunBow = -0.30f, RunHead = -0.10f, WalkBow = -0.15f, FeedHead = 0.75f,
        RunLift = 0.18f, Hair = 1.2f, NoseEnd = 0.5f, Shag = 0.05f, NeckShag = 0.08f
    };

    private static Form Wolf(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.42f, 0.38f, 0.35f), 3 => Tint.Rgb(0.52f, 0.45f, 0.37f), _ => Tint.Rgb(0.70f, 0.64f, 0.55f) };
        uint dark = Tint.Scale(side, 0.52f), pale = who == 2 ? Tint.Rgb(0.66f, 0.62f, 0.57f) : Tint.Rgb(0.93f, 0.90f, 0.83f);
        Form f = Dog with
        {
            Coat = new Coat
            {
                Side = side, Back = dark, Belly = pale, Neck = Tint.Mix(side, dark, 0.15f), Throat = pale, Crown = Tint.Mix(side, dark, 0.45f), Cheek = pale, Muzzle = Tint.Mix(side, pale, 0.45f),
                Chin = pale, Upper = Tint.Mix(side, Tint.Rgb(0.80f, 0.68f, 0.52f), 0.4f), Lower = Tint.Mix(side, Tint.Rgb(0.88f, 0.78f, 0.62f), 0.6f), Tail = Tint.Mix(side, dark, 0.35f), TailTip = Tint.Scale(dark, 0.5f),
                Ear = Tint.Mix(side, Tint.Rgb(0.55f, 0.40f, 0.27f), 0.5f), EarIn = Tint.Mix(pale, side, 0.3f),
                More = (p, c) => p.Kind == Kind.Trunk && p.S > 0.5f ? Tint.Mix(c, dark, 0.35f * Ease((0.9f - p.Phi) / 0.5f))
                    : p.Kind == Kind.Head && p.Phi < 1.1f && p.S is > 0.30f and < 0.52f ? Tint.Mix(c, dark, 0.35f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.42f, 0.86f, 0.0120f, 0, 0.7f, Tint.Rgb(0.55f, 0.36f, 0.10f));
                b.Ears(0.09f, 0.68f, 0.090f, new(0.36f, 1, -0.05f), new(0.45f, 0, 1), PointEar);
                b.Snout(new(0.985f, 0.95f, 0.006f, 0.004f), [new(0.50f, 1.9f), new(0.66f, 1.95f), new(0.80f, 1.95f), new(0.93f, 2.0f), new(1.0f, 2.4f)], 0.002f);
                b.Mane(b.Neck, new(1.4f, 2.3f), new(0.5f, 2.9f), 2, 7, 0.19f, 0.12f, new(1, 0.30f, 0.35f), (u, _) => Tint.Mix(Tint.Mix(side, dark, 0.3f), pale, 0.7f * Ease(u * 1.3f)));
                b.Mane(b.Head, new(0.5f, 1.3f), new(1.2f, 2.6f), 2, 3, 0.12f, 0.09f, new(1, 0.30f, 0.35f), (u, _) => Tint.Mix(side, pale, 0.4f + 0.6f * u));
            }
        };
        return who == 3 ? Young(f, 0.45f) with { NeckShag = 0.03f } : f with { Size = who == 1 ? 0.82f : 0.74f };
    }

    private static Form FoxForm => Dog with
    {
        Trunk =
        [
            new(-0.62f, 0.84f, 0.66f, 0.07f), new(-0.55f, 0.92f, 0.57f, 0.12f), new(-0.40f, 0.965f, 0.52f, 0.15f), new(-0.16f, 0.965f, 0.51f, 0.15f),
            new(0.08f, 0.965f, 0.46f, 0.16f), new(0.27f, 0.98f, 0.435f, 0.155f), new(0.40f, 0.985f, 0.45f, 0.14f), new(0.53f, 0.93f, 0.52f, 0.12f),
            new(0.62f, 0.82f, 0.62f, 0.07f)
        ],
        Neck =
        [
            new(0.40f, 0.80f, 0.17f, 0.18f, 0.125f), new(0.55f, 0.90f, 0.145f, 0.16f, 0.130f), new(0.67f, 0.99f, 0.12f, 0.14f, 0.118f),
            new(0.77f, 1.06f, 0.07f, 0.08f, 0.080f)
        ],
        Head =
        [
            new(-0.05f, 0.17f, -0.17f, 0.18f), new(0.10f, 0.225f, -0.22f, 0.255f), new(0.25f, 0.235f, -0.225f, 0.275f), new(0.38f, 0.205f, -0.21f, 0.230f),
            new(0.50f, 0.130f, -0.18f, 0.145f), new(0.62f, 0.080f, -0.150f, 0.100f), new(0.76f, 0.065f, -0.125f, 0.080f), new(0.90f, 0.060f, -0.100f, 0.068f),
            new(1.0f, 0.050f, -0.060f, 0.050f)
        ],
        HeadLong = 0.40f, HeadDown = 0.28f,
        Tail =
        [
            new(-0.58f, 0.85f, 0.045f, 0.045f, 0.045f), new(-0.74f, 0.74f, 0.085f, 0.085f, 0.080f), new(-0.92f, 0.58f, 0.115f, 0.115f, 0.110f),
            new(-1.10f, 0.40f, 0.115f, 0.115f, 0.110f), new(-1.26f, 0.27f, 0.080f, 0.080f, 0.075f), new(-1.36f, 0.21f, 0.025f, 0.025f, 0.025f)
        ],
        Fore = Dog.Fore with { Root = new(0.38f, 0.78f), Upper = new(0.31f, 0.50f), Middle = new(0.345f, 0.19f), Lower = new(0.37f, 0.055f), Tip = new(0.435f, 0.032f), Outer = 0.095f, Bone = 1.10f },
        Hind = Dog.Hind with { Root = new(-0.44f, 0.78f), Upper = new(-0.34f, 0.52f), Middle = new(-0.55f, 0.25f), Lower = new(-0.51f, 0.055f), Tip = new(-0.44f, 0.032f), Outer = 0.095f, Bone = 1.10f },
        Toe = new(0.060f, 0.024f, 0.026f), Claws = 0, Small = true, Hair = 2.0f, Walk = 0.52f, Run = 1.35f, Flex = 0.30f, LieDrop = 0.43f, TailRun = 0.75f, TailWalk = 0.25f, Shag = 0.04f, NeckShag = 0.06f,
        WalkBow = -0.25f, TailLie = 0.35f
    };

    private static Form RedFox(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.72f, 0.42f, 0.22f), 3 => Tint.Rgb(0.60f, 0.42f, 0.29f), _ => Tint.Rgb(0.86f, 0.45f, 0.19f) };
        uint white = Tint.Rgb(0.95f, 0.93f, 0.88f), black = Tint.Rgb(0.13f, 0.11f, 0.10f);
        Form f = FoxForm with
        {
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.80f), Belly = Tint.Rgb(0.88f, 0.84f, 0.78f), Neck = side, Throat = white, Crown = Tint.Scale(side, 0.92f), Cheek = side, Muzzle = side, Chin = white,
                Upper = side, Lower = black, Sock = 1.75f, Tail = Tint.Scale(side, 0.88f), TailTip = white, Ear = black, EarIn = Tint.Rgb(0.88f, 0.80f, 0.70f),
                // White from the corner of the eye down.
                More = (p, c) => p.Kind == Kind.Head && p.S > 0.42f ? Tint.Mix(c, white, Ease((p.Phi - 1.35f) / 0.25f))
                    : p.Kind == Kind.Tail && p.S is > 0.55f and < 0.80f ? Tint.Mix(c, black, 0.25f) : c
            },
            TailRings = [4.0f],
            Dress = b =>
            {
                b.Eyes(0.42f, 0.88f, 0.0075f, 0, 0.7f, Tint.Rgb(0.55f, 0.33f, 0.08f));
                b.Ears(0.10f, 0.72f, 0.085f, new(0.38f, 1, 0.02f), new(0.45f, 0, 1), PointEar);
                b.Snout(new(0.985f, 0.95f, 0.003f, 0.002f), [new(0.52f, 1.95f), new(0.70f, 1.95f), new(0.88f, 2.0f), new(1.0f, 2.4f)], 0.0011f);
                b.Mane(b.Head, new(0.7f, 1.5f), new(1.4f, 2.3f), 2, 3, 0.13f, 0.055f, new(1, 0.35f, 0.3f), (u, _) => Tint.Mix(side, white, Ease(u * 1.5f)));
            }
        };
        return who == 3 ? Young(f, 0.21f, 0.72f) : f with { Size = who == 1 ? 0.40f : 0.37f };
    }

    private static Form ArcticFox(int who)
    {
        // The last but one still has its brown summer coat.
        bool summer = who == 2;
        uint white = Tint.Rgb(0.97f, 0.97f, 0.96f), side = summer ? Tint.Rgb(0.52f, 0.44f, 0.37f) : who == 3 ? Tint.Rgb(0.58f, 0.53f, 0.48f) : white;
        uint low = summer ? Tint.Rgb(0.82f, 0.77f, 0.68f) : side;
        Form f = FoxForm with
        {
            Trunk = [.. FoxForm.Trunk.Select(s => s with { Half = s.Half * 1.22f, Bottom = s.Bottom - 0.05f, Z = s.Z * 0.94f })],
            Neck = [.. FoxForm.Neck.Select((r, i) => i == 3 ? r : r with { Up = r.Up * 1.12f, Down = r.Down * 1.2f, Half = r.Half * 1.25f })],
            Head =
            [
                new(-0.05f, 0.21f, -0.21f, 0.23f), new(0.10f, 0.285f, -0.28f, 0.33f), new(0.25f, 0.295f, -0.285f, 0.35f), new(0.40f, 0.255f, -0.26f, 0.285f),
                new(0.54f, 0.165f, -0.215f, 0.185f), new(0.66f, 0.105f, -0.175f, 0.130f), new(0.79f, 0.085f, -0.145f, 0.105f), new(0.91f, 0.075f, -0.115f, 0.088f),
                new(1.0f, 0.060f, -0.070f, 0.062f)
            ],
            HeadLong = 0.40f, Hair = 2.4f, Shag = 0.06f, NeckShag = 0.10f, Walk = 0.40f, Run = 1.1f, LieDrop = 0.38f,
            Fore = FoxForm.Fore with { Bone = 1.35f, Outer = 0.105f }, Hind = FoxForm.Hind with { Bone = 1.35f, Outer = 0.105f },
            Coat = new Coat
            {
                Side = side, Back = summer ? Tint.Scale(side, 0.8f) : Tint.Scale(side, 0.98f), Belly = low, Neck = side, Throat = low, Cheek = summer ? Tint.Mix(side, low, 0.4f) : side, Muzzle = Tint.Mix(side, low, 0.3f),
                Upper = side, Lower = summer ? Tint.Scale(side, 0.8f) : side, Tail = side, TailTip = side, Ear = summer ? Tint.Scale(side, 0.8f) : side,
                EarIn = Tint.Mix(side, Tint.Rgb(0.75f, 0.62f, 0.58f), 0.4f), Foot = Tint.Rgb(0.4f, 0.37f, 0.35f)
            },
            Dress = b =>
            {
                b.Eyes(0.44f, 0.88f, 0.0070f, 0, 0.7f, Tint.Rgb(0.55f, 0.36f, 0.12f));
                b.Ears(0.10f, 0.74f, 0.042f, new(0.45f, 1, 0.02f), new(0.45f, 0, 1), RoundEar);
                b.Snout(new(0.985f, 0.95f, 0.003f, 0.002f), [new(0.56f, 1.95f), new(0.72f, 1.95f), new(0.88f, 2.0f), new(1.0f, 2.4f)], 0.0011f);
                b.Mane(b.Head, new(0.6f, 1.5f), new(1.3f, 2.4f), 2, 3, 0.15f, 0.065f, new(1, 0.35f, 0.3f), (_, _) => side);
                b.Mane(b.Tail!, new(1.0f, 4.0f), new(0.3f, 2.8f), 4, 3, 0.17f, 0.10f, new(-1, 0.14f, 0.1f), (_, _) => side, 0.1f);
            }
        };
        return who == 3 ? Young(f, 0.17f, 0.7f) : f with { Size = who == 1 ? 0.31f : 0.29f };
    }

    private static Form Fennec(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.88f, 0.76f, 0.58f) : Tint.Rgb(0.94f, 0.82f, 0.63f), white = Tint.Rgb(0.98f, 0.95f, 0.89f);
        Form f = FoxForm with
        {
            HeadLong = 0.42f, Hair = 3.0f, Walk = 0.27f, Run = 0.85f, RunLift = 0.24f, TailRun = 0.7f,
            Tail = [.. FoxForm.Tail.Select(r => r with { Up = r.Up * 0.85f, Down = r.Down * 0.85f, Half = r.Half * 0.85f, Z = -0.58f + (r.Z + 0.58f) * 0.85f })],
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.86f), Belly = white, Neck = Tint.Mix(side, white, 0.3f), Throat = white, Crown = Tint.Scale(side, 0.93f), Cheek = white, Muzzle = Tint.Mix(white, side, 0.3f), Chin = white,
                Upper = Tint.Mix(side, white, 0.3f), Lower = Tint.Mix(side, white, 0.5f), Tail = Tint.Scale(side, 0.88f), TailTip = Tint.Rgb(0.18f, 0.14f, 0.11f), Ear = side, EarIn = Tint.Rgb(0.95f, 0.84f, 0.76f),
                More = (p, c) => p.Kind == Kind.Head && p.S is > 0.40f and < 0.62f && p.Phi is > 0.35f and < 0.85f ? Tint.Mix(c, Tint.Rgb(0.45f, 0.32f, 0.20f), 0.5f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.44f, 0.92f, 0.0068f, 0, 0.7f, Tint.Rgb(0.14f, 0.08f, 0.05f), 1.15f);
                b.Ears(0.12f, 0.72f, 0.115f, new(0.50f, 1, -0.05f), new(0.4f, 0, 1), [0.17f, 0.27f, 0.29f, 0.19f, 0.03f]);
                b.Snout(new(0.985f, 0.95f, 0.002f, 0.0015f), [new(0.56f, 1.95f), new(0.72f, 1.95f), new(0.88f, 2.0f), new(1.0f, 2.4f)], 0.0007f);
            }
        };
        return who == 3 ? Young(f, 0.115f, 0.75f) : f with { Size = who == 1 ? 0.21f : 0.195f };
    }

    private static Form Hyena(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.66f, 0.55f, 0.42f) : who == 3 ? Tint.Rgb(0.36f, 0.29f, 0.24f) : Tint.Rgb(0.76f, 0.66f, 0.50f), dark = Tint.Rgb(0.22f, 0.17f, 0.14f);
        Form f = Dog with
        {
            Trunk =
            [
                new(-0.52f, 0.72f, 0.58f, 0.06f), new(-0.46f, 0.79f, 0.52f, 0.10f), new(-0.32f, 0.835f, 0.48f, 0.13f), new(-0.12f, 0.87f, 0.47f, 0.145f),
                new(0.08f, 0.92f, 0.435f, 0.155f), new(0.25f, 0.975f, 0.42f, 0.150f), new(0.37f, 1.0f, 0.43f, 0.135f), new(0.48f, 0.96f, 0.50f, 0.115f),
                new(0.56f, 0.86f, 0.60f, 0.07f)
            ],
            Neck =
            [
                new(0.34f, 0.81f, 0.18f, 0.20f, 0.125f), new(0.50f, 0.93f, 0.165f, 0.175f, 0.125f), new(0.64f, 1.02f, 0.14f, 0.15f, 0.115f),
                new(0.75f, 1.08f, 0.075f, 0.085f, 0.080f)
            ],
            Head =
            [
                new(-0.05f, 0.17f, -0.19f, 0.18f), new(0.10f, 0.225f, -0.255f, 0.25f), new(0.25f, 0.225f, -0.265f, 0.265f), new(0.40f, 0.195f, -0.25f, 0.225f),
                new(0.54f, 0.150f, -0.225f, 0.165f), new(0.68f, 0.130f, -0.200f, 0.140f), new(0.82f, 0.120f, -0.175f, 0.130f), new(0.93f, 0.105f, -0.145f, 0.112f),
                new(1.0f, 0.070f, -0.095f, 0.078f)
            ],
            HeadLong = 0.35f, HeadDown = 0.32f,
            Hind = Dog.Hind with { Root = new(-0.36f, 0.68f), Upper = new(-0.28f, 0.475f), Middle = new(-0.46f, 0.235f), Lower = new(-0.42f, 0.05f), Tip = new(-0.355f, 0.026f) },
            Tail = [new(-0.51f, 0.73f, 0.022f, 0.022f, 0.022f), new(-0.55f, 0.62f, 0.026f, 0.026f, 0.026f), new(-0.565f, 0.48f, 0.036f, 0.036f, 0.034f), new(-0.565f, 0.34f, 0.012f, 0.012f, 0.012f)],
            Skin = KitMaterial.FurSpots, LegSkin = KitMaterial.FurSpots, NeckSkin = KitMaterial.Fur, PlainBelow = 1.9f, Hair = 0.85f, Walk = 1.0f, Run = 2.1f, Pace = Pace.Gallop, Flex = 0.12f, RunBow = -0.12f, LieDrop = 0.41f, WalkBow = -0.12f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.92f), Belly = Tint.Scale(side, 0.95f), Neck = side, Cheek = Tint.Scale(side, 0.85f), Crown = Tint.Scale(side, 0.85f), Muzzle = dark, Lower = Tint.Mix(side, dark, 0.6f),
                Tail = Tint.Mix(side, dark, 0.3f), TailTip = dark, Ear = Tint.Mix(side, dark, 0.4f), Sock = 2.2f
            },
            Dress = b =>
            {
                b.Eyes(0.42f, 0.86f, 0.0125f, dark, 0.6f, Tint.Rgb(0.25f, 0.15f, 0.07f));
                b.Ears(0.09f, 0.74f, 0.098f, new(0.55f, 1, -0.05f), new(0.45f, 0, 1), RoundEar);
                b.Snout(new(0.985f, 0.95f, 0.007f, 0.005f), [new(0.52f, 1.9f), new(0.68f, 1.95f), new(0.84f, 1.95f), new(1.0f, 2.3f)], 0.0025f);
                b.Mane(b.Neck, new(1.1f, 3.6f), new(0.05f, 0.45f), 7, 2, 0.10f, 0.035f, new(0.9f, 0.55f, 0), (_, _) => Tint.Mix(side, dark, 0.35f), 0.1f);
            }
        };
        return who == 3 ? Young(f, 0.42f) with { Skin = KitMaterial.Fur, LegSkin = KitMaterial.Fur } : f with { Size = who == 1 ? 0.82f : 0.86f };
    }

    private static Form Bear => new()
    {
        Size = 1.15f,
        Trunk =
        [
            new(-0.66f, 0.74f, 0.54f, 0.10f), new(-0.59f, 0.85f, 0.47f, 0.18f), new(-0.43f, 0.915f, 0.42f, 0.23f), new(-0.18f, 0.915f, 0.395f, 0.245f),
            new(0.07f, 0.92f, 0.375f, 0.245f), new(0.25f, 0.985f, 0.375f, 0.235f, 1.1f), new(0.38f, 1.0f, 0.39f, 0.205f, 1.2f), new(0.51f, 0.91f, 0.45f, 0.165f),
            new(0.60f, 0.78f, 0.53f, 0.09f)
        ],
        Neck =
        [
            new(0.40f, 0.70f, 0.23f, 0.24f, 0.18f), new(0.58f, 0.76f, 0.19f, 0.22f, 0.175f), new(0.72f, 0.82f, 0.155f, 0.18f, 0.155f),
            new(0.84f, 0.87f, 0.09f, 0.11f, 0.10f)
        ],
        Head =
        [
            new(-0.05f, 0.21f, -0.21f, 0.23f), new(0.10f, 0.295f, -0.28f, 0.325f), new(0.26f, 0.305f, -0.295f, 0.345f), new(0.41f, 0.265f, -0.28f, 0.300f),
            new(0.54f, 0.165f, -0.255f, 0.220f), new(0.67f, 0.120f, -0.235f, 0.175f), new(0.80f, 0.112f, -0.215f, 0.160f), new(0.92f, 0.105f, -0.175f, 0.142f),
            new(1.0f, 0.065f, -0.100f, 0.090f)
        ],
        HeadLong = 0.375f, HeadDown = 0.40f,
        Tail = [new(-0.66f, 0.72f, 0.028f, 0.028f, 0.040f), new(-0.695f, 0.67f, 0.022f, 0.022f, 0.032f), new(-0.705f, 0.62f, 0.008f, 0.008f, 0.012f)],
        Fore = new(new(0.38f, 0.76f), new(0.30f, 0.44f), new(0.345f, 0.155f), new(0.39f, 0.062f), new(0.475f, 0.032f), 0.13f, 0.150f, BearFore) { Muscle = 1.10f, Bone = 1.22f },
        Hind = new(new(-0.47f, 0.70f), new(-0.34f, 0.41f), new(-0.53f, 0.115f), new(-0.43f, 0.052f), new(-0.325f, 0.032f), 0.125f, 0.145f, BearHind) { Muscle = 1.12f, Bone = 1.20f },
        Foot = Foot.Paw, Toe = new(0.070f, 0.036f, 0.034f), Claws = 0.055f, Paws = true, Tears = true, Join = 0.09f,
        Pace = Pace.Gallop, Flex = 0.14f, Walk = 1.15f, Run = 2.5f, RunLift = 0.14f, WalkLift = 0.06f, ToeOff = 0.8f, LieDrop = 0.37f, LieThick = 0.055f, RunBow = -0.05f, WalkBow = -0.10f,
        FeedHead = 0.55f, Hair = 0.9f, Shag = 0.07f, NeckShag = 0.09f, NoseEnd = 0.4f, TailSwing = 0.3f, TailRun = 0, LieOut = 0.03f
    };

    private static Form BrownBear(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.60f, 0.45f, 0.30f), 3 => Tint.Rgb(0.42f, 0.29f, 0.20f), _ => Tint.Rgb(0.47f, 0.32f, 0.21f) };
        uint pale = Tint.Rgb(0.70f, 0.54f, 0.37f);
        Form f = Bear with
        {
            Coat = new Coat
            {
                Side = side, Back = Tint.Mix(side, pale, 0.25f), Belly = Tint.Scale(side, 0.72f), Neck = Tint.Mix(side, pale, 0.15f), Throat = Tint.Scale(side, 0.8f), Crown = Tint.Mix(side, pale, 0.25f), Cheek = side,
                Muzzle = Tint.Mix(side, pale, 0.55f), Chin = side, Upper = Tint.Scale(side, 0.85f), Lower = Tint.Scale(side, 0.62f), Inner = Tint.Scale(side, 0.7f), Tail = side, EarIn = Tint.Scale(side, 0.7f), Foot = Tint.Rgb(0.30f, 0.25f, 0.20f)
            },
            Dress = b =>
            {
                b.Eyes(0.44f, 0.80f, 0.0125f, 0, 0.8f, Tint.Rgb(0.20f, 0.11f, 0.05f));
                b.Ears(0.08f, 0.80f, 0.095f, new(0.62f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.5f);
                b.Snout(new(0.985f, 0.95f, 0.011f, 0.008f), [new(0.56f, 1.95f), new(0.70f, 1.95f), new(0.84f, 1.95f), new(1.0f, 2.3f)], 0.003f);
            }
        };
        return who == 3 ? Young(f, 0.48f) : f with { Size = who == 1 ? 1.18f : 1.0f };
    }

    private static Form PolarBear(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.93f, 0.87f, 0.74f) : Tint.Rgb(0.96f, 0.93f, 0.85f), shade = Tint.Rgb(0.86f, 0.80f, 0.68f);
        Form f = Bear with
        {
            Trunk =
            [
                new(-0.72f, 0.80f, 0.56f, 0.10f), new(-0.64f, 0.93f, 0.46f, 0.18f), new(-0.46f, 1.0f, 0.40f, 0.235f), new(-0.20f, 0.99f, 0.375f, 0.25f),
                new(0.06f, 0.965f, 0.36f, 0.24f), new(0.25f, 0.965f, 0.37f, 0.22f), new(0.40f, 0.955f, 0.40f, 0.19f), new(0.55f, 0.87f, 0.45f, 0.155f),
                new(0.65f, 0.76f, 0.53f, 0.09f)
            ],
            Neck =
            [
                new(0.42f, 0.69f, 0.20f, 0.21f, 0.165f), new(0.63f, 0.75f, 0.155f, 0.175f, 0.145f), new(0.82f, 0.81f, 0.120f, 0.135f, 0.120f),
                new(0.96f, 0.86f, 0.075f, 0.085f, 0.080f)
            ],
            Head =
            [
                new(-0.05f, 0.18f, -0.19f, 0.19f), new(0.10f, 0.235f, -0.245f, 0.25f), new(0.26f, 0.235f, -0.25f, 0.26f), new(0.40f, 0.205f, -0.235f, 0.225f),
                new(0.53f, 0.160f, -0.215f, 0.175f), new(0.66f, 0.130f, -0.200f, 0.148f), new(0.80f, 0.115f, -0.185f, 0.138f), new(0.92f, 0.100f, -0.155f, 0.122f),
                new(1.0f, 0.065f, -0.100f, 0.088f)
            ],
            HeadLong = 0.33f, HeadDown = 0.28f, Walk = 1.35f, Run = 2.8f, Hair = 0.8f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.84f, Swim = 1.5f, SwimBow = 0.25f, SwimHead = 0.10f,
            Coat = new Coat
            {
                Side = side, Back = side, Belly = shade, Throat = Tint.Mix(side, shade, 0.5f), Crown = side, Cheek = side, Muzzle = Tint.Mix(side, shade, 0.4f), Lower = Tint.Mix(side, shade, 0.4f), Inner = shade,
                EarIn = Tint.Rgb(0.55f, 0.50f, 0.45f), Foot = Tint.Rgb(0.16f, 0.14f, 0.13f)
            },
            Dress = b =>
            {
                b.Eyes(0.42f, 0.82f, 0.0125f, 0, 0.8f, Tint.Rgb(0.12f, 0.08f, 0.05f));
                b.Ears(0.08f, 0.88f, 0.075f, new(0.75f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, cup: 0.5f);
                b.Snout(new(0.985f, 0.95f, 0.012f, 0.008f), [new(0.56f, 1.95f), new(0.70f, 1.95f), new(0.84f, 1.95f), new(1.0f, 2.3f)], 0.003f);
            }
        };
        return who == 3 ? Young(f, 0.55f) : f with { Size = who == 1 ? 1.38f : 1.12f };
    }

    private static Form Badger(int who)
    {
        uint grey = who == 2 ? Tint.Rgb(0.62f, 0.56f, 0.48f) : Tint.Rgb(0.66f, 0.65f, 0.63f), black = Tint.Rgb(0.12f, 0.11f, 0.11f), white = Tint.Rgb(0.95f, 0.94f, 0.91f);
        Form f = Bear with
        {
            Trunk =
            [
                new(-1.10f, 0.66f, 0.42f, 0.13f), new(-0.98f, 0.82f, 0.31f, 0.27f), new(-0.70f, 0.98f, 0.22f, 0.39f), new(-0.30f, 1.03f, 0.19f, 0.43f),
                new(0.12f, 1.0f, 0.20f, 0.40f), new(0.46f, 0.93f, 0.24f, 0.34f), new(0.72f, 0.84f, 0.32f, 0.27f), new(0.88f, 0.72f, 0.41f, 0.15f)
            ],
            Neck = [new(0.52f, 0.60f, 0.27f, 0.27f, 0.27f), new(0.84f, 0.61f, 0.22f, 0.23f, 0.24f), new(1.06f, 0.60f, 0.12f, 0.13f, 0.14f)],
            Head =
            [
                new(-0.06f, 0.17f, -0.17f, 0.18f), new(0.08f, 0.235f, -0.225f, 0.245f), new(0.24f, 0.235f, -0.225f, 0.25f), new(0.40f, 0.195f, -0.20f, 0.20f),
                new(0.55f, 0.145f, -0.170f, 0.150f), new(0.70f, 0.115f, -0.145f, 0.118f), new(0.84f, 0.100f, -0.125f, 0.098f), new(0.94f, 0.095f, -0.105f, 0.088f),
                new(1.0f, 0.065f, -0.070f, 0.065f)
            ],
            HeadLong = 0.50f, HeadDown = 0.22f,
            Tail = [new(-1.08f, 0.58f, 0.08f, 0.08f, 0.08f), new(-1.24f, 0.49f, 0.10f, 0.10f, 0.10f), new(-1.40f, 0.41f, 0.04f, 0.04f, 0.04f)],
            Fore = new(new(0.50f, 0.62f), new(0.40f, 0.38f), new(0.50f, 0.17f), new(0.56f, 0.085f), new(0.69f, 0.060f), 0.22f, 0.29f, PawFore) { Muscle = 1.9f, Bone = 2.2f },
            Hind = new(new(-0.74f, 0.62f), new(-0.56f, 0.40f), new(-0.76f, 0.17f), new(-0.66f, 0.080f), new(-0.52f, 0.055f), 0.22f, 0.29f, PawHind) { Muscle = 1.8f, Bone = 2.2f },
            Toe = new(0.11f, 0.055f, 0.055f), Claws = 0.09f, Small = true, Join = 0.12f, NeckJoin = 0.25f, Hair = 2.0f, Shag = 0.05f, NeckShag = 0.03f, Walk = 0.42f, Run = 0.95f, Flex = 0.16f, LieDrop = 0.17f, LieThick = 0.08f,
            TailSwing = 0.5f, TailRun = 0.3f, HeadSeams = [0.42f, 1.12f], FeedHead = 0.35f,
            Coat = new Coat
            {
                Side = grey, Back = Tint.Scale(grey, 0.78f), Belly = black, Neck = grey, Throat = black, Crown = white, Cheek = white, Muzzle = white, Chin = black, Upper = black, Lower = black, Inner = black, Tail = Tint.Mix(grey, white, 0.5f), Foot = Tint.Rgb(0.45f, 0.40f, 0.33f),
                Ear = black, EarIn = black,
                // A black stripe through each eye, white between them.
                More = (p, c) => p.Kind == Kind.Head && p.S < 0.95f ? p.Phi < 0.42f ? white : p.Phi < 1.12f ? black : p.Phi < 2.2f ? white : black
                    : p.Kind == Kind.Trunk ? Tint.Mix(c, black, Ease((p.Phi - 1.75f) / 0.35f)) : p.Kind == Kind.Neck && p.Phi < 0.42f && p.S > 0.6f ? white : c
            },
            Dress = b =>
            {
                b.Eyes(0.46f, 0.78f, 0.0042f, black, 0.6f, Tint.Rgb(0.06f, 0.04f, 0.03f));
                b.Ears(0.10f, 0.98f, 0.026f, new(0.8f, 1, -0.05f), new(0.4f, 0, 1), RoundEar, white, cup: 0.4f);
                b.Snout(new(0.985f, 0.9f, 0.003f, 0.002f), [new(0.60f, 1.95f), new(0.74f, 1.95f), new(0.86f, 1.95f), new(1.0f, 2.3f)], 0.0011f);
            }
        };
        return who == 3 ? Young(f, 0.17f) : f with { Size = who == 1 ? 0.31f : 0.28f };
    }
}
