using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>What takes its plot before the lanes do: the square, the great church, the castle.</summary>
internal sealed partial class TownDraft
{
    /// <summary>One road across the board, stitched together from its stretches.</summary>
    private sealed class Track
    {
        public required int Road;
        public required double Half;
        public required RoadGrade Grade;
        public required List<P2> Line;
        public required List<double> Level;
        public required List<bool> OffGround;
        /// <summary>Whether it sets out from the square.</summary>
        public bool FromSquare;
    }

    private readonly List<Track> _tracks;
    /// <summary>Yards that have to be level: a middle, a radius, and how far around the slope is eased.</summary>
    private readonly List<(P2 Middle, double Radius, double Ease)> _flats = new();
    private Lot _square = null!;
    private Lot? _church, _castle;

    /// <summary>
    /// Stitches the carriageways into roads across the board, each leading away from the square if it
    /// touches it. Busier ones come first.
    /// </summary>
    private List<Track> Stitch(IReadOnlyList<Carriageway> roads)
    {
        var result = new List<Track>();
        foreach (var road in roads.GroupBy(r => r.Road).OrderByDescending(g => g.First().HalfWidth).ThenBy(g => g.Key))
        {
            Track? track = null;
            int last = int.MinValue;
            foreach (Carriageway c in road.OrderBy(c => c.Stretch))
            {
                bool joined = c.Stretch == last + 1;
                last = c.Stretch;
                for (int i = joined ? 1 : 0; i < c.Points.Length; i++)
                {
                    P2 p = _site.Local(c.Points[i]);
                    bool near = Math.Abs(p.X) < _site.Extent - 5 && Math.Abs(p.Y) < _site.Extent - 5;
                    if (!near || (i == 0 && !joined)) track = null;
                    if (!near) continue;
                    if (track == null)
                    {
                        track = new Track { Road = c.Road, Half = c.HalfWidth, Grade = c.Grade, Line = new(), Level = new(), OffGround = new() };
                        result.Add(track);
                    }
                    track.Line.Add(p);
                    track.Level.Add(c.Level[i]);
                    track.OffGround.Add(c.OffGround[i]);
                }
            }
        }

        // One that runs through is two roads from here, going opposite ways.
        var arms = new List<Track>();
        foreach (Track t in result)
        {
            if (t.Line.Count < 3) continue;
            int near = 0;
            for (int i = 1; i < t.Line.Count; i++) if (t.Line[i].Length < t.Line[near].Length) near = i;
            if (t.Line[near].Length > 12) { arms.Add(t); continue; }
            if (t.Line.Count - near > 3) arms.Add(Part(t, near, t.Line.Count - 1));
            if (near > 2) arms.Add(Part(t, near, 0));
        }
        return arms;

        static Track Part(Track t, int from, int to)
        {
            var part = new Track { Road = t.Road, Half = t.Half, Grade = t.Grade, Line = new(), Level = new(), OffGround = new(), FromSquare = true };
            int step = to >= from ? 1 : -1;
            for (int i = from; i != to + step; i += step)
            {
                part.Line.Add(t.Line[i]);
                part.Level.Add(t.Level[i]);
                part.OffGround.Add(t.OffGround[i]);
            }
            return part;
        }
    }

    /// <summary>
    /// A town that no road goes to, on an island say, still has a street to live along, and a way out
    /// to its fields.
    /// </summary>
    private void TreadPaths()
    {
        P2 up = _site.Slope(default, design: false), lead = up.Length > 0.01 ? up.Unit.Left : P2.Polar(_rng.Range(0, Math.PI), 1);
        double beyond = _walled ? -Suburb * 0.7 : 10;
        foreach (int sign in new[] { 1, -1 })
        {
            P2 way = lead * sign, p = default;
            var track = new Track { Road = OwnRoad, Half = 2.6, Grade = RoadGrade.Track, Line = new() { p }, Level = new() { _site.Height(p) }, OffGround = new() { false }, FromSquare = true };
            while (_rim.Room(p) > beyond && track.Line.Count < 500)
            {
                P2 slope = _site.Slope(p, design: false), level = slope.Left.Dot(way) < 0 ? -slope.Left : slope.Left;
                way = (way + way.Left * (0.10 * Wander(p, 60, 6)) + level * Math.Min(1.2, 0.8 * slope.Length)).Unit;
                P2 q = p + way * 8;
                if (_site.Wet(q, 8) || Math.Max(Math.Abs(q.X), Math.Abs(q.Y)) > _site.Extent - 30) break;
                track.Line.Add(p = q);
                track.Level.Add(_site.Height(q));
                track.OffGround.Add(false);
            }
            if (track.Line.Count > 3) _tracks.Add(track);
        }
    }

    /// <summary>In place of a number, for a road that only this town knows of.</summary>
    private const int OwnRoad = -1;

    // ---- The square -------------------------------------------------------------------------------

    private void PlanSquare()
    {
        P2 way = Leading();
        double people = Math.Sqrt(_place.Population);
        double half = Math.Clamp(12 + 0.25 * people, 13, 76), across = half * (0.60 + 0.14 * _rng.NextDouble());
        P2 middle = default;
        var kind = LotKind.Square;
        if (!_walled && _place.Kind == PlaceKind.Hamlet)
        {
            // The road goes past a hamlet's green, not over it.
            kind = LotKind.Green;
            double side = Chance(0.5) ? 1 : -1;
            half = 19 + 0.05 * _place.Population;
            across = 10 + 0.03 * _place.Population;
            for (int turn = 0; turn < 2; turn++, side = -side)
            {
                middle = way.Left * (side * (across + 5.5)) + way * (_rng.Range(-6, 6));
                if (Dry(new Box2(middle, way.Left, 2 * half, 2 * across), 6)) break;
            }
        }
        else
        {
            if (!_walled && _climate != Climate.Hot) kind = LotKind.Green;
            middle = way.Left * _rng.Range(-0.12, 0.12) * across + way * (_rng.Range(-0.15, 0.15) * half);
        }
        // By the water it has to make do with what there is.
        for (int i = 0; i < 8 && !Dry(new Box2(middle, way.Left, 2 * half, 2 * across), 14); i++)
        {
            half = Math.Max(10, half * 0.86);
            across = Math.Max(7, across * 0.86);
            middle *= 0.86;
        }
        _square = new Lot(kind, new Box2(middle, way.Left, 2 * half, 2 * across), Uneven(middle, way, half, across, 0.16));
        _lots.Add(_square);
    }

    /// <summary>The way the main road leaves the square, or along the contour where there is none.</summary>
    private P2 Leading()
    {
        foreach (Track t in _tracks)
            if (t.FromSquare) return Shape.Along(t.Line, 60, out _).Unit;
        P2 up = _site.Slope(default);
        return up.Length > 0.01 ? up.Unit.Left : P2.Polar(_rng.Range(0, Math.PI), 1);
    }

    /// <summary>A rectangle as it comes out when nobody owns a set square. Convex, counter-clockwise.</summary>
    private List<P2> Uneven(P2 middle, P2 way, double half, double across, double much)
    {
        var points = new List<P2>();
        foreach (var (x, y) in new[] { (-1.0, -1.0), (0.1, -1.08), (1, -1), (1.06, 0), (1, 1), (-0.1, 1.08), (-1, 1), (-1.06, 0) })
            points.Add(middle + way * (half * (x + _rng.Range(-much, much) * Math.Abs(x))) + way.Left * (across * (y + _rng.Range(-much, much) * Math.Abs(y))));
        return Shape.Hull(points);
    }

    // ---- Church and castle ------------------------------------------------------------------------

    private void PlanLandmarks()
    {
        if (_place.Kind >= PlaceKind.City && (_place.Kind == PlaceKind.Capital || Geo.Hash(_place.Seed, 71) < 0.65)) PlanCastle();
        if (_place.Population < 60) return;

        bool cathedral = _place.Kind == PlaceKind.Capital;
        double depth = cathedral ? 150 : _walled ? 62 : 52, width = cathedral ? 98 : _walled ? 42 : 36;
        // Altar to the east, door to the west, give or take what the plot allowed.
        P2 door = P2.Polar(Math.PI + _rng.Range(-0.35, 0.35), 1);
        double nearest = Math.Max(_square.Box.HalfWidth, _square.Box.HalfDepth) * 0.7 + depth * 0.4;
        double best = double.MaxValue;
        Box2 found = default;
        for (int ring = 0; ring < 9 && ring * 14 + nearest < _radius * 1.3 + 40; ring++)
            for (int i = 0; i < 28; i++)
            {
                P2 at = P2.Polar(2 * Math.PI * (i + _rng.NextDouble() * 0.6) / 28, nearest + ring * 14);
                // A rough look first.
                P2 up = _site.Slope(at, design: false);
                double score = ring * 14 + 900 * up.Length - 0.6 * (_site.Height(at) - _site.Height(default)) + _rng.Range(0, 8);
                if (score >= best || _rim.Room(at) < depth * 0.6 + (_walled ? 12 : -30)) continue;
                var box = new Box2(at, door, width, depth);
                if (InLot(box, 7) || !_site.Roads.Clear(box, _walled ? 6 : 4) || !Dry(box, 14)) continue;
                if (Enumerable.Range(0, 4).Any(k => _growth.Cost(box.Corner(k)) > _reach * 1.25)) continue;
                best = score;
                found = box;
            }
        if (best == double.MaxValue) return;
        _church = new Lot(cathedral ? LotKind.Cathedral : LotKind.Church, found, Uneven(found.Middle, found.Front, depth / 2 * 0.93, width / 2 * 0.93, 0.05));
        _lots.Add(_church);
        _flats.Add(cathedral ? (found.Middle, 40, 70) : (found.Middle, 15, 40));
    }

    /// <summary>At the wall, where the ground is highest: it looks out over the country and down on the town.</summary>
    private void PlanCastle()
    {
        double half = _place.Kind == PlaceKind.Capital ? 66 : 46, best = double.MinValue;
        P2 found = default;
        for (int k = 0; k < _rim.Count; k++)
        {
            if (_rim.Wet[k]) continue;
            P2 at = P2.Polar(_rim.Angle(k), _rim.Radius[k] - half * 0.35);
            var room = new Box2(at, new P2(1, 0), 2 * half + 24, 2 * half + 24);
            if (!_site.Roads.Clear(room, 14) || !Dry(room, 10)) continue;
            double score = _site.Height(at) - 60 * Math.Max(0, _site.Slope(at, design: false).Length - 0.10) + 3 * Geo.Hash(_place.Seed, k);
            if (score <= best) continue;
            best = score;
            found = at;
        }
        if (best == double.MinValue) return;
        var outline = new List<P2>();
        int sides = 7;
        double turn = _rng.Range(0, Math.PI);
        for (int i = 0; i < sides; i++)
            outline.Add(found + P2.Polar(turn + 2 * Math.PI * (i + _rng.Range(-0.12, 0.12)) / sides, half * _rng.Range(0.9, 1.08)));
        outline = Shape.Hull(outline);
        P2 toTown = (-found).Unit;
        _castle = new Lot(LotKind.Castle, new Box2(found, toTown, 2 * half, 2 * half), outline);
        _lots.Add(_castle);
    }

    // ---- What goes on them ------------------------------------------------------------------------

    private void BuildChurch(Lot lot, Structure what)
    {
        P2 door = lot.Box.Front;
        var box = BoxOf(what, lot.Box.Middle, door);
        if (!Free(box) || !Dry(box, 4)) return;
        Building church = Put(what, box);
        church.Keep = lot == _church;
        Pad(box, 3);
        AddPatch(what == Structure.Cathedral ? Cover.Flagstones : Cover.Meadow, Shape.Fewer(lot.Outline, 8), door);
        if (what == Structure.Cathedral)
        {
            // The close: chapter house and canons around it, a green on the quiet side.
            foreach (var (side, front, kind) in new[] { (-38.0, 6.0, Structure.Chapel), (39, -28, Structure.MerchantHouse), (39, 2, Structure.MerchantHouse), (-38, -38, Structure.MerchantHouse), (39, 34, Structure.Well) })
            {
                var house = BoxOf(kind, box.At(side, front), box.Side * -Math.Sign(side));
                if (!lot.Box.Grown(-house.Radius * 0.6).Contains(house.Middle) || !Free(house)) continue;
                Put(kind, house);
                Pad(house, 1.5);
            }
            P2 green = box.At(-33, -14);
            AddPatch(Cover.Garden, new Box2(green, door, 18, 34).Corners(), door);
            return;
        }
        // A wall around the dead, with the gate toward the door.
        var ring = lot.Outline;
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], b = ring[(i + 1) % ring.Count];
            if (Shape.Cross(box.Middle, box.Middle + door * 200, a, b, out _, out double u))
            {
                double gate = 1.6 / Math.Max((b - a).Length, 4);
                AddBoundary(Structure.StoneWall, a, P2.Lerp(a, b, Math.Max(0, u - gate)));
                AddBoundary(Structure.StoneWall, P2.Lerp(a, b, Math.Min(1, u + gate)), b);
            }
            else AddBoundary(Structure.StoneWall, a, b);
        }
    }

    private void BuildCastle()
    {
        if (_castle == null) return;
        var ring = _castle.Outline;
        P2 middle = _castle.Box.Middle, town = _castle.Box.Front;
        // The gate looks into the town, the keep stands as far from it as it can.
        int gate = 0;
        for (int i = 1; i < ring.Count; i++) if (Out(i).Dot(town) > Out(gate).Dot(town)) gate = i;
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], b = ring[(i + 1) % ring.Count], outward = Out(i);
            if (i == gate)
            {
                P2 at = P2.Lerp(a, b, 0.5), way = (b - a).Unit;
                var house = BoxOf(Structure.Gatehouse, at, outward);
                Building g = Put(Structure.Gatehouse, house);
                g.Keep = true;
                Pad(house, 3, _site.Design(house.Middle));
                Curtain(a, at - way * house.HalfWidth, outward, Structure.CurtainWall);
                Curtain(at + way * house.HalfWidth, b, outward, Structure.CurtainWall);
            }
            else Curtain(a, b, outward, Structure.CurtainWall);
        }
        for (int i = 0; i < ring.Count; i++)
            Tower(ring[i], (Out(i) + Out((i + ring.Count - 1) % ring.Count)).Unit, Structure.RoundTower);

        double half = _castle.Box.HalfWidth;
        var keep = BoxOf(Structure.Keep, middle - town * (half * 0.30), town);
        Put(Structure.Keep, keep).Keep = true;
        Pad(keep, 5, _site.Design(keep.Middle));
        foreach (var (side, front, what) in new[] { (0.52, 0.05, Structure.Chapel), (-0.56, 0.02, Structure.Barn), (0.10, 0.30, Structure.Well), (-0.42, 0.42, Structure.Smithy), (0.50, 0.42, Structure.Barn), (-0.5, -0.38, Structure.Shed) })
        {
            P2 at = middle + town.Left * (side * half) + town * (front * half);
            var house = BoxOf(what, at, (middle + town * (half * 0.2) - at).Unit);
            if (!Shape.Inside(ring, at, house.Radius + 2) || !Free(house, -1)) continue;
            Put(what, house);
            Pad(house, 1.5);
        }
        AddPatch(Cover.Dirt, Shape.Fewer(Shape.Inset(ring, 2), 8), town);

        P2 Out(int i) => -(ring[(i + 1) % ring.Count] - ring[i]).Unit.Left;
    }

    /// <summary>Market hall, well and stalls, clear of the roads that cross the square.</summary>
    private void FillSquare()
    {
        BuildCastle();
        if (_church != null) BuildChurch(_church, _place.Kind == PlaceKind.Capital ? Structure.Cathedral : _place.Population < 350 ? Structure.Chapel : Structure.Church);

        P2 way = -_square.Box.Side;
        var ring = _square.Outline;
        PaveSquare(way);
        if (_place.Population >= 2500)
        {
            var hall = Spot(Structure.MarketHall, way, 3) ?? Spot(Structure.MarketHall, way.Left, 2);
            if (hall is { } h) Put(Structure.MarketHall, h);
        }
        AdornSquare(way);
        if (_square.Kind == LotKind.Green && _place.Population is > 90 and < 1500) DigPond();
        if (Spot(Structure.Well, way, 1.5) is { } w) Put(Structure.Well, w);

        // Stalls in rows, with gaps where nobody came today.
        if (_place.Population >= 700)
        {
            double chance = _place.Population > 4000 ? 0.72 : 0.5;
            double hw = _square.Box.HalfWidth, hd = _square.Box.HalfDepth;
            for (double y = -hd + 6; y < hd - 5; y += 6.2)
                for (double x = -hw + 6; x < hw - 5; x += 3.4)
                {
                    if (!Chance(chance * (0.55 + 0.45 * Wander(new P2(x, y), 14, 5)))) continue;
                    var stall = BoxOf(Structure.MarketStall, _square.Box.Middle + way * (x + _rng.Range(-0.3, 0.3)) + way.Left * (y + _rng.Range(-0.4, 0.4)),
                                      ((int)Math.Floor((y + hd) / 6.2) & 1) == 0 ? way.Left : -way.Left);
                    if (Shape.Inside(ring, stall.Middle, 6.5) && Free(stall, -0.5) && !OnLot(stall) && _site.Roads.Clear(stall, 1.2)) Put(Structure.MarketStall, stall);
                }
        }

    }

    private bool OnLot(Box2 box) => _lots.Any(l => l != _square && l.Box.Grown(1).Overlaps(box));

    /// <summary>The roomiest place left on the square, a little off centre by nature: the roads have the middle.</summary>
    private Box2? Spot(Structure what, P2 front, double room)
    {
        Box2? best = null;
        double most = double.MinValue;
        double hw = _square.Box.HalfWidth, hd = _square.Box.HalfDepth;
        for (int i = 0; i < 90; i++)
        {
            P2 at = _square.Box.At((Geo.Hash(_place.Seed, i, (int)what) * 2 - 1) * hw, (Geo.Hash(_place.Seed, i, (int)what + 500) * 2 - 1) * hd);
            var box = BoxOf(what, at, front);
            double score = Math.Min(_site.Roads.Gap(at, 25), 25) - 0.35 * (at - _square.Box.Middle).Length;
            if (score <= most || !Shape.Inside(_square.Outline, at, box.HalfWidth + 6) || !_site.Roads.Clear(box, room) || !Free(box, -2) || OnLot(box)) continue;
            most = score;
            best = box;
        }
        return best;
    }

    /// <summary>
    /// Evens out the square in strips, following the roads over it. A strip is flat from side to side, so
    /// they lie down the slope: beside each other on a hillside they would make a flight of steps.
    /// </summary>
    private void PaveSquare(P2 way)
    {
        const double wide = 6, stride = 4;
        double hw = _square.Box.HalfWidth + 1, hd = _square.Box.HalfDepth + 1;
        P2 fall = default;
        for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
            {
                P2 at = _square.Box.Middle + way * (x * hw / 2.5) + way.Left * (y * hd / 2.5);
                fall += new P2(_site.Design(at + new P2(6, 0)) - _site.Design(at - new P2(6, 0)), _site.Design(at + new P2(0, 6)) - _site.Design(at - new P2(0, 6)));
            }
        if (fall.Length / (25 * 12) > 0.015) way = fall.Unit;

        double far = Math.Sqrt(hw * hw + hd * hd);
        int rows = (int)Math.Ceiling(far / wide), stations = (int)Math.Ceiling(far / stride);
        for (int r = -rows; r <= rows; r++)
        {
            P2 row = _square.Box.Middle + way.Left * (r * wide);
            var level = new List<P2>();
            for (int i = -stations; i <= stations + 1; i++)
            {
                P2 at = row + way * (i * stride);
                if (i <= stations && _square.Box.Contains(at, 1) && !(_church?.Box.Contains(at, wide / 2) ?? false)) { level.Add(new P2(i * stride, _site.Design(at))); continue; }
                if (level.Count > 1) Lay(row, level);
                level.Clear();
            }
        }

        // As few pieces as follow the lie of it: each of them ends level, which on a slope is a step.
        void Lay(P2 row, List<P2> level)
        {
            var steps = Shape.Simplify(level.Select(p => new P2(p.X, p.Y * 20)).ToList(), 3);
            for (int i = 1; i < steps.Count; i++)
                AddTerrace(row + way * steps[i - 1].X, row + way * steps[i].X, steps[i - 1].Y / 20, steps[i].Y / 20, wide / 2 + 0.5, 6);
        }
    }

    /// <summary>A round hollow that holds water, for the geese and the carter's horses.</summary>
    private void DigPond()
    {
        for (int i = 0; i < 40; i++)
        {
            double radius = 5 + 2 * _rng.NextDouble();
            P2 at = _square.Box.At(_rng.Range(-1, 1) * _square.Box.HalfWidth * 0.9, _rng.Range(-1, 1) * _square.Box.HalfDepth * 0.9);
            var box = new Box2(at, _square.Box.Front, radius * 2.6, radius * 2.6);
            if (!_site.Roads.Clear(box, 1) || !Free(box) || !_ways.Clear(box, 0.5) || !Dry(box, 4) || _site.Slope(at).Length > 0.07) continue;
            if (_church != null && _church.Box.Overlaps(box)) continue;
            double level = _site.Design(at) - 0.45;
            var pond = new Earthwork(EarthworkKind.Lake, _site.World(at), _site.World(at), level, level, radius, radius, 0.9, 9, _place.Seed & 0xFFFF);
            _terraces.Add(pond);
            _site.Dig(pond);
            _lots.Add(new Lot(LotKind.Pond, box, box.Corners().ToList()));
            return;
        }
    }
}
