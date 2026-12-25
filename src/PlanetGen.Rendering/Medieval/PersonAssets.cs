using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// The bodies, faces, hair and clothes that tools/prep-people.py made: assets/people/people.bin, taken apart.
/// </summary>
/// <remarks>
/// A part is one thing worn or one piece of skin. Its places are where it is in space; its corners are places with a uv,
/// so that a seam in the picture is not a seam in the cloth. Places are given either for every body the part fits, or,
/// for what sits on a head, as a spot on three corners of the face: faces differ from person to person and hair has to follow.
/// </remarks>
public sealed class PersonAssets
{
    internal sealed class Part
    {
        public required string Name, Kind;
        public ushort[] Place = [], Tri = [], Low = [], Uv = [], Of = [];
        public Half[] Metres = [];
        public byte[] Bones = [], Share = [], Hang = [], Open = [];
        /// <summary>Per corner, which piece of the garment it belongs to; see <see cref="PersonPiece"/>.</summary>
        public byte[] Piece = [];
        /// <summary>Places on each body, metres, three numbers to a place; null where it does not fit.</summary>
        public Vector3[]?[] At = [];
        public ushort[] On = [];
        public Vector3[] By = [], Off = [];
        /// <summary>For what hangs on a face: how high it is on the head it was made on, metres of somebody 1.7 m tall.</summary>
        public float[] High = [];
        /// <summary>For what has a skirt: how high the lower edge of each row is, metres of somebody 1.7 m tall.</summary>
        public float[] Rows = [];
        public int Places => Bones.Length / 4;
    }

    internal readonly Dictionary<string, Part> Parts = new();
    internal readonly Dictionary<string, (ushort[] Of, Vector3[] By)> Morphs = new();
    /// <summary>Per body, the places of its face that a person's own is worked out from: what a face is made of, and what hangs on one.</summary>
    internal readonly Vector3[][] Faces;
    internal readonly string[] Bodies;
    /// <summary>How tall each body is as it was made.</summary>
    internal readonly float[] Tall;
    internal readonly string[] BoneNames;
    internal readonly int[] Parents;
    /// <summary>Where every bone turns and where it ends, per body.</summary>
    internal readonly Vector3[][] Joints, Ends;
    internal readonly Dictionary<string, int> Bone = new();
    /// <summary>Which picture of its kind something is, by kind and name: "hair:short01", "small:tunic.m".</summary>
    internal readonly Dictionary<string, byte> Pictures = new();
    /// <summary>What colour each skin is in the middle of the face.</summary>
    internal readonly Dictionary<string, Vector3> SkinColours = new();

    public string Folder { get; }

    /// <summary>Null, and why, if they are not there or cannot be read. Nothing depends on them.</summary>
    public static PersonAssets? Load(string folder, out string? why)
    {
        why = null;
        try { return new PersonAssets(folder); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            why = "people: " + ex.Message;
            return null;
        }
    }

    private PersonAssets(string folder)
    {
        Folder = folder;
        byte[] data;
        using (FileStream file = File.OpenRead(Path.Combine(folder, "people.bin")))
        {
            Span<byte> mark = stackalloc byte[4];
            file.ReadExactly(mark);
            if (!mark.SequenceEqual("PPL1"u8)) throw new InvalidDataException("people.bin is something else");
            using var unpacked = new ZLibStream(file, CompressionMode.Decompress);
            var all = new MemoryStream();
            unpacked.CopyTo(all);
            data = all.ToArray();
        }
        int head = BinaryPrimitives.ReadInt32LittleEndian(data);
        using JsonDocument about = JsonDocument.Parse(data.AsMemory(4, head));
        JsonElement root = about.RootElement, arrays = root.GetProperty("arrays");
        int from = 4 + head;

        T[] Get<T>(string name, bool must = true) where T : unmanaged
        {
            if (!arrays.TryGetProperty(name, out JsonElement a)) return must ? throw new KeyNotFoundException("no " + name) : [];
            int count = 1;
            foreach (JsonElement n in a[1].EnumerateArray()) count *= n.GetInt32();
            int size = a[0].GetString()![^1] - '0';
            return MemoryMarshal.Cast<byte, T>(data.AsSpan(from + a[2].GetInt32(), count * size)).ToArray();
        }
        Vector3[] Places(string name)
        {
            short[] s = Get<short>(name);
            var v = new Vector3[s.Length / 3];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(s[i * 3], s[i * 3 + 1], s[i * 3 + 2]) * 1e-4f;
            return v;
        }

        Vector3[] Shares(string name)
        {
            short[] s = Get<short>(name, false);
            var v = new Vector3[s.Length / 3];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(s[i * 3], s[i * 3 + 1], s[i * 3 + 2]) / 8192;
            return v;
        }

        Bodies = [.. root.GetProperty("bodies").EnumerateArray().Select(b => b.GetString()!)];
        Tall = [.. root.GetProperty("tall").EnumerateArray().Select(b => b.GetSingle())];
        BoneNames = [.. root.GetProperty("bones").EnumerateArray().Select(b => b[0].GetString()!)];
        Parents = [.. root.GetProperty("bones").EnumerateArray().Select(b => b[1].GetInt32())];
        for (int i = 0; i < BoneNames.Length; i++) Bone[BoneNames[i]] = i;
        Vector3[] joints = Get<Vector3>("joints"), ends = Get<Vector3>("ends");
        Faces = [.. Bodies.Select(b => Places("face@" + b))];
        Joints = [.. joints.Chunk(BoneNames.Length)];
        Ends = [.. ends.Chunk(BoneNames.Length)];

        foreach (JsonProperty p in root.GetProperty("parts").EnumerateObject())
        {
            var part = new Part
            {
                Name = p.Name, Kind = p.Value.GetProperty("kind").GetString()!,
                Place = Get<ushort>(p.Name + ".place"), Uv = Get<ushort>(p.Name + ".uv"), Tri = Get<ushort>(p.Name + ".tri"), Low = Get<ushort>(p.Name + ".low"),
                Bones = Get<byte>(p.Name + ".bones"), Share = Get<byte>(p.Name + ".share"),
                Metres = Get<Half>(p.Name + ".metres", false), Hang = Get<byte>(p.Name + ".hang", false), Open = Get<byte>(p.Name + ".open", false),
                Piece = Get<byte>(p.Name + ".piece", false), Of = Get<ushort>(p.Name + ".of", false),
                On = Get<ushort>(p.Name + ".on", false), By = Shares(p.Name + ".by"), Off = p.Value.GetProperty("bodies").ValueKind == JsonValueKind.Null && arrays.TryGetProperty(p.Name + ".off", out _) ? Places(p.Name + ".off") : []
            };
            if (p.Value.GetProperty("bodies").ValueKind == JsonValueKind.Array)
            {
                part.At = new Vector3[Bodies.Length][];
                foreach (JsonElement b in p.Value.GetProperty("bodies").EnumerateArray())
                    part.At[Array.IndexOf(Bodies, b.GetString()!)] = Places($"{p.Name}@{b.GetString()}");
            }
            if (part.On.Length > 0)
            {
                part.High = new float[part.Off.Length];
                for (int i = 0; i < part.High.Length; i++) part.High[i] = Hung(part, Faces[0], i).Y * 1.7f / Tall[0];
            }
            if (part.Piece.Length > 0 && Array.FindIndex(part.At, a => a != null) is var body and >= 0)
            {
                part.Rows = new float[(Math.Max(PersonPiece.Skirt, part.Piece.Max() + 1) - PersonPiece.Skirt + 1) / 2];
                Array.Fill(part.Rows, 9);
                for (int i = 0; i < part.Piece.Length; i++)
                    if (part.Piece[i] >= PersonPiece.Skirt)
                    {
                        ref float low = ref part.Rows[(part.Piece[i] - PersonPiece.Skirt) / 2];
                        low = MathF.Min(low, part.At[body]![part.Place[i]].Y * 1.7f / Tall[body]);
                    }
            }
            Parts[p.Name] = part;
        }
        if (root.TryGetProperty("morphs", out JsonElement morphs))
            foreach (JsonElement m in morphs.EnumerateArray())
            {
                string name = m.GetString()!;
                short[] by = Get<short>($"morph.{name}.by");
                var v = new Vector3[by.Length / 3];
                for (int i = 0; i < v.Length; i++) v[i] = new Vector3(by[i * 3], by[i * 3 + 1], by[i * 3 + 2]) * 2e-6f;
                Morphs[name] = (Get<ushort>($"morph.{name}.of"), v);
            }

        using JsonDocument pictures = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
        foreach (string kind in (string[])["skins", "hair", "small", "weave"])
        {
            byte n = 0;
            foreach (JsonElement e in pictures.RootElement.GetProperty(kind).EnumerateArray())
            {
                string name = e.GetProperty("name").GetString()!;
                Pictures[kind + ":" + name] = n++;
                if (e.TryGetProperty("mean", out JsonElement mean)) SkinColours[name] = new Vector3(mean[0].GetSingle(), mean[1].GetSingle(), mean[2].GetSingle());
            }
        }
    }

    /// <summary>Where a place that hangs on a face is, on this one; off says how far out of its own way it is let.</summary>
    internal static Vector3 Hung(Part part, Vector3[] face, int i, float off = 1)
    {
        Vector3 by = part.By[i];
        return face[part.On[i * 3]] * by.X + face[part.On[i * 3 + 1]] * by.Y + face[part.On[i * 3 + 2]] * by.Z + part.Off[i] * off;
    }
}

/// <summary>What the pieces of a coat are numbered; other things have numbers of their own.</summary>
internal static class PersonPiece
{
    /// <summary>The halves of the trunk, as seen by whoever wears it; the arm in eighths from the shoulder; what is turned in at the neck and the wrists; the rows of the skirt, right and left by turns.</summary>
    public const int Right = 0, Left = 1, Sleeve = 2, Turned = 10, Skirt = 16;
}
