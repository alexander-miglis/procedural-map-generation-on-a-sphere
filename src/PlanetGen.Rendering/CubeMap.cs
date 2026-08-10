using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>
/// The cube-sphere parameterisation shared by the texture bakes (C#) and the terrain shaders
/// (GLSL/SkSL mirrors of these formulas). Six gnomonic faces in a 3x2 atlas.
///
/// This replaces the equirectangular layout, whose polar singularity could not represent the
/// pole-encircling triangles -- the bake skipped them and smeared the last row poleward, which
/// rendered as the flat "disc caps" at the poles. Cube faces have no singularities, near-uniform
/// texel density, and no wraparound seam.
///
/// Faces: 0:+X 1:-X 2:+Y 3:-Y 4:+Z 5:-Z, at atlas column face%3, row face/3. Face coordinates are
/// the two minor components divided by the major one, in [-1, 1], mapped into the pixel range
/// [Gutter, FaceRes-Gutter]. The gutter ring holds content extrapolated past the face edge (the
/// gnomonic projection stays valid beyond +-1), so bilinear sampling never crosses a face seam.
///
/// The shaders hard-code FaceRes and Gutter as consts; keep them in sync with this class.
/// </summary>
public static class CubeMap
{
    /// <summary>Pixels per face tile, including the gutter ring.</summary>
    public const int FaceRes = 1024;

    /// <summary>Texels of beyond-edge content on each side of a face.</summary>
    public const int Gutter = 2;

    public const int AtlasWidth = FaceRes * 3;
    public const int AtlasHeight = FaceRes * 2;

    /// <summary>Face coordinates span [-1,1] over this many pixels.</summary>
    public const int FaceInner = FaceRes - 2 * Gutter;

    /// <summary>The face this direction is dominant on, with its [-1,1] face coordinates.</summary>
    public static (int Face, double U, double V) Project(Vec3 p)
    {
        double ax = Math.Abs(p.X), ay = Math.Abs(p.Y), az = Math.Abs(p.Z);
        if (ax >= ay && ax >= az) return (p.X > 0 ? 0 : 1, p.Y / ax, p.Z / ax);
        if (ay >= az) return (p.Y > 0 ? 2 : 3, p.X / ay, p.Z / ay);
        return (p.Z > 0 ? 4 : 5, p.X / az, p.Y / az);
    }

    /// <summary>
    /// Projects onto a specific face's plane, valid also somewhat beyond the face's own domain
    /// (used to rasterise gutter content). False when the point is at or behind the face plane.
    /// </summary>
    public static bool TryProjectToFace(Vec3 p, int face, out double u, out double v)
    {
        double major = face switch
        {
            0 => p.X, 1 => -p.X,
            2 => p.Y, 3 => -p.Y,
            _ => face == 4 ? p.Z : -p.Z
        };

        if (major < 0.1) { u = 0; v = 0; return false; }

        (u, v) = face switch
        {
            0 or 1 => (p.Y / major, p.Z / major),
            2 or 3 => (p.X / major, p.Z / major),
            _ => (p.X / major, p.Y / major)
        };
        return true;
    }

    /// <summary>Tile-local pixel coordinate for a face coordinate in [-1,1] (or slightly beyond).</summary>
    public static float ToTilePixel(double coordinate)
        => ToTilePixel(coordinate, FaceRes, Gutter);

    /// <summary>As above for an arbitrary tile size, used by the coarser erosion grid.</summary>
    public static float ToTilePixel(double coordinate, int faceRes, int gutter)
        => (float)(gutter + (coordinate + 1) * 0.5 * (faceRes - 2 * gutter));

    public static (int X, int Y) TileOrigin(int face) => (face % 3 * FaceRes, face / 3 * FaceRes);

    /// <summary>
    /// The direction a face coordinate names -- the inverse of <see cref="Project"/> (up to length).
    /// Stepping in face coordinates, converting here and projecting back is how the erosion grid
    /// finds neighbours across face boundaries.
    /// </summary>
    public static Vec3 FaceToDirection(int face, double u, double v) => face switch
    {
        0 => new Vec3(1, u, v),
        1 => new Vec3(-1, u, v),
        2 => new Vec3(u, 1, v),
        3 => new Vec3(u, -1, v),
        4 => new Vec3(u, v, 1),
        _ => new Vec3(u, v, -1)
    };
}
