using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The town wall: straight runs from tower to tower along the edge, a gatehouse wherever a road goes
/// through, and nothing where there is water, which does the job for free.
/// </summary>
internal sealed partial class TownDraft
{
    private sealed record Gate(P2 At, P2 Outward, double Level, Track Road, int Index);

    private readonly List<Gate> _gates = new();
    /// <summary>Roads that go through the wall so close beside another that a second gatehouse does not fit.</summary>
    private readonly List<P2> _gaps = new();
    /// <summary>The line of the wall: the edge of town, but out into the water where the town ends at a bank.</summary>
    private Rim _wall = null!;

    private void PlanWall()
    {
        if (!_walled) return;
        PartRoads();
        _wall = new Rim(_rim.Count);
        for (int k = 0; k < _rim.Count; k++)
        {
            _wall.Wet[k] = _rim.Wet[k];
            double into = 0;
            if (_rim.Wet[k])
            {
                P2 way = P2.Polar(_rim.Angle(k), 1), p = way * (_rim.Radius[k] + 1.5);
                double toMiddle = -_site.Water.Gap(p, 0.1);
                into = 1.5 + Math.Clamp(toMiddle, 1.5, 14);
                if (_site.Water.Gap(p, 0.1) >= 0) into = 14;                // the sea, or a lake
            }
            _wall.Radius[k] = _rim.Radius[k] + into;
        }

        var through = new List<Gate>();
        foreach (Track t in _tracks)
        {
            P2? before = null;
            for (int i = 1; i < t.Line.Count; i++)
            {
                double a = _wall.Room(t.Line[i - 1]), b = _wall.Room(t.Line[i]);
                if (a >= 0 == b >= 0) continue;
                // A road that winds along the wall has one gate, and the wall gives way to the bends.
                if (before is { } one && (one - t.Line[i]).Length < 150) continue;
                before = t.Line[i];
                P2 at = t.Line[i - 1];
                double lo = 0, hi = 1;
                for (int k = 0; k < 20; k++)
                {
                    double mid = (lo + hi) / 2;
                    if (_wall.Room(P2.Lerp(t.Line[i - 1], t.Line[i], mid)) >= 0 == a >= 0) lo = mid; else hi = mid;
                }
                at = P2.Lerp(t.Line[i - 1], t.Line[i], lo);
                P2 way = (t.Line[Math.Min(i + 1, t.Line.Count - 1)] - t.Line[Math.Max(i - 2, 0)]).Unit;
                if (way.Dot(at) < 0) way = -way;
                double level = t.Level[i - 1] + (t.Level[i] - t.Level[i - 1]) * lo;
                int index = i;
                // On a bridge: the gate stands at the near end of it. And where the road runs along
                // the wall, a little way back, if it comes out straighter there.
                bool Bad() => t.OffGround[index] || t.OffGround[index - 1] || _site.Wet(at, 9) || !Dry(BoxOf(Structure.Gatehouse, at, way), 0.5);
                bool Aslant() => way.Dot(at.Unit) < 0.55;
                var first = (at, way, level, index);
                bool bad = Bad();
                double nearest = Math.Max(_square.Box.Radius + 12, 0.3 * first.at.Length);
                while (index > 1 && at.Length > nearest && (Bad() || (Aslant() && (at - first.at).Length < 110))) Step(-1);
                if (!bad && Aslant()) (at, way, level, index) = first;
                if (Bad())
                {
                    // The bridge begins at the market. Then its gate stands at the far end.
                    (at, way, level, index) = first;
                    while (index + 2 < t.Line.Count && (at - first.at).Length < 320 && Bad()) Step(1);
                    if (Bad()) { _gaps.Add(first.at); continue; }
                }

                void Step(int by)
                {
                    index += by;
                    at = t.Line[index];
                    level = t.Level[index];
                    way = (t.Line[index + 1] - t.Line[index - 1]).Unit;
                    if (way.Dot(at) < 0) way = -way;
                }
                through.Add(new Gate(at, way, level, t, index));
            }
        }

        foreach (Gate g in through)
        {
            var house = BoxOf(Structure.Gatehouse, g.At, g.Outward);
            if (_gates.Any(o => (o.At - g.At).Length < 3.2)) continue;
            // Nobody hangs a gate where another road would run into its tower.
            if (_gates.Any(o => BoxOf(Structure.Gatehouse, o.At, o.Outward).Overlaps(house, -0.5)) || Pierced(house, g)) _gaps.Add(g.At);
            else _gates.Add(g);
        }
        BendToGates();
    }

    /// <summary>
    /// A gate at the near end of a bridge stands well inside the edge. Brings the wall in to it, and
    /// keeps it on the town's side of the road where that goes on at a slant.
    /// </summary>
    private void BendToGates()
    {
        const double ease = 95, along = 260;
        for (int k = 0; k < _wall.Count; k++)
        {
            P2 way = P2.Polar(_wall.Angle(k), 1);
            Gate? gate = null;
            double off = along;
            foreach (Gate g in _gates)
            {
                double d = Math.Abs(Turn(_wall.Angle(k) - g.At.Angle)) * g.At.Length;
                if (d < off) (gate, off) = (g, d);
            }
            if (gate == null) continue;
            double here = gate.At.Length, radius = here + (_wall.Radius[k] - here) * Geo.Smooth(14, ease, off);
            if (off > 3)
            {
                double clear = Math.Min(10, off / 2);
                List<P2> road = gate.Road.Line;
                for (int i = gate.Index; i > 0 && (road[i] - gate.At).Length < along; i--)
                    if (Shape.Cross(default, way * (here + along), i == gate.Index ? gate.At : road[i], road[i - 1], out double t, out _))
                        radius = Math.Max(radius, t * (here + along) + clear);
                for (int i = gate.Index; i < road.Count && (road[i] - gate.At).Length < along; i++)
                    if (Shape.Cross(default, way * (here + along), i == gate.Index ? gate.At : road[i - 1], road[i], out double t, out _))
                        radius = Math.Min(radius, t * (here + along) - clear);
            }
            _wall.Radius[k] = Math.Max(radius, 20);
            if (_wall.Radius[k] >= _rim.Radius[k]) continue;
            if (_wall.Radius[k] < _rim.Radius[k] - 8) _rim.Wet[k] = false;
            _rim.Radius[k] = _wall.Radius[k];
        }
    }

    /// <summary>Whether a road goes through a gatehouse anywhere but through its gate.</summary>
    private bool Pierced(Box2 house, Gate gate)
    {
        bool bad = false;
        _site.Roads.Visit(gate.At, house.Radius + 4, road =>
        {
            if (bad || house.DistanceTo(road.A, road.B) > road.HalfA + 0.2) return;
            // Within the passage, or beyond the house altogether.
            foreach (P2 p in new[] { road.A, P2.Lerp(road.A, road.B, 0.5), road.B })
                if (Math.Abs((p - gate.At).Dot(gate.Outward)) < house.HalfDepth + 1 && Math.Abs((p - gate.At).Dot(gate.Outward.Left)) > 3.4) bad = true;
        });
        return bad;
    }

    /// <summary>
    /// Where two roads would go through the wall side by side, moves the wall in or out to where
    /// they have joined, or have parted enough for a gate each.
    /// </summary>
    private void PartRoads()
    {
        const double together = 3.2, apart = 21;
        P2? Through(Track t, double angle, double scale)
        {
            for (int i = 1; i < t.Line.Count; i++)
            {
                P2 a = t.Line[i - 1], b = t.Line[i];
                double ra = _rim.At(a.Angle) * scale - a.Length, rb = _rim.At(b.Angle) * scale - b.Length;
                if (ra >= 0 && rb < 0 && Math.Abs(Turn(a.Angle - angle)) < 0.6) return P2.Lerp(a, b, ra / (ra - rb));
            }
            return null;
        }
        for (int i = 0; i < _tracks.Count; i++)
            for (int j = i + 1; j < _tracks.Count; j++)
            {
                if (_tracks[i].Road == _tracks[j].Road) continue;
                P2? first = null;
                for (int k = 0; k < _rim.Count && first == null; k++) first = Through(_tracks[i], _rim.Angle(k), 1);
                if (first is not { } a || Through(_tracks[j], a.Angle, 1) is not { } b) continue;
                double between = (a - b).Length, house = 7 / Math.Max(a.Length, 30);
                if (between > apart) continue;
                // How far apart they are on their way through a gatehouse; it has to be one road or two.
                double Spread(double scale)
                {
                    double most = 0;
                    for (int k = -1; k <= 1; k++)
                    {
                        if (Through(_tracks[i], a.Angle, scale + k * house) is not { } p || Through(_tracks[j], a.Angle, scale + k * house) is not { } q || _site.Wet(p, 20)) return double.NaN;
                        double d = (p - q).Length;
                        if (d > apart) return -1;
                        most = Math.Max(most, d);
                    }
                    return most;
                }
                for (int step = 0; step <= 14; step++)
                {
                    double found = 0;
                    foreach (int sign in new[] { -1, 1 })
                        if (Spread(1 + sign * step * 0.02) < together) { found = 1 + sign * step * 0.02; break; }
                    if (found == 0) continue;
                    if (step == 0 && between < 1) break;
                    double nearest = double.MaxValue, middle = found;
                    for (int k = -10; k <= 10; k++)
                        if (Spread(middle + k * 0.006) is var d && d < nearest - 0.05) (nearest, found) = (d, middle + k * 0.006);
                    double angle = ((a + b) * 0.5).Angle, wide = 30 / a.Length, ease = Math.Max(0.28, wide * 2);
                    for (int k = 0; k < _rim.Count; k++)
                        if (!_rim.Wet[k])
                            _rim.Radius[k] *= 1 + (found - 1) * (1 - Geo.Smooth(wide, wide + ease, Math.Abs(Turn(_rim.Angle(k) - angle))));
                    break;
                }
            }
    }

    /// <summary>An angle brought to between half a turn left and half a turn right.</summary>
    private static double Turn(double angle) => angle - 2 * Math.PI * Math.Round(angle / (2 * Math.PI));

    // ---- Building it ------------------------------------------------------------------------------

    private void BuildWall()
    {
        if (!_walled) return;
        bool palisade = _place.Population < 2600 || (_climate == Climate.Cold && _place.Population < 9000);
        Structure wall = palisade ? Structure.Palisade : Structure.CurtainWall;
        Structure tower = palisade ? Structure.Watchtower : Chance(0.5) ? Structure.RoundTower : Structure.SquareTower;

        foreach (Gate g in _gates)
        {
            var house = BoxOf(Structure.Gatehouse, g.At, g.Outward);
            Building b = Put(Structure.Gatehouse, house);
            b.Leveled = b.Keep = true;
            b.Level = g.Road.Road == OwnRoad ? _site.Design(g.At) : g.Level;
            Pad(house, 3, b.Level);
        }

        // Corners: both sides of every gate, and between them no more than the shape of the town needs.
        var corners = new List<(P2 At, bool Gate, P2 Outward)>();
        int n = _wall.Count;
        var gates = _gates.Where(g => Math.Abs(_wall.Room(g.At)) < 40).OrderBy(g => (g.At.Angle + 2 * Math.PI) % (2 * Math.PI)).ToList();
        var between = new List<(double From, double To)>();
        if (gates.Count == 0) between.Add((0, 2 * Math.PI));
        for (int i = 0; i < gates.Count; i++)
        {
            double from = (gates[i].At.Angle + 2 * Math.PI) % (2 * Math.PI), to = (gates[(i + 1) % gates.Count].At.Angle + 2 * Math.PI) % (2 * Math.PI);
            if (to <= from) to += 2 * Math.PI;
            between.Add((from, to));
        }
        for (int i = 0; i < between.Count; i++)
        {
            var (from, to) = between[i];
            var line = new List<P2>();
            if (gates.Count > 0) line.Add(Side(gates[i], true));
            double clear = gates.Count > 0 ? 17 : 0;
            for (int k = (int)Math.Ceiling(from / (2 * Math.PI) * n); 2 * Math.PI * k / n < to; k++)
            {
                P2 p = P2.Polar(2 * Math.PI * k / n, _wall.At(2 * Math.PI * k / n));
                if (gates.Count > 0 && ((p - gates[i].At).Length < clear || (p - gates[(i + 1) % gates.Count].At).Length < clear)) continue;
                line.Add(p);
            }
            if (gates.Count > 0) line.Add(Side(gates[(i + 1) % gates.Count], false)); else line.Add(line[0]);
            var bends = new List<int> { 0 };
            while (bends[^1] < line.Count - 1)
            {
                int a = bends[^1], best = a + 1;
                double most = _rng.Range(34, 60), loose = palisade ? 2.5 : 3.8;
                for (int b = a + 1; b < line.Count; b++)
                {
                    double run = (line[b] - line[a]).Length;
                    if (run > most) break;
                    double off = 0;
                    for (int c = a + 1; c < b; c++) off = Math.Max(off, Shape.Distance(line[c], line[a], line[b]));
                    if (off < loose || run < 25) best = b;
                }
                // Not a stub before the next gate.
                if (best < line.Count - 1 && (line[^1] - line[best]).Length < 16) best = line.Count - 1;
                bends.Add(best);
            }
            var runs = new List<Stretch>[bends.Count];
            for (int c = 1; c < bends.Count; c++) runs[c] = Runs(line[bends[c - 1]], line[bends[c]], wall);
            DropStrays(runs);
            for (int c = 1; c < bends.Count; c++)
            {
                P2 a = line[bends[c - 1]], b = line[bends[c]], outward = -(b - a).Unit.Left;
                Curtain(a, b, outward, wall, runs[c]);
                bool atGate = gates.Count > 0 && c == bends.Count - 1;
                if (atGate || !(runs[c].Any(r => r.ToEnd) || (c + 1 < bends.Count && runs[c + 1].Any(r => r.From <= 0)))) continue;
                bool ends = _gaps.Any(g => (g - b).Length < 14);
                if ((!palisade || (c & 1) == 0 || ends) && !Tower(b, (outward + b.Unit).Unit, tower) && ends) BankTower(b, (a - b).Unit, outward, tower);
            }
        }

        // The shoulder of a gatehouse: left of someone going out, or right.
        static P2 Side(Gate g, bool left) => g.At + g.Outward.Left * (left ? 7.0 : -7.0);
    }

    /// <summary>Where along a straight line wall can stand, and whether water or a road stops it at either end.</summary>
    private readonly record struct Stretch(double From, double To, bool CutBefore, bool CutAfter, bool ToEnd);

    private List<Stretch> Runs(P2 a, P2 b, Structure what)
    {
        var runs = new List<Stretch>();
        P2 way = (b - a).Unit;
        double length = (b - a).Length, from = -1;
        if (length < 0.6) return runs;
        bool castle = what == Structure.CurtainWall && _castle != null && _castle.Outline.Any(p => (p - a).Length < 1 || (p - b).Length < 1);
        const double stride = 1.5;
        int steps = Math.Max(1, (int)Math.Ceiling(length / stride));
        bool cutBefore = false;
        double thick = Footprint.Of(what, 1).Depth;
        // Where a road goes through without a gatehouse, two towers watch the opening.
        bool Way(P2 p) => _site.Roads.Gap(p, 2) < 1.4 && (_site.Roads.Gap(p, 2) < thick / 2 + 0.15 || _gaps.Any(g => (g - p).Length < 14)) && !_gates.Any(g => (g.At - p).Length < 7.5);
        for (int i = 0; i <= steps + 1; i++)
        {
            double s = Math.Min(length, i * length / steps);
            P2 p = a + way * s;
            bool wet = i <= steps && (Flooded(p) || Way(p)), good = i <= steps && !wet;
            if (good && !castle && _castle != null && Shape.Inside(_castle.Outline, p, 0.5)) good = false;
            if (good && from < 0) from = i > 0 && cutBefore ? Edge(s, s - length / steps) : s;
            if (good || from < 0) { cutBefore |= wet; continue; }
            double to = i > steps ? length : s - length / steps;
            if (wet) to = Edge(to, s);
            if (to - from > 0.8) runs.Add(new Stretch(from, to, cutBefore, wet, i > steps));
            from = -1;
            cutBefore = wet;
        }
        return runs;

        // Right up to the water, or to the road.
        double Edge(double dry, double wet)
        {
            for (int k = 0; k < 5; k++)
            {
                double mid = (dry + wet) / 2;
                P2 p = a + way * mid;
                if (Flooded(p) || Way(p)) wet = mid; else dry = mid;
            }
            return dry;
        }
    }

    /// <summary>
    /// Where the line of the wall runs along a shore it touches land here and there. Nobody builds
    /// thirty metres of wall on a sandbank, so lengths that hang on nothing are left out.
    /// </summary>
    private static void DropStrays(List<Stretch>[] runs)
    {
        var chain = new List<(int Side, Stretch Part)>();
        for (int c = 1; c < runs.Length; c++)
            foreach (Stretch r in runs[c].ToArray())
            {
                if (chain.Count == 0 && !r.CutBefore && (c == 1 || r.From > 0)) chain.Add((0, default));
                chain.Add((c, r));
                if (r.ToEnd && c + 1 < runs.Length && runs[c + 1].Count > 0 && runs[c + 1][0].From <= 0) continue;
                // Side 0 stands for a gate or a castle at the beginning.
                if ((r.CutAfter || (r.ToEnd && c + 1 < runs.Length)) && chain[0].Side > 0 && chain.Sum(k => k.Part.To - k.Part.From) < 55)
                    foreach (var (side, stray) in chain) runs[side].Remove(stray);
                chain.Clear();
            }
    }

    /// <summary>
    /// A straight run of wall. It steps down a slope in lengths, stops at water with a tower on the
    /// bank, and ends where it meets the castle.
    /// </summary>
    private void Curtain(P2 a, P2 b, P2 outward, Structure what, List<Stretch>? runs = null)
    {
        P2 way = (b - a).Unit;
        double thick = Footprint.Of(what, 1).Depth;
        foreach (Stretch r in runs ?? Runs(a, b, what)) Stand(r.From, r.To, r.CutBefore, r.CutAfter);

        void Stand(double s0, double s1, bool waterBefore, bool waterAfter)
        {
            P2 p = a + way * s0, q = a + way * s1;
            double lp = _site.Design(p), lq = _site.Design(q);
            // The strip has round ends. Drawn in at the water, they make no beach to walk round the wall on.
            double shy = Math.Min(4.5, (s1 - s0) / 3);
            AddTerrace(waterBefore ? p + way * shy : p, waterAfter ? q - way * shy : q, lp, lq, 4.5, 11);
            int parts = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(lp - lq) / 1.1, (s1 - s0) / 60)));
            parts = Math.Min(parts, Math.Max(1, (int)((s1 - s0) / 5)));
            for (int i = 0; i < parts; i++)
            {
                double u = s0 + (s1 - s0) * i / parts, v = s0 + (s1 - s0) * (i + 1) / parts;
                P2 mid = a + way * ((u + v) / 2);
                Put(what, new Box2(mid, outward, v - u, thick), v - u).Keep = true;
            }
            Structure tower = what == Structure.Palisade ? Structure.Watchtower : Structure.RoundTower;
            if (waterBefore) BankTower(p, way, outward, tower);
            if (waterAfter) BankTower(q, -way, outward, tower);
        }
    }

    private bool Flooded(P2 p) => _site.Water.Gap(p, 0.5) < 0.2 || _site.LakeGap(p, out _) < 0.2 || _site.Height(p) < 0.15
        // The grid does not know just where the sea begins, and the yard of a gate moves it.
        || (_site.Shore(p) && (_gates.Any(g => (g.At - p).Length < 26) ? _site.Finished(p, out _) : _site.Before(p)) < 0.15)
        || _locks.Any(l => l.Contains(p, 1.2));

    private void BankTower(P2 end, P2 back, P2 outward, Structure what)
    {
        for (double s = 4.5; s <= 24; s += 1.5)
        {
            var box = BoxOf(what, end + back * s, outward);
            if (!Dry(box, 0.4) || !_site.Roads.Clear(box, 0.3) || !ClearOfTowers(box)) continue;
            Put(what, box).Keep = true;
            return;
        }
    }

    private bool Tower(P2 at, P2 outward, Structure what)
    {
        var box = BoxOf(what, at, outward);
        if (!Dry(box, 0.4) || !_site.Roads.Clear(box, 0.3) || !ClearOfTowers(box)) return false;
        if (_castle != null && Shape.Inside(_castle.Outline, at, 3)) return false;
        Put(what, box).Keep = true;
        return true;
    }

    /// <summary>A tower may stand in a wall, but not in another tower or a gate.</summary>
    private bool ClearOfTowers(Box2 box)
        => !_locks.Any(l => l.Overlaps(box)) && !_buildings.Any(b => b.What is Structure.RoundTower or Structure.SquareTower or Structure.Gatehouse or Structure.Watchtower && b.Box.Overlaps(box, -1));
}
