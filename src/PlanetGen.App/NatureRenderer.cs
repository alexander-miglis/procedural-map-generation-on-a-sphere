using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Nature;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>
/// Draws what <see cref="Wilderness"/> has sown: trees, bushes, stones, reeds.
///
/// Each tile of country is one stretch of a buffer on the graphics card, filled when the tile is sown
/// and never touched again. Beyond a few times its own height a plant is a picture of its model
/// (<see cref="NatureImpostors"/>), four corners each, and the whole tile is one draw. The few that are
/// closer are picked out every frame and drawn as models. Both are given the same place, turn, size and
/// colour, and where one takes over from the other they are mixed pixel by pixel.
///
/// The plants of a tile come in order of importance, so a tile that is far away draws only the first
/// so many of them, and the shader grows those to stand in for the rest. How many depends on the
/// distance alone, and each comes and goes by shrinking, so there is no ring to be seen.
///
/// As with houses, only the place is decided here. How high the ground stands under a plant is looked up
/// by the shader in the mesh that is being drawn.
/// </summary>
internal sealed class NatureRenderer : IDisposable
{
    /// <summary>Texture units: map of woods, pictures, their facing, skins.</summary>
    public const int MapUnit = 26, ViewUnit = 27, FaceUnit = 28, SkinUnit = 29;

    /// <summary>
    /// For each layer of <see cref="Wilderness"/>, metres: all are drawn up to Full, beyond that their
    /// number falls with this power of the distance, and between From and To the last ones go.
    /// </summary>
    private static readonly (float Full, float Fall, float From, float To)[] Reach =
    {
        (750, 1.45f, 3300, 4500), (90, 1.5f, 220, 330), (16, 1.25f, 56, 92), (5500, 1.6f, 7500, 11000)
    };

    /// <summary>The woods in the distance come in over the stretch where the trees of the first layer go.</summary>
    private static readonly (float From, float To) Taking = (3200, 4400);

    /// <summary>Models are drawn up to so many times their own size, the fine ones up to so many.</summary>
    private const float ModelsTo = 6.0f, FineTo = 2.2f;

    /// <summary>How far away plants still throw a model's shadow in the nearest shadow map, by layer, metres.</summary>
    private static readonly float[] ShadowReach = { 90, 26, 12, 0 };

    private const int NearFloats = 12;

    /// <summary>Distance over which painted woods take over from drawn trees, for the ground's shader.</summary>
    public static (float From, float To) Canopy => (2000, 7000);

    private sealed class Held
    {
        public required Tile Tile;
        public Page? Page;
        public int First;
        public long Used;
    }

    /// <summary>
    /// A buffer that many tiles share, so that going from one tile to the next is a single number in a
    /// draw call and not a change of buffers.
    /// </summary>
    private sealed class Page
    {
        public const int Size = 1 << 20;
        public uint Vao, Vbo;
        /// <summary>The stretches that nobody uses, in order.</summary>
        public readonly List<(int First, int Count)> Free = new() { (0, Size) };

        public int Take(int count)
        {
            int i = Free.FindIndex(f => f.Count >= count);
            if (i < 0) return -1;
            var (first, had) = Free[i];
            if (had == count) Free.RemoveAt(i);
            else Free[i] = (first + count, had - count);
            return first;
        }

        public void Give(int first, int count)
        {
            int i = Free.FindIndex(f => f.First > first);
            if (i < 0) i = Free.Count;
            Free.Insert(i, (first, count));
            if (i + 1 < Free.Count && first + count == Free[i + 1].First) { Free[i] = (first, count + Free[i + 1].Count); Free.RemoveAt(i + 1); }
            if (i > 0 && Free[i - 1].First + Free[i - 1].Count == first) { Free[i - 1] = (Free[i - 1].First, Free[i - 1].Count + Free[i].Count); Free.RemoveAt(i); }
        }
    }

    private readonly List<Page> _pages = new();

    private readonly record struct Mesh(int First, int Count, int Base);

    private readonly record struct Draw(int Model, bool Fine, int First, int Count);

    private sealed record Goods(NatureModel[] Models, byte[][] Skins);

    private const int SkinSize = 512;

    private readonly GL _gl;
    private readonly Task<Goods> _making;
    private Goods? _goods;
    private NatureImpostors? _pictures;
    private uint _vao, _corners, _triangles, _instances, _skins;
    private readonly Mesh[,] _meshes = new Mesh[Plants.Models, 2];
    private readonly float[] _box = new float[Plants.Models * 4], _largest = new float[Plants.Models], _size = new float[Plants.Models];

    private object? _key;
    private WorkedLand? _worked;
    private Wilderness? _wilderness;
    private readonly Dictionary<(int, long), Held> _tiles = new();
    private readonly Dictionary<(int, long), Task<Tile>> _pending = new();
    private readonly List<(long Id, double Meters)>[] _wanted = { new(), new(), new(), new() };
    private readonly Vec3[] _wantedAt = new Vec3[4];
    private readonly double[] _wantedReach = { -1, -1, -1, -1 };
    /// <summary>Tiles of country that has not been surveyed yet, but where a town may be: a wood grown over it now would have to be felled again before everyone's eyes.</summary>
    private readonly HashSet<(int Layer, long Id)> _notYet = new();
    private long _frame;

    // What this frame draws.
    private Vec3 _camera, _forward, _right, _up;
    private double _eyeLevel, _tanX, _tanY;
    private readonly List<(Held Held, Vec3 At, double Away, double Radius)> _shown = new();
    /// <summary>What one thread has picked: for every model where they are to stand.</summary>
    private sealed class Basket
    {
        public readonly List<float>[] Fine = Lists(), Coarse = Lists(), Shade = Lists();
    }

    private const int Pickers = 12;
    private readonly Basket[] _baskets = Enumerable.Range(0, Pickers).Select(_ => new Basket()).ToArray();
    private readonly List<Tile> _close = new();
    private readonly List<Draw> _nearDraws = new(), _shadeDraws = new();
    private float[] _stream = new float[4096 * NearFloats];

    private double _sowMs, _pickMs, _drawMs;
    private int _sown, _models, _pictureCount;
    private long _trianglesDrawn;

    private static List<float>[] Lists() => Enumerable.Range(0, Plants.Models).Select(_ => new List<float>()).ToArray();

    public bool Ready => _pictures is { Done: true };

    /// <summary>Plants given to the graphics card in the last frame.</summary>
    public int Drawn => _models + _pictureCount;

    public string? Error { get; private set; }

    public string Report => $"nature: {_tiles.Count} tiles sown in {_sowMs:0} ms of one processor, {_sown} plants, drawn {_models} models of {_trianglesDrawn / 1000} k triangles and {_pictureCount} pictures, picked in {_pickMs:0.0} ms, handed over in {_drawMs:0.0} ms{(Error is null ? "" : "; " + Error)}";

    public NatureRenderer(GL gl)
    {
        _gl = gl;
        _making = Task.Run(() =>
        {
            var skins = new byte[Enum.GetValues<Skin>().Length][];
            Parallel.For(0, skins.Length, i => skins[i] = ReadSkin(FileOf((Skin)i)));
            return new Goods(NatureModels.All(), skins);
        });
    }

    // ---------------------------------------------------------------- depth

    private static bool? _clips;

    /// <summary>
    /// Whether depth can be set per vertex without losing its digits, which takes the 0..1 clip range
    /// of OpenGL 4.5. Without it the shaders write depth for each pixel, which draws the same but slower.
    /// </summary>
    private static bool Clips(GL gl) => _clips ??= gl.GetInteger(GetPName.MajorVersion) * 10 + gl.GetInteger(GetPName.MinorVersion) >= 45;

    public static string Defines(GL gl) => NatureGlsl.FarNumbers(Plants.Models) + (Clips(gl) ? "" : "#define DEPTH_PER_PIXEL\n");

    public static void DepthPerVertex(GL gl, bool on)
    {
        if (Clips(gl)) gl.ClipControl(ClipControlOrigin.LowerLeft, on ? ClipControlDepth.ZeroToOne : ClipControlDepth.NegativeOneToOne);
    }

    // ---------------------------------------------------------------- once

    private static string FileOf(Skin skin) => (skin is >= Skin.BarkConifer and <= Skin.BarkDead ? "bark_" + skin.ToString()[4..] : skin.ToString()).ToLowerInvariant() + ".webp";

    private static byte[] ReadSkin(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "assets", "nature", file);
            if (!File.Exists(path)) continue;
            // Unpremultiplied all the way: the colour under a transparent texel is there on purpose.
            using SKCodec codec = PictureFile.Open(path) ?? throw new IOException("cannot read " + file);
            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            if (info.Width != SkinSize || info.Height != SkinSize) throw new InvalidOperationException($"{file} is not {SkinSize} square");
            var pixels = new byte[info.BytesSize];
            unsafe { fixed (byte* p = pixels) if (codec.GetPixels(info, (nint)p) != SKCodecResult.Success) throw new IOException("cannot read " + file); }
            return pixels;
        }
        throw new FileNotFoundException($"assets/nature/{file}");
    }

    private unsafe void Unpack(Goods goods)
    {
        var corners = new List<PlantCorner>();
        var triangles = new List<uint>();
        for (int m = 0; m < goods.Models.Length; m++)
        {
            NatureModel model = goods.Models[m];
            for (int lod = 0; lod < 2; lod++)
            {
                PlantMesh mesh = lod == 0 ? model.Fine : model.Coarse;
                _meshes[m, lod] = new Mesh(triangles.Count, mesh.Triangles.Count, corners.Count);
                corners.AddRange(mesh.Corners);
                triangles.AddRange(mesh.Triangles);
            }
            _size[m] = model.Size;
            _largest[m] = Math.Max(2 * model.Radius, model.Height);
            _box[m * 4] = model.Radius / model.Size;
            _box[m * 4 + 1] = model.Height / model.Size;
            _box[m * 4 + 2] = Plants.IsStone(model.Plant) ? 1 : 0;
            _box[m * 4 + 3] = model.Plant == Plant.Grass ? 1 : 0;
        }

        _vao = _gl.GenVertexArray();
        _gl.BindVertexArray(_vao);
        _corners = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _corners);
        fixed (PlantCorner* p = CollectionsMarshal.AsSpan(corners))
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(corners.Count * sizeof(PlantCorner)), p, BufferUsageARB.StaticDraw);
        uint stride = (uint)sizeof(PlantCorner);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
        _gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Byte, true, stride, (void*)12);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)16);
        _gl.VertexAttribPointer(3, 4, VertexAttribPointerType.UnsignedByte, false, stride, (void*)24);
        for (uint i = 0; i < 4; i++) _gl.EnableVertexAttribArray(i);
        _triangles = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _triangles);
        fixed (uint* p = CollectionsMarshal.AsSpan(triangles))
            _gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(triangles.Count * sizeof(uint)), p, BufferUsageARB.StaticDraw);
        _instances = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
        for (uint i = 0; i < NearFloats / 4; i++)
        {
            _gl.EnableVertexAttribArray(4 + i);
            _gl.VertexAttribPointer(4 + i, 4, VertexAttribPointerType.Float, false, NearFloats * sizeof(float), (void*)(i * 4 * sizeof(float)));
            _gl.VertexAttribDivisor(4 + i, 1);
        }
        _gl.BindVertexArray(0);

        _skins = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, _skins);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.Rgba8, SkinSize, SkinSize, (uint)goods.Skins.Length, 0,
                       PixelFormat.Rgba, PixelType.UnsignedByte, (void*)null);
        for (int i = 0; i < goods.Skins.Length; i++)
            fixed (byte* p = goods.Skins[i])
                _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, i, SkinSize, SkinSize, 1, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        _gl.GenerateMipmap(TextureTarget.Texture2DArray);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);

        _pictures = new NatureImpostors(_gl, goods.Models, _skins, m =>
        {
            Mesh mesh = _meshes[m, 0];
            _gl.BindVertexArray(_vao);
            _gl.DrawElementsBaseVertex(PrimitiveType.Triangles, (uint)mesh.Count, DrawElementsType.UnsignedInt, (void*)(mesh.First * sizeof(uint)), mesh.Base);
        });
        _gl.BindVertexArray(0);
        _goods = goods;
    }

    // ---------------------------------------------------------------- every frame

    /// <summary>
    /// Gets the plants themselves ready, a little every frame, which can be done long before anybody knows where
    /// they grow. Changes the bound framebuffer, program and viewport until <see cref="Ready"/>.
    /// </summary>
    public void Prepare(bool wait)
    {
        if (Error != null || Ready) return;
        try
        {
            if (_goods == null)
            {
                if (wait) _making.Wait();
                if (!_making.IsCompleted) return;
                Unpack(_making.Result);
            }
            else _pictures!.Take(1);
            if (wait) _pictures!.Take(int.MaxValue / 2);
        }
        catch (Exception ex) { Error = (ex.InnerException ?? ex).Message; }
    }

    /// <summary>Sees to it that the country around the camera is sown, and picks what to draw.</summary>
    /// <param name="land">What <paramref name="worked"/> belongs to: another one means another planet or other settings.</param>
    /// <param name="wait">Whether to finish everything before returning, for pictures that must not depend on timing.</param>
    public void Update(object land, SurfaceQuery surface, WorkedLand worked, Vec3 camera, double eyeLevel, double eyeMeters, Vec3 forward, Vec3 right, Vec3 up,
                       double tanHalf, double aspect, Vec3 forwardFlat, Vec3 sun, bool wait)
    {
        if (Error != null || !Ready) return;

        _frame++;
        (_camera, _eyeLevel, _forward, _right, _up) = (camera, eyeLevel, forward, right, up);
        (_tanX, _tanY) = (tanHalf * aspect, tanHalf);
        if (!ReferenceEquals(land, _key))
        {
            foreach (Held h in _tiles.Values) Free(h);
            _tiles.Clear();
            _pending.Clear();
            _key = land;
            _worked = null;
            (_sown, _sowMs) = (0, 0);
        }
        if (!ReferenceEquals(worked, _worked))
        {
            // The same fields and roads as before, reaching farther the way the camera went. What has been
            // sown stays, but for tiles that were beyond their reach.
            _worked = worked;
            _wilderness = new Wilderness(surface, worked);
            _notYet.Clear();
        }

        Sow(eyeMeters, wait);
        long began = Stopwatch.GetTimestamp();
        Pick(surface, eyeMeters, forwardFlat, sun);
        _pickMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }

    private void Sow(double eyeMeters, bool wait)
    {
        for (int layer = 0; layer < 4; layer++)
        {
            // A little beyond where they show, so that they are there before they are needed.
            double to = Reach[layer].To, reach = eyeMeters < to ? Math.Sqrt(to * to - eyeMeters * eyeMeters) * 1.05 : -1;
            double step = to * 0.02;
            if (Geo.Meters(_wantedAt[layer], _camera) > step || Math.Abs(reach - _wantedReach[layer]) > step)
            {
                (_wantedAt[layer], _wantedReach[layer]) = (_camera, reach);
                _wanted[layer].Clear();
                if (reach > 0) _wanted[layer].AddRange(Wilderness.TilesNear(layer, _camera, reach + step));
            }
        }

        foreach (var (key, task) in _pending.Where(p => p.Value.IsCompleted).Take(32).ToList())
        {
            _pending.Remove(key);
            if (task.IsFaulted) { Error = task.Exception!.GetBaseException().Message; return; }
            Keep(task.Result);
        }
        Wilderness wild = _wilderness!;
        int most = Math.Max(2, Environment.ProcessorCount - 3);
        // What grows underfoot is seen first.
        var missing = new List<(int Layer, long Id)>();
        foreach (int layer in SowFirst)
            foreach (var (id, _) in _wanted[layer])
            {
                if (_tiles.TryGetValue((layer, id), out Held? held)) 
                {
                    held.Used = _frame;
                    if (held.Tile.Sure || !wild.Knows(held.Tile.Origin, held.Tile.Half)) continue;
                }
                else if (!wait)
                {
                    if (_notYet.Contains((layer, id))) continue;
                    var (middle, half) = Wilderness.PlaceOf(layer, id);
                    if (!wild.Knows(middle, half) && _key is Core.Landscape.SettledLand { Country: { } country } && country.MayBeWorked(middle, 1.42 * half))
                    {
                        _notYet.Add((layer, id));
                        continue;
                    }
                }
                if (!wait && (_pending.Count + missing.Count >= most || _pending.ContainsKey((layer, id)))) continue;
                missing.Add((layer, id));
            }
        if (wait)
        {
            var done = new Tile[missing.Count];
            Parallel.For(0, done.Length, i => done[i] = Timed(wild, missing[i].Layer, missing[i].Id));
            foreach (Tile t in done) Keep(t);
        }
        else if (missing.Count > 0)
        {
            // Somebody else puts them to work: whoever hands a task to the pool may have to wait for a thread to start.
            var sowing = missing.Select(tile => new Task<Tile>(() => Timed(wild, tile.Layer, tile.Id))).ToArray();
            for (int i = 0; i < sowing.Length; i++) _pending[missing[i]] = sowing[i];
            Core.Internal.Work.Aside(() => { foreach (var task in sowing) task.Start(TaskScheduler.Default); });
        }

        if (_tiles.Count > 1.5 * _wanted.Sum(w => w.Count) + 60)
            foreach (var (key, held) in _tiles.Where(t => t.Value.Used < _frame - 120).OrderBy(t => t.Value.Used).Take(40).ToList())
            {
                Free(held);
                _tiles.Remove(key);
            }
    }

    private static readonly int[] SowFirst = { 2, 1, Wilderness.Afar, 0 };

    private Tile Timed(Wilderness wild, int layer, long id)
    {
        long began = Stopwatch.GetTimestamp();
        Tile t = wild.Sow(layer, id);
        double ms = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        lock (_meshes) _sowMs += ms;
        return t;
    }

    private unsafe void Keep(Tile tile)
    {
        if (_tiles.TryGetValue((tile.Layer, tile.Id), out Held? before)) Free(before);
        var held = new Held { Tile = tile, Used = _frame };
        _tiles[(tile.Layer, tile.Id)] = held;
        if (tile.Items.Length == 0) return;
        _sown += tile.Items.Length;
        foreach (Page page in _pages)
        {
            held.First = page.Take(tile.Items.Length);
            if (held.First >= 0) { held.Page = page; break; }
        }
        if (held.Page == null)
        {
            var page = new Page { Vao = _gl.GenVertexArray(), Vbo = _gl.GenBuffer() };
            _pages.Add(page);
            _gl.BindVertexArray(page.Vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, page.Vbo);
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(Page.Size * sizeof(Sown)), null, BufferUsageARB.DynamicDraw);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribIPointer(0, 4, VertexAttribIType.UnsignedInt, (uint)sizeof(Sown), (void*)0);
            _gl.VertexAttribDivisor(0, 1);
            _gl.BindVertexArray(0);
            (held.Page, held.First) = (page, page.Take(tile.Items.Length));
        }
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, held.Page.Vbo);
        fixed (Sown* p = tile.Items)
            _gl.BufferSubData(BufferTargetARB.ArrayBuffer, held.First * sizeof(Sown), (nuint)(tile.Items.Length * sizeof(Sown)), p);
    }

    private void Free(Held held)
    {
        if (held.Page == null) return;
        _sown -= held.Tile.Items.Length;
        held.Page.Give(held.First, held.Tile.Items.Length);
        held.Page = null;
    }

    // ---------------------------------------------------------------- what to draw

    /// <summary>From the eye to a point over the ground.</summary>
    private Vec3 FromEye(Vec3 direction, double height) => direction * (Geo.Radius + height) - _camera * (Geo.Radius + _eyeLevel);

    private bool Seen(Vec3 at, double radius)
    {
        double ahead = at.Dot(_forward);
        return ahead > -radius && Math.Abs(at.Dot(_right)) - ahead * _tanX < radius * Math.Sqrt(1 + _tanX * _tanX)
                               && Math.Abs(at.Dot(_up)) - ahead * _tanY < radius * Math.Sqrt(1 + _tanY * _tanY);
    }

    private static double Keep(int layer, double away) => Math.Min(1, Math.Pow(Reach[layer].Full / Math.Max(away, 1), Reach[layer].Fall));

    private void Pick(SurfaceQuery surface, double eyeMeters, Vec3 forwardFlat, Vec3 sun)
    {
        _shown.Clear();
        _close.Clear();

        // The tiles know the ground without what people have dug and heaped. Under the camera the drawn
        // height is known, and the difference there does for everything close by.
        double off = _eyeLevel - eyeMeters - Math.Max(0, surface.SiteAt(_camera, Landforms.OctaveForCell(surface.DetailFrequency, 12)).Height);
        for (int layer = 0; layer < 4; layer++)
        {
            double slack = layer == 0 ? 30 : layer == Wilderness.Afar ? 60 : 8;
            foreach (var (id, _) in _wanted[layer])
            {
                if (!_tiles.TryGetValue((layer, id), out Held? held) || held.Page == null) continue;
                Tile t = held.Tile;
                Vec3 at = FromEye(t.Origin, (t.Lowest + t.Highest) / 2 + t.Tallest / 2);
                double radius = Math.Sqrt(2 * t.Half * t.Half + Math.Pow((t.Highest - t.Lowest + t.Tallest) / 2, 2)) + slack;
                double away = Math.Max(0, at.Length - radius);
                if (away > Reach[layer].To || layer == Wilderness.Afar && away + 2 * radius < Taking.From) continue;
                _shown.Add((held, at, away, radius));
                if (layer != Wilderness.Afar && away < Math.Max(1.1 * ModelsTo * t.Tallest * 1.5, ShadowReach[layer] * 1.3)) _close.Add(t);
            }
        }
        // Shared out in their order, so that it does not matter who is done first.
        Core.Internal.Work.For(Pickers, k =>
        {
            Basket into = _baskets[k];
            foreach (var lists in new[] { into.Fine, into.Coarse, into.Shade })
                foreach (var list in lists) list.Clear();
            for (int i = _close.Count * k / Pickers; i < _close.Count * (k + 1) / Pickers; i++) PickModels(_close[i], into, off, forwardFlat, sun);
        });
        _models = Gather();
    }

    private void PickModels(Tile t, Basket into, double off, Vec3 forwardFlat, Vec3 sun)
    {
        Vec3 middle = t.Origin * Geo.Radius - _camera * (Geo.Radius + _eyeLevel);
        double shadowReach = ShadowReach[t.Layer], margin = t.Layer == 0 ? 6 : 1.5;
        double half = SunShadows.Half[0];
        for (int i = 0; i < t.Items.Length; i++)
        {
            ref readonly Sown s = ref t.Items[i];
            double x = ((s.At & 0xFFFF) / 65535.0 * 2 - 1) * t.Half, y = ((s.At >> 16) / 65535.0 * 2 - 1) * t.Half;
            Vec3 at = middle + t.X * x + t.Y * y - t.Origin * ((x * x + y * y) / (2 * Geo.Radius));
            int model = (int)(s.Shape & 255);
            float scale = (s.Shape >> 16) / 512f / _size[model];
            double size = _largest[model] * scale;
            Vec3 foot = at + t.Origin * (t.Heights[i] + off);
            double away = foot.Length;
            bool near = away - margin < 1.1 * ModelsTo * size;
            bool shades = away - margin < shadowReach;
            if (!near && !shades) continue;

            Vec3 body = foot + t.Origin * (0.5 * size);
            if (near && Seen(body, 0.8 * size + margin))
            {
                if (away - margin < 1.1 * FineTo * size) Add(into.Fine[model]);
                if (away + margin > 0.9 * FineTo * size) Add(into.Coarse[model]);
            }
            if (shades)
            {
                Vec3 v = body - forwardFlat * (half * 0.72);
                v -= sun * v.Dot(sun);
                if (v.Length < half * 1.42 + size) Add(into.Shade[model]);
            }

            void Add(List<float> to)
            {
                Sown p = t.Items[i];
                to.Add((float)at.X); to.Add((float)at.Y); to.Add((float)at.Z); to.Add(scale);
                to.Add(((p.Shape >> 8) & 255) * (2 * MathF.PI / 256));
                to.Add(((p.Look >> 16) & 255) / 255f); to.Add((p.Look & 255) / 255f); to.Add(((p.Look >> 8) & 255) / 255f);
                to.Add((p.Place & 255) / 255f); to.Add(((p.Place >> 8) & 255) / 255f); to.Add(((p.Place >> 16) & 255) / 255f); to.Add((p.Look >> 24) / 255f);
            }
        }
    }

    private unsafe int Gather()
    {
        _nearDraws.Clear();
        _shadeDraws.Clear();
        int next = 0;
        void Take(Func<Basket, List<float>[]> which, bool fine, List<Draw> draws)
        {
            for (int m = 0; m < which(_baskets[0]).Length; m++)
            {
                int n = 0;
                foreach (Basket b in _baskets) n += which(b)[m].Count;
                if (n == 0) continue;
                if (_stream.Length < next + n) Array.Resize(ref _stream, Math.Max(next + n, _stream.Length * 2));
                int at = next;
                foreach (Basket b in _baskets)
                {
                    which(b)[m].CopyTo(_stream, at);
                    at += which(b)[m].Count;
                }
                // Undergrowth is so little work that its shadow may as well be its own.
                draws.Add(new Draw(m, fine || draws == _shadeDraws && _goods!.Models[m].Plant is >= Plant.Fern and < Plant.Boulder, next / NearFloats, n / NearFloats));
                next += n;
            }
        }
        Take(b => b.Fine, true, _nearDraws);
        Take(b => b.Coarse, false, _nearDraws);
        Take(b => b.Shade, false, _shadeDraws);
        _trianglesDrawn = _nearDraws.Sum(d => (long)d.Count * _meshes[d.Model, d.Fine ? 0 : 1].Count / 3);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
        fixed (float* p = _stream)
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(Math.Max(next, 1) * sizeof(float)), p, BufferUsageARB.StreamDraw);
        return _nearDraws.Sum(d => d.Count);
    }

    // ---------------------------------------------------------------- drawing

    private void Bind(int unit, uint texture, string name, Func<string, int> l)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        _gl.Uniform1(l(name), unit);
    }

    /// <summary>The models. The program must be in use, with the shared uniforms and uViewProj set.</summary>
    /// <param name="shadow">Whether this is for the nearest shadow map; the others need no models.</param>
    public unsafe void DrawModels(Func<string, int> l, bool shadow)
    {
        List<Draw> draws = shadow ? _shadeDraws : _nearDraws;
        if (draws.Count == 0) return;
        Bind(SkinUnit, _skins, "plantSkins", l);
        _gl.Uniform1(l("uEyeLevel"), (float)_eyeLevel);
        _gl.Uniform1(l("uForShadow"), shadow ? 1f : 0f);
        _gl.Uniform1(l("uShadowReach"), 1e6f);      // these have been chosen by it already
        _gl.BindVertexArray(_vao);
        foreach (Draw d in draws)
        {
            NatureModel model = _goods!.Models[d.Model];
            Mesh mesh = _meshes[d.Model, d.Fine ? 0 : 1];
            _gl.Uniform4(l("uModel"), _largest[d.Model], model.Leans ? 1f : model.Plant >= Plant.Bush ? 2f : 0f, FineTo, ModelsTo);
            _gl.Uniform1(l("uFine"), d.Fine ? 1f : 0f);
            _gl.Uniform1(l("uGrass"), model.Plant == Plant.Grass ? 1f : 0f);
            _gl.DrawElementsInstancedBaseVertexBaseInstance(PrimitiveType.Triangles, (uint)mesh.Count, DrawElementsType.UnsignedInt,
                                                            (void*)(mesh.First * sizeof(uint)), (uint)d.Count, mesh.Base, (uint)d.First);
        }
        _gl.BindVertexArray(0);
    }

    /// <summary>The pictures.</summary>
    /// <param name="cascade">Which shadow map they are for, or -1 for the frame itself.</param>
    public unsafe void DrawPictures(Func<string, int> l, int cascade, double pixelAngle, Vec3 forwardFlat, Vec3 sun)
    {
        long began = Stopwatch.GetTimestamp();
        Bind(ViewUnit, _pictures!.Views, "plantViews", l);
        if (cascade < 0) Bind(FaceUnit, _pictures.Faces, "plantFaces", l);
        _gl.Uniform1(l("uEyeLevel"), (float)_eyeLevel);
        _gl.Uniform1(l("uForShadow"), cascade >= 0 ? 1f : 0f);
        _gl.Uniform1(l("uPixelAngle"), (float)pixelAngle);
        _gl.Uniform1(l("uSwitch"), ModelsTo);
        _gl.Uniform4(l("uBox"), (uint)Plants.Models, _box.AsSpan());
        int layer = -1, drawn = 0, tileAt = l("uSownTile");
        Page? page = null;
        float* where = stackalloc float[16];
        foreach (var (held, at, away, radius) in _shown)
        {
            Tile t = held.Tile;
            if (cascade < 0 ? !Seen(at, radius) : !Shades(at, radius, cascade, forwardFlat, sun)) continue;
            // Undergrowth throws no shadow worth a texel in the wider maps.
            if (cascade > 0 && t.Layer > 2 - cascade || cascade >= 0 && t.Layer == Wilderness.Afar) continue;
            if (t.Layer != layer)
            {
                layer = t.Layer;
                var r = Reach[layer];
                _gl.Uniform4(l("uReach"), r.Full, r.Fall, r.From, r.To);
                _gl.Uniform1(l("uFollow"), layer is 1 or 2 ? 1f : 0f);
                _gl.Uniform2(l("uTaking"), layer == Wilderness.Afar ? Taking.From : -2f, layer == Wilderness.Afar ? Taking.To : -1f);
                _gl.Uniform1(l("uShadowReach"), cascade == 0 ? ShadowReach[layer] : 0f);
            }
            int count = Math.Min(t.Items.Length, (int)(t.Items.Length * Keep(layer, away) * 1.12) + 1);
            Vec3 o = t.Origin * Geo.Radius - _camera * (Geo.Radius + _eyeLevel);
            void Row(int row, Vec3 v, double w) => (where[row * 4], where[row * 4 + 1], where[row * 4 + 2], where[row * 4 + 3]) = ((float)v.X, (float)v.Y, (float)v.Z, (float)w);
            Row(0, o, t.Half);
            Row(1, t.X, t.Items.Length);
            Row(2, t.Y, 0);
            Row(3, t.Origin, 0);
            _gl.Uniform4(tileAt, 4, where);
            if (held.Page != page) _gl.BindVertexArray((page = held.Page!).Vao);
            _gl.DrawArraysInstancedBaseInstance(PrimitiveType.TriangleStrip, 0, 4, (uint)count, (uint)held.First);
            drawn += count;
        }
        _gl.BindVertexArray(0);
        if (cascade < 0) _pictureCount = drawn;
        _drawMs = (cascade == 0 ? 0 : _drawMs) + Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }

    private static bool Shades(Vec3 at, double radius, int cascade, Vec3 forwardFlat, Vec3 sun)
    {
        double half = SunShadows.Half[cascade];
        Vec3 v = at - forwardFlat * (half * 0.72);
        v -= sun * v.Dot(sun);
        return v.Length < half * 1.42 + radius;
    }

    public void Dispose()
    {
        foreach (Held h in _tiles.Values) Free(h);
        foreach (Page page in _pages) { _gl.DeleteVertexArray(page.Vao); _gl.DeleteBuffer(page.Vbo); }
        _pictures?.Dispose();
        if (_goods == null) return;
        _gl.DeleteTexture(_skins);
        foreach (uint b in new[] { _corners, _triangles, _instances }) _gl.DeleteBuffer(b);
        _gl.DeleteVertexArray(_vao);
    }
}
