using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Street plans of the towns and hamlets around, each drawn up the first time it is wanted.</summary>
public sealed class TownAtlas
{
    private readonly IGround _ground;
    private readonly RiverNetwork _rivers;
    private readonly RoadNetwork _roads;
    private readonly CanalNetwork _canals;
    private readonly Countryside _country;
    private readonly Dictionary<(double, double, double), Lazy<TownPlan>> _known = new();

    public TownAtlas(IGround ground, RiverNetwork rivers, RoadNetwork roads, CanalNetwork canals, Countryside country)
    {
        _ground = ground;
        _rivers = rivers;
        _roads = roads;
        _canals = canals;
        _country = country;
    }

    /// <summary>Plans of every place, from hamlets up, that reaches within a distance.</summary>
    public List<TownPlan> Near(Vec3 p, double meters)
    {
        Place[] places = _country.PlacesNear(p, meters + 4000)
            .Where(x => x.Kind != PlaceKind.Farm && Geo.Meters(x.Position, p) < meters + TownPlanner.RangeOf(x)).ToArray();
        var plans = new TownPlan[places.Length];
        Parallel.For(0, places.Length, i =>
        {
            Vec3 at = places[i].Position;
            Lazy<TownPlan>? plan;
            lock (_known)
                if (!_known.TryGetValue((at.X, at.Y, at.Z), out plan))
                    _known[(at.X, at.Y, at.Z)] = plan = new Lazy<TownPlan>(() => Draw(places[i]));
            plans[i] = plan.Value;
        });
        return plans.ToList();
    }

    private TownPlan Draw(Place place)
    {
        double range = TownPlanner.RangeOf(place) + 200;
        List<Carriageway> roads = [.. _roads.Near(place.Position, range), .. _country.TracksInto(place)];
        return TownPlanner.Plan(place, roads, _rivers.ChannelsNear(place.Position, range),
                                _rivers.LakesNear(place.Position, range).ToList(), _canals.Near(place.Position, range), _ground);
    }
}
