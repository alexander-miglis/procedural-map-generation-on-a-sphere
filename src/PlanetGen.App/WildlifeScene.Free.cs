using PlanetGen.Core.Landscape;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>What moves through the air or the open water, with nothing underfoot.</summary>
public sealed partial class WildlifeScene
{
    /// <summary>Wings beat for a while and are then held still for a while.</summary>
    private static (Motion From, Motion To, double Cycles) Wings(Habit h, double seconds, double beating, double still)
    {
        if (!Fauna.Can(h.Kind, Motion.Glide)) return (Motion.Fly, Motion.Fly, seconds / Beat(h, Motion.Fly, h.Pace));
        if (!Fauna.Can(h.Kind, Motion.Fly)) return (Motion.Glide, Motion.Glide, seconds / Beat(h, Motion.Glide, h.Pace));
        const double join = 0.25;
        double beat = Beat(h, Motion.Fly, h.Pace), rounds = Math.Max(1, Math.Round(beating / beat)), active = rounds * beat, all = active + still + 2 * join, t = seconds - Math.Floor(seconds / all) * all;
        if (t < join) return (Motion.Glide, Motion.Fly, t / join);
        if (t < join + active) return (Motion.Fly, Motion.Fly, (t - join) / beat);
        if (t < 2 * join + active) return (Motion.Fly, Motion.Glide, (t - join - active) / join);
        return (Motion.Glide, Motion.Glide, (t - 2 * join - active) / still);
    }

    private static double Highest(Group g)
    {
        double most = 0;
        foreach (Post p in g.Posts) most = Math.Max(most, p.Height);
        return most;
    }

    /// <summary>Round and round, each on a circle of its own.</summary>
    private void Soar(KitRenderer kit, Group g)
    {
        Habit h = g.Habit;
        double ground = Highest(g);
        bool swoops = h.From < 12 && h.Length < 0.3;
        for (int i = 0; i < g.Count; i++)
        {
            var (x, y, level, heading, pitch, roll) = Circling(g, i, _seconds, ground);
            var (from, to, cycles) = Wings(h, _seconds + g.H(73, i) * 1000, swoops ? 1.4 : 1.6, swoops ? 1.1 : 5 + 9 * g.H(77, i));
            Put(kit, g, i, from, to, cycles, x, y, level, heading, pitch, roll, -1, 0);
        }
    }

    private static (double X, double Y, double Level, double Heading, double Pitch, double Roll) Circling(Group g, int i, double seconds, double ground)
    {
        Habit h = g.Habit;
        bool swoops = h.From < 12 && h.Length < 0.3;
        double r = g.Roams * (0.6 + 0.8 * g.H(70, i)), speed = h.Pace * (0.9 + 0.2 * g.H(71, i)), way = g.H(72) < 0.5 ? 1 : -1, t = seconds + g.H(73, i) * 1000;
        double a = way * t * speed / r, cx = (g.H(74, i) - 0.5) * r * 0.9 + 12 * Math.Sin(t * 0.021), cy = (g.H(75, i) - 0.5) * r * 0.9 + 12 * Math.Cos(t * 0.017);
        double wave = swoops ? 0.35 : 0.16, x = cx + r * (Math.Sin(a) + wave * Math.Sin(2 * a + 1)), y = cy + r * (Math.Cos(a) + wave * Math.Cos(3 * a));
        double vx = way * (Math.Cos(a) + 2 * wave * Math.Cos(2 * a + 1)), vy = way * (-Math.Sin(a) - 3 * wave * Math.Sin(3 * a));
        double bob = t * (swoops ? 0.9 : 0.13), up = swoops ? 0.42 * g.Deep : Math.Min(0.18 * g.Deep, 7);
        double level = ground + g.Deep * (0.8 + 0.4 * g.H(76, i)) + up * Math.Sin(bob), pitch = Math.Atan(up * (swoops ? 0.9 : 0.13) * Math.Cos(bob) / speed);
        // Leaning into the turn by as much as it takes to stay in it.
        double roll = way * Math.Min(0.9, Math.Atan(speed * speed / (r * 9.81)) * 0.8);
        return (x, y, level, Math.Atan2(vx, vy), pitch, roll);
    }

    /// <summary>Metres past the middle, and the way they go.</summary>
    private static (double Past, double Heading) Crossing(Group g, double seconds)
    {
        double half = g.Roams, all = 2 * half / g.Habit.Pace + 5 + 50 * g.H(80), t = seconds + g.H(81) * all, round = Math.Floor(t / all);
        return (-half + (t - round * all) * g.Habit.Pace, g.H(82, (long)round) * Math.Tau);
    }

    /// <summary>Across the sky in a wedge, over the horizon, and after a while the next ones.</summary>
    private void Cross(KitRenderer kit, Group g)
    {
        Habit h = g.Habit;
        var (s, heading) = Crossing(g, _seconds);
        if (s > g.Roams + 120) return;
        double fx = Math.Sin(heading), fy = Math.Cos(heading), level = Highest(g) + g.Deep;
        for (int i = 0; i < g.Count; i++)
        {
            // One arm is longer than the other, and the line is never quite straight.
            int arm = i == 0 ? 0 : i % 3 == 0 ? -1 : 1, place = i == 0 ? 0 : arm < 0 ? i / 3 : i - i / 3;
            double back = place * h.Length * 1.9 + 0.5 * Math.Sin(_seconds * 0.23 + i * 1.7), side = arm * place * h.Length * 1.5 + 0.6 * Math.Sin(_seconds * 0.31 + i * 0.6);
            double x = fx * (s - back) + fy * side, y = fy * (s - back) - fx * side;
            Put(kit, g, i, Motion.Fly, Motion.Fly, _seconds / Beat(h, Motion.Fly, h.Pace) - place * 0.13, x, y, level + 0.7 * Math.Sin(_seconds * 0.4 + i * 0.5), heading, 0, 0, -1, 0);
        }
    }

    /// <summary>Where the middle of a shoal is after so many metres, and which way it is going there.</summary>
    private static (double X, double Y, double Z) Along(Group g, double metres, double rise)
    {
        double r = g.Roams, a = metres / (r * 1.25), p = g.H(83) * Math.Tau, q = g.H(84) * Math.Tau;
        return (r * (Math.Sin(a) + 0.32 * Math.Sin(2 * a + p)), r * (0.85 * Math.Cos(a) + 0.26 * Math.Sin(3 * a + q)), rise * Math.Sin(1.7 * a + q));
    }

    /// <summary>A shoal, a flock or a few large fish: one way for all of them, and each a little behind or beside the next.</summary>
    private void Swarm(KitRenderer kit, Group g, double range)
    {
        Habit h = g.Habit;
        bool air = h.Way == Way.Flight;
        // Longer than it is wide and wider than it is high, with as much room as each of them needs.
        double wide = g.Apart * Math.Cbrt(g.Count * 0.24), breath = 1 + 0.22 * Math.Sin(_seconds * 0.27 + g.H(85) * 6), rise = air ? 9 : Math.Min(1.6, g.Deep * 0.3) * (h.Way == Way.Shoal ? 1 : 1.4);
        double level = air ? Highest(g) + g.Deep : -g.Deep, gone = _seconds * h.Pace + g.H(86) * 5000;
        var (ex, ey) = g.Frame.ToLocal(_eye);
        double ez = _eyeLevel, shy = 1.1 + 0.55 * h.Length;
        bool under = _dive > 0, large = h.Way == Way.Roamer;
        for (int i = 0; i < g.Count; i++)
        {
            double a = g.H(87, i) * Math.Tau, c = 2 * g.H(88, i) - 1, r = Math.Cbrt(g.H(89, i)), ring = Math.Sqrt(1 - c * c) * r;
            double back = 2.1 * wide * c * r, side = wide * breath * ring * Math.Sin(a), high = 0.62 * wide / breath * ring * Math.Cos(a);
            if (g.Count == 1) back = side = high = 0;
            double own = _seconds * (0.5 + 0.5 * g.H(90, i)) + i;
            side += 0.22 * g.Apart * Math.Sin(own);
            high += 0.16 * g.Apart * Math.Sin(own * 1.3 + 2);
            double s = gone - back;
            var (x, y, z) = Along(g, s, rise);
            var (nx, ny, nz) = Along(g, s + 0.4, rise);
            double vx = nx - x, vy = ny - y, flat = Math.Max(1e-6, Math.Sqrt(vx * vx + vy * vy));
            var (mx, my, _) = Along(g, s + 0.4 + g.Roams * 0.25, rise);
            double heading = Math.Atan2(vx, vy), bend = Math.IEEERemainder(Math.Atan2(mx - nx, my - ny) - heading, Math.Tau);
            x += vy / flat * side;
            y -= vx / flat * side;
            double climb = nz - z;
            z += level + high;
            if (!air) z = Math.Min(z, -0.35 - 0.35 * h.Length);
            if (under && !large)
            {
                // They make way, no more than they need to.
                double dx = x - ex, dy = y - ey, dz = z - ez, d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (d < shy && d > 1e-3)
                {
                    double push = (shy - d) * (shy - d) / shy / d;
                    (x, y, z) = (x + dx * push, y + dy * push, z + dz * push * 0.6);
                }
            }
            double pitch = Math.Clamp(Math.Atan2(climb, flat), -0.6, 0.6);
            double roll = (air ? 0.9 : large ? 0.35 : 0.12) * Math.Clamp(bend, -0.9, 0.9);
            var (from, to, cycles) = air ? Wings(h, _seconds + 40 * g.H(91, i), 2.2, 0.5) : (Motion.Swim, Motion.Swim, _seconds / Beat(h, Motion.Swim, h.Pace) * (0.94 + 0.12 * g.H(92, i)) + g.H(91, i));
            Put(kit, g, i, from, to, cycles, x, y, z, heading, under || air ? pitch : 0, roll, -1, 0, range);
        }
    }

    /// <summary>Those who breathe air: up, a few breaths, and down again.</summary>
    private void Blow(KitRenderer kit, Group g)
    {
        Habit h = g.Habit;
        bool small = h.Length < 5.5;
        for (int i = 0; i < g.Count; i++)
        {
            Breath b = Breathing(g, i, _seconds);
            // A large one shows its tail before it goes down for good.
            Put(kit, g, i, Motion.Swim, Motion.Swim, _seconds / Beat(h, Motion.Swim, h.Pace) + g.H(91, i), b.X, b.Y, b.Level, b.Heading, b.Pitch, 0, KitPlace.Afloat, 0);
            if (_dive > 0 || b.Blowing <= 0 || kit.Vapour is not { } vapour) continue;
            var at = g.Frame.ToWorld(b.X + Math.Sin(b.Heading) * h.Length * 0.3, b.Y + Math.Cos(b.Heading) * h.Length * 0.3);
            vapour.Spout(at * (Geo.Radius + Math.Max(b.Level + 0.08 * h.Length, 0.2)), (float)g.H(107, i), small ? 0.9 : h.Length * 0.38, b.Blowing);
        }
    }

    private readonly record struct Breath(double X, double Y, double Level, double Heading, double Pitch, double Blowing);

    /// <summary>Where one of them is, and how far it is into a breath.</summary>
    private static Breath Breathing(Group g, int i, double seconds)
    {
        Habit h = g.Habit;
        bool small = h.Length < 5.5, leaps = h.Kind == Species.Dolphin;
        double round = small ? 26 + 18 * g.H(100) : 95 + 70 * g.H(100), up = small ? 0.62 : 0.34, gone = seconds * h.Pace + g.H(86) * 5000;
        double row = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1), side = row * h.Length * (0.8 + 0.5 * g.H(101, i)), back = Math.Abs(row) * h.Length * 0.6 + h.Length * g.H(102, i);
        double s = gone - back;
        var (x, y, _) = Along(g, s, 0);
        var (nx, ny, _) = Along(g, s + 0.5, 0);
        double vx = nx - x, vy = ny - y, flat = Math.Max(1e-6, Math.Sqrt(vx * vx + vy * vy)), heading = Math.Atan2(vx, vy);
        x += vy / flat * side;
        y -= vx / flat * side;

        double t = seconds / round + g.H(103) + 0.03 * g.H(104, i), p = t - Math.Floor(t);
        double top = -0.055 * h.Length - 0.05;
        double Level(double q)
        {
            q -= Math.Floor(q);
            double under = Geo.Smooth(up, up + 0.12, q) * (1 - Geo.Smooth(0.9, 1, q)), at = top - under * (g.Deep * (0.75 + 0.5 * g.H(105, i)) + top);
            // While they are up they come through the surface time and again.
            double show = 1 - Geo.Smooth(0, 0.1, under), beat = q * round / (small ? 2.3 : 11);
            if (leaps && g.H(106, (long)Math.Floor(t)) < 0.6) return at + show * (0.62 * h.Length * Math.Sin(beat * Math.Tau) - 0.18 * h.Length);
            return at + show * 0.045 * h.Length * (Math.Sin(beat * Math.Tau) - 0.7);
        }
        double level = Level(p), soon = Level(p + 0.25 / round), pitch = Math.Clamp(Math.Atan2(soon - level, 0.25 * h.Pace), -0.95, 0.95);
        double rising = Math.Sin(p * round / (small ? 2.3 : 11) * Math.Tau);
        return new Breath(x, y, level, heading, pitch, p < up && !leaps ? Math.Max(0, (rising - 0.35) / 0.65) : 0);
    }

    /// <summary>Jellies: no way of their own but the pulse, and wherever the water goes.</summary>
    private void Drift(KitRenderer kit, Group g, double range)
    {
        Habit h = g.Habit;
        double wide = g.Apart * Math.Cbrt(g.Count) * 0.8;
        for (int i = 0; i < g.Count; i++)
        {
            double t = _seconds * (0.8 + 0.4 * g.H(110, i)) + 100 * g.H(111, i), beat = Beat(h, Motion.Swim, 0) * (1 + 0.6 * g.H(112, i));
            double x = (g.H(113, i) - 0.5) * 2 * wide + 0.9 * Math.Sin(t * 0.05), y = (g.H(114, i) - 0.5) * 2 * wide + 0.9 * Math.Cos(t * 0.043);
            double z = Math.Min(-0.5 - 0.4 * h.Length, -g.Deep + (g.H(115, i) - 0.5) * wide * 1.3 + 0.8 * Math.Sin(t * 0.07) + 0.05 * Math.Sin(t / beat * Math.Tau));
            Put(kit, g, i, Motion.Swim, Motion.Swim, t / beat, x, y, z, g.H(116, i) * Math.Tau + 0.1 * t, 0.25 * Math.Sin(t * 0.11), 0.2 * Math.Sin(t * 0.09), -1, 0, range);
        }
    }

    /// <summary>Fish at home over a few metres of the sea floor.</summary>
    private void Hover(KitRenderer kit, Group g, double range)
    {
        Habit h = g.Habit;
        var (ex, ey) = g.Frame.ToLocal(_eye);
        double ez = _eyeLevel - g.Floor, spread = g.Apart * Math.Sqrt(g.Count) * 0.7, room = Math.Max(0.3, -g.Floor - 0.6 - 0.4 * h.Length), shy = 0.8 + 0.7 * h.Length;
        for (int i = 0; i < g.Count; i++)
        {
            double r = g.Roams * (0.6 + 0.6 * g.H(120, i)), w = h.Pace * (0.8 + 0.4 * g.H(121, i)) / r, a = g.H(122, i) * Math.Tau, b = g.H(123, i) * Math.Tau, t = _seconds;
            double x = (g.H(124, i) - 0.5) * 2 * spread + r * (Math.Sin(w * t + a) + 0.5 * Math.Sin(2.3 * w * t + b)), y = (g.H(125, i) - 0.5) * 2 * spread + r * (Math.Cos(0.83 * w * t + b) + 0.5 * Math.Sin(1.9 * w * t + a));
            double vx = Math.Cos(w * t + a) + 1.15 * Math.Cos(2.3 * w * t + b), vy = -0.83 * Math.Sin(0.83 * w * t + b) + 0.95 * Math.Cos(1.9 * w * t + a);
            double high = Math.Min(room, h.From + (h.To - h.From) * (0.5 + 0.32 * Math.Sin(0.61 * w * t + a) + 0.5 * (g.H(126, i) - 0.5)));
            double dx = x - ex, dy = y - ey, dz = high - ez, d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (_dive > 0 && d < shy && d > 1e-3)
            {
                double push = (shy - d) * (shy - d) / shy / d;
                (x, y) = (x + dx * push, y + dy * push);
            }
            double speed = Math.Sqrt(vx * vx + vy * vy);
            Put(kit, g, i, Motion.Swim, Motion.Swim, _seconds / Beat(h, Motion.Swim, h.Pace) + g.H(91, i), x, y, g.Floor, Math.Atan2(vx, vy), 0.12 * Math.Cos(0.61 * w * t + a) / Math.Max(speed, 0.5), 0, KitPlace.Afoot, Math.Max(0.15, high), range);
        }
    }

    /// <summary>From flower to flower, and never in a straight line.</summary>
    private void Flit(KitRenderer kit, Group g)
    {
        Habit h = g.Habit;
        for (int i = 0; i < g.Count; i++)
        {
            double t = _seconds + 50 * g.H(130, i), a = g.H(131, i) * Math.Tau, x = 1.9 * Math.Sin(0.31 * t + a) + 0.7 * Math.Sin(1.13 * t) + 0.16 * Math.Sin(5.1 * t + a), y = 1.9 * Math.Cos(0.27 * t + a) + 0.7 * Math.Sin(0.97 * t + 2) + 0.16 * Math.Cos(4.3 * t);
            double vx = 0.59 * Math.Cos(0.31 * t + a) + 0.79 * Math.Cos(1.13 * t) + 0.4 * Math.Cos(5.1 * t + a), vy = -0.51 * Math.Sin(0.27 * t + a) + 0.68 * Math.Cos(0.97 * t + 2) - 0.4 * Math.Sin(4.3 * t);
            double lift = 0.85 + 0.35 * Math.Sin(0.7 * t + a) + 0.12 * Math.Sin(6.3 * t);
            Put(kit, g, i, Motion.Fly, Motion.Fly, t / 0.16, x, y, g.Floor, Math.Atan2(vx, vy), 0.35, 0, KitPlace.Afoot, lift, 45);
        }
    }
}
