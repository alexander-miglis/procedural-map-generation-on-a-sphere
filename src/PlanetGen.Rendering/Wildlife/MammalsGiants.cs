using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Elephant, rhinoceros, hippopotamus and tapir.</summary>
internal static partial class Mammals
{
    // Legs that carry tonnes: columns, all of a thickness.
    private static readonly Shank[] PillarFore =
    [
        new(0, 0.13f, 0.13f, 0.05f), new(0.5f, 0.135f, 0.140f, 0.105f), new(1, 0.112f, 0.122f, 0.105f), new(1.4f, 0.094f, 0.100f, 0.092f), new(2, 0.090f, 0.090f, 0.088f),
        new(2.6f, 0.080f, 0.086f, 0.084f), new(3, 0.083f, 0.088f, 0.090f), new(3.6f, 0.097f, 0.096f, 0.102f), new(4, 0.103f, 0.100f, 0.107f)
    ];

    private static readonly Shank[] PillarHind =
    [
        new(0, 0.16f, 0.15f, 0.05f), new(0.5f, 0.165f, 0.175f, 0.115f), new(1, 0.125f, 0.150f, 0.108f), new(1.4f, 0.098f, 0.118f, 0.092f), new(2, 0.082f, 0.092f, 0.082f),
        new(2.6f, 0.077f, 0.082f, 0.080f), new(3, 0.080f, 0.084f, 0.086f), new(3.6f, 0.094f, 0.090f, 0.096f), new(4, 0.100f, 0.092f, 0.100f)
    ];

    private static Form Elephant(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.55f, 0.47f, 0.40f), 3 => Tint.Rgb(0.50f, 0.44f, 0.39f), _ => Tint.Rgb(0.49f, 0.45f, 0.42f) };
        Form f = new()
        {
            Size = 3.2f,
            Trunk =
            [
                new(-0.53f, 0.68f, 0.47f, 0.10f), new(-0.475f, 0.82f, 0.375f, 0.175f), new(-0.34f, 0.905f, 0.320f, 0.225f), new(-0.14f, 0.905f, 0.285f, 0.250f),
                new(0.07f, 0.915f, 0.280f, 0.255f), new(0.23f, 0.975f, 0.295f, 0.230f), new(0.34f, 0.995f, 0.330f, 0.190f), new(0.44f, 0.93f, 0.41f, 0.145f),
                new(0.51f, 0.81f, 0.51f, 0.08f)
            ],
            Neck =
            [
                new(0.33f, 0.72f, 0.22f, 0.23f, 0.165f), new(0.45f, 0.765f, 0.205f, 0.215f, 0.155f), new(0.56f, 0.805f, 0.185f, 0.195f, 0.145f), new(0.64f, 0.84f, 0.14f, 0.15f, 0.12f)
            ],
            // A high brow over a narrow face that runs out into the trunk.
            Head =
            [
                new(-0.06f, 0.26f, -0.28f, 0.27f), new(0.12f, 0.335f, -0.36f, 0.335f), new(0.30f, 0.325f, -0.39f, 0.345f), new(0.48f, 0.250f, -0.36f, 0.300f),
                new(0.65f, 0.205f, -0.31f, 0.245f), new(0.81f, 0.190f, -0.255f, 0.215f), new(1.0f, 0.180f, -0.20f, 0.190f)
            ],
            HeadLong = 0.37f, HeadDown = 1.02f, NoseEnd = 0.2f,
            Tail =
            [
                new(-0.51f, 0.75f, 0.030f, 0.030f, 0.024f), new(-0.545f, 0.66f, 0.022f, 0.026f, 0.018f), new(-0.57f, 0.50f, 0.011f, 0.011f, 0.011f), new(-0.565f, 0.38f, 0.010f, 0.010f, 0.010f),
                new(-0.56f, 0.30f, 0.018f, 0.018f, 0.012f), new(-0.555f, 0.22f, 0.004f, 0.004f, 0.004f)
            ],
            Fore = new(new(0.30f, 0.72f), new(0.255f, 0.46f), new(0.285f, 0.235f), new(0.285f, 0.060f), new(0.297f, 0), 0.125f, 0.150f, PillarFore),
            Hind = new(new(-0.35f, 0.70f), new(-0.275f, 0.44f), new(-0.385f, 0.215f), new(-0.37f, 0.058f), new(-0.355f, 0), 0.120f, 0.145f, PillarHind) { Bone = 0.95f },
            Foot = Foot.Pillar, Toe = new(0.1f, 0.040f, 0.034f), Nails = 4, Skin = KitMaterial.Skin, NeckSkin = KitMaterial.Skin, HeadSkin = KitMaterial.Skin, LegSkin = KitMaterial.Skin, TailSkin = KitMaterial.Skin, Hair = 0.6f, HeadHair = 0.8f,
            Pace = Pace.Rush, Heavy = true, Walk = 2.6f, Run = 3.9f, WalkLift = 0.05f, RunLift = 0.075f, ToeOff = 0.35f, EarFlap = 0.30f, EarsBack = 0, Join = 0.07f, NeckJoin = 0.12f, Curious = 0.35f, TailRun = 1.3f, RunBow = 0.12f, Follow = 0.85f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run],
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 1.08f), Belly = Tint.Scale(side, 0.86f), Neck = side, Throat = Tint.Scale(side, 0.88f), Crown = Tint.Scale(side, 1.10f), Cheek = side, Muzzle = Tint.Scale(side, 0.95f), Nose = side, Pad = 0, Chin = Tint.Scale(side, 0.85f),
                Upper = side, Lower = Tint.Scale(side, 0.82f), Inner = Tint.Scale(side, 0.82f), Rump = Tint.Scale(side, 0.95f), Tail = Tint.Scale(side, 0.85f), TailTip = Tint.Rgb(0.13f, 0.12f, 0.11f), Ear = Tint.Scale(side, 0.95f), EarIn = Tint.Mix(side, Tint.Rgb(0.62f, 0.48f, 0.42f), 0.35f),
                Foot = Tint.Rgb(0.62f, 0.55f, 0.47f), Iris = Tint.Rgb(0.42f, 0.26f, 0.12f)
            },
            Dress = b =>
            {
                float h = b.Size;
                b.Eyes(0.42f, 1.12f, 0.0230f, Tint.Scale(side, 0.72f));
                b.Ears(0.20f, 1.35f, 0.40f * h / b.Little, new(0.52f, -0.82f, -0.12f), new(0.45f, 0.75f, 0.55f), who == 3 ? [0.30f, 0.52f, 0.62f, 0.54f, 0.26f] : [0.32f, 0.58f, 0.72f, 0.66f, 0.34f], cup: 0.18f, thick: 0.040f, curve: -0.10f, point: 0.55f, skin: KitMaterial.Skin, finer: 2, start: 0.3f);

                // The trunk: rings of folds all the way down, and a tip that curls ahead.
                Vector3 nose = b.Poll + b.Ahead * b.Long;
                Vector3 V(float y, float z) => new(0, y * h, z * h);
                Vector3[] way = [nose - b.Ahead * 0.05f * h, nose + V(-0.075f, 0.028f), nose + V(-0.185f, 0.044f), nose + V(-0.295f, 0.036f), nose + V(-0.385f, 0.036f), nose + V(-0.440f, 0.066f), nose + V(-0.450f, 0.112f)];
                float k = who == 3 ? 0.80f : 1;
                if (who == 3) way = [.. way.Select(p => nose + (p - nose) * 0.80f)];
                b.Rig.Rest[(int)Row.Snout] = way;
                float[] thick = [0.064f, 0.068f, 0.062f, 0.053f, 0.045f, 0.038f, 0.033f];
                var trunk = new Part
                {
                    Kind = Kind.Other, Bones = (int)Row.Snout, Start = 0.2f, End = 0.25f, Skin = KitMaterial.Skin, Hair = 0.8f,
                    Keys = [.. way.Select((p, i) => new Key(p, thick[i] * h * k, thick[i] * 0.92f * h * k, thick[i] * h * k * 0.98f, i))],
                    Paint = (in Spot s) => Tint.Scale(s.S > 1.01f ? Tint.Rgb(0.42f, 0.32f, 0.29f) : side, (s.Phi < 1.9f ? 1.0f : 0.84f) * (0.93f + 0.07f * MathF.Sin(s.S * 95)))
                };
                Builder.Join(b.Head, trunk, 0.05f * h);
                float[] rings = b.Lod switch { 0 => new float[19], 1 => [0, 1, 2, 3.5f, 5, 6], _ => [0, 3, 6] };
                if (b.Lod == 0) for (int i = 0; i < 19; i++) rings[i] = i / 3f;
                b.Add(trunk, rings, b.Lod == 0 ? 10 : b.Lod == 1 ? 6 : 3);

                // The lower lip hangs free behind it.
                Vector3 lip = b.Skull(0.70f, -0.24f, 0);
                if (b.Lod < 2) b.Stick(Row.Head, 0.9f, [lip, lip + V(-0.050f, 0.012f), lip + V(-0.095f, 0.036f)], [0.052f * h, 0.042f * h, 0.018f * h], 7, _ => Tint.Scale(side, 0.88f), start: 0.4f);
                if (who == 3) return;
                float t = who == 1 ? 1 : 0.62f;
                b.Horns(0.80f, 1.75f, [new(-0.045f, 0.03f, -0.03f), new(0.018f, -0.060f, 0.040f), new(0.036f, -0.060f - 0.080f * t, 0.05f + 0.07f * t), new(0.036f, -0.060f - 0.105f * t, 0.05f + 0.18f * t), new(0.018f, -0.060f - 0.075f * t, 0.05f + 0.29f * t)],
                        [0.023f * t, 0.023f * t, 0.021f * t, 0.015f * t, 0.003f], s => Tint.Mix(Tint.Rgb(0.78f, 0.70f, 0.55f), Tint.Rgb(0.95f, 0.91f, 0.80f), Ease(s * 1.6f)), 8, 0, 7);
            }
        };
        return who == 3 ? Young(f, 1.35f, 1, 1.10f) with { Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run] } : f with { Size = who == 1 ? 3.2f : 2.65f };
    }

    private static Form Rhinoceros(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.56f, 0.49f, 0.42f), 3 => Tint.Rgb(0.54f, 0.48f, 0.44f), _ => Tint.Rgb(0.50f, 0.47f, 0.44f) };
        Form f = new()
        {
            Size = 1.72f,
            Trunk =
            [
                new(-0.67f, 0.76f, 0.50f, 0.10f), new(-0.60f, 0.90f, 0.385f, 0.175f), new(-0.44f, 0.965f, 0.315f, 0.220f), new(-0.18f, 0.945f, 0.275f, 0.245f),
                new(0.09f, 0.940f, 0.270f, 0.250f), new(0.28f, 0.985f, 0.285f, 0.225f, 1.15f), new(0.42f, 1.0f, 0.320f, 0.185f, 1.3f), new(0.55f, 0.905f, 0.39f, 0.145f, 1.1f),
                new(0.64f, 0.77f, 0.50f, 0.08f)
            ],
            Neck =
            [
                new(0.42f, 0.71f, 0.22f, 0.26f, 0.155f), new(0.57f, 0.705f, 0.195f, 0.235f, 0.145f), new(0.71f, 0.69f, 0.170f, 0.20f, 0.132f), new(0.81f, 0.675f, 0.13f, 0.15f, 0.112f)
            ],
            Head =
            [
                new(-0.05f, 0.155f, -0.15f, 0.15f), new(0.09f, 0.190f, -0.18f, 0.180f), new(0.23f, 0.175f, -0.195f, 0.180f), new(0.38f, 0.115f, -0.190f, 0.155f),
                new(0.53f, 0.105f, -0.180f, 0.130f), new(0.68f, 0.140f, -0.170f, 0.122f), new(0.82f, 0.155f, -0.170f, 0.130f), new(0.93f, 0.130f, -0.165f, 0.135f),
                new(1.0f, 0.070f, -0.120f, 0.110f)
            ],
            HeadLong = 0.54f, HeadDown = 0.72f, NoseEnd = 0.25f, Chin = 0.06f,
            Tail =
            [
                new(-0.655f, 0.79f, 0.020f, 0.020f, 0.022f), new(-0.70f, 0.70f, 0.015f, 0.015f, 0.016f), new(-0.71f, 0.56f, 0.011f, 0.011f, 0.011f), new(-0.705f, 0.47f, 0.016f, 0.016f, 0.012f), new(-0.70f, 0.40f, 0.004f, 0.004f, 0.004f)
            ],
            Fore = new(new(0.37f, 0.68f), new(0.32f, 0.38f), new(0.35f, 0.205f), new(0.345f, 0.060f), new(0.36f, 0), 0.130f, 0.155f, PillarFore) { Muscle = 0.95f, Bone = 0.80f },
            Hind = new(new(-0.46f, 0.68f), new(-0.37f, 0.40f), new(-0.51f, 0.215f), new(-0.49f, 0.060f), new(-0.47f, 0), 0.130f, 0.155f, PillarHind) { Muscle = 0.98f, Bone = 0.82f },
            Foot = Foot.Pillar, Toe = new(0.1f, 0.052f, 0.044f), Nails = 3, Skin = KitMaterial.Skin, NeckSkin = KitMaterial.Skin, HeadSkin = KitMaterial.Skin, LegSkin = KitMaterial.Skin, TailSkin = KitMaterial.Skin, Hair = 0.8f,
            // Folds behind the shoulder and before the hips.
            Body = [new(4.55f, 1.3f, 0.20f, 0.9f, -0.055f), new(2.05f, 1.4f, 0.20f, 0.8f, -0.055f), new(5.6f, 1.2f, 0.7f, 0.7f, 0.05f)],
            Pace = Pace.Gallop, Heavy = true, Walk = 1.6f, Run = 3.0f, WalkLift = 0.05f, RunLift = 0.10f, ToeOff = 0.4f, LieDrop = 0.265f, LieThick = 0.075f, FeedHead = 0.30f, FeedMost = 1.6f, NeckJoin = 0.16f, Curious = 0.5f, TailRun = 2.0f, RunBow = 0.03f, EarsBack = -0.1f, LieBow = 0.05f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 1.05f), Belly = Tint.Scale(side, 0.85f), Neck = side, Throat = Tint.Scale(side, 0.88f), Crown = side, Cheek = side, Muzzle = Tint.Scale(side, 0.92f), Nose = Tint.Scale(side, 0.90f), Chin = Tint.Mix(side, Tint.Rgb(0.60f, 0.48f, 0.43f), 0.4f),
                Upper = side, Lower = Tint.Scale(side, 0.82f), Inner = Tint.Scale(side, 0.8f), Rump = side, Tail = Tint.Scale(side, 0.9f), TailTip = Tint.Rgb(0.14f, 0.12f, 0.11f), Ear = Tint.Scale(side, 0.95f), EarIn = Tint.Mix(side, Tint.Rgb(0.60f, 0.46f, 0.40f), 0.5f), Foot = Tint.Rgb(0.30f, 0.27f, 0.25f),
                More = (p, c) => p.Kind == Kind.Trunk && (MathF.Abs(p.S * 8 - 4.55f) < 0.2f || MathF.Abs(p.S * 8 - 2.05f) < 0.2f) && p.Phi is > 0.35f and < 2.3f ? Tint.Scale(c, 0.74f) : c
            },
            Dress = b =>
            {
                b.Eyes(0.38f, 1.12f, 0.0165f, Tint.Scale(side, 0.7f));
                b.Ears(0.04f, 0.72f, 0.215f, new(0.48f, 0.82f, -0.42f), new(0.5f, 0.05f, 1), [0.17f, 0.27f, 0.31f, 0.26f, 0.08f], cup: 1.0f, skin: KitMaterial.Skin);
                b.Snout(new(0.95f, 1.15f, 0.028f, 0.013f), [new(0.62f, 2.0f), new(0.76f, 2.05f), new(0.88f, 2.1f), new(0.98f, 2.2f)], 0.004f);
                uint Horn(float t) => Tint.Mix(Tint.Rgb(0.36f, 0.32f, 0.28f), Tint.Rgb(0.24f, 0.21f, 0.19f), t);
                float k = who switch { 1 => 1, 3 => 0.15f, _ => 0.85f };
                b.Horns(0.84f, 0, [new(0, -0.030f, -0.010f), new(0, 0.035f * k, 0.035f * k), new(0, 0.125f * k, 0.085f * k), new(0, 0.230f * k, 0.105f * k), new(0, 0.330f * k, 0.090f * k)], [0.060f, 0.052f * MathF.Sqrt(k), 0.036f * MathF.Sqrt(k), 0.021f * MathF.Sqrt(k), 0.003f], Horn, 9, 0, 9, one: true);
                if (who != 3) b.Horns(0.62f, 0, [new(0, -0.030f, 0), new(0, 0.030f, 0.012f), new(0, 0.090f * k, 0.022f), new(0, 0.150f * k, 0.018f)], [0.046f, 0.040f, 0.024f, 0.003f], Horn, 6, 0, 8, one: true);
            }
        };
        return who == 3 ? Young(f, 0.85f, 0.9f, 1.08f) : f with { Size = who == 1 ? 1.75f : 1.62f };
    }

    private static Form Hippopotamus(int who)
    {
        uint side = who switch { 2 => Tint.Rgb(0.48f, 0.38f, 0.36f), 3 => Tint.Rgb(0.52f, 0.41f, 0.39f), _ => Tint.Rgb(0.42f, 0.35f, 0.34f) }, pink = Tint.Rgb(0.76f, 0.54f, 0.48f);
        Form f = new()
        {
            Size = 1.45f,
            Trunk =
            [
                new(-0.88f, 0.74f, 0.44f, 0.13f), new(-0.79f, 0.90f, 0.29f, 0.25f), new(-0.59f, 1.0f, 0.215f, 0.335f), new(-0.26f, 1.02f, 0.180f, 0.385f),
                new(0.09f, 1.0f, 0.175f, 0.390f), new(0.37f, 0.99f, 0.195f, 0.360f), new(0.56f, 0.965f, 0.240f, 0.315f), new(0.71f, 0.88f, 0.32f, 0.245f),
                new(0.80f, 0.75f, 0.44f, 0.14f)
            ],
            Neck =
            [
                new(0.54f, 0.70f, 0.29f, 0.31f, 0.27f), new(0.71f, 0.72f, 0.265f, 0.285f, 0.255f), new(0.87f, 0.74f, 0.235f, 0.250f, 0.235f), new(0.99f, 0.76f, 0.17f, 0.19f, 0.185f)
            ],
            // Narrow behind the eyes, and then the great box of the lips.
            Head =
            [
                new(-0.06f, 0.160f, -0.20f, 0.200f), new(0.09f, 0.200f, -0.245f, 0.240f), new(0.22f, 0.200f, -0.255f, 0.230f), new(0.36f, 0.145f, -0.270f, 0.195f),
                new(0.50f, 0.130f, -0.290f, 0.195f), new(0.65f, 0.155f, -0.325f, 0.250f), new(0.80f, 0.185f, -0.345f, 0.300f), new(0.92f, 0.170f, -0.320f, 0.300f),
                new(1.0f, 0.095f, -0.220f, 0.230f)
            ],
            HeadLong = 0.64f, HeadDown = 0.42f, NoseEnd = 0.25f, Chin = 0.17f,
            Face = [new(2.2f, 0.62f, 0.42f, 0.28f, 0.22f), new(7.0f, 0.62f, 0.5f, 0.30f, 0.12f)],
            Tail = [new(-0.86f, 0.74f, 0.035f, 0.020f, 0.040f), new(-0.925f, 0.66f, 0.022f, 0.014f, 0.028f), new(-0.94f, 0.54f, 0.018f, 0.010f, 0.022f), new(-0.93f, 0.46f, 0.006f, 0.005f, 0.010f)],
            Fore = new(new(0.46f, 0.50f), new(0.41f, 0.30f), new(0.44f, 0.165f), new(0.435f, 0.055f), new(0.455f, 0), 0.215f, 0.235f, PillarFore) { Muscle = 1.05f, Bone = 0.92f },
            Hind = new(new(-0.58f, 0.52f), new(-0.49f, 0.31f), new(-0.62f, 0.175f), new(-0.60f, 0.055f), new(-0.58f, 0), 0.205f, 0.225f, PillarHind) { Muscle = 1.0f, Bone = 0.92f },
            Foot = Foot.Pillar, Toe = new(0.1f, 0.040f, 0.032f), Nails = 4, Skin = KitMaterial.Skin, NeckSkin = KitMaterial.Skin, HeadSkin = KitMaterial.Skin, LegSkin = KitMaterial.Skin, TailSkin = KitMaterial.Skin, Hair = 0.7f,
            Pace = Pace.Trot, Heavy = true, Walk = 1.25f, Run = 2.4f, WalkLift = 0.05f, RunLift = 0.08f, ToeOff = 0.4f, LieDrop = 0.17f, LieThick = 0.07f, FeedHead = 0.20f, FeedMost = 1.2f, NeckJoin = 0.24f, Join = 0.08f, Curious = 0.35f, TailRun = 0.3f, EarsBack = 0.1f, LieBow = -0.10f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.86f, Swim = 0.9f, SwimBow = 0.14f, SwimHead = 0.20f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.90f), Belly = Tint.Mix(side, pink, 0.65f), Neck = side, Throat = Tint.Mix(side, pink, 0.75f), Crown = side, Cheek = Tint.Mix(side, pink, 0.22f), Muzzle = Tint.Mix(side, pink, 0.22f), Nose = Tint.Mix(side, pink, 0.15f), Pad = 0.8f, Chin = Tint.Mix(side, pink, 0.8f),
                Upper = side, Lower = Tint.Mix(side, pink, 0.2f), Inner = Tint.Mix(side, pink, 0.7f), Rump = side, Tail = side, Ear = Tint.Mix(side, pink, 0.2f), EarIn = pink, Foot = Tint.Rgb(0.30f, 0.25f, 0.24f),
                More = (p, c) =>
                {
                    // Folds of the neck, and the pink around the eye.
                    if (p.Kind == Kind.Neck && p.Phi > 0.8f) return Tint.Mix(c, pink, 0.4f * Ease(MathF.Sin(p.S * 30) * 2 - 0.8f));
                    if (p.Kind == Kind.Head && MathF.Abs(p.S * 8 - 2.3f) < 0.6f && MathF.Abs(p.Phi - 0.75f) < 0.35f) return Tint.Mix(c, pink, 0.45f);
                    return c;
                }
            },
            Dress = b =>
            {
                b.Eyes(0.25f, 0.70f, 0.0195f, Tint.Mix(side, pink, 0.5f));
                b.Ears(0.06f, 0.55f, 0.085f, new(0.55f, 0.85f, -0.1f), new(0.6f, 0.05f, 1), [0.30f, 0.42f, 0.44f, 0.32f, 0.10f], skin: KitMaterial.Skin);
                b.Snout(new(0.95f, 0.55f, 0.022f, 0.011f), [new(0.52f, 1.85f), new(0.66f, 2.05f), new(0.80f, 2.05f), new(0.92f, 1.95f), new(0.99f, 1.9f)], 0.006f);
            }
        };
        return who == 3 ? Young(f, 0.62f, 0.85f, 1.05f) : f with { Size = who == 1 ? 1.50f : 1.38f };
    }

    private static Form Tapir(int who)
    {
        bool calf = who == 3;
        uint black = calf ? Tint.Rgb(0.30f, 0.21f, 0.15f) : who == 2 ? Tint.Rgb(0.24f, 0.20f, 0.18f) : Tint.Rgb(0.17f, 0.15f, 0.145f), white = calf ? Tint.Rgb(0.88f, 0.76f, 0.58f) : who == 2 ? Tint.Rgb(0.74f, 0.70f, 0.65f) : Tint.Rgb(0.84f, 0.82f, 0.79f);
        Form f = new()
        {
            Size = 1.0f,
            Trunk =
            [
                new(-0.63f, 0.70f, 0.49f, 0.08f), new(-0.56f, 0.88f, 0.36f, 0.160f), new(-0.41f, 1.0f, 0.295f, 0.205f), new(-0.17f, 1.015f, 0.270f, 0.225f),
                new(0.08f, 0.985f, 0.265f, 0.230f), new(0.26f, 0.975f, 0.280f, 0.205f), new(0.40f, 0.950f, 0.310f, 0.175f), new(0.52f, 0.870f, 0.380f, 0.140f),
                new(0.60f, 0.76f, 0.49f, 0.08f)
            ],
            Neck =
            [
                new(0.40f, 0.70f, 0.22f, 0.25f, 0.150f), new(0.53f, 0.78f, 0.200f, 0.215f, 0.135f), new(0.65f, 0.855f, 0.170f, 0.180f, 0.118f), new(0.74f, 0.905f, 0.12f, 0.13f, 0.095f)
            ],
            // The nose hangs over the lips like a finger.
            Head =
            [
                new(-0.05f, 0.170f, -0.170f, 0.145f), new(0.09f, 0.225f, -0.205f, 0.175f), new(0.23f, 0.215f, -0.225f, 0.180f), new(0.37f, 0.165f, -0.220f, 0.155f),
                new(0.51f, 0.120f, -0.200f, 0.120f), new(0.65f, 0.095f, -0.180f, 0.098f), new(0.79f, 0.070f, -0.165f, 0.084f), new(0.91f, 0.030f, -0.145f, 0.070f),
                new(1.0f, -0.030f, -0.165f, 0.058f), new(1.07f, -0.105f, -0.205f, 0.046f)
            ],
            HeadLong = 0.44f, HeadDown = 0.46f, NoseEnd = 0.3f, Chin = 0.05f,
            Tail = [new(-0.61f, 0.70f, 0.025f, 0.020f, 0.030f), new(-0.65f, 0.65f, 0.018f, 0.014f, 0.022f), new(-0.665f, 0.60f, 0.006f, 0.006f, 0.008f)],
            Fore = new(new(0.34f, 0.68f), new(0.29f, 0.40f), new(0.32f, 0.225f), new(0.315f, 0.070f), new(0.35f, 0), 0.105f, 0.130f, HoofFore) { Muscle = 1.15f, Bone = 1.45f },
            Hind = new(new(-0.42f, 0.70f), new(-0.33f, 0.44f), new(-0.51f, 0.265f), new(-0.48f, 0.075f), new(-0.44f, 0), 0.105f, 0.130f, HoofHind) { Muscle = 1.10f, Bone = 1.40f },
            Foot = Foot.Cloven, Toe = new(0.085f, 0.092f, 0.050f), Dewclaws = true, TrunkRings = calf ? [] : [5.05f], TrunkSeams = calf ? [0.40f, 0.55f, 0.85f, 1.0f, 1.35f, 1.5f, 1.85f, 2.0f] : [2.35f], Hair = 1.3f,
            Heavy = true, Walk = 1.05f, Run = 2.1f, RunLift = 0.12f, LieDrop = 0.255f, FeedHead = 0.30f, FeedMost = 1.9f, NeckJoin = 0.15f, Curious = 0.6f,
            Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run, Motion.Lie, Motion.Swim], Float = 0.80f, Swim = 1.0f, SwimBow = 0.10f, SwimHead = 0.30f,
            Coat = new Coat
            {
                Side = black, Back = black, Belly = black, Neck = black, Throat = Tint.Scale(black, 1.15f), Crown = black, Cheek = Tint.Scale(black, 1.1f), Muzzle = Tint.Scale(black, 1.2f), Nose = Tint.Rgb(0.34f, 0.28f, 0.27f), Chin = Tint.Scale(black, 1.3f), Upper = black, Lower = black, Inner = black,
                Rump = calf ? black : white, Tail = calf ? black : white, Ear = black, EarIn = Tint.Scale(black, 1.6f), Foot = Tint.Rgb(0.28f, 0.25f, 0.23f),
                // A white blanket from behind the shoulders over the rump; the calf is striped and dotted like a melon.
                More = (p, c) => p.Kind != Kind.Trunk ? calf && p.Kind is Kind.Fore or Kind.Hind && p.At is > 0.6f and < 3 && MathF.Sin(p.At * 17 + p.Phi * 3) > 0.45f ? white : c
                    : calf ? (p.Phi is > 0.40f and < 0.55f or > 0.85f and < 1.0f or > 1.35f and < 1.5f or > 1.85f and < 2.0f) && MathF.Sin(p.P.Z * 60) > -0.75f ? white : c
                    : p.S * 8 < 5.05f && p.Phi < 2.35f ? Tint.Scale(white, 0.94f + 0.06f * MathF.Sin(p.Phi * 3)) : c
            },
            Dress = b =>
            {
                b.Eyes(0.30f, 1.05f, 0.0110f, Tint.Scale(black, 1.4f));
                b.Ears(0.07f, 0.80f, 0.120f, new(0.62f, 0.85f, -0.15f), new(0.45f, 0.05f, 1), [0.28f, 0.37f, 0.38f, 0.28f, 0.10f], white);
                b.Snout(new(1.0f, 1.15f, 0.0075f, 0.0045f), [new(0.62f, 1.95f), new(0.72f, 2.0f), new(0.82f, 2.1f), new(0.90f, 2.3f)], 0.0022f);
            }
        };
        return calf ? Young(f, 0.50f, 0.9f, 1.10f) : f with { Size = who == 1 ? 0.98f : 1.04f };
    }
}
