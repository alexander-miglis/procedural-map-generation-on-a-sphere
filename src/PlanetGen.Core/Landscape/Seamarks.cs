using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>A light kept burning for ships, away from any harbour.</summary>
/// <param name="At">Middle of the tower's foot.</param>
/// <param name="Level">Height of the ground there, metres above the sea.</param>
/// <param name="Seaward">The way the most open water lies, radians clockwise from north.</param>
/// <param name="Port">The town that pays for the fuel.</param>
public sealed record Seamark(Vec3 At, double Level, double Seaward, Settlement Port, bool OnIsland, int Seed);

/// <summary>
/// Beacons on the headlands. A port of any size keeps a fire burning on the point ships steer by, a
/// great one a second fire on another point, and often one on some islet in the approaches.
///
/// A port's points are looked for the first time someone comes near, by feeling along the coast for
/// ground with the sea nearly all the way round it.
/// </summary>
public sealed class Seamarks
{
    /// <summary>The farthest a light stands from its port, metres, and the smallest port with one of its own.</summary>
    public const double Farthest = 26_000, Smallest = 1500;

    /// <summary>How far off a fire can be made out on a clear night, metres.</summary>
    public const double Seen = 30_000;

    /// <summary>About how high over the foot the fires burn, metres. The towers differ, but not so that it shows from afar.</summary>
    public const double FireHeight = 21;

    private const double Along = 9500;

    private readonly IGround _ground;
    private readonly Civilization.Civilization _people;
    private readonly SphereIndex<Settlement> _ports = new(60_000);
    private readonly SphereIndex<Landmark> _islets = new(60_000);
    private readonly Dictionary<int, Lazy<Seamark[]>> _known = new();
    private readonly int _seed;

    public Seamarks(Civilization.Civilization people, IGround ground)
    {
        _people = people;
        _ground = ground;
        _seed = people.Planet.Options.Seed;
        foreach (Settlement s in people.Settlements)
            if (s.IsPort && s.Population >= Smallest) _ports.Add(s.Position, s);
        foreach (Landmark m in people.Planet.Landmarks)
            if (m is { AtSea: true, Kind: LandmarkKind.Island, Radius: > 110 and < 1500 }) _islets.Add(m.Center, m);
    }

    /// <summary>The lights within a distance.</summary>
    public List<Seamark> Near(Vec3 p, double meters)
    {
        Settlement[] ports = _ports.Near(p, meters + Farthest).Select(x => x.Item).OrderBy(s => s.Id).ToArray();
        var lights = new Seamark[ports.Length][];
        Parallel.For(0, ports.Length, i => lights[i] = Of(ports[i]));
        // Two ports on one bay would each light the same point. The first of them has it.
        var kept = new List<Seamark>();
        foreach (Seamark light in lights.SelectMany(x => x))
            if (Geo.Meters(light.At, p) <= meters && !kept.Any(o => Geo.Meters(o.At, light.At) < 2500)) kept.Add(light);
        return kept;
    }

    /// <summary>The ports that keep lights, nearest first.</summary>
    public IEnumerable<Settlement> PortsFrom(Vec3 p)
        => _people.Settlements.Where(s => s.IsPort && s.Population >= Smallest).OrderBy(s => Geo.Meters(s.Position, p));

    /// <summary>The lights one port keeps.</summary>
    public Seamark[] Of(Settlement port)
    {
        Lazy<Seamark[]>? lights;
        lock (_known)
            if (!_known.TryGetValue(port.Id, out lights))
                _known[port.Id] = lights = new Lazy<Seamark[]>(() => Search(port));
        return lights.Value;
    }

    private Seamark[] Search(Settlement port)
    {
        double town = Math.Sqrt(port.Population / 120.0 * 10_000 / Math.PI);
        var found = new List<Seamark>();

        // Along the coast on either hand, at strides that no point worth lighting falls through.
        var ashore = new List<(Vec3 At, double Score)>();
        for (double far = Math.Max(2400, town * 2 + 900); far < Along; far += 340)
        {
            int around = (int)(2 * Math.PI * far / 380);
            for (int i = 0; i < around; i++)
            {
                Vec3 at = Geo.Offset(port.Position, 2 * Math.PI * (i + Geo.Hash((long)far, i, 71)) / around, far);
                if (_ground.At(at, 200).HeightMeters is < 1 or > 140) continue;
                double score = Worth(at, 700, out _, coarse: true);
                if (score > 0) ashore.Add((at, score - far / 9000));
            }
        }
        int wanted = port.Population >= 10_000 ? 2 : 1;
        foreach (var (start, _) in ashore.OrderByDescending(x => x.Score).Take(10))
        {
            if (found.Count == wanted) break;
            if (found.Any(o => Geo.Meters(o.At, start) < 4500)) continue;
            if (Settle(port, start, false) is { } light && found.All(o => Geo.Meters(o.At, light.At) >= 4000)) found.Add(light);
        }

        if (port.Population >= 2500)
            foreach (var (_, islet, _) in _islets.Near(port.Position, Farthest - 1500).OrderBy(x => x.Meters).Take(6))
            {
                Vec3 best = islet.Center;
                double highest = double.MinValue;
                for (int i = 0; i < 25; i++)
                {
                    Vec3 at = i == 0 ? islet.Center : Geo.Offset(islet.Center, i * Math.PI / 4, islet.Radius * 0.25 * ((i - 1) / 8 + 1));
                    double h = _ground.At(at, 60).HeightMeters;
                    if (h > highest) { highest = h; best = at; }
                }
                if (highest < 2.5 || found.Any(o => Geo.Meters(o.At, best) < 4000)) continue;
                if (Settle(port, best, true) is { } light) { found.Add(light); break; }
            }
        return found.ToArray();
    }

    /// <summary>
    /// What a point is worth for a fire: sea nearly all round it close by, open sea before it, some
    /// height, and level enough to build on. Nothing or less if it will not do.
    /// </summary>
    private double Worth(Vec3 at, double reach, out double seaward, bool coarse = false)
    {
        seaward = 0;
        int around = coarse ? 8 : 16, wet = 0, open = 0;
        double x = 0, y = 0;
        for (int i = 0; i < around; i++)
        {
            double way = 2 * Math.PI * i / around;
            if (_ground.At(Geo.Offset(at, way, reach), 120).HeightMeters >= 0) continue;
            wet++;
            if (_ground.At(Geo.Offset(at, way, 2600), 400).HeightMeters >= -4 || _ground.At(Geo.Offset(at, way, 6500), 800).HeightMeters >= -6) continue;
            open++;
            x += Math.Sin(way);
            y += Math.Cos(way);
        }
        if (wet < around / 2 || open < around / 4) return 0;
        seaward = Math.Atan2(x, y);
        double score = (wet + 1.5 * open) / around;
        if (coarse) return score;

        double height = _ground.At(at, 16).HeightMeters, low = height, high = height;
        for (int i = 0; i < 8; i++)
        {
            double h = _ground.At(Geo.Offset(at, i * Math.PI / 4, 15), 16).HeightMeters;
            low = Math.Min(low, h);
            high = Math.Max(high, h);
        }
        if (low < 2 || high - low > 6.5) return 0;
        return score + 0.9 * Math.Min(height, 60) / 60 - 0.05 * (high - low);
    }

    /// <summary>From a likely stretch of coast to the very spot.</summary>
    private Seamark? Settle(Settlement port, Vec3 start, bool island)
    {
        Vec3 best = start;
        double most = Worth(start, 450, out double seaward);
        foreach (double step in (ReadOnlySpan<double>)[260, 170, 90, 45, 20])
            for (int again = 0; again < 2; again++)
            {
                Vec3 middle = best;
                bool moved = false;
                for (int i = 0; i < 8; i++)
                {
                    Vec3 at = Geo.Offset(middle, i * Math.PI / 4 + step, step);
                    double worth = Worth(at, 450, out double way);
                    if (worth <= most) continue;
                    (best, most, seaward, moved) = (at, worth, way, true);
                }
                if (!moved) break;
            }
        if (most <= 0) return null;
        return new Seamark(best, _ground.At(best, 16).HeightMeters, seaward, port, island, (int)(Geo.Hash(port.Id, _seed, island ? 81 : 80 + (long)(best.X * 1e6)) * int.MaxValue));
    }
}
