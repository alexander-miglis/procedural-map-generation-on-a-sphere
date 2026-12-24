using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

/// <summary>
/// The rock of a cave as a solid: at every point how far it is to the nearest surface, positive in the
/// air and negative in the stone. The mesh is taken from this, the light is worked out in it, and the
/// camera is kept out of the walls by it, so the three cannot disagree.
///
/// Around the mouth the solid is the hill itself, a little prouder than the drawn ground and with a
/// brow over the opening. Its outside dives back under the drawn ground all round, so the seam is a
/// rock standing in a slope and there is no edge to see past.
/// </summary>
public sealed class CaveSolid
{
    /// <summary>Metres between samples. The mesh has a vertex to each cell the surface runs through.</summary>
    public const float Cell = 0.5f;

    /// <summary>Marks samples nothing is known about: outside the collar and above the ground.</summary>
    internal const float Unknown = -99;

    private const float Far = -3.9f;

    public readonly int Nx, Ny, Nz;
    public readonly float X0, Y0, Z0;
    private float[]? _air;
    private sbyte[]? _kept;

    /// <summary>The samples as thirtieths of a metre, x first, then y, then z; the least of all is unknown.</summary>
    public sbyte[]? Kept => _kept;
    private readonly CavePlan _plan;
    private readonly SimplexNoise3D _noise;
    private readonly GroundPatch _rock;   // the ground as the rock of the collar follows it

    // What the columns of the grid have in common from top to bottom.
    private readonly struct Column
    {
        public readonly float Aside, Floor, Half, Height, Along;
        public readonly bool Near;
        public Column(float aside, float floor, float half, float height, float along, bool near)
            => (Aside, Floor, Half, Height, Along, Near) = (aside, floor, half, height, along, near);
    }

    public CaveSolid(CavePlan plan)
    {
        _plan = plan;
        _noise = new SimplexNoise3D(plan.Seed);
        _rock = plan.Ground.Filled(1.5);
        float loX = 0, hiX = 0, loZ = 0, hiZ = 0, loY = 0, hiY = 0;
        void Hold(double x, double z, double r, double low, double high)
        {
            (loX, hiX) = (Math.Min(loX, (float)(x - r)), Math.Max(hiX, (float)(x + r)));
            (loZ, hiZ) = (Math.Min(loZ, (float)(z - r)), Math.Max(hiZ, (float)(z + r)));
            (loY, hiY) = (Math.Min(loY, (float)low), Math.Max(hiY, (float)high));
        }
        foreach (Station s in plan.Way) Hold(s.X, s.Z, s.Half + 3, s.Floor - 2.5, s.Floor + s.Height + 2.5);
        foreach (Hall h in plan.Halls) Hold(h.X, h.Z, Math.Max(h.RadiusX, h.RadiusZ) + 3, h.Floor - 3, h.Floor + h.Height + 2.5);
        Hold(0, plan.CollarAt, plan.Collar + 1, Middle - plan.Collar * 0.8, Middle + plan.Collar);
        (X0, Y0, Z0) = (MathF.Floor(loX), MathF.Floor(loY), MathF.Floor(loZ));
        (Nx, Ny, Nz) = ((int)((hiX - X0) / Cell) + 2, (int)((hiY - Y0) / Cell) + 2, (int)((hiZ - Z0) / Cell) + 2);
        _air = new float[Nx * Ny * Nz];
        Parallel.For(0, Nz, k =>
        {
            for (int i = 0; i < Nx; i++) Fill(i, k);
        });
    }

    /// <summary>Height of the middle of the collar above the threshold.</summary>
    private double Middle => _plan.BowlRadius > 0 ? 0 : _plan.Height * 0.45;

    internal float At(int i, int j, int k) => Sample((k * Ny + j) * Nx + i);

    private float Sample(int at) => _air != null ? _air[at] : _kept![at] == sbyte.MinValue ? Unknown : _kept[at] / 30f;

    /// <summary>Gives up precision only the mesh needs, and three quarters of the memory with it.</summary>
    public void Compact()
    {
        if (_air == null) return;
        var kept = new sbyte[_air.Length];
        for (int i = 0; i < kept.Length; i++) kept[i] = _air[i] <= Unknown ? sbyte.MinValue : (sbyte)Math.Clamp(MathF.Round(_air[i] * 30), -127, 127);
        (_kept, _air) = (kept, null);
    }

    /// <summary>Metres to the nearest rock, or if negative, into it. Good to about four metres.</summary>
    public float Air(float x, float y, float z)
    {
        float u = (x - X0) / Cell, v = (y - Y0) / Cell, w = (z - Z0) / Cell;
        if (!(u >= 0 && v >= 0 && w >= 0 && u < Nx - 1 && v < Ny - 1 && w < Nz - 1)) return Unknown;
        int i = (int)u, j = (int)v, k = (int)w;
        (u, v, w) = (u - i, v - j, w - k);
        int at = (k * Ny + j) * Nx + i, up = Nx, on = Nx * Ny;
        float a = Sample(at), b = Sample(at + 1), c = Sample(at + up), d = Sample(at + up + 1);
        float e = Sample(at + on), f = Sample(at + on + 1), g = Sample(at + on + up), h = Sample(at + on + up + 1);
        // Between the open air and the unknown there is no rock, though the numbers would pass through it.
        if (Math.Min(Math.Min(Math.Min(a, b), Math.Min(c, d)), Math.Min(Math.Min(e, f), Math.Min(g, h))) <= Unknown) return Unknown;
        return Mix(Mix(Mix(a, b, u), Mix(c, d, u), v), Mix(Mix(e, f, u), Mix(g, h, u), v), w);
    }

    /// <summary>Which way the nearest rock lies away from: the outward normal of the surface.</summary>
    public (float X, float Y, float Z) Slope(float x, float y, float z)
    {
        const float d = 0.35f;
        float gx = Air(x + d, y, z) - Air(x - d, y, z), gy = Air(x, y + d, z) - Air(x, y - d, z), gz = Air(x, y, z + d) - Air(x, y, z - d);
        float n = MathF.Sqrt(gx * gx + gy * gy + gz * gz);
        return n > 1e-5f && n < 20 ? (gx / n, gy / n, gz / n) : (0, 1, 0);
    }

    /// <summary>The floor under a point in the air, or null if there is none within reach.</summary>
    public float? FloorUnder(float x, float y, float z)
    {
        float last = Air(x, y, z);
        for (float h = y; h > Y0 + Cell; h -= 0.2f)
        {
            float next = Air(x, h - 0.2f, z);
            if (next <= 0) return next <= -90 ? null : h - 0.2f * Math.Clamp(last / Math.Max(last - next, 1e-4f), 0, 1);
            last = next;
        }
        return null;
    }

    /// <summary>The roof over a point, or null under the open sky.</summary>
    public float? RoofOver(float x, float y, float z)
    {
        float last = Air(x, y, z);
        for (float h = y; h < Y0 + (Ny - 2) * Cell; h += 0.2f)
        {
            float next = Air(x, h + 0.2f, z);
            if (next <= 0) return next <= -90 ? null : h + 0.2f * Math.Clamp(last / Math.Max(last - next, 1e-4f), 0, 1);
            last = next;
        }
        return null;
    }

    // ---------------------------------------------------------------- what is rock and what is not

    private void Fill(int i, int k)
    {
        float x = X0 + i * Cell, z = Z0 + k * Cell;
        Column way = Nearest(x, z);
        CavePlan p = _plan;
        double beside = Math.Sqrt(x * x + (z - p.CollarAt) * (z - p.CollarAt));
        bool collar = beside < p.Collar, known = Math.Max(Math.Abs(x), Math.Abs(z)) < p.Ground.Reach;
        bool hall = false;
        foreach (Hall h in p.Halls) hall |= Math.Abs(x - h.X) < h.RadiusX + 3 && Math.Abs(z - h.Z) < h.RadiusZ + 3;
        float top = known ? (float)(collar ? _rock : p.Ground).At(x, z) : float.MaxValue, lean = 1;
        if (collar)
        {
            // Across a slope the ground is nearer than it is straight up.
            double gx = _rock.At(x + 1.5, z) - _rock.At(x - 1.5, z), gz = _rock.At(x, z + 1.5) - _rock.At(x, z - 1.5);
            lean = (float)(1 / Math.Sqrt(1 + (gx * gx + gz * gz) / 9));
        }
        float bump = Bump(x, z);
        // The rim dives out of sight, but not so deep that it opens the roof of the passage.
        double off = collar ? Hollow(x, top, z, way, bump) : 0, spare = Math.Max(off - 1.2, 0);

        for (int j = 0; j < Ny; j++)
        {
            float y = Y0 + j * Cell, inside = 4;
            if (way.Near || hall || collar) inside = Hollow(x, y, z, way, bump);
            float air = Math.Max(-inside, Far);
            double r = collar ? Math.Sqrt(beside * beside + (y - Middle) * (y - Middle)) / p.Collar : 2;
            if (r < 1)
                air = SmoothMax(air, (float)Math.Clamp((y - top) * lean - Math.Max(Proud(x, y, z, r, off, top), -spare), Far, 4), 0.35f);
            else if (y > top - 1.2f)
                air = Unknown;
            _air![(k * Ny + j) * Nx + i] = Math.Min(air, 4);
        }
    }

    /// <summary>
    /// How far the rock of the collar stands out of the drawn ground, metres; less than nothing at its rim.
    /// Around the opening it has to cover the edge of the cut, so it is one piece without holes.
    /// </summary>
    /// <param name="off">Metres from the ground here to the hollow.</param>
    /// <param name="top">Height of the ground here.</param>
    private float Proud(float x, float y, float z, double r, double off, double top)
    {
        CavePlan p = _plan;
        double broad = _noise.Noise(x / 9.5, y / 9.5, z / 9.5), stands;
        double broken = Facet(x, y, z, 3.8f) + 0.42 * Facet(x + 31, y, z, 1.9f), big = Math.Clamp(p.Height / 7, 0.7, 1.6);
        if (p.BowlRadius > 0) stands = 0.32 + 0.35 * Math.Max(broad, -0.4) + 0.35 * broken;
        else
        {
            stands = big * (0.62 + 0.35 * broad + 0.75 * broken);
            // A brow over the way in, heavier to one side.
            double a = (x - p.Half * 0.35 * Lopsided) / (p.Half * 1.7), b = (y - p.Height - 0.8) / (p.Height * 0.5 + 0.6);
            stands += (0.45 + 0.17 * Math.Min(p.Height, 9)) * Math.Exp(-a * a - b * b) * (1 + 0.6 * broken);
        }
        stands = Math.Max(stands, Mix(0.30, 0.10, Geo.Smooth(1.1, 2.6, off)));
        // Where one walks in the threshold is flush with the ground.
        double way = Geo.Smooth(1.0, -2.0, z) * Geo.Smooth(p.Half * 2.4 + 1, p.Half * 1.1, Math.Abs(x)) * Geo.Smooth(1.8, 0.6, y);
        // Or the ground itself, where it need not be cut.
        stands = Mix(stands, Mix(-0.35, 0.10 + 0.06 * broken, Geo.Smooth(0.0, 0.12, top)), way);
        // The rim wanders, or the whole would be a round plug. It does so by direction only: that way it
        // has neither arms nor islands.
        double one = 1 / Math.Max(r * p.Collar, 0.1), dx = x * one, dy = (y - Middle) * one, dz = (z - p.CollarAt) * one;
        double rim = r * (1.02 + 0.18 * _noise.Noise(dx * 1.2 + 40, dy * 1.2, dz * 1.2) + 0.07 * _noise.Noise(dx * 3.4 + 80, dy * 3.4, dz * 3.4)) + 0.07 * broken + 0.05 * broad;
        return (float)Mix(stands, -3.4, Math.Max(Geo.Smooth(0.58, 0.95, rim), Geo.Smooth(0.86, 0.98, r)));
    }

    /// <summary>
    /// Stone broken into blocks: every block a flat face of its own slant and its own depth, about -0.5 to
    /// 0.5 before it is scaled. Rounded noise makes rock that looks poured.
    /// </summary>
    private float Facet(float x, float y, float z, float size)
    {
        (x, y, z) = (x / size, y / (size * 0.72f), z / size);
        int cx = (int)MathF.Floor(x), cy = (int)MathF.Floor(y), cz = (int)MathF.Floor(z);
        float nearest = float.MaxValue, value = 0;
        for (int k = cz - 1; k <= cz + 1; k++)
            for (int j = cy - 1; j <= cy + 1; j++)
                for (int i = cx - 1; i <= cx + 1; i++)
                {
                    ulong h = unchecked(((ulong)(uint)i * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)j * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)(uint)k * 0x165667B19E3779F9UL) ^ (ulong)_plan.Seed);
                    h = unchecked((h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL);
                    h = unchecked((h ^ (h >> 27)) * 0x94D049BB133111EBUL);
                    h ^= h >> 31;
                    float dx = x - i - (h & 255) / 255f, dy = y - j - ((h >> 8) & 255) / 255f, dz = z - k - ((h >> 16) & 255) / 255f;
                    float d = dx * dx + dy * dy + dz * dz;
                    if (d >= nearest) continue;
                    nearest = d;
                    value = 0.62f * (((h >> 24) & 255) / 127.5f - 1) * dx + 0.62f * (((h >> 32) & 255) / 127.5f - 1) * dy + 0.62f * (((h >> 40) & 255) / 127.5f - 1) * dz
                          + 0.55f * (((h >> 48) & 255) / 255f - 0.5f);
                }
        return value;
    }

    private double Lopsided => (_plan.Seed & 1) == 0 ? 1 : -1;

    private float Bump(float x, float z)
    {
        double strength = _plan.Kind == CaveKind.LavaTube ? 0.10 : 0.26;
        return (float)(strength * (_noise.Noise(x / 2.7, 11.3, z / 2.7) + 0.45 * _noise.Noise(x / 1.0, 57.1, z / 1.0)));
    }

    /// <summary>Distance to the walls from inside the cave, negative within.</summary>
    private float Hollow(float x, float y, float z, in Column way, float bump)
    {
        CavePlan p = _plan;
        float floor = way.Floor + bump * (float)Geo.Smooth(p.CutFrom - 1, p.CutFrom + 4, way.Along), scale = way.Half;
        float d = way.Near || p.BowlRadius > 0
            ? Vault(way.Aside, y - floor, way.Half, way.Height, Taper)
            : 4;
        foreach (Hall h in p.Halls)
        {
            float dx = x - (float)h.X, dz = z - (float)h.Z, across = MathF.Sqrt(dx * dx + dz * dz);
            // The radius on this side, so that the egg can be treated as round.
            float radius = across > 0.01f ? across / MathF.Sqrt(Square(dx / (float)h.RadiusX) + Square(dz / (float)h.RadiusZ)) : (float)h.RadiusX;
            float v = Vault(across, y - (float)h.Floor - bump * 1.4f, radius, (float)h.Height, 0);
            if (v < d) scale = radius;
            d = SmoothMin(d, v, 1.4f);
        }
        foreach (Pool pool in p.Pools)
        {
            if (pool.Radius <= 0) continue;
            float r = (float)(Square(x - (float)pool.X) + Square(z - (float)pool.Z)) / (float)(pool.Radius * pool.Radius);
            if (r < 1 && y < pool.Level + 0.6) d = Math.Min(d, Math.Max((float)pool.Level + 0.25f - 1.5f * (1 - r) - y, y - (float)pool.Level - 0.6f));
        }
        if (Math.Abs(d) < 3.2f)
        {
            // The walls are rough, the floor only uneven, and the part that the ground is cut to fit keeps its shape.
            float up = (float)Geo.Smooth(0.15, 1.5, y - floor), calm = 1 - 0.55f * (float)(Geo.Smooth(p.CutTo + 3, p.CutTo, way.Along));
            float strength = Math.Min(1, scale / 2.6f) * calm * up;
            if (p.Kind == CaveKind.LavaTube)
            {
                d += strength * (0.16f * (float)_noise.Noise(x / 6, y / 4, z / 6) + 0.05f * (float)_noise.Noise(x / 1.6, y / 1.2, z / 1.6));
                // The stream stood at one level for a while and left a shelf along both walls.
                float shelf = (y - floor) / way.Height;
                d += 0.32f * calm * (float)(Geo.Smooth(0.16, 0.24, shelf) * Geo.Smooth(0.36, 0.27, shelf));
            }
            else
            {
                bool worn = p.Kind is CaveKind.Limestone or CaveKind.Sinkhole;
                float n = 0.75f * (float)_noise.Noise(x / 5.4, y / 4.1, z / 5.4) + (worn ? 0.42f : 0.14f) * (float)_noise.Noise(x / 2.2 + 9, y / 1.7, z / 2.2)
                        + (worn ? 0.35f : 0.95f) * Facet(x, y, z, 3.1f) + (worn ? 0.10f : 0.40f) * Facet(x + 17, y, z, 1.5f);
                if (p.Kind != CaveKind.Hillside)
                {
                    // Beds of harder and softer stone.
                    float bed = y * 0.85f + 0.8f * (float)_noise.Noise(x / 14, 3.3, z / 14);
                    bed -= MathF.Floor(bed);
                    n += 0.34f * (bed < 0.7f ? bed / 0.7f : (1 - bed) / 0.3f) - 0.17f;
                }
                d += strength * n;
            }
        }
        if (p.BowlRadius > 0)
        {
            float bx = x, by = y - 0.8f, bz = z - (float)p.BowlAt, r = (float)p.BowlRadius, deep = (float)p.BowlDepth + 0.8f;
            float k0 = MathF.Sqrt((bx * bx + bz * bz) / (r * r) + by * by / (deep * deep));
            float k1 = MathF.Sqrt((bx * bx + bz * bz) / (r * r * r * r) + by * by / (deep * deep * deep * deep));
            float bowl = k1 > 1e-4f ? k0 * (k0 - 1) / k1 : -deep;
            d = SmoothMin(d, bowl + 0.3f * (float)_noise.Noise(x / 2.4, y / 1.6, z / 2.4) * (float)Geo.Smooth(-1, 1.5, by + deep), 0.8f);
        }
        return d;
    }

    /// <summary>How much narrower the passage is at its top than an arch would be: clefts are, tubes are not.</summary>
    private float Taper => TaperOf(_plan.Kind);

    public static float TaperOf(CaveKind kind) => kind switch { CaveKind.Hillside => 0.5f, CaveKind.Gorge => 0.4f, CaveKind.SeaCave => 0.3f, CaveKind.LavaTube => 0, _ => 0.15f };

    /// <summary>Half an ellipse standing on a floor.</summary>
    private static float Vault(float aside, float up, float half, float height, float taper)
    {
        float v = Math.Max(up, 0);
        half *= 1 - taper * Math.Min(v / height, 1);
        float a = aside / half, b = v / height, k = MathF.Sqrt(a * a + b * b);
        float slope = MathF.Sqrt(Square(a / half) + Square(b / height));
        float d = slope > 1e-5f ? k * (k - 1) / slope : -Math.Min(half, height);
        return SmoothMax(Math.Max(d, -Math.Min(half, height)), -up, 0.55f);
    }

    /// <summary>The place along the way in that a point of the plan belongs to.</summary>
    private Column Nearest(float x, float z)
    {
        Station[] way = _plan.Way;
        double best = double.MaxValue;
        int at = 0;
        double part = 0;
        for (int i = 0; i + 1 < way.Length; i++)
        {
            double ax = way[i].X, az = way[i].Z, bx = way[i + 1].X - ax, bz = way[i + 1].Z - az;
            double raw = ((x - ax) * bx + (z - az) * bz) / (bx * bx + bz * bz), t = Math.Clamp(raw, 0, 1);
            double dx = x - ax - bx * t, dz = z - az - bz * t, d = dx * dx + dz * dz;
            if (d < best) (best, at, part) = (d, i, t);
        }
        Station a = way[at], b = way[at + 1];
        double far = Math.Sqrt(best), half = Mix(a.Half, b.Half, part);
        return new Column((float)far, (float)Mix(a.Floor, b.Floor, part), (float)half, (float)Mix(a.Height, b.Height, part),
                          (float)Mix(a.Along, b.Along, part), far < half + 4);
    }

    /// <summary>How far along the way in a point is, and how far to the side of its middle, metres.</summary>
    public (float Along, float Aside) Beside(float x, float z)
    {
        Column c = Nearest(x, z);
        return (c.Along, c.Aside);
    }

    private static float Square(float v) => v * v;
    private static float Mix(float a, float b, float t) => a + (b - a) * t;
    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    private static float SmoothMin(float a, float b, float k)
    {
        float h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return Math.Min(a, b) - h * h * k * 0.25f;
    }

    private static float SmoothMax(float a, float b, float k) => -SmoothMin(-a, -b, k);
}
