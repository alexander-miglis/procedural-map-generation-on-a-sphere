using System.Numerics;

namespace PlanetGen.Rendering.Nature;

/// <summary>
/// Cuts stones. A ball is trimmed by planes, the way joints part a rock from its bed, and the edges
/// are worn: a little for a block fresh from a cliff, a lot for one that ice or water has carried.
/// </summary>
internal static class RockCutter
{
    /// <param name="shape">Rough size along each axis, metres; the longest is the stone's nominal size.</param>
    /// <param name="planes">How many faces were broken off.</param>
    /// <param name="wear">0 sharp .. 1 round.</param>
    /// <param name="sunk">Part of its height that is under the ground.</param>
    public static void Cut(PlantMesh mesh, Vector3 at, Vector3 shape, int planes, float wear, float sunk, int seed, int detail)
    {
        var dice = new Dice(seed);
        var faces = new (Vector3 N, float D)[planes];
        for (int i = 0; i < planes; i++)
        {
            // Spread evenly, then pushed about, so that no side is left round by accident.
            float y = 1 - 2 * (i + 0.5f) / planes, a = i * 2.39996f, r = MathF.Sqrt(1 - y * y);
            faces[i] = (Vector3.Normalize(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r) + dice.Ball() * 0.55f), dice.Next(0.52f, 0.94f));
        }
        Quaternion turn = Quaternion.CreateFromYawPitchRoll(dice.Next(0, 6.28f), dice.Next(-0.4f, 0.4f), dice.Next(-0.4f, 0.4f));
        float sharp = 34 - 27 * wear;
        Vector3 bumpA = dice.Ball() * 7, bumpB = dice.Ball() * 5;

        Vector3 Surface(Vector3 d)
        {
            // A soft minimum over the planes: the lower the power, the rounder the edges.
            float sum = MathF.Pow(1 / 1.02f, sharp);
            foreach (var (n, dist) in faces)
            {
                float k = Vector3.Dot(d, n) / dist;
                if (k > 0) sum += MathF.Pow(k, sharp);
            }
            float radius = MathF.Pow(sum, -1 / sharp);
            float bump = MathF.Sin(Vector3.Dot(d, bumpA) * 1.3f + 1) * MathF.Sin(Vector3.Dot(d, bumpB) * 1.7f) * 0.035f
                       + MathF.Sin(Vector3.Dot(d, bumpB) * 3.9f) * MathF.Sin(Vector3.Dot(d, bumpA) * 3.1f + 2) * 0.016f;
            return Vector3.Transform(d * radius * (1 + bump), turn) * shape * 0.5f;
        }

        var (points, triangles) = Ball(detail);
        var placed = points.Select(Surface).ToArray();
        float low = placed.Min(p => p.Y), high = placed.Max(p => p.Y);
        Vector3 down = Vector3.UnitY * (low + (high - low) * sunk);
        var normals = new Vector3[points.Length];
        float step = 0.035f + 0.04f * wear;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 d = points[i], s = Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), u = Vector3.Cross(d, s);
            Vector3 a = Surface(Vector3.Normalize(d + s * step)) - Surface(Vector3.Normalize(d - s * step)), b = Surface(Vector3.Normalize(d + u * step)) - Surface(Vector3.Normalize(d - u * step));
            normals[i] = Vector3.Cross(a, b);
            if (Vector3.Dot(normals[i], placed[i]) < 0) normals[i] = -normals[i];
        }
        uint first = (uint)mesh.Corners.Count;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = placed[i] - down;
            float open = Math.Clamp(0.45f + 1.3f * p.Y / shape.X, 0.35f, 1);
            // The texture is projected from three sides by the shader, so the corner carries no place on it.
            mesh.Corner(at + p, normals[i], Vector2.Zero, Skin.Stone, PlantMesh.Stone, open);
        }
        foreach (uint t in triangles) mesh.Triangles.Add(first + t);
    }

    public static PlantMesh Stone(Vector3 shape, int planes, float wear, float sunk, int seed, int detail)
    {
        var mesh = new PlantMesh();
        Cut(mesh, Vector3.Zero, shape, planes, wear, sunk, seed, detail);
        return mesh;
    }

    /// <summary>A handful of small stones, none like the next, lying about within a metre.</summary>
    public static PlantMesh Handful(int count, float wear, int seed, bool fine)
    {
        var dice = new Dice(seed);
        var mesh = new PlantMesh();
        for (int i = 0; i < count; i++)
        {
            float size = MathF.Min(0.26f, 0.045f * MathF.Pow(1 - dice.Next() * 0.999f, -0.62f));
            Vector3 at = dice.Around() * 0.5f * MathF.Sqrt(dice.Next());
            Cut(mesh, at, new Vector3(size, size * dice.Next(0.5f, 0.8f), size * dice.Next(0.65f, 1)), 9, wear, 0.32f, seed * 97 + i, fine && size > 0.07f ? 2 : 1);
        }
        return mesh;
    }

    private static readonly Dictionary<int, (Vector3[], uint[])> Balls = new();

    /// <summary>A ball of even triangles: an icosahedron with its faces split in four, some times over.</summary>
    private static (Vector3[] Points, uint[] Triangles) Ball(int detail)
    {
        lock (Balls)
        {
            if (Balls.TryGetValue(detail, out var known)) return known;
            float g = (1 + MathF.Sqrt(5)) / 2;
            var points = new List<Vector3>
            {
                new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
                new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1)
            };
            for (int i = 0; i < 12; i++) points[i] = Vector3.Normalize(points[i]);
            var faces = new List<uint>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int level = 0; level < detail; level++)
            {
                var middles = new Dictionary<(uint, uint), uint>();
                uint Middle(uint a, uint b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (middles.TryGetValue(key, out uint m)) return m;
                    points.Add(Vector3.Normalize(points[(int)a] + points[(int)b]));
                    return middles[key] = (uint)points.Count - 1;
                }
                var next = new List<uint>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    uint a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }
            return Balls[detail] = (points.ToArray(), faces.ToArray());
        }
    }
}
