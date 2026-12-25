using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>
/// Tells a body of men what to do, one thing after another, and has it written down for each of them.
/// Hours are of the local day the operation is counted from; everything else is real seconds.
/// </summary>
internal sealed class WarDirector
{
    public const double Pace = 1.6, Stroll = 1.25, Rank = 1.6, File = 0.47;

    public readonly Tale[] Men;
    public readonly long Seed;
    private readonly double _hoursInSecond;
    private readonly Spot[] _spot;
    private readonly List<Pitched> _props = new();
    private readonly List<Phase> _phases = new();
    private readonly double[] _strikes;

    /// <param name="men">Who, in the order they march.</param>
    /// <param name="pace">Hours of the clock in a second.</param>
    /// <param name="seed">For whatever is left to chance.</param>
    public WarDirector(IReadOnlyList<Muster> men, double pace, long seed)
    {
        Men = men.Select(m => new Tale(m)).ToArray();
        _spot = new Spot[Men.Length];
        _strikes = new double[Men.Length];
        _hoursInSecond = pace;
        Seed = seed;
    }

    public double At(double hour) => hour / _hoursInSecond;
    public double HourOf(double seconds) => seconds * _hoursInSecond;
    public double Luck(long a, long b = 0) => Geo.Hash(Seed, a, b);
    public void Say(double from, string said) => _phases.Add(new Phase(from, said));
    public void Prop(Placement thing, double up, double down) => _props.Add(new Pitched(thing, up, down));

    /// <summary>How long a column of them is, from the first rank to the last.</summary>
    public double Column => (Men.Length - 1) / 2 * Rank;

    private static double Abreast(int man) => man % 2 == 0 ? -File : File;
    private static double Behind(int man) => man / 2 * Rank;

    // ---------------------------------------------------------------- on the road

    /// <summary>Metres at either end of a way within which their own door is.</summary>
    private const double Quarters = 230;

    /// <summary>They come out of a door one after another and fall in along a way, the first rank first.</summary>
    /// <param name="head">Metres along the way of the first rank.</param>
    /// <param name="departs">When all have to be standing.</param>
    public void FallInAt(WarWay way, P2 door, double head, double departs)
    {
        double at = way.Nearest(door, out double aside, 0, Quarters), lane = Math.Abs(aside) < 1.9 ? aside : Math.Sign(aside) * 1.9;
        double longest = 0;
        for (int i = 0; i < Men.Length; i++) longest = Math.Max(longest, Math.Abs(head - Behind(i) - at));
        double all = departs - 10 - (longest + Math.Abs(aside) + 3) / Stroll;
        P2 step = way.Look(at, lane);
        for (int i = 0; i < Men.Length; i++)
        {
            double place = head - Behind(i);
            Men[i].Enter(door, all - (Men.Length - 1 - i) * 1.35, WarMap.Heading(step - door));
            Men[i].Go(step, Stroll, Doing.Walk);
            Men[i].Along(way, at, place, lane, lane, Stroll, Doing.Walk);
            Men[i].Go(way.Look(place, Abreast(i), out P2 ahead), Stroll, Doing.Walk);
            Men[i].Rest(Doing.Stand, WarMap.Heading(ahead));
        }
    }

    /// <summary>One after another, back through the door.</summary>
    public void FallOutTo(WarWay way, P2 door, double from)
    {
        double last = way.Length - Quarters, at = way.Nearest(door, out double aside, last), lane = Math.Abs(aside) < 1.9 ? aside : Math.Sign(aside) * 1.9;
        P2 step = way.Look(at, lane);
        var order = Enumerable.Range(0, Men.Length).Where(i => Men[i].Here)
            .Select(i => (Man: i, Place: way.Nearest(Men[i].At, out _, last))).OrderBy(m => Math.Abs(m.Place - at)).ToArray();
        double next = from;
        foreach (var (i, place) in order)
        {
            double walk = (2.4 + Math.Abs(place - at) + (door - step).Length) / Stroll;
            next = Math.Max(next + 1.35, Math.Max(from, Men[i].Now) + walk);
            Men[i].Until(next - walk);
            Men[i].Go(way.Look(place, lane), Stroll, Doing.Walk);
            Men[i].Along(way, place, at, lane, lane, Stroll, Doing.Walk);
            Men[i].Go(door, Stroll, Doing.Walk);
            Men[i].Leave();
        }
    }

    /// <summary>They stand at the far end of a way that nobody here can see the end of, and appear as they come along it.</summary>
    public void ComeInto(WarWay way, double departs)
    {
        for (int i = 0; i < Men.Length; i++)
        {
            Men[i].Enter(way.Look(0, Abreast(i), out P2 ahead), departs + Behind(i) / Pace, WarMap.Heading(ahead));
            Men[i].Rest(Doing.Stand, WarMap.Heading(ahead));
        }
    }

    /// <summary>In a column of twos along a way, all in step, until the first rank is some metres along it.</summary>
    /// <param name="head">Where the first rank is now, or negative for a column that still has to come into sight.</param>
    public void March(WarWay way, double head, double to, double departs, double pace = Pace)
    {
        for (int i = 0; i < Men.Length; i++)
        {
            if (!Men[i].Here) continue;
            double place = head - Behind(i), end = to - Behind(i);
            if (head < 0) place = 0;
            Men[i].Until(departs);
            Men[i].Along(way, place, end, Abreast(i), Abreast(i), pace, Doing.March);
            way.Look(end, 0, out P2 ahead);
            Men[i].Rest(Doing.Stand, WarMap.Heading(ahead));
        }
    }

    /// <summary>Marches off along a way and out of sight at the end of it, a rank at a time.</summary>
    public void MarchOff(WarWay way, double head, double departs, double pace = Pace)
    {
        for (int i = 0; i < Men.Length; i++)
        {
            if (!Men[i].Here) continue;
            Men[i].Until(departs);
            Men[i].Along(way, head - Behind(i), way.Length, Abreast(i), Abreast(i), pace, Doing.March);
            Men[i].Leave();
        }
    }

    /// <summary>From wherever they are to their places in a column, by the shortest way.</summary>
    /// <param name="through">The way there for one of them, or straight.</param>
    public double FallIn(WarWay way, double head, double from, double speed = Stroll, Func<int, Spot, IReadOnlyList<P2>>? through = null)
    {
        double done = from;
        _place = new Dictionary<int, int>();
        for (int i = 0, k = 0; i < Men.Length; i++)
        {
            if (!Men[i].Here) continue;
            // Gaps are closed up: who is no longer there has nobody marching beside a hole.
            P2 place = way.Look(head - Behind(k), Abreast(k), out P2 ahead);
            _place[i] = k++;
            var to = new Spot(place, WarMap.Heading(ahead));
            Men[i].Until(from + 3 * Luck(i, 71));
            if (through != null) Men[i].Go(through(i, to), speed, Doing.Walk); else Men[i].Go(place, speed, Doing.Walk);
            Men[i].Rest(Doing.Stand, to.Facing);
            done = Math.Max(done, Men[i].Now);
        }
        return done;
    }

    /// <summary>
    /// As <see cref="FallIn"/>, for a column that stands along a way with its last rank at the near end:
    /// they go to where it begins and file up it, whoever is nearest first and to the front.
    /// </summary>
    public double FallInBy(WarWay way, double head, double from, double speed)
    {
        P2 door = way.Look(0.5);
        var order = Enumerable.Range(0, Men.Length).Where(i => Men[i].Here).OrderBy(i => i < 2 ? i - 9000 : (Men[i].At - door).Length).ToArray();
        double done = from, next = from;
        _place = new Dictionary<int, int>();
        for (int k = 0; k < order.Length; k++)
        {
            int i = order[k];
            P2 gate = way.Look(0.5, Abreast(k));
            double walk = (gate - Men[i].At).Length / speed;
            if (k % 2 == 0) next = Math.Max(next + 1.15, Math.Max(from, Men[i].Now) + walk);
            Men[i].Until(next - walk);
            Men[i].Go(gate, speed, Doing.Walk);
            Men[i].Along(way, 0.5, head - Behind(k), Abreast(k), Abreast(k), speed, Doing.Walk);
            way.Look(head - Behind(k), 0, out P2 ahead);
            Men[i].Rest(Doing.Stand, WarMap.Heading(ahead));
            _place[i] = k;
            done = Math.Max(done, Men[i].Now);
        }
        return done;
    }

    /// <summary>Marches to the end of a way without halting, and from there everybody straight to their place in the line.</summary>
    public void Deploy(WarWay way, double head, double departs, WarClash clash, int side)
    {
        double facing = WarMap.Heading(clash.Field.Way(0, side == 0 ? 1 : -1));
        for (int i = 0; i < Men.Length; i++)
        {
            int k = _place.GetValueOrDefault(i, i);
            Men[i].Until(departs);
            Men[i].Along(way, head - Behind(k), way.Length, Abreast(k), Abreast(k), Pace, Doing.March);
            Men[i].Go(clash.Place(side, i), Pace, Doing.March);
            Men[i].Rest(Doing.Stand, facing);
        }
    }

    /// <summary>The fight itself, which begins at a moment.</summary>
    public void Fight(WarClash clash, int side, double at)
    {
        for (int i = 0; i < Men.Length; i++) Men[i].Take(clash.Part(side, i), at);
    }

    /// <summary>
    /// Whoever can still run does, along a way, first at the top of their speed and then as long as they
    /// have breath; and goes through a door at the end of it, or out of sight.
    /// </summary>
    public void Flee(WarClash clash, int side, WarWay way, P2? door)
    {
        double at = door is { } d ? way.Nearest(d, out _, way.Length - Quarters) : way.Length;
        for (int i = 0; i < Men.Length; i++)
        {
            Tale man = Men[i];
            if (!man.Here || clash.FateOf(side, i) != Fate.Unhurt) continue;
            double aside = 1.1 * (Luck(i, 51) - 0.5) + (i % 2 - 0.5) * 0.9, run = 90 + 120 * Luck(i, 52), enter = 3 + 4 * Luck(i, 53);
            man.Go(way.Look(enter, aside), 3, Doing.Run);
            man.Along(way, enter, Math.Min(run, at - 2), aside, aside, 2.9, Doing.Run);
            if (run < at - 2) man.Along(way, run, at, aside, aside, 1.35 + 0.35 * Luck(i, 54), Doing.Walk);
            if (door is { } through) man.Go(through, Stroll, Doing.Walk);
            man.Leave();
        }
    }

    /// <summary>
    /// The wounded who were left lying when their side ran. They are got to their feet and follow whoever has
    /// won, at the tail of the column: a prisoner is worth money.
    /// </summary>
    /// <param name="column">How many march ahead of them.</param>
    public void Follow(WarClash clash, WarWay way, P2 door, double head, int column, double rises, double departs, double pace)
    {
        way.Look(0, 0, out P2 ahead);
        int j = 0;
        foreach (int i in clash.LeftBehind)
        {
            Tale man = Men[i];
            man.Until(rises + 9 * j);
            man.Do(Doing.Kneel, 5, man.Facing);
            double back = 2.4 + Rank * (j / 2), aside = j % 2 == 0 ? -File : File;
            P2 wait = way.Look(0, aside) - ahead * back;
            man.Go(wait, 0.8, Doing.Walk);
            man.Rest(Doing.Stand, WarMap.Heading(ahead));
            man.Until(departs + 1.5);
            man.Go(way.Look(0, aside), pace, Doing.Walk);
            double end = way.Length - head - 2.5 - Rank * (j / 2), at = way.Nearest(door, out _, way.Length - Quarters);
            man.Along(way, 0, end, aside, aside, pace, Doing.Walk);
            man.Until(departs + way.Length / pace + 20 + 1.35 * (column + 2 * j));
            man.Along(way, end, at, aside, aside, Stroll, Doing.Walk);
            man.Go(door, Stroll, Doing.Walk);
            man.Leave();
            j++;
        }
    }

    /// <summary>Or they get up when all is quiet and make their own way home, badly.</summary>
    public void Limp(WarClash clash, WarWay way, P2 door, double rises)
    {
        double at = way.Nearest(door, out _, way.Length - Quarters);
        int j = 0;
        foreach (int i in clash.LeftBehind)
        {
            Tale man = Men[i];
            double aside = 1.2 * (Luck(i, 55) - 0.5);
            man.Until(rises + 12 * j++ + 20 * Luck(i, 56));
            man.Do(Doing.Kneel, 6, man.Facing);
            man.Go(way.Look(4, aside), 0.8, Doing.Walk);
            man.Along(way, 4, at, aside, aside, 0.95, Doing.Walk);
            man.Go(door, 0.95, Doing.Walk);
            man.Leave();
        }
    }

    /// <summary>The dead lie where they fell until somebody comes for them after dark.</summary>
    public void Bury(WarClash clash, int side, double at)
    {
        for (int i = 0; i < Men.Length; i++)
        {
            if (clash.FateOf(side, i) != Fate.Dead) continue;
            Men[i].Until(at + 90 * Luck(i, 57));
            Men[i].Leave();
        }
    }

    private Dictionary<int, int> _place = new();

    /// <summary>As <see cref="March"/>, for a column closed up by <see cref="FallIn"/>.</summary>
    public void MarchClosed(WarWay way, double head, double to, double departs, bool off = false, double pace = Pace)
    {
        foreach (var (i, k) in _place)
        {
            if (!Men[i].Here) continue;
            double place = head - Behind(k), end = off ? way.Length : to - Behind(k);
            Men[i].Until(departs);
            Men[i].Along(way, place, end, Abreast(k), Abreast(k), pace, Doing.March);
            way.Look(end, 0, out P2 ahead);
            Men[i].Rest(Doing.Stand, WarMap.Heading(ahead));
            if (off) Men[i].Leave();
        }
    }

    // ---------------------------------------------------------------- in camp

    private WarCamp _camp = null!;
    private double[] _tentUp = [];
    /// <summary>The way to water, and to the nearest wood, from the entry of the camp; and the road the scouts take.</summary>
    public WarWay? ToWater, ToWood, ToScout;

    private int[] _rank = [];       // everybody but captain, standard and drummer, by number

    private int MessOf(int man) => (man - 3) / 4;

    private Spot BedOf(int man) => man < 3 ? _camp.CaptainsBed(man) : _camp.Bed(MessOf(man), (man - 3) % 4);

    private Spot SeatOf(int man)
    {
        if (man < 3) return _camp.SeatAt(0, man * 2);
        int tent = MessOf(man), side = tent % 2, column = tent / 4, fire = 1 + 2 * (column / 2) + side;
        int seat = tent / 2 % 2 * 4 + column % 2 * 8 + (man - 3) % 4;
        // The fourth mess at a fire finds only two seats left, and the others go over to the captain's.
        return seat < WarCamp.SeatsRound ? _camp.SeatAt(fire, seat) : _camp.SeatAt(0, 6 + seat - WarCamp.SeatsRound + 2 * side + (column >= 2 ? 4 : 0));
    }

    /// <summary>The column has halted on the parade ground. They put up the camp, everybody something.</summary>
    /// <returns>When it stands.</returns>
    public double Pitch(WarCamp camp, Func<P2, double> level, double at, double struck, Culture culture)
    {
        _camp = camp;
        _rank = Enumerable.Range(3, Math.Max(0, Men.Length - 3)).OrderBy(i => Luck(i, 72)).ToArray();
        double front = camp.Heading(0, 1);
        int seed = (int)(Luck(1, 73) * 1e6);
        void Stand(Structure what, P2 where, double heading, double up, double down)
            => Prop(new Placement(what, _world!(where), heading, level(where), 0, seed + _props.Count, culture), up, down);

        _tentUp = new double[camp.Tents.Count];
        double last = at;
        for (int t = 0; t < camp.Tents.Count; t++)
        {
            _tentUp[t] = at + 62 + 34 * Luck(t, 74) + 1.5 * t;
            Stand(Structure.Tent, camp.Tents[t].Box.Middle, WarMap.Heading(camp.Tents[t].Box.Front), _tentUp[t], struck + 26 + 55 * Luck(t, 75));
            last = Math.Max(last, _tentUp[t]);
        }
        double command = at + 84;
        Stand(Structure.CommandTent, camp.Captains.Box.Middle, front, command, struck + 70);
        for (int k = 0; k < camp.Fires.Count; k++) Stand(Structure.CampFire, camp.Fires[k], 0, at + 128 + 9 * k, struck + 4 + 3 * k);
        for (int k = 0; k < camp.Stakes.Count; k++) Stand(Structure.Stakes, camp.Stakes[k].At, camp.Stakes[k].Heading, last + 26 + 5.5 * (k / 2) + 2 * (k % 2), struck + 40 + 3 * k);
        foreach (var b in camp.Baggage)
        {
            // The carts are there with the column; the standard goes up first and comes down last.
            double up = b.What switch { Structure.SupplyWagon => at - 1, Structure.HorseLine => at + 24, Structure.WarBanner => at + 30, _ => last + 20 };
            Stand(b.What, b.At, b.Heading, up, b.What switch { Structure.SupplyWagon => struck + 150, Structure.WarBanner => struck + 135, Structure.HorseLine => struck + 120, _ => struck + 30 });
        }

        var parade = new Spot[Men.Length];
        for (int i = 0; i < Men.Length; i++) parade[i] = _spot[i] = new Spot(Men[i].At, Men[i].Facing);
        int posts = Posts;
        for (int i = 0; i < Men.Length; i++)
        {
            Tale man = Men[i];
            man.Until(at + 2 + 5 * Luck(i, 76));
            if (_rank.AsSpan(0, Math.Min(posts, _rank.Length)).Contains(i)) continue;      // straight to their posts, below
            if (i == 0)
            {
                Walk(i, new Spot(camp.To(2.2, 5.6), camp.Heading(0, -1)));
                man.Rest(Doing.Talk, camp.Heading(0, -1));
                man.Until(last);
                continue;
            }
            // At the corner of a tent, knocking in a peg.
            Box2 box = i < 3 ? camp.Captains.Box : camp.Tents[MessOf(i)].Box;
            int corner = i < 3 ? i : (i - 3) % 4;
            double up = i < 3 ? command : _tentUp[MessOf(i)];
            P2 at_ = Peg(box, corner);
            Walk(i, new Spot(at_, WarMap.Heading(box.Middle - at_)));
            man.Do(Doing.Carry, 5 + 4 * Luck(i, 77), WarMap.Heading(box.Middle - at_));
            man.Rest(Luck(i, 78) < 0.7 ? Doing.Hammer : Doing.Kneel, WarMap.Heading(box.Middle - at_), 3 * Luck(i, 79));
            man.Until(up + 9 + 6 * Luck(i, 80));
        }
        // Then the stakes, by those who had the front row, and the fires, by a cook for each.
        double done = last;
        for (int k = 0; k < camp.Fires.Count; k++)
        {
            int cook = k == 0 ? 2 : Enumerable.Range(3, Math.Max(0, Men.Length - 3)).FirstOrDefault(i => MessOf(i) % 2 == (k + 1) % 2 && MessOf(i) / 8 == (k - 1) / 2 && OffPost(i, posts), -1);
            if (cook < 0 || cook >= Men.Length) continue;
            Spot seat = SeatOf(cook);
            Walk(cook, seat);
            Men[cook].Rest(Doing.Kneel, seat.Facing);
            Men[cook].Until(at + 145 + 9 * k);
            _busy.Add(cook);
        }
        for (int k = 0, i = 3; k < camp.Stakes.Count; k++)
        {
            while (i < Men.Length && (_busy.Contains(i) || !OffPost(i, posts))) i++;
            if (i >= Men.Length) break;
            var s = camp.Stakes[k];
            P2 behind = s.At - WarMap.Facing(s.Heading) * 1.75;
            Walk(i, new Spot(behind, s.Heading));
            Men[i].Rest(Doing.Hammer, s.Heading, 2 * Luck(i, 81));
            Men[i].Until(last + 40 + 5.5 * (k / 2) + 5 * Luck(i, 82));
            done = Math.Max(done, Men[i].Now);
            _busy.Add(i++);
        }
        _busy.Clear();
        return Math.Max(done, last + 30);
    }

    /// <summary>Where to kneel to a corner of a tent: before it or behind it, for the next tent in the row leaves no room beside it.</summary>
    private static P2 Peg(in Box2 box, int corner)
        => box.At((corner is 0 or 3 ? -1 : 1) * (box.HalfWidth + 0.2), (corner < 2 ? -1 : 1) * (box.HalfDepth + 0.75));

    private readonly HashSet<int> _busy = new();
    private Func<P2, Maths.Vec3>? _world;
    public void On(WarMap map) => _world = map.World;

    /// <summary>Sentries at a time.</summary>
    private int Posts => Men.Length >= 40 ? 6 : Men.Length >= 24 ? 4 : 3;
    private bool OffPost(int man, int posts) => !_rank.AsSpan(0, Math.Min(posts, _rank.Length)).Contains(man);

    private void Walk(int man, in Spot to, double speed = Stroll, Doing doing = Doing.Walk)
    {
        Men[man].Go(_camp.Walk(_spot[man], to), speed, doing);
        Men[man].Rest(Doing.Stand, to.Facing);
        _spot[man] = to;
    }

    /// <summary>Something to do from a moment on.</summary>
    private enum Task : byte { Rest, Watch, Drill, Spar, Water, Wood, Scout }

    /// <param name="At">When they are to be there.</param>
    /// <param name="Ends">Before when they may not leave.</param>
    /// <param name="Pair">For two who fight, the number they share; for a drill, the moment it begins.</param>
    private readonly record struct Duty(double At, Spot Spot, Doing Doing, Task Task = Task.Rest, P2 Beat = default, double Pair = 0, bool First = false, double Ends = 0);

    // The watches of a day, by the hours they begin at.
    private static readonly double[] Watches = { 0.3, 3.2, 6, 9, 12, 15, 18, 21.3 };

    /// <summary>
    /// The round of days in camp, from one moment to another: the watch in turns, sleep, porridge, drill,
    /// chores, a free hour, supper and stories.
    /// </summary>
    public void Live(double from, double to)
    {
        int n = Men.Length, posts = Posts;
        var duties = new List<Duty>[n];
        for (int i = 0; i < n; i++) duties[i] = new List<Duty>();
        int firstDay = (int)Math.Floor(HourOf(from) / 24), lastDay = (int)Math.Floor(HourOf(to) / 24);

        // Who stands watch when. The list is gone through over and over, so that everybody's turn comes round.
        var watch = new List<(double From, double To, int Post)>[n];
        for (int i = 0; i < n; i++) watch[i] = new();
        if (_rank.Length > 0)
            for (int day = firstDay; day <= lastDay; day++)
                for (int w = 0; w < Watches.Length; w++)
                {
                    double begins = At(day * 24 + Watches[w]), ends = At(w + 1 < Watches.Length ? day * 24 + Watches[w + 1] : day * 24 + 24 + Watches[0]);
                    if (ends < from + 20 || begins > to - 60) continue;
                    // Whoever is on watch when the camp goes up went to the post straight from the road.
                    long number = day * 8L + w;
                    double began = At(firstDay * 24);
                    int running = 0;
                    for (int d = firstDay; d <= day; d++)
                        for (int v = 0; v < Watches.Length; v++)
                        {
                            double b = At(d * 24 + Watches[v]), e = At(v + 1 < Watches.Length ? d * 24 + Watches[v + 1] : d * 24 + 24 + Watches[0]);
                            if (e < from + 20 || d == day && v >= w) continue;
                            running++;
                        }
                    for (int p = 0; p < posts; p++)
                    {
                        int man = _rank[(running * posts + p) % _rank.Length];
                        if (watch[man].Count > 0 && watch[man][^1].To > begins - 1) continue;
                        watch[man].Add((Math.Max(begins, from), Math.Min(ends, to), p));
                        var (spot, beat) = _camp.Post(p, number % 2 == 0);
                        duties[man].Add(new Duty(begins, spot, Doing.Guard, Task.Watch, beat, Ends: Math.Min(ends, to) + 4));
                    }
                }

        bool Free(int man, double a, double b)
        {
            foreach (var w in watch[man]) if (w.From < b && w.To > a) return false;
            return true;
        }
        // A block of the day for one man, less whatever the watch takes out of it.
        void Give(int man, double a, double b, Duty duty)
        {
            a = Math.Max(a, from);
            b = Math.Min(b, to);
            foreach (var w in watch[man])
            {
                if (w.From >= b || w.To <= a) continue;
                if (w.From - a > 25) duties[man].Add(duty with { At = a });
                a = w.To + 6 + 4 * Luck(man, 83);
            }
            if (b - a > 25) duties[man].Add(duty with { At = a });
        }
        double Jitter(int man, int what, double seconds) => seconds * Luck(man * 64L + what, 84);

        for (int day = firstDay - 1; day <= lastDay; day++)
        {
            double H(double hour) => At(day * 24 + hour);
            long today = day * 131L;
            for (int i = 0; i < n; i++)
            {
                // Up, out in front of the tent, stretching.
                Spot bed = BedOf(i), seat = SeatOf(i);
                var door = new Spot(bed.Via, bed.Via, bed.Facing);
                Give(i, H(6) + Jitter(i, day * 9, 40), H(6.9), new Duty(0, door, Luck(i, today) < 0.3 ? Doing.Kneel : Doing.Stand));
                Give(i, H(7) + Jitter(i, day * 9 + 1, 25), H(8.4), new Duty(0, seat, Doing.SitGround));
                Give(i, H(12) + Jitter(i, day * 9 + 2, 30), H(13.2), new Duty(0, seat, Doing.SitGround));
                Give(i, H(18) + Jitter(i, day * 9 + 3, 45), H(21.4), new Duty(0, seat, Doing.SitGround));
                Give(i, H(i < 3 ? 22.2 : 21.4) + Jitter(i, day * 9 + 4, i < 3 ? 60 : 110), H(30), new Duty(0, bed, Doing.Lie));
            }
            Drill(H(8.5), H(11.7), day);
            Chores(H(13.4), H(15.6), day, 1);
            Chores(H(15.8), H(17.7), day, 2);
        }

        for (int i = 0; i < n; i++) Play(i, duties[i].Where(d => d.At > from - 1e-6 || d.Task == Task.Watch).OrderBy(d => d.At).ToList(), to);

        void Drill(double a, double b, int day)
        {
            if (b < from || a > to) return;
            double half = (a + b) / 2;
            var fit = Enumerable.Range(3, Math.Max(0, n - 3)).Where(i => Free(i, a, b)).ToList();
            // A handful ride out ahead of everybody else, on foot.
            var scouts = ToScout != null && fit.Count > 13 ? fit.OrderBy(i => Luck(i, day * 17 + 5)).Take(4).Order().ToList() : new List<int>();
            for (int k = 0; k < scouts.Count; k++)
                Give(scouts[k], a + k * 2.6, H2(a, 6.5), new Duty(0, new Spot(_camp.Entry, 0), Doing.Stand, Task.Scout));
            fit.RemoveAll(scouts.Contains);
            var foot = fit.Where(i => Men[i].Man.Role != Role.Archer).ToList();
            var bows = fit.Where(i => Men[i].Man.Role == Role.Archer).ToList();
            double away = _camp.Heading(0, -1), files = (foot.Count + 2) / 3;
            for (int k = 0; k < foot.Count; k++)
            {
                double right = (k / 3 - (files - 1) / 2) * 1.5, ahead = -27.4 - (2 - k % 3) * 1.7;
                Give(foot[k], a + Jitter(foot[k], day * 9 + 5, 10), half, new Duty(0, new Spot(_camp.To(right, ahead), away), Doing.Stand, Task.Drill, _camp.To(right, ahead - 10), a + 25));
            }
            Pairs(foot, half + 6, b, day, 34);
            for (int k = 0; k < bows.Count; k++)
                Give(bows[k], a + Jitter(bows[k], day * 9 + 6, 20), b, new Duty(0, new Spot(_camp.To(17 + 1.5 * k, -28.5), away), Doing.Shoot));
            Give(0, a, b, new Duty(0, new Spot(_camp.To(-files * 0.75 - 3.4, -33), _camp.Heading(1, 0.2)), Doing.Stand));
            Give(1, a, b, new Duty(0, new Spot(_camp.To(-files * 0.75 - 4.8, -31.6), _camp.Heading(1, 0)), Doing.Guard));
            Give(2, a, b, new Duty(0, new Spot(_camp.To(-files * 0.75 - 4.8, -34), _camp.Heading(1, 0)), Doing.Stand));
        }
        double H2(double a, double hours) => a + At(hours);

        void Pairs(List<int> who, double a, double b, int day, int most)
        {
            int count = Math.Min(who.Count, most) & ~1;
            for (int k = 0; k < count; k++) Give(who[k], a, b, Match(k, count, day, a, b - 40));
        }

        void Chores(double a, double b, int day, int turn)
        {
            if (b < from || a > to) return;
            var fit = Enumerable.Range(3, Math.Max(0, n - 3)).Where(i => Free(i, a, b)).OrderBy(i => Luck(i, day * 19 + turn)).ToList();
            var left = new Queue<int>(fit);
            int all = fit.Count;
            void Some(double share, Func<int, Duty?> what)
            {
                int count = (int)Math.Round(share * all);
                for (int k = 0; k < count && left.Count > 0; k++)
                {
                    if (what(k) is not { } duty) return;
                    int man = left.Dequeue();
                    Give(man, a + Jitter(man, day * 9 + 6 + turn, 30) * (duty.Task == Task.Rest ? 1 : 0) + (duty.Task is Task.Water or Task.Wood ? k * 3.2 : 0), b, duty);
                }
            }
            double front = _camp.Heading(0, 1);
            if (turn == 1)
            {
                if (ToWater != null) Some(0.12, _ => new Duty(0, new Spot(_camp.Entry, 0), Doing.Stand, Task.Water));
                if (ToWood != null) Some(0.12, _ => new Duty(0, new Spot(_camp.Entry, 0), Doing.Stand, Task.Wood));
            }
            Some(0.10, k => k * 2 + turn < _camp.Stakes.Count - 4 ? new Duty(0, new Spot(_camp.Stakes[k * 2 + turn].At - WarMap.Facing(front) * 1.8, front), Doing.Hammer) : null);
            Some(0.06, k => k < 3 ? new Duty(0, new Spot(_camp.To(7.3 + 2.6 * k + 1.3 * (turn - 1), -14), _camp.Heading(0, -1)), k == 1 ? Doing.Sweep : Doing.Carry) : null);
            if (left.Count >= 4)
            {
                // Two who talk stand a step apart, in the square or by the racks.
                for (int k = 0; k < 2 && left.Count > 4; k++)
                {
                    P2 at = _camp.To(k == 0 ? -3.2 : 3.6, 8.6 + 0.8 * k), off = P2.Polar(6 * Luck(day * 5 + k, turn), 0.5);
                    Give(left.Dequeue(), a, b, new Duty(0, new Spot(at + off, WarMap.Heading(-off)), Doing.Talk));
                    Give(left.Dequeue(), a + 8, b, new Duty(0, new Spot(at - off, WarMap.Heading(off)), Doing.Talk));
                }
            }
            if (turn == 2)
            {
                var spar = new List<int>();
                while (left.Count > all / 2 && spar.Count < 12) spar.Add(left.Dequeue());
                Pairs(spar, a, b, day * 2 + 1, 12);
            }
            foreach (int man in left) Give(man, a + Jitter(man, day * 9 + turn, 50), b, new Duty(0, SeatOf(man), Doing.SitGround));
            Give(0, a, b, turn == 1 ? new Duty(0, new Spot(_camp.To(0.6, -5.0), front), Doing.Stand) : new Duty(0, SeatOf(0), Doing.SitGround));
            Give(1, a, b, new Duty(0, new Spot(_camp.To(5.4, -4.4), front), Doing.Guard));
            Give(2, a, b, new Duty(0, SeatOf(2), Doing.SitGround));
        }
    }

    /// <summary>Goes from duty to duty, setting out for each in time to be there when it begins.</summary>
    private void Play(int man, List<Duty> duties, double to)
    {
        Tale tale = Men[man];
        Duty? now = null;
        foreach (Duty next in duties)
        {
            if (next.At > to - 15) break;
            List<P2> way = _camp.Walk(_spot[man], next.Spot);
            double far = 0;
            P2 last = tale.At;
            foreach (P2 p in way) { far += (p - last).Length; last = p; }
            Fill(Math.Max(next.At - far / Stroll, now is { Task: Task.Watch } watch ? watch.Ends : 0));
            tale.Go(_camp.Walk(_spot[man], next.Spot), Stroll, Doing.Walk);
            _spot[man] = next.Spot;
            tale.Rest(next.Doing == Doing.Shoot ? Doing.Shoot : next.Task == Task.Rest ? next.Doing : Doing.Stand, next.Spot.Facing, 5 * Luck(man, 85));
            now = next;
        }
        Fill(to);

        void Fill(double until)
        {
            if (now is not { } duty) { tale.Until(until); return; }
            double facing = duty.Spot.Facing, phase = 5 * Luck(man, 86);
            switch (duty.Task)
            {
                case Task.Watch when (duty.Beat - duty.Spot.At).Length > 1:
                    tale.Rest(Doing.Guard, facing);
                    tale.Beat(duty.Beat, until, 0.95, 16 + 5 * Luck((long)duty.At, 87), Doing.Guard, facing);
                    break;
                case Task.Drill:
                {
                    // Whoever comes late falls in when the ranks are back where they began.
                    const double halt = 8, step = 1.4;
                    double round = 2 * (halt + (duty.Beat - duty.Spot.At).Length / step), begins = duty.Pair;
                    if (tale.Now > begins) begins += Math.Ceiling((tale.Now - begins) / round) * round;
                    tale.Until(Math.Min(until, begins));
                    tale.Beat(duty.Beat, until, step, halt, Doing.Stand, facing);
                    break;
                }
                case Task.Spar:
                    tale.Until(Math.Min(until, duty.At + 14));
                    tale.Fight(Math.Min(until, duty.Ends), facing, duty.Pair, duty.First, phase);
                    break;
                case Task.Water or Task.Wood or Task.Scout:
                    Errand(man, duty.Task switch { Task.Water => ToWater!, Task.Wood => ToWood!, _ => ToScout! }, duty.Task, until);
                    break;
                case Task.Rest when duty.Doing == Doing.SitGround && until - tale.Now > 90:
                    // A drink now and then.
                    double sip = tale.Now + (until - tale.Now) * (0.2 + 0.5 * Luck(man, (long)duty.At));
                    tale.Until(sip);
                    if (Luck(man, (long)duty.At + 1) < 0.5) tale.Do(Doing.Drink, Math.Min(25, until - sip), facing, phase);
                    break;
            }
            tale.Until(until);
            now = null;
        }
    }

    private void Errand(int man, WarWay way, Task task, double until)
    {
        Tale tale = Men[man];
        double speed = task == Task.Scout ? 1.4 : 1.2, far = way.Length, spare = until - tale.Now - 25;
        if (task == Task.Scout) far = Math.Min(far, spare * speed / 2 - 5);
        if (far < 15 || 2 * far / speed + 30 > spare) { Home(); return; }
        tale.Go(way.Look(0, 0.5), speed, Doing.Walk);
        tale.Along(way, 0, far, 0.5, 0.5, speed, Doing.Walk);
        double here = tale.Facing;
        if (task == Task.Water) tale.Do(Doing.Kneel, 14, here);
        else if (task == Task.Wood) tale.Do(Doing.Hammer, Math.Min(45, spare - 2 * far / speed), here, 2 * Luck((long)tale.Now, 88));
        else tale.Do(Doing.Guard, 12, here);
        tale.Go(way.Look(far, -0.5), 0.8, Doing.Walk);
        tale.Along(way, far, 0, -0.5, -0.5, speed, task == Task.Scout ? Doing.Walk : Doing.Carry);
        tale.Go(_camp.Entry, speed, Doing.Walk);
        Home();

        void Home()
        {
            Walk(man, SeatOf(man));
            tale.Rest(Doing.SitGround, _spot[man].Facing);
        }
    }

    /// <summary>They take the camp down, everybody their own tent, and fall in on the parade ground.</summary>
    /// <returns>When the column stands.</returns>
    public double Strike(double at, WarWay way, double head)
    {
        for (int i = 0; i < Men.Length; i++)
        {
            Tale man = Men[i];
            if (!man.Here) continue;
            man.Until(at + 4 * Luck(i, 89));
            Box2 box = i < 3 ? _camp.Captains.Box : _camp.Tents[MessOf(i)].Box;
            P2 corner = Peg(box, i < 3 ? i : (i - 3) % 4);
            Walk(i, i == 0 ? new Spot(_camp.To(2.2, 5.6), _camp.Heading(0, -1)) : new Spot(corner, WarMap.Heading(box.Middle - corner)));
            man.Rest(i == 0 ? Doing.Talk : Luck(i, 90) < 0.5 ? Doing.Kneel : Doing.Hammer, _spot[i].Facing, 2 * Luck(i, 91));
            man.Until(at + (i < 3 ? 78 : 34 + 55 * Luck(MessOf(i), 75)) + 5 * Luck(i, 92));
        }
        return FallIn(way, head, at + 95, Stroll, (i, to) => _camp.Walk(_spot[i], to));
    }

    /// <summary>Everybody to a column on the parade ground, leaving the camp as it stands.</summary>
    public double FallInFromCamp(double at, WarWay way, double head) => FallIn(way, head, at, 1.5, (i, to) => _camp.Walk(_spot[i], to));

    /// <summary>Whoever is back in a camp that still stands sits down by a fire.</summary>
    public void BackInCamp(WarCamp camp)
    {
        _camp = camp;
        for (int i = 0; i < Men.Length; i++) if (Men[i].Here) _spot[i] = new Spot(Men[i].At, Men[i].Facing);
    }

    /// <summary>A day's exercise on a parade ground without a camp: ranks, a rest on the grass, then swords and bows.</summary>
    public void Exercise(WarCamp camp, Func<P2, double> level, double from, double to, Culture culture)
    {
        _camp = camp;
        int n = Men.Length, seed = (int)(Luck(1, 73) * 1e6);
        double front = camp.Heading(0, 1), away = camp.Heading(0, -1), length = to - from;
        foreach (var (what, right) in new[] { (Structure.WeaponRack, -13.0), (Structure.WarBanner, 0.0), (Structure.WeaponRack, 13.0) })
            Prop(new Placement(what, _world!(camp.To(right, -21.2)), away, level(camp.To(right, -21.2)), 0, seed + _props.Count, culture), from + 20, to - 6);
        var foot = Enumerable.Range(3, n - 3).Where(i => Men[i].Man.Role != Role.Archer).ToList();
        double files = (foot.Count + 2) / 3, rest = from + 0.46 * length, again = from + 0.6 * length;
        int bow = 0;
        for (int i = 0; i < n; i++)
        {
            _spot[i] = new Spot(Men[i].At, Men[i].Facing);
            Men[i].Until(from + 3 * Luck(i, 76));
            var grass = new Duty(rest + 30 * Luck(i, 61), new Spot(camp.To((i % 15 - 7) * 1.7 + 0.85 * (i / 15 % 2), -23.4 + 1.6 * (i / 15)), away), Doing.SitGround);
            var duties = new List<Duty>();
            int k = foot.IndexOf(i);
            if (k >= 0)
            {
                double right = (k / 3 - (files - 1) / 2) * 1.5, ahead = -27.6 - (2 - k % 3) * 1.7;
                duties.Add(new Duty(from + 25, new Spot(camp.To(right, ahead), away), Doing.Stand, Task.Drill, camp.To(right, ahead - 10), from + 45));
                duties.Add(grass);
                if ((k ^ 1) < foot.Count) duties.Add(Match(k, foot.Count, 6200, again, to - 20));
            }
            else if (i < 3) duties.Add(new Duty(from + 20, new Spot(camp.To(-files * 0.75 - 3.4 - 1.4 * i, -33 + 1.3 * i), camp.Heading(1, 0.1)), i == 1 ? Doing.Guard : Doing.Stand));
            else
            {
                var stand = new Duty(from + 30, new Spot(camp.To(15.5 + 1.5 * bow++, -28.5), away), Doing.Shoot);
                duties.Add(stand);
                duties.Add(grass);
                duties.Add(stand with { At = again });
            }
            Play(i, duties, to);
        }
    }

    /// <summary>One of a pair at sword practice, by a number in a list of which every two are a pair.</summary>
    private Duty Match(int k, int count, int day, double a, double b)
    {
        // Three rows deep, so that there is room for the captain on one side of them and the butts on the other.
        int pair = k / 2, row = pair % 3, files = (count / 2 + 2) / 3;
        double right = (pair / 3 - (files - 1) / 2.0) * 3.4 + (row % 2 - 0.5) * 1.7, ahead = -28.6 - 4.7 * row, number = Luck(pair, day * 13 + 7);
        P2 middle = _camp.To(right, ahead), off = P2.Polar(2 * Math.PI * number, k % 2 == 0 ? 0.72 : -0.72);
        return new Duty(a, new Spot(middle + off, WarMap.Heading(-off)), Doing.Fight, Task.Spar, default, number, k % 2 == 0, b);
    }

    /// <summary>The column has halted by the road. They sit down on the verge until it is time; whoever has a way of their own goes on along it.</summary>
    /// <param name="head">Where on the way the first rank is.</param>
    /// <returns>When they are ready to go on.</returns>
    public double Halt(WarWay way, double head, double from, double until, WarMap map, Func<Muster, WarWay?> onward)
    {
        _place = new Dictionary<int, int>();
        for (int i = 0, k = 0; i < Men.Length; i++)
        {
            Tale man = Men[i];
            double place = head - Behind(i);
            if (onward(man.Man) is { } on)
            {
                man.Until(from + 14 + 1.4 * (i / 2));
                man.Along(way, place, head + 1, Abreast(i), Abreast(i), Stroll, Doing.Walk);
                man.Go(on.Look(8, Abreast(i)), Stroll, Doing.Walk);
                man.Along(on, 8, on.Length, Abreast(i), Abreast(i), Stroll, Doing.Walk);
                man.Leave();
                continue;
            }
            P2 seat = way.Look(place, 2.6 + 0.9 * (i / 2 % 2) + (i % 2 == 0 ? 0 : 1.9), out P2 ahead);
            man.Until(from + 3 + 6 * Luck(i, 62));
            double facing = WarMap.Heading(ahead.Left);
            if (map.Clear(man.At, seat) && i > 0)
            {
                man.Go(seat, Stroll, Doing.Walk);
                man.Rest(Luck(i, 63) < 0.2 ? Doing.Drink : Doing.SitGround, facing, 4 * Luck(i, 64));
            }
            else man.Rest(Doing.Guard, facing);
            man.Until(until + 3 * Luck(i, 65));
            man.Go(way.Look(head - Behind(k), Abreast(k)), Stroll, Doing.Walk);
            man.Rest(Doing.Stand, WarMap.Heading(ahead));
            _place[i] = k++;
        }
        return Math.Max(until + 12, Men.Where((_, i) => _place.ContainsKey(i)).Max(m => m.Now) + 1);
    }

    // ---------------------------------------------------------------- the end of it

    private readonly List<Track> _others = new();

    /// <summary>The enemy as this side meets them, for the room they take up.</summary>
    public void Beside(WarClash clash, int side, double at)
    {
        for (int i = 0; i < clash.Count(side); i++)
        {
            Tale part = clash.Part(side, i), tale = new(part.Man);
            tale.Enter(clash.Place(side, i), at + WarClash.Ready, 0);
            tale.Take(part, at);
            tale.Until(at + clash.Over);
            tale.Leave();
            if (tale.Written(-1) is { } track) _others.Add(track);
        }
    }

    public Score Finish()
    {
        Track[] own = Men.Select(m => m.Written(0)).OfType<Track>().ToArray(), tracks = own.Concat(_others).ToArray();
        double end = own.Length == 0 ? 0 : own.Max(t => t.Leaves);
        return new Score
        {
            Leader = Math.Max(0, Array.FindIndex(own, t => t.Leaves > end - 240)),
            Pace = _hoursInSecond, Tracks = tracks, Props = _props.ToArray(), Phases = _phases.OrderBy(p => p.From).ToArray(),
            Begins = own.Length == 0 ? 0 : own.Min(t => t.Enters), Ends = end
        };
    }
}
