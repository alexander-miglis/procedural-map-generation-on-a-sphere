using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>
/// Turns mesh-edge river chains into natural-looking curves. Two rounds of fractally displaced
/// midpoint subdivision give each reach a meander that is deterministic in the seed, then one
/// round of Chaikin corner-cutting removes the kinks. Without this, rivers render as chains of
/// straight ~cell-length segments pivoting at 120-degree Voronoi corners -- the "hexagon" look.
/// </summary>
public static class RiverGeometry
{
    public static List<RiverPolyline> Smooth(IEnumerable<RiverPolyline> raw, int seed)
    {
        var result = new List<RiverPolyline>();
        foreach (var river in raw)
        {
            Vec3[] points = river.Points;
            double[] strength = river.Strength;

            for (int round = 0; round < 2; round++)
                Subdivide(ref points, ref strength, seed * 31 + round);
            Chaikin(ref points, ref strength);

            result.Add(new RiverPolyline(points, strength));
        }
        return result;
    }

    /// <summary>Splits every segment at a displaced midpoint. Displacement is proportional to the
    /// segment length, so the meander is self-similar across subdivision rounds.</summary>
    private static void Subdivide(ref Vec3[] points, ref double[] strength, int seed)
    {
        int n = points.Length;
        var newPoints = new Vec3[2 * n - 1];
        var newStrength = new double[2 * n - 1];

        for (int i = 0; i < n - 1; i++)
        {
            Vec3 a = points[i], b = points[i + 1];
            newPoints[2 * i] = a;
            newStrength[2 * i] = strength[i];

            Vec3 mid = (a + b).Normalized();
            Vec3 direction = b - a;
            Vec3 perpendicular = mid.Cross(direction);
            double length = direction.Length;
            double perpLength = perpendicular.Length;

            if (perpLength > 1e-12)
            {
                double h = Hash(a, b, seed) - 0.5;
                mid = (mid + perpendicular / perpLength * (0.7 * length * h)).Normalized();
            }

            newPoints[2 * i + 1] = mid;
            newStrength[2 * i + 1] = 0.5 * (strength[i] + strength[i + 1]);
        }

        newPoints[^1] = points[^1];
        newStrength[^1] = strength[^1];
        points = newPoints;
        strength = newStrength;
    }

    private static void Chaikin(ref Vec3[] points, ref double[] strength)
    {
        int n = points.Length;
        if (n < 3) return;

        var newPoints = new List<Vec3>(2 * n) { points[0] };
        var newStrength = new List<double>(2 * n) { strength[0] };

        for (int i = 0; i < n - 1; i++)
        {
            newPoints.Add((points[i] * 0.75 + points[i + 1] * 0.25).Normalized());
            newStrength.Add(0.75 * strength[i] + 0.25 * strength[i + 1]);
            newPoints.Add((points[i] * 0.25 + points[i + 1] * 0.75).Normalized());
            newStrength.Add(0.25 * strength[i] + 0.75 * strength[i + 1]);
        }

        newPoints.Add(points[^1]);
        newStrength.Add(strength[^1]);
        points = newPoints.ToArray();
        strength = newStrength.ToArray();
    }

    /// <summary>Deterministic per-segment hash so the same seed always meanders the same way.</summary>
    private static double Hash(Vec3 a, Vec3 b, int seed)
    {
        double v = Math.Sin(a.X * 12.9898 + a.Y * 78.233 + a.Z * 37.719 +
                            b.X * 45.164 + b.Y * 94.673 + b.Z * 23.417 + seed * 0.013) * 43758.5453;
        return v - Math.Floor(v);
    }
}
