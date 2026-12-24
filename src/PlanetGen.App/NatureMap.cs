using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Nature;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Where the woods and the swamps are, one map to every level of the height pyramid.
///
/// The trees are planted on the processor by <see cref="Woodland"/>. This is the same function on the
/// graphics card, for the ground beneath them and for the woods too far off to have trees, and it is
/// worked out when a level of the pyramid is, so that a frame only has to look it up.
/// </summary>
internal sealed class NatureMap : IDisposable
{
    private const int MostSwamps = 64;
    private readonly GL _gl;
    private readonly uint _fbo, _vao, _program;
    private readonly Dictionary<string, int> _locations = new();

    /// <summary>Wooded; what kind of trees; wet; how old.</summary>
    public uint Texture { get; }

    public string? Error { get; }

    /// <param name="common">The renderer's frame and noise.</param>
    public unsafe NatureMap(GL gl, string common)
    {
        _gl = gl;
        _fbo = gl.GenFramebuffer();
        _vao = gl.GenVertexArray();
        Texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2DArray, Texture);
        gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.Rgba8, HeightPyramid.Res, HeightPyramid.Res, HeightPyramid.Levels, 0,
                      PixelFormat.Rgba, PixelType.UnsignedByte, (void*)null);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        const string vertex = """
            #version 330 core
            void main() {
                vec2 c[3] = vec2[3](vec2(-1.0, -1.0), vec2(3.0, -1.0), vec2(-1.0, 3.0));
                gl_Position = vec4(c[gl_VertexID], 0.0, 1.0);
            }
            """;
        uint p = gl.CreateProgram();
        foreach (var (type, source) in new[] { (ShaderType.VertexShader, vertex), (ShaderType.FragmentShader, common + Woodland.Glsl + NatureGlsl.MapMain) })
        {
            uint s = gl.CreateShader(type);
            gl.ShaderSource(s, source);
            gl.CompileShader(s);
            gl.GetShader(s, ShaderParameterName.CompileStatus, out int ok);
            if (ok == 0) Error = $"nature map {type}: {gl.GetShaderInfoLog(s)}";
            gl.AttachShader(p, s);
            gl.DeleteShader(s);
        }
        gl.LinkProgram(p);
        gl.GetProgram(p, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0) Error ??= $"nature map: {gl.GetProgramInfoLog(p)}";
        _program = p;
    }

    private int L(string name) => _locations.TryGetValue(name, out int at) ? at : _locations[name] = _gl.GetUniformLocation(_program, name);

    /// <summary>
    /// Makes one level, once its heights are final. Leaves its own program and framebuffer bound, as
    /// <see cref="GroundLayer.Stamp"/> does.
    /// </summary>
    /// <param name="shared">Sets the uniforms of the pyramid's generator on a program.</param>
    /// <param name="ground">The maps of fields, roads and water, or null where nobody has worked the land.</param>
    public void Stamp(int level, HeightPyramid pyramid, GroundLayer? ground, Vec3 camera, double lapse, double detailFrequency,
                      double centreE, double centreN, double offE, double offN, Action<uint> shared)
    {
        if (Error != null) return;
        _gl.UseProgram(_program);
        shared(_program);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, Texture, 0, level);
        _gl.DrawBuffer(DrawBufferMode.ColorAttachment0);
        _gl.Viewport(0, 0, HeightPyramid.Res, HeightPyramid.Res);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        void Map(int unit, uint texture, string name)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(TextureTarget.Texture2DArray, texture);
            _gl.Uniform1(L(name), unit);
        }
        Map(4, pyramid.Texture, "heights");
        Map(8, pyramid.CoastTexture, "coasts");
        Map(19, ground?.CoverTexture ?? 0, "coverMap");
        Map(20, ground?.WayTexture ?? 0, "wayMap");
        Map(21, ground?.InlandTexture ?? 0, "inlandMap");
        _gl.Uniform1(L("uWorkedLevels"), ground is { Ready: true } ? GroundLayer.Levels : 0);
        _gl.Uniform1(L("lapse"), (float)lapse);
        _gl.Uniform1(L("uWoodOct"), WoodNoise.FirstOctave(detailFrequency));
        _gl.Uniform2(L("genCentre"), (float)centreE, (float)centreN);
        _gl.Uniform2(L("genAnchorOff"), (float)offE, (float)offN);
        _gl.Uniform1(L("genExtent"), (float)HeightPyramid.ExtentOf(level));
        _gl.Uniform1(L("genLevel"), level);
        _gl.Uniform1(L("genRes"), HeightPyramid.Res);

        var frame = new LocalFrame(camera);
        double half = HeightPyramid.ExtentOf(level) * Geo.Radius, midX = (centreE - offE) * Geo.Radius, midY = (centreN - offN) * Geo.Radius;
        var here = (ground?.Worked?.Swamps ?? Array.Empty<Swamp>()).Select(s => (At: frame.ToLocal(s.Center), s.Radius))
                         .Where(s => Math.Abs(s.At.X - midX) < half + s.Radius * 1.6 && Math.Abs(s.At.Y - midY) < half + s.Radius * 1.6)
                         .OrderBy(s => s.At.X * s.At.X + s.At.Y * s.At.Y).Take(MostSwamps).ToArray();
        _gl.Uniform1(L("uSwampCount"), here.Length);
        if (here.Length > 0)
            _gl.Uniform4(L("uSwamps"), (uint)here.Length, here.SelectMany(s => new[] { (float)s.At.X, (float)s.At.Y, (float)s.Radius, 0f }).ToArray().AsSpan());

        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);
    }

    public void Bind(Func<string, int> location, int unit, bool on)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, Texture);
        _gl.Uniform1(location("natureMap"), unit);
        _gl.Uniform1(location("uNatureOn"), on && Error == null ? 1f : 0f);
    }

    public void Dispose()
    {
        _gl.DeleteTexture(Texture);
        _gl.DeleteFramebuffer(_fbo);
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteProgram(_program);
    }
}
