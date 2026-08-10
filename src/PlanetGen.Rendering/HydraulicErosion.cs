using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>An eroded elevation field on the cube-sphere grid, in elevation units.</summary>
public sealed class ErodedTerrain
{
    public int FaceRes { get; }
    public float[] Height { get; }

    internal ErodedTerrain(int faceRes, float[] height)
    {
        FaceRes = faceRes;
        Height = height;
    }

    /// <summary>Bilinear sample of one face at face coordinates in [-1,1].</summary>
    public float Sample(int face, double u, double v)
    {
        double fx = (u + 1) * 0.5 * FaceRes - 0.5;
        double fy = (v + 1) * 0.5 * FaceRes - 0.5;

        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
        double tx = fx - x0, ty = fy - y0;

        int x1 = Math.Clamp(x0 + 1, 0, FaceRes - 1);
        int y1 = Math.Clamp(y0 + 1, 0, FaceRes - 1);
        x0 = Math.Clamp(x0, 0, FaceRes - 1);
        y0 = Math.Clamp(y0, 0, FaceRes - 1);

        int b = face * FaceRes * FaceRes;
        float h00 = Height[b + y0 * FaceRes + x0], h10 = Height[b + y0 * FaceRes + x1];
        float h01 = Height[b + y1 * FaceRes + x0], h11 = Height[b + y1 * FaceRes + x1];

        double top = h00 + (h10 - h00) * tx;
        double bottom = h01 + (h11 - h01) * tx;
        return (float)(top + (bottom - top) * ty);
    }
}

/// <summary>
/// Stream-power hydraulic erosion over the whole sphere, run once per planet (PLAN.md 2.4).
///
/// Erosion is the one process that produces *dendritic* drainage -- branching valley networks that
/// converge downhill -- which no amount of fractal noise reproduces, because noise has no notion of
/// where water goes. Because it runs on the baked cube grid, every renderer inherits it: the globe,
/// both surface renderers, and any future mesh engine all sample the same eroded field.
///
/// The grid is 6 faces of <c>faceRes</c>, with neighbours resolved *across* face boundaries by
/// stepping in face coordinates, converting to a direction and re-projecting -- so drainage flows
/// over cube edges as it would over the real sphere, with no seams.
///
/// Two details matter for the result to look like anything:
///   * The mesh field is smooth, and eroding a smooth surface yields smooth, straight drainage. A
///     few octaves of fractal noise are stirred in first to seed the flow with something to find.
///   * Erosion lowers land, which would silently raise sea level. The mean land elevation is
///     restored afterwards so coastlines stay where the tectonics put them.
/// </summary>
public static class HydraulicErosion
{
    private static readonly object Gate = new();
    private static Planet? _cachedPlanet;
    private static ErodedTerrain? _cached;

    /// <summary>The eroded field for a planet, computed once and reused.</summary>
    public static ErodedTerrain For(Planet planet)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_cachedPlanet, planet) && _cached != null) return _cached;
            _cached = Run(planet);
            _cachedPlanet = planet;
            return _cached;
        }
    }

    public static ErodedTerrain Run(Planet planet, int faceRes = 256, int iterations = 25)
    {
        int face2 = faceRes * faceRes;
        int n = 6 * face2;

        float[] height = FieldTexture.RasteriseElevationGrid(planet, faceRes);
        var direction = BuildDirections(faceRes);
        int[] neighbours = BuildNeighbours(faceRes, direction);

        // The rasterised field arrives quantised to 8 bits; smooth the steps out before they turn
        // into terraced drainage.
        Smooth(height, neighbours, n, 2, 1.0);

        SeedWithNoise(height, direction, planet, n);

        double meanLandBefore = MeanLand(height, n);

        var flow = new float[n];
        var order = new int[n];
        var keys = new float[n];

        for (int iteration = 0; iteration < iterations; iteration++)
        {
            AccumulateFlow(height, neighbours, n, flow, order, keys);
            Erode(height, neighbours, flow, n);
            Smooth(height, neighbours, n, 1, 0.25);   // fills pits, keeps the solve stable
        }

        // Restore the mean land level so the shoreline does not creep inland.
        double shift = meanLandBefore - MeanLand(height, n);
        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
                if (height[i] > -0.15f) height[i] += (float)shift;
        });

        return new ErodedTerrain(faceRes, height);
    }

    // ------------------------------------------------------------------ grid

    private static Vec3[] BuildDirections(int faceRes)
    {
        int face2 = faceRes * faceRes;
        var direction = new Vec3[6 * face2];
        double step = 2.0 / faceRes;

        Work.ForRanges(6 * face2, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                int face = i / face2;
                int rest = i - face * face2;
                int y = rest / faceRes, x = rest - y * faceRes;
                double u = -1 + (x + 0.5) * step;
                double v = -1 + (y + 0.5) * step;
                direction[i] = CubeMap.FaceToDirection(face, u, v).Normalized();
            }
        });

        return direction;
    }

    /// <summary>Four-connected neighbours, crossing face boundaries via the sphere.</summary>
    private static int[] BuildNeighbours(int faceRes, Vec3[] direction)
    {
        int face2 = faceRes * faceRes;
        int n = 6 * face2;
        var neighbours = new int[n * 4];
        double step = 2.0 / faceRes;

        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                int face = i / face2;
                int rest = i - face * face2;
                int y = rest / faceRes, x = rest - y * faceRes;
                double u = -1 + (x + 0.5) * step;
                double v = -1 + (y + 0.5) * step;

                for (int k = 0; k < 4; k++)
                {
                    double du = k == 0 ? step : k == 1 ? -step : 0;
                    double dv = k == 2 ? step : k == 3 ? -step : 0;

                    Vec3 d = CubeMap.FaceToDirection(face, u + du, v + dv).Normalized();
                    (int f2, double u2, double v2) = CubeMap.Project(d);

                    int nx = Math.Clamp((int)Math.Floor((u2 + 1) / step), 0, faceRes - 1);
                    int ny = Math.Clamp((int)Math.Floor((v2 + 1) / step), 0, faceRes - 1);
                    neighbours[i * 4 + k] = (f2 * faceRes + ny) * faceRes + nx;
                }
            }
        });

        return neighbours;
    }

    // ------------------------------------------------------------------ stages

    private static void SeedWithNoise(float[] height, Vec3[] direction, Planet planet, int n)
    {
        var noise = new SimplexNoise3D(planet.Options.Seed ^ 0x1105E1);
        double amplitude = 0.055;

        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
                height[i] += (float)(amplitude * noise.Fbm(direction[i], 5, 26.0, 2.1, 0.55));
        });
    }

    /// <summary>
    /// Drainage area: walk cells from the highest down, pushing each cell's accumulated water into
    /// its steepest-descent neighbour. One pass suffices because a cell is only ever visited after
    /// everything that can drain into it.
    /// </summary>
    private static void AccumulateFlow(float[] height, int[] neighbours, int n,
                                       float[] flow, int[] order, float[] keys)
    {
        for (int i = 0; i < n; i++) { order[i] = i; keys[i] = -height[i]; flow[i] = 1f; }
        Array.Sort(keys, order);

        for (int k = 0; k < n; k++)
        {
            int i = order[k];
            int lowest = LowestNeighbour(height, neighbours, i);
            if (height[lowest] < height[i]) flow[lowest] += flow[i];
        }
    }

    private static void Erode(float[] height, int[] neighbours, float[] flow, int n)
    {
        // dh = K * A^m * S. m below 1 keeps big rivers from cutting arbitrarily deep.
        const double k = 0.00055, m = 0.52;

        var delta = new float[n];
        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                float h = height[i];

                // Below the shelf, and at the very top of the profile, leave the terrain alone.
                double land = Math.Clamp((h + 0.12) / 0.2, 0, 1);
                if (land <= 0) continue;

                int lowest = LowestNeighbour(height, neighbours, i);
                double slope = h - height[lowest];
                if (slope <= 0) continue;

                double amount = k * Math.Pow(flow[i], m) * slope * land;
                delta[i] = -(float)Math.Min(amount, slope * 0.5);  // never invert the gradient
            }
        });

        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++) height[i] += delta[i];
        });
    }

    private static int LowestNeighbour(float[] height, int[] neighbours, int i)
    {
        int best = neighbours[i * 4];
        float bestHeight = height[best];
        for (int k = 1; k < 4; k++)
        {
            int j = neighbours[i * 4 + k];
            if (height[j] < bestHeight) { bestHeight = height[j]; best = j; }
        }
        return best;
    }

    private static void Smooth(float[] height, int[] neighbours, int n, int passes, double strength)
    {
        var scratch = new float[n];
        for (int pass = 0; pass < passes; pass++)
        {
            Work.ForRanges(n, (from, to) =>
            {
                for (int i = from; i < to; i++)
                {
                    float sum = 0;
                    for (int k = 0; k < 4; k++) sum += height[neighbours[i * 4 + k]];
                    scratch[i] = (float)(height[i] + strength * (sum * 0.25f - height[i]));
                }
            });
            Array.Copy(scratch, height, n);
        }
    }

    private static double MeanLand(float[] height, int n)
    {
        double sum = 0;
        int count = 0;
        for (int i = 0; i < n; i++)
            if (height[i] > 0) { sum += height[i]; count++; }
        return count > 0 ? sum / count : 0;
    }
}
