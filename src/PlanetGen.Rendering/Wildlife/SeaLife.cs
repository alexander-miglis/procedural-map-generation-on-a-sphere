using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// Everything that swims, and what crawls on the sea floor. Fish, sharks and whales come out of one builder and a table of
/// measurements (<see cref="Fish"/>); the others have builders of their own.
/// </summary>
internal static class SeaLife
{
    public static KitMesh Pose(Species species, int individual, int lod, Motion motion, float phase)
    {
        phase -= MathF.Floor(phase);
        lod = Math.Clamp(lod, 0, 2);
        individual = Math.Clamp(individual, 0, Fauna.Individuals - 1);
        switch (species)
        {
            case Species.Seal or Species.Walrus: return SeaLifeSeals.Draw(species, individual, lod, motion, phase);
            case Species.MantaRay: return SeaLifeRays.Manta(individual, lod, phase);
            case Species.Stingray: return SeaLifeRays.Stingray(individual, lod, phase);
            case Species.SeaTurtle: return SeaLifeTurtle.Draw(individual, lod, phase);
            case Species.Octopus: return SeaLifeOctopus.Octopus(individual, lod, motion, phase);
            case Species.DumboOctopus: return SeaLifeOctopus.Dumbo(individual, lod, phase);
            case Species.MoonJelly: return SeaLifeJellies.Moon(individual, lod, phase);
            case Species.LionsMane: return SeaLifeJellies.LionsMane(individual, lod, phase);
            case Species.CombJelly: return SeaLifeJellies.Comb(individual, lod, phase);
            case Species.Seahorse: return SeaLifeSeahorse.Draw(individual, lod, phase);
            case Species.Crab: return SeaLifeCrustaceans.Crab(individual, lod, motion, phase);
            case Species.Lobster: return SeaLifeCrustaceans.Lobster(individual, lod, motion, phase);
            case Species.Squid or Species.GiantSquid: return SeaLifeSquid.Draw(species, individual, lod, phase);
        }
        Fish f = FishOf(species, individual);
        return motion == Motion.Glide ? SeaLifeFish.Draw(species.ToString(), SeaLifeOcean.Gliding(f), lod, phase, glide: true) : SeaLifeFish.Draw(species.ToString(), f, lod, phase);
    }

    public static Fish FishOf(Species species, int individual)
    {
        Fish f = SeaLifeColdWater.Of(species, individual) ?? SeaLifeFreshWater.Of(species, individual) ?? SeaLifeReef.Of(species, individual) ??
                 SeaLifeOcean.Of(species, individual) ?? SeaLifeSharks.Of(species, individual) ?? SeaLifeDeep.Of(species, individual) ??
                 SeaLifeWhales.Of(species, individual) ?? SeaLifeColdWater.Of(Species.Herring, individual)!;
        return individual switch
        {
            // Full of roe.
            0 => f with { Size = 1.04, Stout = 1.07 },
            1 => f,
            2 => f with { Size = 0.9, Stout = 0.92, Shade = 0.88 },
            // A young one has the eyes of a grown one already, or nearly.
            _ => f with { Size = 0.55, Eye = (f.Eye.S, f.Eye.H, f.Eye.Radius * 1.35), Young = true }
        };
    }

    public static bool Can(Species species, Motion motion) => motion switch
    {
        Motion.Swim => species is not (Species.Crab or Species.Lobster),
        // Over the waves, on spread fins.
        Motion.Glide => species == Species.FlyingFish,
        Motion.Stand => species is Species.Crab or Species.Lobster,
        Motion.Walk => species is Species.Crab or Species.Lobster or Species.Octopus || SeaLifeSeals.Is(species),
        Motion.Lie => species == Species.Octopus || SeaLifeSeals.Is(species),
        _ => false
    };

    public static float Stride(Species species, Motion motion)
    {
        if (!Can(species, motion)) return 0;
        if (SeaLifeSeals.Is(species)) return (float)SeaLifeSeals.Of(species, 1).Length * SeaLifeSeals.Reach(motion);
        switch (species)
        {
            case Species.MantaRay: return 2.4f;
            case Species.Stingray: return 0.45f;
            case Species.SeaTurtle: return 1.3f;
            case Species.Octopus: return motion switch { Motion.Swim => 0.55f, Motion.Walk => SeaLifeOctopus.Crawl, _ => 0 };
            case Species.DumboOctopus: return 0.12f;
            case Species.Squid: return 0.4f;
            case Species.GiantSquid: return 3;
            case Species.MoonJelly: return 0.10f;
            case Species.LionsMane: return 0.25f;
            case Species.CombJelly: return 0.05f;
            case Species.Seahorse: return 0.04f;
            case Species.Crab: return motion == Motion.Walk ? SeaLifeCrustaceans.CrabStride : 0;
            case Species.Lobster: return motion == Motion.Walk ? SeaLifeCrustaceans.LobsterStride : 0;
        }
        Fish f = FishOf(species, 1);
        return (float)(f.Length * (motion == Motion.Glide ? 12 : f.Reach));
    }
}
