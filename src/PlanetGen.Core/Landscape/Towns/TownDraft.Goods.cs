using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The small things that show a town is lived in: benches, barrels by the inn, crates on the quay, a
/// pillory on the square. They come last and fill what is left, so they change nothing else.
/// </summary>
internal sealed partial class TownDraft
{
    private Rng _odds = null!;

    private void Furnish()
    {
        _odds = new Rng(_place.Seed ^ 0x2B7E15);
        int built = _buildings.Count;
        FurnishSquare();
        for (int i = 0; i < built; i++)
        {
            Building b = _buildings[i];
            if (b.Gone) continue;
            switch (b.What)
            {
                case Structure.Fountain or Structure.Statue or Structure.RiderStatue or Structure.Column or Structure.Obelisk or Structure.Pavilion: SitAround(b); break;
                case Structure.Inn:
                    // Where the drinkers sit has to stay clear: that is to the right of the door.
                    if (Odds(0.8)) Beside(b, Structure.Barrels, 1, 0.4);
                    if (Odds(0.6)) Along(b, Structure.TimberStack);
                    if (Odds(0.5)) Along(b, Structure.HandCart);
                    break;
                case Structure.Smithy: Along(b, Odds(0.5) ? Structure.TimberStack : Structure.HandCart); break;
                case Structure.Bakery: Along(b, Odds(0.5) ? Structure.Sacks : Structure.TimberStack); break;
                case Structure.Brewery:
                    if (Odds(0.8)) Beside(b, Structure.Barrels, 1, 0.4);
                    if (Odds(0.6)) Along(b, Odds(0.5) ? Structure.Sacks : Structure.Barrels);
                    break;
                case Structure.Bathhouse: Along(b, Structure.TimberStack); break;
                case Structure.Workshop: Along(b, _odds.NextInt(3) switch { 0 => Structure.WoolBales, 1 => Structure.HandCart, _ => Structure.TimberStack }); break;
                case Structure.Granary: if (Odds(0.8)) Beside(b, Structure.Sacks, 1, 0.4); break;
                case Structure.Almshouse: if (Odds(0.8)) Beside(b, Structure.Bench, -1, 0.2); break;
                case Structure.Stables: Along(b, Odds(0.5) ? Structure.HandCart : Structure.LeanTo); break;
                case Structure.Warehouse:
                    if (Odds(0.7)) Beside(b, Wares(), 1, 0.4);
                    if (Odds(0.5)) Along(b, Wares());
                    break;
                case Structure.Windmill or Structure.Watermill: Along(b, Structure.Sacks); break;
                case Structure.MarketHall or Structure.Guildhall:
                    for (int k = 0; k < 3; k++) if (Odds(0.6)) Along(b, Wares());
                    break;
                case Structure.Church or Structure.Chapel or Structure.Abbey: if (Odds(0.7)) Beside(b, Structure.Bench, -1, 0.35); break;
                case Structure.Quay: LoadQuay(b); break;
                case Structure.Jetty: DryFish(b); break;
                case Structure.Gatehouse:
                    if (Odds(0.7)) Try(Structure.Signpost, b.Box.At(-9.5, b.Box.HalfDepth + 6), b.Box.Front);
                    break;
                case Structure.Farmhouse or Structure.Barn: Along(b, Odds(0.4) ? Structure.HandCart : Odds(0.5) ? Structure.TimberStack : Structure.LeanTo); break;
                case var home when home.IsHouse():
                {
                    double what = _odds.NextDouble();
                    if (what < 0.14) Beside(b, Structure.Bench, -1, 0.2);
                    else if (what < 0.17) Beside(b, b.What.IsRich() ? Wares() : Structure.Barrels, -1, 0.2);
                    else if (what < 0.21) Along(b, Structure.LeanTo);
                    else if (what < 0.25) Along(b, Structure.TimberStack);
                    else if (what < 0.27) Along(b, Structure.HandCart);
                    break;
                }
            }
        }
    }

    private bool Odds(double p) => _odds.NextDouble() < p;

    private Structure Wares() => _odds.NextInt(5) switch
    {
        0 => Structure.CargoCrates,
        1 => Structure.Barrels,
        2 => Structure.Sacks,
        3 => Structure.WoolBales,
        _ => Structure.CargoCrates
    };

    /// <summary>For what may stand in an open place, whose edge counts as a street.</summary>
    private const double OnTheSquare = -10;

    /// <summary>Puts something down if it can stand there: on level ground, out of everybody's way.</summary>
    private Building? Try(Structure what, P2 middle, P2 front, double fromWays = 0.15, Structure on = Structure.Rubble)
    {
        Box2 box = BoxOf(what, middle, front);
        if (!(on == Structure.Rubble ? Free(box, 0.05) : FreeOfAll(box, on)) || fromWays > OnTheSquare && !_ways.Clear(box, fromWays) || !_site.Roads.Clear(box, 0.4)) return null;
        double level;
        if (on == Structure.Quay) level = 0;
        else
        {
            if (!Dry(box, 1)) return null;
            level = _site.Finished(middle, out double water);
            for (int i = 0; i < 4; i++)
                if (Math.Abs(_site.Finished(box.Corner(i), out double wet) - level) > 0.24 || !double.IsNegativeInfinity(wet)) return null;
            if (!double.IsNegativeInfinity(water)) return null;
        }
        var b = new Building { What = what, Box = box, Seed = _odds.NextInt(1 << 30), Out = _rim.Out(middle), Level = level, Leveled = true };
        double r = box.Radius;
        _taken.Add(_buildings.Count, middle.X - r, middle.Y - r, middle.X + r, middle.Y + r);
        _buildings.Add(b);
        return b;
    }

    /// <summary>Against the front wall, to the left of the door or the right.</summary>
    private void Beside(Building b, Structure what, int side, double gap)
    {
        var (w, d) = Footprint.Of(what);
        // The door is in the middle, and people stand to the left of it.
        double room = b.Box.HalfWidth - w / 2 - 0.2, off = side > 0 ? Math.Max(room, 3.6) : room;
        if (off < w / 2 + 0.7) return;
        Try(what, b.Box.At(side * off, b.Box.HalfDepth + gap + d / 2), b.Box.Front, fromWays: -0.6);
    }

    /// <summary>Along one of the side walls, or else at the back.</summary>
    private void Along(Building b, Structure what)
    {
        var (w, d) = Footprint.Of(what);
        int first = Odds(0.5) ? 1 : -1;
        double along = b.Box.HalfDepth > w ? (_odds.NextDouble() - 0.5) * (b.Box.HalfDepth - w / 2) : 0;
        foreach (int side in new[] { first, -first })
            if (Try(what, b.Box.At(side * (b.Box.HalfWidth + 0.35 + d / 2), along), b.Box.Side * side) != null) return;
        Try(what, b.Box.At((_odds.NextDouble() - 0.5) * Math.Max(0, b.Box.HalfWidth - w / 2), -b.Box.HalfDepth - 0.35 - d / 2), -b.Box.Front);
    }

    /// <summary>Benches looking at something worth looking at.</summary>
    private void SitAround(Building b)
    {
        double away = Math.Max(b.Box.HalfWidth, b.Box.HalfDepth) + (b.What == Structure.Fountain ? 3.4 : 2.6);
        for (int k = 0; k < 4; k++)
        {
            if (!Odds(0.75)) continue;
            P2 way = (b.Box.Front * Math.Cos(Math.PI / 4 + k * Math.PI / 2) + b.Box.Side * Math.Sin(Math.PI / 4 + k * Math.PI / 2)).Unit;
            Try(Structure.Bench, b.Box.Middle + way * away, -way, OnTheSquare);
        }
    }

    private void FurnishSquare()
    {
        Box2 square = _square.Box;
        if (_place.Population >= 700)
        {
            // In full view, but not in the way.
            for (int i = 0; i < 40; i++)
            {
                P2 at = square.At((_odds.NextDouble() * 2 - 1) * square.HalfWidth, (_odds.NextDouble() * 2 - 1) * square.HalfDepth);
                if (Shape.Inside(_square.Outline, at, 5) && Try(Structure.Pillory, at, (square.Middle - at).Unit, OnTheSquare) != null) break;
            }
        }
        var ring = _square.Outline;
        for (int i = 0; i < ring.Count; i++)
        {
            P2 a = ring[i], b = ring[(i + 1) % ring.Count], way = b - a;
            double length = way.Length;
            if (length < 6) continue;
            for (double s = 4 + 6 * _odds.NextDouble(); s < length - 3; s += 14 + 16 * _odds.NextDouble())
            {
                P2 inward = way.Unit.Left;
                if ((square.Middle - a).Dot(inward) < 0) inward = -inward;
                Try(_place.Population >= 700 && Odds(0.35) ? Wares() : Structure.Bench, a + way.Unit * s + inward * 2.4, inward, OnTheSquare);
            }
        }
        if (_place.Population < 700) return;
        // What the stalls have sold from, behind them.
        foreach (Building stall in _buildings.Where(b => b.What == Structure.MarketStall && !b.Gone).ToList())
            if (Odds(0.3)) Try(Wares(), stall.Box.At(0.3, -stall.Box.HalfDepth - 1.7), -stall.Box.Front, OnTheSquare);
    }

    /// <summary>Cargo along the landward side of a quay, where the cranes leave room.</summary>
    private void LoadQuay(Building quay)
    {
        for (double s = -quay.Box.HalfWidth + 3; s < quay.Box.HalfWidth - 3; s += 5.5 + 5 * _odds.NextDouble())
        {
            if (!Odds(0.6)) continue;
            Structure what = Odds(0.18) ? Structure.TimberStack : Odds(0.12) ? Structure.HandCart : Wares();
            if (Try(what, quay.Box.At(s, -quay.Box.HalfDepth + 1.5), quay.Box.Front, on: Structure.Quay) is { } cargo) cargo.Level = quay.Level;
        }
    }

    /// <summary>Racks of drying fish on the shore where the boats land.</summary>
    private void DryFish(Building jetty)
    {
        P2 foot = jetty.Box.Middle - jetty.Box.Front * jetty.Box.HalfDepth;
        for (int k = 0; k < 5; k++)
        {
            P2 at = foot - jetty.Box.Front * (6 + 7 * _odds.NextDouble()) + jetty.Box.Side * ((_odds.NextDouble() - 0.5) * 34);
            Try(Odds(0.75) ? Structure.FishRack : Structure.Barrels, at, jetty.Box.Side, 0.6);
        }
    }
}
