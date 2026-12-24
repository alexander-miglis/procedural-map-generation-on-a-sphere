using System.Runtime.CompilerServices;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>What the landmarks make of the ground at one point.</summary>
/// <param name="Base">Base elevation, field units, before detail and mountains are laid over it.</param>
/// <param name="Amplitude">How much of the usual detail belongs here: a sandbar cannot carry hills.</param>
/// <param name="Massif">How much of the usual mountains.</param>
/// <param name="Table">How much of the usual tablelands, which are also the sea cliffs.</param>
/// <param name="Ash">0 ordinary soil .. 1 bare fresh cinder and lava rock.</param>
/// <param name="Heat">0 cold .. 1 lava.</param>
/// <param name="Offshore">
/// How far out from an island's shore this is, metres. The coast is found from height over slope,
/// and where a shelf breaks off into the deep, the drop is so steep that it looks like a shore.
/// </param>
/// <param name="Away">How much that distance counts: 0 up to the edge of the shelf .. 1 beyond it.</param>
public record struct Raised(double Base, double Amplitude, double Massif, double Table, double Ash, double Heat,
                            double Offshore, double Away);

/// <summary>
/// The planet's volcanoes and islands as something that can be asked about any point quickly.
///
/// There are twenty thousand of them, so they are filed in a grid of cells laid over the six faces
/// of a cube, each cell listing the few that reach into it. The same three arrays are given to the
/// graphics card, and <see cref="At"/> is the same arithmetic as <c>raisedAt</c> in the terrain
/// shader: change one and change the other.
/// </summary>
public sealed class LandmarkField
{
    /// <summary>Cells along one edge of a cube face; 25 to 50 km each.</summary>
    public const int GridSize = 256;

    /// <summary>Metres to the field unit at the default relief, which landmark heights are given for.</summary>
    public const double UnitMeters = 22_500;

    /// <summary>How far out, in radii, a landmark standing in the sea has sunk below any sea floor.</summary>
    public const double SeaReach = 2.2;

    /// <summary>
    /// How far out, in radii, mountains keep away from a volcano on land. A cone among peaks as tall
    /// as itself is one more peak; the ones people remember stand alone on a plain.
    /// </summary>
    public const double LandSkirt = 2.4;

    /// <summary>Most that the outline can stray outward from the mean radius.</summary>
    private const double WidestOutline = 1.58;

    /// <summary>Landmarks smaller than this many of a level's finest cells are left out of it.</summary>
    public const double SmallestShown = 0.6;

    /// <summary>First entry and count in <see cref="List"/>, two numbers per cell.</summary>
    public int[] Grid { get; }
    public int[] List { get; }

    /// <summary>Sixteen numbers per landmark, as the shader reads them.</summary>
    public float[] Data { get; }

    private readonly Landmark[] _marks;
    private readonly double[] _reach;

    private static readonly ConditionalWeakTable<Planet, LandmarkField> Known = new();

    /// <summary>
    /// The landmarks of a planet as they are drawn. Islands were given their places by the mesh, whose
    /// coastline lies kilometres from the drawn one, so thousands of them would come up in the middle of
    /// the land and press the hills there flat. Those are left out.
    ///
    /// What is land is asked of the ground at its default relief, whatever the sliders say, so that the
    /// same planet always has the same islands. Worked out once, and shared.
    /// </summary>
    public static LandmarkField For(Planet planet)
    {
        lock (Known)
        {
            if (Known.TryGetValue(planet, out LandmarkField? known)) return known;
            var options = new RenderOptions();
            double octaves = Landforms.OctaveForCell(Math.Max(4.0, Math.Sqrt(planet.RegionCount) / 2.0 * options.DetailFrequencyScale), 90) + 1;
            Landmark[] marks = planet.Landmarks;
            var clear = marks.Select(m => !m.AtSea).ToArray();
            // Large before small, each size asked of the ground with the larger ones standing: an islet
            // the hills of a big island have run over would press a pit into them.
            double under = double.PositiveInfinity;
            foreach (double least in SizeSteps)
            {
                LandmarkField sofar = new(marks.Where((m, i) => m.AtSea && clear[i]).ToArray());
                var ground = new SurfaceQuery(planet, options, options.RiverThreshold, sofar);
                double below = under;
                Parallel.For(0, marks.Length, i =>
                {
                    if (marks[i].AtSea && marks[i].Radius >= least && marks[i].Radius < below)
                        clear[i] = StandsClear(ground, marks[i], octaves);
                });
                under = least;
            }
            // The cinder cones on a volcano follow it in the list, and go where it goes.
            for (int i = 1; i < marks.Length; i++)
                if (marks[i].Kind == LandmarkKind.CinderCone && !clear[i - 1]) clear[i] = false;
            known = new LandmarkField(marks.Where((_, i) => clear[i]).ToArray());
            Known.Add(planet, known);
            return known;
        }
    }

    /// <summary>Radii, metres, at which the next smaller size of island begins.</summary>
    private static readonly double[] SizeSteps = [8000, 2000, 500, 0];

    /// <summary>Whether there would be water where a landmark stands and all round it, were it not there.</summary>
    private static bool StandsClear(SurfaceQuery bare, in Landmark m, double octaves)
    {
        if (bare.ElevationAt(m.Center, octaves) > 0) return false;
        int ashore = 0;
        for (int i = 0; i < 16; i++)
        {
            bool near = i < 8;
            double around = (i % 8 + (near ? 0 : 0.5)) * Math.PI / 4;
            if (bare.ElevationAt(Geo.Offset(m.Center, around, m.Radius * (near ? 1.2 : 2.2) + 40), octaves) <= 0) continue;
            if (near || ++ashore > 1) return false;
        }
        return true;
    }

    /// <summary>The landmarks in it, in the order of <see cref="Data"/>.</summary>
    public IReadOnlyList<Landmark> Marks => _marks;

    private LandmarkField(Landmark[] marks)
    {
        _marks = marks;
        _reach = _marks.Select(ReachOf).ToArray();
        var cells = new List<int>?[6 * GridSize * GridSize];
        var touched = new HashSet<int>();
        for (int i = 0; i < _marks.Length; i++)
        {
            // Walk the disc in steps smaller than any cell and note each cell stepped on.
            const double step = 7000;
            touched.Clear();
            int rings = (int)Math.Ceiling(_reach[i] / step);
            touched.Add(CellOf(_marks[i].Center));
            for (int k = 1; k <= rings; k++)
            {
                double r = _reach[i] * k / rings;
                int around = Math.Max(8, (int)Math.Ceiling(2 * Math.PI * r / step));
                for (int j = 0; j < around; j++)
                    touched.Add(CellOf(Geo.Offset(_marks[i].Center, 2 * Math.PI * j / around, r)));
            }
            foreach (int c in touched) (cells[c] ??= new List<int>()).Add(i);
        }

        Grid = new int[cells.Length * 2];
        var list = new List<int>();
        for (int c = 0; c < cells.Length; c++)
        {
            Grid[c * 2] = list.Count;
            if (cells[c] is not { } here) continue;
            here.Sort();                    // a cinder cone comes after the volcano it stands on
            Grid[c * 2 + 1] = here.Count;
            list.AddRange(here);
        }
        if (list.Count == 0) list.Add(0);
        List = list.ToArray();

        Data = new float[Math.Max(1, _marks.Length) * 16];
        for (int i = 0; i < _marks.Length; i++)
        {
            Landmark m = _marks[i];
            Span<float> d = Data.AsSpan(i * 16, 16);
            // The center in two floats: one alone is only good to 0.4 m.
            (d[0], d[4]) = Split(m.Center.X);
            (d[1], d[5]) = Split(m.Center.Y);
            (d[2], d[6]) = Split(m.Center.Z);
            d[3] = (float)m.Radius;
            d[7] = (float)(m.Height / UnitMeters);
            d[8] = (int)m.Kind;
            d[9] = m.AtSea ? 1 : 0;
            d[10] = (float)m.Crater;
            d[11] = (float)m.Activity;
            d[12] = (float)m.Seed;
            d[13] = (float)_reach[i];
        }
    }

    public static (float High, float Low) Split(double v) => ((float)v, (float)(v - (float)v));

    private static double ReachOf(Landmark m)
        => m.Radius * (m.AtSea ? SeaReach * WidestOutline
                     : (m.Kind == LandmarkKind.CinderCone ? 1.3 : LandSkirt) * (1 + 0.3 * (WidestOutline - 1)));

    private static int CellOf(Vec3 p)
    {
        double ax = Math.Abs(p.X), ay = Math.Abs(p.Y), az = Math.Abs(p.Z), u, v;
        int face;
        if (ax >= ay && ax >= az) { face = p.X > 0 ? 0 : 1; u = p.Y / ax; v = p.Z / ax; }
        else if (ay >= az) { face = p.Y > 0 ? 2 : 3; u = p.X / ay; v = p.Z / ay; }
        else { face = p.Z > 0 ? 4 : 5; u = p.X / az; v = p.Y / az; }
        int i = Math.Clamp((int)((u * 0.5 + 0.5) * GridSize), 0, GridSize - 1);
        int j = Math.Clamp((int)((v * 0.5 + 0.5) * GridSize), 0, GridSize - 1);
        return (face * GridSize + j) * GridSize + i;
    }

    /// <summary>The landmarks reaching a point.</summary>
    public IEnumerable<Landmark> Near(Vec3 p)
    {
        int c = CellOf(p);
        for (int i = 0; i < Grid[c * 2 + 1]; i++)
        {
            int id = List[Grid[c * 2] + i];
            if (Geo.Meters(_marks[id].Center, p) <= _reach[id]) yield return _marks[id];
        }
    }

    /// <param name="p">Where, a unit vector.</param>
    /// <param name="ground">Base elevation the mesh gives here, field units.</param>
    /// <param name="finest">Smallest relief being drawn, metres.</param>
    public Raised At(Vec3 p, double ground, double finest)
    {
        var o = new Raised(ground, 1, 1, 1, 0, 0, 0, 0);
        int cell = CellOf(p), first = Grid[cell * 2], count = Grid[cell * 2 + 1];
        for (int i = 0; i < count; i++)
        {
            int id = List[first + i];
            ref readonly Landmark m = ref _marks[id];
            double radius = m.Radius;
            if (radius < finest * SmallestShown) continue;
            Vec3 rel = (p - m.Center) * Geo.Radius;
            if (rel.LengthSquared > _reach[id] * _reach[id]) continue;
            Vec3 up = m.Center;
            double flat = Math.Sqrt(up.X * up.X + up.Y * up.Y);
            Vec3 e = flat > 1e-5 ? new Vec3(-up.Y / flat, up.X / flat, 0) : new Vec3(0, -1, 0);
            Vec3 n = up.Cross(e);
            double x = rel.Dot(e), y = rel.Dot(n), r = Math.Sqrt(x * x + y * y);
            Shape(ref o, m, r, r > 0.01 ? Math.Atan2(y, x) : 0);
        }
        return o;
    }

    private static double Fract(double v) => v - Math.Floor(v);
    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    private static void Surface(ref Raised o, double top, double s, double radius)
    {
        if (top <= o.Base) return;
        o.Base = top;
        o.Offshore = Math.Max(s - 1, 0) * radius;
        o.Away = Geo.Smooth(1.5, 1.65, s);
    }

    private static void Shape(ref Raised o, in Landmark m, double r, double angle)
    {
        const double tau = 2 * Math.PI;
        double seed = (float)m.Seed, radius = m.Radius, height = m.Height / UnitMeters;
        double p2 = tau * Fract(seed * 17.13), p3 = tau * Fract(seed * 31.7), p4 = tau * Fract(seed * 57.9), p5 = tau * Fract(seed * 97.3);
        double stray = 0.16 * Math.Cos(2 * angle + p2) + 0.12 * Math.Cos(3 * angle + p3)
                     + 0.08 * Math.Cos(4 * angle + p4) + 0.06 * Math.Cos(5 * angle + p5);

        if (m.Kind == LandmarkKind.Island)
        {
            double s = r / (radius * (1 + stray));
            s = r / (radius * (1 + stray + Bays(angle, s, p2, p3)));
            double shelf = Math.Max(height, 0.05 * radius / UnitMeters);
            // Streams have cut the slopes into spurs with valleys between.
            double spurs = 1 - (0.42 * Math.Abs(Math.Sin(3.5 * angle + 0.5 * p4 + 1.7 * Math.Sin(4 * s + p2)))
                              + 0.18 * Math.Abs(Math.Sin(9 * angle + p5 - 2.3 * s))) * Geo.Smooth(0.08, 0.5, s);
            double top = (s < 1 ? height * spurs : shelf) * (1 - s * s) - 1.2 * Geo.Smooth(1.6, 2.2, s);
            Surface(ref o, top, s, radius);
            // Only once it has sunk may the usual relief come back: that is a kilometre high, and
            // would lift the shelf out of the water all round.
            double w = 1 - Geo.Smooth(1.75, 2.2, s);
            o.Amplitude *= Mix(1, Math.Clamp(m.Height / 2400, 0.012, 1), w);
            o.Massif *= Mix(1, Math.Clamp((m.Height - 250) / 2400, 0, 1), w);
            o.Table *= Mix(1, Math.Clamp(radius / 3000, 0.12, 1), w);
        }
        else if (m.Kind == LandmarkKind.Atoll)
        {
            double s = r / (radius * (1 + 0.6 * stray)), u = (s - 1) / 0.13;
            double land = 0.5 + 0.5 * Math.Cos(3 * angle + p4) + 0.4 * Math.Cos(7 * angle + p5);
            double crest = Mix(-6 / UnitMeters, height, Geo.Smooth(0.1, 0.7, land));
            double top = crest - (height + 10 / UnitMeters) * u * u;
            if (s < 1) top = Math.Max(top, (-14 - 10 * (1 - s)) / UnitMeters);
            top -= 1.2 * Geo.Smooth(1.6, 2.2, s);
            Surface(ref o, top, s, radius);
            double w = 1 - Geo.Smooth(1.75, 2.2, s);
            o.Amplitude *= Mix(1, 0.004, w);
            o.Massif *= 1 - w;
            o.Table *= 1 - w;
        }
        else
        {
            double s = r / (radius * (1 + 0.3 * stray));
            if (m.AtSea) s = r / (radius * (1 + 0.7 * stray + 0.8 * Bays(angle, s, p2, p3)));
            double rim = m.Crater / radius * (1 + 0.5 * stray);
            double shape, depth;
            if (m.Kind == LandmarkKind.Volcano) { shape = Cone(Math.Max(s, rim)); depth = 0.75 * m.Crater; }
            else if (m.Kind == LandmarkKind.Shield) { shape = Dome(Math.Max(s, rim)); depth = 0.12 * m.Crater; }
            else { shape = Heap(Math.Max(s, rim)); depth = 0.5 * m.Crater; }
            double inCrater = 1 - Geo.Smooth(0.45, 1.0, s / Math.Max(rim, 1e-4));
            double top = height * shape - depth * inCrater / UnitMeters;

            if (m.Kind != LandmarkKind.CinderCone)
            {
                // Rain cuts a cone into ribs, all running straight down from the rim.
                double sway = 1.3 * Math.Sin(9 * s + p2);
                double ribs = 0.040 * Math.Abs(Math.Sin(11 * angle + p3 + sway)) + 0.018 * Math.Abs(Math.Sin(29 * angle + p4 - 2 * sway));
                top -= height * ribs * Geo.Smooth(rim * 1.1, rim * 1.1 + 0.22, s) * (1 - Geo.Smooth(0.5, 0.95, s));
            }

            double fresh = m.Activity;
            double w = m.AtSea ? 1 - Geo.Smooth(1.75, 2.2, s) : 1 - Geo.Smooth(0.85, 1.25, s);
            double alone = m.AtSea || m.Kind == LandmarkKind.CinderCone ? w : 1 - Geo.Smooth(1.1, LandSkirt, s);
            double heat = 0, crust = 0;
            if (m.Kind != LandmarkKind.CinderCone && fresh > 0.45)
            {
                // Tongues of lava that left the rim and followed the slope until they froze.
                for (int k = 0; k < 4; k++)
                {
                    double from = tau * Fract(seed * 41.3 + k * 0.381), far = 0.30 + 0.6 * Fract(seed * 73.1 + k * 0.617);
                    double off = Fract((angle - from - 0.5 * s * Math.Sin(6 * s + p4 + k * 2.1)) / tau + 0.5) - 0.5;
                    double across = Math.Abs(off) * tau * r / (radius * (0.012 + 0.030 * s));
                    double along = Geo.Smooth(rim * 0.7, rim * 1.1, s) * (1 - Geo.Smooth(far - 0.06, far, s));
                    double flow = (1 - Geo.Smooth(0.55, 1.0, across)) * along;
                    crust = Math.Max(crust, flow);
                    // Only the youngest one still glows, brightest near the vent.
                    if (k == 0) heat = Math.Max(heat, flow * (1 - Geo.Smooth(0.15, 0.6, across)) * Geo.Smooth(0.55, 0.95, fresh)
                                                      * (1 - 0.7 * s / far));
                }
                top += crust * 9 / UnitMeters;
                heat = Math.Max(heat, (1 - Geo.Smooth(0.25, 0.42, s / Math.Max(rim, 1e-4))) * Geo.Smooth(0.6, 0.9, fresh));
            }

            if (m.AtSea)
            {
                if (s > 1) top = -(s - 1) * 0.22 * radius / UnitMeters - 1.2 * Geo.Smooth(1.6, 2.2, s);
                Surface(ref o, top, s, radius);
            }
            else if (s < 1) o.Base += top;

            bool heap = m.Kind == LandmarkKind.CinderCone;
            double calm = heap ? 0.7 : m.AtSea ? Math.Clamp(m.Height / 6000, 0.03, 0.3) : 0.3;
            o.Amplitude *= Mix(1, calm, w);
            o.Massif *= 1 - (heap ? 0.5 : 1) * alone;
            o.Table *= 1 - alone;
            // Old lava grows green from the foot upward. Fresh cinder grows nothing.
            // It gets farther up some gullies than others, so there is no ring round the foot.
            double turf = s * (1 + 1.1 * stray + 2.6 * Bays(angle, 1.7 * s, p4, p5));
            double bare = (1 - Geo.Smooth(0.10 + 0.50 * fresh, 0.35 + 0.75 * fresh, turf)) * (0.45 + 0.55 * fresh);
            o.Ash = Math.Max(o.Ash, Math.Max(bare * Geo.Smooth(0.05, 0.35, fresh + 0.12), crust));
            o.Heat = Math.Max(o.Heat, heat);
        }
    }

    /// <summary>
    /// Bays and headlands, as a change of the outline. Their phase turns with the distance out, so
    /// that they hook and lean and are not a cog wheel.
    /// </summary>
    private static double Bays(double angle, double s, double p, double q)
        => 0.055 * Math.Cos(7 * angle + p + 2.6 * s) + 0.040 * Math.Cos(12 * angle - q - 4.1 * s)
         + 0.028 * Math.Cos(19 * angle + p - q + 6.3 * s) + 0.017 * Math.Cos(31 * angle + 2 * q - 9.7 * s);

    private static double Cone(double s)
    {
        double x = Math.Max(1 - s, 0);
        return 0.28 * x + 0.72 * Math.Pow(x, 2.4);
    }

    private static double Dome(double s) => Math.Pow(Math.Max(1 - s * s, 0), 1.5);

    private static double Heap(double s) => Math.Clamp(1.15 * (1 - s), 0, 1);
}
