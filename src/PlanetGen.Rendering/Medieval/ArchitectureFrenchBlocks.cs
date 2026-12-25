using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Which of the larger houses the French build, and in what: the decks that the seeds draw from.
public static partial class Architecture
{
    /// <summary>A house in one of the French manners, under one of the French roofs.</summary>
    /// <param name="cover">As for <see cref="FrenchCovered"/>.</param>
    /// <param name="wealth">0 poor, 1 a craftsman's, 2 a merchant's.</param>
    private static EnglishLook FrenchLookOf(int seed, FrenchFace face, int cover, int paint, int wealth = 1, EnglishTimber frame = EnglishTimber.Studs, bool posts = false)
    {
        var rng = new Rng(seed * 41 + 7);
        FrenchTown t = FrenchCovered(FrenchTown.Of(seed), cover, rng);
        FrenchSkin s = FrenchSkin.Of(face, t, paint);
        bool masonry = !s.Framed && face != FrenchFace.Slated;
        var stone = (paint & 1) == 0 ? KitMaterial.Ashlar : KitMaterial.Rubble;
        return new()
        {
            French = true, Low = masonry || posts ? s.Wall : stone, LowTint = masonry || posts ? s.Tint : t.Block, High = s.Wall, HighTint = s.Tint, Frame = s.Framed ? frame : EnglishTimber.None, Cover = t.Cover, CoverTint = t.Slate,
            Oak = masonry ? t.Oak : s.TrimTint, Dressed = t.Dressed, Paint = t.Shutter, Cloth = t.Banner, Gilt = FrenchGilt, Cut = masonry, LowCut = !posts || masonry, Shut = face == FrenchFace.Washed, Wealth = wealth, Pitch = 1.55f + 0.1f * (paint % 3),
            Stack = masonry && face != FrenchFace.Brick ? face == FrenchFace.Field ? KitMaterial.Rubble : KitMaterial.Ashlar : KitMaterial.Brick, StackTint = face == FrenchFace.Field ? s.Tint : masonry && face != FrenchFace.Brick ? t.Block : Rgb(1, 0.86f, 0.78f)
        };
    }

    private static KitMesh FrenchCornerHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, mark, frame) = n switch
        {
            0 => (FrenchFace.Stone, 4, EnglishTop.Hip, 0, EnglishCorner.Turret, EnglishTimber.None),
            1 => (FrenchFace.Timber, 3, EnglishTop.HalfHip, 2, EnglishCorner.Bay, EnglishTimber.Saltires),
            2 => (FrenchFace.Washed, 3, EnglishTop.Hip, 1, EnglishCorner.Lookout, EnglishTimber.None),
            3 => (FrenchFace.Timber, 3, EnglishTop.Gable, 0, EnglishCorner.Gables, EnglishTimber.Studs),
            4 => (FrenchFace.Timber, 3, EnglishTop.Hip, 0, EnglishCorner.Turret, EnglishTimber.Chevrons),
            5 => (FrenchFace.Field, 2, EnglishTop.Coped, 3, EnglishCorner.Gables, EnglishTimber.None),
            6 => (FrenchFace.Slated, 4, EnglishTop.Hip, 0, EnglishCorner.Turret, EnglishTimber.None),
            7 => (FrenchFace.Timber, 2, EnglishTop.Hip, 1, EnglishCorner.Lookout, EnglishTimber.Braces),
            8 => (FrenchFace.Brick, 3, EnglishTop.Stepped, 0, EnglishCorner.Turret, EnglishTimber.None),
            9 => (FrenchFace.Timber, 3, EnglishTop.Gable, 1, EnglishCorner.Bay, EnglishTimber.Mixed),
            10 => (FrenchFace.Washed, 2, EnglishTop.HalfHip, 2, EnglishCorner.Turret, EnglishTimber.None),
            _ => (FrenchFace.Timber, 3, EnglishTop.Eaves, 4, EnglishCorner.Gables, EnglishTimber.Panels)
        };
        return EnglishCornerHouse("french corner house", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 1, n % 4 == 2 ? 1 : 2, frame), floors, top, mark, (EnglishTrade)(n * 5 % 12));
    }

    private static KitMesh FrenchTowerHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, crest, cover, stair, wing) = n switch
        {
            0 => (FrenchFace.Stone, 5, EnglishKeepTop.Hip, 0, 1, false),
            1 => (FrenchFace.Field, 4, EnglishKeepTop.Loggia, 2, 0, true),
            2 => (FrenchFace.Cluny, 5, EnglishKeepTop.Timber, 1, 0, false),
            3 => (FrenchFace.Field, 5, EnglishKeepTop.Turrets, 0, 0, false),
            4 => (FrenchFace.Brick, 6, EnglishKeepTop.Battlements, 2, 2, false),
            5 => (FrenchFace.Cluny, 4, EnglishKeepTop.Hip, 3, 0, true),
            6 => (FrenchFace.Washed, 5, EnglishKeepTop.Timber, 0, 1, false),
            7 => (FrenchFace.Stone, 4, EnglishKeepTop.Gables, 0, 1, true),
            8 => (FrenchFace.Cluny, 6, EnglishKeepTop.Turrets, 0, 0, false),
            9 => (FrenchFace.Field, 5, EnglishKeepTop.Hip, 4, 2, false),
            10 => (FrenchFace.Stone, 5, EnglishKeepTop.Battlements, 0, 1, false),
            _ => (FrenchFace.Brick, 5, EnglishKeepTop.Loggia, 1, 0, true)
        };
        return EnglishTowerHouse("french tower house", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 2, 2), floors, crest, stair, wing);
    }

    private static KitMesh FrenchArcadeHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, kind, bays, frame) = n switch
        {
            0 => (FrenchFace.Stone, 2, EnglishTop.Eaves, 0, EnglishArcade.Pointed, 3, EnglishTimber.None),
            1 => (FrenchFace.Timber, 2, EnglishTop.Gable, 1, EnglishArcade.Posts, 3, EnglishTimber.Saltires),
            2 => (FrenchFace.Brick, 2, EnglishTop.Eaves, 2, EnglishArcade.Round, 2, EnglishTimber.None),
            3 => (FrenchFace.Timber, 2, EnglishTop.Twin, 0, EnglishArcade.Round, 2, EnglishTimber.Braces),
            4 => (FrenchFace.Field, 2, EnglishTop.Coped, 3, EnglishArcade.Pointed, 2, EnglishTimber.None),
            5 => (FrenchFace.Timber, 2, EnglishTop.HalfHip, 2, EnglishArcade.Posts, 2, EnglishTimber.Braces),
            6 => (FrenchFace.Washed, 3, EnglishTop.Hip, 0, EnglishArcade.Round, 3, EnglishTimber.None),
            7 => (FrenchFace.Slated, 2, EnglishTop.Gable, 0, EnglishArcade.Posts, 3, EnglishTimber.None),
            8 => (FrenchFace.Cluny, 2, EnglishTop.Eaves, 1, EnglishArcade.Pointed, 3, EnglishTimber.None),
            9 => (FrenchFace.Timber, 3, EnglishTop.Eaves, 0, EnglishArcade.Posts, 3, EnglishTimber.Lozenges),
            10 => (FrenchFace.Washed, 2, EnglishTop.Eaves, 4, EnglishArcade.Posts, 2, EnglishTimber.None),
            _ => (FrenchFace.Stone, 2, EnglishTop.Stepped, 0, EnglishArcade.Round, 2, EnglishTimber.None)
        };
        return EnglishArcadeHouse("french arcade house", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 2, n % 3 == 0 ? 2 : 1, frame), floors, top, kind, bays, (EnglishTrade)((n * 7 + 3) % 12));
    }

    private static KitMesh FrenchCourtyardHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, inside, floors, top, cover, both, tower, gallery) = n switch
        {
            0 => (FrenchFace.Stone, FrenchFace.Stone, 2, EnglishTop.Eaves, 0, false, true, 2),
            1 => (FrenchFace.Timber, FrenchFace.Timber, 3, EnglishTop.Eaves, 1, true, false, 1),
            2 => (FrenchFace.Brick, FrenchFace.Washed, 2, EnglishTop.Hip, 0, false, true, 3),
            3 => (FrenchFace.Field, FrenchFace.Timber, 2, EnglishTop.Eaves, 3, true, true, 1),
            4 => (FrenchFace.Timber, FrenchFace.Washed, 2, EnglishTop.Twin, 0, false, true, 2),
            5 => (FrenchFace.Washed, FrenchFace.Timber, 3, EnglishTop.Eaves, 2, false, false, 1),
            6 => (FrenchFace.Stone, FrenchFace.Timber, 2, EnglishTop.Hip, 0, true, true, 3),
            7 => (FrenchFace.Cluny, FrenchFace.Field, 2, EnglishTop.Eaves, 1, false, true, 1),
            8 => (FrenchFace.Timber, FrenchFace.Stone, 2, EnglishTop.Eaves, 0, true, true, 0),
            9 => (FrenchFace.Slated, FrenchFace.Timber, 2, EnglishTop.Twin, 0, false, false, 1),
            10 => (FrenchFace.Washed, FrenchFace.Washed, 2, EnglishTop.Eaves, 4, false, false, 2),
            _ => (FrenchFace.Stone, FrenchFace.Brick, 3, EnglishTop.Eaves, 0, true, true, 0)
        };
        EnglishLook look = FrenchLookOf(seed, face, cover, n * 3, 2, n % 2 == 0 ? EnglishTimber.Studs : EnglishTimber.Saltires);
        return EnglishCourtyardHouse("french courtyard house", seed, lod, look, FrenchLookOf(seed, inside, cover, n * 5 + 3, 1, EnglishTimber.Panels), floors, top, both, tower, gallery);
    }

    private static KitMesh FrenchTenement(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, inside, floors, top, cover, over, frame) = n switch
        {
            0 => (FrenchFace.Timber, FrenchFace.Washed, 3, EnglishTop.Gable, 0, 1, EnglishTimber.Braces),
            1 => (FrenchFace.Washed, FrenchFace.Timber, 4, EnglishTop.HalfHip, 1, 0, EnglishTimber.Braces),
            2 => (FrenchFace.Washed, FrenchFace.Washed, 4, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            3 => (FrenchFace.Timber, FrenchFace.Field, 4, EnglishTop.Gable, 2, 0, EnglishTimber.Panels),
            4 => (FrenchFace.Slated, FrenchFace.Timber, 4, EnglishTop.Gable, 0, 4, EnglishTimber.Braces),
            5 => (FrenchFace.Brick, FrenchFace.Timber, 4, EnglishTop.Eaves, 1, 1, EnglishTimber.None),
            6 => (FrenchFace.Timber, FrenchFace.Timber, 4, EnglishTop.HalfHip, 4, 4, EnglishTimber.Panels),
            7 => (FrenchFace.Field, FrenchFace.Timber, 5, EnglishTop.Eaves, 0, 2, EnglishTimber.Saltires),
            8 => (FrenchFace.Washed, FrenchFace.Washed, 4, EnglishTop.HalfHip, 2, 0, EnglishTimber.None),
            9 => (FrenchFace.Timber, FrenchFace.Field, 3, EnglishTop.Gable, 0, 2, EnglishTimber.Mixed),
            10 => (FrenchFace.Field, FrenchFace.Field, 4, EnglishTop.Eaves, 1, 1, EnglishTimber.None),
            _ => (FrenchFace.Washed, FrenchFace.Slated, 4, EnglishTop.HalfHip, 0, 1, EnglishTimber.None)
        };
        return EnglishTenement("french tenement", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 3, 0, frame, n % 3 == 0), FrenchLookOf(seed + 1, inside, over, n * 5 + 1, 0, EnglishTimber.Braces), floors, top, n % 4);
    }
}
