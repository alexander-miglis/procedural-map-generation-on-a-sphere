namespace PlanetGen.Rendering.Medieval;

// What works for a French town: its ovens and vats, its looms, its barns and its charity. A town knows five of each, so the first five differ most.
public static partial class Architecture
{
    private static KitMesh FrenchBakery(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 8;
        var (face, floors, top, cover, plan, shop, trade, frame) = n switch
        {
            0 => (FrenchFace.Stone, 2, EnglishTop.Eaves, 0, 0, EnglishShop.Arches, EnglishTrade.Loaf, EnglishTimber.None),
            1 => (FrenchFace.Timber, 2, EnglishTop.Gable, 1, 2, EnglishShop.Hatch, EnglishTrade.Pretzel, EnglishTimber.Saltires),
            2 => (FrenchFace.Washed, 2, EnglishTop.Hip, 2, 1, EnglishShop.Twin, EnglishTrade.Pretzel, EnglishTimber.None),
            3 => (FrenchFace.Field, 2, EnglishTop.Coped, 3, 0, EnglishShop.Arch, EnglishTrade.Loaf, EnglishTimber.None),
            4 => (FrenchFace.Timber, 3, EnglishTop.HalfHip, 0, 0, EnglishShop.Hatch, EnglishTrade.Pretzel, EnglishTimber.Braces),
            5 => (FrenchFace.Brick, 2, EnglishTop.Stepped, 0, 2, EnglishShop.Arches, EnglishTrade.Loaf, EnglishTimber.None),
            6 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 4, 1, EnglishShop.Twin, EnglishTrade.Loaf, EnglishTimber.Braces),
            _ => (FrenchFace.Slated, 2, EnglishTop.Gable, 0, 0, EnglishShop.Hatch, EnglishTrade.Pretzel, EnglishTimber.None)
        };
        return EnglishBakery("french bakery", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 1, 1, frame), floors, top, plan, shop, trade);
    }

    private static KitMesh FrenchBrewery(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, floors, top, cover, plan, round, frame) = n switch
        {
            0 => (FrenchFace.Brick, 3, EnglishTop.Stepped, 0, 0, false, EnglishTimber.None),
            1 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 1, 1, true, EnglishTimber.Braces),
            2 => (FrenchFace.Field, 2, EnglishTop.Twin, 0, 2, false, EnglishTimber.None),
            3 => (FrenchFace.Washed, 3, EnglishTop.HalfHip, 2, 0, true, EnglishTimber.None),
            4 => (FrenchFace.Stone, 2, EnglishTop.Eaves, 0, 1, false, EnglishTimber.None),
            5 => (FrenchFace.Timber, 2, EnglishTop.Twin, 4, 2, true, EnglishTimber.Saltires),
            _ => (FrenchFace.Slated, 3, EnglishTop.Gable, 0, 0, false, EnglishTimber.None)
        };
        return EnglishBrewery("french brewery", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 2, 1, frame), floors, top, plan, round);
    }

    private static KitMesh FrenchBathhouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, top, cover, plan, louvres, frame) = n switch
        {
            0 => (FrenchFace.Stone, EnglishTop.Coped, 0, 0, 3, EnglishTimber.None),
            1 => (FrenchFace.Timber, EnglishTop.Hip, 1, 1, 1, EnglishTimber.Studs),
            2 => (FrenchFace.Washed, EnglishTop.Hip, 2, 2, 2, EnglishTimber.None),
            3 => (FrenchFace.Brick, EnglishTop.Stepped, 0, 0, 1, EnglishTimber.None),
            4 => (FrenchFace.Timber, EnglishTop.Gable, 0, 2, 1, EnglishTimber.Saltires),
            5 => (FrenchFace.Cluny, EnglishTop.Hip, 3, 1, 2, EnglishTimber.None),
            _ => (FrenchFace.Field, EnglishTop.HalfHip, 4, 0, 2, EnglishTimber.None)
        };
        return EnglishBathhouse("french bathhouse", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 4, 1, frame), top, plan, louvres);
    }

    private static KitMesh FrenchWorkshop(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 6;
        var (face, floors, top, cover, plan, craft, frame) = n switch
        {
            0 => (FrenchFace.Timber, 3, EnglishTop.Gable, 0, 0, EnglishCraft.Dyer, EnglishTimber.Studs),
            1 => (FrenchFace.Field, 2, EnglishTop.Eaves, 2, 1, EnglishCraft.Potter, EnglishTimber.None),
            2 => (FrenchFace.Washed, 2, EnglishTop.Eaves, 0, 2, EnglishCraft.Tanner, EnglishTimber.None),
            3 => (FrenchFace.Timber, 2, EnglishTop.HalfHip, 1, 0, EnglishCraft.Cooper, EnglishTimber.Saltires),
            4 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 0, 1, EnglishCraft.Weaver, EnglishTimber.Chevrons),
            _ => (FrenchFace.Slated, 3, EnglishTop.Gable, 4, 2, EnglishCraft.Carpenter, EnglishTimber.None)
        };
        return EnglishWorkshop("french workshop", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 1, 1, frame), floors, top, plan, craft);
    }

    private static KitMesh FrenchGranary(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, floors, top, cover, plan, louvres, frame) = n switch
        {
            0 => (FrenchFace.Field, 4, EnglishTop.Coped, 0, 2, 0, EnglishTimber.None),
            1 => (FrenchFace.Timber, 3, EnglishTop.HalfHip, 1, 0, 0, EnglishTimber.Braces),
            2 => (FrenchFace.Stone, 3, EnglishTop.Hip, 0, 1, 1, EnglishTimber.None),
            3 => (FrenchFace.Timber, 3, EnglishTop.Gable, 2, 1, 2, EnglishTimber.Saltires),
            4 => (FrenchFace.Brick, 4, EnglishTop.Stepped, 0, 2, 0, EnglishTimber.None),
            5 => (FrenchFace.Washed, 3, EnglishTop.Gable, 3, 2, 2, EnglishTimber.None),
            _ => (FrenchFace.Slated, 3, EnglishTop.HalfHip, 4, 0, 1, EnglishTimber.None)
        };
        return EnglishGranary("french granary", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 3, 1, frame), floors, top, plan, louvres);
    }

    private static KitMesh FrenchAlmshouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 6;
        var (face, top, cover, plan, spire, wealth, frame) = n switch
        {
            0 => (FrenchFace.Timber, EnglishTop.Coped, 0, 1, 3.2f, 2, EnglishTimber.Braces),
            1 => (FrenchFace.Field, EnglishTop.Coped, 1, 0, 1.4f, 1, EnglishTimber.None),
            2 => (FrenchFace.Washed, EnglishTop.Hip, 0, 2, 2.6f, 1, EnglishTimber.None),
            3 => (FrenchFace.Stone, EnglishTop.Hip, 3, 0, 2.0f, 2, EnglishTimber.None),
            4 => (FrenchFace.Timber, EnglishTop.Gable, 2, 2, 1.6f, 1, EnglishTimber.Braces),
            _ => (FrenchFace.Brick, EnglishTop.Stepped, 0, 1, 2.4f, 2, EnglishTimber.None)
        };
        return EnglishAlmshouse("french almshouse", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 1, wealth, frame), plan, top, spire);
    }

    private static KitMesh FrenchStables(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 7;
        var (face, top, cover, plan, frame) = n switch
        {
            0 => (FrenchFace.Field, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            1 => (FrenchFace.Timber, EnglishTop.HalfHip, 1, 1, EnglishTimber.Braces),
            2 => (FrenchFace.Washed, EnglishTop.Hip, 2, 0, EnglishTimber.None),
            3 => (FrenchFace.Stone, EnglishTop.Hip, 0, 3, EnglishTimber.None),
            4 => (FrenchFace.Timber, EnglishTop.Eaves, 4, 0, EnglishTimber.Studs),
            5 => (FrenchFace.Brick, EnglishTop.Stepped, 0, 1, EnglishTimber.None),
            _ => (FrenchFace.Washed, EnglishTop.Eaves, 3, 2, EnglishTimber.None)
        };
        return EnglishStables("french stables", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 2, 1, frame), top, plan);
    }

    private static KitMesh FrenchInn(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (FrenchFace.Stone, 2, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            1 => (FrenchFace.Timber, 2, EnglishTop.Gable, 1, 1, EnglishTimber.Studs),
            2 => (FrenchFace.Washed, 2, EnglishTop.Hip, 0, 2, EnglishTimber.None),
            3 => (FrenchFace.Timber, 3, EnglishTop.Eaves, 2, 0, EnglishTimber.Panels),
            4 => (FrenchFace.Washed, 2, EnglishTop.Gable, 2, 1, EnglishTimber.None),
            5 => (FrenchFace.Timber, 2, EnglishTop.Hip, 0, 2, EnglishTimber.Saltires),
            6 => (FrenchFace.Field, 2, EnglishTop.Eaves, 3, 0, EnglishTimber.None),
            7 => (FrenchFace.Slated, 2, EnglishTop.HalfHip, 0, 1, EnglishTimber.None),
            8 => (FrenchFace.Brick, 2, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            9 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 4, 0, EnglishTimber.Braces),
            10 => (FrenchFace.Stone, 2, EnglishTop.HalfHip, 0, 1, EnglishTimber.None),
            _ => (FrenchFace.Washed, 3, EnglishTop.Hip, 1, 2, EnglishTimber.None)
        };
        return EnglishInn("french inn", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 2, n % 4 == 0 ? 2 : 1, frame, n == 5), floors, top, plan, n % 3 == 0 ? EnglishTrade.Star : n % 3 == 1 ? EnglishTrade.Tankard : EnglishTrade.Horseshoe);
    }

    private static KitMesh FrenchWarehouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (FrenchFace.Stone, 4, EnglishTop.Gable, 0, 0, EnglishTimber.None),
            1 => (FrenchFace.Field, 3, EnglishTop.Gable, 1, 1, EnglishTimber.None),
            2 => (FrenchFace.Slated, 4, EnglishTop.Gable, 0, 0, EnglishTimber.None),
            3 => (FrenchFace.Timber, 3, EnglishTop.Eaves, 2, 2, EnglishTimber.Braces),
            4 => (FrenchFace.Stone, 3, EnglishTop.Hip, 0, 0, EnglishTimber.None),
            5 => (FrenchFace.Brick, 3, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            6 => (FrenchFace.Field, 3, EnglishTop.Coped, 3, 0, EnglishTimber.None),
            7 => (FrenchFace.Timber, 3, EnglishTop.Gable, 0, 1, EnglishTimber.Panels),
            8 => (FrenchFace.Washed, 3, EnglishTop.HalfHip, 2, 0, EnglishTimber.None),
            9 => (FrenchFace.Stone, 3, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            10 => (FrenchFace.Timber, 4, EnglishTop.HalfHip, 1, 0, EnglishTimber.Panels),
            _ => (FrenchFace.Brick, 4, EnglishTop.Stepped, 0, 0, EnglishTimber.None)
        };
        return EnglishWarehouse("french warehouse", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 1, 1, frame), floors, top, plan);
    }

    private static KitMesh FrenchSmithy(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, floors, top, cover, plan, frame) = n switch
        {
            0 => (FrenchFace.Field, 1, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            1 => (FrenchFace.Timber, 2, EnglishTop.Gable, 0, 1, EnglishTimber.Studs),
            2 => (FrenchFace.Stone, 1, EnglishTop.Coped, 3, 2, EnglishTimber.None),
            3 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 1, 0, EnglishTimber.Saltires),
            4 => (FrenchFace.Washed, 2, EnglishTop.Hip, 0, 1, EnglishTimber.None),
            5 => (FrenchFace.Brick, 1, EnglishTop.Gable, 0, 2, EnglishTimber.None),
            6 => (FrenchFace.Field, 2, EnglishTop.Hip, 2, 0, EnglishTimber.None),
            7 => (FrenchFace.Field, 2, EnglishTop.HalfHip, 5, 1, EnglishTimber.None),
            8 => (FrenchFace.Timber, 2, EnglishTop.HalfHip, 0, 2, EnglishTimber.Lozenges),
            9 => (FrenchFace.Slated, 2, EnglishTop.Eaves, 0, 0, EnglishTimber.None),
            10 => (FrenchFace.Timber, 2, EnglishTop.Eaves, 4, 1, EnglishTimber.Panels),
            _ => (FrenchFace.Field, 1, EnglishTop.Hip, 1, 2, EnglishTimber.None)
        };
        return EnglishSmithy("french smithy", seed, lod, FrenchLookOf(seed, face, cover, n * 5 + 2, n % 3 == 1 ? 1 : 0, frame), floors, top, plan);
    }

    private static KitMesh FrenchBarn(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, top, cover, plan, frame) = n switch
        {
            0 => (FrenchFace.Field, EnglishTop.Eaves, 0, 2, EnglishTimber.None),
            1 => (FrenchFace.Timber, EnglishTop.Hip, 5, 0, EnglishTimber.Panels),
            2 => (FrenchFace.Field, EnglishTop.Hip, 1, 1, EnglishTimber.None),
            3 => (FrenchFace.Timber, EnglishTop.Eaves, 0, 1, EnglishTimber.Studs),
            4 => (FrenchFace.Stone, EnglishTop.Eaves, 3, 2, EnglishTimber.None),
            5 => (FrenchFace.Field, EnglishTop.Eaves, 5, 0, EnglishTimber.None),
            6 => (FrenchFace.Timber, EnglishTop.Eaves, 2, 3, EnglishTimber.Saltires),
            7 => (FrenchFace.Field, EnglishTop.Hip, 0, 2, EnglishTimber.None),
            8 => (FrenchFace.Washed, EnglishTop.Eaves, 2, 1, EnglishTimber.None),
            9 => (FrenchFace.Timber, EnglishTop.Hip, 4, 0, EnglishTimber.Braces),
            10 => (FrenchFace.Brick, EnglishTop.Eaves, 0, 3, EnglishTimber.None),
            _ => (FrenchFace.Field, EnglishTop.Eaves, 0, 0, EnglishTimber.None)
        };
        return EnglishBarn("french barn", seed, lod, FrenchLookOf(seed, face, cover, n * 3 + 1, 0, frame, true), top, plan);
    }
}
