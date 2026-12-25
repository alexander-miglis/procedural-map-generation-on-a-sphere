namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The edge of a town, as a distance from the square in every direction. Real walls are seldom so
/// bent that a straight line from the market would cross them twice, and this way what is inside is
/// never in doubt.
/// </summary>
internal sealed class Rim
{
    public readonly double[] Radius;
    /// <summary>Directions in which the town ends at water and not at a field.</summary>
    public readonly bool[] Wet;

    public Rim(int count)
    {
        Radius = new double[count];
        Wet = new bool[count];
    }

    public int Count => Radius.Length;
    public double Angle(int k) => 2 * Math.PI * k / Count;
    public P2 Point(int k) => P2.Polar(Angle(k), Radius[k]);

    /// <summary>The way out of town, square to the edge.</summary>
    public P2 Outward(int k)
    {
        P2 along = Point((k + 1) % Count) - Point((k + Count - 1) % Count);
        return -along.Unit.Left;
    }

    public double At(double angle)
    {
        double k = angle / (2 * Math.PI) * Count;
        k -= Math.Floor(k / Count) * Count;
        int i = (int)k % Count;
        return Radius[i] + (Radius[(i + 1) % Count] - Radius[i]) * (k - Math.Floor(k));
    }

    public int Toward(P2 p)
    {
        int k = (int)Math.Round(p.Angle / (2 * Math.PI) * Count);
        return (k % Count + Count) % Count;
    }

    /// <summary>How far in from the edge, metres; negative outside.</summary>
    public double Room(P2 p) => At(p.Angle) - p.Length;

    /// <summary>0 at the square, 1 at the edge.</summary>
    public double Out(P2 p) => p.Length / Math.Max(At(p.Angle), 1);

    public double Area
    {
        get
        {
            double sum = 0;
            for (int k = 0; k < Count; k++) sum += Radius[k] * Radius[(k + 1) % Count];
            return sum * Math.Sin(2 * Math.PI / Count) / 2;
        }
    }

    public P2[] Points() => Enumerable.Range(0, Count).Select(Point).ToArray();
}

/// <summary>
/// Lets a town grow over the ground until it is large enough: along the roads first, slowly uphill,
/// and across water only where there is a bridge.
/// </summary>
internal sealed class Growth
{
    private readonly Site _site;
    private readonly double[] _cost;
    private readonly double _step;

    /// <summary>Cost of reaching the outermost ground the town needs.</summary>
    public double Reach { get; private set; }

    /// <param name="site">The ground.</param>
    /// <param name="area">How much of it is wanted, square metres.</param>
    /// <param name="alongRoads">What going along a road costs, against 1 over open ground.</param>
    public Growth(Site site, double area, double alongRoads)
    {
        _site = site;
        _step = site.Step;
        int size = site.Size;
        _cost = new double[size * size];
        Array.Fill(_cost, double.PositiveInfinity);
        var done = new bool[size * size];
        var pace = new double[size * size];
        var road = new bool[size * size];

        // What a metre costs here; infinite where nobody can build.
        double Pace(int n)
        {
            if (pace[n] != 0) return pace[n];
            P2 p = site.NodeAt(n);
            double toRoad = site.Roads.Gap(p, 40);
            road[n] = toRoad < _step * 0.75;
            double h = site.Worked(n);
            if (!road[n] && (h < 0.9 || site.Natural(n) < 0.6 || site.Water.Gap(p, 5) < 4 || site.LakeGap(p, out _) < 4))
                return pace[n] = double.PositiveInfinity;
            double gx = site.Worked(n + 1) - site.Worked(n - 1), gy = site.Worked(n + size) - site.Worked(n - size);
            double slope = Math.Sqrt(gx * gx + gy * gy) / (2 * _step);
            // Above this it is a cliff, and only a road that has been cut into it goes on.
            if (!road[n] && slope > TownDraft.TooSteep * 1.15) return pace[n] = double.PositiveInfinity;
            double k = 1 + Math.Min(20, Math.Pow(slope / 0.13, 2));
            return pace[n] = k * (alongRoads + (1 - alongRoads) * Geo.Smooth(8, 40, toRoad));
        }

        int start = site.NodeNear(default);
        var queue = new PriorityQueue<int, double>();
        _cost[start] = 0;
        queue.Enqueue(start, 0);
        double seen = 0;
        while (queue.TryDequeue(out int n, out _))
        {
            if (done[n]) continue;
            done[n] = true;
            seen += _step * _step;
            if (seen <= area) Reach = _cost[n];
            // A little beyond, so that the edge can be drawn between points and not along them.
            else if (_cost[n] > Reach * 1.3 + 2 * _step) break;
            int x = n % size, y = n / size;
            if (x < 2 || y < 2 || x > size - 3 || y > size - 3) continue;
            double here = Pace(n);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int m = n + dy * size + dx;
                    if (m == n || done[m]) continue;
                    double there = Pace(m);
                    if (double.IsInfinity(there)) continue;
                    double cost = _cost[n] + _step * Math.Sqrt(dx * dx + dy * dy) * (Math.Min(here, 1e3) + there) / 2;
                    if (cost >= _cost[m]) continue;
                    if (!(road[n] && road[m]) && site.Water.Meets(site.NodeAt(n), site.NodeAt(m), out _, out _)) continue;
                    _cost[m] = cost;
                    queue.Enqueue(m, cost);
                }
        }
    }

    public double Cost(P2 p) => _cost[_site.NodeNear(p)];

    /// <summary>Draws the edge around the ground reached for no more than a cost.</summary>
    /// <param name="reach">The cost.</param>
    /// <param name="count">In how many directions.</param>
    /// <param name="toWater">A town this close to a shore goes all the way down to it, metres.</param>
    /// <param name="most">How far from the square it may get at all, metres.</param>
    public Rim Trace(double reach, int count, double toWater, double most)
    {
        var rim = new Rim(count);
        double stride = _step / 2;
        for (int k = 0; k < count; k++)
        {
            P2 way = P2.Polar(rim.Angle(k), 1);
            double last = 0, lastCost = 0, wetFrom = -1, wetTo = 0, lostAt = -1, grace = Math.Max(toWater, 3 * _step);
            for (double r = stride; r < Math.Min(most, _site.Extent - 2 * _step); r += stride)
            {
                P2 p = way * r;
                bool wet = _site.Wet(p);
                if (!wet && _site.Water.Meets(way * (r - stride), p, out double t, out _))
                {
                    if (wetFrom < 0) wetFrom = r - stride + t * stride;
                    wetTo = r - stride + t * stride;
                }
                if (wet)
                {
                    if (wetFrom < 0) wetFrom = r;
                    wetTo = r;
                    // Nothing is this wide but the sea and a lake.
                    if (r - wetFrom > 260) break;
                    continue;
                }
                double cost = Cost(p);
                if (cost <= reach)
                {
                    last = r;
                    lastCost = cost;
                    wetFrom = lostAt = -1;
                }
                else if (wetFrom >= 0)
                {
                    if (r - wetTo > 2.5 * _step) break;
                }
                else
                {
                    if (lostAt < 0) lostAt = r;
                    if (r - lostAt > grace) break;
                }
            }
            if (wetFrom >= 0 && wetFrom - last < grace + _step)
            {
                rim.Wet[k] = true;
                rim.Radius[k] = Shore(way, Math.Max(0, wetFrom - 1.5 * stride), wetFrom + stride);
            }
            else rim.Radius[k] = last + stride * Math.Clamp((reach - lastCost) / (stride * 1.5), 0, 1);
        }
        Ease(rim);
        Straighten(rim, reach);
        return rim;
    }

    /// <summary>Where water starts between a dry point and a wet one.</summary>
    private double Shore(P2 way, double dry, double wet)
    {
        for (int i = 0; i < 9; i++)
        {
            double r = (dry + wet) / 2;
            P2 p = way * r;
            bool water = _site.Water.Gap(p, 0.01) < 0 || _site.LakeGap(p, out _) < 0;
            if (!water)
            {
                double h = _site.Finished(p, out _);
                water = h <= 0;
            }
            if (water) wet = r; else dry = r;
        }
        return dry;
    }

    /// <summary>
    /// Fills the hollows part of the way: wall is dear, and nobody builds two sides where one will
    /// do. Then rounds what points are left.
    /// </summary>
    private void Straighten(Rim rim, double reach)
    {
        int n = rim.Count;
        var hull = Shape.Hull(rim.Points());
        for (int k = 0; k < n; k++)
        {
            if (rim.Wet[k] || rim.Wet[(k + 1) % n] || rim.Wet[(k + n - 1) % n]) continue;
            P2 way = P2.Polar(rim.Angle(k), 1);
            double most = rim.Radius[k];
            for (int i = 0; i < hull.Count; i++)
                if (Shape.Cross(default, way * 1e5, hull[i], hull[(i + 1) % hull.Count], out double t, out _)) most = Math.Max(most, t * 1e5);
            double wanted = rim.Radius[k] + 0.6 * (most - rim.Radius[k]), r = rim.Radius[k];
            while (r + _step / 2 < wanted && Cost(way * (r + _step / 2)) < reach * 1.29 + _step && !_site.Wet(way * (r + _step), 12)) r += _step / 2;
            rim.Radius[k] = r;
        }
        int reachOut = Math.Max(1, (int)Math.Round(55 / (2 * Math.PI * Math.Sqrt(rim.Area / Math.PI) / n)));
        for (int pass = 0; pass < 2; pass++)
        {
            var old = (double[])rim.Radius.Clone();
            for (int k = 0; k < n; k++)
            {
                if (rim.Wet[k]) continue;
                double sum = 0, weight = 0;
                for (int d = -reachOut; d <= reachOut; d++)
                {
                    int j = ((k + d) % n + n) % n;
                    // The bank is where it is; it says nothing about the field beside it.
                    if (rim.Wet[j]) continue;
                    double w = reachOut + 1 - Math.Abs(d);
                    sum += old[j] * w;
                    weight += w;
                }
                rim.Radius[k] = sum / weight;
            }
        }
    }

    /// <summary>Takes the corners off, but keeps the edge on the bank where it is on one.</summary>
    private void Ease(Rim rim)
    {
        int n = rim.Count;
        double turn = 2 * Math.PI / n;
        for (int pass = 0; pass < 6; pass++)
        {
            var old = (double[])rim.Radius.Clone();
            for (int k = 0; k < n; k++)
            {
                int a = (k + n - 1) % n, b = (k + 1) % n;
                double soft = 0.25 * old[a] + 0.5 * old[k] + 0.25 * old[b];
                rim.Radius[k] = rim.Wet[k] ? Math.Min(old[k], Math.Max(soft, old[k] - 2)) : soft;
            }
        }
        // No spikes: a wall may run away from the square at some angle and not straight out.
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 2 * n; i++)
            {
                int k = pass == 0 ? i % n : (2 * n - 1 - i) % n, from = pass == 0 ? (k + n - 1) % n : (k + 1) % n;
                double most = rim.Radius[from] * (1 + 1.6 * turn) + 0.5;
                if (rim.Radius[k] <= most) continue;
                rim.Radius[k] = most;
                rim.Wet[k] = false;
            }
    }
}
