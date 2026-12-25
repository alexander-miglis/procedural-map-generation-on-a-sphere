using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>What decides what grows at a point. Everything but the height is also in the shaders' maps.</summary>
public readonly record struct GrowingSite(
    float Height,        // metres above the sea
    float Coast,         // metres to the waterline, + inland
    float Rocky,         // 0 beach .. 1 cliffs
    float Ash,
    float Heat,
    float Moisture,
    float Temperature,   // with the height taken off
    float Valley);       // 0 .. 1 in the valley of a river

public sealed partial class SurfaceQuery
{
    /// <summary>Terrain noise frequency, cells per radian at octave 0.</summary>
    public double DetailFrequency => _detailFrequency;

    public int Seed => _planet.Options.Seed;

    /// <summary>
    /// The climate and the height at a point, with one look at the height field instead of the three
    /// that <see cref="Sample"/> needs for the slope. Plants are sown from a grid of these, and a grid
    /// knows its own slopes.
    /// </summary>
    public GrowingSite SiteAt(Vec3 direction, double octaves)
    {
        Vec3 dir = direction.Normalized();
        double elevation = ElevationAt(dir, octaves, out double coast, out double rocky);
        var f = _fields.Sample(dir);
        double lapse = _planet.Options.TemperatureLapseRate;
        double temperature = Math.Clamp(f.B - lapse * (Math.Max(0, elevation) - Math.Max(0, f.R * 2 - 1)), 0, 1);
        Raised raised = RaisedAt(dir, octaves);
        return new GrowingSite((float)(elevation * _reliefScale * PlanetRadiusMeters), (float)coast, (float)rocky,
                               (float)raised.Ash, (float)raised.Heat, (float)Math.Clamp(f.G, 0, 1), (float)temperature,
                               (float)_rivers.Sample(dir).R);
    }

    /// <summary>
    /// One octave of the shaders' gradient noise at a point near an anchor. <paramref name="offset"/>
    /// is the way from the anchor in that octave's own turned and scaled lattice, and the salt moves
    /// the lattice to a part nobody else reads.
    /// </summary>
    internal static double Octave(ReadOnlySpan<float> cell, ReadOnlySpan<float> frac, int octave, (float X, float Y, float Z) salt, Vec3 offset)
        => GradientNoise(cell[octave * 3] + salt.X, cell[octave * 3 + 1] + salt.Y, cell[octave * 3 + 2] + salt.Z,
                         (float)(frac[octave * 3] + offset.X), (float)(frac[octave * 3 + 1] + offset.Y),
                         (float)(frac[octave * 3 + 2] + offset.Z));
}
