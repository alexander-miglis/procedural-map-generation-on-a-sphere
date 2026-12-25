namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// Houses. They stand in rows along the streets, narrow end on, wall to wall where the ground is
/// dear and with a yard's width between them where it is not. The busiest streets are served first.
/// </summary>
internal sealed partial class TownDraft
{
    /// <summary>Share of a street's length that is built on at the square, chosen so that everybody has a roof.</summary>
    private double _fill = 1;
    private int _homes, _wanted, _limit = int.MaxValue;
    private bool Rural => !_walled;

    private double Fill(double far) => Math.Clamp(_fill * (Rural ? 1.3 - 0.6 * far : 1.28 - 0.62 * far * far), 0, 0.985);

    private void BuildHouses()
    {
        var order = _streets.Where(s => !s.Outside && s.Line.Count > 1).OrderBy(s => s.Way switch
        {
            Way.Square => 0, Way.Road => 1, Way.Bank => 2, Way.Close => 3, Way.Street => 4, Way.Lane => 5, Way.Alley => 6, _ => 7
        }).ThenBy(s => s.Id).ToList();

        // How much of the frontage is wanted.
        double perHouse = _climate switch { Climate.Cold => 8.5, Climate.Hot => 5.6, _ => 5.0 };
        double pitch = _climate switch { Climate.Cold => 23, Climate.Hot => 8.6, _ => 6.7 } + (Rural ? 4.5 : 0.7);
        double room = 0;
        foreach (Street s in order)
            for (int i = 1; i < s.Runs.Count; i++)
                room += (s.Runs[i] - s.Runs[i - 1]).Length * ((s.Left ? 1 : 0) + (s.Right ? 1 : 0)) * 0.80;
        _fill = Math.Clamp(_place.Population / perHouse * pitch / Math.Max(room, 1), 0.15, 1.05);

        BuildPublic();
        _wanted = (int)(_place.Population / perHouse);
        // Corners, churchyards and steep places take more than one can tell beforehand, so whoever
        // is left without a house looks again for gaps.
        for (int round = 0; round < 3; round++)
        {
            int missing = _wanted - _homes;
            if (round > 0 && missing < _wanted * 0.08) break;
            if (round > 0) _fill = Math.Max(_fill, 0.9) + 0.25 * round;
            _limit = round > 0 || Rural ? _wanted : int.MaxValue;
            foreach (Street s in order)
            {
                if (s.Left) Row(s, true);
                if (s.Right) Row(s, false);
            }
        }
        // Outside a wall live those the town does not count. Where there is none, whoever is still
        // without a house has one farther along the road, and every road gets its share.
        _limit = int.MaxValue;
        var sides = _streets.Where(s => s.Outside && s.Line.Count > 1).SelectMany(s => new[] { (s, true), (s, false) }).ToList();
        for (int i = 0; i < sides.Count; i++)
        {
            if (Rural) _limit = _homes + (int)Math.Ceiling((_wanted - _homes) / (double)(sides.Count - i));
            Row(sides[i].s, sides[i].Item2);
        }
    }

    /// <summary>What every street has only one of goes up before the ordinary houses take the places.</summary>
    private void BuildPublic()
    {
        Street? edge = _streets.FirstOrDefault(s => s.Way == Way.Square);
        var roads = _streets.Where(s => s.Way == Way.Road && !s.Outside).ToList();
        double about = edge != null ? Shape.Length(edge.Line) : 0;
        if (edge != null && _place.Population >= 1800) One(edge, false, Structure.Guildhall, about * _rng.NextDouble(), about);
        bool busy = _tracks.Any(t => t.Grade != RoadGradeTrack);
        if (edge != null && (_place.Population >= 700 || busy)) One(edge, false, Structure.Inn, about * _rng.NextDouble(), about);
        else if (roads.Count > 0 && busy) One(roads[0], Chance(0.5), Structure.Inn, 24, 60);
        if (roads.Count > 0 && !_walled) One(roads[^1], Chance(0.5), Structure.Smithy, 40, 110);

        // By every gate: a bed for who came too late, and a smith for who lost a shoe.
        foreach (Street road in roads)
        {
            if (!_walled) break;
            double length = Shape.Length(road.Line);
            if (length < 90 || _rim.Room(road.Line[^1]) > 60) continue;
            if (_place.Population > 2500) One(road, true, Structure.Inn, length - 40, 90);
            One(road, false, Structure.Smithy, length - 34, 90);
        }
        // And one about every quarter of a large town.
        foreach (Street s in _streets.Where(s => s.Way == Way.Street).ToList())
        {
            if (Geo.Hash(_place.Seed, s.Id, 21) < 0.10) One(s, true, Structure.Inn, 0.4 * Shape.Length(s.Line), 60);
            if (Geo.Hash(_place.Seed, s.Id, 22) < 0.12) One(s, false, Structure.Smithy, 0.6 * Shape.Length(s.Line), 60);
        }
    }

    private const Civilization.RoadGrade RoadGradeTrack = Civilization.RoadGrade.Track;

    /// <summary>Puts one building on a street, as near as it fits to some way along it.</summary>
    private bool One(Street street, bool left, Structure what, double wanted, double within)
    {
        double length = Shape.Length(street.Runs), width = Footprint.Of(what).Width;
        for (double off = 0; off <= within; off += 2.5)
            foreach (int sign in new[] { 1, -1 })
            {
                double s = wanted + sign * off;
                if (street.Closed) s = (s % length + length) % length;
                if (s < 2 || s > length - 2) continue;
                double t = s;
                for (int run = 0; run + 1 < street.Runs.Count; run++)
                {
                    double run1 = (street.Runs[run + 1] - street.Runs[run]).Length;
                    if (t > run1) { t -= run1; continue; }
                    if (t - width / 2 < -1 || t + width / 2 > run1 + 1) break;
                    if (Face(street, run, left, t, what, SetbackOf(street, what), s, out _)) return true;
                    break;
                }
            }
        return false;
    }

    private double SetbackOf(Street street, Structure what)
        => street.Half + (street.Way == Way.Road ? 0.95 : 0.35) + (what is Structure.Inn or Structure.Barn && !_walled ? 2 : 0);

    /// <summary>A whole side of a street.</summary>
    private void Row(Street street, bool left)
    {
        var runs = street.Runs;
        double done = 0, carry = 0, setback = 0;
        int more = 0;
        Structure what = Structure.Cottage;
        for (int run = 0; run + 1 < runs.Count; run++)
        {
            P2 a = runs[run], d = runs[run + 1] - a, way = d.Unit;
            double length = d.Length;
            double t = carry;
            carry = 0;
            while (t < length - 2)
            {
                P2 p = a + way * t;
                if ((street.Outside && _rim.Room(p) < -Suburb) || _homes >= _limit) return;
                if (Up(street, done + t + 3)) { t += 4; more = 0; continue; }
                double far = _rim.Out(p);
                if (more <= 0)
                {
                    double chance = street.Outside ? 0.85 * (1 + _rim.Room(p) / Suburb) + 0.10 : Fill(far);
                    bool harbour = street.Way == Way.Bank && AtQuay(p);
                    if (harbour) chance = Math.Max(chance, 0.9);
                    if (street.Way == Way.Square && !Rural) chance = 1;
                    if (!Chance(chance)) { t += Rural || street.Outside ? _rng.Range(7, 18) : _rng.Range(5, 14); continue; }
                    (what, more) = harbour && Chance(0.8) ? (Structure.Warehouse, 1) : Choose(street, far);
                    setback = SetbackOf(street, what);
                    if (Rural || street.Outside) setback += _rng.Range(0.6, street.Outside ? 3 : 4.5);
                }
                double width = Footprint.Of(what).Width;
                double climb = Math.Abs(LevelOf(street, done + t + width) - LevelOf(street, done + t)) / width;
                bool alone = what == Structure.Longhouse && climb * width is > 0.58 and < 1.9;
                if (climb * width > 0.58 && !alone)
                {
                    // Steps, not doors. Something narrow may still find a place.
                    Structure small = Rural || _climate == Climate.Cold ? Structure.Cottage : _climate == Climate.Hot ? Structure.PlasterHouse : Structure.TerracedHouse;
                    double least = Footprint.Of(small).Width;
                    if (width <= least + 0.1 || climb * least > 0.58) { t += 4; more = 0; continue; }
                    (what, more) = (small, 2);
                    continue;
                }
                if (t + width > length + 0.45 * width) break;
                if (!Face(street, run, left, t + width / 2, what, setback, done + t, out double skip)) { t += skip; continue; }
                if (alone) _buildings[^1].Flat = LevelOf(street, done + t + width / 2);
                more--;
                t += width;
                if (more > 0) { t += 0.01; continue; }
                if (Rural || street.Outside) t += _rng.Range(2.5, 9);
                else if (_climate == Climate.Cold) t += _rng.Range(2, 6);
                else if (Chance(0.25 + 0.4 * far)) t += _rng.Range(1.1, 2.6);
                else t += 0.01;
            }
            carry = Math.Max(0, t - length);
            done += length;
        }
    }

    private static bool Up(Street street, double s)
    {
        foreach (var (from, to) in street.Raised) if (s > from && s < to) return true;
        return false;
    }

    private (Structure, int) Choose(Street street, double far)
    {
        double pick = _rng.NextDouble();
        if (street.Outside)
            return (pick < 0.52 ? Dwelling() : pick < 0.72 ? Structure.Barn : pick < 0.80 ? Structure.Smithy : pick < 0.86 ? Structure.Inn : _climate == Climate.Timber ? Structure.Farmhouse : Dwelling(), 1);
        if (Rural)
        {
            if (_climate != Climate.Timber) return (pick < 0.86 ? Dwelling() : Structure.Barn, 1);
            bool town = _place.Population > 700 && far < 0.35;
            if (town && pick < 0.5) return (Structure.TownHouse, _rng.NextInt(2) + 1);
            return (pick < 0.66 ? Structure.Cottage : pick < 0.86 ? Structure.Farmhouse : Structure.Barn, 1);
        }
        if (_climate == Climate.Cold)
            return street.Way == Way.Square && pick < 0.25 ? (Structure.MerchantHouse, 1) : (Structure.Longhouse, 1);
        if (_climate == Climate.Hot) return (Structure.PlasterHouse, 2 + _rng.NextInt(5));

        bool front = street.Way is Way.Square or Way.Road or Way.Bank;
        double rich = street.Way == Way.Square ? 0.6 : front ? 0.30 * (1 - far) : 0.07 * (1 - far);
        if (_place.Population < 2500) rich *= 0.4;
        if (pick < rich) return (Structure.MerchantHouse, 1 + _rng.NextInt(2));
        pick = _rng.NextDouble();
        double humble = Math.Clamp((far - 0.55) * 1.7, 0, 0.75) * (front ? 0.5 : 1);
        if (pick < humble) return (Structure.Cottage, 1 + _rng.NextInt(2));
        return Chance(front ? 0.35 : 0.62) ? (Structure.TerracedHouse, 3 + _rng.NextInt(6)) : (Structure.TownHouse, 1 + _rng.NextInt(4));

        Structure Dwelling() => _climate switch { Climate.Cold => Structure.Longhouse, Climate.Hot => Structure.PlasterHouse, _ => Structure.Cottage };
    }

    /// <summary>Sets one building with its front to the street, if there is room.</summary>
    /// <param name="street">Which.</param>
    /// <param name="run">The straight run of it.</param>
    /// <param name="left">On the left of it.</param>
    /// <param name="t">Metres along the run, to the middle of the front.</param>
    /// <param name="what">What to build.</param>
    /// <param name="setback">Metres from the axis of the street to the front.</param>
    /// <param name="s">Metres along the whole street.</param>
    /// <param name="skip">How much farther on it is worth trying again.</param>
    private bool Face(Street street, int run, bool left, double t, Structure what, double setback, double s, out double skip)
    {
        P2 a = street.Runs[run], b = street.Runs[run + 1], way = (b - a).Unit, back = left ? way.Left : -way.Left;
        var (width, depth) = Footprint.Of(what);
        var box = new Box2(a + way * t + back * (setback + depth / 2), -back, width, depth);
        skip = 4;
        double room = _rim.Room(box.Middle);
        if (street.Outside ? room > -(box.Radius + (_walled ? 13 : 2)) : room < (_walled ? 8 + box.Radius * 0.6 : -12)) return false;
        if (Up(street, s + width / 2) || Up(street, s - width / 2)) return false;
        if (_blocks != null && !street.Outside && _open.Count > 0 && _open.Contains(_blocks.NumberAt(box.Middle))) return false;
        skip = 2;
        if (InLot(box, 0.5)) return false;
        if (Math.Abs(_site.Height(box.Middle) - LevelOf(street, s)) > 3.0 || Steep(box.Middle)) { skip = 6; return false; }
        skip = 0.9;
        if (!Free(box) || !_ways.Clear(box, 0.15) || !_site.Roads.Clear(box, 0.4)) return false;
        if (!Dry(box, 3)) { skip = 4; return false; }
        Building made = Put(what, box);
        made.Street = street.Id;
        made.Run = run;
        made.OnLeft = left;
        made.Setback = setback;
        if (IsHome(what) && (Rural || !street.Outside)) _homes++;
        skip = 0;
        return true;
    }
}
