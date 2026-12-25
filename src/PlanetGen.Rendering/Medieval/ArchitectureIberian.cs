// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// What the Iberians build their own way: whitewash, golden stone, horseshoe arches and courtyards.
/// This file holds the registry and the parts everything is put together from. Houses are planned on a front
/// (...Fronts.cs) and raised as bodies (...Masses.cs, ...Yards.cs); each kind deals its houses from a pack of
/// cards, a card to a seed, so that neighbours differ. The rest is named after what is in it.
/// </summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> Iberian() =>
    [
        new(Structure.Cathedral, (s, _, l) => IberianCathedral(s, l), 16000, 3200, 600),
        new(Structure.Keep, (s, _, l) => IberianKeep(s, l), 7000, 1500, 300),
        new(Structure.CurtainWall, IberianCurtain, 900, 200, 30),
        new(Structure.SquareTower, (s, _, l) => IberianSquareTower(s, l), 1600, 600, 100),
        new(Structure.RoundTower, (s, _, l) => IberianRoundTower(s, l), 1600, 600, 100),
        new(Structure.Gatehouse, (s, _, l) => IberianGatehouse(s, l), 3000, 1150, 290),
        new(Structure.Lighthouse, (s, _, l) => IberianLighthouse(s, l), 4000, 1000, 200),
        new(Structure.TriumphalArch, (s, _, l) => IberianTriumph(s, l), 3000, 1150, 290),
        new(Structure.TownHouse, (s, _, l) => IberianRowHouse("iberian town house", s, l, 6.5f, 10, IberianTownPack, 60), 2700, 600, 60),
        new(Structure.TerracedHouse, (s, _, l) => IberianRowHouse("iberian terraced house", s, l, 5.5f, 10, IberianTerracePack, 60), 2700, 600, 60),
        new(Structure.NarrowHouse, (s, _, l) => IberianRowHouse("iberian narrow house", s, l, 4.4f, 11, IberianNarrowPack, 50), 2200, 450, 50),
        new(Structure.WideHouse, (s, _, l) => IberianRowHouse("iberian wide house", s, l, 11, 10, IberianWidePack, 110), 3600, 700, 110),
        new(Structure.CornerHouse, (s, _, l) => IberianCornerHouse(s, l), 3600, 700, 110),
        new(Structure.CourtyardHouse, (s, _, l) => IberianCourtyardHouse(s, l), 7000, 1500, 260),
        new(Structure.Tenement, (s, _, l) => IberianTenement(s, l), 3600, 700, 110),
        new(Structure.Bakery, (s, _, l) => IberianBakery(s, l), 3600, 700, 110),
        new(Structure.Workshop, (s, _, l) => IberianWorkshop(s, l), 3600, 700, 110),
        new(Structure.Brewery, (s, _, l) => IberianBrewery(s, l), 4200, 900, 160),
        new(Structure.Bathhouse, (s, _, l) => IberianBathhouse(s, l), 4200, 900, 160),
        new(Structure.Granary, (s, _, l) => IberianGranary(s, l), 4200, 900, 160),
        new(Structure.Stables, (s, _, l) => IberianStables(s, l), 4200, 900, 160),
        new(Structure.Almshouse, (s, _, l) => IberianAlmshouse(s, l), 4200, 900, 160),
        new(Structure.TowerHouse, (s, _, l) => IberianTowerHouse(s, l), 3600, 700, 110),
        new(Structure.ArcadeHouse, (s, _, l) => IberianRowHouse("iberian arcade house", s, l, 8, 12, IberianArcadePack, 110), 3600, 700, 110),
        new(Structure.PlasterHouse, (s, _, l) => IberianRowHouse("iberian plaster house", s, l, 7.8f, 9, IberianPlasterPack, 60), 2700, 600, 60),
        new(Structure.MerchantHouse, (s, _, l) => IberianMerchantHouse(s, l), 4200, 720, 160),
        new(Structure.Cottage, (s, _, l) => IberianCottage(s, l), 2700, 600, 60),
        new(Structure.Farmhouse, (s, _, l) => IberianFarm(s, l), 2700, 600, 60),
        new(Structure.Longhouse, (s, _, l) => IberianLonghouse(s, l), 2700, 600, 60),
        new(Structure.Barn, (s, _, l) => IberianBarn(s, l), 2700, 600, 60),
        new(Structure.Inn, (s, _, l) => IberianInn(s, l), 4200, 900, 160),
        new(Structure.Smithy, (s, _, l) => IberianSmithy(s, l), 2700, 600, 60),
        new(Structure.Warehouse, (s, _, l) => IberianWarehouse(s, l), 4200, 900, 160),
        new(Structure.Church, (s, _, l) => IberianChurch(s, l), 4500, 950, 200),
        new(Structure.Chapel, (s, _, l) => IberianChapel(s, l), 4500, 950, 200),
        new(Structure.BellTower, (s, _, l) => IberianBellTower(s, l), 5000, 1100, 200),
        new(Structure.Fountain, (s, _, l) => IberianFountain(s, l), 5200, 1700, 360),
        new(Structure.WaysideCross, (s, _, l) => IberianWaysideCross(s, l), 1500, 440, 140),
        new(Structure.Pavilion, (s, _, l) => IberianPavilion(s, l), 4800, 1700, 330),
        new(Structure.Palace, (s, _, l) => IberianPalace(s, l), 14000, 3000, 500),
        new(Structure.Abbey, (s, _, l) => IberianAbbey(s, l), 14000, 3000, 500),
        new(Structure.College, (s, _, l) => IberianCollege(s, l), 14000, 3000, 500),
        new(Structure.TownHall, (s, _, l) => IberianTownHall(s, l), 9000, 2000, 350),
    ];

    // ---- What it is painted with ------------------------------------------------------------------

    /// <summary>Sandstone the colour of honey: Salamanca, Avila, Jaca.</summary>
    private static uint IberianGold(Rng rng) => Times(Choose(rng,
    [
        Rgb(1.00f, 0.88f, 0.64f), Rgb(1.00f, 0.84f, 0.60f), Rgb(1.00f, 0.92f, 0.74f), Rgb(1.00f, 0.86f, 0.70f)
    ]), Draw(rng, 0.96f, 1));

    /// <summary>Earth rammed between boards, red from its iron: the walls of the Alhambra.</summary>
    private static uint IberianTapial(Rng rng) => Times(Choose(rng,
    [
        Rgb(0.90f, 0.62f, 0.45f), Rgb(0.94f, 0.68f, 0.48f), Rgb(0.95f, 0.74f, 0.52f), Rgb(0.86f, 0.58f, 0.44f)
    ]), Draw(rng, 0.94f, 1));

    /// <summary>Lime put on again every spring, so whiter than anybody else's.</summary>
    private static uint IberianLime(Rng rng) => Choose(rng,
        [Rgb(0.94f, 0.97f, 1), Rgb(0.96f, 0.98f, 1), Rgb(0.98f, 0.99f, 1), Rgb(1, 0.98f, 0.94f)]);

    /// <summary>The band along the foot of a white wall, where mud splashes: indigo, ochre, oxblood.</summary>
    private static uint IberianSkirt(Rng rng) => Choose(rng,
        [Rgb(0.34f, 0.50f, 0.78f), Rgb(0.42f, 0.56f, 0.80f), Rgb(0.95f, 0.70f, 0.32f), Rgb(0.92f, 0.66f, 0.28f), Rgb(0.66f, 0.30f, 0.24f), Rgb(0.36f, 0.56f, 0.70f)]);

    /// <summary>Low barrel tiles bleached by the sun, no two batches alike.</summary>
    private static uint IberianClay(Rng rng) => Times(Choose(rng,
        [Rgb(1, 0.92f, 0.80f), Rgb(1, 0.86f, 0.72f), Rgb(1, 0.98f, 0.90f), Rgb(1, 0.84f, 0.78f)]), Draw(rng, 0.95f, 1));

    private static readonly uint IberianMarble = Rgb(1, 0.99f, 0.96f), IberianDark = Rgb(0.20f, 0.17f, 0.15f), IberianWater = Rgb(0.62f, 1, 0.94f), IberianGilt = Rgb(1, 0.80f, 0.36f);

    // ---- Arches -----------------------------------------------------------------------------------

    private enum IberianHead { Round, Horseshoe, Keel, Lobed }

    /// <summary>How the arches of one building are made, and of what.</summary>
    /// <param name="A">The voussoirs take turns: pale stone and red brick, as at Cordoba.</param>
    private readonly record struct IberianOrder(IberianHead Head, KitMaterial Wall, uint Tint, uint A, uint B)
    {
        public KitMaterial Ring { get; init; } = KitMaterial.Plaster;
        /// <summary>Width of the ring of voussoirs; 0 for none.</summary>
        public float Band { get; init; } = 0.26f;
        /// <summary>Radius of the columns; 0 for square piers of the wall's own stone.</summary>
        public float Shaft { get; init; } = 0.13f;
        public uint Marble { get; init; } = IberianMarble;
        public int Lobes { get; init; } = 5;
        /// <summary>Square columns without mouldings, for small windows high up.</summary>
        public bool Plain { get; init; }
        /// <summary>Pieces in the lower and the upper part of half an arch, near by.</summary>
        public (int Low, int High) Steps { get; init; } = (1, 4);
        /// <summary>Arcades of little weight are open near by only; from the middle distance on their arches are painted on.</summary>
        public bool Painted { get; init; }
    }

    /// <summary>How far below its middle a horseshoe is carried round.</summary>
    private const float IberianDroop = 0.44f;

    /// <summary>The rim of an arch about its centre for a radius of 1, from the right springing over the crown to the left one.</summary>
    /// <param name="lobes">How many scallops it will be cut into, so that there is a corner at every cusp; 0 for a smooth one.</param>
    private static Vector2[] IberianRim(IberianHead head, int low, int high, float droop, int lobes = 0)
    {
        if (head is IberianHead.Round or IberianHead.Lobed) low = 0;
        var right = new List<Vector2>();
        for (int i = 0; i < low; i++)
        {
            float a = -droop * (1 - i / (float)low);
            right.Add(new(MathF.Cos(a), MathF.Sin(a)));
        }
        const float off = 0.35f;
        if (lobes > 0)
        {
            // Three pieces to a lobe, and four to the one at the crown, which has to have a corner in the middle.
            for (int i = 0; i < lobes / 2 * 3 + 2; i++)
            {
                float t = MathF.PI * (i < lobes / 2 * 3 ? i / 3f : lobes / 2 + (i - lobes / 2 * 3) / 4f) / lobes;
                right.Add(new(MathF.Cos(t), MathF.Sin(t)));
            }
            right.Add(Vector2.UnitY);
        }
        else for (int i = 0; i <= high; i++)
        {
            float t = i / (float)high;
            if (head == IberianHead.Keel)
            {
                float a = t * MathF.Acos(off / (1 + off));
                right.Add(new(i == high ? 0 : (1 + off) * MathF.Cos(a) - off, (1 + off) * MathF.Sin(a)));
            }
            else right.Add(new(i == high ? 0 : MathF.Cos(t * QuarterTurn), MathF.Sin(t * QuarterTurn)));
        }
        int half = right.Count - 1;
        var rim = new Vector2[2 * half + 1];
        for (int i = 0; i <= half; i++)
        {
            rim[i] = right[i];
            rim[2 * half - i] = right[i] with { X = -right[i].X };
        }
        return rim;
    }

    /// <summary>One arch worked out: its opening, the back of its voussoirs, and where it springs.</summary>
    private readonly struct IberianCurve
    {
        public readonly Vector2[] Inner, Outer;
        /// <summary>Half the clear width between the imposts.</summary>
        public readonly float Neck;
        public readonly float Centre, Crown;

        /// <param name="reach">Radius of the back of the ring.</param>
        public IberianCurve(in IberianOrder o, float reach, float spring, int low, int high, bool scalloped)
        {
            float r = reach - o.Band;
            bool horseshoe = o.Head is IberianHead.Horseshoe or IberianHead.Keel;
            int lobes = scalloped && o.Head == IberianHead.Lobed ? o.Lobes : 0;
            Inner = IberianRim(o.Head, low, high, IberianDroop, lobes);
            Outer = IberianRim(o.Head, low, high, MathF.Asin(MathF.Sin(IberianDroop) * r / reach), lobes);
            float cy = Centre = horseshoe ? spring + MathF.Sin(IberianDroop) * r : spring;
            Neck = horseshoe ? MathF.Cos(IberianDroop) * r : r;
            int n = Inner.Length;
            for (int i = 0; i < n; i++)
            {
                float s = r;
                if (lobes > 0) s -= r * 0.13f * (1 - MathF.Sqrt(MathF.Abs(MathF.Sin(lobes * MathF.Atan2(Inner[i].Y, Inner[i].X)))));
                Inner[i] = Inner[i] * s + new Vector2(0, cy);
                Outer[i] = Outer[i] * reach + new Vector2(0, cy);
            }
            Crown = Outer[n / 2].Y;
        }
    }

    /// <summary>The wall between the back of an arch and the box around it, from the springing up to <paramref name="top"/>.</summary>
    private static void IberianSpandrels(Mason m, in Facade f, float x, float half, float top, Vector2[] rim, float centre, KitMaterial wall, uint tint)
    {
        int n = rim.Length - 1, crown = n / 2, level = 0;
        while (level < crown && rim[level].Y < centre - 1e-3f) level++;
        float foot = rim[0].Y;
        Facade g = f;
        void Fan(Vector2 a, Vector2 b, Vector2 c) => m.Poly(wall, tint, [g.At(x + a.X, a.Y), g.At(x + b.X, b.Y), g.At(x + c.X, c.Y)]);
        Vector2 rl = new(half, foot), rh = new(half, top), ll = new(-half, foot), lh = new(-half, top);
        for (int i = 0; i < level; i++) { Fan(rl, rim[i + 1], rim[i]); Fan(ll, rim[n - i], rim[n - i - 1]); }
        Fan(rl, rh, rim[level]);
        Fan(lh, ll, rim[n - level]);
        for (int i = level; i < crown; i++) { Fan(rh, rim[i + 1], rim[i]); Fan(lh, rim[n - i], rim[n - i - 1]); }
        Fan(lh, rim[crown], rh);
    }

    /// <summary>
    /// A row of real arches: columns or piers, a ring of voussoirs, the wall above up to
    /// <paramref name="top"/>, and the thickness of it all. The outer half of the first and the last
    /// arch rests on the wall at the ends.
    /// </summary>
    /// <param name="foot">What the columns stand on; <paramref name="spring"/> is where the arches start.</param>
    /// <param name="cheek">How far the wall runs on beyond both ends on this side.</param>
    /// <param name="inner">The same on the far side. NaN if nobody sees it.</param>
    /// <param name="through">Cut even on the far model, for a gate one looks through.</param>
    private static void IberianArcade(Mason m, in Facade f, float x0, float x1, float foot, float spring, float top, int bays, float thick,
                                      in IberianOrder o, float cheek = 0, float inner = float.NaN, bool through = false)
    {
        float bay = (x1 - x0) / bays, half = bay / 2;
        IberianOrder order = o;
        // The ring just clears its neighbour and the top of the wall.
        float tall = o.Head == IberianHead.Keel ? 1.31f : 1;
        float reach = Math.Min(half * 0.965f, (top - spring - 0.10f + (o.Head is IberianHead.Horseshoe or IberianHead.Keel ? 0.42f * o.Band : 0)) / (tall + (o.Head is IberianHead.Horseshoe or IberianHead.Keel ? 0.43f : 0)));
        var (low, high) = m.Near ? o.Steps : m.Middle ? (1, half > 1.55f ? 3 : 2) : (1, 2);
        var arch = new IberianCurve(o, reach, spring, low, high, m.Near);

        if ((m.Far || (m.Middle && o.Painted)) && !through)
        {
            m.Quad(o.Wall, o.Tint, f.At(x0 - cheek, foot), f.At(x1 + cheek, foot), f.At(x1 + cheek, top), f.At(x0 - cheek, top));
            // The shadow under the arches, bay by bay as long as there are few of them.
            int dark = m.Far && bays > (o.Painted ? 3 : 5) ? (bays + 1) / 2 : bays;
            float step = (x1 - x0) / dark, gap = Math.Max(half - arch.Neck, step * 0.1f), rise = arch.Crown - o.Band;
            for (int i = 0; i < dark; i++)
            {
                float a = x0 + step * i + gap, b = a + step - 2 * gap;
                m.Poly(KitMaterial.Plaster, Rgb(0.34f, 0.27f, 0.22f), [f.At(a, foot, 0.04f), f.At(b, foot, 0.04f), f.At(b, spring, 0.04f), f.At((a + b) / 2, rise, 0.04f), f.At(a, spring, 0.04f)]);
            }
            return;
        }

        bool ring = o.Band > 0 && m.Near;
        float edge = half - arch.Neck;
        void Face(in Facade g, float extra, bool dressed)
        {
            KitMaterial wall = order.Wall;
            uint tint = order.Tint;
            if (extra > 0.001f)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float a = s < 0 ? x0 - extra : x1, b = a + extra;
                    m.Quad(wall, tint, g.At(a, foot), g.At(b, foot), g.At(b, spring), g.At(a, spring));
                    m.Quad(wall, tint, g.At(a, spring), g.At(b, spring), g.At(b, top), g.At(a, top));
                }
            m.Quad(wall, tint, g.At(x0, foot), g.At(x0 + edge, foot), g.At(x0 + edge, spring), g.At(x0, spring));
            m.Quad(wall, tint, g.At(x1 - edge, foot), g.At(x1, foot), g.At(x1, spring), g.At(x1 - edge, spring));
            for (int i = 0; i < bays; i++)
            {
                float x = x0 + bay * (i + 0.5f);
                IberianSpandrels(m, g, x, half, top, dressed ? arch.Outer : arch.Inner, arch.Centre, wall, tint);
                if (dressed) IberianVoussoirs(m, g, x, arch, order, 0);
                if (order.Shaft > 0 || i == 0) continue;
                float p = x - half;
                m.Quad(wall, tint, g.At(p - edge, foot), g.At(p + edge, foot), g.At(p + edge, spring), g.At(p - edge, spring));
            }
        }
        Face(f, cheek, ring);
        // Seen from behind, the row runs the other way; it is the same either way round.
        if (!float.IsNaN(inner))
        {
            float mid = x0 + x1;
            Face(new Facade(f.At(mid, 0, -thick), -f.Right), inner, ring && (thick > 0.48f || o.Head == IberianHead.Lobed));
        }

        Facade face = f;
        uint shade = Times(o.Tint, 0.86f);
        void Reveal(Vector2 a, Vector2 b) => m.Quad(order.Wall, shade, face.At(a), face.At(b), face.At(b, -thick), face.At(a, -thick));
        for (int i = 0; i < bays; i++)
        {
            float x = x0 + bay * (i + 0.5f);
            for (int k = 0; k + 1 < arch.Inner.Length; k++)
                Reveal(arch.Inner[k] + new Vector2(x, 0), arch.Inner[k + 1] + new Vector2(x, 0));
            if (i == 0 || o.Shaft <= 0) Reveal(new(x - arch.Neck, spring), new(x - arch.Neck, foot));
            if (i == bays - 1 || o.Shaft <= 0) Reveal(new(x + arch.Neck, foot), new(x + arch.Neck, spring));
            // A scalloped arch starts a little inside of what it stands on.
            if (m.Near) Reveal(new(x + arch.Neck, spring), arch.Inner[0] + new Vector2(x, 0));
            if (m.Near) Reveal(arch.Inner[^1] + new Vector2(x, 0), new(x - arch.Neck, spring));
            if (i > 0 && o.Shaft > 0) IberianColumn(m, f, x - half, foot, spring, thick, edge, o);
        }
    }

    /// <summary>The ring of voussoirs, alternately pale and red, counted from the crown so that both sides match.</summary>
    private static void IberianVoussoirs(Mason m, in Facade g, float x, in IberianCurve arch, in IberianOrder o, float proud)
    {
        int n = arch.Inner.Length - 1;
        var at = new Vector2(x, 0);
        for (int i = 0; i < n; i++)
        {
            int from = i < n / 2 ? n / 2 - 1 - i : i - n / 2;
            // Each lobe of a scalloped arch is one stone.
            if (o.Head == IberianHead.Lobed && m.Near) from = (from + 1) / 3;
            m.Quad(o.Ring, from % 2 == 0 ? o.A : o.B, g.At(arch.Outer[i] + at, proud), g.At(arch.Outer[i + 1] + at, proud), g.At(arch.Inner[i + 1] + at, proud), g.At(arch.Inner[i] + at, proud));
        }
    }

    /// <summary>A slim column under the impost between two arches, in the middle of the wall's thickness.</summary>
    /// <param name="half">Half the width of the impost.</param>
    private static void IberianColumn(Mason m, in Facade f, float x, float foot, float spring, float thick, float half, in IberianOrder o)
    {
        Vector3 at = f.At(x, 0, -thick / 2);
        float turn = MathF.Atan2(f.Out.X, f.Out.Z), r = o.Shaft, slab = Math.Min(0.16f, r), cap = r * 2.3f;
        using var _ = m.At(at.X, at.Y, at.Z, turn);
        float under = spring - slab, neck = under - cap;
        // The impost block is a hair wider than what it carries.
        m.Block(o.Wall == KitMaterial.Brick ? KitMaterial.Ashlar : o.Wall, o.Wall == KitMaterial.Brick ? o.Marble : o.Tint, 0, under, 0, 2 * half + 0.03f, slab, thick + 0.03f, m.Near ? Sides.None : Sides.Top);
        if (m.Middle || o.Plain)
        {
            m.Block(KitMaterial.Plaster, o.Marble, 0, foot, 0, r * 1.8f, (r > 0.12f ? neck : under) - foot, r * 1.8f, Sides.Bottom | Sides.Top);
            if (r > 0.12f) m.Taper(KitMaterial.Plaster, o.Marble, 0, neck, 0, r * 1.8f, r * 1.8f, Math.Min(2 * half, r * 3.6f), Math.Min(thick, r * 3.6f), cap, false);
            return;
        }
        m.Block(KitMaterial.Plaster, Times(o.Marble, 0.92f), 0, foot, 0, r * 2.8f, r * 0.9f, r * 2.8f);
        m.Lathe(KitMaterial.Plaster, o.Marble, 0, 0, 8, [new(r, foot + r * 0.9f), new(r * 0.9f, neck)]);
        m.Taper(KitMaterial.Plaster, Times(o.Marble, 0.95f), 0, neck, 0, r * 1.9f, r * 1.9f, Math.Min(2 * half, r * 3.8f), Math.Min(thick, r * 3.8f), cap, false, true);
    }

    /// <summary>
    /// A door or a gate in a horseshoe arch, set in a rectangular frame (the alfiz) with a coloured field.
    /// </summary>
    /// <param name="W">Clear width between the jambs.</param>
    /// <param name="H">To the crown of the opening.</param>
    private readonly record struct IberianPortal(float X, float Y, float W, float H, Fill Fill, IberianOrder Order)
    {
        public float Depth { get; init; } = 0.5f;
        /// <summary>From the ring to the frame, and the width of the frame; 0 for no frame.</summary>
        public float Margin { get; init; } = 0.22f;
        public float Alfiz { get; init; } = 0.16f;
        public KitMaterial Field { get; init; } = KitMaterial.Plaster;
        public uint FieldTint { get; init; } = Rgb(0.80f, 0.42f, 0.30f);
        public uint Frame { get; init; } = White;
        public uint Leaf { get; init; } = Rgb(0.75f, 0.62f, 0.50f);

        private bool Horseshoe => Order.Head is IberianHead.Horseshoe or IberianHead.Keel;
        public float Radius => W / 2 / (Horseshoe ? MathF.Cos(IberianDroop) : 1);
        public float Reach => Radius + Order.Band;
        public float Spring => Y + H - Radius * ((Order.Head == IberianHead.Keel ? 1.304f : 1) + (Horseshoe ? MathF.Sin(IberianDroop) : 0));
        public float Half => Reach + Margin;
        public float Top => Spring + (Horseshoe ? MathF.Sin(IberianDroop) * Radius : 0) + Reach * (Order.Head == IberianHead.Keel ? 1.304f : 1) + Margin;
        /// <summary>What the wall leaves out for it, near by. Farther off it is painted on.</summary>
        public Opening Hole => new(X, Y, 2 * Half, Top - Y, Head.Flat, Fill.Open) { Frame = 0, Depth = 0 };
    }

    /// <summary>The holes a wall needs for its portals and twin windows at this level of detail.</summary>
    private static List<Opening> IberianHoles(Mason m, IEnumerable<Opening> plain, params Opening[] arches)
    {
        var holes = plain.ToList();
        if (m.Near) holes.AddRange(arches);
        return holes;
    }

    private static void IberianGate(Mason m, in Facade f, in IberianPortal p)
    {
        IberianOrder o = p.Order;
        if (p.Fill == Fill.Door) m.Anchor("door", f.At(p.X, p.Y, 0.02f), f.Out);
        float half = p.Half, top = p.Top, spring = p.Spring;
        if (!m.Near)
        {
            var flat = new IberianCurve(o, p.Reach, spring, 1, 2, false);
            float x = p.X, y = p.Y;
            void Shape(in Facade g, Vector2[] rim, float neck, KitMaterial material, uint tint, float proud)
            {
                var head = new Vector3[rim.Length];
                for (int i = 0; i < head.Length; i++) head[i] = g.At(rim[i].X + x, rim[i].Y, proud);
                m.Poly(material, tint, head);
                m.Quad(material, tint, g.At(x - neck, y, proud), g.At(x + neck, y, proud), g.At(x + neck, rim[0].Y, proud), g.At(x - neck, rim[0].Y, proud));
            }
            if (m.Middle)
            {
                m.Quad(p.Field, p.FieldTint, f.At(x - half, y, 0.012f), f.At(x + half, y, 0.012f), f.At(x + half, top, 0.012f), f.At(x - half, top, 0.012f));
                IberianVoussoirs(m, f, x, flat, o, 0.03f);
            }
            Shape(f, flat.Inner, flat.Neck, p.Fill == Fill.Door ? KitMaterial.Planks : KitMaterial.Plaster, p.Fill == Fill.Door ? Times(p.Leaf, 0.7f) : IberianDark, 0.045f);
            return;
        }
        var arch = new IberianCurve(o, p.Reach, spring, o.Steps.Low, o.Steps.High, true);
        IberianSpandrels(m, f, p.X, half, top, arch.Outer, arch.Centre, p.Field, p.FieldTint);
        IberianVoussoirs(m, f, p.X, arch, o, 0);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float a = s < 0 ? p.X - half : p.X + arch.Neck, b = s < 0 ? p.X - arch.Neck : p.X + half;
            m.Quad(o.Wall, o.Tint, f.At(a, p.Y), f.At(b, p.Y), f.At(b, spring), f.At(a, spring));
            // The impost the arch springs from.
            m.Slab(f, KitMaterial.Ashlar, p.Frame, a + (s < 0 ? 0.02f : -0.05f), b + (s < 0 ? 0.05f : -0.02f), spring - 0.16f, spring, 0.07f, default, -p.Depth + 0.05f);
        }
        uint shade = Times(o.Tint, 0.82f);
        Facade face = f;
        KitMaterial jamb = o.Wall;
        void Reveal(Vector2 a, Vector2 b, float depth) => m.Quad(jamb, shade, face.At(a), face.At(b), face.At(b, -depth), face.At(a, -depth));
        for (int k = 0; k + 1 < arch.Inner.Length; k++) Reveal(arch.Inner[k] + new Vector2(p.X, 0), arch.Inner[k + 1] + new Vector2(p.X, 0), p.Depth);
        Reveal(new(p.X + arch.Neck, p.Y), new(p.X + arch.Neck, spring), p.Depth);
        Reveal(new(p.X - arch.Neck, spring), new(p.X - arch.Neck, p.Y), p.Depth);
        // The threshold of a door that is not at the ground.
        if (p.Y > 0.1f) Reveal(new(p.X - arch.Neck, p.Y), new(p.X + arch.Neck, p.Y), p.Depth);
        if (p.Fill != Fill.Open)
        {
            // The leaves are wider than the opening, and the wall hides what is too much.
            float r = p.Radius + 0.02f, crown = p.Y + p.H + 0.02f, z = -p.Depth;
            KitMaterial leaf = p.Fill switch { Fill.Door => KitMaterial.Planks, Fill.Glass => KitMaterial.Glass, _ => KitMaterial.Plaster };
            m.Quad(leaf, p.Fill == Fill.Dark ? IberianDark : p.Leaf, f.At(p.X - r, p.Y, z), f.At(p.X + r, p.Y, z), f.At(p.X + r, crown, z), f.At(p.X - r, crown, z));
            if (p.Fill == Fill.Door)
            {
                uint iron = Rgb(0.9f, 0.85f, 0.8f);
                foreach (float t in (ReadOnlySpan<float>)[0.2f, 0.62f])
                    m.Quad(KitMaterial.Iron, iron, f.At(p.X - arch.Neck, p.Y + p.H * t, z + 0.02f), f.At(p.X + arch.Neck, p.Y + p.H * t, z + 0.02f), f.At(p.X + arch.Neck, p.Y + p.H * t + 0.1f, z + 0.02f), f.At(p.X - arch.Neck, p.Y + p.H * t + 0.1f, z + 0.02f), f.Right);
                m.Quad(KitMaterial.Iron, IberianDark, f.At(p.X - 0.02f, p.Y, z + 0.03f), f.At(p.X + 0.02f, p.Y, z + 0.03f), f.At(p.X + 0.02f, crown, z + 0.03f), f.At(p.X - 0.02f, crown, z + 0.03f));
            }
        }
        if (p.Alfiz <= 0) return;
        // The frame starts at the imposts, as they always do, and turns the corner above.
        float w = p.Alfiz, y0 = Math.Max(p.Y, spring);
        m.Slab(f, KitMaterial.Ashlar, p.Frame, p.X - half, p.X - half + w, y0, top - w, 0.08f);
        m.Slab(f, KitMaterial.Ashlar, p.Frame, p.X + half - w, p.X + half, y0, top - w, 0.08f);
        m.Slab(f, KitMaterial.Ashlar, p.Frame, p.X - half, p.X + half, top - w, top, 0.10f);
    }

    /// <summary>
    /// The window of the country: two small arches on one slim column (ajimez). Cut near by, painted
    /// farther off. The hole for it is <see cref="IberianPane"/>.
    /// </summary>
    /// <param name="fine">With voussoirs and a turned column, for windows people get near to.</param>
    private static void IberianTwin(Mason m, in Facade f, float x, float y, float w, float h, in IberianOrder o, int bays = 2, bool fine = true)
    {
        m.Anchor("window", f.At(x, y + h / 2, 0.02f), f.Out);
        if (m.Far) return;
        float spring = y + Math.Max(h * 0.5f, h - w / bays * 0.75f), a = x - w / 2;
        if (m.Middle)
        {
            for (int i = 0; i < bays; i++)
            {
                float l = a + w * i / bays + 0.08f, r = a + w * (i + 1) / bays - 0.08f, c = (l + r) / 2, top = y + h - 0.12f;
                m.Poly(KitMaterial.Glass, Rgb(0.6f, 0.6f, 0.6f), [f.At(l, y, 0.035f), f.At(r, y, 0.035f), f.At(r, spring, 0.035f), f.At(c, top, 0.035f), f.At(l, spring, 0.035f)]);
            }
            return;
        }
        const float deep = 0.26f;
        IberianArcade(m, f, a, x + w / 2, y, spring, y + h, bays, deep, o with { Shaft = Math.Min(0.075f, w * 0.05f), Band = fine ? Math.Min(o.Band, w * 0.055f) : 0, Steps = (1, fine ? 3 : 2), Plain = !fine });
        m.Quad(KitMaterial.Glass, White, f.At(a, y, -deep), f.At(x + w / 2, y, -deep), f.At(x + w / 2, y + h, -deep), f.At(a, y + h, -deep));
        m.Quad(KitMaterial.Ashlar, o.Marble, f.At(a, y), f.At(x + w / 2, y), f.At(x + w / 2, y, -deep), f.At(a, y, -deep));
        m.Slab(f, KitMaterial.Ashlar, o.Marble, a - 0.12f, x + w / 2 + 0.12f, y - 0.14f, y - 0.004f, 0.10f);
    }

    private static Opening IberianPane(float x, float y, float w, float h) => new(x, y, w, h, Head.Flat, Fill.Open) { Frame = 0, Depth = 0 };

    // ---- Roofs ------------------------------------------------------------------------------------

    /// <summary>
    /// The cover tiles on a slope, laid as half pipes from ridge to eave. They are what makes a roof of
    /// the south; the photograph of flat tiles under them passes for the pans.
    /// </summary>
    /// <param name="a">Left end of the eave seen from outside, then its right end, the right and the left end of the top.</param>
    /// <param name="tile">Glazed or bleached tiles are of another stuff than their pans, and are what gives the roof its colour across a square too.</param>
    private static void IberianPipes(Mason m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint tint, float pitch, KitMaterial tile = KitMaterial.RoofTile)
    {
        if (m.Far || (m.Middle && tile == KitMaterial.RoofTile)) return;
        if (m.Middle) pitch *= 3;
        Vector3 e = Vector3.Normalize(b - a), n = Vector3.Normalize(Vector3.Cross(b - a, (c + d) / 2 - a)), g = Vector3.Cross(n, e);
        float along = Vector3.Distance(a, b), high = Vector3.Dot(d - a, g), xd = Vector3.Dot(d - a, e), xc = Vector3.Dot(c - a, e);
        float from = Math.Min(0, xd), to = Math.Max(along, xc);
        int count = Math.Max(1, (int)MathF.Round((to - from) / pitch));
        float step = (to - from) / count, wing = Math.Min(step * 0.27f, 0.15f), up = wing * 0.7f;
        for (int i = 0; i < count; i++)
        {
            float x = from + step * (i + 0.5f), low = 0, top = high;
            if (x < 0) low = high * x / xd;
            else if (x > along) low = high * (x - along) / (xc - along);
            if (x < xd) top = high * x / xd;
            else if (x > xc) top = high * (along - x) / (along - xc);
            if (top - low < 0.5f) continue;
            Vector3 p = a + e * x + g * low, q = a + e * x + g * (top - 0.02f), s = e * wing, r = n * up;
            uint shade = Times(tint, (float)m.Trim.Range(0.80, 1.0));
            m.Quad(tile, shade, p + s, q + s, q + r, p + r, g);
            m.Quad(tile, shade, q - s, p - s, p + r, q + r, g);
            m.Poly(tile, Times(shade, 0.6f), [p - s, p + s, p + r]);
        }
    }

    /// <summary>A roof with four low slopes over the rectangle, its ridge along the longer side.</summary>
    private static void IberianHip(Mason m, float x0, float x1, float z0, float z1, float wallTop, float rise, float eave, uint tint, float pitch = 0.6f)
    {
        bool turned = x1 - x0 > z1 - z0;
        using var _ = m.At((x0 + x1) / 2, 0, (z0 + z1) / 2, turned ? QuarterTurn : 0);
        float sx = turned ? z1 - z0 : x1 - x0, sz = turned ? x1 - x0 : z1 - z0;
        const float thick = 0.13f;
        m.Hip(KitMaterial.RoofTile, tint, sx, sz, wallTop, rise, eave, thick);
        float hx = sx / 2, hz = sz / 2, foot = wallTop - eave * rise / hx * 0.6f + thick, peak = wallTop + rise + thick, ridge = Math.Max(0, hz - hx);
        Vector3 C(int x, int z) => new(x * (hx + eave), foot, z * (hz + eave));
        Vector3 R(int z) => new(0, peak, z * ridge);
        IberianPipes(m, C(1, 1), C(1, -1), R(-1), R(1), tint, pitch);
        IberianPipes(m, C(-1, -1), C(-1, 1), R(1), R(-1), tint, pitch);
        IberianPipes(m, C(-1, 1), C(1, 1), R(1), R(1), tint, pitch);
        IberianPipes(m, C(1, -1), C(-1, -1), R(-1), R(-1), tint, pitch);
    }

    /// <summary>A plain ridged roof with its cover tiles. The ridge runs along local z.</summary>
    private static void IberianSaddle(Mason m, in RoofPlan r, float pitch = 0.45f)
    {
        m.Roof(r);
        float half = r.Span / 2, slope = r.Rise / half, lift = r.Thick * MathF.Sqrt(1 + slope * slope);
        bool flush = r.Eave < 0.05f;
        float seat = flush ? 0.03f : 0.01f;
        float foot = r.WallTop - r.Eave * slope + lift - seat, top = r.WallTop + r.Rise + lift - seat, reach = half + r.Eave;
        float a = r.Back - r.VergeBack, b = r.Front + r.VergeFront;
        IberianPipes(m, new(reach, foot, b), new(reach, foot, a), new(0, top, a), new(0, top, b), r.Tint, pitch);
        IberianPipes(m, new(-reach, foot, a), new(-reach, foot, b), new(0, top, b), new(0, top, a), r.Tint, pitch);
        // The ridge tiles close the upper ends of the others.
        if (m.Near) m.Beam(KitMaterial.RoofTile, Times(r.Tint, 0.85f), new(0, top + 0.03f, a + 0.02f), new(0, top + 0.03f, b - 0.02f), 0.26f, 0.17f);
    }

    /// <summary>
    /// A roof that falls one way, away from the wall behind it: over a gallery or an aisle. The facade is
    /// that wall, seen from the side the roof is on.
    /// </summary>
    /// <param name="run">How far the roof reaches from the wall, overhang included.</param>
    /// <param name="left">How far the lower corner is moved along, for a mitre with the next roof; positive to the right.</param>
    private static void IberianLean(Mason m, in Facade f, float x0, float x1, float high, float low, float run, uint tint, float pitch = 0.6f, float left = 0, float right = 0, bool ends = true)
    {
        const float thick = 0.12f;
        Vector3 a = f.At(x0 + left, low, run), b = f.At(x1 + right, low, run), c = f.At(x1, high), d = f.At(x0, high), t = new(0, thick, 0);
        Vector3 grain = f.At(0, high) - f.At(0, low, run);
        m.Quad(KitMaterial.RoofTile, tint, a + t, b + t, c + t, d + t, grain);
        m.Quad(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), d, c, b, a, grain);
        m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), a, b, b + t, a + t);
        if (ends)
        {
            m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), b, c, c + t, b + t);
            m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), d, a, a + t, d + t);
            if (!m.Far) m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), c, d, d + t, c + t);
        }
        IberianPipes(m, a + t, b + t, c + t, d + t, tint, pitch);
    }

    /// <summary>
    /// The roof over four wings round a court: eight slopes that meet in one ridge all the way round.
    /// </summary>
    /// <param name="o">Outer walls: x0, z0, x1, z1.</param>
    /// <param name="i">Walls to the court, in the same order.</param>
    /// <param name="outside">The overhang on the outer side, where a parapet leaves room for none; negative for the same as inside.</param>
    /// <param name="party">The same to the left and to the right, where there may be neighbours.</param>
    private static void IberianRing(Mason m, Vector4 o, Vector4 i, float wallTop, float rise, float eave, uint tint, float pitch = 0.8f, float outside = -1, float party = -1)
    {
        const float thick = 0.13f;
        float foot = wallTop - eave * 0.35f, peak = wallTop + rise, beyond = outside < 0 ? eave : outside;
        Vector4 grow = new(-1, -1, 1, 1), outer = o + grow * new Vector4(party < 0 ? beyond : party, beyond, party < 0 ? beyond : party, beyond), inner = i - grow * eave, mid = (o + i) / 2;
        static Vector2 At(Vector4 r, int k) => (k & 3) switch { 0 => new(r.X, r.W), 1 => new(r.Z, r.W), 2 => new(r.Z, r.Y), _ => new(r.X, r.Y) };
        static Vector3 Up(Vector2 p, float y) => new(p.X, y, p.Y);
        for (int k = 0; k < 4; k++)
        {
            // k counts the sides from the front, to the right seen from outside.
            Vector3 a = Up(At(outer, k), foot + thick), b = Up(At(outer, k + 1), foot + thick), c = Up(At(mid, k + 1), peak + thick), d = Up(At(mid, k), peak + thick);
            Vector3 grain = Vector3.Cross(Vector3.Cross(b - a, d - a), b - a);
            m.Quad(KitMaterial.RoofTile, tint, a, b, c, d, grain);
            Vector3 e = Up(At(inner, k + 1), foot + thick), g = Up(At(inner, k), foot + thick);
            Vector3 back = Vector3.Cross(Vector3.Cross(g - e, c - e), g - e);
            m.Quad(KitMaterial.RoofTile, tint, e, g, d, c, back);
            Vector3 t = new(0, -thick, 0);
            m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), a + t, b + t, b, a);
            m.Quad(KitMaterial.RoofTile, Times(tint, 0.6f), e + t, g + t, g, e);
            IberianPipes(m, a, b, c, d, tint, pitch);
            IberianPipes(m, e, g, d, c, tint, pitch);
            // The boards under both eaves; what lies between them is inside the walls.
            Vector3 wa = Up(At(o, k), foot), wb = Up(At(o, k + 1), foot), wc = Up(At(i, k + 1), foot), wd = Up(At(i, k), foot);
            uint under = Rgb(0.62f, 0.56f, 0.5f);
            m.Quad(KitMaterial.Planks, under, wa, wb, b + t, a + t);
            m.Quad(KitMaterial.Planks, under, wc, wd, g + t, e + t);
            if (!m.Near) continue;
            Vector3 lift = new(0, 0.02f, 0);
            m.Beam(KitMaterial.RoofTile, Times(tint, 0.85f), a + lift, d + lift, 0.24f, 0.14f);
            Vector3 along = Vector3.Normalize(c - d) * 0.131f;
            m.Beam(KitMaterial.RoofTile, Times(tint, 0.85f), d + lift + along, c + lift - along, 0.26f, 0.16f);
        }
    }

    // ---- What stands on walls -----------------------------------------------------------------------

    /// <summary>
    /// A breastwork with pointed merlons, the crown of every wall in the south. Its ends are half merlons
    /// that a neighbour completes, or with <paramref name="corner"/> whole ones that two sides share.
    /// </summary>
    /// <param name="corner">0 for a stretch of wall; 1 for a side that has the corner merlons, 2 for one that leaves them to its neighbours.</param>
    private static void IberianMerlons(Mason m, in Facade f, float x0, float x1, float y, float thick, KitMaterial wall, uint tint, uint cap,
                                       float breast = Breast, float merlon = Merlon, float pitch = 1.5f, int corner = 0, bool ends = true)
    {
        float length = x1 - x0, inset = corner == 2 ? thick : 0, a0 = x0 + inset, b0 = x1 - inset;
        float high = m.Far ? y + breast + merlon * 0.35f : y + breast;
        m.Quad(wall, tint, f.At(a0, y), f.At(b0, y), f.At(b0, high), f.At(a0, high));
        m.Quad(wall, Times(tint, 0.92f), f.At(b0, y, -thick), f.At(a0, y, -thick), f.At(a0, high, -thick), f.At(b0, high, -thick));
        m.Quad(m.Near ? KitMaterial.Ashlar : wall, m.Near ? cap : tint, f.At(a0, high), f.At(b0, high), f.At(b0, high, -thick), f.At(a0, high, -thick));
        if (ends && corner != 2)
        {
            m.Quad(wall, tint, f.At(b0, y), f.At(b0, y, -thick), f.At(b0, high, -thick), f.At(b0, high));
            m.Quad(wall, tint, f.At(a0, y, -thick), f.At(a0, y), f.At(a0, high), f.At(a0, high, -thick));
        }
        if (m.Far) return;
        if (m.Middle) pitch *= 1.6f;
        float wide = Math.Max(pitch * 0.56f, corner > 0 ? thick : 0), shaft = merlon * 0.62f;
        float first = corner == 0 ? x0 : x0 + wide / 2, last = corner == 0 ? x1 : x1 - wide / 2;
        int count = Math.Max(1, (int)MathF.Round((last - first) / pitch));
        for (int i = 0; i <= count; i++)
        {
            if (corner == 2 && (i == 0 || i == count)) continue;
            float x = first + (last - first) * i / count, a = Math.Max(x - wide / 2, x0), b = Math.Min(x + wide / 2, x1);
            float mid = high + shaft, top = y + breast + merlon, d = -thick;
            if (m.Middle)
            {
                // A spike as tall as the point is all that is left of it at that distance.
                Vector3 tip = f.At(x, top + 0.1f, d / 2);
                m.Poly(wall, tint, [f.At(a, high), f.At(b, high), tip]);
                m.Poly(wall, tint, [f.At(b, high, d), f.At(a, high, d), tip]);
                m.Poly(wall, tint, [f.At(b, high), f.At(b, high, d), tip]);
                m.Poly(wall, tint, [f.At(a, high, d), f.At(a, high), tip]);
                continue;
            }
            m.Quad(wall, tint, f.At(a, high), f.At(b, high), f.At(b, mid), f.At(a, mid));
            m.Quad(wall, Times(tint, 0.92f), f.At(b, high, d), f.At(a, high, d), f.At(a, mid, d), f.At(b, mid, d));
            m.Quad(wall, tint, f.At(b, high), f.At(b, high, d), f.At(b, mid, d), f.At(b, mid));
            m.Quad(wall, tint, f.At(a, high, d), f.At(a, high), f.At(a, mid), f.At(a, mid, d));
            // A half merlon has its point over its end.
            Vector3 point = f.At(x, top, d / 2);
            m.Poly(wall, cap, [f.At(a, mid), f.At(b, mid), point]);
            m.Poly(wall, cap, [f.At(b, mid, d), f.At(a, mid, d), point]);
            m.Poly(wall, cap, [f.At(b, mid), f.At(b, mid, d), point]);
            m.Poly(wall, cap, [f.At(a, mid, d), f.At(a, mid), point]);
        }
    }

    /// <summary>The same round the top of a rectangle, with the floor inside it.</summary>
    /// <param name="horns">Draw the corner merlons on the far model too, because they make the outline.</param>
    private static void IberianCrown(Mason m, float x0, float x1, float z0, float z1, float y, float thick, KitMaterial wall, uint tint, uint cap,
                                     float breast = 0.9f, float merlon = 1.0f, float pitch = 1.4f, bool horns = false)
    {
        for (int s = 0; s < 4; s++)
        {
            float wide = s % 2 == 0 ? x1 - x0 : z1 - z0;
            IberianMerlons(m, Facade.Around(s, x0, x1, z0, z1), -wide / 2, wide / 2, y, thick, wall, tint, cap, breast, merlon, pitch, s % 2 == 0 ? 1 : 2);
        }
        float t = thick;
        m.Quad(KitMaterial.Brick, Rgb(0.9f, 0.85f, 0.8f), new(x0 + t, y + 0.06f, z1 - t), new(x1 - t, y + 0.06f, z1 - t), new(x1 - t, y + 0.06f, z0 + t), new(x0 + t, y + 0.06f, z0 + t));
        if (!m.Far || !horns) return;
        float w = Math.Min(x1 - x0, z1 - z0) * 0.2f, foot = y + breast + merlon * 0.35f;
        foreach (float x in (ReadOnlySpan<float>)[x0 + w / 2, x1 - w / 2])
            foreach (float z in (ReadOnlySpan<float>)[z0 + w / 2, z1 - w / 2])
                m.Taper(wall, tint, x, foot, z, w, w, 0, 0, merlon * 1.3f, false);
    }

    /// <summary>The crown of a round tower: a ring of pointed merlons on a moulding, and its floor.</summary>
    /// <param name="around">Sides of the shaft it stands on, when that was turned to have faces to the front and the sides; 0 for a plain round one.</param>
    private static void IberianRoundCrown(Mason m, float x, float z, float r, float y, float thick, int count, KitMaterial wall, uint tint, uint cap, float breast = 0.9f, float merlon = 1.0f, int around = 0)
    {
        int sides = around > 0 ? around : m.Pick(16, 12, 8);
        float phase = around > 0 ? 0.5f : 0, face = MathF.Tau / sides;
        bool round = sides > 8;
        if (m.Far)
        {
            float lid = y + breast + merlon * 0.35f;
            m.Lathe(wall, tint, x, z, sides, [new(r, y), new(r, lid), new(0.05f, lid)], round, phase);
            return;
        }
        if (m.Middle && sides < 8) m.Lathe(wall, tint, x, z, sides, [new(r, y), new(r, y + breast), new(0.05f, y + breast)], round, phase);
        else
        {
            m.Lathe(wall, tint, x, z, sides, [new(r, y), new(r, y + breast), new(r - thick, y + breast), new(r - thick, y + 0.05f)], round, phase);
            m.Lathe(KitMaterial.Brick, Rgb(0.9f, 0.85f, 0.8f), x, z, sides, [new(r - thick, y + 0.05f), new(0.05f, y + 0.06f)], round, phase);
        }
        if (m.Middle) count = count > 9 ? count / 2 : count * 2 / 3;
        float wide = MathF.Tau * r / count * 0.56f, shaft = merlon * 0.6f;
        for (int i = 0; i < count; i++)
        {
            // Farther out over a corner than over the middle of a face.
            float a = MathF.Tau * i / count, off = a / face - phase + 0.5f, mid = (r - thick / 2) * MathF.Cos(face / 2) / MathF.Cos((off - MathF.Floor(off) - 0.5f) * face);
            if (around == 0) mid = (r - thick / 2) * MathF.Cos(face / 2);
            using var _ = m.At(x + MathF.Sin(a) * mid, y + breast - 0.02f, z + MathF.Cos(a) * mid, a);
            if (m.Middle)
            {
                m.Taper(wall, tint, 0, 0, 0, Math.Min(wide, 1.2f), thick, 0, 0, merlon + 0.1f, false, true);
                continue;
            }
            // Straight blocks on a curve stick out at their corners, so they have an underside.
            m.Block(wall, tint, 0, 0, 0, wide, shaft, thick, Sides.Top);
            m.Taper(wall, cap, 0, shaft, 0, wide, thick, 0, 0, merlon - shaft, false);
        }
    }

    /// <summary>The wall of a court seen from inside it: 0 the one towards the street, then to the right of whoever comes in from there.</summary>
    /// <param name="c">The court: x0, z0, x1, z1.</param>
    private static (Facade Face, float Width) IberianInside(int side, Vector4 c, float y = 0)
    {
        Facade f = Facade.Around(side, c.X, c.Z, c.Y, c.W, y);
        return (new Facade(f.Origin, -f.Right), side % 2 == 0 ? c.Z - c.X : c.W - c.Y);
    }

    /// <summary>
    /// One floor of galleries round a court: arches to the court, a wall with doors behind them, and
    /// the ceiling. On the far model a wall with shadows.
    /// </summary>
    /// <param name="all">On all four sides; otherwise only on those towards the street and away from it.</param>
    /// <param name="bay">About how wide a bay is; each side takes the nearest that divides it.</param>
    /// <param name="o">Arches on plain columns are for floors nobody gets to: they have no back.</param>
    private static void IberianGalleries(Mason m, Vector4 c, float y, float spring, float top, float deep, bool all, float bay, float thick, in IberianOrder o, uint oak, uint door, float rail = 0)
    {
        for (int s = 0; s < 4; s++)
        {
            if (!all && s % 2 == 1) continue;
            var (f, wide) = IberianInside(s, c);
            float half = wide / 2, reach = all ? half + deep : half;
            int bays = Math.Max(1, (int)MathF.Round(wide / (m.Middle ? bay * 1.25f : bay)));
            IberianArcade(m, f, -half, half, y + rail, spring, top, bays, thick, o, 0, m.Middle || o.Plain ? float.NaN : all ? thick : 0);
            if (rail > 0) m.Quad(o.Wall, o.Tint, f.At(-half, y), f.At(half, y), f.At(half, y + rail), f.At(-half, y + rail));
            if (m.Far || (m.Middle && o.Painted)) continue;
            uint dim = Times(o.Tint, 0.9f);
            if (rail > 0)
            {
                float end = s % 2 == 0 ? half : half - 0.05f;
                m.Slab(f, KitMaterial.Ashlar, o.Marble, -end, end, y + rail - 0.09f, y + rail + 0.03f, 0.05f, default, -thick - 0.03f);
                float back = all ? half + thick : half;
                m.Quad(o.Wall, dim, f.At(back, y, -thick), f.At(-back, y, -thick), f.At(-back, y + rail, -thick), f.At(back, y + rail, -thick));
            }
            var rear = new Facade(f.At(0, 0, -deep), f.Right);
            var foot = new Vector2(-reach, y);
            m.Quad(o.Wall, dim, rear.At(foot), rear.At(reach, y), rear.At(reach, top), rear.At(-reach, top));
            Facade t = f;
            Vector3 P(float x, float z) => t.At(x, top - 0.02f, z);
            m.Quad(KitMaterial.Planks, Times(oak, 0.9f), P(-reach, -deep), P(reach, -deep), P(all ? half + thick : half, -thick), P(all ? -half - thick : -half, -thick), f.Right);
            if (!all)
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Where a gallery ends against the wing beside it.
                    Vector3 a = f.At(e * half, y, e < 0 ? -thick : -deep), b = f.At(e * half, y, e < 0 ? -deep : -thick), up = Vector3.UnitY * (top - y);
                    m.Quad(o.Wall, dim, a, b, b + up, a + up);
                }
            int doors = Math.Max(1, bays / 3);
            for (int i = 0; i < doors; i++) IberianDoorway(m, rear, wide * ((i + 0.5f) / doors - 0.5f), y, 1.3f, Math.Min(2.7f, (top - y) * 0.66f), o, door);
        }
    }

    /// <summary>A door of a room off a court, painted on: nobody passes there.</summary>
    private static void IberianDoorway(Mason m, in Facade f, float x, float y, float w, float h, in IberianOrder o, uint door)
    {
        if (m.Far) return;
        float a = w / 2, b = a + 0.28f;
        if (m.Near) m.Quad(o.Ring, o.A, f.At(x - b, y, 0.02f), f.At(x + b, y, 0.02f), f.At(x + b, y + h + 0.3f, 0.02f), f.At(x - b, y + h + 0.3f, 0.02f));
        m.Poly(KitMaterial.Planks, door, [f.At(x - a, y, 0.04f), f.At(x + a, y, 0.04f), f.At(x + a, y + h * 0.78f, 0.04f), f.At(x + a * 0.6f, y + h * 0.94f, 0.04f), f.At(x, y + h, 0.04f), f.At(x - a * 0.6f, y + h * 0.94f, 0.04f), f.At(x - a, y + h * 0.78f, 0.04f)]);
    }

    /// <summary>The holes the scaffolding left in a wall of rammed earth, row above row. Near only.</summary>
    private static void IberianPutlogs(Mason m, in Facade f, float x0, float x1, float y0, float y1)
    {
        if (!m.Near) return;
        int across = Math.Max(1, (int)((x1 - x0) / 2.6f)), up = Math.Max(1, (int)((y1 - y0) / 1.7f));
        for (int j = 0; j < up; j++)
            for (int i = 0; i < across; i++)
            {
                float x = x0 + (x1 - x0) * (i + (j % 2 == 0 ? 0.35f : 0.65f)) / across, y = y0 + (y1 - y0) * (j + 0.5f) / up;
                m.Quad(KitMaterial.Plaster, Rgb(0.30f, 0.21f, 0.16f), f.At(x - 0.07f, y - 0.07f, 0.005f), f.At(x + 0.07f, y - 0.07f, 0.005f), f.At(x + 0.07f, y + 0.07f, 0.005f), f.At(x - 0.07f, y + 0.07f, 0.005f));
            }
    }

    /// <summary>A moulding round a rectangle that stands out on all sides. It is a slab right through, so it is a floor as well.</summary>
    private static void IberianCornice(Mason m, float x0, float x1, float z0, float z1, float y, float reach, float h, uint tint, KitMaterial material = KitMaterial.Ashlar) =>
        m.Box(material, tint, new(x0 - reach, y, z0 - reach), new(x1 + reach, y + h, z1 + reach), Sides.None);

    /// <summary>
    /// A net of brick or stucco ribs laid over a panel in lozenges (sebka).
    /// </summary>
    /// <param name="across">Lozenges side by side.</param>
    /// <param name="flat">Without the sides of the ribs, where there are many of them.</param>
    private static void IberianNet(Mason m, in Facade f, float x0, float x1, float y0, float y1, int across, float width, KitMaterial material, uint tint, bool flat = true)
    {
        if (m.Far) return;
        float a = (x1 - x0) / across, tall = a * 1.45f;
        int up = Math.Max(1, (int)MathF.Round((y1 - y0) / tall));
        float b = (y1 - y0) / up;
        for (int k = 1 - up; k < across; k++)
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                // One line of the net, from where it enters the panel to where it leaves it.
                float u0 = Math.Max(0, k), u1 = Math.Min(across, k + up);
                float xa = x0 + a * u0, xb = x0 + a * u1, ya = y0 + b * (u0 - k), yb = y0 + b * (u1 - k);
                if (s < 0) (xa, xb) = (x0 + x1 - xa, x0 + x1 - xb);
                if (!flat) { m.Bar(f, tint, xa, ya, xb, yb, width, s > 0 ? 0.09f : 0.075f, false, material); continue; }
                Vector2 way = Vector2.Normalize(new(xb - xa, yb - ya)), slant = new Vector2(-way.Y, way.X) * (width / 2), p = new(xa, ya), q = new(xb, yb);
                float proud = (s > 0 ? 0.022f : 0.016f) * (m.Near ? 1 : 1.8f);
                m.Quad(material, tint, f.At(p - slant, proud), f.At(q - slant, proud), f.At(q + slant, proud), f.At(p + slant, proud));
            }
    }

    /// <summary>A flat frame of four bars round a panel.</summary>
    private static void IberianFrame(Mason m, in Facade f, float x0, float x1, float y0, float y1, float width, KitMaterial material, uint tint)
    {
        if (m.Far) return;
        float h = width / 2;
        m.Bar(f, tint, x0 - h, y0, x1 + h, y0, width, 0.11f, true, material);
        m.Bar(f, tint, x0 - h, y1, x1 + h, y1, width, 0.11f, true, material);
        m.Bar(f, tint, x0, y0 + h, x0, y1 - h, width, 0.11f, false, material);
        m.Bar(f, tint, x1, y0 + h, x1, y1 - h, width, 0.11f, false, material);
    }

    /// <summary>
    /// The open stage of a bell tower: arches on all four sides that one sees the sky through, and a bell.
    /// It stands on a floor its caller has drawn.
    /// </summary>
    private static void IberianBelfry(Mason m, float x, float z, float half, float y, float h, int bays, float thick, in IberianOrder o, bool bell = true)
    {
        for (int s = 0; s < 4; s++)
        {
            float cheek = thick + 0.12f;
            IberianArcade(m, Facade.Around(s, x - half, x + half, z - half, z + half), -half + cheek, half - cheek, y, y + h * 0.56f, y + h, bays, thick, o, cheek, cheek - thick);
        }
        if (m.Far) return;
        float r = half - thick;
        // Boards carry the bells; over a fire there is a vault.
        m.Quad(bell ? KitMaterial.Planks : KitMaterial.Plaster, Rgb(0.7f, 0.62f, 0.55f), new(x - r, y + h - 0.02f, z - r), new(x + r, y + h - 0.02f, z - r), new(x + r, y + h - 0.02f, z + r), new(x - r, y + h - 0.02f, z + r));
        if (!bell) return;
        float wide = Math.Min(0.62f, half * 0.26f), lip = y + h * 0.34f;
        uint bronze = Rgb(0.80f, 0.66f, 0.38f);
        m.Lathe(KitMaterial.Plaster, Times(bronze, 0.7f), x, z, m.Pick(10, 6, 4), [new(wide * 0.8f, lip + 0.02f), new(wide, lip), new(wide * 0.62f, lip + wide * 0.9f), new(wide * 0.5f, lip + wide * 1.5f), new(0.02f, lip + wide * 1.8f)]);
        if (m.Near) m.Block(KitMaterial.Timber, White, x, lip + wide * 1.6f, z, 2 * r, 0.2f, 0.22f, Sides.None, Vector3.UnitX);
    }

    /// <summary>A half-orange dome on an eight-sided drum, with a ball on top. Gilded, tiled or scaled.</summary>
    /// <param name="point">How much taller than half round.</param>
    /// <param name="plain">Its lantern is there for the steam: low, dark, and without gold.</param>
    private static void IberianDome(Mason m, float x, float z, float r, float y, float drum, KitMaterial wall, uint tint, KitMaterial cover, uint coat, uint dressed, float point = 1.05f, bool lantern = false, bool plain = false)
    {
        int sides = 8;
        m.Lathe(wall, tint, x, z, sides, [new(r, y), new(r, y + drum)], false, 0.5f);
        float foot = y + drum, over = r + 0.18f;
        if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, x, z, sides, [new(r, foot - 0.3f), new(over, foot - 0.12f), new(over, foot + 0.1f), new(r * 0.98f, foot + 0.12f)], false, 0.5f);
        int steps = m.Pick(6, 4, 2);
        var cap = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float a = QuarterTurn * i / steps;
            cap[i] = new(Math.Max(0.02f, r * (m.Far ? 1 : 0.98f) * MathF.Cos(a)), foot + (m.Far ? 0 : 0.08f) + r * point * MathF.Sin(a));
        }
        m.Lathe(cover, coat, x, z, sides, cap, false, 0.5f);
        float crown = foot + r * point;
        if (m.Near)
        {
            // Ribs down the corners between the eight sails.
            for (int k = 0; k < sides; k++)
            {
                float t = MathF.Tau * (k + 0.5f) / sides;
                Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                for (int i = 0; i + 1 < steps; i++)
                    m.Beam(cover, Times(coat, 0.8f), new Vector3(x, cap[i].Y, z) + way * cap[i].X, new Vector3(x, cap[i + 1].Y, z) + way * cap[i + 1].X, r * (i % 2 == 0 ? 0.07f : 0.063f), r * 0.06f, plain || !lantern && i % 2 == 0, way);
            }
        }
        if (!m.Far)
            for (int k = 0; k < sides; k++)
            {
                // A small round-headed light in every side of the drum.
                if (m.Middle && k % 2 == 1) continue;
                float t = MathF.Tau * k / sides, flat = r * MathF.Cos(MathF.PI / sides);
                Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                var f = new Facade(new Vector3(x, y, z) + way * flat, new(way.Z, 0, -way.X));
                float w = r * 0.15f, h = drum * 0.72f, l = drum * 0.2f, near = plain ? 0.005f : 0.012f, pane = plain ? 0.012f : 0.03f;
                if (m.Near) m.Poly(KitMaterial.Ashlar, dressed, [f.At(-w - 0.12f, l - 0.1f, near), f.At(w + 0.12f, l - 0.1f, near), f.At(w + 0.12f, h - w, near), f.At(0, h + 0.14f, near), f.At(-w - 0.12f, h - w, near)]);
                m.Poly(KitMaterial.Glass, White, [f.At(-w, l, pane), f.At(w, l, pane), f.At(w, h - w, pane), f.At(0, h, pane), f.At(-w, h - w, pane)]);
            }
        if (lantern)
        {
            float q = r * 0.24f, hq = r * (plain ? 0.3f : 0.55f);
            m.Lathe(KitMaterial.Ashlar, dressed, x, z, m.Pick(8, 6, 4), [new(q, crown - q * 0.4f), new(q, crown + hq), new(q * 1.25f, crown + hq + 0.05f), new(0.03f, crown + hq + q * 1.5f)], false, 0.5f);
            if (plain && m.Near)
                for (int k = 0; k < 8; k++)
                {
                    float t = MathF.Tau * k / 8, flat = q * MathF.Cos(MathF.PI / 8);
                    Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                    var f = new Facade(new Vector3(x, crown, z) + way * flat, new(way.Z, 0, -way.X));
                    m.Quad(KitMaterial.Plaster, IberianDark, f.At(-q * 0.22f, hq * 0.25f, 0.012f), f.At(q * 0.22f, hq * 0.25f, 0.012f), f.At(q * 0.22f, hq * 0.88f, 0.012f), f.At(-q * 0.22f, hq * 0.88f, 0.012f));
                }
            crown += hq + q * 1.4f;
        }
        // Something has to hide where the ribs run together.
        else if (m.Near) m.Lathe(KitMaterial.Ashlar, dressed, x, z, sides, [new(r * 0.31f, crown - r * point * 0.09f), new(r * 0.27f, crown + 0.08f), new(0.03f, crown + 0.2f)], false, 0.5f);
        if (m.Near && !plain) m.Lathe(KitMaterial.Plaster, IberianGilt, x, z, 6, [new(0.04f, crown), new(0.16f, crown + 0.3f), new(0.05f, crown + 0.5f), new(0.12f, crown + 0.7f), new(0.02f, crown + 1.1f)]);
    }

    /// <summary>An orange tree in a court: clipped round, with fruit at the near level.</summary>
    private static void IberianTree(Mason m, float x, float z, float y, float h)
    {
        uint green = Times(Rgb(0.30f, 0.46f, 0.18f), (float)m.Trim.Range(0.85, 1.1));
        float r = h * 0.32f, c = y + h - r;
        if (m.Near) m.Lathe(KitMaterial.Timber, Rgb(0.7f, 0.62f, 0.55f), x, z, 5, [new(0.11f, y), new(0.07f, c - r * 0.6f)]);
        m.Lathe(KitMaterial.Thatch, green, x, z, m.Pick(6, 5, 4), m.Near ? [new(0.05f, c - r * 0.75f), new(r * 0.85f, c - r * 0.5f), new(r, c), new(r * 0.68f, c + r * 0.65f), new(0.03f, c + r)] : [new(0.05f, c - r * 0.8f), new(r, c - r * 0.1f), new(0.03f, c + r)]);
        if (!m.Near) return;
        for (int i = 0; i < 4; i++)
        {
            float a = (i + (float)m.Trim.Range(0, 0.7)) * QuarterTurn, up = (float)m.Trim.Range(-0.3, 0.4);
            Vector3 at = new(x + MathF.Sin(a) * r * 0.93f, c + up * r, z + MathF.Cos(a) * r * 0.93f);
            using var _ = m.At(at.X, at.Y, at.Z, a);
            m.Taper(KitMaterial.Plaster, Rgb(1, 0.55f, 0.12f), 0, -0.08f, 0, 0.12f, 0.12f, 0.05f, 0.05f, 0.12f, true, true);
        }
    }

    /// <summary>A parapet or a clipped hedge: a long low block.</summary>
    private static void IberianHedge(Mason m, float x0, float x1, float z0, float z1, float y, float h) =>
        m.Box(KitMaterial.Thatch, Rgb(0.32f, 0.48f, 0.22f), new(x0, y, z0), new(x1, y + h, z1));

    /// <summary>A basin sunk in a marble kerb, brim full, so that the towers stand on their heads in it.</summary>
    private static void IberianPool(Mason m, float x0, float x1, float z0, float z1, float y, float kerb = 0.45f)
    {
        float t = kerb, h = 0.14f;
        m.Quad(KitMaterial.Glass, IberianWater, new(x0, y + h * 0.55f, z1), new(x1, y + h * 0.55f, z1), new(x1, y + h * 0.55f, z0), new(x0, y + h * 0.55f, z0));
        if (m.Far) return;
        m.Box(KitMaterial.Plaster, IberianMarble, new(x0 - t, y, z1), new(x1 + t, y + h, z1 + t));
        m.Box(KitMaterial.Plaster, IberianMarble, new(x0 - t, y, z0 - t), new(x1 + t, y + h, z0));
        m.Box(KitMaterial.Plaster, IberianMarble, new(x0 - t, y, z0), new(x0, y + h, z1), Sides.Bottom | Sides.Front | Sides.Back);
        m.Box(KitMaterial.Plaster, IberianMarble, new(x1, y, z0), new(x1 + t, y + h, z1), Sides.Bottom | Sides.Front | Sides.Back);
    }

    /// <summary>A balcony on brackets with a railing of turned wood or iron.</summary>
    private static void IberianBalcony(Mason m, in Facade f, float x0, float x1, float y, float reach, uint slab, uint rail, bool iron, float spacing = 0.28f)
    {
        if (m.Far) return;
        KitMaterial bar = iron ? KitMaterial.Iron : KitMaterial.Timber;
        m.Slab(f, iron ? KitMaterial.Ashlar : KitMaterial.Planks, slab, x0, x1, y - 0.16f, y, reach);
        float z = reach - 0.06f, high = y + 0.98f, w = iron ? 0.025f : 0.05f;
        if (m.Middle)
        {
            m.Both(bar, rail, f.At(x0, high - 0.12f, z), f.At(x1, high - 0.12f, z), f.At(x1, high, z), f.At(x0, high, z), f.Right);
            int few = Math.Max(1, (int)((x1 - x0) / 1.2f));
            for (int i = 0; i <= few; i++)
            {
                float x = x0 + 0.05f + (x1 - x0 - 0.1f) * i / few;
                m.Both(bar, rail, f.At(x - 0.05f, y, z), f.At(x + 0.05f, y, z), f.At(x + 0.05f, high - 0.12f, z), f.At(x - 0.05f, high - 0.12f, z));
            }
            return;
        }
        int count = Math.Max(2, (int)MathF.Round((x1 - x0) / spacing));
        for (int i = 0; i <= count; i++)
        {
            float x = x0 + 0.04f + (x1 - x0 - 0.08f) * i / count;
            bool post = i == 0 || i == count;
            if (post) m.Beam(bar, rail, f.At(x, y, z), f.At(x, high + 0.05f, z), w * 1.6f, w * 1.6f, false);
            else m.Both(bar, rail, f.At(x - w / 2, y, z), f.At(x + w / 2, y, z), f.At(x + w / 2, high, z), f.At(x - w / 2, high, z));
        }
        m.Beam(bar, rail, f.At(x0 - 0.01f, high, z), f.At(x1 + 0.01f, high, z), 0.07f, 0.06f);
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.04f, x1 - 0.04f])
        {
            m.Beam(bar, rail, f.At(x, high, 0), f.At(x, high, z), 0.06f, 0.055f, false);
            int side = Math.Max(1, (int)(reach / spacing));
            for (int i = 1; i < side; i++)
            {
                float d = z * i / side;
                m.Both(bar, rail, f.At(x, y, d - w / 2), f.At(x, y, d + w / 2), f.At(x, high, d + w / 2), f.At(x, high, d - w / 2), Vector3.UnitY);
            }
        }
        int brackets = Math.Max(2, (int)MathF.Round((x1 - x0) / 1.3f));
        for (int i = 0; i < brackets; i++)
        {
            float x = x0 + 0.2f + (x1 - x0 - 0.4f) * i / (brackets - 1), a = x - 0.08f, b = x + 0.08f, h = y - 0.16f;
            KitMaterial mat = iron ? KitMaterial.Ashlar : KitMaterial.Timber;
            m.Quad(mat, slab, f.At(a, h - reach * 0.55f), f.At(b, h - reach * 0.55f), f.At(b, h, reach * 0.85f), f.At(a, h, reach * 0.85f));
            m.Poly(mat, slab, [f.At(b, h - reach * 0.55f), f.At(b, h), f.At(b, h, reach * 0.85f)]);
            m.Poly(mat, slab, [f.At(a, h - reach * 0.55f), f.At(a, h, reach * 0.85f), f.At(a, h)]);
            // Over a porch there is no wall behind it.
            m.Quad(mat, slab, f.At(b, h - reach * 0.55f), f.At(a, h - reach * 0.55f), f.At(a, h), f.At(b, h));
        }
    }

    /// <summary>A cage of iron bars before a ground-floor window (reja).</summary>
    private static void IberianGrille(Mason m, in Facade f, float x, float y, float w, float h, float reach = 0.16f)
    {
        if (!m.Near) return;
        uint iron = Rgb(0.7f, 0.66f, 0.64f);
        float a = x - w / 2, b = x + w / 2;
        int count = Math.Max(3, (int)MathF.Round(w / 0.22f));
        for (int i = 0; i <= count; i++)
        {
            float t = a + w * i / count;
            m.Both(KitMaterial.Iron, iron, f.At(t - 0.015f, y, reach), f.At(t + 0.015f, y, reach), f.At(t + 0.015f, y + h, reach), f.At(t - 0.015f, y + h, reach));
        }
        foreach (float t in (ReadOnlySpan<float>)[0.04f, 0.96f])
        {
            float v = y + h * t;
            m.Slab(f, KitMaterial.Iron, iron, a - 0.03f, b + 0.03f, v - 0.025f, v + 0.025f, reach + 0.02f);
        }
    }

    /// <summary>A carved shield over a door, with its colours still on it.</summary>
    private static void IberianArms(Mason m, in Facade f, float x, float y, float size, uint stone, uint dye)
    {
        if (!m.Near) return;
        float w = size / 2;
        m.Slab(f, KitMaterial.Ashlar, stone, x - w * 1.35f, x + w * 1.35f, y - size * 0.15f, y + size * 1.2f, 0.05f);
        Vector3[] rim = [f.At(x - w, y + size * 0.4f, 0.08f), f.At(x, y, 0.08f), f.At(x + w, y + size * 0.4f, 0.08f), f.At(x + w, y + size, 0.08f), f.At(x - w, y + size, 0.08f)];
        m.Poly(KitMaterial.Plaster, dye, rim);
        m.Quad(KitMaterial.Plaster, IberianGilt, f.At(x - w * 0.16f, y + size * 0.22f, 0.095f), f.At(x + w * 0.16f, y + size * 0.22f, 0.095f), f.At(x + w * 0.16f, y + size * 0.95f, 0.095f), f.At(x - w * 0.16f, y + size * 0.95f, 0.095f));
        m.Quad(KitMaterial.Plaster, IberianGilt, f.At(x - w * 0.9f, y + size * 0.56f, 0.10f), f.At(x + w * 0.9f, y + size * 0.56f, 0.10f), f.At(x + w * 0.9f, y + size * 0.72f, 0.10f), f.At(x - w * 0.9f, y + size * 0.72f, 0.10f));
    }
}
