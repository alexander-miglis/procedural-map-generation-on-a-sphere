using System.Runtime.InteropServices;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

public enum CaveStuff : sbyte { Rock, Dripstone, Block }

/// <summary>A corner of a cave's mesh. The shader reads it as it lies in memory.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct CaveVertex
{
    /// <summary>Metres on the cave's axes: right, up, in.</summary>
    public float X, Y, Z;
    public sbyte Nx, Ny, Nz, Stuff;
    /// <summary>Square roots, so that the dark keeps its steps: open sky seen, light off other rock; then how wet, and how much the vertex goes with the drawn ground.</summary>
    public byte Sky, Bounce, Wet, Follow;
    /// <summary>Height of the ground this was built on, right above or below.</summary>
    public float Ground;
    /// <summary>Metres in from the mouth.</summary>
    public float Along;
    /// <summary>1 in the open air outside, 0 under the roof.</summary>
    public float Outside;

    public const int Size = 32;
}

/// <summary>What a cave is drawn from and walked in: rock, dripstone, fallen blocks and water, with the daylight that reaches them worked out.</summary>
public sealed class CaveMesh
{
    public required Cave Cave { get; init; }
    public required CaveSolid Solid { get; init; }
    public required CaveVertex[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    public required CaveVertex[] Water { get; init; }
    public required uint[] WaterIndices { get; init; }

    public static CaveMesh Build(Cave cave)
    {
        var solid = new CaveSolid(cave.Plan);
        var made = new Maker(cave.Plan, solid);
        made.Skin();
        int skin = made.Indices.Count;
        if (cave.Plan.Kind is CaveKind.Limestone or CaveKind.Sinkhole) made.Dripstone();
        made.Blocks();
        made.Turn(skin);
        made.Pools();
        made.Light();
        made.Settle();
        solid.Compact();
        return new CaveMesh
        {
            Cave = cave, Solid = solid,
            Vertices = made.Vertices.ToArray(), Indices = made.Indices.ToArray(),
            Water = made.Water.ToArray(), WaterIndices = made.WaterIndices.ToArray()
        };
    }

    private sealed class Maker(CavePlan plan, CaveSolid solid)
    {
        public readonly List<CaveVertex> Vertices = new(), Water = new();
        public readonly List<uint> Indices = new(), WaterIndices = new();
        private readonly Rng _rng = new(plan.Seed ^ 0x5CA1AB1E);

        // ------------------------------------------------------------ the rock itself

        /// <summary>The surface of the solid, a vertex to each cell it runs through (naive surface nets).</summary>
        public void Skin()
        {
            int nx = solid.Nx, ny = solid.Ny, nz = solid.Nz;
            const float cell = CaveSolid.Cell;
            var before = new int[nx * ny];
            var here = new int[nx * ny];
            Array.Fill(before, -1);
            Span<float> d = stackalloc float[8];
            for (int k = 0; k < nz - 1; k++)
            {
                Array.Fill(here, -1);
                for (int j = 0; j < ny - 1; j++)
                    for (int i = 0; i < nx - 1; i++)
                    {
                        int inside = 0;
                        bool known = true;
                        for (int c = 0; c < 8; c++)
                        {
                            d[c] = solid.At(i + (c & 1), j + ((c >> 1) & 1), k + (c >> 2));
                            if (d[c] > 0) inside++;
                            known &= d[c] > CaveSolid.Unknown;
                        }
                        if (inside is 0 or 8 || !known) continue;
                        float px = 0, py = 0, pz = 0;
                        int crossings = 0;
                        for (int a = 0; a < 8; a++)
                            for (int axis = 1; axis < 8; axis <<= 1)
                            {
                                int b = a | axis;
                                if (b == a || d[a] > 0 == d[b] > 0) continue;
                                float t = d[a] / (d[a] - d[b]);
                                px += (a & 1) + (axis == 1 ? t : 0);
                                py += ((a >> 1) & 1) + (axis == 2 ? t : 0);
                                pz += (a >> 2) + (axis == 4 ? t : 0);
                                crossings++;
                            }
                        float x = solid.X0 + (i + px / crossings) * cell, y = solid.Y0 + (j + py / crossings) * cell, z = solid.Z0 + (k + pz / crossings) * cell;
                        here[j * nx + i] = Vertices.Count;
                        Vertices.Add(Corner(x, y, z, solid.Slope(x, y, z), CaveStuff.Rock));
                    }

                for (int j = 0; j < ny - 1; j++)
                    for (int i = 0; i < nx - 1; i++)
                    {
                        float o = solid.At(i, j, k);
                        if (o <= CaveSolid.Unknown) continue;
                        if (j > 0 && k > 0 && Crosses(o, solid.At(i + 1, j, k)))
                            Quad(before[(j - 1) * nx + i], before[j * nx + i], here[j * nx + i], here[(j - 1) * nx + i], o > 0);
                        if (i > 0 && k > 0 && Crosses(o, solid.At(i, j + 1, k)))
                            Quad(before[j * nx + i - 1], before[j * nx + i], here[j * nx + i], here[j * nx + i - 1], o <= 0);
                        if (i > 0 && j > 0 && Crosses(o, solid.At(i, j, k + 1)))
                            Quad(here[(j - 1) * nx + i - 1], here[(j - 1) * nx + i], here[j * nx + i], here[j * nx + i - 1], o > 0);
                    }
                (before, here) = (here, before);
            }
        }

        private static bool Crosses(float a, float b) => b > CaveSolid.Unknown && a > 0 != b > 0;

        /// <param name="kept">Whether the corners already go round as they should, seen from the air.</param>
        private void Quad(int a, int b, int c, int d, bool kept)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            if (!kept) (a, d, b, c) = (d, a, c, b);
            float Far(int p, int q)
            {
                CaveVertex u = Vertices[p], v = Vertices[q];
                return (u.X - v.X) * (u.X - v.X) + (u.Y - v.Y) * (u.Y - v.Y) + (u.Z - v.Z) * (u.Z - v.Z);
            }
            if (Far(a, c) < Far(b, d)) Indices.AddRange(new[] { (uint)a, (uint)b, (uint)c, (uint)a, (uint)c, (uint)d });
            else Indices.AddRange(new[] { (uint)a, (uint)b, (uint)d, (uint)b, (uint)c, (uint)d });
        }

        /// <summary>
        /// Turns the triangles from one index on so that all of them are the same way round seen from the
        /// air, as the skin is by the way it is made. What faces away is then never drawn.
        /// </summary>
        public void Turn(int from)
        {
            for (int i = from; i < Indices.Count; i += 3)
            {
                CaveVertex a = Vertices[(int)Indices[i]], b = Vertices[(int)Indices[i + 1]], c = Vertices[(int)Indices[i + 2]];
                Vec3 round = new Vec3(b.X - a.X, b.Y - a.Y, b.Z - a.Z).Cross(new Vec3(c.X - a.X, c.Y - a.Y, c.Z - a.Z));
                // The cave's axes are left-handed.
                if (round.Dot(new Vec3(a.Nx + b.Nx + c.Nx, a.Ny + b.Ny + c.Ny, a.Nz + b.Nz + c.Nz)) > 0) (Indices[i + 1], Indices[i + 2]) = (Indices[i + 2], Indices[i + 1]);
            }
        }

        private static CaveVertex Corner(float x, float y, float z, (float X, float Y, float Z) n, CaveStuff stuff) => new()
        {
            X = x, Y = y, Z = z, Nx = (sbyte)(n.X * 127), Ny = (sbyte)(n.Y * 127), Nz = (sbyte)(n.Z * 127), Stuff = (sbyte)stuff
        };

        // ------------------------------------------------------------ dripstone

        public void Dripstone()
        {
            foreach (Hall h in plan.Halls)
            {
                int count = (int)(h.RadiusX * h.RadiusZ * 0.42);
                for (int i = 0; i < count; i++)
                {
                    // Water comes through along cracks, so they hang in rows and bunches.
                    double a = _rng.Range(0, 2 * Math.PI), r = Math.Sqrt(_rng.NextDouble()) * 0.95, x = h.X + Math.Cos(a) * r * h.RadiusX, z = h.Z + Math.Sin(a) * r * h.RadiusZ;
                    double along = _rng.Range(0, Math.PI), bunch = _rng.Range(0.3, 1.35);
                    for (int k = 1 + (int)(_rng.NextDouble() * 7); k > 0; k--)
                    {
                        double t = _rng.Range(-1.6, 1.6);
                        Drip((float)(x + Math.Cos(along) * t + _rng.Range(-0.2, 0.2)), (float)(h.Floor + 1.4), (float)(z + Math.Sin(along) * t + _rng.Range(-0.2, 0.2)), bunch);
                    }
                }
            }
            for (int i = (int)(plan.CutTo + 12); i < plan.Way.Length; i++)
            {
                if (_rng.NextDouble() > 0.75) continue;
                Station s = plan.Way[i];
                // In clusters along the same crack.
                double x = s.X + _rng.Range(-1, 1) * s.Half, z = s.Z + _rng.Range(-1, 1) * s.Half;
                for (int k = 1 + (int)(_rng.NextDouble() * 4); k > 0; k--)
                    Drip((float)(x + _rng.Range(-0.8, 0.8)), (float)(s.Floor + 1.2), (float)(z + _rng.Range(-0.8, 0.8)), 0.8);
            }
        }

        private void Drip(float x, float y, float z, double scale)
        {
            if (!(solid.Air(x, y, z) > 0.15f) || solid.RoofOver(x, y, z) is not { } roof || solid.FloorUnder(x, y, z) is not { } floor) return;
            float gap = roof - floor;
            bool clear = solid.Beside(x, z).Aside > 1.5f;
            double size = Math.Pow(_rng.NextDouble(), 2.2) * scale;
            float length = (float)Math.Min(0.3 + 3.6 * size, gap * 0.62), radius = 0.03f + (float)_rng.Range(0.045, 0.10) * length;
            if (clear && gap > 1.4f && solid.Beside(x, z).Along > plan.CutTo + 16 && (gap < 2.6f ? _rng.NextDouble() < 0.3 : _rng.NextDouble() < 0.028 * scale))
            {
                Spike(x, z, floor - 0.25f, roof + 0.3f, 0.13f + 0.055f * gap, true);
                return;
            }
            if (!clear && gap - length < 2.5f) length = gap - 2.5f;
            if (length < 0.25f) return;
            Spike(x, z, roof + 0.3f, roof - length, radius, false);
            if (!clear || _rng.NextDouble() < 0.35) return;
            float up = (float)Math.Min(length * _rng.Range(0.25, 0.75), gap - length - 0.15);
            if (up > 0.15f) Spike(x + (float)_rng.Range(-0.05, 0.05), z + (float)_rng.Range(-0.05, 0.05), floor - 0.25f, floor + up, radius * 1.55f + 0.03f, false);
        }

        /// <summary>A cone of dripstone from its root to its tip, or a pillar thinnest in the middle.</summary>
        private void Spike(float x, float z, float from, float to, float radius, bool pillar)
        {
            const int around = 9;
            int rings = pillar ? 16 : 7 + (int)Math.Min(6, Math.Abs(to - from) * 2);
            double phase = _rng.Range(0, 6.28), lobes = _rng.Range(2, 5);
            float leanX = (float)_rng.Range(-0.03, 0.03) * (to - from), leanZ = (float)_rng.Range(-0.03, 0.03) * (to - from);
            // Grown in fits and starts, so it swells and narrows on its way.
            float pace = (float)_rng.Range(0.6, 1.5) * Math.Abs(to - from) + 1.5f;
            float Swell(float t) => 1 + 0.10f * MathF.Sin(t * pace * 2.1f + (float)phase) + 0.08f * MathF.Sin(t * pace * 5.3f + 2.3f * (float)phase);
            float Thick(float t) => radius * ((pillar ? 0.60f + 0.85f * MathF.Pow(Math.Abs(2 * t - 1), 2.6f) : MathF.Pow(1 - t, 0.72f)) * Swell(t) + 0.02f);
            uint first = (uint)Vertices.Count;
            float wayUp = Math.Sign(to - from);
            for (int k = 0; k <= rings; k++)
            {
                float t = k / (float)rings, r = Thick(t), y = from + (to - from) * t;
                float slope = (Thick(Math.Min(t + 0.05f, 1)) - Thick(Math.Max(t - 0.05f, 0))) / (0.1f * Math.Abs(to - from));
                for (int i = 0; i < around; i++)
                {
                    double a = i * 2 * Math.PI / around;
                    float q = r * (1 + 0.13f * (float)Math.Sin(a * lobes + phase)), cx = (float)Math.Cos(a), cz = (float)Math.Sin(a);
                    float n = 1 / MathF.Sqrt(1 + slope * slope);
                    Vertices.Add(Corner(x + leanX * t + cx * q, y, z + leanZ * t + cz * q, (cx * n, -slope * wayUp * n, cz * n), CaveStuff.Dripstone));
                }
            }
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < around; i++)
                {
                    uint a = first + (uint)(k * around + i), b = first + (uint)(k * around + (i + 1) % around);
                    Indices.AddRange(new[] { a, b, b + around, a, b + around, a + around });
                }
        }

        // ------------------------------------------------------------ fallen blocks

        public void Blocks()
        {
            float half = (float)plan.Half;
            int count = plan.Kind switch { CaveKind.LavaTube => 18, CaveKind.Sinkhole => 14, _ => 34 };
            for (int i = 0; i < count; i++)
            {
                double size = 0.22 + 1.15 * Math.Pow(_rng.NextDouble(), 2.4);
                float side = _rng.NextDouble() < 0.5 ? -1 : 1, x, z;
                if (plan.BowlRadius > 0)
                {
                    double a = _rng.Range(0, 2 * Math.PI), r = plan.BowlRadius * _rng.Range(0.25, 0.9);
                    (x, z) = ((float)(Math.Cos(a) * r), (float)(plan.BowlAt + Math.Sin(a) * r));
                    size *= 0.8;
                    if (Math.Abs(x) < half * 0.5 + size) continue;
                }
                else
                {
                    x = side * (float)(half * 0.62 + size + Math.Pow(_rng.NextDouble(), 1.5) * (half * 0.8 + 3));
                    z = (float)_rng.Range(-6.5, 2.5);
                    // The biggest have rolled a little way down the slope.
                    if (size > 0.8) z -= (float)_rng.Range(0, 3);
                }
                float? lies = Math.Sqrt(x * x + (z - plan.CollarAt) * (z - plan.CollarAt)) < plan.Collar * 0.6
                    ? solid.FloorUnder(x, (float)Math.Max(plan.Ground.At(x, z), -plan.BowlDepth) + 2.6f, z) : (float)plan.Ground.At(x, z);
                if (lies is { } y && y > -9) Block(x, y, z, (float)size);
            }
            double litter = plan.Kind switch { CaveKind.LavaTube => 0.10, CaveKind.SeaCave => 0.35, CaveKind.Hillside => 0.35, _ => 0.22 };
            for (int i = (int)(plan.CutTo + 2); i < plan.Way.Length; i++)
            {
                if (_rng.NextDouble() > litter) continue;
                Station s = plan.Way[i];
                double size = 0.15 + 0.6 * Math.Pow(_rng.NextDouble(), 2), a = _rng.Range(0, 2 * Math.PI);
                Drop(s.X + Math.Cos(a) * s.Half * 0.9, s.Floor + 1.2, s.Z + Math.Sin(a) * s.Half * 0.9, size);
            }
            foreach (Hall h in plan.Halls)
                for (int i = (int)(h.RadiusX * h.RadiusZ * (plan.Kind == CaveKind.LavaTube ? 0.05 : 0.14)); i > 0; i--)
                {
                    double a = _rng.Range(0, 2 * Math.PI), r = Math.Sqrt(_rng.Range(0.12, 0.95));
                    Drop(h.X + Math.Cos(a) * r * h.RadiusX, h.Floor + 1.4, h.Z + Math.Sin(a) * r * h.RadiusZ, 0.18 + 1.0 * Math.Pow(_rng.NextDouble(), 2.6));
                }
        }

        private void Drop(double x, double y, double z, double size)
        {
            if (solid.Beside((float)x, (float)z).Aside < 0.9 + size || !(solid.Air((float)x, (float)y, (float)z) > 0.1f)) return;
            if (solid.FloorUnder((float)x, (float)y, (float)z) is { } floor) Block((float)x, floor, (float)z, (float)size);
        }

        /// <summary>A lump of rock broken off along a few planes. Size is about half its width.</summary>
        private void Block(float x, float y, float z, float size)
        {
            Span<(Vec3 N, double D)> cuts = stackalloc (Vec3, double)[11];
            var turn = new Vec3(_rng.Range(-1, 1), _rng.Range(-1, 1), _rng.Range(-1, 1)).Normalized();
            Vec3 side = turn.Cross(Math.Abs(turn.Y) < 0.8 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0)).Normalized(), third = turn.Cross(side);
            for (int i = 0; i < cuts.Length; i++)
            {
                Vec3 n = i < 6 ? (i / 2 == 0 ? turn : i / 2 == 1 ? side : third) * (i % 2 == 0 ? 1 : -1) : Vec3.Zero;
                double lean = i < 6 ? 0.34 : 1;
                n = (n + new Vec3(_rng.Range(-1, 1), _rng.Range(-1, 1), _rng.Range(-1, 1)) * lean).Normalized();
                cuts[i] = (n, size * (i < 2 ? _rng.Range(0.5, 0.8) : i < 6 ? _rng.Range(0.7, 1.1) : _rng.Range(0.8, 1.1)));
            }
            double lift = size * 0.30;
            var face = new List<Vec3>();
            var kept = new List<Vec3>();
            for (int i = 0; i < cuts.Length; i++)
            {
                // Each face is its plane, trimmed by all the others.
                var (n, d) = cuts[i];
                Vec3 u = n.Cross(Math.Abs(n.Y) < 0.8 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0)).Normalized(), v = n.Cross(u);
                face.Clear();
                foreach (var (cu, cv) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) face.Add(n * d + (u * cu + v * cv) * (size * 4));
                for (int k = 0; k < cuts.Length && face.Count > 2; k++)
                {
                    if (k == i) continue;
                    kept.Clear();
                    for (int e = 0; e < face.Count; e++)
                    {
                        Vec3 p = face[e], q = face[(e + 1) % face.Count];
                        double a = p.Dot(cuts[k].N) - cuts[k].D, b = q.Dot(cuts[k].N) - cuts[k].D;
                        if (a <= 0) kept.Add(p);
                        if (a < 0 != b < 0 && Math.Abs(a - b) > 1e-9) kept.Add(p + (q - p) * (a / (a - b)));
                    }
                    (face, kept) = (kept, face);
                }
                if (face.Count < 3) continue;
                uint first = (uint)Vertices.Count;
                foreach (Vec3 p in face)
                    Vertices.Add(Corner(x + (float)p.X, y + (float)(lift + p.Y), z + (float)p.Z, ((float)n.X, (float)n.Y, (float)n.Z), CaveStuff.Block));
                for (uint e = 2; e < face.Count; e++) Indices.AddRange(new[] { first, first + e - 1, first + e });
            }
        }

        // ------------------------------------------------------------ water

        public void Pools()
        {
            foreach (Pool pool in plan.Pools)
            {
                double step = pool.Radius > 0 ? 0.5 : 1;
                double x0 = pool.Radius > 0 ? pool.X - pool.Radius - 1 : solid.X0, x1 = pool.Radius > 0 ? pool.X + pool.Radius + 1 : solid.X0 + solid.Nx * CaveSolid.Cell;
                double z0 = pool.Radius > 0 ? pool.Z - pool.Radius - 1 : -3, z1 = pool.Radius > 0 ? pool.Z + pool.Radius + 1 : solid.Z0 + solid.Nz * CaveSolid.Cell;
                int across = (int)((x1 - x0) / step) + 1, deep = (int)((z1 - z0) / step) + 1;
                float y = (float)pool.Level;
                var index = new int[(across + 1) * (deep + 1)];
                Array.Fill(index, -1);
                int Corner1(int i, int j)
                {
                    ref int at = ref index[j * (across + 1) + i];
                    if (at >= 0) return at;
                    at = Water.Count;
                    Water.Add(Corner((float)(x0 + i * step), y, (float)(z0 + j * step), (0, 1, 0), CaveStuff.Rock));
                    return at;
                }
                bool Wet(int i, int j)
                {
                    float x = (float)(x0 + i * step), z = (float)(z0 + j * step);
                    // The mouth stands open to the sea and has no known samples outside it.
                    return solid.Air(x, y + 0.05f, z) is > -0.75f and < 90;
                }
                for (int j = 0; j < deep; j++)
                    for (int i = 0; i < across; i++)
                    {
                        if (!(Wet(i, j) || Wet(i + 1, j) || Wet(i, j + 1) || Wet(i + 1, j + 1))) continue;
                        uint a = (uint)Corner1(i, j), b = (uint)Corner1(i + 1, j), c = (uint)Corner1(i + 1, j + 1), d = (uint)Corner1(i, j + 1);
                        WaterIndices.AddRange(new[] { a, b, c, a, c, d });
                    }
            }
        }

        // ------------------------------------------------------------ daylight

        private const int Rays = 40;

        /// <summary>
        /// How much of the sky each corner sees, and how much light reaches it off the other walls.
        /// The second is what makes a passage go dark gradually round a bend and not at a line.
        /// </summary>
        public void Light()
        {
            Vec3[] fan = Enumerable.Range(0, Rays).Select(i =>
            {
                // Evenly over a hemisphere, weighted by the cosine.
                double r = Math.Sqrt((i + 0.5) / Rays), a = i * 2.399963;
                return new Vec3(r * Math.Cos(a), r * Math.Sin(a), Math.Sqrt(1 - r * r));
            }).ToArray();
            int count = Vertices.Count, all = count + Water.Count;
            var sky = new float[all];
            var hits = new int[all * Rays];
            var light = CollectionsMarshal.AsSpan(Vertices).ToArray().Concat(Water).ToArray();
            const float cell = 1.5f;
            int gx = (int)(solid.Nx * CaveSolid.Cell / cell) + 2, gy = (int)(solid.Ny * CaveSolid.Cell / cell) + 2, gz = (int)(solid.Nz * CaveSolid.Cell / cell) + 2;
            int Cell(float x, float y, float z)
            {
                int i = (int)((x - solid.X0) / cell), j = (int)((y - solid.Y0) / cell), k = (int)((z - solid.Z0) / cell);
                return i < 0 || j < 0 || k < 0 || i >= gx || j >= gy || k >= gz ? -1 : (k * gy + j) * gx + i;
            }
            Parallel.For(0, all, v =>
            {
                CaveVertex c = light[v];
                var n = new Vec3(c.Nx, c.Ny, c.Nz).Normalized();
                Vec3 side = n.Cross(Math.Abs(n.Y) < 0.8 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0)).Normalized(), third = n.Cross(side);
                // Each corner's fan is turned its own way, or the pattern of the rays shows on the walls.
                double spin = Geo.Hash(v, 5) * 2 * Math.PI, cs = Math.Cos(spin), sn = Math.Sin(spin);
                float seen = 0;
                for (int i = 0; i < Rays; i++)
                {
                    Vec3 f = fan[i], dir = side * (f.X * cs - f.Y * sn) + third * (f.X * sn + f.Y * cs) + n * f.Z;
                    float t = 0.1f;
                    hits[v * Rays + i] = -1;
                    for (int s = 0; s < 60; s++)
                    {
                        float x = c.X + (float)(n.X * 0.22 + dir.X * t), y = c.Y + (float)(n.Y * 0.22 + dir.Y * t), z = c.Z + (float)(n.Z * 0.22 + dir.Z * t);
                        float air = solid.Air(x, y, z);
                        if (air < -5)
                        {
                            // Out in the open: the sky, or ground lit by it.
                            seen += dir.Y > 0.02 ? 1 : 0.22f;
                            break;
                        }
                        if (air < 0.02f && t > 0.3f) { hits[v * Rays + i] = Cell(x, y, z); break; }
                        t += Math.Max(air * 0.9f, 0.18f);
                    }
                }
                sky[v] = seen / Rays;
            });

            // Light handed on from wall to wall, a patch of a metre and a half at a time.
            var sum = new float[gx * gy * gz];
            var share = new int[gx * gy * gz];
            var bounce = new float[all];
            float gives = plan.Kind switch { CaveKind.LavaTube => 0.22f, CaveKind.Limestone or CaveKind.Sinkhole => 0.50f, _ => 0.36f };
            for (int round = 0; round < 7; round++)
            {
                Array.Clear(sum);
                Array.Clear(share);
                for (int v = 0; v < count; v++)
                {
                    int at = Cell(light[v].X, light[v].Y, light[v].Z);
                    if (at < 0) continue;
                    sum[at] += sky[v] + bounce[v];
                    share[at]++;
                }
                Parallel.For(0, all, v =>
                {
                    float got = 0;
                    for (int i = 0; i < Rays; i++)
                    {
                        int at = hits[v * Rays + i];
                        if (at >= 0 && share[at] > 0) got += sum[at] / share[at];
                    }
                    bounce[v] = got / Rays * gives;
                });
            }
            Array.Clear(sum);
            Array.Clear(share);
            // The corners see it through forty rays each, which is grainy. Neighbours share.
            var smooth = new float[all];
            for (int pass = 0; pass < 3; pass++)
            {
                var add = new float[count];
                var skies = new float[count];
                var with = new int[count];
                for (int i = 0; i < Indices.Count; i += 3)
                {
                    int a = (int)Indices[i], b = (int)Indices[i + 1], c = (int)Indices[i + 2];
                    float s = bounce[a] + bounce[b] + bounce[c], q = sky[a] + sky[b] + sky[c];
                    foreach (int v in (ReadOnlySpan<int>)[a, b, c]) { add[v] += s; skies[v] += q; with[v] += 3; }
                }
                for (int v = 0; v < count; v++) if (with[v] > 0) (bounce[v], sky[v]) = (add[v] / with[v], skies[v] / with[v]);
            }
            for (int v = 0; v < all; v++)
            {
                CaveVertex c = v < count ? Vertices[v] : Water[v - count];
                c.Sky = (byte)Math.Clamp(MathF.Sqrt(sky[v]) * 255, 0, 255);
                c.Bounce = (byte)Math.Clamp(MathF.Sqrt(bounce[v]) * 255, 0, 255);
                if (v < count) Vertices[v] = c; else Water[v - count] = c;
            }
        }

        // ------------------------------------------------------------ the rest

        /// <summary>What each corner has to know about where it is.</summary>
        public void Settle()
        {
            void Know(List<CaveVertex> list, bool water)
            {
                Span<CaveVertex> all = CollectionsMarshal.AsSpan(list);
                for (int i = 0; i < all.Length; i++)
                {
                    ref CaveVertex c = ref all[i];
                    var (along, aside) = solid.Beside(c.X, c.Z);
                    c.Along = along + Math.Max(0, 0.3f * (aside - (float)plan.Half));
                    c.Ground = (float)plan.Ground.At(c.X, c.Z);
                    double near = Math.Sqrt(c.X * c.X + (c.Z - plan.CollarAt) * (c.Z - plan.CollarAt)) / plan.Collar;
                    // Far off the drawn ground is coarser than this was built for. What shows of the cave out
                    // of doors goes along with it, and that fades out inside.
                    double follow = water ? 0 : Math.Max(Geo.Smooth(1.6, 1.0, near), 0) * Geo.Smooth(plan.CutTo + 11, plan.CutTo + 2, along);
                    if (c.Y > c.Ground - 1.5 && !water) follow = 1;
                    // On a cliff a step to the side is a leap in height, and says nothing about the ground.
                    follow *= Geo.Smooth(2.6, 1.3, plan.Ground.Steepness(c.X, c.Z));
                    c.Outside = (float)Geo.Smooth(-2.2, -0.7, c.Y - c.Ground);
                    c.Follow = (byte)(follow * 255);
                    double wet = 0;
                    foreach (Pool p in plan.Pools)
                        wet = Math.Max(wet, p.Radius > 0 ? Geo.Smooth(p.Radius + 2.5, p.Radius, Math.Sqrt((c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z))) * Geo.Smooth(1.2, 0.1, c.Y - p.Level)
                                                         : Geo.Smooth(2.6, 0.5, c.Y - p.Level));
                    c.Wet = (byte)(wet * 255);
                }
            }
            Know(Vertices, false);
            Know(Water, true);
        }
    }
}
