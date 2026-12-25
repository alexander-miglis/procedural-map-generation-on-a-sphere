using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Nature;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>Where to stand, or swim, to have something in front of one's eyes.</summary>
/// <param name="Heading">Degrees clockwise from north, and <paramref name="Pitch"/> degrees up.</param>
/// <param name="Eye">Metres over the ground or the sea, and <paramref name="Dive"/> under it.</param>
public readonly record struct Viewpoint(Vec3 At, double Heading, double Pitch, double Eye, double Dive);

/// <summary>Finding an animal of a kind, however far off it lives.</summary>
public sealed partial class WildlifeScene
{
    /// <summary>
    /// The nearest place where a kind of animal is at home, and where to look at it from. To be called on a
    /// thread of its own: it looks further out in rings, a few hundred places in each.
    /// </summary>
    /// <param name="nearest">Nothing nearer than this, metres; for the next one.</param>
    /// <param name="seconds">Of the clock on the wall, as they are where that has them.</param>
    public static Viewpoint? Seek(SurfaceQuery ground, WorkedLand? worked, Vec3 from, Habit wanted, double nearest, Func<double> seconds, CancellationToken stop)
    {
        Layer layer = LayerOf(wanted.Way);
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 3), CancellationToken = stop };
        const int places = 320;
        // How well a place can suit them at all: no use in standing where they are found now and then.
        var tries = new double[2400];
        var spots = new Vec3[tries.Length];
        Parallel.For(0, tries.Length, options, i =>
        {
            double z = 2 * Geo.Hash(i, 193) - 1, a = Math.Tau * Geo.Hash(i, 194), r = Math.Sqrt(1 - z * z);
            var p = new Vec3(r * Math.Cos(a), r * Math.Sin(a), z);
            if (i % 2 == 0) p = ToCoast(ground, p, i % 4 == 0 ? 20 : -40) ?? p;
            tries[i] = Liked(spots[i] = p);
        });
        double best = tries.Max(), enough = 0;
        double Liked(Vec3 p)
        {
            GrowingSite s = ground.SiteAt(p, 8);
            return Math.Max(wanted.Likes(Habitat.Of(s, 0, p.Z < 0)), Climbs(wanted.Kind) ? wanted.Likes(Habitat.Of(s, 0.6, p.Z < 0)) : 0);
        }
        foreach (double share in (ReadOnlySpan<double>)[0.55, 0.1])
        for (double ring = Math.Max(nearest, 300); ring < Math.PI * Geo.Radius; ring *= 1.5)
        {
            enough = Math.Max(0.02, share * best);
            // First where they would like it best, by climate alone.
            var good = new ConcurrentBag<(double Liked, Vec3 At)>();
            for (int i = 0; i < tries.Length; i++)
                if (tries[i] >= enough && Geo.Meters(from, spots[i]) is var d && d >= ring && d < ring * 1.5) good.Add((tries[i], spots[i]));
            Parallel.For(0, places, options, i =>
            {
                Vec3 at = Geo.Offset(from, i * 2.39996 + ring, ring * (1 + 0.5 * Geo.Hash(i, 191, (long)ring)));
                Try(at);
                GrowingSite s = ground.SiteAt(at, 7);
                // The edge of the sea is a thin line that no throw of a dart will hit.
                if (Math.Abs(s.Coast) > 60_000) return;
                foreach (double inland in (ReadOnlySpan<double>)[20, -40, -400])
                    if (ToCoast(ground, at, inland) is { } shore) Try(shore);
                void Try(Vec3 p)
                {
                    double much = Liked(p);
                    if (much >= enough) good.Add((much, p));
                }
            });
            // Then who lives there indeed.
            Group? found = null;
            foreach (var (_, at) in good.OrderByDescending(g => g.Liked).Take(36))
            {
                stop.ThrowIfCancellationRequested();
                var here = new ConcurrentBag<Group>();
                int first = layer.Slab > 0 ? (int)(wanted.From / layer.Slab) : 0, last = layer.Slab > 0 ? Math.Min(first + 5, (int)(wanted.To / layer.Slab)) : 0;
                Parallel.ForEach(Geo.Strewn(at, layer.Cell * 3.2, layer.Cell, 7100 + (int)layer.Kind), options, spot =>
                {
                    for (int slab = first; slab <= last; slab++)
                        if (Settle(layer, ground, worked, spot.At, spot.Key, slab) is { } g && g.Habit == wanted) here.Add(g);
                });
                // Rather many than few, not where one could hardly get one's head under, and not those that have just gone by.
                found = here.MaxBy(g => g.Count * (g.Floor is < 0 and > -4 && layer.Slab + (wanted.Way is Way.Reef or Way.Bottom ? 1 : 0) > 0 ? 0.05 : 1)
                                      * (wanted is { Way: Way.Flight, From: >= 80 } && Crossing(g, seconds()).Past > 0.5 * g.Roams ? 0.01 : 1));
                if (found is { Floor: < 0 and > -3 } && wanted.Way is Way.Reef or Way.Shoal or Way.Bottom or Way.Drifter && share > 0.3) found = null;
                if (found != null) break;
            }
            if (found != null) return Before(ground, found, seconds());
        }
        return null;
    }

    private static readonly Layer[] Kinds = new WildlifeScene()._layers;
    private static Layer LayerOf(Way way) => Kinds.First(l => l.Ways.Contains(way));

    /// <summary>So many metres inland from the nearest waterline, or further out to sea than that, or nowhere.</summary>
    private static Vec3? ToCoast(SurfaceQuery ground, Vec3 at, double inland)
    {
        GrowingSite s = ground.SiteAt(at, 8);
        for (int i = 0; i < 12; i++)
        {
            double off = inland - s.Coast;
            if (Math.Abs(off) < 6 + 0.1 * Math.Abs(inland)) return at;
            double step = Math.Clamp(Math.Abs(off) * 0.1, 12, 600);
            double e = ground.SiteAt(Geo.Offset(at, Math.PI / 2, step), 8).Coast - s.Coast, n = ground.SiteAt(Geo.Offset(at, 0, step), 8).Coast - s.Coast, l = Math.Sqrt(e * e + n * n);
            if (l < 1e-6) return null;
            at = Geo.Offset(at, Math.Atan2(e, n), Math.Clamp(off, -25_000, 25_000) * 0.9);
            s = ground.SiteAt(at, 8);
        }
        return null;
    }

    /// <summary>Somewhere close to a group, with it in the middle of the picture.</summary>
    private static Viewpoint Before(SurfaceQuery ground, Group g, double seconds)
    {
        Habit h = g.Habit;
        double spread = g.Apart * Math.Sqrt(g.Count) * 0.5, x, y, level;
        bool water = h.Way is Way.Shoal or Way.Roamer or Way.Drifter or Way.Whale, low = h.Way is Way.Reef or Way.Bottom;
        double away = Math.Max(water || low ? 1.1 : 1.8, 1.5 * h.Length + (h.Length < 0.8 ? 0.6 : 1) * spread + (water || low ? 0.5 : h.Length < 0.8 ? 0.8 : 2.2)), ahead = double.NaN;
        // Down where there is only the lamp to see by, that has to reach them.
        if (water && h.Way != Way.Whale && g.Deep > 150) away = Math.Min(away, 2.2 + 0.55 * h.Length);
        if (h.Way == Way.Whale)
        {
            Breath b = Breathing(g, 0, seconds + 1);
            (x, y, level, away) = (b.X, b.Y, Math.Min(b.Level, -1.5), 0.9 * h.Length + 3);
        }
        else if (h.Way is Way.Shoal or Way.Roamer || h.Way == Way.Flight && h.From < 80)
        {
            // A little ahead of them, on the outside of the bend.
            double gone = seconds * h.Pace + g.H(86) * 5000;
            (x, y, _) = Along(g, gone + away * 0.4, 0);
            level = h.Way == Way.Flight ? Highest(g) + g.Deep : -g.Deep;
            if (h.Way == Way.Flight) away = 6 + 9 * h.Length;
        }
        else if (h.Way == Way.Flight)
        {
            // Beside the way they come, a little before they do.
            var (s, heading) = Crossing(g, seconds + 1);
            (x, y, level, away, ahead) = (Math.Sin(heading) * s, Math.Cos(heading) * s, Highest(g) + g.Deep, 24 + 9 * h.Length, heading + 0.6);
        }
        else if (h.Way == Way.Soarer)
        {
            (x, y, level, _, _, _) = Circling(g, 0, seconds + 1, Highest(g));
            away = 3 + 8 * h.Length;
        }
        else if (h.Way is Way.Drifter or Way.Reef or Way.Flutter) (x, y, level) = (0, 0, h.Way == Way.Drifter ? -g.Deep : g.Floor);
        else
        {
            // Where the middle of them is just now.
            (x, y) = (0, 0);
            for (int i = 0; i < g.Count; i++)
            {
                Life l = LifeOf(g, i, seconds, 0);
                (x, y) = (x + l.X / g.Count, y + l.Y / g.Count);
            }
            level = g.Afloat ? 0 : ground.SiteAt(g.Frame.ToWorld(x, y), Fine).Height;
        }
        if (!water && h.Way is not (Way.Soarer or Way.Flight)) return Clear(ground, g, seconds, x, y, away);
        Viewpoint best = default;
        double least = double.MaxValue;
        for (int i = 0; i < 12; i++)
        {
            double a = (double.IsNaN(ahead) ? 0 : ahead) + i * Math.Tau / 12;
            Vec3 at = g.Frame.ToWorld(x + Math.Sin(a) * away, y + Math.Cos(a) * away);
            double height = ground.SiteAt(at, Fine).Height, heading = (a * 180 / Math.PI + 180) % 360, bad;
            Viewpoint v;
            if (water)
            {
                double dive = Math.Max(0.8, -level);
                bad = Math.Max(0, height + dive + 1.1) * 10;
                v = new Viewpoint(at, heading, 0, 2, dive);
            }
            else
            {
                // In the air there is nothing in the way, so rather from where they are going.
                bad = Math.Abs(height - level) * 0.02 + (double.IsNaN(ahead) ? 0 : 10 * Math.Min(i, 12 - i));
                // From a little lower, with the sky behind them.
                v = new Viewpoint(at, heading, 17, Math.Max(2, level - 0.3 * away - Math.Max(height, 0)), 0);
            }
            if (bad < least) (least, best) = (bad, v);
        }
        return best;
    }

    private static readonly Lazy<(float Size, float Radius, float Height)[]> Grown = new(() => [.. NatureModels.All().Select(m => (m.Size, m.Radius, m.Height))]);

    /// <summary>Trees, bushes and boulders that could stand in the way: where, how high their foot is, how high they are and how far they spread.</summary>
    private static List<(double X, double Y, double Foot, double High, double Wide)> Standing(SurfaceQuery ground, LocalFrame frame, Vec3 at, double reach)
    {
        var found = new List<(double, double, double, double, double)>();
        var wild = new Wilderness(ground, new WorkedLand(new LocalFrame(at), 1000, [], [], [], [], [], [], []));
        for (int layer = 0; layer < 2; layer++)
            foreach (var (id, _) in Wilderness.TilesNear(layer, at, reach))
            {
                Tile t = wild.Sow(layer, id);
                var tile = new LocalFrame(t.Origin);
                for (int i = 0; i < t.Items.Length; i++)
                {
                    Sown s = t.Items[i];
                    var (size, radius, height) = Grown.Value[(int)(s.Shape & 255)];
                    double scale = (s.Shape >> 16) / 512.0 / size;
                    if (height * scale < 0.7) continue;
                    var (x, y) = frame.ToLocal(tile.ToWorld(((s.At & 0xFFFF) / 65535.0 * 2 - 1) * t.Half, ((s.At >> 16) / 65535.0 * 2 - 1) * t.Half));
                    found.Add((x, y, t.Heights[i], height * scale, radius * scale));
                }
            }
        return found;
    }

    /// <summary>On foot or close over the sea floor, from where most of them can be seen past the trees and the hills, or the corals.</summary>
    private static Viewpoint Clear(SurfaceQuery ground, Group g, double seconds, double x, double y, double away)
    {
        Habit h = g.Habit;
        bool sea = h.Way is Way.Reef or Way.Bottom, still = h.Way is Way.Flutter or Way.Reef;
        double Ground(double u, double v) => Math.Max(g.Afloat ? 0 : -1e9, ground.SiteAt(g.Frame.ToWorld(u, v), Fine).Height);
        double over = h.Way switch { Way.Flutter => 0.9, Way.Reef => Math.Clamp(0.5 * (h.From + h.To), 0.2, Math.Max(0.3, -g.Floor - 0.9)), _ => 0.35 * h.Length };
        var them = new List<(double X, double Y, double Level)>();
        for (int i = 0; i < Math.Min(g.Count, 6); i++)
        {
            Life l = still ? new Life { X = x, Y = y } : LifeOf(g, i, seconds + 1, 0);
            them.Add((l.X, l.Y, Ground(l.X, l.Y) + over));
            if (still) break;
        }
        var standing = sea ? SeabedScene.Standing(ground, g.Frame, g.Frame.ToWorld(x, y), away * 1.5 + 2) : Standing(ground, g.Frame, g.Frame.ToWorld(x, y), away * 1.5 + 8);
        double eye = g.Afloat ? 2.8 : sea ? 1.2 : 2, middle = them.Average(t => t.Level), least = double.MaxValue;
        Viewpoint best = default;
        foreach (double far in (ReadOnlySpan<double>)[1, 0.72, 1.4])
            for (int i = 0; i < 16; i++)
            {
                double a = i * Math.Tau / 16, ex = x + Math.Sin(a) * away * far, ey = y + Math.Cos(a) * away * far, height = Ground(ex, ey), up = sea ? Math.Min(-0.8, Math.Max(height + eye, middle + 0.4)) : height + eye, hidden = 0;
                foreach (var (tx, ty, level) in them)
                {
                    double dx = tx - ex, dy = ty - ey, long_ = Math.Max(0.5, Math.Sqrt(dx * dx + dy * dy));
                    double Ray(double along) => up + (level - up) * along;
                    bool lost = false;
                    for (int k = 1; k < 6 && !lost && !g.Afloat; k++) lost = Ground(ex + dx * k / 6, ey + dy * k / 6) > Ray(k / 6.0) + 0.1;
                    foreach (var s in standing)
                    {
                        if (lost) break;
                        double along = ((s.X - ex) * dx + (s.Y - ey) * dy) / (long_ * long_);
                        if (along < -0.1 || along > 1) continue;
                        double off = Math.Abs((s.X - ex) * dy - (s.Y - ey) * dx) / long_, at = (Ray(Math.Clamp(along, 0, 1)) - s.Foot) / s.High;
                        // Under the crown of a tree there is only the trunk.
                        lost = at < 1 && off < (s.High > 5 && at < 0.22 ? 0.2 + 0.03 * s.High : 0.75 * s.Wide);
                    }
                    if (lost) hidden++;
                }
                double bad = 10 * hidden / them.Count + 0.15 * Math.Abs(height - middle) + 0.8 * Math.Abs(far - 1) + (sea ? up < height + 1.1 ? 6 : 0 : height < 0.2 && !g.Afloat ? 6 : 0);
                // Not with one's head in a bush.
                foreach (var s in standing)
                    if (up - s.Foot < s.High && (s.X - ex) * (s.X - ex) + (s.Y - ey) * (s.Y - ey) is var near && near < (s.High > 5 ? 1.4 : Math.Pow(s.Wide + (sea ? 0.3 : 0.5), 2))) { bad += 8; break; }
                if (bad >= least) continue;
                least = bad;
                best = new Viewpoint(g.Frame.ToWorld(ex, ey), (a * 180 / Math.PI + 180) % 360, Math.Clamp(Math.Atan2(middle - up, away * far) * 180 / Math.PI, -60, 40), sea ? 2 : eye, sea ? -up : 0);
            }
        return best;
    }
}
