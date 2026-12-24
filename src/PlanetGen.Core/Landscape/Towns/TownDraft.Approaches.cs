using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The last few steps to every door. Houses were set along the streets, but a mill stands where the wind
/// or the water is, a church in its yard and a keep behind its wall, and here and there a lane was cut
/// off from the others by whatever was built since. Each gets the path its people would have trodden:
/// the shortest that goes round what stands in the way.
/// </summary>
internal sealed partial class TownDraft
{
    private const double PathHalf = 1.0;

    /// <summary>Lines across open places, which people cross as they like. Nothing marks them.</summary>
    private readonly List<Lane> _commons = new();

    private static bool HasDoor(Structure what) => IsHome(what) || what is Structure.Barn or Structure.Smithy or Structure.Warehouse
        or Structure.Windmill or Structure.Watermill or Structure.Church or Structure.Chapel or Structure.Cathedral or Structure.MarketHall or Structure.Guildhall
        or Structure.TownHall or Structure.Palace or Structure.College or Structure.Abbey or Structure.BellTower or Structure.Pavilion or Structure.Keep or Structure.Lighthouse;

    private void LayApproaches()
    {
        // The square: all round it, and across.
        P2 heart = Shape.Middle(_square.Outline);
        List<P2> ring = Shape.Inset(_square.Outline, 2.5);
        ring.Add(ring[0]);
        _commons.Add(new Lane(World(ring), 2.5, Cover.Dirt));
        double round = Shape.Length(ring);
        for (int i = 0; i < 8; i++) _commons.Add(new Lane(World(new[] { heart, Shape.Along(ring, round * i / 8, out _) }), 2, Cover.Dirt));

        var lines = _lanes.Concat(_commons).Select(l => (Line: l.Points.Select(_site.Local).ToList(), Half: l.HalfWidth))
                          .Concat(_tracks.Select(t => (Line: t.Line, Half: t.Half))).Where(l => l.Line.Count > 1).ToList();
        var graph = new WayGraph(_site.World(default), lines.Select(l => ((IReadOnlyList<Vec3>)World(l.Line), l.Half)));
        if (graph.Count == 0) return;
        var parts = Enumerable.Range(0, graph.Count).GroupBy(graph.PartOf).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();

        // What can be walked to from the square, or from most of the town at least.
        var known = new Lines(_site.Extent, 12);
        foreach (var (line, half) in lines)
            for (int i = 1; i < line.Count; i++)
                if (graph.PartOf(graph.Nearest(_site.World((line[i - 1] + line[i]) * 0.5), 60).Node) == parts[0].Key)
                    known.Add(new Lines.Piece(line[i - 1], line[i], half, half, 0, 0, 0));

        var paths = new List<List<P2>>();
        foreach (var part in parts.Skip(1))
        {
            var from = part.Select(n => _site.Local(graph.At(n))).ToList();
            if (Tread(from, known) is not { } path) continue;
            Keep(path);
            for (int i = 1; i < from.Count; i++)
                if ((from[i] - from[i - 1]).Length < 10) known.Add(new Lines.Piece(from[i - 1], from[i], 1, 1, 0, 0, 0));
        }
        foreach (Building b in _buildings)
        {
            if (b.Gone || !HasDoor(b.What)) continue;
            P2 door = b.Box.Middle + b.Box.Front * (b.Box.HalfDepth + 0.6);
            if (known.Gap(door, 9) < (b.Street >= 0 ? 6 : 2.5)) continue;
            if (Tread(new() { door }, known) is { } path) Keep(path);
        }
        OpenGates(paths);

        void Keep(List<P2> path)
        {
            paths.Add(path);
            known.Add(path, PathHalf, 0);
            _ways.Add(path, PathHalf, -1);
            Cover surface = _walled && _rim.Room(path[path.Count / 2]) > 0 ? Cover.Gravel : Cover.Dirt;
            _lanes.Add(new Lane(World(path), PathHalf, surface));
        }
    }

    /// <summary>The shortest way over open ground from any of some points to a way that is known; null if there is none.</summary>
    private List<P2>? Tread(List<P2> from, Lines known)
    {
        foreach (double cell in new[] { 3.0, 8.0, 22.0 })
        {
            P2 At((int X, int Y) c) => new(c.X * cell, c.Y * cell);
            var barred = new Dictionary<(int, int), bool>();
            var best = new Dictionary<(int, int), double>();
            var before = new Dictionary<(int, int), (int, int)>();
            var first = new Dictionary<(int, int), P2>();
            var done = new HashSet<(int, int)>();
            var queue = new PriorityQueue<(int X, int Y), double>();
            foreach (P2 p in from)
            {
                (int, int) c = ((int)Math.Round(p.X / cell), (int)Math.Round(p.Y / cell));
                if (!best.TryAdd(c, 0)) continue;
                first[c] = p;
                queue.Enqueue(c, 0);
            }
            while (done.Count < 16_000 && queue.TryDequeue(out var at, out _))
            {
                if (!done.Add(at)) continue;
                P2 here = first.GetValueOrDefault(at, At(at));
                if (known.Gap(here, cell, out int near, out double along) < cell * 0.5 && near >= 0)
                {
                    var path = new List<P2> { P2.Lerp(known[near].A, known[near].B, along) };
                    for (var c = at; ; c = before[c])
                    {
                        path.Add(first.GetValueOrDefault(c, At(c)));
                        if (first.ContainsKey(c)) break;
                    }
                    path.Reverse();
                    return Eased(path);
                }
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        (int, int) next = (at.X + i, at.Y + j);
                        if ((i | j) == 0 || done.Contains(next)) continue;
                        if (!barred.TryGetValue(next, out bool bar)) barred[next] = bar = Barred(At(next), PathHalf + 0.3);
                        if (bar) continue;
                        double cost = best[at] + cell * Math.Sqrt(i * i + j * j) + 6 * Math.Abs(_site.Height(At(next)) - _site.Height(here));
                        if (best.TryGetValue(next, out double was) && was <= cost) continue;
                        best[next] = cost;
                        before[next] = at;
                        queue.Enqueue(next, cost);
                    }
            }
            if (done.Count < 16_000 && cell > 3) return null;
        }
        return null;

        // As the crow flies wherever that is free, and round at the corners.
        List<P2> Eased(List<P2> path)
        {
            var taut = new List<P2> { path[0] };
            for (int i = 0; i < path.Count - 1;)
            {
                int far = i + 1;
                for (int k = Math.Min(path.Count - 1, i + 24); k > i + 1; k--)
                    if (Clear(path[i], path[k])) { far = k; break; }
                taut.Add(path[far]);
                i = far;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                var round = new List<P2> { taut[0] };
                for (int i = 1; i + 1 < taut.Count; i++)
                {
                    P2 back = taut[i - 1] - taut[i], on = taut[i + 1] - taut[i];
                    round.Add(taut[i] + back.Unit * Math.Min(back.Length * 0.3, 4));
                    round.Add(taut[i] + on.Unit * Math.Min(on.Length * 0.3, 4));
                }
                round.Add(taut[^1]);
                taut = round;
            }
            return taut;
        }

        bool Clear(P2 a, P2 b)
        {
            int steps = (int)Math.Ceiling((b - a).Length / 1.5);
            for (int i = 1; i < steps; i++) if (Barred(P2.Lerp(a, b, i / (double)steps), PathHalf + 0.3)) return false;
            return true;
        }
    }

    /// <summary>Whether nobody can walk here, for a house or for water.</summary>
    private bool Barred(P2 p, double margin)
    {
        if (_taken[_taken.Index(p.X), _taken.Index(p.Y)] is { } list)
            foreach (int k in list)
                if (!_buildings[k].Gone && _buildings[k].What is not (Structure.Gatehouse or Structure.Quay) && _buildings[k].Box.Contains(p, margin)) return true;
        return _site.Height(p) < 0.7 || _site.Water.Gap(p, 2) < 0.8 || _site.LakeGap(p, out _) < 1;
    }

    /// <summary>A gate in every fence and hedge that a path goes through.</summary>
    private void OpenGates(List<List<P2>> paths)
    {
        const double Gate = 1.5;
        foreach (var path in paths)
            for (int k = 1; k < path.Count; k++)
                for (int i = _boundaries.Count - 1; i >= 0; i--)
                {
                    Boundary old = _boundaries[i];
                    P2 a = _site.Local(old.A), b = _site.Local(old.B);
                    if (!Shape.Cross(a, b, path[k - 1], path[k], out double t, out _)) continue;
                    _boundaries.RemoveAt(i);
                    double length = (b - a).Length, from = t - Gate / length, to = t + Gate / length;
                    if (from * length > 0.8) _boundaries.Add(old with { B = _site.World(P2.Lerp(a, b, from)) });
                    if ((1 - to) * length > 0.8) _boundaries.Add(old with { A = _site.World(P2.Lerp(a, b, to)) });
                }
    }
}
