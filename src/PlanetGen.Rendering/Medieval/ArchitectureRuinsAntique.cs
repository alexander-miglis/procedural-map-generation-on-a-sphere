#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>Temples, theatres and waterworks of the old cities round the warm seas.</summary>
    private static partial class Ruins
    {
        private static uint Marble(Relic r)
        {
            r.Moss = 0.10f;
            r.Stain = 0.30f;
            return Times(Mix(Rgb(1.0f, 0.97f, 0.90f), Rgb(1.0f, 0.88f, 0.70f), r.Draw(0, 1)), r.Draw(0.95f, 1));
        }

        private static float Fluted(float a, int flutes) => 1 - 0.05f * MathF.Pow(MathF.Abs(MathF.Sin(a * flutes / 2)), 0.7f);

        /// <summary>A Greek column of drums, foot at the origin.</summary>
        /// <param name="order">0 Doric, 1 Ionic, 2 with leaves.</param>
        private static void Column(Relic r, uint stone, float radius, float height, float stands, int order, int salt, bool flutes = true)
        {
            int sides = r.Pick(flutes ? 20 : 14, 8, 4), cuts = 10;
            bool whole = stands >= height;
            float capital = order switch { 0 => radius * 1.05f, 1 => radius * 1.0f, _ => radius * 2.3f }, foot = order == 0 ? 0 : radius * 0.62f, up = whole ? height - capital : Math.Min(stands, height - capital);
            float Wide(float y) => radius * (1 - 0.17f * MathF.Pow(y / height, 1.25f));
            if (r.Far)
            {
                r.Turn(KitMaterial.Plaster, stone, sides, [new(radius * 1.1f, 0), new(whole ? radius : Wide(up), whole ? height : up)], null, 0, false, false, 0.5f);
                return;
            }
            if (order > 0)
            {
                Hewn.Box(new(radius * -1.35f, -0.1f, radius * -1.35f), new(radius * 1.35f, foot * 0.36f, radius * 1.35f)).Draw(r, KitMaterial.Plaster, stone);
                r.Turn(KitMaterial.Plaster, stone, r.Pick(12, 6, 4), r.Near
                    ? [new(radius * 1.30f, foot * 0.34f), new(radius * 1.36f, foot * 0.52f), new(radius * 1.12f, foot * 0.70f), new(radius * 1.18f, foot * 0.87f), new(radius * 1.04f, foot)]
                    : [new(radius * 1.33f, foot * 0.34f), new(radius * 1.05f, foot)], null, 0, true);
            }
            int drums = r.Pick(Math.Clamp((int)MathF.Round(up / 2.6f), 1, 4), 1, 1);
            Func<float, float>? flute = r.Near && flutes ? a => Fluted(a, cuts) : null;
            for (int i = 0; i < drums; i++)
            {
                float a = foot + (up - foot) * i / drums, b = foot + (up - foot) * (i + 1) / drums, shift = r.Near ? 0.05f * radius * i / drums : 0;
                using (r.At((Roll(salt, i, 1) - 0.5f) * 2 * shift, 0, (Roll(salt, i, 2) - 0.5f) * 2 * shift, (int)(Roll(salt, i, 3) * 3 - 1) * 0.05f))
                    r.Turn(KitMaterial.Plaster, Times(stone, 0.93f + 0.12f * Roll(salt, i, 4)), sides, [new(Wide(a) * (r.Near ? 0.98f : 1), a), new(Wide(b), b)], flute, i == drums - 1 && !whole ? Math.Min(0.8f, (b - a) * 0.6f) : 0, false, false, 0, i < drums - 1 || !whole);
            }
            if (whole) using (r.At(0, up - 0.01f, 0)) Capital(r, stone, Wide(up), capital, order, false);
        }

        /// <param name="loose">Off its column, so that one sees it from below.</param>
        private static void Capital(Relic r, uint stone, float neck, float high, int order, bool loose = true)
        {
            uint pale = Times(stone, 1.03f);
            int sides = r.Pick(12, 8, 4);
            // Flutes leave gaps under its neck.
            loose |= r.Near;
            if (order == 0)
            {
                r.Turn(KitMaterial.Plaster, pale, sides, r.Near ? [new(neck * 1.02f, 0), new(neck * 1.24f, high * 0.28f), new(neck * 1.46f, high * 0.58f)] : [new(neck, 0), new(neck * 1.45f, high * 0.58f)], null, 0, true, loose, 0, false);
                using (r.At(0, high * 0.57f, 0)) Hewn.Block(neck * 3.0f, high * 0.43f, neck * 3.0f).Draw(r, KitMaterial.Plaster, pale);
                return;
            }
            if (order == 1)
            {
                r.Turn(KitMaterial.Plaster, pale, sides, [new(neck, 0), new(neck * 1.22f, high * 0.47f)], null, 0, false, loose);
                // The scrolls: two rolls lying across the column.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (r.Within(Matrix4x4.CreateTranslation(0, -neck * 1.12f, 0) * Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(s * neck * 1.12f, high * 0.42f, 0)))
                        r.Turn(KitMaterial.Plaster, pale, r.Pick(10, 6, 4), r.Near ? [new(neck * 0.50f, 0), new(neck * 0.50f, 0.05f), new(neck * 0.40f, neck * 0.7f), new(neck * 0.33f, neck * 1.12f), new(neck * 0.40f, neck * 1.54f), new(neck * 0.50f, neck * 2.24f - 0.05f), new(neck * 0.50f, neck * 2.24f)] : [new(neck * 0.48f, 0), new(neck * 0.48f, neck * 2.24f)], null, 0, false, true);
                Hewn.Box(new(-neck * 1.12f, high * 0.46f, -neck * 1.02f), new(neck * 1.12f, high * 0.84f, neck * 1.02f)).Draw(r, KitMaterial.Plaster, pale);
                Hewn.Box(new(-neck * 1.35f, high * 0.82f, -neck * 1.25f), new(neck * 1.35f, high, neck * 1.25f)).Draw(r, KitMaterial.Plaster, pale);
                return;
            }
            r.Turn(KitMaterial.Plaster, pale, sides, [new(neck, 0), new(neck * 1.02f, high * 0.5f), new(neck * 1.35f, high * 0.88f)], null, 0, true, loose, 0, false);
            using (r.At(0, high * 0.86f, 0)) Hewn.Block(neck * 2.9f, high * 0.14f, neck * 2.9f).Draw(r, KitMaterial.Plaster, pale);
            if (!r.Near) return;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 7; i++)
                {
                    // Leaves that lean out and curl over at the tip.
                    float a = MathF.Tau * (i + row * 0.5f) / 7, y0 = high * 0.26f * row, y1 = high * (0.40f + 0.34f * row), w = neck * 0.36f;
                    using (r.At(0, 0, 0, a))
                    {
                        Vector3 l0 = new(-w * 0.8f, y0, neck * 0.92f), r0 = new(w * 0.8f, y0, neck * 0.92f), l1 = new(-w, (y0 + y1) / 2, neck * (1.13f + 0.06f * row)), r1 = new(w, (y0 + y1) / 2, neck * (1.13f + 0.06f * row)),
                            tip = new(0, y1, neck * (1.42f + 0.16f * row)), mid = new(0, (y0 + y1) / 2, neck * (1.24f + 0.06f * row)), back = new(0, y1 * 0.97f, neck * (0.95f + 0.18f * row));
                        r.Poly(KitMaterial.Plaster, pale, [l0, r0, mid]);
                        r.Poly(KitMaterial.Plaster, pale, [l0, mid, l1]);
                        r.Poly(KitMaterial.Plaster, pale, [r0, r1, mid]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 1.05f), [l1, mid, tip]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 1.05f), [mid, r1, tip]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 0.85f), [r1, back, tip]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 0.85f), [back, l1, tip]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 0.85f), [back, l0, l1]);
                        r.Poly(KitMaterial.Plaster, Times(pale, 0.85f), [back, r1, r0]);
                    }
                }
        }

        /// <summary>
        /// What the columns carry: beam, frieze and cornice, from x0 to x1 along local x, foot at y = 0, its
        /// outer face towards +z.
        /// </summary>
        /// <param name="over0">How far the cornice runs on beyond x0, to meet the one round the corner.</param>
        /// <param name="last">Nothing follows on it at x1.</param>
        private static void Entablature(Relic r, uint stone, float x0, float x1, float deep, float high, bool doric, bool cornice, int salt, float over0 = 0, float over1 = 0, bool last = true)
        {
            float beam = high * 0.42f, frieze = high * 0.36f, crown = high - beam - frieze, half = deep / 2;
            uint a = Times(stone, 0.96f + 0.06f * Roll(salt, 1)), b = Times(stone, 0.90f), c = Times(stone, 1.02f);
            if (r.Far) { Hewn.Box(new(x0, 0, -half), new(x1, high, half * 1.15f)).Draw(r, KitMaterial.Plaster, a); return; }
            float gap = r.Near ? 0.02f : 0;
            Hewn.Box(new(x0 + gap, 0, -half), new(x1 - gap, beam, half)).Draw(r, KitMaterial.Plaster, a);
            if (r.Near) Hewn.Box(new(x0 + gap, beam, -half + 0.05f), new(x1 - gap, beam + 0.1f, half + 0.09f)).Draw(r, KitMaterial.Plaster, c);
            Hewn.Box(new(x0 + gap, beam + (r.Near ? 0.1f : 0), -half + 0.06f), new(x1 - gap, beam + frieze, half - 0.06f)).Draw(r, KitMaterial.Plaster, b);
            if (doric)
            {
                int n = Math.Max(1, (int)MathF.Round((x1 - x0) / r.Pick(1.3f, 2.6f, 9)));
                float w = Math.Min(0.5f, frieze * 0.6f);
                for (int i = 0; i < (last ? n + 1 : n) && r.Near; i++)
                {
                    float x = Math.Clamp(Between(x0, x1, i / (float)n), x0 + w * 0.5f, x1 - w * 0.5f);
                    for (int k = -1; k <= 1; k++)
                    {
                        // Three upright bars, their backs in the stone.
                        float p = x + k * w * 0.35f - w * 0.13f, q = p + w * 0.26f, lo = beam + 0.09f, hi = beam + frieze + 0.01f, back = half - 0.08f, front = half + 0.05f;
                        r.Poly(KitMaterial.Plaster, c, [new(p, lo, front), new(q, lo, front), new(q, hi, front), new(p, hi, front)]);
                        r.Poly(KitMaterial.Plaster, c, [new(q, lo, front), new(q, lo, back), new(q, hi, back), new(q, hi, front)]);
                        r.Poly(KitMaterial.Plaster, c, [new(p, lo, back), new(p, lo, front), new(p, hi, front), new(p, hi, back)]);
                        r.Poly(KitMaterial.Plaster, c, [new(p, hi, front), new(q, hi, front), new(q, hi, back), new(p, hi, back)]);
                    }
                }
            }
            if (!cornice) return;
            int blocks = r.Pick(Math.Max(1, (int)MathF.Round((x1 - x0) / 1.5f)), 1, 1);
            for (int i = 0; i < blocks; i++)
            {
                if (r.Near && Roll(salt, i, 2) < 0.25f) continue;
                float p = Between(x0, x1, i / (float)blocks) - (i == 0 ? over0 * crown * 0.95f : 0), q = Between(x0, x1, (i + 1f) / blocks) + (i == blocks - 1 ? over1 * crown * 0.95f : 0);
                Hewn cor = Hewn.Box(new(p + gap, beam + frieze, -half), new(q - gap, high, half + crown * 0.95f));
                if (r.Near) cor.Cut(new(0, -0.9f, 0.7f), -0.9f * (beam + frieze) + 0.7f * (half + 0.1f)).Worn(salt + i, 1, 0);
                cor.Draw(r, KitMaterial.Plaster, Times(c, 0.95f + 0.08f * Roll(salt, i, 3)));
            }
        }

        private static void ColumnTemple(Relic r)
        {
            uint stone = Marble(r);
            int salt = r.Seed * 131 + 21, kind = r.Seed % 5, nx = 6, nz = kind == 1 ? 11 : 12;
            float w = 14.0f, l = 31.0f, step = 0.40f, y = 3 * step, radius = 0.68f, high = r.Draw(7.6f, 8.6f), ent = 2.3f;
            for (int i = 0; i < 3; i++)
            {
                float bx = w / 2 + 1.35f - i * 0.48f, bz = l / 2 + 1.35f - i * 0.48f;
                if (r.Near)
                {
                    // The steps are of long blocks, some of them pushed up or carried off.
                    var f = new Fabric(Strips(-bx, bx, 1.9f, [], 1), Strips(-bz, bz, 2.1f, [], 1)) { Wear = 0.05f, Salt = salt + i, Scale = 0.8f };
                    for (int a = 0; a < f.Across; a++)
                        for (int b = 0; b < f.Deep; b++)
                        {
                            bool rim = a == 0 || b == 0 || a == f.Across - 1 || b == f.Deep - 1;
                            if (!rim && i < 2) { f.Hide(a, b, (i + 1) * step); continue; }
                            float loss = Roll(a, b, salt + 5 * i);
                            f.Stand(a, b, 0, (i + 1) * step - (rim && loss < 0.08f ? step - 0.07f : loss > 0.93f ? 0.14f : 0) + 0.001f * (rim ? 0 : 1), KitMaterial.Ashlar, Times(stone, 0.92f + 0.1f * Roll(a, b, salt)));
                        }
                    f.Draw(r);
                }
                else if (r.Middle || i == 1) Hewn.Block(2 * bx, r.Far ? y : (i + 1) * step, 2 * bz).Draw(r, KitMaterial.Ashlar, Times(stone, 0.96f), 0.8f);
            }
            float X(int i) => Between(-w / 2 + 0.6f, w / 2 - 0.6f, i / (nx - 1f));
            float Z(int j) => Between(l / 2 - 0.6f, -l / 2 + 0.6f, j / (nz - 1f));
            float fx = r.Chance(0.5f) ? 1 : -1;
            // How much harm has come to a place: earthquakes, lime burners, and once a powder magazine.
            float Harm(float x, float z, int i, int j)
            {
                float noise = (Roll(i, j, salt + 2) - 0.5f) * 0.3f;
                return noise + kind switch
                {
                    0 => 1.5f - MathF.Abs(z - (-l * 0.18f)) / 6.2f - (x * fx < 0 ? 0.35f : 0),
                    1 => Smooth((l * 0.10f - z) / 5) * 1.3f - (x * fx > 5 && z > -9 ? 1 : 0),
                    2 => x * fx > 5 && z is < 10 and > -12 ? -0.3f : 1.0f - 0.25f * Roll(i, j, salt + 3),
                    3 => 0.15f + (j == 0 ? -1 : 0) + (z < -10 ? 0.7f : 0),
                    _ => x * fx < 0 && z > 7 ? -0.4f : 1.05f
                };
            }
            var up = new Dictionary<(int, int), float>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (i > 0 && i < nx - 1 && j > 0 && j < nz - 1) continue;
                    float harm = Harm(X(i), Z(j), i, j);
                    float stand = harm < 0.35f ? high : harm > 0.92f ? (Roll(i, j, salt + 4) < 0.45f ? 0 : 0.5f + Roll(i, j, salt + 5) * 0.8f) : high * Between(0.8f, 0.2f, (harm - 0.35f) / 0.57f);
                    up[(i, j)] = stand;
                    if (stand > 0.1f) using (r.At(X(i), y - 0.01f, Z(j))) Column(r, stone, radius, high, stand, 0, salt * 40 + i * 20 + j);
                    bool rim = i == 0 || i == nx - 1;
                    if (stand < high * 0.6f && r.Triangles < r.Pick(7500, 1500, 1) && Roll(i, j, salt + 6) < 0.55f)
                    {
                        // It fell outwards, off the steps.
                        float way = rim ? (i == 0 ? -MathF.PI / 2 : MathF.PI / 2) : j == 0 ? 0 : MathF.PI;
                        way += rim ? (Roll(i, j, 8) < 0.5f ? 1 : -1) * 1.35f : (Roll(i, j, 8) - 0.5f) * 2.4f;
                        Vector2 at = rim ? new((i == 0 ? -1 : 1) * 7.6f, Z(j)) : new(X(i), j == 0 ? 16.2f : -16.2f);
                        if (MathF.Abs(at.Y + MathF.Cos(way) * 5) > 17) way = MathF.PI - way;
                        Toppled(r, stone, at, way, radius * 0.92f, r.Near ? 2 + (int)(2 * Roll(i, j, 9)) : 1, 1.5f, salt * 41 + i * 20 + j,
                            Roll(i, j, 10) < 0.5f ? () => Capital(r, stone, radius * 0.84f, radius * 1.05f, 0) : null, r.Near ? a => Fluted(a, 10) : null, r.Near ? 20 : 8);
                    }
                }
            // The beams run on wherever two neighbours still stand to carry them.
            bool Whole(int i, int j) => up.TryGetValue((i, j), out float s) && s >= high;
            void Run(Func<int, (int, int)> at, int n, float turn, float cx, float cz, Func<int, float> along)
            {
                for (int i = 0; i + 1 < n; i++)
                {
                    if (!Whole(at(i).Item1, at(i).Item2) || !Whole(at(i + 1).Item1, at(i + 1).Item2)) continue;
                    int from = i;
                    // From afar one beam will do for as many columns as stand together.
                    while (!r.Near && i + 2 < n && Whole(at(i + 2).Item1, at(i + 2).Item2)) i++;
                    bool first = from == 0, last = i == n - 2, crown = !r.Near || Roll(i, salt, (int)(turn * 10) + 40) > (kind == 4 ? 0 : 0.18f), next = !last && Whole(at(i + 2).Item1, at(i + 2).Item2);
                    float a = along(from), b = along(i + 1);
                    bool longSide = MathF.Abs(cx) > 1;
                    // The short sides run through at the corners, the long ones stop against them.
                    float p = first ? a - (longSide ? -radius * 0.98f : radius) : a, q = last ? b + (longSide ? -radius * 0.98f : radius) : b;
                    using (r.At(cx, y + high - 0.01f, cz, turn)) Entablature(r, stone, p, q, radius * 1.96f, ent, true, crown, salt + i + (int)(turn * 100), first && !longSide ? 1 : 0, last && !longSide ? 1 : 0, !next);
                }
            }
            Run(i => (i, 0), nx, 0, 0, Z(0), i => X(i));
            Run(i => (nx - 1 - i, nz - 1), nx, MathF.PI, 0, Z(nz - 1), i => X(i));
            Run(j => (nx - 1, j), nz, MathF.PI / 2, X(nx - 1), 0, j => -Z(j));
            Run(j => (0, nz - 1 - j), nz, -MathF.PI / 2, X(0), 0, j => -Z(j));

            // The gable: a wide low triangle, or the half of it that has not come down.
            foreach (int end in (ReadOnlySpan<int>)[0, nz - 1])
            {
                bool all = true, half = true;
                for (int i = 0; i < nx; i++) { bool ok = Whole(i, end); all &= ok; if ((i - 2.5f) * fx < 0.6f) half &= ok; }
                if (!all && !(half && r.Seed % 2 == 0)) continue;
                float g = w / 2 + 0.6f, rise = g * 0.27f, yg = y + high + ent - 0.02f;
                using (r.At(0, yg, end == 0 ? Z(0) : Z(nz - 1), end == 0 ? 0 : MathF.PI))
                {
                    float s = end == 0 ? fx : -fx, cut = all ? kind == 3 ? 99 : 0.55f * g : -0.05f * g;
                    int n = r.Pick(9, 4, all ? 1 : 2);
                    for (int i = 0; i < n; i++)
                    {
                        float a = Between(-g, g, i / (float)n), b = Between(-g, g, (i + 1f) / n);
                        if ((a + b) / 2 * s > cut + 0.6f * Roll(i, salt, 6)) continue;
                        float ya = rise * (1 - MathF.Abs(a) / g), yb = rise * (1 - MathF.Abs(b) / g);
                        float mid = a < 0 && b > 0 ? rise : 0;
                        List<Vector2> tri = [new(a, 0), new(b, 0)];
                        if (yb > 0.02f) tri.Add(new(b, yb));
                        if (mid > 0) tri.Add(new(0, mid));
                        if (ya > 0.02f) tri.Add(new(a, ya));
                        Hewn.Plate(tri.ToArray(), radius * 1.5f).Draw(r, KitMaterial.Plaster, Times(stone, 0.94f), 1, 0);
                        // The raking cornice on it.
                        if (r.Far || Roll(i, salt, 7) < 0.15f) continue;
                        void Rake(float p, float yp, float q, float yq)
                        {
                            Vector2 way = Vector2.Normalize(new(q - p, yq - yp)), n2 = new Vector2(-way.Y, way.X) * 0.42f;
                            Hewn.Plate([new(p, yp - 0.03f), new(q, yq - 0.03f), new Vector2(q, yq) + n2, new Vector2(p, yp) + n2], radius * 1.96f + 0.75f).Draw(r, KitMaterial.Plaster, Times(stone, 1.02f));
                        }
                        if (mid > 0) { Rake(a, ya, 0, mid); Rake(0, mid, b, yb); } else Rake(a, ya, b, yb);
                    }
                }
            }

            // The house of the god within, broken down to a few courses, higher at its corners.
            var s2 = new Stonework(Times(stone, 0.98f), Times(stone, 0.9f), 0.4f) { Peeled = 0.2f, Turf = 0.1f, Thick = 0.3f, Great = r.Far };
            float cw = 4.0f, cl = 10.2f, full = kind is 0 or 3 ? r.Draw(3.8f, 6.2f) : r.Draw(1.2f, 3.2f);
            using (r.At(0, y - 0.02f, 0))
                for (int side = 0; side < 4; side++)
                {
                    if (r.Far && side % 2 == 0) continue;
                    bool longSide = side % 2 == 1;
                    float len = longSide ? cl : cw - 0.85f;
                    using (r.At(0, 0, 0, side * MathF.PI / 2))
                    using (r.At(0, 0, (longSide ? cw : cl) - 0.425f))
                        Walling(r, -len, len, 0.85f, x => Math.Max(0, full * (0.55f + 0.5f * MathF.Pow(MathF.Abs(x) / len, 2)) - 1.9f * Wave(x * 0.35f, salt + side * 3) + 0.3f), s2, side == 0 ? [new Hole(0, 0, 2.4f, 20, Crown.Flat)] : [], salt + 50 + side, 1.1f).Draw(r);
                }
            Strew(r, 24, KitMaterial.Plaster, stone, 0.95f, salt, (a, b) => new((a - 0.5f) * 12.5f, (b - 0.5f) * 29), (_, _) => y - 0.05f, 0.5f);
            Strew(r, 14, KitMaterial.Plaster, stone, 0.95f, salt + 1, (a, b) => new(fx * (8.45f + 0.5f * a), (b - 0.5f) * 32));
        }

        private static void Colonnade(Relic r)
        {
            uint stone = Marble(r);
            int salt = r.Seed * 137 + 23, kind = r.Seed % 5, n = r.Seed % 2 == 0 ? 8 : 7, order = r.Seed % 2 == 0 ? 2 : 1;
            float radius = r.Draw(0.44f, 0.52f), high = radius * 2 * (order == 2 ? 9.6f : 8.8f), ent = 1.5f, half = 11.2f, y = 0.5f, bad = r.Draw(-0.7f, 0.7f) * half, spread = r.Draw(3.5f, 6);
            var f = new Fabric(Strips(-half - 0.75f, half + 0.75f, r.Pick(1.5f, 6, 30), [], 1), [-1.25f, 0.95f, 1.35f]) { Wear = r.Near ? 0.05f : 0, Salt = salt };
            for (int i = 0; i < f.Across; i++)
            {
                f.Stand(i, 0, 0, r.Near && Roll(salt, i, 1) < 0.1f ? 0.3f : y, KitMaterial.Ashlar, Times(stone, 0.93f + 0.08f * Roll(salt, i, 2)));
                f.Stand(i, 1, 0, r.Near && Roll(salt, i, 3) < 0.15f ? 0.05f : y * 0.5f, KitMaterial.Ashlar, Times(stone, 0.93f + 0.08f * Roll(salt, i, 4)));
            }
            f.Draw(r);
            float X(int i) => Between(-half, half, i / (n - 1f));
            var up = new float[n];
            for (int i = 0; i < n; i++)
            {
                float harm = 1.25f - MathF.Abs(X(i) - bad) / spread + (Roll(salt, i, 5) - 0.5f) * 0.5f;
                up[i] = harm < 0.35f ? high : harm > 1 ? 0.8f + Roll(salt, i, 6) : high * Between(0.85f, 0.3f, (harm - 0.35f) / 0.65f);
                using (r.At(X(i), y + 0.04f, -0.1f)) Column(r, stone, radius, high, up[i], order, salt * 9 + i, order == 1 || kind != 4);
                if (up[i] < high * 0.6f)
                    Toppled(r, stone, new(X(i) + 0.6f, 0.95f + 0.2f * Roll(salt, i, 7)), MathF.PI / 2 + (Roll(salt, i, 8) < 0.5f && i > 1 ? MathF.PI : 0) + (Roll(salt, i, 11) - 0.5f) * 0.25f, radius * 0.95f, 2, 1.1f, salt * 11 + i,
                            Roll(salt, i, 9) < 0.6f ? () => Capital(r, stone, radius * 0.85f, radius * (order == 2 ? 2.3f : 1), order) : null, r.Near ? a => Fluted(a, 10) : null, r.Near ? 20 : 5);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                if (up[i] < high || up[i + 1] < high || Roll(salt, i, 10) < 0.12f) continue;
                using (r.At(0, y + high + 0.03f, -0.1f)) Entablature(r, stone, X(i) - (i == 0 ? radius : 0), X(i + 1) + (i == n - 2 ? radius : 0), radius * 1.8f, ent, false, Roll(salt, i, 12) > 0.3f, salt + i);
            }
            Strew(r, r.Near ? 12 : 5, KitMaterial.Plaster, stone, 0.5f, salt, (a, b) => new((a - 0.5f) * 23, b < 0.6f ? 1.6f : -1.6f));
        }

        private static void Amphitheatre(Relic r)
        {
            uint stone = Times(Mix(Marble(r), Rgb(0.98f, 0.84f, 0.66f), 0.35f), 0.98f), core = Times(stone, 0.86f);
            r.Moss = 0.18f;
            int salt = r.Seed * 139 + 25, kind = r.Seed % 5;
            const float ax = 17f, az = 11f, seats = 10.2f, passage = 12.4f, outer = 14.4f;
            float round = MathF.PI * (3 * (ax + az + 2 * outer) - MathF.Sqrt((3 * (ax + outer) + az + outer) * (ax + outer + 3 * (az + outer))));
            int bays = 36;
            float bay = round / bays, storey = 5.8f, wall = 2 * storey + (kind == 1 ? 1 : 2.6f), good = r.Draw(-0.6f, 0.6f) + (r.Chance(0.5f) ? MathF.PI / 2 : -MathF.PI / 2);
            float span = kind switch { 0 => 1.3f, 1 => 2.2f, 2 => 0.8f, 3 => 1.6f, _ => 1.0f }, hurt = good + MathF.PI + r.Draw(-0.7f, 0.7f);
            Vector3 Ellipse(Vector3 p)
            {
                float a = MathF.Tau * p.X / round;
                return new(MathF.Sin(a) * (ax + p.Z), p.Y, MathF.Cos(a) * (az + p.Z));
            }
            float Off(float x, float from) => MathF.Abs(MathF.IEEERemainder(MathF.Tau * x / round - from, MathF.Tau));
            // How high the outer ring still is: both storeys and the wall over them on one side, elsewhere the
            // lower arches or only the stumps of their piers.
            float Outer(float x)
            {
                float t = Smooth((Off(x, good) - span * 0.5f) / 0.45f), rough = Wave(x * 0.13f, salt);
                float low = rough > 0.62f ? storey + 1.0f : rough > 0.35f ? storey - 0.2f : 1.0f + 2.6f * rough;
                return Between(wall, low, t) - 1.3f * Wave(x * 0.6f, salt + 1) * (0.3f + 0.7f * t);
            }
            bool Way(float x) => Off(x, 0) < 0.10f || Off(x, MathF.PI) < 0.10f;

            // The ring of arches.
            var holes = new List<Hole>();
            for (int i = 0; i < bays; i++)
            {
                float x = (i + 0.5f) * bay;
                holes.Add(new(x, 0, bay * 0.62f, 4.7f, Crown.Round));
                if (Outer(x) > storey + 1.5f) holes.Add(new(x, storey + 0.7f, bay * 0.62f, 3.9f, Crown.Round));
            }
            float[] xs = r.Far ? Strips(0, round, round / 22, [], 1) : Strips(0, round, r.Near ? 1.15f : 2.6f, holes, r.Pick(3, 2, 1));
            var ring = new Fabric(xs, [passage + 0.6f, outer]) { Closed = true, Round = true, Bend = Ellipse, Wear = r.Near ? 0.05f : 0, Salt = salt };
            for (int i = 0; i < ring.Across; i++)
            {
                float x = (xs[i] + xs[i + 1]) / 2, top = Course(Math.Max(0.8f, Outer(x)), 0.4f);
                bool bare = Outer(x) < wall - 2.4f && Outer(x) > storey + 0.4f || Roll(i / 3, salt, 7) < 0.12f;
                ring.Stand(i, 0, 0, top, bare ? KitMaterial.Rubble : KitMaterial.Ashlar, Times(bare ? core : stone, 0.95f + 0.07f * Roll(i, salt, 2)));
            }
            if (!r.Far) foreach (Hole h in holes) ring.Pierce(h);
            ring.Draw(r);
            if (!r.Far)
            {
                foreach (float y in (ReadOnlySpan<float>)[storey - 0.25f, 2 * storey - 0.1f]) Band(r, ring, 0, round, y, 0.42f, 0.28f, Times(stone, 1.03f), bay / 2, salt);
                // Half columns between the arches.
                for (int i = 0; i < bays && r.Near; i++)
                {
                    float x = Math.Max(0.35f, i * bay), top = Outer(x + 0.3f);
                    for (int k = 0; k < 2; k++)
                    {
                        float y = k * storey + (k > 0 ? 0.2f : 0), up = Math.Min(top - 0.6f, (k + 1) * storey - 0.3f);
                        if (up - y < 1.6f) continue;
                        Vector3 at = Ellipse(new(x, 0, outer + 0.02f));
                        using (r.At(at.X, y, at.Z, MathF.Atan2(at.X * (az + outer), at.Z * (ax + outer))))
                            r.Turn(KitMaterial.Plaster, Times(stone, 1.03f), 7, [new(0.36f, 0), new(0.31f, up - y)]);
                    }
                }
            }

            // The seats: steps up from the arena, broken into slopes of rubble where the vaults gave way.
            int rows = r.Pick(11, 4, 3), sectors = r.Pick(96, 24, 20);
            var zs = new List<float> { 0 };
            for (int k = 1; k <= rows; k++) zs.Add(seats * k / rows);
            if (!r.Far) zs.Add(passage - 0.8f);
            var bowl = new Fabric(Strips(0, round, round / sectors, [], 1), zs.ToArray()) { Closed = true, Round = true, Bend = Ellipse, Wear = r.Near ? 0.07f : 0, Salt = salt + 1, Turf = r.Far ? 0 : 0.10f };
            for (int i = 0; i < bowl.Across; i++)
            {
                float x = (bowl.X[i] + bowl.X[i + 1]) / 2, harm = Smooth(1.25f - Off(x, hurt) / (kind == 4 ? 1.6f : 0.9f)) + 0.45f * (Wave(x * 0.16f, salt + 3) - 0.45f);
                for (int k = 0; k < bowl.Deep; k++)
                {
                    if (Way(x)) { if (k == bowl.Deep - 1 && !r.Far || k > rows / 2) bowl.Stand(i, k, 3.6f, 1.9f + 4.6f * (k + 0.5f) / rows, KitMaterial.Ashlar, stone); continue; }
                    float full = 1.9f + 5.2f * (k + 1) / rows, y = full, t = k / (float)rows;
                    bool slope = harm > 0.45f + 0.35f * (1 - t);
                    if (slope) y = Math.Max(0.6f, full - (harm - 0.4f) * 6.5f * t + 0.7f * (Grain(new(x * 0.5f, 0, k * 0.6f), salt) - 0.5f));
                    else if (Roll(i, k, salt + 4) < 0.07f) y -= 0.45f;
                    if (k >= rows && !slope) y = 1.9f + 5.2f + 0.3f;
                    bowl.Stand(i, k, 0, y, slope ? KitMaterial.Rubble : KitMaterial.Ashlar, slope ? Mix(core, Rgb(0.72f, 0.74f, 0.50f), 0.35f) : Times(stone, 0.93f + 0.1f * Roll(i, k, salt + 5)));
                }
            }
            bowl.Draw(r);
            if (r.Near) Crest(r, bowl, 40, salt + 6, 0.5f);

            // Under the sand of the arena were the cages: two broken lines of wall in the grass.
            if (r.Near)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (r.At(0, 0, s * 2.1f)) Walling(r, -11, 11, 0.8f, x => 0.3f + 1.1f * Wave(x * 0.4f, salt + 8 * s), new Stonework(stone, core, 0.4f) { Turf = 0.4f }, [], salt + 9 * s, 1.6f).Draw(r);
            float bx = MathF.Sin(hurt), bz = MathF.Cos(hurt);
            Strew(r, 36, KitMaterial.Ashlar, stone, 1.0f, salt, (a, b) =>
            {
                float t = hurt + (a - 0.5f) * 2.4f, d = outer - 2 + 2.6f * b;
                return new(Math.Clamp(MathF.Sin(t) * (ax + d), -31.6f, 31.6f), Math.Clamp(MathF.Cos(t) * (az + d), -25.6f, 25.6f));
            });
            Strew(r, 14, KitMaterial.Ashlar, stone, 0.8f, salt + 1, (a, b) => new(bx * 9 + (a - 0.5f) * 14, bz * 5 + (b - 0.5f) * 7));
        }

        private static void AqueductSpan(Relic r)
        {
            uint stone = Times(Mix(Marble(r), Rgb(0.96f, 0.82f, 0.64f), 0.4f), 0.97f);
            r.Moss = 0.22f;
            int salt = r.Seed * 149 + 27, kind = r.Seed % 5, side = r.Chance(0.5f) ? 1 : -1;
            const float half = 12, low = 11.6f;
            float high = 17.2f;
            // Sound, or with a gap where the water ends, or standing in single piers.
            float Top(float x)
            {
                float t = x * side, worn = 0.8f * Wave(x * 0.7f, salt);
                return kind switch
                {
                    1 => t > 3.2f ? MathF.Abs(t - 12) < 1.7f || MathF.Abs(t - 4) < 1.6f ? low * 0.72f - 2 * worn : 0 : high - 5.5f * Smooth((t - 1.2f) / 2) - worn,
                    2 => high - worn - (MathF.Abs(x) < 9 ? 3.8f * Smooth(1.6f - MathF.Abs(x - 2 * side) / 3.5f) : 0),
                    3 => t > 0.5f ? low + 0.6f - 1.4f * worn - 0.8f : high - worn - 3 * Smooth((t + 1.5f) / 1.6f),
                    4 => MathF.Abs(MathF.Abs(x) - 4) < 1.7f || MathF.Abs(x) > 10.5f ? low * (0.6f + 0.35f * Roll((int)(x + 40) / 4, salt, 2)) - worn : 0,
                    _ => high - 0.5f * worn
                };
            }
            var holes = new List<Hole>();
            foreach (float x in (ReadOnlySpan<float>)[-8, 0, 8]) holes.Add(new(x, 0, 5.7f, 9.9f, Crown.Round));
            for (int i = 0; i < 9 && !r.Far; i++) holes.Add(new((i - 4) * 2.667f, low + 0.8f, 1.75f, 2.7f, Crown.Round));
            var s = new Stonework(stone, Times(stone, 0.88f), 0.4f) { Peeled = 0.55f, Turf = 0.35f, Thick = 0.34f, Great = r.Middle, Coarse = 1.7f };
            Fabric f = Walling(r, -half, half, 2.5f, Top, s, holes, salt, 0.72f);
            // It grows thinner with height.
            f.Bend = p => new(p.X, p.Y, p.Z * (1.12f - 0.022f * p.Y));
            f.Draw(r);
            foreach (int face in (ReadOnlySpan<int>)[-1, 1])
                foreach (Hole h in holes) Surround(r, f, h, face * 1.25f, h.W > 3 ? 0.6f : 0.28f, h.W > 3 ? 0.09f : 0.05f, Times(stone, 1.02f), face);
            if (!r.Far)
            {
                Band(r, f, -half, half, low, 0.4f, 0.24f, Times(stone, 1.03f), 1.4f, salt);
                Band(r, f, -half, half, high - 1.5f, 0.32f, 0.2f, Times(stone, 1.03f), 1.4f, salt + 1);
                foreach (float x in (ReadOnlySpan<float>)[-4, 4])
                    foreach (int face in (ReadOnlySpan<int>)[-1, 1])
                        if (Top(x) > 7)
                            Hewn.Box(new(x - 1.32f, 6.55f, face > 0 ? 1.0f : -1.62f), new(x + 1.32f, 6.95f, face > 0 ? 1.62f : -1.0f)).Worn(salt + (int)x + face, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, Times(stone, 1.03f));
            }
            Crest(r, f, 13, salt + 5, 0.5f);
            if (kind != 0) Creeper(r, f, 1, side > 0 ? -half + 0.12f : half - 2.6f, side > 0 ? -half + 2.6f : half - 0.12f, 8, salt + 6, 40);
            Strew(r, kind == 0 ? 5 : 26, KitMaterial.Ashlar, stone, 0.85f, salt, (a, b) => new(kind == 0 ? (a - 0.5f) * 22 : side * (1.5f + 10 * a), (b - 0.5f) * 5.2f));
        }

        /// <summary>One column on the ground, for anywhere.</summary>
        private static void FallenColumn(Relic r)
        {
            uint stone = Marble(r);
            r.Moss = 0.3f;
            int salt = r.Seed * 151 + 29, kind = r.Seed % 5, order = kind % 3;
            float radius = r.Draw(0.44f, 0.56f);
            if (r.Far)
            {
                using (r.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(-2.6f, radius * 0.7f, 0))) r.Turn(KitMaterial.Plaster, stone, 5, [new(radius, 0), new(radius * 0.9f, 5.2f)], null, 0, false, true);
                using (r.At(-3.4f, 0, 0)) r.Turn(KitMaterial.Plaster, stone, 5, [new(radius, 0), new(radius, 0.8f)]);
                return;
            }
            // Its foot still stands where it stood.
            using (r.At(-3.35f, 0, 0.1f)) Column(r, stone, radius, 8, kind == 3 ? 2.6f : 0.95f, order == 0 ? 1 : order, salt);
            Toppled(r, stone, new(-2.45f, 0), MathF.PI / 2 - 0.05f, radius * 0.95f, r.Near ? 4 : 2, r.Near ? 1.05f : 2.1f, salt, () => Capital(r, stone, radius * 0.85f, radius * (order == 2 ? 2.3f : 1.05f), order), r.Near ? a => Fluted(a, 10) : null, r.Near ? 20 : 8);
            Strew(r, 7, KitMaterial.Plaster, stone, 0.32f, salt, (a, b) => new((a - 0.5f) * 7, (b < 0.5f ? -1 : 1) * 0.95f));
            for (int i = 0; i < 7; i++) Tuft(r, new((Roll(salt, i, 1) - 0.5f) * 7, 0, (i % 2 * 2 - 1) * (0.55f + 0.3f * Roll(salt, i, 2))), 0.45f, 5, 0.05f, 0.5f, Rgb(0.46f, 0.58f, 0.26f), salt + i);
        }

        /// <summary>A heap of what used to be a building.</summary>
        private static void RubbleHeap(Relic r)
        {
            int salt = r.Seed * 157 + 31, kind = r.Seed % 5;
            uint stone = Times(Mix(Rgb(0.98f, 0.93f, 0.84f), Rgb(1.0f, 0.86f, 0.68f), r.Draw(0, 0.8f)), 0.97f);
            r.Moss = 0.2f;
            float cx = r.Draw(-0.7f, 0.7f), high = r.Draw(0.9f, 1.5f), turn = r.Draw(-0.5f, 0.5f);
            float Heap(float x, float z)
            {
                float dx = (x - cx) / 2.75f, dz = (z + x * turn * 0.3f) / 2.2f, m = MathF.Sqrt(dx * dx + dz * dz);
                return (1 - m) * high * 1.15f * (0.6f + 0.8f * Grain(new(x * 1.1f, 1, z * 1.1f), salt)) - 0.06f;
            }
            r.Mound(KitMaterial.Rubble, Times(Mix(stone, Rgb(0.80f, 0.74f, 0.60f), 0.5f), 0.95f), -2.95f, 2.95f, -2.45f, 2.45f, r.Pick(11, 6, 4), r.Pick(10, 5, 4), Heap);
            Strew(r, 40, kind % 2 == 0 ? KitMaterial.Ashlar : KitMaterial.Plaster, stone, 0.62f, salt, (a, b) => { float t = MathF.Tau * a, d = MathF.Sqrt(b); return new(cx * 0.6f + MathF.Sin(t) * 2.4f * d, MathF.Cos(t) * 2.0f * d); }, (x, z) => Math.Max(0, Heap(x, z)));
            if (kind is 1 or 3 && !r.Far)
                using (r.Within(Matrix4x4.CreateRotationX(MathF.PI / 2 - 0.35f) * Matrix4x4.CreateRotationY(1 + turn) * Matrix4x4.CreateTranslation(cx - 1.2f, 0.45f, 0.4f)))
                    r.Turn(KitMaterial.Plaster, stone, r.Pick(20, 7, 4), [new(0.42f, 0), new(0.40f, 1.7f)], r.Near ? a => Fluted(a, 10) : null, 0.4f, false, true);
            for (int i = 0; i < 6; i++) { float t = MathF.Tau * Roll(salt, i, 1), x = cx + MathF.Sin(t) * 2.2f, z = MathF.Cos(t) * 1.8f; Tuft(r, new(x, Math.Max(0, Heap(x, z)), z), 0.45f, 5, 0.05f, 0.5f, Rgb(0.46f, 0.58f, 0.26f), salt + i); }
        }
    }
}
