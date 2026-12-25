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

    private void Drift(Citizen c, int day, Itinerary p, double t0, Trouble? trouble)
    {
        p.Free = t0 + 6.2 + p.R(130);
        p.Fill(Livings.Bedless, c.House, p.Free + 0.8, 0.27);
        void Beg(double until)
        {
            for (int k = 0; k < 9 && p.Free < until - 0.4; k++)
            {
                double before = p.Free, block = Math.Floor((p.Free + 0.3) / 2) * 2 + 2, stay = Math.Min(block, until);
                if (p.R(132, (int)block) > 0.25 && PitchOf(c, block - 1) is { } at && p.Free + p.Walk(at, 0.85) < stay - 0.3 && stay + p.Walk(at, c.House) < t0 + 25)
                    Stay(at, stay, Livings.Begging, 0.85);
                else if (Around(p.Here.X, p.Here.Y, 90, c.Index, day, 60 + (int)(block % 24)) is >= 0 and var node && p.Free + 2 * p.Walk(On(node, 3 + c.Index % (3 * Rounds)), 0.8) < stay && stay + p.Walk(c.House) < t0 + 25)
                    Stay(On(node, 3 + c.Index % (3 * Rounds)), stay - 0.6 * p.R(133, (int)block), Livings.Drifting, 0.8);
                // Too far to anywhere and back: a wall close by will do.
                if (p.Free <= before) p.Fill(Livings.Drifting, ReferenceEquals(p.Here, c.House) || p.Here.Node < 0 ? c.House : On(p.Here.Node, 3 + c.Index % (3 * Rounds)), stay, 0.55);
                if (p.Free <= before) break;
            }
        }
        void Stay(Spot at, double until, Pack about, double speed)
        {
            double there = p.Free + p.Walk(at, speed);
            if (p.Take(about, out Bit bit)) p.Go(at, 0, Math.Min(until, there + 0.5), bit.How, bit.What, speed: speed, must: true);
            p.Fill(about, at, until, 0.55);
        }
        if (trouble != null)
        {
            Beg(trouble.At - 0.9);
            p.Go(trouble.Where, trouble.At - 0.5, trouble.At, Doing.Beg, "begging", must: true);
            p.Go(p.Here, p.Free, p.Free + p.Seconds(9), Doing.Cower, "being told to move on", must: true);
            p.Go(On(trouble.Away, 3), 0, p.Free + 1.2, Doing.SitGround, "keeping out of the way of the watch", speed: 1.3, must: true);
        }
        Beg(t0 + 19 + p.R(135));
        p.Fill(Livings.Nightfall, c.House, p.Free + p.Walk(c.House) + 0.9, 0.3);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep, wrapped in rags", must: true, speed: 0.9);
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

    private void Prowl(Citizen c, int day, Itinerary p, double t0, Trouble? trouble)
    {
        if (TroubleOf(c, day - 1) is { Caught: true })
        {
            p.Go(p.Here, 0, t0 + 6.5, Doing.Lie, "sleeping badly on the gaol floor", must: true);
            p.Go(p.Here, 0, t0 + 8, Doing.Sit, "counting the stones of the wall", must: true);
            if (_pillory == null || p.Walk(_pillory) > 3) p.Fill(Livings.InGaol, p.Here, t0 + 13, 0.8);
            else
            {
                p.Go(_pillory, t0 + 10, t0 + 10.7, Doing.Stand, "in the pillory for thieving", must: true);
                p.Go(_pillory, 0, t0 + 11.4, Doing.Stand, "being pelted with cabbage stalks", must: true);
                p.Go(_pillory, 0, t0 + 12.2, Doing.Stand, "being laughed at by people they know", must: true);
                p.Go(_pillory, 0, t0 + 13, Doing.Stand, "waiting for the bell to be let out", must: true);
            }
            p.One(Livings.Sore, c.House, p.Free + p.Walk(c.House) + 0.5);
            p.Fill(Livings.Sore, c.House, t0 + 21, 1);
            p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep, on one side", must: true);
            return;
        }
        double free = trouble != null ? trouble.At - 0.6 : t0 + 17;
        // Late to rise, for good reasons.
        p.Free = t0 + 7.4 + 0.8 * p.R(63);
        bool near = Between(Middle, c.House) <= 700;
        for (int k = 0; k < 6 && p.Free < free - 0.5 && near; k++)
        {
            double from = t0 + 10.5 + k * 1.1 + 0.4 * p.R(140, k);
            if (from > free - 0.4 || Around(Middle.X, Middle.Y, 60, c.Index, day, 70 + k) is not (>= 0 and var node)) break;
            Spot post = On(node, 3 + c.Index % (3 * Rounds));
            if (k == 0) p.Fill(Livings.LyingLow, c.House, from - p.Walk(post), 0.7);
            if (p.Take(Livings.Prowling, out Bit bit)) p.Go(post, from, Math.Min(from + 0.35, free), bit.How, bit.What);
            p.One(Livings.Prowling, post, Math.Min(p.Free + 0.35, free));
        }
        if (trouble == null)
        {
            // Off home, and out again when the lamps are.
            if (!near) p.Fill(Livings.LyingLow, c.House, t0 + 17.4, 0.7);
            p.One(Hours.Supper, c.House, Math.Max(t0 + 18.3, p.Free + p.Walk(c.House) + 0.3));
            bool out_ = p.R(141) < 0.6;
            p.Fill(Livings.LyingLow, c.House, t0 + 21.6, 0.5, Hours.Evenings, 0.6);
            for (int k = 0; k < 4 && out_; k++)
                if (Around(c.House.X, c.House.Y, 160, c.Index, day, 80 + k) is >= 0 and var lane && p.Take(Livings.AtDoors, out Bit bit))
                    p.Go(On(lane, 3), t0 + 22 + k * 0.8, t0 + 22.4 + k * 0.8, bit.How, bit.What);
            p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep", must: true);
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
        else
        {
            p.Go(c.House, 0, p.Free + 0.3, Doing.Sit, "getting their breath back behind the door", Doing.Run, must: true, speed: 3.4);
            p.Go(c.House, 0, p.Free + 0.6, Doing.Sit, "counting what was in the purse", must: true);
            p.Fill(Livings.LyingLow, c.House, Math.Max(t0 + 22, p.Free + 1), 0.9);
            p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep, with one ear open", must: true);
        }
    }

    // ---------------------------------------------------------------- the watch

    private void OnTheGate(Citizen c, int day, Itinerary p, double t0)
    {
        var (from, to) = Shifts[c.Shift];
        if (c.Shift == 2)
        {
            p.Fill(Livings.AtNight, c.Work, t0 + 6, 0.8);
            SleepIn(c, p, t0 + 13.4);
            if (c.Tavern != null && H(c.Index, 150, day) < 0.35 && p.Take(Hours.AtTheInn, out Bit mug)) p.Go(c.Tavern, t0 + 17, t0 + 19, mug.How, mug.What);
            p.Fill(Livings.OffDuty, c.House, t0 + from - p.Walk(c.House, c.Work) - 0.2, 0.7);
            p.Go(c.Work, t0 + from, t0 + 23, Doing.Guard, "relieving the evening watch", must: true);
            p.Fill(Livings.AtNight, c.Work, t0 + 26.2, 0.8);
            p.Go(c.Work, 0, t0 + 27, Doing.Guard, "on the night watch", must: true);
            return;
        }
        BeforeTheWatch(c, p, t0 + from - p.Walk(c.Work));
        p.Go(c.Work, t0 + from, t0 + from + 0.5, Doing.Guard, c.Shift == 0 ? "opening the gate" : "taking over the gate", must: true);
        p.Fill(Livings.AtTheGate, c.Work, t0 + to, 0.6);
        AfterTheWatch(c, day, p, t0);
    }

    /// <summary>Out of the mail, something to eat, and to bed while the others get up.</summary>
    private static void SleepIn(Citizen c, Itinerary p, double until)
    {
        p.Go(c.House, 0, p.Free + p.Walk(c.House) + 0.25, Doing.Sit, "getting out of the mail shirt with stiff fingers", must: true);
        p.One(Hours.Rising[5], c.House, p.Free + 0.3);
        p.Go(c.House, 0, until, Doing.Lie, "asleep after the night watch", must: true);
        p.One(Livings.OffDuty, c.House, p.Free + 0.4);
        p.One(Hours.Dinner, c.House, p.Free + 0.5);
    }

    /// <summary>What is left of the morning until they are wanted.</summary>
    private void BeforeTheWatch(Citizen c, Itinerary p, double leave)
    {
        if (c.Shift == 0) { Rise(p, leave - 0.7, leave); return; }
        double wake = p.T0 + 7 + p.R(63);
        Rise(p, wake, Math.Min(wake + 0.8, leave));
        p.Fill(Livings.OffDuty, c.House, Math.Min(p.T0 + 11.8, leave), 0.7);
        if (p.Free < leave - 0.9) Table(p, p.Free, p.Free + 0.8);
        p.Fill(Livings.OffDuty, c.House, leave, 0.6);
    }

    private void AfterTheWatch(Citizen c, int day, Itinerary p, double t0)
    {
        if (c.Shift == 0)
        {
            p.Go(c.House, 0, p.Free + p.Walk(c.House) + 0.3, Doing.Sit, "off duty, with their boots off", must: true);
            p.One(Hours.Dinner, c.House, p.Free + 0.4);
            p.Fill(Livings.OffDuty, c.House, TableAt(p, 2), 0.7);
            p.One(Hours.Supper, c.House, p.Free + 0.4);
            if (c.Tavern != null && H(c.Index, 150, day) < 0.45 && p.Take(Hours.AtTheInn, out Bit mug) && p.Go(c.Tavern, t0 + 18.5, t0 + 19.2, mug.How, mug.What)) p.Fill(Hours.AtTheInn, c.Tavern, t0 + 21, 0.6);
            else p.Fill(Hours.Evenings, c.House, t0 + 20.6, 0.6);
        }
        p.Each(Hours.Night, c.House, p.Free + p.Walk(c.House) + 0.45);
        p.Go(c.House, 0, t0 + 26.9, Doing.Lie, "asleep, off duty", must: true);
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
            for (int k = 1; k < 40; k++)
            {
                double before = p.Free, stay = 0.08 + 0.2 * H(c.Patrol, 153, round * 64 + k);
                Spot next = On(Beat(c.Patrol, k, round), which);
                if (Math.Max(p.Free + p.Walk(next), start) + stay + p.Walk(next, back) > end) break;
                if (!p.Take((p.Free - t0) % 24 is > 6 and < 19.3 ? Livings.Rounds : Livings.DarkRounds, out Bit bit)) return;
                if (k == 1 && start > 0) p.Go(next, start, start + stay, bit.How, bit.What, must: true, lane: lane);
                else p.Next(next, stay, bit.How, bit.What, lane: lane);
                if (p.Free <= before) break;
            }
        }

        if (c.Shift == 2)
        {
            Rounds(0, t0 + 6, 0);
            SleepIn(c, p, t0 + 13.4);
            p.Fill(Livings.OffDuty, c.House, TableAt(p, 2), 0.7);
            p.One(Hours.Supper, c.House, p.Free + 0.4);
            p.Fill(Livings.OffDuty, c.House, t0 + 21.2, 0.7);
            Rounds(t0 + from, t0 + 26, 1);
            p.Go(c.Work, 0, t0 + 27, Doing.Guard, "on the night watch", must: true, lane: lane);
            return;
        }

        BeforeTheWatch(c, p, Math.Min(t0 + from, trouble?.At - 0.7 ?? double.MaxValue) - p.Walk(On(Beat(c.Patrol, 1, (day * 3L + c.Shift) * 16), which)));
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
        AfterTheWatch(c, day, p, t0);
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
