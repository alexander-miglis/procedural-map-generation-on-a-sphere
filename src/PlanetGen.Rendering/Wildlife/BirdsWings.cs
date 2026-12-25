using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Wings, spread and folded.</summary>
internal static partial class Birds
{
    /// <summary>
    /// A spread left wing. It is laid out flat first, an arm and a hand with feathers that fan out from them,
    /// and then bent along lines that run from front to back, which is how a beating wing gives.
    /// </summary>
    private sealed class Spread
    {
        private const int Steps = 24;
        private readonly Figure _g;
        private readonly WingForm _w;
        private readonly Vector3 _shoulder;
        private readonly float _reach, _hand, _chord, _back;
        private readonly Vector2[] _lift = new Vector2[Steps + 1];
        private readonly Vector2 _wrist, _end;
        private readonly float _handWay;

        public Spread(Figure g)
        {
            (_g, _w) = (g, g.F.Wing);
            Form f = g.F;
            Stance p = g.P;
            _shoulder = new Vector3(f.Wide * .30f, f.Deep * .24f, f.Body * .27f);
            _reach = _w.Span / 2 - _shoulder.X;
            _chord = _w.Chord;
            const float armWay = 13;
            float sweep = _w.Sweep, bone = .34f;
            float k = _reach / (_w.Arm * MathF.Cos(Rad(armWay)) + (1 - _w.Arm) * MathF.Cos(Rad(sweep)));
            float arm = k * _w.Arm;
            _hand = k * (1 - _w.Arm) * (1 - bone);
            _wrist = Way(Mix(armWay, 46, p.Fold) + p.Stroke) * (arm * Mix(1, .56f, p.Fold));
            _handWay = -Mix(sweep, 86, MathF.Pow(p.Fold, .9f)) + p.Stroke * .6f;
            _end = _wrist + Way(_handWay) * (k * (1 - _w.Arm) * bone);
            _back = -Mix(86, 97, p.Fold);

            // How high every line of the wing is, from the body outward.
            float to = _reach * 1.15f, step = to / Steps;
            for (int i = 0; i < Steps; i++)
            {
                float a = Rad(Slope((i + .5f) * step));
                _lift[i + 1] = _lift[i] + new Vector2(MathF.Cos(a), MathF.Sin(a)) * step;
            }
        }

        private static Vector2 Way(float degrees) => new(MathF.Cos(Rad(degrees)), MathF.Sin(Rad(degrees)));

        private float Slope(float x) => Mix(_g.P.Arm, _g.P.Hand, Smooth(_wrist.X * .55f, _wrist.X + (_reach - _wrist.X) * .55f, x));

        /// <summary>From the flat plan (out to the side, ahead) and a height over it to the bird's own space.</summary>
        private Vector3 Bent(Vector2 v, float high)
        {
            float to = _reach * 1.15f, x = Math.Clamp(v.X / to, 0, .9999f) * Steps, a = Rad(Slope(v.X));
            int i = (int)x;
            Vector2 l = Vector2.Lerp(_lift[i], _lift[i + 1], x - i);
            // Inside the body it goes on inward and down, wherever the wing is, so that its end never comes out at the back.
            if (v.X < 0) l = Way(MathF.Max(28, Slope(v.X))) * v.X;
            float twist = _g.P.Twist * Smooth(0, _reach, v.X);
            return _g.InBody(_shoulder + new Vector3(l.X - MathF.Sin(a) * high, l.Y + MathF.Cos(a) * high + v.Y * twist, v.Y));
        }

        private Vector3 Normal(float x)
        {
            float a = Rad(Slope(x));
            return _g.BodyWay(new Vector3(-MathF.Sin(a), MathF.Cos(a), 0));
        }

        // Feathers of the arm: v is 0 at the body and 1 at the wrist. Of the hand: u is 0 at the wrist, 1 at the end.
        private float ArmFeather(float v) => _chord * .72f * (1.04f - .08f * v + .05f * MathF.Sin(v * MathF.PI));
        private Vector2 ArmRoot(float v) => new(_wrist.X * v, _wrist.Y * v - .27f * _chord);
        private float ArmWay(float v) => Mix(-95, _back, v * v);

        private float HandFeather(float u)
        {
            float inner = _chord * .72f, pointed = Mix(inner, _hand, MathF.Pow(u, .72f));
            float round = Mix(inner, _hand, MathF.Sin(MathF.PI / 2 * MathF.Min(1, u / .62f))) * (1 - .26f * MathF.Pow(MathF.Max(0, (u - .62f) / .38f), 1.5f));
            return Mix(pointed, round, _w.Round);
        }

        private Vector2 HandRoot(float u) => Vector2.Lerp(_wrist - new Vector2(0, .22f * _chord * (1 - u) * (1 - _g.P.Fold * .6f)), _end, u);
        private float HandWay(float u) => Mix(_back, _handWay - 2, MathF.Pow(u, .82f));

        private uint Flight(bool hand, float t, float along, bool upper)
        {
            WingInk c = _w.Ink;
            if (!hand)
            {
                uint of = upper ? c.Patch is { } patch && t > .28f && t < .92f ? patch : t < .16f ? c.Third : c.Second : c.UnderSecond;
                return c.Edge is { } edge && along > .85f ? edge : of;
            }
            uint prime = upper ? c.Prime : c.UnderPrime;
            uint? tip = upper ? c.Tips : c.UnderTips ?? c.Tips;
            if (c.Mirror is { } mirror && along > .97f && t > .5f) return mirror;
            if (tip is { } end && t >= 1 - c.TipShare && along >= Mix(1, c.TipFrom, MathF.Min(1, .35f + (t - 1 + c.TipShare) / MathF.Max(.01f, c.TipShare)))) return end;
            return c.Edge is { } white && t < .45f && along > .9f ? white : prime;
        }

        public void Draw(BirdMesh m, int lod)
        {
            // The arm and the hand with the small feathers over them, or with everything from further away.
            (bool Hand, float At)[] stations = lod switch
            {
                0 when _w.Primaries < 7 => [(false, 0), (false, .35f), (false, .7f), (false, 1), (true, .5f), (true, 1)],
                0 => [(false, 0), (false, .22f), (false, .44f), (false, .66f), (false, .86f), (false, 1), (true, .35f), (true, .7f), (true, 1)],
                1 => [(false, 0), (false, .5f), (false, 1), (true, .3f), (true, .55f), (true, .8f)],
                _ => [(false, 0), (false, 1), (true, .5f)]
            };
            if (lod == 2)
            {
                Cover(m, lod, stations, [1, 0], true);
                Cover(m, lod, stations, [0, 1], false);
                return;
            }
            Cover(m, lod, stations, lod == 0 ? [1, .56f, .20f, 0, .42f, 1] : [1, .4f, 0, .4f, 1], true);
            if (lod == 0) Feathers(m);
        }

        /// <summary>
        /// The skin over the arm and the hand, from behind over the top (if that is where it begins) to the front edge
        /// and below it back again.
        /// </summary>
        /// <param name="q">How far each column is from the front edge to the back one.</param>
        private void Cover(BirdMesh m, int lod, (bool Hand, float At)[] stations, float[] q, bool top)
        {
            int nose = top ? Array.IndexOf(q, 0) : -1, rows = stations.Length + 1, columns = q.Length;
            var p = new Vector3[rows * columns];
            // The front edge of the outermost feather is that of the wing.
            Vector2 outer = Way(HandWay(1)), front = lod == 0 ? new Vector2(-outer.Y, outer.X) * (Broad() * .46f) : default;
            Vector2 tip = HandRoot(1) + outer * (HandFeather(1) * (lod == 0 ? .58f : 1)) + front;
            for (int r = 0; r < rows; r++)
            {
                Vector2 lead, trail;
                float thick;
                if (r == rows - 1) (lead, trail, thick) = (tip, tip, 0);
                else
                {
                    var (hand, t) = stations[r];
                    if (hand)
                    {
                        Vector2 far = lod == 0 ? _end : tip;
                        lead = Vector2.Lerp(_wrist, far, t) + new Vector2(0, .03f * _chord * (1 - t)) + front * t;
                        trail = HandRoot(t) + Way(HandWay(t)) * (HandFeather(t) * (lod == 0 ? .44f : 1));
                        thick = _chord * Mix(.055f, .02f, t);
                    }
                    else
                    {
                        // Between the shoulder and the wrist a fold of skin makes the front edge.
                        lead = _wrist * t + new Vector2(t == 0 ? -_shoulder.X * .7f : 0, .03f * _chord - .05f * _chord * MathF.Sin(t * MathF.PI));
                        trail = ArmRoot(t) + new Vector2(t == 0 ? -_shoulder.X * .7f : 0, 0) + Way(ArmWay(t)) * (ArmFeather(t) * (lod == 0 ? .60f : t == 0 ? .7f : 1));
                        thick = _chord * Mix(.17f, .06f, MathF.Pow(t, .7f));
                    }
                }
                for (int c = 0; c < columns; c++)
                {
                    float high = lod == 2 ? (top ? .05f : -.05f) : c < nose ? (c == 0 ? 0 : c == nose - 1 ? 1 : .72f) : c == nose ? .15f : c == columns - 1 ? 0 : -.34f;
                    p[r * columns + c] = Bent(Vector2.Lerp(lead, trail, q[c]), high * thick);
                }
            }

            WingInk ink = _w.Ink;
            uint Shade(int r, int c)
            {
                bool upper = c <= nose, hand = r >= stations.Length || stations[r].Hand;
                float t = r >= stations.Length ? 1 : stations[r].At;
                if (lod > 0 && q[c] == 1) return Flight(hand, t, .8f, upper);
                if (!upper) return hand && q[c] > .5f ? Tint.Mix(ink.Under, ink.UnderPrime, .5f) : ink.Under;
                if (r >= stations.Length) return ink.Prime;
                return q[c] > .9f ? ink.HandCoverts : q[c] < .3f && !hand ? ink.Shoulder ?? ink.Coverts : ink.Coverts;
            }
            m.Skin = KitMaterial.Feather;
            // The feathers point back, so U runs forward.
            m.Patch(rows, columns, p, (r, c) => new Vector2(-q[c] * _chord, (r < stations.Length ? (stations[r].Hand ? .5f : 0) + stations[r].At * .5f : 1.05f) * _reach * .8f) * m.Grain,
                    Shade, pointEnd: true, otherCut: !top);
        }

        private void Feathers(BirdMesh m)
        {
            m.Skin = KitMaterial.Fur;
            int n = _w.Primaries;
            for (int j = 0; j < n; j++)
            {
                float u = j / (n - 1f), length = HandFeather(u), fingers = _w.Fingers * Smooth(.30f, .55f, u);
                Vector2 root = HandRoot(u), way = Way(HandWay(u));
                // Laid like tiles: the front edge of each over the back edge of the next one out.
                float width = Broad(), lean = .018f * _chord;
                float[] g = _w.Fingers > .3f ? [.28f, .56f, .78f, .96f, 1] : [.30f, .66f, .94f, 1];
                float Across(float x) => width * (x > .92f ? .62f : x > .75f ? Mix(.94f, .62f, fingers) : x > .5f ? Mix(1, .85f, fingers) : .9f);
                Feather(m, g, root, way, length, Across, lean, x => length * x * x * (_g.P.Bend + _w.Fingers * .16f * u), (x, up) => Flight(true, u, x, up));
            }
            n = _w.Secondaries;
            for (int k = 0; k < n; k++)
            {
                float v = (k + .35f) / n;
                float width = _reach * _w.Arm / n * 1.45f;
                Feather(m, [.42f, .965f, 1], ArmRoot(v), Way(ArmWay(v)), ArmFeather(v), x => x > .8f ? width * .9f : width, .014f * _chord,
                        x => _chord * x * x * _g.P.Bend * .4f, (x, up) => Flight(false, v, x, up));
            }
        }

        /// <summary>Width of a hand feather: enough to lie over its neighbour two thirds of the way out.</summary>
        private float Broad() => MathF.Max(_hand * .96f * Rad(86 - _w.Sweep) / (_w.Primaries - 1), .11f * _chord);

        private void Feather(BirdMesh m, float[] at, Vector2 root, Vector2 way, float length, Func<float, float> width, float lean, Func<float, float> bend, Func<float, bool, uint> tint)
        {
            Vector2 behind = new(way.Y, -way.X);
            m.Blade(at.Length, r =>
            {
                float x = at[r], w = width(x) / 2, high = bend(x);
                Vector2 on = root + way * (length * x);
                Vector3 back = Bent(on + behind * w, high - lean), front = Bent(on - behind * w, high + lean);
                return (r == at.Length - 1 ? Bent(on, high) : (back + front) / 2, back - front, Normal(on.X));
            }, (r, upper) => tint(at[r], upper), length, width(0), 0);
        }
    }

    // ---- folded ----

    /// <summary>
    /// A folded left wing: two shells that lie along the flank, each tucked in at its edges, and the ends of the hand
    /// feathers behind them.
    /// </summary>
    private static void DrawFolded(BirdMesh m, Figure g, int lod)
    {
        Form f = g.F;
        WingForm w = f.Wing;
        WingInk ink = w.Ink;
        float front = (.5f - w.From) * f.Body, back = front - w.Folded, rump = -.26f * f.Body;
        var (rumpTop, rumpLow, rumpHalf) = g.Radii(.24f);
        // An upright bird holds the tips off the ground.
        float tips = MathF.Max(w.Tips * f.Deep, (.16f * f.Deep - g.P.At.Y - back * MathF.Sin(Rad(g.P.Pitch))) / MathF.Cos(Rad(g.P.Pitch)));
        BirdSlice Hull(float t)
        {
            float z = Mix(front, back, t);
            if (z >= rump || back >= rump)
            {
                float s = z / f.Body + .5f;
                var (top, low, half) = g.Radii(s);
                return new(new Vector3(0, g.Axis(s), z), Vector3.UnitX, Vector3.UnitY, half, top, low);
            }
            // Beyond the thick of the body the wing goes straight on to its tip.
            float k = (rump - z) / (rump - back);
            return new(new Vector3(0, tips * k, z), Vector3.UnitX, Vector3.UnitY, Mix(rumpHalf, .10f * f.Wide, k), Mix(rumpTop, .10f * f.Deep, k),
                       Mix(rumpLow, .12f * f.Deep, k));
        }
        // Angles are from the middle of the back, 0, down the side to the belly, 1.
        Vector3 On(float t, float a, float lift)
        {
            BirdSlice h = Hull(t);
            float s = MathF.Sin(a * MathF.PI), c = MathF.Cos(a * MathF.PI);
            Vector3 n = Vector3.Normalize(new Vector3(s / h.Half, c / (c > 0 ? h.Top : h.Bottom), 0));
            return g.InBody(new Vector3(h.Half * s, h.Centre.Y + c * (c > 0 ? h.Top : h.Bottom), h.Centre.Z) + n * lift);
        }

        // An edge goes into the body, deeper where that has fewer sides, and behind the body all the way in, so that a
        // shell is closed there too.
        Vector3 Under(float t, float a, float deep)
        {
            BirdSlice h = Hull(t);
            float bare = Smooth(rump + .1f * f.Body, rump - .1f * f.Body, h.Centre.Z);
            return Vector3.Lerp(On(t, a, 0), g.InBody(h.Centre), Mix(MathF.Max(deep, lod * .20f), 1, bare));
        }

        float thick = .5f * (f.Wide * .16f + f.Deep * .08f), solid = 1 - w.Beyond, down = w.Down;
        void Shell(float[] at, float[] high, float[] low, float lift, int columns, bool ragged, Func<int, float, uint> tint)
        {
            int rows = at.Length;
            var p = new Vector3[rows * (columns + 1)];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c <= columns; c++)
            {
                float v = c / (float)columns, a = Mix(high[r], low[r], v);
                bool edge = r == 0 || r == rows - 1 || c == 0 || c == columns;
                float t = at[r] + (ragged && r == rows - 2 && (c & 1) == 1 ? .035f : 0);
                p[r * (columns + 1) + c] = edge ? Under(t, a, r == 0 ? .60f : r == 1 || r == rows - 1 ? .30f : .16f) : On(t, a, lift * MathF.Pow(MathF.Sin(MathF.PI * v), .4f) * (r == 1 ? .8f : 1));
            }
            m.Patch(rows, columns + 1, p, (r, c) => new Vector2(-at[r] * w.Folded, f.Deep * 1.3f * Mix(high[r], low[r], c / (float)columns)) * m.Grain,
                    (r, c) => tint(r, c / (float)columns));
        }

        uint shoulder = ink.Shoulder ?? ink.Coverts;
        m.Skin = KitMaterial.Feather;
        if (lod == 2)
        {
            Shell([.02f, .30f, 1], [.30f, .10f, .16f], [.34f, down, .24f], thick * 1.4f, 2, false, (r, _) => r == 2 ? ink.Tips ?? ink.Prime : ink.Coverts);
            // Behind the body its inner side can be seen.
            Vector3 tip = Under(1, .16f, 0);
            m.Patch(3, 2, [Under(.02f, .34f, .60f), Under(.02f, .30f, .60f), Under(.30f, down, .30f), Under(.30f, .10f, .30f), tip, tip], (r, c) => new Vector2(-r * w.Folded, c * f.Deep) * m.Grain, (_, _) => ink.Prime, pointEnd: true);
            return;
        }
        if (lod == 1)
        {
            Shell([0, .12f, .45f, .72f, 1.01f], [.30f, .13f, .08f, .10f, .18f], [.36f, down * .92f, down, down * .8f, .26f], thick * 1.25f, 3, false,
                  (r, v) => r >= 4 ? ink.Tips ?? ink.Prime : r == 3 ? v > .5f ? ink.Prime : ink.Third : r < 2 ? shoulder : ink.Coverts);
            return;
        }

        bool small = f.Body < .13f;
        // Where there is much hand, the arm and all that lies over it is short.
        float arm = MathF.Min(1, solid / .66f);
        // The feathers of the arm, under those of the shoulder.
        Shell(small ? [.36f * arm, .50f * arm, solid * .97f, solid + .07f] : [.36f * arm, .46f * arm, Mix(.46f * arm, solid, .6f), solid, solid + .08f],
              small ? [.10f, .08f, .10f, .13f] : [.10f, .08f, .08f, .10f, .13f], small ? [down, down * .99f, down * .72f, down * .6f] : [down, down, down * .88f, down * .70f, down * .58f],
              thick * .72f, small ? 4 : 5, true,
              (r, v) => v < .45f ? ink.Third : r <= 2 && ink.Patch is { } patch ? patch : ink.Second);
        Shell(small ? [0, .09f * arm, .30f * arm, .47f * arm, .47f * arm + .08f] : [0, .06f, .18f * arm, .34f * arm, .47f * arm, .47f * arm + .08f],
              small ? [.30f, .15f, .08f, .07f, .09f] : [.32f, .18f, .09f, .07f, .07f, .09f], small ? [.38f, down * .86f, down, down * .98f, down * .92f] : [.38f, down * .80f, down * .96f, down, down * .98f, down * .92f],
              thick, small ? 4 : 6, true,
              (r, v) => r >= (small ? 3 : 4) ? ink.Greater ?? Tint.Scale(ink.Coverts, .92f) : r <= 2 ? shoulder : ink.Coverts);

        // The hand feathers, the outermost lowest and longest.
        int n = small ? 3 : 4;
        m.Skin = KitMaterial.Fur;
        for (int k = 0; k < n; k++)
        {
            float u = k / (n - 1f), end = Mix(Mix(solid, 1, .45f), 1, u), start = solid * .84f, a0 = Mix(.16f, down * .72f, u), a1 = Mix(.15f, .30f, u);
            float[] rows = [0, .45f, .88f, 1];
            m.Blade(4, r =>
            {
                float x = rows[r], t = Mix(start, end, x), a = Mix(a0, a1, x), lift = thick * (x < .1f ? .22f : Mix(.46f, .12f, x)) * (1 - .35f * u);
                Vector3 at = On(t, a, lift), ahead = On(t - .02f, Mix(a0, a1, x - .05f), lift), up = Vector3.Normalize(at - g.InBody(Hull(t).Centre + new Vector3(0, -.2f * f.Deep, 0)));
                Vector3 along = Vector3.Normalize(at - ahead), across = Vector3.Normalize(Vector3.Cross(up, along));
                return (at, across * (f.Deep * .17f * (r == 0 ? .8f : r == 2 ? .80f : 1)), Vector3.Cross(along, across));
            }, (r, _) => r == 0 ? ink.Prime : ink.Mirror is { } spot && r == 3 ? spot : ink.Tips ?? ink.Prime, w.Folded * (end - start), f.Deep * .17f, small ? 0 : .12f);
        }
    }

    // ---- tail ----

    private static Vector3 TailRoot(Form f) => new(0, .08f * f.Deep, -.44f * f.Body);

    private static void DrawTail(BirdMesh m, Figure g, int lod)
    {
        Form f = g.F;
        TailForm t = f.Tail;
        if (t.Length <= 0) return;
        Vector3 root = g.InBody(TailRoot(f));
        float slope = Rad(180 + g.P.Pitch - g.P.Tail), fan = Mix(t.Shut, t.Open, g.P.Fan);
        Vector3 back = Slope(slope), up = Vector3.Cross(Vector3.UnitX, back);
        (Vector3 At, Vector3 Way) Quill(float side, float x, float length)
        {
            float a = Rad(fan / 2 * side);
            Vector3 way = back * MathF.Cos(a) + Vector3.UnitX * MathF.Sin(a);
            // Arched across like a low roof, more so when it is shut.
            float bow = t.Lyre * MathF.Pow(x, 2.2f) * side, arch = Mix(.75f, .2f, g.P.Fan) * side, wide = t.Width * .34f * MathF.Min(1, .4f + x);
            Vector3 at = root + way * (length * x) + Vector3.UnitX * (side * wide + bow) - up * (MathF.Tan(arch / 2) * side * wide);
            return (at, way);
        }
        float Long(float side) => t.Length * (1 - t.Wedge * MathF.Pow(MathF.Abs(side), t.Wedge < 0 ? 1.6f : 1)) + .44f * f.Body - .38f * f.Body;
        m.Skin = KitMaterial.Fur;
        if (lod > 0)
        {
            int columns = lod == 1 ? 5 : 3;
            for (int face = 0; face < 2; face++)
            {
                var p = new Vector3[2 * columns];
                for (int r = 0; r < 2; r++)
                for (int c = 0; c < columns; c++)
                {
                    float side = (face == 0 ? 1 : -1) * (2f * c / (columns - 1) - 1);
                    p[r * columns + c] = Quill(side, r, Long(side)).At + Vector3.UnitX * (side * t.Width * .16f) + up * ((face == 0 ? .001f : -.001f) * t.Length);
                }
                bool upper = face == 0;
                m.Patch(2, columns, p, (r, c) => new Vector2(-r * t.Length, c * t.Width / columns) * m.Grain, (r, c) => t.Ink(r, MathF.Abs(2f * c / (columns - 1) - 1), upper));
            }
            return;
        }
        int n = t.Feathers;
        float open = 2 * MathF.Sin(Rad(t.Open / 2)) * t.Length / n;
        // The middle ones lie on top, so they are the last ones out to the side in height.
        for (int k = 0; k < n; k++)
        {
            float side = n == 1 ? 0 : 2f * k / (n - 1) - 1, length = Long(side), lie = (1 - MathF.Abs(side)) * .008f * t.Length, arch = Mix(.75f, .2f, g.P.Fan) * side;
            Vector3 over = up * MathF.Cos(arch) + Vector3.UnitX * MathF.Sin(arch);
            float[] at = [.12f, .55f, .955f, 1];
            float width = MathF.Max(t.Width / n * 1.9f, open * 1.25f);
            m.Blade(4, r =>
            {
                float x = at[r], thin = Mix(1, t.Streamer, Smooth(.3f, .8f, x) * Smooth(.55f, 1, MathF.Abs(side)));
                var (on, way) = Quill(side, x, length);
                if (t.Lyre > 0 && r > 1) way = Vector3.Normalize(on - Quill(side, x - .1f, length).At);
                Vector3 across = Vector3.Normalize(Vector3.Cross(over, way));
                return (on + up * lie, across * (width * thin * (r == 0 ? .7f : r == 2 ? .82f : 1)), Vector3.Cross(way, across));
            }, (r, upper) => t.Ink(at[r], MathF.Abs(side), upper), length, width, 0);
        }
    }
}
