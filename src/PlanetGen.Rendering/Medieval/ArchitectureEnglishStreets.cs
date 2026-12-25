// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// How the carpenters and masons on either side of the Channel put a house in a street together: storey by storey, then the roof.
public static partial class Architecture
{
    /// <summary>What the panels of a timber frame are filled with.</summary>
    private enum EnglishTimber
    {
        /// <summary>No frame: a wall of stone, brick, boards or plaster.</summary>
        None,
        /// <summary>Uprights as close together as the gaps between them, which cost the most oak.</summary>
        Studs,
        Braces, Saltires, Panels, Chevrons, Lozenges,
        /// <summary>A little of each, as the carpenter had the wood.</summary>
        Mixed
    }

    /// <summary>The shape of a roof, as the street sees it.</summary>
    private enum EnglishTop
    {
        /// <summary>A gable to the street.</summary>
        Gable,
        /// <summary>The eaves to the street, gables on the party walls.</summary>
        Eaves,
        /// <summary>A gable with its point cut off by a slope.</summary>
        HalfHip,
        Hip,
        /// <summary>Two gables side by side.</summary>
        Twin,
        /// <summary>A gable that goes up in steps above the roof.</summary>
        Stepped,
        /// <summary>A gable of masonry with a coping, a little above the roof.</summary>
        Coped,
        /// <summary>None: the caller builds it.</summary>
        Open
    }

    /// <summary>One storey of a house, from floor to floor.</summary>
    private readonly record struct EnglishStorey(float High, KitMaterial Wall, uint Tint)
    {
        /// <summary>How far its front stands out over the storey below; Side is the same for its free sides.</summary>
        public float Reach { get; init; }
        public float Side { get; init; }
        public EnglishTimber Frame { get; init; }
        /// <summary>Bays between the posts of the front.</summary>
        public int Bays { get; init; } = 3;
    }

    /// <summary>
    /// A house by its storeys. Fill it in, raise it, and hang on it whatever else there is: afterwards it says where its eaves and its ridge are.
    /// </summary>
    private sealed class EnglishHouse
    {
        /// <summary>The walls of the street floor. The front is at Z1.</summary>
        public required float X0, X1, Z0, Z1;
        public required EnglishStorey[] Storeys;
        /// <summary>What each side of each storey has: storey, side, width and height of that wall. A gable's windows belong to the storey under it.</summary>
        public required Func<int, int, float, float, List<Opening>> Holes;
        /// <summary>Whether its sides can be seen. If not they are party walls: blank, and nothing reaches past them.</summary>
        public bool Free;
        /// <summary>A side that has windows although nothing reaches past it, because it looks into a yard: 1 the right, 3 the left, or 0.</summary>
        public int Open;
        /// <summary>Height of its lowest floor, for a house over an arcade.</summary>
        public float Base;
        public EnglishTop Top;
        /// <summary>Height of the roof for each metre of half its span.</summary>
        public float Pitch = 1.2f;
        /// <summary>How far up the gable of a half-hipped roof goes, and how far a hip leans back, for each metre of half the span.</summary>
        public float Clip = 0.45f, Lean = 0.7f;
        public KitMaterial Cover = KitMaterial.RoofTile;
        public uint CoverTint = White, Oak = White, Dressed = White;
        public float Sag, Verge = 0.34f;
        public int Brackets = 4;

        // What came of it.
        public float Eaves, Rise, Front, Left, Right;
        /// <summary>Height of each floor, and the front of each storey.</summary>
        public float[] Foot = [], Face = [];
        public float Ridge => Eaves + Rise;
        public float Middle => (Front + Z0) / 2;
        /// <summary>Whether the ridge runs along the street. That of a hipped roof runs the longer way.</summary>
        public bool Across => Top == EnglishTop.Eaves || Top == EnglishTop.Hip && Right - Left > Front - Z0;
        /// <summary>How steep the slope is that falls to the street, or to the sides where a gable faces it.</summary>
        public float Slope => Rise / ((Across ? Front - Z0 : Top == EnglishTop.Twin ? (Right - Left) / 2 : Right - Left) / 2);

        public void Raise(Mason m)
        {
            int n = Storeys.Length;
            Foot = new float[n];
            Face = new float[n];
            var sides = new float[n];
            float y = Base, z = Z1, o = 0;
            for (int k = 0; k < n; k++)
            {
                Foot[k] = y;
                y += Storeys[k].High;
                Face[k] = z += Storeys[k].Reach;
                sides[k] = o += Free ? Storeys[k].Side : 0;
            }
            (Eaves, Front, Left, Right) = (y, z, X0 - o, X1 + o);
            float across = Right - Left, along = Front - Z0;
            Rise = Pitch * (Top == EnglishTop.Twin ? across / 2 : Across ? along : across) / 2;
            if (Top == EnglishTop.Open) Rise = 0;

            if (m.Far) Lumps(m, sides);
            List<Opening> under = [];
            for (int k = 0; k < n; k++)
            {
                EnglishStorey s = Storeys[k];
                float x0 = X0 - sides[k], x1 = X1 + sides[k], front = Face[k], foot = Foot[k], before = k == 0 ? front : Face[k - 1], was = k == 0 ? 0 : sides[k - 1];
                bool last = k == n - 1, framed = s.Frame != EnglishTimber.None;
                if (!m.Far && k > 0)
                {
                    Jetty(m, x0 + (Free ? 0.03f : 0.012f), x1 - (Free ? 0.03f : 0.012f), before, front, foot, Oak, 0);
                    for (int i = 0; i < Brackets && m.Near && front - before > 0.1f; i++)
                    {
                        // None before a door or an arch.
                        float x = x0 + 0.158f + (x1 - x0 - 0.316f) * i / Math.Max(1, Brackets - 1), middle = (X0 + X1) / 2;
                        if (under.Exists(o => o.Top + o.Frame > foot - Foot[k - 1] - 0.9f && MathF.Abs(x - middle - o.X) < o.W / 2 + 0.08f)) continue;
                        m.Beam(KitMaterial.Timber, Times(Oak, 0.92f), new(x, foot - 0.85f, before - 0.045f), new(x, foot - 0.13f, front - 0.07f), 0.11f, 0.13f, false);
                    }
                    // The beam that carries the storey; on a framed one it is the sill of the frame.
                    if (!framed && front - before > 0.1f) m.Slab(Facade.Around(0, x0, x1, Z0, front, foot), KitMaterial.Timber, Oak, 0.004f - (x1 - x0) / 2, (x1 - x0) / 2 - 0.004f, 0.004f, 0.2f, 0.06f);
                    if (sides[k] - was > 0.02f)
                    {
                        foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        {
                            float a = t > 0 ? X1 + was - 0.05f : x0, b = t > 0 ? x1 : X0 - was + 0.05f;
                            m.Quad(KitMaterial.Planks, Times(Oak, 0.8f), new(a, foot, Z0), new(b, foot, Z0), new(b, foot, before - 0.052f), new(a, foot, before - 0.052f), Vector3.UnitX);
                        }
                    }
                }
                for (int side = 0; side < 4; side++)
                {
                    float wide = side % 2 == 0 ? x1 - x0 : front - Z0;
                    bool blank = !Free && side % 2 == 1 && side != Open;
                    List<Opening> holes = blank ? [] : Holes(k, side, wide, s.High);
                    if (side == 0) under = holes;
                    if (m.Far)
                    {
                        // Lamps hang where they hang on the finer models; what is still drawn has to clear the simpler wall.
                        EnglishFar(m, Facade.Around(side, x0, x1, Z0, front, foot), holes, side == 0 ? _shown[k] - front : 0);
                        continue;
                    }
                    Facade f = Facade.Around(side, x0, x1, Z0, front, foot);
                    bool pointed = side % 2 == (Across ? 1 : 0) && Top is not (EnglishTop.Twin or EnglishTop.Hip or EnglishTop.Open);
                    float gable = last && pointed ? Rise : 0;
                    bool clipped = gable > 0 && Top == EnglishTop.HalfHip;
                    if (clipped)
                    {
                        float half = wide / 2, c = half * (1 - Clip), up = s.High + gable * Clip;
                        m.Wall(f, [new(-half, 0), new(half, 0), new(half, s.High), new(c, up), new(-c, up), new(-half, s.High)], holes, s.Wall, s.Tint, false);
                    }
                    else if (gable > 0) m.Gable(f, wide, s.High, gable, holes, s.Wall, s.Tint);
                    else m.Wall(f, wide, s.High, last && Top == EnglishTop.Twin && side == 0 ? holes.FindAll(h => h.Y < s.High) : holes, s.Wall, s.Tint, !blank && (last || (side % 2 == 0 ? Storeys[k + 1].Reach : Storeys[k + 1].Side) > 0));
                    if (last && Top == EnglishTop.Twin && side % 2 == 0)
                        foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        {
                            var g = new Facade(f.At(t * wide / 4, s.High), f.Right);
                            m.Wall(g, [new(-wide / 4, 0), new(wide / 4, 0), new(0, Rise)], side == 2 ? [] : holes.FindAll(h => h.Y >= s.High && h.X * t > 0).ConvertAll(h => h with { X = h.X - t * wide / 4, Y = h.Y - s.High }), s.Wall, s.Tint, false);
                            if (framed) EnglishRafters(m, g, wide / 2, 0, Rise, 1, s.Frame, Oak, holes.FindAll(h => h.Y >= s.High && h.X * t > 0).ConvertAll(h => h with { X = h.X - t * wide / 4, Y = h.Y - s.High }), side == 2);
                        }
                    if (!framed) continue;
                    // Of a party wall only what stands above the neighbour's roof is worth a line.
                    if (blank && (foot < 5 || m.Middle && !last) || m.Middle && side == 2 && foot > 5) continue;
                    int bays = m.Middle && (side == 2 || side == Open) ? side == 2 ? Math.Min(2, s.Bays) : 1 : side % 2 == 0 ? s.Bays : Math.Max(2, (int)MathF.Round(wide / 2.6f));
                    EnglishTimbers(m, f, wide, s.High, holes, bays, side == 0 || side == Open || side % 2 == 1 && Free ? s.Frame : EnglishTimber.Braces, Oak, !Free, side == 2 || blank, side == 0);
                    if (gable > 0) EnglishRafters(m, f, wide, s.High, gable, clipped ? Clip : 1, side == 0 ? s.Frame : EnglishTimber.Braces, Oak, holes, side == 2 || blank);
                }
                if (framed && Free) CornerPosts(m, x0, x1, Z0, front, foot, s.High, Oak);
            }
            Cap(m);
        }

        private float[] _shown = [];

        /// <summary>From far off storeys of one kind are one block, as far out as the highest of them.</summary>
        private void Lumps(Mason m, float[] sides)
        {
            int n = Storeys.Length;
            _shown = new float[n];
            for (int k = 0; k < n;)
            {
                int end = k + 1;
                while (end < n && Storeys[end].Wall == Storeys[k].Wall && Storeys[end].Tint == Storeys[k].Tint) end++;
                EnglishStorey s = Storeys[k];
                float x0 = X0 - sides[end - 1], x1 = X1 + sides[end - 1], front = Face[end - 1], foot = Foot[k], high = (end == n ? Eaves : Foot[end]) - foot;
                for (int i = k; i < end; i++) _shown[i] = front;
                uint tint = s.Frame == EnglishTimber.None ? s.Tint : Distant(s.Tint, Oak);
                for (int side = 0; side < 4; side++)
                    m.Wall(Facade.Around(side, x0, x1, Z0, front, foot), side % 2 == 0 ? x1 - x0 : front - Z0, high, [], s.Wall, side % 2 == 1 && !Free ? s.Tint : tint, false);
                float under = k > 0 ? _shown[k - 1] : Base > 0 ? Z1 : front, from = k > 0 ? Z0 : Z1;
                if (front - under > 0.05f)
                    m.Quad(KitMaterial.Planks, Times(Oak, 0.8f), new(x0, foot, from), new(x1, foot, from), new(x1, foot, front), new(x0, foot, front), Vector3.UnitX);
                k = end;
            }
        }

        private void Cap(Mason m)
        {
            EnglishStorey s = Storeys[^1];
            bool thatch = Cover == KitMaterial.Thatch;
            uint gable = m.Far && s.Frame != EnglishTimber.None ? Distant(s.Tint, Oak) : s.Tint;
            float past = Free ? thatch ? 0.4f : 0.26f : 0.03f, cx = (Left + Right) / 2, span = Right - Left;
            var plan = new RoofPlan(span, Z0, Front, Eaves, Rise)
            {
                Material = Cover, Tint = CoverTint, EdgeTint = Oak, GableMaterial = s.Wall, GableTint = gable, Sag = Sag, Eave = past, VergeFront = Verge, VergeBack = 0.2f,
                Thick = thatch ? 0.3f : 0.1f, Undercut = thatch && Free ? 0.12f : 0, Along = Sag == 0 ? 1 : 4, Up = thatch ? 3 : 1, Kick = thatch && Free ? 0.08f : 0
            };
            switch (Top)
            {
                case EnglishTop.Eaves:
                    using (m.At(cx, 0, Middle, QuarterTurn))
                        m.Roof(plan with { Span = Front - Z0, Back = -span / 2, Front = span / 2, Eave = thatch ? 0.45f : 0.36f, Undercut = thatch ? 0.14f : 0, VergeFront = past, VergeBack = past, Kick = thatch ? 0.1f : Sag == 0 ? 0 : 0.06f, Up = thatch ? 3 : Sag == 0 ? 1 : 2 });
                    break;
                case EnglishTop.Gable:
                    using (m.At(cx, 0, 0)) m.Roof(plan);
                    break;
                case EnglishTop.Twin:
                    // They meet in the gutter, one a finger higher so that neither fights for the overlap.
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        using (m.At(cx + t * span / 4, t * 0.006f, t * 0.004f)) m.Roof(plan with { Span = span / 2, Eave = 0.03f, Kick = 0, Undercut = 0 });
                    break;
                case EnglishTop.Hip or EnglishTop.HalfHip:
                    if (Across)
                    {
                        using (m.At(cx, 0, Middle, QuarterTurn)) EnglishHipped(m, Cover, CoverTint, Oak, Front - Z0, -span / 2, span / 2, Eaves, Rise, thatch ? 0.45f : 0.34f, past, 0, Lean * (Front - Z0) / 2, thatch ? 0.32f : 0.1f, s.Wall, gable);
                        break;
                    }
                    using (m.At(cx, 0, 0)) EnglishHipped(m, Cover, CoverTint, Oak, span, Z0, Front, Eaves, Rise, past, Verge, Top == EnglishTop.Hip ? 0 : Clip, Lean * span / 2, thatch ? 0.32f : 0.1f, s.Wall, gable);
                    break;
                case EnglishTop.Stepped or EnglishTop.Coped:
                {
                    const float thick = 0.4f;
                    bool steps = Top == EnglishTop.Stepped;
                    using (m.At(cx, 0, 0)) m.Roof(plan with { VergeFront = 0, VergeBack = 0, Front = m.Far ? Front : Front - thick / 2, Back = m.Far ? Z0 : Z0 + thick / 2, Along = 1, Up = 1, Sag = 0 });
                    foreach (int t in (ReadOnlySpan<int>)[1, -1])
                        using (m.At(cx, 0, t > 0 ? Front : Z0, t > 0 ? 0 : MathF.PI))
                        {
                            if (steps && (t > 0 || !m.Far)) StepGable(m, span, Eaves, Rise, span > 6 ? 6 : 5, thick, s.Wall, s.Tint, Dressed);
                            else if (!steps) EnglishCopings(m, span, Eaves, Rise, thick, s.Wall, s.Tint, Dressed, !Free);
                        }
                    break;
                }
            }
        }

        /// <summary>Where a chimney can stand: a spot by parts of the width and of the depth, both from -1 to 1, and the height of the roof there.</summary>
        public (float X, float Z, float Y) Spot(float u, float v)
        {
            float x = (Left + Right) / 2 + u * (Right - Left) / 2, z = Middle + v * (Front - Z0) / 2;
            if (Top == EnglishTop.Hip)
            {
                // Clear of the slopes at the ends, or it would have to be as tall as the house.
                if (Across) (x, u) = ((Left + Right) / 2 + u * Math.Max(0.4f, (Right - Left) / 2 - Lean * (Front - Z0) / 2), 0);
                else (z, v) = (Middle + v * Math.Max(0.4f, (Front - Z0) / 2 - Lean * (Right - Left) / 2), 0);
            }
            float down = Across ? MathF.Abs(v) : Top == EnglishTop.Twin ? MathF.Abs(2 * MathF.Abs(u) - 1) : MathF.Abs(u);
            return (x, z, Eaves + Rise * (1 - down));
        }

        /// <summary>A chimney through the roof, so high above the ridge.</summary>
        public void Stack(Mason m, float u, float v, float over, float w, float d, KitMaterial material, uint tint)
        {
            var (x, z, y) = Spot(u, v);
            // Against a party wall its whole breadth stays on this side of it, cap and all.
            if (!Free) x = Math.Clamp(x, Left + w / 2 + 0.1f, Right - w / 2 - 0.1f);
            Chimney(m, x, z, y - 0.9f - Slope * (Across ? d : w) / 2, Ridge + over, w, d, material, tint);
        }
    }

    /// <summary>What is left of openings on a far wall: their lamps, and the largest as dark patches.</summary>
    /// <param name="proud">How far the simpler wall stands before the true one.</param>
    private static void EnglishFar(Mason m, in Facade f, List<Opening> holes, float proud = 0)
    {
        foreach (Opening o in holes)
        {
            if (o.Fill == Fill.Glass) m.Anchor("window", f.At(o.X, o.Y + o.H / 2, 0.02f), f.Out);
            if (o.Fill == Fill.Door) m.Anchor("door", f.At(o.X, o.Y, 0.02f), f.Out);
            if (!o.Landmark || o.Fill == Fill.Open) continue;
            var (leaf, tint) = o.Fill switch { Fill.Glass => (KitMaterial.Glass, White), Fill.Dark => (KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f)), _ => (KitMaterial.Planks, Times(o.Tint, 0.8f)) };
            float z = proud + 0.018f;
            m.Quad(leaf, tint, f.At(o.Left, o.Y, z), f.At(o.Right, o.Y, z), f.At(o.Right, o.Top, z), f.At(o.Left, o.Top, z));
        }
    }

    // ---- Timbers ----------------------------------------------------------------------------------

    /// <summary>The timber frame on the face of one storey, cut round its openings.</summary>
    /// <param name="corners">Whether to draw the posts at the ends, for a house whose sides are blank.</param>
    /// <param name="flat">Draw the timbers as flat bands, for the sides nobody walks past.</param>
    /// <param name="fine">Whether this is the front, where every stick is worth its thickness.</param>
    private static void EnglishTimbers(Mason m, in Facade f, float w, float h, IReadOnlyList<Opening> openings, int bays, EnglishTimber pattern, uint oak, bool corners, bool flat = false, bool fine = true)
    {
        if (m.Far || pattern == EnglishTimber.None) return;
        Facade face = f;
        float half = w / 2, low = 0.22f, high = h - 0.2f;
        List<Opening> holes = openings.Where(o => o.Y < h).OrderBy(o => o.Y).ToList();
        // So high up nobody sees how thick the small ones are.
        bool thin = flat || !fine || m.Middle || f.Origin.Y > 5;
        void Strip(float x0, float y0, float x1, float y1, float width, float proud, bool ends = false) => m.Bar(face, oak, x0, y0, x1, y1, width, m.Middle ? proud * 0.4f : flat ? proud * 0.48f : proud, ends, KitMaterial.Timber, width < 0.16f ? thin : flat);
        // An upright stops at the frame of a window and goes on above it.
        void Upright(float x, float width, float proud)
        {
            float y = low;
            foreach (Opening o in holes)
            {
                if (x + width / 2 < o.Left - 0.1f || x - width / 2 > o.Right + 0.1f) continue;
                if (o.Y - 0.1f - y > 0.15f) Strip(x, y, x, o.Y - 0.1f, width, proud);
                y = Math.Max(y, o.Top + 0.1f);
            }
            if (high - y > 0.15f) Strip(x, y, x, high, width, proud);
        }

        // A sill beam cannot run through a door.
        float left = -half + 0.004f;
        foreach (Opening o in holes.Where(o => o.Y < 0.2f).OrderBy(o => o.X)) { if (o.Left - o.Frame - left > 0.1f) Strip(left, 0.11f, o.Left - o.Frame, 0.11f, 0.22f, 0.068f, corners); left = o.Right + o.Frame; }
        if (half - left > 0.1f) Strip(left, 0.11f, half - 0.004f, 0.11f, 0.22f, 0.068f, corners);
        Strip(0.004f - half, h - 0.1f, half - 0.004f, h - 0.1f, 0.2f, 0.075f, corners);
        for (int i = 0; i <= bays; i++)
        {
            bool end = i == 0 || i == bays;
            if (end && !corners) continue;
            float x = Math.Clamp(-half + w * i / bays, -half + 0.104f, half - 0.104f);
            if (!end) { Upright(x, 0.18f, 0.06f); continue; }
            bool sheet = m.Middle || flat;
            Strip(x, sheet ? 0 : low, x, sheet ? h : high, 0.2f, 0.082f);
            if (!sheet) continue;
            const float deep = 0.0197f;
            // The end of a row is seen from the side, where a board that floats before the wall would show it.
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                if (t < 0 != (i == 0)) continue;
                Vector3 a = f.At(x + t * 0.1f, 0), b = f.At(x + t * 0.1f, 0, deep), c = f.At(x + t * 0.1f, h, deep), d = f.At(x + t * 0.1f, h);
                if (t < 0) m.Quad(KitMaterial.Timber, oak, a, b, c, d); else m.Quad(KitMaterial.Timber, oak, b, a, d, c);
            }
        }
        if (pattern == EnglishTimber.Studs)
        {
            float step = flat || m.Middle && (!fine || f.Origin.Y > 4) ? 0.95f : m.Middle ? 0.72f : 0.46f;
            for (int i = 0; i < bays; i++)
            {
                float a = -half + w * i / bays, wide = w / bays;
                int studs = Math.Max(1, (int)MathF.Round(wide / step) - 1);
                for (int k = 1; k <= studs; k++) Upright(a + wide * k / (studs + 1), 0.15f, 0.039f);
            }
        }
        for (int i = 0; i < bays; i++)
        {
            float x0 = -half + w * i / bays + 0.09f, x1 = -half + w * (i + 1) / bays - 0.09f;
            Opening? window = null;
            foreach (Opening o in holes) if (o.Left < x1 - 0.05f && o.Right > x0 + 0.05f) window = o;
            EnglishTimber look = pattern == EnglishTimber.Mixed ? (EnglishTimber)(2 + m.Trim.NextInt(4)) : pattern;
            // Nobody but the neighbour's hens sees the back; a brace or two will do for it.
            if (m.Middle && (flat || f.Origin.Y > 5.5f) && window != null) continue;
            if (window is { } hole)
            {
                if (hole.Top < h - 0.5f) Strip(x0, hole.Top + 0.17f, x1, hole.Top + 0.17f, 0.13f, 0.052f);
                if (hole.Y < 0.5f) continue;
                Strip(x0, hole.Y - 0.18f, x1, hole.Y - 0.18f, 0.14f, 0.053f);
                if (look != EnglishTimber.Studs && (m.Near || hole.Y > 0.75f)) Panel(x0, x1, low, hole.Y - 0.25f, look);
                continue;
            }
            if (look == EnglishTimber.Studs) continue;
            float waist = h * 0.52f;
            Strip(x0, waist, x1, waist, 0.15f, 0.05f);
            if (look == EnglishTimber.Braces)
            {
                // One long brace, leaning towards the nearer corner of the house.
                bool out0 = (x0 + x1) / 2 < 0;
                Strip(out0 ? x0 : x1, high - 0.2f, out0 ? x1 : x0, low + 0.02f, 0.15f, 0.042f);
                continue;
            }
            Panel(x0, x1, low, waist - 0.07f, look);
            Panel(x0, x1, waist + 0.07f, high, look == EnglishTimber.Saltires ? EnglishTimber.Braces : look);
        }

        void Panel(float x0, float x1, float y0, float y1, EnglishTimber look)
        {
            if (y1 - y0 < 0.25f || flat || m.Middle && (!fine || face.Origin.Y > 5.5f)) return;
            float mid = (x0 + x1) / 2, wide = x1 - x0, tall = y1 - y0;
            // A brace in a long low panel would lie almost flat and hold nothing up.
            if (wide > 2.4f * tall && look != EnglishTimber.Panels)
            {
                Strip(mid, y0, mid, y1, 0.14f, 0.045f);
                Panel(x0, mid - 0.07f, y0, y1, look);
                Panel(mid + 0.07f, x1, y0, y1, look);
                return;
            }
            const float i = 0.05f;
            switch (look)
            {
                case EnglishTimber.Braces: Strip(mid < 0 ? x0 + i : x1 - i, y1 - 0.02f, mid < 0 ? x1 - i : x0 + i, y0 + 0.02f, 0.12f, 0.038f); break;
                case EnglishTimber.Saltires:
                    Strip(x0 + i, y0 + 0.02f, x1 - i, y1 - 0.02f, 0.12f, 0.038f);
                    Strip(x0 + i, y1 - 0.02f, x1 - i, y0 + 0.02f, 0.12f, 0.031f);
                    break;
                case EnglishTimber.Panels:
                {
                    int cells = Math.Max(1, (int)MathF.Round(wide / (m.Near ? 0.75f : 1.2f)));
                    for (int k = 1; k < cells; k++) Strip(x0 + wide * k / cells, y0, x0 + wide * k / cells, y1, 0.13f, 0.04f);
                    break;
                }
                case EnglishTimber.Chevrons:
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        for (int k = 0; k < (m.Near && tall > 0.7f ? 2 : 1); k++)
                        {
                            float foot = y0 + tall * 0.45f * k, half = wide / 2 - i;
                            Strip(mid + t * half, foot + 0.05f, mid + t * 0.03f, Math.Min(y1 - 0.02f, foot + tall * 0.5f), 0.12f, 0.038f + 0.005f * t);
                        }
                    break;
                case EnglishTimber.Lozenges:
                {
                    if (m.Middle) { Strip(x0 + i, y0 + 0.02f, x1 - i, y1 - 0.02f, 0.13f, 0.038f); Strip(x0 + i, y1 - 0.02f, x1 - i, y0 + 0.02f, 0.13f, 0.031f); break; }
                    float cy = (y0 + y1) / 2, a = wide / 2 - i, b = tall / 2 - 0.02f;
                    Strip(mid - a, cy, mid, cy + b, 0.12f, 0.038f);
                    Strip(mid, cy + b, mid + a, cy, 0.12f, 0.031f);
                    Strip(mid + a, cy, mid, cy - b, 0.12f, 0.038f);
                    Strip(mid, cy - b, mid - a, cy, 0.12f, 0.031f);
                    break;
                }
            }
        }
    }

    /// <summary>The timbers of a gable: rafters, a collar, and what stands between them, cut round the attic window.</summary>
    /// <param name="clip">How far up the gable goes before a slope cuts it off; 1 for one with a point.</param>
    private static void EnglishRafters(Mason m, in Facade f, float w, float h, float rise, float clip, EnglishTimber pattern, uint oak, IReadOnlyList<Opening> openings, bool flat = false)
    {
        if (m.Far) return;
        Facade face = f;
        float half = w / 2, slope = rise / half, slant = 0.1f * MathF.Sqrt(1 + slope * slope), top = h + rise * clip;
        void Strip(float x0, float y0, float x1, float y1, float width, float proud) => m.Bar(face, oak, x0, y0, x1, y1, width, proud, false, KitMaterial.Timber, flat);
        float Line(float x) => Math.Min(clip < 1 ? top - 0.2f : 1e9f, h + rise * (1 - MathF.Abs(x) / half) - 2 * slant);
        float end = Math.Max(0.03f, half * (1 - clip) + 0.05f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            Strip(s * (half - 0.13f), h - slant + 0.13f * slope, s * end, h + rise * (1 - end / half) - slant, 0.19f, s > 0 ? 0.064f : 0.069f);
        if (clip < 1) Strip(-half * (1 - clip), top - 0.1f, half * (1 - clip), top - 0.1f, 0.2f, 0.074f);
        List<Opening> holes = openings.Where(o => o.Top > h + 0.1f).OrderBy(o => o.Y).ToList();
        void Upright(float x, float width, float proud, float from)
        {
            float y = from, to = Line(x);
            foreach (Opening o in holes)
            {
                if (x + width / 2 < o.Left - 0.1f || x - width / 2 > o.Right + 0.1f) continue;
                if (o.Y - 0.1f - y > 0.15f) Strip(x, y, x, o.Y - 0.1f, width, proud);
                y = Math.Max(y, o.Top + 0.1f);
            }
            if (to - y > 0.15f) Strip(x, y, x, to, width, proud);
        }
        if (pattern == EnglishTimber.Studs && !flat)
        {
            int studs = Math.Max(2, (int)MathF.Round(half / 0.46f));
            for (int k = 0; k < studs; k++)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (k > 0 || s > 0) Upright(s * half * k / studs, 0.15f, 0.039f, h);
            return;
        }
        float collar = Math.Min(h + rise * 0.56f, top - 0.7f);
        if (holes.Count > 0) collar = Math.Max(collar, holes.Max(o => o.Top) + 0.17f);
        float reach = half * (1 - (collar - h) / rise) - 0.12f;
        if (reach > 0.25f && collar < top - 0.3f) Strip(-reach, collar, reach, collar, 0.16f, 0.055f);
        else collar = 1e9f;
        if (holes.Count == 0) Upright(0, 0.16f, 0.05f, h);
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float at = half * (rise > 3.2f ? 0.36f : 0.45f);
            Upright(s * at, 0.15f, 0.051f, h);
            if (flat) continue;
            // From the foot of the post out to the rafter.
            float x = at + (half - at) * 0.62f;
            if (pattern is EnglishTimber.Saltires or EnglishTimber.Lozenges or EnglishTimber.Chevrons or EnglishTimber.Mixed) Strip(s * (at + 0.08f), h + 0.06f, s * (at + (half - at) * 0.34f), Line(at + (half - at) * 0.34f) + slant * 0.5f, 0.13f, 0.04f);
            else if (Line(x) - h > 0.3f) Upright(s * x, 0.14f, 0.044f, h);
            if (collar < 1e6f && reach > 0.7f) Strip(s * reach * 0.85f, collar + 0.08f, s * 0.06f, Math.Min(Line(0) + 0.05f, collar + reach * 1.1f), 0.12f, 0.041f + 0.004f * s);
        }
    }

    // ---- Roofs ------------------------------------------------------------------------------------

    /// <summary>
    /// A ridged roof whose ends are cut off by slopes of their own, from the eaves up or only at the point. The ridge runs along local z.
    /// </summary>
    /// <param name="eave">How far it reaches past the side walls; <paramref name="verge"/> is the same for the ends.</param>
    /// <param name="clip">How far up the gables go under it, 0 for none.</param>
    /// <param name="lean">How far the ridge would end behind the wall if there were no gable.</param>
    private static void EnglishHipped(Mason m, KitMaterial material, uint tint, uint edge, float span, float back, float front, float top, float rise, float eave, float verge, float clip, float lean,
                                      float thick, KitMaterial gable, uint gableTint)
    {
        float half = span / 2, slope = rise / half, run = Math.Min(lean * (1 - clip), (front - back) / 2 - 0.05f), steep = rise * (1 - clip) / run, peak = top + rise - 0.01f;
        float lift = m.Far ? 0.02f : thick * MathF.Sqrt(1 + slope * slope), low = top - eave * slope - 0.01f, wide = half + eave;
        // On a full hip all four eaves are level, unless the sides have none.
        float need = eave * slope / steep;
        if (clip == 0 && eave > 0.1f) verge = need;
        if (m.Far) (verge, low, wide, lift) = (0.02f, top - 0.02f, half + 0.02f, 0);
        float foot = m.Far && clip == 0 ? low : top + rise * clip - verge * steep - 0.01f, at = clip > 0 ? half * (1 - (foot - top) / rise) : wide;
        Vector3 up = new(0, lift, 0);
        Vector3 P(int sx, int sz, float x, float y, float z) => new(sx * x, y, sz > 0 ? front + z : back - z);
        bool corner = clip == 0 && verge > need + 0.01f && !m.Far;
        float joint = corner ? need : verge;
        void Face(KitMaterial mat, uint colour, Vector3 grain, params Vector3[] p)
        {
            var over = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) over[i] = p[i] + up;
            m.Poly(mat, colour, over, grain);
            if (m.Far) return;
            Array.Reverse(p);
            m.Poly(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), p, grain with { Y = -grain.Y });
        }
        Vector3 near = P(0, 1, 0, peak, -run), far = P(0, -1, 0, peak, -run);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 a = P(s, 1, wide, low, joint), b = P(s, -1, wide, low, joint), c = P(s, -1, at, foot, verge), d = P(s, 1, at, foot, verge);
            Vector3[] side = clip > 0 ? [a, b, c, far, near, d] : [a, b, far, near];
            if (s < 0) Array.Reverse(side);
            Face(material, tint, new(-s, slope, 0), side);
            // The end this way round is the front for the right hand and the back for the left.
            Vector3 l = P(-s, s, at, foot, verge), r = P(s, s, at, foot, verge), ridge = s > 0 ? near : far;
            Vector3[] end = corner ? [l, r, P(s, s, wide, low, joint), ridge, P(-s, s, wide, low, joint)] : [l, r, ridge];
            Face(material, tint, new(0, steep, -s), end);
        }
        if (m.Far)
        {
            for (int s = 1; s >= -1 && clip > 0; s -= 2)
                m.Poly(gable, gableTint, [P(-s, s, wide, low, verge), P(s, s, wide, low, verge), P(s, s, at, foot, verge), P(-s, s, at, foot, verge)]);
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), new(-wide, low, back - verge), new(wide, low, back - verge), new(wide, low, front + verge), new(-wide, low, front + verge));
            return;
        }
        // All the way round the edge.
        var rim = new List<Vector3> { P(1, -1, wide, low, joint), P(1, 1, wide, low, joint) };
        if (clip > 0 || corner) { rim.Add(P(1, 1, at, foot, verge)); rim.Add(P(-1, 1, at, foot, verge)); }
        rim.Add(P(-1, 1, wide, low, joint));
        rim.Add(P(-1, -1, wide, low, joint));
        if (clip > 0 || corner) { rim.Add(P(-1, -1, at, foot, verge)); rim.Add(P(1, -1, at, foot, verge)); }
        bool thatch = material == KitMaterial.Thatch;
        for (int i = 0; i < rim.Count; i++)
        {
            Vector3 a = rim[i], b = rim[(i + 1) % rim.Count];
            m.Quad(thatch ? KitMaterial.Thatch : KitMaterial.Timber, thatch ? Times(tint, 0.72f) : edge, b, a, a + up, b + up, thatch ? default : b - a);
        }
        if (!m.Near) return;
        uint cap = Times(tint, 0.86f);
        float w = thatch ? 0.7f : 0.2f, t = thatch ? 0.16f : 0.1f;
        m.Beam(material, cap, near + up + new Vector3(0, 0, 0.05f), far + up - new Vector3(0, 0, 0.05f), w, t);
        if (thatch) return;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
            foreach (int e in (ReadOnlySpan<int>)[1, -1])
                m.Beam(material, cap, (corner ? P(s, e, wide, low, joint) : P(s, e, at, foot, verge)) + up, (e > 0 ? near : far) + up, 0.15f, 0.09f);
    }

    /// <summary>The coping of a masonry gable whose plane is z = 0 of the local frame, facing +z: a parapet that follows the slope, a foot stone at each end and a finial.</summary>
    /// <param name="tight">Whether the foot stones have to stay within the width.</param>
    private static void EnglishCopings(Mason m, float width, float wallTop, float rise, float thick, KitMaterial wall, uint tint, uint cap, bool tight)
    {
        if (m.Far) return;
        float half = width / 2, up = 0.42f;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 a = new(s * half, wallTop, 0), b = new(0, wallTop + rise, 0), h = new(0, up, 0), back = new(0, 0, -thick);
            void Turn(KitMaterial mat, uint colour, Vector3 p, Vector3 q, Vector3 r, Vector3 t, Vector3 grain = default) { if (s > 0) m.Quad(mat, colour, p, q, r, t, grain); else m.Quad(mat, colour, t, r, q, p, grain); }
            Turn(wall, tint, a, a + h, b + h, b);
            Turn(wall, tint, b + back, b + h + back, a + h + back, a + back);
            Turn(wall, tint, a, a + back, a + back + h, a + h);
            Turn(KitMaterial.Ashlar, cap, a + h, a + h + back, b + h + back, b + h, b - a);
            if (!m.Near) continue;
            Vector3 lift = new(0, up + 0.05f, -thick / 2), foot = new(s * (half - (tight ? 0.24f : 0.02f)), 0, 0);
            m.Beam(KitMaterial.Ashlar, cap, foot + new Vector3(0, wallTop + (half - MathF.Abs(foot.X)) * rise / half, 0) + lift, b + lift, thick + 0.12f - 0.006f * s, 0.12f - 0.004f * s, true);
        }
        if (m.Near) m.Lathe(KitMaterial.Ashlar, cap, 0, -thick / 2, 4, [new(0.16f, wallTop + rise + up), new(0.16f, wallTop + rise + up + 0.35f), new(0.24f, wallTop + rise + up + 0.42f), new(0.02f, wallTop + rise + up + 0.85f)], false, 0.5f);
    }

    /// <summary>What a window in a roof is like.</summary>
    private enum EnglishLucam
    {
        Gabled,
        /// <summary>Under a slope that is only a little flatter than the big one.</summary>
        Shed,
        /// <summary>Under a little roof with three slopes.</summary>
        Hipped,
        /// <summary>A gabled one with a door, a beam and a rope to hoist by.</summary>
        Hoist
    }

    /// <summary>A window that stands on a roof which falls towards +z, or that goes on up from the wall under it.</summary>
    /// <param name="foot">Height of the roof's surface where its face stands.</param>
    /// <param name="slope">How steep the big roof is.</param>
    /// <param name="cheek">What its sides are hung with.</param>
    /// <param name="frame">The timbers of its face, if it is wide enough for some.</param>
    /// <param name="shown">Whether it is still drawn on the far model.</param>
    private static void EnglishDormer(Mason m, float x, float front, float foot, float slope, float w, float h, float rise, EnglishLucam kind, KitMaterial wall, uint tint, uint oak,
                                      KitMaterial cover, uint coverTint, Opening? like = null, EnglishTimber frame = EnglishTimber.None, bool shown = false)
    {
        bool hoist = kind == EnglishLucam.Hoist;
        Opening window = like ?? (hoist ? new Opening(0, 0.12f, Math.Min(1.1f, w - 0.5f), h - 0.2f, Head.Flat, Fill.Door) { Tint = Times(oak, 0.9f), FrameTint = oak, Frame = 0.09f, Depth = 0.1f }
                                        : new Opening(0, 0.34f, w - 0.46f, h - (kind == EnglishLucam.Hipped ? 0.54f : 0.46f)) { FrameTint = oak, Frame = 0.08f, Depth = 0.1f, Uprights = w > 1.5f ? 2 : 1, Levels = 1 });
        // A hatch in a roof is not a way in.
        if (window.Fill == Fill.Door) window = window with { Fill = Fill.Boards };
        using var _ = m.At(x, foot - 0.1f, front);
        var f = new Facade(Vector3.Zero, Vector3.UnitX);
        if (m.Far)
        {
            EnglishFar(m, f, [window]);
            if (!shown) return;
        }
        float hw = w / 2;
        if (kind == EnglishLucam.Shed)
        {
            float flat = slope * 0.36f, deep = h / (slope - flat) + 0.15f, up = h + deep * flat, o = m.Far ? 0 : 0.14f, t = m.Far ? 0 : 0.07f;
            m.Wall(f, w, h, m.Far ? [] : [window], wall, tint);
            m.Wall(Facade.Around(1, -hw, hw, -deep, 0), [new(-deep / 2, 0), new(deep / 2, 0), new(deep / 2, up), new(-deep / 2, h)], [], wall, Times(tint, 0.95f), false);
            m.Wall(Facade.Around(3, -hw, hw, -deep, 0), [new(-deep / 2, 0), new(deep / 2, 0), new(deep / 2, h), new(-deep / 2, up)], [], wall, Times(tint, 0.95f), false);
            Vector3 P(float sx, float z, float add) => new(sx * (hw + o), h - z * flat + add, z);
            Vector3 grain = new(0, flat, -1);
            m.Quad(cover, coverTint, P(-1, o * 1.6f, t), P(1, o * 1.6f, t), P(1, -deep, t), P(-1, -deep, t), grain);
            if (m.Far) return;
            m.Quad(KitMaterial.Planks, Times(oak, 0.7f), P(-1, -deep, -0.01f), P(1, -deep, -0.01f), P(1, o * 1.6f, -0.01f), P(-1, o * 1.6f, -0.01f), grain);
            m.Quad(KitMaterial.Timber, oak, P(-1, o * 1.6f, -0.01f), P(1, o * 1.6f, -0.01f), P(1, o * 1.6f, t), P(-1, o * 1.6f, t), Vector3.UnitX);
            m.Quad(KitMaterial.Timber, oak, P(1, o * 1.6f, -0.01f), P(1, -deep, -0.01f), P(1, -deep, t), P(1, o * 1.6f, t), grain);
            m.Quad(KitMaterial.Timber, oak, P(-1, -deep, -0.01f), P(-1, o * 1.6f, -0.01f), P(-1, o * 1.6f, t), P(-1, -deep, t), grain);
            return;
        }
        float run = (h + rise) / slope + 0.3f;
        if (m.Far)
        {
            m.Poly(wall, frame == EnglishTimber.None ? tint : Distant(tint, oak), [new(-hw, 0, 0), new(hw, 0, 0), new(hw, h, 0), new(0, h + rise, 0), new(-hw, h, 0)]);
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 a = new(s * hw, h, 0), b = new(0, h + rise, 0), back = new(0, 0, -run), c = new(s * hw, 0, 0), d = new(s * hw, h, -h / slope);
                if (s > 0) { m.Quad(cover, coverTint, a, a + back, b + back, b, b - a); m.Poly(wall, tint, [c, d, a]); }
                else { m.Quad(cover, coverTint, b, b + back, a + back, a, b - a); m.Poly(wall, tint, [a, d, c]); }
            }
            return;
        }
        bool hipped = kind == EnglishLucam.Hipped;
        if (hipped) m.Wall(f, w, h, [window], wall, tint);
        else m.Gable(f, w, h, rise, [window], wall, tint);
        if (frame != EnglishTimber.None && w > 1.9f)
        {
            EnglishTimbers(m, f, w, h, [window], w > 3 ? 3 : 2, frame, oak, true);
            if (!hipped) EnglishRafters(m, f, w, h, rise, 1, frame, oak, [window]);
        }
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hw, hw, -run, 0), run, h, [], wall, Times(tint, 0.95f), false);
        float over = kind == EnglishLucam.Hoist ? 0.5f : 0.2f;
        if (hipped)
        {
            // Its back end lies inside the big roof, so only the front needs to be right.
            float half = hw + 0.14f, eave = h - 0.14f * rise / hw, peak = h + rise, t = 0.08f;
            Vector3 l = new(-half, eave + t, 0.16f), r = new(half, eave + t, 0.16f), n = new(0, peak + t, -hw * 0.75f), b = new(0, peak + t, -run), lb = l with { Z = -run }, rb = r with { Z = -run }, down = new(0, -t, 0);
            m.Quad(cover, coverTint, r, rb, b, n, new(-1, rise / hw, 0));
            m.Quad(cover, coverTint, lb, l, n, b, new(1, rise / hw, 0));
            m.Poly(cover, coverTint, [l, r, n], new(0, 1, -0.6f));
            m.Quad(KitMaterial.Timber, oak, l + down, r + down, r, l, Vector3.UnitX);
            m.Quad(KitMaterial.Timber, oak, r + down, rb + down, rb, r, Vector3.UnitZ);
            m.Quad(KitMaterial.Timber, oak, lb + down, l + down, l, lb, Vector3.UnitZ);
            m.Quad(KitMaterial.Planks, Times(oak, 0.7f), lb + down, rb + down, r + down, l + down, Vector3.UnitZ);
            return;
        }
        m.Roof(new RoofPlan(w, -run, 0, h, rise) { Material = cover, Tint = coverTint, EdgeTint = oak, Eave = 0.13f, VergeFront = over, VergeBack = 0, Thick = 0.07f, Along = 1, Up = 1 });
        if (!hoist) return;
        float beam = h + rise * 0.55f;
        m.Beam(KitMaterial.Timber, oak, new(0, beam, -0.1f), new(0, beam, 0.6f), 0.13f, 0.16f);
        if (!m.Near) return;
        m.Lathe(KitMaterial.Planks, oak, 0, 0.47f, 6, [new(0.01f, beam - 0.42f), new(0.1f, beam - 0.36f), new(0.1f, beam - 0.2f), new(0.01f, beam - 0.14f)]);
        m.Beam(KitMaterial.Rope, White, new(0.09f, beam - 0.3f, 0.47f), new(0.09f, -1.9f, 0.47f), 0.035f, 0.035f, false);
        m.Block(KitMaterial.Iron, White, 0.09f, -2.05f, 0.47f, 0.08f, 0.2f, 0.05f, Sides.None);
    }
}
