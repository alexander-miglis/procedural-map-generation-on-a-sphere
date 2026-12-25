using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Metres on the ground, on a planet whose points are unit vectors.</summary>
public static class Geo
{
    public const double Radius = 6371000.0;

    public static double Meters(Vec3 a, Vec3 b) => (a - b).Length * Radius;

    /// <summary>The point a distance away on a heading, radians clockwise from north.</summary>
    public static Vec3 Offset(Vec3 p, double heading, double meters)
    {
        Vec3.TangentFrame(p, out Vec3 east, out Vec3 north);
        double a = meters / Radius;
        return (p * Math.Cos(a) + (east * Math.Sin(heading) + north * Math.Cos(heading)) * Math.Sin(a)).Normalized();
    }

    public static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// Points strewn over the sphere, about one per cell squared, the same ones whoever asks. For
    /// things that stand anywhere, with no list of them kept.
    /// </summary>
    /// <returns>Each point within reach, and a number that is its own.</returns>
    public static IEnumerable<(Vec3 At, long Key)> Strewn(Vec3 p, double meters, double cellMeters, int seed)
    {
        double cell = cellMeters / Radius;
        int reach = (int)Math.Ceiling(meters / cellMeters) + 1;
        int cx = (int)Math.Floor(p.X / cell), cy = (int)Math.Floor(p.Y / cell), cz = (int)Math.Floor(p.Z / cell);
        for (int x = cx - reach; x <= cx + reach; x++)
        for (int y = cy - reach; y <= cy + reach; y++)
        for (int z = cz - reach; z <= cz + reach; z++)
        {
            // Points scattered through a shell one cell thick, dropped onto the surface.
            long key = (x * 73856093L) ^ (y * 19349663L << 8) ^ (z * 83492791L << 16);
            var q = new Vec3((x + Hash(key, seed, 1)) * cell, (y + Hash(key, seed, 2)) * cell, (z + Hash(key, seed, 3)) * cell);
            if (Math.Abs(q.Length - 1) > cell * 0.5) continue;
            q = q.Normalized();
            if (Meters(q, p) <= meters) yield return (q, key);
        }
    }

    /// <summary>A well-mixed 0..1 value from integers, the same on every machine.</summary>
    public static double Hash(long a, long b = 0, long c = 0)
    {
        unchecked
        {
            ulong z = (ulong)a * 0x9E3779B97F4A7C15UL + (ulong)b * 0xC2B2AE3D27D4EB4FUL + (ulong)c * 0x165667B19E3779F9UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return ((z ^ (z >> 31)) >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}

/// <summary>A flat metre grid laid on the ground around a point. Good for some tens of kilometres.</summary>
public readonly struct LocalFrame
{
    public Vec3 Origin { get; }
    public Vec3 X { get; }
    public Vec3 Y { get; }

    public LocalFrame(Vec3 origin, Vec3 toward)
    {
        Origin = origin;
        Vec3 along = toward.TangentTo(origin);
        if (along.LengthSquared < 1e-24) Vec3.TangentFrame(origin, out along, out _);
        X = along.Normalized();
        Y = origin.Cross(X);
    }

    /// <summary>X east, Y north.</summary>
    public LocalFrame(Vec3 origin)
    {
        Origin = origin;
        Vec3.TangentFrame(origin, out Vec3 east, out Vec3 north);
        X = east;
        Y = north;
    }

    public Vec3 ToWorld(double x, double y) => (Origin + X * (x / Geo.Radius) + Y * (y / Geo.Radius)).Normalized();

    public (double X, double Y) ToLocal(Vec3 p)
    {
        double k = Geo.Radius / Math.Max(p.Dot(Origin), 1e-3);
        return (p.Dot(X) * k, p.Dot(Y) * k);
    }
}

/// <summary>Finds things near a point on the sphere without looking at all of them.</summary>
public sealed class SphereIndex<T>
{
    private readonly Dictionary<(int, int, int), List<(Vec3 At, T Item)>> _cells = new();
    private readonly double _cell;

    public SphereIndex(double cellMeters) => _cell = cellMeters / Geo.Radius;

    public void Add(Vec3 at, T item)
    {
        var key = Key(at);
        if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new();
        list.Add((at, item));
    }

    public IEnumerable<(Vec3 At, T Item, double Meters)> Near(Vec3 p, double meters)
    {
        int reach = (int)Math.Ceiling(meters / Geo.Radius / _cell);
        var (cx, cy, cz) = Key(p);
        for (int x = cx - reach; x <= cx + reach; x++)
        for (int y = cy - reach; y <= cy + reach; y++)
        for (int z = cz - reach; z <= cz + reach; z++)
        {
            if (!_cells.TryGetValue((x, y, z), out var list)) continue;
            foreach (var (at, item) in list)
            {
                double d = Geo.Meters(at, p);
                if (d <= meters) yield return (at, item, d);
            }
        }
    }

    private (int, int, int) Key(Vec3 p)
        => ((int)Math.Floor(p.X / _cell), (int)Math.Floor(p.Y / _cell), (int)Math.Floor(p.Z / _cell));
}
