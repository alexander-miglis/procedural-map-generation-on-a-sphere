// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What the English build their own way: civic Gothic with flat battlements and square towers.</summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> English() =>
    [
        new(Structure.TownHouse, (s, _, l) => EnglishHouseInTown(s, l), 2700, 600, 60),
        new(Structure.TerracedHouse, (s, _, l) => EnglishTerracedHouse(s, l), 2700, 600, 60),
        new(Structure.NarrowHouse, (s, _, l) => EnglishNarrowHouse(s, l), 2200, 450, 50),
        new(Structure.WideHouse, (s, _, l) => EnglishWideHouse(s, l), 3600, 700, 110),
        new(Structure.MerchantHouse, (s, _, l) => EnglishMerchantHouse(s, l), 4200, 720, 160),
        new(Structure.Cottage, (s, _, l) => EnglishCottage(s, l), 2700, 600, 60),
        new(Structure.Farmhouse, (s, _, l) => EnglishFarmhouse(s, l), 2700, 600, 80),
        new(Structure.Longhouse, (s, _, l) => EnglishLonghouse(s, l), 2700, 600, 80),
        new(Structure.PlasterHouse, (s, _, l) => EnglishPlasterHouse(s, l), 2700, 600, 60),
        new(Structure.Smithy, (s, _, l) => EnglishSmithy(s, l), 3600, 700, 110),
        new(Structure.Barn, (s, _, l) => EnglishBarn(s, l), 2700, 600, 100),
        new(Structure.Inn, (s, _, l) => EnglishInn(s, l), 4200, 900, 160),
        new(Structure.Warehouse, (s, _, l) => EnglishWarehouse(s, l), 4200, 900, 160),
        new(Structure.CornerHouse, (s, _, l) => EnglishCornerHouse(s, l), 3600, 700, 110),
        new(Structure.TowerHouse, (s, _, l) => EnglishTowerHouse(s, l), 3600, 700, 110),
        new(Structure.ArcadeHouse, (s, _, l) => EnglishArcadeHouse(s, l), 3600, 700, 110),
        new(Structure.CourtyardHouse, (s, _, l) => EnglishCourtyardHouse(s, l), 7000, 1500, 260),
        new(Structure.Tenement, (s, _, l) => EnglishTenement(s, l), 3600, 700, 110),
        new(Structure.Bakery, (s, _, l) => EnglishBakery(s, l), 3600, 700, 110),
        new(Structure.Brewery, (s, _, l) => EnglishBrewery(s, l), 4200, 900, 160),
        new(Structure.Bathhouse, (s, _, l) => EnglishBathhouse(s, l), 4200, 900, 160),
        new(Structure.Workshop, (s, _, l) => EnglishWorkshop(s, l), 3600, 700, 110),
        new(Structure.Granary, (s, _, l) => EnglishGranary(s, l), 4200, 900, 160),
        new(Structure.Almshouse, (s, _, l) => EnglishAlmshouse(s, l), 4200, 900, 160),
        new(Structure.Stables, (s, _, l) => EnglishStables(s, l), 4200, 900, 160),
        new(Structure.TownHall, (s, _, l) => EnglishTownHall(s, l), 9000, 2000, 350),
        new(Structure.Palace, (s, _, l) => EnglishPalace(s, l), 14000, 3000, 500),
        new(Structure.Abbey, (s, _, l) => EnglishAbbey(s, l), 14000, 3000, 500),
        new(Structure.College, (s, _, l) => EnglishCollege(s, l), 14000, 3000, 500),
        new(Structure.BellTower, (s, _, l) => EnglishBellTower(s, l), 5000, 1100, 200),
        new(Structure.Lighthouse, (s, _, l) => EnglishLighthouse(s, l), 4000, 1000, 200),
    ];

    /// <summary>Stone, lead and paint of one of the big houses.</summary>
    private sealed record EnglishMasonry(KitMaterial Wall, uint Tint, uint Dressed, uint Lead, uint Oak, uint Paint, uint Second, KitMaterial Cover, uint CoverTint);

    private static EnglishMasonry EnglishMasonryOf(Rng rng, bool brick)
    {
        // Cotswold gold, grey from the west, or the pale stone of Lincoln; or brick, with stone where it is carved.
        uint stone = Times(Choose(rng, [Rgb(1.00f, 0.93f, 0.78f), Rgb(0.93f, 0.92f, 0.90f), Rgb(1.00f, 0.97f, 0.90f), Rgb(0.96f, 0.88f, 0.74f)]), Draw(rng, 0.94f, 1));
        uint dressed = Times(Mix(brick ? Rgb(0.98f, 0.93f, 0.80f) : stone, White, 0.55f), 0.98f);
        bool slate = Chance(rng, 0.6f);
        return new(brick ? KitMaterial.Brick : KitMaterial.Ashlar, brick ? Times(Rgb(1.00f, 0.80f, 0.72f), Draw(rng, 0.92f, 1)) : stone, dressed, Rgb(0.74f, 0.80f, 0.86f), Oak(rng),
                   Choose(rng, [Rgb(0.66f, 0.13f, 0.12f), Rgb(0.18f, 0.27f, 0.58f), Rgb(0.60f, 0.12f, 0.14f)]), Rgb(0.93f, 0.74f, 0.28f),
                   slate ? KitMaterial.Slate : KitMaterial.RoofTile, slate ? Rgb(0.86f, 0.86f, 0.88f) : Times(Tiles(rng), 0.95f));
    }

    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>A window full of tracery, as wide and high as the wall allows.</summary>
    private static Opening EnglishLight(float x, float y, float w, float h, uint dressed) => new(x, y, w, h, Head.Pointed)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = w > 1.6f ? 0.24f : 0.15f, Depth = w > 1.6f ? 0.5f : 0.26f,
        Uprights = w > 3.4f ? 5 : w > 1.6f ? 3 : w > 0.9f ? 1 : 0, Levels = h > 4.5f ? 3 : h > 2.2f ? 2 : 1, Landmark = w > 1.6f
    };

    /// <summary>A plain window with a flat head and a mullion, for rooms where people live.</summary>
    private static Opening EnglishCasement(float x, float y, float w, float h, uint dressed) => new(x, y, w, h)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.13f, Depth = 0.2f, Uprights = w > 1.5f ? 2 : 1, Levels = 1
    };

    /// <summary>
    /// The head of a great window: the lights below end in small arches, and a ring stands on them.
    /// </summary>
    private static void EnglishTracery(Mason m, in Facade f, Opening o, uint dressed)
    {
        if (!m.Near || o.W < 1.6f) return;
        // It lies in the plane of the mullions, a hand in front of the glass.
        var g = new Facade(f.At(0, 0, -o.Depth), f.Right);
        float half = o.W / 4, spring = o.Spring, r = o.W * 0.15f;
        for (int s = -1; s <= 1; s += 2)
        {
            float cx = o.X + s * half;
            for (int k = 0; k < 3; k++)
            {
                // An arch over each half of the window, from its jamb to the middle.
                float a = MathF.PI * k / 3, b = MathF.PI * (k + 1) / 3;
                m.Bar(g, dressed, cx + half * MathF.Cos(a), spring + half * 1.35f * MathF.Sin(a), cx + half * MathF.Cos(b), spring + half * 1.35f * MathF.Sin(b), 0.09f, 0.20f + 0.004f * (k % 2) + (s > 0 ? 0.008f : 0), false, KitMaterial.Ashlar, true);
            }
        }
        float cy = spring + o.W * 0.42f;
        for (int k = 0; k < 6; k++)
        {
            float a = MathF.Tau * k / 6, b = MathF.Tau * (k + 1) / 6;
            m.Bar(g, dressed, o.X + r * MathF.Cos(a), cy + r * MathF.Sin(a), o.X + r * MathF.Cos(b), cy + r * MathF.Sin(b), 0.09f, 0.216f + 0.004f * (k % 2), false, KitMaterial.Ashlar, true);
        }
    }

    /// <summary>
    /// A battlement of which the merlons have saddleback copings, cut from one stone each, so that a long roof can have it.
    /// </summary>
    /// <param name="ends">Whether its ends can be seen.</param>
    /// <param name="plain">Whether it lies on a side that nobody looks at from across the square: the middle model gets a plain parapet there.</param>
    private static void EnglishBattlement(Mason m, in Facade f, float x0, float x1, float y, float thick, KitMaterial wall, uint tint, uint cap, float breast, float merlon, bool ends, bool plain = false)
    {
        Facade g = f;
        void Body(float a, float b, float low, float high, bool sides, bool top)
        {
            m.Quad(wall, tint, g.At(a, low), g.At(b, low), g.At(b, high), g.At(a, high));
            m.Quad(wall, Times(tint, 0.92f), g.At(b, low, -thick), g.At(a, low, -thick), g.At(a, high, -thick), g.At(b, high, -thick));
            if (top) m.Quad(KitMaterial.Ashlar, cap, g.At(a, high), g.At(b, high), g.At(b, high, -thick), g.At(a, high, -thick));
            if (!sides) return;
            m.Quad(wall, tint, g.At(b, low), g.At(b, low, -thick), g.At(b, high, -thick), g.At(b, high));
            m.Quad(wall, tint, g.At(a, low, -thick), g.At(a, low), g.At(a, high), g.At(a, high, -thick));
        }
        if (m.Far || m.Middle && plain)
        {
            Body(x0, x1, y, y + breast + merlon * 0.6f, ends || m.Middle, true);
            return;
        }
        Body(x0, x1, y, y + breast, ends, true);
        float length = x1 - x0;
        int count = Math.Max(1, (int)MathF.Round(length / m.Pick(20, 32, 1) * 10));
        float pitch = length / count, half = pitch * 0.30f, foot = y + breast, head = foot + merlon;
        for (int i = 0; i <= count; i++)
        {
            float a = Math.Max(x0, x0 + i * pitch - half), b = Math.Min(x1, x0 + i * pitch + half), point = head + thick * 0.55f;
            Body(a, b, foot, head, true, m.Middle);
            if (!m.Near) continue;
            m.Quad(KitMaterial.Ashlar, cap, f.At(a, head), f.At(b, head), f.At(b, point, -thick / 2), f.At(a, point, -thick / 2));
            m.Quad(KitMaterial.Ashlar, cap, f.At(b, head, -thick), f.At(a, head, -thick), f.At(a, point, -thick / 2), f.At(b, point, -thick / 2));
            m.Poly(KitMaterial.Ashlar, cap, [f.At(b, head), f.At(b, head, -thick), f.At(b, point, -thick / 2)]);
            m.Poly(KitMaterial.Ashlar, cap, [f.At(a, head, -thick), f.At(a, head), f.At(a, point, -thick / 2)]);
        }
    }

    /// <summary>A battlement round a rectangle, and the walk behind it.</summary>
    private static void EnglishCrown(Mason m, float x0, float x1, float z0, float z1, float y, KitMaterial wall, uint tint, in EnglishMasonry t, bool floor, float breast = 0.55f, float merlon = 0.60f, int skip = -1)
    {
        const float thick = 0.4f;
        for (int s = 0; s < 4; s++)
        {
            if (s == skip) continue;
            Facade f = Facade.Around(s, x0, x1, z0, z1, y);
            // At the corners the front and the back run through and the sides stop behind them.
            float w = s % 2 == 0 ? (x1 - x0) / 2 : (z1 - z0) / 2 - thick;
            EnglishBattlement(m, f, -w, w, 0, thick, wall, tint, t.Dressed, breast, merlon, s % 2 == 0);
            if (m.Near) m.Slab(Facade.Around(s, x0, x1, z0, z1, y), KitMaterial.Ashlar, t.Dressed, s % 2 == 0 ? -w - 0.12f : -w - thick, s % 2 == 0 ? w + 0.12f : w + thick, -0.14f, 0.10f, 0.12f);
        }
        if (floor) m.Quad(KitMaterial.Slate, t.Lead, new(x0 + 0.02f, y + 0.12f, z1 - 0.02f), new(x1 - 0.02f, y + 0.12f, z1 - 0.02f), new(x1 - 0.02f, y + 0.12f, z0 + 0.02f), new(x0 + 0.02f, y + 0.12f, z0 + 0.02f));
    }

    /// <summary>A gilded ball with a vane, on the point of anything.</summary>
    private static void EnglishVane(Mason m, float x, float y, float z, float height)
    {
        if (!m.Near) return;
        uint gold = MonumentGilt.Tint;
        m.Lathe(KitMaterial.Plaster, gold, x, z, 4, [new(0.03f, y), new(height * 0.11f, y + height * 0.13f), new(0.03f, y + height * 0.27f), new(0.02f, y + height)]);
        m.Block(KitMaterial.Plaster, gold, x + height * 0.17f, y + height * 0.62f, z, height * 0.34f, height * 0.24f, 0.03f, Sides.None);
    }

    /// <summary>A pinnacle that a building can afford two dozen of.</summary>
    /// <param name="hung">Whether it stands on a bracket, so that its foot shows from below.</param>
    private static void EnglishPinnacle(Mason m, uint tint, float x, float y, float z, float width, float height, bool hung = false)
    {
        float r = width * 0.7071f, neck = y + height * 0.36f;
        ReadOnlySpan<Vector2> near = [new(0.02f, y - 0.02f), new(r, y), new(r, neck), new(r * 1.32f, neck + height * 0.05f), new(0.02f, y + height)];
        ReadOnlySpan<Vector2> middle = [new(r, y), new(r, neck), new(0.02f, y + height)];
        if (m.Far) m.Taper(KitMaterial.Ashlar, tint, x, y, z, width, width, 0, 0, height, false);
        else m.Lathe(KitMaterial.Ashlar, tint, x, z, 4, m.Near ? hung ? near : near[1..] : middle, false, 0.5f);
    }

    /// <summary>A pointed arch drawn on a wall: a dark field and a flat rib round it.</summary>
    private static void EnglishBlank(Mason m, in Facade f, float x, float y, float w, float h, KitMaterial field, uint shade, uint rib, float wide)
    {
        Vector2[] edge = new Opening(x, y, w, h, Head.Pointed).Outline(m.Near && w > 0.5f && w < 0.95f ? 3 : 2);
        var pane = new Vector3[edge.Length];
        for (int k = 0; k < edge.Length; k++) pane[k] = f.At(edge[k], 0.012f);
        m.Poly(field, shade, pane);
        for (int k = 1; k < edge.Length && m.Near; k++)
        {
            Vector2 p = edge[k], q = edge[(k + 1) % edge.Length];
            m.Bar(f, rib, p.X, p.Y, q.X, q.Y, wide, 0.09f + 0.004f * (k % 2), false, KitMaterial.Ashlar, true);
        }
    }

    /// <summary>The top of a turret with a battlement: a breastwork all round and a merlon on every other side.</summary>
    private static void EnglishTurretCrown(Mason m, float x, float z, float r, float y, KitMaterial wall, uint tint)
    {
        const float breast = 0.38f, merlon = 0.52f, thick = 0.27f;
        MonumentPrism(m, wall, tint, 8, m.Near ? [new(r, y), new(r, y + breast), new(r - thick, y + breast), new(r - thick, y + 0.02f)] : [new(r, y), new(r, y + breast), new(0.02f, y + breast)], x, z);
        float side = 2 * (r - thick) * MathF.Tan(MathF.PI / 8);
        for (int i = 0; i < 4; i++)
            using (m.At(x, 0, z, i * QuarterTurn)) m.Block(wall, tint, 0, y + breast - 0.02f, r - thick / 2 - 0.004f, side, merlon, thick);
    }

    /// <summary>
    /// A slender eight-sided turret from the ground up.
    /// </summary>
    /// <param name="r">From its middle to a side.</param>
    /// <param name="cap">0 a battlement, 1 a lead cap curved like an onion's half, 2 a stone spire.</param>
    private static void EnglishTurret(Mason m, float x, float z, float r, float top, KitMaterial wall, uint tint, in EnglishMasonry t, int cap, ReadOnlySpan<float> strings, float foot = 0)
    {
        if (m.Far)
        {
            // Four sides do from there.
            float peak = top + (cap == 0 ? 0.65f : cap == 1 ? r * 2.5f : r * 4.2f);
            m.Block(wall, tint, x, foot, z, 1.9f * r, (cap == 0 ? peak : top) - foot, 1.9f * r, cap == 0 ? Sides.Bottom : Sides.Bottom | Sides.Top);
            if (cap == 1) m.Taper(KitMaterial.Slate, t.Lead, x, top, z, 1.9f * r, 1.9f * r, 0, 0, r * 2.2f, false);
            if (cap == 2) m.Taper(KitMaterial.Ashlar, t.Dressed, x, top, z, 1.9f * r, 1.9f * r, 0, 0, peak - top, false);
            return;
        }
        if (m.Middle)
        {
            float peak = top + (cap == 1 ? r * 2.5f : r * 4.2f);
            MonumentPrism(m, wall, tint, 8, [new(r, foot), new(r, top), new(cap == 0 ? 0.02f : r * 0.9f, top)], x, z);
            if (cap == 0) EnglishTurretCrown(m, x, z, r + 0.02f, top, wall, tint);
            else if (cap == 1) MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(r * 0.92f, top), new(r * 0.80f, top + r * 1.05f), new(0.05f, peak)], x, z);
            else MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(r * 0.9f, top), new(0.05f, peak)], x, z);
            return;
        }
        {
            if (foot < 0.1f) MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(r + 0.16f, foot), new(r + 0.14f, foot + 0.7f), new(r, foot + 0.9f)], x, z);
            MonumentPrism(m, wall, tint, 8, [new(r, foot + (foot < 0.1f ? 0.88f : 0)), new(r, top - 0.2f)], x, z);
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(r - 0.01f, top - 0.3f), new(r + 0.13f, top - 0.12f), new(r + 0.13f, top + 0.04f), new(cap == 0 ? 0.02f : r * 0.5f, top + 0.05f)], x, z);
            foreach (float y in strings) MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(r - 0.01f, y - 0.08f), new(r + 0.09f, y + 0.03f), new(r - 0.01f, y + 0.17f)], x, z);
        }
        if (cap == 0)
        {
            EnglishTurretCrown(m, x, z, r + 0.08f, top + 0.03f, wall, tint);
            return;
        }
        if (cap == 1)
        {
            float h = r * 2.5f;
            MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(r * 0.80f, top + 0.03f), new(r * 0.92f, top + h * 0.20f), new(r * 0.80f, top + h * 0.42f), new(r * 0.42f, top + h * 0.64f), new(r * 0.18f, top + h * 0.80f), new(0.05f, top + h)], x, z);
            EnglishVane(m, x, top + h - 0.08f, z, Math.Max(1.0f, r * 1.1f));
            return;
        }
        MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(r * 0.88f, top + 0.03f), new(0.05f, top + r * 4.2f)], x, z);
        if (r > 0.6f) EnglishVane(m, x, top + r * 4.2f - 0.1f, z, Math.Max(0.8f, r * 0.9f));
    }

    /// <summary>A little open turret of lead and oak on a ridge, that once let out the smoke of the hearth.</summary>
    private static void EnglishFleche(Mason m, float x, float y, float z, float r, float height, in EnglishMasonry t)
    {
        // Its foot goes down into the roof as far as the steepest one falls away under it.
        float body = height * 0.36f, sunk = 0.8f + 1.3f * r;
        if (m.Far)
        {
            m.Block(KitMaterial.Slate, t.Lead, x, y - sunk, z, 1.9f * r, body + sunk, 1.9f * r, Sides.Bottom | Sides.Top);
            m.Taper(KitMaterial.Slate, t.Lead, x, y + body, z, 1.9f * r, 1.9f * r, 0, 0, height - body, false);
            return;
        }
        MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, m.Middle ? [new(r, y - sunk), new(r, y + body), new(r * 1.2f, y + body + 0.1f), new(0.04f, y + height)]
            : [new(r * 1.30f, y - sunk), new(r, y + 0.35f), new(r, y + body), new(r * 1.25f, y + body + 0.14f), new(r * 0.60f, y + body + height * 0.18f), new(0.04f, y + height)], x, z);
        EnglishVane(m, x, y + height - 0.1f, z, height * 0.2f);
        using var _ = m.At(x, 0, z);
        for (int i = 0; i < 8; i++)
        {
            Facade f = MonumentSide(i, 8, r, y);
            float w = r * 0.56f;
            m.Quad(KitMaterial.Planks, Rgb(0.26f, 0.23f, 0.20f), f.At(-w / 2, 0.55f, 0.012f), f.At(w / 2, 0.55f, 0.012f), f.At(w / 2, body - 0.2f, 0.012f), f.At(-w / 2, body - 0.2f, 0.012f));
        }
    }

    /// <summary>A bay window that hangs on a wall, with three of its eight sides glazed.</summary>
    private static void EnglishOriel(Mason m, in Facade f, float x, float y, float r, float height, in EnglishMasonry t, uint paint)
    {
        m.Anchor("window", f.At(x, y + height * 0.55f, r + 0.05f), f.Out);
        if (m.Far)
        {
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, x - r * 0.8f, x + r * 0.8f, y, y + height, r * 0.8f);
            m.Quad(KitMaterial.Glass, White, f.At(x - r * 0.6f, y + height * 0.25f, r * 0.82f), f.At(x + r * 0.6f, y + height * 0.25f, r * 0.82f), f.At(x + r * 0.6f, y + height * 0.85f, r * 0.82f), f.At(x - r * 0.6f, y + height * 0.85f, r * 0.82f));
            return;
        }
        using var _ = m.Within(MonumentFrameOf(f, x, y));
        MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Near
            ? [new(0.05f, -r * 1.3f), new(r * 0.55f, -r * 0.75f), new(r + 0.08f, 0), new(r, 0.20f), new(r, height - 0.25f), new(r + 0.10f, height - 0.05f), new(r * 0.9f, height + 0.08f)]
            : [new(0.05f, -r * 1.3f), new(r, 0), new(r, height), new(r * 0.9f, height + 0.02f)]);
        MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(r * 0.94f, height + 0.05f), new(r * 0.55f, height + r * 0.55f), new(0.05f, height + r * 0.95f)]);
        float side = 2 * r * MathF.Tan(MathF.PI / 8), low = height * 0.36f, high = height - 0.42f;
        for (int i = -1; i <= 1; i++)
        {
            Facade g = MonumentSide(i, 8, r);
            float w = side * 0.40f;
            m.Quad(KitMaterial.Glass, White, g.At(-w, low, 0.010f), g.At(w, low, 0.010f), g.At(w, high, 0.010f), g.At(-w, high, 0.010f));
            if (!m.Near) continue;
            m.Slab(g, KitMaterial.Ashlar, t.Dressed, -0.035f, 0.035f, low, high, 0.05f);
            m.Slab(g, KitMaterial.Ashlar, t.Dressed, -w, w, (low + high) / 2 - 0.035f, (low + high) / 2 + 0.035f, 0.045f);
            if (i == 0) MonumentShield(m, g, 0, 0.32f, side * 0.34f, side * 0.42f, 0.05f, i == 0 ? paint : t.Second, i == 0 ? t.Second : paint, (i + 4) % 3);
        }
    }

    /// <summary>A coping of cut stone up both slopes of a gable, with a finial on the point.</summary>
    /// <param name="f">The face of the gable.</param>
    private static void EnglishCoping(Mason m, in Facade f, float width, float height, float rise, in EnglishMasonry t, bool cross)
    {
        if (m.Far) return;
        Vector3 top = f.At(0, height + rise + 0.10f, -0.16f), up = Vector3.UnitY;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Ashlar, t.Dressed, f.At(s * (width / 2 + 0.05f), height - 0.02f, -0.16f), top, 0.46f - 0.004f * s, 0.30f - 0.004f * s, true, up);
        using var _ = m.Within(MonumentFrameOf(f, 0, height + rise, -0.16f));
        if (cross) MonumentCross(m, KitMaterial.Ashlar, t.Dressed, 1.5f, 0.2f, 0);
        else EnglishPinnacle(m, t.Dressed, 0, 0, 0, 0.42f, 2.2f);
    }

    /// <summary>
    /// A square Gothic tower about the local origin: buttresses in pairs at the corners, courses of cut stone between
    /// the stages, a pair of tall louvred openings for the bells, and a crown.
    /// </summary>
    /// <param name="holes">What each side has below the bells.</param>
    /// <param name="crown">0 a battlement with four great pinnacles, 1 a spire behind them, 2 an eight-sided lantern.</param>
    /// <param name="foot">Where the tower comes out of the roofs; 0 for one that stands on the ground.</param>
    /// <param name="bells">Whether bells hang in the top storey; otherwise it is a chamber with a window on every side.</param>
    /// <returns>The height of its battlement.</returns>
    private static float EnglishTower(Mason m, float half, float high, float reach, ReadOnlySpan<float> courses, Func<int, List<Opening>> holes, int crown, in EnglishMasonry t, KitMaterial wall, uint tint, float rise, float foot = 0, bool bells = true)
    {
        float bell = Math.Min(half * 1.25f, 5.4f), sill = high - bell - 1.0f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half, foot);
            List<Opening> all = holes(s);
            if (bells) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) all.Add(Louvre(k * half * 0.36f, sill - foot, half * 0.42f, bell, t.Dressed) with { Landmark = true });
            else all.Add(EnglishLight(0, sill - foot + 0.3f, half * 0.62f, bell * 0.78f, t.Dressed) with { Uprights = 1, Landmark = true });
            // The bells have a stage of their own, so that their openings do not cut up the wall below; a course hides the seam.
            float seam = sill - 0.45f - foot;
            if (seam > 1)
            {
                m.Wall(f, 2 * half, seam, all.FindAll(o => o.Y < seam), wall, tint, false);
                m.Wall(new Facade(f.At(0, seam), f.Right), 2 * half, high - foot - seam, all.FindAll(o => o.Y > seam).ConvertAll(o => o with { Y = o.Y - seam }), wall, tint);
            }
            else m.Wall(f, 2 * half, high - foot, all, wall, tint);
            foreach (Opening o in all) if (o.Fill == Fill.Glass) EnglishTracery(m, f, o, t.Dressed);
            if (reach > 0)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, f, k * (half - 0.46f), (high - foot) * 0.90f, 0.88f, reach, wall, tint, t.Dressed);
            foreach (float y in courses)
                if (m.Near || m.Middle && y > sill - 0.6f) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -half - (s % 2 == 0 ? 0.12f : 0), half + (s % 2 == 0 ? 0.12f : 0), y - foot - 0.12f, y - foot + 0.12f, 0.12f);
            // Nobody looks at the back that closely, and a tower that comes out of a roof is too far off for the middle model to show them.
            if (m.Far || m.Middle && foot > 0 || !bells || s == 2 && reach < 0.7f) continue;
            // Blank arches fill the wall under the bells, as in every tower of the west country.
            float low = sill - half * 0.95f;
            if (low - foot > 0.5f && all.TrueForAll(o => o.Top < low - foot || o.Y > sill - foot - 0.4f))
            {
                // Four of them, as wide as the buttresses leave room for.
                float pitch = reach > 0 ? Math.Min(half * 0.40f, (half - 0.98f) / 1.84f) : half * 0.40f;
                for (int i = 0; i < 4; i++) EnglishBlank(m, f, pitch * (i - 1.5f), low - foot + 0.25f, pitch * 0.675f, half * 0.95f - 0.75f, KitMaterial.Ashlar, Times(t.Dressed, 0.55f), t.Dressed, 0.09f);
            }
        }
        EnglishCrown(m, -half, half, -half, half, high, KitMaterial.Ashlar, t.Dressed, t, true, 0.55f, 0.65f);
        float width = half * 0.30f, tall = half * (crown == 0 ? 1.55f : 1.15f);
        foreach (int cx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int cz in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = cx * (half - width * 0.36f), z = cz * (half - width * 0.36f);
                EnglishPinnacle(m, t.Dressed, x, high - 0.30f, z, width, tall + 0.3f);
                if (crown == 0 || foot < 0.1f) EnglishVane(m, x, high + tall - 0.08f, z, 1.1f);
            }
        if (crown == 1)
        {
            float a = half * 0.80f, tip = high + rise;
            MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, m.Far ? [new(a, high), new(0.04f, tip)] : [new(a, high + 0.1f), new(a * 0.88f, high + rise * 0.09f), new(0.06f, tip)]);
            for (int i = 0; i < 4 && !m.Far; i++)
            {
                // Little gabled windows at the foot of the spire.
                using var _ = m.At(0, high + rise * 0.10f, 0, i * QuarterTurn);
                float w = half * 0.20f, z1 = a * 0.92f;
                MonumentCut(m, KitMaterial.Ashlar, t.Dressed, [new(-w, 0), new(w, 0), new(w, w * 2.6f), new(0, w * 4.4f), new(-w, w * 2.6f)], z1 - half * 0.42f, z1);
                m.Quad(KitMaterial.Planks, Rgb(0.30f, 0.27f, 0.24f), new(-w * 0.55f, 0.15f, z1 + 0.01f), new(w * 0.55f, 0.15f, z1 + 0.01f), new(w * 0.55f, w * 2.5f, z1 + 0.01f), new(-w * 0.55f, w * 2.5f, z1 + 0.01f));
            }
            if (!m.Far) using (m.At(0, tip - 0.2f, 0)) MonumentCross(m, KitMaterial.Plaster, MonumentGilt.Tint, 2.0f, 0.14f, 3);
        }
        else if (crown == 2)
        {
            // A crown over a crown, as at Boston, where the ships steer by it.
            float a = half * 0.62f, up = high + half * 1.65f, tip = up + half * 1.5f;
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Far ? [new(a, high), new(a, up), new(0.05f, up)] : [new(a, high + 0.1f), new(a, up - 0.3f), new(a + 0.16f, up - 0.1f), new(a + 0.16f, up + 0.35f), new(a * 0.6f, up + 0.36f)]);
            for (int i = 0; i < 8; i++)
            {
                Facade f = MonumentSide(i, 8, a, high);
                float w = a * 0.40f, y0 = half * 0.30f, h = half * 1.10f;
                if (m.Far) { if (i % 2 == 0) m.Quad(KitMaterial.Iron, Rgb(0.24f, 0.22f, 0.21f), f.At(-w / 2, y0, 0.03f), f.At(w / 2, y0, 0.03f), f.At(w / 2, y0 + h, 0.03f), f.At(-w / 2, y0 + h, 0.03f)); continue; }
                EnglishBlank(m, f, 0, y0, w, h, KitMaterial.Iron, Rgb(0.24f, 0.22f, 0.21f), t.Dressed, 0.12f);
            }
            for (int i = 0; i < 8 && !m.Far; i += 2)
            {
                float turn = MathF.Tau * (i + 0.5f) / 8, reach8 = (a + 0.05f) / MathF.Cos(MathF.PI / 8);
                using var _ = m.At(MathF.Sin(turn) * reach8, 0, MathF.Cos(turn) * reach8, turn);
                EnglishPinnacle(m, t.Dressed, 0, up - 0.6f, 0, 0.34f, half * 0.95f, true);
            }
            MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(a - (m.Far ? 0 : 0.08f), up + (m.Far ? 0 : 0.34f)), new(a * 0.42f, up + half * 0.55f), new(0.05f, tip)]);
            EnglishVane(m, 0, tip - 0.1f, 0, 1.9f);
        }
        return high;
    }

    // ---- Bell tower -------------------------------------------------------------------------------

    /// <summary>
    /// A belfry on its own at the edge of the market place, its door to the square, like those of Evesham and Chichester.
    /// </summary>
    private static KitMesh EnglishBellTower(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1201);
        var m = new Mason("bell tower", seed, lod);
        EnglishMasonry t = EnglishMasonryOf(rng, seed % 5 == 3);
        int crown = seed % 3;
        float half = Draw(rng, 3.45f, 3.8f), high = Draw(rng, 21, 25) - (crown == 0 ? 0 : 2), reach = 0.85f, base1 = Draw(rng, 5.6f, 6.4f), base2 = base1 + Draw(rng, 4.6f, 5.6f), sill = high - half * 1.25f - 1.0f;
        var door = new Opening(0, 0, 1.9f, 3.5f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.42f, Depth = 0.6f, Tint = t.Paint, Landmark = true };
        // What is left between the courses and the blank arches under the bells: the ringers' chamber, if it is high enough for one.
        float chamber = sill - half * 0.95f - base2;
        List<Opening> Holes(int s)
        {
            List<Opening> all = s == 0
                ? [door, EnglishLight(0, base1 + 0.8f, 2.1f, base2 - base1 - 1.2f, t.Dressed)]
                : s == 2 ? [Loop(0, 2.4f), EnglishLight(0, base1 + 0.9f, 0.8f, 2.3f, t.Dressed)] : [EnglishLight(0, 2.0f, 1.0f, 2.6f, t.Dressed), EnglishLight(0, base1 + 0.9f, 1.0f, 2.8f, t.Dressed)];
            if (chamber > 2.2f)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) all.Add(EnglishLight(k * half * 0.30f, base2 + 0.5f, 0.95f, Math.Min(chamber - 0.75f, 3.4f), t.Dressed));
            return all;
        }
        EnglishTower(m, half, high, reach, [base1, base2, sill - 0.45f], Holes, crown, t, t.Wall, t.Tint, half * Draw(rng, 3.3f, 4.0f));
        // Foot, and the steps to the door.
        if (!m.Far)
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    float a = s == 0 ? 1.45f : 0;
                    m.Slab(f, KitMaterial.Ashlar, t.Dressed, k > 0 ? a : -half + 0.85f, k > 0 ? half - 0.85f : -a, 0, 0.75f, 0.13f);
                }
                if (s == 0 && m.Near)
                {
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1]) MonumentShield(m, f, k * 1.55f, 3.9f, 0.62f, 0.80f, 0.09f, k > 0 ? t.Paint : t.Second, k > 0 ? t.Second : t.Paint, seed % 3);
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                    {
                        // A saint on either side of the window, each under a canopy of its own.
                        float x = k * 1.95f, y = base1 + 0.55f;
                        m.Taper(KitMaterial.Ashlar, t.Dressed, x, y, half + 0.22f, 0.28f, 0.14f, 0.70f, 0.62f, 0.45f, true, true);
                        Sculpt(m, MonumentPerson(k > 0 ? Likeness.Saint : seed % 2 == 0 ? Likeness.King : Likeness.Queen, Culture.English, seed + k, 1), MonumentLimestone, new(x, y + 0.43f, half + 0.27f), 0, 1.08f);
                        EnglishPinnacle(m, t.Dressed, x, y + 2.75f, half + 0.24f, 0.60f, 1.7f, true);
                    }
                    // Whoever gave the money looks down on the door.
                    MonumentCut(m, KitMaterial.Ashlar, t.Dressed, [new(-1.75f, 3.45f), new(-1.55f, 3.25f), new(0, 5.25f), new(0, 5.55f)], half, half + 0.16f);
                    MonumentCut(m, KitMaterial.Ashlar, t.Dressed, [new(1.55f, 3.25f), new(1.75f, 3.45f), new(0, 5.55f), new(0, 5.25f)], half, half + 0.155f);
                }
            }
        Step(m, 0, half, 2.6f, t.Dressed);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(k * 1.75f, 2.5f, half + 0.35f), Vector3.UnitZ);
        if (m.Near) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Iron, White, new(k * 1.75f, 2.0f, half - 0.02f), new(k * 1.75f, 2.45f, half + 0.35f), 0.06f, 0.06f);
        if (crown == 0) Flagpole(m, 0, high + 0.1f, 0, 5.5f, t.Oak);
        m.Mesh.Footprint = new(half + reach, half + reach);
        return m.Mesh;
    }

    // ---- Town hall --------------------------------------------------------------------------------

    /// <summary>
    /// The hall of a city that is proud of its charter: tall traceried windows along the great room upstairs, a battlement
    /// with a pinnacle over every buttress, turrets at the corners, and a tower that outdoes the churches.
    /// </summary>
    private static KitMesh EnglishTownHall(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1103);
        var m = new Mason("english town hall", seed, lod);
        EnglishMasonry t = EnglishMasonryOf(rng, seed % 5 == 4);
        // The tower stands in the middle, or at one end with a porch beside it.
        int place = (seed % 3) switch { 0 => 0, 1 => -1, _ => 1 }, crown = (seed / 3 + seed + 2) % 3;
        const float hx = 12.7f, z0 = -8.9f, z1 = 4.4f, deep = z1 - z0, half = 3.3f, reach = 0.62f;
        float ground = Draw(rng, 4.7f, 5.1f), eaves = ground + Draw(rng, 7.6f, 8.4f), rise = deep / 2 * 1.0f, high = eaves + Draw(rng, 13.5f, 17), tx = place * (hx - half + 0.55f), tz = z1 + 1.0f;
        KitMaterial wall = t.Wall;
        uint tint = t.Tint, dressed = t.Dressed;

        // Where the bays of the front stand, left and right of the tower.
        var bays = new List<float>();
        float bay = place == 0 ? (hx - half - 1.2f) / 3 : (2 * hx - 2 * half - 1.4f) / 6;
        if (place == 0) for (int i = 0; i < 3; i++) { bays.Add(half + 0.05f + bay * (i + 0.5f)); bays.Add(-half - 0.05f - bay * (i + 0.5f)); }
        else for (int i = 0; i < 6; i++) bays.Add(-place * (hx - 1.25f - bay * (i + 0.5f)));
        float porch = place == 0 ? 99 : -place * (hx - 1.25f - bay * 3);

        var big = EnglishLight(0, ground + 1.35f, 2.05f, eaves - ground - 2.3f, dressed);
        var low = new Opening(0, 1.0f, 1.55f, ground - 1.9f, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.18f, Depth = 0.35f, Uprights = 1, Levels = 1 };
        Facade front = Facade.Around(0, -hx, hx, z0, z1);
        var holes = new List<Opening>();
        foreach (float x in bays)
        {
            if (MathF.Abs(x - porch) > 2.3f) holes.Add(low with { X = x });
            holes.Add(big with { X = x });
        }
        // In two storeys, so that the windows of one do not cut up the other; the string course covers the seam.
        m.Wall(front, 2 * hx, ground, holes.FindAll(o => o.Y < ground), wall, tint, false);
        m.Wall(new Facade(front.At(0, ground), front.Right), 2 * hx, eaves - ground, holes.FindAll(o => o.Y > ground).ConvertAll(o => o with { Y = o.Y - ground }), wall, tint);
        foreach (Opening o in holes) if (o.Y > ground) EnglishTracery(m, front, o, dressed);

        Facade back = Facade.Around(2, -hx, hx, z0, z1);
        var rear = Row(5, 2 * hx - 2, big with { W = 1.6f, Uprights = 1, Levels = 2, Frame = 0.2f, Landmark = false });
        rear.AddRange(Row(5, 2 * hx - 2, EnglishCasement(0, 1.2f, 1.6f, 1.5f, dressed)).Where((_, i) => i != 2));
        rear.Add(new Opening(0, 0, 1.4f, 2.5f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.25f, Depth = 0.4f, Tint = t.Oak });
        m.Wall(back, 2 * hx, eaves, rear, wall, tint);
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            // The great window of the hall fills the gable.
            Facade f = Facade.Around(s, -hx, hx, z0, z1);
            var great = EnglishLight(0, ground + 1.5f, 4.4f, eaves - ground + 1.4f, dressed);
            m.Gable(f, deep, eaves, rise, [great, low with { X = -3.2f }, low with { X = 3.2f }], wall, tint);
            EnglishTracery(m, f, great, dressed);
            EnglishCoping(m, f, deep, eaves, rise, t, false);
        }
        using (m.At(0, 0, (z0 + z1) / 2, QuarterTurn))
            m.Roof(new RoofPlan(m.Far ? deep : deep - 0.8f, m.Far ? -hx : -hx + 0.3f, m.Far ? hx : hx - 0.3f, eaves, rise) { Material = t.Cover, Tint = t.CoverTint, EdgeTint = t.Oak, Eave = 0, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = wall, GableTint = tint });

        // Buttresses between the windows, each with its pinnacle; the battlement runs between them.
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -hx, hx, z0, z1);
            EnglishBattlement(m, f, -hx + 0.8f, hx - 0.8f, eaves, 0.4f, KitMaterial.Ashlar, dressed, dressed, 0.55f, 0.6f, m.Far);
            if (!m.Far)
            {
                m.Slab(f, KitMaterial.Ashlar, dressed, -hx, hx, eaves - 0.16f, eaves + 0.08f, 0.14f);
                m.Slab(f, KitMaterial.Ashlar, dressed, -hx, hx, ground - 0.02f, ground + 0.20f, 0.12f);
                if (m.Near && s == 0) m.Slab(f, KitMaterial.Ashlar, dressed, -hx, hx, ground + 0.92f, ground + 1.06f, 0.10f);
            }
            float step = s == 0 ? bay : (2 * hx - 2) / 5;
            int count = s == 0 ? 7 : 6;
            for (int i = 0; i < count && !m.Far; i++)
            {
                float x = s == 0 ? place == 0 ? i == 3 ? 99 : (i - 3) * bay + MathF.Sign(i - 3) * (half + 0.05f) : -place * (hx - 1.25f - bay * i) : -hx + 1 + step * i;
                if (x > 90 || s == 0 && MathF.Abs(x - tx) < half + 0.35f || s == 0 && MathF.Abs(x - porch) < 0.5f) continue;
                Buttress(m, f, x, eaves - 0.5f, 0.55f, 0.75f, wall, tint, dressed);
                if (s == 0 || m.Near) EnglishPinnacle(m, dressed, f.At(x, 0, -0.18f).X, eaves - 0.1f, f.At(x, 0, -0.18f).Z, 0.46f, 3.3f);
            }
        }
        foreach (float x in bays)
            // The arms of the guilds, in a row under the windows.
            if (m.Near && MathF.Abs(x - porch) > 2.45f) MonumentShield(m, front, x, ground + 0.27f, 0.54f, 0.64f, 0.09f, x > tx ? t.Paint : t.Second, x > tx ? t.Second : t.Paint, (int)MathF.Abs(x * 3) % 3);

        foreach (int cx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int cz in (ReadOnlySpan<int>)[-1, 1])
                if (cz < 0 || cx != place) EnglishTurret(m, cx * (hx - 0.1f), cz > 0 ? z1 - 0.1f : z0 + 0.1f, 1.05f, eaves + 2.6f, wall, tint, t, seed % 2 == 0 ? 2 : 1, [eaves]);

        // Kings on the piers.
        int kings = 0;
        foreach (float x in bays)
        {
            float at = x + bay / 2;
            if (!m.Near || MathF.Abs(at - tx) < half + 0.8f || MathF.Abs(at - porch) < 2.6f || at > hx - 1.6f || kings >= 3) continue;
            kings++;
            m.Taper(KitMaterial.Ashlar, dressed, at, ground + 1.55f, z1 + 0.80f, 0.30f, 0.20f, 0.66f, 0.60f, 0.45f, true, true);
            Sculpt(m, MonumentPerson((Likeness)(kings % 4), Culture.English, seed + kings, 1), MonumentLimestone, new(at, ground + 1.98f, z1 + 0.84f), 0, 1.12f);
            EnglishPinnacle(m, dressed, at, ground + 4.15f, z1 + 0.80f, 0.52f, 1.5f, true);
        }

        // The tower.
        float sill = high - half * 1.25f - 1.0f, wake = eaves + 1.2f;
        var door = new Opening(0, 0, 2.5f, 4.4f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.45f, Depth = 0.7f, Tint = t.Paint, Landmark = true };
        using (m.At(tx, 0, tz))
            EnglishTower(m, half, high, reach, [ground + 0.13f, eaves + 0.02f, sill - 0.45f], s => s switch
            {
                0 => place == 0 ? [door, EnglishLight(0, eaves + 1.0f, 1.9f, Math.Min(5.2f, sill - eaves - 2.0f), dressed)] : [EnglishLight(0, 1.1f, 1.9f, 3.0f, dressed) with { Levels = 1 }, EnglishLight(0, ground + 1.35f, 2.3f, eaves - ground - 2.3f, dressed), EnglishLight(0, eaves + 1.0f, 1.3f, 3.0f, dressed)],
                2 => eaves + rise + 3.2f < sill ? [EnglishLight(0, eaves + rise + 0.8f, 0.9f, 1.9f, dressed)] : [],
                _ => [EnglishLight(0, eaves + 1.2f, 1.0f, 2.8f, dressed)]
            }, crown, t, wall, tint, half * Draw(rng, 3.4f, 4.0f));
        float face = tz + half;
        if (place == 0) EnglishOriel(m, new Facade(new(0, 0, face), Vector3.UnitX), 0, ground + 2.3f, 1.45f, 3.9f, t, t.Paint);
        if (crown == 0) Flagpole(m, tx, high + 0.1f, tz, 6, t.Oak);

        // The porch of a hall whose tower stands at the end.
        float dx = 0, dz = face, dw = 1.25f;
        if (place != 0)
        {
            const float pw = 2.35f, pd = 2.7f;
            float ph = ground + 4.2f, pr = 2.9f;
            (dx, dz, dw) = (porch, z1 + pd, 1.25f);
            using var _ = m.At(porch, 0, z1);
            for (int s = 0; s < 4; s++)
            {
                if (s == 2) continue;
                Facade f = Facade.Around(s, -pw, pw, 0, pd);
                if (s == 0) m.Gable(f, 2 * pw, ph, pr, [door], wall, tint);
                else m.Wall(f, pd, ph, [EnglishLight(0, 1.3f, 0.8f, 2.2f, dressed)], wall, tint);
                if (!m.Far) m.Slab(f, KitMaterial.Ashlar, dressed, s == 0 ? -pw - 0.1f : -pd / 2, s == 0 ? pw + 0.1f : pd / 2, ground - 0.03f, ground + 0.19f, 0.1f);
                if (s == 0) EnglishOriel(m, f, 0, ground + 1.5f, 1.15f, 2.9f, t, t.Paint);
                if (s == 0) EnglishCoping(m, f, 2 * pw, ph, pr, t, true);
            }
            m.Roof(new RoofPlan(2 * pw, -0.6f, m.Far ? pd : pd - 0.3f, ph, pr) { Material = t.Cover, Tint = t.CoverTint, EdgeTint = t.Oak, Eave = 0.1f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = wall, GableTint = tint });
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far)
                {
                    // Piers on the corners, with the tallest pinnacles of the front.
                    m.Block(KitMaterial.Ashlar, dressed, k * pw, 0, pd - 0.02f, 0.62f, ph + 0.3f, 0.62f, Sides.Bottom | Sides.Top);
                    EnglishPinnacle(m, dressed, k * pw, ph + 0.3f, pd - 0.02f, 0.62f, 3.4f);
                }
        }
        Step(m, dx, dz, 2 * dw + 1.1f, dressed);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Anchor("torch", new(dx + k * 1.85f, 2.9f, dz + 0.38f), Vector3.UnitZ);
            if (m.Near) m.Beam(KitMaterial.Iron, White, new(dx + k * 1.85f, 2.35f, dz - 0.02f), new(dx + k * 1.85f, 2.85f, dz + 0.38f), 0.07f, 0.07f);
        }

        // On the ridge.
        float ridge = eaves + rise, mid = (z0 + z1) / 2;
        if (place == 0) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) EnglishFleche(m, k * 7.6f, ridge, mid, 0.62f, 6.2f, t);
        else EnglishFleche(m, porch, ridge, mid, 0.85f, 8.5f, t);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1]) Chimney(m, k * 5.2f, z0 + 1.6f, eaves + 0.3f, eaves + rise + 1.2f, 1.3f, 0.8f, wall, tint);
        m.Mesh.Footprint = new(13.95f, 9.9f);
        return m.Mesh;
    }
}
