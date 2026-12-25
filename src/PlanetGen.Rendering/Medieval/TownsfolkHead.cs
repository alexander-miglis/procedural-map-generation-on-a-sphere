// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Heads, hair, beards and everything worn on them. All of it is stiff, so it is made in one frame that turns
/// about the neck; heights are still metres above the hips, as if upright.
/// </summary>
internal static partial class Folk
{
    // Height, half width, half depth, and how far forward the middle is.
    private static readonly Vector4[] Face =
    [
        new(0.535f, 0.055f, 0.056f, -0.014f), new(0.598f, 0.048f, 0.052f, -0.006f), new(0.612f, 0.050f, 0.072f, 0.013f), new(0.642f, 0.061f, 0.084f, 0.013f),
        new(0.674f, 0.071f, 0.089f, 0.009f), new(0.706f, 0.076f, 0.092f, 0.005f), new(0.740f, 0.077f, 0.096f, 0.002f), new(0.772f, 0.071f, 0.089f, -0.003f),
        new(0.800f, 0.047f, 0.060f, -0.008f)
    ];
    private static readonly Vector4[] FaceMiddle =
        [new(0.54f, 0.056f, 0.058f, -0.010f), new(0.615f, 0.052f, 0.070f, 0.010f), new(0.674f, 0.076f, 0.092f, 0.008f), new(0.745f, 0.081f, 0.100f, 0.002f), new(0.803f, 0.052f, 0.064f, -0.006f)];

    /// <summary>What on the head hides which hair.</summary>
    private static bool Mailed(Dress k) => k.Hat is Dress.Hats.Nasal or Dress.Hats.Bascinet or Dress.Hats.GreatHelm || k.Hat is Dress.Hats.Kettle && k.Role is Role.Soldier or Role.StandardBearer;
    private static bool Covered(Dress k) => k.Hat is Dress.Hats.Hood or Dress.Hats.DarkHood or Dress.Hats.Kerchief or Dress.Hats.Wimple or Dress.Hats.Coif || Mailed(k);

    private static readonly uint Steel = Tint.Grey(0.95f), MailTint = Tint.Rgb(0.60f, 0.61f, 0.64f);

    private static Matrix4x4 HeadFrame(Dress k, Pose o)
    {
        float size = k.HeadSize * 1.17f;
        return Matrix4x4.CreateTranslation(0, -Pose.Neck, 0) * Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(0, Pose.Neck, 0) * o.Skull;
    }

    private static void Head(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        if (Mailed(k)) MailCollar(m, k, o, f, lod);
        else if (k.Hat is Dress.Hats.Wimple) Bib(m, k, o, f, lod);
        m.Push(HeadFrame(k, o));
        Vector4[] rows = lod == 0 ? Face : FaceMiddle;
        int n = lod == 0 ? 10 : 6, brow = lod == 0 ? 6 : 3;
        float first = lod == 0 ? MathF.PI / 10 : MathF.PI / 6;
        var hair = new Paint(k.Hair, KitMaterial.Plaster);
        Paint skin = Skin(k), cover = Mailed(k) ? new Paint(MailTint, KitMaterial.Iron) : Cloth(k.HatTint);
        // Under a hood it cannot be told what is hair, and if any of it did come through it would show.
        if (k.Hat is Dress.Hats.Hood or Dress.Hats.DarkHood or Dress.Hats.Kerchief) hair = cover;
        bool wrapped = Mailed(k) || k.Hat is Dress.Hats.Wimple or Dress.Hats.Coif;

        // How far round from the middle of the face a cell is.
        int Off(int c) => lod == 0 ? c switch { 1 or 2 => 0, 0 or 3 => 1, 4 or 9 => 2, 5 or 8 => 3, _ => 4 }
            : c switch { 0 or 1 => 0, 2 or 5 => 2, _ => 4 };

        Paint At(int r, int c)
        {
            int off = Off(c);
            bool top = r >= rows.Length - 2;
            if (wrapped)
            {
                if (lod > 0) return off > 0 || top ? cover : r == 0 && k.Hat != Dress.Hats.Coif ? cover : skin;
                bool chin = k.Hat != Dress.Hats.Coif && r <= 2;
                return chin || off >= 2 && r >= 2 || off == 1 && r >= brow || top ? cover : off >= 3 && k.Hat != Dress.Hats.Coif ? cover : skin;
            }
            if (k.Hat == Dress.Hats.Tonsure)
                return lod > 0 ? off > 0 && r == rows.Length - 3 ? hair : skin : r is 5 or 6 && off >= 2 || r == 6 && off >= 1 || r == 4 && off >= 3 ? hair : skin;
            bool beard = k.Beard != Dress.Beards.None;
            var grown = new Paint(k.Hair, KitMaterial.Plaster);
            if (lod > 0) return off > 0 && r >= 2 && !(k.Cut == Dress.Hairs.Bald && top) ? hair : top && k.Cut != Dress.Hairs.Bald ? hair : beard && off == 0 && r == 1 ? grown : skin;
            if (beard && (r == 2 && off <= 2 || r == 3 && off is 1 or 2)) return grown;
            if (beard && k.Beard != Dress.Beards.Short && r == 3 && off <= 2) return grown;
            if (k.Cut == Dress.Hairs.Bald) return r is 4 or 5 && off >= 3 || r == 5 && off == 2 ? hair : skin;
            if (top && (off > 0 || r == rows.Length - 2)) return hair;
            return off >= 3 && r >= (k.Cut == Dress.Hairs.Short ? 3 : 1) || off == 2 && r >= 4 || off == 1 && r >= brow ? hair : skin;
        }

        // Whatever grows or is wrapped stands off the skin a little.
        float thick = wrapped ? 0.010f : k.Cut == Dress.Hairs.Wild ? 0.022f : k.Hat is Dress.Hats.None or Dress.Hats.Circlet or Dress.Hats.Tonsure ? 0.013f : 0.004f;
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = first + MathF.Tau * c / n, grown = 0;
                for (int dr = -1; dr <= 0; dr++)
                    for (int dc = -1; dc <= 0; dc++)
                        if (r + dr >= 0 && r + dr < rows.Length - 1 && At(r + dr, (c + dc + n) % n) is var q && q != skin) grown = MathF.Max(grown, q.Tint == k.Hair && r <= 3 && Off((c + dc + n) % n) <= 2 ? 0.010f : thick);
                if (k.Cut == Dress.Hairs.Wild && !wrapped && grown > 0.012f) grown *= 0.5f + 1.0f * Chance(k, r, c + 40);
                p[r * n + c] = new Vector3((rows[r].Y + grown) * MathF.Cos(a), rows[r].X + (r == rows.Length - 1 ? grown * 0.7f : 0), rows[r].W + (rows[r].Z + grown) * MathF.Sin(a));
            }
        Weave.Skin(m, p, rows.Length, n, true, At, (r, c) => r <= 1 ? 0.86f : 1);
        var crown = new Vector3[n];
        for (int c = 0; c < n; c++) crown[c] = p[(rows.Length - 1) * n + n - 1 - c];
        Weave.Close(m, crown, new Vector3(0, rows[^1].X + 0.012f + thick * 0.5f, -0.008f), wrapped ? cover : k.Hat == Dress.Hats.Tonsure || k.Cut == Dress.Hairs.Bald ? skin : hair);

        if (lod == 0)
        {
            Features(m, k);
            Hair(m, k);
        }
        else if (k.Beard == Dress.Beards.Long) m.With(KitMaterial.Plaster, k.Hair).Lathe(new Vector3(0, 0.46f, 0.095f), [new(0.015f, 0), new(0.055f, 0.18f)], 3, true);
        Hat(m, k, lod);
        m.Pop();
    }

    private static void DistantHead(MoverMesh m, Dress k, Pose o)
    {
        m.Push(HeadFrame(k, o));
        uint top = Mailed(k) ? Steel : k.Hat is Dress.Hats.None or Dress.Hats.Circlet or Dress.Hats.Tonsure ? k.Hair : k.Hat == Dress.Hats.Straw ? Tint.Rgb(0.80f, 0.68f, 0.40f) : k.Hat is Dress.Hats.Kettle or Dress.Hats.SkullCap ? Tint.Rgb(0.55f, 0.56f, 0.59f) : k.HatTint;
        float brim = k.Hat is Dress.Hats.Straw or Dress.Hats.Felt ? 0.21f : k.Hat is Dress.Hats.Kettle ? 0.17f : k.Hat is Dress.Hats.Cap or Dress.Hats.Chaperon or Dress.Hats.Baker ? 0.135f : 0.105f;
        bool draped = k.Hat is Dress.Hats.Hood or Dress.Hats.DarkHood or Dress.Hats.Wimple or Dress.Hats.Veil or Dress.Hats.Kerchief || k.Cut == Dress.Hairs.Long;
        float height = k.Hat switch { Dress.Hats.Hennin => 1.10f, Dress.Hats.Nasal => 0.90f, Dress.Hats.GreatHelm or Dress.Hats.Baker => 0.88f, Dress.Hats.Bascinet => 0.90f, _ => 0.84f };
        Vector4[] rows = [new(0.57f, draped ? 0.13f : 0.07f, draped ? 0.12f : 0.08f, 0), new(0.73f, 0.10f, 0.12f, 0), new(0.745f, brim, brim, 0), new(height, 0.045f, 0.045f, k.Hat == Dress.Hats.Hennin ? -0.16f : 0)];
        const int n = 4;
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.Tau * (c + 0.5f) / n;
                p[r * n + c] = new Vector3(rows[r].Y * MathF.Cos(a) * 1.15f, rows[r].X, rows[r].W + rows[r].Z * MathF.Sin(a) * 1.15f);
            }
        Weave.Skin(m, p, rows.Length, n, true, (r, c) => r == 0 && !(draped && c != 0) && k.Hat != Dress.Hats.GreatHelm ? Skin(k) : Cloth(top));
        m.Pop();
    }

    private static void Features(MoverMesh m, Dress k)
    {
        if (k.Hat == Dress.Hats.GreatHelm) return;
        // The nose, and it is what tells which way somebody looks.
        float big = k.Woman || k.Role == Role.Child ? 0.8f : 1 + 0.12f * (k.Look % 3);
        m.With(KitMaterial.Plaster, k.Skin);
        Vector3 bridge = new(0, 0.716f, 0.0955f), tip = new(0, 0.680f, 0.099f + 0.026f * big), under = new(0, 0.670f, 0.0985f), l = new(0.0145f * big, 0.674f, 0.0955f), r = new(-0.0145f * big, 0.674f, 0.0955f);
        m.Flat([bridge, r, tip]);
        m.Flat([bridge, tip, l]);
        m.Flat([r, under, tip], Tint.Scale(k.Skin, 0.75f));
        m.Flat([under, l, tip], Tint.Scale(k.Skin, 0.75f));
        uint white = Tint.Rgb(0.88f, 0.85f, 0.80f), iris = Tint.Rgb(0.13f, 0.09f, 0.07f), brow = Tint.Scale(Tint.Mix(k.Hair, k.Skin, k.Role == Role.Elder ? 0.1f : 0.25f), 0.8f);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            // A little off the cheek, along the plane between the nose and the temple.
            Vector3 On(float x, float y, float off) => new(s * x, y, 0.1010f - x * 0.36f - MathF.Abs(y - 0.715f) * 0.05f + off);
            void Flat(uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => m.Flat(s > 0 ? [a, b, c, d] : [d, c, b, a], tint);
            Flat(white, On(0.0165f, 0.7125f, 0), On(0.029f, 0.7070f, 0), On(0.0435f, 0.7135f, 0), On(0.029f, 0.7205f, 0));
            Flat(iris, On(0.0235f, 0.7075f, 0.0012f), On(0.0345f, 0.7075f, 0.0012f), On(0.0345f, 0.7205f, 0.0012f), On(0.0235f, 0.7205f, 0.0012f));
            // The lid shades the eye, and without it people stare.
            Flat(Tint.Scale(k.Skin, 0.62f), On(0.0150f, 0.7170f, 0.0022f), On(0.0455f, 0.7170f, 0.0022f), On(0.0410f, 0.7235f, 0.0022f), On(0.0200f, 0.7240f, 0.0022f));
            Flat(brow, On(0.0130f, 0.7290f, 0.0030f), On(0.0470f, 0.7310f, 0.0015f), On(0.0460f, 0.7365f, 0.0015f), On(0.0140f, 0.7365f, 0.0030f));
        }
        uint lips = k.Woman ? Tint.Mix(k.Skin, Tint.Rgb(0.65f, 0.22f, 0.20f), 0.55f) : Tint.Mix(k.Skin, Tint.Rgb(0.45f, 0.18f, 0.15f), 0.45f);
        float fore = k.Beard is Dress.Beards.Full or Dress.Beards.Long ? 0.0125f : 0;
        m.Flat([new(-0.021f, 0.6500f, 0.0925f + fore), new(0, 0.6460f, 0.0995f + fore), new(0.021f, 0.6500f, 0.0925f + fore), new(0, 0.6555f, 0.0995f + fore)], lips);
        if (k.Beard is Dress.Beards.Full or Dress.Beards.Long or Dress.Beards.Short)
            m.Flat([new(-0.034f, 0.6490f, 0.0900f + fore), new(0, 0.6550f, 0.1030f + fore), new(0.034f, 0.6490f, 0.0900f + fore), new(0, 0.6690f, 0.1040f + fore)], Tint.Scale(k.Hair, 0.80f));
        if (!Covered(k))
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1 : -1;
                Vector3 front = new(s * 0.0765f, 0.698f, 0.016f), high = new(s * 0.0850f, 0.720f, 0.000f), low = new(s * 0.0790f, 0.674f, 0.006f), back = new(s * 0.0905f, 0.702f, -0.012f), root = new(s * 0.074f, 0.698f, -0.016f);
                if (k.Cut is Dress.Hairs.Long or Dress.Hairs.Wild or Dress.Hairs.Bun or Dress.Hairs.Braids) continue;
                m.Flat(s > 0 ? [front, low, back, high] : [high, back, low, front], Tint.Scale(k.Skin, 0.92f));
                m.Flat(s > 0 ? [high, back, root] : [root, back, high], Tint.Scale(k.Skin, 0.75f));
                m.Flat(s > 0 ? [back, low, root] : [root, low, back], Tint.Scale(k.Skin, 0.75f));
            }
        if (k.Beard is not (Dress.Beards.Full or Dress.Beards.Long)) return;
        bool grown = k.Beard == Dress.Beards.Long;
        float drop = grown ? 0.150f : 0.045f;
        Vector4[] rows = grown
            ? [new(0.632f - drop, 0.010f, 0.010f, 0.088f), new(0.600f - drop * 0.35f, 0.040f, 0.028f, 0.070f), new(0.628f, 0.058f, 0.045f, 0.052f), new(0.648f, 0.060f, 0.050f, 0.046f)]
            : [new(0.632f - drop, 0.022f, 0.018f, 0.070f), new(0.612f, 0.050f, 0.040f, 0.056f), new(0.645f, 0.061f, 0.050f, 0.047f)];
        const int n = 6;
        var p = new Vector3[rows.Length * n];
        for (int j = 0; j < rows.Length; j++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.Tau * (c + 0.5f) / n;
                p[j * n + c] = new Vector3(rows[j].Y * MathF.Cos(a), rows[j].X, rows[j].W + rows[j].Z * MathF.Sin(a));
            }
        Weave.Skin(m, p, rows.Length, n, true, (_, _) => new Paint(k.Hair, KitMaterial.Plaster), (_, c) => c % 2 == 0 ? 1 : 0.88f);
        Weave.Close(m, p.AsSpan(0, n), new Vector3(0, rows[0].X, rows[0].W), new Paint(k.Hair, KitMaterial.Plaster).Dark(0.7f));
    }

    private static void Hair(MoverMesh m, Dress k)
    {
        if (Covered(k) || k.Hat == Dress.Hats.Tonsure) return;
        var hair = new Paint(k.Hair, KitMaterial.Plaster);
        m.With(KitMaterial.Plaster, k.Hair);
        switch (k.Cut)
        {
            case Dress.Hairs.Long:
            case Dress.Hairs.Wild:
                float low = k.Cut == Dress.Hairs.Wild ? 0.555f : 0.575f;
                Arches(m, [new(0.012f, 0.026f, 0.090f, 0.755f, low + 0.03f, 0.092f), new(-0.035f, -0.030f, 0.096f, 0.790f, low, 0.104f), new(-0.090f, -0.082f, 0.082f, 0.765f, low - 0.015f, 0.088f), new(-0.106f, -0.108f, 0.004f, 0.745f, low - 0.02f, 0.004f)], hair, 0.55f, (_, c) => c % 2 == 0 ? 1 : 0.86f);
                break;
            case Dress.Hairs.Bun:
                m.Lathe(new Vector3(0, 0.672f, -0.112f), [new(0.022f, 0), new(0.044f, 0.024f), new(0.040f, 0.052f), new(0.016f, 0.074f)], 6, true, true);
                break;
            case Dress.Hairs.Braids:
                for (int i = 0; i < 2; i++)
                {
                    float s = i == 0 ? 1 : -1;
                    m.Pole([new(s * 0.078f, 0.690f, -0.030f), new(s * 0.098f, 0.600f, 0.018f), new(s * 0.090f, 0.520f, 0.085f), new(s * 0.078f, 0.420f, 0.118f), new(s * 0.074f, 0.370f, 0.112f)], [0.026f, 0.024f, 0.022f, 0.018f, 0.006f], 4);
                }
                break;
        }
    }

    /// <summary>
    /// One rib of a hood or a veil: an arch over the head. How far forward at the top and at the ends, half its
    /// width at the temples, how high, where the ends hang to and how wide they are there.
    /// </summary>
    private readonly record struct Rib(float Top, float Ends, float Wide, float High, float Low, float Foot);

    /// <summary>Cloth over the ribs, from the face backwards.</summary>
    /// <param name="dark">How dark it is inside; 0 if there is no looking in.</param>
    private static void Arches(MoverMesh m, ReadOnlySpan<Rib> ribs, Paint paint, float dark, Func<int, int, float>? shade = null, int across = 9)
    {
        var p = new Vector3[ribs.Length * across];
        Vector3 On(Rib r, int c)
        {
            // Two straight ends that hang, and between them half an ellipse.
            int side = across - 1;
            if (c == 0 || c == side) return new Vector3(c == 0 ? r.Foot : -r.Foot, r.Low, r.Ends);
            float a = MathF.PI * (c - 1) / (side - 2), spring = MathF.Max(r.Low + 0.01f, 0.66f), up = MathF.Max(0, MathF.Sin(a));
            return new Vector3(r.Wide * MathF.Cos(a), spring + (r.High - spring) * MathF.Pow(up, 0.8f), r.Ends + (r.Top - r.Ends) * up);
        }
        for (int r = 0; r < ribs.Length; r++)
            for (int c = 0; c < across; c++) p[r * across + c] = On(ribs[r], c);
        Weave.Skin(m, p, ribs.Length, across, false, (_, _) => paint, shade);
        if (dark <= 0) return;
        for (int r = 0; r < ribs.Length; r++)
            for (int c = 0; c < across; c++)
                p[r * across + c] = On(ribs[r] with { Wide = ribs[r].Wide - 0.004f, High = ribs[r].High - 0.004f, Foot = MathF.Max(0.001f, ribs[r].Foot - 0.004f) }, c);
        Weave.Skin(m, p, ribs.Length, across, false, (_, _) => paint.Dark(dark), inside: true);
    }

    /// <summary>Mail over the neck and the tops of the shoulders.</summary>
    private static void MailCollar(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        if (k.Cape != Dress.Capes.None && lod > 0) return;
        (int n, float first) = Round(lod);
        Vector3[] rows = [new(0.435f, 0.018f, 0.020f), new(0.500f, 0.020f, 0.022f), new(0.592f, 0.012f, 0)];
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = first + MathF.Tau * c / n, side = MathF.Cos(a);
                p[r * n + c] = o.Surface(f, rows[r].X, a, rows[r].Y + rows[r].Z * side * side + (lod > 0 ? 0.01f : 0));
            }
        Weave.Skin(m, p, rows.Length, n, true, (_, _) => new Paint(MailTint, KitMaterial.Iron), (r, _) => r == 0 ? 0.8f : 1);
    }

    /// <summary>The linen under a woman's chin and over her collar.</summary>
    private static void Bib(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        int n = lod == 0 ? 7 : 3;
        Vector2[] rows = [new(0.44f, 0.75f), new(0.52f, 1.10f), new(0.595f, 1.50f)];
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++) p[r * n + c] = o.Surface(f, rows[r].X, MathF.PI / 2 + rows[r].Y * (2f * c / (n - 1) - 1), lod == 0 ? 0.016f : 0.028f);
        Weave.Skin(m, p, rows.Length, n, false, (_, _) => Cloth(Tint.Rgb(0.90f, 0.87f, 0.79f)));
    }

    // ---- hats ----

    private static void Hat(MoverMesh m, Dress k, int lod)
    {
        uint t = k.HatTint, under = Tint.Scale(t, 0.5f);
        int sides = lod == 0 ? 10 : 6;
        void Turned(KitMaterial material, uint tint, float y, ReadOnlySpan<Vector2> profile, bool shut = false, bool inward = false, float z = -0.002f)
        {
            // A head is longer than it is wide.
            m.Push(Matrix4x4.CreateScale(0.90f, 1, 1.08f) * Matrix4x4.CreateTranslation(0, 0, z));
            m.With(material, tint);
            m.Lathe(new Vector3(0, y, 0), profile, sides, false, shut, inward: inward);
            m.Pop();
        }
        void Brimmed(KitMaterial material, float y, float reach, float drop, ReadOnlySpan<Vector2> crown)
        {
            Turned(material, under, y, [new(reach, -drop), new(crown[0].X * 0.8f, 0)], inward: true);
            Turned(material, t, y, [new(reach, -drop), new(crown[0].X, 0.014f)]);
            Turned(material, t, y + 0.014f, crown, true);
        }
        void Plume(Vector3 foot, float height, uint tint)
        {
            m.With(KitMaterial.Cloth, tint);
            if (lod == 0)
                m.Pole([foot, foot + new Vector3(0, height * 0.55f, -0.01f), foot + new Vector3(0, height * 0.95f, -0.07f), foot + new Vector3(0, height * 0.80f, -0.17f), foot + new Vector3(0, height * 0.42f, -0.225f)], [0.012f, 0.040f, 0.050f, 0.040f, 0.008f], 5);
            else m.Pole([foot, foot + new Vector3(0, height * 0.9f, -0.05f), foot + new Vector3(0, height * 0.5f, -0.22f)], [0.016f, 0.050f, 0.010f], 3);
        }

        switch (k.Hat)
        {
            case Dress.Hats.Straw:
                t = Tint.White;
                under = Tint.Grey(0.55f);
                Brimmed(KitMaterial.Straw, 0.742f, 0.205f, 0.030f, lod == 0 ? [new(0.102f, 0), new(0.088f, 0.060f), new(0.045f, 0.082f)] : [new(0.100f, 0), new(0.060f, 0.078f)]);
                if (lod == 0) Turned(KitMaterial.Cloth, Tint.Scale(k.Cloth, 0.8f), 0.757f, [new(0.104f, 0), new(0.100f, 0.018f)]);
                break;
            case Dress.Hats.Felt:
                Brimmed(KitMaterial.Cloth, 0.742f, 0.200f, 0.010f, lod == 0 ? [new(0.100f, 0), new(0.096f, 0.055f), new(0.060f, 0.085f)] : [new(0.100f, 0), new(0.070f, 0.080f)]);
                if (lod == 0)
                {
                    if (k.Role == Role.Pilgrim)
                    {
                        // The brim is turned up in front, and the shell of Santiago sewn on it.
                        m.With(KitMaterial.Plaster, k.HatTrim);
                        m.Flat([new(-0.012f, 0.760f, 0.1125f), new(0.012f, 0.760f, 0.1125f), new(0.024f, 0.786f, 0.1120f), new(0.010f, 0.797f, 0.1115f), new(-0.010f, 0.797f, 0.1115f), new(-0.024f, 0.786f, 0.1120f)]);
                    }
                    else Turned(KitMaterial.Rope, Tint.Grey(0.6f), 0.757f, [new(0.103f, 0), new(0.101f, 0.012f)]);
                }
                break;
            case Dress.Hats.Kettle:
                Brimmed(KitMaterial.Iron, 0.748f, 0.162f, 0.034f, lod == 0 ? [new(0.103f, 0), new(0.094f, 0.050f), new(0.058f, 0.088f), new(0.010f, 0.104f)] : [new(0.103f, 0), new(0.066f, 0.080f), new(0.010f, 0.102f)]);
                if (lod == 0 && !Mailed(k))
                    // The strap that keeps it on.
                    foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    {
                        m.With(KitMaterial.Hide, Tint.Rgb(0.25f, 0.16f, 0.10f));
                        Vector3 a = new(s * 0.080f, 0.745f, 0.030f), b = new(s * 0.065f, 0.632f, 0.062f), c = new(0, 0.612f, 0.085f);
                        Vector3 w = new(0, 0, 0.007f);
                        m.Flat(s > 0 ? [a - w, a + w, b + w, b - w] : [b - w, b + w, a + w, a - w]);
                        m.Flat(s > 0 ? [b - w, b + w, c + w, c - w] : [c - w, c + w, b + w, b - w]);
                    }
                break;
            case Dress.Hats.Nasal:
                Turned(KitMaterial.Iron, t, 0.738f, lod == 0 ? [new(0.103f, 0), new(0.099f, 0.040f), new(0.068f, 0.100f), new(0.010f, 0.155f)] : [new(0.104f, 0), new(0.076f, 0.085f), new(0.010f, 0.155f)], true);
                if (lod == 0)
                {
                    Turned(KitMaterial.Iron, Tint.Grey(0.62f), 0.736f, [new(0.106f, 0), new(0.105f, 0.022f)]);
                    m.With(KitMaterial.Iron, Tint.Grey(0.80f));
                    m.Beam(new Vector3(0, 0.765f, 0.110f), new Vector3(0, 0.664f, 0.128f), 0.020f, 0.006f, Vector3.UnitZ);
                }
                break;
            case Dress.Hats.SkullCap:
                Turned(k.Role == Role.Smith ? KitMaterial.Hide : KitMaterial.Iron, t, 0.744f, lod == 0 ? [new(0.097f, 0), new(0.091f, 0.036f), new(0.056f, 0.070f), new(0.010f, 0.084f)] : [new(0.097f, 0), new(0.062f, 0.066f), new(0.010f, 0.084f)], true);
                break;
            case Dress.Hats.Bascinet:
                Arches(m, lod == 0
                    ? [new(0.085f, 0.030f, 0.088f, 0.768f, 0.640f, 0.086f), new(0.030f, 0.000f, 0.096f, 0.842f, 0.615f, 0.098f), new(-0.040f, -0.045f, 0.094f, 0.888f, 0.605f, 0.098f), new(-0.095f, -0.095f, 0.066f, 0.800f, 0.605f, 0.072f), new(-0.112f, -0.112f, 0.004f, 0.745f, 0.608f, 0.004f)]
                    : [new(0.085f, 0.030f, 0.092f, 0.775f, 0.630f, 0.092f), new(-0.030f, -0.035f, 0.100f, 0.885f, 0.605f, 0.104f), new(-0.112f, -0.112f, 0.004f, 0.750f, 0.605f, 0.004f)],
                    new Paint(t, KitMaterial.Iron), 0.35f, null, lod == 0 ? 9 : 7);
                Plume(new Vector3(0, 0.865f, -0.045f), 0.22f, k.HatTrim);
                break;
            case Dress.Hats.GreatHelm:
                Turned(KitMaterial.Iron, t, 0.588f, lod == 0 ? [new(0.112f, 0), new(0.122f, 0.075f), new(0.122f, 0.150f), new(0.108f, 0.225f), new(0.070f, 0.248f)] : [new(0.116f, 0), new(0.124f, 0.13f), new(0.075f, 0.245f)], true, false, 0.004f);
                Turned(KitMaterial.Iron, Tint.Grey(0.3f), 0.588f, [new(0.112f, 0), new(0.060f, 0.02f)], inward: true, z: 0.004f);
                if (lod == 0)
                {
                    // Slits to look through and a cross of brass that keeps the plates together.
                    m.With(KitMaterial.Iron, Tint.Grey(0.05f));
                    foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    {
                        Vector3 a = new(s * 0.012f, 0.716f, 0.1375f), b = new(s * 0.066f, 0.716f, 0.1150f), h = new(0, 0.013f, 0);
                        m.Flat(s > 0 ? [a, b, b + h, a + h] : [a + h, b + h, b, a]);
                    }
                    m.With(KitMaterial.Iron, Tint.Rgb(1, 0.80f, 0.42f));
                    m.Beam(new Vector3(0, 0.592f, 0.128f), new Vector3(0, 0.812f, 0.130f), 0.016f, 0.010f, Vector3.UnitZ);
                    m.Beam(new Vector3(-0.078f, 0.742f, 0.114f), new Vector3(0, 0.742f, 0.138f), 0.014f, 0.008f, Vector3.UnitY);
                    m.Beam(new Vector3(0, 0.742f, 0.138f), new Vector3(0.078f, 0.742f, 0.114f), 0.014f, 0.008f, Vector3.UnitY);
                }
                Plume(new Vector3(0, 0.825f, 0.01f), 0.26f, k.HatTrim);
                break;
            case Dress.Hats.Cap:
                Turned(KitMaterial.Cloth, t, 0.742f, lod == 0 ? [new(0.092f, 0), new(0.135f, 0.030f), new(0.128f, 0.066f), new(0.052f, 0.090f)] : [new(0.105f, 0), new(0.130f, 0.045f), new(0.052f, 0.088f)], true);
                break;
            case Dress.Hats.Chaperon:
                // A stuffed ring with the rest of the hood hanging over one side of it.
                Turned(KitMaterial.Cloth, t, 0.738f, lod == 0 ? [new(0.092f, 0), new(0.128f, 0.012f), new(0.136f, 0.036f), new(0.118f, 0.058f), new(0.090f, 0.062f)] : [new(0.095f, 0), new(0.136f, 0.030f), new(0.092f, 0.062f)]);
                Turned(KitMaterial.Cloth, Tint.Scale(t, 0.8f), 0.795f, [new(0.095f, 0), new(0.060f, 0.034f)], true);
                m.With(KitMaterial.Cloth, Tint.Scale(t, 0.9f));
                if (lod == 0) m.Pole([new(-0.06f, 0.815f, -0.02f), new(-0.140f, 0.790f, -0.02f), new(-0.150f, 0.700f, -0.015f), new(-0.142f, 0.560f, 0.035f), new(-0.130f, 0.440f, 0.120f)], [0.030f, 0.034f, 0.030f, 0.030f, 0.026f], 4);
                else m.Pole([new(-0.10f, 0.800f, -0.02f), new(-0.150f, 0.700f, -0.015f), new(-0.135f, 0.450f, 0.110f)], [0.034f], 3);
                break;
            case Dress.Hats.Knitted:
                Turned(KitMaterial.Cloth, t, 0.735f, lod == 0 ? [new(0.099f, 0), new(0.102f, 0.030f), new(0.092f, 0.032f), new(0.084f, 0.074f), new(0.040f, 0.108f)] : [new(0.101f, 0), new(0.090f, 0.050f), new(0.040f, 0.108f)], true);
                break;
            case Dress.Hats.Hood:
                Arches(m, lod == 0
                    ? [new(0.092f, 0.050f, 0.084f, 0.785f, 0.560f, 0.070f), new(0.040f, 0.010f, 0.099f, 0.832f, 0.545f, 0.100f), new(-0.040f, -0.045f, 0.096f, 0.838f, 0.535f, 0.104f), new(-0.105f, -0.092f, 0.066f, 0.800f, 0.535f, 0.085f), new(-0.160f, -0.118f, 0.004f, 0.750f, 0.540f, 0.004f)]
                    : [new(0.092f, 0.050f, 0.090f, 0.790f, 0.560f, 0.080f), new(-0.030f, -0.035f, 0.102f, 0.840f, 0.535f, 0.108f), new(-0.150f, -0.116f, 0.004f, 0.755f, 0.535f, 0.004f)],
                    Cloth(t), 0.45f, (_, c) => c == 4 ? 0.95f : 1, lod == 0 ? 9 : 7);
                break;
            case Dress.Hats.DarkHood:
                Arches(m, lod == 0
                    ? [new(0.158f, 0.082f, 0.078f, 0.772f, 0.565f, 0.060f), new(0.080f, 0.045f, 0.098f, 0.828f, 0.548f, 0.090f), new(0.000f, -0.010f, 0.104f, 0.846f, 0.538f, 0.106f), new(-0.090f, -0.085f, 0.080f, 0.812f, 0.532f, 0.092f), new(-0.165f, -0.122f, 0.004f, 0.740f, 0.535f, 0.004f)]
                    : [new(0.158f, 0.080f, 0.086f, 0.780f, 0.565f, 0.070f), new(0.000f, -0.010f, 0.108f, 0.850f, 0.538f, 0.108f), new(-0.160f, -0.120f, 0.004f, 0.745f, 0.535f, 0.004f)],
                    Cloth(t), 0.42f, null, lod == 0 ? 9 : 7);
                break;
            case Dress.Hats.Kerchief:
                // Tied at the nape.
                Arches(m, lod == 0
                    ? [new(0.080f, 0.032f, 0.086f, 0.778f, 0.662f, 0.084f), new(0.020f, -0.005f, 0.094f, 0.828f, 0.640f, 0.092f), new(-0.050f, -0.050f, 0.090f, 0.822f, 0.618f, 0.088f), new(-0.100f, -0.092f, 0.064f, 0.778f, 0.606f, 0.058f), new(-0.112f, -0.108f, 0.004f, 0.745f, 0.590f, 0.004f)]
                    : [new(0.085f, 0.032f, 0.090f, 0.785f, 0.650f, 0.088f), new(-0.030f, -0.035f, 0.098f, 0.835f, 0.620f, 0.094f), new(-0.112f, -0.108f, 0.004f, 0.745f, 0.590f, 0.004f)],
                    Cloth(t), 0.6f, null, lod == 0 ? 9 : 7);
                if (lod == 0)
                {
                    m.With(KitMaterial.Cloth, Tint.Scale(t, 0.9f));
                    m.Lathe(new Vector3(0, 0.500f, -0.112f), [new(0.040f, 0), new(0.012f, 0.115f)], 4, true, true);
                }
                break;
            case Dress.Hats.Wimple:
            case Dress.Hats.Veil:
                bool open = k.Hat == Dress.Hats.Veil;
                Arches(m, lod == 0
                    ? [new(open ? 0.060f : 0.088f, open ? 0.010f : 0.040f, 0.090f, 0.790f, 0.500f, 0.125f), new(0.015f, -0.010f, 0.099f, 0.832f, 0.480f, 0.150f), new(-0.050f, -0.055f, 0.095f, 0.828f, 0.455f, 0.150f), new(-0.108f, -0.125f, 0.070f, 0.785f, 0.415f, 0.125f), new(-0.126f, -0.158f, 0.004f, 0.740f, 0.395f, 0.004f)]
                    : [new(open ? 0.060f : 0.090f, 0.030f, 0.096f, 0.795f, 0.490f, 0.135f), new(-0.030f, -0.040f, 0.102f, 0.838f, 0.460f, 0.155f), new(-0.125f, -0.155f, 0.004f, 0.750f, 0.400f, 0.004f)],
                    Cloth(t), 0.62f, (_, c) => lod == 0 && c is 1 or 7 ? 0.9f : 1, lod == 0 ? 9 : 7);
                if (open && lod == 0) Turned(KitMaterial.Iron, k.HatTrim, 0.772f, [new(0.098f, 0), new(0.097f, 0.016f)], z: 0);
                break;
            case Dress.Hats.Circlet:
                Turned(KitMaterial.Iron, k.HatTrim, 0.758f, [new(0.096f, 0), new(0.099f, 0.020f)]);
                Turned(KitMaterial.Iron, Tint.Scale(k.HatTrim, 0.6f), 0.758f, [new(0.095f, 0), new(0.098f, 0.020f)], inward: true);
                if (lod == 0)
                {
                    m.With(KitMaterial.Iron, k.HatTrim);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = MathF.PI / 2 + MathF.Tau * i / 5;
                        var at = new Vector3(0.099f * 0.90f * MathF.Cos(a), 0.776f, 0.099f * 1.08f * MathF.Sin(a));
                        m.Pole(at, at + new Vector3(0, 0.026f, 0), 0.010f, 0.003f, 4);
                    }
                }
                break;
            case Dress.Hats.Hennin:
                Vector3 tip = new(0, 1.090f, -0.270f);
                m.With(KitMaterial.Cloth, t);
                m.Push(Weave.Frame(new Vector3(0, 0.745f, -0.018f), new Vector3(0, 0.80f, -0.58f), Vector3.UnitZ));
                m.Lathe(default, lod == 0 ? [new(0.099f, 0), new(0.094f, 0.035f), new(0.058f, 0.22f), new(0.020f, 0.41f)] : [new(0.100f, 0), new(0.020f, 0.41f)], sides, true, true);
                if (lod == 0) m.With(KitMaterial.Cloth, k.HatTrim).Lathe(default, [new(0.102f, 0.002f), new(0.098f, 0.030f)], sides);
                m.Pop();
                // The veil from its point.
                m.With(KitMaterial.Cloth, Tint.Rgb(0.95f, 0.93f, 0.88f));
                for (int side = 0; side < 2; side++)
                {
                    Vector3 off = new(0, 0, side == 0 ? 0.004f : -0.004f);
                    Vector3[] q = [new(0.012f, tip.Y, tip.Z), new(-0.012f, tip.Y, tip.Z), new(0.075f, 0.880f, -0.300f), new(-0.075f, 0.880f, -0.300f), new(0.105f, 0.560f, -0.225f), new(-0.105f, 0.560f, -0.225f)];
                    var p = new Vector3[6];
                    for (int j = 0; j < 6; j++) p[j] = q[side == 0 ? j ^ 1 : j] + off;
                    Weave.Skin(m, p, 3, 2, false, (_, _) => Cloth(m.Colour));
                }
                break;
            case Dress.Hats.Feathered:
                Turned(KitMaterial.Cloth, t, 0.742f, lod == 0 ? [new(0.098f, 0), new(0.126f, 0.012f), new(0.104f, 0.030f), new(0.088f, 0.066f), new(0.045f, 0.088f)] : [new(0.100f, 0), new(0.120f, 0.016f), new(0.050f, 0.086f)], true);
                m.With(KitMaterial.Cloth, k.HatTrim);
                Vector3 quill = new(0.085f, 0.765f, 0.045f);
                m.QuadBothFaces(quill, quill + new Vector3(0.030f, 0.085f, -0.085f), quill + new Vector3(0.030f, 0.190f, -0.260f), quill + new Vector3(0.012f, 0.100f, -0.180f), 0.006f);
                break;
            case Dress.Hats.Baker:
                Turned(KitMaterial.Canvas, Tint.Grey(0.92f), 0.740f, [new(0.099f, 0), new(0.100f, 0.028f)]);
                Turned(KitMaterial.Canvas, t, 0.768f, lod == 0 ? [new(0.098f, 0), new(0.128f, 0.030f), new(0.122f, 0.066f), new(0.055f, 0.092f)] : [new(0.098f, 0), new(0.130f, 0.045f), new(0.055f, 0.092f)], true, z: -0.012f);
                break;
            case Dress.Hats.Biretta:
                Turned(KitMaterial.Cloth, t, 0.750f, lod == 0 ? [new(0.094f, 0), new(0.096f, 0.050f), new(0.080f, 0.066f), new(0.015f, 0.074f)] : [new(0.095f, 0), new(0.092f, 0.055f), new(0.015f, 0.074f)], true);
                break;
            case Dress.Hats.Scholar:
                m.With(KitMaterial.Cloth, t);
                m.Push(new Vector3(0, 0.748f, -0.005f), MathF.PI / 4);
                m.Lathe(default, [new(0.108f, 0), new(0.112f, 0.030f), new(0.150f, 0.062f), new(0.030f, 0.080f)], 4, false, true);
                m.Pop();
                break;
        }
    }
}
