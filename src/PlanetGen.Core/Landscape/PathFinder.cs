using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>Finds a way across the ground between two points, on a grid laid along the line joining them.</summary>
internal static class PathFinder
{
    /// <summary>What the search knows about a grid point. Looked up once, and only if the search gets there.</summary>
    public readonly record struct Spot(Vec3 At, double Height, double Penalty);

    // Eight neighbours only allow turns of 45 degrees, which shows in a road. Knight's moves halve that.
    private static readonly (int X, int Y)[] Moves =
    {
        (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1),
        (2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2)
    };

    /// <param name="from">Where the path starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="spacing">Grid spacing, metres.</param>
    /// <param name="corridor">How far to either side of the straight line it may stray, metres.</param>
    /// <param name="look">Height and extra cost (0 = none, infinity = never) at a point.</param>
    /// <param name="step">Cost of moving between two spots a distance apart; at least the distance.</param>
    /// <returns>The path with both ends included, or null if there is none.</returns>
    public static List<Vec3>? Find(Vec3 from, Vec3 to, double spacing, double corridor,
                                   Func<Vec3, Spot> look, Func<Spot, Spot, double, double> step)
    {
        var frame = new LocalFrame(from, to - from);
        double length = frame.ToLocal(to).X;
        if (length < 1) return new List<Vec3> { from, to };
        int along = Math.Max(1, (int)Math.Round(length / spacing));
        double cell = length / along;               // so that the far end is exactly on the grid
        int side = Math.Max(2, (int)Math.Ceiling(corridor / cell));
        int margin = Math.Max(1, side / 3);
        int nx = along + 2 * margin + 1, ny = 2 * side + 1;

        var spots = new Spot?[nx * ny];
        var best = new double[nx * ny];
        var parent = new int[nx * ny];
        var closed = new bool[nx * ny];
        Array.Fill(best, double.PositiveInfinity);
        int start = side * nx + margin, goal = side * nx + margin + along;

        Spot At(int i) => spots[i] ??= i == start ? look(from) : i == goal ? look(to)
                        : look(frame.ToWorld((i % nx - margin) * cell, (i / nx - side) * cell));
        double Left(int i) => cell * Math.Sqrt(Sq(i % nx - margin - along) + Sq(i / nx - side));

        var queue = new PriorityQueue<int, double>();
        best[start] = 0;
        parent[start] = -1;
        queue.Enqueue(start, Left(start));
        while (queue.TryDequeue(out int i, out _))
        {
            if (closed[i]) continue;
            closed[i] = true;
            if (i == goal) break;
            int x = i % nx, y = i / nx;
            foreach (var (dx, dy) in Moves)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= nx || yy >= ny) continue;
                int j = yy * nx + xx;
                if (closed[j]) continue;
                double meters = cell * Math.Sqrt(dx * dx + dy * dy);
                double cost = best[i] + step(At(i), At(j), meters) + meters * At(j).Penalty;
                if (!(cost < best[j])) continue;
                best[j] = cost;
                parent[j] = i;
                queue.Enqueue(j, cost + Left(j));
            }
        }
        if (double.IsInfinity(best[goal])) return null;

        var path = new List<Vec3>();
        for (int i = goal; i >= 0; i = parent[i]) path.Add(At(i).At);
        path.Reverse();
        return path;
    }

    private static double Sq(double v) => v * v;
}
