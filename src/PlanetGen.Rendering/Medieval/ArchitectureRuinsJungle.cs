#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>Cities under the trees: steep pyramids, towers like buds, and everywhere the roots.</summary>
    private static partial class Ruins
    {
        private static uint JungleStone(Relic r, float moss = 0.75f)
        {
            r.Moss = moss;
            r.Stain = 0.42f;
            return Times(Mix(Rgb(0.80f, 0.80f, 0.74f), Rgb(0.90f, 0.80f, 0.66f), r.Draw(0, 1)), r.Draw(0.86f, 0.98f));
        }

        /// <summary>
        /// A body whose plan is the same outline at every height, only larger or smaller, cut into wedges
        /// about its axis. Each wedge may be broken off at a height of its own.
        /// </summary>
        /// <param name="plan">Counter-clockwise seen from above, about the origin, star-shaped.</param>
        /// <param name="profile">Size and height, from the bottom up.</param>
        /// <param name="cut">Height at which the wedge that starts at this corner is broken off.</param>
        /// <param name="under">It hangs over what it stands on, and is seen from below.</param>
        private static void Wedges(Relic r, KitMaterial material, uint tint, IReadOnlyList<Vector2> plan, IReadOnlyList<Vector2> profile, Func<int, float> cut,
                                   uint core = 0, bool under = false)
        {
            int n = plan.Count;
            if (core == 0) core = tint;
            var top = new float[n];
            for (int i = 0; i < n; i++) top[i] = Math.Min(cut(i), profile[^1].Y);
            float Size(float y)
            {
                for (int k = 0; k + 1 < profile.Count; k++)
                    if (y <= profile[k + 1].Y) return Between(profile[k].X, profile[k + 1].X, (y - profile[k].Y) / Math.Max(1e-4f, profile[k + 1].Y - profile[k].Y));
                return profile[^1].X;
            }
            Vector3 P(int i, float size, float y) => new(plan[i % n].X * size, y, plan[i % n].Y * size);
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k + 1 < profile.Count; k++)
                {
                    Vector2 a = profile[k], b = profile[k + 1];
                    if (a.Y >= top[i] - 1e-3f) break;
                    float s1 = b.X, y1 = b.Y;
                    if (y1 > top[i]) { y1 = top[i]; s1 = Between(a.X, b.X, (y1 - a.Y) / Math.Max(1e-4f, b.Y - a.Y)); }
                    r.Poly(material, tint, [P(i, a.X, a.Y), P(i + 1, a.X, a.Y), P(i + 1, s1, y1), P(i, s1, y1)]);
                }
                float s = Size(top[i] - 1e-4f);
                r.Poly(material, core, [new(0, top[i], 0), P(i, s, top[i]), P(i + 1, s, top[i])]);
                if (under) r.Poly(material, core, [new(0, profile[0].Y, 0), P(i + 1, profile[0].X, profile[0].Y), P(i, profile[0].X, profile[0].Y)]);
                // Between two that were broken off at different heights the inside shows.
                int before = (i + n - 1) % n;
                float lo = Math.Min(top[i], top[before]), hi = Math.Max(top[i], top[before]);
                if (hi - lo < 0.01f) continue;
                for (int k = 0; k + 1 < profile.Count; k++)
                {
                    float y0 = Math.Max(lo, profile[k].Y), y1 = Math.Min(hi, profile[k + 1].Y);
                    if (y1 - y0 < 0.005f) continue;
                    Vector3 a = P(i, Size(y0 + 1e-4f), y0), b = P(i, Size(y1 - 1e-4f), y1), c = new(0, y1, 0), d = new(0, y0, 0);
                    if (top[i] > top[before]) r.Poly(material, core, [d, a, b, c]);
                    else r.Poly(material, core, [a, d, c, b]);
                }
            }
        }

        /// <summary>A square with its corners stepped back, half a side being 1.</summary>
        private static Vector2[] Redented(bool rich)
        {
            Vector2[] quarter = rich ? [new(1, 0.48f), new(0.92f, 0.48f), new(0.92f, 0.70f), new(0.83f, 0.70f), new(0.83f, 0.83f), new(0.70f, 0.83f), new(0.70f, 0.92f), new(0.48f, 0.92f), new(0.48f, 1)]
                : [new(1, 0.55f), new(0.84f, 0.84f), new(0.55f, 1)];
            var all = new List<Vector2>();
            for (int q = 0; q < 4; q++)
                foreach (Vector2 p in quarter)
                {
                    Vector2 v = p;
                    for (int k = 0; k < q; k++) v = new(v.Y, -v.X);
                    all.Add(v);
                }
            // Counter-clockwise from above is from +z over +x to -z.
            return all.OrderBy(v => MathF.Atan2(v.X, v.Y)).ToArray();
        }

        /// <summary>A leaf of stone, standing on the edge of a storey with its back to the next. Foot at the origin.</summary>
        private static void Leaflet(Relic r, uint tint, float wide, float high)
        {
            float w = wide / 2;
            Vector2[] line = r.Near ? [new(-w * 0.9f, 0), new(w * 0.9f, 0), new(w, high * 0.34f), new(w * 0.62f, high * 0.70f), new(0, high), new(-w * 0.62f, high * 0.70f), new(-w, high * 0.34f)]
                : [new(-w, 0), new(w, 0), new(0, high)];
            Hewn.Plate(line, Math.Min(0.34f, wide * 0.5f)).Draw(r, KitMaterial.Plaster, tint);
        }

        /// <summary>A flight of steps up the front of something, with a low wall on each side.</summary>
        /// <param name="foot">z of its foot; it climbs towards -z.</param>
        private static void Flight(Relic r, uint stone, float wide, float foot, float back, float high, int steps, int salt, float parapet = 0.55f, float harm = 0.25f)
        {
            var xs = new List<float> { -wide / 2 - 0.75f };
            // Not where the terraces behind have theirs.
            xs.AddRange(Strips(-wide / 2, wide / 2, r.Pick(1.05f, 3.5f, 20), [], 1).Select(x => MathF.Abs(x) < wide * 0.49f ? x + 0.13f : x));
            xs.Add(wide / 2 + 0.75f);
            var zs = new float[steps + 1];
            for (int i = 0; i <= steps; i++) zs[i] = Between(back, foot, i / (float)steps);
            var f = new Fabric(xs.ToArray(), zs) { Wear = r.Near ? 0.07f : 0, Salt = salt, Scale = 0.8f };
            float rise = high / steps;
            for (int i = 0; i < f.Across; i++)
                for (int k = 0; k < steps; k++)
                {
                    // A little proud of the terrace it ends on.
                    float y = high + 0.055f - rise * k;
                    bool side = i == 0 || i == f.Across - 1;
                    if (side)
                    {
                        // The side walls go up in longer stretches than the steps do.
                        int run = Math.Max(1, steps / r.Pick(9, 5, 3));
                        y = high - rise * (k / run * run) + parapet - (Roll(k / run, i, salt) < harm ? parapet + rise : 0);
                    }
                    else if (!r.Far && Grain(new(i * 0.7f, 0, k * 0.4f), salt) > 0.74f - harm * 0.4f) y -= rise * (1 + (int)(Roll(i, k, salt) * 2));
                    f.Stand(i, k, 0, Math.Max(0.12f, y), KitMaterial.Ashlar, Times(stone, (side ? 1.0f : 0.94f) + 0.08f * Roll(i, k, salt + 1)));
                }
            f.Draw(r);
        }

        private static void TemplePyramid(Relic r)
        {
            uint stone = JungleStone(r, 0.7f);
            int salt = r.Seed * 37 + 13, kind = r.Seed % 5, tiers = kind switch { 1 => 9, 3 => 5, 4 => 7, _ => 6 };
            bool fourWay = kind == 1, comb = kind != 1;
            float hx = fourWay ? 14.2f : 15.0f, hz = fourWay ? 14.2f : 14.0f, zc = fourWay ? 0 : -2.6f, total = kind switch { 1 => 17, 3 => 13.5f, 4 => 21, _ => 19 } + r.Draw(-1, 1);
            float high = total / tiers, topHalf = fourWay ? 5.4f : 5.0f, run = (hx - topHalf) / tiers, batter = high * 0.16f, ledge = run - batter;
            float slumpX = r.Chance(0.5f) ? 1 : -1, slumpZ = r.Draw(-1, 0.5f), slump = kind == 3 ? 1 : r.Draw(0.1f, 0.65f);
            var s = new Stonework(stone, Times(stone, 0.85f), 0.42f) { Peeled = 0.12f, Turf = 0.32f };
            float x = hx, z = hz, y = 0;
            var tops = new List<Fabric>();
            for (int t = 0; t < tiers; t++)
            {
                bool last = t == tiers - 1;
                float tx = x, tz = z;
                float Broken(float px, float pz)
                {
                    float corner = Smooth((MathF.Abs(px) / tx + MathF.Abs(pz) / tz - 1.5f) / 0.45f);
                    float fall = Smooth(1.05f - Vector2.Distance(new(px / hx, pz / hz), new(slumpX, slumpZ)) / 0.75f) * slump;
                    return last ? 1.4f * Grain(new(px, 1, pz), salt) : Grain(new(px * 0.4f, t, pz * 0.4f), salt) * 2.4f + corner * 2.5f * Grain(new(px, t, pz), salt) + fall * (high / 0.42f) * 0.8f;
                }
                using (r.At(0, 0, zc))
                    tops.Add(Tier(r, x, z, y, y + high, ledge, 0.16f, r.Pick(1.55f, 4.2f, 60), s, last, salt + t * 7, r.Far ? (_, _) => 0 : Broken, Math.Max(0, y - high)));
                y += high;
                x -= run;
                z -= run;
            }
            float topX = x + run - batter, topZ = z + run - batter;

            // The stair stands before the steps of the pyramid and is steeper than anyone likes.
            float front = zc + hz + (fourWay ? 2.6f : 3.4f), back = zc + topZ - 1.0f;
            for (int side = 0; side < (fourWay && !r.Far ? 4 : 1); side++)
                using (r.At(0, 0, 0, side * MathF.PI / 2))
                    Flight(r, Times(stone, 1.04f), fourWay ? 5.4f : 7.0f, front, back, total, r.Pick(fourWay ? 26 : 40, 13, 7), salt + side, 0.5f, side == 0 ? 0.2f : 0.5f);

            // The house of the god on top, dark inside, and over it the comb that made it seen from the next city.
            float wx = topX - 1.0f, wz = topZ - (fourWay ? 1.3f : 1.6f), wall = r.Draw(3.4f, 4.0f), zh = zc - (fourWay ? 0 : 0.7f);
            var plaster = new Stonework(Mix(stone, Rgb(0.95f, 0.86f, 0.74f), 0.5f), Times(stone, 0.85f), 0.42f) { Peeled = 0.5f, Turf = 0.5f, Thick = 0.25f };
            float harmX = slumpX;
            float Holds(float px, float full) => full - (kind == 3 ? full * 0.75f * Smooth((px * harmX + 1) / 3) : 0.8f * Wave(px * 0.8f, salt));
            using (r.At(0, y - 0.4f, zh))
            {
                Hole[] doors = fourWay || r.Seed % 2 == 0 ? [new(0, 0, 1.7f, 2.7f, Crown.Flat), new(-wx * 0.62f, 0, 1.2f, 2.5f, Crown.Flat), new(wx * 0.62f, 0, 1.2f, 2.5f, Crown.Flat)] : [new(0, 0, 1.9f, 2.9f, Crown.Flat)];
                Fabric f;
                using (r.At(0, 0, wz - 0.5f)) { f = Walling(r, -wx, wx, 1.0f, p => Holds(p, wall + 0.8f), plaster, doors, salt + 50, 0.75f); f.Draw(r); Crest(r, f, 8, salt + 51); }
                using (r.At(0, 0, -wz + 0.5f, MathF.PI)) Walling(r, -wx, wx, 1.0f, p => Holds(-p, wall + 0.8f), plaster, [], salt + 52, 0.9f).Draw(r);
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    using (r.At(e * (wx - 0.5f), 0, 0, e * MathF.PI / 2)) Walling(r, -wz + 1.0f, wz - 1.0f, 1.0f, _ => Holds(e * wx, wall + 0.8f) - 0.05f, plaster, [], salt + 54 + e, 1.2f).Draw(r);
                if (kind != 3)
                {
                    // The upper zone leans inwards, with a heavy moulding above the doors.
                    foreach (float at in (ReadOnlySpan<float>)[wall - 0.35f, wall + 1.75f])
                    {
                        if (r.Far) break;
                        float grow = at < wall ? 0.16f : -0.62f;
                        int n = r.Pick(6, 1, 1);
                        for (int i = 0; i < n; i++)
                        {
                            if (r.Near && Roll(salt, i, (int)(at * 7)) < 0.22f) continue;
                            float a = Between(-wx - grow, wx + grow, i / (float)n), b = Between(-wx - grow, wx + grow, (i + 1f) / n);
                            Hewn.Box(new(a, at, wz + grow - 0.7f), new(b, at + 0.34f, wz + grow)).Draw(r, KitMaterial.Plaster, Times(plaster.Skin, 1.02f));
                        }
                    }
                    Hewn.Taper(2 * wx - 0.24f, 2 * wz - 0.24f, 2 * wx - 1.5f, 2 * wz - 1.5f, wall - 0.3f, wall + 2.1f).Worn(salt, r.Near ? 3 : 0, 0.1f).Draw(r, KitMaterial.Ashlar, stone);
                    if (r.Near && comb)
                    {
                        // A mask over the middle door: the god himself, in plaster.
                        var mask = new Clay();
                        KingsHead(mask, Vector3.Zero, 1.0f, true, false, false);
                        mask.Slab(0, 0.62f, -0.1f, 0.75f, 0.2f, 0.3f, 0.08f, 0.05f);
                        mask.Mirror = true;
                        mask.Slab(0.62f, 0.0f, -0.05f, 0.15f, 0.42f, 0.2f, 0.08f, 0.04f);
                        using (r.Within(Matrix4x4.CreateScale(1.35f) * Matrix4x4.CreateRotationX(-0.1f) * Matrix4x4.CreateTranslation(0, wall + 0.85f, wz - 0.42f)))
                            mask.Draw(r, KitMaterial.Plaster, Times(plaster.Skin, 0.82f), new(-1.1f, -0.8f, -0.7f), new(1.1f, 1.0f, 0.8f), 0.045f, 900, p => p.Z > 0.1f && MathF.Abs(p.X) < 0.4f ? 3 : 1);
                    }
                }
                if (comb)
                {
                    float ch = kind == 3 ? 3 : r.Draw(4.6f, 6.2f), cw = wx * 0.86f;
                    Hole[] windows = r.Far ? [] : Enumerable.Range(0, 8).Select(i => new Hole((i % 4 - 1.5f) * cw * 0.46f, wall + (i < 4 ? 2.6f : 4.5f), cw * 0.17f, 1.05f, Crown.Flat)).ToArray();
                    using (r.At(0, 0, -wz * 0.30f))
                    {
                        Fabric c = Walling(r, -cw, cw, 1.1f, p => wall + 1.6f + ch * (1 - 0.35f * MathF.Pow(MathF.Abs(p) / cw, 3)) - 2.2f * Wave(p * 0.6f + 9, salt) * (p * harmX > 0 ? 1.4f : 0.4f), plaster, windows, salt + 60, 0.7f, kind == 3 ? 0 : wall + 1.0f);
                        c.Bend = p => new(p.X * (1 - 0.02f * (p.Y - wall)), p.Y, p.Z * (1 - 0.06f * (p.Y - wall)));
                        c.Draw(r);
                        Crest(r, c, 7, salt + 61, 0.5f, true);
                    }
                }
            }
            // Green on every ledge, and one great fig that has found its way in.
            if (r.Near)
            {
                for (int t = 0; t < tops.Count - 1; t++) using (r.At(0, 0, zc)) Crest(r, tops[t], 13, salt + 70 + t, 0.6f, t % 2 == 0);
                using (r.At(0, 0, zc)) FigRoots(r, tops[1], hx * 0.62f * -slumpX, 2.4f, 4, 0.42f, salt + 80);
            }
            float Heap(float px, float pz)
            {
                float d = Vector2.Distance(new(px, pz), new(slumpX * hx, zc + slumpZ * hz)) / 9.5f, out_ = Math.Max(MathF.Abs(px) - hx, MathF.Abs(pz - zc) - hz);
                return (1.15f - d) * slump * 4.2f * (0.6f + 0.6f * Grain(new(px * 0.4f, 0, pz * 0.4f), salt)) - Math.Max(0, out_) * 1.1f - 0.15f;
            }
            if (!r.Far)
            {
                float cx = slumpX * hx, cz = zc + slumpZ * hz;
                r.Mound(KitMaterial.Rubble, Times(stone, 0.95f), Math.Max(-17.8f, cx - 11), Math.Min(17.8f, cx + 11), Math.Max(-17.8f, cz - 11), Math.Min(17.8f, cz + 11), r.Pick(17, 7, 1), r.Pick(17, 7, 1), Heap);
            }
            Strew(r, 26, KitMaterial.Ashlar, stone, 0.8f, salt, (a, b) => new(Math.Clamp(slumpX * hx + (a - 0.5f) * 11, -17.4f, 17.4f), Math.Clamp(zc + slumpZ * hz + (b - 0.5f) * 14, -17.4f, 17)), (px, pz) => Math.Max(0, Heap(px, pz)));
        }

        /// <summary>
        /// The front of a doorway in their manner: two colonnettes, a lintel, and over it a gable like a
        /// flame. In its own frame, wall behind z = 0.
        /// </summary>
        private static void Portal(Relic r, uint stone, float wide, float high, bool open, bool gable, int salt)
        {
            float half = wide / 2, d = 0.85f;
            if (r.Far)
            {
                Hewn.Box(new(-half - 0.6f, 0, -0.3f), new(half + 0.6f, high + (gable ? 1.6f : 0.4f), d)).Draw(r, KitMaterial.Ashlar, stone);
                return;
            }
            uint pale = Times(stone, 1.06f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                Hewn.Box(new(s * (half + 0.42f) - 0.36f, 0, -0.4f), new(s * (half + 0.42f) + 0.36f, high + 0.1f, d)).Worn(salt + s, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Ashlar, stone);
                using (r.At(s * (half - 0.06f), 0, d - 0.2f))
                    r.Turn(KitMaterial.Plaster, pale, r.Pick(8, 5, 4), r.Near
                        ? [new(0.17f, 0), new(0.17f, 0.3f), new(0.12f, 0.34f), new(0.12f, high * 0.45f), new(0.16f, high * 0.48f), new(0.16f, high * 0.54f), new(0.12f, high * 0.57f), new(0.12f, high - 0.3f), new(0.18f, high)]
                        : [new(0.14f, 0), new(0.14f, high)]);
            }
            Hewn.Box(new(-half - 0.85f, high - 0.02f, -0.34f), new(half + 0.85f, high + 0.62f, d + 0.12f)).Worn(salt + 3, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, pale);
            if (!open)
                Hewn.Box(new(-half, 0, -0.3f), new(half, high, 0.22f)).Draw(r, KitMaterial.Plaster, Times(stone, 0.9f));
            else
                r.Poly(KitMaterial.Iron, Rgb(0.2f, 0.2f, 0.17f), [new(-half - 0.1f, 0, 0.03f), new(half + 0.1f, 0, 0.03f), new(half + 0.1f, high + 0.05f, 0.03f), new(-half - 0.1f, high + 0.05f, 0.03f)]);
            if (!open && r.Near)
                foreach (float x in (ReadOnlySpan<float>)[-0.5f, 0, 0.5f])
                    Hewn.Box(new(x * half * 1.25f - 0.07f, 0.1f, 0.2f), new(x * half * 1.25f + 0.07f, high - 0.15f, 0.31f)).Draw(r, KitMaterial.Plaster, Times(stone, 1.02f));
            if (!gable) return;
            using (r.At(0, 0, d - 0.42f)) Flame(r, stone, half + 0.95f, high + 0.55f, 0.36f);
        }

        /// <summary>A gable drawn up to a point like a flame, framed by the bodies of two serpents that rear up at its ends.</summary>
        /// <param name="z">How far its face stands before the local origin.</param>
        private static void Flame(Relic r, uint stone, float half, float y, float z)
        {
            int n = r.Pick(7, 4, 2);
            float up = half * 1.45f;
            Vector2 Edge(float t) => new(half * MathF.Pow(1 - MathF.Pow(t, 1.8f), 1.12f), y + up * t);
            // Laid in level strips, for one flat face cannot have such an outline.
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Edge(i / (float)n), b = Edge((i + 1f) / n);
                Hewn.Plate(i == n - 1 ? [new(-a.X, a.Y), new(a.X, a.Y), new(0, b.Y)] : [new(-a.X, a.Y), new(a.X, a.Y), new(b.X, b.Y), new(-b.X, b.Y)], 0.6f).Shifted(r, KitMaterial.Plaster, stone, new(0, 0, z - 0.3f));
            }
            if (!r.Near) return;
            var rib = new List<Vector3>();
            for (int i = 0; i <= n; i++) rib.Add(new(Edge(i / (float)n), z));
            for (int i = n - 1; i >= 0; i--) rib.Add(rib[i] with { X = -rib[i].X });
            rib.Insert(0, rib[0] + new Vector3(0.26f, 0.40f, 0.04f));
            rib.Add(rib[^1] + new Vector3(-0.26f, 0.40f, 0.04f));
            r.Vine(KitMaterial.Plaster, Times(stone, 1.06f), rib, _ => half * 0.075f, 5);
        }

        private static void TempleTower(Relic r)
        {
            uint stone = JungleStone(r, 0.72f);
            int salt = r.Seed * 29 + 17, kind = r.Seed % 5;
            bool faces = kind is 0 or 3;
            // Two terraces, a stair on each side.
            var s = new Stonework(stone, Times(stone, 0.85f), 0.42f) { Peeled = 0.1f, Turf = 0.35f };
            float h1 = r.Draw(1.7f, 2.1f), h2 = r.Draw(1.6f, 2.2f);
            Fabric low = Tier(r, 9.9f, 9.9f, 0, h1, 1.9f, 0.14f, r.Pick(1.6f, 4.5f, 9), s, false, salt, (x, z) => 2.6f * Grain(new(x * 0.5f, 0, z * 0.5f), salt) * (MathF.Abs(x) + MathF.Abs(z) > 14 ? 1.5f : 0.7f));
            Fabric upper = Tier(r, 7.8f, 7.8f, h1, h1 + h2, 1.2f, 0.14f, r.Pick(1.7f, 4.5f, 9), s, true, salt + 1, (x, z) => 2.6f * Grain(new(x * 0.5f, 4, z * 0.5f), salt) * Smooth((Math.Max(MathF.Abs(x), MathF.Abs(z)) - 5.4f) / 1.2f), 0);
            float y = h1 + h2;
            for (int side = 0; side < r.Pick(4, 4, 1); side++)
                using (r.At(0, 0, 0, side * MathF.PI / 2))
                    Flight(r, Times(stone, 1.03f), 2.6f, 10.9f, 7.0f, y, r.Pick(11, 5, 3), salt + side, 0.35f, 0.3f);

            // The tower: a square with stepped corners that swells and closes like a bud.
            float a = 3.9f, body = r.Draw(4.4f, 5.0f), grow = r.Draw(0.95f, 1.12f);
            int storeys = r.Far ? 3 : 5;
            var profile = new List<Vector2>();
            void Storey(float size, float from, float high)
            {
                if (r.Near) profile.AddRange([new(size * 1.07f, from), new(size * 1.07f, from + high * 0.08f), new(size, from + high * 0.13f), new(size, from + high * 0.74f), new(size * 1.05f, from + high * 0.8f), new(size * 1.13f, from + high * 0.88f), new(size * 1.13f, from + high * 0.97f)]);
                else if (r.Middle) profile.AddRange([new(size, from), new(size, from + high * 0.76f), new(size * 1.12f, from + high * 0.9f)]);
                else profile.AddRange([new(size, from), new(size * 1.05f, from + high * 0.97f)]);
            }
            Storey(a, 0, body);
            float at = body, big = a;
            var marks = new List<(float Size, float Y, float High, float Below)>();
            for (int t = 0; t < storeys; t++)
            {
                float f = (t + 1f) / (storeys + 1), size = a * 0.95f * MathF.Pow(1 - f * f, 0.62f), high = (r.Far ? 3.0f : 2.2f * (1 - 0.45f * f)) * (faces && t == 0 && !r.Far ? 1.7f : 1) * grow;
                marks.Add((size, at, high, big));
                Storey(size, at, high);
                (at, big) = (at + high, size);
            }
            // A lotus closes it.
            if (r.Near) profile.AddRange([new(big * 0.70f, at), new(big * 0.92f, at + 0.35f), new(big * 0.86f, at + 0.75f), new(big * 0.46f, at + 1.1f), new(big * 0.50f, at + 1.35f), new(big * 0.30f, at + 1.75f)]);
            else profile.AddRange([new(big * 0.80f, at), new(big * 0.80f, at + 0.7f)]);
            float peak = at + 2.7f;
            profile.Add(new(big * 0.06f, peak));
            Vector2[] plan = Redented(r.Near);
            float gone = kind switch { 1 => 0.55f, 2 => 0.18f, 4 => 0.4f, _ => 0 }, way = r.Draw(-2.5f, 2.5f);
            float Cut(int i)
            {
                if (gone == 0) return peak;
                Vector2 p = plan[i];
                float angle = MathF.Atan2(p.X, p.Y) - way, close = 0.5f + 0.5f * MathF.Cos(angle);
                float keep = 1 - gone * (0.55f + 0.75f * MathF.Pow(close, 2)) - 0.10f * Roll(i, salt, 3);
                return Course(peak * Math.Max(0.32f, keep) + 0.001f, 0.42f);
            }
            using (r.At(0, y - 0.05f, 0))
            {
                Wedges(r, KitMaterial.Ashlar, stone, plan, profile, r.Far && gone < 0.3f ? _ => 1e3f : Cut, Times(stone, 0.88f));
                if (!r.Far)
                {
                    // A stone leaf on every corner of every storey, and a larger one in the middle of its sides.
                    foreach (var (size, from, high, below) in marks)
                        for (int k = 0; k < 8; k++)
                        {
                            bool corner = k % 2 == 1;
                            if (r.Middle && !corner || faces && !corner && from <= marks[1].Y) continue;
                            float angle = MathF.Tau * k / 8, d = below * (corner ? 1.20f : 1.02f);
                            Vector2 p = new(MathF.Sin(angle), MathF.Cos(angle));
                            int near = 0;
                            for (int i = 0; i < plan.Length; i++) if (Vector2.Dot(Vector2.Normalize(plan[i]), p) > Vector2.Dot(Vector2.Normalize(plan[near]), p)) near = i;
                            if (Math.Min(Cut(near), Cut((near + plan.Length - 1) % plan.Length)) < from + high * 0.7f || Roll(salt, k, (int)(from * 10)) < 0.15f) continue;
                            using (r.Within(Matrix4x4.CreateRotationX(-0.10f) * Matrix4x4.CreateTranslation(0, from - 0.04f, d) * Matrix4x4.CreateRotationY(angle)))
                                Leaflet(r, Times(stone, 0.92f), below * (corner ? 0.36f : 0.62f), high * (corner ? 0.72f : 0.86f));
                        }
                    // The four faces of the king who looks to all quarters of his land.
                    if (faces)
                        for (int side = 0; side < 4; side++)
                        {
                            var (size, from, high, _) = marks[0];
                            using (r.Within(Matrix4x4.CreateScale(high * 0.86f) * Matrix4x4.CreateTranslation(0, from + high * 0.42f, size * 0.93f) * Matrix4x4.CreateRotationY(side * MathF.PI / 2)))
                                TowerFace(r, Times(stone, 0.92f), salt + side, r.Pick(950, 170, 0));
                        }
                    for (int side = 0; side < 4; side++)
                        using (r.At(0, 0, 0, side * MathF.PI / 2))
                        using (r.At(0, 0.0f, a * 1.0f))
                            Portal(r, stone, 1.35f, 2.6f, side == 0, side == 0 || Roll(salt, side, 9) < 0.75f, salt + 9 * side);
                }
                else using (r.At(0, 0, a)) Portal(r, stone, 1.35f, 2.6f, true, true, salt);
            }
            if (r.Near)
            {
                Crest(r, low, 26, salt + 3, 0.5f, true);
                Vector2 d = new(MathF.Sin(way), MathF.Cos(way));
                for (int i = 0; i < 12; i++)
                {
                    float up = Cut(i * plan.Length / 12);
                    Vector2 p = plan[i * plan.Length / 12] * a * 0.42f;
                    if (gone > 0.15f) Tuft(r, new(p.X, y + up - 0.08f, p.Y), 0.7f, 6, 0.12f, 1, Leaf(salt + i), salt + i);
                }
                if (kind is 1 or 2 or 4) 
                {
                    int Towards(float angle)
                    {
                        int at = 0;
                        Vector2 p = new(MathF.Sin(angle), MathF.Cos(angle));
                        for (int i = 0; i < plan.Length; i++) if (Vector2.Dot(Vector2.Normalize(plan[i]), p) > Vector2.Dot(Vector2.Normalize(plan[at]), p)) at = i;
                        return at;
                    }
                    float Reach(float angle, float up)
                    {
                        float size = profile[^1].X;
                        for (int k = 0; k + 1 < profile.Count; k++) if (up <= profile[k + 1].Y) { size = Math.Max(profile[k].X, profile[k + 1].X); break; }
                        return size * plan[Towards(angle)].Length();
                    }
                    RootsOn(r, y, Reach, Cut(Towards(way + 0.3f)) + 0.1f, way + 0.3f, salt);
                }
            }
            float hx = MathF.Sin(way), hz = MathF.Cos(way);
            Strew(r, (int)(10 + 40 * gone), KitMaterial.Ashlar, stone, 0.75f, salt, (u, v) =>
            {
                float t = way + (u - 0.5f) * 1.5f, d = 5.8f + 1.9f * v;
                return new(MathF.Sin(t) * d, MathF.Cos(t) * d);
            }, (px, pz) => upper.Over(px * 1.03f, pz * 1.03f) - 0.08f);
            Strew(r, 12, KitMaterial.Ashlar, stone, 0.7f, salt + 1, (u, v) => new(Math.Clamp(hx * 10.4f + (u - 0.5f) * 8, -10.8f, 10.8f), Math.Clamp(hz * 10.4f + (v - 0.5f) * 8, -10.8f, 10.8f)));
        }

        /// <summary>The broad face of a god-king, smiling with closed lips, about 1.6 units high with its diadem.</summary>
        private static void TowerFace(Relic r, uint tint, int salt, int most, bool crown = true)
        {
            var c = new Clay();
            KingsHead(c, Vector3.Zero, 1, true, false, false);
            if (crown)
            {
                c.Ball(0, 0.37f, -0.12f, 0.46f, 0.10f, 0.50f, 0.03f);
                c.Ball(0, 0.62f, -0.14f, 0.40f, 0.30f, 0.44f, 0.05f);
            }
            else c.Slab(0, 0.42f, -0.10f, 0.44f, 0.13f, 0.44f, 0.12f, 0.02f);
            c.Slab(0, -0.05f, -0.30f, 0.52f, 0.62f, 0.14f, 0.05f, 0.05f);
            c.Mirror = true;
            c.Ball(0.16f, -0.27f, 0.28f, 0.10f, 0.05f, 0.08f, 0.05f);
            c.Ball(0.06f, -0.12f, 0.42f, 0.06f, 0.045f, 0.06f, 0.04f);
            if (crown) c.Limb(new(0.47f, 0.05f, -0.05f), new(0.45f, -0.52f, 0.02f), 0.075f, 0.06f, 0.04f);
            for (int i = 0; i < 3 && crown; i++) c.Limb(new(0.05f + 0.13f * i, 0.42f, 0.36f - 0.05f * i * i), new(0.05f + 0.13f * i, 0.58f - 0.03f * i, 0.30f - 0.06f * i * i), 0.05f, 0.02f, 0.02f);
            c.Mirror = false;
            c.Weather = p => 0.03f * (Grain(p * 3, salt) - 0.4f);
            c.Draw(r, KitMaterial.Plaster, tint, new(-0.66f, -0.72f, -0.5f), new(0.66f, 1.0f, 0.6f), r.Pick(0.036f, 0.09f, 1), most, p => p.Z > 0.1f && p.Y < 0.4f ? 4 : 1, 40);
        }

        /// <summary>Roots down the side of a tower, which has no flat face to follow.</summary>
        /// <param name="reach">How far out the tower stands, by direction and height.</param>
        private static void RootsOn(Relic r, float foot, Func<float, float, float> reach, float top, float way, int salt)
        {
            uint bark = Rgb(0.98f, 0.96f, 0.88f);
            for (int n = 0; n < 7; n++)
            {
                float goal = way + (n - 3) * 0.23f + (Roll(salt, n, 1) - 0.5f) * 0.2f, thick = Between(0.10f, 0.24f, Roll(salt, n, 2));
                var path = new List<Vector3>();
                for (int j = 0; j <= 9; j++)
                {
                    float t = j / 9f, turn = Between(way, goal, MathF.Sqrt(t)) + 0.1f * (Wave(j * 0.9f, salt + n) - 0.5f), up = top * (1 - t);
                    // Out over the mouldings, and round the stepped corners.
                    float d = Math.Max(reach(turn, up), Math.Max(reach(turn - 0.12f, up - 0.4f), reach(turn + 0.12f, up + 0.4f))) + thick * 0.6f;
                    path.Add(new(MathF.Sin(turn) * d, foot + up, MathF.Cos(turn) * d));
                }
                path.Add(path[^1] * new Vector3(1.12f, 1, 1.12f) + new Vector3(0, -thick, 0));
                r.Vine(KitMaterial.Timber, Times(bark, 0.85f + 0.25f * Roll(salt, n, 3)), path, t => thick * (1 - 0.4f * t), 5);
            }
        }

        private static void TempleGallery(Relic r)
        {
            uint stone = JungleStone(r, 0.8f);
            int salt = r.Seed * 41 + 23;
            float half = 12.7f, wall = r.Draw(2.7f, 3.0f), plinth = 0.62f, ruinAt = r.Draw(-0.75f, 0.75f) * half, ruin = r.Draw(4.0f, 6.5f);
            bool pillars = r.Seed % 2 == 0;
            // Across: the back wall, the passage under its stepped vault, the pillars or the wall with windows.
            int cells = r.Pick(9, 4, 3);
            var zs = new float[cells + 1];
            for (int k = 0; k <= cells; k++) zs[k] = Between(-2.6f, 2.6f, k / (float)cells);
            float bay = 1.9f, post = 0.55f;
            var holes = new List<Hole>();
            for (float x = -half + 1.4f; x < half - 1; x += bay) holes.Add(new(x, plinth, bay - post, wall - 0.35f, Crown.Flat));
            var xs = r.Far ? Strips(-half, half, 4.3f, [], 1) : Strips(-half, half, r.Pick(1.25f, 3, 5), holes, 1);
            var f = new Fabric(xs, zs) { Wear = r.Near ? 0.07f : 0, Salt = salt, Turf = r.Far ? 0 : 0.35f };
            float Outer(float z) { float t = Math.Min(1, MathF.Abs(z) / 2.6f); return wall + plinth + 0.25f + 2.5f * MathF.Pow(1 - t * t, 0.75f); }
            float Inner(float z) { float t = Math.Min(1, MathF.Abs(z) / 1.75f); return wall + plinth + 1.9f * (1 - t); }
            for (int i = 0; i < f.Across; i++)
            {
                float x = (xs[i] + xs[i + 1]) / 2, harm = 1.15f - MathF.Abs(x - ruinAt) / ruin + 0.5f * (Wave(x * 0.8f, salt) - 0.5f);
                for (int k = 0; k < cells; k++)
                {
                    float z = (zs[k] + zs[k + 1]) / 2;
                    bool back = z < -1.7f, front = z > 1.7f;
                    uint tint = Times(stone, 0.93f + 0.1f * Roll(i, k, salt));
                    if (back || front)
                    {
                        float top = harm < 0.2f ? Outer(z) : plinth + (wall + 0.3f) * Math.Clamp(1.5f - harm * (front ? 1.35f : 1.05f) - 0.25f * Roll(i / 2, front ? 1 : 0, salt + 2), 0.08f, 1);
                        top = harm < 0.2f ? top : Course(top, 0.42f);
                        f.Stand(i, k, 0, top, KitMaterial.Ashlar, tint);
                        if (r.Far) continue;
                        foreach (Hole h in holes)
                            if (front && MathF.Abs(x - h.X) < h.W / 2) f.Take(i, k, pillars ? h.Y : h.Y + 0.75f, pillars ? h.Y : h.Y + 0.75f, h.Top, h.Top);
                    }
                    else
                    {
                        f.Stand(i, k, 0, plinth, KitMaterial.Ashlar, Times(tint, 0.9f));
                        // The stones of the vault were only laid over each other, so it goes from the crown down.
                        float crown = 1 - Math.Min(1, MathF.Abs(z) / 1.75f);
                        if (harm < 0.2f - 0.25f * crown) f.Stand(i, k, Inner(z), Outer(z), KitMaterial.Ashlar, tint);
                    }
                }
            }
            f.Draw(r);
            if (r.Far)
            {
                // What makes it a gallery from afar are the dark openings.
                foreach (Hole h in holes)
                    if (f.Touch(h.X - h.W / 2, h.Top + 0.1f, 1) > 2.5f && f.Touch(h.X + h.W / 2, h.Top + 0.1f, 1) > 2.5f)
                        r.Poly(KitMaterial.Iron, Rgb(0.24f, 0.23f, 0.19f), [new(h.X - h.W / 2, h.Y + (pillars ? 0 : 0.75f), 2.61f), new(h.X + h.W / 2, h.Y + (pillars ? 0 : 0.75f), 2.61f), new(h.X + h.W / 2, h.Top, 2.61f), new(h.X - h.W / 2, h.Top, 2.61f)]);
                return;
            }
            if (!pillars && r.Near)
                foreach (Hole h in holes)
                {
                    // Turned stone bars in the windows.
                    if (float.IsNaN(f.Touch(h.X, h.Top + 0.12f, 1)) || f.Touch(h.X, h.Top + 0.12f, 1) < 1.7f) continue;
                    for (int b = 0; b < 3; b++)
                        if (Roll(salt, (int)(h.X * 10), b) > 0.25f)
                            using (r.At(h.X + (b - 1) * h.W * 0.29f, h.Y + 0.73f, 2.15f))
                                r.Turn(KitMaterial.Plaster, Times(stone, 1.05f), 5, [new(0.12f, 0), new(0.08f, 0.35f), new(0.13f, 0.8f), new(0.11f, h.Top - h.Y - 0.72f)]);
                }
            // The row of little flames along the ridge.
            for (float x = -half + 0.4f; x < half && r.Near; x += 0.62f)
            {
                int i = Math.Clamp(f.Column(x), 0, f.Across - 1), k = cells / 2;
                float top = f.Top(i, k);
                if (top < wall + 2 || Roll(salt, (int)(x * 10), 5) < 0.3f) continue;
                using (r.At(x, top - 0.05f, 0, MathF.PI / 2))
                    Hewn.Taper(0.3f, 0.34f, 0.14f, 0.06f, 0, 0.55f).Draw(r, KitMaterial.Plaster, Times(stone, 1.04f));
            }
            Crest(r, f, 18, salt + 5, 0.55f, true);
            FigRoots(r, f, ruinAt > 0 ? r.Draw(-9, -5) : r.Draw(5, 9), 2.2f, 5, 0.42f, salt + 6);
            float Heap(float x, float z) => (1 - MathF.Sqrt(MathF.Pow((x - ruinAt) / ruin, 2) + MathF.Pow((z - 0.4f) / 3.2f, 2))) * 2.0f * (0.6f + 0.7f * Grain(new(x * 0.7f, 0, z * 0.7f), salt)) + (MathF.Abs(z) < 2.5f ? 0.45f : -0.1f);
            r.Mound(KitMaterial.Rubble, Times(stone, 0.95f), Math.Max(-12.9f, ruinAt - ruin), Math.Min(12.9f, ruinAt + ruin), -3.4f, 3.45f, r.Pick(12, 4, 1), r.Pick(7, 3, 1), Heap);
            Strew(r, 15, KitMaterial.Ashlar, stone, 0.7f, salt, (a, b) => new(Math.Clamp(ruinAt + (a - 0.5f) * 2 * ruin, -12.6f, 12.6f), Between(-3.3f, 3.6f, b)), (x, z) => Math.Max(0, Heap(x, z)));
        }

        private static void MossGate(Relic r)
        {
            uint stone = JungleStone(r, 0.85f);
            int salt = r.Seed * 67 + 5, kind = r.Seed % 5;
            bool faces = kind is 0 or 2;
            float wing = r.Draw(3.0f, 3.6f), door = 1.75f, head = 3.1f, tilt = r.Chance(0.5f) ? 1 : -1;
            var s = new Stonework(stone, Times(stone, 0.86f), 0.42f) { Peeled = 0.5f, Turf = 0.5f, Thick = 0.4f };
            var gate = new Hole(0, 0, door, head, Crown.Corbel);
            Fabric f = Walling(r, -4.2f, 4.2f, 3.2f, x =>
            {
                float t = MathF.Abs(x);
                return t < 1.75f ? 4.9f : wing + 0.6f - (x * tilt > 0 ? 0.55f * (t - 1.75f) * (kind == 4 ? 1.6f : 0.6f) : 0.15f * t) - 0.8f * Wave(x * 0.9f, salt);
            }, s, [gate], salt, 0.62f);
            f.Draw(r);
            if (!r.Far)
                foreach (int side in (ReadOnlySpan<int>)[0, 1])
                    using (r.At(0, 0, 0, side * MathF.PI))
                    using (r.At(0, 0, 1.58f))
                    {
                        foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                        {
                            Hewn.Box(new(e * (door / 2 + 0.42f) - 0.34f, 0, -0.3f), new(e * (door / 2 + 0.42f) + 0.34f, head + 0.05f, 0.42f)).Worn(salt + e, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, Times(stone, 1.03f));
                            if (r.Near && e * tilt < 0 || r.Near && kind < 3)
                            {
                                // Dancers in the niches, worn to shadows.
                                var d = new Clay();
                                Dancer(d, e);
                                d.Weather = p => 0.02f * (Grain(p * 5, salt) - 0.5f);
                                using (r.Within(Matrix4x4.CreateScale(1.15f) * Matrix4x4.CreateTranslation(e * 2.55f, 0.45f, 0.02f)))
                                    d.Draw(r, KitMaterial.Plaster, Times(stone, 1.08f), new(-0.55f, -0.05f, -0.2f), new(0.55f, 1.95f, 0.4f), 0.045f, 195, p => p.Z < 0 ? 0.3f : p.Y > 1.4f ? 4 : 1);
                            }
                        }
                        if (side == 0 || kind != 1)
                        {
                            float half = door / 2 + 1.05f;
                            Hewn.Box(new(-half, head, -0.25f), new(half, head + 0.6f, 0.55f)).Worn(salt + 3, r.Near ? 1 : 0, 0).Draw(r, KitMaterial.Plaster, Times(stone, 1.05f));
                            Flame(r, stone, half, head + 0.49f, 0.36f);
                        }
                    }
            else
                // Of the porch no more than its bright front.
                foreach (int side in (ReadOnlySpan<int>)[0, 1])
                    if (side == 0 || kind != 1)
                        using (r.At(0, 0, 0, side * MathF.PI))
                        {
                            float half = door / 2 + 1.05f, y0 = head + 0.6f, tip = head + 0.5f + half * 1.45f;
                            Hewn.Plate([new(-half, head), new(half, head), new(half, y0), new(half * 0.74f, y0 + (tip - y0) * 0.42f), new(0, tip), new(-half * 0.74f, y0 + (tip - y0) * 0.42f), new(-half, y0)], 0.7f)
                                .Shifted(r, KitMaterial.Plaster, Times(stone, 1.03f), new(0, 0, 1.75f));
                        }
            // The tower over the passage.
            Vector2[] plan = Redented(r.Near);
            float a = 1.5f, y = 4.3f, up = r.Draw(4.4f, 5.4f);
            // With faces it is one tall storey under a crown of leaves, else three that grow smaller.
            float first = faces ? 0.60f : 0.36f;
            List<Vector2> profile = r.Near
                ? [new(a, 0), new(a, up * (first - 0.08f)), new(a * 1.12f, up * (first - 0.03f)), new(a * 1.12f, up * first), new(a * 0.88f, up * (first + 0.01f)), new(a * 0.84f, up * (first + 0.15f)), new(a * 0.94f, up * (first + 0.19f)),
                   new(a * 0.66f, up * (first + 0.20f)), new(a * 0.58f, up * (first + 0.28f)), new(a * 0.42f, up * (first + 0.32f)), new(a * 0.12f, up)]
                : [new(a, 0), new(a * 1.05f, up * first), new(a * 0.72f, up * (first + 0.25f)), new(a * 0.12f, up)];
            float gone = kind switch { 1 => 0.75f, 3 => 0.5f, 4 => 0.35f, _ => 0.05f };
            using (r.At(0, y, 0))
            {
                Wedges(r, KitMaterial.Ashlar, stone, plan, profile, i => r.Far ? up * (1 - gone * 0.8f) : Course(up * Math.Max(0.1f, 1 - gone * (0.6f + 0.8f * Smooth(0.5f + 0.5f * plan[i].X * tilt)) - 0.12f * gone * Roll(i, salt, 1)), 0.42f), Times(stone, 0.88f), true);
                if (faces && !r.Far)
                    for (int side = 0; side < 4; side++)
                    {
                        using (r.Within(Matrix4x4.CreateScale(up * 0.44f) * Matrix4x4.CreateTranslation(0, up * 0.36f, a * 0.86f) * Matrix4x4.CreateRotationY(side * MathF.PI / 2)))
                            TowerFace(r, Times(stone, 0.92f), salt + side, r.Pick(290, 80, 0), false);
                    }
                if (faces && r.Near)
                    for (int k = 0; k < 8; k++)
                        using (r.Within(Matrix4x4.CreateRotationX(-0.12f) * Matrix4x4.CreateTranslation(0, up * first - 0.04f, a * (k % 2 == 0 ? 0.96f : 1.12f)) * Matrix4x4.CreateRotationY(MathF.Tau * k / 8)))
                            Leaflet(r, Times(stone, 0.94f), a * (k % 2 == 0 ? 0.62f : 0.42f), up * 0.17f);
            }
            if (!faces || r.Seed % 3 == 2) FigRoots(r, f, -tilt * 2.4f, 1.5f, faces ? 4 : 5, 0.38f, salt + 6);
            Crest(r, f, 9, salt + 5, 0.55f, true);
            Strew(r, 10, KitMaterial.Ashlar, stone, 0.6f, salt, (u, v) => new(tilt * (1.6f + 2.8f * u), (v < 0.5f ? -1 : 1) * (1.6f + 0.9f * Roll((int)(v * 999), 1))));
        }

        /// <summary>A heavenly dancer in high relief, 1.75 high.</summary>
        private static void Dancer(Clay c, int hand)
        {
            c.Slab(0, 0.9f, -0.12f, 0.46f, 0.95f, 0.10f, 0.05f, 0);
            c.Mirror = true;
            c.Limb(new(0.10f, 0.88f, 0.05f), new(0.10f, 0.10f, 0.06f), 0.115f, 0.075f, 0.09f);
            c.Slab(0.12f, 0.05f, 0.13f, 0.06f, 0.05f, 0.12f, 0.04f, 0.03f);
            c.Ball(0.095f, 1.23f, 0.12f, 0.075f, 0.075f, 0.07f, 0.03f);
            c.Mirror = false;
            c.Ball(0, 0.90f, 0.03f, 0.205f, 0.17f, 0.14f, 0.08f);
            c.Ball(0, 1.09f, 0.03f, 0.13f, 0.2f, 0.10f, 0.08f);
            c.Ball(0, 1.26f, 0.02f, 0.19f, 0.13f, 0.10f, 0.06f);
            c.Slab(0, 0.5f, 0.16f, 0.055f, 0.38f, 0.03f, 0.02f, 0.02f);
            c.Limb(new(hand * 0.20f, 1.31f, 0.03f), new(hand * 0.31f, 1.05f, 0.08f), 0.055f, 0.045f, 0.04f);
            c.Limb(new(hand * 0.31f, 1.05f, 0.08f), new(hand * 0.24f, 0.78f, 0.13f), 0.045f, 0.035f, 0.03f);
            c.Limb(new(-hand * 0.20f, 1.31f, 0.03f), new(-hand * 0.33f, 1.12f, 0.08f), 0.055f, 0.045f, 0.04f);
            c.Limb(new(-hand * 0.33f, 1.12f, 0.08f), new(-hand * 0.24f, 1.36f, 0.12f), 0.045f, 0.04f, 0.03f);
            c.Limb(new(0, 1.35f, 0.02f), new(0, 1.45f, 0.03f), 0.06f, 0.06f, 0.03f);
            c.Ball(0, 1.53f, 0.05f, 0.095f, 0.125f, 0.10f, 0.02f);
            c.Limb(new(0, 1.62f, 0.02f), new(0, 1.84f, 0.0f), 0.11f, 0.035f, 0.03f);
            c.Limb(new(-0.2f, 1.63f, -0.03f), new(0.2f, 1.63f, -0.03f), 0.05f, 0.05f, 0.03f);
        }

        /// <summary>A keeper of the gate, standing with both hands on his club; feet at the origin, 2.3 high to the crown's edge.</summary>
        private static void Keeper(Clay c, bool head)
        {
            c.Mirror = true;
            c.Limb(new(0.17f, 1.12f, 0), new(0.19f, 0.62f, 0.05f), 0.165f, 0.115f, 0.08f);
            c.Limb(new(0.19f, 0.60f, 0.05f), new(0.21f, 0.10f, 0.0f), 0.105f, 0.072f, 0.04f);
            c.Ball(0.20f, 0.42f, -0.02f, 0.105f, 0.19f, 0.11f, 0.05f);
            c.Slab(0.23f, 0.05f, 0.11f, 0.085f, 0.06f, 0.20f, 0.05f, 0.05f, false, 0.25f);
            c.Limb(new(0.21f, 0.13f, 0), new(0.215f, 0.18f, 0), 0.10f, 0.10f, 0.015f);
            c.Ball(0.145f, 1.74f, 0.085f, 0.15f, 0.115f, 0.085f, 0.06f);
            c.Ball(0.345f, 1.84f, -0.01f, 0.125f, 0.115f, 0.125f, 0.08f);
            c.Limb(new(0.375f, 1.80f, 0), new(0.44f, 1.42f, 0.06f), 0.10f, 0.082f, 0.05f);
            c.Limb(new(0.44f, 1.40f, 0.07f), new(0.10f, 1.20f, 0.30f), 0.08f, 0.058f, 0.04f);
            c.Limb(new(0.395f, 1.68f, 0.02f), new(0.405f, 1.63f, 0.025f), 0.115f, 0.115f, 0.015f);
            c.Mirror = false;
            // The cloth wound about the hips, its end hanging in front in folds like a fish tail.
            c.Ball(0, 1.12f, 0, 0.30f, 0.20f, 0.215f, 0.08f);
            c.Slab(0, 0.92f, 0.0f, 0.285f, 0.24f, 0.19f, 0.12f, 0.08f, taper: -0.06f);
            c.Slab(0, 0.80f, 0.205f, 0.095f, 0.40f, 0.035f, 0.02f, 0.03f, taper: -0.35f);
            c.Limb(new(-0.29f, 1.22f, 0.03f), new(0.29f, 1.22f, 0.03f), 0.055f, 0.055f, 0.02f);
            c.Ball(0, 1.22f, 0.01f, 0.305f, 0.055f, 0.225f, 0.015f);
            c.Ball(0, 1.42f, 0, 0.225f, 0.24f, 0.165f, 0.10f);
            c.Ball(0, 1.72f, -0.01f, 0.315f, 0.22f, 0.185f, 0.10f);
            c.Ball(0, 1.90f, 0.02f, 0.225f, 0.05f, 0.18f, 0.03f);
            // The slab at his back that keeps him upright, and the club.
            c.Slab(0, 0.5f, -0.14f, 0.24f, 0.55f, 0.07f, 0.04f, 0.04f);
            c.Limb(new(0, 1.28f, 0.33f), new(0, 0.55f, 0.33f), 0.05f, 0.075f, 0.02f);
            c.Limb(new(0, 0.55f, 0.33f), new(0, 0.08f, 0.33f), 0.095f, 0.115f, 0.02f);
            c.Slab(0, 0.28f, 0.22f, 0.05f, 0.28f, 0.10f, 0.03f, 0.03f);
            c.Ball(0, 1.22f, 0.32f, 0.125f, 0.075f, 0.085f, 0.03f);
            c.Limb(new(0, 1.86f, -0.01f), new(0, 2.02f, 0.01f), 0.115f, 0.105f, 0.05f);
            if (!head) return;
            KingsHead(c, new(0, 2.21f, 0.03f), 0.37f, true, false, false);
            c.Limb(new(0, 2.355f, -0.05f), new(0, 2.375f, -0.05f), 0.185f, 0.18f, 0.02f);
            c.Limb(new(0, 2.42f, -0.06f), new(0, 2.66f, -0.06f), 0.145f, 0.045f, 0.03f);
        }

        /// <summary>A lion sitting upright, mouth open, mane in rows; feet at the origin, about 2.1 high.</summary>
        private static void SeatedLion(Clay c, bool jaw)
        {
            c.Ball(0, 0.62f, -0.38f, 0.42f, 0.50f, 0.52f, 0.2f);
            c.Ball(0, 1.02f, -0.02f, 0.36f, 0.58f, 0.38f, 0.25f, false, 0, -0.35f);
            c.Ball(0, 1.18f, 0.20f, 0.34f, 0.36f, 0.27f, 0.12f);
            c.Mirror = true;
            c.Ball(0.36f, 0.42f, -0.30f, 0.20f, 0.40f, 0.44f, 0.10f);
            c.Slab(0.38f, 0.09f, 0.10f, 0.13f, 0.09f, 0.26f, 0.08f, 0.06f);
            c.Limb(new(0.25f, 1.0f, 0.24f), new(0.27f, 0.16f, 0.46f), 0.155f, 0.115f, 0.10f);
            c.Ball(0.27f, 0.10f, 0.56f, 0.145f, 0.10f, 0.20f, 0.06f);
            c.Ball(0.17f, 1.92f, 0.30f, 0.075f, 0.065f, 0.07f, 0.03f);
            c.Ball(0.27f, 2.02f, -0.02f, 0.07f, 0.12f, 0.05f, 0.03f);
            c.Limb(new(0.04f, 1.76f, 0.56f), new(0.19f, 1.70f, 0.42f), 0.07f, 0.06f, 0.05f);
            c.Mirror = false;
            c.Ball(0, 1.62f, -0.02f, 0.40f, 0.44f, 0.36f, 0.08f);
            c.Ball(0, 1.80f, 0.18f, 0.29f, 0.27f, 0.32f, 0.08f);
            c.Slab(0, 1.74f, 0.44f, 0.17f, 0.11f, 0.17f, 0.08f, 0.08f);
            c.Ball(0, 1.83f, 0.60f, 0.075f, 0.05f, 0.05f, 0.03f);
            if (jaw)
            {
                c.Slab(0, 1.47f, 0.40f, 0.15f, 0.055f, 0.17f, 0.05f, 0.05f, false, 0, 0.25f);
                c.Slab(0, 1.60f, 0.48f, 0.115f, 0.055f, 0.16f, 0.03f, 0.02f, true);
            }
            c.Limb(new(0, 0.3f, -0.85f), new(0, 1.0f, -0.80f), 0.09f, 0.11f, 0.08f);
        }

        private static void GuardianStatue(Relic r)
        {
            uint stone = JungleStone(r, 0.62f);
            int salt = r.Seed * 73 + 3, kind = r.Seed % 5;
            bool lion = kind is 1 or 3;
            float plinth = r.Draw(0.6f, 0.95f), size = lion ? 1.25f : 1.35f;
            uint pale = Times(stone, 1.05f);
            if (r.Far) Hewn.Block(2.1f, plinth, 2.1f).Draw(r, KitMaterial.Ashlar, stone);
            else
            {
                Hewn.Block(2.5f, plinth * 0.32f, 2.5f).Worn(salt, r.Near ? 3 : 0, 0).Draw(r, KitMaterial.Ashlar, Times(stone, 0.94f));
                Hewn.Box(new(-0.98f, plinth * 0.3f, -0.98f), new(0.98f, plinth * 0.78f, 0.98f)).Draw(r, KitMaterial.Plaster, stone);
                Hewn.Box(new(-1.12f, plinth * 0.76f, -1.12f), new(1.12f, plinth, 1.12f)).Worn(salt + 1, r.Near ? 2 : 0, 0).Draw(r, KitMaterial.Plaster, pale);
            }
            var c = new Clay();
            if (lion) SeatedLion(c, true); else Keeper(c, kind != 4);
            c.Weather = p => 0.022f * (Grain(p * 4, salt) - 0.45f) + (lion && p.Y > 1.25f && p.Z < 0.2f ? 0.02f * MathF.Cos(p.Y * 34 + 3 * MathF.Cos(p.X * 16)) : 0);
            if (kind == 4) c.Break = p => p.Y - 1.98f + 0.4f * p.X + 0.12f * (Grain(p * 6, salt) - 0.5f);
            if (kind == 2) c.Break = p => Math.Min(p.X * 0.9f + 0.4f * (p.Y - 1.5f) - 0.26f, 1.1f - p.Y) + 0.08f * (Grain(p * 7, salt) - 0.5f);
            if (kind == 3) c.Break = p => Math.Min(p.Z - 0.42f + 0.1f * Grain(p * 7, salt), 1.35f - p.Y);
            using (r.Within(Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(r.Draw(-0.04f, 0.04f)) * Matrix4x4.CreateTranslation(0, plinth - 0.02f, lion ? 0.05f : -0.1f)))
                c.Draw(r, KitMaterial.Plaster, pale, new(-0.75f, -0.06f, -1.05f), new(0.75f, 2.8f, 0.85f), r.Pick(0.036f, 0.075f, 0.16f), r.Pick(3900, 900, 210), p => p.Y > (lion ? 1.35f : 1.98f) ? 5 : 1);
            for (int i = 0; i < 6; i++) Tuft(r, new((Roll(salt, i, 1) - 0.5f) * 2.7f, 0, (Roll(salt, i, 2) < 0.5f ? -1 : 1) * 1.35f), 0.5f, 6, 0.09f, 0.9f, Leaf(salt + i), salt + i);
            Strew(r, 5, KitMaterial.Plaster, stone, 0.32f, salt, (a, b) => new((a - 0.5f) * 2.8f, 1.3f + 0.25f * b));
        }

        private static void StoneHead(Relic r)
        {
            int salt = r.Seed * 79 + 1, kind = r.Seed % 5;
            uint stone = JungleStone(r, kind == 1 ? 0.75f : 0.5f);
            if (kind % 2 == 0) stone = Mix(stone, Rgb(0.62f, 0.60f, 0.58f), 0.6f);
            var c = new Clay();
            c.Ball(0, 0.10f, -0.14f, 0.47f, 0.52f, 0.52f);
            c.Ball(0, -0.05f, 0.02f, 0.45f, 0.50f, 0.42f, 0.1f);
            c.Ball(0, -0.34f, 0.06f, 0.40f, 0.26f, 0.38f, 0.12f);
            c.Ball(0, -0.52f, 0.30f, 0.17f, 0.09f, 0.13f, 0.08f);
            c.Slab(0, -0.50f, -0.12f, 0.36f, 0.16f, 0.36f, 0.12f, 0.12f);
            // Full lips drawn down at the corners, a broad nose, heavy lids: nobody they carved was ever in a hurry.
            c.Mirror = true;
            c.Ball(0.25f, -0.19f, 0.24f, 0.17f, 0.18f, 0.15f, 0.08f);
            c.Limb(new(0.05f, 0.15f, 0.43f), new(0.32f, 0.12f, 0.30f), 0.055f, 0.04f, 0.05f);
            c.Ball(0.185f, 0.025f, 0.45f, 0.13f, 0.065f, 0.09f, 0.03f, true, 0.35f);
            c.Ball(0.185f, 0.02f, 0.335f, 0.11f, 0.055f, 0.08f, 0.01f, false, 0.4f);
            c.Limb(new(0.075f, 0.035f, 0.41f), new(0.19f, 0.085f, 0.42f), 0.018f, 0.024f, 0.012f);
            c.Limb(new(0.19f, 0.085f, 0.42f), new(0.31f, 0.02f, 0.33f), 0.024f, 0.018f, 0.012f);
            c.Ball(0.085f, -0.145f, 0.45f, 0.075f, 0.055f, 0.07f, 0.03f);
            c.Ball(0.075f, -0.185f, 0.50f, 0.03f, 0.025f, 0.03f, 0.01f, true);
            c.Limb(new(0, -0.285f, 0.455f), new(0.18f, -0.315f, 0.36f), 0.055f, 0.03f, 0.02f);
            c.Limb(new(0, -0.395f, 0.435f), new(0.15f, -0.375f, 0.355f), 0.055f, 0.03f, 0.02f);
            c.Limb(new(0, -0.338f, 0.50f), new(0.19f, -0.350f, 0.395f), 0.014f, 0.012f, 0.01f, true);
            c.Mirror = false;
            c.Limb(new(0, 0.10f, 0.42f), new(0, -0.12f, 0.49f), 0.05f, 0.075f, 0.05f);
            // The cap is laid over the skull as a thickness of its own, with flaps that come down before the ears.
            float Cap(Vector3 p)
            {
                float side = MathF.Abs(p.X), brow = p.Z > 0.14f ? 0.20f : p.Z > -0.16f && side > 0.2f ? (kind == 3 ? 0.05f : -0.30f) : -0.12f, up = p.Y - brow;
                float on = Smooth(up / 0.02f), band = p.Z > -0.16f && p.Z < 0.14f && up < 0.25f ? 0 : Smooth(up / 0.02f) * Smooth((0.15f - up) / 0.02f);
                float carved = kind switch
                {
                    // A net of cords, ridges from front to back, a boss over the brow.
                    2 => up > 0.17f ? 0.022f * Math.Max(Smooth(MathF.Cos(p.X * 26) * 3 - 1.8f), Smooth(MathF.Cos(p.Z * 26) * 3 - 1.8f)) : 0,
                    3 => up > 0.17f ? 0.03f * Smooth(MathF.Cos(p.X * 34) * 2) : 0,
                    _ => p.Z > 0 ? 0.04f * Smooth((0.13f - Vector2.Distance(new(p.X, p.Y), new(0, 0.47f))) / 0.03f) : 0
                };
                return 0.045f * on + 0.03f * band + carved;
            }
            c.Weather = p => 0.02f * (Grain(p * 3.2f, salt) - 0.45f) + 0.03f * MathF.Max(0, Grain(p * 6, salt + 1) - 0.7f) - Cap(p);
            if (kind == 4) c.Break = p => 0.8f * p.X + 0.6f * p.Y - 0.42f + 0.10f * (Grain(p * 5, salt) - 0.5f);
            float size = r.Draw(2.35f, 2.75f), sunk = kind == 1 ? 0.12f : 0.50f, lean = r.Draw(-0.16f, 0.16f);
            using (r.Within(Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationX(kind == 1 ? -0.45f : -0.06f) * Matrix4x4.CreateRotationZ(kind == 1 ? 0.55f : lean) * Matrix4x4.CreateRotationY(lean) * Matrix4x4.CreateTranslation(0, size * sunk, -0.05f)))
                c.Draw(r, KitMaterial.Plaster, stone, new(-0.70f, -0.75f, -0.85f), new(0.70f, 0.85f, 0.65f), r.Pick(0.03f, 0.065f, 0.16f), r.Pick(1330, 385, 70), p => p.Y > 0.19f || p.Z < 0.2f ? 1 : MathF.Abs(p.Y - 0.03f) < 0.09f || MathF.Abs(p.Y + 0.33f) < 0.09f ? 25 : 6);
            for (int i = 0; i < 3; i++) Tuft(r, new((i - 1) * 1.05f, 0, 1.2f + 0.2f * Roll(salt, i, 1)), 0.45f, 5, 0.08f, 0.9f, Leaf(salt + i), salt + i);
        }

        private static void Stela(Relic r)
        {
            uint stone = JungleStone(r, 0.6f);
            int salt = r.Seed * 89 + 7, kind = r.Seed % 5;
            float high = r.Draw(2.5f, 3.1f), w = 0.56f, d = 0.24f;
            var c = new Clay();
            c.Slab(0, high / 2 - 0.25f, -0.05f, w, high / 2 + 0.25f, d, 0.05f, 0);
            // A ruler in full dress, cut from the front of the stone and still half in it.
            float u = high / 2.75f, z = d - 0.09f;
            void B(float x, float y, float dz, float rx, float ry, float rz, float blend = 0.03f, bool away = false) => c.Ball(x, y * u, z + dz, rx, ry * u, rz, blend, away);
            void L(float x0, float y0, float z0, float x1, float y1, float z1, float r0, float r1, float blend = 0.03f) => c.Limb(new(x0, y0 * u, z + z0), new(x1, y1 * u, z + z1), r0, r1, blend);
            B(0, 1.12f, 0, 0.20f, 0.30f, 0.13f);
            B(0, 1.36f, 0.02f, 0.27f, 0.13f, 0.14f);
            // The collar of beads, and the bar he holds, a serpent's head at either end.
            B(0, 1.47f, 0.05f, 0.235f, 0.075f, 0.13f, 0.01f);
            B(0, 1.32f, 0.12f, 0.075f, 0.085f, 0.06f, 0.01f);
            L(-0.30f, 1.14f, 0.14f, 0.30f, 1.14f, 0.14f, 0.05f, 0.05f, 0.01f);
            // Belt, kilt, and the apron down to the shins.
            c.Slab(0, 0.93f * u, z + 0.04f, 0.245f, 0.055f * u, 0.13f, 0.03f, 0.01f);
            c.Slab(0, 0.77f * u, z + 0.02f, 0.245f, 0.13f * u, 0.12f, 0.04f, 0.02f, taper: -0.12f);
            c.Slab(0, 0.58f * u, z + 0.12f, 0.085f, 0.30f * u, 0.035f, 0.02f, 0.01f, taper: -0.22f);
            B(0, 0.93f, 0.17f, 0.075f, 0.08f, 0.05f, 0.01f);
            KingsHead(c, new(0, 1.73f * u, z + 0.03f), 0.35f, true, false, false, false);
            // The mask of the rain god over his brow, and his feathers.
            B(0, 2.02f, 0.02f, 0.19f, 0.13f, 0.15f, 0.02f);
            B(0, 1.98f, 0.17f, 0.055f, 0.085f, 0.06f, 0.02f);
            L(0, 2.10f, 0.05f, 0, 2.54f, 0.08f, 0.075f, 0.055f, 0.01f);
            c.Mirror = true;
            B(0.105f, 2.04f, 0.13f, 0.045f, 0.045f, 0.04f, 0.01f);
            L(0.10f, 2.10f, 0.05f, 0.20f, 2.49f, 0.08f, 0.07f, 0.05f, 0.01f);
            L(0.14f, 2.06f, 0.05f, 0.36f, 2.35f, 0.08f, 0.07f, 0.05f, 0.01f);
            L(0.16f, 2.00f, 0.05f, 0.42f, 2.13f, 0.08f, 0.07f, 0.05f, 0.01f);
            L(0.18f, 1.93f, 0.05f, 0.42f, 1.89f, 0.07f, 0.06f, 0.045f, 0.01f);
            B(0.215f, 1.68f, 0.04f, 0.06f, 0.065f, 0.06f, 0.01f);
            L(0.215f, 1.62f, 0.02f, 0.225f, 1.50f, 0.02f, 0.03f, 0.025f, 0.01f);
            L(0.125f, 0.70f, 0.02f, 0.125f, 0.17f, 0.02f, 0.085f, 0.065f);
            c.Limb(new(0.125f, 0.20f * u, z + 0.02f), new(0.125f, 0.27f * u, z + 0.02f), 0.09f, 0.09f, 0.01f);
            c.Slab(0.16f, 0.09f * u, z + 0.06f, 0.10f, 0.045f * u, 0.10f, 0.03f, 0.03f, yaw: 0.5f);
            L(0.27f, 1.39f, 0.02f, 0.335f, 1.16f, 0.05f, 0.08f, 0.065f);
            L(0.335f, 1.16f, 0.05f, 0.17f, 1.12f, 0.15f, 0.065f, 0.055f);
            B(0.16f, 1.13f, 0.19f, 0.055f, 0.06f, 0.05f, 0.01f);
            B(0.36f, 1.17f, 0.16f, 0.09f, 0.075f, 0.07f, 0.02f);
            c.Mirror = false;
            // Down the sides runs the count of the days, in blocks.
            c.Weather = p =>
            {
                float side = MathF.Abs(p.X) - (w - 0.03f);
                float cell = side > 0 && MathF.Abs(p.Z) < d - 0.05f ? 0.022f * Math.Max(0, 1 - MathF.Abs(p.Y * 4.2f - MathF.Round(p.Y * 4.2f)) * 7) : 0;
                // A frame is left standing round the picture.
                float frame = p.Z > d - 0.12f ? -0.035f * Smooth((MathF.Abs(p.X) - w + 0.085f) / 0.02f) : 0;
                return cell + frame + 0.016f * (Grain(p * 4, salt) - 0.4f) + 0.03f * MathF.Max(0, Grain(p * 2.2f, salt + 1) - 0.65f);
            };
            if (kind == 1) c.Break = p => p.Y - high * 0.70f - 0.45f * p.X + 0.14f * (Grain(p * 5, salt) - 0.5f);
            else c.Break = p => p.Y + 0.5f * p.X * p.X + (kind == 3 ? 0.9f * MathF.Max(0, p.X - 0.1f) : 0) - high + 0.10f * (Grain(p * 5, salt) - 0.5f);
            using (r.Within(Matrix4x4.CreateRotationZ(r.Draw(-0.09f, 0.09f)) * Matrix4x4.CreateRotationX(r.Draw(-0.10f, 0.03f))))
                c.Draw(r, KitMaterial.Plaster, stone, new(-0.7f, -0.35f, -0.4f), new(0.7f, high + 0.2f, 0.56f), r.Pick(0.024f, 0.06f, 0.14f), r.Pick(1400, 380, 70), p => p.Z < 0.16f ? 0.6f : p.Y > 1.52f * u && p.Y < 1.92f * u && MathF.Abs(p.X) < 0.17f ? 70 : 3);
            for (int i = 0; i < 2; i++) Tuft(r, new((i * 2 - 1) * 0.6f, 0, 0.36f), 0.4f, 5, 0.07f, 0.9f, Leaf(salt + i), salt + i);
        }
    }
}
