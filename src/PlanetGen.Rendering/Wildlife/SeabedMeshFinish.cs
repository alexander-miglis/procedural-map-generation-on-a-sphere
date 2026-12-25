using System.Collections.Concurrent;
using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The last step: shade in the gaps, and the bend the water gives it.</summary>
internal sealed partial class SeabedMesh
{
    // ---- the finished model ----

    private static readonly Vector3[] Around = Directions();

    private static Vector3[] Directions()
    {
        var all = new List<Vector3>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    if (x != 0 || y != 0 || z != 0) all.Add(Vector3.Normalize(new Vector3(x, y, z)));
        return [.. all];
    }

    /// <summary>Shades what little light gets to, bends it all with the water and hands it over.</summary>
    /// <param name="depth">How dark it gets where nothing gets in: 0 leaves the colours alone, 1 is black.</param>
    /// <param name="cells">Into how many the longest side is cut to find out what stands in whose light.</param>
    public KitMesh Finish(float depth = 0.6f, int cells = 44)
    {
        float[] light = depth > 0 ? Light(cells) : [];
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        for (int i = 0; i < _raw.Count; i++)
        {
            Raw v = _raw[i];
            (Vector3 p, Vector3 n) = (v.P, v.N);
            low = Vector3.Min(low, p);
            high = Vector3.Max(high, p);
            uint tint = depth > 0 ? Hue.Shade(v.Tint, 1 - depth * (1 - light[i])) : v.Tint;
            if (_waters[v.Water] is { } water)
            {
                const float near = 0.004f;
                (Vector3 a, Vector3 b) = Tangents(n);
                Vector3 moved = water(p);
                Vector3 turned = Vector3.Cross(water(p + a * near) - moved, water(p + b * near) - moved);
                if (turned.LengthSquared() > 1e-16f) n = Vector3.Normalize(turned);
                p = moved;
            }
            Mesh.Vertices.Add(new KitVertex(p, n, v.Uv, tint, v.Material));
        }
        if (Mesh.Footprint == default)
            Mesh.Footprint = new Vector2(MathF.Max(-low.X, high.X), MathF.Max(-low.Z, high.Z));
        return Mesh;
    }

    /// <summary>For every corner, how much of the water about it is open, 0..1. The ground is in the way as well.</summary>
    private float[] Light(int cells)
    {
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (Raw v in _raw)
        {
            low = Vector3.Min(low, v.P);
            high = Vector3.Max(high, v.P);
        }
        Vector3 span = high - low;
        float cell = MathF.Max(MathF.Max(span.X, MathF.Max(span.Y, span.Z)) / cells, 1e-4f);
        low -= new Vector3(cell * 1.5f);
        int nx = (int)(span.X / cell) + 4, ny = (int)(span.Y / cell) + 4, nz = (int)(span.Z / cell) + 4;
        var full = new bool[nx * ny * nz];
        int Cell(Vector3 p)
        {
            Vector3 q = (p - low) / cell;
            int x = (int)q.X, y = (int)q.Y, z = (int)q.Z;
            return q.X < 0 || q.Y < 0 || q.Z < 0 || x >= nx || y >= ny || z >= nz ? -1 : (y * nz + z) * nx + x;
        }
        for (int i = 0; i < Mesh.Indices.Count; i += 3)
        {
            Vector3 a = _raw[(int)Mesh.Indices[i]].P, b = _raw[(int)Mesh.Indices[i + 1]].P, c = _raw[(int)Mesh.Indices[i + 2]].P;
            float longest = MathF.Max(Vector3.Distance(a, b), MathF.Max(Vector3.Distance(b, c), Vector3.Distance(c, a)));
            int n = Math.Clamp((int)(longest / cell * 1.5f) + 1, 1, 64);
            for (int u = 0; u <= n; u++)
                for (int w = 0; u + w <= n; w++)
                {
                    int at = Cell(a + (b - a) * (u / (float)n) + (c - a) * (w / (float)n));
                    if (at >= 0) full[at] = true;
                }
        }
        var light = new float[_raw.Count];
        for (int i = 0; i < light.Length; i++)
        {
            Raw v = _raw[i];
            float open = 0, all = 0;
            Vector3 from = v.P + v.N * (cell * 1.2f);
            foreach (Vector3 d in Around)
            {
                float facing = Vector3.Dot(d, v.N);
                if (facing < 0.1f) continue;
                // Light comes from above.
                float weight = facing * (1.2f + d.Y);
                all += weight;
                float clear = 1;
                for (int k = 1; k <= 7; k++)
                {
                    Vector3 p = from + d * (cell * k);
                    int at = Cell(p);
                    if (p.Y > 0 && (at < 0 || !full[at])) continue;
                    clear = (k - 1) / 7f;
                    break;
                }
                open += weight * clear;
            }
            light[i] = all > 0 ? open / all : 1;
        }
        return light;
    }

    // ---- balls ----

    /// <summary>
    /// A point of a <see cref="Rock"/> as it is drawn, and the way out of it there. Its flat faces lie below the
    /// shape they stand for, and what is set on the shape itself would float.
    /// </summary>
    internal static (Vector3 At, Vector3 Out) OnRock(int fine, Func<Vector3, Vector3> shape, Vector3 d)
    {
        (Vector3[] dirs, int[] corners) = Ball(fine);
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = dirs[corners[i]], b = dirs[corners[i + 1]], c = dirs[corners[i + 2]];
            float u = Vector3.Dot(d, Vector3.Cross(b, c)), v = Vector3.Dot(d, Vector3.Cross(c, a)), w = Vector3.Dot(d, Vector3.Cross(a, b));
            if (u < -1e-6f || v < -1e-6f || w < -1e-6f) continue;
            (Vector3 p, Vector3 q, Vector3 r) = (shape(a), shape(b), shape(c));
            return ((p * u + q * v + r * w) / (u + v + w), Vector3.Normalize(Vector3.Cross(q - p, r - p)));
        }
        return (shape(d), d);
    }

    private static readonly ConcurrentDictionary<int, (Vector3[], int[])> Balls = new();

    /// <summary>Directions spread evenly, and the triangles between them.</summary>
    private static (Vector3[] Directions, int[] Corners) Ball(int fine) => Balls.GetOrAdd(fine, static n =>
    {
        float g = (1 + MathF.Sqrt(5)) / 2;
        Vector3[] v =
        [
            new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
            new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1)
        ];
        int[] f =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        ];
        // Turned so that no corner is exactly on top.
        Matrix4x4 turn = Matrix4x4.CreateFromYawPitchRoll(0.4f, 0.35f, 0.2f);
        var dirs = new List<Vector3>();
        var known = new Dictionary<(int, int, int), int>();
        var corners = new List<int>();
        int Index(Vector3 p)
        {
            p = Vector3.Normalize(p);
            var key = ((int)MathF.Round(p.X * 8000), (int)MathF.Round(p.Y * 8000), (int)MathF.Round(p.Z * 8000));
            if (!known.TryGetValue(key, out int at))
            {
                known[key] = at = dirs.Count;
                dirs.Add(Vector3.TransformNormal(p, turn));
            }
            return at;
        }
        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = v[f[i]], b = v[f[i + 1]], c = v[f[i + 2]];
            Vector3 At(int s, int t) => a + (b - a) * (s / (float)n) + (c - a) * (t / (float)n);
            for (int s = 0; s < n; s++)
                for (int t = 0; s + t < n; t++)
                {
                    corners.AddRange([Index(At(s, t)), Index(At(s + 1, t)), Index(At(s, t + 1))]);
                    if (s + t + 1 < n) corners.AddRange([Index(At(s + 1, t)), Index(At(s + 1, t + 1)), Index(At(s, t + 1))]);
                }
        }
        return (dirs.ToArray(), corners.ToArray());
    });
}
