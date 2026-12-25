using System.Buffers;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Nature;

/// <summary>One plant or stone, packed as the graphics card reads it.</summary>
public struct Sown
{
    /// <summary>Place in the tile: east and north, 16 bits each, over its whole width.</summary>
    public uint At;
    /// <summary>Model, turn, and size in 1/512 m.</summary>
    public uint Shape;
    /// <summary>Shade, hue, how far it leans, and a number of its own.</summary>
    public uint Look;
    /// <summary>Snow on it, how closely others stand around it, wetness.</summary>
    public uint Place;
}

/// <summary>A piece of country with everything that stands on it, the ones that are given up last first.</summary>
public sealed class Tile
{
    public required int Layer { get; init; }
    public required long Id { get; init; }
    public required Vec3 Origin { get; init; }
    public required Vec3 X { get; init; }
    public required Vec3 Y { get; init; }
    /// <summary>Half its width, metres. <see cref="Sown.At"/> counts from the south-west corner of that square.</summary>
    public required double Half { get; init; }
    public required Sown[] Items { get; init; }
    /// <summary>Height above the sea of each item, near enough for choosing what to draw.</summary>
    public required float[] Heights { get; init; }
    public required double Lowest { get; init; }
    public required double Highest { get; init; }
    public required double Tallest { get; init; }
    /// <summary>False when it was sown beyond the country whose fields and roads were known.</summary>
    public required bool Sure { get; init; }
}

/// <summary>
/// Sows the wild country.
///
/// The planet is cut into tiles, four sizes of them: one for trees and great boulders, one for bushes,
/// logs and stones, one for what grows underfoot, and one for woods in the distance, where one tree
/// stands for the dozen around it. A tile is sown by going over a grid and asking at each
/// cross what the place is like: climate, slope, coast, woods, swamps, and what people have done there.
/// Every draw of luck is a hash of the tile and the cross, so the same tile is always sown the same, by
/// whoever asks and wherever they stand.
/// </summary>
public sealed class Wilderness
{
    public readonly record struct LayerSpec(int CellsPerFace, double RangeMeters, double Step, int Grid);

    /// <summary>Tiles are about 390, 97, 24 and 1560 metres wide.</summary>
    public static readonly LayerSpec[] Layers =
    {
        new(32768, 4600, 5.2, 12),
        new(131072, 330, 2.9, 6),
        new(524288, 93, 0.74, 3),
        new(8192, 11000, 25, 22)
    };

    /// <summary>The layer of woods seen from afar.</summary>
    public const int Afar = 3;

    private readonly SurfaceQuery _surface;
    private readonly WorkedLand _worked;
    private readonly int _seed;

    public Wilderness(SurfaceQuery surface, WorkedLand worked)
    {
        _surface = surface;
        _worked = worked;
        _seed = surface.Seed;
    }

    /// <summary>Whether all that people have done in a square is known.</summary>
    public bool Knows(Vec3 middle, double half) => Geo.Meters(middle, _worked.Frame.Origin) + 1.42 * half < _worked.Range;

    // ---------------------------------------------------------------- which tiles

    public static long TileAt(int layer, Vec3 direction)
    {
        int cells = Layers[layer].CellsPerFace;
        var (face, u, v) = CubeMap.Project(direction);
        long x = Math.Clamp((long)((u + 1) * 0.5 * cells), 0, cells - 1), y = Math.Clamp((long)((v + 1) * 0.5 * cells), 0, cells - 1);
        return (face * (long)cells + y) * cells + x;
    }

    /// <summary>The middle of a tile, and at least half its width in metres.</summary>
    public static (Vec3 Middle, double Half) PlaceOf(int layer, long id)
    {
        long cells = Layers[layer].CellsPerFace, rest = id % (cells * cells);
        double cell = 2.0 / cells;
        Vec3 middle = CubeMap.FaceToDirection((int)(id / (cells * cells)), -1 + (rest % cells + 0.5) * cell, -1 + (rest / cells + 0.5) * cell).Normalized();
        return (middle, 0.5 * cell * Geo.Radius);
    }

    /// <summary>Every tile that comes within a distance of a point, nearest first.</summary>
    public static List<(long Id, double Meters)> TilesNear(int layer, Vec3 p, double meters)
    {
        int cells = Layers[layer].CellsPerFace;
        var (face, u, v) = CubeMap.Project(p);
        double cell = 2.0 / cells;
        // A cell is narrower, seen from the planet's middle, the farther it is from the middle of its face.
        double k = 1 + u * u + v * v, narrow = cell / k * Geo.Radius, wide = cell / Math.Sqrt(k) * Geo.Radius;
        int reach = (int)Math.Ceiling(meters / narrow) + 1;
        long cx = (long)Math.Floor((u + 1) / cell), cy = (long)Math.Floor((v + 1) / cell);
        var found = new Dictionary<long, double>();
        void Visit(double su, double sv)
        {
            Vec3 d = CubeMap.FaceToDirection(face, su, sv).Normalized();
            double away = Geo.Meters(d, p);
            if (away > meters + 0.72 * wide) return;
            long id = TileAt(layer, d);
            if (!found.TryGetValue(id, out double had) || away < had) found[id] = away;
        }
        for (long y = cy - reach; y <= cy + reach; y++)
        for (long x = cx - reach; x <= cx + reach; x++)
        {
            double su = -1 + (x + 0.5) * cell, sv = -1 + (y + 0.5) * cell;
            if (Math.Abs(su) < 1 && Math.Abs(sv) < 1) { Visit(su, sv); continue; }
            // Over the edge of the face the grids do not line up; look closely so that none is missed.
            for (int i = 0; i < 4; i++) Visit(su + ((i & 1) - 0.5) * cell * 0.5, sv + ((i >> 1) - 0.5) * cell * 0.5);
        }
        return found.Select(f => (f.Key, f.Value)).OrderBy(f => f.Value).ToList();
    }

    // ---------------------------------------------------------------- one tile

    private struct Node
    {
        public Vec3 At;
        public float Height, Coast, Rocky, Ash, Moisture, Temperature, Valley, Slope, Steep, Noise, Age, Mix;
    }

    /// <summary>The place a plant might stand.</summary>
    private struct Here
    {
        public Vec3 At;
        public double Height, Coast, Rocky, Ash, M, T, Valley, Slope, Steep, Noise, Age, Mix;
        public double Share, Cover, Wet;
        public WorkedLand.Spot Spot;
    }

    private sealed class Bed
    {
        public required LocalFrame Frame;
        public required double Half;
        public required List<(Sown Item, float Height, double Order)> Items;
        public double Tallest;
    }

    // Tiles are sown by the hundred while anybody walks: what is only needed while one is made stays with the thread.
    [ThreadStatic] private static List<(Sown Item, float Height, double Order)>? _heap;
    [ThreadStatic] private static Node[,]? _grid;

    public Tile Sow(int layer, long id)
    {
        LayerSpec spec = Layers[layer];
        int cells = spec.CellsPerFace, grid = spec.Grid;
        int face = (int)(id / ((long)cells * cells));
        long rest = id - (long)face * cells * cells, cy = rest / cells, cx = rest - cy * cells;
        double cell = 2.0 / cells, u0 = -1 + cx * cell, v0 = -1 + cy * cell;
        Vec3 At(double a, double b) => CubeMap.FaceToDirection(face, u0 + a * cell, v0 + b * cell).Normalized();

        Vec3 middle = At(0.5, 0.5);
        var frame = new LocalFrame(middle);
        double half = 0;
        for (int i = 0; i < 4; i++)
        {
            var (x, y) = frame.ToLocal(At(i & 1, i >> 1));
            half = Math.Max(half, Math.Max(Math.Abs(x), Math.Abs(y)));
        }
        half += 0.5;
        double lenU = Geo.Meters(At(0, 0.5), At(1, 0.5)), lenV = Geo.Meters(At(0.5, 0), At(0.5, 1));

        // The lie of the land, on a coarse grid.
        double octaves = Landforms.OctaveForCell(_surface.DetailFrequency, lenU / grid * 1.2) + 1;
        octaves = Math.Max(octaves, _surface.ShorelineOctaves);
        var noise = new WoodNoise(_surface, middle);
        if (_grid is not { } nodes || nodes.GetLength(0) != grid + 1) _grid = nodes = new Node[grid + 1, grid + 1];
        double low = double.MaxValue, high = double.MinValue;
        for (int j = 0; j <= grid; j++)
        for (int i = 0; i <= grid; i++)
        {
            Vec3 at = At((double)i / grid, (double)j / grid);
            GrowingSite s = _surface.SiteAt(at, octaves);
            low = Math.Min(low, s.Height);
            high = Math.Max(high, s.Height);
            nodes[i, j] = new Node
            {
                At = at, Height = s.Height, Coast = s.Coast, Rocky = s.Rocky, Ash = s.Ash + s.Heat, Moisture = s.Moisture,
                Temperature = s.Temperature, Valley = s.Valley
            };
        }

        var heap = _heap ?? [];
        _heap = null;
        heap.Clear();
        var bed = new Bed { Frame = frame, Half = half, Items = heap };
        if (high > -3)
        {
            for (int j = 0; j <= grid; j++)
            for (int i = 0; i <= grid; i++)
            {
                ref Node n = ref nodes[i, j];
                Node e = nodes[Math.Min(i + 1, grid), j], w = nodes[Math.Max(i - 1, 0), j], a = nodes[i, Math.Min(j + 1, grid)], b = nodes[i, Math.Max(j - 1, 0)];
                double sx = (e.Height - w.Height) / Geo.Meters(e.At, w.At), sy = (a.Height - b.Height) / Geo.Meters(a.At, b.At);
                n.Slope = (float)Math.Sqrt(sx * sx + sy * sy);
                n.Noise = (float)noise.Cover(n.At, 0, Woodland.Fine);
                var (age, mix) = noise.Stand(n.At);
                n.Age = (float)age;
                n.Mix = (float)mix;
            }
            // A cliff drops its stones on whatever lies below it.
            for (int j = 0; j <= grid; j++)
            for (int i = 0; i <= grid; i++)
            {
                float steep = 0;
                for (int y = Math.Max(0, j - 2); y <= Math.Min(grid, j + 2); y++)
                for (int x = Math.Max(0, i - 2); x <= Math.Min(grid, i + 2); x++)
                    if (nodes[x, y].Height > nodes[i, j].Height + 4) steep = Math.Max(steep, nodes[x, y].Slope);
                nodes[i, j].Steep = steep;
            }

            WorkedLand.Neighbourhood near = _worked.Near(middle, half + 4);
            int nu = Math.Max(1, (int)Math.Round(lenU / spec.Step)), nv = Math.Max(1, (int)Math.Round(lenV / spec.Step));
            for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                var luck = new Luck(id, layer, _seed, j * 4096 + i);
                double a = (i + 0.5 + 0.84 * (luck[0] - 0.5)) / nu, b = (j + 0.5 + 0.84 * (luck[1] - 0.5)) / nv;
                Here here = Look(nodes, grid, a, b, At(a, b), noise);
                if (here.Ash > 0.30 && layer > 0 || here.Height < -2.5) continue;
                here.Wet = WetnessAt(near, noise, here.At) * Smooth(25, 75, here.Coast);
                if (layer == 0) SowTree(bed, here, near, luck, noise);
                else if (layer == 1) SowBush(bed, here, near, luck, noise);
                else if (layer == Afar) SowStand(bed, here, near, luck);
                else SowFloor(bed, here, near, luck, noise);
            }
            Here Centre(Vec3 p)
            {
                var (_, u, v) = CubeMap.TryProjectToFace(p, face, out double pu, out double pv) ? (true, pu, pv) : (false, u0, v0);
                return Look(nodes, grid, Math.Clamp((u - u0) / cell, 0, 1), Math.Clamp((v - v0) / cell, 0, 1), p, noise);
            }
            bool Mine(Vec3 p) => TileAt(layer, p) == id;
            if (layer == 0) { Orchards(bed, near, Centre, Mine); Hedgerows(bed, near, Centre, Mine); }
            if (layer == 1) Vineyards(bed, near, Centre, Mine);
        }

        // Those that go first when there are too many come last; equals stay in the order they were sown in.
        int count = heap.Count;
        (double Order, int Index)[] order = ArrayPool<(double, int)>.Shared.Rent(count);
        for (int i = 0; i < count; i++) order[i] = (heap[i].Order, i);
        order.AsSpan(0, count).Sort(static (a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Index.CompareTo(b.Index));
        // Set apart from what is moved about when memory is cleared: these come by the thousand, and stay a while.
        Sown[] items = GC.AllocateUninitializedArray<Sown>(count, pinned: true);
        float[] heights = GC.AllocateUninitializedArray<float>(count, pinned: true);
        for (int i = 0; i < count; i++) (items[i], heights[i], _) = heap[order[i].Index];
        ArrayPool<(double, int)>.Shared.Return(order);
        _heap = heap;
        return new Tile
        {
            Layer = layer, Id = id, Origin = frame.Origin, X = frame.X, Y = frame.Y, Half = half,
            Items = items, Heights = heights,
            Lowest = low, Highest = high, Tallest = bed.Tallest, Sure = Knows(frame.Origin, half)
        };
    }

    private static Here Look(Node[,] nodes, int grid, double a, double b, Vec3 at, WoodNoise noise)
    {
        double x = Math.Clamp(a * grid, 0, grid - 1e-9), y = Math.Clamp(b * grid, 0, grid - 1e-9);
        int i = (int)x, j = (int)y;
        double fx = x - i, fy = y - j;
        ref readonly Node p = ref nodes[i, j], q = ref nodes[i + 1, j], r = ref nodes[i, j + 1], s = ref nodes[i + 1, j + 1];
        double wp = (1 - fx) * (1 - fy), wq = fx * (1 - fy), wr = (1 - fx) * fy, ws = fx * fy;
        double Mix(float k, float l, float m, float n) => k * wp + l * wq + m * wr + n * ws;
        var here = new Here
        {
            At = at,
            Height = Mix(p.Height, q.Height, r.Height, s.Height), Coast = Mix(p.Coast, q.Coast, r.Coast, s.Coast),
            Rocky = Mix(p.Rocky, q.Rocky, r.Rocky, s.Rocky), Ash = Mix(p.Ash, q.Ash, r.Ash, s.Ash),
            M = Mix(p.Moisture, q.Moisture, r.Moisture, s.Moisture), T = Mix(p.Temperature, q.Temperature, r.Temperature, s.Temperature),
            Valley = Mix(p.Valley, q.Valley, r.Valley, s.Valley), Slope = Mix(p.Slope, q.Slope, r.Slope, s.Slope),
            Steep = Mix(p.Steep, q.Steep, r.Steep, s.Steep), Noise = Mix(p.Noise, q.Noise, r.Noise, s.Noise),
            Age = Mix(p.Age, q.Age, r.Age, s.Age), Mix = Mix(p.Mix, q.Mix, r.Mix, s.Mix)
        };
        here.Share = Woodland.Share(here.T, here.M, here.Slope, here.Coast, here.Rocky, here.Ash, here.Valley);
        if (here.Share > 0.004)
        {
            here.Noise += noise.Cover(at, Woodland.Fine, Woodland.Octaves);
            here.Cover = Woodland.Cover(here.Share, here.Noise);
        }
        return here;
    }

    private static double WetnessAt(WorkedLand.Neighbourhood near, WoodNoise noise, Vec3 at)
    {
        double wet = 0;
        foreach (Swamp s in near.Swamps)
        {
            double d = Geo.Meters(s.Center, at);
            if (d < s.Radius * 1.6) wet = Math.Max(wet, Wetlands.Wetness(d, s.Radius, noise.Patches(at, 7, 5)));
        }
        return wet;
    }

    /// <summary>Numbers between 0 and 1 that belong to one place.</summary>
    private readonly struct Luck
    {
        private readonly long _a, _b;
        public Luck(long tile, int layer, int seed, int cross) { _a = tile * 8 + layer; _b = ((long)cross << 32) ^ (uint)seed; }
        public double this[int n] => Geo.Hash(_a, _b, n);
    }

    private static double Smooth(double a, double b, double x) => Woodland.Smooth(a, b, x);

    /// <summary>Many small and few large: each doubling of size is a <paramref name="fall"/>-th power rarer.</summary>
    private static double ManySmall(double least, double most, double fall, double luck)
        => Math.Min(most, least * Math.Pow(1 - luck * 0.9999, -1 / fall));

    private static void Put(Bed bed, in Here h, Plant plant, double size, in Luck luck, double order = 1, double turn = -1, double crowd = -1, double lean = 0)
    {
        var (x, y) = bed.Frame.ToLocal(h.At);
        uint At(double v) => (uint)Math.Clamp((v / bed.Half * 0.5 + 0.5) * 65535 + 0.5, 0, 65535);
        uint Byte(double v) => (uint)Math.Clamp(v * 255 + 0.5, 0, 255);
        size = Math.Min(size, 120);
        bed.Tallest = Math.Max(bed.Tallest, size);
        double round = turn >= 0 ? turn / (2 * Math.PI) % 1.0 : luck[30];
        double snow = Smooth(0.17, 0.09, h.T) * 0.9;
        var item = new Sown
        {
            At = At(x) | At(y) << 16,
            Shape = Plants.ModelOf(plant, luck[31]) | (uint)(round * 256) % 256 << 8 | (uint)Math.Min(65535, size * 512) << 16,
            Look = Byte(luck[32]) | Byte(luck[33]) << 8 | Byte(lean) << 16 | Byte(luck[34]) << 24,
            Place = Byte(snow) | Byte(crowd < 0 ? h.Cover : crowd) << 8 | Byte(h.Wet) << 16
        };
        bed.Items.Add((item, (float)h.Height, luck[35] * order));
    }

    // ---------------------------------------------------------------- trees and boulders

    private void SowTree(Bed bed, Here h, WorkedLand.Neighbourhood near, in Luck luck, WoodNoise noise)
    {
        double stony = Stony(h);
        // On a sandy beach the great stones lie in groups, with long empty stretches between.
        if (h.Coast is > 2 and < 45) stony = Math.Max(stony, 0.55 * Smooth(1.1, 1.9, noise.Patches(h.At, 5, 7)));
        if (h.Height > 0.4 && h.Slope < 1.6 && luck[2] < 0.10 * stony)
        {
            h.Spot = near.At(h.At);
            double across = ManySmall(1.6, 8.5, 2.4, luck[3]);
            if (h.Spot.Field is null && h.Spot.Way > across * 0.6 + 1) { Put(bed, h, StoneFor(h, luck), across, luck, 0.25); return; }
        }
        // Left by the ice, far from any rock like it.
        if (h.T is > 0.10 and < 0.52 && h.Slope < 0.35 && h.Coast > 30 && luck[4] < 0.00016)
        {
            h.Spot = near.At(h.At);
            double across = ManySmall(2.2, 11, 2.0, luck[3]);
            if (h.Spot.Field is null && h.Spot.Way > across) { Put(bed, h, Plant.Erratic, across, luck, 0.1); return; }
        }
        if (h.Height < 0.8 || h.Slope > 1.05 || h.T < 0.10) return;

        // In the wood, or strayed from it. Thinner towards the edge, and in dry country everywhere.
        double close = h.Cover * (0.62 + 0.38 * Smooth(0.35, 0.75, h.Share));
        double strayed = Woodland.Threshold(h.Share) - h.Noise;
        double lone = h.Share > 0.03 ? 0.0022 + 0.012 * Smooth(0.62, 0.80, h.T) * Smooth(0.18, 0.30, h.M) : 0;
        if (strayed < 0) lone += 0.07 * Smooth(-0.40, 0, strayed) * Smooth(0.03, 0.2, h.Share);
        double chance = Math.Max(close, lone);

        bool swamp = h.Wet > 0.25;
        if (swamp) chance = Math.Max(0.34 * h.Wet * Smooth(-0.7, 1.4, noise.Patches(h.At, 6, 3)), close * (1 - 0.75 * h.Wet));
        else if (h.Valley > 0.02 || near.Strips.Length > 0) chance = Math.Max(chance, 0.30 * Smooth(0.16, 0.28, h.M) * Smooth(0.2, 0.3, h.T));
        if (luck[5] >= chance) return;

        h.Spot = near.At(h.At, 2.5);
        bool bank = !h.Spot.Pool && h.Spot.Water < 16;
        if (!swamp && !bank && luck[5] >= Math.Max(close, lone)) return;
        if (h.Spot.Field != null || h.Spot.Way < 2.4) return;
        bool drowned = swamp && h.Spot.Pool && h.Spot.Water is > -3.5 and < 1.2;
        if (h.Spot.Water < 1.2 && !drowned) return;

        Plant plant = bank && !swamp && h.T is > 0.27 and < 0.84 && luck[6] < 0.65 ? Plant.Willow
                    : swamp ? SwampTree(h, luck[6]) : TreeFor(h, luck);
        if (drowned && plant != Plant.SwampCypress) plant = Plant.Snag;
        // Wide crowns need room. The grid is close enough for spruces.
        double room = plant switch
        {
            Plant.Oak or Plant.Beech or Plant.Willow or Plant.StonePine => 0.52, Plant.Kapok => 0.8, Plant.Acacia => 0.34,
            Plant.Jungle => 0.66, Plant.Pine => 0.72, Plant.Birch => 0.80, Plant.Olive => 0.6, _ => 0.92
        };
        if (close > lone && luck[7] > room) return;
        if (!swamp && luck[8] < 0.018) plant = Plant.Snag;

        double hem = Smooth(-0.1, 0.55, strayed);       // smaller at the edge of the wood
        double grown = Math.Clamp(0.86 + 0.15 * h.Age, 0.5, 1.15) * (0.72 + 0.46 * luck[9]) * (0.68 + 0.32 * hem);
        if (luck[10] < 0.14) grown *= 0.45 + 0.4 * luck[11];
        grown *= 0.34 + 0.66 * Smooth(0.13, 0.30, h.T);
        double size = HeightOf(plant) * grown * (swamp ? 0.72 : 1);
        Put(bed, h, plant, Math.Max(size, 2.6), luck, 1.15 - 0.3 * grown, lean: drowned || plant == Plant.Snag ? 0.35 * luck[12] : 0.06 * luck[12]);
    }

    /// <summary>
    /// One tree for all those that stand in 25 metres square, as wide as a tree of the first layer has
    /// grown by the distance where these take over from it.
    /// </summary>
    private void SowStand(Bed bed, Here h, WorkedLand.Neighbourhood near, in Luck luck)
    {
        if (h.Height < 0.8 || h.Slope > 1.05 || h.T < 0.10) return;
        if (luck[5] >= h.Cover * (0.62 + 0.38 * Smooth(0.35, 0.75, h.Share)) * (1 - 0.75 * h.Wet)) return;
        h.Spot = near.At(h.At, 6);
        if (h.Spot.Field != null || h.Spot.Way < 5 || h.Spot.Water < 5) return;
        Plant plant = TreeFor(h, luck);
        double grown = Math.Clamp(0.86 + 0.15 * h.Age, 0.5, 1.15) * (0.80 + 0.34 * luck[9]) * (0.34 + 0.66 * Smooth(0.13, 0.30, h.T));
        Put(bed, h, plant, HeightOf(plant) * grown * 1.7, luck);
    }

    /// <summary>How tall one grows, metres.</summary>
    private static double HeightOf(Plant p) => p switch
    {
        Plant.Spruce => 25, Plant.Pine => 22, Plant.Oak => 19, Plant.Beech => 24, Plant.Birch => 17, Plant.Kapok => 44,
        Plant.Jungle => 25, Plant.Palm => 15, Plant.Acacia => 9.5, Plant.Willow => 13, Plant.SwampCypress => 21, Plant.Snag => 11,
        Plant.StonePine => 15, Plant.Cypress => 14, Plant.Apple => 5, _ => 6.5
    };

    private static Plant SwampTree(in Here h, double luck)
    {
        if (h.T > 0.62) return luck < 0.62 ? Plant.SwampCypress : luck < 0.84 ? Plant.Snag : Plant.Willow;
        if (h.T > 0.36) return luck < 0.42 ? Plant.Willow : luck < 0.76 ? Plant.Birch : Plant.Snag;
        return luck < 0.36 ? Plant.Birch : luck < 0.78 ? Plant.Pine : Plant.Snag;
    }

    /// <summary>What grows here. Stands are of one kind, with strangers among them.</summary>
    private static Plant TreeFor(in Here h, in Luck luck)
    {
        double a = luck[13], b = luck[14], stand = h.Mix + 0.35 * (luck[15] - 0.5);
        if (a < Woodland.Tropical(h.T, h.M))
        {
            double palms = h.Coast < 500 ? 0.55 : 0.10;
            return b < 0.05 ? Plant.Kapok : b < 0.05 + palms ? Plant.Palm : Plant.Jungle;
        }
        if (h.T > 0.74 + 0.06 * (a - 0.5)) return h.Coast < 600 && b < 0.6 ? Plant.Palm : stand > 0.9 ? Plant.Olive : Plant.Acacia;

        double conifers = Woodland.Conifers(h.T, h.M);
        if (a < 0.07 ? b < conifers : Woodland.Threshold(conifers) > stand)
        {
            if (h.T > 0.56) return h.M < 0.62 ? (stand < -1.4 ? Plant.Cypress : Plant.StonePine) : Plant.Pine;
            double pines = 0.30 + 0.45 * Smooth(0.55, 0.30, h.M) + 0.25 * Smooth(0.35, 0.60, h.T);
            return (a < 0.12 ? b < pines : Woodland.Threshold(pines) > h.Age) ? Plant.Pine : Plant.Spruce;
        }
        if (h.T < 0.38) return Plant.Birch;
        if (h.Age < -1.0 && b < 0.7 && h.T < 0.62) return Plant.Birch;
        if (h.T > 0.62 && h.M < 0.55) return b < 0.55 ? Plant.Olive : Plant.Oak;
        return stand > 0.75 ? (b < 0.88 ? Plant.Beech : Plant.Oak) : b < 0.86 ? Plant.Oak : Plant.Birch;
    }

    // ---------------------------------------------------------------- stones

    /// <summary>How many stones lie about, 0..1.</summary>
    private double Stony(in Here h)
    {
        // Blocks under a cliff, where it is not too steep for them to stop.
        double scree = Smooth(0.75, 1.5, h.Steep) * Smooth(1.25, 0.7, h.Slope) * Smooth(0.05, 0.25, h.Slope);
        double hill = 0.16 * Smooth(0.28, 0.75, h.Slope) * Smooth(1.5, 1.0, h.Slope);
        double cold = 0.05 * Smooth(0.30, 0.16, h.T);
        // Boulder fields: a few hectares where the ground is all stones.
        double field = 0.85 * Smooth(1.55, 2.3, h.Mix * 0.62 - h.Age * 0.78 + 0.8 * Smooth(0.35, 0.15, h.T) + 0.7 * Smooth(0.2, 0.6, h.Slope));
        double shore = 0.8 * h.Rocky * Smooth(-6, 0, h.Coast) * Smooth(40, 12, h.Coast);
        double open = 1 - 0.75 * h.Cover;
        return Math.Min(1, (Math.Max(scree, Math.Max(field, shore)) + hill + cold) * open) * (1 - h.Wet) * Smooth(0.5, 0.2, h.Ash);
    }

    private static Plant StoneFor(in Here h, in Luck luck)
        => h.Coast < 60 || h.Spot.Water < 6 ? (luck[20] < 0.8 ? Plant.Erratic : Plant.Boulder)
         : h.Steep > 0.8 || h.Slope > 0.4 ? (luck[20] < 0.72 ? Plant.Boulder : Plant.Slab)
         : luck[20] < 0.45 ? Plant.Boulder : luck[20] < 0.8 ? Plant.Erratic : Plant.Slab;

    // ---------------------------------------------------------------- bushes, logs, reeds

    private void SowBush(Bed bed, Here h, WorkedLand.Neighbourhood near, in Luck luck, WoodNoise noise)
    {
        h.Spot = near.At(h.At);
        if (h.Spot.Field is { Cover: not Cover.Wild } || h.Spot.Way < 0.8 || h.Height < 0.15) return;
        double water = h.Spot.Water;

        // In a river bed the stones lie in the water too.
        double stony = Stony(h);
        if (water < 5 && !h.Spot.Pool && h.Spot.Quick > 0.05) stony = Math.Max(stony, 0.10 + 0.9 * h.Spot.Quick);
        if (h.Coast is > -5 and < 34) stony = Math.Max(stony, 0.02 + 0.5 * Smooth(0.15, 0.6, h.Rocky) + 0.8 * Smooth(0.9, 1.8, noise.Patches(h.At, 5, 7)));
        if (luck[2] < 0.32 * stony) { Put(bed, h, StoneFor(h, luck), ManySmall(0.40, 1.9, 1.9, luck[3]), luck, 0.6); return; }
        if (luck[2] > 0.9985 && h.Coast > 40) { Put(bed, h, luck[20] < 0.5 ? Plant.Boulder : Plant.Erratic, ManySmall(0.35, 1.5, 2, luck[3]), luck, 0.6); return; }

        // Reeds stand with their feet in slow water, in beds with gaps between.
        if (h.T > 0.17 && h.Spot.Quick < 0.35 && water is > -2.6 and < 2.4 && h.Coast > 40)
        {
            double beds = Smooth(-0.5, 0.35, noise.Patches(h.At, 7, 3)) * (h.Spot.Pool ? 0.75 : 0.85) * Smooth(0.2, 0.4, h.M + 0.2 * h.Valley);
            if (luck[4] < beds)
            {
                Put(bed, h, luck[6] < 0.40 ? Plant.Cattails : Plant.Reeds, 1.5 + 1.1 * luck[7], luck, 0.8);
                return;
            }
        }
        if (water < 0.4 || h.Coast < 14) return;
        if (h.Wet > 0.25)
        {
            // Sedge in broad patches, bushes together on the drier hummocks.
            double lie = noise.Patches(h.At, 7, 3), sedge = 0.10 + 0.62 * Smooth(-0.8, 0.8, lie), bushes = 0.26 * Smooth(0.7, 1.7, -lie);
            if (luck[5] < sedge * h.Wet) Put(bed, h, Plant.Sedge, 0.6 + 0.7 * luck[7], luck);
            else if (luck[5] < (sedge + bushes) * h.Wet) Put(bed, h, h.T < 0.4 && luck[6] < 0.7 ? Plant.Heath : Plant.Bush, 0.8 + 1.5 * luck[7], luck);
            else if (luck[5] < (sedge + bushes + 0.02) * h.Wet) Put(bed, h, Plant.Log, 3 + 4 * luck[7], luck, 0.7);
            return;
        }
        if (h.Slope > 1.1 || h.T < 0.13) return;

        double tropical = Woodland.Tropical(h.T, h.M), old = Smooth(-1.2, 0.8, h.Age);
        if (h.Cover > 0.35)
        {
            double r = luck[5];
            if ((r -= 0.0055 + 0.012 * old) < 0) { Put(bed, h, Plant.Log, (4 + 9 * luck[7]) * (0.6 + 0.4 * old), luck, 0.7); return; }
            if ((r -= 0.010) < 0) { Put(bed, h, Plant.Stump, 0.5 + 0.7 * luck[7], luck, 0.8); return; }
            if ((r -= 0.012) < 0) { Put(bed, h, Plant.Brushwood, 1.6 + 1.6 * luck[7], luck, 0.9); return; }
            // Young trees come up where light gets in: at the edges and in gaps.
            double light = 1 - 0.7 * Smooth(0.1, 0.9, Woodland.Threshold(h.Share) - h.Noise);
            if ((r -= 0.10 * light) < 0)
            {
                Plant young = TreeFor(h, luck);
                if (young is Plant.Palm or Plant.Kapok or Plant.Acacia) young = Plant.Jungle;
                Put(bed, h, young, 1.2 + 2.9 * luck[7] * luck[7], luck, 0.9);
                return;
            }
            double brush = (0.05 + 0.32 * tropical + 0.10 * light) * Smooth(-1.0, 0.6, noise.Patches(h.At, 7, 1)) * Smooth(0.2, 0.42, h.T);
            if (r < brush) Put(bed, h, luck[6] < tropical ? Plant.BroadBush : Plant.Bush, 1.0 + 1.6 * luck[7], luck);
            return;
        }

        // Open country. Shrubs gather in thickets; the drier and colder it is, the lower they are.
        double thicket = Smooth(0.2, 1.5, noise.Patches(h.At, 6, 1));
        double scrub = Smooth(0.10, 0.28, h.M) * (0.010 + 0.20 * thicket * Smooth(0.72, 0.42, h.M) + 0.09 * thicket);
        double hem = Smooth(-0.35, -0.02, Woodland.Threshold(h.Share) - h.Noise);
        scrub += 0.16 * hem * Smooth(0.05, 0.3, h.Share);
        scrub *= Smooth(14, 60, h.Coast);
        if (luck[5] < scrub)
        {
            bool heath = h.T < 0.36 || (h.M < 0.42 && luck[6] < 0.6);
            if (h.T > 0.7 && h.M > 0.6 && luck[6] < 0.6) Put(bed, h, Plant.BroadBush, 0.9 + 1.4 * luck[7], luck);
            else Put(bed, h, heath ? Plant.Heath : Plant.Bush, (heath ? 0.5 : 0.8) + 1.5 * luck[7] * luck[8], luck);
        }
    }

    // ---------------------------------------------------------------- underfoot

    private void SowFloor(Bed bed, Here h, WorkedLand.Neighbourhood near, in Luck luck, WoodNoise noise)
    {
        h.Spot = near.At(h.At, 0.4);
        if (h.Spot.Way < 0.1 || h.Height < 0.05) return;
        double water = h.Spot.Water, patches = noise.Patches(h.At, 8, 1);
        if (h.Spot.Field is { Cover: not Cover.Wild } field)
        {
            // Hay stands high, and what is grazed is short with a tuft left here and there.
            double grass = field.Town || water < 0.5 ? 0 : field.Cover switch { Cover.Meadow => 0.80, Cover.Orchard => 0.40, Cover.Pasture => 0.30, Cover.Park => 0.16, Cover.Fallow => 0.14, _ => 0 };
            if (luck[5] < grass * (0.55 + 0.45 * Smooth(-1, 0.6, patches)))
                Put(bed, h, luck[6] < 0.90 ? Plant.Grass : Plant.Herb, (field.Cover == Cover.Meadow ? 0.34 : 0.15) + 0.14 * luck[7], luck);
            return;
        }

        double stony = Stony(h);
        if (water < 4 && !h.Spot.Pool) stony = Math.Max(stony, 0.25 + 0.6 * h.Spot.Quick);
        if (h.Coast is > -4 and < 32) stony = Math.Max(stony, 0.16 * Smooth(0.6, 1.5, patches) + 0.7 * Smooth(0.12, 0.55, h.Rocky) + 0.7 * Smooth(0.7, 1.6, noise.Patches(h.At, 5, 7)));
        stony = Math.Max(stony, 0.5 * Smooth(0.30, 0.10, h.M) * Smooth(0.6, 1.8, patches));
        if (luck[2] < 0.004 + 0.26 * stony)
        {
            Put(bed, h, luck[3] < 0.6 ? Plant.Stones : StoneFor(h, luck), luck[3] < 0.6 ? 0.5 + 0.7 * luck[4] : ManySmall(0.10, 0.6, 1.6, luck[4]), luck, 0.8);
            return;
        }
        if (h.T > 0.17 && water is > -1.2 and < 1.0 && h.Spot.Quick < 0.35 && h.Coast > 40)
        {
            if (luck[5] < 0.45 * Smooth(-0.5, 0.35, noise.Patches(h.At, 7, 3)))
                Put(bed, h, luck[6] < 0.3 ? Plant.Cattails : Plant.Reeds, 1.1 + 1.0 * luck[7], luck, 0.8);
            return;
        }
        if (water < 0.15 || h.Slope > 1.0 || h.T < 0.14) return;
        if (h.Wet > 0.2)
        {
            if (luck[5] < 0.34 * h.Wet) Put(bed, h, luck[6] < 0.7 ? Plant.Sedge : Plant.Grass, 0.35 + 0.45 * luck[7], luck);
            return;
        }
        if (h.Cover > 0.4)
        {
            // Little grows under spruces but moss; ferns fill the damp hollows, herbs the lighter woods.
            double dark = Woodland.Threshold(Woodland.Conifers(h.T, h.M)) > h.Mix ? 0.45 : 1;
            double ferns = 0.60 * Smooth(0.42, 0.68, h.M) * Smooth(-0.6, 0.8, patches) * Smooth(0.18, 0.34, h.T) * dark;
            double herbs = 0.22 * Smooth(0.8, -0.6, patches) * dark, tufts = 0.24 * dark;
            double r = luck[5];
            if ((r -= ferns) < 0) Put(bed, h, Plant.Fern, 0.45 + 0.55 * luck[7], luck);
            else if ((r -= herbs) < 0) Put(bed, h, Plant.Herb, 0.25 + 0.25 * luck[7], luck);
            else if (r < tufts) Put(bed, h, Plant.Sedge, 0.22 + 0.3 * luck[7], luck);
            return;
        }
        if (h.Coast < 24) return;
        double meadow = Smooth(0.12, 0.40, h.M) * Smooth(0.14, 0.26, h.T) * (0.72 + 0.26 * Smooth(-1.2, 0.5, patches));
        // Where grass does not close into a sward it stands in tufts.
        if (luck[5] < meadow)
            Put(bed, h, luck[6] >= 0.88 ? Plant.Herb : luck[8] < Smooth(0.25, 0.60, meadow) ? Plant.Grass : Plant.Sedge, (0.20 + 0.32 * luck[7]) * (0.72 + 0.5 * Smooth(-1, 1, patches)), luck);
    }

    // ---------------------------------------------------------------- what people plant

    /// <summary>Points on a square grid laid along a patch, the same ones from whichever tile they are asked.</summary>
    private static IEnumerable<(Vec3 At, int Row, int Along)> Grid(LocalFrame frame, WorkedLand.Area area, double heading, double between, double along, double margin)
    {
        double sx = Math.Sin(heading), sy = Math.Cos(heading);      // along the rows; across is to the right of it
        double x0 = area.X[0], y0 = area.Y[0], minA = 0, maxA = 0, minB = 0, maxB = 0;
        for (int i = 0; i < area.X.Length; i++)
        {
            double dx = area.X[i] - x0, dy = area.Y[i] - y0, a = dx * sx + dy * sy, b = dx * sy - dy * sx;
            (minA, maxA, minB, maxB) = (Math.Min(minA, a), Math.Max(maxA, a), Math.Min(minB, b), Math.Max(maxB, b));
        }
        for (int r = (int)Math.Ceiling(minB / between); r * between <= maxB; r++)
        for (int k = (int)Math.Ceiling(minA / along); k * along <= maxA; k++)
        {
            double x = x0 + sx * k * along + sy * r * between, y = y0 + sy * k * along - sx * r * between;
            if (!area.Holds(x, y)) continue;
            bool edge = false;
            for (int i = 0; i < 4 && !edge; i++) edge = !area.Holds(x + (i == 0 ? margin : i == 1 ? -margin : 0), y + (i == 2 ? margin : i == 3 ? -margin : 0));
            if (!edge) yield return (frame.ToWorld(x, y), r, k);
        }
    }

    private void Orchards(Bed bed, WorkedLand.Neighbourhood near, Func<Vec3, Here> look, Func<Vec3, bool> mine)
    {
        foreach (WorkedLand.Area a in near.Areas)
        {
            if (a.Patch is not { } patch) continue;
            if (patch.Cover == Cover.Orchard)
            {
                foreach (var (at, row, k) in Grid(near.Frame, a, patch.Heading, 7.2, 6.4, 2.5))
                {
                    if (!mine(at)) continue;
                    var luck = new Luck(patch.Seed, 5, _seed, row * 4096 + k);
                    if (luck[2] < 0.06) continue;       // one died and was not replaced
                    Here h = look(Geo.Offset(at, luck[3] * 6.28, 0.5 * luck[4]));
                    WorkedLand.Spot spot = near.At(h.At, 0);
                    if (spot.Way < 2.2 || spot.Water < 2) continue;
                    bool olives = h.T > 0.62 && h.M < 0.6 && (patch.Seed & 3) != 0;
                    Put(bed, h, olives ? Plant.Olive : Plant.Apple, (olives ? 4.6 : 4.3) * (0.78 + 0.4 * luck[5]), luck, 0.8, crowd: 0.1);
                }
            }
            else if (patch.Cover == Cover.Park)
            {
                // Old trees on a lawn, never two alike side by side, and more of them toward the edge.
                foreach (var (at, row, k) in Grid(near.Frame, a, patch.Heading, 10.5, 10.5, 2.8))
                {
                    if (!mine(at)) continue;
                    var luck = new Luck(patch.Seed, 8, _seed, row * 4096 + k);
                    if (luck[2] < 0.30) continue;
                    Here h = look(Geo.Offset(at, luck[3] * 6.28, 2.6 * luck[4]));
                    WorkedLand.Spot spot = near.At(h.At, 0);
                    // The crown may hang over the walk, the trunk may not stand on it.
                    if (spot.Way < 1.6 || spot.Water < 2) continue;
                    Plant plant = luck[6] < 0.16 ? (h.T > 0.74 && h.M > 0.5 ? Plant.BroadBush : Plant.Bush) : FieldTree(h, luck[7]);
                    double size = plant is Plant.Bush or Plant.BroadBush ? 1.6 : HeightOf(plant) * (0.55 + 0.40 * luck[5]);
                    Put(bed, h, plant, size, luck, 0.6, crowd: 0.1);
                }
            }
            else if (patch.Cover is Cover.Pasture or Cover.Meadow or Cover.Fallow)
            {
                // A tree or two the plough went round, for shade.
                int trees = (int)(Geo.Hash(patch.Seed, 71) * 2.6);
                for (int i = 0; i < trees; i++)
                {
                    int c = (int)(Geo.Hash(patch.Seed, 72, i) * a.X.Length) % a.X.Length;
                    double w = 0.35 + 0.5 * Geo.Hash(patch.Seed, 73, i);
                    double x = a.X[c] * w + a.X.Average() * (1 - w), y = a.Y[c] * w + a.Y.Average() * (1 - w);
                    Vec3 at = near.Frame.ToWorld(x, y);
                    if (!mine(at)) continue;
                    var luck = new Luck(patch.Seed, 6, _seed, i);
                    Here h = look(at);
                    WorkedLand.Spot spot = near.At(at, 0);
                    if (h.T < 0.24 || spot.Way < 4 || spot.Water < 3) continue;
                    Plant plant = FieldTree(h, luck[2]);
                    Put(bed, h, plant, HeightOf(plant) * (0.75 + 0.35 * luck[3]), luck, 0.5, crowd: 0);
                }
            }
        }
    }

    private static Plant FieldTree(in Here h, double luck)
        => h.T > 0.74 ? (h.M > 0.5 ? (luck < 0.5 ? Plant.Palm : Plant.Jungle) : Plant.Acacia)
         : h.T > 0.62 && h.M < 0.6 ? (luck < 0.4 ? Plant.Cypress : luck < 0.75 ? Plant.StonePine : Plant.Oak)
         : h.T < 0.36 ? (luck < 0.7 ? Plant.Birch : Plant.Pine) : luck < 0.7 ? Plant.Oak : luck < 0.88 ? Plant.Beech : Plant.Birch;

    private void Hedgerows(Bed bed, WorkedLand.Neighbourhood near, Func<Vec3, Here> look, Func<Vec3, bool> mine)
    {
        foreach (Boundary hedge in near.Hedges)
        {
            double length = Geo.Meters(hedge.A, hedge.B);
            for (int i = 0; i * 11.0 < length; i++)
            {
                var luck = new Luck(hedge.Seed, 7, _seed, i * 64 + (int)(length * 7) % 64);
                if (luck[2] > 0.17) continue;
                Vec3 at = (hedge.A + (hedge.B - hedge.A) * Math.Min(1, (i + luck[3]) * 11 / length)).Normalized();
                if (!mine(at)) continue;
                Here h = look(at);
                WorkedLand.Spot spot = near.At(at, 0);
                if (spot.Way < 2.6 || spot.Water < 1.5 || spot.Field is { Town: true }) continue;
                Plant plant = FieldTree(h, luck[4]);
                double grown = luck[5] < 0.4 ? 0.35 + 0.25 * luck[6] : 0.62 + 0.42 * luck[6];
                Put(bed, h, plant, HeightOf(plant) * grown, luck, 0.7, crowd: 0.1);
            }
        }
    }

    private void Vineyards(Bed bed, WorkedLand.Neighbourhood near, Func<Vec3, Here> look, Func<Vec3, bool> mine)
    {
        const double Row = 1.90, Length = 3.8;      // the shader draws the bare strips between rows at the same width
        foreach (WorkedLand.Area a in near.Areas)
        {
            if (a.Patch is not { Cover: Cover.Vineyard } patch) continue;
            // The shader counts rows from the nearest whole half degree, so these must as well.
            Vec3 p = patch.Corners[0];
            const double Step = Math.PI / 360;
            double lat = Math.Asin(Math.Clamp(p.Z, -1, 1)), lon = Math.Atan2(p.Y, p.X);
            var stake = new LocalFrame(Vec3.FromLatLon(Math.Round(lat / Step) * Step, Math.Round(lon / Step) * Step));
            double turn = patch.Heading, sx = Math.Sin(turn), sy = Math.Cos(turn);
            var at = patch.Corners.Select(stake.ToLocal).ToArray();
            var area = a with { X = at.Select(c => c.X).ToArray(), Y = at.Select(c => c.Y).ToArray() };
            double lowB = at.Min(c => c.X * sy - c.Y * sx), highB = at.Max(c => c.X * sy - c.Y * sx);
            double lowA = at.Min(c => c.X * sx + c.Y * sy), highA = at.Max(c => c.X * sx + c.Y * sy);
            for (long r = (long)Math.Ceiling(lowB / Row); r * Row <= highB; r++)
            for (long k = (long)Math.Ceiling(lowA / Length); k * Length <= highA; k++)
            {
                double x = sx * k * Length + sy * r * Row, y = sy * k * Length - sx * r * Row;
                if (!area.Holds(x, y) || !area.Holds(x + sx * 2.6, y + sy * 2.6) || !area.Holds(x - sx * 2.6, y - sy * 2.6)) continue;
                Vec3 q = stake.ToWorld(x, y);
                if (!mine(q)) continue;
                WorkedLand.Spot spot = near.At(q, 0);
                if (spot.Way < 1.5 || spot.Water < 1.5) continue;
                var luck = new Luck(patch.Seed, 8, _seed, unchecked((int)(r * 7919 + k)));
                if (luck[2] < 0.02) continue;
                Put(bed, look(q), Plant.Vine, 1.35 + 0.25 * luck[3], luck, 1, turn: turn + (luck[4] < 0.5 ? Math.PI : 0), crowd: 0);
            }
        }
    }
}
