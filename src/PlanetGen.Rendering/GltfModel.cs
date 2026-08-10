using System.Text.Json;

namespace PlanetGen.Rendering;

/// <summary>
/// The texture set a prop is shaded with. Names follow the glTF metallic-roughness convention that
/// both Poly Haven and Quixel export to, so one reader serves both: base colour (with alpha in the
/// fourth channel where the plant has cut-out leaf cards), a tangent-space normal map, and the
/// packed occlusion/roughness/metalness map the industry writes as "ARM".
/// </summary>
public sealed class PropTextures
{
    public string? AlbedoPath { get; init; }
    public string? NormalPath { get; init; }
    public string? ArmPath { get; init; }

    /// <summary>Alpha below this is discarded. glTF calls it MASK mode; foliage lives or dies on it.</summary>
    public float AlphaCutoff { get; init; } = 0.5f;
}

/// <summary>
/// One material's slice of a model. Plants are not single-material: a tree carries bark, branch
/// and leaf maps that look nothing like each other, so each slice is drawn with its own textures
/// over the same instance range rather than being flattened into one texture set.
/// </summary>
public sealed class PropPart
{
    public required uint IndexStart { get; init; }
    public required uint IndexCount { get; init; }
    public PropTextures? Textures { get; init; }
}

/// <summary>
/// A minimal glTF 2.0 reader: enough to pull static, textured, indexed triangle meshes out of the
/// separate-file (.gltf + .bin) flavour that photogrammetry libraries publish.
///
/// Deliberately not a general importer. It ignores animation, skinning, cameras, sparse accessors
/// and the node hierarchy's transforms beyond the mesh-local ones, because scattered vegetation has
/// none of those. What it does handle is the part that matters here: interleaved or tightly packed
/// vertex attributes at arbitrary byte strides, both 16- and 32-bit index types, and one primitive
/// per material so each plant arrives ready to draw in a single instanced call.
///
/// Each glTF MESH becomes a separate model rather than being merged. Plant scans ship their natural
/// variations as sibling meshes -- fern_02 has four -- and merging them would stack four ferns
/// through each other instead of giving the scatter four things to choose between.
/// </summary>
public static class GltfModel
{
    /// <summary>Every mesh in the file, in declaration order, as draw-ready geometry.</summary>
    public static List<PropMesh> Load(string gltfPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(gltfPath));
        JsonElement root = document.RootElement;
        string directory = Path.GetDirectoryName(gltfPath) ?? ".";

        byte[] buffer = ReadBuffer(root, directory);
        var results = new List<PropMesh>();

        foreach (JsonElement mesh in root.GetProperty("meshes").EnumerateArray())
        {
            var vertices = new List<float>();
            var indices = new List<uint>();
            var parts = new List<PropPart>();
            float minY = float.MaxValue, maxY = float.MinValue;

            foreach (JsonElement primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                // Mode 4 is TRIANGLES. Anything else (strips, fans, points) would need its own
                // expansion and no scanned plant uses them.
                if (primitive.TryGetProperty("mode", out JsonElement mode) && mode.GetInt32() != 4) continue;

                JsonElement attributes = primitive.GetProperty("attributes");
                float[] positions = ReadFloats(root, buffer, attributes.GetProperty("POSITION"), 3);
                float[] normals = attributes.TryGetProperty("NORMAL", out JsonElement n)
                    ? ReadFloats(root, buffer, n, 3) : new float[positions.Length];
                float[] uvs = attributes.TryGetProperty("TEXCOORD_0", out JsonElement t)
                    ? ReadFloats(root, buffer, t, 2) : new float[positions.Length / 3 * 2];

                uint baseVertex = (uint)(vertices.Count / VertexFloats);
                int count = positions.Length / 3;
                for (int i = 0; i < count; i++)
                {
                    float y = positions[i * 3 + 1];
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);

                    vertices.Add(positions[i * 3]); vertices.Add(y); vertices.Add(positions[i * 3 + 2]);
                    vertices.Add(normals[i * 3]); vertices.Add(normals[i * 3 + 1]); vertices.Add(normals[i * 3 + 2]);
                    vertices.Add(uvs[i * 2]); vertices.Add(uvs[i * 2 + 1]);
                    // Vertex colour stays in the format so texture-less models (the low-poly set)
                    // and scanned ones can share one buffer, one shader and one draw path.
                    vertices.Add(1f); vertices.Add(1f); vertices.Add(1f);
                }

                uint indexStart = (uint)indices.Count;
                foreach (uint index in ReadIndices(root, buffer, primitive, count))
                    indices.Add(baseVertex + index);

                parts.Add(new PropPart
                {
                    IndexStart = indexStart,
                    IndexCount = (uint)indices.Count - indexStart,
                    Textures = primitive.TryGetProperty("material", out JsonElement material)
                        ? ReadMaterial(root, directory, material.GetInt32())
                        : null
                });
            }

            if (indices.Count == 0) continue;
            results.Add(new PropMesh
            {
                Vertices = vertices.ToArray(),
                Indices = indices.ToArray(),
                Parts = parts.ToArray(),
                Height = Math.Max(maxY - minY, 1e-3f)
            });
        }
        return results;
    }

    /// <summary>Floats per vertex: position, normal, uv, colour.</summary>
    public const int VertexFloats = 11;

    private static byte[] ReadBuffer(JsonElement root, string directory)
    {
        JsonElement buffers = root.GetProperty("buffers");
        if (buffers.GetArrayLength() != 1)
            throw new NotSupportedException("glTF with multiple buffers is not supported");

        string uri = buffers[0].GetProperty("uri").GetString()
                     ?? throw new NotSupportedException("glTF with an embedded buffer is not supported");
        return File.ReadAllBytes(Path.Combine(directory, Uri.UnescapeDataString(uri)));
    }

    private static PropTextures ReadMaterial(JsonElement root, string directory, int index)
    {
        JsonElement material = root.GetProperty("materials")[index];
        string? Texture(JsonElement owner, string name)
        {
            if (!owner.TryGetProperty(name, out JsonElement reference)) return null;
            int texture = reference.GetProperty("index").GetInt32();
            int source = root.GetProperty("textures")[texture].GetProperty("source").GetInt32();
            string? uri = root.GetProperty("images")[source].GetProperty("uri").GetString();
            return uri is null ? null : Path.Combine(directory, Uri.UnescapeDataString(uri));
        }

        JsonElement pbr = material.TryGetProperty("pbrMetallicRoughness", out JsonElement p) ? p : default;
        return new PropTextures
        {
            AlbedoPath = pbr.ValueKind == JsonValueKind.Object ? Texture(pbr, "baseColorTexture") : null,
            ArmPath = pbr.ValueKind == JsonValueKind.Object ? Texture(pbr, "metallicRoughnessTexture") : null,
            NormalPath = Texture(material, "normalTexture"),
            // BLEND is treated as a cut-out, not as blending. Scattered foliage has to write depth
            // so trees occlude each other correctly, and sorting tens of thousands of instances per
            // frame is not on the table; every real-time renderer resolves BLEND foliage this way.
            // Left at 0.5 unless the file asks for something else, which is where MASK lands too.
            AlphaCutoff = material.TryGetProperty("alphaCutoff", out JsonElement cutoff)
                ? cutoff.GetSingle()
                : material.TryGetProperty("alphaMode", out JsonElement alphaMode)
                  && alphaMode.GetString() is "MASK" or "BLEND"
                    ? 0.5f
                    : 0f
        };
    }

    private static float[] ReadFloats(JsonElement root, byte[] buffer, JsonElement accessorIndex, int components)
    {
        JsonElement accessor = root.GetProperty("accessors")[accessorIndex.GetInt32()];
        int count = accessor.GetProperty("count").GetInt32();
        var result = new float[count * components];

        (int offset, int stride) = Layout(root, accessor, components * sizeof(float));
        for (int i = 0; i < count; i++)
            for (int c = 0; c < components; c++)
                result[i * components + c] = BitConverter.ToSingle(buffer, offset + i * stride + c * sizeof(float));
        return result;
    }

    private static IEnumerable<uint> ReadIndices(JsonElement root, byte[] buffer, JsonElement primitive, int vertexCount)
    {
        if (!primitive.TryGetProperty("indices", out JsonElement indicesRef))
        {
            // Non-indexed geometry is legal: the vertices are already in triangle order.
            for (uint i = 0; i < vertexCount; i++) yield return i;
            yield break;
        }

        JsonElement accessor = root.GetProperty("accessors")[indicesRef.GetInt32()];
        int count = accessor.GetProperty("count").GetInt32();
        int componentType = accessor.GetProperty("componentType").GetInt32();
        int size = componentType switch
        {
            5121 => 1,   // unsigned byte
            5123 => 2,   // unsigned short -- what almost every plant scan uses
            5125 => 4,   // unsigned int
            _ => throw new NotSupportedException($"glTF index component type {componentType}")
        };

        (int offset, int stride) = Layout(root, accessor, size);
        for (int i = 0; i < count; i++)
        {
            int at = offset + i * stride;
            yield return size switch
            {
                1 => buffer[at],
                2 => BitConverter.ToUInt16(buffer, at),
                _ => BitConverter.ToUInt32(buffer, at)
            };
        }
    }

    /// <summary>
    /// Byte offset and stride of an accessor's data. A bufferView may interleave several attributes,
    /// in which case it carries an explicit stride; tightly packed data omits it and the element
    /// size is the stride.
    /// </summary>
    private static (int Offset, int Stride) Layout(JsonElement root, JsonElement accessor, int elementSize)
    {
        JsonElement view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        int offset = Get(view, "byteOffset") + Get(accessor, "byteOffset");
        int stride = view.TryGetProperty("byteStride", out JsonElement s) ? s.GetInt32() : elementSize;
        return (offset, stride);

        static int Get(JsonElement element, string name)
            => element.TryGetProperty(name, out JsonElement value) ? value.GetInt32() : 0;
    }
}
