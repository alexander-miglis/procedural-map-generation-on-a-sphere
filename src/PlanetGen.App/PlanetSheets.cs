using PlanetGen.Core.Generation;
using PlanetGen.Rendering;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// The maps of a planet the way the graphics card gets them. Working them out takes seconds and no card,
/// so it is done on another thread, right after the planet itself.
/// </summary>
public sealed class PlanetSheets : IDisposable
{
    public Planet Planet { get; }

    /// <summary>How much water makes a river, for which these were drawn.</summary>
    public double RiverThreshold { get; }

    internal SKBitmap Fields { get; }
    internal SKBitmap Rivers { get; }
    internal SKBitmap Lut { get; }
    internal SKBitmap Archetypes { get; }
    internal LandmarkField Landmarks { get; }
    internal WeatherMap Weather { get; }

    /// <param name="weatherSeconds">The moment the weather is to be ready for, seconds on the clock of the weather.</param>
    /// <param name="season">And the time of the year, 0..1.</param>
    public PlanetSheets(Planet planet, double riverThreshold, double weatherSeconds = 0, double season = 0)
    {
        (Planet, RiverThreshold) = (planet, riverThreshold);
        // First, because the others ask for it too.
        ErodedTerrain eroded = HydraulicErosion.For(planet);
        SKBitmap? fields = null, rivers = null, lut = null, archetypes = null;
        LandmarkField? landmarks = null;
        WeatherMap? weather = null;
        Parallel.Invoke(
            () =>
            {
                fields = FieldTexture.BakeFields(planet, eroded);
                weather = new WeatherMap(planet, fields);
                weather.Advance(weatherSeconds, season);
            },
            () => rivers = FieldTexture.BakeRivers(RiverGeometry.Smooth(planet.BuildRiverPolylines(riverThreshold), planet.Options.Seed)),
            () => lut = FieldTexture.BakeBiomeLut(),
            () => archetypes = FieldTexture.BakeArchetypes(planet),
            () => landmarks = LandmarkField.For(planet));
        (Fields, Rivers, Lut, Archetypes, Landmarks, Weather) = (fields!, rivers!, lut!, archetypes!, landmarks!, weather!);
    }

    public bool Suits(Planet planet, double riverThreshold) => ReferenceEquals(planet, Planet) && riverThreshold == RiverThreshold;

    public void Dispose()
    {
        Fields.Dispose();
        Rivers.Dispose();
        Lut.Dispose();
        Archetypes.Dispose();
    }
}
