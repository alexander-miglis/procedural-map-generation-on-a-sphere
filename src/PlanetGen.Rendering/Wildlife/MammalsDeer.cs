using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Deer, from the roe to the moose.</summary>
internal static partial class Mammals
{
    // The legs of whatever runs on hooves: all sinew from the knee down.
    private static readonly Shank[] HoofFore =
    [
        new(0, 0.075f, 0.080f, 0.020f), new(0.5f, 0.080f, 0.085f, 0.050f), new(1, 0.052f, 0.066f, 0.042f), new(1.3f, 0.040f, 0.044f, 0.036f),
        new(1.65f, 0.029f, 0.029f, 0.027f), new(1.92f, 0.028f, 0.026f, 0.027f), new(2.05f, 0.028f, 0.026f, 0.027f), new(2.25f, 0.019f, 0.022f, 0.018f),
        new(2.7f, 0.017f, 0.021f, 0.015f), new(3, 0.022f, 0.028f, 0.020f), new(3.4f, 0.018f, 0.021f, 0.018f), new(3.72f, 0.024f, 0.024f, 0.024f)
    ];

    private static readonly Shank[] HoofHind =
    [
        new(0, 0.10f, 0.12f, 0.030f), new(0.5f, 0.130f, 0.175f, 0.070f), new(1, 0.086f, 0.150f, 0.060f), new(1.3f, 0.056f, 0.095f, 0.046f),
        new(1.65f, 0.030f, 0.040f, 0.026f), new(1.93f, 0.027f, 0.034f, 0.024f), new(2.06f, 0.026f, 0.033f, 0.025f), new(2.3f, 0.021f, 0.025f, 0.019f),
        new(2.7f, 0.018f, 0.021f, 0.016f), new(3, 0.022f, 0.028f, 0.020f), new(3.4f, 0.018f, 0.021f, 0.018f), new(3.72f, 0.024f, 0.024f, 0.024f)
    ];

    private static readonly Cut[] DeerHead =
    [
        new(-0.04f, 0.14f, -0.16f, 0.13f), new(0.10f, 0.185f, -0.20f, 0.165f), new(0.25f, 0.195f, -0.215f, 0.175f), new(0.38f, 0.175f, -0.21f, 0.160f),
        new(0.52f, 0.130f, -0.185f, 0.125f), new(0.66f, 0.095f, -0.155f, 0.100f), new(0.80f, 0.080f, -0.130f, 0.090f), new(0.92f, 0.075f, -0.115f, 0.088f),
        new(1.0f, 0.055f, -0.085f, 0.070f)
    ];

    private static readonly float[] LeafEar = [0.13f, 0.23f, 0.25f, 0.17f, 0.03f];

    private static Form Deer => new()
    {
        Size = 1.25f,
        Trunk =
        [
            new(-0.50f, 0.90f, 0.70f, 0.07f), new(-0.44f, 0.965f, 0.62f, 0.12f), new(-0.32f, 0.985f, 0.58f, 0.145f), new(-0.14f, 0.965f, 0.585f, 0.145f),
            new(0.06f, 0.955f, 0.55f, 0.158f), new(0.22f, 0.985f, 0.53f, 0.150f), new(0.34f, 1.0f, 0.53f, 0.125f, 1.2f), new(0.46f, 0.93f, 0.57f, 0.10f),
            new(0.53f, 0.82f, 0.64f, 0.06f)
        ],
        Neck =
        [
            new(0.34f, 0.80f, 0.17f, 0.17f, 0.095f), new(0.48f, 0.95f, 0.145f, 0.15f, 0.085f), new(0.58f, 1.12f, 0.11f, 0.115f, 0.070f),
            new(0.67f, 1.27f, 0.080f, 0.09f, 0.058f), new(0.72f, 1.35f, 0.042f, 0.055f, 0.042f)
        ],
        Head = DeerHead, HeadLong = 0.34f, HeadDown = 0.62f,
        Tail = [new(-0.49f, 0.89f, 0.018f, 0.018f, 0.026f), new(-0.53f, 0.84f, 0.018f, 0.018f, 0.030f), new(-0.545f, 0.76f, 0.010f, 0.010f, 0.016f)],
        Fore = new(new(0.30f, 0.82f), new(0.26f, 0.575f), new(0.30f, 0.33f), new(0.29f, 0.095f), new(0.335f, 0), 0.075f, 0.085f, HoofFore),
        Hind = new(new(-0.33f, 0.84f), new(-0.25f, 0.60f), new(-0.46f, 0.385f), new(-0.425f, 0.10f), new(-0.375f, 0), 0.075f, 0.090f, HoofHind),
        Walk = 1.4f, Run = 3.6f, Dewclaws = true, LieDrop = 0.53f, LieBow = -0.05f, RunBow = -0.12f, RunHead = -0.05f
    };

    /// <summary>Brown at the root, worn pale at the tips.</summary>
    private static uint AntlerTint(float t) => Tint.Mix(Tint.Rgb(0.38f, 0.28f, 0.19f), Tint.Rgb(0.80f, 0.72f, 0.58f), Ease((t - 0.45f) / 0.5f));

    /// <summary>A pair of antlers: a beam, and tines that grow out of it.</summary>
    /// <param name="tines">Three places each: on the beam, half way, and the point.</param>
    private static void Antlers(Builder b, float a, float phi, Vector3[] beam, float thick, params Vector3[][] tines)
    {
        float[] radius = [.. beam.Select((_, i) => thick * (1.25f - 0.95f * i / (beam.Length - 1f)))];
        b.Horns(a, phi, beam, radius, AntlerTint, 2 * beam.Length - 2, 0, 6);
        if (b.Lod == 2) return;
        foreach (Vector3[] tine in tines) b.Horns(a, phi, tine, [thick * 0.62f, thick * 0.46f, thick * 0.08f], s => AntlerTint(0.4f + 0.6f * s), 2, 0, 5);
    }

    private static Form RedDeer(int who)
    {
        uint red = who switch { 1 => Tint.Rgb(0.62f, 0.42f, 0.27f), 2 => Tint.Rgb(0.60f, 0.46f, 0.34f), 3 => Tint.Rgb(0.66f, 0.45f, 0.30f), _ => Tint.Rgb(0.66f, 0.43f, 0.27f) };
        bool stag = who == 1;
        Form f = Deer with
        {
            Coat = new Coat
            {
                Side = red, Back = Tint.Scale(red, 0.74f), Belly = Tint.Rgb(0.88f, 0.80f, 0.68f), Neck = stag ? Tint.Rgb(0.46f, 0.32f, 0.22f) : Tint.Scale(red, 0.95f),
                Throat = stag ? Tint.Rgb(0.34f, 0.24f, 0.17f) : 0, Cheek = Tint.Rgb(0.60f, 0.47f, 0.35f), Crown = Tint.Rgb(0.50f, 0.34f, 0.22f),
                Muzzle = Tint.Rgb(0.46f, 0.36f, 0.29f), Chin = Tint.Rgb(0.88f, 0.83f, 0.75f), Rump = Tint.Rgb(0.90f, 0.80f, 0.62f), Tail = Tint.Rgb(0.78f, 0.60f, 0.40f),
                Lower = Tint.Rgb(0.48f, 0.35f, 0.26f)
            },
            Dress = b =>
            {
                b.Eyes(0.34f, 1.10f, 0.0165f, Tint.Rgb(0.68f, 0.56f, 0.44f));
                b.Ears(0.09f, 0.98f, 0.17f, new(0.9f, 0.62f, -0.22f), new(0.35f, 0.05f, 1), LeafEar);
                b.Snout(new(0.95f, 1.15f, 0.011f, 0.006f), [new(0.70f, 1.95f), new(0.80f, 1.95f), new(0.90f, 1.95f), new(0.99f, 2.1f)], 0.0022f);
                if (who == 3) b.Spots(Tint.Rgb(0.93f, 0.88f, 0.78f), 0.014f, new(0.12f, 0.80f), [0.45f, 0.85f, 1.25f], 8);
                if (!stag) return;
                Antlers(b, 0.17f, 0.42f,
                        [new(-0.01f, -0.02f, 0), new(0.05f, 0.10f, -0.06f), new(0.14f, 0.24f, -0.13f), new(0.21f, 0.39f, -0.14f), new(0.21f, 0.53f, -0.07f), new(0.17f, 0.63f, 0.01f)], 0.019f,
                        [new(0.01f, 0.03f, -0.01f), new(0.04f, 0.04f, 0.11f), new(0.05f, 0.14f, 0.20f)],
                        [new(0.05f, 0.10f, -0.06f), new(0.10f, 0.12f, 0.05f), new(0.13f, 0.21f, 0.12f)],
                        [new(0.15f, 0.27f, -0.13f), new(0.22f, 0.29f, 0f), new(0.24f, 0.39f, 0.06f)],
                        [new(0.21f, 0.46f, -0.11f), new(0.27f, 0.54f, -0.14f), new(0.29f, 0.64f, -0.12f)],
                        [new(0.20f, 0.55f, -0.06f), new(0.20f, 0.62f, -0.12f), new(0.19f, 0.72f, -0.14f)]);
                b.Mane(b.Neck, new(1.6f, 4.2f), new(1.5f, 3.0f), 6, 3, 0.13f, 0.045f, new(0.9f, 0.25f, 0.5f), (u, v) => Tint.Mix(b.Coat.Neck, b.Coat.Throat, u));
            }
        };
        if (stag) f = f with { Neck = [.. f.Neck.Select((r, i) => i is 0 or 4 ? r : r with { Down = r.Down * 1.18f, Up = r.Up * 1.08f, Half = r.Half * 1.2f })], NeckShag = 0.06f };
        return who == 3 ? Young(f, 0.72f) : f with { Size = stag ? 1.25f : who == 0 ? 1.08f : 1.12f };
    }

    private static Form RoeDeer(int who)
    {
        uint fox = who switch { 2 => Tint.Rgb(0.56f, 0.49f, 0.42f), 1 => Tint.Rgb(0.74f, 0.46f, 0.26f), _ => Tint.Rgb(0.72f, 0.49f, 0.31f) };
        Form f = Deer with
        {
            Trunk =
            [
                new(-0.51f, 0.94f, 0.74f, 0.07f), new(-0.45f, 1.01f, 0.66f, 0.115f), new(-0.33f, 1.045f, 0.62f, 0.14f), new(-0.14f, 1.03f, 0.615f, 0.14f),
                new(0.06f, 1.0f, 0.58f, 0.15f), new(0.22f, 0.99f, 0.565f, 0.14f), new(0.34f, 0.98f, 0.57f, 0.115f, 1.2f), new(0.45f, 0.91f, 0.61f, 0.09f),
                new(0.51f, 0.82f, 0.67f, 0.05f)
            ],
            Neck =
            [
                new(0.34f, 0.82f, 0.145f, 0.15f, 0.085f), new(0.46f, 0.97f, 0.11f, 0.115f, 0.070f), new(0.55f, 1.14f, 0.085f, 0.09f, 0.058f),
                new(0.61f, 1.28f, 0.066f, 0.075f, 0.050f), new(0.655f, 1.35f, 0.036f, 0.045f, 0.036f)
            ],
            Head =
            [
                new(-0.04f, 0.15f, -0.17f, 0.14f), new(0.10f, 0.21f, -0.22f, 0.185f), new(0.25f, 0.225f, -0.235f, 0.20f), new(0.40f, 0.195f, -0.225f, 0.18f),
                new(0.55f, 0.135f, -0.195f, 0.13f), new(0.70f, 0.10f, -0.165f, 0.105f), new(0.84f, 0.09f, -0.145f, 0.098f), new(0.94f, 0.085f, -0.125f, 0.093f),
                new(1.0f, 0.06f, -0.09f, 0.072f)
            ],
            HeadLong = 0.315f, HeadDown = 0.52f, Tail = [],
            Fore = Deer.Fore with { Muscle = 0.88f, Bone = 0.86f, Inner = 0.068f, Outer = 0.076f },
            Hind = Deer.Hind with { Root = new(-0.33f, 0.88f), Upper = new(-0.25f, 0.63f), Middle = new(-0.47f, 0.40f), Muscle = 0.95f, Bone = 0.86f },
            Walk = 0.90f, Run = 2.3f, RunLift = 0.26f, LieDrop = 0.565f, Hair = 1.3f, Toe = new(0.066f, 0.052f, 0.045f),
            Coat = new Coat
            {
                Side = fox, Back = Tint.Scale(fox, 0.82f), Belly = Tint.Rgb(0.90f, 0.80f, 0.66f), Cheek = Tint.Mix(fox, Tint.Rgb(0.62f, 0.56f, 0.50f), 0.5f),
                Crown = Tint.Scale(fox, 0.72f), Muzzle = Tint.Rgb(0.50f, 0.42f, 0.36f), Chin = Tint.Rgb(0.96f, 0.94f, 0.90f), Rump = Tint.Rgb(0.97f, 0.94f, 0.87f),
                Throat = Tint.Mix(fox, Tint.Rgb(0.9f, 0.82f, 0.7f), 0.35f), Lower = Tint.Scale(fox, 0.85f), Nose = Tint.Rgb(0.09f, 0.08f, 0.08f),
                More = (p, c) => p.Kind == Kind.Head && p.S is > 0.90f and < 0.986f && p.Phi < 1.7f ? Tint.Rgb(0.22f, 0.18f, 0.16f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.37f, 1.05f, 0.0135f, Tint.Rgb(0.60f, 0.48f, 0.37f));
                b.Ears(0.10f, 0.85f, 0.135f, new(0.72f, 0.85f, -0.18f), new(0.45f, 0.05f, 1), [0.14f, 0.24f, 0.26f, 0.18f, 0.03f], Tint.Rgb(0.20f, 0.16f, 0.14f));
                b.Snout(new(0.96f, 1.1f, 0.0075f, 0.0042f), [new(0.74f, 1.95f), new(0.84f, 1.95f), new(0.93f, 1.95f), new(1.0f, 2.1f)], 0.0016f);
                if (who == 3) b.Spots(Tint.Rgb(0.95f, 0.90f, 0.82f), 0.018f, new(0.12f, 0.82f), [0.45f, 0.85f, 1.25f], 8);
                if (who == 1)
                    Antlers(b, 0.20f, 0.36f, [new(0, -0.02f, 0), new(0.02f, 0.10f, -0.03f), new(0.045f, 0.20f, -0.02f), new(0.055f, 0.33f, -0.05f)], 0.020f,
                            [new(0.03f, 0.14f, -0.03f), new(0.035f, 0.20f, 0.05f), new(0.03f, 0.26f, 0.07f)],
                            [new(0.045f, 0.22f, -0.02f), new(0.06f, 0.27f, -0.10f), new(0.07f, 0.31f, -0.13f)]);
            }
        };
        return who == 3 ? Young(f, 0.44f) : f with { Size = who == 1 ? 0.72f : 0.68f };
    }

    private static Form FallowDeer(int who)
    {
        bool dark = who == 2;
        uint side = dark ? Tint.Rgb(0.36f, 0.29f, 0.24f) : Tint.Rgb(0.74f, 0.50f, 0.30f), white = Tint.Rgb(0.96f, 0.93f, 0.86f), black = Tint.Rgb(0.13f, 0.11f, 0.10f);
        Form f = Deer with
        {
            HeadLong = 0.33f,
            Tail = [new(-0.49f, 0.90f, 0.020f, 0.020f, 0.028f), new(-0.535f, 0.83f, 0.022f, 0.022f, 0.036f), new(-0.55f, 0.71f, 0.018f, 0.018f, 0.030f), new(-0.55f, 0.62f, 0.008f, 0.008f, 0.014f)],
            Walk = 1.12f, Run = 2.9f, Hair = 1.2f, Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.66f), Belly = dark ? Tint.Rgb(0.46f, 0.39f, 0.33f) : white, Cheek = Tint.Mix(side, Tint.Rgb(0.66f, 0.58f, 0.50f), 0.45f),
                Rump = dark ? side : white, Tail = black, Lower = Tint.Mix(side, Tint.Rgb(0.80f, 0.70f, 0.56f), 0.4f), Chin = dark ? 0 : white,
                Throat = dark ? 0 : Tint.Mix(side, white, 0.6f)
            },
            Dress = b =>
            {
                b.Eyes(0.34f, 1.10f, 0.0150f, Tint.Rgb(0.74f, 0.62f, 0.48f));
                b.Ears(0.09f, 0.98f, 0.145f, new(0.92f, 0.58f, -0.22f), new(0.35f, 0.05f, 1), LeafEar);
                b.Snout(new(0.95f, 1.15f, 0.009f, 0.005f), [new(0.70f, 1.95f), new(0.80f, 1.95f), new(0.90f, 1.95f), new(0.99f, 2.1f)], 0.0018f);
                if (!dark) b.Spots(white, 0.016f, new(0.10f, 0.84f), [0.45f, 0.78f, 1.12f, 1.45f], 7);
                if (who != 1) return;
                Vector3[] beam = [new(-0.01f, -0.02f, 0), new(0.07f, 0.10f, -0.09f), new(0.18f, 0.24f, -0.16f), new(0.25f, 0.36f, -0.14f)];
                Antlers(b, 0.17f, 0.42f, beam, 0.020f,
                        [new(0.01f, 0.03f, -0.01f), new(0.04f, 0.05f, 0.11f), new(0.05f, 0.15f, 0.18f)],
                        [new(0.18f, 0.23f, -0.16f), new(0.24f, 0.24f, -0.03f), new(0.26f, 0.33f, 0.04f)]);
                // The blade, broad from front to back, and its fingers.
                b.Horns(0.17f, 0.42f, [new(0.22f, 0.31f, -0.16f), new(0.27f, 0.42f, -0.15f), new(0.29f, 0.55f, -0.17f), new(0.27f, 0.66f, -0.17f), new(0.25f, 0.71f, -0.15f)],
                        [0.005f, 0.015f, 0.018f, 0.016f, 0.005f], AntlerTint, 5, 0, 7, 4.8f, aside: new(0, 0, 1));
                if (b.Lod == 0)
                    for (int i = 0; i < 5; i++)
                    {
                        float t = i / 4f;
                        Vector3 root = new(0.285f - 0.02f * t, 0.42f + 0.24f * t, -0.21f - 0.02f * MathF.Sin(t * 3)), way = new(0.01f, 0.03f + 0.05f * t, -0.09f + 0.05f * t);
                        b.Horns(0.17f, 0.42f, [root, root + way * 0.6f, root + way], [0.014f, 0.010f, 0.002f], _ => AntlerTint(0.85f), 2, 0, 4);
                    }
            }
        };
        return who == 3 ? Young(f, 0.55f) : f with { Size = who == 1 ? 0.93f : 0.82f };
    }

    private static Form Reindeer(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.70f, 0.64f, 0.57f) : Tint.Rgb(0.56f, 0.47f, 0.39f), white = Tint.Rgb(0.92f, 0.89f, 0.83f);
        Form f = Deer with
        {
            Trunk =
            [
                new(-0.58f, 0.86f, 0.66f, 0.08f), new(-0.52f, 0.94f, 0.57f, 0.135f), new(-0.38f, 0.975f, 0.52f, 0.165f), new(-0.16f, 0.965f, 0.50f, 0.175f),
                new(0.06f, 0.96f, 0.465f, 0.185f), new(0.24f, 0.985f, 0.45f, 0.17f), new(0.38f, 1.0f, 0.46f, 0.14f, 1.2f), new(0.50f, 0.93f, 0.51f, 0.11f),
                new(0.58f, 0.82f, 0.60f, 0.06f)
            ],
            Neck =
            [
                new(0.38f, 0.78f, 0.17f, 0.20f, 0.11f), new(0.54f, 0.87f, 0.135f, 0.20f, 0.105f), new(0.68f, 0.97f, 0.105f, 0.18f, 0.090f),
                new(0.79f, 1.06f, 0.080f, 0.12f, 0.072f), new(0.85f, 1.10f, 0.045f, 0.06f, 0.045f)
            ],
            Head =
            [
                new(-0.04f, 0.14f, -0.16f, 0.14f), new(0.10f, 0.18f, -0.20f, 0.17f), new(0.25f, 0.185f, -0.215f, 0.175f), new(0.40f, 0.16f, -0.205f, 0.155f),
                new(0.55f, 0.13f, -0.185f, 0.125f), new(0.70f, 0.115f, -0.165f, 0.115f), new(0.84f, 0.11f, -0.155f, 0.118f), new(0.94f, 0.095f, -0.14f, 0.112f),
                new(1.0f, 0.06f, -0.09f, 0.085f)
            ],
            HeadLong = 0.37f, HeadDown = 0.60f, NoseEnd = 0.35f,
            Fore = new(new(0.32f, 0.78f), new(0.28f, 0.50f), new(0.32f, 0.285f), new(0.31f, 0.085f), new(0.365f, 0), 0.085f, 0.10f, HoofFore) { Bone = 1.18f, Muscle = 1.05f },
            Hind = new(new(-0.40f, 0.80f), new(-0.31f, 0.54f), new(-0.52f, 0.345f), new(-0.485f, 0.09f), new(-0.42f, 0), 0.085f, 0.105f, HoofHind) { Bone = 1.18f, Muscle = 1.05f },
            Tail = [new(-0.57f, 0.86f, 0.02f, 0.02f, 0.03f), new(-0.61f, 0.79f, 0.022f, 0.022f, 0.036f), new(-0.62f, 0.70f, 0.012f, 0.012f, 0.02f)],
            Toe = new(0.085f, 0.095f, 0.050f), Walk = 1.20f, Run = 2.7f, RunLift = 0.16f, LieDrop = 0.45f, Pace = Pace.Gallop, RunBow = -0.08f, Shag = 0.03f, NeckShag = 0.06f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.86f, Swim = 1.2f, SwimBow = 0.25f, SwimHead = 0.30f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.80f), Belly = Tint.Mix(side, white, 0.55f), Neck = who == 3 ? side : white, Throat = white, Cheek = Tint.Scale(side, 0.80f), Crown = Tint.Scale(side, 0.66f),
                Muzzle = Tint.Rgb(0.42f, 0.36f, 0.32f), Nose = Tint.Rgb(0.34f, 0.28f, 0.26f), Rump = white, Tail = white, Lower = Tint.Rgb(0.36f, 0.29f, 0.24f),
                More = (p, c) => p.Kind is Kind.Fore or Kind.Hind && p.At is > 2.85f and < 3.4f ? white
                    : p.Kind == Kind.Trunk && p.Phi is > 1.45f and < 1.75f ? Tint.Scale(side, 0.70f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.36f, 1.08f, 0.0150f, Tint.Rgb(0.50f, 0.42f, 0.35f));
                b.Ears(0.09f, 1.0f, 0.115f, new(0.95f, 0.45f, -0.25f), new(0.3f, 0.05f, 1), LeafEar);
                b.Snout(new(0.95f, 1.1f, 0.010f, 0.006f), [new(0.72f, 1.95f), new(0.82f, 1.95f), new(0.92f, 1.95f), new(1.0f, 2.1f)], 0.002f);
                if (who != 3)
                {
                    // A long bow back, up and ahead; the cow's is half as big.
                    float k = who == 1 ? 1 : 0.55f;
                    Vector3 V(float x, float y, float z) => new(x * k, y * k, z * k);
                    Antlers(b, 0.16f, 0.45f, [new(-0.01f, -0.02f, 0), V(0.08f, 0.12f, -0.12f), V(0.20f, 0.30f, -0.28f), V(0.31f, 0.52f, -0.32f), V(0.34f, 0.74f, -0.20f), V(0.30f, 0.90f, -0.02f)], 0.018f * MathF.Sqrt(k),
                            [new(0.01f, 0.02f, 0), V(0.01f, 0.05f, 0.14f), V(-0.02f, 0.14f, 0.24f)],
                            [V(0.05f, 0.07f, -0.07f), V(0.14f, 0.12f, 0.06f), V(0.18f, 0.24f, 0.14f)],
                            [V(0.27f, 0.42f, -0.31f), V(0.31f, 0.47f, -0.42f), V(0.32f, 0.53f, -0.46f)],
                            [V(0.34f, 0.70f, -0.23f), V(0.38f, 0.82f, -0.28f), V(0.39f, 0.93f, -0.27f)],
                            [V(0.33f, 0.80f, -0.13f), V(0.35f, 0.93f, -0.13f), V(0.35f, 1.03f, -0.08f)]);
                }
                b.Mane(b.Neck, new(1.5f, 4.3f), new(2.0f, 3.1f), 7, 3, 0.15f, 0.045f, new(0.6f, 0.1f, 0.9f), (_, _) => who == 3 ? b.Coat.Neck : white, 0.2f);
            }
        };
        return who == 3 ? Young(f, 0.66f) : f with { Size = who == 1 ? 1.15f : 1.02f };
    }

    private static Form Moose(int who)
    {
        uint side = who == 2 ? Tint.Rgb(0.44f, 0.33f, 0.25f) : who == 3 ? Tint.Rgb(0.62f, 0.43f, 0.29f) : Tint.Rgb(0.36f, 0.27f, 0.21f), pale = Tint.Rgb(0.66f, 0.60f, 0.53f);
        Form f = Deer with
        {
            Trunk =
            [
                new(-0.52f, 0.82f, 0.63f, 0.07f), new(-0.46f, 0.885f, 0.57f, 0.115f), new(-0.34f, 0.915f, 0.545f, 0.14f), new(-0.16f, 0.915f, 0.545f, 0.145f),
                new(0.04f, 0.935f, 0.52f, 0.155f), new(0.20f, 0.985f, 0.50f, 0.150f, 1.1f), new(0.32f, 1.01f, 0.495f, 0.130f, 1.35f), new(0.45f, 0.95f, 0.53f, 0.105f, 1.2f),
                new(0.53f, 0.82f, 0.61f, 0.06f)
            ],
            Neck =
            [
                new(0.34f, 0.79f, 0.18f, 0.18f, 0.10f), new(0.46f, 0.87f, 0.155f, 0.16f, 0.092f), new(0.58f, 0.955f, 0.125f, 0.135f, 0.080f),
                new(0.68f, 1.02f, 0.09f, 0.10f, 0.065f)
            ],
            Head =
            [
                new(-0.04f, 0.11f, -0.13f, 0.11f), new(0.08f, 0.14f, -0.17f, 0.135f), new(0.22f, 0.145f, -0.19f, 0.135f), new(0.36f, 0.12f, -0.175f, 0.115f),
                new(0.50f, 0.105f, -0.155f, 0.098f), new(0.64f, 0.125f, -0.155f, 0.098f), new(0.78f, 0.145f, -0.175f, 0.112f), new(0.91f, 0.115f, -0.195f, 0.115f, 0.9f, 0.9f),
                new(1.0f, 0.04f, -0.175f, 0.092f, 0.85f, 0.85f)
            ],
            HeadLong = 0.40f, HeadDown = 0.66f, NoseEnd = 0.45f, Chin = 0.05f,
            Fore = new(new(0.29f, 0.80f), new(0.25f, 0.545f), new(0.285f, 0.31f), new(0.275f, 0.095f), new(0.325f, 0), 0.075f, 0.088f, HoofFore) { Bone = 1.05f },
            Hind = new(new(-0.35f, 0.78f), new(-0.27f, 0.56f), new(-0.46f, 0.365f), new(-0.425f, 0.10f), new(-0.375f, 0), 0.075f, 0.090f, HoofHind) { Bone = 1.05f, Muscle = 0.95f },
            Tail = [new(-0.51f, 0.82f, 0.012f, 0.012f, 0.018f), new(-0.535f, 0.77f, 0.008f, 0.008f, 0.012f)],
            Walk = 2.15f, Run = 3.4f, Pace = Pace.Trot, RunLift = 0.17f, LieDrop = 0.495f, Hair = 0.85f, Shag = 0.02f, NeckShag = 0.05f, FeedHead = 0.45f, NeckJoin = 0.18f, RunBow = 0.05f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.86f, Swim = 1.6f, SwimBow = 0.15f, SwimHead = 0.35f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.90f), Belly = Tint.Scale(side, 0.72f), Neck = Tint.Scale(side, 0.95f), Cheek = Tint.Scale(side, 0.95f), Crown = Tint.Mix(side, pale, 0.2f),
                Muzzle = Tint.Mix(side, pale, 0.40f), Upper = side, Lower = pale, Inner = Tint.Mix(side, pale, 0.5f), Sock = 1.5f, Nose = Tint.Mix(side, pale, 0.25f), Rump = side
            },
            Dress = b =>
            {
                b.Eyes(0.30f, 1.10f, 0.022f, Tint.Mix(side, pale, 0.3f));
                b.Ears(0.05f, 0.90f, 0.25f, new(0.85f, 0.65f, -0.15f), new(0.4f, 0.05f, 1), [0.13f, 0.21f, 0.23f, 0.16f, 0.03f]);
                b.Snout(new(0.95f, 1.15f, 0.026f, 0.011f), [new(0.70f, 1.95f), new(0.80f, 2.05f), new(0.90f, 2.1f), new(0.99f, 2.2f)], 0.004f);
                if (who != 3 && b.Lod < 2)
                {
                    // The bell under its throat.
                    Vector3 at = b.Skull(0.16f, -0.12f, 0);
                    float l = b.Size * (who == 1 ? 0.13f : 0.07f);
                    b.Stick(Row.Head, 0.3f, [at, at + new Vector3(0, -0.45f * l, 0.05f * l), at + new Vector3(0, -l, -0.1f * l)], [l * 0.30f, l * 0.24f, l * 0.06f], 6, _ => Tint.Scale(side, 0.8f), KitMaterial.Fur, 0.55f, finer: 2);
                }
                if (who != 3) b.Mane(b.Neck, new(1.9f, 4.2f), new(0.0f, 0.5f), 5, 2, 0.09f, 0.035f, new(0.8f, 0.5f, 0), (_, _) => Tint.Scale(side, 0.8f));
                if (who != 1) return;
                // Blades like open hands, held out to the sides.
                b.Horns(0.12f, 0.55f, [new(-0.01f, -0.01f, 0), new(0.08f, 0.03f, 0), new(0.17f, 0.06f, -0.01f)], [0.022f, 0.018f, 0.018f], _ => AntlerTint(0.2f), 4, 0, 7);
                b.Horns(0.12f, 0.55f, [new(0.13f, 0.04f, 0), new(0.21f, 0.07f, -0.03f), new(0.32f, 0.13f, -0.07f), new(0.43f, 0.23f, -0.11f), new(0.48f, 0.31f, -0.13f)],
                        [0.005f, 0.014f, 0.016f, 0.014f, 0.004f], s => AntlerTint(0.3f + 0.5f * s), 7, 0, 7, 6.2f, aside: new(-0.15f, 0.25f, 1));
                if (b.Lod == 2) return;
                b.Horns(0.12f, 0.55f, [new(0.13f, 0.05f, 0.01f), new(0.17f, 0.08f, 0.12f), new(0.17f, 0.16f, 0.20f)], [0.016f, 0.012f, 0.002f], s => AntlerTint(0.4f + 0.6f * s), 3, 0, 5);
                b.Horns(0.12f, 0.55f, [new(0.17f, 0.07f, 0.04f), new(0.25f, 0.09f, 0.14f), new(0.27f, 0.17f, 0.21f)], [0.015f, 0.011f, 0.002f], s => AntlerTint(0.4f + 0.6f * s), 3, 0, 5);
                for (int i = 0; i < 6; i++)
                {
                    float t = i / 5f;
                    Vector3 root = new(0.24f + 0.23f * t, 0.08f + 0.21f * t * (0.5f + 0.5f * t), 0.055f - 0.09f * t - 0.09f * t * t), way = new(0.05f + 0.03f * t, 0.07f + 0.05f * t, 0.09f - 0.10f * t);
                    b.Horns(0.12f, 0.55f, [root, root + way * 0.6f + new Vector3(0.01f, 0, 0), root + way + new Vector3(0, 0.02f, 0)], [0.014f, 0.010f, 0.002f], _ => AntlerTint(0.8f), 2, 0, 4);
                }
            }
        };
        return who == 3 ? Young(f, 1.05f) : f with { Size = who == 1 ? 1.98f : 1.78f };
    }
}
