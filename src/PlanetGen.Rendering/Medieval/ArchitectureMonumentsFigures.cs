// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What stands on the plinths: people, horses, lions and eagles in stone or bronze.
public static partial class Architecture
{
    private enum Likeness { King, Saint, Warrior, Scholar, Queen }

    /// <summary>What a figure is cut or cast from.</summary>
    /// <param name="Settled">What the weather leaves on the faces that look up: verdigris, lichen, or nothing.</param>
    private readonly record struct MonumentFinish(KitMaterial Material, uint Tint, uint Settled);

    private static readonly MonumentFinish
        MonumentBronze = new(KitMaterial.Plaster, Rgb(0.40f, 0.30f, 0.19f), Rgb(0.36f, 0.56f, 0.48f)),
        MonumentGilt = new(KitMaterial.Plaster, Rgb(1.00f, 0.74f, 0.27f), Rgb(1.00f, 0.84f, 0.42f)),
        MonumentGranite = new(KitMaterial.Plaster, Rgb(0.50f, 0.51f, 0.53f), Rgb(0.55f, 0.57f, 0.47f)),
        MonumentMarble = new(KitMaterial.Plaster, Rgb(0.97f, 0.96f, 0.93f), Rgb(0.86f, 0.86f, 0.82f)),
        MonumentLimestone = new(KitMaterial.Plaster, Rgb(0.90f, 0.85f, 0.73f), Rgb(0.72f, 0.70f, 0.60f)),
        MonumentOak = new(KitMaterial.Timber, Rgb(0.52f, 0.42f, 0.34f), Rgb(0.62f, 0.56f, 0.48f));

    /// <summary>
    /// Puts a figure into a building as sculpture. Of its colours only light and dark are kept, as the
    /// depth of the carving; everything else is one block of stone or one pour of metal.
    /// </summary>
    private static void Sculpt(Mason m, MoverMesh figure, in MonumentFinish finish, Vector3 at, float turn, float scale)
    {
        var spin = Matrix4x4.CreateRotationY(turn);
        uint first = (uint)m.Mesh.Vertices.Count;
        foreach (KitVertex v in figure.Mesh.Vertices)
        {
            Vector3 n = Vector3.TransformNormal(v.Normal, spin), tone = Unpack(v.Tint);
            float depth = Math.Clamp(0.22f + 0.82f * (tone.X * 0.3f + tone.Y * 0.6f + tone.Z * 0.1f), 0.42f, 1);
            if (n.Y < -0.3f) depth *= 0.72f;
            uint tint = Times(Mix(finish.Tint, finish.Settled, 0.7f * Smooth(n.Y / 0.9f)), depth);
            m.Mesh.Vertices.Add(new KitVertex(Vector3.Transform(v.Position * scale, spin) + at, n, v.Uv * scale, tint, finish.Material));
        }
        var from = figure.Mesh.Indices;
        for (int k = 0; k < from.Count; k += 3)
        {
            KitVertex a = m.Mesh.Vertices[(int)(first + from[k])], b = m.Mesh.Vertices[(int)(first + from[k + 1])], c = m.Mesh.Vertices[(int)(first + from[k + 2])];
            Vector3 face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (face.Length() < 2e-5f) continue;
            face = Vector3.Normalize(face);
            Vector2 du = b.Uv - a.Uv, dv = c.Uv - a.Uv;
            float spread = (du.X * dv.Y - du.Y * dv.X) / Vector3.Cross(b.Position - a.Position, c.Position - a.Position).Length();
            if (spread is < 0.3f or > 4)
            {
                // Where the skin of the living creature is stretched thin, the stone is laid flat on the face instead.
                Vector3 right = Vector3.Normalize(b.Position - a.Position), up = Vector3.Cross(face, right);
                foreach (KitVertex v in (ReadOnlySpan<KitVertex>)[a, b, c])
                {
                    Vector3 to = v.Position - a.Position, n = Vector3.Dot(v.Normal, face) < 0.12f ? face : v.Normal;
                    m.Mesh.Vertices.Add(v with { Normal = n, Uv = a.Uv + new Vector2(Vector3.Dot(to, right), Vector3.Dot(to, up)) });
                    m.Mesh.Indices.Add((uint)m.Mesh.Vertices.Count - 1);
                }
                continue;
            }
            foreach (int j in (ReadOnlySpan<int>)[0, 1, 2])
            {
                uint id = first + from[k + j];
                KitVertex v = m.Mesh.Vertices[(int)id];
                float along = Vector3.Dot(v.Normal, face);
                // On thin limbs the smoothed light can end up behind the face; it gets a corner of its own.
                if (along < 0.12f)
                {
                    m.Mesh.Vertices.Add(v with { Normal = Vector3.Normalize(v.Normal + face * (0.35f - along)) });
                    id = (uint)m.Mesh.Vertices.Count - 1;
                }
                m.Mesh.Indices.Add(id);
            }
        }
    }

    private static void MonumentBall(MoverMesh m, Vector3 centre, float radius, int sides)
    {
        int rows = Math.Max(2, sides / 2);
        var profile = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++)
        {
            float a = MathF.PI * i / rows;
            profile[i] = new(Math.Max(0.02f * radius, radius * MathF.Sin(a)), -radius * MathF.Cos(a));
        }
        m.Lathe(centre, profile, sides);
    }

    /// <summary>
    /// A flat piece with a thickness: the head of an axe, a wing. It may be hollow somewhere, as long as every
    /// corner can be seen from the first.
    /// </summary>
    private static void MonumentPlate(MoverMesh m, ReadOnlySpan<Vector3> corners, Vector3 thick)
    {
        int n = corners.Length;
        Vector3[] outline = corners.ToArray();
        Vector3 area = Vector3.Zero;
        for (int i = 1; i + 1 < n; i++) area += Vector3.Cross(outline[i] - outline[0], outline[i + 1] - outline[0]);
        if (Vector3.Dot(area, thick) < 0) Array.Reverse(outline, 1, n - 1);
        var front = new Vector3[n];
        var back = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            front[i] = outline[i] + thick / 2;
            back[(n - i) % n] = outline[i] - thick / 2;
        }
        m.Flat(front);
        m.Flat(back);
        for (int i = 0; i < n; i++)
        {
            Vector3 a = outline[i], b = outline[(i + 1) % n];
            m.Flat([a - thick / 2, b - thick / 2, b + thick / 2, a + thick / 2]);
        }
    }

    /// <summary>
    /// A gown or a cloak with its folds cut deep, which is what tells carved cloth from worn cloth at twenty paces.
    /// </summary>
    /// <param name="rows">Height, half width, half depth, and how deep the folds are there, from the hem up.</param>
    /// <param name="from">Where it begins and ends, in turns from the left hand forwards; a whole turn is a gown.</param>
    private static void MonumentFolds(MoverMesh m, ReadOnlySpan<Vector4> rows, int columns, int folds, float from, float to, float twist)
    {
        Vector4[] r = rows.ToArray();
        bool whole = to - from > 0.99f;
        Vector3 Point(int i, int c, float grow)
        {
            float t = from + (to - from) * (whole ? c % columns : c) / columns, a = MathF.Tau * t;
            float fold = 1 + r[i].W * Fold(i, c);
            return new Vector3(r[i].Y * grow * fold * MathF.Cos(a), r[i].X, r[i].Z * grow * fold * MathF.Sin(a));
        }
        // A crest, a slope and a deep narrow furrow, not a wave.
        float Fold(int i, int c)
        {
            float t = folds * (whole ? c % columns : c) / (float)columns + twist * i;
            t -= MathF.Floor(t);
            return t < 0.62f ? MathF.Cos(t / 0.62f * MathF.PI * 0.9f) : -1.2f + (t - 0.62f) / 0.38f * 2.2f;
        }
        uint Shade(int i, int c) => Tint.Grey(Math.Clamp(0.84f + 0.36f * Fold(i, c) * Math.Min(1, r[i].W * 12), 0.36f, 1));
        Vector2 Uv(int i, int c) => new(r[i].X, c * 1.6f * (to - from) / columns);
        m.Sheet(r.Length, columns + 1, (i, c) => Point(i, c, 1), Uv, Shade, whole);
        int last = r.Length - 1;
        if (whole)
        {
            var hem = new Vector3[columns];
            for (int c = 0; c < columns; c++) hem[c] = Point(0, c, 1);
            // A fan across the scalloped hem folds over itself nowhere as long as it starts in the middle.
            for (int c = 0; c < columns; c++) m.Flat([new(0, r[0].X, 0), hem[c], hem[(c + 1) % columns]], Tint.Grey(0.4f));
            // Closed at the belt too, or one looks down into the skirt.
            for (int c = 0; c < columns; c += 2) m.Flat([new(0, r[last].X + 0.01f, 0), Point(last, (c + 2) % columns, 1), Point(last, c, 1)], Tint.Grey(0.5f));
            return;
        }
        const float inside = 0.90f;
        m.Sheet(r.Length, columns + 1, (i, c) => Point(i, columns - c, inside), Uv, (_, _) => Tint.Grey(0.72f));
        for (int i = 0; i < last; i++)
        {
            m.Flat([Point(i, 0, 1), Point(i, 0, inside), Point(i + 1, 0, inside), Point(i + 1, 0, 1)], Tint.Grey(0.95f));
            m.Flat([Point(i, columns, inside), Point(i, columns, 1), Point(i + 1, columns, 1), Point(i + 1, columns, inside)], Tint.Grey(0.95f));
        }
        for (int c = 0; c < columns; c++)
        {
            // Triangle by triangle: over a steep fold the four corners do not lie in one plane.
            Vector3 a = Point(0, c, 1), b = Point(0, c + 1, 1), d = Point(0, c + 1, inside), e = Point(0, c, inside);
            m.Flat([a, b, d], Tint.Grey(0.5f));
            m.Flat([a, d, e], Tint.Grey(0.5f));
            (a, b, d, e) = (Point(last, c, inside), Point(last, c + 1, inside), Point(last, c + 1, 1), Point(last, c, 1));
            m.Flat([a, b, d], Tint.Grey(1));
            m.Flat([a, d, e], Tint.Grey(1));
        }
    }

    private static void MonumentCrown(MoverMesh m, float y, float z, int lod)
    {
        int sides = lod == 0 ? 10 : 5;
        m.Colour = Tint.Grey(0.95f);
        m.Lathe(new(0, y, z), [new(0.098f, 0), new(0.104f, 0.03f), new(0.118f, 0.085f)], sides, true, true);
        if (lod > 0) return;
        for (int i = 0; i < 6; i++)
        {
            float a = MathF.Tau * i / 6;
            Vector3 at = new(MathF.Cos(a) * 0.106f, y + 0.07f, z + MathF.Sin(a) * 0.106f);
            m.Pole(at, at + new Vector3(MathF.Cos(a) * 0.012f, 0.075f, MathF.Sin(a) * 0.012f), 0.024f, 0.006f, 4);
        }
    }

    /// <summary>A pointed helmet with a bar down over the nose, worn on a mail hood or on bare hair.</summary>
    private static void MonumentHelm(MoverMesh m, float y, int lod)
    {
        m.Colour = Tint.Grey(0.98f);
        m.Lathe(new(0, y, 0.004f), [new(0.112f, 0), new(0.120f, 0.045f), new(0.108f, 0.115f), new(0.070f, 0.185f), new(0.012f, 0.235f)], lod == 0 ? 10 : 5, true, true);
        if (lod == 0) m.Beam(new(0, y + 0.05f, 0.122f), new(0, y - 0.055f, 0.140f), 0.026f, 0.014f, Vector3.UnitZ);
    }

    /// <summary>A sword from its pommel to its point.</summary>
    private static void MonumentSword(MoverMesh m, Vector3 pommel, Vector3 point, Vector3 flat, int lod)
    {
        Vector3 along = Vector3.Normalize(point - pommel), across = Vector3.Normalize(Vector3.Cross(flat, along));
        m.Colour = Tint.Grey(0.96f);
        Vector3 guard = pommel + along * 0.21f;
        m.Beam(guard, point, 0.062f, 0.022f, flat, taper: 0.35f);
        m.Beam(guard - across * 0.15f, guard + across * 0.15f, 0.04f, 0.036f, along);
        if (lod > 0) return;
        m.Pole(pommel, guard, 0.020f, 0.017f, 5);
        MonumentBall(m, pommel, 0.036f, 6);
    }

    /// <summary>
    /// A standing figure, 1.7 m from sole to crown of the head, in the garb of its culture. Faces +z.
    /// </summary>
    /// <param name="lod">Past the far level there is 3, a mere peg for a figure that is one of many on a far model.</param>
    private static MoverMesh MonumentPerson(Likeness who, Culture culture, int seed, int lod)
    {
        var rng = new Rng(seed * 13 + 11);
        var m = new MoverMesh("figure");
        uint flesh = Tint.Grey(0.97f), cloth = Tint.Grey(0.88f), hair = Tint.Grey(0.70f), dark = Tint.Grey(0.62f);
        bool norse = culture == Culture.Norse, second = Chance(rng, 0.5f), bearded = Chance(rng, 0.6f);
        var look = new People.Look
        {
            Height = 1.7f, Skin = flesh, Hair = hair, Cloth = cloth, Cloth2 = cloth, Sleeve = Tint.Grey(0.93f), Hose = Tint.Grey(0.85f),
            Shoe = dark, HatTint = Tint.Grey(0.92f), Belt = dark, Trim = Tint.Grey(0.8f), MantleTint = Tint.Grey(0.94f), Beard = bearded || norse
        };
        // +x is the left hand.
        (Vector3 Left, Vector3 Right) hands;
        switch (who)
        {
            case Likeness.King:
                look = look with { Hem = 0.10f, Beard = true, Mantle = true };
                hands = second ? (new(0.045f, 1.06f, 0.30f), new(-0.045f, 1.08f, 0.31f)) : (new(0.20f, 1.13f, 0.32f), new(-0.36f, 1.34f, 0.20f));
                break;
            case Likeness.Queen:
                look = look with { Hem = 0.08f, Woman = true, Beard = false, Hat = People.Hat.Wimple };
                hands = (new(0.10f, 1.12f, 0.27f), new(-0.33f, 1.12f, 0.24f));
                break;
            case Likeness.Saint:
                look = look with { Hem = 0.08f, Mantle = true, Hat = People.Hat.None };
                hands = (new(0.32f, 1.16f, 0.20f), new(-0.25f, 1.47f, 0.28f));
                break;
            case Likeness.Warrior:
                look = look with { Hem = 0.48f, Hat = norse ? People.Hat.None : People.Hat.Hood, Shield = !norse };
                hands = norse || !second ? (new(0.30f, 1.02f, 0.23f), new(-0.34f, 1.18f, 0.22f)) : (new(0.30f, 1.02f, 0.23f), new(-0.36f, 1.66f, 0.12f));
                break;
            default:
                look = look with { Hem = 0.08f, Mantle = true, Hat = norse ? People.Hat.Hood : People.Hat.Cap };
                hands = (new(0.13f, 1.10f, 0.31f), new(-0.20f, 1.30f, 0.34f));
                break;
        }
        if (lod == 2)
        {
            MonumentOutline(m, who, hands.Right);
            return m;
        }
        People.Draw(m, look, Posture.Stand, 0, lod, hands);
        if (lod > 2) return m;

        m.With(KitMaterial.Plaster, Tint.Grey(0.9f));
        bool gown = look.Hem < 0.2f;
        if (lod == 0)
        {
            float spin = Draw(rng, 0.03f, 0.10f) * (Chance(rng, 0.5f) ? 1 : -1);
            if (gown)
                MonumentFolds(m, [new(0.025f, 0.335f, 0.295f, 0.13f), new(0.24f, 0.300f, 0.262f, 0.12f), new(0.55f, 0.255f, 0.218f, 0.095f),
                                  new(0.85f, 0.208f, 0.170f, 0.055f), new(1.03f, 0.160f, 0.126f, 0.012f)], 36, 9, 0, 1, spin);
            else
                MonumentFolds(m, [new(0.42f, 0.285f, 0.250f, 0.13f), new(0.72f, 0.232f, 0.195f, 0.085f), new(1.02f, 0.160f, 0.126f, 0.012f)], 32, 8, 0, 1, spin);
            // The cloak falls from the shoulders behind, clear of the arms.
            if (who is not Likeness.Scholar)
                MonumentFolds(m, [new(0.03f, 0.40f, 0.39f, 0.09f), new(0.45f, 0.355f, 0.335f, 0.085f), new(0.90f, 0.30f, 0.265f, 0.06f),
                                  new(1.25f, 0.262f, 0.20f, 0.03f), new(1.43f, 0.205f, 0.135f, 0.004f)], 24, 6, 0.51f, 0.99f, spin);
        }

        Vector3 l = hands.Left, r = hands.Right;
        switch (who)
        {
            case Likeness.King:
                MonumentCrown(m, 1.625f, 0.004f, lod);
                if (second) MonumentSword(m, new(0, 1.17f, 0.335f), new(0, 0.03f, 0.40f), Vector3.UnitZ, lod);
                else
                {
                    m.Pole(r + new Vector3(0.03f, -0.28f, 0.02f), r + new Vector3(-0.05f, 0.46f, -0.03f), 0.018f, 0.016f, 5);
                    MonumentBall(m, r + new Vector3(-0.055f, 0.49f, -0.03f), 0.055f, lod == 0 ? 8 : 4);
                    MonumentBall(m, l + new Vector3(0, 0.095f, 0.03f), 0.085f, lod == 0 ? 10 : 5);
                    m.Pole(l + new Vector3(0, 0.17f, 0.03f), l + new Vector3(0, 0.27f, 0.03f), 0.014f, 0.014f, 4);
                    m.Beam(l + new Vector3(-0.04f, 0.235f, 0.03f), l + new Vector3(0.04f, 0.235f, 0.03f), 0.022f, 0.022f, Vector3.UnitY);
                }
                break;
            case Likeness.Queen:
                MonumentCrown(m, 1.70f, -0.01f, lod);
                m.Pole(r + new Vector3(0.02f, -0.25f, 0), r + new Vector3(-0.03f, 0.55f, 0), 0.016f, 0.014f, 5);
                MonumentBall(m, r + new Vector3(-0.03f, 0.57f, 0), 0.045f, lod == 0 ? 7 : 4);
                break;
            case Likeness.Saint:
                // A bishop's mitre and crozier, or a hermit's bare head and a cross on a staff.
                Vector3 foot = new(l.X + 0.03f, 0.03f, l.Z + 0.07f), head = new(l.X - 0.02f, 1.86f, l.Z - 0.02f);
                m.Pole(foot, head, 0.020f, 0.018f, 5);
                if (second)
                {
                    m.Tube([Ring.Level(0, 1.60f, 0, 0.098f, 0.108f, Tint.White), Ring.Level(0, 1.735f, 0, 0.120f, 0.105f, Tint.White),
                            Ring.Level(0, 1.93f, 0, 0.012f, 0.03f, Tint.White)], lod == 0 ? 10 : 6);
                    var crook = new Vector3[lod == 0 ? 9 : 5];
                    for (int i = 0; i < crook.Length; i++)
                    {
                        float a = i / (crook.Length - 1f) * 5.2f, radius = 0.13f - 0.017f * a;
                        crook[i] = head + new Vector3(0, 0.02f + MathF.Sin(a) * radius, 0.13f - MathF.Cos(a) * radius);
                    }
                    m.Pole(crook, [0.019f, 0.018f, 0.017f, 0.016f, 0.015f, 0.014f, 0.013f, 0.012f, 0.012f], lod == 0 ? 5 : 3);
                }
                else
                {
                    m.Pole(head, head + new Vector3(0, 0.34f, 0), 0.026f, 0.026f, 4);
                    m.Beam(head + new Vector3(-0.13f, 0.22f, 0), head + new Vector3(0.13f, 0.22f, 0), 0.045f, 0.045f, Vector3.UnitY);
                }
                break;
            case Likeness.Warrior when norse:
            {
                MonumentHelm(m, 1.605f, lod);
                Vector3 butt = new(r.X - 0.03f, 0.02f, r.Z + 0.05f), top = new(r.X, 1.92f, r.Z);
                m.Pole(butt, top, 0.022f, 0.020f, 5);
                // The bearded axe.
                MonumentPlate(m, [new(r.X, 1.84f, r.Z + 0.08f), new(r.X, 1.84f, r.Z), new(r.X, 1.70f, r.Z), new(r.X, 1.70f, r.Z + 0.10f), new(r.X, 1.52f, r.Z + 0.27f), new(r.X, 1.70f, r.Z + 0.33f),
                                  new(r.X, 1.92f, r.Z + 0.28f)], new Vector3(-0.036f, 0, 0));
                m.Push(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateRotationY(0.75f) * Matrix4x4.CreateTranslation(0.36f, 1.02f, 0.27f));
                m.Colour = Tint.Grey(0.93f);
                m.Lathe(default, [new(0.36f, -0.03f), new(0.36f, 0.025f), new(0.325f, 0.025f), new(0.32f, 0.010f), new(0.11f, 0.030f), new(0.095f, 0.085f), new(0.03f, 0.115f)], lod == 0 ? 16 : 7, true, true);
                m.Pop();
                break;
            }
            case Likeness.Warrior when second:
                MonumentHelm(m, 1.625f, lod);
                MonumentSword(m, r + new Vector3(0.03f, -0.10f, 0.02f), r + new Vector3(-0.26f, 0.92f, -0.16f), Vector3.UnitZ, lod);
                break;
            case Likeness.Warrior:
                MonumentHelm(m, 1.625f, lod);
                m.Pole(new(r.X - 0.03f, 0.03f, r.Z + 0.04f), new(r.X + 0.01f, 2.05f, r.Z - 0.02f), 0.020f, 0.018f, 5);
                m.Pole([new(r.X + 0.01f, 2.02f, r.Z - 0.02f), new(r.X + 0.01f, 2.12f, r.Z - 0.02f), new(r.X + 0.01f, 2.36f, r.Z - 0.022f)], [0.02f, 0.05f, 0.004f], 4, hard: true);
                break;
            default:
                m.Push(Matrix4x4.CreateRotationX(0.55f) * Matrix4x4.CreateTranslation(l + new Vector3(-0.03f, 0.04f, 0.05f)));
                m.Colour = Tint.Grey(0.98f);
                m.Box(new(-0.155f, -0.02f, -0.11f), new(0, 0.030f, 0.11f));
                m.Box(new(0.004f, -0.02f, -0.11f), new(0.155f, 0.024f, 0.11f));
                m.Pop();
                if (lod == 0) m.Pole(r + new Vector3(0.02f, -0.02f, 0.06f), r + new Vector3(-0.07f, 0.22f, 0.0f), 0.006f, 0.018f, 4);
                break;
        }
        return m;
    }

    /// <summary>
    /// What is left of a statue from a hill: robe, shoulders, head, and the staff or sword that makes it a statue and not a post.
    /// </summary>
    private static void MonumentOutline(MoverMesh m, Likeness who, Vector3 hand)
    {
        bool fights = who == Likeness.Warrior, crowned = who is Likeness.King or Likeness.Queen;
        uint grey = Tint.Grey(0.9f);
        m.With(KitMaterial.Plaster, grey);
        m.Tube([Ring.Level(0, 0, 0, fights ? 0.24f : 0.34f, fights ? 0.20f : 0.30f, grey), Ring.Level(0, 0.98f, 0, 0.17f, 0.14f, grey),
                Ring.Level(0, 1.36f, 0, 0.26f, 0.16f, grey), Ring.Level(0, 1.50f, 0, 0.07f, 0.07f, grey)], 5);
        m.Tube([Ring.Level(0, 1.46f, 0.01f, 0.06f, 0.06f, grey), Ring.Level(0, 1.60f, 0.01f, 0.115f, 0.125f, grey),
                Ring.Level(0, crowned ? 1.80f : 1.88f, 0, crowned ? 0.13f : 0.03f, crowned ? 0.13f : 0.03f, grey)], 4);
        m.Pole(new(-0.22f, 1.34f, 0), hand, 0.065f, 0.05f, 3);
        float low = fights || who == Likeness.Saint ? 0 : hand.Y - 0.2f;
        m.Pole(new(hand.X, low, hand.Z), new(hand.X, fights ? 2.3f : who == Likeness.Scholar ? hand.Y + 0.2f : 1.95f, hand.Z), 0.035f, 0.025f, 3);
        if (!fights) return;
        m.Flat([new(0.08f, 1.30f, 0.27f), new(0.28f, 0.62f, 0.27f), new(0.44f, 1.30f, 0.22f)]);
        m.Flat([new(0.08f, 1.30f, 0.268f), new(0.44f, 1.30f, 0.218f), new(0.28f, 0.62f, 0.268f)]);
    }

    /// <summary>
    /// A rider on a horse that lifts one foreleg, as every bronze horse does. The hooves stand on y = 0,
    /// the nose points to +z.
    /// </summary>
    private static MoverMesh MonumentRider(Culture culture, int seed, int lod)
    {
        var m = new MoverMesh("rider");
        // Bit, saddle cloth and coat take their shade from the realm's colours, so these are greys.
        Quadrupeds.Draw(m, AnimalType.RidingHorse, 5, lod, Gait.Stand, 0, new RealmColours(Tint.Grey(0.8f), Tint.Grey(0.9f), default));
        KitMesh mesh = m.Mesh;
        Vector3 seat = mesh.Anchors.First(a => a.Kind == "seat").Position;
        // The noseband is an open ring, a strap on hide but a slit in bronze.
        uint strap = Tint.Rgb(0.22f, 0.14f, 0.09f);
        bool Band(uint i) => mesh.Vertices[(int)i].Tint == strap && mesh.Vertices[(int)i].Position.Z > 1.12f;
        for (int k = mesh.Indices.Count - 3; k >= 0; k -= 3)
            if (Band(mesh.Indices[k]) && Band(mesh.Indices[k + 1]) && Band(mesh.Indices[k + 2])) mesh.Indices.RemoveRange(k, 3);
        for (int i = 0; i < mesh.Vertices.Count; i++) mesh.Vertices[i] = Lifted(mesh.Vertices[i], lod) with { Tint = Even(mesh.Vertices[i]) };

        bool norse = culture == Culture.Norse, king = seed % 2 == 0, raised = seed / 2 % 2 == (int)culture % 2;
        uint cloth = Tint.Grey(0.9f), dark = Tint.Grey(0.65f);
        var look = new People.Look
        {
            Height = 1.74f, Hem = 0.5f, Skin = Tint.Grey(0.97f), Hair = Tint.Grey(0.7f), Cloth = cloth, Cloth2 = cloth, Sleeve = Tint.Grey(0.94f), Hose = Tint.Grey(0.86f),
            Shoe = dark, Belt = dark, Trim = dark, HatTint = Tint.Grey(0.92f), Beard = king || norse, Hat = king || norse ? People.Hat.None : People.Hat.Hood
        };
        Vector3 left = new(0.08f, 0.29f, 0.34f), right = raised ? new(-0.36f, 0.92f, 0.20f) : new(-0.36f, 0.36f, 0.24f);
        // A breast on the horse where the living one has its harness.
        if (lod == 0) m.With(KitMaterial.Plaster, Tint.Grey(0.95f));
        if (lod == 0) MonumentBall(m, new(0, 1.10f, 0.70f), 0.135f, 8);
        m.Push(seat);
        People.Draw(m, look, Posture.Ride, 0, lod, (left, right));
        if (lod < 2)
        {
            m.With(KitMaterial.Plaster, Tint.Grey(0.93f));
            if (king) MonumentCrown(m, 0.845f, 0.004f, lod);
            else MonumentHelm(m, 0.835f, lod);
            if (raised) MonumentSword(m, right + new Vector3(0.02f, -0.11f, 0), right + new Vector3(-0.10f, 0.92f, 0.28f), Vector3.UnitX, lod);
            else
            {
                // A lance with a pennon stiff in the metal.
                Vector3 butt = right + new Vector3(-0.02f, -0.45f, -0.04f), tip = right + new Vector3(0.03f, 1.75f, 0.05f);
                m.Pole(butt, tip, 0.021f, 0.016f, 5);
                Vector3 hoist = tip - new Vector3(0, 0.12f, 0);
                if (lod == 0) m.Colour = Tint.Grey(0.98f);
                MonumentPlate(m, [hoist + new Vector3(0, -0.20f, -0.30f), hoist + new Vector3(0, -0.40f, -0.52f), hoist + new Vector3(0, -0.34f, 0), hoist, hoist + new Vector3(0, -0.06f, -0.55f)], new(-0.03f, 0, 0));
            }
            if (lod == 0)
                MonumentFolds(m, [new(-0.12f, 0.34f, 0.48f, 0.09f), new(0.18f, 0.29f, 0.34f, 0.08f), new(0.46f, 0.245f, 0.20f, 0.04f), new(0.645f, 0.20f, 0.135f, 0.004f)], 24, 6, 0.51f, 0.99f, 0.05f);
            else m.Lathe(new(0, 0, 0), [new(0.22f, 0.05f), new(0.24f, 0.55f), new(0.10f, 0.66f)], 5, true, true);
        }
        else
        {
            // Shoulders, an arm, and the sword or the lance against the sky.
            m.With(KitMaterial.Plaster, Tint.Grey(0.93f));
            m.Lathe(default, [new(0.21f, 0.05f), new(0.25f, 0.54f), new(0.10f, 0.66f)], 5, true, true);
            m.Pole(new(-0.20f, 0.52f, 0), right, 0.065f, 0.05f, 3);
            m.Pole(right - new Vector3(0, raised ? 0.1f : 0.45f, 0), right + (raised ? new(-0.10f, 0.92f, 0.28f) : new(0.03f, 1.75f, 0.05f)), 0.035f, 0.025f, 3);
        }
        m.Pop();
        return m;

        // One cast horse has no markings: everything between a pale and a deep shade.
        static uint Even(KitVertex v)
        {
            Vector3 c = Unpack(v.Tint);
            return Tint.Grey(0.74f + 0.24f * Smooth((c.X + c.Y + c.Z) / 1.4f));
        }

        static KitVertex Lifted(KitVertex v, int lod)
        {
            Vector3 p = v.Position;
            // The near foreleg below the belly; only the leg itself is there.
            bool far = lod >= 2;
            if (p.X < 0.03f || p.Z < 0.28f || p.Z > 0.70f || p.Y > (far ? 0.3f : 0.72f)) return v;
            Vector3 elbow = new(p.X, 0.86f, 0.42f), knee = new(p.X, 0.485f, 0.455f);
            const float up = 0.92f, back = -1.75f;
            Vector3 Turn(Vector3 q, Vector3 about, float angle) => about + Limbs.Pitch(q - about, angle);
            Vector3 lifted = Turn(knee, elbow, up);
            float below = Smooth((0.53f - p.Y) / 0.09f);
            if (far) return v with { Position = lifted + new Vector3(0, -0.30f, -0.10f) };
            Vector3 thigh = Turn(p, elbow, up), shin = lifted + Limbs.Pitch(p - knee, up + back);
            Vector3 n = Vector3.Normalize(Vector3.Lerp(Limbs.Pitch(v.Normal, up), Limbs.Pitch(v.Normal, up + back), below));
            return v with { Position = Vector3.Lerp(thigh, shin, below), Normal = n };
        }
    }

    /// <summary>A lion sitting upright, a metre and a half to the top of its mane, looking along +z.</summary>
    private static MoverMesh MonumentLion(int lod)
    {
        var m = new MoverMesh("lion");
        m.With(KitMaterial.Plaster, Tint.Grey(0.88f));
        int sides = lod == 0 ? 10 : lod == 1 ? 6 : 4;
        uint body = Tint.Grey(0.88f), mane = Tint.Grey(0.95f), deep = Tint.Grey(0.6f);
        if (lod >= 2)
        {
            Limbs.Skin(m, [new(0, 0, -0.10f), new(0, 0.55f, -0.10f), new(0, 1.15f, 0.16f), new(0, 1.50f, 0.22f)],
                       [new(0.34f, 0.42f), new(0.30f, 0.34f), new(0.32f, 0.32f), new(0.10f, 0.12f)], [body, body, mane, mane], 4, false, true, MathF.PI / 4);
            return m;
        }
        Limbs.Skin(m, [new(0, 0.12f, -0.42f), new(0, 0.34f, -0.28f), new(0, 0.62f, -0.10f), new(0, 0.90f, 0.10f), new(0, 1.12f, 0.18f)],
                   [new(0.17f, 0.12f), new(0.25f, 0.27f), new(0.21f, 0.25f), new(0.21f, 0.23f), new(0.16f, 0.18f)], [body, body, body, body, body], sides, true, true);
        // The mane in locks.
        int locks = lod == 0 ? 20 : 8;
        Vector4[] rows = [new(0.74f, 0.20f, 0.10f, 0.16f), new(0.92f, 0.285f, 0.10f, 0.16f), new(1.16f, 0.315f, 0.13f, 0.11f), new(1.36f, 0.25f, 0.15f, 0.08f), new(1.49f, 0.09f, 0.16f, 0)];
        Vector3 Lock(int r, int c)
        {
            float a = MathF.Tau * (c % locks) / locks, k = lod > 0 ? 1.16f : c % 2 == 1 ? 1 - rows[r].W : 1;
            return new(rows[r].Y * k * MathF.Cos(a), rows[r].X, rows[r].Z + rows[r].Y * 0.98f * k * MathF.Sin(a));
        }
        m.Sheet(rows.Length, locks + 1, Lock, (r, c) => new(rows[r].X, c * 1.8f / locks), (_, c) => c % 2 == 1 && lod == 0 ? deep : mane, true);
        var cap = new Vector3[locks];
        for (int c = 0; c < locks; c++) cap[c] = Lock(rows.Length - 1, locks - 1 - c);
        m.Flat(cap, mane);
        for (int c = 0; c < locks; c++) cap[c] = Lock(0, c);
        m.Flat(cap, deep);
        // Face and muzzle come out of it.
        Limbs.Skin(m, [new(0, 1.22f, 0.26f), new(0, 1.20f, 0.46f), new(0, 1.15f, 0.56f), new(0, 1.13f, 0.62f)],
                   [new(0.16f, 0.17f), new(0.135f, 0.135f), new(0.09f, 0.085f), new(0.06f, 0.05f)], [body, body, body, deep], sides - 2, false, true);
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Limbs.Skin(m, [new(s * 0.15f, 0.86f, 0.18f), new(s * 0.15f, 0.42f, 0.30f), new(s * 0.15f, 0.08f, 0.30f)],
                       [new(0.095f, 0.12f), new(0.065f, 0.075f), new(0.070f, 0.075f)], [body, body, body], lod == 0 ? 6 : 4, false, true);
            Limbs.Skin(m, [new(s * 0.15f, 0.055f, 0.24f), new(s * 0.15f, 0.055f, 0.46f)], [new(0.085f, 0.055f), new(0.07f, 0.045f)], [body, deep], lod == 0 ? 6 : 4, true, true);
            // Haunch and hind paw.
            Limbs.Skin(m, [new(s * 0.21f, 0.12f, -0.38f), new(s * 0.23f, 0.26f, -0.20f), new(s * 0.22f, 0.20f, 0.03f)],
                       [new(0.08f, 0.10f), new(0.115f, 0.21f), new(0.07f, 0.09f)], [body, body, body], lod == 0 ? 6 : 4, true, true);
            Limbs.Skin(m, [new(s * 0.27f, 0.05f, -0.12f), new(s * 0.27f, 0.05f, 0.20f)], [new(0.065f, 0.05f), new(0.06f, 0.045f)], [body, deep], lod == 0 ? 6 : 4, true, true);
            if (lod == 0) MonumentBall(m, new(s * 0.17f, 1.40f, 0.26f), 0.055f, 6);
        }
        if (lod == 0)
            m.Pole([new(0, 0.10f, -0.50f), new(0.22f, 0.06f, -0.58f), new(0.42f, 0.06f, -0.36f), new(0.44f, 0.07f, -0.04f)], [0.05f, 0.042f, 0.036f, 0.055f], 5);
        return m;
    }

    /// <summary>An eagle with its wings half open, 1.3 m tall, looking along +z. Two heads for an emperor.</summary>
    private static MoverMesh MonumentEagle(int lod, bool twoHeads)
    {
        var m = new MoverMesh("eagle");
        m.With(KitMaterial.Plaster, Tint.Grey(0.92f));
        uint body = Tint.Grey(0.9f), deep = Tint.Grey(0.66f);
        int sides = lod == 0 ? 8 : 4;
        Limbs.Skin(m, [new(0, 0.02f, -0.26f), new(0, 0.18f, -0.14f), new(0, 0.48f, 0), new(0, 0.72f, 0.03f), new(0, 0.84f, 0.02f)],
                   [new(0.15f, 0.03f), new(0.12f, 0.10f), new(0.18f, 0.17f), new(0.13f, 0.13f), new(0.07f, 0.07f)], [deep, body, body, body, body], sides, true, true);
        foreach (float s in twoHeads ? (ReadOnlySpan<float>)[1f, -1f] : [0f])
        {
            Vector3 neck = new(0, 0.76f, 0.02f), head = twoHeads ? new(s * 0.17f, 1.03f, 0.03f) : new(0, 0.98f, 0.08f);
            Vector3 look = twoHeads ? new(s, -0.12f, 0) : new(0, -0.12f, 1);
            m.Pole([neck, Vector3.Lerp(neck, head, 0.6f) + new Vector3(s * 0.03f, 0, 0), head], [0.085f, 0.07f, 0.06f], sides - 2);
            MonumentBall(m, head, 0.078f, sides);
            m.Pole([head + look * 0.05f, head + look * 0.14f, head + look * 0.17f + new Vector3(0, -0.05f, 0)], [0.042f, 0.026f, 0.006f], 4);
        }
        if (lod == 0)
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                m.Pole([new(s * 0.09f, 0.34f, 0.02f), new(s * 0.10f, 0.10f, 0.03f), new(s * 0.10f, 0.02f, 0.12f)], [0.07f, 0.035f, 0.03f], 5);
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            Vector3 P(float x, float y) => new(s * x, y, -0.02f - 0.16f * x);
            // The feathers hang from the arm of the wing like the pipes of an organ.
            Vector2[] arm = [new(0.10f, 0.66f), new(0.34f, 0.98f), new(0.56f, 1.24f), new(0.80f, 1.30f)], ends = [new(0.12f, 0.24f), new(0.40f, 0.30f), new(0.66f, 0.46f), new(0.92f, 0.78f)];
            int feathers = lod == 0 ? 7 : lod == 1 ? 3 : 1;
            for (int i = 0; i < feathers; i++)
            {
                Vector2 On(Vector2[] line, float t) { float at = t * 3; int k = Math.Min(2, (int)at); return Vector2.Lerp(line[k], line[k + 1], at - k); }
                float a = i / (float)feathers, b = (i + 1) / (float)feathers;
                Vector2 h0 = On(arm, a), h1 = On(arm, b), e0 = On(ends, a), e1 = On(ends, b);
                Vector2 tip = (e0 + e1) / 2 + Vector2.Normalize(e0 - h0) * 0.05f;
                m.Colour = i % 2 == 0 ? body : Tint.Grey(0.78f);
                Vector3 thick = new(0, 0, i % 2 == 0 ? 0.055f : 0.040f);
                Vector3[] outline = [P(h0.X, h0.Y), P(e0.X, e0.Y), P(tip.X, tip.Y), P(e1.X, e1.Y), P(h1.X, h1.Y)];
                MonumentPlate(m, outline, thick);
            }
        }
        return m;
    }

    /// <summary>The head and neck of a dragon, about two metres high, looking along +z from the top of a post.</summary>
    private static MoverMesh MonumentDragon(int lod)
    {
        var m = new MoverMesh("dragon");
        m.With(KitMaterial.Timber);
        int sides = lod == 0 ? 8 : 4;
        uint body = Tint.Grey(0.92f), deep = Tint.Grey(0.6f);
        float turn = lod == 0 ? 0 : MathF.PI / 4;
        Limbs.Skin(m, [new(0, 0, 0), new(0, 0.55f, -0.10f), new(0, 1.10f, -0.10f), new(0, 1.55f, 0.12f), new(0, 1.78f, 0.48f)],
                   [new(0.36f, 0.36f), new(0.27f, 0.30f), new(0.21f, 0.26f), new(0.19f, 0.25f), new(0.18f, 0.20f)], [body, body, body, body, body], sides, true, true, turn);
        // The jaws stand open.
        Limbs.Skin(m, [new(0, 1.80f, 0.34f), new(0, 1.88f, 0.72f), new(0, 1.92f, 1.12f), new(0, 2.02f, 1.34f)],
                   [new(0.18f, 0.18f), new(0.15f, 0.12f), new(0.09f, 0.07f), new(0.05f, 0.05f)], [body, body, body, deep], sides, true, true, turn);
        Limbs.Skin(m, [new(0, 1.62f, 0.40f), new(0, 1.55f, 0.74f), new(0, 1.50f, 1.06f)],
                   [new(0.14f, 0.09f), new(0.10f, 0.055f), new(0.05f, 0.04f)], [deep, body, body], sides, true, true, turn);
        if (lod >= 2) return m;
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            m.Pole([new(s * 0.12f, 1.90f, 0.42f), new(s * 0.20f, 2.14f, 0.22f), new(s * 0.18f, 2.26f, -0.10f)], [0.06f, 0.045f, 0.008f], lod == 0 ? 5 : 3);
        if (lod > 0) return m;
        m.Colour = body;
        // Tongue, teeth, and the crest down the back of the neck.
        m.Pole([new(0, 1.66f, 0.60f), new(0, 1.70f, 1.05f), new(0, 1.60f, 1.30f)], [0.04f, 0.028f, 0.008f], 4);
        for (int i = 0; i < 4; i++)
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                float z = 0.74f + i * 0.12f;
                m.Pole(new Vector3(s * (0.10f - i * 0.012f), 1.86f + i * 0.012f, z), new Vector3(s * (0.09f - i * 0.012f), 1.74f, z + 0.01f), 0.024f, 0.003f, 3);
            }
        for (int i = 0; i < 6; i++)
        {
            float y = 0.35f + i * 0.25f, z = -0.34f - 0.03f * MathF.Sin(i) + Math.Max(0, i - 3) * 0.11f;
            MonumentPlate(m, [new(0, y - 0.10f, z + 0.14f), new(0, y + 0.14f, z + 0.16f + Math.Max(0, i - 3) * 0.05f), new(0, y + 0.10f, z - 0.16f)], new(-0.06f, 0, 0));
        }
        return m;
    }
}
