// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What one patch of a skin is made of.</summary>
internal readonly record struct Paint(uint Tint, KitMaterial Material)
{
    public Paint Dark(float k) => this with { Tint = Medieval.Tint.Scale(Tint, k) };
}

/// <summary>
/// Skins for bodies that bend. <see cref="MoverMesh.Sheet"/> leaves out whatever has shrunk to a line, which
/// is right for a hull and wrong here: a sleeve folded double in one pose has to have the corners it has
/// in the next.
/// </summary>
internal static class Weave
{
    /// <summary>
    /// A smooth grid in which every cell has a colour of its own, so that a hem, an apron or a coat in two
    /// halves keeps its edge without a corner more. The outside is where (next row) x (next column) points.
    /// </summary>
    /// <param name="p">Row by row. When it wraps, the first column is not repeated.</param>
    /// <param name="shade">Makes a corner darker, by row and column.</param>
    /// <param name="inside">Shows the other side of the very same triangles, for a lining.</param>
    public static void Skin(MoverMesh m, Vector3[] p, int rows, int columns, bool wrap, Func<int, int, Paint> paint,
                            Func<int, int, float>? shade = null, bool inside = false)
    {
        int cells = wrap ? columns : columns - 1;
        var n = new Vector3[p.Length];
        int At(int r, int c) => r * columns + c % columns;
        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c < cells; c++)
            {
                Bend(At(r, c), At(r + 1, c), At(r + 1, c + 1));
                Bend(At(r, c), At(r + 1, c + 1), At(r, c + 1));
            }

        void Bend(int a, int b, int c)
        {
            Vector3 ab = p[b] - p[a], bc = p[c] - p[b], ca = p[a] - p[c], face = Vector3.Cross(ab, -ca);
            float size = face.Length();
            if (size < 1e-9f) return;
            face /= size;
            n[a] += face * Angle(ab, -ca);
            n[b] += face * Angle(bc, -ab);
            n[c] += face * Angle(ca, -bc);
        }

        for (int r = 0; r < rows; r++)
        {
            Vector3 middle = default;
            for (int c = 0; c < columns; c++) middle += p[At(r, c)] / columns;
            for (int c = 0; c < columns; c++)
            {
                ref Vector3 to = ref n[At(r, c)];
                if (to.LengthSquared() > 1e-8f) continue;
                to = p[At(r, c)] - middle;
                if (to.LengthSquared() < 1e-12f) to = Vector3.UnitY;
            }
        }

        // Metres along the grain and round it, taken from the first row that has some width to it.
        float girth = 0;
        for (int r = 0; r < rows; r++)
        {
            float round = 0;
            for (int c = 0; c < cells; c++) round += Vector3.Distance(p[At(r, c)], p[At(r, c + 1)]);
            girth = MathF.Max(girth, round);
        }
        girth = MathF.Round(girth, 2);
        var along = new float[rows];
        for (int r = 1; r < rows; r++) along[r] = along[r - 1] + Vector3.Distance(p[At(r, 0)], p[At(r - 1, 0)]);

        var known = new Dictionary<(int, int, Paint), uint>();
        KitMaterial before = m.Material;
        uint Corner(int r, int c, Paint with)
        {
            if (known.TryGetValue((r, c, with), out uint i)) return i;
            m.Material = with.Material;
            uint tint = shade is null ? with.Tint : Tint.Scale(with.Tint, shade(r, c % columns));
            return known[(r, c, with)] = m.Corner(p[At(r, c)], inside ? -n[At(r, c)] : n[At(r, c)], new Vector2(along[r], girth * c / cells), tint);
        }

        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c < cells; c++)
            {
                Paint with = paint(r, c);
                uint a = Corner(r, c, with), b = Corner(r + 1, c, with), d = Corner(r + 1, c + 1, with), e = Corner(r, c + 1, with);
                m.Triangle(a, inside ? d : b, inside ? b : d);
                m.Triangle(a, inside ? e : d, inside ? d : e);
            }
        m.Material = before;
    }

    private static float Angle(Vector3 u, Vector3 v) =>
        MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / MathF.Max(1e-12f, u.Length() * v.Length()), -1, 1));

    /// <summary>Closes a ring towards a point in the middle of it, wound the way the ring runs.</summary>
    public static void Close(MoverMesh m, ReadOnlySpan<Vector3> ring, Vector3 middle, Paint paint)
    {
        KitMaterial before = m.Material;
        m.Material = paint.Material;
        Vector3 facing = default;
        for (int i = 0; i < ring.Length; i++) facing += Vector3.Cross(ring[i] - middle, ring[(i + 1) % ring.Length] - middle);
        facing = facing.LengthSquared() > 1e-14f ? Vector3.Normalize(facing) : Vector3.UnitY;
        uint hub = m.Corner(middle, facing, default, paint.Tint), first = 0;
        for (int i = 0; i < ring.Length; i++)
        {
            Vector3 d = ring[i] - middle;
            uint at = m.Corner(ring[i], facing, new Vector2(d.X + d.Y, d.Z), paint.Tint);
            if (i == 0) first = at;
        }
        for (uint i = 0; i < ring.Length; i++) m.Triangle(hub, first + i, first + (i + 1) % (uint)ring.Length);
        m.Material = before;
    }

    /// <summary>
    /// The corners round a bent limb. The side axis is the hinge of the joint, which every bone of the limb
    /// is square to, so nothing twists however it is folded.
    /// </summary>
    /// <param name="radii">Along the hinge, across it, and how far the middle is moved to the outside of the bend.</param>
    public static Vector3[] Limb(ReadOnlySpan<Vector3> path, Vector3 hinge, ReadOnlySpan<Vector3> radii, int sides)
    {
        var p = new Vector3[path.Length * sides];
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 before = i > 0 ? Direction(path[i - 1], path[i]) : default, after = i + 1 < path.Length ? Direction(path[i], path[i + 1]) : default;
            Vector3 along = before + after;
            along = along.LengthSquared() < 1e-6f ? after : Vector3.Normalize(along);
            float bend = i > 0 && i + 1 < path.Length ? MathF.Min(1.3f, 1 / MathF.Max(0.5f, Vector3.Dot(along, after))) : 1;
            Vector3 side = hinge - along * Vector3.Dot(hinge, along);
            side = side.LengthSquared() < 1e-8f ? hinge : Vector3.Normalize(side);
            Vector3 outer = Vector3.Cross(side, along);
            for (int k = 0; k < sides; k++)
            {
                float a = MathF.Tau * (k + (sides == 3 ? 0.25f : 0.5f)) / sides;
                p[i * sides + k] = path[i] + side * (MathF.Cos(a) * radii[i].X) + outer * (MathF.Sin(a) * radii[i].Y * bend + radii[i].Z);
            }
        }
        return p;
    }

    public static Vector3 Direction(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float l = d.Length();
        return l < 1e-6f ? Vector3.UnitY : d / l;
    }

    /// <summary>A frame with its Y along <paramref name="up"/> and its Z as near to <paramref name="face"/> as that allows.</summary>
    public static Matrix4x4 Frame(Vector3 at, Vector3 up, Vector3 face)
    {
        Vector3 y = Vector3.Normalize(up), z = face - y * Vector3.Dot(face, y);
        if (z.LengthSquared() < 1e-6f) z = MathF.Abs(y.Z) < 0.8f ? Vector3.UnitZ - y * y.Z : Vector3.UnitY - y * y.Y;
        z = Vector3.Normalize(z);
        Vector3 x = Vector3.Cross(y, z);
        return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, at.X, at.Y, at.Z, 1);
    }
}
