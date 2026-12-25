using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;

namespace PlanetGen.App;

/// <summary>A cart or a ship seen in the last frame, by the way it is on and its number there.</summary>
public readonly record struct Hauler(Vec3 At, double Level, double Radius, double Height, bool Sea, int Way, int Number, bool Outward);

/// <summary>What is under the pointer: somebody, something that carries goods, or an animal.</summary>
public readonly record struct Encounter(Figure? Person, Hauler? Hauler, double Distance, WildlifeScene.Met? Animal = null);

/// <summary>Finds what a line of sight runs into, among what was drawn in the last frame.</summary>
internal readonly struct SightLine
{
    private readonly Vec3 _eye, _way, _up;

    /// <param name="under">The point under the camera, and its level above the sea.</param>
    public SightLine(Vec3 under, double level, Vec3 way)
    {
        _eye = under * (Geo.Radius + level);
        _way = way.Normalized();
        _up = under;
    }

    /// <summary>
    /// Metres to something so wide and so high that stands somewhere, or not a number if the line misses it.
    /// A little beside it still counts, or nobody far off could be pointed at.
    /// </summary>
    public double Meets(Vec3 at, double level, double wide, double high)
    {
        Vec3 middle = at * (Geo.Radius + level + high / 2) - _eye;
        double along = middle.Dot(_way);
        if (along < 0.3) return double.NaN;
        Vec3 off = middle - _way * along;
        double up = Math.Abs(off.Dot(_up)), aside = Math.Sqrt(Math.Max(0, off.LengthSquared - up * up)), near = along * 0.006;
        return aside < wide / 2 + near && up < high / 2 + near ? along : double.NaN;
    }
}
