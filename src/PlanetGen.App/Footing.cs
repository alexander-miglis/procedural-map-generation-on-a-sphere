using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.App;

/// <summary>What there is to walk on that is not the ground: bridges, quays, jetties.</summary>
internal sealed class Footing
{
    private const double Cell = 32;

    private readonly record struct Deck(double X, double Y, double AlongX, double AlongY, double Length, double Half, double From, double To);

    private readonly Dictionary<(int, int), List<Deck>> _decks = new();
    private readonly LocalFrame _frame;

    public Footing(LocalFrame frame) => _frame = frame;

    public void Lay(IEnumerable<Placement> landings)
    {
        foreach (Placement b in landings)
        {
            if (b.What is not (Structure.Jetty or Structure.Quay)) continue;
            var (x, y) = _frame.ToLocal(b.At);
            bool jetty = b.What == Structure.Jetty;
            double turn = jetty ? b.Heading : b.Heading + Math.PI / 2, s = Math.Sin(turn), c = Math.Cos(turn), level = b.Level + (jetty ? TrafficScene.JettyDeck : 0);
            Lay(new Deck(x - s * b.Length / 2, y - c * b.Length / 2, s, c, b.Length, (jetty ? Footprint.JettyWidth : Footprint.QuayThickness) / 2, level, level));
        }
    }

    /// <summary>The bridges on some ways that are within reach of the middle, metres.</summary>
    public void Lay(IEnumerable<Carriageway> ways, double reach)
    {
        foreach (Bridge b in ways.SelectMany(w => w.Bridges))
        {
            var (ax, ay) = _frame.ToLocal(b.A);
            if (ax * ax + ay * ay > reach * reach) continue;
            var (bx, by) = _frame.ToLocal(b.B);
            double l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (l > 0.5) Lay(new Deck(ax, ay, (bx - ax) / l, (by - ay) / l, l, b.HalfWidth + 0.4, b.DeckA, b.DeckB));
        }
    }

    private void Lay(Deck d)
    {
        var seen = new HashSet<(int, int)>();
        for (double s = 0; s <= d.Length + Cell / 2; s += Cell / 2)
            for (int side = -1; side <= 1; side++)
            {
                double at = Math.Min(s, d.Length);
                var key = (CellOf(d.X + d.AlongX * at + d.AlongY * side * d.Half), CellOf(d.Y + d.AlongY * at - d.AlongX * side * d.Half));
                if (!seen.Add(key)) continue;
                if (!_decks.TryGetValue(key, out var here)) _decks[key] = here = new();
                here.Add(d);
            }
    }

    /// <summary>How high somebody stands who is on something built, or not a number on the ground.</summary>
    public double On(Vec3 at)
    {
        if (_decks.Count == 0) return double.NaN;
        var (x, y) = _frame.ToLocal(at);
        if (!_decks.TryGetValue((CellOf(x), CellOf(y)), out var decks)) return double.NaN;
        foreach (Deck d in decks)
        {
            double dx = x - d.X, dy = y - d.Y, along = dx * d.AlongX + dy * d.AlongY;
            if (along < 0 || along > d.Length || Math.Abs(dx * d.AlongY - dy * d.AlongX) > d.Half) continue;
            return d.From + (d.To - d.From) * along / d.Length;
        }
        return double.NaN;
    }

    private static int CellOf(double x) => (int)Math.Floor(x / Cell);
}
