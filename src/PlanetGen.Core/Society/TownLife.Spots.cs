using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>Where there is something to do, or room to stand.</summary>
public sealed partial class TownLife
{
    private sealed record Counter(Spot Keeper, Spot[] Buyers, int Building);

    private Spot?[] _doors = [], _fronts = [];
    private readonly List<Counter> _stalls = new();
    private readonly List<Spot[]> _wells = new();
    private readonly List<Spot> _benches = new(), _shelters = new(), _begging = new(), _quays = new();
    private readonly List<(Spot A, Spot B)> _gates = new();
    private readonly List<(double X, double Y, Spot[] At)> _fields = new();
    private readonly ConcurrentDictionary<(int, int), Spot> _stands = new();
    private Spot? _pillory, _gaol;

    /// <summary>A place in front of a building: metres to its left and ahead of its middle, as it faces, and the way to look from there.</summary>
    private Spot By(int building, double left, double ahead, double turn, string name, bool indoors = false)
    {
        Placement p = _buildings[building];
        var (x, y) = _frame.ToLocal(p.At);
        double s = Math.Sin(p.Heading), c = Math.Cos(p.Heading);
        x += s * ahead - c * left;
        y += c * ahead + s * left;
        return new Spot { X = x, Y = y, Heading = p.Heading + turn, Indoors = indoors, Node = _ways.Nearest(x, y, 70).Node, Building = building, Name = name };
    }

    private static string Called(Structure what) => what switch
    {
        Structure.Smithy => "the smithy", Structure.Inn => "the inn", Structure.Warehouse => "the warehouse", Structure.Windmill or Structure.Watermill => "the mill",
        Structure.Church => "the church", Structure.Chapel => "the chapel", Structure.Cathedral => "the cathedral", Structure.MarketHall => "the market hall",
        Structure.Guildhall => "the guildhall", Structure.TownHall => "the town hall", Structure.Palace => "the palace", Structure.College => "the college",
        Structure.Abbey => "the abbey", Structure.Keep => "the castle", Structure.Barn => "the barn", Structure.Lighthouse => "the lighthouse",
        Structure.Gatehouse => "the gate", Structure.BellTower => "the bell tower", _ => "home"
    };

    private static bool IsHouse(Structure what) => what is Structure.Cottage or Structure.TownHouse or Structure.TerracedHouse or Structure.MerchantHouse
        or Structure.Longhouse or Structure.PlasterHouse or Structure.Farmhouse;

    private static bool HasDoor(Structure what) => IsHouse(what) || what is Structure.Barn or Structure.Smithy or Structure.Inn or Structure.Warehouse
        or Structure.Windmill or Structure.Watermill or Structure.Church or Structure.Chapel or Structure.Cathedral or Structure.MarketHall or Structure.Guildhall
        or Structure.TownHall or Structure.Palace or Structure.College or Structure.Abbey or Structure.BellTower or Structure.Keep or Structure.Lighthouse;

    private void FindSpots(IReadOnlyList<Patch> fields)
    {
        int n = _buildings.Count;
        _doors = new Spot?[n];
        _fronts = new Spot?[n];
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            Placement p = _buildings[i];
            if (!HasDoor(p.What)) return;
            double front = Footprint.Of(p.What, p.Length).Depth / 2;
            _doors[i] = By(i, 0, front + 0.2, Math.PI, Called(p.What), indoors: true);
            // To one side of the door, back to the wall or bent over something that stands against it.
            _fronts[i] = By(i, 1.5 + 0.5 * H(i, 1), front + 1.3, (H(i, 2) - 0.5) * 1.6, Called(p.What));
        });
        for (int i = 0; i < n; i++)
        {
            Placement p = _buildings[i];
            var (width, depth) = Footprint.Of(p.What, p.Length);
            switch (p.What)
            {
                case Structure.MarketStall:
                    _stalls.Add(new Counter(By(i, 0, -0.4, 0, "the market"),
                                            Enumerable.Range(-1, 3).Select(k => By(i, k * 0.9, 1.75 + 0.3 * H(i, 3, k), Math.PI, "the market")).ToArray(), i));
                    break;
                case Structure.Well:
                    _wells.Add([By(i, 1.6, 0.3, Math.PI / 2, "the well"), By(i, -1.6, -0.3, -Math.PI / 2, "the well")]);
                    break;
                case Structure.Fountain:
                    _wells.Add(Enumerable.Range(0, 6).Select(k => k * Math.PI / 3).Select(a => By(i, 6.1 * Math.Sin(a), 6.1 * Math.Cos(a), Math.PI - a, "the fountain")).ToArray());
                    break;
                case Structure.Bench:
                    // They sit half a metre into the model, so that their weight is over the seat.
                    _benches.Add(By(i, 0.5, 0.05, 0.12, "the bench"));
                    _benches.Add(By(i, -0.5, 0.05, -0.12, "the bench"));
                    break;
                case Structure.LeanTo:
                    _shelters.Add(By(i, 0.4, 0.1, 0, "a lean-to"));
                    break;
                case Structure.Pillory:
                    _pillory = By(i, 0, 0.25, 0, "the pillory");
                    break;
                case Structure.Gatehouse:
                    _gates.Add((By(i, 3.1, depth / 2 + 0.9, 0.2, "the gate"), By(i, -3.1, depth / 2 + 0.9, -0.2, "the gate")));
                    _begging.Add(By(i, 5.4, -depth / 2 - 1.2, Math.PI + 0.5, "the gate"));
                    break;
                case Structure.Church or Structure.Cathedral or Structure.Chapel or Structure.Abbey:
                    _begging.Add(By(i, 2.8, depth / 2 + 1.1, 0.3, Called(p.What)));
                    if (p.What == Structure.Cathedral) _begging.Add(By(i, -3.6, depth / 2 + 1.3, -0.3, Called(p.What)));
                    break;
                case Structure.Inn or Structure.MarketHall or Structure.Guildhall:
                    _begging.Add(By(i, -width / 2 - 0.8, depth / 2 + 0.3, -0.4, Called(p.What)));
                    break;
                case Structure.Quay or Structure.Jetty:
                {
                    // A quay is made to measure along the water, a jetty out into it.
                    double along = p.What == Structure.Quay ? p.Length : width, deep = p.What == Structure.Quay ? depth : p.Length;
                    int room = Math.Clamp((int)(p.Length / 14), 1, 5);
                    for (int k = 0; k < room; k++)
                        _quays.Add(p.What == Structure.Quay
                            ? By(i, along * ((k + 0.5) / room - 0.5), deep / 2 - 0.9, (H(i, 4, k) - 0.5) * 1.2, "the quay")
                            : By(i, (k % 2 * 2 - 1) * (width / 2 - 0.6), deep * ((k + 0.8) / (room + 0.6) - 0.5), (k % 2 * 2 - 1) * -Math.PI / 2, "the jetty"));
                    break;
                }
            }
        }

        // Those with nowhere to sleep find a corner out of the wind.
        for (int i = 0; i < n && _shelters.Count < 60; i++)
            if (_buildings[i].What is Structure.Warehouse or Structure.Barn or Structure.Church or Structure.MarketHall)
            {
                var (width, depth) = Footprint.Of(_buildings[i].What);
                _shelters.Add(By(i, width / 2 + 0.8, depth * 0.1, Math.PI / 2, "a corner by " + Called(_buildings[i].What)));
            }

        // In rows across the town, there and back, so that the next in the list is the next along the street.
        static (int, double) Row(Spot s) => ((int)Math.Floor(s.Y / 160), ((int)Math.Floor(s.Y / 160) & 1) == 0 ? s.X : -s.X);
        _begging.Sort((a, b) => Row(a).CompareTo(Row(b)));
        _shelters.Sort((a, b) => Row(a).CompareTo(Row(b)));

        int key = 0;
        foreach (Patch f in fields)
        {
            key++;
            if (f.Cover is not (Cover.Wheat or Cover.Barley or Cover.Stubble or Cover.Ploughed or Cover.Beans or Cover.Flax or Cover.Rice or Cover.Vineyard or Cover.Orchard or Cover.Garden or Cover.Meadow)) continue;
            var corners = f.Corners.Select(_frame.ToLocal).ToArray();
            double mx = corners.Average(q => q.X), my = corners.Average(q => q.Y);
            string name = f.Cover switch { Cover.Vineyard => "the vineyard", Cover.Orchard => "the orchard", Cover.Garden => "the garden", Cover.Meadow => "the meadow", _ => "the fields" };
            var at = new Spot[4];
            for (int k = 0; k < at.Length; k++)
            {
                // Somewhere in it, working along the rows.
                var (cx, cy) = corners[(k * corners.Length / at.Length + (int)(H(key, 5) * 8)) % corners.Length];
                double u = 0.25 + 0.4 * H(key, 6, k), x = mx + (cx - mx) * u, y = my + (cy - my) * u;
                at[k] = new Spot { X = x, Y = y, Heading = f.Heading + (H(key, 7, k) < 0.5 ? 0 : Math.PI), Node = _ways.Nearest(x, y, 260).Node, Name = name };
            }
            _fields.Add((mx, my, at));
        }

        int gaol = First(Structure.Keep) ?? First(Structure.TownHall) ?? First(Structure.Guildhall) ?? -1;
        if (gaol >= 0)
        {
            Spot door = _doors[gaol]!;
            _gaol = new Spot { X = door.X, Y = door.Y, Heading = door.Heading, Node = door.Node, Building = gaol, Indoors = true, Name = "the gaol" };
        }

        int? First(Structure what)
        {
            for (int i = 0; i < n; i++) if (_buildings[i].What == what) return i;
            return null;
        }
    }

    /// <summary>
    /// A place on a way: 0 somewhere on it, 1 and 2 for a pair side by side, and from 3 up for rounds of
    /// three people facing one another at the edge of it, <see cref="Rounds"/> of them about the same point.
    /// </summary>
    private Spot On(int node, int which) => _stands.GetOrAdd((node, which), k =>
    {
        var (x, y) = _ways.Local(k.Item1);
        double half = _ways.HalfWidth(k.Item1), turn = H(k.Item1, 11) * 2 * Math.PI, heading = turn;
        if (which is 1 or 2)
        {
            double side = which == 1 ? 0.45 : -0.45;
            x += Math.Cos(turn) * side;
            y -= Math.Sin(turn) * side;
        }
        else if (which >= 3)
        {
            int seat = (which - 3) % 3, round = (which - 3) / 3;
            double aside = Math.Max(half - 0.9, 0.7) * (round == 0 ? 0.4 : 1.25), way = turn + round * 2 * Math.PI / (Rounds - 1);
            double a = turn + round + seat * 2 * Math.PI / 3 + (H(k.Item1, 12, which) - 0.5) * 0.5;
            x += Math.Sin(way) * aside * 1.3 + Math.Sin(a) * 0.62;
            y += Math.Cos(way) * aside * 1.3 + Math.Cos(a) * 0.62;
            heading = a + Math.PI;
        }
        else
        {
            double r = half * 0.7 * H(k.Item1, 13);
            x += Math.Sin(turn) * r;
            y += Math.Cos(turn) * r;
        }
        return new Spot { X = x, Y = y, Heading = heading, Node = k.Item1, Name = Place.Kind == PlaceKind.Farm ? "the yard" : half > 2.2 ? "the square" : "the street" };
    });

    private const int Rounds = 6;

    /// <summary>The place in the round that somebody has wherever their circle meets.</summary>
    private static int Among(Citizen c) => 3 + (Math.Max(c.Circle, 0) % Rounds) * 3 + (c.Circle < 0 ? c.Index % 3 : c.Seat);

    /// <summary>A place of one's own near another, up to so many metres off.</summary>
    private Spot Near(Spot of, long who, double meters)
    {
        double a = H(who, 14) * 2 * Math.PI, r = meters * Math.Sqrt(H(who, 15));
        return new Spot { X = of.X + Math.Sin(a) * r, Y = of.Y + Math.Cos(a) * r, Heading = of.Heading, Indoors = of.Indoors, Node = of.Node, Building = of.Building, Name = of.Name };
    }

    /// <summary>Some point of the ways about so far from somewhere, or -1.</summary>
    private int Around(double x, double y, double meters, long who, long what, long which)
    {
        for (int tries = 0; tries < 4; tries++)
        {
            double a = H(who, what, which * 8 + tries) * 2 * Math.PI, r = meters * (0.35 + 0.65 * H(who, what + 1000, which * 8 + tries));
            var (node, _) = _ways.Nearest(x + Math.Sin(a) * r, y + Math.Cos(a) * r, 24);
            if (node >= 0) return node;
        }
        return _ways.Nearest(x, y, 70).Node;
    }

    /// <summary>About how far it is on foot, metres; infinite if one cannot get there.</summary>
    private double OnFoot(Spot a, Spot b)
    {
        double straight = Between(a, b);
        if (straight <= 16 || a.Node == b.Node) return straight;
        return Math.Max(straight * 1.08, _ways.Estimate(a.Node, b.Node) * 1.04);
    }

    private static double Between(Spot a, Spot b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
