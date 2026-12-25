using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>What the surface is at one point: the answer trees, gameplay and collision all share.</summary>
public readonly record struct SurfaceSample(
    double Elevation,          // signed field units, as the shader's elevAt returns
    double ElevationMeters,    // the same, in rendered metres above sea level
    double Slope,              // rise/run at ~50 m
    Biome Biome,
    double Moisture,
    double Temperature,
    double AlpineWeight, double DunesWeight, double MesaWeight, double BadlandsWeight,
    double CoastMeters,        // to the waterline, + inland; exact near it, vague beyond ~250 m
    double Rocky,              // 0 on a beach coast .. 1 on a cliffed one
    double Ash,                // 0 ordinary soil .. 1 bare cinder and lava rock
    double Heat);              // 0 cold .. 1 lava

/// <summary>
/// The CPU half of the height function (PLAN.md 3.2).
///
/// This is a deliberate, line-by-line port of the GLSL in <c>GlSurfaceRenderer</c>: the same hash,
/// the same gradient noise, the same erosion damping, warp, terracing, landforms and river carving,
/// reading the same baked atlases. It has to be, because the whole point is that the CPU and the GPU never
/// disagree about where the ground is -- a tree placed by this query has to stand on the terrain
/// the renderer draws, and a future collision pass has to stop the player at the surface they can
/// see. Anything less than a faithful port turns into props that float or sink.
///
/// The anchored-octave trick ports directly: the shader evaluates at an offset from the camera, so
/// querying a point is the same call with the anchors computed AT that point and a zero offset.
/// </summary>
public sealed partial class SurfaceQuery
{
    private const double Period = 1021.0;
    private const float PeriodF = 1021f;
    private const int ErosionOctaves = 8;
    private const double WarpFrequency = 0.35;
    private const double HeightScale = 9000.0 / 6371000.0;
    private const double PlanetRadiusMeters = 6371000.0;

    private readonly Atlas _fields, _rivers, _archetypes;
    private readonly Planet _planet;
    private readonly double _detailFrequency, _detailAmplitude, _ridged, _reliefScale;
    private readonly float[] _amplitudes, _octaveShape, _octaveCarve, _octaveForm;
    private readonly int _coastOctaves;
    private readonly double _mountains, _cliffs, _erosion, _lowlands;

    /// <summary>Volcanoes and islands, which the baked fields are too coarse to hold.</summary>
    public LandmarkField Landmarks { get; }

    private static readonly ConditionalWeakTable<Planet, ConcurrentDictionary<double, Lazy<(Atlas Fields, Atlas Rivers, Atlas Archetypes)>>> Baked = new();

    /// <summary>The baked fields of a planet. They are only read, so everyone who asks about it shares them.</summary>
    private static (Atlas Fields, Atlas Rivers, Atlas Archetypes) AtlasesOf(Planet planet, double riverThreshold)
        => Baked.GetOrCreateValue(planet).GetOrAdd(riverThreshold, _ => new Lazy<(Atlas, Atlas, Atlas)>(() =>
        {
            Atlas fields, rivers, archetypes;
            using (var f = FieldTexture.BakeFields(planet, HydraulicErosion.For(planet))) fields = new Atlas(f);
            var smoothed = RiverGeometry.Smooth(planet.BuildRiverPolylines(riverThreshold), planet.Options.Seed);
            using (var r = FieldTexture.BakeRivers(smoothed)) rivers = new Atlas(r);
            using (var a = FieldTexture.BakeArchetypes(planet)) archetypes = new Atlas(a);
            return (fields, rivers, archetypes);
        })).Value;

    public SurfaceQuery(Planet planet, RenderOptions options, double riverThreshold = 0.35)
        : this(planet, options, riverThreshold, LandmarkField.For(planet)) { }

    internal SurfaceQuery(Planet planet, RenderOptions options, double riverThreshold, LandmarkField landmarks)
    {
        _planet = planet;
        (_fields, _rivers, _archetypes) = AtlasesOf(planet, riverThreshold);
        Landmarks = landmarks;

        double meshFrequency = Math.Sqrt(planet.RegionCount) / 2.0;
        _detailFrequency = Math.Max(4.0, meshFrequency * options.DetailFrequencyScale);
        _detailAmplitude = options.DetailAmplitude;
        _ridged = Math.Clamp(options.DetailRidged, 0, 1);
        _reliefScale = HeightScale * Math.Clamp(options.SurfaceRelief, 0.25, 8);
        _amplitudes = ContinuousTerrain.AmplitudeTable();
        _octaveShape = Landforms.OctaveShape(_detailFrequency);
        _octaveCarve = Landforms.OctaveCarve(_detailFrequency);
        _octaveForm = Landforms.OctaveForm(_detailFrequency);
        _coastOctaves = Landforms.CoastOctaves(_detailFrequency);
        ShorelineOctaves = Landforms.OctaveForCell(_detailFrequency, Landforms.CoastFinest);
        _mountains = Math.Max(0, options.MountainRelief);
        _cliffs = Math.Max(0, options.CliffRelief);
        _erosion = Math.Max(0, options.ErosionRelief);
        _lowlands = Math.Max(0, options.LowlandRelief);
    }

    /// <summary>
    /// Octaves needed before a sample knows where the sea is, down to the coastline's finest coves.
    /// Fewer, and a query puts the waterline somewhere other than where it is drawn.
    /// </summary>
    public int ShorelineOctaves { get; }

    /// <summary>Full surface state at a direction. <paramref name="octaves"/> caps the detail.</summary>
    public SurfaceSample Sample(Vec3 direction, double octaves = ContinuousTerrain.MaxOctaves)
    {
        Vec3 dir = direction.Normalized();
        double elevation = ElevationAt(dir, octaves, out double coast, out double rocky);

        // Slope by FORWARD difference at ~50 m, not central. Central is the better estimator, but
        // it costs four extra height evaluations against two, and this is called once per candidate
        // prop across tens of thousands of them -- the difference decides whether a forest appears
        // in a frame or in ten seconds. At 50 m the two agree well within the slope thresholds
        // anything downstream tests against.
        Vec3.TangentFrame(dir, out Vec3 east, out Vec3 north);
        double eps = 50.0 / PlanetRadiusMeters;
        double ge = ElevationAt((dir + east * eps).Normalized(), octaves) - elevation;
        double gn = ElevationAt((dir + north * eps).Normalized(), octaves) - elevation;
        double slope = Math.Sqrt(ge * ge + gn * gn) * _reliefScale / eps;

        var f = _fields.Sample(dir);
        double baseElev = f.R * 2 - 1;
        double moisture = Math.Clamp(f.G, 0, 1);
        double lapse = _planet.Options.TemperatureLapseRate;
        double temperature = Math.Clamp(f.B - lapse * (Math.Max(0, elevation) - Math.Max(0, baseElev)), 0, 1);

        var a = _archetypes.Sample(dir);
        Raised raised = RaisedAt(dir, octaves);
        return new SurfaceSample(
            elevation,
            elevation * _reliefScale * PlanetRadiusMeters,
            slope,
            Biomes.Classify(elevation, moisture, temperature),
            moisture, temperature,
            a.R, a.G, a.B, a.A,
            coast, rocky, raised.Ash, raised.Heat);
    }

    /// <summary>
    /// What the bedrock is, as the terrain shader's <c>lith</c>: dark volcanics from 0.18 up, chalk and
    /// limestone from -0.20 down.
    /// </summary>
    public double Lithology(Vec3 direction)
    {
        Span<float> cell = stackalloc float[Landforms.MacroCount * 3], frac = stackalloc float[Landforms.MacroCount * 3];
        Landforms.ComputeAnchors(direction.Normalized(), _planet.Options.Seed, cell, frac);
        return GradientNoise(cell[0] + 37, cell[1] + 11, cell[2] + 5, frac[0], frac[1], frac[2]);
    }

    private double BaseElevation(Vec3 dir) => _fields.Sample(dir).R * 2 - 1;

    private double FinestCell(double octaves) => PlanetRadiusMeters / (_detailFrequency * Math.Pow(2, octaves));

    private Raised RaisedAt(Vec3 dir, double octaves) => Landmarks.At(dir, BaseElevation(dir), FinestCell(octaves));

    /// <summary>The shader's <c>elevAt</c>, evaluated at the point itself (zero camera offset).</summary>
    public double ElevationAt(Vec3 dir, double octaves = ContinuousTerrain.MaxOctaves)
        => ElevationAt(dir, octaves, out _, out _);

    /// <summary>
    /// Elevation together with the coast it was shaped by: signed metres to the waterline (+ inland)
    /// and how rocky the shore is, 0 for a beach to 1 for a cliff.
    /// </summary>
    public double ElevationAt(Vec3 dir, double octaves, out double coastMeters, out double rockiness)
    {
        double unit = _reliefScale * PlanetRadiusMeters;     // rendered metres per field unit
        double rel = unit / Landforms.ReferenceUnitMeters;   // landforms are authored at the default relief
        double finest = FinestCell(octaves);
        Raised raised = RaisedAt(dir, octaves);
        Country k = CountryAt(dir, raised);
        double valley = _rivers.Sample(dir).R, openness = Landforms.Openness(valley);
        Vec3 bend = WarpAt(dir);

        // Far enough above the sea the coast has no say, and most land is.
        double damp = 1, broad = 0, bay = 0, zc = (k.Base - 0.05 * valley) * unit;
        bool upland = k.Base > Landforms.UplandBase;
        if (!upland) zc = CoastElevation(dir, raised.Base, k, bend, octaves, out damp, out broad, out bay) * unit;

        bool near = Math.Abs(zc) < Landforms.CoastBand && finest <= 2000;
        double wobble = 0, ripple = near ? ShoreNoise(dir, bend, octaves, out wobble) * damp * k.CoastAmplitude * openness * unit : 0;

        // ---- tablelands ----
        // Inland mountains have no room for them. By the sea they are what the coast's cliffs are cut
        // from, and there they stand as they are: the sea does the cutting.
        double shoreward = near ? 1 - Smoothstep(80, 330, zc) : 0;
        double room = Smoothstep(0.35, 1.0, openness) * _cliffs;   // rivers keep their valleys
        double level = k.Level * room
                     * Lerp(1 - 0.95 * Smoothstep(0.45, 0.95, k.Massif) * (1 - k.Strata), 1, shoreward);
        level *= Smoothstep(0.08, 0.45, level) * rel;
        double lower = Landforms.TableLower * level, upper = Landforms.TableUpper * level;
        double bedrock = Smoothstep(0.15, 0.6, k.Strata);   // canyon country, with steps of its own
        double plateau = Plateau(k, lower, upper, Smoothstep(-0.12, 0.12, k.Lowland) * (1 - shoreward),
                                 Landforms.CanyonDepth * rel * room * bedrock * (1 - shoreward), out Vec3 rise);
        double table = plateau * shoreward, start = plateau - table;
        double cliffs = Smoothstep(Landforms.TableOnset - 0.12, Landforms.TableOnset, k.Table) * (1 - shoreward) * Math.Min(1, lower / 80) * (1 - bedrock);
        Ground g = zc > 0 || near ? GroundAt(dir, k, bend, octaves, start, rise * (1 - shoreward), Math.Max(0.75 * cliffs, 0.35 * bedrock * (1 - shoreward)) * _erosion) : default;

        // ---- the sea cliffs mountain country ends in ----
        // Where a mountainside already runs steeply into the water it needs no wall at its foot, and
        // elsewhere the wall rises and dies away along the shore, down to a beach.
        double steepCoast = 130 * rel * _cliffs * Smoothstep(0.35, 0.8, k.Massif) * Smoothstep(-0.10, 0.10, k.Lowland)
                          * Smoothstep(-0.10, 0.55, g.Crown) * (1 - Smoothstep(0.35, 0.80, g.Slope))
                          * (1 - Smoothstep(90, 380, Math.Abs(zc)));
        double rocky = Math.Max(Smoothstep(18, 70, table), near ? Smoothstep(12, 45, steepCoast) : 0);
        // Headlands and coves of a rocky coast. They bend the height the waterline is read from, so
        // they move it along a slope it can follow; added to the distance they would cut slabs out of
        // the seabed wherever the distance itself has a crease.
        double head = Landforms.HeadlandSlope * rocky;
        zc += bay * head;

        // ---- the country inland ----
        double zl = zc;
        if (zc > 0)
        {
            double lift = Landforms.CoastLift * 0.5 * _detailAmplitude * k.CoastAmplitude;
            double zi = (k.Base - 0.05 * valley) * unit + (g.Height + lift * unit) * openness;
            // Near a tableland, whatever the water left of it gets walls, and so do the hills in front
            // that are as high.
            if (cliffs > 0 && lower > 1)
            {
                double worn = start + g.Bold;
                zi += (Scarps(worn, lower, upper, g.Slope, 0.9 * k.Soft, finest) - worn) * cliffs * openness;
            }
            // Counted from the threshold: a hundredth of a dune is already a step metres high.
            if (k.Dunes > 0.01) zi += DuneHeight(dir, g.Crown, finest) * Math.Clamp(0.75 + 1.3 * k.Canyon, 0.25, 1.4) * (k.Dunes - 0.01) / 0.99 * rel * _lowlands;
            if (k.Strata > 0.01)
            {
                // Canyon country is stepped along level beds of rock, so that whatever stands between two
                // canyons is a flat cap over sheer walls.
                zi = Lerp(zi, Mesas(zi, 240 * rel, g.Slope, finest), bedrock * Smoothstep(50, 400, zi));
            }
            if (upland)
            {
                zl = zi;
            }
            else
            {
                // Plains keep clear of the sea, and ranges come down to it over the width of a
                // foothill: handing over by the height of the coast alone would build a wall along
                // every inlet.
                // The limit follows the coast's height by the water and only its largest shapes
                // behind, or every small ridge in it would come out as a fin more than twice as steep.
                double reach = Lerp(zc, broad * unit, Smoothstep(80, 350, zc));
                zi = -SoftMax(-SoftMax(zi, 12 + 0.6 * Math.Min(zc, 400), 25), -60 - reach * (2.4 + reach / 1200), 60);
                double own = Smoothstep(5, 130, zc) * Smoothstep(0, 450, broad * unit);
                // What stands in front has its own gullies.
                double most = 0.4 * zc;
                zl = Lerp(zc + g.Fine * most / (most + Math.Abs(g.Fine) + 1e-3) * Smoothstep(10, 60, zc), zi, own);
            }
        }

        // ---- distance to the waterline ----
        double d, wander = 0;
        if (!near)
        {
            d = zc / 0.03;
        }
        else
        {
            Vec3.TangentFrame(dir, out Vec3 east, out Vec3 north);
            double At(Vec3 axis, double step)
            {
                Vec3 p = (dir + axis * (step / PlanetRadiusMeters)).Normalized();
                double e = CoastElevation(p, RaisedAt(p, octaves).Base, k, WarpAt(p), octaves, out _, out _, out double b) * unit;
                return (e + b * head - zc) / step;
            }
            double Slope(double step)
            {
                double ge = At(east, step), gn = At(north, step);
                return Math.Sqrt(ge * ge + gn * gn);
            }
            // On top of a knoll or along a low spit the slope all but vanishes. Under a cliff that would
            // read as being far inland, and a needle or a fin of rock would stand there; a longer step
            // sees over the edge.
            double steepness = Slope(Lerp(60, 150, rocky));
            // Behind a cliff, the higher the ground the less a steep spot on it says about how near the
            // sea is.
            double far = Math.Abs(zc) / 70;
            steepness = Math.Clamp(steepness, Lerp(0.004, 0.022, rocky), Lerp(1.4, Math.Max(1.4 / (1 + far * far * far), 0.03), rocky));
            wander = wobble * Lerp(14, 50, rocky);
            d = zc / steepness + wander;
            if (zc < 0) d = Lerp(d, Math.Min(d, -raised.Offshore), raised.Away);
        }

        double cove = Smoothstep(60, 170, -bay) * rocky;
        double height = Math.Max(table, steepCoast);
        height *= Math.Clamp(1.9 + 1.1 * g.Crown, 0.8, 2.5);
        height = -SoftMax(-height, -360 * rel, 80);

        // Stacks: pillars the sea has cut off from a rocky coast. They are land, so they enter the
        // distance itself and the water treats them as it does any other shore.
        double stack = -1000, ashore = d;
        if (near && rocky > 0.05)
        {
            // Held to a belt off the shore by the depth, which is smooth where the distance is not.
            stack = g.Stack + 0.3 * g.Notch - 60 * (1 - rocky) - 60 * Smoothstep(0.0, 0.35, 0.10 - g.Crown)
                    - 3 * Math.Max(-zc - 24, 0) - 1.5 * Math.Max(d + 22, 0);
            d = Lerp(d, Math.Max(d, stack), Smoothstep(-40, -12, stack));
        }
        rocky = Lerp(rocky * (1 - 0.85 * cove), 1, Smoothstep(-30, -5, stack));

        double ad = Math.Abs(d);
        double beach = d > 0
            ? Landforms.BeachSlope * Math.Min(d, 28) + 0.016 * Math.Max(d - 28, 0)
            : -Landforms.BeachSlope * Math.Min(ad, 22) - 0.026 * Math.Max(ad - 22, 0)
              + 0.45 * Math.Exp(-(ad - 58) * (ad - 58) / 225);
        double rock = d > 0
            ? 0.35 * Math.Min(d, 8) + 0.03 * Math.Max(d - 8, 0)
            : -0.8 * Math.Min(ad, 7) - 0.09 * Math.Max(ad - 7, 0);
        double shore = Lerp(beach, rock, rocky);
        // Where the land climbs steeply there is no room for a beach behind the beach.
        double inland = Math.Max(Smoothstep(70, 260, ad), Smoothstep(6, 30, zc) * (1 - rocky)), z;
        if (d > 0)
        {
            z = Lerp(shore, zl, inland);
        }
        else
        {
            // The sea bed goes over from the shore's own profile to the country's by its depth, which is
            // smooth, and not by the distance, which jumps where two shores are equally near.
            double shelf = Math.Min(-shore, 9);
            z = -shelf - Math.Max(-zl - shelf, 0) * Smoothstep(2, 60, -zl) * Smoothstep(0, 120, ad);
            // The finer octaves roughen it by a share of its depth, or shoals would stand far out.
            ripple *= -0.4 * z / (Math.Abs(ripple) - 0.4 * z + 1e-3);
        }

        // The wall keeps to the shore's larger shapes: following the finest wobble as well, it would
        // stand on every point of it as a fin.
        double up = Cliff(height, ashore - wander - Lerp(4, 34, cove), Math.Max(ashore - 3, 0), g, cove, finest, out double face);
        if (stack > 4)
        {
            // Sheer walls on a wave-cut shelf, under a broken, more or less level top: as high as the
            // cliff behind lets it be, and a narrow one lower than that.
            double tall = height * Math.Clamp(0.26 + 0.010 * g.Notch, 0.12, 0.55);
            double steep = Math.Min(5, tall / (4 * finest)), show = LedgesShow(1 / steep, finest);
            double climb = steep * (stack - 4), fray = 0.5 * (stack - 4);
            climb = steep * Math.Max(stack - 4 + Math.Clamp((0.9 + 1.2 * show * Sway(climb)) * g.Blocks, -fray, fray), 0);
            climb = -SoftMax(-climb, -tall, 0.12 * tall + 0.01);
            up = Math.Max(up, Bedded(climb, 0.5 * show));
            face = Math.Max(face, Smoothstep(4, 8, stack));
        }
        z += up;

        double rough = ripple * Smoothstep(4, 50, ad) * (d > 0 ? 1 - inland : 1)
                     + g.Crag * (0.6 * face + (0.36 + 0.25 * k.Massif + 0.9 * Smoothstep(0.15, 0.8, g.Slope))
                                              * (1 - 0.99 * k.Dunes) * Smoothstep(20, 120, d));
        double least = 0.35 * (d > 0 ? Math.Min(shore, 3) : z);
        z = d > 0 ? Math.Max(z + rough, least) : Math.Min(z + rough, least);

        coastMeters = Math.Clamp(d, -2000, 2000);
        rockiness = rocky;
        return z / unit;
    }

    // ---- the pieces, named and ordered as in the shader -------------------------------------

    private readonly record struct Country(
        double Base,                                    // tectonic elevation, field units
        double CoastAmplitude,                          // relief of the octaves that place the coast
        double Amplitude, double Ridge,                 // relief inland, rounded (0) .. crested (1)
        double Massif,                                  // 0 plains .. 1 mountain country
        double Mountain, double Badland, double Valley, // what running water has cut here
        double Hills, double Dunes, double Strata,
        double Table, Vec3 TableRise,                   // tableland mask, and its gradient per metre
        double Canyon, Vec3 CanyonRise,                 // canyons run along this one's zero lines
        double Soft,                                    // sheer escarpments (0) .. gradual ones (1)
        double Broken,                                  // how much plain noise is left between the gullies
        double Lowland,                                 // what the plains are like: hills (-) .. valleys (+)
        double Level);                                  // how much of a tableland this country allows

    /// <summary>The inland ground and everything its octaves shape besides, all in metres but Crown.</summary>
    private readonly record struct Ground(
        double Height, double Scarp, double Notch, double Turn, double Blocks, double Crag, double Crown, double Stack, double Slope,
        double Fine,    // what the octaves too small for the broad coast add to the height
        double Bold);   // what everything but the broad swells adds to the height it started from

    private Country CountryAt(Vec3 dir, in Raised raised)
    {
        double baseElev = raised.Base;
        var arch = _archetypes.Sample(dir);
        double rolling = Math.Clamp(1 - (arch.R + arch.G + arch.B + arch.A), 0, 1);
        double rough = Lerp(0.30, 1.35, Smoothstep(-0.05, 0.55, baseElev));

        Span<float> cells = stackalloc float[Landforms.MacroCount * 3], fracs = stackalloc float[Landforms.MacroCount * 3];
        Landforms.ComputeAnchors(dir, _planet.Options.Seed, cells, fracs);
        static Noise Macro(ReadOnlySpan<float> cell, ReadOnlySpan<float> frac, int i)
            => Noised(cell[i * 3], cell[i * 3 + 1], cell[i * 3 + 2], frac[i * 3], frac[i * 3 + 1], frac[i * 3 + 2]);
        Noise n0 = Macro(cells, fracs, 0), n1 = Macro(cells, fracs, 1), n2 = Macro(cells, fracs, 2), n3 = Macro(cells, fracs, 3);

        double range = Smoothstep(-0.05, 0.33, n0.v + 0.45 * Math.Max(baseElev, 0));
        double sand = Smoothstep(0.25, 0.60, arch.G);
        double massif = range * (1 - 0.92 * sand) * (1 - 0.95 * arch.B) * raised.Massif;

        // Which way a mask rises, per metre, turned back from its own lattice into the world.
        Vec3 Rise(Noise n, int i)
        {
            (double x, double y, double z) v = (n.dx, n.dy, n.dz);
            for (int turn = 0; turn <= i; turn++) v = RotateBack(v);
            return new Vec3(v.x, v.y, v.z) * (Landforms.MacroFrequency(i) / PlanetRadiusMeters);
        }
        Vec3 rise1 = Rise(n1, 1), rise2 = Rise(n2, 2);

        double plains = (1 - massif) * (1 - sand) * (1 - arch.B) * raised.Amplitude;
        double dissected = Smoothstep(-0.06, 0.22, n3.v);
        double mountain = Math.Max(massif * (1 - arch.B - arch.A), 0) * _erosion;

        return new Country(baseElev,
            1.10 * rough * Lerp(0.6, 1.25, range) * raised.Amplitude,
            (0.75 * rolling + 0.75 * arch.R + 0.20 * arch.G + 0.20 * arch.B + 0.75 * arch.A) * rough * Lerp(0.8, 1.0, massif) * raised.Amplitude,
            Math.Clamp(_ridged * 0.2 * rolling + 0.75 * arch.R + 0.25 * arch.B + 0.5 * arch.A, 0, 1),
            massif, mountain, arch.A * _erosion * raised.Amplitude,
            (0.25 * plains + 0.95 * plains * dissected + 0.9 * arch.B * raised.Amplitude) * _lowlands,
            plains * Smoothstep(-0.02, 0.18, -n3.v) * _lowlands,
            sand * raised.Amplitude, arch.B,
            n1.v + 0.30 * n2.v + 0.10 * arch.B, rise1 + rise2 * 0.30,
            n2.v, rise2,
            Smoothstep(0.10, 0.35, Math.Abs(n0.v - n1.v)),
            Lerp(0.7, 0.2, Math.Min(mountain + arch.A + arch.B, 1)) * (1 - 0.98 * sand), n3.v,
            (1 - arch.R) * (1 - sand) * (1 - 0.7 * arch.A) * (1 + 0.4 * arch.B) * raised.Table);
    }

    /// <summary>How many octaves a question that asks for so many has anything of.</summary>
    private static int Asked(double octaves) => Math.Clamp((int)Math.Ceiling(octaves), 0, ContinuousTerrain.MaxOctaves);

    /// <summary>The slow noise whose gradient bends the detail lattices.</summary>
    private Vec3 WarpAt(Vec3 dir)
    {
        Span<float> cell = stackalloc float[3], frac = stackalloc float[3];
        ContinuousTerrain.WarpAnchor(dir, _detailFrequency, _planet.Options.Seed, cell, frac);
        var n = Noised(cell[0], cell[1], cell[2], frac[0], frac[1], frac[2]);
        return new Vec3(n.dx, n.dy, n.dz);
    }

    /// <summary>
    /// Elevation from the octaves that place the coastline: tectonic base, detail, mountains.
    /// <paramref name="damp"/> is how far their slope has worn down the finer ones,
    /// <paramref name="broad"/> the same elevation from the largest of them alone, and
    /// <paramref name="bay"/> the headlands (+) and coves (-) a rocky coast has, in metres.
    /// </summary>
    private double CoastElevation(Vec3 dir, double baseElev, in Country k, Vec3 bend, double octaves,
                                  out double damp, out double broad, out double bay)
    {
        // On the stack, and no more than was asked for: this is asked a hundred thousand times a second.
        int asked = Math.Min(Asked(octaves), _coastOctaves) * 3;
        Span<float> cell = stackalloc float[asked], frac = stackalloc float[asked];
        ContinuousTerrain.ComputeAnchors(dir, _detailFrequency, _planet.Options.Seed, cell, frac);

        // Float, not double, for everything that feeds the lattice. The GPU accumulates dq through
        // its doublings in float, so by the fine octaves its coordinate has ~1e-4 of resolution and
        // the low bits of the anchor fraction are simply gone. Computing this more accurately on
        // the CPU produces a *different* landscape -- correct arithmetic, wrong answer -- and props
        // placed by it would sit metres off the ground the player walks on. Parity beats precision.
        float qx = (float)(bend.X * Landforms.CoastWarp), qy = (float)(bend.Y * Landforms.CoastWarp),
              qz = (float)(bend.Z * Landforms.CoastWarp);
        double low = 0, peaks = 0, largeLow = 0, largePeaks = 0, dsx = 0, dsy = 0, dsz = 0, crest = 1;
        double size = PlanetRadiusMeters / _detailFrequency;
        damp = 1;
        bay = 0;
        for (int i = 0; i < _coastOctaves; i++)
        {
            double w = Math.Clamp(octaves - i, 0, 1);
            if (w <= 0) break;
            var n = Noised(cell[i * 3], cell[i * 3 + 1], cell[i * 3 + 2], frac[i * 3] + qx, frac[i * 3 + 1] + qy, frac[i * 3 + 2] + qz);
            // Erosion-shaped: the accumulated gradient damps later octaves, so slopes are smooth and
            // crests crisp.
            dsx += n.dx * _amplitudes[i] * 0.25;
            dsy += n.dy * _amplitudes[i] * 0.25;
            dsz += n.dz * _amplitudes[i] * 0.25;
            damp = 1 / (1 + dsx * dsx + dsy * dsy + dsz * dsz);
            double ax = Math.Abs(n.v), r = Math.Max(1 - 1.9 * ax, 0);
            low += _amplitudes[i] * w * (1 - 2 * ax) * damp;
            peaks += _octaveShape[i * 4] * w * r * r * crest;
            bay += _octaveForm[i * 4 + 2] * w * n.v;
            if (size >= Landforms.BroadCell) (largeLow, largePeaks) = (low, peaks);
            size *= 0.5;
            crest = Math.Clamp(r * r * 2.2, 0, 1);
            (qx, qy, qz) = RotateOctaveF(qx * 2, qy * 2, qz * 2);
        }

        double valley = _rivers.Sample(dir).R, openness = Landforms.Openness(valley);
        double tectonic = baseElev - 0.05 * valley;
        double relief = 0.5 * _detailAmplitude * k.CoastAmplitude * openness, range = _mountains * k.Massif * openness;
        double Whole(double l, double p)
        {
            double e = tectonic + l * relief;
            return e + p * range * Smoothstep(-0.003, 0.012, e);
        }
        broad = Whole(largeLow, largePeaks);
        return Whole(low, peaks);
    }

    /// <summary>
    /// The octaves too fine to place the coast, as the seabed and the back of the beach see them.
    /// <paramref name="wobble"/> is what the coarsest of them do to the waterline.
    /// </summary>
    private double ShoreNoise(Vec3 dir, Vec3 bend, double octaves, out double wobble)
    {
        int asked = Asked(octaves) * 3;
        Span<float> cell = stackalloc float[asked], frac = stackalloc float[asked];
        ContinuousTerrain.ComputeAnchors(dir, _detailFrequency, _planet.Options.Seed, cell, frac);
        float qx = (float)(bend.X * Landforms.CoastWarp), qy = (float)(bend.Y * Landforms.CoastWarp),
              qz = (float)(bend.Z * Landforms.CoastWarp);
        double sum = 0;
        wobble = 0;
        for (int i = 0; i < ContinuousTerrain.MaxOctaves; i++)
        {
            double w = Math.Clamp(octaves - i, 0, 1);
            if (w <= 0) break;
            if (i >= _coastOctaves)
            {
                double n = GradientNoise(cell[i * 3], cell[i * 3 + 1], cell[i * 3 + 2],
                                         frac[i * 3] + qx, frac[i * 3 + 1] + qy, frac[i * 3 + 2] + qz);
                sum += _amplitudes[i] * w * (1 - 2 * Math.Abs(n));
                wobble += _octaveShape[i * 4 + 2] * w * n;
            }
            (qx, qy, qz) = RotateOctaveF(qx * 2, qy * 2, qz * 2);
        }
        return sum * 0.5 * _detailAmplitude;
    }

    /// <summary>
    /// The tablelands at a point, metres, as the ramp they would be had nothing worn them: two steps up
    /// from the plain, and the gorges through them. Running water cuts this like any other slope, and only
    /// then do its walls stand up (<see cref="Scarps"/>, <see cref="Mesas"/>). That is what gives an escarpment its bays, spurs
    /// and outliers; a wall built along the edge of a mask is a cake.
    /// <paramref name="rise"/> is its gradient, metres per metre.
    /// </summary>
    private static double Plateau(in Country k, double lower, double upper, double gorges, double canyons, out Vec3 rise)
    {
        double t1 = Math.Clamp((k.Table - Landforms.TableOnset) / Landforms.TableRamp, 0, 1);
        double t2 = Math.Clamp((k.Table - Landforms.TableOnset - Landforms.TableTier) / Landforms.TableRamp, 0, 1);
        double top = lower * t1 * t1 * (3 - 2 * t1) + upper * t2 * t2 * (3 - 2 * t2);
        double climb = (lower * 6 * t1 * (1 - t1) + upper * 6 * t2 * (1 - t2)) / Landforms.TableRamp;
        // A gorge follows a contour of its own noise, a V with a rounded floor.
        double off = Math.Sqrt(k.Canyon * k.Canyon + 0.0004), v = Math.Clamp((off - 0.02) / Landforms.GorgeWidth, 0, 1);
        double keep = 1 - gorges * (1 - v) * (1 - v);
        rise = k.TableRise * (climb * keep)
             + k.CanyonRise * ((top * gorges + canyons) * 2 * (1 - v) / Landforms.GorgeWidth * k.Canyon / off);
        return top * keep - canyons * (1 - v) * (1 - v);
    }

    /// <summary>
    /// The share of a step's height the ground it is made from climbs under the wall, where that ground
    /// slopes by <paramref name="slope"/>. It says how wide on the map the wall comes out: no steeper than
    /// three up for one across, and wide enough for features of <paramref name="finest"/> metres.
    /// </summary>
    private static double WallShare(double height, double slope, double finest)
        => Math.Clamp(slope * Math.Max(8 * finest / Math.Max(height, 1), 0.22), 0.06, 0.6);

    /// <summary>
    /// What a worn plateau of two steps looks like, given how high the worn ramp stands and how steep: a
    /// slope of debris, the wall, and a cap that is all but level.
    /// </summary>
    private static double Scarps(double z, double lower, double upper, double slope, double soft, double finest)
    {
        double Step(double t, double height)
        {
            if (t <= 0 || t >= 1) return t;
            double wall = WallShare(height, slope, finest);
            double climb = 0.30 * Smoothstep(0, 0.40, t) + 0.62 * Smoothstep(0.36, 0.36 + wall, t) + 0.08 * t;
            return Lerp(climb, t, soft);
        }
        if (z <= 0 || z >= lower + upper) return z;
        return z < lower ? lower * Step(z / lower, lower) : lower + upper * Step((z - lower) / upper, upper);
    }

    /// <summary>
    /// The profile of a cliff <paramref name="height"/> metres tall, <paramref name="inside"/> metres
    /// behind its foot: a face cut into buttresses and gullies, over a slope of fallen rock that
    /// starts <paramref name="apron"/> metres back and stands highest below the gullies that feed it.
    /// Never steeper than ground whose smallest features are <paramref name="finest"/> metres can
    /// show: from afar a sheerer one breaks up into teeth.
    /// </summary>
    private static double Cliff(double height, double inside, double apron, in Ground g, double soft, double finest, out double face)
    {
        face = 0;
        if (height < 0.5 || (inside < -80 && apron <= 0)) return 0;
        // It ends within a couple of hundred metres however gentle it is: farther inland the distance
        // to the shore is too vague to build a slope on.
        double run = Math.Max(Math.Min(height * Lerp(Math.Clamp(0.25 - 0.20 * g.Crown, 0.20, 0.38), 0.9, soft), 130), Math.Max(6, 6 * finest));
        double room = Math.Max(apron, 0), cut = g.Notch * Math.Min(1, height / 60);
        // Gullies open upwards, and every bed of the rock has broken back in its own places: a face
        // whose outline is the same at every height looks extruded.
        double t = Smoothstep(0, 1, Math.Min(inside + 0.6 * cut, room) / run), low = Math.Min(1, height / 60);
        double show = LedgesShow(run / height, finest), sway = show * Sway(height * t);
        double turn = Math.Clamp(0.5 * g.Turn * low, -0.45 * run, 0.45 * run);
        double back = Math.Min(inside + cut * (0.65 + 0.7 * t) * (1 + 0.4 * sway) + turn * (2 * t - 1)
                               + Math.Clamp((0.5 + 1.2 * sway) * g.Blocks * low, -0.25 * run, 0.25 * run), room);
        t = Smoothstep(0, 1, back / run);
        face = 4 * t * (1 - t);
        // A bench part of the way up a high face, that climbs, dips, widens and dies out along it.
        double bench = Math.Clamp(1.2 * g.Turn + 0.3 * g.Notch, 0, 28) * (1 - soft) * Smoothstep(60, 120, height);
        if (bench > 0)
        {
            double part = Math.Clamp((85 + 0.3 * g.Scarp + 1.3 * g.Notch - g.Turn) / height, 0.2, 0.8), bare = Smoothstep(3, 24, bench);
            double foot = Smoothstep(0, 1, back / (run * part)), head = Smoothstep(0, 1, (back - bench - run * part) / (run * (1 - part)));
            t = Lerp(t, Lerp(head, foot, part), bare);
            face = Lerp(face, 4 * Math.Max(foot * (1 - foot), head * (1 - head)), bare);
        }
        face *= 1 - 0.7 * soft;
        // Hard beds stand out as ledges, and none of them all the way along.
        double hard = Smoothstep(-0.4, 0.7, Sway(height * t) + 0.05 * (g.Notch + g.Crag));
        double wall = Bedded(height * t, show * Math.Min(1.4 * face, 1) * hard);

        double scree = Math.Min(0.60 * Math.Max(Math.Min(apron, inside + 40) + Math.Max(-cut, 0), 0),
                                height * Math.Clamp(0.05 + 0.6 * soft + 0.012 * Math.Max(-cut, 0), 0, 0.8));
        scree = Math.Min(scree, 0.8 * room);
        face *= 1 - 0.8 * Smoothstep(-8, 8, scree - wall);
        return Math.Max(wall, scree);
    }

    /// <summary>
    /// Ledges: a rise of <paramref name="z"/> metres broken into beds of uneven thickness, each a
    /// near-level step under a sheer one. They lie at the same heights all along a face, as the beds
    /// they are cut from do.
    /// </summary>
    private static double Bedded(double z, double strength)
    {
        double s = Bed(z), f = s - Math.Floor(s);
        return z + strength * BedThickness * (Smoothstep(0.35, 0.95, f) - f);
    }

    private const double BedThickness = 52;

    /// <summary>
    /// How much of a face's beds features of <paramref name="finest"/> metres can carry, 0 to 1, where
    /// the face takes <paramref name="lean"/> metres on the map for every metre up.
    /// </summary>
    private static double LedgesShow(double lean, double finest)
        => Math.Clamp(0.16 * BedThickness * lean / finest - 0.7, 0, 1);

    /// <summary>Which bed of a cliff lies <paramref name="z"/> metres up it, and how far up that bed.</summary>
    private static double Bed(double z)
    {
        double s = z / BedThickness;
        return s + 0.36 * Math.Sin(2.3 * s + 1.0);
    }

    /// <summary>A number of its own for every bed, -1 to 1, that changes over from one to the next.</summary>
    private static double Sway(double z)
    {
        double s = Bed(z), bed = Math.Floor(s);
        double Own(double b) { double h = b * 0.618034 + 0.35; return 2 * (h - Math.Floor(h)) - 1; }
        return Lerp(Own(bed), Own(bed + 1), Smoothstep(0.2, 1.0, s - bed));
    }

    /// <summary>
    /// Beds of rock every <paramref name="step"/> metres: a slope of debris, a sheer wall, and a cap
    /// that is all but level. <paramref name="slope"/> is the ground's own.
    /// </summary>
    private static double Mesas(double z, double step, double slope, double finest)
    {
        double s = z / step, bed = Math.Floor(s), f = s - bed;
        // No two beds are equally hard, and none shows much on a steep slope, or the hillsides turn
        // into a flight of stairs.
        double hard = bed * 0.618034;
        hard -= Math.Floor(hard);
        hard = (0.35 + 0.65 * hard) * (1 - 0.8 * Smoothstep(0.6, 1.3, slope));
        double wall = WallShare(step, slope, finest);
        double climb = 0.28 * Smoothstep(0, 0.36, f) + 0.62 * Smoothstep(0.30, 0.30 + wall, f) + 0.10 * f;
        return (bed + Lerp(f, climb, hard)) * step;
    }

    private static double SoftMax(double a, double b, double k)
    {
        double h = Math.Clamp(0.5 + 0.5 * (a - b) / k, 0, 1);
        return Lerp(b, a, h) + k * h * (1 - h);
    }

    /// <summary>
    /// Dunes: trains of waves across the wind, each a long climb to a crest and a slip face behind it.
    /// Where two trains fall out of step a crest ends, and the dunes there are low. <paramref name="sway"/>
    /// bends the crests into bows, -1 to 1.
    /// </summary>
    private double DuneHeight(Vec3 dir, double sway, double finest)
    {
        Span<float> cell = stackalloc float[Landforms.Dunes.Length * 3], frac = stackalloc float[Landforms.Dunes.Length * 3];
        Landforms.ComputeDuneAnchors(dir, _planet.Options.Seed, cell, frac);
        double eq = Math.Max(Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y), 1e-5), turn = 2 * Math.PI * Landforms.DuneTrain;
        double sum = 0, open = 1;
        for (int i = 0; i < Landforms.Dunes.Length; i++)
        {
            var dune = Landforms.Dunes[i];
            double w = Math.Clamp(Math.Log2(dune.Wave / finest) - 1.5, 0, 1);
            if (w <= 0) break;
            var (c, s) = Rills(cell[i * 3], cell[i * 3 + 1], cell[i * 3 + 2], frac[i * 3], frac[i * 3 + 1], frac[i * 3 + 2],
                               -dir.Y / eq * turn, dir.X / eq * turn, 0);
            double t = Math.Atan2(s, c) / (2 * Math.PI) + (0.75 + 0.5 * i) * sway;
            t -= Math.Floor(t);
            double slip = Math.Max(dune.Slip, 2.5 * finest / dune.Wave);
            double climb = t / (1 - slip), lee = (1 - t) / slip;
            double up = climb < 1 ? Lerp(climb, climb * climb * (3 - 2 * climb), 0.6) : lee;
            sum += w * dune.Height * open * Math.Min(c * c + s * s, 1) * up;
            // Nothing rides on a slip face: the sand runs down it.
            open *= Lerp(1, climb < 1 ? Smoothstep(0, 0.25, climb) : 0, w);
        }
        return sum;
    }

    /// <summary>
    /// Gullies: stripes of waves lying across a vector that holds the direction
    /// along the contour times the wavenumber. Each lattice corner carries its own wave train and
    /// they are blended, so stripes bend with the slope, join and end. Returns the blended phase as
    /// (cos, sin).
    /// </summary>
    private static (double c, double s) Rills(float cbx, float cby, float cbz, float x, float y, float z,
                                              double sx, double sy, double sz)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), iz = MathF.Floor(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
        double uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        double c = 0, s = 0;
        for (int i = 0; i < 8; i++)
        {
            int ox = i & 1, oy = (i >> 1) & 1, oz = i >> 2;
            var j = Hash3(Mod(cbx + ix + ox, PeriodF), Mod(cby + iy + oy, PeriodF), Mod(cbz + iz + oz, PeriodF));
            double phase = (fx - ox - 0.45 * j.x) * sx + (fy - oy - 0.45 * j.y) * sy + (fz - oz - 0.45 * j.z) * sz;
            double w = (ox == 1 ? ux : 1 - ux) * (oy == 1 ? uy : 1 - uy) * (oz == 1 ? uz : 1 - uz);
            c += w * Math.Cos(phase);
            s += w * Math.Sin(phase);
        }
        double m = Math.Sqrt(0.9 * (c * c + s * s) + 0.1);
        return (c / m, s / m);
    }

    /// <summary>
    /// The ground inland, away from the coast: broad relief, mountain ridges, isolated hills, and the
    /// gullies running water has cut into all of them. It is built on a <paramref name="start"/> that
    /// rises by <paramref name="rise"/>, and is cut at least as much as <paramref name="wear"/> says.
    /// </summary>
    private Ground GroundAt(Vec3 dir, in Country k, Vec3 bend, double octaves, double start, Vec3 rise, double wear)
    {
        int asked = Asked(octaves) * 3;
        Span<float> cell = stackalloc float[asked], frac = stackalloc float[asked];
        ContinuousTerrain.ComputeAnchors(dir, _detailFrequency, _planet.Options.Seed, cell, frac);
        float qx = (float)(bend.X * Landforms.GroundWarp), qy = (float)(bend.Y * Landforms.GroundWarp),
              qz = (float)(bend.Z * Landforms.GroundWarp);

        double unit = _reliefScale * PlanetRadiusMeters, rel = unit / Landforms.ReferenceUnitMeters;
        double relief = 0.5 * _detailAmplitude * k.Amplitude * unit, peaks = _mountains * k.Massif * unit;
        double perMeter = _detailFrequency / PlanetRadiusMeters;   // lattice cells per metre, this octave
        // An escarpment is worn like a mountainside, but between rounded shoulders and flat floors.
        double mountain = Math.Max(k.Mountain, wear), cut = Math.Max(mountain + k.Badland + k.Valley, 1e-4);
        double sharp = (k.Mountain + 0.5 * k.Badland) / cut;
        double onset = (0.42 * mountain + 0.32 * k.Badland + 0.05 * k.Valley) / cut + 1e-3;

        double height = start, coarse = 0, scarp = 0, notch = 0, turn = 0, blocks = 0, crag = 0, crown = 0, stack = -1000, steepness = 0, crease = 1e6, broad = 0;
        double dsx = 0, dsy = 0, dsz = 0, damp = 1, crest = 1, floor = 1;
        // How fast that slope may be turning about, per metre: a rough bound, from the shapes that made it.
        double bent = rise.Length / 2500;
        // The slope so far and the vertical, both in the current octave's rotated lattice frame.
        (double x, double y, double z) g = (rise.X, rise.Y, rise.Z), up = (dir.X, dir.Y, dir.Z);

        for (int i = 0; i < ContinuousTerrain.MaxOctaves; i++)
        {
            double w = Math.Clamp(octaves - i, 0, 1);
            if (w <= 0) break;
            float cbx = cell[i * 3], cby = cell[i * 3 + 1], cbz = cell[i * 3 + 2];
            float px = frac[i * 3] + qx, py = frac[i * 3 + 1] + qy, pz = frac[i * 3 + 2] + qz;

            // Outlines and gullies need more texels than plain relief does: a wall that turns within one
            // comes out as a row of teeth.
            double hold = Math.Clamp(octaves - i - 1.25, 0, 1);
            double deepest = Math.Max(Math.Max(_octaveCarve[i * 4], _octaveCarve[i * 4 + 1]), _octaveCarve[i * 4 + 2]);
            // An octave that hardly cuts here must hardly steer the finer ones either, or the ground tears
            // along the line where its depth reaches nothing.
            double share = deepest > 0 && i > 0
                ? (_octaveCarve[i * 4] * mountain + _octaveCarve[i * 4 + 1] * k.Badland + _octaveCarve[i * 4 + 2] * k.Valley) * hold / deepest - 0.003 : 0;
            if (share > 0)
            {
                double depth = share * deepest * rel;
                share = Smoothstep(0, 0.12, share);
                // Water runs straight down the slope the coarser octaves made, so the stripes lie
                // along it; each octave then tilts the ground for the next, and side valleys join
                // their trunk at an angle.
                double du = g.x * up.x + g.y * up.y + g.z * up.z;
                double tx = g.x - up.x * du, ty = g.y - up.y * du, tz = g.z - up.z * du;
                double slope = Math.Sqrt(tx * tx + ty * ty + tz * tz);
                double inv = 1 / Math.Max(slope, 1e-6);
                double sx = (up.y * tz - up.z * ty) * inv, sy = (up.z * tx - up.x * tz) * inv, sz = (up.x * ty - up.y * tx) * inv;
                var (c, s) = Rills(cbx, cby, cbz, px, py, pz, sx * Landforms.RillWave, sy * Landforms.RillWave, sz * Landforms.RillWave);
                double steep = slope / 1.9, wet = Smoothstep(0, onset, slope);
                // Around a hollow, a top or a saddle the way down swings round within a few steps, and the
                // stripes with it, crowded together: as deep as elsewhere they would stand up as fins.
                double swing = bent * inv, turning = perMeter + 0.5 * swing;
                // Gullies start some way below a crest. Right on one the slope turns about within a few
                // metres, and stripes that followed it round would crack the ground.
                depth *= wet / (1 + steep * steep * steep * steep) * floor * Math.Min(1, 4 * perMeter / turning) * Smoothstep(0, 0.32, crease * perMeter);
                // Two half-angle curves: one pointed at the crest and round in the valley, one the
                // other way about.
                double a = Math.Sqrt(0.508 - 0.5 * c), b = Math.Sqrt(0.508 + 0.5 * c);
                double shape = sharp * (1.273 - 2 * a) + (1 - sharp) * (2 * b - 1.273);
                double slant = -0.5 * s * (sharp / a + (1 - sharp) / b) * Landforms.RillWave * depth * perMeter;
                height += depth * shape;
                g = (g.x + sx * slant, g.y + sy * slant, g.z + sz * slant);
                // Valley floors fill with what the slopes shed: no more cutting there.
                floor *= Lerp(1, Smoothstep(-0.75, 0.1, shape), Lerp(0.75, 0.25, sharp) * wet * share);
                double quick = Landforms.RillWave * turning;
                double bow = sharp * (s * s / (8 * a * a * a) - c / (2 * a)) - (1 - sharp) * (s * s / (8 * b * b * b) + c / (2 * b));
                bent += depth * quick * quick * Math.Abs(bow) + Math.Abs(slant) * swing;
                crease = Math.Min(crease, (Math.Min(a, b) + 0.6 * (1 - wet) + 1 - share) * 2 / (Landforms.RillWave * perMeter));
            }

            double nx;
            Noise n = default;
            if (i < ErosionOctaves)
            {
                n = Noised(cbx, cby, cbz, px, py, pz);
                dsx += n.dx * _amplitudes[i] * 0.25;
                dsy += n.dy * _amplitudes[i] * 0.25;
                dsz += n.dz * _amplitudes[i] * 0.25;
                damp = 1.0 / (1.0 + dsx * dsx + dsy * dsy + dsz * dsz);
                nx = n.v;
            }
            else
            {
                // Fine octaves inherit the damping but skip the derivative algebra (roughly half the
                // cost, and nothing downstream needs their slope).
                nx = GradientNoise(cbx, cby, cbz, px, py, pz);
            }

            // Rounded where the noise crosses zero: a perfectly sharp crest there runs for
            // kilometres as a ruled line, and it is the gullies' place to sharpen it. Rounded further
            // where the detail asked for is too coarse for the crest, as in the shader.
            double blunt = 0.55 * Math.Pow(2, i - octaves);
            double ax = Math.Sqrt(nx * nx + Landforms.CrestRound + blunt * blunt), da = -nx / ax;
            // A slope that stands as steep as rock can takes little more on top.
            double lean = steepness / 1.5, room = 1 / (1 + lean * lean * lean * lean);
            double r = Math.Max(1 - 1.9 * ax, 0), a0 = _amplitudes[i] * relief * w * damp * room * (i < 2 ? 1 : k.Broken);
            double pk = _octaveShape[i * 4] * _octaveForm[i * 4] * peaks * w * crest * room;
            double wave = a0 * Lerp(nx, 1 - 2 * ax, k.Ridge) + pk * r * r, swell = perMeter * Landforms.BroadCell <= 1 ? wave : 0;
            height += wave;
            double dv = a0 * Lerp(1, 2 * da, k.Ridge) + pk * 3.8 * r * da;
            crest = Math.Clamp(r * r * 2.2, 0, 1);
            crease = Math.Min(crease, (ax + 0.3 * (1 - Math.Max(k.Ridge, k.Massif))) / perMeter);

            double form = _octaveForm[i * 4 + 3] * w;
            if (i < _coastOctaves)
            {
                double h = Math.Clamp((nx - 0.16) / 0.30, 0, 1), hill = form * k.Hills * rel * room;
                height += hill * h * h * (3 - 2 * h);
                dv += hill * 6 * h * (1 - h) / 0.30;
            }
            else if (form > 0)
            {
                stack = Math.Max(stack, form * (nx - 0.36) - 200 * (1 - w));
            }
            if (i < ErosionOctaves)
            {
                bent += (7.2 * pk * (n.dx * n.dx + n.dy * n.dy + n.dz * n.dz) + 2.5 * Math.Abs(dv)) * perMeter * perMeter;
                g = (g.x + n.dx * dv * perMeter, g.y + n.dy * dv * perMeter, g.z + n.dz * dv * perMeter);
                double sheer = g.x * up.x + g.y * up.y + g.z * up.z;
                steepness = Math.Sqrt(Math.Max(g.x * g.x + g.y * g.y + g.z * g.z - sheer * sheer, 0));
            }

            double edge = Math.Sqrt(nx * nx + 0.012) - 0.25;   // narrow inward, broad outward
            scarp += _octaveShape[i * 4 + 1] * hold * edge;
            if (perMeter * 50 <= 1)
            {
                notch += _octaveCarve[i * 4 + 3] * hold * (edge + 0.06);
                if (i >= _coastOctaves) turn += _octaveCarve[i * 4 + 3] * hold * nx;
            }
            else
            {
                blocks += _octaveCarve[i * 4 + 3] * hold * nx;
            }
            crag += _octaveShape[i * 4 + 3] * w * (0.5 - 2 * Math.Abs(nx));
            crown += _octaveForm[i * 4 + 1] * w * nx;
            if (perMeter * Landforms.BroadCell <= 1) broad = height;
            coarse += swell;

            g = Rotate(g);
            up = Rotate(up);
            perMeter *= 2;
            (qx, qy, qz) = RotateOctaveF(qx * 2, qy * 2, qz * 2);
        }
        return new Ground(height, scarp, notch, turn, blocks, crag, crown, stack, steepness, height - broad, height - start - coarse);
    }

    private static (double x, double y, double z) Rotate((double x, double y, double z) v)
        => ContinuousTerrain.RotateOctave(v.x, v.y, v.z);

    /// <summary>Undoes <see cref="Rotate"/>: its columns are the shader's OCT_ROT, multiplied from the left.</summary>
    private static (double x, double y, double z) RotateBack((double x, double y, double z) v)
        => (0.62161 * v.x + 0.64647 * v.y + 0.44229 * v.z,
            -0.78333 * v.x + 0.51305 * v.y + 0.35101 * v.z,
            -0.56464 * v.y + 0.82534 * v.z);

    // Must match OCT_ROT in the shaders (column-major there, so this is m*v with the same columns).
    private static (float, float, float) RotateOctaveF(float x, float y, float z)
        => (0.62161f * x - 0.78333f * y,
            0.64647f * x + 0.51305f * y - 0.56464f * z,
            0.44229f * x + 0.35101f * y + 0.82534f * z);

    // ---- noise: exact ports of hash3 / noised / gnoiseV -------------------------------------
    // These run in float, not double, on purpose. The GPU evaluates them in float, and fract() of
    // a large product is exquisitely sensitive to precision -- computing the hash in double gives
    // a *different* hash, so the CPU would return a different (equally valid) landscape. Parity
    // matters more than precision here.

    private static Grad Hash3(float px, float py, float pz)
    {
        px = Fract(px * 0.43470f); py = Fract(py * 0.38907f); pz = Fract(pz * 0.48108f);
        // dot(p, p.yxz + 33.33): p.yxz is (y, x, z), so the second term pairs p.y with p.x and the
        // third pairs p.z with itself. Getting this swizzle wrong is silent -- the hash still looks
        // like plausible noise, it is simply a DIFFERENT field from the one the GPU draws, which is
        // exactly how it survived until an octave-by-octave comparison pinned it to octave zero.
        float dot = px * (py + 33.33f) + py * (px + 33.33f) + pz * (pz + 33.33f);
        px += dot; py += dot; pz += dot;
        return new Grad(-1 + 2 * Fract((px + py) * pz),
                        -1 + 2 * Fract((px + px) * py),
                        -1 + 2 * Fract((py + px) * px));
    }

    private static float Fract(float v) => v - MathF.Floor(v);

    private static float Mod(float a, float b) => a - b * MathF.Floor(a / b);

    private readonly record struct Noise(double v, double dx, double dy, double dz);

    /// <summary>A lattice gradient. Named x/y/z so the derivative algebra reads like the GLSL.</summary>
    private readonly record struct Grad(float x, float y, float z);

    /// <summary>Gradient noise with analytic derivatives (iq), on the anchored wrapped lattice.</summary>
    private static Noise Noised(float cbx, float cby, float cbz, float x, float y, float z)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), iz = MathF.Floor(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
        double uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        double dux = 30 * fx * fx * (fx * (fx - 2) + 1);
        double duy = 30 * fy * fy * (fy * (fy - 2) + 1);
        double duz = 30 * fz * fz * (fz * (fz - 2) + 1);

        float bx = cbx + ix, by = cby + iy, bz = cbz + iz;

        Grad G(int ox, int oy, int oz) =>
            Hash3(Mod(bx + ox, PeriodF), Mod(by + oy, PeriodF), Mod(bz + oz, PeriodF));

        var ga = G(0, 0, 0); var gb = G(1, 0, 0); var gc = G(0, 1, 0); var gd = G(1, 1, 0);
        var ge = G(0, 0, 1); var gf = G(1, 0, 1); var gg = G(0, 1, 1); var gh = G(1, 1, 1);

        double Dot(Grad g, double ax, double ay, double az) => g.x * ax + g.y * ay + g.z * az;

        double va = Dot(ga, fx, fy, fz);
        double vb = Dot(gb, fx - 1, fy, fz);
        double vc = Dot(gc, fx, fy - 1, fz);
        double vd = Dot(gd, fx - 1, fy - 1, fz);
        double ve = Dot(ge, fx, fy, fz - 1);
        double vf = Dot(gf, fx - 1, fy, fz - 1);
        double vg = Dot(gg, fx, fy - 1, fz - 1);
        double vh = Dot(gh, fx - 1, fy - 1, fz - 1);

        double k1 = vb - va, k2 = vc - va, k3 = ve - va;
        double k4 = va - vb - vc + vd;
        double k5 = va - vc - ve + vg;
        double k6 = va - vb - ve + vf;
        double k7 = -va + vb + vc - vd + ve - vf - vg + vh;

        double value = va + ux * k1 + uy * k2 + uz * k3
                     + ux * uy * k4 + uy * uz * k5 + uz * ux * k6 + ux * uy * uz * k7;

        double dx = ga.x + ux * (gb.x - ga.x) + uy * (gc.x - ga.x) + uz * (ge.x - ga.x)
                  + ux * uy * (ga.x - gb.x - gc.x + gd.x) + uy * uz * (ga.x - gc.x - ge.x + gg.x)
                  + uz * ux * (ga.x - gb.x - ge.x + gf.x)
                  + ux * uy * uz * (-ga.x + gb.x + gc.x - gd.x + ge.x - gf.x - gg.x + gh.x)
                  + dux * (k1 + uy * k4 + uz * k6 + k7 * uy * uz);
        double dy = ga.y + ux * (gb.y - ga.y) + uy * (gc.y - ga.y) + uz * (ge.y - ga.y)
                  + ux * uy * (ga.y - gb.y - gc.y + gd.y) + uy * uz * (ga.y - gc.y - ge.y + gg.y)
                  + uz * ux * (ga.y - gb.y - ge.y + gf.y)
                  + ux * uy * uz * (-ga.y + gb.y + gc.y - gd.y + ge.y - gf.y - gg.y + gh.y)
                  + duy * (k2 + uz * k5 + ux * k4 + k7 * uz * ux);
        double dz = ga.z + ux * (gb.z - ga.z) + uy * (gc.z - ga.z) + uz * (ge.z - ga.z)
                  + ux * uy * (ga.z - gb.z - gc.z + gd.z) + uy * uz * (ga.z - gc.z - ge.z + gg.z)
                  + uz * ux * (ga.z - gb.z - ge.z + gf.z)
                  + ux * uy * uz * (-ga.z + gb.z + gc.z - gd.z + ge.z - gf.z - gg.z + gh.z)
                  + duz * (k3 + ux * k6 + uy * k5 + k7 * ux * uy);

        return new Noise(value, dx, dy, dz);
    }

    /// <summary>Value-only twin of <see cref="Noised"/>: same lattice, same result, half the work.</summary>
    private static double GradientNoise(float cbx, float cby, float cbz, float x, float y, float z)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), iz = MathF.Floor(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        double ux = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
        double uy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        double uz = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        float bx = cbx + ix, by = cby + iy, bz = cbz + iz;

        double C(int ox, int oy, int oz)
        {
            var g = Hash3(Mod(bx + ox, PeriodF), Mod(by + oy, PeriodF), Mod(bz + oz, PeriodF));
            return g.x * (fx - ox) + g.y * (fy - oy) + g.z * (fz - oz);
        }

        double L(double a, double b, double t) => a + (b - a) * t;
        return L(L(L(C(0, 0, 0), C(1, 0, 0), ux), L(C(0, 1, 0), C(1, 1, 0), ux), uy),
                 L(L(C(0, 0, 1), C(1, 0, 1), ux), L(C(0, 1, 1), C(1, 1, 1), ux), uy), uz);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double Smoothstep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>A baked cube atlas read the way the shader reads it: manual bilinear on texels.</summary>
    private sealed class Atlas
    {
        private readonly float[] _rgba;
        private readonly int _width;

        public Atlas(SKBitmap bitmap)
        {
            _width = bitmap.Width;
            _rgba = new float[bitmap.Width * bitmap.Height * 4];
            var pixels = bitmap.Pixels;
            for (int i = 0; i < pixels.Length; i++)
            {
                _rgba[i * 4] = pixels[i].Red / 255f;
                _rgba[i * 4 + 1] = pixels[i].Green / 255f;
                _rgba[i * 4 + 2] = pixels[i].Blue / 255f;
                _rgba[i * 4 + 3] = pixels[i].Alpha / 255f;
            }
        }

        public (double R, double G, double B, double A) Sample(Vec3 p)
        {
            (int face, double u, double v) = CubeMap.Project(p);
            double st_x = CubeMap.ToTilePixel(u);
            double st_y = CubeMap.ToTilePixel(v);
            (int ox, int oy) = CubeMap.TileOrigin(face);

            double sx = st_x - 0.5, sy = st_y - 0.5;
            int bx = (int)Math.Floor(sx), by = (int)Math.Floor(sy);
            double fx = sx - bx, fy = sy - by;
            bx = Math.Clamp(bx, 0, CubeMap.FaceRes - 2);
            by = Math.Clamp(by, 0, CubeMap.FaceRes - 2);

            (double, double, double, double) T(int x, int y)
            {
                int i = ((oy + y) * _width + ox + x) * 4;
                return (_rgba[i], _rgba[i + 1], _rgba[i + 2], _rgba[i + 3]);
            }

            var t00 = T(bx, by); var t10 = T(bx + 1, by);
            var t01 = T(bx, by + 1); var t11 = T(bx + 1, by + 1);

            double M(double a, double b, double c, double d)
                => (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;

            return (M(t00.Item1, t10.Item1, t01.Item1, t11.Item1),
                    M(t00.Item2, t10.Item2, t01.Item2, t11.Item2),
                    M(t00.Item3, t10.Item3, t01.Item3, t11.Item3),
                    M(t00.Item4, t10.Item4, t01.Item4, t11.Item4));
        }
    }
}
