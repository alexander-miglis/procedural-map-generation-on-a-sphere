using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

public enum LandmarkKind
{
    /// <summary>Ordinary rock and sand standing out of the sea.</summary>
    Island,
    /// <summary>A coral ring around a lagoon, where a volcano has sunk.</summary>
    Atoll,
    /// <summary>A steep volcanic cone, concave, with a crater.</summary>
    Volcano,
    /// <summary>A broad volcano built from runny lava, with a wide caldera.</summary>
    Shield,
    /// <summary>A heap of cinders a few hundred metres across. They come in swarms round the big ones.</summary>
    CinderCone
}

/// <summary>
/// One landform too small for the mesh, whose cells are tens of kilometres wide, and too distinct
/// for noise.
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Center">Its middle, as a unit vector.</param>
/// <param name="Radius">Mean radius at the foot, or at the waterline, metres.</param>
/// <param name="Height">Height above its foot at the default relief, metres.</param>
/// <param name="AtSea">Stands in water: raised from the seabed, not on top of the land.</param>
/// <param name="Crater">Radius of the crater rim, metres; 0 for none.</param>
/// <param name="Activity">0 long dead and overgrown .. 1 erupting.</param>
/// <param name="Seed">0..1, for its outline and gullies.</param>
public readonly record struct Landmark(
    LandmarkKind Kind, Vec3 Center, double Radius, double Height, bool AtSea, double Crater, double Activity, double Seed)
{
    public bool IsVolcanic => Kind >= LandmarkKind.Volcano;
}
