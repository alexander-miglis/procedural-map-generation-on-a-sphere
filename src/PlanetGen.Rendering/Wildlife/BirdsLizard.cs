using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The four-legged reptiles with a long tail, crocodile, monitor and iguana: how they are put together.</summary>
internal static partial class Birds
{
    /// <summary>
    /// Measurements in metres. Places along the body: 0 the tip of the tail, 1 the hips, 2 the shoulders, 3 the back of
    /// the skull, 4 the tip of the snout.
    /// </summary>
    private sealed record Reptile
    {
        public required float Tail, Trunk, Neck, Head;

        /// <summary>Half the width, and the height over and under the middle line. On the head the lower side is the roof of the mouth.</summary>
        public required (float S, float Half, float Top, float Low)[] Body;

        /// <summary>The lower jaw, along the head from its joint (0) to the tip (1).</summary>
        public required (float T, float Half, float Low)[] Jaw;
        public required Limb Fore, Rear;

        /// <summary>Colour at a place along the body and an angle, 0 the middle of the back and 1 that of the belly.</summary>
        public required Func<float, float, uint> Coat;
        public required uint Chin;

        /// <summary>Below 1 for a body with a flat back and belly.</summary>
        public float Square = 1;

        /// <summary>Height of the hips, the shoulders and the back of the skull when it stands and when it walks.</summary>
        public required Vector3 Standing, Walking;
        public float Level = 0;

        /// <summary>Along the body, round it, and how big; Knob is the size of the knobs they sit in, if any.</summary>
        public required (float S, float Round, float Radius, float Knob) Eye;
        public uint Iris = Rgb(.55f, .47f, .18f);

        /// <summary>How far it bends when it walks, in degrees.</summary>
        public float Bend = 16;
        public float Scale = 1, Grain = 1;
        public Action<BirdMesh, Crawler, int>? Extra;
    }

    /// <summary>A leg: bones, how thick it is at the root and at the foot, and where its foot stands beside and ahead of the joint.</summary>
    private sealed record Limb(float S, float Upper, float Lower, float Foot, float Toe, float Thick, float Thin, float Out, float Ahead, int Toes, uint Ink, uint Claw);

    /// <summary>Where the root of the toes is, which way they point (degrees outward), and how far the heel is off the ground.</summary>
    private struct Tread
    {
        public Vector3 Ball;
        public float Way, Heel;

        /// <summary>Lying along the body in the water, and not on the ground.</summary>
        public bool Trailing;
    }

    /// <summary>All that differs from one pose to the next. Degrees and metres.</summary>
    private struct Crawl
    {
        /// <summary>Which way the body runs at a place, to the left of ahead, and how high its middle line is there.</summary>
        public Func<float, float> Way, High;
        public float Turn, Pitch, Gape, Breath, Roll;

        /// <summary>Share of the gape that lifts the skull; the rest lowers the jaw.</summary>
        public float Lifts;

        /// <summary>Left and right in front, left and right behind.</summary>
        public Tread[] Feet;
        public float Tongue;
    }

    /// <summary>A four-legged reptile in one pose.</summary>
    private sealed class Crawler
    {
        private const int Steps = 24;
        public readonly Reptile F;
        public readonly Crawl P;
        private readonly Vector3[] _path = new Vector3[3 * Steps + 1];
        private readonly (Vector3 Along, Vector3 Side, Vector3 Up) _skull, _jaw;

        public Crawler(Reptile f, Crawl p)
        {
            (F, P) = (f, p);
            const int middle = 3 * Steps / 2;
            _path[middle] = new Vector3(0, p.High(1.5f), 0);
            for (int i = middle; i < 3 * Steps; i++) _path[i + 1] = _path[i] + Step(i);
            for (int i = middle; i > 0; i--) _path[i - 1] = _path[i] - Step(i - 1);
            float way = p.Way(3) + p.Turn;
            _skull = Axes(way, p.Pitch + p.Gape * p.Lifts);
            _jaw = Axes(way, p.Pitch - p.Gape * (1 - p.Lifts));
        }

        private Vector3 Step(int i)
        {
            float s = (i + .5f) / Steps, a = Rad(P.Way(s)), dy = P.High((i + 1f) / Steps) - P.High(i / (float)Steps);
            float d = (s < 1 ? F.Tail : s < 2 ? F.Trunk : F.Neck) / Steps, flat = MathF.Sqrt(MathF.Max(.2f * d * d, d * d - dy * dy));
            return new Vector3(MathF.Sin(a) * flat, dy, MathF.Cos(a) * flat);
        }

        private static (Vector3, Vector3, Vector3) Axes(float way, float pitch)
        {
            float a = Rad(way), b = Rad(pitch);
            Vector3 along = new(MathF.Sin(a) * MathF.Cos(b), MathF.Sin(b), MathF.Cos(a) * MathF.Cos(b)), side = new(MathF.Cos(a), 0, -MathF.Sin(a));
            return (along, side, Vector3.Cross(along, side));
        }

        private Vector3 Spine(float s)
        {
            float x = Math.Clamp(s / 3, 0, 1) * 3 * Steps;
            int i = Math.Min((int)x, 3 * Steps - 1);
            return Vector3.Lerp(_path[i], _path[i + 1], x - i);
        }

        /// <summary>A place on the head: along it from 0 to 1, to the left, and up from the line of the mouth.</summary>
        public Vector3 Skull(float t, float side, float up) => _path[^1] + _skull.Along * (t * F.Head) + _skull.Side * side + _skull.Up * up;

        public Vector3 Jaw(float t, float side, float up) => _path[^1] + _jaw.Along * (t * F.Head) + _jaw.Side * side + _jaw.Up * up;

        public (Vector3 Along, Vector3 Side, Vector3 Up) SkullAxes => _skull;

        public (Vector3 Along, Vector3 Side, Vector3 Up) JawAxes => _jaw;

        /// <summary>A place on the skin on one side (1 left, -1 right), and the way it faces there.</summary>
        public (Vector3 At, Vector3 Outward) OnSkin(float s, float round, int sign)
        {
            BirdSlice c = Slice(s);
            float a = sign > 0 ? 2 - round : round;
            Vector3 along = Vector3.Cross(c.Side, c.Up), turn = c.At(a + .02f, F.Square) - c.At(a - .02f, F.Square);
            return (c.At(a, F.Square), Vector3.Normalize(Vector3.Cross(turn, along)));
        }

        /// <summary>Metres along the body, the same in every pose.</summary>
        public float Metres(float s) => s < 1 ? s * F.Tail : s < 2 ? F.Tail + (s - 1) * F.Trunk : s < 3 ? F.Tail + F.Trunk + (s - 2) * F.Neck : F.Tail + F.Trunk + F.Neck + (s - 3) * F.Head;

        public BirdSlice Slice(float s)
        {
            var (half, top, low) = Radii(F, s);
            if (s > 3) return new(Skull(s - 3, 0, 0), _skull.Side, _skull.Up, half, top, low);
            Vector3 along = Vector3.Normalize(Spine(MathF.Min(3, s + .04f)) - Spine(MathF.Max(0, s - .04f)));
            // The neck goes over into the head.
            along = Vector3.Normalize(Vector3.Lerp(along, _skull.Along, .5f * Smooth(2.7f, 3, s)));
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along)), up = Vector3.Cross(along, side);
            float roll = Rad(P.Roll) * Smooth(.6f, 1.2f, s), breath = 1 + P.Breath * Smooth(1, 1.4f, s) * Smooth(2.1f, 1.7f, s);
            return new(Spine(s), side * MathF.Cos(roll) + up * MathF.Sin(roll), up * MathF.Cos(roll) - side * MathF.Sin(roll), half * breath, top, low);
        }
    }

    private static (float Half, float Top, float Low) Radii(Reptile f, float s)
    {
        var b = f.Body;
        int i = 0;
        while (i < b.Length - 2 && s > b[i + 1].S) i++;
        float t = Math.Clamp((s - b[i].S) / (b[i + 1].S - b[i].S), 0, 1);
        return (Mix(b[i].Half, b[i + 1].Half, t), Mix(b[i].Top, b[i + 1].Top, t), Mix(b[i].Low, b[i + 1].Low, t));
    }

    private static KitMesh Lizard(Species species, int who, int lod, Motion motion, float phase, float stride)
    {
        Reptile f = species switch { Species.Crocodile => Crocodile(who), Species.Monitor => Monitor(who), _ => Iguana(who) };
        Crawl p = species == Species.Crocodile && motion is Motion.Swim or Motion.Lie ? Basking(f, who, motion, phase) : Crawling(species, f, who, motion, phase, stride / f.Scale);
        var g = new Crawler(f, p);
        var m = new BirdMesh(species.ToString()) { Grain = f.Grain, Skin = KitMaterial.Reptile, Frame = Matrix4x4.CreateScale(f.Scale) };

        float[] at = lod switch
        {
            0 => [.. f.Body.Select(b => b.S)],
            1 => [.06f, .35f, .68f, .92f, 1.12f, 1.5f, 1.88f, 2.25f, 2.7f, 3.02f, 3.3f, 3.5f, 3.9f],
            _ => [.06f, .55f, 1, 1.5f, 2, 2.9f, 3.4f]
        };
        int sides = lod == 0 ? 12 : lod == 1 ? 8 : 5;
        uint inside = Rgb(.86f, .66f, .54f);
        m.Loft([.. at.Select(g.Slice)], sides, (r, a) => lod == 0 && at[r] > 3.05f && a > .8f ? inside : f.Coat(at[r], a), r => g.Metres(at[r]), MathF.Tau * Radii(f, 1.5f).Half,
               g.Slice(0).Centre, g.Skull(1, 0, 0), power: f.Square);
        DrawJaw(m, g, lod, inside);
        for (int i = 0; i < 4; i++) DrawLimb(m, g, i, lod);
        if (lod < 2)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var (eye, outward) = g.OnSkin(f.Eye.S, f.Eye.Round, sign);
                if (f.Eye.Knob > 0)
                {
                    Vector3 side = g.SkullAxes.Side * sign, knob = Knob(g, sign);
                    (eye, outward) = (eye + (knob * .08f + side * .64f) * f.Eye.Knob, side + g.SkullAxes.Up * .42f);
                }
                else eye -= outward * (f.Eye.Radius * .15f);
                DrawReptileEye(m, eye, Vector3.Normalize(outward + g.SkullAxes.Along * .22f), g.SkullAxes, f.Eye.Radius, f.Iris, f.Coat(f.Eye.S, f.Eye.Round), lod);
            }
        f.Extra?.Invoke(m, g, lod);
        return m.Mesh;
    }

    /// <summary>Which way the knob of an eye stands up from the skull.</summary>
    private static Vector3 Knob(Crawler g, int sign) => Vector3.Normalize(g.SkullAxes.Up + g.SkullAxes.Side * (sign * .45f));

    private static void DrawJaw(BirdMesh m, Crawler g, int lod, uint inside)
    {
        if (lod == 2) return;
        var jaw = lod == 0 ? g.F.Jaw : [g.F.Jaw[1], g.F.Jaw[g.F.Jaw.Length / 2], g.F.Jaw[^1]];
        var (_, side, up) = g.JawAxes;
        // Its flat upper side is just under the roof of the mouth.
        float under = g.F.Body[^2].Low * .5f;
        BirdSlice[] rows = [.. jaw.Select(j => new BirdSlice(g.Jaw(j.T, 0, -under), side, up, j.Half, under * .12f, j.Low))];
        m.Skin = KitMaterial.Reptile;
        m.Loft(rows, lod == 0 ? 8 : 6, (r, a) => a < .2f && lod == 0 ? inside : g.F.Chin, r => jaw[r].T * g.F.Head, MathF.Tau * jaw[0].Half,
               g.Slice(2.86f).Centre - g.Slice(2.86f).Up * under, g.Jaw(.985f, 0, -under - g.F.Jaw[^1].Low * .3f), power: g.F.Square);
    }

    /// <summary>A small eye with a slit in it.</summary>
    private static void DrawReptileEye(BirdMesh m, Vector3 at, Vector3 outward, (Vector3 Along, Vector3 Side, Vector3 Up) head, float r, uint iris, uint skin, int lod)
    {
        var (ahead, _, up) = head;
        KitMaterial before = m.Skin;
        m.Skin = KitMaterial.Skin;
        if (lod > 0) m.Dome(at, outward, up, r * 1.2f, r, 4, [(1, Black)]);
        else
        {
            uint lid = Tint.Scale(skin, .62f);
            m.Dome(at, outward, up, r * 1.4f, r, 8, [(1, skin), (.74f, lid), (.74f, iris)], rise: [-.9f, .16f, .16f, .50f]);
            m.Dome(at + outward * (r * .36f), outward, up, r * .30f, r * .17f, 6, [(1, Black)], 2.3f);
            Vector3 light = Vector3.Normalize(outward + up * .55f + ahead * .35f);
            m.Dome(at + outward * (r * .34f) + (light - outward * Vector3.Dot(light, outward)) * (r * .5f), light, up, r * .17f, r * .12f, 4, [(1, Glint)]);
        }
        m.Skin = before;
    }

    /// <summary>One leg. The knee stands out to the side and up; the foot is flat, with its toes spread.</summary>
    private static void DrawLimb(BirdMesh m, Crawler g, int which, int lod)
    {
        bool fore = which < 2;
        int sign = which % 2 == 0 ? 1 : -1;
        Limb l = fore ? g.F.Fore : g.F.Rear;
        Tread foot = g.P.Feet[which];
        BirdSlice c = g.Slice(l.S);
        Vector3 root = c.Centre + c.Side * (sign * c.Half * .72f) - c.Up * (c.Bottom * .15f), inner = c.Centre + c.Side * (sign * c.Half * .2f);
        float way = Rad(foot.Way * sign), heel = Rad(foot.Heel);
        Vector3 toes = new(MathF.Sin(way), 0, MathF.Cos(way)), ankle = foot.Ball - toes * (l.Foot * MathF.Cos(heel)) + Vector3.UnitY * (l.Foot * MathF.Sin(heel) + l.Thin * .3f);
        Vector3 bend = foot.Trailing ? new Vector3(sign * .9f, .5f, 0) : new Vector3(sign * .8f, .75f, fore ? -.55f : .55f);
        Vector3 knee = Limbs.Joint(root, ankle, l.Upper, l.Lower, bend), n = Vector3.Normalize(Vector3.Cross(knee - root, ankle - knee));
        uint ink = l.Ink, sole = Tint.Scale(ink, .8f);
        m.Skin = KitMaterial.Reptile;
        if (lod == 2)
        {
            m.Rod([root, knee, foot.Ball - new Vector3(0, foot.Trailing ? 0 : l.Thin * .5f, 0)], [l.Thick, l.Thick * .7f, l.Thin], 3, _ => ink, sharpEnd: false, across: n);
            return;
        }
        if (lod == 1)
        {
            m.Rod([inner, root, knee, ankle], [l.Thick, l.Thick, l.Thick * .72f, l.Thin], 4, _ => ink, across: n);
            m.Rod([ankle - toes * l.Thin, foot.Ball, foot.Ball + toes * l.Toe - new Vector3(0, foot.Trailing ? 0 : l.Thin * .4f, 0)], [l.Thin, l.Thin * 1.5f, 0], 4, _ => ink, sharpEnd: true, flat: .5f);
            return;
        }
        Vector3 Way(float t) => t < 1 ? Vector3.Lerp(root, knee, t) : Vector3.Lerp(knee, ankle, t - 1);
        m.Rod([inner, Way(.05f), Way(.5f), Way(.92f), Way(1.10f), Way(1.4f), Way(1.8f), Way(2.04f), Way(2.08f)],
              [l.Thick * .8f, l.Thick * 1.12f, l.Thick, l.Thick * .72f, l.Thick * .70f, l.Thick * .74f, l.Thin * 1.05f, l.Thin, 0], 6, i => i > 5 ? Tint.Mix(ink, sole, .4f) : ink, sharpEnd: true, across: n, flat: .86f);

        // The hand or foot, and its toes, the ones in the middle longest.
        Vector3 across = new(MathF.Cos(way), 0, -MathF.Sin(way)), palm = foot.Ball + toes * (l.Toe * .12f);
        m.Rod([ankle - toes * (l.Thin * 1.1f), ankle + toes * (l.Thin * .2f), palm, palm + toes * (l.Toe * .16f)], [0, l.Thin * 1.05f, l.Thin * 1.55f, 0], 6, _ => sole, true, true, .58f);
        for (int k = 0; k < l.Toes; k++)
        {
            float u = l.Toes == 1 ? 0 : 2f * k / (l.Toes - 1) - 1, spread = Rad(foot.Trailing ? u * 12 : u * 44 + 6 * sign), length = l.Toe * (1 - .32f * u * u), thick = l.Thin * .42f;
            Vector3 along = toes * MathF.Cos(spread) + across * MathF.Sin(spread), from = foot.Ball + across * (u * l.Thin * 1.0f);
            float low = foot.Trailing ? 0 : foot.Ball.Y - thick * .5f;
            Vector3 mid = from + along * (length * .45f), end = from + along * (length * .80f), tip = from + along * length;
            m.Rod([from, mid - new Vector3(0, low * .3f, 0), end - new Vector3(0, low * .62f, 0), tip - new Vector3(0, low * .95f, 0)], [thick * 1.15f, thick, thick * .7f, 0], 3, i => i >= 2 ? l.Claw : sole, sharpEnd: true);
        }
    }

    /// <summary>A keel or a spine that stands on the skin: four faces that meet in a point.</summary>
    /// <param name="lean">How far back the point is, in shares of its length.</param>
    private static void Spike(BirdMesh m, Vector3 at, Vector3 along, Vector3 up, float length, float width, float height, float lean, uint foot, uint tip)
    {
        Vector3 side = Vector3.Normalize(Vector3.Cross(up, along)), top = at + up * height - along * (lean * length);
        at -= up * (height * .15f + width * .14f);
        Vector3 front = at + along * (length / 2), left = at + side * (width / 2), back = at - along * (length / 2), right = at - side * (width / 2);
        m.Patch(2, 5, [front, left, back, right, front, top, top, top, top, top], (r, c) => new Vector2(c * length / 4, r * height) * m.Grain, (r, _) => r == 0 ? foot : tip, closed: true, pointEnd: true);
    }

    /// <summary>A forked tongue that is out as far as given, and else hidden in the mouth.</summary>
    private static void DrawTongue(BirdMesh m, Vector3 from, Vector3 along, Vector3 side, float length, float thick, uint ink)
    {
        m.Skin = KitMaterial.Skin;
        Vector3 fork = from + along * (length * .62f), sag = Vector3.UnitY * (-.10f * length);
        m.Rod([from, fork + sag * .3f], [thick, thick], 3, _ => ink);
        for (int sign = -1; sign <= 1; sign += 2)
            m.Rod([fork + sag * .3f, from + along * length + side * (sign * .16f * length) + sag], [thick, 0], 3, _ => ink, sharpEnd: true);
    }
}
