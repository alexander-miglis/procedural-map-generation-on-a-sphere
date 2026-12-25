using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Something that happened, or will, for whoever wants to go and see.</summary>
public readonly record struct News(double Hours, Vec3 At, string Text);

/// <summary>
/// The watch, and those it is there for.
///
/// A crime is not something that comes about when a thief and a purse happen to meet; nobody is there to
/// see whether they do. It is laid down for the day, with the hour, the place and who takes part, and each
/// of them plans the rest of the day round it. So the guards are near when the shout goes up, the chase
/// runs through the same streets for all three, and it can be told in advance or looked up afterwards.
/// </summary>
public sealed partial class TownLife
{
    /// <param name="At">Hour of the snatch, or of the guards coming up to somebody.</param>
    /// <param name="Culprit">The thief, or whoever is in the way.</param>
    /// <param name="Where">Where they are then.</param>
    /// <param name="Watch">Where the guards are when it begins.</param>
    /// <param name="Away">Where the chase ends, or where they are sent.</param>
    /// <param name="Caught">For a theft: whether the guards had them.</param>
    private sealed record Trouble(bool Theft, double At, int Culprit, int Patrol, int Shift, Spot Where, int Watch, int Away, bool Caught);

    private readonly ConcurrentDictionary<int, (Dictionary<int, Trouble> ByWho, Dictionary<(int, int), Trouble> ByWatch)> _troubles = new();

    private Trouble? TroubleOf(Citizen c, int day)
    {
        if (c.Living is not (Living.Beg or Living.Steal or Living.Patrol)) return null;
        var (byWho, byWatch) = Troubles(day);
        return c.Living == Living.Patrol ? byWatch.GetValueOrDefault((c.Patrol, c.Shift)) : byWho.GetValueOrDefault(c.Index);
    }

    private (Dictionary<int, Trouble> ByWho, Dictionary<(int, int), Trouble> ByWatch) Troubles(int day)
    {
        if (_troubles.Count > 40) _troubles.Clear();
        return _troubles.GetOrAdd(day, d =>
        {
            var byWho = new Dictionary<int, Trouble>();
            var byWatch = new Dictionary<(int, int), Trouble>();
            // Not one the guards had only the other day: they are still sore from the pillory.
            var thieves = _people.Where(c => c.Thief && (c.Index + d) % 3 == 0).ToList();
            int thefts = 0;
            var poor = _people.Where(c => c.Homeless).ToList();
            foreach (var watch in _people.Where(c => c.Living == Living.Patrol && c.Side == 0 && c.Shift < 2).OrderBy(c => c.Patrol).ThenBy(c => c.Shift))
            {
                // One thing to a shift at most. Most shifts are dull.
                double roll = H(watch.Index, 120, d);
                if (roll > 0.52) continue;
                bool theft = roll < 0.34 && _stalls.Count > 0 && thieves.Count > 0 && _gaol != null;
                double at = d * 24.0 + (watch.Shift == 0 ? 9 + 4 * H(watch.Index, 121, d) : 14.8 + (theft ? 1.4 : 4) * H(watch.Index, 121, d));
                Trouble? t = null;
                if (theft)
                {
                    Citizen thief = thieves[(int)(H(watch.Index, 122, d) * thieves.Count)];
                    if (byWho.ContainsKey(thief.Index) || ++thefts > 1 + _stalls.Count / 8) continue;
                    Counter stall = _stalls[(int)(H(watch.Index, 123, d) * _stalls.Count)];
                    Spot where = stall.Buyers[(int)(H(watch.Index, 124, d) * 3)];
                    int near = Around(where.X, where.Y, 26, watch.Index, d, 5), away = Farthest(where, 190, watch.Index, d);
                    if (near < 0 || away < 0) continue;
                    bool caught = H(watch.Index, 125, d) < (thief.Is(Temper.Brave) || thief.Is(Temper.Restless) ? 0.5 : 0.75);
                    t = new Trouble(true, at, thief.Index, watch.Patrol, watch.Shift, where, near, away, caught);
                }
                else if (poor.Count > 0)
                {
                    Citizen who = poor[(int)(H(watch.Index, 122, d) * poor.Count)];
                    if (byWho.ContainsKey(who.Index)) continue;
                    if (PitchOf(who, at) is not { } where) continue;
                    int near = Around(where.X, where.Y, 34, watch.Index, d, 5), away = Farthest(where, 150, watch.Index, d);
                    if (near < 0 || away < 0) continue;
                    t = new Trouble(false, at, who.Index, watch.Patrol, watch.Shift, where, near, away, false);
                }
                if (t == null) continue;
                byWho[t.Culprit] = t;
                byWatch[(t.Patrol, t.Shift)] = t;
            }
            return (byWho, byWatch);
        });
    }

    /// <summary>Of some places about so far off, the one with the longest way to it.</summary>
    private int Farthest(Spot from, double meters, long who, int day)
    {
        int best = -1;
        double most = 0;
        for (int k = 0; k < 4; k++)
        {
            int node = Around(from.X, from.Y, meters, who, day, 40 + k);
            if (node < 0 || from.Node < 0 || _ways.PartOf(node) != _ways.PartOf(from.Node)) continue;
            var (x, y) = _ways.Local(node);
            double d = Math.Sqrt((x - from.X) * (x - from.X) + (y - from.Y) * (y - from.Y));
            if (d > most) (most, best) = (d, node);
        }
        return most > 40 ? best : -1;
    }

    /// <summary>Beside somebody: 1 and 2 to either side of them, facing them.</summary>
    private Spot Flank(Spot of, int side) => _flanks.GetOrAdd((of, side), k =>
    {
        double a = of.Heading + (side == 0 ? 0.9 : -0.9);
        return new Spot { X = of.X + Math.Sin(a) * 0.95, Y = of.Y + Math.Cos(a) * 0.95, Heading = a + Math.PI, Node = of.Node, Building = of.Building, Name = of.Name };
    });
    private readonly ConcurrentDictionary<(Spot, int), Spot> _flanks = new();

    private const double ThiefRuns = 4.3;

    /// <summary>When the chase is over, from the shout: as long as the thief takes over the real way there.</summary>
    private double ChaseSeconds(Trouble t) => RouteOf(t.Where, On(t.Away, 0)).Length / ThiefRuns;

    // ---------------------------------------------------------------- those who are always somewhere else

    private void Drift(Citizen c, int day, Itinerary p, double t0, Trouble? trouble, Func<int, int, double> R)
    {
        p.Go(c.House, t0 + 6.4 + R(130, 0), t0 + 7 + R(130, 0), Doing.SitGround, "waking up stiff");
        void Beg(double until)
        {
            for (int k = 0; k < 9 && p.Free < until - 0.4; k++)
            {
                double before = p.Free, block = Math.Floor((p.Free + 0.3) / 2) * 2 + 2, stay = Math.Min(block, until);
                if (R(132, (int)block) > 0.25 && PitchOf(c, block - 1) is { } at && p.Free + p.Walk(at, 0.85) < stay - 0.3)
                    p.Go(at, 0, stay, Doing.Beg, "begging", speed: 0.85);
                else if (Around(p.Here.X, p.Here.Y, 90, c.Index, day, 60 + (int)(block % 24)) is >= 0 and var node)
                    p.Go(On(node, 3 + c.Index % (3 * Rounds)), 0, stay - R(133, (int)block), Doing.SitGround, "sitting against a wall", must: true, speed: 0.8);
                if (p.Free <= before) break;
            }
        }
        if (trouble != null)
        {
            Beg(trouble.At - 0.9);
            p.Go(trouble.Where, trouble.At - 0.5, trouble.At, Doing.Beg, "begging", must: true);
            p.Go(p.Here, p.Free, p.Free + p.Seconds(9), Doing.Cower, "being told to move on", must: true);
            p.Go(On(trouble.Away, 3), 0, p.Free + 1.2, Doing.SitGround, "keeping out of the way of the watch", speed: 1.3, must: true);
        }
        Beg(t0 + 19 + R(135, 0));
        p.Go(c.House, p.Free, t0 + 26.9, Doing.Lie, "asleep, wrapped in rags", must: true, speed: 0.9);
    }

    /// <summary>
    /// Which begging place is whose at an hour. They all move up by one every other hour, so there is
    /// never more than one of them at any; those left over find a wall to sit against.
    /// </summary>
    private Spot? PitchOf(Citizen c, double local)
    {
        int n = Math.Min(_poor, _begging.Count);
        if (c.Patrol >= n) return null;
        return _begging[(c.Patrol * _begging.Count / n + ((int)Math.Floor(local / 2) & 1)) % _begging.Count];
    }

    private void Prowl(Citizen c, int day, Itinerary p, double t0, Trouble? trouble, Func<int, int, double> R)
    {
        bool sore = TroubleOf(c, day - 1) is { Caught: true };
        if (sore)
        {
            if (_pillory != null) p.Go(_pillory, t0 + 10, t0 + 13, Doing.Stand, "in the pillory for thieving", must: true);
            p.Go(c.House, 0, t0 + 24, Doing.Sit, "nursing their pride", must: true);
            return;
        }
        double free = trouble != null ? trouble.At - 0.6 : t0 + 17;
        for (int k = 0; k < 6 && p.Free < free - 0.5; k++)
        {
            int node = Around(Middle.X, Middle.Y, 60, c.Index, day, 70 + k);
            if (node < 0 || Between(Middle, c.House) > 700) break;
            double from = t0 + 10.5 + k * 1.1 + 0.4 * R(140, k);
            if (from < free - 0.4) p.Go(On(node, 3 + c.Index % (3 * Rounds)), from, Math.Min(from + 0.6, free), Doing.Stand, "looking at nothing in particular");
        }
        if (trouble == null)
        {
            // Off home, and out again when the lamps are.
            p.Go(c.House, t0 + 18, t0 + 21.5, Doing.Sit, "at home");
            for (int k = 0; k < 4; k++)
                if (R(141, 0) < 0.6 && Around(c.House.X, c.House.Y, 160, c.Index, day, 80 + k) is >= 0 and var lane)
                    p.Go(On(lane, 3), t0 + 22 + k * 0.8, t0 + 22.4 + k * 0.8, Doing.Stand, "trying doors");
            p.Go(c.House, p.Free, t0 + 26.9, Doing.Lie, "asleep", must: true);
            return;
        }

        double at = trouble.At, chase = ChaseSeconds(trouble);
        p.Go(trouble.Where, at - p.Seconds(14), at, Doing.Stand, "eyeing a purse", must: true);
        double shout = p.Free, end = shout + p.Seconds(chase);
        Spot last = On(trouble.Away, 0);
        p.Legs.Add(new Leg(shout, end, p.Here, last, Doing.Run, trouble.Caught ? Doing.Cower : Doing.Stand, 0.3f, "running from the watch"));
        (p.Here, p.Free) = (last, end);
        if (trouble.Caught)
        {
            p.Go(last, end, end + p.Seconds(11), Doing.Cower, "caught", must: true);
            p.Go(_gaol!, 0, t0 + 26.9, Doing.Sit, "being taken to the gaol", must: true, speed: 1.15, lane: 0);
        }
        else p.Go(c.House, 0, t0 + 26.9, Doing.Sit, "lying low", Doing.Run, must: true, speed: 3.4);
    }

    // ---------------------------------------------------------------- the watch

    private void OnTheGate(Citizen c, int day, Itinerary p, double t0)
    {
        var (from, to) = Shifts[c.Shift];
        if (c.Shift == 2)
        {
            p.Go(c.Work, p.Free, t0 + 6, Doing.Guard, "on the night watch", must: true);
            p.Go(c.House, 0, t0 + 14, Doing.Lie, "asleep after the night watch", must: true);
            if (c.Tavern != null && H(c.Index, 150, day) < 0.35) p.Go(c.Tavern, t0 + 17, t0 + 19, Doing.Drink, "at the inn before the watch");
            p.Go(c.Work, t0 + from, t0 + 27, Doing.Guard, "on the night watch", must: true);
            return;
        }
        p.Go(c.Work, t0 + from, t0 + to, Doing.Guard, "keeping the gate", must: true);
        if (c.Shift == 0 && c.Tavern != null && H(c.Index, 150, day) < 0.45) p.Go(c.Tavern, t0 + 18.5, t0 + 21, Doing.Drink, "at the inn");
        p.Go(c.House, p.Free, t0 + 26.9, Doing.Lie, "off duty", must: true);
    }

    /// <summary>The k-th halt on the round of a pair of guards. The first of the night is always the same, since it spans two days.</summary>
    private int Beat(int patrol, int k, long round)
    {
        double a = H(patrol, 151) * 2 * Math.PI, r = patrol == 0 ? 0 : Place.BuiltRadius * (0.3 + 0.55 * H(patrol, 152));
        return Math.Max(0, Around(Math.Sin(a) * r, Math.Cos(a) * r, 170, patrol + 11_000_000L, round, k));
    }

    private void OnPatrol(Citizen c, int day, Itinerary p, double t0, Trouble? trouble)
    {
        var (from, to) = Shifts[c.Shift];
        float lane = c.Side == 0 ? 0.45f : -0.45f;
        int which = 1 + c.Side;
        // Both of a pair ask for the same halts, so they walk together without either knowing of the other.
        // At the end of it they have still to get back to where the night began, or home.
        Spot back = c.Shift == 2 ? c.Work : c.House;
        void Rounds(double start, double end, int first)
        {
            long round = (day * 3L + c.Shift) * 16 + first;
            for (int k = 1; k < 40 && Math.Max(p.Free, start) + p.Walk(back) < end - 0.2; k++)
            {
                double before = p.Free, stay = 0.06 + 0.2 * H(c.Patrol, 153, round * 64 + k);
                Spot next = On(Beat(c.Patrol, k, round), which);
                if (k == 1 && start > 0) p.Go(next, start, start + stay, Doing.Guard, "on the watch", must: true, lane: lane);
                else p.Next(next, stay, Doing.Guard, "on the watch", lane: lane);
                if (p.Free <= before) break;
            }
        }

        if (c.Shift == 2)
        {
            Rounds(0, t0 + 6, 0);
            p.Go(c.House, 0, t0 + 14, Doing.Lie, "asleep after the night watch", must: true);
            p.Go(c.House, t0 + 14, t0 + 20, Doing.Sit, "at home");
            Rounds(t0 + from, t0 + 26, 1);
            p.Go(c.Work, 0, t0 + 27, Doing.Guard, "on the night watch", must: true, lane: lane);
            return;
        }

        if (trouble == null) Rounds(t0 + from, t0 + to, 0);
        else
        {
            Rounds(t0 + from, trouble.At - 0.7, 0);
            Spot post = On(trouble.Watch, which);
            if (trouble.Theft)
            {
                p.Go(post, trouble.At - 0.25, trouble.At, Doing.Guard, "keeping an eye on the market", must: true, lane: lane);
                // Two seconds to see what has happened, and there as the thief runs out of street.
                double shout = trouble.At + p.Seconds(1.6 + 0.5 * c.Side), end = trouble.At + p.Seconds(ChaseSeconds(trouble) + 1.2 + 0.4 * c.Side);
                Spot last = Flank(On(trouble.Away, 0), c.Side);
                p.Legs.Add(new Leg(shout, end, p.Here, last, Doing.Run, trouble.Caught ? Doing.Shove : Doing.Stand, lane, "after a thief"));
                (p.Here, p.Free) = (last, end);
                double done = trouble.At + p.Seconds(ChaseSeconds(trouble) + 11);
                p.Go(last, end, done, trouble.Caught ? Doing.Shove : Doing.Stand, trouble.Caught ? "laying hold of a thief" : "getting their breath back", must: true);
                if (trouble.Caught)
                {
                    // On either side of the prisoner, at the prisoner's pace.
                    p.Next(_gaol!, 0.3, Doing.Stand, "taking a thief to the gaol", speed: 1.15, lane: c.Side == 0 ? 0.75f : -0.75f);
                }
            }
            else
            {
                p.Go(post, trouble.At - 0.2, trouble.At - p.Seconds(22), Doing.Guard, "on the watch", must: true, lane: lane);
                Spot by = Flank(trouble.Where, c.Side);
                p.Go(by, trouble.At, trouble.At + p.Seconds(10), Doing.Shove, "moving a beggar on", must: true, lane: lane);
            }
            Rounds(0, t0 + to, 1);
        }
        if (c.Shift == 0 && c.Tavern != null && H(c.Index, 150, day) < 0.45) p.Go(c.Tavern, t0 + 18.5, t0 + 21, Doing.Drink, "at the inn");
        p.Go(c.House, p.Free, t0 + 26.9, Doing.Lie, "off duty", must: true);
    }

    /// <summary>What the watch will have to deal with in the hours ahead, and what it has just dealt with.</summary>
    public IEnumerable<News> Chronicle(WorldTime now, double back, double ahead)
    {
        double local = Local(now);
        for (int day = DayAt(local - back); day <= DayAt(local + ahead); day++)
            foreach (Trouble t in Troubles(day).ByWho.Values)
            {
                if (t.At < local - back || t.At > local + ahead) continue;
                string who = NameOf(_people[t.Culprit]), text = !t.Theft ? $"the watch moves {who} on from {t.Where.Name}"
                    : t.Caught ? $"{who} is caught stealing at the market" : $"{who} robs a stall and gets away";
                yield return new News(t.At - _eastward, _frame.ToWorld(t.Where.X, t.Where.Y), $"{Name}: {text}");
            }
    }
}
