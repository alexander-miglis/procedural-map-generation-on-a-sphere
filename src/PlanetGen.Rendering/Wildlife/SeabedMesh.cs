using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>How a stem or a twig ends.</summary>
internal enum Tip : byte { Open, Point, Round }

/// <summary>
/// What the growths of the sea floor are put together from: smooth skins, stems, blades and lumps.
///
/// Everything is first gathered as it stands in still water. <see cref="Finish"/> then darkens what lies deep
/// between its neighbours and lets the water bend the whole. No face is ever left out because it is small, so
/// all poses of a cycle have the same corners.
///
/// Rows run along a skin and columns round it; the outside is where (next row) x (next column) points. UVs are
/// metres with U along the rows.
/// </summary>
internal sealed partial class SeabedMesh(string name)
{
    private readonly record struct Raw(Vector3 P, Vector3 N, Vector2 Uv, uint Tint, KitMaterial Material, int Water);

    private readonly List<Raw> _raw = new();
    private readonly List<Func<Vector3, Vector3>?> _waters = [null];
    private readonly Stack<Matrix4x4> _frames = new();
    private Matrix4x4 _frame = Matrix4x4.Identity;
    private bool _mirrored;
    private int _water;

    public KitMesh Mesh { get; } = new() { Name = name };
    public KitMaterial Material { get; set; } = KitMaterial.Coral;

    /// <summary>How many times finer than life the skin is laid on. For small things, and fine-grained ones.</summary>
    public float Grain { get; set; } = 1;

    public int Triangles => Mesh.Indices.Count / 3;

    /// <summary>Nothing drawn from now on moves with the water, whatever it asks for.</summary>
    public bool Still { get; set; }

    /// <summary>Where the water takes a point of the finished model. Holds for what is drawn after it is set.</summary>
    public Func<Vector3, Vector3>? Water
    {
        get => _waters[_water];
        set
        {
            if (value == null || Still) { _water = 0; return; }
            _waters.Add(value);
            _water = _waters.Count - 1;
        }
    }

    public SeabedMesh With(KitMaterial material, float grain = 1)
    {
        Material = material;
        Grain = grain;
        return this;
    }

    // ---- frames ----

    public void Push(Matrix4x4 local)
    {
        _frames.Push(_frame);
        _frame = local * _frame;
        _mirrored = _frame.GetDeterminant() < 0;
    }

    public void Push(Vector3 at, float turn = 0, float scale = 1) =>
        Push(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at));

    /// <summary>A frame that stands on a slope: its Y goes along <paramref name="up"/>.</summary>
    public void Push(Vector3 at, Vector3 up, float turn, float scale = 1) =>
        Push(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(turn) * Upright(up) * Matrix4x4.CreateTranslation(at));

    public void Pop()
    {
        _frame = _frames.Pop();
        _mirrored = _frame.GetDeterminant() < 0;
    }

    public Vector3 ToModel(Vector3 p) => Vector3.Transform(p, _frame);

    /// <summary>The shortest turn that brings Y to a direction.</summary>
    public static Matrix4x4 Upright(Vector3 up)
    {
        up = Vector3.Normalize(up);
        Vector3 axis = Vector3.Cross(Vector3.UnitY, up);
        float s = axis.Length();
        if (s < 1e-5f) return up.Y > 0 ? Matrix4x4.Identity : Matrix4x4.CreateRotationX(MathF.PI);
        return Matrix4x4.CreateFromAxisAngle(axis / s, MathF.Atan2(s, up.Y));
    }

    public void Anchor(string kind, Vector3 at, Vector3 direction) =>
        Mesh.Anchors.Add(new KitAnchor(kind, ToModel(at), Vector3.Normalize(Vector3.TransformNormal(direction, _frame))));

    // ---- corners ----

    public int Corner(Vector3 p, Vector3 n, Vector2 uv, uint tint)
    {
        (Vector3 a, Vector3 b) = Tangents(n);
        Vector3 m = Vector3.Cross(Vector3.TransformNormal(a, _frame), Vector3.TransformNormal(b, _frame));
        _raw.Add(new Raw(Vector3.Transform(p, _frame), Vector3.Normalize(_mirrored ? -m : m), uv * Grain, tint, Material, _water));
        return _raw.Count - 1;
    }

    public void Triangle(int a, int b, int c)
    {
        Mesh.Indices.Add((uint)a);
        Mesh.Indices.Add((uint)(_mirrored ? c : b));
        Mesh.Indices.Add((uint)(_mirrored ? b : c));
    }

    /// <summary>Two directions at right angles to a normal; their cross product is the normal.</summary>
    private static (Vector3, Vector3) Tangents(Vector3 n)
    {
        Vector3 a = Vector3.Normalize(Vector3.Cross(MathF.Abs(n.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, n));
        return (a, Vector3.Cross(n, a));
    }

    /// <summary>Triangles that shade as one surface.</summary>
    /// <param name="weld">For every corner, the one it has its normal in common with.</param>
    public void Smooth(ReadOnlySpan<Vector3> p, ReadOnlySpan<Vector2> uv, ReadOnlySpan<uint> tint, ReadOnlySpan<int> corners,
                       ReadOnlySpan<int> weld = default)
    {
        var n = new Vector3[p.Length];
        for (int i = 0; i < corners.Length; i += 3)
        {
            int a = corners[i], b = corners[i + 1], c = corners[i + 2];
            Vector3 ab = p[b] - p[a], bc = p[c] - p[b], ca = p[a] - p[c], face = Vector3.Cross(ab, -ca);
            float size = face.Length();
            if (size < 1e-12f) continue;
            face /= size;
            n[weld.IsEmpty ? a : weld[a]] += face * Angle(ab, -ca);
            n[weld.IsEmpty ? b : weld[b]] += face * Angle(bc, -ab);
            n[weld.IsEmpty ? c : weld[c]] += face * Angle(ca, -bc);
        }
        int first = _raw.Count;
        for (int i = 0; i < p.Length; i++)
        {
            Vector3 normal = n[weld.IsEmpty ? i : weld[i]];
            Corner(p[i], normal.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(normal), uv[i], tint[i]);
        }
        for (int i = 0; i < corners.Length; i += 3) Triangle(first + corners[i], first + corners[i + 1], first + corners[i + 2]);

        static float Angle(Vector3 u, Vector3 v) =>
            MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / MathF.Max(1e-12f, u.Length() * v.Length()), -1, 1));
    }

    // ---- shapes ----

    /// <summary>A smooth grid of points.</summary>
    /// <param name="wrap">The last column repeats the first.</param>
    /// <param name="startPoint">The first row is a single point.</param>
    /// <param name="inside">Show the other side of it.</param>
    public void Skin(int rows, int columns, Func<int, int, Vector3> at, Func<int, int, uint> tint, bool wrap = true,
                     bool startPoint = false, bool endPoint = false, bool inside = false, Func<int, int, Vector2>? uv = null)
    {
        int count = rows * columns;
        var p = new Vector3[count];
        var t = new Vector2[count];
        var shade = new uint[count];
        var weld = new int[count];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = r * columns + c;
                p[i] = at(r, wrap ? c % (columns - 1) : c);
                shade[i] = tint(r, wrap ? c % (columns - 1) : c);
                weld[i] = r == 0 && startPoint || r == rows - 1 && endPoint ? r * columns : wrap && c == columns - 1 ? i - c : i;
            }
        if (uv != null)
            for (int i = 0; i < count; i++) t[i] = uv(i / columns, i % columns);
        else
        {
            float girth = 0, along = 0;
            for (int r = 0; r < rows; r++)
            {
                float round = 0;
                for (int c = 1; c < columns; c++) round += Vector3.Distance(p[r * columns + c], p[r * columns + c - 1]);
                girth = MathF.Max(girth, round);
            }
            // Round something thick the skin has to close, or a seam would show.
            float tile = Material >= WildlifeSkins.First ? WildlifeSkins.Metres(Material) / Grain : 1;
            if (wrap && girth > 0.6f * tile) girth = MathF.Max(1, MathF.Round(girth / tile)) * tile;
            for (int r = 0; r < rows; r++)
            {
                if (r > 0)
                {
                    float step = 0;
                    for (int c = 0; c < columns; c++) step += Vector3.Distance(p[r * columns + c], p[(r - 1) * columns + c]);
                    along += step / columns;
                }
                for (int c = 0; c < columns; c++) t[r * columns + c] = new Vector2(along, girth * c / (columns - 1));
            }
        }

        var corners = new List<int>((rows - 1) * (columns - 1) * 6);
        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c + 1 < columns; c++)
            {
                int i = r * columns + c;
                if (r > 0 || !startPoint) Add(i, r == rows - 2 && endPoint ? i + columns : i + columns + 1, i + 1);
                if (r < rows - 2 || !endPoint) Add(i, i + columns, i + columns + 1);
            }
        Smooth(p, t, shade, [.. corners], weld);

        void Add(int a, int b, int c)
        {
            corners.Add(a);
            corners.Add(inside ? c : b);
            corners.Add(inside ? b : c);
        }
    }

    /// <summary>A stem through a row of points.</summary>
    /// <param name="round">What the radius is multiplied by at a point and a side of it.</param>
    public void Stem(ReadOnlySpan<Vector3> path, Func<int, float> radius, Func<int, uint> tint, int sides,
                     Tip tip = Tip.Point, Func<int, int, float>? round = null, bool startPoint = false)
    {
        int n = path.Length, rows = tip == Tip.Round ? n + 2 : n;
        var centre = new Vector3[rows];
        var x = new Vector3[rows];
        var y = new Vector3[rows];
        var size = new float[rows];
        Vector3 side = default;
        for (int i = 0; i < n; i++)
        {
            Vector3 along = Vector3.Normalize(path[Math.Min(i + 1, n - 1)] - path[Math.Max(i - 1, 0)]);
            side = i == 0 ? Vector3.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY, along)
                          : side - along * Vector3.Dot(side, along);
            side = Vector3.Normalize(side);
            (centre[i], x[i], y[i], size[i]) = (path[i], side, Vector3.Cross(side, along), radius(i));
        }
        if (tip == Tip.Point) size[n - 1] = 0;
        if (startPoint) size[0] = 0;
        if (tip == Tip.Round)
        {
            Vector3 along = Vector3.Normalize(path[n - 1] - path[n - 2]);
            float r = size[n - 1];
            (centre[n], x[n], y[n], size[n]) = (path[n - 1] + along * r * 0.6f, x[n - 1], y[n - 1], r * 0.72f);
            (centre[n + 1], x[n + 1], y[n + 1], size[n + 1]) = (path[n - 1] + along * r * 0.9f, x[n - 1], y[n - 1], 0);
        }
        Skin(rows, sides + 1, (r, c) =>
        {
            float a = MathF.Tau * c / sides, k = size[r] * (round?.Invoke(Math.Min(r, n - 1), c) ?? 1);
            return centre[r] + x[r] * (MathF.Cos(a) * k) + y[r] * (MathF.Sin(a) * k);
        }, (r, _) => tint(Math.Min(r, n - 1)), endPoint: tip != Tip.Open, startPoint: startPoint);
    }

    public void Stem(Vector3 a, Vector3 b, float ra, float rb, uint ta, uint tb, int sides, Tip tip = Tip.Point) =>
        Stem([a, b], i => i == 0 ? ra : rb, i => i == 0 ? ta : tb, sides, tip);

    /// <summary>
    /// A profile spun about the upright axis. It may turn over at a rim and go down again on the inside: the
    /// skin stays on the left of the way it runs.
    /// </summary>
    /// <param name="shape">Moves a point: for ribs, a bend, a ragged edge.</param>
    public void Turned(ReadOnlySpan<Vector2> profile, int sides, Func<int, int, uint> tint, Func<int, int, Vector3, Vector3>? shape = null,
                       bool startPoint = false, bool endPoint = false, bool inside = false)
    {
        Vector2[] line = profile.ToArray();
        Skin(line.Length, sides + 1, (r, c) =>
        {
            float a = MathF.Tau * c / sides;
            var p = new Vector3(MathF.Cos(a) * line[r].X, line[r].Y, MathF.Sin(a) * line[r].X);
            return shape?.Invoke(r, c, p) ?? p;
        }, tint, startPoint: startPoint, endPoint: endPoint, inside: inside);
    }

    /// <summary>A flat blade, seen from both sides. It ends in a point where the last half width is nought.</summary>
    /// <param name="across">Half the width at each point, as a vector to the right hand edge.</param>
    /// <param name="thick">Hardly anything: from the edge one looks in between its two sides.</param>
    /// <param name="cup">How far its edges are turned up, as a share of the half width. Costs twice the triangles.</param>
    /// <param name="lit">How far its normals lean up, so that light seems to come through it from above.</param>
    public void Blade(ReadOnlySpan<Vector3> path, ReadOnlySpan<Vector3> across, Func<int, uint> tint, float thick = 0.0003f,
                      float cup = 0, float lit = 0.7f)
    {
        int n = path.Length, wide = cup == 0 ? 2 : 3;
        bool point = across[n - 1].LengthSquared() < 1e-10f;
        var facing = new Vector3[n];
        var along = new float[n];
        Vector3 last = default;
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = path[Math.Min(i + 1, n - 1)] - path[Math.Max(i - 1, 0)];
            Vector3 face = Vector3.Cross(dir, across[i].LengthSquared() > 1e-10f ? across[i] : across[Math.Max(0, i - 1)]);
            facing[i] = last = face.LengthSquared() < 1e-14f ? last == default ? Vector3.UnitY : last : Vector3.Normalize(face);
            if (i > 0) along[i] = along[i - 1] + Vector3.Distance(path[i], path[i - 1]);
        }
        foreach (float s in (ReadOnlySpan<float>)[1, -1])
        {
            int first = _raw.Count;
            for (int i = 0; i < n; i++)
            {
                float half = across[i].Length();
                Vector3 edge = half > 1e-5f ? across[i] / half : default;
                for (int c = 0; c < wide; c++)
                {
                    float x = c * 2f / (wide - 1) - 1;
                    Vector3 p = path[i] + across[i] * x + facing[i] * (s * thick / 2 + MathF.Abs(x) * cup * half);
                    // Lit as if it were a little rounded, which keeps it from looking cut out of card.
                    Vector3 normal = Vector3.Normalize(Vector3.Normalize(facing[i] * s + edge * (x * (0.35f - s * cup * 0.7f))) + new Vector3(0, lit, 0));
                    Corner(p, normal, new Vector2(along[i], half * x), tint(i));
                }
            }
            for (int i = 0; i + 1 < n; i++)
                for (int c = 0; c + 1 < wide; c++)
                {
                    int a = first + i * wide + c, b = a + wide;
                    if (point && i == n - 2)
                    {
                        if (s > 0) Triangle(a, b, a + 1);
                        else Triangle(a, a + 1, b);
                        continue;
                    }
                    if (s > 0) { Triangle(a, b, b + 1); Triangle(a, b + 1, a + 1); }
                    else { Triangle(a, b + 1, b); Triangle(a, a + 1, b + 1); }
                }
        }
    }

    /// <summary>
    /// A ball of even triangles pushed into any shape. The skin is laid on from the top, without a seam.
    /// </summary>
    /// <param name="fine">Into how many pieces each edge of the icosahedron is cut: 20 x its square triangles.</param>
    /// <param name="at">Where a direction from the middle ends up.</param>
    /// <param name="tint">Colour for a direction and a place.</param>
    /// <param name="cut">What points further down than this is left out.</param>
    public void Lump(int fine, Func<Vector3, Vector3> at, Func<Vector3, Vector3, uint> tint, float cut = -2,
                     Func<Vector3, Vector3, Vector2>? uv = null)
    {
        (Vector3[] dirs, int[] corners) = Ball(fine);
        var index = new int[dirs.Length];
        Array.Fill(index, -1);
        var p = new List<Vector3>();
        var from = new List<Vector3>();
        var kept = new List<int>();
        float size = 0;
        for (int i = 0; i < corners.Length; i += 3)
        {
            if (dirs[corners[i]].Y < cut && dirs[corners[i + 1]].Y < cut && dirs[corners[i + 2]].Y < cut) continue;
            for (int k = 0; k < 3; k++)
            {
                int d = corners[i + k];
                if (index[d] < 0)
                {
                    index[d] = p.Count;
                    p.Add(at(dirs[d]));
                    from.Add(dirs[d]);
                }
                kept.Add(index[d]);
            }
        }
        Vector3 middle = default;
        foreach (Vector3 q in p) middle += q / p.Count;
        foreach (Vector3 q in p) size += Vector3.Distance(q, middle) / p.Count;
        var t = new Vector2[p.Count];
        var shade = new uint[p.Count];
        for (int i = 0; i < p.Count; i++)
        {
            Vector3 d = from[i];
            float flat = MathF.Sqrt(d.X * d.X + d.Z * d.Z), angle = MathF.Atan2(flat, d.Y);
            t[i] = uv?.Invoke(d, p[i]) ?? (flat < 1e-5f ? default : new Vector2(d.X, d.Z) * (angle * size / flat));
            shade[i] = tint(d, p[i]);
        }
        Smooth([.. p], t, shade, [.. kept]);
    }

    /// <summary>
    /// A ball pushed into shape that keeps its edges: faces shade as one only where they nearly lie in a plane.
    /// The skin is laid on from three sides, whichever a face looks to, so it is nowhere drawn out.
    /// </summary>
    /// <param name="edge">Cosine of the angle from which on an edge is seen.</param>
    public void Rock(int fine, Func<Vector3, Vector3> at, Func<Vector3, Vector3, uint> tint, float cut = -2, float edge = 0.80f)
    {
        (Vector3[] dirs, int[] corners) = Ball(fine);
        var p = new Vector3[dirs.Length];
        for (int i = 0; i < p.Length; i++) p[i] = at(dirs[i]);
        var face = new Vector3[corners.Length / 3];
        var about = new List<int>[dirs.Length];
        for (int f = 0; f < face.Length; f++)
        {
            face[f] = Vector3.Cross(p[corners[f * 3 + 1]] - p[corners[f * 3]], p[corners[f * 3 + 2]] - p[corners[f * 3]]);
            for (int k = 0; k < 3; k++) (about[corners[f * 3 + k]] ??= []).Add(f);
        }
        var known = new Dictionary<(int, int, Vector3), int>();
        Span<int> c = stackalloc int[3];
        for (int f = 0; f < face.Length; f++)
        {
            if (Enumerable.Range(0, 3).All(k => dirs[corners[f * 3 + k]].Y < cut)) continue;
            Vector3 way = Vector3.Normalize(face[f]), big = Vector3.Abs(way);
            int side = big.Y >= big.X && big.Y >= big.Z ? 1 : big.X > big.Z ? 0 : 2;
            for (int k = 0; k < 3; k++)
            {
                int d = corners[f * 3 + k];
                Vector3 n = default;
                foreach (int other in about[d])
                    if (Vector3.Dot(Vector3.Normalize(face[other]), way) > edge) n += face[other];
                n = Vector3.Normalize(n);
                if (!known.TryGetValue((d, side, n), out c[k]))
                {
                    Vector3 q = p[d];
                    known[(d, side, n)] = c[k] = Corner(q, n, side switch { 0 => new Vector2(q.Z, q.Y), 1 => new Vector2(q.X, q.Z), _ => new Vector2(q.X, q.Y) }, tint(dirs[d], q));
                }
            }
            Triangle(c[0], c[1], c[2]);
        }
    }

    /// <summary>A small ball or a bud, of two triangles to a side.</summary>
    /// <param name="axis">Half its length, as a vector.</param>
    public void Bead(Vector3 centre, Vector3 axis, float radius, uint foot, uint tip, float fattest = 0.5f, int sides = 4)
    {
        Vector3 up = Vector3.Normalize(axis);
        (Vector3 a, Vector3 b) = Tangents(up);
        Vector3 belly = centre + axis * (fattest * 2 - 1);
        int first = _raw.Count;
        uint middle = Hue.Mix(foot, tip, 0.5f);
        Corner(centre - axis, -up, default, foot);
        for (int i = 0; i < sides; i++)
        {
            Vector3 side = a * MathF.Cos(MathF.Tau * i / sides) + b * MathF.Sin(MathF.Tau * i / sides);
            Corner(belly + side * radius, side, new Vector2(axis.Length(), i * radius * 1.5f), middle);
        }
        int top = Corner(centre + axis, up, new Vector2(axis.Length() * 2, 0), tip);
        for (int i = 0; i < sides; i++)
        {
            int j = first + 1 + i, k = first + 1 + (i + 1) % sides;
            Triangle(first, k, j);
            Triangle(top, j, k);
        }
    }

    /// <summary>A flat polygon with its own normal, U along its first edge.</summary>
    public void Flat(ReadOnlySpan<Vector3> p, uint tint)
    {
        Vector3 n = default;
        for (int i = 1; i + 1 < p.Length; i++) n += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
        n = n.LengthSquared() < 1e-16f ? Vector3.UnitY : Vector3.Normalize(n);
        Vector3 x = p[1] - p[0];
        x = x.LengthSquared() < 1e-12f ? Tangents(n).Item1 : Vector3.Normalize(x);
        Vector3 y = Vector3.Cross(n, x);
        int first = _raw.Count;
        foreach (Vector3 q in p) Corner(q, n, new Vector2(Vector3.Dot(q - p[0], x), Vector3.Dot(q - p[0], y)), tint);
        for (int i = 1; i + 1 < p.Length; i++) Triangle(first, first + i, first + i + 1);
    }

    /// <summary>A squared timber, a slab, a splinter: six sides, hard edges.</summary>
    /// <param name="wide">Half its width as a vector, <paramref name="high"/> half its height.</param>
    /// <param name="taper">What is left of its width and height at the far end.</param>
    /// <param name="ends">How many of its ends can be seen; the near one is the first to go.</param>
    public void Bar(Vector3 a, Vector3 b, Vector3 wide, Vector3 high, uint tint, float taper = 1, int ends = 2)
    {
        if (Vector3.Dot(Vector3.Cross(wide, high), b - a) > 0) wide = -wide;
        Vector3 w = wide * taper, h = high * taper;
        Flat([a + wide - high, b + w - h, b + w + h, a + wide + high], tint);
        Flat([a - wide + high, b - w + h, b - w - h, a - wide - high], tint);
        Flat([a + wide + high, b + w + h, b - w + h, a - wide + high], Hue.Shade(tint, 1.06f));
        Flat([a - wide - high, b - w - h, b + w - h, a + wide - high], Hue.Shade(tint, 0.8f));
        if (ends > 0) Flat([b - w + h, b + w + h, b + w - h, b - w - h], Hue.Shade(tint, 0.7f));
        if (ends > 1) Flat([a - wide - high, a + wide - high, a + wide + high, a - wide + high], Hue.Shade(tint, 0.7f));
    }

    /// <summary>Another model, with its own colours.</summary>
    public void Take(KitMesh other)
    {
        int first = _raw.Count;
        (KitMaterial material, float grain) = (Material, Grain);
        Grain = 1;
        foreach (KitVertex v in other.Vertices)
        {
            Material = v.Material;
            Corner(v.Position, v.Normal, v.Uv, v.Tint);
        }
        for (int i = 0; i < other.Indices.Count; i += 3)
            Triangle(first + (int)other.Indices[i], first + (int)other.Indices[i + 1], first + (int)other.Indices[i + 2]);
        (Material, Grain) = (material, grain);
    }
}
