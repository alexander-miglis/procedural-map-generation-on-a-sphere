using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>
/// Signed distance to the coastline over the whole planet (PLAN.md 3.4).
///
/// The ocean has been inferring this locally, as elevation divided by the local slope. That is a
/// first-order estimate of where the waterline is, and it fails exactly where coasts are most
/// interesting: on a flat tidal flat the slope tends to zero and the estimate diverges, and in a
/// low inland valley it happily reports "12 m from the sea" for ground that is nowhere near it.
/// A real distance field answers both correctly, because it measures the distance to the coast
/// rather than guessing it from the ground's tilt.
///
/// Computed by jump flooding over the six cube faces. Each texel stores the direction of the
/// nearest coast point it has heard about; a pass at step k asks the eight neighbours k texels
/// away whether their coast point is closer, and k halves each pass. Neighbours are resolved
/// through the sphere (as the erosion grid does), so a face edge is not a boundary -- an island
/// that straddles one still gets a continuous field around it.
///
/// Distance is the great-circle angle in radians, signed positive on land.
/// </summary>
public sealed class ShoreDistance
{
    /// <summary>Texels per cube face. The coastline is a broad feature; this is ~12 km per texel.</summary>
    public const int FaceRes = 512;

    private readonly float[] _signedRadians;

    public int Resolution => FaceRes;

    /// <summary>Signed distance in radians: positive inland, negative at sea.</summary>
    public IReadOnlyList<float> SignedRadians => _signedRadians;

    private ShoreDistance(float[] signedRadians) => _signedRadians = signedRadians;

    /// <summary>Bilinear lookup by direction. Positive on land, negative at sea, radians.</summary>
    public float Sample(Vec3 direction)
    {
        (int face, double u, double v) = CubeMap.Project(direction);
        double fx = (u + 1) * 0.5 * FaceRes - 0.5;
        double fy = (v + 1) * 0.5 * FaceRes - 0.5;
        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
        double tx = fx - x0, ty = fy - y0;
        int x1 = Math.Clamp(x0 + 1, 0, FaceRes - 1), y1 = Math.Clamp(y0 + 1, 0, FaceRes - 1);
        x0 = Math.Clamp(x0, 0, FaceRes - 1);
        y0 = Math.Clamp(y0, 0, FaceRes - 1);

        int b = face * FaceRes * FaceRes;
        float s00 = _signedRadians[b + y0 * FaceRes + x0], s10 = _signedRadians[b + y0 * FaceRes + x1];
        float s01 = _signedRadians[b + y1 * FaceRes + x0], s11 = _signedRadians[b + y1 * FaceRes + x1];
        return (float)(s00 * (1 - tx) * (1 - ty) + s10 * tx * (1 - ty)
                     + s01 * (1 - tx) * ty + s11 * tx * ty);
    }

    private static readonly Dictionary<Planet, ShoreDistance> Cache = new();
    private static readonly object Gate = new();

    /// <summary>Builds (once) and caches the field for a planet.</summary>
    public static ShoreDistance For(Planet planet, ErodedTerrain? erosion = null)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(planet, out var cached)) return cached;
            var built = Build(planet, erosion ?? HydraulicErosion.For(planet));
            Cache[planet] = built;
            return built;
        }
    }

    private static ShoreDistance Build(Planet planet, ErodedTerrain erosion)
    {
        int face2 = FaceRes * FaceRes;
        int n = 6 * face2;
        double step = 2.0 / FaceRes;

        var direction = new Vec3[n];
        var land = new bool[n];

        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                int face = i / face2;
                int rest = i - face * face2;
                int y = rest / FaceRes, x = rest - y * FaceRes;
                double u = -1 + (x + 0.5) * step;
                double v = -1 + (y + 0.5) * step;
                Vec3 d = CubeMap.FaceToDirection(face, u, v).Normalized();
                direction[i] = d;
                (int sf, double su, double sv) = CubeMap.Project(d);
                land[i] = erosion.Sample(sf, su, sv) >= 0;
            }
        });

        // Seed: a texel whose four neighbours are not all on its own side of the waterline is a
        // coast texel and is its own nearest coast point. Everything else starts unassigned.
        var seedIndex = new int[n];
        Array.Fill(seedIndex, -1);
        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                int face = i / face2;
                int rest = i - face * face2;
                int y = rest / FaceRes, x = rest - y * FaceRes;
                bool mine = land[i];
                for (int k = 0; k < 4 && seedIndex[i] < 0; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    int ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    int j = Neighbour(face, nx, ny, step);
                    if (land[j] != mine) seedIndex[i] = i;
                }
            }
        });

        // Jump flood: halving steps, eight directions, neighbours routed through the sphere.
        var next = new int[n];
        for (int jump = FaceRes / 2; jump >= 1; jump /= 2)
        {
            int j2 = jump;
            Array.Copy(seedIndex, next, n);
            Work.ForRanges(n, (from, to) =>
            {
                for (int i = from; i < to; i++)
                {
                    int face = i / face2;
                    int rest = i - face * face2;
                    int y = rest / FaceRes, x = rest - y * FaceRes;
                    Vec3 me = direction[i];

                    int best = next[i];
                    double bestDot = best >= 0 ? me.Dot(direction[best]) : -2;

                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int j = Neighbour(face, x + dx * j2, y + dy * j2, step);
                        int cand = seedIndex[j];
                        if (cand < 0) continue;
                        // Nearest on a sphere is largest dot product; no trig in the inner loop.
                        double d = me.Dot(direction[cand]);
                        if (d > bestDot) { bestDot = d; best = cand; }
                    }
                    next[i] = best;
                }
            });
            Array.Copy(next, seedIndex, n);
        }

        var signed = new float[n];
        Work.ForRanges(n, (from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                int s = seedIndex[i];
                double angle = s < 0
                    ? Math.PI                     // no coast anywhere on this planet
                    : Math.Acos(Math.Clamp(direction[i].Dot(direction[s]), -1, 1));
                signed[i] = (float)(land[i] ? angle : -angle);
            }
        });

        return new ShoreDistance(signed);
    }

    /// <summary>
    /// Neighbour index, wrapping across face edges through the sphere rather than clamping. A
    /// clamped edge would make every face border look like a coastline to the flood.
    /// </summary>
    private static int Neighbour(int face, int x, int y, double step)
    {
        if (x >= 0 && x < FaceRes && y >= 0 && y < FaceRes)
            return (face * FaceRes + y) * FaceRes + x;

        double u = -1 + (x + 0.5) * step;
        double v = -1 + (y + 0.5) * step;
        Vec3 d = CubeMap.FaceToDirection(face, u, v).Normalized();
        (int f2, double u2, double v2) = CubeMap.Project(d);
        int nx = Math.Clamp((int)Math.Floor((u2 + 1) / step), 0, FaceRes - 1);
        int ny = Math.Clamp((int)Math.Floor((v2 + 1) / step), 0, FaceRes - 1);
        return (f2 * FaceRes + ny) * FaceRes + nx;
    }
}
