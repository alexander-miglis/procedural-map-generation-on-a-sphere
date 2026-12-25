using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The heightmap pyramid: the cache the clipmap mesh is built from (docs/PERMANENT-FIX.md).
///
/// Terrain used to be found by marching 26 octaves of noise per step, per pixel, which is both the
/// dominant cost and the source of every close-range sampling artifact -- geometry containing detail
/// finer than the renderer's sampling rate. This caches that height function into textures instead,
/// and each level is made with the detail that grids up to <see cref="Finer"/> levels below it can carry.
///
/// Structure is a camera-centred clipmap: level i covers a tangent square of half-extent
/// <c>Extent0 * 2^i</c> around the camera, all levels the same resolution, so cost per level is
/// constant and coarse levels cover enormous ground. That index is exactly what the vertex rings in
/// <see cref="ClipmapMesh"/> want, which is why the pyramid survived the rewrite unchanged in
/// spirit: it was always the right thing to build, it was simply feeding the wrong consumer.
///
/// A single global heightmap cannot work at planet scale (metre texels over an Earth is ~10^14
/// texels), which is why this is generated on demand around the camera and not baked. The noise
/// does not disappear; it moves from per-pixel-per-step to once per texel, which is the entire
/// point -- a texel is written once and then sampled by many vertices across many frames.
/// </summary>
public sealed class HeightPyramid : IDisposable
{
    /// <summary>
    /// Texels per side, per level. Twice <see cref="ClipmapMesh.Grid"/>, so every mesh vertex lands
    /// on a texel and the level still carries one octave of detail below the vertex spacing for the
    /// shading normal to pick up -- geometry down to what the mesh can carry, everything finer is
    /// material. This is not a free knob in the other direction either: a clipmap ties coverage to
    /// resolution, so a ring at ground distance d has texel spacing 2d/Res while the footprint that
    /// has to be resolved there is d*pixAng. The distance cancels, and Res below about 2/pixAng
    /// (~1250 at a 60 degree fov, before the 2x the mesh gives back) reads as chunky mid-field
    /// terrain no matter what the renderer does with it.
    /// </summary>
    public const int Res = 512;

    /// <summary>
    /// Level 0 has 0.5 m texels over +-128 m; each level doubles. The count is set by the top, not
    /// the bottom: the camera is allowed 30,000 km out (<see cref="CameraController"/>), where the
    /// horizon sits ~1.5 rad from the sub-camera point, so the coarsest ring must reach past that
    /// or the world visibly ends in a circle of bare sea. Level 17 spans +-2.6 rad (~65 km texels),
    /// comfortably past the horizon from anywhere the camera can get. (Its corners reach past the
    /// antipode; the fold-over is smooth and lands behind the limb, where the depth buffer hides it.)
    /// </summary>
    public const int Levels = 18;

    /// <summary>
    /// How many levels finer than its own texels the ground of a level is worked out. A level that knows no more than
    /// its texels can carry has another landscape than the next one: a cliff is as wide as the detail that breaks it up,
    /// so that in a coarser ring it is lower and further back. Walking to and fro then moved a whole rock face up
    /// and down, and the trees on it, as the rings passed over it. With the shape settled by detail well below the texels,
    /// the rings differ only in how closely they follow one and the same ground: at 4, a face stands within some ten pixels
    /// of where the next ring has it, instead of sixty.
    /// </summary>
    public const int Finer = 4;

    /// <summary>The octave the ground of a level is worked out to.</summary>
    public static double LodOf(int level, double detailFrequency)
        => Math.Max(0, Math.Log2(0.5 / (SpacingOf(level - Math.Min(level, Finer)) * detailFrequency)));

    private const double PlanetRadiusMeters = 6371000.0;
    private const double Level0SpacingMeters = 0.5;

    /// <summary>
    /// Re-anchor once the camera has travelled this far, in radians (~64 km). Everything the shader
    /// indexes is measured from the anchor as a float32, so the bound is set by the finest texels
    /// the offsets still have to resolve: at 0.01 rad a float32 step is ~1 cm against level 0's
    /// 0.5 m texels.
    /// </summary>
    private const double AnchorRange = 0.01;

    /// <summary>
    /// The coarsest level that is carried over to a new anchor as it is. The new one is put a whole number of its steps
    /// away from the old, so that this level and all finer ones have their texels in the same places as before. Hung on
    /// the camera itself, each came out on another grid, and every 64 km all the land gave a twitch.
    /// </summary>
    private const int Carried = 15;

    /// <summary>Marks a texel that has never been generated. Far below any real elevation.</summary>
    public const float NoData = -1e20f;

    private readonly GL _gl;
    private uint _texture;
    private uint _coast;
    private uint _fbo;
    private uint _program;
    private readonly uint _vao;
    private readonly Dictionary<string, int> _uniforms = new();

    // Snapped centre of each level, as (east, north) radians relative to the camera anchor, plus
    // the anchor those centres are measured from.
    private readonly double[] _centreE = new double[Levels];
    private readonly double[] _centreN = new double[Levels];
    private readonly bool[] _levelValid = new bool[Levels];
    private int _stale;     // levels that may be drawn as they are for some frames yet
    /// <summary>How many levels are made again in one frame because something on the ground has changed.</summary>
    private const int StalePerFrame = 2;
    private Vec3 _anchor;
    private bool _anchored;

    public string? CompileError { get; private set; }

    /// <summary>
    /// True when the last <see cref="Update"/> moved the anchor. Everything else that stores
    /// anchor-frame coordinates (the ocean foam field) has to discard its contents when this
    /// happens: the frame those coordinates were expressed in no longer exists.
    /// </summary>
    public bool AnchorMoved { get; private set; }

    public HeightPyramid(GL gl, string commonGlsl)
    {
        _gl = gl;
        _vao = gl.GenVertexArray();
        try { _program = BuildProgram(gl, commonGlsl); }
        catch (Exception ex) { CompileError = ex.Message; }
        Allocate();
    }

    /// <summary>Half-extent of a level, in radians of tangential offset.</summary>
    public static double ExtentOf(int level) =>
        Level0SpacingMeters / PlanetRadiusMeters * (Res * 0.5) * Math.Pow(2, level);

    /// <summary>Texel spacing of a level, in radians.</summary>
    public static double SpacingOf(int level) => 2.0 * ExtentOf(level) / Res;

    /// <summary>Finest level whose texel spacing is at least <paramref name="spacing"/> radians.</summary>
    public static int LevelForSpacing(double spacing)
    {
        int level = 0;
        while (level < Levels - 1 && SpacingOf(level) < spacing) level++;
        return level;
    }

    public uint Texture => _texture;

    /// <summary>
    /// The coast each texel was shaped by: signed metres to the waterline, and rockiness; then how
    /// bare with ash the ground is and how hot with lava. Written in
    /// the same draw as the height, so the surf and the shoreline can never disagree. Half floats
    /// hold the distance to a millimetre or so where the swash runs.
    /// </summary>
    public uint CoastTexture => _coast;
    public bool Ready => _program != 0;

    /// <summary>The generator, for whoever needs the same ground somewhere else (<see cref="GroundSurvey"/>).</summary>
    public uint Program => _program;

    private unsafe void Allocate()
    {
        _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, _texture);
        // Filled with a sentinel, NOT left undefined. An ungenerated texel used to read as height
        // zero, which is precisely sea level -- so any gap in generation rendered as a crisp square
        // of ocean sitting on the landscape. A sentinel makes "no data" distinguishable from "this
        // ground is at sea level"; the shader reads it as zero but only levels that were actually
        // generated this frame are ever drawn, so it should never be sampled.
        var blank = new float[Res * Res];
        Array.Fill(blank, NoData);
        fixed (float* p = blank)
        {
            _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.R32f,
                           Res, Res, Levels, 0, PixelFormat.Red, PixelType.Float, (void*)null);
            for (int level = 0; level < Levels; level++)
                _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, level, Res, Res, 1,
                                  PixelFormat.Red, PixelType.Float, p);
        }
        // Linear within a level; the mesh blends between levels itself.
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        _coast = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, _coast);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.Rgba16f,
                       Res, Res, Levels, 0, PixelFormat.Rgba, PixelType.Float, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        _fbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.DrawBuffers(2, new[] { DrawBufferMode.ColorAttachment0, DrawBufferMode.ColorAttachment1 });
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Regenerates whatever levels in <paramref name="lodBase"/>..<paramref name="lodTop"/> have
    /// gone stale for this camera position. Levels are snapped to their own texel grid, so a level
    /// only regenerates once the camera has actually crossed one of its texels -- coarse levels
    /// almost never do, and the cost concentrates in the small, cheap fine levels. Snapping is also
    /// what stops the cached grid from shimmering underfoot as the camera moves: without it every
    /// level would resample on a slightly shifted lattice.
    ///
    /// The snap is to TWICE the level's own texel spacing, not once. That is what makes the mesh
    /// crack-free: it guarantees a level's centre differs from the next coarser one by a whole
    /// number of coarse texels, so a fine ring's outer boundary vertices land exactly on the coarse
    /// ring's boundary vertices (and on their midpoints), and the morph can hand over with the two
    /// surfaces agreeing to the last bit rather than merely nearly.
    /// </summary>
    /// <param name="setUniforms">Callback that binds the terrain uniforms the generator shares
    /// with the main shader (anchors, fields, archetypes, ...) onto the given program.</param>
    /// <param name="stamp">Called for each level just made: level, its centre and the camera's
    /// place, both (east, north) from the anchor in radians.</param>
    public void Update(Vec3 camera, Vec3 east, Vec3 north, double detailFrequency,
                       int lodBase, int lodTop, Action<uint> setUniforms, bool force = false,
                       Action<int, double, double, double, double>? stamp = null)
    {
        if (_program == 0) return;

        // Everything is measured from the camera anchor the levels were built around. Re-anchor
        // once the camera has travelled far enough that the float32 offsets start to coarsen.
        AnchorMoved = false;
        if (!_anchored || (camera - _anchor).Length > AnchorRange)
        {
            if (_anchored && !force && (camera - _anchor).Length < 4 * AnchorRange) Reanchor(camera, east, north);
            else
            {
                _anchor = camera;
                force = true;
            }
            _anchored = true;
            AnchorMoved = true;
        }
        if (force) Invalidate();

        Vec3 delta = camera - _anchor;
        double offE = delta.Dot(east);
        double offN = delta.Dot(north);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.UseProgram(_program);
        setUniforms(_program);
        _gl.BindVertexArray(_vao);
        _gl.Viewport(0, 0, Res, Res);
        _gl.Disable(EnableCap.DepthTest);

        int fresh = 0, stale = StalePerFrame;
        for (int level = lodBase; level <= lodTop && level < Levels; level++)
        {
            double snap = 2.0 * SpacingOf(level);
            double wantE = Math.Round(offE / snap) * snap;
            double wantN = Math.Round(offN / snap) * snap;

            if (_levelValid[level] && wantE == _centreE[level] && wantN == _centreN[level]
                && ((_stale & (1 << level)) == 0 || stale-- <= 0)) continue;
            _stale &= ~(1 << level);

            _centreE[level] = wantE;
            _centreN[level] = wantN;

            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                                        _texture, 0, level);
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1,
                                        _coast, 0, level);
            // Asked only once for each: the answer does not change, and to give one the driver has to catch up first.
            if ((_checked & (1 << level)) == 0 && _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            {
                CompileError = $"pyramid level {level} framebuffer incomplete";
                continue;
            }

            _checked |= 1 << level;
            SetVec2(_program, "genCentre", (float)wantE, (float)wantN);
            SetVec2(_program, "genAnchorOff", (float)offE, (float)offN);
            SetFloat(_program, "genExtent", (float)ExtentOf(level));
            SetFloat(_program, "genRes", Res);
            SetFloat(_program, "genLod", (float)LodOf(level, detailFrequency));

            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            _levelValid[level] = true;
            fresh |= 1 << level;
        }

        // Then whatever is drawn over the natural ground, by a program of its own.
        for (int level = lodBase; stamp != null && level <= lodTop && level < Levels; level++)
            if ((fresh & (1 << level)) != 0) stamp(level, _centreE[level], _centreN[level], offE, offN);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private void Reanchor(Vec3 camera, Vec3 east, Vec3 north)
    {
        double step = 2.0 * SpacingOf(Carried);
        Vec3 gone = camera - _anchor;
        double e = Math.Round(gone.Dot(east) / step) * step, n = Math.Round(gone.Dot(north) / step) * step;
        double restE = gone.Dot(east) - e, restN = gone.Dot(north) - n;
        _anchor = camera * Math.Sqrt(1 - restE * restE - restN * restN) - east * restE - north * restN;
        for (int level = 0; level < Levels; level++)
        {
            double snap = 2.0 * SpacingOf(level);
            _centreE[level] = Math.Round((_centreE[level] - e) / snap) * snap;
            _centreN[level] = Math.Round((_centreN[level] - n) / snap) * snap;
            if (level > Carried) _levelValid[level] = false;
        }
        _echo?.Shift(e, n);
        _afar?.Shift(e, n);
    }

    /// <summary>
    /// Signed terrain elevation under a world point, read back from the cached level -- the same
    /// value the mesh displaces by, so anything the CPU decides from it (the status readout now,
    /// collision eventually) agrees exactly with the ground on screen. One 1x1 ReadPixels per call;
    /// cheap enough for once a frame, not for a loop.
    /// </summary>
    public unsafe float ReadHeight(int level, Vec3 camera, Vec3 east, Vec3 north)
    {
        if (_program == 0 || !_anchored || level < 0 || level >= Levels || !_levelValid[level])
            return NoData;

        Vec3 delta = camera - _anchor;
        double ext = ExtentOf(level);
        int x = (int)Math.Clamp(((delta.Dot(east) - _centreE[level]) / (2 * ext) + 0.5) * Res, 0, Res - 1);
        int y = (int)Math.Clamp(((delta.Dot(north) - _centreN[level]) / (2 * ext) + 0.5) * Res, 0, Res - 1);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                                    _texture, 0, level);
        float value = NoData;
        _gl.ReadPixels(x, y, 1, 1, PixelFormat.Red, PixelType.Float, &value);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        return value;
    }

    private GroundEcho? _echo, _afar;     // underfoot, and wide enough to see what one is flying at
    private const int Afar = 5;
    private int _checked;

    /// <summary>
    /// The same, as good as always without waiting for the card (<see cref="AskAround"/>): between the texels, as the
    /// shaders read it, so that it does not go up in steps.
    /// </summary>
    public float HeightHere(int level, Vec3 camera, Vec3 east, Vec3 north)
    {
        if (_program == 0 || !_anchored || level < 0 || level >= Levels || !_levelValid[level]) return NoData;
        Vec3 delta = camera - _anchor;
        return _echo?.At(delta.Dot(east), delta.Dot(north)) ?? ReadHeight(level, camera, east, north);
    }

    /// <summary>
    /// Asks for the heights that <see cref="HeightHere"/> will be asked for in the next frames. Best at the end of one:
    /// it sends the card to work on all there is.
    /// </summary>
    public void AskAround(int level, Vec3 camera, Vec3 east, Vec3 north)
    {
        if (_program == 0 || !_anchored || level < 0 || level >= Levels || !_levelValid[level]) return;
        Vec3 delta = camera - _anchor;
        double e = delta.Dot(east), n = delta.Dot(north), ext = ExtentOf(level);
        _echo ??= new GroundEcho(_gl);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, _texture, 0, level);
        _echo.Ask(level, _centreE[level], _centreN[level], ((e - _centreE[level]) / (2 * ext) + 0.5) * Res, ((n - _centreN[level]) / (2 * ext) + 0.5) * Res);
        if ((level += Afar) < Levels && _levelValid[level])
        {
            ext = ExtentOf(level);
            _afar ??= new GroundEcho(_gl);
            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, _texture, 0, level);
            _afar.Ask(level, _centreE[level], _centreN[level], ((e - _centreE[level]) / (2 * ext) + 0.5) * Res, ((n - _centreN[level]) / (2 * ext) + 0.5) * Res);
        }
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// How high one has to be by now to come over what lies ahead without haste: the highest of the ground that is reached
    /// in the next seconds, each less what one can still rise until then.
    /// </summary>
    /// <param name="pace">Of the camera, radii per second.</param>
    /// <param name="climb">How much one can rise in the first second. In two it is four times as much.</param>
    public double Looming(Vec3 camera, Vec3 east, Vec3 north, Vec3 pace, double climb)
    {
        if (_afar == null || !_anchored) return 0;
        Vec3 delta = camera - _anchor;
        double e = delta.Dot(east), n = delta.Dot(north), goE = pace.Dot(east), goN = pace.Dot(north), most = 0;
        for (int i = 1; i <= 25; i++)
        {
            double t = i * 0.1;
            if (_afar.At(e + goE * t, n + goN * t) is not { } height) break;
            most = Math.Max(most, height - climb * t * t);
        }
        return most;
    }

    /// <summary>All heights of one level, row by row from the south-west corner; empty if it has not been made.</summary>
    public unsafe float[] ReadLevel(int level)
    {
        if (_program == 0 || !_anchored || level < 0 || level >= Levels || !_levelValid[level]) return Array.Empty<float>();
        var all = new float[Res * Res];
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, _texture, 0, level);
        fixed (float* to = all) _gl.ReadPixels(0, 0, Res, Res, PixelFormat.Red, PixelType.Float, to);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        return all;
    }

    /// <summary>The place on the planet a texel of a level stands for. The generator's arithmetic, in doubles.</summary>
    public Vec3 PlaceOf(int level, int x, int y, Vec3 camera, Vec3 east, Vec3 north)
    {
        Vec3 delta = camera - _anchor;
        double ext = ExtentOf(level);
        double e = _centreE[level] + ((x + 0.5) / Res * 2 - 1) * ext - delta.Dot(east);
        double n = _centreN[level] + ((y + 0.5) / Res * 2 - 1) * ext - delta.Dot(north);
        double r = Math.Sqrt(e * e + n * n), half = Math.Sin(0.5 * r);
        return (camera * (1 - 2 * half * half) + (east * e + north * n) * (r > 1e-9 ? Math.Sin(r) / r : 1)).Normalized();
    }

    /// <summary>Centre offsets, flattened for upload as a vec2 array.</summary>
    public float[] Centres()
    {
        var flat = new float[Levels * 2];
        for (int i = 0; i < Levels; i++)
        {
            flat[i * 2] = (float)_centreE[i];
            flat[i * 2 + 1] = (float)_centreN[i];
        }
        return flat;
    }

    /// <summary>Camera point the level centres are measured from.</summary>
    public Vec3 Anchor => _anchor;

    /// <summary>Forces a full rebuild (the planet changed under the cache).</summary>
    public void Invalidate()
    {
        Array.Clear(_levelValid);
        _stale = 0;
        _echo?.Forget();
        _afar?.Forget();
    }

    /// <summary>
    /// What is built on the ground has changed, up to a level. All rings at once would hold a picture up, so they are
    /// made again some at a time, the finest first; until then they show what they did.
    /// </summary>
    public void Refresh(int levels) => _stale = (1 << Math.Min(levels, Levels)) - 1;

    private void SetFloat(uint program, string name, float v) => _gl.Uniform1(Location(program, name), v);
    private void SetVec2(uint program, string name, float x, float y) => _gl.Uniform2(Location(program, name), x, y);

    private int Location(uint program, string name)
    {
        if (_uniforms.TryGetValue(name, out int cached)) return cached;
        int loc = _gl.GetUniformLocation(program, name);
        _uniforms[name] = loc;
        return loc;
    }

    // The generator shares the main shader's entire terrain preamble -- uniforms, noise, elevAt --
    // so the cached height is by definition the same function the renderer would evaluate inline.
    // It only supplies its own main(). Sharing the source rather than copying it is what keeps the
    // two from drifting apart, which would show up as terrain that changes when a level regenerates.
    private const string GenMain = """
        layout(location = 0) out vec4 outHeight;
        layout(location = 1) out vec4 outCoast;

        uniform vec2  genCentre;
        uniform vec2  genAnchorOff;   // camera offset from the pyramid anchor, (east, north)
        uniform float genExtent;
        uniform float genRes;
        uniform float genLod;

        void main() {
            vec2 uv = gl_FragCoord.xy / genRes;
            // en is measured from the pyramid ANCHOR, because that is the frame the mesh indexes
            // in. elevAt wants an offset from the CAMERA, so the anchor offset comes off here.
            // Without this the two disagreed by exactly how far the camera had travelled since the
            // anchor was set: every level wrote its terrain at a displaced position, so the ground
            // slid sideways each time a level rebuilt and the landscape rolled like waves as you
            // walked. Both sides must agree on which point a texel means.
            vec2 en = genCentre + (uv * 2.0 - 1.0) * genExtent;
            vec3 sd = tangentToSphere(en - genAnchorOff);
            vec2 coast, fire;
            outHeight = vec4(elevAt(sd, genLod, TERRAIN_OCT, coast, fire), 0.0, 0.0, 1.0);
            outCoast = vec4(coast, fire);
        }
        """;

    private const string VertexSource = """
        #version 330 core
        void main() {
            vec2 c[3] = vec2[3](vec2(-1.0, -1.0), vec2(3.0, -1.0), vec2(-1.0, 3.0));
            gl_Position = vec4(c[gl_VertexID], 0.0, 1.0);
        }
        """;

    private uint BuildProgram(GL gl, string commonGlsl)
    {
        uint vs = Compile(gl, ShaderType.VertexShader, VertexSource);
        uint fs = Compile(gl, ShaderType.FragmentShader, commonGlsl + GenMain);
        uint program = gl.CreateProgram();
        gl.AttachShader(program, vs);
        gl.AttachShader(program, fs);
        gl.LinkProgram(program);
        gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException("pyramid link: " + gl.GetProgramInfoLog(program));
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
        return program;
    }

    private static uint Compile(GL gl, ShaderType type, string source)
    {
        uint id = gl.CreateShader(type);
        gl.ShaderSource(id, source);
        gl.CompileShader(id);
        gl.GetShader(id, ShaderParameterName.CompileStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException($"pyramid {type}: {gl.GetShaderInfoLog(id)}");
        return id;
    }

    public void Dispose()
    {
        if (_texture != 0) _gl.DeleteTexture(_texture);
        if (_coast != 0) _gl.DeleteTexture(_coast);
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_program != 0) _gl.DeleteProgram(_program);
        _echo?.Dispose();
        _afar?.Dispose();
        _gl.DeleteVertexArray(_vao);
    }
}
