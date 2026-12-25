using System.Collections.Concurrent;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>What a stretch of the sea floor is like, for whoever wants to go there.</summary>
public enum SeaGarden { None, Reef, Meadow, Kelp, Weeds, ColdBottom, SoftBottom, Vents, Bones, Wreck }

/// <summary>
/// What grows and lies on the sea floor around the camera. It comes in gardens of some metres across, whose
/// kind follows from the warmth, the depth and the ground there, so that a reef or a kelp forest is many of
/// them side by side. They are sown on a thread of their own and stay where they are.
/// </summary>
public sealed class SeabedScene
{
    private const double Cell = 8.5, Radius = 7.6, WreckCell = 900, BonesCell = 1300;
    private const int Octaves = 12;

    private readonly record struct Piece(Growth Kind, byte Individual, Vec3 At, float Level, float Heading, float Scale, float Phase, uint Tint);
    private sealed record Patch(Vec3 At, double Level, SeaGarden Garden, Piece[] Pieces, double Reach);

    private readonly ConcurrentDictionary<long, Patch?> _known = new();
    private readonly Dictionary<int, KitModel> _models = new();
    private Patch[] _shown = [];
    private SurfaceQuery? _ground;
    private Task? _sowing;
    private Vec3 _center;
    private double _sownFor;
    private bool _sown;

    public int Count { get; private set; }

    /// <param name="range">Metres that can be seen down there.</param>
    public void Sow(SurfaceQuery ground, Vec3 eye, double range, bool wait)
    {
        if (_sowing is { IsCompleted: false })
        {
            if (!wait) return;
            _sowing.Wait();
        }
        if (_sowing is { IsFaulted: true }) throw _sowing.Exception!.GetBaseException();
        if (!ReferenceEquals(ground, _ground))
        {
            _known.Clear();
            _shown = [];
            (_ground, _sown) = (ground, false);
        }
        if (_sown && Geo.Meters(_center, eye) < 7 && Math.Abs(_sownFor - range) < 12) return;
        void Run()
        {
            var shown = new ConcurrentBag<Patch>();
            Parallel.ForEach(Geo.Strewn(eye, range + 10, Cell, 8123), new ParallelOptions { MaxDegreeOfParallelism = 4 }, spot =>
            {
                Patch? p = _known.GetOrAdd(spot.Key, _ => Plant(ground, spot.At, spot.Key));
                if (p != null) shown.Add(p);
            });
            foreach (var (at, key) in Geo.Strewn(eye, range + 60, WreckCell, 8124))
                if (_known.GetOrAdd(~key, _ => Founder(ground, at, key)) is { } wreck) shown.Add(wreck);
            foreach (var (at, key) in Geo.Strewn(eye, range + 60, BonesCell, 8126))
                if (_known.GetOrAdd(key ^ 0x5A5A_0000_0000_0000, _ => Sunken(ground, at, key)) is { } whale) shown.Add(whale);
            if (_known.Count > 40_000)
                foreach (var (k, p) in _known) if (p == null || Geo.Meters(p.At, eye) > 3 * range) _known.TryRemove(k, out _);
            (_center, _sownFor, _sown) = (eye, range, true);
            Volatile.Write(ref _shown, shown.ToArray());
        }
        if (wait) Run();
        else _sowing = Task.Factory.StartNew(Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public void Queue(KitRenderer kit, double seconds, Vec3 eye, double range)
    {
        Count = 0;
        foreach (Patch p in Volatile.Read(ref _shown))
        {
            double away = Geo.Meters(p.At, eye);
            if (away > range + p.Reach || kit.Sees(p.At, p.Level + p.Reach * 0.5, p.Reach * 1.6, 10) < 0) continue;
            foreach (Piece q in p.Pieces)
            {
                KitPlace place = KitPlace.On(q.At, q.Heading, q.Level, q.Phase);
                place.Scale = q.Scale;
                place.Tint = q.Tint;
                place.Ground = KitPlace.Afoot;
                if (Seabed.Sways(q.Kind))
                {
                    double t = seconds / (4.6 + 1.8 * q.Phase) + q.Phase;
                    place.Pose = (float)((t - Math.Floor(t)) * 8);
                }
                KitModel model = Model(kit, q.Kind, q.Individual);
                kit.Add(model, place, range + p.Reach);
                if (q.Kind == Growth.BlackSmoker) kit.Smoulder(model, place);
                Count++;
            }
        }
    }

    private KitModel Model(KitRenderer kit, Growth kind, int individual)
    {
        int key = (int)kind * 16 + individual;
        if (_models.TryGetValue(key, out KitModel? model)) return model;
        return _models[key] = kit.Living((kind, individual), lod => Seabed.Cycle(kind, individual, lod), kind switch
        {
            Growth.Wreck => 12, Growth.Kelp => Tall(kind, individual) * 0.55f, Growth.WhaleBones => 6, Growth.BlackSmoker => 3, Growth.WeedyBoulder or Growth.TableCoral or Growth.PillarCoral or Growth.CoralHead => 1.3f,
            Growth.Starfish or Growth.SeaUrchin or Growth.Mussels => 0.2f, _ => 0.6f
        });
    }

    // ---------------------------------------------------------------- what grows where

    /// <summary>What kind of garden a place has.</summary>
    public static SeaGarden GardenAt(GrowingSite s, double chance)
    {
        double depth = -s.Height, warmth = s.Temperature;
        if (depth < 0.7) return SeaGarden.None;
        if (depth > 900) return SeaGarden.SoftBottom;
        if (warmth > 0.60)
        {
            // A reef wants light, warmth, and something hard to begin on; between the reefs there is sand.
            double reef = Geo.Smooth(0.60, 0.70, warmth) * Geo.Smooth(1, 2.2, depth) * (1 - Geo.Smooth(38, 70, depth)) * (0.45 + 0.5 * s.Rocky);
            return chance < reef ? SeaGarden.Reef : depth < 14 ? SeaGarden.Meadow : SeaGarden.SoftBottom;
        }
        if (warmth > 0.24)
        {
            if (depth < 3.2) return chance < 0.25 + 0.7 * s.Rocky ? SeaGarden.Weeds : SeaGarden.Meadow;
            double kelp = (0.22 + 0.78 * Geo.Smooth(0.2, 0.6, s.Rocky)) * (1 - Geo.Smooth(24, 36, depth));
            return chance < kelp ? SeaGarden.Kelp : depth < 9 ? SeaGarden.Meadow : depth < 150 ? SeaGarden.ColdBottom : SeaGarden.SoftBottom;
        }
        return depth < 260 ? SeaGarden.ColdBottom : SeaGarden.SoftBottom;
    }

    /// <summary>Whether two or three gardens side by side are likely to be the same: chance in patches some tens of metres wide.</summary>
    private static double Chance(Vec3 at)
    {
        double k = Geo.Radius / 34;
        double x = at.X * k, y = at.Y * k, z = at.Z * k;
        long ix = (long)Math.Floor(x), iy = (long)Math.Floor(y), iz = (long)Math.Floor(z);
        double u = Geo.Smooth(0, 1, x - ix), v = Geo.Smooth(0, 1, y - iy), w = Geo.Smooth(0, 1, z - iz), sum = 0;
        for (int i = 0; i < 8; i++)
            sum += Geo.Hash(ix + (i & 1), iy + (i >> 1 & 1), iz + (i >> 2)) * ((i & 1) == 0 ? 1 - u : u) * ((i & 2) == 0 ? 1 - v : v) * ((i & 4) == 0 ? 1 - w : w);
        // Values in between are the commonest; spread them out again.
        return Math.Clamp(0.5 + (sum - 0.5) * 1.9, 0, 1);
    }

    /// <summary>The kinds in a garden: how many of each, how large, and how far out from its middle they keep.</summary>
    private readonly record struct Bed(Growth Kind, double Many, double Least, double Most, double Inner = 0, double Outer = 1);

    private static readonly Bed[] Reefs =
    [
        new(Growth.CoralHead, 1.6, 0.8, 1.7, 0, 0.6), new(Growth.BrainCoral, 4, 0.5, 1.5), new(Growth.StaghornCoral, 8, 0.6, 1.4), new(Growth.TableCoral, 3, 0.6, 1.5),
        new(Growth.PillarCoral, 1.6, 0.6, 1.3), new(Growth.SoftCoral, 7, 0.6, 1.3), new(Growth.SeaFan, 5, 0.6, 1.4), new(Growth.TubeSponge, 3, 0.6, 1.3),
        new(Growth.BarrelSponge, 0.8, 0.6, 1.4), new(Growth.Anemone, 5, 0.6, 1.3), new(Growth.SeaUrchin, 5, 0.7, 1.3), new(Growth.GiantClam, 0.7, 0.6, 1.2),
        new(Growth.Starfish, 2, 0.7, 1.3), new(Growth.SeaCucumber, 1, 0.7, 1.2)
    ];
    private static readonly Bed[] DeepReefs =
    [
        new(Growth.CoralHead, 0.8, 0.7, 1.3, 0, 0.6), new(Growth.TableCoral, 2, 0.8, 1.6), new(Growth.SeaFan, 9, 0.8, 1.8), new(Growth.SoftCoral, 8, 0.7, 1.5), new(Growth.BarrelSponge, 1.6, 0.8, 1.6),
        new(Growth.TubeSponge, 5, 0.7, 1.4), new(Growth.Anemone, 3, 0.7, 1.3), new(Growth.Starfish, 2, 0.7, 1.3)
    ];
    private static readonly Bed[] WarmMeadows =
    [
        new(Growth.Seagrass, 34, 0.7, 1.3), new(Growth.Starfish, 2, 0.8, 1.4), new(Growth.SeaCucumber, 1.2, 0.8, 1.3), new(Growth.SeaUrchin, 1, 0.8, 1.2), new(Growth.BrainCoral, 0.5, 0.4, 0.9)
    ];
    private static readonly Bed[] CoolMeadows =
    [
        new(Growth.Seagrass, 36, 0.8, 1.5), new(Growth.Starfish, 1.4, 0.7, 1.2), new(Growth.WeedyBoulder, 0.4, 0.4, 0.9), new(Growth.Mussels, 1, 0.7, 1.2)
    ];
    private static readonly Bed[] KelpForest =
    [
        new(Growth.WeedyBoulder, 3.4, 0.5, 1.5), new(Growth.Kelp, 8, 0.75, 1.2), new(Growth.RedWeed, 14, 0.6, 1.4), new(Growth.Anemone, 4, 0.6, 1.2), new(Growth.SeaUrchin, 4, 0.7, 1.2),
        new(Growth.Mussels, 2, 0.8, 1.3), new(Growth.Starfish, 2, 0.8, 1.4), new(Growth.SoftCoral, 2, 0.5, 0.9)
    ];
    private static readonly Bed[] Shallows =
    [
        new(Growth.WeedyBoulder, 3, 0.4, 1.2), new(Growth.Bladderwrack, 22, 0.6, 1.3), new(Growth.RedWeed, 6, 0.6, 1.1), new(Growth.Mussels, 5, 0.7, 1.3), new(Growth.Anemone, 2, 0.5, 0.9), new(Growth.Starfish, 1.4, 0.7, 1.1)
    ];
    private static readonly Bed[] Cold =
    [
        new(Growth.WeedyBoulder, 0.9, 0.4, 1.1), new(Growth.SoftCoral, 3.4, 0.5, 1.1), new(Growth.Anemone, 4, 0.8, 1.6), new(Growth.SeaUrchin, 3, 0.7, 1.2), new(Growth.Starfish, 3, 0.9, 1.7),
        new(Growth.SeaPen, 1.6, 0.7, 1.2), new(Growth.GlassSponge, 0.8, 0.6, 1.2), new(Growth.SeaCucumber, 1, 0.8, 1.4)
    ];
    private static readonly Bed[] Soft =
    [
        new(Growth.SeaPen, 2.2, 0.8, 1.4), new(Growth.GlassSponge, 0.9, 0.7, 1.5), new(Growth.SeaCucumber, 1.8, 0.8, 1.5), new(Growth.Anemone, 0.7, 0.6, 1.1), new(Growth.Starfish, 0.9, 0.8, 1.6)
    ];
    private static readonly Bed[] Vents =
    [
        new(Growth.BlackSmoker, 2.4, 0.7, 1.4, 0, 0.5), new(Growth.TubeWorms, 14, 0.7, 1.4, 0.1, 0.75), new(Growth.Mussels, 9, 0.9, 1.6, 0.2, 0.9), new(Growth.Anemone, 3, 0.6, 1.1, 0.5, 1), new(Growth.SeaCucumber, 1, 0.8, 1.2, 0.6, 1)
    ];
    private static readonly Bed[] Bones =
    [
        new(Growth.WhaleBones, 1, 1, 1, 0, 0), new(Growth.TubeWorms, 2, 0.3, 0.5, 0.1, 0.4), new(Growth.SeaCucumber, 4, 0.8, 1.3, 0.1, 0.7), new(Growth.Starfish, 3, 0.9, 1.4, 0.1, 0.7), new(Growth.Anemone, 3, 0.5, 0.9, 0.1, 0.6)
    ];
    private static readonly Bed[] Wreckage =
    [
        new(Growth.Wreck, 1, 1, 1, 0, 0), new(Growth.Amphorae, 7, 0.8, 1.1, 0.25, 1), new(Growth.WeedyBoulder, 2, 0.4, 0.8, 0.7, 1), new(Growth.Anemone, 8, 0.6, 1.2, 0.25, 0.8), new(Growth.Starfish, 4, 0.8, 1.2, 0.3, 1), new(Growth.Mussels, 4, 0.7, 1.2, 0.25, 0.8)
    ];

    private static Patch? Plant(SurfaceQuery ground, Vec3 at, long key)
    {
        GrowingSite s = ground.SiteAt(at, Octaves);
        if (s.Height > -0.5) return null;
        SeaGarden garden = GardenAt(s, Chance(at));
        // Hot springs lie in groups along the cracks of the deep.
        if (s.Height < -1100 && VentNear(at) is < 26) garden = SeaGarden.Vents;
        // A wreck lies in the open: nothing grows up through its planks, and no forest hides it.
        if (s.Height is < Shoal + 6 and > Sunk - 6)
            foreach (var (q, _) in Geo.Strewn(at, 34, WreckCell, 8124))
                if (Geo.Meters(q, at) is var near && near < (garden == SeaGarden.Kelp ? 34 : 15) && Founders(ground.SiteAt(q, Octaves)))
                {
                    if (near < 15) return null;
                    garden = SeaGarden.ColdBottom;
                }
        return garden == SeaGarden.None ? null : Lay(ground, at, s, key, garden, garden switch
        {
            SeaGarden.Reef => s.Height > -30 ? Reefs : DeepReefs, SeaGarden.Meadow => s.Temperature > 0.6 ? WarmMeadows : CoolMeadows, SeaGarden.Kelp => KelpForest, SeaGarden.Weeds => Shallows,
            SeaGarden.ColdBottom => Cold, SeaGarden.Vents => Vents, _ => Soft
        }, Radius);
    }

    /// <summary>Metres to the nearest field of hot springs.</summary>
    private static double VentNear(Vec3 at)
    {
        double nearest = double.MaxValue;
        foreach (var (q, _) in Geo.Strewn(at, 60, 1700, 8125)) nearest = Math.Min(nearest, Geo.Meters(q, at));
        return nearest;
    }

    private const float Shoal = -8, Sunk = -40, BonesBelow = -500;

    /// <summary>A whale that died and went down, and feeds everybody there for a hundred years.</summary>
    private static Patch? Sunken(SurfaceQuery ground, Vec3 at, long key)
    {
        GrowingSite s = ground.SiteAt(at, Octaves);
        return s.Height > BonesBelow ? null : Lay(ground, at, s, key ^ 0x77, SeaGarden.Bones, Bones, 6);
    }

    private static bool Founders(GrowingSite s) => s.Height is <= Shoal and >= Sunk;

    /// <summary>A ship that went down, where the water is neither too shallow to cover it nor too deep to find it.</summary>
    private static Patch? Founder(SurfaceQuery ground, Vec3 at, long key)
    {
        GrowingSite s = ground.SiteAt(at, Octaves);
        if (!Founders(s)) return null;
        return Lay(ground, at, s, ~key, SeaGarden.Wreck, Wreckage, 16);
    }

    private static Patch Lay(SurfaceQuery ground, Vec3 at, GrowingSite s, long key, SeaGarden garden, Bed[] beds, double radius)
    {
        var frame = new LocalFrame(at);
        double swell = Swell(at);
        // The lie of the land, for telling how deep each of them stands. They are drawn on the ground itself.
        double e = (ground.SiteAt(frame.ToWorld(5, 0), Octaves).Height - ground.SiteAt(frame.ToWorld(-5, 0), Octaves).Height) / 10;
        double n = (ground.SiteAt(frame.ToWorld(0, 5), Octaves).Height - ground.SiteAt(frame.ToWorld(0, -5), Octaves).Height) / 10;
        double steep = Math.Sqrt(e * e + n * n);
        var pieces = new List<Piece>();
        int number = 0;
        foreach (Bed b in beds)
        {
            double many = b.Many * (0.55 + 0.9 * Geo.Hash(key, 1, (int)b.Kind));
            if (steep > 0.9) many *= b.Kind is Growth.Seagrass or Growth.TableCoral or Growth.Wreck ? 0.15 : 0.6;
            int count = (int)(many + Geo.Hash(key, 2, (int)b.Kind));
            for (int i = 0; i < count; i++)
            {
                int k = ++number;
                double H(int what) => Geo.Hash(key, 10 + what, k);
                double a = H(1) * Math.Tau, r = radius * Math.Sqrt(b.Inner * b.Inner + (b.Outer * b.Outer - b.Inner * b.Inner) * H(2)), x = Math.Sin(a) * r, y = Math.Cos(a) * r;
                bool high = b.Kind is Growth.BlackSmoker or Growth.Wreck or Growth.WhaleBones or Growth.Kelp or Growth.TableCoral or Growth.PillarCoral;
                double level = high ? ground.SiteAt(frame.ToWorld(x, y), Octaves).Height : s.Height + e * x + n * y, size = b.Least + (b.Most - b.Least) * H(3) * H(3);
                // Nothing that belongs in the sea sticks out of it, and kelp stops where it reaches the light.
                int who = (int)(H(6) * Seabed.Individuals);
                double tall = Tall(b.Kind, who), room = -level - 0.25;
                if (room < 0.4 * tall * b.Least) continue;
                size = b.Kind == Growth.Kelp ? Math.Clamp(room / tall * (0.78 + 0.3 * H(3)), 0.35, 1.6) : Math.Min(size, room / tall);
                uint light = 228 + (uint)(27 * H(4)), warm = 228 + (uint)(27 * H(5));
                // Whatever bends, bends with the swell; a sea fan has grown across it.
                double heading = Seabed.Sways(b.Kind) ? swell + (H(7) - 0.5) * 0.9 : H(7) * Math.Tau;
                pieces.Add(new Piece(b.Kind, (byte)who, frame.ToWorld(x, y), (float)level, (float)heading, (float)size, (float)H(8), warm | light << 8 | light << 16));
            }
        }
        return new Patch(at, s.Height, garden, pieces.ToArray(), garden is SeaGarden.Kelp or SeaGarden.Wreck ? 18 : 10);
    }

    private static readonly ConcurrentDictionary<(Growth, int), float> Heights = new();

    /// <summary>How high each of them is at its usual size, metres.</summary>
    private static float Tall(Growth kind, int individual)
        => Heights.GetOrAdd((kind, individual), static k => Math.Max(0.05f, Seabed.Pose(k.Item1, k.Item2, 2).Vertices.Max(v => v.Position.Y)));

    /// <summary>What stands on the floor within reach of a point, for seeing past it: where, how high its foot and how high it is, and how far it spreads.</summary>
    internal static List<(double X, double Y, double Foot, double High, double Wide)> Standing(SurfaceQuery ground, LocalFrame frame, Vec3 at, double reach)
    {
        var found = new List<(double, double, double, double, double)>();
        foreach (var (spot, key) in Geo.Strewn(at, reach + Radius, Cell, 8123))
            if (Plant(ground, spot, key) is { } patch)
                foreach (Piece p in patch.Pieces)
                {
                    double high = Tall(p.Kind, p.Individual) * p.Scale;
                    if (high < 0.3 || p.Kind is Growth.Seagrass) continue;
                    var (x, y) = frame.ToLocal(p.At);
                    found.Add((x, y, p.Level, high, p.Kind switch { Growth.Kelp => 0.35, Growth.TableCoral => 1.5 * high, Growth.BrainCoral or Growth.GiantClam or Growth.WeedyBoulder => high, _ => 0.6 * high }));
                }
        return found;
    }

    /// <summary>Which way the swell runs, radians. It turns so slowly from place to place that a reef moves as one.</summary>
    private static double Swell(Vec3 at) => 3 * Math.Sin(at.X * 41 + 1) + 3 * Math.Sin(at.Y * 37 + 2) + 3 * Math.Sin(at.Z * 43 + 3);

    // ---------------------------------------------------------------- finding one

    /// <summary>From where to look at a garden: with room before one's mask, and as much of it in view as there can be.</summary>
    public static Viewpoint Before(SurfaceQuery ground, Vec3 at, SeaGarden garden)
    {
        // How far off, how high over the floor, and how much of the middle belongs to the thing itself.
        (double away, double over, double self) = garden switch
        {
            SeaGarden.Wreck => (17.0, 5.0, 9.0), SeaGarden.Vents => (9, 2.4, 3), SeaGarden.Bones => (8.5, 2.6, 4), SeaGarden.Kelp => (6, 4.2, 0), _ => (8, 2.3, 0)
        };
        bool alone = self > 0;
        double sight = alone ? away - self : garden == SeaGarden.Kelp ? 7 : 15;
        var frame = new LocalFrame(at);
        const int Half = 24;
        const double Step = 2;
        var heights = new double[2 * Half + 1, 2 * Half + 1];
        Parallel.For(0, 2 * Half + 1, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            for (int j = 0; j <= 2 * Half; j++) heights[i, j] = ground.SiteAt(frame.ToWorld((i - Half) * Step, (j - Half) * Step), Octaves).Height;
        });
        double Floor(double x, double y)
        {
            double u = Math.Clamp(x / Step + Half, 0, 2 * Half - 0.001), v = Math.Clamp(y / Step + Half, 0, 2 * Half - 0.001);
            int i = (int)u, j = (int)v;
            (u, v) = (u - i, v - j);
            return (heights[i, j] * (1 - u) + heights[i + 1, j] * u) * (1 - v) + (heights[i, j + 1] * (1 - u) + heights[i + 1, j + 1] * u) * v;
        }
        var standing = Standing(ground, frame, at, 26);
        double middle = Floor(0, 0), least = double.MaxValue;
        Viewpoint best = default;
        foreach (double far in (ReadOnlySpan<double>)[1, 0.8, 1.25])
        foreach (double rise in (ReadOnlySpan<double>)[1, 1.6])
            for (int i = 0; i < 24; i++)
            {
                double a = i * Math.Tau / 24, ex = Math.Sin(a) * away * far, ey = Math.Cos(a) * away * far, floor = Floor(ex, ey), up = Math.Min(-1.1, floor + over * rise);
                double toward = a + Math.PI, tilt = alone ? Math.Atan2(middle + (garden == SeaGarden.Wreck ? 2.5 : 1.2) - up, away * far) : garden == SeaGarden.Kelp ? 0.16 : -0.14;
                double bad = up < floor + 1.1 ? 20 : 0;
                bad += 0.4 * Math.Abs(far - 1) + 0.3 * (rise - 1);
                // Nothing right in front of the mask, nor to either side of it.
                foreach (var s in standing)
                {
                    if (up - s.Foot > s.High + 0.3) continue;
                    double gap = Math.Sqrt((s.X - ex) * (s.X - ex) + (s.Y - ey) * (s.Y - ey)) - s.Wide;
                    if (gap < 1.6) bad += 3 * (1.6 - Math.Max(gap, -0.5));
                }
                double seen = 0;
                int rays = 0, sights = 0;
                for (int j = -4; j <= 4; j++)
                {
                    // Of a thing that lies there alone only the middle of the picture counts.
                    if (alone && Math.Abs(j) > 2) continue;
                    double b = toward + j * 0.13, dx = Math.Sin(b), dy = Math.Cos(b), slope = Math.Tan(tilt), open = sight;
                    for (double t = 1.5; t < open; t += 1.5) if (Floor(ex + dx * t, ey + dy * t) > up + slope * t) open = t;
                    foreach (var s in standing)
                    {
                        double t = (s.X - ex) * dx + (s.Y - ey) * dy, off = Math.Abs((s.X - ex) * dy - (s.Y - ey) * dx);
                        if (t < 0 || t > open || off > 0.8 * s.Wide || up + slope * t - s.Foot is var h && (h < 0 || h > s.High)) continue;
                        open = t;
                    }
                    seen += open / sight;
                    rays++;
                }
                bad -= 4 * seen / rays;
                if (!alone)
                {
                    // Rather a crowded garden than bare sand.
                    foreach (var s in standing)
                    {
                        double t = (s.X - ex) * Math.Sin(toward) + (s.Y - ey) * Math.Cos(toward), off = Math.Abs((s.X - ex) * Math.Cos(toward) - (s.Y - ey) * Math.Sin(toward));
                        if (t is > 3 and < 18 && off < 0.6 * t && s.High > 0.5) sights++;
                    }
                    bad -= 1.6 * Math.Min(sights, 30) / 30;
                }
                if (bad >= least) continue;
                least = bad;
                best = new Viewpoint(frame.ToWorld(ex, ey), (a * 180 / Math.PI + 180) % 360, Math.Clamp(tilt * 180 / Math.PI, -40, 25), 2, -up);
            }
        return best;
    }

    /// <summary>
    /// The nearest garden of a kind, to be looked for on a thread of its own. Looks further out in rings, a few
    /// hundred places in each.
    /// </summary>
    public static Vec3? Seek(SurfaceQuery ground, Vec3 from, SeaGarden wanted, double farthest, double nearest, CancellationToken stop)
    {
        for (double ring = Math.Max(1500, nearest); ring < farthest; ring *= 1.45)
        {
            var found = new ConcurrentBag<(double Away, Vec3 At)>();
            Parallel.For(0, 420, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 4), CancellationToken = stop }, i =>
            {
                double away = ring * (1 + 0.45 * Geo.Hash(i, 91, (long)ring));
                Vec3 at = Geo.Offset(from, i * 2.39996, away);
                GrowingSite s = ground.SiteAt(at, 7);
                if (s.Height > 0 && s.Coast > 900 || s.Height < -9000) return;
                // A coast is a thin line: walk to where the water is as deep as it has to be.
                double deep = wanted switch { SeaGarden.Reef => 9, SeaGarden.Kelp => 12, SeaGarden.Meadow => 4, SeaGarden.Weeds => 2, SeaGarden.Wreck => 20, _ => 0 };
                if (deep > 0)
                {
                    // First over the ground in the large, and then as it is drawn.
                    for (int k = 0, octaves = 8; k < 15; k++)
                    {
                        if (octaves == 8 && (k == 9 || Math.Abs(s.Height + deep) < deep * 0.3)) s = ground.SiteAt(at, octaves = Octaves);
                        if (Math.Abs(s.Height + deep) < deep * 0.3) break;
                        double e = ground.SiteAt(Geo.Offset(at, Math.PI / 2, 30), octaves).Height - s.Height, n = ground.SiteAt(Geo.Offset(at, 0, 30), octaves).Height - s.Height, l = Math.Sqrt(e * e + n * n);
                        if (l < 1e-3) return;
                        double step = Math.Clamp((-deep - s.Height) / (l / 30), -900, 900);
                        at = Geo.Offset(at, Math.Atan2(e, n), step);
                        s = ground.SiteAt(at, octaves);
                    }
                    if (Math.Abs(s.Height + deep) > deep * 0.6) return;
                }
                if (wanted == SeaGarden.Wreck)
                {
                    foreach (var (q, key) in Geo.Strewn(at, 1500, WreckCell, 8124))
                        if (ground.SiteAt(q, Octaves).Height is < Shoal and > Sunk) found.Add((Geo.Meters(from, q), q));
                }
                else if (wanted == SeaGarden.Bones)
                {
                    if (s.Height > BonesBelow) return;
                    foreach (var (q, _) in Geo.Strewn(at, 2000, BonesCell, 8126))
                        if (ground.SiteAt(q, Octaves).Height is < BonesBelow and > -7000) found.Add((Geo.Meters(from, q), q));
                }
                else if (wanted == SeaGarden.Vents)
                {
                    if (s.Height > -1300) return;
                    foreach (var (q, _) in Geo.Strewn(at, 2500, 1700, 8125))
                        if (ground.SiteAt(q, Octaves).Height is < -1150 and > -7000) found.Add((Geo.Meters(from, q), q));
                }
                else if (GardenAt(ground.SiteAt(at, Octaves), Chance(at)) == wanted) found.Add((Geo.Meters(from, at), at));
            });
            if (!found.IsEmpty) return found.MinBy(f => f.Away).At;
        }
        return null;
    }
}
