using System.Reflection;
using PlanetGen.App;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;

namespace PlanetGen.CaveCheck;

/// <summary>The real renderer in a window nobody looks at, for going from place to place with.</summary>
internal sealed class Stage : IDisposable
{
    private readonly Form _host = new() { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false };
    private readonly GpuSkiaCanvas _canvas = new() { Dock = DockStyle.Fill };
    private GlSurfaceRenderer? _renderer;
    private Exception? _failed;
    private double _seconds;

    public Planet Planet { get; }
    public RenderOptions Options { get; } = new() { SunFromClock = false, Projection = ProjectionKind.Surface };
    public GlSurfaceRenderer Renderer => _renderer!;
    public Action<GL>? After;

    /// <summary>If set, takes down what each frame cost on the graphics card and on the processor, milliseconds.</summary>
    public List<(double Gpu, double Cpu)>? Clocked;
    private readonly uint[] _stamps = new uint[2];

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern void DisableProcessWindowsGhosting();

    public Stage(int seed, int width, int height)
    {
        // A window that answers nothing for five seconds is taken for hung and painted no more.
        DisableProcessWindowsGhosting();
        Planet = Planet.Generate(new PlanetOptions { PointCount = 120000, Seed = seed });
        _host.Controls.Add(_canvas);
        _ = _canvas.Handle;
        if (!_canvas.TryInitialize()) throw new InvalidOperationException("no graphics card");
        _host.ClientSize = new Size(width, height);
        _host.Show();
        _canvas.RawFrame = (gl, w, h) =>
        {
            try
            {
                _renderer ??= new GlSurfaceRenderer(gl) { WaitForGround = true };
                if (Clocked != null)
                {
                    if (_stamps[0] == 0) gl.GenQueries(_stamps);
                    gl.QueryCounter(_stamps[0], QueryCounterTarget.Timestamp);
                }
                long before = System.Diagnostics.Stopwatch.GetTimestamp();
                bool drawn = _renderer.Render(Planet, Options, w, h, 1f, _seconds += 1 / 60.0, 1 / 60.0);
                if (Clocked != null)
                {
                    double cpu = System.Diagnostics.Stopwatch.GetElapsedTime(before).TotalMilliseconds;
                    gl.QueryCounter(_stamps[1], QueryCounterTarget.Timestamp);
                    gl.GetQueryObject(_stamps[0], QueryObjectParameterName.Result, out ulong a);
                    gl.GetQueryObject(_stamps[1], QueryObjectParameterName.Result, out ulong b);
                    Clocked.Add(((b - a) / 1e6, cpu));
                }
                After?.Invoke(gl);
                return drawn;
            }
            catch (Exception ex) { _failed ??= ex; return true; }
        };
    }

    public void Frames(int count)
    {
        for (int i = 0; i < count; i++) { _canvas.Invalidate(); _canvas.Update(); Application.DoEvents(); }
        if (_failed != null) throw new InvalidOperationException("frame failed: " + _failed, _failed);
    }

    public void Shot(string path)
    {
        _canvas.CaptureNextFrameTo = path;
        Frames(1);
    }

    public void Stand(double lat, double lon, double heading, double pitch, double eye)
        => (Options.CameraLatitude, Options.CameraLongitude, Options.HeadingDegrees, Options.PitchDegrees, Options.EyeHeightMeters)
            = (lat, lon, heading, pitch, eye);

    /// <summary>One level of the height pyramid as it was drawn last, metres above the sea, and where its texels lie.</summary>
    public (float[] Metres, Func<int, int, Vec3> Where) Level(int level)
    {
        var pyramid = (HeightPyramid)typeof(GlSurfaceRenderer).GetField("_pyramid", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Renderer)!;
        const int res = HeightPyramid.Res;
        var data = new float[res * res];
        After = gl =>
        {
            uint fbo = gl.GenFramebuffer();
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, pyramid.Texture, 0, level);
            unsafe { fixed (float* p = data) gl.ReadPixels(0, 0, res, res, PixelFormat.Red, PixelType.Float, p); }
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.DeleteFramebuffer(fbo);
        };
        Frames(1);
        After = null;
        double unit = 9000.0 * Options.SurfaceRelief;
        for (int i = 0; i < data.Length; i++) data[i] *= (float)unit;

        Vec3 camera = Vec3.FromLatLon(Options.CameraLatitude * Math.PI / 180, Options.CameraLongitude * Math.PI / 180);
        Vec3.TangentFrame(camera, out Vec3 east, out Vec3 north);
        Vec3 delta = camera - pyramid.Anchor;
        float[] centres = pyramid.Centres();
        double ce = centres[level * 2] - delta.Dot(east), cn = centres[level * 2 + 1] - delta.Dot(north), extent = HeightPyramid.ExtentOf(level);
        return (data, (x, y) =>
        {
            double e = ce + ((x + 0.5) / res * 2 - 1) * extent, n = cn + ((y + 0.5) / res * 2 - 1) * extent;
            return (camera + east * e + north * n).Normalized();
        });
    }

    public static double DetailFrequency(Planet planet, RenderOptions o) => Math.Max(4.0, Math.Sqrt(planet.RegionCount) / 2.0 * o.DetailFrequencyScale);

    public void Dispose()
    {
        _renderer?.Dispose();
        _host.Dispose();
    }
}
