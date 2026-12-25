using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>
/// Everywhere one can walk or drive about a place, joined up: its streets, the roads through it and the
/// tracks into it. Where two ways touch, one can go from the one to the other.
/// </summary>
public sealed class WayGraph
{
    /// <summary>Two ways this far apart, from edge to edge, are taken to meet, metres. Lanes end at the kerb of a street.</summary>
    public const double Touch = 6;

    private const double Stride = 9, Bucket = 24;

    private readonly LocalFrame _frame;
    private readonly List<double> _x = new(), _y = new(), _half = new();
    private readonly List<int> _way = new();
    private readonly List<List<(int To, double Meters)>> _links = new();
    private readonly Dictionary<(int, int), List<int>> _at = new();
    private readonly int[] _part;

    public int Count => _x.Count;

    /// <param name="center">Middle of the drawing board; ways more than some tens of kilometres off come out crooked.</param>
    /// <param name="ways">Lines, and half the width of each.</param>
    public WayGraph(Vec3 center, IEnumerable<(IReadOnlyList<Vec3> Points, double Half)> ways)
    {
        _frame = new LocalFrame(center);
        double widest = 0;
        int number = 0;
        foreach (var (points, half) in ways)
        {
            int last = -1;
            widest = Math.Max(widest, half);
            for (int i = 0; i < points.Count; i++)
            {
                var (x, y) = _frame.ToLocal(points[i]);
                int steps = last < 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Far(last, x, y) / Stride));
                double fromX = last < 0 ? x : _x[last], fromY = last < 0 ? y : _y[last];
                for (int k = 1; k <= steps; k++)
                {
                    double u = k / (double)steps;
                    int node = Add(fromX + (x - fromX) * u, fromY + (y - fromY) * u, half, number);
                    if (last >= 0) Join(last, node);
                    last = node;
                }
            }
            number++;
        }

        int reach = (int)Math.Ceiling((2 * widest + Touch + Stride) / Bucket);
        for (int a = 0; a < Count; a++)
        {
            // The nearest of each other way, not all of them: walking slantwise from one to the other is no shorter.
            var nearest = new Dictionary<int, (int Node, double Gap)>();
            var (cx, cy) = CellOf(_x[a], _y[a]);
            for (int i = -reach; i <= reach; i++)
                for (int j = -reach; j <= reach; j++)
                    if (_at.TryGetValue((cx + i, cy + j), out var here))
                        foreach (int b in here)
                        {
                            if (_way[b] == _way[a]) continue;
                            double d = Far(b, _x[a], _y[a]), side = d * d > Stride * Stride / 4 ? Math.Sqrt(d * d - Stride * Stride / 4) : 0;
                            if (side > _half[a] + _half[b] + Touch) continue;
                            if (!nearest.TryGetValue(_way[b], out var known) || d < known.Gap) nearest[_way[b]] = (b, d);
                        }
            foreach (var (node, _) in nearest.Values) Join(a, node);
        }

        // Which piece each belongs to.
        _part = new int[Count];
        Array.Fill(_part, -1);
        var stack = new Stack<int>();
        for (int i = 0; i < Count; i++)
        {
            if (_part[i] >= 0) continue;
            _part[i] = Parts;
            stack.Push(i);
            while (stack.TryPop(out int at))
                foreach (var (to, _) in _links[at])
                    if (_part[to] < 0) { _part[to] = Parts; stack.Push(to); }
            Parts++;
        }
    }

    /// <summary>Into how many pieces it falls that one cannot walk between.</summary>
    public int Parts { get; }

    public int PartOf(int node) => _part[node];

    public Vec3 At(int node) => _frame.ToWorld(_x[node], _y[node]);

    /// <summary>The same in metres east and north of the middle.</summary>
    public (double X, double Y) Local(int node) => (_x[node], _y[node]);

    public double HalfWidth(int node) => _half[node];

    /// <summary>The direction the way runs in there, radians clockwise from north; either of the two.</summary>
    public double Heading(int node)
    {
        double ax = _x[node], ay = _y[node], bx = ax, by = ay;
        bool first = true;
        foreach (var (to, _) in _links[node])
        {
            if (_way[to] != _way[node]) continue;
            if (first) (ax, ay, first) = (_x[to], _y[to], false);
            else (bx, by) = (_x[to], _y[to]);
        }
        return Math.Atan2(bx - ax, by - ay);
    }

    /// <summary>The nearest point of any way, and how far it is from the edge of that way; -1 if there is none in reach.</summary>
    public (int Node, double Gap) Nearest(Vec3 p, double within)
    {
        var (x, y) = _frame.ToLocal(p);
        return Nearest(x, y, within);
    }

    public (int Node, double Gap) Nearest(double x, double y, double within)
    {
        var (cx, cy) = CellOf(x, y);
        int best = -1, reach = (int)Math.Ceiling(within / Bucket);
        double least = double.MaxValue;
        for (int ring = 0; ring <= reach && least > (ring - 1) * Bucket; ring++)
            for (int i = -ring; i <= ring; i++)
                for (int j = -ring; j <= ring; j++)
                    if (Math.Max(Math.Abs(i), Math.Abs(j)) == ring && _at.TryGetValue((cx + i, cy + j), out var here))
                        foreach (int b in here)
                            if (Far(b, x, y) is var d && d < least) { least = d; best = b; }
        return best >= 0 && least <= within ? (best, Math.Max(0, least - _half[best])) : (-1, double.PositiveInfinity);
    }

    private const int Landmarks = 8;
    private float[][]? _from;

    /// <summary>
    /// About how long the way between two points of it is, without looking for it: from how far each is
    /// from a few chosen corners. Never longer than it really is. Infinite where there is none.
    /// </summary>
    public double Estimate(int a, int b)
    {
        if (a < 0 || b < 0 || _part[a] != _part[b]) return double.PositiveInfinity;
        double least = Math.Sqrt((_x[a] - _x[b]) * (_x[a] - _x[b]) + (_y[a] - _y[b]) * (_y[a] - _y[b]));
        foreach (float[] far in _from ??= Survey())
            if (far[a] < float.MaxValue && far[b] < float.MaxValue) least = Math.Max(least, Math.Abs(far[a] - far[b]));
        return least;
    }

    /// <summary>How far everything is from corners that lie as far from one another as can be.</summary>
    private float[][] Survey()
    {
        var all = new List<float[]>();
        int corner = 0;
        for (int k = 0; k < Landmarks && Count > 0; k++)
        {
            var far = new float[Count];
            Array.Fill(far, float.MaxValue);
            var queue = new PriorityQueue<int, float>();
            far[corner] = 0;
            queue.Enqueue(corner, 0);
            while (queue.TryDequeue(out int at, out float cost))
            {
                if (cost > far[at]) continue;
                foreach (var (next, meters) in _links[at])
                    if (cost + (float)meters is var there && there < far[next]) { far[next] = there; queue.Enqueue(next, there); }
            }
            all.Add(far);
            // The next is the one that is farthest from all so far, on the largest piece.
            double most = -1;
            for (int i = 0; i < Count; i++)
                if (far[i] < float.MaxValue && all.Min(f => f[i]) is var d && d < float.MaxValue && d > most) (most, corner) = (d, i);
        }
        return all.ToArray();
    }

    /// <summary>The shortest way between two points of it, both included; null if there is none.</summary>
    public List<int>? Path(int from, int to)
    {
        if (from < 0 || to < 0 || _part[from] != _part[to]) return null;
        if (from == to) return new List<int> { from };
        Scratch s = (_scratch ??= new Scratch()).For(Count);
        var queue = s.Queue;
        queue.Clear();
        s.Reach(from, 0, -1);
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out int at, out _))
        {
            if (at == to) break;
            if (s.Done[at] == s.Round) continue;
            s.Done[at] = s.Round;
            foreach (var (next, meters) in _links[at])
            {
                double cost = s.Best[at] + meters;
                if (s.Seen[next] == s.Round && s.Best[next] <= cost) continue;
                s.Reach(next, cost, at);
                queue.Enqueue(next, cost + Far(next, _x[to], _y[to]));
            }
        }
        var path = new List<int>();
        for (int at = to; at >= 0; at = s.Before[at]) path.Add(at);
        path.Reverse();
        return path;
    }

    /// <summary>What a search writes on. Kept by each thread, since clearing it would take longer than most searches.</summary>
    private sealed class Scratch
    {
        public double[] Best = [];
        public int[] Before = [], Seen = [], Done = [];
        public int Round;
        public readonly PriorityQueue<int, double> Queue = new();

        public Scratch For(int count)
        {
            if (Best.Length < count)
            {
                (Best, Before, Seen, Done) = (new double[count], new int[count], new int[count], new int[count]);
                Round = 0;
            }
            Round++;
            return this;
        }

        public void Reach(int node, double cost, int before) => (Best[node], Before[node], Seen[node]) = (cost, before, Round);
    }

    [ThreadStatic] private static Scratch? _scratch;

    private int Add(double x, double y, double half, int way)
    {
        _x.Add(x);
        _y.Add(y);
        _half.Add(half);
        _way.Add(way);
        _links.Add(new());
        var cell = CellOf(x, y);
        if (!_at.TryGetValue(cell, out var here)) _at[cell] = here = new();
        here.Add(Count - 1);
        return Count - 1;
    }

    private void Join(int a, int b)
    {
        double d = Far(a, _x[b], _y[b]);
        if (!_links[a].Exists(l => l.To == b)) _links[a].Add((b, d));
        if (!_links[b].Exists(l => l.To == a)) _links[b].Add((a, d));
    }

    private static (int, int) CellOf(double x, double y) => ((int)Math.Floor(x / Bucket), (int)Math.Floor(y / Bucket));

    private double Far(int node, double x, double y) => Math.Sqrt((_x[node] - x) * (_x[node] - x) + (_y[node] - y) * (_y[node] - y));
}
