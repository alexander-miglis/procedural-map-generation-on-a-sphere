using System.Collections.Concurrent;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>
/// The people of one place and what they are up to.
///
/// Everybody has a home, a trade, a temper and a week, and all of it follows from who they are and what
/// day it is: ask where somebody is at any hour, past or future, and the answer is the same whether they
/// were being watched or not. What is kept from one frame to the next is only a note of what each is
/// doing at the moment and when that ends, so that a city of ninety thousand costs no more than the
/// handful who are about to do something else.
///
/// In the middle are metres east and north of the square. Hours are local, by the sun, from the first
/// midnight, and a day runs from three in the morning, when nearly everybody is in bed.
/// </summary>
public sealed partial class TownLife
{
    /// <summary>When one day's doings end and the next's begin.</summary>
    private const double Dawn = 3;

    private readonly LocalFrame _frame;
    private readonly WayGraph _ways;
    private readonly IReadOnlyList<Placement> _buildings;
    private readonly long _key;
    private readonly List<Citizen> _people = new();
    private readonly List<Household> _homes = new();
    private readonly double _eastward;

    public Place Place { get; }
    public string Name { get; }
    /// <summary>Whose colours the guards wear, or -1.</summary>
    public int Realm { get; }
    /// <summary>How far from the middle anybody goes, metres.</summary>
    public double Reach { get; private set; }
    public IReadOnlyList<Citizen> People => _people;

    /// <param name="buildings">All that stands there, in the order that <see cref="Smoke"/> counts them.</param>
    /// <param name="ways">Everything that can be walked along, and half the width of each.</param>
    /// <param name="fields">Worked ground in reach.</param>
    /// <param name="name">What the place is called.</param>
    public TownLife(Place place, IReadOnlyList<Placement> buildings, IEnumerable<(IReadOnlyList<Vec3> Points, double Half)> ways,
                    IReadOnlyList<Patch> fields, string name)
    {
        Place = place;
        Name = name;
        Realm = place.Settlement?.Realm ?? -1;
        _buildings = buildings;
        _frame = new LocalFrame(place.Position);
        _ways = new WayGraph(place.Position, ways);
        if (_ways.Count > 0) _ways.Estimate(0, 0);
        _key = 0x1L << 60 | (long)(uint)place.Seed << 24;
        _eastward = place.Position.Longitude * 12 / Math.PI;
        _plan = new Itinerary(this);
        FindSpots(fields);
        Settle();
        Gather();
        foreach (Citizen c in _people) Reach = Math.Max(Reach, Math.Max(Far(c.House), Far(c.Work)) + 60);
        static double Far(Spot s) => Math.Sqrt(s.X * s.X + s.Y * s.Y);
    }

    /// <summary>Everybody's own number starts with the place they are from.</summary>
    /// <summary>How old somebody is, or null if they are from elsewhere.</summary>
    public int? AgeOf(long who) => Knows(who) ? _people[(int)(who & 0xFFFFFF)].Age : null;

    public bool Knows(long who) => (who & ~0xFFFFFFL) == _key && (int)(who & 0xFFFFFF) < _people.Count;

    private double Local(WorldTime now) => now.Hours + _eastward;
    private static int DayAt(double local) => (int)Math.Floor((local - Dawn) / 24);
    private double H(long who, long what, long which = 0) => Geo.Hash(_key ^ who, what, which);

    // ---------------------------------------------------------------- who is where

    /// <summary>What everybody is doing now. Made afresh when the clock jumps, and otherwise kept up.</summary>
    private sealed class Moment
    {
        public required Leg[] Leg;
        /// <summary>When they set out again.</summary>
        public required double[] Until;
        /// <summary>A circle that everything they do until then is within. Most of a city is ruled out by it.</summary>
        public required (float X, float Y, float Radius)[] Within;
        public required WalkRoute?[] Route;
        /// <summary>Those who can be seen, and where in that list each is.</summary>
        public readonly List<int> Out = new();
        public required int[] OutAt;
        public readonly PriorityQueue<int, double> Next = new();
        /// <summary>Those whose next change is a matter of seconds, and what it will be, as far as that is known.</summary>
        public readonly PriorityQueue<int, double> Soon = new();
        public required Outlook?[] Then;
        public double At, Pace;
    }

    /// <summary>What somebody will be at from a certain hour on.</summary>
    private sealed record Outlook(double From, Leg Leg, double Until, (float X, float Y, float Radius) Within, WalkRoute? Route);

    private Moment? _moment;
    private Task<Moment>? _making;
    /// <summary>The hour last asked for, how often the clock has been set until then, and which of those times the moment is of, and the one being made.</summary>
    private double _seen = double.NaN;
    private int _leaps, _momentOf = -1, _makingFor = -1;
    private readonly ConcurrentDictionary<(Spot, Spot), WalkRoute> _routes = new();
    private readonly ConcurrentQueue<(Moment, int, Leg)> _asked = new();
    private int _routing;

    /// <summary>Adds everybody who can be seen within a distance, and what children there have with them.</summary>
    /// <param name="wait">For a still picture: do not leave anything for the next frame.</param>
    /// <param name="ahead">The way the camera looks, or nothing to have those behind it too.</param>
    /// <param name="aside">Cosine of the widest angle from there that still matters.</param>
    public void Collect(Vec3 eye, double meters, WorldTime now, List<Figure> to, bool wait = false, Vec3 ahead = default, double aside = -1, List<Plaything>? toys = null)
    {
        double local = Local(now);
        _playing.Clear();
        // A clock set forward or back, or one that now runs at another rate, changes everybody's plans at once.
        // To catch up with half a day of a city takes a second, so that is never done here.
        if (!(local >= _seen - 1e-6 && local - _seen <= 0.4)) _leaps++;
        _seen = local;
        void Take()
        {
            if (_makingFor == _leaps) (_moment, _momentOf) = (_making!.Result, _makingFor);
            _making = null;
        }
        if (_making != null && (wait || _making.IsCompleted)) Take();
        if (_making == null && (_moment == null || _momentOf != _leaps || Math.Abs(now.Pace - _moment.Pace) > 1e-9))
        {
            (double at, double pace) = (local, now.Pace);
            _makingFor = _leaps;
            _making = Internal.Work.Aside(() => MomentAt(at, pace));
            if (wait) Take();
        }
        Moment? m = _moment;
        if (m == null) return;
        // Until it is known what they are at now, they stay as they were.
        if (_momentOf != _leaps) local = m.At;
        else if (Math.Abs(now.Pace - m.Pace) <= 1e-9)
        {
            if (wait) KeepUp(m, local);
            else LookAhead(m, local, _frame.ToLocal(eye), meters);
        }

        var (ex, ey) = _frame.ToLocal(eye);
        double ax = ahead.Dot(_frame.X), ay = ahead.Dot(_frame.Y), al = Math.Sqrt(ax * ax + ay * ay);
        // Looking more down than ahead, there is no behind.
        bool cone = aside > -1 && al > 0.5;
        if (cone) (ax, ay) = (ax / al, ay / al);
        bool asked = false;
        int start = to.Count;
        for (int pass = 0; pass < 2; pass++)
        {
            asked = false;
            foreach (int i in m.Out)
            {
                var (cx, cy, radius) = m.Within[i];
                double ox = cx - ex, oy = cy - ey, near = meters + radius;
                if (ox * ox + oy * oy > near * near) continue;
                Leg leg = m.Leg[i];
                Citizen c = _people[i];
                double x, y, heading, moved;
                Doing doing;
                if (local >= leg.Arrive && leg.Game is { } game)
                {
                    double at = now.Seconds(local - game.From);
                    (x, y, heading, doing, moved) = Playing(leg, now.Seconds(local - leg.Arrive), now.Seconds(m.Until[i] - local), at);
                    _playing[game] = at;
                    if (Outside(x, y)) continue;
                }
                else if (local >= leg.Arrive)
                {
                    if (leg.To.Indoors) continue;
                    (x, y, heading) = (leg.To.X, leg.To.Y, leg.To.Heading);
                    if (Outside(x, y)) continue;
                    double since = now.Seconds(local - leg.Arrive);
                    if (since < 0.7 && m.Route[i] is { } way)
                    {
                        double from = way.At(way.Length, leg.Lane).Heading;
                        heading = from + Math.IEEERemainder(heading - from, 2 * Math.PI) * Geo.Smooth(0, 0.7, since);
                    }
                    (doing, moved) = (leg.Then, since + 40 * H(i, 7));
                }
                else
                {
                    double dx = leg.To.X - leg.From.X, dy = leg.To.Y - leg.From.Y, l2 = dx * dx + dy * dy;
                    double u = l2 < 1 ? 0 : Math.Clamp(((ex - leg.From.X) * dx + (ey - leg.From.Y) * dy) / l2, 0, 1);
                    double gap = Math.Sqrt(Math.Pow(leg.From.X + dx * u - ex, 2) + Math.Pow(leg.From.Y + dy * u - ey, 2));
                    if (gap > meters + 0.35 * Math.Sqrt(l2)) continue;
                    if (m.Route[i] is not { } route)
                    {
                        if (_routes.TryGetValue((leg.From, leg.To), out route!)) m.Route[i] = route;
                        else
                        {
                            _asked.Enqueue((m, i, leg));
                            asked = true;
                            continue;
                        }
                    }
                    double s = route.Length * Math.Clamp((local - leg.Depart) / Math.Max(1e-9, leg.Arrive - leg.Depart), 0, 1);
                    (x, y, heading) = route.At(s, leg.Lane);
                    if (Outside(x, y)) continue;
                    (doing, moved) = (leg.Going, s);
                }
                to.Add(new Figure(_key | (uint)i, c.Role, c.Woman, (int)(H(i, 8) * 1e6), c.Role is Role.Guard or Role.Sergeant ? Realm : -1,
                                  _frame.ToWorld(x, y), heading, doing, moved) { Age = c.Age });
            }
            if (!asked || !wait || pass == 1) break;
            FindWays();
            to.RemoveRange(start, to.Count - start);
        }
        if (toys != null)
        {
            foreach (var (game, at) in _playing) game.Playthings(_frame, at, toys);
            foreach (School s in _schools)
                if (s.Forms is { } forms && !Outside(s.Ground.X, s.Ground.Y)) forms.Forms(_frame, toys);
        }
        if (asked && !wait && Interlocked.CompareExchange(ref _routing, 1, 0) == 0)
            Internal.Work.Aside(() => { try { FindWays(); } finally { Volatile.Write(ref _routing, 0); } });

        bool Outside(double x, double y)
        {
            double dx = x - ex, dy = y - ey, d2 = dx * dx + dy * dy;
            if (d2 > meters * meters) return true;
            if (!cone || d2 < 30 * 30) return false;
            double front = dx * ax + dy * ay;
            return aside > 0 ? front <= 0 || front * front < aside * aside * d2 : front < 0 && front * front > aside * aside * d2;
        }
    }

    /// <summary>What is being played in sight just now, and for how many seconds it has gone on.</summary>
    private readonly Dictionary<Game, double> _playing = new();

    /// <summary>Somebody in a game: running to join in at first, and at the end back to where they came from.</summary>
    private static (double X, double Y, double Heading, Doing Doing, double Moved) Playing(in Leg leg, double since, double left, double seconds)
    {
        // Across all of it at a run, or a few steps to the side.
        double joining = 1.5 + 0.62 * leg.Game!.Reach;
        var there = leg.Game.At(leg.Seat, seconds);
        double u = Math.Min(since, left) / joining, dx = there.X - leg.To.X, dy = there.Y - leg.To.Y, far = Math.Sqrt(dx * dx + dy * dy);
        if (u >= 1 || far < 0.4) return there;
        double k = Geo.Smooth(0, 1, u);
        bool leaves = left < since;
        return (leg.To.X + dx * k, leg.To.Y + dy * k, Math.Atan2(dx, dy) + (leaves ? Math.PI : 0), there.Doing is Doing.Hoop or Doing.Gallop or Doing.Drive ? there.Doing : far > 1.5 ? Doing.Run : Doing.Walk, far * (leaves ? 1 - k : k));
    }

    private void FindWays()
    {
        if (_routes.Count > 24_000) _routes.Clear();
        var wanted = new List<(Moment M, int Who, Leg Leg)>();
        while (_asked.TryDequeue(out var ask)) wanted.Add(ask);
        Parallel.ForEach(wanted, new ParallelOptions { MaxDegreeOfParallelism = 4 }, w =>
        {
            WalkRoute route = RouteOf(w.Leg.From, w.Leg.To);
            if (w.M.Leg[w.Who] == w.Leg) w.M.Route[w.Who] = route;
        });
    }

    private WalkRoute RouteOf(Spot from, Spot to) => _routes.GetOrAdd((from, to), pair =>
    {
        var (a, b) = pair;
        var line = new List<(double X, double Y, double Half)> { (a.X, a.Y, 0.6) };
        double straight = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        if (straight > 16 && a.Node != b.Node && _ways.Path(a.Node, b.Node) is { } path)
            foreach (int node in path)
            {
                var (x, y) = _ways.Local(node);
                line.Add((x, y, _ways.HalfWidth(node)));
            }
        line.Add((b.X, b.Y, 0.6));
        return new WalkRoute(line);
    });

    private Moment MomentAt(double local, double pace)
    {
        int n = _people.Count;
        var m = new Moment { Leg = new Leg[n], Until = new double[n], Within = new (float, float, float)[n], Route = new WalkRoute?[n], OutAt = new int[n], Then = new Outlook?[n], At = local, Pace = pace };
        Array.Fill(m.OutAt, -1);
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
                     () => new Itinerary(this), (i, _, plan) => { Look(m, i, local, plan); return plan; }, _ => { });
        for (int i = 0; i < n; i++) Note(m, i, local);
        return m;
    }

    /// <summary>What somebody is at, from their plan for the day.</summary>
    private void Look(Moment m, int i, double local, Itinerary plan) => Turn(m, i, OutlookOf(i, local, m.Pace, plan));

    private static void Turn(Moment m, int i, Outlook to) => (m.Leg[i], m.Until[i], m.Within[i], m.Route[i]) = (to.Leg, to.Until, to.Within, to.Route);

    private Outlook OutlookOf(int i, double local, double pace, Itinerary plan)
    {
        int day = DayAt(local);
        PlanDay(_people[i], day, pace, plan);
        var (leg, until) = Stretch(plan, day, local);
        double dx = leg.To.X - leg.From.X, dy = leg.To.Y - leg.From.Y;
        // Streets go round about, and so may they.
        return new Outlook(local, leg, until, ((float)(leg.From.X + dx / 2), (float)(leg.From.Y + dy / 2),
                                               (float)(Math.Sqrt(dx * dx + dy * dy) * 0.85 + 3 + (leg.Game == null ? 0 : 2 * leg.Game.Reach))), null);
    }

    /// <summary>
    /// What somebody is at and until when, as far as it shows: that a baker has gone from sifting to kneading behind
    /// a door is for the card to tell, and nothing to plan the day afresh for.
    /// </summary>
    private static (Leg Leg, double Until) Stretch(Itinerary plan, int day, double local)
    {
        List<Leg> legs = plan.Legs;
        int from = 0;
        while (from + 1 < legs.Count && legs[from + 1].Depart <= local) from++;
        int to = from;
        while (from > 0 && Same(legs[from - 1], legs[from])) from--;
        while (to + 1 < legs.Count && Same(legs[to], legs[to + 1])) to++;
        return (legs[from], to + 1 < legs.Count ? legs[to + 1].Depart : day * 24.0 + Dawn + 24);

        static bool Same(in Leg a, in Leg b) => ReferenceEquals(a.To, b.To) && ReferenceEquals(b.From, b.To) && (a.To.Indoors || a.Then == b.Then && ReferenceEquals(a.Game, b.Game) && a.Seat == b.Seat);
    }

    /// <summary>Puts somebody on or off the list of those about, and down for their next change.</summary>
    private static void Note(Moment m, int i, double local)
    {
        Leg leg = m.Leg[i];
        bool walking = local < leg.Arrive, seen = walking || !leg.To.Indoors;
        if (seen && m.OutAt[i] < 0)
        {
            m.OutAt[i] = m.Out.Count;
            m.Out.Add(i);
        }
        else if (!seen && m.OutAt[i] is >= 0 and var at)
        {
            int last = m.Out[^1];
            m.Out[at] = last;
            m.OutAt[last] = at;
            m.Out.RemoveAt(m.Out.Count - 1);
            m.OutAt[i] = -1;
        }
        m.Next.Enqueue(i, walking && leg.To.Indoors ? Math.Min(leg.Arrive, m.Until[i]) : m.Until[i]);
    }

    private readonly Itinerary _plan;

    private void KeepUp(Moment m, double local)
    {
        while (m.Next.TryPeek(out int i, out double when) && when <= local)
        {
            m.Next.Dequeue();
            if (m.Until[i] <= local) Look(m, i, local, _plan);
            Note(m, i, local);
        }
        m.At = Math.Max(m.At, local);
    }

    private readonly ConcurrentQueue<(Moment M, int Who, double When, bool Near)> _coming = new();
    private int _foreseeing;
    private long _foresaw;

    /// <summary>
    /// Keeps up without ever planning anybody's day here: what they will do next is worked out by others some seconds
    /// before they do it, and the way there with it. When the bells ring that is hundreds of people at once, and it
    /// used to be felt. Whoever nobody has got round to yet goes on as before for a moment.
    /// </summary>
    private void LookAhead(Moment m, double local, (double X, double Y) eye, double meters)
    {
        double soon = 2.5 * m.Pace;
        while (m.Next.TryPeek(out int i, out double when) && when <= local + soon)
        {
            m.Next.Dequeue();
            m.Soon.Enqueue(i, when);
            m.Then[i] = null;
            if (m.Until[i] > when) continue;
            var (x, y, radius) = m.Within[i];
            double dx = x - eye.X, dy = y - eye.Y, near = meters + radius;
            _coming.Enqueue((m, i, when, dx * dx + dy * dy < near * near));
        }
        // A few at a time: there are seconds left.
        if (!_coming.IsEmpty && Environment.TickCount64 - _foresaw > 300 && Interlocked.CompareExchange(ref _foreseeing, 1, 0) == 0)
        {
            _foresaw = Environment.TickCount64;
            Internal.Work.Aside(() => { try { Foresee(); } finally { Volatile.Write(ref _foreseeing, 0); } });
        }

        while (m.Soon.TryPeek(out int i, out double when) && when <= local)
        {
            if (m.Until[i] <= when)
            {
                if (Volatile.Read(ref m.Then[i]) is not { } then) break;
                Turn(m, i, then);
            }
            m.Soon.Dequeue();
            Note(m, i, local);
        }
        m.At = Math.Max(m.At, local);
    }

    private void Foresee()
    {
        var wanted = new List<(Moment M, int Who, double When, bool Near)>();
        while (_coming.TryDequeue(out var ask)) wanted.Add(ask);
        Parallel.ForEach(wanted, new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => new Itinerary(this), (w, _, plan) =>
        {
            // A breath later, so that it is what begins then and not what ends.
            Outlook then = OutlookOf(w.Who, w.When + 1e-7, w.M.Pace, plan);
            if (w.Near && then.Leg.Arrive > w.When) then = then with { Route = RouteOf(then.Leg.From, then.Leg.To) };
            Volatile.Write(ref w.M.Then[w.Who], then);
            return plan;
        }, _ => { });
    }

    /// <summary>How many there are, and how many of them are out of doors just now.</summary>
    public (int All, int Out) Count => (_people.Count, _moment?.Out.Count ?? 0);

    /// <summary>Where one of them is, however far off. For following somebody.</summary>
    public Figure? Find(long who, WorldTime now)
    {
        if (!Knows(who)) return null;
        int i = (int)(who & 0xFFFFFF);
        double local = Local(now);
        int day = DayAt(local);
        var plan = new Itinerary(this);
        PlanDay(_people[i], day, now.Pace, plan);
        var (leg, until) = Stretch(plan, day, local);
        var (x, y, heading) = (leg.To.X, leg.To.Y, leg.To.Heading);
        double moved = now.Seconds(local - leg.Arrive);
        Doing doing = leg.Then;
        if (local < leg.Arrive)
        {
            WalkRoute route = RouteOf(leg.From, leg.To);
            moved = route.Length * Math.Clamp((local - leg.Depart) / Math.Max(1e-9, leg.Arrive - leg.Depart), 0, 1);
            (x, y, heading) = route.At(moved, leg.Lane);
            doing = leg.Going;
        }
        else if (leg.Game is { } game) (x, y, heading, doing, moved) = Playing(leg, moved, now.Seconds(until - local), now.Seconds(local - game.From));
        Citizen c = _people[i];
        return new Figure(who, c.Role, c.Woman, (int)(H(i, 8) * 1e6), c.Role is Role.Guard or Role.Sergeant ? Realm : -1, _frame.ToWorld(x, y), heading, doing, moved) { Age = c.Age };
    }

    private static Leg LegAt(Itinerary plan, double local)
    {
        int at = 0;
        while (at + 1 < plan.Legs.Count && plan.Legs[at + 1].Depart <= local) at++;
        return plan.Legs[at];
    }
}
