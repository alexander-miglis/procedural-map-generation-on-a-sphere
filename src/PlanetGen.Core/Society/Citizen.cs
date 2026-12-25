using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What somebody is like. It shows in how they spend their time and not only in what is said of them.</summary>
[Flags]
public enum Temper
{
    None = 0,
    Cheerful = 1 << 0, Gloomy = 1 << 1, Sociable = 1 << 2, Shy = 1 << 3, Pious = 1 << 4, Worldly = 1 << 5, Hardworking = 1 << 6, Lazy = 1 << 7,
    FondOfDrink = 1 << 8, Early = 1 << 9, Late = 1 << 10, Generous = 1 << 11, Greedy = 1 << 12, Brave = 1 << 13, Timid = 1 << 14,
    Curious = 1 << 15, Gossip = 1 << 16, HotTempered = 1 << 17, Gentle = 1 << 18, Restless = 1 << 19
}

/// <summary>Somewhere about a town that people go: a door, a place at a stall, a bench, a corner to beg at.</summary>
public sealed class Spot
{
    /// <summary>Metres east and north of the middle of the place.</summary>
    public required double X, Y;
    /// <summary>The way somebody there faces, radians clockwise from north.</summary>
    public double Heading;
    /// <summary>Behind a door: whoever is there is out of sight.</summary>
    public bool Indoors;
    /// <summary>The nearest point of the ways, or -1.</summary>
    public int Node = -1;
    /// <summary>The building it belongs to, or -1.</summary>
    public int Building = -1;
    /// <summary>What it is, for telling: "the smithy", "the well".</summary>
    public string Name = "";
}

/// <summary>How somebody comes by their bread, which decides what their days look like.</summary>
internal enum Living : byte { House, Bench, Forge, Stall, Desk, Field, Haul, Quay, Inn, Altar, Cloister, School, Play, Rest, Leisure, Gate, Patrol, Beg, Steal, Play4Pay, Apprentice, Urchin }

/// <summary>One of the people of a place, who lives there, works there and is the same person tomorrow.</summary>
public sealed class Citizen
{
    public required int Index;
    /// <summary>The household, or -1 for those who have none.</summary>
    public required int Home;
    public required Role Role;
    public required bool Woman;
    public required int Age;
    public required Temper Temper;
    /// <summary>Where they sleep and where they work; for many the same door.</summary>
    public required Spot House, Work;
    public Spot? Tavern, Church, Bench, Front;
    /// <summary>The well they draw from, or -1, and which of its users they are.</summary>
    internal int Well = -1, WellTurn, MarketTurn = -1;
    /// <summary>For guards: which pair or gate, which of the two, and which of its shifts. For others -1.</summary>
    public int Patrol = -1, Shift, Side;
    /// <summary>Those they stand and talk with, and where in the round they stand.</summary>
    internal int Circle = -1, Seat;
    /// <summary>Which children they run with, whom they learn a trade from, and the school they go to or keep; -1 for none.</summary>
    internal int Gang = -1, Master = -1, School = -1;
    /// <summary>What they do for a living, in words.</summary>
    public string Trade = "";
    internal Living Living;
    /// <summary>What of all that <see cref="If"/> names is so of them, whatever the day.</summary>
    internal If Facts;
    /// <summary>The stages of their work, for those who have a trade.</summary>
    internal Trade? Craft;
    /// <summary>The how manieth of their household, or -1.</summary>
    internal sbyte Rank = -1;
    /// <summary>Sleeps where they serve or learn, with a family that is not their own.</summary>
    internal bool Kept;
    /// <summary>Their number among those who shoot on Sundays, or -1.</summary>
    internal short Butt = -1;

    /// <summary>Lives by stealing, whatever they say they do.</summary>
    public bool Thief => Living == Living.Steal;
    public bool Homeless => Living == Living.Beg;
    public bool Is(Temper what) => (Temper & what) != 0;
}

/// <summary>
/// One move of somebody's day: from where they were to where they do the next thing, and what that is.
/// They are at it from <see cref="Arrive"/> until the next leg departs. Hours are local, from the first
/// midnight.
/// </summary>
/// <param name="Lane">Metres right of the middle of the way.</param>
/// <param name="Why">What they are about, for telling.</param>
/// <param name="Game">What they take part in there, and in which place. It says where they are and what they do, from the moment they have joined in.</param>
internal readonly record struct Leg(double Depart, double Arrive, Spot From, Spot To, Doing Going, Doing Then, float Lane, string Why, Game? Game = null, int Seat = 0);

/// <summary>A way through the streets, as a line to be walked along.</summary>
internal sealed class WalkRoute
{
    private readonly double[] _x, _y, _half, _s;

    public double Length => _s[^1];

    public WalkRoute(List<(double X, double Y, double Half)> line)
    {
        int n = line.Count;
        _x = new double[n];
        _y = new double[n];
        _half = new double[n];
        _s = new double[n];
        for (int i = 0; i < n; i++)
        {
            // Nobody walks to the middle of a crossing and turns on their heel.
            bool inner = i > 0 && i + 1 < n;
            _x[i] = inner ? (line[i - 1].X + 2 * line[i].X + line[i + 1].X) / 4 : line[i].X;
            _y[i] = inner ? (line[i - 1].Y + 2 * line[i].Y + line[i + 1].Y) / 4 : line[i].Y;
            _half[i] = line[i].Half;
            if (i > 0) _s[i] = _s[i - 1] + Math.Max(1e-3, Math.Sqrt((_x[i] - _x[i - 1]) * (_x[i] - _x[i - 1]) + (_y[i] - _y[i - 1]) * (_y[i] - _y[i - 1])));
        }
    }

    /// <summary>The place some metres along, a lane's width right of the middle, and the way it runs there.</summary>
    public (double X, double Y, double Heading) At(double s, double lane)
    {
        s = Math.Clamp(s, 0, Length);
        int i = Array.BinarySearch(_s, s);
        i = Math.Clamp(i < 0 ? ~i : i, 1, _s.Length - 1);
        double t = (s - _s[i - 1]) / (_s[i] - _s[i - 1]);
        // The direction turns evenly from the middle of one piece to the middle of the next.
        var (dx, dy) = Way(i);
        var (ex, ey) = t < 0.5 ? i > 1 ? Way(i - 1) : (dx, dy) : i + 1 < _s.Length ? Way(i + 1) : (dx, dy);
        double u = Math.Abs(t - 0.5);
        dx += (ex - dx) * u;
        dy += (ey - dy) * u;
        double l = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
        dx /= l;
        dy /= l;
        double half = _half[i - 1] + (_half[i] - _half[i - 1]) * t;
        // Narrow ways are walked in the middle, and doors are gone through there too.
        double aside = Math.Clamp(lane, -Math.Max(0, half - 0.35), Math.Max(0, half - 0.35)) * Math.Clamp(Math.Min(s, Length - s) / 5, 0, 1);
        return (_x[i - 1] + (_x[i] - _x[i - 1]) * t + dy * aside, _y[i - 1] + (_y[i] - _y[i - 1]) * t - dx * aside, Math.Atan2(dx, dy));
    }

    private (double, double) Way(int i)
    {
        double l = _s[i] - _s[i - 1];
        return ((_x[i] - _x[i - 1]) / l, (_y[i] - _y[i - 1]) / l);
    }
}
