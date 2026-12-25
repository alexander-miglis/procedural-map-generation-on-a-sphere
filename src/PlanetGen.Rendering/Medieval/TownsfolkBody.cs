// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Puts flesh and clothes on a <see cref="Pose"/>. Which corners there are depends on the dress and the level
/// of detail alone, never on the pose, so that one pose can be mixed into the next.
/// </summary>
internal static partial class Folk
{
    public static void Draw(MoverMesh m, Dress k, Pose o, int lod)
    {
        m.Push(Matrix4x4.CreateScale(k.Height / 1.7f));
        Pose.Figure f = Shape(k);
        if (lod >= 2) Distant(m, k, o, f);
        else
        {
            for (int i = 0; i < 2; i++)
            {
                Leg(m, k, o, f, i, lod);
                Foot(m, k, o.Legs[i], lod);
            }
            if (k.UnderHem < k.Hem) Under(m, k, o, f, lod);
            Garment g = Coat(m, k, o, f, lod);
            if (k.Apron != Dress.Aprons.None) Apron(m, k, g, f, lod);
            if (k.Stole) Stole(m, k, g, lod);
            for (int i = 0; i < 2; i++) Arm(m, k, o, i, lod);
            if (k.Cape == Dress.Capes.Shoulders) Collar(m, k, o, f, lod);
            else if (k.Cape != Dress.Capes.None) Cloak(m, k, o, f, g, lod);
            Head(m, k, o, f, lod);
            Worn(m, k, o, f, g, lod);
        }
        for (int i = 0; i < 2; i++)
        {
            Thing t = i == 0 ? k.Left : k.Right;
            if (t == Thing.None) continue;
            m.Push(o.Arms[i].Held);
            Things.Draw(m, t, k, o, i, lod);
            m.Pop();
        }
        m.Pop();
    }

    // ---- the shape under the clothes ----

    private static readonly Pose.Girth[] Man =
    [
        new(0, 0.160f, 0.120f, -0.004f), new(0.07f, 0.150f, 0.114f, -0.002f), new(0.155f, 0.138f, 0.104f, 0), new(0.25f, 0.150f, 0.112f, 0.004f),
        new(0.35f, 0.171f, 0.122f, 0.008f), new(0.43f, 0.178f, 0.114f, 0.002f), new(0.49f, 0.158f, 0.086f, -0.008f), new(0.535f, 0.092f, 0.062f, -0.012f),
        new(0.578f, 0.050f, 0.052f, -0.010f)
    ];
    private static readonly Pose.Girth[] Woman =
    [
        new(0, 0.168f, 0.124f, -0.008f), new(0.07f, 0.152f, 0.115f, -0.004f), new(0.155f, 0.120f, 0.094f, 0), new(0.25f, 0.132f, 0.104f, 0.008f),
        new(0.35f, 0.148f, 0.120f, 0.018f), new(0.43f, 0.150f, 0.098f, 0.004f), new(0.49f, 0.138f, 0.076f, -0.008f), new(0.535f, 0.080f, 0.056f, -0.012f),
        new(0.578f, 0.045f, 0.047f, -0.010f)
    ];
    private static readonly float[] Paunch = [0.55f, 0.90f, 1, 0.70f, 0.25f, 0.05f, 0, 0, 0];

    private static Pose.Figure Shape(Dress k)
    {
        Pose.Girth[] from = k.Woman ? Woman : Man, trunk = new Pose.Girth[from.Length];
        for (int i = 0; i < from.Length; i++)
        {
            float b = k.Belly * Paunch[i], wide = i < from.Length - 2 ? k.Broad : 1;
            trunk[i] = new Pose.Girth(from[i].Y, from[i].X * wide + b * 0.8f, from[i].Z * (1 + (wide - 1) * 0.6f) + b, from[i].Middle + b * 0.55f);
            if (k.Quilted) trunk[i] = trunk[i] with { X = trunk[i].X + 0.010f, Z = trunk[i].Z + 0.010f };
        }
        return new Pose.Figure { Trunk = trunk, Skirt = 0.885f - k.Hem, Longest = 0.885f - MathF.Min(k.Hem, k.UnderHem), Room = new Vector2(k.Flare, 0.055f + k.Flare * 0.95f) };
    }

    private static Paint Cloth(uint tint) => new(tint, KitMaterial.Cloth);
    private static Paint Skin(Dress k) => new(k.Skin, KitMaterial.Plaster);

    /// <summary>How many columns go round the body, and the angle of the first: one of them is always the middle of the front.</summary>
    private static (int Count, float First) Round(int lod) => lod switch { 0 => (12, 0), 1 => (6, MathF.PI / 6), _ => (4, 0) };

    private static float Chance(Dress k, int a, int b) =>
        (float)Core.Landscape.Geo.Hash(k.Look * 31 + (int)k.Role, a, b);

    // ---- coats, gowns and tunics ----

    private static readonly float[] CoatNear = [0.07f, 0.155f, 0.25f, 0.35f, 0.43f, 0.49f, 0.535f, 0.578f], CoatMiddle = [0.155f, 0.36f, 0.49f, 0.578f], CoatFar = [0.47f, 0.578f];

    /// <summary>
    /// A coat as it was drawn, facets and all, so that what is laid on it lies on what is there and not on the
    /// smooth shape that is meant.
    /// </summary>
    private sealed record Garment(Vector3[] P, float[] T, int Around, float First)
    {
        public Vector3 At(float t, float a, float @out)
        {
            Vector3 p = On(t, a), up = On(t + 0.02f, a) - On(t - 0.02f, a), round = On(t, a + 0.15f) - On(t, a - 0.15f), n = Vector3.Cross(up, round);
            return n.LengthSquared() < 1e-12f ? p : p + Vector3.Normalize(n) * @out;
        }

        private Vector3 On(float t, float a)
        {
            int r = 1;
            while (r < T.Length - 1 && T[r] < t) r++;
            float v = Math.Clamp((t - T[r - 1]) / (T[r] - T[r - 1]), 0, 1), u = (a - First) / MathF.Tau * Around;
            int c = (int)MathF.Floor(u);
            u -= c;
            Vector3 P1(int row, int column) => P[row * Around + ((column % Around) + Around) % Around];
            return Vector3.Lerp(Vector3.Lerp(P1(r - 1, c), P1(r - 1, c + 1), u), Vector3.Lerp(P1(r, c), P1(r, c + 1), u), v);
        }
    }

    private static Garment Coat(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        (int n, float first) = Round(lod);
        var rows = new List<float> { -f.Skirt };
        int band = 0;
        if (k.Band > 0 && lod < 2)
        {
            rows.Add(-f.Skirt + k.Band * (lod == 0 ? 1 : 1.3f));
            band = 1;
        }
        // The cloth has to be able to bend where the knee does.
        if (lod < 2)
        {
            if (f.Skirt > 0.72f && lod == 0) rows.Add(-0.60f);
            if (f.Skirt > 0.52f) rows.Add(-0.43f);
            if (f.Skirt > 0.26f && lod == 0 || f.Skirt > 0.60f) rows.Add(-0.21f);
        }
        rows.Add(0);
        rows.AddRange(lod == 0 ? CoatNear : lod == 1 ? CoatMiddle : CoatFar);

        // A gown falls in folds and a short coat barely; nothing does above the belt.
        float fold = lod > 0 ? 0 : k.Quilted ? 0.004f : k.Gown ? 0.020f : 0.009f;
        var p = new Vector3[rows.Count * n];
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < n; c++)
            {
                float t = rows[r], deep = t < 0 ? MathF.Min(1, -t / MathF.Max(0.35f, f.Skirt)) : 0, a = first + MathF.Tau * c / n;
                if (k.Ragged && r == 0) t += 0.13f * Chance(k, c, 7) * (lod == 0 ? 1 : 0.6f);
                p[r * n + c] = o.Surface(f, t, a, (c % 2 == 0 ? 1 : -1) * fold * deep + (lod == 0 ? 0 : lod == 1 ? 0.008f : 0.02f));
            }

        bool bare = k.Woman && k.Role is Role.Noble or Role.Innkeeper or Role.Bard;
        Paint PaintOf(int r, int c)
        {
            float a = first + MathF.Tau * (c + 0.5f) / n;
            uint tint = k.Parted && MathF.Cos(a) < 0 ? k.Cloth2 : k.Cloth;
            if (band > 0 && r == 0) return Cloth(k.Trim);
            // Tailors' chalk lines: a patch wherever one had to go.
            if (k.Ragged && lod < 2 && Chance(k, r * 17 + c, 3) < 0.16f)
                tint = Chance(k, r * 17 + c, 5) < 0.5f ? Tint.Mix(k.Cloth, Tint.Rgb(0.62f, 0.55f, 0.42f), 0.55f) : Tint.Scale(k.Cloth, 0.62f);
            if (bare && lod == 0 && r >= rows.Count - 3 && MathF.Sin(a) > 0 && r >= rows.Count - 2) return Skin(k);
            return new Paint(tint, k.Fabric);
        }
        float Shade(int r, int c)
        {
            float t = rows[r], s = t < 0 ? 1 - 0.16f * MathF.Pow(-t / MathF.Max(0.3f, f.Skirt), 3) : 1;
            if (lod == 0 && c % 2 == 1 && t < 0.05f) s *= k.Quilted ? 0.80f : 1 - 0.13f * MathF.Min(1, 0.3f - t);
            if (k.Quilted && lod == 0 && c % 2 == 1) s *= 0.82f;
            // Little light gets under the arms.
            if (t is > 0.1f and < 0.46f) s *= 1 - 0.16f * MathF.Pow(MathF.Abs(MathF.Cos(first + MathF.Tau * c / n)), 4);
            return s;
        }
        Weave.Skin(m, p, rows.Count, n, true, PaintOf, Shade);
        Weave.Close(m, p.AsSpan(0, n), Inside(o, f.Skirt * 0.72f), Cloth(k.Cloth).Dark(0.35f));
        var g = new Garment(p, rows.ToArray(), n, first);
        if (lod > 0 || k.Belt == 0) return g;

        // The belt.
        var b = new Vector3[3 * n];
        bool rope = k.Role is Role.Monk or Role.Beggar;
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < n; c++)
                b[r * n + c] = g.At(rope ? 0.125f + 0.010f * r : 0.112f + 0.020f * r, first + MathF.Tau * c / n, r == 1 ? 0.013f : 0.003f);
        Weave.Skin(m, b, 3, n, true, (_, _) => new Paint(k.Belt, rope ? KitMaterial.Rope : KitMaterial.Hide));
        if (rope)
        {
            // Its end hangs down in front.
            Strip(m, g, [(0.12f, 1.40f), (0.0f, 1.42f), (-0.16f, 1.40f), (-0.30f, 1.42f)], 0.016f, 0.014f, new Paint(k.Belt, KitMaterial.Rope));
        }
        return g;
    }

    /// <summary>A place inside the skirt between the legs.</summary>
    private static Vector3 Inside(Pose o, float d) => (o.Along(0, MathF.Min(d, o.Lap) + Pose.Joint) + o.Along(1, MathF.Min(d, o.Lap) + Pose.Joint)) / 2;

    /// <summary>What hangs out from under the coat.</summary>
    private static void Under(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        (int n, float first) = Round(lod);
        float down = 0.885f - k.UnderHem;
        var under = new Pose.Figure { Trunk = f.Trunk, Skirt = down, Longest = down, Room = new Vector2(k.UnderHem < 0.3f ? 0.165f : k.Flare * 0.96f, k.UnderHem < 0.3f ? 0.20f : f.Room.Y * 0.96f) };
        float[] rows = down > 0.6f ? [-down, -0.60f, -MathF.Min(0.42f, f.Skirt - 0.03f)] : [-down, -(down + f.Skirt) / 2, -f.Skirt + 0.03f];
        var p = new Vector3[rows.Length * n];
        float fold = lod == 0 && k.UnderFabric == KitMaterial.Cloth ? 0.014f : 0;
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
                p[r * n + c] = o.Surface(under, rows[r], first + MathF.Tau * c / n, -0.010f + (c % 2 == 0 ? fold : -fold));
        var with = new Paint(k.Under, k.UnderFabric);
        Weave.Skin(m, p, rows.Length, n, true, (_, _) => with, (r, c) => (r == 0 ? 0.88f : 1) * (c % 2 == 0 ? 1 : 0.90f));
        Weave.Close(m, p.AsSpan(0, n), Inside(o, down * 0.75f), with.Dark(0.35f));
    }

    private static void Apron(MoverMesh m, Dress k, Garment g, Pose.Figure f, int lod)
    {
        bool bib = k.Apron == Dress.Aprons.Bib;
        float down = MathF.Min(f.Skirt - 0.05f, k.Role == Role.Smith ? 0.46f : k.Gown ? 0.58f : 0.36f);
        int n = lod == 0 ? 5 : 3;
        // As low as it goes, and then wherever the coat under it has a row of its own.
        Vector3 Over(float t) => new(t, 1.05f, 0.008f);
        var list = new List<Vector3> { Over(-down) with { Z = 0.010f } };
        foreach (float t in g.T)
            if (t > -down + 0.02f && t < 0.10f) list.Add(Over(t));
        list.Add(new(0.155f, 1.00f, 0.008f));
        if (bib)
        {
            if (lod == 0) list.Add(new(0.28f, 0.74f, 0.009f));
            list.Add(new(0.415f, 0.52f, 0.010f));
        }
        Vector3[] rows = list.ToArray();
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.PI / 2 + rows[r].Y * (2f * c / (n - 1) - 1);
                p[r * n + c] = g.At(rows[r].X, a, rows[r].Z);
            }
        // Cloth and leather both get what they are there to catch.
        bool dirty = k.Role is Role.Smith or Role.Craftsman or Role.Labourer or Role.Fisher;
        Weave.Skin(m, p, rows.Length, n, false, (_, _) => new Paint(k.ApronTint, k.ApronFabric),
                   (r, c) => (r == 0 ? 0.85f : 1) * (dirty && lod == 0 && r is >= 1 and <= 3 && c is > 0 and < 4 ? 0.80f : 1) * (c % 2 == 0 ? 1 : 0.94f));
        if (lod > 0 || !bib) return;
        // The loop round the neck.
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
            Strip(m, g, [(0.41f, MathF.PI / 2 - s * 0.44f), (0.50f, MathF.PI / 2 - s * 0.75f), (0.555f, MathF.PI / 2 - s * 1.5f)], 0.012f, 0.010f, new Paint(Tint.Scale(k.ApronTint, 0.85f), k.ApronFabric));
    }

    /// <summary>A band laid on the clothes along a row of places on them.</summary>
    /// <param name="half">Half its width, metres.</param>
    private static void Strip(MoverMesh m, Garment g, ReadOnlySpan<(float T, float A)> along, float half, float @out, Paint paint)
    {
        var p = new Vector3[along.Length * 2];
        var middle = new Vector3[along.Length];
        for (int i = 0; i < middle.Length; i++) middle[i] = g.At(along[i].T, along[i].A, @out);
        for (int i = 0; i < middle.Length; i++)
        {
            Vector3 way = Weave.Direction(middle[Math.Max(0, i - 1)], middle[Math.Min(middle.Length - 1, i + 1)]);
            Vector3 off = Weave.Direction(g.At(along[i].T, along[i].A, 0), g.At(along[i].T, along[i].A, 0.02f));
            Vector3 side = Vector3.Cross(off, way);
            side = side.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(side);
            p[i * 2] = middle[i] - side * half;
            p[i * 2 + 1] = middle[i] + side * half;
        }
        Weave.Skin(m, p, middle.Length, 2, false, (_, _) => paint);
    }

    private static void Stole(MoverMesh m, Dress k, Garment g, int lod)
    {
        var silk = Cloth(k.HatTrim);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            float a = MathF.PI / 2;
            if (lod == 0)
                Strip(m, g, [(-0.40f, a - s * 0.42f), (-0.2f, a - s * 0.44f), (0.02f, a - s * 0.44f), (0.20f, a - s * 0.44f), (0.38f, a - s * 0.42f), (0.50f, a - s * 0.70f), (0.565f, a - s * 1.4f)], 0.034f, 0.012f, silk);
            else Strip(m, g, [(-0.38f, a - s * 0.42f), (0.02f, a - s * 0.44f), (0.36f, a - s * 0.42f), (0.55f, a - s * 0.9f)], 0.04f, 0.035f, silk);
        }
    }

    // ---- capes ----

    /// <summary>Moves a corner of a cape out to where the arm under it lifts it.</summary>
    private static Vector3 OverArms(Pose o, Vector3 p, float room)
    {
        foreach (Pose.Arm arm in o.Arms)
        {
            Vector3 d = arm.Elbow - arm.Shoulder;
            float t = Math.Clamp(Vector3.Dot(p - arm.Shoulder, d) / d.LengthSquared(), 0, 1);
            Vector3 c = arm.Shoulder + d * t, off = p - c;
            float far = off.Length();
            if (far < room && far > 1e-4f) p = c + off * (room / far);
        }
        return p;
    }

    private static void Collar(MoverMesh m, Dress k, Pose o, Pose.Figure f, int lod)
    {
        (int n, float first) = Round(lod);
        // How high on the body, how far off it, and how much further over the shoulders.
        Vector3[] rows = lod == 0
            ? [new(0.300f, 0.055f, 0.045f), new(0.335f, 0.052f, 0.045f), new(0.42f, 0.040f, 0.040f), new(0.495f, 0.030f, 0.040f), new(0.545f, 0.026f, 0.010f), new(0.592f, 0.014f, 0)]
            : [new(0.300f, 0.075f, 0.04f), new(0.47f, 0.050f, 0.05f), new(0.590f, 0.020f, 0)];
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = first + MathF.Tau * c / n, side = MathF.Abs(MathF.Cos(a));
                float wave = lod == 0 && r < 2 ? c % 2 == 0 ? 0.008f : -0.006f : 0, low = k.Ragged && r == 0 ? 0.07f * Chance(k, c, 9) : 0;
                p[r * n + c] = o.Surface(f, rows[r].X + low, a, rows[r].Y + rows[r].Z * side * side + wave);
                if (r < rows.Length - 2) p[r * n + c] = OverArms(o, p[r * n + c], lod == 0 ? 0.072f : 0.085f);
            }
        Weave.Skin(m, p, rows.Length, n, true, (r, _) => Cloth(r == 0 && lod == 0 ? k.CapeTrim : k.CapeTint), (r, c) => lod == 0 && r < 3 && c % 2 == 1 ? 0.90f : 1);
        Weave.Close(m, p.AsSpan(0, n), Vector3.Transform(new Vector3(0, 0.47f, 0), o.Chest), Cloth(k.CapeTint).Dark(0.35f));
    }

    /// <summary>A cloak open in front: over the shoulders, behind the arms and down the back.</summary>
    private static void Cloak(MoverMesh m, Dress k, Pose o, Pose.Figure f, Garment g, int lod)
    {
        float down = k.Cape == Dress.Capes.Long ? MathF.Min(0.74f, MathF.Max(0.60f, f.Skirt - 0.06f)) : 0.22f;
        // How high, how far off the body, and how far round from the front it begins.
        var rows = new List<Vector3> { new(-down, 0.085f, 1.50f) };
        if (k.Cape == Dress.Capes.Long)
        {
            if (lod == 0) rows.Add(new(-down * 0.68f, 0.075f, 1.60f));
            rows.Add(new(-down * 0.34f, 0.068f, 1.68f));
        }
        rows.Add(new(0.02f, 0.062f, 1.72f));
        if (lod == 0) rows.Add(new(0.20f, 0.058f, 1.68f));
        rows.Add(new(0.35f, 0.050f, 1.42f));
        if (lod == 0) rows.Add(new(0.45f, 0.048f, 1.02f));
        rows.Add(new(0.505f, 0.048f, 0.78f));
        if (lod == 0) rows.Add(new(0.548f, 0.030f, 0.62f));
        rows.Add(new(0.592f, 0.014f, 0.50f));
        int n = lod == 0 ? 10 : 6;
        var skirt = new Pose.Figure { Trunk = f.Trunk, Skirt = MathF.Max(down, 0.3f), Longest = f.Longest, Room = f.Room };
        var p = new Vector3[rows.Count * n];
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.PI / 2 + rows[r].Z + (MathF.Tau - 2 * rows[r].Z) * c / (n - 1), t = rows[r].X, side = MathF.Abs(MathF.Cos(a));
                float fold = lod == 0 && t < 0.4f ? (c % 2 == 0 ? 0.014f : -0.012f) * Math.Clamp(0.5f - t, 0, 1) : 0;
                float over = t > 0.3f ? 0.028f * side * side : 0;
                Vector3 at = o.Surface(skirt, t, a, rows[r].Y + fold + over + (lod == 1 ? 0.012f : 0));
                // It hangs from the shoulders, so the small of the back and the seat do not draw it in.
                if (t > 0.40f && t < 0.58f) at = OverArms(o, at, lod == 0 ? 0.076f : 0.085f);
                p[r * n + c] = at;
            }
        bool lined = k.Cape == Dress.Capes.Long && k.Role is Role.Noble or Role.Captain;
        Weave.Skin(m, p, rows.Count, n, false, (r, c) => Cloth(lod == 0 && (c == 0 || c == n - 2) && lined ? k.CapeTrim : k.CapeTint), (r, c) => (lod == 0 && c % 2 == 1 ? 0.88f : 1) * (r == 0 ? 0.88f : 1));
        // The other side of it.
        var inside = new Vector3[p.Length];
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < n; c++)
            {
                Vector3 up = p[Math.Min(r + 1, rows.Count - 1) * n + c] - p[Math.Max(r - 1, 0) * n + c], round = p[r * n + Math.Min(c + 1, n - 1)] - p[r * n + Math.Max(c - 1, 0)];
                Vector3 off = Vector3.Cross(up, round);
                inside[r * n + c] = p[r * n + c] - (off.LengthSquared() < 1e-12f ? default : Vector3.Normalize(off) * 0.003f);
            }
        Weave.Skin(m, inside, rows.Count, n, false, (_, _) => Cloth(k.CapeTint).Dark(0.55f), inside: true);
        if (lod > 0) return;
        // What keeps it on: a cord from edge to edge, or a chain for those who can pay for one.
        m.With(lined ? KitMaterial.Iron : KitMaterial.Rope, lined ? Tint.Rgb(1, 0.80f, 0.42f) : Tint.Scale(k.CapeTint, 0.6f));
        Vector3 left = p[(rows.Count - 3) * n + n - 1], right = p[(rows.Count - 3) * n], breast = g.At(0.47f, MathF.PI / 2, 0.012f);
        Vector3[] cord = Weave.Limb([left, Vector3.Lerp(left, breast, 0.6f) + Weave.Direction(o.Chest.Translation, breast) * 0.012f, breast, Vector3.Lerp(right, breast, 0.6f) + Weave.Direction(o.Chest.Translation, breast) * 0.012f, right],
                                    Vector3.TransformNormal(Vector3.UnitY, o.Chest), [new(0.009f, 0.007f, 0), new(0.009f, 0.007f, 0), new(0.010f, 0.008f, 0), new(0.009f, 0.007f, 0), new(0.009f, 0.007f, 0)], 3);
        Weave.Skin(m, cord, 5, 3, true, (_, _) => new Paint(m.Colour, m.Material));
    }

    // ---- legs and feet ----

    private static void Leg(MoverMesh m, Dress k, Pose o, Pose.Figure f, int i, int lod)
    {
        Pose.Leg leg = o.Legs[i];
        bool gown = MathF.Min(k.Hem, k.UnderHem) < 0.33f;
        float s = k.Woman ? 0.94f : 1;
        // Along the leg: how far, how wide, how deep, and the calf that sits behind the bone.
        Vector4[] rings = lod == 0
            ? gown ? [new(0.58f, 0.055f, 0.062f, -0.012f), new(0.72f, 0.044f, 0.050f, -0.006f), new(0.84f, 0.037f, 0.042f, 0)]
                : [new(0.13f, 0.082f, 0.088f, 0), new(0.33f, 0.066f, 0.070f, 0.002f), new(0.43f, 0.054f, 0.058f, 0.004f), new(0.56f, 0.056f, 0.062f, -0.014f), new(0.72f, 0.043f, 0.048f, -0.006f), new(0.84f, 0.037f, 0.042f, 0)]
            : gown ? [new(0.56f, 0.06f, 0.065f, 0), new(0.84f, 0.045f, 0.050f, 0)]
                : [new(0.14f, 0.092f, 0.095f, 0), new(0.43f, 0.062f, 0.066f, 0), new(0.84f, 0.046f, 0.052f, 0)];
        var path = new Vector3[rings.Length];
        var radii = new Vector3[rings.Length];
        for (int r = 0; r < rings.Length; r++)
        {
            path[r] = o.Along(i, rings[r].X);
            radii[r] = new Vector3(rings[r].Y * s, rings[r].Z * s, rings[r].W);
            if (k.Boots && rings[r].X > 0.55f) radii[r] += new Vector3(0.007f, 0.007f, 0);
        }
        int sides = lod == 0 ? 6 : 4;
        var hose = Cloth(k.Hose);
        Vector3[] p = Weave.Limb(path, leg.Hinge, radii, sides);
        Weave.Skin(m, p, path.Length, sides, true, (r, _) =>
        {
            float d = rings[r].X;
            if (k.Boots && d > 0.5f) return new Paint(k.Shoe, KitMaterial.Hide);
            return k.BareLegs && d > 0.3f ? Skin(k) : hose;
        });
    }

    private static void Foot(MoverMesh m, Dress k, Pose.Leg leg, int lod)
    {
        // From the heel to the toe: how far, half the width, the height.
        ReadOnlySpan<Vector3> near = [new(-0.078f, 0.020f, 0.045f), new(-0.060f, 0.034f, 0.088f), new(0.012f, 0.039f, 0.108f), new(0.085f, 0.045f, 0.060f), new(0.140f, 0.037f, 0.036f), new(0.168f, 0.014f, 0.022f)];
        ReadOnlySpan<Vector3> middle = [new(-0.075f, 0.034f, 0.085f), new(0.02f, 0.042f, 0.100f), new(0.165f, 0.026f, 0.030f)];
        ReadOnlySpan<Vector3> rows = lod == 0 ? near : middle;
        int n = lod == 0 ? 6 : 4;
        Vector3 y = Vector3.Normalize(leg.Up), z = Vector3.Normalize(leg.Toe - y * Vector3.Dot(leg.Toe, y)), x = Vector3.Cross(y, z);
        Vector3 sole = leg.Ankle - y * Pose.AnkleHeight;
        float s = (k.Woman ? 0.92f : 1) * (k.Boots ? 1.06f : 1);
        var p = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++)
            {
                float a = MathF.Tau * c / n + (n == 4 ? MathF.PI / 4 : 0), side = MathF.Cos(a), up = -MathF.Sin(a);
                // Flat underneath, and round on top.
                float h = up > 0.01f ? rows[r].Z * (n == 4 ? 1 : 0.35f + 0.65f * up) : up < -0.01f ? 0 : rows[r].Z * 0.35f;
                if (up < -0.01f) side *= 1.35f;
                if (n == 4) side *= up > 0 ? 0.9f : 1.3f;
                p[r * n + c] = sole + x * (side * rows[r].Y * s) + y * h + z * rows[r].X;
            }
        var with = k.Barefoot ? Skin(k) : new Paint(k.Shoe, KitMaterial.Hide);
        Weave.Skin(m, p, rows.Length, n, true, (_, _) => with, (r, _) => k.Barefoot ? 0.92f : 1);
        var back = new Vector3[n];
        for (int c = 0; c < n; c++) back[c] = p[c];
        Vector3 Middle(ReadOnlySpan<Vector3> ring)
        {
            Vector3 sum = default;
            foreach (Vector3 q in ring) sum += q / ring.Length;
            return sum;
        }
        Weave.Close(m, back, Middle(back), with);
        for (int c = 0; c < n; c++) back[c] = p[(rows.Length - 1) * n + n - 1 - c];
        Weave.Close(m, back, Middle(back), with);
    }

    // ---- arms and hands ----

    private static void Arm(MoverMesh m, Dress k, Pose o, int i, int lod)
    {
        Pose.Arm arm = o.Arms[i];
        float s = i == 0 ? 1 : -1, stout = (k.Woman ? 0.88f : 1) * (0.5f + 0.5f * k.Broad) * (k.Role == Role.Smith ? 1.12f : 1);
        if (k.Quilted) stout *= 1.10f;
        bool cape = k.Cape != Dress.Capes.None;
        float cut = 0.5f + 0.5f * Math.Clamp((k.SleeveTo - 0.4f) / 0.6f, 0.08f, 1);
        bool rolled = cut < 0.95f, wide = k.Wide && !rolled;
        Vector3 On(float u) => u < 0.5f ? Vector3.Lerp(arm.Shoulder, arm.Elbow, u * 2) : Vector3.Lerp(arm.Elbow, arm.Wrist, u * 2 - 1);
        float in0 = k.Woman ? 0.095f : 0.110f;
        Vector3 root = Vector3.Transform(new Vector3(s * in0 * k.Broad, 0.488f + arm.Shrug * 0.6f, -0.004f), o.Chest);
        var sleeve = new Paint(k.Sleeve, k.SleeveFabric);
        Paint skin = Skin(k);

        if (lod > 0)
        {
            Vector3 along = Weave.Direction(arm.Elbow, arm.Wrist);
            Vector3[] path = [root, On(0.02f), On(0.5f), On(0.90f), arm.Wrist + along * 0.055f];
            float w = wide ? 0.075f : 0.044f;
            Vector3[] radii = [new(0.045f, 0.05f, 0), new(0.064f, 0.066f, 0), new(0.052f, 0.052f, 0), new(w, w, 0), new(0.036f, 0.038f, 0)];
            for (int r = 0; r < radii.Length; r++) radii[r] *= stout;
            Vector3[] q = Weave.Limb(path, arm.Hinge, radii, 4);
            Weave.Skin(m, q, path.Length, 4, true, (r, _) => r == 3 || rolled && r == 2 ? skin : sleeve);
            Weave.Close(m, [q[^1], q[^2], q[^3], q[^4]], path[^1], skin);
            return;
        }

        // The sleeve, a step in where it is rolled up, and the forearm.
        float a = wide ? 0.80f : rolled ? cut : 0.80f, b = rolled ? 0.76f + 0.2f * (cut - 0.5f) : a;
        Vector3[] line = rolled
            ? [root, On(0.03f), On(0.26f), On(0.5f), On(cut), On(cut + 0.004f), On(MathF.Max(b, cut + 0.05f)), On(0.95f)]
            : [root, On(0.03f), On(0.26f), On(0.5f), On(0.62f), On(0.80f), On(0.94f), On(0.945f)];
        float open = wide ? 0.080f : 0.036f;
        Vector3[] size = rolled
            ? [new(0.040f, 0.046f, 0), new(cape ? 0.052f : 0.058f, cape ? 0.054f : 0.062f, 0), new(0.050f, 0.054f, 0), new(0.047f, 0.050f, 0), new(0.049f, 0.051f, 0), new(0.038f, 0.040f, 0), new(0.036f, 0.038f, 0), new(0.025f, 0.028f, 0)]
            : [new(0.040f, 0.046f, 0), new(cape ? 0.052f : 0.058f, cape ? 0.054f : 0.062f, 0), new(0.050f, 0.054f, 0), new(0.046f, 0.049f, 0), new(wide ? 0.052f : 0.045f, wide ? 0.056f : 0.046f, 0), new(wide ? 0.062f : 0.040f, wide ? 0.068f : 0.041f, 0), new(open * 0.92f, open, 0), new(0.026f, 0.029f, 0)];
        for (int r = 0; r < size.Length; r++) size[r] *= stout;
        // A wide sleeve hangs from the wrist.
        if (wide)
        {
            line[5].Y -= 0.018f;
            line[6].Y -= 0.034f;
        }
        const int n = 6;
        Vector3[] p = Weave.Limb(line, arm.Hinge, size, n);
        Weave.Skin(m, p, line.Length, n, true,
                   (r, _) => rolled ? r >= 5 ? skin : r == 4 ? sleeve.Dark(0.7f) : sleeve : r == 6 ? sleeve.Dark(0.45f) : wide && k.Band > 0 && r == 5 ? Cloth(k.Trim) : sleeve,
                   (r, c) => k.Quilted && c % 2 == 1 ? 0.85f : 1);
        Hand(m, k, arm, s, Weave.Direction(arm.Elbow, arm.Wrist), i == 0 ? k.Left : k.Right);
    }

    private static void Hand(MoverMesh m, Dress k, Pose.Arm arm, float s, Vector3 forearm, Thing held)
    {
        Vector3 way = arm.Fingers ?? forearm, from = arm.Wrist - forearm * 0.022f;
        bool fist = !arm.Open && (held != Thing.None || arm.Fingers is null);
        Vector3 hinge = arm.Hinge - way * Vector3.Dot(arm.Hinge, way);
        hinge = hinge.LengthSquared() < 1e-3f ? Vector3.Normalize(Vector3.Cross(way, MathF.Abs(way.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ)) : Vector3.Normalize(hinge);
        float f = k.Woman ? 0.88f : 1;
        Vector3[] line = fist
            ? [from - forearm * 0.03f, from + way * 0.012f, from + way * 0.048f, from + way * 0.078f]
            : [from - forearm * 0.03f, from + way * 0.030f, from + way * 0.075f, from + way * 0.128f];
        Vector3[] size = fist
            ? [new(0.022f, 0.026f, 0), new(0.027f, 0.036f, 0), new(0.030f, 0.040f, 0), new(0.020f, 0.030f, 0)]
            : [new(0.021f, 0.026f, 0), new(0.018f, 0.038f, 0), new(0.015f, 0.038f, 0), new(0.008f, 0.022f, 0)];
        for (int r = 0; r < size.Length; r++) size[r] *= f;
        const int n = 6;
        Vector3[] p = Weave.Limb(line, hinge, size, n);
        Paint skin = Skin(k);
        Weave.Skin(m, p, line.Length, n, true, (_, _) => skin);
        var tip = new Vector3[n];
        for (int c = 0; c < n; c++) tip[c] = p[(line.Length - 1) * n + n - 1 - c];
        Weave.Close(m, tip, line[^1], skin);
        // The thumb, on the side away from the elbow.
        Vector3 inner = -Vector3.Cross(hinge, way), at = from + way * 0.018f + inner * (0.026f * f);
        Vector3 end = at + Vector3.Normalize(way * 0.8f + inner * (fist ? 0.1f : 0.6f)) * (0.055f * f);
        Vector3[] thumb = Weave.Limb([at, end], hinge, [new(0.012f, 0.013f, 0), new(0.008f, 0.008f, 0)], 3);
        Weave.Skin(m, thumb, 2, 3, true, (_, _) => skin.Dark(0.94f));
        Weave.Close(m, [thumb[5], thumb[4], thumb[3]], end, skin.Dark(0.94f));
    }

    // ---- far off ----

    /// <summary>Somebody a few pixels tall: a coat, two legs, two arms, and a head with something on it.</summary>
    private static void Distant(MoverMesh m, Dress k, Pose o, Pose.Figure f)
    {
        bool gown = MathF.Min(k.Hem, k.UnderHem) < 0.33f;
        if (!gown)
            for (int i = 0; i < 2; i++)
            {
                Pose.Leg leg = o.Legs[i];
                Vector3 toe = leg.Ankle - leg.Up * 0.07f + leg.Toe * 0.05f;
                Vector3[] p = Weave.Limb([o.Along(i, MathF.Min(0.40f, f.Skirt - 0.02f)), toe], leg.Hinge, [new(0.075f, 0.075f, 0), new(0.055f, 0.075f, 0)], 3);
                Weave.Skin(m, p, 2, 3, true, (_, _) => k.BareLegs ? Skin(k) : Cloth(Tint.Mix(k.Hose, k.Shoe, 0.35f)));
            }
        Pose.Figure all = gown && k.UnderHem < k.Hem ? new Pose.Figure { Trunk = f.Trunk, Skirt = 0.885f - k.UnderHem, Longest = f.Longest, Room = f.Room } : f;
        // A coat of four sides has to be wider than one of twelve to cover as much.
        const int n = 4;
        float[] rows = [-all.Skirt, 0, 0.47f, 0.60f];
        var q = new Vector3[rows.Length * n];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < n; c++) q[r * n + c] = o.Surface(all, MathF.Min(rows[r], 0.578f), MathF.Tau * c / n, r == 3 ? 0.012f : r == 2 ? 0.045f : 0.030f);
        bool apron = k.Apron != Dress.Aprons.None, cloak = k.Cape is Dress.Capes.Long or Dress.Capes.Short;
        Weave.Skin(m, q, rows.Length, n, true, (r, c) =>
        {
            bool front = c is 0 or 1;
            if (r == 2 && k.Cape != Dress.Capes.None || !front && cloak) return Cloth(k.CapeTint);
            if (front && apron && (r == 0 || r == 1 && k.Apron == Dress.Aprons.Bib)) return Cloth(Tint.Mix(k.ApronTint, k.Cloth, 0.25f));
            if (r == 0 && gown && k.UnderHem < k.Hem) return Cloth(Tint.Mix(k.Under, k.Cloth, 0.4f));
            return Cloth(k.Parted && c is 1 or 2 ? k.Cloth2 : k.Cloth);
        });
        for (int i = 0; i < 2; i++)
        {
            Pose.Arm arm = o.Arms[i];
            Vector3 elbow = arm.Elbow - (arm.Shoulder + arm.Wrist) / 2;
            Vector3[] p = Weave.Limb([arm.Shoulder, arm.Wrist + elbow * 0.15f], arm.Hinge, [new(0.065f, 0.065f, 0), new(k.Wide ? 0.075f : 0.05f, k.Wide ? 0.075f : 0.05f, 0)], 3);
            Weave.Skin(m, p, 2, 3, true, (_, _) => Cloth(k.SleeveTo < 0.65f ? Tint.Mix(k.Sleeve, k.Skin, 0.5f) : k.Sleeve));
        }
        DistantHead(m, k, o);
        if (k.Sack || k.HeadBasket || k.Drum)
        {
            m.Push(k.HeadBasket ? o.Skull : k.Drum ? o.Pelvis : o.Chest);
            m.With(KitMaterial.Canvas, k.Drum ? k.Realm1 : Tint.Rgb(0.78f, 0.68f, 0.50f));
            if (k.HeadBasket) m.Lathe(new Vector3(0, 0.82f, 0), [new(0.14f, 0), new(0.20f, 0.16f)], 4, false, true);
            else if (k.Drum) m.Lathe(new Vector3(0.10f, -0.20f, 0.34f), [new(0.19f, 0), new(0.19f, 0.30f)], 4, false, true);
            else if (k.Role == Role.Thief) m.Lathe(new Vector3(-0.10f, 0.05f, -0.27f), [new(0.17f, 0), new(0.06f, 0.42f)], 4, true);
            else m.Beam(new Vector3(-0.21f, 0.62f, -0.36f), new Vector3(-0.21f, 0.62f, 0.26f), 0.27f, 0.24f, Vector3.UnitY);
            m.Pop();
        }
    }
}
