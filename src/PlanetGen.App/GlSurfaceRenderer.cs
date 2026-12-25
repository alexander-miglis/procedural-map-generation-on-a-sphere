using System.Globalization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// The surface view, rasterised as a displaced geometry clipmap (Losasso and Hoppe) over the
/// <see cref="HeightPyramid"/>.
///
/// It used to raymarch. Every close-range defect the project ever hit -- distant terrain flattening
/// into painted slabs, stippled silhouettes, streaks down slopes, dither over the planet from
/// orbit, ground rolling like waves while walking -- was one bug wearing five hats: a march cannot
/// see anything finer than its step, the step has to grow with distance, and the LOD generates
/// detail sized to the pixel instead. To resolve 155 m of relief at 50 km takes ~1300 steps per
/// pixel against a budget of 220. No amount of step tuning closes that; it is the algorithm.
///
/// A rasteriser has no step size. A vertex is evaluated AT its position, exactly, at any distance,
/// and silhouettes are triangle edges. The whole artifact class stops being something to tune away
/// and becomes inexpressible. It is also cheaper -- ~1.4M triangles against 220 march steps times
/// every pixel -- and it unlocks what raymarching structurally cannot give: the terrain is real
/// geometry, so collision and walking become possible.
///
/// Three things draw a frame: the pyramid regenerates whatever levels went stale, a fullscreen pass
/// lays down sky and the analytic sea surface with a depth, and the clipmap rings rasterise over
/// it. The planet data pipeline is unchanged.
/// </summary>
public sealed partial class GlSurfaceRenderer : IDisposable
{
    private const double HeightScale = 9000.0 / 6371000.0;
    private const double PlanetRadiusMeters = 6371000.0;
    private const int MaxOctaves = ContinuousTerrain.MaxOctaves;

    /// <summary>
    /// Depth is log2(1 + distance) over this range, in planet radii. A linear depth buffer cannot
    /// span two metres to several thousand kilometres; a logarithmic one has constant *relative*
    /// precision, which is exactly what a scene whose scales differ by 10^9 needs. The range must
    /// cover the longest possible hit: from the camera ceiling (30,000 km, ~4.7 radii) a ray
    /// grazing the limb travels ~5.6 radii -- anything beyond the encoding saturates at 1.0 and
    /// loses the depth test against the sky, which reads as terrain vanishing from orbit.
    /// Mirrored by DEPTH_FAR in the shader.
    /// </summary>
    private const double DepthFar = 8.0;

    /// <summary>Near clip, in planet radii (5 cm). Only clips; depth comes from the log encoding.</summary>
    private const double NearPlane = 0.05 / PlanetRadiusMeters;

    private readonly GL _gl;
    private GlProgram? _sky;
    private GlProgram? _terrain;
    private GlProgram? _terrainDepth;
    private GlProgram? _water;
    private GlProgram? _foam;
    private GlProgram? _props;
    private GlProgram? _inland;
    private GroundLayer? _groundLayer;
    private (Vec3 Under, double Level, Vec3 Forward, Vec3 Right, Vec3 Up) _view;

    /// <summary>Everybody around, once the ground has been worked out.</summary>
    public PeopleScene? People => _groundLayer?.People;

    /// <summary>Who or what is at a point of the last picture, -1..1 from left to right and from bottom to top.</summary>
    public Encounter? Point(double x, double y)
    {
        if (_groundLayer?.People is not { } people || _groundLayer.Traffic is not { } traffic) return null;
        var line = new SightLine(_view.Under, _view.Level, _view.Forward + _view.Right * x + _view.Up * y);
        Encounter? found = people.Pick(line) is { } p ? new Encounter(p.Who, null, p.Distance) : null;
        foreach (Hauler h in traffic.Met)
            if (line.Meets(h.At, h.Level, h.Radius, h.Height) is var away && away < (found?.Distance ?? double.MaxValue))
                found = new Encounter(null, h, away);
        return found;
    }
    private GlProgram? _kitProgram, _kitShadow, _kitLids, _propShadow, _farPlants, _farPlantShadow;
    private NatureRenderer? _nature;
    private NatureMap? _natureMap;
    private KitRenderer? _kit;
    private Vapour? _vapour;
    private readonly GlProgram? _vapourProgram;
    private SunShadows? _shadows;
    private FrameClock? _clock;
    private double _queueMs;

    /// <summary>
    /// Waits for rivers, roads and fields to be worked out instead of drawing without them until
    /// they are ready. For frames that must depend on nothing but their arguments.
    /// </summary>
    public bool WaitForGround { get; set; }

    public string? GroundError => _groundLayer?.Error ?? _kit?.Note ?? _natureMap?.Error ?? _nature?.Error;

    /// <summary>Starts the timing of passes afresh, once everything has been made.</summary>
    public void ResetTiming() => _clock?.Reset();

    /// <summary>What the settlements cost, for the probe's report.</summary>
    public string GroundTiming => $"{_groundLayer?.Timing}; drawn {_kit?.InstancesDrawn} of them, {_kit?.TrianglesDrawn / 1000} k triangles, queued in {_queueMs:0.0} ms; {_nature?.Report}\ngpu ms: {_clock}";
    private readonly uint _skyVao;
    private OceanFoamField? _foamField;
    private OceanWaveSystem? _waveSystem;
    private double _surfBeat, _surfClock = double.NegativeInfinity;
    private double _waveSignature = double.NaN;
    private int _waveSeed = int.MinValue;
    private ClipmapMesh? _mesh;

    // Dev hot-reload: drop a GLSL file here to override the embedded terrain fragment shader; it is
    // re-checked twice a second and swapped in on success, so look iteration needs no rebuild.
    private static readonly string OverridePath =
        Path.Combine(AppContext.BaseDirectory, "shaders", "terrain.frag");
    private DateTime _overrideStamp;
    private DateTime _lastReloadCheck;

    /// <summary>Compile error of the last failed hot-reload, or null. The old shader keeps running.</summary>
    public string? ShaderError { get; private set; }

    /// <summary>
    /// Why the moon is drawn without its albedo map, or null when the map is in use. Reported by
    /// the headless probe (and so by the golden runs) rather than shown in the app: the fallback
    /// is deliberately invisible, so this is the only thing that would catch the map silently
    /// going missing again instead of it having to be noticed by eye.
    /// </summary>
    public string? MoonTextureNote { get; private set; }

    /// <summary>Why the rock is drawn in flat colours, or null when its photographs are in use.</summary>
    public string? RockTextureNote => _rock is null ? "not loaded" : _rock.Note;

    private uint _texFields, _texRivers, _texLut, _texArchetypes;
    private readonly uint[] _texLandmarks = new uint[3], _bufLandmarks = new uint[3];   // grid, list, data
    private uint _texMoon;
    private uint _texFoamPattern, _texSurfNoise;
    private RockMaterial? _rock;
    private bool _moonTried;
    private uint _fbo, _fboColor, _fboDepth;
    // Depth copied after the terrain pass, for the water pass to read: sampling the depth buffer
    // of the framebuffer being drawn to is a feedback loop, so the water reads this snapshot.
    private uint _copyFbo, _depthCopy;
    // How far off the nearest lid over an open hull is, in every pixel: no water is drawn beyond it.
    private uint _lidFbo, _lidTex;
    private int _fboWidth, _fboHeight;
    private HeightPyramid? _pyramid;
    private Planet? _pyramidPlanet;
    private (double, double, double, double, double, double, double, double) _pyramidShape;
    private Planet? _texturePlanet;
    private double _textureThreshold = double.NaN;

    /// <summary>Levels the last frame actually drew, for the status line and the tests.</summary>
    public int LodBase { get; private set; }
    public int LodTop { get; private set; }

    /// <summary>
    /// Terrain elevation above sea level under the camera, in rendered metres (exaggeration
    /// included, so it matches the world on screen), from the last frame. The camera's own
    /// altitude is this plus the eye height.
    /// </summary>
    public double GroundMetersAboveSea { get; private set; }

    /// <summary>Prop billboards drawn last frame, for the status line.</summary>
    public int PropsDrawn { get; private set; }

    /// <summary>
    /// The pyramid's raw elevation under the camera, in field units, and the octave cap the level
    /// that produced it was band-limited to. Together these are what a CPU query has to reproduce
    /// for the two halves of the height function to be called equal (PLAN.md 3.2 parity).
    /// </summary>
    public double GroundElevationField { get; private set; } = double.NaN;

    /// <summary>Compare the heights on the card with those of <see cref="SurfaceQuery"/> once, and what came of it.</summary>
    public bool CheckHeights { get; set; }
    public string? Parity { get; private set; }
    public double GroundOctaveCap { get; private set; }

    /// <summary>
    /// Hard octave cap for pyramid GENERATION. Normally the full spectrum; setting it low is how
    /// the CPU/GPU parity check bisects -- both sides evaluate the same handful of octaves and the
    /// first count at which they disagree names the culprit.
    /// </summary>
    public int GenerationOctaveCap { get; set; } = MaxOctaves;

    public GlSurfaceRenderer(GL gl)
    {
        _gl = gl;
        _skyVao = gl.GenVertexArray();
        _sky = new GlProgram(gl, BuildProgram(gl, FullscreenVertexSource, SkyFragmentSource));
        _terrain = new GlProgram(gl, BuildProgram(gl, TerrainVertexSource, TerrainFragmentSource));
        _terrainDepth = new GlProgram(gl, BuildProgram(gl, TerrainVertexSource, TerrainDepthSource));
        _water = new GlProgram(gl, BuildProgram(gl, FullscreenVertexSource, WaterFragmentSource));
        _foam = new GlProgram(gl, BuildProgram(gl, FullscreenVertexSource, FoamFragmentSource));
        string plantStage = Version + NatureRenderer.Defines(gl) + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + SunShadows.Glsl + CaveGlsl.Mouths + RockMaterial.Kinds;
        _props = new GlProgram(gl, BuildProgram(gl, plantStage + NatureGlsl.NearVertexMain, plantStage + NatureGlsl.NearFragmentMain));
        _farPlants = new GlProgram(gl, BuildProgram(gl, plantStage + NatureGlsl.FarVertexMain, plantStage + NatureGlsl.FarFragmentMain));
        _farPlantShadow = new GlProgram(gl, BuildProgram(gl, plantStage + NatureGlsl.FarVertexMain, plantStage + NatureGlsl.FarShadowMain));
        _inland = new GlProgram(gl, BuildProgram(gl, Version + FrameGlsl + PyramidGlsl + GroundGlsl.Maps + GroundGlsl.InlandVertexMain,
                                                 Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + GroundGlsl.Maps + NatureGlsl.Map + KitRenderer.LidGlsl + GroundGlsl.InlandFragmentMain));
        _kitProgram = new GlProgram(gl, BuildProgram(gl, Version + FrameGlsl + NoiseGlsl + PyramidGlsl + OceanGlsl + KitRenderer.Placing + KitRenderer.VertexMain,
                                                     Version + FrameGlsl + PyramidGlsl + ShadeGlsl + SunShadows.Glsl + KitRenderer.FragmentMain));
        _kitShadow = new GlProgram(gl, BuildProgram(gl, Version + FrameGlsl + NoiseGlsl + PyramidGlsl + OceanGlsl + KitRenderer.Placing + KitRenderer.VertexMain,
                                                    Version + "\nvoid main() { }\n"));
        _kitLids = new GlProgram(gl, BuildProgram(gl, Version + FrameGlsl + NoiseGlsl + PyramidGlsl + OceanGlsl + KitRenderer.Placing + KitRenderer.VertexMain,
                                                  Version + KitRenderer.LidFragmentMain));
        _vapourProgram = new GlProgram(gl, BuildProgram(gl, Version + FrameGlsl + NoiseGlsl + PyramidGlsl + OceanGlsl + Vapour.VertexMain,
                                                        Version + FrameGlsl + PyramidGlsl + ShadeGlsl + KitRenderer.LidGlsl + Vapour.FragmentMain));
        _propShadow = new GlProgram(gl, BuildProgram(gl, plantStage + NatureGlsl.NearVertexMain, plantStage + NatureGlsl.NearShadowMain));
    }

    /// <summary>Makes the program that takes longest and throws it away, to see how long that takes.</summary>
    internal static void TryLargestProgram(GL gl) => gl.DeleteProgram(BuildProgram(gl, TerrainVertexSource, TerrainFragmentSource));

    /// <summary>Makes what would otherwise wait for the first cave, the first person and the first cloud.</summary>
    internal void MakeAllPrograms()
    {
        MakeWeather();
        MakeCavePrograms();
        MakePeoplePrograms();
    }

    /// <summary>How brightly the signal fires burn just now, about 1.</summary>
    private static float Flicker(double seconds)
        => (float)(1 + 0.09 * Math.Sin(seconds * 9.1) + 0.07 * Math.Sin(seconds * 15.7 + 1.3) + 0.06 * Math.Sin(seconds * 23.9 + 4.1));

    private void BindRock(GlProgram p, Vec3 eye, RenderOptions options)
    {
        // Loaded on the first frame for the same reason as the moon: that is when a context is current.
        _rock ??= new RockMaterial(_gl);
        _rock.SetUniforms(p.L, eye);
        p.SetFloat("uRockSize", (float)Math.Clamp(options.RockTextureSize, 0.25, 4));
        p.SetFloat("uRockRelief", (float)Math.Max(0, options.RockTextureRelief));
    }

    // ---------------------------------------------------------------- shader source

    /// <summary>
    /// Camera frame and the map from tangential (east, north) offsets to points on the sphere. Every
    /// consumer of the pyramid -- its generator, the mesh vertices, the shading -- has to agree on
    /// exactly which world point a texel means, so this lives in one place and is shared by source
    /// rather than copied.
    /// </summary>
    private const string FrameGlsl = """
        uniform vec3  camPos;        // unit vector: surface point the camera stands over
        uniform vec3  east;
        uniform vec3  north;
        uniform float heightScale;

        // Azimuthal equidistant map: an (east, north) offset in radians becomes an offset from
        // camPos whose sum with camPos is the unit direction of that surface point. Exact at any
        // range, which the old second-order tangent-plane form was not -- at the coarsest clipmap
        // level (0.66 rad, ~4200 km) that approximation is tens of kilometres out.
        //
        // Written to avoid cancellation: cos(r)-1 as -2 sin^2(r/2) keeps full precision for the
        // half-metre offsets level 0 works in.
        vec3 tangentToSphere(vec2 en) {
            float r = length(en);
            vec3 u = east * en.x + north * en.y;
            float sc = r > 1e-9 ? sin(r) / r : 1.0;
            float hs = sin(0.5 * r);
            return camPos * (-2.0 * hs * hs) + u * sc;
        }
        """;

    /// <summary>A C# constant as a GLSL float literal, so the two languages share one number.</summary>
    private static string Glsl(double v) => v.ToString("0.0########", CultureInfo.InvariantCulture);

    private static string MacroFrequencies =>
        string.Join(", ", Enumerable.Range(0, Landforms.MacroCount).Select(i => Glsl(Landforms.MacroFrequency(i))));

    private static string DuneSizes => string.Join(", ", Landforms.Dunes.Select(
        d => $"vec3({Glsl(d.Wave)}, {Glsl(d.Height)}, {Glsl(d.Slip)})"));

    private static readonly string NoiseGlsl = $$"""
        uniform sampler2D fields;    // R elevation, G moisture, B temperature
        uniform sampler2D rivers;    // R valley proximity, G flow
        uniform sampler2D archetypes; // R alpine, G dunes, B mesa, A badlands (remainder = rolling)

        uniform float detailFreq;
        uniform float detailAmp;
        uniform float ridged;

        uniform vec3 anchorCell[{{MaxOctaves}}];
        uniform vec3 anchorFrac[{{MaxOctaves}}];
        uniform float ampTab[{{MaxOctaves}}];   // banded-persistence amplitudes, from AmplitudeTable()
        uniform vec3 warpCell;       // domain-warp anchor, baked at detailFreq * WARP_FREQ
        uniform vec3 warpFrac;
        uniform int uOctCap;

        // Landforms (see Landforms.cs, which owns every number here).
        uniform vec3  macroCell[{{Landforms.MacroCount}}];
        uniform vec3  macroFrac[{{Landforms.MacroCount}}];
        uniform vec4  octShape[{{MaxOctaves}}];  // x mountains, y scarp wobble (m), z coast wobble, w crags (m)
        uniform vec4  octCarve[{{MaxOctaves}}];  // gully depth (m) in x mountains, y badlands, z lowland; w cliff notches (m)
        uniform vec4  octForm[{{MaxOctaves}}];   // x mountains inland, y plateau crown, z coves (m), w hills, stacks (m)
        uniform int   uCoastOct;     // leading octaves coarse enough to place the coastline
        uniform float uMountains;
        uniform float uCliffs;
        uniform float uErosion;
        uniform float uLowlands;
        uniform vec3  duneCell[{{Landforms.Dunes.Length}}];
        uniform vec3  duneFrac[{{Landforms.Dunes.Length}}];
        const float DUNE_SQUEEZE = {{Glsl(Landforms.DuneSqueeze)}};
        const float DUNE_TRAIN = {{Glsl(Landforms.DuneTrain)}};
        const vec3  DUNES[{{Landforms.Dunes.Length}}] = vec3[]({{DuneSizes}});   // wavelength, height, slip face's share
        const float MACRO_FREQ[{{Landforms.MacroCount}}] = float[]({{MacroFrequencies}});

        const float PERIOD = 1021.0;
        const float WARP_FREQ = 0.35;   // must equal the mask frequency in ComputeAnchors
        // Per-octave lattice rotation; must match ComputeAnchors.RotateOctave (column-major).
        // Rotating each octave keeps ridged noise from putting crests along a shared grid:
        // gradient noise is exactly zero on lattice corners, and 1-2|n| makes those zeros ridges.
        const mat3  OCT_ROT = mat3(0.62161, 0.64647, 0.44229, -0.78333, 0.51305, 0.35101, 0.00000, -0.56464, 0.82534);
        const int   TERRAIN_OCT = {{MaxOctaves}};

        vec3 hash3(vec3 p) {
            // See the SkSL twins: ~0.43/0.39/0.48 multipliers decorrelate adjacent integer cells;
            // ~0.1 multipliers repeat every ~10 cells and print a superlattice grid.
            EXACT vec3 q = p * vec3(0.43470, 0.38907, 0.48108);
            q -= floor(q);
            EXACT float d = q.x * (q.y + 33.33) + q.y * (q.x + 33.33) + q.z * (q.z + 33.33);
            q += d;
            EXACT vec3 h = (q.xxy + q.yxx) * q.zyx;
            h -= floor(h);
            return -1.0 + 2.0 * h;
        }

        // The hash at the eight corners of a lattice cell. Most of what noise costs, so whoever needs both
        // the noise and the gullies of an octave asks for them once.
        struct Corners { vec3 a, b, c, d, e, f, g, h; };
        Corners cornersOf(vec3 b) {
            return Corners(hash3(mod(b, PERIOD)), hash3(mod(b + vec3(1,0,0), PERIOD)),
                           hash3(mod(b + vec3(0,1,0), PERIOD)), hash3(mod(b + vec3(1,1,0), PERIOD)),
                           hash3(mod(b + vec3(0,0,1), PERIOD)), hash3(mod(b + vec3(1,0,1), PERIOD)),
                           hash3(mod(b + vec3(0,1,1), PERIOD)), hash3(mod(b + vec3(1,1,1), PERIOD)));
        }

        // Gradient noise with analytic derivatives (iq), on the anchored, wrapped lattice.
        // Returns (value, d/dlocal). The derivative is what lets erosion damping work.
        vec4 noisedAt(Corners k, vec3 f) {
            vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            vec3 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
            vec3 ga = k.a, gb = k.b, gc = k.c, gd = k.d, ge = k.e, gf = k.f, gg = k.g, gh = k.h;

            float va = dot(ga, f - vec3(0,0,0));
            float vb = dot(gb, f - vec3(1,0,0));
            float vc = dot(gc, f - vec3(0,1,0));
            float vd = dot(gd, f - vec3(1,1,0));
            float ve = dot(ge, f - vec3(0,0,1));
            float vf = dot(gf, f - vec3(1,0,1));
            float vg = dot(gg, f - vec3(0,1,1));
            float vh = dot(gh, f - vec3(1,1,1));

            float k1 = vb - va, k2 = vc - va, k3 = ve - va;
            float k4 = va - vb - vc + vd;
            float k5 = va - vc - ve + vg;
            float k6 = va - vb - ve + vf;
            float k7 = -va + vb + vc - vd + ve - vf - vg + vh;

            float v = va + u.x*k1 + u.y*k2 + u.z*k3 + u.x*u.y*k4 + u.y*u.z*k5 + u.z*u.x*k6 + u.x*u.y*u.z*k7;
            vec3 d = ga + u.x*(gb-ga) + u.y*(gc-ga) + u.z*(ge-ga)
                   + u.x*u.y*(ga-gb-gc+gd) + u.y*u.z*(ga-gc-ge+gg) + u.z*u.x*(ga-gb-ge+gf)
                   + u.x*u.y*u.z*(-ga+gb+gc-gd+ge-gf-gg+gh)
                   + du * (vec3(k1, k2, k3)
                         + u.yzx * vec3(k4, k5, k6)
                         + u.zxy * vec3(k6, k4, k5)
                         + k7 * u.yzx * u.zxy);
            return vec4(v, d);
        }
        vec4 noised(vec3 cb, vec3 x) {
            vec3 i = floor(x);
            return noisedAt(cornersOf(cb + i), x - i);
        }

        // ---- cube-sphere atlas sampling (mirror of CubeMap.cs; keep constants in sync) ----
        // Six gnomonic faces in a 3x2 atlas: no polar singularity (the equirect bake produced
        // flat disc caps at the poles), no wrap seam, near-uniform texel density.
        const float FACE_RES = 1024.0;
        const float GUTTER = 2.0;
        const float FACE_INNER = FACE_RES - 2.0 * GUTTER;

        // Tile-local pixel position (xy) and tile origin (zw) for a direction.
        vec4 cubeSt(vec3 p) {
            vec3 a = abs(p);
            int face;
            vec2 uv;
            if (a.x >= a.y && a.x >= a.z) { face = p.x > 0.0 ? 0 : 1; uv = vec2(p.y, p.z) / a.x; }
            else if (a.y >= a.z)          { face = p.y > 0.0 ? 2 : 3; uv = vec2(p.x, p.z) / a.y; }
            else                          { face = p.z > 0.0 ? 4 : 5; uv = vec2(p.x, p.y) / a.z; }
            vec2 st = GUTTER + (uv * 0.5 + 0.5) * FACE_INNER;
            vec2 origin = vec2(float(face % 3), float(face / 3)) * FACE_RES;
            return vec4(st, origin);
        }

        // Manual bilinear with full-precision weights. Hardware filtering quantises the sub-texel
        // fraction to ~8 bits; with ~10 km texels that is ~40 m steps, which terraces the terrain
        // height into a visible world-aligned grid. texelFetch + float mix does not. The gutters
        // guarantee the +1 fetches stay inside the face tile.
        vec4 sampleCube(sampler2D tex, vec3 p) {
            vec4 so = cubeSt(p);
            vec2 stt = so.xy - 0.5;
            vec2 b = floor(stt);
            vec2 f = stt - b;
            ivec2 i0 = ivec2(so.zw) + ivec2(clamp(b, vec2(0.0), vec2(FACE_RES - 2.0)));
            vec4 t00 = texelFetch(tex, i0, 0);
            vec4 t10 = texelFetch(tex, i0 + ivec2(1, 0), 0);
            vec4 t01 = texelFetch(tex, i0 + ivec2(0, 1), 0);
            vec4 t11 = texelFetch(tex, i0 + ivec2(1, 1), 0);
            return mix(mix(t00, t10, f.x), mix(t01, t11, f.x), f.y);
        }

        // Value-only gradient noise: same lattice, gradients and result as noised().x, but without
        // the analytic-derivative algebra -- roughly half the cost per octave.
        float gnoiseV(vec3 cb, vec3 x) {
            vec3 i = floor(x);
            vec3 f = x - i;
            vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            vec3 b = cb + i;
            float va = dot(hash3(mod(b + vec3(0,0,0), PERIOD)), f - vec3(0,0,0));
            float vb = dot(hash3(mod(b + vec3(1,0,0), PERIOD)), f - vec3(1,0,0));
            float vc = dot(hash3(mod(b + vec3(0,1,0), PERIOD)), f - vec3(0,1,0));
            float vd = dot(hash3(mod(b + vec3(1,1,0), PERIOD)), f - vec3(1,1,0));
            float ve = dot(hash3(mod(b + vec3(0,0,1), PERIOD)), f - vec3(0,0,1));
            float vf = dot(hash3(mod(b + vec3(1,0,1), PERIOD)), f - vec3(1,0,1));
            float vg = dot(hash3(mod(b + vec3(0,1,1), PERIOD)), f - vec3(0,1,1));
            float vh = dot(hash3(mod(b + vec3(1,1,1), PERIOD)), f - vec3(1,1,1));
            return mix(mix(mix(va, vb, u.x), mix(vc, vd, u.x), u.y),
                       mix(mix(ve, vf, u.x), mix(vg, vh, u.x), u.y), u.z);
        }

        const int EROSION_OCT = 8;   // derivative damping only meaningfully shapes these
        const float EARTH_M = 6371000.0;
        const float REF_UNIT_M = {{Glsl(Landforms.ReferenceUnitMeters)}};
        const float TABLE_LOWER = {{Glsl(Landforms.TableLower)}};
        const float TABLE_UPPER = {{Glsl(Landforms.TableUpper)}};
        const float TABLE_ONSET = {{Glsl(Landforms.TableOnset)}};
        const float TABLE_TIER = {{Glsl(Landforms.TableTier)}};
        const float TABLE_RAMP = {{Glsl(Landforms.TableRamp)}};
        const float GORGE_WIDTH = {{Glsl(Landforms.GorgeWidth)}};
        const float CANYON_M = {{Glsl(Landforms.CanyonDepth)}};
        const float COAST_BAND = {{Glsl(Landforms.CoastBand)}};
        const float BEACH_SLOPE = {{Glsl(Landforms.BeachSlope)}};
        const float COAST_WARP = {{Glsl(Landforms.CoastWarp)}};
        const float GROUND_WARP = {{Glsl(Landforms.GroundWarp)}};
        const float UPLAND_BASE = {{Glsl(Landforms.UplandBase)}};
        const float BROAD_M = {{Glsl(Landforms.BroadCell)}};
        const float COAST_LIFT = {{Glsl(Landforms.CoastLift)}};
        const float CREST_ROUND = {{Glsl(Landforms.CrestRound)}};
        const float RILL_WAVE = {{Glsl(Landforms.RillWave)}};
        const float HEADLAND_SLOPE = {{Glsl(Landforms.HeadlandSlope)}};

        // A few octaves of plain noise on the detail lattice, starting at octave `first`. For
        // materials: `sd` goes in unscaled, because scaling it would leave the anchors behind and
        // the pattern would slide over the ground as the camera moved.
        // Octaves finer than a few `spacing` metres are left out: noise the pixels cannot hold turns
        // into grain.
        float bandNoise(vec3 sd, int first, int count, float spacing) {
            vec3 dq = sd * detailFreq;
            float sum = 0.0, amp = 1.0;
            float cell = EARTH_M / detailFreq;
            for (int i = 0; i < TERRAIN_OCT; i++) {
                if (i >= first + count) break;
                if (i >= first) {
                    float w = smoothstep(2.5, 6.0, cell / spacing);
                    if (w <= 0.0) break;
                    sum += amp * w * gnoiseV(anchorCell[i], anchorFrac[i] + dq);
                    amp *= 0.6;
                }
                cell *= 0.5;
                dq = OCT_ROT * dq * 2.0;
            }
            return sum;
        }

        {{LandmarkGlsl.Source}}

        // What kind of country this is. All slow, so one evaluation serves the point and the
        // neighbours its coast distance is measured from.
        struct Country {
            float base;             // tectonic elevation, field units
            float coastAmplitude;   // relief of the octaves that place the coast
            float amplitude, ridge; // relief inland, rounded (0) .. crested (1)
            float massif;           // 0 plains .. 1 mountain country
            float mountain, badland, valley;   // what running water has cut here
            float hills, dunes, strata;
            float table; vec3 tableRise;     // tableland mask, and its gradient per metre
            float canyon; vec3 canyonRise;   // canyons run along this one's zero lines
            float soft;             // sheer escarpments (0) .. gradual ones (1)
            float broken;           // how much plain noise is left between the gullies
            float lowland;          // what the plains are like: hills (-) .. valleys (+)
            float level;            // how much of a tableland this country allows
        };

        // `up` is what the volcanoes and islands have made of the place.
        Country countryAt(vec3 sd, Raised up) {
            Country k;
            k.base = up.base;
            vec4 w = sampleCube(archetypes, camPos + sd);
            float rolling = clamp(1.0 - (w.x + w.y + w.z + w.w), 0.0, 1.0);
            float rough = mix(0.30, 1.35, smoothstep(-0.05, 0.55, k.base));

            vec3 m = OCT_ROT * sd;
            vec4 n0 = noised(macroCell[0], macroFrac[0] + m * MACRO_FREQ[0]);
            m = OCT_ROT * m;
            vec4 n1 = noised(macroCell[1], macroFrac[1] + m * MACRO_FREQ[1]);
            m = OCT_ROT * m;
            vec4 n2 = noised(macroCell[2], macroFrac[2] + m * MACRO_FREQ[2]);
            m = OCT_ROT * m;
            float n3 = gnoiseV(macroCell[3], macroFrac[3] + m * MACRO_FREQ[3]);

            float range = smoothstep(-0.05, 0.33, n0.x + 0.45 * max(k.base, 0.0));
            float sand = smoothstep(0.25, 0.60, w.y);
            k.massif = range * (1.0 - 0.92 * sand) * (1.0 - 0.95 * w.z) * up.massif;

            // Which way the masks rise, per metre, turned back from their own lattices into the world.
            vec3 rise1 = n1.yzw * OCT_ROT * OCT_ROT * (MACRO_FREQ[1] / EARTH_M);
            vec3 rise2 = n2.yzw * OCT_ROT * OCT_ROT * OCT_ROT * (MACRO_FREQ[2] / EARTH_M);

            float plains = (1.0 - k.massif) * (1.0 - sand) * (1.0 - w.z) * up.amplitude;
            k.coastAmplitude = 1.10 * rough * mix(0.6, 1.25, range) * up.amplitude;
            k.amplitude = (0.75 * rolling + 0.75 * w.x + 0.20 * w.y + 0.20 * w.z + 0.75 * w.w)
                        * rough * mix(0.8, 1.0, k.massif) * up.amplitude;
            k.ridge = clamp(ridged * 0.2 * rolling + 0.75 * w.x + 0.25 * w.z + 0.5 * w.w, 0.0, 1.0);
            k.mountain = max(k.massif * (1.0 - w.z - w.w), 0.0) * uErosion;
            k.badland = w.w * uErosion * up.amplitude;
            k.valley = (plains * (0.25 + 0.95 * smoothstep(-0.06, 0.22, n3)) + 0.9 * w.z * up.amplitude) * uLowlands;
            k.hills = plains * smoothstep(-0.02, 0.18, -n3) * uLowlands;
            k.dunes = sand * up.amplitude;
            k.strata = w.z;
            k.table = n1.x + 0.30 * n2.x + 0.10 * w.z;
            k.tableRise = rise1 + 0.30 * rise2;
            k.canyon = n2.x;
            k.canyonRise = rise2;
            k.soft = smoothstep(0.10, 0.35, abs(n0.x - n1.x));
            k.broken = mix(0.7, 0.2, min(k.mountain + w.w + w.z, 1.0)) * (1.0 - 0.98 * sand);
            k.lowland = n3;
            k.level = (1.0 - w.x) * (1.0 - sand) * (1.0 - 0.7 * w.w) * (1.0 + 0.4 * w.z) * up.table;
            return k;
        }

        // The slow noise whose gradient bends the detail lattices.
        //
        // It MUST sample an anchor whose baked frequency matches the multiplier used here. An
        // earlier version reused octave 0's anchor (baked at detailFreq) while advancing by
        // detailFreq*0.4: the camera term and the delta term then scaled differently, so the warp
        // field slid whenever the camera moved and the whole landscape wobbled as you walked --
        // roughly 300 m of terrain displacement per kilometre travelled.
        vec3 warpAt(vec3 sd) { return noised(warpCell, warpFrac + sd * (detailFreq * WARP_FREQ)).yzw; }

        // How much of the hills is left near a river. See Landforms.Openness.
        float opennessOf(float valley) {
            return 1.0 - {{Glsl(Landforms.CorridorHills)}} * smoothstep(0.10, 0.45, valley)
                       - {{Glsl(Landforms.CorridorCore)}} * smoothstep(0.35, 0.52, valley);
        }

        // Elevation from the octaves that place the coastline: tectonic base, detail, mountains.
        // `damp` is how far their slope has worn down the finer ones, `broad` the same elevation from
        // the largest of them alone, and `bay` the headlands (+) and coves (-) a rocky coast has, in
        // metres.
        float coastElev(vec3 sd, float base, Country k, vec3 bend, float lodOct, out float damp, out float broad, out float bay) {
            vec3 dq = sd * detailFreq + bend * COAST_WARP;
            vec3 dsum = vec3(0.0);
            float low = 0.0, peaks = 0.0, crest = 1.0, cell = EARTH_M / detailFreq;
            vec2 large = vec2(0.0);
            damp = 1.0;
            bay = 0.0;
            for (int i = 0; i < TERRAIN_OCT; i++) {
                if (i >= uCoastOct || i >= uOctCap) break;
                float w = clamp(lodOct - float(i), 0.0, 1.0);
                if (w <= 0.0) break;
                // Erosion-shaped: the accumulated gradient damps later octaves, so slopes are smooth
                // and crests crisp.
                vec4 n = noised(anchorCell[i], anchorFrac[i] + dq);
                dsum += n.yzw * ampTab[i] * 0.25;
                damp = 1.0 / (1.0 + dot(dsum, dsum));
                float ax = abs(n.x), r = max(1.0 - 1.9 * ax, 0.0);
                low += ampTab[i] * w * (1.0 - 2.0 * ax) * damp;
                peaks += octShape[i].x * w * r * r * crest;
                bay += octForm[i].z * w * n.x;
                if (cell >= BROAD_M) large = vec2(low, peaks);
                cell *= 0.5;
                crest = clamp(r * r * 2.2, 0.0, 1.0);
                dq = OCT_ROT * dq * 2.0;
            }
            float valley = sampleCube(rivers, camPos + sd).r;
            float openness = opennessOf(valley);
            vec2 e = vec2(base - 0.05 * valley)
                   + vec2(low, large.x) * 0.5 * detailAmp * k.coastAmplitude * openness;
            // Mountains stand on land. The ramp is steep so ranges can run right down to the sea.
            e += vec2(peaks, large.y) * uMountains * k.massif * openness * smoothstep(-0.003, 0.012, e);
            broad = e.y;
            return e.x;
        }

        // Slope of the ground that places the coast, `head` being what headlands are worth on it:
        // rise over run across `stepM` metres along two level axes, from a point `here` metres high.
        float coastSlope(vec3 sd, vec3 e1, vec3 n1, float stepM, Country k, float lodOct, float finest, float head, float here) {
            vec3 sE = sd + e1 * (stepM / EARTH_M), sN = sd + n1 * (stepM / EARTH_M);
            float unused, unused2, bayE, bayN, unit = heightScale * EARTH_M;
            float zE = coastElev(sE, raisedAt(sE, finest).base, k, warpAt(sE), lodOct, unused, unused2, bayE) * unit + bayE * head;
            float zN = coastElev(sN, raisedAt(sN, finest).base, k, warpAt(sN), lodOct, unused, unused2, bayN) * unit + bayN * head;
            return length(vec2(zE - here, zN - here)) / stepM;
        }

        // The octaves too fine to place the coast, as the seabed and the back of the beach see them.
        // `wobble` is what the coarsest of them do to the waterline.
        float shoreNoise(vec3 sd, vec3 bend, float lodOct, int cap, out float wobble) {
            vec3 dq = sd * detailFreq + bend * COAST_WARP;
            float sum = 0.0;
            wobble = 0.0;
            for (int i = 0; i < cap; i++) {
                if (i >= uOctCap) break;
                float w = clamp(lodOct - float(i), 0.0, 1.0);
                if (w <= 0.0) break;
                if (i >= uCoastOct) {
                    float n = gnoiseV(anchorCell[i], anchorFrac[i] + dq);
                    sum += ampTab[i] * w * (1.0 - 2.0 * abs(n));
                    wobble += octShape[i].z * w * n;
                }
                dq = OCT_ROT * dq * 2.0;
            }
            return sum * 0.5 * detailAmp;
        }

        // Gullies: stripes of waves lying across `side`, which holds the direction along the contour
        // times the wavenumber. Each lattice corner carries its own wave train and they are blended,
        // so stripes bend with the slope, join and end. Returns the blended phase as (cos, sin).
        vec2 rillsAt(Corners k, vec3 f, vec3 side) {
            vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), v = 1.0 - u;
            vec4 near = vec4(dot(f - 0.45 * k.a, side), dot(f - vec3(1,0,0) - 0.45 * k.b, side),
                             dot(f - vec3(0,1,0) - 0.45 * k.c, side), dot(f - vec3(1,1,0) - 0.45 * k.d, side));
            vec4 far = vec4(dot(f - vec3(0,0,1) - 0.45 * k.e, side), dot(f - vec3(1,0,1) - 0.45 * k.f, side),
                            dot(f - vec3(0,1,1) - 0.45 * k.g, side), dot(f - vec3(1,1,1) - 0.45 * k.h, side));
            vec4 w = vec4(v.x * v.y, u.x * v.y, v.x * u.y, u.x * u.y);
            vec2 sum = vec2(dot(w, cos(near) * v.z + cos(far) * u.z), dot(w, sin(near) * v.z + sin(far) * u.z));
            return sum / sqrt(0.9 * dot(sum, sum) + 0.1);
        }
        vec2 rills(vec3 cb, vec3 x, vec3 side) {
            vec3 i = floor(x);
            return rillsAt(cornersOf(cb + i), x - i, side);
        }

        // The inland ground and everything its octaves shape besides, all in metres but crown.
        struct Ground {
            float height, scarp, notch, turn, blocks, crag, crown, stack;
            float slope;   // rise over run, down to the scale the gullies reach
            float fine;    // what the octaves too small for `broad` add to the height
            float bold;    // what everything but the broad swells adds to the height it started from
        };

        // The ground inland, away from the coast: broad relief, mountain ridges, isolated hills, and
        // the gullies running water has cut into all of them. It is built on a `start` that rises by
        // `rise`, and is cut at least as much as `wear` says.
        Ground groundAt(vec3 sd, Country k, vec3 bend, float lodOct, int cap, float start, vec3 rise, float wear) {
            Ground o = Ground(start, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, -1000.0, 0.0, 0.0, 0.0);
            vec3 dq = sd * detailFreq + bend * GROUND_WARP;

            float unit = heightScale * EARTH_M, rel = unit / REF_UNIT_M;
            float relief = 0.5 * detailAmp * k.amplitude * unit;
            float peaks = uMountains * k.massif * unit;
            float perMeter = detailFreq / EARTH_M;   // lattice cells per metre, this octave
            // An escarpment is worn like a mountainside, but between rounded shoulders and flat floors.
            float mountain = max(k.mountain, wear), cut = max(mountain + k.badland + k.valley, 1e-4);
            float sharp = (k.mountain + 0.5 * k.badland) / cut;
            float onset = (0.42 * mountain + 0.32 * k.badland + 0.05 * k.valley) / cut + 1e-3;

            float damp = 1.0, crest = 1.0, silt = 1.0, crease = 1.0e6, broad = 0.0, coarse = 0.0;
            vec3 dsum = vec3(0.0);
            // How fast that slope may be turning about, per metre: a rough bound, from the shapes that
            // made it.
            float bent = length(rise) / 2500.0;
            // The slope so far and the vertical, both in the current octave's rotated lattice frame.
            vec3 g = rise, up = camPos + sd;

            for (int i = 0; i < cap; i++) {
                if (i >= uOctCap) break;
                float w = clamp(lodOct - float(i), 0.0, 1.0);
                if (w <= 0.0) break;
                vec3 x = anchorFrac[i] + dq;
                vec4 shape = octShape[i], carve = octCarve[i], form = octForm[i];

                // Outlines and gullies need more texels than plain relief does: a wall that turns
                // within one comes out as a row of teeth.
                float hold = clamp(lodOct - float(i) - 1.25, 0.0, 1.0);
                float deepest = max(max(carve.x, carve.y), carve.z), share = 0.0;
                // An octave that hardly cuts here must hardly steer the finer ones either, or the ground
                // tears along the line where its depth reaches nothing.
                if (deepest > 0.0 && i > 0) share = dot(carve.xyz, vec3(mountain, k.badland, k.valley)) * hold / deepest - 0.003;
                Corners corners;
                vec3 inCell = floor(x);
                if (share > 0.0 || i < EROSION_OCT) corners = cornersOf(anchorCell[i] + inCell);
                inCell = x - inCell;
                if (share > 0.0) {
                    float depth = share * deepest * rel;
                    share = smoothstep(0.0, 0.12, share);
                    // Water runs straight down the slope the coarser octaves made, so the stripes lie
                    // along it; each octave then tilts the ground for the next, and side valleys join
                    // their trunk at an angle.
                    vec3 t = g - up * dot(g, up);
                    float slope = length(t);
                    vec3 side = cross(up, t) / max(slope, 1e-6);
                    vec2 cs = rillsAt(corners, inCell, side * RILL_WAVE);
                    float steep = slope / 1.9, wet = smoothstep(0.0, onset, slope);
                    // Around a hollow, a top or a saddle the way down swings round within a few steps, and
                    // the stripes with it, crowded together: as deep as elsewhere they would stand up as fins.
                    float swing = bent / max(slope, 1e-6), turning = perMeter + 0.5 * swing;
                    // Gullies start some way below a crest. Right on one the slope turns about within a
                    // few metres, and stripes that followed it round would crack the ground.
                    depth *= wet / (1.0 + steep * steep * steep * steep) * silt * min(1.0, 4.0 * perMeter / turning) * smoothstep(0.0, 0.32, crease * perMeter);
                    // Two half-angle curves: one pointed at the crest and round in the valley, one
                    // the other way about.
                    float a = sqrt(0.508 - 0.5 * cs.x), b = sqrt(0.508 + 0.5 * cs.x);
                    float s = sharp * (1.273 - 2.0 * a) + (1.0 - sharp) * (2.0 * b - 1.273);
                    o.height += depth * s;
                    float slant = -0.5 * cs.y * (sharp / a + (1.0 - sharp) / b) * RILL_WAVE * depth * perMeter;
                    g += side * slant;
                    float quick = RILL_WAVE * turning, ss = cs.y * cs.y;
                    float bow = sharp * (ss / (8.0 * a * a * a) - cs.x / (2.0 * a)) - (1.0 - sharp) * (ss / (8.0 * b * b * b) + cs.x / (2.0 * b));
                    bent += depth * quick * quick * abs(bow) + abs(slant) * swing;
                    // Valley floors fill with what the slopes shed: no more cutting there.
                    silt *= mix(1.0, smoothstep(-0.75, 0.1, s), mix(0.75, 0.25, sharp) * wet * share);
                    crease = min(crease, (min(a, b) + 0.6 * (1.0 - wet) + 1.0 - share) * 2.0 / (RILL_WAVE * perMeter));
                }

                vec4 n;
                if (i < EROSION_OCT) {
                    n = noisedAt(corners, inCell);
                    dsum += n.yzw * ampTab[i] * 0.25;
                    damp = 1.0 / (1.0 + dot(dsum, dsum));
                } else {
                    // Fine octaves inherit the damping but skip the derivative algebra (roughly half
                    // the cost, and nothing downstream needs their slope).
                    n = vec4(gnoiseV(anchorCell[i], x), 0.0, 0.0, 0.0);
                }

                // Rounded where the noise crosses zero: a perfectly sharp crest there runs for
                // kilometres as a ruled line, and it is the gullies' place to sharpen it. Rounded further
                // where this level's texels are too coarse for the crest, which would come out as teeth.
                float blunt = 0.55 * exp2(float(i) - lodOct);
                float ax = sqrt(n.x * n.x + CREST_ROUND + blunt * blunt), da = -n.x / ax;
                float r = max(1.0 - 1.9 * ax, 0.0);
                // A slope that stands as steep as rock can takes little more on top.
                float lean = o.slope / 1.5, room = 1.0 / (1.0 + lean * lean * lean * lean);
                float a0 = ampTab[i] * relief * w * damp * room * (i < 2 ? 1.0 : k.broken);
                float pk = shape.x * form.x * peaks * w * crest * room;
                float wave = a0 * mix(n.x, 1.0 - 2.0 * ax, k.ridge) + pk * r * r;
                o.height += wave;
                float dv = a0 * mix(1.0, 2.0 * da, k.ridge) + pk * 3.8 * r * da;
                crest = clamp(r * r * 2.2, 0.0, 1.0);
                crease = min(crease, (ax + 0.3 * (1.0 - max(k.ridge, k.massif))) / perMeter);

                if (i < uCoastOct) {
                    float h = clamp((n.x - 0.16) / 0.30, 0.0, 1.0), hill = form.w * w * k.hills * rel * room;
                    o.height += hill * h * h * (3.0 - 2.0 * h);
                    dv += hill * 6.0 * h * (1.0 - h) / 0.30;
                } else if (form.w > 0.0) {
                    o.stack = max(o.stack, form.w * w * (n.x - 0.36) - 200.0 * (1.0 - w));
                }
                if (i < EROSION_OCT) {
                    bent += (7.2 * pk * dot(n.yzw, n.yzw) + 2.5 * abs(dv)) * perMeter * perMeter;
                    g += n.yzw * (dv * perMeter);
                    o.slope = length(g - up * dot(g, up));
                }

                float edge = sqrt(n.x * n.x + 0.012) - 0.25;   // narrow inward, broad outward
                o.scarp += shape.y * hold * edge;
                if (perMeter * 50.0 <= 1.0) {
                    o.notch += carve.w * hold * (edge + 0.06);
                    if (i >= uCoastOct) o.turn += carve.w * hold * n.x;
                } else {
                    o.blocks += carve.w * hold * n.x;
                }
                o.crag  += shape.w * w * (0.5 - 2.0 * abs(n.x));
                o.crown += form.y * w * n.x;
                if (perMeter * BROAD_M <= 1.0) { broad = o.height; coarse += wave; }

                g = OCT_ROT * g;
                up = OCT_ROT * up;
                perMeter *= 2.0;
                dq = OCT_ROT * dq * 2.0;
            }
            o.fine = o.height - broad;
            o.bold = o.height - start - coarse;
            return o;
        }

        // Which bed of a cliff lies `z` metres up it, and how far up that bed. They are of uneven
        // thickness, and lie at the same heights all along a face.
        const float BED_M = 52.0;
        float bedAt(float z) {
            float s = z / BED_M;
            return s + 0.36 * sin(2.3 * s + 1.0);
        }

        // Ledges: a rise of `z` metres broken into its beds, each a near-level step under a sheer one.
        float bedded(float z, float strength) {
            float f = fract(bedAt(z));
            return z + strength * BED_M * (smoothstep(0.35, 0.95, f) - f);
        }

        // A number of its own for every bed, -1 to 1, that changes over from one to the next.
        float swayAt(float z) {
            float s = bedAt(z), bed = floor(s);
            vec2 own = 2.0 * fract(vec2(bed, bed + 1.0) * 0.618034 + 0.35) - 1.0;
            return mix(own.x, own.y, smoothstep(0.2, 1.0, s - bed));
        }

        // How much of a face's beds features of `finest` metres can carry, where the face takes `lean`
        // metres on the map for every metre up.
        float ledgesShow(float lean, float finest) { return clamp(0.16 * BED_M * lean / finest - 0.7, 0.0, 1.0); }

        // The profile of a cliff `height` metres tall, `inside` metres behind its foot: a face cut
        // into buttresses and gullies, over a slope of fallen rock that starts `apron` metres back
        // and stands highest below the gullies that feed it. Never steeper than ground whose smallest
        // features are `finest` metres can show: from afar a sheerer one breaks up into teeth.
        float cliffUp(float height, float inside, float apron, Ground g, float soft, float finest, out float face) {
            face = 0.0;
            if (height < 0.5 || (inside < -80.0 && apron <= 0.0)) return 0.0;
            // It ends within a couple of hundred metres however gentle it is: farther inland the
            // distance to the shore is too vague to build a slope on.
            float run = max(min(height * mix(clamp(0.25 - 0.20 * g.crown, 0.20, 0.38), 0.9, soft), 130.0), max(6.0, 6.0 * finest));
            float room = max(apron, 0.0), cut = g.notch * min(1.0, height / 60.0);
            // Gullies open upwards, and every bed of the rock has broken back in its own places: a face
            // whose outline is the same at every height looks extruded.
            float t = smoothstep(0.0, 1.0, min(inside + 0.6 * cut, room) / run), low = min(1.0, height / 60.0);
            float show = ledgesShow(run / height, finest), sway = show * swayAt(height * t);
            float turn = clamp(0.5 * g.turn * low, -0.45 * run, 0.45 * run);
            float back = min(inside + cut * (0.65 + 0.7 * t) * (1.0 + 0.4 * sway) + turn * (2.0 * t - 1.0)
                             + clamp((0.5 + 1.2 * sway) * g.blocks * low, -0.25 * run, 0.25 * run), room);
            t = smoothstep(0.0, 1.0, back / run);
            face = 4.0 * t * (1.0 - t);
            // A bench part of the way up a high face, that climbs, dips, widens and dies out along it.
            float bench = clamp(1.2 * g.turn + 0.3 * g.notch, 0.0, 28.0) * (1.0 - soft) * smoothstep(60.0, 120.0, height);
            if (bench > 0.0) {
                float part = clamp((85.0 + 0.3 * g.scarp + 1.3 * g.notch - g.turn) / height, 0.2, 0.8), bare = smoothstep(3.0, 24.0, bench);
                float foot = smoothstep(0.0, 1.0, back / (run * part)), head = smoothstep(0.0, 1.0, (back - bench - run * part) / (run * (1.0 - part)));
                t = mix(t, mix(head, foot, part), bare);
                face = mix(face, 4.0 * max(foot * (1.0 - foot), head * (1.0 - head)), bare);
            }
            face *= 1.0 - 0.7 * soft;
            // Hard beds stand out as ledges, and none of them all the way along.
            float hard = smoothstep(-0.4, 0.7, swayAt(height * t) + 0.05 * (g.notch + g.crag));
            float wall = bedded(height * t, show * min(1.4 * face, 1.0) * hard);

            float scree = min(0.60 * max(min(apron, inside + 40.0) + max(-cut, 0.0), 0.0),
                              height * clamp(0.05 + 0.6 * soft + 0.012 * max(-cut, 0.0), 0.0, 0.8));
            scree = min(scree, 0.8 * room);
            face *= 1.0 - 0.8 * smoothstep(-8.0, 8.0, scree - wall);
            return max(wall, scree);
        }

        // The tablelands at a point, metres, as the ramp they would be had nothing worn them: two steps
        // up from the plain, and the gorges through them. Running water cuts this like any other slope,
        // and only then do its walls stand up (scarpsUp, mesasUp). That is what gives an escarpment its
        // bays, spurs and outliers; a wall built along the edge of a mask is a cake. `rise` is its
        // gradient, metres per metre.
        float plateauUp(Country k, float lower, float upper, float gorges, float canyons, out vec3 rise) {
            float t1 = clamp((k.table - TABLE_ONSET) / TABLE_RAMP, 0.0, 1.0);
            float t2 = clamp((k.table - TABLE_ONSET - TABLE_TIER) / TABLE_RAMP, 0.0, 1.0);
            float top = lower * t1 * t1 * (3.0 - 2.0 * t1) + upper * t2 * t2 * (3.0 - 2.0 * t2);
            float climb = (lower * 6.0 * t1 * (1.0 - t1) + upper * 6.0 * t2 * (1.0 - t2)) / TABLE_RAMP;
            // A gorge follows a contour of its own noise, a V with a rounded floor.
            float off = sqrt(k.canyon * k.canyon + 0.0004), v = clamp((off - 0.02) / GORGE_WIDTH, 0.0, 1.0);
            float keep = 1.0 - gorges * (1.0 - v) * (1.0 - v);
            rise = k.tableRise * (climb * keep)
                 + k.canyonRise * ((top * gorges + canyons) * 2.0 * (1.0 - v) / GORGE_WIDTH * k.canyon / off);
            return top * keep - canyons * (1.0 - v) * (1.0 - v);
        }

        // The share of a step's height the ground it is made from climbs under the wall, where that ground
        // slopes by `slope`. It says how wide on the map the wall comes out: no steeper than three up for
        // one across, and wide enough for features of `finest` metres.
        float wallShare(float height, float slope, float finest) {
            return clamp(slope * max(8.0 * finest / max(height, 1.0), 0.22), 0.06, 0.6);
        }

        // One step of a worn plateau, 0 to 1 over its height: a slope of debris, the wall, and a cap that
        // is all but level.
        float scarpUp(float t, float height, float slope, float soft, float finest) {
            if (t <= 0.0 || t >= 1.0) return t;
            float wall = wallShare(height, slope, finest);
            float climb = 0.30 * smoothstep(0.0, 0.40, t) + 0.62 * smoothstep(0.36, 0.36 + wall, t) + 0.08 * t;
            return mix(climb, t, soft);
        }

        // What a worn plateau of two steps looks like, given how high the worn ramp stands and how steep.
        float scarpsUp(float z, float lower, float upper, float slope, float soft, float finest) {
            if (z <= 0.0 || z >= lower + upper) return z;
            return z < lower ? lower * scarpUp(z / lower, lower, slope, soft, finest)
                             : lower + upper * scarpUp((z - lower) / upper, upper, slope, soft, finest);
        }

        // Beds of rock every `bedM` metres: a slope of debris, a sheer wall, and a cap that is all but
        // level. `slope` is the ground's own.
        float mesasUp(float z, float bedM, float slope, float finest) {
            float s = z / bedM, bed = floor(s), f = s - bed;
            // No two beds are equally hard, and none shows much on a steep slope, or the hillsides
            // turn into a flight of stairs.
            float hard = (0.35 + 0.65 * fract(bed * 0.618034)) * (1.0 - 0.8 * smoothstep(0.6, 1.3, slope));
            float wall = wallShare(bedM, slope, finest);
            float climb = 0.28 * smoothstep(0.0, 0.36, f) + 0.62 * smoothstep(0.30, 0.30 + wall, f) + 0.10 * f;
            return (bed + mix(f, climb, hard)) * bedM;
        }

        float softMax(float a, float b, float k) {
            float h = clamp(0.5 + 0.5 * (a - b) / k, 0.0, 1.0);
            return mix(b, a, h) + k * h * (1.0 - h);
        }

        // Dunes: trains of waves across the wind, each a long climb to a crest and a slip face behind it.
        // Where two trains fall out of step a crest ends, and the dunes there are low. `sway` bends the
        // crests into bows, -1 to 1.
        float duneUp(vec3 sd, float sway, float finest) {
            vec3 p = camPos + sd;
            vec3 side = vec3(-p.y, p.x, 0.0) / max(length(p.xy), 1e-5) * (6.2831853 * DUNE_TRAIN);
            // Squeezed along the planet's axis, like the anchors. Along the camera's own east, the
            // dunes would travel with the camera.
            vec3 q = vec3(sd.xy, sd.z * DUNE_SQUEEZE);
            float sum = 0.0, open = 1.0;
            for (int i = 0; i < {{Landforms.Dunes.Length}}; i++) {
                vec3 dune = DUNES[i];
                float w = clamp(log2(dune.x / finest) - 1.5, 0.0, 1.0);
                if (w <= 0.0) break;
                vec2 cs = rills(duneCell[i], duneFrac[i] + q * (EARTH_M / (dune.x * DUNE_TRAIN)), side);
                float t = fract(atan(cs.y, cs.x) / 6.2831853 + (0.75 + 0.5 * float(i)) * sway);
                float slip = max(dune.z, 2.5 * finest / dune.x);
                float climb = t / (1.0 - slip), lee = (1.0 - t) / slip;
                float up = climb < 1.0 ? mix(climb, climb * climb * (3.0 - 2.0 * climb), 0.6) : lee;
                sum += w * dune.y * open * min(dot(cs, cs), 1.0) * up;
                // Nothing rides on a slip face: the sand runs down it.
                open *= mix(1.0, climb < 1.0 ? smoothstep(0.0, 0.25, climb) : 0.0, w);
            }
            return sum;
        }

        // Signed terrain elevation in field units. This is the ONLY definition of the surface; the
        // pyramid caches exactly this and nothing else evaluates it. Port changes to SurfaceQuery.
        //
        // `coast` returns what the coast was shaped from: x = signed metres to the waterline
        // (+ inland, - at sea), y = how rocky the shore is (0 beach, 1 cliff). The surf is driven by
        // that same distance, so the water runs up the very profile the ground was given.
        // `fire`: x = how bare and black with ash the ground is, y = how hot with lava.
        float elevAt(vec3 sd, float lodOct, int cap, out vec2 coast, out vec2 fire) {
            float unit = heightScale * EARTH_M;      // rendered metres per field unit
            float rel = unit / REF_UNIT_M;           // landforms are authored at the default relief
            float finest = EARTH_M / (detailFreq * exp2(lodOct));   // smallest cell in this level
            Raised raised = raisedAt(sd, finest);
            fire = vec2(raised.ash, raised.heat);
            Country k = countryAt(sd, raised);
            float valley = sampleCube(rivers, camPos + sd).r, openness = opennessOf(valley);
            vec3 bend = warpAt(sd);

            // Far enough above the sea the coast has no say, and most land is.
            float damp = 1.0, broad = 0.0, bay = 0.0, zc = (k.base - 0.05 * valley) * unit;
            bool upland = k.base > UPLAND_BASE;
            if (!upland) zc = coastElev(sd, raised.base, k, bend, lodOct, damp, broad, bay) * unit;

            bool near = abs(zc) < COAST_BAND && finest <= 2000.0;
            float wobble = 0.0, ripple = 0.0;
            if (near) ripple = shoreNoise(sd, bend, lodOct, cap, wobble) * damp * k.coastAmplitude * openness * unit;

            // ---- tablelands ----
            // Inland mountains have no room for them. By the sea they are what the coast's cliffs are
            // cut from, and there they stand as they are: the sea does the cutting.
            float shoreward = near ? 1.0 - smoothstep(80.0, 330.0, zc) : 0.0;
            float room = smoothstep(0.35, 1.0, openness) * uCliffs;   // rivers keep their valleys
            float level = k.level * room
                        * mix(1.0 - 0.95 * smoothstep(0.45, 0.95, k.massif) * (1.0 - k.strata), 1.0, shoreward);
            level *= smoothstep(0.08, 0.45, level) * rel;
            float lower = TABLE_LOWER * level, upper = TABLE_UPPER * level;
            vec3 rise;
            float bedrock = smoothstep(0.15, 0.6, k.strata);   // canyon country, with steps of its own
            float plateau = plateauUp(k, lower, upper, smoothstep(-0.12, 0.12, k.lowland) * (1.0 - shoreward),
                                      CANYON_M * rel * room * bedrock * (1.0 - shoreward), rise);
            float table = plateau * shoreward, start = plateau - table;
            float cliffs = smoothstep(TABLE_ONSET - 0.12, TABLE_ONSET, k.table) * (1.0 - shoreward) * min(1.0, lower / 80.0) * (1.0 - bedrock);
            Ground g = Ground(0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, -1000.0, 0.0, 0.0, 0.0);
            if (zc > 0.0 || near) g = groundAt(sd, k, bend, lodOct, cap, start, rise * (1.0 - shoreward), max(0.75 * cliffs, 0.35 * bedrock * (1.0 - shoreward)) * uErosion);

            // ---- the sea cliffs mountain country ends in ----
            // Where a mountainside already runs steeply into the water it needs no wall at its foot, and
            // elsewhere the wall rises and dies away along the shore, down to a beach.
            float steepCoast = 130.0 * rel * uCliffs * smoothstep(0.35, 0.8, k.massif) * smoothstep(-0.10, 0.10, k.lowland)
                             * smoothstep(-0.10, 0.55, g.crown) * (1.0 - smoothstep(0.35, 0.80, g.slope))
                             * (1.0 - smoothstep(90.0, 380.0, abs(zc)));
            float rocky = max(smoothstep(18.0, 70.0, table), near ? smoothstep(12.0, 45.0, steepCoast) : 0.0);
            // Headlands and coves of a rocky coast. They bend the height the waterline is read from, so
            // they move it along a slope it can follow; added to the distance they would cut slabs out of
            // the seabed wherever the distance itself has a crease.
            float head = HEADLAND_SLOPE * rocky;
            zc += bay * head;
            // ---- the country inland ----
            float zl = zc;
            if (zc > 0.0) {
                float lift = COAST_LIFT * 0.5 * detailAmp * k.coastAmplitude;
                float zi = (k.base - 0.05 * valley) * unit + (g.height + lift * unit) * openness;
                // Near a tableland, whatever the water left of it gets walls, and so do the hills in front
                // that are as high.
                if (cliffs > 0.0 && lower > 1.0) {
                    float worn = start + g.bold;
                    zi += (scarpsUp(worn, lower, upper, g.slope, 0.9 * k.soft, finest) - worn) * cliffs * openness;
                }
                // Counted from the threshold: a hundredth of a dune is already a step metres high.
                if (k.dunes > 0.01) zi += duneUp(sd, g.crown, finest) * clamp(0.75 + 1.3 * k.canyon, 0.25, 1.4) * (k.dunes - 0.01) / 0.99 * rel * uLowlands;
                if (k.strata > 0.01) {
                    // Canyon country is stepped along level beds of rock, so that whatever stands between
                    // two canyons is a flat cap over sheer walls.
                    zi = mix(zi, mesasUp(zi, 240.0 * rel, g.slope, finest), bedrock * smoothstep(50.0, 400.0, zi));
                }
                if (upland) {
                    zl = zi;
                } else {
                    // Plains keep clear of the sea, and ranges come down to it over the width of a
                    // foothill: handing over by the height of the coast alone would build a wall
                    // along every inlet.
                    // The limit follows the coast's height by the water and only its largest shapes
                    // behind, or every small ridge in it would come out as a fin more than twice as steep.
                    float reach = mix(zc, broad * unit, smoothstep(80.0, 350.0, zc));
                    zi = -softMax(-softMax(zi, 12.0 + 0.6 * min(zc, 400.0), 25.0), -60.0 - reach * (2.4 + reach / 1200.0), 60.0);
                    float own = smoothstep(5.0, 130.0, zc) * smoothstep(0.0, 450.0, broad * unit);
                    // What stands in front has its own gullies.
                    float most = 0.4 * zc;
                    zl = mix(zc + g.fine * most / (most + abs(g.fine) + 1e-3) * smoothstep(10.0, 60.0, zc), zi, own);
                }
            }

            // ---- distance to the waterline ----
            // Height over slope, with the slope measured on the coarse octaves alone. Local, exact
            // at the waterline and vague far from it, which is the right way round: everything
            // below fades out before the vagueness matters.
            float d, wander = 0.0;
            if (!near) {
                d = zc / 0.03;
            } else {
                vec3 p = camPos + sd;
                // World-fixed axes. The camera's own would turn as it travels and take the cliffs
                // with them.
                float eq = length(p.xy);
                vec3 e1 = eq > 1e-5 ? vec3(-p.y, p.x, 0.0) / eq : vec3(0.0, -1.0, 0.0);
                vec3 n1 = cross(p, e1);
                // On top of a knoll or along a low spit the slope all but vanishes. Under a cliff that
                // would read as being far inland, and a needle or a fin of rock would stand there; a
                // longer step sees over the edge.
                float slope = coastSlope(sd, e1, n1, mix(60.0, 150.0, rocky), k, lodOct, finest, head, zc);
                // Behind a cliff, the higher the ground the less a steep spot on it says about how near
                // the sea is.
                float far = abs(zc) / 70.0;
                slope = clamp(slope, mix(0.004, 0.022, rocky), mix(1.4, max(1.4 / (1.0 + far * far * far), 0.03), rocky));
                // Beaches sweep, rocky coasts are all coves and points.
                wander = wobble * mix(14.0, 50.0, rocky);
                d = zc / slope + wander;
                if (zc < 0.0) d = mix(d, min(d, -raised.offshore), raised.away);
            }

            float cove = smoothstep(60.0, 170.0, -bay) * rocky;
            float height = max(table, steepCoast);
            height *= clamp(1.9 + 1.1 * g.crown, 0.8, 2.5);
            height = -softMax(-height, -360.0 * rel, 80.0);

            // Stacks: pillars the sea has cut off from a rocky coast. They are land, so they enter
            // the distance itself and the water treats them as it does any other shore.
            float stack = -1000.0, ashore = d;
            if (near && rocky > 0.05) {
                // Held to a belt off the shore by the depth, which is smooth where the distance is not.
                stack = g.stack + 0.3 * g.notch - 60.0 * (1.0 - rocky) - 60.0 * smoothstep(0.0, 0.35, 0.10 - g.crown)
                      - 3.0 * max(-zc - 24.0, 0.0) - 1.5 * max(d + 22.0, 0.0);
                d = mix(d, max(d, stack), smoothstep(-40.0, -12.0, stack));
            }
            rocky = mix(rocky * (1.0 - 0.85 * cove), 1.0, smoothstep(-30.0, -5.0, stack));

            // ---- coast profile, metres against metres ----
            float ad = abs(d);
            float beach = d > 0.0 ? BEACH_SLOPE * min(d, 28.0) + 0.016 * max(d - 28.0, 0.0)
                                  : -BEACH_SLOPE * min(ad, 22.0) - 0.026 * max(ad - 22.0, 0.0)
                                    + 0.45 * exp(-(ad - 58.0) * (ad - 58.0) / 225.0);   // the bar
            float rock = d > 0.0 ? 0.35 * min(d, 8.0) + 0.03 * max(d - 8.0, 0.0)
                                 : -0.8 * min(ad, 7.0) - 0.09 * max(ad - 7.0, 0.0);
            float shore = mix(beach, rock, rocky);
            // Where the land climbs steeply there is no room for a beach behind the beach.
            float inland = max(smoothstep(70.0, 260.0, ad), smoothstep(6.0, 30.0, zc) * (1.0 - rocky)), z;
            if (d > 0.0) {
                z = mix(shore, zl, inland);
            } else {
                // The sea bed goes over from the shore's own profile to the country's by its depth, which
                // is smooth, and not by the distance, which jumps where two shores are equally near.
                float shelf = min(-shore, 9.0);
                z = -shelf - max(-zl - shelf, 0.0) * smoothstep(2.0, 60.0, -zl) * smoothstep(0.0, 120.0, ad);
                // The finer octaves roughen it by a share of its depth, or shoals would stand far out.
                ripple *= -0.4 * z / (abs(ripple) - 0.4 * z + 1.0e-3);
            }

            // The wall. Its foot is set back from the waterline, behind a pocket beach in a cove, and
            // its face is ragged, but neither moves the waterline: only d does.
            float face;
            // The wall keeps to the shore's larger shapes: following the finest wobble as well, it would
            // stand on every point of it as a fin.
            float up = cliffUp(height, ashore - wander - mix(4.0, 34.0, cove), max(ashore - 3.0, 0.0), g, cove, finest, face);
            if (stack > 4.0) {
                // Sheer walls on a wave-cut shelf, under a broken, more or less level top: as high as the
                // cliff behind lets it be, and a narrow one lower than that.
                float tall = height * clamp(0.26 + 0.010 * g.notch, 0.12, 0.55);
                float steep = min(5.0, tall / (4.0 * finest)), show = ledgesShow(1.0 / steep, finest);
                float climb = steep * (stack - 4.0), fray = 0.5 * (stack - 4.0);
                climb = steep * max(stack - 4.0 + clamp((0.9 + 1.2 * show * swayAt(climb)) * g.blocks, -fray, fray), 0.0);
                climb = -softMax(-climb, -tall, 0.12 * tall + 0.01);
                up = max(up, bedded(climb, 0.5 * show));
                face = max(face, smoothstep(4.0, 8.0, stack));
            }
            z += up;

            // Fine relief, held off the waterline, and never enough to flip land into sea or back:
            // the sign of the height is the sign of the distance, whatever the terms above add up to.
            float rough = ripple * smoothstep(4.0, 50.0, ad) * (d > 0.0 ? 1.0 - inland : 1.0)
                        + g.crag * (0.6 * face + (0.36 + 0.25 * k.massif + 0.9 * smoothstep(0.15, 0.8, g.slope))
                                                 * (1.0 - 0.99 * k.dunes) * smoothstep(20.0, 120.0, d));
            float least = 0.35 * (d > 0.0 ? min(shore, 3.0) : z);
            z = d > 0.0 ? max(z + rough, least) : min(z + rough, least);

            coast = vec2(clamp(d, -2000.0, 2000.0), rocky);
            return z / unit;
        }
        """;

    /// <summary>
    /// Reading the cached pyramid. Shared by the mesh vertices (which take their displacement from
    /// it), the fragment shading (normals, materials and shadows all read the same cache) and the
    /// sky pass (which needs the ground under the camera).
    /// </summary>
    private static readonly string PyramidGlsl = $$"""
        uniform sampler2DArray pyramid;
        uniform sampler2DArray coastMap;   // R metres to the waterline (+ inland), G rockiness, B ash, A lava
        uniform vec2  pyrCentre[{{HeightPyramid.Levels}}];   // per-level snapped centre, from the anchor
        uniform vec2  pyrAnchorOff;   // (camPos - anchor) . (east, north)
        uniform float pyrExtent0;
        uniform int   pyrLodBase;     // finest level drawn this frame
        uniform int   pyrLodTop;      // coarsest level drawn this frame
        uniform float eyeAlt;         // height above local ground, planet radii

        const float PYR_GRID = {{ClipmapMesh.Grid}}.0;

        float pyrExtentOf(int lvl) { return pyrExtent0 * exp2(float(lvl)); }
        float pyrSpacingOf(int lvl) { return 2.0 * pyrExtentOf(lvl) / {{HeightPyramid.Res}}.0; }

        /// Level whose texel spacing first reaches `want` radians, clamped to what was generated.
        int pyrLevelFor(float want) {
            float f = ceil(log2(max(want, 1e-12) / pyrSpacingOf(0)));
            return clamp(int(f), pyrLodBase, pyrLodTop);
        }

        /// Finest level that actually COVERS the anchor-frame point `en`. A clipmap level only
        /// spans its own square around the camera, so choosing a level by footprint alone and
        /// sampling a point beyond its edge clamps to the border texel -- some unrelated column
        /// of ground. That is how distant water was reading "no depth here" and rendering as a
        /// sheet of bare seabed with a square boundary.
        int pyrCoverLevel(vec2 en) {
            vec2 rel = en - pyrAnchorOff;   // level centres track the camera, not the anchor
            float m = max(abs(rel.x), abs(rel.y)) * 1.15;   // slack for the snapped centres
            float f = ceil(log2(max(m / pyrExtent0, 1.0)));
            return int(f);
        }

        /// The usable level for a sample at `en` whose desired texel spacing is `want`: fine
        /// enough for the footprint when possible, but never finer than coverage allows.
        int pyrLevelAt(vec2 en, float want) {
            return clamp(max(pyrLevelFor(want), pyrCoverLevel(en)), pyrLodBase, pyrLodTop);
        }

        // Signed elevation at an anchor-frame (east, north) offset, from one level.
        float pyrElev(vec2 en, int lvl) {
            float ext = pyrExtentOf(lvl);
            vec2 uv = (en - pyrCentre[lvl]) / (2.0 * ext) + 0.5;
            float v = textureLod(pyramid, vec3(uv, float(lvl)), 0.0).r;
            // Sentinel: never generated. Height zero would read as sea level and paint a square
            // lake, but only levels generated this frame are ever drawn, so this is a backstop.
            return v < -1e19 ? 0.0 : v;
        }

        // The coast the ground here was shaped by: x metres to the waterline, y rockiness.
        vec2 pyrCoast(vec2 en, int lvl) {
            vec2 uv = (en - pyrCentre[lvl]) / (2.0 * pyrExtentOf(lvl)) + 0.5;
            return textureLod(coastMap, vec3(uv, float(lvl)), 0.0).rg;
        }

        /// How bare and black with ash the ground is, and how hot with lava.
        vec2 pyrFire(vec2 en, int lvl) {
            vec2 uv = (en - pyrCentre[lvl]) / (2.0 * pyrExtentOf(lvl)) + 0.5;
            return textureLod(coastMap, vec3(uv, float(lvl)), 0.0).ba;
        }

        // The height a coarser level's MESH carries at `en` -- bilinear over that level's vertex
        // grid, not over its texels. This is what the morph has to converge to, and the difference
        // matters: a vertex spans two texels, so sampling the texture directly would land the fine
        // ring's boundary vertices off the coarse ring's triangle edge by the local curvature, and
        // that gap is exactly the hairline crack clipmaps are notorious for. Anchoring the grid on
        // the FINER level's centre is what makes it exact, because that is where the coarse ring's
        // inner boundary was displaced to.
        float pyrMeshElev(vec2 en, int lvl, vec2 gridAnchor) {
            float v = 2.0 * pyrExtentOf(lvl) / PYR_GRID;
            vec2 t = (en - gridAnchor) / v;
            vec2 f = floor(t);
            vec2 w = t - f;
            vec2 p0 = gridAnchor + f * v;
            float h00 = pyrElev(p0, lvl);
            float h10 = pyrElev(p0 + vec2(v, 0.0), lvl);
            float h01 = pyrElev(p0 + vec2(0.0, v), lvl);
            float h11 = pyrElev(p0 + vec2(v, v), lvl);
            return mix(mix(h00, h10, w.x), mix(h01, h11, w.x), w.y);
        }

        /// Camera altitude above the sphere: the ground it stands on plus the eye height. Both the
        /// mesh and the sky pass derive it the same way from the same texel, so they cannot disagree
        /// about where the horizon is.
        uniform float uCaveOver;   // the eye's altitude while it is in a cave, where no ground is under it; else 0
        float cameraAltitude() {
            if (uCaveOver > 0.0) return uCaveOver;
            return max(pyrElev(pyrAnchorOff, pyrLodBase), 0.0) * heightScale + eyeAlt;
        }
        """;

    /// <summary>Sky, air mass and the shared depth encoding: everything both passes shade with.</summary>
    private const string ShadeGlsl = WeatherGlsl.Air + """

        uniform sampler2D lut;       // biome palette by (moisture, temperature)
        uniform float lapse;
        uniform float ambient;
        uniform float iceTemp;
        uniform vec4 deepColor;
        uniform vec4 shallowColor;
        uniform vec4 iceColor;
        uniform vec4 beachColor;
        uniform vec4 riverTint;
        uniform int  pyrDebug;       // 1 = false-colour by clipmap level
        uniform int  oceanDebug;     // 1 = false-colour the ocean systems
        uniform int  uShadowSteps;

        // Atmospheric density e-folding height, in planet radii: 8.5 km / 6371 km, Earth-like.
        const float AIR_SCALE_H = 1.334e-3;
        const float DEPTH_FAR = 8.0;   // keep in step with GlSurfaceRenderer.DepthFar

        // Logarithmic depth, shared by the sky/sea pass and the mesh so the two composite against
        // each other exactly. Written per fragment rather than baked into the projection because
        // the encoding is not affine in clip space, and a per-vertex approximation of it goes
        // wrong on the coarse rings, whose triangles are kilometres across.
        float depthOf(float dist) {
            // Near the eye, 1 + dist has no digits left for dist: a float steps by 0.8 m there, and
            // window frames flickered through the walls they are set in. The series keeps them all.
            float x = max(dist, 0.0);
            float l = x < 0.01 ? x * (1.0 - x * (0.5 - x * (1.0 / 3.0 - 0.25 * x))) * 1.44269504 : log2(1.0 + x);
            return clamp(l / log2(1.0 + DEPTH_FAR), 0.0, 1.0);
        }
        /// And back.
        float distOf(float depth) {
            float y = depth * log2(1.0 + DEPTH_FAR) * 0.69314718;
            return y < 0.01 ? y * (1.0 + y * (0.5 + y * (1.0 / 6.0 + y / 24.0))) : exp(y) - 1.0;
        }

        float airDensity(float a) { return exp(-max(a, 0.0) / AIR_SCALE_H); }

        // How much day is left at this point on the surface: 1 in sunshine, 0 at night, with the
        // ramp spanning civil twilight (the sun a few degrees either side of the horizon). Sky,
        // haze and ambient all follow it -- the sky is sunlight scattered by the air, so when the
        // sun leaves, everything the air contributes has to leave with it.
        float daylightAt(vec3 up) { return smoothstep(-0.15, 0.10, dot(sunWorld, up)); }

        // ---- moons ---------------------------------------------------------------------------
        // Each moon is a directional light plus a disc in the sky. The disc is shaded as a tiny
        // sphere lit by the SAME sunWorld that lights the ground, so phases are geometry rather
        // than a setting: a moon 90 degrees from the sun renders as a half moon, and its light on
        // the ground scales with the same lit fraction (computed CPU-side into moonCol.w).
        const int MAX_MOONS = 4;
        uniform int   moonCount;
        uniform vec3  moonDir[MAX_MOONS];   // planet -> moon, unit, world space
        uniform vec4  moonCol[MAX_MOONS];   // rgb tint; w = night-light strength
        uniform vec2  moonDisc[MAX_MOONS];  // cos / sin of the disc's angular radius
        uniform float moonRefl[MAX_MOONS];  // disc brightness relative to the real Moon's albedo
        uniform sampler2D moonTex;          // NASA lunar albedo, equirectangular
        uniform float uMoonTexOn;

        // Moonlight falling on a surface with normal n. Nights only: in daylight the sun outshines
        // the moon by five orders of magnitude, so its real contribution is unrepresentable --
        // fading with daylight keeps day frames exact instead of uniformly 15% brighter.
        vec3 moonLight(vec3 n, vec3 up) {
            float night = 1.0 - daylightAt(up);
            if (night <= 0.001 || moonCount == 0) return vec3(0.0);
            vec3 acc = vec3(0.0);
            for (int i = 0; i < MAX_MOONS; i++) {
                if (i >= moonCount) break;
                float horizon = smoothstep(-0.05, 0.10, dot(moonDir[i], up));
                acc += moonCol[i].rgb * (moonCol[i].w * max(dot(n, moonDir[i]), 0.0) * horizon);
            }
            return acc * night;
        }

        // Fires on the ground, and what they light. From the eye, metres; the last number is how brightly.
        const int MAX_GLOWS = 8;
        uniform int uFireCount;
        uniform vec4 uFireAt[MAX_GLOWS];
        vec3 fireLight(vec3 m, vec3 n, vec3 up) {
            if (uFireCount == 0) return vec3(0.0);
            float sum = 0.0;
            for (int i = 0; i < MAX_GLOWS; i++) {
                if (i >= uFireCount) break;
                vec3 to = uFireAt[i].xyz + up * 0.45 - m;
                float r2 = dot(to, to);
                if (r2 > 900.0) continue;
                // It comes from flames as tall as a child, not from a point, so it reaches round corners.
                float faced = 0.22 + 0.78 * max(dot(n, to) / sqrt(r2 + 0.05), 0.0);
                sum += uFireAt[i].w * faced * 1.9 / (1.0 + 0.20 * r2) * (1.0 - smoothstep(500.0, 900.0, r2));
            }
            return vec3(1.0, 0.52, 0.20) * (sum * (1.0 - 0.93 * daylightAt(up)));
        }

        // What the sky gives and what the sun adds, put together. Colours here are as the screen shows
        // them, and light does not add up on that scale: a plain sum leaves a low sun hardly brighter
        // than the shade it casts, and shadows on the ground go unseen. The sky lights blue, the sun warm.
        const vec3 SKY_HUE = vec3(0.93, 1.0, 1.10), SUN_HUE = vec3(1.09, 1.0, 0.86);
        vec3 daylit(float sky, float sun) {
            return 1.09 * pow(pow(sky * SKY_HUE, vec3(2.2)) + (1.0 - pow(min(ambient, 1.0), 2.2)) * max(sun, 0.0) * SUN_HUE, vec3(1.0 / 2.2));
        }

        // Light goes in at one side of foam and comes out at all the others, so the shaded front of a
        // breaker is barely darker than its back.
        vec3 foamLight(vec3 n, vec3 up, float amb, float shadow) {
            float high = max(dot(up, sunWorld), 0.0);
            float lit = mix(max(dot(n, sunWorld), 0.0), 0.85 * high + 0.15 * smoothstep(0.0, 0.1, high), 0.72) * mix(0.5, 1.0, shadow);
            return daylit(amb, lit) + moonLight(n, up);
        }

        // The discs themselves, drawn over the sky (and into reflections, which is where the
        // glitter path on night water comes from).
        vec3 moonDiscs(vec3 dir) {
            vec3 acc = vec3(0.0);
            for (int i = 0; i < MAX_MOONS; i++) {
                if (i >= moonCount) break;
                float c = dot(dir, moonDir[i]);
                if (c < moonDisc[i].x) continue;
                // Reconstruct the moon-sphere normal at the point seen: x runs 0 at the disc's
                // centre to 1 at the limb, and the normal leans from -moonDir out to the rim.
                vec3 q = dir - moonDir[i] * c;
                float s = length(q);
                float x = clamp(s / max(moonDisc[i].y, 1e-6), 0.0, 1.0);
                vec3 nrm = normalize(q * (x / max(s, 1e-8)) - moonDir[i] * sqrt(1.0 - x * x));
                float lit = max(dot(nrm, sunWorld), 0.0);
                float edge = smoothstep(1.0, 0.97, x);   // soft limb

                // Surface detail from the albedo map. The moon is TIDALLY LOCKED, so its longitude
                // zero is pinned to the direction of the PLANET rather than to anything in world
                // space: the same face is turned toward us however far the moon has moved, which is
                // what keeps the maria still instead of rolling across the disc as it orbits.
                vec3 albedo = vec3(1.0);
                if (uMoonTexOn > 0.5) {
                    vec3 fwd = -moonDir[i];                       // moon -> planet: the near side
                    vec3 axis = vec3(0.0, 0.0, 1.0);              // the system's spin axis
                    vec3 mUp = normalize(axis - fwd * dot(axis, fwd));
                    vec3 mRight = cross(mUp, fwd);
                    float lat = asin(clamp(dot(nrm, mUp), -1.0, 1.0));
                    float lon = atan(dot(nrm, mRight), dot(nrm, fwd));
                    vec2 uv = vec2(lon / 6.2831853 + 0.5, 0.5 - lat / 3.14159265);

                    // textureLod, NOT texture. This sits inside divergent control flow -- the
                    // `continue` above means neighbouring pixels in a 2x2 quad usually miss the
                    // disc entirely -- and there the implicit-LOD form has UNDEFINED derivatives,
                    // so what it returns is up to the driver. It returned black, which multiplied
                    // the moon away. The smaller the disc the fewer fully covered quads there are,
                    // which is why this bit hardest from orbit and looked intermittent. An explicit
                    // level needs no derivatives and is defined anywhere; the texture has no
                    // mipmaps, so level 0 is the same fetch that was intended all along.
                    vec3 t = textureLod(moonTex, uv, 0.0).rgb;
                    // A sample of exactly zero is not a dark mare -- the darkest texel on the map
                    // is nowhere near black. It means the fetch came back empty, and multiplying
                    // by it deletes the moon from the sky. Fall back to the flat disc instead:
                    // losing surface detail is a blemish, losing the moon is a missing feature.
                    albedo = (t.r + t.g + t.b) > 0.001 ? t * 1.35 : vec3(1.0);
                }

                // The 0.05 floor is earthshine: the dark part of the face stays faintly visible.
                acc += moonCol[i].rgb * albedo * ((lit * 0.95 + 0.05) * moonRefl[i] * edge);
            }
            return acc;
        }

        // Moonlit air: how much the strongest moonlight lifts the night sky's brightness.
        float moonSkyGlow() {
            float g = 0.0;
            for (int i = 0; i < MAX_MOONS; i++) {
                if (i >= moonCount) break;
                g += moonCol[i].w * smoothstep(-0.05, 0.15, dot(moonDir[i], camPos));
            }
            return min(g, 1.0);
        }

        // Fades with height above the GROUND, not above the sphere. Relief is exaggerated 2.5x, so
        // altitude above the sphere reads as 11 km while standing on an ordinary ridge, and driving
        // the fade from it would open space overhead wherever the terrain happens to be high.
        // The clear sky's own light, without the discs in it.
        vec3 clearGlow(vec3 dir) {
            float up = clamp(dot(dir, camPos), -0.1, 1.0);
            vec3 horizon = vec3(0.80, 0.85, 0.93);
            vec3 zenith = vec3(0.22, 0.42, 0.78);
            vec3 c = mix(horizon, zenith, pow(max(up, 0.0), 0.55));
            float s = max(dot(dir, sunWorld), 0.0);
            float day = daylightAt(camPos);
            // Low sun reddens the sky it lights; the two smoothsteps put the warmth at the horizon
            // band around sunset and fade it out again into night.
            vec3 warm = vec3(1.0, 0.55, 0.32);
            c = mix(c, warm, (1.0 - day) * day * 2.0 * pow(s, 3.0));
            c += vec3(1.0, 0.93, 0.80) * (pow(s, 16.0) * 0.14);
            // Night: the blue is scattered sunlight, so it goes out with the sun -- except for
            // what the moons put back. Moonlit air is the same scattering with a dimmer source,
            // which is why a full-moon night sky is recognisably blue-grey rather than black.
            c *= mix(0.022 + 0.11 * moonSkyGlow(), 1.0, day);
            // The sky is lit air, so it has to go out as the air does. Without this, "space" stays
            // a bright blue wall and the planet has no limb to be seen against from orbit. The sun
            // and the moons survive both fades -- they are not atmospheric.
            return mix(vec3(0.015, 0.018, 0.035), c, sqrt(clamp(airDensity(eyeAlt), 0.0, 1.0)));
        }

        vec3 skyDiscs(vec3 dir) {
            return vec3(1.0, 0.95, 0.88) * (pow(max(dot(dir, sunWorld), 0.0), 1100.0) * 1.6) + moonDiscs(dir);
        }

        // The sky as it is, clouds and all: what lights a slope and what water mirrors.
        vec3 skyGlow(vec3 dir) {
            vec3 c = clearGlow(dir);
            if (uWeatherOn < 0.5) return c;
            vec4 over = domeOf(dir);
            return over.rgb + c * over.a;
        }

        vec3 skyColor(vec3 dir) { return skyGlow(dir) + skyDiscs(dir) * (uWeatherOn < 0.5 ? 1.0 : domeOf(dir).a); }

        // Aerial perspective from air mass, not from raw distance.
        //
        // This used to be 1 - exp(-dist * 30), a uniform-density fog. Uniform density has no top,
        // so every sufficiently long ray saturates: from a few tens of kilometres up the whole
        // frame turned into a flat blue-grey wash with the terrain still correctly rendered
        // underneath it. An atmosphere has to end somewhere.
        //
        // Density falls off exponentially with altitude, and along a ray whose altitude runs
        // roughly linearly from a0 to a1 the optical depth integrates in closed form:
        //     integral(exp(-a(s)/H) ds) = L * H/(a0-a1) * (exp(-a1/H) - exp(-a0/H))
        // Near the ground that reduces to L (dense air the whole way); from orbit it converges to
        // H, because the ray only crosses a thin shell. Same constant 30, so the near-ground look
        // is unchanged.
        float fogOf(float dist, float alt0, float altHit) {
            float da = alt0 - altHit;
            float airMass = abs(da) < 1e-9
                ? dist * airDensity(alt0)
                : dist * (AIR_SCALE_H / da) * (airDensity(altHit) - airDensity(alt0));
            return 1.0 - exp(-max(airMass, 0.0) * 30.0 - bankOf(dist, alt0, altHit));
        }

        vec3 hazeColor(vec3 dir) {
            vec3 c = mix(vec3(0.80, 0.85, 0.93), vec3(1.0, 0.93, 0.80),
                         pow(max(dot(dir, sunWorld), 0.0), 8.0) * 0.5);
            // Under cloud nothing shines into it from the side.
            c = mix(c, greyAir(), uAir.x * 0.92);
            // Haze is in-scattered sunlight; at night there is little to in-scatter.
            return c * mix(0.022 + 0.08 * moonSkyGlow(), 1.0, daylightAt(camPos)) + vec3(0.40, 0.45, 0.58) * uAir.z;
        }

        // Ambient is mostly skylight, so it follows the day out -- but not to zero. The floor is
        // the atmosphere itself: air scatters light around the terminator and back off the night
        // sky (the same diffusion that makes twilight a thing), so the dark side of a planet with
        // an atmosphere is dim, never black.
        // Thin cloud spreads the sun's light about, a thunderhead keeps it.
        float ambientAt(vec3 up) {
            return ambient * mix(0.20, 1.0, daylightAt(up)) * mix(1.0, mix(1.36, 0.82, uAir.y), uAir.x) + 0.42 * uAir.z;
        }


        // ---- the atmosphere seen from outside: a thin scattering shell ------------------------
        // What makes a planet look real from orbit is the limb: a band of glowing air, white-cyan
        // where the line of sight grazes the dense bottom, deep blue above, gone within ~100 km of
        // a 6,371 km sphere -- and orange where the band crosses the terminator, because that
        // light arrives through a great deal more air.
        //
        // This is single scattering collapsed to one sample: in an exponential atmosphere nearly
        // all the air along a grazing ray sits at its closest approach to the ground, so the whole
        // integral is well modelled by (density there) x (effective chord). Rayleigh's 1/lambda^4
        // does the rest -- blue dominates what the air scatters IN, red dominates what it lets
        // THROUGH -- which yields both the blue limb and the sunset ring from the same constants,
        // with no ray march.
        const vec3 BETA_R = vec3(0.30, 0.65, 1.35);   // relative Rayleigh scattering, r/g/b
        // The glow's scale height, slightly taller than the density scale height: the tenuous
        // upper air still scatters visibly against black, and this is what sets how thin the
        // band looks. ~14 km puts the visible edge near 90 km, matching the photographs.
        const float GLOW_H = 2.2e-3;

        vec3 atmosphereLimb(float a0, float b, vec3 dir) {
            float r0 = 1.0 + a0;
            // Altitude the ray bottoms out at: its closest approach to the centre, or the camera
            // itself when the ray already points away from the planet.
            float tc = max(-b, 0.0);
            float h = tc > 0.0 ? sqrt(max(r0 * r0 - b * b, 0.0)) - 1.0 : a0;
            float rho = exp(-max(h, 0.0) / GLOW_H);

            // How much sun the densest point receives, with a soft terminator: the shell stays lit
            // a little past it because of its height.
            vec3 p = normalize(camPos * r0 + dir * tc);
            float sunH = dot(sunWorld, p);
            float lit = smoothstep(-0.22, 0.18, sunH);

            // Sunlight reddens by the air it crosses to reach the shell: near the terminator that
            // path is long, so the transmitted light -- and therefore the band -- turns orange.
            vec3 tSun = exp(-BETA_R * (rho * mix(7.0, 0.3, smoothstep(-0.05, 0.45, sunH))));

            // In-scatter along the view chord, plus a Mie-ish forward lobe that brightens the band
            // to white where it passes near the sun.
            vec3 glow = (1.0 - exp(-BETA_R * (rho * 6.0))) * tSun * lit;
            float mie = pow(max(dot(dir, sunWorld), 0.0), 48.0) * rho * lit;
            return glow * 1.1 + vec3(1.0, 0.95, 0.85) * (mie * 0.8);
        }

        // ---- exact ray/sphere intersection ---------------------------------------------------
        // Near intersection with the sphere of radius 1+h, or -1 if the ray misses it entirely.
        // Stable root: q sums two positives, the near root is c/q. The textbook form cancels
        // catastrophically for near-nadir rays, which is how looking straight down at water used to
        // produce a light disc ringed with dither.
        float sphereEntry(float a0, float b, float h) {
            float c = a0 * (2.0 + a0) - h * (2.0 + h);    // r0^2 - (1+h)^2
            if (c <= 0.0) return 0.0;                     // already inside this shell
            float disc = b * b - c;
            if (disc < 0.0) return -1.0;                  // passes by
            float q = -b + sqrt(disc);
            return q > 1e-20 ? c / q : -1.0;
        }

        // False-colour by clipmap level: levels cycle through distinct hues so the ring structure
        // and the morph bands are directly visible instead of inferred from artifacts. This should
        // have existed before the pyramid did -- several of its bugs were level-selection mistakes
        // that would have been obvious here and were invisible in a normal render.
        vec3 lodColor(float level) {
            return 0.5 + 0.5 * cos(6.2831853 * (level / 6.0) + vec3(0.0, 2.094, 4.188));
        }
        """;

    /// <summary>
    /// The ocean's field queries: depth, shoreline geometry, the Gerstner wave field, and the
    /// breaking/whitecap criteria derived from it. Shared by the water pass (which shades it), the
    /// foam field's update pass (which accumulates from it) and the terrain pass (wet sand), so
    /// every consumer is looking at literally the same sea.
    /// </summary>
    private const string OceanGlsl = """
        // ================= OceanDepthSystem =================================================
        // Depth and the shoreline geometry, read from the same cached height pyramid the terrain
        // is built from -- so the sea floor the waves feel IS the sea floor that is drawn.

        const float R_METERS = 6371000.0;

        uniform float uSeaTime;        // seconds; the field is a pure function of this and position

        // ---- coordinate precision -----------------------------------------------------------
        // Everything below works in metres measured from the CAMERA, never from the pyramid
        // anchor. The anchor sits up to 64 km away, and a float32 that large resolves ~4 mm: a
        // metre-scale noise lattice loses its fractional part and breaks into per-pixel dither,
        // and a Gerstner phase (k.x reaching 450,000 radians) quantises to ~0.03 rad, which is
        // enough to wreck the surface itself. The world-anchoring the camera-relative frame gives
        // up is handed back as these offsets, computed on the CPU in double precision: a phase
        // per wave, and a lattice offset per noise scale. Same trick the terrain's octave anchors
        // have always used, and exact rather than approximate -- gnoiseV repeats every PERIOD
        // cells, so an offset reduced modulo PERIOD names the identical point.
        uniform vec2 uNoiseOff[3];   // one per scale below
        uniform vec2 uFishOff;

        const float NS_GRAIN  = 0.06;
        const float NS_RIPPLE = 0.42;    // the larger ripples, and the bites out of the water's edge
        const float NS_FINE   = 0.9;     // the smaller of both

        /// Noise lattice coordinate for scale slot `i` at camera-relative metres `xL`.
        vec3 nCoord(int i, float scale, vec2 xL, float t) {
            return vec3(xL * scale + uNoiseOff[i], t);
        }
        uniform float uShoalDeep;      // m: deeper than this is untouched deep water
        uniform float uShoalShallow;   // m: shallower than this is fully shoaled
        uniform float uBreakDepth;     // m: the breaker band straddles this depth
        uniform float uWashDepth;      // m: amplitude has gone by here; the wash takes over
        uniform float uShoalAmp;
        uniform float uShoalSteep;
        uniform float uShoalPhase;
        uniform float uRefraction;
        uniform float uWhitecapThreshold;
        uniform float uWhitecapAmount;
        uniform float uBreakThreshold;
        uniform float uBreakerStrength;
        uniform float uWashStrength;
        uniform float uRunup;          // m of beach a typical wave climbs, along the ground
        uniform float uSwashPeriod;    // seconds between waves arriving on the sand
        uniform float uSurfBeat;      // waves that have arrived since the sea began
        uniform float uSurfHeight;     // m, trough to crest, of a typical wave as it reaches the surf
        uniform float uSurfOut;        // m off the coast the surf's own waves first show
        uniform float uSurfPace;       // periods a wave takes over the last metres, see surfTravel
        uniform float uSurfLead;       // m, how much further out than it is a wave behaves as if it were
        uniform float uSurfFoam;       // how much white water a broken wave makes, 1 = a fair day's
        uniform float uStorm;
        uniform float uChop;             // slope of all the small waves a wind raises
        uniform vec2  uWindEn;           // the way it blows from, along east and north
        uniform float uSwellTop;         // m, the highest crests of the open sea
        uniform float uFoamLife;       // seconds
        uniform float uWetDry;         // seconds

        /// Sea-floor elevation (field units) at an anchor-frame point, at the finest level that
        /// both resolves `want` and actually covers the point.
        float seaFloorAt(vec2 en, float want) { return pyrElev(en, pyrLevelAt(en, want)); }

        /// Water depth in metres. Zero on land.
        float waterDepthAt(vec2 en, float want) {
            return max(-seaFloorAt(en, want), 0.0) * heightScale * R_METERS;
        }

        /// Gradient of the sea floor in metres per metre, at the coastal scale rather than the
        /// wave scale: breakers should line up with the beach, not with every sandbar on it.
        vec2 shoreGradient(vec2 en, out float slopeMag) {
            int lvl = pyrLevelAt(en, 64.0 / R_METERS);
            float sp = pyrSpacingOf(lvl);
            float ge = pyrElev(en + vec2(sp, 0.0), lvl) - pyrElev(en - vec2(sp, 0.0), lvl);
            float gn = pyrElev(en + vec2(0.0, sp), lvl) - pyrElev(en - vec2(0.0, sp), lvl);
            vec2 g = vec2(ge, gn) * heightScale / (2.0 * sp);   // dimensionless rise/run
            slopeMag = length(g);
            return slopeMag > 1e-7 ? g / slopeMag : vec2(0.0, 1.0);
        }

        /// 0 in deep water, 1 in fully shoaled water. Smooth by construction: every wave parameter
        /// downstream is driven off this rather than off a depth threshold, so nothing snaps.
        float shallowFactorOf(float depthM) {
            return 1.0 - clamp((depthM - uShoalShallow) / max(uShoalDeep - uShoalShallow, 0.01),
                               0.0, 1.0);
        }

        // ================= ShorelineSystem ===================================================
        // Where this point is relative to the water's edge. The terrain generator shaped the coast
        // from a signed distance and stored it next to the height, so nothing is estimated here:
        // the surf reads the same distance the beach was graded by. (It used to divide local height
        // by local slope, which has no answer on flat ground, which is what beaches are.)

        /// The one spacing every shore POSITION query uses. Fixed, never distance-derived: the
        /// level a query lands on decides how sharp the coastline is, and letting that follow the
        /// camera made the whole swash zone breathe as you walked towards or away from it.
        const float SHORE_SPACING = 2.0 / R_METERS;
        const float SHORE_BROAD = 16.0 / R_METERS;       // and the one for what waves feel as a whole

        /// How well the cache resolves the shoreline here, 1 = fully, 0 = not at all. The finest
        /// feature of the coastline is 30 m across; past the range where texels can hold that, the
        /// shore effects stop rather than guess.
        float shoreDetailAt(vec2 en) {
            float sp = pyrSpacingOf(pyrLevelAt(en, SHORE_SPACING)) * R_METERS;
            return 1.0 - smoothstep(10.0, 26.0, sp);
        }

        struct Shore {
            float dist;       // metres to the waterline along the ground; + land, - water
            float rocky;      // 0 beach .. 1 cliff
            vec2  toShore;    // unit, points up the beach
            float sure;       // 0..1; 0 where two shores are equally near and "the" distance folds
            float bed;        // m of water, over the shape of the coast rather than each rock on it
        };

        Shore shoreAt(vec2 en) {
            Shore sh;
            vec2 c = pyrCoast(en, pyrLevelAt(en, SHORE_SPACING));
            sh.dist = c.x;
            sh.rocky = c.y;
            // Direction over a wider step than position, so waves face the beach and not each dent
            // in it.
            int lvl = pyrLevelAt(en, SHORE_BROAD);
            float sp = pyrSpacingOf(lvl);
            vec2 g = vec2(pyrCoast(en + vec2(sp, 0.0), lvl).x - pyrCoast(en - vec2(sp, 0.0), lvl).x,
                          pyrCoast(en + vec2(0.0, sp), lvl).x - pyrCoast(en - vec2(0.0, sp), lvl).x);
            float gl = length(g);
            sh.sure = smoothstep(0.45, 0.85, gl / (2.0 * sp * R_METERS));
            // At this one spacing too. The waves shorten by it, and when it followed the pixel the
            // swell broke along the line where the next level took over.
            sh.bed = max(-pyrElev(en, lvl), 0.0) * heightScale * R_METERS;
            float slope;
            // The stored distance is clamped far out to sea; the sea floor still has a direction.
            sh.toShore = gl > 1e-3 ? g / gl : shoreGradient(en, slope);
            return sh;
        }

        /// Where the surf's own waves stand in for the open sea's, 0..1. Not where the distance field
        /// folds, which put a sharp corner in every crest. Off a cliff the water is deep almost to the
        /// foot, so the sea's own waves come most of the way.
        float surfFrom(float rocky) { return 1.4 * uSurfOut * (1.0 - 0.62 * rocky); }   // m off the coast
        float surfLines(Shore sh) {
            float from = surfFrom(sh.rocky);
            return sh.sure * smoothstep(-from, -0.43 * from, sh.dist);
        }

        // ================= OceanWaveSystem ===================================================
        // The Gerstner sum. Crests pinch and troughs broaden because each component displaces
        // horizontally as well as vertically -- the thing a sum of sines cannot do and the reason
        // real swell reads as swell.

        const int MAX_WAVES = 16;
        const int MAX_GROUPS = 4;

        uniform int  uWaveCount;
        uniform int  uGroupCount;
        uniform vec4 uWaveA[MAX_WAVES];    // xy dir, z wavenumber (rad/m), w amplitude (m)
        uniform vec4 uWaveB[MAX_WAVES];    // x omega, y steepness Q, z phase0, w group
        uniform vec4 uGroupP[MAX_GROUPS];  // x omega, y phase0, z wavenumber, w weight
        uniform vec2 uGroupD[MAX_GROUPS];

        struct Ocean {
            float height;    // metres above still water
            vec2  slope;     // d(height)/d(east,north)
            vec2  velocity;  // horizontal surface velocity, m/s -- what foam drifts on
            float steepness; // Gerstner folding measure: 0 flat, 1 the cusp at which water breaks
            float setLevel;  // 0..1 how big the current set is here
            float lost;      // variance of the slope of whatever waves were too fine to draw
        };

        // Low over the water a pixel covers a strip, long away from the eye and no wider than ever. A wave
        // that comes at the eye is lost in it while one that crosses the view can still be seen, so the
        // pass that shades the sea says which way it looks and how wide a pixel is there, in metres.
        vec2 seaLook = vec2(0.0);
        float seaWide = 0.0;
        float footAcross(vec2 d, float lodFade) {
            if (seaWide <= 0.0) return lodFade;
            float c = dot(d, seaLook);
            return sqrt(mix(seaWide * seaWide, lodFade * lodFade, c * c));
        }

        /// The wave-group envelopes at a point. Groups beat against each other, so the sea arrives
        /// in sets rather than as a metronome.
        void groupEnvelopes(vec2 xM, out float env[MAX_GROUPS], out float setLevel) {
            setLevel = 0.0;
            float wsum = 0.0;
            for (int g = 0; g < MAX_GROUPS; g++) {
                env[g] = 1.0;
                if (g >= uGroupCount) continue;
                vec4 gp = uGroupP[g];
                float ph = gp.z * dot(uGroupD[g], xM) - gp.x * uSeaTime + gp.y;
                // Never all the way to zero: a group that vanishes leaves a glassy patch.
                float e = 0.45 + 0.55 * (0.5 + 0.5 * sin(ph));
                env[g] = e;
                setLevel += e * gp.w;
                wsum += gp.w;
            }
            setLevel = wsum > 1e-6 ? clamp((setLevel / wsum - 0.45) / 0.55, 0.0, 1.0) : 0.5;
        }

        /// What the bottom does to the height of the open sea's waves.
        float swellScale(float depthM, Shore sh) {
            // Amplitude collapses through the last metre: water cannot carry a two-metre swell in
            // eighty centimetres of depth, and letting it try is what makes waves march up beaches.
            // Cubed, not linear. A thin sheet of water over sand is glassy -- it cannot carry a
            // slope -- and letting it keep one meant the surface normal still swung through a full
            // fresnel range in 30 cm of water, which banded the bottom wherever a bar came up.
            float washFade = pow(smoothstep(0.0, uWashDepth, depthM), 3.0);
            // The surf brings its own waves, timed to land when their swash does. The open sea's
            // carry on underneath as a swell too low to argue with them.
            return mix(1.0, uShoalAmp, shallowFactorOf(sh.bed)) * washFade * (1.0 - 0.72 * surfLines(sh));
        }

        // Refraction swings crests to face the beach as they feel the bottom. It is written as a
        // phase, L*exp(d/L) in the distance to shore, whose gradient is the bend: one near the
        // sand, nothing out at sea. Turning each wave's direction instead looks equivalent and is
        // not. The phase is that direction dotted with metres from the camera, so a kilometre
        // away a degree of turn was several wavelengths, and the sea wound itself into swirls.
        const float BEND_M = 130.0;
        float swellBend(float dist) { return uRefraction * exp(min(dist, 0.0) / BEND_M); }

        // Shed components the pixel cannot resolve, longest-lived first.
        float swellKept(float wavenumber, float lodFade) { return 1.0 - smoothstep(0.35, 1.0, lodFade * wavenumber); }

        /// The height alone, for finding where a line of sight meets the waves. The envelopes, the
        /// scale and the shoaling are those of one point on the line; only the phase is followed.
        float swellHeight(vec2 xM, float dist, float env[MAX_GROUPS], float scale, float shoalPhase, float lodFade) {
            float h = 0.0, bend = swellBend(dist);
            for (int i = 0; i < MAX_WAVES; i++) {
                if (i >= uWaveCount) break;
                vec4 a = uWaveA[i];
                vec4 b = uWaveB[i];
                float kept = swellKept(a.z, lodFade);
                if (kept <= 0.001) continue;
                h += a.w * env[int(b.w)] * kept
                   * sin(a.z * (dot(a.xy, xM) + BEND_M * bend) - b.x * uSeaTime + b.z + shoalPhase);
            }
            return h * scale;
        }

        /// Evaluates the whole field at a point. `xM` is metres in the anchor frame -- a fixed
        /// world position, so crests stay where they are as the camera moves past them.
        Ocean oceanAt(vec2 xM, float depthM, Shore sh, float lodFade) {
            Ocean o;
            o.height = 0.0;
            o.slope = vec2(0.0);
            o.velocity = vec2(0.0);
            o.steepness = 0.0;
            o.lost = 0.0;

            float env[MAX_GROUPS];
            groupEnvelopes(xM, env, o.setLevel);

            float shallow = shallowFactorOf(sh.bed);
            float ampScale = swellScale(depthM, sh);
            float steepScale = mix(1.0, uShoalSteep, shallow);
            float bend = swellBend(sh.dist);
            // Shoaling phase: its gradient IS the local increase in wavenumber, which is how the
            // wavelength shortens and the crests slow without the field ever tearing.
            float shoalPhase = uShoalPhase * shallow;

            for (int i = 0; i < MAX_WAVES; i++) {
                if (i >= uWaveCount) break;
                vec4 a = uWaveA[i];
                vec4 b = uWaveB[i];

                float compFade = swellKept(a.z, footAcross(a.xy, lodFade));
                float whole = a.z * a.w * ampScale * env[int(b.w)];
                o.lost += 0.5 * whole * whole * (1.0 - compFade * compFade);
                if (compFade <= 0.001) continue;

                vec2 d = normalize(a.xy + sh.toShore * bend + 1e-5);
                float k = a.z;
                float amp = a.w * ampScale * env[int(b.w)] * compFade;
                float q = b.y * steepScale;

                float phase = k * (dot(a.xy, xM) + BEND_M * bend) - b.x * uSeaTime + b.z + shoalPhase;
                float sp = sin(phase), cp = cos(phase);
                float ka = k * amp;

                o.height += amp * sp;
                o.slope += d * (ka * cp);
                o.steepness += q * ka * sp;
                o.velocity -= d * (q * amp * b.x * sp);
            }
            return o;
        }

        /// Surface normal in the local frame from a Gerstner evaluation (GPU Gems ch.1 eq. 12).
        vec3 oceanNormal(Ocean o, vec3 up, vec3 e2, vec3 n2) {
            float z = max(1.0 - o.steepness, 0.05);
            return normalize(up * z - e2 * o.slope.x - n2 * o.slope.y);
        }

        // ================= WaveBreakingSystem ================================================
        // Nothing here folds the water over: the surface stays a height field and the break is a
        // detected *condition* that downstream layers dress. The condition comes out of the wave
        // field itself, so foam can only ever appear where a crest genuinely stands up -- never in
        // a trough, never randomly.

        /// Open water whitecapping: the crest is too steep to hold together.
        float whitecapAt(Ocean o) {
            float crest = max(o.steepness, 0.0);
            float t = uWhitecapThreshold * mix(1.0, 0.34, uStorm);   // storms whiten sooner
            return clamp((crest - t) * (2.4 * uWhitecapAmount), 0.0, 1.0);
        }

        /// Shallow-water breaking. Peaks in the breaker band and dies away on both sides: deep
        /// water does not break, and by the time the water is ankle deep the wave is already wash.
        float breakerAt(Ocean o, float depthM, Shore sh) {
            float band = smoothstep(uBreakDepth * 2.6, uBreakDepth, depthM)
                       * smoothstep(uWashDepth * 0.5, uBreakDepth * 0.75, depthM);
            // Depth alone is not enough. A broad shallow shelf is at breaking depth for hundreds
            // of metres, so a purely depth-driven breaker line detaches from the coast and hangs
            // out in open water with clear shallows on both sides -- which reads as a white band
            // sitting in the middle of nowhere. Surf belongs to the shore, so it fades out with
            // distance from it as well.
            float nearShore = 1.0 - smoothstep(90.0, 260.0, abs(sh.dist));
            float crest = max(o.steepness, 0.0);
            float pitch = clamp((crest - uBreakThreshold) / 0.35, 0.0, 1.0);
            // Inside the surf the lines below are the breakers.
            return band * nearShore * pitch * uBreakerStrength * (1.0 - surfLines(sh));
        }

        // ================= SwashSystem ========================================================
        // What the sea does in its last hundred metres: waves stand up as the bottom rises, break,
        // run in as walls of white water, climb the sand as a thin sheet, stop, and drain back,
        // leaving foam and wet sand. Against a cliff there is no room to break, so they slap and
        // drain instead.
        //
        // The layering follows Cyanilux's shoreline breakdown
        // (https://www.cyanilux.com/tutorials/shoreline-shader-breakdown/), with metres to the
        // waterline standing in for its UV gradient. The idea that carries it is that the incoming
        // waves and the swash are ONE phase, so each wave that reaches the sand is the one that
        // then runs up it.
        //
        // All of it is a closed-form function of position and time. The sheet, its foam and the
        // sand it wetted used to be read back from the foam field, whose texels are 2 m -- coarser
        // than anything here. Asking "when did water last cover this spot" instead has an exact
        // answer at any zoom, and needs no history to warm up.

        /// The ground one pixel covers: the two axes of its ellipse, metres. Along the line of sight
        /// it is many times longer than across it, and foam seen from standing height needs both.
        struct Foot { vec2 across; vec2 along; };

        Foot footOf(vec2 look, float across, float along) {
            float l = length(look);
            vec2 d = l > 1e-6 ? look / l : vec2(0.0, 1.0);
            return Foot(vec2(-d.y, d.x) * across, d * along);
        }

        /// How much of direction `u` the pixel spans.
        float footOn(Foot f, vec2 u) { return length(vec2(dot(f.across, u), dot(f.along, u))); }

        // ---- what varies along a coast ----

        // Everything about a wave that varies along the coast comes from one smooth noise. It is a
        // small texture because finding a crest along the line of sight asks for it dozens of times
        // a pixel. Cells wrap every SURF_CELLS, and each wave reads its own shifted copy.
        uniform sampler2D surfNoise;
        uniform vec2 uSurfOff[3];        // the camera's place in the cells, one per scale below
        const float SURF_CELLS = 16.0;   // FoamPattern.SwellCells
        const float SURF_SCALE[3] = float[](0.011, 0.085, 0.045);
        const int SURF_SET   = 0;        // stretches of beach a wave reaches together
        const int SURF_LOBE  = 1;        // the scallops of a swash front
        const int SURF_CREST = 2;        // how far a wave's crest stays one height

        float surfNoiseAt(int i, vec2 xM, float copy) {
            vec2 cell = xM * SURF_SCALE[i] + uSurfOff[i];
            return textureLod(surfNoise, cell / SURF_CELLS + fract(copy * vec2(0.61803, 0.75488)), 0.0).r;
        }

        // ---- foam ----

        uniform sampler2D foamPattern;   // R net, G bubbles, B cloud, A filaments (see FoamPattern.cs)
        uniform vec2 uFoamPatOff;        // the camera's place in the tile
        uniform vec2 uFoamSun;           // which way the sun is, along the ground
        const float FOAM_TILE = 22.0;    // m, FoamPattern.TileMetres
        // Each finer layer is the same tile turned 18 degrees and shrunk by sqrt(10), which is enough
        // to hide the repeat. Whole numbers, so the wrapped offset still names the same point.
        const mat2 FOAM_FINER = mat2(3.0, -1.0, 1.0, 3.0);

        const float FOAM_FLAT = 1.6;     // how much what lies on sand is squeezed towards the water

        struct Foam { float cover; float tone; };

        /// White in the light, and the sky's colour in its own hollows.
        vec3 foamColour(float tone) { return mix(vec3(0.62, 0.70, 0.77), vec3(0.985, 0.99, 0.995), smoothstep(0.60, 0.98, tone)); }

        /// Foam that thins the way foam does. Fresh, it is a white raft pricked with small holes; as
        /// it ages the holes run together into cells metres wide, and in the end only strands are
        /// left. `cover` is the fraction still white, and does duty as the age.
        /// `strand` trades the net for long filaments, and `flatten` squeezes the pattern along
        /// `lay`, so that what lies on sand runs along the beach.
        Foam foamLace(vec2 pM, float cover, float strand, vec2 lay, float flatten, Foot f) {
            Foam r = Foam(0.0, 1.0);
            if (cover <= 0.01) return r;
            f.across += lay * (dot(f.across, lay) * flatten);
            f.along  += lay * (dot(f.along, lay) * flatten);

            // No raft is stirred evenly. Drawn out here and bunched up there, the tile also stops
            // repeating in step with itself, which from the air made it look printed.
            vec2 stir = vec2(surfNoiseAt(SURF_LOBE, pM, 3.7), surfNoiseAt(SURF_LOBE, pM, 8.3));
            pM += 1.3 * stir + 9.0 * vec2(surfNoiseAt(SURF_SET, pM, 5.1), surfNoiseAt(SURF_SET, pM, 9.9));

            vec2 uv = pM / FOAM_TILE + uFoamPatOff;
            vec2 gx = f.across / FOAM_TILE, gy = f.along / FOAM_TILE;
            vec4 a = textureGrad(foamPattern, uv, gx, gy);
            uv = FOAM_FINER * uv; gx = FOAM_FINER * gx; gy = FOAM_FINER * gy;
            vec4 b = textureGrad(foamPattern, uv, gx, gy);
            // Piled up it is as lumpy as snow. One more look, a hand's breadth towards the light,
            // says which side of a lump this is.
            float b2 = textureGrad(foamPattern, uv + FOAM_FINER * uFoamSun * 0.0026, gx, gy).b;
            uv = FOAM_FINER * uv; gx = FOAM_FINER * gx; gy = FOAM_FINER * gy;
            vec4 c = textureGrad(foamPattern, uv, gx, gy);
            float c2 = textureGrad(foamPattern, uv + FOAM_FINER * (FOAM_FINER * uFoamSun) * 0.0010, gx, gy).b;
            uv = FOAM_FINER * uv; gx = FOAM_FINER * gx; gy = FOAM_FINER * gy;
            vec4 d = textureGrad(foamPattern, uv, gx, gy);

            // Patchy: some of a raft is always thinner than the rest, and it shows more as it goes.
            float left = min(cover * (1.0 + mix(1.0, 0.5, min(cover, 1.0)) * (a.b - 0.5 + 0.9 * stir.x)), 1.0);
            left = max(left, 0.0);
            left -= 0.30 * left * (1.0 - left);           // the thinner, the sooner it lets go

            // Cells of 2 m, 60 cm, 20 cm and 6 cm, the last two with bubbles in them. Each is cut on
            // its own, and white is where none of them has a hole. Adding them up and cutting once
            // opens the small holes in rings around the middles of the large ones, like paw prints.
            vec4 net = vec4(mix(a.r, a.a, strand), mix(b.r, b.a, 0.6 * strand),
                            0.5 + 1.15 * (0.85 * c.r + 0.15 * c.g - 0.5), 0.5 + 1.4 * (0.45 * d.r + 0.55 * d.g - 0.5));
            // The finer ones fray the edges of the coarser.
            net.xyz += 0.16 * (net.yzw - 0.5) + vec3(0.10 * (net.zw - 0.5), 0.0);

            // Each leaves its own share, and the shares multiply up to `left`. What takes the white
            // away moves from the small holes to the large with age.
            float old = 1.0 - smoothstep(0.20, 0.92, left);
            vec4 keep = pow(vec4(max(left, 1e-3)), mix(vec4(0.10, 0.32, 0.36, 0.22), vec4(0.64, 0.22, 0.09, 0.05), old));

            // The mipmaps take each layer to its average as the pixel outgrows it; the cut has to
            // soften in step, or the whole surface would flip from white to clear at once.
            float px = max(length(f.across), length(f.along) / 2.2);
            vec4 soft = 0.05 + 0.45 * smoothstep(vec4(0.36, 0.115, 0.036, 0.011), vec4(1.6, 0.50, 0.16, 0.05), vec4(px));
            vec4 above = net - (1.0 - keep);
            vec4 cut = smoothstep(-soft, soft, above);
            cut.zw = mix(vec2(0.35, 0.60), vec2(1.0), cut.zw);     // bubbles, not holes: they show the water dimly
            float thick = min(min(above.x, above.y), min(above.z, above.w) + 0.1);
            r.cover = cut.x * cut.y * cut.z * cut.w * smoothstep(0.0, 0.10, cover)
                    * mix(0.72, 1.0, smoothstep(-0.05, 0.25, thick));
            r.tone = clamp(0.93 + 0.55 * (b.b - b2) + 0.45 * (c.b - c2) + 0.08 * (b.b - 0.5) + 0.06 * (d.g - 0.5), 0.68, 1.06);
            return r;
        }

        // ---- the waves ----

        /// Phase of the surf in wave periods: the integer names a wave, the fraction runs from its
        /// arrival at the waterline to the next one's. Staggered along the coast, so a beach is
        /// never all at the same moment.
        float surfPhase(vec2 xM) {
            return uSurfBeat + 0.9 * surfNoiseAt(SURF_SET, xM, 0.0);
        }

        /// How big wave `k` is here. The same number sizes it at sea and sets how far it climbs the
        /// sand, so it is the big one you saw coming that wets your feet.
        float surfSize(vec2 xM, float k) {
            return clamp(0.88 + 1.15 * surfNoiseAt(SURF_SET, xM, mod(k, 512.0) + 1.0), 0.35, 1.7);
        }

        // Shallow water runs at sqrt(g * depth), so on an even slope the time to the sand goes with
        // the root of the distance and the crests close up as they come in. uSurfLead stands for the
        // bore's own depth, which keeps it moving when the still water under it has run out.

        /// Wave periods a crest `off` metres out still needs to reach the sand, and its inverse. A
        /// negative answer is a wave that has landed.
        float surfTravel(float off) { return (sqrt(off + uSurfLead) - sqrt(uSurfLead)) * uSurfPace; }
        float surfPlace(float waves) {
            float s = waves / uSurfPace;
            return s > 0.0 ? s * (s + 2.0 * sqrt(uSurfLead)) : 2.0 * sqrt(uSurfLead) * s;
        }

        /// Still-water depth `off` metres out, from the profile elevAt grades the coast to. The waves
        /// read it from their distance, not from the seabed under each pixel, which has bumps.
        float surfDepth(float off, float rocky) {
            float bar = (off - 58.0) / 15.0;
            float beach = BEACH_SLOPE * min(off, 22.0) + 0.026 * max(off - 22.0, 0.0) - 0.45 * exp(-bar * bar);
            return mix(beach, 0.8 * min(off, 7.0) + 0.09 * max(off - 7.0, 0.0), rocky);
        }

        struct Breaker {
            float phase;    // of the surf here
            float n;        // the wave that passed last
            float age;      // 0..1, periods since it did
            float line;     // m off the sand its foot is; negative once landed
            float back;     // m behind its foot
            float tall;     // m, foot to crest, here
            float rise;     // 0..1 of that at this point
            float slope;    // of the surface, rise over run towards the shore
            float front;    // m from foot to crest
            float strain;   // height against what the depth can carry; breaks around 1
            float ragged;   // how much bigger or smaller the crest is just here
        };

        Breaker breakerNear(vec2 xM, float dist, float rocky, float here) {
            Breaker w;
            float off = max(-dist, 0.0);
            w.phase = surfPhase(xM);
            // Crests are not ruled lines. The wander dies out at the sand, where each has to arrive
            // exactly when its swash sets off.
            float at = off + 3.2 * surfNoiseAt(SURF_LOBE, xM, 0.0) * smoothstep(0.0, 18.0, off);
            float q = w.phase + surfTravel(max(at, 0.0));
            w.n = floor(q);
            w.age = q - w.n;
            w.line = surfPlace(w.n - w.phase);
            w.back = at - w.line;

            // No crest is one height from end to end. The tall parts break first, and that is what
            // leaves a wave part white and part still green.
            w.ragged = surfNoiseAt(SURF_CREST, xM, mod(w.n, 512.0));
            float full = uSurfHeight * surfSize(xM, w.n) * (1.0 + 0.7 * w.ragged);
            float room = 0.72 * surfDepth(off, rocky) + 0.01;
            w.strain = full / room;
            w.tall = here * full / sqrt(1.0 + w.strain * w.strain);
            // Offshore a long low swell; as the bottom comes up it stands, pitches forward, and once
            // broken is a step with a slope behind it. Off a cliff it never feels the bottom, and
            // stays the long back of a wave right up to the rock.
            float pitched = smoothstep(0.30, 1.0, w.strain);
            w.front = mix(2.5 + 3.2 * w.tall + rocky * (3.0 + 3.0 * w.tall), 0.8 + 1.7 * w.tall, pitched);
            float tail = mix(3.5 + 4.0 * w.tall + 5.0 * rocky, 2.0 + 3.0 * w.tall, pitched);
            float x = clamp(w.back / w.front, 0.0, 1.0);
            float y = max(w.back - w.front, 0.0) / tail;
            float fall = 1.0 / (1.0 + y * y);
            float level = 1.0 - smoothstep(0.65, 1.0, w.age);
            w.rise = x * x * (3.0 - 2.0 * x) * fall * level;
            w.slope = w.tall * level * (2.0 * y * fall * fall / tail - 6.0 * x * (1.0 - x) / w.front);
            return w;
        }

        // ---- the sheet on the sand ----

        /// How far up the sheet is through a wave's life, 0..1. Fast up, slow back: the rush spends
        /// the wave's momentum, the drain has only gravity. The climb is the gentlest curve that slows
        /// all the way, so the front leaves the waterline as little faster than the bore came in as the
        /// reach allows (see uRunup). A bigger step there looks as if the water were fired up the beach.
        const float SWASH_TOP = 0.40;    // the moment it is highest
        float swashRise(float p) {
            float up = clamp(p / SWASH_TOP, 0.0, 1.0);
            float back = clamp((p - SWASH_TOP) / (1.0 - SWASH_TOP), 0.0, 1.0);
            return p < SWASH_TOP ? up * (1.5 - 0.5 * up * up) : cos(1.57079633 * back);
        }

        /// The moment, 0..1, at which the draining sheet uncovers ground at fraction `f` of the reach.
        float swashUncovers(float f) {
            return SWASH_TOP + (1.0 - SWASH_TOP) * acos(clamp(f, 0.0, 1.0)) / 1.57079633;
        }

        /// The point of the waterline that ground at xM belongs to. Whatever differs from wave to wave
        /// is asked for there and not at the ground itself: a front may then vary along the beach, but
        /// no patch of it can run ahead of the water it came from.
        vec2 shoreFoot(vec2 xM, Shore sh) { return xM - sh.toShore * (max(sh.dist, 0.0) * sh.sure); }

        /// Metres of beach wave `k` climbs from a point on the waterline. Its front is scalloped:
        /// |noise| makes rounded lobes meeting in points that face the sea, which is the shape
        /// overlapping tongues of water leave. A long run-up gets wider lobes, not taller ones, or they
        /// would be fingers.
        float swashReach(vec2 foot, float k) {
            float copy = mod(k, 512.0) + 1.0;
            float lobes = min(0.9 * uRunup, 5.0) * (abs(surfNoiseAt(SURF_LOBE, foot, copy)) - 0.2)
                        + clamp(0.9 * uRunup - 5.0, 0.0, 8.0) * (abs(surfNoiseAt(SURF_CREST, foot, copy)) - 0.2);
            return max(uRunup * (0.5 + 0.5 * surfSize(foot, k)) + lobes, 0.4);
        }

        struct Swash {
            float film;    // 0..1, water standing over this point
            float depth;   // metres of it
            float foam;    // 0..1, already laced
            float tone;    // how brightly that foam is lit
            float wet;     // 0..1, how dark the sand still is with water
            float sheen;   // 0..1, water still lying on the grains
            float litter;  // 0..1, weed and shell at the top of the beach
            float spray;   // 0..1, water in the air against a cliff
        };

        const Swash NO_SWASH = Swash(0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0);

        /// `z` is the height in metres of the ground, or of the sea's surface. `w` is the breaker at
        /// this point's place on the waterline (shoreFoot), or on the sea at the point itself. Without
        /// `laced` no foam is drawn: it is the dearest part, and wasted on a bottom under water.
        Swash swashAt(vec2 xM, Shore sh, float z, Foot f, Breaker w, bool laced) {
            Swash o = NO_SWASH;
            float k = floor(w.phase), p = w.phase - k;
            float off = max(-sh.dist, 0.0);
            vec2 foot = shoreFoot(xM, sh);
            float beach = 1.0 - smoothstep(0.25, 0.65, sh.rocky);
            float cover = 0.0, strand = 0.0;
            vec2 carried = xM;
            // Each wave brings its own foam.
            float mark = mod(k, 64.0);
            // Foam no longer afloat: how much of it, how far it is what shows here, and where it lies.
            float left = 0.0, settled = 0.0;
            vec2 lain = xM;

            float rise = swashRise(p);
            float rush = 1.0 - smoothstep(0.75 * SWASH_TOP, 1.5 * SWASH_TOP, p);   // 1 while the front is still climbing
            // Foam rides the water, up and then back down again, lagging the edge. Seaward the slosh
            // dies away, over several times its own length: faster, and it stretches the foam it
            // moves into drips. It leaves out the scallops and starts gently: neighbouring stretches of
            // beach are a moment apart, and whatever moves faster than that moment combs the foam into
            // streaks.
            float surge = sin(3.14159265 * pow(p, 0.8));
            float ride = min(0.40 * uRunup * surfSize(foot, k), 6.0);
            float gone = off / (4.0 * ride + 4.0);
            float slosh = ride * surge * surge / (1.0 + gone * gone) * beach;

            if (beach > 0.0) {
                // A wave spends its speed on height as well as on distance. Where the country behind
                // the beach rears up, the sheet stops at about the level it would have reached on sand.
                float steepest = 1.6 * BEACH_SLOPE;
                float inland = sh.dist > 0.0 ? max(sh.dist, (z - 0.25) / steepest) : sh.dist;
                float wall = (inland - sh.dist) * steepest;      // m of climb the beach does not account for
                float steep = smoothstep(0.0, 0.2, wall);
                float across = footOn(f, sh.toShore) * mix(1.0, 0.8 / steepest, steep);
                xM += sh.toShore * wall;                         // on a wall, patterns go by height
                carried = xM;

                // The water's edge is uneven at every scale it can be seen at.
                float close = 1.0 - smoothstep(0.3, 1.5, across);
                float nibble = close > 0.0 ? close * (0.42 * gnoiseV(vec3(0.0), nCoord(1, NS_RIPPLE, xM, 3.1))
                                                    + 0.20 * gnoiseV(vec3(0.0), nCoord(2, NS_FINE, xM, 5.7))) : 0.0;
                float d = inland + nibble * smoothstep(-0.6, 0.8, sh.dist);

                float reach = swashReach(foot, k);
                float front = 0.25 + reach * rise;
                float behind = front - d;                 // metres of sheet between here and its edge
                float aa = 0.08 + across;
                float under = smoothstep(-0.5 * aa, 0.5 * aa, behind);
                o.film = under * beach;
                o.depth = clamp(behind * 0.022, 0.0, 0.30);

                // A lip of bubbles at the edge, narrower than a distant pixel, so it has to share
                // its white with the sand around it.
                float wide = mix(0.13, 0.36, rush) * (0.6 + 0.5 * uSurfFoam);
                float blurred = wide + 0.35 * across;
                float lip = exp(-max(behind, 0.0) / blurred) * (wide / blurred) * mix(0.62, 1.2, rush);
                float sheet = exp(-max(behind, 0.0) / mix(5.0, 10.0, rush)) * uSurfFoam
                            * mix(mix(0.56, 0.24, smoothstep(0.45, 1.0, p)), 0.85, rush);
                cover = max(lip, sheet) * beach;
                carried -= sh.toShore * slosh;

                // ---- what the last waves left ----
                // Foam that has settled is not carried any more. It lies in lines along the beach,
                // one for each place the edge paused, so its pattern is fixed to the sand and
                // flattened towards the waterline.
                // Under the sheet none of it shows.
                float touching = (1.0 - rush) * (1.0 - smoothstep(0.0, 1.4, behind)) * smoothstep(0.0, 0.6, sh.dist);
                settled = max(1.0 - under, touching);         // which is also what keeps the sheet's own foam on it
                float swept = p > SWASH_TOP ? 0.25 + reach : front;   // the furthest any later wave got
                for (int j = 0; j < 4 && settled > 0.0; j++) {
                    float r = j == 0 ? reach : swashReach(foot, k - float(j));
                    float edge = 0.25 + r;

                    // The line at the top of a run, until a later wave takes it away.
                    float since = (float(j) + p - SWASH_TOP) * uSwashPeriod;
                    float scumWide = 0.10 + 0.5 * across;
                    float at = (d - edge + 0.10) / scumWide;
                    if (since > 0.0 && abs(at) < 4.0) {
                        float kept = j == 0 ? 1.0 : smoothstep(-0.1, 0.3, edge - swept);
                        left = max(left, kept * exp(-at * at) * (0.10 / scumWide)
                                         * 0.78 * exp(-since / (0.9 * uWetDry)) * (1.0 - smoothstep(2.6, 3.7, float(j) + p)));
                    }
                    if (j > 0) swept = max(swept, edge);
                    if (d > edge) continue;

                    // The top of the run is a film a few grains deep: it soaks least and dries first.
                    float soak = smoothstep(0.0, 0.22 * r + 0.25, edge - d);
                    float laid = min(0.50 * uSurfFoam, 0.52) * mix(1.0, 0.65, soak);
                    float dry = (float(j) + p - swashUncovers((d - 0.25) / r)) * uSwashPeriod;
                    if (dry < 0.0) {                            // that wave has not left yet
                        // Just inside the draining edge the foam is already touching down, so that
                        // the strands are set on the sand and not cut off at the water.
                        if (j == 0 && p > SWASH_TOP) {
                            left = max(left, laid);
                            o.wet = o.sheen = beach;
                        }
                        continue;
                    }
                    float life = max(uWetDry, 0.5) * mix(0.55, 1.0, soak);
                    float dark = 0.35 * exp(-dry / (0.22 * life)) + 0.65 * exp(-dry / life);
                    // Only so many waves are remembered; none may still matter when it is forgotten.
                    dark *= 1.0 - smoothstep(2.4, 3.0, dry / uSwashPeriod);
                    // Everywhere starts as dark and as shiny as it was under water: the edge of the
                    // sheet is where the water runs out, not where the sand changes.
                    o.wet = max(o.wet, dark * mix(mix(0.35, 1.0, soak), 1.0, exp(-dry / 0.8)));
                    o.sheen = max(o.sheen, exp(-dry / mix(0.8, 3.0, soak)));
                    // The strands lie there until the next wave gets to them, not just until it lands.
                    if (j < 2) left = max(left, laid * exp(-dry / 2.8));
                }
                left *= beach;
                lain = xM + sh.toShore * (d * FOAM_FLAT);
                o.wet = max(o.wet, o.film);

                // Weed and broken shell lie where no ordinary wave reaches.
                float tide = 1.0 + uRunup * (1.65 + 0.7 * surfNoiseAt(SURF_SET, foot, 0.5));
                float far = (d - tide) / (0.25 + 0.05 * uRunup);
                if (abs(far) < 2.5 && across < 1.5) {
                    vec2 lay = xM + sh.toShore * (d * 1.5);
                    float bits = textureGrad(foamPattern, FOAM_FINER * (lay / FOAM_TILE + uFoamPatOff),
                                             FOAM_FINER * f.across / 6.0, FOAM_FINER * f.along / 6.0).a;
                    o.litter = beach * (1.0 - steep) * exp(-far * far) * smoothstep(0.78, 0.96, bits) * (1.0 - smoothstep(0.3, 1.5, across));
                }
            }

            // ---- white water on its way in, and just landed ----
            float pixel = footOn(f, sh.toShore);
            if (off > 0.0 || o.film > 0.0) {
                // It breaks where it has grown taller than the depth can carry.
                float broken = smoothstep(0.62, 1.10, w.strain * (1.0 + 0.5 * w.ragged)) * surfLines(sh)
                             * (1.0 - 0.85 * sh.rocky);
                float crest = w.front + 0.8 + 2.2 * w.tall;
                float blurred = crest + 0.35 * pixel;
                float roll = broken * 1.12 * (crest / blurred)
                           * (1.0 - smoothstep(0.55 * blurred, 1.25 * blurred, w.back))
                           * smoothstep(0.0, 0.04 + 0.6 * pixel, w.back);
                // What it leaves behind thins until the next one comes.
                float life = uFoamLife * 0.62 * (1.0 + 1.4 * uStorm);
                float trail = broken * 0.80 * min(uSurfFoam, 1.15) * exp(-w.age * uSwashPeriod / life)
                            * smoothstep(0.0, 0.3 + 0.5 * pixel, w.back);
                float white = max(roll * min(0.55 + 0.6 * uSurfFoam, 1.0), trail);
                // The sheet starts out as the same water, so its foam goes on across the waterline.
                if (off <= 0.0) white *= exp(-sh.dist * sh.dist / 45.0);
                if (white > cover) {
                    cover = white;
                    // The water a wave has broken over is dragged some way after it, all of it
                    // together, and joins the slosh of the swash once the wave has landed. Never far:
                    // the way to the shore turns around a point, and a long drag folds the foam there.
                    carried = w.n > k + 0.5 ? xM + sh.toShore * (0.35 * w.line / (1.0 + max(w.line, 0.0) / 12.0))
                                            : xM - sh.toShore * slosh;
                    // Measured over the wave rather than under it, or its front would smear.
                    carried -= sh.toShore * (w.tall * w.rise);
                    mark = mod(w.n, 64.0);
                }
            }

            // ---- a cliff ----
            // Deep water to the foot: the wave arrives whole, stops dead, and goes up instead. The last
            // wave is asked about as well as this one, by the same rules, so that nothing it left on the
            // rock or the water changes at the moment the next arrives.
            if (sh.rocky > 0.05) {
                float slap = sin(3.14159265 * pow(p, 0.36));
                float burst = smoothstep(0.0, 0.04, p) * (1.0 - smoothstep(0.10, 0.42, p));
                for (int j = 0; j < 2; j++) {
                    float age = p + float(j);
                    float whose = mod(k - float(j), 64.0);
                    float size = surfSize(foot, k - float(j));
                    float tall = 0.5 + 1.5 * uSurfHeight * size;     // m up the rock
                    float climbed = j == 0 ? tall * slap : 0.0;
                    float lumps = 0.6 * gnoiseV(vec3(0.0), nCoord(1, NS_RIPPLE, xM, 1.3 + 0.21 * whose))
                                + 1.2 * surfNoiseAt(SURF_LOBE, foot, whose + 1.5);

                    // Thrown back, it spreads out over the water and thins, and is still there, on its
                    // way out, when the next one arrives.
                    float spread = 2.0 + 1.5 * uSurfHeight + (2.5 + 4.0 * uSurfHeight) * smoothstep(0.0, 0.6, age) * (0.6 + 0.5 * size);
                    float afloat = smoothstep(0.0, 0.04, age) * mix(1.08, 0.42, smoothstep(0.05, 0.75, age))
                                 * exp(-max(age - 0.75, 0.0) * uSwashPeriod / 11.0)
                                 * (1.0 - smoothstep(0.35 * spread, spread, off + 3.0 * lumps * smoothstep(0.0, 3.0, off)));
                    float white = afloat;
                    // On a wall the pattern has to be laid out by height, and it moves with the water,
                    // on the rock and off it alike.
                    float drift = 0.9 * age - 0.6 * climbed / (1.0 + off * off / 36.0);
                    if (sh.dist > 0.0) {
                        drift += 0.6 * z;
                        float rim = 0.55 * tall * lumps;
                        float over = climbed + rim * smoothstep(0.0, 0.35, climbed / tall) - z;
                        float skin = j == 0 ? smoothstep(-0.15, 0.15 + 0.3 * pixel, over) : 0.0;
                        o.film = max(o.film, skin * 0.8 * sh.rocky);
                        o.depth = max(o.depth, 0.10 * skin * sh.rocky);
                        // Torn at the top, where there is least of it.
                        float sheet = skin * mix(0.42, 1.02, burst) * smoothstep(-0.25, 0.55, over / tall);
                        // Running off, it hangs in the clefts a while.
                        float hung = smoothstep(tall * 1.15, 0.2, z - rim) * 0.62 * exp(-age * uSwashPeriod / 3.5)
                                   * smoothstep(0.08, 0.16, age);
                        // At the foot it is the same water that floats there.
                        white = mix(afloat, max(sheet, hung), smoothstep(0.0, 1.0, z));

                        float soaked = smoothstep(tall * 1.5 + 0.6, tall * 0.6, z - rim)
                                     * smoothstep(0.0, 0.20, age) * (1.0 - smoothstep(1.2, 1.9, age));
                        o.wet = max(o.wet, sh.rocky * soaked);
                        o.sheen = max(o.sheen, o.wet * 0.5);
                        // Some is blown clear of the rock, higher than the water itself goes, in plumes
                        // that rise, slow and fall apart.
                        if (j == 0 && burst > 0.0) {
                            float t = p * uSwashPeriod;
                            float pix = length(f.across) / FOAM_TILE;
                            vec2 at = (xM + sh.toShore * (0.45 * z - 5.0 * t / (1.0 + 0.8 * t))) / FOAM_TILE + uFoamPatOff;
                            float puff = 0.45 * textureGrad(foamPattern, at, vec2(pix, 0.0), vec2(0.0, pix)).b
                                       + 0.33 * textureGrad(foamPattern, FOAM_FINER * at, vec2(3.2 * pix, 0.0), vec2(0.0, 3.2 * pix)).b
                                       + 0.22 * textureGrad(foamPattern, FOAM_FINER * (FOAM_FINER * at), vec2(10.0 * pix, 0.0), vec2(0.0, 10.0 * pix)).g;
                            float crown = tall * (0.5 + 2.6 * smoothstep(0.0, 0.16, p)) * (1.0 + 0.9 * lumps);
                            // It thins by coming apart, not by turning to glass.
                            o.spray = sh.rocky * smoothstep(0.0, 0.40, puff * 1.2 - z / max(crown, 0.3) - 0.95 * (1.0 - burst));
                        }
                    } else {
                        // Measured up the swell as well as in, or it would smear down the faces seen from sea.
                        drift += 0.7 * z;
                    }
                    white *= sh.rocky * (0.5 + 0.5 * min(uSurfFoam, 1.2));
                    if (white > max(cover, left * settled)) {
                        cover = white;
                        settled = 0.0;
                        strand = 0.35;
                        carried = xM + sh.toShore * drift;
                        mark = whose;
                    }
                }
            }

            if (!laced) return o;
            Foam lace = Foam(0.0, 1.0), strands = lace;
            if (settled < 0.99)
                lace = foamLace(carried + fract(mark * vec2(0.618, 0.382)) * FOAM_TILE, min(cover, 1.15), strand, sh.toShore, 0.0, f);
            // What has settled outlasts the wave that brought it, so it has no mark.
            if (settled > 0.01) strands = foamLace(lain, left, 0.85, sh.toShore, FOAM_FLAT, f);
            // Side by side and not half of each, which would be a blur.
            o.foam = max(lace.cover * smoothstep(1.0, 0.5, settled), strands.cover * smoothstep(0.0, 0.5, settled));
            o.tone = mix(lace.tone, strands.tone, settled);
            return o;
        }
        """;

    /// <summary>
    /// Reading the persistent foam field. Tiny on purpose: everything that *writes* it
    /// lives in the update pass, and everything else only ever asks "how much foam is here".
    /// </summary>
    private const string FoamGlsl = """
        uniform sampler2D foamTex;
        uniform vec2  uFoamCentre;   // anchor-frame radians
        uniform float uFoamExtent;   // half-extent, radians
        uniform float uFoamOn;

        /// Foam coverage. Zero outside the field's square, where the water falls back to procedural
        /// whitecaps only -- persistence is not readable at that range.
        float foamAt(vec2 en) {
            if (uFoamOn < 0.5) return 0.0;
            vec2 uv = (en - uFoamCentre) / (2.0 * uFoamExtent) + 0.5;
            vec2 edge = min(uv, 1.0 - uv);
            if (min(edge.x, edge.y) <= 0.0) return 0.0;
            // Fade at the border so the field's square never prints an edge on the water.
            float k = smoothstep(0.0, 0.04, min(edge.x, edge.y));
            // Explicit level: the two early returns above make this divergent flow, where an
            // implicit-LOD fetch has undefined derivatives. Same trap that blacked out the moon.
            return textureLod(foamTex, uv, 0.0).r * k;
        }
        """;

    /// <summary>
    /// OceanFoamSystem: the one pass that gives the sea a memory. Advect the field along the
    /// surface velocity, decay it, and add whatever the wave system is generating this instant.
    /// Runs once a frame at the field's own resolution, independent of the display.
    /// </summary>
    private const string FoamUpdateMain = """
        out vec4 fragColor;

        uniform vec2  uFoamPrevCentre;
        uniform float uFoamRes;
        uniform float uDt;
        uniform float uFoamCarry;     // 0 on the first frame after a reset

        void main() {
            vec2 uv = gl_FragCoord.xy / uFoamRes;
            vec2 en = uFoamCentre + (uv * 2.0 - 1.0) * uFoamExtent;
            vec2 xM = (en - pyrAnchorOff) * R_METERS;   // camera-relative metres

            float want = 2.0 * uFoamExtent / uFoamRes;
            float depthM = waterDepthAt(en, want);
            Shore sh = shoreAt(en);
            Ocean o = oceanAt(xM, depthM, sh, want * R_METERS * 0.5);

            // --- advection: where was this water a moment ago? -------------------------------
            vec2 backEn = en - o.velocity * uDt / R_METERS;
            vec2 prevUv = (backEn - uFoamPrevCentre) / (2.0 * uFoamExtent) + 0.5;
            float prev = 0.0;
            if (all(greaterThan(prevUv, vec2(0.0))) && all(lessThan(prevUv, vec2(1.0))))
                prev = textureLod(foamTex, prevUv, 0.0).r * uFoamCarry;   // guarded read: explicit level

            // --- decay ------------------------------------------------------------------------
            float life = max(uFoamLife * mix(1.0, 2.2, uStorm), 0.25);
            float keep = exp(-uDt / life);
            float foam = prev * keep;

            // --- generation -------------------------------------------------------------------
            // Whitecaps in open water and breakers in the shallows. Both are conditions of the wave
            // field, never free-running randomness. The beach is not here: the swash knows its own
            // history in closed form, at a resolution this field does not have.
            float gen = whitecapAt(o) * 0.9 + breakerAt(o, depthM, sh) * 1.6;

            // Break the generation up so foam arrives as patches, never as a clean band.
            float grain = 0.55 + 0.45 * (0.5 + 0.5 * gnoiseV(vec3(0.0),
                          nCoord(0, NS_GRAIN, xM, uSeaTime * 0.05)));
            // A leaky integrator, so `gen` IS the equilibrium coverage. Adding a rate on top of an
            // exponential decay instead made the steady state gen*3*lifetime -- about sixteen times
            // over -- so any generation at all saturated to solid white within a few seconds and
            // every shallow bay turned into a blanket of foam.
            foam += (gen * grain - foam) * (1.0 - keep);

            fragColor = vec4(clamp(foam, 0.0, 1.6), 0.0, 0.0, 1.0);
        }
        """;

    private const string FullscreenVertexSource = """
        #version 330 core
        // Attributeless fullscreen triangle.
        void main() {
            vec2 corners[3] = vec2[3](vec2(-1.0, -1.0), vec2(3.0, -1.0), vec2(-1.0, 3.0));
            gl_Position = vec4(corners[gl_VertexID], 0.0, 1.0);
        }
        """;

    private const string SkyMain = """
        out vec4 fragColor;

        uniform vec2  screen;
        uniform vec3  camFwd;
        uniform vec3  camRight;
        uniform vec3  camUp;
        uniform float tanHalfFov;

        /// Stars, and the band of the ones too faint to tell apart. They turn with the sun.
        vec3 starsAt(vec3 dir) {
            float space = 1.0 - sqrt(clamp(airDensity(eyeAlt), 0.0, 1.0));
            float seen = max(1.0 - smoothstep(0.02, 0.30, daylightAt(camPos)), smoothstep(0.80, 0.99, space));
            seen *= mix(smoothstep(-0.01, 0.22, dot(dir, camPos)), 1.0, space);
            if (seen < 0.01) return vec3(0.0);
            vec2 turn = normalize(sunWorld.xy + 1e-6);
            vec3 d = vec3(dir.x * turn.x + dir.y * turn.y, dir.y * turn.x - dir.x * turn.y, dir.z);
            float pixel = tanHalfFov * 2.0 / screen.y;
            vec3 sum = vec3(0.0);
            for (int k = 0; k < 2; k++) {
                float cells = k == 0 ? 34.0 : 95.0;
                vec3 i = floor(d * cells);
                uvec3 q = uvec3(ivec3(i) + 512) * uvec3(1597334673u, 3812015801u, 2798796415u) + uint(k) * 747796405u;
                uint n = (q.x ^ q.y ^ q.z) * 1597334673u;
                n ^= n >> 15u; n *= 2246822519u; n ^= n >> 13u;
                vec3 h = vec3(uvec3(n, n * 16807u, n * 48271u) >> 12u) / 1048575.0;
                vec3 at = normalize(i + 0.25 + 0.5 * h);
                float bright = pow(fract(h.x * 17.0 + h.y * 31.0), k == 0 ? 5.0 : 3.0) * (k == 0 ? 1.0 : 0.38);
                float off = length(d - at) / (pixel * (0.8 + 0.6 * bright));
                sum += mix(vec3(0.70, 0.80, 1.0), vec3(1.0, 0.86, 0.68), fract(h.z * 23.0)) * (bright * exp(-off * off));
            }
            float band = dot(d, normalize(vec3(0.42, 0.55, 0.72)));
            float veil = exp(-band * band * 18.0) * (0.55 + 0.45 * sin(d.x * 9.0 + 2.0 * sin(d.y * 7.0 + d.z * 5.0))) * (1.0 - 0.6 * exp(-band * band * 260.0));
            return (sum + vec3(0.030, 0.033, 0.045) * veil) * seen * (1.0 - 0.65 * moonSkyGlow());
        }

        void main() {
            vec2 ndc = (gl_FragCoord.xy - screen * 0.5) / (screen.y * 0.5);
            // gl_FragCoord has y up; camUp is screen-up, so no flip here.
            vec3 dir = normalize(camFwd + camRight * (ndc.x * tanHalfFov) + camUp * (ndc.y * tanHalfFov));

            if (pyrDebug == 1) { fragColor = vec4(0.05, 0.05, 0.06, 1.0); return; }

            float alt0 = cameraAltitude();
            float b = (1.0 + alt0) * dot(dir, camPos);

            // The limb glow hands over from the flat near-ground sky as that sky fades with
            // altitude: on the ground it contributes nothing (the flat sky already IS the air),
            // from orbit it is the only air left to see. Cubed so the handover starts in earnest
            // above ~10 km -- the linear weight leaked a visible brightening into ground-level
            // skies that the flat model had already accounted for.
            float space = 1.0 - sqrt(clamp(airDensity(eyeAlt), 0.0, 1.0));
            space = space * space * space;
            // The clouds are laid over it when everything else is drawn.
            vec3 discs = skyDiscs(dir);
            vec3 sky = clearGlow(dir) + discs + atmosphereLimb(alt0, b, dir) * space;
            sky += starsAt(dir) * (1.0 - clamp(dot(discs, vec3(12.0)), 0.0, 1.0));
            fragColor = vec4(mix(hazeColor(dir), sky, exp(-bankToSky(dir, alt0))), 1.0);
        }
        """;

    private const string WaterMain = """
        out vec4 fragColor;

        uniform vec2  screen;
        uniform vec3  camFwd;
        uniform vec3  camRight;
        uniform vec3  camUp;
        uniform float tanHalfFov;
        uniform sampler2D depthTex;   // the scene's depth after the terrain pass

        // Fish: sparse dark spindles cruising the sunlit shallows. Purely procedural -- the sea is
        // divided into 4 m cells, a third of which hold one fish swimming a slow circle; the body
        // is an ellipse with a tail-beat wiggle. Returns coverage 0..1.
        float fishAt(vec2 enM, float t) {
            // Cells wrap every 4096, and the CPU offset is reduced modulo 4096 cells, so the
            // pattern is world-fixed AND stays in coordinates float32 can resolve.
            vec2 cell = floor(enM * 0.25);
            vec3 h = hash3(vec3(mod(cell, 4096.0) * 0.1731, 7.31));
            if (h.x > -0.35) return 0.0;                    // this cell has no fish
            float ang = h.y * 3.14159 + t * (0.12 + 0.08 * h.z);
            vec2 centre = (cell + 0.5) * 4.0 + vec2(cos(ang), sin(ang)) * 1.1;
            vec2 head = vec2(-sin(ang), cos(ang));          // tangent of the circle = heading
            vec2 rel = enM - centre;
            float along = dot(rel, head);
            float across = dot(rel, vec2(-head.y, head.x))
                         + 0.05 * sin(t * 5.0 + h.z * 9.0 + along * 5.0);   // tail beat
            float body = 1.0 - (along * along) / 0.20 - (across * across) / 0.008;
            return clamp(body * 3.0, 0.0, 1.0);
        }

        void main() {
            if (pyrDebug == 1) discard;   // the debug view wants the seabed mesh, not the water

            vec2 ndc = (gl_FragCoord.xy - screen * 0.5) / (screen.y * 0.5);
            vec3 dir = normalize(camFwd + camRight * (ndc.x * tanHalfFov) + camUp * (ndc.y * tanHalfFov));

            float alt0 = cameraAltitude();
            float b = (1.0 + alt0) * dot(dir, camPos);
            float tSea = sphereEntry(alt0, b, 0.0);
            if (tSea <= 0.0) discard;                       // ray never meets the sea

            float pixAngW = 2.0 * tanHalfFov / screen.y;

            // ---- find where the ray meets the DISPLACED surface ----------------------------
            // Still water is the unit sphere, but the waves stand above and below it, so a crest
            // between here and the still-water hit is what the ray actually strikes. That is what
            // makes crests occlude the troughs behind them instead of the sea looking like a flat
            // sheet with a normal map on it.
            vec3 hitDir = normalize(camPos * (1.0 + alt0) + dir * tSea);
            // Tangential position straight from the ray. `hitDir - camPos` is the difference of two
            // unit vectors, which float32 rounds to 0.4 m on the ground: fine for a 2 m foam texel,
            // but it cut the foam's cells into staircases. camPos is perpendicular to both axes, so
            // the ray's own components are the whole answer.
            vec2 rayEn = vec2(dot(dir, east), dot(dir, north));
            vec2 enM = rayEn * tSea * R_METERS;             // camera-relative metres
            vec2 enRad = rayEn * tSea + pyrAnchorOff;
            float grazing = max(dot(-dir, hitDir), 0.02);
            float footprint = tSea * pixAngW * R_METERS / grazing;

            float depthM = waterDepthAt(enRad, tSea * pixAngW / grazing);
            Shore sh0 = shoreAt(enRad);
            vec4 fSample = sampleCube(fields, hitDir);
            float baseElev = fSample.r * 2.0 - 1.0;
            float temp = clamp(fSample.b, 0.0, 1.0);
            float pack = smoothstep(iceTemp, iceTemp - 0.018, temp);

            // Walked, not guessed. Moving the still-water hit once by the height found there only works
            // while the waves are flatter than the line of sight. Past that it lands anywhere, and a
            // storm seen from a boat came out as marbling. Far away the walk would be too long to
            // take in steps, and there the height is let go: it is under a pixel or two by then.
            // Close in, the bottom is read again at every step: under a cliff the still-water point is
            // up on the rock, where there is no wave at all.
            bool inshore = sh0.dist > -surfFrom(sh0.rocky) - 60.0;
            float swell = swellScale(depthM, sh0);
            if (inshore) {
                // The tallest swell the ray can meet on its way down: here, or as far back as it could
                // first touch one. The tighter this is, the finer the steps.
                float back = min(uSwellTop * uShoalAmp / grazing, 0.95 * tSea * R_METERS);
                vec2 en = rayEn * (tSea - back / R_METERS) + pyrAnchorOff;
                Shore far = shoreAt(en);
                swell = 1.1 * max(swellScale(1000.0, sh0), swellScale(1000.0, far));
            }
            float top = uSwellTop * swell;
            float span = top / grazing;                     // m along the ray, still water to the highest crest
            // Pack ice lies on the swell like a lid. And from inside a cave the eye is so low that a
            // far crest would pass for a near one.
            float stands = uCaveOver > 0.0 ? 0.0 : (1.0 - smoothstep(60.0 + 160.0 * uStorm, 160.0 + 340.0 * uStorm, span)) * (1.0 - pack);
            float waveDepth = depthM;                       // under the wave, where depthM is under the ray
            float metAt = 0.0;                            // m above still water at which the ray met it
            if (top > 0.05 && stands > 0.0) {
                float env[MAX_GROUPS];
                float setLevel;
                groupEnvelopes(enM, env, setLevel);
                float tM = tSea * R_METERS;
                float ahead = min(span, 0.95 * tM);
                // Looking down on it the walk is short, and a step of a metre and a half is fine enough.
                int steps = inshore ? int(clamp((ahead + span) / 1.5, 6.0, 16.0)) : 12 + int(14.0 * uStorm);
                float pace = (ahead + span) / float(steps);
                // A wave shorter than two steps would be hit or missed by luck.
                float fade = max(footprint, 0.5 * pace);
                float along = dot(sh0.toShore, rayEn);
                int lvl = pyrLevelAt(enRad, SHORE_SPACING);
                int broad = pyrLevelAt(enRad, SHORE_BROAD);
                Shore under = sh0;
                float bottom = depthM;
                float b0 = ahead, gap0 = top, b1 = -span, gap1 = -1.0;
                // Down through the layer until the ray is under water, then a few more looks to close in.
                // Under a cliff the swell ends within a step or two, and a loose hit there smears the
                // foam up its face in bars.
                int looks = inshore ? 5 : 2;
                bool wasOver = true;
                for (int i = 1; i <= steps + looks; i++) {
                    bool closing = gap1 >= 0.0;
                    float at = closing ? mix(b0, b1, gap0 / (gap0 + gap1)) : ahead - pace * float(i);
                    if (!closing && i > steps) break;
                    vec2 point = rayEn * (tM - at);
                    under.dist = sh0.dist - along * at;
                    if (inshore) {
                        vec2 en = point / R_METERS + pyrAnchorOff;
                        under.dist = pyrCoast(en, lvl).x;
                        bottom = max(-pyrElev(en, lvl), 0.0) * heightScale * R_METERS;
                        under.bed = max(-pyrElev(en, broad), 0.0) * heightScale * R_METERS;
                        swell = swellScale(bottom, under);
                    }
                    float h = swellHeight(point, under.dist, env, swell * stands,
                                          uShoalPhase * shallowFactorOf(under.bed), fade);
                    // The surface may not dip below the bottom. Over a sandbar a wave trough would
                    // otherwise drop the water beneath the sea floor, the occlusion test would cut it
                    // away, and the hole it left was shaped by the mesh's triangles -- a comb of dry
                    // notches across the bar. Shallow water gets thin, not absent.
                    float gap = at * grazing - max(h, -bottom + 0.04);
                    // The end that stays put counts for half as much each time, or on a curved face the
                    // other would creep towards it for ever.
                    if (gap > 0.0) { b0 = at; gap0 = gap; if (closing && wasOver) gap1 *= 0.5; }
                    else { b1 = at; gap1 = -gap; if (closing && !wasOver) gap0 *= 0.5; if (!closing) i = steps; }
                    wasOver = gap > 0.0;
                    if (closing && abs(gap) < 0.5 * tM * pixAngW) break;      // less than anyone can see
                }
                float met = gap1 >= 0.0 ? mix(b0, b1, gap0 / (gap0 + gap1)) : b1;
                tSea = (tM - met) / R_METERS;
                metAt = met * grazing;
                // The crest found can be a good way from where still water would have been.
                enRad = rayEn * tSea + pyrAnchorOff;
                sh0 = shoreAt(enRad);
                if (inshore) {
                    waveDepth = waterDepthAt(enRad, tSea * pixAngW / grazing);
                    depthM = mix(depthM, waveDepth, sh0.rocky);
                }
            }

            float shoreDetail = temp >= iceTemp ? shoreDetailAt(enRad) : 0.0;

            // ---- the surf's waves, which a single step cannot find -------------------------
            // Their fronts are steep and stand well apart, so the height where the ray meets still
            // water says nothing about the crest it passed through on the way. Walk down through the
            // layer they fill instead. This is what gives them a face that hides the water behind.
            Shore sh = sh0;
            bool surfing = shoreDetail > 0.01 && sh0.dist > -surfFrom(sh0.rocky) - 60.0;
            float seen = shoreDetail * (1.0 - smoothstep(0.12, 0.45, tSea * pixAngW * R_METERS / uSurfHeight));
            if (surfing && seen > 0.01 && uCaveOver == 0.0) {
                float tM = tSea * R_METERS;
                float nearer = max(dot(normalize(rayEn + 1e-9), sh0.toShore), 0.0);   // seaward, back along the ray
                float layer = min(1.7 * uSurfHeight, 0.72 * surfDepth(max(-sh0.dist, 0.0) + 40.0 * nearer, sh0.rocky) + 0.05);
                float run = min(min(layer / grazing, 70.0), tM * 0.9);
                if (sh0.dist < run && sh0.dist > -surfFrom(sh0.rocky) - run && sh0.sure > 0.01) {
                    int lvl = pyrLevelAt(enRad, SHORE_SPACING);
                    int steps = int(clamp(run / 1.3, 3.0, 18.0));
                    float t0 = run, tHit = 0.0, clear0 = run * grazing;
                    for (int i = steps - 1; i >= 0; i--) {
                        float back = run * float(i) / float(steps);
                        vec2 at = rayEn * (tM - back);
                        float dist = pyrCoast(at / R_METERS + pyrAnchorOff, lvl).x;
                        Breaker w = breakerNear(at, dist, sh0.rocky, surfLines(Shore(dist, sh0.rocky, sh0.toShore, sh0.sure, sh0.bed)));
                        float above = back * grazing - w.tall * w.rise * seen;
                        if (above <= 0.0) {
                            tHit = back;
                            float under = -above;
                            for (int j = 0; j < 4; j++) {
                                float mid = 0.5 * (t0 + tHit);
                                at = rayEn * (tM - mid);
                                dist = pyrCoast(at / R_METERS + pyrAnchorOff, lvl).x;
                                w = breakerNear(at, dist, sh0.rocky, surfLines(Shore(dist, sh0.rocky, sh0.toShore, sh0.sure, sh0.bed)));
                                above = mid * grazing - w.tall * w.rise * seen;
                                if (above <= 0.0) { tHit = mid; under = -above; } else { t0 = mid; clear0 = above; }
                            }
                            // Halving alone leaves the hit in steps, which draw lines across the foam.
                            tHit = mix(t0, tHit, clear0 / max(clear0 + under, 1e-6));
                            break;
                        }
                        t0 = back; clear0 = above;
                    }
                    if (tHit > 0.0) {
                        tSea = (tM - tHit) / R_METERS;
                        metAt += tHit * grazing;
                        enRad = rayEn * tSea + pyrAnchorOff;
                        sh = shoreAt(enRad);
                        depthM = waterDepthAt(enRad, tSea * pixAngW / grazing);
                        waveDepth = depthM;
                    }
                }
            }
            if (underLid(tSea)) discard;

            // ---- occlusion against the scene ------------------------------------------------
            float dScene = distOf(texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r);
            // Occlusion has to tolerate the mesh, because the mesh is a coarser rendition of the
            // same height field the water reads: between vertices it is off by the sub-vertex
            // octave, so near the waterline its triangles alternate either side of sea level.
            // Testing against it exactly cut those triangles out of the water as a sawtooth of dry
            // notches; fading over the error instead let the fade itself be modulated by the
            // triangles, which printed a comb across every sandbar. So: discard only where
            // geometry stands CLEARLY in front, and let the water's own transparency handle the
            // waterline -- at zero depth it is already invisible.
            // Where the water ENDS is decided by the height field, never by the depth buffer.
            // The terrain draws land wherever the cached field says elevation > 0; if the water
            // instead asked the depth buffer "is geometry in front of the sea sphere", the two
            // were answering from different surfaces -- the smooth texture versus the mesh's
            // piecewise-linear rendition of it -- and near the shore the mesh's triangles
            // alternate either side of sea level, so the boundary between them came out as a comb
            // of teeth. One coastline, one source.
            if (depthM <= 0.02) discard;

            // The depth buffer is still what hides genuine occluders: a headland or a dune between
            // the camera and this water. What stands in front is told from the seabed by its HEIGHT.
            // Distance alone cannot tell them apart: near the horizon a ray runs tens of kilometres
            // between the surface and the bottom, and a tolerance that long let the sea show
            // through whole cliffs.
            float sceneAlt = (alt0 * (2.0 + alt0) + dScene * (2.0 * b + dScene))
                           / (1.0 + sqrt(max(1.0 + alt0 * (2.0 + alt0) + dScene * (2.0 * b + dScene), 0.0)));
            float inFront = tSea - dScene;
            // The mesh and the height texture differ by a sub-vertex sliver, so close to the
            // waterline ground has to be clearly above it, or clearly nearer, to count.
            float sliver = 0.3 / R_METERS + 8.0e-4 * dScene;
            if (inFront > 0.0 && (sceneAlt > sliver
                               || (sceneAlt > 0.0 && inFront > 0.05 * dScene + 3.0 / R_METERS))) discard;

            // ---- re-evaluate at the refined hit ---------------------------------------------
            // The WAVE is read at the refined point (that parallax is the whole reason for
            // refining), but the SEA FLOOR is not. Bathymetry belongs to the floor, not to the
            // wave passing over it: sampling it at the displaced point let every crest and trough
            // drag the sandbar's edge back and forth along the ray, which at grazing angles is
            // tens of metres and printed the bar as a stack of tan bands.
            hitDir = normalize(camPos * (1.0 + alt0) + dir * tSea);
            enM = rayEn * tSea * R_METERS;
            enRad = rayEn * tSea + pyrAnchorOff;
            grazing = max(dot(-dir, hitDir), 0.02);
            footprint = tSea * pixAngW * R_METERS / grazing;

            // What stands up towards the eye is seen more squarely than the sea it stands on.
            seaLook = normalize(rayEn + 1e-9);
            seaWide = tSea * pixAngW * R_METERS;
            Ocean o = oceanAt(enM, waveDepth, sh, min(footprint, seaWide / (grazing + 0.6 * uChop)));

            vec3 e2 = normalize(east - hitDir * dot(hitDir, east));
            vec3 n2 = cross(hitDir, e2);
            float pixM = tSea * pixAngW * R_METERS;
            Foot foot = footOf(rayEn, pixM, footprint);
            Swash surf = NO_SWASH;
            float crest = 0.0, face = 0.0, lift = 0.0;
            if (surfing) {
                Breaker w = breakerNear(enM, sh.dist, sh.rocky, surfLines(sh));
                // A face turned towards the eye is seen squarely, however flat the sea around it.
                float leans = dot(sh.toShore, normalize(rayEn + 1e-9)) * w.slope * seen;
                foot = footOf(rayEn, pixM, pixM / clamp(grazing + leans, 0.5 * grazing, 1.0));
                surf = swashAt(enM, sh, metAt, foot, w, true);
                float held = shoreDetail * (1.0 - smoothstep(0.4, 1.6, footOn(foot, sh.toShore) / w.front));
                // Close to, the steps the coast is stored in would show in a slope this steep.
                w.slope = clamp(w.slope, -1.0, 1.0) * held;
                o.slope += sh.toShore * w.slope;
                lift = w.tall * w.rise * seen;
                face = smoothstep(0.05, 0.55, -w.slope);
                crest = smoothstep(0.40, 1.0, w.rise) * smoothstep(0.06, 0.45, w.tall) * held;
            }
            // Wind ripple over the shallows. The swell has shed its height by here, and without
            // something on it the last hundred metres of sea is a mirror. A gale roughens the deep
            // water as well.
            float drawn = 1.0 - smoothstep(0.5, 2.4, footprint);
            float ripple = drawn * smoothstep(0.0, 0.5, depthM)
                         * max(1.0 - smoothstep(4.0, 9.0, depthM), 6.0 * uChop);
            if (ripple > 0.01) {
                vec4 r1 = noised(vec3(0.0), nCoord(1, NS_RIPPLE, enM, uSeaTime * 0.55));
                vec4 r2 = noised(vec3(0.0), nCoord(2, NS_FINE, enM, uSeaTime * 0.90));
                o.slope += (r1.yz * 0.055 + r2.yz * 0.035) * ripple;
            }
            if (uAir.w > 0.0) o.slope += dropRings(enM + uFishOff, uSeaTime, footprint);
            vec3 n = normalize(mix(oceanNormal(o, hitDir, e2, n2), hitDir, pack));

            // ---- water body ------------------------------------------------------------------
            float depth = clamp(-baseElev, 0.0, 1.0);
            vec3 waterBody = mix(shallowColor.rgb, deepColor.rgb, depth);
            // Over a pale bottom the water shows the light coming back up through it: turquoise a
            // few metres deep, the sea's own blue by twenty. Colder water carries more in it and
            // stays green-grey.
            vec3 shoal = mix(vec3(0.20, 0.42, 0.42), vec3(0.16, 0.60, 0.62), smoothstep(0.35, 0.75, temp));
            waterBody = mix(mix(shoal, shallowColor.rgb, 0.45 * sh.rocky), waterBody, smoothstep(1.0, 22.0, depthM));

            // A wave about to break is a window: near the top there is so little water that the light
            // comes through it, green, most of all with the sun behind. Lower down the front faces
            // away from the sky and goes dark.
            vec2 sunEn = vec2(dot(sunWorld, e2), dot(sunWorld, n2));
            float through = 0.45 + 0.55 * max(dot(normalize(rayEn + 1e-9), sunEn), 0.0);
            waterBody *= 1.0 - 0.24 * face * (1.0 - crest);
            waterBody = mix(waterBody, mix(vec3(0.42, 0.62, 0.56), vec3(0.36, 0.76, 0.66), smoothstep(0.35, 0.75, temp)),
                            crest * (0.12 + 0.88 * face) * through);
            // The tops are thin enough for light to come through, and a gale stirs grey into the blue.
            float high = clamp(o.height / max(uSwellTop, 0.4), -1.0, 1.0);
            waterBody = mix(waterBody, vec3(0.16, 0.23, 0.26), max(0.62 * uStorm, 0.42 * uAir.x * uAir.x));
            waterBody = mix(waterBody * (1.0 + 0.22 * min(high, 0.0)), vec3(0.24, 0.46, 0.46), max(high, 0.0) * high * (0.22 + 0.40 * uStorm) * through);
            // Storm surf is half sand.
            float stirred = uStorm * smoothstep(9.0, 1.0, depthM) * (1.0 - sh.rocky);
            waterBody = mix(waterBody, vec3(0.45, 0.50, 0.45), 0.55 * stirred);

            // Waves too fine to draw still spread the reflection over a patch of sky, and most of those
            // that can be seen lean towards the eye and mirror what is higher up. Without that a rough
            // sea looks like oil, with the clouds upside down in it as far as the horizon.
            float spread = sqrt(o.lost + 0.30 * uChop * uChop * (1.0 - drawn)) * (1.0 - pack);
            vec3 facet = n;
            // One turned away from the eye would mirror the top of the sky, in patches of hard blue.
            // It is really hidden; what shows there is the crest in front, seen edge on.
            facet = normalize(facet - dir * max(0.06 + dot(dir, facet), 0.0));
            vec3 r = reflect(dir, facet);
            // A wave slope can tip the reflection below the surface; lift it back above, or the
            // fresnel band at the horizon fills with ground-coloured pixels.
            r -= hitDir * min(dot(r, hitDir), 0.0) * 2.0;
            // Schlick over a rough sea, the fit from Bruneton's ocean paper.
            float fresnel = pow(1.0 - max(dot(-dir, n), 0.0), 5.0 * exp(-2.69 * spread)) / (1.0 + 22.7 * pow(spread, 1.5));
            // Beer's law on the underwater path, from the height field rather than the depth
            // buffer: the mesh bands per vertex row and painted that as rings of opacity. Light bends
            // down as it enters, so however flat the view, the path is never much longer than the
            // water is deep. That is why you can see the bottom in the shallows at your feet and also
            // twenty metres along the beach.
            float steepness = sqrt(1.0 - (1.0 - grazing * grazing) / 1.77);
            float pathM = (depthM + lift * (0.5 + 2.5 * face)) / steepness;
            float clear = exp(-pathM / mix(mix(3.0, 5.0, smoothstep(6.0, 20.0, depthM)), 1.1, stirred));
            // For the same reason one never sees past the edge of a shelf. The straight line of sight does
            // go past it, and showed the dark deep behind as a wedge with corners; what belongs there is
            // the sand right below.
            float past = smoothstep(1.3, 2.4, -sceneAlt * R_METERS / (depthM + 1.0));
            if (past > 0.0) {
                vec3 below = mix(vec3(0.52, 0.45, 0.35), vec3(0.78, 0.74, 0.64), smoothstep(0.35, 0.75, temp)) * exp(-depthM * vec3(0.26, 0.045, 0.065));
                waterBody = ((1.0 - clear) * waterBody + clear * past * below) / max(1.0 - clear * (1.0 - past), 1e-3);
                clear *= 1.0 - past;
            }
            // Clear shallows show their bottom, not the sky, and water with no depth shows nothing:
            // without the second, the last centimetres carried a sky floor that printed the mesh's
            // zigzag along every shoreline.
            float mirror = (mix(0.05, 0.15, smoothstep(0.5, 12.0, depthM)) + 0.65 * fresnel)
                         * (1.0 - exp(-(depthM + lift) / 0.12));
            float alpha = 1.0 - (1.0 - mirror) * clear;
            vec3 color = waterBody * ((1.0 - mirror) * (1.0 - clear) / max(alpha, 1e-3));
            // The sky in it is as bright as the sky: it is added after the light has been put on the water.
            vec3 aside = normalize(cross(hitDir, r) + 1e-6);
            vec3 sky = spread < 0.01 ? skyColor(r)
                     : (skyColor(normalize(r + hitDir * (0.9 * spread))) + skyGlow(normalize(r + hitDir * (1.8 * spread) + aside * (1.2 * spread)))
                      + skyGlow(normalize(r + hitDir * (1.8 * spread) - aside * (1.2 * spread)))) / 3.0;
            vec3 sheen = sky * (mirror / max(alpha, 1e-3));
            // Softer lobe than a mirror sun: the sharpened crests otherwise catch it in sub-pixel
            // points that alias into hard-edged sparkle blocks.
            float sunny = cloudSun(dir * (tSea * R_METERS));
            float wide = smoothstep(0.02, 0.24, spread);
            sheen += vec3(1.0, 0.97, 0.9) * (pow(max(dot(r, sunWorld), 0.0), mix(140.0, 22.0, wide)) * mix(0.55, 0.20, wide) * sunny * sunny);
            sheen += lampGlitter(dir * tSea, r, hitDir, 60.0);

            // ---- fish -------------------------------------------------------------------------
            float fishVis = (1.0 - smoothstep(0.04, 0.12, footprint)) * smoothstep(1.8, 3.0, pathM);
            if (fishVis > 0.0 && temp >= iceTemp) {
                vec2 dirEn = vec2(dot(dir, e2), dot(dir, n2));
                vec2 enFish = enM + dirEn * (1.0 / grazing) + uFishOff;
                float f = fishAt(enFish, uSeaTime) * fishVis * 0.8;
                color = mix(color, vec3(0.07, 0.10, 0.11), f * (1.0 - mirror));
                alpha = mix(alpha, 1.0, f * 0.6);
            }

            // ---- foam ------------------------------------------------------------------------
            // Three sources, one surface. The stored field carries everything that was made
            // earlier and has drifted since; the live terms are what is breaking right now.
            float stored = foamAt(enRad) * (1.0 - pack);
            float live = (whitecapAt(o) + breakerAt(o, depthM, sh) * 1.4) * (1.0 - pack);

            // A gale draws the froth out into long streaks down the wind, thickest behind the crests.
            if (uStorm > 0.01 && footprint < 60.0) {
                vec2 at = enM + uFishOff, across = vec2(-uWindEn.y, uWindEn.x);
                vec2 lie = vec2(0.0045, 0.052);
                vec2 uv = vec2(dot(at, uWindEn), dot(at, across)) * lie + vec2(0.0, 0.002 * uSeaTime);
                uv.y += 0.10 * surfNoiseAt(SURF_SET, enM, 2.3);
                vec2 gx = vec2(dot(foot.across, uWindEn), dot(foot.across, across)) * lie;
                vec2 gy = vec2(dot(foot.along, uWindEn), dot(foot.along, across)) * lie;
                float drawnOut = 0.62 * textureGrad(foamPattern, uv, gx, gy).a + 0.38 * textureGrad(foamPattern, uv * vec2(2.0, 3.0) + 0.37, gx * vec2(2.0, 3.0), gy * vec2(2.0, 3.0)).a;
                live += uStorm * smoothstep(0.50, 0.92, drawnOut + 0.16 * high) * (0.42 + 0.30 * high) * (1.0 - pack) * smoothstep(2.0, 12.0, depthM);
            }
            float foam = clamp(max(stored, live * 0.85), 0.0, 1.0);
            if (oceanDebug == 1) {
                fragColor = vec4(mix(vec3(0.12, 0.16, 0.30), vec3(1.0, 0.0, 0.0), max(foam, surf.foam)), 1.0);
                return;
            }
            float lace = 0.0, laceTone = 1.0;
            if (foam > 0.002 && footprint < 400.0) {
                // Cut from the same pattern as the surf's. As a clean band it reads as a decal.
                Foam caps = foamLace(enM, foam * mix(0.45, 0.72, foam), 0.35, vec2(0.0), 0.0, foot);
                lace = caps.cover * (1.0 - smoothstep(150.0, 400.0, footprint));   // dissolve with distance
                laceTone = caps.tone;
            }

            float white = surf.foam * shoreDetail;

            if (pack > 0.0) {
                float frozen = seaIce(enM + uFishOff, footprint, pack, hitDir, e2, n2, color, n);
                alpha = mix(alpha, 1.0, frozen);
                lace *= 1.0 - frozen;
                sheen *= 1.0 - frozen;
            }

            // How far into the night it is depends on where on the planet this is, not on which way the
            // wave leans: asked with the normal, every slope facing away from a low sun went black.
            float amb = ambientAt(hitDir);
            // What the clouds, or the rock of a cave, let through of the sun.
            float lit = mix(0.24, 1.0, sunny) * (uCaveCount > 0 ? caveShade(dir * tSea) : 1.0);
            // Light gets into a wave from all round, so its face is never as dark as rock would be.
            color *= daylit(amb, max(dot(normalize(mix(n, hitDir, 0.55 * face)), sunWorld), 0.0) * lit) + moonLight(n, hitDir);
            color += sheen;
            vec3 airy = foamLight(n, hitDir, amb, lit);
            // A whitecap has beaten air into the water under it, which shows pale through the holes.
            if (lace > 0.0) color = mix(color, vec3(0.38, 0.62, 0.66) * airy, 0.65 * smoothstep(0.05, 0.6, foam));
            // Foam lies on the water and the water on the ground, each covering its own share. Raising
            // the water's share along with the foam's put a blue rim round every strand in the shallows.
            vec3 raft = mix(foamColour(laceTone), foamColour(surf.tone), white / max(lace + white, 1e-3)) * airy;
            float rafted = 1.0 - (1.0 - lace) * (1.0 - white);
            float whole = 1.0 - (1.0 - alpha) * (1.0 - rafted);
            color = mix(color * (alpha / max(whole, 1e-3)), raft * (1.0 / max(whole, 1e-3)), rafted);
            alpha = whole;
            fragColor = vec4(mix(color, hazeColor(dir), fogOf(tSea, alt0, 0.0)), alpha);
        }
        """;

    private const string TerrainVertexMain = """
        layout(location = 0) in vec2 aPos;     // normalised [-1,1] within this level's square
        layout(location = 1) in float aInner;  // 1 on the ring's inner boundary, fading outward

        uniform int   uLevel;
        uniform vec2  uInnerDelta;   // finer level's centre minus this one's; 0 on the solid level
        uniform float uMorph;        // 0 on the coarsest level, which has nothing to hand over to
        uniform mat4  uViewProj;

        out vec3  vDir;      // unit direction of this surface point
        out vec3  vRel;      // position relative to the eye, planet radii
        out vec2  vEn;       // anchor-frame tangential coordinate
        out float vElev;
        out float vLevel;    // fractional: integer part is the ring, fraction is the morph

        void main() {
            float ext = pyrExtentOf(uLevel);
            // The inner boundary is displaced onto the finer level's actual border. Levels snap to
            // their own texel grids and therefore to slightly different centres, so without this the
            // ring's hole and the square meant to fill it disagree by up to a texel and a half --
            // which is a gap you can see the sky through. The displacement is a whole number of this
            // level's texels (guaranteed by the snap), so the boundary vertices stay exactly on the
            // grid the finer level's morph target is evaluated against.
            vec2 en = pyrCentre[uLevel] + aPos * ext + uInnerDelta * aInner;

            // Morph toward the coarser level over the outer band, reaching it exactly at the edge.
            // This is what permanently kills the popping and the rolling-wave motion: continuity is
            // built into the geometry rather than patched into the sampler. A vertex arrives at the
            // boundary already agreeing, to the last bit, with the level taking over.
            float m = max(abs(aPos.x), abs(aPos.y));
            float a = uMorph * clamp((m - 0.8) / 0.2, 0.0, 1.0);

            float e = pyrElev(en, uLevel);
            if (a > 0.0) e = mix(e, pyrMeshElev(en, uLevel + 1, pyrCentre[uLevel]), a);

            vEn = en;
            vElev = e;
            vLevel = float(uLevel) + a;

            float h = e * heightScale;
            float alt0 = cameraAltitude();
            vec3 sd = tangentToSphere(en - pyrAnchorOff);
            vec3 dir = camPos + sd;
            // Assembled from small terms rather than as dir*(1+h) - camPos*(1+alt0): those are two
            // near-unit vectors whose difference is metres, and float32 would lose the metres.
            vec3 rel = sd + dir * h - camPos * alt0;

            vDir = dir;
            vRel = rel;
            gl_Position = uViewProj * vec4(rel, 1.0);
        }
        """;

    /// <summary>
    /// The terrain's depth on its own, laid down before it is shaded. The logarithmic depth is written
    /// per fragment, which switches the hardware's early test off, so without this every mountain
    /// behind a mountain would be shaded in full and thrown away.
    /// </summary>
    private const string TerrainDepthMain = """
        in vec3  vDir;
        in vec3  vRel;
        in float vLevel;
        void main() {
            gl_FragDepth = depthOf(length(vRel));
            // What is cut away for a cave hides nothing behind it.
            float dark;
            if (uCaveCount > 0 && caveHole(vRel, normalize(vDir), int(vLevel), dark) > 0.5) discard;
        }
        """;

    private const string TerrainFragmentMain = """
        out vec4 fragColor;

        in vec3  vDir;
        in vec3  vRel;
        in vec2  vEn;
        in float vElev;
        in float vLevel;

        uniform int uMacroLevel;   // level whose texels are ~128 m, for material-scale slope
        uniform int uMatOct;       // first octave of the material mottling
        uniform float uPixelAngle; // radians a pixel subtends
        uniform sampler2D depthTex; // the terrain's own depth, from the pass before

        // Gradient of the cached height field by central difference in TEXEL space. Band-limited by
        // construction -- a level cannot contain anything its own texels cannot represent -- which
        // is what retires the old `lod - 2` fudge. That existed because the marched normal was a
        // finite difference over 1.5 pixels against noise whose finest octave sat at a two-pixel
        // wavelength, so it aliased into streaks down every slope. There is nothing left to alias.
        //
        // xy is that gradient. z is how hollow the ground is: how much the slope turns up across one
        // texel of the level, positive at the foot of a slope and in a gully, negative on a ridge.
        vec3 pyrShape(vec2 en, int lvl) {
            float s = pyrSpacingOf(lvl);
            float e = pyrElev(en + vec2(s, 0.0), lvl), w = pyrElev(en - vec2(s, 0.0), lvl);
            float n = pyrElev(en + vec2(0.0, s), lvl), t = pyrElev(en - vec2(0.0, s), lvl);
            return vec3(e - w, n - t, 2.0 * (e + w + n + t - 4.0 * pyrElev(en, lvl))) * heightScale / (2.0 * s);
        }

        // The same between two levels, blended the way the mesh blends them. A coarser level is
        // gentler country, and whatever is decided by slope would change its mind along the straight
        // edge of a ring.
        vec3 shapeAt(vec2 en, float level) {
            level = clamp(level, float(pyrLodBase), float(pyrLodTop));
            int l = int(level);
            float a = level - float(l);
            vec3 s = pyrShape(en, l);
            return a > 0.0 ? mix(s, pyrShape(en, l + 1), a) : s;
        }

        // Terrain self-shadowing, marched over the cached height field rather than over the noise.
        // This is a heightfield lookup, not a geometry march: the steps are texel-sized in a field
        // that is band-limited to those texels, so it cannot miss relief the way the old view-ray
        // march did. A shadow map is the eventual answer; this keeps mountains reading as
        // three-dimensional for a fraction of the old cost.
        float sunShadow(vec2 en, float h0, vec3 up, int lvl) {
            if (uShadowSteps <= 0) return 1.0;
            float sUp = dot(sunWorld, up);
            if (sUp <= 0.0) return 0.0;

            vec3 e2 = normalize(east - up * dot(up, east));
            vec3 n2 = cross(up, e2);
            vec2 sh = vec2(dot(sunWorld, e2), dot(sunWorld, n2));
            float shl = length(sh);
            if (shl < 1e-5) return 1.0;
            sh /= shl;
            float rise = sUp / shl;              // altitude gained per radian travelled

            float d = pyrSpacingOf(lvl) * 1.5;
            float res = 1.0;
            for (int i = 0; i < 32; i++) {
                if (i >= uShadowSteps) break;
                // A straight ray leaving a sphere gains d*d/2 of altitude on curvature alone.
                float ray = h0 + d * rise + 0.5 * d * d;
                if (ray > heightScale * 1.4) break;
                vec2 ps = en + sh * d;
                float hs = pyrElev(ps, pyrLevelAt(ps, d * 0.5)) * heightScale;
                float gap = ray - hs;
                if (gap < 0.0) return 0.0;
                res = min(res, 14.0 * gap / d);
                d *= 1.45;
            }
            return clamp(res, 0.0, 1.0);
        }

        void main() {
            vec3 dirW = normalize(vDir);
            float dist = length(vRel);
            gl_FragDepth = depthOf(dist);
            // Taken here because past a discard, and inside a branch, they are not defined.
            vec3 relX = dFdx(vRel), relY = dFdy(vRel);
            // Hidden behind nearer ground. Two programs may round the same point differently, and
            // near the eye one step of this depth is most of a metre: hence a margin of a thousandth
            // of the distance plus several such steps. What it lets through the depth test settles.
            if (gl_FragDepth > texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r * 1.001 + 3e-7) discard;
            float caveDark = 0.0;
            if (uCaveCount > 0 && caveHole(vRel, dirW, int(vLevel), caveDark) > 0.5) discard;

            int lvl = clamp(int(vLevel + 0.5), pyrLodBase, pyrLodTop);
            // Seen from far up, the mesh is too coarse to follow a cliffed coast and its land ends short of the
            // land in the height texture, which the water goes by. Along every coast on the far side of a
            // country a strip of sea bed looked out through the gap, black. Such a pixel is coloured as the
            // land it would have been, where its ray meets the level of the sea.
            vec2 hereEn = vEn;
            float drawnElev = vElev;
            bool short_ = false;
            if (vElev < 0.0 && dist * uPixelAngle * R_METERS > 60.0) {
                vec3 look = vRel / dist;
                float a0 = cameraAltitude(), tSea = sphereEntry(a0, (1.0 + a0) * dot(look, camPos), 0.0);
                if (tSea > 0.0 && tSea < dist) {
                    vec3 met = normalize(camPos * (1.0 + a0) + look * tSea);
                    vec2 en = vec2(dot(look, east), dot(look, north)) * tSea + pyrAnchorOff;
                    if (waterDepthAt(en, tSea * uPixelAngle / max(dot(-look, met), 0.02)) <= 0.02) {
                        hereEn = en;
                        dirW = met;
                        short_ = true;
                    }
                }
            }
            // Elevation from the TEXTURE, not the interpolated vertex height. The pyramid stores
            // one octave finer than the vertices sample, so between vertices vElev deviates from
            // the true field by that octave -- once per vertex row. Materials thresholded on it
            // (beach sand, the seabed fade) printed that deviation as concentric bands around the
            // camera across every flat shore. The texture is the surface's ground truth; vElev
            // only positions the geometry.
            float elev = pyrElev(hereEn, lvl);
            if (short_) drawnElev = elev = max(elev, 1e-5);
            float altHit = elev * heightScale;

            vec3 own = shapeAt(hereEn, vLevel);
            vec2 g = own.xy;
            // Materials read a deliberately coarser slope than shading does. Micro slope saturates
            // with fine relief everywhere, which is why it must not be what decides where the rock
            // goes; ~128 m is the scale at which "this is a cliff" is a statement about the
            // landscape rather than about the last two texels.
            vec3 lie = vLevel >= float(uMacroLevel) ? own : shapeAt(hereEn, float(uMacroLevel));
            float slope = length(lie.xy);
            // That slope cannot see a cliff, which is narrower than one of its texels. This one can.
            vec3 lieNear = vLevel >= 3.0 ? own : shapeAt(hereEn, 3.0);
            float slopeNear = length(lieNear.xy);

            // Local frame at the fragment, not at the camera: over a ring several thousand
            // kilometres across the two are nowhere near parallel.
            vec3 up = dirW;
            vec3 e2 = normalize(east - up * dot(up, east));
            vec3 n2 = cross(up, e2);
            // A wall climbs many texels' worth of height inside one of them, and what is left of its
            // shape at that spacing is a row of upright flutes. It is lit from its lie over a few
            // metres instead, and the rock's own relief fills in what is lost.
            vec2 lean = mix(g, lieNear.xy, smoothstep(1.2, 2.8, slopeNear));
            vec3 n = normalize(up - e2 * lean.x - n2 * lean.y);
            vec3 nWall = normalize(n + normalize(up - e2 * lieNear.x - n2 * lieNear.y));
            // Along its rim and its foot a wall is drawn by triangles with one corner on the level, and what
            // the maps say there is half level too. Rock laid on them from above ran down in pale streaks, a
            // row of teeth. Such a face goes by the way it is really turned; but only where the two do not
            // agree, for elsewhere it would show the edges of the triangles.
            vec3 face = cross(relX * 1e6, relY * 1e6);
            face *= (dot(face, up) < 0.0 ? -1.0 : 1.0) / max(length(face), 1e-20);
            float sheer = smoothstep(0.62, 0.30, dot(face, up)) * (1.0 - smoothstep(4.0, 16.0, pyrSpacingOf(lvl) * 6371000.0))
                        * smoothstep(0.12, 0.34, dot(nWall, up) - dot(face, up));
            nWall = normalize(mix(nWall, face, sheer));
            n = normalize(mix(n, face, 0.75 * sheer * smoothstep(0.35, 0.8, dot(n, up))));

            vec3 sd = dirW - camPos;
            vec4 fSample = sampleCube(fields, dirW);
            float baseElev = fSample.r * 2.0 - 1.0;
            float valley = sampleCube(rivers, dirW).r;
            float moisture = clamp(fSample.g, 0.0, 1.0);
            float temp = clamp(fSample.b - lapse * (max(0.0, elev) - max(0.0, baseElev)), 0.0, 1.0);

            // Material stack: biome base, rock on steep ground, snow where cold and shallow,
            // sand at the shore, wet dark soil in river valleys.
            vec3 sdM = tangentToSphere(hereEn - pyrAnchorOff);
            float unitM = heightScale * 6371000.0;
            float footM = pyrSpacingOf(lvl) * 6371000.0;
            // From afar the finer half of the relief is averaged out of the map, and with it most of the
            // steepness: mountains lost all their rock and became smooth white lumps. What goes missing for
            // every halving of the detail is known well enough.
            // As footM, but growing evenly outwards instead of doubling from ring to ring.
            vec2 off = abs(hereEn - pyrCentre[lvl]);
            float held = max(pyrSpacingOf(pyrLodBase), 1.5 * pyrSpacingOf(lvl) * max(off.x, off.y) / pyrExtentOf(lvl)) * 6371000.0;
            float lost = 1.0 + 0.28 * max(log2(held / 128.0), 0.0);
            slope *= lost;
            slopeNear *= vLevel >= float(uMacroLevel) ? lost : 1.0;
            // And from high up a texel holds a whole valley. What is rock in it is a share then, the part
            // that is steeper than rock needs when so much is the average.
            float portion = smoothstep(256.0, 3000.0, held);
            if (portion > 0.0) {
                // Higher still not even the valleys show in the map, but what kind of country it is does.
                // One massif is higher than the next, in patterns of ninety kilometres and less.
                vec4 kind = sampleCube(archetypes, dirW);
                float massif = bandNoise(dirW - camPos, int(max(log2(EARTH_M / detailFreq / 90000.0), 0.0)), 6, footM);
                float rugged = max((0.38 * kind.x + 0.16 * kind.z + 0.22 * kind.w) * mix(0.4, 1.0, smoothstep(0.03, 0.20, elev)),
                                   0.32 * smoothstep(0.18, 0.40, elev));
                slope = max(slope, portion * rugged * clamp(1.0 + 1.1 * massif, 0.1, 2.2));
                temp = clamp(temp + 0.6 * lapse * portion * massif * max(elev, 0.0), 0.0, 1.0);
            }
            // How far a texel's own heights stray, on the scale of the snow line.
            float stray = lapse * min(0.30 * slope * held, 1500.0) / unitM * smoothstep(128.0, 512.0, held);
            // How much of what is here lies under ice: all or nothing, except from afar.
            float ice = clamp(0.5 + (iceTemp - temp) / max(2.0 * stray, 1e-5), 0.0, 1.0);
            // Metre-scale material detail retires before a texel can no longer hold it.
            float nearFade = 1.0 - smoothstep(12.0, 60.0, footM);
            // Read in space rather than on the map: a cliff has almost no width on the map, and
            // noise that only knows the map runs down it in streaks.
            vec3 sdV = sdM + dirW * altHit;
            float broad = bandNoise(sdV, uMatOct, 3, footM);
            float grit = bandNoise(sdV, uMatOct + 5, 4, footM);
            vec2 coast = pyrCoast(hereEn, lvl);

            vec3 biome = texture(lut, vec2(moisture, temp)).rgb;
            if (stray > 0.004) biome = 0.5 * biome + 0.25 * (texture(lut, vec2(moisture, min(temp + stray, 1.0))).rgb + texture(lut, vec2(moisture, max(temp - stray, 0.0))).rgb);
            biome *= 1.0 + 0.30 * broad + 0.25 * grit;

            vec4 arch = sampleCube(archetypes, dirW);
            float rockBias = 0.30 - 0.16 * (arch.x + arch.w) + 0.10 * arch.y;
            // Above the tree line soil is thin and needs less of a slope to be gone.
            rockBias -= 0.16 * smoothstep(iceTemp + 0.26, iceTemp + 0.08, temp);
            // The 128 m slope decides where rocky country is, and anything standing near 45 degrees at
            // a few metres counts as well. It is judged together with a slope four times as wide: on
            // its own the narrow one traces every step of terraced ground in rock, and the country
            // fills with contour lines.
            float footPx = dist * uPixelAngle * R_METERS;
            float slopeWide = length(shapeAt(hereEn, max(vLevel, float(uMacroLevel)) + 2.0).xy) * lost;
            float wide = mix(0.45, 0.90, smoothstep(6.0, 30.0, footPx));
            float bare = max(smoothstep(rockBias - 0.06, rockBias + 0.50, mix(slope, slopeWide, wide) + 0.10 * broad),
                             smoothstep(0.62, 1.15, slopeNear + 0.5 * broad) * (1.0 - smoothstep(5.0, 15.0, footPx)));
            // On a mountainside even the level crests and ledges are bare.
            bare = max(bare, 0.95 * smoothstep(0.55, 1.2, slopeWide));
            bare = mix(bare, exp(-max(rockBias + 0.25, 0.1) / max(slope, 1e-3)), portion);

            // Volcanic ground is bare too, and its loose part is cinders.
            vec2 fire = pyrFire(hereEn, lvl);
            float ash = ashAt(fire.x, broad, grit);
            bare = max(bare, ash);

            // Loose rock lies at the foot of steep ground and in its gullies, where it is neither
            // too steep to rest nor too flat to have rolled that far.
            float rests = 1.0 - smoothstep(0.75, 1.3, slopeNear);
            float scree = smoothstep(0.05, 0.25, lie.z + 0.2 * lieNear.z + 0.10 * broad)
                        * smoothstep(0.22, 0.45, slope) * rests;
            if (elev > 0.0 && footPx < 12.0 && slopeNear > 0.1 && rests > 0.0) {
                // A wall too narrow for that slope to notice drops its stones too: up the fall line
                // the ground has to climb far more steeply than it does here.
                const float REACH = 60.0 / R_METERS;
                float rise = (pyrElev(hereEn + lieNear.xy * (REACH / slopeNear), max(lvl, 4)) - elev) * heightScale / REACH;
                scree = max(scree, smoothstep(0.75, 1.3, rise - 0.3 * slopeNear + 0.3 * broad)
                                 * smoothstep(0.12, 0.32, slopeNear) * rests * (1.0 - smoothstep(4.0, 12.0, footPx)));
                // Nothing takes root in the spray at the foot of a sea cliff: the waves leave boulders.
                float spray = 1.0 - smoothstep(4.0, 12.0, elev * heightScale * R_METERS + 8.0 * broad);
                scree = max(scree, smoothstep(0.3, 0.7, coast.y) * spray
                                 * rests * (1.0 - smoothstep(4.0, 12.0, footPx)));
            }
            scree = max(scree, 0.9 * ash * (1.0 - smoothstep(0.30, 0.75, slopeNear)));
            // From the air it only adds to rock that is bare already. The foot of every terrace is
            // hollow, and stones there would draw its outline over the whole country.
            bare = max(bare, 0.85 * scree * (1.0 - smoothstep(5.0, 15.0, footPx)));

            // How far two materials run into each other where they meet: along a ragged edge up close,
            // softly from afar, where a pixel holds both and a hard edge is camouflage paint.
            float blur = mix(0.10, 0.27, clamp(log2(footPx) / 5.0, 0.0, 1.0));

            // ---- rock ------------------------------------------------------------------------
            float alt0 = cameraAltitude();
            RockPlace place = rockPlace(vRel, dirW, nWall, footPx, alt0, e2 * broad + n2 * grit, relX, relY);
            float zM = elev * unitM;
            vec3 rock = vec3(0.4);
            float rockH = 0.0;
            vec3 rockSlope = vec3(0.0);
            // Where ice covers the land rock needs steeper ground, and on the sea bed it only shows
            // off rocky shores and in the shallows. Below these limits its weight comes out as zero
            // further down, and the photographs need not be read.
            float iceBare = smoothstep(0.50, 1.35, 0.7 * slopeNear + 0.3 * slope + 0.25 * broad);
            iceBare = mix(iceBare, exp(-0.90 / max(slope, 1e-3)), portion);
            bool shows = elev < 0.0 ? coast.y > 0.1 && zM > -50.0
                       : (ice > 0.0 && iceBare > 0.003) || (ice < 1.0 && bare > 0.02);
            // The shore. Sand reaches as far as the beach profile does and ends in a ragged edge of
            // vegetation, but never short of the swash: waves clear whatever they reach. Rocky shores
            // get dark, splashed stone instead.
            float sandy = 1.0 - smoothstep(0.15, 0.55, coast.y);
            float beachEdge = max(40.0 + 55.0 * broad + 9.0 * grit, 26.0);
            float sand = sandy * (1.0 - smoothstep(beachEdge - 7.0, beachEdge + 7.0, coast.x))
                       * (1.0 - smoothstep(60.0, 400.0, footM));
            bool strand = elev < 0.0 ? sandy > 0.0 && zM > -45.0 : sand > 0.0;
            float region = 0.0, lead = 0.0;
            int typeA = GRANITE, typeB = GRANITE;
            if (shows || strand) {
                region = bandNoise(sdV, max(uMatOct - 4, 0), 4, footM);
                // Contacts wander, and leave islands of one rock in the other.
                lead = rockTypes(sdV, moisture, temp, fire.x, vec2(2600.0 * region, 700.0 * broad), typeA, typeB);
            }
            if (shows) {
                vec3 cinder = cinderTint(fire.x, broad), tintA = mix(rockTint(typeA, broad + 0.6 * region), cinder, ash);
                rock = tintA;
                if (uRockOn > 0.5) {
                    RockTexel t = rockAt(typeA, place);
                    rock *= t.shade;
                    // Contacts between two rocks interlock: the one standing higher here shows.
                    float seam = 25.0 + place.foot;
                    if (lead < 150.0 + seam) {
                        RockTexel u = rockAt(typeB, place);
                        float k = smoothstep(-seam, seam, lead + 300.0 * (t.height - u.height));
                        rock = mix(mix(rockTint(typeB, broad + 0.6 * region), cinder, ash) * u.shade, rock, k);
                        t.height = mix(u.height, t.height, k);
                        t.slope = mix(u.slope, t.slope, k);
                    }
                    // From the air a fan of stones is as smooth as the slope beside it, and its edge,
                    // cut out along the photograph, would be a scab on the mountain.
                    float strewn = 1.0 - smoothstep(4.0, 14.0, place.foot);
                    if (scree * strewn > 0.01) {
                        // The stones are pieces of the rock above them, weathered paler.
                        RockTexel u = rockAt(SCREE, place);
                        float k = strewn * smoothstep(0.4 - blur, 0.6 + blur, scree + 0.9 * (u.height - t.height) * 4.0 * scree * (1.0 - scree));
                        vec3 stones = mix(tintA, ROCK_TINT[SCREE], 0.15 * (1.0 - ash));
                        rock = mix(rock, stones * u.shade, k);
                        t.height = mix(t.height, u.height, k);
                        t.slope = mix(t.slope, u.slope, k);
                    }
                    rockH = t.height;
                    rockSlope = rockToWorld(place, t.slope);
                } else {
                    rock *= 1.0 + 0.55 * grit;
                }
                // Hollows see less sky and hold the damp; ribs stand clean. This is the shading that
                // gives a distant face its gullies. Not on walls: there a texel is far taller than it
                // is wide, and its hollows would hang down the face like icicles.
                float hollow = clamp(0.9 * lie.z * (1.0 - smoothstep(1.6, 3.0, slope))
                                     + 0.6 * lieNear.z * (1.0 - smoothstep(0.9, 1.8, slopeNear)), -0.25, 0.7);
                // Pale rock glows into its own hollows.
                rock *= 1.0 - (0.50 - 0.45 * dot(rock, vec3(0.333))) * hollow;
            }
            // Rock comes through the turf high points first, and through ice wherever that is steep.
            float iceK = smoothstep(0.42 - blur, 0.58 + blur, iceBare + (1.8 * rockH - 0.5 * dot(rockSlope, up)) * 4.0 * iceBare * (1.0 - iceBare));
            float bareK = mix(smoothstep(0.5 - blur, 0.5 + blur, bare + 1.6 * rockH * 4.0 * bare * (1.0 - bare)), iceK, ice);
            bareK = mix(bareK, mix(bare, iceBare, ice), portion);

            // Close to the water sand buries whatever the country behind is made of, and only a face
            // too steep to hold it stays bare. The broad slope cannot tell: under a mountain it calls
            // the beach rock.
            float buried = temp < iceTemp ? 0.0 : sand * (1.0 - mix(smoothstep(0.30, 0.65, slopeNear), bareK, smoothstep(10.0, 45.0, coast.x)));

            float desert = desertOf(biome), cold = 1.0 - smoothstep(iceTemp + 0.06, iceTemp + 0.24, temp);
            biome = soilTint(biome, moisture, temp, bare, mix(slope, slopeWide, wide), broad);

            // Turf and sand get a photograph too, or they look like plastic beside the rock. It
            // shows the ground's own patches, so it keeps well at any size, but from the air only
            // faintly: at full strength the country would look like carpet.
            float speckle = 0.0;
            vec3 turfSlope = vec3(0.0);
            float meadow = mix(1.0, 0.25, smoothstep(0.3, 4.0, place.foot)) * (1.0 - smoothstep(30.0, 100.0, place.foot));
            if (uRockOn > 0.5 && meadow > 0.0 && bareK < 0.99 && buried < 0.99 && elev > 0.0 && temp >= iceTemp) {
                // Where nothing grows the wind has the ground to itself.
                RockTexel u = rockAt(max(arch.y, desert) + 0.35 * grit > 0.5 ? RIPPLES : TURF, place);
                // Blown sand has no speckle to speak of.
                float share = meadow * (1.0 - 0.75 * max(arch.y, 0.7 * desert));
                speckle = share * (dot(u.shade, vec3(0.333)) - 1.0);
                turfSlope = 0.5 * share * rockToWorld(place, u.slope);
                // The green in the photograph is grass, and a desert has none.
                float grass = smoothstep(0.10, 0.40, moisture) * (1.0 - 0.7 * cold) * (1.0 - desert);
                biome *= mix(vec3(1.0), mix(vec3(1.0 + 0.55 * speckle / max(share, 1e-3)), u.shade, grass), share);
            }
            vec3 color = mix(biome, rock, bareK);

            // What the beach is made of, and how the sea has sorted it. Stones end up in a bank at the top of
            // the beach, where only storms reach, and in a step where the swash turns; between them lies
            // sand, if there is any.
            vec3 drySand = vec3(0.87, 0.79, 0.63), sandSlope = vec3(0.0);
            float pebbly = 0.0, coral = 0.0;
            if (strand) {
                float stony, other, reef;
                drySand = beachTint(typeA, temp, region, stony, coral);
                if (lead < 1500.0) {
                    // Sand drifts along the shore, and mixes over a kilometre or more.
                    float k = smoothstep(-1500.0, 1500.0, lead);
                    drySand = mix(beachTint(typeB, temp, region, other, reef), drySand, k);
                    stony = mix(other, stony, k);
                    coral = mix(reef, coral, k);
                }
                drySand = mix(drySand, vec3(0.165, 0.158, 0.165), smoothstep(0.03, 0.25, fire.x)) * (1.0 + 0.12 * broad);
                stony *= 1.0 - 0.6 * smoothstep(0.03, 0.25, fire.x);
                float bank = smoothstep(7.0, 17.0, coast.x + 9.0 * broad) * (1.0 - smoothstep(30.0, 42.0, coast.x + 14.0 * broad));
                float ledge = exp(-(coast.x + 1.5) * (coast.x + 1.5) / 14.0);
                pebbly = smoothstep(0.34, 0.74, stony + 0.26 * bank + 0.20 * ledge + 0.45 * broad + 0.16 * grit) * (1.0 - smoothstep(-25.0, -8.0, -coast.x) * smoothstep(1.5, 6.0, -zM));
                vec3 stones = coral > 0.5 ? drySand * 1.02 : mix(rockTint(typeA, broad), vec3(0.52, 0.50, 0.47), 0.45) * 0.94;
                float drawn = 1.0 - smoothstep(0.35, 1.6, place.foot);
                if (uRockOn > 0.5 && drawn > 0.0) {
                    // Dry sand higher up goes to the wind, wet sand is smooth, and the bottom is rippled by the waves.
                    float blown = smoothstep(9.0, 15.0, coast.x + 14.0 * broad + 5.0 * grit);
                    RockTexel u = rockAt(elev < 0.0 || blown > 0.5 ? RIPPLES : SAND, place);
                    // Black sand and white sand have the same lumps in them, not the same share of light.
                    vec3 dry = drySand * mix(vec3(1.0), u.shade, mix(0.9, 0.6, coral) * drawn);
                    float level = u.height, k = 0.0;
                    sandSlope = u.slope * (elev < 0.0 ? 0.5 : mix(0.55, 0.9, blown));
                    if (pebbly > 0.01) {
                        RockTexel t = rockAt(coral > 0.5 ? SHELLS : PEBBLES, place);
                        // The sand fills in from below: single stones look out of it first.
                        k = smoothstep(0.5 - blur, 0.5 + blur, pebbly + (2.6 * t.height - 0.5 * level) * 4.0 * pebbly * (1.0 - pebbly));
                        dry = mix(dry, stones * mix(vec3(1.0), t.shade, mix(1.0, 0.65, coral) * drawn), k);
                        sandSlope = mix(sandSlope, t.slope, k);
                    }
                    drySand = dry;
                    pebbly = k;
                    sandSlope = rockToWorld(place, sandSlope) * (drawn * mix(1.0, 0.65, coral));
                } else drySand = mix(drySand, stones, pebbly);
            }

            // Soil and roots round off the small crests. Bare, each of them would be a bright vein in
            // the grass under a low sun.
            n = normalize(mix(n, normalize(up - e2 * lieNear.x - n2 * lieNear.y), 0.8 * (1.0 - bareK) * (1.0 - sand)));

            // What people and plants have laid over it. `hid` is how much of the ground's own surface that covers.
            float hid = 0.0, across_ = footPx / max(dot(-normalize(vRel), up), 0.12);
            vec3 laidOn, earthSlope = vec3(0.0);
            groundCover(hereEn, lvl, across_, bareK, broad, e2, n2, color, n, hid, laidOn);
            natureFloor(hereEn, lvl, dist * R_METERS, footPx, across_, bareK, up, e2, n2, color, n, hid, laidOn);
            float underfoot = 1.0 - smoothstep(0.25, 1.2, place.foot);
            if (uRockOn > 0.5 && underfoot > 0.0 && max(laidOn.x, max(laidOn.y, laidOn.z)) > 0.01) {
                // Earth is grit and small stones, more of them where carts and feet have thrown them aside;
                // paving has the grain of its stone; what grows has the photograph of turf in its own colour.
                RockTexel s = rockAt(SAND, place);
                vec3 grain = s.shade, tilt = s.slope * (0.9 * laidOn.x + 0.30 * laidOn.z);
                if (laidOn.x > 0.01) {
                    RockTexel t = rockAt(PEBBLES, place);
                    float loose = clamp(0.34 + 0.8 * broad + 0.35 * grit, 0.0, 0.85);
                    float k = smoothstep(0.5 - blur, 0.5 + blur, loose + (2.6 * t.height - 0.5 * s.height) * 4.0 * loose * (1.0 - loose));
                    grain = mix(grain, t.shade, k);
                    tilt = mix(tilt, t.slope * laidOn.x, k);
                }
                color *= mix(vec3(1.0), grain, (laidOn.x + 0.40 * laidOn.z) * underfoot);
                if (laidOn.y > 0.01) {
                    RockTexel t = rockAt(TURF, place);
                    color *= mix(1.0, dot(t.shade, vec3(0.333)), 0.85 * laidOn.y * underfoot);
                    tilt += t.slope * (0.6 * laidOn.y);
                }
                earthSlope = rockToWorld(place, tilt) * underfoot;
            }

            float snow = (1.0 - smoothstep(iceTemp + 0.02 - stray, iceTemp + 0.10 + stray, temp))
                       * (1.0 - mix(smoothstep(0.35, 1.05, 0.7 * slope + 0.3 * slopeNear - 0.25 * broad), exp(-0.70 / max(slope, 1e-3)), portion))
                       * (1.0 - smoothstep(0.02, 0.25, fire.y));
            // Snow lies in the hollows of the rock and leaves its high points bare.
            snow = mix(smoothstep(0.36 - blur, 0.52 + blur,
                                  snow + (0.5 * dot(mix(turfSlope, rockSlope, bareK), up) - 1.8 * rockH) * 4.0 * snow * (1.0 - snow)), snow, portion);
            color = mix(color, vec3(0.94, 0.96, 0.99), snow);
            // The photographs' own relief, as far as it is still there to be seen.
            vec3 lumps = temp < iceTemp ? rockSlope : mix(mix(turfSlope, rockSlope, bareK) * (1.0 - hid) + earthSlope, sandSlope, elev < 0.0 ? sandy : buried);
            color = mix(color, mix(iceColor.rgb, rock, bareK), ice);
            bareK *= mix((1.0 - 0.8 * snow) * (1.0 - hid) * (1.0 - buried), 1.0, ice);

            // Far off, the mesh cuts corners at the foot of a cliff and stands out of the water where
            // the height field already says sea floor. The water pass leaves those pixels alone, so
            // they have to be drawn as the wet rock they look like, not as bottom, and all of that
            // rock's foot goes by the height it is drawn at. By the height field's, the corners show
            // up as a row of teeth.
            float proud = coast.y * smoothstep(-0.05, 0.10, drawnElev * unitM);
            float zFoot = mix(zM, drawnElev * unitM, max(elev < 0.0 ? proud : 0.0, coast.y * smoothstep(0.4, 1.5, footM)));
            if (temp >= iceTemp) {
                color = mix(color, drySand, buried);
                color *= 1.0 - 0.45 * coast.y * (1.0 - smoothstep(1.0, 9.0, zFoot));
            }

            // Farther out than the ground layer reaches, a river is a streak of colour.
            if (temp >= iceTemp && valley > 0.01 && (uGroundOn < 0.5 || lvl >= GROUND_LEVELS - 1))
                color = mix(color, riverTint.rgb * 0.8, 0.35 * valley);

            // ---- SwashSystem: the sheet on the sand, its foam, and the sand it wetted ----------
            // The sheet is shaded here, on the ground it covers, and not in the water pass: it is
            // centimetres deep and lies on a slope, while the water pass only knows sea level.
            float shoreDetail = shoreDetailAt(hereEn);
            Swash surf = NO_SWASH;
            vec3 look = normalize(vRel);
            // Metres from the eye along the ground, from vRel because hereEn has lost its millimetres.
            vec2 enM = vec2(dot(vRel, east), dot(vRel, north)) * 6371000.0;
            float across = dist * uPixelAngle * 6371000.0;
            Foot foot = footOf(enM, across, across / max(max(dot(-look, up), dot(-look, n)), 0.04));
            if (temp >= iceTemp && shoreDetail > 0.01 && coast.x > -14.0 && coast.x < uRunup * 3.0 + 12.0) {
                Shore sh = shoreAt(hereEn);
                if (proud >= 0.5) sh.dist = max(sh.dist, 0.1);
                // Past the waterline the foam floats, and the water pass draws it. Painted on the
                // bottom as well it showed twice, once through the water.
                float bared = max(smoothstep(-0.7, -0.3, coast.x), proud);
                surf = swashAt(enM, sh, zFoot, foot, breakerNear(shoreFoot(enM, sh), sh.dist, sh.rocky, 0.0), bared > 0.0);
                surf.foam *= shoreDetail * bared;
                // The sheet hands its shine over as fast as the water's own comes in with depth.
                float awash = shoreDetail * exp(min(zM, 0.0) / 0.12);
                surf.film *= awash;
                surf.sheen *= awash;
                surf.wet *= shoreDetail;
                surf.litter *= shoreDetail;
                surf.spray *= shoreDetail;
            }
            // Farther out the bottom is as wet as it is here. Left dry, it began with a hard pale edge
            // wherever the shelf is shallow enough to see it.
            else if (coast.x < 0.0) { surf.film = surf.wet = shoreDetail; surf.depth = 0.30; }
            if (oceanDebug == 1) {
                vec3 d = elev > 0.0 ? vec3(0.15, 0.55, 0.15) : vec3(0.12, 0.16, 0.30);
                d = mix(d, vec3(0.0, 0.0, 1.0), surf.wet * 0.6);
                fragColor = vec4(mix(d, vec3(1.0, 0.0, 0.0), surf.foam), 1.0);
                return;
            }

            // Seabed. The mesh continues below sea level (the water above it is translucent now),
            // and the biome palette stops applying down there -- no tundra on the sea floor. Sand
            // carries on from the beach and darkens into silt and rock with depth.
            if (elev < 0.0 && proud < 0.5) {
                vec3 bed = mix(mix(rock * 0.55, drySand, sandy), vec3(0.15, 0.19, 0.21),
                               smoothstep(2.0, 45.0, -zM));
                // The ground does not change at the water's edge. The sea floor takes over with depth.
                color = mix(color, bed, 0.92 * smoothstep(0.0, 1.5, -zM));
                // Light on the bottom has been down through the water, and red is what that costs.
                color *= exp(zM * vec3(0.26, 0.045, 0.065));

                // Ripples on the surface are lenses: they draw a net of light on a shallow bottom.
                // Two copies drifting apart, and only where they agree, so it dances instead of sliding.
                float lit = smoothstep(0.05, 0.6, -zM) * exp(zM / 2.6) * (1.0 - 0.7 * uStorm)
                          * smoothstep(0.0, 0.3, dot(up, sunWorld))
                          * (1.0 - smoothstep(0.25, 0.9, length(foot.along)));
                if (lit > 0.01) {
                    vec2 uv = FOAM_FINER * (enM / FOAM_TILE + uFoamPatOff);
                    vec2 gx = FOAM_FINER * foot.across / FOAM_TILE, gy = FOAM_FINER * foot.along / FOAM_TILE;
                    float c1 = textureGrad(foamPattern, uv + fract(uSeaTime * vec2(0.031, 0.019)), gx, gy).r;
                    float c2 = textureGrad(foamPattern, uv * 2.0 + fract(uSeaTime * vec2(-0.043, 0.027)), gx * 2.0, gy * 2.0).r;
                    float net = min(c1, c2);
                    color *= 1.0 + lit * (0.70 * net * net * net - 0.05);
                }
            }

            surf.wet = elev < 0.0 ? surf.wet * exp(coast.x / 3.0) : surf.wet;
            // What the weather has left on the ground. Snow lies where it can, and thins out raggedly.
            vec2 laid = elev > 0.0 ? laidAt(dirW) : vec2(0.0);
            float puddle = 0.0;
            if (laid.y > 0.0) {
                float hold = laid.y * 1.5 - 0.62 * smoothstep(0.45, 1.15, slopeNear) - 1.2 * smoothstep(0.05, 0.4, fire.y) - 0.8 * max(surf.wet, surf.film);
                laid.y = smoothstep(0.22, 0.52, hold + 0.45 * broad + 0.30 * grit);
                color = mix(color, vec3(0.915, 0.94, 0.975) * (1.0 + 0.05 * grit), laid.y);
                n = normalize(mix(n, up, 0.30 * laid.y));
            }
            if (laid.x > 0.0) {
                // Sand the sea has soaked gets no wetter, or the rain would end in a line at the water's edge.
                laid.x *= (1.0 - laid.y) * (1.0 - max(surf.wet, surf.film));
                color *= mix(vec3(1.0), vec3(0.68, 0.65, 0.63), laid.x);
                // Puddles gather where it is flat.
                float flatness = 1.0 - smoothstep(0.03, 0.13, length(g));
                if (flatness > 0.0 && footM < 3.0) {
                    vec2 pm = groundM(hereEn);
                    float hollow_ = gwave(pm / 3.7).x * 0.62 + gwave(pm / 1.3 + 9.0).x * 0.38;
                    puddle = smoothstep(0.62, 0.70, hollow_ + 0.10 * (laid.x - 1.0)) * flatness * laid.x * (1.0 - smoothstep(0.6, 2.5, footM));
                    color *= 1.0 - 0.35 * puddle;
                }
            }

            // Water fills the gaps between grains, so wet sand stops scattering and goes dark.
            // It is darkest once the water has gone: under a sheet, light still finds its way in. That
            // goes by the depth, which runs out at the edge; the sheet itself just stops there.
            color *= mix(vec3(1.0), mix(vec3(0.60, 0.55, 0.495), vec3(0.80, 0.755, 0.70), coral), surf.wet * (1.0 - 0.45 * surf.film * (1.0 - exp(-surf.depth / 0.05))));
            color = mix(color, vec3(0.20, 0.155, 0.11), 0.75 * surf.litter);
            color = mix(color, vec3(0.34, 0.52, 0.51), surf.film * (1.0 - exp(-surf.depth / 1.3)));

            // Snow and ice bury the relief of the ground, and water levels the sand.
            float relief = uRockRelief * (1.0 - max(surf.wet, surf.film) * mix(0.8, 0.25, pebbly)) * (1.0 - 0.85 * laid.y) * (1.0 - puddle)
                         * (temp < iceTemp ? bareK : max(bareK, 1.0 - snow));
            vec3 nLit = normalize(n - (lumps - n * dot(lumps, n)) * relief);

            // Shadow bias scaled to the sampling step and the local slope: over one texel the
            // height field can legitimately rise by slope*spacing, and a fixed 1 mm bias let that
            // count as an occluder. On near-flat wet sand at grazing incidence the result was
            // salt-and-pepper self-shadow acne along the whole waterline.
            float shBias = pyrSpacingOf(lvl) * (0.6 + 2.0 * length(g)) + 2e-7;
            float shadow = dist > 0.03 ? 1.0 : sunShadow(hereEn, altHit + shBias, up, lvl);
            shadow *= objectShadow(vRel * 6371000.0, up);
            float amb = ambientAt(up);
            // Skylight comes mostly from overhead and from the sun's side of the sky, so relief still
            // shows in the shade, only fainter.
            float skyward = clamp(1.0 + 0.85 * dot(nLit - n, normalize(up + 0.6 * sunWorld)), 0.45, 1.5);
            n = nLit;
            vec3 shade = daylit(amb * skyward, max(dot(n, sunWorld), 0.0) * shadow);

            if (pyrDebug == 1) {
                fragColor = vec4(lodColor(vLevel) * (0.35 + 0.65 * shade.g), 1.0);
                return;
            }

            // Sky bounce so shadowed slopes stay blue-grey instead of black; moons take over as
            // the directional light once the sun is down. The sky without its sun: bounce is a wide
            // average, and with the disc left in, every slope that happened to mirror it was
            // scribbled with white.
            vec3 view = normalize(vRel);
            // Rough ground returns the sky in its own colour. With a plain white bounce dark rock came
            // out frosted along every crest, and grass teal.
            vec3 bounce = min(1.7 * color, mix(1.0, 0.85, bareK));
            color = color * (shade + moonLight(n, up) + fireLight(vRel * 6371000.0, n, up))
                  + bounce * skyGlow(reflect(view, n)) * (0.16 * max(dot(n, up), 0.0));

            // Lava lights itself. A crust skins over it and cracks, and the light is in the cracks;
            // from too far off to see them it is an even dull red.
            if (fire.y > 0.01) {
                float cracks = 1.0 - smoothstep(0.02, 0.30, abs(bandNoise(sdM, uMatOct + 1, 3, footM)));
                float seen = 1.0 - smoothstep(4.0, 30.0, footM);
                float glow = fire.y * mix(0.42, 0.10 + 0.95 * cracks, seen);
                color = mix(color, vec3(0.06, 0.045, 0.045), fire.y * (1.0 - glow));
                color += vec3(1.35, 0.36, 0.05) * glow + vec3(0.6, 0.5, 0.2) * glow * glow * glow;
            }

            color *= 1.0 - caveDark;

            // A sheet of water mirrors the sky, and soaked sand still does for a moment after.
            float sheet = max(surf.film, surf.sheen);
            float gloss = max(sheet, max(puddle, 0.26 * laid.x));
            if (gloss > 0.01) {
                vec3 wn = mix(n, up, max(0.7 * (1.0 - coast.y), puddle));
                // Thin water shivers, on the sand it is just leaving too; left flat it is a pane of glass.
                float shiver = (1.0 - smoothstep(0.15, 0.8, length(foot.along) * 0.25)) * sheet;
                if (shiver > 0.01) {
                    vec4 r1 = noised(vec3(0.0), nCoord(2, NS_FINE, enM, uSeaTime * 1.1));
                    vec4 r2 = noised(vec3(0.0), nCoord(1, NS_RIPPLE, enM, uSeaTime * 0.7));
                    vec2 tilt = (r1.yz * 0.045 + r2.yz * 0.05) * shiver;
                    wn -= e2 * tilt.x + n2 * tilt.y;
                }
                if (puddle > 0.0) {
                    vec2 ring = dropRings(groundM(hereEn), uSeaTime, dist * uPixelAngle * 6371000.0 / max(dot(-view, up), 0.1)) * puddle;
                    wn -= e2 * ring.x + n2 * ring.y;
                }
                wn = normalize(wn);
                float fres = 0.03 + 0.80 * pow(1.0 - max(dot(-view, wn), 0.0), 5.0);
                vec3 mirrored = reflect(view, wn);
                mirrored -= up * min(dot(mirrored, up), 0.0) * 2.0;
                color = mix(color, skyGlow(mirrored), fres * gloss);
                color += vec3(1.0, 0.95, 0.85) * (pow(max(dot(mirrored, sunWorld), 0.0), 90.0) * 0.35 * gloss * shadow);
            }
            // Lit the same way the water pass lights its own, or the waterline shows as a seam: at the
            // foot of a rock foam floats, whatever way the rock under it faces.
            float white = max(surf.foam, surf.spray);
            if (white > 0.0) {
                float floats = 1.0 - smoothstep(0.2, 2.5, zFoot);
                float open_ = mix(0.24, 1.0, cloudSun(vRel * 6371000.0)) * (1.0 - caveDark);
                vec3 airy = foamLight(normalize(mix(n, up, floats)), up, amb, mix(shadow, open_, floats));
                color = mix(color, foamColour(surf.tone) * airy, surf.foam);
                color = mix(color, foamColour(1.0) * airy, surf.spray);
            }
            fragColor = vec4(mix(color, hazeColor(normalize(vRel)), fogOf(dist, alt0, altHit)), 1.0);
        }
        """;

    private const string PropVertexMain = """
        layout(location = 0) in vec3 aPos;     // model space, Y up, foot at the origin
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec2 aUv;      // scanned plants only; zero on the low-poly set
        layout(location = 3) in vec3 aColor;   // baked from the model's material
        layout(location = 4) in vec4 aPlace;   // xy = anchor-frame en (radians), z = size m, w = rotation
        layout(location = 5) in vec4 aLook;    // rgb = species tint

        uniform mat4  uViewProj;
        uniform float uPropRange;
        uniform float uModelHeight;            // this batch's model height, in model units

        out vec3  vColor;
        out vec3  vNormal;
        out vec2  vUv;
        out vec3  vRel;
        out vec3  vUp;
        out float vFade;

        void main() {
            vec2 en = aPlace.xy;

            // Ground height from the MESH, not from the height field. Taking it from the CPU
            // scatter would leave every trunk floating or buried by whatever the two evaluations
            // disagree about; taking it from the field with pyrElev has the same failure one level
            // down, because the terrain only ever evaluates the field AT its grid vertices and the
            // rasteriser draws the chord between them. At level 0 that chord spans one metre and
            // nobody can see it. At level 3 -- which is most of the 900 m prop range -- it spans
            // eight, and the chord cuts the corner off every rise, so a tree placed at the true
            // summit height stands in the air above the ground that was actually drawn.
            //
            // So reproduce the mesh's construction exactly: the ring that rasterises this point,
            // bilinear over that ring's vertex grid, and the same morph toward the coarser ring
            // over the same outer band. Whatever the terrain does, the trunk does with it.
            int lvl = pyrLodBase;
            while (lvl < pyrLodTop) {
                vec2 d = abs(en - pyrCentre[lvl]);
                if (max(d.x, d.y) <= pyrExtentOf(lvl)) break;
                lvl++;
            }
            vec2 ringPos = (en - pyrCentre[lvl]) / pyrExtentOf(lvl);
            float ringM = max(abs(ringPos.x), abs(ringPos.y));
            float morph = (lvl < pyrLodTop ? 1.0 : 0.0) * clamp((ringM - 0.8) / 0.2, 0.0, 1.0);

            float e = pyrMeshElev(en, lvl, pyrCentre[lvl]);
            if (morph > 0.0) e = mix(e, pyrMeshElev(en, lvl + 1, pyrCentre[lvl]), morph);
            float h = e * heightScale;

            float alt0 = cameraAltitude();
            vec3 sd = tangentToSphere(en - pyrAnchorOff);
            vec3 dir = camPos + sd;
            vec3 foot = sd + dir * h - camPos * alt0;   // trunk base, relative to the eye

            float dist = length(foot) * 6371000.0;
            vFade = 1.0 - smoothstep(uPropRange * 0.72, uPropRange, dist);
            // And out with altitude. Props are a near-camera feature: from a few hundred metres up
            // the draw radius is a disc of trees on an otherwise bare plain, which is a far worse
            // artifact than having no trees. Keeps the near/far split honest.
            vFade *= 1.0 - smoothstep(220.0, 550.0, eyeAlt * 6371000.0);
            // Nothing wild grows in fields, on roads or in rivers.
            if (uGroundOn > 0.5 && lvl < GROUND_LEVELS) {
                vec3 at = vec3(groundUv(en, lvl), float(lvl));
                if (textureLod(coverMap, at, 0.0).r > 0.0 || textureLod(wayMap, at, 0.0).r > 0.1 || textureLod(inlandMap, at, 0.0).r > -0.25)
                    vFade = 0.0;
            }

            if (uCaveCount > 0 && caveClear(foot)) vFade = 0.0;

            // Local frame: the model's Y becomes the planet's up, so trees stand along the radius
            // rather than all leaning whichever way the cube face happens to point.
            vec3 up = dir;
            vec3 e2 = normalize(east - up * dot(up, east));
            vec3 n2 = cross(up, e2);
            float ca = cos(aPlace.w), sa = sin(aPlace.w);
            vec3 mx = e2 * ca + n2 * sa;      // model +X after the yaw
            vec3 mz = -e2 * sa + n2 * ca;     // model +Z

            float scale = (aPlace.z / uModelHeight) / 6371000.0;   // metres -> radii
            vec3 offset = (mx * aPos.x + up * aPos.y + mz * aPos.z) * scale;

            // The scan's own textures carry the colour, so aLook is a neutral multiplier and all
            // that is left is a slight per-instance brightness, which stops a stand of one species
            // reading as the same tree stamped repeatedly.
            float vary = 0.90 + 0.20 * fract(sin(aPlace.w * 12.9898 + aPlace.x * 78.233) * 43758.5453);
            vColor = aColor * aLook.rgb * vary;
            vUv = aUv;
            vNormal = normalize(mx * aNormal.x + up * aNormal.y + mz * aNormal.z);
            vRel = foot + offset;
            vUp = up;
            gl_Position = vFade > 0.0 ? uViewProj * vec4(vRel, 1.0) : vec4(2.0, 2.0, 2.0, 1.0);
        }
        """;

    /// <summary>A tree as the sun sees it: only where the leaves are.</summary>
    private const string PropShadowMain = """

        in vec2 vUv;
        uniform sampler2D propAlbedo;
        uniform float uPropCutoff;
        void main() {
            if (uPropCutoff > 0.0 && texture(propAlbedo, vUv).a < uPropCutoff * 0.7) discard;
        }
        """;

    private const string PropFragmentMain = """
        out vec4 fragColor;

        in vec3  vColor;
        in vec3  vNormal;
        in vec2  vUv;
        in vec3  vRel;
        in vec3  vUp;
        in float vFade;

        uniform sampler2D propAlbedo;   // base colour, alpha = leaf-card coverage
        uniform sampler2D propNormal;   // tangent-space normal
        uniform sampler2D propArm;      // r = occlusion, g = roughness, b = metalness
        uniform float uPropTextured;    // 1 = shade from the maps, 0 = from vertex colour
        uniform float uPropCutoff;      // alpha below this is discarded; 0 = no cut-out

        void main() {
            // Dissolve rather than blend. Foliage has to write depth so trees occlude each other
            // and the terrain correctly, and sorting tens of thousands of instances per frame is
            // not on; a hashed cutout fades a tree out without ever needing a sorted pass.
            if (vFade < 0.999) {
                float h = fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453);
                if (h >= vFade) discard;
            }

            float dist = length(vRel);

            // Base colour: photographed where the model has a texture set, the model's own material
            // colour where it does not. uPropCutoff is 0 for the low-poly set, which is also how
            // the branch stays uniform across a whole draw call rather than per pixel.
            vec3 albedo = vColor;
            float occlusion = 1.0;
            float roughness = 0.75;
            vec3 tangentNormal = vec3(0.0, 0.0, 1.0);
            if (uPropTextured > 0.5) {
                vec4 sampled = texture(propAlbedo, vUv);
                // Alpha test BEFORE anything else: leaf cards are mostly empty, and the cheapest
                // fragment is the one that leaves immediately. Cut-out and textured are separate
                // questions -- a trunk is textured with no alpha at all -- and conflating them left
                // every trunk shaded from vertex colour, which is to say white.
                // Averaging a leaf with the gaps around it takes it under the cut-off, and a tree
                // seen from any distance loses its crown. The smaller the copy, the more is let by.
                if (uPropCutoff > 0.0) {
                    vec2 texels = vUv * vec2(textureSize(propAlbedo, 0));
                    float span = max(dot(dFdx(texels), dFdx(texels)), dot(dFdy(texels), dFdy(texels)));
                    if (sampled.a * (1.0 + 0.30 * max(0.0, 0.5 * log2(span))) < uPropCutoff) discard;
                }
                albedo = sampled.rgb * vColor;
                vec3 arm = texture(propArm, vUv).rgb;
                occlusion = arm.r;
                roughness = clamp(arm.g, 0.04, 1.0);
                tangentNormal = texture(propNormal, vUv).xyz * 2.0 - 1.0;
            }

            gl_FragDepth = depthOf(dist);

            vec3 n = normalize(vNormal);
            // Two-sided: leaf cards face both ways, and a backface lit as though it faced away
            // reads as a black hole in the canopy.
            vec3 view = normalize(vRel);
            bool backface = dot(n, view) > 0.0;
            if (backface) n = -n;

            // Tangent frame from screen-space derivatives rather than a stored TANGENT attribute.
            // Scanned plants rarely ship tangents and storing them would widen every vertex; this
            // reconstructs the frame from the UV gradient, which is exact enough for foliage.
            if (uPropTextured > 0.5) {
                vec3 dp1 = dFdx(vRel), dp2 = dFdy(vRel);
                vec2 du1 = dFdx(vUv), du2 = dFdy(vUv);
                float det = du1.x * du2.y - du2.x * du1.y;
                if (abs(det) > 1e-12) {
                    vec3 tangent = normalize((dp1 * du2.y - dp2 * du1.y) / det - n * dot(n, (dp1 * du2.y - dp2 * du1.y) / det));
                    vec3 bitangent = cross(n, tangent);
                    n = normalize(mat3(tangent, bitangent, n) * tangentNormal);
                    if (dot(n, view) > 0.0 != backface) n = -n;
                }
            }

            float lambert = max(dot(n, sunWorld), 0.0);
            lambert *= mix(0.35, 1.0, objectShadow(vRel * 6371000.0, vUp * 3.0));
            float amb = ambientAt(vUp) * occlusion;
            vec3 color = albedo * (daylit(amb, lambert) + moonLight(n, vUp));

            // Leaves are thin and translucent: lit from behind they glow rather than going black,
            // and that back-lit rim is most of what makes photographed foliage read as foliage.
            // Only textured models get it -- flat-shaded low-poly canopies have no thin parts.
            if (uPropTextured > 0.5) {
                float through = pow(max(dot(view, sunWorld), 0.0), 3.0) * (1.0 - lambert);
                color += albedo * vec3(0.55, 0.80, 0.35) * (through * 0.55 * (1.0 - amb));
            }

            // Sky bounce, so shaded sides pick up the same blue the terrain does.
            color += skyGlow(reflect(view, n)) * (0.14 * max(dot(n, vUp), 0.0)) * albedo;
            // A weak sun glint, tightened by the roughness map. Wet-looking leaves catch the light.
            float gloss = (1.0 - roughness) * (1.0 - roughness);
            color += vec3(1.0) * (pow(max(dot(reflect(-sunWorld, n), -view), 0.0), 16.0) * gloss * 0.25 * lambert);

            float alt0 = cameraAltitude();
            fragColor = vec4(mix(color, hazeColor(normalize(vRel)), fogOf(dist, alt0, 0.0)), 1.0);
        }
        """;

    // EXACT keeps the compiler from joining a multiplication and an addition into one step that rounds
    // once instead of twice. C# does not, and the noise hash hangs on the last bits.
    private const string Version = """
        #version 330 core
        #extension GL_ARB_gpu_shader5 : enable
        #ifdef GL_ARB_gpu_shader5
        #define EXACT precise
        #else
        #define EXACT
        #endif

        """;

    /// <summary>
    /// Everything the terrain surface is defined by: uniforms, noise, elevAt. The height pyramid's
    /// generator compiles this same text and supplies its own main(), so the cached height is by
    /// construction the identical function -- copies would drift, and drift would show up as
    /// terrain that changes shape when a level happens to regenerate.
    /// </summary>
    public static string CommonGlsl => Version + FrameGlsl + NoiseGlsl;

    private static string SkyFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + SkyMain;

    private static string TerrainVertexSource =>
        Version + FrameGlsl + PyramidGlsl + TerrainVertexMain;

    private static string TerrainDepthSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + CaveGlsl.Mouths + TerrainDepthMain;

    private static string TerrainFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + FoamGlsl + SunShadows.Glsl + GroundGlsl.Maps + GroundGlsl.Cover
        + NatureGlsl.Floor + CaveGlsl.Mouths + RockMaterial.Kinds + RockMaterial.Glsl + TerrainFragmentMain;

    private static string WaterFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + FoamGlsl + KitRenderer.LidGlsl + Vapour.LampGlsl + CaveGlsl.Mouths + IceGlsl.Source + WaterMain;

    private static string PropVertexSource =>
        Version + FrameGlsl + PyramidGlsl + GroundGlsl.Maps + CaveGlsl.Mouths + PropVertexMain;

    private static string PropFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + SunShadows.Glsl + PropFragmentMain;

    private static string FoamFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + OceanGlsl + FoamGlsl + FoamUpdateMain;

    // ---------------------------------------------------------------- rendering

    private void MaybeReloadShader()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastReloadCheck).TotalMilliseconds < 500) return;
        _lastReloadCheck = now;

        if (!File.Exists(OverridePath)) return;
        var stamp = File.GetLastWriteTimeUtc(OverridePath);
        if (stamp == _overrideStamp) return;
        _overrideStamp = stamp;

        try
        {
            uint fresh = BuildProgram(_gl, TerrainVertexSource, File.ReadAllText(OverridePath));
            _terrain?.Dispose();
            _terrain = new GlProgram(_gl, fresh);
            ShaderError = null;
        }
        catch (Exception ex)
        {
            ShaderError = ex.Message; // keep rendering with the previous program
        }
    }

    /// <summary>
    /// Draws one frame. <paramref name="resolutionScale"/> below 1 renders into a reduced
    /// offscreen buffer and stretches it to the window -- the interactive path uses 0.5 while
    /// dragging, which quarters the pixel work. <paramref name="timeSeconds"/> drives the wave
    /// animation; the test probe passes a fixed value so frames stay deterministic.
    /// </summary>
    public bool Render(Planet planet, RenderOptions options, int width, int height,
                       float resolutionScale = 1f, double timeSeconds = 0, double dtSeconds = 1.0 / 60.0)
    {
        MaybeReloadShader();
        if (_sky is null || _terrain is null || _water is null || _foam is null) return false;

        EnsureTextures(planet, options.RiverThreshold);
        _pyramid ??= new HeightPyramid(_gl, CommonGlsl);
        if (!_pyramid.Ready) return false;   // no cache, no mesh: fall back to the Skia surface view
        _mesh ??= new ClipmapMesh(_gl);

        int rw = Math.Max(1, (int)(width * Math.Clamp(resolutionScale, 0.05f, 1f)));
        int rh = Math.Max(1, (int)(height * Math.Clamp(resolutionScale, 0.05f, 1f)));

        PassCaves(planet, options);

        // Camera: identical maths to the Skia surface view.
        double lat = options.CameraLatitude * Math.PI / 180.0;
        double lon = options.CameraLongitude * Math.PI / 180.0;
        Vec3 position = Vec3.FromLatLon(lat, lon);
        Vec3.TangentFrame(position, out Vec3 east, out Vec3 north);

        double heading = options.HeadingDegrees * Math.PI / 180.0;
        // Straight down is allowed. The globe view looks at the planet dead-on, so the surface view
        // has to be able to reproduce that exactly or the automatic handover at the seam would
        // arrive five degrees off and read as a jolt.
        double pitch = Math.Clamp(options.PitchDegrees, -90, RenderOptions.MaxPitchDegrees) * Math.PI / 180.0;
        Vec3 forwardFlat = (north * Math.Cos(heading) + east * Math.Sin(heading)).Normalized();
        Vec3 forward = (forwardFlat * Math.Cos(pitch) + position * Math.Sin(pitch)).Normalized();

        // Screen-right comes from the heading rather than from forward x position. The cross product
        // vanishes at nadir -- exactly the pose the globe hands over in -- and its old fallback to
        // `east` silently threw the heading away, spinning the view as it crossed. This form is
        // heading-exact at every pitch. (NavTest checks it agrees with the cross product elsewhere.)
        Vec3 right = (east * Math.Cos(heading) - north * Math.Sin(heading)).Normalized();
        Vec3 up = right.Cross(forward).Normalized();

        // Camera roll: rotate the screen axes about the view direction (right-drag horizontally).
        double rollRad = Math.Clamp(options.SurfaceRollDegrees, -60, 60) * Math.PI / 180.0;
        if (Math.Abs(rollRad) > 1e-9)
        {
            Vec3 r0 = right, u0 = up;
            double cr = Math.Cos(rollRad), sr = Math.Sin(rollRad);
            right = (r0 * cr + u0 * sr).Normalized();
            up = (u0 * cr - r0 * sr).Normalized();
        }

        double fov = Math.Clamp(options.SurfaceFovDegrees, 20, 120) * Math.PI / 180.0;
        double tanHalf = Math.Tan(fov / 2);
        double aspect = (double)rw / rh;

        double meshFrequency = Math.Sqrt(planet.RegionCount) / 2.0;
        double detailFrequency = Math.Max(4.0, meshFrequency * options.DetailFrequencyScale);
        double relief = Math.Clamp(options.SurfaceRelief, 0.25, 8);
        double heightScale = HeightScale * relief;
        double eyeAlt = (Math.Max(2, options.EyeHeightMeters) + (_caves?.Lift ?? 0)) / PlanetRadiusMeters;
        // Angular size of a *display* pixel, deliberately not a render-target pixel. It picks the
        // finest clipmap level, so deriving it from the reduced buffer would coarsen the geometry
        // the instant a half-resolution frame was drawn -- reduced resolution would change the
        // landscape's shape, not just its sharpness, and moving would not match standing still.
        double pixAng = 2 * tanHalf / height;

        (int lodBase, int lodTop) = LevelRange(pixAng, eyeAlt, heightScale);
        LodBase = lodBase;
        LodTop = lodTop;

        ContinuousTerrain.ComputeAnchors(position, detailFrequency, planet.Options.Seed,
            out float[] anchorCell, out float[] anchorFrac, out float[] warpCell, out float[] warpFrac);

        Landforms.ComputeAnchors(position, planet.Options.Seed, out float[] macroCell, out float[] macroFrac);
        Landforms.ComputeDuneAnchors(position, planet.Options.Seed, out float[] duneCell, out float[] duneFrac);
        float[] octShape = Landforms.OctaveShape(detailFrequency);
        float[] octCarve = Landforms.OctaveCarve(detailFrequency);
        float[] octForm = Landforms.OctaveForm(detailFrequency);
        void LandformUniforms(Func<string, int> location)
        {
            _gl.Uniform3(location("macroCell"), (uint)Landforms.MacroCount, macroCell.AsSpan());
            _gl.Uniform3(location("macroFrac"), (uint)Landforms.MacroCount, macroFrac.AsSpan());
            _gl.Uniform3(location("duneCell"), (uint)Landforms.Dunes.Length, duneCell.AsSpan());
            _gl.Uniform3(location("duneFrac"), (uint)Landforms.Dunes.Length, duneFrac.AsSpan());
            _gl.Uniform4(location("octShape"), (uint)MaxOctaves, octShape.AsSpan());
            _gl.Uniform4(location("octCarve"), (uint)MaxOctaves, octCarve.AsSpan());
            _gl.Uniform4(location("octForm"), (uint)MaxOctaves, octForm.AsSpan());
            _gl.Uniform1(location("uCoastOct"), Landforms.CoastOctaves(detailFrequency));
            _gl.Uniform1(location("uMountains"), (float)Math.Max(0, options.MountainRelief));
            _gl.Uniform1(location("uCliffs"), (float)Math.Max(0, options.CliffRelief));
            _gl.Uniform1(location("uErosion"), (float)Math.Max(0, options.ErosionRelief));
            _gl.Uniform1(location("uLowlands"), (float)Math.Max(0, options.LowlandRelief));
        }

        // Refresh the cache before drawing. It renders with its own program into its own
        // framebuffer, so the main pipeline state is re-established afterwards.
        // Everything the generator bakes in, besides position. Without the options here the terrain
        // sliders changed nothing until the camera had walked far enough to replace each level.
        var shape = (options.DetailAmplitude, options.DetailRidged, detailFrequency, relief,
                     options.MountainRelief, options.CliffRelief, options.ErosionRelief, options.LowlandRelief);
        if (!ReferenceEquals(planet, _pyramidPlanet) || shape != _pyramidShape)
        {
            _pyramid.Invalidate();
            _pyramidPlanet = planet;
            _pyramidShape = shape;
        }
        _clock ??= new FrameClock(_gl) { On = WaitForGround };
        _clock.Mark("ground");
        _vapour ??= new Vapour(_gl);
        _kit ??= new KitRenderer(_gl) { Vapour = _vapour };
        _groundLayer ??= new GroundLayer(_gl, _kit);
        if (options.ShowWorkedLand && _groundLayer.Update(planet, options, position, eyeAlt * PlanetRadiusMeters, WaitForGround))
            _pyramid.Invalidate();
        if (options.ShowWorkedLand != _groundShown)
        {
            _groundShown = options.ShowWorkedLand;
            _pyramid.Invalidate();
        }
        _natureMap ??= new NatureMap(_gl, CommonGlsl);
        Action<uint> generatorUniforms = prog =>
        {
            int L(string n) => _gl.GetUniformLocation(prog, n);
            BindTerrainTextures(L);
            _gl.Uniform3(L("camPos"), (float)position.X, (float)position.Y, (float)position.Z);
            _gl.Uniform3(L("camLow"), LandmarkField.Split(position.X).Low, LandmarkField.Split(position.Y).Low,
                         LandmarkField.Split(position.Z).Low);
            _gl.Uniform3(L("east"), (float)east.X, (float)east.Y, (float)east.Z);
            _gl.Uniform3(L("north"), (float)north.X, (float)north.Y, (float)north.Z);
            _gl.Uniform1(L("detailFreq"), (float)detailFrequency);
            _gl.Uniform1(L("detailAmp"), (float)options.DetailAmplitude);
            _gl.Uniform1(L("ridged"), (float)Math.Clamp(options.DetailRidged, 0, 1));
            _gl.Uniform1(L("heightScale"), (float)heightScale);
            // Generation is never octave-capped by the quality tier: the band limit is the level's
            // own texel spacing (genLod), and a tier-dependent cache would mean the terrain changed
            // shape when the tier did.
            _gl.Uniform1(L("uOctCap"), GenerationOctaveCap);
            _gl.Uniform3(L("anchorCell"), (uint)MaxOctaves, anchorCell.AsSpan());
            _gl.Uniform3(L("anchorFrac"), (uint)MaxOctaves, anchorFrac.AsSpan());
            _gl.Uniform1(L("ampTab"), (uint)MaxOctaves, ContinuousTerrain.AmplitudeTable().AsSpan());
            _gl.Uniform3(L("warpCell"), warpCell[0], warpCell[1], warpCell[2]);
            _gl.Uniform3(L("warpFrac"), warpFrac[0], warpFrac[1], warpFrac[2]);
            LandformUniforms(L);
        };
        _pyramid.Update(position, east, north, detailFrequency, lodBase, lodTop, generatorUniforms, stamp: (level, centreE, centreN, offE, offN) =>
        {
            if (options.ShowWorkedLand)
                _groundLayer.Stamp(level, _pyramid.Texture, position, east, north, centreE, centreN, offE, offN, 9000.0 * relief);
            _natureMap.Stamp(level, _pyramid, options.ShowWorkedLand ? _groundLayer : null, position, planet.Options.TemperatureLapseRate, detailFrequency,
                             centreE, centreN, offE, offN, generatorUniforms);
        });

        SurveyCaves(planet, options, detailFrequency, 9000.0 * relief);
        if (CheckHeights) Parity ??= ParityCheck.Run(_pyramid, _groundLayer, planet, options, position, east, north, detailFrequency, 9000.0 * relief);

        // Ground under the camera, for the coordinate readout (and the same number the shader's
        // cameraAltitude() derives, so status bar and horizon agree).
        float groundElev = _pyramid.ReadHeight(lodBase, position, east, north);
        if (groundElev > -1e19f)
        {
            GroundMetersAboveSea = Math.Max(groundElev, 0) * 9000.0 * relief;
            GroundElevationField = groundElev;
            GroundOctaveCap = Math.Max(0, Math.Log2(0.5 / (HeightPyramid.SpacingOf(lodBase) * detailFrequency)));
        }

        EnsureFramebuffer(rw, rh);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)rw, (uint)rh);
        _gl.Disable(EnableCap.Blend);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthMask(true);
        _gl.ClearDepth(1.0);
        _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

        // The sun. In clock mode it is what it physically is -- a fixed direction in world space
        // that the planet rotates under, which is where day, night and the terminator seen from
        // orbit all come from. The slider mode keeps the old behaviour: a direction described in
        // the camera's local frame, pinned to the view.
        Vec3 sun;
        if (options.SunFromClock)
        {
            sun = options.SunWorldFromClock();
        }
        else
        {
            double az = options.SunAzimuth * Math.PI / 180.0;
            double sunAlt = options.SunAltitude * Math.PI / 180.0;
            sun = (east * (Math.Cos(sunAlt) * Math.Sin(az))
                 + north * (Math.Cos(sunAlt) * Math.Cos(az))
                 + position * Math.Sin(sunAlt)).Normalized();
        }

        // Moons: place each one relative to the sun, then reduce it to what the shader needs --
        // a direction, a disc size, and a light strength. The strength folds together the lit
        // fraction (its phase, from the sun/moon geometry), its albedo relative to the real
        // Moon's 0.12, and its apparent size squared (a moon twice as wide delivers 4x the light).
        // The 0.22 normalisation makes the default Earth-like moon light the night noticeably --
        // physically it would be ~1/400,000 of the sun, which would render as pure black.
        const double EarthMoonAngularRadius = 0.004518;
        int moonCount = Math.Min(options.Moons?.Count ?? 0, 4);
        var moonDirs = new float[12];
        var moonCols = new float[16];
        var moonDiscs = new float[8];
        var moonRefls = new float[4];
        for (int i = 0; i < moonCount; i++)
        {
            MoonOptions m = options.Moons![i];
            Vec3 dir = m.Direction(sun);
            double angR = m.AngularRadius;
            double litFraction = 0.5 * (1.0 - dir.Dot(sun));
            double size = angR / EarthMoonAngularRadius;
            double strength = Math.Clamp(0.22 * (m.Reflectivity / 0.12) * litFraction * size * size, 0, 0.6);

            moonDirs[i * 3] = (float)dir.X; moonDirs[i * 3 + 1] = (float)dir.Y; moonDirs[i * 3 + 2] = (float)dir.Z;
            moonCols[i * 4] = (float)Math.Clamp(m.ColorR, 0, 1);
            moonCols[i * 4 + 1] = (float)Math.Clamp(m.ColorG, 0, 1);
            moonCols[i * 4 + 2] = (float)Math.Clamp(m.ColorB, 0, 1);
            moonCols[i * 4 + 3] = (float)strength;
            moonDiscs[i * 2] = (float)Math.Cos(angR);
            moonDiscs[i * 2 + 1] = (float)Math.Sin(angR);
            moonRefls[i] = (float)Math.Clamp(m.Reflectivity / 0.12, 0.05, 3.0);
        }

        // ---- OceanWaveSystem: regenerate only when the sea's character actually changes ----
        double groundLevel = groundElev > -1e19f ? groundElev * 9000.0 * relief : 0;
        SeaState sea = AdvanceWeather(options, position, groundLevel, 9000.0 * relief, eyeAlt * PlanetRadiusMeters, timeSeconds, dtSeconds);
        var tuning = options.Ocean ?? new OceanTuning();
        if (_waveSystem is null || _waveSeed != planet.Options.Seed || _waveSignature != sea.Signature)
        {
            var fresh = OceanWaveSystem.Build(planet.Options.Seed, 0x0CEA, sea);
            // Rising wind changes the sea a little every frame: the waves that are there grow, they do not start over.
            Vec3 at = position - _pyramid.Anchor;
            _waveSystem = _waveSystem is { } was && _waveSeed == planet.Options.Seed && options.Weather is { Enabled: true, DrivesSea: true }
                ? fresh.Following(was, at.Dot(east) * PlanetRadiusMeters, at.Dot(north) * PlanetRadiusMeters, timeSeconds) : fresh;
            _waveSeed = planet.Options.Seed;
            _waveSignature = sea.Signature;
        }
        // Counted, not divided out: when the wind lengthens the swell, time over period would skip
        // through dozens of waves for every second that passes.
        double swashPeriod = Math.Clamp(sea.PrimarySwellPeriod * 0.75, 4.0, 14.0);
        double since = timeSeconds - _surfClock;
        bool goesOn = options.Weather is { Enabled: true, DrivesSea: true } && since is >= 0 and < 5;
        double surfBeat = _surfBeat = goesOn ? _surfBeat + since / swashPeriod : timeSeconds / swashPeriod;
        _surfClock = timeSeconds;

        var waveA = new float[OceanWaveSystem.MaxWaves * 4];
        var waveB = new float[OceanWaveSystem.MaxWaves * 4];
        var noiseOff = new float[3 * 2];
        var groupP = new float[OceanWaveSystem.MaxGroups * 4];
        var groupD = new float[OceanWaveSystem.MaxGroups * 2];
        _waveSystem.Pack(waveA, waveB, groupP, groupD);
        int waveCount = _waveSystem.Waves.Count;
        int groupCount = _waveSystem.Groups.Count;

        var pyrCentres = _pyramid.Centres();
        var pyrDelta = position - _pyramid.Anchor;
        float anchorOffE = (float)pyrDelta.Dot(east);
        float anchorOffN = (float)pyrDelta.Dot(north);

        // The ocean works in camera-relative metres for precision; these put the world back.
        // All of it is double precision here and reduced to a small remainder before it ever
        // reaches a float, which is the entire point.
        double originE = pyrDelta.Dot(east) * PlanetRadiusMeters;
        double originN = pyrDelta.Dot(north) * PlanetRadiusMeters;
        static double Wrap(double x, double m) => x - Math.Floor(x / m) * m;

        // Per-wave phase for the camera's own position: exact, so the wave field stays pinned to
        // the world while the shader only ever handles offsets from the camera.
        for (int i = 0; i < waveCount; i++)
        {
            var w = _waveSystem.Waves[i];
            double phi = w.WavenumberPerMetre * (w.DirEast * originE + w.DirNorth * originN);
            waveB[i * 4 + 2] = (float)(Wrap(w.Phase + phi, 2 * Math.PI));
        }

        // Per-scale noise lattice offsets. gnoiseV repeats every PERIOD cells, so reducing modulo
        // PERIOD names the identical point -- exact, and continuous as the camera moves.
        const double NoisePeriod = 1021.0;
        double[] noiseScales = { 0.06, 0.42, 0.9 };   // NS_* in OceanGlsl
        for (int i = 0; i < noiseScales.Length; i++)
        {
            noiseOff[i * 2] = (float)Wrap(originE * noiseScales[i], NoisePeriod);
            noiseOff[i * 2 + 1] = (float)Wrap(originN * noiseScales[i], NoisePeriod);
        }
        // The surf's noise is a texture that repeats every SwellCells cells.
        double[] surfScales = { 0.011, 0.085, 0.045 };   // SURF_SCALE in OceanGlsl
        var surfOff = new float[surfScales.Length * 2];
        for (int i = 0; i < surfScales.Length; i++)
        {
            surfOff[i * 2] = (float)Wrap(originE * surfScales[i], FoamPattern.SwellCells);
            surfOff[i * 2 + 1] = (float)Wrap(originN * surfScales[i], FoamPattern.SwellCells);
        }
        if (_texFoamPattern == 0)
        {
            _texFoamPattern = FoamPattern.Upload(_gl);
            _texSurfNoise = FoamPattern.UploadSwell(_gl);
        }

        // Fish cells are 4 m and their hash wraps every 4096 cells, so 16384 m is one whole
        // repeat: reducing by it keeps the school world-fixed with no jump.
        float fishOffE = (float)Wrap(originE, 4.0 * 4096.0);
        float fishOffN = (float)Wrap(originN, 4.0 * 4096.0);
        // The tier no longer touches the terrain's shape -- the cache defines that -- so all it can
        // trade now is shadow depth. Dropping octaves mid-stride used to swap the landscape for a
        // smoother one and swap it back on release; that lever is simply gone.
        int shadowSteps = options.Quality switch
        {
            RenderQuality.Fast => 0,
            RenderQuality.Balanced => 12,
            _ => 24
        };

        int glowing = 0;
        var glows = new float[Vapour.MostGlows * 4];
        void SharedUniforms(GlProgram p)
        {
            BindTerrainTextures(p.L);
            _gl.ActiveTexture(TextureUnit.Texture2);
            _gl.BindTexture(TextureTarget.Texture2D, _texLut);
            _gl.Uniform1(p.L("lut"), 2);
            _gl.ActiveTexture(TextureUnit.Texture4);
            _gl.BindTexture(TextureTarget.Texture2DArray, _pyramid.Texture);
            _gl.Uniform1(p.L("pyramid"), 4);
            _gl.ActiveTexture(TextureUnit.Texture8);
            _gl.BindTexture(TextureTarget.Texture2DArray, _pyramid.CoastTexture);
            _gl.Uniform1(p.L("coastMap"), 8);

            p.SetVec3("camPos", position);
            p.SetVec3("east", east);
            p.SetVec3("north", north);
            p.SetVec3("sunWorld", sun);
            p.SetFloat("heightScale", (float)heightScale);
            p.SetFloat("detailFreq", (float)detailFrequency);
            p.SetFloat("detailAmp", (float)options.DetailAmplitude);
            p.SetFloat("ridged", (float)Math.Clamp(options.DetailRidged, 0, 1));
            p.SetFloat("lapse", (float)planet.Options.TemperatureLapseRate);
            p.SetFloat("ambient", (float)Math.Pow(options.Ambient, 1.3));
            p.SetFloat("iceTemp", (float)Biomes.IceTemperature);
            p.SetFloat("eyeAlt", (float)eyeAlt);
            p.SetInt("uOctCap", MaxOctaves);
            p.SetInt("uShadowSteps", shadowSteps);
            p.SetInt("pyrDebug", options.ShowLodLevels ? 1 : 0);
            p.SetInt("oceanDebug", options.ShowOceanDebug ? 1 : 0);
            p.SetColor("deepColor", Palette.Of(Biome.DeepOcean));
            p.SetColor("shallowColor", Palette.Of(Biome.ShallowWater));
            p.SetColor("iceColor", Palette.Of(Biome.Ice));
            p.SetColor("beachColor", Palette.Of(Biome.Beach));
            p.SetColor("riverTint", Palette.Lerp(Palette.Of(Biome.ShallowWater), Palette.Of(Biome.Ocean), 0.35));

            p.SetInt("uFireCount", glowing);
            if (glowing > 0) _gl.Uniform4(p.L("uFireAt"), (uint)glowing, glows);
            p.SetInt("moonCount", moonCount);
            _gl.ActiveTexture(TextureUnit.Texture9);
            // Loaded here rather than in the constructor: the GL context is only current while a
            // frame is being drawn, and a texture uploaded outside it silently comes back black.
            // Reload if the texture has stopped being one. Belt and braces after a stray delete in
            // EnsureFramebuffer cost a long hunt: a dangling name samples black in total silence,
            // and one glIsTexture a frame is cheaper than that failure mode ever being possible.
            if (!_moonTried || (_texMoon != 0 && !_gl.IsTexture(_texMoon)))
            {
                _moonTried = true;
                _texMoon = LoadMoonTexture();
                _gl.ActiveTexture(TextureUnit.Texture9);
            }
            _gl.BindTexture(TextureTarget.Texture2D, _texMoon);
            p.SetInt("moonTex", 9);
            p.SetFloat("uMoonTexOn", _texMoon != 0 ? 1f : 0f);
            _gl.Uniform3(p.L("moonDir"), 4u, moonDirs.AsSpan());
            _gl.Uniform4(p.L("moonCol"), 4u, moonCols.AsSpan());
            _gl.Uniform2(p.L("moonDisc"), 4u, moonDiscs.AsSpan());
            _gl.Uniform1(p.L("moonRefl"), 4u, moonRefls.AsSpan());

            // ---- ocean: the wave field, its shoaling response and the foam field ----------
            p.SetFloat("uSeaTime", (float)timeSeconds);
            p.SetInt("uWaveCount", waveCount);
            p.SetInt("uGroupCount", groupCount);
            _gl.Uniform2(p.L("uNoiseOff"), 3u, noiseOff.AsSpan());
            _gl.Uniform2(p.L("uFishOff"), fishOffE, fishOffN);
            _gl.Uniform4(p.L("uWaveA"), (uint)OceanWaveSystem.MaxWaves, waveA.AsSpan());
            _gl.Uniform4(p.L("uWaveB"), (uint)OceanWaveSystem.MaxWaves, waveB.AsSpan());
            _gl.Uniform4(p.L("uGroupP"), (uint)OceanWaveSystem.MaxGroups, groupP.AsSpan());
            _gl.Uniform2(p.L("uGroupD"), (uint)OceanWaveSystem.MaxGroups, groupD.AsSpan());

            p.SetFloat("uShoalDeep", (float)tuning.DeepDepth);
            p.SetFloat("uShoalShallow", (float)tuning.ShallowDepth);
            p.SetFloat("uBreakDepth", (float)tuning.BreakingDepth);
            p.SetFloat("uWashDepth", (float)tuning.WashDepth);
            p.SetFloat("uShoalAmp", (float)tuning.ShoalingAmplitude);
            p.SetFloat("uShoalSteep", (float)tuning.ShoalingSteepness);
            p.SetFloat("uShoalPhase", (float)tuning.ShoalingPhase);
            p.SetFloat("uRefraction", (float)Math.Clamp(tuning.RefractionStrength, 0, 1));
            p.SetFloat("uWhitecapThreshold", (float)tuning.WhitecapThreshold);
            p.SetFloat("uWhitecapAmount", (float)Math.Max(0, sea.WhitecapAmount));
            p.SetFloat("uBreakThreshold", (float)tuning.BreakingThreshold);
            p.SetFloat("uBreakerStrength", (float)Math.Max(0, sea.BreakerStrength));
            p.SetFloat("uWashStrength", (float)Math.Max(0, sea.ShoreWashStrength));
            // Run-up follows the waves that drive it: a flat calm should barely wet the sand. It is
            // a height, and the beach's gradient turns it into metres of sand.
            double runupMeters = tuning.MaxRunupHeight * Math.Max(0, sea.ShoreWashStrength)
                               * Math.Clamp(sea.SignificantHeightMeters / 2.0, 0.5, 2.2) / Landforms.BeachSlope;
            p.SetFloat("uSwashPeriod", (float)swashPeriod);
            p.SetFloat("uSurfBeat", (float)surfBeat);
            // Waves reach the beach smaller than they were at sea: the biggest have already broken,
            // and what is left grows more slowly than the wind raises them. A flat calm still laps.
            double surfHeight = Math.Clamp(0.55 * Math.Pow(sea.SignificantHeightMeters, 0.81)
                                           * Math.Sqrt(Math.Max(0, sea.BreakerStrength)) * tuning.SurfHeight, 0.10, 2.4);
            p.SetFloat("uSurfHeight", (float)surfHeight);
            // Far enough out to watch them stand up before they break.
            p.SetFloat("uSurfOut", (float)Math.Clamp(28 + 62 * surfHeight, 30, 165));
            // Travel time over a slope s at sqrt(g * depth) is 2 * sqrt(x / (g * s)).
            p.SetFloat("uSurfPace", (float)(2.0 / Math.Sqrt(9.81 * Landforms.BeachSlope) / swashPeriod));
            // A bore lands with the speed its own height gives it, and sqrt(g * s * lead) is that speed.
            double landing = 1.9 + 1.05 * surfHeight;                                  // m/s
            p.SetFloat("uSurfLead", (float)(landing * landing / (9.81 * Landforms.BeachSlope)));
            // It can climb no further than that speed carries it before the drain has to start. A longer
            // run-up in the same time would need the water to jump forward as it lands. The other limit
            // keeps it on the graded part of the beach.
            p.SetFloat("uRunup", (float)Math.Clamp(runupMeters, 0.0, Math.Min(22.0, 0.46 * landing * swashPeriod)));
            p.SetFloat("uSurfFoam", (float)(Math.Clamp(0.30 + 0.75 * surfHeight, 0.35, 1.3)
                                            * (0.5 + 0.5 * Math.Clamp(sea.ShoreWashStrength, 0, 2)) * tuning.SurfFoam));
            _gl.ActiveTexture(TextureUnit.Texture15);
            _gl.BindTexture(TextureTarget.Texture2D, _texFoamPattern);
            p.SetInt("foamPattern", 15);
            _gl.ActiveTexture(TextureUnit.Texture14);
            _gl.BindTexture(TextureTarget.Texture2D, _texSurfNoise);
            p.SetInt("surfNoise", 14);
            _gl.Uniform2(p.L("uSurfOff"), (uint)surfScales.Length, surfOff.AsSpan());
            double sunE = sun.Dot(east), sunN = sun.Dot(north), sunFlat = Math.Max(Math.Sqrt(sunE * sunE + sunN * sunN), 0.2);
            _gl.Uniform2(p.L("uFoamSun"), (float)(sunE / sunFlat), (float)(sunN / sunFlat));
            _gl.Uniform2(p.L("uFoamPatOff"), (float)Wrap(originE / FoamPattern.TileMetres, 1.0),
                                             (float)Wrap(originN / FoamPattern.TileMetres, 1.0));
            p.SetFloat("uSwellTop", (float)(0.9 * sea.SignificantHeightMeters));
            p.SetFloat("uStorm", (float)Math.Clamp(sea.StormStrength, 0, 1));
            double from = sea.WindDirectionDegrees * Math.PI / 180;
            _gl.Uniform2(p.L("uWindEn"), (float)Math.Sin(from), (float)Math.Cos(from));
            // Slope of all the small waves a wind raises, after Cox and Munk.
            p.SetFloat("uChop", (float)Math.Sqrt(0.003 + 0.00512 * sea.WindSpeed));
            p.SetFloat("uFoamLife", (float)(tuning.FoamLifetime * Math.Max(0.05, sea.FoamPersistence)));
            p.SetFloat("uWetDry", (float)tuning.WetSandDryTime);

            _gl.ActiveTexture(TextureUnit.Texture6);
            _gl.BindTexture(TextureTarget.Texture2D, _foamField?.ReadTexture ?? 0);
            p.SetInt("foamTex", 6);
            _gl.Uniform2(p.L("uFoamCentre"), (float)(_foamField?.CentreEast ?? 0),
                                             (float)(_foamField?.CentreNorth ?? 0));
            p.SetFloat("uFoamExtent", (float)OceanFoamField.ExtentRadians);
            p.SetFloat("uFoamOn", _foamField is { Primed: true } ? 1f : 0f);

            _gl.Uniform2(p.L("pyrCentre"), (uint)HeightPyramid.Levels, pyrCentres.AsSpan());
            _gl.Uniform2(p.L("pyrAnchorOff"), anchorOffE, anchorOffN);
            p.SetFloat("pyrExtent0", (float)HeightPyramid.ExtentOf(0));
            p.SetInt("pyrLodBase", lodBase);
            p.SetInt("pyrLodTop", lodTop);
            WeatherUniforms(p, groundLevel, eyeAlt * PlanetRadiusMeters);
            GroundUniforms(p, options.ShowWorkedLand, position, east, north);
            CaveMouths(p, east, north, position);

            _gl.Uniform3(p.L("anchorCell"), (uint)MaxOctaves, anchorCell.AsSpan());
            _gl.Uniform3(p.L("anchorFrac"), (uint)MaxOctaves, anchorFrac.AsSpan());
            _gl.Uniform1(p.L("ampTab"), (uint)MaxOctaves, ContinuousTerrain.AmplitudeTable().AsSpan());
            _gl.Uniform3(p.L("warpCell"), warpCell[0], warpCell[1], warpCell[2]);
            _gl.Uniform3(p.L("warpFrac"), warpFrac[0], warpFrac[1], warpFrac[2]);
            LandformUniforms(p.L);
        }

        _clock.Mark("foam");
        // ---- OceanFoamSystem: step the sea's memory before anything reads it --------------
        _foamField ??= new OceanFoamField(_gl);
        bool foamCarry = _foamField.BeginUpdate(position, _pyramid.Anchor, east, north, _pyramid.AnchorMoved);
        _foam.Use();
        SharedUniforms(_foam);
        _gl.Uniform2(_foam.L("uFoamPrevCentre"), (float)_foamField.PrevCentreEast,
                                                 (float)_foamField.PrevCentreNorth);
        _foam.SetFloat("uFoamRes", OceanFoamField.Res);
        _foam.SetFloat("uDt", (float)Math.Clamp(dtSeconds, 0.0, 0.1));
        _foam.SetFloat("uFoamCarry", foamCarry ? 1f : 0f);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _foamField.Swap();
        _clock.Mark("sky maps");
        DrawSkyMaps(SharedUniforms, options, position, east, north, Math.Max(groundLevel, 0) + eyeAlt * PlanetRadiusMeters);
        // Those draw at their own resolution into their own targets; put the frame back.
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)rw, (uint)rh);
        _gl.Enable(EnableCap.DepthTest);

        void FullscreenUniforms(GlProgram p)
        {
            p.SetVec2("screen", rw, rh);
            p.SetVec3("camFwd", forward);
            p.SetVec3("camRight", right);
            p.SetVec3("camUp", up);
            p.SetFloat("tanHalfFov", (float)tanHalf);
        }

        // ---- what stands on the ground: find it, then see where the sun does not reach ----
        float[] viewProjection = ViewProjection(right, up, forward, tanHalf, aspect);
        double eyeLevel = Math.Max(groundElev > -1e19f ? groundElev : 0, 0) * 9000.0 * relief + eyeAlt * PlanetRadiusMeters;
        if (_caves is { } caves)
        {
            if (caves.Inside != null) eyeLevel = caves.EyeLevel;
            caves.Stood(eyeLevel);
            caves.Begin(position, eyeLevel);
        }
        _view = (position, eyeLevel, forward, right * (tanHalf * aspect), up * tanHalf);
        bool kitShown = options.ShowWorkedLand && _groundLayer.Scene is not null && _kitProgram is not null;
        PersonRenderer people = PeopleBegin(position, eyeLevel, forward, right, up, tanHalf, aspect, pixAng);
        if (kitShown)
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            var now = Core.Society.WorldTime.Of(options.ClockDay, options.ClockHours, options.ClockSpeed);
            double hour = Core.Society.WorldTime.HourOf(now.Local(position));
            double chill = _weatherMap?.Chill(position, options.Season, hour is < 7 or > 19) ?? 0;
            // Twice at most: once to find which models are missing, once with them made.
            for (int pass = 0; pass < 3; pass++)
            {
                _kit.Begin(position, eyeLevel, forward, right, up, tanHalf, aspect, pixAng);
                (_vapour!.WindDirection, _vapour.WindSpeed) = (sea.WindDirectionDegrees, sea.WindSpeed);
                _vapour.Begin(position, eyeLevel, pixAng);
                _vapour.Dark = 1 - Core.Landscape.Geo.Smooth(-0.13, 0.08, sun.Dot(position));
                PeopleBegin(position, eyeLevel, forward, right, up, tanHalf, aspect, pixAng);
                _groundLayer.Scene!.Queue(_kit, timeSeconds, now, chill);
                _groundLayer.Traffic!.Queue(_kit, timeSeconds, sun, options.ShowTraffic);
                if (options.ShowTraffic)
                    _groundLayer.People!.Queue(_kit, people, timeSeconds, position, forward, eyeAlt * PlanetRadiusMeters, Math.Cos(Math.Atan(tanHalf * Math.Sqrt(1 + aspect * aspect)) + 0.1), now, WaitForGround);
                if (!_kit.End(WaitForGround)) break;
            }
            foreach (var light in _groundLayer.FarLights)
                _vapour!.Beacon(light.At * (Core.Landscape.Geo.Radius + light.Level + Core.Landscape.Seamarks.FireHeight), (light.Seed & 1023) / 1024f);
            glowing = _vapour!.Glows(glows, timeSeconds);
            _queueMs = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        }
        // ---- the people close by ----
        Parade(people, position, forwardFlat, eyeLevel - eyeAlt * PlanetRadiusMeters, timeSeconds);
        people.End();
        // ---- trees, bushes, stones ----
        if (options.ShowProps)
        {
            _nature ??= new NatureRenderer(_gl);
            _nature.Prepare(WaitForGround);
        }
        if (options.ShowProps && _groundLayer is { Land: { } land, Worked: { } worked })
        {
            _nature!.Update(land, ((SurfaceGround)land.Ground).Surface, worked, position, eyeLevel, eyeAlt * PlanetRadiusMeters,
                           forward, right, up, tanHalf, aspect, forwardFlat, sun, WaitForGround);
        }
        bool plantsShown = options.ShowProps && _nature is { Ready: true };
        void DrawPlants(GlProgram models, GlProgram pictures, float[] matrix, int cascade)
        {
            foreach (GlProgram p in new[] { models, pictures })
            {
                // Only the nearest shadow map is fine enough for models.
                if (p == models && cascade > 0) continue;
                p.Use();
                SharedUniforms(p);
                _shadows!.Bind(p.L, 24);
                _gl.UniformMatrix4(p.L("uViewProj"), 1, false, matrix.AsSpan());
                if (p == models) _nature!.DrawModels(p.L, cascade == 0);
                else _nature!.DrawPictures(p.L, cascade, pixAng, forwardFlat, sun);
            }
        }
        _clock.Mark("shadows");
        _shadows ??= new SunShadows(_gl);
        _shadows.Render(sun, position, eyeLevel, eyeAlt * PlanetRadiusMeters, forwardFlat, eyeAlt * PlanetRadiusMeters < 3000, (cascade, matrix) =>
        {
            if (kitShown)
            {
                _kitShadow!.Use();
                SharedUniforms(_kitShadow);
                _kitShadow.SetFloat("uEyeLevel", (float)eyeLevel);
                _kitShadow.SetInt("kitCorners", KitRenderer.CornerUnit);
                _gl.UniformMatrix4(_kitShadow.L("uViewProj"), 1, false, matrix.AsSpan());
                _kit.Draw();
            }
            if (cascade == 0) DrawPeople(SharedUniforms, matrix, shadow: true);
            if (plantsShown) DrawPlants(_propShadow!, _farPlantShadow!, matrix, cascade);
            if (options.ShowCaves) DrawCaves(SharedUniforms, position, options, matrix, detailFrequency, pixAng, shadow: true);
        });
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)rw, (uint)rh);

        _clock.Mark("sky");
        // ---- sky: colour only, the cleared depth (1.0) stays ----
        _gl.DepthFunc(DepthFunction.Always);
        _gl.DepthMask(false);
        _sky.Use();
        SharedUniforms(_sky);
        FullscreenUniforms(_sky);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        _clock.Mark("terrain");
        // ---- the clipmap, finest ring first -- land, and the seabed under the water ----
        _gl.DepthFunc(DepthFunction.Less);
        _gl.DepthMask(true);
        // A slope that faces away is hidden behind the near side of its own ridge.
        _gl.Enable(EnableCap.CullFace);

        // Depth first, into the copy that the water reads later. It holds nothing of use until then:
        // the finished depth is blitted over it once the land and the plants are drawn.
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _copyFbo);
        _gl.Clear((uint)ClearBufferMask.DepthBufferBit);
        _terrainDepth!.Use();
        SharedUniforms(_terrainDepth);
        DrawRings(_terrainDepth);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);

        _terrain.Use();
        SharedUniforms(_terrain);
        _gl.ActiveTexture(TextureUnit.Texture5);
        _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
        _terrain.SetInt("depthTex", 5);
        _terrain.SetInt("uMacroLevel", HeightPyramid.LevelForSpacing(128.0 / PlanetRadiusMeters));
        _terrain.SetInt("uMatOct", Landforms.OctaveForCell(detailFrequency, 420));
        _terrain.SetFloat("uPixelAngle", (float)pixAng);
        _shadows.Bind(_terrain.L, 24);
        _natureMap.Bind(_terrain.L, NatureRenderer.MapUnit, options.ShowProps);
        _terrain.SetVec2("uCanopy", NatureRenderer.Canopy.From, NatureRenderer.Canopy.To);
        BindRock(_terrain, position, options);
        DrawRings(_terrain);
        _gl.Disable(EnableCap.CullFace);

        void DrawRings(GlProgram p)
        {
            _gl.UniformMatrix4(p.L("uViewProj"), 1, false,
                               ViewProjection(right, up, forward, tanHalf, aspect).AsSpan());
            for (int level = lodBase; level <= lodTop; level++)
            {
                p.SetInt("uLevel", level);
                float dE = 0, dN = 0;
                if (level > lodBase)
                {
                    dE = pyrCentres[(level - 1) * 2] - pyrCentres[level * 2];
                    dN = pyrCentres[(level - 1) * 2 + 1] - pyrCentres[level * 2 + 1];
                }
                _gl.Uniform2(p.L("uInnerDelta"), dE, dN);
                p.SetFloat("uMorph", level < lodTop ? 1f : 0f);
                _mesh.Draw(solid: level == lodBase);
            }
        }

        _clock.Mark("caves");
        if (options.ShowCaves) DrawCaves(SharedUniforms, position, options, viewProjection, detailFrequency, pixAng, shadow: false);

        _clock.Mark("buildings");
        // ---- buildings, bridges, hedges ----
        if (kitShown)
        {
            _kitProgram!.Use();
            SharedUniforms(_kitProgram);
            _kitProgram.SetFloat("uEyeLevel", (float)eyeLevel);
            _kitProgram.SetInt("kitCorners", KitRenderer.CornerUnit);
            _gl.UniformMatrix4(_kitProgram.L("uViewProj"), 1, false, viewProjection.AsSpan());
            _kit.BindMaterials(_kitProgram.L, 22);
            _kitProgram.SetFloat("uFlicker", Flicker(timeSeconds));
            _shadows.Bind(_kitProgram.L, 24);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);
            _kit.Draw();
            _gl.Disable(EnableCap.CullFace);
        }

        _clock.Mark("people");
        DrawPeople(SharedUniforms, viewProjection, shadow: false);

        _clock.Mark("plants");
        // ---- everything that grows, and loose stones ----
        PropsDrawn = 0;
        if (plantsShown)
        {
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Less);
            _gl.DepthMask(true);
            NatureRenderer.DepthPerVertex(_gl, true);
            DrawPlants(_props!, _farPlants!, viewProjection, -1);
            NatureRenderer.DepthPerVertex(_gl, false);
            PropsDrawn = _nature!.Drawn;
        }

        // ---- the lids of open hulls, for every pass that draws water ----
        bool lids = kitShown && _kit.HasLids;
        if (lids)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _lidFbo);
            ReadOnlySpan<float> beyond = [1e9f, 0, 0, 0];
            _gl.ClearBuffer(BufferKind.Color, 0, beyond);
            _gl.Disable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendEquation(BlendEquationModeEXT.Min);
            _kitLids!.Use();
            SharedUniforms(_kitLids);
            _kitLids.SetFloat("uEyeLevel", (float)eyeLevel);
            _kitLids.SetInt("kitCorners", KitRenderer.CornerUnit);
            _gl.UniformMatrix4(_kitLids.L("uViewProj"), 1, false, viewProjection.AsSpan());
            _kit.DrawLids();
            _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.DepthTest);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.ActiveTexture(TextureUnit.Texture0 + KitRenderer.LidUnit);
            _gl.BindTexture(TextureTarget.Texture2D, _lidTex);
        }
        void BindLids(GlProgram to)
        {
            to.SetInt("lidTex", KitRenderer.LidUnit);
            to.SetInt("uLids", lids ? 1 : 0);
        }

        _clock.Mark("rivers");
        // ---- rivers and lakes: the same mesh once more, at the level of the water ----
        if (options.ShowWorkedLand && _groundLayer.Ready && _inland is not null)
        {
            _inland.Use();
            SharedUniforms(_inland);
            BindLids(_inland);
            _inland.SetFloat("uPixelAngle", (float)pixAng);
            _natureMap.Bind(_inland.L, NatureRenderer.MapUnit, options.ShowProps);
            _gl.UniformMatrix4(_inland.L("uViewProj"), 1, false, viewProjection.AsSpan());
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            for (int level = lodBase; level <= Math.Min(lodTop, GroundLayer.Levels - 1); level++)
            {
                bool inner = level > lodBase;
                _inland.SetInt("uLevel", level);
                _gl.Uniform2(_inland.L("uInnerDelta"), inner ? pyrCentres[(level - 1) * 2] - pyrCentres[level * 2] : 0,
                             inner ? pyrCentres[(level - 1) * 2 + 1] - pyrCentres[level * 2 + 1] : 0);
                _inland.SetFloat("uMorph", level < lodTop ? 1f : 0f);
                _mesh.Draw(solid: !inner);
            }
            _gl.Disable(EnableCap.Blend);
        }

        _clock.Mark("cave water");
        if (options.ShowCaves) DrawCaveWater(SharedUniforms, viewProjection, detailFrequency, pixAng);

        _clock.Mark("sea");
        // ---- water: translucent, over everything, reading the scene depth ----
        // The depth is snapshotted first: a shader may not sample the depth buffer of the
        // framebuffer it is drawing into.
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _fbo);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _copyFbo);
        _gl.BlitFramebuffer(0, 0, rw, rh, 0, 0, rw, rh,
                            ClearBufferMask.DepthBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);

        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        _gl.DepthFunc(DepthFunction.Always);   // the shader does its own test against the snapshot
        _water.Use();
        SharedUniforms(_water);
        FullscreenUniforms(_water);
        BindLids(_water);
        Span<float> lamps = stackalloc float[Vapour.MostLamps * 3];
        int burning = kitShown ? _vapour!.Lamps(lamps) : 0;
        _water.SetInt("uLamps", burning);
        if (burning > 0) _gl.Uniform3(_water.L("uLamp"), (uint)burning, lamps);
        _water.SetFloat("uFlicker", Flicker(timeSeconds));
        _gl.ActiveTexture(TextureUnit.Texture5);
        _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
        _water.SetInt("depthTex", 5);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        // ---- smoke, plumes and wakes, over land and water alike ----
        _clock.Mark("vapour");
        if (kitShown)
        {
            if (_groundLayer.Land is { } settled) _vapour!.Volcanoes(LandmarkField.For(planet).Marks, at => settled.Ground.At(at, 60).HeightMeters);
            _vapourProgram!.Use();
            SharedUniforms(_vapourProgram);
            BindLids(_vapourProgram);
            _vapourProgram.SetFloat("uEyeLevel", (float)eyeLevel);
            // Float seconds run out of digits after a day; no puff lives past the hour this is cut at.
            _vapourProgram.SetFloat("uClock", (float)(timeSeconds % 87_780));
            _vapourProgram.SetInt("depthTex", 5);
            _gl.UniformMatrix4(_vapourProgram.L("uViewProj"), 1, false, viewProjection.AsSpan());
            _gl.ActiveTexture(TextureUnit.Texture5);
            _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
            _vapour!.Draw();
        }
        // ---- lightning, clouds, rain and snow ----
        DrawWeather(SharedUniforms, FullscreenUniforms, matrix =>
        {
            if (kitShown)
            {
                _kitShadow!.Use();
                SharedUniforms(_kitShadow);
                _kitShadow.SetFloat("uEyeLevel", (float)eyeLevel);
                _kitShadow.SetInt("kitCorners", KitRenderer.CornerUnit);
                _gl.UniformMatrix4(_kitShadow.L("uViewProj"), 1, false, matrix.AsSpan());
                _kit.Draw();
            }
            if (options.ShowCaves) DrawCaves(SharedUniforms, position, options, matrix, detailFrequency, pixAng, shadow: true);
        }, options, position, east, north, forward, viewProjection, eyeLevel, eyeAlt * PlanetRadiusMeters, pixAng, rw, rh);
        _gl.Disable(EnableCap.Blend);
        _gl.DepthMask(true);

        // ---- present ----
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _fbo);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        _gl.BlitFramebuffer(0, 0, rw, rh, 0, 0, width, height,
                            ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Linear);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.Disable(EnableCap.DepthTest);
        _gl.BindVertexArray(0);
        _clock.EndFrame();
        return true;
    }

    private bool _groundShown = true;

    /// <summary>
    /// The ground maps, and a place to measure from that does not move with the camera. Rows of
    /// wheat hung on the camera's own coordinates would slide along as it flew.
    /// </summary>
    private void GroundUniforms(GlProgram p, bool shown, Vec3 position, Vec3 east, Vec3 north)
    {
        if (_groundLayer is null) return;
        void Map(TextureUnit unit, uint texture, string name)
        {
            _gl.ActiveTexture(unit);
            _gl.BindTexture(TextureTarget.Texture2DArray, texture);
            p.SetInt(name, unit - TextureUnit.Texture0);
        }
        Map(TextureUnit.Texture19, _groundLayer.CoverTexture, "coverMap");
        Map(TextureUnit.Texture20, _groundLayer.WayTexture, "wayMap");
        Map(TextureUnit.Texture21, _groundLayer.InlandTexture, "inlandMap");
        p.SetFloat("uGroundOn", shown && _groundLayer.Ready ? 1f : 0f);

        double lat = Math.Asin(Math.Clamp(position.Z, -1, 1)), lon = Math.Atan2(position.Y, position.X);
        const double Step = Math.PI / 360;
        Vec3 stake = Vec3.FromLatLon(Math.Round(lat / Step) * Step, Math.Round(lon / Step) * Step);
        var frame = new Core.Landscape.LocalFrame(stake);
        Vec3.TangentFrame(stake, out Vec3 e, out Vec3 n);
        var (x, y) = frame.ToLocal(position);
        _gl.Uniform2(p.L("uGroundOff"), (float)x, (float)y);
        _gl.Uniform4(p.L("uGroundRot"), (float)east.Dot(e), (float)east.Dot(n), (float)north.Dot(e), (float)north.Dot(n));
    }

    /// <summary>
    /// Which clipmap levels are worth drawing.
    ///
    /// The finest is the first whose vertices are at least a pixel apart at the nearest ground the
    /// level covers, which near the ground is level 0 and from 50 km up is level 7 -- so standing
    /// still costs half-metre geometry underfoot and flying costs none of it. The coarsest is the
    /// first that reaches past the horizon for a mountain at maximum elevation; anything beyond
    /// that is occluded by the planet, and the sea sphere's depth is what proves it.
    /// </summary>
    private static (int Base, int Top) LevelRange(double pixAng, double eyeAlt, double heightScale)
    {
        double wantExtent = pixAng * eyeAlt * (ClipmapMesh.Grid / 2.0);
        int lodBase = 0;
        while (lodBase < HeightPyramid.Levels - 4 && HeightPyramid.ExtentOf(lodBase) < wantExtent) lodBase++;

        double hMax = heightScale * 1.2;
        double horizon = Math.Acos(1.0 / (1.0 + eyeAlt + hMax)) + Math.Acos(1.0 / (1.0 + hMax));
        int lodTop = lodBase + 1;
        while (lodTop < HeightPyramid.Levels - 1 && HeightPyramid.ExtentOf(lodTop) < horizon) lodTop++;
        return (lodBase, lodTop);
    }

    /// <summary>
    /// View and projection in one matrix, applied to eye-relative positions (so the view part is
    /// pure rotation -- there is no world origin to lose precision against).
    ///
    /// The depth row is deliberately degenerate: z_clip = w - 2*near makes the far plane
    /// unreachable, so nothing is ever clipped for being distant, and depth itself comes from the
    /// logarithmic encoding in the fragment shaders. A conventional near/far pair cannot span
    /// 5 cm to 4 planet radii without either clipping the near field or quantising everything else
    /// into the last few depth values.
    /// </summary>
    private static float[] ViewProjection(Vec3 right, Vec3 up, Vec3 forward, double tanHalf, double aspect)
    {
        double sx = 1.0 / (aspect * tanHalf);
        double sy = 1.0 / tanHalf;
        return new[]
        {
            (float)(right.X * sx), (float)(up.X * sy), (float)forward.X, (float)forward.X,
            (float)(right.Y * sx), (float)(up.Y * sy), (float)forward.Y, (float)forward.Y,
            (float)(right.Z * sx), (float)(up.Z * sy), (float)forward.Z, (float)forward.Z,
            0f,                    0f,                (float)(-2.0 * NearPlane), 0f
        };
    }

    /// <summary>
    /// The lunar albedo map (NASA, public domain -- see assets/nasa-moon/README.md). Loaded once
    /// per renderer rather than with the planet textures, because it does not change when the
    /// world regenerates.
    ///
    /// The upload is READ BACK and checked before it is trusted. The disc multiplies its brightness
    /// by this map, so a texture that arrives black does not degrade the moon -- it deletes it, and
    /// a moon that silently stops existing is far worse than one without surface detail. The upload
    /// has already failed two different ways (uploaded off-frame against a context that was not
    /// current; decoded 8bpp and read four bytes per texel), both of them silent, so the guard is
    /// against the class rather than against those two. Failing here means <c>uMoonTexOn</c> stays
    /// 0 and the shader draws exactly the flat disc it drew before there was a texture at all.
    /// </summary>
    private uint LoadMoonTexture()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "assets", "nasa-moon", "moon_color_1k.png");
            if (!File.Exists(path)) continue;
            try
            {
                using var decoded = SKBitmap.Decode(path);
                if (decoded is null) return 0;

                // Redraw into an explicit RGBA8888 surface rather than uploading the decoded
                // bitmap directly. A decoder is free to hand back whatever layout suits the file
                // -- greyscale PNGs like this one come back 8 bits per pixel -- and UploadTexture
                // reads four bytes per texel, so the raw buffer uploads as garbage (it read black).
                // Everything else the renderer uploads is baked in-process and already RGBA.
                using var bitmap = new SKBitmap(new SKImageInfo(
                    decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
                using (var canvas = new SKCanvas(bitmap))
                    canvas.DrawBitmap(decoded, 0, 0);

                uint tex = UploadTexture(bitmap);
                // Wrap in longitude, or the far-side seam clamps into a stripe down the limb.
                _gl.BindTexture(TextureTarget.Texture2D, tex);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);

                if (TextureIsBlank(tex, bitmap.Width, bitmap.Height))
                {
                    _gl.DeleteTexture(tex);
                    MoonTextureNote = "uploaded blank";
                    return 0;
                }
                MoonTextureNote = null;
                return tex;
            }
            catch (Exception ex)
            {
                MoonTextureNote = ex.GetType().Name;
                return 0;
            }
        }
        MoonTextureNote = "asset not found";
        return 0;
    }

    /// <summary>
    /// Reads a texture back and reports whether it carries no usable brightness. Sampling the
    /// texture through the shader would be the honest test, but a readback is one call and runs
    /// once; anything that leaves the upload black or near-black is caught the same way.
    /// </summary>
    private unsafe bool TextureIsBlank(uint texture, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        fixed (byte* p = pixels)
            _gl.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);

        // Every 97th texel: a prime stride walks the whole image without following its rows, so a
        // partial upload cannot hide behind a sample pattern that happens to match its stride.
        long total = 0;
        int taken = 0;
        for (int i = 0; i < pixels.Length; i += 97 * 4, taken++) total += pixels[i];
        return taken == 0 || total / (double)taken < 8.0;
    }

    private void BindTerrainTextures(Func<string, int> location)
    {
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texFields);
        _gl.Uniform1(location("fields"), 0);
        _gl.ActiveTexture(TextureUnit.Texture1);
        _gl.BindTexture(TextureTarget.Texture2D, _texRivers);
        _gl.Uniform1(location("rivers"), 1);
        _gl.ActiveTexture(TextureUnit.Texture3);
        _gl.BindTexture(TextureTarget.Texture2D, _texArchetypes);
        _gl.Uniform1(location("archetypes"), 3);
        // Units 16 up are past what any one of the material passes uses.
        for (int i = 0; i < 3; i++)
        {
            _gl.ActiveTexture(TextureUnit.Texture16 + i);
            _gl.BindTexture(TextureTarget.TextureBuffer, _texLandmarks[i]);
        }
        _gl.Uniform1(location("lmGrid"), 16);
        _gl.Uniform1(location("lmList"), 17);
        _gl.Uniform1(location("lmData"), 18);
    }

    private void EnsureFramebuffer(int width, int height)
    {
        if (_fbo != 0 && _fboWidth == width && _fboHeight == height) return;

        // Only the framebuffer's own attachments belong here. The moon's albedo map was being
        // deleted alongside them, which is why the moon lost its texture partway through a session
        // and never got it back: this runs on every window resize AND every time the adaptive
        // resolution changes, i.e. whenever the camera moves on a machine where a full-detail frame
        // costs more than the motion budget. Nothing reloaded it, so the sampler read a dead name.
        if (_fboColor != 0) _gl.DeleteTexture(_fboColor);
        if (_fboDepth != 0) _gl.DeleteTexture(_fboDepth);
        if (_depthCopy != 0) _gl.DeleteTexture(_depthCopy);
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_copyFbo != 0) _gl.DeleteFramebuffer(_copyFbo);
        if (_lidTex != 0) _gl.DeleteTexture(_lidTex);
        if (_lidFbo != 0) _gl.DeleteFramebuffer(_lidFbo);

        _fboColor = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _fboColor);
        unsafe
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba8,
                           (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, (void*)null);
        }
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        // The window's own pixel format is created with zero depth bits (Skia does not need one),
        // so the terrain brings its own. Textures rather than renderbuffers because the water
        // pass reads the scene depth back; 32F rather than 24 because with a logarithmic encoding
        // the useful precision sits near zero, exactly where a float has resolution to spare.
        _fboDepth = MakeDepthTexture(width, height);
        _depthCopy = MakeDepthTexture(width, height);

        _fbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                                 TextureTarget.Texture2D, _fboColor, 0);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                                 TextureTarget.Texture2D, _fboDepth, 0);
        if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            throw new InvalidOperationException("terrain framebuffer incomplete");

        // Depth-only target the terrain pass's depth is blitted into for the water pass to read.
        _copyFbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _copyFbo);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                                 TextureTarget.Texture2D, _depthCopy, 0);
        _gl.DrawBuffer(DrawBufferMode.None);
        _gl.ReadBuffer(ReadBufferMode.None);
        if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            throw new InvalidOperationException("depth-copy framebuffer incomplete");

        _lidTex = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _lidTex);
        unsafe
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.R32f, (uint)width, (uint)height, 0, PixelFormat.Red, PixelType.Float, (void*)null);
        }
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _lidFbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _lidFbo);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _lidTex, 0);
        if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            throw new InvalidOperationException("lid framebuffer incomplete");
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        _fboWidth = width;
        _fboHeight = height;
    }

    private unsafe uint MakeDepthTexture(int width, int height)
    {
        uint tex = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, tex);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.DepthComponent32f,
                       (uint)width, (uint)height, 0, PixelFormat.DepthComponent, PixelType.Float, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return tex;
    }

    // ---------------------------------------------------------------- resources

    /// <summary>
    /// The maps of a planet that is about to be drawn, if somebody has them. Without them the first frame
    /// works them out itself, which takes seconds. They stay their owner's.
    /// </summary>
    public PlanetSheets? Prepared { get; set; }

    private void EnsureTextures(Planet planet, double threshold)
    {
        if (ReferenceEquals(_texturePlanet, planet) && threshold == _textureThreshold && _texFields != 0)
            return;

        DeleteTextures();

        bool own = Prepared is null || !Prepared.Suits(planet, threshold);
        PlanetSheets sheets = own ? new PlanetSheets(planet, threshold) : Prepared!;
        _texFields = UploadTexture(sheets.Fields);
        _texRivers = UploadTexture(sheets.Rivers);
        _texLut = UploadTexture(sheets.Lut);
        _texArchetypes = UploadTexture(sheets.Archetypes);
        UploadBuffer(0, sheets.Landmarks.Grid, SizedInternalFormat.RG32i);
        UploadBuffer(1, sheets.Landmarks.List, SizedInternalFormat.R32i);
        UploadBuffer(2, sheets.Landmarks.Data, SizedInternalFormat.Rgba32f);
        _weatherMap = sheets.Weather;
        if (own) sheets.Dispose();

        _texturePlanet = planet;
        _textureThreshold = threshold;
    }

    private unsafe void UploadBuffer<T>(int slot, T[] data, SizedInternalFormat format) where T : unmanaged
    {
        _bufLandmarks[slot] = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.TextureBuffer, _bufLandmarks[slot]);
        fixed (T* p = data)
            _gl.BufferData(BufferTargetARB.TextureBuffer, (nuint)(data.Length * sizeof(T)), p, BufferUsageARB.StaticDraw);
        _texLandmarks[slot] = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.TextureBuffer, _texLandmarks[slot]);
        _gl.TexBuffer(TextureTarget.TextureBuffer, format, _bufLandmarks[slot]);
        _gl.BindBuffer(BufferTargetARB.TextureBuffer, 0);
    }

    private unsafe uint UploadTexture(SKBitmap bitmap)
    {
        var gl = _gl;
        uint texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);

        gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba8,
                      (uint)bitmap.Width, (uint)bitmap.Height, 0,
                      PixelFormat.Rgba, PixelType.UnsignedByte, (void*)bitmap.GetPixels());

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return texture;
    }

    private static uint BuildProgram(GL gl, string vertexSource, string fragmentSource)
    {
        uint Compile(ShaderType type, string source)
        {
            uint shader = gl.CreateShader(type);
            gl.ShaderSource(shader, source);
            gl.CompileShader(shader);
            gl.GetShader(shader, ShaderParameterName.CompileStatus, out int ok);
            if (ok == 0)
            {
                string log = gl.GetShaderInfoLog(shader);
                gl.DeleteShader(shader);
                throw new InvalidOperationException($"{type} compile failed: {log}");
            }
            return shader;
        }

        uint vertex = Compile(ShaderType.VertexShader, vertexSource);
        uint fragment = Compile(ShaderType.FragmentShader, fragmentSource);

        uint program = gl.CreateProgram();
        gl.AttachShader(program, vertex);
        gl.AttachShader(program, fragment);
        gl.LinkProgram(program);
        gl.DeleteShader(vertex);
        gl.DeleteShader(fragment);

        gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0)
        {
            string log = gl.GetProgramInfoLog(program);
            gl.DeleteProgram(program);
            throw new InvalidOperationException($"link failed: {log}");
        }
        return program;
    }

    private void DeleteTextures()
    {
        if (_texFields != 0) { _gl.DeleteTexture(_texFields); _texFields = 0; }
        if (_texRivers != 0) { _gl.DeleteTexture(_texRivers); _texRivers = 0; }
        if (_texLut != 0) { _gl.DeleteTexture(_texLut); _texLut = 0; }
        if (_texArchetypes != 0) { _gl.DeleteTexture(_texArchetypes); _texArchetypes = 0; }
        for (int i = 0; i < 3; i++)
        {
            if (_texLandmarks[i] == 0) continue;
            _gl.DeleteTexture(_texLandmarks[i]);
            _gl.DeleteBuffer(_bufLandmarks[i]);
            _texLandmarks[i] = _bufLandmarks[i] = 0;
        }
    }

    public void Dispose()
    {
        if (_texMoon != 0) _gl.DeleteTexture(_texMoon);
        if (_texFoamPattern != 0) _gl.DeleteTexture(_texFoamPattern);
        if (_texSurfNoise != 0) _gl.DeleteTexture(_texSurfNoise);
        _rock?.Dispose();
        if (_fboColor != 0) _gl.DeleteTexture(_fboColor);
        if (_fboDepth != 0) _gl.DeleteTexture(_fboDepth);
        if (_depthCopy != 0) _gl.DeleteTexture(_depthCopy);
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_copyFbo != 0) _gl.DeleteFramebuffer(_copyFbo);
        if (_lidTex != 0) _gl.DeleteTexture(_lidTex);
        if (_lidFbo != 0) _gl.DeleteFramebuffer(_lidFbo);
        DeleteTextures();
        _mesh?.Dispose();
        _pyramid?.Dispose();
        _gl.DeleteVertexArray(_skyVao);
        _sky?.Dispose();
        _terrain?.Dispose();
        _terrainDepth?.Dispose();
        _water?.Dispose();
        _foam?.Dispose();
        _props?.Dispose();
        _clock?.Dispose();
        _inland?.Dispose();
        DisposePeople();
        _kitProgram?.Dispose();
        _kitShadow?.Dispose();
        _kitLids?.Dispose();
        _propShadow?.Dispose();
        _kit?.Dispose();
        _vapour?.Dispose();
        _vapourProgram?.Dispose();
        _shadows?.Dispose();
        _groundLayer?.Dispose();
        _caves?.Dispose();
        _caveRock?.Dispose();
        _caveWater?.Dispose();
        _caveShadow?.Dispose();
        _foamField?.Dispose();
        _farPlants?.Dispose();
        _farPlantShadow?.Dispose();
        _nature?.Dispose();
        _natureMap?.Dispose();
        DisposeWeather();
    }

    /// <summary>A linked program with its uniform locations cached.</summary>
    private sealed class GlProgram : IDisposable
    {
        private readonly GL _gl;
        private readonly Dictionary<string, int> _locations = new();
        public uint Id { get; }

        public GlProgram(GL gl, uint id) { _gl = gl; Id = id; }

        public void Use() => _gl.UseProgram(Id);

        public int L(string name)
        {
            if (!_locations.TryGetValue(name, out int location))
            {
                location = _gl.GetUniformLocation(Id, name);
                _locations[name] = location;
            }
            return location;
        }

        public void SetInt(string name, int v) => _gl.Uniform1(L(name), v);
        public void SetFloat(string name, float v) => _gl.Uniform1(L(name), v);
        public void SetVec2(string name, float x, float y) => _gl.Uniform2(L(name), x, y);
        public void SetVec3(string name, Vec3 v) => _gl.Uniform3(L(name), (float)v.X, (float)v.Y, (float)v.Z);
        public void SetColor(string name, SKColor c)
            => _gl.Uniform4(L(name), c.Red / 255f, c.Green / 255f, c.Blue / 255f, 1f);

        public void Dispose() => _gl.DeleteProgram(Id);
    }
}
