using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

public enum SightKind { Cities, Ports, RiverTowns, Towns, Lakes, Volcanoes, Islands }

/// <summary>Somewhere worth going to.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Note">One fact that tells it from the next: people, height, width.</param>
/// <param name="At">Its middle, a unit vector.</param>
/// <param name="From">The best side to see it from, as a heading outward from it; radians.</param>
/// <param name="Distance">How far off to stand, metres.</param>
/// <param name="Eye">How high above the ground there, metres.</param>
/// <param name="Rise">What to look at, metres above the ground at its middle.</param>
public sealed record Sight(SightKind Kind, string Name, string Note, Vec3 At, double From, double Distance, double Eye, double Rise);

/// <summary>A place to stand and a way to look, in degrees and metres.</summary>
public readonly record struct Vantage(double Latitude, double Longitude, double Heading, double Pitch, double Eye);

/// <summary>The places of a planet by name, largest first in each kind, and where to see each from.</summary>
public static class Gazetteer
{
    private const int Most = 200;

    public static IReadOnlyDictionary<SightKind, IReadOnlyList<Sight>> Of(Planet planet, SettledLand land)
    {
        var all = new List<(double Size, Sight Sight)>();
        // One giver of names for each kind, who does not use a name twice.
        var names = Enumerable.Range(1, 3).Select(kind => new PlaceNames(planet.Options.Seed * 31 + kind)).ToArray();
        string Name(int kind, int index, string pattern)
            => string.Format(pattern, names[kind - 1].Settlement((int)(Geo.Hash(planet.Options.Seed, kind, index) * 1e6) % PlaceNames.TongueCount, kind == 3, kind == 1, kind == 2));

        foreach (Settlement s in land.People.Settlements)
        {
            double away = 320 + 5.2 * Math.Sqrt(s.Population), from = s.IsPort ? Bearing(s.Position, s.Seaward) : s.OnRiver ? Bearing(s.Position, s.Riverward) : Math.PI;
            string note = $"{s.Population:N0} people" + (s.Rank == SettlementRank.Capital ? ", capital of " + land.People.Realms[s.Realm].Name : "");
            Sight As(SightKind kind) => new(kind, s.Name, note, s.Position, from, away, away * 0.17, 8);
            all.Add((s.Population, As(s.Rank == SettlementRank.Town ? SightKind.Towns : SightKind.Cities)));
            if (s.IsPort) all.Add((s.Population, As(SightKind.Ports)));
            else if (s.OnRiver) all.Add((s.Population, As(SightKind.RiverTowns)));
        }

        for (int i = 0; i < land.Rivers.Lakes.Count; i++)
        {
            Mere lake = land.Rivers.Lakes[i];
            double away = lake.Radius * 1.5 + 150;
            all.Add((lake.Radius, new Sight(SightKind.Lakes, Name(1, i, "Lake {0}"), Width(lake.Radius), lake.Center, Geo.Hash(lake.Seed, 5) * 2 * Math.PI, away, away * 0.30, 0)));
        }

        IReadOnlyList<Landmark> marks = LandmarkField.For(planet).Marks;
        for (int i = 0; i < marks.Count; i++)
        {
            Landmark m = marks[i];
            double from = m.Seed * 2 * Math.PI;
            if (m.Kind is LandmarkKind.Volcano or LandmarkKind.Shield)
            {
                string state = m.Activity > 0.6 ? "erupting" : m.Activity > 0.45 ? "smoking" : m.Activity > 0.2 ? "asleep" : "long dead";
                double away = m.Radius * (m.Kind == LandmarkKind.Shield ? 1.4 : 1.75);
                // The live ones first: they are what anybody comes to see.
                all.Add((m.Height + (m.Activity > 0.45 ? 1e5 * m.Activity : 0), new Sight(SightKind.Volcanoes, Name(2, i, "Mount {0}"), $"{m.Height:N0} m, {state}",
                                                                                         m.Center, from, away, Math.Max(80, m.Height * 0.45), 0)));
            }
            else if (m.Kind is LandmarkKind.Island or LandmarkKind.Atoll)
            {
                double away = m.Radius * 1.9 + 260;
                all.Add((m.Radius, new Sight(SightKind.Islands, Name(3, i, m.Kind == LandmarkKind.Atoll ? "{0} Atoll" : m.Radius < 900 ? "{0} Holm" : "Isle of {0}"),
                                             Width(m.Radius), m.Center, from, away, m.Kind == LandmarkKind.Atoll ? away * 0.45 : Math.Max(40, away * 0.22), 0)));
            }
        }

        return Enum.GetValues<SightKind>().ToDictionary(k => k, k => (IReadOnlyList<Sight>)Spread(
            all.Where(a => a.Sight.Kind == k).OrderByDescending(a => a.Size).ThenBy(a => a.Sight.Name, StringComparer.Ordinal).Select(a => a.Sight).ToList()));
    }

    /// <summary>The largest hundred, and then every so many of the rest, so that the small ones are there too.</summary>
    private static List<Sight> Spread(List<Sight> sorted)
    {
        if (sorted.Count <= Most) return sorted;
        int rest = sorted.Count - Most / 2;
        return sorted.Take(Most / 2).Concat(Enumerable.Range(0, Most / 2).Select(i => sorted[Most / 2 + (int)((long)i * rest / (Most / 2))])).ToList();
    }

    private static string Width(double radius) => radius < 1000 ? $"{radius * 2:N0} m across" : $"{radius / 500:0.0} km across";

    private static double Bearing(Vec3 at, Vec3 direction)
    {
        Vec3.TangentFrame(at, out Vec3 east, out Vec3 north);
        return Math.Atan2(direction.Dot(east), direction.Dot(north));
    }

    /// <summary>
    /// Where to stand to see a place: on its best side if nothing is in the way there, and otherwise
    /// round to whichever side is clear, or clearest.
    /// </summary>
    public static Vantage From(Sight sight, IGround ground)
    {
        double middle = Math.Max(ground.At(sight.At, 30).HeightMeters, 0) + sight.Rise;
        const int Steps = 14, Around = 12;
        var tries = new (double Clear, Vec3 At, double Eye, double Stands)[Around];
        Work.For(Around, k =>
        {
            double turn = (k + 1) / 2 * (k % 2 == 0 ? 1 : -1) * 2 * Math.PI / Around;
            Vec3 at = Geo.Offset(sight.At, sight.From + turn, sight.Distance);
            double stands = Math.Max(ground.At(at, 30).HeightMeters, 0);
            // On low ground before something high, climb far enough to look it in the face.
            double eye = Math.Max(stands + sight.Eye, middle + sight.Eye * 0.6), clear = double.MaxValue;
            for (int i = 0; i < Steps; i++)
            {
                double u = (i + 0.5) / Steps * 0.85;
                Vec3 p = Vec3.Lerp(at, sight.At, u).Normalized();
                // The last stretch belongs to the place itself; a volcano is not in its own way.
                double line = eye + (middle - eye) * u, slack = u * sight.Distance < sight.Distance * 0.35 ? 0 : 1e3 * Math.Max(0, u - 0.35);
                clear = Math.Min(clear, line - ground.At(p, 60).HeightMeters + slack);
            }
            tries[k] = (clear, at, eye, stands);
        });
        int best = Array.FindIndex(tries, t => t.Clear > Math.Max(6, sight.Distance * 0.012));
        if (best < 0) best = Array.IndexOf(tries, tries.MaxBy(t => t.Clear));

        var (_, from, height, foot) = tries[best];
        Vec3.TangentFrame(from, out Vec3 east, out Vec3 north);
        Vec3 toward = sight.At - from;
        const double Degrees = 180 / Math.PI;
        return new Vantage(from.Latitude * Degrees, from.Longitude * Degrees, Math.Atan2(toward.Dot(east), toward.Dot(north)) * Degrees,
                           Math.Clamp(Math.Atan2(middle - height, sight.Distance) * Degrees, -60, 30), height - foot);
    }
}
