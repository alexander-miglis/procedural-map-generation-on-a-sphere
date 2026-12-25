#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

public static partial class Architecture
{
    private static partial class Ruins
    {
        // ---- Broken walls -----------------------------------------------------------------------------

        /// <summary>
        /// One piece of an upright strip of masonry, from its foot to its top. Both may slope from the left
        /// edge of the strip (A) to the right one (B), which is how an arch is cut into a wall of strips.
        /// </summary>
        private readonly record struct Stretch(float A0, float B0, float A1, float B1, KitMaterial Material, uint Tint);

        private enum Crown { Flat, Round, Pointed, Corbel }

        /// <summary>A hole through a wall. X is its middle, Y its sill.</summary>
        /// <param name="Splay">How much farther its sides stand apart at the back.</param>
        private readonly record struct Hole(float X, float Y, float W, float H, Crown Crown = Crown.Pointed, float Splay = 0)
        {
            /// <summary>From here back it is closed; 0 for a hole that goes through.</summary>
            public float Blind { get; init; }
            public float Top => Y + H;
            public float Spring => Top - Crown switch { Crown.Round => W / 2, Crown.Pointed => Math.Min(H, W * 0.8f), Crown.Corbel => Math.Min(H * 0.6f, W * 0.9f), _ => 0 };

            /// <summary>Its upper edge at a distance from its middle.</summary>
            public float Head(float dx, float wider = 0)
            {
                float half = W / 2 + wider, t = Math.Min(1, MathF.Abs(dx) / half), rise = Top - Spring;
                switch (Crown)
                {
                    case Crown.Round: return Spring + rise * MathF.Sqrt(Math.Max(0, 1 - t * t));
                    case Crown.Corbel: return Spring + rise * Math.Min(1, (1 - t) * 1.15f);
                    case Crown.Pointed:
                        float hw = W / 2, radius = (rise * rise + hw * hw) / (2 * hw), x = t * hw + radius - hw;
                        return Spring + MathF.Sqrt(Math.Max(0, radius * radius - x * x));
                    default: return Top;
                }
            }
        }

        /// <summary>
        /// Masonry as a grid of upright strips, each of which may be as high as it likes and have gaps in it.
        /// Only faces with air before them are drawn, so whatever is broken out of it leaves a closed body
        /// whose edges run in steps along the courses, as they do when a wall loses its stones.
        /// </summary>
        private sealed class Fabric(float[] x, float[] z)
        {
            public readonly float[] X = x, Z = z;
            private readonly List<Stretch>?[,] _cells = new List<Stretch>?[x.Length - 1, z.Length - 1];
            /// <summary>Filled, but so far inside that nothing of it is drawn.</summary>
            private readonly float[,] _hidden = new float[x.Length - 1, z.Length - 1];
            /// <summary>The strips run round and meet again.</summary>
            public bool Closed;
            /// <summary>Bent round an axis, so that no face may run on over an edge between two strips.</summary>
            public bool Round;
            /// <summary>Moves every corner: a batter, a circle.</summary>
            public Func<Vector3, Vector3>? Bend;
            /// <summary>How far corners are off true, metres. At 0 like faces are joined, which only a bend that keeps lines straight allows.</summary>
            public float Wear;
            /// <summary>Of the texture.</summary>
            public float Scale = 1;
            /// <summary>Pieces in half an arch: what lines an opening has to turn where the opening turns.</summary>
            public int Arch = 4;
            /// <summary>What has taken root on top of what stands higher than a man, and how much of it.</summary>
            public float Turf;
            public uint TurfTint = Rgb(0.52f, 0.62f, 0.26f);
            /// <summary>What the back is faced with, where it has no layer of its own.</summary>
            public (KitMaterial Material, uint Tint)? Lining;
            public int Salt { get => _salt; init => (_salt, _lift) = (value, (value % 29 + 29) % 29 * 0.0017f); }
            private readonly int _salt;
            private readonly float _lift;

            public int Across => X.Length - 1;
            public int Deep => Z.Length - 1;

            public void Stand(int i, int k, float foot, float top, KitMaterial material, uint tint) => Stand(i, k, new Stretch(foot, foot, top, top, material, tint));

            public void Stand(int i, int k, Stretch s)
            {
                if (Math.Max(s.A1 - s.A0, s.B1 - s.B0) < 0.01f) return;
                (_cells[i, k] ??= new()).Add(s);
            }

            public void Hide(int i, int k, float top) => _hidden[i, k] = top;

            /// <summary>Breaks a gap into a strip.</summary>
            public void Take(int i, int k, float a0, float b0, float a1, float b1)
            {
                if (_cells[i, k] is not { } old) return;
                var left = new List<Stretch>();
                foreach (Stretch s in old)
                {
                    // An arch that runs out through the top or the foot of a piece within one strip would leave a
                    // wedge that no neighbour fits: the stone comes out as a whole.
                    float a = a1, b = b1;
                    if (a > s.A1 + 0.004f != b > s.B1 + 0.004f) (a, b) = (s.A1, s.B1);
                    else if (a < s.A0 - 0.004f != b < s.B0 - 0.004f) a = b = Math.Max(a, b);
                    Minus(s, a0, b0, a, b, left);
                }
                _cells[i, k] = left;
            }

            private static void Minus(Stretch s, float a0, float b0, float a1, float b1, List<Stretch> into)
            {
                if (a0 >= s.A1 && b0 >= s.B1 || a1 <= s.A0 && b1 <= s.B0) { into.Add(s); return; }
                var low = s with { A1 = Math.Clamp(a0, s.A0, s.A1), B1 = Math.Clamp(b0, s.B0, s.B1) };
                var high = s with { A0 = Math.Clamp(a1, s.A0, s.A1), B0 = Math.Clamp(b1, s.B0, s.B1) };
                if (low.A1 - low.A0 > 0.004f || low.B1 - low.B0 > 0.004f) into.Add(low);
                if (high.A1 - high.A0 > 0.004f || high.B1 - high.B0 > 0.004f) into.Add(high);
            }

            /// <summary>Cuts an opening through the layers from one to another. The strips have to be divided at its edges.</summary>
            public void Pierce(Hole h, int from = 0, int to = int.MaxValue)
            {
                for (int k = from; k <= Math.Min(to, Deep - 1); k++)
                {
                    // The hole widens towards the inside, which is the first layer.
                    float wider = Deep < 2 ? 0 : h.Splay * (1 - k / (Deep - 1f));
                    float left = h.X - h.W / 2 - wider, right = h.X + h.W / 2 + wider;
                    for (int i = 0; i < Across; i++)
                        if (X[i] > left - 0.02f && X[i + 1] < right + 0.02f)
                            Take(i, k, h.Y, h.Y, h.Head(X[i] - h.X, wider), h.Head(X[i + 1] - h.X, wider));
                }
            }

            public float Top(int i, int k)
            {
                float top = _hidden[i, k];
                if (_cells[i, k] is { } c) foreach (Stretch s in c) top = Math.Max(top, Math.Min(s.A1, s.B1));
                return top;
            }

            public int Column(float x)
            {
                int i = Array.BinarySearch(X, x);
                return i < 0 ? ~i - 1 : i;
            }

            /// <summary>How high it stands at a place, before it is bent.</summary>
            public float Over(float x, float z)
            {
                int k = Array.BinarySearch(Z, z);
                return Top(Math.Clamp(Column(x), 0, Across - 1), Math.Clamp(k < 0 ? ~k - 1 : k, 0, Deep - 1));
            }

            private bool Filled(int i, int k, float x, float y)
            {
                if (i < 0 || i >= Across || k < 0 || k >= Deep) return false;
                if (y < _hidden[i, k]) return true;
                float t = (x - X[i]) / (X[i + 1] - X[i]);
                if (_cells[i, k] is { } c) foreach (Stretch s in c) if (y > Between(s.A0, s.B0, t) && y < Between(s.A1, s.B1, t)) return true;
                return false;
            }

            /// <summary>Where a hand coming from the front (side 1) or the back (-1) first touches it, or NaN.</summary>
            public float Touch(float x, float y, int side)
            {
                int i = Column(x);
                if (side > 0) { for (int k = Deep - 1; k >= 0; k--) if (Filled(i, k, x, y)) return Z[k + 1]; }
                else for (int k = 0; k < Deep; k++) if (Filled(i, k, x, y)) return Z[k];
                return float.NaN;
            }

            public Vector3 Place(Vector3 p) => Bend?.Invoke(p) ?? p;

            private Vector3 Corner(int i, float y, int k)
            {
                float px = X[i], pz = Z[k];
                if (Wear > 0)
                {
                    int turn = Closed && i == Across ? 0 : i;
                    px += (Roll(turn, k, Salt * 8 + 1) - 0.5f) * Wear;
                    pz += (Roll(turn, k, Salt * 8 + 2) - 0.5f) * Wear;
                    if (y > 0.05f) y += (Roll(turn * 977 + k, (int)MathF.Round(y * 20), Salt * 8 + 3) - 0.5f) * Wear * 0.9f;
                }
                // Two walls that run into each other must not end at the very same height.
                if (y > 0.05f) y += _lift;
                return Place(new Vector3(px, y, pz));
            }

            private readonly record struct Piece(float A0, float B0, float A1, float B1, KitMaterial Material, uint Tint)
            {
                public bool Level => A0 == B0 && A1 == B1;
            }

            /// <summary>The parts of one strip's side that its neighbour does not cover.</summary>
            private void Bare(int i, int k, int side, int nk, List<Piece> into)
            {
                into.Clear();
                bool along = side == 0;
                int ni = i + side;
                if (_cells[i, k] is not { } mine) return;
                if (Closed) ni = (ni + Across) % Across;
                bool there = ni >= 0 && ni < Across && nk >= 0 && nk < Deep;
                var parts = new List<Stretch>(4);
                var next = new List<Stretch>(4);
                foreach (Stretch s in mine)
                {
                    // Between neighbours along the wall only the shared edge counts.
                    Stretch face = along ? s : side > 0 ? s with { A0 = s.B0, A1 = s.B1 } : s with { B0 = s.A0, B1 = s.A1 };
                    parts.Clear();
                    parts.Add(face);
                    if (there)
                    {
                        void Cover(float a0, float b0, float a1, float b1)
                        {
                            next.Clear();
                            foreach (Stretch p in parts) Minus(p, a0, b0, a1, b1, next);
                            (parts, next) = (next, parts);
                        }
                        if (_hidden[ni, nk] > 0) Cover(0, 0, _hidden[ni, nk], _hidden[ni, nk]);
                        if (_cells[ni, nk] is { } other)
                            foreach (Stretch o in other)
                            {
                                if (along) Cover(o.A0, o.B0, o.A1, o.B1);
                                else if (side > 0) Cover(o.A0, o.A0, o.A1, o.A1);
                                else Cover(o.B0, o.B0, o.B1, o.B1);
                            }
                    }
                    foreach (Stretch p in parts) into.Add(new Piece(p.A0, p.B0, p.A1, p.B1, p.Material, p.Tint));
                }
            }

            public void Draw(Relic r)
            {
                bool deep = Wear == 0, along = deep && !Round;
                var bare = new List<Piece>();
                var open = new List<(Piece P, int From, int To)>();
                void Flush(Action<Piece, int, int> draw)
                {
                    foreach (var (p, from, to) in open) draw(p, from, to);
                    open.Clear();
                }
                void Extend(int at, Action<Piece, int, int> draw, bool join)
                {
                    // Faces that go on as they were are drawn as one.
                    for (int o = open.Count - 1; o >= 0; o--)
                        if (open[o].To < at) { draw(open[o].P, open[o].From, open[o].To); open.RemoveAt(o); }
                    foreach (Piece p in bare)
                    {
                        int same = join && p.Level ? open.FindIndex(o => o.To == at && o.P == p) : -1;
                        if (same >= 0) open[same] = open[same] with { To = at + 1 };
                        else open.Add((p, at, at + 1));
                    }
                }

                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    for (int k = 0; k < Deep; k++)
                    {
                        int plane = side > 0 ? k + 1 : k;
                        void Front(Piece p, int from, int to)
                        {
                            int a = side > 0 ? from : to, b = side > 0 ? to : from;
                            float a0 = side > 0 ? p.A0 : p.B0, b0 = side > 0 ? p.B0 : p.A0, a1 = side > 0 ? p.A1 : p.B1, b1 = side > 0 ? p.B1 : p.A1;
                            Vector2 T(int i, float y) => new Vector2(side * X[i], y) * Scale + new Vector2(0, 0.26f);
                            var (material, tint) = plane == 0 && Lining is { } l ? l : (p.Material, p.Tint);
                            r.Face(material, tint, [Corner(a, a0, plane), Corner(b, b0, plane), Corner(b, b1, plane), Corner(a, a1, plane)],
                                   [T(a, a0), T(b, b0), T(b, b1), T(a, a1)]);
                        }
                        for (int i = 0; i < Across; i++) { Bare(i, k, 0, k + side, bare); Extend(i, Front, along); }
                        Flush(Front);
                    }

                foreach (int side in (ReadOnlySpan<int>)[1, -1])
                    for (int i = 0; i < Across; i++)
                    {
                        int plane = side > 0 ? i + 1 : i;
                        void End(Piece p, int from, int to)
                        {
                            int a = side > 0 ? to : from, b = side > 0 ? from : to;
                            Vector2 T(int k, float y) => new Vector2(-side * Z[k], y) * Scale + new Vector2(0, 0.26f);
                            r.Face(p.Material, p.Tint, [Corner(plane, p.A0, a), Corner(plane, p.A0, b), Corner(plane, p.A1, b), Corner(plane, p.A1, a)],
                                   [T(a, p.A0), T(b, p.A0), T(b, p.A1), T(a, p.A1)]);
                        }
                        for (int k = 0; k < Deep; k++) { Bare(i, k, side, k, bare); Extend(k, End, deep); }
                        Flush(End);
                    }

                for (int k = 0; k < Deep; k++)
                    foreach (bool up in (ReadOnlySpan<bool>)[true, false])
                    {
                        void Level(Piece p, int from, int to)
                        {
                            float ya = up ? p.A1 : p.A0, yb = up ? p.B1 : p.B0;
                            int near = up ? k + 1 : k, back = up ? k : k + 1;
                            // Over an arch the texture follows the slope.
                            float run = MathF.Sqrt((X[to] - X[from]) * (X[to] - X[from]) + (yb - ya) * (yb - ya));
                            Vector2 T(int i, int j) => new Vector2(i == from ? X[from] : X[from] + run, up ? -Z[j] : Z[j]) * Scale;
                            r.Face(p.Material, p.Tint, [Corner(from, ya, near), Corner(to, yb, near), Corner(to, yb, back), Corner(from, ya, back)],
                                   [T(from, near), T(to, near), T(to, back), T(from, back)]);
                        }
                        for (int i = 0; i < Across; i++)
                        {
                            bare.Clear();
                            if (_cells[i, k] is { } mine)
                                foreach (Stretch s in mine)
                                {
                                    float a = up ? s.A1 : s.A0, b = up ? s.B1 : s.B0;
                                    if (!up && Math.Max(a, b) < 0.01f || a < _hidden[i, k]) continue;
                                    bool covered = false;
                                    foreach (Stretch o in mine)
                                        covered |= up ? MathF.Abs(o.A0 - a) < 0.003f && MathF.Abs(o.B0 - b) < 0.003f : MathF.Abs(o.A1 - a) < 0.003f && MathF.Abs(o.B1 - b) < 0.003f;
                                    if (covered) continue;
                                    bool green = up && Turf > 0 && a > 1.4f && MathF.Abs(a - b) < X[i + 1] - X[i] && Roll(i / Math.Max(1, Across / 24), k, Salt * 8 + 5) < Turf;
                                    // One height is enough to tell the pieces apart.
                                    bare.Add(new Piece(up ? 0 : a, up ? 0 : b, up ? a : 0, up ? b : 0, green ? KitMaterial.Straw : s.Material, green ? TurfTint : s.Tint));
                                }
                            Extend(i, Level, along);
                        }
                        Flush(Level);
                    }
            }
        }

        /// <summary>What a wall is made of: dressed stone outside, lime and rubble within.</summary>
        private readonly record struct Stonework(uint Skin, uint Core, float Course)
        {
            public KitMaterial Dressed { get; init; } = KitMaterial.Ashlar;
            public KitMaterial Filled { get; init; } = KitMaterial.Rubble;
            public float Thick { get; init; } = 0.28f;
            public float Scale { get; init; } = 1;
            public float Turf { get; init; }
            /// <summary>How much of the facing has come away, 0 to 1.</summary>
            public float Peeled { get; init; }
            /// <summary>Part of something so large that its walls must do with fewer triangles.</summary>
            public bool Great { get; init; }
            /// <summary>How much wider its strips are at the middle distance; 0 for as is usual.</summary>
            public float Coarse { get; init; }
        }

        private static int Parts(Hole h, int arch) => h.Crown == Crown.Flat ? 0 : h.W < 2 && arch > 2 ? arch - 1 : arch;

        /// <summary>Divides a length into strips, with an edge wherever a hole needs one.</summary>
        private static float[] Strips(float x0, float x1, float step, IEnumerable<Hole> holes, int arch)
        {
            var cuts = new List<float> { x0, x1 };
            // An edge gives way to one that matters more: the points of an arch to the jambs of the next window.
            void Cut(float x, float apart)
            {
                if (x > x0 && x < x1 && cuts.TrueForAll(c => MathF.Abs(c - x) >= apart)) cuts.Add(x);
            }
            foreach (int splay in (ReadOnlySpan<int>)[0, 1])
                foreach (Hole h in holes)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                        if (splay == 0 || h.Splay > 0) Cut(h.X + s * (h.W / 2 + splay * h.Splay), 0.03f);
            foreach (Hole h in holes)
            {
                // Closer together towards the jambs, where an arch turns fastest.
                int parts = Parts(h, arch);
                for (int i = 1; i < 2 * parts; i++) Cut(h.X + h.W / 2 * MathF.Sin((i / (float)parts - 1) * MathF.PI / 2), i == parts ? 0.03f : Math.Min(0.09f, h.W * 0.05f));
            }
            cuts.Sort();
            var all = new List<float> { cuts[0] };
            for (int i = 1; i < cuts.Count; i++)
            {
                int parts = Math.Max(1, (int)MathF.Round((cuts[i] - cuts[i - 1]) / step));
                for (int k = 1; k <= parts; k++) all.Add(k == parts ? cuts[i] : Between(cuts[i - 1], cuts[i], k / (float)parts));
            }
            return all.ToArray();
        }

        /// <summary>
        /// A ruined wall along local x, outside to +z, its middle on z = 0. The facing is a layer of its own
        /// on both sides, so that where it has come away the core shows, and at the broken top the three
        /// part at different courses.
        /// </summary>
        /// <param name="top">How high it still stands, by x. It is cut down to whole courses here.</param>
        /// <param name="foot">Where it begins, for an upper storey.</param>
        private static Fabric Walling(Relic r, float x0, float x1, float thick, Func<float, float> top, Stonework s, IReadOnlyList<Hole> holes, int salt,
                                      float step = 0.62f, float foot = 0)
        {
            step = r.Pick(step, step * (s.Coarse > 0 ? s.Coarse : s.Great ? 3.2f : 2.3f), step * (s.Great ? 9.5f : 3.2f));
            float half = thick / 2, skin = Math.Min(s.Thick, thick * 0.3f);
            bool layers = (r.Near || r.Middle && !s.Great) && thick > 0.5f;
            IEnumerable<Hole> shown = r.Far ? holes.Where(h => h.W > 1.1f) : r.Middle ? holes.Where(h => h.W > 0.5f) : holes;
            Hole[] cut = shown.Select(h => layers ? h : h with { Splay = 0 }).ToArray();
            int arch = r.Pick(s.Great ? 4 : 5, 2, s.Great ? 1 : 2);
            float[] xs = Strips(x0, x1, step, cut, arch);
            // Large walls have a facing only outside, and inside no more than the look of one.
            var f = new Fabric(xs, !layers ? [-half, half] : s.Great ? [-half, half - skin, half] : [-half, -half + skin, half - skin, half])
            {
                Arch = arch, Lining = layers && s.Great ? (s.Dressed, s.Skin) : null,
                Wear = r.Near && !s.Great ? 0.05f : 0, Scale = s.Scale, Turf = r.Far ? 0 : s.Turf, Salt = salt
            };
            // Where the facing has come away: round patches, their edges in courses.
            var patches = new List<(Vector2 At, float Size, int Layer)>();
            if (layers && s.Peeled > 0)
            {
                float high = 0;
                foreach (float x in xs) high = Math.Max(high, top(x));
                int count = (int)((x1 - x0) * high / 26 * s.Peeled + Roll(salt, 5, 5));
                for (int i = 0; i < count; i++)
                    patches.Add((new(Between(x0, x1, Roll(salt, i, 11)), Between(0.4f, high * 0.9f, Roll(salt, i, 12))), Between(0.7f, 2.4f, Roll(salt, i, 13)), s.Great || Roll(salt, i, 14) < 0.62f ? f.Deep - 1 : 0));
            }
            for (int i = 0; i < f.Across; i++)
            {
                // It breaks off in pieces of one size, whatever the windows in it have done to the strips.
                float mid = (xs[i] + xs[i + 1]) / 2, raw = top(Math.Clamp((MathF.Floor(mid / step) + 0.5f) * step, x0 + 0.05f, x1 - 0.05f)), core = Course(raw, s.Course), fall = 0;
                if (r.Far || r.Middle && xs[i + 1] - xs[i] > 1.35f)
                {
                    // Where the strips are too wide for the steps of its edge, larger ones would look like boxes:
                    // there it slopes, but not where it breaks off or a door goes through.
                    float a = top(Math.Max(xs[i], x0 + 0.05f)), b = top(Math.Min(xs[i + 1], x1 - 0.05f));
                    if (MathF.Abs(top(mid) - (a + b) / 2) < 0.4f + 0.3f * MathF.Abs(a - b) && Math.Min(a, b) > foot + 0.3f) (core, fall) = ((a + b) / 2, (b - a) / 2);
                }
                if (core <= foot + 0.01f) continue;
                for (int k = 0; k < f.Deep; k++)
                {
                    bool face = layers && (k == f.Deep - 1 || k == 0 && !s.Great);
                    float high = core;
                    if (face)
                    {
                        // Facing stones hold on above the core in some places and have gone below it in others.
                        float loose = Roll((int)MathF.Floor(mid / 1.3f), k, salt * 8 + 6);
                        high += s.Course * (loose < 0.25f ? 1 : loose < 0.6f ? 0 : loose < 0.85f ? -1 : -3);
                        high = Math.Max(high, foot + s.Course + MathF.Abs(fall));
                    }
                    uint tint = !layers || face ? s.Skin : s.Core;
                    if (r.Near && face) tint = Times(tint, 0.95f + 0.08f * Roll(s.Great ? i / 5 : i, k, salt * 8 + 7));
                    f.Stand(i, k, new Stretch(foot, foot, high - fall, high + fall, !layers || face ? s.Dressed : s.Filled, tint));
                    foreach (var (at, size, layer) in patches)
                    {
                        float dx = MathF.Abs(mid - at.X) / size;
                        if (layer != k || dx >= 1) continue;
                        float reach = size * MathF.Sqrt(1 - dx * dx) * (0.7f + 0.6f * Roll(i, layer, salt * 8 + 9));
                        float a = Course(at.Y - reach, s.Course), b = Course(at.Y + reach, s.Course);
                        if (b > a) f.Take(i, k, Math.Max(a, foot), Math.Max(a, foot), b, b);
                    }
                }
            }
            foreach (Hole h in cut)
            {
                if (h.Blind == 0) f.Pierce(h);
                else if (layers) f.Pierce(h with { Splay = 0 }, f.Deep - 1);
            }
            return f;
        }

        /// <summary>
        /// The dressed stones round an opening, standing a little out of the wall. Those above where the wall
        /// is broken off are gone with it.
        /// </summary>
        private static void Surround(Relic r, Fabric f, Hole h, float z, float wide, float proud, uint tint, int side = 1, KitMaterial material = KitMaterial.Plaster)
        {
            if (!r.Near) return;
            var inner = new List<Vector2> { new(h.X + h.W / 2, h.Y), new(h.X + h.W / 2, h.Spring) };
            int n = Math.Max(1, Parts(h, f.Arch));
            for (int i = 1; i < 2 * n; i++)
            {
                float x = -h.W / 2 * MathF.Sin((i / (float)n - 1) * MathF.PI / 2);
                inner.Add(new(h.X + x, h.Head(x)));
            }
            inner.Add(new(h.X - h.W / 2, h.Spring));
            inner.Add(new(h.X - h.W / 2, h.Y));
            var outer = new Vector2[inner.Count];
            for (int i = 0; i < outer.Length; i++)
            {
                Vector2 a = inner[Math.Max(0, i - 1)], b = inner[Math.Min(inner.Count - 1, i + 1)], way = Vector2.Normalize(b - a);
                outer[i] = inner[i] + new Vector2(way.Y, -way.X) * wide;
                if (i == 0 || i == outer.Length - 1) outer[i].Y = inner[i].Y;
            }
            // Back from the edge as far as the jamb may be off true and a chord may cut into the arch, or its hollow back would show beside it.
            for (int i = 0; i < outer.Length; i++) inner[i] = Vector2.Lerp(inner[i], outer[i], (f.Wear * 0.6f + h.W * 0.01f) / wide);
            Vector3 P(Vector2 p, float d) => f.Place(new(p.X, p.Y, z + side * d));
            bool Held(int i)
            {
                if (i < 0 || i + 1 >= inner.Count) return false;
                if (Vector2.Distance(inner[i], inner[i + 1]) < 0.02f) return false;
                int tries = 2 + (int)(Vector2.Distance(outer[i], outer[i + 1]) / 0.4f);
                for (int t = 0; t <= tries; t++)
                {
                    Vector2 at = Vector2.Lerp(outer[i], outer[i + 1], Between(0.03f, 0.97f, t / (float)tries));
                    foreach (Vector2 q in (ReadOnlySpan<Vector2>)[at, Vector2.Lerp(at, Vector2.Lerp(inner[i], inner[i + 1], t / (float)tries), 0.85f)])
                        if (!(MathF.Abs(f.Touch(q.X, q.Y + 0.02f, side) - z) <= 0.02f)) return false;
                }
                return true;
            }
            for (int i = 0; i + 1 < inner.Count; i++)
            {
                Vector2 a = inner[i], b = inner[i + 1], oa = outer[i], ob = outer[i + 1];
                if (!Held(i)) continue;
                bool first = !Held(i - 1), last = !Held(i + 1);
                // A broken end stops short of the joint, or it would lie in one plane with the broken end of the wall.
                if (first && i > 0) (a, oa) = (Vector2.Lerp(a, b, 0.06f), Vector2.Lerp(oa, ob, 0.06f));
                if (last && i + 2 < inner.Count) (b, ob) = (Vector2.Lerp(b, a, 0.06f), Vector2.Lerp(ob, oa, 0.06f));
                uint own = Times(tint, 0.93f + 0.12f * Roll(i, (int)(h.X * 10), (int)(h.Y * 10) + side));
                void Q(Vector2 p0, float d0, Vector2 p1, float d1, Vector2 p2, float d2, Vector2 p3, float d3)
                {
                    if (side > 0) r.Poly(material, own, [P(p0, d0), P(p1, d1), P(p2, d2), P(p3, d3)]);
                    else r.Poly(material, own, [P(p3, d3), P(p2, d2), P(p1, d1), P(p0, d0)]);
                }
                Q(oa, proud, ob, proud, b, proud, a, proud);
                Q(oa, -0.03f, ob, -0.03f, ob, proud, oa, proud);
                Q(a, proud, b, proud, b, f.Wear > 0 ? -0.03f : 0, a, f.Wear > 0 ? -0.03f : 0);
                if (first) Q(a, -0.03f, oa, -0.03f, oa, proud, a, proud);
                if (last) Q(ob, -0.03f, b, -0.03f, b, proud, ob, proud);
            }
        }

        // ---- Single stones ----------------------------------------------------------------------------

        /// <summary>A convex stone that can be cut by planes: a block, a slab, a shaft, and what is left of them.</summary>
        private sealed class Hewn
        {
            public readonly List<Vector3[]> Faces = new();

            public static Hewn Box(Vector3 a, Vector3 b)
            {
                var h = new Hewn();
                h.Faces.Add([new(a.X, a.Y, b.Z), new(b.X, a.Y, b.Z), new(b.X, b.Y, b.Z), new(a.X, b.Y, b.Z)]);
                h.Faces.Add([new(b.X, a.Y, b.Z), new(b.X, a.Y, a.Z), new(b.X, b.Y, a.Z), new(b.X, b.Y, b.Z)]);
                h.Faces.Add([new(b.X, a.Y, a.Z), new(a.X, a.Y, a.Z), new(a.X, b.Y, a.Z), new(b.X, b.Y, a.Z)]);
                h.Faces.Add([new(a.X, a.Y, a.Z), new(a.X, a.Y, b.Z), new(a.X, b.Y, b.Z), new(a.X, b.Y, a.Z)]);
                h.Faces.Add([new(a.X, b.Y, b.Z), new(b.X, b.Y, b.Z), new(b.X, b.Y, a.Z), new(a.X, b.Y, a.Z)]);
                h.Faces.Add([new(a.X, a.Y, a.Z), new(b.X, a.Y, a.Z), new(b.X, a.Y, b.Z), new(a.X, a.Y, b.Z)]);
                return h;
            }

            /// <summary>Standing on y = 0, its middle on the axis.</summary>
            public static Hewn Block(float w, float h, float d) => Box(new(-w / 2, 0, -d / 2), new(w / 2, h, d / 2));

            /// <summary>A convex outline, counter-clockwise seen from +z, given a thickness about z = 0.</summary>
            public static Hewn Plate(ReadOnlySpan<Vector2> outline, float thick)
            {
                var h = new Hewn();
                int n = outline.Length;
                var front = new Vector3[n];
                var back = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    front[i] = new(outline[i], thick / 2);
                    back[n - 1 - i] = new(outline[i], -thick / 2);
                    Vector2 a = outline[i], b = outline[(i + 1) % n];
                    h.Faces.Add([new(a, thick / 2), new(a, -thick / 2), new(b, -thick / 2), new(b, thick / 2)]);
                }
                h.Faces.Add(front);
                h.Faces.Add(back);
                return h;
            }

            /// <summary>Four sides leaning together from one rectangle to a smaller one.</summary>
            public static Hewn Taper(float w0, float d0, float w1, float d1, float y0, float y1)
            {
                Vector3 P(int sx, int sz, bool up) => new(sx * (up ? w1 : w0) / 2, up ? y1 : y0, sz * (up ? d1 : d0) / 2);
                var h = new Hewn();
                h.Faces.Add([P(-1, 1, false), P(1, 1, false), P(1, 1, true), P(-1, 1, true)]);
                h.Faces.Add([P(1, 1, false), P(1, -1, false), P(1, -1, true), P(1, 1, true)]);
                h.Faces.Add([P(1, -1, false), P(-1, -1, false), P(-1, -1, true), P(1, -1, true)]);
                h.Faces.Add([P(-1, -1, false), P(-1, 1, false), P(-1, 1, true), P(-1, -1, true)]);
                h.Faces.Add([P(-1, 1, true), P(1, 1, true), P(1, -1, true), P(-1, -1, true)]);
                h.Faces.Add([P(-1, -1, false), P(1, -1, false), P(1, 1, false), P(-1, 1, false)]);
                return h;
            }

            /// <summary>Cuts away everything beyond a plane: what is left has dot(p, way) at most at.</summary>
            public Hewn Cut(Vector3 way, float at)
            {
                float size = way.Length();
                way /= size;
                at /= size;
                var kept = new List<Vector3[]>();
                var edge = new List<Vector3>();
                foreach (Vector3[] f in Faces)
                {
                    var now = new List<Vector3>();
                    for (int i = 0; i < f.Length; i++)
                    {
                        Vector3 p = f[i], q = f[(i + 1) % f.Length];
                        float dp = Vector3.Dot(p, way) - at, dq = Vector3.Dot(q, way) - at;
                        if (dp <= 1e-5f) now.Add(p);
                        if (dp > 1e-5f != dq > 1e-5f)
                        {
                            Vector3 c = Vector3.Lerp(p, q, dp / (dp - dq));
                            now.Add(c);
                            if (!edge.Exists(e => Vector3.DistanceSquared(e, c) < 1e-7f)) edge.Add(c);
                        }
                    }
                    if (now.Count > 2) kept.Add(now.ToArray());
                }
                Faces.Clear();
                Faces.AddRange(kept);
                if (edge.Count > 2)
                {
                    Vector3 mid = Vector3.Zero;
                    foreach (Vector3 e in edge) mid += e;
                    mid /= edge.Count;
                    Vector3 u = Vector3.Normalize(edge[0] - mid), v = Vector3.Cross(way, u);
                    Faces.Add(edge.OrderBy(e => MathF.Atan2(Vector3.Dot(e - mid, v), Vector3.Dot(e - mid, u))).ToArray());
                }
                return this;
            }

            private Hewn Each(Func<Vector3, Vector3> to)
            {
                foreach (Vector3[] f in Faces) for (int i = 0; i < f.Length; i++) f[i] = to(f[i]);
                return this;
            }

            public Hewn Moved(float x, float y = 0, float z = 0) => Each(p => p + new Vector3(x, y, z));

            /// <summary>Pushed over sideways, the more the farther to the front.</summary>
            public Hewn Leaning(float slope) => Each(p => p with { X = p.X + slope * p.Z });

            /// <summary>Takes away the faces that look one way, where something else will always hide them.</summary>
            public Hewn Without(Vector3 way)
            {
                Faces.RemoveAll(f => Vector3.Dot(Vector3.Normalize(Vector3.Cross(f[1] - f[0], f[2] - f[0])), way) > 0.99f);
                return this;
            }

            /// <summary>Knocks a few corners off and turns the faces a little out of true.</summary>
            public Hewn Worn(int salt, int chips = 2, float rough = 0.06f)
            {
                Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
                foreach (Vector3[] f in Faces) foreach (Vector3 p in f) (lo, hi) = (Vector3.Min(lo, p), Vector3.Max(hi, p));
                Vector3 half = (hi - lo) / 2, mid = (lo + hi) / 2;
                // A chip is as large as the stone is thin.
                Vector3 bite = Vector3.Clamp(half, new Vector3(0.05f), new Vector3(1.7f * Math.Min(half.X, Math.Min(half.Y, half.Z))));
                for (int i = 0; i < chips; i++)
                {
                    Vector3 to = new(Roll(salt, i, 21) < 0.5f ? -1 : 1, Roll(salt, i, 22) < 0.7f ? 1 : -1, Roll(salt, i, 23) < 0.5f ? -1 : 1);
                    // An edge as often as a corner.
                    if (Roll(salt, i, 24) < 0.5f) { if (Roll(salt, i, 25) < 0.5f) to.X *= 0.12f; else to.Z *= 0.12f; }
                    Vector3 way = to / bite + new Vector3(Roll(salt, i, 26) - 0.5f, Roll(salt, i, 27) - 0.5f, Roll(salt, i, 28) - 0.5f) * 0.8f;
                    float reach = Vector3.Dot(Vector3.Abs(way), half), depth = Vector3.Dot(Vector3.Abs(way), bite) * Between(0.06f, 0.28f, Roll(salt, i, 29));
                    Cut(way, Vector3.Dot(way, mid) + reach - depth);
                }
                Vector3 level = new(Roll(salt, 31) * rough - rough / 2, 1, Roll(salt, 32) * rough - rough / 2);
                if (rough > 0) Cut(level, Vector3.Dot(level, mid with { Y = hi.Y - 2 * half.Y * rough * 0.4f }));
                return this;
            }

            public void Draw(Relic r, KitMaterial material, uint tint, float scale = 1, int salt = 0, Vector3 grain = default)
            {
                var slide = new Vector2(Roll(salt, 41) * 3, Roll(salt, 42) * 3);
                foreach (Vector3[] f in Faces) r.Poly(material, tint, f, grain, slide, scale);
            }

            /// <summary>The same, moved, its texture staying in step with whatever stands beside it.</summary>
            public void Shifted(Relic r, KitMaterial material, uint tint, Vector3 by)
            {
                foreach (Vector3[] f in Faces) r.Poly(material, tint, f.Select(p => p + by).ToArray());
            }
        }

        /// <summary>A fallen or a standing block, its middle foot at a point, leaning and turned.</summary>
        private static void Block(Relic r, KitMaterial material, uint tint, Vector3 at, float w, float h, float d, float turn, float tip, float roll, int salt, int chips = 2)
        {
            if (r.Far && w * h < 1) return;
            using (r.Within(Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateRotationX(tip) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at)))
                Hewn.Block(w, h, d).Worn(salt, r.Near ? chips : r.Middle ? 1 : 0, r.Near ? 0.06f : 0).Draw(r, material, Times(tint, 0.9f + 0.18f * Roll(salt, 43)), 1, salt);
        }

        /// <summary>
        /// Blocks strewn over the ground, the most of them near where they fell from.
        /// </summary>
        /// <param name="where">A point of the plan from two numbers between 0 and 1.</param>
        /// <param name="lie">The height of what they lie on.</param>
        private static void Strew(Relic r, int count, KitMaterial material, uint tint, float size, int salt, Func<float, float, Vector2> where,
                                  Func<float, float, float>? lie = null, float flat = 0.55f)
        {
            count = r.Pick(count, (count + 1) / 3, 0);
            for (int i = 0; i < count; i++)
            {
                Vector2 p = where(Roll(salt, i, 51), Roll(salt, i, 52));
                float s = size * Between(0.55f, 1.25f, MathF.Pow(Roll(salt, i, 53), 1.6f));
                float w = s * Between(0.9f, 1.7f, Roll(salt, i, 54)), h = s * Between(flat, flat + 0.3f, Roll(salt, i, 55)), d = s * Between(0.7f, 1.1f, Roll(salt, i, 56));
                float y = (lie?.Invoke(p.X, p.Y) ?? 0) - h * Between(0.1f, 0.4f, Roll(salt, i, 57));
                float tip = (Roll(salt, i, 58) - 0.5f) * 0.7f, roll = (Roll(salt, i, 59) - 0.5f) * 0.7f;
                Block(r, material, tint, new(p.X, y, p.Y), w, h, d, Roll(salt, i, 60) * MathF.Tau, tip, roll, salt * 131 + i);
            }
        }
    }
}
