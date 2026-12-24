using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>
/// The landforms a person on the ground actually sees: mountain massifs, tablelands with
/// escarpments and canyons, and a coast that is either a graded beach or a cliff.
///
/// The fractal detail cannot supply these. Its wavelengths are tied to the mesh (its first octave is
/// 15 km across at 120,000 regions and 60 km at 8,000) and its slope is about the same at every
/// octave, so it makes country that is equally, gently bumpy everywhere. What reads as dramatic is
/// the opposite of that: flat ground NEXT TO steep ground. So these are masks with physical sizes in
/// metres, independent of the region count, that decide where relief concentrates and where it stays
/// away.
///
/// Everything numeric lives here because the height function exists twice -- GLSL in
/// <c>GlSurfaceRenderer</c>, C# in <see cref="SurfaceQuery"/> -- and the two have to describe the
/// same ground. The shader gets these values by interpolation and as uniforms, never as a retyped
/// copy.
/// </summary>
public static class Landforms
{
    public const double PlanetRadiusMeters = 6371000.0;

    /// <summary>
    /// Rendered metres per field unit at the default terrain exaggeration. Landforms given in metres
    /// are given at that setting and grow with it.
    /// </summary>
    public const double ReferenceUnitMeters = 22_500;

    /// <summary>
    /// How far the slow noise bends the detail lattice, in cells of its first octave: for the
    /// octaves that place the coast, and for the ground inland. The first is strong enough to draw
    /// features out into streaks, which suits a coastline; inland it would turn gullies away from
    /// the slope they are meant to run down.
    /// </summary>
    public const double CoastWarp = 0.90 * 0.55;
    public const double GroundWarp = 0.16;

    /// <summary>
    /// Cells at least this large, metres, say how far a place is from the coast in the broad sense,
    /// where the finer ones say only on which side of a bay it lies.
    /// </summary>
    public const double BroadCell = 3000;

    /// <summary>Tectonic elevation, field units, above which ground cannot be near the sea.</summary>
    public const double UplandBase = 0.10;

    /// <summary>
    /// How high the octaves that place the coast stand on average, as a share of their amplitude:
    /// ridged noise is mostly above zero. The ground inland is raised by as much, or the two would
    /// part ways a kilometre behind every beach.
    /// </summary>
    public const double CoastLift = 0.83;

    /// <summary>Square of the noise value within which a ridge crest is rounded off.</summary>
    public const double CrestRound = 0.0020;

    /// <summary>Gully stripes per lattice cell, as an angle: 2 pi times 0.8 of a wave.</summary>
    public const double RillWave = 2 * Math.PI * 0.8;

    /// <summary>
    /// Lattice cell sizes of the macro masks, metres: 0 decides where mountain country is, 1 where
    /// tablelands stand, 2 where canyons run (and frays the tablelands' outline), 3 what the lowland
    /// between them is like.
    /// </summary>
    private static readonly double[] MacroCellMeters = { 70_000, 17_000, 6_500, 31_000 };

    public const int MacroCount = 4;

    /// <summary>Mask frequency in lattice cells per radian.</summary>
    public static double MacroFrequency(int i) => PlanetRadiusMeters / MacroCellMeters[i];

    // ---- mountains ----

    /// <summary>Wavelength at which the peaks carry <see cref="MountainHeight"/>, metres.</summary>
    private const double MountainCell = 14_000;

    /// <summary>Height of the peaks' leading octave, in field units (22.5 km at the default 2.5x relief).</summary>
    private const double MountainHeight = 0.050;

    /// <summary>Roughness exponent: below 1 keeps energy in the small octaves, so crests stay craggy.</summary>
    private const double MountainRoughness = 0.92;

    // ---- tablelands ----

    /// <summary>Full height of a tableland above the country around it, field units.</summary>
    public const double TableHeight = 0.0135;

    /// <summary>Mask value at which the lower tier starts; the upper one starts TableTier above it.</summary>
    public const double TableOnset = 0.06;
    public const double TableTier = 0.17;

    // ---- coast ----

    /// <summary>
    /// Finest wavelength the coastline's position is taken from, metres. Finer octaves do not get to
    /// decide where the sea is: near sea level the ground is flat enough that a couple of metres of
    /// noise moves the waterline by a hundred, which is what used to shatter it into puddles.
    /// </summary>
    public const double CoastCell = 260;

    /// <summary>Finest coves and points along the coastline, metres.</summary>
    public const double CoastFinest = 30;

    /// <summary>Beyond this height above or below sea level, metres, the coast has no influence.</summary>
    public const double CoastBand = 400;

    /// <summary>
    /// Beach gradient through the swash zone, rise over run. The surf reads it to turn a run-up
    /// height into metres of sand.
    /// </summary>
    public const double BeachSlope = 0.055;

    /// <summary>
    /// How much of the hills is left near a river, given the baked corridor (<see cref="FieldTexture.BakeRivers"/>),
    /// whose blur leaves it at about 0.55 on the river itself. Across the corridor the hills are lower, and
    /// in its core there are hardly any: noise knows nothing of drainage, and a river that has to cross
    /// it as it is runs hundreds of metres down in a trench. The shader's <c>opennessOf</c>.
    /// </summary>
    public static double Openness(double valley)
        => 1 - CorridorHills * Ramp(0.10, 0.45, valley) - CorridorCore * Ramp(0.35, 0.52, valley);

    public const double CorridorHills = 0.70, CorridorCore = 0.26;

    private static double Ramp(double from, double to, double x)
    {
        double t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// What each detail octave contributes to the landforms, four values per octave: mountain
    /// amplitude (field units), wobble of an escarpment's edge (metres), wobble of the coastline
    /// (unitless), and crag relief (metres). The noise is the one the detail already evaluates, so
    /// weighting it again costs no further noise.
    /// </summary>
    public static float[] OctaveShape(double detailFrequency) => PerOctave(detailFrequency, cell => (
        cell <= MountainCell * 1.9 ? MountainHeight * Math.Pow(cell / MountainCell, MountainRoughness) : 0,
        cell is < 5000 and >= 600 ? 0.26 * cell : 0,
        cell is < CoastCell and >= CoastFinest ? cell / CoastCell : 0,
        cell < 130 ? 4.5 * Math.Pow(cell / 130, 0.85) : 0));

    /// <summary>
    /// How deep running water cuts at each octave, metres: gullies on mountainsides, gullies in
    /// badlands, valleys in dissected lowland; and last, how far a cliff's face steps in and out
    /// between buttress and gully. Depth goes with width, so a slope cut at one scale is as steep as
    /// one cut at another and the whole reads as one drainage.
    /// </summary>
    public static float[] OctaveCarve(double detailFrequency) => PerOctave(detailFrequency, cell => (
        cell is < 5000 and >= 40 ? 0.165 * cell : 0,
        cell is < 1300 and >= 45 ? 0.13 * cell : 0,
        cell is < 9000 and >= 200 ? 0.050 * cell : 0,
        cell is < 700 and >= 50 ? 0.75 * cell * Math.Pow(cell / 480, 0.2) : 0));

    /// <summary>
    /// The larger shapes, per octave: how much of the mountain octave survives inland, where the
    /// gullies take over from the finer ones (0..1); the rise and fall of a plateau's top
    /// (unitless); headlands and coves of a rocky coast (metres); and isolated hills (metres high),
    /// or in the octaves finer than the coast's, sea stacks (metres across).
    /// </summary>
    public static float[] OctaveForm(double detailFrequency) => PerOctave(detailFrequency, cell => (
        cell >= 3000 ? 2.1 : cell >= 1500 ? 1.2 : cell >= 400 ? 0.7 : cell >= 200 ? 0.35 : 0,
        cell is < 4500 and >= 400 ? 0.9 * Math.Pow(cell / 3800, 0.5) : 0,
        cell is < 2200 and >= CoastCell ? 7.5 * Math.Sqrt(cell) : 0,
        cell is < 9000 and >= 1500 ? 330 * Math.Pow(cell / 7600, 0.6)
            : cell is < CoastCell and >= 100 ? 0.75 * cell : 0));

    private static float[] PerOctave(double detailFrequency, Func<double, (double X, double Y, double Z, double W)> of)
    {
        var table = new float[ContinuousTerrain.MaxOctaves * 4];
        for (int i = 0; i < ContinuousTerrain.MaxOctaves; i++)
        {
            var v = of(CellMeters(detailFrequency, i));
            table[i * 4] = (float)v.X;
            table[i * 4 + 1] = (float)v.Y;
            table[i * 4 + 2] = (float)v.Z;
            table[i * 4 + 3] = (float)v.W;
        }
        return table;
    }

    /// <summary>How many leading octaves are coarse enough to place the coastline.</summary>
    public static int CoastOctaves(double detailFrequency)
    {
        int count = 0;
        while (count < ContinuousTerrain.MaxOctaves && CellMeters(detailFrequency, count) >= CoastCell) count++;
        return count;
    }

    /// <summary>First octave whose cells are no larger than <paramref name="meters"/>.</summary>
    public static int OctaveForCell(double detailFrequency, double meters)
        => Math.Clamp((int)Math.Ceiling(Math.Log2(PlanetRadiusMeters / (detailFrequency * meters))),
                      0, ContinuousTerrain.MaxOctaves - 1);

    private static double CellMeters(double detailFrequency, int octave)
        => PlanetRadiusMeters / (detailFrequency * Math.Pow(2, octave));

    // ---- dunes ----

    /// <summary>
    /// Wavelength in metres, crest height in metres, and the share of the wavelength the slip face
    /// and the windward slope take up, for the big dunes and the two sizes that ride on them.
    /// </summary>
    public static readonly (double Cell, double Height, double Slip, double Windward)[] Dunes =
    {
        (1900, 135, 0.150, 0.44), (520, 28, 0.130, 0.36), (150, 5.0, 0.130, 0.30),
    };

    /// <summary>
    /// How far the dune lattice is squeezed along the planet's axis. The wind blows along the
    /// parallels, so its dunes stand across them with crests several times longer than they are
    /// apart. The axis is fixed in space: stretching along anything of the camera's makes the dunes
    /// travel with it.
    /// </summary>
    public const double DuneSqueeze = 0.30;

    public static double DuneFrequency(int i) => PlanetRadiusMeters / Dunes[i].Cell;

    /// <summary>The dune lattices at a point, split like the masks'.</summary>
    public static void ComputeDuneAnchors(Vec3 camera, int seed, out float[] cell, out float[] frac)
    {
        cell = new float[Dunes.Length * 3];
        frac = new float[Dunes.Length * 3];
        for (int i = 0; i < Dunes.Length; i++)
            ContinuousTerrain.Anchor(camera.X, camera.Y, camera.Z * DuneSqueeze, DuneFrequency(i), seed,
                                     ContinuousTerrain.MaxOctaves + 1 + MacroCount + i, cell, frac, i * 3);
    }

    /// <summary>
    /// The masks' lattice coordinates at a point, split like the detail octaves' (see
    /// <see cref="ContinuousTerrain.ComputeAnchors"/>) so the shader only ever adds small offsets.
    /// </summary>
    public static void ComputeAnchors(Vec3 camera, int seed, out float[] cell, out float[] frac)
    {
        cell = new float[MacroCount * 3];
        frac = new float[MacroCount * 3];
        double x = camera.X, y = camera.Y, z = camera.Z;
        for (int i = 0; i < MacroCount; i++)
        {
            (x, y, z) = ContinuousTerrain.RotateOctave(x, y, z);
            // Salted past the detail octaves and their warp, so no mask is a scaled copy of either.
            ContinuousTerrain.Anchor(x, y, z, MacroFrequency(i), seed,
                                     ContinuousTerrain.MaxOctaves + 1 + i, cell, frac, i * 3);
        }
    }
}
