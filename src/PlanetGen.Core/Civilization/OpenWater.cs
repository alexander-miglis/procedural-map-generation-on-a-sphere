using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Civilization;

/// <summary>
/// Whether a shore looks out on the sea or on a pond. The planet's mesh cannot say: a bay that joins the
/// ocean there may be shut off by hills on the ground as it is drawn.
/// </summary>
internal static class OpenWater
{
    /// <summary>Water a laden ship wants under it, metres.</summary>
    public const double Safe = 5;

    private static readonly (int, int)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    private static double Depth(IGround ground, Vec3 p, double detail) => -ground.At(p, detail).HeightMeters;

    /// <summary>The nearest place off a shore where a ship can lie at anchor, with room to swing.</summary>
    public static Vec3? Roads(IGround ground, Vec3 shore, Vec3 seaward)
    {
        Vec3.TangentFrame(shore, out Vec3 east, out Vec3 north);
        double heading = Math.Atan2(seaward.Dot(east), seaward.Dot(north));
        for (double r = 500; r <= 5000; r += 250)
            for (int i = 0; i < 9; i++)
            {
                Vec3 p = Geo.Offset(shore, heading + (i + 1) / 2 * (i % 2 == 0 ? 0.22 : -0.22), r);
                if (Depth(ground, p, 100) <= Safe) continue;
                bool room = true;
                for (int k = 0; k < 6 && room; k++) room = Depth(ground, Geo.Offset(p, k * Math.PI / 3, 170), 100) > Safe * 0.7;
                if (room) return p;
            }
        return null;
    }

    /// <summary>
    /// The nearest open water that can be sailed to from a port's roads, feeling the way out through
    /// whatever sound or fjord it lies in. Null if it leads only to a lake.
    /// </summary>
    public static Vec3? Offing(IGround ground, Vec3 roads, Vec3 seaward)
    {
        const double cell = 450;
        Vec3? found = null;
        Flood(new LocalFrame(roads, seaward), cell, 75, 9000, p => Depth(ground, p, 350) > Safe, (x, y, p) =>
        {
            if (x * x + y * y <= 60 || Depth(ground, p, 700) <= 40) return false;
            for (int k = 0; k < 8; k++)
                if (Depth(ground, Geo.Offset(p, k * Math.PI / 4, 3200), 1200) <= 22) return false;
            found = p;
            return true;
        });
        if (found is not { } outside) return null;
        // Six thousand square kilometres is a sea.
        const int sea = 1000;
        int size = Flood(new LocalFrame(outside), 2450, 400, sea, p => Depth(ground, p, 1200) > 10, (_, _, _) => false);
        return size >= sea ? outside : null;
    }

    /// <summary>Spreads over a grid through whatever is wet, nearest first, until told to stop or full.</summary>
    /// <returns>How many cells it got to.</returns>
    private static int Flood(LocalFrame frame, double cell, int reach, int most, Func<Vec3, bool> wet, Func<int, int, Vec3, bool> stop)
    {
        var seen = new HashSet<(int, int)> { (0, 0) };
        var edge = new Queue<(int X, int Y)>();
        edge.Enqueue((0, 0));
        int count = 0;
        while (count < most && edge.TryDequeue(out var at))
        {
            count++;
            if (stop(at.X, at.Y, frame.ToWorld(at.X * cell, at.Y * cell))) break;
            foreach (var (dx, dy) in Steps)
            {
                var next = (X: at.X + dx, Y: at.Y + dy);
                if (Math.Abs(next.X) > reach || Math.Abs(next.Y) > reach || !seen.Add(next)) continue;
                if (wet(frame.ToWorld(next.X * cell, next.Y * cell))) edge.Enqueue(next);
            }
        }
        return count;
    }
}
