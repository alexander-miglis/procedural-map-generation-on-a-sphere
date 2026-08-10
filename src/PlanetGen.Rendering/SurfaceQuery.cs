using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>What the surface is at one point: the answer trees, gameplay and collision all share.</summary>
public readonly record struct SurfaceSample(
    double Elevation,          // signed field units, as the shader's elevAt returns
    double ElevationMeters,    // the same, in rendered metres above sea level
    double Slope,              // rise/run at ~50 m
    Biome Biome,
    double Moisture,
    double Temperature,
    double AlpineWeight, double DunesWeight, double MesaWeight, double BadlandsWeight);

/// <summary>
/// The CPU half of the height function (PLAN.md 3.2).
///
/// This is a deliberate, line-by-line port of the GLSL in <c>GlSurfaceRenderer</c>: the same hash,
/// the same gradient noise, the same erosion damping, warp, terracing and river carving, reading
/// the same baked atlases. It has to be, because the whole point is that the CPU and the GPU never
/// disagree about where the ground is -- a tree placed by this query has to stand on the terrain
/// the renderer draws, and a future collision pass has to stop the player at the surface they can
/// see. Anything less than a faithful port turns into props that float or sink.
///
/// The anchored-octave trick ports directly: the shader evaluates at an offset from the camera, so
/// querying a point is the same call with the anchors computed AT that point and a zero offset.
/// </summary>
public sealed class SurfaceQuery
{
    private const double Period = 1021.0;
    private const float PeriodF = 1021f;
    private const int ErosionOctaves = 8;
    private const double WarpFrequency = 0.35;
    private const double HeightScale = 9000.0 / 6371000.0;
    private const double PlanetRadiusMeters = 6371000.0;

    private readonly Atlas _fields, _rivers, _archetypes;
    private readonly Planet _planet;
    private readonly double _detailFrequency, _detailAmplitude, _ridged, _reliefScale;
    private readonly float[] _amplitudes;

    public SurfaceQuery(Planet planet, RenderOptions options, double riverThreshold = 0.35)
    {
        _planet = planet;
        using (var f = FieldTexture.BakeFields(planet, HydraulicErosion.For(planet))) _fields = new Atlas(f);
        var smoothed = RiverGeometry.Smooth(planet.BuildRiverPolylines(riverThreshold), planet.Options.Seed);
        using (var r = FieldTexture.BakeRivers(smoothed)) _rivers = new Atlas(r);
        using (var a = FieldTexture.BakeArchetypes(planet)) _archetypes = new Atlas(a);

        double meshFrequency = Math.Sqrt(planet.RegionCount) / 2.0;
        _detailFrequency = Math.Max(4.0, meshFrequency * options.DetailFrequencyScale);
        _detailAmplitude = options.DetailAmplitude;
        _ridged = Math.Clamp(options.DetailRidged, 0, 1);
        _reliefScale = HeightScale * Math.Clamp(options.SurfaceRelief, 0.25, 8);
        _amplitudes = ContinuousTerrain.AmplitudeTable();
    }

    /// <summary>Full surface state at a direction. <paramref name="octaves"/> caps the detail.</summary>
    public SurfaceSample Sample(Vec3 direction, double octaves = ContinuousTerrain.MaxOctaves)
    {
        Vec3 dir = direction.Normalized();
        double elevation = ElevationAt(dir, octaves);

        // Slope by FORWARD difference at ~50 m, not central. Central is the better estimator, but
        // it costs four extra height evaluations against two, and this is called once per candidate
        // prop across tens of thousands of them -- the difference decides whether a forest appears
        // in a frame or in ten seconds. At 50 m the two agree well within the slope thresholds
        // anything downstream tests against.
        Vec3.TangentFrame(dir, out Vec3 east, out Vec3 north);
        double eps = 50.0 / PlanetRadiusMeters;
        double ge = ElevationAt((dir + east * eps).Normalized(), octaves) - elevation;
        double gn = ElevationAt((dir + north * eps).Normalized(), octaves) - elevation;
        double slope = Math.Sqrt(ge * ge + gn * gn) * _reliefScale / eps;

        var f = _fields.Sample(dir);
        double baseElev = f.R * 2 - 1;
        double moisture = Math.Clamp(f.G, 0, 1);
        double lapse = _planet.Options.TemperatureLapseRate;
        double temperature = Math.Clamp(f.B - lapse * (Math.Max(0, elevation) - Math.Max(0, baseElev)), 0, 1);

        var a = _archetypes.Sample(dir);
        return new SurfaceSample(
            elevation,
            elevation * _reliefScale * PlanetRadiusMeters,
            slope,
            Biomes.Classify(elevation, moisture, temperature),
            moisture, temperature,
            a.R, a.G, a.B, a.A);
    }

    /// <summary>The pieces <c>elevAt</c> is built from, for the CPU/GPU parity bisect.</summary>
    public readonly record struct Terms(double BaseElev, double Valley, double Ridge,
                                        double Amplitude, double Noise0, double Damp0, double Detail);

    /// <summary>Evaluates one octave and reports every intermediate, so a disagreement with the
    /// GPU can be attributed to a specific term rather than to "the noise".</summary>
    public Terms Explain(Vec3 dir)
    {
        ContinuousTerrain.ComputeAnchors(dir, _detailFrequency, _planet.Options.Seed,
            out float[] anchorCell, out float[] anchorFrac, out float[] warpCell, out float[] warpFrac);

        var f = _fields.Sample(dir);
        double baseElev = f.R * 2 - 1;
        double valley = _rivers.Sample(dir).R;
        var arch = _archetypes.Sample(dir);
        double rolling = Math.Clamp(1 - (arch.R + arch.G + arch.B + arch.A), 0, 1);
        double rough = Lerp(0.30, 1.35, Smoothstep(-0.05, 0.55, baseElev));
        double ridge = Math.Clamp(_ridged * (0.35 + 0.55 * rolling) + 0.95 * arch.R + 0.85 * arch.A - 0.35 * arch.G, 0, 1);
        double amplitude = (0.85 * rolling + 1.70 * arch.R + 0.40 * arch.G + 0.80 * arch.B + 1.10 * arch.A) * rough;
        double warpStrength = 0.55 * rolling + 0.30 * arch.R + 0.15 * arch.G + 0.90 * arch.A;

        double qx = 0, qy = 0, qz = 0;
        if (warpStrength > 0.01)
        {
            var wn = Noised(warpCell[0], warpCell[1], warpCell[2], warpFrac[0], warpFrac[1], warpFrac[2]);
            double k = warpStrength * 0.55 / _detailFrequency;
            qx += wn.dx * k; qy += wn.dy * k; qz += wn.dz * k;
        }

        float dqx = (float)(qx * _detailFrequency), dqy = (float)(qy * _detailFrequency), dqz = (float)(qz * _detailFrequency);
        var n0 = Noised(anchorCell[0], anchorCell[1], anchorCell[2],
                        anchorFrac[0] + dqx, anchorFrac[1] + dqy, anchorFrac[2] + dqz);
        double dsx = n0.dx * _amplitudes[0] * 0.25, dsy = n0.dy * _amplitudes[0] * 0.25, dsz = n0.dz * _amplitudes[0] * 0.25;
        double damp0 = 1.0 / (1.0 + dsx * dsx + dsy * dsy + dsz * dsz);
        double detail = _amplitudes[0] * Lerp(n0.v, 1 - 2 * Math.Abs(n0.v), ridge) * damp0
                      * 0.5 * _detailAmplitude * amplitude * (1 - 0.75 * valley);
        return new Terms(baseElev, valley, ridge, amplitude, n0.v, damp0, detail);
    }

    /// <summary>The shader's <c>elevAt</c>, evaluated at the point itself (zero camera offset).</summary>
    public double ElevationAt(Vec3 dir, double octaves = ContinuousTerrain.MaxOctaves)
    {
        ContinuousTerrain.ComputeAnchors(dir, _detailFrequency, _planet.Options.Seed,
            out float[] anchorCell, out float[] anchorFrac, out float[] warpCell, out float[] warpFrac);

        var f = _fields.Sample(dir);
        double baseElev = f.R * 2 - 1;
        double valley = _rivers.Sample(dir).R;
        var arch = _archetypes.Sample(dir);

        double rolling = Math.Clamp(1 - (arch.R + arch.G + arch.B + arch.A), 0, 1);
        double rough = Lerp(0.30, 1.35, Smoothstep(-0.05, 0.55, baseElev));
        double ridge = Math.Clamp(_ridged * (0.35 + 0.55 * rolling) + 0.95 * arch.R + 0.85 * arch.A - 0.35 * arch.G, 0, 1);
        double amplitude = (0.85 * rolling + 1.70 * arch.R + 0.40 * arch.G + 0.80 * arch.B + 1.10 * arch.A) * rough;
        double terrace = arch.B;
        double warpStrength = 0.55 * rolling + 0.30 * arch.R + 0.15 * arch.G + 0.90 * arch.A;

        // The query point IS the anchor, so the offset into the lattice starts at zero; the domain
        // warp is what moves it, exactly as in the shader.
        double qx = 0, qy = 0, qz = 0;
        if (warpStrength > 0.01)
        {
            var wn = Noised(warpCell[0], warpCell[1], warpCell[2], warpFrac[0], warpFrac[1], warpFrac[2]);
            double k = warpStrength * 0.55 / _detailFrequency;
            qx += wn.dx * k; qy += wn.dy * k; qz += wn.dz * k;
        }

        double d = Fbm(qx, qy, qz, ridge, octaves, anchorCell, anchorFrac) * amplitude * (1 - 0.75 * valley);

        if (terrace > 0.01)
        {
            const double steps = 6.0;
            double s = d * steps;
            double stepped = (Math.Floor(s) + Smoothstep(0.42, 0.58, s - Math.Floor(s))) / steps;
            d = Lerp(d, stepped, terrace);
        }

        return baseElev + d - 0.05 * valley;
    }

    private double Fbm(double x, double y, double z, double ridge, double octaves,
                       float[] anchorCell, float[] anchorFrac)
    {
        // Float, not double, for everything that feeds the lattice. The GPU accumulates dq through
        // 26 doublings in float, so by the fine octaves its coordinate has ~1e-4 of resolution and
        // the low bits of the anchor fraction are simply gone. Computing this more accurately on
        // the CPU produces a *different* landscape -- correct arithmetic, wrong answer -- and props
        // placed by it would sit metres off the ground the player walks on. Parity beats precision.
        float dqx = (float)(x * _detailFrequency), dqy = (float)(y * _detailFrequency), dqz = (float)(z * _detailFrequency);
        double sum = 0, dsx = 0, dsy = 0, dsz = 0, damp = 1;

        for (int i = 0; i < ContinuousTerrain.MaxOctaves; i++)
        {
            double w = Math.Clamp(octaves - i, 0, 1);
            if (w <= 0) break;

            double nx;
            if (i < ErosionOctaves)
            {
                var n = Noised(anchorCell[i * 3], anchorCell[i * 3 + 1], anchorCell[i * 3 + 2],
                               anchorFrac[i * 3] + dqx, anchorFrac[i * 3 + 1] + dqy, anchorFrac[i * 3 + 2] + dqz);
                dsx += n.dx * _amplitudes[i] * 0.25;
                dsy += n.dy * _amplitudes[i] * 0.25;
                dsz += n.dz * _amplitudes[i] * 0.25;
                damp = 1.0 / (1.0 + dsx * dsx + dsy * dsy + dsz * dsz);
                nx = n.v;
            }
            else
            {
                nx = GradientNoise(anchorCell[i * 3], anchorCell[i * 3 + 1], anchorCell[i * 3 + 2],
                                   anchorFrac[i * 3] + dqx, anchorFrac[i * 3 + 1] + dqy, anchorFrac[i * 3 + 2] + dqz);
            }

            sum += _amplitudes[i] * w * Lerp(nx, 1 - 2 * Math.Abs(nx), ridge) * damp;
            (dqx, dqy, dqz) = RotateOctaveF(dqx * 2, dqy * 2, dqz * 2);
        }
        return sum * 0.5 * _detailAmplitude;
    }

    // Must match OCT_ROT in the shaders (column-major there, so this is m*v with the same columns).
    private static (float, float, float) RotateOctaveF(float x, float y, float z)
        => (0.62161f * x - 0.78333f * y,
            0.64647f * x + 0.51305f * y - 0.56464f * z,
            0.44229f * x + 0.35101f * y + 0.82534f * z);

    // ---- noise: exact ports of hash3 / noised / gnoiseV -------------------------------------
    // These run in float, not double, on purpose. The GPU evaluates them in float, and fract() of
    // a large product is exquisitely sensitive to precision -- computing the hash in double gives
    // a *different* hash, so the CPU would return a different (equally valid) landscape. Parity
    // matters more than precision here.

    private static Grad Hash3(float px, float py, float pz)
    {
        px = Fract(px * 0.43470f); py = Fract(py * 0.38907f); pz = Fract(pz * 0.48108f);
        // dot(p, p.yxz + 33.33): p.yxz is (y, x, z), so the second term pairs p.y with p.x and the
        // third pairs p.z with itself. Getting this swizzle wrong is silent -- the hash still looks
        // like plausible noise, it is simply a DIFFERENT field from the one the GPU draws, which is
        // exactly how it survived until an octave-by-octave comparison pinned it to octave zero.
        float dot = px * (py + 33.33f) + py * (px + 33.33f) + pz * (pz + 33.33f);
        px += dot; py += dot; pz += dot;
        return new Grad(-1 + 2 * Fract((px + py) * pz),
                        -1 + 2 * Fract((px + px) * py),
                        -1 + 2 * Fract((py + px) * px));
    }

    private static float Fract(float v) => v - MathF.Floor(v);

    private static float Mod(float a, float b) => a - b * MathF.Floor(a / b);

    private readonly record struct Noise(double v, double dx, double dy, double dz);

    /// <summary>A lattice gradient. Named x/y/z so the derivative algebra reads like the GLSL.</summary>
    private readonly record struct Grad(float x, float y, float z);

    /// <summary>Gradient noise with analytic derivatives (iq), on the anchored wrapped lattice.</summary>
    private static Noise Noised(float cbx, float cby, float cbz, float x, float y, float z)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), iz = MathF.Floor(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
        double uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        double dux = 30 * fx * fx * (fx * (fx - 2) + 1);
        double duy = 30 * fy * fy * (fy * (fy - 2) + 1);
        double duz = 30 * fz * fz * (fz * (fz - 2) + 1);

        float bx = cbx + ix, by = cby + iy, bz = cbz + iz;

        Grad G(int ox, int oy, int oz) =>
            Hash3(Mod(bx + ox, PeriodF), Mod(by + oy, PeriodF), Mod(bz + oz, PeriodF));

        var ga = G(0, 0, 0); var gb = G(1, 0, 0); var gc = G(0, 1, 0); var gd = G(1, 1, 0);
        var ge = G(0, 0, 1); var gf = G(1, 0, 1); var gg = G(0, 1, 1); var gh = G(1, 1, 1);

        double Dot(Grad g, double ax, double ay, double az) => g.x * ax + g.y * ay + g.z * az;

        double va = Dot(ga, fx, fy, fz);
        double vb = Dot(gb, fx - 1, fy, fz);
        double vc = Dot(gc, fx, fy - 1, fz);
        double vd = Dot(gd, fx - 1, fy - 1, fz);
        double ve = Dot(ge, fx, fy, fz - 1);
        double vf = Dot(gf, fx - 1, fy, fz - 1);
        double vg = Dot(gg, fx, fy - 1, fz - 1);
        double vh = Dot(gh, fx - 1, fy - 1, fz - 1);

        double k1 = vb - va, k2 = vc - va, k3 = ve - va;
        double k4 = va - vb - vc + vd;
        double k5 = va - vc - ve + vg;
        double k6 = va - vb - ve + vf;
        double k7 = -va + vb + vc - vd + ve - vf - vg + vh;

        double value = va + ux * k1 + uy * k2 + uz * k3
                     + ux * uy * k4 + uy * uz * k5 + uz * ux * k6 + ux * uy * uz * k7;

        double dx = ga.x + ux * (gb.x - ga.x) + uy * (gc.x - ga.x) + uz * (ge.x - ga.x)
                  + ux * uy * (ga.x - gb.x - gc.x + gd.x) + uy * uz * (ga.x - gc.x - ge.x + gg.x)
                  + uz * ux * (ga.x - gb.x - ge.x + gf.x)
                  + ux * uy * uz * (-ga.x + gb.x + gc.x - gd.x + ge.x - gf.x - gg.x + gh.x)
                  + dux * (k1 + uy * k4 + uz * k6 + k7 * uy * uz);
        double dy = ga.y + ux * (gb.y - ga.y) + uy * (gc.y - ga.y) + uz * (ge.y - ga.y)
                  + ux * uy * (ga.y - gb.y - gc.y + gd.y) + uy * uz * (ga.y - gc.y - ge.y + gg.y)
                  + uz * ux * (ga.y - gb.y - ge.y + gf.y)
                  + ux * uy * uz * (-ga.y + gb.y + gc.y - gd.y + ge.y - gf.y - gg.y + gh.y)
                  + duy * (k2 + uz * k5 + ux * k4 + k7 * uz * ux);
        double dz = ga.z + ux * (gb.z - ga.z) + uy * (gc.z - ga.z) + uz * (ge.z - ga.z)
                  + ux * uy * (ga.z - gb.z - gc.z + gd.z) + uy * uz * (ga.z - gc.z - ge.z + gg.z)
                  + uz * ux * (ga.z - gb.z - ge.z + gf.z)
                  + ux * uy * uz * (-ga.z + gb.z + gc.z - gd.z + ge.z - gf.z - gg.z + gh.z)
                  + duz * (k3 + ux * k6 + uy * k5 + k7 * ux * uy);

        return new Noise(value, dx, dy, dz);
    }

    /// <summary>Value-only twin of <see cref="Noised"/>: same lattice, same result, half the work.</summary>
    private static double GradientNoise(float cbx, float cby, float cbz, float x, float y, float z)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), iz = MathF.Floor(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
        double uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        float bx = cbx + ix, by = cby + iy, bz = cbz + iz;

        double C(int ox, int oy, int oz)
        {
            var g = Hash3(Mod(bx + ox, PeriodF), Mod(by + oy, PeriodF), Mod(bz + oz, PeriodF));
            return g.x * (fx - ox) + g.y * (fy - oy) + g.z * (fz - oz);
        }

        double L(double a, double b, double t) => a + (b - a) * t;
        return L(L(L(C(0, 0, 0), C(1, 0, 0), ux), L(C(0, 1, 0), C(1, 1, 0), ux), uy),
                 L(L(C(0, 0, 1), C(1, 0, 1), ux), L(C(0, 1, 1), C(1, 1, 1), ux), uy), uz);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double Smoothstep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>A baked cube atlas read the way the shader reads it: manual bilinear on texels.</summary>
    private sealed class Atlas
    {
        private readonly float[] _rgba;
        private readonly int _width;

        public Atlas(SKBitmap bitmap)
        {
            _width = bitmap.Width;
            _rgba = new float[bitmap.Width * bitmap.Height * 4];
            var pixels = bitmap.Pixels;
            for (int i = 0; i < pixels.Length; i++)
            {
                _rgba[i * 4] = pixels[i].Red / 255f;
                _rgba[i * 4 + 1] = pixels[i].Green / 255f;
                _rgba[i * 4 + 2] = pixels[i].Blue / 255f;
                _rgba[i * 4 + 3] = pixels[i].Alpha / 255f;
            }
        }

        public (double R, double G, double B, double A) Sample(Vec3 p)
        {
            (int face, double u, double v) = CubeMap.Project(p);
            double st_x = CubeMap.ToTilePixel(u);
            double st_y = CubeMap.ToTilePixel(v);
            (int ox, int oy) = CubeMap.TileOrigin(face);

            double sx = st_x - 0.5, sy = st_y - 0.5;
            int bx = (int)Math.Floor(sx), by = (int)Math.Floor(sy);
            double fx = sx - bx, fy = sy - by;
            bx = Math.Clamp(bx, 0, CubeMap.FaceRes - 2);
            by = Math.Clamp(by, 0, CubeMap.FaceRes - 2);

            (double, double, double, double) T(int x, int y)
            {
                int i = ((oy + y) * _width + ox + x) * 4;
                return (_rgba[i], _rgba[i + 1], _rgba[i + 2], _rgba[i + 3]);
            }

            var t00 = T(bx, by); var t10 = T(bx + 1, by);
            var t01 = T(bx, by + 1); var t11 = T(bx + 1, by + 1);

            double M(double a, double b, double c, double d)
                => (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;

            return (M(t00.Item1, t10.Item1, t01.Item1, t11.Item1),
                    M(t00.Item2, t10.Item2, t01.Item2, t11.Item2),
                    M(t00.Item3, t10.Item3, t01.Item3, t11.Item3),
                    M(t00.Item4, t10.Item4, t01.Item4, t11.Item4));
        }
    }
}
