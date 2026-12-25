using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// The weather over the whole planet at any moment: a cube map of <see cref="Sky"/>, a pure function
/// of the planet and the time.
///
/// Unsettled air is a noise field that drifts and changes shape. The climate decides what it brings:
/// little over a desert, much over wet country, snow where it is cold. A moment is worked out every
/// few seconds, off the frame, and what lies between two of them is blended.
/// </summary>
public sealed class WeatherMap
{
    /// <summary>Texels along a face. One is about 80 km: a front is some hundreds across.</summary>
    public const int Res = 128;
    /// <summary>Seconds in which the noise the fronts are made of moves on by one. A front takes some ten minutes to pass.</summary>
    private const double Slow = 3000;
    public const int Texels = 6 * Res * Res;

    private const float Sea = 0.62f;
    public const double Freezing = Biomes.IceTemperature + 0.22;

    /// <summary>Seconds between two worked-out moments.</summary>
    private const double Step = 8;

    private readonly SimplexNoise3D _noise;
    private readonly Vec3[] _at = new Vec3[Texels];
    private readonly float[] _moisture = new float[Texels], _warmth = new float[Texels];
    private readonly double _freezing;
    private readonly Dictionary<long, Task<byte[]>> _moments = new();
    private readonly byte[] _now = new byte[Texels * 4];
    private double _shown = double.NaN, _season, _asked = double.NaN;
    private readonly byte[] _land = new byte[CubeMap.AtlasWidth * CubeMap.AtlasHeight];

    /// <param name="fields">The atlas of <see cref="FieldTexture.BakeFields"/>: G moisture, B temperature.</param>
    public WeatherMap(Planet planet, SKBitmap fields)
    {
        _noise = new SimplexNoise3D(planet.Options.Seed ^ 0x5EA7);
        _freezing = Freezing;
        ReadOnlySpan<byte> pixels = fields.GetPixelSpan();
        for (int i = 0; i < _land.Length; i++) _land[i] = pixels[i * 4];
        for (int i = 0; i < Texels; i++)
        {
            Vec3 p = _at[i] = Direction(i / (Res * Res), (i % Res + 0.5) / Res * 2 - 1, (i / Res % Res + 0.5) / Res * 2 - 1);
            (int face, double u, double v) = CubeMap.Project(p);
            (int ox, int oy) = CubeMap.TileOrigin(face);
            SKColor c = fields.GetPixel(ox + Math.Clamp((int)CubeMap.ToTilePixel(u), 0, CubeMap.FaceRes - 1),
                                        oy + Math.Clamp((int)CubeMap.ToTilePixel(v), 0, CubeMap.FaceRes - 1));
            // The sea has all the water it wants, whatever the moisture field says of it.
            _moisture[i] = c.Red < 127 ? Sea : c.Green / 255f;
            _warmth[i] = c.Blue / 255f;
        }
    }

    /// <summary>The direction OpenGL gives a texel of a cube map face.</summary>
    private static Vec3 Direction(int face, double s, double t) => (face switch
    {
        0 => new Vec3(1, -t, -s),
        1 => new Vec3(-1, -t, s),
        2 => new Vec3(s, 1, t),
        3 => new Vec3(s, -1, -t),
        4 => new Vec3(s, -t, 1),
        _ => new Vec3(-s, -t, -1)
    }).Normalized();

    private static (int Face, double S, double T) Texel(Vec3 p)
    {
        double x = Math.Abs(p.X), y = Math.Abs(p.Y), z = Math.Abs(p.Z);
        if (x >= y && x >= z) return p.X > 0 ? (0, -p.Z / x, -p.Y / x) : (1, p.Z / x, -p.Y / x);
        if (y >= z) return p.Y > 0 ? (2, p.X / y, p.Z / y) : (3, p.X / y, -p.Z / y);
        return p.Z > 0 ? (4, p.X / z, -p.Y / z) : (5, -p.X / z, -p.Y / z);
    }

    /// <summary>
    /// Elevation without its hills, -1..1: what the shaders read as fields.r, and what the clouds keep their height over.
    /// </summary>
    public double LandAt(Vec3 direction)
    {
        (int face, double u, double v) = CubeMap.Project(direction);
        (int ox, int oy) = CubeMap.TileOrigin(face);
        double x = Math.Clamp(CubeMap.ToTilePixel(u) - 0.5, 0, CubeMap.FaceRes - 2), y = Math.Clamp(CubeMap.ToTilePixel(v) - 0.5, 0, CubeMap.FaceRes - 2);
        int x0 = (int)x, y0 = (int)y;
        double fx = x - x0, fy = y - y0;
        double P(int dx, int dy) => _land[(oy + y0 + dy) * CubeMap.AtlasWidth + ox + x0 + dx];
        return ((P(0, 0) * (1 - fx) + P(1, 0) * fx) * (1 - fy) + (P(0, 1) * (1 - fx) + P(1, 1) * fx) * fy) / 127.5 - 1;
    }

    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// How much warmer or colder than on average it is at some time of the year. The sea keeps its
    /// warmth, so winters are mild there.
    /// </summary>
    /// <param name="season">0..1 from the northern spring.</param>
    private static double Swing(Vec3 p, double season, bool sea)
    {
        double sun = Math.Sin(2 * Math.PI * season) * Math.Clamp(p.Z * 1.35, -1, 1);
        // Winters differ more from place to place than summers do.
        return sun * (sea ? 0.12 : sun < 0 ? 0.40 : 0.18);
    }

    /// <summary>
    /// How cold it is to live somewhere now, 0 on a mild day .. 1 in hard frost.
    /// </summary>
    public double Chill(Vec3 direction, double season, bool night)
    {
        (int face, double s, double t) = Texel(direction);
        int i = (face * Res + Math.Clamp((int)((t + 1) / 2 * Res), 0, Res - 1)) * Res + Math.Clamp((int)((s + 1) / 2 * Res), 0, Res - 1);
        double warm = _warmth[i] + Swing(direction, season, false) - (night ? 0.03 : 0);
        return 1 - Smooth(_freezing - 0.02, _freezing + 0.13, warm);
    }

    private (Sky Sky, double Winter) Work(int i, double seconds, double season)
    {
        Vec3 p = _at[i];
        double turn = seconds / Slow, m = _moisture[i], swing = Swing(p, season, m == Sea), warm = _warmth[i] + swing;
        // Bent by a slower field first: air goes round in whirls, not in blobs.
        var drift = new Vec3(turn * 0.35, -turn * 0.2, turn * 0.9);
        var bend = new Vec3(_noise.Noise(p * 1.9 + drift), _noise.Noise(p * 1.9 + drift + new Vec3(17, 5, 3)), _noise.Noise(p * 1.9 + drift + new Vec3(5, 23, 11)));
        Vec3 q = p * 2.6 + bend * 0.85;
        double air = _noise.Fbm(q + drift * 1.6 + new Vec3(41, 7, 19), 4, 1.0, 2.1, 0.52) * 1.55;

        double unsettled = 0.5 + 0.5 * air + 0.42 * (m - 0.5);
        double cover = Smooth(0.24, 0.80, unsettled);
        double damp = Smooth(0.44, 1.02, unsettled) * Smooth(0.05, 0.30, m);
        // Heat builds thunderheads; cold air holds little water and stays shallow.
        double heat = Smooth(0.45, 0.82, warm);
        double depth = 0.16 + 0.40 * cover + damp * (0.10 + 0.40 * heat);
        double frozen = 1 - Smooth(_freezing - 0.035, _freezing + 0.035, warm);
        // Snow that fell some time this winter and has not melted since. Dry country sees little of it.
        double winter = m == Sea ? 0 : (1 - Smooth(_freezing - 0.06, _freezing + 0.02, warm)) * Smooth(0.10, 0.30, m) * Smooth(0.01, 0.05, -swing);
        return (new Sky(cover, Math.Min(depth, 1), damp, frozen, 0, 0), winter);
    }

    private byte[] Moment(long step, double season, bool hurry)
    {
        var map = new byte[Texels * 4];
        void Row(int row)
        {
            for (int i = row * Res; i < (row + 1) * Res; i++)
            {
                (Sky s, double winter) = Work(i, step * Step, season);
                map[i * 4] = (byte)(s.Cover * 255 + 0.5);
                map[i * 4 + 1] = (byte)(s.Depth * 255 + 0.5);
                map[i * 4 + 2] = (byte)(s.Damp * 255 + 0.5);
                map[i * 4 + 3] = (byte)((s.Frozen + winter) * 127.5 + 0.5);
            }
        }
        if (hurry) Core.Internal.Work.For(6 * Res, Row);
        else for (int row = 0; row < 6 * Res; row++) Row(row);
        return map;
    }

    /// <summary>A moment that is needed now. Normally <see cref="Foresee"/> has it ready.</summary>
    private byte[] Ask(long step)
    {
        if (!_moments.TryGetValue(step, out var moment)) _moments[step] = moment = Task.FromResult(Moment(step, _season, hurry: true));
        return moment.Result;
    }

    /// <summary>
    /// Works out a moment well before it is needed, on a thread of its own. The shared ones may all be busy
    /// for longer than that with the ground and the towns, and then the picture would stop.
    /// </summary>
    private void Foresee(long step)
    {
        double season = _season;
        if (!_moments.ContainsKey(step))
            _moments[step] = Task.Factory.StartNew(() => Moment(step, season, hurry: false), default, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>
    /// Brings <see cref="Pixels"/> to this moment. True when they changed. The first moment is waited
    /// for, the ones after it are ready before they are needed.
    /// </summary>
    /// <param name="season">0..1 from the northern spring. It creeps in with every new moment.</param>
    public bool Advance(double seconds, double season = 0)
    {
        bool leapt = !(Math.Abs(season - _asked) < 0.02 || Math.Abs(season - _asked) > 0.98);
        if (!leapt && Math.Abs(seconds - _shown) < 0.2) return false;
        _season = season;
        if (leapt)
        {
            _moments.Clear();
            _asked = season;
        }
        long step = (long)Math.Floor(seconds / Step);
        byte[] a = Ask(step), b = Ask(step + 1);
        if (!_moments.ContainsKey(step + 2)) _asked = season;
        Foresee(step + 2);
        foreach (long old in _moments.Keys.Where(k => k < step || k > step + 2).ToArray()) _moments.Remove(old);
        int t = (int)((seconds / Step - step) * 256);
        for (int i = 0; i < _now.Length; i++) _now[i] = (byte)(a[i] + ((b[i] - a[i]) * t >> 8));
        _shown = seconds;
        return true;
    }

    /// <summary>RGBA, face by face in OpenGL's order: cover, depth, damp, and half frozen plus half the snow of the winter.</summary>
    public byte[] Pixels => _now;

    /// <summary>The weather over a place, as the picture has it.</summary>
    public Sky At(Vec3 direction)
    {
        (int face, double s, double t) = Texel(direction);
        double x = Math.Clamp((s + 1) / 2 * Res - 0.5, 0, Res - 1.001), y = Math.Clamp((t + 1) / 2 * Res - 0.5, 0, Res - 1.001);
        int x0 = (int)x, y0 = (int)y;
        double fx = x - x0, fy = y - y0;
        double Channel(int c)
        {
            double P(int dx, int dy) => _now[(face * Res * Res + (y0 + dy) * Res + x0 + dx) * 4 + c] / 255.0;
            return (P(0, 0) * (1 - fx) + P(1, 0) * fx) * (1 - fy) + (P(0, 1) * (1 - fx) + P(1, 1) * fx) * fy;
        }
        var sky = new Sky(Channel(0), Channel(1), Channel(2), Math.Min(Channel(3) * 2, 1), 0, 0);
        double wind = 4 + 5 * sky.Cover + 5 * sky.Falling + 7 * Smooth(0.75, 1, sky.Depth) * sky.Falling;
        // Fog gathers in damp country where the air is still and nothing keeps the ground from cooling.
        double moist = _moisture[(face * Res + (int)(y + 0.5)) * Res + (int)(x + 0.5)], turn = _shown / Slow;
        double bank = Smooth(0.30, 0.62, _noise.Noise(direction * 11 + new Vec3(3, 31, 7) + new Vec3(turn, -turn, turn) * 0.8));
        double mist = 0.05 * sky.Falling + 0.04 * sky.Snow + 0.75 * bank * Smooth(0.42, 0.60, moist) * (1 - Smooth(0.25, 0.60, sky.Cover));
        wind *= 1 - 0.6 * bank * (1 - sky.Cover);
        return sky with { Wind = wind, Mist = mist };
    }

    /// <summary>Shares of the planet, for checking that no kind of weather crowds out the rest.</summary>
    public (double Cover, double Rain, double Snow, double Thunder, double Clear) Census(bool land)
    {
        double cover = 0, rain = 0, snow = 0, thunder = 0, clear = 0;
        int n = 0;
        for (int i = 0; i < Texels; i++)
        {
            if (land && Math.Abs(_moisture[i] - 0.62f) < 1e-6) continue;
            var s = new Sky(_now[i * 4] / 255.0, _now[i * 4 + 1] / 255.0, _now[i * 4 + 2] / 255.0, Math.Min(_now[i * 4 + 3] / 127.5, 1), 0, 0);
            n++;
            cover += s.Cover;
            if (s.Rain > 0.15) rain++;
            if (s.Snow > 0.15) snow++;
            if (s.Strokes > 1) thunder++;
            if (s.Cover < 0.25) clear++;
        }
        return (cover / n, rain / n, snow / n, thunder / n, clear / n);
    }
}
