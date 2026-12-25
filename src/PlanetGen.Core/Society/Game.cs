using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

/// <summary>What children have about them that nobody holds.</summary>
public enum Toy : byte
{
    /// <summary>A ball of leather stuffed with hair.</summary>
    Ball,
    /// <summary>A low bench for a school in the open: <see cref="Plaything.Size"/> metres long.</summary>
    Form,
    /// <summary>One of a few sheep that a child minds.</summary>
    Sheep
}

/// <param name="Lift">Metres its middle, or its feet, are above the ground.</param>
/// <param name="Moved">Metres it has come, or 0 while it stands.</param>
public readonly record struct Plaything(Toy What, Vec3 At, double Lift, double Heading, double Moved, double Size, int Look);

internal enum Play : byte { Tag, Hoops, Horses, Ring, Swords, Bones, Ball, Doll, Crows, Flock, Lesson, Choir }

/// <summary>Room to play in: metres east and north of the middle of the place, the way it runs, and half its length and width.</summary>
internal readonly record struct Ground(double X, double Y, double Heading, double Long, double Wide);

/// <summary>
/// Something a few of them do together, for as long as it lasts. Where each one is follows from their number and the
/// seconds since it began, so that they keep out of each other's way and in time without knowing of one another.
/// </summary>
internal sealed class Game
{
    public readonly Play Kind;
    public readonly Ground Ground;
    public readonly int Players;
    /// <summary>The hour, local, from which its seconds are counted.</summary>
    public readonly double From;
    /// <summary>How tall they are beside a grown man, on average.</summary>
    public readonly double Size;
    public readonly string Why;
    /// <summary>Where each comes to join in, and leaves from.</summary>
    public readonly Spot[] Seats;
    /// <summary>Those who are in it, by seat; the first of a lesson is who teaches.</summary>
    public readonly int[] Who;
    private readonly long _seed;
    private readonly int _abreast;

    public Game(Play kind, Ground ground, int[] who, double from, double size, long seed, string why, string where, Func<double, double, int> node)
    {
        (Kind, Ground, Who, Players, From, Size, _seed, Why) = (kind, ground, who, who.Length, from, size, seed, why);
        _abreast = Math.Clamp((int)((2 * ground.Wide - 0.2) / Elbow), 2, 4);
        Seats = new Spot[Players];
        for (int i = 0; i < Players; i++)
        {
            var (x, y, heading, _, _) = At(i, 0);
            Seats[i] = new Spot { X = x, Y = y, Heading = heading, Node = node(x, y), Name = where };
        }
    }

    /// <summary>How far from its middle anybody gets, metres.</summary>
    public double Reach => Kind == Play.Flock ? 9 : Ground.Long + Ground.Wide + 1;

    private double H(long what, long which = 0) => Geo.Hash(_seed, what, which);

    private (double X, double Y) Out(double along, double aside)
    {
        double s = Math.Sin(Ground.Heading), c = Math.Cos(Ground.Heading);
        return (Ground.X + s * along + c * aside, Ground.Y + c * along - s * aside);
    }

    // ---------------------------------------------------------------- where everybody is

    /// <param name="t">Real seconds since it began.</param>
    /// <returns>As <see cref="Figure"/> has it.</returns>
    public (double X, double Y, double Heading, Doing Doing, double Moved) At(int seat, double t)
    {
        t = Math.Max(t, 0);
        double own = 40 * H(1, seat);
        switch (Kind)
        {
            case Play.Tag: return Chase(seat, t, 3.0 * Size, 17, 7);
            case Play.Crows: return Chase(seat, t, 2.8 * Size, 5, 6);
            case Play.Hoops or Play.Horses:
            {
                double v = (Kind == Play.Hoops ? 2.5 : 2.7) * Size, gap = Math.Min(Around / Players, 3.4), s = v * t + Math.Min(0.5, 0.17 * gap) * Math.Sin(0.8 * t + own) - gap * seat;
                var (u, w, way) = Track(s);
                var (x, y) = Out(u, w);
                return (x, y, Ground.Heading + way, Kind == Play.Hoops ? Doing.Hoop : Doing.Gallop, s + 200);
            }
            case Play.Ring:
            {
                // Round and round, and then everybody shouts.
                const double Turning = 14, Shout = 2.4;
                double r = RingOf(Players), v = 1.25 * Size / 0.7, gone = v * Going(t, Turning, Shout, out double still);
                double a = 2 * Math.PI * seat / Players + gone / r, bigger = still > 0 ? 0.12 * Math.Sin(Math.PI * Math.Min(1, still / Shout)) : 0;
                return (Ground.X + Math.Sin(a) * (r + bigger), Ground.Y + Math.Cos(a) * (r + bigger), a + Math.PI, still > 0 ? Doing.Cheer : Doing.Ring, still > 0 ? still : gone + 100);
            }
            case Play.Swords: return Duel(seat, t, own);
            case Play.Bones:
            {
                double a = 2 * Math.PI * seat / Players + H(2), r = 0.50 + 0.07 * Players;
                return (Ground.X + Math.Sin(a) * r, Ground.Y + Math.Cos(a) * r, a + Math.PI, Doing.Crouch, t + own);
            }
            case Play.Doll:
            {
                // Side by side on the step, turned to each other.
                double aside = (seat - (Players - 1) / 2.0) * 0.72;
                var (x, y) = Out(0, aside);
                return (x, y, Ground.Heading - 0.5 * Math.Sign(aside), Doing.Doll, t + own);
            }
            case Play.Ball:
            {
                var (u, w) = Stand(seat);
                var (x, y) = Out(u, w);
                var (bx, by, _) = BallAt(t);
                double pass = Math.Floor(t / Pass), f = t / Pass - pass;
                bool mine = Turn(pass) == seat && f < 0.5 || Turn(pass + 1) == seat && f >= 0.5;
                return (x, y, Math.Atan2(bx - x, by - y), mine ? Doing.Kick : Doing.Stand, mine ? f * Pass : t + own);
            }
            case Play.Flock:
            {
                var (u, w, way, moved) = Wander(1000 + seat, t, 5.2, 21, 0.95, true);
                var (x, y) = Out(u, w);
                // Standing, they watch over the flock.
                return moved > 0 ? (x, y, Ground.Heading + way, Doing.Drive, moved) : (x, y, Math.Atan2(Ground.X - x, Ground.Y - y), Doing.Herd, t + own);
            }
            case Play.Choir:
            {
                if (seat == 0) return (Ground.X, Ground.Y, Ground.Heading + Math.PI, Doing.Talk, t);
                double a = (seat - Players / 2.0) * 0.42, r = 1.7;
                var (x, y) = Out(-Math.Cos(a) * r, Math.Sin(a) * r);
                return (x, y, Math.Atan2(Ground.X - x, Ground.Y - y), Doing.Sing, t);
            }
            default: return Lesson(seat, t, own);
        }
    }

    /// <summary>Seconds spent going out of so many, when each spell of it is followed by a rest; and how long the rest has lasted.</summary>
    private static double Going(double t, double spell, double rest, out double still)
    {
        double n = Math.Floor(t / (spell + rest)), into = t - n * (spell + rest);
        still = into > spell ? into - spell : 0;
        return n * spell + Math.Min(into, spell);
    }

    // ---- running round

    private double Bend => Math.Clamp(Ground.Wide, 0.9, 2.6);
    private double Straight => Math.Max(0.5, Ground.Long - Bend);
    private double Around => 4 * Straight + 2 * Math.PI * Bend;

    /// <summary>A track of two straights and two bends: metres along the ground and across it, and the way it runs.</summary>
    private (double U, double W, double Way) Track(double s)
    {
        double r = Bend, h = Straight;
        s -= Around * Math.Floor(s / Around);
        if (s < 2 * h) return (s - h, -r, 0);
        s -= 2 * h;
        if (s < Math.PI * r) return (h + r * Math.Sin(s / r), -r * Math.Cos(s / r), s / r);
        s -= Math.PI * r;
        if (s < 2 * h) return (h - s, r, Math.PI);
        s -= 2 * h;
        return (-h - r * Math.Sin(s / r), r * Math.Cos(s / r), Math.PI + s / r);
    }

    private (double X, double Y, double Heading, Doing Doing, double Moved) Chase(int seat, double t, double v, double spell, double rest)
    {
        double late = 0.22 * seat, ran = Going(Math.Max(0, t - late), spell, rest, out double still);
        double gap = Math.Min(1.9, 0.72 * Around / Players), astray = gap / 1.9;
        (double X, double Y) Where(double r, int who)
        {
            // Dodging as they go: each in a way of their own.
            double s = v * r - gap * who + 0.5 * astray * Math.Sin(0.75 * r + 6 * H(3, who));
            var (u, w, _) = Track(s);
            return Out(u + 0.3 * astray * Math.Sin(0.9 * r + 6 * H(4, who)), w * (1 - 0.26 * (1 + Math.Sin(1.15 * r + 6 * H(5, who)))));
        }
        var (x, y) = Where(ran, seat);
        var (ax, ay) = Where(ran + 0.12, seat);
        var (bx, by) = Where(ran - 0.12, seat);
        double way = Math.Atan2(ax - bx, ay - by);
        double into = t - late - Math.Floor((t - late) / (spell + rest)) * (spell + rest);
        // At rest they turn to whoever is in the middle of the pack.
        double turned = still > 0 ? Geo.Smooth(0, 0.6, still) : t > spell ? 1 - Geo.Smooth(0, 0.5, into) : 0;
        if (turned > 0 && Players > 1 && Kind == Play.Tag)
        {
            var (mx, my) = Where(ran, seat == Players / 2 ? 0 : Players / 2);
            way += Math.IEEERemainder(Math.Atan2(mx - x, my - y) - way, 2 * Math.PI) * turned;
        }
        if (still > 0) return (x, y, way, Kind == Play.Crows || (seat + (int)(t / (spell + rest))) % 3 == 0 ? Doing.Cheer : Doing.Stand, still + 5 * H(6, seat));
        return (x, y, way, Doing.Run, v * ran + 50);
    }

    // ---- standing up to each other

    /// <summary>Radius of a ring of children hand in hand, metres.</summary>
    public static double RingOf(int players) => HandToHand / Math.Sin(Math.PI / Math.Max(players, 3));

    /// <summary>In a ring: from the middle of a child to where their hand is in the next one's, metres to the side.</summary>
    public const double HandToHand = 0.42;

    /// <summary>Seconds to a blow, which is a round of <see cref="Doing.Fence"/>.</summary>
    public const double Stroke = 1.24;

    private (double X, double Y, double Heading, Doing Doing, double Moved) Duel(int seat, double t, double own)
    {
        const double Bout = 9 * Stroke, Breath = 4;
        int pairs = Players / 2, pair = seat / 2;
        if (pair >= pairs)
        {
            // One too many: they say who has won.
            var (sx, sy) = Out((0.5 - pairs / 2.0) * 2.6 + 1.3, Math.Min(Ground.Wide, 1.5));
            return (sx, sy, Math.Atan2(Ground.X - sx, Ground.Y - sy), Going(t, Bout, Breath, out double over) > 0 && over > 0 ? Doing.Cheer : Doing.Stand, t + own);
        }
        Going(t + 5 * pair, Bout, Breath, out double still);
        double turn = 6 * H(7, pair) + 0.09 * t + 0.5 * Math.Sin(0.31 * t + pair), reach = 0.80 * Size + (still > 0 ? 0.10 * Geo.Smooth(0, 1, still) : 0.05 * Math.Sin(1.3 * t));
        var (x, y) = Out((pair - (pairs - 1) / 2.0) * 2.6 + 0.2 * Math.Sin(0.8 * t + pair), 0);
        double side = seat % 2 == 0 ? 1 : -1, s = Math.Sin(turn), c = Math.Cos(turn);
        bool won = seat % 2 == (int)Math.Floor((t + 5 * pair) / (Bout + Breath)) % 2;
        // One strikes while the other draws back. When it is over they finish the blow, and the one who lost stays on guard.
        double into = t + 5 * pair - Math.Floor((t + 5 * pair) / (Bout + Breath)) * (Bout + Breath), late = seat % 2 * Stroke / 2 * Geo.Smooth(0, Stroke, into);
        double beat = Math.Min(into + late, (Math.Ceiling((Bout + late) / Stroke - 0.01) + 0.04 * Math.Sin(2 * into)) * Stroke);
        return (x + s * reach * side, y + c * reach * side, turn + (side > 0 ? Math.PI : 0), won && still > Stroke / 2 && still < Breath - 0.4 ? Doing.Boast : Doing.Fence, won && still > Stroke / 2 && still < Breath - 0.4 ? still : beat);
    }

    // ---- the ball

    /// <summary>Seconds from one kick to the next, which is a round of <see cref="Doing.Kick"/>.</summary>
    public const double Pass = 2;

    private (double U, double W) Stand(int seat)
    {
        double a = 2 * Math.PI * (seat + 0.25) / Players;
        return (Math.Sin(a) * Math.Min(Ground.Long, 2.9), Math.Cos(a) * Math.Min(Ground.Wide, 2.3));
    }

    private int Turn(double pass) => (int)(((long)pass * (Players >= 5 ? 2 : 1)) % Players);

    /// <summary>Where the ball is, and how high.</summary>
    private (double X, double Y, double Lift) BallAt(double t)
    {
        double pass = Math.Floor(t / Pass), f = t / Pass - pass;
        (double U, double W) Foot(double n)
        {
            var (u, w) = Stand(Turn(n));
            double k = 1 - 0.40 / Math.Sqrt(u * u + w * w);
            return (u * k, w * k);
        }
        var (au, aw) = Foot(pass);
        var (bu, bw) = Foot(pass + 1);
        double way = Math.Min(1, f / 0.62), slow = way * (1.6 - 0.6 * way);
        var (x, y) = Out(au + (bu - au) * slow, aw + (bw - aw) * slow);
        // One in three goes through the air.
        double high = H(8, (long)pass) < 0.35 ? 0.7 : 0.1;
        return (x, y, 0.09 + high * 4 * way * (1 - way));
    }

    // ---- here and there

    /// <summary>From one place to another within a circle, or on its edge, and a while at each.</summary>
    /// <returns>Metres along and across, the way they go, and metres come since they last stood, 0 while they stand.</returns>
    private (double U, double W, double Way, double Moved) Wander(long who, double t, double meters, double every, double speed, bool edge = false)
    {
        t += every * H(9, who);
        double n = Math.Floor(t / every), into = t - n * every;
        (double, double) Post(double k)
        {
            double a = edge ? 2 * Math.PI * H(10, who) + k * 0.75 : 2 * Math.PI * H(10, who * 4096 + (long)k), r = edge ? meters : meters * Math.Sqrt(H(11, who * 4096 + (long)k));
            return (Math.Sin(a) * r, Math.Cos(a) * r);
        }
        var (au, aw) = Post(n - 1);
        var (bu, bw) = Post(n);
        double far = Math.Sqrt((bu - au) * (bu - au) + (bw - aw) * (bw - aw)), gone = Math.Min(far, into * speed), k = far < 1e-6 ? 1 : gone / far;
        return (au + (bu - au) * k, aw + (bw - aw) * k, Math.Atan2(bw - aw, bu - au), gone < far ? Math.Max(gone, 1e-3) : 0);
    }

    // ---- school

    private const double Elbow = 0.62, RowToRow = 1.05, ToTeacher = 1.9;

    private int Rows => (Players - 2) / _abreast + 1;
    private double TeacherAt => (ToTeacher + (Rows - 1) * RowToRow) / 2;

    private (double X, double Y, double Heading, Doing Doing, double Moved) Lesson(int seat, double t, double own)
    {
        if (seat == 0)
        {
            // Up and down before the class, with a word to each side of it.
            const double Spell = 15, Speed = 0.9;
            double n = Math.Floor(t / Spell), into = t - n * Spell, wide = Math.Min(Ground.Wide - 0.4, 0.9), side = (long)n % 2 == 0 ? 1 : -1, walk = 2 * wide / Speed;
            bool walks = into < walk && n > 0;
            var (tx, ty) = Out(TeacherAt, walks ? side * (Speed * into - wide) : side * wide);
            return walks ? (tx, ty, Ground.Heading + side * Math.PI / 2, Doing.Walk, Speed * into) : (tx, ty, Ground.Heading + Math.PI + 0.3 * side, Doing.Talk, t);
        }
        int row = (seat - 1) / _abreast, across = (seat - 1) % _abreast, inRow = Math.Min(_abreast, Players - 1 - row * _abreast);
        // One after the other gets up and says it.
        double turn = Math.Floor(t / 13), said = t - turn * 13;
        bool stands = said is > 1.5 and < 11 && 1 + (int)(H(12, (long)turn) * (Players - 1)) == seat;
        var (x, y) = Out(TeacherAt - ToTeacher - row * RowToRow + (stands ? 0.26 : 0), (across - (inRow - 1) / 2.0) * Elbow);
        return (x, y, Ground.Heading, stands ? Doing.Recite : Doing.Learn, t + own);
    }

    // ---------------------------------------------------------------- what they play with

    /// <summary>The forms of a school, which stand there whether anybody is on them or not.</summary>
    public void Forms(LocalFrame frame, List<Plaything> to)
    {
        for (int row = 0; row < Rows; row++)
        {
            int inRow = Math.Min(_abreast, Players - 1 - row * _abreast);
            var (x, y) = Out(TeacherAt - ToTeacher - row * RowToRow, 0);
            to.Add(new Plaything(Toy.Form, frame.ToWorld(x, y), 0, Ground.Heading, 0, inRow * Elbow + 0.1, row));
        }
    }

    public void Playthings(LocalFrame frame, double t, List<Plaything> to)
    {
        t = Math.Max(t, 0);
        if (Kind == Play.Ball)
        {
            var (x, y, lift) = BallAt(t);
            to.Add(new Plaything(Toy.Ball, frame.ToWorld(x, y), lift, 2.2 * t, 0, 0.18, (int)(H(13) * 3)));
        }
        if (Kind != Play.Flock) return;
        for (int i = 0, n = 5 + (int)(4 * H(14)); i < n; i++)
        {
            var (u, w, way, moved) = Wander(i, t, 3.6, 16 + 9 * H(15, i), 0.55);
            var (x, y) = Out(u, w);
            to.Add(new Plaything(Toy.Sheep, frame.ToWorld(x, y), 0, Ground.Heading + way, moved, 1, i));
        }
    }
}
