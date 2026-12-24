namespace PlanetGen.Core.Landscape.Towns;

/// <summary>
/// The pieces of town the streets leave between them, found by painting the streets on squared
/// paper and seeing what is cut off from what. Dead ends, slivers and streets that cross where they
/// should not make no difference to it.
/// </summary>
internal sealed class Blocks
{
    /// <param name="Number">Which, counted from 1.</param>
    /// <param name="Area">Square metres.</param>
    /// <param name="Middle">Its centre of gravity, which may lie outside a crooked one.</param>
    /// <param name="Outline">Around it, counter-clockwise.</param>
    internal sealed record Block(int Number, double Area, P2 Middle, P2[] Outline);

    private const int Free = 0, Wall = -1;

    private readonly int _size, _middle;
    private readonly double _cell;
    private readonly int[] _paper;

    public List<Block> Found { get; } = new();

    public Blocks(Rim rim, double inset, Lines ways, Site site, IReadOnlyList<Lot> lots, double cell)
    {
        _cell = cell;
        _middle = (int)Math.Ceiling(rim.Radius.Max() / cell) + 2;
        _size = 2 * _middle + 1;
        _paper = new int[_size * _size];
        Array.Fill(_paper, Wall);

        // Everything within the edge, row by row.
        P2[] edge = rim.Points();
        var cuts = new List<double>();
        for (int y = 0; y < _size; y++)
        {
            double v = (y - _middle) * cell;
            cuts.Clear();
            for (int i = 0; i < edge.Length; i++)
            {
                P2 a = edge[i], b = edge[(i + 1) % edge.Length];
                if (a.Y > v != b.Y > v) cuts.Add(a.X + (b.X - a.X) * (v - a.Y) / (b.Y - a.Y));
            }
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i += 2)
                for (int x = Math.Max(0, Index(cuts[i] + inset) + 1); x <= Math.Min(_size - 1, Index(cuts[i + 1] - inset)); x++) _paper[y * _size + x] = Free;
        }
        for (int i = 0; i < ways.Count; i++) Paint(ways[i], cell * 0.35);
        for (int i = 0; i < site.Water.Count; i++) Paint(site.Water[i], 2);
        foreach (Lot lot in lots)
            foreach (int c in Cells(lot.Box.Middle, lot.Box.Radius))
                if (Shape.Inside(lot.Outline, At(c))) _paper[c] = Wall;

        var todo = new Stack<int>();
        for (int c = 0; c < _paper.Length; c++)
        {
            if (_paper[c] != Free) continue;
            int number = Found.Count + 1, count = 0;
            double sx = 0, sy = 0;
            _paper[c] = number;
            todo.Push(c);
            while (todo.TryPop(out int d))
            {
                count++;
                P2 p = At(d);
                sx += p.X;
                sy += p.Y;
                foreach (int e in (ReadOnlySpan<int>)[d - 1, d + 1, d - _size, d + _size])
                    if (_paper[e] == Free) { _paper[e] = number; todo.Push(e); }
            }
            Found.Add(new Block(number, count * cell * cell, new P2(sx / count, sy / count), Around(c, number)));
        }
    }

    /// <summary>The block a point is in, or 0 on a street or outside.</summary>
    public int NumberAt(P2 p)
    {
        int x = Index(p.X + _cell / 2), y = Index(p.Y + _cell / 2);
        return x < 0 || y < 0 || x >= _size || y >= _size ? 0 : Math.Max(0, _paper[y * _size + x]);
    }

    private int Index(double v) => (int)Math.Floor(v / _cell) + _middle;
    private P2 At(int c) => new((c % _size - _middle) * _cell, (c / _size - _middle) * _cell);

    private IEnumerable<int> Cells(P2 p, double r)
    {
        for (int y = Math.Max(1, Index(p.Y - r)); y <= Math.Min(_size - 2, Index(p.Y + r)); y++)
            for (int x = Math.Max(1, Index(p.X - r)); x <= Math.Min(_size - 2, Index(p.X + r)); x++) yield return y * _size + x;
    }

    private void Paint(in Lines.Piece s, double more)
    {
        // Never thinner than the paper's squares, or a block would leak into the next.
        double half = Math.Max(Math.Max(s.HalfA, s.HalfB) + more, _cell * 0.75);
        int x0 = Math.Max(1, Index(Math.Min(s.A.X, s.B.X) - half)), x1 = Math.Min(_size - 2, Index(Math.Max(s.A.X, s.B.X) + half) + 1);
        int y0 = Math.Max(1, Index(Math.Min(s.A.Y, s.B.Y) - half)), y1 = Math.Min(_size - 2, Index(Math.Max(s.A.Y, s.B.Y) + half) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int c = y * _size + x;
                if (_paper[c] == Free && Shape.Distance(At(c), s.A, s.B) < half) _paper[c] = Wall;
            }
    }

    /// <summary>Walks around a block with it on the left hand, from its lowest square.</summary>
    private P2[] Around(int start, int number)
    {
        int x = start % _size, y = start / _size, dx = 1, dy = 0;
        int x0 = x, y0 = y;
        var line = new List<P2>();
        bool In(int cx, int cy) => cx >= 0 && cy >= 0 && cx < _size && cy < _size && _paper[cy * _size + cx] == number;
        // (x, y) is the corner at the lower left of that square.
        for (int guard = 0; guard < 200_000; guard++)
        {
            line.Add(new P2((x - _middle - 0.5) * _cell, (y - _middle - 0.5) * _cell));
            x += dx;
            y += dy;
            if (x == x0 && y == y0) break;
            // The two squares ahead of this corner, to the left and to the right of the way.
            int lx = x + (dx - dy - 1) / 2, ly = y + (dy + dx - 1) / 2, rx = x + (dx + dy - 1) / 2, ry = y + (dy - dx - 1) / 2;
            if (In(rx, ry)) (dx, dy) = (dy, -dx);
            else if (!In(lx, ly)) (dx, dy) = (-dy, dx);
        }
        // Between opposite corners first: a closed line has no ends to hold on to.
        int far = 0;
        for (int i = 1; i < line.Count; i++) if ((line[i] - line[0]).Length > (line[far] - line[0]).Length) far = i;
        if (far == 0) return line.ToArray();
        var one = Shape.Simplify(line.GetRange(0, far + 1), _cell * 1.1);
        var two = Shape.Simplify(line.GetRange(far, line.Count - far).Append(line[0]).ToList(), _cell * 1.1);
        return one.Take(one.Count - 1).Concat(two.Take(two.Count - 1)).ToArray();
    }
}
