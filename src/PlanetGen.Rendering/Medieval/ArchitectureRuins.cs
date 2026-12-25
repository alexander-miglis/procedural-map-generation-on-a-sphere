// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// What older peoples left behind, as time has left it. Everything is built whole in the mind of its
/// maker and then broken: walls lose their courses from the top, statues are carved out of one stone and
/// lose what sticks out, and what fell lies where it would have fallen.
/// </summary>
public static partial class Architecture
{
    /// <summary>The most triangles a ruin may use at each level of detail.</summary>
    public static (int Near, int Middle, int Far) RuinBudget(Structure what) => what switch
    {
        Structure.Pyramid or Structure.StepPyramid or Structure.ColumnHall or Structure.TemplePyramid or Structure.TempleTower or
            Structure.RuinedKeep or Structure.RuinedAbbey or Structure.ColumnTemple or Structure.Amphitheatre => (14000, 3000, 500),
        Structure.StoneHead or Structure.Stela or Structure.Dolmen or Structure.RuneStone or Structure.Rubble or
            Structure.FallenColumn or Structure.BrokenObelisk => (1500, 400, 80),
        _ => (5000, 1200, 250)
    };

    private static KitMesh Ruin(Structure what, int seed, int lod) => Ruins.Make(what, seed, lod);

    /// <summary>All that it takes, in a class of its own so that its helpers get in nobody's way.</summary>
    private static partial class Ruins
    {
        public static KitMesh Make(Structure what, int seed, int lod)
        {
            var r = new Relic(what, seed, lod);
            switch (what)
            {
                case Structure.Pyramid: Pyramid(r); break;
                case Structure.StepPyramid: StepPyramid(r); break;
                case Structure.RockTomb: RockTomb(r); break;
                case Structure.Sphinx: Sphinx(r); break;
                case Structure.Pylon: Pylon(r); break;
                case Structure.ColumnHall: ColumnHall(r); break;
                case Structure.Colossus: Colossus(r); break;
                case Structure.BrokenObelisk: BrokenObelisk(r); break;
                case Structure.TemplePyramid: TemplePyramid(r); break;
                case Structure.TempleTower: TempleTower(r); break;
                case Structure.TempleGallery: TempleGallery(r); break;
                case Structure.MossGate: MossGate(r); break;
                case Structure.GuardianStatue: GuardianStatue(r); break;
                case Structure.StoneHead: StoneHead(r); break;
                case Structure.Stela: Stela(r); break;
                case Structure.RuinedKeep: RuinedKeep(r); break;
                case Structure.RuinedTower: RuinedTower(r); break;
                case Structure.RuinedGate: RuinedGate(r); break;
                case Structure.BrokenWall: BrokenWall(r); break;
                case Structure.RuinedAbbey: RuinedAbbey(r); break;
                case Structure.RuinedChapel: RuinedChapel(r); break;
                case Structure.ColumnTemple: ColumnTemple(r); break;
                case Structure.Colonnade: Colonnade(r); break;
                case Structure.Amphitheatre: Amphitheatre(r); break;
                case Structure.AqueductSpan: AqueductSpan(r); break;
                case Structure.StoneCircle: StoneCircle(r); break;
                case Structure.Dolmen: Dolmen(r); break;
                case Structure.Barrow: Barrow(r); break;
                case Structure.StoneShip: StoneShip(r); break;
                case Structure.RuneStone: RuneStone(r); break;
                case Structure.FallenColumn: FallenColumn(r); break;
                default: RubbleHeap(r); break;
            }
            return r.Finish();
        }

        // ---- Chance and noise -------------------------------------------------------------------------

        private static float Roll(long a, long b = 0, long c = 0) => (float)Geo.Hash(a, b, c);

        /// <summary>Smooth noise from 0 to 1 with features about a metre across.</summary>
        private static float Grain(Vector3 p, int seed = 0)
        {
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
            float u = Smooth(p.X - x), v = Smooth(p.Y - y), w = Smooth(p.Z - z);
            float At(int i, int j, int k) => (float)Geo.Hash((x + i) * 73856093L ^ (z + k) * 83492791L, y + j, seed);
            float Row(int j, int k) => At(0, j, k) + (At(1, j, k) - At(0, j, k)) * u;
            float a = Row(0, 0) + (Row(1, 0) - Row(0, 0)) * v, b = Row(0, 1) + (Row(1, 1) - Row(0, 1)) * v;
            return a + (b - a) * w;
        }

        /// <summary>The same in one dimension.</summary>
        private static float Wave(float x, int seed)
        {
            int i = (int)MathF.Floor(x);
            float a = Roll(i, seed, 77), b = Roll(i + 1, seed, 77);
            return a + (b - a) * Smooth(x - i);
        }

        private static float Between(float a, float b, float t) => a + (b - a) * t;
        /// <summary>Down to a whole number of courses.</summary>
        private static float Course(float y, float course) => MathF.Floor(y / course + 1e-3f) * course;

        /// <summary>
        /// The builder of the ruins. It differs from the mason of the towns in three things: whatever is put
        /// below the ground is cut off at it, so that a fallen block may lie half sunk; the uv of masonry keeps
        /// step with its courses; and the weather is laid over everything at the end.
        /// </summary>
        private sealed class Relic
        {
            public readonly Structure What;
            public readonly int Seed, Lod;
            /// <summary>For the plan. Draw from it alike at every level of detail.</summary>
            public readonly Rng Plan;
            public readonly float Width, Depth;

            /// <summary>How green the damp makes it, 0 to 1, and with what.</summary>
            public float Moss;
            public uint MossTint = Rgb(0.46f, 0.52f, 0.26f);
            /// <summary>Sand on everything that lies level.</summary>
            public float Sand;
            /// <summary>How dark the rain has streaked what is drawn from here on.</summary>
            public float Stain { get => _stains[^1].Stain; set => _stains.Add((_raw.Count, value)); }
            private readonly List<(int From, float Stain)> _stains = [(0, 0.22f)];

            private readonly KitMesh _mesh;
            private readonly List<KitVertex> _raw = new();
            private Matrix4x4 _place = Matrix4x4.Identity;
            /// <summary>How much larger the current frame makes things; the texture keeps its size.</summary>
            private float _size = 1;

            public Relic(Structure what, int seed, int lod)
            {
                (What, Seed, Lod) = (what, seed, Math.Clamp(lod, 0, 2));
                Plan = new Rng(seed * 57 + (int)what * 7919 + 3);
                var (w, d) = Footprint.Of(what);
                (Width, Depth) = ((float)w, (float)d);
                _mesh = new KitMesh { Name = what.ToString(), Footprint = new Vector2(Width / 2, Depth / 2) };
            }

            public bool Near => Lod == 0;
            public bool Middle => Lod == 1;
            public bool Far => Lod == 2;
            public int Pick(int near, int middle, int far) => Lod == 0 ? near : Lod == 1 ? middle : far;
            public float Pick(float near, float middle, float far) => Lod == 0 ? near : Lod == 1 ? middle : far;
            public float Draw(float a, float b) => (float)Plan.Range(a, b);
            public bool Chance(float p) => Plan.NextDouble() < p;
            public int Triangles => _raw.Count / 3;

            // ---- Frames -------------------------------------------------------------------------------

            private readonly struct Restore(Relic relic, Matrix4x4 place, float size) : IDisposable
            {
                public void Dispose() => (relic._place, relic._size) = (place, size);
            }

            public IDisposable At(float x, float y, float z, float turn = 0) =>
                Within(Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(x, y, z));

            public IDisposable Within(Matrix4x4 local)
            {
                var before = new Restore(this, _place, _size);
                _place = local * _place;
                _size = MathF.Cbrt(MathF.Abs(_place.GetDeterminant()));
                return before;
            }

            // ---- Faces --------------------------------------------------------------------------------

            private static readonly Vector2 Joint = new(0, 0.26f);

            /// <summary>Which way the texture runs on a face that looks towards n.</summary>
            private static (Vector3 U, Vector3 V) Lay(Vector3 n, Vector3 grain)
            {
                Vector3 v = grain - n * Vector3.Dot(grain, n);
                if (v.LengthSquared() < 0.05f)
                {
                    v = MathF.Abs(n.Y) > 0.7f ? -Vector3.UnitZ * MathF.Sign(n.Y) : Vector3.UnitY;
                    v -= n * Vector3.Dot(v, n);
                }
                v = Vector3.Normalize(v);
                return (Vector3.Cross(v, n), v);
            }

            /// <summary>A flat convex face, counter-clockwise seen from outside.</summary>
            /// <param name="scale">Of the texture: below 1 its stones grow.</param>
            public void Poly(KitMaterial material, uint tint, ReadOnlySpan<Vector3> corners, Vector3 grain = default, Vector2 slide = default,
                             float scale = 1)
            {
                Vector3 n = Newell(corners);
                if (n == Vector3.Zero) return;
                var (u, v) = Lay(n, grain == default ? Vector3.UnitY : grain);
                Span<Vector2> uv = stackalloc Vector2[corners.Length];
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = new Vector2(Vector3.Dot(corners[i], u), Vector3.Dot(corners[i], v)) * (scale * _size) + Joint + slide;
                Face(material, tint, corners, uv);
            }

            private static Vector3 Newell(ReadOnlySpan<Vector3> c)
            {
                Vector3 sum = Vector3.Zero;
                for (int i = 1; i + 1 < c.Length; i++) sum += Vector3.Cross(c[i] - c[0], c[i + 1] - c[0]);
                return sum.LengthSquared() < 1e-9f ? Vector3.Zero : Vector3.Normalize(sum);
            }

            /// <summary>The same with the uv given.</summary>
            public void Face(KitMaterial material, uint tint, ReadOnlySpan<Vector3> corners, ReadOnlySpan<Vector2> uvs)
            {
                Span<Vector3> p = stackalloc Vector3[corners.Length + 2];
                Span<Vector2> t = stackalloc Vector2[corners.Length + 2];
                int n = 0;
                Span<Vector3> w = stackalloc Vector3[corners.Length];
                for (int i = 0; i < w.Length; i++)
                {
                    w[i] = Vector3.Transform(corners[i], _place);
                    if (MathF.Abs(w[i].Y) < 1e-4f) w[i].Y = 0;
                }
                // What lies under the ground is cut away.
                for (int i = 0; i < w.Length; i++)
                {
                    int j = (i + 1) % w.Length;
                    if (w[i].Y >= 0 && (n == 0 || Vector3.DistanceSquared(p[n - 1], w[i]) > 1e-6f)) { p[n] = w[i]; t[n++] = uvs[i]; }
                    if (w[i].Y * w[j].Y < 0)
                    {
                        float f = w[i].Y / (w[i].Y - w[j].Y);
                        Vector3 cut = Vector3.Lerp(w[i], w[j], f) with { Y = 0 };
                        if (n == 0 || Vector3.DistanceSquared(p[n - 1], cut) > 1e-6f) { p[n] = cut; t[n++] = Vector2.Lerp(uvs[i], uvs[j], f); }
                    }
                }
                while (n > 1 && Vector3.DistanceSquared(p[0], p[n - 1]) <= 1e-6f) n--;
                if (n < 3) return;
                p = p[..n];
                Vector3 normal = Newell(p);
                if (normal == Vector3.Zero) return;
                // The underside of what stands on the ground.
                bool sunk = normal.Y < -0.9f;
                foreach (Vector3 q in p) sunk &= q.Y < 0.004f;
                if (sunk) return;

                int start = 0;
                float best = -1;
                for (int s = 0; s < n && n > 3; s++)
                {
                    float least = float.MaxValue;
                    for (int i = 1; i + 1 < n; i++)
                        least = Math.Min(least, Vector3.Cross(p[(s + i) % n] - p[s], p[(s + i + 1) % n] - p[s]).Length());
                    if (least > best + 1e-5f) (best, start) = (least, s);
                }
                for (int i = 1; i + 1 < n; i++)
                {
                    int b = (start + i) % n, c = (start + i + 1) % n;
                    Put(new(p[start], normal, t[start], tint, material), new(p[b], normal, t[b], tint, material), new(p[c], normal, t[c], tint, material));
                }
            }

            private void Put(KitVertex a, KitVertex b, KitVertex c)
            {
                Vector3 cross = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                float size = cross.Length();
                if (size < 3e-5f) return;
                cross /= size;
                // Where a warped face is folded over its own normal it takes the triangle's.
                if (Vector3.Dot(a.Normal, cross) < 0.1f) a = a with { Normal = cross };
                if (Vector3.Dot(b.Normal, cross) < 0.1f) b = b with { Normal = cross };
                if (Vector3.Dot(c.Normal, cross) < 0.1f) c = c with { Normal = cross };
                _raw.Add(a); _raw.Add(b); _raw.Add(c);
            }

            /// <summary>One triangle of a curved surface, its texture laid along the axis it faces most.</summary>
            /// <param name="way">If given, the texture runs along it instead: bark along a root.</param>
            public void Curved(KitMaterial material, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc,
                               Vector3 way = default, float scale = 1)
            {
                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (cross.LengthSquared() < 1e-10f) return;
                cross = Vector3.Normalize(cross);
                Vector3 size = Vector3.Abs(cross);
                Vector3 main = way != default ? cross : size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX * MathF.Sign(cross.X)
                    : size.Y >= size.Z ? Vector3.UnitY * MathF.Sign(cross.Y) : Vector3.UnitZ * MathF.Sign(cross.Z);
                var (u, v) = Lay(main, way != default ? way : Vector3.UnitY);
                Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)) * (scale * _size) + Joint;
                KitVertex V(Vector3 p, Vector3 n)
                {
                    Vector3 q = Vector3.Transform(p, _place);
                    if (MathF.Abs(q.Y) < 1e-4f) q.Y = 0;
                    Vector3 m = Vector3.TransformNormal(n, _place);
                    return new(q, m.LengthSquared() < 1e-9f ? Vector3.Normalize(Vector3.TransformNormal(cross, _place)) : Vector3.Normalize(m), Uv(p), tint, material);
                }
                KitVertex va = V(a, na), vb = V(b, nb), vc = V(c, nc);
                if (va.Position.Y >= 0 && vb.Position.Y >= 0 && vc.Position.Y >= 0) { Put(va, vb, vc); return; }
                if (va.Position.Y <= 0 && vb.Position.Y <= 0 && vc.Position.Y <= 0) return;
                Span<KitVertex> from = [va, vb, vc], to = stackalloc KitVertex[4];
                int n = 0;
                for (int i = 0; i < 3; i++)
                {
                    KitVertex s = from[i], e = from[(i + 1) % 3];
                    if (s.Position.Y >= 0) to[n++] = s;
                    if (s.Position.Y * e.Position.Y < 0)
                    {
                        float f = s.Position.Y / (s.Position.Y - e.Position.Y);
                        to[n++] = s with
                        {
                            Position = Vector3.Lerp(s.Position, e.Position, f) with { Y = 0 },
                            Normal = Vector3.Normalize(Vector3.Lerp(s.Normal, e.Normal, f)), Uv = Vector2.Lerp(s.Uv, e.Uv, f)
                        };
                    }
                }
                for (int i = 1; i + 1 < n; i++) Put(to[0], to[i], to[i + 1]);
            }

            /// <summary>A curved surface through a grid of points; u x v points outwards.</summary>
            /// <param name="closed">The last column is the first again.</param>
            /// <param name="shown">Which cells to draw.</param>
            public void Shell(KitMaterial material, uint tint, Vector3[,] p, bool closed = false, Func<int, int, bool>? shown = null,
                              bool along = false, float scale = 1)
            {
                int nu = p.GetLength(0), nv = p.GetLength(1);
                Vector3 Cell(int i, int j) => Vector3.Cross(p[i + 1, j + 1] - p[i, j], p[i, j + 1] - p[i + 1, j]);
                var normal = new Vector3[nu, nv];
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
                        normal[i, j] = n;
                    }
                for (int i = 0; i + 1 < nu; i++)
                    for (int j = 0; j + 1 < nv; j++)
                    {
                        if (shown != null && !shown(i, j)) continue;
                        Vector3 way = along ? Vector3.Normalize(p[i, j + 1] - p[i, j] + new Vector3(0, 1e-4f, 0)) : default;
                        // The shorter diagonal bends less.
                        if (Vector3.DistanceSquared(p[i, j], p[i + 1, j + 1]) <= Vector3.DistanceSquared(p[i + 1, j], p[i, j + 1]) + 1e-4f)
                        {
                            Curved(material, tint, p[i, j], p[i + 1, j], p[i + 1, j + 1], normal[i, j], normal[i + 1, j], normal[i + 1, j + 1], way, scale);
                            Curved(material, tint, p[i, j], p[i + 1, j + 1], p[i, j + 1], normal[i, j], normal[i + 1, j + 1], normal[i, j + 1], way, scale);
                        }
                        else
                        {
                            Curved(material, tint, p[i, j], p[i + 1, j], p[i, j + 1], normal[i, j], normal[i + 1, j], normal[i, j + 1], way, scale);
                            Curved(material, tint, p[i + 1, j], p[i + 1, j + 1], p[i, j + 1], normal[i + 1, j], normal[i + 1, j + 1], normal[i, j + 1], way, scale);
                        }
                    }
            }

            /// <summary>
            /// A body turned about the local y axis.
            /// </summary>
            /// <param name="profile">Radius and height from the bottom up; a sharp edge at every step unless soft.</param>
            /// <param name="flute">Multiplies the radius, by angle.</param>
            /// <param name="broken">How far down the top edge is broken away.</param>
            /// <param name="foot">Closed below; what stands on the ground is not.</param>
            /// <param name="lid">Closed above; not where something lies on it.</param>
            public void Turn(KitMaterial material, uint tint, int sides, ReadOnlySpan<Vector2> profile, Func<float, float>? flute = null,
                             float broken = 0, bool soft = false, bool foot = false, float phase = 0, bool lid = true)
            {
                int n = profile.Length;
                Vector2[] q = profile.ToArray();
                int salt = Seed * 31 + _raw.Count;
                Vector3 P(int i, int k)
                {
                    float a = MathF.Tau * (i + phase) / sides, rad = q[k].X * (flute?.Invoke(a) ?? 1), y = q[k].Y;
                    if (k == n - 1 && broken > 0) y -= broken * (0.75f * Wave(2.3f + MathF.Sin(a) * 1.4f, salt) + 0.25f * Roll(i % sides / 3, salt));
                    return new Vector3(MathF.Sin(a) * rad, y, MathF.Cos(a) * rad);
                }
                Vector3 Slope(int k0, int k1, int i)
                {
                    Vector3 round = P(i + 1, k0) - P(i - 1 + sides, k0), up = P(i, k1) - P(i, k0);
                    Vector3 c = Vector3.Cross(round, up);
                    return c.LengthSquared() < 1e-12f ? Vector3.Zero : Vector3.Normalize(c);
                }
                for (int k = 0; k + 1 < n; k++)
                    for (int i = 0; i < sides; i++)
                    {
                        Vector3 N(int at, int col) => soft
                            ? Slope(Math.Max(0, at - 1), at, col) * (at > 0 ? 1 : 0) + Slope(at, Math.Min(n - 1, at + 1), col) * (at < n - 1 ? 1 : 0)
                            : Slope(k, k + 1, col);
                        Vector3 a = P(i, k), b = P(i + 1, k), c = P(i + 1, k + 1), d = P(i, k + 1);
                        if (flute != null)
                        {
                            // The edge between two flutes is sharp, but the whole is still round.
                            Vector3 flat = Vector3.Normalize(Vector3.Cross(b - a, d - a)) * 0.4f, left = flat + N(k, i), right = flat + N(k, i + 1);
                            Curved(material, tint, a, b, c, left, right, right);
                            Curved(material, tint, a, c, d, left, right, left);
                            continue;
                        }
                        Curved(material, tint, a, b, c, N(k, i), N(k, i + 1), N(k + 1, i + 1));
                        Curved(material, tint, a, c, d, N(k, i), N(k + 1, i + 1), N(k + 1, i));
                    }
                Vector3 top = new(0, q[n - 1].Y - broken * 0.45f, 0), low = new(0, q[0].Y, 0);
                for (int i = 0; i < sides; i++)
                {
                    if (lid && q[n - 1].X > 0.02f)
                    {
                        Vector3 a = P(i, n - 1), b = P(i + 1, n - 1), up = Vector3.Cross(a - top, b - top);
                        Curved(material, tint, top, a, b, up, up, up);
                    }
                    if (foot && q[0].X > 0.02f) Curved(material, tint, low, P(i + 1, 0), P(i, 0), -Vector3.UnitY, -Vector3.UnitY, -Vector3.UnitY);
                }
            }

            /// <summary>A round body along a line: a root, a branch.</summary>
            public void Vine(KitMaterial material, uint tint, IReadOnlyList<Vector3> path, Func<float, float> radius, int sides, float turn = 0)
            {
                int n = path.Count;
                if (n < 2) return;
                var p = new Vector3[sides + 1, n];
                Vector3 side = Vector3.UnitX;
                for (int j = 0; j < n; j++)
                {
                    Vector3 way = Vector3.Normalize(path[Math.Min(n - 1, j + 1)] - path[Math.Max(0, j - 1)]);
                    side -= way * Vector3.Dot(side, way);
                    if (side.LengthSquared() < 0.01f) side = Vector3.Cross(way, MathF.Abs(way.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ);
                    side = Vector3.Normalize(side);
                    Vector3 other = Vector3.Cross(way, side);
                    float r = radius(j / (n - 1f));
                    for (int i = 0; i <= sides; i++)
                    {
                        float a = MathF.Tau * i / sides + turn;
                        p[i, j] = path[j] + (side * MathF.Cos(a) + other * MathF.Sin(a)) * r;
                    }
                }
                Shell(material, tint, p, true, null, true);
                foreach (int end in (ReadOnlySpan<int>)[0, n - 1])
                    for (int i = 0; i < sides; i++)
                    {
                        Vector3 a = p[i, end], b = p[i + 1, end], c = path[end], out_ = Vector3.Cross(b - a, c - a);
                        if (end == 0) Curved(material, tint, b, a, c, -out_, -out_, -out_);
                        else Curved(material, tint, a, b, c, out_, out_, out_);
                    }
            }

            /// <summary>A heap or a bank: the part above the ground of a height given over the plan.</summary>
            public void Mound(KitMaterial material, uint tint, float x0, float x1, float z0, float z1, int nx, int nz, Func<float, float, float> height,
                              float scale = 1)
            {
                var p = new Vector3[nx + 1, nz + 1];
                for (int i = 0; i <= nx; i++)
                    for (int j = 0; j <= nz; j++)
                    {
                        float x = Between(x0, x1, i / (float)nx), z = Between(z1, z0, j / (float)nz);
                        bool rim = i == 0 || j == 0 || i == nx || j == nz;
                        float y = height(x, z);
                        p[i, j] = new Vector3(x, rim ? Math.Min(y, -0.02f) : y, z);
                    }
                Shell(material, tint, p, false, null, false, scale);
            }

            // ---- The end ------------------------------------------------------------------------------

            private KitVertex Age(KitVertex v, float stain)
            {
                Vector3 p = v.Position, n = v.Normal;
                float light = 1;
                if (n.Y < -0.3f) light *= 0.62f;
                light *= 0.76f + 0.24f * Smooth(p.Y / 0.9f);
                uint tint = v.Tint;
                if (v.Material is KitMaterial.Plaster or KitMaterial.Ashlar or KitMaterial.Rubble or KitMaterial.Cobble or KitMaterial.Brick)
                {
                    light *= 1 - stain * Grain(p * 0.31f, Seed) - stain * 0.8f * Grain(new Vector3(p.X * 1.1f, p.Y * 0.16f, p.Z * 1.1f), Seed + 1);
                    light *= 1 + stain * 0.7f;
                    float level = Smooth((n.Y + 0.1f) / 0.9f);
                    if (Sand > 0) tint = Mix(tint, Rgb(1.0f, 0.86f, 0.62f), Sand * level * 0.7f);
                    if (Moss > 0)
                    {
                        float wet = 0.75f * level + 0.35f * Smooth(1 - p.Y / 2.5f) + 0.25f * (1 - Smooth((n.Z + 0.6f) / 1.2f));
                        float patch = Smooth((Grain(p * 0.55f, Seed + 2) * 0.6f + Grain(p * 1.7f, Seed + 3) * 0.4f - 0.28f) / 0.4f);
                        tint = Mix(tint, Over(MossTint, Mix(tint, White, 0.5f)), Math.Min(0.92f, Moss * wet * (0.25f + 0.95f * patch)));
                    }
                }
                return v with { Tint = Times(tint, Math.Min(light, 1.1f)) };
            }

            public KitMesh Finish()
            {
                var seen = new Dictionary<KitVertex, uint>(_raw.Count / 2);
                for (int i = 0, at = 0; i < _raw.Count; i++)
                {
                    while (at + 1 < _stains.Count && _stains[at + 1].From <= i) at++;
                    KitVertex v = Age(_raw[i], _stains[at].Stain);
                    if (!seen.TryGetValue(v, out uint id))
                    {
                        seen[v] = id = (uint)_mesh.Vertices.Count;
                        _mesh.Vertices.Add(v);
                    }
                    _mesh.Indices.Add(id);
                }
                return _mesh;
            }

            public void Anchor(string kind, Vector3 position, Vector3 direction) =>
                _mesh.Anchors.Add(new KitAnchor(kind, Vector3.Transform(position, _place), Vector3.Normalize(Vector3.TransformNormal(direction, _place))));
        }
    }
}
