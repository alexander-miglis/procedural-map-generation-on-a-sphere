using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>A way that is marched along, with its bends rounded off so that a rank can wheel through them.</summary>
internal sealed class WarWay
{
    private const double Stride = 2;
    private readonly P2[] _at, _side;           // the side is to the right of somebody going along it
    private readonly double _step;

    public double Length { get; }

    public WarWay(IReadOnlyList<P2> line)
    {
        List<P2> round = Rounded(line);
        double length = 0;
        for (int i = 1; i < round.Count; i++) length += (round[i] - round[i - 1]).Length;
        int n = Math.Max(1, (int)Math.Round(length / Stride));
        _step = length / n;
        _at = new P2[n + 1];
        double s = 0;
        for (int i = 0, k = 1; i <= n; i++)
        {
            double want = i * _step;
            while (k < round.Count - 1 && s + (round[k] - round[k - 1]).Length < want) { s += (round[k] - round[k - 1]).Length; k++; }
            double run = (round[k] - round[k - 1]).Length;
            _at[i] = P2.Lerp(round[k - 1], round[k], run > 1e-9 ? Math.Clamp((want - s) / run, 0, 1) : 0);
        }
        Length = _step * n;
        _side = new P2[n + 1];
        for (int i = 0; i <= n; i++) _side[i] = -(_at[Math.Min(i + 1, n)] - _at[Math.Max(i - 1, 0)]).Unit.Left;
    }

    /// <summary>The point a distance along and to the right, and the way it runs there.</summary>
    public P2 Look(double s, double aside, out P2 ahead)
    {
        double u = Math.Clamp(s / _step, 0, _at.Length - 1);
        int i = Math.Min((int)u, _at.Length - 2);
        P2 side = P2.Lerp(_side[i], _side[i + 1], u - i).Unit;
        ahead = side.Left;
        return P2.Lerp(_at[i], _at[i + 1], u - i) + side * aside;
    }

    public P2 Look(double s, double aside = 0) => Look(s, aside, out _);

    /// <summary>
    /// How far along the nearest point is. A way out and back along one road passes everything twice, so
    /// whoever means the one end of it has to say so.
    /// </summary>
    public double Nearest(P2 p, out double aside, double from = 0, double to = double.PositiveInfinity)
    {
        int best = 0, first = Math.Clamp((int)(from / _step), 0, _at.Length - 1), last = (int)Math.Min(_at.Length - 1, to / _step + 1);
        double off = double.MaxValue;
        for (int i = first; i <= last; i++)
        {
            double d = (_at[i] - p).Length;
            if (d < off) (best, off) = (i, d);
        }
        aside = (p - _at[best]).Dot(_side[best]);
        return best * _step;
    }

    public IEnumerable<P2> Points => _at;

    /// <summary>Corners become bends as wide as there is room for, up to some metres.</summary>
    private static List<P2> Rounded(IReadOnlyList<P2> line)
    {
        var clean = new List<P2> { line[0] };
        foreach (P2 p in line.Skip(1)) if ((p - clean[^1]).Length > 0.05) clean.Add(p);
        if (clean.Count == 1) clean.Add(clean[0] + new P2(0.1, 0));
        var result = new List<P2> { clean[0] };
        for (int i = 1; i < clean.Count - 1; i++)
        {
            P2 a = clean[i - 1], b = clean[i], c = clean[i + 1];
            double turn = Math.Acos(Math.Clamp((b - a).Unit.Dot((c - b).Unit), -1, 1));
            double reach = Math.Min(7, 0.48 * Math.Min((b - a).Length, (c - b).Length));
            if (turn < 0.06 || reach < 0.1) { result.Add(b); continue; }
            P2 p = b + (a - b).Unit * reach, q = b + (c - b).Unit * reach;
            int steps = 2 + (int)(turn * 5);
            for (int k = 0; k <= steps; k++)
            {
                double t = k / (double)steps;
                result.Add(P2.Lerp(P2.Lerp(p, b, t), P2.Lerp(b, q, t), t));
            }
        }
        result.Add(clean[^1]);
        return result;
    }
}

/// <summary>The ways somebody can be moving while they do what they do.</summary>
internal enum Step : byte
{
    /// <summary>On the spot.</summary>
    Still,
    /// <summary>Straight from one point to another.</summary>
    Line,
    /// <summary>Along a <see cref="WarWay"/>.</summary>
    Along,
    /// <summary>To a point and back, over and over: a sentry's beat, a rank at drill.</summary>
    Beat,
    /// <summary>Round and about somebody with a sword.</summary>
    Bout
}

/// <summary>What one soldier does until the next thing. Times are real seconds since the operation's own zero.</summary>
internal struct Leg
{
    public double From, Lasts;
    /// <summary>Where it begins and ends; for <see cref="Step.Along"/> the metres along and aside; for a bout, whose it is.</summary>
    public P2 A, B;
    public double Facing, Turned;
    /// <summary>What <see cref="Figure.Moved"/> starts from.</summary>
    public double Moved;
    /// <summary>Metres a second; for a bout, the moment it began by the clock that both fighters go by.</summary>
    public double Speed, Wait;
    public WarWay? Way;
    public Step Step;
    public Doing Doing;
}

/// <summary>Everything one soldier does in one operation, written down once and then looked up.</summary>
internal sealed class Track
{
    public required long Who;
    public required Role Role;
    public required bool Woman;
    public required int Look, Realm;
    /// <summary>-1 for the enemy in somebody else's battle: they take up room but are not this operation's to show.</summary>
    public required int Side;
    public required Leg[] Legs;
    /// <summary>From when until when there is anybody to see.</summary>
    public required double Enters, Leaves;

    private const double Turning = 0.55;

    /// <summary>Where they are at a moment. They must be there: between entering and leaving.</summary>
    public void At(double t, out P2 at, out double heading, out Doing doing, out double moved)
    {
        int lo = 0, hi = Legs.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (Legs[mid].From <= t) lo = mid; else hi = mid - 1;
        }
        ref readonly Leg g = ref Legs[lo];
        double since = Math.Max(0, t - g.From);
        doing = g.Doing;
        at = g.A;
        heading = g.Facing;
        moved = g.Moved + since;
        switch (g.Step)
        {
            case Step.Line:
            {
                double u = Math.Min(1, since / g.Lasts);
                at = P2.Lerp(g.A, g.B, u);
                moved = g.Moved + u * g.Lasts * g.Speed;
                break;
            }
            case Step.Along:
            {
                double u = Math.Min(1, since / g.Lasts), s = g.A.X + (g.B.X - g.A.X) * u;
                at = g.Way!.Look(s, g.A.Y + (g.B.Y - g.A.Y) * u, out P2 ahead);
                heading = WarMap.Heading(g.B.X >= g.A.X ? ahead : -ahead);
                moved = g.Moved + Math.Abs(s - g.A.X);
                break;
            }
            case Step.Beat:
                OnBeat(g, since, ref at, ref heading, ref doing, ref moved);
                break;
            case Step.Bout:
                at = g.A + Footwork(g, since);
                break;
        }
        if (since < Turning) heading = Between(g.Turned, heading, Geo.Smooth(0, Turning, since));
    }

    private static void OnBeat(in Leg g, double since, ref P2 at, ref double heading, ref Doing doing, ref double moved)
    {
        double far = (g.B - g.A).Length, walk = far / g.Speed, round = 2 * (walk + g.Wait);
        // Only whole rounds, so that they end where they began.
        double there = WarMap.Heading(g.B - g.A), back = there + Math.PI, rounds = Math.Floor(g.Lasts / round) * round;
        if (since >= rounds)
        {
            if (rounds > 0) heading = Between(back, g.Facing, Geo.Smooth(0, Turning, since - rounds));
            return;
        }
        double k = Math.Floor(since / round), u = since - k * round;
        Doing walking = g.Doing == Doing.Guard ? Doing.Walk : Doing.March;
        if (u < g.Wait) heading = Between(k > 0 ? back : g.Facing, g.Facing, Geo.Smooth(0, Turning, u));
        else if (u < g.Wait + walk)
        {
            double w = u - g.Wait;
            (at, doing, moved) = (P2.Lerp(g.A, g.B, w / walk), walking, 2 * k * far + w * g.Speed);
            heading = Between(g.Facing, there, Geo.Smooth(0, Turning, w));
        }
        else if (u < 2 * g.Wait + walk)
        {
            at = g.B;
            heading = Between(there, g.Facing, Geo.Smooth(0, Turning, u - g.Wait - walk));
        }
        else
        {
            double w = u - 2 * g.Wait - walk;
            (at, doing, moved) = (P2.Lerp(g.B, g.A, w / walk), walking, (2 * k + 1) * far + w * g.Speed);
            heading = Between(g.Facing, back, Geo.Smooth(0, Turning, w));
        }
    }

    /// <summary>
    /// Two who fight share a number, and with it a slow drift over the ground; and when one presses, the
    /// other gives way. It all dies down at both ends, so that they are where the next leg starts from.
    /// </summary>
    private static P2 Footwork(in Leg g, double since)
    {
        double left = g.Lasts - since;
        if (left <= 0) return default;
        double damp = Geo.Smooth(0, 1.5, since) * Geo.Smooth(0, 1.5, left), t = g.Speed + since, pair = g.B.X;
        P2 ahead = WarMap.Facing(g.Facing);
        double press = 0.24 * Math.Sin(t * 1.9 + pair * 5) * g.B.Y, step = 0.16 * Math.Sin(t * 1.3 + pair * 3 + g.B.Y);
        var drift = new P2(0.32 * Math.Sin(t * 0.61 + pair * 7), 0.32 * Math.Sin(t * 0.47 + pair * 11));
        return (drift + ahead * press + ahead.Left * step) * damp;
    }

    internal static double Between(double from, double to, double t)
    {
        double turn = to - from;
        turn -= 2 * Math.PI * Math.Round(turn / (2 * Math.PI));
        return from + turn * t;
    }
}

/// <summary>
/// Writes a <see cref="Track"/>, one thing after another. Whoever is late starts late and goes on from where
/// they are; so there is no order of calls that would make somebody jump.
/// </summary>
internal sealed class Tale
{
    private readonly List<Leg> _legs = new();
    private double _gone, _enters = double.NaN;

    public readonly Muster Man;
    public double Now { get; private set; }
    public P2 At { get; private set; }
    public double Facing { get; private set; }
    public double Leaves { get; private set; } = double.PositiveInfinity;
    public bool Here => !double.IsNaN(_enters) && double.IsPositiveInfinity(Leaves);
    /// <summary>What they go on doing where they are until something else comes up.</summary>
    public Doing Idle { get; private set; } = Doing.Stand;
    private double _idleFacing, _idlePhase;

    public Tale(Muster man) => Man = man;

    public void Enter(P2 at, double when, double facing)
    {
        (At, Now, Facing, _enters) = (at, when, facing, when);
        Rest(Doing.Stand, facing);
    }

    /// <summary>Gone from sight at the end of what has been written so far.</summary>
    public void Leave() { if (Here) Leaves = Now; }

    /// <summary>What to do while waiting, from now on.</summary>
    public void Rest(Doing doing, double facing, double phase = 0) => (Idle, _idleFacing, _idlePhase) = (doing, facing, phase);

    /// <summary>Waits where they are until a moment, at whatever <see cref="Rest"/> said.</summary>
    public void Until(double when)
    {
        if (when <= Now + 1e-6) return;
        Add(new Leg { Step = Step.Still, Doing = Idle, A = At, Facing = _idleFacing, Moved = _idlePhase, Lasts = when - Now }, when, At, _idleFacing);
    }

    public void Do(Doing doing, double seconds, double facing, double phase = 0)
    {
        if (seconds <= 0) return;
        Add(new Leg { Step = Step.Still, Doing = doing, A = At, Facing = facing, Moved = phase, Lasts = seconds }, Now + seconds, At, facing);
    }

    public void Go(P2 to, double speed, Doing doing)
    {
        double far = (to - At).Length;
        if (far < 0.02) return;
        double facing = WarMap.Heading(to - At);
        Add(new Leg { Step = Step.Line, Doing = doing, A = At, B = to, Facing = facing, Moved = _gone, Speed = speed, Lasts = far / speed }, Now + far / speed, to, facing);
        _gone += far;
    }

    public void Go(IReadOnlyList<P2> way, double speed, Doing doing)
    {
        foreach (P2 p in way) Go(p, speed, doing);
    }

    /// <summary>Waits as long as may be, then goes, so as to be there at a given moment.</summary>
    public void Arrive(IReadOnlyList<P2> way, double when, double speed, Doing doing)
    {
        double far = 0;
        P2 last = At;
        foreach (P2 p in way) { far += (p - last).Length; last = p; }
        Until(when - far / speed);
        Go(way, speed, doing);
    }

    /// <summary>Along a way, from where they stand on it already.</summary>
    public void Along(WarWay way, double from, double to, double aside, double asideAfter, double speed, Doing doing)
    {
        double far = Math.Abs(to - from);
        if (far < 0.05) return;
        P2 end = way.Look(to, asideAfter, out P2 ahead);
        double facing = WarMap.Heading(to >= from ? ahead : -ahead);
        Add(new Leg
        {
            Step = Step.Along, Doing = doing, Way = way, A = new P2(from, aside), B = new P2(to, asideAfter), Facing = facing, Moved = _gone, Speed = speed, Lasts = far / speed
        }, Now + far / speed, end, facing);
        _gone += far;
    }

    /// <summary>To and fro until about a moment, ending where they are.</summary>
    public void Beat(P2 to, double until, double speed, double wait, Doing doing, double facing)
    {
        if (until <= Now + 1e-6) return;
        Add(new Leg { Step = Step.Beat, Doing = doing, A = At, B = to, Facing = facing, Speed = speed, Wait = wait, Lasts = until - Now }, until, At, facing);
    }

    /// <param name="pair">The number the two share, 0..1.</param>
    /// <param name="first">Which of the two.</param>
    public void Fight(double until, double facing, double pair, bool first, double phase)
    {
        if (until <= Now + 1e-6) return;
        Add(new Leg { Step = Step.Bout, Doing = Doing.Fight, A = At, B = new P2(pair, first ? 1 : -1), Facing = facing, Moved = phase, Speed = Now, Lasts = until - Now }, until, At, facing);
    }

    /// <summary>Goes on with what another has written, whose clock is a different one. They have to stand where that begins.</summary>
    /// <param name="shift">What to add to its times.</param>
    public void Take(Tale part, double shift)
    {
        if (part._legs.Count > 0) Until(part._legs[0].From + shift);
        for (int i = 0; i < part._legs.Count; i++)
        {
            Leg leg = part._legs[i];
            leg.From += shift;
            if (i == 0) leg.Turned = Facing;
            if (leg.Step is Step.Line or Step.Along) leg.Moved += _gone;
            _legs.Add(leg);
        }
        (At, Facing, Now) = (part.At, part.Facing, Math.Max(Now, part.Now + shift));
        _gone += part._gone;
        (Idle, _idleFacing, _idlePhase) = (part.Idle, part._idleFacing, part._idlePhase);
    }

    private void Add(Leg leg, double end, P2 at, double facing)
    {
        leg.From = Now;
        leg.Turned = _legs.Count == 0 ? leg.Facing : Facing;
        _legs.Add(leg);
        (Now, At, Facing) = (end, at, facing);
    }

    public Track? Written(int side) => _legs.Count == 0 ? null : new Track
    {
        Who = Man.Who, Role = Man.Role, Woman = Man.Woman, Look = Man.Look, Realm = Man.Realm, Side = side,
        Legs = _legs.ToArray(), Enters = _enters, Leaves = double.IsPositiveInfinity(Leaves) ? Now : Leaves
    };
}

/// <summary>Somebody on the roll of a company.</summary>
internal readonly record struct Muster(long Who, Role Role, bool Woman, int Look, int Realm);

/// <summary>A thing of the camp's, and when it is there, real seconds since the operation's zero.</summary>
internal readonly record struct Pitched(Placement Thing, double Up, double Down);

/// <summary>What is going on from a moment on, to be put after "sixty men of Havsund".</summary>
internal readonly record struct Phase(double From, string Said);

/// <summary>An operation written out for one pace of the clock.</summary>
internal sealed class Score
{
    public required double Pace { get; init; }
    public required Track[] Tracks { get; init; }
    public required Pitched[] Props { get; init; }
    public required Phase[] Phases { get; init; }
    public required double Begins { get; init; }
    public required double Ends { get; init; }
    /// <summary>Whom a camera had best follow: the first in rank who sees the end of it.</summary>
    public int Leader { get; init; }

    /// <summary>The moments at which something is put up or taken down, and what stands after each.</summary>
    public double[] Changes => _changes ??= Props.SelectMany(p => new[] { p.Up, p.Down }).Distinct().Order().ToArray();
    private double[]? _changes;
    private sealed record Now(int At, Placement[] Things);
    private Now _standing = new(-2, []);

    public IReadOnlyList<Placement> Standing(double t)
    {
        double[] changes = Changes;
        int i = Array.BinarySearch(changes, t);
        if (i < 0) i = ~i - 1;
        var known = _standing;
        if (known.At == i) return known.Things;
        Placement[] things = i < 0 ? [] : Props.Where(p => p.Up <= changes[i] && p.Down > changes[i]).Select(p => p.Thing).ToArray();
        _standing = new Now(i, things);
        return things;
    }
}
