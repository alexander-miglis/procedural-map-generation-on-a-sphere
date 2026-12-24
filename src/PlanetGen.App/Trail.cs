using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.App;

/// <summary>
/// A way that something travels to and fro: a road, a street, a sea lane, a reach of river.
///
/// Only the part near the camera is known in metres. The whole of it is known in stages of a fixed
/// nominal length, and travellers are timed by those. So where someone is at a given moment does not
/// depend on who is looking or how much of the road has been surveyed.
/// </summary>
internal sealed class Trail
{
    public readonly record struct Crossing(double From, double To, Vec3 A, Vec3 B, double Water, BridgeSpec Bridge);

    private readonly Vec3[] _points, _ways;
    private readonly double[] _at, _level;
    private readonly double[] _nominal, _real;      // the stage joints that are known, in both measures

    /// <summary>Length of the whole of it, nominal metres.</summary>
    public double Nominal { get; }
    public double Length => _at[^1];
    public IReadOnlyList<Crossing> Bridges { get; init; } = Array.Empty<Crossing>();
    public IReadOnlyList<(double From, double To)> Gaps { get; init; } = Array.Empty<(double, double)>();

    /// <param name="points">The surveyed part.</param>
    /// <param name="level">Height at each point, metres.</param>
    /// <param name="joints">Index of the point at each stage joint, from first to last.</param>
    /// <param name="nominalAt">Nominal metres along the whole way at each of those.</param>
    /// <param name="nominal">Nominal metres of the whole.</param>
    public Trail(Vec3[] points, double[] level, int[] joints, double[] nominalAt, double nominal)
    {
        _points = points;
        _level = level;
        _at = new double[points.Length];
        _ways = new Vec3[points.Length];
        for (int i = 1; i < points.Length; i++) _at[i] = _at[i - 1] + Geo.Meters(points[i - 1], points[i]);
        for (int i = 0; i < points.Length; i++)
            _ways[i] = (points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)]).Normalized();
        _nominal = nominalAt;
        _real = joints.Select(j => _at[j]).ToArray();
        Nominal = nominal;
    }

    /// <summary>One that is known from end to end.</summary>
    public static Trail Whole(Vec3[] points, double[] level)
    {
        double length = 0;
        for (int i = 1; i < points.Length; i++) length += Geo.Meters(points[i - 1], points[i]);
        return new Trail(points, level, new[] { 0, points.Length - 1 }, new[] { 0, length }, length);
    }

    /// <summary>Metres along the surveyed part, or NaN if that place has not been surveyed.</summary>
    public double Real(double nominal)
    {
        if (nominal < _nominal[0] || nominal > _nominal[^1]) return double.NaN;
        int i = Math.Clamp(Array.BinarySearch(_nominal, nominal) is var k && k < 0 ? ~k : k, 1, _nominal.Length - 1);
        double t = (nominal - _nominal[i - 1]) / (_nominal[i] - _nominal[i - 1]);
        return _real[i - 1] + (_real[i] - _real[i - 1]) * t;
    }

    /// <summary>Metres since the last stage joint, which mean the same whatever part has been surveyed.</summary>
    public double SinceJoint(double s)
    {
        int i = Array.BinarySearch(_real, s);
        if (i < 0) i = Math.Max(~i - 1, 0);
        return s - _real[i];
    }

    public struct Spot
    {
        public Vec3 At, Forward;
        public double Level, Slope;
        public bool OnBridge, InGap;
    }

    /// <summary>The place a distance along, and the way the trail runs there.</summary>
    public Spot Look(double s)
    {
        s = Math.Clamp(s, 0, _at[^1]);
        int i = Array.BinarySearch(_at, s);
        i = Math.Clamp(i < 0 ? ~i : i, 1, _at.Length - 1);
        double step = Math.Max(_at[i] - _at[i - 1], 1e-6), t = (s - _at[i - 1]) / step;
        var spot = new Spot
        {
            At = Vec3.Lerp(_points[i - 1], _points[i], t).Normalized(),
            Forward = Vec3.Lerp(_ways[i - 1], _ways[i], t).Normalized(),
            Level = _level[i - 1] + (_level[i] - _level[i - 1]) * t,
            Slope = (_level[i] - _level[i - 1]) / step
        };
        foreach (Crossing b in Bridges)
        {
            if (s < b.From || s > b.To) continue;
            double u = (s - b.From) / (b.To - b.From), z = (u - 0.5) * (b.To - b.From);
            spot.At = Vec3.Lerp(b.A, b.B, u).Normalized();
            spot.Forward = (b.B - b.A).Normalized();
            spot.Level = b.Water + b.Bridge.RoadAt((float)z);
            spot.Slope = (b.Bridge.RoadAt((float)z + 0.8f) - b.Bridge.RoadAt((float)z - 0.8f)) / 1.6;
            spot.OnBridge = true;
        }
        foreach (var (from, to) in Gaps) spot.InGap |= s > from && s < to;
        return spot;
    }

    /// <summary>Metres along of the point nearest to one, and how far off it is.</summary>
    public (double At, double Off) Nearest(Vec3 p)
    {
        int best = 0;
        double off = double.MaxValue;
        for (int i = 0; i < _points.Length; i++)
        {
            double d = (_points[i] - p).LengthSquared;
            if (d < off) { off = d; best = i; }
        }
        return (_at[best], Math.Sqrt(off) * Geo.Radius);
    }

    /// <summary>
    /// Follows something that goes to one end, waits, comes about, and goes back on the other side of
    /// the way. Travellers keep to the right.
    /// </summary>
    public readonly struct Journey
    {
        public required double From { get; init; }          // where it turns, nominal metres
        public required double To { get; init; }
        public required double Speed { get; init; }
        public required double Start { get; init; }         // seconds into its round at time zero
        public required double Wait { get; init; }          // seconds at each end
        public required double Lane { get; init; }          // metres right of the middle
        public required double Turn { get; init; }          // radius it comes about in

        public double Round => 2 * ((To - From) / Speed + Wait + Math.PI * Turn / (Speed * 0.6));
    }

    /// <summary>Where a journey stands: which way it is headed, and how far along, turns included.</summary>
    public struct Head
    {
        public int Way;             // +1 or -1
        public double Along;        // metres in the direction of travel; past the end when coming about
        public double End, Begin;   // where it turns, in the same measure; infinite if not surveyed
        public bool Moving;
    }

    public bool Find(in Journey j, double seconds, out Head head)
    {
        head = default;
        double t = seconds + j.Start, leg = (j.To - j.From) / j.Speed, about = Math.PI * j.Turn / (j.Speed * 0.6), half = leg + j.Wait + about;
        t -= Math.Floor(t / (2 * half)) * 2 * half;
        head.Way = t < half ? 1 : -1;
        if (t >= half) t -= half;
        double run = Math.Min(t, leg) * j.Speed;
        double s = Real(head.Way > 0 ? j.From + run : j.To - run);
        if (double.IsNaN(s)) return false;
        double a = Real(j.From), b = Real(j.To);
        head.Along = head.Way * s;
        head.Begin = head.Way > 0 ? (double.IsNaN(a) ? double.NegativeInfinity : a) : double.IsNaN(b) ? double.NegativeInfinity : -b;
        head.End = head.Way > 0 ? (double.IsNaN(b) ? double.PositiveInfinity : b) : double.IsNaN(a) ? double.PositiveInfinity : -a;
        head.Moving = t < leg;
        if (t > leg + j.Wait)
        {
            head.Moving = true;
            head.Along += (t - leg - j.Wait) * j.Speed * 0.6;
        }
        return true;
    }

    /// <summary>
    /// The place of someone <paramref name="ahead"/> metres in front of the head of a journey, round the
    /// turn if that is where it leads, and <paramref name="left"/> metres to the left of its line.
    /// </summary>
    public Spot Follow(in Journey j, in Head head, double ahead, double left)
    {
        double q = head.Along + ahead, around = Math.PI * j.Turn;
        int way = head.Way;             // the way it faces, or was facing as it came up to a turn
        double along = q, angle = -1;   // along in the head's own direction
        if (q > head.End)
        {
            double past = q - head.End;
            along = head.End;
            if (past < around) angle = past / j.Turn;
            else { along -= past - around; way = -way; }
        }
        else if (q < head.Begin)
        {
            // Still on the turn it made before setting out, or behind that, coming in on the other side.
            double before = head.Begin - q;
            along = head.Begin;
            way = -way;
            if (before < around) angle = Math.PI - before / j.Turn;
            else along += before - around;
        }
        Spot spot = Look(head.Way * along);
        Vec3 forward = spot.Forward * way, right = forward.Cross(spot.At);
        if (angle < 0)
        {
            // Swing out before coming about, and back in after.
            double toEnd = Math.Min(head.End - along, along - head.Begin);
            double lane = j.Lane + (j.Turn - j.Lane) * (1 - Geo.Smooth(0, 5 + 5 * Math.Abs(j.Turn - j.Lane), toEnd));
            spot.At = (spot.At + right * ((lane - left) / Geo.Radius)).Normalized();
            spot.Forward = forward;
            spot.Slope *= way;
            return spot;
        }
        spot.At = (spot.At + (right * Math.Cos(angle) + forward * Math.Sin(angle)) * ((j.Turn - left) / Geo.Radius)).Normalized();
        spot.Forward = (forward * Math.Cos(angle) - right * Math.Sin(angle)).Normalized();
        spot.Slope = 0;
        return spot;
    }
}
