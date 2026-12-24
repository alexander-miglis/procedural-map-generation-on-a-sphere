// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>Colours in the contract's 0xAABBGGRR order.</summary>
internal static class Tint
{
    public const uint White = 0xFFFFFFFF;

    public static uint Rgb(float r, float g, float b) =>
        0xFF000000u | (Byte(b) << 16) | (Byte(g) << 8) | Byte(r);

    public static uint Grey(float v) => Rgb(v, v, v);

    /// <summary>Lighter or darker, alpha untouched. A tint can never go above white.</summary>
    public static uint Scale(uint c, float k) => Rgb(R(c) * k, G(c) * k, B(c) * k);

    public static uint Mix(uint a, uint b, float t) =>
        Rgb(R(a) + (R(b) - R(a)) * t, G(a) + (G(b) - G(a)) * t, B(a) + (B(b) - B(a)) * t);

    public static float R(uint c) => (c & 255) / 255f;
    public static float G(uint c) => ((c >> 8) & 255) / 255f;
    public static float B(uint c) => ((c >> 16) & 255) / 255f;

    private static uint Byte(float v) => (uint)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
}

/// <summary>
/// SplitMix64. System.Random promises nothing about its sequence from one runtime to the next, and a
/// model has to come out the same on every machine.
/// </summary>
internal struct MoverRng
{
    private ulong _state;

    public MoverRng(int seed, int salt) =>
        _state = ((ulong)(uint)seed << 32 | (uint)salt) * 0x9E3779B97F4A7C15UL ^ 0xD1B54A32D192ED03UL;

    public float Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return ((z ^ (z >> 31)) >> 40) / 16777216f;
    }

    public float Range(float a, float b) => a + (b - a) * Next();
    public int Int(int count) => Math.Min(count - 1, (int)(Next() * count));
    public bool Chance(float p) => Next() < p;
    public T Pick<T>(ReadOnlySpan<T> from) => from[Int(from.Length)];
}

/// <summary>
/// One cross-section of a tube. <c>Side</c> and <c>Up</c> carry the radii, and Side x Up has to point
/// the way the tube runs, which is what makes the skin come out facing outward.
/// </summary>
internal readonly record struct Ring(Vector3 Centre, Vector3 Side, Vector3 Up, uint Tint)
{
    /// <summary>A section across a limb that moves in the fore-and-aft plane: its side axis stays X.</summary>
    public static Ring Limb(Vector3 centre, Vector3 along, float sideRadius, float foreRadius, uint tint)
    {
        Vector3 up = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitX));
        return new Ring(centre, Vector3.UnitX * sideRadius, up * foreRadius, tint);
    }

    /// <summary>A level section, for something that is built from the ground up.</summary>
    public static Ring Level(float x, float y, float z, float rx, float rz, uint tint) =>
        new(new Vector3(x, y, z), new Vector3(rx, 0, 0), new Vector3(0, 0, -rz), tint);
}

/// <summary>
/// The shapes boats, wagons and animals are put together from. Everything is wound counter-clockwise
/// seen from outside and carries its own smooth or flat normals.
///
/// The axes are right-handed with Y up and +Z forward, so +X is the LEFT hand side: port, and the
/// near side of a horse.
///
/// UVs are metres with U along the grain: along a plank, a rope, a tube or a limb. V runs across it.
/// </summary>
internal sealed class MoverMesh
{
    /// <summary>Cross product below which a triangle has no direction worth speaking of, m^2.</summary>
    private const float Sliver = 1e-6f;

    private readonly Stack<Matrix4x4> _frames = new();
    private Matrix4x4 _frame = Matrix4x4.Identity;
    private bool _mirrored;

    public MoverMesh(string name) => Mesh = new KitMesh { Name = name };

    public KitMesh Mesh { get; }
    public KitMaterial Material { get; set; } = KitMaterial.Planks;
    public uint Colour { get; set; } = Tint.White;

    public MoverMesh With(KitMaterial material, uint tint = Tint.White)
    {
        Material = material;
        Colour = tint;
        return this;
    }

    // ---- frames ----

    public void Push(Matrix4x4 local)
    {
        _frames.Push(_frame);
        _frame = local * _frame;
        _mirrored = _frame.GetDeterminant() < 0;
    }

    public void Push(Vector3 at, float turn = 0) =>
        Push(Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at));

    public void Pop()
    {
        _frame = _frames.Pop();
        _mirrored = _frame.GetDeterminant() < 0;
    }

    /// <summary>Draws something on the port side and its mirror image to starboard.</summary>
    public void BothSides(Action draw)
    {
        draw();
        Push(Matrix4x4.CreateScale(-1, 1, 1));
        draw();
        Pop();
    }

    public Vector3 ToModel(Vector3 p) => Vector3.Transform(p, _frame);

    public void Anchor(string kind, Vector3 at, Vector3 direction) =>
        Mesh.Anchors.Add(new KitAnchor(kind, ToModel(at),
                                       Vector3.Normalize(Vector3.TransformNormal(direction, _frame))));

    // ---- corners and triangles ----

    public uint Corner(Vector3 p, Vector3 n, Vector2 uv, uint tint)
    {
        Mesh.Vertices.Add(new KitVertex(Vector3.Transform(p, _frame),
                                        Vector3.Normalize(Vector3.TransformNormal(n, _frame)), uv, tint, Material));
        return (uint)Mesh.Vertices.Count - 1;
    }

    public void Triangle(uint a, uint b, uint c)
    {
        Mesh.Indices.Add(a);
        Mesh.Indices.Add(_mirrored ? c : b);
        Mesh.Indices.Add(_mirrored ? b : c);
    }

    /// <summary>A flat polygon. U runs along its first edge.</summary>
    public void Flat(ReadOnlySpan<Vector3> p, uint? tint = null)
    {
        Vector3 normal = Vector3.Zero;
        for (int i = 1; i + 1 < p.Length; i++) normal += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
        if (normal.Length() < Sliver) return;
        normal = Vector3.Normalize(normal);
        Vector3 along = p[1] - p[0];
        for (int i = 1; along.LengthSquared() < 1e-8f && i + 1 < p.Length; i++) along = p[i + 1] - p[i];
        along = Vector3.Normalize(along);
        Vector3 across = Vector3.Cross(normal, along);
        // Corners that only slivers use are not emitted.
        Span<int> index = stackalloc int[p.Length];
        index.Fill(-1);
        for (int i = 1; i + 1 < p.Length; i++)
        {
            if (Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]).Length() <= Sliver) continue;
            foreach (int k in (ReadOnlySpan<int>)[0, i, i + 1])
                if (index[k] < 0)
                    index[k] = (int)Corner(p[k], normal, new Vector2(Vector3.Dot(p[k] - p[0], along),
                                                                     Vector3.Dot(p[k] - p[0], across)), tint ?? Colour);
            Triangle((uint)index[0], (uint)index[i], (uint)index[i + 1]);
        }
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint? tint = null) => Flat([a, b, c, d], tint);

    /// <summary>The same quad seen from both sides, each face lifted off the middle so they never fight.</summary>
    public void QuadBothFaces(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thickness, uint? tint = null)
    {
        Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a)) * (thickness / 2);
        Flat([a + n, b + n, c + n, d + n], tint);
        Flat([d - n, c - n, b - n, a - n], tint);
    }

    // ---- smooth sheets ----

    /// <summary>
    /// A smooth grid of points. The outside is where (next row) x (next column) points. Cells that have
    /// shrunk to a line are left out, so a sheet may close to a point at an end.
    /// </summary>
    /// <param name="wrap">The last column repeats the first and has to shade as one with it.</param>
    public void Sheet(int rows, int columns, Func<int, int, Vector3> at, Func<int, int, Vector2> uv,
                      Func<int, int, uint>? tint = null, bool wrap = false)
    {
        var p = new Vector3[rows * columns];
        var n = new Vector3[rows * columns];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++) p[r * columns + c] = at(r, c);

        var corners = new List<int>(rows * columns * 6);
        for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c + 1 < columns; c++)
            {
                int i00 = r * columns + c, i10 = i00 + columns, i01 = i00 + 1, i11 = i10 + 1;
                Cell(i00, i10, i11);
                Cell(i00, i11, i01);
            }

        void Cell(int a, int b, int c)
        {
            Vector3 ab = p[b] - p[a], bc = p[c] - p[b], ca = p[a] - p[c], face = Vector3.Cross(ab, -ca);
            if (face.Length() < Sliver) return;
            face = Vector3.Normalize(face);
            // Weighted by the angle at the corner, so that how a cell happens to be split does not tilt the shading.
            n[a] += face * Angle(ab, -ca);
            n[b] += face * Angle(bc, -ab);
            n[c] += face * Angle(ca, -bc);
            corners.Add(a);
            corners.Add(b);
            corners.Add(c);
        }

        static float Angle(Vector3 u, Vector3 v) =>
            MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / (u.Length() * v.Length()), -1, 1));

        if (wrap)
            for (int r = 0; r < rows; r++)
            {
                Vector3 seam = n[r * columns] + n[r * columns + columns - 1];
                n[r * columns] = n[r * columns + columns - 1] = seam;
            }

        // Corners of the cells that vanished are not emitted: they would have no normal.
        var index = new int[p.Length];
        Array.Fill(index, -1);
        foreach (int i in corners)
            if (index[i] < 0)
                index[i] = (int)Corner(p[i], n[i], uv(i / columns, i % columns),
                                       tint?.Invoke(i / columns, i % columns) ?? Colour);
        for (int i = 0; i < corners.Count; i += 3)
            Triangle((uint)index[corners[i]], (uint)index[corners[i + 1]], (uint)index[corners[i + 2]]);
    }

    /// <summary>A skin over a row of cross-sections.</summary>
    /// <param name="hard">Every side is a facet of its own, for hewn timber rather than flesh or rope.</param>
    /// <param name="power">1 is an ellipse, smaller is squarer.</param>
    public void Tube(ReadOnlySpan<Ring> rings, int sides, bool capStart = true, bool capEnd = true, bool hard = false,
                     float power = 1, float spin = 0)
    {
        Ring[] ring = rings.ToArray();
        var along = new float[ring.Length];
        float girth = 0;
        for (int i = 0; i < ring.Length; i++)
        {
            if (i > 0) along[i] = along[i - 1] + Vector3.Distance(ring[i].Centre, ring[i - 1].Centre);
            girth = MathF.Max(girth, MathF.PI * (ring[i].Side.Length() + ring[i].Up.Length()));
        }

        Vector3 Point(int r, int k)
        {
            float a = spin + MathF.Tau * (k % sides) / sides;
            float c = MathF.Cos(a), s = MathF.Sin(a);
            if (power != 1)
            {
                c = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), power);
                s = MathF.Sign(s) * MathF.Pow(MathF.Abs(s), power);
            }
            return ring[r].Centre + ring[r].Side * c - ring[r].Up * s;
        }

        Vector2 Uv(int r, int k) => new(along[r], girth * k / sides);
        uint Shade(int r, int k) => ring[r].Tint;

        if (hard)
            for (int side = 0; side < sides; side++)
            {
                int s = side;
                Sheet(ring.Length, 2, (r, k) => Point(r, s + k), (r, k) => Uv(r, s + k), Shade);
            }
        else
            Sheet(ring.Length, sides + 1, Point, Uv, Shade, wrap: true);

        var cap = new Vector3[sides];
        if (capStart)
        {
            for (int k = 0; k < sides; k++) cap[k] = Point(0, k);
            Flat(cap, ring[0].Tint);
        }
        if (capEnd)
        {
            for (int k = 0; k < sides; k++) cap[k] = Point(ring.Length - 1, sides - 1 - k);
            Flat(cap, ring[^1].Tint);
        }
    }

    /// <summary>A round pole, rope or horn through a row of points, thickness changing along it.</summary>
    public void Pole(ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radius,
                     int sides, bool caps = true, bool hard = false)
    {
        var rings = new Ring[path.Length];
        Vector3 side = default;
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 along = Vector3.Normalize(path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]);
            if (i == 0)
                side = Vector3.Normalize(Vector3.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY,
                                                       along));
            else
                side = Vector3.Normalize(side - along * Vector3.Dot(side, along));
            float r = radius[Math.Min(i, radius.Length - 1)];
            rings[i] = new Ring(path[i], side * r, Vector3.Cross(along, side) * r, Colour);
        }
        Tube(rings, sides, caps, caps, hard);
    }

    public void Pole(Vector3 a, Vector3 b, float radiusA, float radiusB,
                     int sides, bool caps = true, bool hard = false) =>
        Pole([a, b], [radiusA, radiusB], sides, caps, hard);

    /// <summary>A three-sided rope. Its ends are always tied to something, so they are left open.</summary>
    public void Line(Vector3 a, Vector3 b, float radius, float sag = 0, int pieces = 1)
    {
        if (sag == 0) pieces = 1;
        Span<Vector3> path = stackalloc Vector3[pieces + 1];
        for (int i = 0; i <= pieces; i++)
        {
            float t = i / (float)pieces;
            path[i] = Vector3.Lerp(a, b, t) - new Vector3(0, sag * 4 * t * (1 - t), 0);
        }
        Pole(path, [radius], 3, caps: false);
    }

    // ---- square timber ----

    /// <summary>A squared beam from a to b. <paramref name="up"/> is roughly which way its height goes.</summary>
    public void Beam(Vector3 a, Vector3 b, float width, float height, Vector3 up, bool capA = true, bool capB = true,
                     float taper = 1, bool bottom = true)
    {
        Vector3 along = Vector3.Normalize(b - a);
        Vector3 side = Vector3.Normalize(Vector3.Cross(up, along));
        Vector3 top = Vector3.Cross(along, side);
        Vector3 s0 = side * (width / 2), t0 = top * (height / 2);
        Vector3 s1 = s0 * taper, t1 = t0 * taper;
        Quad(b + s1 - t1, a + s0 - t0, a + s0 + t0, b + s1 + t1);
        Quad(a - s0 - t0, b - s1 - t1, b - s1 + t1, a - s0 + t0);
        Quad(a - s0 + t0, b - s1 + t1, b + s1 + t1, a + s0 + t0);
        if (bottom) Quad(a + s0 - t0, b + s1 - t1, b - s1 - t1, a - s0 - t0);
        if (capA) Quad(a - s0 - t0, a - s0 + t0, a + s0 + t0, a + s0 - t0);
        if (capB) Quad(b - s1 - t1, b + s1 - t1, b + s1 + t1, b - s1 + t1);
    }

    /// <summary>A beam that is not worth more than its three visible sides once it is far away.</summary>
    public void Rod(Vector3 a, Vector3 b, float thickness, int lod)
    {
        if (lod == 0)
            Beam(a, b, thickness, thickness, MathF.Abs(Vector3.Normalize(b - a).Y) > 0.9f
                 ? Vector3.UnitZ : Vector3.UnitY);
        else Pole(a, b, thickness * 0.75f, thickness * 0.75f, 3);
    }

    [Flags]
    public enum Sides { None = 0, Bottom = 1, Top = 2, Left = 4, Right = 8, Front = 16, Back = 32 }

    /// <summary>A box square to the axes, with the sides nobody can see left out.</summary>
    public void Box(Vector3 low, Vector3 high, Sides without = Sides.None, uint? tint = null)
    {
        float x0 = low.X, y0 = low.Y, z0 = low.Z, x1 = high.X, y1 = high.Y, z1 = high.Z;
        bool longX = x1 - x0 > z1 - z0;
        if ((without & Sides.Left) == 0)
            Quad(new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1), tint, turned: true);
        if ((without & Sides.Right) == 0)
            Quad(new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), new(x0, y0, z0), tint, turned: true);
        if ((without & Sides.Top) == 0)
            Quad(new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), tint, turned: longX);
        if ((without & Sides.Bottom) == 0)
            Quad(new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), new(x0, y0, z0), tint, turned: longX);
        if ((without & Sides.Front) == 0)
            Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), tint, turned: false);
        if ((without & Sides.Back) == 0)
            Quad(new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0), tint, turned: false);
    }

    /// <param name="turned">Start from the second corner, which lays the grain along the other pair of edges.</param>
    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint? tint, bool turned)
    {
        if (turned) Flat([b, c, d, a], tint);
        else Flat([a, b, c, d], tint);
    }

    // ---- turned shapes ----

    /// <summary>Spins a profile of (radius, height) about an upright axis, from the bottom up.</summary>
    /// <param name="inward">
    /// Show the other side of the skin instead, for the underside of a brim; the profile still runs upward.
    /// </param>
    public void Lathe(Vector3 foot, ReadOnlySpan<Vector2> profile, int sides,
                      bool capBottom = false, bool capTop = false,
                      Func<int, uint>? tint = null, bool inward = false)
    {
        var rings = new Ring[profile.Length];
        for (int i = 0; i < profile.Length; i++)
        {
            rings[i] = Ring.Level(foot.X, foot.Y + profile[i].Y, foot.Z,
                                  profile[i].X, profile[i].X, tint?.Invoke(i) ?? Colour);
            if (inward) rings[i] = rings[i] with { Up = -rings[i].Up };
        }
        Tube(rings, sides, capBottom, capTop);
    }

    // ---- things that turn up as cargo and gear ----

    /// <summary>An open tub with a thickness to its wall: a basket, or the top of a mast.</summary>
    public void Tub(Vector3 foot, float bottomRadius, float topRadius, float height, float wall, int sides, uint tint)
    {
        uint dark = Tint.Scale(tint, 0.6f);
        Colour = tint;
        Lathe(foot, [new(bottomRadius, 0), new(topRadius, height)], sides, capBottom: true);
        Lathe(foot, [new(topRadius, height), new(topRadius - wall, height)], sides);
        Colour = dark;
        Lathe(foot, [new(bottomRadius - wall, 0.05f), new(topRadius - wall, height)],
              sides, capBottom: true, inward: true);
    }

    public void Barrel(Vector3 foot, float radius, float height, int lod, uint tint)
    {
        With(KitMaterial.Planks, tint);
        uint hoop = Tint.Scale(tint, 0.45f);
        if (lod == 0)
            Lathe(foot, [new(radius * 0.82f, 0), new(radius, height * 0.33f),
                         new(radius, height * 0.67f), new(radius * 0.82f, height)],
                  8, capTop: true, tint: i => i is 0 or 3 ? hoop : tint);
        else
            Lathe(foot, [new(radius * 0.92f, 0), new(radius * 0.92f, height)], 5, capTop: true);
    }

    /// <summary>A barrel on its side, its axis along Z.</summary>
    public void Cask(Vector3 centre, float radius, float length, int lod, uint tint)
    {
        Push(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(centre - new Vector3(0,
            0, length / 2)));
        With(KitMaterial.Planks, tint);
        uint hoop = Tint.Scale(tint, 0.45f);
        if (lod == 0)
            Lathe(default, [new(radius * 0.82f, 0), new(radius, length * 0.33f),
                            new(radius, length * 0.67f), new(radius * 0.82f, length)],
                  8, true, true, i => i is 0 or 3 ? hoop : tint);
        else
            Lathe(default, [new(radius * 0.92f, 0), new(radius * 0.92f, length)], 5, true, true);
        Pop();
    }

    /// <summary>A filled sack lying along Z, slumped where it rests.</summary>
    public void Sack(Vector3 foot, float length, float width, float height, float turn, int lod, uint tint,
                     KitMaterial material = KitMaterial.Canvas)
    {
        With(material, tint);
        Push(foot, turn);
        uint dark = Tint.Scale(tint, 0.72f);
        float h = height / 2, w = width / 2, l = length / 2;
        Ring At(float z, float k, uint shade) =>
            new(new Vector3(0, h * (0.55f + 0.45f * k), z), new Vector3(w * k, 0, 0), new Vector3(0, h * k, 0), shade);
        if (lod == 0)
            Tube([At(-l, 0.45f, dark), At(-l * 0.6f, 0.98f, tint), At(l * 0.45f, 1, tint),
                  At(l * 0.85f, 0.5f, dark), At(l, 0.3f, tint)],
                 6, power: 0.8f, spin: MathF.PI / 6);
        else
            Tube([At(-l, 0.7f, dark), At(l * 0.3f, 1, tint), At(l, 0.4f, dark)], 4, power: 0.8f, spin: MathF.PI / 4);
        Pop();
    }

    public void Crate(Vector3 foot, Vector3 size, float turn, uint tint)
    {
        With(KitMaterial.Planks, tint);
        Push(foot, turn);
        Box(new(-size.X / 2, 0, -size.Z / 2), new(size.X / 2, size.Y, size.Z / 2), Sides.Bottom);
        Pop();
    }

    /// <summary>
    /// A flag or streamer flying from <paramref name="hoist"/>, both faces, rippling more towards its
    /// free end.
    /// </summary>
    public void Streamer(Vector3 hoist, Vector3 fly, float height, float ripple,
                         uint near, uint far, int pieces, float thickness)
    {
        With(KitMaterial.Cloth);
        Vector3 along = Vector3.Normalize(fly);
        Vector3 across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along));
        Vector3 At(int i, int edge)
        {
            float t = i / (float)pieces;
            float half = height / 2 * (1 - 0.8f * t);
            return hoist + fly * t + across * (MathF.Sin(t * 7.5f) * ripple * t)
                 + new Vector3(0, (edge == 0 ? half : -half) - ripple * 0.6f * t * t, 0);
        }
        Vector3 lift = across * (thickness / 2);
        uint Shade(int i, int edge) => Tint.Mix(near, far, i / (float)pieces);
        Vector2 Uv(int i, int edge) => new(fly.Length() * i / pieces, edge * height);
        Sheet(pieces + 1, 2, (i, e) => At(i, e) + lift, Uv, Shade);
        Sheet(pieces + 1, 2, (i, e) => At(i, 1 - e) - lift, Uv, Shade);
    }
}
