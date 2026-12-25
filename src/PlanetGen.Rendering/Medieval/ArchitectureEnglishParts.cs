// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What hangs on a house, stands before it and is sold out of it: bays, galleries, stairs, counters, signs, casks and washing.
public static partial class Architecture
{
    /// <summary>What a shop sells, or a craftsman hangs out over his door.</summary>
    private enum EnglishTrade { Loaf, Pretzel, Boot, Key, Shears, Tankard, Fish, Horseshoe, Cask, Pot, Cloth, Star, Tub }

    /// <summary>How the street floor of a house is opened for trade.</summary>
    private enum EnglishShop
    {
        /// <summary>Not at all.</summary>
        Rooms,
        /// <summary>One wide hatch, its lower shutter let down as the counter.</summary>
        Hatch,
        /// <summary>Two of them, side by side.</summary>
        Twin,
        /// <summary>Two arches of cut stone with a counter in them.</summary>
        Arches,
        /// <summary>One great arch down to the ground.</summary>
        Arch
    }

    // ---- Bays, galleries, stairs --------------------------------------------------------------------

    /// <summary>A bay window that hangs on a front, one storey high or more.</summary>
    /// <param name="canted">With slanting sides rather than square ones.</param>
    /// <param name="floors">Heights of its storeys.</param>
    /// <param name="standing">Whether it goes down to the ground instead of ending in a corbel.</param>
    /// <param name="shown">Whether it is still drawn on the far model.</param>
    /// <param name="sink">How far behind the plane of the facade its corbel ends, where the wall below stands back.</param>
    private static void EnglishBayWindow(Mason m, in Facade f, float x, float y, float w, float reach, ReadOnlySpan<float> floors, bool canted, KitMaterial wall, uint tint, KitMaterial trim, uint trimTint,
                                         KitMaterial cover, uint coverTint, bool standing = false, bool shown = false, float sink = 0)
    {
        float inner = canted ? w * 0.27f : w / 2, total = 0;
        foreach (float h in floors) total += h;
        Span<Vector2> plan = [new(x - w / 2, 0), new(x - inner, reach), new(x + inner, reach), new(x + w / 2, 0)];
        Facade g = f;
        float at = y;
        foreach (float h in floors)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = f.At(plan[i].X, at, plan[i].Y), b = f.At(plan[i + 1].X, at, plan[i + 1].Y);
                float wide = Vector3.Distance(a, b);
                var side = new Facade((a + b) / 2, Vector3.Normalize(b - a));
                List<Opening> holes = [];
                if (wide > 0.5f) holes.Add(new Opening(0, h * 0.36f, wide - 0.3f, h * 0.5f) { FrameMaterial = trim, FrameTint = trimTint, Frame = 0.1f, Depth = 0.08f, Uprights = wide > 1.5f ? 3 : wide > 0.95f ? 1 : 0, Levels = 1, Landmark = i == 1 && w > 2 });
                if (!m.Far) m.Wall(side, wide, h, holes, wall, tint, false);
                else
                {
                    if (shown && at == y) m.Wall(side, wide, total, [], wall, tint, false);
                    EnglishFar(m, side, shown ? holes : holes.ConvertAll(o => o with { Landmark = false }));
                }
                if (!m.Near || i != 1) continue;
                m.Slab(side, trim, trimTint, -wide / 2, wide / 2, h - 0.14f, h, 0.06f);
                m.Slab(side, trim, trimTint, -wide / 2, wide / 2, -0.01f, 0.14f, 0.05f);
                if (trim == KitMaterial.Timber) foreach (int e in (ReadOnlySpan<int>)[-1, 1]) m.Beam(trim, trimTint, side.At(e * (wide / 2 - 0.04f), 0.1f, -0.03f), side.At(e * (wide / 2 - 0.04f), h - 0.1f, -0.03f), 0.13f, 0.13f, false, side.Out);
            }
            at += h;
        }
        if (m.Far && !shown) return;
        // Down to the wall in a corbel, up to it in a little roof.
        float drop = Math.Min(reach * 1.3f, 0.9f), rise = Math.Min(reach * 1.25f, 0.85f), over = m.Far ? 0 : 0.1f;
        for (int i = 0; i < 3; i++)
        {
            Vector2 a = plan[i], b = plan[i + 1];
            Vector3 Down(Vector2 p) => g.At(x + (p.X - x) * 0.6f, y - drop, p.Y * 0.3f - sink * 0.6f);
            Vector3 Up(Vector2 p) => g.At(x + (p.X - x) * 0.6f, at + rise, 0);
            Vector3 Out(Vector2 p, float h) => g.At(p.X + (p.X > x ? over : -over), h, p.Y + (p.Y > 0 ? over : 0));
            if (!standing) m.Quad(trim, Times(trimTint, 0.8f), Down(a), Down(b), g.At(b.X, y, b.Y), g.At(a.X, y, a.Y));
            m.Quad(cover, coverTint, Out(a, at), Out(b, at), Up(b), Up(a));
        }
        if (!standing)
        {
            Vector3 D(int i, Span<Vector2> plan) => g.At(x + (plan[i].X - x) * 0.6f, y - drop, plan[i].Y * 0.3f - sink * 0.6f);
            m.Quad(trim, Times(trimTint, 0.6f), D(0, plan), D(3, plan), D(2, plan), D(1, plan));
        }
        if (over > 0) m.Poly(KitMaterial.Planks, Rgb(0.55f, 0.5f, 0.46f), [g.At(plan[0].X - over, at, 0), g.At(plan[3].X + over, at, 0), g.At(plan[2].X + over, at, plan[2].Y + over), g.At(plan[1].X - over, at, plan[1].Y + over)]);
    }

    /// <summary>A gallery of wood along a wall: boards, posts and a rail.</summary>
    /// <param name="legs">How far its posts go down below its floor; 0 for one on brackets.</param>
    /// <param name="head">How far they go up, to carry a roof or the gallery above.</param>
    /// <param name="rail">0 balusters, 1 boards, 2 saltires.</param>
    /// <param name="ends">Whether there is a rail at the left and the right end, one bit each.</param>
    private static void EnglishGallery(Mason m, in Facade f, float x0, float x1, float y, float reach, uint oak, int posts, float legs, float head, int rail, int ends = 3)
    {
        if (m.Far) return;
        using var _ = m.Within(MonumentFrameOf(f, 0, y));
        const float high = 0.95f, p = 0.13f;
        float front = reach - 0.02f;
        if (m.Middle) posts = (posts + 3) / 2;
        m.Box(KitMaterial.Planks, Times(oak, 0.92f), new(x0 + 0.01f, -0.12f, -0.01f), new(x1 - 0.01f, 0.01f, reach), Sides.Back, Vector3.UnitX);
        for (int i = 0; i < posts; i++)
        {
            float x = x0 + p / 2 + (x1 - x0 - p) * i / (posts - 1);
            m.Box(KitMaterial.Timber, oak, new(x - p / 2, -legs, front - p), new(x + p / 2, Math.Max(head, high + 0.04f), front + 0.012f), (legs > y - 0.02f ? Sides.Bottom : 0) | (m.Middle ? Sides.Top : 0), Vector3.UnitY);
            if (legs > 0 || !m.Near) continue;
            m.Beam(KitMaterial.Timber, oak, new(x, -0.8f, 0), new(x, -0.1f, front - 0.12f), 0.11f, 0.11f, false);
        }
        Rail(new(x0, 0, front - p / 2), new(x1, 0, front - p / 2), (x1 - x0) * 0.98f);
        if ((ends & 1) != 0) Rail(new(x0 + p / 2, -0.012f, 0), new(x0 + p / 2, -0.012f, front), reach);
        if ((ends & 2) != 0) Rail(new(x1 - p / 2, -0.012f, 0), new(x1 - p / 2, -0.012f, front), reach);

        void Rail(Vector3 a, Vector3 b, float length)
        {
            Vector3 top = new(0, high, 0), up = Vector3.UnitY;
            if (m.Near) m.Beam(KitMaterial.Timber, oak, a + top, b + top, 0.1f, 0.09f, false);
            if (rail == 1 || m.Middle)
            {
                m.Both(KitMaterial.Planks, Times(oak, m.Middle && rail != 1 ? 0.62f : 0.9f), a + up * 0.08f, b + up * 0.08f, b + up * (high - 0.05f), a + up * (high - 0.05f), Vector3.UnitY);
                return;
            }
            m.Beam(KitMaterial.Timber, oak, a + up * 0.1f, b + up * 0.1f, 0.07f, 0.07f, false);
            int count = Math.Max(1, (int)MathF.Round(length / (rail == 0 ? 0.44f : 1.25f)));
            for (int i = 0; i < count; i++)
            {
                Vector3 c = Vector3.Lerp(a, b, (i + 0.5f) / count), half = (b - a) / count * 0.46f;
                if (rail == 0) Stick(c + up * 0.12f, c + up * (high - 0.04f));
                else
                {
                    Stick(c - half + up * 0.12f, c + half + up * (high - 0.04f));
                    Stick(c + half + up * 0.12f, c - half + up * (high - 0.04f));
                }
            }
        }
        // Three sides are enough for something as thick as a wrist.
        void Stick(Vector3 a, Vector3 b) => CampTube(m, KitMaterial.Timber, oak, [a, b], [0.035f], 3, Cut.Open);
    }

    /// <summary>A flight of steps along a wall.</summary>
    /// <param name="foot">Where along the wall it begins, and <paramref name="head"/> where it arrives, at the height y.</param>
    /// <param name="stone">Solid masonry rather than strings and treads of oak.</param>
    private static void EnglishFlight(Mason m, in Facade f, float foot, float head, float y, float wide, bool stone, KitMaterial wall, uint tint, uint oak, bool rail = true)
    {
        if (m.Far) return;
        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
        int dir = head > foot ? 1 : -1, n = m.Pick(Math.Max(3, (int)MathF.Round(y / 0.24f)), 3, 1);
        float run = MathF.Abs(head - foot);
        if (stone)
            for (int i = 0; i < n; i++)
            {
                float a = foot + dir * run * i / n, b = foot + dir * run * (i + 1) / n;
                m.Box(wall, tint, new(Math.Min(a, b), 0, 0), new(Math.Max(a, b), y * (i + 1) / n, wide), Sides.Bottom | (i == n - 1 ? 0 : dir > 0 ? Sides.Right : Sides.Left));
            }
        else
        {
            foreach (float z in m.Near ? (ReadOnlySpan<float>)[0.078f, wide - 0.06f] : [wide - 0.06f]) m.Beam(KitMaterial.Timber, oak, new(foot, -0.05f, z), new(head, y - 0.1f, z), 0.08f, 0.26f);
            for (int i = 0; i < n; i++)
            {
                float a = foot + dir * run * (i + 0.6f) / n, half = m.Near ? 0.14f : run / n * 0.45f;
                m.Box(KitMaterial.Planks, Times(oak, 0.95f), new(a - half, y * (i + 0.8f) / n - 0.05f, 0.03f), new(a + half, y * (i + 0.8f) / n, wide - 0.03f), Sides.None, Vector3.UnitZ);
            }
        }
        if (!rail || !m.Near) return;
        float o = wide - 0.07f;
        m.Beam(KitMaterial.Timber, oak, new(foot + dir * 0.1f, 0.95f, o), new(head - dir * 0.01f, y + 0.95f, o), 0.08f, 0.09f, true);
        for (int i = 0; i < 4; i++)
        {
            float t = 0.04f + 0.31f * i, x = foot + (head - foot) * t;
            m.Beam(KitMaterial.Timber, oak, new(x, y * t - 0.05f, o), new(x, y * t + 0.95f, o), 0.065f, 0.065f, false);
        }
    }

    // ---- Shops --------------------------------------------------------------------------------------

    /// <summary>The openings of a shop between two points of a front, with its counter, its wares and whatever keeps the rain off them.</summary>
    /// <param name="shelter">0 none, 1 a pentice of boards, 2 a striped awning, 3 the upper shutter propped open.</param>
    private static void EnglishShopFront(Mason m, in Facade f, List<Opening> holes, float x0, float x1, float high, EnglishShop kind, EnglishTrade trade, int shelter, uint oak, KitMaterial trim, uint trimTint, uint dye)
    {
        float mid = (x0 + x1) / 2, wide = x1 - x0;
        if (kind == EnglishShop.Arch)
        {
            holes.Add(new Opening(mid, 0, Math.Min(2.5f, wide - 0.3f), Math.Min(high - 0.4f, 2.8f), Head.Round, Fill.Dark) { FrameMaterial = trim, FrameTint = trimTint, Frame = 0.24f, Depth = 0.9f, Landmark = true });
            if (m.Near) EnglishWares(m, new Facade(f.At(0, 0.55f, -0.55f), f.Right), mid - 0.7f, mid + 0.7f, trade, 0.5f);
            return;
        }
        int count = kind == EnglishShop.Hatch ? 1 : 2;
        float each = Math.Min(wide / count - 0.24f, kind == EnglishShop.Hatch ? 2.7f : 1.7f), sill = 0.85f, tall = Math.Min(high - sill - 0.42f, kind == EnglishShop.Arches ? 1.75f : 1.45f), step = Math.Min(wide / count, each + 0.36f);
        for (int i = 0; i < count; i++)
            holes.Add(new Opening(mid + (i - (count - 1) / 2f) * step, sill, each, tall, kind == EnglishShop.Arches ? Head.Round : Head.Flat, Fill.Dark)
            { FrameMaterial = trim, FrameTint = trimTint, Frame = kind == EnglishShop.Arches ? 0.15f : 0.12f, Depth = 0.55f, Landmark = i == 0 });
        float a = mid - (count - 1) / 2f * step - each / 2, b = mid + (count - 1) / 2f * step + each / 2;
        if (m.Far) return;
        const float reach = 0.62f;
        m.Slab(f, KitMaterial.Planks, oak, a - 0.05f, b + 0.05f, sill - 0.13f, sill - 0.05f, reach, f.Right);
        if (m.Near)
        {
            foreach (float x in (ReadOnlySpan<float>)[a + 0.15f, b - 0.15f]) m.Beam(KitMaterial.Timber, oak, f.At(x, sill - 0.6f), f.At(x, sill - 0.13f, reach * 0.8f), 0.07f, 0.07f, false);
            EnglishWares(m, new Facade(f.At(0, sill - 0.05f, 0.3f), f.Right), a + 0.1f, b - 0.1f, trade, 0.42f);
            // A shelf inside, so that the dark has something in it.
            m.Slab(new Facade(f.At(0, 0, -0.54f), f.Right), KitMaterial.Planks, Times(oak, 0.7f), a + 0.02f, a + each - 0.02f, sill + tall * 0.45f, sill + tall * 0.45f + 0.05f, 0.25f, f.Right);
            EnglishWares(m, new Facade(f.At(0, sill + tall * 0.45f + 0.05f, -0.42f), f.Right), a + 0.15f, a + each - 0.15f, trade, 0.2f);
        }
        float top = Math.Min(sill + tall + 0.55f, high - 0.06f);
        if (shelter == 1) Pentice(m, f.At(a - 0.15f, 0).X, f.At(b + 0.15f, 0).X, top, f.Origin.Z, 0.8f, KitMaterial.Planks, Rgb(0.9f, 0.86f, 0.8f), oak);
        else if (shelter == 2) EnglishAwning(m, f, a - 0.12f, b + 0.12f, top, 0.88f, dye, oak);
        else if (shelter == 3 && kind != EnglishShop.Arches)
        {
            // The upper shutter, up on two stays.
            Vector3 l = f.At(a, sill + tall - 0.02f, 0.05f), r = f.At(b, sill + tall - 0.02f, 0.05f), lo = f.At(a, sill + tall + 0.12f, 0.8f), ro = f.At(b, sill + tall + 0.12f, 0.8f), t = new(0, 0.05f, 0);
            m.Quad(KitMaterial.Planks, oak, lo + t, ro + t, r + t, l + t, f.Right);
            m.Quad(KitMaterial.Planks, Times(oak, 0.8f), l, r, ro, lo, f.Right);
            m.Quad(KitMaterial.Timber, oak, lo, ro, ro + t, lo + t, f.Right);
            m.Quad(KitMaterial.Timber, oak, l, lo, lo + t, l + t, lo - l);
            m.Quad(KitMaterial.Timber, oak, ro, r, r + t, ro + t, lo - l);
            if (m.Near) foreach (float x in (ReadOnlySpan<float>)[a + 0.06f, b - 0.06f]) m.Beam(KitMaterial.Timber, oak, f.At(x, sill, 0.03f), f.At(x, sill + tall + 0.1f, 0.72f), 0.05f, 0.05f, false);
        }
    }

    /// <summary>An awning of striped cloth on two stays, with a little fringe.</summary>
    private static void EnglishAwning(Mason m, in Facade f, float x0, float x1, float y, float reach, uint dye, uint oak)
    {
        if (m.Far) return;
        int stripes = m.Pick(Math.Max(3, (int)((x1 - x0) / 0.5f)), 1, 0);
        uint pale = Rgb(1, 0.96f, 0.88f);
        float low = y - reach * 0.5f;
        for (int i = 0; i < stripes; i++)
        {
            float a = x0 + (x1 - x0) * i / stripes, b = x0 + (x1 - x0) * (i + 1) / stripes;
            uint cloth = m.Middle ? Mix(dye, pale, 0.45f) : i % 2 == 0 ? dye : pale;
            m.Both(KitMaterial.Cloth, cloth, f.At(a, low, reach), f.At(b, low, reach), f.At(b, y, 0.012f), f.At(a, y, 0.012f));
            m.Both(KitMaterial.Cloth, Times(cloth, 0.94f), f.At(a, low - 0.2f, reach), f.At(b, low - 0.2f, reach), f.At(b, low, reach), f.At(a, low, reach));
        }
        if (m.Near) foreach (float x in (ReadOnlySpan<float>)[x0 + 0.06f, x1 - 0.06f]) m.Beam(KitMaterial.Timber, oak, f.At(x, low - 0.62f, 0), f.At(x, low - 0.03f, reach - 0.03f), 0.05f, 0.05f, false);
    }

    /// <summary>Goods set out in a row on a board whose middle runs along the foot of a facade.</summary>
    /// <param name="deep">How far the board reaches from front to back.</param>
    private static void EnglishWares(Mason m, in Facade f, float x0, float x1, EnglishTrade trade, float deep)
    {
        if (!m.Near) return;
        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
        float step = trade is EnglishTrade.Cloth or EnglishTrade.Fish ? 0.42f : trade is EnglishTrade.Pot or EnglishTrade.Tankard ? 0.36f : 0.33f;
        int count = Math.Clamp((int)((x1 - x0) / step), 1, 6);
        for (int i = 0; i < count; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / count, z = (float)m.Trim.Range(-0.3, 0.3) * deep;
            switch (trade)
            {
                case EnglishTrade.Loaf or EnglishTrade.Pretzel:
                    uint crust = Times(Choose(m.Trim, [Rgb(0.86f, 0.56f, 0.28f), Rgb(0.94f, 0.68f, 0.38f), Rgb(0.70f, 0.42f, 0.22f)]), 1);
                    m.Lathe(KitMaterial.Plaster, crust, x, z, 6, [new(0.13f, 0), new(0.11f, 0.09f), new(0.01f, 0.13f)]);
                    if (deep > 0.3f && i % 2 == 0) m.Lathe(KitMaterial.Plaster, Times(crust, 0.9f), x + 0.1f, -z, 6, [new(0.12f, 0), new(0.1f, 0.08f), new(0.01f, 0.12f)]);
                    break;
                case EnglishTrade.Cloth or EnglishTrade.Shears:
                    m.Block(KitMaterial.Cloth, Dye(m.Trim), x, 0, 0, 0.3f, 0.12f, Math.Min(deep, 0.45f));
                    if (i % 2 == 0) m.Block(KitMaterial.Cloth, Dye(m.Trim), x + 0.02f, 0.12f, 0.01f, 0.27f, 0.11f, Math.Min(deep, 0.42f));
                    break;
                case EnglishTrade.Fish:
                    m.Block(KitMaterial.Planks, Rgb(0.9f, 0.85f, 0.8f), x, 0, 0, 0.36f, 0.07f, Math.Min(deep, 0.42f));
                    for (int k = 0; k < 2; k++) m.Block(KitMaterial.Hide, Rgb(0.72f, 0.80f, 0.86f), x - 0.08f + 0.16f * k, 0.07f, 0, 0.09f, 0.05f, Math.Min(deep, 0.36f));
                    break;
                case EnglishTrade.Pot or EnglishTrade.Tankard or EnglishTrade.Cask:
                    uint clay = trade == EnglishTrade.Pot ? Choose(m.Trim, [Rgb(0.80f, 0.46f, 0.30f), Rgb(0.62f, 0.40f, 0.28f), Rgb(0.56f, 0.62f, 0.44f)]) : Rgb(0.78f, 0.66f, 0.52f);
                    m.Lathe(trade == EnglishTrade.Pot ? KitMaterial.Plaster : KitMaterial.Planks, clay, x, z, 5, [new(0.07f, 0), new(0.12f, 0.11f), new(0.07f, 0.25f), new(0.01f, 0.23f)]);
                    break;
                case EnglishTrade.Boot:
                    m.Block(KitMaterial.Hide, Rgb(0.42f, 0.28f, 0.20f), x, 0, 0.04f, 0.1f, 0.09f, 0.26f);
                    m.Block(KitMaterial.Hide, Rgb(0.46f, 0.31f, 0.22f), x, 0.09f, -0.03f, 0.1f, 0.18f, 0.11f);
                    break;
                default:
                    m.Block(KitMaterial.Iron, Rgb(0.75f, 0.74f, 0.74f), x, 0, 0, 0.14f, 0.06f + 0.04f * (i % 3), Math.Min(deep, 0.36f));
                    break;
            }
        }
    }

    /// <summary>
    /// A sign on an iron bracket at right angles to a front. There is no writing on it: what is sold here is shown to people who cannot read.
    /// </summary>
    /// <param name="board">Its painted board, or 0 for the thing itself, cut out and gilded.</param>
    private static void EnglishSign(Mason m, float x, float y, float z, EnglishTrade trade, uint board, uint gold, float size = 1)
    {
        if (m.Far) return;
        // Along the street's width; both faces are the same.
        using var _ = m.At(x, y, z, -QuarterTurn);
        float r = 0.33f * size, cx = 0.14f + r, cy = -0.12f - r;
        if (m.Near) m.Beam(KitMaterial.Iron, White, new(-0.02f, 0, 0), new(cx + r + 0.03f, 0, 0), 0.04f, 0.04f);
        else
        {
            m.Both(KitMaterial.Iron, White, new(0, -0.03f, 0), new(cx + r, -0.03f, 0), new(cx + r, 0.03f, 0), new(0, 0.03f, 0));
            m.Both(KitMaterial.Planks, board == 0 ? gold : board, new(cx - r, cy - r, 0), new(cx + r, cy - r, 0), new(cx + r, cy + r, 0), new(cx - r, cy + r, 0));
            return;
        }
        m.Beam(KitMaterial.Iron, White, new(-0.02f, -0.42f, 0), new(cx, -0.02f, 0), 0.03f, 0.03f, false);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Iron, White, new(cx + s * r * 0.6f, 0, 0), new(cx + s * r * 0.6f, cy + r * 0.9f, 0), 0.02f, 0.02f, false);
        if (board != 0) MonumentCut(m, KitMaterial.Planks, board, [new(cx - r, cy - r * 0.8f), new(cx, cy - r * 1.15f), new(cx + r, cy - r * 0.8f), new(cx + r, cy + r), new(cx - r, cy + r)], -0.025f, 0.025f);
        float q = board != 0 ? r * 0.72f : r, t = board != 0 ? 0.04f : 0.05f;
        void Cut(uint tint, float thick, params ReadOnlySpan<Vector2> p)
        {
            Span<Vector2> at = stackalloc Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) at[i] = new(cx + p[i].X * q, cy + p[i].Y * q);
            MonumentCut(m, KitMaterial.Plaster, tint, at, -thick, thick);
        }
        void Rod(float ax, float ay, float bx, float by, float w) => m.Beam(KitMaterial.Plaster, gold, new(cx + ax * q, cy + ay * q, 0), new(cx + bx * q, cy + by * q, 0), 2 * t, w * q, true, Vector3.UnitY);
        void Ring(float ox, float oy, float rad, float w, int n, float from = 0, float to = MathF.Tau)
        {
            for (int i = 0; i < n; i++)
            {
                float a = from + (to - from) * i / n, b = from + (to - from) * (i + 1) / n;
                Rod(ox + rad * MathF.Cos(a), oy + rad * MathF.Sin(a), ox + rad * MathF.Cos(b), oy + rad * MathF.Sin(b), w);
            }
        }
        uint dark = Times(gold, 0.55f);
        switch (trade)
        {
            case EnglishTrade.Loaf:
                Cut(gold, t, new(-0.95f, -0.1f), new(-0.6f, -0.5f), new(0.6f, -0.5f), new(0.95f, -0.1f), new(0.7f, 0.4f), new(0, 0.6f), new(-0.7f, 0.4f));
                foreach (float k in (ReadOnlySpan<float>)[-0.45f, 0, 0.45f]) Cut(dark, t + 0.006f, new(k - 0.14f, -0.2f), new(k - 0.02f, -0.2f), new(k + 0.14f, 0.3f), new(k + 0.02f, 0.3f));
                break;
            case EnglishTrade.Pretzel:
                Ring(-0.45f, 0.2f, 0.44f, 0.2f, 6, 0.4f, 4.9f);
                Ring(0.45f, 0.2f, 0.44f, 0.2f, 6, MathF.PI - 0.4f, MathF.PI - 4.9f);
                Rod(-0.4f, -0.25f, 0.3f, -0.7f, 0.2f);
                Rod(0.4f, -0.25f, -0.3f, -0.7f, 0.2f);
                break;
            case EnglishTrade.Boot:
                Cut(gold, t, new(-0.45f, -0.4f), new(0.15f, -0.4f), new(0.2f, 0.9f), new(-0.5f, 0.9f));
                Cut(gold, t * 0.9f, new(-0.45f, -0.8f), new(0.85f, -0.8f), new(0.8f, -0.5f), new(0.2f, -0.2f), new(-0.45f, -0.38f));
                break;
            case EnglishTrade.Key:
                Ring(0, 0.6f, 0.3f, 0.16f, 6);
                Rod(0, 0.32f, 0, -0.95f, 0.18f);
                Rod(0.05f, -0.85f, 0.42f, -0.85f, 0.16f);
                Rod(0.05f, -0.5f, 0.34f, -0.5f, 0.16f);
                break;
            case EnglishTrade.Shears or EnglishTrade.Cloth:
                Rod(-0.4f, 0.9f, 0.22f, -0.35f, 0.17f);
                Rod(0.4f, 0.9f, -0.22f, -0.35f, 0.16f);
                Ring(0.34f, -0.62f, 0.27f, 0.13f, 5);
                Ring(-0.34f, -0.62f, 0.27f, 0.13f, 5);
                break;
            case EnglishTrade.Tankard:
                Cut(gold, t, new(-0.55f, -0.8f), new(0.4f, -0.8f), new(0.3f, 0.6f), new(-0.45f, 0.6f));
                Cut(Rgb(0.98f, 0.96f, 0.9f), t + 0.004f, new(-0.5f, 0.55f), new(0.36f, 0.55f), new(0.25f, 0.9f), new(-0.4f, 0.9f));
                Ring(0.4f, -0.1f, 0.38f, 0.14f, 4, -1.4f, 1.4f);
                break;
            case EnglishTrade.Fish:
                Cut(gold, t, new(-0.95f, 0), new(-0.4f, -0.38f), new(0.2f, -0.3f), new(0.55f, 0), new(0.2f, 0.3f), new(-0.4f, 0.38f));
                Cut(gold, t * 0.9f, new(0.5f, 0), new(0.95f, -0.4f), new(0.95f, 0.4f));
                break;
            case EnglishTrade.Horseshoe:
                Ring(0, 0.05f, 0.62f, 0.26f, 7, -0.9f, MathF.PI + 0.9f);
                break;
            case EnglishTrade.Cask:
                Cut(gold, t, new(-0.45f, -0.85f), new(0.45f, -0.85f), new(0.65f, 0), new(0.45f, 0.85f), new(-0.45f, 0.85f), new(-0.65f, 0));
                foreach (float k in (ReadOnlySpan<float>)[-0.5f, 0.5f]) Cut(dark, t + 0.005f, new(-0.54f, k - 0.08f), new(0.54f, k - 0.08f), new(0.54f, k + 0.08f), new(-0.54f, k + 0.08f));
                break;
            case EnglishTrade.Pot:
                Cut(gold, t, new(-0.35f, -0.8f), new(0.35f, -0.8f), new(0.65f, -0.2f), new(0.55f, 0.3f), new(-0.55f, 0.3f), new(-0.65f, -0.2f));
                Cut(gold, t * 0.9f, new(-0.3f, 0.28f), new(0.3f, 0.28f), new(0.42f, 0.8f), new(-0.42f, 0.8f));
                break;
            case EnglishTrade.Tub:
                Cut(gold, t, new(-0.62f, -0.85f), new(0.62f, -0.85f), new(0.92f, 0.05f), new(-0.92f, 0.05f));
                Cut(dark, t + 0.006f, new(-0.86f, -0.12f), new(0.86f, -0.12f), new(0.9f, 0.0f), new(-0.9f, 0.0f));
                foreach (float k in (ReadOnlySpan<float>)[-0.45f, 0, 0.45f]) { Rod(k, 0.1f, k + 0.16f, 0.5f, 0.12f); Rod(k + 0.16f, 0.45f, k, 0.9f, 0.12f); }
                break;
            default:
                Cut(gold, t, new(-0.8f, -0.45f), new(0.8f, -0.45f), new(0, 0.95f));
                Cut(gold, t * 0.9f, new(0, -0.95f), new(0.8f, 0.45f), new(-0.8f, 0.45f));
                break;
        }
    }

    // ---- What stands about --------------------------------------------------------------------------

    /// <summary>A cask of few faces, standing; <paramref name="tint"/> is its oak. Turn the frame first for one that lies.</summary>
    private static void EnglishCask(Mason m, float x, float y, float z, float r, float h, uint tint, bool lying = false)
    {
        if (m.Far) return;
        int n = m.Pick(9, 6, 4);
        float a = r * 0.82f;
        if (m.Middle)
        {
            m.Lathe(KitMaterial.Planks, tint, x, z, n, lying ? [new(0.01f, y), new(a, y), new(r, y + h / 2), new(a, y + h), new(0.01f, y + h)] : [new(a, y), new(r, y + h / 2), new(a, y + h), new(0.01f, y + h)]);
            return;
        }
        uint iron = Rgb(0.7f, 0.64f, 0.6f);
        m.Lathe(KitMaterial.Iron, iron, x, z, n, [new(a, y), new(a + 0.02f, y + h * 0.09f)]);
        m.Lathe(KitMaterial.Planks, tint, x, z, n, [new(a + 0.02f, y + h * 0.09f), new(r, y + h * 0.38f), new(r, y + h * 0.62f), new(a + 0.02f, y + h * 0.91f)]);
        m.Lathe(KitMaterial.Iron, iron, x, z, n, [new(a + 0.02f, y + h * 0.91f), new(a, y + h)]);
        m.Lathe(KitMaterial.Planks, Times(tint, 0.78f), x, z, n, [new(a, y + h), new(0.01f, y + h - 0.02f)]);
        if (lying) m.Lathe(KitMaterial.Planks, Times(tint, 0.78f), x, z, n, [new(0.01f, y + 0.02f), new(a, y)]);
    }

    /// <summary>A cask on its side with its head to the street, its lowest point at y.</summary>
    private static void EnglishTun(Mason m, float x, float y, float z, float r, float length, uint tint)
    {
        if (m.Far) return;
        using var _ = m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(x, y + r, z));
        EnglishCask(m, 0, -length / 2, 0, r, length, tint, true);
    }

    /// <summary>A line across a front with washing on it, or the cloths a dyer has hung out.</summary>
    /// <param name="hang">How far down they hang.</param>
    private static void EnglishLine(Mason m, Vector3 a, Vector3 b, float hang, bool dyed, int pieces)
    {
        if (m.Far) return;
        float sag = Vector3.Distance(a, b) * 0.04f;
        CampRope(m, a, b, sag, 0.012f);
        Vector3 along = b - a, way = Vector3.Normalize(along), outside = Vector3.Cross(way, Vector3.UnitY);
        float step = along.Length() / pieces;
        for (int i = 0; i < pieces; i++)
        {
            float t = (i + 0.5f) / pieces, half = step * (float)m.Trim.Range(0.3, 0.44), drop = hang * (float)m.Trim.Range(0.72, 1.0), blow = (float)m.Trim.Range(-0.1, 0.14);
            Vector3 at = a + along * t - Vector3.UnitY * (4 * sag * t * (1 - t) + 0.01f), low = at - Vector3.UnitY * drop + outside * blow;
            uint cloth = dyed ? Choose(m.Trim, [Rgb(0.20f, 0.34f, 0.78f), Rgb(0.86f, 0.20f, 0.16f), Rgb(1.00f, 0.76f, 0.18f), Rgb(0.26f, 0.56f, 0.30f), Rgb(0.56f, 0.24f, 0.52f), Rgb(0.95f, 0.48f, 0.16f)]) : Choose(m.Trim, [Rgb(0.98f, 0.96f, 0.90f), Rgb(0.90f, 0.86f, 0.76f), Rgb(0.98f, 0.96f, 0.90f), Rgb(0.70f, 0.60f, 0.50f), Rgb(0.62f, 0.70f, 0.80f)]);
            m.Both(KitMaterial.Cloth, cloth, low - way * half * 0.94f, low + way * half * 0.94f, at + way * half, at - way * half);
        }
    }

    /// <summary>A round tub with something in it, or an empty one.</summary>
    private static void EnglishTub(Mason m, float x, float z, float r, float h, uint oak, KitMaterial inside, uint fill, float y = 0)
    {
        if (m.Far) return;
        int n = m.Pick(10, 6, 4);
        m.Lathe(KitMaterial.Planks, oak, x, z, n, m.Near ? [new(r * 0.92f, y), new(r, y + h), new(r - 0.05f, y + h), new(r - 0.06f, y + h * 0.8f)] : [new(r * 0.92f, y), new(r, y + h)]);
        m.Lathe(inside, fill, x, z, n, [new(m.Near ? r - 0.05f : r, y + h * (m.Near ? 0.82f : 1)), new(0.01f, y + h * (m.Near ? 0.83f : 1.01f))]);
        if (m.Near) m.Lathe(KitMaterial.Iron, White, x, z, n, [new(r * 0.94f + 0.004f, y + h * 0.3f), new(r * 0.95f + 0.012f, y + h * 0.34f), new(r * 0.95f + 0.012f, y + h * 0.42f), new(r * 0.95f, y + h * 0.46f)]);
    }

    /// <summary>Split logs piled against a wall.</summary>
    private static void EnglishFirewood(Mason m, in Facade f, float x0, float x1, float high, uint bark)
    {
        if (m.Far) return;
        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
        const float r = 0.11f, deep = 0.55f;
        if (m.Middle) { m.Box(KitMaterial.Timber, Times(bark, 0.8f), new(x0, 0, 0), new(x1, high, deep), Sides.Bottom | Sides.Back, Vector3.UnitZ); return; }
        int wide = (int)((x1 - x0) / (2 * r)), tall = (int)(high / (1.75f * r));
        // The logs are only seen from their ends, against the dark of the pile.
        m.Box(KitMaterial.Timber, Times(bark, 0.45f), new(x0 + 0.01f, 0, 0), new(x0 + 2 * r * wide - 0.01f, r * (1.75f * tall - 0.3f), deep), Sides.Bottom | Sides.Back, Vector3.UnitZ);
        for (int j = 0; j < tall; j++)
            for (int i = 0; i < wide - j % 2; i++)
            {
                float x = x0 + r * (2 * i + 1 + j % 2), y = r * (0.95f + 1.75f * j), a = (float)m.Trim.Range(0, 2), proud = deep + (float)m.Trim.Range(0.004, 0.018);
                Span<Vector3> end = stackalloc Vector3[5];
                for (int k = 0; k < 5; k++) end[k] = new(x + r * 0.96f * MathF.Cos(a + MathF.Tau * k / 5), Math.Max(0.004f, y + r * 0.96f * MathF.Sin(a + MathF.Tau * k / 5)), proud);
                m.Poly(KitMaterial.Timber, Times(Sapwood, (float)m.Trim.Range(0.75, 1)), end, Vector3.UnitX);
            }
    }

    /// <summary>Where the plaster has come off and the wall behind it shows.</summary>
    private static void EnglishPatch(Mason m, in Facade f, float x, float y, float size, KitMaterial under, uint tint, float proud = 0.008f)
    {
        if (!m.Near) return;
        Span<Vector3> p = stackalloc Vector3[7];
        for (int i = 0; i < 7; i++)
        {
            float a = MathF.Tau * i / 7, r = size * (float)m.Trim.Range(0.75, 1.1);
            p[i] = f.At(x + r * MathF.Cos(a), y + 0.7f * r * MathF.Sin(a), proud);
        }
        m.Poly(under, tint, p);
    }
}
