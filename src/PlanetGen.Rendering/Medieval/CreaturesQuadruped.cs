using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Horses, mules, cattle and sheep. They are one construction, a barrel, a neck, a head and four jointed
/// legs, with a table of measurements each. The silhouette lives in those tables: a horse is told
/// from an ox by the height of its neck and the depth of its brisket, not by its triangles.
///
/// All measurements are for the animal standing square, metres, feet at y = 0, nose towards +Z.
/// </summary>
internal static class Quadrupeds
{
    /// <summary>A cross-section of the barrel. It is drawn up to detail level <c>Lod</c>.</summary>
    private readonly record struct Slice(float Z, float Top, float Bottom, float Half, int Lod);

    /// <summary>A cross-section of the neck, head or tail: where its middle is and how thick it is there.</summary>
    private readonly record struct Bulk(float Z, float Y, float High, float Wide, int Lod);

    /// <summary>
    /// A leg from the side: the joints as (z, y). Root is inside the body, Upper is the elbow or stifle,
    /// Middle the knee or hock, Lower the fetlock.
    /// </summary>
    private sealed record LegForm(
        Vector2 Root, Vector2 Upper, Vector2 Middle, Vector2 Lower, float HoofZ, float X,
        Vector2 RootSize, Vector2 UpperSize, Vector2 MiddleSize, Vector2 LowerSize, Vector2 HoofSize, float Follow);

    private sealed record Form
    {
        public required Slice[] Body;
        public required Bulk[] Neck, Head, Tail;
        public required LegForm Fore, Hind;
        /// <summary>Below 1 the barrel is squarer than an ellipse.</summary>
        public float Power = 0.88f;
        public float WalkStride, TrotStride;
        public float Withers;
        public float EarLength = 0.13f, EarSide = 0.05f, EarOut = 0.25f;
        public bool Mane = true, Horns, Udder, Fleece;
        public float HornSpan = 1;
        /// <summary>Where the rider or the load sits.</summary>
        public float SeatZ = 0.02f;
    }

    private static readonly Form Horse = new()
    {
        Withers = 1.55f, WalkStride = 1.75f, TrotStride = 2.6f,
        Body =
        [
            new(-0.83f, 1.34f, 1.08f, 0.08f, 0), new(-0.76f, 1.46f, 0.92f, 0.21f, 1),
            new(-0.56f, 1.545f, 0.84f, 0.275f, 0),
            new(-0.30f, 1.50f, 0.83f, 0.265f, 1), new(-0.04f, 1.445f, 0.75f, 0.290f, 0),
            new(0.22f, 1.475f, 0.72f, 0.285f, 1),
            new(0.42f, 1.555f, 0.76f, 0.245f, 1), new(0.61f, 1.45f, 0.83f, 0.210f, 0),
            new(0.735f, 1.29f, 0.92f, 0.135f, 1),
            new(0.785f, 1.18f, 1.00f, 0.065f, 0)
        ],
        Neck = [new(0.39f, 1.20f, 0.325f, 0.155f, 1), new(0.66f, 1.43f, 0.225f, 0.110f, 0),
                new(0.87f, 1.63f, 0.160f, 0.083f, 0), new(1.00f, 1.80f, 0.120f, 0.072f, 1)],
        Head =
        [
            new(0.955f, 1.885f, 0.070f, 0.066f, 1), new(1.075f, 1.765f, 0.130f, 0.098f, 1),
            new(1.21f, 1.605f, 0.092f, 0.074f, 0),
            new(1.33f, 1.465f, 0.070f, 0.060f, 0), new(1.385f, 1.395f, 0.050f, 0.050f, 1)
        ],
        Tail = [new(-0.78f, 1.39f, 0.035f, 0.035f, 1), new(-0.90f, 1.31f, 0.050f, 0.045f, 0),
                new(-0.965f, 1.05f, 0.075f, 0.060f, 1), new(-0.96f, 0.74f, 0.070f, 0.055f, 0),
                new(-0.93f, 0.50f, 0.018f, 0.018f, 1)],
        Fore = new(new(0.40f, 1.12f), new(0.42f, 0.86f), new(0.455f, 0.485f), new(0.425f, 0.145f), 0.46f, 0.135f,
                   new(0.075f, 0.17f), new(0.068f, 0.098f), new(0.046f, 0.053f),
                   new(0.037f, 0.042f), new(0.054f, 0.063f), 0.30f),
        Hind = new(new(-0.53f, 1.18f), new(-0.45f, 0.92f), new(-0.72f, 0.54f), new(-0.655f, 0.145f), -0.61f, 0.140f,
                   new(0.105f, 0.23f), new(0.092f, 0.155f), new(0.044f, 0.068f),
                   new(0.037f, 0.042f), new(0.054f, 0.063f), 0.38f)
    };

    private static readonly Form Draught = Horse with
    {
        WalkStride = 1.65f, TrotStride = 2.3f,
        Body = [.. Horse.Body.Select(s => s with { Half = s.Half * 1.17f, Bottom = s.Bottom - 0.035f })],
        Neck = [.. Horse.Neck.Select(b => b with { High = b.High * 1.12f,
                                                   Wide = b.Wide * 1.22f, Y = b.Y - 0.02f - (b.Z - 0.3f) * 0.10f })],
        Head = [.. Horse.Head.Select(b => b with { High = b.High * 1.08f, Wide = b.Wide * 1.10f, Y = b.Y - 0.09f })],
        Fore = Horse.Fore with { UpperSize = new(0.082f, 0.115f), MiddleSize = new(0.058f, 0.066f),
                                 LowerSize = new(0.054f, 0.062f), HoofSize = new(0.072f, 0.082f), X = 0.155f },
        Hind = Horse.Hind with { UpperSize = new(0.110f, 0.175f), MiddleSize = new(0.056f, 0.080f),
                                 LowerSize = new(0.054f, 0.062f), HoofSize = new(0.072f, 0.082f), X = 0.160f }
    };

    private static readonly Form MuleForm = Horse with
    {
        WalkStride = 1.5f, TrotStride = 2.1f, EarLength = 0.25f, EarOut = 0.35f,
        Neck = [.. Horse.Neck.Select(b => b with { High = b.High * 0.90f, Y = b.Y - (b.Z - 0.3f) * 0.12f })],
        Head = [.. Horse.Head.Select(b => b with { High = b.High * 1.04f, Y = b.Y - 0.085f })],
        Tail = [new(-0.78f, 1.36f, 0.030f, 0.030f, 1), new(-0.88f, 1.20f, 0.022f, 0.022f, 0),
                new(-0.90f, 0.95f, 0.022f, 0.022f, 1), new(-0.90f, 0.75f, 0.050f, 0.045f, 0),
                new(-0.89f, 0.55f, 0.012f, 0.012f, 1)]
    };

    private static readonly Form OxForm = new()
    {
        Withers = 1.45f, WalkStride = 1.35f, TrotStride = 1.9f, Power = 0.80f, Mane = false, Horns = true,
        EarLength = 0.15f, EarSide = 0.10f, EarOut = 1.45f,
        Body =
        [
            new(-0.90f, 1.30f, 1.02f, 0.10f, 0), new(-0.83f, 1.41f, 0.82f, 0.235f, 1),
            new(-0.60f, 1.455f, 0.70f, 0.310f, 0),
            new(-0.26f, 1.41f, 0.62f, 0.335f, 1), new(0.10f, 1.41f, 0.56f, 0.345f, 0),
            new(0.36f, 1.50f, 0.54f, 0.315f, 1),
            new(0.60f, 1.45f, 0.54f, 0.250f, 0), new(0.77f, 1.28f, 0.64f, 0.155f, 1),
            new(0.83f, 1.14f, 0.74f, 0.080f, 0)
        ],
        Neck = [new(0.46f, 1.10f, 0.36f, 0.185f, 1), new(0.80f, 1.17f, 0.265f, 0.145f, 0),
                new(1.02f, 1.25f, 0.175f, 0.115f, 1)],
        Head =
        [
            new(1.02f, 1.365f, 0.075f, 0.105f, 1), new(1.125f, 1.255f, 0.150f, 0.122f, 1),
            new(1.27f, 1.075f, 0.105f, 0.088f, 0),
            new(1.375f, 0.945f, 0.085f, 0.080f, 0), new(1.415f, 0.885f, 0.062f, 0.068f, 1)
        ],
        Tail = [new(-0.86f, 1.38f, 0.030f, 0.030f, 1), new(-0.95f, 1.26f, 0.022f, 0.022f, 0),
                new(-0.965f, 0.90f, 0.018f, 0.018f, 1), new(-0.96f, 0.66f, 0.045f, 0.045f, 0),
                new(-0.955f, 0.48f, 0.012f, 0.012f, 1)],
        Fore = new(new(0.38f, 1.00f), new(0.40f, 0.70f), new(0.425f, 0.40f), new(0.395f, 0.135f), 0.42f, 0.175f,
                   new(0.095f, 0.19f), new(0.088f, 0.120f), new(0.060f, 0.066f),
                   new(0.047f, 0.052f), new(0.062f, 0.070f), 0.28f),
        Hind = new(new(-0.58f, 1.10f), new(-0.47f, 0.82f), new(-0.75f, 0.49f), new(-0.695f, 0.135f), -0.655f, 0.180f,
                   new(0.120f, 0.25f), new(0.105f, 0.165f), new(0.052f, 0.078f),
                   new(0.047f, 0.052f), new(0.062f, 0.070f), 0.36f)
    };

    private static readonly Form CowForm = OxForm with
    {
        HornSpan = 0.62f, Udder = true,
        Body = [.. OxForm.Body.Select(s => s with { Half = s.Half * 0.92f,
            Top = s.Top - (s.Z > 0.2f ? 0.06f : 0), Bottom = s.Bottom + (s.Z > 0.3f ? 0.07f : 0.02f) })],
        Neck = [.. OxForm.Neck.Select(b => b with { High = b.High * 0.80f, Wide = b.Wide * 0.78f, Y = b.Y + 0.03f })],
        Head = [.. OxForm.Head.Select(b => b with { High = b.High * 0.90f, Wide = b.Wide * 0.88f, Y = b.Y + 0.03f })],
        Fore = OxForm.Fore with { UpperSize = new(0.070f, 0.095f), MiddleSize = new(0.050f, 0.055f),
                                  LowerSize = new(0.040f, 0.045f), X = 0.150f },
        Hind = OxForm.Hind with { MiddleSize = new(0.045f, 0.070f), LowerSize = new(0.040f, 0.045f) }
    };

    private static readonly Form SheepForm = new()
    {
        Withers = 0.70f, WalkStride = 0.72f, TrotStride = 1.15f, Power = 0.85f, Mane = false, Fleece = true,
        EarLength = 0.095f, EarSide = 0.040f, EarOut = 1.75f, SeatZ = 0,
        Body =
        [
            new(-0.46f, 0.59f, 0.42f, 0.080f, 1), new(-0.38f, 0.69f, 0.31f, 0.170f, 0),
            new(-0.18f, 0.725f, 0.255f, 0.215f, 1),
            new(0.08f, 0.715f, 0.250f, 0.220f, 0), new(0.28f, 0.715f, 0.285f, 0.195f, 1),
            new(0.42f, 0.645f, 0.380f, 0.115f, 1)
        ],
        // A sheep carries its head low and forward, on a neck that is mostly wool.
        Neck = [new(0.24f, 0.54f, 0.165f, 0.145f, 1), new(0.42f, 0.615f, 0.135f, 0.118f, 0),
                new(0.505f, 0.675f, 0.098f, 0.086f, 1)],
        Head = [new(0.485f, 0.735f, 0.045f, 0.046f, 1), new(0.555f, 0.695f, 0.068f, 0.055f, 1),
                new(0.640f, 0.610f, 0.045f, 0.040f, 0), new(0.690f, 0.555f, 0.028f, 0.030f, 1)],
        Tail = [new(-0.43f, 0.60f, 0.035f, 0.035f, 1), new(-0.50f, 0.50f, 0.045f, 0.045f, 0),
                new(-0.50f, 0.34f, 0.018f, 0.018f, 1)],
        Fore = new(new(0.24f, 0.46f), new(0.245f, 0.335f), new(0.26f, 0.205f), new(0.245f, 0.062f), 0.258f, 0.095f,
                   new(0.045f, 0.060f), new(0.036f, 0.044f), new(0.023f, 0.025f),
                   new(0.019f, 0.021f), new(0.025f, 0.029f), 0.25f),
        Hind = new(new(-0.27f, 0.50f), new(-0.23f, 0.375f), new(-0.355f, 0.235f), new(-0.325f, 0.062f), -0.305f, 0.100f,
                   new(0.055f, 0.090f), new(0.046f, 0.070f), new(0.022f, 0.031f),
                   new(0.019f, 0.021f), new(0.025f, 0.029f), 0.30f)
    };

    private static Form FormOf(AnimalType type) => type switch
    {
        AnimalType.RidingHorse => Horse,
        AnimalType.PackHorse => Horse with { WalkStride = 1.65f, TrotStride = 2.3f },
        AnimalType.DraughtHorse => Draught,
        AnimalType.Mule => MuleForm,
        AnimalType.Ox => OxForm,
        AnimalType.Cow => CowForm,
        _ => SheepForm
    };

    public static float Stride(AnimalType type, Gait gait) => gait switch
    {
        Gait.Stand => 0,
        Gait.Trot => FormOf(type).TrotStride,
        _ => FormOf(type).WalkStride
    };

    public static Vector2 Footprint(AnimalType type) => type switch
    {
        AnimalType.Sheep => new(0.25f, 0.6f),
        AnimalType.PackHorse or AnimalType.Mule => new(0.7f, 1.2f),
        _ => new(0.36f, 1.25f)
    };

    // ---- colour ----

    /// <summary>Coat, the points (legs, mane and tail) and the nose.</summary>
    private readonly record struct Coat(uint Body, uint Points, uint Mane, uint Nose, uint Patch, float Pied);

    private static Coat CoatOf(AnimalType type, ref MoverRng rng)
    {
        uint black = Tint.Rgb(0.14f, 0.12f, 0.11f);
        float d = rng.Next();
        switch (type)
        {
            case AnimalType.Ox:
                uint ox = d < 0.35f ? Tint.Rgb(0.52f, 0.30f, 0.17f) : d < 0.6f ? Tint.Rgb(0.78f, 0.70f, 0.58f)
                    : d < 0.85f ? Tint.Rgb(0.40f, 0.27f, 0.19f) : Tint.Rgb(0.55f, 0.52f, 0.48f);
                return new(ox, Tint.Scale(ox, 0.72f), Tint.Scale(ox, 0.5f), Tint.Rgb(0.30f, 0.23f, 0.20f), ox, 0);
            case AnimalType.Cow:
                uint cow = d < 0.5f ? Tint.Rgb(0.47f, 0.25f, 0.14f) : d < 0.75f
                    ? Tint.Rgb(0.20f, 0.17f, 0.16f) : Tint.Rgb(0.66f, 0.48f, 0.30f);
                return new(cow, Tint.Scale(cow, 0.8f), Tint.Scale(cow, 0.6f),
                           Tint.Rgb(0.55f, 0.40f, 0.34f), Tint.Rgb(0.90f, 0.86f, 0.78f), d < 0.75f ? 0.42f : 0);
            case AnimalType.Sheep:
                uint wool = d < 0.12f ? Tint.Rgb(0.30f, 0.25f, 0.22f)
                    : Tint.Rgb(0.88f - 0.10f * d, 0.84f - 0.11f * d, 0.73f - 0.12f * d);
                uint face = rng.Chance(0.4f) ? Tint.Rgb(0.18f, 0.16f, 0.15f) : Tint.Rgb(0.80f, 0.74f, 0.65f);
                return new(wool, face, wool, Tint.Scale(face, 0.8f), wool, 0);
            case AnimalType.Mule:
                uint mule = d < 0.6f ? Tint.Rgb(0.36f, 0.27f, 0.20f) : Tint.Rgb(0.50f, 0.46f, 0.42f);
                return new(mule, Tint.Scale(mule, 0.55f), black, Tint.Rgb(0.70f, 0.62f, 0.54f), mule, 0);
            default:
                // bay
                if (d < 0.34f)
                    return new(Tint.Rgb(0.46f, 0.25f, 0.13f), black, black, Tint.Rgb(0.20f, 0.14f, 0.12f), 0, 0);
                // chestnut
                if (d < 0.58f)
                    { uint c = Tint.Rgb(0.56f, 0.30f, 0.15f); return new(c,
                        Tint.Scale(c, 0.85f), Tint.Rgb(0.66f, 0.42f, 0.24f), Tint.Scale(c, 0.6f), 0, 0); }
                // black
                if (d < 0.72f) return new(Tint.Rgb(0.20f, 0.17f, 0.16f), black, black, black, 0, 0);
                // grey
                if (d < 0.88f)
                    return new(Tint.Rgb(0.74f, 0.72f, 0.69f), Tint.Rgb(0.42f, 0.41f, 0.41f),
                               Tint.Rgb(0.60f, 0.58f, 0.56f), Tint.Rgb(0.30f, 0.28f, 0.28f), 0, 0);
                // dun
                return new(Tint.Rgb(0.72f, 0.57f, 0.38f), Tint.Rgb(0.25f, 0.19f, 0.15f),
                           black, Tint.Rgb(0.30f, 0.23f, 0.18f), 0, 0);
        }
    }

    // ---- drawing ----

    public static void Draw(MoverMesh m, AnimalType type, int seed, int lod,
                            Gait gait, float phase, RealmColours? ridden = null)
    {
        Form f = FormOf(type);
        var rng = new MoverRng(seed, 0xA41 + (int)type);
        float scale = type switch
        {
            AnimalType.DraughtHorse => 1.04f * rng.Range(0.99f, 1.02f),
            AnimalType.Mule => 0.92f * rng.Range(0.97f, 1.03f),
            AnimalType.Ox => rng.Range(0.99f, 1.02f),
            AnimalType.Cow => 0.93f * rng.Range(0.96f, 1.03f),
            _ => rng.Range(0.96f, 1.03f)
        };
        Coat coat = CoatOf(type, ref rng);
        float stride = Stride(type, gait) / scale;
        float size = f.Withers / 1.55f;

        // The back rises and falls twice in a cycle, once for each pair of legs.
        float beat = MathF.Cos(2 * MathF.Tau * (phase - 3 / 16f));
        float bob = gait switch { Gait.Walk => 0.009f * beat, Gait.Trot => -0.026f * beat - 0.012f, _ => 0 } * size;
        float nod = gait switch { Gait.Walk => 0.045f * MathF.Cos(2 * MathF.Tau * (phase - 0.08f)),
                                  Gait.Trot => 0.05f + 0.012f * beat, _ => 0 };

        m.Push(Matrix4x4.CreateScale(scale));
        if (lod >= 2)
        {
            Far(m, f, coat, stride, gait, phase, bob);
            float top = Sample(f.Body, f.SeatZ, 0).Top;
            if (ridden is not null || type is AnimalType.RidingHorse)
                m.Anchor("seat", new Vector3(0, top + 0.05f + bob, f.SeatZ), Vector3.UnitZ);
            if (type is AnimalType.PackHorse or AnimalType.Mule)
                Vehicles.DrawPack(m, seed, lod, new Vector3(0, top + bob, f.SeatZ), 0.29f);
            m.Pop();
            return;
        }

        Slice[] body = [.. f.Body.Where(s => s.Lod >= lod)];
        int sides = lod == 0 ? 10 : 6;

        // ---- barrel ----
        var hash = new MoverRng(seed, 0xF1EE);
        var rough = new float[body.Length * sides];
        var pied = new bool[body.Length * sides];
        for (int i = 0; i < rough.Length; i++)
        {
            rough[i] = f.Fleece && lod == 0 ? 1 + 0.15f * (hash.Next() - 0.4f) : 1;
        }
        // The white of a pied cow is a few large patches with an edge to them, not a scatter.
        for (int k = 0; k < 4 && coat.Pied > 0; k++)
        {
            float z = hash.Range(-0.75f, 0.65f), around = hash.Range(-0.45f, 0.95f), reach = hash.Range(0.22f, 0.42f);
            for (int i = 0; i < pied.Length; i++)
            {
                float across = i % sides / (float)sides - around;
                across = (across - MathF.Round(across)) * 1.9f;
                float ahead = body[i / sides].Z - z;
                pied[i] |= across * across + ahead * ahead < reach * reach;
            }
        }
        Vector3 OnBody(int r, int c)
        {
            Vector3 p = Surface(body[r], c, sides, f.Power, 1);
            float k = rough[r * sides + c % sides];
            return new Vector3(p.X * k, p.Y + bob + (k - 1) * 0.15f, p.Z);
        }
        uint Shade(int r, int c)
        {
            uint t = pied[r * sides + c % sides] ? coat.Patch : coat.Body;
            float under = MathF.Sin(MathF.Tau * (c % sides) / sides);
            return Tint.Scale(t, under > 0.5f ? 0.72f : under > 0 ? 0.9f : 1);
        }
        KitMaterial skin = f.Fleece ? KitMaterial.Canvas : KitMaterial.Hide;
        m.With(skin);
        m.Sheet(body.Length, sides + 1, OnBody, (r, c) => new Vector2(body[r].Z, c * 1.7f * size / sides),
                Shade, wrap: true);
        var end = new Vector3[sides];
        for (int c = 0; c < sides; c++) end[c] = OnBody(0, c);
        m.Flat(end, coat.Body);
        for (int c = 0; c < sides; c++) end[c] = OnBody(body.Length - 1, sides - 1 - c);
        m.Flat(end, coat.Body);

        // ---- neck, head and tail ----
        var pivot = new Vector3(0, f.Neck[0].Y, f.Neck[0].Z);
        Vector3 Nodded(Vector3 p) => pivot + Limbs.Pitch(p - pivot, nod) + new Vector3(0, bob, 0);
        int round = lod == 0 ? 8 : 4;
        float turn = lod == 0 ? 0 : MathF.PI / 4;
        float fuller = lod == 0 ? 1 : 1.25f;
        Bulk[] neck = [.. f.Neck.Where(b => b.Lod >= lod)], head = [.. f.Head.Where(b => b.Lod >= lod)],
        tail = [.. f.Tail.Where(b => b.Lod >= lod)];
        m.With(skin);
        Limbs.Skin(m, [.. neck.Select(b => Nodded(new(0, b.Y, b.Z)))],
                   [.. neck.Select(b => new Vector2(b.Wide, b.High) * fuller)],
                   [.. neck.Select(_ => coat.Body)], round, capEnd: true, spin: turn);
        m.With(KitMaterial.Hide);
        uint faceTint = f.Fleece ? coat.Points : coat.Body;
        Limbs.Skin(m, [.. head.Select(b => Nodded(new(0, b.Y, b.Z)))],
                   [.. head.Select(b => new Vector2(b.Wide, b.High) * fuller)],
                   [.. head.Select((_, i) => i == head.Length - 1 ? coat.Nose : i == head.Length - 2
                                   && lod == 0 ? Tint.Mix(faceTint, coat.Nose, 0.5f) : faceTint)],
                   round, true, true, turn);

        float sway = gait == Gait.Stand ? 0 : 0.06f * size;
        m.With(f.Fleece ? KitMaterial.Canvas : KitMaterial.Hide);
        float dock = tail[0].Y;
        // A horse at the trot carries its tail out behind.
        float carried = gait == Gait.Trot && !f.Fleece ? 0.25f : 0;
        Vector3 Hung(Bulk b) => new(sway * MathF.Sin(MathF.Tau * phase - (dock - b.Y)) * (dock - b.Y),
                                    b.Y + bob, b.Z - carried * (dock - b.Y));
        Limbs.Skin(m, [.. tail.Select(Hung)],
                   [.. tail.Select(b => new Vector2(b.Wide, b.High) * fuller)],
                   [.. tail.Select((b, i) => i == 0 ? coat.Body : coat.Mane)],
                   lod == 0 ? 5 : 3, true, lod == 0);

        if (lod == 0)
        {
            Ears(m, f, coat, Nodded);
            if (f.Mane) ManeAndForelock(m, f, coat, type == AnimalType.Mule, Nodded);
            if (f.Udder) m.With(KitMaterial.Plaster, Tint.Rgb(0.86f, 0.62f, 0.54f));
            if (f.Udder)
                m.Tube([Ring.Level(0, 0.50f + bob, -0.42f, 0.07f, 0.08f, m.Colour),
                        Ring.Level(0, 0.58f + bob, -0.42f, 0.13f, 0.15f, m.Colour),
                        Ring.Level(0, 0.70f + bob, -0.42f, 0.13f, 0.17f, m.Colour)], 6, true, false);
        }
        if (f.Horns) Horns(m, f, lod, Nodded);

        // ---- legs ----
        foreach (bool hind in (ReadOnlySpan<bool>)[true, false])
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                Leg(m, hind ? f.Hind : f.Fore, s, stride, gait, phase - Offset(hind, s > 0, gait),
                    bob, size, coat, rng.Chance(0.25f), lod, f.Fleece);

        // ---- what they wear ----
        float back = Sample(body, f.SeatZ, 0).Top;
        var seat = new Vector3(0, back + 0.075f + bob, f.SeatZ);
        switch (type)
        {
            case AnimalType.RidingHorse:
            case AnimalType.Mule when ridden is not null:
            case AnimalType.PackHorse when ridden is not null:
                uint blanket = ridden?.Strong ?? Tint.Rgb(0.50f, 0.16f, 0.13f);
                Saddle(m, body, f, sides, bob, back, blanket, lod);
                Reins(m, f, seat, ridden is not null, lod, Nodded);
                m.Anchor("seat", seat, Vector3.UnitZ);
                break;
            case AnimalType.PackHorse:
            case AnimalType.Mule:
                m.With(KitMaterial.Cloth, Tint.Rgb(0.60f, 0.50f, 0.36f));
                Overlay(m, body, f, sides, bob, -0.36f, 0.34f, 5, 10, 0.022f, lod);
                Vehicles.DrawPack(m, seed, lod, new Vector3(0, back + bob, f.SeatZ), Sample(body, f.SeatZ, 0).Half);
                break;
            case AnimalType.DraughtHorse:
                Harness(m, body, f, sides, bob, lod, Nodded);
                m.Anchor("tow", new Vector3(0, 1.15f + bob, 0.55f), Vector3.UnitZ);
                break;
            case AnimalType.Ox:
                // The yoke, which belongs to the cart, rests in front of the hump.
                m.Anchor("tow", new Vector3(0, 1.50f + bob, 0.72f), Vector3.UnitZ);
                break;
        }
        m.Pop();
    }

    /// <summary>
    /// When each foot lands. A walk is left hind, left fore, right hind, right fore; a trot puts the
    /// diagonal pairs down together.
    /// </summary>
    private static float Offset(bool hind, bool left, Gait gait) =>
        gait == Gait.Trot ? (hind == left ? 0 : 0.5f) : (left ? 0 : 0.5f) + (hind ? 0 : 0.25f);

    private readonly record struct Joints(Vector3 Root, Vector3 Upper, Vector3 Middle, Vector3 Lower,
                                          Vector3 HoofTop, Vector3 HoofFoot, Vector3 HoofDown, Vector3 Toe);

    private static Joints Place(LegForm g, float side, float stride, Gait gait, float phase, float bob, float size)
    {
        Vector3 At(Vector2 zy) => new(side * g.X, zy.Y, zy.X);
        float ahead = 0, swing = 0, stance = 0.4f;
        if (gait != Gait.Stand) (ahead, swing, stance) = Limbs.Step(phase, stride, gait == Gait.Trot ? 3 / 8f : 5 / 8f);

        // The toe is the last to leave the ground, and the hoof folds back under the leg on its way forward.
        float tilt = 0;
        if (swing > 0) tilt = -0.5f * (1 - swing) - 0.85f * MathF.Sin(MathF.PI * swing) * (1 - 0.35f * swing);
        else if (gait != Gait.Stand && stance > 0.6f) tilt = -0.5f * (stance - 0.6f) / 0.4f;

        float lift = (gait == Gait.Trot ? 0.17f : 0.085f) * size * MathF.Sin(MathF.PI * swing);
        var ground = new Vector3(side * g.X, lift, g.HoofZ + ahead);
        var toe = new Vector3(0, 0, g.HoofSize.Y);
        Vector3 OnHoof(float y, float z) => ground + toe + Limbs.Pitch(new Vector3(0, y, z) - toe, tilt);

        Vector3 lower = OnHoof(g.Lower.Y, g.Lower.X - g.HoofZ);
        Vector3 upper = At(g.Upper) + new Vector3(0, bob, g.Follow * ahead);
        float first = Vector2.Distance(g.Upper, g.Middle), second = Vector2.Distance(g.Middle, g.Lower);
        bool kneeForward = g.Middle.X > g.Lower.X && g.HoofZ > 0;
        Vector3 middle = Limbs.Joint(upper, lower, first, second, kneeForward ? Vector3.UnitZ : -Vector3.UnitZ);
        float top = g.Lower.Y * 0.45f;
        return new Joints(At(g.Root) + new Vector3(0, bob, g.Follow * 0.3f * ahead), upper, middle, lower,
                          OnHoof(top, (g.Lower.X - g.HoofZ) * 0.25f), OnHoof(0, 0),
                          Limbs.Pitch(-Vector3.UnitY, tilt), ground + toe);
    }

    private static void Leg(MoverMesh m, LegForm g, float side, float stride,
                            Gait gait, float phase, float bob, float size,
                            Coat coat, bool sock, int lod, bool sheep)
    {
        Joints j = Place(g, side, stride, gait, phase, bob, size);
        uint points = sock && !sheep ? Tint.Rgb(0.82f, 0.79f, 0.74f) : coat.Points;
        uint hoof = Tint.Rgb(0.20f, 0.17f, 0.15f);
        m.With(KitMaterial.Hide);
        if (lod == 0)
        {
            Vector2 cannon = new(g.LowerSize.X * 0.86f, g.LowerSize.Y * 0.86f);
            Limbs.Skin(m, [j.Root, j.Upper, j.Middle, Vector3.Lerp(j.Middle, j.Lower, 0.35f), j.Lower, j.HoofTop],
                       [g.RootSize, g.UpperSize, g.MiddleSize, cannon, g.LowerSize, g.HoofSize * 0.80f],
                       [coat.Body, coat.Body, Tint.Mix(coat.Body, points, 0.7f), points, points, points],
                       5, spin: -MathF.PI / 2);
            // The sole is level with the ground when the foot is, whatever the pastern above it does.
            Vector3 fore = Vector3.Cross(j.HoofDown, Vector3.UnitX);
            m.Colour = hoof;
            m.Tube([new Ring(j.HoofTop, Vector3.UnitX * g.HoofSize.X * 0.82f, fore * g.HoofSize.Y * 0.82f, hoof),
                    new Ring(j.HoofFoot, Vector3.UnitX * g.HoofSize.X, fore * g.HoofSize.Y, hoof)],
                    5, true, true, spin: -MathF.PI / 2);
        }
        else
            Limbs.Skin(m, [j.Upper + new Vector3(0, 0.1f * size, 0), j.Middle, j.HoofFoot],
                       [g.UpperSize * 1.25f, g.MiddleSize * 1.3f, g.HoofSize * 1.15f],
                       [coat.Body, Tint.Mix(coat.Body, points, 0.6f), Tint.Mix(points, hoof, 0.6f)],
                       3, spin: MathF.PI / 2);
    }

    /// <summary>A point on the barrel. Column 0 is at the animal's left and they run down under the belly.</summary>
    private static Vector3 Surface(Slice s, int column, int sides, float power, float grow)
    {
        float a = MathF.Tau * (column % sides) / sides;
        float c = MathF.Cos(a), v = MathF.Sin(a);
        float middle = s.Bottom + 0.46f * (s.Top - s.Bottom);
        float x = s.Half * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), power);
        float y = MathF.Pow(MathF.Abs(v), power) * (v > 0 ? -(middle - s.Bottom) : s.Top - middle);
        return new Vector3(x * grow, middle + y * grow, s.Z);
    }

    private static Slice Sample(Slice[] body, float z, int lod)
    {
        int i = 0;
        while (i + 2 < body.Length && body[i + 1].Z < z) i++;
        Slice a = body[i], b = body[i + 1];
        float t = Math.Clamp((z - a.Z) / (b.Z - a.Z), 0, 1);
        return new Slice(z, float.Lerp(a.Top, b.Top, t), float.Lerp(a.Bottom, b.Bottom, t),
                         float.Lerp(a.Half, b.Half, t), lod);
    }

    /// <summary>
    /// Something laid over the back: it repeats the barrel's own facets a little further out, so that the
    /// barrel cannot poke through, and tucks its edges in.
    /// </summary>
    private static void Overlay(MoverMesh m, Slice[] body, Form f, int sides,
                                float bob, float z0, float z1, int from, int to,
                                float lift, int lod, uint? border = null)
    {
        if (lod > 0) { from = 3; to = 6; }
        Slice[] rows = [Sample(body, z0, 0), .. body.Where(s => s.Z > z0 + 0.03f && s.Z < z1 - 0.03f),
                        Sample(body, z1, 0)];
        int count = rows.Length;
        uint t = m.Colour, edge = border ?? Tint.Scale(t, 0.8f);
        Vector3 At(int r, int c)
        {
            bool tucked = r == 0 || r == count + 1 || c == 0 || c == to - from + 2;
            Slice s = rows[Math.Clamp(r - 1, 0, count - 1)];
            Vector3 p = Surface(s, Math.Clamp(from + c - 1, from, to),
                                sides, f.Power, tucked ? 0.96f : 1 + lift / s.Half);
            return p + new Vector3(0, bob, 0);
        }
        m.Sheet(count + 2, to - from + 3, At, (r, c) => new Vector2(At(r, c).Z, c * 0.16f),
                (r, c) => r == 0 || r > count || c == 0 || c > to - from + 1 ? edge : t);
    }

    private static void Saddle(MoverMesh m, Slice[] body, Form f, int sides,
                               float bob, float back, uint blanket, int lod)
    {
        m.With(KitMaterial.Cloth, blanket);
        Overlay(m, body, f, sides, bob, -0.30f, 0.30f, 5, 10, 0.020f, lod);
        uint leather = Tint.Rgb(0.36f, 0.21f, 0.13f);
        m.With(KitMaterial.Hide, leather);
        Ring At(float z, float half, float top) =>
            new(new Vector3(0, back + top / 2 + bob, f.SeatZ + z), new Vector3(half, 0, 0),
                new Vector3(0, top / 2 + 0.01f, 0), leather);
        if (lod == 0)
            m.Tube([At(-0.24f, 0.13f, 0.17f), At(-0.19f, 0.16f, 0.16f), At(-0.10f, 0.15f, 0.075f),
                    At(0.10f, 0.13f, 0.07f), At(0.17f, 0.09f, 0.17f), At(0.21f, 0.07f, 0.16f)], 6);
    }

    private static void Reins(MoverMesh m, Form f, Vector3 seat, bool ridden, int lod, Func<Vector3, Vector3> nodded)
    {
        if (lod > 0) return;
        Bulk nose = f.Head[^3], brow = f.Head[1];
        uint strap = Tint.Rgb(0.22f, 0.14f, 0.09f);
        m.With(KitMaterial.Hide, strap);
        Vector3 along = Vector3.Normalize(new Vector3(0, f.Head[^2].Y - brow.Y, f.Head[^2].Z - brow.Z));
        Vector3 at = new(0, nose.Y, nose.Z), on = Vector3.Cross(along, Vector3.UnitX);
        Ring Band(float d) => new(nodded(at + along * d), Vector3.UnitX * (nose.Wide + 0.008f),
                                  on * (nose.High + 0.010f), strap);
        m.Tube([Band(-0.02f), Band(0.015f)], 8, false, false);
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Vector3 bit = nodded(new Vector3(s * (nose.Wide + 0.004f), nose.Y - 0.05f, nose.Z - 0.01f));
            Vector3 hand = ridden ? seat + new Vector3(s * 0.06f, 0.27f, 0.36f)
                : seat + new Vector3(s * 0.05f, 0.03f, 0.30f);
            Vector3 middle = Vector3.Lerp(bit, hand, 0.5f) + new Vector3(s * 0.09f, ridden ? -0.05f : 0.10f, 0);
            m.Pole([bit, middle, hand], [0.009f], 3, false);
        }
    }

    private static void Harness(MoverMesh m, Slice[] body, Form f, int sides,
                                float bob, int lod, Func<Vector3, Vector3> nodded)
    {
        uint leather = Tint.Rgb(0.30f, 0.18f, 0.11f);
        // The collar goes round the foot of the neck; the padded collar is what lets a horse pull like an ox.
        Bulk a = f.Neck[0], b = f.Neck[1];
        Vector3 along = Vector3.Normalize(new Vector3(0, b.Y - a.Y, b.Z - a.Z));
        Vector3 up = Vector3.Cross(along, Vector3.UnitX);
        Vector3 centre = Vector3.Lerp(new Vector3(0, a.Y, a.Z), new Vector3(0, b.Y, b.Z), 0.78f) - up * 0.02f;
        float wide = float.Lerp(a.Wide, b.Wide, 0.78f) + 0.035f, high = float.Lerp(a.High, b.High, 0.78f) + 0.045f;
        int around = lod == 0 ? 10 : 6, thick = lod == 0 ? 4 : 3;
        float r = lod == 0 ? 0.045f : 0.055f;
        m.With(KitMaterial.Hide, leather);
        m.Sheet(around + 1, thick + 1, (i, k) =>
        {
            float u = MathF.Tau * (i % around) / around, v = MathF.Tau * (k % thick) / thick;
            Vector3 outward = Vector3.UnitX * MathF.Cos(u) + up * MathF.Sin(u);
            Vector3 ring = centre + Vector3.UnitX * (wide * MathF.Cos(u)) + up * (high * MathF.Sin(u));
            return ring + (outward * MathF.Cos(v) - along * MathF.Sin(v) * -1.4f) * r + new Vector3(0, bob, 0);
        }, (i, k) => new Vector2(i * 0.12f, k * 0.07f), (i, k) => k % thick == 0 ? Tint.Scale(leather, 1.35f) : leather,
        wrap: true);

        // The traces run back along the flanks to the swingletree behind.
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            float half = Sample(body, 0.1f, 0).Half;
            var from = new Vector3(s * (wide + 0.02f), centre.Y - 0.12f + bob, centre.Z);
            Vector3 barrel = new(s * (half + 0.02f), 1.03f + bob, 0.02f),
            rump = new(s * (half + 0.01f), 0.98f + bob, -0.70f), tree = new(s * 0.30f, 0.86f, -1.50f);
            if (lod == 0) m.Pole([from, barrel, rump, tree], [0.014f], 3, false);
            else m.Pole([from, barrel + new Vector3(s * 0.05f, 0, 0), rump, tree], [0.024f], 3, false);
        }
        if (lod == 0) Overlay(m, body, f, sides, bob, 0.00f, 0.10f, 4, 11, 0.010f, 0);
    }

    private static void Ears(MoverMesh m, Form f, Coat coat, Func<Vector3, Vector3> nodded)
    {
        Bulk poll = f.Head[0];
        m.With(KitMaterial.Hide, f.Fleece ? coat.Points : Tint.Scale(coat.Body, 0.85f));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            var root = new Vector3(s * f.EarSide, poll.Y + poll.High * (f.EarOut > 1 ? 0.1f : 0.35f), poll.Z + 0.005f);
            var way = new Vector3(s * MathF.Sin(f.EarOut), MathF.Cos(f.EarOut), 0.10f);
            float r = f.EarLength * 0.22f;
            m.Pole([nodded(root), nodded(root + way * f.EarLength * 0.45f), nodded(root + way * f.EarLength)],
                   [r * 0.7f, r, 0.004f], 3);
        }
    }

    private static void ManeAndForelock(MoverMesh m, Form f, Coat coat, bool hogged, Func<Vector3, Vector3> nodded)
    {
        m.With(KitMaterial.Hide, coat.Mane);
        float stand = hogged ? 0.028f : 0.045f;
        var crest = new Vector3[f.Neck.Length + 1];
        for (int i = 0; i < f.Neck.Length; i++)
        {
            Bulk b = f.Neck[i];
            Bulk before = f.Neck[Math.Max(0, i - 1)], after = f.Neck[Math.Min(f.Neck.Length - 1, i + 1)];
            Vector3 up = Vector3.Cross(Vector3.Normalize(new Vector3(0, after.Y - before.Y, after.Z - before.Z)),
                                       Vector3.UnitX);
            crest[i] = nodded(new Vector3(0, b.Y, b.Z) + up * b.High);
        }
        Bulk poll = f.Head[0], brow = f.Head[1];
        crest[^1] = nodded(new Vector3(0, poll.Y + 0.055f, poll.Z + 0.03f));
        // A mane falls to one side, which is what keeps it from looking like the crest of a helmet.
        var radii = new Vector2[crest.Length];
        var tints = new uint[crest.Length];
        for (int i = 0; i < crest.Length; i++)
        {
            radii[i] = new Vector2(hogged ? 0.016f : 0.030f, i == 0 ? 0.015f : stand);
            tints[i] = coat.Mane;
            if (!hogged && i > 0) crest[i] += new Vector3(0.022f, -0.004f, 0);
        }
        Limbs.Skin(m, crest, radii, tints, 4, true, true);
        if (!hogged)
            m.Pole(crest[^1], nodded(new Vector3(0, brow.Y + brow.High * 0.80f, brow.Z + brow.High * 0.62f)),
                   0.030f, 0.008f, 4);
    }

    private static void Horns(MoverMesh m, Form f, int lod, Func<Vector3, Vector3> nodded)
    {
        Bulk poll = f.Head[0];
        m.With(KitMaterial.Plaster, Tint.Rgb(0.78f, 0.70f, 0.56f));
        float k = f.HornSpan;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Vector3 At(float x, float y, float z) =>
                nodded(new Vector3(s * (0.075f + x * k), poll.Y + 0.02f + y * k, poll.Z + 0.02f + z * k));
            if (lod == 0)
                m.Pole([At(0, 0, 0), At(0.14f, 0.02f, 0.03f), At(0.26f, 0.11f, 0.10f), At(0.29f, 0.27f, 0.14f)],
                       [0.034f, 0.030f, 0.020f, 0.004f], 5);
            else
                m.Pole([At(0, 0, 0), At(0.25f, 0.10f, 0.08f), At(0.29f, 0.28f, 0.14f)],
                       [0.042f, 0.032f, 0.006f], 3, false);
        }
    }

    /// <summary>
    /// Under forty triangles: a box, a wedge for the neck and head, and legs that are spikes of three sides.
    /// A leg has to keep its stride even here, because the scissoring is the last thing that still reads.
    /// </summary>
    private static void Far(MoverMesh m, Form f, Coat coat, float stride, Gait gait, float phase, float bob)
    {
        Slice rump = f.Body[1], chest = Sample(f.Body, f.Fore.Root.X + 0.15f * f.Withers / 1.55f, 0);
        float size = f.Withers / 1.55f;
        m.With(f.Fleece ? KitMaterial.Canvas : KitMaterial.Hide);
        Ring Box(Slice s, float z) => new(new Vector3(0, (s.Top + s.Bottom) / 2 + bob, z),
                                          new Vector3(s.Half * 1.45f, 0, 0),
                                          new Vector3(0, (s.Top - s.Bottom) / 2 * 1.36f, 0), coat.Body);
        m.Tube([Box(rump, f.Body[0].Z), Box(chest, f.Body[^1].Z)], 4, spin: MathF.PI / 4);

        Bulk root = f.Neck[0], poll = f.Head[0], nose = f.Head[^1];
        Vector3 At(Bulk b, float dy = 0) => new(0, b.Y + bob + dy, b.Z);
        uint face = f.Fleece ? coat.Points : coat.Body;
        Limbs.Skin(m, [At(root), At(poll, 0.02f), At(nose)],
                   [new(root.Wide * 1.3f, root.High * 1.1f), new(poll.Wide * 1.9f, poll.High * 1.5f),
                    new(nose.Wide, nose.High)],
                   [coat.Body, coat.Body, face], 3, capEnd: true, spin: MathF.PI / 2);

        foreach (bool hind in (ReadOnlySpan<bool>)[true, false])
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                LegForm g = hind ? f.Hind : f.Fore;
                Joints j = Place(g, s, stride, gait, phase - Offset(hind, s > 0, gait), bob, size);
                float wide = g.UpperSize.Y * 1.3f;
                float under = float.Lerp(rump.Bottom, chest.Bottom,
                                         Math.Clamp((j.Upper.Z - f.Body[0].Z) / (f.Body[^1].Z - f.Body[0].Z), 0, 1));
                Vector3 top = new(j.Upper.X, under + 0.12f * size + bob, j.Upper.Z);
                Vector3 back = top - new Vector3(0, 0, wide), fore = top + new Vector3(0, 0, wide),
                aside = new(g.UpperSize.X * 0.9f, 0, 0);
                m.Colour = Tint.Mix(coat.Body, coat.Points, 0.6f);
                m.Flat([back + aside, fore, j.Toe]);
                m.Flat([fore, back - aside, j.Toe]);
                m.Flat([back - aside, back + aside, j.Toe]);
            }
    }
}
