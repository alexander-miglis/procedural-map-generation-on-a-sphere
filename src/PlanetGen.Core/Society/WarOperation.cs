using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

public enum Mission : byte
{
    /// <summary>A day's exercise on open ground by the walls.</summary>
    Drill,
    /// <summary>A dozen men out along a road and back.</summary>
    Patrol,
    /// <summary>The same with merchants to see safely on their way.</summary>
    Escort,
    /// <summary>Some days in tents beside a road.</summary>
    Camp,
    /// <summary>An enemy company come to do harm: their march in, their camp, their side of the battle.</summary>
    Raid,
    /// <summary>The garrison marching out to meet it, and its side.</summary>
    Sally,
    /// <summary>One of two patrols of enemies whose ways cross.</summary>
    Skirmish
}

/// <summary>Something that is going to happen, or has begun.</summary>
/// <param name="Hours">When, as <see cref="WorldTime.Hours"/>.</param>
/// <param name="At">Where to stand to see it.</param>
/// <param name="Kind">What it belongs to.</param>
/// <param name="Battle">Whether it is the fighting itself.</param>
/// <param name="Sentence">For a chronicle.</param>
/// <param name="Operation">What it is part of.</param>
public sealed record News(double Hours, Vec3 At, Mission Kind, bool Battle, string Sentence, Operation Operation);

/// <summary>Somebody who carries arms for a living.</summary>
/// <param name="Id">As in <see cref="Figure.Who"/>.</param>
/// <param name="Temper">A sentence about them.</param>
/// <param name="Fate">What became of them, in the past tense, however far ahead that still is.</param>
public sealed record Soldier(long Id, string Name, bool Woman, Role Role, string Rank, string Company, int Age, string Temper, string Town, int Realm, string Fate);

/// <summary>
/// One company on one errand, from the door they come out of to the door they go back in by. It is written
/// out in full for the pace the clock is running at, the first time anybody asks; after that every question
/// is a matter of looking it up.
/// </summary>
public sealed class Operation
{
    private readonly Func<double, Score> _write;
    private readonly WarMap _map;
    private readonly double _zero;
    private readonly object _gate = new();
    private Score? _score, _other;

    [ThreadStatic] private static Seen[]? _seen;

    private struct Seen
    {
        public P2 At;
        public double Heading, Moved;
        public Doing Doing;
        public Track Who;
    }

    public long Id { get; }
    public Mission Kind { get; }
    public string Title { get; }
    /// <summary>What the company is called, with its article.</summary>
    public string Company { get; }
    /// <summary>Whose colours they wear.</summary>
    public int Realm { get; }
    /// <summary>The town they march from.</summary>
    public int Settlement { get; }
    /// <summary>The town they march against or belong to: where all this takes place.</summary>
    public int Near { get; }
    public int Strength { get; }
    /// <summary>The camp, the field or the turning point: what it is all about.</summary>
    public Vec3 At { get; }
    /// <summary>How far from there any of them ever is, metres.</summary>
    public double Reach { get; }
    /// <summary>Ground to be cleared of trees and crops for as long as it is wanted; most need none.</summary>
    public IReadOnlyList<Patch> Clearing { get; }

    /// <summary>The days it lies between, by the sun of the town.</summary>
    internal (double From, double To) Days { get; init; }

    private readonly string _who;
    private readonly Func<Score, IEnumerable<(double At, P2 Where, bool Battle, string Said)>> _events;

    internal Operation(long id, Mission kind, string title, string company, string who, int realm, int settlement, WarMap map, int strength, P2 at, double reach,
                       IReadOnlyList<Patch> clearing, double zero, Func<double, Score> write, Func<Score, IEnumerable<(double, P2, bool, string)>> events)
    {
        (Id, Kind, Title, Company, _who, Realm, Settlement, _map, Strength) = (id, kind, title, company, who, realm, settlement, map, strength);
        (At, Reach, Clearing, _zero, _write, _events) = (map.World(at), reach, clearing, zero, write, events);
        Near = map.Town.Id;
    }

    /// <summary>Two are kept, for a clock that is switched to and fro.</summary>
    private Score For(double pace)
    {
        if (_score is { } score && score.Pace == pace) return score;
        lock (_gate)
        {
            if (_score is { } made && made.Pace == pace) return made;
            if (_other is { } before && before.Pace == pace) (_score, _other) = (before, _score);
            else (_other, _score) = (_score, _write(pace));
            return _score!;
        }
    }

    private double Second(in WorldTime now) => (now.Hours - _zero) / now.Pace;

    /// <summary>
    /// The clock can be set to any rate, and everything is written out anew for each. So rates that lie close
    /// together are taken for one: people go a few in the hundred faster or slower than they would, which
    /// nobody sees, for their feet go by the metres. The usual rate is among those that are kept exactly.
    /// </summary>
    internal static WorldTime Steady(in WorldTime now)
    {
        const double usual = WorldTime.UsualRate / 3600;
        return now with { Pace = usual * Math.Pow(2, Math.Round(4 * Math.Log2(now.Pace / usual)) / 4) };
    }

    /// <summary>When the first of them is seen, and the last, as <see cref="WorldTime.Hours"/>.</summary>
    public (double From, double To) Span(WorldTime now)
    {
        now = Steady(now);
        Score s = For(now.Pace);
        return (_zero + s.Begins * now.Pace, _zero + s.Ends * now.Pace);
    }

    public bool Active(WorldTime now)
    {
        now = Steady(now);
        double t = Second(now);
        Score s = For(now.Pace);
        return t >= s.Begins && t < s.Ends;
    }

    /// <summary>Adds everybody who can be seen at a moment.</summary>
    public void Perform(WorldTime now, List<Figure> to)
    {
        now = Steady(now);
        Score score = For(now.Pace);
        double t = Second(now);
        if (t < score.Begins || t >= score.Ends) return;
        Track[] tracks = score.Tracks;
        Seen[] seen = _seen is { } known && known.Length >= tracks.Length ? known : _seen = new Seen[Math.Max(160, tracks.Length)];
        int n = 0;
        foreach (Track track in tracks)
        {
            if (t < track.Enters || t >= track.Leaves) continue;
            ref Seen s = ref seen[n++];
            s.Who = track;
            track.At(t, out s.At, out s.Heading, out s.Doing, out s.Moved);
        }
        MakeRoom(seen.AsSpan(0, n));
        for (int i = 0; i < n; i++)
        {
            ref readonly Seen s = ref seen[i];
            if (s.Who.Side < 0) continue;
            to.Add(new Figure(s.Who.Who, s.Who.Role, s.Who.Woman, s.Who.Look, s.Who.Realm, _map.World(s.At), s.Heading, s.Doing, s.Moved));
        }
    }

    /// <summary>
    /// People step aside for one another. How far depends on nothing but how near they would come, so it
    /// grows and fades as they pass; two who meet head on each keep to the side they are on already, or else
    /// they would change sides in the moment of passing. Whoever sits, lies or fights moves for nobody. In a
    /// crowd one step makes the next, hence the rounds.
    /// </summary>
    private static void MakeRoom(Span<Seen> seen)
    {
        const double Room = 0.8, Aside = 0.3;
        for (int round = 0; round < 3; round++)
        {
            bool any = false;
            for (int i = 0; i < seen.Length; i++)
                for (int j = i + 1; j < seen.Length; j++)
                {
                    double dx = seen[j].At.X - seen[i].At.X, dy = seen[j].At.Y - seen[i].At.Y;
                    if (dx > Room || dx < -Room || dy > Room || dy < -Room) continue;
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= Room * Room) continue;
                    bool a = Yields(seen[i].Doing), b = Yields(seen[j].Doing);
                    if (!a && !b) continue;
                    double push = Room - Math.Sqrt(d2);
                    if (push < 0.01) continue;
                    any = true;
                    double heading = Moves(seen[i].Doing) || !Moves(seen[j].Doing) ? seen[i].Heading : seen[j].Heading;
                    double rx = Math.Cos(heading), ry = -Math.Sin(heading), side = dx * rx + dy * ry >= 0 ? Aside : -Aside;
                    dx += rx * side;
                    dy += ry * side;
                    if (a && b) push /= 2;
                    P2 by = new P2(dx, dy) * (push / Math.Sqrt(dx * dx + dy * dy));
                    if (a) seen[i].At -= by;
                    if (b) seen[j].At += by;
                }
            if (!any) return;
        }
    }

    private static bool Moves(Doing doing) => doing is Doing.Walk or Doing.Run or Doing.March or Doing.Carry;
    private static bool Yields(Doing doing) => doing is Doing.Stand or Doing.Walk or Doing.Run or Doing.March or Doing.Carry or Doing.Guard or Doing.Cheer or Doing.Talk;

    /// <summary>What stands on the ground at a moment. The same list until something is put up or taken down.</summary>
    public IReadOnlyList<Placement> Props(WorldTime now)
    {
        now = Steady(now);
        return For(now.Pace).Standing(Second(now));
    }

    /// <summary>Where the captain is, or was last seen: what a camera had best follow.</summary>
    public Vec3 Whereabouts(WorldTime now)
    {
        now = Steady(now);
        Score score = For(now.Pace);
        Track lead = score.Tracks[score.Leader];
        lead.At(Math.Clamp(Second(now), lead.Enters, lead.Leaves - 1e-3), out P2 at, out _, out _, out _);
        return _map.World(at);
    }

    /// <summary>One line on what they are about.</summary>
    public string Report(WorldTime now)
    {
        now = Steady(now);
        Score score = For(now.Pace);
        double t = Second(now);
        string said = score.Phases.Length == 0 ? "are out" : score.Phases[0].Said;
        foreach (Phase p in score.Phases) if (p.From <= t) said = p.Said;
        return $"{_who} {said}.";
    }

    internal IEnumerable<News> Events(WorldTime now)
    {
        double pace = Steady(now).Pace;
        foreach (var (at, where, battle, said) in _events(For(pace)))
            yield return new News(_zero + at * pace, _map.World(where), Kind, battle, said, this);
    }
}
