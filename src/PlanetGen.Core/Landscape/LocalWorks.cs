using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Everything people and water have made of the country around one point.</summary>
public sealed class LocalWorks
{
    public required Vec3 Center { get; init; }
    public required double Radius { get; init; }
    public required IReadOnlyList<Channel> Channels { get; init; }
    public required IReadOnlyList<Mere> Lakes { get; init; }
    public required IReadOnlyList<Canal> Canals { get; init; }
    public required IReadOnlyList<Carriageway> Roads { get; init; }
    public required IReadOnlyList<Settlement> Settlements { get; init; }
    public required IReadOnlyList<Earthwork> Earthworks { get; init; }

    /// <summary>How steeply a channel runs at one of its points, taken over a stretch so that rapids build up and die away.</summary>
    private static double FallAt(Channel c, int i)
    {
        const double Stretch = 60;
        int j = i, k = i;
        double back = 0, on = 0;
        while (j > 0 && back < Stretch) back += Geo.Meters(c.Points[j], c.Points[--j]);
        while (k < c.Points.Length - 1 && on < Stretch) on += Geo.Meters(c.Points[k], c.Points[++k]);
        return back + on > 1 ? Math.Max(0, c.Level[j] - c.Level[k]) / (back + on) : 0;
    }

    public static IEnumerable<Earthwork> WorksOf(Channel c)
    {
        for (int i = 1; i < c.Points.Length; i++)
            if (!c.Drowned[i - 1] && !c.Drowned[i])
                yield return new Earthwork(EarthworkKind.River, c.Points[i - 1], c.Points[i], c.Level[i - 1], c.Level[i],
                                       c.HalfWidth[i - 1], c.HalfWidth[i],
                                       0.5 + 0.55 * Math.Sqrt(c.HalfWidth[i]), Math.Max(c.Valley[i - 1].Reach, c.Valley[i].Reach), 0,
                                       c.Valley[i - 1].Bank, c.Valley[i].Bank, 0.5 * (c.Valley[i - 1].Levee + c.Valley[i].Levee),
                                       0.5 * (c.Valley[i - 1].Plain + c.Valley[i].Plain), FallAt(c, i - 1), FallAt(c, i));
    }

    public static IEnumerable<Earthwork> WorksOf(Canal c)
    {
        for (int i = 1; i < c.Points.Length; i++)
            yield return new Earthwork(EarthworkKind.Canal, c.Points[i - 1], c.Points[i], c.Level[i], c.Level[i],
                                       c.HalfWidth, c.HalfWidth, 1.9, 60);
    }
}

/// <summary>
/// The planet as it has been settled, and the way in for anyone who wants to draw or walk a piece of
/// it. Building this takes a moment; asking it about a place takes some milliseconds the first time.
/// </summary>
public sealed class SettledLand
{
    private readonly SphereIndex<Settlement> _settlements = new(100_000);

    public Civilization.Civilization People { get; }
    public RiverNetwork Rivers { get; }
    public RoadNetwork Roads { get; }
    public CanalNetwork Canals { get; }
    public Countryside Country { get; }
    public TownAtlas Towns { get; }
    public SeaWays Sea { get; }
    /// <summary>The fires on the headlands.</summary>
    public Seamarks Lights { get; }
    /// <summary>What older people left, in odd places.</summary>
    public Ruins Ruins { get; }
    public IGround Ground { get; }

    public SettledLand(Planet planet, IReadOnlyList<RiverPolyline> rivers, IGround ground, CivilizationOptions options)
    {
        Ground = ground;
        Rivers = new RiverNetwork(planet, rivers, ground);
        People = Civilization.Civilization.Build(planet, ground, Rivers, options);
        Canals = new CanalNetwork(People, ground, Rivers);
        Roads = new RoadNetwork(People, ground, Rivers, Canals);
        Lights = new Seamarks(People, ground);
        Ruins = new Ruins(People, ground, Rivers, Roads);
        Country = new Countryside(People, ground, Rivers, Roads, Canals, Lights, Ruins);
        Towns = new TownAtlas(ground, Rivers, Roads, Canals, Country);
        Sea = new SeaWays(People, ground);
        foreach (Settlement s in People.Settlements) _settlements.Add(s.Position, s);
    }

    public LocalWorks Around(Vec3 center, double radius)
    {
        var channels = Rivers.ChannelsNear(center, radius);
        var lakes = Rivers.LakesNear(center, radius).ToList();
        var canals = Canals.Near(center, radius);
        var roads = Roads.Near(center, radius);
        var works = new List<Earthwork>();
        works.AddRange(channels.SelectMany(LocalWorks.WorksOf));
        works.AddRange(lakes.Select(l => l.Basin));
        works.AddRange(canals.SelectMany(LocalWorks.WorksOf));
        works.AddRange(roads.SelectMany(r => r.Earthworks()));
        return new LocalWorks
        {
            Center = center, Radius = radius, Channels = channels, Lakes = lakes, Canals = canals, Roads = roads,
            Settlements = _settlements.Near(center, radius).Select(s => s.Item).ToList(), Earthworks = works
        };
    }
}
