namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// Levelling. Each straight run of street gets a terrace as wide as the houses along it, flat from
/// side to side and rising with the street, so that a hillside comes out as a town of steps: every
/// row stands level and looks over the roofs of the one below.
/// </summary>
internal sealed partial class TownDraft
{
    /// <summary>What a terrace leaves of the unevenness of the ground, metres up and down.</summary>
    private const double Roughness = 0.06;

    /// <summary>
    /// A flat yard under something, at a level given or at the one the ground has there. In the second case
    /// it is left undug where that would take a quarry.
    /// </summary>
    private void Pad(in Box2 box, double margin, double? level = null, double reach = 11)
    {
        double h = level ?? _site.Design(box.Middle);
        // A church is worth more digging than a cottage.
        if (level == null && _site.Dug(box.Middle, h) > MostDug + Math.Max(box.HalfWidth, box.HalfDepth) * 0.2) return;
        // A strip has round ends. Lay it along the long side and let it run as far as the corners.
        bool deep = box.HalfDepth > box.HalfWidth;
        P2 way = deep ? box.Front : box.Side;
        double half = Math.Min(box.HalfWidth, box.HalfDepth) + margin, length = Math.Max(box.HalfWidth, box.HalfDepth);
        P2 a = box.Middle - way * length, b = box.Middle + way * length;
        // Beside a road at another height a steeper bank will do, before the yard has to shrink.
        foreach (double share in new[] { 1, 0.6, 0.35 })
            if (AddTerrace(a, b, h, h, half, reach * share, narrower: false)) return;
        AddTerrace(a, b, h, h, half, reach);
    }

    /// <summary>
    /// Levels a strip. The roads were made to run at a level of their own, and no terrace may bury or
    /// undermine one: it is narrowed until it does not, or left out.
    /// </summary>
    private bool AddTerrace(P2 a, P2 b, double levelA, double levelB, double half, double reach, bool narrower = true)
    {
        for (int attempt = 0; attempt < (narrower ? 6 : 1) && half > 2.5; attempt++, half *= 0.78, reach = Math.Max(6, reach * 0.8))
        {
            var strip = new Earthwork(EarthworkKind.Terrace, _site.World(a), _site.World(b), levelA, levelB, half, half, Roughness, reach);
            bool harms = false;
            _site.Roads.Visit((a + b) * 0.5, (b - a).Length / 2 + half + reach, road =>
            {
                if (harms || double.IsNaN(road.LevelA)) return;
                P2 middle = (road.A + road.B) * 0.5;
                if (Shape.Distance(middle, a, b) > half + reach + 2 || !strip.Limits(_site.World(middle), out double lowest, out double highest, out _)) return;
                double level = (road.LevelA + road.LevelB) / 2;
                harms = lowest > level + 0.05 || highest < level - 0.05;
            });
            if (harms) continue;
            _terraces.Add(strip);
            _site.Dig(strip);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Whether levelling a strip would take a quarry or a bastion. What stands to be built there is
    /// left out in the end: people build elsewhere.
    /// </summary>
    private bool TooDeep(P2 a, P2 b, double levelA, double levelB, double half)
    {
        P2 across = (b - a).Unit.Left * (half * 0.8);
        int deep = 0;
        for (int i = 0; i <= 2; i++)
            for (int side = -1; side <= 1; side++)
            {
                double dug = _site.Dug(P2.Lerp(a, b, i / 2.0) + across * side, levelA + (levelB - levelA) * i / 2.0);
                // One corner in a gully is no reason to leave a whole row out.
                if (dug > MostDug * 1.5 || (dug > MostDug && ++deep > 2)) return true;
            }
        return false;
    }

    /// <summary>Cut or fill that is still worth a house, metres.</summary>
    private const double MostDug = 5.5;

    private sealed class Frontage
    {
        public double From = double.MaxValue, To = double.MinValue, Left, Right;
    }

    /// <summary>Lays a terrace along every run of street that somebody has built on.</summary>
    private void Terrace()
    {
        var rows = new SortedDictionary<(int Street, int Run), Frontage>();
        foreach (Building b in _buildings)
        {
            if (b.Street < 0 || b.Gone) continue;
            if (b.Flat is { } flat) { Pad(b.Box, 0.6, flat, 6); continue; }
            if (!rows.TryGetValue((b.Street, b.Run), out var row)) rows[(b.Street, b.Run)] = row = new Frontage();
            var runs = _streets[b.Street].Runs;
            P2 a = runs[b.Run], way = (runs[b.Run + 1] - a).Unit;
            double s = way.Dot(b.Box.Middle - a), back = b.Setback + 2 * b.Box.HalfDepth + 1;
            row.From = Math.Min(row.From, s - b.Box.HalfWidth);
            row.To = Math.Max(row.To, s + b.Box.HalfWidth);
            if (b.OnLeft) row.Left = Math.Max(row.Left, back); else row.Right = Math.Max(row.Right, back);
        }

        foreach (var ((id, run), row) in rows)
        {
            Street street = _streets[id];
            P2 a = street.Runs[run], way = (street.Runs[run + 1] - a).Unit, across = way.Left;
            bool road = street.Way == Way.Road;
            double kerb = street.Half + (street.Way == Way.Bank ? 4 : 0.6);
            double left = Math.Max(row.Left, kerb), right = Math.Max(row.Right, kerb);
            double aside = (left - right) / 2, half = (left + right) / 2;

            // As few strips as follow the lie of the street.
            double before = 0;
            for (int i = 1; i <= run; i++) before += (street.Runs[i] - street.Runs[i - 1]).Length;
            int stations = Math.Max(1, (int)Math.Ceiling((row.To - row.From) / 9));
            var level = new List<P2>();
            for (int i = 0; i <= stations; i++)
            {
                double s = row.From + (row.To - row.From) * i / stations;
                level.Add(new P2(s, LevelOf(street, before + s)));
            }
            var steps = Shape.Simplify(level.Select(p => new P2(p.X, p.Y * 20)).ToList(), road ? 1.2 : 4);
            for (int i = 1; i < steps.Count; i++)
            {
                P2 from = a + way * steps[i - 1].X, to = a + way * steps[i].X;
                double levelA = steps[i - 1].Y / 20, levelB = steps[i].Y / 20;
                if (!TooDeep(from + across * aside, to + across * aside, levelA, levelB, half)
                    && AddTerrace(from + across * aside, to + across * aside, levelA, levelB, half, 12, narrower: false)) continue;
                // Another road runs close by at another height. Then each side of the street sees to itself.
                bool any = false;
                foreach (var (back, sign) in new[] { (row.Left, 1), (row.Right, -1) })
                {
                    if (back <= kerb) continue;
                    double wide = (back - street.Half) / 2;
                    P2 off = across * (sign * (street.Half + wide));
                    if (TooDeep(from + off, to + off, levelA, levelB, wide)) { any = true; continue; }
                    for (double reach = 9; reach >= 3; reach -= 3)
                        if (AddTerrace(from + off, to + off, levelA, levelB, wide, reach, narrower: false)) { any = true; break; }
                }
                if (!any) AddTerrace(from + across * aside, to + across * aside, levelA, levelB, half, 12);
            }
        }
    }

    /// <summary>Sets everything on the ground as it has become, and takes away what does not stand well.</summary>
    private void Level()
    {
        // The few that a town cannot do without get a flat of their own, dug into the slope, before
        // anything else is measured.
        foreach (Building b in _buildings)
        {
            if (b.What is not (Structure.MarketHall or Structure.Guildhall or Structure.Inn or Structure.Well or Structure.Warehouse or Structure.Church or Structure.Chapel or Structure.Cathedral
                or Structure.TownHall or Structure.Palace or Structure.College or Structure.Abbey or Structure.BellTower
                or Structure.CourtyardHouse) && !b.What.Serves() || b.Leveled || b.Gone) continue;
            double lowest = double.MaxValue, highest = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                double h = _site.Finished(b.Box.Corner(i), out _);
                lowest = Math.Min(lowest, h);
                highest = Math.Max(highest, h);
            }
            if (highest - lowest is > 0.6 and < 4) Pad(b.Box, 0.3, lowest);
        }
        foreach (Building b in _buildings)
        {
            if (b.Leveled || b.Gone) continue;
            double level = _site.Finished(b.Box.Middle, out double water);
            double lowest = level, highest = level;
            for (int i = 0; i < 8; i++)
            {
                // Corners, and the middles of the sides.
                P2 c = i < 4 ? b.Box.Corner(i) : (b.Box.Corner(i) + b.Box.Corner(i + 1)) * 0.5;
                _site.Bounds(c, out double low, out double high);
                if (high - low > 0.35)
                {
                    // Under no terrace: it lies as it lies.
                    low = high = _site.Finished(c, out double wet);
                    water = Math.Max(water, wet);
                }
                lowest = Math.Min(lowest, low);
                highest = Math.Max(highest, high);
            }
            b.Level = level;
            if (!b.Keep && _site.Dug(b.Box.Middle, level, strict: true) > MostDug + 0.5) b.Gone = true;
            if (!b.Keep && (highest - lowest > 0.78 || level < 0.5 || !double.IsNegativeInfinity(water))) b.Gone = true;
            if (highest - lowest > 1.5 && b.What is (Structure.Church or Structure.Chapel)) b.Gone = true;
        }
    }
}
