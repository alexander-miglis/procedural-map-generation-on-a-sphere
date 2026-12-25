using System.Diagnostics;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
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
///
/// It does so at every start. What the driver has on its disk is not to be relied on: the second start after
/// a change used to hang for a quarter of a minute, although every program had been compiled in the first.
/// </summary>
internal sealed class Rehearsal
{
    /// <summary>Milliseconds. Making the largest program takes a tenth of this when the driver still has it, and many times this when not.</summary>
    private const int Long = 1200;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile bool _needed;

    /// <summary>Whether the driver had nothing ready, so that it takes long.</summary>
    public bool Needed => _needed;

    public double Seconds => _clock.Elapsed.TotalSeconds;

    /// <summary>What went wrong. It is no reason not to draw: the real renderer will see for itself.</summary>
    public string? Note { get; private set; }

    /// <param name="sheets">Any planet will do, so it takes the one that is to be shown.</param>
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

        // All that can be done while the maps of the planet are still being made.
        using var renderer = new GlSurfaceRenderer(gl);
        renderer.MakeAllPrograms();
        renderer.Prepared = sheets.Result;
        // No towns and no plants: they are drawn much like everything else, and would have to be made first.
        var options = new RenderOptions { Projection = ProjectionKind.Surface, ShowWorkedLand = false, ShowProps = false, ShowCaves = false, ShowWildlife = false };
        Planet planet = sheets.Result.Planet;
        for (int i = 0; i < 2; i++) renderer.Render(planet, options, canvas.Width, canvas.Height, 1f, i / 60.0);
        // And one from under water, wherever there is enough of it.
        var ground = new SurfaceQuery(planet, options, options.RiverThreshold);
        for (int i = 0; i < 200; i++)
        {
            var at = Vec3.FromLatLon(Math.Asin(2 * Geo.Hash(i, 1) - 1), Math.PI * (2 * Geo.Hash(i, 2) - 1));
            if (ground.SiteAt(at, 6).Height > -60) continue;
            (options.CameraLatitude, options.CameraLongitude, options.EyeHeightMeters, options.DiveMeters) = (at.Latitude * 180 / Math.PI, at.Longitude * 180 / Math.PI, 2, 8);
            renderer.Render(planet, options, canvas.Width, canvas.Height, 1f, 0.1);
            break;
        }
        // One that has to be stretched, as they are when the card cannot keep up.
        renderer.Render(planet, options, canvas.Width, canvas.Height, 0.9f, 0.2);
        gl.Finish();
        if (_needed) Town(renderer, planet);
        gl.Finish();
    }

    /// <summary>
    /// A small town with all that belongs to it. Houses, people, plants and rivers are compiled once more for the way
    /// each of them is first drawn, and added up that was two seconds of standing still just when there was something
    /// to see. It takes some seconds to make the town, so this is only for when the driver has nothing.
    /// </summary>
    private void Town(GlSurfaceRenderer renderer, Planet planet)
    {
        var options = new RenderOptions { Projection = ProjectionKind.Surface, EyeHeightMeters = 12, PitchDegrees = -6, ClockHours = 12 };
        var land = Inhabitants.LandFor(planet, options);
        if (land.People.Settlements.Count == 0) return;
        Vec3 at = land.People.Settlements.MinBy(s => Math.Abs(s.Population - 1500))!.Position;
        (options.CameraLatitude, options.CameraLongitude) = (at.Latitude * 180 / Math.PI, at.Longitude * 180 / Math.PI);
        // Noon there, when people are about.
        options.ClockHours = ((12 - at.Longitude * 12 / Math.PI) % 24 + 24) % 24;
        renderer.WaitForGround = true;
        renderer.Render(planet, options, 320, 180, 1f, 1);
        // And as the window does it, which does not wait for anything and smooths over time.
        renderer.WaitForGround = false;
        for (int i = 0; i < 3; i++) renderer.Render(planet, options, 320, 180, 1f, 1 + i / 60.0);
    }
}
