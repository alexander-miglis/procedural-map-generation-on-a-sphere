using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society.Warfare;

#pragma warning disable CS1573 // what needs no explaining gets none

/// <summary>Level open ground picked out for a camp, a drill or a fight.</summary>
/// <param name="Middle">Its middle.</param>
/// <param name="Front">The way the enemy is, or the road runs.</param>
/// <param name="Box">All of it.</param>
/// <param name="At">Metres along the road from the square, of the point beside it.</param>
/// <param name="Off">How far from the road its middle is.</param>
/// <param name="Wild">Whether trees have to be cleared for it.</param>
internal sealed record WarSite(P2 Middle, P2 Front, Box2 Box, double At, double Off, bool Wild)
{
    /// <summary>A point of it: metres to the right of somebody looking to the front, and ahead of the middle.</summary>
    public P2 To(double right, double ahead) => Middle - Front.Left * right + Front * ahead;
    /// <summary>A direction of it, the same way.</summary>
    public P2 Way(double right, double ahead) => Front * ahead - Front.Left * right;
}

/// <summary>A road out of a town: through which gate it goes, who lives by it, where it leads.</summary>
internal sealed class WarRoad
{
    private readonly WarMap _map;
    private readonly List<P2> _line = new();      // the crown of the road, from the square outward
    private readonly List<double> _at = new();
    private readonly double _half;

    public int Number { get; }
    /// <summary>The town at the other end.</summary>
    public Settlement Leads { get; }
    public string Name => $"the {Leads.Name} road";
    /// <summary>Metres along it at which it goes through the wall, and how much of it is known.</summary>
    public double Gate { get; }
    public double Length => _at.Count == 0 ? 0 : _at[^1];
    /// <summary>The soldiers' door, near the gate, and the metres along the road at which it opens.</summary>
    public P2 Door { get; }
    public double DoorAt { get; }

    public WarRoad(WarMap map, Route route, Civilization.Civilization people)
    {
        _map = map;
        Number = route.Id;
        bool outward = route.From == map.Town.Id;
        Leads = people.Settlements[outward ? route.To : route.From];
        var pieces = map.Carriageways.Where(c => c.Road == route.Id).OrderBy(c => outward ? c.Stretch : -c.Stretch).ToList();
        _half = RoadNetwork.HalfWidthOf(route.Grade);
        int last = 0;
        foreach (Carriageway c in pieces)
        {
            if (_line.Count > 0 && Math.Abs(c.Stretch - last) != 1) break;
            if (_line.Count == 0 && outward && c.Stretch != 0) break;
            last = c.Stretch;
            IEnumerable<Vec3> points = outward ? c.Points : c.Points.Reverse();
            // Nobody marches onto a ferry.
            Vec3[] ferries = c.Ferries.SelectMany(f => new[] { f.A, f.B }).ToArray();
            bool ends = false;
            foreach (Vec3 q in points)
            {
                if (ferries.Any(f => Geo.Meters(f, q) < 1)) { ends = true; break; }
                P2 p = map.Local(q);
                if (_line.Count > 0 && (p - _line[^1]).Length < 0.5) continue;
                _at.Add(_line.Count == 0 ? 0 : _at[^1] + (p - _line[^1]).Length);
                _line.Add(p);
            }
            if (ends) break;
        }
        if (_line.Count < 20 || _line[0].Length > 400) { _line.Clear(); _at.Clear(); return; }

        // The last gatehouse it goes through; without one, the last it is inside.
        for (int i = 0; i < _line.Count; i++) if (map.InTown(_line[i])) Gate = _at[i];
        double best = -1;
        foreach (Placement g in map.Plan.Buildings)
        {
            if (g.What != Structure.Gatehouse) continue;
            double s = Nearest(map.Local(g.At), out double off);
            if (off < 5 && s > best) best = s;
        }
        if (best > 0) Gate = best;
        (Door, DoorAt) = FindDoor();
    }

    public P2 Look(double s, out P2 ahead)
    {
        int i = _at.BinarySearch(Math.Clamp(s, 0, Length));
        i = Math.Clamp(i < 0 ? ~i : i, 1, _at.Count - 1);
        P2 a = _line[i - 1], b = _line[i];
        ahead = (_line[Math.Min(i + 1, _line.Count - 1)] - _line[Math.Max(i - 2, 0)]).Unit;
        return P2.Lerp(a, b, Math.Clamp((s - _at[i - 1]) / (_at[i] - _at[i - 1]), 0, 1));
    }

    public double Nearest(P2 p, out double off)
    {
        off = double.MaxValue;
        double at = 0;
        for (int i = 1; i < _line.Count; i++)
        {
            P2 q = Shape.Nearest(p, _line[i - 1], _line[i]);
            double d = (q - p).Length;
            if (d < off) (off, at) = (d, _at[i - 1] + (q - _line[i - 1]).Length);
        }
        return at;
    }

    /// <summary>
    /// The part between two places, for a column that keeps to the right of the crown, and to the middle
    /// where it goes through the gate.
    /// </summary>
    public List<P2> March(double from, double to)
    {
        var result = new List<P2>();
        int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(to - from) / 8));
        double aside = Math.Max(0.1, _half - 0.95);
        for (int i = 0; i <= n; i++)
        {
            double s = from + (to - from) * i / n;
            P2 p = Look(s, out P2 ahead);
            if (to < from) ahead = -ahead;
            result.Add(p - ahead.Left * (aside * Geo.Smooth(9, 26, Math.Abs(s - Gate))));
        }
        return result;
    }

    /// <summary>
    /// A house by the road, some way inside the gate, that the garrison lodges in: a keep before an inn,
    /// an inn before somebody's home.
    /// </summary>
    private (P2, double) FindDoor()
    {
        double most = double.MinValue, at = Math.Max(20, Gate - 60);
        P2 found = Look(at, out P2 ahead) - ahead.Left * (_half + 1.5);
        foreach (Placement b in _map.Plan.Buildings)
        {
            double rank = b.What switch
            {
                Structure.Keep => 6, Structure.Guildhall => 4, Structure.Inn => 3.5, Structure.Warehouse => 3, Structure.MerchantHouse => 2.4,
                Structure.TownHouse or Structure.PlasterHouse or Structure.Longhouse or Structure.TerracedHouse => 1.6, Structure.Cottage => 1, _ => 0
            };
            if (rank == 0) continue;
            P2 middle = _map.Local(b.At);
            P2 front = WarMap.Facing(b.Heading), door = middle + front * (Footprint.Of(b.What).Depth / 2 + 0.35);
            if ((door - found).Length > 260) continue;
            double s = Nearest(door, out double off);
            if (off < _half + 0.7 || off > _half + 14 || s > Gate - 34 || s < Math.Max(30, Gate - 190)) continue;
            P2 onRoad = Look(s, out _);
            if ((onRoad - door).Unit.Dot(front) < 0.6 || !_map.Clear(door + front * 1.2, onRoad)) continue;
            double score = rank - Math.Abs(Gate - 75 - s) / 45 - off / 12;
            if (score > most) (most, found, at) = (score, door, s);
        }
        return (found, at);
    }

    /// <summary>
    /// Looks along a stretch of the road for ground to put something down on: level, dry, not under crops,
    /// and best of all already open.
    /// </summary>
    /// <param name="from">Metres along the road from the square.</param>
    /// <param name="to">The same.</param>
    /// <param name="ideal">Where it would be best.</param>
    /// <param name="width">Metres across the front.</param>
    /// <param name="depth">Metres from back to front.</param>
    /// <param name="offs">How far from the road the middle may be.</param>
    /// <param name="front">1 to face away from the town, -1 to face it.</param>
    /// <param name="steepest">How much it may fall, metres a metre.</param>
    /// <param name="wild">Whether trees may be felled for it.</param>
    /// <param name="but">What else the middle has to satisfy.</param>
    public WarSite? Find(double from, double to, double ideal, double width, double depth, ReadOnlySpan<double> offs, int front, double steepest, bool wild, Func<P2, bool>? but = null)
    {
        var found = new List<(double Score, WarSite Site)>();
        to = Math.Min(to, Length - 40);
        for (double s = from; s <= to; s += 32)
        {
            P2 on = Look(s, out P2 ahead);
            for (int side = -1; side <= 1; side += 2)
                foreach (double off in offs)
                {
                    P2 middle = on + ahead.Left * (off * side);
                    Cover here = _map.CoverAt(middle, out double rows);
                    if (here == Cover.Wild != wild || !WarMap.Open(here) && !wild || but != null && !but(middle)) continue;
                    // With the road, or squared up with the field it is in.
                    double road = WarMap.Heading(ahead * front), field = rows + Math.PI / 2 * Math.Round((road - rows) / (Math.PI / 2));
                    for (int k = 0; k < (wild ? 1 : 2); k++)
                    {
                        P2 way = WarMap.Facing(k == 0 ? road : field);
                        var box = new Box2(middle, way, width, depth);
                        if (!_map.Free(box, 3)) continue;
                        int open = 0, bare = 0;
                        for (int i = 0; i < 25; i++)
                        {
                            Cover c = _map.CoverAt(box.At((i % 5 - 2) * 0.47 * width, (i / 5 - 2) * 0.47 * depth), out _);
                            if (WarMap.Open(c)) open++;
                            else if (c != Cover.Wild) bare++;
                        }
                        if (wild ? bare > 2 : open < 18) continue;
                        double score = open / 25.0 - Math.Abs(s - ideal) / 1400 - off / 700 + 0.05 * Geo.Hash((long)(s * 7), side, (long)off);
                        found.Add((score, new WarSite(middle, way, box, s, off, open < 24)));
                    }
                }
        }
        // Whether it is level takes longest to find out, so that is asked last and of the best alone; and
        // where it is too steep it is no use asking again a few steps on.
        var steep = new List<P2>();
        foreach (var (_, site) in found.OrderByDescending(f => f.Score))
        {
            if (steep.Count > 48) break;
            if (steep.Any(p => (p - site.Middle).Length < 30)) continue;
            if (_map.Slope(site.Box, out double lowest, out double rough) < steepest && lowest > 1.5 && rough < 0.022 * depth + 0.4) return site;
            steep.Add(site.Middle);
        }
        return null;
    }

    /// <summary>A way from a point in the country to the road, ending on it; and metres along it there.</summary>
    /// <param name="wanted">Where on the road it had best come out.</param>
    public List<P2>? ToRoad(P2 from, double wanted, out double at, Box2? around = null)
    {
        at = 0;
        P2 aim = Look(wanted, out _);
        double margin = 150;
        // The road's own stretch near here, so that asking whether a point is on it is quick.
        double lo = wanted - 260, hi = wanted + 260;
        var way = _map.Way(from, p =>
        {
            if (_map.RoadGap(p, 1.5) > -0.6) return -1;
            double s = Nearest(p, out double off);
            return off < _half && s > lo && s < hi ? 1 : -1;
        }, margin + (aim - from).Length, null, around);
        if (way == null) return null;
        at = Nearest(way[^1], out _);
        return way;
    }
}
