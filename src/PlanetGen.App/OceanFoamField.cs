using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The ocean's memory: a camera-following field holding how much foam is on the water.
///
/// Foam is the one part of a sea that cannot be a pure function of position and time. Whitecaps
/// are made where a crest breaks and then *stay behind* on water that is no longer breaking,
/// drifting and thinning; the streaks and patches that result are most of what tells the eye it is
/// looking at an ocean rather than an animated normal map. So this keeps state: each frame the field
/// is advected by the surface velocity, decayed, and topped up wherever the wave system says foam is
/// being generated.
///
/// The beach is not in here. How wet the sand is and where foam was left are histories too, but the
/// swash is regular enough to work them out exactly (SwashSystem in the shader), and 2 m texels are
/// far too coarse to hold them.
///
/// It is deliberately small and local (a kilometre or so around the camera, a couple of metres per
/// texel). Beyond it the water falls back to the purely procedural whitecaps, which look right in
/// the distance where persistence is not readable anyway -- the near/far split the ocean design
/// calls for.
///
/// R = foam coverage 0..1.
/// </summary>
public sealed class OceanFoamField : IDisposable
{
    /// <summary>Texels per side.</summary>
    public const int Res = 512;

    /// <summary>Half-extent of the field, in metres. 512 m over 512 texels is ~2 m per texel.</summary>
    public const double ExtentMetres = 512;

    private const double PlanetRadiusMetres = 6371000.0;

    private readonly GL _gl;
    private readonly uint[] _tex = new uint[2];
    private readonly uint[] _fbo = new uint[2];
    private int _read;

    /// <summary>Centre in anchor-frame radians, snapped to the texel grid so the field never
    /// resamples itself: a shifted read lands exactly on stored texels.</summary>
    public double CentreEast { get; private set; }
    public double CentreNorth { get; private set; }

    /// <summary>Where the previous frame's field is centred; the update pass needs both.</summary>
    public double PrevCentreEast { get; private set; }
    public double PrevCentreNorth { get; private set; }

    public bool Primed { get; private set; }

    /// <summary>Half-extent in radians of tangential offset.</summary>
    public static double ExtentRadians => ExtentMetres / PlanetRadiusMetres;

    /// <summary>Metres per texel.</summary>
    public static double TexelMetres => 2.0 * ExtentMetres / Res;

    public uint ReadTexture => _tex[_read];
    private uint WriteFbo => _fbo[1 - _read];

    public OceanFoamField(GL gl)
    {
        _gl = gl;
        for (int i = 0; i < 2; i++)
        {
            _tex[i] = Allocate();
            _fbo[i] = gl.GenFramebuffer();
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo[i]);
            gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                                    TextureTarget.Texture2D, _tex[i], 0);
            if (gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
                throw new InvalidOperationException("ocean foam framebuffer incomplete");
            gl.ClearColor(0, 0, 0, 0);
            gl.Clear((uint)ClearBufferMask.ColorBufferBit);
        }
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private unsafe uint Allocate()
    {
        uint tex = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, tex);
        // 16-bit float: foam is a smooth accumulation and 8 bits banded visibly as it decayed.
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.R16f,
                       Res, Res, 0, PixelFormat.Red, PixelType.Float, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return tex;
    }

    /// <summary>
    /// Re-centres on the camera, snapped to the texel grid, and binds the write target. The caller
    /// draws a fullscreen triangle with the update program and then calls <see cref="Swap"/>.
    /// Returns false if the field had to be reset (the pyramid re-anchored under it), in which case
    /// this frame starts from empty rather than from someone else's coordinates.
    /// </summary>
    public bool BeginUpdate(Vec3 camera, Vec3 anchor, Vec3 east, Vec3 north, bool anchorChanged)
    {
        Vec3 delta = camera - anchor;
        double snap = TexelMetres / PlanetRadiusMetres;
        double wantE = Math.Round(delta.Dot(east) / snap) * snap;
        double wantN = Math.Round(delta.Dot(north) / snap) * snap;

        bool reset = anchorChanged || !Primed;
        if (reset)
        {
            // The anchor is the frame every stored coordinate is expressed in, so when it moves the
            // stored field means nothing. It only moves after ~64 km of travel, by which point
            // there is no foam worth carrying.
            foreach (uint fbo in _fbo)
            {
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
                _gl.ClearColor(0, 0, 0, 0);
                _gl.Clear((uint)ClearBufferMask.ColorBufferBit);
            }
            PrevCentreEast = wantE;
            PrevCentreNorth = wantN;
        }
        else
        {
            PrevCentreEast = CentreEast;
            PrevCentreNorth = CentreNorth;
        }

        CentreEast = wantE;
        CentreNorth = wantN;
        Primed = true;

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, WriteFbo);
        _gl.Viewport(0, 0, Res, Res);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        return !reset;
    }

    /// <summary>Makes the freshly written field the one everything reads.</summary>
    public void Swap() => _read = 1 - _read;

    public void Dispose()
    {
        foreach (uint t in _tex) if (t != 0) _gl.DeleteTexture(t);
        foreach (uint f in _fbo) if (f != 0) _gl.DeleteFramebuffer(f);
    }
}
