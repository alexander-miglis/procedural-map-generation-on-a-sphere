using Silk.NET.OpenGL;

namespace PlanetGen.App;

public sealed partial class GlSurfaceRenderer
{
    private GlProgram? _stretch;

    private void MakeStretch() => _stretch ??= new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, StretchSource));

    /// <summary>
    /// Puts a picture up at the size of the window, which it may have been drawn smaller than. Between the pixels it follows a curve
    /// rather than a straight line, and then brings back some of the contrast that is lost on the way.
    /// </summary>
    private void Stretch(uint picture, int fromWidth, int fromHeight, int width, int height)
    {
        MakeStretch();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.Disable(EnableCap.DepthTest);
        _stretch!.Use();
        _gl.ActiveTexture(TextureUnit.Texture5);
        _gl.BindTexture(TextureTarget.Texture2D, picture);
        _stretch.SetInt("small", 5);
        _stretch.SetVec2("size", fromWidth, fromHeight);
        _stretch.SetVec2("full", width, height);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    private const string StretchSource = """
        #version 330 core
        uniform sampler2D small;
        uniform vec2 size, full;
        out vec4 fragColor;

        // Catmull-Rom, with the sixteen texels fetched in nine goes between them.
        vec3 curved(vec2 at) {
            vec2 middle = floor(at - 0.5) + 0.5, f = at - middle;
            vec2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (-2.5 + 1.5 * f);
            vec2 w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f), w12 = w1 + w2;
            vec2 a = (middle - 1.0) / size, b = (middle + w2 / w12) / size, c = (middle + 2.0) / size;
            return texture(small, vec2(a.x, a.y)).rgb * w0.x * w0.y + texture(small, vec2(b.x, a.y)).rgb * w12.x * w0.y + texture(small, vec2(c.x, a.y)).rgb * w3.x * w0.y
                 + texture(small, vec2(a.x, b.y)).rgb * w0.x * w12.y + texture(small, b).rgb * w12.x * w12.y + texture(small, vec2(c.x, b.y)).rgb * w3.x * w12.y
                 + texture(small, vec2(a.x, c.y)).rgb * w0.x * w3.y + texture(small, vec2(b.x, c.y)).rgb * w12.x * w3.y + texture(small, vec2(c.x, c.y)).rgb * w3.x * w3.y;
        }

        void main() {
            vec2 at = gl_FragCoord.xy / full * size;
            vec3 color = curved(at);
            vec3 n = texture(small, (at + vec2(0.0, 1.0)) / size).rgb, s = texture(small, (at - vec2(0.0, 1.0)) / size).rgb;
            vec3 e = texture(small, (at + vec2(1.0, 0.0)) / size).rgb, w = texture(small, (at - vec2(1.0, 0.0)) / size).rgb;
            // Never past what is around, or every edge would get a rim.
            vec3 least = min(color, min(min(n, s), min(e, w))), most = max(color, max(max(n, s), max(e, w)));
            fragColor = vec4(clamp(color + (color - 0.25 * (n + s + e + w)) * 0.35, least, most), 1.0);
        }
        """;
}
