namespace PlanetGen.Rendering;

/// <summary>One prop model, flattened into a form a GPU can draw instanced.</summary>
public sealed class PropMesh
{
    /// <summary>Interleaved position (3), normal (3), uv (2), colour (3) -- eleven floats each.</summary>
    public required float[] Vertices { get; init; }
    public required uint[] Indices { get; init; }

    /// <summary>Model height in its own units, so instances can be scaled to a real size.</summary>
    public required float Height { get; init; }

    /// <summary>One slice per material, each drawn with its own textures over the same instances.</summary>
    public required PropPart[] Parts { get; init; }
}

/// <summary>
/// Loads the vendored prop models (PLAN.md 4): trees, shrubs, ground cover and stones.
///
/// Everything is a photographed scan now -- Poly Haven, CC0, see assets/README.md. The low-poly
/// stand-in set is gone: flat-shaded cones read as cardboard beside terrain that carries real
/// material detail, which was the whole complaint.
///
/// The scans do not arrive in a form a planet can scatter. They are film geometry, up to seven
/// million triangles for one tree, with no low LOD rungs, so tools/prep-plant.py reduces each of
/// them offline against a triangle budget and writes the small result into assets/plants. What
/// this class loads is already cheap; nothing here decimates at runtime.
/// </summary>
public static class PropModels
{
    /// <summary>
    /// Species to scanned asset. Several species deliberately share an asset: what distinguishes a
    /// spruce from a fir here is its size and where it grows, and another 30 MB download per name
    /// buys less variety than the variations already inside each file do.
    /// </summary>
    private static readonly Dictionary<string, string> SpeciesAsset = new()
    {
        // Canopy trees.
        ["oak"] = "island_tree_01",
        ["beech"] = "island_tree_02",
        ["birch"] = "island_tree_03",
        ["kapok"] = "island_tree_01",
        ["palm"] = "island_tree_03",
        ["spruce"] = "searsia_burchellii",
        ["pine"] = "searsia_lucida",
        ["fir"] = "searsia_burchellii",
        ["cedar"] = "searsia_lucida",
        ["acacia"] = "quiver_tree_01",

        // Shrubs and ground cover.
        ["juniper"] = "didelta_spinosa",
        ["bush"] = "othonna_cerarioides",
        ["nettle"] = "nettle_plant",
        ["fern"] = "fern_02",
        ["grass"] = "grass_medium_01",
        ["tussock"] = "grass_medium_02",

        // Stones.
        ["rock"] = "boulder_01",
        ["boulder"] = "namaqualand_boulder_02"
    };

    private static readonly object Gate = new();
    private static PropMesh[]? _meshes;
    private static Dictionary<string, (int Start, int Count)>? _bySpecies;

    /// <summary>Every model, in batch order; the renderer draws one instanced call per material.</summary>
    public static PropMesh[] All()
    {
        Build();
        return _meshes!;
    }

    /// <summary>
    /// Batch index for a species. An asset with several variations contributes several models, and
    /// <paramref name="variant"/> -- any per-instance hash -- chooses between them, so a stand of
    /// trees is not one tree stamped a hundred times. Returns -1 when nothing is mapped.
    /// </summary>
    public static int BatchOf(string species, int variant = 0)
    {
        Build();
        if (!_bySpecies!.TryGetValue(species, out var range) || range.Count <= 0) return -1;
        return range.Start + (int)((uint)variant % (uint)range.Count);
    }

    private static void Build()
    {
        lock (Gate)
        {
            if (_meshes != null) return;

            var meshes = new List<PropMesh>();
            var bySpecies = new Dictionary<string, (int, int)>(StringComparer.Ordinal);

            // Assets shared by several species load once and the species point at the same range.
            var loaded = new Dictionary<string, (int Start, int Count)>(StringComparer.Ordinal);
            foreach ((string species, string asset) in SpeciesAsset.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (!loaded.TryGetValue(asset, out var range))
                {
                    int start = meshes.Count;
                    meshes.AddRange(GltfModel.Load(Path.Combine(Locate("plants"), asset, asset + ".gltf")));
                    range = (start, meshes.Count - start);
                    loaded[asset] = range;
                }
                bySpecies[species] = range;
            }

            _meshes = meshes.ToArray();
            _bySpecies = bySpecies;
        }
    }

    /// <summary>
    /// An asset directory. Looked up beside the executable first (where the build copies it) and
    /// then up the tree, so running from a source checkout works without a deploy step.
    /// </summary>
    private static string Locate(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "assets", name);
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException($"assets/{name} not found next to the app or above it");
    }
}
