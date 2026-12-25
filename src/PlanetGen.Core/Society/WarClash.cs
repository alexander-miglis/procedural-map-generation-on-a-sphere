using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;

namespace PlanetGen.Core.Society.Warfare;

/// <summary>What a fight leaves of somebody.</summary>
internal enum Fate : byte { Unhurt, Wounded, Dead }

/// <summary>
/// A fight between two bodies of men on a chosen field, worked out once from beginning to end. Second 0 is
/// the hour that was set for it: the bows begin. The lines go forward in two bounds and close; men pair off,
/// and whoever is left without somebody to fight looks for another; one side has had enough, and runs.
///
/// Side 0 came from the town and has it behind; side 1 is the enemy. On the field's own measures the one
/// stands at the negative end and looks to the front, the other faces it.
/// </summary>
internal sealed class WarClash
{
    /// <summary>When everybody has to be in line, and how long after the end the winners march off.</summary>
    public const double Ready = -45, Departs = 175;
    private const double Reach = 1.36;

    private sealed class Fighter
    {
        public required int Side, Man;
        public required Role Role;
        public required Tale Tale;
        public P2 Line;
        public Fate Fate;
        public double Falls = double.PositiveInfinity;
        public Fighter? Foe;
        public bool Down, InIt, First;
        public double Number, Facing;
        public bool Hits => Role is Role.Soldier or Role.Sergeant or Role.Captain;
    }

    private readonly WarSite _field;
    private readonly long _seed;
    private readonly Fighter[][] _side;
    private readonly double _apart;

    public int Winner { get; }
    /// <summary>The moments the lines met, one side broke, and the winners are ready to go.</summary>
    public double Meets { get; private set; }
    public double Breaks { get; private set; }
    public double Over => Breaks + Departs;
    public WarSite Field => _field;

    public int Count(int side) => _side[side].Length;
    public Tale Part(int side, int man) => _side[side][man].Tale;
    public P2 Place(int side, int man) => _side[side][man].Line;
    public Fate FateOf(int side, int man) => _side[side][man].Fate;
    /// <summary>The middle of the way out of the field on a side's own end.</summary>
    public static P2 Rear(WarSite field, int side) => field.To(0, (side == 0 ? -1 : 1) * (field.Box.HalfDepth - 2));

    public WarClash(WarSite field, IReadOnlyList<Muster>[] sides, Fate[][] fates, int winner, long seed)
    {
        _field = field;
        _seed = seed;
        Winner = winner;
        _apart = Math.Min(46, field.Box.HalfDepth - 15);
        _side = new Fighter[2][];
        for (int s = 0; s < 2; s++)
        {
            int side = s;
            _side[s] = sides[s].Select((m, i) => new Fighter { Side = side, Man = i, Role = m.Role, Tale = new Tale(m), Fate = fates[side][i] }).ToArray();
            DrawUp(_side[s]);
        }
        WriteFates();
        Open();
        Melee();
        Aftermath();
    }

    private double Luck(long a, long b = 0) => Geo.Hash(_seed, a, b);
    private static int Toward(int side) => side == 0 ? 1 : -1;
    private double Ahead(int side) => WarMap.Heading(_field.Way(0, Toward(side)));
    private P2 To(double right, double ahead) => _field.To(right, ahead);
    private IEnumerable<Fighter> All => _side[0].Concat(_side[1]);

    // ---------------------------------------------------------------- the lines

    /// <summary>
    /// Two ranks with the captain before them and the standard behind, and the bows on the wings a little
    /// forward. Who marches in front goes out to the wings, so that nobody has to cross anybody.
    /// </summary>
    private void DrawUp(Fighter[] men)
    {
        int way = Toward(men[0].Side);
        double back = -way * _apart;
        var foot = men.Where(m => m.Role is Role.Soldier or Role.Sergeant).ToList();
        var bows = men.Where(m => m.Role == Role.Archer).ToList();
        int files = (foot.Count + 1) / 2;
        double[] across = Enumerable.Range(0, files).Select(j => (j - (files - 1) / 2.0) * 1.2).OrderByDescending(a => Math.Abs(a)).ThenBy(a => a).ToArray();
        for (int k = 0; k < foot.Count; k++)
            foot[k].Line = To(across[k / 2], back - way * (k % 2 == 0 ? 0 : 1.5));
        double wing = files * 0.6 + 2.6;
        for (int k = 0; k < bows.Count; k++) bows[k].Line = To((k % 2 == 0 ? 1 : -1) * (wing + 1.45 * ((bows.Count - 1 - k) / 2)), back + way * 4);
        foreach (Fighter m in men)
            m.Line = m.Role switch
            {
                Role.Captain => To(0, back + way * 2.4), Role.StandardBearer => To(0, back - way * 4), Role.Drummer => To(1.7 * way, back - way * 4), _ => m.Line
            };
    }

    /// <summary>When each of those who go down does: a few to arrows, some in the rout, the rest while it hangs in the balance.</summary>
    private void WriteFates()
    {
        int all = _side[0].Length + _side[1].Length;
        Meets = 88;
        Breaks = Math.Round(Meets + 46 + 1.15 * all + 55 * Luck(1));
        foreach (Fighter m in All)
        {
            if (m.Fate == Fate.Unhurt) continue;
            double luck = Luck(m.Side * 128 + m.Man, 2), when = Luck(m.Side * 128 + m.Man, 3);
            bool loses = m.Side != Winner;
            // The bows are hit while they shoot, or when they have come up to fight hand to hand; and the
            // standard goes down in the rout, with whoever tried to save it.
            double hand = Meets + 72;
            m.Falls = m.Role is Role.StandardBearer ? Breaks + 2.5 + 3 * when
                : m.Role is Role.Archer ? (luck < 0.45 || Breaks - hand < 15 ? 5 + (Meets - 12) * when : hand + (Breaks - 4 - hand) * when)
                : m.Role is Role.Captain ? Breaks - 14 + 10 * when
                : luck < 0.13 && m.Hits ? 22 + 58 * when
                : loses && luck > 0.76 && m.Fate == Fate.Dead ? Breaks + 4 + 6 * when
                : Meets + 9 + (Breaks - Meets - 12) * (loses ? Math.Sqrt(when) : when);
        }
    }

    /// <summary>Shouting, arrows, and the two bounds forward.</summary>
    private void Open()
    {
        foreach (Fighter m in All)
        {
            Tale t = m.Tale;
            double ahead = Ahead(m.Side), late = 1.6 * Luck(m.Side * 128 + m.Man, 4);
            int way = Toward(m.Side);
            t.Enter(m.Line, Ready, ahead);
            t.Rest(Doing.Guard, ahead);
            double shout = m.Side == 0 ? -20 : -36;
            t.Until(shout + late);
            if (Luck(m.Side * 128 + m.Man, 5) < 0.8) t.Do(Doing.Cheer, 10 + 4 * late, ahead, late);
            if (m.Role == Role.Archer)
            {
                t.Until(late);
                t.Rest(Doing.Shoot, ahead, 4 * Luck(m.Side * 128 + m.Man, 6));
                Stop(m, Meets - 3);
                if (!m.Down) { t.Until(Meets - 3); t.Rest(Doing.Guard, ahead); }
                continue;
            }
            // The first bound, to where the arrows are well aimed; shields up; and on.
            double pace = 1.3, stand = _apart - 16, first = 24 + 0.4 * late, second = 68 + 0.5 * late;
            if (m.Role is Role.StandardBearer or Role.Drummer) { first += 2; second += 2; }
            Bound(m, (P2 at) => at + _field.Way(0, way * 16), first, pace);
            Bound(m, (P2 at) => at + _field.Way(0, way * Math.Max(0, stand - 13)), second, 1.4);
        }

        void Bound(Fighter m, Func<P2, P2> to, double at, double pace)
        {
            if (m.Down || Stop(m, at)) return;
            m.Tale.Until(at);
            P2 end = to(m.Tale.At);
            double there = at + (end - m.Tale.At).Length / pace;
            if (m.Falls < there)
            {
                m.Tale.Go(P2.Lerp(m.Tale.At, end, (m.Falls - at) / (there - at)), pace, Doing.March);
                Fall(m, m.Tale.Now);
                return;
            }
            m.Tale.Go(end, pace, Doing.March);
            m.Tale.Rest(Doing.Guard, Ahead(m.Side));
        }

        // Struck by an arrow before a moment.
        bool Stop(Fighter m, double before)
        {
            if (m.Falls >= before) return false;
            m.Tale.Until(m.Falls);
            Fall(m, m.Falls);
            return true;
        }
    }

    private static void Fall(Fighter m, double at)
    {
        Tale t = m.Tale;
        double facing = t.Facing;
        t.Do(Doing.Fall, 1.3, facing);
        t.Rest(m.Fate == Fate.Dead ? Doing.Dead : Doing.Lie, facing);
        m.Down = true;
        m.InIt = false;
        m.Foe = null;
    }

    // ---------------------------------------------------------------- the melee

    private readonly PriorityQueue<(Fighter Man, bool Falls), (double, int)> _next = new();

    private void Melee()
    {
        var ours = _side[0].Where(m => m.Hits && !m.Down).OrderBy(Across).ToList();
        var theirs = _side[1].Where(m => m.Hits && !m.Down).OrderBy(Across).ToList();
        int pairs = Math.Min(ours.Count, theirs.Count), rows = pairs > 26 ? 3 : pairs > 8 ? 2 : 1, columns = (pairs + rows - 1) / Math.Max(rows, 1);
        var spare = new List<Fighter>();
        Thin(ours);
        Thin(theirs);
        for (int k = 0; k < pairs; k++)
        {
            int column = k / rows, row = k % rows;
            double right = (column - (columns - 1) / 2.0 + 0.5 * (row % 2) - 0.25) * 2.7 + 0.7 * (Luck(k, 11) - 0.5), ahead = (row - (rows - 1) / 2.0) * 3.7 + 0.9 * (Luck(k, 12) - 0.5);
            double turn = 0.9 * (Luck(k, 13) - 0.5);
            P2 axis = _field.Way(Math.Sin(turn), Math.Cos(turn)), middle = To(right, ahead);
            double number = Luck(k, 14);
            Close(ours[k], middle - axis * (Reach / 2), number, true);
            Close(theirs[k], middle + axis * (Reach / 2), number, false);
            double begins = Math.Max(ours[k].Tale.Now, theirs[k].Tale.Now);
            Engage(ours[k], theirs[k], begins, number, true);
            Engage(theirs[k], ours[k], begins, number, false);
        }
        foreach (Fighter m in spare)
        {
            // No room in the front yet: up behind the others, and in as soon as there is.
            m.InIt = true;
            m.Tale.Go(m.Tale.At + _field.Way(0, Toward(m.Side) * 5), 1.6, Doing.Walk);
            m.Tale.Rest(Doing.Guard, Ahead(m.Side));
            _next.Enqueue((m, false), (m.Tale.Now + 2 + 6 * Luck(m.Man, 15), Order(m)));
        }
        var came = new Dictionary<(int Side, int Wing), int>();
        foreach (Fighter m in All)
        {
            // The bows are thrown down once it is too thick to shoot into, and they come in on the flanks.
            if (m.Role == Role.Archer && !m.Down)
            {
                double luck = Luck(m.Side * 128 + m.Man, 16);
                int wing = Across(m) > 0 ? 1 : -1, place = came.GetValueOrDefault((m.Side, wing));
                came[(m.Side, wing)] = place + 1;
                m.Tale.Until(Meets + 14 + 26 * luck);
                m.Tale.Go(To(wing * (columns * 1.35 + 2.8 + 1.9 * (place % 3) + 0.6 * luck), -Toward(m.Side) * (3 + 2.1 * (place / 3) + 0.7 * (place % 3))), 2.7, Doing.Run);
                m.Tale.Rest(Doing.Guard, Ahead(m.Side));
                m.InIt = true;
                _next.Enqueue((m, false), (m.Tale.Now + 0.5 + 3 * luck, Order(m)));
            }
            if (m.Role is Role.StandardBearer or Role.Drummer && !m.Down)
            {
                m.Tale.Until(Meets - 2);
                m.Tale.Go(m.Tale.At + _field.Way(0, Toward(m.Side) * 4), 1.3, Doing.Walk);
                m.Tale.Rest(m.Role == Role.StandardBearer ? Doing.Cheer : Doing.Stand, Ahead(m.Side));
            }
            if (!m.Down && m.Falls < Breaks) _next.Enqueue((m, true), (m.Falls, Order(m)));
        }

        while (_next.TryDequeue(out var what, out var when))
        {
            var (m, falls) = what;
            double at = when.Item1;
            if (m.Down || at >= Breaks) continue;
            if (falls) Struck(m, at); else Seek(m, at);
        }

        // Every bout still going on ends when the horn does.
        foreach (Fighter m in All) if (!m.Down) EndBout(m, Breaks + (m.Side == Winner ? 0.5 + Luck(m.Man, 17) : 2.6 * Luck(m.Man, 18)));

        double Across(Fighter m) => (m.Tale.At - _field.Middle).Dot(_field.Way(1, 0));
        void Thin(List<Fighter> line)
        {
            // Those too many are taken from all along the line and from the wings alike.
            for (int over = line.Count - pairs, k = 0; k < over; k++)
            {
                int i = (int)((k + 0.5) * line.Count / (over - k + 0.001)) % line.Count;
                if (line[i].Role == Role.Captain) i = (i + 1) % line.Count;
                spare.Add(line[i]);
                line.RemoveAt(i);
            }
        }
    }

    private static int Order(Fighter m) => m.Side * 128 + m.Man;

    private void Close(Fighter m, P2 to, double number, bool first)
    {
        double off = 0.7 * Luck(Order(m), 19);
        m.Tale.Until(Meets - 5.2 + off);
        // Walking the last of it would be asking for an arrow.
        m.Tale.Go(to, 3.1 + 0.5 * Luck(Order(m), 20), Doing.Run);
        m.InIt = true;
    }

    private void Engage(Fighter m, Fighter foe, double from, double number, bool first)
    {
        m.Facing = WarMap.Heading(foe.Tale.At - m.Tale.At);
        m.Tale.Rest(Doing.Guard, m.Facing);
        m.Tale.Until(from);
        (m.Foe, m.Number, m.First, m.InIt) = (foe, number, first, true);
    }

    private void EndBout(Fighter m, double at)
    {
        if (m.Foe != null && m.Tale.Now < at)
        {
            m.Tale.Fight(at, m.Facing, m.Number, m.First, 3 * Luck(Order(m), 21));
            m.Tale.Rest(Doing.Guard, m.Facing);
        }
        m.Foe = null;
        m.Tale.Until(at);
    }

    private void Struck(Fighter m, double at)
    {
        // Somebody who is still on the way there gets there first.
        at = Math.Max(at, m.Tale.Now + 0.4);
        if (at >= Breaks) return;
        EndBout(m, at);
        Fall(m, at);
        foreach (Fighter e in _side[1 - m.Side])
            if (e.Foe == m)
            {
                double free = Math.Max(at + 0.5 + 0.8 * Luck(Order(e), 22), e.Tale.Now);
                EndBout(e, free);
                _next.Enqueue((e, false), (free + 0.7 + 1.6 * Luck(Order(e), (long)at), Order(e)));
            }
    }

    /// <summary>Looks for somebody to fight: whoever is already at them, then whoever is free, then where a comrade can be helped.</summary>
    private void Seek(Fighter m, double at)
    {
        if (m.Foe != null) return;
        at = Math.Max(at, m.Tale.Now);
        m.Tale.Until(at);
        var enemies = _side[1 - m.Side].Where(e => !e.Down && e.InIt);
        if (enemies.FirstOrDefault(e => e.Foe == m && (e.Tale.At - m.Tale.At).Length < 2) is { } pressing)
        {
            Engage(m, pressing, Math.Max(at + 0.4, pressing.Tale.Now), pressing.Number, !pressing.First);
            return;
        }
        Fighter? best = null;
        P2 place = default;
        double least = 26;
        foreach (Fighter e in enemies)
        {
            if (e.Tale.Now > at + 3) continue;              // still running somewhere
            int on = _side[m.Side].Count(o => o.Foe == e);
            double cost = (e.Tale.At - m.Tale.At).Length + (e.Foe == null ? 0 : 5) + 9 * on;
            if (on > 1 || cost >= least) continue;
            P2 from = (m.Tale.At - e.Tale.At).Unit;
            bool room = false;
            P2 found = default;
            foreach (double turn in (ReadOnlySpan<double>)[0, 0.6, -0.6, 1.2, -1.2, 1.8, -1.8, 2.5, -2.5])
            {
                double c = Math.Cos(turn), s = Math.Sin(turn);
                found = e.Tale.At + new P2(from.X * c - from.Y * s, from.X * s + from.Y * c) * Reach;
                room = true;
                foreach (Fighter o in All)
                    if (o != m && o != e && (o.Tale.At - found).Length < (o.Down ? 0.9 : 1.35)) { room = false; break; }
                if (room) break;
            }
            if (room) (best, least, place) = (e, cost, found);
        }
        if (best == null || at > Breaks - 12)
        {
            m.InIt = true;
            m.Tale.Rest(Doing.Guard, Ahead(m.Side));
            if (at < Breaks - 14) _next.Enqueue((m, false), (at + 7 + 5 * Luck(Order(m), (long)at), Order(m)));
            return;
        }
        double far = (place - m.Tale.At).Length;
        m.Tale.Go(place, far > 6 ? 2.6 : 1.5, far > 6 ? Doing.Run : Doing.Walk);
        double arrives = m.Tale.Now;
        if (arrives > Breaks - 3) return;
        if (best.Foe == null)
        {
            double number = Luck(Order(m), (long)at + 7);
            Engage(m, best, Math.Max(arrives, best.Tale.Now), number, true);
            Engage(best, m, Math.Max(arrives, best.Tale.Now), number, false);
        }
        else Engage(m, best, arrives, best.Number, !best.First);
    }

    // ---------------------------------------------------------------- when it is decided

    private void Aftermath()
    {
        int way = Toward(Winner), lost = 1 - Winner;
        foreach (Fighter m in _side[lost])
        {
            if (m.Down) continue;
            Tale t = m.Tale;
            double off = m.Role is Role.StandardBearer ? 0 : m.Role is Role.Archer or Role.Drummer ? 1.2 * Luck(m.Man, 31) : 0;
            t.Until(Breaks + off);
            P2 rear = Rear(_field, lost);
            double across = (t.At - _field.Middle).Dot(_field.Way(1, 0)), speed = 3.2 + 0.7 * Luck(m.Man, 32);
            // Straight back, then together where the way out is.
            P2 back = To(across * 0.9 + 4 * (Luck(m.Man, 33) - 0.5), way * (_apart - 6 + 9 * Luck(m.Man, 34)));
            P2 end = rear + _field.Way(1, 0) * (5 * (Luck(m.Man, 35) - 0.5));
            if (!double.IsPositiveInfinity(m.Falls))
            {
                double runs = Math.Max(2, m.Falls - t.Now) * speed, whole = (back - t.At).Length;
                t.Go(P2.Lerp(t.At, back, Math.Min(0.95, runs / Math.Max(whole, 1))), speed, Doing.Run);
                Fall(m, t.Now);
                continue;
            }
            t.Go(back, speed, Doing.Run);
            t.Go(end, speed, Doing.Run);
            t.Rest(Doing.Stand, t.Facing);
        }

        var won = _side[Winner].Where(m => !m.Down).ToList();
        P2[] fallen = All.Where(m => m.Down).Select(m => m.Tale.At).ToArray();
        P2 rally = To(0, -way * 13);
        // Rings about the standard, on ground where nobody lies.
        var rings = new List<P2>();
        for (int ring = 0; rings.Count < won.Count + 6 && ring < 12; ring++)
        {
            double radius = 2.3 + 1.35 * ring;
            int places = (int)(2 * Math.PI * radius / 1.5);
            for (int k = 0; k < places; k++)
            {
                P2 at = rally + P2.Polar(2 * Math.PI * (k + 0.5 * (ring % 2)) / places, radius);
                if (fallen.All(f => (f - at).Length > 1.2)) rings.Add(at);
            }
        }
        var hurt = _side[Winner].Where(m => m.Down && m.Fate == Fate.Wounded).ToList();
        var helpers = new Dictionary<Fighter, Fighter>();
        foreach (Fighter w in hurt)
        {
            Fighter? near = won.Where(m => m.Role is Role.Soldier or Role.Archer && !helpers.ContainsKey(m)).MinBy(m => (m.Tale.At - w.Tale.At).Length);
            if (near != null) helpers[near] = w;
        }
        foreach (Fighter m in won.OrderBy(m => m.Role == Role.StandardBearer ? -1 : (m.Tale.At - rally).Length))
        {
            Tale t = m.Tale;
            double luck = Luck(m.Man, 41);
            if (m.Role == Role.StandardBearer)
            {
                t.Until(Breaks + 9);
                t.Go(rally, 1.5, Doing.Walk);
                t.Rest(Doing.Cheer, Ahead(Winner));
                t.Until(Breaks + 88);
                t.Rest(Doing.Guard, Ahead(Winner));
                continue;
            }
            if (helpers.TryGetValue(m, out Fighter? friend))
            {
                Help(m, friend);
                continue;
            }
            if (luck < 0.6 && m.Role is Role.Soldier or Role.Sergeant)
            {
                // After them, but not far: a line that runs too far does not come back.
                t.Until(Breaks + 1.6 + 2 * luck);
                double across = (t.At - _field.Middle).Dot(_field.Way(1, 0)), depth = (t.At - _field.Middle).Dot(_field.Way(0, way));
                double far = Math.Min(_apart - 8 - depth, 14 + 30 * Luck(m.Man, 42));
                if (far > 4) t.Go(t.At + _field.Way((across > 0 ? 1 : -1) * 2, way * far), 3.0, Doing.Run);
                t.Do(Doing.Cheer, 6 + 6 * luck, Ahead(Winner), 2 * luck);
            }
            else
            {
                t.Until(Breaks + 2 + 3 * luck);
                t.Do(Doing.Cheer, 9 + 6 * luck, Ahead(Winner), 2 * luck);
            }
            t.Until(Breaks + 22 + 6 * luck);
            P2 to = rings.Count > 0 ? rings.MinBy(r => (r - t.At).Length) : rally;
            rings.Remove(to);
            t.Go(to, 1.5, Doing.Walk);
            double inward = WarMap.Heading(rally - to);
            t.Rest(Luck(m.Man, 43) < 0.7 ? Doing.Cheer : Doing.Stand, inward, 2 * luck);
            t.Until(Math.Max(Breaks + 70 + 24 * luck, t.Now + 8));
            t.Rest(Luck(m.Man, 44) < 0.4 ? Doing.Talk : Luck(m.Man, 44) < 0.55 ? Doing.Kneel : Doing.Stand, inward, 3 * luck);
        }

        void Help(Fighter m, Fighter friend)
        {
            Tale t = m.Tale, f = friend.Tale;
            P2 beside = (t.At - f.At).Unit;
            t.Until(Breaks + 5 + 5 * Luck(m.Man, 45));
            t.Go(f.At + beside * 0.85, 1.6, Doing.Walk);
            t.Rest(Doing.Kneel, WarMap.Heading(-beside));
            double up = t.Now + 30 + 25 * Luck(m.Man, 46);
            t.Until(up);
            f.Until(up);
            f.Do(Doing.Kneel, 4, f.Facing);
            // Off together at the pace of the slower, an arm about the shoulder.
            P2 to = rings.Count > 0 ? rings.MaxBy(r => (r - rally).Length) : rally;
            rings.Remove(to);
            P2 course = (to - f.At).Unit;
            double side = course.Left.Dot(beside) >= 0 ? 0.62 : -0.62;
            t.Go(f.At + course.Left * side, 0.6, Doing.Walk);
            f.Until(t.Now);
            f.Go(to, 0.8, Doing.Walk);
            t.Go(to + course.Left * side, 0.8, Doing.Walk);
            f.Rest(Doing.SitGround, WarMap.Heading(rally - to));
            t.Rest(Doing.Kneel, WarMap.Heading(-course.Left * side));
        }
    }

    /// <summary>Where the wounded of the side that ran are lying, by their number.</summary>
    public IEnumerable<int> LeftBehind => _side[1 - Winner].Where(m => m.Down && m.Fate == Fate.Wounded).Select(m => m.Man);
}
