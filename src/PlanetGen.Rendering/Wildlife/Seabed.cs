using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// What stands on the sea floor. Its foot is at y = 0 and it goes on a little below that, for uneven ground.
///
/// The swell runs along Z: that is the way everything sways, and a sea fan spreads along X, square to it. Turn
/// a whole reef the same way, give or take, and it moves as one.
///
/// Anchors: "smoke" at every mouth of a black smoker.
/// </summary>
public static class Seabed
{
    /// <summary>How many different ones of a kind there are.</summary>
    public const int Individuals = 4;

    /// <summary>Whether it moves with the water, and so comes as a cycle of eight poses.</summary>
    public static bool Sways(Growth growth) => growth is Growth.Kelp or Growth.Bladderwrack or Growth.Seagrass
        or Growth.RedWeed or Growth.SoftCoral or Growth.SeaFan or Growth.Anemone or Growth.SeaPen or Growth.TubeWorms;

    /// <param name="phase">Where in the swell, 0..1. Ignored by what does not sway.</param>
    public static KitMesh Pose(Growth growth, int individual, int lod, float phase = 0)
    {
        var m = new SeabedMesh(growth.ToString());
        individual = ((individual % Individuals) + Individuals) % Individuals;
        lod = Math.Clamp(lod, 0, 2);
        phase = Sways(growth) ? phase - MathF.Floor(phase) : 0;
        Draw(m, growth, individual, lod, phase);
        // Depth of the shade in the gaps. Blades that stand apart have none worth working out.
        (float depth, int cells) = growth switch
        {
            Growth.Kelp => (0f, 1),
            Growth.Seagrass or Growth.Bladderwrack or Growth.RedWeed or Growth.SeaFan => (0.45f, 32),
            Growth.WhaleBones => (0.5f, 80),
            Growth.Wreck => (0.45f, 80),
            Growth.CoralHead => (0.48f, 48),
            _ => (0.62f, 48)
        };
        return m.Finish(depth, lod == 0 ? cells : cells * 2 / 3 + 1);
    }

    public static KitMesh[] Cycle(Growth growth, int individual, int lod)
    {
        var poses = new KitMesh[Sways(growth) ? Creatures.PosesPerCycle : 1];
        for (int i = 0; i < poses.Length; i++) poses[i] = Pose(growth, individual, lod, i / (float)poses.Length);
        return poses;
    }

    /// <summary>One growth at the origin of the current frame, so that a coral head can carry others.</summary>
    internal static void Draw(SeabedMesh m, Growth growth, int individual, int lod, float phase)
    {
        var rng = new MoverRng(individual, 0x5EABED + (int)growth);
        switch (growth)
        {
            case Growth.Kelp: SeabedWeeds.Kelp(m, ref rng, individual, lod, phase); break;
            case Growth.Bladderwrack: SeabedWeeds.Bladderwrack(m, ref rng, individual, lod, phase); break;
            case Growth.Seagrass: SeabedWeeds.Seagrass(m, ref rng, individual, lod, phase); break;
            case Growth.RedWeed: SeabedWeeds.RedWeed(m, ref rng, individual, lod, phase); break;
            case Growth.BrainCoral: SeabedCorals.Brain(m, ref rng, individual, lod); break;
            case Growth.StaghornCoral: SeabedCorals.Staghorn(m, ref rng, individual, lod); break;
            case Growth.TableCoral: SeabedCorals.Table(m, ref rng, individual, lod); break;
            case Growth.PillarCoral: SeabedCorals.Pillar(m, ref rng, individual, lod); break;
            case Growth.SoftCoral: SeabedCorals.Soft(m, ref rng, individual, lod, phase); break;
            case Growth.SeaFan: SeabedCorals.Fan(m, ref rng, individual, lod, phase); break;
            case Growth.CoralHead: SeabedRocks.CoralHead(m, ref rng, individual, lod); break;
            case Growth.WeedyBoulder: SeabedRocks.WeedyBoulder(m, ref rng, individual, lod); break;
            case Growth.TubeSponge: SeabedSponges.Tubes(m, ref rng, individual, lod); break;
            case Growth.BarrelSponge: SeabedSponges.Barrel(m, ref rng, individual, lod); break;
            case Growth.GlassSponge: SeabedSponges.Glass(m, ref rng, individual, lod); break;
            case Growth.Anemone: SeabedCreatures.Anemone(m, ref rng, individual, lod, phase); break;
            case Growth.SeaPen: SeabedCreatures.SeaPen(m, ref rng, individual, lod, phase); break;
            case Growth.SeaUrchin: SeabedCreatures.Urchin(m, ref rng, individual, lod); break;
            case Growth.Starfish: SeabedCreatures.Starfish(m, ref rng, individual, lod); break;
            case Growth.SeaCucumber: SeabedCreatures.Cucumber(m, ref rng, individual, lod); break;
            case Growth.GiantClam: SeabedShells.GiantClam(m, ref rng, individual, lod); break;
            case Growth.Mussels: SeabedShells.Mussels(m, ref rng, individual, lod); break;
            case Growth.TubeWorms: SeabedVents.TubeWorms(m, ref rng, individual, lod, phase); break;
            case Growth.BlackSmoker: SeabedVents.BlackSmoker(m, ref rng, individual, lod); break;
            case Growth.WhaleBones: SeabedBones.Whale(m, ref rng, individual, lod); break;
            case Growth.Amphorae: SeabedJars.Heap(m, ref rng, individual, lod); break;
            default: SeabedWreck.Draw(m, ref rng, individual, lod); break;
        }
    }
}
