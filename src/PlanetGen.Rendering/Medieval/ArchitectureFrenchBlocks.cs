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
            9 => (FrenchFace.Timber, 3, EnglishTop.Gable, 1, EnglishCorner.Bay, EnglishTimber.Lozenges),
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
}
