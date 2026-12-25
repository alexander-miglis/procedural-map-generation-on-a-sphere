// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Iberian houses built round a court of arches on two floors: monasteries and colleges.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>Two floors of galleries round a court, with their paving, but without the roof.</summary>
    /// <param name="c">The court: x0, z0, x1, z1.</param>
    /// <param name="low">Floor of the upper gallery, and <paramref name="high"/> its ceiling.</param>
    /// <param name="secluded">Nobody sees it from the street, so that its arches need not be open at the middle distance.</param>
    private static void IberianCloister(Mason m, Vector4 c, float low, float high, float deep, float bay, in IberianOrder below, uint oak, uint door, uint paving, bool secluded = false)
    {
        const float rail = 0.9f;
        // From a hill one looks over the roofs into the upper gallery at most.
        if (!m.Far) IberianGalleries(m, c, 0, low * 0.54f, low, deep, true, bay, 0.46f, below with { Painted = secluded }, oak, door);
        else
            for (int s = 0; s < 4; s++)
            {
                var (f, wide) = IberianInside(s, c);
                m.Quad(below.Wall, Times(below.Tint, 0.6f), f.At(-wide / 2, 0), f.At(wide / 2, 0), f.At(wide / 2, low), f.At(-wide / 2, low));
            }
        // Scallops are for those who walk below; up here plain arches on plain shafts will do.
        var above = below with { Head = below.Head == IberianHead.Keel ? IberianHead.Keel : IberianHead.Round, Band = 0, Shaft = 0.1f, Steps = (1, 3), Painted = true, Plain = true };
        IberianGalleries(m, c, low, low + rail + (high - low - rail) * 0.42f, high, deep, true, bay, 0.36f, above, oak, door, rail);
        m.Quad(KitMaterial.Cobble, paving, new(c.X - deep, 0.05f, c.W + deep), new(c.Z + deep, 0.05f, c.W + deep), new(c.Z + deep, 0.05f, c.Y - deep), new(c.X - deep, 0.05f, c.Y - deep));
        if (m.Far) return;
        float t = m.Near ? 0.36f : 0.02f, y = low + 0.02f;
        for (int s = 0; s < 4; s++)
        {
            var (f, wide) = IberianInside(s, c);
            float a = wide / 2;
            if (m.Near) m.Quad(KitMaterial.Brick, White, f.At(-a - t, y, -t), f.At(a + t, y, -t), f.At(a + deep, y, -deep), f.At(-a - deep, y, -deep));
            if (s % 2 == 1) a -= 0.09f;
            m.Slab(f, KitMaterial.Ashlar, below.Marble, -a, a, low - 0.12f, low + 0.08f, 0.09f);
        }
    }

    /// <summary>
    /// A long wall of two storeys. A wall is cut along the edges of all its windows from end to end, so
    /// that two low ones take far fewer pieces than one high one.
    /// </summary>
    /// <param name="openings">Those of the lower storey first.</param>
    private static void IberianStoreys(Mason m, in Facade f, float wide, float low, float h, List<Opening> openings, KitMaterial wall, uint tint)
    {
        if (!m.Near)
        {
            m.Wall(f, wide, h, openings, wall, tint);
            return;
        }
        m.Wall(f, wide, low, openings.Where(o => o.Y < low).ToList(), wall, tint, false);
        m.Wall(new Facade(f.At(0, low), f.Right), wide, h - low, openings.Where(o => o.Y >= low).Select(o => o with { Y = o.Y - low }).ToList(), wall, tint);
    }

    /// <summary>The tree that points to heaven from the middle of a cloister.</summary>
    private static void IberianCypress(Mason m, float x, float z, float y, float h)
    {
        uint green = Times(Rgb(0.17f, 0.30f, 0.15f), (float)m.Trim.Range(0.9, 1.15));
        float r = h * 0.085f;
        if (m.Near) m.Lathe(KitMaterial.Timber, Rgb(0.7f, 0.62f, 0.55f), x, z, 5, [new(0.16f, y), new(0.13f, y + h * 0.12f)]);
        m.Lathe(KitMaterial.Thatch, green, x, z, m.Pick(7, 5, 4), m.Near
            ? [new(0.08f, y + h * 0.06f), new(r * 0.8f, y + h * 0.10f), new(r, y + h * 0.3f), new(r * 0.86f, y + h * 0.6f), new(r * 0.5f, y + h * 0.84f), new(0.03f, y + h)]
            : [new(0.08f, y + h * 0.05f), new(r, y + h * 0.26f), new(r * 0.75f, y + h * 0.7f), new(0.03f, y + h)]);
    }

    /// <summary>
    /// An open-topped lantern of eight sides over a crossing: tall windows between pinnacles, and a low
    /// roof of tiles. From below it floods the altar with light, from the hills it marks the house.
    /// </summary>
    /// <returns>Where its roof ends.</returns>
    private static float IberianCrossing(Mason m, float x, float z, float r, float y, float h, KitMaterial wall, uint tint, uint dressed, KitMaterial cover, uint coat, float rise)
    {
        const int sides = 8;
        float foot = y + h, flat = r * MathF.Cos(MathF.PI / sides), wide = r * MathF.Sin(MathF.PI / sides);
        m.Lathe(wall, tint, x, z, sides, [new(r, y), new(r, foot)], false, 0.5f);
        for (int k = 0; k < sides; k++)
        {
            float a = MathF.Tau * k / sides, b = a + MathF.PI / sides;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            var f = new Facade(new Vector3(x, y, z) + way * flat, new(way.Z, 0, -way.X));
            m.Anchor("window", f.At(0, h * 0.5f, 0.02f), f.Out);
            if (m.Far) continue;
            // Two lights under one round head, and the stone bar between them.
            float w = wide * 0.52f, low = h * 0.2f, spring = h * 0.88f - w;
            Vector3[] Shape(float grow, float z0) => [f.At(-w - grow, low - grow, z0), f.At(w + grow, low - grow, z0), f.At(w + grow, spring, z0), f.At((w + grow) * 0.7f, spring + (w + grow) * 0.7f, z0), f.At(0, spring + w + grow, z0), f.At((-w - grow) * 0.7f, spring + (w + grow) * 0.7f, z0), f.At(-w - grow, spring, z0)];
            if (m.Near) m.Poly(KitMaterial.Ashlar, dressed, Shape(0.2f, 0.012f));
            m.Poly(KitMaterial.Glass, White, Shape(0, 0.03f));
            if (m.Near)
            {
                m.Slab(f, KitMaterial.Ashlar, dressed, -0.06f, 0.06f, low, spring + w * 0.6f, 0.10f);
                m.Slab(f, KitMaterial.Ashlar, dressed, -w, w, low + (spring - low) * 0.55f, low + (spring - low) * 0.55f + 0.1f, 0.085f);
            }
            if (m.Middle && k % 2 == 1) continue;
            // A buttress on each corner, with a pinnacle on it.
            using var _ = m.At(x + MathF.Sin(b) * r, y, z + MathF.Cos(b) * r, b);
            m.Block(wall, tint, 0, 0, 0, 0.62f, h + 0.3f, 0.7f, Sides.Bottom | (m.Near ? Sides.None : Sides.Top));
            m.Taper(KitMaterial.Ashlar, dressed, 0, h + 0.3f, 0, 0.5f, 0.5f, 0, 0, 1.5f, false);
        }
        if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, x, z, sides, [new(r, foot - 0.3f), new(r + 0.2f, foot - 0.12f), new(r + 0.2f, foot + 0.08f), new(r * 0.9f, foot + 0.1f)], false, 0.5f);
        m.Lathe(cover, coat, x, z, sides, [new(r * (m.Far ? 1 : 0.99f), foot + (m.Far ? 0 : 0.08f)), new(0.03f, foot + rise)], false, 0.5f);
        return foot + rise;
    }

    /// <summary>Eight sides of a tower that keeps a gate, a third of it sunk in the wall behind.</summary>
    private static void IberianBastion(Mason m, float x, float z, float r, float h, in IberianSkin skin, uint dressed)
    {
        if (m.Far)
        {
            m.Lathe(skin.Wall, skin.Tint, x, z, 6, [new(r, 0), new(r, h + 1), new(0.05f, h + 1)], false, 0.5f);
            return;
        }
        m.Lathe(skin.Wall, skin.Tint, x, z, 8, [new(r + 0.22f, 0), new(r + 0.22f, 0.8f), new(r, 1.1f), new(r, h)], false, 0.5f);
        m.Lathe(KitMaterial.Ashlar, dressed, x, z, 8, [new(r, h - 0.4f), new(r + 0.14f, h - 0.3f), new(r + 0.14f, h - 0.02f), new(r, h)], false, 0.5f);
        IberianRoundCrown(m, x, z, r, h, 0.4f, 8, skin.Wall, skin.Tint, dressed, 0.8f, 0.95f, 8);
        if (!m.Near) return;
        foreach (float y in (ReadOnlySpan<float>)[2.4f, h * 0.66f])
        {
            var f = new Facade(new(x, 0, z + r * MathF.Cos(MathF.PI / 8)), Vector3.UnitX);
            m.Quad(KitMaterial.Ashlar, dressed, f.At(-0.26f, y - 0.16f, 0.012f), f.At(0.26f, y - 0.16f, 0.012f), f.At(0.26f, y + 1.36f, 0.012f), f.At(-0.26f, y + 1.36f, 0.012f));
            m.Quad(KitMaterial.Plaster, IberianDark, f.At(-0.08f, y, 0.024f), f.At(0.08f, y, 0.024f), f.At(0.08f, y + 1.2f, 0.024f), f.At(-0.08f, y + 1.2f, 0.024f));
        }
    }

    // ---- Monastery --------------------------------------------------------------------------------

    /// <summary>
    /// The church of a monastery, its nave along z with the front to the visitors: one tall aisle
    /// between buttresses, short transepts, a lantern or a dome over the crossing, a rounded choir.
    /// </summary>
    /// <param name="side">On which side it stands free; on the other the cloister leans against it.</param>
    /// <param name="hood">Top of the cloister roof, above which that side has its windows.</param>
    /// <param name="bells">Put them in a gable over the front.</param>
    private static void IberianMinster(Mason m, float cx, float side, float zf, float high, float hood, int look, in IberianSkin skin, in IberianOrder arches, uint dressed, uint clay, uint glaze, bool bells)
    {
        const float nh = 4.6f, zx = -9, ch = 4.4f, arm = 5.9f, ze = -17;
        KitMaterial wall = skin.Wall;
        uint tint = skin.Tint, edge = look == 1 ? skin.Frame : dressed;
        float rise = nh * 0.5f, zn = zx + ch, run = zf - zn;
        float[] courses = [3.2f, 6.4f, 9.6f];
        void Eaves(in Facade f, float half, float top)
        {
            if (m.Far) return;
            m.Slab(f, look == 1 ? KitMaterial.Brick : KitMaterial.Ashlar, edge, -half, half, top - 0.34f, top - 0.03f, 0.26f);
            // Brick masons do without.
            if (look != 1) Corbels(m, f, -half, half, top - 0.34f, 0.23f, dressed, 3.3f);
        }

        // ---- The nave.
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, cx - nh, cx + nh, zn, zf);
            bool free = s == (side > 0 ? 1 : 3);
            float sill = free ? high * 0.46f : hood + 0.35f;
            m.Wall(f, run, high, Row(free ? 5 : 4, run, IberianSlit(0, sill, 1.1f, high - 1.1f - sill, dressed) with { Levels = free ? 2 : 0 }), wall, tint);
            Eaves(f, run / 2, high);
            if (!free) continue;
            for (int i = 0; i <= 5; i++) Buttress(m, f, Math.Clamp(run * (i / 5f - 0.5f), -run / 2 + 0.6f, run / 2 - 0.6f), high * 0.82f, 1.1f, 1.5f, wall, tint, dressed);
            IberianSkirting(m, f, run / 2, 1.1f, skin, courses);
        }
        var tiles = new RoofPlan(2 * nh, zn - 0.4f, zf - 0.02f, high, rise) { Tint = clay, Eave = 0.42f, VergeFront = 0.16f, VergeBack = 0.05f, Along = 1, Up = 1, GableMaterial = wall, GableTint = tint, EdgeTint = clay, Thick = 0.13f };
        const float pitch = 1.5f;
        using (m.At(cx, 0, 0)) IberianSaddle(m, tiles, pitch);

        // ---- The front: a rose, and a porch of arches within arches or a horseshoe in its frame.
        {
            var f = new Facade(new(cx, 0, zf), Vector3.UnitX);
            const float door = 2.1f, spring = 2.9f, step = 0.5f;
            const int rings = 3;
            var gate = new IberianPortal(0, 0, 2.4f, 4.2f, Fill.Door, arches with { Band = 0.6f, Steps = (2, 5) }) { Depth = 0.6f, Margin = 0.45f, Alfiz = 0.22f, Frame = dressed, FieldTint = look == 1 ? glaze : Rgb(0.95f, 0.70f, 0.42f), Leaf = Rgb(0.7f, 0.5f, 0.36f) };
            List<Opening> cut = [new Opening(0, high * 0.60f, 3.2f, 3.2f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.4f, Depth = 0.5f, Uprights = 3, Levels = 3, Landmark = true }];
            if (m.Near) cut.Add(look == 0 ? IberianPorch(0, door, spring, rings, step) : gate.Hole);
            if (m.Far) m.Wall(f, 2 * nh, high, cut, wall, tint, false);
            else m.Gable(f, 2 * nh, high, rise, cut, wall, tint);
            if (look == 0) IberianArchivolts(m, f, 0, door, spring, rings, step, wall, tint, dressed, Mix(tint, dressed, 0.2f), Rgb(0.7f, 0.5f, 0.36f));
            else IberianGate(m, f, gate);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                if (m.Far) break;
                // Corner piers with a pinnacle each.
                float x = k * (nh - 0.45f);
                Vector3 p = f.At(x, 0, -0.1f);
                m.Block(look == 1 ? KitMaterial.Brick : wall, look == 1 ? skin.Frame : tint, p.X, 0, p.Z, 1.3f, high + 0.6f, 1.3f, Sides.Bottom | Sides.Top);
                m.Block(KitMaterial.Ashlar, dressed, p.X, high + 0.6f, p.Z, 1.5f, 0.2f, 1.5f, Sides.None);
                m.Taper(KitMaterial.Ashlar, dressed, p.X, high + 0.8f, p.Z, 0.9f, 0.9f, 0, 0, 2.4f, false);
            }
            if (!m.Far) m.Slab(f, look == 1 ? KitMaterial.Brick : KitMaterial.Ashlar, edge, -nh + 1.1f, nh - 1.1f, high * 0.53f, high * 0.53f + 0.25f, 0.2f);
            if (look == 1) IberianArcadeBlind(m, f, -nh + 1.2f, nh - 1.2f, high * 0.53f - 1.9f, high * 0.53f - 0.1f, m.Near ? 9 : 5, Rgb(0.62f, 0.36f, 0.27f), skin.Frame);
            if (bells)
            {
                float peak = IberianBellGable(m, f, 0, high + rise * 0.55f, high + rise + 0.5f, 2.5f, 3, wall, tint, dressed, clay);
                Cross(m, cx, peak, zf - 0.3f, 1.5f);
            }
            else Cross(m, cx, high + rise + 0.2f, zf - 0.1f, 1.6f);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", f.At(k * 3.3f, 2.6f, 0.4f), Vector3.UnitZ);
        }

        // ---- Transepts.
        using (m.At(cx, 0, zx, QuarterTurn))
        {
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -ch, ch, -arm, arm);
                m.Wall(f, 2 * arm, high, [], wall, tint);
                Eaves(f, arm, high - 0.07f);
            }
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -ch, ch, -arm, arm);
                bool free = s == (side > 0 ? 0 : 2);
                List<Opening> cut = [IberianSlit(0, free ? high * 0.42f : hood + 0.35f, 1.5f, high - 1.0f - (free ? high * 0.42f : hood + 0.35f), dressed)];
                if (m.Far) m.Wall(f, 2 * ch, high, cut, wall, tint, false);
                else m.Gable(f, 2 * ch, high, rise, cut, wall, tint);
                if (!free) continue;
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, f, k * (ch - 0.7f), high * 0.8f, 1.2f, 1.2f, wall, tint, dressed);
                IberianSkirting(m, f, ch, 1.1f, skin, courses);
            }
            IberianSaddle(m, tiles with { Span = 2 * ch, Back = -arm, Front = arm, WallTop = high - 0.02f, VergeBack = 0.16f }, pitch);
        }

        // ---- The choir and its apse.
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, cx - ch, cx + ch, ze, zx - ch), zx - ch - ze, high, [], wall, tint);
        if (m.Far) m.Wall(Facade.Around(2, cx - ch, cx + ch, ze, zx), 2 * ch, high, [], wall, tint, false);
        else m.Gable(Facade.Around(2, cx - ch, cx + ch, ze, zx), 2 * ch, high, rise, [], wall, tint);
        using (m.At(cx, 0, 0)) IberianSaddle(m, tiles with { Span = 2 * ch, Back = ze, Front = zx - ch + 0.4f, VergeBack = 0.14f, VergeFront = 0.05f, WallTop = high - 0.04f }, pitch);
        {
            float r = 4.15f, top = high * 0.84f;
            int sides = m.Pick(16, 12, 8);
            m.Lathe(wall, tint, cx, ze, sides, m.Far ? [new(r, 0), new(r, top)] : [new(r + 0.3f, 0), new(r, 1.2f), new(r, top)], true, 0.5f);
            for (int k = -1; k <= 1; k++) IberianPatch(m, new(cx, 0, ze), MathF.PI + k * MathF.Tau / 8, r, top * 0.42f, top * 0.80f, 0.38f, sides, dressed);
            if (!m.Far) m.Lathe(look == 1 ? KitMaterial.Brick : KitMaterial.Ashlar, edge, cx, ze, sides, [new(r, top - 0.5f), new(r + 0.24f, top - 0.25f), new(r + 0.24f, top)], true, 0.5f);
            m.Lathe(KitMaterial.RoofTile, clay, cx, ze, sides, m.Far ? [new(r, top), new(0.05f, top + r * 0.42f)] : [new(r * 0.9f, top - 0.05f), new(r + 0.42f, top - 0.05f), new(r + 0.42f, top + 0.08f), new(0.05f, top + r * 0.46f)], false, 0.5f);
        }

        // ---- Over the crossing.
        float r0 = ch * 0.86f, b0 = r0 - 0.1f, seat = high + rise * 0.72f;
        for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, cx - b0, cx + b0, zx - b0, zx + b0, high - 0.4f), 2 * b0, seat - high + 0.4f, [], wall, tint, false);
        IberianCornice(m, cx - b0, cx + b0, zx - b0, zx + b0, seat, 0.18f, 0.28f, dressed);
        float crown = look == 2
            ? seat + 0.26f + 2.2f + r0 * 1.05f
            : IberianCrossing(m, cx, zx, r0 * 0.94f, seat + 0.26f, 4.4f, look == 1 ? KitMaterial.Brick : wall, look == 1 ? skin.Frame : tint, dressed, look == 1 ? KitMaterial.Slate : KitMaterial.RoofTile, look == 1 ? Mix(glaze, White, 0.3f) : clay, look == 1 ? 5.2f : 2.0f);
        if (look == 2) IberianDome(m, cx, zx, r0 * 0.94f, seat + 0.26f, 2.2f, wall, tint, KitMaterial.RoofTile, glaze, dressed, 1.05f, true);
        else Cross(m, cx, crown, zx, 1.5f);
    }

    /// <summary>
    /// A monastery, a town to itself: the church along one side, the cloister in its shade, round it the
    /// cells, the refectory and the kitchen with its great chimney, and a gate that can be shut. In
    /// golden stone after Poblet and Silos, in rubble and brick after Guadalupe, or white after the
    /// charterhouses of the south.
    /// </summary>
    private static KitMesh IberianAbbey(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian abbey", seed, lod);
        int look = (seed & 0x7fffffff) % 3;
        uint gold = IberianGold(rng), pale = Mix(gold, White, 0.5f), lime = IberianLime(rng), clay = IberianClay(rng), oak = Oak(rng), dye = Dye(rng), skirt = IberianSkirt(rng);
        uint red = Rgb(0.80f, 0.40f, 0.28f), ivory = Rgb(1, 0.96f, 0.86f), brick = Rgb(1, 0.92f, 0.82f), glaze = Choose(rng, [Rgb(0.28f, 0.48f, 0.60f), Rgb(0.26f, 0.50f, 0.42f)]);
        var skin = look switch
        {
            0 => new IberianSkin(KitMaterial.Ashlar, gold, 0, KitMaterial.Ashlar, pale, false),
            1 => new IberianSkin(KitMaterial.Rubble, Mix(gold, White, 0.3f), 0, KitMaterial.Brick, brick, true),
            _ => new IberianSkin(KitMaterial.Plaster, lime, skirt, KitMaterial.Ashlar, gold, false)
        };
        KitMaterial wall = skin.Wall;
        uint tint = skin.Tint, dressed = look == 2 ? Mix(gold, White, 0.25f) : look == 1 ? ivory : pale;
        float side = Chance(rng, 0.5f) ? 1 : -1, high = Draw(rng, 13.6f, 14.8f), h = Draw(rng, 7.6f, 8.0f), shaft = Draw(rng, 19, 23), gx = side * Draw(rng, -9.5f, -6);
        bool rear = Chance(rng, 0.35f), kitchen = look != 1 || Chance(rng, 0.5f);
        const float rise = 2.0f, z0 = -17.4f, z1 = 16.8f, far = 23.0f, near = 11.2f, cx = 15.6f, low = 4.1f, zf = 20.4f;
        // Everything is planned with the church to the right, and may be turned round.
        Vector4 Plan(float a, float b, float back, float front) => new(Math.Min(side * a, side * b), back, Math.Max(side * a, side * b), front);
        Vector4 outer = Plan(-far, cx, z0, z1), court = Plan(-14.6f, 6.7f, -9.6f, 9.2f), wings = Plan(-far, near, z0, z1);
        IberianHead head = look switch { 0 => IberianHead.Round, 1 => IberianHead.Keel, _ => IberianHead.Horseshoe };
        var plain = new IberianOrder(look == 0 ? IberianHead.Round : IberianHead.Horseshoe, look == 1 ? KitMaterial.Brick : wall, look == 1 ? brick : tint, ivory, look == 0 ? Mix(gold, pale, 0.2f) : red) { Marble = dressed, Band = 0.24f };
        var walk = new IberianOrder(head, look == 0 ? KitMaterial.Ashlar : KitMaterial.Plaster, look == 0 ? gold : Rgb(1, 0.95f, 0.86f), ivory, look == 0 ? Rgb(0.98f, 0.84f, 0.60f) : red) { Band = 0.3f, Shaft = 0.12f, Steps = (1, 3), Marble = look == 0 ? pale : IberianMarble };

        IberianMinster(m, side * cx, side, zf, high, h + rise + 0.2f, look, skin, plain, dressed, clay, glaze, look == 2);

        // ---- The wings: slits below, the cells above.
        float gate = 3.6f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, wings.X, wings.Z, wings.Y, wings.W);
            float wide = s % 2 == 0 ? wings.Z - wings.X : wings.W - wings.Y, half = wide / 2, mid = (wings.X + wings.Z) / 2;
            // The church takes the place of one.
            if (s == (side > 0 ? 1 : 3)) continue;
            int count = s == 0 ? 8 : s == 2 ? 6 : 5;
            var small = Row(count, wide - 2, IberianSlit(0, 1.5f, 0.6f, 1.3f, dressed) with { Levels = 1 });
            // The pairs of arches are for the front. A cell at the back has one plain light.
            var twins = Row(count, wide - 2, IberianPane(0, low + 0.95f, 1.35f, 2.0f));
            if (s != 0) { small = small.Select(o => o with { Frame = 0, Levels = 0 }).ToList(); small.AddRange(Row(count, wide - 2, IberianSlit(0, low + 1.0f, 0.95f, 1.8f, dressed) with { Levels = 0 })); twins.Clear(); }
            if (s == 0)
            {
                bool Taken(Opening o) => MathF.Abs(o.X + mid - gx) < gate + 1.0f || o.X * side < -half + 6.6f || (!rear && o.X * side > half - 6.4f);
                small.RemoveAll(Taken);
                twins.RemoveAll(Taken);
            }
            if (s % 2 == 1) small = small.Select((o, i) => i < count && i % 3 == 1 ? o with { Y = 1.2f, H = 2.3f, W = 0.9f, Levels = 2 } : o).ToList();
            IberianStoreys(m, f, wide, low, h, m.Near ? [.. small, .. twins] : small, wall, tint);
            foreach (Opening o in twins) IberianTwin(m, f, o.X, o.Y, o.W, o.H, plain with { Head = IberianHead.Horseshoe }, 2, s == 0);
            if (m.Far) continue;
            IberianSkirting(m, f, half, 1.0f, skin, [low - 0.1f]);
            if (look != 1) m.Slab(f, KitMaterial.Ashlar, dressed, -half, half, low + 0.2f, low + 0.4f, 0.1f);
            if (s == 0) IberianRafters(m, f, -half, half, h - 0.12f, 0.4f, oak, 2.8f);
            if (s != 0)
                // Props against the thrust of the vaults, between the windows.
                for (int i = 0; i <= count; i += 2) Buttress(m, f, Math.Clamp((wide - 2) * (i / (float)count - 0.5f), -half + 0.7f, half - 0.7f), low + 0.6f, 0.9f, 0.9f, wall, tint, dressed);
        }
        IberianRing(m, outer, court, h, rise, 0.5f, clay, 2.4f, 0.42f);

        // ---- The cloister.
        IberianCloister(m, court, low, h, 2.9f, 3.9f, walk, oak, Rgb(0.62f, 0.42f, 0.28f), Rgb(1, 0.94f, 0.84f), true);
        Vector2 c = new((court.X + court.Z) / 2, (court.Y + court.W) / 2);
        {
            const float bx = 9.1f, bz = 7.9f, path = 1.0f, wide = 2.6f;
            foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                {
                    float xa = c.X + a * path, xb = c.X + a * bx, za = c.Y + b * path, zb = c.Y + b * bz;
                    m.Quad(KitMaterial.Straw, Rgb(0.42f, 0.60f, 0.30f), new(Math.Min(xa, xb), 0.09f, Math.Max(za, zb)), new(Math.Max(xa, xb), 0.09f, Math.Max(za, zb)), new(Math.Max(xa, xb), 0.09f, Math.Min(za, zb)), new(Math.Min(xa, xb), 0.09f, Math.Min(za, zb)));
                    if (!m.Far) IberianHedge(m, Math.Min(xa + a * wide, xb), Math.Max(xa + a * wide, xb), zb - 0.25f, zb + 0.25f, 0.05f, 0.6f);
                    if (look == 1) { if (!m.Far && a * b > 0) IberianTree(m, c.X + a * 6.4f, c.Y + b * 5.4f, 0.05f, 3.4f); }
                    else if (a * b > 0 || (look == 2 && !m.Far)) IberianCypress(m, c.X + a * 5.6f, c.Y + b * 4.9f, 0.05f, 9.5f + (float)m.Trim.Range(0, 3));
                }
            if (look == 1 && !m.Far)
            {
                // A summer house of brick and tiles stands over the well, as at Guadalupe.
                var o = walk with { Band = 0, Shaft = 0.08f };
                m.Box(KitMaterial.Ashlar, dressed, new(c.X - 2.3f, 0, c.Y - 2.3f), new(c.X + 2.3f, 0.3f, c.Y + 2.3f));
                IberianKiosk(m, c.X, c.Y, 1.8f, 0.3f, 2.4f, 3.7f, 0.7f, m.Near ? 2 : 1, 0.3f, o, glaze, brick, oak, rich: false);
                m.Lathe(KitMaterial.Slate, Mix(glaze, White, 0.3f), c.X, c.Y, 8, [new(1.7f, 4.33f), new(2.35f, 4.33f), new(2.35f, 4.5f), new(1.3f, 5.6f), new(0.7f, 6.9f), new(0.03f, 8.6f)], false, 0.5f);
            }
            else if (!m.Far)
            {
                m.Lathe(KitMaterial.Ashlar, dressed, c.X, c.Y, m.Pick(12, 8, 6), [new(1.6f, 0), new(1.6f, 0.7f), new(1.35f, 0.7f), new(1.35f, 0.5f)], false);
                m.Lathe(KitMaterial.Glass, IberianWater, c.X, c.Y, m.Pick(12, 8, 6), [new(1.36f, 0.56f), new(0.03f, 0.57f)], false);
                IberianBowl(m, c.X, c.Y, 0.5f, 0.85f, 1.3f, dressed);
            }
        }

        // ---- The gate, where the poor are fed and visitors wait.
        {
            const float reach = 1.5f;
            float gh = h + (look == 0 ? 0.6f : 1.6f), g0 = look == 0 ? 2.5f : gate, zg = z1 + reach;
            var f = new Facade(new(gx, 0, zg), Vector3.UnitX);
            var arch = new IberianPortal(0, 0, 2.6f, 3.9f, Fill.Door, plain with { Band = 0.5f, Steps = (2, 5) }) { Depth = 0.9f, Margin = look == 0 ? 0.2f : 0.4f, Alfiz = 0.2f, Frame = dressed, Field = look == 0 ? wall : KitMaterial.Plaster, FieldTint = look == 0 ? tint : look == 1 ? glaze : Rgb(0.95f, 0.70f, 0.42f), Leaf = Rgb(0.7f, 0.5f, 0.36f) };
            float sill = arch.Top + 0.7f;
            Opening pane = IberianPane(0, sill, 1.7f, Math.Min(2.1f, gh - sill - 0.5f));
            m.Wall(f, 2 * g0, gh, m.Near ? [arch.Hole, pane] : [], look == 1 ? KitMaterial.Brick : wall, look == 1 ? brick : tint, false);
            IberianGate(m, f, arch);
            IberianTwin(m, f, pane.X, pane.Y, pane.W, pane.H, plain with { Head = IberianHead.Horseshoe });
            foreach (int s in (ReadOnlySpan<int>)[1, 2, 3]) m.Wall(Facade.Around(s, gx - g0, gx + g0, z1 - 1.6f, zg), s == 2 ? 2 * g0 : reach + 1.6f, gh, [], look == 1 ? KitMaterial.Brick : wall, look == 1 ? brick : tint, false);
            if (look == 0)
            {
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) IberianBastion(m, gx + k * 3.9f, z1 + 0.3f, 1.95f, h + 3.0f, skin, dressed);
                if (!m.Far) IberianCrown(m, gx - g0, gx + g0, z1 - 1.6f, zg, gh, 0.4f, wall, tint, dressed, 0.7f, 0.9f, 1.2f);
                else m.Quad(wall, tint, new(gx - g0, gh, zg), new(gx + g0, gh, zg), new(gx + g0, gh, z1 - 1.6f), new(gx - g0, gh, z1 - 1.6f));
            }
            else
            {
                if (!m.Far) IberianSkirting(m, f, g0, 1.0f, skin with { Bands = false }, default, 0, arch.Half);
                if (look == 1 && m.Near) IberianNet(m, f, -g0 + 0.3f, -1.4f, sill, gh - 0.4f, 3, 0.1f, KitMaterial.Plaster, ivory);
                if (look == 1 && m.Near) IberianNet(m, f, 1.4f, g0 - 0.3f, sill, gh - 0.4f, 3, 0.1f, KitMaterial.Plaster, ivory);
                if (look == 2) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) IberianArms(m, f, k * 2.4f, sill + 0.2f, 1.0f, dressed, dye);
                IberianHip(m, gx - g0, gx + g0, z1 - 1.6f, zg, gh, 1.1f, 0.5f, clay, 0.7f);
            }
        }

        // ---- The abbot's tower on the free corner, with a room at the top that catches the breeze.
        {
            const float half = 3.0f;
            float x = side * (half + 0.3f - far - 0.6f), z = z1 + 0.5f - half, top = h + 3.2f, room = 2.9f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
                bool seen = s == 0 || s == (side > 0 ? 3 : 1);
                List<Opening> cut = seen ? [IberianPane(0, h + 0.5f, 1.35f, 1.9f)] : [];
                if (s == 0) cut.Add(IberianPane(0, low + 0.95f, 1.6f, 2.2f));
                m.Wall(f, 2 * half, top, m.Near ? cut : [], wall, tint, false);
                foreach (Opening o in cut) IberianTwin(m, f, o.X, o.Y, o.W, o.H, plain with { Head = IberianHead.Horseshoe, Shaft = 0.06f }, 2, false);
                IberianSkirting(m, f, half, 1.0f, skin, [low - 0.1f, h - 0.1f]);
                if (look == 2) IberianQuoins(m, f, s, half, top, dressed, seen ? 0 : h + 1.5f, s is 0 or 1 && side > 0 || s is 0 or 3 && side < 0 ? 0 : h + 1.5f);
            }
            IberianCornice(m, x - half, x + half, z - half, z + half, top, 0.18f, 0.24f, dressed);
            IberianBelfry(m, x, z, half - 0.1f, top + 0.24f, room, m.Pick(2, 1, 1), 0.36f, plain with { Band = 0, Shaft = 0.1f, Steps = (1, 2), Plain = true }, false);
            IberianHip(m, x - half + 0.1f, x + half - 0.1f, z - half + 0.1f, z + half - 0.1f, top + 0.24f + room, 1.5f, 0.6f, clay, 0.6f);
        }

        // ---- The bell tower, in the angle between the church and the cloister.
        if (look != 2)
        {
            const float half = 2.75f;
            float x = side * (near - half + 0.35f), z = rear ? -14.4f : z1 + 0.7f - half, foot = h + rise, bells = 4.2f, y = shaft + 0.35f;
            var o = plain with { Band = 0.2f, Shaft = 0.12f, Steps = (1, 3) };
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
                m.Wall(f, 2 * half, look == 1 ? foot : shaft, [], wall, tint, false);
                IberianSkirting(m, f, half, 0, skin, [low - 0.1f, h - 0.1f]);
                if (look == 1 || m.Far) continue;
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, wall, tint, k * (half - 0.42f) - 0.42f, k * (half - 0.42f) + 0.42f, 0, shaft, s % 2 == 0 ? 0.2f : 0.18f);
                IberianArcadeBlind(m, f, -half + 1.0f, half - 1.0f, foot + 0.9f, foot + (shaft - foot) * 0.5f - 0.3f, 2, Times(gold, 0.6f), pale);
                IberianArcadeBlind(m, f, -half + 1.0f, half - 1.0f, foot + (shaft - foot) * 0.5f + 0.5f, shaft - 0.6f, 3, Times(gold, 0.6f), pale);
            }
            if (look == 1)
            {
                IberianCornice(m, x - half, x + half, z - half, z + half, foot - 0.1f, 0.2f, 0.22f, ivory, KitMaterial.Brick);
                IberianLace(m, x, z, half, foot, shaft, Chance(rng, 0.5f) ? "anw" : "tna", o, glaze, ivory, 0.45f, m.Near ? 3 : 2, false);
            }
            else if (!m.Far) IberianCornice(m, x - half, x + half, z - half, z + half, foot + (shaft - foot) * 0.5f, 0.26f, 0.24f, dressed);
            IberianCornice(m, x - half, x + half, z - half, z + half, shaft, 0.32f, 0.35f, dressed);
            IberianBelfry(m, x, z, half - 0.08f, y, bells, m.Near ? 2 : 1, 0.45f, o);
            y += bells;
            IberianCornice(m, x - half, x + half, z - half, z + half, y, 0.26f, 0.3f, dressed);
            y += 0.3f;
            if (Chance(rng, 0.5f) || look == 1)
            {
                // A spire of eight sides between four pinnacles.
                float up = half * (look == 1 ? 1.9f : 2.3f);
                m.Lathe(look == 1 ? KitMaterial.Slate : KitMaterial.Ashlar, look == 1 ? Mix(glaze, White, 0.3f) : pale, x, z, 8, [new(half * 0.86f, y - 0.02f), new(0.04f, y + up)], false, 0.5f);
                if (!m.Far) foreach (int a in (ReadOnlySpan<int>)[-1, 1]) foreach (int b in (ReadOnlySpan<int>)[-1, 1]) m.Taper(KitMaterial.Ashlar, dressed, x + a * (half - 0.35f), y - 0.01f, z + b * (half - 0.35f), 0.66f, 0.66f, 0, 0, 1.7f, false);
                Cross(m, x, y + up, z, 1.6f);
            }
            else
            {
                IberianHip(m, x - half, x + half, z - half, z + half, y + 0.05f, half * 0.7f, 0.5f, clay, 0.55f);
                Cross(m, x, y + half * 0.7f + 0.2f, z, 1.5f);
            }
        }

        // ---- The kitchen: one great chimney with a fire under each of its corners.
        if (kitchen)
        {
            float x = side * -18.6f, z = -13.2f, r = 3.7f, foot = h + 1.5f, top = foot + 6.4f;
            m.Lathe(wall, tint, x, z, 8, [new(r, h - 1), new(r, foot)], false, 0.5f);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, x, z, 8, [new(r, foot - 0.25f), new(r + 0.25f, foot - 0.12f), new(r + 0.25f, foot + 0.06f), new(r * 0.9f, foot + 0.08f)], false, 0.5f);
            m.Lathe(look == 0 ? KitMaterial.Ashlar : KitMaterial.RoofTile, look == 0 ? pale : clay, x, z, 8, [new(r * 0.98f, foot + 0.05f), new(0.95f, top)], false, 0.5f);
            if (m.Far) m.Lathe(wall, tint, x, z, 4, [new(1.1f, top - 0.2f), new(1.1f, top + 1.5f), new(0.04f, top + 3.0f)], false, 0.5f);
            else
            {
                m.Lathe(wall, tint, x, z, 8, [new(0.95f, top - 0.1f), new(0.95f, top + 1.5f)], false, 0.5f);
                m.Lathe(KitMaterial.Ashlar, dressed, x, z, 8, [new(0.94f, top + 1.5f), new(1.25f, top + 1.52f), new(0.04f, top + 3.0f)], false, 0.5f);
            }
            if (!m.Far)
                for (int k = 0; k < 8; k++)
                {
                    float a = MathF.Tau * k / 8;
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                    var f = new Facade(new Vector3(x, top, z) + way * (0.95f * MathF.Cos(MathF.PI / 8)), new(way.Z, 0, -way.X));
                    m.Quad(KitMaterial.Plaster, IberianDark, f.At(-0.17f, 0.35f, 0.012f), f.At(0.17f, 0.35f, 0.012f), f.At(0.17f, 1.3f, 0.012f), f.At(-0.17f, 1.3f, 0.012f));
                }
            m.Anchor("chimney", new(x, top + 2.4f, z), Vector3.UnitY);
        }
        m.Mesh.Footprint = new(24, 22.6f);
        return m.Mesh;
    }

    // ---- College ----------------------------------------------------------------------------------

    /// <summary>
    /// A front carved like the first page of a manuscript, standing up before a plain wall: twin doors,
    /// above them storeys of panels between slim shafts, shields, and a row of pinnacles against the sky.
    /// </summary>
    /// <param name="reach">How far it stands before the facade.</param>
    private static void IberianFrontispiece(Mason m, in Facade f, float half, float high, float reach, in IberianOrder o, uint dressed, uint field, uint rib, uint dye, uint leaf)
    {
        var g = new Facade(f.At(0, 0, reach), f.Right);
        const float at = 1.42f;
        var door = new IberianPortal(-at, 0, 1.7f, 3.4f, Fill.Door, o with { Band = 0.32f, Steps = (2, 5) }) { Depth = 0.55f, Margin = 0.08f, Alfiz = 0, Field = KitMaterial.Plaster, FieldTint = field, Frame = dressed, Leaf = leaf };
        IberianPortal other = door with { X = at };
        m.Wall(g, 2 * half, high, m.Near ? [door.Hole, other.Hole] : [], o.Wall, o.Tint, false);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s * half, a = s < 0 ? -0.3f - reach : 0, b = s < 0 ? 0 : -0.3f - reach;
            m.Quad(o.Wall, o.Tint, g.At(x, 0, a), g.At(x, 0, b), g.At(x, high, b), g.At(x, high, a));
        }
        m.Quad(o.Wall, Times(o.Tint, 0.92f), g.At(half, high - 5, -0.3f - reach), g.At(-half, high - 5, -0.3f - reach), g.At(-half, high, -0.3f - reach), g.At(half, high, -0.3f - reach));
        m.Quad(KitMaterial.Ashlar, dressed, g.At(-half, high), g.At(half, high), g.At(half, high, -0.3f - reach), g.At(-half, high, -0.3f - reach));
        IberianGate(m, g, door);
        IberianGate(m, g, other);
        float y0 = door.Top + 0.45f, tall = (high - 0.35f - y0) / 3;
        Span<float> shafts = [-half + 0.22f, -half * 0.36f, half * 0.36f, half - 0.22f];
        if (m.Far)
        {
            m.Quad(KitMaterial.Plaster, Mix(field, rib, 0.45f), g.At(-half + 0.4f, y0, 0.05f), g.At(half - 0.4f, y0, 0.05f), g.At(half - 0.4f, high - 0.4f, 0.05f), g.At(-half + 0.4f, high - 0.4f, 0.05f));
            foreach (float x in shafts) m.Taper(KitMaterial.Ashlar, dressed, g.At(x, 0, -0.3f).X, high, g.At(x, 0, -0.3f).Z, 0.6f, 0.6f, 0, 0, 1.8f, false);
            return;
        }
        for (int k = 0; k < 3; k++)
        {
            float a = y0 + tall * k, b = a + tall;
            m.Slab(g, KitMaterial.Ashlar, dressed, -half, half, a - 0.2f, a + 0.02f, 0.2f);
            for (int i = 0; i < 3; i++)
            {
                float l = shafts[i] + 0.2f, r = shafts[i + 1] - 0.2f, low = a + 0.14f, up = b - 0.32f, mid = (l + r) / 2;
                m.Quad(KitMaterial.Plaster, (i + k) % 2 == 0 ? field : Mix(field, rib, 0.4f), g.At(l, low, 0.01f), g.At(r, low, 0.01f), g.At(r, up, 0.01f), g.At(l, up, 0.01f));
                if (i == 1 && k == 2) { IberianArms(m, g, mid, low + 0.1f, (up - low) * 0.76f, dressed, dye); continue; }
                if (i == 1 && k == 0)
                {
                    // The founder stands in a niche.
                    m.Poly(KitMaterial.Plaster, Times(field, 0.55f), [g.At(mid - 0.42f, low + 0.05f, 0.025f), g.At(mid + 0.42f, low + 0.05f, 0.025f), g.At(mid + 0.42f, up - 0.45f, 0.025f), g.At(mid, up - 0.05f, 0.025f), g.At(mid - 0.42f, up - 0.45f, 0.025f)]);
                    if (m.Near)
                    {
                        Vector3 p = g.At(mid, low + 0.05f, 0.17f);
                        float s = (up - low) * 0.78f;
                        m.Lathe(KitMaterial.Plaster, rib, p.X, p.Z, 8, [new(s * 0.21f, p.Y), new(s * 0.14f, p.Y + s * 0.3f), new(s * 0.155f, p.Y + s * 0.62f), new(s * 0.06f, p.Y + s * 0.76f), new(s * 0.055f, p.Y + s * 0.79f)]);
                        m.Lathe(KitMaterial.Plaster, rib, p.X, p.Z, 8, [new(s * 0.05f, p.Y + s * 0.77f), new(s * 0.09f, p.Y + s * 0.84f), new(s * 0.085f, p.Y + s * 0.93f), new(0.02f, p.Y + s)]);
                    }
                    continue;
                }
                if (m.Near) IberianNet(m, g, l, r, low, up, k == 1 ? 4 : 3, 0.085f, KitMaterial.Plaster, rib);
            }
        }
        m.Slab(g, KitMaterial.Ashlar, dressed, -half, half, high - 0.24f, high - 0.01f, 0.24f);
        foreach (float x in shafts)
        {
            // Those in the middle start above the doors.
            m.Slab(g, KitMaterial.Ashlar, rib, x - 0.15f, x + 0.15f, MathF.Abs(x) < half * 0.5f ? y0 : 0.02f, high - 0.24f, 0.15f);
            Vector3 p = g.At(x, 0, -0.3f);
            m.Block(KitMaterial.Ashlar, dressed, p.X, high - 0.02f, p.Z, 0.5f, 0.7f, 0.5f);
            m.Taper(KitMaterial.Ashlar, rib, p.X, high + 0.68f, p.Z, 0.62f, 0.62f, 0, 0, 1.7f, false, true);
        }
        if (!m.Near) return;
        // A cresting of small arches between the pinnacles.
        for (int i = 0; i < 3; i++)
        {
            float l = shafts[i] + 0.25f, r = shafts[i + 1] - 0.25f;
            int count = Math.Max(1, (int)((r - l) / 0.5f));
            float w = (r - l) / count;
            for (int j = 0; j < count; j++)
            {
                float x = l + w * (j + 0.5f);
                Vector3 p = g.At(x, 0, -0.3f);
                m.Taper(KitMaterial.Ashlar, dressed, p.X, high - 0.01f, p.Z, w * 0.9f, 0.18f, 0.06f, 0.1f, 0.62f + (i == 1 ? 0.35f : 0), true);
            }
        }
    }

    /// <summary>
    /// A college: quiet walls, one door as rich as an altar, and behind it two floors of arches round a
    /// court with a well. The great hall stands higher than the rest at one end of the front, and the
    /// astronomers have their tower at the back. In golden stone after Salamanca, in brick and lime after
    /// Alcala, or a madrasa taken over with its pool and its dome.
    /// </summary>
    private static KitMesh IberianCollege(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian college", seed, lod);
        int look = (seed & 0x7fffffff) % 3;
        uint gold = IberianGold(rng), pale = Mix(gold, White, 0.5f), lime = IberianLime(rng), clay = IberianClay(rng), oak = Oak(rng), dye = Dye(rng), skirt = IberianSkirt(rng), brick = Rgb(1, 0.92f, 0.82f), ivory = Rgb(1, 0.96f, 0.86f), red = Rgb(0.80f, 0.40f, 0.28f);
        uint glaze = Choose(rng, [Rgb(0.28f, 0.48f, 0.60f), Rgb(0.26f, 0.50f, 0.42f)]);
        KitMaterial wall = look switch { 0 => KitMaterial.Ashlar, 1 => KitMaterial.Brick, _ => KitMaterial.Plaster };
        uint tint = look switch { 0 => gold, 1 => brick, _ => lime }, dressed = look switch { 0 => pale, 1 => ivory, _ => Mix(gold, White, 0.3f) };
        var skin = new IberianSkin(wall, tint, look == 2 ? skirt : 0, look == 1 ? KitMaterial.Brick : KitMaterial.Ashlar, dressed, false);
        float side = Chance(rng, 0.5f) ? 1 : -1, h = Draw(rng, 8.8f, 9.6f), hall = h + Draw(rng, 2.6f, 3.6f), tower = Draw(rng, 15.5f, 18.5f), px = -side * Draw(rng, 2.0f, 4.5f);
        const float ox = 18.0f, z0 = -16.9f, z1 = 16.2f, low = 4.6f, rise = 1.9f;
        bool crested = look == 0;
        var outer = new Vector4(-ox, z0, ox, z1);
        var court = new Vector4(-9.3f, -8.6f, 9.3f, 7.6f);
        var plain = new IberianOrder(look == 0 ? IberianHead.Round : IberianHead.Horseshoe, wall, tint, ivory, look == 0 ? Mix(gold, pale, 0.2f) : red) { Marble = dressed, Band = 0.24f };
        var walk = new IberianOrder(look switch { 0 => IberianHead.Lobed, 1 => IberianHead.Round, _ => IberianHead.Horseshoe }, look == 0 ? KitMaterial.Ashlar : KitMaterial.Plaster, look == 0 ? gold : Rgb(1, 0.95f, 0.86f), ivory, look == 0 ? Rgb(0.98f, 0.84f, 0.60f) : red)
        {
            Band = 0.32f, Shaft = 0.13f, Steps = (1, 3), Lobes = 5, Marble = look == 0 ? pale : IberianMarble
        };
        // The hall takes the corner on the far side of the door.
        float hx0 = Math.Min(side * 7.6f, side * (ox + 0.66f)), hx1 = Math.Max(side * 7.6f, side * (ox + 0.66f));
        const float hz0 = 7.4f, hz1 = z1 + 0.66f, front = 3.7f;

        // ---- The outer walls.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -ox, ox, z0, z1);
            float wide = s % 2 == 0 ? 2 * ox : z1 - z0, half = wide / 2;
            int count = s == 0 ? 9 : 7;
            var small = Row(count, wide - 1.6f, new Opening(0, 1.7f, 0.95f, 1.25f) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.18f, Depth = 0.3f, Uprights = 1, Levels = 1 });
            var twins = Row(count, wide - 1.6f, IberianPane(0, low + 1.1f, 1.5f, 2.35f));
            if (s != 0)
            {
                small = small.Select(o => o with { Frame = 0 }).ToList();
                small.AddRange(Row(count, wide - 1.6f, IberianSlit(0, low + 1.1f, 1.1f, 2.2f, dressed) with { Uprights = 1, Levels = 1 }));
                twins.Clear();
            }
            Facade g = f;
            bool Taken(Opening o)
            {
                Vector3 p = g.At(o.X, 0);
                return (s == 0 && MathF.Abs(p.X - px) < front + 0.9f) || (p.X > hx0 - 0.9f && p.X < hx1 + 0.9f && p.Z > hz0 - 0.9f);
            }
            small.RemoveAll(Taken);
            twins.RemoveAll(Taken);
            IberianStoreys(m, f, wide, low, h, m.Near ? [.. small, .. twins] : small, wall, tint);
            if (s == 0) foreach (Opening o in small) IberianGrille(m, f, o.X, o.Y - 0.1f, o.W + 0.1f, o.H + 0.2f);
            foreach (Opening o in twins) IberianTwin(m, f, o.X, o.Y, o.W, o.H, plain with { Head = IberianHead.Horseshoe }, 2, s == 0);
            if (!m.Far)
            {
                m.Slab(f, KitMaterial.Ashlar, dressed, -half, half, low + 0.3f, low + 0.52f, 0.11f);
                if (look == 2) IberianSkirting(m, f, half, 1.1f, skin, default);
                else m.Slab(f, KitMaterial.Ashlar, dressed, -half - (s % 2 == 0 ? 0.1f : 0), half + (s % 2 == 0 ? 0.1f : 0), 0, 0.9f, 0.1f);
                if (look == 1) IberianArcadeBlind(m, f, -half + 0.5f, half - 0.5f, h - 1.05f, h - 0.2f, m.Near ? count * 3 : count * 2, Rgb(0.62f, 0.36f, 0.27f), brick);
                if (look != 1) IberianQuoins(m, f, s, half, h, dressed, 0.95f, 0.95f);
            }
            if (crested) IberianMerlons(m, f, -half, half, h, 0.35f, wall, tint, dressed, 0.35f, 1.0f, 2.0f, s % 2 == 0 ? 1 : 2);
            else IberianRafters(m, f, -half, half, h - 0.12f, 0.42f, oak, 1.5f);
        }
        IberianRing(m, crested ? outer + new Vector4(0.35f, 0.35f, -0.35f, -0.35f) : outer, court, crested ? h + 0.12f : h, rise, 0.5f, clay, 1.6f, crested ? 0 : 0.5f);

        // ---- The court.
        IberianCloister(m, court, low, h, 2.8f, 3.2f, walk, oak, Rgb(0.62f, 0.42f, 0.28f), Rgb(1, 0.94f, 0.84f));
        float cz = (court.Y + court.W) / 2;
        if (look == 2)
        {
            IberianPool(m, -1.5f, 1.5f, cz - 5.2f, cz + 5.2f, 0.05f);
            if (!m.Far) foreach (int a in (ReadOnlySpan<int>)[-1, 1]) { IberianHedge(m, a * 3.0f - 0.35f, a * 3.0f + 0.35f, cz - 5.2f, cz + 5.2f, 0.05f, 0.7f); foreach (int b in (ReadOnlySpan<int>)[-1, 1]) IberianTree(m, a * 6.0f, cz + b * 4.0f, 0.05f, 3.2f); }
        }
        else
        {
            // A well under its iron hoop, worn by five hundred years of buckets; two steps round it.
            int sides = m.Pick(12, 8, 6);
            m.Lathe(KitMaterial.Ashlar, dressed, 0, cz, sides, [new(2.3f, 0), new(2.3f, 0.2f), new(m.Far ? 0.05f : 1.75f, 0.2f)], false);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, pale, 0, cz, sides, [new(1.75f, 0.2f), new(1.75f, 0.4f), new(0.9f, 0.4f)], false);
            m.Lathe(KitMaterial.Ashlar, pale, 0, cz, sides, m.Near ? [new(0.92f, 0.4f), new(0.86f, 1.15f), new(1.0f, 1.25f), new(1.0f, 1.4f), new(0.72f, 1.4f), new(0.72f, 0.9f)] : [new(0.95f, 0.2f), new(0.95f, 1.4f), new(0.05f, 1.4f)], false);
            if (m.Near)
            {
                m.Lathe(KitMaterial.Glass, IberianDark, 0, cz, sides, [new(0.73f, 0.95f), new(0.03f, 0.96f)], false);
                Vector3 last = new(-0.86f, 1.4f, cz);
                for (int i = 1; i <= 6; i++)
                {
                    float a = MathF.PI * i / 6;
                    Vector3 next = new(-0.86f * MathF.Cos(a), 1.4f + 1.9f * MathF.Sin(a), cz);
                    m.Beam(KitMaterial.Iron, White, last, next, 0.07f, 0.07f, false, Vector3.UnitZ);
                    last = next;
                }
            }
            if (!m.Far) foreach (int a in (ReadOnlySpan<int>)[-1, 1]) foreach (int b in (ReadOnlySpan<int>)[-1, 1]) if (look == 1 || a * b > 0) IberianTree(m, a * 5.8f, cz + b * 5.0f, 0.05f, 3.6f);
        }

        // ---- The hall with its tall windows, where degrees are given and disputed.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, hx0, hx1, hz0, hz1);
            float wide = s % 2 == 0 ? hx1 - hx0 : hz1 - hz0;
            bool open = s == 0 || s == (side > 0 ? 1 : 3);
            int count = s == 0 ? 3 : 2;
            List<Opening> cut = open ? Row(count, wide - 0.6f, IberianSlit(0, low - 0.6f, 1.35f, hall - low - 1.0f, dressed) with { Uprights = 1, Levels = 3, Depth = crested ? 0.42f : 0.12f }) : [];
            // The eaves of the wings run on behind its walls, and must not show before the glass.
            m.Wall(f, wide, hall, cut, wall, tint, false);
            if (!open || m.Far) continue;
            for (int i = 0; i <= count; i++) Buttress(m, f, Math.Clamp((wide - 0.6f) * (i / (float)count - 0.5f), -wide / 2 + 0.5f, wide / 2 - 0.5f), hall - 1.1f, 0.9f, s == 0 ? 1.0f : 0.7f, wall, tint, dressed);
            if (look == 2) IberianSkirting(m, f, wide / 2, 1.1f, skin, default);
        }
        float hm = (hx0 + hx1) / 2, hr = (hz0 + hz1) / 2;
        if (!m.Far) IberianCornice(m, hx0, hx1, hz0, hz1, hall - 0.42f, 0.2f, 0.3f, dressed);
        if (crested) IberianCrown(m, hx0, hx1, hz0, hz1, hall, 0.35f, wall, tint, dressed, 0.35f, 1.0f, 1.4f);
        if (look == 2) IberianHip(m, hx0, hx1, hz0, hz1, hall, 1.3f, 0.5f, clay, 0.95f);
        else IberianHip(m, hx0 + (crested ? 0.45f : 0), hx1 - (crested ? 0.45f : 0), hz0 + (crested ? 0.45f : 0), hz1 - (crested ? 0.45f : 0), hall + (crested ? 0.1f : 0), 2.2f, crested ? 0 : 0.5f, clay, 0.95f);
        if (look == 2) IberianDome(m, hm, hr, 2.9f, hall + 0.9f, 1.9f, wall, tint, KitMaterial.RoofTile, glaze, dressed, 1.0f, true);
        else if (look == 1) Cross(m, hm, IberianCrossing(m, hm, hr, 2.3f, hall + 0.9f, 3.0f, wall, tint, dressed, KitMaterial.RoofTile, clay, 1.6f), hr, 1.3f);

        // ---- The door.
        {
            var f = new Facade(new(px, 0, z1), Vector3.UnitX);
            uint field = look switch { 0 => Rgb(0.92f, 0.66f, 0.42f), 1 => Rgb(0.86f, 0.50f, 0.36f), _ => Rgb(0.95f, 0.74f, 0.48f) };
            IberianFrontispiece(m, f, front, h + 3.4f, 0.75f, plain with { Wall = look == 1 ? KitMaterial.Ashlar : wall, Tint = look == 1 ? pale : tint, Head = look == 0 ? IberianHead.Round : IberianHead.Horseshoe }, dressed, field, look == 0 ? Rgb(1, 0.92f, 0.76f) : ivory, dye, Rgb(0.7f, 0.5f, 0.36f));
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", f.At(k * (front + 0.5f), 2.5f, 0.35f), Vector3.UnitZ);
            Flagpole(m, px, h + 3.4f, z1 + 0.2f, 4.5f, oak);
        }

        // ---- The tower of the astronomers.
        {
            const float half = 2.7f;
            float x = -side * (ox - half - 0.8f), z = z0 + half + 0.8f, y = tower;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - half, x + half, z - half, z + half, h - 1);
                Opening pane = IberianPane(0, tower - h - 2.4f, 1.6f, 2.2f);
                m.Wall(f, 2 * half, tower - h + 1, m.Near ? [pane] : [], wall, tint, false);
                IberianTwin(m, f, pane.X, pane.Y, pane.W, pane.H, plain with { Head = IberianHead.Horseshoe }, 2, false);
            }
            IberianCornice(m, x - half, x + half, z - half, z + half, y, 0.2f, 0.26f, dressed);
            y += 0.26f;
            IberianBelfry(m, x, z, half - 0.1f, y, 3.0f, m.Pick(3, 2, 1), 0.36f, plain with { Band = 0, Shaft = 0.1f, Steps = (1, 2), Plain = true }, look == 1);
            y += 3.0f;
            IberianCornice(m, x - half, x + half, z - half, z + half, y, 0.12f, 0.24f, dressed);
            y += 0.24f;
            if (look == 1) IberianHip(m, x - half, x + half, z - half, z + half, y, 1.7f, 0.5f, clay, 0.55f);
            else IberianCrown(m, x - half, x + half, z - half, z + half, y, 0.34f, wall, tint, dressed, 0.4f, 0.9f, 1.2f, true);
            if (look == 2) IberianDome(m, x, z, half * 0.66f, y + 0.02f, 1.0f, wall, tint, KitMaterial.RoofTile, glaze, dressed, 1.0f);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianFlue(m, s * (ox - 4.5f), -5.5f, h + 0.6f, h + 3.4f, look == 2 ? lime : ivory, clay);
        m.Mesh.Footprint = new(ox + 0.6f, 17.6f);
        return m.Mesh;
    }
}
