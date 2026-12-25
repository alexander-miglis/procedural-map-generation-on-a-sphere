using PlanetGen.Rendering.Nature;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Pictures of every plant and stone from all round and from above, for drawing the ones farther off.
///
/// They are taken once, one model a frame while the country is still being made, of the same models that are drawn close by, so the two cannot
/// look different. Each model gets a sheet of <see cref="NatureGlsl.Turns"/> by
/// <see cref="NatureGlsl.Rises"/> views: its colours, and which way each spot faces, so that the light
/// on a distant wood is worked out when it is drawn and follows the sun.
///
/// A picture is taken sixteen times larger than it is kept, and the smaller copies are averaged from
/// that with gaps left out of the count. Averaging leaves with the nothing between them is what makes
/// distant trees go dark and thin.
/// </summary>
internal sealed class NatureImpostors : IDisposable
{
    /// <summary>Side of one view, texels.</summary>
    public const int Frame = 128;

    /// <summary>Texels left empty along each side of a view, so that no view leaks into its neighbour.</summary>
    public const int Pad = 2;

    private const int Times = 4, Levels = 6;
    private const int Wide = Frame * NatureGlsl.Turns, High = Frame * NatureGlsl.Rises;

    private readonly GL _gl;

    /// <summary>Colour and coverage.</summary>
    public uint Views { get; }

    /// <summary>Which way it faces, in the model's own frame, and how open to the sky it is.</summary>
    public uint Faces { get; }

    private readonly IReadOnlyList<NatureModel> _models;
    private readonly uint _skins, _colour, _face, _depth, _big, _small, _nothing, _bake, _shrink;
    private readonly Action<int> _draw;
    private int _taken;

    /// <summary>Whether there is a picture of everything.</summary>
    public bool Done => _taken == _models.Count;

    /// <param name="draw">Draws the fine mesh of a model, its attributes where <see cref="NatureGlsl.BakeVertex"/> wants them.</param>
    public NatureImpostors(GL gl, IReadOnlyList<NatureModel> models, uint skins, Action<int> draw)
    {
        (_gl, _models, _skins, _draw) = (gl, models, skins, draw);
        Views = Array(models.Count, Wide, High);
        Faces = Array(models.Count, Wide / 2, High / 2);

        (_colour, _face, _depth) = (Flat(InternalFormat.Rgba8), Flat(InternalFormat.Rgba8), Flat(InternalFormat.DepthComponent32f));
        (_big, _small, _nothing) = (gl.GenFramebuffer(), gl.GenFramebuffer(), gl.GenVertexArray());
        (_bake, _shrink) = (Link(NatureGlsl.BakeVertex, NatureGlsl.BakeFragment), Link(Fullscreen, NatureGlsl.ShrinkFragment));
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _big);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _colour, 0);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, TextureTarget.Texture2D, _face, 0);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, _depth, 0);
        gl.DrawBuffers(2, new[] { GLEnum.ColorAttachment0, GLEnum.ColorAttachment1 }.AsSpan());
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Takes the pictures of so many more models. All of them at once hold the card up for seconds. Changes the
    /// bound framebuffer, program, vertex array and viewport.
    /// </summary>
    public void Take(int count)
    {
        if (Done) return;
        GL gl = _gl;
        (uint colour, uint face, uint big, uint small, uint nothing, uint bake, uint shrink) = (_colour, _face, _big, _small, _nothing, _bake, _shrink);
        gl.Disable(EnableCap.Blend);
        gl.Disable(EnableCap.CullFace);
        for (int to = Math.Min(_models.Count, _taken + count); _taken < to; _taken++)
        {
            int m = _taken;
            NatureModel model = _models[m];
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, big);
            gl.UseProgram(bake);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.Texture2DArray, _skins);
            gl.Uniform1(gl.GetUniformLocation(bake, "plantSkins"), 0);
            gl.Uniform2(gl.GetUniformLocation(bake, "uBox"), model.Radius, model.Height);
            gl.Uniform1(gl.GetUniformLocation(bake, "uInset"), 1 - 2f * Pad / Frame);
            gl.Enable(EnableCap.DepthTest);
            gl.DepthMask(true);
            gl.DepthFunc(DepthFunction.Less);
            gl.ColorMask(true, true, true, true);
            gl.Viewport(0, 0, Wide * Times, High * Times);
            gl.ClearColor(0.24f, 0.27f, 0.14f, 0);
            gl.ClearDepth(1);
            gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));
            // Twice: first the cards whole, for a colour to stand in the gaps, then as they are.
            for (int pass = 0; pass < 2; pass++)
            {
                gl.Uniform1(gl.GetUniformLocation(bake, "uWhole"), pass == 0 ? 1f : 0f);
                gl.ColorMask(0, true, true, true, pass == 1);
                gl.Clear((uint)ClearBufferMask.DepthBufferBit);
                for (int r = 0; r < NatureGlsl.Rises; r++)
                for (int t = 0; t < NatureGlsl.Turns; t++)
                {
                    gl.Viewport(t * Frame * Times, r * Frame * Times, Frame * Times, Frame * Times);
                    gl.Uniform2(gl.GetUniformLocation(bake, "uView"), t * 2 * MathF.PI / NatureGlsl.Turns, r * NatureGlsl.RiseStep);
                    _draw(m);
                }
            }
            gl.ColorMask(true, true, true, true);

            gl.Disable(EnableCap.DepthTest);
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, small);
            gl.UseProgram(shrink);
            gl.BindVertexArray(nothing);
            gl.ActiveTexture(TextureUnit.Texture1);
            gl.BindTexture(TextureTarget.Texture2D, colour);
            gl.Uniform1(gl.GetUniformLocation(shrink, "bigCover"), 1);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.Uniform1(gl.GetUniformLocation(shrink, "big"), 0);
            for (int kind = 0; kind < 2; kind++)
            {
                gl.BindTexture(TextureTarget.Texture2D, kind == 0 ? colour : face);
                gl.Uniform1(gl.GetUniformLocation(shrink, "uPlain"), (float)kind);
                for (int level = 0; level < Levels - kind; level++)
                {
                    int by = Times << (kind + level);
                    gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, kind == 0 ? Views : Faces, level, m);
                    gl.Viewport(0, 0, (uint)(Wide * Times / by), (uint)(High * Times / by));
                    gl.Uniform1(gl.GetUniformLocation(shrink, "uTimes"), by);
                    gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
                }
            }
        }
        gl.BindVertexArray(0);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        gl.ClearColor(0, 0, 0, 0);
        if (Done) PutAway();
    }

    /// <summary>What only the taking needs. Deleting twice does no harm.</summary>
    private void PutAway()
    {
        foreach (uint f in new[] { _big, _small }) _gl.DeleteFramebuffer(f);
        foreach (uint t in new[] { _colour, _face, _depth }) _gl.DeleteTexture(t);
        _gl.DeleteVertexArray(_nothing);
        _gl.DeleteProgram(_bake);
        _gl.DeleteProgram(_shrink);
    }

    private const string Fullscreen = """
        #version 330 core
        void main() {
            vec2 c[3] = vec2[3](vec2(-1.0, -1.0), vec2(3.0, -1.0), vec2(-1.0, 3.0));
            gl_Position = vec4(c[gl_VertexID], 0.0, 1.0);
        }
        """;

    private unsafe uint Array(int layers, int width, int height)
    {
        uint t = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2DArray, t);
        int levels = width == Wide ? Levels : Levels - 1;
        for (int i = 0; i < levels; i++)
            _gl.TexImage3D(TextureTarget.Texture2DArray, i, (int)InternalFormat.Rgba8, (uint)(width >> i), (uint)(height >> i), (uint)layers, 0,
                           PixelFormat.Rgba, PixelType.UnsignedByte, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMaxLevel, levels - 1);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapNearest);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return t;
    }

    private unsafe uint Flat(InternalFormat format)
    {
        bool depth = format == InternalFormat.DepthComponent32f;
        uint t = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, t);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)format, Wide * Times, High * Times, 0, depth ? PixelFormat.DepthComponent : PixelFormat.Rgba,
                       depth ? PixelType.Float : PixelType.UnsignedByte, (void*)null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        return t;
    }

    private uint Link(string vertex, string fragment)
    {
        uint p = _gl.CreateProgram();
        foreach (var (type, source) in new[] { (ShaderType.VertexShader, vertex), (ShaderType.FragmentShader, fragment) })
        {
            uint s = _gl.CreateShader(type);
            _gl.ShaderSource(s, source);
            _gl.CompileShader(s);
            _gl.GetShader(s, ShaderParameterName.CompileStatus, out int ok);
            if (ok == 0) throw new InvalidOperationException($"plant pictures {type}: {_gl.GetShaderInfoLog(s)}");
            _gl.AttachShader(p, s);
            _gl.DeleteShader(s);
        }
        _gl.LinkProgram(p);
        _gl.GetProgram(p, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0) throw new InvalidOperationException($"plant pictures: {_gl.GetProgramInfoLog(p)}");
        return p;
    }

    public void Dispose()
    {
        if (!Done) PutAway();
        _gl.DeleteTexture(Views);
        _gl.DeleteTexture(Faces);
    }
}
