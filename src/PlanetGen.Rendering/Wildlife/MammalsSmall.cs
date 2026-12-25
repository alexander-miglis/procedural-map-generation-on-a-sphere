using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Hares, beaver and capybara.</summary>
internal static partial class Mammals
{
    // A hare stands on the whole of its long hind foot, from the heel to the toes.
    private static readonly Shank[] HareFore =
    [
        new(0, 0.075f, 0.085f, 0.025f), new(0.5f, 0.085f, 0.095f, 0.055f), new(1, 0.055f, 0.065f, 0.045f), new(1.4f, 0.040f, 0.043f, 0.036f),
        new(2, 0.032f, 0.034f, 0.032f), new(2.5f, 0.029f, 0.031f, 0.032f), new(3.1f, 0.032f, 0.031f, 0.040f), new(4, 0.022f, 0.022f, 0.036f)
    ];

    private static readonly Shank[] HareHind =
    [
        new(0, 0.14f, 0.13f, 0.04f), new(0.5f, 0.19f, 0.20f, 0.105f), new(1, 0.135f, 0.16f, 0.090f), new(1.4f, 0.075f, 0.09f, 0.055f),
        new(1.8f, 0.048f, 0.052f, 0.038f), new(2, 0.042f, 0.056f, 0.036f), new(2.25f, 0.038f, 0.036f, 0.038f), new(2.6f, 0.038f, 0.034f, 0.042f), new(3.2f, 0.038f, 0.032f, 0.050f), new(4, 0.026f, 0.024f, 0.044f)
    ];

    private static Form HareForm(uint side, uint belly, uint ear, uint scut) => new()
    {
        Size = 0.30f,
        Trunk =
        [
            new(-0.64f, 0.66f, 0.42f, 0.08f), new(-0.57f, 0.82f, 0.34f, 0.150f), new(-0.42f, 0.965f, 0.33f, 0.185f), new(-0.20f, 1.025f, 0.385f, 0.180f),
            new(0.03f, 1.0f, 0.39f, 0.175f), new(0.22f, 0.945f, 0.385f, 0.165f), new(0.35f, 0.92f, 0.40f, 0.145f), new(0.46f, 0.87f, 0.46f, 0.115f),
            new(0.53f, 0.80f, 0.54f, 0.065f)
        ],
        Neck =
        [
            new(0.33f, 0.72f, 0.18f, 0.20f, 0.125f), new(0.45f, 0.84f, 0.155f, 0.175f, 0.115f), new(0.55f, 0.96f, 0.125f, 0.14f, 0.105f),
            new(0.63f, 1.05f, 0.085f, 0.095f, 0.080f)
        ],
        Head =
        [
            new(-0.06f, 0.16f, -0.16f, 0.15f), new(0.10f, 0.215f, -0.215f, 0.190f), new(0.27f, 0.235f, -0.235f, 0.210f), new(0.43f, 0.215f, -0.225f, 0.200f),
            new(0.58f, 0.180f, -0.215f, 0.175f), new(0.73f, 0.155f, -0.200f, 0.155f), new(0.87f, 0.130f, -0.170f, 0.135f), new(1.0f, 0.075f, -0.105f, 0.090f)
        ],
        HeadLong = 0.375f, HeadDown = 0.45f, NoseEnd = 0.5f, Chin = 0.035f,
        Tail = [new(-0.61f, 0.64f, 0.035f, 0.035f, 0.040f), new(-0.665f, 0.69f, 0.050f, 0.050f, 0.055f), new(-0.70f, 0.77f, 0.042f, 0.042f, 0.045f), new(-0.70f, 0.84f, 0.015f, 0.015f, 0.018f)],
        Fore = new(new(0.32f, 0.70f), new(0.23f, 0.43f), new(0.29f, 0.20f), new(0.325f, 0.045f), new(0.39f, 0.026f), 0.080f, 0.085f, HareFore),
        Hind = new(new(-0.37f, 0.70f), new(-0.10f, 0.44f), new(-0.50f, 0.13f), new(-0.21f, 0.045f), new(-0.05f, 0.026f), 0.110f, 0.135f, HareHind),
        Foot = Foot.Paw, Toe = new(0.060f, 0.023f, 0.024f), Paws = true, Hops = true, Small = true, Pace = Pace.Bound, Flex = 0.34f, Walk = 0.42f, Run = 1.75f, WalkLift = 0.12f, RunLift = 0.24f, Airy = true,
        LieDrop = 0.27f, LieBow = -0.30f, RunBow = -0.35f, RunHead = 0.05f, FeedHead = 0.35f, FeedMost = 1.9f, Hair = 2.6f, Shag = 0.02f, NeckShag = 0.03f, TailRun = 0.4f, TailWalk = 0, TailLie = 0, TailSwing = 0.2f, EarsBack = 0.55f, LieThick = 0.05f,
        LieOut = 0.03f, Join = 0.09f, Curious = 0.6f,
        Coat = new Coat
        {
            Side = side, Back = Tint.Scale(side, 0.74f), Belly = belly, Neck = Tint.Mix(side, Tint.Rgb(0.80f, 0.58f, 0.38f), 0.35f), Throat = Tint.Mix(side, belly, 0.5f), Crown = Tint.Scale(side, 0.82f), Cheek = side, Muzzle = Tint.Mix(side, belly, 0.35f), Chin = belly,
            Upper = side, Lower = Tint.Mix(side, belly, 0.25f), Inner = belly, Rump = Tint.Scale(side, 0.95f), Tail = scut, Nose = Tint.Rgb(0.42f, 0.30f, 0.26f), Pad = 1.1f, Ear = ear, EarIn = Tint.Mix(ear, Tint.Rgb(0.84f, 0.68f, 0.58f), 0.55f), Iris = Tint.Rgb(0.60f, 0.40f, 0.14f)
        }
    };

    private static void HareFace(Builder b, uint ring, uint tips, float ears)
    {
        b.Eyes(0.42f, 1.02f, 0.0075f, ring, 0.05f, b.Coat.Iris, 1.1f);
        // Two spoons on its head, the edges turned forward.
        b.Ears(0.10f, 0.42f, ears, new(0.24f, 1, -0.42f), new(0.6f, 0.1f, 0.8f), [0.075f, 0.115f, 0.135f, 0.115f, 0.03f], tips, 0.8f, 0.14f);
        b.Snout(new(1.0f, 0.75f, 0.0022f, 0.0013f), [new(0.86f, 2.0f), new(0.94f, 1.95f), new(0.99f, 1.7f)], 0.0009f);
        if (b.Lod > 0) return;
        b.Line(b.Head, [new(b.Head.Last + 0.45f, 1.0f), new(b.Head.Last + 0.7f, 1.8f), new(b.Head.Last + 0.5f, 2.6f)], 0.0009f, Tint.Rgb(0.30f, 0.21f, 0.18f));
    }

    private static Form Hare(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.66f, 0.52f, 0.37f), 3 => Tint.Rgb(0.60f, 0.47f, 0.33f), 1 => Tint.Rgb(0.70f, 0.50f, 0.32f), _ => Tint.Rgb(0.72f, 0.54f, 0.36f) }, white = Tint.Rgb(0.95f, 0.92f, 0.86f), black = Tint.Rgb(0.10f, 0.08f, 0.08f);
        Form f = HareForm(side, white, Tint.Scale(side, 0.90f), white) with
        {
            Dress = b => HareFace(b, Tint.Mix(side, white, 0.55f), black, 0.138f)
        };
        // Its scut is black above and white below.
        f = f with { Coat = f.Coat with { More = (p, c) => p.Kind == Kind.Tail && p.Phi < 1.2f ? black : c } };
        return who == 3 ? Young(f, 0.17f, 0.8f) with { Tail = f.Tail } : f with { Size = who == 1 ? 0.30f : 0.32f };
    }

    private static Form ArcticHare(int who)
    {
        // White all year in the far north; some are grey on the back.
        uint side = who switch { 2 => Tint.Rgb(0.86f, 0.84f, 0.81f), 3 => Tint.Rgb(0.62f, 0.58f, 0.54f), _ => Tint.Rgb(0.97f, 0.96f, 0.94f) }, white = Tint.Rgb(0.98f, 0.97f, 0.95f);
        Form f = HareForm(side, white, side, white) with
        {
            Trunk = [.. HareForm(side, white, side, white).Trunk.Select(s => s with { Half = s.Half * 1.10f, Bottom = s.Bottom - 0.02f })], Shag = 0.035f, NeckShag = 0.05f,
            Fore = HareForm(side, white, side, white).Fore with { Bone = 1.15f }, Hind = HareForm(side, white, side, white).Hind with { Bone = 1.12f },
            Dress = b => HareFace(b, Tint.Mix(side, Tint.Rgb(0.5f, 0.45f, 0.42f), 0.15f), Tint.Rgb(0.12f, 0.11f, 0.11f), 0.125f)
        };
        f = f with
        {
            Coat = f.Coat with
            {
                Back = Tint.Scale(side, who == 3 ? 0.85f : 0.96f), Neck = side, Throat = white, Crown = side, Cheek = side, Muzzle = side, Chin = white, Upper = side, Lower = side, Rump = side,
                Nose = Tint.Rgb(0.40f, 0.32f, 0.30f), EarIn = Tint.Mix(side, Tint.Rgb(0.80f, 0.68f, 0.62f), 0.4f), Iris = Tint.Rgb(0.42f, 0.26f, 0.12f)
            }
        };
        return who == 3 ? Young(f, 0.19f, 0.8f) with { Tail = f.Tail } : f with { Size = who == 1 ? 0.35f : 0.36f };
    }

    private static Form Beaver(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.50f, 0.34f, 0.22f), 3 => Tint.Rgb(0.44f, 0.31f, 0.22f), _ => Tint.Rgb(0.42f, 0.28f, 0.18f) }, leather = Tint.Rgb(0.24f, 0.21f, 0.20f);
        Form f = new()
        {
            Size = 0.34f,
            // Highest over the hips, and round as a barrel.
            Trunk =
            [
                new(-0.86f, 0.62f, 0.26f, 0.13f), new(-0.76f, 0.83f, 0.14f, 0.26f), new(-0.54f, 1.02f, 0.10f, 0.35f), new(-0.24f, 1.06f, 0.10f, 0.375f),
                new(0.08f, 1.00f, 0.12f, 0.35f), new(0.34f, 0.92f, 0.16f, 0.30f), new(0.52f, 0.86f, 0.22f, 0.25f), new(0.66f, 0.77f, 0.32f, 0.19f),
                new(0.75f, 0.67f, 0.43f, 0.11f)
            ],
            Neck =
            [
                new(0.50f, 0.58f, 0.24f, 0.26f, 0.21f), new(0.64f, 0.62f, 0.215f, 0.235f, 0.20f), new(0.76f, 0.665f, 0.185f, 0.20f, 0.185f),
                new(0.86f, 0.70f, 0.13f, 0.14f, 0.14f)
            ],
            Head =
            [
                new(-0.05f, 0.21f, -0.21f, 0.23f), new(0.10f, 0.270f, -0.26f, 0.285f), new(0.27f, 0.285f, -0.28f, 0.300f), new(0.44f, 0.255f, -0.28f, 0.275f),
                new(0.60f, 0.215f, -0.27f, 0.235f), new(0.76f, 0.195f, -0.25f, 0.215f), new(0.90f, 0.165f, -0.21f, 0.180f), new(1.0f, 0.100f, -0.13f, 0.115f)
            ],
            HeadLong = 0.44f, HeadDown = 0.30f, NoseEnd = 0.4f, Chin = 0.07f,
            Fore = new(new(0.40f, 0.52f), new(0.32f, 0.30f), new(0.40f, 0.15f), new(0.43f, 0.040f), new(0.52f, 0.030f), 0.155f, 0.175f, PawFore) { Muscle = 1.1f, Bone = 1.25f },
            Hind = new(new(-0.50f, 0.56f), new(-0.30f, 0.32f), new(-0.62f, 0.13f), new(-0.42f, 0.040f), new(-0.26f, 0.028f), 0.200f, 0.235f, BearHind) { Muscle = 1.05f, Bone = 1.05f },
            Foot = Foot.Paw, Toe = new(0.085f, 0.030f, 0.030f), Claws = 0.030f, Paws = true, Small = true, Heavy = true, Pace = Pace.Trot, Walk = 0.40f, Run = 0.62f, WalkLift = 0.05f, RunLift = 0.10f, LieDrop = 0.09f, LieThick = 0.05f, LieOut = 0.02f,
            FeedHead = 0.25f, FeedMost = 1.4f, Hair = 2.2f, Shag = 0.05f, NeckShag = 0.05f, Join = 0.10f, NeckJoin = 0.22f, EarsBack = -0.2f, Curious = 0.6f, WalkBow = -0.05f, RunBow = -0.05f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Swim], Float = 0.74f, Swim = 0.55f, SwimBow = 0.10f, SwimHead = 0.20f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.80f), Belly = Tint.Mix(side, Tint.Rgb(0.62f, 0.52f, 0.42f), 0.5f), Neck = side, Throat = Tint.Mix(side, Tint.Rgb(0.62f, 0.52f, 0.42f), 0.4f), Crown = Tint.Scale(side, 0.90f), Cheek = Tint.Mix(side, Tint.Rgb(0.66f, 0.48f, 0.32f), 0.4f),
                Muzzle = Tint.Scale(side, 0.90f), Lower = leather, Sock = 2.1f, Nose = Tint.Rgb(0.12f, 0.10f, 0.10f), Pad = 1.3f, Foot = Tint.Rgb(0.18f, 0.16f, 0.15f), Ear = Tint.Scale(side, 0.6f)
            },
            Dress = b =>
            {
                b.Eyes(0.42f, 0.92f, 0.0052f, Tint.Scale(side, 0.7f));
                b.Ears(0.16f, 0.95f, 0.026f, new(0.75f, 0.75f, -0.30f), new(0.4f, 0.1f, 1), RoundEar);
                b.Snout(new(1.0f, 0.95f, 0.0035f, 0.0025f), [new(0.74f, 2.1f), new(0.86f, 2.05f), new(0.96f, 2.0f)], 0.0014f);
                float h = b.Size;
                // The front teeth, orange, always to be seen.
                if (b.Lod == 0)
                    foreach (float s in (ReadOnlySpan<float>)[1, -1])
                    {
                        Vector3 root = b.Skull(1.0f, -0.12f, s * 0.034f);
                        b.Stick(Row.Head, 0.95f, [root, root + new Vector3(0, -0.034f, 0.004f) * h, root + new Vector3(0, -0.060f, -0.004f) * h], [0.012f * h, 0.012f * h, 0.008f * h], 5, _ => Tint.Rgb(0.80f, 0.50f, 0.20f), flat: 1.2f);
                    }
                // The paddle: broad, flat and scaly.
                b.Rig.Rest[(int)Row.Tail] = [new Vector3(0, 0.36f, -0.80f) * h, new Vector3(0, 0.27f, -1.00f) * h, new Vector3(0, 0.17f, -1.26f) * h, new Vector3(0, 0.09f, -1.52f) * h, new Vector3(0, 0.06f, -1.70f) * h];
                var paddle = new Part
                {
                    Kind = Kind.Other, Bones = (int)Row.Tail, Aside = -Vector3.UnitX, Start = 0.3f, End = 0.9f, Caps = 2, Skin = KitMaterial.Reptile, Hair = 6, Paint = (in Spot s) => Tint.Mix(side, leather, Ease(s.S * 6)),
                    Keys =
                    [
                        new Key(b.Rig.Rest[(int)Row.Tail]![0], 0.11f * h, 0.11f * h, 0.12f * h, 0), new Key(b.Rig.Rest[(int)Row.Tail]![1], 0.065f * h, 0.060f * h, 0.115f * h, 1),
                        new Key(b.Rig.Rest[(int)Row.Tail]![2], 0.034f * h, 0.032f * h, 0.190f * h, 2), new Key(b.Rig.Rest[(int)Row.Tail]![3], 0.028f * h, 0.026f * h, 0.205f * h, 3),
                        new Key(b.Rig.Rest[(int)Row.Tail]![4], 0.018f * h, 0.016f * h, 0.130f * h, 4)
                    ]
                };
                Builder.Join(b.Trunk, paddle, 0.06f * h);
                b.Add(paddle, b.Lod == 0 ? [0, 0.5f, 1, 1.5f, 2, 2.5f, 3, 3.5f, 4] : b.Lod == 1 ? [0, 1, 2.5f, 4] : [0, 4], b.Lod == 0 ? 10 : b.Lod == 1 ? 6 : 4);
            },
            TailRun = 0.2f, TailWalk = 0, TailSwing = 0.6f, TailLie = 0
        };
        return who == 3 ? Young(f, 0.20f, 0.8f, 1.12f) : f with { Size = who == 1 ? 0.36f : 0.34f };
    }

    private static Form Capybara(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.66f, 0.50f, 0.33f), 3 => Tint.Rgb(0.60f, 0.45f, 0.31f), 1 => Tint.Rgb(0.52f, 0.37f, 0.25f), _ => Tint.Rgb(0.58f, 0.42f, 0.28f) }, dark = Tint.Rgb(0.22f, 0.17f, 0.14f);
        Form f = new()
        {
            Size = 0.56f,
            Trunk =
            [
                new(-0.76f, 0.70f, 0.42f, 0.10f), new(-0.68f, 0.88f, 0.29f, 0.195f), new(-0.50f, 0.99f, 0.235f, 0.245f), new(-0.22f, 1.01f, 0.215f, 0.265f),
                new(0.08f, 0.99f, 0.21f, 0.265f), new(0.32f, 0.97f, 0.225f, 0.240f), new(0.48f, 0.94f, 0.26f, 0.205f), new(0.61f, 0.86f, 0.34f, 0.160f),
                new(0.70f, 0.75f, 0.46f, 0.09f)
            ],
            Neck =
            [
                new(0.46f, 0.68f, 0.24f, 0.27f, 0.175f), new(0.60f, 0.77f, 0.205f, 0.235f, 0.165f), new(0.73f, 0.86f, 0.175f, 0.195f, 0.150f),
                new(0.83f, 0.92f, 0.13f, 0.14f, 0.12f)
            ],
            // A deep box of a muzzle, cut off square.
            Head =
            [
                new(-0.05f, 0.18f, -0.20f, 0.17f), new(0.10f, 0.225f, -0.255f, 0.210f), new(0.26f, 0.225f, -0.275f, 0.215f), new(0.42f, 0.200f, -0.275f, 0.190f),
                new(0.58f, 0.180f, -0.265f, 0.165f), new(0.74f, 0.185f, -0.260f, 0.165f), new(0.90f, 0.180f, -0.235f, 0.165f), new(1.0f, 0.130f, -0.165f, 0.125f)
            ],
            HeadLong = 0.48f, HeadDown = 0.28f, NoseEnd = 0.25f, Chin = 0.09f,
            Fore = new(new(0.40f, 0.62f), new(0.33f, 0.36f), new(0.37f, 0.18f), new(0.38f, 0.045f), new(0.45f, 0.028f), 0.120f, 0.140f, PawFore) { Muscle = 1.05f, Bone = 1.05f },
            Hind = new(new(-0.46f, 0.64f), new(-0.33f, 0.38f), new(-0.54f, 0.17f), new(-0.45f, 0.045f), new(-0.35f, 0.028f), 0.130f, 0.155f, PawHind) { Muscle = 1.15f, Bone = 1.15f },
            Foot = Foot.Paw, Toe = new(0.066f, 0.026f, 0.027f), Claws = 0.022f, Paws = false, Small = true, Heavy = true, Pace = Pace.Gallop, Walk = 0.60f, Run = 1.45f, RunLift = 0.12f, LieDrop = 0.20f, LieThick = 0.05f, FeedHead = 0.35f, FeedMost = 1.8f,
            Hair = 1.8f, Shag = 0.04f, NeckShag = 0.04f, Join = 0.09f, NeckJoin = 0.20f, EarsBack = -0.3f, Curious = 0.5f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.80f, Swim = 0.8f, SwimBow = 0.05f, SwimHead = 0.30f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.84f), Belly = Tint.Mix(side, Tint.Rgb(0.80f, 0.68f, 0.50f), 0.45f), Neck = side, Throat = Tint.Mix(side, Tint.Rgb(0.80f, 0.68f, 0.50f), 0.3f), Crown = Tint.Scale(side, 0.90f), Cheek = side, Muzzle = Tint.Mix(side, dark, 0.45f), Chin = Tint.Mix(side, dark, 0.2f),
                Lower = Tint.Mix(side, dark, 0.45f), Nose = Tint.Rgb(0.18f, 0.14f, 0.13f), Pad = 1.6f, Rump = side, Ear = Tint.Scale(side, 0.65f), EarIn = Tint.Scale(side, 0.55f), Foot = dark,
                // The buck's scent gland, a bare place on the snout.
                More = (p, c) => who == 1 && p.Kind == Kind.Head && p.Phi < 0.45f && p.S is > 0.60f and < 0.84f ? Tint.Rgb(0.18f, 0.13f, 0.12f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.33f, 0.80f, 0.0092f, Tint.Mix(side, Tint.Rgb(0.80f, 0.70f, 0.55f), 0.3f));
                b.Ears(0.06f, 0.70f, 0.052f, new(0.65f, 0.80f, -0.45f), new(0.5f, 0.1f, 1), RoundEar);
                b.Snout(new(1.0f, 0.70f, 0.0065f, 0.0040f), [new(0.66f, 2.2f), new(0.80f, 2.15f), new(0.92f, 2.1f), new(0.98f, 2.0f)], 0.002f);
            }
        };
        return who == 3 ? Young(f, 0.26f, 0.82f, 1.10f) : f with { Size = who == 1 ? 0.56f : 0.54f };
    }
}
