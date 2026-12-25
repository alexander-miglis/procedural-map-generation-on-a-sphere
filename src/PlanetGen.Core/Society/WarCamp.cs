using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;

namespace PlanetGen.Core.Society.Warfare;

/// <summary>A place to be, the last step to it, and which way one looks there.</summary>
internal readonly record struct Spot(P2 At, P2 Via, double Facing)
{
    public Spot(P2 at, double facing) : this(at, at, facing) { }
}

/// <summary>
/// A camp laid out on its ground. Two rows of tents face each other over a street with the cooking fires
/// in it; in the middle is the captain's tent on a square of its own, with the standard before it. Stakes
/// stand toward the enemy, with a gap to sally out of. Wagons and horses are behind, and behind those the
/// ground where the company falls in and drills.
///
/// Its measures are metres to the right of the captain's square and ahead of it, toward the enemy.
/// </summary>
internal sealed class WarCamp
{
    public const double Width = 74, Depth = 67;
    /// <summary>How far ahead of the middle of the ground the square is, and how far behind the square they fall in.</summary>
    private const double Ahead = 13, Parade = -37.5;
    private const double Row = 6.5, First = 8.6, Next = 4.4, Seat = 2.45;

    public sealed record Tent(Box2 Box, double Right, bool FrontRow, P2 Before);

    private readonly WarSite _site;
    private readonly List<Box2> _solid = new();
    private readonly P2[] _node;
    private readonly double[] _far;               // from node to node, the shortest way
    private readonly short[] _next;
    private readonly Dictionary<(P2, P2), P2[]> _known = new();

    public List<Tent> Tents { get; } = new();
    public Tent Captains { get; }
    public List<P2> Fires { get; } = new();
    public List<(Structure What, P2 At, double Heading)> Stakes { get; } = new();
    public List<(Structure What, P2 At, double Heading)> Baggage { get; } = new();
    /// <summary>The end of the parade ground that the way to the road starts from, and the other end.</summary>
    public P2 Entry { get; }
    public P2 Far { get; }
    public WarSite Site => _site;

    public WarCamp(WarSite site, int men, P2 road)
    {
        _site = site;
        Captains = new Tent(new Box2(To(0, -9.6), site.Front, 7, 7), 0, false, To(0, -5.2));
        int tents = (Math.Max(0, men - 3) + 3) / 4;
        for (int i = 0; i < tents; i++)
        {
            double right = (First + Next * (i / 4)) * (i % 2 == 0 ? 1 : -1);
            bool front = i / 2 % 2 == 0;
            double row = front ? Row : -Row;
            Tents.Add(new Tent(new Box2(To(right, row), front ? -site.Front : site.Front, 3, 4), right, front, To(right, front ? Row - 2.7 : 2.7 - Row)));
        }
        double wing = Tents.Count == 0 ? First : Tents.Max(t => Math.Abs(t.Right)) + 1.5;
        Fires.Add(To(0, 1.2));
        for (double right = First + Next / 2; right < wing + 2.3; right += 2 * Next) { Fires.Add(To(right, 0)); Fires.Add(To(-right, 0)); }

        double heading = WarMap.Heading(site.Front);
        for (double right = 6.6; right < wing + 4; right += 4.2)
            for (int side = -1; side <= 1; side += 2) Stakes.Add((Structure.Stakes, To(right * side, 15.6 - 0.02 * right), heading));
        for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 2; k++) Stakes.Add((Structure.Stakes, To((wing + 5.2 + 0.5 * (1 - k)) * side, 11.4 - 4.3 * k), heading + side * (1.05 + 0.4 * k)));
        Baggage.Add((Structure.WarBanner, To(4.1, -4.6), heading));
        Baggage.Add((Structure.WeaponRack, To(9.6, 11.4), heading + Math.PI));
        if (men > 24) Baggage.Add((Structure.WeaponRack, To(-9.6, 11.4), heading + Math.PI));
        for (int k = 0; k < 1 + men / 25; k++) Baggage.Add((Structure.SupplyWagon, To(-5.5 - 3.6 * k, -17.4), heading));
        Baggage.Add((Structure.HorseLine, To(11.5, -17.2), heading));

        // Rows are gone round as a whole: nobody climbs over the guy ropes between two tents.
        foreach (var row in Tents.GroupBy(t => (t.FrontRow, t.Right > 0)))
        {
            double lo = row.Min(t => Math.Abs(t.Right)) - 1.5, hi = row.Max(t => Math.Abs(t.Right)) + 1.5, side = row.Key.Item2 ? 1 : -1;
            _solid.Add(new Box2(To((lo + hi) / 2 * side, row.Key.FrontRow ? Row : -Row), site.Front, hi - lo, 4).Grown(0.5));
        }
        _solid.Add(Captains.Box.Grown(0.5));
        foreach (P2 f in Fires) _solid.Add(new Box2(f, site.Front, 5.7, 5.7));
        foreach (var side in Stakes.Take(Stakes.Count - 4).GroupBy(s => (s.At - To(0, 0)).Dot(-site.Front.Left) > 0))
        {
            double lo = side.Min(s => Math.Abs((s.At - To(0, 0)).Dot(site.Front.Left))) - 2, hi = side.Max(s => Math.Abs((s.At - To(0, 0)).Dot(site.Front.Left))) + 2;
            _solid.Add(new Box2(To((lo + hi) / 2 * (side.Key ? 1 : -1), 15.4), site.Front, hi - lo, 1.6).Grown(0.4));
        }
        foreach (var s in Stakes.Skip(Stakes.Count - 4)) _solid.Add(new Box2(s.At, WarMap.Facing(s.Heading), 4, 1.6).Grown(0.4));
        foreach (var b in Baggage)
        {
            var (w, d) = Footprint.Of(b.What);
            _solid.Add(new Box2(b.At, WarMap.Facing(b.Heading), w, d).Grown(0.45));
        }

        _node = _solid.SelectMany(b => b.Grown(0.12).Corners()).Where(p => !_solid.Any(b => b.Contains(p, 0.05))).ToArray();
        int n = _node.Length;
        _far = new double[n * n];
        _next = new short[n * n];
        Array.Fill(_far, double.PositiveInfinity);
        for (int i = 0; i < n; i++)
        {
            _far[i * n + i] = 0;
            for (int j = i + 1; j < n; j++)
            {
                if (!Sees(_node[i], _node[j])) continue;
                _far[i * n + j] = _far[j * n + i] = (_node[i] - _node[j]).Length + 0.4;
                _next[i * n + j] = (short)j;
                _next[j * n + i] = (short)i;
            }
        }
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
            {
                double ik = _far[i * n + k];
                if (double.IsPositiveInfinity(ik)) continue;
                for (int j = 0; j < n; j++)
                    if (ik + _far[k * n + j] < _far[i * n + j]) { _far[i * n + j] = ik + _far[k * n + j]; _next[i * n + j] = _next[i * n + k]; }
            }

        (Entry, Far) = Ends(site, road);
    }

    /// <summary>The two ends of the parade ground, the one nearer the road first.</summary>
    public static (P2 Entry, P2 Far) Ends(WarSite site, P2 road)
    {
        P2 right = site.To(29, Parade + Ahead), left = site.To(-29, Parade + Ahead);
        return (right - road).Length < (left - road).Length ? (right, left) : (left, right);
    }

    /// <summary>What cannot be marched through: everything but the parade ground.</summary>
    public static Box2 QuartersOf(WarSite site) => new(site.To(0, -3.5 + Ahead), site.Front, Width - 4, 41);

    public P2 To(double right, double ahead) => _site.To(right, ahead + Ahead);
    public double Heading(double right, double ahead) => WarMap.Heading(_site.Way(right, ahead));

    private bool Sees(P2 a, P2 b)
    {
        foreach (Box2 box in _solid)
            if (!box.Contains(a, 0.02) && !box.Contains(b, 0.02) && box.DistanceTo(a, b) <= 0) return false;
        return true;
    }

    /// <summary>The way on foot from one spot to another, without the first and with the last.</summary>
    public List<P2> Walk(in Spot from, in Spot to)
    {
        var way = new List<P2>();
        if ((from.Via - from.At).Length > 0.05) way.Add(from.Via);
        way.AddRange(Between(from.Via, to.Via));
        if ((to.Via - to.At).Length > 0.05) way.Add(to.At);
        return way;
    }

    private P2[] Between(P2 a, P2 b)
    {
        if (_known.TryGetValue((a, b), out P2[]? way)) return way;
        if (Sees(a, b)) return _known[(a, b)] = new[] { b };
        int n = _node.Length, first = -1, last = -1;
        double best = double.PositiveInfinity;
        var ends = new List<(int, double)>();
        for (int j = 0; j < n; j++) if (Sees(_node[j], b)) ends.Add((j, (_node[j] - b).Length));
        for (int i = 0; i < n; i++)
        {
            double here = (_node[i] - a).Length;
            if (here >= best || !Sees(a, _node[i])) continue;
            foreach (var (j, rest) in ends)
                if (here + _far[i * n + j] + rest < best) (best, first, last) = (here + _far[i * n + j] + rest, i, j);
        }
        var path = new List<P2>();
        if (first >= 0) for (int i = first; ; i = _next[i * n + last]) { path.Add(_node[i]); if (i == last) break; }
        path.Add(b);
        return _known[(a, b)] = path.ToArray();
    }

    // ---------------------------------------------------------------- places in it

    /// <summary>Four to a tent, side by side with their feet to the door.</summary>
    public Spot Bed(int tent, int place)
    {
        Tent t = Tents[tent];
        double across = (place - 1.5) * 0.72;
        P2 front = t.Box.Front, side = t.Box.Side;
        return new Spot(t.Box.Middle + side * across - front * 0.5, t.Box.Middle + side * across + front * 2.7, WarMap.Heading(front));
    }

    public Spot CaptainsBed(int place)
    {
        Box2 b = Captains.Box;
        double across = (place - 1) * 1.9;
        return new Spot(b.Middle + b.Side * -across - b.Front * 1.2, b.Middle + b.Side * (-across * 0.4) + b.Front * 4.2, WarMap.Heading(b.Front));
    }

    public const int SeatsRound = 14;

    /// <summary>A seat on the ground about a fire.</summary>
    public Spot SeatAt(int fire, int seat)
    {
        double a = 2 * Math.PI * (seat + 0.25) / SeatsRound;
        P2 out_ = P2.Polar(a, 1);
        return new Spot(Fires[fire] + out_ * Seat, Fires[fire] + out_ * 3.15, WarMap.Heading(-out_));
    }

    /// <summary>
    /// Where the sentries stand, and the end of the beat each walks: the sally port, the flanks, the rear.
    /// The one who relieves stands a step beside the one who is relieved.
    /// </summary>
    public (Spot Spot, P2 Beat) Post(int post, bool relief)
    {
        double wing = Math.Max(20, Tents.Count == 0 ? 0 : Tents.Max(t => Math.Abs(t.Right)) + 8.5), aside = relief ? 0.55 : -0.55;
        var (right, ahead, beat) = (post % 6) switch
        {
            0 => (0.0, 17.8, (0.0, 0.0)),
            1 => (wing, -2.0, (0.0, -13.0)),
            2 => (-wing, -2.0, (0.0, -13.0)),
            3 => (0.0, -22.6, (14.0, 0.0)),
            4 => (18.5, 18.0, (10.0, 0.0)),
            _ => (-18.5, 18.0, (-10.0, 0.0))
        };
        P2 look = (post % 6) switch { 1 => _site.Way(1, 0), 2 => _site.Way(-1, 0), 3 => _site.Way(0, -1), _ => _site.Way(0, 1) };
        P2 at = To(right, ahead) + look.Left * aside, there = at + _site.Way(beat.Item1, beat.Item2);
        return (new Spot(at, WarMap.Heading(look)), there);
    }

    public IEnumerable<(Structure What, P2 At, double Heading)> Shelters()
    {
        foreach (Tent t in Tents) yield return (Structure.Tent, t.Box.Middle, WarMap.Heading(t.Box.Front));
        yield return (Structure.CommandTent, Captains.Box.Middle, WarMap.Heading(Captains.Box.Front));
    }
}
