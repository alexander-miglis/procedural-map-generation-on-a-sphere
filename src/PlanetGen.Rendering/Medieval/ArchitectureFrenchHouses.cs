// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the French live: stone and slate in the towns of the Loire, painted timber in Rouen and Troyes.
public static partial class Architecture
{
    /// <summary>What a town house is built like.</summary>
    private enum FrenchManner
    {
        /// <summary>Smooth stone with croisées, its eaves to the street.</summary>
        Stone,
        /// <summary>Limewashed rubble with coloured shutters.</summary>
        Washed,
        /// <summary>Close-set timbers, every floor a little farther out, its gable to the street.</summary>
        Timber,
        /// <summary>The same with its eaves to the street and a dormer.</summary>
        Eaves,
        /// <summary>The old stone houses of Cluny: a wide arch below, a row of small arches above, a stone gable.</summary>
        Cluny
    }

    private static KitMesh FrenchTownHouse(int seed, int lod)
    {
        int v = (seed & 0xFFFF) % 12;
        FrenchManner[] manners = [FrenchManner.Stone, FrenchManner.Timber, FrenchManner.Washed, FrenchManner.Stone, FrenchManner.Eaves, FrenchManner.Cluny, FrenchManner.Washed, FrenchManner.Timber, FrenchManner.Stone, FrenchManner.Washed, FrenchManner.Eaves, FrenchManner.Timber];
        return FrenchHouse("french town house", seed, lod, manners[v], 6.4f, 9.6f, v % 5 == 1 || v % 4 == 3 ? 3 : 2, false);
    }

    private static KitMesh FrenchTerracedHouse(int seed, int lod)
    {
        int v = (seed & 0xFFFF) % 12;
        FrenchManner[] manners = [FrenchManner.Washed, FrenchManner.Timber, FrenchManner.Stone, FrenchManner.Eaves, FrenchManner.Washed, FrenchManner.Stone, FrenchManner.Timber, FrenchManner.Cluny, FrenchManner.Stone, FrenchManner.Timber, FrenchManner.Washed, FrenchManner.Eaves];
        return FrenchHouse("french terraced house", seed, lod, manners[v], 5.5f, 9.6f, v % 3 == 0 ? 2 : 3, true);
    }

    /// <summary>A house on a street, its front to +z.</summary>
    /// <param name="terraced">Blank party walls at exactly half the width, and nothing that reaches past them.</param>
    private static KitMesh FrenchHouse(string name, int seed, int lod, FrenchManner manner, float w, float d, int floors, bool terraced)
    {
        var rng = new Rng(seed);
        var m = new Mason(name, seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        bool framed = manner is FrenchManner.Timber or FrenchManner.Eaves, gabled = manner is FrenchManner.Timber or FrenchManner.Cluny;
        bool stone = manner is FrenchManner.Stone or FrenchManner.Cluny, hipped = !terraced && manner is FrenchManner.Stone or FrenchManner.Washed && !terraced && Chance(rng, 0.5f);
        // In Rouen the timbers are painted, each house in its own colour.
        uint oak = Choose(rng, [t.Oak, Rgb(0.95f, 0.56f, 0.42f), Rgb(0.80f, 0.86f, 0.86f), Rgb(1.00f, 0.80f, 0.52f), Rgb(0.62f, 0.72f, 0.78f), t.Oak]);
        uint lime = stone ? t.Stone : Choose(rng, [Rgb(1, 0.98f, 0.92f), Rgb(1, 0.94f, 0.80f), Rgb(1, 0.90f, 0.80f), Rgb(0.96f, 0.97f, 0.94f)]);
        uint blended = framed && m.Far ? Distant(lime, oak) : lime;
        float side = Chance(rng, 0.5f) ? 1 : -1, reach = framed ? Draw(rng, 0.26f, 0.42f) : 0, steep = Draw(rng, 1.30f, 1.55f);
        int shop = rng.NextInt(3), style = Chance(rng, 0.65f) ? 0 : 1;
        float hw = w / 2, hd = d / 2, y = 0, front = hd;
        int bays = w > 7 ? 4 : framed ? 3 : 2;
        float bay = w / bays;

        for (int k = 0; k < floors; k++)
        {
            bool top = k == floors - 1, timber = framed && k > 0;
            float h = k == 0 ? 3.2f : 2.95f - 0.05f * k, before = front;
            if (timber) front += reach;
            float deep = front + hd, middle = (front - hd) / 2;
            if (timber) Jetty(m, 0.012f - hw, hw - 0.012f, before, front, y, oak, bays + 1);
            float rise = !top || hipped ? 0 : gabled ? hw * steep * 1.12f : deep / 2 * steep * 0.86f;
            KitMaterial wall = k == 0 && framed ? KitMaterial.Ashlar : FrenchWall;
            uint tint = k == 0 && framed ? t.Block : timber ? blended : lime;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, front, y);
                float wide = s % 2 == 0 ? w : deep;
                bool blank = terraced && s % 2 == 1;
                var holes = new List<Opening>();
                if (s == 0 && k == 0) FrenchShopFront(m, t, f, holes, w, h, side, manner == FrenchManner.Cluny ? 3 : shop, manner == FrenchManner.Washed);
                else if (s == 0 && manner == FrenchManner.Cluny && k == 1)
                {
                    // The hall gets its light through a row of little arches on columns.
                    int count = terraced ? 4 : 5;
                    for (int i = 0; i < count; i++) holes.Add(new Opening((i - (count - 1) / 2f) * 0.92f, 0.85f, 0.66f, 1.55f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.12f, Depth = 0.22f, Uprights = 0, Levels = 0 });
                }
                else if (s == 0)
                    for (int i = 0; i < bays; i++)
                    {
                        float x = wide * ((i + 0.5f) / bays - 0.5f);
                        holes.Add(framed ? new Opening(x, 0.85f, Math.Min(1.25f, bay - 0.55f), 1.35f) { FrameTint = oak, Uprights = 1, Levels = 1, Depth = 0.12f }
                                  : manner == FrenchManner.Washed ? FrenchCroisee(x, 0.75f, 0.85f, 1.6f, t) with { Shutters = t.Shutter, Frame = 0.13f }
                                  : FrenchCroisee(x, 0.70f, 1.25f, 1.75f, t));
                    }
                else if (!blank && !(framed && k == 0 && s != 2))
                {
                    int count = s == 2 ? 2 : k == 0 ? 1 : 2;
                    for (int i = 0; i < count; i++)
                        holes.Add(framed ? new Opening(wide * ((i + 0.5f) / count - 0.5f), 0.95f, 0.8f, 1.1f) { FrameTint = oak, Depth = 0.12f }
                                  : FrenchCroisee(wide * ((i + 0.5f) / count - 0.5f), k == 0 ? 1.2f : 0.85f, 0.75f, 1.3f, t) with { Frame = 0.12f, Levels = 1, Uprights = 0 });
                }
                bool end = gabled ? s % 2 == 0 : s % 2 == 1;
                if (rise > 0 && end)
                {
                    if (s == 0) holes.Add(framed ? new Opening(0, h + 0.5f, 0.75f, 1.0f) { FrameTint = oak, Depth = 0.12f } : FrenchOgive(0, h + 0.7f, 0.9f, 1.7f, t, 0) with { Levels = 0, Frame = 0.14f });
                    m.Gable(f, wide, h, rise, holes, wall, tint);
                }
                else m.Wall(f, wide, h, holes, wall, tint, !blank);
                if (!timber || blank) continue;
                int cells = s % 2 == 0 ? bays : 4;
                // Lifted to its floor, so that the plain sides, which nothing juts out of, get no underside.
                using (m.At(0, m.Middle && s != 0 ? y : 0, 0))
                    Framing(m, m.Middle && s != 0 ? Facade.Around(s, -hw, hw, -hd, front) : f, wide, h, holes, cells, s == 0 ? style : 1, oak, terraced, s != 0 && !terraced);
                if (rise > 0 && end) GableFraming(m, f, wide, h, rise, oak);
            }
            if (timber && !terraced) CornerPosts(m, -hw, hw, -hd, front, y, h, oak);
            if (!framed && !m.Far && (!top || hipped))
            {
                // A moulding at every floor; under long eaves nobody would see it.
                float low = top ? 0.24f : 0.1f, tall = top ? 0.26f : 0.18f, proud = top ? 0.2f : 0.08f;
                if (!terraced) FrenchGirdle(m, -hw, hw, -hd, front, y + h - low, tall, proud, t.Dressed, m.Middle && !top ? 1 : 15);
                else
                    foreach (int s in (ReadOnlySpan<int>)[0, 2])
                        if (m.Near || s == 0) m.Slab(Facade.Around(s, -hw, hw, -hd, front), KitMaterial.Ashlar, t.Dressed, 0.004f - hw, hw - 0.004f, y + h - low, y + h - low + tall, proud);
            }
            y += h;
            if (!top) continue;
            FrenchQuoins(m, t, hw, hd, framed ? 3.0f : hipped ? y - 0.26f : gabled ? y : y - 0.1f, !terraced);

            KitMaterial brick = stone ? KitMaterial.Ashlar : KitMaterial.Brick;
            uint stack = stone ? t.Block : Rgb(1, 0.86f, 0.78f);
            void Stack(float x, float z, float foot, float up, float sx, float sz)
            {
                // On a house of three floors the far model leaves it out, but not its smoke.
                if (m.Far && floors > 2 && w < 8) m.Anchor("chimney", new(x, up + 0.3f, z), Vector3.UnitY);
                else Chimney(m, x, z, foot, up, sx, sz, brick, stack);
            }
            var plan = new RoofPlan(1, 0, 1, y, rise) { Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = framed ? oak : t.Oak, Thick = 0.09f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = blended };
            float past = terraced ? 0.012f : framed ? 0.3f : 0.06f;
            if (hipped)
            {
                // A roof of its own, steep on all sides, the dormer on the short slope to the street.
                float high = hw * 1.75f;
                FrenchComble(m, t, 0, middle, w, deep, y, high, false, 1.3f, false, 0.62f);
                FrenchLucarne(m, t, 0, y + 0.03f, front + 0.1f, 0, high / (0.62f * hw), 2.0f, 2.5f, 1.9f, stone, 0.9f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchPeep(m, t, s * hw * 0.62f, y + high * 0.38f, middle, s * QuarterTurn, high / hw, 0.75f);
                Stack(-side * hw * 0.4f, middle - deep * 0.18f, y + high * 0.4f, y + high + 0.9f, 0.7f, 1.2f);
            }
            else if (gabled)
            {
                m.Roof(plan with { Span = w, Back = -hd, Front = front, Eave = past, VergeFront = framed ? 0.34f : 0.06f, VergeBack = framed ? 0.2f : 0.06f });
                FrenchEpi(m, 0, y + rise + 0.1f, front + (framed ? 0.2f : -0.2f), 1.0f);
                Stack(-side * hw * 0.45f, -hd * 0.35f, y, y + rise + 0.8f, 0.65f, 1.1f);
                if (!terraced)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchPeep(m, t, s * hw * 0.55f, y + rise * 0.45f + 0.1f, 0.8f, s * QuarterTurn, rise / hw, 0.75f);
            }
            else
            {
                using (m.At(0, 0, middle, QuarterTurn)) m.Roof(plan with { Span = deep, Back = -hw, Front = hw, Eave = 0.3f, VergeFront = past, VergeBack = past });
                float slope = rise / (deep / 2);
                int count = !framed && w > 6 && Chance(rng, 0.4f) ? 2 : 1;
                for (int i = 0; i < count; i++)
                {
                    float x = count == 2 ? (i - 0.5f) * w * 0.52f : 0;
                    if (framed) Dormer(m, x, front - 0.7f, y + 0.7f * slope + 0.1f, slope, 1.5f, 1.4f, FrenchWall, lime, oak, plan with { Eave = 0.2f });
                    else FrenchLucarne(m, t, x, y + 0.03f, front + 0.1f, 0, slope, count == 2 ? 1.75f : 2.1f, 2.4f, 1.9f, stone, 0.9f, i == 1);
                }
                if (count == 1)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchPeep(m, t, s * w * 0.27f, y + rise * 0.52f + 0.1f, middle + deep / 2 * 0.48f, 0, slope, 0.7f);
                // The stack stands on the gable, and takes the smoke of every floor.
                Stack(side * (hw - 0.45f), middle - 0.9f, y + rise * 0.4f, y + rise + 1.1f, 0.75f, 1.4f);
            }
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>
    /// Dressed stones up the two corners of a front, long and short by turns.
    /// </summary>
    /// <param name="around">Whether they are seen on the sides of the house as well.</param>
    private static void FrenchQuoins(Mason m, in FrenchTown t, float hw, float front, float top, bool around)
    {
        if (m.Far) return;
        int count = m.Near ? (int)(top / 0.62f) : 1;
        for (int i = 0; i < count; i++)
        {
            float a = top * i / count, b = top * (i + 1) / count, w = m.Middle ? 0.34f : i % 2 == 0 ? 0.46f : 0.28f, u = m.Middle ? 0.34f : 0.74f - w, o = 0.05f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = s * hw, e = around ? s * o : 0;
                if (around) m.Box(KitMaterial.Ashlar, t.Dressed, new(Math.Min(x - s * w, x + e), a, front - u), new(Math.Max(x - s * w, x + e), b, front + o), i == 0 ? Sides.Bottom : Sides.None);
                else m.Box(KitMaterial.Ashlar, t.Dressed, new(Math.Min(x - s * w, x), a, front), new(Math.Max(x - s * w, x), b, front + o), i == 0 ? Sides.Bottom | Sides.Back : Sides.Back);
            }
        }
    }

    /// <summary>
    /// The street floor of a house: a door on one side, and beside it a shop or a window.
    /// </summary>
    /// <param name="kind">0 a window, 1 a pair of arches with a counter, 2 the same under an awning, 3 one great arch.</param>
    private static void FrenchShopFront(Mason m, in FrenchTown t, in Facade f, List<Opening> holes, float w, float h, float side, int kind, bool shutters)
    {
        float hw = w / 2, dw = 1.05f, dx = side * (hw - 0.65f - dw / 2), rest = w - dw - 1.2f, centre = -side * (hw - 0.3f - rest / 2) + side * 0.1f;
        holes.Add(new Opening(dx, 0, dw, 2.35f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.17f, Tint = t.Shutter, Depth = 0.25f });
        Step(m, dx, f.Origin.Z, 1.4f, t.Dressed);
        m.Anchor("torch", f.At(dx - side * 0.85f, 2.1f, 0.12f), f.Out);
        if (kind == 0)
        {
            int count = rest > 3.4f ? 2 : 1;
            for (int i = 0; i < count; i++) holes.Add(FrenchCroisee(centre + (count == 2 ? (i - 0.5f) * rest * 0.52f : 0), 1.0f, count == 2 ? 0.95f : 1.2f, 1.6f, t) with { Shutters = shutters && count == 1 ? t.Shutter : 0 });
            return;
        }
        if (kind == 3)
        {
            holes.Add(new Opening(centre, 0, Math.Min(2.3f, rest - 0.5f), 2.75f, Head.Pointed, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.24f, Depth = 0.9f, Landmark = true });
            return;
        }
        float arch = Math.Min(1.45f, rest / 2 - 0.32f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = centre + s * (arch / 2 + 0.16f);
            holes.Add(new Opening(x, 0.85f, arch, 1.75f, Head.Round, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.14f, Depth = 0.5f });
        }
        if (m.Far) return;
        // The shutter let down is the counter.
        m.Slab(f, KitMaterial.Planks, t.Oak, centre - arch - 0.1f, centre + arch + 0.1f, 0.70f, 0.78f, 0.6f, f.Right);
        if (kind != 2) return;
        // An awning of striped cloth on two poles.
        float a0 = centre - arch - 0.25f, a1 = centre + arch + 0.25f, y0 = h - 0.35f, y1 = h - 0.85f, o = 1.15f;
        int stripes = m.Pick(6, 1, 0);
        for (int i = 0; i < stripes; i++)
        {
            float x0 = a0 + (a1 - a0) * i / stripes, x1 = a0 + (a1 - a0) * (i + 1) / stripes;
            uint dye = m.Middle ? Mix(t.Banner, Rgb(1, 0.96f, 0.88f), 0.45f) : i % 2 == 0 ? t.Banner : Rgb(1, 0.96f, 0.88f);
            m.Both(KitMaterial.Cloth, dye, f.At(x0, y1, o), f.At(x1, y1, o), f.At(x1, y0, 0.01f), f.At(x0, y0, 0.01f));
            m.Both(KitMaterial.Cloth, dye, f.At(x0, y1 - 0.22f, o), f.At(x1, y1 - 0.22f, o), f.At(x1, y1, o), f.At(x0, y1, o));
        }
        if (m.Near)
            foreach (float x in (ReadOnlySpan<float>)[a0 + 0.06f, a1 - 0.06f]) m.Beam(KitMaterial.Timber, t.Oak, f.At(x, y1 - 0.7f, 0), f.At(x, y1 - 0.03f, o - 0.03f), 0.06f, 0.06f);
    }

    // ---- The merchant's house -----------------------------------------------------------------------

    /// <summary>
    /// The house of a merchant who lends money to the king, after Jacques Coeur's at Bourges: smooth
    /// stone, a stair in a turret of its own, great dormers, and a wing behind for the counting-house.
    /// In the timber towns the same man builds four floors of oak.
    /// </summary>
    private static KitMesh FrenchMerchantHouse(int seed, int lod)
    {
        int v = (seed & 0xFFFF) % 12, look = v % 4;
        if (look == 3) return FrenchHouse("french merchant house", seed, lod, v == 7 ? FrenchManner.Eaves : FrenchManner.Timber, 8.8f, 12.0f, 3, false);
        var rng = new Rng(seed);
        var m = new Mason("french merchant house", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int turn = v / 4;
        bool tall = look == 1 ^ turn == 1;
        float side = (look + (turn == 1 ? 1 : 0)) % 2 == 0 ^ turn == 2 && look > 0 ? 1 : -1, high = Draw(rng, 7.0f, 7.6f) + (tall ? 2.9f : 0), hw = 4.4f, front = 5.9f, z0 = -0.9f, rise = turn == 2 ? 7.6f : 6.0f;
        float[] floors = tall ? [3.7f, 7.0f] : [3.7f];
        // To the street, and behind it a wing along one side of a little court.
        var arch = new Opening(0, 0, 2.5f, 3.2f, Head.Pointed, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.3f, Depth = 1.0f };
        FrenchBuild(m, t, new FrenchRange(-hw, hw, z0, front, high, rise, true)
        {
            Floors = floors, Bays = [turn == 2 && look > 0 ? 2 : 3, 1, 2, 1], Dormers = [look == 2 ^ turn > 0 ? 2 : 1, 0, 0, 0], Stacks = 2, Shown = 1, Gate = null, Arcade = -1
        });
        float wing = 5.2f, a = side * (hw - wing), b = side * hw;
        FrenchBuild(m, t, new FrenchRange(Math.Min(a, b), Math.Max(a, b), -6.4f, z0, high - 2.2f, 4.6f, false) { Floors = [3.2f], Bays = [0, side > 0 ? 0 : 2, 1, side > 0 ? 2 : 0], Dormers = [0, 0, 0, 0] });
        // The door is a dressed arch laid on the front, where the middle window of the street floor would be.
        var f = new Facade(new(0, 0, front), Vector3.UnitX);
        float turret = look switch { 0 => -side * hw, 1 => side * (hw - 2.5f), _ => side * hw }, r = look == 1 ? 1.45f : 1.35f;
        if (look == 1)
        {
            // The stair stands before the front, its door at the foot.
            FrenchTour(m, t, turret, front - 0.3f, r, high + 2.4f, 5.6f, FrenchCrown.Plain, 8, 0.15f, false, 1.4f);
            FrenchFootDoor(m, t, turret, front - 0.3f, r, 0.15f, 8, 0, 0.95f, 2.2f);
            for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, turret, front - 0.3f, r, FrenchSides(m, 8), (i % 2 == 0 ? 1 : -1) * MathF.PI / 4, 3.0f + i * (high - 2.0f) / 4, 0.6f, 1.5f);
        }
        else
        {
            float foot = look == 0 ? 0 : 3.9f, up = high + (look == 0 ? 2.6f : 1.6f);
            if (look == 0) FrenchTour(m, t, turret, front - 0.4f, r, up, 5.4f, turn == 2 ? FrenchCrown.Gallery : FrenchCrown.Plain, 12, 0.2f, true, 1.4f);
            else
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // A pair of turrets hung on the corners.
                    int n = m.Pick(10, 8, 5);
                    m.Lathe(FrenchWall, t.Stone, s * hw, front, n, m.Far ? [new(0.05f, foot - 0.8f), new(0.95f, foot + 0.5f), new(0.95f, up)] : [new(0.05f, foot - 1.2f), new(0.6f, foot - 0.4f), new(0.95f, foot + 0.5f), new(0.95f, up)], true, 0.5f);
                    FrenchHat(m, s * hw, front, 0.95f, up, 4.2f, t.Slate, n, true, 0.24f, 1.2f);
                    FrenchTowerLight(m, t, s * hw, front, 0.95f, n, s * 0.5f, foot + 1.4f, 0.45f, 1.4f);
                }
            if (look == 0) for (int i = 0; i < 3; i++) FrenchTowerLight(m, t, turret, front - 0.4f, r, FrenchSides(m, 12), -side * 0.4f, 2.0f + i * (up - 3.0f) / 3, 0.36f, 1.4f);
            m.Anchor("door", f.At(0, 0, 0.1f), f.Out);
            if (!m.Far)
            {
                m.Slab(f, KitMaterial.Ashlar, t.Dressed, -1.15f, 1.15f, 0, 3.35f, m.Near ? 0.16f : 0.08f);
                Vector2[] leaf = new Opening(0, 0.02f, 1.7f, 2.9f, Head.Pointed).Outline(m.Pick(4, 2, 1));
                var corners = new Vector3[leaf.Length];
                for (int i = 0; i < leaf.Length; i++) corners[i] = f.At(leaf[i], m.Near ? 0.175f : 0.095f);
                m.Poly(KitMaterial.Planks, t.Shutter, corners);
            }
            Step(m, 0, front + 0.1f, 2.4f, t.Dressed);
        }
        m.Anchor("torch", f.At(look == 1 ? turret - side * 1.7f : 1.5f, 2.3f, 0.15f), f.Out);
        if (m.Near) m.Slab(f, KitMaterial.Cloth, t.Banner, look == 1 ? -side * 1.2f - 0.4f : -0.4f, look == 1 ? -side * 1.2f + 0.4f : 0.4f, 3.95f, 5.0f, 0.24f, default, 0.2f);
        FrenchGirdle(m, -hw, hw, z0, front, 3.6f, 0.2f, 0.12f, t.Dressed, 1);
        m.Mesh.Footprint = new(4.5f, 6.4f);
        return m.Mesh;
    }

    // ---- In the country -----------------------------------------------------------------------------

    /// <summary>What a village is built of: its own field stone, under slate, stone slabs or thatch.</summary>
    private readonly record struct FrenchVillage(KitMaterial Wall, uint Tint, KitMaterial Roof, uint RoofTint, float Steep)
    {
        public static FrenchVillage Of(int seed, in FrenchTown t)
        {
            var rng = new Rng(seed ^ 0x71C3);
            uint stone = Times(Choose(rng, [Rgb(1.00f, 0.92f, 0.76f), Rgb(1.00f, 0.95f, 0.85f), Rgb(0.96f, 0.88f, 0.74f)]), Draw(rng, 0.94f, 1));
            return ((seed & 0xFFFF) % 4) switch
            {
                // The Dordogne lays its roofs with slabs of the same stone, on slopes as steep as they will hold.
                1 => new(KitMaterial.Rubble, stone, KitMaterial.Slate, Rgb(1.00f, 0.90f, 0.72f), 1.45f),
                // Normandy thatches.
                3 => new(FrenchWall, Rgb(1, 0.97f, 0.90f), KitMaterial.Thatch, Reed(rng), 1.35f),
                _ => new(KitMaterial.Rubble, stone, KitMaterial.Slate, t.Slate, 1.2f)
            };
        }
    }

    /// <summary>A villager's house: stone, one room and a loft, coloured shutters, its oven built against the end.</summary>
    private static KitMesh FrenchCottage(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french cottage", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        FrenchVillage v = FrenchVillage.Of(seed, t);
        bool thatch = v.Roof == KitMaterial.Thatch, oven = (seed & 0xFFFF) % 3 == 0;
        float w = Draw(rng, 6.4f, 7.2f) - (oven ? 0.7f : 0), d = Draw(rng, 4.9f, 5.4f), h = Draw(rng, 2.5f, 2.8f), rise = d / 2 * v.Steep * Draw(rng, 0.95f, 1.1f), side = Chance(rng, 0.5f) ? 1 : -1;
        float hw = w / 2, hd = d / 2, doorAt = side * w * Draw(rng, 0.02f, 0.16f);
        uint wall = thatch && m.Far ? Distant(v.Tint, t.Oak) : v.Tint;
        var glass = new Opening(0, 0.95f, 0.75f, 0.95f) { FrameMaterial = thatch ? KitMaterial.Timber : KitMaterial.Ashlar, FrameTint = thatch ? t.Oak : t.Dressed, Frame = 0.13f, Uprights = 1, Levels = 1, Shutters = thatch ? 0 : t.Shutter, Depth = 0.14f };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd);
            float wide = s % 2 == 0 ? w : d;
            List<Opening> holes = s switch
            {
                0 => [new Opening(doorAt, 0, 0.95f, 1.95f, thatch ? Head.Flat : Head.Round, Fill.Door) { Tint = t.Shutter, FrameMaterial = glass.FrameMaterial, FrameTint = glass.FrameTint, Frame = 0.15f, Depth = 0.18f }, glass with { X = (doorAt - hw) / 2 - 0.1f }, glass with { X = (doorAt + hw) / 2 + 0.1f }],
                2 => [glass with { X = w * 0.2f, Shutters = 0 }],
                _ => s == (side > 0 ? 3 : 1) ? [glass with { X = 0.6f, Shutters = 0 }] : []
            };
            if (s % 2 == 1) m.Gable(f, wide, h, rise, holes, v.Wall, wall); else m.Wall(f, wide, h, holes, v.Wall, wall);
            if (!thatch) continue;
            Framing(m, f, wide, h, holes, s % 2 == 0 ? 5 : 3, 0, t.Oak, false, s == 2);
            if (s % 2 == 1) GableFraming(m, f, wide, h, rise, t.Oak);
        }
        if (thatch) CornerPosts(m, -hw, hw, -hd, hd, 0, h, t.Oak);
        Step(m, doorAt, hd, 1.3f, t.Dressed);
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(d, -hw, hw, h, rise)
            {
                Material = v.Roof, Tint = v.RoofTint, EdgeTint = t.Oak, GableMaterial = v.Wall, GableTint = wall, Sag = Draw(rng, 0.03f, 0.1f), Along = thatch ? 6 : 3, Up = thatch ? 3 : 1,
                Thick = thatch ? 0.32f : 0.11f, Eave = thatch ? 0.42f : 0.28f, Undercut = thatch ? 0.14f : 0, Kick = 0.1f, VergeFront = thatch ? 0.26f : 0.1f, VergeBack = thatch ? 0.26f : 0.1f
            });
        float slope = rise / hd;
        // The loft has a door in the roof, where the hay goes in.
        var like = new RoofPlan(1, 0, 1, 0, 1) { Material = KitMaterial.Slate, Tint = thatch ? t.Slate : v.RoofTint };
        Dormer(m, -doorAt * 0.6f, hd - 0.35f, h + 0.35f * slope + (thatch ? 0.35f : 0.12f), slope, 1.3f, 1.15f, FrenchWall, thatch ? v.Tint : t.Stone, t.Oak, like);
        Chimney(m, side * (hw - 0.42f), 0, h + rise * 0.55f, h + rise + 0.95f, 0.72f, 1.15f, KitMaterial.Rubble, thatch ? t.Block : v.Tint);
        if (oven)
        {
            // A bread oven: half a drum under a half cone.
            int n = m.Pick(12, 8, 6);
            m.Lathe(v.Wall == FrenchWall ? KitMaterial.Rubble : v.Wall, v.Tint, side * hw, 0, n, [new(1.15f, 0), new(1.15f, 1.55f)], true, 0.5f);
            m.Lathe(KitMaterial.Slate, thatch ? t.Slate : v.RoofTint, side * hw, 0, n, m.Far ? [new(1.15f, 1.55f), new(0.05f, 2.7f)] : [new(1.05f, 1.5f), new(1.38f, 1.5f), new(0.05f, 2.8f)], true, 0.5f);
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>
    /// A longère: house and byre in one long low range, a cart door at one end, and at the other the
    /// dovecote that only a farmer with land of his own might keep.
    /// </summary>
    private static KitMesh FrenchFarmhouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french farmhouse", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        FrenchVillage v = FrenchVillage.Of(seed, t);
        bool thatch = v.Roof == KitMaterial.Thatch, round = (seed & 0xFFFF) % 3 == 1, tower = (seed & 0xFFFF) % 3 != 2;
        float side = Chance(rng, 0.5f) ? 1 : -1, tw = 2.9f, w = tower ? 8.6f : 10.8f, d = Draw(rng, 5.5f, 6.0f), h = Draw(rng, 2.7f, 3.0f), rise = d / 2 * v.Steep;
        float cx = tower ? side * 1.1f : 0, hw = w / 2, hd = d / 2;
        uint wall = thatch && m.Far ? Distant(v.Tint, t.Oak) : v.Tint;
        KitMaterial frame = thatch ? KitMaterial.Timber : KitMaterial.Ashlar;
        uint dressed = thatch ? t.Oak : t.Dressed;
        using (m.At(cx, 0, 0))
        {
            var glass = new Opening(0, 0.95f, 0.85f, 1.05f) { FrameMaterial = frame, FrameTint = dressed, Frame = 0.13f, Uprights = 1, Levels = 1, Shutters = thatch ? 0 : t.Shutter, Depth = 0.14f };
            float cart = side * (hw - 1.7f), door = -side * w * 0.12f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                float wide = s % 2 == 0 ? w : d;
                List<Opening> holes = s switch
                {
                    0 =>
                    [
                        new Opening(door, 0, 1.0f, 2.05f, thatch ? Head.Flat : Head.Round, Fill.Door) { Tint = t.Shutter, FrameMaterial = frame, FrameTint = dressed, Frame = 0.15f, Depth = 0.18f },
                        glass with { X = door + side * 1.75f }, glass with { X = door - side * 1.75f },
                        new Opening(cart, 0, 2.1f, 2.35f, thatch ? Head.Flat : Head.Round, Fill.Door) { Tint = t.Oak, FrameMaterial = frame, FrameTint = dressed, Frame = 0.2f, Depth = 0.25f }
                    ],
                    2 => [glass with { X = w * 0.25f, Shutters = 0 }, glass with { X = -w * 0.2f, Shutters = 0 }],
                    _ => s == (side > 0 ? 1 : 3) || !tower ? [glass with { X = 0, Y = h + 0.5f, W = 0.6f, H = 0.8f, Shutters = 0 }] : []
                };
                if (s % 2 == 1) m.Gable(f, wide, h, rise, holes, v.Wall, wall); else m.Wall(f, wide, h, holes, v.Wall, wall);
                if (!thatch) continue;
                Framing(m, f, wide, h, holes, s % 2 == 0 ? 7 : 3, s == 0 ? 0 : 1, t.Oak, false, s != 0);
                if (s % 2 == 1) GableFraming(m, f, wide, h, rise, t.Oak);
            }
            if (thatch) CornerPosts(m, -hw, hw, -hd, hd, 0, h, t.Oak);
            Step(m, door, hd, 1.4f, t.Dressed);
            using (m.At(0, 0, 0, QuarterTurn))
                m.Roof(new RoofPlan(d, -hw, hw, h, rise)
                {
                    Material = v.Roof, Tint = v.RoofTint, EdgeTint = t.Oak, GableMaterial = v.Wall, GableTint = wall, Sag = Draw(rng, 0.03f, 0.12f), Along = thatch ? 6 : 3, Up = thatch ? 3 : 1,
                    Thick = thatch ? 0.32f : 0.11f, Eave = thatch ? 0.42f : 0.28f, Undercut = thatch ? 0.14f : 0, Kick = 0.1f, VergeFront = thatch ? 0.26f : 0.1f, VergeBack = thatch ? 0.26f : 0.1f
                });
            float slope = rise / hd;
            var like = new RoofPlan(1, 0, 1, 0, 1) { Material = KitMaterial.Slate, Tint = thatch ? t.Slate : v.RoofTint };
            foreach (float x in (ReadOnlySpan<float>)[cart, door - side * 1.1f])
                Dormer(m, x, hd - 0.35f, h + 0.35f * slope + (thatch ? 0.35f : 0.12f), slope, 1.4f, 1.25f, FrenchWall, thatch ? v.Tint : t.Stone, t.Oak, like);
            Chimney(m, -side * w * 0.1f, -0.2f, h + rise * 0.55f, h + rise + 0.95f, 1.2f, 0.72f, KitMaterial.Rubble, thatch ? t.Block : v.Tint);
        }
        if (tower)
        {
            // The dovecote: a string course that rats cannot climb, a row of holes under the eaves.
            float x = -side * (5.4f - tw / 2), z = hd - tw / 2 - 0.4f, high = Draw(rng, 5.6f, 6.6f), cap = round ? 3.4f : 3.0f;
            KitMaterial stone = KitMaterial.Rubble;
            uint tint = thatch ? t.Block : v.Tint, slab = thatch ? t.Slate : v.RoofTint;
            if (round)
            {
                int n = m.Pick(16, 10, 6);
                float r = tw / 2;
                m.Lathe(stone, tint, x, z, n, [new(r, 0), new(r, high)], true, 0.5f);
                if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(r - 0.01f, high - 2.0f), new(r + 0.14f, high - 1.9f), new(r + 0.14f, high - 1.78f), new(r - 0.01f, high - 1.7f)], true, 0.5f);
                FrenchHat(m, x, z, r, high, cap, slab, n, true, 0.28f, 1.1f);
                for (int i = 0; i < 6 && m.Near; i++) FrenchTowerLight(m, t, x, z, r, n, MathF.Tau * (i + 0.5f) / 6, high - 1.25f, 0.28f, 0.4f, Fill.Dark);
            }
            else
            {
                float r = tw / 2;
                for (int s = 0; s < 4; s++)
                {
                    List<Opening> holes = [];
                    if (m.Near) for (int i = 0; i < 3; i++) holes.Add(new Opening((i - 1) * 0.6f, high - 1.2f, 0.24f, 0.4f, Head.Round, Fill.Dark) { Frame = 0, Depth = 0.2f });
                    m.Wall(Facade.Around(s, x - r, x + r, z - r, z + r), tw, high, holes, stone, tint);
                }
                if (m.Near) FrenchGirdle(m, x - r, x + r, z - r, z + r, high - 1.8f, 0.16f, 0.14f, t.Dressed);
                FrenchComble(m, t with { Slate = slab }, x, z, tw, tw, high, cap, true, 1.1f, false, 1);
            }
        }
        m.Mesh.Footprint = new(5.4f, hd);
        return m.Mesh;
    }
}
