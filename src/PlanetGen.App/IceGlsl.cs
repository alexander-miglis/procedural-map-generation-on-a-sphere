namespace PlanetGen.App;

/// <summary>
/// The frozen sea: floes that have been broken apart and pushed together again. Where they part there
/// is black water or a skin of new ice, where they meet the edges pile up into ridges, and the wind
/// has laid the snow in drifts. Towards open water the floes thin out until none are left.
/// </summary>
internal static class IceGlsl
{
    /// <summary>
    /// Wants world-fixed metres that wrap at 16,384 (<c>enM + uFixedOff</c>). Every pattern below repeats
    /// in a whole number of its cells over that distance, so the wrap does not show.
    /// </summary>
    public const string Source = """

        float iceHash(vec2 cell, float wrap, uint salt) {
            uvec2 q = uvec2(ivec2(mod(cell, wrap))) * uvec2(1597334673u, 3812015801u);
            uint h = (q.x ^ q.y ^ salt) * 1597334673u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return float(h & 0xFFFFFFu) / 16777216.0;
        }
        /// Smooth noise, 0..1, in cells of `size` metres.
        float iceNoise(vec2 p, vec2 size, uint salt) {
            p /= size;
            vec2 i = floor(p), f = p - i, wrap = 16384.0 / size;
            f = f * f * (3.0 - 2.0 * f);
            float a = iceHash(vec2(i.x, mod(i.y, wrap.y)), wrap.x, salt), b = iceHash(vec2(i.x + 1.0, mod(i.y, wrap.y)), wrap.x, salt);
            float c = iceHash(vec2(i.x, mod(i.y + 1.0, wrap.y)), wrap.x, salt), d = iceHash(vec2(i.x + 1.0, mod(i.y + 1.0, wrap.y)), wrap.x, salt);
            return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
        }
        /// Which floe a point lies on (x, a number of its own), how far its edge is (y, metres), and a
        /// number that belongs to that edge, the same from both sides (z).
        vec3 iceFloe(vec2 p, float size, uint salt) {
            p /= size;
            float wrap = 16384.0 / size;
            vec2 i = floor(p), c1 = vec2(0.0), c2 = vec2(0.0);
            float d1 = 1e9, d2 = 1e9, own = 0.0, next = 0.0;
            for (int k = 0; k < 9; k++) {
                vec2 cell = i + vec2(k % 3 - 1, k / 3 - 1);
                vec2 at = cell + 0.5 + 0.8 * (vec2(iceHash(cell, wrap, salt), iceHash(cell, wrap, salt + 77u)) - 0.5);
                float d = dot(p - at, p - at);
                if (d >= d2) continue;
                float number = iceHash(cell, wrap, salt + 131u);
                if (d < d1) { d2 = d1; c2 = c1; next = own; d1 = d; c1 = at; own = number; }
                else { d2 = d; c2 = at; next = number; }
            }
            return vec3(own, dot(0.5 * (c1 + c2) - p, normalize(c2 - c1)) * size, fract((own + next) * 37.7));
        }

        /// x: height of the ice, metres. y: 0 on ice, 1 where the sea is open. z: how deep the snow lies, 0..1.
        vec3 iceForm(vec2 p, float foot, float cover) {
            // Floes have been knocked about: their sides are neither straight nor smooth.
            vec2 q = p + 26.0 * (vec2(iceNoise(p, vec2(128.0), 1u), iceNoise(p, vec2(128.0), 2u)) - 0.5)
                       + 3.4 * (vec2(iceNoise(p, vec2(16.0), 3u), iceNoise(p, vec2(16.0), 4u)) - 0.5)
                       + (foot < 1.0 ? 0.9 * (vec2(iceNoise(p, vec2(2.0), 5u), iceNoise(p, vec2(2.0), 6u)) - 0.5) : vec2(0.0));
            vec3 great = iceFloe(q, 256.0, 11u), small = iceFloe(q, 32.0, 23u);

            // Belts where the pack has been ground to small floes, and slack water where it has opened.
            float belt = smoothstep(0.50, 0.72, iceNoise(p, vec2(1024.0), 31u));
            float slack = iceNoise(p, vec2(512.0), 37u) + 0.6 * (1.0 - cover);
            // Half the width in metres. Many an old crack has frozen shut, which leaves floes of odd shapes.
            float lead = mix(-2.0, 9.0, smoothstep(0.55, 1.0, slack)) - 3.0 * smoothstep(0.55, 0.75, great.z);
            float open = 1.0 - smoothstep(lead - 0.3 - foot, lead + 0.3 + foot, great.y);
            float crack = mix(-0.5, 1.5, smoothstep(0.35, 1.0, slack)) - 1.8 * smoothstep(0.40, 0.60, small.z);
            open = max(open, belt * (1.0 - smoothstep(crack - 0.15 - foot, crack + 0.15 + foot, small.y)));
            // Near the edge of the pack whole floes are missing.
            float gone = step(cover * 1.25, great.x), alone = step(small.x, cover * 0.7);
            float drifting = 1.0 - smoothstep(-0.15 - foot, 0.15 + foot, small.y - 2.5);
            open = max(open, gone * (1.0 - alone * (1.0 - drifting)));

            float rough = iceNoise(q, vec2(2.0), 41u) * 0.6 + iceNoise(q, vec2(4.0), 43u) * 0.4;
            float pressed = (1.0 - smoothstep(0.40, 0.62, slack)) * smoothstep(0.25, 0.8, iceNoise(p, vec2(256.0), 47u));
            float ridge = pressed * exp(-great.y * great.y / 14.0) * (0.3 + 2.1 * rough)
                        + 0.35 * belt * exp(-small.y * small.y / 1.6) * rough;
            // The wind blows from the west and draws the snow out along itself.
            float drift = 0.55 * iceNoise(p + 5.0 * (iceNoise(p, vec2(32.0), 53u) - 0.5), vec2(32.0, 8.0), 59u)
                        + 0.30 * iceNoise(p, vec2(8.0, 2.0), 61u) + 0.15 * iceNoise(p, vec2(2.0, 0.5), 67u) * (foot < 0.4 ? 1.0 : 0.0);
            float height = 0.35 + 0.42 * drift + ridge;
            return vec3(height * (1.0 - open), open, clamp(drift * 1.35 - 0.12 + 0.25 * great.x, 0.0, 1.0));
        }

        /// Turns the sea to ice where it is cold enough. `n` becomes the lie of the snow. Returns how much
        /// of the pixel is ice.
        float seaIce(vec2 p, float foot, float cover, vec3 up, vec3 e2, vec3 n2, inout vec3 color, inout vec3 n) {
            vec3 at = iceForm(p, foot, cover);
            float step_ = max(foot, 0.12);
            float east_ = iceForm(p + vec2(step_, 0.0), foot, cover).x, north_ = iceForm(p + vec2(0.0, step_), foot, cover).x;
            vec2 slope = (vec2(east_, north_) - at.x) / step_;
            // Beyond a few metres to the pixel the slopes average out, but the ridges still catch the light.
            slope *= 1.0 / (1.0 + foot * 0.6);
            slope /= max(1.0, length(slope) / 0.5);

            float broad = iceNoise(p, vec2(2048.0), 71u);
            // Lit flat on by a low sun, and by all the white around it: brighter than its own colour would be alone.
            vec3 snow = mix(vec3(1.02, 1.09, 1.14), vec3(1.14, 1.18, 1.20), broad);
            vec3 bare = mix(vec3(0.62, 0.82, 0.92), vec3(0.76, 0.93, 1.00), iceNoise(p, vec2(8.0), 73u));
            vec3 ice = mix(bare, snow, smoothstep(0.10, 0.42, at.z));
            // Fresh blocks in a ridge are blue where they have split.
            ice = mix(ice, vec3(0.62, 0.88, 1.02), 0.45 * smoothstep(0.9, 1.9, at.x) * iceNoise(p, vec2(2.0), 79u));
            // Some leads have skinned over, grey and flat.
            float skin = smoothstep(0.46, 0.60, iceNoise(p, vec2(256.0), 83u)) * smoothstep(0.25, 0.8, cover);
            vec3 water = mix(color, vec3(0.40, 0.48, 0.53) * (0.9 + 0.2 * iceNoise(p, vec2(16.0), 89u)), 0.8 * skin);
            color = mix(ice, water, at.y);
            n = normalize(mix(normalize(up - e2 * slope.x - n2 * slope.y), n, at.y));
            return 1.0 - at.y * (1.0 - 0.9 * skin);
        }
        """;
}
