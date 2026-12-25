using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// What a town shows off with. A market town has a cross or a statue on its square, a city a town hall
/// and a castle or something as good, and the more people there are the more of it: palace, abbey,
/// college, belfry, a triumphal arch, parks, and monuments on squares of their own.
///
/// The large ones take their plots before there are streets, or there would be none left of that size.
/// </summary>
internal sealed partial class TownDraft
{
    private sealed record Grand(Structure What, Lot Lot, Box2 House);

    private readonly List<Grand> _grand = new();
    private readonly List<Lot> _parks = new();
    /// <summary>Luck of its own, so that a new statue does not move every house in town.</summary>
    private readonly Rng _pride;
    private readonly Dictionary<Structure, int> _monuments = new();

    /// <summary>How many monuments the place can pay for.</summary>
    private int Monuments => _place.Population < 1500 ? 1 : Math.Min(13, 1 + _place.Population / 5500);

    private bool Lucky(double chance, int which) => Geo.Hash(_place.Seed, which, 907) < chance;

    // ---- Plots ------------------------------------------------------------------------------------

    /// <summary>The town hall and the belfry look out on the market, so they choose before the church does.</summary>
    private void PlanMarketFront()
    {
        int people = _place.Population;
        if (people >= 2500 && !Fronting(Structure.TownHall) && _walled)
            Plot(Structure.TownHall, LotKind.Grand, 38, 42, 0.12, 7);
        if (_place.Kind == PlaceKind.Capital || (people >= 14000 && Lucky(0.5, 3))) Fronting(Structure.BellTower);
    }

    private void PlanGrand()
    {
        if (!_walled) return;
        int people = _place.Population;
        bool capital = _place.Kind == PlaceKind.Capital, city = _place.Kind >= PlaceKind.City;
        // Whoever has no castle has something else to be proud of.
        bool palace = capital || people >= 22000 || (city && _castle == null && people >= 12000);
        bool abbey = capital || people >= 7000 || (city && _castle == null && !palace) || (people >= 4500 && Lucky(0.4, 1));
        bool college = capital || people >= 18000;
        int parks = people >= 48000 ? 3 : people >= 26000 ? 2 : people >= 9000 ? 1 : 0;

        if (palace) Plot(Structure.Palace, LotKind.Grand, 62, 92, 0.34, 15);
        for (int i = 0; i < parks; i++)
        {
            double wide = _pride.Range(54, 74) + Math.Min(42, people / 2000.0), deep = wide * _pride.Range(1.1, 1.5);
            // Smaller, where there is no room for a large one.
            for (int k = 0; k < 3 && Plot(null, LotKind.Park, wide, deep, 0.34 + 0.16 * i, 0) == null; k++) (wide, deep) = (wide * 0.8, deep * 0.8);
        }
        if (abbey) Plot(Structure.Abbey, LotKind.Grand, 62, 74, 0.62, 3);
        if (college) Plot(Structure.College, LotKind.Grand, 46, 50, 0.45, 2);
    }

    /// <summary>A place in the row around the square, front to the market.</summary>
    private bool Fronting(Structure what)
    {
        var (width, depth) = Footprint.Of(what);
        double best = double.MaxValue;
        Box2 found = default;
        Box2 square = _square.Box;
        for (int side = 0; side < 4; side++)
        {
            P2 outward = (side & 1) == 0 ? square.Side : square.Front, along = outward.Left;
            if (side > 1) outward = -outward;
            double half = (side & 1) == 0 ? square.HalfDepth : square.HalfWidth, off = (side & 1) == 0 ? square.HalfWidth : square.HalfDepth;
            for (double t = -half - width * 0.2; t <= half + width * 0.2; t += 3)
            {
                P2 foot = square.Middle + along * t + outward * (off * 0.9 + depth / 2);
                var box = new Box2(foot, -outward, width, depth);
                // The square is as crooked as it was drawn: move back until it lets go.
                int step = 0;
                while (step < 24 && InLot(box, 0.2)) box = new Box2(foot + outward * (++step * 0.6), -outward, width, depth);
                if (step == 24) continue;
                box = new Box2(box.Middle + outward * 0.5, -outward, width, depth);
                double low = double.MaxValue, high = double.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    double h = _site.Height(box.Corner(i));
                    (low, high) = (Math.Min(low, h), Math.Max(high, h));
                }
                double score = Math.Abs(t) * 0.25 + 4 * (high - low) + 0.4 * step + 9 * Geo.Hash(_place.Seed, side, (int)what);
                if (score >= best || high - low > 6 || _rim.Room(box.Middle) < box.Radius + 14 || !_site.Roads.Clear(box, 2.6) || !Dry(box, 10)) continue;
                best = score;
                found = box;
            }
        }
        if (best == double.MaxValue) return false;
        Box2 plot = found.Grown(0.5);
        var lot = new Lot(LotKind.Grand, plot, plot.Corners().ToList());
        _lots.Add(lot);
        _grand.Add(new Grand(what, lot, found));
        _flats.Add((found.Middle, found.HalfDepth, 26));
        return true;
    }

    /// <summary>A plot for something large that wants room around it.</summary>
    /// <param name="what">What is to stand there, or null for a park.</param>
    /// <param name="kind">What the plot counts as.</param>
    /// <param name="width">Metres along its front.</param>
    /// <param name="depth">Metres away from it.</param>
    /// <param name="wanted">How far out it would like to be: 0 the square, 1 the wall.</param>
    /// <param name="forecourt">Metres of open ground before the door; the rest is garden, at the back.</param>
    private Lot? Plot(Structure? what, LotKind kind, double width, double depth, double wanted, double forecourt)
    {
        double best = double.MaxValue, radius = Math.Sqrt(width * width + depth * depth) / 2;
        Box2 found = default;
        double from = Math.Max(_square.Box.HalfWidth, _square.Box.HalfDepth) * 0.8 + Math.Min(width, depth) / 2, step = Math.Max(13, _radius / 22);
        for (double ring = from; ring < _radius * 1.35; ring += step)
        {
            int around = Math.Clamp((int)(2 * Math.PI * ring / 26), 12, 40);
            double shift = _pride.NextDouble();
            for (int i = 0; i < around; i++)
            {
                P2 at = P2.Polar(2 * Math.PI * (i + shift) / around, ring);
                if (_rim.Room(at) < radius * 0.8 + 15) continue;
                double slope = _site.Slope(at, design: false).Length;
                double score = 700 * slope + 90 * Math.Abs(_rim.Out(at) - wanted) + 14 * Geo.Hash(_place.Seed, i, (long)ring);
                if (score >= best || slope > 0.16) continue;
                // It looks towards the market, give or take what the neighbours allowed.
                P2 front = P2.Polar((-at).Angle + 0.5 * (Geo.Hash(_place.Seed, i, 77) - 0.5), 1);
                var box = new Box2(at, front, width, depth);
                if (InLot(box, 9) || !_site.Roads.Clear(box, 9) || !Dry(box, 14)) continue;
                bool good = true;
                for (int k = 0; k < 4 && good; k++) good = _rim.Room(box.Corner(k)) > 15 && _growth.Cost(box.Corner(k)) < _reach * 1.25;
                if (!good) continue;
                best = score;
                found = box;
            }
        }
        if (best == double.MaxValue) return null;
        var lot = new Lot(kind, found, Outlined(found, kind == LotKind.Park ? 0.05 : 0.015));
        _lots.Add(lot);
        _flats.Add((found.Middle, Math.Min(width, depth) * 0.45, 45));
        if (what is { } house)
        {
            var (_, deep) = Footprint.Of(house);
            _grand.Add(new Grand(house, lot, BoxOf(house, found.At(0, found.HalfDepth - forecourt - deep / 2), found.Front)));
        }
        else _parks.Add(lot);
        return lot;
    }

    /// <summary>The outline of a plot, a little out of true, without disturbing anybody else's luck.</summary>
    private List<P2> Outlined(in Box2 box, double much)
    {
        var points = new List<P2>();
        for (int i = 0; i < 4; i++)
        {
            P2 c = box.Corner(i) - box.Middle;
            points.Add(box.Middle + c * (1 - much + _pride.Range(-much, much)));
        }
        return Shape.Hull(points);
    }

    // ---- Building ---------------------------------------------------------------------------------

    private void BuildGrand()
    {
        foreach (Grand g in _grand)
        {
            Box2 plot = g.Lot.Box;
            Building house = Put(g.What, g.House);
            house.Keep = true;
            Pad(g.House, g.What is Structure.TownHall or Structure.BellTower ? 0.8 : 3);
            if (plot.HalfDepth - g.House.HalfDepth < 3) continue;

            // Open ground before the door, in stone; behind the house the garden, and a wall around that.
            double door = (g.House.Middle - plot.Middle).Dot(plot.Front) + g.House.HalfDepth, back = door - 2 * g.House.HalfDepth;
            double side = plot.HalfWidth * 0.97, front = plot.HalfDepth * 0.97;
            AddPatch(_place.Population > 9000 ? Cover.Flagstones : Cover.Cobbles, Slab(plot, -side, side, back + 2, front), plot.Front);
            if (front - door > 11)
                Monument(plot.At(0, (front + door) / 2), plot.Front, g.What == Structure.Palace ? [Structure.RiderStatue, Structure.Statue, Structure.Column] : [Structure.Statue, Structure.WaysideCross]);
            if (back + front < 7) continue;
            Garden(plot, side, -front, back, g.What == Structure.Palace);
        }
        foreach (Lot park in _parks) LayPark(park);
        BuildArch();
    }

    /// <summary>A walled garden behind a great house: lawn, a gravel walk around it and one through the middle.</summary>
    private void Garden(in Box2 plot, double side, double from, double to, bool show)
    {
        AddPatch(show ? Cover.Park : Cover.Garden, Slab(plot, -side, side, from, to), plot.Front);
        AddBoundary(Structure.StoneWall, plot.At(-side, to + 1), plot.At(-side, from));
        AddBoundary(Structure.StoneWall, plot.At(-side, from), plot.At(side, from));
        AddBoundary(Structure.StoneWall, plot.At(side, from), plot.At(side, to + 1));
        if (to - from < 14) return;
        P2 middle = plot.At(0, (from + to) / 2);
        Walk(1.1, plot.At(0, to), plot.At(0, from + 2.5));
        Walk(1.1, plot.At(-side + 2.5, (from + to) / 2), plot.At(side - 2.5, (from + to) / 2));
        if (show) Monument(middle, plot.Front, [Structure.Fountain], extra: true);
        else if (Free(BoxOf(Structure.Well, middle, plot.Front))) Put(Structure.Well, BoxOf(Structure.Well, middle, plot.Front));
    }

    /// <summary>
    /// A green for the townspeople: old trees on a lawn, walks between the gates, and where they meet
    /// something to look at.
    /// </summary>
    private void LayPark(Lot lot)
    {
        Box2 box = lot.Box;
        var ring = Shape.Inset(lot.Outline, 0.6);
        AddPatch(Cover.Park, ring, box.Front);
        // A gate in the middle of each side, and from every gate a walk that bends a little on its way.
        P2 middle = box.At(_pride.Range(-0.12, 0.12) * box.HalfWidth, _pride.Range(-0.12, 0.12) * box.HalfDepth);
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], b = ring[(i + 1) % ring.Count], gate = P2.Lerp(a, b, _pride.Range(0.38, 0.62)), way = (b - a).Unit;
            AddBoundary(Structure.Hedge, a, gate - way * 2.2);
            AddBoundary(Structure.Hedge, gate + way * 2.2, b);
            P2 half = (gate + middle) * 0.5 + (gate - middle).Left * _pride.Range(-0.12, 0.12);
            var line = new List<P2>();
            for (int k = 0; k <= 8; k++)
            {
                double t = k / 8.0;
                line.Add(gate * ((1 - t) * (1 - t)) + half * (2 * t * (1 - t)) + middle * (t * t));
            }
            Walk(1.4, line.ToArray());
        }
        var round = Enumerable.Range(0, 17).Select(k => middle + P2.Polar(2 * Math.PI * k / 16, 8.5)).ToArray();
        Walk(1.6, round);
        Monument(middle, box.Front, [Structure.Fountain, Structure.Statue, Structure.Obelisk, Structure.Column, Structure.RiderStatue], extra: true);

        // A pavilion on the lawn, out of the way of the walks.
        for (int i = 0; i < 24; i++)
        {
            P2 at = box.At(_pride.Range(-0.7, 0.7) * box.HalfWidth, _pride.Range(-0.7, 0.7) * box.HalfDepth);
            var house = BoxOf(Structure.Pavilion, at, (middle - at).Unit);
            if ((at - middle).Length < 17 || !Shape.Inside(ring, at, 8) || !Free(house, -2) || _walks.Any(w => house.DistanceTo(w.A, w.B) < 2.2)) continue;
            Put(Structure.Pavilion, house).Keep = true;
            Pad(house, 1);
            break;
        }
    }

    private readonly List<(P2 A, P2 B)> _walks = new();

    private void Walk(double half, params P2[] line)
    {
        _lanes.Add(new Lane(World(line), half, Cover.Gravel));
        for (int i = 1; i < line.Length; i++) _walks.Add((line[i - 1], line[i]));
    }

    private static P2[] Slab(in Box2 box, double left, double right, double from, double to)
        => [box.At(left, to), box.At(right, to), box.At(right, from), box.At(left, from)];

    /// <summary>Across the main street, on the way in, where it runs straight and lies on the ground.</summary>
    private void BuildArch()
    {
        if (_place.Kind != PlaceKind.Capital && !(_place.Population >= 18000 && Lucky(0.55, 5))) return;
        var (width, depth) = Footprint.Of(Structure.TriumphalArch);
        double best = double.MaxValue;
        (Street Street, double At, Box2 Box) found = default;
        foreach (Street s in _streets)
        {
            if (s.Way != Way.Road || s.Outside || s.Line.Count < 2) continue;
            double length = Shape.Length(s.Line);
            for (double at = 20; at < length - 20; at += 8)
            {
                P2 p = Shape.Along(s.Line, at, out P2 way), ahead = Shape.Along(s.Line, at + 14, out P2 later), before = Shape.Along(s.Line, at - 14, out P2 earlier);
                double bend = 2 - way.Dot(later) - way.Dot(earlier), far = _rim.Out(p);
                double score = 400 * bend + 60 * Math.Abs(far - 0.45) - 3 * s.Half;
                if (score >= best || bend > 0.05 || _rim.Room(p) < 60 || Up(s, at)) continue;
                var box = new Box2(p, -(ahead - before).Unit, width, depth);
                if (InLot(box.Grown(1), 1) || !Free(box) || !Dry(box, 6) || !_ways.Clear(box, 0.5, s.Id)) continue;
                if (Math.Abs(LevelOf(s, at + 5) - LevelOf(s, at - 5)) > 0.45) continue;
                best = score;
                found = (s, at, box);
            }
        }
        if (best == double.MaxValue) return;
        Building arch = Put(Structure.TriumphalArch, found.Box);
        arch.Keep = arch.Leveled = true;
        arch.Level = LevelOf(found.Street!, found.At);
    }

    // ---- Monuments --------------------------------------------------------------------------------

    /// <summary>What this people sets up on its squares, and how readily.</summary>
    private double Liking(Structure what) => (_place.Culture, what) switch
    {
        (Culture.English, Structure.WaysideCross) => 5, (Culture.English, Structure.Column) => 2, (Culture.English, Structure.Statue) => 3,
        (Culture.English, Structure.Fountain) => 2, (Culture.English, _) => 1,
        (Culture.Norse, Structure.WaysideCross) => 5, (Culture.Norse, Structure.Statue) => 4, (Culture.Norse, Structure.Column) => 2, (Culture.Norse, _) => 1,
        (Culture.French, Structure.Fountain) => 4, (Culture.French, Structure.RiderStatue) => 3, (Culture.French, Structure.Statue) => 2, (Culture.French, _) => 1.2,
        (Culture.Slavic, Structure.Column) => 4, (Culture.Slavic, Structure.RiderStatue) => 3, (Culture.Slavic, Structure.Statue) => 2.5, (Culture.Slavic, _) => 1,
        (_, Structure.Fountain) => 5, (_, Structure.Obelisk) => 2.5, (_, Structure.Column) => 2, (_, _) => 1.4
    };

    private static readonly Structure[] AllMonuments = [Structure.Statue, Structure.RiderStatue, Structure.Obelisk, Structure.Column, Structure.Fountain, Structure.WaysideCross];

    /// <summary>One of some, the ones this people likes best more often, and seldom one the town already has.</summary>
    private Structure Pick(IReadOnlyList<Structure> from)
    {
        double Weight(Structure s)
        {
            // Horses and obelisks are for those who can afford them.
            if (_place.Population < 6000 && s is Structure.RiderStatue or Structure.Obelisk && _place.Population < 6000) return 0.01;
            return Liking(s) / Math.Pow(4, _monuments.GetValueOrDefault(s));
        }
        double roll = _pride.NextDouble() * from.Sum(Weight);
        foreach (Structure s in from) if ((roll -= Weight(s)) < 0) return s;
        return from[^1];
    }

    /// <param name="at">Where its middle goes.</param>
    /// <param name="front">The way it looks.</param>
    /// <param name="from">What it may be.</param>
    /// <param name="extra">Whether it stands even if the town has as many as it can pay for: it belongs to something else.</param>
    private bool Monument(P2 at, P2 front, IReadOnlyList<Structure> from, bool extra = false)
    {
        if (!extra && _monuments.Values.Sum() >= Monuments) return false;
        Structure what = Pick(from);
        var box = BoxOf(what, at, front);
        if (!Free(box, -1.5) || !Dry(box, 3)) return false;
        Building m = Put(what, box);
        m.Keep = true;
        Pad(box, 1.2);
        _monuments[what] = _monuments.GetValueOrDefault(what) + 1;
        return true;
    }

    /// <summary>The pride of the market. A large one has two.</summary>
    private void AdornSquare(P2 way)
    {
        if (_place.Population < 250 || (!_walled && !Lucky(0.55, 8))) return;
        int many = _place.Population >= 20000 ? 2 : 1;
        for (int i = 0; i < many; i++)
        {
            Structure what = Pick(!_walled ? [Structure.WaysideCross] : _place.Population < 4000 ? [Structure.WaysideCross, Structure.Statue, Structure.Fountain, Structure.Column] : AllMonuments);
            if ((Spot(what, i == 0 ? way.Left : -way.Left, 1.6) ?? Spot(what = _place.Population > 4000 ? Structure.Statue : Structure.WaysideCross, way.Left, 0.8)) is not { } box) return;
            Put(what, box).Keep = true;
            Pad(box, 1);
            _monuments[what] = _monuments.GetValueOrDefault(what) + 1;
        }
    }

    /// <summary>
    /// Little squares: a corner between streets too small to build on, paved over, and something set up
    /// in the middle of it by a guild or a grateful widow.
    /// </summary>
    private void OpenPlaces()
    {
        int wanted = Monuments - _monuments.Values.Sum() - _grand.Count(g => g.What is Structure.Palace);
        if (wanted <= 0) return;
        var stands = new List<P2> { _square.Box.Middle };
        stands.AddRange(_parks.Select(p => p.Box.Middle));
        double apart = Math.Max(70, 0.85 * _radius / Math.Sqrt(wanted + 1));
        foreach (Blocks.Block b in _blocks!.Found.OrderBy(b => Geo.Hash(_place.Seed, b.Number, 13) + 1.1 * _rim.Out(b.Middle) + b.Area / 2500))
        {
            if (wanted <= 0) break;
            if (b.Area is < 260 or > 2100 || _open.Contains(b.Number) || stands.Any(s => (s - b.Middle).Length < apart)) continue;
            var hull = Shape.Hull(b.Outline);
            if (Shape.Area(hull) > b.Area * 1.4 || !Shape.Inside(hull, b.Middle, 6.5) || _site.Slope(b.Middle).Length > 0.10) continue;
            // It faces the nearest street, as whoever paid for it would.
            _ways.Gap(b.Middle, 60, out int near, out _);
            P2 front = near >= 0 ? (Shape.Nearest(b.Middle, _ways[near].A, _ways[near].B) - b.Middle).Unit : new P2(1, 0);
            if (!Monument(b.Middle, front, AllMonuments)) continue;
            stands.Add(b.Middle);
            _open.Add(b.Number);
            AddPatch(_climate == Climate.Hot || _place.Population < 5000 ? Cover.Cobbles : Cover.Flagstones, Shape.Fewer(hull, 8), front);
            wanted--;
        }
    }

    /// <summary>By the road outside the gate, where one looks back once more: a cross, or whatever stands for it here.</summary>
    private void BuildCrosses()
    {
        double chance = _place.Kind == PlaceKind.Hamlet ? 0.25 : 0.7;
        int left = _walled ? 3 : 1;
        foreach (Street s in _streets.Where(s => s.Way == Way.Road && s.Line.Count > 1).ToList())
        {
            if (left == 0 || (s.Outside != _walled) || !Lucky(chance, 60 + s.Id)) continue;
            double length = Shape.Length(s.Line);
            for (double at = _walled ? 50 : length * 0.6; at < length - 6; at += 9)
            {
                P2 p = Shape.Along(s.Line, at, out P2 way), aside = Geo.Hash(_place.Seed, s.Id, 61) < 0.5 ? way.Left : -way.Left;
                if (Up(s, at)) continue;
                var box = BoxOf(Structure.WaysideCross, p + aside * (s.Half + 3.6), -aside);
                if (InLot(box, 2) || !Open(box, 0.8, 6) || _site.Slope(box.Middle, design: false).Length > 0.14) continue;
                Put(Structure.WaysideCross, box);
                left--;
                break;
            }
        }
    }
}
