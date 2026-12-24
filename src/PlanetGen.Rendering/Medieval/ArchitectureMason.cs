// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>How an opening in a wall ends at the top.</summary>
    private enum Head { Flat, Round, Pointed, Circle }

    /// <summary>What closes an opening.</summary>
    private enum Fill
    {
        Glass, Door, Dark, Boards,
        /// <summary>Nothing: a passage. Cut at every level of detail, and as deep as its Depth says.</summary>
        Open
    }

    /// <summary>
    /// A hole in a wall, in the wall's own coordinates.
    /// </summary>
    /// <param name="X">Middle of the opening, metres to the right of the middle of the wall.</param>
    /// <param name="Y">Its sill, metres above the foot of the wall.</param>
    private readonly record struct Opening(float X, float Y, float W, float H, Head Head = Head.Flat, Fill Fill = Fill.Glass)
    {
        /// <summary>How far back the glass or the door leaf sits.</summary>
        public float Depth { get; init; } = 0.16f;
        /// <summary>Width of the frame or the dressed stones around it; 0 for none.</summary>
        public float Frame { get; init; } = 0.12f;
        public KitMaterial FrameMaterial { get; init; } = KitMaterial.Timber;
        public uint FrameTint { get; init; } = White;
        public uint Tint { get; init; } = White;
        /// <summary>Upright and level bars across the glass.</summary>
        public int Uprights { get; init; } = 1;
        public int Levels { get; init; } = 1;
        /// <summary>Colour of a pair of open shutters, or 0 for none.</summary>
        public uint Shutters { get; init; }
        public bool Sill { get; init; }
        /// <summary>Kept, as a flat dark patch, even on the far model.</summary>
        public bool Landmark { get; init; }

        public float Left => X - W / 2;
        public float Right => X + W / 2;
        public float Top => Y + H;

        /// <summary>Where the arch springs from the jambs.</summary>
        public float Spring => Head switch
        {
            Head.Round => Top - W / 2,
            Head.Pointed => Top - W * 0.8f,
            Head.Circle => Y + H / 2,
            _ => Top
        };

        /// <summary>The edge of the hole, counter-clockwise seen from outside, beginning at the left foot.</summary>
        public Vector2[] Outline(int steps)
        {
            var points = new List<Vector2>();
            if (Head == Head.Circle)
            {
                // A multiple of four, so that the ring touches the box around it at four points.
                int around = Math.Max(2, steps) * 4;
                for (int i = 0; i < around; i++)
                {
                    float a = -MathF.PI / 2 + MathF.Tau * i / around;
                    points.Add(new Vector2(X + W / 2 * MathF.Cos(a), Y + H / 2 + H / 2 * MathF.Sin(a)));
                }
                return points.ToArray();
            }
            points.Add(new Vector2(Left, Y));
            points.Add(new Vector2(Right, Y));
            if (Head == Head.Flat)
            {
                points.Add(new Vector2(Right, Top));
                points.Add(new Vector2(Left, Top));
                return points.ToArray();
            }
            for (int i = 0; i <= 2 * steps; i++) points.Add(Arch(i / (float)steps - 1));
            return points.ToArray();
        }

        /// <summary>The arch from its right springing (-1) over the crown (0) to its left one (+1).</summary>
        private Vector2 Arch(float t)
        {
            float rise = Top - Spring;
            float side = t <= 0 ? 1 : -1, from = 1 - MathF.Abs(t);
            if (Head == Head.Round)
                return new Vector2(X + side * W / 2 * MathF.Cos(from * MathF.PI / 2), Spring + rise * MathF.Sin(from * MathF.PI / 2));
            // Two circles, each centred so that it meets the jamb upright and passes through the crown.
            float half = W / 2, radius = (rise * rise + half * half) / (2 * half);
            float end = MathF.Asin(Math.Min(1, rise / radius)), a = from * end;
            return new Vector2(X + side * (half - radius + radius * MathF.Cos(a)), Spring + radius * MathF.Sin(a));
        }
    }

    /// <summary>
    /// The plane of one wall. x runs to the right seen from outside, from the wall's middle; y up from
    /// its foot; z out of the wall.
    /// </summary>
    private readonly struct Facade(Vector3 origin, Vector3 right)
    {
        public readonly Vector3 Origin = origin;
        public readonly Vector3 Right = right;
        public readonly Vector3 Out = Vector3.Cross(right, Vector3.UnitY);

        public Vector3 At(float x, float y, float z = 0) => Origin + Right * x + Vector3.UnitY * y + Out * z;
        public Vector3 At(Vector2 p, float z = 0) => At(p.X, p.Y, z);

        /// <summary>The four walls around a rectangle: front (+z), right (+x), back, left.</summary>
        public static Facade Around(int side, float x0, float x1, float z0, float z1, float y = 0) => side switch
        {
            0 => new(new((x0 + x1) / 2, y, z1), Vector3.UnitX),
            1 => new(new(x1, y, (z0 + z1) / 2), -Vector3.UnitZ),
            2 => new(new((x0 + x1) / 2, y, z0), -Vector3.UnitX),
            _ => new(new(x0, y, (z0 + z1) / 2), Vector3.UnitZ)
        };
    }

    [Flags]
    private enum Sides { None = 0, Front = 1, Right = 2, Back = 4, Left = 8, Top = 16, Bottom = 32, Ends = Front | Back }

    /// <summary>
    /// Everything the generators build with. It works in a local frame that can be moved (see
    /// <see cref="At"/>), lays the texture along every face in metres, and darkens the places the sky
    /// does not reach, which the renderer has no other way of knowing for thousands of small models.
    ///
    /// Bodies may run into each other: what is buried costs a few triangles and nothing else. What must
    /// never happen is two faces in the same plane looking the same way, because they flicker.
    /// </summary>
    private sealed class Mason
    {
        public readonly KitMesh Mesh;
        public readonly int Lod;
        /// <summary>For small irregularities. The plan of a building is drawn from its own generator, so
        /// that the same seed gives the same building at every level of detail.</summary>
        public readonly Rng Trim;

        private Matrix4x4 _place = Matrix4x4.Identity;
        private readonly Vector2 _shift;

        /// <summary>Whether the lowest metre is darkened by splashed mud and damp.</summary>
        public bool Damp = true;
        /// <summary>Whether what stands in the water is dark and green up to the tide mark.</summary>
        public bool Tidal;
        /// <summary>Extra shade by local position, while a wall under an eave is being drawn.</summary>
        private Func<Vector3, float>? _shade;

        public Mason(string name, int seed, int lod)
        {
            Mesh = new KitMesh { Name = name };
            Lod = Math.Clamp(lod, 0, 2);
            Trim = new Rng(seed * 31 + 7);
            // Two houses side by side should not show the same stain in the same place.
            _shift = new Vector2((float)Trim.Range(0, 8), (float)Trim.Range(0, 8));
        }

        public bool Near => Lod == 0;
        public bool Middle => Lod == 1;
        public bool Far => Lod == 2;

        /// <summary>Picks the count for this level of detail.</summary>
        public int Pick(int near, int middle, int far) => Lod == 0 ? near : Lod == 1 ? middle : far;

        // ---- Frames -------------------------------------------------------------------------------

        private readonly struct Restore(Mason mason, Matrix4x4 place) : IDisposable
        {
            public void Dispose() => mason._place = place;
        }

        /// <summary>Moves the local frame, turned about the vertical, until the result is disposed.</summary>
        public IDisposable At(float x, float y, float z, float turn = 0) =>
            Within(Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(x, y, z));

        public IDisposable Within(Matrix4x4 local)
        {
            var before = new Restore(this, _place);
            _place = local * _place;
            return before;
        }

        public void Anchor(string kind, Vector3 position, Vector3 direction) =>
            Mesh.Anchors.Add(new KitAnchor(kind, Vector3.Transform(position, _place),
                Vector3.Normalize(Vector3.TransformNormal(direction, _place))));

        // ---- Faces --------------------------------------------------------------------------------

        private uint Vertex(Vector3 position, Vector3 normal, Vector2 uv, uint tint, KitMaterial material)
        {
            float light = _shade?.Invoke(position) ?? 1;
            Vector3 p = Vector3.Transform(position, _place);
            // A raking post is drawn a little into the ground and cut off level with it here.
            if (Damp && p.Y is < 0 and > -0.2f) p.Y = 0;
            Vector3 n = Vector3.Normalize(Vector3.TransformNormal(normal, _place));
            if (material != KitMaterial.Glass)
            {
                if (n.Y < -0.3f) light *= 0.62f;
                if (Damp) light *= 0.74f + 0.26f * Smooth(p.Y / 0.9f);
                if (Tidal && p.Y < 0.7f)
                {
                    float wet = 1 - Smooth((p.Y - 0.1f) / 0.6f);
                    tint = Mix(tint, Over(tint, Rgb(0.42f, 0.50f, 0.36f)), wet);
                }
            }
            Mesh.Vertices.Add(new KitVertex(p, n, uv, Times(tint, light), material));
            return (uint)Mesh.Vertices.Count - 1;
        }

        private static (Vector3 U, Vector3 V) Axes(Vector3 normal, Vector3 grain)
        {
            Vector3 v = grain - normal * Vector3.Dot(grain, normal);
            if (v.LengthSquared() < 0.02f)
            {
                // The grain points out of the face: the end of a beam, or a floor under a wall's rule.
                v = MathF.Abs(normal.Y) > 0.7f ? -Vector3.UnitZ * MathF.Sign(normal.Y) : Vector3.UnitY;
                v -= normal * Vector3.Dot(v, normal);
            }
            v = Vector3.Normalize(v);
            return (Vector3.Cross(v, normal), v);
        }

        /// <summary>
        /// A flat convex face, counter-clockwise seen from outside.
        /// </summary>
        /// <param name="grain">What runs along the texture's v: the slope of a roof, the length of a
        /// board. Left out it is up, which is right for every wall.</param>
        public void Poly(KitMaterial material, uint tint, ReadOnlySpan<Vector3> corners, Vector3 grain = default,
                         Vector2 slide = default)
        {
            Span<Vector3> c = stackalloc Vector3[corners.Length];
            int count = 0;
            foreach (Vector3 p in corners)
                if (count == 0 || Vector3.DistanceSquared(p, c[count - 1]) > 1e-6f) c[count++] = p;
            while (count > 1 && Vector3.DistanceSquared(c[0], c[count - 1]) <= 1e-6f) count--;
            if (count < 3) return;
            c = c[..count];

            Vector3 sum = Vector3.Zero;
            for (int i = 0; i < count; i++) sum += Vector3.Cross(c[i] - c[0], c[(i + 1) % count] - c[0]);
            if (sum.LengthSquared() < 1e-9f) return;
            Vector3 normal = Vector3.Normalize(sum);
            var (u, v) = Axes(normal, grain == default ? Vector3.UnitY : grain);

            // A corner in the middle of a straight edge (where a neighbour is divided) would make a
            // triangle without area if the fan started beside it.
            int start = 0;
            float best = -1;
            for (int s = 0; s < count; s++)
            {
                float least = float.MaxValue;
                for (int i = 1; i + 1 < count; i++)
                    least = Math.Min(least, Vector3.Cross(c[(s + i) % count] - c[s], c[(s + i + 1) % count] - c[s]).Length());
                if (least > best + 1e-5f) (best, start) = (least, s);
            }

            Span<uint> id = stackalloc uint[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = c[(start + i) % count];
                id[i] = Vertex(p, normal, new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) + _shift + slide, tint, material);
            }
            for (int i = 1; i + 1 < count; i++)
            {
                if (Vector3.Cross(c[(start + i) % count] - c[start], c[(start + i + 1) % count] - c[start]).Length() < 2e-5f) continue;
                Mesh.Indices.Add(id[0]);
                Mesh.Indices.Add(id[i]);
                Mesh.Indices.Add(id[i + 1]);
            }
        }

        public void Quad(KitMaterial material, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 grain = default,
                         Vector2 slide = default) =>
            Poly(material, tint, [a, b, c, d], grain, slide);

        /// <summary>A face that can be seen from both sides, for cloth.</summary>
        public void Both(KitMaterial material, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 grain = default)
        {
            Quad(material, tint, a, b, c, d, grain);
            Quad(material, tint, d, c, b, a, grain);
        }

        /// <summary>An upright block between two corners.</summary>
        public void Box(KitMaterial material, uint tint, Vector3 min, Vector3 max, Sides skip = Sides.Bottom, Vector3 grain = default)
        {
            Vector3 a = min, b = max;
            if (!skip.HasFlag(Sides.Front))
                Quad(material, tint, new(a.X, a.Y, b.Z), new(b.X, a.Y, b.Z), new(b.X, b.Y, b.Z), new(a.X, b.Y, b.Z), grain);
            if (!skip.HasFlag(Sides.Right))
                Quad(material, tint, new(b.X, a.Y, b.Z), new(b.X, a.Y, a.Z), new(b.X, b.Y, a.Z), new(b.X, b.Y, b.Z), grain);
            if (!skip.HasFlag(Sides.Back))
                Quad(material, tint, new(b.X, a.Y, a.Z), new(a.X, a.Y, a.Z), new(a.X, b.Y, a.Z), new(b.X, b.Y, a.Z), grain);
            if (!skip.HasFlag(Sides.Left))
                Quad(material, tint, new(a.X, a.Y, a.Z), new(a.X, a.Y, b.Z), new(a.X, b.Y, b.Z), new(a.X, b.Y, a.Z), grain);
            if (!skip.HasFlag(Sides.Top))
                Quad(material, tint, new(a.X, b.Y, b.Z), new(b.X, b.Y, b.Z), new(b.X, b.Y, a.Z), new(a.X, b.Y, a.Z), grain);
            if (!skip.HasFlag(Sides.Bottom))
                Quad(material, tint, new(a.X, a.Y, a.Z), new(b.X, a.Y, a.Z), new(b.X, a.Y, b.Z), new(a.X, a.Y, b.Z), grain);
        }

        /// <summary>A block given by the middle of its foot.</summary>
        public void Block(KitMaterial material, uint tint, float x, float y, float z, float w, float h, float d,
                          Sides skip = Sides.Bottom, Vector3 grain = default) =>
            Box(material, tint, new(x - w / 2, y, z - d / 2), new(x + w / 2, y + h, z + d / 2), skip, grain);

        /// <summary>A block whose top is smaller than its foot: a battered plinth, a pier cap, a pyramid.</summary>
        public void Taper(KitMaterial material, uint tint, float x, float y, float z, float w0, float d0, float w1, float d1,
                          float h, bool top = true, bool bottom = false)
        {
            Vector3 P(float sx, float sz, bool up) =>
                new(x + sx * (up ? w1 : w0) / 2, y + (up ? h : 0), z + sz * (up ? d1 : d0) / 2);
            Quad(material, tint, P(-1, 1, false), P(1, 1, false), P(1, 1, true), P(-1, 1, true));
            Quad(material, tint, P(1, 1, false), P(1, -1, false), P(1, -1, true), P(1, 1, true));
            Quad(material, tint, P(1, -1, false), P(-1, -1, false), P(-1, -1, true), P(1, -1, true));
            Quad(material, tint, P(-1, -1, false), P(-1, 1, false), P(-1, 1, true), P(-1, -1, true));
            if (top && w1 > 0.01f && d1 > 0.01f)
                Quad(material, tint, P(-1, 1, true), P(1, 1, true), P(1, -1, true), P(-1, -1, true));
            if (bottom)
                Quad(material, tint, P(-1, -1, false), P(1, -1, false), P(1, 1, false), P(-1, 1, false));
        }

        /// <summary>
        /// A beam between two points, its grain along it.
        /// </summary>
        /// <param name="width">Across, level.</param>
        /// <param name="height">The other way.</param>
        public void Beam(KitMaterial material, uint tint, Vector3 from, Vector3 to, float width, float height, bool ends = true,
                         Vector3 up = default)
        {
            Vector3 along = to - from;
            float length = along.Length();
            if (length < 1e-3f) return;
            along /= length;
            if (up == default) up = MathF.Abs(along.Y) > 0.95f ? Vector3.UnitZ : Vector3.UnitY;
            Vector3 side = Vector3.Normalize(Vector3.Cross(along, up)) * (width / 2);
            Vector3 rise = Vector3.Normalize(Vector3.Cross(side, along)) * (height / 2);
            // Each beam is cut from its own tree.
            var slide = new Vector2((float)Trim.Range(0, 3), (float)Trim.Range(0, 3));
            Vector3 P(Vector3 end, int s, int r) => end + side * s + rise * r;
            Quad(material, tint, P(from, 1, -1), P(to, 1, -1), P(to, 1, 1), P(from, 1, 1), along, slide);
            Quad(material, tint, P(to, -1, -1), P(from, -1, -1), P(from, -1, 1), P(to, -1, 1), along, slide);
            Quad(material, tint, P(from, 1, 1), P(to, 1, 1), P(to, -1, 1), P(from, -1, 1), along, slide);
            Quad(material, tint, P(to, 1, -1), P(from, 1, -1), P(from, -1, -1), P(to, -1, -1), along, slide);
            if (!ends) return;
            Quad(material, tint, P(from, -1, -1), P(from, 1, -1), P(from, 1, 1), P(from, -1, 1), default, slide);
            Quad(material, tint, P(to, 1, -1), P(to, -1, -1), P(to, -1, 1), P(to, 1, 1), default, slide);
        }

        /// <summary>
        /// A timber let into the face of a wall, from one point of it to another. Only what shows is
        /// drawn, and from farther off only its face.
        /// </summary>
        /// <param name="proud">How far it stands out of the wall. Timbers that cross need different ones.</param>
        public void Bar(in Facade f, uint tint, float x0, float y0, float x1, float y1, float width, float proud,
                        bool ends = false, KitMaterial material = KitMaterial.Timber, bool flat = false)
        {
            if (Far) return;
            var from = new Vector2(x0, y0);
            Vector2 along = new Vector2(x1, y1) - from;
            float length = along.Length();
            if (length < 0.02f) return;
            along /= length;
            Vector2 side = new Vector2(-along.Y, along.X) * (width / 2);
            Vector2 to = from + along * length;
            Vector2 a = from - side, b = to - side, c = to + side, d = from + side;
            Vector3 grain = f.Right * along.X + Vector3.UnitY * along.Y;
            var slide = new Vector2((float)Trim.Range(0, 3), (float)Trim.Range(0, 3));
            if (Middle || flat) proud *= Middle ? 0.6f : 0.5f;
            Quad(material, tint, f.At(a, proud), f.At(b, proud), f.At(c, proud), f.At(d, proud), grain, slide);
            if (!Near || flat) return;
            Quad(material, tint, f.At(a), f.At(b), f.At(b, proud), f.At(a, proud), grain, slide);
            Quad(material, tint, f.At(c), f.At(d), f.At(d, proud), f.At(c, proud), grain, slide);
            if (!ends) return;
            Quad(material, tint, f.At(d), f.At(a), f.At(a, proud), f.At(d, proud), default, slide);
            Quad(material, tint, f.At(b), f.At(c), f.At(c, proud), f.At(b, proud), default, slide);
        }

        /// <summary>
        /// A curved surface through a grid of points, lit smoothly. The first index runs along u, the
        /// second along v, and u x v points outwards.
        /// </summary>
        public void Sheet(KitMaterial material, uint tint, Vector3[,] p, bool smooth = true, bool closed = false)
        {
            int nu = p.GetLength(0), nv = p.GetLength(1);
            Vector2 slide = _shift;
            var uv = new Vector2[nu, nv];
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                    uv[i, j] = slide + new Vector2(
                        i == 0 ? 0 : uv[i - 1, j].X - slide.X + Vector3.Distance(p[i, 0], p[i - 1, 0]),
                        j == 0 ? 0 : uv[i, j - 1].Y - slide.Y + Vector3.Distance(p[i, j], p[i, j - 1]));

            Vector3 Cell(int i, int j)
            {
                Vector3 n = Vector3.Cross(p[i + 1, j + 1] - p[i, j], p[i, j + 1] - p[i + 1, j]);
                return n.LengthSquared() < 1e-12f ? Vector3.Zero : Vector3.Normalize(n);
            }

            if (smooth)
            {
                var id = new uint[nu, nv];
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        Vector3 n = Vector3.Zero;
                        for (int di = -1; di <= 0; di++)
                            for (int dj = -1; dj <= 0; dj++)
                            {
                                int ci = i + di, cj = j + dj;
                                if (closed) ci = (ci + nu - 1) % (nu - 1);
                                if (ci >= 0 && ci < nu - 1 && cj >= 0 && cj < nv - 1) n += Cell(ci, cj);
                            }
                        id[i, j] = Vertex(p[i, j], n, uv[i, j], tint, material);
                    }
                for (int i = 0; i + 1 < nu; i++)
                    for (int j = 0; j + 1 < nv; j++)
                    {
                        Triangle(p[i, j], p[i + 1, j], p[i + 1, j + 1], id[i, j], id[i + 1, j], id[i + 1, j + 1]);
                        Triangle(p[i, j], p[i + 1, j + 1], p[i, j + 1], id[i, j], id[i + 1, j + 1], id[i, j + 1]);
                    }
                return;
            }

            for (int i = 0; i + 1 < nu; i++)
                for (int j = 0; j + 1 < nv; j++)
                {
                    Vector3 n = Cell(i, j);
                    if (n == Vector3.Zero) continue;
                    uint a = Vertex(p[i, j], n, uv[i, j], tint, material), b = Vertex(p[i + 1, j], n, uv[i + 1, j], tint, material);
                    uint c = Vertex(p[i + 1, j + 1], n, uv[i + 1, j + 1], tint, material), d = Vertex(p[i, j + 1], n, uv[i, j + 1], tint, material);
                    Triangle(p[i, j], p[i + 1, j], p[i + 1, j + 1], a, b, c);
                    Triangle(p[i, j], p[i + 1, j + 1], p[i, j + 1], a, c, d);
                }
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c, uint ia, uint ib, uint ic)
        {
            // Where a grid runs together to a point, half of its triangles vanish.
            if (Vector3.Cross(b - a, c - a).Length() < 2e-5f) return;
            Mesh.Indices.Add(ia);
            Mesh.Indices.Add(ib);
            Mesh.Indices.Add(ic);
        }

        /// <summary>
        /// A body turned about the vertical through (x, z): towers, spires, columns, wells.
        /// </summary>
        /// <param name="profile">Radius and height, from the bottom up on the outside. Each step is its
        /// own surface with a sharp edge between, and running down again makes an inside.</param>
        /// <param name="round">Lit as round; otherwise the sides are flat, as an octagon wants.</param>
        /// <param name="phase">Turns the polygon, in parts of one side.</param>
        public void Lathe(KitMaterial material, uint tint, float x, float z, int sides, ReadOnlySpan<Vector2> profile,
                          bool round = true, float phase = 0)
        {
            float along = 0;
            for (int k = 0; k + 1 < profile.Length; k++)
            {
                Vector2 a = profile[k], b = profile[k + 1];
                // A profile that starts or ends next to the axis is closed there.
                if (k == 0 && a.X < 0.12f && b.X > 2.5f * a.X) a.X = 0;
                if (k + 2 == profile.Length && b.X < 0.12f && a.X > 2.5f * b.X) b.X = 0;
                // On anything near to level the texture lies flat instead of running round.
                bool level = MathF.Abs(b.Y - a.Y) < 0.6f * MathF.Abs(b.X - a.X);
                float length = Vector2.Distance(a, b);
                if (length < 1e-4f) continue;
                // Outwards seen in the section: to the right of the direction of travel.
                Vector2 slope = new Vector2(b.Y - a.Y, a.X - b.X) / length;
                float reach = Math.Max(a.X, b.X);
                uint firstId = 0;
                for (int i = 0; i <= sides; i++)
                {
                    float t = MathF.Tau * (i + phase) / sides;
                    // Counter-clockwise seen from above is towards the right seen from outside.
                    Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                    Vector3 p0 = new Vector3(x, a.Y, z) + way * a.X, p1 = new Vector3(x, b.Y, z) + way * b.X;
                    float u = MathF.Tau * i / sides * reach;
                    if (round)
                    {
                        Vector3 n = way * slope.X + Vector3.UnitY * slope.Y;
                        Vector2 Lay(Vector3 p) => new(p.X, slope.Y > 0 ? -p.Z : p.Z);
                        uint low = Vertex(p0, n, (level ? Lay(p0) : new Vector2(u, along)) + _shift, tint, material);
                        Vertex(p1, n, (level ? Lay(p1) : new Vector2(u, along + length)) + _shift, tint, material);
                        if (i == 0) firstId = low;
                    }
                    if (i == sides) break;
                    float t1 = MathF.Tau * (i + 1 + phase) / sides;
                    Vector3 way1 = new(MathF.Sin(t1), 0, MathF.Cos(t1));
                    Vector3 q0 = new Vector3(x, a.Y, z) + way1 * a.X, q1 = new Vector3(x, b.Y, z) + way1 * b.X;
                    if (round)
                    {
                        uint id = firstId + (uint)(2 * i);
                        Triangle(p0, q0, q1, id, id + 2, id + 3);
                        Triangle(p0, q1, p1, id, id + 3, id + 1);
                    }
                    else
                    {
                        Vector3 up = (p1 + q1) - (p0 + q0);
                        Poly(material, tint, [p0, q0, q1, p1], up);
                    }
                }
                along += length;
            }
        }

        // ---- Walls --------------------------------------------------------------------------------

        /// <summary>
        /// A wall with real holes in it. The wall is cut along the edges of every opening, so that all
        /// its faces share whole edges and no pinholes open between them.
        /// </summary>
        /// <param name="outline">The wall's shape, convex and counter-clockwise seen from outside.</param>
        /// <param name="eave">Whether a roof or an upper floor hangs over the top of it.</param>
        public void Wall(in Facade f, ReadOnlySpan<Vector2> outline, IReadOnlyList<Opening> openings, KitMaterial material, uint tint,
                         bool eave = true)
        {
            Vector2[] shape = outline.ToArray();
            Facade g = f;
            float top = shape.Max(p => p.Y), shade = Near ? 0.70f : 0.86f;
            if (eave) _shade = p => p.Y - g.Origin.Y > top - 0.05f ? shade : 1;

            var shown = new List<Opening>();
            shown.AddRange(openings.Where(o => Near || o.Fill == Fill.Open));

            var xs = new List<float> { shape.Min(p => p.X), shape.Max(p => p.X) };
            var ys = new List<float> { shape.Min(p => p.Y), top };
            foreach (Vector2 p in shape) { xs.Add(p.X); ys.Add(p.Y); }
            foreach (Opening o in shown)
            {
                xs.Add(o.Left); xs.Add(o.Right);
                ys.Add(o.Y); ys.Add(o.Top);
                if (o.Head != Head.Flat) { xs.Add(o.X); ys.Add(o.Spring); }
            }
            Tidy(xs); Tidy(ys);

            if (shown.Count == 0)
            {
                var corners = new Vector3[shape.Length];
                for (int i = 0; i < corners.Length; i++) corners[i] = f.At(shape[i]);
                Poly(material, tint, corners);
            }
            else
            {
                for (int i = 0; i + 1 < xs.Count; i++)
                    for (int j = 0; j + 1 < ys.Count; j++)
                    {
                        var middle = new Vector2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2);
                        bool open = false;
                        foreach (Opening o in shown)
                            open |= middle.X > o.Left && middle.X < o.Right && middle.Y > o.Y && middle.Y < o.Top;
                        if (open) continue;
                        List<Vector2> cell = Clip([new(xs[i], ys[j]), new(xs[i + 1], ys[j]), new(xs[i + 1], ys[j + 1]), new(xs[i], ys[j + 1])], shape);
                        if (cell.Count < 3) continue;
                        var corners = new Vector3[cell.Count];
                        for (int k = 0; k < corners.Length; k++) corners[k] = f.At(cell[k]);
                        Poly(material, tint, corners);
                    }
                foreach (Opening o in shown) Spandrels(f, o, material, tint);
            }
            _shade = null;
            foreach (Opening o in openings) Fit(f, o, material, tint);
        }

        /// <summary>A rectangular wall, from its foot to its top.</summary>
        public void Wall(in Facade f, float width, float height, IReadOnlyList<Opening> openings, KitMaterial material, uint tint,
                         bool eave = true) =>
            Wall(f, [new(-width / 2, 0), new(width / 2, 0), new(width / 2, height), new(-width / 2, height)], openings, material, tint, eave);

        /// <summary>A wall that ends in a gable.</summary>
        public void Gable(in Facade f, float width, float height, float rise, IReadOnlyList<Opening> openings, KitMaterial material, uint tint)
            => Wall(f, [new(-width / 2, 0), new(width / 2, 0), new(width / 2, height), new(0, height + rise), new(-width / 2, height)],
                    openings, material, tint, false);

        /// <summary>Pieces in half an arch: a gate needs more of them than a slit.</summary>
        private int ArchSteps(Opening o) => Far ? 2 : Middle ? o.W < 1 ? 2 : 3 : o.W < 1.05f ? 3 : o.W > 2.6f ? 6 : 4;

        /// <summary>What is left between an arch and the box around it.</summary>
        private void Spandrels(in Facade f, Opening o, KitMaterial material, uint tint)
        {
            if (o.Head == Head.Flat) return;
            Vector2[] edge = o.Outline(ArchSteps(o));
            void Corner(in Facade g, Vector2 corner, int from, int to)
            {
                for (int i = from; i < to; i++)
                {
                    Vector2 a = edge[i % edge.Length], b = edge[(i + 1) % edge.Length];
                    Poly(material, tint, [g.At(corner), g.At(b), g.At(a)]);
                }
            }
            if (o.Head == Head.Circle)
            {
                int quarter = edge.Length / 4;
                Corner(f, new(o.Right, o.Y), 0, quarter);
                Corner(f, new(o.Right, o.Top), quarter, 2 * quarter);
                Corner(f, new(o.Left, o.Top), 2 * quarter, 3 * quarter);
                Corner(f, new(o.Left, o.Y), 3 * quarter, 4 * quarter);
                return;
            }
            int half = ArchSteps(o);
            Corner(f, new(o.Right, o.Top), 2, 2 + half);
            Corner(f, new(o.Left, o.Top), 2 + half, 2 + 2 * half);
        }

        /// <summary>Glass, door leaf, frame, sill and shutters of one opening.</summary>
        private void Fit(in Facade f, Opening o, KitMaterial wall, uint wallTint)
        {
            float middle = o.Y + o.H / 2;
            if (o.Fill == Fill.Glass) Anchor("window", f.At(o.X, middle, 0.02f), f.Out);
            if (o.Fill == Fill.Door) Anchor("door", f.At(o.X, o.Y, 0.02f), f.Out);

            KitMaterial leaf = o.Fill switch { Fill.Glass => KitMaterial.Glass, Fill.Dark => KitMaterial.Iron, _ => KitMaterial.Planks };
            uint leafTint = o.Fill == Fill.Dark ? Rgb(0.22f, 0.20f, 0.19f) : o.Tint;
            if (!Near && o.Fill != Fill.Open)
            {
                // No hole: a flat patch standing just clear of the wall, dark enough to pass for one.
                if (Far && !o.Landmark) return;
                Vector2[] flat = o.Outline(Middle ? 2 : 1);
                var patch = new Vector3[flat.Length];
                for (int i = 0; i < flat.Length; i++) patch[i] = f.At(flat[i], 0.035f);
                Poly(leaf, Times(leafTint, 0.85f), patch);
                if (Middle && o.Shutters != 0 && o.Head == Head.Flat)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float x = o.X + s * (o.W * 0.75f);
                        Quad(KitMaterial.Planks, o.Shutters, f.At(x - o.W / 4, o.Y, 0.04f), f.At(x + o.W / 4, o.Y, 0.04f),
                             f.At(x + o.W / 4, o.Top, 0.04f), f.At(x - o.W / 4, o.Top, 0.04f));
                    }
                return;
            }

            Vector2[] edge = o.Outline(ArchSteps(o));
            int n = edge.Length;
            KitMaterial around = o.Frame > 0 ? o.FrameMaterial : wall;
            uint aroundTint = o.Frame > 0 ? o.FrameTint : wallTint;
            float proud = o.Frame > 0 ? 0.045f : 0;
            // Doors and passages have the ground for a sill.
            bool threshold = o.Head != Head.Circle && o.Fill != Fill.Glass && f.Origin.Y + o.Y < 0.04f;

            // The reveal: from the front of the frame back to the glass.
            for (int i = 0; i < n; i++)
            {
                Vector2 a = edge[i], b = edge[(i + 1) % n];
                if (threshold && i == 0) continue;
                Vector3 grain = f.Right * (b - a).X + Vector3.UnitY * (b - a).Y;
                Quad(around, Times(aroundTint, 0.8f), f.At(a, proud), f.At(b, proud), f.At(b, -o.Depth), f.At(a, -o.Depth),
                     around == KitMaterial.Timber ? grain : default);
            }
            if (o.Fill != Fill.Open)
            {
                // The leaf, darker because it stands in the shade of the wall.
                var pane = new Vector3[n];
                for (int i = 0; i < n; i++) pane[i] = f.At(edge[i], -o.Depth);
                Poly(leaf, o.Fill == Fill.Glass ? leafTint : Times(leafTint, 0.85f), pane);
            }

            if (o.Frame > 0)
            {
                Vector2[] outer = Grow(edge, o.Frame);
                // Around a window the frame slopes back to the wall; a door gets the full thickness.
                bool full = o.Fill is Fill.Door or Fill.Open;
                float rim = full ? proud : 0.002f;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (threshold && i == 0) continue;
                    Vector2 a = edge[i], b = edge[j], oa = outer[i], ob = outer[j];
                    if (threshold)
                    {
                        // A door frame stands on the threshold, it does not reach below it.
                        oa.Y = Math.Max(oa.Y, o.Y);
                        ob.Y = Math.Max(ob.Y, o.Y);
                    }
                    Vector3 grain = f.Right * (b - a).X + Vector3.UnitY * (b - a).Y;
                    if (around != KitMaterial.Timber) grain = default;
                    Quad(around, aroundTint, f.At(oa, rim), f.At(ob, rim), f.At(b, proud), f.At(a, proud), grain);
                    if (full) Quad(around, aroundTint, f.At(oa), f.At(ob), f.At(ob, proud), f.At(oa, proud), grain);
                }
            }

            if (o.Fill == Fill.Glass)
            {
                float spring = Math.Min(o.Spring, o.Top), back = -o.Depth, front = back + (o.W * o.H > 3 ? 0.09f : 0.03f);
                for (int i = 1; i <= o.Uprights; i++)
                {
                    float x = o.Left + o.W * i / (o.Uprights + 1);
                    float headroom = o.Head is Head.Flat ? o.Top : o.Uprights % 2 == 1 && i == (o.Uprights + 1) / 2 ? o.Top - 0.03f : spring + (o.Top - spring) * 0.45f;
                    Rib(f, around, aroundTint, x - 0.03f, x + 0.03f, o.Y, headroom, back, front);
                }
                for (int i = 1; i <= o.Levels; i++)
                {
                    float y = o.Head is Head.Flat ? o.Y + o.H * (i + 0.25f) / (o.Levels + 1.25f) : o.Y + (spring - o.Y) * i / o.Levels;
                    if (o.Head == Head.Circle) y = o.Y + o.H * i / (o.Levels + 1);
                    float reach = o.Head == Head.Circle ? o.W / 2 * MathF.Sqrt(Math.Max(0, 1 - MathF.Pow((y - middle) / (o.H / 2), 2))) : o.W / 2;
                    Rib(f, around, aroundTint, o.X - reach, o.X + reach, y - 0.028f, y + 0.028f, back, front - 0.008f, true);
                }
            }
            if (o.Fill == Fill.Door)
            {
                // Two strap hinges and a ring.
                uint iron = Rgb(0.75f, 0.72f, 0.70f);
                float spring = Math.Min(o.Spring, o.Top);
                foreach (float t in (ReadOnlySpan<float>)[0.18f, 0.80f])
                {
                    float y = o.Y + (spring - o.Y) * t;
                    Rib(f, KitMaterial.Iron, iron, o.Left, o.Left + o.W * 0.72f, y - 0.035f, y + 0.035f, -o.Depth, -o.Depth + 0.018f, true);
                }
                Rib(f, KitMaterial.Iron, iron, o.Right - 0.2f, o.Right - 0.12f, o.Y + 0.95f, o.Y + 1.1f, -o.Depth, -o.Depth + 0.04f, true);
            }

            if (o.Sill)
            {
                float half = o.W / 2 + o.Frame + 0.05f;
                Slab(f, around, aroundTint, o.X - half, o.X + half, o.Y - o.Frame - 0.07f, o.Y - o.Frame + 0.02f, 0.12f);
            }
            if (o.Shutters != 0 && o.Head == Head.Flat)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float inner = o.X + s * (o.W / 2 + 0.03f), outer = o.X + s * (o.W + 0.02f);
                    Slab(f, KitMaterial.Planks, o.Shutters, Math.Min(inner, outer), Math.Max(inner, outer), o.Y - 0.02f, o.Top + 0.02f, 0.1f);
                }
        }

        /// <summary>A bar across an opening: its face, and if it is thick the two sides that catch the light.</summary>
        private void Rib(in Facade f, KitMaterial material, uint tint, float x0, float x1, float y0, float y1, float back, float front, bool level = false)
        {
            Vector3 grain = level ? f.Right : Vector3.UnitY;
            Quad(material, tint, f.At(x0, y0, front), f.At(x1, y0, front), f.At(x1, y1, front), f.At(x0, y1, front), grain);
            if (front - back < 0.05f) return;
            if (level)
            {
                Quad(material, tint, f.At(x0, y1, front), f.At(x1, y1, front), f.At(x1, y1, back), f.At(x0, y1, back), grain);
                Quad(material, tint, f.At(x0, y0, back), f.At(x1, y0, back), f.At(x1, y0, front), f.At(x0, y0, front), grain);
                return;
            }
            Quad(material, tint, f.At(x1, y0, front), f.At(x1, y0, back), f.At(x1, y1, back), f.At(x1, y1, front), grain);
            Quad(material, tint, f.At(x0, y0, back), f.At(x0, y0, front), f.At(x0, y1, front), f.At(x0, y1, back), grain);
        }

        /// <summary>A block hung on a wall, without the side nobody can see.</summary>
        public void Slab(in Facade f, KitMaterial material, uint tint, float x0, float x1, float y0, float y1, float proud, Vector3 grain = default,
                         float from = 0)
        {
            if (material == KitMaterial.Timber && grain == default && x1 - x0 > y1 - y0) grain = f.Right;
            Quad(material, tint, f.At(x0, y0, proud), f.At(x1, y0, proud), f.At(x1, y1, proud), f.At(x0, y1, proud), grain);
            Quad(material, tint, f.At(x1, y0, proud), f.At(x1, y0, from), f.At(x1, y1, from), f.At(x1, y1, proud), grain);
            Quad(material, tint, f.At(x0, y0, from), f.At(x0, y0, proud), f.At(x0, y1, proud), f.At(x0, y1, from), grain);
            Quad(material, tint, f.At(x0, y1, proud), f.At(x1, y1, proud), f.At(x1, y1, from), f.At(x0, y1, from), grain);
            Quad(material, tint, f.At(x0, y0, from), f.At(x1, y0, from), f.At(x1, y0, proud), f.At(x0, y0, proud), grain);
        }

        private static void Tidy(List<float> cuts)
        {
            cuts.Sort();
            for (int i = cuts.Count - 1; i > 0; i--)
                if (cuts[i] - cuts[i - 1] < 1e-3f) cuts.RemoveAt(i);
        }

        /// <summary>The part of a polygon inside a convex one.</summary>
        private static List<Vector2> Clip(List<Vector2> cell, Vector2[] shape)
        {
            for (int k = 0; k < shape.Length && cell.Count > 0; k++)
            {
                Vector2 a = shape[k], edge = shape[(k + 1) % shape.Length] - a;
                float length = edge.Length();
                if (length < 1e-5f) continue;
                float Inside(Vector2 p) => (edge.X * (p.Y - a.Y) - edge.Y * (p.X - a.X)) / length;
                var kept = new List<Vector2>();
                for (int i = 0; i < cell.Count; i++)
                {
                    Vector2 p = cell[i], q = cell[(i + 1) % cell.Count];
                    float dp = Inside(p), dq = Inside(q);
                    if (dp >= -1e-4f) kept.Add(p);
                    if ((dp > 1e-4f && dq < -1e-4f) || (dp < -1e-4f && dq > 1e-4f)) kept.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
                }
                cell = kept;
            }
            return cell;
        }

        /// <summary>A closed outline pushed outwards by a distance, corners mitred.</summary>
        private static Vector2[] Grow(Vector2[] edge, float by)
        {
            int n = edge.Length;
            var grown = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 before = Vector2.Normalize(edge[i] - edge[(i + n - 1) % n]), after = Vector2.Normalize(edge[(i + 1) % n] - edge[i]);
                var n0 = new Vector2(before.Y, -before.X);
                var n1 = new Vector2(after.Y, -after.X);
                Vector2 m = n0 + n1;
                grown[i] = edge[i] + m * (2 * by / Math.Max(0.35f, m.LengthSquared()));
            }
            return grown;
        }

        // ---- Roofs --------------------------------------------------------------------------------

        /// <summary>
        /// A ridged roof, a closed shell: tiles above, boards below. The ridge runs along local z.
        /// The boards pass through the top of the side walls, so the walls carry it without a gap.
        /// </summary>
        public void Roof(in RoofPlan r)
        {
            float half = r.Span / 2, slope = r.Rise / half;
            float lift = r.Thick * MathF.Sqrt(1 + slope * slope);
            float z0 = r.Back, z1 = r.Front;

            if (Far)
            {
                // A solid wedge. Its foot is a lid across the whole house, so nothing shows through
                // under the eaves however low the eye is.
                float reach = half + r.Eave, foot = Math.Min(r.WallTop - r.Eave * slope + lift, r.WallTop - 0.02f), peak = r.WallTop + r.Rise + lift - r.Sag * 0.6f;
                float a = z0 - Math.Max(0.02f, r.VergeBack), b = z1 + Math.Max(0.02f, r.VergeFront);
                Quad(r.Material, r.Tint, new(reach, foot, b), new(reach, foot, a), new(0, peak, a), new(0, peak, b), new(-1, slope, 0));
                Quad(r.Material, r.Tint, new(-reach, foot, a), new(-reach, foot, b), new(0, peak, b), new(0, peak, a), new(1, slope, 0));
                Poly(r.GableMaterial, r.GableTint, [new(-reach, foot, b), new(reach, foot, b), new(0, peak, b)]);
                Poly(r.GableMaterial, r.GableTint, [new(reach, foot, a), new(-reach, foot, a), new(0, peak, a)]);
                Quad(KitMaterial.Planks, r.UnderTint, new(-reach, foot, a), new(reach, foot, a), new(reach, foot, b), new(-reach, foot, b));
                return;
            }

            int along = r.Sag != 0 || r.Bow != 0 ? Pick(r.Along, 2, 1) : 1, up = Near ? r.Up : 1;
            float from = z0 - r.VergeBack, to = z1 + r.VergeFront;
            RoofPlan plan = r;
            // Eaves tipped up would leave a slit over the wall, so the whole roof sits that much lower.
            bool flush = r.Eave < 0.05f;
            float tip = flush ? 0 : r.Kick, seat = flush ? 0.03f : 0.01f + 0.85f * r.Kick;
            var wobble = new float[along + 1];
            if (Near && r.Sag != 0)
                for (int i = 1; i < along; i++) wobble[i] = (float)Trim.Range(-0.02, 0.02);

            // Column i counts along the ridge from the back, row j up the slope; `cover` is the outside.
            Vector3 Point(int side, int i, int j, bool cover)
            {
                float t = i / (float)along, s = j / (float)up;
                float z = from + (to - from) * t, m = 2 * t - 1, middle = 1 - m * m;
                float wide = half * (1 + plan.Bow * middle);
                float edge = wide + plan.Eave - (cover ? 0 : plan.Undercut);
                float x = edge * (1 - s);
                float y = plan.WallTop + plan.Rise * (1 - x / wide);
                y += tip * MathF.Pow(Math.Max(0, x / edge - 0.55f) / 0.45f, 2) - seat;
                y -= (plan.Sag * middle + wobble[i]) * (0.25f + 0.75f * s);
                if (cover) y += lift;
                return new Vector3(side * x, y, z);
            }

            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                var above = new Vector3[along + 1, up + 1];
                var below = new Vector3[along + 1, up + 1];
                for (int i = 0; i <= along; i++)
                    for (int j = 0; j <= up; j++)
                    {
                        // u has to run to the right seen from outside, which is backwards on the +x side.
                        above[i, j] = Point(side, side > 0 ? along - i : i, j, true);
                        below[i, j] = Point(side, side > 0 ? i : along - i, j, false);
                    }
                Sheet(r.Material, r.Tint, above);
                Sheet(KitMaterial.Planks, r.UnderTint, below);

                KitMaterial edge = r.Material == KitMaterial.Thatch ? KitMaterial.Thatch : KitMaterial.Timber;
                uint edgeTint = r.Material == KitMaterial.Thatch ? Times(r.Tint, 0.72f) : r.EdgeTint;
                for (int i = 0; i < along; i++)
                {
                    Vector3 a = above[i, 0], b = above[i + 1, 0];
                    Vector3 c = Point(side, side > 0 ? along - i - 1 : i + 1, 0, false), d = Point(side, side > 0 ? along - i : i, 0, false);
                    Quad(edge, edgeTint, d, c, b, a, edge == KitMaterial.Timber ? b - a : default);
                }
                foreach (int end in (ReadOnlySpan<int>)[0, along])
                    for (int j = 0; j < up; j++)
                    {
                        Vector3 a = Point(side, end, j, false), b = Point(side, end, j, true), c = Point(side, end, j + 1, true), d = Point(side, end, j + 1, false);
                        Vector3 grain = edge == KitMaterial.Timber ? c - b : default;
                        if (end == 0 == side > 0) Quad(edge, edgeTint, d, c, b, a, grain);
                        else Quad(edge, edgeTint, a, b, c, d, grain);
                    }
            }

            if (!Near) return;
            // The ridge: a line of half-round tiles, or on thatch a thick saddle of sedge.
            bool saddle = r.Material == KitMaterial.Thatch;
            float wing = saddle ? Math.Min(0.55f, half * 0.4f) : 0.16f, raise = saddle ? 0.09f : 0.045f;
            uint capTint = saddle ? Times(r.Tint, 0.82f) : Times(r.Tint, 0.9f);
            float across = wing / MathF.Sqrt(1 + slope * slope), deep = Math.Min(raise * 1.4f, lift * 0.6f);
            for (int i = 0; i < along; i++)
            {
                Vector3 a = Point(1, i, up, true), b = Point(1, i + 1, up, true);
                // Its ends stand clear of the plane of the verge.
                if (i == 0) a.Z -= 0.03f;
                if (i == along - 1) b.Z += 0.03f;
                Vector3 crest = Vector3.UnitY * raise, down = new(across, -across * slope + raise * 0.8f, 0), left = down with { X = -across };
                Vector3 sink = new(0, -deep, 0);
                Quad(r.Material, capTint, b + down, a + down, a + crest, b + crest, crest - down);
                Quad(r.Material, capTint, a + left, b + left, b + crest, a + crest, crest - left);
                Quad(r.Material, Times(capTint, 0.7f), b + down + sink, a + down + sink, a + down, b + down);
                Quad(r.Material, Times(capTint, 0.7f), a + left + sink, b + left + sink, b + left, a + left);
                if (i == 0) Poly(r.Material, capTint, [a + down + sink, a + left + sink, a + left, a + crest, a + down]);
                if (i == along - 1) Poly(r.Material, capTint, [b + left + sink, b + down + sink, b + down, b + crest, b + left]);
            }
            // Barge boards under the verges, if there is a verge.
            if (!saddle)
                foreach (int end in (ReadOnlySpan<int>)[0, along])
                {
                    if ((end == 0 ? r.VergeBack : r.VergeFront) < 0.1f) continue;
                    foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    {
                        // The two boards cross at the ridge, one just behind the other.
                        Vector3 shift = new(0, -0.09f, (end == 0 ? 1 : -1) * (side > 0 ? 0.045f : 0.051f));
                        Beam(KitMaterial.Timber, r.EdgeTint, Point(side, end, 0, false) + shift, Point(side, end, up, false) + shift, 0.05f, 0.2f);
                    }
                }
        }

        /// <summary>
        /// A roof with four slopes, or a pyramid when the ridge has no length. Ridge along local z,
        /// over a rectangle centred on the local origin.
        /// </summary>
        public void Hip(KitMaterial material, uint tint, float spanX, float spanZ, float wallTop, float rise, float eave, float thick, float kick = 0)
        {
            float hx = spanX / 2, hz = spanZ / 2, ridge = Math.Max(0, hz - hx);
            float slope = rise / hx, foot = wallTop - eave * slope * 0.6f;
            float ex = hx + eave, ez = hz + eave, peak = wallTop + rise;
            int up = Near && kick > 0 ? 3 : 1;

            Vector3 Corner(int sx, int sz, float s)
            {
                float y = foot + thick + (peak + thick - foot - thick) * s + kick * (MathF.Pow(1 - s, 3) - (1 - s)) * 0.6f;
                return new Vector3(sx * ex * (1 - s), y, sz * (ez * (1 - s) + ridge * s));
            }
            for (int j = 0; j < up; j++)
            {
                float a = j / (float)up, b = (j + 1) / (float)up;
                Vector3 Up(int x, int z) => new(-x, slope, -z);
                Quad(material, tint, Corner(1, 1, a), Corner(1, -1, a), Corner(1, -1, b), Corner(1, 1, b), Up(1, 0));
                Quad(material, tint, Corner(-1, -1, a), Corner(-1, 1, a), Corner(-1, 1, b), Corner(-1, -1, b), Up(-1, 0));
                Quad(material, tint, Corner(-1, 1, a), Corner(1, 1, a), Corner(1, 1, b), Corner(-1, 1, b), Up(0, 1));
                Quad(material, tint, Corner(1, -1, a), Corner(-1, -1, a), Corner(-1, -1, b), Corner(1, -1, b), Up(0, -1));
            }
            Vector3 low = new(ex, foot, ez), high = new(ex, foot + thick, ez);
            KitMaterial rim = material == KitMaterial.Thatch ? KitMaterial.Thatch : KitMaterial.Timber;
            // The rim and a level lid under the eaves close it.
            for (int side = 0; side < 4; side++)
            {
                Facade f = Facade.Around(side, -low.X, low.X, -low.Z, low.Z, foot);
                float w = side % 2 == 0 ? low.X : low.Z;
                Quad(rim, Times(tint, 0.6f), f.At(-w, 0), f.At(w, 0), f.At(w, thick), f.At(-w, thick), rim == KitMaterial.Timber ? f.Right : default);
            }
            Quad(KitMaterial.Planks, Rgb(0.7f, 0.65f, 0.6f), new(-ex, foot, -ez), new(ex, foot, -ez), new(ex, foot, ez), new(-ex, foot, ez));
            if (!Near || rise < 0.5f) return;
            if (material == KitMaterial.Thatch && ridge > 0.1f)
            {
                // The saddle of sedge along the ridge, a little proud of the slopes.
                float top = peak + thick, wing = 0.4f;
                uint saddle = Times(tint, 0.82f);
                Vector3 R(int side, int end, float down) => new(side * down, top + 0.09f - down * slope, end * (ridge + 0.12f - down * 0.3f));
                Vector3 A(int end) => new(0, top + 0.09f, end * (ridge + 0.12f));
                Quad(material, saddle, R(1, 1, wing), R(1, -1, wing), A(-1), A(1), new(-1, slope, 0));
                Quad(material, saddle, R(-1, -1, wing), R(-1, 1, wing), A(1), A(-1), new(1, slope, 0));
                foreach (int end in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector3 sink = new(0, -0.2f, 0), left = R(-end, end, wing), right = R(end, end, wing);
                    Poly(material, saddle, [left + sink, right + sink, right, A(end), left]);
                    Quad(material, Times(saddle, 0.7f), R(end, end, wing) + sink, R(end, -end, wing) + sink, R(end, -end, wing), R(end, end, wing));
                }
            }
            // Hip tiles: a slim rib over each edge where two slopes meet.
            if (material != KitMaterial.Thatch && kick == 0)
            {
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        Beam(material, Times(tint, 0.85f), Corner(sx, sz, 0) + new Vector3(0, 0.01f, 0), Corner(sx, sz, 0.985f) + new Vector3(0, 0.01f, 0), 0.16f, 0.09f);
                if (ridge > 0.1f)
                    Beam(material, Times(tint, 0.85f), new(0, peak + thick, -ridge - 0.05f), new(0, peak + thick, ridge + 0.05f), 0.18f, 0.1f);
            }
        }
    }

    /// <summary>A ridged roof. Lengths in metres; the ridge runs along z from Back to Front.</summary>
    private readonly record struct RoofPlan(float Span, float Back, float Front, float WallTop, float Rise)
    {
        /// <summary>How far it reaches beyond the side walls, and beyond the gables.</summary>
        public float Eave { get; init; } = 0.35f;
        public float VergeFront { get; init; } = 0.25f;
        public float VergeBack { get; init; } = 0.25f;
        public float Thick { get; init; } = 0.12f;
        public KitMaterial Material { get; init; } = KitMaterial.RoofTile;
        public uint Tint { get; init; } = White;
        public uint EdgeTint { get; init; } = White;
        public uint UnderTint { get; init; } = Rgb(0.62f, 0.56f, 0.5f);
        /// <summary>What the gable is made of, which the far model has to draw itself.</summary>
        public KitMaterial GableMaterial { get; init; } = KitMaterial.Plaster;
        public uint GableTint { get; init; } = White;
        /// <summary>How far the ridge has sunk in the middle; negative for a hog's back.</summary>
        public float Sag { get; init; }
        /// <summary>How much wider the middle is than the ends, as a fraction.</summary>
        public float Bow { get; init; }
        /// <summary>How much the eaves turn up.</summary>
        public float Kick { get; init; }
        /// <summary>How far the lower edge of the eaves is cut back, for thatch.</summary>
        public float Undercut { get; init; }
        public int Along { get; init; } = 4;
        public int Up { get; init; } = 2;
    }

    // ---- Colour -----------------------------------------------------------------------------------

    private const uint White = 0xFFFFFFFF;

    private static uint Rgb(float r, float g, float b)
    {
        static uint Byte(float c) => (uint)(Math.Clamp(c, 0, 1) * 255 + 0.5f);
        return 0xFF000000 | Byte(b) << 16 | Byte(g) << 8 | Byte(r);
    }

    private static Vector3 Unpack(uint tint) => new Vector3(tint & 255, tint >> 8 & 255, tint >> 16 & 255) / 255;
    private static uint Pack(Vector3 c) => Rgb(c.X, c.Y, c.Z);
    private static uint Times(uint tint, float light) => light == 1 ? tint : Pack(Unpack(tint) * light);
    /// <summary>What limewash, dark timbers and small panes run together into when a framed wall is seen from far off.</summary>
    private static uint Distant(uint lime, uint oak) =>
        Pack(Unpack(lime) * 0.60f + Unpack(oak) * new Vector3(0.55f, 0.48f, 0.43f) * 0.33f + new Vector3(0.20f, 0.22f, 0.25f) * 0.07f);
    private static uint Over(uint a, uint b) => Pack(Unpack(a) * Unpack(b));
    private static uint Mix(uint a, uint b, float t) => Pack(Vector3.Lerp(Unpack(a), Unpack(b), Math.Clamp(t, 0, 1)));

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
