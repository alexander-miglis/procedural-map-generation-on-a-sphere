// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The streets of a French town: cream stone of the Loire, painted timber of Rouen and Troyes, the slate-hung fronts of Dinan and Angers.
public static partial class Architecture
{
    /// <summary>What a front is made of, and with it how its windows are cut.</summary>
    private enum FrenchFace
    {
        /// <summary>Smooth cream stone with cross windows.</summary>
        Stone,
        /// <summary>Limewashed rubble with coloured shutters.</summary>
        Washed,
        /// <summary>Timber painted in the colour of the house, over a street floor of stone.</summary>
        Timber,
        /// <summary>The old stone houses of Cluny and Figeac: a row of small arches along the hall.</summary>
        Cluny,
        /// <summary>A frame hung with slates against the rain.</summary>
        Slated,
        /// <summary>Brick between chains of white stone.</summary>
        Brick,
        /// <summary>Golden field stone, dressed at the edges.</summary>
        Field
    }

    /// <summary>One house as it is drawn from the deck: its front, how many storeys, its roof and what covers it.</summary>
    /// <param name="Pitch">Height of the roof for each metre of half its span, or 0 for as steep as they are in the north.</param>
    private readonly record struct FrenchPlan(FrenchFace Face, int Floors, EnglishTop Top, int Cover, EnglishTimber Frame = EnglishTimber.Studs, float Pitch = 0);

    /// <summary>
    /// The coverings of a town. About half of it lies under blue slate; the rest is what the country around has.
    /// </summary>
    /// <param name="cover">0 blue slate, 1 brown flat tiles, 2 red ones, 3 slabs of pale stone, 4 shingles, 5 thatch.</param>
    private static FrenchTown FrenchCovered(in FrenchTown t, int cover, Rng rng)
    {
        float light = Draw(rng, 0.90f, 1);
        return cover switch
        {
            1 => t with { Cover = KitMaterial.RoofTile, Slate = Times(Choose(rng, [Rgb(0.66f, 0.52f, 0.46f), Rgb(0.74f, 0.60f, 0.48f), Rgb(0.58f, 0.50f, 0.46f)]), light) },
            2 => t with { Cover = KitMaterial.RoofTile, Slate = Times(Choose(rng, [Rgb(1.00f, 0.88f, 0.80f), Rgb(0.94f, 0.80f, 0.72f), Rgb(1.00f, 0.94f, 0.80f)]), light) },
            3 => t with { Cover = KitMaterial.Rubble, Slate = Times(Choose(rng, [Rgb(0.92f, 0.88f, 0.80f), Rgb(0.98f, 0.92f, 0.80f), Rgb(0.84f, 0.82f, 0.78f)]), light) },
            4 => t with { Cover = KitMaterial.Slate, Slate = Times(Choose(rng, [Rgb(0.80f, 0.64f, 0.48f), Rgb(0.74f, 0.66f, 0.58f)]), light) },
            5 => t with { Cover = KitMaterial.Thatch, Slate = Reed(rng) },
            _ => t with { Slate = Times(Choose(rng, [t.Slate, t.Slate, Rgb(0.84f, 0.90f, 0.98f), Rgb(0.92f, 0.94f, 0.98f), Rgb(0.70f, 0.78f, 0.90f)]), light) }
        };
    }

    /// <summary>The paint of a timbered front: the oak, and the limewash between it. In Rouen no neighbour has the same.</summary>
    private static (uint Oak, uint Lime) FrenchPaint(int n) => (n & 7) switch
    {
        0 => (Rgb(0.52f, 0.42f, 0.36f), Rgb(1.00f, 0.98f, 0.92f)),
        1 => (Rgb(0.86f, 0.42f, 0.32f), Rgb(1.00f, 0.95f, 0.82f)),
        2 => (Rgb(0.62f, 0.72f, 0.80f), Rgb(1.00f, 0.99f, 0.96f)),
        3 => (Rgb(0.50f, 0.40f, 0.34f), Rgb(1.00f, 0.82f, 0.56f)),
        4 => (Rgb(0.94f, 0.92f, 0.88f), Rgb(1.00f, 0.90f, 0.78f)),
        5 => (Rgb(0.58f, 0.68f, 0.52f), Rgb(1.00f, 0.97f, 0.88f)),
        6 => (Rgb(0.98f, 0.76f, 0.48f), Rgb(1.00f, 0.96f, 0.86f)),
        _ => (Rgb(0.60f, 0.44f, 0.36f), Rgb(0.98f, 0.78f, 0.66f))
    };

    /// <summary>What a wall of the front is: its material, its colour, and what its windows are framed with.</summary>
    private readonly record struct FrenchSkin(KitMaterial Wall, uint Tint, KitMaterial Trim, uint TrimTint, bool Framed)
    {
        public static FrenchSkin Of(FrenchFace face, in FrenchTown t, int paint)
        {
            var (oak, lime) = FrenchPaint(paint);
            return face switch
            {
                FrenchFace.Timber => new(FrenchWall, lime, KitMaterial.Timber, oak, true),
                FrenchFace.Slated => new(KitMaterial.Slate, (paint & 1) == 0 ? Rgb(0.74f, 0.78f, 0.86f) : Rgb(0.86f, 0.84f, 0.84f), KitMaterial.Timber, (paint & 2) == 0 ? Rgb(1, 0.96f, 0.90f) : Rgb(0.90f, 0.52f, 0.42f), false),
                FrenchFace.Brick => new(KitMaterial.Brick, (paint & 1) == 0 ? Rgb(1, 0.86f, 0.78f) : Rgb(0.90f, 0.74f, 0.68f), KitMaterial.Ashlar, t.Dressed, false),
                FrenchFace.Field => new(KitMaterial.Rubble, (paint & 1) == 0 ? Rgb(1, 0.90f, 0.72f) : Rgb(1, 0.95f, 0.84f), KitMaterial.Ashlar, t.Dressed, false),
                FrenchFace.Washed => new(FrenchWall, (paint % 6) switch { 0 => Rgb(1, 0.98f, 0.93f), 1 => Rgb(1, 0.88f, 0.74f), 2 => Rgb(1, 0.94f, 0.78f), 3 => Rgb(0.95f, 0.80f, 0.70f), 4 => Rgb(0.94f, 0.95f, 0.92f), _ => Rgb(1, 0.84f, 0.58f) }, KitMaterial.Ashlar, t.Dressed, false),
                FrenchFace.Cluny => new(KitMaterial.Ashlar, t.Block, KitMaterial.Ashlar, t.Dressed, false),
                _ => new(FrenchWall, t.Stone, KitMaterial.Ashlar, t.Dressed, false)
            };
        }
    }

    /// <summary>The windows of one upper storey of a front.</summary>
    /// <param name="n">Which way of the several that this kind of front knows.</param>
    private static List<Opening> FrenchLights(FrenchFace face, in FrenchTown t, in FrenchSkin s, int n, int floor, float wide, float high, int bays)
    {
        float bay = wide / bays;
        var row = new List<Opening>();
        switch (face)
        {
            case FrenchFace.Timber:
            {
                var glass = new Opening(0, 0.88f, bay - 0.5f, high - 1.42f) { FrameTint = s.TrimTint, Frame = 0.1f, Depth = 0.1f, Uprights = bay > 1.9f ? 2 : 1, Levels = 1 };
                if (n % 3 == 0 && bays > 1)
                {
                    // One band of lights from post to post.
                    float reach = wide - (bays > 2 ? bay * 0.9f : 0.9f);
                    row.Add(glass with { W = reach, Uprights = Math.Max(3, (int)MathF.Round(reach / 0.55f) - 1) });
                }
                else for (int i = 0; i < bays; i++) if (n % 3 != 2 || bays < 3 || (i + floor) % 2 == 0) row.Add(glass with { X = wide * ((i + 0.5f) / bays - 0.5f), W = Math.Min(bay - 0.5f, n % 3 == 2 ? 1.5f : 1.15f) });
                break;
            }
            case FrenchFace.Slated:
                for (int i = 0; i < bays; i++) row.Add(new Opening(wide * ((i + 0.5f) / bays - 0.5f), 0.75f, Math.Min(1.25f, bay - 0.6f), high - 1.25f) { FrameTint = s.TrimTint, Frame = 0.14f, Depth = 0.08f, Uprights = 1, Levels = 1, Sill = true });
                break;
            case FrenchFace.Cluny when floor == 1:
            {
                int lights = Math.Max(3, (int)((wide - 0.7f) / 0.92f));
                for (int i = 0; i < lights; i++) row.Add(new Opening((i - (lights - 1) / 2f) * 0.92f, 0.85f, 0.64f, 1.5f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.12f, Depth = 0.22f, Uprights = 0, Levels = 0 });
                break;
            }
            default:
            {
                bool shutters = face == FrenchFace.Washed || face == FrenchFace.Field && n % 2 == 0, pointed = face == FrenchFace.Cluny || face == FrenchFace.Brick && n % 3 == 1 && floor == 1;
                float w = shutters ? 0.82f : n % 4 == 3 ? 0.85f : Math.Min(1.25f, bay - 0.65f), h = Math.Min(1.8f, high - 1.15f);
                for (int i = 0; i < bays; i++)
                {
                    float x = wide * ((i + 0.5f) / bays - 0.5f);
                    row.Add(pointed ? FrenchOgive(x, 0.72f, Math.Min(w, 1.0f), h, t, 1) with { Frame = 0.15f, Levels = 1 }
                                    : FrenchCroisee(x, 0.70f, w, h, t) with { Shutters = shutters ? t.Shutter : 0, Frame = shutters ? 0.13f : 0.17f, Sill = !shutters && floor > 1 });
                }
                break;
            }
        }
        return row;
    }

    private static Opening FrenchDoor(float x, float w, float h, in FrenchTown t, bool pointed = true) => new(x, 0, w, h, pointed ? Head.Pointed : Head.Round, Fill.Door)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.17f, Tint = t.Shutter, Depth = 0.25f
    };

    /// <summary>
    /// A house in a French street, its front to +z: narrow or wide, in any of the manners above, under any of the roofs.
    /// </summary>
    /// <param name="free">With windows and eaves on its sides, which then keep clear of the plot next door.</param>
    /// <param name="wealth">0 poor, 1 a craftsman's, 2 a merchant's.</param>
    /// <param name="gate">Whether a cart can get through to the yard.</param>
    private static KitMesh FrenchStreetHouse(string name, int seed, int lod, FrenchPlan p, float w, float d, int bays, bool free, int wealth, bool gate = false)
    {
        int n = seed & 0xFFFF;
        var rng = new Rng(seed * 13 + 5);
        var m = new Mason(name, seed, lod);
        FrenchTown t = FrenchCovered(FrenchTown.Of(seed), p.Cover, rng);
        FrenchFace face = p.Face;
        FrenchSkin s = FrenchSkin.Of(face, t, n * 3 + bays);
        bool hung = face == FrenchFace.Slated, jettied = s.Framed || hung && n % 2 == 0, masonry = !s.Framed && !hung;
        uint oak = s.Framed ? s.TrimTint : t.Oak, dressed = t.Dressed;
        float side = Chance(rng, 0.5f) ? 1 : -1, hw = w / 2 - (free ? 0.33f : 0.066f);
        int floors = p.Floors, kind = rng.NextInt(6), look = n / 2 + bays, steps = jettied ? n % 3 == 1 ? 1 : floors - 1 : 0;
        float reach = steps == 0 ? 0 : Math.Min(0.42f, 0.62f / steps), front = d / 2 - (jettied ? 0.3f : 0.02f), ground = Draw(rng, 2.9f, 3.3f) + (wealth > 1 ? 0.3f : 0);
        // The street floor of a timbered house is stone, or timber too where stone is dear.
        bool posts = s.Framed && n % 4 == 2;
        var storeys = new EnglishStorey[floors];
        for (int k = 0; k < floors; k++)
            storeys[k] = k == 0 && !masonry && !posts ? new(ground, n % 3 == 0 ? KitMaterial.Rubble : KitMaterial.Ashlar, t.Block)
                       : new(k == 0 ? ground : Draw(rng, masonry ? 2.85f : 2.45f, masonry ? 3.15f : 2.7f) - 0.08f * k + (wealth > 1 && k == 1 ? 0.35f : 0), s.Wall, s.Tint)
                       {
                           Frame = !s.Framed ? EnglishTimber.None : k == 0 ? EnglishTimber.Braces : p.Frame, Reach = k > 0 && k <= steps ? reach : 0, Bays = bays
                       };
        EnglishTrade trade = (EnglishTrade)rng.NextInt(12);
        float doorW = 1.0f, doorX = side * (hw - 0.62f - doorW / 2);
        Opening door = masonry || !posts ? FrenchDoor(doorX, doorW, 2.3f, t, n % 3 != 1) : new Opening(doorX, 0, doorW, 2.1f, Head.Flat, Fill.Door) { FrameTint = oak, Tint = t.Shutter, Frame = 0.13f, Depth = 0.18f };
        EnglishShop shop = kind switch { 0 => EnglishShop.Rooms, 1 or 2 => s.Framed ? EnglishShop.Hatch : EnglishShop.Arches, 3 => EnglishShop.Twin, 4 => EnglishShop.Arch, _ => EnglishShop.Hatch };
        if (gate && shop is EnglishShop.Twin or EnglishShop.Arch) shop = EnglishShop.Hatch;
        int shelter = shop == EnglishShop.Arch ? 0 : rng.NextInt(4);

        var house = new EnglishHouse
        {
            X0 = -hw, X1 = hw, Z0 = -d / 2 + 0.1f, Z1 = front, Storeys = storeys, Free = free, Top = p.Top, Oak = oak, Dressed = dressed, Cover = t.Cover, CoverTint = t.Slate,
            Pitch = p.Pitch > 0 ? p.Pitch : p.Top == EnglishTop.Eaves ? Draw(rng, 1.05f, 1.35f) : Draw(rng, 1.45f, 1.85f), Clip = Draw(rng, 0.35f, 0.6f), Lean = 0.6f, Sag = wealth == 2 ? 0 : Draw(rng, 0.02f, 0.13f), Brackets = bays + 1,
            Verge = masonry ? 0.12f : 0.32f,
            Holes = Openings
        };
        house.Raise(m);

        List<Opening> Openings(int k, int at, float wide, float high)
        {
            Facade f = Facade.Around(at, -hw, hw, -d / 2 + 0.1f, front);
            if (at == 0 && k == 0)
            {
                var holes = new List<Opening> { door };
                float a = side > 0 ? -hw + 0.3f : doorX + doorW / 2 + 0.32f, b = side > 0 ? doorX - doorW / 2 - 0.32f : hw - 0.3f;
                if (gate)
                {
                    // The cart gate takes the far end.
                    float gw = 2.5f, gx = -side * (hw - 0.45f - gw / 2);
                    holes.Add(new Opening(gx, 0, gw, Math.Min(2.75f, high - 0.3f), n % 2 == 0 ? Head.Round : Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.24f, Tint = t.Oak, Depth = 0.5f, Landmark = true });
                    if (side > 0) a = gx + gw / 2 + 0.35f; else b = gx - gw / 2 - 0.35f;
                }
                if (shop == EnglishShop.Rooms || b - a < 1.4f)
                {
                    int count = Math.Max(1, (int)((b - a) / 1.9f));
                    for (int i = 0; i < count; i++)
                        holes.Add(posts ? new Opening(a + (b - a) * (i + 0.5f) / count, 0.95f, 1.2f, 1.25f) { FrameTint = oak, Frame = 0.1f, Uprights = 2 }
                                        : FrenchCroisee(a + (b - a) * (i + 0.5f) / count, 0.95f, 1.0f, 1.45f, t) with { Shutters = face == FrenchFace.Washed ? t.Shutter : 0 });
                }
                else EnglishShopFront(m, f, holes, a, b, high, shop, trade, shelter, t.Oak, posts || hung ? KitMaterial.Timber : KitMaterial.Ashlar, posts || hung ? oak : dressed, t.Banner);
                m.Anchor("torch", f.At(doorX - side * (doorW / 2 + 0.24f), 2.2f, 0.12f), f.Out);
                Step(m, doorX, front, 1.4f, dressed);
                return holes;
            }
            if (at == 0)
            {
                List<Opening> holes = FrenchLights(face, t, s, look, k, wide, high, bays);
                if (k < floors - 1) return holes;
                float half = p.Top == EnglishTop.Twin ? wide / 4 : 0;
                if (half > 0 && p.Pitch > 0) return holes;
                if (p.Top is EnglishTop.Gable or EnglishTop.HalfHip or EnglishTop.Stepped or EnglishTop.Coped or EnglishTop.Twin)
                    foreach (int e in half > 0 ? (ReadOnlySpan<int>)[-1, 1] : [1])
                        holes.Add(masonry ? FrenchOgive(e * half, high + 0.55f, 0.8f, 1.35f, t, 0) with { Levels = 0, Frame = 0.14f }
                                          : new Opening(e * half, high + 0.45f, 0.8f, 1.0f) { FrameTint = s.TrimTint, Depth = 0.1f, Frame = 0.1f });
                return holes;
            }
            if (k == 0 && at != 2) return [];
            int few = at == 2 ? Math.Max(1, bays - 1) : 2;
            return Row(few, wide, masonry ? FrenchCroisee(0, 0.95f, 0.7f, 1.2f, t) with { Frame = 0.12f, Levels = 1, Uprights = 0 } : new Opening(0, 0.95f, 0.8f, 1.05f) { FrameMaterial = s.Trim, FrameTint = s.TrimTint, Depth = 0.1f, Frame = 0.1f });
        }

        if (masonry) FrenchDress(m, t, house, face, wealth, free);
        else if (!posts) FrenchQuoins(m, t, hw, front, ground - 0.03f, free);
        FrenchOnRoof(m, t, house, s, face, p, n, wealth, bays, side, rng);
        float sign = -side * (hw - 0.35f);
        if (shop != EnglishShop.Rooms && wealth > 0) EnglishSign(m, sign, ground + (jettied ? 0.75f : 0.35f), jettied ? house.Face[1] : front, trade, n % 3 == 0 ? 0 : Choose(rng, [t.Banner, t.Shutter, Rgb(0.95f, 0.90f, 0.80f)]), FrenchGilt, jettied ? 0.9f : 1);
        m.Mesh.Footprint = new(w / 2, d / 2);
        return m.Mesh;
    }

    /// <summary>Cut stone on a masonry front: the corners, a course at every floor, a cornice.</summary>
    private static void FrenchDress(Mason m, in FrenchTown t, EnglishHouse house, FrenchFace face, int wealth, bool free)
    {
        float hw = house.Right, top = house.Eaves;
        if (m.Far) return;
        float cornice = top - (house.Across || house.Top == EnglishTop.Hip ? 0.26f : 0);
        if (face == FrenchFace.Cluny) { }
        else if (m.Middle || wealth == 0) FrenchQuoins(m, t, hw, house.Front, cornice, free);
        else for (int k = 0; k < house.Storeys.Length; k++) FrenchQuoins(m, t, hw, house.Front, k == house.Storeys.Length - 1 ? cornice : house.Foot[k + 1] - 0.104f, free, k == 0 ? 0 : house.Foot[k] + 0.084f);
        for (int k = 1; k <= house.Storeys.Length; k++)
        {
            bool last = k == house.Storeys.Length;
            if (last && !house.Across && house.Top != EnglishTop.Hip || !last && wealth == 0) continue;
            float y = last ? top - 0.24f : house.Foot[k] - 0.1f, tall = last ? 0.25f : 0.18f, proud = last ? 0.2f : 0.08f;
            if (free) FrenchGirdle(m, -hw, hw, house.Z0, house.Front, y, tall, proud, t.Dressed, m.Middle && !last ? 1 : 15);
            else m.Slab(Facade.Around(0, -hw, hw, house.Z0, house.Front), KitMaterial.Ashlar, t.Dressed, 0.004f - hw, hw - 0.004f, y, y + tall, proud);
        }
    }

    /// <summary>What stands on the roof of a house in a street: dormers, points of lead, chimneys, a hoist, or the painted arch of boards under a gable.</summary>
    private static void FrenchOnRoof(Mason m, in FrenchTown t, EnglishHouse house, in FrenchSkin s, FrenchFace face, in FrenchPlan p, int n, int wealth, int bays, float side, Rng rng)
    {
        bool stone = !s.Framed && face != FrenchFace.Slated, brick = face is FrenchFace.Brick or FrenchFace.Timber or FrenchFace.Slated;
        float width = house.Right - house.Left, slope = house.Slope, eaves = house.Eaves, front = house.Front;
        KitMaterial stackOf = brick ? KitMaterial.Brick : face == FrenchFace.Field ? KitMaterial.Rubble : KitMaterial.Ashlar;
        uint stack = brick ? Rgb(1, 0.86f, 0.78f) : face == FrenchFace.Field ? s.Tint : t.Block;
        house.Stack(m, side * 0.86f, house.Across ? Draw(rng, -0.35f, -0.1f) : Draw(rng, -0.6f, -0.2f), Draw(rng, 0.7f, 1.3f), house.Across ? 0.7f : 0.62f, Draw(rng, 1.0f, 1.5f), stackOf, stack);
        if (bays > 3 && !m.Far) house.Stack(m, -side * 0.86f, house.Across ? 0.12f : 0.1f, Draw(rng, 0.6f, 1.1f), 0.7f, 1.0f, stackOf, stack);
        else if (bays > 3) { var (x, z, _) = house.Spot(-side * 0.86f, house.Across ? 0.12f : 0.1f); m.Anchor("chimney", new(Math.Clamp(x, house.Left + 0.45f, house.Right - 0.45f), house.Ridge + Draw(rng, 0.6f, 1.1f) + 0.3f, z), Vector3.UnitY); }
        // Nobody can stand up under a flat one.
        if (p.Pitch > 0) return;
        if (house.Across)
        {
            int look = (n / 3 + bays) % 4, count = bays < 3 ? 1 : look == 1 ? 1 : Math.Min(3, bays - 1);
            // One tall one over the front, or a row of small ones.
            if (stone && look != 3)
                for (int i = 0; i < count; i++) FrenchLucarne(m, t, width * ((i + 0.5f) / count - 0.5f) * 0.92f, eaves + 0.03f, front + 0.08f, 0, slope, count == 1 ? 2.1f : 1.7f, count == 1 ? 2.6f : 2.2f, count == 1 ? 2.0f : 1.6f, wealth > 0, wealth > 0 ? 0.8f : 0, i > 0);
            else
            {
                EnglishLucam kind = look switch { 0 => EnglishLucam.Hipped, 1 => EnglishLucam.Hoist, 2 => EnglishLucam.Gabled, _ => EnglishLucam.Shed };
                float set = kind == EnglishLucam.Hoist ? 0.03f : 0.7f, dw = kind == EnglishLucam.Hoist ? 1.9f : kind == EnglishLucam.Shed ? 1.7f : 1.35f;
                for (int i = 0; i < count; i++)
                    EnglishDormer(m, width * ((i + 0.5f) / count - 0.5f) * 0.92f, front - set, eaves + set * slope + 0.12f, slope, dw, kind == EnglishLucam.Hoist ? 2.3f : 1.3f, dw * 0.6f, kind, s.Framed ? s.Wall : FrenchWall, s.Framed ? s.Tint : t.Stone, house.Oak, t.Cover, t.Slate, null, EnglishTimber.None, count == 1);
            }
            if (m.Near && wealth > 0)
                foreach (int e in (ReadOnlySpan<int>)[-1, 1]) FrenchPeep(m, t, e * width * 0.22f, eaves + house.Rise * 0.62f + 0.1f, house.Middle + (front - house.Z0) / 2 * 0.38f, 0, slope, 0.62f);
            return;
        }
        if (p.Top == EnglishTop.Hip)
        {
            // Its short slope is the one to the street.
            float steep = house.Rise / (house.Lean * width / 2);
            float part = Math.Min(1, house.Rise * 0.19f);
            FrenchLucarne(m, t, 0, eaves + 0.03f, front + 0.08f, 0, steep, Math.Min(1.9f, width * 0.4f), 2.4f * part, 1.7f * part, stone, wealth > 0 ? 0.8f * part : 0);
            if (wealth > 0) FrenchEpi(m, 0, house.Ridge + 0.1f, front - house.Lean * width / 2, 1.2f);
            return;
        }
        if (wealth > 0 && p.Top is EnglishTop.Gable && !stone) FrenchEpi(m, 0, house.Ridge + 0.1f, front + 0.2f, 0.9f);
        if (p.Top != EnglishTop.Gable || stone || m.Far) return;
        if (n % 3 == 1)
        {
            // Under the point of the roof hangs an arch of bent timbers.
            float z = front + house.Verge - 0.1f, half = width / 2, y = eaves + 0.1f;
            for (int e = -1; e <= 1; e += 2)
            {
                Vector3 q = new(e * (half - 0.05f), y, z);
                for (int i = 1; i <= m.Pick(4, 2, 0); i++)
                {
                    float a = i / (float)m.Pick(4, 2, 0), bow = MathF.Sin(a * MathF.PI) * 0.09f * width;
                    Vector3 r = new(e * (half * (1 - a * 0.97f)) - e * 0.05f * (1 - a), y + (house.Rise * 0.80f) * a - bow * 0.25f, z);
                    r.X -= e * bow * 0.45f;
                    m.Beam(KitMaterial.Timber, house.Oak, q, r, 0.12f, 0.2f, false);
                    q = r;
                }
                if (m.Near) m.Beam(KitMaterial.Timber, house.Oak, new(e * (half - 0.1f), eaves - 0.9f, front), new(e * (half - 0.08f), eaves + 0.05f, z), 0.13f, 0.13f, false);
            }
        }
        else if (n % 3 == 2)
        {
            float y = eaves + house.Rise * 0.74f, tip = Math.Min(front + 0.85f, house.Z1 + 1.15f);
            m.Beam(KitMaterial.Timber, house.Oak, new(0, y, front - 0.1f), new(0, y, tip), 0.16f, 0.2f);
            if (m.Near) m.Beam(KitMaterial.Rope, White, new(0, y - 0.1f, tip - 0.15f), new(0, eaves - 2.4f, tip - 0.15f), 0.035f, 0.035f, false);
        }
    }

    // ---- The houses in rows -------------------------------------------------------------------------

    /// <summary>One room wide and as high as the carpenter dared.</summary>
    private static KitMesh FrenchNarrowHouse(int seed, int lod)
    {
        ReadOnlySpan<FrenchPlan> deck =
        [
            new(FrenchFace.Timber, 4, EnglishTop.Gable, 0), new(FrenchFace.Stone, 3, EnglishTop.Eaves, 1), new(FrenchFace.Slated, 5, EnglishTop.Gable, 0), new(FrenchFace.Timber, 3, EnglishTop.HalfHip, 2, EnglishTimber.Saltires),
            new(FrenchFace.Washed, 4, EnglishTop.Eaves, 0), new(FrenchFace.Cluny, 3, EnglishTop.Coped, 3), new(FrenchFace.Timber, 4, EnglishTop.Gable, 1, EnglishTimber.Chevrons), new(FrenchFace.Stone, 4, EnglishTop.Hip, 0),
            new(FrenchFace.Timber, 3, EnglishTop.Eaves, 4, EnglishTimber.Braces), new(FrenchFace.Washed, 3, EnglishTop.HalfHip, 2), new(FrenchFace.Brick, 4, EnglishTop.Stepped, 0), new(FrenchFace.Timber, 4, EnglishTop.HalfHip, 0, EnglishTimber.Lozenges),
            new(FrenchFace.Stone, 5, EnglishTop.Eaves, 0), new(FrenchFace.Slated, 3, EnglishTop.HalfHip, 0), new(FrenchFace.Field, 3, EnglishTop.Coped, 3), new(FrenchFace.Timber, 4, EnglishTop.Gable, 1, EnglishTimber.Panels)
        ];
        int n = (seed & 0xFFFF) % 16;
        return FrenchStreetHouse("french narrow house", seed, lod, deck[n], 4.4f, 11, 2, false, n % 5 == 2 ? 0 : 1);
    }

    private static KitMesh FrenchTownHouse(int seed, int lod)
    {
        ReadOnlySpan<FrenchPlan> deck =
        [
            new(FrenchFace.Stone, 2, EnglishTop.Hip, 0), new(FrenchFace.Timber, 3, EnglishTop.Gable, 1, EnglishTimber.Studs), new(FrenchFace.Washed, 2, EnglishTop.Eaves, 0), new(FrenchFace.Stone, 3, EnglishTop.Eaves, 0),
            new(FrenchFace.Timber, 2, EnglishTop.Eaves, 2, EnglishTimber.Saltires), new(FrenchFace.Cluny, 3, EnglishTop.Coped, 3), new(FrenchFace.Slated, 3, EnglishTop.Eaves, 0), new(FrenchFace.Timber, 3, EnglishTop.HalfHip, 0, EnglishTimber.Chevrons),
            new(FrenchFace.Brick, 2, EnglishTop.Hip, 0), new(FrenchFace.Washed, 3, EnglishTop.HalfHip, 1), new(FrenchFace.Timber, 4, EnglishTop.Gable, 0, EnglishTimber.Lozenges), new(FrenchFace.Field, 2, EnglishTop.Eaves, 3),
            new(FrenchFace.Stone, 3, EnglishTop.Coped, 0), new(FrenchFace.Timber, 2, EnglishTop.HalfHip, 4, EnglishTimber.Mixed), new(FrenchFace.Washed, 3, EnglishTop.Hip, 0), new(FrenchFace.Timber, 3, EnglishTop.Eaves, 2, EnglishTimber.Panels)
        ];
        int n = (seed & 0xFFFF) % 16;
        return FrenchStreetHouse("french town house", seed, lod, deck[n], 6.5f, 10, n % 5 == 3 ? 2 : 3, n is 0 or 2 or 8 or 13 or 14, n % 3 == 0 ? 2 : 1);
    }

    private static KitMesh FrenchTerracedHouse(int seed, int lod)
    {
        ReadOnlySpan<FrenchPlan> deck =
        [
            new(FrenchFace.Washed, 2, EnglishTop.Eaves, 1), new(FrenchFace.Timber, 3, EnglishTop.Gable, 0, EnglishTimber.Braces), new(FrenchFace.Stone, 3, EnglishTop.Eaves, 0), new(FrenchFace.Timber, 2, EnglishTop.Eaves, 2, EnglishTimber.Studs),
            new(FrenchFace.Washed, 3, EnglishTop.Hip, 0), new(FrenchFace.Slated, 2, EnglishTop.Gable, 0), new(FrenchFace.Timber, 3, EnglishTop.HalfHip, 1, EnglishTimber.Saltires), new(FrenchFace.Cluny, 2, EnglishTop.Eaves, 3),
            new(FrenchFace.Stone, 2, EnglishTop.Coped, 0), new(FrenchFace.Timber, 4, EnglishTop.Gable, 0, EnglishTimber.Studs), new(FrenchFace.Washed, 3, EnglishTop.Eaves, 4), new(FrenchFace.Timber, 3, EnglishTop.Eaves, 1, EnglishTimber.Lozenges),
            new(FrenchFace.Brick, 3, EnglishTop.Eaves, 0), new(FrenchFace.Timber, 2, EnglishTop.HalfHip, 2, EnglishTimber.Mixed), new(FrenchFace.Field, 2, EnglishTop.Eaves, 0), new(FrenchFace.Timber, 3, EnglishTop.Gable, 0, EnglishTimber.Chevrons)
        ];
        int n = (seed & 0xFFFF) % 16;
        return FrenchStreetHouse("french terraced house", seed, lod, deck[n], 5.5f, 10, n % 4 == 1 ? 3 : 2, false, n % 3 == 1 ? 1 : 0);
    }

    /// <summary>A front twice as wide as its neighbours': two families, or one with a cart.</summary>
    private static KitMesh FrenchWideHouse(int seed, int lod)
    {
        ReadOnlySpan<FrenchPlan> deck =
        [
            new(FrenchFace.Stone, 2, EnglishTop.Eaves, 0), new(FrenchFace.Timber, 3, EnglishTop.Twin, 1, EnglishTimber.Studs), new(FrenchFace.Washed, 3, EnglishTop.Eaves, 2), new(FrenchFace.Timber, 2, EnglishTop.Eaves, 0, EnglishTimber.Lozenges),
            new(FrenchFace.Brick, 2, EnglishTop.Eaves, 0), new(FrenchFace.Slated, 3, EnglishTop.Twin, 0), new(FrenchFace.Field, 2, EnglishTop.Eaves, 3), new(FrenchFace.Timber, 3, EnglishTop.Eaves, 1, EnglishTimber.Saltires),
            new(FrenchFace.Stone, 3, EnglishTop.Hip, 0), new(FrenchFace.Timber, 2, EnglishTop.Twin, 0, EnglishTimber.Chevrons), new(FrenchFace.Washed, 2, EnglishTop.Hip, 1), new(FrenchFace.Cluny, 3, EnglishTop.Eaves, 0),
            new(FrenchFace.Timber, 3, EnglishTop.Eaves, 4, EnglishTimber.Mixed), new(FrenchFace.Stone, 2, EnglishTop.Twin, 0), new(FrenchFace.Timber, 2, EnglishTop.Eaves, 2, EnglishTimber.Panels), new(FrenchFace.Washed, 3, EnglishTop.Eaves, 0)
        ];
        int n = (seed & 0xFFFF) % 16;
        return FrenchStreetHouse("french wide house", seed, lod, deck[n], 11, 10, n % 3 == 0 ? 5 : 4, n is 8 or 10, n % 4 == 2 ? 0 : n % 4 == 0 ? 2 : 1, n % 2 == 0);
    }
}
