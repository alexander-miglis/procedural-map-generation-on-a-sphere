using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// A cross-section: Side points left, Up to the back, and Side x Up the way the head is. Half, Top and Bottom are
/// how far the skin is from the centre to the sides, above and below.
/// </summary>
internal readonly record struct BirdSlice(Vector3 Centre, Vector3 Side, Vector3 Up, float Half, float Top, float Bottom)
{
    /// <summary>A point of the skin; 0 is the middle of the back, 1 the middle of the belly, up to 2 going round by the right.</summary>
    public Vector3 At(float a, float power = 1)
    {
        float c = MathF.Cos(a * MathF.PI), s = MathF.Sin(a * MathF.PI);
        if (power != 1)
        {
            c = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), power);
            s = MathF.Sign(s) * MathF.Pow(MathF.Abs(s), power);
        }
        return Centre - Side * (Half * s) + Up * (c * (c > 0 ? Top : Bottom));
    }
}

/// <summary>
/// Puts skins together for animals of any size. Which triangles there are depends only on the numbers of rows and
/// columns, never on where the corners are: all poses of a cycle have to match, down to a sparrow's toes.
/// </summary>
internal sealed class BirdMesh(string name)
{
    public KitMesh Mesh { get; } = new() { Name = name };

    /// <summary>Applied to all that is drawn: a turn, a move and one scale.</summary>
    public Matrix4x4 Frame { get; set; } = Matrix4x4.Identity;

    /// <summary>Draws the mirror image: what was made for the left side comes out on the right.</summary>
    public bool Mirror { get; set; }

    public KitMaterial Skin { get; set; } = KitMaterial.Feather;

    /// <summary>How much finer than life-size for the skin: a sparrow's feathers are smaller than a goose's.</summary>
    public float Grain { get; set; } = 1;

    public void BothSides(Action draw)
    {
        draw();
        Mirror = !Mirror;
        draw();
        Mirror = !Mirror;
    }

    /// <summary>
    /// A smooth grid. Its outside is where (next column) x (next row) points. A seam is a row or a column in the same
    /// place as the next one, where the colour changes at once.
    /// </summary>
    /// <param name="closed">The last column lies on the first.</param>
    /// <param name="pointStart">All of the first row is one point.</param>
    /// <param name="otherCut">For the back of a sheet, whose columns run the other way: its cells are cut like those of the front.</param>
    public void Patch(int rows, int columns, Vector3[] p, Func<int, int, Vector2> uv, Func<int, int, uint> tint,
                      Func<int, KitMaterial>? skin = null, bool closed = false, bool pointStart = false, bool pointEnd = false,
                      Func<int, bool>? rowSeam = null, Func<int, bool>? columnSeam = null, bool otherCut = false)
    {
        var same = new int[rows * columns];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < columns; c++)
        {
            int i = r * columns + c;
            same[i] = i;
            if (c > 0 && (pointStart && r == 0 || pointEnd && r == rows - 1)) same[i] = r * columns;
            else if (closed && c == columns - 1) same[i] = same[r * columns];
            else if (c > 0 && columnSeam != null && columnSeam(c - 1)) same[i] = same[i - 1];
            else if (r > 0 && rowSeam != null && rowSeam(r - 1)) same[i] = same[i - columns];
        }

        var n = new Vector3[p.Length];
        uint first = (uint)Mesh.Vertices.Count;
        bool flip = Mirror != Frame.GetDeterminant() < 0;
        void Face(int a, int b, int c)
        {
            Vector3 ab = p[b] - p[a], bc = p[c] - p[b], ca = p[a] - p[c], face = Vector3.Cross(ab, -ca);
            float size = face.Length();
            if (size > 1e-14f)
            {
                face /= size;
                n[same[a]] += face * Angle(ab, -ca);
                n[same[b]] += face * Angle(bc, -ab);
                n[same[c]] += face * Angle(ca, -bc);
            }
            Mesh.Indices.Add(first + (uint)a);
            Mesh.Indices.Add(first + (uint)(flip ? c : b));
            Mesh.Indices.Add(first + (uint)(flip ? b : c));
        }

        for (int r = 0; r + 1 < rows; r++)
        {
            if (rowSeam != null && rowSeam(r)) continue;
            for (int c = 0; c + 1 < columns; c++)
            {
                if (columnSeam != null && columnSeam(c)) continue;
                int i00 = r * columns + c, i01 = i00 + 1, i10 = i00 + columns, i11 = i10 + 1;
                bool from = pointStart && r == 0, to = pointEnd && r == rows - 2;
                // Cut the other way on the other half, so that left and right are alike.
                if (otherCut ? (columns - 2 - c) * 2 + 1 >= columns : c * 2 + 1 < columns)
                {
                    if (!from) Face(i00, i01, to ? i11 : i10);
                    if (!to) Face(from ? i00 : i01, i11, i10);
                }
                else
                {
                    if (!from) Face(i00, i01, i11);
                    if (!to) Face(i00, i11, i10);
                }
            }
        }

        for (int i = 0; i < p.Length; i++)
        {
            Vector3 at = p[i], up = n[same[i]];
            up = up.LengthSquared() > 1e-12f ? Vector3.Normalize(up) : Vector3.UnitY;
            if (Mirror) (at.X, up.X) = (-at.X, -up.X);
            Mesh.Vertices.Add(new KitVertex(Vector3.Transform(at, Frame), Vector3.Normalize(Vector3.TransformNormal(up, Frame)),
                                            uv(i / columns, i % columns), tint(i / columns, i % columns), skin?.Invoke(i / columns) ?? Skin));
        }

        static float Angle(Vector3 u, Vector3 v) =>
            MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / MathF.Max(1e-20f, u.Length() * v.Length()), -1, 1));
    }

    /// <summary>A skin over a row of cross-sections, from the tail to the head.</summary>
    /// <param name="tint">Of a row, at an angle 0 (back) .. 1 (belly).</param>
    /// <param name="along">Metres along the body at a row, the same in every pose.</param>
    /// <param name="girth">Metres round the thickest place.</param>
    /// <param name="start">Where it comes to a point before the first row, or else it is open.</param>
    /// <param name="split">The angle of a sharp line between two colours, for each row.</param>
    public void Loft(BirdSlice[] row, int sides, Func<int, float, uint> tint, Func<int, float> along, float girth,
                     Vector3? start = null, Vector3? end = null, Func<int, bool>? seam = null, Func<int, float>? split = null,
                     Func<int, KitMaterial>? skin = null, float power = 1)
    {
        int half = sides / 2, over = Math.Max(1, half / 2), before = start == null ? 0 : 1, last = row.Length - 1;
        int columns = split == null ? sides + 1 : sides + 3, rows = row.Length + before + (end == null ? 0 : 1);
        int Of(int r) => Math.Clamp(r - before, 0, last);
        // The angle 0..2 of a column, and the same one a little off the line, to ask for its colour.
        (float At, float Ask) Column(int r, int c)
        {
            if (split == null) return (2f * c / sides, 2f * c / sides);
            float e = split(Of(r));
            if (c > columns / 2) { var (at, ask) = Column(r, columns - 1 - c); return (2 - at, 2 - ask); }
            if (c <= over) return (e * c / over, e * c / over - (c == over ? 0.002f : 0));
            c -= over + 1;
            return (e + (1 - e) * c / (half - over), e + (1 - e) * c / (half - over) + (c == 0 ? 0.002f : 0));
        }

        var p = new Vector3[rows * columns];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < columns; c++)
            p[r * columns + c] = r < before ? start!.Value : r - before > last ? end!.Value : row[r - before].At(Column(r, c).At, power);

        float tile = WildlifeMetres(skin?.Invoke(0) ?? Skin);
        float round = MathF.Max(1, MathF.Round(girth * Grain / tile)) * tile;
        Patch(rows, columns, p,
              (r, c) => new Vector2((along(Of(r)) + (r < before ? -0.5f : r - before > last ? 0.5f : 0) * girth * 0.1f) * Grain, round * Column(r, c).At / 2),
              (r, c) => { float a = Column(r, c).Ask; return tint(Of(r), a > 1 ? 2 - a : a); },
              skin == null ? null : r => skin(Of(r)), true, start != null, end != null,
              seam == null ? null : r => r >= before && r - before < last && seam(r - before),
              split == null ? null : c => c == over || c == columns - 2 - over);
    }

    private static float WildlifeMetres(KitMaterial skin) => skin >= WildlifeSkins.First ? WildlifeSkins.Metres(skin) : 1;

    /// <summary>A round thing along a row of points that all lie more or less in one plane: a toe, a leg, a crest.</summary>
    /// <param name="across">Square to that plane; X if left out.</param>
    public void Rod(ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radius, int sides, Func<int, uint> tint, bool sharpStart = false, bool sharpEnd = false,
                    float flat = 1, Vector3? across = null)
    {
        Vector3 axis = across ?? Vector3.UnitX;
        var at = path.ToArray();
        int from = sharpStart ? 1 : 0, to = at.Length - (sharpEnd ? 1 : 0);
        var rows = new BirdSlice[to - from];
        var along = new float[to - from];
        for (int i = from; i < to; i++)
        {
            Vector3 d = Vector3.Normalize(at[Math.Min(i + 1, at.Length - 1)] - at[Math.Max(i - 1, 0)]);
            // Of the directions square to it, the one nearest to the axis, whatever the pose.
            Vector3 side = axis - d * Vector3.Dot(axis, d);
            side = side.LengthSquared() > 1e-4f ? Vector3.Normalize(side) : Vector3.UnitZ;
            float r = radius[i];
            rows[i - from] = new BirdSlice(at[i], side, Vector3.Cross(d, side), r, r * flat, r * flat);
            // Only roughly the length: it has to be the same in all poses.
            along[i - from] = (i - from) * 4 * radius[Math.Min(from, radius.Length - 1)];
        }
        Loft(rows, sides, (r, _) => tint(r + from), r => along[r], MathF.Tau * radius[from], sharpStart ? at[0] : null, sharpEnd ? at[^1] : null);
    }

    /// <summary>
    /// A thin leaf with two faces: a flight feather, a fin, a web. Rows go from its root to its tip, where it comes to
    /// a point.
    /// </summary>
    /// <param name="at">Middle line, edge to edge and the way its upper face looks, for each row; only the middle counts for the last.</param>
    /// <param name="ridge">How far the shaft stands up over the edges, in halves of its width; 0 for one that is flat and costs half as much.</param>
    public void Blade(int rows, Func<int, (Vector3 Middle, Vector3 Across, Vector3 Up)> at, Func<int, bool, uint> tint, float length, float width,
                      float ridge = 0.12f, uint? shaft = null)
    {
        for (int face = 0; face < 2; face++)
        {
            bool upper = face == 0;
            int columns = ridge > 0 ? 3 : 2;
            var p = new Vector3[rows * columns];
            for (int r = 0; r < rows; r++)
            {
                var (middle, across, up) = at(r);
                if (r == rows - 1) across = default;
                // Nearly closed at the root.
                float high = across.Length() / 2 * ridge * (r == 0 ? .25f : 1);
                for (int c = 0; c < columns; c++)
                {
                    float k = (upper ? 1 : -1) * (1 - 2f * c / (columns - 1));
                    // Two flat faces are kept a hair apart.
                    p[r * columns + c] = middle + across * (k / 2) + up * (ridge == 0 ? (upper ? .00012f : -.00012f) * length : k == 0 ? upper ? high : (r == 0 ? 0 : high * .3f) - across.Length() * .01f : 0);
                }
            }
            Patch(rows, columns, p, (r, c) => new Vector2(length * (rows - 1 - r) / (rows - 1), width * c / (columns - 1)) * Grain,
                  (r, c) => upper && columns == 3 && c == 1 && shaft is { } s ? Tint.Mix(tint(r, true), s, 0.5f) : tint(r, upper), pointEnd: true, otherCut: ridge == 0 && !upper);
        }
    }

    /// <summary>A flattish dome on a surface: an eye, a wattle, a knob. Its colours go by rings from the rim to the top.</summary>
    /// <param name="ring">How far out each ring is (1 is the rim) and its colour. Two in one place make a sharp edge.</param>
    /// <param name="rise">Height of each ring and at last of the top, in shares of the height; round like a ball if left out.</param>
    public void Dome(Vector3 at, Vector3 outward, Vector3 up, float radius, float height, int sides, ReadOnlySpan<(float Out, uint Tint)> ring, float squash = 1, float[]? rise = null)
    {
        outward = Vector3.Normalize(outward);
        Vector3 side = Vector3.Normalize(Vector3.Cross(up, outward));
        up = Vector3.Cross(outward, side);
        var rings = ring.ToArray();
        int rows = rings.Length + 1, columns = sides + 1;
        var p = new Vector3[rows * columns];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < columns; c++)
        {
            float o = r < rings.Length ? rings[r].Out : 0, a = MathF.Tau * (c % sides) / sides + MathF.PI / sides;
            p[r * columns + c] = at + (side * MathF.Cos(a) + up * (MathF.Sin(a) * squash)) * (o * radius) + outward * (height * (rise?[r] ?? MathF.Sqrt(MathF.Max(0, 1 - o * o))));
        }
        Patch(rows, columns, p, (r, c) => new Vector2(radius * r / rows, radius * c / sides) * Grain, (r, _) => rings[Math.Min(r, rings.Length - 1)].Tint,
              closed: true, pointEnd: true, rowSeam: r => r + 1 < rings.Length && rings[r].Out == rings[r + 1].Out);
    }
}
