// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the towns of the Slavs live crowded and where they work, on the plans that the whole north shares.
public static partial class Architecture
{
    /// <summary>A house where people work has its windows framed, but nobody carves the frames.</summary>
    private static NorseHome SlavicWorking(NorseHome c) => c with { Carve = c.Carve with { Plain = true, Thick = 0.44f } };

    /// <summary>The poor of a Slav town build in logs, in studs and under wash, and put no wall before their roofs.</summary>
    private static KitMesh SlavicTenement(int seed, int lod)
    {
        var rng = new Rng(seed * 251 + 41);
        return NorseRookery(new Mason("slavic tenement", seed, lod), seed, rng, SlavicHome(seed, 10, rng).Poor(seed + seed / 4, rng) with { Crown = SlavicPeak.None, Arch = Head.Flat });
    }

    private static KitMesh SlavicCourtyardHouse(int seed, int lod)
    {
        var rng = new Rng(seed * 257 + 43);
        NorseHome c = SlavicHome(seed, 11, rng);
        return NorseGreatYard(new Mason("slavic courtyard house", seed, lod), seed, rng, c with { Carve = c.Carve with { Thick = 0.42f } });
    }

    private static KitMesh SlavicBakery(int seed, int lod)
    {
        var rng = new Rng(seed * 263 + 47);
        return NorseBakehouse(new Mason("slavic bakery", seed, lod), seed, rng, SlavicHome(seed, 12, rng));
    }

    private static KitMesh SlavicWorkshop(int seed, int lod)
    {
        var rng = new Rng(seed * 269 + 53);
        return NorseWorkhouse(new Mason("slavic workshop", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 13, rng)));
    }

    private static KitMesh SlavicBrewery(int seed, int lod)
    {
        var rng = new Rng(seed * 271 + 59);
        return NorseBrewhouse(new Mason("slavic brewery", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 14, rng)));
    }

    /// <summary>The banya.</summary>
    private static KitMesh SlavicBathhouse(int seed, int lod)
    {
        var rng = new Rng(seed * 283 + 71);
        return NorseSteamHouse(new Mason("slavic bathhouse", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 15, rng)));
    }

    private static KitMesh SlavicGranary(int seed, int lod)
    {
        var rng = new Rng(seed * 293 + 73);
        return NorseStorehouse(new Mason("slavic granary", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 16, rng)));
    }

    private static KitMesh SlavicAlmshouse(int seed, int lod)
    {
        var rng = new Rng(seed * 313 + 89);
        return NorseAlmsrow(new Mason("slavic almshouse", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 17, rng)));
    }

    private static KitMesh SlavicStables(int seed, int lod)
    {
        var rng = new Rng(seed * 317 + 97);
        return NorseMews(new Mason("slavic stables", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 18, rng)));
    }
}
