using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What a surface is made of. Each is one layer of the texture array the kit is drawn with.</summary>
public enum KitMaterial : byte
{
    Plaster, Timber, Planks, Thatch, RoofTile, Slate, Rubble, Ashlar, Cobble, Brick,
    Iron, Canvas, Rope, Hide, Cloth, Straw, Earth, Glass,

    // Skins of the wild animals and of what grows under water. Drawn by WildlifeSkins, not photographed.
    // The alpha of a tint is how little it shines by itself: 255 for nearly everything.
    Fur, FurZebra, FurTiger, FurRosettes, FurSpots, FurGiraffe, Feather, Scale, Skin, Reptile, Coral, Weed
}

/// <summary>One corner of a kit model.</summary>
/// <param name="Position">Metres. Y is up, the foot is at y = 0 (a ship's waterline is), +Z is forward.</param>
/// <param name="Uv">Metres along the surface; the shader divides by the material's tile size.</param>
/// <param name="Tint">0xAABBGGRR, multiplied into the texture. White leaves it alone.</param>
public readonly record struct KitVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, uint Tint, KitMaterial Material);

/// <summary>A named spot on a model that something else needs to find.</summary>
/// <param name="Kind">"window", "torch", "door", "chimney", "wheel", "sail", "seat", "tow", "oar", "flag".</param>
public readonly record struct KitAnchor(string Kind, Vector3 Position, Vector3 Direction);

/// <summary>A generated model, before it goes to the GPU.</summary>
public sealed class KitMesh
{
    public List<KitVertex> Vertices { get; } = new();
    public List<uint> Indices { get; } = new();
    public List<KitAnchor> Anchors { get; } = new();

    /// <summary>
    /// Triangles over the opening of a hull. They are never seen: no water is drawn beyond them, or an
    /// open boat would be full to the brim.
    /// </summary>
    public List<uint> Lid { get; } = new();

    public string Name { get; init; } = "";

    /// <summary>Half the ground it covers, x and z, metres. What the town planner spaces things by.</summary>
    public Vector2 Footprint { get; set; }

    public int TriangleCount => Indices.Count / 3;

    /// <summary>Adds a flat triangle fan, wound counter-clockwise seen from outside, with its own normal.</summary>
    public void Face(KitMaterial material, uint tint, ReadOnlySpan<Vector3> corners, ReadOnlySpan<Vector2> uvs)
    {
        if (corners.Length < 3) return;
        Vector3 normal = Vector3.Normalize(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]));
        uint first = (uint)Vertices.Count;
        for (int i = 0; i < corners.Length; i++)
            Vertices.Add(new KitVertex(corners[i], normal, uvs[i], tint, material));
        for (uint i = 1; i + 1 < corners.Length; i++)
        {
            Indices.Add(first);
            Indices.Add(first + i);
            Indices.Add(first + i + 1);
        }
    }

    /// <summary>Copies another model in, turned about the vertical axis and moved.</summary>
    public void Append(KitMesh other, Vector3 offset, float turn = 0, float scale = 1)
    {
        var spin = Matrix4x4.CreateRotationY(turn);
        uint first = (uint)Vertices.Count;
        foreach (KitVertex v in other.Vertices)
            Vertices.Add(v with
            {
                Position = Vector3.Transform(v.Position * scale, spin) + offset,
                Normal = Vector3.TransformNormal(v.Normal, spin),
                Uv = v.Uv * scale
            });
        foreach (uint i in other.Indices) Indices.Add(first + i);
        foreach (uint i in other.Lid) Lid.Add(first + i);
        foreach (KitAnchor a in other.Anchors)
            Anchors.Add(new KitAnchor(a.Kind, Vector3.Transform(a.Position * scale, spin) + offset,
                                      Vector3.TransformNormal(a.Direction, spin)));
    }
}
