using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>The drawn surface, as builders see it.</summary>
public sealed class SurfaceGround : IGround
{
    private readonly SurfaceQuery _surface;
    private readonly double _detailFrequency, _unitMeters;

    /// <summary>What it is read from, for those who also ask about the climate.</summary>
    public SurfaceQuery Surface => _surface;

    public SurfaceGround(Planet planet, RenderOptions options, SurfaceQuery? surface = null)
    {
        _surface = surface ?? new SurfaceQuery(planet, options, options.RiverThreshold);
        // Both as SurfaceQuery has them.
        _detailFrequency = Math.Max(4.0, Math.Sqrt(planet.RegionCount) / 2.0 * options.DetailFrequencyScale);
        _unitMeters = 9000.0 * Math.Clamp(options.SurfaceRelief, 0.25, 8);
    }

    public GroundPoint At(Vec3 direction, double detailMeters)
    {
        double octaves = Landforms.OctaveForCell(_detailFrequency, detailMeters) + 1;
        double elevation = _surface.ElevationAt(direction.Normalized(), octaves, out double coast, out double rocky);
        return new GroundPoint(elevation * _unitMeters, coast, rocky);
    }
}

/// <summary>
/// The people and waters of the planet being drawn. Settling one takes a second or so and every view wants the
/// same answer, so the last result is kept.
/// </summary>
public static class Inhabitants
{
    private static readonly object Gate = new();
    private static (Planet Planet, string Key)? _for;
    private static SettledLand? _land;

    public static Civilization For(Planet planet, RenderOptions options) => LandFor(planet, options).People;

    private static string KeyOf(RenderOptions options)
    {
        // Everything that moves the ground moves the harbours.
        var c = options.Civilization;
        return string.Join('|', options.DetailFrequencyScale, options.DetailAmplitude, options.DetailRidged,
                           options.SurfaceRelief, options.MountainRelief, options.CliffRelief, options.ErosionRelief,
                           options.LowlandRelief, options.RiverThreshold,
                           c.SettlementDensity, c.RoadDensity, c.SeaTrade);
    }

    /// <summary>The same as <see cref="LandFor"/> if it is at hand, and null rather than working it out.</summary>
    public static SettledLand? Known(Planet planet, RenderOptions options)
    {
        string key = KeyOf(options);
        // Whoever holds the gate for long is working out another answer, so there is none at hand.
        if (!Monitor.TryEnter(Gate, 20)) return null;
        try { return _for is { } f && ReferenceEquals(f.Planet, planet) && f.Key == key ? _land : null; }
        finally { Monitor.Exit(Gate); }
    }

    public static SettledLand LandFor(Planet planet, RenderOptions options)
    {
        string key = KeyOf(options);
        lock (Gate)
        {
            if (_land != null && _for is { } f && ReferenceEquals(f.Planet, planet) && f.Key == key) return _land;
            var rivers = RiverGeometry.Smooth(planet.BuildRiverPolylines(options.RiverThreshold), planet.Options.Seed);
            _land = new SettledLand(planet, rivers, new SurfaceGround(planet, options), options.Civilization);
            _for = (planet, key);
            return _land;
        }
    }
}
