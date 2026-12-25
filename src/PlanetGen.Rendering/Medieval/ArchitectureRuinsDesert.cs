#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>The kingdom that the desert took back.</summary>
    private static partial class Ruins
    {
        private static readonly uint Sandstone = Rgb(1.00f, 0.86f, 0.66f), PaleLime = Rgb(1.00f, 0.95f, 0.82f), DeepSand = Rgb(0.94f, 0.76f, 0.54f);

        private static uint DesertStone(Relic r)
        {
            r.Sand = 0.8f;
            r.Stain = 0.26f;
            return Times(Mix(Mix(Sandstone, DeepSand, r.Draw(0, 1)), PaleLime, r.Draw(0, 0.5f)), r.Draw(0.94f, 1));
        }

        // ---- Pyramids ---------------------------------------------------------------------------------

        private static void Pyramid(Relic r)
        {
            uint stone = DesertStone(r);
            int kind = r.Seed % 5;
            float half = kind switch { 0 => 39, 1 => 40, 2 => 34, 3 => 39.5f, _ => 32 } + r.Draw(-0.8f, 0.8f);
            float slope = kind switch { 0 => 1.30f, 1 => 1.20f, 2 => 1.05f, 3 => 1.38f, _ => 1.1f };
            int salt = r.Seed * 101 + 5;
            float bite = r.Draw(-0.7f, 0.7f), biteAt = r.Draw(-0.5f, 0.5f) * half;
            // How high it stands above a point so far in from its foot.
            float Whole(float into) => kind switch
            {
                // Its casing slid off in one night and left the core standing in the heap.
                2 => into < half * 0.42f ? into * 0.86f : into < half * 0.62f ? half * 0.36f + (into - half * 0.42f) * 3.6f + 2 : half * 1.16f + (into - half * 0.62f) * 0.5f,
                // Halfway up its builders lost heart and made it flatter.
                3 => into < half * 0.45f ? into * slope : half * 0.45f * slope + (into - half * 0.45f) * 0.86f,
                _ => into * slope
            };
            float peak = kind switch { 0 => 1, 1 => 0.90f, 2 => 1, 3 => 0.985f, _ => 0.72f };
            float Stands(float x, float z, float course, bool stepped)
            {
                float into = half - Math.Max(MathF.Abs(x), MathF.Abs(z));
                if (into <= 0) return -0.3f;
                float corner = Smooth(1 - MathF.Abs(MathF.Abs(x) - MathF.Abs(z)) / 7) * (kind == 4 ? 3.5f : 1.6f);
                float worn = Grain(new(x * 0.11f, 0, z * 0.11f), salt) * (kind == 4 ? 7 : 2.6f) + corner * Grain(new(x * 0.2f, 3, z * 0.2f), salt);
                // Over the wide faces drawn from afar the same wear would look like dunes.
                if (!stepped && kind != 4) worn = 1.3f + 0.3f * (worn - 1.3f);
                float y = Whole(into) - worn * Smooth(into / 8);
                if (kind == 4)
                {
                    // Quarrymen came in from one side.
                    float gouge = Vector2.Distance(new(x, z), new(half * bite, half * 0.8f)) / (half * 0.75f);
                    if (gouge < 1) y -= (1 - gouge) * (1 - gouge) * half * 0.75f;
                }
                y = Math.Min(y, half * slope * peak * (kind == 2 ? 1.6f : 1) - 1.4f * Grain(new(x * 0.4f, 9, z * 0.4f), salt) * course);
                if (!stepped) return Math.Max(0.4f, y);
                if (Grain(new(x * 0.7f, 5, z * 0.7f), salt) > 0.72f) y -= course;
                return Math.Max(course, MathF.Ceiling(y / course) * course);
            }

            // What is left of the smooth white casing: a cap, or the lowest courses, or most of a bent one.
            var mantles = new List<Mantle>();
            float strip = r.Pick(2.1f, 5.5f, 14);
            if (kind is 0 or 3) mantles.Add(new(half + 0.45f, slope, kind == 3 ? half * 0.45f : 0, 0.86f, half * slope * (kind == 0 ? 0.68f : 0.40f), true, salt, kind == 3 ? 7 : 6, strip));
            if (kind is 1 or 3) mantles.Add(new(half + 0.45f, slope, 0, 0, kind == 1 ? 7.5f : half * slope * 0.32f, false, salt + 9, kind == 1 ? 5 : 8, strip));
            float Lid(float x, float z, float around)
            {
                float lid = float.PositiveInfinity;
                foreach (Mantle m in mantles) lid = Math.Min(lid, m.Lid(x, z, around));
                return lid;
            }

            if (r.Far)
            {
                // Four sides, so that its edges run as straight as they should.
                float[] rows = [0, 0.1f, 0.21f, 0.32f, kind == 3 ? 0.45f : 0.425f, 0.52f, 0.625f, 0.8f, 0.97f];
                const int across = 4;
                Vector3 At(int side, float x, float into)
                {
                    Vector3 p = Vector3.Transform(new Vector3(x, 0, half - into), Matrix4x4.CreateRotationY(side * MathF.PI / 2));
                    float lid = Lid(p.X, p.Z, 0.4f);
                    return new(x, float.IsInfinity(lid) ? Stands(p.X, p.Z, 2, false) : lid, half - into);
                }
                for (int side = 0; side < 4; side++)
                    using (r.At(0, 0, 0, side * MathF.PI / 2))
                    {
                        var p = new Vector3[across + 1, rows.Length];
                        for (int i = 0; i <= across; i++)
                            for (int k = 0; k < rows.Length; k++) p[i, k] = At(side, (2f * i / across - 1) * half * (1 - rows[k]), half * rows[k]);
                        r.Shell(KitMaterial.Ashlar, Times(stone, 0.8f), p, false, null, false, 0.66f);
                    }
                float tip = half * (1 - rows[^1]);
                Vector3 a = At(0, -tip, half - tip), b = At(0, tip, half - tip);
                r.Poly(KitMaterial.Ashlar, Times(stone, 0.8f), [a, b, new(tip, At(2, -tip, half - tip).Y, -tip), new(-tip, At(2, tip, half - tip).Y, -tip)]);
            }
            else
            {
                int n = r.Pick(kind == 3 ? 54 : 50, 22, 1);
                float cell = 2 * half / n, course = cell * (kind == 2 ? 0.95f : slope);
                var cuts = new float[n + 1];
                for (int i = 0; i <= n; i++) cuts[i] = -half + cell * i;
                var lid = new float[n, n];
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < n; k++) lid[i, k] = MathF.Max(0.2f, Course(Lid((cuts[i] + cuts[i + 1]) / 2, (cuts[k] + cuts[k + 1]) / 2, cell / 2), course / 2));
                // Well under the casing nobody will ever see it.
                bool Buried(int i, int k)
                {
                    for (int a = Math.Max(0, i - 2); a <= Math.Min(n - 1, i + 2); a++)
                        for (int b = Math.Max(0, k - 2); b <= Math.Min(n - 1, k + 2); b++) if (float.IsInfinity(lid[a, b])) return false;
                    return true;
                }
                var f = new Fabric(cuts, cuts) { Wear = 0.3f, Scale = 0.66f, Salt = salt };
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < n; k++)
                    {
                        if (Buried(i, k)) { f.Hide(i, k, lid[i, k]); continue; }
                        if (lid[i, k] < 0.4f) continue;
                        float top = !float.IsInfinity(lid[i, k]) ? lid[i, k] : Stands((cuts[i] + cuts[i + 1]) / 2, (cuts[k] + cuts[k + 1]) / 2, course, true);
                        f.Stand(i, k, 0, top, KitMaterial.Ashlar, Times(stone, 0.93f + 0.1f * Roll(i, k, salt)));
                    }
                f.Draw(r);
            }
            // Corners lie far apart on it, and stains drawn out between them would fall in folds like a tent.
            (float stain, r.Stain) = (r.Stain, 0.03f);
            foreach (Mantle m in mantles) m.Draw(r, PaleLime);
            r.Stain = stain;

            // The way in, under two pairs of great stones leaning together.
            if (!r.Far && kind != 4)
            {
                float y = kind == 2 ? 3 : 7.5f, z = half - y / (kind == 2 ? 0.86f : slope) + 0.4f;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    for (int row = 0; row < 2; row++)
                        using (r.Within(Matrix4x4.CreateRotationZ(s * -0.72f) * Matrix4x4.CreateTranslation(s * (1.35f + row * 0.2f), y + 2.3f + row * 1.25f, z - row * 0.8f)))
                            Hewn.Box(new(-1.75f, 0, -2.6f), new(1.75f, 1.1f, 0)).Worn(salt + row + s, 1, 0).Draw(r, KitMaterial.Plaster, Times(stone, 0.95f));
                Hewn.Box(new(-1.0f, y - 0.4f, z - 3), new(1.0f, y + 2.2f, z - 0.9f)).Draw(r, KitMaterial.Iron, Rgb(0.25f, 0.2f, 0.16f));
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    Hewn.Box(new(s * 1.55f - 0.6f, y - 0.6f, z - 2.9f), new(s * 1.55f + 0.6f, y + 2.6f, z - 0.25f)).Worn(salt + 4 + s, 1, 0).Draw(r, KitMaterial.Plaster, Times(stone, 0.9f));
            }

            // The heap at its foot, and beyond it single stones.
            float Heap(float x, float z)
            {
                float into = half - Math.Max(MathF.Abs(x), MathF.Abs(z)), d = MathF.Abs(into + 0.5f);
                return (1 - d / 5.5f) * 4.2f * MathF.Pow(Grain(new(x * 0.09f, 1, z * 0.09f), salt + 3), 1.5f) * (kind == 2 ? 1.7f : 1) - 0.25f;
            }
            if (!r.Far) Rim(r, KitMaterial.Plaster, Rgb(0.98f, 0.80f, 0.56f), 44.5f, half - 6, r.Pick(32, 14, 1), Heap);
            Strew(r, 46, KitMaterial.Plaster, stone, 1.5f, salt, (a, b) =>
            {
                float along = (a * 4 % 1 * 2 - 1) * half, away = half + b * b * (44 - half);
                return (int)(a * 4) switch { 0 => new(along, away), 1 => new(away, along), 2 => new(along, -away), _ => new(-away, along) };
            }, (x, z) => Math.Max(0, Heap(x, z)));
            if (kind is 2 or 4)
                using (r.At(half - 6, 0, 38.2f))
                    SmallPyramid(r, 5.6f, 6.4f, stone, salt + 77);
        }

        /// <summary>A mound that is only drawn in a square ring.</summary>
        private static void Rim(Relic r, KitMaterial material, uint tint, float outer, float inner, int n, Func<float, float, float> height)
        {
            var p = new Vector3[n + 1, n + 1];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    float x = Between(-outer, outer, i / (float)n), z = Between(outer, -outer, j / (float)n);
                    bool rim = i == 0 || j == 0 || i == n || j == n;
                    p[i, j] = new(x, rim ? -0.1f : height(x, z), z);
                }
            r.Shell(material, tint, p, false, (i, j) => Math.Max(MathF.Abs(p[i, j].X + p[i + 1, j].X), MathF.Abs(p[i, j].Z + p[i, j + 1].Z)) / 2 > inner);
        }

        private static void SmallPyramid(Relic r, float half, float high, uint stone, int salt)
        {
            int n = r.Pick(11, 5, 2);
            if (r.Far) { Hewn.Taper(2 * half, 2 * half, half * 0.5f, half * 0.5f, 0, high * 0.75f).Draw(r, KitMaterial.Ashlar, stone, 0.6f); return; }
            float cell = 2 * half / n, course = high / (n / 2f);
            var cuts = new float[n + 1];
            for (int i = 0; i <= n; i++) cuts[i] = -half + cell * i;
            var f = new Fabric(cuts, cuts) { Wear = 0.2f, Scale = 0.66f, Salt = salt };
            for (int i = 0; i < n; i++)
                for (int k = 0; k < n; k++)
                {
                    int ring = Math.Min(Math.Min(i, k), Math.Min(n - 1 - i, n - 1 - k));
                    float y = (ring + 1) * course - (Roll(i, k, salt) > 0.7f ? course : 0);
                    f.Stand(i, k, 0, Math.Clamp(y, course * 0.5f, high * 0.78f), KitMaterial.Ashlar, Times(stone, 0.93f + 0.1f * Roll(i, k, salt + 1)));
                }
            f.Draw(r);
        }

        /// <summary>
        /// The smooth outer stones of a pyramid, on all four sides, as far as they have not been carried off;
        /// their broken edge runs in courses.
        /// </summary>
        private sealed class Mantle
        {
            private const float Rise = 0.78f, Thick = 3.2f;
            private readonly float _half, _slope, _bend, _upper, _turn, _apex, _reach;
            private readonly bool _cap;
            private readonly int _n;
            /// <summary>Where every strip of every side begins and ends.</summary>
            private readonly float[,] _low, _high;

            /// <param name="bend">How far in from the foot the slope changes to <paramref name="upper"/>; 0 for never.</param>
            /// <param name="cap">It holds from <paramref name="at"/> to the top, not from the foot to there.</param>
            public Mantle(float half, float slope, float bend, float upper, float at, bool cap, int salt, float ragged, float step)
            {
                (_half, _slope, _bend, _upper, _cap) = (half, slope, bend, upper, cap);
                _turn = bend > 0 ? bend * slope : float.MaxValue;
                _apex = Height(half) - 0.05f;
                _reach = cap ? half - In(at) : half;
                _n = Math.Max(1, (int)(_reach / step)) * 2;
                (_low, _high) = (new float[4, _n], new float[4, _n]);
                int way = cap ? 1 : -1;
                for (int side = 0; side < 4; side++)
                    for (int i = 0; i < _n; i++)
                    {
                        float x = Between(-_reach, _reach, (i + 0.5f) / _n);
                        // At the corners the two sides have to agree.
                        float tied = Roll((x > 0 ? side + 1 : side) % 4, salt, 7) * ragged, near = half - In(at + way * tied) - MathF.Abs(x) - 0.6f * step - 1;
                        float free = (Wave(x * 0.09f, salt + side) * 0.62f + Wave(x * 0.31f, salt + side + 9) * 0.26f + Roll(i, side, salt) * 0.12f) * ragged * 1.5f;
                        float edge = Course(at + way * Between(tied, free, Smooth(near / 7)), Rise);
                        if (!cap && near > 0 && Wave(x * 0.12f + 40, salt + side * 5) > 0.72f) edge = 0;
                        _low[side, i] = cap ? edge : 0;
                        _high[side, i] = cap ? _apex : Math.Max(near > 0 ? 0 : Rise, edge);
                    }
            }

            private float In(float y) => y <= _turn ? y / _slope : _bend + (y - _turn) / _upper;
            private float Height(float into) => _bend <= 0 || into <= _bend ? into * _slope : _turn + (into - _bend) * _upper;

            /// <summary>How high the core may stand under it round a point, or infinity where the casing is gone.</summary>
            public float Lid(float x, float z, float around)
            {
                int side = MathF.Abs(z) >= MathF.Abs(x) ? z > 0 ? 0 : 2 : x > 0 ? 1 : 3;
                float along = side switch { 0 => x, 1 => -z, 2 => -x, _ => z }, into = _half - Math.Max(MathF.Abs(x), MathF.Abs(z));
                if (into <= 0 || MathF.Abs(along) >= _reach) return float.PositiveInfinity;
                int i = Math.Clamp((int)((along + _reach) / (2 * _reach) * _n), 0, _n - 1);
                float y = Height(into);
                return y > _low[side, i] && y < _high[side, i] ? Math.Max(0.2f, Height(into - around) - 0.4f) : float.PositiveInfinity;
            }

            public void Draw(Relic r, uint white)
            {
                for (int side = 0; side < 4; side++)
                    using (r.At(0, 0, 0, side * MathF.PI / 2))
                    {
                        float before = float.NaN;
                        for (int i = 0; i < _n; i++)
                        {
                            float x0 = Between(-_reach, _reach, i / (float)_n), x1 = Between(-_reach, _reach, (i + 1f) / _n), low = _low[side, i], high = _high[side, i];
                            Strip(r, white, x0, x1, low, high);
                            float edge = _cap ? low : high;
                            if (!float.IsNaN(before) && MathF.Abs(before - edge) > 0.01f)
                            {
                                // The end of the higher run, seen from the side of the lower.
                                float lo = Math.Min(before, edge), hi = Math.Min(Math.Max(before, edge), Height(_half - MathF.Abs(x0)));
                                if (hi > lo + 0.01f)
                                {
                                    Vector3 a0 = P(x0, lo), a1 = P(x0, hi), b0 = P(x0, lo, Thick), b1 = P(x0, hi, Thick);
                                    if (_cap ? edge < before : edge > before) r.Poly(KitMaterial.Plaster, Times(white, 0.9f), [b0, a0, a1, b1]);
                                    else r.Poly(KitMaterial.Plaster, Times(white, 0.9f), [a0, b0, b1, a1]);
                                }
                            }
                            before = edge;
                        }
                    }
            }

            private Vector3 P(float x, float y, float deep = 0) => new(x, y, _half - In(y) - deep);

            private void Strip(Relic r, uint white, float x0, float x1, float low, float high)
            {
                // The sides lean together: a strip ends where it meets the edge of the pyramid.
                float ya = Math.Min(high, Height(_half - MathF.Abs(x0))), yb = Math.Min(high, Height(_half - MathF.Abs(x1)));
                var line = new List<Vector2>();
                if (ya > low) line.Add(new(x0, low)); else if (yb > low) line.Add(new(-(_half - In(low)), low));
                if (yb > low) line.Add(new(x1, low)); else if (ya > low) line.Add(new(_half - In(low), low));
                if (line.Count < 2) return;
                void Up(float x, float y) { if (y > low + 0.01f && x >= x0 && x <= x1) line.Add(new(x, y)); }
                Up(x1, yb);
                // Where the bend and a level top cut the leaning edge.
                float cut = _half - In(high), knee = _half - _bend;
                if (yb < _turn && ya > _turn) Up(knee, _turn);
                if (yb < high - 0.01f && ya > yb) Up(cut, high);
                if (ya < high - 0.01f && yb > ya) Up(-cut, high);
                if (ya < _turn && yb > _turn) Up(-knee, _turn);
                Up(x0, ya);
                Bent(line, _turn, part =>
                {
                    var c = new Vector3[part.Count];
                    for (int k = 0; k < c.Length; k++) c[k] = P(part[k].X, part[k].Y);
                    r.Poly(KitMaterial.Ashlar, white, c, new Vector3(0, 1, 0), default, 0.52f);
                });
                // Level faces are mitred where two sides meet.
                void Level(float a, float b, float y, bool up)
                {
                    if (b <= a) return;
                    float corner = _half - In(y);
                    float D(float x) => Math.Min(Thick, corner - MathF.Abs(x));
                    var c = new List<Vector3> { P(a, y), P(b, y) };
                    if (D(b) > 0.01f) c.Add(P(b, y, D(b)));
                    if (corner - Thick > a && corner - Thick < b) c.Add(P(corner - Thick, y, Thick));
                    if (Thick - corner > a && Thick - corner < b) c.Add(P(Thick - corner, y, Thick));
                    if (D(a) > 0.01f) c.Add(P(a, y, D(a)));
                    if (!up) c.Reverse();
                    r.Poly(KitMaterial.Plaster, Times(white, up ? 1 : 0.8f), c.ToArray());
                }
                if (low > 0) Level(line[0].X, line[1].X, low, false);
                if (!_cap) Level(Math.Max(x0, -cut), Math.Min(x1, cut), high, true);
            }
        }

        /// <summary>Splits an outline at a height, so that each part lies in one plane.</summary>
        private static void Bent(List<Vector2> line, float at, Action<List<Vector2>> draw)
        {
            List<Vector2> Part(bool above)
            {
                var kept = new List<Vector2>();
                for (int i = 0; i < line.Count; i++)
                {
                    Vector2 p = line[i], q = line[(i + 1) % line.Count];
                    bool pi = above ? p.Y >= at : p.Y <= at, qi = above ? q.Y >= at : q.Y <= at;
                    if (pi) kept.Add(p);
                    if (pi != qi && MathF.Abs(p.Y - at) > 1e-4f && MathF.Abs(q.Y - at) > 1e-4f) kept.Add(Vector2.Lerp(p, q, (at - p.Y) / (q.Y - p.Y)));
                }
                return kept;
            }
            foreach (bool above in (ReadOnlySpan<bool>)[false, true])
            {
                List<Vector2> part = Part(above);
                if (part.Count > 2) draw(part);
            }
        }

        /// <summary>
        /// One step of a stepped pyramid: a ring of masonry with a sloping face, its middle left out because
        /// the next step stands on it.
        /// </summary>
        /// <param name="broken">Courses gone from the top, by place.</param>
        private static Fabric Tier(Relic r, float hx, float hz, float y0, float y1, float ledge, float batter, float step, Stonework s, bool last, int salt,
                                   Func<float, float, float> broken, float foot = 0)
        {
            float rim = ledge + 0.9f;
            float[] Cut(float half)
            {
                var c = new List<float> { -half, -half + rim };
                int n = Math.Max(1, (int)MathF.Round((2 * half - 2 * rim) / step));
                for (int i = 1; i < n; i++) c.Add(Between(-half + rim, half - rim, i / (float)n));
                c.Add(half - rim);
                c.Add(half);
                return c.ToArray();
            }
            if (hx < rim + 0.5f || hz < rim + 0.5f) (rim, last) = (Math.Min(hx, hz) * 0.5f, true);
            float[] xs = Cut(hx), zs = Cut(hz);
            float leanX = batter / hx, leanZ = batter / hz;
            var f = new Fabric(xs, zs)
            {
                Wear = r.Near ? 0.09f : 0, Salt = salt, Scale = s.Scale, Turf = r.Far ? 0 : s.Turf,
                Bend = p => new(p.X * (1 - leanX * (p.Y - y0)), p.Y, p.Z * (1 - leanZ * (p.Y - y0)))
            };
            for (int i = 0; i < f.Across; i++)
                for (int k = 0; k < f.Deep; k++)
                {
                    bool inside = i > 0 && k > 0 && i < f.Across - 1 && k < f.Deep - 1;
                    if (inside && !last) { f.Hide(i, k, y1); continue; }
                    float x = (xs[i] + xs[i + 1]) / 2, z = (zs[k] + zs[k + 1]) / 2;
                    float top = Math.Max(y0 + s.Course, y1 - s.Course * MathF.Floor(broken(x, z)));
                    bool bare = !r.Far && Roll(i, k, salt * 3 + 1) < s.Peeled;
                    f.Stand(i, k, foot, top, bare ? s.Filled : s.Dressed, Times(bare ? s.Core : s.Skin, 0.94f + (r.Near ? 0.1f * Roll(i, k, salt) : 0.03f)));
                }
            f.Draw(r);
            return f;
        }

        private static void StepPyramid(Relic r)
        {
            uint stone = DesertStone(r);
            int tiers = 5 + r.Seed % 3 - (r.Seed % 5 == 4 ? 1 : 0), salt = r.Seed * 61 + 11;
            float hx = 21, hz = 19, y = 0, high = r.Draw(30, 36) / tiers;
            float slumpX = r.Draw(-1, 1), slumpZ = r.Chance(0.5f) ? 1 : -1, slump = r.Draw(0.25f, 1);
            var s = new Stonework(stone, Times(stone, 0.9f), 0.62f) { Scale = 0.72f, Peeled = 0.16f };
            float ledge = 2.5f;
            for (int t = 0; t < tiers; t++)
            {
                float h = high * (1 - 0.05f * t), at = y;
                bool last = t == tiers - 1;
                float Broken(float x, float z)
                {
                    float corner = Smooth((MathF.Abs(x) / hx + MathF.Abs(z) / hz - 1.45f) / 0.5f);
                    float fall = Smooth(1 - Vector2.Distance(new(x, z), new(slumpX * hx, slumpZ * hz)) / (hx * 0.75f)) * slump;
                    return Grain(new(x * 0.35f, t, z * 0.35f), salt) * 3.2f + corner * 4 * Grain(new(x, t, z), salt) + fall * h / 0.62f * 0.75f + (last ? 2.5f * Roll((int)x, (int)z, salt) : 0);
                }
                float l = Math.Min(ledge, Math.Min(hx, hz) * 0.42f);
                Fabric step = Tier(r, hx, hz, at, at + h, l, 0.16f, r.Pick(0.95f, 2.6f, 16), s, last, salt + t, Broken, Math.Max(0, at - h * 1.02f));
                y += h;
                float next = l + 0.16f * h;
                // Sand and fallen stone lie in the angle of every step.
                if (r.Near && !last)
                    Strew(r, 12, KitMaterial.Plaster, stone, 0.6f, salt * 9 + t, (a, b) =>
                    {
                        float px = (a * 4 % 1 * 2 - 1) * (hx - next), out_ = next * (0.25f + 0.5f * b);
                        return (int)(a * 4) switch { 0 => new(px, hz - out_ - 0.5f), 1 => new(hx - out_ - 0.5f, px * hz / hx), 2 => new(px, -hz + out_ + 0.5f), _ => new(-hx + out_ + 0.5f, px * hz / hx) };
                    }, (px, pz) => step.Over(px / (1 - 0.16f * h / hx), pz / (1 - 0.16f * h / hz)));
                hx -= next;
                hz -= next;
            }
            float Heap(float x, float z)
            {
                float d = Math.Max(MathF.Abs(x) - 21, MathF.Abs(z) - 19);
                float fall = Smooth(1 - Vector2.Distance(new(x, z), new(slumpX * 21, slumpZ * 19)) / 15) * slump;
                return Math.Min(d + 5, 2.2f - d) * (0.35f + 1.3f * fall) * Grain(new(x * 0.2f, 1, z * 0.2f), salt) * 1.3f - 0.3f;
            }
            if (!r.Far) Rim(r, KitMaterial.Rubble, stone, 22.5f, 15, r.Pick(26, 10, 1), Heap);
            Strew(r, 34, KitMaterial.Plaster, stone, 1.0f, salt, (a, b) =>
            {
                float px = (a * 4 % 1 * 2 - 1) * 20, out_ = b * 1.8f;
                return (int)(a * 4) switch { 0 => new(px, 19 + out_), 1 => new(21 + out_ * 0.6f, px), 2 => new(px, -19 - out_), _ => new(-21 - out_ * 0.6f, px) };
            }, (x, z) => Math.Max(0, Heap(x, z)));
        }

        // ---- Pylon, hall ------------------------------------------------------------------------------

        /// <summary>The hollow moulding that crowns every wall of theirs, along the front and both ends of a block.</summary>
        /// <param name="stand">Whether it is still there, by x.</param>
        private static void Cavetto(Relic r, uint tint, float x0, float x1, float y, float hz, float high, float out_, Func<float, bool> stand)
        {
            Vector2[] section = r.Near ? [new(0, 0), new(0.18f, 0.06f), new(0.18f, 0.2f), new(0.08f, 0.26f), new(0.16f, 0.5f), new(0.42f, 0.74f), new(1, 0.86f), new(1, 1)]
                : [new(0, 0), new(0.12f, 0.3f), new(1, 0.86f), new(1, 1)];
            int n = r.Pick((int)MathF.Ceiling((x1 - x0) / 1.4f), 3, 1);
            for (int i = 0; i < n; i++)
            {
                float a = Between(x0, x1, i / (float)n), b = Between(x0, x1, (i + 1f) / n);
                if (!stand((a + b) / 2)) continue;
                bool left = i == 0 || !stand(a - (b - a) / 2), right = i == n - 1 || !stand(b + (b - a) / 2);
                // The outer ends turn the corner, the broken ones are cut off.
                float A(float o) => i == 0 ? a - o * out_ : a;
                float B(float o) => i == n - 1 ? b + o * out_ : b;
                foreach (int s in (ReadOnlySpan<int>)[1, -1])
                    for (int k = 0; k + 1 < section.Length; k++)
                    {
                        Vector2 p = section[k], q = section[k + 1];
                        Vector3 V(float x, Vector2 c) => new(x, y + c.Y * high, s * (hz + c.X * out_));
                        if (s > 0) r.Poly(KitMaterial.Plaster, tint, [V(A(p.X), p), V(B(p.X), p), V(B(q.X), q), V(A(q.X), q)]);
                        else r.Poly(KitMaterial.Plaster, tint, [V(B(p.X), p), V(A(p.X), p), V(A(q.X), q), V(B(q.X), q)]);
                    }
                for (int e = 0; e < 2; e++)
                {
                    if (!(e == 0 ? left : right)) continue;
                    bool corner = e == 0 ? i == 0 : i == n - 1;
                    for (int k = 0; k + 1 < section.Length; k++)
                    {
                        Vector2 p = section[k], q = section[k + 1];
                        float xp = e == 0 ? A(p.X) : B(p.X), xq = e == 0 ? A(q.X) : B(q.X);
                        Vector3 V(float x, Vector2 c, int s) => new(x, y + c.Y * high, s * (hz + c.X * out_));
                        if (!corner) { xp = xq = e == 0 ? a : b; }
                        if (e == 0) r.Poly(KitMaterial.Plaster, tint, [V(xp, p, -1), V(xp, p, 1), V(xq, q, 1), V(xq, q, -1)]);
                        else r.Poly(KitMaterial.Plaster, tint, [V(xp, p, 1), V(xp, p, -1), V(xq, q, -1), V(xq, q, 1)]);
                    }
                }
                r.Poly(KitMaterial.Plaster, Times(tint, 0.8f), [new(a, y, -hz), new(b, y, -hz), new(b, y, hz), new(a, y, hz)]);
                r.Poly(KitMaterial.Plaster, tint, [new(A(1), y + high, hz + out_), new(B(1), y + high, hz + out_), new(B(1), y + high, -hz - out_), new(A(1), y + high, -hz - out_)]);
            }
        }

        private static void Pylon(Relic r)
        {
            uint stone = DesertStone(r);
            int salt = r.Seed * 83 + 7, fallen = r.Chance(0.5f) ? 1 : -1;
            float high = r.Draw(14.5f, 18.5f), gate = r.Draw(3.0f, 3.6f), wide = 15.4f - gate / 2, deep = 3.6f, lean = r.Draw(0.085f, 0.11f), ruin = r.Draw(0.25f, 0.55f);
            var s = new Stonework(stone, Mix(stone, Rgb(0.9f, 0.7f, 0.5f), 0.4f), 0.62f) { Scale = 0.64f, Peeled = 0.5f, Thick = 0.9f };
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                bool broken = side == fallen;
                float mid = side * (gate / 2 + wide / 2), half = wide / 2;
                // The good tower has lost some of its crown; the other came down from its outer corner inwards.
                float Top(float x)
                {
                    float t = (x * side + half) / wide;
                    if (!broken) return high - (r.Seed % 3 == 0 ? 0 : Math.Max(0, 2.6f * (Wave(x * 0.5f, salt) - 0.45f)) + 3.4f * Smooth((t - 0.72f) / 0.3f));
                    return high * (ruin + (1 - ruin) * Smooth((0.62f - t) / 0.5f)) - 1.8f * Wave(x * 0.7f, salt + 3);
                }
                using (r.At(mid, 0, 0))
                {
                    Fabric f = Walling(r, -half, half, deep * 2, Top, s, [], salt + side, 1.0f);
                    if (r.Near) f.Wear = 0.03f;
                    f.Bend = p => new(p.X * (1 - lean * p.Y / half), p.Y, p.Z * (1 - lean * p.Y / deep));
                    f.Draw(r);
                    // Round mouldings up the corners and under the cornice.
                    float whole = Math.Min(Top(-side * half * 0.9f), Top(-side * half * 0.8f)) - 0.7f;
                    uint pale = Times(stone, 1.0f);
                    foreach (int c in (ReadOnlySpan<int>)[-1, 1])
                        foreach (int d in (ReadOnlySpan<int>)[1, -1])
                        {
                            if (r.Far) continue;
                            float up = Math.Min(Top(c * half * 0.95f), Top(c * half * 0.85f)) - 1.0f;
                            if (up < 2) continue;
                            r.Vine(KitMaterial.Plaster, pale, [f.Place(new(c * half, 0, d * deep)), f.Place(new(c * half, up, d * deep))], _ => 0.2f, r.Pick(8, 4, 3));
                        }
                    float shrinkX = 1 - lean * high / half, shrinkZ = 1 - lean * high / deep;
                    float crown = Course(high, s.Course);
                    Cavetto(r, pale, -half * shrinkX, half * shrinkX, crown - 0.4f, deep * shrinkZ - 0.02f, 1.5f, 0.75f, x => Top(x / shrinkX) > high - 0.75f);
                    // Slots for the flagpoles, and the king, cut into the wall larger than life.
                    if (!r.Far)
                        foreach (int d in (ReadOnlySpan<int>)[1, -1])
                            Reliefs(r, f, d, half, Math.Min(high * 0.72f, 11), Times(stone, 0.72f), salt + 20 * d + side, -side);
                }
            }
            // The gate between them: jambs, and over them a lintel if it has held.
            float head = high * 0.56f, zg = deep * 0.86f;
            bool lintel = r.Seed % 4 != 3;
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                float up = lintel || side != fallen ? head : head * 0.55f;
                var jamb = new Fabric(Strips(-0.75f, 0.75f, 0.8f, [], 1), Strips(-zg, zg, r.Pick(1.5f, 4, 8), [], 1)) { Wear = r.Near ? 0.05f : 0, Scale = 0.64f, Salt = salt + 40 + side };
                for (int i = 0; i < jamb.Across; i++)
                    for (int k = 0; k < jamb.Deep; k++) jamb.Stand(i, k, 0, Course(up - (lintel ? 0 : 1.5f * Roll(i, k, salt)), 0.62f), KitMaterial.Ashlar, Times(stone, 1.03f));
                using (r.At(side * (gate / 2 + 0.35f), 0, 0)) jamb.Draw(r);
            }
            if (lintel)
            {
                float y = Course(head, 0.62f), reach = gate / 2 + 1.14f;
                Hewn.Box(new(-reach, y - 0.02f, -zg - 0.05f), new(reach, y + 1.5f, zg + 0.05f)).Worn(salt, r.Near ? 2 : 0, 0).Draw(r, KitMaterial.Plaster, stone);
                Cavetto(r, Times(stone, 1.02f), 0.03f - reach, reach - 0.03f, y + 1.42f, zg, 1.1f, 0.5f, _ => true);
                if (r.Near) SunDisc(r, new(0, y + 1.98f, zg + 0.17f), 1.3f, Times(stone, 0.86f));
            }
            else if (!r.Far)
                Block(r, KitMaterial.Plaster, stone, new(fallen * 0.4f, -0.2f, zg + 1.0f), 4.2f, 1.1f, 1.3f, 0.35f, 0.1f, fallen * 0.12f, salt + 5);

            // It fell outwards and to the front.
            float Heap(float x, float z)
            {
                float dx = (x - fallen * 13.2f) / 5.8f, dz = (z - 1.2f) / 5.4f;
                return (1 - MathF.Sqrt(dx * dx + dz * dz)) * 4.6f * (1.1f - ruin) * (0.6f + 0.7f * Grain(new(x * 0.5f, 2, z * 0.5f), salt)) - 0.1f;
            }
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(stone, Rgb(0.95f, 0.8f, 0.6f), 0.5f), fallen > 0 ? 6.5f : -16.8f, fallen > 0 ? 16.8f : -6.5f, -5.2f, 6.2f, r.Pick(15, 6, 1), r.Pick(15, 6, 1), Heap);
            Strew(r, 34, KitMaterial.Plaster, stone, 0.95f, salt, (a, b) =>
            {
                float t = MathF.Tau * a, d = 0.35f + 0.75f * b;
                return new(Math.Clamp(fallen * 12.4f + MathF.Sin(t) * 5 * d, -16.4f, 16.4f), Math.Clamp(1.4f + MathF.Cos(t) * 5 * d, -5, 5.6f));
            }, (x, z) => Math.Max(0, Heap(x, z)));
        }

        /// <summary>A disc with wings, over the gate.</summary>
        private static void SunDisc(Relic r, Vector3 at, float half, uint tint)
        {
            var disc = new Vector2[10];
            for (int i = 0; i < disc.Length; i++) disc[i] = new Vector2(MathF.Cos(MathF.Tau * i / 10), MathF.Sin(MathF.Tau * i / 10)) * 0.24f;
            using (r.Within(Matrix4x4.CreateRotationX(0.42f) * Matrix4x4.CreateTranslation(at)))
            {
                Hewn.Plate(disc, 0.22f).Draw(r, KitMaterial.Plaster, tint);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    Vector2[] wing = [new(0.2f, -0.12f), new(half * 0.7f, -0.16f), new(half, 0.02f), new(half * 0.9f, 0.14f), new(0.2f, 0.16f)];
                    if (s < 0) { for (int i = 0; i < wing.Length; i++) wing[i].X = -wing[i].X; Array.Reverse(wing); }
                    Hewn.Plate(wing, 0.13f).Draw(r, KitMaterial.Plaster, Times(tint, 0.95f));
                }
            }
        }

        /// <summary>
        /// Figures in sunk relief: seen from any distance, a flat shape a shade darker than its wall. A king
        /// strides to the gate, before him a god, and over them run bands of writing.
        /// </summary>
        private static void Reliefs(Relic r, Fabric f, int side, float half, float high, uint tint, int salt, int towards)
        {
            float face = side * f.Z[^1];
            int layer = 0;
            void Shape(ReadOnlySpan<Vector2> outline, Vector2 at, float size, float shade, bool flip)
            {
                Span<Vector3> c = stackalloc Vector3[outline.Length];
                Vector2 mid = Vector2.Zero;
                for (int i = 0; i < outline.Length; i++)
                {
                    Vector2 p = outline[i];
                    if (flip) p.X = -p.X;
                    p = at + p * size;
                    mid += p / outline.Length;
                    float touch = f.Touch(p.X, p.Y, side);
                    if (float.IsNaN(touch) || MathF.Abs(touch - face) > 0.05f || p.X < f.X[0] + 0.3f || p.X > f.X[^1] - 0.3f) return;
                    c[flip != side < 0 ? outline.Length - 1 - i : i] = f.Place(new(p.X, p.Y, face + side * 0.065f));
                }
                for (int i = 0; i < c.Length; i++) c[i].Z += side * 0.003f * (layer % 12);
                layer++;
                r.Poly(KitMaterial.Plaster, Times(tint, shade), c);
            }
            void Figure(float x, float size, bool flip, bool god)
            {
                Vector2 at = new(x, 1.3f);
                // Legs, kilt, chest, arms and head as the old draughtsmen set them: from the side, but the chest from the front.
                Shape([new(-0.02f, 0), new(0.16f, 0), new(0.16f, 0.03f), new(0.07f, 0.06f), new(-0.02f, 0.06f)], at, size, 0.95f, flip);
                Shape([new(-0.02f, 0.05f), new(0.07f, 0.05f), new(0.085f, 0.15f), new(0.06f, 0.28f), new(-0.02f, 0.28f)], at, size, 0.95f, flip);
                Shape([new(-0.22f, 0), new(-0.04f, 0), new(-0.04f, 0.03f), new(-0.13f, 0.06f), new(-0.22f, 0.06f)], at, size, 0.95f, flip);
                Shape([new(-0.22f, 0.05f), new(-0.13f, 0.05f), new(-0.05f, 0.28f), new(-0.12f, 0.28f), new(-0.2f, 0.16f)], at, size, 0.95f, flip);
                Shape([new(-0.13f, 0.26f), new(0.10f, 0.25f), new(0.05f, 0.47f), new(-0.06f, 0.47f)], at, size, 1.06f, flip);
                Shape([new(-0.055f, 0.47f), new(0.045f, 0.47f), new(0.13f, 0.72f), new(-0.13f, 0.72f)], at, size, 0.98f, flip);
                if (god) Shape([new(0.10f, 0.62f), new(0.28f, 0.52f), new(0.29f, 0.56f), new(0.12f, 0.70f)], at, size, 0.98f, flip);
                else Shape([new(-0.15f, 0.70f), new(-0.10f, 0.66f), new(-0.22f, 0.92f), new(-0.27f, 0.91f)], at, size, 0.98f, flip);
                Shape([new(-0.05f, 0.735f), new(0.04f, 0.735f), new(0.055f, 0.80f), new(0.03f, 0.86f), new(-0.055f, 0.86f)], at, size, 0.95f, flip);
                if (god) Shape([new(-0.05f, 0.87f), new(0.02f, 0.87f), new(0.05f, 1.06f), new(-0.04f, 1.08f)], at, size, 1.05f, flip);
                else Shape([new(-0.06f, 0.87f), new(0.05f, 0.865f), new(0.02f, 0.95f), new(-0.03f, 1.05f), new(-0.08f, 0.96f)], at, size, 1.05f, flip);
                if (god) Shape([new(0.275f, 0), new(0.295f, 0), new(0.295f, 0.8f), new(0.275f, 0.8f)], at, size, 0.95f, flip);
            }
            bool left = towards < 0;
            float size = high * 0.62f;
            Figure(-towards * half * 0.28f, size, left, false);
            Figure(towards * half * 0.38f, size * 0.92f, !left, true);
            if (!r.Near) return;
            for (int row = 0; row < 2; row++)
            {
                float y = high * (0.86f + 0.115f * row);
                for (int i = 0; i < 16; i++)
                {
                    float x = Between(-half * 0.78f, half * 0.78f, i / 15f);
                    int sign = (int)(Roll(salt, row, i) * 5);
                    ReadOnlySpan<Vector2> glyph = sign switch
                    {
                        0 => [new(-0.3f, 0), new(0.3f, 0), new(0.3f, 0.12f), new(-0.3f, 0.12f)],
                        1 => [new(-0.08f, 0), new(0.08f, 0), new(0.2f, 0.5f), new(0, 0.7f), new(-0.2f, 0.5f)],
                        2 => [new(-0.3f, 0.2f), new(-0.05f, 0.05f), new(0.3f, 0.15f), new(0.12f, 0.5f), new(-0.12f, 0.55f)],
                        3 => [new(-0.22f, 0.1f), new(0, 0), new(0.22f, 0.1f), new(0.25f, 0.35f), new(0, 0.5f), new(-0.25f, 0.35f)],
                        _ => [new(-0.06f, 0), new(0.06f, 0), new(0.06f, 0.7f), new(-0.06f, 0.7f)]
                    };
                    Shape(glyph, new(x, y), 1.05f, 0.95f, false);
                }
            }
        }

        /// <summary>
        /// A column made like a bundle of papyrus, in drums that have shifted on each other. Its foot is at
        /// the origin.
        /// </summary>
        /// <param name="stands">How much of it still stands; above its height it is whole and has its capital.</param>
        private static void Papyrus(Relic r, uint stone, float radius, float height, float stands, bool open, int salt)
        {
            int sides = r.Pick(open ? 12 : 16, 6, 4);
            bool whole = stands >= height;
            float capital = radius * (open ? 2.2f : 2.6f), shaft = height - capital - radius * 0.8f, up = whole ? shaft : Math.Min(stands, shaft);
            float Wide(float y) => radius * (0.86f + 0.14f * Smooth(y / 0.9f) - 0.13f * y / height);
            if (r.Far)
            {
                r.Turn(KitMaterial.Plaster, stone, sides, [new(radius, 0), new(radius * (!whole ? 0.92f : open ? 1.3f : 0.96f), whole ? height : up)]);
                return;
            }
            r.Turn(KitMaterial.Plaster, Times(stone, 0.95f), Math.Min(sides, 10), [new(radius * 1.38f, 0), new(radius * 1.32f, 0.42f)]);
            int drums = r.Pick(Math.Max(1, (int)MathF.Round(up / 2.2f)), 1, 1);
            Func<float, float>? ribs = open || !r.Near ? null : a => 1 + 0.055f * MathF.Abs(MathF.Cos(a * 4)) - 0.03f;
            for (int i = 0; i < drums; i++)
            {
                float a = 0.42f + (up - 0.42f) * i / drums, b = 0.42f + (up - 0.42f) * (i + 1) / drums;
                // Earthquakes have walked the drums out of line.
                float shift = r.Near ? 0.06f * radius * i / drums : 0;
                using (r.At((Roll(salt, i, 1) - 0.5f) * 2 * shift, 0, (Roll(salt, i, 2) - 0.5f) * 2 * shift, (Roll(salt, i, 3) - 0.5f) * 0.12f))
                {
                    float gap = r.Near ? 0.035f : 0;
                    bool top = i == drums - 1 && !whole;
                    uint tint = Times(stone, 0.92f + 0.13f * Roll(salt, i, 4));
                    if (r.Near) r.Turn(KitMaterial.Plaster, tint, sides, [new(Wide(a) - gap, a), new(Wide(a), a + 0.05f), new(Wide(b), b)], ribs, top ? Math.Min(0.9f, (b - a) * 0.7f) : 0);
                    else r.Turn(KitMaterial.Plaster, tint, sides, [new(Wide(a), a), new(Wide(b), b)], null, top ? 0.6f : 0);
                }
            }
            if (whole) using (r.At(0, up, 0)) PapyrusHead(r, stone, radius * 0.87f, capital, radius * 0.8f, open, sides);
        }

        /// <summary>The capital alone, foot at the origin: it is as often on the ground as on its column.</summary>
        private static void PapyrusHead(Relic r, uint stone, float neck, float high, float abacus, bool open, int sides)
        {
            uint tint = Times(stone, 1.03f);
            if (open)
                r.Turn(KitMaterial.Plaster, tint, sides, r.Near
                    ? [new(neck * 1.04f, 0), new(neck * 1.10f, high * 0.10f), new(neck * 1.04f, high * 0.2f), new(neck * 1.14f, high * 0.42f), new(neck * 1.42f, high * 0.72f), new(neck * 1.92f, high * 0.93f), new(neck * 1.9f, high)]
                    : [new(neck * 1.04f, 0), new(neck * 1.25f, high * 0.55f), new(neck * 1.9f, high)], r.Near ? a => 1 + 0.025f * MathF.Cos(a * 7) : null, 0, true, true);
            else
                r.Turn(KitMaterial.Plaster, tint, sides, r.Near
                    ? [new(neck * 1.02f, 0), new(neck * 1.24f, high * 0.16f), new(neck * 1.26f, high * 0.3f), new(neck * 1.12f, high * 0.7f), new(neck * 0.96f, high)]
                    : [new(neck * 1.02f, 0), new(neck * 1.25f, high * 0.25f), new(neck * 0.96f, high)], r.Near ? a => 1 + 0.06f * MathF.Abs(MathF.Cos(a * 4)) - 0.03f : null, 0, true, true);
            float w = neck * (open ? 2.0f : 1.9f);
            using (r.At(0, high - 0.01f, 0)) Hewn.Block(w, abacus, w).Draw(r, KitMaterial.Plaster, Times(stone, 0.97f));
        }

        /// <summary>A column that has come down: its drums in a row, each rolled a little out of line.</summary>
        /// <param name="turn">Which way it fell.</param>
        private static void Toppled(Relic r, uint stone, Vector2 at, float turn, float radius, int drums, float drum, int salt, Action? head = null, Func<float, float>? flute = null, int sides = 12, KitMaterial material = KitMaterial.Plaster)
        {
            if (r.Far) return;
            float along = 0;
            for (int i = 0; i < drums; i++)
            {
                float l = drum * Between(0.8f, 1.15f, Roll(salt, i, 11)), rad = radius * (1 - 0.02f * i), off = (Roll(salt, i, 12) - 0.5f) * 0.5f * radius;
                Vector2 way = new(MathF.Sin(turn), MathF.Cos(turn)), p = at + way * (along + l / 2) + new Vector2(way.Y, -way.X) * off;
                using (r.Within(Matrix4x4.CreateTranslation(0, -l / 2, 0) * Matrix4x4.CreateRotationY(Roll(salt, i, 13) * 6) * Matrix4x4.CreateRotationX(MathF.PI / 2 + (Roll(salt, i, 14) - 0.5f) * 0.12f)
                                * Matrix4x4.CreateRotationY(turn + (Roll(salt, i, 15) - 0.5f) * 0.35f) * Matrix4x4.CreateTranslation(p.X, rad * Between(0.72f, 0.9f, Roll(salt, i, 16)), p.Y)))
                    r.Turn(material, Times(stone, 0.92f + 0.14f * Roll(salt, i, 17)), r.Pick(sides, 7, 5), [new(rad, 0), new(rad * 0.99f, l)], flute, i == drums - 1 ? l * 0.35f : l * 0.08f, false, true);
                along += l + radius * Between(0.05f, 0.5f, Roll(salt, i, 18));
            }
            if (head == null) return;
            Vector2 w2 = new(MathF.Sin(turn), MathF.Cos(turn)), h = at + w2 * (along + radius);
            using (r.Within(Matrix4x4.CreateRotationX(MathF.PI / 2 + 0.25f) * Matrix4x4.CreateRotationY(turn + 0.4f) * Matrix4x4.CreateTranslation(h.X, radius * 1.05f, h.Y))) head();
        }

        private static void ColumnHall(Relic r)
        {
            uint stone = DesertStone(r);
            int salt = r.Seed * 71 + 3, rows = 7;
            bool open = r.Seed % 2 == 0;
            float big = r.Draw(1.05f, 1.2f), tall = r.Draw(10.8f, 12), low = r.Draw(7.4f, 8.2f), small = 0.82f, gap = 4.45f;
            float ruinX = r.Chance(0.5f) ? 1 : -1, ruinZ = r.Draw(-1, 1), spread = r.Draw(0.7f, 1.15f);
            float[] lanes = [-7.6f, -2.9f, 2.9f, 7.6f];
            float Z(int j) => (j - (rows - 1) / 2f) * gap;

            // The floor, with the sand coming through where slabs are gone.
            var floor = new Fabric(Strips(-12.2f, 12.2f, r.Pick(2.4f, 5, 26), [], 1), Strips(-16.1f, 16.1f, r.Pick(2.5f, 6, 34), [], 1)) { Scale = 0.6f, Wear = r.Near ? 0.05f : 0, Salt = salt };
            for (int i = 0; i < floor.Across; i++)
                for (int k = 0; k < floor.Deep; k++)
                    if (r.Far || Grain(new(i * 0.45f, 0, k * 0.45f), salt) < 0.68f) floor.Stand(i, k, 0, 0.22f, KitMaterial.Ashlar, Times(stone, 0.9f + 0.08f * Roll(i, k, salt)));
            floor.Draw(r);

            // Whole, broken, or a stump: worst about one place.
            var up = new float[lanes.Length, rows];
            for (int i = 0; i < lanes.Length; i++)
                for (int j = 0; j < rows; j++)
                {
                    float harm = 1.15f - Vector2.Distance(new(lanes[i] / 9, Z(j) / 15), new(ruinX, ruinZ)) / spread + (Roll(i, j, salt) - 0.5f) * 0.75f;
                    bool nave = i is 1 or 2;
                    float whole = nave ? tall : low;
                    up[i, j] = harm < 0.28f ? whole : harm > 0.95f ? 0.5f + Roll(i, j, salt + 1) : whole * Between(0.75f, 0.25f, (harm - 0.28f) / 0.67f);
                }
            for (int i = 0; i < lanes.Length; i++)
            {
                bool nave = i is 1 or 2;
                float whole = nave ? tall : low, rad = nave ? big : small;
                for (int j = 0; j < rows; j++)
                {
                    if (r.Far && up[i, j] < 6) continue;
                    using (r.At(lanes[i], 0.2f, Z(j), Roll(i, j, salt + 2))) Papyrus(r, stone, rad, whole, up[i, j], nave && open || !nave && !open && r.Seed % 3 == 0, salt * 50 + i * 10 + j);
                    if (up[i, j] < whole * 0.5f && Roll(i, j, salt + 5) < 0.62f)
                    {
                        float way = Roll(i, j, salt + 3) * MathF.Tau;
                        if (MathF.Abs(lanes[i] + MathF.Sin(way) * 6) > 11) way = -way;
                        bool nv = nave && open;
                        Toppled(r, stone, new(lanes[i] + MathF.Sin(way) * rad * 1.8f, Z(j) + MathF.Cos(way) * rad * 1.8f), way, rad * 0.95f, r.Near ? 2 + (int)(Roll(i, j, salt + 4) * 2) : 1, 1.5f, salt * 60 + i * 10 + j,
                                Roll(i, j, salt + 6) < 0.6f ? () => PapyrusHead(r, stone, rad * 0.87f, rad * 2.2f, rad * 0.8f, nv, r.Pick(12, 7, 5)) : null, null, 12);
                    }
                }
                // The beams along each row, wherever two neighbours still carry one.
                for (int j = 0; j + 1 < rows; j++)
                {
                    bool Lies(int j) => j >= 0 && j + 1 < rows && up[i, j] >= whole && up[i, j + 1] >= whole && Roll(i, j, salt + 7) >= 0.14f;
                    if (!Lies(j)) continue;
                    float y = whole + 0.18f, h = nave ? 1.35f : 1.0f;
                    if (r.Far)
                    {
                        // From far off the row is one beam.
                        int first = j;
                        while (Lies(j + 1)) j++;
                        using (r.At(lanes[i], y, (Z(first) + Z(j + 1)) / 2)) Hewn.Block(rad * 1.5f, h, gap * (j + 1 - first)).Draw(r, KitMaterial.Plaster, stone);
                        continue;
                    }
                    using (r.At(lanes[i], y, (Z(j) + Z(j + 1)) / 2))
                        Hewn.Block(rad * 1.5f, h, gap - (r.Near ? 0.05f : 0)).Worn(salt + i * 9 + j, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, Times(stone, 0.96f + 0.06f * Roll(i, j, 9)), 1, salt + i * 7 + j);
                }
            }
            // A few of the roof slabs across the nave, and one hanging.
            for (int j = 0; j + 1 < rows && !r.Far; j++)
            {
                if (up[1, j] < tall || up[2, j] < tall || up[1, j + 1] < tall || up[2, j + 1] < tall || Roll(j, salt, 8) < 0.35f) continue;
                for (int n = 0; n < r.Pick(2, 1, 0); n++)
                    using (r.At(0, tall + 0.18f + 1.34f, Z(j) + gap * (r.Near ? 0.28f + 0.46f * n : 0.5f)))
                        Hewn.Block(2 * 2.9f + 1.5f, 0.6f, r.Near ? 1.9f : 3.8f).Worn(salt + 31 * j + n, 1, 0).Draw(r, KitMaterial.Plaster, Times(stone, 0.93f), 1, salt + j);
            }

            // The walls round it: the sides broken down to a few courses, the gate wall higher.
            var s = new Stonework(stone, Times(stone, 0.92f), 0.62f) { Scale = 0.64f, Thick = 0.42f, Peeled = 0.4f, Great = true };
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                float Top(float x)
                {
                    float z = -side * x, harm = Smooth(1.3f - Vector2.Distance(new(side * 1.3f, z / 15), new(ruinX, ruinZ)) / spread);
                    return 0.6f + (low + 0.6f) * Math.Clamp(1.05f - harm - 0.75f * Wave(z * 0.23f, salt + side) - 0.15f * Wave(z * 0.9f, salt + 6 * side), 0, 1);
                }
                using (r.At(side * 12.0f, 0, 0, side * MathF.PI / 2)) Walling(r, -16.15f, 16.15f, 1.25f, Top, s, [], salt + 11 * side, 1.0f).Draw(r);
            }
            foreach (int end in (ReadOnlySpan<int>)[1, -1])
            {
                float door = 3.0f, up1 = end > 0 ? r.Draw(5, 8) : r.Draw(6, 9);
                float Top(float x) => 0.8f + up1 * Math.Clamp(1.25f - MathF.Abs(MathF.Abs(x) - 2.4f) / 9.5f - 0.5f * Wave(x * 0.35f, salt + end) - (x * end * ruinX > 3 ? 0.4f : 0), 0, 1);
                using (r.At(0, 0, end * 16.0f, end > 0 ? 0 : MathF.PI))
                    Walling(r, -11.44f, 11.44f, 1.4f, Top, s, [new Hole(0, 0, door, 20, Crown.Flat)], salt + 21 * end, 1.0f).Draw(r);
            }
            Strew(r, 26, KitMaterial.Plaster, stone, 0.8f, salt, (a, b) => new(ruinX * (2 + a * 9.4f), Math.Clamp(ruinZ * 13 + (b - 0.5f) * 20, -15, 15)), (_, _) => 0.2f);
        }

        // ---- Statues ----------------------------------------------------------------------------------

        /// <summary>
        /// A king's head as they carved it: broad and calm, the eyes wide open, the cloth falling behind the
        /// ears on to the shoulders. The unit is the height of the face from chin to brow band.
        /// </summary>
        private static void KingsHead(Clay c, Vector3 at, float s, bool nose, bool beard, bool cloth, bool ears = true)
        {
            void B(float x, float y, float z, float rx, float ry, float rz, float blend, bool away = false, float yaw = 0) =>
                c.Ball(at.X + x * s, at.Y + y * s, at.Z + z * s, rx * s, ry * s, rz * s, blend * s, away, yaw);
            Vector3 V(float x, float y, float z) => at + new Vector3(x, y, z) * s;
            bool mirror = c.Mirror;
            c.Mirror = false;
            B(0, 0.12f, -0.22f, 0.43f, 0.50f, 0.48f, 0.05f);
            B(0, 0.00f, 0.03f, 0.375f, 0.50f, 0.37f, 0.08f);
            B(0, -0.33f, 0.13f, 0.26f, 0.18f, 0.24f, 0.10f);
            B(0, -0.43f, 0.27f, 0.12f, 0.085f, 0.09f, 0.08f);
            c.Mirror = true;
            B(0.20f, -0.10f, 0.24f, 0.15f, 0.16f, 0.12f, 0.09f);
            // Brow, the eye under it in its hollow, and the lid drawn out towards the temple.
            c.Limb(V(0.04f, 0.19f, 0.385f), V(0.17f, 0.215f, 0.36f), 0.036f * s, 0.034f * s, 0.04f * s);
            c.Limb(V(0.17f, 0.215f, 0.36f), V(0.31f, 0.155f, 0.26f), 0.034f * s, 0.022f * s, 0.03f * s);
            B(0.165f, 0.085f, 0.415f, 0.12f, 0.075f, 0.085f, 0.04f, true, 0.35f);
            B(0.165f, 0.080f, 0.305f, 0.095f, 0.058f, 0.068f, 0.008f, false, 0.4f);
            c.Limb(V(0.065f, 0.085f, 0.365f), V(0.165f, 0.142f, 0.368f), 0.016f * s, 0.02f * s, 0.01f * s);
            c.Limb(V(0.165f, 0.142f, 0.368f), V(0.32f, 0.075f, 0.26f), 0.02f * s, 0.018f * s, 0.01f * s);
            c.Limb(V(0.075f, 0.055f, 0.36f), V(0.25f, 0.045f, 0.32f), 0.014f * s, 0.014f * s, 0.012f * s);
            // The mouth, its corners a little up.
            c.Limb(V(0, -0.244f, 0.405f), V(0.125f, -0.250f, 0.335f), 0.036f * s, 0.018f * s, 0.015f * s);
            c.Limb(V(0, -0.312f, 0.395f), V(0.105f, -0.292f, 0.335f), 0.040f * s, 0.018f * s, 0.015f * s);
            c.Limb(V(0, -0.278f, 0.445f), V(0.15f, -0.268f, 0.355f), 0.012f * s, 0.010f * s, 0.012f * s, true);
            if (ears) B(0.41f, 0.03f, 0.02f, 0.05f, 0.14f, 0.085f, 0.03f, false, -0.5f);
            if (cloth)
            {
                // It flares from the temples and rests on the shoulders; two ends fall over the chest.
                c.Slab(at.X + 0.44f * s, at.Y - 0.10f * s, at.Z - 0.22f * s, 0.19f * s, 0.50f * s, 0.15f * s, 0.08f * s, 0.10f * s, false, 0, 0, 0.36f);
                c.Slab(at.X + 0.37f * s, at.Y - 0.80f * s, at.Z + 0.02f * s, 0.155f * s, 0.42f * s, 0.12f * s, 0.05f * s, 0.05f * s, false, 0, -0.12f);
                // Its pleats.
                for (int i = 0; i < 6; i++) c.Limb(V(0.24f, -0.52f - 0.12f * i, 0.18f - 0.014f * i), V(0.54f, -0.52f - 0.12f * i, 0.18f - 0.014f * i), 0.018f * s, 0.018f * s, 0.02f * s, true);
            }
            c.Mirror = false;
            if (nose)
            {
                c.Limb(V(0, 0.15f, 0.375f), V(0, -0.115f, 0.47f), 0.042f * s, 0.06f * s, 0.05f * s);
                B(0, -0.135f, 0.42f, 0.10f, 0.045f, 0.06f, 0.03f);
            }
            // Where it was knocked off, a scar.
            else B(0, -0.03f, 0.47f, 0.085f, 0.15f, 0.075f, 0.03f, true);
            if (cloth)
            {
                B(0, 0.24f, -0.17f, 0.485f, 0.44f, 0.50f, 0.03f);
                B(0, 0.33f, -0.16f, 0.52f, 0.075f, 0.54f, 0.02f);
                c.Limb(V(0, 0.34f, 0.35f), V(0, 0.52f, 0.36f), 0.05f * s, 0.04f * s, 0.03f * s);
                c.Limb(V(0, 0.52f, 0.36f), V(0, 0.60f, 0.27f), 0.045f * s, 0.03f * s, 0.02f * s);
            }
            if (beard) c.Limb(V(0, -0.46f, 0.24f), V(0, -1.05f, 0.27f), 0.085f * s, 0.11f * s, 0.03f * s);
            c.Mirror = mirror;
        }

        /// <summary>
        /// The head is a stone of its own, for a face needs a far finer net than the lap of the same king.
        /// </summary>
        private static void DrawHead(Relic r, uint stone, Vector3 at, float s, bool nose, bool beard, bool crown, Func<Vector3, float>? weather, Func<Vector3, float>? broken, int most)
        {
            if (r.Far)
            {
                // With so few triangles a head comes out clearer from the chisel than from the hand.
                using (r.Within(Matrix4x4.CreateScale(s) * Matrix4x4.CreateTranslation(at)))
                {
                    using (r.At(0, 0, -0.26f))
                    {
                        Hewn.Taper(1.36f, 0.62f, 1.0f, 0.72f, -0.95f, 0.22f).Without(Vector3.UnitY).Draw(r, KitMaterial.Plaster, stone);
                        Hewn.Taper(1.0f, 0.72f, 0.5f, 0.4f, 0.22f, 0.68f).Without(-Vector3.UnitY).Draw(r, KitMaterial.Plaster, stone);
                    }
                    Hewn.Box(new(-0.34f, -0.52f, 0), new(0.34f, 0.32f, 0.42f)).Cut(new(0, -0.7f, 0.7f), 0.53f).Without(-Vector3.UnitZ).Draw(r, KitMaterial.Plaster, stone);
                    if (beard) Hewn.Box(new(-0.1f, -1.05f, 0), new(0.1f, -0.5f, 0.36f)).Without(-Vector3.UnitZ).Draw(r, KitMaterial.Plaster, stone);
                    if (crown) using (r.At(0, 0, -0.18f)) r.Turn(KitMaterial.Plaster, stone, 6, [new(0.52f, 0.3f), new(0.57f, 1.15f), new(0.40f, 1.36f), new(0.18f, 1.9f)]);
                }
                return;
            }
            var c = new Clay { Weather = weather, Break = broken };
            KingsHead(c, at, s, nose, beard, true);
            Vector3 V(float x, float y, float z) => at + new Vector3(x, y, z) * s;
            c.Limb(V(0, -1.0f, -0.2f), V(0, -0.3f, -0.1f), 0.40f * s, 0.33f * s, 0.08f * s);
            if (crown)
            {
                c.Limb(V(0, 0.44f, -0.16f), V(0, 1.15f, -0.23f), 0.49f * s, 0.56f * s, 0.04f * s);
                c.Limb(V(0, 1.05f, -0.23f), V(0, 1.89f, -0.27f), 0.41f * s, 0.20f * s, 0.06f * s);
            }
            c.Draw(r, KitMaterial.Plaster, stone, V(-0.8f, -1.35f, -0.9f), V(0.8f, crown ? 2.2f : 0.8f, 0.8f), r.Pick(0.034f, 0.08f, 0.17f) * s, most,
                   p => p.Z > at.Z + 0.12f * s && MathF.Abs(p.Y - at.Y) < 0.55f * s ? 6 : 1, 40);
        }

        /// <summary>
        /// A seated king about ten units high, hands on his knees, looking over the land. Foot of the plinth
        /// at y = 0, looking to +z.
        /// </summary>
        private static void SeatedKing(Clay c)
        {
            c.Mirror = false;
            c.Slab(0, 0.3f, 0.1f, 2.35f, 0.6f, 3.3f, 0.06f, 0);
            // The throne with its low back, and the slab the figure leans against.
            c.Slab(0, 2.45f, -1.05f, 1.80f, 1.75f, 1.75f, 0.06f, 0.02f);
            c.Slab(0, 4.55f, -2.45f, 1.80f, 0.55f, 0.35f, 0.06f, 0.02f);
            c.Slab(0, 5.6f, -2.35f, 0.95f, 2.9f, 0.42f, 0.06f, 0.05f);
            c.Slab(0, 2.5f, 1.2f, 0.85f, 1.7f, 0.62f, 0.05f, 0.04f);
            // Kilt, from hip to knee, its pleated apron hanging between the knees.
            c.Slab(0, 4.62f, 0.25f, 1.36f, 0.44f, 1.75f, 0.36f, 0.12f);
            c.Slab(0, 3.55f, 1.98f, 0.40f, 1.05f, 0.14f, 0.06f, 0.05f, taper: 0.25f);
            c.Ball(0, 5.15f, -0.95f, 1.22f, 0.85f, 0.95f, 0.3f);
            c.Ball(0, 6.0f, -1.0f, 1.02f, 1.1f, 0.72f, 0.35f);
            c.Ball(0, 6.85f, -1.02f, 1.42f, 0.85f, 0.80f, 0.35f);
            // Belt and broad collar.
            c.Ball(0, 5.42f, -0.93f, 1.17f, 0.13f, 0.88f, 0.03f);
            c.Limb(new(0, 7.3f, -0.95f), new(0, 8.0f, -0.80f), 0.56f, 0.48f, 0.2f);
            c.Mirror = true;
            c.Limb(new(0.74f, 4.55f, -0.8f), new(0.72f, 4.40f, 1.85f), 0.70f, 0.60f, 0.12f);
            c.Limb(new(0.72f, 4.25f, 1.95f), new(0.68f, 1.35f, 1.98f), 0.56f, 0.36f, 0.10f);
            c.Ball(0.72f, 3.2f, 1.78f, 0.50f, 0.95f, 0.52f, 0.2f);
            c.Ball(0.72f, 4.42f, 2.28f, 0.44f, 0.42f, 0.28f, 0.15f);
            c.Slab(0.70f, 1.12f, 2.65f, 0.40f, 0.25f, 0.78f, 0.2f, 0.12f);
            c.Ball(0.62f, 6.98f, -0.42f, 0.62f, 0.42f, 0.32f, 0.2f);
            c.Ball(1.50f, 7.22f, -1.0f, 0.52f, 0.48f, 0.55f, 0.25f);
            c.Limb(new(1.66f, 7.1f, -1.0f), new(1.68f, 5.45f, -0.60f), 0.45f, 0.37f, 0.10f);
            c.Limb(new(1.66f, 5.38f, -0.55f), new(0.95f, 5.10f, 1.35f), 0.37f, 0.26f, 0.08f);
            c.Slab(0.84f, 5.06f, 1.78f, 0.29f, 0.12f, 0.50f, 0.10f, 0.08f);
            c.Mirror = false;
        }

        /// <summary>The same king for the distance, of a few plain blocks.</summary>
        /// <param name="cut">Breaks a part of him; the arm on the right is gone with it if it is not <paramref name="whole"/>.</param>
        private static void HewnKing(Relic r, uint stone, bool whole, Func<Hewn, Hewn> cut)
        {
            void Part(Hewn h) => cut(h).Draw(r, KitMaterial.Plaster, stone);
            Hewn Box(float x0, float y0, float z0, float x1, float y1, float z1) => Hewn.Box(new(x0, y0, z0), new(x1, y1, z1)).Without(-Vector3.UnitY);
            Hewn.Box(new(-2.35f, 0, -3.2f), new(2.35f, 0.9f, 3.4f)).Without(-Vector3.UnitY).Draw(r, KitMaterial.Plaster, stone);
            Part(Box(-1.8f, 0.8f, -2.8f, 1.8f, 4.2f, 0.72f));
            Part(Box(-1.76f, 4.1f, -2.78f, 1.76f, 5.1f, -2.1f));
            Part(Box(-0.95f, 4.1f, -2.76f, 0.95f, 8.5f, -1.93f));
            Part(Hewn.Box(new(-1.34f, 4.05f, -1), new(1.34f, 5.05f, 2.5f)).Cut(new(0, 0.8f, 1), 0.8f * 4.8f + 2.45f));
            foreach (int e in (ReadOnlySpan<int>)[-1, 1])
            {
                using (r.At(0, 0, 1.95f)) Part(Hewn.Taper(0.78f, 0.8f, 1.12f, 1.1f, 0.8f, 4.1f).Without(-Vector3.UnitY).Without(Vector3.UnitY).Moved(e * 0.7f));
                Part(Box(e * 0.7f - 0.38f, 0.85f, 2.2f, e * 0.7f + 0.38f, 1.35f, 3.38f).Without(-Vector3.UnitZ));
                if (e > 0 && !whole) continue;
                Part(Hewn.Box(new(e * 1.66f - 0.42f, 5.12f, -1.45f), new(e * 1.66f + 0.42f, 7.5f, -0.5f)));
                Part(Hewn.Plate(e > 0 ? [new(1.3f, 5.1f), new(2.02f, 5.1f), new(2.02f, 5.7f), new(1.3f, 5.7f)] : [new(-2.02f, 5.1f), new(-1.3f, 5.1f), new(-1.3f, 5.7f), new(-2.02f, 5.7f)], 2.4f).Moved(0, 0, 0.5f).Leaning(-e * 0.42f));
            }
            using (r.At(0, 0, -1))
            {
                Part(Hewn.Taper(1.8f, 1.5f, 2.7f, 1.5f, 4.15f, 7.2f).Without(-Vector3.UnitY).Without(Vector3.UnitY));
                Part(Hewn.Taper(2.7f, 1.5f, 1.3f, 1.0f, 7.2f, 7.95f).Without(-Vector3.UnitY));
            }
        }

        /// <summary>Where on him his head sits, and how large it is.</summary>
        private static readonly Vector3 KingsNeck = new(0, 8.72f, -0.62f);

        private static void Colossus(Relic r)
        {
            uint stone = DesertStone(r);
            int kind = r.Seed % 5, salt = r.Seed * 43 + 1;
            float scale = r.Draw(1.12f, 1.22f);
            var c = new Clay();
            bool head = kind is 0 or 3 or 2;
            SeatedKing(c);
            float tilt = r.Draw(-0.35f, 0.35f);
            // Joints between the courses it was built up from, wind-worn faces, and what has split off.
            c.Weather = p => 0.05f * (Grain(p * 1.1f, salt) - 0.4f) + 0.10f * MathF.Max(0, Grain(p * new Vector3(0.6f, 1.6f, 0.6f), salt + 1) - 0.62f);
            c.Break = kind switch
            {
                1 => p => p.Y - 7.75f - tilt * p.X + 0.5f * (Grain(p * 1.3f, salt) - 0.5f),
                2 => p => Math.Min(p.X * 0.9f + (p.Y - 6.4f) * 0.55f - 1.35f, Math.Min(p.Y - 4.9f, 7.85f - p.Y)) + 0.35f * (Grain(p * 1.4f, salt) - 0.5f),
                3 => p => Math.Min(-p.X + (p.Y - 4.7f) * 0.35f - 1.35f, 4.75f - p.Y) + 0.3f * (Grain(p * 1.4f, salt) - 0.5f),
                4 => p => p.Y - 5.35f - tilt * p.X - 0.25f * p.Z + 0.7f * (Grain(p * 1.1f, salt) - 0.5f),
                _ => p => (p.Y - 11.15f) + 0.5f * (Grain(p * 2, salt) - 0.5f)
            };
            float spare = 0.68f;
            using (r.Within(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(0, 0, -0.55f)))
            {
                if (r.Far)
                    HewnKing(r, stone, kind != 2, h => kind switch
                    {
                        1 => h.Cut(new(-tilt, 1, 0), 7.75f),
                        4 => h.Cut(new(-tilt, 1, 0), 5.35f),
                        _ => h
                    });
                else c.Draw(r, KitMaterial.Plaster, stone, new(-2.6f, -0.3f, -3.4f), new(2.6f, 9.2f, 3.6f), r.Pick(0.115f, 0.24f, 1), (int)(r.Pick(4400, 1000, 0) * spare));
                if (head) DrawHead(r, stone, KingsNeck, 1.42f, kind == 0, true, kind is 0 or 2, c.Weather, c.Break, r.Pick(1650, 330, 64));
            }
            if (kind is 1 or 4 && !r.Far)
            {
                // "Half sunk, a shattered visage lies."
                var h = new Clay();
                KingsHead(h, Vector3.Zero, 1.42f * scale, kind == 4, false, true);
                h.Limb(new(0, -1.4f, -0.3f), new(0, -0.5f, -0.15f), 0.65f, 0.55f, 0.12f);
                h.Weather = p => 0.05f * (Grain(p * 1.4f, salt) - 0.4f);
                h.Break = p => -(p.Y + 0.85f) + 0.4f * (Grain(p * 1.6f, salt) - 0.5f);
                float s = r.Chance(0.5f) ? 1 : -1;
                using (r.Within(Matrix4x4.CreateRotationX(-0.75f) * Matrix4x4.CreateRotationZ(s * 0.7f) * Matrix4x4.CreateRotationY(s * 0.5f) * Matrix4x4.CreateTranslation(s * 1.35f, 0.75f, 3.85f)))
                    h.Draw(r, KitMaterial.Plaster, stone, new(-1.8f, -2.2f, -1.4f), new(1.8f, 1.4f, 1.4f), r.Pick(0.056f, 0.16f, 1), r.Pick(1650, 280, 0), p => p.Z > 0.2f ? 5 : 1, 40);
            }
            Strew(r, 9, KitMaterial.Plaster, stone, 0.65f, salt, (a, b) => new((a - 0.5f) * 5.4f, b < 0.6f ? 3.0f + b : -3.6f), null);
        }

        private static void Sphinx(Relic r)
        {
            uint stone = DesertStone(r);
            int salt = r.Seed * 47 + 9, kind = r.Seed % 5;
            bool headless = kind == 3;
            var c = new Clay();
            c.Slab(0, 0.12f, 0, 4.15f, 0.6f, 13.5f, 0.1f, 0);
            // Back, belly and chest of the lion.
            c.Limb(new(0, 3.3f, -8.2f), new(0, 3.6f, 2.8f), 2.35f, 2.2f, 0.4f);
            c.Slab(0, 2.1f, -2.8f, 2.35f, 1.7f, 7.0f, 0.8f, 0.5f);
            c.Ball(0, 3.5f, 4.0f, 2.35f, 2.9f, 2.0f, 0.7f);
            c.Ball(0, 3.5f, -8.6f, 2.7f, 2.65f, 2.9f, 0.7f);
            c.Mirror = true;
            c.Ball(2.45f, 2.3f, -7.7f, 1.15f, 2.0f, 2.75f, 0.35f);
            c.Limb(new(3.0f, 1.25f, -8.6f), new(3.15f, 1.15f, -4.4f), 0.80f, 0.62f, 0.25f);
            c.Ball(3.15f, 1.2f, -3.9f, 0.78f, 0.60f, 0.95f, 0.15f);
            c.Ball(2.2f, 2.7f, 4.0f, 0.95f, 1.9f, 1.55f, 0.4f);
            c.Slab(2.35f, 1.55f, 7.4f, 0.92f, 0.95f, 4.4f, 0.45f, 0.3f);
            c.Ball(2.35f, 1.55f, 11.9f, 1.10f, 0.90f, 1.25f, 0.25f);
            if (r.Near) foreach (float toe in (ReadOnlySpan<float>)[-0.55f, 0, 0.55f]) c.Limb(new(2.35f + toe, 1.15f, 12.95f), new(2.35f + toe, 1.95f, 12.6f), 0.09f, 0.09f, 0.10f, true);
            c.Mirror = false;
            c.Limb(new(2.9f, 1.4f, -11.0f), new(3.35f, 2.2f, -9.0f), 0.40f, 0.36f, 0.2f);
            c.Limb(new(3.35f, 2.2f, -9.0f), new(3.05f, 3.4f, -7.6f), 0.36f, 0.42f, 0.15f);
            // A stela between the paws.
            c.Slab(0, 1.7f, 6.4f, 0.75f, 1.4f, 0.22f, 0.12f, 0.03f);
            if (!headless)
            {
                c.Limb(new(0, 5.2f, 3.9f), new(0, 7.0f, 4.6f), 1.5f, 1.15f, 0.5f);
            }
            else c.Break = p => MathF.Min(p.Y - 6.0f - 0.2f * p.Z + 0.9f * Grain(p, salt), p.Z - 1);
            // The soft layers of the rock are eaten back, the hard ones stand out. The head is of better stone.
            c.Weather = p =>
            {
                float body = Smooth((6.4f - p.Y) / 1.2f) * Smooth((p.Y - 0.9f) / 0.8f);
                return body * (0.13f * MathF.Sin(p.Y * 5.2f + 1.4f * Grain(p * 0.35f, salt)) + 0.24f * (Grain(p * new Vector3(0.45f, 1.2f, 0.45f), salt) - 0.45f)) + 0.05f * (Grain(p * 1.3f, salt + 2) - 0.45f);
            };
            c.Draw(r, KitMaterial.Plaster, stone, new(-4.5f, -0.4f, -13.8f), new(4.5f, 10.0f, 13.8f), r.Pick(0.19f, 0.36f, 0.7f), headless ? r.Pick(4700, 1080, 240) : r.Pick(3200, 800, 180));
            if (!headless) DrawHead(r, stone, new(0, 7.85f, 5.0f), 2.55f, kind == 1, kind == 4, false, c.Weather, null, r.Pick(1600, 320, 60));
            Strew(r, 9, KitMaterial.Plaster, stone, 0.6f, salt, (a, b) => new((a < 0.5f ? -1 : 1) * (4.1f + 0.3f * b), (b - 0.5f) * 24), null);
        }

        private static void BrokenObelisk(Relic r)
        {
            uint stone = Mix(DesertStone(r), Rgb(0.98f, 0.68f, 0.56f), r.Chance(0.6f) ? 0.7f : 0);
            int salt = r.Seed * 53 + 2, kind = r.Seed % 5;
            float foot = r.Draw(1.5f, 1.8f), whole = foot * 9.5f, stands = kind switch { 0 => whole, 1 => whole * 0.55f, 2 => whole * 0.32f, 3 => whole * 0.72f, _ => whole * 0.44f };
            float Wide(float y) => foot * (1 - 0.034f * y);
            Hewn.Block(3.5f, 0.45f, 3.5f).Worn(salt, r.Near ? 3 : 0, 0).Draw(r, KitMaterial.Ashlar, Times(stone, 0.9f), 0.7f);
            using (r.At(0, 0.44f, 0)) Hewn.Block(foot * 1.4f, 0.9f, foot * 1.4f).Worn(salt + 1, r.Near ? 2 : 0, 0).Draw(r, KitMaterial.Plaster, Times(stone, 0.95f));
            using (r.Within(Matrix4x4.CreateRotationZ(kind == 3 ? 0.06f : 0.012f) * Matrix4x4.CreateTranslation(0, 1.3f, 0)))
            {
                Hewn shaft = Hewn.Taper(foot, foot, Wide(whole), Wide(whole), 0, whole);
                if (kind == 0)
                    foreach (Vector3 way in (ReadOnlySpan<Vector3>)[new(1, 0.36f, 0), new(-1, 0.36f, 0), new(0, 0.36f, 1), new(0, 0.36f, -1)]) shaft.Cut(way, whole * 0.36f);
                else
                {
                    shaft.Cut(new(0.35f, 1, 0.12f), stands);
                    shaft.Cut(new(-0.7f, 1, 0.5f), stands + 0.18f);
                    shaft.Cut(new(-0.1f, 1, -0.8f), stands + 0.12f);
                }
                shaft.Draw(r, KitMaterial.Plaster, stone);
                if (r.Near) for (int side = 0; side < 4; side++) Writing(r, side, y => Wide(y) / 2, 0.5f, (kind == 0 ? whole * 0.9f : stands) - 0.7f, foot * 0.34f, Times(stone, 0.70f), salt + side);
            }
            if (kind == 0 || r.Far) return;
            // The top lies beside it, as much of it as nobody carried off.
            float l = Math.Min(4.4f, whole - stands), w = Wide(whole - l);
            using (r.Within(Matrix4x4.CreateRotationY(0.5f) * Matrix4x4.CreateRotationX(MathF.PI / 2 - 0.05f) * Matrix4x4.CreateRotationY(r.Chance(0.5f) ? 1.35f : -1.35f) * Matrix4x4.CreateTranslation(kind % 2 == 0 ? -1.6f : -1.9f, w * 0.42f, 1.95f)))
            {
                Hewn tip = Hewn.Taper(w, w, Wide(whole), Wide(whole), 0, l);
                foreach (Vector3 way in (ReadOnlySpan<Vector3>)[new(1, 0.4f, 0), new(-1, 0.4f, 0), new(0, 0.4f, 1), new(0, 0.4f, -1)]) tip.Cut(way, l * 0.4f);
                tip.Cut(new(0.3f, -1, 0.25f), -0.25f);
                tip.Draw(r, KitMaterial.Plaster, Times(stone, 0.97f));
            }
            Strew(r, 6, KitMaterial.Plaster, stone, 0.42f, salt, (a, b) => new((a - 0.5f) * 3.6f, 1.6f + 0.6f * b), null);
        }

        /// <summary>A column of signs down one face of a shaft.</summary>
        /// <param name="half">Half the width of the shaft at a height.</param>
        private static void Writing(Relic r, int side, Func<float, float> half, float from, float to, float wide, uint tint, int salt)
        {
            using (r.At(0, 0, 0, side * MathF.PI / 2))
            {
                Vector3 P(float x, float y) => new(x, y, half(y) + 0.004f);
                void Quad(float x0, float x1, float y0, float y1) => r.Poly(KitMaterial.Plaster, tint, [P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)]);
                float w = wide / 2;
                if (to - from < 1) return;
                Quad(-w - 0.09f, -w - 0.05f, from, to);
                Quad(w + 0.05f, w + 0.09f, from, to);
                int i = 0;
                for (float y = to - 0.25f; y > from + 0.3f; i++)
                {
                    float h = Between(0.16f, 0.42f, Roll(salt, i, 1));
                    switch ((int)(Roll(salt, i, 2) * 5))
                    {
                        case 0: Quad(-w * 0.8f, w * 0.8f, y - 0.07f, y); h = 0.07f; break;
                        case 1: Quad(-w * 0.7f, -w * 0.45f, y - h, y); Quad(w * 0.1f, w * 0.7f, y - h * 0.6f, y - h * 0.2f); break;
                        case 2: r.Poly(KitMaterial.Plaster, tint, [P(-w * 0.7f, y - h), P(w * 0.5f, y - h), P(w * 0.75f, y - h * 0.4f), P(0, y), P(-w * 0.6f, y - h * 0.4f)]); break;
                        case 3: r.Poly(KitMaterial.Plaster, tint, [P(-w * 0.4f, y - h), P(w * 0.4f, y - h), P(w * 0.6f, y - h * 0.5f), P(w * 0.4f, y), P(-w * 0.4f, y), P(-w * 0.6f, y - h * 0.5f)]); break;
                        default: Quad(-w * 0.12f, w * 0.12f, y - h, y); Quad(-w * 0.6f, -w * 0.3f, y - h * 0.5f, y); break;
                    }
                    y -= h + 0.12f;
                }
            }
        }

        // ---- A tomb in the rock -----------------------------------------------------------------------

        private static void RockTomb(Relic r)
        {
            uint stone = DesertStone(r), rock = Times(stone, 0.92f);
            int salt = r.Seed * 59 + 4, kind = r.Seed % 5;
            float high = r.Draw(7.5f, 9), wide = kind % 2 == 0 ? 8.6f : 7.2f, face = high * 0.70f, front = 1.7f;
            var c = new Clay();
            // A spur of the cliff, its layers showing.
            c.Slab(0, high * 0.42f, -1.0f, 6.0f, high * 0.52f, 3.2f, 1.3f, 0.5f, taper: 0.10f);
            c.Ball(r.Draw(-3, 3), high * 0.72f, -1.8f, 4.0f, high * 0.33f, 2.4f, 1.0f);
            c.Ball(-5.0f, 1.3f, 0.6f, 1.9f, 2.6f, 2.2f, 0.8f);
            c.Ball(5.1f, 1.1f, 0.3f, 1.8f, 2.9f, 2.4f, 0.8f);
            c.Weather = p =>
            {
                float dressed = Smooth(1.2f - Math.Max(MathF.Abs(p.X) - wide / 2, p.Y - face) / 1.1f) * Smooth((p.Z - front + 2.5f) / 0.6f);
                return (0.8f * (Grain(p * 0.42f, salt) - 0.5f) + 0.35f * (Grain(p * new Vector3(0.7f, 1.7f, 0.7f), salt + 1) - 0.5f) + 0.12f * MathF.Sin(p.Y * 4.3f + p.X * 0.3f)) * (1 - 0.85f * dressed);
            };
            // The face was cut back into the slope, and the way in cut into the face.
            c.Break = p => -Math.Max(Math.Max(MathF.Abs(p.X) - wide / 2 - 0.1f + 0.05f * p.Y, p.Y - face - 0.5f), front - 0.7f - p.Z);
            c.Draw(r, KitMaterial.Plaster, rock, new(-7.4f, -0.6f, -4.9f), new(7.4f, high + 1.6f, 4.3f), r.Pick(0.29f, 0.5f, 1.1f), r.Pick(1500, 420, 110));

            float door = r.Draw(1.5f, 1.8f), tall = r.Draw(2.9f, 3.4f);
            var s = new Stonework(stone, rock, 0.62f) { Scale = 0.64f, Thick = 0.4f, Dressed = KitMaterial.Plaster, Filled = KitMaterial.Plaster };
            float lean = 0.05f;
            using (r.At(0, 0, front - 1.05f))
            {
                Fabric f = Walling(r, -wide / 2, wide / 2, 0.9f, x => face - (kind == 3 ? 1.4f * Smooth((x - 1) / 2) : 0) - 0.5f * Wave(x * 0.7f, salt), s, [new Hole(0, 0.3f, door, tall, Crown.Flat)], salt, 0.8f);
                f.Bend = p => new(p.X * (1 - lean * p.Y / (wide / 2)), p.Y, p.Z - lean * p.Y);
                f.Draw(r);
                r.Poly(KitMaterial.Iron, Rgb(0.3f, 0.24f, 0.2f), [new(-door, 0, -0.5f - lean * 0), new(door, 0, -0.5f), new(door, tall + 0.7f, -0.62f), new(-door, tall + 0.7f, -0.62f)]);
                float reach = door / 2 + 0.85f, zf = 0.45f - lean * tall;
                if (!r.Far)
                {
                    foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                        Hewn.Box(new(side * (door / 2 + 0.33f) - 0.31f, 0, zf - 0.1f), new(side * (door / 2 + 0.33f) + 0.31f, tall + 0.32f, zf + 0.42f)).Draw(r, KitMaterial.Plaster, Times(stone, 1.03f));
                    Hewn.Box(new(-reach, tall + 0.3f, zf - 0.13f), new(reach, tall + 0.95f, zf + 0.46f)).Worn(salt, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, stone);
                    using (r.At(0, 0, zf + 0.2f)) Cavetto(r, Times(stone, 1.03f), -reach, reach, tall + 0.94f, 0.27f, 0.62f, 0.3f, _ => true);
                    if (r.Near) SunDisc(r, new(0, tall + 0.62f, zf + 0.5f), 0.8f, Times(stone, 0.85f));
                }
            }
            // Kings in the rock on either side of the door, one of them as often as not without a face.
            int statues = r.Far ? 1 : 2;
            for (int i = 0; i < statues * 2; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                if (i >= 2 && wide < 8) break;
                float scale = face / (wide < 8 ? 12.2f : 12.8f) * (i >= 2 ? 0.0f : 1);
                if (scale <= 0) break;
                if (r.Far)
                {
                    // From far off no more than lap, chest and head.
                    using (r.Within(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(side * (wide / 2 - 1.25f), 0, front + 0.85f)))
                    {
                        Hewn.Box(new(-1.8f, 0, -2.9f), new(1.8f, 4.9f, 2.4f)).Draw(r, KitMaterial.Plaster, stone);
                        using (r.At(0, 4.8f, -1.2f)) Hewn.Taper(2.8f, 2.6f, 3.6f, 1.8f, 0, 3.0f).Draw(r, KitMaterial.Plaster, stone);
                        using (r.At(0, 7.7f, -0.8f)) Hewn.Taper(1.7f, 1.6f, 1.2f, 1.2f, 0, 3.0f).Draw(r, KitMaterial.Plaster, stone);
                    }
                    continue;
                }
                var k = new Clay();
                bool faceless = Roll(salt, i, 3) < 0.4f;
                SeatedKing(k);
                k.Weather = p => 0.07f * (Grain(p * 1.2f, salt + i) - 0.4f);
                if (faceless) k.Break = p => p.Y - 8.6f + 0.6f * p.Z * 0.5f + 0.6f * (Grain(p * 1.4f, salt + i) - 0.5f);
                using (r.Within(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(side * (wide / 2 - 1.25f), 0, front + 0.85f)))
                    k.Draw(r, KitMaterial.Plaster, stone, new(-2.6f, -0.3f, -3.4f), new(2.6f, 9.2f, 3.6f), r.Pick(0.2f, 0.34f, 0.9f), r.Pick(900, 190, 40));
                if (!faceless)
                    using (r.Within(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(side * (wide / 2 - 1.25f), 0, front + 0.85f)))
                        DrawHead(r, stone, KingsNeck, 1.42f, Roll(salt, i, 5) < 0.5f, true, Roll(salt, 6) < 0.5f, k.Weather, null, r.Pick(560, 70, 0));
            }
            Strew(r, 12, KitMaterial.Plaster, rock, 0.6f, salt, (a, b) => new((a - 0.5f) * 12, 3.4f + 0.9f * b), null);
        }
    }
}
