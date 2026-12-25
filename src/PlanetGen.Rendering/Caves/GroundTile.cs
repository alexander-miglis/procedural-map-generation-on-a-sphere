using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

/// <summary>
/// A square of the ground exactly as it is drawn, read back from the graphics card.
///
/// <see cref="SurfaceQuery"/> will not do for this. On open country it is within a metre of the drawn
/// ground, but it can have the edge of a cliff tens of metres from where the card draws it, and
/// cliffs are where caves are.
/// </summary>
public sealed class GroundTile
{
    public Vec3 Centre { get; }
    private readonly Vec3 _east, _north;
    private readonly int _side;
    private readonly double _step;
    private readonly float[] _heights;
    private readonly float[]? _coast;

    /// <param name="heights">Metres above the sea, west to east and then south to north.</param>
    /// <param name="coast">Four to a texel: metres to the waterline, rockiness, ash, heat. Or null.</param>
    public GroundTile(Vec3 centre, int side, double step, float[] heights, float[]? coast)
    {
        Centre = centre;
        Vec3.TangentFrame(centre, out _east, out _north);
        (_side, _step, _heights, _coast) = (side, step, heights, coast);
    }

    /// <summary>Half the width of the square, metres.</summary>
    public double Reach => _side * _step / 2 - _step;
    public double Step => _step;

    public Vec3 ToWorld(double e, double n) => (Centre + (_east * e + _north * n) / Geo.Radius).Normalized();

    public (double E, double N) ToTile(Vec3 p)
    {
        double k = Geo.Radius / Math.Max(p.Dot(Centre), 1e-3);
        return (p.Dot(_east) * k, p.Dot(_north) * k);
    }

    /// <summary>Metres above the sea, that many metres east and north of the middle.</summary>
    public double At(double e, double n)
    {
        Place(e, n, out int i, out int j, out double u, out double v);
        int at = j * _side + i;
        return Mix(Mix(_heights[at], _heights[at + 1], u), Mix(_heights[at + _side], _heights[at + _side + 1], u), v);
    }

    /// <summary>Metres to the waterline, inland positive; rockiness of the shore; ash; heat.</summary>
    public (double Coast, double Rocky, double Ash, double Heat) Country(double e, double n)
    {
        if (_coast == null) return default;
        Place(e, n, out int i, out int j, out double u, out double v);
        double Of(int k)
        {
            int at = (j * _side + i) * 4 + k, row = _side * 4;
            return Mix(Mix(_coast[at], _coast[at + 4], u), Mix(_coast[at + row], _coast[at + row + 4], u), v);
        }
        return (Of(0), Of(1), Of(2), Of(3));
    }

    private void Place(double e, double n, out int i, out int j, out double u, out double v)
    {
        double x = Math.Clamp(e / _step + _side * 0.5 - 0.5, 0, _side - 1.001), y = Math.Clamp(n / _step + _side * 0.5 - 0.5, 0, _side - 1.001);
        i = (int)x;
        j = (int)y;
        (u, v) = (x - i, y - j);
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;
}

/// <summary>Someone who can look at the drawn ground anywhere, not only under the camera.</summary>
public interface IGroundSurvey
{
    /// <summary>A kilometre or so across, coarse, with what is known of the coast and of ash. For finding things in.</summary>
    Task<GroundTile> Wide(Vec3 centre);

    /// <summary>A quarter of that, as fine as the ground is ever drawn. For building on.</summary>
    Task<GroundTile> Close(Vec3 centre);
}
