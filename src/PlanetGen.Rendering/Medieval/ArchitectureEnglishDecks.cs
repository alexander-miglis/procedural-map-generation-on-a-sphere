namespace PlanetGen.Rendering.Medieval;

// Which of the larger houses and the workplaces the English build, and in what: the decks that the seeds draw from.
public static partial class Architecture
{
    private static KitMesh EnglishCornerHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, mark, frame) = n switch
        {
            0 => (EnglishFace.Timber, 3, EnglishTop.Gable, 0, EnglishCorner.Bay, EnglishTimber.Studs),
            1 => (EnglishFace.Brick, 3, EnglishTop.Stepped, 1, EnglishCorner.Gables, EnglishTimber.None),
            2 => (EnglishFace.Timber, 3, EnglishTop.HalfHip, 0, EnglishCorner.Gables, EnglishTimber.Panels),
            3 => (EnglishFace.Gold, 3, EnglishTop.Coped, 2, EnglishCorner.Gables, EnglishTimber.None),
            4 => (EnglishFace.Plaster, 3, EnglishTop.Hip, 0, EnglishCorner.Lookout, EnglishTimber.None),
            5 => (EnglishFace.Timber, 3, EnglishTop.Gable, 3, EnglishCorner.Bay, EnglishTimber.Chevrons),
            6 => (EnglishFace.Nogged, 3, EnglishTop.HalfHip, 0, EnglishCorner.Bay, EnglishTimber.Braces),
            7 => (EnglishFace.Grey, 3, EnglishTop.Coped, 3, EnglishCorner.Turret, EnglishTimber.None),
            8 => (EnglishFace.Timber, 2, EnglishTop.Hip, 4, EnglishCorner.Bay, EnglishTimber.Panels),
            9 => (EnglishFace.Hung, 3, EnglishTop.Hip, 0, EnglishCorner.Bay, EnglishTimber.None),
            10 => (EnglishFace.Timber, 3, EnglishTop.Eaves, 1, EnglishCorner.Gables, EnglishTimber.Braces),
            _ => (EnglishFace.Flint, 2, EnglishTop.Hip, 0, EnglishCorner.Turret, EnglishTimber.None)
        };
        return EnglishCornerHouse("english corner house", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 1, n % 4 == 2 ? 1 : 2, frame, n % 5 == 0), floors, top, mark, (EnglishTrade)(n * 5 % 12));
    }

    /// <summary>The peles of the border, and what a merchant with a feud builds in imitation.</summary>
    private static KitMesh EnglishTowerHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, crest, cover, stair, wing) = n switch
        {
            0 => (EnglishFace.Grey, 4, EnglishKeepTop.Battlements, 3, 0, true),
            1 => (EnglishFace.Brick, 5, EnglishKeepTop.Battlements, 0, 2, false),
            2 => (EnglishFace.Gold, 5, EnglishKeepTop.Gables, 2, 1, false),
            3 => (EnglishFace.Grey, 5, EnglishKeepTop.Timber, 0, 0, false),
            4 => (EnglishFace.Flint, 4, EnglishKeepTop.Hip, 0, 2, true),
            5 => (EnglishFace.Grey, 6, EnglishKeepTop.Gables, 3, 1, false),
            6 => (EnglishFace.Brick, 4, EnglishKeepTop.Gables, 1, 1, true),
            7 => (EnglishFace.Gold, 5, EnglishKeepTop.Battlements, 2, 2, false),
            8 => (EnglishFace.Grey, 4, EnglishKeepTop.Hip, 5, 0, true),
            9 => (EnglishFace.Flint, 5, EnglishKeepTop.Battlements, 0, 1, false),
            10 => (EnglishFace.Brick, 5, EnglishKeepTop.Timber, 0, 0, true),
            _ => (EnglishFace.Gold, 4, EnglishKeepTop.Turrets, 3, 0, false)
        };
        return EnglishTowerHouse("english tower house", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 2, 2), floors, crest, stair, wing);
    }

    /// <summary>The Rows of Chester and the butterwalks of Devon.</summary>
    private static KitMesh EnglishArcadeHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, kind, bays, frame) = n switch
        {
            0 => (EnglishFace.Timber, 2, EnglishTop.Gable, 0, EnglishArcade.Posts, 3, EnglishTimber.Lozenges),
            1 => (EnglishFace.Hung, 2, EnglishTop.Eaves, 1, EnglishArcade.Posts, 3, EnglishTimber.None),
            2 => (EnglishFace.Gold, 2, EnglishTop.Coped, 2, EnglishArcade.Round, 2, EnglishTimber.None),
            3 => (EnglishFace.Timber, 2, EnglishTop.Twin, 0, EnglishArcade.Posts, 3, EnglishTimber.Studs),
            4 => (EnglishFace.Brick, 2, EnglishTop.Eaves, 0, EnglishArcade.Round, 3, EnglishTimber.None),
            5 => (EnglishFace.Timber, 3, EnglishTop.Gable, 3, EnglishArcade.Posts, 2, EnglishTimber.Braces),
            6 => (EnglishFace.Plaster, 2, EnglishTop.HalfHip, 1, EnglishArcade.Posts, 3, EnglishTimber.None),
            7 => (EnglishFace.Grey, 2, EnglishTop.Eaves, 3, EnglishArcade.Pointed, 2, EnglishTimber.None),
            8 => (EnglishFace.Timber, 2, EnglishTop.Eaves, 0, EnglishArcade.Round, 2, EnglishTimber.Studs),
            9 => (EnglishFace.Nogged, 2, EnglishTop.Gable, 0, EnglishArcade.Posts, 2, EnglishTimber.Panels),
            10 => (EnglishFace.Timber, 2, EnglishTop.HalfHip, 4, EnglishArcade.Posts, 2, EnglishTimber.Braces),
            _ => (EnglishFace.Flint, 2, EnglishTop.Stepped, 0, EnglishArcade.Pointed, 2, EnglishTimber.None)
        };
        return EnglishArcadeHouse("english arcade house", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 2, n % 3 == 0 ? 2 : 1, frame), floors, top, kind, bays, (EnglishTrade)((n * 7 + 3) % 12));
    }

    private static KitMesh EnglishCourtyardHouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, inside, floors, top, cover, both, tower, gallery) = n switch
        {
            0 => (EnglishFace.Timber, EnglishFace.Timber, 2, EnglishTop.Eaves, 0, true, false, 1),
            1 => (EnglishFace.Brick, EnglishFace.Brick, 2, EnglishTop.Eaves, 1, false, true, 0),
            2 => (EnglishFace.Gold, EnglishFace.Gold, 2, EnglishTop.Twin, 2, true, true, 0),
            3 => (EnglishFace.Plaster, EnglishFace.Timber, 3, EnglishTop.Eaves, 0, false, false, 2),
            4 => (EnglishFace.Timber, EnglishFace.Plaster, 3, EnglishTop.Twin, 3, false, false, 1),
            5 => (EnglishFace.Grey, EnglishFace.Timber, 2, EnglishTop.Eaves, 3, false, true, 3),
            6 => (EnglishFace.Nogged, EnglishFace.Timber, 2, EnglishTop.Eaves, 0, true, false, 2),
            7 => (EnglishFace.Timber, EnglishFace.Timber, 2, EnglishTop.Hip, 5, false, false, 0),
            8 => (EnglishFace.Flint, EnglishFace.Brick, 2, EnglishTop.Eaves, 0, false, true, 1),
            9 => (EnglishFace.Hung, EnglishFace.Timber, 2, EnglishTop.Hip, 0, true, false, 1),
            10 => (EnglishFace.Timber, EnglishFace.Nogged, 3, EnglishTop.Eaves, 1, false, true, 2),
            _ => (EnglishFace.Brick, EnglishFace.Timber, 2, EnglishTop.Twin, 0, true, true, 3)
        };
        EnglishLook look = EnglishLookOf(seed, face, cover, n * 3, 2, n % 2 == 0 ? EnglishTimber.Studs : EnglishTimber.Chevrons);
        return EnglishCourtyardHouse("english courtyard house", seed, lod, look, EnglishLookOf(seed, inside, cover, n * 5 + 3, 1, EnglishTimber.Panels), floors, top, both, tower, gallery);
    }

    private static KitMesh EnglishTenement(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, inside, floors, top, cover, over, frame) = n switch
        {
            0 => (EnglishFace.Timber, EnglishFace.Boarded, 3, EnglishTop.Gable, 0, 1, EnglishTimber.Braces),
            1 => (EnglishFace.Boarded, EnglishFace.Timber, 4, EnglishTop.HalfHip, 1, 0, EnglishTimber.Braces),
            2 => (EnglishFace.Plaster, EnglishFace.Brick, 4, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            3 => (EnglishFace.Timber, EnglishFace.Plaster, 3, EnglishTop.Gable, 3, 0, EnglishTimber.Panels),
            4 => (EnglishFace.Brick, EnglishFace.Boarded, 4, EnglishTop.Eaves, 0, 1, EnglishTimber.None),
            5 => (EnglishFace.Hung, EnglishFace.Timber, 4, EnglishTop.Gable, 1, 0, EnglishTimber.None),
            6 => (EnglishFace.Timber, EnglishFace.Boarded, 4, EnglishTop.HalfHip, 5, 4, EnglishTimber.Panels),
            7 => (EnglishFace.Grey, EnglishFace.Boarded, 5, EnglishTop.Eaves, 3, 0, EnglishTimber.None),
            8 => (EnglishFace.Boarded, EnglishFace.Boarded, 4, EnglishTop.Gable, 0, 0, EnglishTimber.None),
            9 => (EnglishFace.Timber, EnglishFace.Grey, 3, EnglishTop.Gable, 4, 3, EnglishTimber.Mixed),
            10 => (EnglishFace.Flint, EnglishFace.Plaster, 4, EnglishTop.Eaves, 0, 1, EnglishTimber.None),
            _ => (EnglishFace.Plaster, EnglishFace.Timber, 4, EnglishTop.HalfHip, 0, 5, EnglishTimber.None)
        };
        return EnglishTenement("english tenement", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 3, 0, frame, n % 3 == 0), EnglishLookOf(seed + 1, inside, over, n * 5 + 1, 0, EnglishTimber.Braces), floors, top, n == 0 ? 1 : (n + 2) % 4);
    }

    // ---- Where the town works: it knows five of each, so the first five differ most ----------------

    private static KitMesh EnglishBakery(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 8;
        var (face, floors, top, cover, plan, shop, trade, frame) = n switch
        {
            0 => (EnglishFace.Timber, 2, EnglishTop.Gable, 0, 0, EnglishShop.Hatch, EnglishTrade.Loaf, EnglishTimber.Studs),
            1 => (EnglishFace.Brick, 2, EnglishTop.Eaves, 1, 1, EnglishShop.Twin, EnglishTrade.Loaf, EnglishTimber.None),
            2 => (EnglishFace.Gold, 2, EnglishTop.Coped, 2, 2, EnglishShop.Arches, EnglishTrade.Loaf, EnglishTimber.None),
            3 => (EnglishFace.Plaster, 2, EnglishTop.HalfHip, 4, 0, EnglishShop.Hatch, EnglishTrade.Pretzel, EnglishTimber.None),
            4 => (EnglishFace.Timber, 3, EnglishTop.Gable, 3, 1, EnglishShop.Twin, EnglishTrade.Loaf, EnglishTimber.Lozenges),
            5 => (EnglishFace.Boarded, 2, EnglishTop.Eaves, 0, 0, EnglishShop.Hatch, EnglishTrade.Loaf, EnglishTimber.None),
            6 => (EnglishFace.Nogged, 2, EnglishTop.HalfHip, 0, 2, EnglishShop.Twin, EnglishTrade.Pretzel, EnglishTimber.Braces),
            _ => (EnglishFace.Flint, 2, EnglishTop.Eaves, 0, 1, EnglishShop.Hatch, EnglishTrade.Loaf, EnglishTimber.None)
        };
        return EnglishBakery("english bakery", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 1, 1, frame), floors, top, plan, shop, trade);
    }

    /// <summary>The round kilns are those of Kent.</summary>
    private static KitMesh EnglishBrewery(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, floors, top, cover, plan, round, frame) = n switch
        {
            0 => (EnglishFace.Brick, 2, EnglishTop.Eaves, 0, 1, true, EnglishTimber.None),
            1 => (EnglishFace.Boarded, 3, EnglishTop.HalfHip, 1, 0, true, EnglishTimber.None),
            2 => (EnglishFace.Timber, 2, EnglishTop.Twin, 0, 2, false, EnglishTimber.Braces),
            3 => (EnglishFace.Gold, 3, EnglishTop.Coped, 2, 0, false, EnglishTimber.None),
            4 => (EnglishFace.Timber, 2, EnglishTop.Eaves, 4, 1, false, EnglishTimber.Panels),
            5 => (EnglishFace.Grey, 2, EnglishTop.Twin, 3, 2, true, EnglishTimber.None),
            _ => (EnglishFace.Nogged, 3, EnglishTop.Gable, 0, 0, true, EnglishTimber.Braces)
        };
        return EnglishBrewery("english brewery", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 2, 1, frame), floors, top, plan, round);
    }

    private static KitMesh EnglishBathhouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, top, cover, plan, louvres, frame) = n switch
        {
            0 => (EnglishFace.Timber, EnglishTop.Gable, 0, 1, 2, EnglishTimber.Studs),
            1 => (EnglishFace.Gold, EnglishTop.Coped, 2, 0, 2, EnglishTimber.None),
            2 => (EnglishFace.Brick, EnglishTop.Gable, 1, 2, 2, EnglishTimber.None),
            3 => (EnglishFace.Plaster, EnglishTop.HalfHip, 4, 0, 1, EnglishTimber.None),
            4 => (EnglishFace.Timber, EnglishTop.Hip, 3, 2, 1, EnglishTimber.Saltires),
            5 => (EnglishFace.Grey, EnglishTop.Coped, 3, 0, 3, EnglishTimber.None),
            _ => (EnglishFace.Boarded, EnglishTop.Eaves, 0, 1, 1, EnglishTimber.None)
        };
        return EnglishBathhouse("english bathhouse", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 4, 1, frame), top, plan, louvres);
    }

    private static KitMesh EnglishWorkshop(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 6;
        var (face, floors, top, cover, plan, craft, frame) = n switch
        {
            0 => (EnglishFace.Timber, 2, EnglishTop.Gable, 0, 0, EnglishCraft.Weaver, EnglishTimber.Studs),
            1 => (EnglishFace.Boarded, 2, EnglishTop.Eaves, 1, 1, EnglishCraft.Carpenter, EnglishTimber.None),
            2 => (EnglishFace.Brick, 2, EnglishTop.Eaves, 0, 2, EnglishCraft.Potter, EnglishTimber.None),
            3 => (EnglishFace.Timber, 2, EnglishTop.HalfHip, 4, 0, EnglishCraft.Cooper, EnglishTimber.Braces),
            4 => (EnglishFace.Grey, 2, EnglishTop.Eaves, 3, 1, EnglishCraft.Dyer, EnglishTimber.None),
            _ => (EnglishFace.Nogged, 3, EnglishTop.Gable, 0, 2, EnglishCraft.Tanner, EnglishTimber.Chevrons)
        };
        return EnglishWorkshop("english workshop", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 1, 1, frame), floors, top, plan, craft);
    }

    private static KitMesh EnglishGranary(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, floors, top, cover, plan, louvres, frame) = n switch
        {
            0 => (EnglishFace.Boarded, 3, EnglishTop.HalfHip, 0, 0, 0, EnglishTimber.None),
            1 => (EnglishFace.Brick, 4, EnglishTop.Stepped, 1, 2, 0, EnglishTimber.None),
            2 => (EnglishFace.Timber, 3, EnglishTop.Gable, 4, 0, 0, EnglishTimber.Panels),
            3 => (EnglishFace.Gold, 3, EnglishTop.Coped, 2, 2, 1, EnglishTimber.None),
            4 => (EnglishFace.Nogged, 3, EnglishTop.HalfHip, 0, 1, 2, EnglishTimber.Braces),
            5 => (EnglishFace.Grey, 3, EnglishTop.Hip, 3, 1, 1, EnglishTimber.None),
            _ => (EnglishFace.Hung, 3, EnglishTop.Gable, 0, 1, 2, EnglishTimber.None)
        };
        return EnglishGranary("english granary", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 3, 1, frame), floors, top, plan, louvres);
    }

    private static KitMesh EnglishAlmshouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 6;
        var (face, top, cover, plan, spire, wealth, frame) = n switch
        {
            0 => (EnglishFace.Brick, EnglishTop.Coped, 0, 2, 0.9f, 1, EnglishTimber.None),
            1 => (EnglishFace.Gold, EnglishTop.Coped, 2, 0, 1.0f, 2, EnglishTimber.None),
            2 => (EnglishFace.Timber, EnglishTop.Gable, 1, 1, 1.6f, 1, EnglishTimber.Panels),
            3 => (EnglishFace.Plaster, EnglishTop.Gable, 4, 2, 1.0f, 1, EnglishTimber.None),
            4 => (EnglishFace.Timber, EnglishTop.Coped, 0, 0, 2.2f, 1, EnglishTimber.Braces),
            _ => (EnglishFace.Flint, EnglishTop.Stepped, 0, 1, 1.2f, 2, EnglishTimber.None)
        };
        return EnglishAlmshouse("english almshouse", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 1, wealth, frame), plan, top, spire);
    }

    private static KitMesh EnglishStables(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, top, cover, plan, frame) = n switch
        {
            0 => (EnglishFace.Brick, EnglishTop.Eaves, 0, 3, EnglishTimber.None),
            1 => (EnglishFace.Timber, EnglishTop.Eaves, 4, 0, EnglishTimber.Braces),
            2 => (EnglishFace.Gold, EnglishTop.Coped, 2, 1, EnglishTimber.None),
            3 => (EnglishFace.Boarded, EnglishTop.Hip, 1, 0, EnglishTimber.None),
            4 => (EnglishFace.Grey, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            5 => (EnglishFace.Timber, EnglishTop.Gable, 3, 1, EnglishTimber.Studs),
            _ => (EnglishFace.Nogged, EnglishTop.Eaves, 0, 3, EnglishTimber.Panels)
        };
        return EnglishStables("english stables", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 2, 1, frame), top, plan);
    }

    private static KitMesh EnglishInn(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (EnglishFace.Timber, 2, EnglishTop.Eaves, 0, 0, EnglishTimber.Studs),
            1 => (EnglishFace.Timber, 2, EnglishTop.Gable, 1, 1, EnglishTimber.Braces),
            2 => (EnglishFace.Gold, 2, EnglishTop.Eaves, 2, 2, EnglishTimber.None),
            3 => (EnglishFace.Plaster, 3, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            4 => (EnglishFace.Brick, 2, EnglishTop.Gable, 3, 1, EnglishTimber.None),
            5 => (EnglishFace.Timber, 2, EnglishTop.Hip, 4, 2, EnglishTimber.Panels),
            6 => (EnglishFace.Timber, 2, EnglishTop.HalfHip, 0, 1, EnglishTimber.Chevrons),
            7 => (EnglishFace.Grey, 2, EnglishTop.Eaves, 3, 0, EnglishTimber.None),
            8 => (EnglishFace.Nogged, 2, EnglishTop.Eaves, 0, 2, EnglishTimber.Chevrons),
            9 => (EnglishFace.Plaster, 2, EnglishTop.HalfHip, 4, 1, EnglishTimber.None),
            10 => (EnglishFace.Timber, 3, EnglishTop.Hip, 1, 0, EnglishTimber.Panels),
            _ => (EnglishFace.Hung, 2, EnglishTop.Hip, 0, 2, EnglishTimber.None)
        };
        return EnglishInn("english inn", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 1, n % 4 == 3 ? 2 : 1, frame, n is 5 or 8), floors, top, plan, n % 3 == 0 ? EnglishTrade.Star : n % 3 == 1 ? EnglishTrade.Tankard : EnglishTrade.Horseshoe);
    }

    private static KitMesh EnglishWarehouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (EnglishFace.Brick, 4, EnglishTop.Gable, 0, 0, EnglishTimber.None),
            1 => (EnglishFace.Timber, 3, EnglishTop.Gable, 1, 1, EnglishTimber.Braces),
            2 => (EnglishFace.Grey, 3, EnglishTop.Eaves, 3, 2, EnglishTimber.None),
            3 => (EnglishFace.Boarded, 4, EnglishTop.HalfHip, 0, 0, EnglishTimber.None),
            4 => (EnglishFace.Gold, 3, EnglishTop.Coped, 2, 0, EnglishTimber.None),
            5 => (EnglishFace.Nogged, 3, EnglishTop.Eaves, 0, 2, EnglishTimber.Panels),
            6 => (EnglishFace.Brick, 3, EnglishTop.Gable, 1, 1, EnglishTimber.None),
            7 => (EnglishFace.Timber, 4, EnglishTop.Gable, 0, 0, EnglishTimber.Panels),
            8 => (EnglishFace.Flint, 2, EnglishTop.Stepped, 1, 0, EnglishTimber.None),
            9 => (EnglishFace.Boarded, 2, EnglishTop.Gable, 5, 1, EnglishTimber.None),
            10 => (EnglishFace.Brick, 4, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            _ => (EnglishFace.Grey, 4, EnglishTop.Hip, 2, 0, EnglishTimber.None)
        };
        return EnglishWarehouse("english warehouse", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 1, 1, frame), floors, top, plan);
    }

    private static KitMesh EnglishSmithy(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (EnglishFace.Grey, 1, EnglishTop.Eaves, 3, 0, EnglishTimber.None),
            1 => (EnglishFace.Timber, 2, EnglishTop.Gable, 0, 1, EnglishTimber.Braces),
            2 => (EnglishFace.Brick, 1, EnglishTop.Gable, 1, 2, EnglishTimber.None),
            3 => (EnglishFace.Timber, 2, EnglishTop.Eaves, 0, 0, EnglishTimber.Studs),
            4 => (EnglishFace.Gold, 1, EnglishTop.Coped, 2, 2, EnglishTimber.None),
            5 => (EnglishFace.Plaster, 2, EnglishTop.HalfHip, 4, 1, EnglishTimber.None),
            6 => (EnglishFace.Flint, 1, EnglishTop.Hip, 0, 0, EnglishTimber.None),
            7 => (EnglishFace.Nogged, 2, EnglishTop.Eaves, 1, 1, EnglishTimber.Panels),
            8 => (EnglishFace.Timber, 2, EnglishTop.HalfHip, 0, 2, EnglishTimber.Saltires),
            9 => (EnglishFace.Boarded, 2, EnglishTop.Eaves, 5, 0, EnglishTimber.None),
            10 => (EnglishFace.Grey, 2, EnglishTop.Gable, 2, 1, EnglishTimber.None),
            _ => (EnglishFace.Timber, 1, EnglishTop.Hip, 4, 2, EnglishTimber.Panels)
        };
        return EnglishSmithy("english smithy", seed, lod, EnglishLookOf(seed, face, cover, n * 5 + 2, n % 3 == 1 ? 1 : 0, frame), floors, top, plan);
    }

    private static KitMesh EnglishBarn(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, top, cover, plan, frame) = n switch
        {
            0 => (EnglishFace.Boarded, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            1 => (EnglishFace.Timber, EnglishTop.Eaves, 4, 1, EnglishTimber.Panels),
            2 => (EnglishFace.Gold, EnglishTop.Eaves, 2, 2, EnglishTimber.None),
            3 => (EnglishFace.Boarded, EnglishTop.Hip, 4, 0, EnglishTimber.None),
            4 => (EnglishFace.Brick, EnglishTop.Eaves, 0, 3, EnglishTimber.None),
            5 => (EnglishFace.Nogged, EnglishTop.Hip, 1, 0, EnglishTimber.Braces),
            6 => (EnglishFace.Grey, EnglishTop.Eaves, 3, 2, EnglishTimber.None),
            7 => (EnglishFace.Boarded, EnglishTop.Eaves, 1, 1, EnglishTimber.None),
            8 => (EnglishFace.Timber, EnglishTop.Eaves, 0, 0, EnglishTimber.Saltires),
            9 => (EnglishFace.Flint, EnglishTop.Hip, 4, 2, EnglishTimber.None),
            10 => (EnglishFace.Boarded, EnglishTop.Eaves, 5, 3, EnglishTimber.None),
            _ => (EnglishFace.Plaster, EnglishTop.Hip, 4, 1, EnglishTimber.None)
        };
        return EnglishBarn("english barn", seed, lod, EnglishLookOf(seed, face, cover, n * 3 + 1, 0, frame, true), top, plan);
    }
}
