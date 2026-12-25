using System.Runtime.CompilerServices;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Core.Society.Warfare;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.App;

/// <summary>
/// The soldiers around and what they have put up: companies on the road, camps, battles. Who goes where
/// comes from <see cref="Campaigns"/>. Finding out what is on about a place takes a while the first
/// time, so that is asked off the frame thread, and asked again when the camera or the clock has moved on.
/// </summary>
public sealed class WarScene
{
    /// <summary>How far off soldiers and tents are looked for, metres.</summary>
    private const double Range = 3000;

    /// <summary>The same men wherever the camera goes: what has been worked out for one town is kept.</summary>
    private static readonly ConditionalWeakTable<SettledLand, Campaigns> Known = new();

    /// <summary>An operation, and about how high the ground is where it goes. Exactly is for the graphics card to say.</summary>
    private sealed class Company(SettledLand land, Operation operation)
    {
        private const double Cell = 48;
        private readonly LocalFrame _frame = new(operation.At);
        private readonly Dictionary<(int, int), double> _levels = new();
        public Operation Operation { get; } = operation;
        public int First, Count;

        public double LevelAt(Vec3 p)
        {
            var (x, y) = _frame.ToLocal(p);
            var key = ((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));
            return _levels.TryGetValue(key, out double known) ? known : _levels[key] = land.Ground.At(p, Cell).HeightMeters;
        }
    }

    private readonly SettledLand _land;
    private readonly Campaigns _campaigns;
    private readonly Footing _footing;
    private readonly Dictionary<int, RealmColours> _colours = new();
    private List<Company> _companies = new();
    private Task<IReadOnlyList<Operation>>? _asked;
    private (Vec3 From, WorldTime At) _answer, _question;

    public WarScene(SettledLand land, Vec3 center, WorldTime now, IEnumerable<Carriageway> ways)
    {
        _land = land;
        _campaigns = Of(land);
        _footing = new Footing(new LocalFrame(center));
        _footing.Lay(ways, 7000);
        Take(_campaigns.Near(center, Range, now), center, now);
    }

    public static Campaigns Of(SettledLand land) => Known.GetValue(land, l => new Campaigns(l));

    public Campaigns Campaigns => _campaigns;

    /// <summary>What is going on around, whether or not any of it is in view.</summary>
    public IEnumerable<Operation> Operations => _companies.Select(c => c.Operation);

    /// <summary>What somebody seen in the last frame is taking part in.</summary>
    /// <param name="place">Their number among all who were seen.</param>
    public Operation? OperationOf(int place) => _companies.Find(c => place >= c.First && place < c.First + c.Count)?.Operation;

    private void Take(IReadOnlyList<Operation> found, Vec3 from, WorldTime at)
    {
        _answer = (from, at);
        // Those that go on keep the ground they know.
        _companies = found.Select(op => _companies.Find(c => c.Operation == op) ?? new Company(_land, op)).ToList();
    }

    /// <summary>Adds the soldiers who are out, puts up their tents, and says how high each man stands.</summary>
    /// <param name="wait">For a still picture: do not leave anything for a later frame.</param>
    /// <param name="stand">Takes each with the level of the ground, or of the deck where the last is true.</param>
    public void Queue(KitRenderer kit, Vec3 eye, WorldTime now, bool wait, List<Figure> figures, Action<Figure, RealmColours, double, bool> stand)
    {
        double late = now.Hours - _answer.At.Hours;
        bool stale = late < -1e-6 || late > 0.2 || now.Pace != _answer.At.Pace || Geo.Meters(eye, _answer.From) > 500;
        if (stale && _asked == null)
        {
            _question = (eye, now);
            _asked = Core.Internal.Work.Aside(() => _campaigns.Near(eye, Range, now));
        }
        if (_asked != null && (wait || _asked.IsCompleted))
        {
            Take(_asked.Result, _question.From, _question.At);
            _asked = null;
        }

        foreach (Company company in _companies)
        {
            foreach (Placement p in company.Operation.Props(now))
            {
                var (model, place) = SettlementScene.ModelOf(kit, p);
                // Nobody levels a field for tents: they take the ground as it comes, and only a pole stands upright.
                place.Ground = p.What == Structure.WarBanner ? KitPlace.Afoot : 1;
                kit.Add(model, place, 6000);
            }
            company.First = figures.Count;
            company.Operation.Perform(now, figures);
            company.Count = figures.Count - company.First;
            for (int i = company.First; i < figures.Count; i++)
            {
                Figure f = figures[i];
                double deck = _footing.On(f.At);
                if (!_colours.TryGetValue(f.Realm, out RealmColours colours)) _colours[f.Realm] = colours = TrafficScene.ColoursOf(_land, f.Realm);
                stand(f, colours, double.IsNaN(deck) ? company.LevelAt(f.At) : deck, !double.IsNaN(deck));
            }
        }
    }
}
