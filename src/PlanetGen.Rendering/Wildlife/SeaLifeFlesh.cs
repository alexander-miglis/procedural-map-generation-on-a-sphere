using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>A place on a body before it moves, for whoever paints it.</summary>
/// <param name="P">Metres, in the resting model.</param>
/// <param name="S">Along the body, 0 at the snout to 1 at the tail. On a fin: across it, from its leading edge.</param>
/// <param name="H">Up the body, -1 along the belly to 1 along the back. On a fin: from its root, 0, to its tip, 1.</param>
/// <param name="Row">Where along the body its row of corners belongs, had the row not been bent to follow a pattern.</param>
internal readonly record struct Spot(Vector3 P, float S, float H, float Row);

/// <summary>What colour a place gets, given the colour that is there already. W is the alpha: 1 less what it shines by itself.</summary>
internal delegate Vector4 Brush(Spot at, Vector4 under);

/// <summary>
/// A body of triangles that is built at rest, painted, and only then moved. Where two colours meet, the triangles are
/// cut along the line between them, so a pattern has crisp edges wherever it runs, while the surface still shades
/// as one. All that decides which corners there are is taken from the resting body: every pose of a cycle has the same.
/// </summary>
internal sealed class Flesh(int lod)
{
    private readonly record struct Face(int A, int B, int C, int Paint, KitMaterial Skin);

    private readonly List<Vector3> _rest = new(), _place = new(), _on = new();
    private readonly List<Vector2> _uv = new();
    private readonly List<int> _washed = new();
    private readonly List<(int Parent, Brush Brush)> _paints = new();
    private List<Face> _faces = new();
    private int _firstCorner, _firstFace;

    public int Lod { get; } = lod;

    /// <summary>What the faces that follow are covered with.</summary>
    public KitMaterial Skin { get; set; } = KitMaterial.Skin;

    /// <summary>Cutting, painting and moving go for what is built from here on.</summary>
    public void Begin(KitMaterial skin)
    {
        Skin = skin;
        _firstCorner = _rest.Count;
        _firstFace = _faces.Count;
    }

    public Spot At(int corner) => new(_rest[corner], _on[corner].X, _on[corner].Y, _on[corner].Z);

    private int Add(Vector3 p, Vector2 uv, Vector3 on, int washed = -1)
    {
        _rest.Add(p);
        _place.Add(p);
        _uv.Add(uv);
        _on.Add(on);
        _washed.Add(washed);
        return _rest.Count - 1;
    }

    // ---- shapes ----

    /// <summary>
    /// A smooth grid. Its outside is where (next row) x (next column) points, or the other way when flipped.
    /// </summary>
    /// <param name="on">What <see cref="Spot.S"/> and <see cref="Spot.H"/> are there.</param>
    /// <param name="wrap">The last column joins the first.</param>
    /// <param name="cross">For a cell that must be split one way: from (next row, column) to (row, next column), or the other.</param>
    /// <param name="still">
    /// The points are those of the body at rest, so that what has shrunk to nothing can be left out. For a shape that is built where
    /// the pose has it, false: the next pose must not leave out something else.
    /// </param>
    public void Grid(int rows, int columns, Func<int, int, Vector3> at, Func<int, int, Vector2> uv, Func<int, int, Vector2> on,
                     bool wrap = false, bool flip = false, bool still = true, Func<int, float>? row = null,
                     Func<int, int, bool?>? cross = null)
    {
        var id = new int[rows * columns];
        for (int r = 0; r < rows; r++)
        {
            Vector3 first = at(r, 0);
            bool point = still;
            for (int c = 1; c < columns && point; c++) point = Vector3.DistanceSquared(first, at(r, c)) < 1e-12f;
            for (int c = 0; c < columns; c++)
                id[r * columns + c] = point && c > 0 ? id[r * columns] : Add(at(r, c), uv(r, c), new Vector3(on(r, c), row?.Invoke(r) ?? on(r, c).X));
        }
        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c < (wrap ? columns : columns - 1); c++)
            {
                int next = (c + 1) % columns, a = id[r * columns + c], b = id[(r + 1) * columns + c],
                    d = id[(r + 1) * columns + next], e = id[r * columns + next];
                // Across the shorter diagonal.
                bool other = cross?.Invoke(r, c) ?? (still && Vector3.Distance(_rest[b], _rest[e]) < Vector3.Distance(_rest[a], _rest[d]) * 0.999f);
                if (other)
                {
                    Close(a, b, e);
                    Close(b, d, e);
                }
                else
                {
                    Close(a, b, d);
                    Close(a, d, e);
                }
            }

        void Close(int a, int b, int c)
        {
            if (a == b || b == c || c == a) return;
            if (still && Vector3.Cross(_rest[b] - _rest[a], _rest[c] - _rest[a]).LengthSquared() < 1e-18f) return;
            _faces.Add(flip ? new Face(a, c, b, -1, Skin) : new Face(a, b, c, -1, Skin));
        }
    }

    /// <summary>
    /// A round thing along a path: an arm, a leg, a whisker. A radius of nothing at an end closes it to a point. S runs along
    /// it and H round it: 0 on the side that <paramref name="side"/> points to, up to 1.
    /// </summary>
    /// <param name="side">Roughly square to the whole path, and the same in every pose, or the skin would twist.</param>
    /// <param name="flat">How thick it is square to that side, against how wide.</param>
    /// <param name="measure">The radius that its texture is laid out for, if that of the pose changes from one to the next.</param>
    public void Tube(ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radius, int sides, Vector3 side, float flat = 1, float uvScale = 1, float? measure = null)
    {
        int n = path.Length;
        Vector3[] centre = path.ToArray();
        float[] wide = radius.ToArray();
        var across = new Vector3[n];
        var up = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 t = centre[Math.Min(i + 1, n - 1)] - centre[Math.Max(i - 1, 0)];
            t = t.LengthSquared() > 1e-14f ? Vector3.Normalize(t) : Vector3.UnitZ;
            Vector3 x = side - t * Vector3.Dot(side, t);
            across[i] = x.LengthSquared() > 1e-8f ? Vector3.Normalize(x) : i > 0 ? across[i - 1] : Vector3.UnitX;
            up[i] = Vector3.Cross(t, across[i]) * flat;
        }
        // How long it is may differ from pose to pose: the texture must not.
        float unit = measure ?? wide.Max(), girth = MathF.Tau * unit;
        Grid(n, sides, (r, c) =>
             {
                 float a = MathF.Tau * c / sides, w = wide[Math.Min(r, wide.Length - 1)];
                 return centre[r] + (across[r] * MathF.Cos(a) + up[r] * MathF.Sin(a)) * w;
             },
             (r, c) => new Vector2(r * unit * 2.5f, girth * MathF.Min(c, sides - c) / sides) * uvScale,
             (r, c) => new Vector2(r / (n - 1f), 2f * MathF.Min(c, sides - c) / sides), wrap: true, flip: true, still: false);
    }

    /// <summary>
    /// A fin or a flipper: two faces that share their rim and are apart between them. S runs across it from the leading edge, H
    /// from the root to the tip.
    /// </summary>
    /// <param name="middle">(across, out), both 0..1.</param>
    /// <param name="half">Half how thick it is there.</param>
    /// <param name="rows">How far out each row of corners is; none: evenly.</param>
    public void Leaf(int across, int outward, Func<float, float, Vector3> middle, Func<float, float, float> half, Vector3 normal,
                     float uvScale = 1, float[]? rows = null)
    {
        float S(int c) => c / (across - 1f);
        float H(int r) => rows?[r] ?? r / (outward - 1f);
        Vector3 row = middle(0.5f, 0.6f) - middle(0.5f, 0.4f), column = middle(0.6f, 0.5f) - middle(0.4f, 0.5f);
        bool towards = Vector3.Dot(Vector3.Cross(row, column), normal) > 0;
        Vector2 Uv(int r, int c)
        {
            // Measured down the middle and across the widest, so that rays run out straight.
            float length = Vector3.Distance(middle(0.5f, 0), middle(0.5f, 1)), width = Vector3.Distance(middle(0, 0.5f), middle(1, 0.5f));
            return new Vector2(H(r) * length, S(c) * width) * uvScale;
        }
        // With nothing between its rims it would have no thickness at all: then the root stands open, or both of its edges do.
        float Half(int r, int c) => across > 2 ? half(S(c), outward == 2 && r == 0 ? 0.01f : H(r)) : 0.3f * half(0.5f, outward == 2 && r == 0 ? 0.01f : H(r));
        // At its corners the split runs inward: a face with nothing but the rim to stand on would lie in the one behind it.
        bool? Cross(int r, int c) => (r == outward - 2, r == 0, c == 0, c == across - 2) switch
        {
            (true, _, true, _) => true,
            (true, _, _, true) => false,
            (_, true, true, _) => false,
            (_, true, _, true) => true,
            // Both faces alike, or they would pass through each other where the leaf is twisted.
            _ => Vector3.Distance(middle(S(c), H(r + 1)), middle(S(c + 1), H(r))) < Vector3.Distance(middle(S(c), H(r)), middle(S(c + 1), H(r + 1))) * 0.999f
        };
        Grid(outward, across, (r, c) => middle(S(c), H(r)) + normal * Half(r, c), Uv, (r, c) => new(S(c), H(r)), flip: !towards, cross: Cross);
        Grid(outward, across, (r, c) => middle(S(c), H(r)) - normal * Half(r, c), Uv, (r, c) => new(S(c), H(r)), flip: towards, cross: Cross);
    }

    /// <summary>A bent path through a few points, in so many pieces.</summary>
    public static Vector3[] Smooth(ReadOnlySpan<Vector3> p, int pieces)
    {
        var path = new Vector3[pieces + 1];
        for (int i = 0; i <= pieces; i++)
        {
            float f = i / (float)pieces * (p.Length - 1);
            int k = Math.Min((int)f, p.Length - 2);
            float t = f - k;
            Vector3 a = k > 0 ? p[k - 1] : 2 * p[0] - p[1], b = p[k], c = p[k + 1], d = k + 2 < p.Length ? p[k + 2] : 2 * p[^1] - p[^2];
            path[i] = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - 3 * c + d - a) * (t * t * t));
        }
        return path;
    }

    /// <summary>A tooth, a spine, a bristle: three sides and a point, and closed at its root.</summary>
    public void Spike(Vector3 root, Vector3 tip, float radius, int sides = 3)
    {
        Vector3 t = Vector3.Normalize(tip - root), x = Vector3.Normalize(Vector3.Cross(MathF.Abs(t.Y) > 0.8f ? Vector3.UnitZ : Vector3.UnitY, t)),
                y = Vector3.Cross(t, x);
        Vector3 back = root - t * (radius * 0.5f);
        Grid(3, sides, (r, c) => r == 0 ? back : r == 2 ? tip : root + (x * MathF.Cos(MathF.Tau * c / sides) + y * MathF.Sin(MathF.Tau * c / sides)) * radius,
             (r, c) => new(r * 0.1f, c * 0.02f), (r, c) => new(c / (float)sides, r / 2f), wrap: true, flip: true);
    }

    /// <summary>A flat patch lying on a body: a spot, a light. S and H are 0 in the middle; H is 1 round the rim.</summary>
    public void Patch(Vector3 at, Vector3 normal, Vector3 along, float length, float width, int sides = 5, float uneven = 0)
    {
        Vector3 y = Vector3.Normalize(Vector3.Cross(normal, along)), x = Vector3.Cross(y, normal);
        int[] rim = new int[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = MathF.Tau * i / sides, k = 1 + uneven * (Ink.Noise(at * 900 + new Vector3(i * 3.3f)) - 0.5f);
            rim[i] = Add(at + (x * (MathF.Cos(a) * length) + y * (MathF.Sin(a) * width)) * k, new Vector2(MathF.Cos(a) * length, MathF.Sin(a) * width),
                         new Vector3(0, 1, 0));
        }
        for (int i = 1; i + 1 < sides; i++) _faces.Add(new Face(rim[0], rim[i], rim[i + 1], -1, Skin));
    }

    // ---- paint ----

    /// <summary>Cuts the faces along the line where a function has a value. Far away it does nothing.</summary>
    public void Cut(Func<Spot, float> f, float level = 0, Func<Spot, bool>? where = null)
    {
        if (Lod == 2) return;
        var value = new float[_rest.Count];
        for (int i = _firstCorner; i < value.Length; i++) value[i] = f(At(i)) - level;
        var looked = new bool[_faces.Count];
        for (int i = _firstFace; i < _faces.Count; i++) looked[i] = where is null || where(Middle(_faces[i]));

        // A line that passes close by a corner goes through it, or there would be splinters.
        void Snap(int a, int b)
        {
            if (value[a] * value[b] >= 0) return;
            float t = value[a] / (value[a] - value[b]);
            if (t < 0.08f) value[a] = 0;
            else if (t > 0.92f) value[b] = 0;
        }
        for (int i = _firstFace; i < _faces.Count; i++)
        {
            if (!looked[i]) continue;
            Snap(_faces[i].A, _faces[i].B);
            Snap(_faces[i].B, _faces[i].C);
            Snap(_faces[i].C, _faces[i].A);
        }

        var cuts = new Dictionary<(int, int), int>();
        void Split(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            (a, b) = key;
            if (value[a] * value[b] >= 0 || cuts.ContainsKey(key)) return;
            float low = 0, high = 1, t = value[a] / (value[a] - value[b]), sign = value[a];
            for (int k = 0; k < 6; k++)
            {
                float here = f(Between(a, b, t)) - level;
                if (here * sign > 0) low = t;
                else high = t;
                t = (low + high) / 2;
            }
            t = Math.Clamp(t, 0.03f, 0.97f);
            cuts[key] = Add(Vector3.Lerp(_rest[a], _rest[b], t), Vector2.Lerp(_uv[a], _uv[b], t), Vector3.Lerp(_on[a], _on[b], t), _washed[a]);
        }
        for (int i = _firstFace; i < _faces.Count; i++)
        {
            if (!looked[i]) continue;
            Split(_faces[i].A, _faces[i].B);
            Split(_faces[i].B, _faces[i].C);
            Split(_faces[i].C, _faces[i].A);
        }
        if (cuts.Count == 0) return;

        // A face beside one that was cut is cut as well, or a crack would open between them.
        int On(int a, int b) => cuts.GetValueOrDefault(a < b ? (a, b) : (b, a), -1);
        var faces = _faces.GetRange(0, _firstFace);
        for (int i = _firstFace; i < _faces.Count; i++)
        {
            Face t = _faces[i];
            int ab = On(t.A, t.B), bc = On(t.B, t.C), ca = On(t.C, t.A), count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
            void Keep(int a, int b, int c) => faces.Add(t with { A = a, B = b, C = c });
            if (count == 0) faces.Add(t);
            else if (count == 3)
            {
                Keep(t.A, ab, ca);
                Keep(ab, t.B, bc);
                Keep(ca, bc, t.C);
                Keep(ab, bc, ca);
            }
            else if (count == 1)
            {
                if (ab >= 0) One(t.A, t.B, t.C, ab);
                else if (bc >= 0) One(t.B, t.C, t.A, bc);
                else One(t.C, t.A, t.B, ca);
            }
            else if (bc < 0) Two(t.A, t.B, t.C, ab, ca);
            else if (ca < 0) Two(t.B, t.C, t.A, bc, ab);
            else Two(t.C, t.A, t.B, ca, bc);

            void One(int a, int b, int c, int m)
            {
                Keep(a, m, c);
                Keep(m, b, c);
            }
            void Two(int a, int b, int c, int m, int n)
            {
                Keep(a, m, n);
                if (Vector3.DistanceSquared(_rest[m], _rest[c]) < Vector3.DistanceSquared(_rest[b], _rest[n]))
                {
                    Keep(m, b, c);
                    Keep(m, c, n);
                }
                else
                {
                    Keep(m, b, n);
                    Keep(b, c, n);
                }
            }
        }
        _faces = faces;
    }

    private Spot Between(int a, int b, float t)
    {
        Vector3 on = Vector3.Lerp(_on[a], _on[b], t);
        return new Spot(Vector3.Lerp(_rest[a], _rest[b], t), on.X, on.Y, on.Z);
    }

    private Spot Middle(Face t)
    {
        Vector3 on = (_on[t.A] + _on[t.B] + _on[t.C]) / 3;
        return new Spot((_rest[t.A] + _rest[t.B] + _rest[t.C]) / 3, on.X, on.Y, on.Z);
    }

    /// <summary>Lays a colour over the faces whose middle is in the right place; far away, over the corners that are.</summary>
    public void Paint(Brush brush, Func<Spot, bool>? where = null, KitMaterial? skin = null)
    {
        var over = new Dictionary<int, int>();
        int Over(int paint)
        {
            if (over.TryGetValue(paint, out int p)) return p;
            _paints.Add((paint, brush));
            return over[paint] = _paints.Count - 1;
        }
        if (Lod == 2)
        {
            for (int i = _firstCorner; i < _rest.Count; i++)
                if (where is null || where(At(i)))
                    _washed[i] = Over(_washed[i]);
            return;
        }
        for (int i = _firstFace; i < _faces.Count; i++)
            if (where is null || where(Middle(_faces[i])))
                _faces[i] = _faces[i] with { Paint = Over(_faces[i].Paint), Skin = skin ?? _faces[i].Skin };
    }

    public void Paint(Vector4 colour, Func<Spot, bool>? where = null, KitMaterial? skin = null) => Paint((_, _) => colour, where, skin);

    /// <summary>Paints where a function is above nothing, with a crisp edge.</summary>
    public void Patch(Func<Spot, float> f, Brush brush, Func<Spot, bool>? where = null)
    {
        Cut(f, 0, where);
        Paint(brush, p => f(p) > 0 && (where is null || where(p)));
    }

    public void Patch(Func<Spot, float> f, Vector4 colour, Func<Spot, bool>? where = null) => Patch(f, (_, _) => colour, where);

    /// <summary>Paints where a function is between two values, with crisp edges.</summary>
    public void Band(Func<Spot, float> f, float low, float high, Brush brush, Func<Spot, bool>? where = null)
    {
        Cut(f, low, where);
        Cut(f, high, where);
        Paint(brush, p => f(p) > low && f(p) < high && (where is null || where(p)));
    }

    public void Band(Func<Spot, float> f, float low, float high, Vector4 colour, Func<Spot, bool>? where = null) =>
        Band(f, low, high, (_, _) => colour, where);

    private Vector4 Colour(int paint, int corner) =>
        paint < 0 ? Vector4.One : _paints[paint].Brush(At(corner), Colour(_paints[paint].Parent, corner));

    // ---- form ----

    /// <summary>Lifts the resting surface along its normal, or presses it in: a gill cover, a lip, a brow.</summary>
    public void Raise(Func<Spot, float> by)
    {
        Vector3[] n = Normals(_rest, _firstFace);
        for (int i = _firstCorner; i < _rest.Count; i++) _place[i] = _rest[i] = _rest[i] + n[i] * by(At(i));
    }

    /// <summary>Moves what was built since <see cref="Begin"/>.</summary>
    public void Move(Func<Spot, Vector3, Vector3> to)
    {
        for (int i = _firstCorner; i < _rest.Count; i++) _place[i] = to(At(i), _place[i]);
    }

    public void Move(Matrix4x4 by) => Move((_, p) => Vector3.Transform(p, by));

    /// <summary>Moves everything that there is.</summary>
    public void MoveAll(Func<Vector3, Vector3> to)
    {
        for (int i = 0; i < _place.Count; i++) _place[i] = to(_place[i]);
    }

    /// <summary>The lowest any corner is.</summary>
    public float Lowest() => _place.Min(p => p.Y);

    private Vector3[] Normals(List<Vector3> p, int firstFace)
    {
        var n = new Vector3[p.Count];
        for (int i = firstFace; i < _faces.Count; i++)
        {
            Face t = _faces[i];
            Vector3 ab = p[t.B] - p[t.A], bc = p[t.C] - p[t.B], ca = p[t.A] - p[t.C], face = Vector3.Cross(ab, -ca);
            float size = face.Length();
            if (size < 1e-13f) continue;
            face /= size;
            // Weighted by the angle at the corner, so that how a face happens to be cut does not tilt the shading.
            n[t.A] += face * Angle(ab, -ca);
            n[t.B] += face * Angle(bc, -ab);
            n[t.C] += face * Angle(ca, -bc);
        }
        for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-12f ? Vector3.Normalize(n[i]) : Vector3.UnitY;
        return n;

        static float Angle(Vector3 u, Vector3 v) =>
            MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / MathF.Max(u.Length() * v.Length(), 1e-20f), -1, 1));
    }

    /// <param name="shade">How light all its colours are.</param>
    public KitMesh Finish(string name, float shade = 1)
    {
        var mesh = new KitMesh { Name = name };
        Vector3[] n = Normals(_place, 0);
        var index = new Dictionary<(int, int, KitMaterial), uint>();
        foreach (Face t in _faces)
        {
            mesh.Indices.Add(Corner(t.A, t));
            mesh.Indices.Add(Corner(t.B, t));
            mesh.Indices.Add(Corner(t.C, t));
        }
        return mesh;

        uint Corner(int i, Face t)
        {
            int paint = Lod == 2 ? _washed[i] : t.Paint;
            if (index.TryGetValue((i, paint, t.Skin), out uint at)) return at;
            mesh.Vertices.Add(new KitVertex(_place[i], n[i], _uv[i], Ink.Tint(Ink.Dim(Colour(paint, i), shade)), t.Skin));
            return index[(i, paint, t.Skin)] = (uint)mesh.Vertices.Count - 1;
        }
    }
}

/// <summary>Colours as red, green, blue and alpha, 0..1.</summary>
internal static class Ink
{
    /// <param name="rgb">0xRRGGBB.</param>
    /// <param name="glow">How much it shines by itself, 0..1.</param>
    public static Vector4 Hex(uint rgb, float glow = 0) =>
        new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1 - glow);

    public static uint Tint(Vector4 c)
    {
        static uint Byte(float v) => (uint)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
        return Byte(c.W) << 24 | Byte(c.Z) << 16 | Byte(c.Y) << 8 | Byte(c.X);
    }

    public static Vector4 Mix(Vector4 a, Vector4 b, float t) => Vector4.Lerp(a, b, Math.Clamp(t, 0, 1));

    /// <summary>Lighter or darker; its shine stays as it is.</summary>
    public static Vector4 Dim(Vector4 c, float k) => new(c.X * k, c.Y * k, c.Z * k, c.W);

    public static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static float Hash(int x, int y, int z)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177;
        h = (h ^ (h >> 16)) * 2246822519;
        return ((h ^ (h >> 13)) & 0xFFFFFF) / 16777216f;
    }

    /// <summary>Blotches: noise 0..1 that changes over about one unit.</summary>
    public static float Noise(Vector3 p)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float fx = Smooth(0, 1, p.X - x), fy = Smooth(0, 1, p.Y - y), fz = Smooth(0, 1, p.Z - z);
        float L(float a, float b, float t) => a + (b - a) * t;
        float Plane(int k) => L(L(Hash(x, y, k), Hash(x + 1, y, k), fx), L(Hash(x, y + 1, k), Hash(x + 1, y + 1, k), fx), fy);
        return L(Plane(z), Plane(z + 1), fz);
    }
}

/// <summary>A smooth curve through a row of points that never swings past them. Beyond its ends it stays level.</summary>
internal sealed class Line
{
    private readonly float[] _x, _y, _slope;

    /// <param name="knots">x, y, x, y, ... with x rising.</param>
    public Line(params double[] knots)
    {
        int n = knots.Length / 2;
        _x = new float[n];
        _y = new float[n];
        _slope = new float[n];
        for (int i = 0; i < n; i++)
        {
            _x[i] = (float)knots[2 * i];
            _y[i] = (float)knots[2 * i + 1];
        }
        for (int i = 0; i < n; i++)
        {
            float before = i > 0 ? (_y[i] - _y[i - 1]) / (_x[i] - _x[i - 1]) : 0, after = i + 1 < n ? (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]) : 0;
            if (i == 0) _slope[i] = after;
            else if (i == n - 1) _slope[i] = before;
            else _slope[i] = before * after <= 0 ? 0 : 2 * before * after / (before + after);
        }
    }

    public float At(float x)
    {
        int n = _x.Length;
        if (x <= _x[0]) return _y[0];
        if (x >= _x[n - 1]) return _y[n - 1];
        int i = 0;
        while (x > _x[i + 1]) i++;
        float w = _x[i + 1] - _x[i], t = (x - _x[i]) / w, u = 1 - t;
        return _y[i] * (1 + 2 * t) * u * u + _y[i + 1] * (3 - 2 * t) * t * t + _slope[i] * w * t * u * u - _slope[i + 1] * w * t * t * u;
    }

    public float this[float x] => At(x);
}
