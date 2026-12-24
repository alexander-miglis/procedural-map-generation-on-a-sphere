namespace PlanetGen.Core.Landscape.Towns;

/// <summary>Where the town meets the water: streets along the banks, quays, jetties, cranes, mills and locks.</summary>
internal sealed partial class TownDraft
{
    /// <summary>From the waterline to the middle of the street behind the quay.</summary>
    private const double QuayRoom = 12.5;

    /// <summary>For each bank street, the stretch of it with a quay.</summary>
    private readonly Dictionary<int, (double From, double To)> _quays = new();

    private bool AtQuay(P2 p)
    {
        foreach (var (id, span) in _quays)
        {
            double s = Where(_streets[id].Line, p, out double off);
            if (off < 2 && s > span.From - 4 && s < span.To + 4) return true;
        }
        return false;
    }

    /// <summary>Streets along both banks of a river or a canal that runs through the town.</summary>
    private void LayBanks()
    {
        if (_place.Kind == Landscape.PlaceKind.Hamlet || _place.Population < 500) return;
        foreach (var group in _site.Courses.GroupBy(c => c.Owner))
        {
            bool canal = group.Key >= Site.FirstCanal;
            foreach (int side in new[] { 1, -1 })
            {
                var line = new List<P2>();
                foreach (var (_, points, half) in group)
                    for (int i = 0; i < points.Length; i++)
                    {
                        if (points[i].Length > _site.Extent * 1.2) { continue; }
                        P2 way = (points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)]).Unit;
                        P2 p = points[i] + way.Left * (side * (half[i] + (canal ? 9.5 : QuayRoom)));
                        if (line.Count == 0 || (line[^1] - p).Length > 8) line.Add(p);
                    }
                if (line.Count < 2) continue;
                bool Good(P2 p) => _rim.Room(p) > (_walled ? 12 : 0) && _growth.Cost(p) <= _reach * 1.3 && !_site.Wet(p, 6) && !Taken(p, 4)
                                && _site.Roads.Gap(p, 1) > -1 && BankWay(p) && LowBank(p);
                foreach (var part in Parts(line, Good, 4))
                {
                    // Where a river bends the inner bank folds over itself; straight runs do away with that.
                    var runs = Shape.Simplify(part, 1.6);
                    if (Shape.Length(runs) < 45) continue;
                    Street street = Open(Way.Bank, runs, canal ? 2.4 : 2.8);
                    if (side > 0) street.Right = false; else street.Left = false;
                    street.Water = LevelBeside(runs[runs.Count / 2]);
                }
            }
        }

        bool BankWay(P2 p)
        {
            foreach (Street s in _streets)
                if (s.Way is Way.Bank or Way.Ring or Way.Road && s.Line.Count > 1)
                {
                    double off = 1e9;
                    for (int i = 1; i < s.Line.Count && off > 14; i++) off = Math.Min(off, Shape.Distance(p, s.Line[i - 1], s.Line[i]));
                    if (off < (s.Way == Way.Road ? 5 : 14)) return false;
                }
            return true;
        }
    }

    /// <summary>
    /// Whether goods could be got up from the water here. Some rivers run tens of metres below the
    /// town, and there it ends at the brink and turns its back on them.
    /// </summary>
    private bool LowBank(P2 p)
    {
        double water = LevelBeside(p), highest = double.MinValue;
        for (int i = 0; i < 8; i++) highest = Math.Max(highest, _site.Height(p + P2.Polar(i * Math.PI / 4, 24)));
        return highest - water < 9;
    }

    /// <summary>Level of the nearest water.</summary>
    private double LevelBeside(P2 p)
    {
        double gap = _site.Water.Gap(p, 40, out int piece, out double along);
        double lake = _site.LakeGap(p, out double level);
        if (piece >= 0 && gap < lake)
        {
            Lines.Piece w = _site.Water[piece];
            return w.LevelA + (w.LevelB - w.LevelA) * along;
        }
        return lake < 60 ? level : 0;
    }

    /// <summary>The waterline in a direction, as metres from a dry point, or less than zero if there is none near.</summary>
    private double ToWater(P2 from, P2 way, double most)
    {
        double dry = 0;
        for (double r = 2; r <= most; r += 2)
        {
            P2 p = from + way * r;
            bool wet = _site.Water.Gap(p, 0.1) < 0 || _site.LakeGap(p, out _) < 0 || (_site.Height(p) < 3 && _site.Finished(p, out _) <= 0);
            if (!wet) { dry = r; continue; }
            double lo = dry, hi = r;
            for (int i = 0; i < 5; i++)
            {
                double mid = (lo + hi) / 2;
                P2 q = from + way * mid;
                if (_site.Water.Gap(q, 0.1) < 0 || _site.LakeGap(q, out _) < 0 || _site.Finished(q, out _) <= 0) hi = mid; else lo = mid;
            }
            return lo;
        }
        return -1;
    }

    private void BuildHarbour()
    {
        double left = Math.Clamp(5.5 * Math.Sqrt(_place.Population), 0, 1300);
        bool port = _place.Settlement?.IsPort == true || _rim.Wet.Any(w => w);
        if (_place.Population < 250) left = 0;
        // The nearest bank first, and no more quay than the place has goods for.
        foreach (Street bank in _streets.Where(s => s.Way == Way.Bank && s.Line.Count > 1).OrderBy(s => s.Line.Min(p => (p - _square.Box.Middle).Length)).ToList())
        {
            if (left < 25) break;
            double length = Shape.Length(bank.Line), near = 0, best = double.MaxValue;
            for (double s = 0; s <= length; s += 10)
            {
                double d = (Shape.Along(bank.Line, s, out _) - _square.Box.Middle).Length;
                if (d < best) { best = d; near = s; }
            }
            double share = Math.Min(left, Math.Max(60, left * 0.65));
            double from = Math.Max(0, Math.Min(near - share / 2, length - share)), to = Math.Min(length, from + share);
            left -= to - from;
            _quays[bank.Id] = (from, to);
            BuildQuay(bank, from, to);
        }
        BuildMills();
        if (port && _place.Settlement?.IsPort == true && _place.Population > 700) BuildLighthouse();
    }

    private void BuildQuay(Street bank, double from, double to)
    {
        P2? last = null;
        double sinceJetty = 25 + 20 * _rng.NextDouble(), sinceCrane = 10 + 30 * _rng.NextDouble();
        double jettyEvery = _place.Population > 9000 ? 62 : 48;
        int jetties = _place.Population switch { < 900 => 1, < 2500 => 2, < 9000 => 4, < 30000 => 8, _ => 14 };
        for (double s = from; s <= to + 0.1; s += Math.Max(6, Math.Min(18, to - s)))
        {
            P2 p = Shape.Along(bank.Line, Math.Min(s, to), out P2 way), out_ = bank.Left ? -way.Left : way.Left;
            double r = ToWater(p, out_, 32);
            if (r < 0) { last = null; if (s >= to) break; continue; }
            P2 edge = p + out_ * r;
            if (last is { } before)
            {
                double length = (edge - before).Length;
                P2 front = (edge - before).Unit.Left;
                if (front.Dot(out_) < 0) front = -front;
                if (length is > 5 and < 34 && front.Dot(out_) > 0.6)
                {
                    P2 middle = (edge + before) * 0.5;
                    var box = new Box2(middle - front * 1.5, front, length, Footprint.QuayThickness);
                    if (_site.Roads.Clear(box, 0.6) && FreeOfAll(box, Structure.Quay))
                    {
                        double water = LevelBeside(middle);
                        Building quay = Put(Structure.Quay, box, length);
                        quay.Level = water;
                        quay.Leveled = quay.Keep = true;
                        sinceJetty += length;
                        sinceCrane += length;
                        if (sinceJetty > jettyEvery && jetties > 0 && BuildJetty(middle, front, water)) { sinceJetty = 0; jetties--; }
                        else if (sinceCrane > 58 && _place.Population > 1800)
                        {
                            var crane = BoxOf(Structure.Crane, middle - front * 3.4, front);
                            if (FreeOfAll(crane, Structure.Quay) && _ways.Clear(crane, 0.1))
                            {
                                Building c = Put(Structure.Crane, crane);
                                c.Keep = true;
                                sinceCrane = 0;
                            }
                        }
                    }
                }
            }
            last = edge;
            if (s >= to) break;
        }
    }

    /// <summary>Free of everything but one sort of thing, which it may lean on.</summary>
    private bool FreeOfAll(in Box2 box, Structure but)
    {
        foreach (Building b in _buildings)
            if (b.What != but && !b.Gone && Math.Abs(b.Box.Middle.X - box.Middle.X) < 80 && box.Overlaps(b.Box, 0.1)) return false;
        return true;
    }

    /// <summary>
    /// Out from the quay until a ship floats at the end. Shores here shelve gently, and as on the
    /// Baltic that makes for long jetties and shallow boats. Rivers are too narrow, and need none.
    /// </summary>
    private bool BuildJetty(P2 at, P2 front, double water)
    {
        double enough = _place.Population switch { < 2500 => 0.95, < 9000 => 1.3, _ => 1.7 };
        double most = _place.Population switch { < 2500 => 85, < 9000 => 110, _ => 135 }, length = -1;
        for (double r = 8; r <= most; r += 5)
        {
            P2 p = at + front * r;
            if (_site.Water.Gap(p, 25) < 24) return false;
            double depth = water - _site.Finished(p, out double here);
            if (double.IsNegativeInfinity(here)) return false;
            if (depth < enough) continue;
            // A berth's length beyond that.
            length = r + (_place.Population > 9000 ? 16 : 8);
            break;
        }
        if (length < 0) return false;
        length = Math.Max(length, 16);
        var box = new Box2(at + front * (1.4 + length / 2), front, Footprint.JettyWidth, length);
        if (_site.Finished(at + front * (length + 1), out double end) > water - enough * 0.6 || double.IsNegativeInfinity(end) || !FreeOfAll(box.Grown(3), Structure.Quay)) return false;
        Building jetty = Put(Structure.Jetty, box, length);
        jetty.Level = water;
        jetty.Leveled = jetty.Keep = true;
        return true;
    }

    /// <summary>On the point that reaches farthest toward the open sea.</summary>
    private void BuildLighthouse()
    {
        P2 sea = _site.Local((_place.Position + _place.Settlement!.Seaward * 1e-6).Normalized()).Unit;
        double best = double.MinValue;
        Box2 found = default;
        for (int i = -34; i <= 34; i++)
        {
            P2 way = P2.Polar(sea.Angle + i * 0.045, 1);
            double from = Math.Max(20, _rim.At(way.Angle) * 0.6), shore = -1;
            for (double r = from; r < Math.Min(_site.Extent - 60, _radius * 1.7 + 160); r += 9)
                if (_site.Height(way * r) < 0.2) { shore = r; break; }
            if (shore < 0) continue;
            // On the edge if there is room, or else behind the quay and its street.
            for (double back = 11; back < 60; back += 9)
            {
                P2 at = way * (shore - back);
                double score = sea.Dot(at) - 2 * back + 1.5 * Math.Clamp(_site.Height(at), 0, 25) - 250 * Math.Max(0, _site.Slope(at, design: false).Length - 0.12);
                if (score <= best) continue;
                var box = BoxOf(Structure.Lighthouse, at, way);
                if (!Open(box.Grown(1), 1, 2) || InLot(box, 15)) continue;
                // Between two points of the grid the shore can be a cliff.
                double rock = _site.Finished(at, out _), level = Math.Max(_site.Design(at), 1.5);
                if (rock < 0 || Math.Abs(rock - level) > 4) continue;
                // Nor may a wall or a quay beside it hold the ground at another height.
                bool pinned = false;
                for (int c = 0; c < 4; c++)
                {
                    _site.Bounds(box.Grown(1).Corner(c), out double low, out double high);
                    pinned |= low > level + 0.3 || high < level - 0.3;
                }
                if (pinned) continue;
                best = score;
                found = box;
            }
        }
        if (best == double.MinValue) return;
        Put(Structure.Lighthouse, found);
        Pad(found, 2, Math.Max(_site.Design(found.Middle), 1.5));
    }

    private readonly List<Box2> _locks = new();

    private void BuildLocks()
    {
        foreach (var (canal, half) in _canals.Select(c => (c, c.HalfWidth)))
            foreach (Lock l in canal.Locks)
            {
                P2 at = _site.Local(l.At);
                if (_rim.Room(at) < -60) continue;
                P2 down = (_site.Local(l.Downstream) - at).Unit;
                var box = BoxOf(Structure.CanalLock, at, down);
                // Under a road crossing there is no room for the gates.
                if (!_site.Roads.Clear(box, 0.2)) continue;
                _locks.Add(box);
                Building b = Put(Structure.CanalLock, box);
                b.Level = l.Lower;
                b.Leveled = b.Keep = true;
            }
    }

    /// <summary>Mills on the river, above the town as often as in it: they want the water before the tanners do.</summary>
    private void BuildMills()
    {
        if (_place.Population < 90) return;
        int wanted = Math.Clamp(1 + _place.Population / 2600, 1, 7);
        var stands = new List<P2>();
        foreach (var (owner, points, half) in _site.Courses)
        {
            if (owner >= Site.FirstCanal) continue;
            for (int i = 2; i + 1 < points.Length && wanted > 0; i++)
            {
                double room = _rim.Room(points[i]);
                if (half[i] < 2.2 || room < -140 || points[i].Length < _square.Box.Radius + 30 || stands.Any(s => (s - points[i]).Length < 85)) continue;
                if (Geo.Hash(_place.Seed, owner, i) > 0.45) continue;
                P2 way = (points[i + 1] - points[i - 1]).Unit;
                foreach (int side in Chance(0.5) ? new[] { 1, -1 } : new[] { -1, 1 })
                {
                    P2 out_ = way.Left * side, p = points[i];
                    double gap = 0;
                    for (int k = 0; k < 40 && _site.Water.Gap(p + out_ * gap, 0.1) < 0; k++) gap += 0.5;
                    // Its wheel hangs in the stream, its own feet stay dry.
                    var box = BoxOf(Structure.Watermill, p + out_ * (gap + 4.5 + 0.8), out_);
                    P2 behind = box.Middle + out_ * 14;
                    if (!Open(box, 0.3, 0.3) || InLot(box, 2) || _site.Height(behind) - LevelBeside(box.Middle) > 6 || _growth.Cost(behind) > 1e9) continue;
                    double level = LevelBeside(box.Middle) + 1.0;
                    Building mill = Put(Structure.Watermill, box);
                    Pad(new Box2(box.Middle + out_ * 2, out_, 9, 9), 1.5, level);
                    stands.Add(points[i]);
                    wanted--;
                    break;
                }
            }
        }
    }
}
