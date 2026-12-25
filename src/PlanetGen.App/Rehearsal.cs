using System.Diagnostics;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Has the graphics driver compile everything before the window needs it.
///
/// The first time on a computer, and again after a new driver or a change to the shaders, that takes about
/// half a minute in which the thread that asks for it can do nothing else: the window would hang. So a
/// second renderer asks, on a thread and in a window of its own that nobody sees, and draws one small
/// picture, because a good deal is compiled only when something is first drawn with it. The driver keeps
/// what it made, and any context that is made afterwards finds it ready: the window has to make itself a
/// new one. (Contexts that share their objects would not need that, but they also wait for each other.)
/// </summary>
internal sealed class Rehearsal
{
    /// <summary>Milliseconds. Making the largest program takes a tenth of this when the driver still has it, and many times this when not.</summary>
    private const int Long = 1200;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile bool _needed;

    /// <summary>Whether the driver had nothing ready.</summary>
    public bool Needed => _needed;

    public double Seconds => _clock.Elapsed.TotalSeconds;

    /// <summary>What went wrong. It is no reason not to draw: the real renderer will see for itself.</summary>
    public string? Note { get; private set; }

    /// <param name="sheets">Any planet will do, so it takes the one that is to be shown. Used only if it has to be.</param>
    /// <param name="after">Called on another thread.</param>
    public Rehearsal(Task<PlanetSheets> sheets, Action after)
    {
        var thread = new Thread(() =>
        {
            try { Run(sheets); }
            catch (Exception e) { Note = e.GetBaseException().Message; }
            after();
        }) { IsBackground = true, Name = "shader rehearsal" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void Run(Task<PlanetSheets> sheets)
    {
        using var canvas = new GpuSkiaCanvas { Size = new Size(320, 180) };
        _ = canvas.Handle;
        if (!canvas.TryInitialize() || canvas.RawGl is not { } gl) return;

        using (new System.Threading.Timer(_ => _needed = true, null, Long, Timeout.Infinite))
            GlSurfaceRenderer.TryLargestProgram(gl);
        if (!_needed) return;

        using var renderer = new GlSurfaceRenderer(gl) { Prepared = sheets.Result };
        renderer.MakeAllPrograms();
        // No towns and no plants: they are drawn much like everything else, and would have to be made first.
        var options = new RenderOptions { Projection = ProjectionKind.Surface, ShowWorkedLand = false, ShowProps = false, ShowCaves = false };
        for (int i = 0; i < 2; i++) renderer.Render(sheets.Result.Planet, options, canvas.Width, canvas.Height, 1f, i / 60.0);
        gl.Finish();
    }
}
