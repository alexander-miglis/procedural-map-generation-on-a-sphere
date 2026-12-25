#pragma warning disable CS1573

using System.Numerics;
using System.Runtime.InteropServices;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    private static partial class Ruins
    {
        /// <summary>
        /// Something carved out of one stone, or grown into one shape: a statue, a menhir, a worn head. It is
        /// put together from round lumps that run into each other like clay, the weather and the breaks are
        /// taken off it, and only then is a surface laid round it and thinned out until it fits the budget.
        /// Flat parts keep few triangles, so that the faces get most of them.
        /// </summary>
        private sealed class Clay
        {
            private enum Kind { Ball, Limb, Slab }

            private struct Lump
            {
                public Kind Kind;
                public bool Away, Mirror;
                public float Blend, R0, R1, Length;
                public Vector3 Size, At, X, Y, Z;
                public float Taper;
            }

            private readonly List<Lump> _lumps = new();
            /// <summary>Taken off, or put on, at every point: the wear of wind and rain.</summary>
            public Func<Vector3, float>? Weather;
            /// <summary>A break: what is on its far side is gone.</summary>
            public Func<Vector3, float>? Break;
            /// <summary>Until this is set back, everything is made twice, left and right of x = 0.</summary>
            public bool Mirror;

            private void Add(Lump l)
            {
                l.Mirror = Mirror;
                if (l.X == default) (l.X, l.Y, l.Z) = (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ);
                _lumps.Add(l);
            }

            private static (Vector3, Vector3, Vector3) Turned(float yaw, float pitch, float roll)
            {
                var m = Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateRotationX(pitch) * Matrix4x4.CreateRotationY(yaw);
                return (Vector3.TransformNormal(Vector3.UnitX, m), Vector3.TransformNormal(Vector3.UnitY, m), Vector3.TransformNormal(Vector3.UnitZ, m));
            }

            public Clay Ball(float x, float y, float z, float rx, float ry, float rz, float blend = 0.1f, bool away = false, float yaw = 0, float pitch = 0, float roll = 0)
            {
                var (ax, ay, az) = Turned(yaw, pitch, roll);
                Add(new Lump { Kind = Kind.Ball, At = new(x, y, z), Size = new(rx, ry, rz), Blend = blend, Away = away, X = ax, Y = ay, Z = az });
                return this;
            }

            /// <summary>A limb from one point to another, thinner or thicker at its end.</summary>
            public Clay Limb(Vector3 a, Vector3 b, float r0, float r1, float blend = 0.1f, bool away = false)
            {
                Vector3 way = b - a;
                float length = Math.Max(1e-4f, way.Length());
                Add(new Lump { Kind = Kind.Limb, At = a, Y = way / length, X = Vector3.UnitX, Z = Vector3.UnitZ, Length = length, R0 = r0, R1 = r1, Blend = blend, Away = away });
                return this;
            }

            /// <summary>A block with rounded edges, given by its middle and its half sizes.</summary>
            /// <param name="taper">How much narrower than its middle its top is, and wider its foot; as a fraction.</param>
            public Clay Slab(float x, float y, float z, float hx, float hy, float hz, float round = 0.05f, float blend = 0.05f, bool away = false,
                             float yaw = 0, float pitch = 0, float roll = 0, float taper = 0)
            {
                var (ax, ay, az) = Turned(yaw, pitch, roll);
                Add(new Lump { Kind = Kind.Slab, At = new(x, y, z), Size = new(hx, hy, hz), R0 = Math.Min(round, Math.Min(hx, Math.Min(hy, hz)) * 0.98f), Blend = blend, Away = away, X = ax, Y = ay, Z = az, Taper = taper });
                return this;
            }

            private static float Distance(in Lump l, Vector3 p)
            {
                if (l.Mirror) p.X = MathF.Abs(p.X);
                Vector3 q = p - l.At;
                switch (l.Kind)
                {
                    case Kind.Limb:
                    {
                        float t = Math.Clamp(Vector3.Dot(q, l.Y) / l.Length, 0, 1);
                        return Vector3.Distance(q, l.Y * (t * l.Length)) - (l.R0 + (l.R1 - l.R0) * t);
                    }
                    case Kind.Ball:
                    {
                        q = new(Vector3.Dot(q, l.X), Vector3.Dot(q, l.Y), Vector3.Dot(q, l.Z));
                        float k0 = (q / l.Size).Length(), k1 = (q / (l.Size * l.Size)).Length();
                        return k1 < 1e-5f ? -Math.Min(l.Size.X, Math.Min(l.Size.Y, l.Size.Z)) : k0 * (k0 - 1) / k1;
                    }
                    default:
                    {
                        q = new(Vector3.Dot(q, l.X), Vector3.Dot(q, l.Y), Vector3.Dot(q, l.Z));
                        Vector3 half = l.Size;
                        float shrink = 1;
                        if (l.Taper != 0)
                        {
                            float s = 1 - l.Taper * Math.Clamp(q.Y / l.Size.Y, -1.2f, 1.2f);
                            half.X *= s; half.Z *= s;
                            shrink = 1 / MathF.Sqrt(1 + l.Taper * l.Taper * Math.Max(l.Size.X, l.Size.Z) / l.Size.Y);
                        }
                        Vector3 d = Vector3.Abs(q) - half + new Vector3(l.R0);
                        return (Vector3.Max(d, Vector3.Zero).Length() + Math.Min(0, Math.Max(d.X, Math.Max(d.Y, d.Z))) - l.R0) * shrink;
                    }
                }
            }

            private static float Join(float d, float c, in Lump l)
            {
                float k = l.Blend;
                if (l.Away)
                {
                    c = -c;
                    if (k <= 0) return Math.Max(d, c);
                    float h = Math.Max(k - MathF.Abs(d - c), 0) / k;
                    return Math.Max(d, c) + h * h * k * 0.25f;
                }
                if (k <= 0) return Math.Min(d, c);
                float g = Math.Max(k - MathF.Abs(d - c), 0) / k;
                return Math.Min(d, c) - g * g * k * 0.25f;
            }

            private float Depth(Vector3 p, ReadOnlySpan<Lump> lumps)
            {
                float d = 1e6f;
                foreach (ref readonly Lump l in lumps) d = Join(d, Distance(l, p), l);
                if (Weather != null) d += Weather(p);
                if (Break != null) d = Math.Max(d, Break(p));
                return d;
            }

            /// <summary>Whether there is stone at a point.</summary>
            public bool Solid(Vector3 p) => Depth(p, CollectionsMarshal.AsSpan(_lumps)) < 0;

            /// <summary>
            /// Lays the surface.
            /// </summary>
            /// <param name="cell">Size of the smallest thing that still shows, metres.</param>
            /// <param name="most">Triangles left at the end.</param>
            /// <param name="care">How much a place matters more than the rest when triangles are saved.</param>
            /// <param name="crease">Edges sharper than this many degrees stay sharp.</param>
            public void Draw(Relic r, KitMaterial material, uint tint, Vector3 lo, Vector3 hi, float cell, int most, Func<Vector3, float>? care = null,
                             float crease = 48, float scale = 1, Func<Vector3, Vector3, uint>? paint = null)
            {
                var (points, tris) = Surface(lo, hi, cell);
                if (tris.Count == 0) return;
                if (tris.Count / 3 > most) Thin(points, tris, most, care);
                int count = tris.Count / 3;
                var normal = new Vector3[count];
                var around = new List<int>?[points.Count];
                for (int t = 0; t < count; t++)
                {
                    Vector3 a = points[tris[3 * t]], b = points[tris[3 * t + 1]], c = points[tris[3 * t + 2]];
                    normal[t] = Vector3.Cross(b - a, c - a);
                    for (int k = 0; k < 3; k++) (around[tris[3 * t + k]] ??= new(6)).Add(t);
                }
                float same = MathF.Cos(crease * MathF.PI / 180);
                Span<Vector3> corner = stackalloc Vector3[3];
                for (int t = 0; t < count; t++)
                {
                    float size = normal[t].Length();
                    if (size < 1e-7f) continue;
                    Vector3 own = normal[t] / size;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 sum = Vector3.Zero;
                        foreach (int o in around[tris[3 * t + k]]!)
                        {
                            float l = normal[o].Length();
                            if (l > 1e-7f && Vector3.Dot(normal[o], own) > same * l) sum += normal[o];
                        }
                        corner[k] = sum;
                    }
                    Vector3 pa = points[tris[3 * t]], pb = points[tris[3 * t + 1]], pc = points[tris[3 * t + 2]];
                    r.Curved(material, paint?.Invoke((pa + pb + pc) / 3, own) ?? tint, pa, pb, pc, corner[0], corner[1], corner[2], default, scale);
                }
            }

            /// <summary>One point in every cell the surface passes through, joined to its neighbours.</summary>
            private (List<Vector3> Points, List<int> Triangles) Surface(Vector3 lo, Vector3 hi, float cell)
            {
                const int block = 4;
                Vector3 size = (hi - lo) / cell;
                int nx = ((int)size.X / block + 1) * block + 1, ny = ((int)size.Y / block + 1) * block + 1, nz = ((int)size.Z / block + 1) * block + 1;
                var d = new float[nx * ny * nz];
                Lump[] all = _lumps.ToArray();
                // The lumps that matter in every block, one list after the other.
                var near = new List<Lump>();
                int bx = (nx + block - 1) / block, by = (ny + block - 1) / block, bz = (nz + block - 1) / block;
                var lists = new (int From, int Count)[bx * by * bz];
                Vector3 At(int i, int j, int k) => lo + new Vector3(i, j, k) * cell;
                // So far from the middle of a cube of points no surface can touch it, though the distances are not exact.
                float Clear(int wide) => (((wide - 1) * 0.5f * MathF.Sqrt(3) + 1) * 1.25f + 0.3f) * cell;
                float reach = block * cell * 0.5f * MathF.Sqrt(3) + cell;
                void Fill(int i0, int j0, int k0, int wide, float v, int from, int count)
                {
                    for (int i = i0; i < Math.Min(nx, i0 + wide); i++)
                        for (int j = j0; j < Math.Min(ny, j0 + wide); j++)
                            for (int k = k0; k < Math.Min(nz, k0 + wide); k++)
                            {
                                bool rim = i == 0 || j == 0 || k == 0 || i == nx - 1 || j == ny - 1 || k == nz - 1;
                                if (count > 0) v = Depth(At(i, j, k), CollectionsMarshal.AsSpan(near).Slice(from, count));
                                d[(i * ny + j) * nz + k] = rim ? Math.Max(v, cell * 0.5f) : v;
                            }
                }
                for (int bi = 0; bi < nx; bi += block)
                    for (int bj = 0; bj < ny; bj += block)
                        for (int bk = 0; bk < nz; bk += block)
                        {
                            // Most of the box is far from any surface: one look at the middle of a block settles it.
                            Vector3 mid = At(bi, bj, bk) + new Vector3(block - 1) * cell / 2;
                            float here = Depth(mid, all);
                            if (MathF.Abs(here) > Clear(block) + 0.1f) { Fill(bi, bj, bk, block, here, 0, 0); continue; }
                            int from = near.Count;
                            foreach (ref readonly Lump l in all.AsSpan())
                                if (Distance(l, mid) < MathF.Abs(here) + 2.4f * reach + l.Blend + 0.1f) near.Add(l);
                            int count = near.Count - from;
                            lists[(bi / block * by + bj / block) * bz + bk / block] = (from, count);
                            // And then the same for every eighth of it.
                            for (int s = 0; s < 8; s++)
                            {
                                int i = bi + (s >> 2) * 2, j = bj + (s >> 1 & 1) * 2, k = bk + (s & 1) * 2;
                                float there = Depth(At(i, j, k) + new Vector3(cell / 2), CollectionsMarshal.AsSpan(near).Slice(from, count));
                                Fill(i, j, k, 2, there, from, MathF.Abs(there) > Clear(2) ? 0 : count);
                            }
                        }

                var id = new int[d.Length];
                Array.Fill(id, -1);
                var points = new List<Vector3>();
                var home = new List<int>();
                var tris = new List<int>();
                int[] step = [0, 1, nz, nz + 1, ny * nz, ny * nz + 1, ny * nz + nz, ny * nz + nz + 1];
                Span<float> v8 = stackalloc float[8];
                for (int i = 0; i + 1 < nx; i++)
                    for (int j = 0; j + 1 < ny; j++)
                        for (int k = 0; k + 1 < nz; k++)
                        {
                            int o = (i * ny + j) * nz + k, inside = 0;
                            for (int c = 0; c < 8; c++) { v8[c] = d[o + step[c]]; if (v8[c] < 0) inside++; }
                            if (inside is 0 or 8) continue;
                            Vector3 sum = Vector3.Zero;
                            int n = 0;
                            for (int c = 0; c < 8; c++)
                                for (int axis = 0; axis < 3; axis++)
                                {
                                    int e = c | 1 << axis;
                                    if (e == c || v8[c] < 0 == v8[e] < 0) continue;
                                    float t = v8[c] / (v8[c] - v8[e]);
                                    var p = new Vector3(c >> 2 & 1, c >> 1 & 1, c & 1);
                                    if (axis == 0) p.Z = t; else if (axis == 1) p.Y = t; else p.X = t;
                                    sum += p;
                                    n++;
                                }
                            id[o] = points.Count;
                            points.Add(At(i, j, k) + sum / n * cell);
                            home.Add((i / block * by + j / block) * bz + k / block);
                        }
                void Quad(int a, int b, int c, int e, bool flip)
                {
                    if (a < 0 || b < 0 || c < 0 || e < 0) return;
                    if (flip) (b, e) = (e, b);
                    if (Vector3.DistanceSquared(points[a], points[c]) <= Vector3.DistanceSquared(points[b], points[e])) tris.AddRange([a, b, c, a, c, e]);
                    else tris.AddRange([a, b, e, b, c, e]);
                }
                int sx = ny * nz, sy = nz;
                for (int i = 0; i + 1 < nx; i++)
                    for (int j = 0; j + 1 < ny; j++)
                        for (int k = 0; k + 1 < nz; k++)
                        {
                            int o = (i * ny + j) * nz + k;
                            bool here = d[o] < 0;
                            if (j > 0 && k > 0 && here != d[o + sx] < 0) Quad(id[o - sy - 1], id[o - 1], id[o], id[o - sy], !here);
                            if (i > 0 && k > 0 && here != d[o + sy] < 0) Quad(id[o - sx - 1], id[o - sx], id[o], id[o - 1], !here);
                            if (i > 0 && j > 0 && here != d[o + 1] < 0) Quad(id[o - sx - sy], id[o - sy], id[o], id[o - sx], !here);
                        }

                // The points are means of crossings and lie a little inside every edge: move them out to the surface.
                var ps = CollectionsMarshal.AsSpan(points);
                for (int i = 0; i < ps.Length; i++)
                {
                    Vector3 p = ps[i];
                    var (from, count) = lists[home[i]];
                    if (count == 0) continue;
                    var s = CollectionsMarshal.AsSpan(near).Slice(from, count);
                    float e = cell * 0.3f, h = Depth(p, s);
                    Vector3 g = new(Depth(p + new Vector3(e, 0, 0), s) - Depth(p - new Vector3(e, 0, 0), s), Depth(p + new Vector3(0, e, 0), s) - Depth(p - new Vector3(0, e, 0), s),
                                    Depth(p + new Vector3(0, 0, e), s) - Depth(p - new Vector3(0, 0, e), s));
                    g /= 2 * e;
                    float l2 = g.LengthSquared();
                    if (l2 > 0.05f) ps[i] = p - g * (Math.Clamp(h, -0.45f * cell, 0.45f * cell) / Math.Max(l2, 0.5f));
                }
                return (points, tris);
            }
        }

        /// <summary>
        /// Takes triangles out of a closed surface, first where that changes its shape the least. Every point
        /// remembers the planes it once lay in, and an edge is closed up where the sum of the squared
        /// distances to the planes of both its ends is smallest.
        /// </summary>
        private static void Thin(List<Vector3> points, List<int> tris, int target, Func<Vector3, float>? care)
        {
            int nv = points.Count, nt = tris.Count / 3, alive = nt;
            var p = points.ToArray();
            var t = tris.ToArray();
            var q = new double[nv * 10];
            var faces = new List<int>[nv];
            for (int i = 0; i < nv; i++) faces[i] = new(8);
            // Where each face looked at first: many small turns must not add up to a face turned inside out.
            var first = new Vector3[nt];
            for (int f = 0; f < nt; f++)
            {
                Vector3 a = p[t[3 * f]], n = Vector3.Cross(p[t[3 * f + 1]] - a, p[t[3 * f + 2]] - a);
                float size = n.Length();
                for (int k = 0; k < 3; k++) faces[t[3 * f + k]].Add(f);
                if (size < 1e-9f) continue;
                n /= size;
                first[f] = n;
                double w = size * (care?.Invoke(a) ?? 1), x = n.X, y = n.Y, z = n.Z, d = -Vector3.Dot(n, a);
                for (int k = 0; k < 3; k++)
                {
                    var s = q.AsSpan(t[3 * f + k] * 10, 10);
                    s[0] += w * x * x; s[1] += w * x * y; s[2] += w * x * z; s[3] += w * x * d; s[4] += w * y * y;
                    s[5] += w * y * z; s[6] += w * y * d; s[7] += w * z * z; s[8] += w * z * d; s[9] += w * d * d;
                }
            }
            var stamp = new int[nv];
            var gone = new bool[nt];
            var queue = new PriorityQueue<(int A, int B, int Sa, int Sb, Vector3 To), double>(nt * 2);
            Span<double> m = stackalloc double[10];
            void Offer(int a, int b, Span<double> m)
            {
                for (int k = 0; k < 10; k++) m[k] = q[a * 10 + k] + q[b * 10 + k];
                Span<Vector3> tries = stackalloc Vector3[4];
                tries[0] = p[a]; tries[1] = p[b]; tries[2] = (p[a] + p[b]) / 2;
                int count = 3;
                double c0 = m[4] * m[7] - m[5] * m[5], c1 = m[2] * m[5] - m[1] * m[7], c2 = m[1] * m[5] - m[2] * m[4];
                double det = m[0] * c0 + m[1] * c1 + m[2] * c2, trace = m[0] + m[4] + m[7];
                if (det > 1e-4 * trace * trace * trace)
                {
                    double c4 = m[0] * m[7] - m[2] * m[2], c5 = m[1] * m[2] - m[0] * m[5], c8 = m[0] * m[4] - m[1] * m[1];
                    var best = new Vector3((float)(-(c0 * m[3] + c1 * m[6] + c2 * m[8]) / det), (float)(-(c1 * m[3] + c4 * m[6] + c5 * m[8]) / det), (float)(-(c2 * m[3] + c5 * m[6] + c8 * m[8]) / det));
                    if (Vector3.DistanceSquared(best, tries[2]) < 4 * Vector3.DistanceSquared(p[a], p[b])) tries[count++] = best;
                }
                double least = double.MaxValue;
                Vector3 to = default;
                for (int k = 0; k < count; k++)
                {
                    double x = tries[k].X, y = tries[k].Y, z = tries[k].Z;
                    double e = m[0] * x * x + 2 * m[1] * x * y + 2 * m[2] * x * z + 2 * m[3] * x + m[4] * y * y + 2 * m[5] * y * z + 2 * m[6] * y + m[7] * z * z + 2 * m[8] * z + m[9];
                    if (e < least) (least, to) = (e, tries[k]);
                }
                // Long slivers over flat parts look bad and light badly.
                least += 1e-5 * trace * Vector3.DistanceSquared(p[a], p[b]);
                queue.Enqueue((a, b, stamp[a], stamp[b], to), least);
            }
            for (int f = 0; f < nt; f++)
                for (int k = 0; k < 3; k++)
                {
                    int a = t[3 * f + k], b = t[3 * f + (k + 1) % 3];
                    if (a < b) Offer(a, b, m);
                }

            // Marked with the number of the turn in which a point was last met, once for each end of the edge.
            var ringA = new int[nv];
            var ringB = new int[nv];
            var other = new List<int>(16);
            int turn = 0;
            bool Fits(int v, int other, Vector3 to)
            {
                foreach (int f in faces[v])
                {
                    if (gone[f]) continue;
                    int a = t[3 * f], b = t[3 * f + 1], c = t[3 * f + 2];
                    if (a == other || b == other || c == other) continue;
                    Vector3 before = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                    Vector3 pa = a == v ? to : p[a], pb = b == v ? to : p[b], pc = c == v ? to : p[c], after = Vector3.Cross(pb - pa, pc - pa);
                    float l = after.Length();
                    if (l < 1e-7f || Vector3.Dot(before, after) < 0.25f * before.Length() * l || Vector3.Dot(first[f], after) < 0.12f * l) return false;
                    float longest = Math.Max(Vector3.DistanceSquared(pa, pb), Math.Max(Vector3.DistanceSquared(pb, pc), Vector3.DistanceSquared(pc, pa)));
                    if (l < 0.03f * longest) return false;
                }
                return true;
            }
            while (alive > target && queue.TryDequeue(out var e, out _))
            {
                var (a, b, sa, sb, to) = e;
                if (stamp[a] != sa || stamp[b] != sb) continue;
                turn++;
                foreach (int f in faces[a]) if (!gone[f]) for (int k = 0; k < 3; k++) ringA[t[3 * f + k]] = turn;
                int shared = 0;
                foreach (int f in faces[b]) if (!gone[f]) for (int k = 0; k < 3; k++) { int v = t[3 * f + k]; if (v != a && v != b && ringB[v] != turn) { ringB[v] = turn; if (ringA[v] == turn) shared++; } }
                // Closing an edge with more than two common neighbours would pinch the surface shut.
                if (shared != 2 || !Fits(a, b, to) || !Fits(b, a, to)) continue;
                p[a] = to;
                for (int k = 0; k < 10; k++) q[a * 10 + k] += q[b * 10 + k];
                foreach (int f in faces[b])
                {
                    if (gone[f]) continue;
                    bool both = t[3 * f] == a || t[3 * f + 1] == a || t[3 * f + 2] == a;
                    if (both) { gone[f] = true; alive--; continue; }
                    for (int k = 0; k < 3; k++) if (t[3 * f + k] == b) t[3 * f + k] = a;
                    faces[a].Add(f);
                }
                faces[a].RemoveAll(f => gone[f]);
                faces[b].Clear();
                stamp[a]++;
                stamp[b] = -1;
                other.Clear();
                foreach (int f in faces[a]) for (int k = 0; k < 3; k++) { int v = t[3 * f + k]; if (v != a && !other.Contains(v)) { other.Add(v); Offer(a, v, m); } }
            }
            points.Clear();
            points.AddRange(p);
            tris.Clear();
            for (int f = 0; f < nt; f++) if (!gone[f]) { tris.Add(t[3 * f]); tris.Add(t[3 * f + 1]); tris.Add(t[3 * f + 2]); }
        }
    }
}
