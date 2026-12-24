using System.Globalization;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>
/// The shader's half of <see cref="LandmarkField"/>: volcanoes and islands raised out of the base
/// elevation, before detail, mountains and the coast are laid over it. Keep the two in step.
/// </summary>
internal static class LandmarkGlsl
{
    private static string F(double v) => v.ToString("0.0########", CultureInfo.InvariantCulture);

    public static readonly string Source = $$"""
        uniform isamplerBuffer lmGrid;   // per cell of the cube grid: first entry in lmList, count
        uniform isamplerBuffer lmList;   // landmark numbers
        uniform samplerBuffer  lmData;   // four texels each: center + radius, center's low bits + height,
                                         // kind, at sea, crater, activity; seed, reach
        uniform vec3 camLow;             // what camPos lost when it was rounded to float

        const int   LM_GRID = {{LandmarkField.GridSize}};
        const float LM_UNIT = {{F(LandmarkField.UnitMeters)}};
        const float LM_TAU = 6.283185307;

        struct Raised {
            float base;        // elevation, field units
            float amplitude;   // share of the usual detail, mountains and tablelands that belongs here
            float massif;
            float table;
            float ash;         // 0 ordinary soil .. 1 bare fresh cinder and lava rock
            float heat;        // 0 cold .. 1 lava
            float offshore;    // metres from an island's shore
            float away;        // 0 on its shelf .. 1 past the edge, where that distance is what counts
        };

        int lmCell(vec3 p) {
            vec3 a = abs(p);
            int face; vec2 uv;
            if (a.x >= a.y && a.x >= a.z) { face = p.x > 0.0 ? 0 : 1; uv = p.yz / a.x; }
            else if (a.y >= a.z)          { face = p.y > 0.0 ? 2 : 3; uv = p.xz / a.y; }
            else                          { face = p.z > 0.0 ? 4 : 5; uv = p.xy / a.z; }
            ivec2 c = clamp(ivec2((uv * 0.5 + 0.5) * float(LM_GRID)), ivec2(0), ivec2(LM_GRID - 1));
            return (face * LM_GRID + c.y) * LM_GRID + c.x;
        }

        float lmCone(float s) { float x = max(1.0 - s, 0.0); return 0.28 * x + 0.72 * pow(x, 2.4); }
        float lmDome(float s) { return pow(max(1.0 - s * s, 0.0), 1.5); }
        float lmHeap(float s) { return clamp(1.15 * (1.0 - s), 0.0, 1.0); }

        float lmBays(float angle, float s, float p, float q) {
            return 0.055 * cos(7.0 * angle + p + 2.6 * s) + 0.040 * cos(12.0 * angle - q - 4.1 * s)
                 + 0.028 * cos(19.0 * angle + p - q + 6.3 * s) + 0.017 * cos(31.0 * angle + 2.0 * q - 9.7 * s);
        }

        void lmSurface(inout Raised o, float top, float s, float radius) {
            if (top <= o.base) return;
            o.base = top;
            o.offshore = max(s - 1.0, 0.0) * radius;
            o.away = smoothstep(1.5, 1.65, s);
        }

        void lmShape(inout Raised o, vec4 a, vec4 b, vec4 c, vec4 d, float r, float angle) {
            float radius = a.w, height = b.w, meters = b.w * LM_UNIT, seed = d.x;
            vec4 ph = LM_TAU * fract(seed * vec4(17.13, 31.7, 57.9, 97.3));
            float stray = 0.16 * cos(2.0 * angle + ph.x) + 0.12 * cos(3.0 * angle + ph.y)
                        + 0.08 * cos(4.0 * angle + ph.z) + 0.06 * cos(5.0 * angle + ph.w);

            if (c.x < 0.5) {                                   // island
                float s = r / (radius * (1.0 + stray));
                s = r / (radius * (1.0 + stray + lmBays(angle, s, ph.x, ph.y)));
                float shelf = max(height, 0.05 * radius / LM_UNIT);
                float spurs = 1.0 - (0.42 * abs(sin(3.5 * angle + 0.5 * ph.z + 1.7 * sin(4.0 * s + ph.x)))
                                   + 0.18 * abs(sin(9.0 * angle + ph.w - 2.3 * s))) * smoothstep(0.08, 0.5, s);
                float top = (s < 1.0 ? height * spurs : shelf) * (1.0 - s * s) - 1.2 * smoothstep(1.6, 2.2, s);
                lmSurface(o, top, s, radius);
                // Only once it has sunk may the usual relief come back: that is a kilometre high,
                // and would lift the shelf out of the water all round.
                float w = 1.0 - smoothstep(1.75, 2.2, s);
                o.amplitude *= mix(1.0, clamp(meters / 2400.0, 0.012, 1.0), w);
                o.massif *= mix(1.0, clamp((meters - 250.0) / 2400.0, 0.0, 1.0), w);
                o.table *= mix(1.0, clamp(radius / 3000.0, 0.12, 1.0), w);
            } else if (c.x < 1.5) {                            // atoll
                float s = r / (radius * (1.0 + 0.6 * stray)), u = (s - 1.0) / 0.13;
                float land = 0.5 + 0.5 * cos(3.0 * angle + ph.z) + 0.4 * cos(7.0 * angle + ph.w);
                float crest = mix(-6.0 / LM_UNIT, height, smoothstep(0.1, 0.7, land));
                float top = crest - (height + 10.0 / LM_UNIT) * u * u;
                if (s < 1.0) top = max(top, (-14.0 - 10.0 * (1.0 - s)) / LM_UNIT);
                top -= 1.2 * smoothstep(1.6, 2.2, s);
                lmSurface(o, top, s, radius);
                float w = 1.0 - smoothstep(1.75, 2.2, s);
                o.amplitude *= mix(1.0, 0.004, w);
                o.massif *= 1.0 - w;
                o.table *= 1.0 - w;
            } else {                                           // volcano, shield, cinder cone
                bool cone = c.x < 2.5, heap = c.x > 3.5;
                float crater = c.z, fresh = c.w;
                float s = r / (radius * (1.0 + 0.3 * stray));
                if (c.y > 0.5) s = r / (radius * (1.0 + 0.7 * stray + 0.8 * lmBays(angle, s, ph.x, ph.y)));
                float rim = crater / radius * (1.0 + 0.5 * stray);
                float at = max(s, rim);
                float shape = cone ? lmCone(at) : heap ? lmHeap(at) : lmDome(at);
                float depth = crater * (cone ? 0.75 : heap ? 0.5 : 0.12);
                float hollow = 1.0 - smoothstep(0.45, 1.0, s / max(rim, 1e-4));
                float top = height * shape - depth * hollow / LM_UNIT;

                if (!heap) {
                    // Rain cuts a cone into ribs, all running straight down from the rim.
                    float sway = 1.3 * sin(9.0 * s + ph.x);
                    float ribs = 0.040 * abs(sin(11.0 * angle + ph.y + sway)) + 0.018 * abs(sin(29.0 * angle + ph.z - 2.0 * sway));
                    top -= height * ribs * smoothstep(rim * 1.1, rim * 1.1 + 0.22, s) * (1.0 - smoothstep(0.5, 0.95, s));
                }

                bool sea = c.y > 0.5;
                float w = sea ? 1.0 - smoothstep(1.75, 2.2, s) : 1.0 - smoothstep(0.85, 1.25, s);
                float alone = sea || heap ? w : 1.0 - smoothstep(1.1, {{F(LandmarkField.LandSkirt)}}, s);
                float heat = 0.0, crust = 0.0;
                if (!heap && fresh > 0.45) {
                    // Tongues of lava that left the rim and followed the slope until they froze.
                    for (int k = 0; k < 4; k++) {
                        float n = float(k);
                        float from = LM_TAU * fract(seed * 41.3 + n * 0.381), far = 0.30 + 0.6 * fract(seed * 73.1 + n * 0.617);
                        float off = fract((angle - from - 0.5 * s * sin(6.0 * s + ph.z + n * 2.1)) / LM_TAU + 0.5) - 0.5;
                        float across = abs(off) * LM_TAU * r / (radius * (0.012 + 0.030 * s));
                        float along = smoothstep(rim * 0.7, rim * 1.1, s) * (1.0 - smoothstep(far - 0.06, far, s));
                        float flow = (1.0 - smoothstep(0.55, 1.0, across)) * along;
                        crust = max(crust, flow);
                        // Only the youngest one still glows, brightest near the vent.
                        if (k == 0) heat = max(heat, flow * (1.0 - smoothstep(0.15, 0.6, across)) * smoothstep(0.55, 0.95, fresh)
                                                     * (1.0 - 0.7 * s / far));
                    }
                    top += crust * 9.0 / LM_UNIT;
                    heat = max(heat, (1.0 - smoothstep(0.25, 0.42, s / max(rim, 1e-4))) * smoothstep(0.6, 0.9, fresh));
                }

                if (sea) {
                    if (s > 1.0) top = -(s - 1.0) * 0.22 * radius / LM_UNIT - 1.2 * smoothstep(1.6, 2.2, s);
                    lmSurface(o, top, s, radius);
                } else if (s < 1.0) o.base += top;

                float calm = heap ? 0.7 : sea ? clamp(meters / 6000.0, 0.03, 0.3) : 0.3;
                o.amplitude *= mix(1.0, calm, w);
                o.massif *= 1.0 - (heap ? 0.5 : 1.0) * alone;
                o.table *= 1.0 - alone;
                // Old lava grows green from the foot upward. Fresh cinder grows nothing.
                // It gets farther up some gullies than others, so there is no ring round the foot.
                float turf = s * (1.0 + 1.1 * stray + 2.6 * lmBays(angle, 1.7 * s, ph.z, ph.w));
                float bare = (1.0 - smoothstep(0.10 + 0.50 * fresh, 0.35 + 0.75 * fresh, turf)) * (0.45 + 0.55 * fresh);
                o.ash = max(o.ash, max(bare * smoothstep(0.05, 0.35, fresh + 0.12), crust));
                o.heat = max(o.heat, heat);
            }
        }

        // `finest` is the smallest relief this level draws, metres: an island it cannot hold is left
        // out, or it would flicker in and out between texels.
        Raised raisedAt(vec3 sd, float finest) {
            Raised o = Raised(sampleCube(fields, camPos + sd).r * 2.0 - 1.0, 1.0, 1.0, 1.0, 0.0, 0.0, 0.0, 0.0);
            ivec2 cell = texelFetch(lmGrid, lmCell(camPos + sd)).xy;
            for (int i = 0; i < cell.y; i++) {
                int id = texelFetch(lmList, cell.x + i).x * 4;
                vec4 a = texelFetch(lmData, id);
                if (a.w < finest * {{F(LandmarkField.SmallestShown)}}) continue;
                vec4 b = texelFetch(lmData, id + 1), d = texelFetch(lmData, id + 3);
                // High parts first: near the camera they cancel exactly and the low bits survive.
                vec3 rel = ((camPos - a.xyz) + (camLow - b.xyz) + sd) * EARTH_M;
                if (dot(rel, rel) > d.y * d.y) continue;
                float flat_ = length(a.xy);
                vec3 e = flat_ > 1e-5 ? vec3(-a.y, a.x, 0.0) / flat_ : vec3(0.0, -1.0, 0.0);
                vec2 q = vec2(dot(rel, e), dot(rel, cross(a.xyz, e)));
                float r = length(q);
                lmShape(o, a, b, texelFetch(lmData, id + 2), d, r, r > 0.01 ? atan(q.y, q.x) : 0.0);
            }
            return o;
        }
        """;
}
