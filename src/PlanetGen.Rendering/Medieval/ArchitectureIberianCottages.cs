// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using O = PlanetGen.Rendering.Medieval.Architecture.IberianThing;

namespace PlanetGen.Rendering.Medieval;

// Where Iberians live who have one room or two: under tiles, thatch or beaten clay, and half of the day before the door.
public static partial class Architecture
{
    /// <summary>What belongs to a small house. Stair leads to a room over the stable, Hearth is a chimney as broad as a cart.</summary>
    [Flags]
    internal enum IberianThing { None = 0, Arbour = 1, Oven = 2, Lean = 4, Porch = 8, Stair = 16, Hearth = 32, Bench = 64, Wood = 128, Gallery = 256, Jars = 512 }

    /// <param name="Clay">See <see cref="IberianCover.Of"/>.</param>
    private readonly record struct IberianCotCard(int Floors, C Low, C High, IberianCap Top, int Clay, O With);

    private static readonly IberianCotCard[] IberianCotPack =
    [
        new(1, C.White, C.White, IberianCap.Eaves, 0, O.Arbour | O.Hearth | O.Bench),
        new(2, C.Rubble, C.Rubble, IberianCap.Gable, 1, O.Stair | O.Wood),
        new(1, C.White, C.White, IberianCap.Shed, 2, O.Oven | O.Jars),
        new(1, C.Adobe, C.Adobe, IberianCap.Eaves, 2, O.Porch | O.Lean),
        new(0, C.White, C.White, IberianCap.None, 5, O.Lean),
        new(1, C.White, C.White, IberianCap.Flat, 0, O.Lean | O.Bench),
        new(2, C.Rubble, C.Studs, IberianCap.Eaves, 3, O.Gallery | O.Wood),
        new(1, C.Ochre, C.Ochre, IberianCap.Eaves, 1, O.Hearth | O.Oven | O.Bench),
        new(0, C.Rubble, C.Rubble, IberianCap.Hip, 5, O.None),
        new(1, C.Rubble, C.White, IberianCap.Hip, 0, O.Arbour | O.Jars),
        new(1, C.Earth, C.Earth, IberianCap.Eaves, 5, O.Lean | O.Wood),
        new(2, C.White, C.White, IberianCap.Shed, 1, O.Stair | O.Jars),
        new(1, C.Toledo, C.Toledo, IberianCap.Eaves, 3, O.Porch | O.Hearth),
        new(1, C.Rose, C.Rose, IberianCap.Gable, 2, O.Lean | O.Arbour),
        new(2, C.White, C.White, IberianCap.Flat, 0, O.Lean | O.Gallery),
        new(1, C.White, C.White, IberianCap.Gable, 5, O.Oven | O.Hearth | O.Bench)
    ];

    private static KitMesh IberianCottage(int seed, int lod)
    {
        IberianCotCard card = IberianCotPack[(seed & 0x7fffffff) % IberianCotPack.Length];
        if (card.Floors == 0) return card.Top == IberianCap.Hip ? IberianPalloza(seed, lod) : IberianBarraca(seed, lod);
        var rng = new Rng(seed * 23 + 1);
        var m = new Mason("iberian cottage", seed, lod);
        var of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float side = of.Side;
        int extra = of.Extra;
        bool Has(O what) => (card.With & what) != 0;
        bool flat = card.Top == IberianCap.Flat, two = card.Floors == 2, straw = card.Clay == 5, gable = card.Top == IberianCap.Gable;

        // ---- How much of the plot is house: the rest has a shed or the oven on it.
        float beside = Has(O.Lean) ? 2.0f : Has(O.Oven) ? 1.75f : 0, w = 6.7f - beside, x0 = side > 0 ? 3.4f - w : -3.4f, x1 = x0 + w, mid = (x0 + x1) / 2, hw = w / 2;
        float zf = Has(O.Porch) ? 0.95f : Has(O.Stair) ? 1.75f : Has(O.Gallery) ? 1.95f : 2.35f, zb = -2.5f, deep = zf - zb;
        float ground = two ? Draw(rng, 2.2f, 2.35f) : Draw(rng, 2.45f, 2.8f), high = two ? ground + (Has(O.Gallery) ? 2.45f : 2.25f) : ground + (flat ? 0.3f : 0);
        float slope = straw ? 0.95f : Draw(rng, 0.36f, 0.46f), reach = gable ? hw : card.Top == IberianCap.Hip ? Math.Min(hw, deep / 2) : card.Top == IberianCap.Shed ? deep * 0.62f : deep / 2;
        var body = new IberianBody(x0, x1, zb, zf, high)
        {
            Top = card.Top, Rise = reach * slope, Below = of.Low, Above = of.High, Split = two && card.Low != card.High ? ground : 0, Cover = of.Cover, Oak = of.Oak, Floors = two ? [ground] : [], Skirt = 0.7f, Off = card.Top == IberianCap.Eaves ? Draw(rng, -0.1f, 0.25f) : 0,
            Sag = Chance(rng, 0.6f) ? 0.1f : 0, Parapet = 0.3f, Verge = gable && !Has(O.Lean) ? 0.1f : 0.05f, Eave = Has(O.Gallery) && !flat ? 0.98f : 0.32f, Paving = KitMaterial.Earth, PavingTint = Rgb(0.86f, 0.82f, 0.80f)
        };

        // ---- The front.
        var front = new IberianFront(m, body, of.Oak, of.Paint, Has(O.Oven) ? 2 : 3);
        float dx = side * (w > 6 ? 0.55f : 0.45f), light = two ? 0.65f : 0.8f;
        bool round = extra % 2 == 0;
        front.Door(dx, Has(O.Stair) ? 1.5f : 1.05f, two ? 1.85f : 2.0f, round ? Head.Round : Head.Flat);
        if (!Has(O.Stair))
        {
            front.Window(-side * (hw - (w > 6 ? 1.35f : 0.95f)), 1.0f, 0.75f, light, !two && extra % 3 != 0);
            if (w > 6) front.Window(side * (hw - 0.9f), 1.05f, 0.65f, light, !two && extra % 3 != 0);
        }
        if (two)
        {
            float up = ground + 0.03f;
            if (Has(O.Stair))
            {
                // The beasts are below and warm the room above, which has its own way out.
                float land = -side * (hw - 0.75f);
                front.Add(front.Skin(up).Door(land, 0.95f, 1.9f, Head.Flat, of.Paint) with { Y = up });
                front.Later(() => IberianStair(m, front.Plane(0), side * (hw - 2.4f), -side * (hw - 1.45f), ground, 1.35f, 0.9f, card.Low == C.White ? of.Low.Wall : KitMaterial.Rubble, card.Low == C.White ? of.Low.Tint : Mix(of.Low.Tint, White, 0.2f)));
                front.Taken.Add(new Opening(land, 0, 3, ground, Head.Flat, Fill.Open));
                front.Window(side * (hw - 1.4f), up + 0.75f, 0.75f, 0.9f, true);
                front.Slit(0, up + 1.0f, 0.4f, 0.6f);
            }
            else
            {
                front.Add(front.Skin(up).Door(side * hw * 0.5f, 0.9f, 1.85f, Head.Flat, of.Paint) with { Y = up, Frame = 0.12f });
                front.Window(-side * hw * 0.4f, up + 0.7f, 0.75f, 0.95f);
                front.Corridor(-hw + 0.03f, hw - 0.03f, ground, high - (flat ? 0.15f : 0.86f * body.Rise / (deep / 2 * (1 - body.Off)) + 0.06f), false, flat, 0.85f);
            }
        }
        if (gable) front.Slit(0, high + body.Rise * 0.2f, 0.55f, 0.6f, round ? Head.Round : Head.Flat);
        List<Opening> Of(int s) => s switch
        {
            0 => front.Holes,
            2 => two ? [of.Low.Glass(side * hw * 0.5f, 1.1f, 0.5f, 0.5f), of.High.Glass(0, ground + 0.8f, 0.7f, 0.85f)] : [of.Low.Door(side * hw * 0.4f, 0.95f, 1.9f, Head.Flat, of.Paint) with { Frame = 0.12f }, of.Low.Glass(-side * hw * 0.4f, 1.1f, 0.6f, 0.65f)],
            _ => s == (side > 0 ? 1 : 3) && !flat ? [of.High.Glass(0, high - (gable || two || card.Top == IberianCap.Hip ? 1.35f : 0.45f), 0.55f, 0.65f)] : []
        };
        IberianRaise(m, body, Of);
        front.Trim();
        IberianAge(m, front, body, body, extra == 4 ? 1 : extra, w, side, ground, of.Paint, false);

        // ---- Beside it.
        float bx0 = side > 0 ? -3.4f : x1, bx1 = side > 0 ? x0 : 3.4f, bm = (bx0 + bx1) / 2;
        if (Has(O.Lean))
        {
            float lean = flat ? 2.2f : 1.75f, up = beside * (straw ? 0.4f : 0.32f);
            IberianSkin plain = of.Low with { Quoins = false, Bands = false, Earth = false };
            var shed = new IberianBody(bx0, bx1, zb + 0.3f, zf - 0.5f, flat ? lean : Math.Min(lean, high - up - 0.1f)) { Top = flat ? IberianCap.Flat : side > 0 ? IberianCap.Right : IberianCap.Left, Rise = up, Hidden = side > 0 ? Sides.Right : Sides.Left, Above = plain, Below = plain, Cover = of.Cover, Oak = of.Oak, Skirt = 0.6f, Parapet = 0.25f, Eave = 0.05f, Verge = 0.05f, Paving = KitMaterial.Earth, PavingTint = Rgb(0.86f, 0.82f, 0.80f) };
            IberianRaise(m, shed, s => s == 0 ? [plain.Door(0, 1.05f, 1.6f, Head.Flat, of.Oak) with { Frame = 0.1f }] : s == (side > 0 ? 3 : 1) ? [plain.Glass(0, 0.95f, 0.45f, 0.45f)] : []);
        }
        else if (Has(O.Oven))
        {
            // The oven has its back against the house, and serves the neighbours as well.
            uint coat = of.Low.Wall == KitMaterial.Plaster ? Times(of.Low.Tint, 0.96f) : Rgb(1, 0.96f, 0.88f);
            IberianOven(m, bm + side * 0.06f, zf - 1.35f, 0.76f, 0.75f, 1.05f, coat, KitMaterial.Plaster, true);
            if (m.Near) IberianLogs(m, bm, zf - 3.0f, 0, 5, 4, Rgb(0.74f, 0.62f, 0.52f));
        }

        // ---- Before it.
        if (Has(O.Porch))
        {
            float brow = high - 0.12f - body.Drop;
            IberianShed(m, x0, x1, zf + 0.005f, 2.55f, Math.Max(2.45f, brow), Math.Max(2.05f, brow - 0.45f), 3, of, null);
            if (!m.Far) m.Quad(KitMaterial.Cobble, Rgb(1, 0.95f, 0.88f), new(x0, 0.03f, 2.6f), new(x1, 0.03f, 2.6f), new(x1, 0.03f, zf), new(x0, 0.03f, zf));
        }
        if (Has(O.Arbour)) IberianArbour(m, mid + dx - 1.4f, Math.Min(x1, mid + dx + 1.4f), zf, zf + 1.25f, 2.3f, of.Oak, true);
        if (Has(O.Bench) && !m.Far) m.Block(of.Low.Wall, of.Low.Tint, mid - side * (hw - 1.05f), 0, zf + 0.2f, 1.5f, 0.45f, 0.4f, Sides.Bottom | Sides.Back);
        if (Has(O.Wood)) IberianLogs(m, mid - side * (hw - (Has(O.Stair) ? 5.2f : 0.8f)), zf + 0.36f, 0, Has(O.Stair) ? 4 : 6, 4, Rgb(0.74f, 0.62f, 0.52f));
        if (Has(O.Jars) && m.Near)
        {
            IberianPlant(m, mid + dx + side * 0.95f, zf + 0.28f, 0, 0.17f, of.Dye);
            IberianJar(m, mid + dx - side * 0.95f, zf + 0.3f, 0, 0.22f, 0.72f, Rgb(0.90f, 0.62f, 0.44f));
        }

        // ---- The hearth.
        float zc = (zb + zf) / 2, peak = body.Peak;
        if (Has(O.Hearth))
        {
            // A room of its own, with the pots and the old people in it.
            float hx = mid + side * (hw - 0.8f), hz = zc - 0.35f, foot = high - 0.1f, top = peak + 0.75f;
            if (m.Far) m.Block(KitMaterial.Plaster, of.Lime, hx, high, hz, 1.0f, top - high, 0.9f);
            else
            {
                m.Taper(KitMaterial.Plaster, of.Lime, hx, foot, hz, 1.3f, 1.2f, 0.75f, 0.65f, top - foot, true);
                m.Taper(KitMaterial.RoofTile, of.Cover.Clay, hx, top + 0.16f, hz, 0.95f, 0.85f, 0.95f, 0.04f, 0.34f, true, true);
                if (m.Near) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Plaster, of.Lime, hx + k * 0.32f, top, hz, 0.1f, 0.17f, 0.6f, Sides.Top | Sides.Bottom);
            }
            m.Anchor("chimney", new(hx, top + 0.6f, hz), Vector3.UnitY);
        }
        else IberianStack(m, of, body, gable ? mid + side * hw * 0.45f : mid + side * (hw - 0.7f), card.Top == IberianCap.Shed ? zb + 0.6f : zc - 0.6f, flat ? 1 : extra % 3, flat ? 0.2f : 0);
        m.Mesh.Footprint = new(3.5f, 2.75f);
        return m.Mesh;
    }

    /// <summary>
    /// The hut of the marshes by the sea: its ridge runs back from the door, and the thatch comes down to
    /// a man's shoulder on both sides of a whitewashed gable.
    /// </summary>
    private static KitMesh IberianBarraca(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian hut", seed, lod);
        IberianSkin skin = IberianCoated(C.White, rng);
        uint oak = Oak(rng), paint = IberianPaint(rng);
        float side = Chance(rng, 0.5f) ? 1 : -1, rise = Draw(rng, 3.3f, 3.9f), peak = 2.0f + rise + 0.75f;
        const float w = 2.45f, back = -2.6f, face = 2.35f, eave = 2.0f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -w, w, back, face);
            float wide = s % 2 == 0 ? 2 * w : face - back;
            List<Opening> holes = s switch
            {
                0 => [skin.Door(-side * 0.75f, 1.0f, 1.95f, Head.Flat, paint), skin.Glass(side * 0.95f, 1.0f, 0.6f, 0.75f), skin.Glass(0, 3.0f, 0.5f, 0.6f)],
                2 => [skin.Door(side * 0.6f, 0.95f, 1.9f, Head.Flat, paint)],
                _ => [skin.Glass(0, 0.95f, 0.55f, 0.6f)]
            };
            if (s % 2 == 0 && !m.Far) m.Gable(f, wide, eave, rise, holes, skin.Wall, skin.Tint);
            else m.Wall(f, wide, eave, holes, skin.Wall, skin.Tint, s % 2 == 1);
            IberianSurrounds(m, f, holes);
            IberianSkirting(m, f, wide / 2, 0.6f, skin, default, s == 0 ? -side * 0.75f : side * 0.6f, s % 2 == 0 ? 0.72f : 0);
        }
        m.Roof(new RoofPlan(2 * w, back, face, eave, rise) { Material = KitMaterial.Thatch, Tint = Rgb(0.95f, 0.88f, 0.72f), EdgeTint = Rgb(0.7f, 0.6f, 0.45f), Eave = 0.4f, VergeFront = 0.35f, VergeBack = 0.3f, Thick = 0.32f, GableMaterial = skin.Wall, GableTint = skin.Tint });
        if (m.Near)
        {
            // A cross on the point of the gable keeps lightning off.
            m.Beam(KitMaterial.Timber, oak, new(0, peak - 0.6f, face + 0.25f), new(0, peak + 0.55f, face + 0.25f), 0.07f, 0.07f);
            m.Beam(KitMaterial.Timber, oak, new(-0.26f, peak + 0.2f, face + 0.25f), new(0.26f, peak + 0.2f, face + 0.25f), 0.07f, 0.07f);
            IberianJar(m, side * 1.9f, face + 0.32f, 0, 0.22f, 0.7f, Rgb(0.90f, 0.62f, 0.44f));
        }
        m.Anchor("chimney", new(0, eave + rise + 0.6f, back + 1.2f), Vector3.UnitY);
        m.Mesh.Footprint = new(3.0f, 2.75f);
        return m.Mesh;
    }

    /// <summary>The round house of the wet mountains: a ring of stones, and a cap of rye straw bigger than the house.</summary>
    private static KitMesh IberianPalloza(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian round house", seed, lod);
        IberianSkin skin = IberianCoated(C.Rubble, rng);
        uint oak = Oak(rng), straw = Times(Rgb(0.95f, 0.88f, 0.72f), Draw(rng, 0.9f, 1));
        const float r = 2.2f, h = 1.95f, brim = 2.6f, front = 2.62f, half = 0.95f;
        float rise = Draw(rng, 2.9f, 3.3f), side = Chance(rng, 0.5f) ? 1 : -1;
        int sides = m.Pick(14, 10, 6);
        m.Lathe(KitMaterial.Rubble, skin.Tint, 0, 0, sides, [new(r, 0), new(r * 0.97f, h)], true, 0.5f);
        if (m.Far) m.Lathe(KitMaterial.Thatch, straw, 0, 0, sides, [new(r * 0.9f, h), new(brim, h - 0.1f), new(0.02f, h + rise)], true, 0.5f);
        else
        {
            m.Lathe(KitMaterial.Thatch, Times(straw, 0.75f), 0, 0, sides, [new(r * 0.9f, h + 0.02f), new(brim, h - 0.22f), new(brim + 0.03f, h + 0.06f)], false, 0.5f);
            m.Lathe(KitMaterial.Thatch, straw, 0, 0, sides, [new(brim + 0.03f, h + 0.06f), new(brim * 0.58f, h + rise * 0.5f), new(0.02f, h + rise)], true, 0.5f);
            m.Lathe(KitMaterial.Thatch, Times(straw, 0.8f), 0, 0, m.Pick(8, 6, 4), [new(0.42f, h + rise - 0.42f), new(0.34f, h + rise - 0.02f), new(0.02f, h + rise + 0.32f)]);
        }
        // The door is in a straight piece of wall, with a roof of its own.
        Facade f = new(new(0, 0, front), Vector3.UnitX);
        List<Opening> door = [skin.Door(0, 1.0f, 1.85f, Head.Flat, oak) with { FrameMaterial = KitMaterial.Ashlar, Depth = 0.2f }];
        m.Wall(f, [new(-half, 0), new(half, 0), new(half, 2.15f), new(0, 2.75f), new(-half, 2.15f)], door, KitMaterial.Rubble, skin.Tint);
        IberianSurrounds(m, f, door);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector3 a = new(s * half, 0, front), b = new(s * half, 0, 1.6f), up = new(0, 2.15f, 0);
            if (s > 0) m.Quad(KitMaterial.Rubble, skin.Tint, a, b, b + up, a + up); else m.Quad(KitMaterial.Rubble, skin.Tint, b, a, a + up, b + up);
        }
        using (m.At(0, 0, 0))
            m.Roof(new RoofPlan(2 * half, 0.4f, front, 2.15f, 0.6f) { Material = KitMaterial.Thatch, Tint = straw, EdgeTint = Times(straw, 0.75f), Eave = 0.16f, VergeFront = 0.25f, VergeBack = 0, Thick = 0.2f, GableMaterial = KitMaterial.Rubble, GableTint = skin.Tint });
        // One small window, away from the wind.
        float turn = side * 0.95f;
        var g = new Facade(new(MathF.Sin(turn) * r * 0.99f, 0, MathF.Cos(turn) * r * 0.99f), new(MathF.Cos(turn), 0, -MathF.Sin(turn)));
        m.Anchor("window", g.At(0, 1.2f, 0.05f), g.Out);
        if (!m.Far)
        {
            m.Slab(g, KitMaterial.Ashlar, skin.Frame, -0.38f, 0.38f, 0.92f, 1.52f, 0.05f, default, -0.15f);
            m.Quad(KitMaterial.Glass, White, g.At(-0.24f, 1.02f, 0.062f), g.At(0.24f, 1.02f, 0.062f), g.At(0.24f, 1.4f, 0.062f), g.At(-0.24f, 1.4f, 0.062f));
        }
        if (m.Near)
        {
            m.Block(KitMaterial.Ashlar, skin.Frame, -side * 1.5f, 0, 2.4f, 0.9f, 0.4f, 0.4f, Sides.Bottom);
            using (m.At(-side * 2.0f, 0, -1.75f, side > 0 ? 0.8f + MathF.PI : -0.8f + MathF.PI)) IberianLogs(m, 0, 0.45f, 0, 5, 3, Rgb(0.74f, 0.62f, 0.52f));
        }
        m.Anchor("chimney", new(0, h + rise + 0.4f, 0), Vector3.UnitY);
        m.Mesh.Footprint = new(3.0f, 2.75f);
        return m.Mesh;
    }
}
