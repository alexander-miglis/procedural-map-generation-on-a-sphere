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
public sealed class GlSurfaceRenderer : IDisposable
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
    private GlProgram? _water;
    private GlProgram? _foam;
    private GlProgram? _props;
    private PropRenderer? _propRenderer;
    private readonly uint _skyVao;
    private OceanFoamField? _foamField;
    private OceanWaveSystem? _waveSystem;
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

    private uint _texFields, _texRivers, _texLut, _texArchetypes, _texShore;
    private uint _texMoon;
    private bool _moonTried;
    private uint _fbo, _fboColor, _fboDepth;
    // Depth copied after the terrain pass, for the water pass to read: sampling the depth buffer
    // of the framebuffer being drawn to is a feedback loop, so the water reads this snapshot.
    private uint _copyFbo, _depthCopy;
    private int _fboWidth, _fboHeight;
    private HeightPyramid? _pyramid;
    private Planet? _pyramidPlanet;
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
        _water = new GlProgram(gl, BuildProgram(gl, FullscreenVertexSource, WaterFragmentSource));
        _foam = new GlProgram(gl, BuildProgram(gl, FullscreenVertexSource, FoamFragmentSource));
        _props = new GlProgram(gl, BuildProgram(gl, PropVertexSource, PropFragmentSource));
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

    private static readonly string NoiseGlsl = $$"""
        uniform sampler2D fields;    // R elevation, G moisture, B temperature
        uniform sampler2D rivers;    // R valley proximity, G flow
        uniform sampler2D archetypes; // R alpine, G dunes, B mesa, A badlands (remainder = rolling)
        uniform sampler2D shoreDist;  // R: signed distance to the coast, 0.5 = the waterline

        uniform float detailFreq;
        uniform float detailAmp;
        uniform float ridged;

        uniform vec3 anchorCell[{{MaxOctaves}}];
        uniform vec3 anchorFrac[{{MaxOctaves}}];
        uniform float ampTab[{{MaxOctaves}}];   // banded-persistence amplitudes, from AmplitudeTable()
        uniform vec3 warpCell;       // domain-warp anchor, baked at detailFreq * WARP_FREQ
        uniform vec3 warpFrac;
        uniform int uOctCap;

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
            p = fract(p * vec3(0.43470, 0.38907, 0.48108));
            p += dot(p, p.yxz + 33.33);
            return -1.0 + 2.0 * fract((p.xxy + p.yxx) * p.zyx);
        }

        // Gradient noise with analytic derivatives (iq), on the anchored, wrapped lattice.
        // Returns (value, d/dlocal). The derivative is what lets erosion damping work.
        vec4 noised(vec3 cb, vec3 x) {
            vec3 i = floor(x);
            vec3 f = x - i;
            vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            vec3 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
            vec3 b = cb + i;

            vec3 ga = hash3(mod(b + vec3(0,0,0), PERIOD));
            vec3 gb = hash3(mod(b + vec3(1,0,0), PERIOD));
            vec3 gc = hash3(mod(b + vec3(0,1,0), PERIOD));
            vec3 gd = hash3(mod(b + vec3(1,1,0), PERIOD));
            vec3 ge = hash3(mod(b + vec3(0,0,1), PERIOD));
            vec3 gf = hash3(mod(b + vec3(1,0,1), PERIOD));
            vec3 gg = hash3(mod(b + vec3(0,1,1), PERIOD));
            vec3 gh = hash3(mod(b + vec3(1,1,1), PERIOD));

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

        float roughOf(float baseElev) { return mix(0.30, 1.35, smoothstep(-0.05, 0.55, baseElev)); }

        // Terrain character for a point, blended from the archetype weights. One fractal
        // evaluation with blended *parameters* rather than one operator per archetype: the cost
        // stays flat while alpine, dune, mesa and badland country each get their own behaviour.
        struct Character {
            float ridge;      // rounded (0) .. crest-forming (1)
            float amplitude;  // relief multiplier
            float terrace;    // mesa stepping
            float aniso;      // dune elongation along the local wind
            float warp;       // domain warp strength
        };

        Character characterAt(vec3 sd, float baseElev) {
            vec4 w = sampleCube(archetypes, camPos + sd);
            float rolling = clamp(1.0 - (w.x + w.y + w.z + w.w), 0.0, 1.0);

            Character c;
            c.ridge = clamp(ridged * (0.35 + 0.55 * rolling) + 0.95 * w.x + 0.85 * w.w - 0.35 * w.y, 0.0, 1.0);
            c.amplitude = (0.85 * rolling + 1.70 * w.x + 0.40 * w.y + 0.80 * w.z + 1.10 * w.w)
                        * roughOf(baseElev);
            c.terrace = w.z;
            c.aniso = w.y;
            c.warp = 0.55 * rolling + 0.30 * w.x + 0.15 * w.y + 0.90 * w.w;
            return c;
        }

        // Erosion-shaped fBm: the accumulated gradient damps later octaves, so slopes carve smooth
        // (sediment) while ridge crests stay crisp. This is the single biggest drama upgrade over
        // plain fBm -- valleys read as valleys instead of noise.
        float fbm(vec3 sd, float ridge, float lodOct, int cap) {
            vec3 dq = sd * detailFreq;
            float sum = 0.0;
            vec3 dsum = vec3(0.0);
            float damp = 1.0;
            for (int i = 0; i < cap; i++) {
                if (i >= uOctCap) break;
                float w = clamp(lodOct - float(i), 0.0, 1.0);
                if (w <= 0.0) break;
                float nx;
                if (i < EROSION_OCT) {
                    // Erosion band: full derivative noise; the gradient feeds the damping.
                    vec4 n = noised(anchorCell[i], anchorFrac[i] + dq);
                    dsum += n.yzw * ampTab[i] * 0.25;
                    damp = 1.0 / (1.0 + dot(dsum, dsum));
                    nx = n.x;
                } else {
                    // Fine octaves inherit the damping but skip the derivative algebra
                    // (roughly half the cost, and their dsum contribution is negligible).
                    nx = gnoiseV(anchorCell[i], anchorFrac[i] + dq);
                }
                sum += ampTab[i] * w * mix(nx, 1.0 - 2.0 * abs(nx), ridge) * damp;
                dq = OCT_ROT * dq * 2.0;
            }
            return sum * 0.5 * detailAmp;
        }

        float baseElevAt(vec3 sd) {
            return sampleCube(fields, camPos + sd).r * 2.0 - 1.0;
        }

        // Signed terrain elevation: base field, erosion fBm, river carving. This is the ONLY
        // definition of the surface; the pyramid caches exactly this and nothing else evaluates it.
        float elevAt(vec3 sd, float lodOct, int cap) {
            float baseElev = baseElevAt(sd);
            float valley = sampleCube(rivers, camPos + sd).r;
            Character c = characterAt(sd, baseElev);

            vec3 q = sd;

            // Dune seas: compressing the along-wind coordinate elongates the crests across it.
            if (c.aniso > 0.01) {
                float along = dot(q, east);
                q -= east * along * (0.78 * c.aniso);
            }

            // Domain warp. The gradient the derivative noise already returns doubles as the warp
            // vector, so this costs one extra evaluation instead of three.
            //
            // It MUST sample an anchor whose baked frequency matches the multiplier used here.
            // An earlier version reused octave 0's anchor (baked at detailFreq) while advancing by
            // detailFreq*0.4: the camera term and the delta term then scaled differently, so the
            // warp field slid whenever the camera moved and the whole landscape wobbled as you
            // walked -- roughly 300 m of terrain displacement per kilometre travelled.
            if (c.warp > 0.01) {
                vec4 wn = noised(warpCell, warpFrac + q * (detailFreq * WARP_FREQ));
                q += wn.yzw * (c.warp * 0.55 / detailFreq);
            }

            float d = fbm(q, c.ridge, lodOct, cap) * c.amplitude * (1.0 - 0.75 * valley);

            // Mesas: quantise the detail into benches with soft cliff edges.
            if (c.terrace > 0.01) {
                const float steps = 6.0;
                float s = d * steps;
                float stepped = (floor(s) + smoothstep(0.42, 0.58, fract(s))) / steps;
                d = mix(d, stepped, c.terrace);
            }

            return baseElev + d - 0.05 * valley;
        }
        """;

    /// <summary>
    /// Reading the cached pyramid. Shared by the mesh vertices (which take their displacement from
    /// it), the fragment shading (normals, materials and shadows all read the same cache) and the
    /// sky pass (which needs the ground under the camera).
    /// </summary>
    private static readonly string PyramidGlsl = $$"""
        uniform sampler2DArray pyramid;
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
        float cameraAltitude() {
            return max(pyrElev(pyrAnchorOff, pyrLodBase), 0.0) * heightScale + eyeAlt;
        }
        """;

    /// <summary>Sky, air mass and the shared depth encoding: everything both passes shade with.</summary>
    private const string ShadeGlsl = """
        uniform sampler2D lut;       // biome palette by (moisture, temperature)
        uniform vec3  sunWorld;
        uniform float lapse;
        uniform float ambient;
        uniform float iceTemp;
        uniform float beachLevel;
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
            return clamp(log2(1.0 + max(dist, 0.0)) / log2(1.0 + DEPTH_FAR), 0.0, 1.0);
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
        vec3 skyColor(vec3 dir) {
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
            c *= mix(0.012 + 0.10 * moonSkyGlow(), 1.0, day);
            // The sky is lit air, so it has to go out as the air does. Without this, "space" stays
            // a bright blue wall and the planet has no limb to be seen against from orbit. The sun
            // and the moons survive both fades -- they are not atmospheric.
            vec3 sun = vec3(1.0, 0.95, 0.88) * pow(s, 1100.0) * 1.6;
            return mix(vec3(0.015, 0.018, 0.035), c, sqrt(clamp(airDensity(eyeAlt), 0.0, 1.0)))
                 + sun + moonDiscs(dir);
        }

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
            return 1.0 - exp(-max(airMass, 0.0) * 30.0);
        }

        vec3 hazeColor(vec3 dir) {
            vec3 c = mix(vec3(0.80, 0.85, 0.93), vec3(1.0, 0.93, 0.80),
                         pow(max(dot(dir, sunWorld), 0.0), 8.0) * 0.5);
            // Haze is in-scattered sunlight; at night there is little to in-scatter.
            return c * mix(0.012, 1.0, daylightAt(camPos));
        }

        // Ambient is mostly skylight, so it follows the day out -- but not to zero. The floor is
        // the atmosphere itself: air scatters light around the terminator and back off the night
        // sky (the same diffusion that makes twilight a thing), so the dark side of a planet with
        // an atmosphere is dim, never black.
        float ambientAt(vec3 up) { return ambient * mix(0.16, 1.0, daylightAt(up)); }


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
        uniform vec2 uNoiseOff[6];   // one per NOISE_SCALE below
        uniform vec2 uFishOff;

        const float NS_WASH_A = 0.045;
        const float NS_WASH_B = 0.17;
        const float NS_GRAIN  = 0.06;
        const float NS_LACE_A = 0.09;
        const float NS_LACE_B = 0.42;
        const float NS_STRAND = 0.22;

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
        uniform float uMaxWash;        // m of run-up at full strength
        uniform float uStorm;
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
        // Signed distance to the waterline, first order: the height above (or depth below) sea
        // level divided by the local slope is how far you would walk to reach zero. Cheap, local,
        // needs no precomputed distance field, and is accurate exactly where it matters -- close
        // to the water, where the slope is meaningful.

        /// Signed metres to the coastline: + inland, - at sea. Square-root encoded (see
        /// FieldTexture.BakeShoreDistance), so squaring here is the decode, not an approximation.
        float shoreDistanceAt(vec3 dir) {
            float q = sampleCube(shoreDist, dir).r * 2.0 - 1.0;
            return sign(q) * q * q * 0.08 * R_METERS;
        }

        /// The one spacing every shore POSITION query uses. Fixed, never distance-derived: the
        /// level a query lands on decides how sharp the coastline is, and letting that follow the
        /// camera made the whole swash zone breathe as you walked towards or away from it.
        const float SHORE_SPACING = 6.0 / R_METERS;

        /// How well the cache actually resolves the shoreline here, 1 = fully, 0 = not at all.
        /// The pyramid only holds fine data near the camera, so past a certain range the coast is
        /// a smeared ramp tens of metres wide and anything keyed to it is fiction -- that is what
        /// let the wash, and the foam it lays, spill onto dry land in the distance. Inside this
        /// radius the same level is always chosen, so the answer does not depend on where the
        /// camera is standing; outside it, the shore effects simply stop rather than lie.
        float shoreDetailAt(vec2 en) {
            float sp = pyrSpacingOf(pyrLevelAt(en, SHORE_SPACING)) * R_METERS;
            return 1.0 - smoothstep(10.0, 26.0, sp);
        }

        struct Shore {
            float elevM;      // signed height above still water, metres; + land, - sea floor
            float distM;      // local metres to the waterline, fine but only valid close in
            float coastM;     // baked distance to the coast, coarse but true at any range
            vec2  toShore;    // unit, points up the beach
            vec2  alongshore; // unit, along the waterline
            float slope;      // beach gradient, rise/run
        };

        Shore shoreAt(vec2 en) {
            Shore sh;
            float slope;
            vec2 g = shoreGradient(en, slope);
            sh.toShore = g;
            sh.alongshore = vec2(-g.y, g.x);
            sh.slope = slope;
            // Elevation from a FINE level, even though the gradient above wants a coarse one. A
            // 64 m texel smears the coastline over 64 m, so every "how high am I" and "is there
            // water near me" test answered as though the shore were a 64 m-wide blur -- which let
            // the swash band, and the foam it writes, leak a hundred metres inland. Direction
            // wants the coastal scale; position wants the finest level that covers the point.
            sh.elevM = seaFloorAt(en, SHORE_SPACING) * heightScale * R_METERS;
            // Two scales, because no single one works. The baked field (PLAN.md 3.4) is true
            // everywhere but its texels are ~12 km, so it cannot place a swash zone measured in
            // tens of metres. Elevation over slope resolves metres but is a local estimate that
            // diverges on flat ground and cannot tell a beach from an inland valley floor. So the
            // baked field decides WHETHER this is a coast and the local estimate decides WHERE
            // on it -- coarse global, fine local, which is the same division the terrain uses.
            sh.distM = sh.elevM / max(slope, 2.0e-3);
            sh.coastM = shoreDistanceAt(camPos + tangentToSphere(en - pyrAnchorOff));
            return sh;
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
        };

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

        /// Evaluates the whole field at a point. `xM` is metres in the anchor frame -- a fixed
        /// world position, so crests stay where they are as the camera moves past them.
        Ocean oceanAt(vec2 xM, float depthM, vec2 toShore, float lodFade) {
            Ocean o;
            o.height = 0.0;
            o.slope = vec2(0.0);
            o.velocity = vec2(0.0);
            o.steepness = 0.0;

            float env[MAX_GROUPS];
            groupEnvelopes(xM, env, o.setLevel);

            float shallow = shallowFactorOf(depthM);
            // Amplitude collapses through the last metre: water cannot carry a two-metre swell in
            // eighty centimetres of depth, and letting it try is what makes waves march up beaches.
            // Cubed, not linear. A thin sheet of water over sand is glassy -- it cannot carry a
            // slope -- and letting it keep one meant the surface normal still swung through a full
            // fresnel range in 30 cm of water, which banded the bottom wherever a bar came up.
            float washFade = pow(smoothstep(0.0, uWashDepth, depthM), 3.0);
            float ampScale = mix(1.0, uShoalAmp, shallow) * washFade;
            float steepScale = mix(1.0, uShoalSteep, shallow);
            // Refraction swings crests to face the beach as they feel the bottom.
            float bend = uRefraction * shallow;
            // Shoaling phase: its gradient IS the local increase in wavenumber, which is how the
            // wavelength shortens and the crests slow without the field ever tearing.
            float shoalPhase = uShoalPhase * shallow;

            for (int i = 0; i < MAX_WAVES; i++) {
                if (i >= uWaveCount) break;
                vec4 a = uWaveA[i];
                vec4 b = uWaveB[i];

                // Shed components the pixel cannot resolve, longest-lived first.
                float compFade = 1.0 - smoothstep(0.35, 1.0, lodFade * a.z);
                if (compFade <= 0.001) continue;

                vec2 d = normalize(mix(a.xy, toShore, bend));
                float k = a.z;
                float amp = a.w * ampScale * env[int(b.w)] * compFade;
                float q = b.y * steepScale;

                float phase = k * dot(d, xM) - b.x * uSeaTime + b.z + shoalPhase;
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
            float t = uWhitecapThreshold * mix(1.0, 0.55, uStorm);   // storms whiten sooner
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
            float nearShore = 1.0 - smoothstep(90.0, 260.0, abs(sh.distM));
            float crest = max(o.steepness, 0.0);
            float pitch = clamp((crest - uBreakThreshold) / 0.35, 0.0, 1.0);
            return band * nearShore * pitch * uBreakerStrength;
        }

        // ================= ShoreWashSystem ===================================================
        // The sheet of water that runs up the beach and drains back. It is not the ocean surface
        // moved inland -- it is its own overlay driven by the shoreline distance field, so it can
        // run over dry sand without the sea mesh going anywhere near the land.

        /// Rise fast, hold at the top, drain slowly: the asymmetry is most of why real swash
        /// reads as water rather than as a sine wave.
        float washCycle(float ph) {
            ph = fract(ph);
            float up = smoothstep(0.0, 0.16, ph);
            float back = 1.0 - smoothstep(0.34, 0.92, ph);
            return up * back;
        }

        /// How much the wash matters here at all: the swash zone is the last few tens of metres
        /// before the waterline. Without this the "below the front" test is trivially true out in
        /// the deep ocean, where the shoreline distance is kilometres negative -- which painted the
        /// entire sea white.
        /// Measured in HEIGHT above still water, not distance along the ground: run-up is an
        /// elevation -- a wave climbs until it runs out of energy -- and expressing it as a
        /// distance made the swash zone a fixed number of metres wide regardless of the beach. On
        /// a flat tidal flat a metre of rise is hundreds of metres of ground, so the band and the
        /// waterline never overlapped and no beach ever got wet. In elevation the same rule gives
        /// a broad sheet on a flat beach and a narrow collar on a steep one.
        float washBandAt(vec2 en, Shore sh) {
            // Is this a coast at all? The baked distance field answers that outright, where
            // probing the local terrain could only guess: an inland valley floor near sea level
            // looks exactly like a beach to any local test, and used to get a band of froth drawn
            // across it. At 12 km texels the field cannot place the swash, but it knows perfectly
            // well that the valley is 40 km from the sea.
            // Is this a coast at all? Asked of the PYRAMID, not of the baked shore field, because
            // the two disagree about where the coastline is and the pyramid is the one that gets
            // drawn. The baked field knows only the region-level elevation; the visible shore is
            // where that plus 26 octaves of detail crosses sea level, and near sea level the
            // detail's amplitude is easily enough to put a beach tens of kilometres from any coast
            // the baked field has heard of -- measured at 57 km on the vantage this was debugged
            // against. So the baked field is data for biomes and broad wave energy; the surf has
            // to read the same surface it breaks on. Four taps on a ring, so no reliance on the
            // terrain gradient, which degenerates on exactly the flat ground beaches are made of.
            const float PROBE = 30.0 / R_METERS;
            float want = SHORE_SPACING;
            float near = max(max(waterDepthAt(en + vec2(PROBE, 0.0), want),
                                 waterDepthAt(en - vec2(PROBE, 0.0), want)),
                             max(waterDepthAt(en + vec2(0.0, PROBE), want),
                                 waterDepthAt(en - vec2(0.0, PROBE), want)));
            float connected = smoothstep(0.15, 1.2, max(near, waterDepthAt(en, want)));
            if (connected <= 0.0) return 0.0;
            // Elevation decides where the sheet CAN reach; a horizontal cap decides how far it is
            // worth drawing. Pure elevation is right in principle but on a near-flat tidal flat a
            // metre of rise is hundreds of metres of ground, and the sheet became an ocean-sized
            // white expanse. Real swash on ground that flat is a thin film that has spent its
            // energy long before it runs that far.
            // BOTH bounds are needed and the horizontal one does most of the work. Run-up really
            // is an elevation, but on a flat coastal plain half a metre of rise is a hundred metres
            // of ground, so an elevation bound alone let the swash sheet -- and the foam it lays --
            // march far inland across country that is merely low, not coastal. A swash zone is a
            // handful of metres wide; past that the water has spent its energy whatever the
            // ground is doing.
            // Asymmetric about the waterline, because the swash zone is. Landward it stops at the
            // run-up height; seaward it carries on well past it -- that is the surf the wave came
            // in on. Using |elevM| made it a narrow collar pinned to one contour, which reads as a
            // line ruled along the shore rather than as water washing over a beach.
            float byHeight = sh.elevM >= 0.0
                ? 1.0 - smoothstep(uMaxWash * 0.7, uMaxWash * 1.6, sh.elevM)
                : 1.0 - smoothstep(uMaxWash * 1.4, uMaxWash * 4.0, -sh.elevM);
            float byRun = 1.0 - smoothstep(14.0, 42.0, abs(sh.distM));
            return byHeight * byRun * connected * shoreDetailAt(en);
        }

        /// The height the wash currently reaches, metres above still water. Varies along the
        /// shore so the front arrives as a ragged line of tongues rather than a straight edge.
        float washFrontAt(Shore sh, vec2 xM, float setLevel, out float phase01) {
            float along = dot(sh.alongshore, xM);
            // Two slow alongshore scales: broad cells of stronger run-up, plus tongues inside them.
            float cell = 0.5 + 0.5 * sin(along * 0.021 + 1.7);
            float tongue = 0.5 + 0.5 * sin(along * 0.145 + uSeaTime * 0.21);
            float period = 8.5 + 3.0 * cell;
            phase01 = uSeaTime / period - along * 0.0035;
            float strength = uWashStrength * (0.35 + 0.65 * setLevel) * (0.6 + 0.4 * cell);
            float reach = uMaxWash * strength * (0.55 + 0.45 * tongue);
            // Roughen the front. Its height is compared against the terrain's elevation, so a
            // smooth front is exactly an iso-contour of the ground and draws the beach's contour
            // lines; the noise is what turns it back into a ragged edge of tongues and gaps.
            float rough = gnoiseV(vec3(0.0), nCoord(0, NS_WASH_A, xM, uSeaTime * 0.06)) * 0.45
                        + gnoiseV(vec3(0.0), nCoord(1, NS_WASH_B, xM, uSeaTime * 0.11)) * 0.18;
            // Roughness is applied to the front's HEIGHT, but what the eye reads is how far it
            // moves the waterline ACROSS the ground -- and that conversion is the beach's slope.
            // On a near-flat beach a few centimetres of noise drags the front tens of metres, so
            // the intended tongues stretched into hard radial spikes. Scaling by the slope keeps
            // the raggedness a roughly fixed width on the ground whatever the beach is doing.
            rough *= clamp(sh.slope / 0.02, 0.12, 1.0);
            return max(washCycle(phase01) * reach + rough * uMaxWash, 0.02);
        }
        """;

    /// <summary>
    /// Reading the persistent foam/wetness field. Tiny on purpose: everything that *writes* it
    /// lives in the update pass, and everything else only ever asks "how much foam is here".
    /// </summary>
    private const string FoamGlsl = """
        uniform sampler2D foamTex;
        uniform vec2  uFoamCentre;   // anchor-frame radians
        uniform float uFoamExtent;   // half-extent, radians
        uniform float uFoamOn;

        /// R = foam coverage, G = beach wetness. Zero outside the field's square, where the water
        /// falls back to procedural whitecaps only -- persistence is not readable at that range.
        vec2 foamAt(vec2 en) {
            if (uFoamOn < 0.5) return vec2(0.0);
            vec2 uv = (en - uFoamCentre) / (2.0 * uFoamExtent) + 0.5;
            vec2 edge = min(uv, 1.0 - uv);
            if (min(edge.x, edge.y) <= 0.0) return vec2(0.0);
            // Fade at the border so the field's square never prints an edge on the water.
            float k = smoothstep(0.0, 0.04, min(edge.x, edge.y));
            // Explicit level: the two early returns above make this divergent flow, where an
            // implicit-LOD fetch has undefined derivatives. Same trap that blacked out the moon.
            return textureLod(foamTex, uv, 0.0).rg * k;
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
            Ocean o = oceanAt(xM, depthM, sh.toShore, want * R_METERS * 0.5);

            // --- advection: where was this water a moment ago? -------------------------------
            vec2 backEn = en - o.velocity * uDt / R_METERS;
            vec2 prevUv = (backEn - uFoamPrevCentre) / (2.0 * uFoamExtent) + 0.5;
            vec2 prev = vec2(0.0);
            if (all(greaterThan(prevUv, vec2(0.0))) && all(lessThan(prevUv, vec2(1.0))))
                prev = textureLod(foamTex, prevUv, 0.0).rg * uFoamCarry;   // guarded read: explicit level

            // --- decay ------------------------------------------------------------------------
            float life = max(uFoamLife * mix(1.0, 2.2, uStorm), 0.25);
            float keep = exp(-uDt / life);
            float foam = prev.r * keep;
            float wet = prev.g * exp(-uDt / max(uWetDry, 0.5));

            // --- generation -------------------------------------------------------------------
            // Whitecaps in open water, breakers in the shallows, and the wash at the beach. All
            // three are conditions of the wave field, never free-running randomness.
            float gen = whitecapAt(o) * 0.9 + breakerAt(o, depthM, sh) * 1.6;

            float phase01;
            float band = washBandAt(en, sh);
            if (band > 0.002) {
                float front = washFrontAt(sh, xM, o.setLevel, phase01);
                float soft = max(uMaxWash * 0.55, 0.18) * clamp(sh.slope / 0.02, 0.12, 1.0);
                // Everything below the front is under the sheet. Foam is laid across the whole
                // sheet and merely concentrated at the leading lip -- generating it at the lip
                // alone stranded a line of foam at each wave's furthest reach, which outlived the
                // wave and sat on dry sand well inland of the water.
                float cover = smoothstep(front + soft, front - soft, sh.elevM) * band;
                float lip = smoothstep(front - uMaxWash * 2.5, front - soft, sh.elevM);
                // Mostly lip. The sheet behind the front is thin clear water with streaks in it,
                // not a field of white -- a high floor here turns the whole swash zone into a
                // blanket the moment the foam field reaches equilibrium.
                gen += cover * (0.10 + 0.85 * lip) * uWashStrength;
                // Wetter at the bottom of the swash than at the top of it: the highest ground the
                // wash reaches is barely dampened and dries first, so a flat "everything the sheet
                // touched is equally soaked" left a broad slab of dark sand with a hard top edge.
                wet = max(wet, cover * (1.0 - 0.55 * smoothstep(0.0, uMaxWash, sh.elevM)));
            }

            // Break the generation up so foam arrives as patches, never as a clean band.
            float grain = 0.55 + 0.45 * (0.5 + 0.5 * gnoiseV(vec3(0.0),
                          nCoord(2, NS_GRAIN, xM, uSeaTime * 0.05)));
            // A leaky integrator, so `gen` IS the equilibrium coverage. Adding a rate on top of an
            // exponential decay instead made the steady state gen*3*lifetime -- about sixteen times
            // over -- so any generation at all saturated to solid white within a few seconds and
            // every shallow bay turned into a blanket of foam.
            foam += (gen * grain - foam) * (1.0 - keep);

            fragColor = vec4(clamp(foam, 0.0, 1.6), clamp(wet, 0.0, 1.0), 0.0, 1.0);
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
            fragColor = vec4(skyColor(dir) + atmosphereLimb(alt0, b, dir) * space, 1.0);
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
            // Still water is the unit sphere, but the waves stand above it, so a crest between
            // here and the still-water hit is what the ray actually strikes. Re-intersecting the
            // sphere of radius 1+h is exact for a given height, so one pass of it converges fast
            // and costs a sphere root -- and it is what makes crests occlude troughs behind them
            // instead of the sea looking like a flat sheet with a normal map on it.
            vec3 hitDir = normalize(camPos * (1.0 + alt0) + dir * tSea);
            vec2 enRad = vec2(dot(hitDir - camPos, east), dot(hitDir - camPos, north)) + pyrAnchorOff;
            float grazing = max(dot(-dir, hitDir), 0.02);
            float footprint = tSea * pixAngW * R_METERS / grazing;

            float depthM = waterDepthAt(enRad, tSea * pixAngW / grazing);
            Shore sh0 = shoreAt(enRad);
            Ocean probe = oceanAt(enRad * R_METERS, depthM, sh0.toShore, footprint);
            // The surface may not dip below the bottom. Over a sandbar a wave trough would
            // otherwise drop the water beneath the sea floor, the occlusion test would cut it
            // away, and the hole it left was shaped by the mesh's triangles -- a comb of dry
            // notches across the bar. Shallow water gets thin, not absent.
            float waveH = max(probe.height, -depthM + 0.04);
            float t1 = sphereEntry(alt0, b, waveH / R_METERS);
            if (t1 > 0.0) tSea = t1;

            // ---- occlusion against the scene ------------------------------------------------
            float dScene = exp2(texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r
                                * log2(1.0 + DEPTH_FAR)) - 1.0;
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

            // The depth buffer is still what hides genuine occluders: a headland or a dune
            // between the camera and this water. Anything within the expected distance to the
            // sea floor is just the seabed under the water, not something standing in front of it.
            float seabedAhead = (depthM / R_METERS) / grazing;
            if (dScene < tSea - seabedAhead * 2.0 - 1.0 / R_METERS) discard;

            // ---- re-evaluate at the refined hit ---------------------------------------------
            // The WAVE is read at the refined point (that parallax is the whole reason for
            // refining), but the SEA FLOOR is not. Bathymetry belongs to the floor, not to the
            // wave passing over it: sampling it at the displaced point let every crest and trough
            // drag the sandbar's edge back and forth along the ray, which at grazing angles is
            // tens of metres and printed the bar as a stack of tan bands.
            hitDir = normalize(camPos * (1.0 + alt0) + dir * tSea);
            enRad = vec2(dot(hitDir - camPos, east), dot(hitDir - camPos, north)) + pyrAnchorOff;
            vec2 enM = (enRad - pyrAnchorOff) * R_METERS;   // camera-relative metres
            grazing = max(dot(-dir, hitDir), 0.02);
            footprint = tSea * pixAngW * R_METERS / grazing;

            vec4 fSample = sampleCube(fields, hitDir);
            float baseElev = fSample.r * 2.0 - 1.0;
            float temp = clamp(fSample.b, 0.0, 1.0);

            Shore sh = sh0;
            Ocean o = oceanAt(enM, depthM, sh.toShore, footprint);

            vec3 e2 = normalize(east - hitDir * dot(hitDir, east));
            vec3 n2 = cross(hitDir, e2);
            vec3 n = (temp >= iceTemp) ? oceanNormal(o, hitDir, e2, n2) : hitDir;

            // ---- water body ------------------------------------------------------------------
            float depth = clamp(-baseElev, 0.0, 1.0);
            vec3 waterBody = mix(shallowColor.rgb, deepColor.rgb, depth);

            vec3 r = reflect(dir, n);
            // A wave slope can tip the reflection below the surface; lift it back above, or the
            // fresnel band at the horizon fills with ground-coloured pixels.
            r -= hitDir * min(dot(r, hitDir), 0.0) * 2.0;
            float fresnel = pow(1.0 - max(dot(-dir, n), 0.0), 5.0);
            float mirror = 0.15 + 0.65 * fresnel;
            vec3 color = mix(waterBody, skyColor(r), mirror);
            // Softer lobe than a mirror sun: the sharpened crests otherwise catch it in sub-pixel
            // points that alias into hard-edged sparkle blocks.
            color += vec3(1.0, 0.97, 0.9) * pow(max(dot(r, sunWorld), 0.0), 140.0) * 0.55;

            // Beer's law on the underwater path, from the height field rather than the depth
            // buffer: the mesh bands per vertex row and painted that as rings of opacity.
            float pathM = depthM / grazing;
            float alpha = 1.0 - exp(-pathM / 9.0);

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
            float stored = foamAt(enRad).r;
            float live = whitecapAt(o) + breakerAt(o, depthM, sh) * 1.4;

            float phase01;
            float band = washBandAt(enRad, sh);
            if (band > 0.002) {
                float front = washFrontAt(sh, enM, o.setLevel, phase01);
                float soft = max(uMaxWash * 0.55, 0.18) * clamp(sh.slope / 0.02, 0.12, 1.0);
                float cover = smoothstep(front + soft, front - soft, sh.elevM) * band;
                live += cover * (0.10 + 0.55 * smoothstep(front - uMaxWash * 2.5, front - soft, sh.elevM))
                      * uWashStrength;
            }

            float foam = clamp(max(stored, live * 0.85), 0.0, 1.0);
            if (oceanDebug == 1) {
                fragColor = vec4(mix(vec3(0.12, 0.16, 0.30), vec3(1.0, 0.0, 0.0), foam), 1.0);
                return;
            }
            if (foam > 0.002 && footprint < 400.0) {
                // Two octaves of noise break the foam into cells and lace. Without this the
                // breaker is one clean white band and reads as a decal.
                // Each octave retires once the pixel can no longer resolve it; an 11 m cell and a
                // 2.4 m lace both beat against the pixel grid into streaks otherwise.
                float f1 = 1.0 - smoothstep(3.0, 9.0, footprint);
                float f2 = 1.0 - smoothstep(0.7, 2.2, footprint);
                float n1 = 0.5 + 0.5 * gnoiseV(vec3(0.0), nCoord(3, NS_LACE_A, enM, uSeaTime * 0.11));
                float n2 = 0.5 + 0.5 * gnoiseV(vec3(0.0), nCoord(4, NS_LACE_B, enM, uSeaTime * 0.3));
                float lace = clamp(foam * mix(1.0, 0.45 + 0.85 * n1, f1)
                                        * mix(1.0, 0.55 + 0.75 * n2, f2), 0.0, 1.0);
                lace *= 1.0 - smoothstep(150.0, 400.0, footprint);   // dissolve with distance
                vec3 foamCol = vec3(0.93, 0.96, 0.98);
                color = mix(color, foamCol, lace);
                alpha = max(alpha, lace);
            }

            if (temp < iceTemp) { color = iceColor.rgb; alpha = 1.0; }

            float amb = ambientAt(n);
            float shade = amb + (1.0 - amb) * max(dot(n, sunWorld), 0.0);
            color *= vec3(shade) + moonLight(n, n);
            // Reflected light is the surface's own -- it does not fade with the water's clarity --
            // but it needs water to reflect off: without the presence ramp, zero-depth water still
            // carried the sky floor and printed the mesh's zigzag along every shoreline.
            float presence = 1.0 - exp(-pathM / 0.5);
            alpha = clamp(max(alpha, mirror * presence), 0.0, 1.0);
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

    private const string TerrainFragmentMain = """
        out vec4 fragColor;

        in vec3  vDir;
        in vec3  vRel;
        in vec2  vEn;
        in float vElev;
        in float vLevel;

        uniform int uMacroLevel;   // level whose texels are ~128 m, for material-scale slope

        // Gradient of the cached height field by central difference in TEXEL space. Band-limited by
        // construction -- a level cannot contain anything its own texels cannot represent -- which
        // is what retires the old `lod - 2` fudge. That existed because the marched normal was a
        // finite difference over 1.5 pixels against noise whose finest octave sat at a two-pixel
        // wavelength, so it aliased into streaks down every slope. There is nothing left to alias.
        vec2 pyrGrad(vec2 en, int lvl) {
            float s = pyrSpacingOf(lvl);
            float gx = pyrElev(en + vec2(s, 0.0), lvl) - pyrElev(en - vec2(s, 0.0), lvl);
            float gy = pyrElev(en + vec2(0.0, s), lvl) - pyrElev(en - vec2(0.0, s), lvl);
            return vec2(gx, gy) * heightScale / (2.0 * s);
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

            int lvl = clamp(int(vLevel + 0.5), pyrLodBase, pyrLodTop);
            // Elevation from the TEXTURE, not the interpolated vertex height. The pyramid stores
            // one octave finer than the vertices sample, so between vertices vElev deviates from
            // the true field by that octave -- once per vertex row. Materials thresholded on it
            // (beach sand, the seabed fade) printed that deviation as concentric bands around the
            // camera across every flat shore. The texture is the surface's ground truth; vElev
            // only positions the geometry.
            float elev = pyrElev(vEn, lvl);
            float altHit = elev * heightScale;

            vec2 g = pyrGrad(vEn, lvl);
            // Materials read a deliberately coarser slope than shading does. Micro slope saturates
            // with fine relief everywhere, which is why it must not be what decides where the rock
            // goes; ~128 m is the scale at which "this is a cliff" is a statement about the
            // landscape rather than about the last two texels.
            float slope = length(pyrGrad(vEn, clamp(max(lvl, uMacroLevel), pyrLodBase, pyrLodTop)));

            // Local frame at the fragment, not at the camera: over a ring several thousand
            // kilometres across the two are nowhere near parallel.
            vec3 up = dirW;
            vec3 e2 = normalize(east - up * dot(up, east));
            vec3 n2 = cross(up, e2);
            vec3 n = normalize(up - e2 * g.x - n2 * g.y);

            vec3 sd = dirW - camPos;
            vec4 fSample = sampleCube(fields, dirW);
            float baseElev = fSample.r * 2.0 - 1.0;
            float valley = sampleCube(rivers, dirW).r;
            float moisture = clamp(fSample.g, 0.0, 1.0);
            float temp = clamp(fSample.b - lapse * (max(0.0, elev) - max(0.0, baseElev)), 0.0, 1.0);

            // Material stack: biome base, rock on steep ground, snow where cold and shallow,
            // sand at the shore, wet dark soil in river valleys.
            vec3 biome = texture(lut, vec2(moisture, temp)).rgb;
            vec3 rock = mix(vec3(0.42, 0.38, 0.34), vec3(0.58, 0.55, 0.52),
                            clamp(0.5 + 0.5 * fbm(sd * 3.1, 0.0, 4.0, 4) / max(detailAmp, 1e-4), 0.0, 1.0));

            vec4 arch = sampleCube(archetypes, dirW);
            float rockBias = 0.30 - 0.16 * (arch.x + arch.w) + 0.10 * arch.y;
            vec3 color = mix(biome, rock, smoothstep(rockBias, rockBias + 0.30, slope));

            float snow = smoothstep(iceTemp + 0.10, iceTemp + 0.02, temp) * (1.0 - smoothstep(0.45, 0.85, slope));
            color = mix(color, vec3(0.94, 0.96, 0.99), snow);
            if (temp < iceTemp) color = iceColor.rgb;

            if (elev < beachLevel && temp >= iceTemp)
                color = mix(beachColor.rgb, color, smoothstep(0.5 * beachLevel, beachLevel, elev) * 0.5 + 0.5);

            if (temp >= iceTemp && valley > 0.01)
                color = mix(color, riverTint.rgb * 0.8, 0.35 * valley);

            // ---- ShoreWashSystem: wet sand -------------------------------------------------
            // The beach remembers the last wave. Wetness is a decaying field written by the wash,
            // so the dark band retreats with the water and dries from the top down instead of
            // being a static ring painted around the island.
            // Only above the waterline: below it the translucent water already accounts for how
            // the seabed looks, and darkening it twice turned the shallows to mud.
            float footM = pyrSpacingOf(lvl) * 6371000.0;
            // Only just above the waterline. The foam field covers half a kilometre around the
            // camera and a stray texel of it anywhere inland reads as a patch of surf sitting in
            // the middle of dry country.
            // Shore elevation from the fixed fine scale, not from this fragment's own LOD: the
            // fragment's level is chosen by distance, so a beach read as higher or lower purely
            // because of where the camera was, and the wet band crept up and down the sand as you
            // walked. Faded out where the cache can no longer resolve the coast at all.
            float shoreDetail = shoreDetailAt(vEn);
            if (oceanDebug == 1) {
                vec2 f = foamAt(vEn);
                vec3 d = elev > 0.0 ? vec3(0.15, 0.55, 0.15) : vec3(0.12, 0.16, 0.30);
                d = mix(d, vec3(0.0, 0.0, 1.0), clamp(f.g, 0.0, 1.0) * 0.6);
                d = mix(d, vec3(1.0, 0.0, 0.0), clamp(f.r, 0.0, 1.0));
                fragColor = vec4(d, 1.0);
                return;
            }
            float shoreElevM = pyrElev(vEn, pyrLevelAt(vEn, SHORE_SPACING)) * heightScale * 6371000.0;
            vec2 fw = (shoreElevM > 0.0 && shoreElevM < 3.0 && temp >= iceTemp && shoreDetail > 0.01)
                    ? foamAt(vEn) * shoreDetail : vec2(0.0);
            if (fw.g > 0.002) {
                float wet = clamp(fw.g, 0.0, 1.0);
                // Wet sand is darker and a little mirror-like at grazing angles.
                color *= mix(1.0, 0.72, wet);
                vec3 view = normalize(vRel);
                vec3 hv = normalize(sunWorld - view);
                float sheen = pow(max(dot(n, hv), 0.0), 70.0) * 0.35
                            + pow(1.0 - max(dot(-view, n), 0.0), 5.0) * 0.07;
                color += vec3(0.80, 0.86, 0.95) * (sheen * wet);
            }
            // Foam stranded above the waterline as the wash drains back out. Its lace is metre
            // scale, so it has to dissolve once a pixel spans more than a few metres or it beats
            // against the pixel grid into combs across the whole beach.
            // Tied to the wetness, which decays faster than dry sand forgets: foam can only be
            // where the water has recently been, so it retreats with the wash instead of building
            // a permanent white line at the high-water mark.
            float laceFade = (1.0 - smoothstep(1.5, 8.0, footM)) * smoothstep(0.06, 0.35, fw.g);
            if (fw.r > 0.05 && laceFade > 0.01) {
                float lace = clamp((fw.r - 0.05) * 1.1, 0.0, 1.0) * laceFade;
                lace *= 0.35 + 0.65 * (0.5 + 0.5 * gnoiseV(vec3(0.0),
                        nCoord(5, NS_STRAND, (vEn - pyrAnchorOff) * 6371000.0, uSeaTime * 0.15)));
                color = mix(color, vec3(0.90, 0.93, 0.95), clamp(lace, 0.0, 0.8));
            }

            // Seabed. The mesh continues below sea level (the water above it is translucent now),
            // and the biome palette stops applying down there -- no tundra on the sea floor. Sand
            // carries on from the beach and darkens into silt and rock with depth.
            if (elev < 0.0) {
                vec3 bed = mix(beachColor.rgb * 0.85, vec3(0.15, 0.19, 0.21),
                               smoothstep(0.0, -0.05, elev));
                color = mix(bed, color, 0.12);
            }

            float alt0 = cameraAltitude();
            // Shadow bias scaled to the sampling step and the local slope: over one texel the
            // height field can legitimately rise by slope*spacing, and a fixed 1 mm bias let that
            // count as an occluder. On near-flat wet sand at grazing incidence the result was
            // salt-and-pepper self-shadow acne along the whole waterline.
            float shBias = pyrSpacingOf(lvl) * (0.6 + 2.0 * length(g)) + 2e-7;
            float shadow = dist > 0.03 ? 1.0 : sunShadow(vEn, altHit + shBias, up, lvl);
            float amb = ambientAt(up);
            float shade = amb + (1.0 - amb) * max(dot(n, sunWorld), 0.0) * shadow;

            if (pyrDebug == 1) {
                fragColor = vec4(lodColor(vLevel) * (0.35 + 0.65 * shade), 1.0);
                return;
            }

            // Sky bounce so shadowed slopes stay blue-grey instead of black; moons take over as
            // the directional light once the sun is down.
            color = color * (vec3(shade) + moonLight(n, up))
                  + skyColor(reflect(normalize(vRel), n)) * (0.16 * max(dot(n, up), 0.0));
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
            gl_Position = uViewProj * vec4(vRel, 1.0);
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
                if (h > vFade) discard;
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
                if (uPropCutoff > 0.0 && sampled.a < uPropCutoff) discard;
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
            float amb = ambientAt(vUp) * occlusion;
            float shade = amb + (1.0 - amb) * lambert;
            vec3 color = albedo * shade + moonLight(n, vUp) * albedo;

            // Leaves are thin and translucent: lit from behind they glow rather than going black,
            // and that back-lit rim is most of what makes photographed foliage read as foliage.
            // Only textured models get it -- flat-shaded low-poly canopies have no thin parts.
            if (uPropTextured > 0.5) {
                float through = pow(max(dot(view, sunWorld), 0.0), 3.0) * (1.0 - lambert);
                color += albedo * vec3(0.55, 0.80, 0.35) * (through * 0.55 * (1.0 - amb));
            }

            // Sky bounce, so shaded sides pick up the same blue the terrain does.
            color += skyColor(reflect(view, n)) * (0.14 * max(dot(n, vUp), 0.0)) * albedo;
            // A weak sun glint, tightened by the roughness map. Wet-looking leaves catch the light.
            float gloss = (1.0 - roughness) * (1.0 - roughness);
            color += vec3(1.0) * (pow(max(dot(reflect(-sunWorld, n), -view), 0.0), 16.0) * gloss * 0.25 * lambert);

            float alt0 = cameraAltitude();
            fragColor = vec4(mix(color, hazeColor(normalize(vRel)), fogOf(dist, alt0, 0.0)), 1.0);
        }
        """;

    private const string Version = "#version 330 core\n";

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

    private static string TerrainFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + FoamGlsl + TerrainFragmentMain;

    private static string WaterFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + FoamGlsl + WaterMain;

    private static string PropVertexSource =>
        Version + FrameGlsl + PyramidGlsl + PropVertexMain;

    private static string PropFragmentSource =>
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + PropFragmentMain;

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
        double eyeAlt = Math.Max(2, options.EyeHeightMeters) / PlanetRadiusMeters;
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

        // Refresh the cache before drawing. It renders with its own program into its own
        // framebuffer, so the main pipeline state is re-established afterwards.
        if (!ReferenceEquals(planet, _pyramidPlanet)) { _pyramid.Invalidate(); _pyramidPlanet = planet; }
        _pyramid.Update(position, east, north, detailFrequency, lodBase, lodTop, prog =>
        {
            int L(string n) => _gl.GetUniformLocation(prog, n);
            BindTerrainTextures(L);
            _gl.Uniform3(L("camPos"), (float)position.X, (float)position.Y, (float)position.Z);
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
        });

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
        var sea = options.Sea ?? new SeaState();
        var tuning = options.Ocean ?? new OceanTuning();
        if (_waveSystem is null || _waveSeed != planet.Options.Seed || _waveSignature != sea.Signature)
        {
            _waveSystem = OceanWaveSystem.Build(planet.Options.Seed, 0x0CEA, sea);
            _waveSeed = planet.Options.Seed;
            _waveSignature = sea.Signature;
        }
        var waveA = new float[OceanWaveSystem.MaxWaves * 4];
        var waveB = new float[OceanWaveSystem.MaxWaves * 4];
        var noiseOff = new float[6 * 2];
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
        double[] noiseScales = { 0.045, 0.17, 0.06, 0.09, 0.42, 0.22 };
        for (int i = 0; i < noiseScales.Length; i++)
        {
            noiseOff[i * 2] = (float)Wrap(originE * noiseScales[i], NoisePeriod);
            noiseOff[i * 2 + 1] = (float)Wrap(originN * noiseScales[i], NoisePeriod);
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

        void SharedUniforms(GlProgram p)
        {
            BindTerrainTextures(p.L);
            _gl.ActiveTexture(TextureUnit.Texture2);
            _gl.BindTexture(TextureTarget.Texture2D, _texLut);
            _gl.Uniform1(p.L("lut"), 2);
            _gl.ActiveTexture(TextureUnit.Texture4);
            _gl.BindTexture(TextureTarget.Texture2DArray, _pyramid.Texture);
            _gl.Uniform1(p.L("pyramid"), 4);

            p.SetVec3("camPos", position);
            p.SetVec3("east", east);
            p.SetVec3("north", north);
            p.SetVec3("sunWorld", sun);
            p.SetFloat("heightScale", (float)heightScale);
            p.SetFloat("detailFreq", (float)detailFrequency);
            p.SetFloat("detailAmp", (float)options.DetailAmplitude);
            p.SetFloat("ridged", (float)Math.Clamp(options.DetailRidged, 0, 1));
            p.SetFloat("lapse", (float)planet.Options.TemperatureLapseRate);
            p.SetFloat("ambient", (float)options.Ambient);
            p.SetFloat("iceTemp", (float)Biomes.IceTemperature);
            p.SetFloat("beachLevel", 0.015f);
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
            _gl.Uniform2(p.L("uNoiseOff"), 6u, noiseOff.AsSpan());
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
            // Run-up follows the waves that drive it (a flat calm should barely wet the sand) and
            // is expressed in the terrain's own drawn metres, so exaggerating relief does not
            // leave the wash climbing a fraction of the beach it used to.
            double washReach = tuning.MaxRunupHeight * relief
                             * Math.Clamp(sea.SignificantHeightMeters / 2.0, 0.3, 2.2);
            p.SetFloat("uMaxWash", (float)washReach);
            p.SetFloat("uStorm", (float)Math.Clamp(sea.StormStrength, 0, 1));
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

            _gl.Uniform3(p.L("anchorCell"), (uint)MaxOctaves, anchorCell.AsSpan());
            _gl.Uniform3(p.L("anchorFrac"), (uint)MaxOctaves, anchorFrac.AsSpan());
            _gl.Uniform1(p.L("ampTab"), (uint)MaxOctaves, ContinuousTerrain.AmplitudeTable().AsSpan());
            _gl.Uniform3(p.L("warpCell"), warpCell[0], warpCell[1], warpCell[2]);
            _gl.Uniform3(p.L("warpFrac"), warpFrac[0], warpFrac[1], warpFrac[2]);
        }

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
        // The foam field draws at its own resolution into its own target; put the frame back.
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

        // ---- sky: colour only, the cleared depth (1.0) stays ----
        _gl.DepthFunc(DepthFunction.Always);
        _gl.DepthMask(false);
        _sky.Use();
        SharedUniforms(_sky);
        FullscreenUniforms(_sky);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        // ---- the clipmap, finest ring first -- land, and the seabed under the water ----
        _gl.DepthFunc(DepthFunction.Less);
        _gl.DepthMask(true);
        _terrain.Use();
        SharedUniforms(_terrain);
        _terrain.SetInt("uMacroLevel", HeightPyramid.LevelForSpacing(128.0 / PlanetRadiusMeters));
        _gl.UniformMatrix4(_terrain.L("uViewProj"), 1, false,
                           ViewProjection(right, up, forward, tanHalf, aspect).AsSpan());

        for (int level = lodBase; level <= lodTop; level++)
        {
            _terrain.SetInt("uLevel", level);
            float dE = 0, dN = 0;
            if (level > lodBase)
            {
                dE = pyrCentres[(level - 1) * 2] - pyrCentres[level * 2];
                dN = pyrCentres[(level - 1) * 2 + 1] - pyrCentres[level * 2 + 1];
            }
            _gl.Uniform2(_terrain.L("uInnerDelta"), dE, dN);
            _terrain.SetFloat("uMorph", level < lodTop ? 1f : 0f);
            _mesh.Draw(solid: level == lodBase);
        }

        // ---- props: instanced billboards standing on the mesh ----
        if (options.ShowProps && _props is not null)
        {
            _propRenderer ??= new PropRenderer(_gl);
            _propRenderer.Update(planet, options, position, _pyramid.Anchor, east, north);

            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Less);
            _gl.DepthMask(true);
            _props.Use();
            SharedUniforms(_props);
            _gl.UniformMatrix4(_props.L("uViewProj"), 1, false,
                               ViewProjection(right, up, forward, tanHalf, aspect).AsSpan());
            _props.SetFloat("uPropRange", (float)PropRenderer.RangeMeters);
            _propRenderer.Draw(
                h => _props.SetFloat("uModelHeight", h),
                (albedo, normal, arm, cutoff) =>
                {
                    _gl.ActiveTexture(TextureUnit.Texture10);
                    _gl.BindTexture(TextureTarget.Texture2D, albedo);
                    _gl.ActiveTexture(TextureUnit.Texture11);
                    _gl.BindTexture(TextureTarget.Texture2D, normal);
                    _gl.ActiveTexture(TextureUnit.Texture12);
                    _gl.BindTexture(TextureTarget.Texture2D, arm);
                    _props.SetInt("propAlbedo", 10);
                    _props.SetInt("propNormal", 11);
                    _props.SetInt("propArm", 12);
                    // A model whose maps failed to load falls back to flat material colour rather
                    // than sampling nothing.
                    _props.SetFloat("uPropTextured", albedo != 0 ? 1f : 0f);
                    _props.SetFloat("uPropCutoff", cutoff);
                });
            PropsDrawn = _propRenderer.InstanceCount;
        }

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
        _gl.ActiveTexture(TextureUnit.Texture5);
        _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
        _water.SetInt("depthTex", 5);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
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
        return true;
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
        _gl.ActiveTexture(TextureUnit.Texture7);
        _gl.BindTexture(TextureTarget.Texture2D, _texShore);
        _gl.Uniform1(location("shoreDist"), 7);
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

    private void EnsureTextures(Planet planet, double threshold)
    {
        if (ReferenceEquals(_texturePlanet, planet) && threshold == _textureThreshold && _texFields != 0)
            return;

        DeleteTextures();

        using (var fields = FieldTexture.BakeFields(planet, HydraulicErosion.For(planet)))
            _texFields = UploadTexture(fields);

        var smoothed = RiverGeometry.Smooth(planet.BuildRiverPolylines(threshold), planet.Options.Seed);
        using (var rivers = FieldTexture.BakeRivers(smoothed))
            _texRivers = UploadTexture(rivers);

        using (var lut = FieldTexture.BakeBiomeLut())
            _texLut = UploadTexture(lut);

        using (var archetypes = FieldTexture.BakeArchetypes(planet))
            _texArchetypes = UploadTexture(archetypes);

        using (var shore = FieldTexture.BakeShoreDistance(ShoreDistance.For(planet)))
            _texShore = UploadTexture(shore);

        _texturePlanet = planet;
        _textureThreshold = threshold;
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
        if (_texShore != 0) { _gl.DeleteTexture(_texShore); _texShore = 0; }
    }

    public void Dispose()
    {
        if (_texMoon != 0) _gl.DeleteTexture(_texMoon);
        if (_fboColor != 0) _gl.DeleteTexture(_fboColor);
        if (_fboDepth != 0) _gl.DeleteTexture(_fboDepth);
        if (_depthCopy != 0) _gl.DeleteTexture(_depthCopy);
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_copyFbo != 0) _gl.DeleteFramebuffer(_copyFbo);
        DeleteTextures();
        _mesh?.Dispose();
        _pyramid?.Dispose();
        _gl.DeleteVertexArray(_skyVao);
        _sky?.Dispose();
        _terrain?.Dispose();
        _water?.Dispose();
        _foam?.Dispose();
        _props?.Dispose();
        _foamField?.Dispose();
        _propRenderer?.Dispose();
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
