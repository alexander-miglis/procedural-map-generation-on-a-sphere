using PlanetGen.Core.Maths;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// Smooth edges, over time. Every picture is taken a fraction of a pixel off the one before, and laid over what the
/// earlier ones showed of the same place, wherever that has gone on the screen since. Edges come out smooth, leaves and
/// roof ridges far off stop glittering, and what fades in grain by grain fades in evenly.
/// </summary>
public sealed partial class GlSurfaceRenderer
{
    /// <summary>How many places within a pixel the pictures take turns at.</summary>
    private const int Places = 8;

    private GlProgram? _steady;
    private readonly uint[] _past = new uint[2], _pastFbo = new uint[2];
    private readonly (int Width, int Height)[] _pastSize = new (int, int)[2];
    private int _pastNow, _place;
    private bool _pastKnown;
    private Vec3 _wasForward, _wasRight, _wasUp, _wasAt;
    private double _wasTan;

    /// <summary>Whether pictures are smoothed with the ones before. A picture that has to be the same every time cannot be.</summary>
    private bool Steadies => !WaitForGround;

    private void MakeSteady() => _steady ??= new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, Version + SteadySource));

    /// <summary>Where within its pixels this picture is taken, in pixels off their middles.</summary>
    private (double X, double Y) NextPlace()
    {
        _place = (_place + 1) % Places;
        static double Halton(int i, int b) { double f = 1, r = 0; for (; i > 0; i /= b) r += (f /= b) * (i % b); return r; }
        return (Halton(_place + 1, 2) - 0.5, Halton(_place + 1, 3) - 0.5);
    }

    /// <summary>
    /// Lays the picture that has just been drawn over the earlier ones and gives the texture they are in.
    /// The view is the one the picture would have had without the shift within its pixels.
    /// </summary>
    private uint Steady(int width, int height, Vec3 position, double eyeLevel, Vec3 forward, Vec3 right, Vec3 up, double tanHalf)
    {
        MakeSteady();
        int then = _pastNow, now = 1 - then;
        if (_past[now] == 0 || _pastSize[now] != (width, height))
        {
            if (_past[now] != 0) { _gl.DeleteTexture(_past[now]); _gl.DeleteFramebuffer(_pastFbo[now]); }
            (_past[now], _pastFbo[now]) = Target(width, height, InternalFormat.Rgba16f);
            _pastSize[now] = (width, height);
        }
        Vec3 at = position * (1 + eyeLevel / PlanetRadiusMeters), moved = at - _wasAt;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _pastFbo[now]);
        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        GlProgram p = _steady!;
        p.Use();
        void Bind(TextureUnit unit, int number, uint texture, string name)
        {
            _gl.ActiveTexture(unit);
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            p.SetInt(name, number);
        }
        Bind(TextureUnit.Texture5, 5, _fboDepth, "depths");
        Bind(TextureUnit.Texture6, 6, _pastKnown ? _past[then] : _fboColor, "then");
        Bind(TextureUnit.Texture7, 7, _fboColor, "now");
        p.SetVec2("size", width, height);
        p.SetVec3("fwd", forward);
        p.SetVec3("rgt", right);
        p.SetVec3("upw", up);
        p.SetVec3("wasFwd", _wasForward);
        p.SetVec3("wasRgt", _wasRight);
        p.SetVec3("wasUpw", _wasUp);
        p.SetVec3("moved", moved);
        p.SetVec3("zenith", position);
        _gl.Uniform4(p.L("lens"), (float)tanHalf, (float)_wasTan, (float)(eyeLevel / PlanetRadiusMeters), _pastKnown ? 1f : 0f);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        (_wasForward, _wasRight, _wasUp, _wasAt, _wasTan, _pastKnown, _pastNow) = (forward, right, up, at, tanHalf, true, now);
        return _past[now];
    }

    private void DropSteady()
    {
        _steady?.Dispose();
        foreach (uint t in _past) if (t != 0) _gl.DeleteTexture(t);
        foreach (uint f in _pastFbo) if (f != 0) _gl.DeleteFramebuffer(f);
    }

    private const string SteadySource = """

        uniform sampler2D now, then, depths;
        uniform vec2 size;
        uniform vec3 fwd, rgt, upw, wasFwd, wasRgt, wasUpw;
        uniform vec3 moved;          // how far the eye has come since, radii
        uniform vec3 zenith;
        uniform vec4 lens;           // tangent of half the angle of view now and then, the eye's height over the sea, and 1 if there is a then
        out vec4 fragColor;
        const float DEPTH_FAR = 8.0;

        float distOf(float depth) {
            float y = depth * log2(1.0 + DEPTH_FAR) * 0.69314718;
            return y < 0.01 ? y * (1.0 + y * (0.5 + y * (1.0 / 6.0 + y / 24.0))) : exp(y) - 1.0;
        }
        // Brightness and two colours: an old colour that is out of place shows most in the first.
        vec3 apart(vec3 c) { return vec3(dot(c, vec3(0.25, 0.5, 0.25)), 0.5 * (c.r - c.b), dot(c, vec3(-0.25, 0.5, -0.25))); }
        vec3 together(vec3 c) { float t = c.x - c.z; return vec3(t + c.y, c.x + c.z, t - c.y); }

        // Catmull-Rom without its corners. A plain look-up would blur a little more with every picture.
        vec3 past(vec2 uv) {
            vec2 full = vec2(textureSize(then, 0)), at = uv * full, middle = floor(at - 0.5) + 0.5, f = at - middle;
            vec2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (-2.5 + 1.5 * f);
            vec2 w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f), w12 = w1 + w2;
            vec2 a = (middle - 1.0) / full, b = (middle + w2 / w12) / full, c = (middle + 2.0) / full;
            vec4 sum = vec4(textureLod(then, vec2(b.x, a.y), 0.0).rgb, 1.0) * (w12.x * w0.y) + vec4(textureLod(then, vec2(a.x, b.y), 0.0).rgb, 1.0) * (w0.x * w12.y)
                     + vec4(textureLod(then, b, 0.0).rgb, 1.0) * (w12.x * w12.y)
                     + vec4(textureLod(then, vec2(c.x, b.y), 0.0).rgb, 1.0) * (w3.x * w12.y) + vec4(textureLod(then, vec2(b.x, c.y), 0.0).rgb, 1.0) * (w12.x * w3.y);
            return max(sum.rgb / sum.a, 0.0);
        }

        void main() {
            ivec2 p = ivec2(gl_FragCoord.xy), top = ivec2(size) - 1;
            vec3 fresh = texelFetch(now, p, 0).rgb;
            fragColor = vec4(fresh, 1.0);
            if (lens.w < 0.5) return;

            // What is around, and how far off the nearest of it: at the edge of a roof it is the roof that counts.
            float near = 1.0;
            vec3 sum = vec3(0.0), squares = vec3(0.0), low = vec3(9.0), high = vec3(-9.0);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                ivec2 q = clamp(p + ivec2(x, y), ivec2(0), top);
                near = min(near, texelFetch(depths, q, 0).r);
                vec3 c = apart(texelFetch(now, q, 0).rgb);
                sum += c; squares += c * c; low = min(low, c); high = max(high, c);
            }

            vec2 half_ = 0.5 * size, ndc = (gl_FragCoord.xy - half_) / half_.y;
            vec3 dir = normalize(fwd + (rgt * ndc.x + upw * ndc.y) * lens.x);
            float dist = near >= 0.99999 ? 1e5 : distOf(near);
            // The sea is not in the depths.
            float b = (1.0 + lens.z) * dot(dir, zenith), c0 = lens.z * (2.0 + lens.z), disc = b * b - c0;
            if (lens.z > 0.0 && b < 0.0 && disc > 0.0) dist = min(dist, c0 / (-b + sqrt(disc)));
            vec3 from = dir * dist + moved;
            float ahead = dot(from, wasFwd);
            if (ahead <= 0.0) return;
            vec2 was = (vec2(dot(from, wasRgt), dot(from, wasUpw)) / (ahead * lens.y) * half_.y + half_) / size;
            if (any(lessThan(was, vec2(0.0))) || any(greaterThan(was, vec2(1.0)))) return;

            // An old colour that none of the new ones come near belongs to something that has gone.
            vec3 old = apart(past(was)), mean = sum / 9.0, spread = sqrt(max(squares / 9.0 - mean * mean, 0.0));
            float pace = length(was * size - gl_FragCoord.xy);
            vec3 room = spread * mix(2.0, 1.1, smoothstep(0.1, 12.0, pace)) + 0.002;
            vec3 least = max(mean - room, low), most = min(mean + room, high), away = old - mean;
            vec3 over = abs(away) / max(max(most - mean, mean - least), 1e-4);
            float far = max(over.x, max(over.y, over.z));
            if (far > 1.0) old = mean + away / far;

            float share = mix(mix(0.05, 0.09, smoothstep(0.0, 0.5, pace)), 0.16, smoothstep(1.0, 24.0, pace));
            // Bright specks count for less, or each would flash as it comes by.
            vec3 mine = apart(fresh);
            float w1 = share / (1.0 + mine.x), w0 = (1.0 - share) / (1.0 + old.x);
            fragColor = vec4(max(together((mine * w1 + old * w0) / (w1 + w0)), 0.0), 1.0);
        }
        """;
}
