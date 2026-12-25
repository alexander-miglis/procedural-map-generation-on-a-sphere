using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>
/// The weather where the camera is, from one frame to the next: it changes over some seconds rather than
/// at once, the wind carries the clouds along, drops fall, and now and then lightning strikes.
/// </summary>
public sealed class WeatherScene
{
    /// <summary>A stroke of lightning. Its pieces are metres east, north and up from its foot.</summary>
    public sealed record Stroke(double Start, Vec3 Foot, double Level, float[] Pieces, bool ToGround, double[] Beats, double[] Force)
    {
        public const int Floats = 8;

        public double Glow(double now)
        {
            double light = 0;
            for (int i = 0; i < Beats.Length; i++)
            {
                double since = now - Start - Beats[i];
                if (since >= 0) light = Math.Max(light, Force[i] * Math.Exp(-since / 0.06));
            }
            return light;
        }
    }

    /// <summary>Seconds in which there is lightning or there is not, and how long a stroke is remembered.</summary>
    private const double Turn = 2.5, Lasts = 0.8;

    /// <summary>Above this the weather is the planet's own, whatever has been asked for: metres of the eye over the ground.</summary>
    private const double AskedTo = 60_000, AskedNoMore = 200_000;

    private readonly Dictionary<long, Stroke?> _strokes = new();
    private Vec3 _was;
    private bool _begun;
    private double _asked;

    /// <summary>What has been asked for by hand, and how far it overrules the climate, 0..1.</summary>
    public Sky Asked { get; private set; } = Sky.Clear;
    public double AskedShare { get; private set; }

    /// <summary>The weather over the eye.</summary>
    public Sky Here { get; private set; } = Sky.Clear;

    /// <summary>Metres the wind has carried the clouds, and the drops have fallen: east, north, up.</summary>
    public Vec3 Drift { get; private set; }
    public Vec3 Fallen { get; private set; }

    /// <summary>Metres a second: rain and snow, east, north, up.</summary>
    public Vec3 Fall { get; private set; }

    /// <summary>The ground that fog lies on, and how much higher than usual clouds stand here, metres.</summary>
    public double FogLevel { get; private set; }
    public double Lift { get; private set; }

    /// <summary>The stroke of this moment, if there is one, and its light where the eye is.</summary>
    public Stroke? Now { get; private set; }
    public double Flash { get; private set; }

    /// <summary>Goes straight to the weather asked for, as if it had always been so.</summary>
    public void Settle() => _begun = false;

    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <param name="ground">Metres above the sea of the ground under the eye; <paramref name="lie"/> the same without its hills.</param>
    /// <param name="above">Metres of the eye above that ground.</param>
    public void Advance(WeatherMap map, WeatherOptions options, SeaState set, Vec3 camera, double ground, double lie, double above, double seconds, double dt)
    {
        // Five kilometres in one frame is a jump, not a flight.
        if (camera.Dot(_was) < 1 - 3e-7) _begun = false;
        _was = camera;
        // Time may stand still while the camera moves on.
        double ease = _begun ? 1 - Math.Exp(-Math.Max(dt, 1 / 120.0) / 2.6) : 1, quick = _begun ? 1 - Math.Exp(-Math.Max(dt, 1 / 120.0) / 1.2) : 1;
        _begun = true;

        Sky climate = map.At(camera);
        bool byHand = options.Kind != WeatherKind.Climate;
        if (byHand)
        {
            Sky wanted = Sky.Lerp(Sky.Clear, Sky.Of(options.Kind), options.Strength);
            // Coming from the climate, set out from what is there.
            if (_asked < 1e-3) Asked = climate;
            Asked = Sky.Lerp(Asked, wanted, ease);
        }
        _asked += ((byHand ? 1 : 0) - _asked) * ease;
        AskedShare = _asked * (1 - Smooth(AskedTo, AskedNoMore, above));
        Here = Sky.Lerp(climate, Asked, AskedShare);
        if (!byHand) Here = Sky.Lerp(Sky.Clear, Here, options.Strength);

        FogLevel += (Math.Max(ground, 0) - FogLevel) * quick;
        double clearance = Math.Max(ground - lie - 450, 0) * (1 - Smooth(2500, 6000, above));
        Lift += (clearance - Lift) * quick;

        Vec3.TangentFrame(camera, out Vec3 east, out Vec3 north);
        double way = set.WindDirectionDegrees * Math.PI / 180, wind = options.DrivesSea ? Here.Wind : set.WindSpeed;
        // Aloft it blows harder than on the ground.
        Drift += (east * Math.Sin(way) + north * Math.Cos(way)) * ((6 + 1.7 * wind) * dt);
        double carried = wind * (Here.Frozen > 0.5 ? 0.8 : 0.42), down = Here.Frozen > 0.5 ? 1.1 + 0.055 * wind : 8.6;
        Fall = new Vec3(Math.Sin(way) * carried, Math.Cos(way) * carried, -down);
        Fallen += Fall * dt;
    }

    /// <summary>Finds the stroke of this moment. They strike by a table of their own, so the same second always has the same one.</summary>
    public void Strike(double seconds, Vec3 camera, double cloudFoot, Func<Vec3, double> levelAt)
    {
        Now = null;
        Flash = 0;
        double strokes = Here.Strokes;
        long turn = (long)Math.Floor(seconds / Turn);
        foreach (long old in _strokes.Keys.Where(k => k < turn - 1 || k > turn).ToArray()) _strokes.Remove(old);
        if (strokes <= 0) return;
        for (long k = turn - 1; k <= turn; k++)
        {
            if (!_strokes.TryGetValue(k, out Stroke? s)) _strokes[k] = s = Make(k, strokes, camera, cloudFoot, levelAt);
            if (s is null || seconds < s.Start || seconds > s.Start + Lasts) continue;
            double away = Math.Acos(Math.Clamp(s.Foot.Dot(camera), -1, 1)) * Geo.Radius;
            double light = s.Glow(seconds) * (s.ToGround ? 1 : 0.6) / (1 + away * away / 2.2e7);
            if (Now is null || light > Flash) (Now, Flash) = (s, light);
        }
    }

    private static Stroke? Make(long turn, double strokes, Vec3 camera, double cloudFoot, Func<Vec3, double> levelAt)
    {
        var rng = new Random(unchecked((int)(turn * 7919 + 0x1157)));
        rng.NextDouble();
        if (rng.NextDouble() > strokes / 60 * Turn) return null;
        double start = (turn + rng.NextDouble() * 0.6) * Turn, bearing = rng.NextDouble() * 2 * Math.PI, away = 700 + 8500 * Math.Pow(rng.NextDouble(), 1.6);
        Vec3 foot = Geo.Offset(camera, bearing, away);
        bool toGround = rng.NextDouble() < 0.62;
        double level = Math.Max(levelAt(foot), 0), tall = Math.Max(cloudFoot + 150 - level, 400);
        int beats = rng.Next(2, 5);
        var beat = new double[beats];
        var force = new double[beats];
        for (int i = 0; i < beats; i++)
        {
            beat[i] = i == 0 ? 0 : beat[i - 1] + 0.05 + 0.11 * rng.NextDouble();
            force[i] = i == 0 ? 1 : 0.35 + 0.6 * rng.NextDouble();
        }
        var pieces = new List<float>();
        if (toGround)
        {
            var top = new Vec3((rng.NextDouble() - 0.5) * 900, (rng.NextDouble() - 0.5) * 900, tall);
            Fork(rng, pieces, top, new Vec3(0, 0, -5), 1.4, 1, 0);
        }
        return new Stroke(start, foot, level, pieces.ToArray(), toGround, beat, force);
    }

    /// <summary>A crooked line, bent again between its bends, that throws off weaker ones on its way down.</summary>
    private static void Fork(Random rng, List<float> to, Vec3 from, Vec3 end, double width, double light, int depth)
    {
        var line = new List<Vec3> { from, end };
        for (int pass = 0; pass < 6; pass++)
        {
            var finer = new List<Vec3>(line.Count * 2);
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vec3 a = line[i], b = line[i + 1];
                double off = (b - a).Length * 0.17;
                finer.Add(a);
                finer.Add((a + b) * 0.5 + new Vec3(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, (rng.NextDouble() - 0.5) * 0.5) * (2 * off));
            }
            finer.Add(line[^1]);
            line = finer;
        }
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vec3 a = line[i], b = line[i + 1];
            double along = (double)i / line.Count, fade = depth == 0 ? 1 : 1 - along;
            foreach (double v in new[] { a.X, a.Y, a.Z, b.X, b.Y, b.Z, width * (depth == 0 ? 1 : 1 - 0.6 * along), light * fade }) to.Add((float)v);
            if (depth < 2 && i > 3 && rng.NextDouble() < (depth == 0 ? 0.10 : 0.05))
            {
                double turn = rng.NextDouble() * Math.PI * 2, far = (end - a).Length * (0.18 + 0.30 * rng.NextDouble());
                var aim = a + new Vec3(Math.Cos(turn) * 0.75, Math.Sin(turn) * 0.75, -0.75 - 0.3 * rng.NextDouble()) * far;
                Fork(rng, to, a, aim, width * 0.55, light * 0.45, depth + 1);
            }
        }
    }
}
