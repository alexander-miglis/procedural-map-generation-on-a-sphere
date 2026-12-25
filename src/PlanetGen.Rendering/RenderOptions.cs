using PlanetGen.Core.Civilization;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

public enum ProjectionKind
{
    /// <summary>Orthographic view of the globe: what the planet looks like from space.</summary>
    Globe,
    /// <summary>Plate carree. Simple, but badly distorted near the poles.</summary>
    Equirectangular,
    /// <summary>Equal-area elliptical world map.</summary>
    Mollweide,
    /// <summary>First-person perspective from the planet's surface, raymarched on the GPU.</summary>
    Surface
}

public enum ColorMode
{
    Biome,
    Elevation,
    Moisture,
    Temperature,
    Plates,
    /// <summary>Grey relief: elevation as pure shaded terrain.</summary>
    Relief,
    /// <summary>Flat land/sea, useful for reading coastlines.</summary>
    LandAndSea
}

public enum RenderQuality
{
    /// <summary>No terrain self-shadowing; for weak GPUs or huge windows.</summary>
    Fast,
    Balanced,
    /// <summary>Full shadow depth. The terrain's shape is never a quality setting: the cached
    /// height pyramid defines it identically at every tier, so changing tier changes lighting
    /// cost, not the landscape.</summary>
    Ultra
}

/// <summary>
/// One moon: enough to place it in the sky, draw its disc and light the night by it. Moons are
/// lit by the same sun that lights the ground, so their phases are geometry, not a setting --
/// <see cref="PhaseDegrees"/> positions the moon relative to the sun, and how much of its face is
/// lit follows from where it ends up.
/// </summary>
public sealed class MoonOptions
{
    /// <summary>Physical radius, km. Earth's Moon: 1737.</summary>
    public double RadiusKm { get; set; } = 1737;

    /// <summary>
    /// Distance from the planet's centre, km. Earth's Moon sits at 384,400; the default is a
    /// quarter of that, which makes the disc four times wider (~1 degree) -- the Moon as people
    /// remember it rather than as cameras record it.
    /// </summary>
    public double DistanceKm { get; set; } = 96_100;

    /// <summary>
    /// Albedo, 0..1. Earth's Moon is a surprisingly dark 0.12 -- charcoal, not silver -- and it
    /// still lights the night; brightness here scales relative to that.
    /// </summary>
    public double Reflectivity { get; set; } = 0.12;

    /// <summary>Degrees around the spin axis ahead of the sun. 180 = full moon, up all night.</summary>
    public double PhaseDegrees { get; set; } = 180;

    /// <summary>Tilt of the orbital plane, degrees. The real Moon rides ~5 degrees off.</summary>
    public double OrbitTiltDegrees { get; set; } = 5;

    /// <summary>Surface tint, linear RGB. Default is the Moon's grey with a faint cool cast.</summary>
    public double ColorR { get; set; } = 0.84;
    public double ColorG { get; set; } = 0.84;
    public double ColorB { get; set; } = 0.87;

    /// <summary>Angular radius as seen from the surface, radians. Earth's Moon: ~0.0045 (0.26 deg).</summary>
    public double AngularRadius =>
        Math.Asin(Math.Clamp(RadiusKm / Math.Max(DistanceKm, RadiusKm + 1), 1e-5, 0.5));

    /// <summary>
    /// World-space direction from the planet to this moon: the sun's direction swung
    /// <see cref="PhaseDegrees"/> around the spin axis, then tilted out of the plane.
    /// </summary>
    public Vec3 Direction(Vec3 sunWorld)
    {
        double p = PhaseDegrees * Math.PI / 180.0;
        double cp = Math.Cos(p), sp = Math.Sin(p);
        var r = new Vec3(sunWorld.X * cp - sunWorld.Y * sp,
                         sunWorld.X * sp + sunWorld.Y * cp,
                         sunWorld.Z);
        double t = OrbitTiltDegrees * Math.PI / 180.0;
        double ct = Math.Cos(t), st = Math.Sin(t);
        return new Vec3(r.X, r.Y * ct - r.Z * st, r.Y * st + r.Z * ct).Normalized();
    }

    public MoonOptions Clone() => (MoonOptions)MemberwiseClone();
}

/// <summary>Everything that affects how a <see cref="PlanetGen.Core.Generation.Planet"/> is drawn.</summary>
public sealed class RenderOptions
{
    /// <summary>The renderer draws the first four. Default: one moon like Earth's.</summary>
    public List<MoonOptions> Moons { get; set; } = new() { new MoonOptions() };

    /// <summary>Clouds, rain, snow, fog and thunder.</summary>
    public WeatherOptions Weather { get; set; } = new();

    /// <summary>Condition of the sea. Its wind and waves are the weather's while <see cref="WeatherOptions.DrivesSea"/> is on.</summary>
    public SeaState Sea { get; set; } = new();

    /// <summary>Where the ocean stops behaving like deep water: the shoreline's depth zones.</summary>
    public OceanTuning Ocean { get; set; } = new();
    /// <summary>Speed/quality trade for the surface renderer.</summary>
    public RenderQuality Quality { get; set; } = RenderQuality.Ultra;

    /// <summary>Camera roll in the surface view, degrees (right-drag horizontally).</summary>
    public double SurfaceRollDegrees { get; set; } = 0;

    /// <summary>Mouse-look speed multiplier for the surface view (1 = one fov per screen height).</summary>
    public double LookSensitivity { get; set; } = 2.2;

    /// <summary>How the sphere is flattened onto the canvas.</summary>
    // The landscape renderer covers the whole range now -- two metres to orbit -- so it is the view.
    // Globe/Equirectangular/Mollweide remain for map exports, not as a separate way to fly.
    public ProjectionKind Projection { get; set; } = ProjectionKind.Surface;

    /// <summary>Which generated field the map is coloured by.</summary>
    public ColorMode ColorMode { get; set; } = ColorMode.Biome;

    // ---- camera ----
    /// <summary>Latitude at the centre of the view, degrees.</summary>
    public double CameraLatitude { get; set; } = 20;
    /// <summary>Longitude at the centre of the view, degrees.</summary>
    public double CameraLongitude { get; set; } = 0;
    /// <summary>Rotation of the view around the line of sight, degrees.</summary>
    public double CameraRoll { get; set; } = 0;
    /// <summary>Globe only. 1 = the planet fills the frame.</summary>
    public double Zoom { get; set; } = 1.0;

    // ---- continuous terrain ----

    /// <summary>
    /// Evaluate terrain per pixel with zoom-dependent fractal detail instead of filling one polygon
    /// per cell. This is what makes zooming in reveal finer terrain rather than bigger hexagons.
    /// Globe projection only.
    /// </summary>
    public bool ContinuousTerrain { get; set; } = true;

    /// <summary>
    /// Height of the procedural detail added on top of the tectonic field. Effective amplitude is
    /// further shaped per-terrain: highlands run rough and ridged, plains gentle.
    /// </summary>
    public double DetailAmplitude { get; set; } = 0.18;

    /// <summary>
    /// Where the added detail starts, as a multiple of the mesh's own frequency. Above 1 so the
    /// detail refines the cells rather than competing with them.
    /// </summary>
    public double DetailFrequencyScale { get; set; } = 2.4;

    /// <summary>
    /// Blends the added detail from rounded (0) towards ridged (1). Ridged noise forms crests and
    /// valleys, which reads as mountain terrain up close rather than smooth lumps.
    /// </summary>
    public double DetailRidged { get; set; } = 0.55;

    // ---- surface view (Projection = Surface) ----

    /// <summary>Eye height above the terrain, metres (Earth scale).</summary>
    public double EyeHeightMeters { get; set; } = 400;

    /// <summary>
    /// How far down under the surface of the sea the eye is, metres. 0 for not at all, and then <see cref="EyeHeightMeters"/>
    /// counts. Nobody gets deeper than the sea is where they are, and over land it means nothing.
    /// </summary>
    public double DiveMeters { get; set; }

    /// <summary>Wild animals, on land, in the air and in the sea, and what grows on the sea floor.</summary>
    public bool ShowWildlife { get; set; } = true;

    /// <summary>Draw the scattered props (trees, rocks) near the camera.</summary>
    public bool ShowProps { get; set; } = true;

    /// <summary>Caves, with their mouths cut into the terrain.</summary>
    public bool ShowCaves { get; set; } = true;

    /// <summary>Rivers, lakes, roads, fields and towns on the ground of the surface view.</summary>
    public bool ShowWorkedLand { get; set; } = true;

    /// <summary>Everything that moves about on them: carts, travellers, townspeople, cattle, ships and boats.</summary>
    public bool ShowTraffic { get; set; } = true;

    /// <summary>False-colour the terrain by which height-pyramid level served each pixel.</summary>
    public bool ShowLodLevels { get; set; }

    /// <summary>
    /// False-colour the ocean's own systems: green where the height field says land, red for foam
    /// coverage, blue for beach wetness. The only way to tell, in a given world, whether white on
    /// the shore is foam sitting where it should not be or simply lit water -- which is guesswork
    /// from a normal render, because shallow water and vegetation are both green.
    /// </summary>
    public bool ShowOceanDebug { get; set; }

    /// <summary>Viewing direction, degrees clockwise from north.</summary>
    public double HeadingDegrees { get; set; } = 0;

    /// <summary>Camera tilt, degrees above (+) or below (-) the horizontal.</summary>
    public double PitchDegrees { get; set; } = -6;

    /// <summary>
    /// How far up the camera may tilt, degrees. This used to stop at 45, back when everything worth
    /// looking at was on the ground. The sky has since acquired things that live high overhead: a
    /// full moon rides near the zenith at local midnight (~79 degrees at mid latitudes), and the
    /// scattering shell is best read looking up. Short of 90 so the view frame never degenerates,
    /// which it does when the forward axis lines up with up.
    /// </summary>
    public const double MaxPitchDegrees = 85;

    /// <summary>Vertical field of view of the surface camera, degrees.</summary>
    public double SurfaceFovDegrees { get; set; } = 60;

    /// <summary>
    /// Vertical exaggeration of the surface view's terrain. At 1.0 relief is Earth-true (9 km of
    /// elevation across 100+ km reads nearly flat from the ground); games exaggerate for drama.
    /// </summary>
    public double SurfaceRelief { get; set; } = 2.5;

    /// <summary>
    /// Height of the mountain massifs, as a multiple of the default. They stand in distinct ranges
    /// with plains between, so this raises the ranges and leaves the plains alone.
    /// </summary>
    public double MountainRelief { get; set; } = 1.0;

    /// <summary>
    /// Height of the tablelands, as a multiple of the default. Where one meets the sea its edge is
    /// a cliff, inland it is an escarpment; at 0 every coast is a beach.
    /// </summary>
    public double CliffRelief { get; set; } = 1.0;

    /// <summary>
    /// Depth of the gullies and valleys running water has cut, as a multiple of the default. At 0
    /// mountainsides are smooth and ridges have no spurs.
    /// </summary>
    public double ErosionRelief { get; set; } = 1.0;

    /// <summary>
    /// Relief of the country between the ranges -- valleys, escarpments, isolated hills, dunes -- as
    /// a multiple of the default. Some of it stays calm at any setting.
    /// </summary>
    public double LowlandRelief { get; set; } = 1.0;

    /// <summary>
    /// How large the features in the photographed rock are drawn, as a multiple of the size at which
    /// the photograph matches the screen's resolution.
    /// </summary>
    public double RockTextureSize { get; set; } = 1.0;

    /// <summary>How deeply the photographed rock's own relief is lit, 0 = colour only.</summary>
    public double RockTextureRelief { get; set; } = 1.0;

    // ---- lighting ----
    /// <summary>Strength of local terrain hill shading, 0..1.</summary>
    public double HillshadeStrength { get; set; } = 0.6;
    /// <summary>Compass direction the light comes from, degrees clockwise from north.</summary>
    public double SunAzimuth { get; set; } = 315;
    /// <summary>Height of the sun above the horizon, degrees.</summary>
    public double SunAltitude { get; set; } = 45;

    // ---- day/night clock ----
    // The planet spins about +Z, so a sun fixed in space sweeps the terminator westward as the
    // clock advances -- day and night fall out of the rotation rather than being a lighting mode.

    /// <summary>
    /// Drive the sun from <see cref="ClockHours"/> instead of the azimuth/altitude sliders.
    /// On by default: the sun belongs to the world, so moving the camera moves you relative to it
    /// rather than dragging it along. The slider mode survives as a deliberate override (map
    /// exports and the test tooling want lighting that is a function of nothing but the options).
    /// </summary>
    public bool SunFromClock { get; set; } = true;

    /// <summary>Time of day, 0..24. Planet time: 12:00 puts the sun overhead at longitude 0.</summary>
    public double ClockHours { get; set; } = 10;

    /// <summary>Whole days gone by. It decides the day of the week, the season, and what happens in the towns.</summary>
    /// It starts on a Monday at the spring equinox of the eighth year, so that there is a past to go back to.
    public int ClockDay { get; set; } = 7 * YearDays;

    /// <summary>Days in a year: short enough to see a winter come, long enough for a month to feel like one.</summary>
    public const int YearDays = 96;

    /// <summary>
    /// How far into the year it is, 0..1. The year begins when spring does in the north: 0.25 is
    /// midsummer there and midwinter in the south.
    /// </summary>
    public double Season
    {
        get { double years = (ClockDay + ClockHours / 24) / YearDays; return years - Math.Floor(years); }
        set => ClockDay = (int)Math.Floor(ClockDay / (double)YearDays) * YearDays + Math.Clamp((int)Math.Floor(value * YearDays), 0, YearDays - 1);
    }

    /// <summary>Winds the clock on, or back, over midnight if need be.</summary>
    public void WindClock(double hours)
    {
        double clock = ClockHours + hours;
        int days = (int)Math.Floor(clock / 24);
        ClockDay += days;
        ClockHours = clock - days * 24;
    }

    /// <summary>
    /// Clock rate as a multiple of real time. 1 is a real 24-hour day; 30 makes it 48 minutes, at
    /// which people still have the time to walk to work. Applied while the clock is running.
    /// </summary>
    public double ClockSpeed { get; set; } = Core.Society.WorldTime.UsualRate;

    /// <summary>
    /// The world's time transport: while true, the clock advances at <see cref="ClockSpeed"/> x
    /// real time and everything else time-based (waves, weather, traffic) runs; false freezes
    /// the whole world in place.
    /// </summary>
    public bool ClockRunning { get; set; } = true;

    /// <summary>
    /// Sun direction in world space for the current clock reading: at the subsolar longitude the
    /// clock implies, and as far north or south as the season has it.
    /// </summary>
    public Vec3 SunWorldFromClock() => SunWorldAt(ClockHours);

    /// <summary>How far the axis leans, radians: as much as the Earth's.</summary>
    private const double AxisTilt = 23.44 * Math.PI / 180;

    /// <summary>The same, for a hypothetical time -- used to ask when a moon will next be up.</summary>
    public Vec3 SunWorldAt(double clockHours)
    {
        // Noon = sun over longitude 0; the subsolar point then travels west (the planet spins east).
        double subsolarLon = -(clockHours - 12.0) * Math.PI / 12.0;
        double declination = AxisTilt * Math.Sin(2 * Math.PI * Season);
        return new Vec3(Math.Cos(subsolarLon) * Math.Cos(declination), Math.Sin(subsolarLon) * Math.Cos(declination), Math.Sin(declination));
    }

    /// <summary>
    /// The sun's local azimuth/altitude (degrees) at a point on the surface, honouring the clock
    /// when it is enabled. The map projections and the Skia fallback light in a local frame, so
    /// this is how the same world-space sun reaches every renderer.
    /// </summary>
    public (double AzimuthDeg, double AltitudeDeg) SunAt(double latDeg, double lonDeg)
        => SunFromClock ? AltAzOf(SunWorldFromClock(), latDeg, lonDeg) : (SunAzimuth, SunAltitude);

    /// <summary>
    /// Where a world-space direction sits in the local sky: compass azimuth and altitude above the
    /// horizon, both degrees. Negative altitude means it is below the horizon and cannot be seen
    /// from here at all -- which is the whole answer for a full moon in the middle of the day.
    /// </summary>
    public static (double AzimuthDeg, double AltitudeDeg) AltAzOf(Vec3 world, double latDeg, double lonDeg)
    {
        Vec3 up = Vec3.FromLatLon(latDeg * Math.PI / 180.0, lonDeg * Math.PI / 180.0);
        Vec3.TangentFrame(up, out Vec3 east, out Vec3 north);
        double altitude = Math.Asin(Math.Clamp(world.Dot(up), -1, 1));
        double azimuth = Math.Atan2(world.Dot(east), world.Dot(north));
        return (azimuth * 180.0 / Math.PI, altitude * 180.0 / Math.PI);
    }

    /// <summary>
    /// How far below local horizontal the planet's limb sits, degrees, from a given eye height.
    /// On the ground this is 0 and "below the horizon" means "below 0". From orbit it is not:
    /// at 2,000 km the limb has dropped 40 degrees, so a moon 30 degrees under horizontal is in
    /// plain sight. Testing altitude against 0 regardless of height calls a visible moon hidden.
    /// </summary>
    public static double HorizonDipDegrees(double eyeMeters)
    {
        const double radius = 6371000.0;
        return 90.0 - Math.Asin(radius / (radius + Math.Max(eyeMeters, 0))) * 180.0 / Math.PI;
    }

    /// <summary>Whether something at this altitude clears the planet's limb from the current eye height.</summary>
    public bool AboveHorizon(double altitudeDeg)
        => altitudeDeg > -HorizonDipDegrees(Projection == ProjectionKind.Surface ? EyeHeightMeters : 0);

    /// <summary>Local azimuth/altitude of a moon, so it can be found rather than hunted for.</summary>
    public (double AzimuthDeg, double AltitudeDeg) MoonAt(int index, double latDeg, double lonDeg)
        => MoonAtHour(index, latDeg, lonDeg, ClockHours);

    /// <summary>Where a moon would be at some other time of day.</summary>
    public (double AzimuthDeg, double AltitudeDeg) MoonAtHour(int index, double latDeg, double lonDeg, double clockHours)
        => AltAzOf(Moons[index].Direction(SunWorldAt(clockHours)), latDeg, lonDeg);

    /// <summary>
    /// The hour at which a moon rides highest over a point, and how high that is. A moon's phase IS
    /// its position relative to the sun, so a full moon is only ever up at night and a new moon only
    /// by day; without being able to ask this, "show me the moon" has no answer for half the clock.
    /// Swept a minute at a time rather than solved, because latitude, phase and orbit tilt all enter.
    /// </summary>
    public (double ClockHours, double AltitudeDeg) MoonHighest(int index, double latDeg, double lonDeg)
    {
        double bestHour = 0, best = double.NegativeInfinity;
        for (int minute = 0; minute < 24 * 60; minute++)
        {
            double hour = minute / 60.0;
            double altitude = MoonAtHour(index, latDeg, lonDeg, hour).AltitudeDeg;
            if (altitude > best) { best = altitude; bestHour = hour; }
        }
        return (bestHour, best);
    }
    /// <summary>Fraction of light present in shadow, 0..1.</summary>
    public double Ambient { get; set; } = 0.55;
    /// <summary>Globe only: strength of the whole-sphere lit/unlit gradient, 0..1.</summary>
    public double GlobeLighting { get; set; } = 0.35;
    /// <summary>How much the colour lightens with altitude and darkens with depth, 0..1.</summary>
    public double ElevationTint { get; set; } = 0.3;

    // ---- overlays ----
    /// <summary>Draw rivers along the Voronoi edges they drain through.</summary>
    public bool ShowRivers { get; set; } = true;

    /// <summary>Stroke width of the largest river, in pixels.</summary>
    public double RiverWidth { get; set; } = 2.2;

    /// <summary>Minimum accumulated discharge for a stream to be drawn at all.</summary>
    public double RiverThreshold { get; set; } = 0.35;

    /// <summary>Mark towns and cities on the maps.</summary>
    public bool ShowSettlements { get; set; }

    /// <summary>Draw the road network on the maps.</summary>
    public bool ShowRoads { get; set; }

    /// <summary>Draw the shipping routes between ports on the maps.</summary>
    public bool ShowSeaLanes { get; set; }

    /// <summary>Draw what is traded between towns, by road and by sea, on the maps.</summary>
    public bool ShowTradeRoutes { get; set; }

    /// <summary>Draw the borders between realms on the maps.</summary>
    public bool ShowRealms { get; set; }

    /// <summary>How the planet is settled.</summary>
    public CivilizationOptions Civilization { get; set; } = new();

    /// <summary>Outline the land/sea boundary.</summary>
    public bool ShowCoastline { get; set; } = true;

    /// <summary>Coastline stroke width, in pixels.</summary>
    public double CoastlineWidth { get; set; } = 1.0;

    /// <summary>Draw plate boundaries, red where converging and blue where rifting.</summary>
    public bool ShowPlateBoundaries { get; set; }

    /// <summary>Plate boundary stroke width, in pixels.</summary>
    public double PlateBoundaryWidth { get; set; } = 1.4;

    /// <summary>Outline every Voronoi cell.</summary>
    public bool ShowCellEdges { get; set; }

    /// <summary>Draw the underlying Delaunay triangulation.</summary>
    public bool ShowDelaunay { get; set; }

    /// <summary>Mark the seed point of every region.</summary>
    public bool ShowRegionPoints { get; set; }

    /// <summary>Draw the latitude/longitude grid.</summary>
    public bool ShowGraticule { get; set; }

    /// <summary>Spacing of the latitude/longitude grid, degrees.</summary>
    public int GraticuleStep { get; set; } = 15;

    /// <summary>Draw arrows showing the prevailing wind that drives rainfall.</summary>
    public bool ShowWind { get; set; }

    /// <summary>Scatter stars behind the globe.</summary>
    public bool ShowStarfield { get; set; } = true;

    /// <summary>Draw a colour key for the current colour mode.</summary>
    public bool ShowLegend { get; set; }

    /// <summary>Background behind the map. Transparent exports a cut-out globe.</summary>
    public SKColor Background { get; set; } = new SKColor(9, 11, 20);

    public RenderOptions Clone()
    {
        var copy = (RenderOptions)MemberwiseClone();
        copy.Moons = Moons.Select(m => m.Clone()).ToList();   // the list is mutable state, not config
        copy.Sea = Sea.Clone();
        copy.Weather = Weather.Clone();
        copy.Ocean = Ocean.Clone();
        copy.Civilization = Civilization.Clone();
        return copy;
    }
}
