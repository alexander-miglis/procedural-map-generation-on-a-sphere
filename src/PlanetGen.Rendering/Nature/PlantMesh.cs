using System.Numerics;
using System.Runtime.InteropServices;

namespace PlanetGen.Rendering.Nature;

/// <summary>What a surface is skinned with: the files of assets/nature, in the order they are stacked.</summary>
public enum Skin : byte
{
    Spruce, Pine, Oak, Beech, Birch, Apple, Jungle, Willow, Feather, Broadleaf, Palm, Grass, Sedge, Reed, Cattail, Fern, Herb, Heath, Twig,
    BarkConifer, BarkPine, BarkBroad, BarkBirch, BarkDead, Stone, Cut
}

/// <summary>A corner as the graphics card reads it: 28 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct PlantCorner
{
    public Vector3 At;
    /// <summary>Which way it faces, and how much sky it sees.</summary>
    public sbyte Nx, Ny, Nz, Open;
    public Vector2 Uv;
    /// <summary>Skin; 0 solid, 1 cut out along the leaves, 2 stone; brightness, 128 for as photographed; unused.</summary>
    public byte Skin, Sort, Bright, Spare;
}

/// <summary>Collects the triangles of a plant. Metres, y up, the foot at the origin.</summary>
public sealed class PlantMesh
{
    public const byte Solid = 0, Leaf = 1, Stone = 2;

    public readonly List<PlantCorner> Corners = new();
    public readonly List<uint> Triangles = new();

    private static sbyte S(float v) => (sbyte)Math.Clamp(MathF.Round(v * 127), -127, 127);

    public uint Corner(Vector3 at, Vector3 normal, Vector2 uv, Skin skin, byte sort, float open = 1, float bright = 1)
    {
        normal = normal.LengthSquared() > 1e-9f ? Vector3.Normalize(normal) : Vector3.UnitY;
        Corners.Add(new PlantCorner
        {
            At = at, Nx = S(normal.X), Ny = S(normal.Y), Nz = S(normal.Z), Open = S(Math.Clamp(open, 0, 1)), Uv = uv,
            Skin = (byte)skin, Sort = sort, Bright = (byte)Math.Clamp(bright * 128, 0, 255)
        });
        return (uint)Corners.Count - 1;
    }

    public void Quad(uint a, uint b, uint c, uint d)
    {
        Triangles.AddRange(new[] { a, b, c, a, c, d });
    }

    /// <summary>
    /// A spray of leaves: a strip that starts at its stalk and may droop. The normals are not the
    /// card's own but those of the crown it belongs to, or every card would flash as one flat piece.
    /// </summary>
    /// <param name="stalk">Where it starts.</param>
    /// <param name="along">Which way it grows.</param>
    /// <param name="across">Its width, any direction not along it.</param>
    /// <param name="length">Metres.</param>
    /// <param name="width">Metres.</param>
    /// <param name="shade">Normal and openness for a point on it.</param>
    /// <param name="bend">How much it turns down over its length, radians.</param>
    /// <param name="pieces">In how many flat pieces.</param>
    public void Card(Vector3 stalk, Vector3 along, Vector3 across, float length, float width, Skin skin,
                     Func<Vector3, (Vector3 Normal, float Open)> shade, float bend = 0, int pieces = 1, float bright = 1, bool mirror = false)
    {
        along = Vector3.Normalize(along);
        across = Vector3.Normalize(across - along * Vector3.Dot(across, along));
        Vector3 at = stalk;
        uint l = 0, r = 0;
        for (int i = 0; i <= pieces; i++)
        {
            float t = (float)i / pieces;
            Vector3 side = across * (width * 0.5f);
            // The picture has its stalk at the bottom, and pictures start at the top.
            // Kept off its rim: bark has to repeat, so past the tips the foot of the picture would begin again.
            float v = 0.985f - 0.97f * t, u0 = mirror ? 0.985f : 0.015f;
            var (nl, ol) = shade(at - side);
            var (nr, or) = shade(at + side);
            uint a = Corner(at - side, nl, new Vector2(u0, v), skin, Leaf, ol, bright), b = Corner(at + side, nr, new Vector2(1 - u0, v), skin, Leaf, or, bright);
            if (i > 0) Quad(l, r, b, a);
            (l, r) = (a, b);
            if (i == pieces) break;
            at += along * (length / pieces);
            if (bend != 0) along = Vector3.Normalize(along - Vector3.UnitY * (bend / pieces));
        }
    }

    /// <summary>A round stem through some points, thinner towards the end.</summary>
    public void Limb(IReadOnlyList<Vector3> path, Func<float, float> radius, int sides, Skin skin, float tile = 1.6f, float open = 1, float bright = 1, bool capped = false, Skin cap = Skin.Cut)
    {
        int n = path.Count - 1;
        float run = 0, around = MathF.Max(1, MathF.Round(2 * MathF.PI * radius(0) / tile * 1.4f));
        Vector3 side = Vector3.Zero;
        uint first = 0;
        for (int i = 0; i <= n; i++)
        {
            Vector3 ahead = Vector3.Normalize(path[Math.Min(i + 1, n)] - path[Math.Max(i - 1, 0)]);
            if (i == 0) side = Vector3.Normalize(Vector3.Cross(ahead, MathF.Abs(ahead.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            side = Vector3.Normalize(side - ahead * Vector3.Dot(side, ahead));
            Vector3 up = Vector3.Cross(ahead, side);
            if (i > 0) run += Vector3.Distance(path[i], path[i - 1]);
            float r = radius((float)i / n);
            uint row = (uint)Corners.Count;
            for (int k = 0; k <= sides; k++)
            {
                float a = k * 2 * MathF.PI / sides;
                Vector3 d = side * MathF.Cos(a) + up * MathF.Sin(a);
                Corner(path[i] + d * r, d, new Vector2(around * k / sides, run / tile), skin, Solid, open, bright);
            }
            if (i > 0)
                for (uint k = 0; k < sides; k++) Quad(first + k, first + k + 1, row + k + 1, row + k);
            first = row;
        }
        if (!capped) return;
        for (int end = 0; end < 2; end++)
        {
            int i = end * n;
            Vector3 ahead = Vector3.Normalize(path[Math.Min(i + 1, n)] - path[Math.Max(i - 1, 0)]) * (end == 0 ? -1 : 1);
            Vector3 s = Vector3.Normalize(Vector3.Cross(ahead, MathF.Abs(ahead.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), u = Vector3.Cross(ahead, s);
            uint middle = Corner(path[i], ahead, new Vector2(0.5f, 0.5f), cap, Solid, open, bright);
            for (int k = 0; k <= sides; k++)
            {
                float a = k * 2 * MathF.PI / sides;
                Corner(path[i] + (s * MathF.Cos(a) + u * MathF.Sin(a)) * radius(end), ahead,
                       new Vector2(0.5f + 0.47f * MathF.Cos(a), 0.5f + 0.47f * MathF.Sin(a)), cap, Solid, open, bright);
                if (k > 0) Triangles.AddRange(new[] { middle, middle + (uint)k, middle + (uint)k + 1 });
            }
        }
    }
}

/// <summary>Repeatable luck for growing models.</summary>
internal sealed class Dice
{
    private readonly Random _random;
    public Dice(int seed) => _random = new Random(seed);
    public float Next(float low = 0, float high = 1) => low + (high - low) * (float)_random.NextDouble();
    public int Whole(int low, int high) => _random.Next(low, high + 1);
    public Vector3 Around(float rise = 0)
    {
        float a = Next(0, 2 * MathF.PI);
        return Vector3.Normalize(new Vector3(MathF.Cos(a), rise, MathF.Sin(a)));
    }
    public Vector3 Ball()
    {
        while (true)
        {
            var v = new Vector3(Next(-1), Next(-1), Next(-1));
            if (v.LengthSquared() is > 0.01f and <= 1) return v;
        }
    }
}
