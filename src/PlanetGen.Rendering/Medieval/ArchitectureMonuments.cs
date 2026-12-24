using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;

namespace PlanetGen.Rendering.Medieval;

/// <summary>Landmarks that every culture has, each in its own stone: statues, columns, fountains.</summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> Monuments(Culture culture) => [];
}
