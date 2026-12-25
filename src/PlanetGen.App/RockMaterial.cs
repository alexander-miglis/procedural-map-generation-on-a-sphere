using System.Text.Json;
using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// The photographed rock on the terrain: its texture arrays, the world-fixed frames it is projected
/// in, and the GLSL that samples it.
///
/// One photograph covers a few metres and the ground is seen from two metres to a hundred
/// kilometres, so a surface is drawn at the size that suits the pixel. Each rock exists at eight
/// sizes, four times apart; a pixel uses the one that suits its own footprint, over a fainter larger
/// one that gives the face its broad light and dark. No size is ever laid out as a plain tiling:
/// the plane is cut into triangles and every corner gets its own turned piece of the photograph.
///
/// A photograph says what a rock looks like, not how it breaks. The ledges of sandstone, the plates
/// of schist, the columns of basalt are drawn over it as families of joints, near enough to the eye
/// to be told apart.
///
/// Everything here is optional. With the files missing <see cref="Ready"/> stays false, the shader
/// skips the sampling and the terrain falls back to flat colours per rock type.
/// </summary>
public sealed class RockMaterial : IDisposable
{
    private const double PlanetRadiusMeters = 6371000.0;

    /// <summary>Array layers, in the order the shader numbers them.</summary>
    private static readonly string[] Types = { "granite", "sandstone", "basalt", "limestone", "schist", "scree", "turf",
                                              "sand", "ripples", "pebbles", "shells" };

    /// <summary>
    /// Size of the finest lattice in metres, the number of lattices, each twice the one before, and
    /// the number of cells after which their pattern starts over. The finest is for a face at arm's
    /// length; the coarsest, of 79 km, for a mountain range seen from orbit.
    /// Mirrored by ROCK_W0, ROCK_SIZES and ROCK_WRAP in the shader.
    /// </summary>
    private const double FinestLattice = 0.6;
    private const int Sizes = 18;
    private const double Wrap = 512.0;

    /// <summary>
    /// The projection needs a vertical, and the vertical turns as one travels. A frame that turned
    /// with the camera would drag the texture over the ground, so the planet is divided into
    /// patches about 1100 km across, each with one fixed frame, and every fragment uses the patch it
    /// lies in. The camera only ever sees into the few around it.
    /// </summary>
    private const int PatchCount = 400;
    private const int PatchesInUse = 4;

    private const TextureUnit AlbedoUnit = TextureUnit.Texture7;
    private const TextureUnit NormalUnit = TextureUnit.Texture13;

    private readonly GL _gl;
    private uint _albedo, _normal;
    private readonly float[] _mean = new float[Types.Length * 3];
    private readonly (Vec3 Up, Vec3 East, Vec3 North)[] _patches = new (Vec3, Vec3, Vec3)[PatchCount];
    private readonly int[] _nearest = new int[PatchesInUse];
    private readonly float[] _up = new float[PatchesInUse * 3];
    private readonly float[] _east = new float[PatchesInUse * 3];
    private readonly float[] _north = new float[PatchesInUse * 3];
    private readonly float[] _origin = new float[PatchesInUse * Sizes * 3];

    public bool Ready => _albedo != 0 && _normal != 0;

    /// <summary>Why the terrain is drawn without photographs, or null when they are in use.</summary>
    public string? Note { get; private set; }

    /// <summary>Loads the textures. The GL context must be current, as it is while drawing.</summary>
    public RockMaterial(GL gl)
    {
        _gl = gl;

        // A Fibonacci lattice: even cover with no special case at the poles.
        double golden = Math.PI * (3.0 - Math.Sqrt(5.0));
        for (int i = 0; i < PatchCount; i++)
        {
            double z = 1.0 - 2.0 * (i + 0.5) / PatchCount;
            double r = Math.Sqrt(1.0 - z * z);
            var up = new Vec3(r * Math.Cos(golden * i), r * Math.Sin(golden * i), z);
            Vec3.TangentFrame(up, out Vec3 east, out Vec3 north);
            _patches[i] = (up, east, north);
        }

        try
        {
            string? dir = FindAssets();
            if (dir is null) Note = "asset not found";
            else Load(dir);
        }
        catch (Exception ex)
        {
            Exception cause = ex.GetBaseException();   // the parallel decode wraps what went wrong
            Note = cause.GetType().Name + ": " + cause.Message;
            DeleteTextures();
        }
    }

    private static string? FindAssets()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "assets", "rock");
            if (File.Exists(Path.Combine(path, "manifest.json"))) return path;
        }
        return null;
    }

    private void Load(string dir)
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "manifest.json")));
        var albedo = new byte[Types.Length][];
        var normal = new byte[Types.Length][];
        var sizes = new int[Types.Length * 2];
        for (int i = 0; i < Types.Length; i++)
        {
            JsonElement mean = manifest.RootElement.GetProperty(Types[i]).GetProperty("meanAlbedo");
            for (int c = 0; c < 3; c++) _mean[i * 3 + c] = Math.Max(0.02f, (float)mean[c].GetDouble());
        }

        // Side by side, because this happens inside the first frame and one after another they would
        // hold it up.
        Parallel.For(0, Types.Length * 2, k =>
        {
            JsonElement entry = manifest.RootElement.GetProperty(Types[k / 2]);
            string file = entry.GetProperty(k % 2 == 0 ? "albedo" : "normal").GetString()!;
            byte[] pixels = Decode(Path.Combine(dir, file), out sizes[k]);
            if (k % 2 == 0) albedo[k / 2] = pixels; else normal[k / 2] = pixels;
        });
        int size = sizes[0];
        if (sizes.Any(s => s != size)) throw new InvalidDataException("rock textures differ in size");

        // Height travels with the colour, because the blending wants it wherever the colour is
        // wanted, and the slopes alone fit two channels.
        var slopes = new byte[size * size * 2];
        _albedo = Allocate(size, InternalFormat.Rgba8);
        _normal = Allocate(size, InternalFormat.RG8);
        for (int layer = 0; layer < Types.Length; layer++)
        {
            byte[] a = albedo[layer], n = normal[layer];
            for (int p = 0; p < size * size; p++)
            {
                a[p * 4 + 3] = n[p * 4 + 2];
                slopes[p * 2] = n[p * 4];
                slopes[p * 2 + 1] = n[p * 4 + 1];
            }
            Upload(_albedo, size, layer, PixelFormat.Rgba, a);
            Upload(_normal, size, layer, PixelFormat.RG, slopes);
        }
        foreach (uint texture in new[] { _albedo, _normal })
        {
            _gl.BindTexture(TextureTarget.Texture2DArray, texture);
            _gl.GenerateMipmap(TextureTarget.Texture2DArray);
        }
        _gl.BindTexture(TextureTarget.Texture2DArray, 0);
    }

    /// <summary>
    /// Decodes to tightly packed RGBA whatever layout the decoder prefers. The alpha type is opaque
    /// so that nothing is premultiplied: these are numbers as much as colours.
    /// </summary>
    private static byte[] Decode(string path, out int size)
    {
        using SKCodec codec = PictureFile.Open(path) ?? throw new InvalidDataException(Path.GetFileName(path));
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        if (info.Width != info.Height) throw new InvalidDataException(Path.GetFileName(path) + " is not square");
        SKCodecResult result = codec.GetPixels(info, out byte[] pixels);
        if (result != SKCodecResult.Success) throw new InvalidDataException($"{Path.GetFileName(path)}: {result}");
        size = info.Width;
        return pixels;
    }

    private unsafe uint Allocate(int size, InternalFormat format)
    {
        uint texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)format, (uint)size, (uint)size, (uint)Types.Length, 0,
                       format == InternalFormat.RG8 ? PixelFormat.RG : PixelFormat.Rgba,
                       PixelType.UnsignedByte, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);

        // Core only since GL 4.6 but present on every desktop driver for twenty years. Where it is
        // missing the call sets an error flag and changes nothing.
        const int MaxAnisotropyLimit = 0x84FF, Anisotropy = 0x84FE;
        _gl.GetFloat((GetPName)MaxAnisotropyLimit, out float most);
        if (_gl.GetError() == GLEnum.NoError && most > 1f)
            _gl.TexParameter(TextureTarget.Texture2DArray, (TextureParameterName)Anisotropy, Math.Min(8f, most));
        return texture;
    }

    private unsafe void Upload(uint texture, int size, int layer, PixelFormat format, byte[] pixels)
    {
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (byte* p = pixels)
            _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, layer, (uint)size, (uint)size, 1,
                              format, PixelType.UnsignedByte, p);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
    }

    /// <summary>
    /// Binds the textures and says where the camera stands in every lattice. The products here run
    /// to millions of metres and are taken in double; only the remainder after whole patterns
    /// reaches the shader. That is what pins the rock to the ground.
    /// </summary>
    public void SetUniforms(Func<string, int> location, Vec3 camera)
    {
        _gl.ActiveTexture(AlbedoUnit);
        _gl.BindTexture(TextureTarget.Texture2DArray, _albedo);
        _gl.ActiveTexture(NormalUnit);
        _gl.BindTexture(TextureTarget.Texture2DArray, _normal);
        // Set even without textures: two samplers of different kinds left on unit 0 make every draw
        // with the program an error.
        _gl.Uniform1(location("rockAlbedo"), AlbedoUnit - TextureUnit.Texture0);
        _gl.Uniform1(location("rockSlopes"), NormalUnit - TextureUnit.Texture0);
        _gl.Uniform1(location("uRockOn"), Ready ? 1f : 0f);
        _gl.Uniform3(location("rockMean"), (uint)Types.Length, _mean.AsSpan());

        FindNearest(camera);
        for (int slot = 0; slot < PatchesInUse; slot++)
        {
            var patch = _patches[_nearest[slot]];
            Put(_up, slot, patch.Up);
            Put(_east, slot, patch.East);
            Put(_north, slot, patch.North);
            var at = new Vec3(camera.Dot(patch.East), camera.Dot(patch.North), camera.Dot(patch.Up)) * PlanetRadiusMeters;
            double cell = FinestLattice;
            for (int i = 0; i < Sizes; i++, cell *= 2.0)
                Put(_origin, slot * Sizes + i, new Vec3(Remainder(at.X / cell), Remainder(at.Y / cell), Remainder(at.Z / cell)));
        }
        _gl.Uniform3(location("rockUp"), PatchesInUse, _up.AsSpan());
        _gl.Uniform3(location("rockEast"), PatchesInUse, _east.AsSpan());
        _gl.Uniform3(location("rockNorth"), PatchesInUse, _north.AsSpan());
        _gl.Uniform3(location("rockOrigin"), PatchesInUse * Sizes, _origin.AsSpan());

        static double Remainder(double x) => x - Math.Floor(x / Wrap) * Wrap;
        static void Put(float[] into, int i, Vec3 v)
        {
            into[i * 3] = (float)v.X;
            into[i * 3 + 1] = (float)v.Y;
            into[i * 3 + 2] = (float)v.Z;
        }
    }

    /// <summary>The patches whose centres lie closest to the camera, in no particular order.</summary>
    private void FindNearest(Vec3 camera)
    {
        Span<double> facing = stackalloc double[PatchesInUse];
        facing.Fill(-2.0);
        for (int i = 0; i < PatchCount; i++)
        {
            int last = 0;
            for (int k = 1; k < PatchesInUse; k++)
                if (facing[k] < facing[last]) last = k;
            double here = _patches[i].Up.Dot(camera);
            if (here > facing[last]) (facing[last], _nearest[last]) = (here, i);
        }
    }

    private void DeleteTextures()
    {
        if (_albedo != 0) _gl.DeleteTexture(_albedo);
        if (_normal != 0) _gl.DeleteTexture(_normal);
        _albedo = _normal = 0;
    }

    public void Dispose() => DeleteTextures();

    /// <summary>
    /// What the ground is made of at a place, and its colours without the photographs. The terrain,
    /// the caves cut into it, and the stones and grass lying on it all ask here, so that they agree.
    /// Needs the frame, noise, pyramid and shading sources ahead of it.
    /// </summary>
    public const string Kinds = """

        // ================= What the ground is made of ========================================
        const int GRANITE = 0, SANDSTONE = 1, BASALT = 2, LIMESTONE = 3, SCHIST = 4, SCREE = 5;
        const int TURF = 6;                 // not a rock: the soil and plants between them
        const int SAND = 7, RIPPLES = 8, PEBBLES = 9, SHELLS = 10;      // nor these: what the sea leaves

        // Colour of each rock seen from far enough for its photograph to average out, and a second
        // shade it drifts to. These keep the types apart at any distance.
        const vec3 ROCK_TINT[6] = vec3[](
            vec3(0.645, 0.592, 0.56), vec3(0.70, 0.515, 0.365), vec3(0.33, 0.328, 0.34),
            vec3(0.835, 0.79, 0.68), vec3(0.375, 0.395, 0.36), vec3(0.50, 0.48, 0.45));
        const vec3 ROCK_SHADE[6] = vec3[](
            vec3(0.635, 0.55, 0.50), vec3(0.64, 0.42, 0.295), vec3(0.36, 0.325, 0.30),
            vec3(0.77, 0.72, 0.62), vec3(0.42, 0.42, 0.375), vec3(0.44, 0.42, 0.40));

        vec3 rockTint(int type, float broad) {
            return mix(ROCK_TINT[type], ROCK_SHADE[type], clamp(0.35 + 1.1 * broad, 0.0, 1.0))
                 * (1.0 + 0.10 * broad);
        }

        // What the bedrock is varies over tens of kilometres: granite, sandstone in dry country,
        // dark volcanics, chalk, folded schist. Same lattice as the massif mask, read from two
        // unrelated parts of it. Returns the two likeliest and how far ahead the first is, in
        // roughly metres of ground to the contact between them.
        float rockTypes(vec3 sdV, float moisture, float temp, float fire, vec2 stray, out int first, out int second) {
            vec3 at = macroFrac[0] + (OCT_ROT * sdV) * MACRO_FREQ[0];
            float lith = gnoiseV(macroCell[0] + vec3(37.0, 11.0, 5.0), at);
            float fold = gnoiseV(macroCell[0] + vec3(-53.0, 29.0, 71.0), at);
            // The ceilings say who gives way where two would apply. They stand further apart than the
            // stray reaches, or whole countries would be a mosaic of both.
            // Each rock strays its own way, or two that moved together would meet in a clean line.
            float s[5];
            s[GRANITE] = 0.0;
            s[SANDSTONE] = min(min(0.40 - moisture, temp - 0.30) * 2.0e5, 7000.0) + stray.x + stray.y;
            s[BASALT] = min((lith - 0.18) * 7.0e4, 11000.0) - stray.x - stray.y;
            // Whatever the country is made of, a volcano stands on it in lava of its own.
            s[BASALT] = max(s[BASALT], (fire - 0.16) * 5.0e4);
            s[LIMESTONE] = min((-0.20 - lith) * 7.0e4, 11000.0) + 0.4 * stray.x - stray.y;
            s[SCHIST] = min((fold - 0.10) * 7.0e4, 3000.0) - 0.4 * stray.x + stray.y;
            first = 0;
            for (int i = 1; i < 5; i++) if (s[i] > s[first]) first = i;
            second = first == 0 ? 1 : 0;
            for (int i = 1; i < 5; i++) if (i != first && s[i] > s[second]) second = i;
            return s[first] - s[second];
        }

        // Volcanic ground: cinder and lava rock, black where it is new, rust red where the iron in it
        // has weathered. It comes in tongues and patches, never as an even wash.
        float ashAt(float fire, float broad, float grit) { return smoothstep(0.18, 0.62, fire + 0.30 * broad + 0.12 * grit); }
        vec3 cinderTint(float fire, float broad) {
            return mix(vec3(0.150, 0.142, 0.148), vec3(0.33, 0.20, 0.150), smoothstep(0.05, 0.75, broad + 0.35 - 0.5 * fire));
        }

        // The bedrock seen from far enough for its photograph to average out.
        vec3 bedrock(vec3 sdV, float moisture, float temp, float fire, float broad) {
            int a, b;
            float lead = rockTypes(sdV, moisture, temp, fire, vec2(0.0, 700.0 * broad), a, b);
            vec3 rock = mix(rockTint(b, broad), rockTint(a, broad), smoothstep(-60.0, 60.0, lead));
            return mix(rock, cinderTint(fire, broad), ashAt(fire, broad, 0.0));
        }

        // A beach is ground from the rocks behind it, and in warm water from coral and shells. What it is
        // made of follows from those, with stretches of several hundred metres to a few kilometres where
        // the swell has left stones instead of sand. `region` is noise of that size.
        vec3 beachTint(int rock, float temp, float region, out float stony, out float coral) {
            float warm = smoothstep(0.55, 0.75, temp), cool = 1.0 - smoothstep(0.30, 0.52, temp);
            vec3 c;
            coral = 0.0;
            if (rock == SANDSTONE) { c = vec3(0.82, 0.64, 0.43); stony = 0.02; }
            else if (rock == BASALT) { c = vec3(0.285, 0.272, 0.275); stony = 0.26; }
            // Chalk leaves its flints; in the tropics limestone is an old reef, and the beach a young one.
            else if (rock == LIMESTONE) { c = mix(vec3(0.76, 0.70, 0.59), vec3(0.85, 0.81, 0.73), warm); stony = mix(0.46, 0.22, warm); coral = warm; }
            else if (rock == SCHIST) { c = vec3(0.63, 0.595, 0.52); stony = 0.36; }
            else { c = mix(vec3(0.70, 0.635, 0.52), vec3(0.835, 0.735, 0.555), smoothstep(0.35, 0.65, temp)); stony = 0.12; }
            // White beaches lie wherever a reef stands off a warm shore: on well over half of the tropical
            // coasts, and here and there between the black ones of a volcanic island.
            float reef = warm * (rock == BASALT ? smoothstep(0.08, 0.20, region) : smoothstep(-0.10, 0.02, region));
            c = mix(c, vec3(0.905, 0.865, 0.775), 0.92 * reef);
            coral = max(coral, reef);
            stony += 0.95 * region * (1.0 - 0.6 * coral) + 0.22 * cool;
            return c;
        }

        // The climate's colours are those of a map. Ground between rocks is thin soil and dead
        // grass: olive where it rains, straw where it does not, and browner the nearer the rock.
        float desertOf(vec3 biome) { return smoothstep(0.02, 0.08, biome.r - biome.g); }
        vec3 soilTint(vec3 biome, float moisture, float temp, float bare, float steep, float broad) {
            // Desert sand is a ground colour already.
            float desert = desertOf(biome);
            // Nor does anything that grows have the mint and teal of a map.
            biome = mix(biome, vec3(max(biome.r, 0.68 * biome.g), biome.g, min(biome.b, 0.52 * biome.g)),
                        smoothstep(0.01, 0.08, biome.g - biome.r));
            vec3 soil = mix(vec3(0.56, 0.50, 0.40), vec3(0.36, 0.36, 0.22), smoothstep(0.15, 0.65, moisture + 0.10 * broad));
            const vec3 LUMA = vec3(0.3, 0.6, 0.1);
            // Up in the cold it is grit and lichen, and greyer.
            float cold = 1.0 - smoothstep(iceTemp + 0.06, iceTemp + 0.24, temp);
            soil = mix(soil, vec3(0.52, 0.50, 0.44), 0.8 * cold);
            soil *= mix(1.0, dot(biome, LUMA) / dot(soil, LUMA), 0.5);
            float thin = max(smoothstep(0.0, 0.5, bare), smoothstep(0.10, 0.50, steep));
            biome = mix(biome, soil * mix(vec3(1.0), vec3(0.92, 0.86, 0.81), smoothstep(0.05, 0.6, bare)), (0.6 + 0.3 * thin) * (1.0 - 0.7 * desert));
            // Dry patches and damp ones, hundreds of metres across.
            return biome * mix(mix(vec3(0.93, 0.98, 0.94), vec3(1.07, 1.01, 0.96), clamp(0.5 + 1.2 * broad, 0.0, 1.0)), vec3(1.0), desert);
        }
        """;

    /// <summary>
    /// The sampling. Needs <see cref="Kinds"/> and what that needs ahead of it.
    /// </summary>
    public const string Glsl = """
        // ================= Rock ==============================================================
        const float ROCK_R = 6371000.0;
        const int ROCK_SIZES = 18;
        const int ROCK_WRAP = 512;          // cells after which every lattice starts over
        const float ROCK_W0 = 0.6;          // finest lattice, metres; each next one is twice as large
        // Pixels a lattice cell is spread over, on average, up close and from afar. A photograph covers
        // a little more than a cell and has 1024 texels, so its features stay small against the
        // mountain: at one texel a pixel a crack is as wide as a gully and the mountain looks like a
        // stone held in the hand. Limestone is a picture of blocks, which the eye measures the rest by,
        // so on a mountainside it is drawn finer still.
        const vec2 ROCK_RES[11] = vec2[](vec2(440.0, 440.0), vec2(440.0, 440.0), vec2(440.0, 440.0),
            vec2(440.0, 300.0), vec2(440.0, 440.0), vec2(440.0, 440.0), vec2(440.0, 440.0),
            vec2(440.0, 440.0), vec2(440.0, 440.0), vec2(440.0, 440.0), vec2(440.0, 440.0));
        const float ROCK_CUT = 0.8;         // photographs per cell
        const float ROCK_LINGER = 0.22;     // strength of the larger size behind the one in use

        uniform sampler2DArray rockAlbedo;  // rgb colour, a height (0.5 = the average surface)
        uniform sampler2DArray rockSlopes;  // tangent normal x, y; y points up the picture
        uniform float uRockOn;
        uniform float uRockSize;            // how large the rock's features are drawn
        uniform float uRockRelief;          // how deep its relief is lit
        uniform vec3  rockMean[11];
        uniform vec3  rockUp[4];            // the patches of fixed frame around the camera
        uniform vec3  rockEast[4];
        uniform vec3  rockNorth[4];
        uniform vec3  rockOrigin[72];       // camera's surface point in each patch's lattices, cells

        // The photograph a rock uses up close, and the one it uses once it is drawn hundreds of
        // metres across. Stones look like stones at any size, so a fan of scree turns into a heap of
        // boulders; what it shows from afar is grain. Schist shows its layers, not its lichen, and a
        // mountain of limestone is a cracked wall, not a pile of its blocks.
        const int ROCK_NEAR[11] = int[](GRANITE, SANDSTONE, BASALT, LIMESTONE, SCHIST, SCREE, TURF, SAND, RIPPLES, PEBBLES, SHELLS);
        const int ROCK_FAR[11] = int[](GRANITE, SANDSTONE, BASALT, GRANITE, SANDSTONE, SCHIST, TURF, SAND, RIPPLES, PEBBLES, SHELLS);

        // Doublings of the finest lattice at which each rock's ladder of sizes starts. The granite
        // and limestone scans cover more ground than the others, so theirs starts lower.
        const int ROCK_FIRST[11] = int[](0, 1, 1, 0, 1, 1, 1, 2, 2, 2, 2);

        // How far up that ladder each may go. A cliff has cracks of every size, but a pebble drawn four
        // times as large is a boulder: what lies on a beach keeps its size and fades instead.
        const float ROCK_MOST[11] = float[](6.999, 6.999, 6.999, 6.999, 6.999, 6.999, 6.999, 1.3, 1.0, 0.3, 1.0);

        // How much of each photograph's contrast is used, up close and from afar, and how much of its
        // colour. The basalt is nearly one grey; limestone keeps its joints but is a pale rock, and
        // at full contrast a range of it is pepper and salt.
        const vec3 ROCK_DEPTH[11] = vec3[](
            vec3(0.88, 0.82, 0.7), vec3(1.0, 0.8, 0.8), vec3(1.25, 1.1, 0.7), vec3(0.95, 0.70, 1.0),
            vec3(1.05, 0.95, 0.3), vec3(1.0, 0.8, 0.8), vec3(1.0, 1.0, 1.0),
            vec3(1.0, 1.0, 0.5), vec3(1.0, 1.0, 0.3), vec3(1.0, 1.0, 1.0), vec3(1.0, 1.0, 0.7));

        // How far each piece of a photograph may be turned from the lie of the beds. Rocks without
        // beds are turned any way at all.
        const float ROCK_TURN[11] = float[](3.14, 0.17, 3.14, 3.14, 0.30, 3.14, 3.14, 3.14, 0.22, 3.14, 3.14);

        // The three families of joints that break each rock up, the beds last: how fast their count
        // runs along the patch's axes, in quarters per cell. Whole quarters, because the lattice
        // starts over every 512 cells and the count has to come out whole there. The beds dip, because
        // beds that lie level draw contour lines round every mountain.
        const mat3 ROCK_JOINTS[5] = mat3[](
            mat3( 2.0, 1.0, 0.0,  -1.0, 2.0, 1.0,   1.0, -1.0, 3.0),    // granite
            mat3( 1.0, 1.0, 0.0,  -1.0, 1.0, 0.0,   1.0, -1.0, 4.0),    // sandstone
            mat3( 1.0, 1.0, 0.0,  -1.0, 1.0, 0.0,   1.0,  0.0, 3.0),    // basalt
            mat3( 2.0, 1.0, 0.0,  -1.0, 2.0, 0.0,  -1.0,  1.0, 3.0),    // limestone
            mat3( 1.0, 1.0, 0.0,   0.0, 1.0, 2.0,   4.0, -3.0, 5.0));   // schist
        const int ROCK_BREAK[5] = int[](3, 1, 3, 1, 1);    // doublings of the smaller of its two sizes
        // Width of a joint in spacings, its darkness, how far beds step out as ledges, how worn the
        // edges are.
        const vec4 ROCK_FORM[5] = vec4[](
            vec4(0.012, 0.50, 0.10, 0.25), vec4(0.030, 0.48, 0.80, 0.25), vec4(0.040, 0.45, 0.0, 0.25),
            vec4(0.018, 0.45, 0.30, 0.35), vec4(0.030, 0.45, 0.45, 0.05));

        // A point's place in the rock lattices, worked out once per fragment.
        struct RockPlace {
            int  patch_;
            vec3 rel;       // metres from the eye, along the patch's axes
            vec3 climb;     // metres from the camera's surface point up to the eye, likewise
            vec3 dx, dy;    // change per pixel, metres
            vec3 n;         // which way the ground faces
            vec3 w;         // projection weights for the east, north and up faces
            float foot;     // metres a pixel covers, facing it
        };

        struct RockTexel {
            vec3  shade;    // multiplier on the rock's colour, averaging 1
            float height;   // -0.5 .. 0.5 about the average surface
            vec3  slope;    // gradient of that height along the patch's axes, metre per metre
        };

        // Where this fragment lies in the rock lattices. `n` is the lie of the wall, `fray` some
        // noise along the ground, `rel` its place from the eye in planet radii, `foot` metres to a pixel.
        RockPlace rockPlace(vec3 rel, vec3 dirW, vec3 n, float foot, float alt0, vec3 fray, vec3 relX, vec3 relY) {
            RockPlace p;
            // The patch whose centre is nearest, as seen from a point a few hundred metres off to a
            // side that varies: the one place where the photographs do not line up is then not a
            // straight cut either. The patches come in no fixed order, so nothing here may go by it.
            float best = -2.0;
            p.patch_ = 0;
            for (int i = 0; i < 4; i++) {
                float c = dot(dirW, rockUp[i]) + dot(fray, rockUp[i]) * 8e-5;
                if (c > best) { best = c; p.patch_ = i; }
            }
            mat3 axes = mat3(rockEast[p.patch_], rockNorth[p.patch_], rockUp[p.patch_]);
            // Metres from the eye, along the patch's axes, then the eye's own height above the
            // sphere. Kept apart so that neither is rounded to the size of the other.
            p.rel = (rel * axes) * ROCK_R;
            p.climb = (camPos * axes) * (alt0 * ROCK_R);
            p.dx = (relX * axes) * ROCK_R;
            p.dy = (relY * axes) * ROCK_R;
            p.foot = foot;
            p.n = n * axes;
            vec3 a = abs(p.n);
            a = a * a * a;
            a = max(a * a / dot(a, a) - 0.04, 0.0);
            p.w = a / (a.x + a.y + a.z);
            return p;
        }

        vec3 rockToWorld(RockPlace p, vec3 v) {
            return rockEast[p.patch_] * v.x + rockNorth[p.patch_] * v.y + rockUp[p.patch_] * v.z;
        }

        uint rockHash(uint h, int v) {
            h = (h ^ uint(v) * 0x9E3779B9u) * 0x85EBCA6Bu;
            h = (h ^ (h >> 15)) * 0xC2B2AE35u;
            return h ^ (h >> 13);
        }

        // Four independent numbers in 0..1 out of one hash.
        vec4 rockUnits(uint h) {
            return vec4((uvec4(h) >> uvec4(0u, 8u, 16u, 24u)) & 255u) / 255.0;
        }

        // Coordinates in one lattice, cells.
        vec3 rockLattice(RockPlace p, int size) {
            float cell = ROCK_W0 * exp2(float(size));
            return rockOrigin[p.patch_ * ROCK_SIZES + size] + mod(p.climb / cell, float(ROCK_WRAP)) + p.rel / cell;
        }

        // One photograph on one of the three planes. `a` is the lattice coordinate on that plane
        // with its second axis pointing down the picture. Returns the slope along those axes.
        //
        // The plane is cut into triangles and each corner has a piece of the photograph to itself,
        // shifted and turned. Of the three around a point the furthest is let go of, so there are
        // never more than two to read and mostly one.
        vec2 rockPlane(int layer, vec2 a, vec2 ax, vec2 ay, float w, float tip, float turn, uint salt,
                       bool sloped, inout RockTexel t) {
            vec2 skew = vec2(a.x - 0.5 * a.y, a.y);
            vec2 cell = floor(skew), f = skew - cell;
            float far = step(1.0, f.x + f.y);
            vec3 near = far > 0.5 ? vec3(f.x + f.y - 1.0, 1.0 - f.y, 1.0 - f.x) : vec3(1.0 - f.x - f.y, f.x, f.y);
            near -= min(near.x, min(near.y, near.z));
            near *= near * near;
            near /= max(near.x + near.y + near.z, 1e-9);

            vec4 sum = vec4(0.0);
            vec2 slope = vec2(0.0);
            float squares = 0.0;
            for (int i = 0; i < 3; i++) {
                if (near[i] < 0.04) continue;
                vec2 id = cell + (i == 0 ? vec2(far) : i == 1 ? vec2(1.0, 0.0) : vec2(0.0, 1.0));
                // Named so that a corner keeps its name when the lattice starts over in either
                // direction.
                uint h = rockHash(rockHash(salt, (2 * int(id.x) + int(id.y)) & (2 * ROCK_WRAP - 1)), int(id.y) & (ROCK_WRAP - 1));
                vec4 r = rockUnits(h);
                float angle = tip + turn * (2.0 * r.z - 1.0), c = cos(angle), s = sin(angle);
                mat2 m = mat2(c, s, -s, c) * ROCK_CUT;
                vec3 at = vec3(m * (a - vec2(id.x + 0.5 * id.y, id.y)) + r.xy + 0.37 * r.w, float(layer));
                vec2 gx = m * ax, gy = m * ay;
                vec4 texel = textureGrad(rockAlbedo, at, gx, gy) - vec4(rockMean[layer], 0.5);
                // The higher stone wins, so two pieces meet along cracks and not in a double image.
                float part = near[i] * exp2(7.0 * texel.a);
                sum += part * texel;
                squares += part * part;
                if (sloped) {
                    vec2 n = textureGrad(rockSlopes, at, gx, gy).rg * 2.0 - 1.0;
                    // Height falls towards the side the normal leans to; the picture's y runs against v.
                    n = vec2(-n.x, n.y) / sqrt(max(1.0 - dot(n, n), 0.15));
                    slope += part * vec2(c * n.x + s * n.y, c * n.y - s * n.x);
                }
            }
            // Averaging unrelated pictures washes them out. Dividing by the root of the squares
            // instead of by the sum leaves the blend the contrast each of them had.
            float k = w / sqrt(max(squares, 1e-12));
            t.shade += k * sum.rgb;
            t.height += k * sum.a;
            return k * slope;
        }

        // One rock at one of its sizes. `t.shade` averages 0 here.
        RockTexel rockSolid(int type, int rung, bool sloped, RockPlace p) {
            int layer = rung >= 3 ? ROCK_FAR[type] : ROCK_NEAR[type];
            int size = ROCK_FIRST[type] + 2 * rung;
            RockTexel t = RockTexel(vec3(0.0), 0.0, vec3(0.0));
            vec3 q = rockLattice(p, size);
            float cell = ROCK_W0 * exp2(float(size));
            vec3 qx = p.dx / cell, qy = p.dy / cell;
            uint salt = uint(type * 64 + size * 4);
            // The larger a piece, the further it may be turned: beds that line up from one piece to
            // the next would run round the whole mountain.
            float turn = min(ROCK_TURN[type] * (1.0 + 0.4 * float(rung)), 3.14);
            vec2 tip = vec2(0.0);
            if (turn < 3.0) {
                vec3 beds = type < SCREE ? ROCK_JOINTS[type][2] : vec3(0.0, 0.0, 1.0);
                tip = atan(-beds.yx / beds.z);
            }
            // Explicit gradients: which planes are read differs from pixel to pixel.
            if (p.w.x > 0.0) {
                vec2 s = rockPlane(layer, vec2(q.y, -q.z), vec2(qx.y, -qx.z), vec2(qy.y, -qy.z), p.w.x, tip.x, turn, salt, sloped, t);
                t.slope += vec3(0.0, s.x, -s.y);
            }
            if (p.w.y > 0.0) {
                vec2 s = rockPlane(layer, vec2(q.x, -q.z), vec2(qx.x, -qx.z), vec2(qy.x, -qy.z), p.w.y, tip.y, turn, salt + 1u, sloped, t);
                t.slope += vec3(s.x, 0.0, -s.y);
            }
            if (p.w.z > 0.0) {
                vec2 s = rockPlane(layer, vec2(q.x, -q.y), vec2(qx.x, -qx.y), vec2(qy.x, -qy.y), p.w.z, 0.0, type == RIPPLES ? turn : 3.14, salt + 2u, sloped, t);
                t.slope += vec3(s.x, -s.y, 0.0);
            }
            t.shade /= rockMean[layer];
            // A borrowed photograph brings its light and dark, not its own rust and lichen.
            float chroma = layer == ROCK_NEAR[type] ? ROCK_DEPTH[type].z : 0.25;
            t.shade = mix(vec3(dot(t.shade, vec3(0.333))), t.shade, chroma)
                    * mix(ROCK_DEPTH[type].x, ROCK_DEPTH[type].y, smoothstep(1.0, 4.0, float(rung)));
            return t;
        }

        // Where a point lies between two neighbours of a family of joints, which stand unevenly:
        // the distance to the one below and the one above, in average spacings, and how open each is.
        vec4 rockJoints(float at, uint h, out int slot) {
            float i = floor(at);
            slot = int(i);
            vec4 here = rockUnits(rockHash(h, slot & 127));
            float edge = i + 0.7 * here.x;
            if (at >= edge) {
                vec4 above = rockUnits(rockHash(h, (slot + 1) & 127));
                slot &= 127;
                return vec4(at - edge, i + 1.0 + 0.7 * above.x - at, here.y, above.y);
            }
            slot = (slot - 1) & 127;
            vec4 below = rockUnits(rockHash(h, slot));
            return vec4(at - (i - 1.0 + 0.7 * below.x), edge - at, below.y, here.y);
        }

        // Draws the nearer of the two joints: a dark line, never thinner than a pixel but paler
        // instead, and the worn edge beside it.
        // Nor does it grow wider than a crack in the photograph: from within a few metres of it a
        // joint would be an empty dark band, like the shadow of a pole.
        void rockJoint(vec4 j, vec3 dir, float px, vec4 form, float seen, inout vec3 lean, inout float shut) {
            bool above = j.y < j.x;
            float d = above ? j.y : j.x, open = above ? j.w : j.z;
            open *= open;
            float crack = min(form.x * (0.4 + 1.2 * open), 1.8 * px), width = max(crack, 0.9 * px);
            shut = max(shut, seen * open * min(1.6 * crack / width, 1.0) * (1.0 - smoothstep(0.3 * width, width, d)));
            float worn = max(1.0 - d / max(0.22, 1.5 * px), 0.0);
            lean += dir * ((above ? 1.0 : -1.0) * worn * worn * form.w * (0.25 + 0.75 * open) * seen);
        }

        // How the rock is broken: joints across it, and beds that end at them, every block with beds
        // of its own, so that no ledge runs on round the hill. Two sizes, each only where its blocks are
        // some dozens of pixels wide. Further off they would be stripes. Nearer, the photograph has
        // ledges and cracks of its own, and a smooth drawn one beside them is a dent or a smear.
        void rockBreak(int type, RockPlace p, inout RockTexel t) {
            vec3 lean = vec3(0.0);
            float shut = 0.0, tone = 1.0;
            for (int j = 0; j < 2; j++) {
                vec4 form = ROCK_FORM[type];
                if (j > 0) form.x *= 0.4;    // a joint four times as long is not four times as wide
                int size = ROCK_BREAK[type] + 2 * j;
                float cell = ROCK_W0 * exp2(float(size));
                float wide = cell / p.foot;      // pixels
                vec3 q = rockLattice(p, size), qx = p.dx / cell, qy = p.dy / cell;
                uint h = uint(type * 16 + j + 4096);

                if (type == BASALT) {
                    if (j > 0) break;
                    // Cooling lava shrinks into columns. On walls, where they stand side by side, and
                    // in places only: elsewhere it is broken rock.
                    vec3 s = sin(6.2831853 * fract(q * vec3(0.0625, 0.0625, 0.03125) + vec3(0.0, 0.3, 0.6)));
                    float there = smoothstep(4.0, 10.0, wide) * (1.0 - smoothstep(60.0, 180.0, wide))
                                * smoothstep(0.60, 0.35, p.n.z) * smoothstep(-0.6, -0.1, s.x + s.y * s.z + 0.6 * s.y);
                    if (there <= 0.0) continue;
                    const mat3x2 LEAN = mat3x2(1.5, 0.0, 0.0, 1.5, 0.25, -0.25);
                    vec2 a = LEAN * q, ax = LEAN * qx, ay = LEAN * qy, ip = floor(a);
                    float d1 = 1e9, d2 = 1e9;
                    vec2 c1 = vec2(0.0), c2 = vec2(0.0);
                    uint column = 0u;
                    for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++) {
                        vec2 id = ip + vec2(x, y);
                        uint own = rockHash(rockHash(h, int(id.x) & 127), int(id.y) & 127);
                        vec2 c = id + 0.2 + 0.6 * rockUnits(own).xy;
                        float d = dot(a - c, a - c);
                        if (d < d1) { d2 = d1; c2 = c1; d1 = d; c1 = c; column = own; }
                        else if (d < d2) { d2 = d; c2 = c; }
                    }
                    vec2 across = c2 - c1;
                    float gap = max(length(across), 1e-4);
                    across /= gap;
                    float px = abs(dot(across, ax)) + abs(dot(across, ay));
                    float side = 0.5 * (d2 - d1) / gap + 4.0 * px * t.height;
                    there *= 1.0 - smoothstep(0.12, 0.35, length(abs(ax) + abs(ay)));
                    float crack = min(form.x, 1.8 * px), width = max(crack, 0.9 * px);
                    shut = max(shut, 0.8 * there * min(1.6 * crack / width, 1.0) * (1.0 - smoothstep(0.3 * width, width, side)));
                    lean.xy += (a - c1) * (1.3 * there);
                    tone += there * 0.20 * (rockUnits(column).z - 0.5);
                    // Each is broken across at heights of its own.
                    int slot;
                    float pz = 0.75 * (abs(qx.z) + abs(qy.z));
                    rockJoint(rockJoints(0.75 * q.z + 6.0 * pz * t.height, column, slot), vec3(0.0, 0.0, 1.0), pz, form,
                              there * (1.0 - smoothstep(0.07, 0.20, pz)), lean, shut);
                    continue;
                }

                float seen = smoothstep(14.0, 45.0, wide) * (1.0 - smoothstep(45.0, 130.0, wide));
                if (seen <= 0.0) continue;
                q += 0.10 * sin(6.2831853 * fract(q.yzx * 0.25 + 0.2)) + 0.045 * sin(6.2831853 * fract(q.zxy * 0.75 + 0.6));
                mat3 count = 0.25 * ROCK_JOINTS[type];
                vec3 px = abs(qx * count) + abs(qy * count);
                vec3 along = vec3(length(count[0]), length(count[1]), length(count[2]));
                // A joint lying in the surface would be a blotch, or a contour line where flat ground
                // dips through it. Only those that cut it at an angle show.
                vec3 cut = (p.n * count) / along;
                vec3 show = seen * smoothstep(0.30, 0.65, sqrt(max(1.0 - cut * cut, 0.0))) * (1.0 - smoothstep(0.07, 0.20, px));
                // A bed more than a finger thick on the screen is a smooth dent with nothing in it, and the
                // photograph has better ones at that size.
                show.z *= smoothstep(0.045, 0.10, px.z);
                // They open and close on their way, or they would look ruled.
                vec3 wave = sin(6.2831853 * fract(q.yzx * 0.25 + 0.7)) * sin(6.2831853 * fract(q.zxy * 0.5 + 0.1));
                show *= smoothstep(-0.55, 0.25, wave);
                // They run along the cracks of the photograph where they can.
                vec3 at = q * count + 6.0 * px * t.height;
                int slot;
                vec4 jx = rockJoints(at.x, h, slot);
                h = rockHash(h, slot);
                vec4 jy = rockJoints(at.y, h, slot);
                h = rockHash(h, slot + 128);
                vec4 jz = rockJoints(at.z + rockUnits(h).w, h, slot);
                rockJoint(jx, count[0] / along.x, px.x, form, show.x, lean, shut);
                rockJoint(jy, count[1] / along.y, px.y, form, show.y, lean, shut);
                // Beds fade out towards the ends of their block, or the next block's would meet them in
                // a cut as straight as a knife's.
                show.z *= smoothstep(0.0, 0.14, min(min(jx.x, jx.y), min(jy.x, jy.y)));
                rockJoint(jz, count[2] / along.z, px.z, form, show.z, lean, shut);
                // The top of a bed looks up, its undercut foot looks down.
                float rise = jz.x / (jz.x + jz.y);
                lean += count[2] / along.z * (form.z * mix(-0.7, 0.8, smoothstep(0.05, 0.95, rise)) * (0.15 + 1.5 * jz.z * jz.z) * show.z);
            }
            t.slope -= lean;
            t.shade *= tone * (1.0 - ROCK_FORM[type].y * shut);
            t.height -= 0.35 * shut;
        }

        // The crystals of granite: pink and white feldspar, grey glassy quartz, black mica. The photograph
        // is of a whole cliff and has none. Two sizes, each gone before a pixel could hold two of its
        // grains. Averages 1.
        vec3 rockCrystals(RockPlace p) {
            vec3 c = vec3(1.0);
            float grain = ROCK_W0 / 64.0, some = 0.8;
            for (int i = 0; i < 2; i++, grain *= 4.0, some *= 0.45) {
                float across = grain / p.foot;
                float seen = some * smoothstep(1.5, 4.0, across);
                // One grain gives way to the next over a pixel at least, or the edges would twinkle.
                float edge = min(16.0, 1.5 * across);
                if (seen <= 0.0) continue;
                vec3 q = rockLattice(p, 2 * i) * 64.0;
                vec3 base = floor(q - 0.5);
                vec4 sum = vec4(0.0);
                for (int k = 0; k < 8; k++) {
                    vec3 id = base + vec3(k & 1, (k >> 1) & 1, k >> 2);
                    ivec3 n = ivec3(id) & (64 * ROCK_WRAP - 1);
                    uint h = rockHash(rockHash(rockHash(uint(i + 9001), n.x), n.y), n.z);
                    vec3 d = q - id - 0.15 - 0.7 * rockUnits(h).xyz;
                    float r = rockUnits(rockHash(h, 7)).x;
                    vec3 kind = r < 0.16 ? vec3(0.55, 0.57, 0.60) : r < 0.46 ? vec3(0.93, 0.955, 0.98)
                              : r < 0.74 ? vec3(1.15, 1.05, 0.99) : vec3(1.13, 1.14, 1.15);
                    // Grown into each other, with no sharp edge between them.
                    sum += vec4(kind, 1.0) * exp(-edge * dot(d, d));
                }
                c += seen * (sum.rgb / max(sum.w, 1e-9) - vec3(0.983, 0.968, 0.967));
            }
            return c;
        }

        // A rock at the size that suits this pixel.
        RockTexel rockAt(int type, RockPlace p) {
            float res = mix(ROCK_RES[type].x, ROCK_RES[type].y, smoothstep(-5.0, 0.0, log2(p.foot)));
            float ladder = 0.5 * (log2(p.foot * res * uRockSize / ROCK_W0) - float(ROCK_FIRST[type]));
            ladder = clamp(ladder, 0.0, ROCK_MOST[type]);
            int fine = int(ladder);
            // One size alone most of the way, and a short change to the next.
            float f = clamp((ladder - float(fine) - 0.25) / 0.5, 0.0, 1.0);

            RockTexel a = RockTexel(vec3(0.0), 0.0, vec3(0.0)), c = a;
            RockTexel b = rockSolid(type, fine + 1, f > 0.0, p);
            // The larger rock keeps its high ground longest: the fade runs along its cracks and
            // edges, and reads as one surface wearing into another instead of two photographs
            // showing through each other.
            float k = smoothstep(0.0, 1.0, clamp(f + (b.height * 0.9) * 4.0 * f * (1.0 - f), 0.0, 1.0));
            if (k < 1.0) a = rockSolid(type, fine, true, p);

            // A size does not leave when the next finer one has arrived. It stays on, softer, for
            // another step, as the broad light and dark of the face, so coming closer only ever adds
            // to what is there; and the finer pattern never lies alone on a bare wall.
            vec3 share = vec3(1.0 - k, mix(ROCK_LINGER, 1.0, k), 0.0);
            if (type < TURF && k > 0.1) {
                share.z = ROCK_LINGER * (k - 0.1) / 0.9;
                c = rockSolid(type, fine + 2, false, p);
            }
            // Unrelated patterns averaged together lose contrast, which would draw a soft ring round
            // the camera at every change of size. Weights that keep the sum of squares do not.
            share /= length(share);
            // From orbit a pixel holds whole mountains, and their faces average out.
            float hold = 1.0 - smoothstep(200.0, 1500.0, p.foot);
            RockTexel t;
            t.shade = 1.0 + hold * (a.shade * share.x + b.shade * share.y + c.shade * share.z);
            t.height = hold * (a.height * share.x + b.height * share.y + c.height * share.z);
            // Far off the ground's own shape is as fine as the photograph's. Both at full strength look
            // like crumpled paper, and hide which way the mountain slopes.
            t.slope = mix(a.slope, b.slope, k) / length(vec2(k, 1.0 - k))
                    * (hold * mix(1.0, 0.8, smoothstep(0.5, 6.0, p.foot)));
            // Light does not reach the bottom of a crack, more so than the photograph shows.
            if (type != TURF && type != SAND && type != RIPPLES) t.shade = max(t.shade * (1.0 + clamp(0.7 * t.height, -0.25, 0.08)), 0.05);
            if (type == GRANITE) t.shade *= rockCrystals(p);
            if (type < SCREE) rockBreak(type, p, t);
            return t;
        }
        """;
}
