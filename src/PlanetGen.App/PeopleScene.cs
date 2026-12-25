using PlanetGen.Core.Civilization;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.App;

/// <summary>
/// Puts the people of the towns around on the ground. Who they are and where they are comes from
/// <see cref="TownLife"/>; here each is given a body in the right pose, and a level to stand on.
/// </summary>
public sealed class PeopleScene
{
    /// <summary>How far off anybody is drawn, metres: beyond it they are a couple of pixels, and behind houses.</summary>
    private const double Farthest = 520;

    private const double Cell = 32;

    private sealed record Town(Inhabited People, LocalFrame Frame, double Level, Dictionary<(int, int), float> Levels, Footing Decks, RealmColours Colours);

    private readonly List<Town> _towns = new();
    private readonly List<Figure> _figures = new();
    private readonly List<double> _levels = new();
    private readonly Dictionary<object, KitModel> _bodies = new();

    /// <summary>
    /// Who is about, and what they are at. In a city that is thousands out of a hundred thousand, and to find them takes
    /// longer than all the rest of a picture. So it is done while the picture before is drawn: everybody is where they
    /// were one picture ago, which nobody can tell, and the camera never waits for them.
    /// </summary>
    private sealed class Sight
    {
        public readonly List<(Figure Who, RealmColours Colours, double Level, bool Deck, int? Age)> Folk = new();
        public readonly List<(Plaything What, double Level)> Toys = new();
        public readonly List<Figure> Figures = new();
        public readonly List<Plaything> Playthings = new();
    }

    private Sight _shown = new(), _next = new();
    private bool _asked;
    /// <summary>The same one for all scenes: when a new one takes over, the last may still be being looked at.</summary>
    private static readonly Work.Mate Scout = new();

    /// <summary>Goes on from the scene there was until now: whoever was in sight still is, while the first look round is being taken.</summary>
    public void Follow(PeopleScene? before) => _shown = before?._shown ?? _shown;

    /// <summary>Everybody drawn in the last frame, for finding out who was clicked on.</summary>
    public IReadOnlyList<Figure> Seen => _figures;

    /// <summary>Somebody who was drawn in the last frame, and their number among them all.</summary>
    public (Figure Who, int Place)? Find(long who)
    {
        int at = _figures.FindIndex(f => f.Who == who);
        return at < 0 ? null : (_figures[at], at);
    }

    public IEnumerable<Inhabited> Places => _towns.Select(t => t.People);

    /// <summary>Whoever a line of sight runs into first, and how far off they are.</summary>
    internal (Figure Who, double Distance)? Pick(in SightLine line)
    {
        (Figure, double)? found = null;
        double nearest = double.MaxValue;
        for (int i = 0; i < _figures.Count; i++)
            if (line.Meets(_figures[i].At, _levels[i], 0.6, 1.75) is var away && away < nearest)
                (found, nearest) = ((_figures[i], away), away);
        return found;
    }

    /// <summary>The soldiers about, with their camps and battles.</summary>
    public WarScene Soldiers { get; }

    private PeopleScene(WarScene soldiers) => Soldiers = soldiers;

    /// <summary>The town that somebody is from.</summary>
    public Inhabited? HomeOf(long who) => _towns.Find(t => t.People.Life.Knows(who))?.People;

    public string Census => $"{_towns.Sum(t => t.People.Life.People.Count)} people in {_towns.Count} places, {_figures.Count} in sight";

    public static PeopleScene Compose(SettledLand land, Vec3 center, WorldTime now, IReadOnlyList<Inhabited> places, IReadOnlyList<Carriageway> ways)
    {
        var scene = new PeopleScene(new WarScene(land, center, now, ways));
        foreach (Inhabited p in places)
        {
            var frame = new LocalFrame(p.Middle);
            double middle = land.Ground.At(p.Middle, 60).HeightMeters, reach = p.Life.Reach + 80;
            // The houses know how high the ground is; nobody is ever far from one.
            var sums = new Dictionary<(int, int), (double Sum, int Count)>();
            foreach (Placement b in p.Buildings)
            {
                var (x, y) = frame.ToLocal(b.At);
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        var key = (CellOf(x) + i, CellOf(y) + j);
                        var (sum, n) = sums.GetValueOrDefault(key);
                        int weight = i == 0 && j == 0 ? 4 : 1;
                        sums[key] = (sum + b.Level * weight, n + weight);
                    }
            }
            var footing = new Footing(frame);
            footing.Lay(p.Buildings);
            footing.Lay(ways, reach);
            scene._towns.Add(new Town(p, frame, middle, sums.ToDictionary(k => k.Key, k => (float)(k.Value.Sum / k.Value.Count)), footing, TrafficScene.ColoursOf(land, p.Life.Realm)));
        }
        return scene;
    }

    private static int CellOf(double x) => (int)Math.Floor(x / Cell);

    /// <param name="kit">Between Begin and End.</param>
    /// <param name="eye">Under the camera.</param>
    /// <param name="height">Metres of the camera above the ground.</param>
    /// <param name="wait">For a still picture: everybody has to be there at once.</param>
    /// <param name="close">Draws those one stands in front of, after its own Begin.</param>
    /// <param name="seconds">Of the clock on the wall.</param>
    internal void Queue(KitRenderer kit, PersonRenderer close, double seconds, Vec3 eye, Vec3 forward, double height, double aside, WorldTime now, bool wait)
    {
        _figures.Clear();
        _levels.Clear();
        (_close, _seconds) = (close, seconds);
        double range = Farthest + height * 0.8;
        if (height > 900) return;
        if (wait) Look(_shown, eye, range, now, true, forward, aside);
        else if (!Scout.Busy)
        {
            if (_asked) (_shown, _next) = (_next, _shown);
            Sight to = _next;
            _asked = true;
            Scout.Do(() => Look(to, eye, range, now, false, forward, aside));
        }
        foreach (var (who, colours, level, deck, age) in _shown.Folk)
        {
            _figures.Add(who);
            Draw(kit, who, colours, level, deck, age);
        }
        foreach (var (toy, level) in _shown.Toys) Draw(kit, toy, level);
        Soldiers.Queue(kit, eye, now, wait, _figures, (f, colours, level, deck) => Draw(kit, f, colours, level, deck));
    }

    private void Look(Sight to, Vec3 eye, double range, WorldTime now, bool wait, Vec3 forward, double aside)
    {
        to.Folk.Clear();
        to.Toys.Clear();
        foreach (Town town in _towns)
        {
            double away = Geo.Meters(town.People.Middle, eye);
            if (away > town.People.Life.Reach + range) continue;
            // Shadows fall into view from people who are not in it, but not from far.
            to.Figures.Clear();
            to.Playthings.Clear();
            town.People.Life.Collect(eye, range, now, to.Figures, wait, forward, aside, to.Playthings);
            foreach (Figure f in to.Figures)
            {
                double deck = town.Decks.On(f.At);
                to.Folk.Add((f, town.Colours, !double.IsNaN(deck) ? deck : LevelAt(town, f.At), !double.IsNaN(deck), town.People.Life.AgeOf(f.Who)));
            }
            foreach (Plaything toy in to.Playthings) to.Toys.Add((toy, LevelAt(town, toy.At)));
        }
    }

    private static double LevelAt(Town town, Vec3 at)
    {
        var (x, y) = town.Frame.ToLocal(at);
        return town.Levels.TryGetValue((CellOf(x), CellOf(y)), out float known) ? known : town.Level;
    }

    private PersonRenderer? _close;
    private double _seconds;

    private void Draw(KitRenderer kit, in Figure f, RealmColours colours, double level, bool deck, int? age = null)
    {
        _levels.Add(level);
        float ground = deck ? -1 : KitPlace.Afoot;
        // Close by, everybody is somebody.
        int years = age ?? (f.Age > 0 ? f.Age : f.Role switch
        {
            Role.Child => 6 + (int)(8 * Geo.Hash(f.Who, 6)),
            Role.Elder => 66 + (int)(15 * Geo.Hash(f.Who, 6)),
            >= Role.Guard => 18 + (int)(24 * Geo.Hash(f.Who, 6)),
            _ => 18 + (int)(45 * Geo.Hash(f.Who, 6))
        });
        if (_close!.Add(f, level, colours, years, _seconds, ground)) return;
        int child = f.Role == Role.Child ? Math.Clamp(years, 5, 13) : 0;
        double cycles = f.Moved / Townsfolk.Round(f.Role, f.Woman, f.Doing, child);
        float pose = f.Doing == Doing.Dead ? 0 : f.Doing == Doing.Fall ? (float)Math.Clamp(cycles * 8, 0, 7) : (float)((cycles - Math.Floor(cycles)) * 8);
        // Children come in three ages; the years between are the same ones a little smaller or larger.
        int like = child == 0 ? 0 : 6 + (child - 5) / 3 * 3;
        KitPlace place = KitPlace.On(f.At, f.Heading, level) with { Ground = ground, Pose = pose };
        if (child != 0) place.Scale = Townsfolk.Tall(child) / Townsfolk.Tall(like);
        kit.Add(Body(kit, f, colours, like), place, 1600);
    }

    /// <summary>What children play with that nobody holds.</summary>
    private static void Draw(KitRenderer kit, in Plaything toy, double level)
    {
        KitPlace place = KitPlace.On(toy.At, toy.Heading, level) with { Ground = KitPlace.Afoot };
        switch (toy.What)
        {
            case Toy.Ball:
                place.Lift = (float)toy.Lift;
                kit.Add(kit.Model(("toy", toy.What, toy.Look), lod => Toys.Ball(lod), 0.2f), place, 160);
                break;
            case Toy.Form:
                int length = (int)Math.Round(toy.Size * 10);
                kit.Add(kit.Model(("toy", toy.What, length), lod => Toys.Form(length / 10f, lod), 1.5f), place, 400);
                break;
            case Toy.Sheep:
                int look = toy.Look % 3;
                double round = toy.Moved / Creatures.MetresPerCycle(AnimalType.Sheep, Gait.Walk);
                place.Pose = toy.Moved > 0 ? (float)((round - Math.Floor(round)) * 8) : 0;
                place.Scale = 0.94f + 0.04f * (toy.Look % 4);
                kit.Add(kit.Cycle(("minded sheep", look), lod => Creatures.AnimalCycle(AnimalType.Sheep, 40 + look, lod), 1.2f), place, 900);
                break;
        }
    }

    /// <summary>The model of somebody doing something. Only soldiers and guards wear anybody's colours, so the rest are shared between realms.</summary>
    private KitModel Body(KitRenderer kit, in Figure f, RealmColours colours, int age)
    {
        Role role = f.Role;
        bool woman = f.Woman;
        int look = (int)((uint)f.Look % Townsfolk.Looks);
        Doing doing = f.Doing;
        RealmColours worn = role >= Role.Guard ? colours : default;
        var key = (role, woman, look, doing, worn, age);
        if (_bodies.TryGetValue(key, out KitModel? body)) return body;
        return _bodies[key] = kit.Cycle(("folk", key), lod => Townsfolk.Build(role, woman, look, worn, doing, lod, age), 2);
    }
}
