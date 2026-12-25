using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Goats and antelopes.</summary>
internal static partial class Mammals
{
    private static readonly Cut[] GoatHead =
    [
        new(-0.04f, 0.15f, -0.17f, 0.14f), new(0.10f, 0.205f, -0.21f, 0.175f), new(0.25f, 0.215f, -0.23f, 0.190f), new(0.38f, 0.185f, -0.22f, 0.165f),
        new(0.52f, 0.145f, -0.195f, 0.130f), new(0.66f, 0.120f, -0.165f, 0.110f), new(0.80f, 0.105f, -0.145f, 0.105f), new(0.92f, 0.085f, -0.125f, 0.098f),
        new(1.0f, 0.055f, -0.085f, 0.072f)
    ];

    private static Form Goat => new()
    {
        Size = 0.95f,
        Trunk =
        [
            new(-0.55f, 0.86f, 0.67f, 0.07f), new(-0.49f, 0.94f, 0.57f, 0.125f), new(-0.36f, 0.97f, 0.52f, 0.155f), new(-0.15f, 0.96f, 0.505f, 0.175f),
            new(0.07f, 0.955f, 0.465f, 0.190f), new(0.24f, 0.985f, 0.455f, 0.175f), new(0.37f, 1.0f, 0.47f, 0.145f, 1.2f), new(0.49f, 0.93f, 0.53f, 0.115f),
            new(0.57f, 0.82f, 0.62f, 0.065f)
        ],
        Neck =
        [
            new(0.37f, 0.80f, 0.17f, 0.20f, 0.11f), new(0.50f, 0.92f, 0.145f, 0.175f, 0.10f), new(0.61f, 1.06f, 0.115f, 0.135f, 0.085f),
            new(0.69f, 1.18f, 0.080f, 0.095f, 0.065f), new(0.735f, 1.245f, 0.045f, 0.055f, 0.045f)
        ],
        Head = GoatHead, HeadLong = 0.31f, HeadDown = 0.68f,
        Tail = [new(-0.54f, 0.88f, 0.016f, 0.016f, 0.024f), new(-0.585f, 0.83f, 0.016f, 0.016f, 0.028f), new(-0.61f, 0.76f, 0.008f, 0.008f, 0.014f)],
        Fore = new(new(0.33f, 0.79f), new(0.29f, 0.51f), new(0.32f, 0.28f), new(0.31f, 0.085f), new(0.355f, 0), 0.085f, 0.10f, HoofFore) { Muscle = 1.1f, Bone = 1.2f },
        Hind = new(new(-0.38f, 0.80f), new(-0.30f, 0.545f), new(-0.50f, 0.335f), new(-0.465f, 0.09f), new(-0.415f, 0), 0.085f, 0.105f, HoofHind) { Muscle = 1.05f, Bone = 1.2f },
        Walk = 0.95f, Run = 2.2f, Dewclaws = true, LieDrop = 0.45f, LieBow = -0.05f, RunBow = -0.12f, RunHead = -0.05f, Toe = new(0.066f, 0.060f, 0.048f), Hair = 1.3f
    };

    /// <summary>Grey-brown horn with darker rings.</summary>
    private static uint HornTint(float t) => Tint.Mix(Tint.Rgb(0.42f, 0.36f, 0.29f), Tint.Rgb(0.22f, 0.19f, 0.16f), Ease((t - 0.6f) / 0.4f));

    private static Form Ibex(int who)
    {
        bool buck = who == 1;
        uint side = who switch { 1 => Tint.Rgb(0.56f, 0.46f, 0.37f), 2 => Tint.Rgb(0.62f, 0.54f, 0.45f), _ => Tint.Rgb(0.70f, 0.57f, 0.43f) }, dark = Tint.Rgb(0.25f, 0.20f, 0.17f);
        Form f = Goat with
        {
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.72f), Belly = Tint.Rgb(0.88f, 0.83f, 0.74f), Neck = Tint.Scale(side, 0.92f), Throat = Tint.Scale(side, 0.80f), Crown = Tint.Scale(side, 0.74f),
                Cheek = Tint.Scale(side, 0.92f), Muzzle = Tint.Mix(side, dark, 0.35f), Chin = Tint.Rgb(0.72f, 0.65f, 0.56f), Lower = dark, Sock = 1.75f, Rump = Tint.Mix(side, Tint.Rgb(0.88f, 0.83f, 0.74f), 0.55f), Tail = dark, Iris = Tint.Rgb(0.50f, 0.36f, 0.16f),
                // A dark band parts the flank from the belly.
                More = (p, c) => p.Kind == Kind.Trunk ? Tint.Mix(c, dark, 0.6f * Ease(1 - MathF.Abs(p.Phi - 1.95f) / 0.35f) * Ease((p.S - 0.15f) / 0.2f)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.32f, 1.10f, 0.0140f, Tint.Scale(side, 1.05f));
                b.Ears(0.09f, 1.05f, 0.115f, new(0.95f, 0.42f, -0.10f), new(0.25f, 0.05f, 1), LeafEar);
                b.Snout(new(0.95f, 1.10f, 0.0085f, 0.0045f), [new(0.72f, 1.95f), new(0.82f, 1.95f), new(0.92f, 1.95f), new(0.99f, 2.1f)], 0.0018f);
                // Sabres swept back over the shoulders; the goat has short ones.
                if (buck)
                    b.Horns(0.17f, 0.30f, [new(0, -0.03f, 0.01f), new(0.02f, 0.15f, 0.01f), new(0.055f, 0.33f, -0.07f), new(0.095f, 0.45f, -0.22f), new(0.13f, 0.47f, -0.40f), new(0.155f, 0.39f, -0.55f), new(0.16f, 0.29f, -0.63f)],
                            [0.040f, 0.039f, 0.036f, 0.032f, 0.026f, 0.017f, 0.005f], HornTint, 13, 0.11f, 7, 0.82f);
                else if (who != 3)
                    b.Horns(0.17f, 0.30f, [new(0, -0.02f, 0), new(0.01f, 0.09f, 0), new(0.025f, 0.17f, -0.05f), new(0.035f, 0.21f, -0.12f)], [0.018f, 0.016f, 0.012f, 0.004f], HornTint, 5, 0.08f, 6);
                if (buck)
                    b.Mane(b.Head, new(5.4f, 6.4f), new(2.7f, 3.1f), 3, 2, 0.12f, 0.035f, new(0.25f, 0.1f, 1), (_, _) => dark, 0.1f);
            }
        };
        if (buck) f = f with { Neck = [.. f.Neck.Select((r, i) => i is 0 or 4 ? r : r with { Down = r.Down * 1.10f, Up = r.Up * 1.08f, Half = r.Half * 1.18f })], NeckShag = 0.04f };
        return who == 3 ? Young(f, 0.45f) : f with { Size = buck ? 0.94f : 0.74f };
    }

    private static Form Chamois(int who)
    {
        bool summer = who is 0 or 3;
        uint side = summer ? Tint.Rgb(0.66f, 0.49f, 0.33f) : who == 1 ? Tint.Rgb(0.30f, 0.24f, 0.20f) : Tint.Rgb(0.38f, 0.30f, 0.24f);
        uint black = Tint.Rgb(0.16f, 0.13f, 0.12f), white = Tint.Rgb(0.95f, 0.90f, 0.80f);
        Form f = Goat with
        {
            Trunk = [.. Goat.Trunk.Select(s => s with { Half = s.Half * 0.90f, Bottom = s.Bottom + 0.035f })],
            Neck =
            [
                new(0.36f, 0.81f, 0.155f, 0.17f, 0.10f), new(0.48f, 0.95f, 0.125f, 0.145f, 0.085f), new(0.58f, 1.11f, 0.10f, 0.11f, 0.070f),
                new(0.655f, 1.25f, 0.072f, 0.08f, 0.055f), new(0.70f, 1.32f, 0.04f, 0.05f, 0.04f)
            ],
            HeadLong = 0.29f, HeadDown = 0.60f,
            Fore = Goat.Fore with { Upper = new(0.29f, 0.54f), Middle = new(0.32f, 0.30f), Muscle = 0.95f, Bone = 1.05f },
            Hind = Goat.Hind with { Root = new(-0.38f, 0.82f), Upper = new(-0.30f, 0.57f), Middle = new(-0.51f, 0.36f), Bone = 1.05f },
            Walk = 0.85f, Run = 2.3f, RunLift = 0.24f, LieDrop = 0.485f, HeadSeams = [0.62f, 1.75f],
            Coat = new Coat
            {
                Side = side, Back = Tint.Mix(side, black, 0.6f), Belly = summer ? Tint.Rgb(0.80f, 0.68f, 0.52f) : Tint.Scale(side, 0.8f), Neck = side, Throat = Tint.Scale(side, 0.9f), Crown = white, Cheek = white,
                Muzzle = white, Chin = white, Lower = black, Sock = 1.5f, Rump = white, Tail = black, Ear = side, EarIn = white, Nose = black,
                // White of face, but for a stripe from the ear through the eye to the lips.
                More = (p, c) => p.Kind != Kind.Head || p.S > 0.985f ? c : p.Phi is > 0.63f and < 1.74f && p.S < 0.93f ? Tint.Mix(black, white, 0.05f) : p.S < 0.2f ? Tint.Mix(side, white, Ease(p.S / 0.2f)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.34f, 1.10f, 0.0120f, Tint.Rgb(0.30f, 0.24f, 0.20f));
                b.Ears(0.08f, 0.95f, 0.110f, new(0.62f, 0.85f, -0.20f), new(0.45f, 0.05f, 1), [0.12f, 0.20f, 0.21f, 0.15f, 0.03f]);
                b.Snout(new(0.95f, 1.10f, 0.007f, 0.004f), [new(0.74f, 1.95f), new(0.84f, 1.95f), new(0.93f, 1.95f), new(0.99f, 2.1f)], 0.0016f);
                if (who != 3)
                    b.Horns(0.20f, 0.30f, [new(0, -0.02f, 0), new(0.012f, 0.10f, 0.025f), new(0.022f, 0.21f, 0.035f), new(0.03f, 0.275f, 0.005f), new(0.034f, 0.265f, -0.045f), new(0.035f, 0.215f, -0.065f)],
                            [0.017f, 0.016f, 0.014f, 0.012f, 0.008f, 0.002f], _ => Tint.Rgb(0.14f, 0.12f, 0.11f), 10, 0.05f, 6);
                if (!summer) b.Crest(b.Trunk, 1.2f, b.Trunk.Last - 1.6f, 10, t => b.Size * 0.05f * MathF.Sin(MathF.PI * MathF.Min(1, t * 1.1f + 0.05f)), 0.012f, _ => black, 0.4f, lean: 0.8f);
            }
        };
        return who == 3 ? Young(f, 0.42f) : f with { Size = who == 1 ? 0.80f : 0.74f };
    }

    private static Form Saiga(int who)
    {
        bool ram = who == 1;
        uint side = who == 2 ? Tint.Rgb(0.90f, 0.84f, 0.74f) : Tint.Rgb(0.80f, 0.63f, 0.43f), white = Tint.Rgb(0.95f, 0.92f, 0.85f);
        float k = ram ? 1 : 0.72f;
        Form f = Goat with
        {
            Trunk = [.. Goat.Trunk.Select(s => s with { Bottom = s.Bottom + 0.03f })],
            Neck =
            [
                new(0.37f, 0.80f, 0.16f, 0.18f, 0.10f), new(0.50f, 0.90f, 0.13f, 0.15f, 0.088f), new(0.62f, 1.00f, 0.105f, 0.115f, 0.075f),
                new(0.71f, 1.08f, 0.075f, 0.085f, 0.060f), new(0.76f, 1.12f, 0.045f, 0.055f, 0.045f)
            ],
            // The nose: a soft trunk that hangs over the lips.
            Head =
            [
                new(-0.04f, 0.14f, -0.16f, 0.14f), new(0.10f, 0.20f, -0.20f, 0.17f), new(0.24f, 0.21f, -0.225f, 0.18f), new(0.38f, 0.185f, -0.215f, 0.155f),
                new(0.52f, 0.17f + 0.03f * k, -0.20f, 0.135f), new(0.68f, 0.17f + 0.07f * k, -0.19f, 0.135f + 0.02f * k), new(0.82f, 0.13f + 0.08f * k, -0.20f, 0.14f + 0.03f * k), new(0.94f, 0.06f + 0.06f * k, -0.21f - 0.05f * k, 0.13f + 0.02f * k),
                new(1.03f, -0.05f, -0.22f - 0.05f * k, 0.10f)
            ],
            HeadLong = 0.34f, HeadDown = 0.72f, NoseEnd = 0.25f, Chin = 0.05f,
            Fore = Goat.Fore with { Upper = new(0.29f, 0.53f), Middle = new(0.32f, 0.295f), Muscle = 0.92f, Bone = 0.98f },
            Hind = Goat.Hind with { Upper = new(-0.30f, 0.56f), Middle = new(-0.51f, 0.35f), Muscle = 0.95f, Bone = 0.98f },
            Tail = [new(-0.54f, 0.88f, 0.012f, 0.012f, 0.018f), new(-0.58f, 0.84f, 0.012f, 0.012f, 0.018f), new(-0.60f, 0.78f, 0.006f, 0.006f, 0.01f)],
            Walk = 0.85f, Run = 2.6f, RunLift = 0.17f, Airy = true, LieDrop = 0.48f, RunBow = -0.35f, RunHead = 0.1f, NeckShag = who == 2 ? 0.05f : 0,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.86f), Belly = white, Neck = side, Throat = Tint.Mix(side, white, 0.6f), Crown = Tint.Mix(side, white, 0.2f), Cheek = Tint.Mix(side, white, 0.35f),
                Muzzle = Tint.Mix(side, Tint.Rgb(0.70f, 0.58f, 0.48f), 0.5f), Nose = Tint.Rgb(0.50f, 0.40f, 0.35f), Chin = white, Lower = Tint.Mix(side, white, 0.5f), Rump = white, Tail = white
            },
            Dress = b =>
            {
                b.Eyes(0.32f, 1.05f, 0.0125f, Tint.Mix(side, white, 0.7f));
                b.Ears(0.07f, 1.05f, 0.085f, new(0.95f, 0.35f, -0.15f), new(0.3f, 0.05f, 1), [0.18f, 0.29f, 0.31f, 0.22f, 0.05f]);
                // Two round holes side by side at the end of it, that look down.
                b.Snout(new(1.0f, 0.75f, 0.013f, 0.009f), [new(0.72f, 2.2f), new(0.82f, 2.25f), new(0.92f, 2.3f), new(0.99f, 2.4f)], 0.0016f);
                if (ram)
                    b.Horns(0.17f, 0.42f, [new(0, -0.02f, 0), new(0.025f, 0.12f, -0.02f), new(0.055f, 0.24f, -0.07f), new(0.05f, 0.34f, -0.10f), new(0.03f, 0.43f, -0.07f)],
                            [0.021f, 0.020f, 0.017f, 0.012f, 0.003f], t => Tint.Mix(Tint.Rgb(0.80f, 0.64f, 0.40f), Tint.Rgb(0.34f, 0.26f, 0.18f), Ease((t - 0.82f) / 0.18f)), 10, 0.10f, 6);
            }
        };
        return who == 3 ? Young(f, 0.42f, 0.9f) : f with { Size = ram ? 0.76f : 0.68f };
    }

    private static Form Antelope => Deer with
    {
        Trunk =
        [
            new(-0.52f, 0.86f, 0.68f, 0.07f), new(-0.46f, 0.93f, 0.60f, 0.125f), new(-0.33f, 0.96f, 0.555f, 0.155f), new(-0.13f, 0.95f, 0.54f, 0.165f),
            new(0.07f, 0.955f, 0.50f, 0.175f), new(0.23f, 0.985f, 0.485f, 0.165f), new(0.35f, 1.0f, 0.495f, 0.135f, 1.2f), new(0.47f, 0.92f, 0.55f, 0.105f),
            new(0.54f, 0.81f, 0.63f, 0.06f)
        ],
        Neck =
        [
            new(0.35f, 0.79f, 0.17f, 0.18f, 0.10f), new(0.48f, 0.92f, 0.145f, 0.155f, 0.090f), new(0.59f, 1.06f, 0.115f, 0.125f, 0.075f),
            new(0.68f, 1.19f, 0.082f, 0.09f, 0.060f), new(0.73f, 1.26f, 0.045f, 0.055f, 0.045f)
        ]
    };

    private static Form Oryx(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.78f, 0.72f, 0.65f) : who == 3 ? Tint.Rgb(0.78f, 0.63f, 0.47f) : Tint.Rgb(0.72f, 0.64f, 0.56f), white = Tint.Rgb(0.95f, 0.92f, 0.86f), black = Tint.Rgb(0.12f, 0.10f, 0.095f);
        uint mark = who == 3 ? Tint.Rgb(0.35f, 0.26f, 0.20f) : black;
        Form f = Antelope with
        {
            HeadLong = 0.35f, HeadDown = 0.85f, HeadSeams = [0.55f, 1.62f],
            Trunk = [.. Antelope.Trunk.Select(s => s with { Half = s.Half * 1.06f, Bottom = s.Bottom - 0.015f })],
            Neck = [.. Antelope.Neck.Select((r, i) => i is 0 or 4 ? r : r with { Half = r.Half * 1.2f, Down = r.Down * 1.06f, Up = r.Up * 1.06f })],
            TrunkSeams = [1.72f, 2.12f],
            Tail =
            [
                new(-0.51f, 0.87f, 0.02f, 0.02f, 0.022f), new(-0.555f, 0.79f, 0.018f, 0.018f, 0.020f), new(-0.575f, 0.66f, 0.026f, 0.026f, 0.026f),
                new(-0.575f, 0.48f, 0.038f, 0.038f, 0.036f), new(-0.565f, 0.33f, 0.012f, 0.012f, 0.012f)
            ],
            Fore = Deer.Fore with { Outer = 0.10f, Inner = 0.085f, Muscle = 1.02f, Bone = 1.05f }, Hind = Deer.Hind with { Outer = 0.105f, Inner = 0.085f, Bone = 1.05f },
            Walk = 1.35f, Run = 3.6f, LieDrop = 0.48f, RunLift = 0.17f, Toe = new(0.070f, 0.062f, 0.050f),
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.88f), Belly = white, Neck = Tint.Scale(side, 0.95f), Throat = Tint.Scale(side, 0.95f), Crown = white, Cheek = white, Muzzle = white, Chin = white, Upper = side, Lower = white,
                Sock = 1.55f, Tail = black, Rump = Tint.Mix(side, white, 0.2f), Ear = white, EarIn = white, Nose = Tint.Rgb(0.32f, 0.27f, 0.25f),
                More = (p, c) => p.Kind switch
                {
                    // Black along the flank and down the throat, on the brow, down through the eye, and above the knees.
                    Kind.Trunk => p.Phi is > 1.72f and < 2.12f && p.S > 0.10f ? mark : p.S < 0.16f && p.Phi < 0.55f ? Tint.Mix(mark, c, Ease((p.Phi - 0.35f) / 0.2f)) : c,
                    Kind.Neck => p.Phi > 2.85f ? mark : p.Phi < 0.2f ? Tint.Scale(side, 0.45f) : c,
                    Kind.Head => p.S > 0.985f ? c : p.S is > 0.36f and < 0.80f && p.Phi < 0.56f ? mark : p.S is > 0.12f and < 0.62f && p.Phi is > 0.95f and < 1.63f ? mark : c,
                    Kind.Fore => p.At is > 0.95f and < 1.7f || p.At is > 2.0f and < 2.7f && p.Out is > -0.5f and < 0.5f && p.Phi < 1.2f ? mark : c,
                    Kind.Hind => p.At is > 0.75f and < 1.45f ? Tint.Mix(mark, c, Ease((MathF.Abs(p.At - 1.1f) - 0.25f) / 0.1f)) : c,
                    _ => c
                }
            },
            Dress = b =>
            {
                b.Eyes(0.33f, 1.10f, 0.0160f, who == 3 ? 0 : Tint.Rgb(0.18f, 0.15f, 0.14f));
                b.Ears(0.07f, 1.05f, 0.155f, new(0.95f, 0.42f, -0.18f), new(0.3f, 0.05f, 1), LeafEar, black);
                b.Snout(new(0.95f, 1.12f, 0.011f, 0.006f), [new(0.72f, 1.95f), new(0.82f, 1.95f), new(0.92f, 1.95f), new(0.99f, 2.1f)], 0.002f);
                float k = who == 3 ? 0.25f : who == 1 ? 0.95f : 1;
                b.Horns(0.15f, 0.32f, [new(0, -0.02f, 0.005f), new(0.03f * k, 0.26f * k, -0.15f * k), new(0.065f * k, 0.51f * k, -0.33f * k), new(0.10f * k, 0.72f * k, -0.52f * k)],
                        [0.021f, 0.018f, 0.012f, 0.0015f], _ => Tint.Rgb(0.20f, 0.17f, 0.15f), who == 3 ? 3 : 10, who == 3 ? 0 : 0.06f, 6);
                b.Crest(b.Neck, 1.4f, b.Neck.Last - 0.8f, 9, _ => b.Size * 0.03f, 0.012f, _ => Tint.Scale(side, 0.45f), 0.3f);
            }
        };
        return who == 3 ? Young(f, 0.72f) : f with { Size = who == 1 ? 1.20f : 1.12f };
    }

    private static Form Gazelle(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.84f, 0.62f, 0.40f) : Tint.Rgb(0.79f, 0.54f, 0.32f), white = Tint.Rgb(0.97f, 0.95f, 0.91f), black = Tint.Rgb(0.13f, 0.11f, 0.10f);
        Form f = Deer with
        {
            Trunk = [.. RoeDeer(0).Trunk.Select(s => s with { Top = s.Top * 0.985f })],
            Neck = [.. RoeDeer(0).Neck],
            Head = [.. RoeDeer(0).Head.Select(c => c with { Half = c.Half * 0.94f })], HeadLong = 0.305f, HeadDown = 0.62f, TrunkSeams = [1.50f, 1.86f], HeadSeams = [0.60f, 1.30f, 1.62f],
            Fore = Deer.Fore with { Muscle = 0.82f, Bone = 0.80f, Inner = 0.066f, Outer = 0.074f, Upper = new(0.26f, 0.60f), Middle = new(0.30f, 0.35f) },
            Hind = Deer.Hind with { Root = new(-0.33f, 0.88f), Upper = new(-0.25f, 0.64f), Middle = new(-0.47f, 0.41f), Muscle = 0.92f, Bone = 0.80f },
            Tail =
            [
                new(-0.50f, 0.92f, 0.014f, 0.014f, 0.018f), new(-0.55f, 0.85f, 0.016f, 0.016f, 0.022f), new(-0.565f, 0.73f, 0.016f, 0.016f, 0.022f), new(-0.56f, 0.65f, 0.006f, 0.006f, 0.01f)
            ],
            Walk = 0.80f, Run = 3.0f, RunLift = 0.26f, Airy = true, LieDrop = 0.57f, Hair = 1.4f, Toe = new(0.066f, 0.050f, 0.045f), TailSwing = 2, TailRun = 0.8f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.85f), Belly = white, Neck = side, Throat = white, Crown = Tint.Rgb(0.60f, 0.36f, 0.22f), Cheek = white, Muzzle = white, Chin = white, Rump = white, Tail = black,
                Upper = side, Lower = Tint.Mix(side, white, 0.3f), Inner = white, EarIn = white, Ear = Tint.Mix(side, white, 0.3f), Nose = black,
                More = (p, c) => p.Kind switch
                {
                    // The black band over a white belly, with a lighter one above it.
                    Kind.Trunk => p.Phi > 1.86f ? white : p.Phi > 1.50f && p.S > 0.10f ? Tint.Mix(who == 3 ? Tint.Scale(side, 0.5f) : black, side, Ease((0.22f - p.S) / 0.1f)) : p.Phi is > 1.15f and < 1.50f ? Tint.Mix(c, white, 0.35f) : c,
                    Kind.Head => p.S > 0.985f ? c : p.Phi is > 1.30f and < 1.62f && p.S is > 0.36f and < 0.90f ? black : p.Phi < 0.60f && p.S < 0.9f ? Tint.Rgb(0.60f, 0.36f, 0.22f) : c,
                    _ => c
                }
            },
            Dress = b =>
            {
                b.Eyes(0.37f, 1.05f, 0.0135f, white);
                b.Ears(0.08f, 0.88f, 0.125f, new(0.72f, 0.82f, -0.25f), new(0.45f, 0.05f, 1), [0.12f, 0.20f, 0.21f, 0.15f, 0.03f]);
                b.Snout(new(0.96f, 1.1f, 0.0065f, 0.0038f), [new(0.76f, 1.95f), new(0.85f, 1.95f), new(0.94f, 1.95f), new(1.0f, 2.1f)], 0.0014f);
                if (who == 3) return;
                float k = who == 1 ? 1 : 0.42f;
                b.Horns(0.19f, 0.34f, [new(0, -0.02f, 0), new(0.02f * k, 0.13f * k, -0.05f * k), new(0.06f * k, 0.28f * k, -0.14f * k), new(0.075f * k, 0.42f * k, -0.19f * k), new(0.055f * k, 0.54f * k, -0.16f * k)],
                        [0.023f * MathF.Sqrt(k), 0.022f * MathF.Sqrt(k), 0.018f * MathF.Sqrt(k), 0.012f * MathF.Sqrt(k), 0.002f], _ => Tint.Rgb(0.22f, 0.18f, 0.16f), who == 1 ? 11 : 4, who == 1 ? 0.10f : 0, 6);
            }
        };
        return who == 3 ? Young(f, 0.42f) : f with { Size = who == 1 ? 0.68f : 0.62f };
    }

    private static Form Wildebeest(int who)
    {
        uint side = who switch { 1 => Tint.Rgb(0.44f, 0.41f, 0.40f), 2 => Tint.Rgb(0.50f, 0.44f, 0.39f), 3 => Tint.Rgb(0.76f, 0.60f, 0.42f), _ => Tint.Rgb(0.47f, 0.43f, 0.40f) }, black = Tint.Rgb(0.12f, 0.11f, 0.11f);
        uint face = who == 3 ? Tint.Rgb(0.28f, 0.22f, 0.18f) : black;
        Form f = Antelope with
        {
            Trunk =
            [
                new(-0.50f, 0.77f, 0.62f, 0.065f), new(-0.44f, 0.84f, 0.56f, 0.115f), new(-0.32f, 0.875f, 0.525f, 0.145f), new(-0.13f, 0.895f, 0.50f, 0.165f),
                new(0.07f, 0.935f, 0.46f, 0.175f), new(0.22f, 0.985f, 0.445f, 0.165f, 1.15f), new(0.34f, 1.0f, 0.46f, 0.140f, 1.3f), new(0.47f, 0.92f, 0.52f, 0.11f),
                new(0.55f, 0.80f, 0.60f, 0.065f)
            ],
            Neck =
            [
                new(0.35f, 0.77f, 0.19f, 0.20f, 0.105f), new(0.49f, 0.845f, 0.165f, 0.18f, 0.095f), new(0.62f, 0.925f, 0.135f, 0.15f, 0.082f),
                new(0.73f, 1.00f, 0.095f, 0.11f, 0.068f), new(0.79f, 1.035f, 0.05f, 0.06f, 0.05f)
            ],
            Head =
            [
                new(-0.04f, 0.13f, -0.15f, 0.13f), new(0.10f, 0.165f, -0.18f, 0.155f), new(0.24f, 0.165f, -0.195f, 0.155f), new(0.38f, 0.145f, -0.185f, 0.130f),
                new(0.54f, 0.130f, -0.165f, 0.108f), new(0.70f, 0.125f, -0.150f, 0.105f), new(0.84f, 0.115f, -0.145f, 0.118f), new(0.94f, 0.085f, -0.130f, 0.120f),
                new(1.0f, 0.05f, -0.09f, 0.095f)
            ],
            HeadLong = 0.44f, HeadDown = 0.95f, NoseEnd = 0.3f,
            Tail =
            [
                new(-0.49f, 0.78f, 0.022f, 0.022f, 0.022f), new(-0.54f, 0.71f, 0.026f, 0.026f, 0.026f), new(-0.555f, 0.56f, 0.040f, 0.040f, 0.038f), new(-0.55f, 0.38f, 0.042f, 0.042f, 0.040f), new(-0.54f, 0.23f, 0.014f, 0.014f, 0.014f)
            ],
            Fore = Deer.Fore with { Outer = 0.10f, Inner = 0.085f, Muscle = 1.05f, Bone = 1.02f }, Hind = Deer.Hind with { Root = new(-0.33f, 0.74f), Upper = new(-0.255f, 0.545f), Middle = new(-0.45f, 0.355f), Outer = 0.10f, Muscle = 0.95f },
            Walk = 1.45f, Run = 3.7f, LieDrop = 0.44f, RunBow = -0.10f, RunHead = 0.15f, FeedHead = 0.35f, Toe = new(0.068f, 0.060f, 0.048f), TailRun = 0.7f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.82f), Belly = Tint.Scale(side, 0.80f), Neck = side, Throat = Tint.Scale(side, 0.8f), Crown = face, Cheek = Tint.Mix(face, side, 0.35f), Muzzle = face, Chin = face, Nose = Tint.Rgb(0.16f, 0.14f, 0.14f),
                Upper = Tint.Mix(side, Tint.Rgb(0.60f, 0.46f, 0.34f), 0.25f), Lower = Tint.Rgb(0.56f, 0.42f, 0.31f), Rump = side, Tail = face, Ear = side,
                More = (p, c) =>
                {
                    // Dark bands hang down the neck and the shoulder.
                    if (who == 3 || p.Kind is not (Kind.Neck or Kind.Trunk)) return c;
                    float z = p.P.Z / 1.3f + 0.10f * MathF.Sin(p.Phi * 2), band = MathF.Sin(z * 58);
                    float share = Ease((z + 0.02f) / 0.2f) * Ease((2.3f - p.Phi) / 0.5f);
                    return Tint.Mix(c, black, 0.55f * share * Ease(band * 1.4f - 0.1f));
                }
            },
            Dress = b =>
            {
                b.Eyes(0.29f, 1.12f, 0.0170f, Tint.Mix(face, side, 0.3f));
                b.Ears(0.05f, 1.25f, 0.155f, new(0.95f, 0.02f, -0.20f), new(0.25f, 0.4f, 1), LeafEar);
                b.Snout(new(0.94f, 1.0f, 0.015f, 0.008f), [new(0.72f, 1.95f), new(0.82f, 1.95f), new(0.92f, 2.0f), new(0.99f, 2.2f)], 0.0025f);
                if (who == 3)
                {
                    b.Horns(0.07f, 0.45f, [new(0, -0.02f, 0), new(0.02f, 0.04f, 0)], [0.020f, 0.008f], _ => Tint.Rgb(0.25f, 0.21f, 0.18f), 2, 0, 5);
                    return;
                }
                float k = who == 1 ? 1 : 0.85f;
                b.Horns(0.06f, 0.42f, [new(-0.03f, -0.015f, 0), new(0.06f * k, 0.0f, 0.005f), new(0.15f * k, -0.03f, 0.015f), new(0.215f * k, 0.02f, 0.03f), new(0.215f * k, 0.11f * k, 0.03f), new(0.165f * k, 0.165f * k, 0.02f)],
                        [0.040f * k, 0.038f * k, 0.030f * k, 0.023f * k, 0.015f * k, 0.003f], t => Tint.Mix(Tint.Rgb(0.36f, 0.31f, 0.27f), Tint.Rgb(0.13f, 0.12f, 0.12f), Ease((t - 0.3f) / 0.5f)), 10, 0, 7);
                b.Mane(b.Neck, new(1.2f, 5.0f), new(2.85f, 3.12f), 9, 2, 0.17f, 0.05f, new(0.35f, 0.05f, 1), (_, _) => black, 0.15f);
                b.Crest(b.Neck, 0.9f, 4.9f, 14, t => b.Size * 0.075f * MathF.Min(1, 0.35f + 3 * t), 0.02f, _ => black, 0.45f, lean: 0.9f);
                b.Mane(b.Neck, new(1.3f, 4.9f), new(0.16f, 0.16f), 7, 1, 0.13f, 0.045f, new(0.6f, 0.35f, 0.5f), (_, _) => black, 0.6f);
            }
        };
        return who == 3 ? Young(f, 0.85f) : f with { Size = who == 1 ? 1.38f : 1.25f };
    }
}
