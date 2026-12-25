using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering.Medieval;
using PlanetGen.Rendering.Wildlife;
using Silk.NET.OpenGL;
using SkiaSharp;

namespace PlanetGen.App;

/// <summary>One model at its three levels of detail, made when it is first seen.</summary>
public sealed class KitModel
{
    internal KitModel(Func<int, KitMesh[]> make, float radius)
    {
        Make = make;
        Radius = radius;
    }

    /// <summary>One mesh, or the poses of a cycle: the same corners in the same order, moved.</summary>
    internal Func<int, KitMesh[]> Make { get; }

    /// <summary>Metres from the foot to the farthest corner. A guess until the model has been made.</summary>
    public float Radius { get; internal set; }

    /// <summary>
    /// How large the smallest thing about it is, next to a house. A house may be drawn with its middle level of
    /// detail when a pixel covers a hand's breadth of it; a hare is gone by then.
    /// </summary>
    internal float Grain { get; init; } = 1;

    internal readonly record struct Slot(int BaseVertex, int FirstIndex, int IndexCount, int PoseVertices, int LidCount);
    internal readonly Slot?[] Slots = new Slot?[3];
    internal readonly bool[] Asked = new bool[3];
    /// <summary>This frame's instances at each level of detail.</summary>
    internal readonly List<float>[] Queued = { new(), new(), new() };
    internal bool Listed;
    /// <summary>Tops of its chimneys, in the model's own metres.</summary>
    internal Vector3[] Chimneys = [];
    /// <summary>Where its signal fire burns, if it is a lighthouse.</summary>
    internal Vector3? Beacon;
    /// <summary>Fires to cook on, and torches that are lit after dark.</summary>
    internal Vector3[] Hearths = [], Torches = [];
    /// <summary>Whether it has any fire that can be seen from farther off than smoke can.</summary>
    internal bool Shines;
}

/// <summary>
/// Something that never moves, worked out once: a town has tens of thousands of these, and every picture goes
/// through all that are in view.
/// </summary>
internal struct Standing
{
    /// <summary>Where it stands, and the point of the sea below it, in metres from the planet's middle.</summary>
    public Vec3 Middle, Foot;
    public KitModel Model;
    /// <summary>How far it is drawn, metres, and how much larger it is than its model.</summary>
    public double Range, Size;

    public static Standing Of(KitModel model, in KitPlace place, double range) => new()
    {
        Middle = place.At * (Geo.Radius + place.Level), Foot = place.At * Geo.Radius,
        Model = model, Range = range, Size = place.Scale * Math.Max(1, place.StretchX)
    };
}

/// <summary>Where a model stands, and how.</summary>
public struct KitPlace
{
    /// <summary>Middle of the foot, as a unit vector.</summary>
    public Vec3 At;
    /// <summary>Height of the foot above the sea, metres.</summary>
    public double Level;
    /// <summary>The way +Z of the model points, and the way +Y does.</summary>
    public Vec3 Forward, Up;
    public float Scale, StretchX;
    /// <summary>
    /// 1 to lie on the drawn ground whatever its shape, 0 to stand at its level, -1 never to follow the
    /// ground. <see cref="Afoot"/> stands on the drawn ground without bending to it, <see cref="Afloat"/>
    /// rides the drawn sea, and <see cref="Stepping"/> is for four feet: upright, each foot on the ground under it.
    /// </summary>
    public float Ground;
    public const float Afoot = 2, Afloat = 3, Stepping = 4;
    /// <summary>Metres above whatever it stands on, for something afoot.</summary>
    public float Lift;
    /// <summary>For a model with poses: which, 0..8, and how far on to the next.</summary>
    public float Pose;
    /// <summary>0xBBGGRR over the whole model.</summary>
    public uint Tint;
    /// <summary>Decides which windows are lit.</summary>
    public float Seed;

    public static KitPlace On(Vec3 at, double heading, double level, float seed = 0)
    {
        Vec3.TangentFrame(at, out Vec3 east, out Vec3 north);
        return new KitPlace
        {
            At = at, Level = level, Up = at, Forward = north * Math.Cos(heading) + east * Math.Sin(heading),
            Scale = 1, StretchX = 1, Tint = 0xFFFFFF, Seed = seed
        };
    }
}

/// <summary>
/// Draws the medieval kit: any number of any models, each at the level of detail its size on screen
/// deserves.
///
/// Models share one vertex and one index buffer. Every frame the scene queues what it has; here it is
/// measured from the camera in double precision, thrown out if it cannot be seen, and sorted by model
/// so that each takes one draw call. Models are built on other threads. Until one is ready the next
/// coarser copy stands in, and failing that nothing.
/// </summary>
public sealed class KitRenderer : IDisposable
{
    internal const int InstanceFloats = 20;
    private const int VertexBytes = 28, MaxInstances = 60_000;

    private readonly GL _gl;
    private readonly uint _vao, _instances;
    private uint _vertices, _indices, _albedo, _normal;
    private readonly uint _corners;         // the vertex buffer again, as a table the shader can look poses up in
    // As much as a city and its people need: to move to a larger buffer half-way means to copy it all.
    private int _vertexRoom = 1 << 22, _indexRoom = 1 << 22, _vertexCount, _indexCount;
    private readonly float[] _tile = new float[Enum.GetValues<KitMaterial>().Length];

    private readonly ConcurrentDictionary<object, KitModel> _models = new();
    private readonly ConcurrentQueue<(KitModel Model, int Lod)> _wanted = new();
    private readonly ConcurrentQueue<Made> _made = new();
    private readonly record struct Made(KitModel Model, int Lod, int Poses, byte[] Vertices, uint[] Indices, int LidCount, float Radius, Vector3[] Chimneys, Vector3? Beacon, Vector3[] Hearths, Vector3[] Torches);
    /// <summary>How many bytes of models go to the card with one picture, about.</summary>
    private const int Parcel = 1_500_000;
    private readonly List<Made> _parcel = new();
    private byte[] _packedVertices = [];
    private uint[] _packedIndices = [];
    private Task? _maker;

    private readonly List<KitModel> _queue = new();
    private readonly List<(KitModel.Slot Slot, int First, int Count)> _draws = new();
    private readonly float[] _data = new float[MaxInstances * InstanceFloats];

    private Vec3 _camera, _eye, _forward, _right, _up;
    private double _altitude, _pixelAngle, _sideNormal, _topNormal, _sideCos, _topCos;

    /// <summary>Where the smoke of the houses goes. Null for none.</summary>
    public Vapour? Vapour { get; set; }

    public string? Note { get; private set; }
    public int InstancesDrawn { get; private set; }
    public long TrianglesDrawn { get; private set; }

    public KitRenderer(GL gl)
    {
        _gl = gl;
        _vao = gl.GenVertexArray();
        _instances = gl.GenBuffer();
        _vertices = gl.GenBuffer();
        _indices = gl.GenBuffer();
        _corners = gl.GenTexture();
        unsafe
        {
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vertices);
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_vertexRoom * VertexBytes), null, BufferUsageARB.StaticDraw);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(MaxInstances * InstanceFloats * sizeof(float)), null, BufferUsageARB.StreamDraw);
            gl.BindVertexArray(_vao);
            gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _indices);
            gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(_indexRoom * sizeof(uint)), null, BufferUsageARB.StaticDraw);
        }
        Describe();
        LoadMaterials();
    }

    private unsafe void Describe()
    {
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vertices);
        void Vertex(uint at, int size, VertexAttribPointerType type, bool unit, int offset)
        {
            _gl.EnableVertexAttribArray(at);
            _gl.VertexAttribPointer(at, size, type, unit, VertexBytes, (void*)offset);
        }
        Vertex(0, 3, VertexAttribPointerType.Float, false, 0);
        Vertex(1, 3, VertexAttribPointerType.Byte, true, 12);
        Vertex(4, 1, VertexAttribPointerType.UnsignedByte, false, 15);
        Vertex(2, 2, VertexAttribPointerType.Float, false, 16);
        Vertex(3, 4, VertexAttribPointerType.UnsignedByte, true, 24);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
        for (uint i = 0; i < 5; i++)
        {
            _gl.EnableVertexAttribArray(5 + i);
            _gl.VertexAttribPointer(5 + i, 4, VertexAttribPointerType.Float, false, InstanceFloats * sizeof(float), (void*)(i * 4 * sizeof(float)));
            _gl.VertexAttribDivisor(5 + i, 1);
        }
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _indices);
        _gl.BindVertexArray(0);
        _gl.BindTexture(TextureTarget.TextureBuffer, _corners);
        _gl.TexBuffer(TextureTarget.TextureBuffer, SizedInternalFormat.R32ui, _vertices);
    }

    // ---------------------------------------------------------------- models

    /// <summary>
    /// The model for a key, to be made by <paramref name="make"/> when it is first drawn. Safe to call
    /// from any thread. Equal keys must mean equal models.
    /// </summary>
    public KitModel Model(object key, Func<int, KitMesh> make, float radius = 12)
        => _models.GetOrAdd(key, _ => new KitModel(lod => new[] { make(lod) }, radius));

    /// <summary>The same for something that moves: <paramref name="make"/> gives the eight poses of its cycle.</summary>
    public KitModel Cycle(object key, Func<int, KitMesh[]> make, float radius = 2)
        => _models.GetOrAdd(key, _ => new KitModel(make, radius));

    /// <summary>The same for an animal or a plant, any number of poses: its levels of detail go by its size.</summary>
    /// <param name="radius">Metres, as it really is.</param>
    public KitModel Living(object key, Func<int, KitMesh[]> make, float radius)
        => _models.GetOrAdd(key, _ => new KitModel(make, radius) { Grain = Math.Clamp(radius / 6, 0.004f, 1) });

    private void MakeWanted(bool now)
    {
        void Run()
        {
            var jobs = new List<(KitModel Model, int Lod)>();
            while (_wanted.TryDequeue(out var job)) jobs.Add(job);
            // The near ones are asked for first and wanted first. Leave most of the machine to others.
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 4) }, job =>
            {
                KitMesh[] poses = job.Model.Make(job.Lod);
                if (job.Lod == 2) Reglaze(poses[0]);
                _made.Enqueue(new Made(job.Model, job.Lod, poses.Length, Pack(poses), [.. poses[0].Indices, .. poses[0].Lid], poses[0].Lid.Count,
                               poses[0].Vertices.Count == 0 ? 0 : MathF.Sqrt(poses.Max(p => p.Vertices.Max(v => v.Position.LengthSquared()))),
                               poses[0].Anchors.Where(a => a.Kind is "chimney" or "smoke").Select(a => a.Position).ToArray(),
                               poses[0].Anchors.Where(a => a.Kind == "beacon").Select(a => (Vector3?)a.Position).FirstOrDefault(),
                               poses[0].Anchors.Where(a => a.Kind == "fire").Select(a => a.Position).ToArray(),
                               poses[0].Anchors.Where(a => a.Kind == "torch").Select(a => a.Position).ToArray()));
            });
        }
        if (now) { _maker?.Wait(); _maker = null; Run(); }
        else if (!_wanted.IsEmpty && _maker is null or { IsCompleted: true })
        {
            if (_maker is { IsFaulted: true }) Note ??= "kit: " + _maker.Exception!.GetBaseException().Message;
            _maker = Core.Internal.Work.Aside(Run);
        }

        // A frame's worth at a time, and all of it in one go: the card is busy with what it was sent before, and every
        // single piece makes the driver work its way round that. The people of a city are a thousand models.
        long room = now ? long.MaxValue : Parcel;
        _parcel.Clear();
        while (room > 0 && _made.TryDequeue(out var m))
        {
            room -= m.Vertices.Length + m.Indices.Length * 4L;
            _parcel.Add(m);
            if (m.Chimneys.Length > m.Model.Chimneys.Length) m.Model.Chimneys = m.Chimneys;
            m.Model.Beacon ??= m.Beacon;
            if (m.Hearths.Length > m.Model.Hearths.Length) m.Model.Hearths = m.Hearths;
            if (m.Torches.Length > m.Model.Torches.Length) m.Model.Torches = m.Torches;
            m.Model.Shines = m.Model.Beacon != null || m.Model.Hearths.Length + m.Model.Torches.Length > 0;
        }
        if (_parcel.Count > 0) Upload();
    }

    /// <summary>
    /// Puts a pane where each window of a far model was left out, so that a town seen from a hill at night
    /// is a scatter of lamps and not a dark heap.
    /// </summary>
    private static void Reglaze(KitMesh mesh)
    {
        if (mesh.Vertices.Exists(v => v.Material == KitMaterial.Glass)) return;
        ReadOnlySpan<Vector2> uv = [new(0, 0), new(0.8f, 0), new(0.8f, 1), new(0, 1)];
        foreach (KitAnchor a in mesh.Anchors)
        {
            if (a.Kind != "window") continue;
            Vector3 right = Vector3.Cross(Vector3.UnitY, a.Direction);
            if (right.LengthSquared() < 1e-4f) continue;
            right = Vector3.Normalize(right) * 0.4f;
            Vector3 at = a.Position + a.Direction * 0.06f, up = new(0, 0.5f, 0);
            mesh.Face(KitMaterial.Glass, 0xFFB0B0B0, [at - right - up, at + right - up, at + right + up, at - right + up], uv);
        }
    }

    private static byte[] Pack(KitMesh[] poses)
    {
        int corners = poses[0].Vertices.Count;
        byte[]? panes = Panes(poses[0]);
        var bytes = new byte[corners * poses.Length * VertexBytes];
        for (int i = 0; i < corners * poses.Length; i++)
        {
            KitVertex v = poses[i / corners].Vertices[i % corners];
            Span<byte> to = bytes.AsSpan(i * VertexBytes, VertexBytes);
            MemoryMarshal.Write(to, v.Position);
            to[12] = (byte)(sbyte)MathF.Round(Math.Clamp(v.Normal.X, -1, 1) * 127);
            to[13] = (byte)(sbyte)MathF.Round(Math.Clamp(v.Normal.Y, -1, 1) * 127);
            to[14] = (byte)(sbyte)MathF.Round(Math.Clamp(v.Normal.Z, -1, 1) * 127);
            to[15] = (byte)v.Material;
            MemoryMarshal.Write(to[16..], v.Uv);
            MemoryMarshal.Write(to[24..], v.Tint);
            if (panes != null) to[27] = panes[i % corners];
        }
        return bytes;
    }

    /// <summary>
    /// A number for every window of a model, the same over the whole of it, so that a lamp lights all of
    /// one and none of the next. Null if it has no glass.
    /// </summary>
    private static byte[]? Panes(KitMesh mesh)
    {
        if (!mesh.Vertices.Exists(v => v.Material == KitMaterial.Glass)) return null;
        var window = new int[mesh.Vertices.Count];
        for (int i = 0; i < window.Length; i++) window[i] = i;
        int Root(int i) { while (window[i] != i) i = window[i] = window[window[i]]; return i; }
        for (int i = 0; i + 2 < mesh.Indices.Count; i += 3)
        {
            int a = Root((int)mesh.Indices[i]);
            window[Root((int)mesh.Indices[i + 1])] = a;
            window[Root((int)mesh.Indices[i + 2])] = a;
        }
        var sum = new Dictionary<int, (Vector3 At, int Count)>();
        for (int i = 0; i < window.Length; i++)
        {
            if (mesh.Vertices[i].Material != KitMaterial.Glass) continue;
            var (at, count) = sum.GetValueOrDefault(Root(i));
            sum[Root(i)] = (at + mesh.Vertices[i].Position, count + 1);
        }
        var panes = new byte[window.Length];
        for (int i = 0; i < window.Length; i++)
        {
            if (!sum.TryGetValue(Root(i), out var pane)) { panes[i] = 255; continue; }
            // The casements of one window are panes of their own, a hand's breadth apart.
            Vector3 at = pane.At / pane.Count / 1.3f;
            panes[i] = (byte)(Geo.Hash((long)MathF.Round(at.X), (long)MathF.Round(at.Y), (long)MathF.Round(at.Z)) * 255);
        }
        return panes;
    }

    /// <summary>Sends everything in the parcel over, behind what is there already.</summary>
    private unsafe void Upload()
    {
        int corners = 0, indices = 0;
        foreach (Made m in _parcel) (corners, indices) = (corners + m.Vertices.Length / VertexBytes, indices + m.Indices.Length);
        if (_vertexCount + corners > _vertexRoom)
            _vertices = Grow(_vertices, BufferTargetARB.ArrayBuffer, _vertexCount * (long)VertexBytes, (_vertexRoom = Math.Max(_vertexRoom * 2, _vertexCount + corners)) * (long)VertexBytes);
        if (_indexCount + indices > _indexRoom)
            _indices = Grow(_indices, BufferTargetARB.ElementArrayBuffer, _indexCount * 4L, (_indexRoom = Math.Max(_indexRoom * 2, _indexCount + indices)) * 4L);

        if (_packedVertices.Length < corners * VertexBytes) _packedVertices = new byte[Math.Max(corners * VertexBytes, 2 * Parcel)];
        if (_packedIndices.Length < indices) _packedIndices = new uint[Math.Max(indices, Parcel / 2)];
        int corner = 0, index = 0;
        foreach (Made m in _parcel)
        {
            int count = m.Vertices.Length / VertexBytes;
            m.Vertices.CopyTo(_packedVertices, corner * VertexBytes);
            m.Indices.CopyTo(_packedIndices, index);
            m.Model.Slots[m.Lod] = new KitModel.Slot(_vertexCount + corner, _indexCount + index, m.Indices.Length - m.LidCount, m.Poses > 1 ? count / m.Poses : 0, m.LidCount);
            if (count > 0) m.Model.Radius = Math.Max(m.Radius, 0.1f);
            corner += count;
            index += m.Indices.Length;
        }
        _gl.BindVertexArray(0);
        _gl.BindBuffer(BufferTargetARB.CopyWriteBuffer, _vertices);
        fixed (byte* p = _packedVertices)
            _gl.BufferSubData(BufferTargetARB.CopyWriteBuffer, (nint)(_vertexCount * (long)VertexBytes), (nuint)(corners * (long)VertexBytes), p);
        _gl.BindBuffer(BufferTargetARB.CopyWriteBuffer, _indices);
        fixed (uint* p = _packedIndices)
            _gl.BufferSubData(BufferTargetARB.CopyWriteBuffer, (nint)(_indexCount * 4L), (nuint)(indices * 4L), p);
        _vertexCount += corners;
        _indexCount += indices;
        _parcel.Clear();
    }

    private unsafe uint Grow(uint old, BufferTargetARB target, long used, long room)
    {
        uint fresh = _gl.GenBuffer();
        _gl.BindVertexArray(0);
        _gl.BindBuffer(BufferTargetARB.CopyWriteBuffer, fresh);
        _gl.BufferData(BufferTargetARB.CopyWriteBuffer, (nuint)room, null, BufferUsageARB.StaticDraw);
        _gl.BindBuffer(BufferTargetARB.CopyReadBuffer, old);
        _gl.CopyBufferSubData(CopyBufferSubDataTarget.CopyReadBuffer, CopyBufferSubDataTarget.CopyWriteBuffer, 0, 0, (nuint)used);
        _gl.DeleteBuffer(old);
        if (target == BufferTargetARB.ArrayBuffer) _vertices = fresh; else _indices = fresh;
        Describe();
        return fresh;
    }

    // ---------------------------------------------------------------- one frame

    /// <param name="camera">The point of the ground the camera stands over.</param>
    /// <param name="altitude">Metres of the eye above the sea.</param>
    /// <param name="pixelAngle">Radians to a pixel.</param>
    public void Begin(Vec3 camera, double altitude, Vec3 forward, Vec3 right, Vec3 up, double tanHalf, double aspect, double pixelAngle)
    {
        _camera = camera;
        _altitude = altitude;
        _eye = camera * (Geo.Radius + altitude);
        (_forward, _right, _up) = (forward, right, up);
        _pixelAngle = pixelAngle;
        double side = Math.Atan(tanHalf * aspect), top = Math.Atan(tanHalf);
        (_sideNormal, _sideCos) = (Math.Sin(side), Math.Cos(side));
        (_topNormal, _topCos) = (Math.Sin(top), Math.Cos(top));
        foreach (KitModel model in _queue)
        {
            foreach (var list in model.Queued) list.Clear();
            model.Listed = false;
        }
        _queue.Clear();
    }

    /// <summary>
    /// Metres from the eye to a sphere's middle, or a negative number if the camera cannot see any of
    /// it. <paramref name="margin"/> widens it, for things whose shadow may fall into view.
    /// </summary>
    public double Sees(Vec3 at, double level, double radius, double margin = 0)
    {
        return Sees(at * (Geo.Radius + level) - _eye, radius + margin);
    }

    private double Sees(Vec3 v, double r)
    {
        double depth = v.Dot(_forward);
        if (depth < -r) return -1;
        if (Math.Abs(v.Dot(_right)) * _sideCos - depth * _sideNormal > r) return -1;
        if (Math.Abs(v.Dot(_up)) * _topCos - depth * _topNormal > r) return -1;
        return v.Length;
    }

    /// <summary>Whether the camera can see all of a sphere, so that nothing in it has to be asked about.</summary>
    public bool SeesAllOf(Vec3 at, double level, double radius)
    {
        Vec3 v = at * (Geo.Radius + level) - _eye;
        double depth = v.Dot(_forward);
        return depth > radius && Math.Abs(v.Dot(_right)) * _sideCos - depth * _sideNormal < -radius
                              && Math.Abs(v.Dot(_up)) * _topCos - depth * _topNormal < -radius;
    }

    /// <summary>What comes out of the mouths of a hot spring on the sea floor.</summary>
    public void Smoulder(KitModel model, in KitPlace place)
    {
        for (int i = 0; i < model.Chimneys.Length; i++)
            Vapour!.Smoker(Point(place, model.Chimneys[i]), (float)Geo.Hash(BitConverter.SingleToInt32Bits(place.Seed), (long)(place.At.X * 1e9), i) * 0.5f);
    }

    /// <summary>What comes out of the chimneys of a house, given how much of a fire there is under each.</summary>
    private void Smoke(KitModel model, in KitPlace place, double size, ReadOnlySpan<float> fires)
    {
        if (fires.IndexOfAnyExceptInRange(float.MinValue, 0.04f) < 0 || Sees(place.At, place.Level, size + 30) is < 0 or > 1400) return;
        for (int i = 0; i < Math.Min(model.Chimneys.Length, fires.Length); i++)
        {
            if (fires[i] <= 0.04f) continue;
            double seed = Geo.Hash(BitConverter.SingleToInt32Bits(place.Seed), (long)(place.At.X * 1e9), i) * 0.5;
            Vector3 c = model.Chimneys[i] * place.Scale;
            Vec3 side = place.Up.Cross(place.Forward);
            Vapour!.Chimney(place.At * (Geo.Radius + place.Level) + side * (c.X * place.StretchX) + place.Up * c.Y + place.Forward * c.Z, (float)seed, fires[i]);
        }
    }

    /// <summary>Where a point of a model is, in metres from the planet's middle.</summary>
    private static Vec3 Point(in KitPlace place, Vector3 of)
    {
        Vector3 c = of * place.Scale;
        return place.At * (Geo.Radius + place.Level) + place.Up.Cross(place.Forward) * (c.X * place.StretchX) + place.Up * c.Y + place.Forward * c.Z;
    }

    /// <summary>The fire in three numbers of the instance's one spare: its place in the model, to a decimetre. 0 for none.</summary>
    private static float PackFire(Vector3? fire)
        => fire is not { } f ? 0 : 1 + Math.Clamp((int)MathF.Round(f.Y * 10), 0, 639)
                                     + 640 * (Math.Clamp((int)MathF.Round((f.X + 5) * 10), 0, 99) + 100 * Math.Clamp((int)MathF.Round((f.Z + 5) * 10), 0, 99));

    /// <summary>Queues a model for this frame if it is in view and large enough to matter.</summary>
    /// <param name="fires">How much of a fire there is under each of its chimneys, 0..1.</param>
    public void Add(KitModel model, in KitPlace place, double range = double.MaxValue, ReadOnlySpan<float> fires = default)
    {
        Burn(model, place, fires);
        double size = model.Radius * place.Scale * Math.Max(1, place.StretchX), distance = Sees(place.At, place.Level, size, 25);
        if (distance < 0 || distance - size > range || size < distance * _pixelAngle * 0.8) return;
        int lod = LodOf(model, distance, size);
        if (lod < 0) return;
        Span<float> instance = Next(model, lod);
        Describe(place, instance);
        Finish(model, lod, place.At * Geo.Radius, instance);
    }

    /// <summary>The same for something that never moves. Its fires are for <see cref="Burn"/>.</summary>
    /// <param name="described">What <see cref="Describe"/> made of its place.</param>
    /// <param name="inside">Whether it is known to be in view.</param>
    internal void Add(in Standing it, ReadOnlySpan<float> described, bool inside)
    {
        KitModel model = it.Model;
        double size = model.Radius * it.Size;
        Vec3 v = it.Middle - _eye;
        double distance = inside ? v.Length : Sees(v, size + 25);
        if (distance < 0 || distance - size > it.Range || size < distance * _pixelAngle * 0.8) return;
        int lod = LodOf(model, distance, size);
        if (lod < 0) return;
        Span<float> instance = Next(model, lod);
        described.CopyTo(instance);
        Finish(model, lod, it.Foot, instance);
    }

    /// <summary>The smoke and the flames of a model.</summary>
    public void Burn(KitModel model, in KitPlace place, ReadOnlySpan<float> fires)
    {
        if (Vapour == null) return;
        if (model.Chimneys.Length > 0) Smoke(model, place, model.Radius * place.Scale * Math.Max(1, place.StretchX), fires);
        if (model.Beacon is { } brazier) Vapour.Beacon(Point(place, brazier), place.Seed);
        foreach (Vector3 hearth in model.Hearths) Vapour.Campfire(Point(place, hearth), place.Seed);
        if (Vapour.Dark > 0.02)
            for (int i = 0; i < model.Torches.Length; i++) Vapour.Torch(Point(place, model.Torches[i]), place.Seed + i * 0.37f);
    }

    /// <summary>The level of detail to draw it at, of those there are; the ones there are not are asked for. -1 if there are none.</summary>
    private int LodOf(KitModel model, double distance, double size)
    {
        // Metres a pixel covers there: what is finer than that need not be drawn.
        double pixel = Math.Max(distance - size * 0.6, 1) * _pixelAngle;
        int lod = pixel < 0.085 * model.Grain ? 0 : pixel < 0.42 * model.Grain ? 1 : 2;
        for (int i = lod; i < 3; i++)
        {
            if (model.Slots[i] != null) { lod = i; break; }
            if (!model.Asked[i])
            {
                model.Asked[i] = true;
                _wanted.Enqueue((model, i));
            }
            if (i == 2)
            {
                if (model.Slots[0] == null && model.Slots[1] == null) return -1;
                lod = model.Slots[1] != null ? 1 : 0;
            }
        }
        return lod;
    }

    /// <summary>Room for one more of a model in this picture.</summary>
    private Span<float> Next(KitModel model, int lod)
    {
        if (!model.Listed)
        {
            model.Listed = true;
            _queue.Add(model);
        }
        List<float> list = model.Queued[lod];
        int n = list.Count;
        CollectionsMarshal.SetCount(list, n + InstanceFloats);
        return CollectionsMarshal.AsSpan(list).Slice(n, InstanceFloats);
    }

    /// <summary>All of an instance that does not change with the camera or the model.</summary>
    internal static void Describe(in KitPlace place, Span<float> to)
    {
        (to[0], to[1], to[2], to[3]) = (0, 0, 0, (float)place.Level);
        (to[4], to[5], to[6], to[7]) = ((float)place.Forward.X, (float)place.Forward.Y, (float)place.Forward.Z, place.Ground);
        (to[8], to[9], to[10], to[11]) = ((float)place.Up.X, (float)place.Up.Y, (float)place.Up.Z, place.StretchX);
        (to[12], to[13], to[14], to[15]) = (place.Scale, place.Tint & 0xFFFFFF, place.Seed, 0);
        (to[16], to[17], to[18], to[19]) = (0, place.Pose, place.Lift, 0);
    }

    private void Finish(KitModel model, int lod, Vec3 foot, Span<float> instance)
    {
        Vec3 rel = foot - _eye;
        (instance[0], instance[1], instance[2]) = ((float)rel.X, (float)rel.Y, (float)rel.Z);
        instance[15] = model.Radius;
        instance[16] = model.Slots[lod]?.PoseVertices ?? 0;
        instance[19] = PackFire(model.Beacon);
    }

    /// <summary>
    /// Ends the queueing. With <paramref name="wait"/>, models still missing are made on the spot and
    /// true comes back: queue everything again to have them drawn.
    /// </summary>
    public bool End(bool wait)
    {
        TakeSkins(wait);
        bool missing = wait && !_wanted.IsEmpty;
        MakeWanted(missing);
        if (missing) return true;

        _draws.Clear();
        HasLids = false;
        int next = 0;
        TrianglesDrawn = 0;
        foreach (KitModel model in _queue)
        for (int lod = 0; lod < 3; lod++)
        {
            List<float> list = model.Queued[lod];
            int count = Math.Min(list.Count / InstanceFloats, MaxInstances - next);
            if (count <= 0 || model.Slots[lod] is not { } slot) continue;
            list.CopyTo(0, _data, next * InstanceFloats, count * InstanceFloats);
            _draws.Add((slot, next, count));
            HasLids |= slot.LidCount > 0;
            next += count;
            TrianglesDrawn += slot.IndexCount / 3L * count;
        }
        InstancesDrawn = next;
        if (next == 0) return false;
        unsafe
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instances);
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(MaxInstances * InstanceFloats * sizeof(float)), null, BufferUsageARB.StreamDraw);
            fixed (float* p = _data)
                _gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(next * InstanceFloats * sizeof(float)), p);
        }
        return false;
    }

    /// <summary>The texture unit the program's kitCorners must be set to.</summary>
    public const int CornerUnit = 25;

    /// <summary>Whether any open hull was queued.</summary>
    public bool HasLids { get; private set; }

    /// <summary>Draws what was queued with whatever program is bound.</summary>
    public void Draw() => Draw(lids: false);

    /// <summary>Draws only the lids over open hulls: no water belongs beyond them.</summary>
    public void DrawLids() => Draw(lids: true);

    private unsafe void Draw(bool lids)
    {
        if (_draws.Count == 0) return;
        _gl.ActiveTexture(TextureUnit.Texture0 + CornerUnit);
        _gl.BindTexture(TextureTarget.TextureBuffer, _corners);
        _gl.BindVertexArray(_vao);
        foreach (var (slot, first, count) in _draws)
        {
            if (lids && slot.LidCount == 0) continue;
            _gl.DrawElementsInstancedBaseVertexBaseInstance(GLEnum.Triangles, (uint)(lids ? slot.LidCount : slot.IndexCount), GLEnum.UnsignedInt,
                (void*)((slot.FirstIndex + (lids ? slot.IndexCount : 0)) * (long)sizeof(uint)), (uint)count, slot.BaseVertex, (uint)first);
        }
        _gl.BindVertexArray(0);
    }

    /// <summary>Binds the photographed surfaces.</summary>
    public void BindMaterials(Func<string, int> location, int unit)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, _albedo);
        _gl.Uniform1(location("kitAlbedo"), unit);
        _gl.ActiveTexture(TextureUnit.Texture0 + unit + 1);
        _gl.BindTexture(TextureTarget.Texture2DArray, _normal);
        _gl.Uniform1(location("kitNormal"), unit + 1);
        _gl.Uniform1(location("kitTile"), (uint)_tile.Length, _tile.AsSpan());
    }

    private void LoadMaterials()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "assets", "medieval");
        int layers = _tile.Length;
        Array.Fill(_tile, 2f);
        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
            _albedo = MakeArray(layers);
            _normal = MakeArray(layers);
            foreach (JsonProperty entry in manifest.RootElement.EnumerateObject())
            {
                if (entry.Value.ValueKind != JsonValueKind.Object || !entry.Value.TryGetProperty("layer", out JsonElement at)) continue;
                int layer = at.GetInt32();
                if (layer >= layers) continue;
                _tile[layer] = entry.Value.GetProperty("metres").GetSingle();
                Fill(_albedo, layer, Path.Combine(folder, entry.Value.GetProperty("albedo").GetString()!));
                Fill(_normal, layer, Path.Combine(folder, entry.Value.GetProperty("normal").GetString()!));
            }
            GenerateMipmaps();
            for (KitMaterial skin = WildlifeSkins.First; skin <= WildlifeSkins.Last; skin++) _tile[(int)skin] = WildlifeSkins.Metres(skin);
            _skins = Core.Internal.Work.Aside(() =>
            {
                var drawn = new (KitMaterial, byte[], byte[])[WildlifeSkins.Last - WildlifeSkins.First + 1];
                for (int i = 0; i < drawn.Length; i++)
                {
                    var skin = (KitMaterial)((int)WildlifeSkins.First + i);
                    (byte[] albedo, byte[] normal) = WildlifeSkins.Draw(skin);
                    drawn[i] = (skin, albedo, normal);
                }
                return drawn;
            });
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Note = "medieval textures: " + ex.Message;
        }
    }

    /// <summary>Fur and scales are drawn while the first pictures are already up.</summary>
    private Task<(KitMaterial Skin, byte[] Albedo, byte[] Normal)[]>? _skins;
    private int _skinsTaken;

    private void TakeSkins(bool wait)
    {
        if (_skins == null || !(wait || _skins.IsCompleted)) return;
        if (_skins.IsFaulted) { Note ??= "skins: " + _skins.Exception!.GetBaseException().Message; _skins = null; return; }
        var drawn = _skins.Result;
        do
        {
            var (skin, albedo, normal) = drawn[_skinsTaken++];
            Fill(_albedo, (int)skin, albedo);
            Fill(_normal, (int)skin, normal);
        } while (wait && _skinsTaken < drawn.Length);
        if (_skinsTaken < drawn.Length) return;
        _skins = null;
        GenerateMipmaps();
    }

    private void GenerateMipmaps()
    {
        foreach (uint t in new[] { _albedo, _normal })
        {
            _gl.BindTexture(TextureTarget.Texture2DArray, t);
            _gl.GenerateMipmap(TextureTarget.Texture2DArray);
        }
    }

    private unsafe void Fill(uint texture, int layer, byte[] rgba)
    {
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        fixed (byte* p = rgba)
            _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, layer, MaterialSize, MaterialSize, 1, PixelFormat.Rgba, PixelType.UnsignedByte, p);
    }

    private const int MaterialSize = 512;

    private unsafe uint MakeArray(int layers)
    {
        uint t = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, t);
        _gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.Rgba8, MaterialSize, MaterialSize, (uint)layers, 0,
                       PixelFormat.Rgba, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture2DArray, (TextureParameterName)0x84FE, 8f);   // anisotropy: streets are seen edge-on
        return t;
    }

    private unsafe void Fill(uint texture, int layer, string path)
    {
        using var decoded = PictureFile.Decode(path) ?? throw new IOException("cannot read " + Path.GetFileName(path));
        using var bitmap = new SKBitmap(new SKImageInfo(MaterialSize, MaterialSize, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (var canvas = new SKCanvas(bitmap)) canvas.DrawBitmap(decoded, new SKRect(0, 0, MaterialSize, MaterialSize));
        _gl.BindTexture(TextureTarget.Texture2DArray, texture);
        _gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, layer, MaterialSize, MaterialSize, 1,
                          PixelFormat.Rgba, PixelType.UnsignedByte, (void*)bitmap.GetPixels());
    }

    public void Dispose()
    {
        foreach (uint b in new[] { _vertices, _indices, _instances }) _gl.DeleteBuffer(b);
        foreach (uint t in new[] { _albedo, _normal }) if (t != 0) _gl.DeleteTexture(t);
        _gl.DeleteTexture(_corners);
        _gl.DeleteVertexArray(_vao);
    }

    // ---------------------------------------------------------------- shaders

    /// <summary>Needs FrameGlsl, PyramidGlsl and OceanGlsl before it. Also the vertex stage of the shadow pass.</summary>
    public const string Placing = """

        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec2 aUv;
        layout(location = 3) in vec4 aTint;
        layout(location = 4) in float aMaterial;
        layout(location = 5) in vec4 iAt;       // from the eye to the foot at sea level, metres; level
        layout(location = 6) in vec4 iForward;  // and how it follows the ground
        layout(location = 7) in vec4 iUp;       // and stretch along x
        layout(location = 8) in vec4 iLook;     // scale, tint, seed, radius
        layout(location = 9) in vec4 iPose;     // corners to a pose, or 0; which pose; metres above its footing; where its fire is, or 0
        uniform usamplerBuffer kitCorners;      // the vertex buffer, seven words to a corner
        uniform float uEyeLevel;                // metres above the sea that iAt was measured from

        // Height of the drawn mesh, metres: the ring that covers the place, morph and all.
        float drawnGround(vec2 en, out float spacing) {
            int lvl = pyrLodBase;
            while (lvl < pyrLodTop) {
                vec2 d = abs(en - pyrCentre[lvl]);
                if (max(d.x, d.y) <= pyrExtentOf(lvl)) break;
                lvl++;
            }
            vec2 at = abs(en - pyrCentre[lvl]) / pyrExtentOf(lvl);
            float morph = lvl < pyrLodTop ? clamp((max(at.x, at.y) - 0.8) / 0.2, 0.0, 1.0) : 0.0;
            float e = pyrMeshElev(en, lvl, pyrCentre[lvl]);
            if (morph > 0.0) e = mix(e, pyrMeshElev(en, lvl + 1, pyrCentre[lvl]), morph);
            spacing = pyrSpacingOf(lvl) * 6371000.0 * (1.0 + morph);
            return e * heightScale * 6371000.0;
        }

        void poseCorner(int pose, out vec3 p, out vec3 n) {
            int at = (gl_VertexID + pose * int(iPose.x)) * 7;
            p = uintBitsToFloat(uvec3(texelFetch(kitCorners, at).r, texelFetch(kitCorners, at + 1).r, texelFetch(kitCorners, at + 2).r));
            int packed4 = int(texelFetch(kitCorners, at + 3).r);
            n = vec3((packed4 << 24) >> 24, (packed4 << 16) >> 24, (packed4 << 8) >> 24) / 127.0;
        }

        /// The vertex, in metres from the eye.
        vec3 placed(out vec3 normal, out vec3 up) {
            vec3 corner = aPos, facing = aNormal;
            if (iPose.x > 0.5) {
                // Part way between two poses of the cycle.
                int from = int(iPose.y) & 7;
                vec3 q, m;
                poseCorner(from, corner, facing);
                poseCorner((from + 1) & 7, q, m);
                corner = mix(corner, q, fract(iPose.y));
                facing = mix(facing, m, fract(iPose.y));
            }
            up = normalize(iUp.xyz);
            vec3 zenith = normalize(camPos * (6371000.0 + uEyeLevel) + iAt.xyz);
            float level = iAt.w;
            vec3 sd = (iAt.xyz + camPos * uEyeLevel) / 6371000.0;
            vec2 t = vec2(dot(sd, east), dot(sd, north));
            vec2 en = pyrAnchorOff + t * (1.0 + dot(t, t) / 6.0);
            if (iForward.w > 2.5 && iForward.w < 3.5) {
                // Afloat. A hull spans the short waves and climbs the long ones.
                float want = 4.0 / R_METERS, reach = iLook.w * iLook.x;
                Ocean o = oceanAt((en - pyrAnchorOff) * R_METERS, waterDepthAt(en, want), shoreAt(en), reach * 0.16);
                level += o.height;
                vec3 lean = east * o.slope.x + north * o.slope.y;
                up = normalize(up - lean * 0.85);
            }
            vec3 forward = normalize(iForward.xyz - up * dot(up, iForward.xyz)), side = cross(up, forward);
            vec3 p = corner * vec3(iLook.x * iUp.w, iLook.x, iLook.x);

            if (iForward.w > 1.5 && iForward.w < 2.5) {
                float spacing;
                level = drawnGround(en, spacing) + iPose.z;
            }
            else if (iForward.w > 3.5) {
                // Leaning with the slope along the body and across it, legs and all.
                float spacing, unused, reach = max(0.12, 0.45 * iLook.w * iLook.x);
                level = drawnGround(en, spacing) + iPose.z;
                vec2 ahead = vec2(dot(forward, east), dot(forward, north)) * reach / 6371000.0, aside = vec2(dot(side, east), dot(side, north)) * reach * 0.5 / 6371000.0;
                float climb = (drawnGround(en + ahead, unused) - drawnGround(en - ahead, unused)) / (2.0 * reach);
                float bank = (drawnGround(en + aside, unused) - drawnGround(en - aside, unused)) / reach;
                p.y += p.z * clamp(climb, -1.2, 1.2) + p.x * clamp(bank, -1.0, 1.0);
            }
            else if (iForward.w > -0.5 && iForward.w < 1.5) {
                float spacing, drawn = drawnGround(en, spacing);
                // Close by the ground was levelled for the house. Far off the mesh is coarser than
                // the terrace, and the house goes along with whatever is drawn.
                level = mix(level, drawn, iForward.w > 0.5 ? 1.0 : smoothstep(3.0, 9.0, spacing));
                if (iForward.w > 0.5) {
                    // A length of hedge leans with the slope it runs along.
                    float reach = max(1.0, 0.5 * iLook.w * iUp.w), unused;
                    vec2 along = vec2(dot(side, east), dot(side, north)) * reach / 6371000.0;
                    p.y += corner.x * iUp.w * iLook.x * (drawnGround(en + along, unused) - drawnGround(en - along, unused)) / (2.0 * reach);
                }
            }
            normal = normalize(side * (facing.x / iUp.w) + up * facing.y + forward * facing.z);
            return iAt.xyz + zenith * level + camPos * (uEyeLevel - cameraAltitude() * 6371000.0)
                 + side * p.x + up * p.y + forward * p.z;
        }
        """;

    public const string VertexMain = Skins + """

        uniform mat4 uViewProj;
        out vec3 vRel, vNormal, vUp;
        out vec2 vUv;
        out vec3 vTint;
        out float vFoot;
        flat out int vMaterial;
        flat out float vPane;
        out float vShine;
        out vec4 vFire;                         // from the signal fire, metres; 1 if there is one

        void main() {
            vFire = vec4(0.0);
            if (iPose.w > 0.5) {
                float code = iPose.w - 1.0, xz = floor(code / 640.0);
                vFire = vec4(aPos - vec3(mod(xz, 100.0) * 0.1 - 5.0, mod(code, 640.0) * 0.1, floor(xz / 100.0) * 0.1 - 5.0), 1.0);
            }
            vec3 at = placed(vNormal, vUp);
            vRel = at / 6371000.0;
            vUv = aUv * vec2(iUp.w, 1.0);
            float t = iLook.y;
            vTint = aTint.rgb * vec3(mod(t, 256.0), mod(floor(t / 256.0), 256.0), floor(t / 65536.0)) / 255.0;
            // A ship's sides are not damp for being near the water, nor a horse's belly dirty.
            vFoot = iForward.w > 1.5 || aMaterial > 17.5 ? 1.3 : aPos.y * iLook.x;
            vMaterial = int(aMaterial + 0.5);
            vShine = vMaterial >= FIRST_SKIN ? 1.0 - aTint.a : 0.0;
            vPane = fract(aTint.a * 5.31 + iLook.z * 7.77);
            gl_Position = uViewProj * vec4(vRel, 1.0);
        }
        """;

    /// <summary>For a pass that only wants to know what is in front.</summary>
    public const string DepthFragmentMain = """

        in vec3 vRel;
        void main() { gl_FragDepth = depthOf(length(vRel)); }
        """;

    /// <summary>The texture unit of the distance to the nearest lid.</summary>
    public const int LidUnit = 30;

    /// <summary>For a pass with the lids alone: how far off they are.</summary>
    public const string LidFragmentMain = """

        in vec3 vRel;
        out float away;
        void main() { away = length(vRel); }
        """;

    /// <summary>For whatever draws water: whether that far off along this pixel's ray is inside a hull.</summary>
    public const string LidGlsl = """

        uniform sampler2D lidTex;
        uniform int uLids;
        bool underLid(float dist) { return uLids == 1 && texelFetch(lidTex, ivec2(gl_FragCoord.xy), 0).r < dist; }
        """;

    private const string Skins = """

        const int FIRST_SKIN = 18, SCALE = 25, SKIN = 26, REPTILE = 27, CORAL = 28, WEED = 29;
        """;

    public const string FragmentMain = Skins + """

        out vec4 fragColor;
        in vec3 vRel, vNormal, vUp;
        in vec2 vUv;
        in vec3 vTint;
        in float vFoot;
        flat in int vMaterial;
        flat in float vPane;
        in float vShine;                        // light of its own, 0 for nearly everything
        in vec4 vFire;
        uniform float uSeaTime;
        uniform float uStorm;
        uniform sampler2D foamPattern;
        uniform vec2 uFoamPatOff;
        uniform float uFlicker;
        uniform sampler2DArray kitAlbedo;
        uniform sampler2DArray kitNormal;
        uniform float kitTile[30];

        void main() {
            float dist = length(vRel);
            gl_FragDepth = depthOf(dist);
            vec3 view = vRel / dist, n = normalize(vNormal), up = normalize(vUp);
            vec2 uv = vec2(vUv.x, -vUv.y) / kitTile[vMaterial];
            vec3 albedo = texture(kitAlbedo, vec3(uv, float(vMaterial))).rgb * vTint;

            // The way the texture lies, from how it changes across the screen.
            vec3 bump = texture(kitNormal, vec3(uv, float(vMaterial))).xyz * 2.0 - 1.0;
            vec3 dp1 = dFdx(vRel) * 1e6, dp2 = dFdy(vRel) * 1e6;
            vec2 du1 = dFdx(vUv), du2 = dFdy(vUv);
            float det = du1.x * du2.y - du2.x * du1.y;
            if (abs(det) > 1e-12) {
                vec3 tangent = (dp1 * du2.y - dp2 * du1.y) / det;
                tangent = normalize(tangent - n * dot(n, tangent));
                n = normalize(tangent * bump.x + cross(n, tangent) * bump.y + n * max(bump.z, 0.2));
            }

            // Rain darkens and polishes what faces the sky, snow settles on it.
            vec2 laid = laidAt(up);
            float skyward = dot(n, up);
            laid.x *= smoothstep(-0.2, 0.5, skyward);
            laid.y *= smoothstep(0.28, 0.62, skyward + 0.10 * (bump.z - 0.8)) * (vMaterial == 17 ? 0.0 : vMaterial >= FIRST_SKIN ? 0.22 : 0.94);
            float zM = (cameraAltitude() + dot(vRel, camPos)) * 6371000.0;
            if (zM < 0.0) laid = vec2(0.0);
            albedo = mix(albedo * mix(1.0, 0.66, laid.x), vec3(0.91, 0.935, 0.97), laid.y);

            // Walls are damp and sheltered near the ground, and eaves and floors see little sky.
            float open = mix(0.72, 1.0, smoothstep(0.0, 1.3, vFoot)) * (0.62 + 0.38 * smoothstep(-0.9, 0.6, dot(n, up)));
            float lambert = max(dot(n, sunWorld), 0.0);
            float amb = ambientAt(up) * open;
            // From under the horizon the sun reaches no eaves.
            float sunlit = lambert * objectShadow(vRel * 6371000.0, normalize(vNormal)) * smoothstep(-0.04, 0.02, dot(sunWorld, up));
            vec3 lit = daylit(amb, sunlit) + moonLight(n, up);
            vec3 color;
            if (zM < 0.0) {
                // Down there light comes from every side but below, and the ripples overhead play on whatever faces them.
                const mat2 FINER = mat2(3.0, -1.0, 1.0, 3.0);
                vec2 en = vec2(dot(vRel, east), dot(vRel, north)) * (6371000.0 / 22.0);
                float net = lightNet(foamPattern, FINER * (en + uFoamPatOff), FINER * dFdx(en), FINER * dFdy(en), uSeaTime);
                lit *= daylightDown(zM) * (1.0 + netAt(zM) * (1.0 - 0.7 * uStorm) * smoothstep(-0.3, 0.5, dot(n, up)) * smoothstep(0.0, 0.3, dot(up, sunWorld)) * (1.5 * net - 0.05));
                color = albedo * (lit + lampLight(vRel * 6371000.0, n));
                if (vMaterial == SCALE || vMaterial == SKIN) {
                    // Scales throw light back like small mirrors when a side is turned to it.
                    float glint = pow(max(dot(reflect(view, n), up), 0.0), 10.0) * (vMaterial == SCALE ? 0.55 : 0.16);
                    color += glint * lit * (0.35 + 0.65 * albedo);
                }
            }
            else {
                color = albedo * (lit + fireLight(vRel * 6371000.0, n, up));
                color += skyGlow(reflect(view, n)) * (0.12 * max(dot(n, up), 0.0)) * albedo;
                if (vMaterial == SCALE || vMaterial == SKIN) {
                    float fres = 0.04 + 0.45 * pow(1.0 - max(dot(-view, n), 0.0), 4.0);
                    color += skyGlow(reflect(view, n)) * fres * 0.7 + vec3(1.0, 0.96, 0.88) * (pow(max(dot(reflect(view, n), sunWorld), 0.0), 60.0) * 0.5 * sunlit);
                }
            }
            if (vShine > 0.0) color += vTint * vShine * (1.0 - 0.75 * dot(lit, vec3(0.333)));

            if (laid.x > 0.0) color += skyGlow(reflect(view, n)) * (laid.x * (0.05 + 0.55 * pow(1.0 - max(dot(-view, n), 0.0), 4.0)) * 0.6);

            if (vFire.w > 0.5) {
                // The fire lights the lantern it burns in from the inside.
                float r2 = dot(vFire.xyz, vFire.xyz);
                vec3 back = -vFire.xyz / sqrt(r2 + 0.01);
                float faced = 0.45 + 0.55 * clamp(dot(n, up) * back.y + 0.6, 0.0, 1.0);
                color += albedo * vec3(1.0, 0.50, 0.16) * (uFlicker * faced * 3.4 / (1.0 + r2) * (1.0 - 0.8 * daylightAt(up)));
            }
            if (vMaterial == 17) {
                // Glass: the sky by day, a candle behind some of it at night.
                float fres = 0.10 + 0.6 * pow(1.0 - max(dot(-view, n), 0.0), 4.0);
                color = mix(color * 0.6, skyGlow(reflect(view, n)), fres);
                float dark = 1.0 - smoothstep(0.02, 0.30, daylightAt(up));
                // The mesh tells its panes apart by a jump in their uv, not a grid laid over the wall.
                float lit = step(0.42, vPane);
                color += vec3(1.0, 0.60, 0.24) * (0.95 * dark * lit);
            }
            fragColor = vec4(mix(color, hazeColor(view), fogOf(dist, cameraAltitude(), cameraAltitude() + dot(vRel, camPos))), 1.0);
        }
        """;
}
