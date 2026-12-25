#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>Stones that were old when the first of the old kings asked who had set them up.</summary>
    private static partial class Ruins
    {
        private static uint FieldStone(Relic r)
        {
            r.Moss = 0.42f;
            r.MossTint = Rgb(0.58f, 0.58f, 0.30f);
            r.Stain = 0.42f;
            return Times(Mix(Rgb(0.80f, 0.80f, 0.80f), Rgb(0.86f, 0.80f, 0.72f), r.Draw(0, 1)), r.Draw(0.86f, 1));
        }

        /// <summary>One upright boulder, foot at a point, wide across its own x.</summary>
        /// <param name="point">How much it narrows upwards.</param>
        /// <param name="bears">Something lies on it.</param>
        private static void Menhir(Relic r, uint stone, Vector2 at, float w, float h, float d, float turn, float lean, float point, int salt, int near, int middle, bool bears = false)
        {
            uint tint = Times(stone, 0.88f + 0.2f * Roll(salt, 1));
            if (r.Far)
            {
                using (r.Within(Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at.X, 0, at.Y)))
                {
                    // The foot is never seen, nor the head under a lintel, where three sides will do; the thin ones end in a ridge.
                    float half = w / 2, head = half * (1 - point), front = d / 2;
                    if (bears)
                    {
                        r.Poly(KitMaterial.Plaster, tint, [new(-half, -0.1f, front), new(half, -0.1f, front), new(head, h, front * 0.8f), new(-head, h, front * 0.8f)]);
                        r.Poly(KitMaterial.Plaster, tint, [new(half, -0.1f, front), new(0, -0.1f, -front), new(0, h, -front * 0.8f), new(head, h, front * 0.8f)]);
                        r.Poly(KitMaterial.Plaster, tint, [new(0, -0.1f, -front), new(-half, -0.1f, front), new(-head, h, front * 0.8f), new(0, h, -front * 0.8f)]);
                    }
                    else
                    {
                        bool small = d < 1.15f;
                        Hewn far = Hewn.Taper(w, d, w * (1 - point), small ? 0 : d * 0.7f, -0.1f, h);
                        far.Faces.RemoveRange(small ? 4 : 5, small ? 2 : 1);
                        if (small) foreach (int side in (ReadOnlySpan<int>)[1, 3]) far.Faces[side] = far.Faces[side][..3];
                        far.Draw(r, KitMaterial.Plaster, tint);
                    }
                }
                return;
            }
            var c = new Clay();
            float sx = (Roll(salt, 2) - 0.5f) * 0.3f, cut = (Roll(salt, 3) - 0.5f) * 0.9f;
            c.Slab(0, h * 0.42f, 0, w * 0.5f, h * 0.62f, d * 0.5f, Math.Min(w, d) * 0.26f, 0, false, 0, 0, sx * 0.2f, point * 0.5f);
            c.Ball(w * 0.15f * sx, h * 0.25f, 0, w * 0.55f, h * 0.36f, d * 0.56f, w * 0.2f);
            float rough = Math.Min(w, d) * 0.34f;
            c.Weather = p => rough * (Grain(p * (1.1f / Math.Max(0.5f, w)), salt) - 0.45f) + rough * 0.45f * (Grain(p * new Vector3(2.6f, 1.1f, 2.6f), salt + 1) - 0.45f);
            c.Break = p => p.Y + cut * p.X - h + rough * (Grain(p * 2.1f, salt + 2) - 0.5f);
            using (r.Within(Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at.X, 0, at.Y)))
                c.Draw(r, KitMaterial.Plaster, tint, new(-w, -0.4f, -d), new(w, h * 1.12f, d), r.Pick(Math.Max(0.09f, MathF.Sqrt(w * h) * 0.085f), MathF.Sqrt(w * h) * 0.16f, 1), r.Pick(near, middle, 10), null, 40);
        }

        private static void Turfs(Relic r, int count, int salt, Func<float, float, Vector2> where, float high = 0.4f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 p = where(Roll(salt, i, 5), Roll(salt, i, 6));
                Tuft(r, new(p.X, 0, p.Y), high, 5, 0.045f, 0.5f, Mix(Rgb(0.42f, 0.56f, 0.24f), Rgb(0.60f, 0.64f, 0.32f), Roll(salt, i, 7)), salt * 3 + i);
            }
        }

        private static void StoneCircle(Relic r)
        {
            uint stone = FieldStone(r);
            int salt = r.Seed * 163 + 33, kind = r.Seed % 5;
            float radius = 11.2f;
            int n = kind switch { 0 => 13, 1 => 13, 2 => 11, 3 => 16, _ => 12 };
            bool lintels = kind is 0 or 4;
            // The more there are of them, the less each gets.
            int near = kind == 0 ? 165 : 230, middle = kind == 0 ? 38 : 58;
            var up = new int[n];
            for (int i = 0; i < n; i++) up[i] = Roll(salt, i, 2) < 0.72f ? 2 : Roll(salt, i, 2) < 0.9f ? 1 : 0;
            // Whether a stone still carries the one that lay from it to the next.
            bool Carries(int i) => lintels && up[i] == 2 && up[(i + 1) % n] == 2 && Roll(salt, i, 8) >= 0.3f;
            for (int i = 0; i < n; i++)
            {
                float a = MathF.Tau * (i + (lintels ? 0 : 0.3f * (Roll(salt, i, 1) - 0.5f))) / n;
                float d = radius * (lintels ? 0.94f : 1 - 0.05f * Roll(salt, i, 3));
                Vector2 at = new(MathF.Sin(a) * d, MathF.Cos(a) * d);
                // Some have fallen, some went into the walls of farms.
                if (up[i] == 0) continue;
                float w = kind switch { 0 => 1.9f, 1 => Between(1.0f, 1.6f, Roll(salt, i, 4)), 2 => Between(1.7f, 2.9f, Roll(salt, i, 4)), 3 => Between(1.0f, 1.7f, Roll(salt, i, 4)), _ => 1.7f };
                float h = kind switch { 0 => 4.1f, 1 => Between(3.2f, 4.9f, Roll(salt, i, 5)), 2 => Between(2.2f, 3.9f, Roll(salt, i, 5)), 3 => Between(2.0f, 4.2f, Roll(salt, i, 5)), _ => 3.6f };
                float deep = kind == 1 ? 0.5f : lintels ? 1.05f : 0.95f;
                if (up[i] == 2) Menhir(r, stone, at, w, h, deep, a + (Roll(salt, i, 6) - 0.5f) * (lintels ? 0.05f : 0.35f), (Roll(salt, i, 7) - 0.5f) * (lintels ? 0.02f : 0.22f), lintels ? 0.12f : kind == 1 ? 0.35f : 0.25f, salt * 17 + i, near, middle, Carries(i) || Carries((i + n - 1) % n));
                else Fallen(r, stone, at, w, h, deep, a + (Roll(salt, i, 6) - 0.5f), salt * 17 + i, near * 4 / 5, middle * 4 / 5);
            }
            void Lintel(Vector2 a, Vector2 b, float y, int id, int sunk = 0)
            {
                Vector2 mid = (a + b) / 2, way = b - a;
                float l = way.Length() + (r.Far ? 1.9f : 0.95f), turn = MathF.Atan2(-way.Y, way.X);
                // Neighbours meet on one stone, one of them a little sunk into it.
                using (r.At(mid.X, y - 0.16f - 0.03f * sunk, mid.Y, turn)) Hewn.Block(l, 0.85f, 1.15f).Worn(id, r.Pick(4, 1, 0), 0.05f).Draw(r, KitMaterial.Plaster, Times(stone, 0.95f + 0.1f * Roll(id, 1)));
            }
            for (int i = 0; i < n; i++)
            {
                if (!Carries(i)) continue;
                Vector2 P(int k) => new(MathF.Sin(MathF.Tau * k / n) * radius * 0.94f, MathF.Cos(MathF.Tau * k / n) * radius * 0.94f);
                Lintel(P(i), P(i + 1), kind == 0 ? 4.1f : 3.6f, salt + i, i == n - 1 ? 2 : i % 2);
            }
            if (kind == 0)
                for (int i = 0; i < 4; i++)
                {
                    // The great pairs within, set in a horseshoe that opens to the front.
                    float a = MathF.PI + (i - 1.5f) * 0.92f, d = 5.0f;
                    Vector2 mid = new(MathF.Sin(a) * d, MathF.Cos(a) * d), side = new Vector2(MathF.Cos(a), -MathF.Sin(a)) * 1.35f;
                    bool whole = Roll(salt, i, 9) > 0.28f;
                    Menhir(r, stone, mid + side, 2.0f, 5.9f, 1.2f, a, 0, 0.12f, salt * 19 + i, 215, 48, whole);
                    if (whole)
                    {
                        Menhir(r, stone, mid - side, 2.0f, 5.9f, 1.2f, a, 0, 0.12f, salt * 23 + i, 215, 48, true);
                        Lintel(mid + side, mid - side, 5.9f, salt + 50 + i, i % 2);
                    }
                    else Fallen(r, stone, mid - side * 1.3f - Vector2.Normalize(mid) * 1.6f, 2.0f, 5.4f, 1.1f, a + 0.3f, salt * 23 + i, 180, 42);
                }
            else if (kind == 1) Menhir(r, stone, new(0.2f, 0), 1.5f, 5.6f, 0.55f, 0.2f, 0.04f, 0.3f, salt * 29, 420, 90);
            else if (kind == 3)
                for (int i = 0; i < 3; i++) Menhir(r, stone, new((i - 1) * 1.7f, -0.6f * (i % 2)), 1.3f, i == 1 ? 2.6f : 1.8f, 0.7f, 0, (i - 1) * 0.08f, 0.3f, salt * 29 + i, 220, 54);
            else Fallen(r, stone, new(0.3f, -0.8f), 1.7f, 3.4f, 0.9f, 0.4f, salt * 29, 260, 60);
            if (!r.Far && kind is 2 or 3)
            {
                // A low bank round it, open towards the front.
                var bank = new Vector3[r.Pick(49, 21, 2), 5];
                int nu = bank.GetLength(0);
                for (int i = 0; i < nu; i++)
                    for (int k = 0; k < 5; k++)
                    {
                        float t = 0.16f + (MathF.Tau - 0.32f) * i / (nu - 1), d = 12.9f - k * 0.32f;
                        float y = k is 0 or 4 || i == 0 || i == nu - 1 ? -0.08f : (k == 2 ? 0.62f : 0.4f) * (0.7f + 0.6f * Wave(t * 9, salt));
                        bank[i, k] = new(MathF.Sin(t) * d, y, MathF.Cos(t) * d);
                    }
                r.Shell(KitMaterial.Straw, Rgb(0.50f, 0.60f, 0.28f), bank);
            }
            Turfs(r, 26, salt, (a, b) => { float t = MathF.Tau * a; return new Vector2(MathF.Sin(t), MathF.Cos(t)) * (radius + 0.4f + 0.9f * b); });
        }

        /// <summary>A menhir that has gone over and sunk.</summary>
        private static void Fallen(Relic r, uint stone, Vector2 at, float w, float h, float d, float turn, int salt, int near, int middle)
        {
            uint tint = Times(stone, 0.88f + 0.2f * Roll(salt, 1));
            // Lying down it is lower than the grass from as far as that.
            if (r.Far) return;
            var c = new Clay();
            c.Slab(0, d * 0.2f, 0, w * 0.5f, d * 0.5f, h * 0.5f, d * 0.3f, 0, false, 0, 0.06f * (Roll(salt, 4) - 0.5f), 0.14f * (Roll(salt, 5) - 0.5f));
            c.Weather = p => 0.34f * d * (Grain(p * 1.1f, salt) - 0.4f) + 0.14f * d * (Grain(p * 2.7f, salt + 1) - 0.45f);
            using (r.At(at.X, 0, at.Y, turn))
                c.Draw(r, KitMaterial.Plaster, tint, new(-w, -0.3f, -h * 0.65f), new(w, d * 1.3f, h * 0.65f), r.Pick(MathF.Sqrt(w * h) * 0.08f, MathF.Sqrt(w * h) * 0.15f, 1), r.Pick(near, middle, 10), null, 40);
        }

        private static void Dolmen(Relic r)
        {
            uint stone = FieldStone(r);
            int salt = r.Seed * 167 + 35, kind = r.Seed % 5;
            float high = r.Draw(1.5f, 2.0f), w = r.Draw(3.4f, 4.2f), l = r.Draw(4.2f, 5.2f);
            const int m = 30;
            Menhir(r, stone, new(-1.15f, 1.0f), 1.5f, high, 0.62f, MathF.PI / 2 + 0.1f, 0.05f, 0.1f, salt, 170, m);
            Menhir(r, stone, new(1.2f, 0.9f), 1.6f, high, 0.62f, MathF.PI / 2 - 0.12f, -0.05f, 0.1f, salt + 1, 170, m);
            Menhir(r, stone, new(0.05f, -1.45f), 1.9f, high * 0.98f, 0.6f, 0.05f, 0, 0.12f, salt + 2, 170, m);
            if (kind != 2 && !r.Far) Menhir(r, stone, new(-1.35f, -0.9f), 1.1f, high * 0.8f, 0.5f, MathF.PI / 2, 0.12f, 0.2f, salt + 3, 110, m);
            // The table: as much as thirty yoke of oxen could drag.
            var c = new Clay();
            float thick = r.Draw(0.62f, 0.85f), tilt = r.Draw(-0.10f, 0.10f) + (kind == 3 ? 0.22f : 0);
            c.Slab(0, thick * 0.35f, 0, w * 0.47f, thick * 0.5f, l * 0.47f, thick * 0.36f, 0);
            c.Ball(0.2f, thick * 0.55f, -0.3f, w * 0.42f, thick * 0.62f, l * 0.40f, 0.5f);
            c.Weather = p => 0.42f * (Grain(p * 0.75f, salt + 4) - 0.42f) * (MathF.Abs(p.X) / w + MathF.Abs(p.Z) / l + 0.35f) + 0.12f * (Grain(p * 2.2f, salt + 5) - 0.45f);
            if (r.Far) using (r.At(0, high - 0.1f, -0.15f)) Hewn.Taper(w, l, w * 0.75f, l * 0.75f, 0, thick).Draw(r, KitMaterial.Plaster, stone);
            else using (r.Within(Matrix4x4.CreateRotationX(tilt) * Matrix4x4.CreateRotationZ(tilt * 0.4f) * Matrix4x4.CreateTranslation(0, high - 0.02f, -0.1f)))
                    c.Draw(r, KitMaterial.Plaster, Times(stone, 1.03f), new(-w * 0.62f, -0.5f, -l * 0.62f), new(w * 0.62f, thick * 1.7f, l * 0.62f), r.Pick(0.17f, 0.29f, 1), r.Pick(560, 166, 10), null, 42);
            if (kind is 0 or 4 && r.Near) Fallen(r, stone, new(1.7f, 2.4f), 0.8f, 1.6f, 0.5f, 0.9f, salt + 6, 90, 10);
            Turfs(r, 8, salt, (a, b) => { float t = MathF.Tau * a; return new(MathF.Sin(t) * (1.5f + 0.7f * b), MathF.Cos(t) * (1.7f + 1.0f * b)); });
        }

        private static void Barrow(Relic r)
        {
            uint stone = FieldStone(r);
            int salt = r.Seed * 173 + 37, kind = r.Seed % 5;
            float radius = 8.1f, high = r.Draw(3.0f, 4.4f), door = 1.15f, tall = 1.65f;
            uint turf = Mix(Rgb(0.50f, 0.60f, 0.28f), Rgb(0.66f, 0.62f, 0.34f), r.Draw(0, 0.7f));
            bool open = kind != 2;
            float dent = kind is 2 or 4 ? 1 : 0;
            float Height(float a, float t)
            {
                // Round and steep at the kerb, flatter above; where somebody has dug for gold it has sunk in.
                float y = high * MathF.Pow(MathF.Max(0, 1 - t * t), 0.62f) * (0.93f + 0.14f * Wave(2 + 1.7f * MathF.Sin(a) + t, salt));
                return y - dent * 1.3f * MathF.Exp(-t * t * 14);
            }
            int around = r.Pick(56, 26, 14), rings = r.Pick(10, 5, 3);
            var p = new Vector3[around + 1, rings + 1];
            for (int i = 0; i <= around; i++)
                for (int k = 0; k <= rings; k++)
                {
                    float a = MathF.Tau * i / around, t = 1 - k / (float)rings;
                    t = MathF.Pow(t, 0.8f);
                    Vector3 q = new(MathF.Sin(a) * radius * t, k == 0 ? -0.05f : Height(a, t), MathF.Cos(a) * radius * t);
                    // Cut back over the way in.
                    float cut = radius * 0.80f;
                    if (open && MathF.Abs(q.X) < 2.6f && q.Z > cut) { q.Z = cut + 0.1f; }
                    p[i, k] = q;
                }
            r.Shell(KitMaterial.Straw, turf, p, true);
            // Kerb stones, shoulder to shoulder.
            int kerbs = r.Pick(30, 14, 0);
            for (int i = 0; i < kerbs; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / kerbs;
                if (open && MathF.Cos(a) > 0.90f || Roll(salt, i, 1) < 0.1f) continue;
                float w = MathF.Tau * radius / kerbs * Between(0.75f, 1.02f, Roll(salt, i, 2)), h = Between(0.55f, 1.05f, Roll(salt, i, 3));
                if (r.Near) Menhir(r, stone, new(MathF.Sin(a) * (radius + 0.1f), MathF.Cos(a) * (radius + 0.1f)), w, h, 0.6f, a, (Roll(salt, i, 4) - 0.5f) * 0.2f, 0.2f, salt * 7 + i, 66, 20);
                else Block(r, KitMaterial.Plaster, stone, new(MathF.Sin(a) * (radius + 0.05f), -0.1f, MathF.Cos(a) * (radius + 0.05f)), w, h, 0.6f, a, 0, 0, salt + i, 1);
            }
            if (open)
            {
                // A front of dry stone, curved inwards, and the low door that everybody dares everybody to enter.
                var s = new Stonework(Times(stone, 1.02f), stone, 0.3f) { Dressed = KitMaterial.Rubble, Turf = 0.9f, Thick = 0.25f };
                float z = radius * 0.86f;
                Fabric f = Walling(r, -2.9f, 2.9f, 1.1f, x => 2.55f - 0.28f * MathF.Abs(x) - 0.35f * Wave(x * 1.4f, salt), s, r.Far ? [] : [new Hole(0, 0, door, tall, Crown.Flat)], salt, 0.55f);
                f.Bend = q => q with { Z = q.Z + 0.075f * q.X * q.X };
                f.Round = true;
                using (r.At(0, 0, z - 0.45f)) { f.Draw(r); Crest(r, f, 12, salt + 1, 0.4f); }
                // The dark of the passage; from afar a patch on the wall will do.
                float dark = r.Far ? z + 0.15f : z - 0.95f, dw = r.Far ? door / 2 : door, dh = r.Far ? tall : tall + 0.2f;
                r.Poly(KitMaterial.Iron, Rgb(0.16f, 0.15f, 0.14f), [new(-dw, 0, dark), new(dw, 0, dark), new(dw, dh, dark), new(-dw, dh, dark)]);
                if (!r.Far)
                {
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1]) Menhir(r, stone, new(e * (door / 2 + 0.36f), z + 0.22f), 0.62f, tall + 0.06f, 0.5f, 0, 0, 0.05f, salt + 90 + e, 130, 34);
                    using (r.At(0, tall - 0.03f, z + 0.18f)) Hewn.Block(door + 1.75f, 0.52f, 0.95f).Worn(salt, r.Near ? 4 : 1, 0.06f).Draw(r, KitMaterial.Plaster, Times(stone, 1.03f));
                    if (kind is 1 or 3) Fallen(r, stone, new(1.5f, z + 1.35f), 1.0f, 1.5f, 0.35f, 0.7f, salt + 95, 110, 34);
                }
            }
            if (r.Near)
                for (int i = 0; i < 46; i++)
                {
                    float a = MathF.Tau * Roll(salt, i, 5), t = 0.95f * MathF.Sqrt(Roll(salt, i, 6));
                    Vector3 at = new(MathF.Sin(a) * radius * t, Height(a, t) - 0.03f, MathF.Cos(a) * radius * t);
                    if (open && at.Z > radius * 0.7f && MathF.Abs(at.X) < 3) continue;
                    Tuft(r, at, 0.5f, 5, 0.05f, 0.55f, Times(turf, 1.15f), salt * 3 + i);
                }
        }

        private static void StoneShip(Relic r)
        {
            uint stone = FieldStone(r);
            int salt = r.Seed * 179 + 39, kind = r.Seed % 5, n = kind switch { 1 => 11, 3 => 15, _ => 13 };
            float half = r.Draw(14.2f, 15.2f), beam = r.Draw(3.3f, 3.9f);
            // Two rows of stones meeting at a high stem and a high stern, the tallest at the ends.
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n * 2 - 1, z = t * half * 0.95f, x = side * beam * (1 - MathF.Pow(MathF.Abs(t), 2.4f)), fate = Roll(salt, i, side + 3);
                    if (fate < 0.07f) continue;
                    float h = 0.75f + 1.0f * MathF.Pow(MathF.Abs(t), 1.8f) + 0.45f * Roll(salt, i, side + 6), w = Between(0.7f, 1.05f, Roll(salt, i, side + 9)), slope = side * beam * 2.4f * MathF.Pow(MathF.Abs(t), 1.4f) * MathF.Sign(t) / (half * 0.95f);
                    float turn = side * MathF.PI / 2 + MathF.Atan(slope);
                    if (fate < 0.17f) Fallen(r, stone, new(x + side * 0.4f, z), w, h * 1.1f, 0.4f, turn, salt * 31 + i * 2 + side, 85, 24);
                    else Menhir(r, stone, new(x, z), w, h, 0.42f, turn, (Roll(salt, i, side + 12) - 0.5f) * 0.3f, 0.35f, salt * 31 + i * 2 + side, 112, 29);
                }
            foreach (int end in (ReadOnlySpan<int>)[-1, 1])
                Menhir(r, stone, new(0, end * half), 1.25f, end > 0 ? 3.7f : 3.1f, 0.62f, 0, end * 0.03f, 0.5f, salt + 70 + end, 320, 76);
            if (kind is 0 or 3) Menhir(r, stone, new(0.1f, 1.5f), 0.7f, 2.3f, 0.6f, 0.4f, 0.05f, 0.3f, salt + 80, 200, 50);
            else if (kind == 2 && !r.Far)
                r.Mound(KitMaterial.Straw, Rgb(0.52f, 0.60f, 0.30f), -2.3f, 2.3f, -4, 4, r.Pick(10, 5, 1), r.Pick(12, 6, 1), (x, z) => (1 - x * x / 4.6f - z * z / 13) * 0.75f);
            Turfs(r, 34, salt, (a, b) => { float t = a * 2 - 1; return new((b < 0.5f ? -1 : 1) * (beam * (1 - MathF.Pow(MathF.Abs(t), 2.4f)) + 0.35f), t * half); });
        }

        private static void RuneStone(Relic r)
        {
            uint stone = FieldStone(r);
            int salt = r.Seed * 181 + 41, kind = r.Seed % 5;
            float h = r.Draw(1.9f, 2.6f), w = r.Draw(1.15f, 1.4f), d = 0.34f, lean = r.Draw(-0.08f, 0.08f);
            var c = new Clay();
            c.Slab(0, h * 0.36f, 0, w * 0.48f, h * 0.55f, d * 0.5f, 0.13f, 0, taper: 0.06f);
            c.Ball(0, h * 0.62f, 0, w * 0.47f, h * 0.40f, d * 0.52f, 0.25f);
            c.Weather = p => Smooth((0.10f - p.Z) / 0.12f) * 0.16f * (Grain(p * 1.9f, salt) - 0.4f) + 0.10f * (Grain(p * new Vector3(1.7f, 1.7f, 0), salt + 1) - 0.42f) * Smooth((MathF.Max(MathF.Abs(p.X) / w * 2, p.Y / h) - 0.62f) / 0.3f);
            // The face was split flat before the carver began.
            float face = d * 0.42f;
            c.Break = p => Math.Max(p.Z - face, kind == 4 ? 0.5f * p.X + p.Y - h * 0.92f : -9);
            using var place = r.Within(Matrix4x4.CreateRotationX(-0.03f) * Matrix4x4.CreateRotationZ(lean));
            c.Draw(r, KitMaterial.Plaster, stone, new(-w * 0.75f, -0.35f, -d), new(w * 0.75f, h * 1.15f, d), r.Pick(0.06f, 0.11f, 0.3f), r.Pick(560, 200, 60), null, 38);
            if (r.Far) return;

            // A serpent runs round the edge of the stone and bites its tail; the runes stand in its body, and
            // the red that was once in the cuts still shows in some.
            uint cut = Mix(Times(stone, 0.52f), Rgb(0.62f, 0.26f, 0.18f), kind is 0 or 3 ? 0.85f : 0.25f);
            Vector2 Body(float t)
            {
                float a = MathF.PI * (1.25f + 1.5f * t), grow = 0.80f;
                return new(MathF.Sin(-a + MathF.PI) * w * 0.40f * grow * 1.12f, h * 0.53f - MathF.Cos(-a + MathF.PI) * h * 0.36f);
            }
            void Line(IReadOnlyList<Vector2> line, float wide)
            {
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    Vector2 a = line[i], b = line[i + 1], way = b - a;
                    if (way.LengthSquared() < 1e-6f) continue;
                    Vector2 e = Vector2.Normalize(new Vector2(-way.Y, way.X)) * wide / 2;
                    float z = face + 0.013f + 0.001f * (i % 2);
                    // Where the edge has broken away the picture has gone with it.
                    bool there = true;
                    Vector2 rim = Vector2.Normalize(e) * r.Pick(0.08f, 0.09f, 0), above = new(0, r.Pick(0.14f, 0.22f, 0));
                    foreach (Vector2 p in (ReadOnlySpan<Vector2>)[a - rim, a + rim, b - rim, b + rim, a + above, b + above]) there &= c.Solid(new(p, face - 0.07f));
                    if (!there) continue;
                    r.Poly(KitMaterial.Plaster, cut, [new(a - e, z), new(b - e, z), new(b + e, z), new(a + e, z)]);
                }
            }
            int steps = r.Pick(26, 9, 1);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                var edge = new List<Vector2>();
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Body(i / (float)steps), q = Body(i / (float)steps + 0.01f), n = Vector2.Normalize(new Vector2(-(q - p).Y, (q - p).X));
                    edge.Add(p + n * s * 0.085f);
                }
                Line(edge, 0.022f);
            }
            if (!r.Near) return;
            for (int i = 1; i < 25; i++)
            {
                float t = i / 25f;
                Vector2 p = Body(t), q = Body(t + 0.01f), along = Vector2.Normalize(q - p), n = new(-along.Y, along.X);
                Vector2 A(float u, float v) => p + along * u * 0.05f + n * v * 0.062f;
                Line([A(0, -1), A(0, 1)], 0.017f);
                // Strokes leaning off the staff, as they are easiest to cut across the grain.
                int rune = (int)(Roll(salt, i, 1) * 6);
                if (rune is 0 or 2) Line([A(0.1f, 0.9f), A(0.8f, 0.3f)], 0.015f);
                if (rune is 0 or 1) Line([A(0.1f, 0.3f), A(0.8f, -0.3f)], 0.015f);
                if (rune is 3 or 4) Line([A(-0.7f, 0.35f), A(0.7f, -0.35f)], 0.015f);
                if (rune is 4 or 5) Line([A(0.1f, 0.95f), A(-0.7f, 0.35f)], 0.015f);
            }
            // Its head and, in the middle, the cross of the son who had it raised.
            Vector2 head = Body(1), before = Body(0.985f), fwd = Vector2.Normalize(head - before), up = new(-fwd.Y, fwd.X);
            Line([head + up * 0.10f, head + fwd * 0.10f + up * 0.13f, head + fwd * 0.24f, head + fwd * 0.10f - up * 0.13f, head - up * 0.10f], 0.024f);
            Vector2 m = new(0, h * 0.55f);
            float arm = w * 0.15f;
            Line([m - new Vector2(0, arm * 1.9f), m + new Vector2(0, arm * 1.2f)], 0.05f);
            Line([m - new Vector2(arm, 0), m - new Vector2(0.027f, 0)], 0.05f);
            Line([m + new Vector2(0.027f, 0), m + new Vector2(arm, 0)], 0.05f);
            var loop = new List<Vector2>();
            for (int i = 0; i <= 12; i++) loop.Add(m + new Vector2(MathF.Sin(MathF.Tau * i / 12), MathF.Cos(MathF.Tau * i / 12)) * arm * 0.68f);
            Line(loop, 0.02f);
            Turfs(r, 5, salt, (a, b) => new((a - 0.5f) * 1.6f, 0.30f + 0.12f * b), 0.32f);
        }
    }
}
