using PlanetGen.Core.Landscape;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>What goes about on its feet, on the sea floor or on the water: from one place to the next, and what it does there.</summary>
public sealed partial class WildlifeScene
{
    /// <summary>
    /// The day of one animal, spent from the front until nothing is left of the time that has passed. Every
    /// piece begins and ends standing, so that each motion can be entered from the same pose.
    /// </summary>
    private struct Life
    {
        public double Left, X, Y, Heading;
        public Motion From, To;
        /// <summary>Rounds of the motion, or 0..1 of the way from one to another.</summary>
        public double Cycles;
        private readonly Habit _habit;
        private readonly double _turning, _pace;
        private readonly Motion _stand, _walk;

        public Life(Habit habit, double left, double x, double y, double heading, double pace)
        {
            (_habit, Left, X, Y, Heading, _pace) = (habit, left, x, y, heading, pace);
            _turning = 2.6 / (0.5 + 0.38 * habit.Length);
            (_stand, _walk) = (Fit(habit.Kind, Motion.Stand), Fit(habit.Kind, habit.Way == Way.Bottom ? Motion.Swim : Motion.Walk));
            (From, To, Cycles) = (_stand, _stand, 0);
        }

        /// <summary>At one thing for so long. True when the time is up during it.</summary>
        public bool Be(Motion what, double seconds)
        {
            what = Fit(_habit.Kind, what);
            double join = what == _stand ? 0 : Math.Min(0.9, seconds * 0.3), beat = Beat(_habit, what, _pace), middle = seconds - 2 * join;
            if (Left >= seconds) { Left -= seconds; return false; }
            double rounds = Math.Max(1, Math.Round(middle / beat));
            if (Left < join) (From, To, Cycles) = (_stand, what, Left / join);
            else if (Left < join + middle) (From, To, Cycles) = (what, what, Swims(what) ? 0 : (Left - join) / middle * rounds);
            else (From, To, Cycles) = (what, _stand, (Left - join - middle) / join);
            return true;
        }

        /// <summary>What only ever swims lies still by not beating its tail.</summary>
        private static bool Swims(Motion what) => what is Motion.Swim or Motion.Fly;

        public readonly double Takes(double x, double y, double heading) => Turn(Math.Atan2(x - X, y - Y)) + Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y)) / _pace + 0.6 + (double.IsNaN(heading) ? 0 : 3.2 / _turning + 0.6);
        private readonly double Turn(double heading) => Math.Abs(Math.IEEERemainder(heading - Heading, Math.Tau)) / _turning;

        /// <summary>Turns, and walks there. True when the time is up on the way.</summary>
        public bool Go(double x, double y)
        {
            double dx = x - X, dy = y - Y, far = Math.Sqrt(dx * dx + dy * dy);
            if (far < 0.02) return false;
            return Move(Math.Atan2(dx, dy), far, x, y);
        }

        public bool Face(double heading) => Math.Abs(Math.IEEERemainder(heading - Heading, Math.Tau)) > 0.05 && Move(heading, 0, X, Y);

        private bool Move(double heading, double far, double x, double y)
        {
            const double join = 0.3;
            double by = Math.IEEERemainder(heading - Heading, Math.Tau), turn = Math.Abs(by) / _turning, walk = far / _pace, beat = Beat(_habit, _walk, _pace);
            double all = join + turn + walk + join;
            if (Left >= all)
            {
                Left -= all;
                (X, Y, Heading) = (x, y, heading);
                return false;
            }
            double turnRounds = turn < 0.05 ? 0 : Math.Max(1, Math.Round(turn / beat * 0.7)), walkRounds = far < 0.02 ? 0 : Math.Max(1, Math.Round(walk / beat));
            if (Left < join) (From, To, Cycles) = (_stand, _walk, Left / join);
            else if (Left < join + turn)
            {
                double u = (Left - join) / turn;
                Heading += by * u * u * (3 - 2 * u);
                (From, To, Cycles) = (_walk, _walk, u * turnRounds);
            }
            else
            {
                double u = walk <= 0 ? 1 : Math.Clamp((Left - join - turn) / walk, 0, 1);
                Heading = heading;
                X += (x - X) * u;
                Y += (y - Y) * u;
                if (Left < join + turn + walk) (From, To, Cycles) = (_walk, _walk, u * walkRounds);
                else (From, To, Cycles) = (_walk, _stand, (Left - join - turn - walk) / join);
            }
            return true;
        }
    }

    private static bool Hunts(Species kind) => kind is Species.Wolf or Species.Lion or Species.Leopard or Species.Cheetah or Species.Tiger or Species.Lynx or Species.SnowLeopard
        or Species.Hyena or Species.PolarBear or Species.Crocodile or Species.SnowyOwl or Species.Seal or Species.Walrus or Species.Penguin or Species.Viper;

    /// <summary>Seconds from one move of the whole group to the next.</summary>
    private static double Stays(Group g) => g.Habit.Way == Way.Band ? 110 + 80 * g.H(40) : 60 + 60 * g.H(40);

    private void Roam(KitRenderer kit, Group g, double range)
    {
        Habit h = g.Habit;
        bool shown = Shift(g);
        for (int i = 0; i < g.Count; i++)
        {
            Life life = LifeOf(g, i, _seconds, _dark);
            double x = life.X, y = life.Y, heading = life.Heading, lift = 0, cycles = life.Cycles;
            Motion from = life.From, to = life.To;
            if (shown) Flee(g, i, ref x, ref y, ref heading, ref lift, ref from, ref to, ref cycles);
            double level = g.Afloat ? 0 : g.Floor;
            if (g.Afloat && lift <= 0 && from is Motion.Stand or Motion.Walk or Motion.Feed or Motion.Lie && from == to)
            {
                // The same life, spent afloat.
                from = to = Motion.Swim;
                cycles = life.From == Motion.Walk ? cycles : _seconds / Beat(h, Motion.Swim, 0.15) + g.H(43, i);
            }
            else if (g.Afloat && lift <= 0 && from != to) { from = to = Motion.Swim; cycles = _seconds / Beat(h, Motion.Swim, 0.15) + g.H(43, i); }
            float ground = g.Afloat ? lift > 0 ? -1 : KitPlace.Afloat : lift > 0.05 ? KitPlace.Afoot : KitPlace.Stepping;
            Put(kit, g, i, from, to, cycles, x, y, g.Afloat ? lift : level, heading, 0, 0, ground, g.Afloat ? 0 : lift, range);
        }
    }

    /// <summary>Where one of them is at some time, and what it is at.</summary>
    private static Life LifeOf(Group g, int i, double seconds, double dark)
    {
        double lasts = Stays(g), clock = seconds + g.H(41) * lasts * 9, pace = g.Habit.Pace * (0.88 + 0.24 * g.H(42, i));
        long turn = (long)Math.Floor(clock / lasts);
        var (px, py) = Stand(g, i, turn - 1);
        var (qx, qy) = Stand(g, i, turn);
        Life life = new(g.Habit, clock - turn * lasts, px, py, Facing(g, i, turn - 1), pace);
        Live(ref life, g, i, turn, lasts, qx, qy, pace, dark);
        return life;
    }

    /// <summary>One stay: over from the last place, a while of this and that, and back in line in time to leave.</summary>
    private static void Live(ref Life life, Group g, int i, long turn, double lasts, double qx, double qy, double pace, double dark)
    {
        Habit h = g.Habit;
        double lazy = g.H(44, i * 1000L + turn);
        if (life.Be(Motion.Stand, 0.5 + 7 * lazy) || life.Go(qx, qy)) return;
        double facing = Facing(g, i, turn), spent = 0;
        // What is left of the stay, counted from here.
        double whole = Remaining(g, i, turn, lasts, lazy, qx, qy, pace);
        bool sleepy = dark > 0.3 + 0.5 * g.H(45, i) != h.ByNight;
        bool hunter = Hunts(h.Kind);
        for (int j = 0; j < 40; j++)
        {
            long key = i * 4096L + (turn & 0xFFFFF) * 64 + j;
            double home = life.Takes(qx, qy, facing), free = whole - spent - home - 0.5, roll = g.H(46, key);
            if (free < 7) break;
            if (roll < 0.34 && h.Way != Way.Colony || roll < 0.07)
            {
                // A few steps to better grass.
                double a = g.H(47, key) * Math.Tau, r = g.Apart * (0.3 + 0.8 * g.H(48, key)), x = qx + Math.Sin(a) * r, y = qy + Math.Cos(a) * r, takes = Walked(life, x, y, pace, h);
                if (takes < free) { spent += takes; if (life.Go(x, y)) return; continue; }
            }
            double much = g.H(49, key);
            Motion what = sleepy ? much < 0.75 ? Motion.Lie : Motion.Stand
                        : hunter ? much < 0.55 ? Motion.Lie : much < 0.92 ? Motion.Stand : Motion.Feed
                        : much < 0.60 ? Motion.Feed : much < 0.86 ? Motion.Stand : Motion.Lie;
            double seconds = Math.Min(free, (what == Motion.Lie ? 26 : 7) + 14 * g.H(50, key));
            spent += seconds;
            if (life.Be(what, seconds)) return;
        }
        if (life.Go(qx, qy) || life.Face(facing)) return;
        life.Be(Motion.Stand, 1e6);
    }

    private static double Walked(in Life life, double x, double y, double pace, Habit h)
    {
        Life l = new(h, 1e9, life.X, life.Y, life.Heading, pace);
        l.Go(x, y);
        return 1e9 - l.Left;
    }

    /// <summary>Seconds from when it has arrived until it is time to leave.</summary>
    private static double Remaining(Group g, int i, long turn, double lasts, double lazy, double qx, double qy, double pace)
    {
        var (px, py) = Stand(g, i, turn - 1);
        Life l = new(g.Habit, 1e9, px, py, Facing(g, i, turn - 1), pace);
        l.Go(qx, qy);
        return lasts - (0.5 + 7 * lazy) - (1e9 - l.Left);
    }

    /// <summary>The post that the group has at a time, and a place in it for each.</summary>
    private static (double X, double Y) Stand(Group g, int i, long turn)
    {
        Post p = g.Posts[(int)(g.H(51, turn) * g.Posts.Length)];
        // Spread like the seeds of a sunflower, not too neatly, and turned another way each time.
        double r = g.Apart * 0.62 * Math.Sqrt(i + 0.35), a = i * 2.39996 + g.H(52, turn) * Math.Tau, loose = g.Apart * 0.34;
        double x = Math.Sin(a) * r * 1.35 + (g.H(53, i * 4096L + (turn & 0xFFFFF)) - 0.5) * 2 * loose, y = Math.Cos(a) * r + (g.H(54, i * 4096L + (turn & 0xFFFFF)) - 0.5) * 2 * loose;
        if (p.Room is { } room)
        {
            // Not up the rocks nor into the water: those on that side stand closer.
            double k = (Math.Atan2(x, y) / Math.Tau + 1) % 1 * room.Length, far = Math.Sqrt(x * x + y * y), free = Math.Min(room[(int)k % room.Length], room[((int)k + 1) % room.Length]);
            if (far > free) (x, y) = (x * free / far, y * free / far);
        }
        return (p.X + x, p.Y + y);
    }

    /// <summary>The way it faces when it is about to set out: more or less the way the others do.</summary>
    private static double Facing(Group g, int i, long turn) => (g.H(55, turn) + 0.42 * (g.H(56, i * 4096L + (turn & 0xFFFFF)) - 0.5)) * Math.Tau;

    // ---------------------------------------------------------------- fright

    /// <summary>Metres within which a group is not at ease with somebody about, who moves at some speed. Whoever stands still can watch them from close by.</summary>
    private double Fright(Group g) => (_speed > 7 ? 26 : _speed > 1 ? 7 : 0.8) + 1.1 * g.Habit.Length + g.Apart * (_speed > 1 ? 0.5 : 0.2) * Math.Sqrt(g.Count);

    /// <summary>Lets the group take fright if there is reason to. True if it is not where it would have been.</summary>
    private bool Shift(Group g)
    {
        Habit h = g.Habit;
        bool moved = g.ToX != 0 || g.ToY != 0;
        if (_still || h.Haste <= 0 || _overGround > 14 || _dive > 0 && h.Way != Way.Bottom || _seconds - g.Alarm < g.Takes + 1.5) return moved;
        double lasts = Stays(g), clock = _seconds + g.H(41) * lasts * 9;
        Post p = g.Posts[(int)(g.H(51, (long)Math.Floor(clock / lasts)) * g.Posts.Length)];
        var (ex, ey) = g.Frame.ToLocal(_eye);
        double dx = p.X + g.ToX - ex, dy = p.Y + g.ToY - ey, away = Math.Sqrt(dx * dx + dy * dy);
        if (away > Fright(g) || away < 1e-3 || _ground is null) return moved;

        // Straight away from it, or as near to that as the land allows.
        bool flies = h.Way == Way.Fowl;
        double far = h.Way == Way.Bottom ? 3 + 3 * g.H(57) : flies ? 90 + 80 * g.H(57) : h.Way == Way.Small ? 30 + 30 * g.H(57) : 70 + 50 * g.H(57), straight = Math.Atan2(dx, dy);
        for (int i = 0; i < 7; i++)
        {
            double a = straight + (i + 1) / 2 * (i % 2 == 0 ? 0.45 : -0.45), tx = g.ToX + Math.Sin(a) * far, ty = g.ToY + Math.Cos(a) * far;
            var at = g.Frame.ToWorld(p.X + tx, p.Y + ty);
            double height = _ground.SiteAt(at, Fine).Height;
            if (h.Way == Way.Bottom ? height > -1 : g.Afloat ? height > -0.3 : height < 0.4) continue;
            if (h.Way != Way.Bottom && !Free(_worked, at, h, Kind.Small)) continue;
            (g.FromX, g.FromY, g.ToX, g.ToY, g.Alarm) = (g.ToX, g.ToY, tx, ty, _seconds);
            g.Takes = far / h.Haste * 1.25 + 0.9;
            return true;
        }
        return moved;
    }

    /// <summary>Where the fright has taken one of them, and what it looks like while it is running or on the wing.</summary>
    private void Flee(Group g, int i, ref double x, ref double y, ref double heading, ref double lift, ref Motion from, ref Motion to, ref double cycles)
    {
        Habit h = g.Habit;
        double dx = g.ToX - g.FromX, dy = g.ToY - g.FromY, far = Math.Sqrt(dx * dx + dy * dy), haste = h.Haste * (0.88 + 0.2 * g.H(58, i));
        double since = _seconds - g.Alarm - 0.7 * g.H(59, i), u = far < 0.01 ? 1 : Math.Clamp(since * haste / far, 0, 1);
        if (since < 0) u = 0;
        // Off with a jerk to one side and round: nobody runs quite straight.
        double bend = (g.H(60, i) - 0.5) * 0.24 * far * Math.Sin(Math.PI * u), slope = (g.H(60, i) - 0.5) * 0.24 * Math.PI * Math.Cos(Math.PI * u);
        double ax = far < 0.01 ? 0 : dx / far, ay = far < 0.01 ? 1 : dy / far;
        x += g.FromX + dx * u + ay * bend;
        y += g.FromY + dy * u - ax * bend;
        if (u <= 0 || u >= 1)
        {
            if (u >= 1 && since - far / haste is < 0.6 and var after && after >= 0)
            {
                double last = Math.Atan2(ax - ay * slope, ay + ax * slope);
                heading = last + Math.IEEERemainder(heading - last, Math.Tau) * Geo.Smooth(0, 0.6, after);
            }
            return;
        }
        double way = Math.Atan2(ax + ay * slope, ay - ax * slope);
        heading += Math.IEEERemainder(way - heading, Math.Tau) * Geo.Smooth(0, 0.35, since);
        bool flies = h.Way == Way.Fowl && Fauna.Can(h.Kind, Motion.Fly);
        from = to = Fit(h.Kind, flies ? Motion.Fly : h.Way == Way.Bottom ? Motion.Swim : Motion.Run);
        cycles = since / Beat(h, from, haste) + g.H(61, i);
        if (flies) lift = Math.Max(0.06, (5 + 7 * g.H(62, i)) * Math.Pow(Math.Sin(Math.PI * u), 0.8));
        else if (h.Way == Way.Bottom) lift = 0.5 * Math.Sin(Math.PI * u);
    }
}
