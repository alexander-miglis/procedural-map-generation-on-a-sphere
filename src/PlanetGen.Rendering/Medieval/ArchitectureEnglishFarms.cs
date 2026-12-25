// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Which houses stand outside the walls of an English town, and those of its merchants.
public static partial class Architecture
{
    private static KitMesh EnglishCottage(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 16;
        var (face, cover, top, plan, breast, frame) = n switch
        {
            0 => (EnglishFace.Timber, 4, EnglishTop.Eaves, EnglishFarm.Plain, true, EnglishTimber.Braces),
            1 => (EnglishFace.Plaster, 4, EnglishTop.Hip, EnglishFarm.Plain, false, EnglishTimber.None),
            2 => (EnglishFace.Grey, 3, EnglishTop.Eaves, EnglishFarm.Outshot, false, EnglishTimber.None),
            3 => (EnglishFace.Timber, 4, EnglishTop.Hip, EnglishFarm.Outshot, false, EnglishTimber.Panels),
            4 => (EnglishFace.Gold, 2, EnglishTop.Eaves, EnglishFarm.Porch, false, EnglishTimber.None),
            5 => (EnglishFace.Boarded, 0, EnglishTop.Eaves, EnglishFarm.Plain, true, EnglishTimber.None),
            6 => (EnglishFace.Timber, 5, EnglishTop.Gable, EnglishFarm.Plain, false, EnglishTimber.Studs),
            7 => (EnglishFace.Plaster, 4, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.None),
            8 => (EnglishFace.Flint, 0, EnglishTop.Eaves, EnglishFarm.Plain, false, EnglishTimber.None),
            9 => (EnglishFace.Timber, 1, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.Braces),
            10 => (EnglishFace.Nogged, 1, EnglishTop.HalfHip, EnglishFarm.Plain, false, EnglishTimber.Panels),
            11 => (EnglishFace.Gold, 4, EnglishTop.Hip, EnglishFarm.Oven, false, EnglishTimber.None),
            12 => (EnglishFace.Timber, 4, EnglishTop.Eaves, EnglishFarm.Porch, true, EnglishTimber.Mixed),
            13 => (EnglishFace.Plaster, 1, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None),
            14 => (EnglishFace.Grey, 4, EnglishTop.Eaves, EnglishFarm.Plain, false, EnglishTimber.None),
            _ => (EnglishFace.Timber, 0, EnglishTop.Eaves, EnglishFarm.Plain, false, EnglishTimber.Saltires)
        };
        EnglishLook k = EnglishLookOf(seed, face, cover, n * 3 + 1, n % 4 == 2 ? 0 : 1, frame, true);
        return EnglishHomestead("english cottage", seed, lod, k, n % 2 == 0 ? k : EnglishLookOf(seed, EnglishFace.Boarded, n % 3 == 0 ? 5 : 1, 0, 0), 7, 5.5f, 1, top, plan, breast);
    }

    private static KitMesh EnglishFarmhouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 12;
        var (face, cover, floors, top, plan, breast, frame) = n switch
        {
            0 => (EnglishFace.Timber, 0, 1, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.Studs),
            1 => (EnglishFace.Gold, 2, 2, EnglishTop.Eaves, EnglishFarm.Porch, true, EnglishTimber.None),
            2 => (EnglishFace.Timber, 4, 1, EnglishTop.Hip, EnglishFarm.Wing, false, EnglishTimber.Braces),
            3 => (EnglishFace.Plaster, 4, 2, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None),
            4 => (EnglishFace.Brick, 0, 2, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            5 => (EnglishFace.Timber, 1, 2, EnglishTop.Eaves, EnglishFarm.Oven, false, EnglishTimber.Panels),
            6 => (EnglishFace.Grey, 3, 2, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.None),
            7 => (EnglishFace.Hung, 0, 2, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None),
            8 => (EnglishFace.Timber, 4, 2, EnglishTop.Hip, EnglishFarm.Plain, false, EnglishTimber.Mixed),
            9 => (EnglishFace.Nogged, 0, 1, EnglishTop.Eaves, EnglishFarm.Wing, true, EnglishTimber.Chevrons),
            10 => (EnglishFace.Flint, 1, 2, EnglishTop.Eaves, EnglishFarm.Porch, true, EnglishTimber.None),
            _ => (EnglishFace.Boarded, 5, 2, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None)
        };
        EnglishLook k = EnglishLookOf(seed, face, cover, n * 3 + 2, n % 3 == 1 ? 2 : 1, frame, true);
        return EnglishHomestead("english farmhouse", seed, lod, k, n % 2 == 0 ? k with { Wealth = 0 } : EnglishLookOf(seed, n % 3 == 0 ? EnglishFace.Brick : EnglishFace.Boarded, n % 3 == 0 ? 0 : 1, 0, 0), 11, 6.5f, floors, top, plan, breast);
    }

    /// <summary>People at the upper end, cattle at the lower: the house of the moors and the north, of whatever there is to build with.</summary>
    private static KitMesh EnglishLonghouse(int seed, int lod)
    {
        int n = (seed & 0xFFFF) % 16;
        var (face, cover, floors, top, plan, breast, frame) = n switch
        {
            0 => (EnglishFace.Grey, 4, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            1 => (EnglishFace.Timber, 4, 1, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.Braces),
            2 => (EnglishFace.Grey, 2, 2, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.None),
            3 => (EnglishFace.Plaster, 4, 1, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            4 => (EnglishFace.Timber, 0, 1, EnglishTop.Eaves, EnglishFarm.Wing, false, EnglishTimber.Studs),
            5 => (EnglishFace.Boarded, 5, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            6 => (EnglishFace.Gold, 2, 2, EnglishTop.Eaves, EnglishFarm.Porch, true, EnglishTimber.None),
            7 => (EnglishFace.Timber, 4, 1, EnglishTop.Hip, EnglishFarm.Outshot, false, EnglishTimber.Panels),
            8 => (EnglishFace.Grey, 3, 1, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            9 => (EnglishFace.Timber, 1, 2, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.Panels),
            10 => (EnglishFace.Plaster, 4, 2, EnglishTop.Eaves, EnglishFarm.Byre, true, EnglishTimber.None),
            11 => (EnglishFace.Flint, 0, 1, EnglishTop.Eaves, EnglishFarm.Wing, true, EnglishTimber.None),
            12 => (EnglishFace.Grey, 4, 1, EnglishTop.Hip, EnglishFarm.Porch, false, EnglishTimber.None),
            13 => (EnglishFace.Timber, 4, 1, EnglishTop.Eaves, EnglishFarm.Wing, true, EnglishTimber.Panels),
            14 => (EnglishFace.Nogged, 1, 1, EnglishTop.Eaves, EnglishFarm.Byre, false, EnglishTimber.Panels),
            _ => (EnglishFace.Boarded, 4, 1, EnglishTop.Eaves, EnglishFarm.Outshot, true, EnglishTimber.None)
        };
        EnglishLook k = EnglishLookOf(seed, face, cover, n * 5 + 1, n % 4 == 0 ? 0 : 1, frame, true);
        return EnglishHomestead("english longhouse", seed, lod, k, n % 3 == 0 ? k with { Wealth = 0 } : EnglishLookOf(seed, n % 3 == 1 ? EnglishFace.Grey : EnglishFace.Boarded, cover == 4 ? 4 : n % 3 == 1 ? 2 : 1, 0, 0), 18, 6, floors, top, plan, breast);
    }

    private static KitMesh EnglishMerchantHouse(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Timber, 4, EnglishTop.Twin, 0, EnglishTimber.Studs, 4), new(EnglishFace.Brick, 3, EnglishTop.Stepped, 1), new(EnglishFace.Timber, 3, EnglishTop.Eaves, 0, EnglishTimber.Lozenges, 2), new(EnglishFace.Gold, 3, EnglishTop.Coped, 2, Bay: 3),
            new(EnglishFace.Plaster, 3, EnglishTop.Twin, 0, Bay: 4), new(EnglishFace.Timber, 4, EnglishTop.Gable, 1, EnglishTimber.Saltires, 2), new(EnglishFace.Nogged, 3, EnglishTop.HalfHip, 0, EnglishTimber.Chevrons, 1), new(EnglishFace.Grey, 3, EnglishTop.Eaves, 3, Bay: 3),
            new(EnglishFace.Timber, 5, EnglishTop.Gable, 3, EnglishTimber.Mixed, 1), new(EnglishFace.Flint, 3, EnglishTop.Coped, 0), new(EnglishFace.Timber, 3, EnglishTop.Twin, 2, EnglishTimber.Chevrons, 4), new(EnglishFace.Brick, 4, EnglishTop.Eaves, 0, Bay: 3)
        ];
        int n = (seed & 0xFFFF) % 12;
        return EnglishStreetHouse("english merchant house", seed, lod, EnglishLookOf(seed, deck[n].Face, deck[n].Cover, n * 3 + 1, 2, deck[n].Frame, n % 4 == 2), deck[n], 9, 13, n % 3 == 0 ? 4 : 3, false, EnglishShopOf(n * 3), n % 3 == 1);
    }

    /// <summary>Limewashed cob, thick and low, or a frame plastered over: what keeps cool in a dry country.</summary>
    private static KitMesh EnglishPlasterHouse(int seed, int lod)
    {
        ReadOnlySpan<EnglishPlan> deck =
        [
            new(EnglishFace.Plaster, 2, EnglishTop.Hip, 4), new(EnglishFace.Plaster, 2, EnglishTop.Gable, 0, Bay: 1), new(EnglishFace.Plaster, 1, EnglishTop.Hip, 4), new(EnglishFace.Plaster, 2, EnglishTop.Eaves, 1),
            new(EnglishFace.Plaster, 3, EnglishTop.HalfHip, 0), new(EnglishFace.Plaster, 2, EnglishTop.Twin, 2), new(EnglishFace.Plaster, 1, EnglishTop.HalfHip, 5), new(EnglishFace.Plaster, 2, EnglishTop.Eaves, 0, Bay: 3),
            new(EnglishFace.Plaster, 2, EnglishTop.HalfHip, 4), new(EnglishFace.Plaster, 3, EnglishTop.Eaves, 3), new(EnglishFace.Plaster, 2, EnglishTop.Hip, 0), new(EnglishFace.Plaster, 1, EnglishTop.Gable, 1),
            new(EnglishFace.Plaster, 2, EnglishTop.Eaves, 4), new(EnglishFace.Plaster, 3, EnglishTop.Gable, 0), new(EnglishFace.Plaster, 2, EnglishTop.Hip, 2), new(EnglishFace.Plaster, 2, EnglishTop.Twin, 0)
        ];
        int n = (seed & 0xFFFF) % 16;
        return EnglishStreetHouse("english plaster house", seed, lod, EnglishLookOf(seed, EnglishFace.Plaster, deck[n].Cover, n, n % 5 == 0 ? 0 : 1), deck[n], 8, 9, n is 1 or 5 or 13 ? 4 : 3, true, n % 2 == 0 ? EnglishShop.Rooms : EnglishShopOf(n));
    }
}
