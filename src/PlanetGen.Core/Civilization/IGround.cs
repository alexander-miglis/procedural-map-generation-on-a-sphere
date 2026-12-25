using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Civilization;

/// <summary>The drawn ground at one point, in rendered metres.</summary>
public readonly record struct GroundPoint(
    double HeightMeters,    // above sea level; negative is sea floor
    double CoastMeters,     // to the waterline, + inland; exact near it, vague further off
    double Rocky);          // 0 on a beach coast .. 1 on a cliffed one

/// <summary>
/// What builders need to know about the land. The mesh cannot answer it: its cells are tens of
/// kilometres across, and the coastline that is drawn can lie most of a cell away from the one the
/// mesh implies. A harbour sited on the mesh would stand in a field.
/// </summary>
public interface IGround
{
    /// <summary>The ground at a direction, leaving out relief finer than <paramref name="detailMeters"/>.</summary>
    GroundPoint At(Vec3 direction, double detailMeters);
}
