namespace PlanetGen.Core.Landscape.Towns;

/// <summary>What lies behind the houses, and outside the town.</summary>
internal sealed partial class TownDraft
{
    /// <summary>How far houses go on along a road past the edge, metres.</summary>
    private double Suburb => _walled ? Math.Clamp(50 + 1.05 * Math.Sqrt(_place.Population), 80, 330) : 130;

    private void BuildOutskirts()
    {
        if (_place.Population < 220) return;
        int mills = Math.Clamp(_place.Population / 3500 + 1, 1, 9);
        var stands = new List<P2>();
        // High and open: every direction has its best place, and the best of those are taken.
        var places = new List<(double Score, P2 At)>();
        double home = _site.Height(default);
        for (int i = 0; i < 40; i++)
        {
            double angle = 2 * Math.PI * (i + Geo.Hash(_place.Seed, i, 31) * 0.7) / 40, best = double.MinValue;
            P2 at = default;
            for (int k = 0; k < 4; k++)
            {
                P2 p = P2.Polar(angle, _rim.At(angle) + 45 + k * 42);
                if (Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) > _site.Extent - 40) continue;
                double h = _site.Height(p), slope = _site.Slope(p, design: false).Length;
                if (h < 2 || slope > 0.16) continue;
                double score = h - home - k * 1.5 - 60 * Math.Max(0, slope - 0.06);
                if (score > best) { best = score; at = p; }
            }
            if (best > double.MinValue) places.Add((best, at));
        }
        foreach (var (_, at) in places.OrderByDescending(p => p.Score))
        {
            if (mills == 0) break;
            var box = BoxOf(Structure.Windmill, at, P2.Polar(4 + _rng.Range(-0.4, 0.4), 1));
            if (stands.Any(s => (s - at).Length < 90) || !Open(box.Grown(3), 3, 8) || (_castle != null && (at - _castle.Box.Middle).Length < _castle.Box.HalfWidth + 40)) continue;
            Put(Structure.Windmill, box);
            Pad(box, 3);
            stands.Add(at);
            mills--;
        }
    }

    // ---- Yards ------------------------------------------------------------------------------------

    private static bool IsHome(Structure what) => what is Structure.Cottage or Structure.TownHouse or Structure.TerracedHouse
        or Structure.MerchantHouse or Structure.Longhouse or Structure.PlasterHouse or Structure.Farmhouse or Structure.Inn;

    /// <summary>
    /// Gives every house the ground behind it as far as the next thing: a yard with a shed by the
    /// market, a garden by the wall, a long croft in a village.
    /// </summary>
    private void LayYards()
    {
        var plots = new List<Box2>();
        var at = new Buckets(_site.Extent, 20);
        int houses = _buildings.Count;
        for (int i = 0; i < houses; i++)
        {
            Building b = _buildings[i];
            if (b.Gone || b.Street < 0 || !IsHome(b.What) || b.Level == 0) continue;
            P2 back = -b.Box.Front, rear = b.Box.Middle + back * b.Box.HalfDepth;
            bool open = Rural || b.Out > 1;
            double most = open ? 38 + 30 * Geo.Hash(b.Seed, 1) : 22 + 22 * Math.Clamp(b.Out, 0, 1), depth = 0;
            double width = 2 * b.Box.HalfWidth + (open ? 4 : 0);
            while (depth < most)
            {
                P2 p = rear + back * (depth + 2);
                if (_ways.Gap(p, 2) < 1 || _site.Roads.Gap(p, 2) < 1.5 || _site.Water.Gap(p, 3) < 2.5 || _site.Height(p) < 1 || Taken(p, 1)) break;
                int hit = Under(p, 0.5, i);
                if (hit >= 0)
                {
                    // Neighbours back to back share what is between them.
                    if (_buildings[hit].Street >= 0) depth *= 0.5;
                    break;
                }
                depth += 2;
            }
            if (_walled && !open && _rim.Room(rear + back * depth) < 7) continue;
            depth -= 0.4;
            Box2 plot = default;
            bool fits = false;
            for (int k = 0; k < 5 && depth > 3.5 && !fits; k++, depth *= 0.72)
            {
                plot = new Box2(rear + back * (depth / 2), back, width - 0.3, depth);
                fits = !Crowded(plot, i);
            }
            if (!fits) continue;
            depth = 2 * plot.HalfDepth;
            at.Add(plots.Count, plot.Middle.X - plot.Radius, plot.Middle.Y - plot.Radius, plot.Middle.X + plot.Radius, plot.Middle.Y + plot.Radius);
            plots.Add(plot);
            Furnish(b, plot, depth, open);
        }

        // The house whose ground a point is on, or -1.
        int Under(P2 p, double margin, int self)
        {
            if (_taken[_taken.Index(p.X), _taken.Index(p.Y)] is { } list)
                foreach (int k in list)
                    if (k != self && !_buildings[k].Gone && _buildings[k].Box.Contains(p, margin)) return k;
            return -1;
        }

        bool Crowded(in Box2 plot, int self)
        {
            int x1 = at.Index(plot.Middle.X + plot.Radius), y1 = at.Index(plot.Middle.Y + plot.Radius);
            for (int y = at.Index(plot.Middle.Y - plot.Radius); y <= y1; y++)
                for (int x = at.Index(plot.Middle.X - plot.Radius); x <= x1; x++)
                    if (at[x, y] is { } list)
                        foreach (int k in list) if (plots[k].Overlaps(plot, 0.25)) return true;
            // Houses may touch the yard's sides, not stand in it.
            return !Free(plot, 0.9) || !_ways.Clear(plot, 0) || !_site.Roads.Clear(plot, 0.3) || !_site.Water.Clear(plot, 1);
        }
    }

    private void Furnish(Building house, Box2 plot, double depth, bool open)
    {
        double pick = Geo.Hash(house.Seed, 2), far = house.Out;
        Cover near = _climate switch
        {
            Climate.Hot => pick < 0.78 ? Cover.Dirt : Cover.Garden,
            Climate.Cold => pick < 0.5 ? Cover.Dirt : pick < 0.8 ? Cover.Garden : Cover.Pasture,
            _ => pick < 0.62 - 0.4 * Math.Min(far, 1) ? Cover.Dirt : pick < 0.92 ? Cover.Garden : Cover.Orchard
        };
        P2 back = plot.Front;
        if (open && depth > 24)
        {
            // A croft: kitchen garden by the door, then a strip of whatever the family lives on.
            double split = 9 + 5 * Geo.Hash(house.Seed, 3);
            AddPatch(near == Cover.Orchard ? Cover.Garden : near, Slice(0, split), back);
            double what = Geo.Hash(house.Seed, 4);
            Cover beyond = _climate switch
            {
                Climate.Hot => what < 0.6 ? Cover.Orchard : Cover.Vineyard,
                Climate.Cold => what < 0.6 ? Cover.Pasture : Cover.Barley,
                _ => what < 0.34 ? Cover.Orchard : what < 0.60 ? Cover.Pasture : what < 0.75 ? Cover.Beans : what < 0.9 ? Cover.Garden : Cover.Flax
            };
            AddPatch(beyond, Slice(split, depth), back);
        }
        else AddPatch(near, plot.Corners(), back);

        if (Geo.Hash(house.Seed, 5) < (open ? 0.5 : 0.24) && depth > 6)
        {
            double side = (Geo.Hash(house.Seed, 6) < 0.5 ? 1 : -1) * Math.Max(0, plot.HalfWidth - 2.2);
            var shed = BoxOf(Structure.Shed, plot.At(side, -plot.HalfDepth + 2.4), -back);
            Raise(Structure.Shed, shed);
        }
        if (house.What == Structure.Farmhouse && depth > 16 && Geo.Hash(house.Seed, 7) < 0.6)
            Raise(Structure.Haystack, BoxOf(Structure.Haystack, plot.At(plot.HalfWidth * 0.5, -plot.HalfDepth + 9), back));

        // One side and the end; the neighbour sees to the other.
        double fence = Geo.Hash(house.Seed, 8);
        if (fence > (open ? 0.9 : 0.25 + 0.5 * far)) return;
        Structure kind = _climate == Climate.Hot || (!open && far < 0.4) ? Structure.StoneWall : open && fence < 0.45 ? Structure.Hedge : Structure.Fence;
        AddBoundary(kind, plot.Corner(1), plot.Corner(2));
        if (depth > 9) AddBoundary(kind, plot.Corner(0), plot.Corner(1));

        P2[] Slice(double from, double to) => new[]
        {
            plot.At(-plot.HalfWidth, to - plot.HalfDepth), plot.At(plot.HalfWidth, to - plot.HalfDepth),
            plot.At(plot.HalfWidth, from - plot.HalfDepth), plot.At(-plot.HalfWidth, from - plot.HalfDepth)
        };
    }

    /// <summary>Puts up something small where the ground already is what it is going to be.</summary>
    private void Raise(Structure what, Box2 box)
    {
        if (!Free(box) || !_ways.Clear(box, 0.3) || !_site.Roads.Clear(box, 0.5)) return;
        double level = _site.Finished(box.Middle, out double water), lowest = level, highest = level;
        if (!double.IsNegativeInfinity(water)) return;
        for (int i = 0; i < 8; i++)
        {
            P2 c = i < 4 ? box.Corner(i) : (box.Corner(i) + box.Corner(i + 1)) * 0.5;
            _site.Bounds(c, out double low, out double high);
            if (high - low > 0.35) low = high = _site.Finished(c, out _);
            lowest = Math.Min(lowest, low);
            highest = Math.Max(highest, high);
        }
        if (highest - lowest > 0.7 || _site.Dug(box.Middle, level) > MostDug + 0.5) return;
        Put(what, box).Level = level;
    }

    // ---- Pastures ---------------------------------------------------------------------------------

    private readonly List<Patch> _pastures = new();

    /// <summary>
    /// The woods near a town went into its stoves long ago. Fields are laid out in blocks that keep
    /// clear of it, so all around is grass as far as the first of them.
    /// </summary>
    private void LayPastures()
    {
        // As far out as a block of fields may be missing: see Countryside.LayFields.
        double reach = 1.12 * _radius + 25 + 230;
        int around = Math.Clamp((int)Math.Round(2 * Math.PI * (_radius + 120) / 105), 8, 160);
        double Turn(int i) => 2 * Math.PI * (i + 0.3 * (Geo.Hash(_place.Seed, i % around, 811) - 0.5)) / around;
        P2 Point(int i, double t)
        {
            double angle = Turn(i), rim = _rim.At(angle) + 1;
            double far = Math.Max(rim + 100, reach) * (0.94 + 0.16 * Geo.Hash(_place.Seed, i % around, 812));
            return P2.Polar(angle, rim + (far - rim) * t);
        }
        for (int i = 0; i < around; i++)
        {
            double depth = Point(i, 1).Length - Point(i, 0).Length;
            int rings = Math.Clamp((int)Math.Round(depth / 120), 1, 6);
            for (int k = 0; k < rings; k++)
            {
                double near = k / (double)rings, far = (k + 1) / (double)rings;
                P2[] c = { Point(i, near), Point(i, far), Point(i + 1, far), Point(i + 1, near) };
                P2 middle = Shape.Middle(c);
                if (c.Append(middle).Any(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) > _site.Extent - 2 * _site.Step || _site.Wet(p, 4) || _site.Height(p) < 2.5)) continue;
                if (_site.Slope(middle, design: false).Length > 0.38) continue;
                double pick = Geo.Hash(_place.Seed, i, 813 + k);
                Cover cover = pick < 0.62 ? Cover.Pasture : pick < 0.86 ? Cover.Meadow : k == 0 && _walled ? Cover.Garden : Cover.Fallow;
                // Counter-clockwise from above, like every patch.
                _pastures.Add(new Patch(cover, World(new[] { c[0], c[1], c[2], c[3] }), _site.Heading(middle, middle.Left), (int)(Geo.Hash(_place.Seed, i, 830 + k) * (1 << 30))));
            }
        }
    }

    // ---- Paving -----------------------------------------------------------------------------------

    private void LayPaving()
    {
        bool rich = _place.Population > 9000, dry = _climate == Climate.Hot;
        Cover main = _walled && !dry ? Cover.Cobbles : Cover.Dirt;
        Cover square = _square.Kind == LotKind.Green ? Cover.Meadow : rich ? Cover.Flagstones : dry ? Cover.Dirt : Cover.Cobbles;
        AddPatch(square, Shape.Fewer(_square.Outline, 8), -_square.Box.Side);

        foreach (Street s in _streets.OrderByDescending(s => s.Half).ThenBy(s => s.Id))
        {
            if (s.Line.Count < 2 || (s.Outside && !s.Own) || s.Way == Way.Square) continue;
            Cover surface = s.Way switch
            {
                Way.Road => main,
                Way.Bank or Way.Close => _place.Population > 2500 && !dry ? Cover.Cobbles : Cover.Dirt,
                Way.Street => _place.Population > 5000 && !dry && _rim.Out(s.Line[s.Line.Count / 2]) < 0.6 ? Cover.Cobbles : Cover.Dirt,
                Way.Ring => Cover.Dirt,
                _ => _climate == Climate.Timber && Geo.Hash(_place.Seed, s.Id, 41) < 0.35 ? Cover.Mud : Cover.Dirt
            };
            foreach (var part in s.Way == Way.Road ? new List<List<P2>> { s.Line } : Parts(s.Line, Passable, 3))
                _lanes.Add(new Lane(World(part), s.Half, surface));
        }

        // Low shores wind more than the coarse grid knows. A lane ends where the water begins.
        bool Passable(P2 p)
        {
            if (_site.Height(p) > 2.5 && _site.Water.Gap(p, 3) >= 3 && _site.LakeGap(p, out _) >= 3) return true;
            _site.Finished(p, out double water);
            return double.IsNegativeInfinity(water);
        }
    }
}
