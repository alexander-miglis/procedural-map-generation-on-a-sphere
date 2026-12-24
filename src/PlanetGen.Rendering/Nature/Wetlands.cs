using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Nature;

/// <summary>Standing water in a swamp: a channel with round ends, or a round hole where A is B.</summary>
public readonly record struct Pool(Vec3 A, Vec3 B, double Level, double Half, double Depth)
{
    /// <summary>
    /// Dug as a small lake. Its banks are gentle on both sides, so the water stands level with the moss
    /// around it instead of lying in a pit.
    /// </summary>
    public Earthwork Basin => new(EarthworkKind.Lake, A, B, Level, Level, Half, Half, Depth, 34, 0, 0.10, 0.10, 0.05);
}

/// <summary>A piece of wet ground, with its pools.</summary>
public sealed record Swamp(Vec3 Center, double Radius, IReadOnlyList<Pool> Pools);

/// <summary>
/// Finds the swamps.
///
/// Places to look are strewn over the planet about a kilometre apart. Each looks around itself for the
/// flattest ground within a few hundred metres, and is a swamp if that is nearly level and wet enough.
/// Wet means a damp climate, or water close by that stands no more than a few metres below: a slow
/// river, a lake, or a river near its mouth, where the delta is. Swamps are left out of fields and
/// towns, which have been drained, and pools keep away from roads and from the river itself.
/// </summary>
public sealed class Wetlands
{
    private const double Spacing = 1050;
    private readonly SettledLand _land;
    private readonly SurfaceQuery _surface;
    private readonly ConcurrentDictionary<long, Swamp?> _known = new();
    private readonly double _octaves;
    private readonly int _seed;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SettledLand, Wetlands> Known = new();

    /// <summary>One for each settled land, which remembers the swamps it has found.</summary>
    public static Wetlands Of(SettledLand land) => Known.GetValue(land, l => new Wetlands(l));

    public Wetlands(SettledLand land)
    {
        _land = land;
        _surface = ((SurfaceGround)land.Ground).Surface;
        _seed = _surface.Seed;
        _octaves = Landforms.OctaveForCell(_surface.DetailFrequency, 50) + 1;
    }

    public List<Swamp> Near(Vec3 p, double meters)
    {
        var found = new ConcurrentBag<(long Key, Swamp Swamp)>();
        Parallel.ForEach(Geo.Strewn(p, meters, Spacing, _seed ^ 0x5A3B).ToList(), site =>
        {
            if (_known.GetOrAdd(site.Key, _ => Look(site.At, site.Key)) is { } swamp) found.Add((site.Key, swamp));
        });
        return found.OrderBy(f => f.Key).Select(f => f.Swamp).ToList();
    }

    private double Height(Vec3 p) => _surface.SiteAt(p, _octaves).Height;

    private Swamp? Look(Vec3 at, long key)
    {
        double Luck(int n) => Geo.Hash(key, _seed, n);
        GrowingSite site = _surface.SiteAt(at, _octaves);
        if (site.Height < 1.2 || site.Coast < 150 || site.Moisture < 0.24 || site.Temperature < 0.15 || site.Ash > 0.05) return null;

        // How wet: the climate, then whatever water is near.
        double wet = 0.40 * Core.Landscape.Geo.Smooth(0.42, 0.80, site.Moisture);
        bool river = _land.Rivers.WatersideNear(at, 1500).Any(w => Math.Abs(w.Level - site.Height) < 9);
        bool lake = _land.Rivers.LakesNear(at, 900).Any(l => Math.Abs(l.Level - site.Height) < 9);
        if (river) wet += 0.45;
        if (lake) wet += 0.35;
        if (river && (site.Coast < 1500 || site.Height < 12)) wet += 0.30;
        if (Luck(4) > wet) return null;

        // The flattest ground about.
        Vec3 best = at;
        double worst = double.MaxValue;
        for (int i = 0; i < 9; i++)
        {
            Vec3 c = i == 0 ? at : Geo.Offset(at, i * 0.785, 330);
            double low = double.MaxValue, high = double.MinValue;
            for (int k = 0; k < 7; k++)
            {
                double h = Height(k == 0 ? c : Geo.Offset(c, k * 1.0472 + i, 150));
                low = Math.Min(low, h);
                high = Math.Max(high, h);
            }
            if (low > 0.8 && high - low < worst) (best, worst) = (c, high - low);
        }
        if (worst > 11) return null;
        double radius = (170 + 330 * Luck(5)) * (worst < 6 ? 1 : 0.62);

        foreach (Place place in _land.Country.PlacesNear(best, 5600))
            if (Geo.Meters(place.Position, best) < Math.Max(Countryside.FieldRadiusOf(place), place.BuiltRadius * 1.3) + radius * 0.8) return null;

        var roads = _land.Roads.Near(best, radius + 80).SelectMany(r => r.Points).Where(p => Geo.Meters(p, best) < radius + 60).ToList();
        var banks = _land.Rivers.ChannelsNear(best, radius + 200)
                         .SelectMany(c => c.Points.Select((p, i) => (At: p, Half: c.HalfWidth[i])))
                         .Where(p => Geo.Meters(p.At, best) < radius + 200).ToList();
        var lakes = _land.Rivers.LakesNear(best, radius).ToList();

        var pools = new List<Pool>();
        int groups = 3 + (int)(radius / 75 + 2 * Luck(6));
        for (int g = 0; g < groups; g++)
        {
            Vec3 c = Geo.Offset(best, Luck(20 + g) * 2 * Math.PI, radius * 0.66 * Math.Sqrt(Luck(40 + g)));
            // One level for a group of pools, or the bank between two would hold a step of water.
            double level = Math.Min(Height(c), Math.Min(Height(Geo.Offset(c, 1, 24)), Height(Geo.Offset(c, 4, 24)))) - 0.12;
            if (level < 0.4 || site.Coast < 900 && _surface.SiteAt(c, _octaves).Coast < 130) continue;
            if (pools.Any(p => Math.Abs(p.Level - level) > 0.3 && Geo.Meters(p.A, c) < 95)) continue;
            int count = 2 + (int)(5 * Luck(60 + g));
            Vec3 a = c;
            double heading = Luck(80 + g) * 2 * Math.PI;
            for (int i = 0; i < count; i++)
            {
                int n = 100 + g * 16 + i * 2;
                double half = 1.6 + 9 * Math.Pow(Luck(n), 2.2);
                heading += (Luck(n + 1) - 0.5) * 2.6;
                Vec3 b = Geo.Offset(a, heading, half * (0.5 + 1.9 * Luck(n + 200)));
                bool clear = roads.All(p => Geo.Meters(p, a) > half + 24 && Geo.Meters(p, b) > half + 24)
                          && banks.All(p => Geo.Meters(p.At, a) > half + p.Half + 26 && Geo.Meters(p.At, b) > half + p.Half + 26)
                          && lakes.All(l => Geo.Meters(l.Center, a) > l.Radius * 1.7 + half + 20);
                if (clear) pools.Add(new Pool(a, b, level, half, 0.45 + 0.09 * half));
                a = Luck(n + 400) < 0.3 ? Geo.Offset(c, Luck(n + 401) * 6.28, 30 + 25 * Luck(n + 402)) : b;
            }
        }
        return pools.Count < 3 ? null : new Swamp(best, radius, pools);
    }

    /// <summary>How deep in the swamp a point is: 1 in the middle, 0 outside a ragged edge.</summary>
    /// <param name="meters">From its centre.</param>
    /// <param name="ragged">Noise some hundred metres across, about -1..1.</param>
    public static double Wetness(double meters, double radius, double ragged)
        => 1 - Woodland.Smooth(0.72, 1.10, meters / radius + 0.17 * ragged);
}
