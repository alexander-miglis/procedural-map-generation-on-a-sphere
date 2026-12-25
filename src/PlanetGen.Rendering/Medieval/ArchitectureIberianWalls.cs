// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What eight centuries of border war left behind: walls of rammed earth, square towers, horseshoe gates,
// keeps, and the towers along the coast whose fires called out sails.
public static partial class Architecture
{
    /// <summary>
    /// What one Iberian town builds its walls of. As with <see cref="Works"/> it comes from the seed
    /// alone, so that walls, towers and gates of a town match.
    /// </summary>
    /// <param name="Look">0 rammed earth on a stone foot, 1 golden blocks, 2 rubble between courses of brick, 3 brick in two colours.</param>
    /// <param name="Stone">The colour of the foot, which is always of stone.</param>
    private readonly record struct IberianWorks(int Look, KitMaterial Wall, uint Tint, KitMaterial Foot, uint Stone, uint Dressed, uint Clay, uint Timber)
    {
        public static IberianWorks Of(int seed)
        {
            var rng = new Rng(seed ^ 0x1BE7);
            float t = (float)rng.NextDouble();
            return Make(t < 0.38f ? 0 : t < 0.72f ? 1 : 2, rng);
        }

        public static IberianWorks Make(int look, Rng rng)
        {
            uint gold = IberianGold(rng), earth = IberianTapial(rng), pale = Mix(gold, White, 0.5f);
            return look switch
            {
                0 => new(look, KitMaterial.Plaster, earth, KitMaterial.Rubble, Times(gold, 0.92f), Mix(earth, pale, 0.5f), IberianClay(rng), Oak(rng)),
                1 => new(look, KitMaterial.Ashlar, gold, KitMaterial.Ashlar, Times(gold, 0.96f), pale, IberianClay(rng), Oak(rng)),
                2 => new(look, KitMaterial.Rubble, Mix(gold, White, 0.2f), KitMaterial.Rubble, Times(gold, 0.95f), Rgb(1, 0.93f, 0.80f), IberianClay(rng), Oak(rng)),
                _ => new(look, KitMaterial.Brick, Rgb(1, 0.90f, 0.78f), KitMaterial.Ashlar, gold, Rgb(1, 0.94f, 0.80f), IberianClay(rng), Oak(rng))
            };
        }

        /// <summary>The courses that run through the wall: how far apart, how high, of what.</summary>
        public (float Pitch, float High, KitMaterial Of, uint Tint) Bands => Look switch { 2 => (1.25f, 0.27f, KitMaterial.Brick, Rgb(1, 0.92f, 0.84f)), 3 => (1.75f, 0.42f, KitMaterial.Plaster, Rgb(1, 0.86f, 0.66f)), _ => default };

        public IberianOrder Arches => new(IberianHead.Horseshoe, Wall, Tint, Rgb(1, 0.95f, 0.84f), Look == 1 ? Mix(Tint, Dressed, 0.3f) : Rgb(0.78f, 0.38f, 0.28f)) { Ring = Look == 1 ? KitMaterial.Ashlar : KitMaterial.Plaster, Band = 0.24f, Shaft = 0.12f, Steps = (1, 3) };

        /// <summary>In the words of the common walls, for the parts taken over from them.</summary>
        public Works Plain => new(Foot, Stone, Dressed, KitMaterial.RoofTile, Clay, Timber, White);
    }

    /// <summary>
    /// What shows on a wall of its making: courses of brick, or the seams between the lifts of rammed
    /// earth and the holes of the beams that held the boards.
    /// </summary>
    private static void IberianCourses(Mason m, in Facade f, float x0, float x1, float y0, float y1, in IberianWorks w, bool ends = false)
    {
        if (m.Far) return;
        var (pitch, high, of, tint) = w.Bands;
        if (pitch > 0)
        {
            for (float y = MathF.Ceiling(y0 / pitch) * pitch; y + high < y1; y += pitch)
            {
                m.Quad(of, tint, f.At(x0, y, 0.008f), f.At(x1, y, 0.008f), f.At(x1, y + high, 0.008f), f.At(x0, y + high, 0.008f));
                if (!ends) continue;
                m.Quad(of, tint, f.At(x1, y, 0.008f), f.At(x1, y), f.At(x1, y + high), f.At(x1, y + high, 0.008f));
                m.Quad(of, tint, f.At(x0, y), f.At(x0, y, 0.008f), f.At(x0, y + high, 0.008f), f.At(x0, y + high));
            }
            return;
        }
        if (w.Look != 0 || !m.Near) return;
        for (float y = MathF.Ceiling(y0 / 1.7f) * 1.7f; y + 0.06f < y1; y += 1.7f)
            m.Quad(KitMaterial.Plaster, Times(w.Tint, 0.72f), f.At(x0, y, 0.006f), f.At(x1, y, 0.006f), f.At(x1, y + 0.05f, 0.006f), f.At(x0, y + 0.05f, 0.006f));
        IberianPutlogs(m, f, x0 + 0.3f, x1 - 0.3f, y0, y1);
    }

    /// <summary>The same on both sides of what is cut into the middle of a wall. Farther off the courses run through under it.</summary>
    private static void IberianCoursesBeside(Mason m, in Facade f, float gap, float edge, float y0, float y1, in IberianWorks w)
    {
        if (m.Middle) IberianCourses(m, f, -edge, edge, y0, y1, w);
        else foreach (int k in (ReadOnlySpan<int>)[-1, 1]) IberianCourses(m, f, k < 0 ? -edge : gap, k < 0 ? -gap : edge, y0, y1, w);
    }

    /// <summary>The same for a round shaft, whose courses are part of the wall itself.</summary>
    private static void IberianDrum(Mason m, float x, float z, float r0, float r1, float y0, float y1, int sides, in IberianWorks w, bool round = true)
    {
        var (pitch, high, of, tint) = w.Bands;
        float R(float y) => r0 + (r1 - r0) * (y - y0) / (y1 - y0);
        float from = y0;
        if (pitch > 0 && !m.Far)
            for (float y = MathF.Ceiling((y0 + 0.3f) / pitch) * pitch; y + high < y1 - 0.2f; y += m.Near ? pitch : sides <= 12 ? 3 * pitch : 2 * pitch)
            {
                m.Lathe(w.Wall, w.Tint, x, z, sides, [new(R(from), from), new(R(y), y)], round, 0.5f);
                m.Lathe(of, tint, x, z, sides, [new(R(y), y), new(R(y + high), y + high)], round, 0.5f);
                from = y + high;
            }
        m.Lathe(w.Wall, w.Tint, x, z, sides, [new(R(from), from), new(r1, y1)], round, 0.5f);
    }

    /// <summary>A door in a round or many-sided wall: the leaf in a flat frame that stands a little proud of it.</summary>
    /// <param name="r">Radius of the wall's corners; <paramref name="angle"/> points at the middle of a face.</param>
    private static void IberianHatch(Mason m, Vector3 foot, float angle, float r, int sides, float y, float w, float h, uint dressed, uint leaf, float reach = 0)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        m.Anchor("door", foot + way * (r + 0.1f) + Vector3.UnitY * y, way);
        if (m.Far) return;
        float proud = 0.09f + reach, a = w / 2;
        var f = new Facade(foot + way * (r * MathF.Cos(MathF.PI / sides)), new(way.Z, 0, -way.X));
        m.Slab(f, KitMaterial.Ashlar, dressed, -a - 0.2f, a + 0.2f, y, y + h + 0.22f, proud, default, -0.45f);
        m.Poly(KitMaterial.Planks, leaf, [f.At(-a, y + 0.02f, proud + 0.012f), f.At(a, y + 0.02f, proud + 0.012f), f.At(a, y + h * 0.72f, proud + 0.012f), f.At(a * 0.6f, y + h * 0.93f, proud + 0.012f), f.At(0, y + h, proud + 0.012f), f.At(-a * 0.6f, y + h * 0.93f, proud + 0.012f), f.At(-a, y + h * 0.72f, proud + 0.012f)]);
    }

    // ---- Walls and towers of a town ---------------------------------------------------------------

    /// <summary>A stretch of town wall, measured as <see cref="CurtainWall"/> is, so that either fits the other's towers.</summary>
    private static KitMesh IberianCurtain(int seed, float length, int lod)
    {
        length = Math.Max(1.5f, length);
        var w = IberianWorks.Of(seed);
        var m = new Mason("iberian wall", seed, lod);
        const float t = WallThickness / 2, batter = 0.34f, foot = 1.4f;
        float half = length / 2;
        Facade front = new(new(0, foot, t), Vector3.UnitX), whole = new(new(0, 0, t), Vector3.UnitX), back = new(new(0, 0, -t), -Vector3.UnitX);

        m.Quad(w.Foot, w.Stone, new(-half, 0, t + batter), new(half, 0, t + batter), new(half, foot, t), new(-half, foot, t));
        var loops = new List<Opening>();
        int count = (int)MathF.Round(length / 7);
        for (int i = 0; i < count; i++) loops.Add(Loop(-half + length * (i + 0.5f) / count, 2.3f));
        m.Wall(front, length, WallWalk - foot, loops, w.Wall, w.Tint, false);
        m.Wall(back, length, WallWalk, [], w.Wall, Times(w.Tint, 0.96f), false);
        IberianCourses(m, whole, -half, half, foot + 0.3f, WallWalk - 0.35f, w, true);
        IberianCourses(m, back, -half, half, 0.6f, WallWalk - 0.35f, w, true);
        m.Quad(KitMaterial.Cobble, Times(w.Stone, 0.95f), new(-half, WallWalk, t), new(half, WallWalk, t), new(half, WallWalk, -t), new(-half, WallWalk, -t), Vector3.UnitX);
        IberianMerlons(m, whole, -half, half, WallWalk, 0.5f, w.Wall, w.Tint, w.Dressed, Breast, Merlon + 0.15f, 1.6f);
        if (!m.Far) m.Slab(whole, w.Look == 0 ? KitMaterial.Plaster : KitMaterial.Ashlar, w.Dressed, -half, half, WallWalk - 0.24f, WallWalk - 0.04f, 0.1f);
        if (m.Near) m.Box(KitMaterial.Ashlar, w.Dressed, new(-half, WallWalk, -t), new(half, WallWalk + 0.2f, -t + 0.3f));
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 P(float y, float z) => new(s * half, y, z);
            Vector3[] section = [P(0, t), P(0, -t), P(WallWalk, -t), P(WallWalk, t)], toe = [P(0, t + batter), P(0, t), P(foot, t)];
            if (s < 0) { Array.Reverse(section); Array.Reverse(toe); }
            m.Poly(w.Wall, w.Tint, section);
            m.Poly(w.Foot, w.Stone, toe);
        }
        m.Mesh.Footprint = new(half, WallHalfDepth);
        return m.Mesh;
    }

    /// <summary>What stands on the platform of a tower: nothing but the flag, a low tiled roof, or a second smaller tower for the watch.</summary>
    private static void IberianTop(Mason m, int kind, float half, float top, in IberianWorks w)
    {
        if (kind == 1)
        {
            float a = half - 0.62f, rise = a * 0.55f;
            IberianHip(m, -a, a, -a, a, top + 0.55f, rise, 0, w.Clay, 0.62f);
            Flagpole(m, 0, top + 0.5f + rise, 0, 2.4f, w.Timber);
        }
        else if (kind == 2 && m.Far)
        {
            m.Block(w.Wall, w.Tint, 0, top, 0, half * 1.04f, 3.4f, half * 1.04f);
            foreach (int s in (ReadOnlySpan<int>)[0, 1, 3]) m.Anchor("window", Facade.Around(s, -half * 0.52f, half * 0.52f, -half * 0.52f, half * 0.52f, top).At(0, 1.525f, 0.02f), Facade.Around(s, -1, 1, -1, 1).Out);
            Flagpole(m, 0, top + 2.7f, 0, 4.2f, w.Timber);
        }
        else if (kind == 2)
        {
            float a = half * 0.52f, h = 2.7f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -a, a, -a, a, top);
                var o = new Opening(0, s == 2 ? 0.05f : 1.05f, 0.75f, s == 2 ? 1.8f : 0.95f, Head.Round, s == 2 ? Fill.Dark : Fill.Glass) { FrameMaterial = KitMaterial.Ashlar, FrameTint = w.Dressed, Frame = 0.13f, Uprights = 0, Levels = 1 };
                m.Wall(f, 2 * a, h, [o], w.Wall, w.Tint, false);
            }
            IberianCrown(m, -a, a, -a, a, top + h, 0.36f, w.Wall, w.Tint, w.Dressed, 0.55f, 0.85f, 1.9f);
            Flagpole(m, 0, top + h, 0, 4.2f, w.Timber);
        }
        else Flagpole(m, 0, top, 0, 5.5f, w.Timber);
    }

    /// <summary>A square wall tower. Its doors are where those of <see cref="SquareTower"/> are.</summary>
    private static KitMesh IberianSquareTower(int seed, int lod)
    {
        var w = IberianWorks.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("iberian square tower", seed, lod);
        const float h = 3.8f;
        float top = WallWalk + Draw(rng, 4.6f, 6.4f);
        int kind = rng.NextInt(3);
        IberianOrder o = w.Arches;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -h, h, -h, h);
            var door = new IberianPortal(0, s == 2 ? 0 : WallWalk + 0.02f, s == 2 ? 1.3f : 1.05f, s == 2 ? 2.4f : 2.05f, Fill.Door, o) { Margin = 0.12f, Alfiz = s == 2 ? 0.12f : 0, Depth = 0.35f, Field = s == 2 ? KitMaterial.Plaster : w.Wall, FieldTint = s == 2 ? Rgb(1, 0.93f, 0.80f) : w.Tint, Order = o with { Steps = (1, 2) }, Frame = w.Dressed, Leaf = w.Timber };
            Opening light = s == 0 ? IberianPane(0, top - 3.4f, 1.5f, 2.1f) : IberianPane(0, WallWalk + 0.9f, 1.0f, 1.6f);
            var holes = new List<Opening>();
            if (s % 2 == 0 && m.Near) holes.Add(light);
            if (s != 0 && m.Near) holes.Add(door.Hole);
            if (s == 0) { holes.Add(Loop(-h * 0.45f, 3.4f)); holes.Add(Loop(h * 0.45f, 3.4f)); }
            m.Wall(f, 2 * h, top, holes, w.Wall, w.Tint, false);
            if (s != 0) IberianGate(m, f, door);
            if (s % 2 == 0) IberianTwin(m, f, light.X, light.Y, light.W, light.H, s == 0 ? o : o with { Steps = (1, 2) }, s == 0 ? 2 : 1, s == 0);
            if (m.Far) continue;
            // The courses stop at whatever is cut into the wall.
            if (s == 2) { Batter(m, f, -h, -1.05f, 0.3f, 1.2f, w.Plain, true, false); Batter(m, f, 1.05f, h, 0.3f, 1.2f, w.Plain, false, true); }
            else Batter(m, f, -h, h, 0.3f, 1.2f, w.Plain, true, true);
            float edge = h + 0.008f;
            IberianCoursesBeside(m, f, 1.12f, edge, 1.3f, top - 0.4f, w);
            if (w.Look == 1) IberianQuoins(m, f, s, h, top, w.Dressed, 1.2f, 1.2f);
        }
        if (!m.Far) IberianCornice(m, -h, h, -h, h, top - 0.3f, 0.12f, 0.24f, w.Dressed);
        IberianCrown(m, -h, h, -h, h, top, 0.5f, w.Wall, w.Tint, w.Dressed, Breast, Merlon + 0.2f, 1.9f, kind != 2);
        IberianTop(m, kind, h, top, w);
        m.Mesh.Footprint = new(h + 0.3f, h + 0.3f);
        return m.Mesh;
    }

    /// <summary>
    /// Its round sister. Where they build in rammed earth it has eight sides instead, since boards make
    /// no curves.
    /// </summary>
    private static KitMesh IberianRoundTower(int seed, int lod)
    {
        var w = IberianWorks.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("iberian round tower", seed, lod);
        bool eight = w.Look == 0;
        float r = eight ? 4.2f : 4.05f, top = WallWalk + Draw(rng, 4.6f, 6.4f), flat = r * MathF.Cos(MathF.PI / 8);
        int sides = eight ? 8 : m.Pick(16, 10, 8), kind = rng.NextInt(3);
        m.Lathe(w.Foot, w.Stone, 0, 0, sides, m.Far ? [new(r + 0.2f, 0), new(r, 1.6f)] : [new(r + 0.38f, 0), new(r, 1.6f)], !eight, 0.5f);
        IberianDrum(m, 0, 0, r, r, 1.6f, top, sides, w, !eight);
        if (!m.Far)
        {
            m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, sides, [new(r, top - 0.34f), new(r + 0.12f, top - 0.26f), new(r + 0.12f, top - 0.06f), new(r, top - 0.02f)], !eight, 0.5f);
            m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, sides, [new(r, WallWalk - 0.5f), new(r + 0.09f, WallWalk - 0.45f), new(r + 0.09f, WallWalk - 0.28f), new(r, WallWalk - 0.22f)], !eight, 0.5f);
        }
        if (eight)
            for (int k = 0; k < 8; k++)
            {
                float a = MathF.Tau * k / 8, face = r * MathF.Sin(MathF.PI / 8);
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                IberianCourses(m, new Facade(way * flat, new(way.Z, 0, -way.X)), -face, face, 1.8f, WallWalk - 0.6f, w);
            }
        IberianRoundCrown(m, 0, 0, r, top, 0.5f, eight ? 16 : kind == 1 ? 12 : 14, w.Wall, w.Tint, w.Dressed, Breast, Merlon + 0.2f, sides);

        IberianHatch(m, default, MathF.PI, r, sides, 0.02f, 1.2f, 2.3f, w.Dressed, w.Timber, 0.36f);
        IberianHatch(m, default, QuarterTurn, r, sides, WallWalk + 0.02f, 1.0f, 2.0f, w.Dressed, w.Timber);
        IberianHatch(m, default, -QuarterTurn, r, sides, WallWalk + 0.02f, 1.0f, 2.0f, w.Dressed, w.Timber);
        foreach (float a in (ReadOnlySpan<float>)[0, QuarterTurn / 2, -QuarterTurn / 2, MathF.PI])
            IberianLight(m, default, a, r, sides, a == MathF.PI ? WallWalk + 0.8f : top - 3.1f, 0.62f, 1.5f, w.Dressed);
        // The roof has to clear the corners between the merlons.
        IberianTop(m, kind, kind == 1 ? r * 0.76f : r * 0.86f, top, w);
        m.Mesh.Footprint = new(r + 0.4f, r + 0.4f);
        return m.Mesh;
    }

    /// <summary>A round-headed window in a round or many-sided wall, on the middle of one of its faces.</summary>
    private static void IberianLight(Mason m, Vector3 foot, float angle, float r, int sides, float y, float w, float h, uint dressed)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        m.Anchor("window", foot + way * (r + 0.05f) + Vector3.UnitY * (y + h / 2), way);
        if (m.Far) return;
        // Faces between two of a coarser polygon stand farther out than its flats.
        float turn = angle / MathF.Tau * sides, off = MathF.Abs(turn - MathF.Round(turn)) > 0.01f ? r * (1 - MathF.Cos(MathF.PI / sides)) : 0, a = w / 2, z = 0.07f + off;
        var f = new Facade(foot + way * (r * MathF.Cos(MathF.PI / sides)), new(way.Z, 0, -way.X));
        m.Slab(f, KitMaterial.Ashlar, dressed, -a - 0.16f, a + 0.16f, y - 0.14f, y + h + 0.16f, z, default, -0.3f);
        m.Poly(KitMaterial.Glass, White, [f.At(-a, y, z + 0.006f), f.At(a, y, z + 0.006f), f.At(a, y + h - a, z + 0.006f), f.At(0, y + h, z + 0.006f), f.At(-a, y + h - a, z + 0.006f)]);
    }

    /// <summary>
    /// The gate of a town: one great horseshoe in a square frame between two square towers, after Toledo
    /// and Granada. The road and the walls meet it where they meet <see cref="Gatehouse"/>.
    /// </summary>
    private static KitMesh IberianGatehouse(int seed, int lod)
    {
        var w = IberianWorks.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("iberian gatehouse", seed, lod);
        const float bx = 3.2f, tx = 7.4f, z0 = -3.6f, z1 = 2.0f, tz0 = -2.4f, tz1 = 4.2f, spring = 1.45f, mid = 5.75f;
        float top = WallWalk + 2.6f, high = WallWalk + Draw(rng, 4.4f, 5.8f);
        bool roofed = Chance(rng, 0.4f), net = Chance(rng, 0.6f);
        uint red = Rgb(0.78f, 0.38f, 0.28f), pale = Rgb(1, 0.95f, 0.84f);
        IberianOrder o = w.Arches;
        Facade front = new(new(0, 0, z1), Vector3.UnitX), back = new(new(0, 0, z0), -Vector3.UnitX);

        // The passage, right through the house over it.
        IberianArcade(m, front, -bx, bx, 0, spring, mid, 1, z1 - z0, o with { Band = 0.76f, Shaft = 0, Steps = (2, 6) }, 0, 0, true);
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -bx, bx, z0, z1), upper = Facade.Around(s, -bx, bx, z0, z1, mid);
            Opening[] lights = [IberianPane(-1.35f, WallWalk - mid + 0.35f, 1.2f, 1.75f), IberianPane(1.35f, WallWalk - mid + 0.35f, 1.2f, 1.75f)];
            m.Wall(upper, 2 * bx, top - mid, m.Near ? lights : [], w.Wall, w.Tint, false);
            foreach (Opening c in lights) IberianTwin(m, upper, c.X, c.Y, c.W, c.H, o, 2, s == 0);
            if (m.Far) continue;
            // The frame round the arch.
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, KitMaterial.Ashlar, w.Dressed, k * (bx - 0.13f) - 0.13f, k * (bx - 0.13f) + 0.13f, spring, mid - 0.13f, 0.12f);
            m.Slab(f, KitMaterial.Ashlar, w.Dressed, -bx, bx, mid - 0.13f, mid + 0.13f, 0.14f);
            m.Slab(f, KitMaterial.Ashlar, w.Dressed, -bx, bx, WallWalk + 0.02f, WallWalk + 0.18f, 0.12f);
            if (s == 0)
            {
                m.Quad(KitMaterial.Plaster, net ? red : Rgb(0.32f, 0.46f, 0.66f), f.At(-bx + 0.1f, mid + 0.18f, 0.01f), f.At(bx - 0.1f, mid + 0.18f, 0.01f), f.At(bx - 0.1f, WallWalk - 0.03f, 0.01f), f.At(-bx + 0.1f, WallWalk - 0.03f, 0.01f));
                IberianNet(m, f, -bx + 0.1f, bx - 0.1f, mid + 0.18f, WallWalk - 0.03f, m.Near ? 10 : 6, 0.1f, KitMaterial.Plaster, pale);
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -bx, bx, z0, tz0), tz0 - z0, top, [], w.Wall, w.Tint, false);
        IberianCrown(m, -bx, bx, z0, z1, top, 0.45f, w.Wall, w.Tint, w.Dressed, 0.9f, 1.0f, 1.5f);

        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            float x0 = side < 0 ? -tx : bx, x1 = side < 0 ? -bx : tx, wide = tx - bx, cx = (x0 + x1) / 2, cz = (tz0 + tz1) / 2;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x0, x1, tz0, tz1);
                float run = s % 2 == 0 ? wide : tz1 - tz0;
                bool inner = s == (side < 0 ? 1 : 3);
                Opening light = IberianPane(0, WallWalk + 1.7f, 1.3f, 2.0f);
                bool lit = s == 0 || (s % 2 == 1 && !inner);
                var holes = new List<Opening>();
                if (lit && m.Near) holes.Add(light);
                if (s == 0) holes.Add(Loop(0, 2.6f));
                m.Wall(f, run, high, holes, w.Wall, w.Tint, false);
                if (lit) IberianTwin(m, f, light.X, light.Y, light.W, light.H, o, 2, s == 0);
                if (m.Far) continue;
                if (s == 0) Batter(m, f, -run / 2, run / 2, 0.28f, 1.3f, w.Plain, side < 0, side > 0);
                float edge = run / 2 + 0.008f;
                if (s == 2 || inner) IberianCourses(m, f, -edge, edge, s == 2 ? 1.4f : top + 0.3f, high - 0.4f, w);
                else IberianCoursesBeside(m, f, 0.95f, edge, 1.4f, high - 0.4f, w);
                if (w.Look != 1) continue;
                // Low down the corners towards the passage and the town are plain.
                float left = s switch { 0 => side < 0 ? 1.3f : top, 1 => side > 0 ? 1.3f : top, _ => top }, right = s switch { 0 => side > 0 ? 1.3f : top, 3 => side < 0 ? 1.3f : top, _ => top };
                IberianQuoins(m, f, s, run / 2, high, w.Dressed, left, right);
            }
            if (!m.Far) IberianCornice(m, x0, x1, tz0, tz1, high - 0.3f, 0.12f, 0.24f, w.Dressed);
            IberianCrown(m, x0, x1, tz0, tz1, high, 0.45f, w.Wall, w.Tint, w.Dressed, 0.95f, 1.1f, 1.4f, !roofed);
            float rise = wide * 0.36f;
            if (roofed) IberianHip(m, x0 + 0.56f, x1 - 0.56f, tz0 + 0.56f, tz1 - 0.56f, high + 0.5f, rise, 0, w.Clay, 0.62f);
            Flagpole(m, cx, roofed ? high + 0.4f + rise : high, cz, roofed ? 2.2f : 4.6f, w.Timber);
            m.Anchor("torch", new(side * 2.9f, 2.7f, z1 + 0.4f), Vector3.UnitZ);
            if (!m.Near) continue;
            m.Beam(KitMaterial.Timber, w.Timber, new(side * 2.9f, 2.05f, z1 - 0.05f), new(side * 2.9f, 2.6f, z1 + 0.4f), 0.08f, 0.08f);
            // The leaves of the gate, thrown back against the walls of the passage.
            float px = side * 2.12f, ix = side * 1.98f;
            m.Box(KitMaterial.Planks, w.Timber, new(Math.Min(px, ix), 0.05f, z0 + 0.6f), new(Math.Max(px, ix), 3.1f, z0 + 2.6f));
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);
        if (!m.Far)
        {
            // The portcullis, high enough for a rider.
            int bars = m.Pick(9, 5, 0);
            for (int i = 0; i < bars; i++)
            {
                float x = 2.2f * (2 * (i + 0.5f) / bars - 1);
                m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.72f, 0.66f), new(x, 3.0f, z1 - 1.0f), new(x, 4.75f, z1 - 1.0f), 0.075f, 0.075f, false);
            }
            for (int k = 0; k < m.Pick(3, 1, 0); k++) m.Beam(KitMaterial.Timber, w.Timber, new(-2.2f, 3.15f + k * 0.5f, z1 - 1.0f), new(2.2f, 3.15f + k * 0.5f, z1 - 1.0f), 0.11f, 0.11f, false);
        }
        m.Mesh.Footprint = new(tx, 5.0f);
        return m.Mesh;
    }

    // ---- Keep -------------------------------------------------------------------------------------

    /// <summary>A small round turret that hangs on a wall or a corner and rises above its top.</summary>
    /// <param name="y0">Where it reaches its full width; it tapers off below that.</param>
    private static void IberianBartizan(Mason m, float x, float z, float r, float y0, float y1, int merlons, in IberianWorks w)
    {
        int sides = m.Pick(8, 6, 5);
        if (m.Far)
        {
            m.Lathe(w.Wall, w.Tint, x, z, sides, [new(0.1f, y0 - 1.7f * r), new(r, y0), new(r, y1 + 0.9f), new(0.05f, y1 + 0.9f)], true, 0.5f);
            return;
        }
        if (m.Middle) m.Lathe(KitMaterial.Ashlar, w.Dressed, x, z, sides, [new(r * 0.3f, y0 - 1.7f * r), new(r, y0)], true, 0.5f);
        else m.Lathe(KitMaterial.Ashlar, w.Dressed, x, z, sides, [new(0.1f, y0 - 1.8f * r), new(r * 0.5f, y0 - 1.25f * r), new(r * 0.5f, y0 - 1.05f * r), new(r * 0.78f, y0 - 0.7f * r), new(r * 0.78f, y0 - 0.45f * r), new(r * 1.06f, y0 - 0.14f), new(r * 1.06f, y0 + 0.08f), new(r, y0 + 0.1f)], true, 0.5f);
        IberianDrum(m, x, z, r, r, y0, y1, sides, w);
        IberianRoundCrown(m, x, z, r, y1, 0.34f, merlons, w.Wall, w.Tint, w.Dressed, 0.6f, 0.9f, sides);
    }

    /// <summary>
    /// The torre del homenaje of a castle, where the lord took the oaths of his men, in the ring of a low
    /// outer wall. In golden stone with turrets half way along its sides as well, after Segovia; in brick
    /// of two colours, after Coca; or plain and heavy with a room for the watch on top.
    /// </summary>
    private static KitMesh IberianKeep(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian keep", seed, lod);
        int plan = (seed & 0x7fffffff) % 3;
        IberianWorks w = plan switch { 0 => IberianWorks.Make(1, rng), 1 => IberianWorks.Make(3, rng), _ => IberianWorks.Of(seed) };
        IberianOrder o = w.Arches;
        const float ring = 10.4f;
        float a = plan == 1 ? 5.9f : Draw(rng, 5.6f, 6.4f), b = plan == 1 ? 5.9f : Draw(rng, 5.4f, 6.2f), top = Draw(rng, plan == 0 ? 21 : 18.5f, plan == 0 ? 24 : 21.5f), low = Draw(rng, 4.6f, 5.4f), cz = -0.9f;

        // ---- The outer ring, seen from inside too.
        var gate = new IberianPortal(0, 0, 2.6f, 3.6f, Fill.Door, o with { Band = 0.42f, Steps = (1, 5) }) { Margin = 0.3f, Alfiz = 0.2f, Frame = w.Dressed, FieldTint = w.Look == 1 ? w.Dressed : Rgb(0.84f, 0.45f, 0.32f), Field = w.Look == 1 ? KitMaterial.Ashlar : KitMaterial.Plaster, Leaf = w.Timber };
        const float thick = 0.7f, inside = ring - thick;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -ring, ring, -ring, ring);
            // From afar the merlons are a wall that is somewhat higher.
            float high = m.Far ? low + 0.95f : low;
            m.Wall(f, 2 * ring, high, s == 0 && m.Near ? [gate.Hole] : [], w.Wall, w.Tint, false);
            if (m.Far)
            {
                float e = s % 2 == 0 ? ring : ring - thick;
                m.Quad(w.Wall, w.Tint, f.At(-e, high), f.At(e, high), f.At(e, high, -thick), f.At(-e, high, -thick));
            }
            else IberianMerlons(m, f, -ring, ring, low, thick, w.Wall, w.Tint, w.Dressed, 0.6f, 0.95f, m.Middle ? 2.2f : 1.6f, s % 2 == 0 ? 1 : 2);
            if (s == 0) IberianGate(m, f, gate);
            var (g, wide) = IberianInside(s, new(-inside, -inside, inside, inside));
            m.Quad(w.Wall, Times(w.Tint, 0.92f), g.At(-wide / 2, 0), g.At(wide / 2, 0), g.At(wide / 2, high), g.At(-wide / 2, high));
            if (s == 0) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) IberianCourses(m, f, k < 0 ? 1.2f - ring : 2.3f, k < 0 ? -2.3f : ring - 1.2f, 0.6f, low, w);
            else IberianCourses(m, f, 1.2f - ring, ring - 1.2f, 0.6f, low, w);
        }
        m.Quad(KitMaterial.Cobble, Times(w.Stone, 0.95f), new(-inside, 0.04f, inside), new(inside, 0.04f, inside), new(inside, 0.04f, -inside), new(-inside, 0.04f, -inside));
        foreach (int i in (ReadOnlySpan<int>)[-1, 1])
            foreach (int j in (ReadOnlySpan<int>)[-1, 1])
            {
                const float r = 1.75f;
                float x = i * (ring - 1.0f), z = j * (ring - 1.0f), y = low + 1.6f;
                int sides = m.Pick(12, 6, 4);
                if (!m.Far) m.Lathe(w.Foot, w.Stone, x, z, sides, [new(r + 0.25f, 0), new(r, 1.2f)], true, 0.5f);
                IberianDrum(m, x, z, r, r, m.Far ? 0 : 1.2f, y, sides, w);
                IberianRoundCrown(m, x, z, r, y, 0.4f, 8, w.Wall, w.Tint, w.Dressed, 0.6f, 0.95f, sides);
            }
        // Behind the gate the wall is wide enough for a chamber, or the leaves would show from the court.
        if (m.Near) m.Box(w.Wall, Times(w.Tint, 0.95f), new(-1.9f, 0, inside - 0.5f), new(1.9f, 4.3f > low ? low : 4.3f, inside), Sides.Bottom | Sides.Front);

        // ---- The great tower.
        using (m.At(0, 0, cz))
        {
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -a, a, -b, b);
                float wide = s % 2 == 0 ? 2 * a : 2 * b;
                var cut = new List<Opening>();
                foreach (float y in plan == 0 ? [low + 3.2f, top - 4.4f] : (float[])[low + 3.2f, top * 0.5f + 2.2f, top - 4.4f])
                    // With a turret on the middle of the side the lights stand to either side of it.
                    if (plan == 0) { cut.Add(IberianPane(-wide * 0.2f, y, 1.2f, 2.0f)); cut.Add(IberianPane(wide * 0.2f, y, 1.2f, 2.0f)); }
                    else cut.Add(IberianPane(0, y, 1.6f, 2.4f));
                m.Wall(f, wide, top, m.Near ? cut : [], w.Wall, w.Tint, false);
                foreach (Opening c in cut) IberianTwin(m, f, c.X, c.Y, c.W, c.H, o, 2, false);
                if (m.Far) continue;
                float edge = wide / 2 + 0.008f, gap = plan == 0 ? wide * 0.2f + 0.8f : 1.05f;
                IberianCoursesBeside(m, f, gap, edge, 1.0f, top - 0.8f, w);
                if (w.Look == 1) IberianQuoins(m, f, s, wide / 2, plan == 2 ? top : top * 0.62f, w.Dressed, 0, 0);
                m.Slab(f, KitMaterial.Ashlar, w.Dressed, -wide / 2, wide / 2, low + 2.0f, low + 2.25f, s % 2 == 0 ? 0.14f : 0.12f);
                if (plan == 2)
                {
                    // A box on brackets over the middle of the side, open below for stones and pitch.
                    m.Slab(f, w.Wall, w.Tint, -1.5f, 1.5f, top - 1.5f, top, 0.8f);
                    Corbels(m, f, -1.5f, 1.5f, top - 1.5f, 0.8f, w.Dressed, 0.75f);
                    IberianMerlons(m, new Facade(f.Origin + f.Out * 0.8f, f.Right), -1.5f, 1.5f, top, 0.4f, w.Wall, w.Tint, w.Dressed, 0.9f, 1.0f, 1.5f);
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Box(w.Wall, w.Tint, Vector3.Min(f.At(k * 1.5f, top, 0), f.At(k * 1.15f, top + 0.9f, 0.4f)), Vector3.Max(f.At(k * 1.5f, top, 0), f.At(k * 1.15f, top + 0.9f, 0.4f)));
                }
                else if (m.Near) Corbels(m, f, -wide / 2 + 1.6f, wide / 2 - 1.6f, top, 0.25f, w.Dressed, 0.85f);
            }
            float over = plan == 2 ? 0 : 0.25f;
            if (over > 0) m.Box(KitMaterial.Ashlar, w.Dressed, new(-a - over, top, -b - over), new(a + over, top + 0.2f, b + over), Sides.None);
            float deck = top + (over > 0 ? 0.2f : 0);
            if (m.Far && plan < 2) m.Block(w.Wall, w.Tint, 0, deck, 0, 2 * (a + over), 1.3f, 2 * (b + over));
            else IberianCrown(m, -a - over, a + over, -b - over, b + over, deck, 0.5f, w.Wall, w.Tint, w.Dressed, 0.9f, 1.1f, m.Middle ? 1.8f : 1.45f);
            if (plan < 2)
            {
                float r = plan == 0 ? 1.45f : 1.7f, foot = plan == 0 ? top * 0.62f + 1 : top * 0.45f, rise = deck + (plan == 0 ? 3.4f : 2.6f);
                foreach (int i in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int j in (ReadOnlySpan<int>)[-1, 1])
                        IberianBartizan(m, i * (a - 0.1f), j * (b - 0.1f), r, foot, rise, plan == 0 ? 8 : 9, w);
                if (!m.Far && plan == 0)
                    for (int s = 0; s < 4; s++)
                    {
                        Vector3 at = Facade.Around(s, -a, a, -b, b).At(0, 0, 0.1f);
                        IberianBartizan(m, at.X, at.Z, 1.15f, foot + 1.5f, deck + 2.2f, 7, w);
                    }
                if (plan == 1)
                {
                    float c = 3.2f;
                    IberianHip(m, -c, c, -c, c, deck + 0.7f, 1.5f, 0.2f, w.Clay, 0.8f);
                    for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -c, c, -c, c, deck), 2 * c, 0.75f, [], w.Wall, w.Tint, false);
                }
                Flagpole(m, 0, deck + (plan == 1 ? 2.0f : 0), 0, plan == 1 ? 4.5f : 7, w.Timber);
            }
            else using (m.At(0, 0, 0)) IberianTop(m, 2, Math.Min(a, b), deck, w);
            // The way in, a floor up as in any keep, at the head of a flight of steps along the wall.
            var way = Facade.Around(0, -a, a, -b, b);
            IberianDoorway(m, way, plan == 0 ? 0 : 0, 0.05f, 1.5f, 2.9f, o, w.Timber);
        }
        foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(k * (gate.Half + 0.4f), 2.6f, ring + 0.35f), Vector3.UnitZ);
        if (m.Near) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, w.Timber, new(k * (gate.Half + 0.4f), 1.95f, ring - 0.05f), new(k * (gate.Half + 0.4f), 2.5f, ring + 0.35f), 0.08f, 0.08f);
        m.Mesh.Footprint = new(11.4f, 11.4f);
        return m.Mesh;
    }

    // ---- Lighthouse -------------------------------------------------------------------------------

    /// <summary>
    /// The stage where the fire burns, open to all sides at every level of detail, or its light would be
    /// walled in from afar.
    /// </summary>
    private static void IberianHearth(Mason m, float half, float y, float h, int bays, float thick, in IberianOrder o)
    {
        if (m.Far)
        {
            float p = half * 0.36f, spring = h * 0.64f;
            foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                    m.Block(o.Wall, o.Tint, a * (half - p / 2), y, b * (half - p / 2), p, spring, p, Sides.Bottom | Sides.Top);
            m.Block(o.Wall, o.Tint, 0, y + spring, 0, 2 * half, h - spring, 2 * half, Sides.Top);
        }
        else IberianBelfry(m, 0, 0, half, y, h, bays, thick, o, false);
        IberianCresset(m, y);
    }

    /// <summary>An iron basket on a stump of masonry, and the place of the flames. The fire itself is the renderer's.</summary>
    private static void IberianCresset(Mason m, float y)
    {
        m.Anchor("beacon", new(0, y + 1.45f, 0), Vector3.UnitY);
        if (m.Far) return;
        uint iron = Rgb(0.45f, 0.36f, 0.32f);
        m.Block(KitMaterial.Rubble, Rgb(0.7f, 0.62f, 0.55f), 0, y, 0, 0.8f, 0.7f, 0.8f);
        m.Lathe(KitMaterial.Iron, iron, 0, 0, m.Pick(8, 5, 4), [new(0.2f, y + 0.68f), new(0.26f, y + 0.85f), new(0.62f, y + 1.3f), new(0.66f, y + 1.45f), new(0.54f, y + 1.45f), new(0.03f, y + 1.2f)]);
    }

    /// <summary>
    /// A tower with a fire on it to steer by. Four kinds: the Roman one of Hercules at Coruna with the
    /// band of its lost ramp winding up it, a whitewashed tower in three steps, a round watchtower of the
    /// Moorish coast with an open basket, and a minaret of brick lacework that got a hearth for its bells.
    /// </summary>
    private static KitMesh IberianLighthouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian lighthouse", seed, lod);
        int look = (seed & 0x7fffffff) % 4;
        IberianWorks w = IberianWorks.Make(look switch { 0 => 1, 1 => 0, 2 => Chance(rng, 0.5f) ? 2 : 0, _ => 3 }, rng);
        if (look == 1) w = w with { Wall = KitMaterial.Plaster, Tint = IberianLime(rng), Dressed = Rgb(1, 0.93f, 0.80f) };
        if (look == 0) w = w with { Tint = Mix(w.Tint, Rgb(0.92f, 0.90f, 0.86f), 0.5f), Dressed = Mix(w.Dressed, White, 0.4f) };
        // On white walls the rings of the arches are of one colour.
        IberianOrder o = look == 1 ? w.Arches with { A = w.Arches.B } : w.Arches, open = o with { Band = 0.2f, Shaft = 0.13f, Steps = (1, 3) };
        uint pale = Rgb(1, 0.95f, 0.84f), skirt = IberianSkirt(rng);
        float half = look switch { 0 => 4.1f, 1 => 3.7f, 2 => 4.0f, _ => 3.3f }, top = look switch { 0 => Draw(rng, 16, 18.5f), 1 => Draw(rng, 11.5f, 13.5f), 2 => Draw(rng, 13.5f, 16), _ => Draw(rng, 15, 18) };
        var door = new IberianPortal(0, 0, 1.4f, 2.6f, Fill.Door, o) { Margin = 0.2f, Alfiz = 0.14f, Frame = w.Dressed, FieldTint = look == 1 ? skirt : Rgb(0.84f, 0.45f, 0.32f), Leaf = look == 1 ? Mix(skirt, w.Timber, 0.4f) : w.Timber };
        if (look == 0) door = door with { Order = o with { Head = IberianHead.Round }, Field = KitMaterial.Ashlar, FieldTint = w.Dressed };

        if (look == 2)
        {
            // Battered and almost blind; the stair inside starts at a door above the reach of pirates.
            int sides = m.Pick(20, 12, 8);
            float neck = half * 0.84f;
            m.Lathe(w.Foot, w.Stone, 0, 0, sides, [new(half + 0.3f, 0), new(half, 1.6f)], true, 0.5f);
            IberianDrum(m, 0, 0, half, neck, 1.6f, top, sides, w);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, sides, [new(neck, top - 0.4f), new(neck + 0.16f, top - 0.28f), new(neck + 0.16f, top - 0.06f), new(neck, top)], true, 0.5f);
            IberianRoundCrown(m, 0, 0, neck, top, 0.45f, 12, w.Wall, w.Tint, w.Dressed, 0.9f, 1.1f, sides);
            float up = 4.4f;
            IberianHatch(m, default, 0, half - (half - neck) * (up + 0.6f) / top, sides, up, 1.1f, 2.1f, w.Dressed, w.Timber);
            for (int i = 0; i < 4; i++) IberianLight(m, default, QuarterTurn * i, half - (half - neck) * 0.72f, sides, top * 0.68f, 0.55f, 1.3f, w.Dressed);
            // Steps up to it along the wall, ending in a landing one could cut away.
            int steps = m.Pick(12, 5, 1);
            float z0 = half * 0.80f, z1 = half + 0.85f;
            m.Box(w.Foot, w.Stone, new(-0.9f, 0, z0), new(0.9f, up, z1), Sides.Bottom | Sides.Back);
            for (int i = 0; i < steps; i++)
            {
                float x0 = 0.9f + 3.1f * i / steps, x1 = 0.9f + 3.1f * (i + 1) / steps, y = m.Far ? up * 0.5f : up * (1 - (i + 1f) / (steps + 1));
                m.Box(w.Foot, w.Stone, new(x0, 0, 0.6f), new(x1, y, z1), Sides.Bottom | Sides.Left);
            }
            // The turret for the basket.
            float drum = neck * 0.52f, high = top + 4.2f;
            IberianDrum(m, 0, 0, drum, drum, top, high, sides, w);
            IberianRoundCrown(m, 0, 0, drum, high, 0.34f, 8, w.Wall, w.Tint, w.Dressed, 0.5f, 0.7f, sides);
            IberianLight(m, default, 0, drum, sides, top + 1.3f, 0.5f, 1.2f, w.Dressed);
            // It stands above the merlons so that no ship finds one between itself and the light.
            m.Block(w.Foot, w.Stone, 0, high, 0, 1.1f, 1.0f, 1.1f, Sides.Bottom);
            IberianCresset(m, high + 0.9f);
            m.Mesh.Footprint = new(4.4f, 4.9f);
            return m.Mesh;
        }

        // ---- The shaft.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half);
            var twins = new List<Opening>();
            var slits = new List<Opening>();
            if (look == 0)
            {
                // Doors that once opened from the ramp follow it round the tower.
                for (int i = 0; i < 2; i++) slits.Add(IberianSlit(0, 5.4f + (top - 8.0f) * (s + 4 * i) / 8f, 0.85f, 1.7f, w.Dressed) with { Uprights = 0, Levels = 1 });
            }
            else
            {
                int rows = look == 1 ? 2 : 3;
                for (int i = 0; i < rows; i++) twins.Add(IberianPane(0, 4.3f + (top - 6.0f) * i / rows, look == 1 ? 1.1f : 1.4f, look == 1 ? 1.7f : 2.2f));
            }
            var holes = new List<Opening>(slits);
            if (m.Near) { holes.AddRange(twins); if (s == 0) holes.Add(door.Hole); }
            m.Wall(f, 2 * half, top, holes, w.Wall, w.Tint, false);
            foreach (Opening c in twins) IberianTwin(m, f, c.X, c.Y, c.W, c.H, o, look == 1 ? 1 : 2, s == 0);
            if (s == 0) IberianGate(m, f, door);
            if (m.Far) continue;
            float edge = half + 0.008f;
            if (look == 1)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    if (s != 0 && k > 0) continue;
                    m.Quad(KitMaterial.Plaster, skirt, f.At(k < 0 ? -edge : door.Half, 0, 0.008f), f.At(k > 0 || s != 0 ? edge : -door.Half, 0, 0.008f), f.At(k > 0 || s != 0 ? edge : -door.Half, 0.95f, 0.008f), f.At(k < 0 ? -edge : door.Half, 0.95f, 0.008f));
                }
            if (look == 0) IberianQuoins(m, f, s, half, top, w.Dressed, 0, 0);
            if (look != 3) continue;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                float c = k * half * 0.62f, r = half * 0.27f;
                m.Quad(KitMaterial.Plaster, Rgb(0.86f, 0.72f, 0.55f), f.At(c - r, 4.0f, 0.008f), f.At(c + r, 4.0f, 0.008f), f.At(c + r, top - 1.6f, 0.008f), f.At(c - r, top - 1.6f, 0.008f));
                if (m.Near) IberianNet(m, f, c - r, c + r, 4.0f, top - 1.6f, 3, 0.12f, KitMaterial.Brick, White);
            }
        }
        if (look == 0)
        {
            // The ramp itself is long gone; its bed still goes round as a sloping band.
            const int turns = 7;
            const float proud = 0.3f, thick = 0.55f;
            float y0 = 3.6f, step = (top - 1.6f - y0) / turns;
            for (int k = 0; k < turns; k++)
            {
                Facade f = Facade.Around(k % 4, -half, half, -half, half);
                float ya = y0 + step * k, yb = ya + step, l = -half - (k == 0 ? -0.03f : proud), r = half + (k == turns - 1 ? -0.03f : proud);
                Vector3 a = f.At(l, ya, proud), b = f.At(r, yb, proud), up = Vector3.UnitY * thick, wa = f.At(-half, ya, -0.01f), wb = f.At(half, yb, -0.01f);
                m.Quad(KitMaterial.Ashlar, w.Dressed, a, b, b + up, a + up);
                m.Quad(KitMaterial.Ashlar, w.Dressed, a + up, b + up, wb + up, wa + up);
                m.Quad(KitMaterial.Ashlar, Times(w.Dressed, 0.7f), wa, wb, b, a);
                if (k == 0) m.Quad(KitMaterial.Ashlar, w.Dressed, wa, a, a + up, wa + up);
                if (k == turns - 1) m.Quad(KitMaterial.Ashlar, w.Dressed, b, wb, wb + up, b + up);
            }
        }
        IberianCornice(m, -half, half, -half, half, top, 0.25f, 0.35f, w.Dressed);
        float y1 = top + 0.35f;

        // ---- What stands on it.
        if (look == 0)
        {
            // Eight sides, then the hearth under a low vault.
            float r = 2.9f, h = 4.6f;
            IberianCrown(m, -half, half, -half, half, y1, 0.35f, w.Wall, w.Tint, w.Dressed, 0.7f, 0.35f, 2.6f);
            m.Lathe(w.Wall, w.Tint, 0, 0, 8, [new(r, y1), new(r, y1 + h)], false, 0.5f);
            for (int i = 0; i < 4; i++) IberianLight(m, default, QuarterTurn * i, r, 8, y1 + 1.5f, 0.6f, 1.6f, w.Dressed);
            if (m.Far) m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, 8, [new(r, y1 + h), new(0.05f, y1 + h + 0.32f)], false, 0.5f);
            else m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, 8, [new(r - 0.05f, y1 + h - 0.05f), new(r + 0.22f, y1 + h + 0.1f), new(r + 0.22f, y1 + h + 0.32f), new(0.05f, y1 + h + 0.32f)], false, 0.5f);
            float y2 = y1 + h + 0.32f;
            IberianHearth(m, 1.85f, y2, 4.0f, 1, 0.42f, open with { Head = IberianHead.Round, Shaft = 0 });
            IberianCornice(m, -1.85f, 1.85f, -1.85f, 1.85f, y2 + 4.0f, 0.18f, 0.22f, w.Dressed);
            m.Lathe(KitMaterial.Ashlar, w.Dressed, 0, 0, m.Pick(12, 8, 6), m.Near ? [new(1.75f, y2 + 4.2f), new(1.6f, y2 + 4.9f), new(1.05f, y2 + 5.5f), new(0.05f, y2 + 5.8f)] : m.Middle ? [new(1.75f, y2 + 4.2f), new(1.2f, y2 + 5.4f), new(0.05f, y2 + 5.8f)] : [new(1.75f, y2 + 4.2f), new(0.05f, y2 + 5.8f)]);
        }
        else
        {
            IberianCrown(m, -half, half, -half, half, y1, 0.4f, w.Wall, w.Tint, w.Dressed, 0.8f, 1.0f, 1.5f, look == 1);
            float a = half * 0.6f, stage = look == 1 ? 4.6f : 0, y2 = y1 + stage;
            if (look == 1)
            {
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -a, a, -a, a, y1);
                    Opening c = s == 2 ? new(0, 0.10f, 0.9f, 1.9f, Head.Round, Fill.Dark) { FrameMaterial = KitMaterial.Plaster, FrameTint = skirt, Frame = 0.16f } : IberianPane(0, 1.9f, 1.0f, 1.6f);
                    m.Wall(f, 2 * a, stage, s == 2 || m.Near ? [c] : [], w.Wall, w.Tint, false);
                    if (s != 2) IberianTwin(m, f, c.X, c.Y, c.W, c.H, o, 1, s == 0);
                }
                IberianCornice(m, -a, a, -a, a, y2, 0.2f, 0.25f, w.Dressed);
                y2 += 0.25f;
                a *= 0.86f;
            }
            else a = half * 0.68f;
            float h = look == 1 ? 3.7f : 4.8f;
            IberianHearth(m, a, y2, h, look == 1 || !m.Near ? 1 : 2, look == 1 ? 0.36f : 0.42f, look == 1 ? open with { Shaft = 0 } : open);
            y2 += h;
            IberianCornice(m, -a, a, -a, a, y2, 0.22f, 0.24f, w.Dressed);
            y2 += 0.24f;
            if (look == 1) IberianHip(m, -a, a, -a, a, y2 + 0.08f, a * 0.8f, 0.3f, w.Clay, 0.55f);
            else
            {
                IberianCrown(m, -a, a, -a, a, y2, 0.32f, w.Wall, w.Tint, w.Dressed, 0.4f, 0.8f, 1.3f);
                IberianDome(m, 0, 0, a * 0.62f, y2, 0.5f, w.Wall, w.Tint, KitMaterial.Plaster, Rgb(0.42f, 0.62f, 0.66f), w.Dressed, 1.0f);
            }
        }
        m.Mesh.Footprint = new(4.45f, 4.45f);
        return m.Mesh;
    }

    // ---- Arch of honour ---------------------------------------------------------------------------

    /// <summary>
    /// Three horseshoe gates side by side with nothing behind them, put up for a victory: the middle one
    /// for the king, those beside it for his people.
    /// </summary>
    private static KitMesh IberianTriumph(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian arch", seed, lod);
        IberianWorks w = IberianWorks.Make(rng.NextInt(3) switch { 0 => 0, 1 => 1, _ => 3 }, rng);
        IberianOrder o = w.Arches with { Shaft = 0 };
        const float z = 2.4f, bx = 3.35f, ex = 7.7f;
        float mid = 6.5f, top = Draw(rng, 9.4f, 10.6f), side = Draw(rng, 6.6f, 7.4f), low = 4.6f;
        bool lobed = Chance(rng, 0.5f), blue = Chance(rng, 0.4f);
        uint pale = Rgb(1, 0.95f, 0.84f), field = blue ? Rgb(0.32f, 0.46f, 0.66f) : Rgb(0.80f, 0.40f, 0.29f);

        // ---- The king's gate.
        Facade front = new(new(0, 0, z), Vector3.UnitX);
        IberianArcade(m, front, -bx, bx, 0, 2.1f, mid, 1, 2 * z, o with { Band = 0.78f, Steps = (2, 6) }, 0, 0, true);
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -bx, bx, -z, z), upper = Facade.Around(s, -bx, bx, -z, z, mid);
            m.Wall(upper, 2 * bx, top - mid, [], w.Wall, w.Tint, false);
            if (m.Far) continue;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, KitMaterial.Ashlar, w.Dressed, k * (bx - 0.2f) - 0.2f, k * (bx - 0.2f) + 0.2f, 0, mid - 0.13f, 0.22f);
            m.Slab(f, KitMaterial.Ashlar, w.Dressed, -bx, bx, mid - 0.13f, mid + 0.17f, 0.24f);
            float y0 = mid + 0.3f, y1 = top - 0.55f;
            m.Quad(KitMaterial.Plaster, field, f.At(-bx + 0.3f, y0, 0.01f), f.At(bx - 0.3f, y0, 0.01f), f.At(bx - 0.3f, y1, 0.01f), f.At(-bx + 0.3f, y1, 0.01f));
            IberianNet(m, f, -bx + 0.3f, bx - 0.3f, y0, y1, m.Near ? 8 : 5, 0.12f, KitMaterial.Plaster, pale);
            m.Slab(f, KitMaterial.Ashlar, w.Dressed, -bx, bx, top - 0.45f, top - 0.2f, 0.17f);
            if (s == 0) IberianArms(m, new Facade(f.Origin + f.Out * 0.1f, f.Right), 0, (y0 + y1) / 2, 1.7f, w.Dressed, Dye(rng));
        }
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -bx, bx, -z, z), 2 * z, top, [], w.Wall, w.Tint, false);
        IberianCrown(m, -bx, bx, -z, z, top, 0.45f, w.Wall, w.Tint, w.Dressed, 0.6f, 1.05f, 1.35f, true);

        // ---- The gates beside it.
        const float zs = z - 0.35f;
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
        {
            float x0 = k < 0 ? -ex : bx, x1 = k < 0 ? -bx : ex, wide = ex - bx;
            var f0 = new Facade(new(0, 0, zs), Vector3.UnitX);
            IberianArcade(m, f0, x0, x1, 0, 1.9f, low, 1, 2 * zs, o with { Head = lobed ? IberianHead.Lobed : IberianHead.Horseshoe, Lobes = 7, Band = 0.42f, Steps = (1, 5) }, 0, 0, true);
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, x0, x1, -zs, zs), upper = Facade.Around(s, x0, x1, -zs, zs, low);
                m.Wall(upper, wide, side - low, [], w.Wall, w.Tint, false);
                if (m.Far) continue;
                m.Slab(f, KitMaterial.Ashlar, w.Dressed, -wide / 2, wide / 2, low - 0.08f, low + 0.14f, 0.16f);
                // Blind arches over the gate.
                IberianArcadeBlind(m, f, -wide / 2 + 0.35f, wide / 2 - 0.35f, low + 0.35f, side - 0.35f, 4, field, pale);
            }
            Facade end = Facade.Around(k < 0 ? 3 : 1, x0, x1, -zs, zs);
            m.Wall(end, 2 * zs, side, [], w.Wall, w.Tint, false);
            IberianCourses(m, end, -zs, zs, 0.8f, side - 0.3f, w, true);
            for (int s = 0; s < 4; s++)
            {
                if (s == (k < 0 ? 1 : 3)) continue;
                Facade f = Facade.Around(s, x0, x1, -zs, zs);
                float run = s % 2 == 0 ? wide / 2 : zs;
                IberianMerlons(m, f, -run, run, side, 0.42f, w.Wall, w.Tint, w.Dressed, 0.5f, 0.95f, 1.35f, s % 2 == 0 ? 1 : 2);
            }
            m.Quad(KitMaterial.Brick, Rgb(0.9f, 0.85f, 0.8f), new(x0, side + 0.05f, zs - 0.3f), new(x1, side + 0.05f, zs - 0.3f), new(x1, side + 0.05f, -zs + 0.3f), new(x0, side + 0.05f, -zs + 0.3f));
            m.Anchor("torch", new(k * (bx - 0.2f), 2.9f, z + 0.6f), Vector3.UnitZ);
            if (m.Near) m.Beam(KitMaterial.Timber, w.Timber, new(k * (bx - 0.2f), 2.25f, z + 0.15f), new(k * (bx - 0.2f), 2.8f, z + 0.6f), 0.08f, 0.08f);
        }
        Flagpole(m, 0, top, 0, 4.5f, w.Timber);
        m.Mesh.Footprint = new(8, 3);
        return m.Mesh;
    }

    /// <summary>A row of blind arches: coloured panes under round heads with a slim shaft between each two.</summary>
    private static void IberianArcadeBlind(Mason m, in Facade f, float x0, float x1, float y0, float y1, int bays, uint field, uint rib)
    {
        if (m.Far) return;
        float bay = (x1 - x0) / bays, r = bay * 0.40f, rise = Math.Min(r, (y1 - y0) * 0.6f), spring = y1 - rise;
        for (int i = 0; i < bays; i++)
        {
            float x = x0 + bay * (i + 0.5f);
            m.Poly(KitMaterial.Plaster, Times(field, 0.8f), m.Near
                ? [f.At(x - r, y0, 0.012f), f.At(x + r, y0, 0.012f), f.At(x + r, spring, 0.012f), f.At(x + r * 0.7f, spring + rise * 0.7f, 0.012f), f.At(x, y1, 0.012f), f.At(x - r * 0.7f, spring + rise * 0.7f, 0.012f), f.At(x - r, spring, 0.012f)]
                : [f.At(x - r, y0, 0.012f), f.At(x + r, y0, 0.012f), f.At(x + r, spring, 0.012f), f.At(x, y1, 0.012f), f.At(x - r, spring, 0.012f)]);
            if (m.Near && i > 0) m.Slab(f, KitMaterial.Plaster, rib, x - bay / 2 - 0.06f, x - bay / 2 + 0.06f, y0, spring + 0.1f, 0.1f);
        }
    }
}
