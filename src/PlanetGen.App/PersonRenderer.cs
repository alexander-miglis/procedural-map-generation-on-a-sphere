using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Rendering.Medieval;
using Silk.NET.OpenGL;
using SkiaSharp;
using Person = PlanetGen.Rendering.Medieval.Person;

namespace PlanetGen.App;

/// <summary>
/// Draws the people one can walk up to: each with a face of their own, skinned on the graphics card.
///
/// Whoever is asked for is put together on another thread, which takes some milliseconds, and until then, and wherever
/// there are no assets, <see cref="Add"/> says no and the caller draws one of <see cref="Townsfolk"/>. Between
/// <see cref="Whole"/> and <see cref="Far"/> metres both are drawn, this one through a screen of dots that closes as one
/// comes nearer, so that nobody changes at a stroke.
/// </summary>
internal sealed class PersonRenderer : IDisposable
{
    public const float Whole = 27, Far = 33;
    /// <summary>Nearer than this every triangle is drawn.</summary>
    private const float Close = 9;
    private const int MostDrawn = 80, MostKept = 140, Head = 4 + Tints, Tints = 64;

    private readonly GL _gl;
    private PersonMaker? _maker;
    private readonly uint _bones, _bonesTexture;
    private uint _skins, _hair, _small, _weave;
    private float[] _weaveMetres = [];
    private Task<Loaded?>? _loading;
    /// <summary>What is loaded goes to the graphics card a picture a frame, so that nobody notices.</summary>
    private IEnumerator<bool>? _taking;
    private long _took = -1;
    private float[] _data = new float[1 << 16];
    private int _used;

    private readonly record struct Key(long Who, Role Role, bool Woman, int Look, Doing Doing, RealmColours Colours, int Age);

    private sealed class Kept
    {
        public Task<Person>? Making;
        public Person? Person;
        public Body? Body;
        public long Seen;
    }

    /// <summary>Somebody on the graphics card. Whatever they do in the same clothes, there is one of them.</summary>
    private sealed class Body
    {
        public uint Array, Vertices, Indices;
        public int NearCount, LowCount, Users = 1;
        public float[] Colours = [];
    }

    private readonly record struct Shown(Body Who, Person Person, double Moved, double Seconds, int At, float Away);

    private readonly Dictionary<Key, Kept> _kept = new();
    /// <summary>The last there was of somebody, who may do as they are for the next thing they do.</summary>
    private readonly Dictionary<long, Key> _last = new();
    private readonly List<Shown> _shown = new();
    private readonly SemaphoreSlim _hands = new(Math.Max(2, Environment.ProcessorCount / 4));
    private long _frame;

    private Vec3 _camera, _forward, _right, _up;
    private double _sideNormal, _topNormal, _sideCos, _topCos;

    /// <summary>Make whoever is missing on the spot, for pictures that are taken once.</summary>
    public bool Wait { get; set; }
    public string? Note { get; private set; }
    public int Drawn => _shown.Count;
    public long TrianglesDrawn { get; private set; }

    public PersonRenderer(GL gl)
    {
        _gl = gl;
        _bones = gl.GenBuffer();
        _bonesTexture = gl.GenTexture();
        gl.BindBuffer(BufferTargetARB.TextureBuffer, _bones);
        unsafe { gl.BufferData(BufferTargetARB.TextureBuffer, 1024, null, BufferUsageARB.StreamDraw); }
        gl.BindTexture(TextureTarget.TextureBuffer, _bonesTexture);
        gl.TexBuffer(TextureTarget.TextureBuffer, SizedInternalFormat.Rgba32f, _bones);
        _loading = Task.Run(Load);
    }

    /// <summary>Whether there is anything to draw people with.</summary>
    public bool Ready
    {
        get
        {
            if (_maker != null) return true;
            try
            {
                if (_loading is { } loading && (Wait || loading.IsCompleted))
                {
                    _loading = null;
                    if (loading.GetAwaiter().GetResult() is { } loaded) _taking = Take(loaded);
                }
                if (_taking != null && (Wait || _took != _frame))
                {
                    _took = _frame;
                    bool more;
                    do more = _taking.MoveNext(); while (more && Wait);
                    if (!more) _taking = null;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { (Note, _taking) = ("people: " + ex.Message, null); }
            return _maker != null;
        }
    }

    // ---------------------------------------------------------------- one frame

    /// <param name="camera">The eye, metres from the middle of the planet.</param>
    /// <param name="pixelAngle">Radians to a pixel.</param>
    public void Begin(Vec3 camera, Vec3 forward, Vec3 right, Vec3 up, double tanHalf, double aspect, double pixelAngle)
    {
        (_camera, _forward, _right, _up) = (camera, forward, right, up);
        double side = Math.Atan(tanHalf * aspect), top = Math.Atan(tanHalf);
        (_sideNormal, _sideCos) = (Math.Sin(side), Math.Cos(side));
        (_topNormal, _topCos) = (Math.Sin(top), Math.Cos(top));
        _shown.Clear();
        _used = 0;
        _frame++;
        TrianglesDrawn = 0;
        if (_kept.Count > MostKept)
            foreach (var (key, kept) in _kept.Where(k => k.Value.Seen < _frame - 2 && k.Value.Making is null or { IsCompleted: true }).OrderBy(k => k.Value.Seen).Take(_kept.Count - MostKept).ToList())
            {
                Drop(kept.Body);
                _kept.Remove(key);
                if (_last.TryGetValue(key.Who, out Key last) && last == key) _last.Remove(key.Who);
            }
    }

    /// <summary>
    /// Queues somebody for this frame. False if the caller should draw one of Townsfolk: they are too far, not yet
    /// made, or there is no room; those who are out of view need nobody at all, but that is for the caller to find out.
    /// </summary>
    /// <param name="level">Metres of the ground under their feet above the sea.</param>
    /// <param name="age">Years.</param>
    /// <param name="seconds">Of the clock on the wall, for blinking and the like.</param>
    /// <param name="ground">As <see cref="KitPlace.Ground"/>: <see cref="KitPlace.Afoot"/> to stand on the ground as it is drawn, -1 to stand at the level given.</param>
    public bool Add(in Figure who, double level, RealmColours colours, int age, double seconds, float ground = KitPlace.Afoot)
    {
        if (!Ready || _shown.Count >= MostDrawn) return false;
        Vec3 rel = who.At * (Geo.Radius + level) - _camera;
        double away = rel.Length;
        if (away > Far) return false;
        // Two metres round them, and what their shadow needs.
        Vec3 middle = rel + who.At * 0.9;
        double depth = middle.Dot(_forward);
        const double r = 6;
        if (depth < -r || Math.Abs(middle.Dot(_right)) * _sideCos - depth * _sideNormal > r || Math.Abs(middle.Dot(_up)) * _topCos - depth * _topNormal > r) return false;

        var key = new Key(who.Who, who.Role, who.Woman, who.Look, who.Doing, colours, age);
        Kept? kept = Find(key, who);
        if (kept is null) return false;
        kept.Seen = _frame;

        Person person = kept.Person!;
        int texels = Head + person.BoneCount * 3, at = _used;
        if (_data.Length < (at + texels) * 4) Array.Resize(ref _data, Math.Max(_data.Length * 2, (at + texels) * 4));
        _used += texels;
        Span<float> to = _data.AsSpan(at * 4, texels * 4);
        Vec3.TangentFrame(who.At, out Vec3 east, out Vec3 north);
        Vec3 ahead = north * Math.Cos(who.Heading) + east * Math.Sin(who.Heading);
        float close = 1 - Math.Clamp((float)(away - Whole) / (Far - Whole), 0, 1);
        ReadOnlySpan<float> head =
        [
            (float)rel.X, (float)rel.Y, (float)rel.Z, (float)level,
            (float)ahead.X, (float)ahead.Y, (float)ahead.Z, ground,
            (float)who.At.X, (float)who.At.Y, (float)who.At.Z, person.Scale,
            close, age, (float)Geo.Hash(who.Who, 77), 0
        ];
        head.CopyTo(to);
        kept.Body!.Colours.CopyTo(to[16..]);
        _shown.Add(new Shown(kept.Body, person, who.Moved, seconds, at, (float)away));
        return away <= Whole;
    }

    private Kept? Find(Key key, in Figure who)
    {
        if (!_kept.TryGetValue(key, out Kept? kept))
        {
            _kept[key] = kept = new Kept();
            bool same = false;
            if (_last.TryGetValue(key.Who, out Key last) && last with { Doing = key.Doing } == key && _kept.TryGetValue(last, out Kept? before) && before.Person is { } person)
            {
                // Nobody turns into one of Townsfolk for a moment because they sit down.
                kept.Person = person.As(who, key.Colours, out same);
                kept.Body = before.Body;
                kept.Body!.Users++;
            }
            if (!same)
            {
                Figure f = who;
                PersonMaker maker = _maker!;
                kept.Making = Task.Run(async () =>
                {
                    await _hands.WaitAsync();
                    try { return maker.Make(f, key.Colours, key.Age); }
                    finally { _hands.Release(); }
                });
            }
        }
        kept.Seen = _frame;
        if (kept.Making is { } making && (Wait || making.IsCompleted))
        {
            kept.Making = null;
            try
            {
                Person made = making.GetAwaiter().GetResult();
                Drop(kept.Body);
                kept.Body = Upload(made.Mesh);
                kept.Person = made;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Note ??= "people: " + ex.Message; }
        }
        if (kept.Person == null) return null;
        _last[key.Who] = key;
        return kept;
    }

    private unsafe Body Upload(PersonMesh mesh)
    {
        var kept = new Body();
        kept.Array = _gl.GenVertexArray();
        kept.Vertices = _gl.GenBuffer();
        kept.Indices = _gl.GenBuffer();
        _gl.BindVertexArray(kept.Array);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, kept.Vertices);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, (ReadOnlySpan<PersonVertex>)mesh.Vertices, BufferUsageARB.StaticDraw);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, kept.Indices);
        ushort[] all = [.. mesh.Near, .. mesh.Low];
        _gl.BufferData(BufferTargetARB.ElementArrayBuffer, (ReadOnlySpan<ushort>)all, BufferUsageARB.StaticDraw);
        void Floats(uint at, int size, VertexAttribPointerType type, bool unit, int offset)
        {
            _gl.EnableVertexAttribArray(at);
            _gl.VertexAttribPointer(at, size, type, unit, PersonVertex.Size, (void*)offset);
        }
        void Whole(uint at, int offset)
        {
            _gl.EnableVertexAttribArray(at);
            _gl.VertexAttribIPointer(at, 4, VertexAttribIType.UnsignedByte, PersonVertex.Size, (void*)offset);
        }
        Floats(0, 3, VertexAttribPointerType.Float, false, 0);
        Floats(1, 3, VertexAttribPointerType.Byte, true, 12);
        Floats(2, 1, VertexAttribPointerType.UnsignedByte, true, 15);
        Floats(3, 2, VertexAttribPointerType.UnsignedShort, true, 16);
        Floats(4, 2, VertexAttribPointerType.HalfFloat, false, 20);
        Whole(5, 24);
        Floats(6, 4, VertexAttribPointerType.UnsignedByte, true, 28);
        Whole(7, 32);
        _gl.BindVertexArray(0);
        (kept.NearCount, kept.LowCount) = (mesh.Near.Length, mesh.Low.Length);
        kept.Colours = new float[Tints * 4];
        for (int i = 0; i < Math.Min(Tints, mesh.Tints.Length); i++)
            for (int k = 0; k < 3; k++) kept.Colours[i * 4 + k] = ((mesh.Tints[i] >> (8 * k)) & 255) / 255f;
        return kept;
    }

    private void Drop(Body? kept)
    {
        if (kept == null || --kept.Users > 0) return;
        _gl.DeleteVertexArray(kept.Array);
        _gl.DeleteBuffer(kept.Vertices);
        _gl.DeleteBuffer(kept.Indices);
    }

    /// <summary>Works out this frame's bones, on as many threads as there are, and hands them over. After the last <see cref="Add"/>, before the first draw.</summary>
    public unsafe void End()
    {
        if (_shown.Count == 0) return;
        if (_shown.Count < 4) foreach (Shown one in _shown) Pose(one);
        else Work.For(_shown.Count, i => Pose(_shown[i]));
        _gl.BindBuffer(BufferTargetARB.TextureBuffer, _bones);
        _gl.BufferData(BufferTargetARB.TextureBuffer, (ReadOnlySpan<float>)_data.AsSpan(0, _used * 4), BufferUsageARB.StreamDraw);
    }

    private void Pose(Shown one)
    {
        Span<Matrix4x4> bones = stackalloc Matrix4x4[one.Person.BoneCount];
        one.Person.Bones(one.Moved, one.Seconds, bones);
        Span<float> to = _data.AsSpan((one.At + Head) * 4, bones.Length * 12);
        int p = 0;
        foreach (ref readonly Matrix4x4 m in bones)
        {
            to[p++] = m.M11; to[p++] = m.M21; to[p++] = m.M31; to[p++] = m.M41;
            to[p++] = m.M12; to[p++] = m.M22; to[p++] = m.M32; to[p++] = m.M42;
            to[p++] = m.M13; to[p++] = m.M23; to[p++] = m.M33; to[p++] = m.M43;
        }
    }

    /// <summary>The texture units used, from the first: bones, skins, hair, small pictures, weaves.</summary>
    public const int Units = 5;

    /// <summary>Draws everybody queued with the program bound.</summary>
    /// <param name="unit">The first of <see cref="Units"/> texture units that may be used.</param>
    /// <param name="shadow">Only the outline is wanted: fewer triangles, and nobody whose shadow is not in view.</param>
    public unsafe void Draw(Func<string, int> location, int unit, bool shadow = false)
    {
        if (_shown.Count == 0) return;
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.TextureBuffer, _bonesTexture);
        _gl.Uniform1(location("personBones"), unit);
        void Bind(int k, uint texture, string name)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit + k);
            _gl.BindTexture(TextureTarget.Texture2DArray, texture);
            _gl.Uniform1(location(name), unit + k);
        }
        Bind(1, _skins, "personSkins");
        Bind(2, _hair, "personHair");
        Bind(3, _small, "personSmall");
        Bind(4, _weave, "personWeave");
        if (_weaveMetres.Length > 0) _gl.Uniform1(location("personWeaveMetres"), (uint)_weaveMetres.Length, _weaveMetres.AsSpan());
        int which = location("uPerson");
        foreach (var (who, _, _, _, at, away) in _shown)
        {
            bool low = shadow || away > Close;
            int count = low ? who.LowCount : who.NearCount;
            _gl.BindVertexArray(who.Array);
            _gl.Uniform1(which, at);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)count, DrawElementsType.UnsignedShort, (void*)((low ? who.NearCount : 0) * sizeof(ushort)));
            if (!shadow) TrianglesDrawn += count / 3;
        }
        _gl.BindVertexArray(0);
    }

    // ---------------------------------------------------------------- the pictures

    private sealed class Loaded
    {
        public required PersonAssets Assets;
        public List<SKBitmap> Skins = [], Hair = [], Small = [], Weave = [];
        public List<float> Metres = [];
    }

    private static string? Folder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "assets", "people", "people.bin"))) return Path.Combine(dir.FullName, "assets", "people");
        return null;
    }

    /// <summary>On another thread: reads and unpacks everything.</summary>
    private Loaded? Load()
    {
        if (Folder() is not { } folder) return null;
        if (PersonAssets.Load(folder, out string? why) is not { } assets) { Note = why; return null; }
        using JsonDocument about = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
        List<SKBitmap> All(string kind, int w, int h, bool relief = false)
        {
            JsonElement[] all = [.. about.RootElement.GetProperty(kind).EnumerateArray()];
            string[] names = [.. all.Select(n => n.GetProperty("file").GetString()!)];
            var made = new SKBitmap[names.Length];
            Parallel.For(0, names.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                // Not premultiplied: what is see-through keeps its colour, and the smaller copies mix that in.
                using SKCodec codec = PictureFile.Open(Path.Combine(folder, names[i])) ?? throw new IOException("cannot read " + names[i]);
                using var read = new SKBitmap(new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
                if (codec.GetPixels(read.Info, read.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) throw new IOException("cannot read " + names[i]);
                made[i] = all[i].TryGetProperty("four", out _) ? FourInOne(read, w, h) : Sized(read, w, h);
                if (relief) Relief(made[i]);
            });
            return [.. made];
        }
        JsonElement size = about.RootElement.GetProperty("skinSize");
        return new Loaded
        {
            Assets = assets, Skins = All("skins", size[0].GetInt32(), size[1].GetInt32(), true), Hair = All("hair", 1024, 1024), Small = All("small", 512, 512), Weave = All("weave", 512, 512),
            Metres = [.. about.RootElement.GetProperty("weave").EnumerateArray().Select(n => n.GetProperty("metres").GetSingle())]
        };
    }

    /// <summary>Four grey pictures side by side make the four channels of one: pictures are packed as colours, which would run into each other.</summary>
    private static unsafe SKBitmap FourInOne(SKBitmap from, int w, int h)
    {
        using SKBitmap all = Sized(from, w * 2, h * 2);
        var to = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        byte* p = (byte*)all.GetPixels(), q = (byte*)to.GetPixels();
        for (int k = 0; k < 4; k++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) q[(y * w + x) * 4 + k] = p[((y + (k >> 1) * h) * w * 2 + x + (k & 1) * w) * 4 + 1];
        return to;
    }

    private static SKBitmap Sized(SKBitmap from, int w, int h)
    {
        var to = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (from.Width == w && from.Height == h && from.CopyTo(to, SKColorType.Rgba8888)) return to;
        from.ScalePixels(to, new SKSamplingOptions(SKFilterMode.Linear));
        return to;
    }

    /// <summary>
    /// Puts the relief of a skin into its alpha. There is none to be had but what the photograph shows: a pore or a
    /// wrinkle is a little darker than the skin round it.
    /// </summary>
    private static unsafe void Relief(SKBitmap skin)
    {
        int w = skin.Width, h = skin.Height;
        byte* p = (byte*)skin.GetPixels();
        var l = new float[w * h];
        for (int i = 0; i < l.Length; i++) l[i] = (p[i * 4] * 0.3f + p[i * 4 + 1] * 0.59f + p[i * 4 + 2] * 0.11f) / 255;
        float[] fine = Blur(l, w, h, 1), broad = Blur(Blur(l, w, h, 4), w, h, 4);
        for (int i = 0; i < l.Length; i++) p[i * 4 + 3] = (byte)Math.Clamp((0.5f + 2.6f * (fine[i] - broad[i]) + 2.0f * (l[i] - fine[i])) * 255, 0, 255);
    }

    private static float[] Blur(float[] from, int w, int h, int r)
    {
        var across = new float[from.Length];
        var to = new float[from.Length];
        float k = 1f / (2 * r + 1);
        for (int y = 0; y < h; y++)
        {
            float sum = 0;
            for (int x = -r; x <= r; x++) sum += from[y * w + Math.Clamp(x, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                across[y * w + x] = sum * k;
                sum += from[y * w + Math.Min(x + r + 1, w - 1)] - from[y * w + Math.Max(x - r, 0)];
            }
        }
        var column = new float[w];
        for (int y = -r; y <= r; y++)
            for (int x = 0; x < w; x++) column[x] += across[Math.Clamp(y, 0, h - 1) * w + x];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                to[y * w + x] = column[x] * k;
                column[x] += across[Math.Min(y + r + 1, h - 1) * w + x] - across[Math.Max(y - r, 0) * w + x];
            }
        return to;
    }

    private IEnumerator<bool> Take(Loaded loaded)
    {
        foreach ((List<SKBitmap> all, int kind) in ((List<SKBitmap>, int)[])[(loaded.Skins, 0), (loaded.Hair, 1), (loaded.Small, 2), (loaded.Weave, 3)])
        {
            if (all.Count == 0) continue;
            uint t = Pictures(all[0].Width, all[0].Height, all.Count, kind > 0);
            // Kept at once, so that it goes with the rest if the window is closed half way.
            if (kind == 0) _skins = t;
            else if (kind == 1) _hair = t;
            else if (kind == 2) _small = t;
            else _weave = t;
            for (int i = 0; i < all.Count; i++)
            {
                Picture(t, i, all[i]);
                yield return true;
            }
            _gl.ActiveTexture(TextureUnit.Texture0 + 44);
            _gl.BindTexture(TextureTarget.Texture2DArray, t);
            _gl.GenerateMipmap(TextureTarget.Texture2DArray);
            yield return true;
        }
        _weaveMetres = [.. loaded.Metres];
        _maker = new PersonMaker(loaded.Assets);
    }

    private unsafe void Picture(uint texture, int layer, SKBitmap from)
    {
        // In the middle of somebody else's frame: on a unit that is ours.
        _gl.ActiveTexture(TextureUnit.Texture0 + 44);
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, layer, (uint)from.Width, (uint)from.Height, 1, PixelFormat.Rgba, PixelType.UnsignedByte, (void*)from.GetPixels());
        from.Dispose();
    }

    private unsafe uint Pictures(int w, int h, int count, bool repeat)
    {
        uint t = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0 + 44);
        _gl.BindTexture(TextureTarget.Texture2DArray, t);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.Rgba8, (uint)w, (uint)h, (uint)count, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        int wrap = (int)(repeat ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, wrap);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, wrap);
        _gl.TexParameter(TextureTarget.Texture2DArray, (TextureParameterName)0x84FE, 8f);
        return t;
    }

    public void Dispose()
    {
        foreach (Kept kept in _kept.Values) Drop(kept.Body);
        _gl.DeleteBuffer(_bones);
        foreach (uint t in new[] { _bonesTexture, _skins, _hair, _small, _weave }) if (t != 0) _gl.DeleteTexture(t);
    }
}
