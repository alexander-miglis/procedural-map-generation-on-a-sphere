using System.Numerics;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Noise, currents, and how things branch.</summary>
internal static class Growing
{
    private static float Hash(int x, int y, int z, int salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 1440662683 + salt * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177;
        h = (h ^ (h >> 16)) * 2246822519;
        return ((h ^ (h >> 13)) & 0xFFFFFF) / 16777216f;
    }

    /// <summary>Smooth noise with cells of one unit, 0..1.</summary>
    public static float Noise(Vector3 p, int salt)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float fx = Ease(p.X - x), fy = Ease(p.Y - y), fz = Ease(p.Z - z);
        float Row(int dy, int dz) => float.Lerp(Hash(x, y + dy, z + dz, salt), Hash(x + 1, y + dy, z + dz, salt), fx);
        return float.Lerp(float.Lerp(Row(0, 0), Row(1, 0), fy), float.Lerp(Row(0, 1), Row(1, 1), fy), fz);
    }

    /// <summary>Broad noise with finer noise on it, -1..1 or so.</summary>
    public static float Rough(Vector3 p, int salt) =>
        (Noise(p, salt) - 0.5f) * 1.2f + (Noise(p * 2.1f, salt + 1) - 0.5f) * 0.6f + (Noise(p * 4.3f, salt + 2) - 0.5f) * 0.3f;

    public static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float Step(float a, float b, float x) => Ease((x - a) / (b - a));

    /// <summary>
    /// The swell going to and fro over the sea floor, along Z. What stands in it is carried the further the
    /// higher up it is, and later.
    /// </summary>
    /// <param name="reach">How far it goes either way at <paramref name="height"/>, metres.</param>
    /// <param name="lag">How much of a cycle the top is behind the foot.</param>
    public static Func<Vector3, Vector3> Surge(float phase, float height, float reach, float lag = 0.2f, float power = 1.6f) => p =>
    {
        float h = p.Y / height;
        if (h <= 0) return p;
        float k = MathF.Pow(h, power) * reach, a = MathF.Tau * (phase - lag * h);
        float z = MathF.Sin(a) * k, x = MathF.Sin(a + 1.1f) * 0.3f * k;
        return p + new Vector3(x, -(z * z + x * x) / (2 * MathF.Max(p.Y, 0.3f * height)), z);
    };

    /// <summary>The same, with a loose part of it, held at a root, that trails behind on its own.</summary>
    public static Func<Vector3, Vector3> Trail(Func<Vector3, Vector3> surge, Vector3 root, float length, Vector3 reach, float phase) => p =>
    {
        float w = Vector3.Distance(p, root) / length;
        return surge(p) + reach * (w * w * MathF.Sin(MathF.Tau * phase - w * 1.4f));
    };

    /// <summary>One joint of something branched: a place, and the joint it grew from.</summary>
    public readonly record struct Node(Vector3 P, int From);

    /// <summary>
    /// Grows twigs towards a scatter of places until every one has been reached: the way a sea fan or a
    /// thicket fills the room it has, without two twigs ever crossing.
    /// </summary>
    public static List<Node> Fill(List<Vector3> places, IEnumerable<Vector3> roots, float step, float reached, float senses, int most,
                                  Vector3 pull = default)
    {
        var nodes = new List<Node>();
        foreach (Vector3 r in roots) nodes.Add(new Node(r, -1));
        var left = new List<Vector3>(places);
        for (int round = 0; round < 400 && left.Count > 0 && nodes.Count < most; round++)
        {
            var towards = new Dictionary<int, Vector3>();
            foreach (Vector3 q in left)
            {
                int nearest = -1;
                float best = senses * senses;
                for (int i = 0; i < nodes.Count; i++)
                {
                    float d = Vector3.DistanceSquared(nodes[i].P, q);
                    if (d < best) (best, nearest) = (d, i);
                }
                if (nearest < 0) continue;
                towards[nearest] = towards.GetValueOrDefault(nearest) + Vector3.Normalize(q - nodes[nearest].P);
            }
            if (towards.Count == 0) break;
            int before = nodes.Count;
            foreach ((int i, Vector3 d) in towards.OrderBy(t => t.Key))
            {
                Vector3 dir = d + pull;
                if (dir.LengthSquared() < 1e-6f || nodes.Count >= most) continue;
                Vector3 p = nodes[i].P + Vector3.Normalize(dir) * step;
                // Drawn both ways at once it would grow the same twig again and again.
                if (nodes.Any(n => Vector3.DistanceSquared(n.P, p) < step * step * 0.2f)) continue;
                nodes.Add(new Node(p, i));
            }
            if (nodes.Count == before) break;
            left.RemoveAll(q => { for (int i = before; i < nodes.Count; i++) if (Vector3.DistanceSquared(nodes[i].P, q) < reached * reached) return true; return false; });
        }
        return nodes;
    }

    /// <summary>Runs of joints from one fork to the next, each starting at the fork it leaves, and how thick every joint is.</summary>
    /// <param name="twig">Radius of the outermost twigs.</param>
    /// <param name="power">2 keeps the area of all twigs together; larger makes the trunk thinner.</param>
    public static (List<int[]> Runs, float[] Radius) Limbs(List<Node> nodes, float twig, float power)
    {
        var children = new List<int>[nodes.Count];
        for (int i = 0; i < nodes.Count; i++) children[i] = new();
        for (int i = 0; i < nodes.Count; i++) if (nodes[i].From >= 0) children[nodes[i].From].Add(i);
        var area = new float[nodes.Count];
        for (int i = nodes.Count - 1; i >= 0; i--)
        {
            if (children[i].Count == 0) area[i] = MathF.Pow(twig, power);
            if (nodes[i].From >= 0) area[nodes[i].From] += area[i];
        }
        var radius = area.Select(a => MathF.Pow(a, 1 / power)).ToArray();
        // The thickest twig carries on the limb, the others leave it.
        foreach (List<int> c in children) c.Sort((a, b) => radius[b] != radius[a] ? radius[b].CompareTo(radius[a]) : a.CompareTo(b));
        var runs = new List<int[]>();
        for (int i = 0; i < nodes.Count; i++)
        {
            int from = nodes[i].From;
            if (from >= 0 && children[from][0] == i) continue;
            var run = new List<int>();
            if (from >= 0) run.Add(from);
            for (int k = i; k >= 0; k = children[k].Count > 0 ? children[k][0] : -1) run.Add(k);
            if (run.Count > 1) runs.Add([.. run]);
        }
        return (runs, radius);
    }

    /// <summary>A curve through points, cut into even pieces.</summary>
    public static Vector3[] Curve(ReadOnlySpan<Vector3> through, int pieces)
    {
        var path = new Vector3[pieces + 1];
        int n = through.Length;
        for (int i = 0; i <= pieces; i++)
        {
            float t = i / (float)pieces * (n - 1);
            int k = Math.Min((int)t, n - 2);
            Vector3 a = through[Math.Max(0, k - 1)], b = through[k], c = through[k + 1], d = through[Math.Min(n - 1, k + 2)];
            t -= k;
            path[i] = (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t)) / 2;
        }
        return path;
    }

    /// <summary>A direction from a compass bearing (0 = +Z, a quarter = +X) and a rise, both radians.</summary>
    public static Vector3 Towards(float bearing, float rise) =>
        new(MathF.Sin(bearing) * MathF.Cos(rise), MathF.Sin(rise), MathF.Cos(bearing) * MathF.Cos(rise));
}
