// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the richest of a French town live, and where the peasants outside it do.
public static partial class Architecture
{
    /// <summary>
    /// Dressed stones up the two corners of a front, long and short by turns.
    /// </summary>
    /// <param name="around">Whether they are seen on the sides of the house as well.</param>
    private static void FrenchQuoins(Mason m, in FrenchTown t, float hw, float front, float top, bool around, float foot = 0)
    {
        if (m.Far) return;
        int count = m.Near ? (int)((top - foot) / 0.62f) : 1;
        for (int i = 0; i < count; i++)
        {
            float a = foot + (top - foot) * i / count, b = foot + (top - foot) * (i + 1) / count, w = m.Middle ? 0.34f : i % 2 == 0 ? 0.46f : 0.28f, u = m.Middle ? 0.34f : 0.74f - w, o = 0.05f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = s * hw, e = around ? s * o : 0;
                if (around) m.Box(KitMaterial.Ashlar, t.Dressed, new(Math.Min(x - s * w, x + e), a, front - u), new(Math.Max(x - s * w, x + e), b, front + o), a == 0 ? Sides.Bottom : Sides.None);
                else m.Box(KitMaterial.Ashlar, t.Dressed, new(Math.Min(x - s * w, x), a, front), new(Math.Max(x - s * w, x), b, front + o), a == 0 ? Sides.Bottom | Sides.Back : Sides.Back);
            }
        }
    }

    // ---- The merchant's house -----------------------------------------------------------------------

    /// <summary>Where the stairs of a rich man's house are, which he shows as others show a coat of arms.</summary>
    private enum FrenchStair
    {
        /// <summary>In a round tower at one corner.</summary>
        Corner,
        /// <summary>In an eight-sided one before the front, with the door in its foot.</summary>
        Front,
        /// <summary>Inside; a pair of turrets hangs on the corners instead.</summary>
        Turrets
    }

    private static KitMesh FrenchMerchantHouse(int seed, int lod)
    {
        const string name = "french merchant house";
        return ((seed & 0xFFFF) % 12) switch
        {
            0 => FrenchHotel(seed, lod, FrenchStair.Corner, false, 0, 3, 1),
            1 => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Timber, 4, EnglishTop.Twin, 2, EnglishTimber.Saltires), 9, 13, 4, false, 2, true),
            2 => FrenchHotel(seed, lod, FrenchStair.Turrets, false, 1, 3, 1, wash: true),
            3 => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Cluny, 3, EnglishTop.Coped, 3), 9, 13, 3, false, 2),
            4 => FrenchHotel(seed, lod, FrenchStair.Front, true, 0, 3, 2),
            5 => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Timber, 4, EnglishTop.HalfHip, 1), 9, 13, 4, false, 2),
            6 => FrenchHotel(seed, lod, FrenchStair.Turrets, true, 0, 2, 1),
            7 => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Brick, 3, EnglishTop.Eaves, 0), 9, 13, 4, false, 2, true),
            8 => FrenchHotel(seed, lod, FrenchStair.Corner, true, 2, 3, 1, true, true),
            9 => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Slated, 4, EnglishTop.Gable, 0), 9, 13, 3, false, 2),
            10 => FrenchHotel(seed, lod, FrenchStair.Front, false, 3, 2, 1),
            _ => FrenchStreetHouse(name, seed, lod, new(FrenchFace.Timber, 3, EnglishTop.Eaves, 0, EnglishTimber.Lozenges), 9, 13, 4, false, 2, true)
        };
    }

    /// <summary>
    /// The house of a merchant who lends money to the king, after Jacques Coeur's at Bourges: smooth
    /// stone, great dormers, and a wing behind for the counting-house.
    /// </summary>
    /// <param name="cover">As for <see cref="FrenchCovered"/>.</param>
    /// <param name="gallery">Whether its tower ends in a room that stands out on brackets.</param>
    /// <param name="wash">Limewashed, rather than of bare stone.</param>
    private static KitMesh FrenchHotel(int seed, int lod, FrenchStair stair, bool tall, int cover, int bays, int dormers, bool gallery = false, bool wash = false)
    {
        var rng = new Rng(seed);
        var m = new Mason("french merchant house", seed, lod);
        FrenchTown t = FrenchCovered(FrenchTown.Of(seed), cover, rng);
        if (wash) t = t with { Stone = Choose(rng, [Rgb(1, 0.86f, 0.70f), Rgb(1, 0.92f, 0.72f), Rgb(0.98f, 0.80f, 0.68f)]) };
        float side = Chance(rng, 0.5f) ? 1 : -1, high = Draw(rng, 7.0f, 7.6f) + (tall ? 2.9f : 0), hw = stair == FrenchStair.Turrets ? 3.46f : 4.05f, front = 5.9f, z0 = -0.9f, rise = Draw(rng, 5.8f, 7.4f);
        float[] floors = tall ? [3.7f, 7.0f] : [3.7f];
        // To the street, and behind it a wing along one side of a little court.
        FrenchBuild(m, t, new FrenchRange(-hw, hw, z0, front, high, rise, true)
        {
            Floors = floors, Bays = [bays, 1, 2, 1], Dormers = [dormers, 0, 0, 0], Stacks = 2, Shown = 1, Gate = null, Arcade = -1
        });
        float wing = 5.2f, a = side * (hw - wing), b = side * hw;
        FrenchBuild(m, t, new FrenchRange(Math.Min(a, b), Math.Max(a, b), -6.4f, z0, high - 2.2f, 4.6f, false) { Floors = [3.2f], Bays = [0, side > 0 || tall ? 0 : 1, 1, side > 0 && !tall ? 1 : 0], Dormers = [0, 0, 0, 0] });
        // The door is a dressed arch laid on the front, where the middle window of the street floor would be.
        var f = new Facade(new(0, 0, front), Vector3.UnitX);
        float turret = stair == FrenchStair.Corner ? -side * 2.78f : side * 1.6f, r = stair == FrenchStair.Front ? 1.45f : 1.35f;
        if (stair == FrenchStair.Front)
        {
            // The stair stands before the front, its door at the foot.
            FrenchTour(m, t, turret, front - 0.3f, r, high + 2.4f, 5.6f, FrenchCrown.Plain, 8, 0.15f, false, 1.4f);
            FrenchFootDoor(m, t, turret, front - 0.3f, r, 0.15f, 8, 0, 0.95f, 2.2f);
            for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, turret, front - 0.3f, r, FrenchSides(m, 8), (i % 2 == 0 ? 1 : -1) * MathF.PI / 4, 3.0f + i * (high - 2.0f) / 4, 0.6f, 1.5f);
        }
        else
        {
            float foot = stair == FrenchStair.Corner ? 0 : 3.9f, up = high + (stair == FrenchStair.Corner ? 2.6f : 1.6f);
            if (stair == FrenchStair.Corner) FrenchTour(m, t, turret, front - 0.4f, r, up, 5.4f, gallery ? FrenchCrown.Gallery : FrenchCrown.Plain, 12, 0.2f, true, 1.4f);
            else
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // A pair of turrets hung on the corners.
                    int n = m.Pick(8, 8, 5);
                    m.Lathe(FrenchWall, t.Stone, s * hw, front, n, m.Far ? [new(0.05f, foot - 0.8f), new(0.8f, foot + 0.5f), new(0.8f, up)] : [new(0.05f, foot - 1.2f), new(0.6f, foot - 0.4f), new(0.8f, foot + 0.5f), new(0.8f, up)], true, 0.5f);
                    FrenchHat(m, s * hw, front, 0.8f, up, 4.0f, t.Slate, n, true, 0.22f, 1.2f, t.Cover);
                    FrenchTowerLight(m, t, s * hw, front, 0.8f, n, s * 0.5f, foot + 1.4f, 0.3f, 1.3f);
                }
            if (stair == FrenchStair.Corner) for (int i = 0; i < 3; i++) FrenchTowerLight(m, t, turret, front - 0.4f, r, FrenchSides(m, 12), -side * 0.4f, 2.0f + i * (up - 3.0f) / 3, 0.36f, 1.4f);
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
        m.Anchor("torch", f.At(stair == FrenchStair.Front ? turret - side * 1.7f : 1.5f, 2.3f, 0.15f), f.Out);
        if (m.Near) m.Slab(f, KitMaterial.Cloth, t.Banner, stair == FrenchStair.Front ? -side * 1.2f - 0.4f : -0.4f, stair == FrenchStair.Front ? -side * 1.2f + 0.4f : 0.4f, 3.95f, 5.0f, 0.24f, default, 0.2f);
        FrenchGirdle(m, -hw, hw, z0, front, 3.6f, 0.2f, 0.12f, t.Dressed, 1);
        m.Mesh.Footprint = new(4.5f, 6.4f);
        return m.Mesh;
    }

    // ---- In the country -----------------------------------------------------------------------------

    private static KitMesh FrenchCottage(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 16;
        var (face, cover, top, plan, breast, frame) = n switch
        {
            0 => (FrenchFace.Field, 0, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.None),
            1 => (FrenchFace.Field, 3, EnglishTop.Hip, EnglishFarm.Plain, false, EnglishTimber.None),
            2 => (FrenchFace.Timber, 5, EnglishTop.Hip, EnglishFarm.Plain, false, EnglishTimber.Studs),
            3 => (FrenchFace.Washed, 0, EnglishTop.Eaves, EnglishFarm.Plain, true, EnglishTimber.None),
            4 => (FrenchFace.Timber, 1, EnglishTop.Eaves, EnglishFarm.Outshot, false, EnglishTimber.Saltires),
            5 => (FrenchFace.Field, 5, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.None),
            6 => (FrenchFace.Stone, 0, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            7 => (FrenchFace.Timber, 5, EnglishTop.Eaves, EnglishFarm.Plain, true, EnglishTimber.Braces),
            8 => (FrenchFace.Washed, 2, EnglishTop.Eaves, EnglishFarm.Outshot, false, EnglishTimber.None),
            9 => (FrenchFace.Field, 0, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.None),
            10 => (FrenchFace.Timber, 4, EnglishTop.HalfHip, EnglishFarm.Plain, false, EnglishTimber.Panels),
            11 => (FrenchFace.Field, 1, EnglishTop.Eaves, EnglishFarm.Plain, true, EnglishTimber.None),
            12 => (FrenchFace.Brick, 0, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.None),
            13 => (FrenchFace.Washed, 5, EnglishTop.Hip, EnglishFarm.Outshot, false, EnglishTimber.None),
            14 => (FrenchFace.Timber, 0, EnglishTop.Gable, EnglishFarm.Plain, false, EnglishTimber.Lozenges),
            _ => (FrenchFace.Field, 3, EnglishTop.Eaves, EnglishFarm.Porch, false, EnglishTimber.None)
        };
        EnglishLook k = FrenchLookOf(seed, face, cover, n * 3 + 1, n % 4 == 3 ? 0 : 1, frame, true) with { Shut = face is FrenchFace.Field or FrenchFace.Washed };
        return EnglishHomestead("french cottage", seed, lod, k, n % 3 == 0 ? k : FrenchLookOf(seed, FrenchFace.Field, cover == 5 ? 0 : cover, 0, 0), 7, 5.5f, 1, top, plan, breast);
    }

    /// <summary>A longère: house, byre and barn in one line, with its back to the wind from the sea.</summary>
    private static KitMesh FrenchLonghouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 16;
        var (face, cover, floors, top, plan, breast, frame) = n switch
        {
            0 => (FrenchFace.Field, 0, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            1 => (FrenchFace.Field, 5, 1, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.None),
            2 => (FrenchFace.Timber, 5, 1, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.Studs),
            3 => (FrenchFace.Washed, 0, 1, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None),
            4 => (FrenchFace.Field, 1, 2, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.None),
            5 => (FrenchFace.Timber, 1, 1, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.Braces),
            6 => (FrenchFace.Stone, 0, 1, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            7 => (FrenchFace.Field, 3, 1, EnglishTop.Eaves, EnglishFarm.Oven, true, EnglishTimber.None),
            8 => (FrenchFace.Brick, 0, 1, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.None),
            9 => (FrenchFace.Timber, 5, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.Saltires),
            10 => (FrenchFace.Field, 0, 2, EnglishTop.Eaves, EnglishFarm.Outshot, false, EnglishTimber.None),
            11 => (FrenchFace.Washed, 5, 1, EnglishTop.Hip, EnglishFarm.Oven, false, EnglishTimber.None),
            12 => (FrenchFace.Field, 0, 1, EnglishTop.Eaves, EnglishFarm.Wing, true, EnglishTimber.None),
            13 => (FrenchFace.Washed, 2, 2, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            14 => (FrenchFace.Timber, 0, 1, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.Panels),
            _ => (FrenchFace.Field, 4, 1, EnglishTop.Eaves, EnglishFarm.Porch, true, EnglishTimber.None)
        };
        EnglishLook k = FrenchLookOf(seed, face, cover, n * 5 + 2, n % 4 == 1 ? 0 : 1, frame, true) with { Shut = face is FrenchFace.Field or FrenchFace.Washed };
        return EnglishHomestead("french longhouse", seed, lod, k, n % 3 == 0 ? k with { Wealth = 0 } : FrenchLookOf(seed, FrenchFace.Field, cover == 5 && n % 2 == 0 ? 0 : cover, 0, 0), 18, 6, floors, top, plan, breast);
    }

    /// <summary>A house of the south: washed the colours of the earth, under a roof almost flat, for it hardly rains.</summary>
    private static KitMesh FrenchPlasterHouse(int seed, int lod)
    {
        ReadOnlySpan<FrenchPlan> deck =
        [
            new(FrenchFace.Washed, 2, EnglishTop.Eaves, 2, Pitch: 0.55f), new(FrenchFace.Washed, 3, EnglishTop.Hip, 2, Pitch: 0.5f), new(FrenchFace.Field, 2, EnglishTop.Eaves, 2, Pitch: 0.55f), new(FrenchFace.Washed, 2, EnglishTop.Gable, 1, Pitch: 0.55f),
            new(FrenchFace.Washed, 1, EnglishTop.Eaves, 2, Pitch: 0.6f), new(FrenchFace.Stone, 2, EnglishTop.Hip, 1, Pitch: 0.55f), new(FrenchFace.Washed, 2, EnglishTop.Hip, 0), new(FrenchFace.Washed, 3, EnglishTop.Eaves, 2, Pitch: 0.5f),
            new(FrenchFace.Field, 1, EnglishTop.Hip, 3, Pitch: 0.8f), new(FrenchFace.Washed, 2, EnglishTop.Coped, 2, Pitch: 0.6f), new(FrenchFace.Washed, 2, EnglishTop.Eaves, 0), new(FrenchFace.Field, 3, EnglishTop.Eaves, 1, Pitch: 0.55f),
            new(FrenchFace.Washed, 2, EnglishTop.Twin, 2, Pitch: 0.7f), new(FrenchFace.Washed, 1, EnglishTop.Gable, 2, Pitch: 0.55f), new(FrenchFace.Stone, 3, EnglishTop.Eaves, 2, Pitch: 0.5f), new(FrenchFace.Washed, 2, EnglishTop.HalfHip, 5)
        ];
        int n = (seed & 0xFFFF) % 16;
        return FrenchStreetHouse("french plaster house", seed, lod, deck[n], 8, 9, n % 3 == 1 ? 4 : 3, true, n % 4 == 0 ? 0 : 1);
    }

    private static KitMesh FrenchFarmhouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        // Every other one has a dovecote, which only a farmer with land of his own might keep.
        if (n % 2 == 0) return FrenchDovecote(seed, lod, (n / 2) switch { 0 => 0, 1 => 5, 2 => 2, 3 => 3, 4 => 0, _ => 1 }, n is 2 or 8, n % 4 == 0);
        var (face, cover, floors, top, plan, breast, frame) = n switch
        {
            1 => (FrenchFace.Timber, 5, 1, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.Studs),
            3 => (FrenchFace.Field, 0, 2, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            5 => (FrenchFace.Timber, 1, 2, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.Saltires),
            7 => (FrenchFace.Washed, 0, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            9 => (FrenchFace.Brick, 0, 2, EnglishTop.Hip, EnglishFarm.Outshot, false, EnglishTimber.None),
            _ => (FrenchFace.Field, 2, 2, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None)
        };
        EnglishLook k = FrenchLookOf(seed, face, cover, n * 3 + 2, n % 4 == 3 ? 2 : 1, frame, true) with { Shut = face is FrenchFace.Field or FrenchFace.Washed };
        return EnglishHomestead("french farmhouse", seed, lod, k, FrenchLookOf(seed, FrenchFace.Field, cover == 5 ? 0 : cover, 0, 0), 11, 6.5f, floors, top, plan, breast);
    }

    /// <summary>A farm in one long low range, a cart door at one end and at the other the pigeons.</summary>
    /// <param name="cover">As for <see cref="FrenchCovered"/>.</param>
    /// <param name="framed">Of oak and daub, rather than of field stone.</param>
    private static KitMesh FrenchDovecote(int seed, int lod, int cover, bool framed, bool round)
    {
        var rng = new Rng(seed);
        var m = new Mason("french farmhouse", seed, lod);
        // What is too steep or too small to thatch has slate.
        FrenchTown bare = FrenchTown.Of(seed), t = FrenchCovered(bare, cover, rng), hard = cover == 5 ? FrenchCovered(bare, 0, rng) : t;
        FrenchSkin v = FrenchSkin.Of(framed ? FrenchFace.Timber : FrenchFace.Field, t, seed & 0xFFFF);
        bool thatch = cover == 5;
        if (framed) t = t with { Oak = v.TrimTint };
        float side = Chance(rng, 0.5f) ? 1 : -1, tw = 2.9f, w = 8.2f, d = Draw(rng, 5.5f, 6.0f), h = Draw(rng, 2.7f, 3.0f), rise = d / 2 * (thatch ? 1.35f : cover == 3 ? 1.45f : 1.2f);
        float cx = side * 1.0f, hw = w / 2, hd = d / 2;
        uint wall = framed && m.Far ? Distant(v.Tint, t.Oak) : v.Tint;
        KitMaterial frame = framed ? KitMaterial.Timber : KitMaterial.Ashlar;
        uint dressed = framed ? t.Oak : t.Dressed;
        using (m.At(cx, 0, 0))
        {
            var glass = new Opening(0, 0.95f, 0.85f, 1.05f) { FrameMaterial = frame, FrameTint = dressed, Frame = 0.13f, Uprights = 1, Levels = 1, Shutters = framed ? 0 : t.Shutter, Depth = 0.14f };
            float cart = side * (hw - 1.7f), door = -side * w * 0.12f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                float wide = s % 2 == 0 ? w : d;
                List<Opening> holes = s switch
                {
                    0 =>
                    [
                        new Opening(door, 0, 1.0f, 2.05f, framed ? Head.Flat : Head.Round, Fill.Door) { Tint = t.Shutter, FrameMaterial = frame, FrameTint = dressed, Frame = 0.15f, Depth = 0.18f },
                        glass with { X = door + side * 1.75f }, glass with { X = door - side * 1.75f },
                        new Opening(cart, 0, 2.1f, 2.35f, framed ? Head.Flat : Head.Round, Fill.Door) { Tint = t.Oak, FrameMaterial = frame, FrameTint = dressed, Frame = 0.2f, Depth = 0.25f }
                    ],
                    2 => [glass with { X = w * 0.25f, Shutters = 0 }, glass with { X = -w * 0.2f, Shutters = 0 }],
                    _ => s == (side > 0 ? 1 : 3) ? [glass with { X = 0, Y = h + 0.5f, W = 0.6f, H = 0.8f, Shutters = 0 }] : []
                };
                if (s % 2 == 1) m.Gable(f, wide, h, rise, holes, v.Wall, wall); else m.Wall(f, wide, h, holes, v.Wall, wall);
                if (!framed) continue;
                Framing(m, f, wide, h, holes, s % 2 == 0 ? 7 : 3, s == 0 ? 0 : 1, t.Oak, false, s != 0);
                if (s % 2 == 1) GableFraming(m, f, wide, h, rise, t.Oak);
            }
            if (framed) CornerPosts(m, -hw, hw, -hd, hd, 0, h, t.Oak);
            Step(m, door, hd, 1.4f, t.Dressed);
            using (m.At(0, 0, 0, QuarterTurn))
                m.Roof(new RoofPlan(d, -hw, hw, h, rise)
                {
                    Material = t.Cover, Tint = t.Slate, EdgeTint = t.Oak, GableMaterial = v.Wall, GableTint = wall, Sag = Draw(rng, 0.03f, 0.12f), Along = thatch ? 6 : 3, Up = thatch ? 3 : 1,
                    Thick = thatch ? 0.32f : 0.11f, Eave = thatch ? 0.42f : 0.28f, Undercut = thatch ? 0.14f : 0, Kick = 0.1f, VergeFront = thatch ? 0.26f : 0.1f, VergeBack = thatch ? 0.26f : 0.1f
                });
            float slope = rise / hd;
            var like = new RoofPlan(1, 0, 1, 0, 1) { Material = hard.Cover, Tint = hard.Slate };
            foreach (float x in (ReadOnlySpan<float>)[cart, door - side * 1.1f])
                Dormer(m, x, hd - 0.35f, h + 0.35f * slope + (thatch ? 0.35f : 0.12f), slope, 1.4f, 1.25f, FrenchWall, framed ? v.Tint : t.Stone, t.Oak, like);
            Chimney(m, -side * w * 0.1f, -0.2f, h + rise * 0.55f, h + rise + 0.95f, 1.2f, 0.72f, KitMaterial.Rubble, framed ? t.Block : v.Tint);
        }
        {
            // The dovecote: a string course that rats cannot climb, a row of holes under the eaves.
            float x = -side * (5.2f - tw / 2), z = hd - tw / 2 - 0.4f, high = Draw(rng, 5.6f, 6.6f), cap = round ? 3.4f : 3.0f;
            KitMaterial stone = KitMaterial.Rubble;
            uint tint = framed ? t.Block : v.Tint;
            if (round)
            {
                int n = m.Pick(16, 10, 6);
                float r = tw / 2;
                m.Lathe(stone, tint, x, z, n, [new(r, 0), new(r, high)], true, 0.5f);
                if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(r - 0.01f, high - 2.0f), new(r + 0.14f, high - 1.9f), new(r + 0.14f, high - 1.78f), new(r - 0.01f, high - 1.7f)], true, 0.5f);
                FrenchHat(m, x, z, r, high, cap, hard.Slate, n, true, 0.28f, 1.1f, hard.Cover);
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
                FrenchComble(m, hard, x, z, tw, tw, high, cap, true, 1.1f, false, 1);
            }
        }
        m.Mesh.Footprint = new(5.5f, 3.25f);
        return m.Mesh;
    }
}
