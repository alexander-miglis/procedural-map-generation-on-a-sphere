using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// Draws the scattered props (PLAN.md 4, trees) as instanced low-poly meshes.
///
/// The division of labour is the whole design. The CPU scatter decides WHERE a tree is and WHAT it
/// is -- horizontal position, species, size, rotation -- because those are world facts that
/// gameplay and tools must agree on. It does NOT decide how high the tree stands: the vertex
/// shader rebuilds the terrain's own surface at the trunk -- the ring that rasterises the point,
/// bilinear over that ring's vertex grid, the same morph over the same band -- so a tree sits on
/// the drawn ground by construction rather than by two evaluations agreeing to within some
/// tolerance. (CPU and GPU agree to ~4 m, which would be a visible float.) Sampling the height
/// field pointwise is not enough either: the mesh only evaluates it at grid vertices and draws
/// the chord between, which at the 8 m triangles of the outer prop range left distant trees
/// standing in the air over every rise.
///
/// Geometry rather than billboards: a billboard has no silhouette from above, no parallax between
/// trunk and canopy, and swivels to face the camera as you walk past it. The models are tens of
/// triangles each, so a forest of them costs less than the fullscreen water pass.
///
/// All models share one vertex buffer; instances are grouped by model so each is one instanced
/// draw. The instance set is rebuilt off-thread when the camera crosses a cell, because a scatter
/// query walks tens of thousands of candidates and must never land on the frame thread.
/// </summary>
public sealed class PropRenderer : IDisposable
{
    /// <summary>How far props are drawn, in metres.</summary>
    public const double RangeMeters = 900;

    private const double PlanetRadiusMeters = 6371000.0;
    private const int MaxInstances = 60000;
    private const int FloatsPerInstance = 8;

    /// <summary>Floats per mesh vertex: position, normal, uv, colour.</summary>
    private const int Stride = 11;

    private readonly GL _gl;
    private readonly uint _vao, _meshVbo, _meshIbo, _instanceVbo;

    /// <summary>
    /// One material slice of one model: where its indices live in the shared buffer, the model's
    /// base vertex, and the maps it is drawn with. A model's slices all draw over the same range
    /// of instances, so a tree costs one instanced call per material rather than per instance.
    /// </summary>
    private readonly record struct Slice(uint Start, uint Count, uint BaseVertex,
                                         uint Albedo, uint Normal, uint Arm, float Cutoff);

    /// <summary>Slices of each model, in draw order.</summary>
    private readonly Slice[][] _batches;
    private readonly float[] _modelHeight;

    /// <summary>Where each model's instances begin and end in the instance buffer.</summary>
    private readonly int[] _batchStart;
    private readonly int[] _batchCount;

    private Scatter? _scatter;
    private Planet? _planet;
    private Task<(float[] Data, int[] Start, int[] Count, float[] Far)>? _rebuild;
    private float[] _far = Array.Empty<float>();
    private long _builtCell = -1;
    private Vec3 _builtAnchor;
    private int _total;

    public int InstanceCount => _total;

    public PropRenderer(GL gl)
    {
        _gl = gl;
        var meshes = PropModels.All();
        _batches = new Slice[meshes.Length][];
        _modelHeight = meshes.Select(m => m.Height).ToArray();
        _batchStart = new int[meshes.Length];
        _batchCount = new int[meshes.Length];

        // Textures are shared aggressively: a tree's seven variations all reference the same bark
        // and leaf maps, and uploading each one seven times would cost VRAM for nothing.
        var textureCache = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);

        var vertices = new List<float>();
        var indices = new List<uint>();
        for (int i = 0; i < meshes.Length; i++)
        {
            uint baseVertex = (uint)(vertices.Count / Stride);
            uint start = (uint)indices.Count;
            vertices.AddRange(meshes[i].Vertices);
            indices.AddRange(meshes[i].Indices);

            _batches[i] = meshes[i].Parts.Select(part =>
            {
                PropTextures? t = part.Textures;
                return new Slice(start + part.IndexStart, part.IndexCount, baseVertex,
                                 Cache(t?.AlbedoPath), Cache(t?.NormalPath), Cache(t?.ArmPath),
                                 t?.AlphaCutoff ?? 0f);
            }).ToArray();
        }

        uint Cache(string? path)
        {
            if (path is null) return 0;
            if (textureCache.TryGetValue(path, out uint existing)) return existing;
            uint uploaded = LoadTexture(path);
            textureCache[path] = uploaded;
            return uploaded;
        }

        _vao = gl.GenVertexArray();
        gl.BindVertexArray(_vao);

        _meshVbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _meshVbo);
        _meshIbo = gl.GenBuffer();
        _instanceVbo = gl.GenBuffer();

        unsafe
        {
            var vertexArray = vertices.ToArray();
            fixed (float* p = vertexArray)
                gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertexArray.Length * sizeof(float)),
                              p, BufferUsageARB.StaticDraw);
            const int stride = Stride * sizeof(float);
            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
            gl.EnableVertexAttribArray(2);
            gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));
            gl.EnableVertexAttribArray(3);
            gl.VertexAttribPointer(3, 3, VertexAttribPointerType.Float, false, stride, (void*)(8 * sizeof(float)));

            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _meshIbo);
            var indexArray = indices.ToArray();
            fixed (uint* p = indexArray)
                gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(indexArray.Length * sizeof(uint)),
                              p, BufferUsageARB.StaticDraw);

            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(MaxInstances * FloatsPerInstance * sizeof(float)),
                          null, BufferUsageARB.DynamicDraw);
            // en.xy, size (m), rotation | tint.rgb, unused
            gl.EnableVertexAttribArray(4);
            gl.VertexAttribPointer(4, 4, VertexAttribPointerType.Float, false, FloatsPerInstance * sizeof(float), (void*)0);
            gl.VertexAttribDivisor(4, 1);
            gl.EnableVertexAttribArray(5);
            gl.VertexAttribPointer(5, 4, VertexAttribPointerType.Float, false, FloatsPerInstance * sizeof(float), (void*)(4 * sizeof(float)));
            gl.VertexAttribDivisor(5, 1);
        }
        gl.BindVertexArray(0);

    }

    /// <summary>
    /// Uploads one map, mipmapped and repeating. Plain RGBA8 rather than sRGB: this renderer shades
    /// and outputs in gamma space throughout, so handing the shader linearised albedo would make
    /// scanned plants markedly darker than everything they stand in.
    ///
    /// Mipmaps matter more here than anywhere else in the renderer: scattered foliage is minified
    /// hard, and an un-mipmapped leaf texture at a few pixels per plant sparkles as the camera moves.
    /// </summary>
    private unsafe uint LoadTexture(string? path)
    {
        if (path is null || !File.Exists(path)) return 0;
        using var decoded = SKBitmap.Decode(path);
        if (decoded is null) return 0;

        // Normalise the layout: a decoder returns whatever suits the file, and the upload below
        // reads four bytes per texel.
        using var bitmap = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height,
                                                        SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (var canvas = new SKCanvas(bitmap)) canvas.DrawBitmap(decoded, 0, 0);

        FillGaps(new Span<byte>((void*)bitmap.GetPixels(), bitmap.ByteCount));

        uint texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba8,
                       (uint)bitmap.Width, (uint)bitmap.Height, 0,
                       PixelFormat.Rgba, PixelType.UnsignedByte, (void*)bitmap.GetPixels());
        _gl.GenerateMipmap(TextureTarget.Texture2D);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
                         (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        return texture;
    }

    /// <summary>
    /// Gives the empty parts of a leaf card the colour of the leaves. They come black, and every
    /// smaller copy of the texture mixes them in, which turned whole trees black at a distance.
    /// </summary>
    private static void FillGaps(Span<byte> rgba)
    {
        long r = 0, g = 0, b = 0, leaves = 0;
        for (int i = 0; i < rgba.Length; i += 4)
            if (rgba[i + 3] > 200) { r += rgba[i]; g += rgba[i + 1]; b += rgba[i + 2]; leaves++; }
        if (leaves == 0 || leaves == rgba.Length / 4) return;
        for (int i = 0; i < rgba.Length; i += 4)
            if (rgba[i + 3] < 100)
            {
                rgba[i] = (byte)(r / leaves);
                rgba[i + 1] = (byte)(g / leaves);
                rgba[i + 2] = (byte)(b / leaves);
            }
    }

    /// <summary>Refreshes the instance set, rebuilding when the camera has crossed a cell.</summary>
    public void Update(Planet planet, RenderOptions options, Vec3 camera, Vec3 anchor, Vec3 east, Vec3 north)
    {
        if (!ReferenceEquals(planet, _planet))
        {
            _planet = planet;
            _scatter = null;
            _builtCell = -1;
            _total = 0;
        }

        // The first build blocks. An empty world for the first second or two is worse than a brief
        // hitch on arrival, and it makes a headless probe frame reproducible, which async is not.
        if (_rebuild is not null && _total == 0) _rebuild.Wait();

        if (_rebuild is { IsCompleted: true })
        {
            var (data, start, count, far) = _rebuild.Result;
            _far = far;
            _rebuild = null;
            Array.Copy(start, _batchStart, start.Length);
            Array.Copy(count, _batchCount, count.Length);
            _total = data.Length / FloatsPerInstance;
            if (_total > 0)
            {
                _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
                unsafe
                {
                    fixed (float* p = data)
                        _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0,
                                          (nuint)(data.Length * sizeof(float)), p);
                }
            }
        }

        long cell = Scatter.CellAt(camera);
        if (_rebuild != null || (cell == _builtCell && _builtAnchor.Dot(anchor) > 0.999999999)) return;

        _builtCell = cell;
        _builtAnchor = anchor;

        var planetRef = planet;
        var optionsRef = options.Clone();
        Vec3 cam = camera, anc = anchor, e = east, n = north;
        int batches = _batches.Length;
        _rebuild = Task.Run(() =>
        {
            _scatter ??= new Scatter(planetRef, new SurfaceQuery(planetRef, optionsRef));
            var props = _scatter.QueryAround(cam, RangeMeters / PlanetRadiusMeters);

            // Grouped by model so each becomes one instanced draw; a per-prop draw call would cost
            // more in submission than the geometry costs to rasterise.
            var byBatch = new List<float>[batches];
            for (int i = 0; i < batches; i++) byBatch[i] = new List<float>();

            // Nearest first, so that a pass which only wants the near ones can stop early.
            var far = new List<float>[batches];
            for (int i = 0; i < batches; i++) far[i] = new List<float>();

            int emitted = 0;
            foreach (var p in props.OrderBy(p => (p.Direction - cam).LengthSquared))
            {
                if (emitted >= MaxInstances) break;
                // The direction's bits double as the variation hash: same prop, same variation,
                // every frame and every run, without threading another field through the scatter.
                int variant = (int)(BitConverter.DoubleToInt64Bits(p.Direction.X) >> 17);
                int batch = PropModels.BatchOf(p.Species, variant & 0x7fffffff);
                if (batch < 0) continue;

                // Anchor-frame tangential coordinates: the frame the pyramid is indexed in, so the
                // shader can look the ground height up without another transform.
                Vec3 d = p.Direction - anc;
                var list = byBatch[batch];
                list.Add((float)d.Dot(e)); list.Add((float)d.Dot(n));
                list.Add((float)p.SizeMeters); list.Add((float)p.RotationRadians);
                // Neutral: a scan carries its own colour, and tinting a photograph makes it look
                // painted. The slot stays so the shader keeps one instance layout.
                list.Add(1f); list.Add(1f); list.Add(1f); list.Add(0);
                far[batch].Add((float)((p.Direction - cam).Length * PlanetRadiusMeters));
                emitted++;
            }

            var data = new List<float>(emitted * FloatsPerInstance);
            var start = new int[batches];
            var count = new int[batches];
            for (int i = 0; i < batches; i++)
            {
                start[i] = data.Count / FloatsPerInstance;
                count[i] = byBatch[i].Count / FloatsPerInstance;
                data.AddRange(byBatch[i]);
            }
            return (data.ToArray(), start, count, far.SelectMany(f => f).ToArray());
        });
    }

    /// <summary>
    /// Draws every batch. <paramref name="setModelHeight"/> hands the shader the model's own
    /// height so an instance's metre size can be turned into a scale factor.
    /// </summary>
    /// <param name="setModelHeight">See above.</param>
    /// <param name="setTextures">Binds a slice's albedo, normal and occlusion maps, and its alpha cut-off.</param>
    /// <param name="within">Only plants about this near, metres. They were measured when the set was last
    /// gathered, so it is not exact.</param>
    public void Draw(Action<float> setModelHeight, Action<uint, uint, uint, float> setTextures, double within = double.MaxValue)
    {
        if (_total <= 0) return;
        _gl.BindVertexArray(_vao);
        for (int i = 0; i < _batches.Length; i++)
        {
            int count = _batchCount[i];
            if (within < RangeMeters && count > 0)
            {
                int found = Array.BinarySearch(_far, _batchStart[i], count, (float)within);
                count = (found < 0 ? ~found : found) - _batchStart[i];
            }
            if (count <= 0) continue;
            setModelHeight(_modelHeight[i]);
            foreach (Slice slice in _batches[i])
            {
                setTextures(slice.Albedo, slice.Normal, slice.Arm, slice.Cutoff);
                unsafe
                {
                    _gl.DrawElementsInstancedBaseVertexBaseInstance(
                        GLEnum.Triangles, slice.Count, GLEnum.UnsignedInt,
                        (void*)(slice.Start * sizeof(uint)), (uint)count,
                        (int)slice.BaseVertex, (uint)_batchStart[i]);
                }
            }
        }
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        foreach (uint texture in _batches.SelectMany(b => b)
                                         .SelectMany(s => new[] { s.Albedo, s.Normal, s.Arm })
                                         .Distinct())
            if (texture != 0) _gl.DeleteTexture(texture);
        _gl.DeleteBuffer(_meshVbo);
        _gl.DeleteBuffer(_meshIbo);
        _gl.DeleteBuffer(_instanceVbo);
        _gl.DeleteVertexArray(_vao);
    }
}
