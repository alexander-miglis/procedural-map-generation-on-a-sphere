using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The ways through the town. The roads were there first. Back lanes follow them at the depth of a
/// row of plots, each keeping its distance from the last and bending with the ground, the water and
/// the wall; cross lanes then join one to the next, seldom opposite each other, because each was
/// somebody's way to somebody's gate.
/// </summary>
internal sealed partial class TownDraft
{
    /// <summary>The cross lanes alone, to keep them apart.</summary>
    private Lines _crossings = null!;

    private Street Open(Way way, List<P2> line, double half, bool closed = false, double straighten = 0)
    {
        var runs = straighten > 0 ? Shape.Simplify(line, straighten) : line;
        if (closed)
        {
            runs = new List<P2>(runs) { runs[0] };
        }
        var street = new Street { Id = _streets.Count, Way = way, Line = closed ? runs : line, Runs = runs, Half = half, Closed = closed };
        _streets.Add(street);
        _ways.Add(street.Line, half, street.Id);
        return street;
    }

    // ---- The roads, and the edges of open places --------------------------------------------------

    private void LayRoads()
    {
        double main = _place.Population > 9000 ? 4.4 : _place.Population > 2500 ? 3.9 : _walled ? 3.6 : 3.1;
        // Where two roads leave the square together they are one street until they part.
        var laid = new Lines(_site.Extent);
        foreach (Track t in _tracks)
        {
            double half = Math.Max(t.Half + 0.4, t.Grade == RoadGrade.Track ? Math.Min(main, 3.2) : main);
            var line = new List<P2>();
            var s = new List<double>();
            bool outside = false;
            for (int i = 0; i < t.Line.Count; i++)
            {
                P2 p = t.Line[i];
                bool shared = laid.Gap(p, 10) < 9.5 && i > 0;
                bool beyond = _rim.Room(p) < 0;
                bool through = beyond != outside;
                if (shared || through) Lay(i);
                // Under the gate there is no carriageway to close the gap if the road is the town's own.
                if (through && !shared && t.Road == OwnRoad && i > 0) line.Add(t.Line[i - 1]);
                outside = beyond;
                if (shared || _rim.Room(p) < -Suburb - 60) continue;
                line.Add(p);
            }
            Lay(t.Line.Count);
            for (int i = 1; i < t.Line.Count; i++) laid.Add(new Lines.Piece(t.Line[i - 1], t.Line[i], 0, 0, 0, 0, t.Road));

            void Lay(int next)
            {
                if (line.Count >= 2)
                {
                    Street street = Open(Way.Road, line, half, straighten: 0.6);
                    street.Outside = outside;
                    street.Own = t.Road == OwnRoad;
                    // A way up to a bridge stands clear of the ground, and nobody's door opens there.
                    int first = next - line.Count;
                    for (int i = 0; i < line.Count; i++)
                    {
                        int k = first + i;
                        bool raised = false;
                        for (int j = Math.Max(0, k - 3); j <= Math.Min(t.Line.Count - 1, k + 3) && !raised; j++) raised = t.OffGround[j];
                        if (!raised) continue;
                        double at = Shape.Length(line.GetRange(0, i + 1));
                        street.Raised.Add((at - 7, at + 7));
                    }
                }
                line = new List<P2>();
            }
        }

        // Houses face the square and the churchyard from across the way that runs around them.
        if (_square.Kind == LotKind.Square)
        {
            Street edge = Open(Way.Square, Shape.Inset(_square.Outline, 2.5), 2.5, closed: true);
            edge.Left = false;
        }
        else if (_place.Kind != PlaceKind.Hamlet)
        {
            Street edge = Open(Way.Square, Shape.Inset(_square.Outline, 1), 1, closed: true);
            edge.Left = false;
        }
        if (_church != null && _walled)
        {
            Street edge = Open(Way.Close, Shape.Inset(_church.Outline, -2.6), 1.9, closed: true);
            edge.Left = false;
        }
        foreach (Lot lot in _lots.Where(l => l.Kind == LotKind.Park || l.Kind == LotKind.Grand && l.Box.HalfDepth > 18))
        {
            Street edge = Open(Way.Close, Shape.Inset(lot.Outline, -3.0), 2.3, closed: true);
            edge.Left = false;
        }
        if (_castle != null)
        {
            // A clear strip in front of the castle, and a way along it, on the side of the town.
            var line = Shape.Inset(_castle.Outline, -11);
            var chain = Longest(line.Append(line[0]).ToList(), p => _rim.Room(p) > 11);
            if (chain.Count > 1)
            {
                Street edge = Open(Way.Close, chain, 2);
                edge.Left = false;
            }
        }
    }

    /// <summary>The longest unbroken part of a line that will do, looked at every few metres.</summary>
    private static List<P2> Longest(List<P2> line, Func<P2, bool> good)
        => Parts(line, good, 4).OrderByDescending(Shape.Length).FirstOrDefault() ?? new List<P2>();

    private static List<List<P2>> Parts(List<P2> line, Func<P2, bool> good, double stride)
    {
        var parts = new List<List<P2>>();
        List<P2>? part = null;
        P2 last = default;
        for (int i = 0; i < line.Count; i++)
        {
            int steps = i == 0 ? 1 : Math.Max(1, (int)Math.Ceiling((line[i] - line[i - 1]).Length / stride));
            for (int k = 1; k <= steps; k++)
            {
                P2 p = i == 0 ? line[0] : P2.Lerp(line[i - 1], line[i], k / (double)steps);
                if (good(p))
                {
                    if (part == null) parts.Add(part = new List<P2> { p });
                    else if (k == steps) part.Add(p);
                }
                else if (part != null)
                {
                    if ((part[^1] - last).Length > 0.5) part.Add(last);
                    part = null;
                }
                last = p;
            }
        }
        return parts.Where(p => p.Count > 1).ToList();
    }

    /// <summary>Along the wall inside, clear of it for its whole length; and along the water, behind the quay.</summary>
    private void LayRing()
    {
        int n = _rim.Count;
        if (!_walled && !_rim.Wet.Any(w => w)) return;
        P2 At(int k)
        {
            k = (k % n + n) % n;
            return _rim.Point(k) - _rim.Outward(k) * (_rim.Wet[k] ? QuayRoom : 8.5);
        }
        bool Good(P2 p) => _rim.Room(p) > 5 && !_site.Wet(p, 7) && !Steep(p) && (_castle == null || !_castle.Box.Grown(14).Contains(p));

        // Runs of one sort, starting where the sort changes.
        int start = 0;
        while (start < n && _rim.Wet[start] == _rim.Wet[(start + n - 1) % n]) start++;
        bool all = start == n;
        for (int k = all ? 0 : start; k < (all ? n : start + n);)
        {
            bool wet = _rim.Wet[k % n];
            var line = new List<P2>();
            int from = k;
            while (k < (all ? n : start + n) && _rim.Wet[k % n] == wet) line.Add(At(k++));
            line.Add(At(k));
            if (from == k || (!wet && !_walled)) continue;
            foreach (var part in Parts(line, wet ? p => Good(p) && LowBank(p) : Good, 3))
            {
                if (Shape.Length(part) < 25) continue;
                Street street = Open(wet ? Way.Bank : Way.Ring, Shape.Simplify(part, 1.0), wet ? 3 : 1.8);
                street.Right = false;
                street.LooseStart = street.LooseEnd = false;
                if (wet) street.Water = LevelBeside(part[part.Count / 2]);
            }
        }
    }

    // ---- The lanes --------------------------------------------------------------------------------

    /// <summary>Which way a lane would like to run here: outwards, along the roads, and with the land.</summary>
    private P2 Grain(P2 p, P2 heading)
    {
        double angle = _grainAt(p);
        P2 way = P2.Polar(angle, 1);
        return way.Dot(heading) < 0 ? -way : way;
    }

    private Func<P2, double> _grainAt = _ => 0;

    /// <summary>
    /// Works the grain out over the town on a coarse grid. Directions without a sense are averaged
    /// as doubled angles, so that north and south do not cancel.
    /// </summary>
    private void FindGrain()
    {
        double step = Math.Max(14, _radius / 42), extent = _rim.Radius.Max() + 2 * step;
        int middle = (int)Math.Ceiling(extent / step) + 1, size = 2 * middle + 1;
        var x = new double[size * size];
        var y = new double[size * size];
        var known = new bool[size * size];
        var roads = _streets.Where(s => s.Way == Way.Road && !s.Outside).Select(s => Shape.Simplify(s.Line, 3)).ToArray();
        double square = Math.Max(_square.Box.HalfWidth, 12);
        int quarters = _radius > 700 ? 9 : _radius > 350 ? 7 : 5;

        void Work(int node)
        {
            known[node] = true;
            P2 p = new((node % size - middle) * step, (node / size - middle) * step);
            double c = 0, s = 0;
            void Lean(P2 way, double weight)
            {
                P2 u = way.Unit;
                c += weight * (u.X * u.X - u.Y * u.Y);
                s += weight * 2 * u.X * u.Y;
            }
            // Either along this or square across it, whichever is nearer to what is there already.
            void Agree(P2 way, double weight)
            {
                P2 u = way.Unit;
                double cc = u.X * u.X - u.Y * u.Y, ss = 2 * u.X * u.Y, sign = cc * c + ss * s >= 0 ? 1 : -1;
                c += sign * weight * cc;
                s += sign * weight * ss;
            }
            // Quarter by quarter the town has made up its own mind whether to run out from the market
            // or around it.
            double turned = (p.Angle + 0.35 * Wander(p, 260, 7)) / (2 * Math.PI) * quarters;
            bool around = p.Length > square * 4 && _walled
                       && Geo.Hash(_place.Seed, (long)Math.Floor(turned) % quarters, _rim.Out(p) > 0.47 ? 52 : 51) < 0.42;
            if (p.Length > 1) Lean(around ? p.Left : p, 0.6 * Geo.Smooth(square * 0.5, square * 2.5, p.Length));
            foreach (var road in roads)
            {
                double near = double.MaxValue;
                P2 way = default;
                for (int i = 1; i < road.Count; i++)
                {
                    double d = Shape.Distance(p, road[i - 1], road[i]);
                    if (d >= near) continue;
                    near = d;
                    way = road[i] - road[i - 1];
                }
                if (near < 1e6) Lean(way, 1.8 / (1 + near * near / (55 * 55)));
            }
            P2 up = _site.Slope(p);
            double steep = up.Length;
            if (steep > 0.13) Lean(up.Left, 2.5 * Geo.Smooth(0.13, 0.2, steep));
            else if (steep > 0.02) Agree(up, 1.2 * Geo.Smooth(0.02, 0.12, steep));
            double toWater = _site.Water.Gap(p, 90, out int piece, out _);
            if (piece >= 0)
            {
                P2 way = _site.Water[piece].B - _site.Water[piece].A;
                if (toWater < 45) Lean(way, 2.2 * (1 - toWater / 60)); else Agree(way, 1.2 * (1 - toWater / 90));
            }
            double room = _rim.Room(p);
            int k = _rim.Toward(p);
            if (room < 90) Agree(_rim.Outward(k), 1.6 * Math.Clamp(1 - room / 90, 0, 1));
            double angle = 0.5 * Math.Atan2(s, c) + 0.30 * Wander(p, 190, 1) + 0.12 * Wander(p, 70, 2);
            x[node] = Math.Cos(2 * angle);
            y[node] = Math.Sin(2 * angle);
        }

        _grainAt = p =>
        {
            double u = Math.Clamp(p.X / step + middle, 0, size - 1.001), v = Math.Clamp(p.Y / step + middle, 0, size - 1.001);
            int i = (int)u, j = (int)v, node = j * size + i;
            u -= i;
            v -= j;
            double cos = 0, sin = 0;
            for (int k = 0; k < 4; k++)
            {
                int m = node + (k & 1) + (k >> 1) * size;
                if (!known[m]) Work(m);
                double w = ((k & 1) == 0 ? 1 - u : u) * (k < 2 ? 1 - v : v);
                cos += x[m] * w;
                sin += y[m] * w;
            }
            return 0.5 * Math.Atan2(sin, cos);
        };
    }

    /// <summary>From one street to the next, over the plots between: small by the market, wide by the wall.</summary>
    private double BlockDepth(P2 p)
    {
        double t = Math.Clamp(_rim.Out(p), 0, 1);
        var (inner, outer) = _climate switch { Climate.Cold => (56.0, 90.0), Climate.Hot => (44, 70), _ => (50, 98) };
        if (!_walled) (inner, outer) = (80, 110);
        return inner + (outer - inner) * t;
    }

    private void LayLanes()
    {
        FindGrain();
        LayBanks();
        _crossings = new Lines(_site.Extent);
        if (_place.Kind == PlaceKind.Hamlet || _place.Population < 400)
        {
            LayByway();
            return;
        }

        LayOldWalls();

        // Every street in turn starts others beside it, so the town fills from the roads outwards.
        for (int i = 0; i < _streets.Count; i++)
        {
            Street parent = _streets[i];
            if (parent.Outside || parent.Way is Way.Ring or Way.Square or Way.Close) continue;
            if (!_walled && _streets.Count > 40) break;
            double length = Shape.Length(parent.Line);
            for (double s = 12; s < length; s += 17)
                foreach (int side in new[] { 1, -1 })
                {
                    P2 p = Shape.Along(parent.Line, s, out P2 way), n = way.Left * side;
                    double depth = BlockDepth(p) * (1 + 0.16 * Wander(p, 60, 3));
                    P2 q = p + n * depth;
                    if (Settled(q, 12) && _ways.Gap(q, depth) > depth * 0.8 - 2) Grow(q, way, depth);
                }
        }

        int streets = _streets.Count;
        foreach (Street s in _streets.Take(streets).ToList())
            if (!s.Outside && s.Way != Way.Square) CrossFrom(s);

        Prune();
    }

    /// <summary>
    /// Where the road runs on a bank or in a cutting there is no living along it. Then a hamlet has a
    /// lane of its own, level along the hillside a little way off.
    /// </summary>
    private void LayByway()
    {
        double room = 0;
        foreach (Street s in _streets.Where(s => s.Way == Way.Road))
            for (double at = 6; at < Shape.Length(s.Line); at += 12)
            {
                P2 p = Shape.Along(s.Line, at, out P2 way);
                foreach (int side in new[] { 1, -1 })
                    if (Math.Abs(_site.Height(p + way.Left * (side * 9)) - _site.Design(p)) < 2.2) room += 12;
            }
        if (room > _place.Population / 5.0 * 16) return;
        foreach (Street road in _streets.Where(s => s.Way == Way.Road && !s.Outside).ToList())
            foreach (int side in new[] { 1, -1 })
                for (double off = 34; off < 80; off += 12)
                {
                    P2 p = Shape.Along(road.Line, 10, out P2 way), q = p + way.Left * (side * off), up = _site.Slope(q, design: false);
                    if (!Settled(q, 10) || _ways.Gap(q, 30) < 24 || up.Length > 0.3) continue;
                    int before = _streets.Count;
                    Grow(q, up.Length > 0.03 ? up.Left : way, 60);
                    if (_streets.Count == before) continue;
                    _streets[^1].LooseStart = _streets[^1].LooseEnd = false;
                    Open(Way.Lane, new List<P2> { p, q }, 1.8);
                    break;
                }
    }

    /// <summary>
    /// A town that has outgrown its first wall keeps the line of it: a street around the old middle,
    /// where the ditch was filled in. Lanes inside and outside it never quite match.
    /// </summary>
    private void LayOldWalls()
    {
        double[] at = !_walled ? Array.Empty<double>() : _place.Population switch { < 6000 => Array.Empty<double>(), < 40000 => new[] { 0.47 }, _ => new[] { 0.34, 0.66 } };
        foreach (double share in at)
        {
            int n = Math.Max(24, _rim.Count / 3);
            var line = new List<P2>();
            for (int k = 0; k <= n; k++)
            {
                double angle = 2 * Math.PI * k / n, r = 0;
                for (int j = -3; j <= 3; j++) r += _rim.At(angle + j * 0.09) / 7;
                P2 way = P2.Polar(angle, 1);
                line.Add(way * (r * share * (1 + 0.13 * Wander(way * _radius, _radius * 0.7, 60 + (int)(share * 10)))));
            }
            foreach (var part in Parts(line, p => Settled(p, 14) && _ways.Gap(p, 14, out int near, out _) > 13.9 | (near >= 0 && _streets[_ways[near].Owner].Way == Way.Road), 5))
                if (Shape.Length(part) > 90) Open(Way.Street, Shape.Simplify(part, 1.6), 3.1);
        }
    }

    /// <summary>
    /// Settles how high each street lies. One that runs into another comes to it at that one's level
    /// and stays there past the corner houses, so that two terraces never fight over a corner.
    /// </summary>
    private void Profile()
    {
        foreach (Street s in _streets)
        {
            if (s.Line.Count < 2) continue;
            double length = Shape.Length(s.Line);
            int n = Math.Max(2, (int)Math.Ceiling(length / 9) + 1);
            s.Stride = length / (n - 1);
            var level = new double[n];
            for (int i = 0; i < n; i++)
            {
                P2 p = Shape.Along(s.Line, i * s.Stride, out _);
                level[i] = _site.Design(p);
                if (s.Water is { } water) level[i] = Math.Clamp(level[i], water + 1.2, water + 2.6);
            }
            if (s.Way != Way.Road)
            {
                Meet(s.StartsOn, s.Line[0], false);
                Meet(s.EndsOn, s.Line[^1], true);
            }
            s.Levels = level;

            void Meet(int other, P2 corner, bool end)
            {
                if (other < 0 || _streets[other].Levels == null) return;
                double there = LevelOf(_streets[other], Where(_streets[other].Line, corner, out double off));
                if (off > 3) return;
                double flat = Math.Min(_streets[other].Half + 15, length * 0.45), ease = Math.Min(38, Math.Max(length - flat, 1));
                for (int i = 0; i < n; i++)
                {
                    double from = (end ? length - i * s.Stride : i * s.Stride) - flat;
                    double t = 1 - Math.Clamp(from / ease, 0, 1);
                    level[i] += (there - level[i]) * t;
                }
            }
        }
    }

    private static double LevelOf(Street s, double at)
    {
        double k = Math.Clamp(at / s.Stride, 0, s.Levels!.Length - 1.0001);
        int i = (int)k;
        return s.Levels[i] + (s.Levels[i + 1] - s.Levels[i]) * (k - i);
    }

    /// <summary>Ground of the town where a street could run.</summary>
    private bool Settled(P2 p, double fromWater)
        => _rim.Room(p) > (_walled ? 14 : 4) && _growth.Cost(p) <= _reach * 1.3 && !_site.Wet(p, fromWater) && !Taken(p, 6) && !Steep(p);

    /// <summary>Climb, in metres per metre, that nobody lays a street up or builds a house on.</summary>
    internal const double TooSteep = 0.40;

    private bool Steep(P2 p) => _site.Slope(p, design: false).Length > TooSteep;

    private bool Taken(P2 p, double margin)
    {
        foreach (Lot lot in _lots) if (lot.Box.Contains(p, margin)) return true;
        return false;
    }

    /// <summary>A back lane both ways from a point, until it meets something.</summary>
    private void Grow(P2 from, P2 way, double depth)
    {
        var joints = new List<(int Street, P2 At)>();
        way = Grain(from, way);
        var ahead = Run(from, way, depth, joints, out bool looseEnd);
        var back = Run(from, -way, depth, joints, out bool looseStart);
        back.Reverse();
        back.Add(from);
        back.AddRange(ahead);
        if (Shape.Length(back) < 46) return;
        double half = _rim.Out(from) < 0.55 ? 2.7 : 2.2;
        Street street = Open(Way.Street, Shape.Simplify(back, 1.4), half + 0.3 * Wander(from, 50, 4));
        street.LooseStart = looseStart;
        street.LooseEnd = looseEnd;
        foreach (var (other, at) in joints)
        {
            _streets[other].Joints.Add(at);
            street.Joints.Add(at);
            if ((at - street.Line[0]).Length < 0.1) street.StartsOn = other; else street.EndsOn = other;
        }
    }

    private List<P2> Run(P2 p, P2 way, double depth, List<(int, P2)> joints, out bool loose)
    {
        const double stride = 6;
        var line = new List<P2>();
        loose = true;
        for (int i = 0; i < 500; i++)
        {
            way = (way * 0.8 + Grain(p + way * (stride / 2), way)).Unit;
            P2 q = p + way * stride;
            if (_ways.Meets(p, q, out double t, out int met))
            {
                P2 at = P2.Lerp(p, q, t);
                line.Add(at);
                joints.Add((_ways[met].Owner, at));
                loose = false;
                return line;
            }
            if (!Settled(q, 9)) return line;
            double gap = _ways.Gap(q, depth * 0.55, out int near, out double along);
            if (near >= 0)
            {
                Lines.Piece other = _ways[near];
                if (Math.Abs((other.B - other.A).Unit.Dot(way)) > 0.8)
                {
                    // Two lanes closing on each other: the younger gives up and turns into the older.
                    P2 at = P2.Lerp(other.A, other.B, along);
                    line.Add(q);
                    if (!_site.Water.Meets(q, at, out _, out _))
                    {
                        line.Add(at);
                        joints.Add((other.Owner, at));
                        loose = false;
                    }
                    return line;
                }
            }
            line.Add(q);
            p = q;
        }
        return line;
    }

    /// <summary>Lanes across to the next street, at uneven intervals, on both sides.</summary>
    private void CrossFrom(Street street)
    {
        double length = Shape.Length(street.Line);
        foreach (int side in new[] { 1, -1 })
        {
            if (side > 0 ? !street.Left : !street.Right) continue;
            for (double s = 22 + 40 * _rng.NextDouble(); s < length - 16;)
            {
                P2 p = Shape.Along(street.Line, s, out P2 way);
                double apart = (_walled ? 78 + 46 * _rim.Out(p) : 105) * _rng.Range(0.8, 1.25);
                if (Cross(street, p, way.Left * side, apart)) s += apart; else s += 13;
            }
        }
    }

    private bool Cross(Street street, P2 p, P2 way, double apart, double half = 0, double most = 0)
    {
        double depth = BlockDepth(p), room = apart * 0.62;
        if (most == 0) most = _walled ? depth * 2.3 : 85;
        if (_crossings.Gap(p, room) < room) return false;
        const double stride = 5;
        P2 start = p;
        var line = new List<P2> { p };
        double gone = 0;
        int met = -1;
        while (gone < most)
        {
            P2 grain = Grain(p, way).Left;
            // Square across the grain, or with it if that is how this one set out.
            if (Math.Abs(grain.Dot(way)) < 0.7) grain = grain.Left;
            if (grain.Dot(way) < 0) grain = -grain;
            way = (way * 1.5 + grain).Unit;
            P2 q = p + way * stride;
            if (_ways.Meets(p, q, out double t, out int piece, gone < 9 ? street.Id : -1))
            {
                met = piece;
                p = P2.Lerp(p, q, t);
                line.Add(p);
                break;
            }
            if (!Settled(q, 6) || _crossings.Gap(q, room * 0.8) < room * 0.8) break;
            line.Add(q);
            p = q;
            gone += stride;
        }
        double length = Shape.Length(line);
        if (met < 0)
        {
            // A dead end is a yard with a few doors on it. Out in the country it is a way to the fields.
            if (_walled || length < 45) return false;
        }
        else
        {
            Lines.Piece other = _ways[met];
            if (length < 24 || Math.Abs((other.B - other.A).Unit.Cross(way)) < 0.55 || other.Owner == street.Id) return false;
        }
        if (half == 0) half = _rng.Range(1.5, 2.3);
        Street lane = Open(half < 1.4 ? Way.Alley : Way.Lane, Shape.Simplify(line, 1.2), half);
        _crossings.Add(lane.Line, half, lane.Id);
        lane.Joints.Add(start);
        lane.StartsOn = street.Id;
        street.Joints.Add(start);
        if (met >= 0)
        {
            lane.EndsOn = _ways[met].Owner;
            lane.Joints.Add(p);
            _streets[_ways[met].Owner].Joints.Add(p);
        }
        return true;
    }

    /// <summary>Cuts streets back to where something joins them, and strikes out those that lead nowhere.</summary>
    private void Prune()
    {
        bool changed = true;
        for (int round = 0; round < 3 && changed; round++)
        {
            changed = false;
            foreach (Street s in _streets)
            {
                if (s.Way != Way.Street || s.Line.Count < 2 || (!s.LooseStart && !s.LooseEnd)) continue;
                double length = Shape.Length(s.Line), from = length, to = 0;
                foreach (P2 j in s.Joints)
                {
                    double at = Where(s.Line, j, out double off);
                    if (off > 1.5) continue;
                    from = Math.Min(from, at);
                    to = Math.Max(to, at);
                }
                double spare = _walled ? 0 : 60;
                from = s.LooseStart ? Math.Max(0, from - spare) : 0;
                to = s.LooseEnd ? Math.Min(length, to + spare) : length;
                if (from < 1 && to > length - 1) continue;
                var line = to - from < 24 ? new List<P2>() : Between(s.Line, from, to);
                s.Line = s.Runs = line;
                if (from >= 1) s.StartsOn = -1;
                if (to <= length - 1) s.EndsOn = -1;
                s.LooseStart = s.LooseEnd = false;
                changed = true;
            }
        }
        _ways = new Lines(_site.Extent);
        foreach (Street s in _streets) if (s.Line.Count > 1) _ways.Add(s.Line, s.Half, s.Id);
    }

    private static double Where(List<P2> line, P2 p, out double off)
    {
        double s = 0, at = 0;
        off = double.MaxValue;
        for (int i = 1; i < line.Count; i++)
        {
            P2 q = Shape.Nearest(p, line[i - 1], line[i]);
            double d = (q - p).Length;
            if (d < off) { off = d; at = s + (q - line[i - 1]).Length; }
            s += (line[i] - line[i - 1]).Length;
        }
        return at;
    }

    private static List<P2> Between(List<P2> line, double from, double to)
    {
        var result = new List<P2> { Shape.Along(line, from, out _) };
        double s = 0;
        for (int i = 1; i < line.Count; i++)
        {
            s += (line[i] - line[i - 1]).Length;
            if (s > from + 0.5 && s < to - 0.5) result.Add(line[i]);
        }
        result.Add(Shape.Along(line, to, out _));
        return result;
    }

    // ---- The blocks between -----------------------------------------------------------------------

    /// <summary>Whether a block is kept free of houses, by its number in the raster.</summary>
    private readonly HashSet<int> _open = new();
    private Blocks? _blocks;

    /// <summary>
    /// Finds the blocks the streets have left, gives some to the parish churches, and leaves some
    /// near the wall to gardens: every walled town had ground in hand for a siege.
    /// </summary>
    private void TakeBlocks()
    {
        if (_place.Kind == PlaceKind.Hamlet) return;
        _blocks = new Blocks(_rim, _walled ? 4 : 0, _ways, _site, _lots, Math.Clamp(_radius / 260, 2, 4.5));
        foreach (Blocks.Block b in _blocks.Found)
            if (b.Area > 250 && b.Area < 60_000) _wards.Add(b.Outline);
        if (!_walled) return;
        // Before the churches: they take larger blocks, and there are more of those.
        OpenPlaces();

        int churches = _place.Population switch { < 5000 => 0, < 12000 => 1, _ => Math.Clamp(_place.Population / 6500, 2, 11) };
        var stands = new List<P2>();
        if (_church != null) stands.Add(_church.Box.Middle);
        double apart = 1.15 * _radius / Math.Sqrt(churches + 1);
        foreach (Blocks.Block b in _blocks.Found.OrderBy(b => Geo.Hash(_place.Seed, b.Number, 9)))
        {
            if (stands.Count > churches) break;
            if (b.Area is < 1500 or > 7000 || stands.Any(s => (s - b.Middle).Length < apart)) continue;
            var hull = Shape.Hull(b.Outline);
            if (Shape.Area(hull) > b.Area * 1.3 || !Shape.Inside(hull, b.Middle, 13) || _site.Slope(b.Middle).Length > 0.09) continue;
            P2 door = P2.Polar(Math.PI + _rng.Range(-0.5, 0.5), 1);
            bool small = Chance(0.35);
            var nave = BoxOf(small ? Structure.Chapel : Structure.Church, b.Middle, door);
            if (!_ways.Clear(nave, 3) || !Dry(nave, 6)) continue;
            stands.Add(b.Middle);
            _open.Add(b.Number);
            var yard = Shape.Inset(Shape.Fewer(hull, 8), 1.2);
            BuildChurch(new Lot(LotKind.Church, new Box2(b.Middle, door, nave.HalfWidth * 2 + 8, nave.HalfDepth * 2 + 8), yard), small ? Structure.Chapel : Structure.Church);
        }

        foreach (Blocks.Block b in _blocks.Found)
        {
            double far = _rim.Out(b.Middle);
            if (_open.Contains(b.Number) || b.Area is < 900 or > 13000 || far < 0.6 || Geo.Hash(_place.Seed, b.Number, 11) > 0.10 + 0.32 * (far - 0.6)) continue;
            _open.Add(b.Number);
            TillBlock(b);
        }
    }

    /// <summary>Lays a block out in strips of garden, orchard and paddock.</summary>
    private void TillBlock(Blocks.Block b)
    {
        var hull = Shape.Hull(b.Outline);
        if (Shape.Area(hull) > b.Area * 1.5) return;
        hull = Shape.Inset(Shape.Fewer(hull, 8), 1.0);
        P2 way = _climate == Climate.Hot ? P2.Polar(0.3, 1) : Grain(b.Middle, new P2(1, 0)).Left;
        double lo = hull.Min(p => way.Dot(p)), hi = hull.Max(p => way.Dot(p));
        for (double at = lo; at < hi - 4;)
        {
            double wide = Math.Min(_rng.Range(13, 30), hi - at);
            if (hi - at - wide < 9) wide = hi - at;
            var strip = Shape.Cut(Shape.Cut(hull, way * (at + 0.4), -way.Left), way * (at + wide - 0.4), way.Left);
            if (strip.Count >= 3)
            {
                double pick = _rng.NextDouble();
                Cover cover = _climate switch
                {
                    Climate.Hot => pick < 0.5 ? Cover.Orchard : pick < 0.8 ? Cover.Garden : Cover.Dirt,
                    Climate.Cold => pick < 0.55 ? Cover.Pasture : Cover.Garden,
                    _ => pick < 0.38 ? Cover.Orchard : pick < 0.78 ? Cover.Garden : Cover.Pasture
                };
                AddPatch(cover, Shape.Fewer(strip, 8), way.Left);
                if (at > lo) AddBoundary(_climate == Climate.Hot ? Structure.StoneWall : Structure.Hedge, Edge(hull, way, at, true), Edge(hull, way, at, false));
            }
            at += wide;
        }

        static P2 Edge(List<P2> ring, P2 way, double at, bool low)
        {
            P2 best = default;
            double most = double.MaxValue;
            for (int i = 0; i < ring.Count; i++)
            {
                P2 a = ring[i], c = ring[(i + 1) % ring.Count];
                double da = way.Dot(a) - at, dc = way.Dot(c) - at;
                if (da >= 0 == dc >= 0) continue;
                P2 p = P2.Lerp(a, c, da / (da - dc));
                double v = way.Left.Dot(p) * (low ? 1 : -1);
                if (v < most) { most = v; best = p; }
            }
            return best;
        }
    }
}
