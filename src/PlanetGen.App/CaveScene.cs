using System.Collections.Concurrent;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Caves;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The caves around the camera: finds them, has them built, and knows whether the camera is in one.
/// Everything slow happens off the drawing thread.
/// </summary>
public sealed class CaveScene : IDisposable
{
    /// <summary>Caves are looked for this far off, metres, and only from below the height given next.</summary>
    private const double Find = 3600, Ceiling = 2500;

    /// <summary>Built this far off; drawn, with the ground cut open, from closer by.</summary>
    private const double Build = 1100, Cut = 430, Seen = 520, Painted = 1100;

    /// <summary>Head room: the eye stays this far under a roof and off a wall.</summary>
    private const float Head = 0.45f, Shoulder = 0.45f;

    private sealed class Shown : IDisposable
    {
        public required Cave Cave;
        public required SurfaceSample Country;
        public Task<CaveMesh>? Making;
        public CaveMesh? Mesh;
        public uint Vao, Vbo, Ebo, WaterVao, WaterVbo, WaterEbo, Air;
        public GL? Gl;

        public void Dispose()
        {
            if (Gl == null) return;
            foreach (uint v in new[] { Vao, WaterVao }) if (v != 0) Gl.DeleteVertexArray(v);
            foreach (uint b in new[] { Vbo, Ebo, WaterVbo, WaterEbo }) if (b != 0) Gl.DeleteBuffer(b);
            if (Air != 0) Gl.DeleteTexture(Air);
        }
    }

    private readonly GL _gl;
    private readonly GroundSurvey _survey;
    private Planet? _planet;
    private (LandKey, bool)? _key;
    private Task<CaveField>? _opening;
    private CaveField? _field;
    private ConcurrentDictionary<long, Task<Cave?>> _spots = new();
    private readonly Dictionary<long, Shown> _shown = new();
    private readonly List<Shown> _near = new();
    private SurfaceQuery? _surface;

    // Where the camera is, if that is under the ground.
    private Shown? _in;
    private double _eyeBefore = double.NaN;   // metres above the sea, last frame
    private Vec3 _placeBefore;

    public string? Error { get; private set; }

    /// <summary>Metres above the sea of an eye that is in a cave, or not a number.</summary>
    public double EyeLevel { get; private set; } = double.NaN;

    /// <summary>The cave the camera is in, or null.</summary>
    public Cave? Inside => _in?.Cave;

    /// <summary>Metres the eye has to be raised to clear the rock around a mouth, which stands out of the ground.</summary>
    public double Lift { get; private set; }

    /// <summary>How dark it is where the camera is: how much of a lamp it needs, 0 to 1.</summary>
    public double Lamp { get; private set; }

    public int Drawn { get; private set; }
    public int Triangles { get; private set; }

    /// <summary>Caves handed to the graphics card so far.</summary>
    public int Uploads { get; private set; }

    public bool AnyNear => _near.Count > 0;

    public CaveScene(GL gl)
    {
        _gl = gl;
        _survey = new GroundSurvey(gl);
    }

    /// <summary>All caves found so far, wherever the camera has been.</summary>
    public IEnumerable<Cave> Known => _spots.Values.Where(t => t.IsCompletedSuccessfully && t.Result != null).Select(t => t.Result!);

    /// <summary>
    /// Caves within a distance of a place, nearest first. The ground has to be looked at on the
    /// graphics card, so this only finishes while frames are being drawn.
    /// </summary>
    public async Task<IReadOnlyList<Cave>> Around(Vec3 place, double metres)
    {
        CaveField? field = _field ?? (_opening != null ? await _opening : null);
        if (field == null) return Array.Empty<Cave>();
        var found = await Task.WhenAll(field.Spots(place, metres + CaveField.Search).Select(s => Settle(field, s.At, s.Key)));
        return found.Where(c => c != null && Geo.Meters(c.Mouth, place) < metres).Select(c => c!).OrderBy(c => Geo.Meters(c.Mouth, place)).ToList();
    }

    /// <summary>
    /// The nearest cave to a place that will do, of one kind if asked for, or null if there is none within the distance.
    /// </summary>
    public async Task<Cave?> Nearest(Vec3 place, CaveKind? kind = null, Func<Cave, bool>? wanted = null, double withinMetres = 60_000)
    {
        if (kind == CaveKind.SeaCave && (_field ?? (_opening != null ? await _opening : null)) is { } field)
        {
            // Inland there is none for hundreds of kilometres, and no need to look at every hill on the way.
            foreach (Vec3 coast in await Task.Run(() => field.RockyCoast(place, 3_000_000).Take(40).ToList()))
                foreach (Cave c in await Around(coast, 2500))
                    if (c.Kind == kind && (wanted == null || wanted(c))) return c;
            return null;
        }
        for (double reach = 6000; ; reach *= 1.6)
        {
            foreach (Cave c in await Around(place, Math.Min(reach, withinMetres)))
                if ((kind == null || c.Kind == kind) && (wanted == null || wanted(c))) return c;
            if (reach >= withinMetres) return null;
        }
    }

    /// <summary>One spot of the field, settled once.</summary>
    public Task<Cave?> Settle(CaveField field, Vec3 at, long key) => _spots.GetOrAdd(key, _ => Task.Run(async () =>
    {
        // Working out who lives near a spot can take a while, and others need the processor too.
        await _turns.WaitAsync();
        try { return await field.Settle(at, key, _survey); }
        finally { _turns.Release(); }
    }));

    private readonly SemaphoreSlim _turns = new(6);

    public CaveField? Field => _field;

    /// <summary>Squares of ground looked at so far.</summary>
    public int Tiles => _survey.Made;
    public (int Asked, int Under) Waiting => _survey.Waiting;

    /// <summary>Drops what belonged to another planet or another shape of this one.</summary>
    private void Open(Planet planet, RenderOptions options, bool worked)
    {
        var key = (LandKey.Of(options), worked);
        if (ReferenceEquals(planet, _planet) && key == _key) return;
        (_planet, _key) = (planet, key);
        foreach (Shown s in _shown.Values) s.Dispose();
        _shown.Clear();
        _near.Clear();
        _spots = new();
        (_in, _field, EyeLevel, _eyeBefore) = (null, null, double.NaN, double.NaN);
        RenderOptions copy = options.Clone();
        _opening = Task.Run(() =>
        {
            SettledLand? land = worked ? Inhabitants.LandFor(planet, copy) : null;
            _surface = (land?.Ground as SurfaceGround ?? new SurfaceGround(planet, copy)).Surface;
            return new CaveField(planet.Options.Seed, _surface, land);
        });
    }

    /// <summary>
    /// Runs at the start of a frame, before anything has been placed about the camera. Keeps the eye of
    /// somebody in a cave out of the rock, and lets somebody at a mouth in.
    ///
    /// The eye's height above the ground is taken from the floor of the cave while the camera is in one.
    /// Asked for an eye below zero, it stands that many metres over the floor of whatever cave lies under
    /// the place: that is how a picture is taken in there without walking in.
    /// </summary>
    public void Pass(Planet planet, RenderOptions options, bool wait, Action pump)
    {
        Open(planet, options, options.ShowWorkedLand);
        if (wait) _opening?.Wait();
        if (_opening is { IsCompleted: true } done)
        {
            _opening = null;
            // Something else was on the screen for a moment: asked for again with the next frame.
            if (done.Exception?.GetBaseException() is OperationCanceledException) _key = null;
            else if (done.IsFaulted) Error = done.Exception!.GetBaseException().ToString();
            else _field = done.Result;
        }
        (EyeLevel, Lift) = (double.NaN, 0);
        Vec3 at = Vec3.FromLatLon(options.CameraLatitude * Math.PI / 180, options.CameraLongitude * Math.PI / 180);
        bool put = options.EyeHeightMeters < 0;
        if (_field == null || (options.EyeHeightMeters > Ceiling && _in == null)) { _in = null; return; }
        Around(at, wait, pump);

        Lamp = 0;
        if (!put) Lift = Over(at, Math.Max(2, options.EyeHeightMeters));
        // Whoever is somewhere else altogether has not walked there.
        bool jumped = Geo.Meters(_placeBefore, at) > 25;
        _placeBefore = at;
        if (put || jumped) _in = null;
        if (jumped && !put) return;
        if (_in == null)
        {
            foreach (Shown s in _near)
                if (s.Mesh != null && Enters(s, at, put ? double.NaN : _eyeBefore, options)) { _in = s; break; }
            if (_in == null) return;
        }
        if (!Walk(_in, at, options, put)) _in = null;
        else Lift = 0;
    }

    /// <summary>How much further up than its height over the ground an eye has to be to be out of the rock around a mouth.</summary>
    private double Over(Vec3 at, double eye)
    {
        foreach (Shown s in _near)
        {
            if (s.Mesh == null || Geo.Meters(s.Cave.Mouth, at) > 80) continue;
            var (x, z) = s.Cave.ToPlan(at);
            double from = s.Cave.Plan.Ground.At(x, z) + eye, y = from;
            if (Math.Max(Math.Abs(x), Math.Abs(z)) > s.Cave.Plan.Ground.Reach) continue;
            while (y < from + 40 && s.Mesh.Solid.Air((float)x, (float)y, (float)z) is > -5 and < Shoulder) y += 0.2;
            if (y > from) return y - from;
        }
        return 0;
    }

    /// <summary>Whether a place is under this cave's roof, reached at this height.</summary>
    private static bool Enters(Shown s, Vec3 at, double level, RenderOptions options)
    {
        var (x, z) = s.Cave.ToPlan(at);
        CaveSolid solid = s.Mesh!.Solid;
        var (along, aside) = solid.Beside((float)x, (float)z);
        if (double.IsNaN(level)) return Stands(s, x, z) is not null;
        float y = (float)(level - s.Cave.Level);
        if (Opened(s.Cave.Plan, x, y, z) && solid.Air((float)x, y, (float)z) > 0 && solid.FloorUnder((float)x, y, (float)z) is { } bottom
            && bottom < s.Cave.Plan.Ground.At(x, z))
        {
            // The ground has gone from under the camera. It stays where it is, that much higher above the new one.
            options.EyeHeightMeters = Math.Max(2, y - bottom);
            return true;
        }
        return aside < s.Cave.Plan.Half * 3 && along > s.Cave.Plan.CutFrom && solid.Air((float)x, y, (float)z) > 0.1f
            && (solid.RoofOver((float)x, y, (float)z) != null || y < s.Cave.Plan.Ground.At(x, z) - 0.5);
    }

    /// <summary>
    /// Whether the drawn ground under a point has been cut away for the mouth, and the point is in the
    /// opening or just over it. The shape is the one of caveHole in the shaders.
    /// </summary>
    private static bool Opened(CavePlan plan, double x, double y, double z)
    {
        double ground = plan.Ground.At(x, z);
        if (y > ground + 4) return false;
        if (plan.BowlRadius > 0 && x * x + (z - plan.BowlAt) * (z - plan.BowlAt) < (plan.BowlRadius - 0.6) * (plan.BowlRadius - 0.6)) return true;
        double h = ground + plan.Slant * Math.Max(z, 0);
        if (z < plan.CutFrom || z > plan.CutTo || h < 0.1) return false;
        double half = plan.Half * (1 - CaveSolid.TaperOf(plan.Kind) * Math.Clamp(h / plan.Height, 0, 1)), v = h / plan.Height;
        return x * x / (half * half) + v * v < 1;
    }

    /// <summary>The floor of a cave under a place, on its own axes, or null where there is none.</summary>
    private static float? Stands(Shown s, double x, double z)
    {
        CavePlan plan = s.Cave.Plan;
        foreach (Station way in plan.Way.OrderBy(w => (w.X - x) * (w.X - x) + (w.Z - z) * (w.Z - z)).Take(1))
        {
            float y = (float)(way.Floor + Math.Min(1.6, way.Height * 0.5));
            if (way.Along > 0 && s.Mesh!.Solid.Air((float)x, y, (float)z) > 0) return s.Mesh.Solid.FloorUnder((float)x, y, (float)z);
        }
        return null;
    }

    /// <summary>Puts the eye on its height over the floor and out of the walls. False once it is out in the open.</summary>
    private bool Walk(Shown s, Vec3 at, RenderOptions options, bool put)
    {
        CaveSolid solid = s.Mesh!.Solid;
        CavePlan plan = s.Cave.Plan;
        var (px, pz) = s.Cave.ToPlan(at);
        float x = (float)px, z = (float)pz;
        double want = Math.Abs(options.EyeHeightMeters);
        // Whoever rises like that has left for the sky.
        if (!put && want > 60) return false;

        float y = put ? Stands(s, px, pz) is { } stand ? stand + 0.8f : float.NaN : (float)(_eyeBefore - s.Cave.Level);
        if (float.IsNaN(y)) return false;
        // Out of the rock, by the shortest way.
        for (int i = 0; i < 24 && solid.Air(x, y, z) is var air && air < Shoulder; i++)
        {
            if (air < -5) return false;
            var (nx, ny, nz) = solid.Slope(x, y, z);
            float push = Math.Min(Shoulder - air, 0.4f) + 0.02f;
            (x, y, z) = (x + nx * push, y + ny * push * 0.6f, z + nz * push);
        }
        if (solid.Air(x, y, z) <= 0) return false;
        if (solid.FloorUnder(x, y, z) is not { } floor) return false;
        float? roof = solid.RoofOver(x, y, z);
        foreach (Pool pool in plan.Pools)
            if (pool.Radius <= 0 || (x - pool.X) * (x - pool.X) + (z - pool.Z) * (z - pool.Z) < pool.Radius * pool.Radius) floor = Math.Max(floor, (float)pool.Level - 0.6f);
        var (along, _) = solid.Beside(x, z);
        if (!put && roof == null && !Opened(plan, x, y, z) && (along < 0.5 || y > plan.Ground.At(x, z) + 0.3)) return false;

        float eye = floor + (float)want;
        if (roof is { } r) eye = Math.Min(eye, Math.Max(r - Head, floor + 0.6f));
        foreach (Pool pool in plan.Pools) if (pool.Radius <= 0) eye = Math.Max(eye, Math.Min((float)pool.Level + 2, (roof ?? 99) - Head));
        if (!put) options.EyeHeightMeters = Math.Max(2, Math.Min(want, eye - floor));
        EyeLevel = _eyeBefore = s.Cave.Level + eye;

        Vec3 moved = s.Cave.ToWorld(x, z);
        if ((x - px) * (x - px) + (z - pz) * (z - pz) > 1e-6)
        {
            options.CameraLatitude = moved.Latitude * 180 / Math.PI;
            options.CameraLongitude = moved.Longitude * 180 / Math.PI;
            _placeBefore = moved;
        }
        Lamp = Geo.Smooth(2, 15, along - plan.CutTo);
        return true;
    }

    /// <summary>Caves have been switched off.</summary>
    public void Leave()
    {
        _near.Clear();
        (_in, EyeLevel, Lift) = (null, double.NaN, 0);
    }

    /// <summary>For a frame drawn from above the ground: where the eye was, metres above the sea.</summary>
    public void Stood(double level) { if (double.IsNaN(EyeLevel)) _eyeBefore = level; }

    /// <summary>Finds and builds what is close enough to matter.</summary>
    private void Around(Vec3 at, bool wait, Action pump)
    {
        var spots = _field!.Spots(at, Find).OrderBy(s => Geo.Meters(s.At, at)).ToList();
        foreach (var (spot, key) in spots) Settle(_field, spot, key);
        if (wait)
        {
            Task all = Task.WhenAll(spots.Select(s => _spots[s.Key]));
            while (!all.Wait(1)) pump();
        }
        _near.Clear();
        foreach (var (_, key) in spots)
        {
            if (_spots[key] is not { IsCompleted: true } task) continue;
            if (task.IsFaulted) { Error ??= task.Exception!.GetBaseException().Message; continue; }
            if (task.IsCanceled || task.Result is not { } cave || Geo.Meters(cave.Mouth, at) > Build) continue;
            if (!_shown.TryGetValue(key, out Shown? s))
                _shown[key] = s = new Shown { Cave = cave, Country = _surface!.Sample(cave.Mouth, 9), Making = Task.Run(() => CaveMesh.Build(cave)) };
            if (wait) s.Making?.Wait();
            if (s.Making is { IsCompleted: true } made)
            {
                s.Making = null;
                if (made.IsFaulted) Error ??= made.Exception!.GetBaseException().Message;
                else Upload(s, made.Result);
            }
            _near.Add(s);
        }
        _near.Sort((a, b) => Geo.Meters(a.Cave.Mouth, at).CompareTo(Geo.Meters(b.Cave.Mouth, at)));
        // What has been left behind is dropped, and built again if ever it is needed.
        foreach (long key in _shown.Where(p => p.Value != _in && p.Value.Making == null && Geo.Meters(p.Value.Cave.Mouth, at) > Build * 1.6).Select(p => p.Key).ToList())
        {
            _shown[key].Dispose();
            _shown.Remove(key);
        }
    }

    /// <summary>Lets the survey work. The renderer owns the program it runs.</summary>
    public void Pump(uint program, uint vao, double detailFrequency, double unit, Action<uint, Vec3> place, int most, bool wait)
    {
        if (_survey.Busy) _survey.Pump(program, vao, detailFrequency, unit, place, most, wait);
    }

    // ---------------------------------------------------------------- drawing

    private unsafe void Upload(Shown s, CaveMesh mesh)
    {
        s.Gl = _gl;
        s.Mesh = mesh;
        Uploads++;
        (s.Vao, s.Vbo, s.Ebo) = Buffers(mesh.Vertices, mesh.Indices);
        if (mesh.WaterIndices.Length == 0) return;
        (s.WaterVao, s.WaterVbo, s.WaterEbo) = Buffers(mesh.Water, mesh.WaterIndices);
        s.Air = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture31);
        _gl.BindTexture(TextureTarget.Texture3D, s.Air);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (sbyte* p = mesh.Solid.Kept)
            _gl.TexImage3D(TextureTarget.Texture3D, 0, (int)InternalFormat.R8SNorm, (uint)mesh.Solid.Nx, (uint)mesh.Solid.Ny, (uint)mesh.Solid.Nz, 0,
                           PixelFormat.Red, PixelType.Byte, p);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureWrapR, (int)TextureWrapMode.ClampToEdge);
    }

    private unsafe (uint Vao, uint Vbo, uint Ebo) Buffers(CaveVertex[] vertices, uint[] indices)
    {
        uint vao = _gl.GenVertexArray(), vbo = _gl.GenBuffer(), ebo = _gl.GenBuffer();
        _gl.BindVertexArray(vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        _gl.BufferData<CaveVertex>(BufferTargetARB.ArrayBuffer, vertices.AsSpan(), BufferUsageARB.StaticDraw);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, ebo);
        _gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, indices.AsSpan(), BufferUsageARB.StaticDraw);
        void Part(uint at, int count, VertexAttribPointerType type, bool unit, int offset)
        {
            _gl.EnableVertexAttribArray(at);
            _gl.VertexAttribPointer(at, count, type, unit, CaveVertex.Size, (void*)offset);
        }
        Part(0, 3, VertexAttribPointerType.Float, false, 0);
        Part(1, 4, VertexAttribPointerType.Byte, true, 12);
        Part(2, 4, VertexAttribPointerType.UnsignedByte, true, 16);
        Part(3, 1, VertexAttribPointerType.Float, false, 20);
        Part(4, 2, VertexAttribPointerType.Float, false, 24);
        _gl.BindVertexArray(0);
        return (vao, vbo, ebo);
    }

    private Vec3 _camera, _eye;
    private double _eyeLevel;

    /// <summary>Takes down where this frame is drawn from. Metres above the sea.</summary>
    public void Begin(Vec3 camera, double eyeLevel)
    {
        (_camera, _eyeLevel, _eye) = (camera, eyeLevel, camera * (Geo.Radius + eyeLevel));
        Drawn = Triangles = 0;
    }

    private static double Rise(double metres) => 1 - Geo.Smooth(Cut, Seen, metres);

    private double Off(Shown s) => (s.Cave.Mouth * (Geo.Radius + s.Cave.Level) - _eye).Length;

    /// <summary>Tells a pass about the mouths: where to leave the ground out and where nothing may grow.</summary>
    public void Mouths(Func<string, int> location, Vec3 anchor, Vec3 east, Vec3 north)
    {
        int count = 0;
        // Only the ground is painted far off. The plants have many corners, and each looks at every mouth.
        bool paints = location("uCaveC") >= 0;
        Span<float> a = stackalloc float[CaveGlsl.Most * 4], b = stackalloc float[CaveGlsl.Most * 4], c = stackalloc float[CaveGlsl.Most * 4],
                    d = stackalloc float[CaveGlsl.Most * 4], e = stackalloc float[CaveGlsl.Most * 4];
        foreach (Shown s in _near)
        {
            if (count == CaveGlsl.Most) break;
            double off = Off(s);
            if (s.Mesh == null || off > (paints ? Painted : Seen)) continue;
            Cave cave = s.Cave;
            CavePlan plan = cave.Plan;
            Vec3 at = cave.Mouth * (Geo.Radius + cave.Level) - _eye, into = cave.Axes().In, delta = cave.Mouth - anchor;
            // The pyramid's frame is the camera's own east and north, measured from its anchor.
            Vec3 rel = cave.Mouth - _camera;
            double te = rel.Dot(east), tn = rel.Dot(north), k = 1 + (te * te + tn * tn) / 6;
            double offE = (_camera - anchor).Dot(east), offN = (_camera - anchor).Dot(north);
            double painted = 0.92 * Geo.Smooth(Painted, Painted * 0.55, off);
            Put(a, count, at.X, at.Y, at.Z, plan.Half);
            Put(b, count, into.X, into.Y, into.Z, plan.Height);
            Put(c, count, plan.Slant, plan.CutFrom, plan.CutTo, off < Cut ? 1 : painted);
            Put(d, count, plan.BowlAt, plan.BowlRadius, plan.BowlDepth, CaveSolid.TaperOf(plan.Kind));
            Put(e, count, offE + te * k, offN + tn * k, cave.Level, plan.BowlRadius > 0 ? plan.BowlRadius + 5 : plan.Half + 6);
            count++;
        }
        _gl.Uniform1(location("uCaveCount"), count);
        _gl.Uniform1(location("uCaveEye"), (float)_eyeLevel);
        if (count == 0) return;
        _gl.Uniform4(location("uCaveA"), CaveGlsl.Most, a);
        _gl.Uniform4(location("uCaveB"), CaveGlsl.Most, b);
        _gl.Uniform4(location("uCaveC"), CaveGlsl.Most, c);
        _gl.Uniform4(location("uCaveD"), CaveGlsl.Most, d);
        _gl.Uniform4(location("uCaveE"), CaveGlsl.Most, e);

        static void Put(Span<float> to, int i, double x, double y, double z, double w)
            => (to[i * 4], to[i * 4 + 1], to[i * 4 + 2], to[i * 4 + 3]) = ((float)x, (float)y, (float)z, (float)w);
    }

    /// <summary>Whether anything will be drawn at all this frame.</summary>
    public bool Visible => _near.Any(s => s.Mesh != null && Off(s) < Seen);

    /// <summary>The rock, or the water if asked for. The program is in use and has the shared uniforms.</summary>
    public unsafe void Draw(Func<string, int> location, bool water, bool shadow = false)
    {
        foreach (Shown s in _near)
        {
            double off = Off(s);
            if (s.Mesh == null || off > Seen || (water && s.WaterVao == 0) || (shadow && off > 260)) continue;
            Cave cave = s.Cave;
            Vec3 at = cave.Mouth * (Geo.Radius + cave.Level) - _eye;
            var (right, up, into) = cave.Axes();
            void Set3(string name, Vec3 v) => _gl.Uniform3(location(name), (float)v.X, (float)v.Y, (float)v.Z);
            Set3("uAt", at);
            Set3("uRight", right);
            Set3("uUp", up);
            Set3("uIn", into);
            _gl.Uniform1(location("uLevel0"), (float)cave.Level);
            _gl.Uniform1(location("uRise"), (float)Rise(off));
            _gl.Uniform1(location("uCaveEye"), (float)_eyeLevel);
            _gl.Uniform1(location("uKind"), (int)cave.Kind);
            _gl.Uniform4(location("uCountry"), (float)s.Country.Moisture, (float)s.Country.Temperature, (float)s.Country.Ash, (float)(Lamp));
            if (water)
            {
                CaveSolid solid = s.Mesh.Solid;
                const float cell = CaveSolid.Cell;
                _gl.ActiveTexture(TextureUnit.Texture31);
                _gl.BindTexture(TextureTarget.Texture3D, s.Air);
                _gl.Uniform1(location("caveAir"), 31);
                _gl.Uniform3(location("uAirFrom"), solid.X0 - cell / 2, solid.Y0 - cell / 2, solid.Z0 - cell / 2);
                _gl.Uniform3(location("uAirSize"), solid.Nx * cell, solid.Ny * cell, solid.Nz * cell);
            }
            int count = water ? s.Mesh.WaterIndices.Length : s.Mesh.Indices.Length;
            _gl.BindVertexArray(water ? s.WaterVao : s.Vao);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)count, DrawElementsType.UnsignedInt, null);
            if (shadow || water) continue;
            Drawn++;
            Triangles += count / 3;
        }
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        foreach (Shown s in _shown.Values) s.Dispose();
        _survey.Dispose();
    }
}
