#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>Castles nobody garrisons any more, and abbeys whose roofs were sold for the lead.</summary>
    private static partial class Ruins
    {
        private static Stonework CastleStone(Relic r, float peeled = 0.9f)
        {
            r.Moss = 0.34f;
            r.Stain = 0.34f;
            uint stone = Times(Mix(Mix(White, Rgb(0.92f, 0.92f, 0.95f), r.Draw(0, 1)), Rgb(1.0f, 0.92f, 0.78f), r.Draw(0, 0.6f)), r.Draw(0.90f, 1));
            return new Stonework(stone, Times(Mix(stone, Rgb(1, 0.95f, 0.86f), 0.5f), 0.98f), 0.4f) { Peeled = peeled, Turf = 0.62f, Thick = 0.3f };
        }

        /// <summary>A row of holes where the beams of a floor went in, on the inner face of a wall.</summary>
        private static void Sockets(Relic r, Fabric f, float x0, float x1, float y, float every)
        {
            if (!r.Near) return;
            for (float x = x0; x <= x1; x += every)
            {
                float z = f.Touch(x, y + 0.15f, -1);
                bool whole = true;
                foreach (float dx in (ReadOnlySpan<float>)[-0.2f, 0, 0.2f])
                    foreach (float dy in (ReadOnlySpan<float>)[-0.05f, 0.18f, 0.45f]) whole &= MathF.Abs(z - f.Touch(x + dx, y + dy, -1)) <= 0.01f;
                if (!whole) continue;
                z -= 0.035f;
                r.Poly(KitMaterial.Iron, Rgb(0.32f, 0.30f, 0.27f), [f.Place(new(x + 0.15f, y, z)), f.Place(new(x - 0.15f, y, z)), f.Place(new(x - 0.15f, y + 0.36f, z)), f.Place(new(x + 0.15f, y + 0.36f, z))]);
            }
        }

        /// <summary>A moulded course along the front of a wall, as far as the wall behind it still stands.</summary>
        private static void Band(Relic r, Fabric f, float x0, float x1, float y, float high, float proud, uint tint, float piece = 1.6f, int salt = 0)
        {
            if (r.Far) return;
            int n = Math.Max(1, (int)MathF.Round((x1 - x0) / (r.Near ? piece : piece * 3)));
            float z = f.Z[^1];
            bool Held(int i)
            {
                if (i < 0 || i >= n || Roll(i, salt, 3) < 0.12f) return false;
                float a = Between(x0, x1, i / (float)n), b = Between(x0, x1, (i + 1f) / n);
                int tries = 2 + (int)((b - a) / 0.4f);
                for (int t = 0; t <= tries; t++) if (!(MathF.Abs(f.Touch(Between(a + 0.03f, b - 0.03f, t / (float)tries), y + high, 1) - z) < 0.02f)) return false;
                return true;
            }
            for (int i = 0; i < n; i++)
            {
                if (!Held(i)) continue;
                bool first = !Held(i - 1), last = !Held(i + 1);
                float a = Between(x0, x1, i / (float)n) + (first ? 0.02f : 0), b = Between(x0, x1, (i + 1f) / n) - (last ? 0.02f : 0);
                Vector3 P(float x, float dy, float dz) => f.Place(new(x, y + dy, z + dz));
                r.Poly(KitMaterial.Plaster, tint, [P(a, 0.02f, proud * 0.5f), P(b, 0.02f, proud * 0.5f), P(b, high * 0.5f, proud), P(a, high * 0.5f, proud)]);
                r.Poly(KitMaterial.Plaster, tint, [P(a, high * 0.5f, proud), P(b, high * 0.5f, proud), P(b, high, -0.05f), P(a, high, -0.05f)]);
                r.Poly(KitMaterial.Plaster, Times(tint, 0.8f), [P(a, 0, -0.05f), P(b, 0, -0.05f), P(b, 0.02f, proud * 0.5f), P(a, 0.02f, proud * 0.5f)]);
                if (last) r.Poly(KitMaterial.Plaster, tint, [P(b, 0, -0.05f), P(b, high, -0.05f), P(b, high * 0.5f, proud), P(b, 0.02f, proud * 0.5f)]);
                if (first) r.Poly(KitMaterial.Plaster, tint, [P(a, 0, -0.05f), P(a, 0.02f, proud * 0.5f), P(a, high * 0.5f, proud), P(a, high, -0.05f)]);
            }
        }

        /// <summary>A round wall: the same fabric rolled up. x runs round it at the outer face.</summary>
        private static Fabric Drum(Relic r, float radius, float thick, Func<float, float> top, Stonework s, IReadOnlyList<Hole> holes, int salt, float batter = 0.03f, float step = 0.62f)
        {
            float round = MathF.Tau * radius;
            Fabric f = Walling(r, 0, round, thick, x => top(x / radius), s, holes, salt, step);
            f.Closed = f.Round = true;
            f.Bend = p =>
            {
                float a = p.X / radius, d = radius - thick / 2 + p.Z + batter * (9 - p.Y) * 0.6f;
                return new Vector3(MathF.Sin(a) * d, p.Y, MathF.Cos(a) * d);
            };
            return f;
        }

        private static void RuinedKeep(Relic r)
        {
            Stonework s = CastleStone(r) with { Great = true, Coarse = 2.1f };
            int salt = r.Seed * 97 + 11, kind = r.Seed % 5;
            float half = r.Draw(8.0f, 8.7f), thick = r.Draw(2.1f, 2.5f), high = r.Draw(17.5f, 21), fx = r.Chance(0.5f) ? 1 : -1, fz = kind is 1 or 4 ? 1 : -1;
            float reach = kind switch { 0 => 13, 1 => 17, 2 => 22, 3 => 11, _ => 15 }, left = kind switch { 2 => 0.12f, 3 => 0.45f, _ => 0.2f };
            // One corner went, by a mine or by itself, and pulled down more or less of the two walls beside it.
            float Stands(float x, float z)
            {
                float d = Vector2.Distance(new(x, z), new(fx * half, fz * half)) / reach;
                float keep = left + (1 - left) * Smooth(d * 1.25f - 0.18f), crown = MathF.Abs(x) > half - 3 && MathF.Abs(z) > half - 3 ? 2.6f : 0;
                float worn = 2.6f * Wave(x * 0.33f + z * 0.41f + 20, salt) + 1.2f * Wave(x * 1.1f - z * 0.9f + 50, salt + 1);
                if (kind == 4) keep = Math.Min(keep, 0.55f + 0.45f * Smooth(Vector2.Distance(new(x, z), new(-fx * half, -fz * half * 0.2f)) / 9 - 0.2f));
                return Math.Max(0.9f, (high + crown) * keep - worn);
            }
            float floor1 = 4.6f, floor2 = 9.8f, floor3 = 14.6f;
            for (int side = 0; side < 4; side++)
            {
                bool full = side % 2 == 0;
                float w = full ? half : half - thick, turn = side * MathF.PI / 2;
                Vector3 World(float x) => Vector3.Transform(new Vector3(x, 0, half - thick / 2), Matrix4x4.CreateRotationY(turn));
                float Top(float x) { Vector3 p = World(x); return Stands(p.X, p.Z); }
                var holes = new List<Hole>();
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * half * 0.52f;
                    if (!(side == 0 && i == 0)) holes.Add(new(x, 1.7f, 0.2f, 1.3f, Crown.Flat, 0.42f));
                    if (side == 0 && i == 0) holes.Add(new(x, floor1, 1.5f, 2.9f, Crown.Round, 0.25f));
                    else if (i != 0 || side != 2) holes.Add(new(x, floor1 + 1.1f, 0.85f, 2.0f, Crown.Round, 0.42f));
                    if (r.Near && side % 2 == r.Seed % 2) { holes.Add(new(x - 0.6f, floor2 + 1.0f, 0.78f, 2.5f, Crown.Round)); holes.Add(new(x + 0.6f, floor2 + 1.0f, 0.78f, 2.5f, Crown.Round)); }
                    else holes.Add(new(x, floor2 + 1.0f, side % 2 == r.Seed % 2 ? 1.9f : 1.1f, 2.5f, Crown.Round, 0.2f));
                    if (i != 0) holes.Add(new(x, floor3 + 1, 0.8f, 1.8f, Crown.Round, 0.3f));
                }
                using (r.At(0, 0, 0, turn))
                using (r.At(0, 0, half - thick / 2))
                {
                    Fabric f = Walling(r, -w, w, thick, Top, s, holes, salt + side * 13, 0.6f);
                    f.Draw(r);
                    foreach (Hole h in holes) if (h.W > 0.5f) Surround(r, f, h, thick / 2, h.W < 0.8f ? 0.19f : 0.24f, 0.06f, Times(s.Skin, 1.02f));
                    foreach (float y in (ReadOnlySpan<float>)[floor1 - 0.35f, floor2 - 0.35f, floor3 - 0.35f])
                    {
                        if (side % 2 == 1) Sockets(r, f, -w + 0.6f, w - 0.6f, y, 1.15f);
                        Band(r, f, -half + 2.9f, half - 2.9f, y + 0.2f, 0.26f, 0.13f, Times(s.Skin, 1.03f), 1.6f, salt + side);
                    }
                    if (side == 2 && r.Near)
                    {
                        // The hearth of the great hall, hanging in the wall over a floor that is gone.
                        var hearth = new Hole(half * 0.02f, floor1 + 0.1f, 2.1f, 1.9f, Crown.Round);
                        if (Top(0) > floor1 + 4)
                        {
                            Vector2[] arch = [new(1.05f, 0), new(1.05f, 1.0f), new(0.75f, 1.65f), new(0, 1.9f), new(-0.75f, 1.65f), new(-1.05f, 1.0f), new(-1.05f, 0)];
                            var c = new Vector3[arch.Length];
                            for (int i = 0; i < c.Length; i++) c[i] = new(-arch[i].X, hearth.Y + arch[i].Y, -thick / 2 - 0.03f);
                            r.Poly(KitMaterial.Iron, Rgb(0.42f, 0.38f, 0.34f), c);
                            Hewn.Box(new(-1.5f, hearth.Y + 2.0f, -thick / 2 - 0.55f), new(1.5f, hearth.Y + 2.4f, -thick / 2 + 0.1f)).Worn(salt, 2, 0).Draw(r, KitMaterial.Plaster, s.Skin);
                            foreach (int e in (ReadOnlySpan<int>)[-1, 1]) Hewn.Box(new(e * 1.25f - 0.16f, hearth.Y, -thick / 2 - 0.4f), new(e * 1.25f + 0.16f, hearth.Y + 2.02f, -thick / 2 + 0.13f)).Draw(r, KitMaterial.Plaster, s.Skin);
                        }
                    }
                    // Flat buttresses clasp the corners, and one stands in the middle of every side.
                    float proud = full ? 0.42f : 0.38f, run = half + (full ? 0.42f : 0.38f);
                    var plain = s with { Peeled = 0, Thick = 0.3f, Turf = 0.3f };
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                        using (r.At(0, 0, thick / 2))
                        {
                            float a = e < 0 ? -run : run - 2.7f;
                            Walling(r, a, a + 2.7f, 2 * proud, x => Math.Max(0.8f, Top(Math.Clamp(x, -half + 0.3f, half - 0.3f)) - 0.5f - 1.3f * Roll((int)(x * 2), salt, side)), plain, [], salt + 60 + side * 4 + e, 0.9f).Draw(r);
                        }
                    if (!r.Far && side != 0)
                        using (r.At(0, 0, thick / 2)) Walling(r, -0.78f, 0.74f, 0.68f, x => Math.Max(0.8f, Math.Min(floor2 + 0.3f, Top(x) - 0.4f)), plain, [], salt + 80 + side, 0.75f).Draw(r);
                    Crest(r, f, 7, salt + 90 + side, 0.5f);
                    if (side == (fx > 0 ? 3 : 1)) Creeper(r, f, 1, -w * 0.75f, w * 0.45f, high * 0.72f, salt + 95, 80);
                    if (side == 0) Creeper(r, f, 1, fx > 0 ? -half + 0.2f : half - 5.4f, fx > 0 ? -half + 5.4f : half - 0.2f, high * 0.5f, salt + 96, 50);
                }
            }
            // What stood in the missing corner lies in it, and has slid outwards; grass has come over the rest.
            float Heap(float x, float z)
            {
                float d = Vector2.Distance(new(x, z), new(fx * (half - 2), fz * (half - 2))) / (reach * 0.62f), inside = Math.Max(MathF.Abs(x), MathF.Abs(z)) < half ? 0.55f : -0.25f - 0.55f * MathF.Max(0, Math.Max(MathF.Abs(x), MathF.Abs(z)) - half);
                return MathF.Max(0, 1 - d) * 4.4f * (1.2f - left) * (0.65f + 0.7f * Grain(new(x * 0.5f, 1, z * 0.5f), salt)) + inside + 0.5f * (Grain(new(x * 0.8f, 5, z * 0.8f), salt) - 0.5f);
            }
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.72f, 0.76f, 0.50f), 0.45f), -10.4f, 10.4f, -10.4f, 10.4f, r.Pick(18, 9, 1), r.Pick(18, 9, 1), Heap);
            Strew(r, 28, KitMaterial.Ashlar, s.Skin, 0.75f, salt, (a, b) =>
            {
                float t = MathF.Tau * a, d = 6.2f * MathF.Sqrt(b);
                return new(Math.Clamp(fx * (half - 1.6f) + MathF.Sin(t) * d, -10.3f, 10.3f), Math.Clamp(fz * (half - 1.6f) + MathF.Cos(t) * d, -10.3f, 10.3f));
            }, (x, z) => Math.Max(0, Heap(x, z)));
            if (r.Near) for (int i = 0; i < 12; i++)
                {
                    float x = (Roll(salt, i, 1) - 0.5f) * 2 * (half - thick), z = (Roll(salt, i, 2) - 0.5f) * 2 * (half - thick);
                    Tuft(r, new(x, Math.Max(0, Heap(x, z)), z), 0.6f, 5, 0.05f, 0.5f, Rgb(0.56f, 0.66f, 0.30f), salt * 7 + i);
                }
        }

        private static void RuinedTower(Relic r)
        {
            Stonework s = CastleStone(r, 1.1f) with { Great = r.Middle, Coarse = 1.15f };
            int salt = r.Seed * 103 + 9, kind = r.Seed % 5;
            float radius = r.Draw(3.7f, 4.1f), thick = r.Draw(1.25f, 1.5f), high = r.Draw(11, 14.2f), way = r.Draw(0, MathF.Tau), width = kind switch { 0 => 1.0f, 1 => 1.9f, 2 => 0.6f, 3 => 1.4f, _ => 2.4f }, low = kind switch { 2 => 0.45f, 4 => 0.12f, _ => 0.18f };
            float Top(float a)
            {
                float off = MathF.Abs(MathF.IEEERemainder(a - way, MathF.Tau));
                float keep = Between(low, 1, Smooth((off - width * 0.45f) / Math.Min(1.7f, 3.0f - width * 0.45f)));
                return Math.Max(0.8f, high * keep - 1.5f * Wave(3 + 1.8f * MathF.Sin(a) + 1.3f * MathF.Cos(a * 2), salt) - 0.7f * Wave(a * 4.3f, salt + 1) * Smooth(MathF.Min(a, MathF.Tau - a)));
            }
            float round = MathF.Tau * radius;
            float X(float a) => (a % MathF.Tau + MathF.Tau) % MathF.Tau * radius;
            var holes = new List<Hole>();
            void Open(float a, float y, float w, float h, Crown crown, float splay)
            {
                float x = X(a);
                // The seam of the round is no place for a window.
                if (x < w + splay || x > round - w - splay) x = w + splay + 0.3f;
                holes.Add(new(x, y, w, h, crown, splay));
            }
            Open(way + MathF.PI, 0, 1.15f, 2.3f, Crown.Pointed, 0.1f);
            for (int i = 0; i < 5; i++) Open(way + 1.3f + i * 0.9f, 3.6f + i * 0.55f, i % 2 == 0 ? 0.24f : 0.7f, 1.6f, i % 2 == 0 ? Crown.Flat : Crown.Pointed, 0.25f);
            Open(way + 2.5f, 8.3f, 0.8f, 1.9f, Crown.Pointed, 0.3f);
            Open(way + 3.9f, 8.3f, 0.8f, 1.9f, Crown.Pointed, 0.3f);
            Fabric f = Drum(r, radius, thick, Top, s, holes, salt, 0.05f, r.Far ? 0.42f : 0.95f);
            f.Draw(r);
            foreach (Hole h in holes) if (h.W > 0.5f) Surround(r, f, h, thick / 2, 0.2f, 0.05f, Times(s.Skin, 1.03f));
            foreach (float y in (ReadOnlySpan<float>)[3.1f, 7.3f, 11.0f]) Sockets(r, f, 0.5f, round - 0.5f, y, 0.95f);
            Band(r, f, 0, round, 7.4f, 0.24f, 0.12f, Times(s.Skin, 1.03f), 0.78f, salt);
            if (r.Near)
            {
                // Steps of the stair that wound up inside, the upper ones hanging from the wall.
                float ri = radius - thick;
                for (int i = 0; i < 26; i++)
                {
                    float a = way + 1.0f + i * 0.23f, y = 0.45f + i * 0.31f;
                    if (Top((a % MathF.Tau + MathF.Tau) % MathF.Tau) < y + 0.7f || Roll(salt, i, 4) < 0.18f) continue;
                    using (r.At(MathF.Sin(a) * (ri - 0.35f), y - 0.22f, MathF.Cos(a) * (ri - 0.35f), a)) Hewn.Block(0.62f, 0.24f, 1.0f).Draw(r, KitMaterial.Ashlar, s.Skin);
                }
            }
            float ivy = X(way + MathF.PI * 0.75f);
            ivy = Math.Clamp(ivy, 3.4f, round - 3.4f);
            Creeper(r, f, 1, ivy - 3.0f, ivy + 3.0f, high * 0.8f, salt + 5, 60);
            Crest(r, f, 14, salt + 6, 0.5f);
            float hx = MathF.Sin(way), hz = MathF.Cos(way);
            float Heap(float x, float z)
            {
                float d = Vector2.Distance(new(x, z), new(hx * radius * 0.75f, hz * radius * 0.75f)) / 3.6f, m = new Vector2(x, z).Length();
                return MathF.Max(0, 1 - d) * 3.2f * (1.15f - low) * (0.6f + 0.8f * Grain(new(x * 0.8f, 1, z * 0.8f), salt)) + (m < radius - 0.4f ? 0.45f : -0.2f);
            }
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.72f, 0.76f, 0.50f), 0.4f), -5.2f, 5.2f, -5.2f, 5.2f, r.Pick(13, 8, 1), r.Pick(13, 8, 1), Heap);
            Strew(r, 16, KitMaterial.Ashlar, s.Skin, 0.6f, salt, (a, b) =>
            {
                float t = way + (a - 0.5f) * 2.0f, d = radius * 0.4f + 3.1f * b;
                return new(Math.Clamp(MathF.Sin(t) * d, -5.1f, 5.1f), Math.Clamp(MathF.Cos(t) * d, -5.1f, 5.1f));
            }, (x, z) => Math.Max(0, Heap(x, z)));
        }

        private static void RuinedGate(Relic r)
        {
            Stonework s = CastleStone(r) with { Great = !r.Far, Coarse = 1.8f };
            int salt = r.Seed * 107 + 13, kind = r.Seed % 5, fall = r.Chance(0.5f) ? 1 : -1;
            float high = r.Draw(9.5f, 12), radius = 2.75f, cx = 4.05f, cz = 1.7f, pass = 3.3f;
            bool square = kind % 2 == 1;
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                float up = side == fall ? high * r.Draw(0.35f, 0.6f) : high, tilt = side == fall ? 0.55f : 0.16f;
                float Top(float a) => Math.Max(0.8f, up * (1 - tilt * (0.5f + 0.5f * MathF.Sin(a) * side) * (0.6f + 0.6f * Wave(2 + 1.5f * MathF.Cos(a), salt + side))) - 1.0f * Wave(3 + 2 * MathF.Sin(a) + MathF.Cos(2 * a), salt + 2 * side));
                using (r.At(side * cx, 0, cz))
                {
                    if (square)
                    {
                        // Square towers: four short walls.
                        for (int q = 0; q < 4; q++)
                        {
                            float turn = q * MathF.PI / 2, w = q % 2 == 0 ? radius : radius - 1.2f;
                            using (r.At(0, 0, 0, turn))
                            using (r.At(0, 0, radius - 0.6f))
                            {
                                Fabric f = Walling(r, -w, w, 1.2f, x => Top(turn + MathF.Atan2(x, radius)), s, [new(0, 2.2f, 0.22f, 1.5f, Crown.Flat, 0.35f), new(0, 6.4f, 0.8f, 1.7f, Crown.Pointed, 0.25f)], salt + 10 * q + side, r.Far ? 0.9f : 0.62f);
                                f.Draw(r);
                                Crest(r, f, 6, salt + q + side);
                                if (q == 0 && side != fall) Creeper(r, f, 1, -w, w, high * 0.72f, salt + 5, 50);
                            }
                        }
                    }
                    else
                    {
                        float round = MathF.Tau * radius;
                        Hole[] holes = [new(round * 0.93f, 2.0f, 0.22f, 1.5f, Crown.Flat, 0.2f), new(round * (side > 0 ? 0.15f : 0.85f), 5.4f, 0.22f, 1.5f, Crown.Flat, 0.2f), new(round * 0.09f, 6.6f, 0.75f, 1.6f, Crown.Pointed, 0.2f), new(round * 0.5f, 0, 1.1f, 2.1f, Crown.Pointed)];
                        Fabric f = Drum(r, radius, 1.15f, Top, s, holes, salt + 30 * side, 0.05f, r.Far ? 0.46f : 0.6f);
                        f.Draw(r);
                        Band(r, f, 0, round, 5.0f, 0.22f, 0.11f, Times(s.Skin, 1.03f), 0.72f, salt);
                        Crest(r, f, 9, salt + side);
                        if (side != fall) Creeper(r, f, 1, side > 0 ? 1.6f : round - 5.6f, side > 0 ? 5.6f : round - 1.6f, high * 0.72f, salt + 5, 45);
                    }
                }
            }
            // The arch of the gate and the passage behind it.
            var gate = new Hole(0, 0, pass, 4.5f, Crown.Pointed);
            bool arch = kind != 4;
            using (r.At(0, 0, cz + 0.9f))
            {
                Fabric f = Walling(r, -1.95f, 1.95f, 1.43f, x => arch ? high * 0.66f + (x * fall < 0 ? 0.9f : -0.5f) - 1.2f * Wave(x * 1.1f, salt) : 3.4f - 0.9f * Wave(x * 2, salt) - (x * fall > 0 ? 1.4f : 0), s, r.Near ? [gate, new(0, 5.3f, 0.24f, 0.9f, Crown.Flat)] : [gate], salt + 40, 0.5f);
                f.Draw(r);
                Surround(r, f, gate, 0.715f, 0.34f, 0.10f, Times(s.Skin, 1.04f));
                Crest(r, f, 6, salt + 41);
            }
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                using (r.At(side * (pass / 2 + 0.5f), 0, -1.75f, side * MathF.PI / 2))
                {
                    float up = side == fall ? 2.6f : 5.2f;
                    Fabric f = Walling(r, -2.95f, 2.95f, 1.0f, x => up * (1 - 0.35f * Smooth((x * side + 1) / 3)) - 1.4f * Wave(x * 0.6f, salt + 7 * side), s, [new(side * 0.8f, 0, 1.1f, 2.1f, Crown.Pointed)], salt + 50 + side, 0.62f);
                    f.Draw(r);
                    Sockets(r, f, -2.4f, 2.4f, 3.4f, 0.9f);
                    Crest(r, f, 7, salt + 52 + side);
                }
            if (arch && !r.Far)
                using (r.At(0, 0, -3.9f))
                {
                    Fabric f = Walling(r, -2.6f, 2.6f, 0.9f, x => 5.9f - 1.6f * Wave(x * 0.8f, salt + 3) - (x * fall > 1 ? 1.6f : 0), s, [gate with { W = pass - 0.2f, H = 4.2f }], salt + 60, 0.6f);
                    f.Draw(r);
                    Creeper(r, f, -1, -2.4f, 1.4f, 5.4f, salt + 61, 40);
                }
            float Heap(float x, float z) => (1 - Vector2.Distance(new(x, z), new(fall * 5.2f, cz + 0.8f)) / 3.6f) * 2.6f * (0.6f + 0.8f * Grain(new(x * 0.8f, 1, z * 0.8f), salt)) - 0.1f;
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.72f, 0.76f, 0.50f), 0.4f), Math.Max(-7.8f, fall * 5.2f - 3.7f), Math.Min(7.8f, fall * 5.2f + 3.7f), -1.3f, 5.7f, r.Pick(10, 5, 1), r.Pick(10, 5, 1), Heap);
            Strew(r, 15, KitMaterial.Ashlar, s.Skin, 0.6f, salt, (a, b) => new(Math.Clamp(fall * (3.0f + 4.4f * a), -7.6f, 7.6f), Between(-1.5f, 5.6f, b)), (x, z) => Math.Max(0, Heap(x, z)));
        }

        private static void BrokenWall(Relic r)
        {
            Stonework s = CastleStone(r, 1.6f) with { Coarse = 1.6f };
            int salt = r.Seed * 109 + 15, kind = r.Seed % 5;
            float high = r.Draw(5.2f, 7), thick = 1.8f, side = r.Chance(0.5f) ? 1 : -1;
            float Top(float x)
            {
                float t = x * side / 4.5f, worn = 0.9f * Wave(x * 0.8f, salt) + 0.5f * Wave(x * 2.1f, salt + 1);
                float keep = kind switch
                {
                    0 => 1 - 0.75f * Smooth((t + 0.1f) / 0.9f),
                    1 => 0.35f + 0.65f * Smooth(MathF.Abs(t) * 1.7f - 0.35f),
                    2 => 1 - 0.18f * Wave(x * 0.5f, salt + 2),
                    3 => 0.22f + 0.78f * MathF.Exp(-6 * (t + 0.2f) * (t + 0.2f)),
                    _ => 0.55f + 0.3f * t
                };
                float merlon = kind == 2 && (x + 10) % 2.4f < 1.4f && t < 0.35f ? 1.2f : 0;
                return Math.Max(0.6f, high * keep - worn + merlon);
            }
            Hole[] holes = kind switch { 2 => [new(-0.4f * side, 1.9f, 0.2f, 1.5f, Crown.Flat, 0.5f)], 1 => [], 4 => [new(-1.0f * side, 0, 1.2f, 2.3f, Crown.Pointed)], _ => [new(-2.4f * side, 2.0f, 0.2f, 1.4f, Crown.Flat, 0.4f)] };
            Fabric f = Walling(r, -4.5f, 4.5f, thick, Top, s, holes, salt, 0.5f);
            f.Draw(r);
            foreach (Hole h in holes) if (h.W > 0.5f) Surround(r, f, h, thick / 2, 0.24f, 0.07f, Times(s.Skin, 1.04f));
            if (!r.Far)
            {
                // The foot spreads, to throw what was dropped from above outwards.
                var foot = new Fabric(Strips(-4.46f, 4.46f, r.Pick(1.1f, 3, 9), [], 1), [-0.2f, 0.26f]) { Wear = r.Near ? 0.05f : 0, Salt = salt + 3, Bend = p => new(p.X, p.Y, p.Z + (p.Z > 0 ? 0.34f * (1 - p.Y / 0.8f) : 0)) };
                for (int i = 0; i < foot.Across; i++) if (holes.All(h => h.Y > 0.5f || MathF.Abs((foot.X[i] + foot.X[i + 1]) / 2 - h.X) > h.W / 2 + 0.6f)) foot.Stand(i, 0, 0, 0.8f, KitMaterial.Ashlar, Times(s.Skin, 0.97f));
                using (r.At(0, 0, thick / 2)) foot.Draw(r);
            }
            Creeper(r, f, 1, side > 0 ? -4.3f : -0.4f, side > 0 ? 0.4f : 4.3f, high * 0.95f, salt + 5, 110);
            Creeper(r, f, -1, -3.2f, 3.2f, high * 0.6f, salt + 6, 60);
            Crest(r, f, 26, salt + 7, 0.5f);
            float Heap(float x, float z) => (1 - MathF.Sqrt(MathF.Pow((x - side * 2.3f) / 2.7f, 2) + MathF.Pow((MathF.Abs(z) - 0.8f) / 1.25f, 2))) * 1.3f * (0.6f + 0.8f * Grain(new(x, 1, z), salt)) - 0.05f;
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.72f, 0.76f, 0.50f), 0.35f), side > 0 ? -0.6f : -5.0f, side > 0 ? 5.0f : 0.6f, -2.1f, 2.1f, r.Pick(10, 5, 1), r.Pick(9, 4, 1), Heap);
            Strew(r, 18, KitMaterial.Ashlar, s.Skin, 0.5f, salt, (a, b) => new(side * (0.2f + 4.4f * a), (b < 0.5f ? -1 : 1) * (0.95f + 1.0f * Roll((int)(b * 997), salt))), (x, z) => Math.Max(0, Heap(x, z)));
        }

        // ---- Churches ---------------------------------------------------------------------------------

        /// <summary>
        /// The stone net of a great window, or as much of it as winter has left: posts, the small arches on
        /// them, and a wheel in the head.
        /// </summary>
        /// <param name="keep">How much still hangs, 0 to 1.</param>
        private static void Tracery(Relic r, Hole h, float z, uint tint, float keep, int salt)
        {
            if (r.Far) return;
            int lights = h.W > 4 ? 4 : h.W > 2 ? 3 : 2, sides = r.Pick(4, 3, 3);
            float w = h.W / lights, spring = h.Spring - w * 0.2f, thick = r.Near ? 0.085f : 0.10f;
            Vector3 P(float x, float y) => new(h.X + x, y, z);
            for (int i = 1; i < lights; i++)
            {
                float x = -h.W / 2 + w * i, up = Roll(salt, i, 1) < keep ? spring : h.Y + (spring - h.Y) * Between(0.12f, 0.6f, Roll(salt, i, 2));
                r.Vine(KitMaterial.Plaster, tint, [P(x, h.Y - 0.05f), P(x, up)], _ => thick * 1.15f, sides);
            }
            int arc = r.Pick(4, 2, 1);
            for (int i = 0; i < lights; i++)
            {
                bool a = i == 0 || Roll(salt, i, 1) < keep, b = i == lights - 1 || Roll(salt, i + 1, 1) < keep;
                if (!a && !b) continue;
                float x0 = -h.W / 2 + w * i;
                var small = new Hole(x0 + w / 2, spring - 1, w, 1 + w * 0.8f);
                var line = new List<Vector3>();
                // Half an arch stands if it is still tied to the wall.
                for (int k = a ? -arc : 0; k <= (b ? arc : 0); k++)
                {
                    float x = w / 2 * MathF.Sin(k / (float)arc * MathF.PI / 2);
                    line.Add(P(small.X + x, small.Head(x)));
                }
                if (line.Count > 1) r.Vine(KitMaterial.Plaster, tint, line, _ => thick, sides);
            }
            // Two larger arches gather the small ones, and the wheel rides on them.
            if (lights == 4 && keep > 0.45f)
            {
                var line = new List<Vector3>();
                float side = Roll(salt, 9) < 0.5f ? -1 : 1;
                for (int k = -arc - 1; k <= arc + 1; k++)
                {
                    float x = w * MathF.Sin(k / (arc + 1f) * MathF.PI / 2);
                    line.Add(P(side * w + x, new Hole(0, spring - 1, 2 * w, 1 + 2 * w * 0.8f).Head(x)));
                }
                r.Vine(KitMaterial.Plaster, tint, line, _ => thick * 1.1f, sides);
            }
            if (keep < 0.6f) return;
            float cy = spring + w * (lights == 4 ? 1.95f : lights == 3 ? 1.45f : 1.05f), rad = Math.Min(w * (lights == 4 ? 0.62f : 0.5f), h.Head(0) - cy - 0.1f);
            if (rad < 0.2f) return;
            var ring = new List<Vector3>();
            int round = r.Pick(14, 8, 6);
            for (int i = 0; i <= round * keep; i++) { float a = MathF.Tau * i / round + 1; ring.Add(P(MathF.Sin(a) * rad, cy + MathF.Cos(a) * rad)); }
            r.Vine(KitMaterial.Plaster, tint, ring, _ => thick, sides);
            for (int i = 0; i < 3 && r.Near; i++)
            {
                float a = MathF.Tau * i / 6 + 0.5f;
                r.Vine(KitMaterial.Plaster, tint, [P(MathF.Sin(a) * rad, cy + MathF.Cos(a) * rad), P(-MathF.Sin(a) * rad, cy - MathF.Cos(a) * rad)], _ => thick * 0.75f, sides);
            }
        }

        /// <summary>A buttress with a sloping head, against the outside of a wall at z = 0.</summary>
        private static void Buttress(Relic r, Stonework s, float x, float high, float wide, float deep, int salt)
        {
            if (high < 0.6f) return;
            Hewn b = Hewn.Box(new(x - wide / 2, 0, -0.1f), new(x + wide / 2, high, deep));
            b.Cut(new(0, 0.7f, 0.9f), 0.7f * high + 0.9f * deep * 0.25f);
            if (r.Near) b.Cut(new(Roll(salt, 1) - 0.5f, 1.4f, 0.2f), 1.4f * high - 0.2f * deep - 0.3f);
            b.Without(-Vector3.UnitY).Draw(r, KitMaterial.Ashlar, Times(s.Skin, 0.97f + 0.05f * Roll(salt, 2)));
            if (!r.Near || high <= 3) return;
            // Its step lies between two courses, so that it never shares a plane with a ledge of the wall.
            float step = Course(high * 0.42f, s.Course) + s.Course * 0.5f;
            Hewn.Box(new(x - wide / 2 - 0.12f, 0, -0.13f), new(x + wide / 2 + 0.12f, step, deep + 0.35f)).Cut(new(0, 0.7f, 0.9f), 0.7f * step + 0.9f * (deep + 0.05f)).Without(-Vector3.UnitY).Draw(r, KitMaterial.Ashlar, s.Skin);
        }

        private static void RuinedAbbey(Relic r)
        {
            Stonework s = CastleStone(r, 0.55f) with { Turf = 0.55f, Great = true };
            uint pale = Times(s.Skin, 1.05f);
            int salt = r.Seed * 113 + 17, kind = r.Seed % 5;
            // Which side of the nave has held: the other lies in the grass.
            int good = r.Chance(0.5f) ? 1 : -1;
            float nave = 4.7f, aisle = 9.15f, thick = 1.15f, east = -22.2f, west = 22.2f, crossing = -8.6f, eaves = r.Draw(12.4f, 14), rise = r.Draw(6.0f, 7.5f);
            bool eastStands = kind != 2, arch = kind is 0 or 3 or 4;

            // One gable stands to its point, the great window in it empty.
            void Gable(float z, float turn, bool whole, bool door)
            {
                float wide = nave + 0.75f, w = r.Draw(5.0f, 5.8f), sill = door ? 7.0f : r.Draw(3.4f, 4.2f), top = whole ? eaves + 2.2f : 9;
                float hurt = whole ? 0.35f : 1, lean = r.Chance(0.5f) ? 1 : -1, stub = r.Draw(2.5f, 5.5f);
                var great = new Hole(0, sill, w, top - sill, Crown.Pointed);
                var way = new Hole(0, 0, 2.5f, 4.4f, Crown.Pointed);
                float Top(float x)
                {
                    float line = eaves + rise * (1 - MathF.Abs(x) / wide) + 0.4f;
                    if (whole) return line - hurt * 1.6f * Wave(x * 0.9f, salt + 1) - (x * lean > 2.6f ? 2.4f * Smooth((x * lean - 2.6f) / 2.4f) : 0);
                    float t = Smooth(0.5f + 0.5f * x * lean / wide);
                    return stub + (eaves * 0.9f - stub) * t * t - 1.6f * Wave(x * 0.8f, salt + 2);
                }
                using (r.At(0, 0, z, turn))
                {
                    Hole[] holes = door ? (whole ? [way, great] : [way]) : whole ? [great] : [great with { H = 40 }];
                    Fabric f = Walling(r, -wide, wide, 1.5f, Top, s, holes, salt + (int)z, 0.7f);
                    f.Draw(r);
                    foreach (Hole h in holes) { Surround(r, f, h, 0.75f, 0.32f, 0.10f, pale); Surround(r, f, h, -0.75f, 0.26f, 0.06f, pale, -1); }
                    if (whole) Tracery(r, great, 0.1f, pale, kind is 1 or 3 ? 0.35f : 0.8f, salt + 3);
                    if (whole && !r.Far) Band(r, f, 0.03f - wide, wide - 0.03f, sill - 0.5f, 0.3f, 0.16f, pale, 1.5f, salt);
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                        using (r.At(0, 0, 0.72f))
                        {
                            if (!r.Far || whole && e == lean) Buttress(r, s, e * (wide - 0.55f), Math.Min(whole ? eaves * 0.86f : 40, Top(e * (wide - 0.55f)) - 0.8f), 1.25f, 1.35f, salt + e);
                            if (whole && !r.Far && Top(e * wide * 0.96f) > eaves - 1.2f)
                            {
                                // Pinnacles, one of them short of its spike.
                                using (r.At(e * (wide - 0.5f), Course(Top(e * wide * 0.96f), 0.4f) - 0.5f, -0.6f))
                                    if (e == lean) Hewn.Taper(0.95f, 0.95f, 0.8f, 0.8f, 0, 1.3f).Worn(salt, r.Near ? 2 : 0, 0.3f).Draw(r, KitMaterial.Ashlar, pale);
                                    else { Hewn.Block(1.06f, 1.5f, 1.06f).Draw(r, KitMaterial.Ashlar, pale); using (r.At(0, 1.48f, 0)) r.Turn(KitMaterial.Ashlar, pale, 4, [new(0.62f, 0), new(0.05f, 2.4f)], null, 0, false, false, 0.5f); }
                            }
                        }
                    Crest(r, f, 8, salt + 5);
                    if (whole) Creeper(r, f, 1, lean > 0 ? -wide : wide - 3.2f, lean > 0 ? -wide + 3.2f : wide, eaves * 0.75f, salt + 6, 45);
                }
            }
            Gable(east, MathF.PI, eastStands, false);
            Gable(west, 0, !eastStands || kind == 4, true);

            // The arches of the nave, and over them what is left of the upper windows.
            float from = crossing + 0.6f, to = west - 1.4f;
            int bays = 6;
            float bay = (to - from) / bays;
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                bool stands = side == good;
                using (r.At(side * nave, 0, 0, side * MathF.PI / 2))
                {
                    // Local x runs to -z on the right side of the church and to +z on the left.
                    float X(float z) => -side * z;
                    float a = Math.Min(X(from), X(to)), b = Math.Max(X(from), X(to));
                    float broke = r.Draw(0.25f, 0.75f), third = r.Draw(0.3f, 0.7f);
                    float Top(float x)
                    {
                        float z = -side * x, t = (z - from) / (to - from), worn = 1.2f * Wave(z * 0.45f, salt + 7 * side) + 0.6f * Wave(z * 1.3f, salt + 8 * side);
                        // It is highest where it leans on the crossing and falls away to the west.
                        float keep = stands ? Between(eaves, 7.8f, Smooth((t - third) / 0.22f)) : Between(eaves * 0.8f, 0.9f, Smooth((t - broke * 0.35f) / 0.12f)) + (MathF.Abs(t - 0.78f) < 0.1f ? 4.5f : 0);
                        return Math.Max(0.5f, keep - worn);
                    }
                    var holes = new List<Hole>();
                    for (int i = 0; i < bays; i++)
                    {
                        float x = X(from + (i + 0.5f) * bay);
                        holes.Add(new(x, 0, bay - 1.35f, 6.1f, Crown.Pointed));
                        if (!r.Far) holes.Add(new(x, 9.1f, 1.2f, 2.7f, Crown.Pointed, 0.2f));
                    }
                    Fabric f = Walling(r, a, b, thick, Top, s, holes, salt + 31 * side, 0.75f);
                    f.Draw(r);
                    foreach (Hole h in holes)
                    {
                        if (h.W > 2) foreach (int face in (ReadOnlySpan<int>)[-1, 1]) Surround(r, f, h, face * thick / 2, 0.22f, 0.09f, pale, face);
                        else if (r.Near && Top(h.X) > h.Top + 0.3f) Tracery(r, h, 0, pale, 0.9f, salt + (int)h.X);
                    }
                    if (r.Near && stands) Band(r, f, a + 0.03f, b - 0.03f, 8.2f, 0.26f, 0.14f, pale, 1.5f, salt);
                    // Clustered shafts on the piers, with small capitals from which the arches spring.
                    for (int i = 0; i <= bays && !r.Far; i++)
                    {
                        float x = X(from + i * bay);
                        foreach (int face in (ReadOnlySpan<int>)[-1, 1])
                        {
                            float up = Math.Min(Top(Math.Clamp(x, a + 0.4f, b - 0.4f)) - 0.4f, face < 0 ? 8.4f : 3.6f);
                            if (up < 0.6f || i == 0 && face > 0) continue;
                            using (r.At(Math.Clamp(x, a + 0.3f, b - 0.3f), 0, face * (thick / 2 + 0.02f)))
                            {
                                bool cap = up > (face < 0 ? 8.3f : 3.5f);
                                if (r.Near)
                                {
                                    r.Turn(KitMaterial.Plaster, pale, 6, [new(0.36f, 0), new(0.36f, 0.25f), new(0.2f, 0.47f)], lid: false);
                                    r.Turn(KitMaterial.Plaster, pale, 6, [new(0.21f, 0.38f), new(0.21f, up)], null, cap ? 0 : 0.4f);
                                    if (cap) using (r.At(0, up - 0.02f, 0)) r.Turn(KitMaterial.Plaster, pale, 6, [new(0.22f, 0), new(0.25f, 0.08f), new(0.36f, 0.38f), new(0.36f, 0.48f)]);
                                }
                                else r.Turn(KitMaterial.Plaster, pale, 5, [new(0.25f, 0), new(0.25f, up)]);
                            }
                        }
                    }
                    Crest(r, f, 11, salt + 9 * side);
                    if (stands) Creeper(r, f, -1, X(from + 2.4f * bay) - 2.4f, X(from + 2.4f * bay) + 2.4f, 7, salt + 33, 60);
                }

                // The outer wall of the aisle: low, with the feet of its windows, a buttress at every bay.
                using (r.At(side * aisle, 0, 0, side * MathF.PI / 2))
                {
                    float X(float z) => -side * z;
                    float a = Math.Min(X(from - 1), X(to + 1)), b = Math.Max(X(from - 1), X(to + 1)), full = stands ? r.Draw(4.5f, 6) : r.Draw(1.6f, 3.4f);
                    float Top(float x) { float z = -side * x; return Math.Max(0.4f, full * (0.45f + 0.75f * Wave(z * 0.16f, salt + 11 * side)) - 0.7f * Wave(z * 0.9f, salt + 12 * side)); }
                    var holes = new List<Hole>();
                    for (int i = 0; i < bays; i++) if (!r.Far) holes.Add(new(X(from + (i + 0.5f) * bay), 1.7f, 1.35f, 3.2f, Crown.Pointed, 0.2f));
                    Fabric f = Walling(r, a, b, 0.95f, Top, s, holes, salt + 37 * side, r.Far ? 3 : 0.9f);
                    f.Draw(r);
                    foreach (Hole h in holes) Surround(r, f, h, 0.475f, 0.18f, 0.05f, pale);
                    for (int i = 0; i <= bays && !r.Far; i++)
                    {
                        float x = Math.Clamp(X(from + i * bay), a + 0.5f, b - 0.5f);
                        using (r.At(0, 0, 0.45f)) Buttress(r, s, x, Math.Min(3.9f, Top(x) - 0.2f), 0.8f, 0.72f, salt + i);
                    }
                    Crest(r, f, 8, salt + 13 * side);
                }
            }

            // The great arch before the choir stands by itself.
            using (r.At(0, 0, crossing))
            {
                var high = new Hole(0, 0, 7.0f, eaves - 0.6f, Crown.Pointed);
                float Top(float x) => arch ? eaves + 2.0f - 1.7f * Wave(x * 0.7f, salt + 21) - (MathF.Abs(x) > 4.6f ? 1.5f : 0) : x * good > 0 ? eaves * 0.9f - 1.5f * Wave(x, salt) - 0.8f * MathF.Max(0, 4.6f - x * good) : 3.2f - 1.5f * Wave(x, salt);
                Fabric f = Walling(r, -5.35f, 5.35f, 1.3f, Top, s, [high], salt + 41, 0.62f);
                f.Draw(r);
                foreach (int face in (ReadOnlySpan<int>)[-1, 1]) Surround(r, f, high, face * 0.65f, 0.34f, 0.11f, pale, face);
                Crest(r, f, 10, salt + 42);
            }
            // The choir behind it: walls with tall lancets, broken down towards the gable that outlived them.
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                using (r.At(side * nave, 0, (east + crossing) / 2, side * MathF.PI / 2))
                {
                    float len = (crossing - east) / 2 - 0.70f, up = side == good ? eaves : r.Draw(2.6f, 6);
                    Hole[] holes = r.Far ? [] : [new(-len * 0.62f, 3.0f, 1.15f, 6.4f, Crown.Pointed, 0.25f), new(0, 3.0f, 1.15f, 6.4f, Crown.Pointed, 0.25f), new(len * 0.62f, 3.0f, 1.15f, 6.4f, Crown.Pointed, 0.25f)];
                    Fabric f = Walling(r, -len, len, 1.1f, x => Math.Max(0.6f, up * (0.72f + 0.28f * Smooth(MathF.Abs(x) / len)) - 1.8f * Wave(x * 0.5f, salt + 15 * side) - 0.8f * Wave(x * 1.5f, salt + 16 * side)), s, holes, salt + 45 * side, r.Far ? 1.6f : 0.7f);
                    f.Draw(r);
                    foreach (Hole h in holes) Surround(r, f, h, 0.55f, 0.2f, 0.06f, pale);
                    Crest(r, f, 8, salt + 46 * side);
                }

            // Grass has come up through the floor, and the fallen arches lie where they lay down.
            float Heap(float x, float z)
            {
                float d = MathF.Abs(x + good * nave * 0.9f) / 3.4f, t = Smooth((z - from) / 6) * Smooth((to - z) / 5);
                return MathF.Max(0, 1 - d) * 1.9f * t * (0.4f + 1.1f * Grain(new(x * 0.6f, 1, z * 0.4f), salt)) - 0.12f;
            }
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.70f, 0.76f, 0.48f), 0.5f), good > 0 ? -8.2f : 0.6f, good > 0 ? -0.6f : 8.2f, from, to, r.Pick(8, 4, 1), r.Pick(26, 10, 1), Heap);
            Strew(r, 27, KitMaterial.Ashlar, s.Skin, 0.62f, salt, (a, b) => new(-good * (nave + (a - 0.45f) * 7), Between(from + 1, to - 1, b)), (x, z) => Math.Max(0, Heap(x, z)));
            if (r.Near)
                for (int i = 0; i < 4; i++)
                    Toppled(r, pale, new(-good * (0.6f + 2.6f * Roll(salt, i, 5)), Between(from + 3, to - 5, (i + Roll(salt, i, 6)) / 4)), (Roll(salt, i, 7) - 0.5f) * 1.6f + (good > 0 ? 1.2f : -1.2f), 0.34f, 3, 0.75f, salt + i, null, null, 9);
        }

        private static void RuinedChapel(Relic r)
        {
            Stonework s = CastleStone(r, 0.8f) with { Dressed = r.Seed % 2 == 0 ? KitMaterial.Rubble : KitMaterial.Ashlar };
            uint pale = Times(s.Skin, 1.05f);
            int salt = r.Seed * 127 + 19, kind = r.Seed % 5, end = kind % 2 == 0 ? 1 : -1, good = r.Chance(0.5f) ? 1 : -1;
            float hx = 3.3f, hz = 6.4f, thick = 0.85f, eaves = r.Draw(3.6f, 4.4f), rise = r.Draw(3.2f, 4.0f);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                bool stands = side == end, front = side > 0;
                float stub = r.Draw(1.2f, 3.6f);
                Hole main = front ? new(0, 0, 1.35f, 2.7f, Crown.Pointed) : new(0, 1.7f, 1.7f, 3.4f, Crown.Pointed, 0.3f);
                // Over the west gable hung one bell.
                var bell = new Hole(0, eaves + rise + 0.1f, 0.62f, 1.15f, Crown.Pointed);
                bool cote = stands && kind != 3;
                float Top(float x)
                {
                    float line = eaves + rise * (1 - MathF.Abs(x) / hx) + 0.35f;
                    if (cote && MathF.Abs(x) < 0.85f) return eaves + rise + 2.0f - 0.5f * MathF.Abs(x);
                    return stands ? line - 0.9f * Wave(x * 1.1f, salt) - (x * good < -1.8f ? 1.2f : 0) : stub + 1.6f * Smooth(0.5f + x * good / 5) - 0.9f * Wave(x * 1.2f, salt + 1);
                }
                using (r.At(0, 0, side * (hz - thick / 2), front ? 0 : MathF.PI))
                {
                    Hole[] holes = cote ? [main, bell] : stands && front ? [main, new(0, 4.0f, 0.6f, 1.7f, Crown.Pointed)] : [main];
                    Fabric f = Walling(r, -hx, hx, thick, Top, s, holes, salt + side, 0.5f);
                    f.Draw(r);
                    Surround(r, f, main, thick / 2, 0.24f, 0.08f, pale);
                    if (stands && !front) Tracery(r, main, 0, pale, 0.8f, salt);
                    Crest(r, f, 9, salt + 2 * side);
                    if (stands) Creeper(r, f, 1, good > 0 ? -hx : 0.6f, good > 0 ? -0.6f : hx, eaves + 1.4f, salt + 3, 60);
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1]) using (r.At(0, 0, thick / 2)) if (!r.Far) Buttress(r, s, e * (hx - 0.4f), Math.Min(eaves * 0.8f, Top(e * (hx - 0.4f)) - 0.4f), 0.7f, 0.6f, salt + e + side);
                }
            }
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                using (r.At(side * (hx - thick / 2), 0, 0, side * MathF.PI / 2))
                {
                    float up = side == good ? eaves : eaves * r.Draw(0.35f, 0.65f), len = hz - thick;
                    Hole[] holes = [new(-3.4f, 1.5f, 0.62f, 1.9f, Crown.Pointed, 0.28f), new(0, 1.5f, 0.62f, 1.9f, Crown.Pointed, 0.28f), new(3.4f, 1.5f, 0.62f, 1.9f, Crown.Pointed, 0.28f)];
                    float Top(float x)
                    {
                        float towards = -side * x * end / len;
                        return Math.Max(0.5f, up * (0.72f + 0.28f * towards) - 1.0f * Wave(x * 0.6f, salt + 5 * side) - 0.4f * Wave(x * 1.9f, salt + 6 * side));
                    }
                    Fabric f = Walling(r, -len, len, thick, Top, s, holes, salt + 21 * side, r.Middle ? 0.95f : 0.55f);
                    f.Draw(r);
                    foreach (Hole h in holes) Surround(r, f, h, thick / 2, 0.16f, 0.05f, pale);
                    Sockets(r, f, -len + 0.5f, len - 0.5f, eaves - 0.7f, 1.05f);
                    Crest(r, f, 12, salt + 7 * side);
                    if (side == good) Creeper(r, f, 1, -len, -len * 0.15f, eaves, salt + 9, 40);
                }
            float Heap(float x, float z) => MathF.Max(0, 1 - Vector2.Distance(new(x, z * 0.6f), new(-good * 2.2f, -end * 1.8f)) / 2.8f) * 1.7f * (0.5f + Grain(new(x, 1, z), salt)) + (MathF.Abs(x) < hx - 0.4f && MathF.Abs(z) < hz - 0.4f ? 0.12f : -0.25f);
            if (!r.Far) r.Mound(KitMaterial.Rubble, Mix(s.Core, Rgb(0.66f, 0.76f, 0.44f), 0.6f), -4.6f, 4.6f, -7.2f, 7.2f, r.Pick(13, 4, 1), r.Pick(18, 6, 1), Heap);
            Strew(r, r.Near ? 19 : 8, KitMaterial.Ashlar, s.Skin, 0.45f, salt, (a, b) => new(-good * (1.2f + 3.2f * a), -end * 2.6f + (b - 0.5f) * 8), (x, z) => Math.Max(0, Heap(x, z)));
        }
    }
}
