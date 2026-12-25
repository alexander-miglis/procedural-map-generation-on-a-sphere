using System.Diagnostics;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Geometry;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Civilization;

/// <summary>
/// Settles a planet, in the order it happened: people stop where the land feeds them and goods
/// change hands, tracks join neighbours, some places grow into cities because the tracks already
/// lead there, and the busiest tracks get paved.
/// </summary>
internal sealed class CivilizationBuilder
{
    private const double RadiusKm = 6371.0;
    private const double RadiusM = 6371000.0;

    private readonly Planet _planet;
    private readonly SphereMesh _mesh;
    private readonly IGround _ground;
    private readonly RiverNetwork _waters;
    private readonly CivilizationOptions _options;
    private readonly List<(string, TimeSpan)> _timings = new();

    private readonly double[] _river;      // 0..1, biggest river touching the region
    private readonly bool[] _coastal;      // land beside a sea big enough to sail
    private readonly bool[] _sailable;
    private readonly double[] _fertility;  // 0..1
    private readonly double _gradientScale;

    public CivilizationBuilder(Planet planet, IGround ground, RiverNetwork rivers, CivilizationOptions options)
    {
        _planet = planet;
        _mesh = planet.Mesh;
        _ground = ground;
        _waters = rivers;
        _options = options;
        int n = _mesh.RegionCount;
        _river = new double[n];
        _coastal = new bool[n];
        _sailable = new bool[n];
        _fertility = new double[n];

        var slopes = new List<double>();
        for (int r = 0; r < n; r++)
            if (IsLand(r)) slopes.Add(planet.RegionGradient[r].Length);
        slopes.Sort();
        _gradientScale = slopes.Count > 0 ? Math.Max(slopes[slopes.Count * 6 / 10], 1e-6) : 1;
    }

    public Civilization Build()
    {
        Time("Fertility", Survey);
        var sites = Time("Sites", ChooseSites);
        sites = Time("Siting", () => PlaceOnGround(sites));
        Time("Reach", () => GiveUpTheUnreachable(sites));
        var (realms, regionRealm) = Time("Realms", () => FoundRealms(sites.Where(s => !s.GivenUp).ToList()));
        var settlements = Time("Names", () => Christen(sites, regionRealm));
        var roads = Time("Roads", () => BuildRoads(settlements));
        var lanes = Time("Sea lanes", () => BuildSeaLanes(settlements));

        return new Civilization
        {
            Planet = _planet,
            Realms = realms,
            Settlements = settlements,
            Roads = roads,
            SeaLanes = lanes,
            RegionRealm = regionRealm,
            RegionFertility = _fertility,
            StageTimings = _timings
        };
    }

    private T Time<T>(string name, Func<T> work)
    {
        var sw = Stopwatch.StartNew();
        T result = work();
        _timings.Add((name, sw.Elapsed));
        return result;
    }

    private void Time(string name, Action work) => Time<object?>(name, () => { work(); return null; });

    private bool IsLand(int r) => _planet.RegionElevation[r] >= 0;

    private bool IsFrozen(int r) => _planet.RegionTemperature[r] < 0.10;

    // ---------------------------------------------------------------- where the land is good

    private void Survey()
    {
        int n = _mesh.RegionCount;

        // Seas worth a harbour. A lake three cells wide has nowhere to sail to.
        var component = new int[n];
        Array.Fill(component, -1);
        var stack = new Stack<int>();
        for (int start = 0; start < n; start++)
        {
            if (IsLand(start) || IsFrozen(start) || component[start] >= 0) continue;
            var members = new List<int>();
            component[start] = start;
            stack.Push(start);
            while (stack.TryPop(out int r))
            {
                members.Add(r);
                foreach (int nb in _mesh.NeighborsOf(r))
                {
                    if (component[nb] >= 0 || IsLand(nb) || IsFrozen(nb)) continue;
                    component[nb] = start;
                    stack.Push(nb);
                }
            }
            if (members.Count >= 40)
                foreach (int r in members) _sailable[r] = true;
        }

        // Discharge spans four decades, so river size is a matter of its logarithm.
        const double least = 0.35;
        double span = Math.Log(Math.Max(_planet.MaxSideFlow, least * 10) / least);
        for (int s = 0; s < _mesh.SideCount; s++)
        {
            double flow = _planet.SideFlow[s];
            if (flow < least || !_planet.TriangleIsRiver[s / 3]) continue;
            double size = Math.Clamp(Math.Log(flow / least) / span, 0, 1);
            int a = _mesh.SideBeginRegion(s), b = _mesh.SideEndRegion(s);
            _river[a] = Math.Max(_river[a], size);
            _river[b] = Math.Max(_river[b], size);
        }

        for (int r = 0; r < n; r++)
        {
            if (!IsLand(r) || IsFrozen(r)) continue;
            foreach (int nb in _mesh.NeighborsOf(r))
                if (_sailable[nb]) { _coastal[r] = true; break; }

            double t = _planet.RegionTemperature[r], m = _planet.RegionMoisture[r];
            double steep = _planet.RegionGradient[r].Length / _gradientScale;
            double warmth = Math.Exp(-Math.Pow((t - 0.60) / 0.27, 2));
            // A big river waters a desert as well as rain would.
            double wet = Math.Max(Smooth(0.12, 0.42, m), 0.9 * _river[r]) * (1 - 0.55 * Smooth(0.80, 1.0, m));
            double level = 1 / (1 + 0.35 * steep * steep);
            double height = 1 - 0.8 * Smooth(0.25, 0.6, _planet.RegionElevation[r]);
            _fertility[r] = Math.Clamp(warmth * wet * level * height, 0, 1);
        }
    }

    /// <summary>How likely a town is to grow here: food, then trade.</summary>
    private double Pull(int r)
    {
        double trade = 0.45 * _river[r] + (_coastal[r] ? 0.30 : 0) + (_coastal[r] && _river[r] > 0.15 ? 0.30 : 0);
        return _fertility[r] + trade * (0.25 + _fertility[r]);
    }

    // ---------------------------------------------------------------- choosing sites

    private sealed class Site
    {
        public int Region;
        public SettlementRank Rank;
        public double Pull;
        public Vec3 Position, Seaward, Riverward;
        public bool Placed, GivenUp;
    }

    private List<Site> ChooseSites()
    {
        var rng = new Rng(_planet.Options.Seed * 7919 + 17);
        var ranked = new List<(int Region, double Score)>();
        for (int r = 0; r < _mesh.RegionCount; r++)
        {
            double jitter = rng.Range(0.75, 1.25);
            double score = Pull(r) * jitter;
            if (IsLand(r) && score > 0.16) ranked.Add((r, score));
        }
        ranked.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.Region.CompareTo(b.Region));

        double density = Math.Clamp(_options.SettlementDensity, 0.05, 4);
        double shrink = 1 / Math.Sqrt(density);
        var sites = new List<Site>();
        var claimed = new bool[_mesh.RegionCount];

        // Cities first and far apart, then towns in what is left. Good land carries towns closer
        // together: a poor valley's one market serves a wider country.
        var cityClaim = new bool[_mesh.RegionCount];
        foreach (var (region, score) in ranked)
        {
            if (score < 0.55) break;
            if (cityClaim[region]) continue;
            Claim(cityClaim, region, 430 * shrink);
            Claim(claimed, region, 95 * shrink);
            sites.Add(new Site { Region = region, Rank = SettlementRank.City, Pull = score });
        }
        foreach (var (region, score) in ranked)
        {
            if (claimed[region]) continue;
            Claim(claimed, region, Math.Clamp(150 - 75 * score, 70, 150) * shrink);
            sites.Add(new Site { Region = region, Rank = SettlementRank.Town, Pull = score });
        }
        return sites;
    }

    /// <summary>Marks every region within a distance of one, so nothing else settles there.</summary>
    private void Claim(bool[] claimed, int center, double km)
    {
        double cos = Math.Cos(km / RadiusKm);
        Vec3 c = _mesh.RegionXyz[center];
        var frontier = new Queue<int>();
        var seen = new HashSet<int> { center };
        frontier.Enqueue(center);
        while (frontier.TryDequeue(out int r))
        {
            claimed[r] = true;
            foreach (int nb in _mesh.NeighborsOf(r))
                if (seen.Add(nb) && _mesh.RegionXyz[nb].Dot(c) >= cos) frontier.Enqueue(nb);
        }
    }

    // ---------------------------------------------------------------- finding the actual spot

    private const double ClosestTownsMeters = 7000;

    private List<Site> PlaceOnGround(List<Site> sites)
    {
        var homes = new SphereIndex<int>(120_000);
        foreach (Site site in sites) homes.Add(_mesh.RegionXyz[site.Region], site.Region);
        Parallel.For(0, sites.Count, i =>
        {
            Site site = sites[i];
            var rng = new Rng(_planet.Options.Seed ^ (site.Region * 486187739));
            site.Placed = (_coastal[site.Region] && PlacePort(site, rng))
                       || (_river[site.Region] > 0.05 && PlaceByRiver(site, homes))
                       || PlaceInland(site, rng);
            if (site.Placed) FindMarket(site);
        });

        // Each looked for its own best spot, so two may have found the same one. The better site
        // comes first in the list and keeps it.
        var taken = new SphereIndex<int>(10_000);
        var kept = new List<Site>();
        foreach (Site site in sites)
        {
            if (!site.Placed || taken.Near(site.Position, ClosestTownsMeters).Any()) continue;
            taken.Add(site.Position, site.Region);
            kept.Add(site);
        }
        return kept;
    }

    /// <summary>
    /// Nobody builds a town above this, metres. It is high because the planet is: half of its people live
    /// above two thousand.
    /// </summary>
    private const double HighestTownMeters = 7000;

    /// <summary>
    /// Nobody stays where nobody can come. A place needs a road to some others, or ships: a few alone on an
    /// island with no harbour among them have neither.
    /// </summary>
    private void GiveUpTheUnreachable(List<Site> sites)
    {
        foreach (Site site in sites) site.GivenUp = _ground.At(site.Position, 60).HeightMeters > HighestTownMeters;
        var left = sites.Where(s => !s.GivenUp).ToList();
        var (owner, _, _) = Spread(left.Select(s => (s.Region, 0.0)).ToList(), RoadCost, LongestRoad);

        var leader = Enumerable.Range(0, left.Count).ToArray();
        int Lead(int i)
        {
            while (leader[i] != i) i = leader[i] = leader[leader[i]];
            return i;
        }
        for (int a = 0; a < owner.Length; a++)
        {
            if (owner[a] < 0) continue;
            foreach (int b in _mesh.NeighborsOf(a))
                if (owner[b] > owner[a] && !double.IsInfinity(RoadCost(a, b))) leader[Lead(owner[a])] = Lead(owner[b]);
        }
        foreach (var country in Enumerable.Range(0, left.Count).GroupBy(Lead))
            if (country.Count() < 5 && !country.Any(i => left[i].Seaward.LengthSquared > 0))
                foreach (int i in country) left[i].GivenUp = true;
    }

    /// <summary>
    /// A port wants a gentle shore with level ground behind it, deep water close in and land around
    /// to break the swell.
    /// </summary>
    private bool PlacePort(Site site, Rng rng)
    {
        Vec3 home = _mesh.RegionXyz[site.Region];
        double best = 0;
        double cell = Math.Sqrt(4 * Math.PI / _mesh.RegionCount) * RadiusM;

        for (int attempt = 0; attempt < 26; attempt++)
        {
            // March out from somewhere in the cell until the ground goes under, then close in on
            // the waterline.
            Vec3 from = Offset(home, rng.Range(0, 2 * Math.PI), cell * 0.4 * Math.Sqrt(rng.NextDouble()));
            if (_ground.At(from, 2000).HeightMeters <= 5) continue;
            double heading = rng.Range(0, 2 * Math.PI);
            double step = 1500, reached = 0;
            bool wet = false;
            while (reached < cell * 0.9)
            {
                reached += step;
                if (_ground.At(Offset(from, heading, reached), 400).HeightMeters >= 0) continue;
                wet = true;
                break;
            }
            if (!wet) continue;
            double dry = reached - step, sea = reached;
            for (int i = 0; i < 9; i++)
            {
                double mid = 0.5 * (dry + sea);
                if (_ground.At(Offset(from, heading, mid), 60).HeightMeters >= 0) dry = mid; else sea = mid;
            }

            Vec3 shore = Offset(from, heading, dry);
            GroundPoint at = _ground.At(shore, 60);
            if (at.Rocky > 0.35) continue;

            // Seaward is where the water is, not where the march happened to be heading.
            Vec3.TangentFrame(shore, out Vec3 east, out Vec3 north);
            Vec3 toWater = Vec3.Zero;
            int open = 0;
            const int spokes = 12;
            for (int i = 0; i < spokes; i++)
            {
                double a = 2 * Math.PI * i / spokes;
                bool near = _ground.At(Offset(shore, a, 350), 120).HeightMeters < 0;
                bool far = _ground.At(Offset(shore, a, 1800), 400).HeightMeters < 0;
                if (near) toWater += east * Math.Sin(a) + north * Math.Cos(a);
                if (far) open++;
            }
            if (toWater.Length < 0.8) continue;
            toWater = toWater.Normalized();
            double seaward = Math.Atan2(toWater.Dot(east), toWater.Dot(north));

            Vec3 square = Offset(shore, seaward + Math.PI, 260);
            double relief = Roughness(square, 420, out double height);
            if (height is < 1.5 or > 90) continue;
            double depth = -_ground.At(Offset(shore, seaward, 260), 120).HeightMeters;

            double shelter = 1 - Math.Abs(open / (double)spokes - 0.35) * 1.6;
            double score = (0.3 + 0.7 * Math.Clamp(shelter, 0, 1)) / (1 + relief / 25)
                         * (0.4 + 0.6 * Smooth(1, 8, depth)) * (1 - at.Rocky);
            if (score <= best) continue;
            // Last, since it is the slowest to find out: ships have to be able to come here.
            Vec3 outward = toWater.TangentTo(square).Normalized();
            if (OpenWater.Roads(_ground, square, outward) is not { } roads || OpenWater.Offing(_ground, roads, outward) == null) continue;
            best = score;
            site.Position = square;
            site.Seaward = outward;
        }
        return best > 0.03;
    }

    /// <summary>
    /// A river town stands on the bank, above the floods, where the ground is level enough to build
    /// and the river small enough to bridge.
    /// </summary>
    private bool PlaceByRiver(Site site, SphereIndex<int> homes)
    {
        Vec3 home = _mesh.RegionXyz[site.Region];
        double cell = Math.Sqrt(4 * Math.PI / _mesh.RegionCount) * RadiusM;
        var banks = new List<(double Cost, Vec3 Square, Vec3 Water)>();
        foreach (var (at, level, half) in _waters.WatersideNear(home, cell * 0.65))
        {
            if (level < 1.5 || half < 3) continue;
            double own = (at - home).LengthSquared;
            if (homes.Near(at, cell * 0.65).Any(x => (x.At - at).LengthSquared < own)) continue;
            if (_waters.LakesNear(at, 500).Any(l => Geo.Meters(l.Center, at) < l.Radius * 1.5 + 500)) continue;
            for (int side = 0; side < 8; side++)
            {
                Vec3 square = Offset(at, side * Math.PI / 4, half + 330);
                double relief = Roughness(square, 420, out double height);
                // Below the river there is nothing to keep the water out; far above it, no river town.
                double off = height - level;
                if (off is < 0 or > 45) continue;
                double cost = relief + 0.8 * Math.Abs(off - 6) - 4 * Math.Min(half, 60) / 10;
                if (cost < 130) banks.Add((cost, square, at));
            }
        }
        // Tracing the rivers round a place is slow, so the best bank is tried first and the rest only if it fails.
        foreach (var (_, square, water) in banks.OrderBy(b => b.Cost).Take(12))
        {
            if (OnAnotherRiver(square)) continue;
            site.Position = square;
            site.Riverward = (water - square).TangentTo(square).Normalized();
            return true;
        }
        return false;
    }

    /// <summary>
    /// Where two rivers run side by side, the bank of one may be the bed of the other. And where one has
    /// cut itself a gorge, its walls reach far out to both sides: nobody builds on those.
    /// </summary>
    private bool OnAnotherRiver(Vec3 square)
    {
        double here = _ground.At(square, 60).HeightMeters;
        foreach (var (at, level, half) in _waters.WatersideNear(square, 9000))
        {
            double meters = Geo.Meters(at, square);
            if (meters < half + 200 || here - level > 0.2 * meters) return true;
        }
        return _waters.RunsWithin(square, 200);
    }

    private bool PlaceInland(Site site, Rng rng)
    {
        Vec3 home = _mesh.RegionXyz[site.Region];
        double cell = Math.Sqrt(4 * Math.PI / _mesh.RegionCount) * RadiusM;
        var fields = new List<(double Cost, Vec3 Square)>();
        for (int attempt = 0; attempt < 20; attempt++) Try(rng, 0.42);
        // In the mountains there is a level place somewhere, but it takes some finding.
        if (fields.Count == 0 || fields.Min(f => f.Cost) > 60)
        {
            var search = new Rng(_planet.Options.Seed * 7919 + site.Region);
            for (int attempt = 0; attempt < 90 && (fields.Count == 0 || fields.Min(f => f.Cost) > 60); attempt++) Try(search, 0.55);
        }
        void Try(Rng rng, double reach)
        {
            Vec3 p = Offset(home, rng.Range(0, 2 * Math.PI), cell * reach * Math.Sqrt(rng.NextDouble()));
            double relief = Roughness(p, 450, out double height);
            if (height < 4) return;
            // Level ground first; of two level places, the lower one has the water.
            double cost = relief + 0.02 * height + (height > HighestTownMeters ? 150 : 0);
            if (cost < 260) fields.Add((cost, p));
        }

        site.Seaward = site.Riverward = Vec3.Zero;
        foreach (var (_, square) in fields.OrderBy(f => f.Cost))
        {
            if (OnAnotherRiver(square)) continue;
            site.Position = square;
            return true;
        }
        return false;
    }

    /// <summary>How much the ground of a market may rise and fall before people look for a better one, metres.</summary>
    private const double EvenMarket = 11;

    /// <summary>
    /// The sites were judged from half a kilometre away, and that misses a cliff right in the middle. Where
    /// there is one the market moves to an evener spot close by, and the town and its roads with it.
    /// </summary>
    private void FindMarket(Site site)
    {
        Vec3 first = site.Position, water = site.Seaward + site.Riverward;
        double least = Unevenness(first, out double here), bearing = 0;
        if (least <= EvenMarket) return;
        bool ashore = water.LengthSquared > 0;
        if (ashore)
        {
            Vec3.TangentFrame(first, out Vec3 east, out Vec3 north);
            bearing = Math.Atan2(water.Dot(east), water.Dot(north));
        }
        var spots = new List<(double Cost, Vec3 At)>();
        for (int ring = 1; ring <= 6; ring++)
            for (int i = 0; i < 12; i++)
            {
                double way = bearing + i * Math.PI / 6, meters = 75 * ring;
                // Along the water and not away from it, or the harbour would lie outside the town.
                if (ashore && Math.Abs(Math.Cos(way - bearing)) * meters > 80) continue;
                Vec3 at = Offset(first, way, meters);
                double uneven = Unevenness(at, out double height);
                if (height < Math.Max(1.5, ashore ? here - 6 : 0) || (ashore && height > here + 25) || uneven > 0.7 * least) continue;
                spots.Add((uneven + 0.015 * meters, at));
            }
        foreach (var (_, at) in spots.OrderBy(s => s.Cost).Take(8))
        {
            if (site.Seaward.LengthSquared > 0)
            {
                Vec3 outward = site.Seaward.TangentTo(at).Normalized();
                if (OpenWater.Roads(_ground, at, outward) is not { } roads || OpenWater.Offing(_ground, roads, outward) == null) continue;
                site.Seaward = outward;
            }
            else if (OnAnotherRiver(at)) continue;
            if (site.Riverward.LengthSquared > 0) site.Riverward = site.Riverward.TangentTo(at).Normalized();
            site.Position = at;
            return;
        }
    }

    /// <summary>Spread of ground height over a market and the houses around it, metres.</summary>
    private double Unevenness(Vec3 center, out double height)
    {
        height = _ground.At(center, 12).HeightMeters;
        double lo = height, hi = height;
        for (int i = 0; i < 16; i++)
        {
            double h = _ground.At(Offset(center, i * Math.PI / 4 + (i >> 3) * 0.4, i < 8 ? 35 : 75), 12).HeightMeters;
            lo = Math.Min(lo, h);
            hi = Math.Max(hi, h);
        }
        return hi - lo;
    }

    /// <summary>Spread of ground height over a site, metres.</summary>
    private double Roughness(Vec3 center, double radius, out double height)
    {
        height = _ground.At(center, 60).HeightMeters;
        double lo = height, hi = height;
        for (int i = 0; i < 6; i++)
        {
            double h = _ground.At(Offset(center, i * Math.PI / 3, radius), 120).HeightMeters;
            lo = Math.Min(lo, h);
            hi = Math.Max(hi, h);
        }
        return hi - lo;
    }

    /// <summary>The point a distance away on a heading, clockwise from north.</summary>
    private static Vec3 Offset(Vec3 p, double heading, double meters)
    {
        Vec3.TangentFrame(p, out Vec3 east, out Vec3 north);
        double a = meters / RadiusM;
        return (p * Math.Cos(a) + (east * Math.Sin(heading) + north * Math.Cos(heading)) * Math.Sin(a)).Normalized();
    }

    // ---------------------------------------------------------------- realms

    private (List<Realm>, int[] RegionRealm) FoundRealms(List<Site> sites)
    {
        var rng = new Rng(_planet.Options.Seed * 104729 + 5);
        var capitals = new List<int>();
        double cos = Math.Cos(1700 / RadiusKm);
        for (int i = 0; i < sites.Count; i++)
        {
            if (sites[i].Rank != SettlementRank.City) continue;
            if (capitals.Any(c => sites[c].Position.Dot(sites[i].Position) > cos)) continue;
            capitals.Add(i);
            sites[i].Rank = SettlementRank.Capital;
        }

        // Borders fall where two crowns' reach runs out: mountains and water slow a tax collector.
        var seeds = capitals.Select(c => (sites[c].Region, 0.0)).ToList();
        var (owner, _, _) = Spread(seeds, (a, b) =>
        {
            double km = Km(a, b);
            return IsLand(b) ? km * (1 + 1.5 * Steepness(b)) : IsFrozen(b) ? double.PositiveInfinity : km * 2.5;
        }, 6000);
        for (int r = 0; r < owner.Length; r++)
            if (!IsLand(r)) owner[r] = -1;

        uint[] tinctures = { 0xA3262A, 0x24508C, 0x2F6B3A, 0x5B2A6E, 0x1E1E22, 0xB8862B, 0xD9D4C5, 0x8C4A1F };
        var names = new PlaceNames(_planet.Options.Seed * 31 + 7);
        var realms = capitals.Select((c, id) =>
        {
            int first = rng.NextInt(tinctures.Length);
            int second = (first + 1 + rng.NextInt(tinctures.Length - 1)) % tinctures.Length;
            return new Realm
            {
                Id = id, Capital = c, Culture = (Culture)TongueOf(id), Name = names.Realm(TongueOf(id)),
                Primary = tinctures[first], Secondary = tinctures[second]
            };
        }).ToList();

        return (realms, owner);
    }

    private int TongueOf(int realm)
        => realm < 0 ? 0 : new Rng(_planet.Options.Seed * 613 + realm).NextInt(PlaceNames.TongueCount);

    private List<Settlement> Christen(List<Site> sites, int[] regionRealm)
    {
        var names = new PlaceNames(_planet.Options.Seed * 131 + 3);
        var rng = new Rng(_planet.Options.Seed * 257 + 11);
        var result = new List<Settlement>(sites.Count);
        for (int i = 0; i < sites.Count; i++)
        {
            Site s = sites[i];
            int realm = regionRealm[s.Region];
            double size = Math.Clamp(s.Pull, 0.15, 1.4) * rng.Range(0.7, 1.4);
            int population = s.Rank switch
            {
                SettlementRank.Capital => (int)(26000 + 34000 * size),
                SettlementRank.City => (int)(7000 + 15000 * size),
                _ => (int)(500 + 3600 * size * size)
            };
            bool river = s.Riverward.LengthSquared > 0;
            string name = names.Settlement(TongueOf(realm), s.Seaward.LengthSquared > 0, river, _planet.RegionElevation[s.Region] > 0.25);
            // It has had its name all the same, so that the others keep theirs.
            if (s.GivenUp) continue;
            result.Add(new Settlement
            {
                Id = result.Count, Region = s.Region, Position = s.Position, Rank = s.Rank, Population = population,
                Realm = realm, Culture = (Culture)TongueOf(realm), Seaward = s.Seaward, Riverward = s.Riverward, Name = name
            });
        }
        return result;
    }

    // ---------------------------------------------------------------- routes

    /// <summary>How far a road goes from a place before it gives up, in kilometres of easy going.</summary>
    private const double LongestRoad = 700;

    private double RoadCost(int a, int b)
    {
        if (!IsLand(b) || IsFrozen(b)) return double.PositiveInfinity;
        // Desert and jungle are slow going as well as slopes.
        double wild = 1 + 0.6 * (1 - Math.Min(1, _fertility[b] * 2.5));
        return Km(a, b) * wild * (1 + 1.2 * Steepness(b));
    }

    private List<Route> BuildRoads(List<Settlement> settlements)
    {
        var seeds = settlements.Select(s => (s.Region, 0.0)).ToList();
        double directness = Math.Clamp(1 + 0.55 / Math.Clamp(_options.RoadDensity, 0.1, 5), 1.05, 6);
        var roads = Connect(settlements.Count, seeds, RoadCost, LongestRoad, directness);
        Travel(roads, settlements, s => s.Population, 7);

        // What gets paved is decided by rank among roads, so every planet has all three kinds.
        var byTraffic = roads.Select(r => r.Traffic).OrderBy(x => x).ToArray();
        if (byTraffic.Length > 0)
        {
            double paved = byTraffic[(int)(byTraffic.Length * 0.86)], kept = byTraffic[(int)(byTraffic.Length * 0.45)];
            foreach (Route r in roads)
                r.Grade = r.Traffic >= paved ? RoadGrade.Highway : r.Traffic >= kept ? RoadGrade.Road : RoadGrade.Track;
        }
        return roads;
    }

    private List<Route> BuildSeaLanes(List<Settlement> settlements)
    {
        var ports = settlements.Where(s => s.IsPort).ToList();
        if (ports.Count < 2 || _options.SeaTrade <= 0) return new List<Route>();
        var seeds = new List<(int, double)>();
        var portOf = new List<int>();
        for (int i = 0; i < ports.Count; i++)
        {
            foreach (int nb in _mesh.NeighborsOf(ports[i].Region))
            {
                if (!_sailable[nb]) continue;
                seeds.Add((nb, Km(ports[i].Region, nb)));
                portOf.Add(i);
            }
        }

        double Cost(int a, int b) => _sailable[b] ? Km(a, b) : double.PositiveInfinity;
        double directness = 1 + 0.7 / Math.Clamp(_options.SeaTrade, 0.1, 5);
        var lanes = Connect(ports.Count, seeds, Cost, 4500, directness, portOf);
        lanes = lanes.Select((l, id) => new Route
        {
            Id = id, From = ports[l.From].Id, To = ports[l.To].Id, LengthKm = l.LengthKm,
            Regions = l.Regions.Prepend(ports[l.From].Region).Append(ports[l.To].Region).ToArray()
        }).ToList();
        Travel(lanes, settlements, s => s.IsPort ? s.Population : 0, 10);
        return lanes;
    }

    /// <summary>
    /// Joins places to their neighbours. Every place spreads outward until it meets another, which
    /// gives the pairs with nobody in between; then a pair is linked only if the roads already
    /// built would take it too far round. Shortest pairs go first, so nothing is left unconnected
    /// that could be reached.
    /// </summary>
    private List<Route> Connect(int count, List<(int Region, double Start)> seeds, Func<int, int, double> cost,
                                double reach, double directness, List<int>? seedOwner = null)
    {
        var (owner, distance, parent) = Spread(seeds, cost, reach, seedOwner);

        var meeting = new Dictionary<(int, int), (double Cost, int A, int B)>();
        for (int a = 0; a < owner.Length; a++)
        {
            if (owner[a] < 0) continue;
            foreach (int b in _mesh.NeighborsOf(a))
            {
                if (owner[b] <= owner[a]) continue;
                double total = distance[a] + cost(a, b) + distance[b];
                if (double.IsInfinity(total)) continue;
                var key = (owner[a], owner[b]);
                if (!meeting.TryGetValue(key, out var known) || total < known.Cost) meeting[key] = (total, a, b);
            }
        }

        var graph = new List<(int To, double Cost)>[count];
        for (int i = 0; i < count; i++) graph[i] = new();
        var routes = new List<Route>();
        foreach (var (pair, link) in meeting.OrderBy(m => m.Value.Cost).ThenBy(m => m.Key))
        {
            if (Reachable(graph, pair.Item1, pair.Item2, link.Cost * directness)) continue;
            graph[pair.Item1].Add((pair.Item2, link.Cost));
            graph[pair.Item2].Add((pair.Item1, link.Cost));

            var regions = new List<int>();
            for (int r = link.A; r >= 0; r = parent[r]) regions.Add(r);
            regions.Reverse();
            for (int r = link.B; r >= 0; r = parent[r]) regions.Add(r);
            double km = 0;
            for (int i = 1; i < regions.Count; i++) km += Km(regions[i - 1], regions[i]);
            routes.Add(new Route
            {
                Id = routes.Count, From = pair.Item1, To = pair.Item2, Regions = regions.ToArray(), LengthKm = km
            });
        }
        return routes;
    }

    /// <summary>Dijkstra from many starts at once: who reaches each region first, how far, and from where.</summary>
    private (int[] Owner, double[] Distance, int[] Parent) Spread(
        List<(int Region, double Start)> seeds, Func<int, int, double> cost, double reach, List<int>? seedOwner = null)
    {
        int n = _mesh.RegionCount;
        var owner = new int[n];
        var parent = new int[n];
        var distance = new double[n];
        Array.Fill(owner, -1);
        Array.Fill(parent, -1);
        Array.Fill(distance, double.PositiveInfinity);
        var queue = new PriorityQueue<int, double>();
        for (int i = 0; i < seeds.Count; i++)
        {
            var (r, start) = seeds[i];
            if (start >= distance[r]) continue;
            distance[r] = start;
            owner[r] = seedOwner?[i] ?? i;
            queue.Enqueue(r, start);
        }
        while (queue.TryDequeue(out int r, out double d))
        {
            if (d > distance[r]) continue;
            foreach (int nb in _mesh.NeighborsOf(r))
            {
                double next = d + cost(r, nb);
                if (next >= distance[nb] || next > reach) continue;
                distance[nb] = next;
                owner[nb] = owner[r];
                parent[nb] = r;
                queue.Enqueue(nb, next);
            }
        }
        return (owner, distance, parent);
    }

    private static bool Reachable(List<(int To, double Cost)>[] graph, int from, int to, double within)
    {
        var best = new Dictionary<int, double> { [from] = 0 };
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out int at, out double d))
        {
            if (at == to) return true;
            if (d > best[at]) continue;
            foreach (var (next, cost) in graph[at])
            {
                double total = d + cost;
                if (total > within || (best.TryGetValue(next, out double known) && known <= total)) continue;
                best[next] = total;
                queue.Enqueue(next, total);
            }
        }
        return false;
    }

    /// <summary>
    /// Sends people about. Each city trades with the nearest few others in proportion to their size,
    /// and each town goes to its nearest city, so roads that many journeys share come out busy.
    /// </summary>
    private static void Travel(List<Route> routes, List<Settlement> settlements, Func<Settlement, double> size, int partners)
    {
        var graph = new List<(int To, int Route)>[settlements.Count];
        for (int i = 0; i < graph.Length; i++) graph[i] = new();
        foreach (Route r in routes)
        {
            graph[r.From].Add((r.To, r.Id));
            graph[r.To].Add((r.From, r.Id));
        }

        var load = new double[routes.Count];
        var gate = new object();
        Parallel.For(0, settlements.Count, i =>
        {
            Settlement home = settlements[i];
            if (graph[i].Count == 0) return;
            int wanted = home.Rank == SettlementRank.Town ? 1 : partners;
            var best = new Dictionary<int, (double Km, int Via, int Route)> { [i] = (0, -1, -1) };
            var done = new HashSet<int>();
            var queue = new PriorityQueue<int, double>();
            queue.Enqueue(i, 0);
            var trips = new List<(int Route, double Weight)>();
            while (wanted > 0 && queue.TryDequeue(out int at, out double km))
            {
                if (!done.Add(at)) continue;
                if (at != i && settlements[at].Rank != SettlementRank.Town)
                {
                    wanted--;
                    double weight = Math.Sqrt(size(home) * size(settlements[at])) / (120 + km);
                    for (int step = at; step != i; step = best[step].Via) trips.Add((best[step].Route, weight));
                }
                foreach (var (next, route) in graph[at])
                {
                    double total = km + routes[route].LengthKm;
                    if (done.Contains(next) || (best.TryGetValue(next, out var known) && known.Km <= total)) continue;
                    best[next] = (total, at, route);
                    queue.Enqueue(next, total);
                }
            }
            lock (gate)
                foreach (var (route, weight) in trips) load[route] += weight;
        });

        // Summation order varies between runs, so round off the bits it can touch.
        double most = load.Length > 0 ? Math.Max(load.Max(), 1e-9) : 1;
        foreach (Route r in routes) r.Traffic = Math.Round(Math.Sqrt(load[r.Id] / most), 6);
    }

    private double Km(int a, int b) => (_mesh.RegionXyz[a] - _mesh.RegionXyz[b]).Length * RadiusKm;

    private double Steepness(int r) => Math.Min(_planet.RegionGradient[r].Length / _gradientScale, 6);

    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
