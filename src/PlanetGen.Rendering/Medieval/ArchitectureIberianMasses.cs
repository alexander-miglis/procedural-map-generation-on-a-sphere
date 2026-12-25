// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a street of the south is put together from: bodies with a roof on them, walls of a dozen sorts, tiles of five colours.
public static partial class Architecture
{
    /// <summary>What a wall is, and what it is painted with.</summary>
    internal enum IberianCoat { White, Ochre, Oxblood, Rose, Toledo, Gold, Brick, Earth, Rubble, Adobe, Studs, Nogged }

    private static IberianSkin IberianCoated(IberianCoat coat, Rng rng)
    {
        uint lime = IberianLime(rng), skirt = IberianSkirt(rng), gold = IberianGold(rng), oak = Choose(rng, [Rgb(0.62f, 0.50f, 0.42f), Rgb(0.50f, 0.42f, 0.38f), Rgb(0.74f, 0.44f, 0.34f), Rgb(0.80f, 0.68f, 0.56f)]);
        bool coloured = Chance(rng, 0.6f);
        float worn = Draw(rng, 0.94f, 1);
        IberianSkin Washed(uint wash) => new(KitMaterial.Plaster, Times(wash, worn), coloured ? lime : Times(wash, 0.6f), KitMaterial.Plaster, lime, false) { Core = KitMaterial.Brick };
        return coat switch
        {
            IberianCoat.White => new(KitMaterial.Plaster, lime, skirt, coloured ? KitMaterial.Plaster : KitMaterial.Ashlar, coloured ? skirt : Mix(gold, White, 0.5f), false),
            IberianCoat.Ochre => Washed(Choose(rng, [Rgb(1, 0.80f, 0.48f), Rgb(1, 0.86f, 0.60f), Rgb(0.98f, 0.76f, 0.42f)])),
            IberianCoat.Oxblood => Washed(Choose(rng, [Rgb(0.84f, 0.44f, 0.34f), Rgb(0.92f, 0.54f, 0.40f), Rgb(0.76f, 0.40f, 0.32f)])),
            IberianCoat.Rose => Washed(Choose(rng, [Rgb(1, 0.76f, 0.62f), Rgb(1, 0.82f, 0.72f), Rgb(0.96f, 0.70f, 0.58f)])),
            IberianCoat.Toledo => new(KitMaterial.Rubble, Mix(gold, White, 0.3f), 0, KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), true),
            IberianCoat.Gold => new(KitMaterial.Ashlar, gold, 0, KitMaterial.Ashlar, Mix(gold, White, 0.55f), false) { Quoins = true },
            IberianCoat.Brick => new(KitMaterial.Brick, Choose(rng, [Rgb(1, 0.96f, 0.86f), Rgb(1, 0.88f, 0.76f), Rgb(1, 1, 0.94f)]), 0, coloured ? KitMaterial.Plaster : KitMaterial.Brick, coloured ? lime : Rgb(0.82f, 0.68f, 0.62f), false),
            IberianCoat.Earth => new(KitMaterial.Plaster, IberianTapial(rng), 0, KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), true) { Earth = true, Core = KitMaterial.Earth },
            IberianCoat.Rubble => new(KitMaterial.Rubble, Mix(gold, White, Draw(rng, 0.2f, 0.8f)), 0, KitMaterial.Ashlar, Mix(gold, White, 0.5f), false) { Quoins = true },
            IberianCoat.Adobe => new(KitMaterial.Plaster, Choose(rng, [Rgb(0.92f, 0.78f, 0.58f), Rgb(0.86f, 0.72f, 0.56f), Rgb(0.94f, 0.82f, 0.66f)]), 0, KitMaterial.Timber, oak, false) { Core = KitMaterial.Earth },
            IberianCoat.Studs => new(KitMaterial.Plaster, Choose(rng, [lime, Rgb(1, 0.88f, 0.70f), Rgb(1, 0.76f, 0.62f), Rgb(0.98f, 0.94f, 0.84f)]), 0, KitMaterial.Timber, oak, false) { Studs = oak },
            _ => new(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), 0, KitMaterial.Timber, oak, false) { Studs = oak }
        };
    }

    // ---- Tiles ------------------------------------------------------------------------------------

    /// <summary>What lies on a roof: the pans, and the half pipes over their joints.</summary>
    private readonly record struct IberianCover(KitMaterial Pan, uint Under, KitMaterial Pipe, uint Over)
    {
        /// <summary>For what is small and has no pipes: a hood, a chimney.</summary>
        public uint Clay => Pan == KitMaterial.RoofTile ? Under : Pan == KitMaterial.Thatch ? Rgb(0.80f, 0.74f, 0.70f) : Pan == KitMaterial.Slate ? Rgb(0.62f, 0.60f, 0.52f) : Rgb(1, 0.98f, 0.86f);

        /// <param name="sort">0 the red of the place, 1 old and brown, 2 bleached like straw, 3 grown over with lichen, 4 glazed green, for the rich, 5 no tiles but thatch.</param>
        public static IberianCover Of(int sort, Rng rng)
        {
            uint clay = IberianClay(rng);
            float worn = Draw(rng, 0.94f, 1);
            uint tint = sort switch
            {
                0 => clay,
                1 => Times(Choose(rng, [Rgb(0.72f, 0.72f, 0.72f), Rgb(0.78f, 0.70f, 0.66f), Rgb(0.66f, 0.70f, 0.68f)]), worn),
                2 => Times(Choose(rng, [Rgb(0.84f, 0.63f, 0.50f), Rgb(0.80f, 0.58f, 0.46f), Rgb(0.82f, 0.67f, 0.56f)]), worn),
                3 => Times(Choose(rng, [Rgb(0.86f, 1, 0.70f), Rgb(0.78f, 0.96f, 0.72f)]), worn),
                _ => Times(Choose(rng, [Rgb(0.34f, 0.60f, 0.42f), Rgb(0.30f, 0.56f, 0.46f)]), worn)
            };
            return sort switch
            {
                5 => new(KitMaterial.Thatch, Times(Rgb(0.95f, 0.88f, 0.72f), worn), KitMaterial.Thatch, Times(Rgb(0.80f, 0.72f, 0.56f), worn)),
                2 => new(KitMaterial.Plaster, Times(tint, 0.84f), KitMaterial.Plaster, tint),
                4 => new(KitMaterial.Slate, Mix(tint, Rgb(0.5f, 1, 0.6f), 0.5f), KitMaterial.Plaster, tint),
                _ => new(KitMaterial.RoofTile, tint, KitMaterial.RoofTile, tint)
            };
        }
    }

    /// <summary>A roof of one or two slopes; its ridge runs along local x.</summary>
    /// <param name="Ridge">Where the ridge is, between Back and Front. At either of them there is one slope only.</param>
    /// <param name="Low0">Height of the wall under the eave at the back, and <paramref name="Low1"/> at the front.</param>
    private readonly record struct IberianPitch(float X0, float X1, float Back, float Front, float Ridge, float Low0, float Low1, float Top)
    {
        public float Eave0 { get; init; } = 0.34f;
        public float Eave1 { get; init; } = 0.34f;
        /// <summary>How far it stands out over the gables; in a row next to nothing.</summary>
        public float Verge0 { get; init; } = 0.006f;
        public float Verge1 { get; init; } = 0.006f;
        /// <summary>How far the ridge has sunk in the middle.</summary>
        public float Sag { get; init; }
        public float Pitch { get; init; } = 0.44f;
        /// <summary>One walks under it, so that its underside shows even from afar.</summary>
        public bool Open { get; init; }
    }

    private static void IberianTiled(Mason m, in IberianPitch r, in IberianCover c)
    {
        IberianPitch p = r;
        IberianCover cover = c;
        bool fore = r.Front - r.Ridge > 0.05f, straw = c.Pan == KitMaterial.Thatch, aft = r.Ridge - r.Back > 0.05f;
        // Where there is one slope the ridge lies on a wall and cannot sink. It stands a little out of it.
        float sag = fore && aft ? r.Sag : 0, crest = r.Ridge + (m.Far ? 0 : !aft ? -0.012f : !fore ? 0.012f : 0);
        int n = sag > 0.01f ? m.Pick(4, 2, 1) : 1;
        float thick = m.Far ? 0 : straw ? 0.3f : 0.12f, seat = m.Far ? 0 : 0.01f, v0 = m.Far ? 0 : r.Verge0, v1 = m.Far ? 0 : r.Verge1;
        float s1 = fore ? (r.Top - r.Low1) / (r.Front - r.Ridge) : 0, s0 = aft ? (r.Top - r.Low0) / (r.Ridge - r.Back) : 0;
        KitMaterial edge = straw ? KitMaterial.Thatch : KitMaterial.RoofTile;
        uint dim = straw ? cover.Over : Times(cover.Clay, 0.6f), board = Rgb(0.62f, 0.56f, 0.5f);
        float X(int i) => p.X0 - v0 + (p.X1 + v1 - p.X0 + v0) * i / n;
        float Drop(int i) { float t = 2f * i / n - 1; return sag * (1 - t * t); }
        Vector3 F(int i, float up) => new(X(i), p.Low1 - p.Eave1 * s1 - Drop(i) * 0.3f - seat + up, p.Front + p.Eave1);
        Vector3 B(int i, float up) => new(X(i), p.Low0 - p.Eave0 * s0 - Drop(i) * 0.3f - seat + up, p.Back - p.Eave0);
        Vector3 R(int i, float up) => new(X(i), p.Top - Drop(i) - seat + up, crest);
        void Slope(Func<int, float, Vector3> foot, int i, int j, float wall, float low)
        {
            // From i to j is to the right for whoever stands before this slope.
            Vector3 a = foot(i, thick), b = foot(j, thick), d = R(i, thick), e = R(j, thick), grain = d - a;
            m.Quad(cover.Pan, cover.Under, a, b, e, d, grain);
            if (m.Far)
            {
                if (p.Open) m.Quad(KitMaterial.Planks, board, b, a, d, e, grain);
                else if (MathF.Abs(a.Z - wall) > 0.05f) m.Quad(KitMaterial.Planks, board, new(a.X, low, wall), new(b.X, low, wall), b, a, grain);
                return;
            }
            m.Quad(KitMaterial.Planks, board, R(i, 0), R(j, 0), foot(j, 0), foot(i, 0), grain);
            m.Quad(cover.Pan == KitMaterial.Slate ? KitMaterial.Timber : cover.Pan, cover.Pan == KitMaterial.Plaster ? Times(cover.Under, 0.6f) : dim, foot(i, 0), foot(j, 0), b, a);
            if (!straw) IberianPipes(m, a, b, e, d, cover.Over, p.Pitch, cover.Pipe);
        }
        void End(Func<int, float, Vector3> foot, int i, bool ridgeFirst)
        {
            if (ridgeFirst) m.Quad(edge, dim, R(i, 0), foot(i, 0), foot(i, thick), R(i, thick));
            else m.Quad(edge, dim, foot(i, 0), R(i, 0), R(i, thick), foot(i, thick));
        }
        for (int i = 0; i < n; i++)
        {
            if (fore) Slope(F, i, i + 1, p.Front, p.Low1);
            if (aft) Slope(B, i + 1, i, p.Back, p.Low0);
            if (m.Far) continue;
            // Where there is one slope its upper edge shows.
            if (!aft) m.Quad(edge, dim, R(i + 1, 0), R(i, 0), R(i, thick), R(i + 1, thick));
            if (!fore) m.Quad(edge, dim, R(i, 0), R(i + 1, 0), R(i + 1, thick), R(i, thick));
            // Coarse pipes are open at their upper end, and somebody may look at them from there.
            if (m.Middle && !(fore && aft) && cover.Pipe != KitMaterial.RoofTile && !straw) m.Both(cover.Pipe, cover.Over, R(i, thick), R(i + 1, thick), R(i + 1, thick + 0.12f), R(i, thick + 0.12f));
            // The tiles of a ridge on a wall lie on this side of it: beyond it is the neighbour.
            float half = straw ? 0.24f : 0.12f;
            Vector3 lift = fore && aft ? new(0, 0.03f, 0) : fore ? new(0, 0.03f - half * s1, half) : new(0, 0.03f - half * s0, -half), inset = new(i == 0 ? 0.02f : 0, 0, 0), outset = new(i == n - 1 ? 0.02f : 0, 0, 0);
            if (m.Near) m.Beam(cover.Pipe, Times(cover.Over, 0.85f), R(i, thick) + lift + inset, R(i + 1, thick) + lift - outset, straw ? 0.5f : 0.26f, straw ? 0.24f : 0.17f);
        }
        if (m.Far) return;
        if (fore) { End(F, 0, true); End(F, n, false); }
        if (aft) { End(B, 0, false); End(B, n, true); }
    }

    /// <summary>Four slopes over a rectangle, in tiles of any colour.</summary>
    private static void IberianHipped(Mason m, float x0, float x1, float z0, float z1, float wallTop, float rise, float eave, in IberianCover c, float pitch = 0.44f)
    {
        bool turned = x1 - x0 > z1 - z0;
        using var _ = m.At((x0 + x1) / 2, 0, (z0 + z1) / 2, turned ? QuarterTurn : 0);
        float sx = turned ? z1 - z0 : x1 - x0, sz = turned ? x1 - x0 : z1 - z0, thick = m.Far ? 0 : 0.13f;
        float hx = sx / 2, hz = sz / 2, foot = wallTop - eave * rise / hx * 0.6f + thick, peak = wallTop + rise + thick, ridge = Math.Max(0, hz - hx);
        if (m.Far) (eave, foot) = (0, wallTop);
        else m.Hip(c.Pan, c.Under, sx, sz, wallTop, rise, eave, thick);
        Vector3 C(int x, int z) => new(x * (hx + eave), foot, z * (hz + eave));
        Vector3 R(int z) => new(0, peak, z * ridge);
        IberianCover cover = c;
        void Side(Vector3 a, Vector3 b, Vector3 e, Vector3 d)
        {
            if (m.Far) m.Quad(cover.Pan, cover.Under, a, b, e, d, (d + e - a - b) / 2);
            else IberianPipes(m, a, b, e, d, cover.Over, pitch, cover.Pipe);
        }
        Side(C(1, 1), C(1, -1), R(-1), R(1));
        Side(C(-1, -1), C(-1, 1), R(1), R(-1));
        Side(C(-1, 1), C(1, 1), R(1), R(1));
        Side(C(1, -1), C(-1, -1), R(-1), R(-1));
    }

    // ---- Bodies -----------------------------------------------------------------------------------

    /// <summary>What a body has on top. Fore falls away from the street behind a high front, Shed falls towards it.</summary>
    internal enum IberianCap { Eaves, Gable, Fore, Shed, Hip, Flat, Merlons, Left, Right, None }

    /// <summary>Four walls and what is on them. Heights are from the ground; a body may stand on another.</summary>
    /// <param name="High">Top of the wall under the eaves, or of the parapet.</param>
    private readonly record struct IberianBody(float X0, float X1, float Z0, float Z1, float High)
    {
        public float Foot { get; init; }
        public IberianCap Top { get; init; }
        /// <summary>Of the ridge above the eaves.</summary>
        public float Rise { get; init; } = 1.3f;
        /// <summary>How much lower the eave at the back is.</summary>
        public float Drop { get; init; }
        /// <summary>Moves the ridge off the middle, from -1 (the back) to 1 (the front).</summary>
        public float Off { get; init; }
        /// <summary>Height at which the upper wall begins, 0 if there is one wall only.</summary>
        public float Split { get; init; }
        /// <summary>How far the upper wall stands out over the street.</summary>
        public float Jetty { get; init; }
        public IberianSkin Below { get; init; }
        public IberianSkin Above { get; init; }
        public IberianCover Cover { get; init; }
        public uint Oak { get; init; } = White;
        public float Eave { get; init; } = 0.36f;
        public float Verge { get; init; } = 0.006f;
        public float Sag { get; init; }
        /// <summary>How deep the floor of a flat roof lies in its parapet.</summary>
        public float Parapet { get; init; } = 0.95f;
        public KitMaterial Paving { get; init; } = KitMaterial.Brick;
        public uint PavingTint { get; init; } = Rgb(1, 0.92f, 0.82f);
        /// <summary>Heights of the upper floors: courses of brick and the timbers of a frame follow them.</summary>
        public float[] Floors { get; init; } = [];
        /// <summary>Walls against a neighbour, left without any trim.</summary>
        public Sides Party { get; init; }
        /// <summary>Walls that stand against another body and are not drawn.</summary>
        public Sides Hidden { get; init; }
        /// <summary>Where the street front ends below the eaves, because there is an open gallery over it; 0 if there is none.</summary>
        public float Sill { get; init; }
        /// <summary>Height of the painted foot.</summary>
        public float Skirt { get; init; } = 0.85f;

        public float Wide => X1 - X0;
        public float Deep => Z1 - Z0;
        public float Middle => (X0 + X1) / 2;
        public float Face => Z1 + Jetty;
        public float Deck => High - Parapet;
        public float Peak => Top is IberianCap.Flat or IberianCap.Merlons or IberianCap.None ? High : High + Rise;

        /// <summary>The plane of the street front at a height, its foot on the ground whatever the body stands on.</summary>
        public Facade Front(float y) => new(new(Middle, 0, Split > 0 && y >= Split - 0.01f ? Face : Z1), Vector3.UnitX);
        public Facade Wall(int side) => side == 0 ? Front(High) : Facade.Around(side, X0, X1, Z0, Z1);

        /// <summary>Corners of a wall above its foot, seen from outside. Along the ridge it is a rectangle, across it a gable.</summary>
        public Vector2[] Outline(int side, float z1)
        {
            float half = side % 2 == 0 ? Wide / 2 : (z1 - Z0) / 2, low = High - Drop, peak = High + Rise, at = (z1 - Z0) / 2 * Off;
            Vector2 a = new(-half, Foot), b = new(half, Foot);
            if (side == 0 && Sill > 0) return [a, b, new(half, Sill), new(-half, Sill)];
            // Seen from the right the street is on the left.
            if (Top == IberianCap.Eaves && side == 1) return [a, b, new(half, low), new(-at, peak), new(-half, High)];
            if (Top == IberianCap.Eaves && side == 3) return [a, b, new(half, High), new(at, peak), new(-half, low)];
            if (Top == IberianCap.Gable && side % 2 == 0) return [a, b, new(half, High), new(0, peak), new(-half, High)];
            // The heights of the left and of the right end.
            var (l, r) = (Top, side) switch
            {
                (IberianCap.Eaves, 2) => (low, low),
                (IberianCap.Fore, 0) or (IberianCap.Shed, 2) or (IberianCap.Left, 1) or (IberianCap.Right, 3) => (peak, peak),
                (IberianCap.Fore, 1) or (IberianCap.Shed, 3) or (IberianCap.Left, 2) or (IberianCap.Right, 0) => (peak, High),
                (IberianCap.Fore, 3) or (IberianCap.Shed, 1) or (IberianCap.Left, 0) or (IberianCap.Right, 2) => (High, peak),
                _ => (High, High)
            };
            return [a, b, new(half, r), new(-half, l)];
        }
    }

    private static readonly Sides[] IberianSides = [Sides.Front, Sides.Right, Sides.Back, Sides.Left];

    /// <summary>
    /// Draws a body: its walls with their holes and trim, and its roof.
    /// </summary>
    /// <param name="holes">Openings of a side, their sills counted from the ground.</param>
    private static void IberianRaise(Mason m, in IberianBody b, Func<int, List<Opening>> holes)
    {
        bool two = b.Split > 0, flat = b.Top is IberianCap.Flat or IberianCap.Merlons or IberianCap.None;
        for (int s = 0; s < 4; s++)
        {
            if (b.Hidden.HasFlag(IberianSides[s])) continue;
            bool party = b.Party.HasFlag(IberianSides[s]);
            List<Opening> all = holes(s);
            bool eave = !flat && (b.Top == IberianCap.Gable ? s % 2 == 1 : s % 2 == 0) && !(s == 0 && b.Sill > 0);
            // From a hill nobody sees where the lower wall of a side ends.
            if (two && !(m.Far && s != 0 && b.Jetty < 0.05f))
            {
                Facade low = Facade.Around(s, b.X0, b.X1, b.Z0, b.Z1), high = Facade.Around(s, b.X0, b.X1, b.Z0, b.Face, b.Split);
                float wide = s % 2 == 0 ? b.Wide : b.Deep, shift = s == 1 ? b.Jetty / 2 : s == 3 ? -b.Jetty / 2 : 0, split = b.Split;
                Panel(low, [new(-wide / 2, b.Foot), new(wide / 2, b.Foot), new(wide / 2, b.Split), new(-wide / 2, b.Split)], all.Where(o => o.Y < split - 0.01f).ToList(), b.Below, s, party, s == 0 && b.Jetty > 0.05f, b.Foot, b.Split, b);
                Vector2[] shape = b.Outline(s, b.Face);
                for (int i = 0; i < shape.Length; i++) shape[i].Y = i < 2 ? 0 : shape[i].Y - b.Split;
                Panel(high, shape, all.Where(o => o.Y >= split - 0.01f).Select(o => o with { X = o.X + shift, Y = o.Y - split }).ToList(), b.Above, s, party, eave, 0, 99, b);
                continue;
            }
            Panel(Facade.Around(s, b.X0, b.X1, b.Z0, b.Z1), b.Outline(s, b.Z1), all, b.Above, s, party, eave, b.Foot, 99, b);
        }
        if (two && b.Jetty > 0.05f && !b.Hidden.HasFlag(Sides.Front))
        {
            if (m.Far) m.Quad(KitMaterial.Planks, Times(b.Oak, 0.6f), new(b.X0, b.Split, b.Z1), new(b.X1, b.Split, b.Z1), new(b.X1, b.Split, b.Face), new(b.X0, b.Split, b.Face), Vector3.UnitX);
            else Jetty(m, b.X0, b.X1, b.Z1, b.Face, b.Split, b.Oak, Math.Max(2, (int)(b.Wide / 2)));
        }
        IberianLid(m, b);

        void Panel(in Facade f, Vector2[] shape, List<Opening> openings, IberianSkin skin, int side, bool party, bool eave, float foot, float until, in IberianBody b)
        {
            uint tint = m.Far && skin.Studs != 0 ? Distant(skin.Tint, skin.Studs) : skin.Tint;
            m.Wall(f, shape, openings, skin.Wall, tint, eave && shape.Length == 4 && MathF.Abs(shape[2].Y - shape[3].Y) < 0.01f);
            if (m.Far) return;
            float half = shape[1].X;
            IberianSurrounds(m, f, openings, party ? 0 : half);
            float top = Math.Min(shape[2].Y, shape[^1].Y), up = f.Origin.Y;
            float[] floors = b.Floors.Select(y => y - up).Where(y => y > foot + 0.5f && y < Math.Min(top, until) - 0.3f).ToArray();
            if (skin.Studs != 0)
            {
                float from = foot;
                foreach (float to in (float[])[.. floors, top])
                {
                    float h = to - from, y = from;
                    if (h < 0.6f) continue;
                    Facade g = new(f.At(0, y), f.Right);
                    if (!party) Framing(m, g, 2 * half - (side == 2 ? 0.16f : 0), h, openings.Where(o => o.Y >= y - 0.02f && o.Y < y + h).Select(o => o with { Y = o.Y - y }).ToList(), Math.Max(2, (int)MathF.Round(half / (b.Wide > 8 ? 0.95f : 0.75f))), (side + (int)(b.X1 * 7)) % 3 == 0 && b.Wide < 8 ? 2 : 0, skin.Studs, true, side % 2 != 0 || side == 2 && b.Wide > 8);
                    // From before and behind one looks along the wall, between it and its last post.
                    if (!party && side % 2 != 0) foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3 a0 = g.At(s * half, 0), a1 = g.At(s * half, 0, 0.041f), up1 = new(0, h, 0);
                        m.Both(KitMaterial.Timber, skin.Studs, a0, a1, a1 + up1, a0 + up1);
                    }
                    if (!party && m.Near && side == 2 && b.Wide > 8)
                        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                        {
                            // The boards at the back of a long house have no edges of their own.
                            Vector3 a0 = g.At(s * (half - 0.08f), 0), a1 = g.At(s * (half - 0.08f), 0, 0.034f), up1 = new(0, h, 0);
                            if (s < 0) m.Quad(KitMaterial.Timber, skin.Studs, a0, a1, a1 + up1, a0 + up1); else m.Quad(KitMaterial.Timber, skin.Studs, a1, a0, a0 + up1, a1 + up1);
                        }
                    // From above one looks between the wall and its lowest beam.
                    if (!party && m.Middle) m.Quad(KitMaterial.Timber, skin.Studs, g.At(-half, 0.22f, 0.042f), g.At(half, 0.22f, 0.042f), g.At(half, 0.22f), g.At(-half, 0.22f), g.Right);
                    from = to;
                }
            }
            if (party) return;
            IberianCourses(m, f, half, foot, top, skin, up < 0.01f ? b.Skirt : 0, floors, openings);
            if (skin.Earth) IberianPutlogs(m, f, -half + 0.4f, half - 0.4f, Math.Max(foot, 1) + 0.3f, top - 0.3f);
        }
    }

    /// <summary>The painted foot of a wall and its courses of brick, broken where a door or a window is in the way.</summary>
    /// <param name="skirt">Height of the foot, 0 for none.</param>
    private static void IberianCourses(Mason m, in Facade f, float half, float foot, float top, in IberianSkin skin, float skirt, float[] floors, List<Opening> openings)
    {
        const float proud = 0.008f;
        Facade g = f;
        half -= 0.003f;
        void Strip(KitMaterial material, uint tint, float y0, float y1)
        {
            float from = -half;
            foreach (Opening o in openings.Where(o => o.Y - o.Frame < y1 && o.Top + o.Frame > y0).OrderBy(o => o.X))
            {
                Piece(from, o.Left - o.Frame * 0.6f);
                from = Math.Max(from, o.Right + o.Frame * 0.6f);
            }
            Piece(from, half);
            void Piece(float a, float b)
            {
                if (b - a < 0.05f) return;
                m.Quad(material, tint, g.At(a, y0, proud), g.At(b, y0, proud), g.At(b, y1, proud), g.At(a, y1, proud));
                // At a corner one looks behind it.
                if (a <= -half) m.Quad(material, tint, g.At(a, y0), g.At(a, y0, proud), g.At(a, y1, proud), g.At(a, y1));
                if (b >= half) m.Quad(material, tint, g.At(b, y0, proud), g.At(b, y0), g.At(b, y1), g.At(b, y1, proud));
            }
        }
        if (skin.Skirt != 0 && skirt > 0) Strip(skin.Wall, skin.Skirt, foot, foot + skirt);
        if (skin.Bands)
        {
            if (skirt > 0) Strip(KitMaterial.Brick, skin.Frame, foot + 0.55f, foot + 0.80f);
            foreach (float y in floors) Strip(KitMaterial.Brick, skin.Frame, y - 0.30f, y - 0.04f);
            Strip(KitMaterial.Brick, skin.Frame, top - 0.28f, top - 0.03f);
        }
        if (!skin.Quoins || !m.Near || top - foot < 1) return;
        // Long and short blocks up both corners.
        int count = (int)MathF.Round((top - foot) / 0.62f);
        float h = (top - foot) / count;
        for (int i = 0; i < count; i++)
        {
            float wide = i % 2 == 0 ? 0.62f : 0.36f, a = foot + h * i + 0.012f, b = a + h - 0.024f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float x0 = s < 0 ? -half : half - wide, x1 = x0 + wide;
                if (openings.Any(o => o.Left - o.Frame < x1 && o.Right + o.Frame > x0 && o.Y - o.Frame < b && o.Top + o.Frame > a)) continue;
                uint stone = Mix(skin.Frame, skin.Tint, 0.4f);
                m.Quad(KitMaterial.Ashlar, stone, g.At(x0, a, 0.012f), g.At(x1, a, 0.012f), g.At(x1, b, 0.012f), g.At(x0, b, 0.012f));
                if (s < 0) m.Quad(KitMaterial.Ashlar, stone, g.At(x0, a), g.At(x0, a, 0.012f), g.At(x0, b, 0.012f), g.At(x0, b)); else m.Quad(KitMaterial.Ashlar, stone, g.At(x1, a, 0.012f), g.At(x1, a), g.At(x1, b), g.At(x1, b, 0.012f));
            }
        }
    }

    private static void IberianLid(Mason m, in IberianBody b)
    {
        float z1 = b.Face, zc = (b.Z0 + z1) / 2, peak = b.High + b.Rise;
        switch (b.Top)
        {
            case IberianCap.Eaves:
                IberianTiled(m, new(b.X0, b.X1, b.Z0, z1, zc + (z1 - b.Z0) / 2 * b.Off, b.High - b.Drop, b.High, peak) { Eave0 = b.Eave, Eave1 = b.Eave, Verge0 = b.Verge, Verge1 = b.Verge, Sag = b.Sag }, b.Cover);
                IberianRafters(m, b.Front(b.High), -b.Wide / 2, b.Wide / 2, b.High - 0.1f, Math.Min(b.Eave, 0.5f), b.Oak, 0.62f);
                break;
            case IberianCap.Fore:
                IberianTiled(m, new(b.X0, b.X1, b.Z0, z1, z1, b.High, peak, peak) { Eave0 = b.Eave, Verge0 = b.Verge, Verge1 = b.Verge, Sag = b.Sag }, b.Cover);
                break;
            case IberianCap.Shed:
                IberianTiled(m, new(b.X0, b.X1, b.Z0, z1, b.Z0, peak, b.High, peak) { Eave1 = b.Eave, Verge0 = b.Verge, Verge1 = b.Verge, Sag = b.Sag }, b.Cover);
                IberianRafters(m, b.Front(b.High), -b.Wide / 2, b.Wide / 2, b.High - 0.1f, Math.Min(b.Eave, 0.5f), b.Oak, 0.62f);
                break;
            case IberianCap.Gable or IberianCap.Left or IberianCap.Right:
                // Turned a quarter, so that what was left is now the front.
                using (m.At(0, 0, 0, QuarterTurn))
                {
                    float ridge = b.Top == IberianCap.Gable ? b.Middle : b.Top == IberianCap.Left ? b.X1 : b.X0, side = b.Verge < 0.02f ? 0.006f : b.Eave;
                    IberianTiled(m, new(-z1, -b.Z0, b.X0, b.X1, ridge, b.High, b.High, peak) { Eave0 = side, Eave1 = side, Verge0 = b.Hidden.HasFlag(Sides.Front) ? 0.01f : 0.26f, Verge1 = 0.12f, Sag = b.Sag }, b.Cover);
                }
                break;
            case IberianCap.Hip:
                // Over a party wall the eave has nowhere to go.
                IberianHipped(m, b.X0, b.X1, b.Z0, z1, b.High, b.Rise, b.Verge < 0.02f ? 0.01f : b.Eave, b.Cover);
                break;
            case IberianCap.Flat:
                IberianDeck(m, b.X0, b.X1, b.Z0, z1, b.Deck, b.High, 0.26f, b.Above.Wall, b.Above.Tint, b.Above.Skirt != 0 ? b.Above.Tint : b.Above.Frame, b.Paving, b.PavingTint);
                break;
            case IberianCap.Merlons when m.Far:
                // From a hill a crown is a storey of wall a little higher.
                for (int s = 0; s < 4; s++) { Facade f = Facade.Around(s, b.X0, b.X1, b.Z0, z1); float half = s % 2 == 0 ? b.Wide / 2 : (z1 - b.Z0) / 2; m.Quad(b.Above.Wall, b.Above.Tint, f.At(-half, b.High), f.At(half, b.High), f.At(half, b.High + 0.95f), f.At(-half, b.High + 0.95f)); }
                m.Quad(KitMaterial.Brick, Rgb(0.8f, 0.74f, 0.68f), new(b.X0, b.High + 0.95f, z1), new(b.X1, b.High + 0.95f, z1), new(b.X1, b.High + 0.95f, b.Z0), new(b.X0, b.High + 0.95f, b.Z0));
                break;
            case IberianCap.Merlons:
                IberianCrown(m, b.X0, b.X1, b.Z0, z1, b.High, 0.34f, b.Above.Wall, b.Above.Tint, Mix(b.Above.Frame, White, 0.3f), 0.7f, 0.85f, 1.1f);
                break;
        }
    }

    // ---- What stands on a roof and behind a house ---------------------------------------------------

    /// <summary>The head of the stair to a flat roof, under a small roof that falls towards the street.</summary>
    private static void IberianStairHead(Mason m, float x0, float x1, float z0, float z1, float parapet, float deck, in IberianSkin skin, in IberianCover cover, uint paint)
    {
        IberianRaise(m, new IberianBody(x0, x1, z0, z1, deck + 2.05f) { Foot = m.Far ? parapet : deck, Top = IberianCap.Shed, Rise = 0.7f, Above = skin with { Bands = false, Quoins = false, Skirt = 0, Earth = false }, Cover = cover, Eave = m.Far ? 0 : 0.22f, Verge = m.Far ? 0 : 0.06f, Oak = paint }, _ => []);
        if (m.Far) return;
        float x = (x0 + x1) / 2;
        m.Quad(KitMaterial.Planks, paint, new(x - 0.42f, deck + 0.02f, z1 + 0.02f), new(x + 0.42f, deck + 0.02f, z1 + 0.02f), new(x + 0.42f, deck + 1.8f, z1 + 0.02f), new(x - 0.42f, deck + 1.8f, z1 + 0.02f));
    }

    /// <summary>A room of openings on top of a house, to sit in at dusk (mirador): arches or posts on all four sides under a hipped roof.</summary>
    private static void IberianLookout(Mason m, float x0, float x1, float z0, float z1, float foot, float top, in IberianSkin skin, in IberianCover cover, uint oak, bool arches, float eave = 0.24f)
    {
        float sill = top - 1.7f;
        const float thick = 0.28f;
        KitMaterial wall = skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall;
        uint tint = skin.Tint, dim = Times(tint, 0.88f);
        var order = new IberianOrder(IberianHead.Round, wall, tint, White, skin.Frame) { Band = 0, Shaft = 0.08f, Plain = true, Steps = (1, 3), Painted = true };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float half = s % 2 == 0 ? (x1 - x0) / 2 : (z1 - z0) / 2;
            if (m.Far)
            {
                m.Quad(wall, tint, f.At(-half, foot), f.At(half, foot), f.At(half, top), f.At(-half, top));
                if (s == 0) m.Quad(KitMaterial.Plaster, Rgb(0.34f, 0.27f, 0.22f), f.At(-half * 0.75f, sill, 0.04f), f.At(half * 0.75f, sill, 0.04f), f.At(half * 0.75f, top - 0.35f, 0.04f), f.At(-half * 0.75f, top - 0.35f, 0.04f));
                continue;
            }
            m.Quad(wall, tint, f.At(-half, foot), f.At(half, foot), f.At(half, sill), f.At(-half, sill));
            const float inner = thick + 0.03f;
            float lip = (arches ? 0.018f : 0.028f) + (s % 2) * 0.006f;
            m.Quad(wall, dim, f.At(half - inner, foot, -inner), f.At(-half + inner, foot, -inner), f.At(-half + inner, sill + lip, -inner), f.At(half - inner, sill + lip, -inner));
            if (arches)
            {
                float cheek = thick + 0.08f;
                IberianArcade(m, f, -half + cheek, half - cheek, sill, sill + 0.85f, top, half > 2 ? (int)(half * 1.05f) : half > 1.3f ? 3 : 2, thick, order, cheek, cheek - thick);
                if (m.Near) m.Slab(f, KitMaterial.Ashlar, IberianMarble, -half + 0.006f, half - 0.006f, sill - 0.08f + (s % 2) * 0.006f, sill + 0.02f + (s % 2) * 0.006f, 0.05f - (s % 2) * 0.006f, default, -thick - 0.03f);
                continue;
            }
            m.Slab(f, KitMaterial.Timber, oak, -half + 0.006f + (s % 2) * 0.05f, half - 0.006f - (s % 2) * 0.05f, sill - 0.08f + (s % 2) * 0.006f, sill + 0.03f + (s % 2) * 0.006f, 0.04f, default, -thick - 0.03f);
            int posts = half > 2 ? (int)MathF.Round(half) : 2;
            for (int i = s % 2; i <= posts - s % 2; i++)
            {
                float x = -half + 0.12f + (2 * half - 0.24f) * i / posts;
                m.Beam(KitMaterial.Timber, oak, f.At(x, sill, -0.12f), f.At(x, top - 0.14f, -0.12f), 0.14f, 0.14f, false);
            }
            m.Beam(KitMaterial.Timber, oak, f.At(-half + 0.045f, top - 0.07f, -0.12f), f.At(half - 0.045f, top - 0.07f, -0.12f), 0.16f, 0.16f + (s % 2) * 0.01f);
        }
        if (!m.Far) m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(x0 + thick, foot + 0.03f, z1 - thick), new(x1 - thick, foot + 0.03f, z1 - thick), new(x1 - thick, foot + 0.03f, z0 + thick), new(x0 + thick, foot + 0.03f, z0 + thick));
        IberianHipped(m, x0, x1, z0, z1, top, Math.Min(x1 - x0, z1 - z0) * 0.24f, eave, cover, x1 - x0 > 4 ? 0.44f : 0.38f);
    }

    /// <summary>What a household keeps on its flat roof.</summary>
    /// <param name="kind">0 to 5: washing, a vine, jars, an awning, beds of straw, pots of herbs.</param>
    private static void IberianOnTerrace(Mason m, float x0, float x1, float z0, float z1, float deck, float side, int kind, uint oak, uint dye)
    {
        if (m.Far || z1 - z0 < 1) return;
        using var _ = m.At(0, deck, 0);
        float x = side > 0 ? x1 - 0.2f : x0 + 0.2f, mid = (x0 + x1) / 2;
        switch (kind)
        {
            case 0 or 4:
                if (!m.Near) break;
                foreach (float z in (ReadOnlySpan<float>)[z0, z1]) m.Block(KitMaterial.Timber, oak, x, 0, z, 0.08f, 1.9f, 0.08f);
                IberianWashing(m, new(x, 1.85f, z1), new(x, 1.85f, z0), dye, Math.Max(3, (int)((z1 - z0) / 0.9f)));
                if (kind == 4) m.Block(KitMaterial.Straw, Rgb(0.95f, 0.85f, 0.65f), mid, 0, (z0 + z1) / 2, 0.9f, 0.14f, 1.9f);
                break;
            case 1:
                IberianArbour(m, x0 + 0.1f, x1 - 0.1f, Math.Max(z0, z1 - 2.4f), z1 - 0.1f, 2.15f, oak, true);
                break;
            case 3:
                // A cloth on four poles against the noon sun.
                float a = Math.Max(x0, mid - 1.4f), b = Math.Min(x1, mid + 1.4f), c = Math.Max(z0, z1 - 2.6f);
                if (m.Near) foreach (float px in (ReadOnlySpan<float>)[a, b]) foreach (float pz in (ReadOnlySpan<float>)[c, z1 - 0.1f]) m.Block(KitMaterial.Timber, oak, px, 0, pz, 0.07f, pz > c ? 1.95f : 2.25f, 0.07f, Sides.Bottom | Sides.Top);
                m.Both(KitMaterial.Cloth, dye, new(a - 0.1f, 1.95f, z1), new(b + 0.1f, 1.95f, z1), new(b + 0.1f, 2.25f, c - 0.1f), new(a - 0.1f, 2.25f, c - 0.1f), Vector3.UnitZ);
                break;
            default:
                for (int i = 0; i < 4; i++)
                {
                    float z = z1 - 0.15f - i * 0.55f;
                    if (z < z0) break;
                    if (kind == 2) IberianJar(m, side > 0 ? x0 + 0.25f : x1 - 0.25f, z, 0, 0.22f, 0.55f + 0.12f * (i % 2), Rgb(0.90f, 0.60f, 0.42f)); else IberianPlant(m, x, z, 0, 0.16f, i % 2 == 0 ? dye : 0);
                }
                break;
        }
    }

    /// <summary>The ground behind a house: a walled yard, or a yard beside a lower wing.</summary>
    /// <param name="kind">1 without and 2 with the wing.</param>
    /// <param name="eaves">Of the house, which the wing stays under.</param>
    private static void IberianBehind(Mason m, float hw, float z0, float z1, int kind, float side, float ground, float eaves, in IberianSkin skin, in IberianCover cover, uint oak, uint paint, int extra)
    {
        if (z1 - z0 < 1.5f) return;
        if (kind == 1) { IberianYard(m, hw, z0, z1, 2.3f, skin, cover.Clay, extra % 3); return; }
        float w = hw * (extra % 2 == 0 ? 0.95f : 1.15f), a = side > 0 ? -hw : hw - w, b = a + w, high = Math.Min(extra % 3 == 0 ? ground + 2.3f : 2.6f, eaves - w * 0.3f - 0.4f);
        IberianSkin plain = skin with { Quoins = false, Bands = false, Earth = false };
        IberianSkin walls = plain;
        IberianRaise(m, new IberianBody(a, b, z0, z1, high) { Top = side > 0 ? IberianCap.Right : IberianCap.Left, Rise = w * 0.3f, Hidden = Sides.Front, Party = Sides.Left | Sides.Right, Above = plain, Cover = cover, Oak = oak, Skirt = 0 }, s =>
            s == (side > 0 ? 1 : 3) ? [walls.Door(0, 0.9f, 1.95f, Head.Flat, paint) with { Frame = 0.12f }] : s == 2 ? [walls.Glass(0, high - 1.4f, 0.6f, 0.7f)] : []);
        // The rest is yard, behind a wall as high as a man can reach.
        const float h = 2.2f, t = 0.28f;
        float x0 = side > 0 ? b : -hw, x1 = side > 0 ? hw : a, edge = side > 0 ? hw : -hw;
        if (m.Far)
        {
            m.Quad(KitMaterial.Brick, Rgb(0.7f, 0.64f, 0.56f), new(x0, h, z1), new(x1, h, z1), new(x1, h, z0), new(x0, h, z0));
            m.Quad(skin.Wall, skin.Tint, new(x1, 0, z0), new(x0, 0, z0), new(x0, h, z0), new(x1, h, z0));
            Facade f = Facade.Around(side > 0 ? 1 : 3, x0, x1, z0, z1);
            m.Quad(skin.Wall, skin.Tint, f.At((z0 - z1) / 2, 0), f.At((z1 - z0) / 2, 0), f.At((z1 - z0) / 2, h), f.At((z0 - z1) / 2, h));
            return;
        }
        float i0 = side > 0 ? x0 : x0 + t, i1 = side > 0 ? x1 - t : x1;
        m.Box(skin.Wall, skin.Tint, new(x0, 0, z0), new(x1, h, z0 + t), Sides.Bottom | (side > 0 ? Sides.Left : Sides.Right));
        m.Box(skin.Wall, skin.Tint, new(side > 0 ? i1 : edge, 0, z0 + t), new(side > 0 ? edge : i0, h, z1), Sides.Bottom | Sides.Front | Sides.Back);
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.96f, 0.88f), new(i0, 0.04f, z1), new(i1, 0.04f, z1), new(i1, 0.04f, z0 + t), new(i0, 0.04f, z0 + t));
        float mid = (i0 + i1) / 2;
        if (extra % 3 == 1) IberianTree(m, mid, (z0 + z1) / 2, 0.03f, 2.8f);
        else if (extra % 3 == 2) IberianArbour(m, i0, i1, z1 - 2, z1, 2.2f, oak, false);
        else if (m.Near) for (int i = 0; i < 3; i++) IberianJar(m, edge - side * (t + 0.35f), z0 + t + 0.4f + i * 0.6f, 0.04f, 0.24f, 0.7f, Rgb(0.90f, 0.62f, 0.44f));
    }

    /// <summary>What the years have done: plaster fallen off where nothing is in the way, a neighbour's old roof line, a creeper by the door.</summary>
    /// <param name="street">The body whose front it is, which may be lower than the rest of the house.</param>
    /// <param name="blank">The side walls have no windows, so there is room on them.</param>
    private static void IberianAge(Mason m, IberianFront front, in IberianBody b, in IberianBody street, int kind, float w, float side, float ground, uint bloom, bool blank = true)
    {
        if (m.Far) return;
        float hw = w / 2;
        IberianSkin skin = b.Above;
        if (skin.Wall == KitMaterial.Plaster && skin.Studs == 0)
        {
            uint core = skin.Core == KitMaterial.Earth ? Rgb(1, 0.86f, 0.66f) : skin.Core == KitMaterial.Brick ? Rgb(1, 0.90f, 0.78f) : Rgb(1, 0.94f, 0.80f);
            for (int s = 1; s < 4 && blank && (b.Foot == 0 || b.High - b.Foot > 2.4f); s += 2) if ((kind + s) % 4 != 0) IberianScar(m, b.Wall(s), (s - 2) * b.Deep * 0.16f, b.High * 0.76f, Math.Min(2.6f, b.Deep * 0.4f), 1.7f, skin.Core, core, skin.Tint);
            if (kind % 2 == 1)
            {
                Vector2[] spots = [new(side * (hw - 0.55f), ground + 0.15f), new(-side * (hw - 0.6f), 0.95f), new(0.1f, ground + 0.3f), new(-side * (hw - 0.5f), street.High - 0.8f)];
                foreach (Vector2 p in spots)
                {
                    if (p.Y > street.High - 0.5f || p.Y < b.Foot + 0.5f || (b.Split > 0 && p.Y < b.Split + 0.5f) || front.Taken.Any(o => o.Left - o.Frame - (o.Shutters != 0 ? o.W / 2 : 0) - 0.25f < p.X + 0.5f && o.Right + o.Frame + (o.Shutters != 0 ? o.W / 2 : 0) + 0.25f > p.X - 0.5f && o.Y - 0.3f < p.Y + 0.35f && o.Top + 0.3f > p.Y - 0.35f)) continue;
                    IberianScar(m, front.Plane(p.Y), p.X, p.Y, 1.0f, 0.95f, skin.Core, core, skin.Tint);
                    break;
                }
            }
        }
        if (kind == 4 && b.Jetty == 0 && b.Foot == 0 && w > 5) IberianCreeper(m, front.Plane(0), side * (hw - 0.3f), Math.Min(street.High - 0.4f, 5.5f), 1.0f, hw, bloom);
    }
}
