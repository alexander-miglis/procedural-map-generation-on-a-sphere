// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What the French build their own way: cream stone, steep slate and round towers.</summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> French() =>
    [
        new(Structure.Palace, (s, _, l) => FrenchPalace(s, l), 14000, 3000, 500),
        new(Structure.TownHall, (s, _, l) => FrenchTownHall(s, l), 9000, 2000, 350),
        new(Structure.Cathedral, (s, _, l) => FrenchCathedral(s, l), 16000, 3200, 600),
        new(Structure.Keep, (s, _, l) => FrenchKeep(s, l), 7000, 1500, 300),
        new(Structure.RoundTower, (s, _, l) => FrenchRoundTower(s, l), 1600, 600, 100),
        new(Structure.SquareTower, (s, _, l) => FrenchSquareTower(s, l), 1600, 600, 100),
        new(Structure.Gatehouse, (s, _, l) => FrenchGatehouse(s, l), 3000, 1150, 290),
        new(Structure.CurtainWall, FrenchCurtainWall, 900, 200, 30),
        new(Structure.Lighthouse, (s, _, l) => FrenchLighthouse(s, l), 4000, 1000, 200),
        new(Structure.TownHouse, (s, _, l) => FrenchTownHouse(s, l), 2700, 600, 60),
        new(Structure.TerracedHouse, (s, _, l) => FrenchTerracedHouse(s, l), 2700, 600, 60),
        new(Structure.NarrowHouse, (s, _, l) => FrenchNarrowHouse(s, l), 2200, 450, 50),
        new(Structure.WideHouse, (s, _, l) => FrenchWideHouse(s, l), 3600, 700, 110),
        new(Structure.CornerHouse, (s, _, l) => FrenchCornerHouse(s, l), 3600, 700, 110),
        new(Structure.TowerHouse, (s, _, l) => FrenchTowerHouse(s, l), 3600, 700, 110),
        new(Structure.ArcadeHouse, (s, _, l) => FrenchArcadeHouse(s, l), 3600, 700, 110),
        new(Structure.CourtyardHouse, (s, _, l) => FrenchCourtyardHouse(s, l), 7000, 1500, 260),
        new(Structure.Tenement, (s, _, l) => FrenchTenement(s, l), 3600, 700, 110),
        new(Structure.Bakery, (s, _, l) => FrenchBakery(s, l), 3600, 700, 110),
        new(Structure.Brewery, (s, _, l) => FrenchBrewery(s, l), 4200, 900, 160),
        new(Structure.Bathhouse, (s, _, l) => FrenchBathhouse(s, l), 4200, 900, 160),
        new(Structure.Workshop, (s, _, l) => FrenchWorkshop(s, l), 3600, 700, 110),
        new(Structure.Granary, (s, _, l) => FrenchGranary(s, l), 4200, 900, 160),
        new(Structure.Almshouse, (s, _, l) => FrenchAlmshouse(s, l), 4200, 900, 160),
        new(Structure.Stables, (s, _, l) => FrenchStables(s, l), 4200, 900, 160),
        new(Structure.MerchantHouse, (s, _, l) => FrenchMerchantHouse(s, l), 4200, 720, 160),
        new(Structure.Cottage, (s, _, l) => FrenchCottage(s, l), 2700, 600, 60),
        new(Structure.Farmhouse, (s, _, l) => FrenchFarmhouse(s, l), 2700, 600, 80),
        new(Structure.Smithy, (s, _, l) => FrenchSmithy(s, l), 3600, 700, 110),
        new(Structure.Barn, (s, _, l) => FrenchBarn(s, l), 2700, 600, 100),
        new(Structure.Inn, (s, _, l) => FrenchInn(s, l), 4200, 900, 160),
        new(Structure.Warehouse, (s, _, l) => FrenchWarehouse(s, l), 4200, 900, 160),
        new(Structure.Longhouse, (s, _, l) => FrenchLonghouse(s, l), 2700, 600, 80),
        new(Structure.PlasterHouse, (s, _, l) => FrenchPlasterHouse(s, l), 2700, 600, 60),
        new(Structure.Church, (s, _, l) => FrenchChurch(s, l), 4500, 950, 200),
        new(Structure.Chapel, (s, _, l) => FrenchChapel(s, l), 2200, 500, 100),
        new(Structure.Abbey, (s, _, l) => FrenchAbbey(s, l), 14000, 3000, 500),
        new(Structure.College, (s, _, l) => FrenchCollege(s, l), 14000, 3000, 500),
        new(Structure.BellTower, (s, _, l) => FrenchBellTower(s, l), 5000, 1100, 200),
        new(Structure.WaysideCross, (s, _, l) => FrenchWaysideCross(s, l), 1600, 320, 120),
        new(Structure.TriumphalArch, (s, _, l) => FrenchTriumphalArch(s, l), 5000, 1200, 290),
        new(Structure.Pavilion, (s, _, l) => FrenchPavilion(s, l), 1800, 500, 150)
    ];

    // ---- What a French town is painted with --------------------------------------------------------

    /// <summary>
    /// The chalk and tuffeau of the river valleys is so fine that the joints hardly show: smooth walls
    /// take the plaster's photograph, and only plinths, buttresses and dressings show their blocks.
    /// </summary>
    private const KitMaterial FrenchWall = KitMaterial.Plaster;

    /// <summary>The colours of one French building. Stone and slate barely vary, so that a town holds together.</summary>
    private readonly record struct FrenchTown(uint Stone, uint Block, uint Dressed, uint Slate, uint Oak, uint Shutter, uint Banner)
    {
        /// <summary>What towers are faced with: walls that keep an enemy out show their blocks.</summary>
        public KitMaterial Face { get; init; } = FrenchWall;
        /// <summary>What the roofs are laid with, in the colour called slate, as most of them are.</summary>
        public KitMaterial Cover { get; init; } = KitMaterial.Slate;

        public static FrenchTown Of(int seed)
        {
            var rng = new Rng(seed ^ 0x2F1E);
            uint stone = Times(Choose(rng, [Rgb(1.00f, 0.96f, 0.86f), Rgb(1.00f, 0.95f, 0.83f), Rgb(1.00f, 0.97f, 0.89f)]), Draw(rng, 0.93f, 1));
            uint slate = Choose(rng, [Rgb(0.76f, 0.88f, 1.00f), Rgb(0.80f, 0.90f, 1.00f), Rgb(0.74f, 0.84f, 0.96f)]);
            uint shutter = Choose(rng,
            [
                Rgb(0.46f, 0.66f, 0.88f), Rgb(0.55f, 0.72f, 0.62f), Rgb(0.80f, 0.34f, 0.28f), Rgb(0.72f, 0.80f, 0.84f), Rgb(0.40f, 0.52f, 0.74f), Rgb(0.88f, 0.80f, 0.62f)
            ]);
            return new(stone, Over(stone, Rgb(1, 0.99f, 0.96f)), Rgb(1, 0.98f, 0.92f), slate, Architecture.Oak(rng), shutter, Choose(rng, [Rgb(0.20f, 0.32f, 0.66f), Rgb(0.74f, 0.18f, 0.16f), Rgb(0.88f, 0.72f, 0.26f)]));
        }
    }

    private static readonly uint FrenchGilt = Rgb(1.00f, 0.80f, 0.34f), FrenchGloom = Rgb(0.34f, 0.32f, 0.32f);

    // ---- Openings ---------------------------------------------------------------------------------

    /// <summary>The croisée: a tall window quartered by a stone cross.</summary>
    private static Opening FrenchCroisee(float x, float y, float w, float h, in FrenchTown t) => new(x, y, w, h)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.17f, Depth = 0.26f, Uprights = w > 2.4f ? 3 : w > 0.85f ? 1 : 0, Levels = h > 3.6f ? 2 : 1
    };

    /// <summary>A pointed window with stone tracery.</summary>
    private static Opening FrenchOgive(float x, float y, float w, float h, in FrenchTown t, int uprights = 1) => new(x, y, w, h, Head.Pointed)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.2f, Depth = 0.32f, Uprights = uprights, Levels = h > 3.4f ? 2 : 1
    };

    /// <summary>The tall openings of a belfry, boarded with slats.</summary>
    private static Opening FrenchBells(float x, float y, float w, float h, in FrenchTown t) => new(x, y, w, h, Head.Pointed, Fill.Boards)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.17f, Depth = 0.4f, Tint = Rgb(0.40f, 0.37f, 0.36f), Landmark = true
    };

    /// <summary>The same laid on the side of a lantern that has no real holes.</summary>
    private static void FrenchLouvre(Mason m, in FrenchTown t, in Facade f, float y, float w, float h, bool landmark)
    {
        if (m.Far && !landmark) return;
        float proud = m.Near ? 0.09f : 0.035f;
        float shoulder = y + h - Math.Min(w * 0.7f, h * 0.5f);
        uint dark = Rgb(0.36f, 0.34f, 0.34f);
        if (m.Middle)
        {
            // Raised in the middle and flat to the wall at its edges, so that no one looks behind it.
            m.Quad(KitMaterial.Planks, dark, f.At(-w / 2, y, 0.004f), f.At(0, y, proud), f.At(0, y + h, proud), f.At(-w / 2, shoulder, 0.004f));
            m.Quad(KitMaterial.Planks, dark, f.At(0, y, proud), f.At(w / 2, y, 0.004f), f.At(w / 2, shoulder, 0.004f), f.At(0, y + h, proud));
            return;
        }
        if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 - 0.11f, w / 2 + 0.11f, y - 0.1f, y + h + 0.12f, 0.08f);
        m.Poly(KitMaterial.Planks, dark, [f.At(-w / 2, y, proud), f.At(w / 2, y, proud), f.At(w / 2, shoulder, proud), f.At(0, y + h, proud), f.At(-w / 2, shoulder, proud)]);
    }

    /// <summary>A clock with one hand: the pride of a town that could pay for the works.</summary>
    private static void FrenchDial(Mason m, in Facade f, float y, float r)
    {
        int n = m.Pick(14, 8, 6);
        for (int k = m.Far ? 1 : 0; k < 2; k++)
        {
            var disc = new Vector3[n];
            float reach = k == 0 ? r : r * 0.84f, proud = (k == 0 ? 0.05f : 0.08f) * (m.Near ? 0.3f : 1);
            for (int i = 0; i < n; i++) disc[i] = f.At(MathF.Cos(MathF.Tau * i / n) * reach, y + MathF.Sin(MathF.Tau * i / n) * reach, proud);
            m.Poly(KitMaterial.Plaster, k == 0 ? FrenchGilt : m.Far ? Rgb(0.45f, 0.48f, 0.62f) : Rgb(0.22f, 0.30f, 0.50f), disc);
        }
        if (!m.Near) return;
        for (int i = 0; i < 12; i++)
        {
            float a = MathF.Tau * i / 12;
            m.Bar(f, FrenchGilt, MathF.Cos(a) * r * 0.66f, y + MathF.Sin(a) * r * 0.66f, MathF.Cos(a) * r * 0.80f, y + MathF.Sin(a) * r * 0.80f, 0.07f, 0.1f, false, KitMaterial.Plaster, true);
        }
        m.Bar(f, FrenchGilt, -0.12f * r, y - 0.2f * r, 0.36f * r, y + 0.55f * r, 0.09f, 0.13f, false, KitMaterial.Plaster, true);
    }

    // ---- Roofs and what stands on them ------------------------------------------------------------

    /// <summary>An épi: the gilded spike that ends every roof of consequence.</summary>
    private static void FrenchEpi(Mason m, float x, float y, float z, float h)
    {
        if (m.Far || h <= 0) return;
        if (m.Middle)
        {
            if (h > 1.4f) m.Lathe(KitMaterial.Plaster, FrenchGilt, x, z, 3, [new(0.13f, y - 0.15f), new(0.02f, y + h)], false);
            return;
        }
        if (h < 1.5f) m.Lathe(KitMaterial.Plaster, FrenchGilt, x, z, 4, [new(0.06f, y - 0.2f), new(0.15f, y + h * 0.4f), new(0.04f, y + h * 0.56f), new(0.01f, y + h)]);
        else m.Lathe(KitMaterial.Plaster, FrenchGilt, x, z, 6, [new(0.03f, y - 0.25f), new(0.05f, y + h * 0.25f), new(0.17f, y + h * 0.36f), new(0.15f, y + h * 0.46f), new(0.04f, y + h * 0.54f), new(0.01f, y + h)]);
    }

    /// <summary>A round or many-sided roof like a witch's hat: a kick at the eaves, then straight up to a gilded point.</summary>
    /// <param name="r">Radius of the wall it stands on.</param>
    private static void FrenchHat(Mason m, float x, float z, float r, float y, float rise, uint slate, int sides, bool round = true, float over = 0.38f, float epi = 1.8f, KitMaterial cover = KitMaterial.Slate)
    {
        float reach = r + over;
        // From far off it sits on the edge of the wall, and needs no underside.
        if (m.Far) m.Lathe(cover, slate, x, z, sides, [new(r, y), new(0.05f, y + rise)], round, 0.5f);
        else if (m.Middle && r >= 2.6f) m.Lathe(cover, slate, x, z, sides, [new(r - 0.12f, y - 0.05f), new(reach, y - 0.05f), new(r * 0.82f, y + rise * 0.15f), new(0.05f, y + rise)], round, 0.5f);
        else if (m.Middle || r < 0.9f) m.Lathe(cover, slate, x, z, sides, [new(r - 0.12f, y - 0.05f), new(reach, y - 0.05f), new(0.05f, y + rise)], round, 0.5f);
        else m.Lathe(cover, slate, x, z, sides, [new(r - 0.12f, y - 0.05f), new(reach, y - 0.05f), new(reach, y + 0.09f), new(r * 0.82f, y + rise * 0.15f), new(0.05f, y + rise)], round, 0.5f);
        FrenchEpi(m, x, y + rise, z, epi);
    }

    /// <summary>
    /// A lucarne: a dormer whose face is a stone gable with a croisée in it, between two pinnacles.
    /// The big roof falls towards the way it faces.
    /// </summary>
    /// <param name="y">Its foot, a little under the surface of the roof at its face.</param>
    /// <param name="slope">How steep the big roof is.</param>
    /// <param name="lost">Left out of the far model, all but its lamp.</param>
    private static void FrenchLucarne(Mason m, in FrenchTown t, float x, float y, float z, float turn, float slope, float w, float h, float rise, bool pinnacles = true, float epi = 1.0f, bool lost = false)
    {
        using var _ = m.At(x, y, z, turn);
        if (m.Far) m.Anchor("window", new(0, 0.45f + (h - 0.62f) / 2, 0.02f), Vector3.UnitZ);
        if (m.Far && lost) return;
        // The far roof has no eaves for it to stand out over.
        using var set = m.At(0, 0, m.Far ? -0.14f : 0);
        float hw = w / 2, peak = h + rise, run = peak / slope + 0.45f, thick = m.Far ? 0 : 0.28f, drop = m.Far ? 0 : 0.24f;
        Opening window = FrenchCroisee(0, 0.45f, w - 0.95f, h - 0.62f, t);
        m.Gable(new Facade(Vector3.Zero, Vector3.UnitX), w, h, rise, m.Far ? [] : [window], FrenchWall, t.Stone);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            void Face(KitMaterial mat, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 grain = default) { if (s > 0) m.Quad(mat, tint, a, b, c, d, grain); else m.Quad(mat, tint, d, c, b, a, grain); }
            Vector3 low = new(s * hw, h, -thick), high = new(0, peak - drop, -thick), back = new(0, 0, thick - run);
            Face(t.Cover, t.Slate, low, low + back, high + back, high, high - low);
            if (m.Far)
            {
                Vector3[] cheek = [new(s * hw, 0, 0), new(s * hw, h, -h / slope - 0.2f), new(s * hw, h, 0)];
                if (s < 0) Array.Reverse(cheek);
                m.Poly(FrenchWall, t.Stone, cheek);
                continue;
            }
            Face(t.Cover, Times(t.Slate, 0.92f), new(s * hw, 0, 0), new(s * hw, 0, -run), new(s * hw, h, -run), new(s * hw, h, 0));
            Face(KitMaterial.Ashlar, t.Dressed, new(s * hw, h, 0), new(s * hw, h, -thick), new(0, peak, -thick), new(0, peak, 0));
            if (m.Near && pinnacles)
                m.Lathe(KitMaterial.Ashlar, t.Dressed, s * (hw + 0.02f), -0.12f, 4, [new(0.02f, -0.1f), new(0.21f, 0.3f), new(0.21f, h + 0.45f), new(0.03f, h + 1.75f)], false, 0.5f);
        }
        if (m.Far) return;
        // Near the end of a roof its back comes out of the other slope.
        m.Poly(t.Cover, t.Slate, [new(hw, 0, -run), new(-hw, 0, -run), new(-hw, h, -run), new(0, peak - drop, -run), new(hw, h, -run)]);
        m.Poly(FrenchWall, t.Stone, [new(hw, h, -thick), new(-hw, h, -thick), new(0, peak, -thick)]);
        m.Quad(KitMaterial.Ashlar, t.Dressed, new(-hw, 0, -0.6f), new(hw, 0, -0.6f), new(hw, 0, 0), new(-hw, 0, 0));
        if (m.Near) FrenchEpi(m, 0, peak, -thick / 2, epi);
    }

    /// <summary>A little boarded peephole high on a roof: rows of them are what a French roof is known by.</summary>
    private static void FrenchPeep(Mason m, in FrenchTown t, float x, float y, float z, float turn, float slope, float w = 0.8f)
    {
        using var _ = m.At(x, y - 0.12f, z, turn);
        float hw = w / 2, h = w * 0.95f, peak = h + w * 0.95f, run = peak / slope + 0.3f;
        m.Poly(m.Far ? KitMaterial.Planks : t.Cover, m.Far ? FrenchGloom : Times(t.Slate, 0.9f), [new(-hw, 0, 0), new(hw, 0, 0), new(hw, h, 0), new(0, peak, 0), new(-hw, h, 0)]);
        if (!m.Far) m.Quad(KitMaterial.Planks, FrenchGloom, new(-hw * 0.55f, h * 0.25f, 0.03f), new(hw * 0.55f, h * 0.25f, 0.03f), new(hw * 0.55f, h * 1.05f, 0.03f), new(-hw * 0.55f, h * 1.05f, 0.03f));
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            float o = m.Near ? 0.12f : 0, k = m.Near ? 0.14f : 0;
            Vector3 a = new(s * (hw + o), h - o, k), b = new(0, peak + 0.05f, k), back = new(0, 0, -run - k);
            if (s > 0) m.Quad(t.Cover, t.Slate, a, a + back, b + back, b, b - a); else m.Quad(t.Cover, t.Slate, b, b + back, a + back, a, b - a);
            if (m.Far) continue;
            Vector3 c = new(s * hw, 0, 0), d = new(s * hw, h, 0), deep = new(0, 0, -run);
            if (s > 0) m.Quad(t.Cover, Times(t.Slate, 0.85f), c, c + deep, d + deep, d); else m.Quad(t.Cover, Times(t.Slate, 0.85f), d, d + deep, c + deep, c);
            if (!m.Near) continue;
            if (s > 0) m.Quad(KitMaterial.Timber, t.Oak, b, b + back, a + back, a, b - a); else m.Quad(KitMaterial.Timber, t.Oak, a, a + back, b + back, b, b - a);
        }
    }

    /// <summary>
    /// A steep roof with four slopes over a rectangle, a gilded point on either end of its ridge. The
    /// last courses are laid flatter, on furring, to throw the rain clear of the wall.
    /// </summary>
    /// <param name="along">Whether the ridge runs along x rather than z.</param>
    /// <param name="hip">How far the ridge stops short of the ends, as a part of half the span: less is steeper.</param>
    private static void FrenchComble(Mason m, in FrenchTown t, float x, float z, float w, float d, float top, float rise, bool along = true, float epi = 1.7f, bool crest = true, float hip = 0.55f)
    {
        using var _ = m.At(x, 0, z, along ? QuarterTurn : 0);
        float hx = (along ? d : w) / 2, hz = (along ? w : d) / 2, ridge = Math.Max(0, hz - hip * hx), pull = hz - ridge, slope = rise / hx;
        const float o = 0.34f, f = 0.12f, rim = 0.12f;
        uint slate = t.Slate;
        KitMaterial cover = t.Cover;
        if (m.Far) Skirt(0, 1);
        else
        {
            if (m.Near) { Skirt(-1, f); Skirt(f, 1); }
            else Skirt(-1, 1);
            float ex = hx + o, ez = hz + o, low = top - 0.06f - rim;
            for (int s = 0; s < 4; s++)
            {
                float half = s % 2 == 0 ? ex : ez;
                Facade g = Facade.Around(s, -ex, ex, -ez, ez, low);
                m.Quad(t.Cover, Times(slate, 0.6f), g.At(-half, 0), g.At(half, 0), g.At(half, rim), g.At(-half, rim));
            }
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), new(-ex, low, -ez), new(ex, low, -ez), new(ex, low, ez), new(-ex, low, ez));
        }
        // Between two heights, given as parts of the way up; -1 is the edge of the eaves.
        Vector3 Edge(float s, int sx, int sz) => s < 0 ? new(sx * (hx + o), top - 0.06f, sz * (hz + o)) : new(sx * hx * (1 - s), top + s * rise, sz * (hz - s * pull));
        void Skirt(float a, float b)
        {
            m.Quad(cover, slate, Edge(a, 1, 1), Edge(a, 1, -1), Edge(b, 1, -1), Edge(b, 1, 1), new(-1, slope, 0));
            m.Quad(cover, slate, Edge(a, -1, -1), Edge(a, -1, 1), Edge(b, -1, 1), Edge(b, -1, -1), new(1, slope, 0));
            m.Quad(cover, slate, Edge(a, -1, 1), Edge(a, 1, 1), Edge(b, 1, 1), Edge(b, -1, 1), new(0, slope, -1));
            m.Quad(cover, slate, Edge(a, 1, -1), Edge(a, -1, -1), Edge(b, -1, -1), Edge(b, 1, -1), new(0, slope, 1));
        }
        if (m.Near)
            // Rolls of lead over the edges.
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    m.Beam(t.Cover, Times(slate, 0.82f), Edge(f, sx, sz), Edge(0.99f, sx, sz), 0.15f, 0.1f, false);
        if (ridge < 0.05f) { FrenchEpi(m, 0, top + rise, 0, epi); return; }
        FrenchEpi(m, 0, top + rise, ridge, epi);
        FrenchEpi(m, 0, top + rise, -ridge, epi);
        if (!m.Near) return;
        m.Beam(t.Cover, Times(slate, 0.82f), new(0, top + rise, -ridge), new(0, top + rise, ridge), 0.2f, 0.12f);
        if (!crest) return;
        // A comb of lead along the ridge.
        int teeth = (int)(2 * ridge / 0.75f);
        for (int i = 1; i < teeth; i++)
            m.Lathe(t.Cover, Times(slate, 0.8f), 0, ridge * (2f * i / teeth - 1), 3, [new(0.075f, top + rise + 0.05f), new(0.01f, top + rise + 0.6f)], false);
    }

    // ---- Walls ------------------------------------------------------------------------------------

    /// <summary>A stone rail along a gallery or before a roof.</summary>
    private static void FrenchBalustrade(Mason m, in Facade f, float x0, float x1, float y, float h, float thick, uint tint, float pitch = 0.78f)
    {
        if (m.Far) return;
        if (m.Middle)
        {
            m.Slab(f, KitMaterial.Ashlar, Times(tint, 0.85f), x0, x1, y, y + h, 0, default, -thick);
            m.Quad(KitMaterial.Ashlar, Times(tint, 0.8f), f.At(x1, y, -thick), f.At(x0, y, -thick), f.At(x0, y + h, -thick), f.At(x1, y + h, -thick));
            return;
        }
        foreach (var (a, b, o) in (ReadOnlySpan<(float, float, float)>)[(y, y + 0.14f, 0), (y + h - 0.16f, y + h, 0.04f)])
        {
            m.Slab(f, KitMaterial.Ashlar, tint, x0, x1, a, b, o, default, -thick - o);
            m.Quad(KitMaterial.Ashlar, tint, f.At(x1, a, -thick - o), f.At(x0, a, -thick - o), f.At(x0, b, -thick - o), f.At(x1, b, -thick - o));
        }
        int count = Math.Max(1, (int)MathF.Round((x1 - x0) / pitch));
        for (int i = 0; i < count; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / count, a = x - 0.09f, b = x + 0.09f, low = y + 0.14f, up = y + h - 0.16f, front = -0.04f, back = 0.04f - thick;
            m.Quad(KitMaterial.Ashlar, tint, f.At(a, low, front), f.At(b, low, front), f.At(b, up, front), f.At(a, up, front));
            m.Quad(KitMaterial.Ashlar, tint, f.At(b, low, front), f.At(b, low, back), f.At(b, up, back), f.At(b, up, front));
            m.Quad(KitMaterial.Ashlar, tint, f.At(b, low, back), f.At(a, low, back), f.At(a, up, back), f.At(b, up, back));
            m.Quad(KitMaterial.Ashlar, tint, f.At(a, low, back), f.At(a, low, front), f.At(a, up, front), f.At(a, up, back));
        }
    }

    /// <summary>A moulding that runs around a block, mitred by letting two of its sides reach past the corners.</summary>
    private static void FrenchGirdle(Mason m, float x0, float x1, float z0, float z1, float y, float h, float proud, uint tint, int sides = 15)
    {
        if (m.Far) return;
        for (int s = 0; s < 4; s++)
        {
            if ((sides >> s & 1) == 0) continue;
            float half = (s % 2 == 0 ? x1 - x0 + 2 * proud : z1 - z0) / 2;
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            if (m.Near) { m.Slab(f, KitMaterial.Ashlar, tint, -half, half, y, y + h, proud); continue; }
            float wall = (s % 2 == 0 ? x1 - x0 : z1 - z0) / 2, reach = wall + proud;
            m.Quad(KitMaterial.Ashlar, tint, f.At(-reach, y, proud), f.At(reach, y, proud), f.At(wall, y + h), f.At(-wall, y + h));
            m.Quad(KitMaterial.Ashlar, tint, f.At(-half, y), f.At(half, y), f.At(half, y, proud), f.At(-half, y, proud));
        }
    }

    /// <summary>A pinnacle: a little square shaft under a stone spike.</summary>
    private static void FrenchPinnacle(Mason m, float x, float y, float z, float r, float h, uint tint)
    {
        if (m.Far) return;
        if (m.Near) m.Lathe(KitMaterial.Ashlar, tint, x, z, 4, [new(r, y), new(r, y + h * 0.34f), new(r * 1.2f, y + h * 0.38f), new(0.03f, y + h)], false, 0.5f);
        else m.Lathe(KitMaterial.Ashlar, tint, x, z, 4, [new(r, y), new(0.03f, y + h)], false, 0.5f);
    }

    // ---- Round towers -----------------------------------------------------------------------------

    /// <summary>How a round tower ends at the top.</summary>
    private enum FrenchCrown
    {
        /// <summary>A moulding, and the roof on it.</summary>
        Plain,
        /// <summary>A roofed gallery that stands out on brackets, with loopholes.</summary>
        Gallery,
        /// <summary>An open walk behind merlons, and a narrower drum inside it that carries the roof.</summary>
        Double
    }

    /// <summary>
    /// A spot on a round tower, snapped to the middle of the side that is drawn there. Lamps are hung by
    /// the angle itself, so that they do not move when the tower gets fewer sides.
    /// </summary>
    private static Facade FrenchOn(float x, float z, float r, int sides, float angle)
    {
        float a = MathF.Round(angle / MathF.Tau * sides) / sides * MathF.Tau;
        Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
        return new Facade(new Vector3(x, 0, z) + way * (r * MathF.Cos(MathF.PI / sides)), new(way.Z, 0, -way.X));
    }

    /// <summary>A window or a loophole on a round tower: a dressed frame laid on the wall and the glass in it.</summary>
    private static void FrenchTowerLight(Mason m, in FrenchTown t, float x, float z, float r, int sides, float angle, float y, float w, float h, Fill fill = Fill.Glass)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        if (fill is Fill.Glass) m.Anchor("window", new Vector3(x, y + h / 2, z) + way * (r + 0.15f), way);
        if (fill is Fill.Door) m.Anchor("door", new Vector3(x, y, z) + way * (r + 0.15f), way);
        if (m.Far) return;
        Facade f = FrenchOn(x, z, r, sides, angle);
        const float proud = 0.075f;
        var (leaf, tint) = fill switch { Fill.Glass => (KitMaterial.Glass, White), Fill.Door => (KitMaterial.Planks, t.Shutter), _ => (KitMaterial.Iron, Rgb(0.3f, 0.28f, 0.27f)) };
        if (m.Middle)
        {
            // Its middle is raised and its edges lie on the wall, so that nothing is seen behind it where the wall curves away.
            float half = w < 0.3f ? w * 0.65f : w / 2, up = 0.03f;
            m.Quad(leaf, tint, f.At(-half, y, 0.003f), f.At(0, y, up), f.At(0, y + h, up), f.At(-half, y + h, 0.003f));
            m.Quad(leaf, tint, f.At(0, y, up), f.At(half, y, 0.003f), f.At(half, y + h, 0.003f), f.At(0, y + h, up));
            return;
        }
        m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 - 0.14f, w / 2 + 0.14f, y - (fill == Fill.Door ? 0 : 0.14f), y + h + 0.16f, proud);
        m.Quad(leaf, tint, f.At(-w / 2, y, proud + 0.007f), f.At(w / 2, y, proud + 0.007f), f.At(w / 2, y + h, proud + 0.007f), f.At(-w / 2, y + h, proud + 0.007f));
        if (fill != Fill.Glass) return;
        if (w > 0.65f) m.Bar(f, t.Dressed, 0, y, 0, y + h, 0.09f, 0.13f, false, KitMaterial.Ashlar);
        m.Bar(f, t.Dressed, -w / 2, y + h * 0.58f, w / 2, y + h * 0.58f, 0.09f, 0.12f, false, KitMaterial.Ashlar);
    }

    /// <summary>The brackets under a gallery on a round tower, close together, as the masons of Pierrefonds set them.</summary>
    private static void FrenchRingCorbels(Mason m, float x, float z, float r, float y, float reach, float deep, uint tint, int sides)
    {
        if (m.Far) return;
        if (m.Middle)
        {
            m.Lathe(KitMaterial.Ashlar, Times(tint, 0.85f), x, z, sides, [new(r, y - deep), new(r + reach, y)], true, 0.5f);
            return;
        }
        int count = Math.Max(8, (int)MathF.Round(MathF.Tau * r / 0.78f));
        for (int i = 0; i < count; i++)
        {
            float a = MathF.Tau * i / count;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            // From inside the curve, so that no light falls through behind them.
            var f = new Facade(new Vector3(x, 0, z) + way * (r * 0.97f), new(way.Z, 0, -way.X));
            float o = (r + reach) * MathF.Cos(MathF.PI / sides) - r * 0.97f - 0.03f;
            Vector3 A(float s, float h, float p) => f.At(s * 0.16f, h, p);
            m.Quad(KitMaterial.Ashlar, tint, A(-1, y - deep, 0), A(1, y - deep, 0), A(1, y - deep * 0.35f, o), A(-1, y - deep * 0.35f, o));
            m.Quad(KitMaterial.Ashlar, tint, A(-1, y - deep * 0.35f, o), A(1, y - deep * 0.35f, o), A(1, y, o), A(-1, y, o));
            m.Poly(KitMaterial.Ashlar, Times(tint, 0.85f), [A(1, y - deep, 0), A(1, y, 0), A(1, y, o), A(1, y - deep * 0.35f, o)]);
            m.Poly(KitMaterial.Ashlar, Times(tint, 0.85f), [A(-1, y - deep, 0), A(-1, y - deep * 0.35f, o), A(-1, y, o), A(-1, y, 0)]);
        }
    }

    /// <summary>How many sides a round tower is drawn with, so that windows can be hung on the right ones.</summary>
    private static int FrenchSides(Mason m, int near) => near > 18 ? m.Pick(near, 14, 9) : m.Pick(near, near > 12 ? 10 : 8, 6);

    /// <summary>A battlement around a tower, one merlon to each side of it, or two if it has only eight.</summary>
    private static void FrenchMerlons(Mason m, in FrenchTown t, float x, float z, float r, float y, float thick, int sides, float breast = 0.8f, float merlon = 0.75f)
    {
        float inner = r - thick, flat = MathF.Cos(MathF.PI / sides), wide = 2 * r * MathF.Sin(MathF.PI / sides);
        m.Lathe(t.Face, t.Stone, x, z, sides, [new(r, y), new(r, y + breast), new(inner, y + breast), new(inner, y)], false, 0.5f);
        int each = wide > 2.25f && m.Near ? 2 : 1;
        for (int i = 0; i < sides; i++)
        {
            using var _ = m.At(x, y + breast, z, MathF.Tau * i / sides);
            for (int k = 0; k < each; k++)
            {
                float at = wide * ((k + 0.5f) / each - 0.5f), w = wide / each * 0.56f, zc = r * flat - thick / 2;
                m.Block(t.Face, t.Stone, at, 0, zc, w, merlon, thick - 0.01f, Sides.Bottom | (m.Near ? Sides.Top : 0));
                if (m.Near) m.Block(KitMaterial.Ashlar, t.Dressed, at, merlon, zc, w + 0.1f, 0.1f, thick + 0.08f, Sides.None);
            }
        }
    }

    /// <summary>
    /// A round tower with a pointed roof. Returns the height at which its roof ends.
    /// </summary>
    /// <param name="top">Height of its wall, to the brackets of the crown.</param>
    /// <param name="hat">How high the roof is.</param>
    /// <param name="sides">On the near model; a multiple of four gives it a side facing each way.</param>
    private static float FrenchTour(Mason m, in FrenchTown t, float x, float z, float r, float top, float hat, FrenchCrown crown, int sides = 16, float batter = 0.45f, bool round = true, float epi = 2.0f)
    {
        int n = FrenchSides(m, sides);
        float reach = crown == FrenchCrown.Plain ? 0.2f : Math.Min(0.55f, r * 0.14f), ring = r + reach, deep = 1.05f;
        if (m.Far)
        {
            // The brackets and the gallery run together into one flare.
            float flare = crown == FrenchCrown.Plain ? top : top - 0.9f, brim = top + (crown == FrenchCrown.Gallery ? 2.1f : 1.4f), neck = r * 0.7f;
            m.Lathe(t.Face, t.Stone, x, z, n, crown switch
            {
                FrenchCrown.Plain => [new(r + batter * 0.6f, 0), new(r, flare)],
                FrenchCrown.Gallery => [new(r + batter * 0.6f, 0), new(r, flare), new(ring, brim)],
                _ => [new(r + batter * 0.6f, 0), new(r, flare), new(ring, brim), new(neck, brim), new(neck, top + 3.6f)]
            }, round, 0.5f);
        }
        else
        {
            if (batter > 0) m.Lathe(KitMaterial.Ashlar, t.Block, x, z, n, [new(r + batter, 0), new(r + 0.003f, 2.4f)], round, 0.5f);
            m.Lathe(t.Face, t.Stone, x, z, n, [new(r, batter > 0 ? 2.3f : 0), new(r, top)], round, 0.5f);
        }
        switch (crown)
        {
            case FrenchCrown.Plain:
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(r - 0.01f, top - 0.5f), new(ring, top - 0.2f), new(ring, top + 0.02f)], round, 0.5f);
                FrenchHat(m, x, z, m.Far ? r : ring, top, hat, t.Slate, n, round, 0.32f, epi, t.Cover);
                return top + hat;
            case FrenchCrown.Gallery:
            {
                const float tall = 2.1f;
                FrenchRingCorbels(m, x, z, r, top, reach, deep, t.Dressed, n);
                if (!m.Far) m.Lathe(t.Face, t.Stone, x, z, n, m.Middle ? [new(ring, top), new(ring, top + tall)] : [new(r - 0.03f, top), new(ring, top), new(ring, top + tall)], round, 0.5f);
                if (!m.Far)
                    for (int i = 0; i < n; i += 2)
                        FrenchTowerLight(m, t, x, z, ring, n, MathF.Tau * i / n, top + 0.75f, 0.42f, 0.85f, Fill.Dark);
                FrenchHat(m, x, z, ring, top + tall, hat, t.Slate, n, round, 0.35f, epi, t.Cover);
                return top + tall + hat;
            }
            default:
            {
                float drum = r * 0.70f, up = top + 3.6f;
                FrenchRingCorbels(m, x, z, r, top, reach, deep, t.Dressed, n);
                if (!m.Far)
                {
                    if (m.Near) m.Lathe(t.Face, t.Stone, x, z, n, [new(r - 0.03f, top), new(ring, top)], round, 0.5f);
                    FrenchMerlons(m, t, x, z, ring, top, 0.36f, n);
                    m.Lathe(KitMaterial.Cobble, t.Block, x, z, n, [new(ring - 0.3f, top + 0.06f), new(drum - 0.2f, top + 0.07f)], round, 0.5f);
                }
                if (!m.Far) m.Lathe(t.Face, t.Stone, x, z, n, [new(drum, top), new(drum, up)], round, 0.5f);
                if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(drum - 0.01f, up - 0.4f), new(drum + 0.16f, up - 0.16f), new(drum + 0.16f, up + 0.02f)], round, 0.5f);
                for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, x, z, drum, n, MathF.Tau * i / 4, top + 1.55f, 0.55f, 1.3f);
                FrenchHat(m, x, z, drum + (m.Near ? 0.16f : 0), up, hat, t.Slate, n, round, 0.32f, epi, t.Cover);
                return up + hat;
            }
        }
    }
}
