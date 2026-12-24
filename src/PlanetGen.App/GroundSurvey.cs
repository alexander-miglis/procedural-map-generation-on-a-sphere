using System.Collections.Concurrent;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering.Caves;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Looks at the drawn ground where the camera is not. It has the graphics card run the very program
/// that fills the height pyramid, over a square of its own, and reads the answer back some frames
/// later without making anyone wait for it.
/// </summary>
public sealed class GroundSurvey : IGroundSurvey, IDisposable
{
    private const int WideSide = 256, CloseSide = 512;
    private const double WideStep = 4, CloseStep = 0.5;

    private sealed record Job(Vec3 Centre, bool Wide, TaskCompletionSource<GroundTile> Done);
    private sealed class Reading
    {
        public required Job Job;
        public uint Heights, Coast;
        public nint Fence;
    }

    private readonly GL _gl;
    private readonly ConcurrentQueue<Job> _jobs = new();
    private readonly List<Reading> _readings = new();
    private readonly uint _fbo, _wideHeight, _wideCoast, _closeHeight, _closeCoast;

    /// <summary>Tiles made so far.</summary>
    public int Made { get; private set; }

    public GroundSurvey(GL gl)
    {
        _gl = gl;
        _fbo = gl.GenFramebuffer();
        _wideHeight = Target(WideSide, InternalFormat.R32f, PixelFormat.Red);
        _wideCoast = Target(WideSide, InternalFormat.Rgba16f, PixelFormat.Rgba);
        _closeHeight = Target(CloseSide, InternalFormat.R32f, PixelFormat.Red);
        _closeCoast = Target(CloseSide, InternalFormat.Rgba16f, PixelFormat.Rgba);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.DrawBuffers(2, new[] { DrawBufferMode.ColorAttachment0, DrawBufferMode.ColorAttachment1 });
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private unsafe uint Target(int side, InternalFormat format, PixelFormat layout)
    {
        uint t = _gl.GenTexture();
        // Whatever was bound for drawing has to stay bound.
        _gl.ActiveTexture(TextureUnit.Texture31);
        _gl.BindTexture(TextureTarget.Texture2D, t);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)format, (uint)side, (uint)side, 0, layout, PixelType.Float, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.BindTexture(TextureTarget.Texture2D, 0);
        return t;
    }

    public Task<GroundTile> Wide(Vec3 centre) => Ask(centre, true);
    public Task<GroundTile> Close(Vec3 centre) => Ask(centre, false);

    private Task<GroundTile> Ask(Vec3 centre, bool wide)
    {
        var done = new TaskCompletionSource<GroundTile>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobs.Enqueue(new Job(centre, wide, done));
        return done.Task;
    }

    /// <summary>Squares asked for and not made, and made but not yet read back.</summary>
    public (int Asked, int Under) Waiting => (_jobs.Count, _readings.Count);

    public bool Busy => !_jobs.IsEmpty || _readings.Count > 0;

    /// <summary>
    /// Makes at most <paramref name="most"/> squares and hands out those that have arrived.
    /// <paramref name="place"/> gets the program and the middle of the square and sets what the
    /// ground is made from there; <paramref name="unit"/> is metres to a unit of height.
    /// </summary>
    public unsafe void Pump(uint program, uint vao, double detailFrequency, double unit, Action<uint, Vec3> place, int most, bool wait)
    {
        for (int i = 0; i < most && _jobs.TryDequeue(out Job? job); i++)
        {
            int side = job.Wide ? WideSide : CloseSide;
            double step = (job.Wide ? WideStep : CloseStep) / 6371000.0;
            _gl.UseProgram(program);
            place(program, job.Centre);
            void Set(string name, double v) => _gl.Uniform1(_gl.GetUniformLocation(program, name), (float)v);
            _gl.Uniform2(_gl.GetUniformLocation(program, "genCentre"), 0f, 0f);
            _gl.Uniform2(_gl.GetUniformLocation(program, "genAnchorOff"), 0f, 0f);
            Set("genExtent", step * side / 2);
            Set("genRes", side);
            Set("genLod", Math.Max(0, Math.Log2(0.5 / (step * detailFrequency))));

            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, job.Wide ? _wideHeight : _closeHeight, 0);
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, TextureTarget.Texture2D, job.Wide ? _wideCoast : _closeCoast, 0);
            _gl.Viewport(0, 0, (uint)side, (uint)side);
            _gl.Disable(EnableCap.DepthTest);
            _gl.Disable(EnableCap.Blend);
            _gl.BindVertexArray(vao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

            uint Fetch(ReadBufferMode from, PixelFormat layout, int values)
            {
                uint buffer = _gl.GenBuffer();
                _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, buffer);
                _gl.BufferData(BufferTargetARB.PixelPackBuffer, (nuint)(side * side * values * sizeof(float)), null, BufferUsageARB.StreamRead);
                _gl.ReadBuffer(from);
                _gl.ReadPixels(0, 0, (uint)side, (uint)side, layout, PixelType.Float, null);
                return buffer;
            }
            _readings.Add(new Reading
            {
                Job = job, Heights = Fetch(ReadBufferMode.ColorAttachment0, PixelFormat.Red, 1),
                Coast = job.Wide ? Fetch(ReadBufferMode.ColorAttachment1, PixelFormat.Rgba, 4) : 0,
                Fence = _gl.FenceSync(SyncCondition.SyncGpuCommandsComplete, SyncBehaviorFlags.None)
            });
            _gl.ReadBuffer(ReadBufferMode.ColorAttachment0);
            _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, 0);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        for (int i = 0; i < _readings.Count; i++)
        {
            Reading r = _readings[i];
            var state = _gl.ClientWaitSync(r.Fence, SyncObjectMask.Bit, wait ? 1_000_000_000ul : 0ul);
            if (state is GLEnum.TimeoutExpired or GLEnum.WaitFailed) continue;
            int side = r.Job.Wide ? WideSide : CloseSide;
            float[] Take(uint buffer, int values)
            {
                var data = new float[side * side * values];
                _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, buffer);
                fixed (float* p = data) _gl.GetBufferSubData(BufferTargetARB.PixelPackBuffer, 0, (nuint)(data.Length * sizeof(float)), p);
                _gl.DeleteBuffer(buffer);
                return data;
            }
            float[] heights = Take(r.Heights, 1);
            float[]? coast = r.Coast != 0 ? Take(r.Coast, 4) : null;
            _gl.BindBuffer(BufferTargetARB.PixelPackBuffer, 0);
            _gl.DeleteSync(r.Fence);
            _readings.RemoveAt(i--);
            Made++;
            for (int k = 0; k < heights.Length; k++) heights[k] = (float)(heights[k] * unit);
            r.Job.Done.TrySetResult(new GroundTile(r.Job.Centre, side, r.Job.Wide ? WideStep : CloseStep, heights, coast));
        }
    }

    public void Dispose()
    {
        while (_jobs.TryDequeue(out Job? job)) job.Done.TrySetCanceled();
        foreach (Reading r in _readings)
        {
            r.Job.Done.TrySetCanceled();
            _gl.DeleteBuffer(r.Heights);
            if (r.Coast != 0) _gl.DeleteBuffer(r.Coast);
            _gl.DeleteSync(r.Fence);
        }
        _readings.Clear();
        _gl.DeleteFramebuffer(_fbo);
        foreach (uint t in new[] { _wideHeight, _wideCoast, _closeHeight, _closeCoast }) _gl.DeleteTexture(t);
    }
}
