using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Baboon and gorilla.</summary>
internal static partial class Mammals
{
    private static Form Baboon(int who)
    {
        bool male = who == 1;
        uint side = who switch { 1 => Tint.Rgb(0.54f, 0.47f, 0.33f), 2 => Tint.Rgb(0.62f, 0.51f, 0.34f), 3 => Tint.Rgb(0.34f, 0.27f, 0.21f), _ => Tint.Rgb(0.57f, 0.48f, 0.33f) };
        uint skin = who == 3 ? Tint.Rgb(0.66f, 0.46f, 0.40f) : Tint.Rgb(0.22f, 0.185f, 0.18f), bare = Tint.Rgb(0.62f, 0.38f, 0.36f);
        Form f = new()
        {
            Size = 0.70f,
            Trunk =
            [
                new(-0.49f, 0.74f, 0.56f, 0.07f), new(-0.43f, 0.835f, 0.48f, 0.115f), new(-0.31f, 0.885f, 0.435f, 0.135f), new(-0.12f, 0.905f, 0.42f, 0.135f),
                new(0.07f, 0.945f, 0.40f, 0.150f), new(0.22f, 0.985f, 0.40f, 0.155f), new(0.33f, 1.0f, 0.42f, 0.142f), new(0.43f, 0.95f, 0.49f, 0.115f),
                new(0.50f, 0.85f, 0.59f, 0.07f)
            ],
            Neck =
            [
                new(0.31f, 0.81f, 0.17f, 0.19f, 0.130f), new(0.43f, 0.90f, 0.160f, 0.170f, 0.125f), new(0.53f, 0.985f, 0.135f, 0.145f, 0.110f), new(0.61f, 1.05f, 0.085f, 0.095f, 0.085f)
            ],
            // A brow that hangs over the eyes, and before it the long, flat muzzle of a dog.
            Head =
            [
                new(-0.08f, 0.190f, -0.16f, 0.17f), new(0.06f, 0.270f, -0.21f, 0.215f), new(0.20f, 0.285f, -0.23f, 0.225f), new(0.32f, 0.240f, -0.23f, 0.200f),
                new(0.41f, 0.130f, -0.22f, 0.145f), new(0.56f, 0.095f, -0.205f, 0.120f), new(0.72f, 0.095f, -0.190f, 0.118f), new(0.88f, 0.095f, -0.165f, 0.110f),
                new(1.0f, 0.065f, -0.110f, 0.080f)
            ],
            HeadLong = 0.38f, HeadDown = 0.48f, NoseEnd = 0.35f,
            // Up from the rump, and then it falls as if it were broken.
            Tail =
            [
                new(-0.465f, 0.78f, 0.026f, 0.026f, 0.026f), new(-0.57f, 0.87f, 0.022f, 0.022f, 0.022f), new(-0.665f, 0.865f, 0.020f, 0.020f, 0.020f), new(-0.725f, 0.74f, 0.018f, 0.018f, 0.018f),
                new(-0.745f, 0.54f, 0.016f, 0.016f, 0.016f), new(-0.74f, 0.36f, 0.018f, 0.018f, 0.018f)
            ],
            Fore = new(new(0.29f, 0.80f), new(0.245f, 0.50f), new(0.285f, 0.135f), new(0.31f, 0.045f), new(0.375f, 0.028f), 0.090f, 0.100f, PawFore) { Muscle = 1.05f, Bone = 1.05f },
            Hind = new(new(-0.33f, 0.72f), new(-0.215f, 0.45f), new(-0.405f, 0.135f), new(-0.345f, 0.045f), new(-0.255f, 0.028f), 0.085f, 0.100f, PawHind) { Muscle = 1.02f, Bone = 1.10f },
            Foot = Foot.Hand, Toe = new(0.078f, 0.019f, 0.020f), Paws = true, Pace = Pace.Gallop, Walk = 0.85f, Run = 2.0f, RunLift = 0.15f, Hair = 1.5f, Shag = 0.05f, NeckShag = 0.07f, TailRun = 0.3f, TailWalk = 0, TailSwing = 0.4f, FeedHead = 0.45f, FeedMost = 1.9f,
            Curious = 1.0f, RunBow = -0.20f, Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run], Join = 0.055f,
            Coat = new Coat
            {
                Side = side, Back = Tint.Scale(side, 0.80f), Belly = Tint.Mix(side, Tint.Rgb(0.74f, 0.66f, 0.54f), 0.4f), Neck = side, Throat = Tint.Mix(side, Tint.Rgb(0.74f, 0.66f, 0.54f), 0.3f), Crown = Tint.Scale(side, 0.85f), Cheek = Tint.Mix(side, Tint.Rgb(0.72f, 0.66f, 0.54f), 0.35f),
                Muzzle = skin, Chin = skin, Nose = Tint.Scale(skin, 0.7f), Upper = side, Lower = Tint.Mix(side, skin, 0.45f), Sock = 2.0f, Tail = side, Rump = side, Ear = skin, EarIn = skin, Foot = skin, Iris = Tint.Rgb(0.46f, 0.28f, 0.10f),
                More = (p, c) => p.Kind == Kind.Head && p.S is > 0.27f and < 0.985f && p.Phi < 2.2f && (p.S > 0.44f || p.Phi is > 0.35f and < 1.25f) ? skin
                    : p.Kind == Kind.Trunk && p.S < 0.06f && p.Phi is > 1.1f and < 2.6f && who != 3 ? bare : c
            },
            Dress = b =>
            {
                b.Eyes(0.385f, 0.70f, 0.0085f, skin, 1.2f);
                b.Ears(0.13f, 1.30f, 0.055f, new(0.90f, 0.15f, -0.25f), new(0.35f, 0.1f, 1), RoundEar, skin: KitMaterial.Skin);
                b.Snout(new(1.0f, 0.55f, 0.0060f, 0.0042f), [new(0.52f, 1.85f), new(0.66f, 1.95f), new(0.80f, 1.95f), new(0.92f, 1.95f), new(0.99f, 2.0f)], 0.0020f, Tint.Rgb(0.09f, 0.075f, 0.07f));
                if (who == 3) return;
                // The cape of a grown male, a ruff for the rest.
                float k = male ? 1 : 0.55f;
                b.Mane(b.Neck, new(1.3f, 3.9f), new(0.15f, 2.5f), 4, 5, 0.19f * k, 0.065f, new(1, 0.35f, 0.35f), (u, _) => Tint.Mix(Tint.Scale(side, 0.85f), Tint.Mix(side, Tint.Rgb(0.78f, 0.72f, 0.60f), 0.4f), u), 0.4f);
                if (male) b.Mane(b.Trunk, new(5.0f, 7.4f), new(0.15f, 1.6f), 3, 5, 0.20f, 0.08f, new(1, 0.42f, 0.45f), (_, _) => Tint.Scale(side, 0.9f), 0.4f);
                b.Mane(b.Head, new(0.8f, 2.4f), new(1.2f, 2.1f), 2, 2, 0.10f * k, 0.045f, new(1, 0.4f, 0.1f), (_, _) => Tint.Mix(side, Tint.Rgb(0.78f, 0.72f, 0.60f), 0.4f), 0.3f);
            }
        };
        return who == 3 ? Young(f, 0.34f, 0.72f, 1.25f) : f with { Size = male ? 0.72f : 0.58f };
    }

    private static readonly Shank[] ApeArm =
    [
        new(0, 0.11f, 0.12f, 0.06f), new(0.4f, 0.115f, 0.125f, 0.095f), new(1, 0.080f, 0.088f, 0.075f), new(1.35f, 0.082f, 0.082f, 0.074f), new(1.75f, 0.060f, 0.060f, 0.056f),
        new(2, 0.050f, 0.050f, 0.052f), new(2.5f, 0.048f, 0.046f, 0.064f), new(3, 0.050f, 0.044f, 0.072f), new(4, 0.030f, 0.040f, 0.066f)
    ];

    private static readonly Shank[] ApeLeg =
    [
        new(0, 0.13f, 0.13f, 0.06f), new(0.5f, 0.135f, 0.140f, 0.110f), new(1, 0.095f, 0.110f, 0.088f), new(1.4f, 0.068f, 0.080f, 0.064f), new(1.8f, 0.050f, 0.055f, 0.050f),
        new(2.05f, 0.046f, 0.052f, 0.052f), new(2.5f, 0.045f, 0.042f, 0.056f), new(3, 0.042f, 0.040f, 0.064f), new(4, 0.026f, 0.026f, 0.062f)
    ];

    private static Form Gorilla(int who)
    {
        bool silver = who == 1;
        uint side = who == 2 ? Tint.Rgb(0.33f, 0.26f, 0.22f) : Tint.Rgb(0.26f, 0.235f, 0.225f), grey = Tint.Rgb(0.72f, 0.70f, 0.67f), skin = Tint.Rgb(0.17f, 0.155f, 0.15f);
        Form f = new()
        {
            Size = 1.15f,
            Trunk =
            [
                new(-0.47f, 0.54f, 0.31f, 0.10f), new(-0.41f, 0.66f, 0.245f, 0.175f), new(-0.28f, 0.75f, 0.225f, 0.215f), new(-0.10f, 0.83f, 0.250f, 0.230f),
                new(0.08f, 0.92f, 0.300f, 0.245f), new(0.22f, 0.985f, 0.360f, 0.250f), new(0.33f, 1.0f, 0.430f, 0.220f), new(0.42f, 0.95f, 0.530f, 0.165f),
                new(0.48f, 0.86f, 0.630f, 0.09f)
            ],
            Neck =
            [
                new(0.29f, 0.82f, 0.19f, 0.21f, 0.170f), new(0.38f, 0.885f, 0.180f, 0.190f, 0.155f), new(0.46f, 0.94f, 0.160f, 0.165f, 0.140f), new(0.52f, 0.975f, 0.115f, 0.125f, 0.115f)
            ],
            // A ridge of a skull, a heavy brow, a flat face.
            Head =
            [
                new(-0.18f, 0.40f, -0.22f, 0.29f, 1.3f), new(0.02f, 0.565f, -0.33f, 0.39f, 1.35f), new(0.20f, 0.590f, -0.40f, 0.425f, 1.3f), new(0.38f, 0.500f, -0.44f, 0.420f, 1.1f),
                new(0.50f, 0.380f, -0.45f, 0.400f, 0.9f), new(0.60f, 0.215f, -0.455f, 0.340f), new(0.74f, 0.165f, -0.45f, 0.315f), new(0.89f, 0.150f, -0.40f, 0.300f),
                new(1.0f, 0.095f, -0.28f, 0.230f)
            ],
            HeadLong = 0.265f, HeadDown = 0.52f, NoseEnd = 0.25f, Chin = 0.08f,
            Fore = new(new(0.27f, 0.82f), new(0.215f, 0.51f), new(0.265f, 0.150f), new(0.285f, 0.052f), new(0.255f, 0.032f), 0.190f, 0.215f, ApeArm) { Muscle = 1.08f, Bone = 1.0f },
            Hind = new(new(-0.32f, 0.55f), new(-0.175f, 0.36f), new(-0.335f, 0.105f), new(-0.225f, 0.045f), new(-0.105f, 0.027f), 0.135f, 0.165f, ApeLeg),
            Foot = Foot.Pillar, Nails = 0, Paws = true, Heavy = true, Pace = Pace.Gallop, Walk = 1.05f, Run = 2.0f, WalkLift = 0.05f, RunLift = 0.10f, ToeOff = 0.4f, Hair = 1.0f, Shag = 0.06f, NeckShag = 0.06f, NeckJoin = 0.15f, Join = 0.07f,
            FeedHead = 0.20f, FeedMost = 1.3f, Curious = 0.8f, RunBow = -0.10f, WalkBow = -0.05f, Can = [Motion.Stand, Motion.Feed, Motion.Walk, Motion.Run],
            Coat = new Coat
            {
                Side = side, Back = silver ? grey : Tint.Scale(side, 0.9f), Belly = Tint.Scale(side, 0.9f), Neck = side, Throat = side, Crown = silver ? Tint.Mix(side, Tint.Rgb(0.38f, 0.24f, 0.16f), 0.5f) : side, Cheek = side, Muzzle = skin, Nose = skin, Pad = 4, Chin = skin, Upper = side, Lower = skin, Sock = 2.2f,
                Inner = side, Rump = silver ? Tint.Mix(side, grey, 0.4f) : side, Ear = skin, EarIn = skin, Foot = skin, Iris = Tint.Rgb(0.34f, 0.19f, 0.08f),
                More = (p, c) => p.Kind switch
                {
                    // Silver from the small of the back to the thighs; the shoulders stay black.
                    Kind.Trunk when silver => Tint.Mix(side, c, Ease((0.72f - p.S) / 0.22f)),
                    Kind.Neck => side,
                    Kind.Hind when silver && p.At < 1.2f && p.Out > -0.3f => Tint.Mix(c, grey, 0.35f * Ease((1.2f - p.At) / 0.6f)),
                    Kind.Head => p.S > 0.42f && p.Phi < 2.7f && (p.S > 0.58f || p.Phi < 1.6f) ? skin : c,
                    _ => c
                }
            },
            Dress = b =>
            {
                b.Eyes(0.615f, 0.72f, 0.0105f, skin, 1.4f);
                b.Ears(0.22f, 1.45f, 0.055f, new(0.95f, 0.10f, -0.25f), new(0.35f, 0.1f, 1), RoundEar, skin: KitMaterial.Skin);
                b.Snout(new(0.98f, 0.55f, 0.0110f, 0.0085f), [new(0.80f, 1.75f), new(0.89f, 1.85f), new(0.97f, 1.9f), new(1.0f, 2.0f)], 0.0028f, Tint.Rgb(0.05f, 0.045f, 0.045f));
                if (b.Lod > 0) return;
                float h = b.Size;
                for (int leg = 0; leg < 4; leg++)
                {
                    bool hind = leg < 2;
                    Row row = (Row)((int)Row.HindLeft + leg);
                    Vector3[] j = b.Rig.Rest[(int)row]!;
                    float left = (leg & 1) == 0 ? 1 : -1;
                    for (int i = 0; i < 4; i++)
                    {
                        float u = (i - 1.5f) / 1.5f;
                        // Fingers bent under so that it goes on the knuckles; toes ahead, the great one apart.
                        if (hind)
                        {
                            Vector3 at = new(j[4].X + u * 0.044f * h, 0.024f * h, j[4].Z - 0.02f * h);
                            b.Stick(row, 3.8f, [at, at + new Vector3(u * 0.01f, -0.002f, 0.055f - 0.012f * u * u) * h], [0.021f * h, 0.018f * h], 5, _ => skin, start: 0.5f, end: 0.8f);
                        }
                        else
                        {
                            Vector3 at = new(j[3].X + u * 0.050f * h, 0.060f * h, j[3].Z + 0.030f * h);
                            b.Stick(row, 3.0f, [at, at + new Vector3(0, -0.032f, 0.012f) * h, at + new Vector3(0, -0.036f, -0.045f) * h], [0.021f * h, 0.022f * h, 0.018f * h], 5, _ => skin, start: 0.6f, end: 0.6f);
                        }
                    }
                    Vector3 root = hind ? new(j[3].X - left * 0.055f * h, 0.026f * h, j[3].Z + 0.02f * h) : new(j[2].X - left * 0.045f * h, 0.095f * h, j[2].Z + 0.02f * h);
                    b.Stick(row, hind ? 3 : 2.5f, [root, root + (hind ? new Vector3(-left * 0.035f, -0.004f, 0.055f) : new Vector3(-left * 0.012f, -0.045f, 0.025f)) * h], [0.024f * h, 0.018f * h], 5, _ => skin, start: 0.6f, end: 0.8f);
                }
                b.Mane(b.Legs[2], new(1.4f, 3.6f), new(1.6f, 3.1f), 4, 2, 0.10f, 0.07f, new(-0.7f, 0.18f, 0.8f), (_, _) => side, 0.1f);
                b.Mane(b.Legs[3], new(1.4f, 3.6f), new(1.6f, 3.1f), 4, 2, 0.10f, 0.07f, new(-0.7f, 0.18f, 0.8f), (_, _) => side, 0.1f);
            }
        };
        return who == 3 ? Young(f, 0.50f, 0.85f, 1.25f) : f with { Size = silver ? 1.18f : 0.95f };
    }
}
