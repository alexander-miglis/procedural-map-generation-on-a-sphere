using System.Collections.Concurrent;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>
/// The wild animals, as models. Every generator is a pure function of its arguments.
///
/// A motion is a cycle of <see cref="Creatures.PosesPerCycle"/> meshes that have the same corners in the same
/// order, so the graphics card can mix one pose with the next. Metres, +Y up, +Z ahead, +X to the left. What
/// stands has its feet at y = 0; what flies or swims has its origin in the middle of its body, and a bird
/// afloat has the waterline at y = 0.
/// </summary>
public static class Fauna
{
    /// <summary>How many different ones of a kind there are. Odd ones are male, the last is a young one.</summary>
    public const int Individuals = 4;

    /// <param name="individual">0 up to <see cref="Individuals"/>.</param>
    public static KitMesh Pose(Species species, int individual, int lod, Motion motion, float phase) => species switch
    {
        <= Species.Capybara => Mammals.Pose(species, individual, lod, motion, phase),
        <= Species.Butterfly => Birds.Pose(species, individual, lod, motion, phase),
        _ => SeaLife.Pose(species, individual, lod, motion, phase)
    };

    public static KitMesh[] Cycle(Species species, int individual, int lod, Motion motion)
    {
        var poses = new KitMesh[Creatures.PosesPerCycle];
        for (int i = 0; i < poses.Length; i++) poses[i] = Pose(species, individual, lod, motion, i / (float)poses.Length);
        return poses;
    }

    /// <summary>Whether it ever does that.</summary>
    public static bool Can(Species species, Motion motion) => species switch
    {
        <= Species.Capybara => Mammals.Can(species, motion),
        <= Species.Butterfly => Birds.Can(species, motion),
        _ => SeaLife.Can(species, motion)
    };

    /// <summary>Metres covered in one cycle by a grown one. For a motion on the spot: 0.</summary>
    public static float Stride(Species species, Motion motion) => Strides.GetOrAdd((species, motion), Paced);

    /// <summary>It is asked for every animal in every frame, and to know it a whole bird has to be put together.</summary>
    private static readonly ConcurrentDictionary<(Species, Motion), float> Strides = new();

    private static float Paced((Species Species, Motion Motion) of) => Paced(of.Species, of.Motion);
    private static float Paced(Species species, Motion motion) => species switch
    {
        <= Species.Capybara => Mammals.Stride(species, motion),
        <= Species.Butterfly => Birds.Stride(species, motion),
        _ => SeaLife.Stride(species, motion)
    };
}
