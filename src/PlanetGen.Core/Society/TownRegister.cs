using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>A place, everybody in it, and what stands there in the order its hearths are counted.</summary>
public sealed record Inhabited(TownLife Life, IReadOnlyList<Placement> Buildings, Vec3 Middle);

/// <summary>The people of every place around, each town's counted the first time somebody comes near.</summary>
public sealed class TownRegister
{
    /// <summary>How far out roads and fields still count as belonging to a place, metres.</summary>
    private const double Around = 1500;

    private readonly Dictionary<(double, double, double), (Lazy<Inhabited> People, int Asked)> _known = new();
    private int _round;

    /// <summary>Everybody within some distance, from capitals down to lone farms.</summary>
    /// <param name="roads">Carriageways around, reaching at least as far as the places that are wanted.</param>
    public List<Inhabited> Near(SettledLand land, Vec3 p, double meters, IReadOnlyList<Holding> holdings, IReadOnlyList<TownPlan> plans, IReadOnlyList<Carriageway> roads)
    {
        var wanted = new List<(Vec3 At, Func<Inhabited> Make)>();
        foreach (TownPlan plan in plans)
        {
            double reach = Math.Max(plan.Place.BuiltRadius * 1.3, 120);
            if (Geo.Meters(plan.Place.Position, p) > meters + reach) continue;
            wanted.Add((plan.Place.Position, () => Settle(plan.Place, plan.Buildings, plan.Streets.Concat(plan.Commons), reach, plan.Place.Settlement?.Name ?? NameOf(land, plan.Place, "hamlet"))));
        }
        foreach (Holding farm in holdings)
        {
            if (farm.Place.Kind != PlaceKind.Farm || farm.Buildings.Count == 0 || Geo.Meters(farm.Place.Position, p) > meters) continue;
            wanted.Add((farm.Place.Position, () => Settle(farm.Place, farm.Buildings, Yard(farm.Place.Position), 60, NameOf(land, farm.Place, "farm"))));
        }

        var found = new List<Lazy<Inhabited>>();
        lock (_known)
        {
            _round++;
            foreach (var (at, make) in wanted)
            {
                var key = (at.X, at.Y, at.Z);
                Lazy<Inhabited> people = _known.TryGetValue(key, out var known) ? known.People : new Lazy<Inhabited>(make);
                _known[key] = (people, _round);
                found.Add(people);
            }
            // A capital's people take up some tens of megabytes. Those one left long ago are the same when one comes back.
            foreach (var old in _known.Where(k => k.Value.Asked < _round - 6).Select(k => k.Key).ToList()) _known.Remove(old);
        }
        var all = new Inhabited[found.Count];
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => all[i] = found[i].Value);
        return all.ToList();

        Inhabited Settle(Place place, IReadOnlyList<Placement> buildings, IEnumerable<Lane> streets, double reach, string name)
        {
            double far = reach + Around;
            var tracks = roads.Concat(holdings.SelectMany(h => h.Byways)).Where(r => Reaches(r, place.Position, far));
            var ways = streets.Select(l => ((IReadOnlyList<Vec3>)l.Points, l.HalfWidth)).Concat(tracks.Select(r => ((IReadOnlyList<Vec3>)r.Points, r.HalfWidth))).ToList();
            var fields = holdings.SelectMany(h => h.Fields).Where(f => Geo.Meters(f.Corners[0], place.Position) < far).ToList();
            return new Inhabited(new TownLife(place, buildings, ways, fields, name), buildings, place.Position);
        }
    }

    private static bool Reaches(Carriageway r, Vec3 p, double meters)
    {
        for (int i = 0; i < r.Points.Length; i += 8) if (Geo.Meters(r.Points[i], p) < meters) return true;
        return Geo.Meters(r.Points[^1], p) < meters;
    }

    /// <summary>A farmyard is walked across anyhow.</summary>
    private static IEnumerable<Lane> Yard(Vec3 p)
    {
        for (int k = 0; k < 3; k++) yield return new Lane([Geo.Offset(p, k * Math.PI / 3, 16), p, Geo.Offset(p, k * Math.PI / 3 + Math.PI, 16)], 2, Cover.Dirt);
    }

    private static string NameOf(SettledLand land, Place place, string kind)
    {
        var town = land.People.Settlements.MinBy(s => Geo.Meters(s.Position, place.Position));
        return town == null ? $"a lone {kind}" : $"a {kind} in the country of {town.Name}";
    }
}
