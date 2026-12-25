using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>The part of the surface view that has to do with being under water.</summary>
public sealed partial class GlSurfaceRenderer
{
    /// <summary>How near the sea floor an eye may come, metres, and how little is not worth going under for.</summary>
    private const double BottomClearance = 0.9, LeastDive = 0.7;

    private double _dive;
    private GlProgram? _depths;
    private uint _sceneFbo, _sceneTex;
    private int _sceneWidth, _sceneHeight;

    /// <summary>How deep the sea is under the camera, metres; 0 over land.</summary>
    public double SeaDepth { get; private set; }

    /// <summary>How far under the surface the eye was in the last frame, metres; 0 for over it.</summary>
    public double Dived => _dive;

    /// <summary>The deepest one can go here, or 0 where there is no water to dive in.</summary>
    public double DeepestDive => SeaDepth - BottomClearance is var room && room >= LeastDive ? room : 0;

    /// <summary>Lets the eye sink or rise towards where it is wanted, as far as the sea floor lets it.</summary>
    private void Descend(RenderOptions options, double dt)
    {
        double want = Math.Min(options.DiveMeters, DeepestDive);
        if (options.Projection != ProjectionKind.Surface || want < LeastDive || _caves?.Inside != null) want = 0;
        if (WaitForGround) { _dive = want; return; }
        _dive += (want - _dive) * (1 - Math.Exp(-5 * Math.Clamp(dt, 0, 0.1)));
        // Near the surface one is either under it or over it.
        if (want <= 0 && _dive < 0.45) _dive = 0;
        else if (want > 0) _dive = Math.Max(_dive, 0.45);
    }

    private (Planet Planet, LandKey Key, Task<SurfaceQuery> Work)? _look;

    /// <summary>
    /// The ground as the processor sees it, or null while that is being got ready: it takes a second or two,
    /// and nobody should have to wait for it at the window.
    /// </summary>
    private SurfaceQuery? Look(Planet planet, RenderOptions options)
    {
        LandKey key = LandKey.Of(options);
        if (_look is not { } look || !ReferenceEquals(look.Planet, planet) || look.Key != key)
        {
            RenderOptions copy = options.Clone();
            _look = look = (planet, key, Task.Factory.StartNew(() => new SurfaceQuery(planet, copy, copy.RiverThreshold),
                                                               CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        }
        return WaitForGround || look.Work.IsCompletedSuccessfully ? look.Work.Result : null;
    }

    /// <summary>The ground of a planet as it is drawn here, if it is ready to be asked.</summary>
    public SurfaceQuery? GroundOf(Planet planet, RenderOptions options) => Look(planet, options);

    /// <summary>How brightly the lamp burns, how clear the water is, and how much of it is frozen over.</summary>
    private (double Lamp, double Clarity, double Frozen) DiverSees(Planet planet, RenderOptions options, Vec3 position)
    {
        if (_dive <= 0) return (0, 1, 0);
        double warmth = Look(planet, options)?.SiteAt(position, 2).Temperature ?? 0.5;
        double clarity = Math.Clamp(0.75 * Geo.Smooth(25, 260, SeaDepth) + 0.80 * Geo.Smooth(0.50, 0.78, warmth), 0, 1);
        double day = Geo.Smooth(-0.12, 0.25, (options.SunFromClock ? options.SunWorldFromClock() : position).Dot(position));
        double light = day * Math.Exp(-_dive * 0.018);
        return (1 - Geo.Smooth(0.15, 0.72, light), clarity, Geo.Smooth(Biomes.IceTemperature, Biomes.IceTemperature - 0.018, warmth));
    }

    private void MakeDepths() => _depths ??= new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource,
        Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + DepthsGlsl.Main));

    /// <summary>Lays the sea over the finished picture of everything in it.</summary>
    private unsafe void DrawDepths(Action<GlProgram> shared, Action<GlProgram> screen, double originE, double originN, double seconds, double frozen, int rw, int rh)
    {
        _clock?.Mark("depths");
        MakeDepths();
        if (_sceneFbo == 0 || rw != _sceneWidth || rh != _sceneHeight)
        {
            if (_sceneFbo != 0) { _gl.DeleteFramebuffer(_sceneFbo); _gl.DeleteTexture(_sceneTex); }
            (_sceneTex, _sceneFbo) = Target(rw, rh, InternalFormat.Rgba8);
            (_sceneWidth, _sceneHeight) = (rw, rh);
        }
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _fbo);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _sceneFbo);
        _gl.BlitFramebuffer(0, 0, rw, rh, 0, 0, rw, rh, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)rw, (uint)rh);

        _gl.Disable(EnableCap.Blend);
        _gl.DepthMask(false);
        _gl.DepthFunc(DepthFunction.Always);
        _depths!.Use();
        shared(_depths);
        screen(_depths);
        _gl.ActiveTexture(TextureUnit.Texture5);
        _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
        _depths.SetInt("depthTex", 5);
        _gl.ActiveTexture(TextureUnit.Texture7);
        _gl.BindTexture(TextureTarget.Texture2D, _sceneTex);
        _depths.SetInt("sceneTex", 7);
        _depths.SetFloat("uSeaCold", (float)frozen);
        // They sink, and what current there is takes them along. The pattern repeats every 128 m.
        static float Wrap(double x) => (float)(x - Math.Floor(x / 128) * 128);
        _gl.Uniform3(_depths.L("uDrift"), Wrap(originE + 0.05 * seconds), Wrap(originN + 0.03 * seconds), Wrap(-_dive + 0.02 * seconds));
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }
}
