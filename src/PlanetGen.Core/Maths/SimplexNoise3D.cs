namespace PlanetGen.Core.Maths;

/// <summary>
/// Seeded 3D simplex noise (Perlin's simplex, Gustavson's formulation). Sampled on the unit
/// sphere it gives seamless noise with no projection distortion, which is exactly what a
/// planet needs.
/// </summary>
public sealed class SimplexNoise3D
{
    // Flattened: a double[,] costs a two-dimensional bounds check on every access, and this is
    // read four times per noise sample.
    private static readonly double[] Grad3 =
    {
        1, 1, 0, -1, 1, 0, 1, -1, 0, -1, -1, 0,
        1, 0, 1, -1, 0, 1, 1, 0, -1, -1, 0, -1,
        0, 1, 1, 0, -1, 1, 0, 1, -1, 0, -1, -1
    };

    private const double F3 = 1.0 / 3.0;
    private const double G3 = 1.0 / 6.0;

    private readonly byte[] _perm = new byte[512];
    private readonly byte[] _permMod12 = new byte[512];

    public SimplexNoise3D(int seed)
    {
        var rng = new Rng(seed);
        var p = new byte[256];
        for (int i = 0; i < 256; i++) p[i] = (byte)i;
        for (int i = 255; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (p[i], p[j]) = (p[j], p[i]);
        }
        for (int i = 0; i < 512; i++)
        {
            _perm[i] = p[i & 255];
            _permMod12[i] = (byte)(_perm[i] % 12);
        }
    }

    private static int FastFloor(double x) => x >= 0 ? (int)x : (int)x - 1;

    private static double Dot(int g, double x, double y, double z)
    {
        int i = g * 3;
        return Grad3[i] * x + Grad3[i + 1] * y + Grad3[i + 2] * z;
    }

    /// <summary>Single octave of noise, roughly in [-1, 1].</summary>
    public double Noise(double xin, double yin, double zin)
    {
        double n0, n1, n2, n3;

        double s = (xin + yin + zin) * F3;
        int i = FastFloor(xin + s), j = FastFloor(yin + s), k = FastFloor(zin + s);
        double t = (i + j + k) * G3;
        double x0 = xin - (i - t), y0 = yin - (j - t), z0 = zin - (k - t);

        int i1, j1, k1, i2, j2, k2;
        if (x0 >= y0)
        {
            if (y0 >= z0) { i1 = 1; j1 = 0; k1 = 0; i2 = 1; j2 = 1; k2 = 0; }
            else if (x0 >= z0) { i1 = 1; j1 = 0; k1 = 0; i2 = 1; j2 = 0; k2 = 1; }
            else { i1 = 0; j1 = 0; k1 = 1; i2 = 1; j2 = 0; k2 = 1; }
        }
        else
        {
            if (y0 < z0) { i1 = 0; j1 = 0; k1 = 1; i2 = 0; j2 = 1; k2 = 1; }
            else if (x0 < z0) { i1 = 0; j1 = 1; k1 = 0; i2 = 0; j2 = 1; k2 = 1; }
            else { i1 = 0; j1 = 1; k1 = 0; i2 = 1; j2 = 1; k2 = 0; }
        }

        double x1 = x0 - i1 + G3, y1 = y0 - j1 + G3, z1 = z0 - k1 + G3;
        double x2 = x0 - i2 + 2 * G3, y2 = y0 - j2 + 2 * G3, z2 = z0 - k2 + 2 * G3;
        double x3 = x0 - 1 + 3 * G3, y3 = y0 - 1 + 3 * G3, z3 = z0 - 1 + 3 * G3;

        int ii = i & 255, jj = j & 255, kk = k & 255;
        int gi0 = _permMod12[ii + _perm[jj + _perm[kk]]];
        int gi1 = _permMod12[ii + i1 + _perm[jj + j1 + _perm[kk + k1]]];
        int gi2 = _permMod12[ii + i2 + _perm[jj + j2 + _perm[kk + k2]]];
        int gi3 = _permMod12[ii + 1 + _perm[jj + 1 + _perm[kk + 1]]];

        double t0 = 0.6 - x0 * x0 - y0 * y0 - z0 * z0;
        if (t0 < 0) n0 = 0.0; else { t0 *= t0; n0 = t0 * t0 * Dot(gi0, x0, y0, z0); }

        double t1 = 0.6 - x1 * x1 - y1 * y1 - z1 * z1;
        if (t1 < 0) n1 = 0.0; else { t1 *= t1; n1 = t1 * t1 * Dot(gi1, x1, y1, z1); }

        double t2 = 0.6 - x2 * x2 - y2 * y2 - z2 * z2;
        if (t2 < 0) n2 = 0.0; else { t2 *= t2; n2 = t2 * t2 * Dot(gi2, x2, y2, z2); }

        double t3 = 0.6 - x3 * x3 - y3 * y3 - z3 * z3;
        if (t3 < 0) n3 = 0.0; else { t3 *= t3; n3 = t3 * t3 * Dot(gi3, x3, y3, z3); }

        return 32.0 * (n0 + n1 + n2 + n3);
    }

    public double Noise(Vec3 p) => Noise(p.X, p.Y, p.Z);

    /// <summary>Fractional Brownian motion: several octaves summed, normalised to roughly [-1, 1].</summary>
    public double Fbm(Vec3 p, int octaves, double frequency, double lacunarity = 2.0, double gain = 0.5)
    {
        double sum = 0, amp = 1, norm = 0, freq = frequency;
        for (int o = 0; o < Math.Max(1, octaves); o++)
        {
            sum += amp * Noise(p.X * freq, p.Y * freq, p.Z * freq);
            norm += amp;
            amp *= gain;
            freq *= lacunarity;
        }
        return norm > 0 ? sum / norm : 0;
    }
}
