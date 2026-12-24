using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>One scattered object: a tree, a rock, a bush.</summary>
public readonly record struct PropInstance(
    Vec3 Direction,       // unit surface direction; elevation comes from the height query
    string Species,
    double SizeMeters,
    double RotationRadians,
    Biome Biome);

/// <summary>
/// Deterministic world-space scatter (PLAN.md 3.3).
///
/// The rule that matters is that a prop's existence is a property of the WORLD, not of the camera:
/// the same seed and the same cell always yield the same trees, whether you are standing in them,
/// flying past, or querying from a headless tool. So there is no per-frame randomness anywhere
/// here -- position, species, size and rotation all come from hashing the cell id, exactly the way
/// the terrain's own lattice does.
///
/// The lattice is the cube-sphere face grid at a chosen level, which means a cell is the same
/// patch of ground for the renderer, for gameplay and for a future collision pass. Density comes
/// from the biome table, and the slope and elevation filters come from the surface query, so
/// nothing is placed on a cliff or above the treeline without those rules being written once.
/// </summary>
public sealed class Scatter
{
    /// <summary>
    /// Cells per cube face. 32768 gives ~390 m cells: small enough that a renderer walking the
    /// cells around the camera only pays for ground it can see, large enough that the walk is a
    /// handful of cells rather than thousands.
    /// </summary>
    public const int CellsPerFace = 32768;

    private readonly Planet _planet;
    private readonly SurfaceQuery _surface;
    private readonly int _seed;
    private readonly double _octaves;

    /// <param name="octaves">
    /// Detail octaves used for the placement tests. Deliberately far below the renderer's 26: the
    /// scatter only needs to know the biome, whether the ground is dry, and roughly how steep it
    /// is, and those are all settled by the coarse octaves. Asking for the full spectrum costs
    /// about three times as much per prop and moves no tree by a pixel, because the tree's actual
    /// height comes from the GPU's own height field at draw time. Zero picks the fewest that still
    /// put the waterline where it is drawn, so nothing is planted in the surf.
    /// </param>
    public Scatter(Planet planet, SurfaceQuery surface, double octaves = 0)
    {
        _planet = planet;
        _surface = surface;
        _seed = planet.Options.Seed;
        _octaves = octaves > 0 ? octaves : Math.Max(6, surface.ShorelineOctaves);
    }

    /// <summary>The cell containing a direction.</summary>
    public static long CellAt(Vec3 direction)
    {
        (int face, double u, double v) = CubeMap.Project(direction);
        int x = Math.Clamp((int)((u + 1) * 0.5 * CellsPerFace), 0, CellsPerFace - 1);
        int y = Math.Clamp((int)((v + 1) * 0.5 * CellsPerFace), 0, CellsPerFace - 1);
        return ((long)face * CellsPerFace + y) * CellsPerFace + x;
    }

    /// <summary>Every prop in a cell. Same seed and cell always give the same list.</summary>
    public IReadOnlyList<PropInstance> Query(long cellId)
    {
        int face = (int)(cellId / ((long)CellsPerFace * CellsPerFace));
        long rest = cellId - (long)face * CellsPerFace * CellsPerFace;
        int cy = (int)(rest / CellsPerFace);
        int cx = (int)(rest - (long)cy * CellsPerFace);

        var props = new List<PropInstance>();

        // One sample at the cell centre decides whether this cell hosts anything at all, and how
        // much. Sampling per candidate instead would multiply the cost of empty ocean by the
        // density we were about to reject.
        double cell = 2.0 / CellsPerFace;
        double u0 = -1 + cx * cell, v0 = -1 + cy * cell;
        Vec3 centre = CubeMap.FaceToDirection(face, u0 + cell * 0.5, v0 + cell * 0.5).Normalized();
        var here = _surface.Sample(centre, _octaves);
        if (here.Biome is var b && BiomeTable.Of(b).TreeDensity <= 0 && BiomeTable.Of(b).RockDensity <= 0)
            return props;

        // Cell area in hectares: the cell's angular size times the planet's radius, squared.
        double sideMeters = cell * 6371000.0 * CellScale(u0 + cell * 0.5, v0 + cell * 0.5);
        double hectares = sideMeters * sideMeters / 10_000.0;

        var spec = BiomeTable.Of(here.Biome);
        int trees = Poisson(spec.TreeDensity * hectares, Hash(cellId, 1));
        int rocks = Poisson(spec.RockDensity * hectares * 0.25, Hash(cellId, 2));

        for (int i = 0; i < trees + rocks; i++)
        {
            bool isRock = i >= trees;
            uint h = Hash(cellId, 100 + i);
            double ju = u0 + cell * Frac(h, 0);
            double jv = v0 + cell * Frac(h, 1);
            Vec3 dir = CubeMap.FaceToDirection(face, ju, jv).Normalized();

            var at = _surface.Sample(dir, _octaves);
            if (!Accepts(at, isRock)) continue;

            var atSpec = BiomeTable.Of(at.Biome);
            string species = isRock
                ? "rock"
                : atSpec.TreeSpecies.Length == 0
                    ? "tree"
                    : atSpec.TreeSpecies[(int)(h >> 9) % atSpec.TreeSpecies.Length];

            double size = isRock
                ? 0.4 + 2.2 * Frac(h, 2)
                : (3.0 + 22.0 * Frac(h, 2)) * (0.5 + 0.5 * atSpec.TreeDensity / 42.0);

            props.Add(new PropInstance(dir, species, size, Frac(h, 3) * Math.Tau, at.Biome));
        }

        return props;
    }

    /// <summary>All props in the cells covering a cap of <paramref name="radiusRadians"/>.</summary>
    public IReadOnlyList<PropInstance> QueryAround(Vec3 centre, double radiusRadians)
    {
        var all = new List<PropInstance>();
        var seen = new HashSet<long>();
        // Walk the cell grid on the centre's own face plus a margin; the cap is small compared to
        // a face for any radius props are drawn at.
        (int face, double u, double v) = CubeMap.Project(centre);
        double cell = 2.0 / CellsPerFace;
        int span = (int)Math.Ceiling(radiusRadians / cell) + 1;
        int cx = (int)((u + 1) * 0.5 * CellsPerFace), cy = (int)((v + 1) * 0.5 * CellsPerFace);

        for (int y = cy - span; y <= cy + span; y++)
        for (int x = cx - span; x <= cx + span; x++)
        {
            double su = -1 + (x + 0.5) * cell, sv = -1 + (y + 0.5) * cell;
            Vec3 d = CubeMap.FaceToDirection(face, su, sv).Normalized();
            if (d.Dot(centre) < Math.Cos(radiusRadians)) continue;
            long id = CellAt(d);
            if (!seen.Add(id)) continue;
            all.AddRange(Query(id));
        }
        return all;
    }

    /// <summary>Slope and shore rules: nothing on cliffs, on the beach or under water.</summary>
    private static bool Accepts(SurfaceSample at, bool isRock)
    {
        if (at.ElevationMeters <= 0) return false;
        if (Biomes.IsWater(at.Biome)) return false;
        // Nothing roots in sand the sea turns over; on a rocky coast the trees come closer.
        double clearance = isRock ? 6 : 55 - 35 * at.Rocky;
        if (at.CoastMeters < clearance) return false;
        double maxSlope = isRock ? 1.4 : 0.6;      // rise/run; ~55 deg for rock, ~31 for trees
        return at.Slope <= maxSlope;
    }

    /// <summary>
    /// Gnomonic cells are not equal-area -- a cell at a face corner covers noticeably less sphere
    /// than one at the centre -- so density has to be scaled by the local stretch or forests come
    /// out denser near the cube's corners for no reason a player could ever explain.
    /// </summary>
    private static double CellScale(double u, double v) => 1.0 / (1 + u * u + v * v);

    private uint Hash(long cellId, int salt)
    {
        unchecked
        {
            uint h = 2166136261;
            h = (h ^ (uint)cellId) * 16777619;
            h = (h ^ (uint)(cellId >> 32)) * 16777619;
            h = (h ^ (uint)salt) * 16777619;
            h = (h ^ (uint)_seed) * 16777619;
            h ^= h >> 15; h *= 2246822519; h ^= h >> 13;
            return h;
        }
    }

    /// <summary>Independent 0..1 draws from one hash, by taking different bit fields.</summary>
    private static double Frac(uint h, int index)
    {
        uint v = h;
        for (int i = 0; i <= index; i++) { v ^= v << 13; v ^= v >> 17; v ^= v << 5; }
        return (v & 0xFFFFFF) / (double)0x1000000;
    }

    /// <summary>Poisson draw by inversion; counts here are small so the loop is short.</summary>
    private static int Poisson(double mean, uint hash)
    {
        if (mean <= 0) return 0;
        if (mean > 60) return (int)Math.Round(mean);   // the tail stops mattering; avoid the loop
        double l = Math.Exp(-mean);
        double p = 1;
        int k = 0;
        var rng = hash;
        do
        {
            k++;
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            p *= (rng & 0xFFFFFF) / (double)0x1000000;
        } while (p > l && k < 512);
        return k - 1;
    }
}
