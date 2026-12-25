#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    /// <summary>What has grown over the ruins: ivy, grass on the wall tops, ferns in the joints, the roots of a strangler fig.</summary>
    private static partial class Ruins
    {
        private static uint Leaf(int salt) => Times(Mix(Rgb(0.34f, 0.50f, 0.20f), Rgb(0.46f, 0.56f, 0.24f), Roll(salt, 61)), 0.86f + 0.2f * Roll(salt, 62));

        /// <summary>
        /// Ivy over the face of a wall: a skin that swells in the middle and runs out into the stone at its
        /// edges, with single leaves standing off it from close by.
        /// </summary>
        /// <param name="side">1 for the front of the wall, -1 for its back.</param>
        private static void Creeper(Relic r, Fabric f, int side, float x0, float x1, float high, int salt, int leaves = 90)
        {
            if (r.Far) return;
            // The corner of a wall is not quite where it should be, so ivy keeps clear of it.
            if (!f.Closed) (x0, x1) = (Math.Max(x0, f.X[0] + 0.12f), Math.Min(x1, f.X[^1] - 0.12f));
            float s = r.Pick(0.42f, 1.0f, 1);
            int nx = Math.Max(2, (int)MathF.Ceiling((x1 - x0) / s)), ny = Math.Max(2, (int)MathF.Ceiling(high / s));
            var cover = new float[nx + 1, ny + 1];
            var face = new float[nx + 1, ny + 1];
            float X(int i) => Between(x0, x1, i / (float)nx);
            float Y(int j) => high * j / ny;
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    float x = X(i), y = Y(j), t = y / high, mid = (x0 + x1) / 2 + (Wave(y * 0.35f, salt) - 0.5f) * (x1 - x0) * 0.35f;
                    face[i, j] = f.Touch(x, Math.Max(y, 0.03f), side);
                    cover[i, j] = 1.15f - MathF.Abs(x - mid) / ((x1 - x0) * 0.5f * (1 - 0.5f * t)) - Math.Max(0, t - 0.6f) * 2.2f
                        + (Grain(new(x * 0.8f, y * 0.8f, 3), salt) - 0.5f) * 1.3f;
                }
            // A cell holds where there is wall behind all of it.
            var held = new bool[nx, ny];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    bool all = !float.IsNaN(face[i, j]);
                    for (int a = 0; a <= 4 && all; a++)
                        for (int b = 0; b <= 4 && all; b++) all = MathF.Abs(f.Touch(Between(X(i), X(i + 1), a / 4f), Math.Max(0.03f, Between(Y(j), Y(j + 1), b / 4f)), side) - face[i, j]) < 0.05f;
                    held[i, j] = all;
                }
            var p = new Vector3[nx + 1, ny + 1];
            var thick = new float[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    // Beside the edge of the wall it has to lie down on the stone again.
                    bool edge = i == 0 || i == nx || j == ny || float.IsNaN(face[i, j]);
                    float at = face[i, j];
                    for (int di = -1; di <= 0 && !edge; di++)
                        for (int dj = -1; dj <= 0 && !edge; dj++) edge = !held[i + di, Math.Max(0, j + dj)];
                    float c = edge ? -1 : cover[i, j];
                    thick[i, j] = c <= 0 ? (r.Near ? -0.05f : -0.2f) : 0.05f + 0.2f * Math.Min(1, c * 1.4f) + 0.12f * Roll(i, j, salt);
                    float z = (float.IsNaN(at) ? side * 0.1f : at) + side * thick[i, j];
                    p[i, j] = f.Place(new(X(side > 0 ? i : nx - i), Y(j), z));
                }
            if (side < 0)
            {
                // Seen from behind, right is left.
                for (int i = 0; i <= nx; i++)
                    for (int j = 0; j <= ny; j++)
                    {
                        int m = nx - i;
                        float z = (float.IsNaN(face[m, j]) ? -0.1f : face[m, j]) - thick[m, j];
                        p[i, j] = f.Place(new(X(m), Y(j), z));
                    }
            }
            int Source(int i) => side > 0 ? i : nx - i;
            bool Shown(int i, int j)
            {
                int a = Source(i), b = Source(i + 1);
                if (!held[Math.Min(a, b), j]) return false;
                return thick[a, j] > 0 || thick[b, j] > 0 || thick[a, j + 1] > 0 || thick[b, j + 1] > 0;
            }
            uint green = Leaf(salt);
            r.Shell(KitMaterial.Thatch, Times(green, 0.8f), p, false, Shown);
            if (!r.Near) return;
            Vector3 middle = new((x0 + x1) / 2, 1, 0), from = Vector3.Normalize(f.Place(middle + side * Vector3.UnitZ) - f.Place(middle));
            for (int n = 0, tries = 0; n < leaves && tries < leaves * 5; tries++)
            {
                int i = (int)(Roll(salt, tries, 63) * nx), j = (int)(Roll(salt, tries, 64) * ny), s0 = Source(i), s1 = Source(i + 1);
                // Not at the very rim, nor where the ivy turns back to the wall: there one would see into its hollow side.
                if (!Shown(i, j) || Math.Min(Math.Min(thick[s0, j], thick[s1, j]), Math.Min(thick[s0, j + 1], thick[s1, j + 1])) < 0) continue;
                float u = Roll(salt, tries, 65), v = Roll(salt, tries, 66), size = Between(0.14f, 0.27f, Roll(salt, tries, 67));
                Vector3 at = Vector3.Lerp(Vector3.Lerp(p[i, j], p[i + 1, j], u), Vector3.Lerp(p[i, j + 1], p[i + 1, j + 1], u), v);
                Vector3 out_ = Vector3.Cross(p[i + 1, j + 1] - p[i, j], p[i, j + 1] - p[i + 1, j]);
                if (out_.LengthSquared() < 1e-8f || at.Y < 0.15f) continue;
                out_ = Vector3.Normalize(out_);
                if (Vector3.Dot(out_, from) < 0.88f) continue;
                Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, out_) + new Vector3(1e-4f, 0, 0)), up = Vector3.Cross(out_, right);
                float tilt = (Roll(salt, tries, 68) - 0.5f) * 1.6f;
                (right, up) = (right * MathF.Cos(tilt) + up * MathF.Sin(tilt), up * MathF.Cos(tilt) - right * MathF.Sin(tilt));
                at -= out_ * size * 0.35f;
                Vector3 top = at + up * size * 0.7f, foot = at - up * size, l = at - right * size * 0.75f, e = at + right * size * 0.75f, peak = at + out_ * size * 0.72f - up * size * 0.15f;
                uint tint = Times(green, 0.85f + 0.45f * Roll(salt, tries, 69));
                r.Poly(KitMaterial.Thatch, tint, [foot, e, peak]);
                r.Poly(KitMaterial.Thatch, tint, [e, top, peak]);
                r.Poly(KitMaterial.Thatch, tint, [top, l, peak]);
                r.Poly(KitMaterial.Thatch, tint, [l, foot, peak]);
                n++;
            }
        }

        /// <summary>A blade seen from both sides, bent once.</summary>
        private static void Blade(Relic r, uint tint, Vector3 at, Vector3 mid, Vector3 tip, float wide)
        {
            Vector3 side = Vector3.Cross(tip - at, Vector3.UnitY);
            side = side.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(side);
            Vector3 c = mid + side * wide / 2, d = mid - side * wide / 2;
            r.Poly(KitMaterial.Straw, tint, [at, c, d]);
            r.Poly(KitMaterial.Straw, tint, [d, c, at]);
            r.Poly(KitMaterial.Straw, Times(tint, 1.12f), [d, c, tip]);
            r.Poly(KitMaterial.Straw, Times(tint, 1.12f), [tip, c, d]);
        }

        /// <summary>A tuft of grass, or with broad blades that bend far over a fern.</summary>
        private static void Tuft(Relic r, Vector3 at, float high, int blades, float wide, float bend, uint tint, int salt)
        {
            if (!r.Near) return;
            for (int i = 0; i < blades; i++)
            {
                float a = MathF.Tau * (i + Roll(salt, i, 71)) / blades, h = high * Between(0.6f, 1.1f, Roll(salt, i, 72)), lean = bend * Between(0.5f, 1.1f, Roll(salt, i, 73));
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                Vector3 mid = at + way * h * lean * 0.45f + Vector3.UnitY * h * (0.75f - 0.15f * lean), tip = at + way * h * lean + Vector3.UnitY * h * (1 - 0.55f * lean);
                Blade(r, Times(tint, 0.82f + 0.35f * Roll(salt, i, 74)), at - Vector3.UnitY * 0.04f + way * 0.03f, mid, tip, wide);
            }
        }

        /// <summary>Grass and small ferns along the broken top of a wall.</summary>
        private static void Crest(Relic r, Fabric f, int count, int salt, float high = 0.45f, bool fern = false)
        {
            if (!r.Near) return;
            for (int n = 0; n < count; n++)
            {
                int i = (int)(Roll(salt, n, 75) * f.Across), k = (int)(Roll(salt, n, 76) * f.Deep);
                float top = f.Top(i, k);
                if (top < 0.5f) continue;
                Vector3 at = f.Place(new(Between(f.X[i], f.X[i + 1], 0.3f + 0.4f * Roll(salt, n, 77)), top, Between(f.Z[k], f.Z[k + 1], 0.5f)));
                uint tint = Times(Mix(Rgb(0.44f, 0.58f, 0.24f), Rgb(0.64f, 0.68f, 0.34f), fern ? 0 : Roll(salt, n, 78)), 0.95f);
                if (fern) Tuft(r, at, high * 1.5f, 7, 0.13f, 1.0f, tint, salt * 37 + n);
                else Tuft(r, at, high, 5, 0.05f, 0.5f, tint, salt * 37 + n);
            }
        }

        /// <summary>
        /// The roots of a fig that sprouted on top of a wall and let itself down over it. They hold what is
        /// left of the wall together and will bring it down in the end.
        /// </summary>
        /// <param name="at">Where on the wall it sits, by its x.</param>
        private static void FigRoots(Relic r, Fabric f, float at, float reach, int count, float bole, int salt)
        {
            if (r.Far) return;
            uint bark = Times(Rgb(1.0f, 0.98f, 0.90f), 0.95f + 0.1f * Roll(salt, 81));
            int column = Math.Clamp(f.Column(at), 0, f.Across - 1);
            float top = 0, crown = 0;
            for (int k = 0; k < f.Deep; k++) top = Math.Max(top, f.Top(column, k));
            if (top < 1) return;
            float middle = (f.Z[0] + f.Z[^1]) / 2;
            for (int side = 1; side >= -1; side -= 2)
            {
                int here = side > 0 ? count : count / 2;
                if (r.Middle) here = (here * 2 + 2) / 3;
                for (int n = 0; n < here; n++)
                {
                    float goal = at + (n + 0.5f - here / 2f) / here * 2 * reach + (Roll(salt, n, 82 + side) - 0.5f) * 0.6f, thick = bole * Between(0.22f, 0.5f, Roll(salt, n, 84 + side));
                    var path = new List<Vector3> { f.Place(new(at + (goal - at) * 0.08f, top + 0.35f * bole, middle)) };
                    float z = side > 0 ? f.Z[^1] : f.Z[0], step = r.Pick(0.75f, 2.1f, 1);
                    int steps = Math.Max(3, (int)(top / step));
                    for (int j = 0; j <= steps; j++)
                    {
                        float t = j / (float)steps, y = top * (1 - t);
                        float x = Between(at, goal, 1 - (1 - t) * (1 - t)) + (Wave(y * 0.8f, salt * 7 + n * 3 + side) - 0.5f) * 0.9f * MathF.Min(1, t * 4);
                        float touch = f.Touch(x, Math.Max(0.05f, y - 0.1f), side);
                        if (!float.IsNaN(touch)) z = touch;
                        path.Add(f.Place(new(x, y, z + side * thick * 0.55f)));
                    }
                    // On the ground it runs on outwards and goes under.
                    Vector3 last = path[^1];
                    float out_ = Between(0.5f, 1.3f, Roll(salt, n, 86 + side));
                    path.Add(last + new Vector3((goal - at) * 0.12f, 0.02f, side * out_ * 0.6f));
                    path.Add(last + new Vector3((goal - at) * 0.22f, -thick * 0.9f, side * out_));
                    r.Vine(KitMaterial.Timber, Times(bark, 0.85f + 0.25f * Roll(salt, n, 88)), path, t => thick * (1 - 0.55f * t), r.Pick(5, 3, 3), 0.17f * n + 0.08f * side);
                    crown = Math.Max(crown, thick);
                }
            }
            // The bole, long dead and snapped off.
            Vector3 foot = f.Place(new(at, top - 0.3f, middle));
            float tall = bole * Between(3.2f, 5.5f, Roll(salt, 89));
            Vector3 lean = new((Roll(salt, 90) - 0.5f) * 0.8f, 1, (Roll(salt, 91) - 0.5f) * 0.6f);
            r.Vine(KitMaterial.Timber, bark, [foot, foot + lean * tall * 0.3f, foot + lean * tall * 0.65f + new Vector3(0.12f, 0, 0), foot + lean * tall], t => bole * (t < 0.2f ? 1.15f : 0.8f - 0.25f * t), r.Pick(8, 5, 3));
            if (!r.Near) return;
            for (int b = 0; b < 3; b++)
            {
                float a = MathF.Tau * (b + Roll(salt, b, 92)) / 3;
                Vector3 way = new(MathF.Sin(a), 0.7f + Roll(salt, b, 93), MathF.Cos(a)), from = foot + lean * tall * (0.6f + 0.12f * b), end = from + way * tall * 0.42f;
                r.Vine(KitMaterial.Timber, bark, [from, Vector3.Lerp(from, end, 0.55f) + new Vector3(0, -0.12f, 0), end], t => bole * 0.32f * (1 - 0.7f * t), 5);
                Tuft(r, end, 0.7f, 7, 0.16f, 0.9f, Leaf(salt + b), salt * 5 + b);
                Tuft(r, Vector3.Lerp(from, end, 0.6f), 0.55f, 5, 0.14f, 1, Leaf(salt + b + 9), salt * 5 + b + 40);
            }
        }
    }
}
