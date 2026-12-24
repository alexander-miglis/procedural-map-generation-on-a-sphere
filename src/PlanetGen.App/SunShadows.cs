using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Shadows of buildings and trees: the scene seen from the sun, three times over at three scales.
///
/// The terrain shades itself from its height field and is not drawn here. The maps are moved in whole
/// texels as the camera moves, so the edge of a shadow does not crawl.
/// </summary>
public sealed class SunShadows : IDisposable
{
    public const int Cascades = 3;
    private const int Size = 2048;
    internal static readonly double[] Half = { 38, 170, 850 };
    private readonly double[] _half;
    private readonly int _size;

    private readonly GL _gl;
    private readonly uint _fbo, _map;
    private double _deep;
    private readonly float[] _boxes = new float[Cascades * 4];
    private Vec3 _x, _y, _z;
    private bool _on;

    public SunShadows(GL gl) : this(gl, Size, Half) { }

    /// <summary>With maps of its own: how many texels wide, and how many metres each reaches.</summary>
    public SunShadows(GL gl, int size, double[] half)
    {
        (_size, _half) = (size, half);
        _gl = gl;
        _map = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2DArray, _map);
        unsafe
        {
            gl.TexImage3D(TextureTarget.Texture2DArray, 0, (int)InternalFormat.DepthComponent32f, (uint)size, (uint)size, (uint)half.Length, 0,
                          PixelFormat.DepthComponent, PixelType.Float, null);
        }
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureCompareFunc, (int)DepthFunction.Lequal);
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.DrawBuffer(DrawBufferMode.None);
        gl.ReadBuffer(ReadBufferMode.None);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Renders the maps. <paramref name="draw"/> gets the cascade and its matrix, which takes metres
    /// divided by the planet's radius, measured from the eye, as every other pass does.
    /// </summary>
    /// <param name="above">Metres of the eye above the ground. The maps are laid about the ground, not the eye.</param>
    public void Render(Vec3 sun, Vec3 camera, double eyeLevel, double above, Vec3 forwardFlat, bool wanted, Action<int, float[]> draw)
    {
        _deep = -above * sun.Dot(camera);
        _on = wanted && sun.Dot(camera) > 0.02;
        if (!_on) return;
        _z = sun;
        _x = Math.Abs(sun.Z) < 0.95 ? new Vec3(-sun.Y, sun.X, 0).Normalized() : new Vec3(0, -sun.Z, sun.Y).Normalized();
        _y = _z.Cross(_x);
        Vec3 eye = camera * (Geo.Radius + eyeLevel);
        double eyeX = eye.Dot(_x), eyeY = eye.Dot(_y);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)_size, (uint)_size);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Less);
        _gl.DepthMask(true);
        _gl.Enable(EnableCap.PolygonOffsetFill);
        _gl.PolygonOffset(1.6f, 3f);
        // A tower that stands out of the map's near side still throws its shadow into it.
        _gl.Enable(EnableCap.DepthClamp);
        for (int c = 0; c < _half.Length; c++)
        {
            double half = _half[c], texel = 2 * half / _size, deep = half + 500;
            Vec3 ahead = forwardFlat * (half * 0.72);
            double x = Math.Round((eyeX + ahead.Dot(_x)) / texel) * texel - eyeX;
            double y = Math.Round((eyeY + ahead.Dot(_y)) / texel) * texel - eyeY;
            _boxes[c * 4] = (float)x;
            _boxes[c * 4 + 1] = (float)y;
            _boxes[c * 4 + 2] = (float)(1 / half);
            _boxes[c * 4 + 3] = (float)(1 / deep);

            _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, _map, 0, c);
            _gl.ClearDepth(1.0);
            _gl.Clear((uint)ClearBufferMask.DepthBufferBit);
            double sx = Geo.Radius / half, sz = -Geo.Radius / deep;
            draw(c, new[]
            {
                (float)(_x.X * sx), (float)(_y.X * sx), (float)(_z.X * sz), 0f,
                (float)(_x.Y * sx), (float)(_y.Y * sx), (float)(_z.Y * sz), 0f,
                (float)(_x.Z * sx), (float)(_y.Z * sx), (float)(_z.Z * sz), 0f,
                (float)(-x / half), (float)(-y / half), (float)(_deep / deep), 1f
            });
        }
        _gl.Disable(EnableCap.PolygonOffsetFill);
        _gl.Disable(EnableCap.DepthClamp);
    }

    public void Bind(Func<string, int> location, int unit)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, _map);
        _gl.Uniform1(location("sunMap"), unit);
        _gl.Uniform1(location("uSunMapOn"), _on ? 1f : 0f);
        _gl.Uniform3(location("sunAcross"), (float)_x.X, (float)_x.Y, (float)_x.Z);
        _gl.Uniform3(location("sunAlong"), (float)_y.X, (float)_y.Y, (float)_y.Z);
        _gl.Uniform4(location("sunBox"), Cascades, _boxes.AsSpan());
        _gl.Uniform1(location("sunDeep"), (float)_deep);
    }

    /// <summary>For the drops, which ask a map that looks straight down whether anything is over them.</summary>
    public void BindShelter(Func<string, int> location, int unit)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, _map);
        _gl.Uniform1(location("shelterMap"), unit);
        _gl.Uniform3(location("shelterAcross"), (float)_x.X, (float)_x.Y, (float)_x.Z);
        _gl.Uniform3(location("shelterAlong"), (float)_y.X, (float)_y.Y, (float)_y.Z);
        _gl.Uniform4(location("shelterBox"), _boxes[0], _boxes[1], _boxes[2], _boxes[3]);
        _gl.Uniform1(location("shelterDeep"), (float)_deep);
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        _gl.DeleteTexture(_map);
    }

    /// <summary>Needs sunWorld, which ShadeGlsl declares.</summary>
    public const string Glsl = """

        uniform sampler2DArrayShadow sunMap;
        uniform float uSunMapOn;
        uniform vec3 sunAcross, sunAlong;
        uniform vec4 sunBox[3];
        uniform float sunDeep;      // how far toward the sun the middle of the maps lies from the eye

        /// How much sun gets past buildings and trees to a point, given in metres from the eye.
        float castShadow(vec3 m, vec3 n) {
            if (uSunMapOn < 0.5) return 1.0;
            for (int c = 0; c < 3; c++) {
                float texel = 2.0 / (2048.0 * sunBox[c].z);
                vec3 p = m + n * (texel * 1.8 + 0.01);
                vec2 at = (vec2(dot(p, sunAcross), dot(p, sunAlong)) - sunBox[c].xy) * sunBox[c].z;
                float edge = max(abs(at.x), abs(at.y));
                if (edge > 0.97) continue;
                // Ground below the bottom of the map has nothing between it and what the map holds.
                float z = min(0.5 - 0.5 * (dot(p, sunWorld) - sunDeep) * sunBox[c].w, 0.99999);
                vec2 uv = at * 0.5 + 0.5;
                float lit = 0.0;
                for (int i = 0; i < 9; i++)
                    lit += texture(sunMap, vec4(uv + vec2(float(i % 3) - 1.0, float(i / 3) - 1.0) * (1.25 / 2048.0), float(c), z));
                lit /= 9.0;
                return c == 2 ? mix(lit, 1.0, smoothstep(0.8, 0.97, edge)) : lit;
            }
            return 1.0;
        }

        /// And past the clouds.
        float objectShadow(vec3 m, vec3 n) { return sunLeft(m, castShadow(m, n)); }
        """;
}
