namespace PlanetGen.App;

/// <summary>
/// The sea from the inside.
///
/// What a diver sees is lit three times over: the sun's light goes down through the water and loses its
/// red on the way, what it falls on sends it back, and the water between that and the eye swallows some
/// of it and adds a glow of its own. The first of these is part of the light on everything that is below
/// sea level (<see cref="Light"/>), whoever looks and from wherever. The rest is laid over the finished
/// picture in one pass (<see cref="Main"/>), together with the underside of the waves.
/// </summary>
internal static class DepthsGlsl
{
    /// <summary>For every pass that lights something.</summary>
    public const string Light = """

        uniform vec4 uDiver;     // metres the eye is under water, or 0; how bright its lamp burns; how clear the sea is, 0 a green coast .. 1 the blue ocean
        uniform vec3 uLampDir;

        /// The share of each colour lost in a metre on the way down. Seen from above, the sea floor keeps
        /// the look it has always had; an eye that is down there itself gets used to the dark.
        vec3 seaLoss() {
            return uDiver.x > 0.0 ? mix(vec3(0.052, 0.021, 0.025), vec3(0.042, 0.0120, 0.0085), uDiver.z) : vec3(0.26, 0.045, 0.065);
        }
        /// What is left of daylight so many metres up. Under water they are negative.
        vec3 daylightDown(float zM) { return exp(min(zM, 0.0) * seaLoss()); }

        /// The share of each colour that a metre of water takes out of a line of sight.
        vec3 seaMurk() { return mix(vec3(0.112, 0.064, 0.074), vec3(0.076, 0.030, 0.025), uDiver.z); }

        /// The lamp of a diver, on something `m` metres from the eye.
        vec3 lampLight(vec3 m, vec3 n) {
            if (uDiver.y <= 0.0) return vec3(0.0);
            float r = length(m);
            vec3 to = -m / max(r, 1e-3);
            float cone = 0.10 + 0.90 * smoothstep(0.70, 0.98, dot(-to, uLampDir));
            float faced = 0.18 + 0.82 * max(dot(n, to), 0.0);
            return vec3(1.0, 0.95, 0.84) * exp(-0.6 * r * seaMurk()) * (uDiver.y * cone * faced * 1.5 / (1.0 + 0.022 * r * r));
        }

        /// Ripples are lenses: they draw a net of light on whatever is under them, blurred with depth.
        /// Two copies drifting apart, and only where they agree, so it dances instead of sliding.
        float lightNet(sampler2D pattern, vec2 uv, vec2 gx, vec2 gy, float t) {
            float c1 = textureGrad(pattern, uv + fract(t * vec2(0.031, 0.019)), gx, gy).r;
            float c2 = textureGrad(pattern, uv * 2.0 + fract(t * vec2(-0.043, 0.027)), gx * 2.0, gy * 2.0).r;
            float net = min(c1, c2);
            return net * net * net;
        }
        /// How much of that net is there to be seen so far down.
        float netAt(float zM) { return smoothstep(0.05, 0.6, -zM) * exp(zM / (uDiver.x > 0.0 ? 11.0 : 2.6)); }

        """;

    /// <summary>Needs the frame, the noise, the pyramid, the shading and the ocean before it.</summary>
    public const string Main = """

        out vec4 fragColor;

        uniform vec2  screen;
        uniform vec3  camFwd;
        uniform vec3  camRight;
        uniform vec3  camUp;
        uniform float tanHalfFov;
        uniform sampler2D depthTex;     // the scene's depth
        uniform sampler2D sceneTex;     // and the scene, as if there were no water
        uniform vec3  uDrift;           // metres, wrapped: where the specks in the water have got to
        uniform float uSeaCold;         // 1 where the sea is freezing over

        const float NET_TILE = 22.0;

        float seaHash(vec3 p) {
            uvec3 q = uvec3(ivec3(p)) * uvec3(1597334673u, 3812015801u, 2798796415u);
            uint h = (q.x ^ q.y ^ q.z) * 1597334673u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return float(h & 0xFFFFFFu) / 16777216.0;
        }

        /// What an endless stretch of this water looks like in full daylight.
        vec3 seaHue() { return mix(vec3(0.10, 0.46, 0.42), vec3(0.030, 0.42, 0.68), uDiver.z); }

        /// The glow of the water along the first `len` metres of a line of sight that starts `depth` down.
        /// Light fades with depth and sight with distance, both exponentially, so the sum has a closed form.
        vec3 waterGlow(vec3 dir, float depth, float len, vec3 day, vec3 sunIn) {
            vec3 murk = seaMurk(), loss = seaLoss();
            vec3 k = murk - loss * dot(dir, camPos);
            k = max(k, 0.004);
            float ahead = max(dot(dir, sunIn), 0.0);
            float phase = 0.86 + 0.62 * ahead * ahead * ahead * ahead * exp(-0.05 * depth);
            return seaHue() * day * phase * murk * exp(-loss * depth) * (1.0 - exp(-k * len)) / k;
        }

        void main() {
            vec2 ndc = (gl_FragCoord.xy - screen * 0.5) / (screen.y * 0.5);
            vec3 dir = normalize(camFwd + camRight * (ndc.x * tanHalfFov) + camUp * (ndc.y * tanHalfFov));
            float depth = uDiver.x, mu = dot(dir, camPos), t = uSeaTime;
            vec2 flat_ = vec2(dot(dir, east), dot(dir, north));
            float raw = texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r;
            float far = raw >= 1.0 ? 1e6 : distOf(raw) * R_METERS;
            vec3 murk = seaMurk();

            float open_ = mix(1.0, 0.45, uAir.x);
            float high = dot(sunWorld, camPos);
            vec3 day = daylit(ambientAt(camPos), max(high, 0.0) * 0.9 * open_) + moonLight(camPos, camPos);
            // The sun's rays stand steeper in the water than in the air.
            vec3 sunIn = normalize((sunWorld - camPos * high) / 1.333 + camPos * sqrt(max(1.0 - (1.0 - high * high) / 1.777, 0.0)));

            vec3 seen = texelFetch(sceneTex, ivec2(gl_FragCoord.xy), 0).rgb;
            float len = min(far, 4000.0);
            if (raw >= 1.0) seen = vec3(0.0);

            // ---- the surface, from below ------------------------------------------------------
            if (mu > 0.002) {
                float up = depth / mu;
                if (up < min(far, 600.0) + 4.0) {
                    // Down the line of sight to where the waves are.
                    vec2 enM = flat_ * up;
                    vec2 enRad = enM / R_METERS + pyrAnchorOff;
                    float foot = up * (2.0 * tanHalfFov / screen.y) / mu;
                    float bottom = waterDepthAt(enRad, max(foot, 1.0) / R_METERS);
                    Shore shore = shoreAt(enRad);
                    Ocean o = oceanAt(enM, bottom, shore, foot);
                    for (int i = 0; i < 3; i++) {
                        up = clamp((depth + o.height) / mu, 0.05, 700.0);
                        enM = flat_ * up;
                        if (i < 2) o = oceanAt(enM, bottom, shore, foot);
                    }
                    if (up < far) {
                        len = up;
                        vec4 r1 = noised(vec3(0.0), nCoord(2, NS_FINE, enM, t * 1.1)), r2 = noised(vec3(0.0), nCoord(1, NS_RIPPLE, enM, t * 0.7));
                        float fine = 1.0 - smoothstep(0.3, 1.6, foot);
                        vec2 tilt = o.slope * 0.8 + (r1.yz * 0.16 + r2.yz * 0.14) * min(uChop * 4.0, 1.0) * fine;
                        vec3 n = normalize(camPos - east * tilt.x - north * tilt.y);
                        float through = 0.0;
                        vec3 above = vec3(0.0);
                        // The smallest ripples cannot be drawn, but they fray the edge of the window to the sky.
                        float turn = 6.2832 * fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))));
                        for (int i = 0; i < 5; i++) {
                            float a = turn + float(i) * 1.2566;
                            vec2 k = tilt + vec2(cos(a), sin(a)) * (0.03 + 0.025 * float(i)) * (0.35 + 0.65 * min(uChop * 4.0, 1.0));
                            vec3 m = normalize(camPos - east * k.x - north * k.y), out_ = refract(dir, -m, 1.333);
                            if (dot(out_, out_) <= 0.0) continue;
                            float c = clamp(dot(out_, m), 0.0, 1.0), open1 = 0.2 * (1.0 - (0.02 + 0.98 * pow(1.0 - c, 5.0)));
                            float s = max(dot(out_, sunWorld), 0.0);
                            above += open1 * (skyColor(out_) * 1.05 + vec3(1.0, 0.96, 0.86) * (pow(s, 90.0) * 0.9 + pow(s, 9.0) * 0.16) * open_ * step(0.0, high));
                            through += open1;
                        }
                        // Past the edge of that window the surface is a mirror, and what it mirrors is the sea.
                        vec3 back = reflect(dir, -n);
                        float low = max(-dot(back, camPos), 0.03);
                        vec3 bed = mix(vec3(0.34, 0.34, 0.30), vec3(0.62, 0.58, 0.48), uDiver.z) * day * daylightDown(-bottom);
                        vec3 mirrored = waterGlow(back, 0.0, bottom / low, day, sunIn) + bed * exp(-murk * bottom / low);
                        seen = mirrored * (1.0 - through) + above;
                        // Under ice what light there is comes through the floes, and more of it between them.
                        float floe = noised(vec3(0.0), nCoord(0, NS_GRAIN, enM * 1.7, 3.0)).x + 0.5 * noised(vec3(0.0), nCoord(1, NS_RIPPLE, enM * 0.5, 9.0)).x;
                        seen = mix(seen, vec3(0.42, 0.66, 0.68) * day * (0.55 + 0.35 * floe), uSeaCold * smoothstep(-0.42, -0.30, floe));
                    }
                }
            }

            vec3 color = seen * exp(-murk * len) + waterGlow(dir, depth, len, day, sunIn);

            // ---- shafts of light ---------------------------------------------------------------
            float shine = smoothstep(0.03, 0.35, high) * open_ * (1.0 - uSeaCold) * exp(-depth / 34.0);
            if (shine > 0.01) {
                float jitter = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))));
                float reach = min(len, 46.0), lit = 0.0, all = 0.0;
                vec2 lean = vec2(dot(sunIn, east), dot(sunIn, north)) / max(dot(sunIn, camPos), 0.2);
                // Each step stands for the stretch around it, so the pattern is blurred to the length of that;
                // sharper than that, the steps show as a hatching.
                float runs = max(length(flat_ - lean * mu), 0.05) * float(textureSize(foamPattern, 0).x) / NET_TILE;
                for (int i = 0; i < 20; i++) {
                    float u = (float(i) + jitter) / 20.0;
                    float s = reach * pow(u, 1.4);
                    float blur = max(3.2, log2(reach * 0.07 * pow(u, 0.4) * runs) - 0.4);
                    float down = depth - mu * s;
                    if (down < 0.0) break;
                    vec2 top = (flat_ * s + lean * down) / NET_TILE + uFoamPatOff;
                    float a = textureLod(foamPattern, top * 1.0 + fract(t * vec2(0.021, 0.013)), blur).r;
                    float b = textureLod(foamPattern, top * 2.0 + fract(t * vec2(-0.033, 0.021)), max(3.2, blur + 1.0)).r;
                    float w = exp(-murk.g * s - down / 15.0) * sqrt(s + 0.4);
                    lit += (min(a, b) - 0.30) * w;
                    all += 1.0;
                }
                float ahead = max(dot(dir, sunIn), 0.0);
                float beams = lit / 20.0 * reach / 16.0 * (0.35 + 1.4 * ahead * ahead);
                color = max(color + mix(vec3(0.30, 0.62, 0.55), vec3(0.34, 0.68, 0.80), uDiver.z) * day * (beams * shine * 0.62), color * 0.72);
            }

            // ---- specks ------------------------------------------------------------------------
            // Everything that drifts in the sea: seen against the light above, caught in the lamp below,
            // and with a light of its own where there is no other.
            float gloom = 1.0 - smoothstep(0.02, 0.16, dot(day, vec3(0.333)) * exp(-seaLoss().b * depth));
            float pixel = 2.0 * tanHalfFov / screen.y;
            vec3 specks = vec3(0.0);
            float cone = 0.10 + 0.90 * smoothstep(0.70, 0.98, dot(dir, uLampDir));
            const float CELL = 0.5;
            for (int i = 0; i < 13; i++) {
                float s = 0.35 + 0.46 * float(i);
                if (s > far) break;
                vec3 p = (vec3(flat_, mu) * s + uDrift) / CELL;
                vec3 cell = floor(p);
                vec3 key = mod(cell, 256.0);
                float h = seaHash(key);
                if (h > 0.46) continue;
                vec3 at = (cell + 0.25 + 0.5 * vec3(seaHash(key + 311.0), seaHash(key + 577.0), seaHash(key + 911.0))) * CELL - uDrift;
                vec3 ray = vec3(flat_, mu);
                float along = dot(at, ray);
                if (along < 0.25 || along > far) continue;
                float off = length(at - ray * along), size = 0.0011 + 0.0021 * fract(h * 91.7), wide = max(size, 0.75 * pixel * along);
                float dot_ = (1.0 - smoothstep(0.5 * wide, 1.5 * wide, off)) * min(size * size / (wide * wide), 1.0) * smoothstep(0.25, 0.7, along) * (1.0 - smoothstep(4.5, 6.2, along));
                vec3 own = vec3(0.62, 0.86, 0.90) * day * exp(-seaLoss() * depth) * 0.42
                         + vec3(1.0, 0.95, 0.86) * (uDiver.y * cone * 0.9 / (1.0 + 0.25 * along * along));
                float twinkle = pow(max(sin(t * (0.5 + 1.3 * fract(h * 53.0)) + h * 400.0), 0.0), 7.0) * step(fract(h * 17.0), 0.30);
                specks += dot_ * (own + vec3(0.10, 0.62, 1.0) * (gloom * twinkle * 1.6));
            }
            color += specks;
            // A lamp lights the water in front of it as well.
            color += seaHue() * vec3(1.6, 1.0, 0.9) * (uDiver.y * cone * 0.055 * (1.0 - exp(-0.25 * min(len, 30.0))));

            // The dark is all gradients, and eight bits show them as steps.
            float grain = fract(52.9829189 * fract(dot(gl_FragCoord.xy + 7.0 * fract(t), vec2(0.06711056, 0.00583715)))) - 0.5;
            // Eyes open wider down here. Bright things keep their colour instead of running out into white.
            float wide = mix(1.15, 1.50, smoothstep(1.0, 9.0, depth));
            color = color * wide / (1.0 + (wide - 1.0) * color);
            fragColor = vec4(color + grain / 200.0, 1.0);
        }
        """;
}
