using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// The hide of a mammal. A body is a handful of tubes: trunk, neck, head, tail, legs, ears. Each is a neat grid of
/// its own, but where two meet both are drawn out onto one rounded surface between them and take its normal, so that
/// a shoulder runs into a flank without a crease. All of it is made once, standing square; a pose only carries
/// the corners along with the bones (see <see cref="Posed"/>).
/// </summary>
internal static partial class Mammals
{
    /// <summary>What a corner belongs to, for whoever paints it.</summary>
    private enum Kind : byte { Trunk, Neck, Head, Tail, Fore, Hind, Ear, Other }

    /// <summary>
    /// A cross-section of a tube. Looking the way the tube runs, <c>Up</c> is its radius towards the back of the animal
    /// (or the front of a leg), <c>Down</c> the opposite one, <c>Half</c> to either side.
    /// </summary>
    /// <param name="At">Where it sits on its row of bones: 1.5 is half way between the second joint and the third.</param>
    /// <param name="Top">Shape of the upper half: 1 an ellipse, more a ridge, less a box. <c>Low</c>: the lower half.</param>
    private readonly record struct Key(Vector3 C, float Up, float Down, float Half, float At, float Top = 1, float Low = 1);

    private readonly record struct Section(Vector3 C, Vector3 S, Vector3 U, Vector3 T, float Up, float Down, float Half,
                                           float Top, float Low, float At);

    /// <summary>A swelling or a hollow, the same on both sides: where, how far it reaches, and how much of the radius.</summary>
    private readonly record struct Bump(float S, float Phi, float ReachS, float ReachPhi, float Height);

    /// <summary>A corner of the standing animal and the bones that carry it.</summary>
    private struct Corner
    {
        public Vector3 P, N;
        public Vector2 Uv;
        public uint Tint;
        /// <summary>It stands off the hide and is not pressed flat where that folds.</summary>
        public bool Stiff;
        public KitMaterial Skin;
        public byte Bones, Second, Third;
        public float At, SecondAt, ThirdAt, SecondShare, ThirdShare;
    }

    /// <summary>The place on a tube that is being painted.</summary>
    /// <param name="S">0 at the start of the tube, 1 at its end; before and after that on the rounded ends.</param>
    /// <param name="Phi">0 along the back, pi along the belly; for a leg 0 is its front.</param>
    /// <param name="Out">1 on the outside of a leg, -1 on the inside.</param>
    /// <param name="At">Place on the bones: 2 is the knee or hock, 3 the fetlock.</param>
    /// <param name="P">In metres, standing.</param>
    /// <param name="N">Which way the skin faces.</param>
    private readonly record struct Spot(Kind Kind, float S, float Phi, float Out, float At, Vector3 P, Vector3 N);

    private delegate uint Paint(in Spot spot);

    private sealed class Part
    {
        public required Kind Kind;
        public required int Bones;
        public required Key[] Keys;
        /// <summary>Roughly where the left side of a section points.</summary>
        public Vector3 Aside = Vector3.UnitX;
        /// <summary>If given, the sections all stand square to this, however their middles wander.</summary>
        public Vector3? Axis;
        /// <summary>How far the closed end bulges, in radii. Below 0: open, since it ends inside something else.</summary>
        public float Start = -1, End = -1;
        /// <summary>Rolls the sides of a flat tube forward, for an ear.</summary>
        public float Cup;
        /// <summary>Unevenness of a shaggy coat, as a share of the radius.</summary>
        public float Shag;
        public Bump[] Bumps = [];
        /// <summary>Rings that a closed end is rounded with, up close.</summary>
        public int Caps = 2;
        public KitMaterial Skin = KitMaterial.Fur;
        /// <summary>Repeats of the skin for each metre of the animal.</summary>
        public float Hair = 1;
        /// <summary>The colour changes at once here: places along the tube, and angles on either side of it.</summary>
        public float[] Rings = [], Seams = [];
        /// <summary>From here on, a place along the tube, it has another skin.</summary>
        public (float From, KitMaterial Skin)? Then;
        public Paint? Paint;
        public readonly List<(Part With, float Reach)> Joins = [];

        /// <summary>Which way is aside at each section, for a tube that winds in all directions.</summary>
        public Vector3[]? Asides;
        private Section[] _fine = [];
        private float[] _along = [];
        private Vector3 _low, _high;
        private const int Finer = 4;

        public float Last => Keys.Length - 1;

        public void Ready()
        {
            int n = (Keys.Length - 1) * Finer + 1;
            _fine = new Section[n];
            _along = new float[n];
            _low = new Vector3(1e9f);
            _high = new Vector3(-1e9f);
            for (int i = 0; i < n; i++)
            {
                _fine[i] = At(i / (float)Finer);
                if (i > 0) _along[i] = _along[i - 1] + Vector3.Distance(_fine[i].C, _fine[i - 1].C);
                var r = new Vector3(MathF.Max(_fine[i].Half, MathF.Max(_fine[i].Up, _fine[i].Down)));
                _low = Vector3.Min(_low, _fine[i].C - r);
                _high = Vector3.Max(_high, _fine[i].C + r);
            }
        }

        /// <summary>Metres from the start of the tube.</summary>
        public float Along(float s)
        {
            if (s < 0) return s * _fine[0].Half;
            if (s > Last) return _along[^1] + (s - Last) * _fine[^1].Half;
            float x = s * Finer;
            int i = Math.Min((int)x, _along.Length - 2);
            return float.Lerp(_along[i], _along[i + 1], x - i);
        }

        public Section At(float s)
        {
            s = Math.Clamp(s, 0, Last);
            int i = Math.Min((int)s, Keys.Length - 2);
            float t = s - i;
            Key b = Keys[i], c = Keys[i + 1], a = i > 0 ? Keys[i - 1] : b, d = i + 2 < Keys.Length ? Keys[i + 2] : c;
            float t2 = t * t, t3 = t2 * t;
            float wa = -0.5f * t3 + t2 - 0.5f * t, wb = 1.5f * t3 - 2.5f * t2 + 1, wc = -1.5f * t3 + 2 * t2 + 0.5f * t, wd = 0.5f * (t3 - t2);
            float R(float p, float q, float r, float o) => MathF.Max(0.0004f, wa * p + wb * q + wc * r + wd * o);
            Vector3 along = Axis ?? default;
            if (Axis is null)
            {
                float da = -1.5f * t2 + 2 * t - 0.5f, db = 4.5f * t2 - 5 * t, dc = -4.5f * t2 + 4 * t + 0.5f, dd = 1.5f * t2 - t;
                along = Vector3.Normalize(a.C * da + b.C * db + c.C * dc + d.C * dd);
            }
            Vector3 aside = Asides is null ? Aside : Vector3.Lerp(Asides[i], Asides[i + 1], t), side = Vector3.Normalize(aside - along * Vector3.Dot(aside, along));
            return new Section(a.C * wa + b.C * wb + c.C * wc + d.C * wd, side, Vector3.Cross(along, side), along,
                               R(a.Up, b.Up, c.Up, d.Up), R(a.Down, b.Down, c.Down, d.Down), R(a.Half, b.Half, c.Half, d.Half),
                               float.Lerp(b.Top, c.Top, t), float.Lerp(b.Low, c.Low, t), float.Lerp(b.At, c.At, t));
        }

        /// <summary>A point of the bare tube. Before the start and past the last section it runs over the closed end.</summary>
        public Vector3 Point(float s, float phi)
        {
            float past = s < 0 ? s : MathF.Max(0, s - Last);
            Section q = At(s);
            float k = 1;
            Vector3 c = q.C;
            if (past != 0)
            {
                float a = MathF.Min(1, MathF.Abs(past)) * MathF.PI / 2, bulge = MathF.Max(0, past < 0 ? Start : End);
                k = MathF.Max(1e-4f, MathF.Cos(a));
                c += q.T * (MathF.Sign(past) * MathF.Sin(a) * bulge * (q.Up + q.Down + 2 * q.Half) / 4);
            }
            float sn = MathF.Sin(phi), cs = MathF.Cos(phi), p = cs > 0 ? q.Top : q.Low;
            foreach (Bump b in Bumps)
            {
                float ds = (s - b.S) / b.ReachS, df = (MathF.Abs(phi) - b.Phi) / b.ReachPhi, d2 = ds * ds + df * df;
                if (d2 < 6) k *= 1 + b.Height * MathF.Exp(-d2);
            }
            float x = q.Half * k * MathF.Sign(sn) * MathF.Pow(MathF.Abs(sn), p);
            float y = (cs > 0 ? q.Up : -q.Down) * k * MathF.Pow(MathF.Abs(cs), p);
            if (Cup != 0) y -= Cup * x * x / q.Half;
            return c + q.S * x + q.U * y;
        }

        public Vector3 Normal(float s, float phi)
        {
            float low = Start >= 0 ? -0.97f : 0, high = Last + (End >= 0 ? 0.97f : 0);
            if (s <= -0.999f) return -At(0).T;
            if (s >= Last + 0.999f) return At(Last).T;
            float s0 = MathF.Max(low, s - 0.03f), s1 = MathF.Min(high, s + 0.03f);
            Vector3 n = Vector3.Cross(Point(s1, phi) - Point(s0, phi), Point(s, phi + 0.02f) - Point(s, phi - 0.02f));
            return n.LengthSquared() > 1e-18f ? Vector3.Normalize(n) : At(s).U * MathF.Cos(phi) + At(s).S * MathF.Sin(phi);
        }

        public bool Far(Vector3 p, float reach) =>
            p.X < _low.X - reach || p.Y < _low.Y - reach || p.Z < _low.Z - reach ||
            p.X > _high.X + reach || p.Y > _high.Y + reach || p.Z > _high.Z + reach;

        /// <summary>How far a point is outside this tube, about, which way that is, and the nearest place on it.</summary>
        public (float Distance, Vector3 Out, float S, float Phi) Near(Vector3 p)
        {
            const float e = 0.001f;
            float f = Level(p, out float s, out float phi);
            var g = new Vector3(Level(p + new Vector3(e, 0, 0), out _, out _) - f, Level(p + new Vector3(0, e, 0), out _, out _) - f,
                                Level(p + new Vector3(0, 0, e), out _, out _) - f) / e;
            if (f > 0 && s > 0 && s < Last)
            {
                // Far out from a tube that narrows it changes faster along the tube than it does at the skin.
                Vector3 along = At(s).T;
                g -= along * (Vector3.Dot(g, along) * f / (1 + f));
            }
            float l = MathF.Max(0.5f, g.Length());
            return (f / l, g.LengthSquared() > 1e-8f ? Vector3.Normalize(g) : Vector3.UnitY, s, phi);
        }

        /// <summary>0 on the skin, negative inside, and growing evenly outward.</summary>
        private float Level(Vector3 p, out float s, out float phi)
        {
            int best = 0;
            float share = 0, least = 1e9f;
            for (int i = 0; i + 1 < _fine.Length; i++)
            {
                Vector3 a = _fine[i].C, ab = _fine[i + 1].C - a;
                Vector3 way = Axis ?? ab;
                float t = Math.Clamp(Vector3.Dot(p - a, way) / Vector3.Dot(ab, way), 0, 1);
                float d2 = Axis is null ? Vector3.DistanceSquared(p, a + ab * t) : MathF.Abs(Vector3.Dot(p - a - ab * t, way));
                if (d2 < least) (least, best, share) = (d2, i, t);
            }
            Section q = _fine[best], r = _fine[best + 1];
            Vector3 d = p - Vector3.Lerp(q.C, r.C, share), side = Vector3.Lerp(q.S, r.S, share), up = Vector3.Lerp(q.U, r.U, share);
            float x = Vector3.Dot(d, side), y = Vector3.Dot(d, up), half = float.Lerp(q.Half, r.Half, share);
            float high = y > 0 ? float.Lerp(q.Up, r.Up, share) : float.Lerp(q.Down, r.Down, share);
            float power = 2 / (y > 0 ? float.Lerp(q.Top, r.Top, share) : float.Lerp(q.Low, r.Low, share));
            float level = MathF.Pow(MathF.Pow(MathF.Abs(x) / half, power) + MathF.Pow(MathF.Abs(y) / high, power), 1 / power);
            bool start = best == 0 && share == 0, end = best == _fine.Length - 2 && share == 1;
            if (start || end)
            {
                float w = MathF.Abs(Vector3.Dot(d, start ? q.T : r.T)), cap = MathF.Max(0.3f, start ? Start : End) * (half + high) / 2;
                level = MathF.Sqrt(level * level + w * w / (cap * cap));
            }
            s = (best + share) / Finer;
            phi = MathF.Atan2(x / half, y / high);
            return level - 1;
        }
    }

    /// <summary>Everything about a standing animal that no pose changes.</summary>
    private sealed record Model(Corner[] Corners, uint[] Triangles, Rig Rig, Form Form);

    /// <summary>Collects the corners of one standing animal.</summary>
    private sealed partial class Builder
    {
        public readonly List<Corner> Corners = [];
        public readonly List<uint> Triangles = [];

        /// <summary>The finished skin at a place on a tube, lifted off it by so much.</summary>
        public Corner On(Part a, float s, float phi, float lift = 0, uint? tint = null) => On(a, s, phi, lift, tint, s, false, out _);

        private static uint Colour(Part a, float s, float phi, Vector3 p, Vector3 n)
        {
            phi -= MathF.Tau * MathF.Round(phi / MathF.Tau);
            float outward = MathF.Sin(phi) * MathF.Sign(a.At(MathF.Min(a.Last, 1)).C.X);
            return a.Paint?.Invoke(new Spot(a.Kind, s / a.Last, MathF.Abs(phi), outward, a.At(s).At, p, n)) ?? Tint.White;
        }

        /// <param name="painted">Where to take the colour from, which at a hard edge is a little to one side.</param>
        /// <param name="end">Whether it is on the breast or the rump, where the hair no longer lies along the body but down.</param>
        /// <param name="buried">How deep it lies inside another tube.</param>
        private Corner On(Part a, float s, float phi, float lift, uint? tint, float painted, bool end, out float buried)
        {
            Section q = a.At(s);
            Vector3 p = a.Point(s, phi), own = a.Normal(s, phi), n = own;
            if (a.Shag > 0 && s > 0 && s < a.Last && Lod == 0)
            {
                // Tufts: each lies over the root of the one behind it.
                float round = phi > MathF.PI - 0.01f ? -MathF.PI : phi;
                float k = Rough((int)MathF.Round(s * 8), (int)MathF.Round((round + 7) * 4), (int)a.Kind);
                p += own * ((k - 0.4f) * a.Shag * (q.Up + q.Down + q.Half) / 3);
            }
            uint colour = tint ?? Colour(a, painted, phi, p, own);
            buried = 0;

            float share2 = 0, share3 = 0, at2 = 0, at3 = 0, fill = 0;
            int two = a.Bones, three = a.Bones;
            foreach ((Part b, float reach) in a.Joins)
            {
                if (b.Far(p, reach * 2)) continue;
                (float d, Vector3 outward, float bs, float bphi) = b.Near(p);
                if (d >= reach * 2) continue;
                buried = MathF.Max(buried, -d / reach);
                float h = Math.Clamp(1 - MathF.Abs(d) / reach, 0, 1), wide = Math.Clamp(1 - MathF.Abs(d) / (2 * reach), 0, 1);
                float lean = d >= 0 ? h * 0.5f : 1 - h * 0.5f, share = d >= 0 ? wide * wide * 0.5f : 1 - wide * wide * 0.5f;
                // Tail, ears and legs come out of the body when they swing, and it has to be whole behind them. The breast stays
                // where it is when the neck comes down on it.
                if (a.Kind == Kind.Trunk) share = MathF.Min(share, b.Kind != Kind.Neck ? Form.Hops ? 0.15f : 0.3f : 1 - 0.8f * Ease((MathF.Abs(bphi) - 1.2f) / 0.8f));
                // Eyes and horns are fixed to the skull, and so has to be the hide around them.
                float pull = a.Kind == Kind.Head ? share * (1 - Ease((q.At - 0.02f) / 0.16f)) : share;
                fill = MathF.Max(fill, reach / 4 * (d >= 0 ? h * h : MathF.Pow(MathF.Max(0, 1 + 2 * d / reach), 2)));
                if (a.Kind is Kind.Fore or Kind.Hind && b.Kind == Kind.Trunk && p.X * own.X > 0)
                {
                    // On the outside of a thigh the belly that curves in behind it has no say.
                    outward = Vector3.Normalize(outward with { Y = MathF.Max(outward.Y, 0.25f * outward.Y) } + own * 0.05f);
                    bphi = Math.Clamp(bphi, -1.7f, 1.7f);
                }
                n = Vector3.Normalize(Vector3.Lerp(n, outward, lean) + n * 1e-3f);
                if (tint is null) colour = Tint.Mix(colour, Colour(b, bs, bphi, p, outward), share);
                float bat = b.At(bs).At;
                if (pull > share2) (share3, at3, three, share2, at2, two) = (share2, at2, two, pull, bat, b.Bones);
                else if (pull > share3) (share3, at3, three) = (pull, bat, b.Bones);
            }
            share3 = MathF.Min(share3, 1 - share2);
            var uv = new Vector2(a.Along(s), phi * (q.Half + (q.Up + q.Down) / 2) / 2);
            if (end)
            {
                float back = MathF.Abs(p.Z - a.At(s < a.Last / 2 ? 0 : a.Last).C.Z);
                uv = new Vector2(-p.Y, p.X * (1 + back / (MathF.Abs(p.X) + 0.05f * Size)));
            }
            return new Corner
            {
                P = p + n * (fill + lift), N = n, Tint = colour, Skin = a.Skin, Uv = uv * a.Hair,
                Bones = (byte)a.Bones, At = q.At, Second = (byte)two, SecondAt = at2, SecondShare = share2,
                Third = (byte)three, ThirdAt = at3, ThirdShare = share3
            };
        }

        /// <summary>-0.5 .. 0.5, the same for the same three numbers.</summary>
        public float Rough(int a, int b, int c)
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + c * 1274126177 + (int)Species * 97 + Who * 7919);
            h = (h ^ (h >> 13)) * 1274126177;
            h = (h ^ (h >> 16)) * 2246822519;
            return ((h ^ (h >> 13)) & 0xFFFF) / 65536f - 0.5f;
        }

        public uint Add(Corner c)
        {
            Corners.Add(c);
            return (uint)Corners.Count - 1;
        }

        public void Triangle(uint a, uint b, uint c)
        {
            Vector3 pa = Corners[(int)a].P, pb = Corners[(int)b].P, pc = Corners[(int)c].P;
            if (Vector3.Cross(pb - pa, pc - pa).LengthSquared() < 1e-12f) return;
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        private readonly Dictionary<Part, (List<float> Places, List<(float Phi, float Paint)> Around)> _grids = [];

        /// <summary>Where the rings and the columns of a tube are.</summary>
        /// <param name="rings">Places along the tube, without the closed ends.</param>
        private (List<float> Places, List<(float Phi, float Paint)> Around) Grid(Part a, float[] rings, int sides)
        {
            var places = new List<float>();
            int cap = Lod == 0 ? a.Caps : 1;
            if (a.Start >= 0 && (Lod < 2 || a.Kind is not (Kind.Neck or Kind.Fore))) for (int i = cap; i > 0; i--) places.Add(-MathF.Pow(i / (float)cap, 0.8f));
            places.AddRange(rings);
            if (a.End >= 0) for (int i = 1; i <= cap; i++) places.Add(a.Last + MathF.Pow(i / (float)cap, 0.8f));
            float[] edges = Lod == 0 ? a.Rings : [];
            float change = Change(a);
            places.AddRange(edges);
            if (change < a.Last) places.Add(change);
            places.Sort();
            for (int i = places.Count - 1; i > 0; i--)
                if (places[i] - places[i - 1] < 0.12f)
                {
                    // Keep the edge, drop the ordinary ring beside it.
                    bool keep = Array.IndexOf(edges, places[i]) >= 0 || places[i] == change;
                    if (i > 1 || places[0] >= 0) places.RemoveAt(keep ? i - 1 : i);
                }

            var around = new List<(float Phi, float Paint)>();
            for (int k = 0; k <= sides; k++)
            {
                float phi = MathF.Tau * k / sides - MathF.PI;
                around.Add((phi, phi));
            }
            if (Lod == 0)
                foreach (float seam in a.Seams)
                    foreach (float side in (ReadOnlySpan<float>)[-seam, seam])
                    {
                        // Moves the nearest column there and doubles it.
                        int near = -1;
                        for (int k = 1; k + 1 < around.Count; k++)
                            if (around[k].Phi == around[k].Paint && (near < 0 || MathF.Abs(around[k].Phi - side) < MathF.Abs(around[near].Phi - side))) near = k;
                        if (near > 0 && MathF.Abs(around[near].Phi - side) < MathF.Tau / sides) around.RemoveAt(near);
                        around.Add((side, side - 0.02f));
                        around.Add((side, side + 0.02f));
                    }
            around.Sort((x, y) => x.Phi != y.Phi ? x.Phi.CompareTo(y.Phi) : x.Paint.CompareTo(y.Paint));
            return (places, around);
        }

        /// <summary>Where along a tube its skin changes, if it does.</summary>
        private float Change(Part a) => a.Then is not { } then ? 1e9f : Lod < 2 ? then.From : a.Kind is Kind.Fore or Kind.Hind ? Place(a, 2) : 1e9f;

        /// <summary>
        /// A place on the triangles a tube is drawn with, which lie a little under the round skin between their corners. What
        /// is drawn on the hide has to be there, or it floats.
        /// </summary>
        public Corner Flat(Part a, float s, float phi, float lift, uint? tint = null)
        {
            Corner round = On(a, s, phi, 0, tint);
            if (!_grids.TryGetValue(a, out var grid))
            {
                round.P += round.N * lift;
                return round;
            }
            phi -= MathF.Tau * MathF.Round(phi / MathF.Tau);
            (List<float> places, List<(float Phi, float Paint)> around) = grid;
            int i = 0, k = 0;
            while (i + 2 < places.Count && places[i + 1] <= s) i++;
            while (k + 2 < around.Count && around[k + 1].Phi <= phi) k++;
            float u = Math.Clamp((s - places[i]) / MathF.Max(1e-5f, places[i + 1] - places[i]), 0, 1);
            float v = Math.Clamp((phi - around[k].Phi) / MathF.Max(1e-5f, around[k + 1].Phi - around[k].Phi), 0, 1);
            Vector3 p00 = On(a, places[i], around[k].Phi).P, p11 = On(a, places[i + 1], around[k + 1].Phi).P;
            Vector3 p = v <= u ? p00 + (On(a, places[i + 1], around[k].Phi).P - p00) * (u - v) + (p11 - p00) * v
                : p00 + (On(a, places[i], around[k + 1].Phi).P - p00) * (v - u) + (p11 - p00) * u;
            round.P = p + round.N * lift;
            return round;
        }

        /// <summary>
        /// Lays the grid of a tube. What is deep inside another one is left out.
        /// </summary>
        public void Lay(Part a, float[] rings, int sides)
        {
            // Fewer sides than a circle has cut the corners off; the tube is drawn that much larger.
            if (Lod > 0) a = Swollen(a, MathF.Sqrt(MathF.Tau / (sides * MathF.Sin(MathF.Tau / sides))));
            (List<float> places, List<(float Phi, float Paint)> around) = Grid(a, rings, sides);
            float[] edges = Lod == 0 ? a.Rings : [];
            float change = Change(a);

            // Drawn round to a point there, the hair would make a star.
            bool ends = a.Kind == Kind.Trunk && Lod < 2;
            float rump = ends ? places.First(s => s > 0.5f) : -9, breast = ends ? places.Last(s => s < a.Last - 0.5f) : 1e9f;
            KitMaterial skin = a.Skin;
            var rows = new List<(uint First, KitMaterial Skin)>();
            var buried = new List<float>();
            int start = Corners.Count;
            void Row(float s, float painted, bool end = false)
            {
                rows.Add(((uint)Corners.Count, a.Skin));
                foreach ((float phi, float paint) in around)
                {
                    Corner c = On(a, s, phi, 0, null, painted, end, out float deep);
                    if (paint != phi) c.Tint = On(a, s, paint, 0, null, painted, false, out _).Tint;
                    Corners.Add(c);
                    buried.Add(deep);
                }
            }
            foreach (float s in places)
            {
                bool turns = s == change, edge = turns || Array.IndexOf(edges, s) >= 0;
                Row(s, edge ? s - 0.02f : s, s <= rump || s > breast);
                if (turns) a.Skin = a.Then!.Value.Skin;
                if (edge || s == rump || s == breast) Row(s, edge ? s + 0.02f : s, s < rump || s >= breast);
            }
            a.Skin = skin;

            int columns = around.Count;
            for (int r = 0; r + 1 < rows.Count; r++)
                for (int c = 0; c + 1 < columns; c++)
                {
                    uint i00 = rows[r].First + (uint)c, i10 = rows[r + 1].First + (uint)c;
                    // Both faces of an ear are cut alike, or they would pass through each other.
                    if (a.Kind == Kind.Ear && MathF.Abs(MathF.Cos(around[c].Phi)) > MathF.Abs(MathF.Cos(around[c + 1].Phi)))
                    {
                        Seen(i00, i10, i00 + 1);
                        Seen(i10, i10 + 1, i00 + 1);
                        continue;
                    }
                    Seen(i00, i10, i10 + 1);
                    Seen(i00, i10 + 1, i00 + 1);
                }

            void Seen(uint x, uint y, uint z)
            {
                (float dx, float dy, float dz) = (buried[(int)x - start], buried[(int)y - start], buried[(int)z - start]);
                float depth = MathF.Min(dx, MathF.Min(dy, dz));
                // Of two tubes only the lesser may lose something, or both would and leave a hole.
                if (depth >= (a.Kind == Kind.Trunk ? 3 : 1.6f) && (Lod == 0 || a.Kind != Kind.Ear)) return;
                Triangle(x, y, z);
            }
        }

        private static Part Swollen(Part a, float grow)
        {
            var b = new Part
            {
                Kind = a.Kind, Bones = a.Bones, Aside = a.Aside, Axis = a.Axis, Caps = a.Caps, Start = a.Start, End = a.End, Cup = a.Cup,
                Bumps = a.Bumps, Skin = a.Skin, Hair = a.Hair, Then = a.Then, Paint = a.Paint,
                Keys = [.. a.Keys.Select(k => k with { Up = k.Up * grow, Down = k.Down * grow, Half = k.Half * grow })]
            };
            b.Joins.AddRange(a.Joins);
            b.Ready();
            return b;
        }

        /// <summary>Corners that no triangle uses are dropped.</summary>
        public (Corner[], uint[]) Packed()
        {
            var place = new int[Corners.Count];
            Array.Fill(place, -1);
            var kept = new List<Corner>();
            var triangles = new uint[Triangles.Count];
            for (int i = 0; i < triangles.Length; i++)
            {
                int c = (int)Triangles[i];
                if (place[c] < 0)
                {
                    place[c] = kept.Count;
                    kept.Add(Corners[c]);
                }
                triangles[i] = (uint)place[c];
            }
            return (kept.ToArray(), triangles);
        }
    }
}
