namespace PlanetGen.App;

/// <summary>
/// Shaders for what <see cref="GroundLayer"/> has stamped: crops, paving and river banks on the
/// terrain, and the surface of inland water.
/// </summary>
internal static class GroundGlsl
{
    /// <summary>Reading the three ground maps. Needs FrameGlsl and PyramidGlsl before it.</summary>
    public static readonly string Maps = $$"""

        uniform sampler2DArray coverMap;    // kind, heading of the rows over pi, seed
        uniform sampler2DArray wayMap;      // trodden, paved
        uniform sampler2DArray inlandMap;   // metres of water over the ground, current east and north, rapids
        uniform float uGroundOn;
        uniform vec2  uGroundOff;           // the camera, in metres from a fixed point nearby
        uniform vec4  uGroundRot;           // the camera's east and north, seen from there
        const int GROUND_LEVELS = {{GroundLayer.Levels}};
        const float COVER_RES = {{GroundLayer.CoverRes}}.0;

        vec2 groundUv(vec2 en, int lvl) { return (en - pyrCentre[lvl]) / (2.0 * pyrExtentOf(lvl)) + 0.5; }
        vec4 inlandAt(vec2 en, int lvl) {
            if (lvl >= GROUND_LEVELS || uGroundOn < 0.5) return vec4(-1000.0, 0.0, 0.0, 0.0);
            return textureLod(inlandMap, vec3(groundUv(en, lvl), float(lvl)), 0.0);
        }

        /// Metres from a fixed point of the planet: patterns hung on this stay where they are.
        vec2 groundM(vec2 en) {
            vec2 m = (en - pyrAnchorOff) * 6371000.0;
            return uGroundOff + uGroundRot.xy * m.x + uGroundRot.zw * m.y;
        }

        float ghash(ivec2 p) {
            uvec2 q = uvec2(p) * uvec2(1597334673u, 3812015801u);
            uint h = (q.x ^ q.y) * 1597334673u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return float(h & 0xFFFFFFu) / 16777216.0;
        }
        /// Smooth noise in 0..1 with its slope: x value, yz gradient.
        vec3 gwave(vec2 p) {
            ivec2 i = ivec2(floor(p));
            vec2 f = p - vec2(i), u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
            float a = ghash(i), b = ghash(i + ivec2(1, 0)), c = ghash(i + ivec2(0, 1)), d = ghash(i + ivec2(1, 1));
            float k = a - b - c + d;
            return vec3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y,
                        du * (vec2(b - a, c - a) + k * u.yx));
        }
        """;

    /// <summary>What grows and lies on the ground. Called by the terrain's fragment shader.</summary>
    public const string Cover = """

        // Wild, wheat, barley, stubble, ploughed, fallow, pasture, meadow, beans, flax, rice,
        // vineyard, orchard, garden, dirt, cobbles, flagstones, mud, park, gravel.
        const vec3 COVER[20] = vec3[20](
            vec3(0.0), vec3(0.70, 0.58, 0.32), vec3(0.71, 0.65, 0.43), vec3(0.62, 0.55, 0.39),
            vec3(0.30, 0.215, 0.15), vec3(0.42, 0.41, 0.24), vec3(0.34, 0.47, 0.19), vec3(0.42, 0.53, 0.22),
            vec3(0.27, 0.42, 0.16), vec3(0.44, 0.52, 0.50), vec3(0.36, 0.55, 0.24), vec3(0.36, 0.42, 0.20),
            vec3(0.36, 0.48, 0.21), vec3(0.32, 0.34, 0.18), vec3(0.47, 0.385, 0.285), vec3(0.44, 0.425, 0.40),
            vec3(0.55, 0.53, 0.49), vec3(0.30, 0.24, 0.18), vec3(0.29, 0.46, 0.17), vec3(0.62, 0.55, 0.43));
        // Distance between rows in metres, and how strongly they show.
        const vec2 ROWS[20] = vec2[20](
            vec2(1.0, 0.0), vec2(0.24, 0.30), vec2(0.24, 0.26), vec2(0.24, 0.45), vec2(0.42, 0.55), vec2(1.0, 0.0),
            vec2(1.0, 0.0), vec2(1.0, 0.0), vec2(0.70, 0.60), vec2(0.20, 0.25), vec2(0.28, 0.35), vec2(1.90, 0.75),
            vec2(1.0, 0.0), vec2(1.40, 0.70), vec2(1.0, 0.0), vec2(1.0, 0.0), vec2(1.0, 0.0), vec2(1.0, 0.0),
            vec2(1.0, 0.0), vec2(1.0, 0.0));

        vec4 coverTexel(ivec2 at, int lvl) {
            return texelFetch(coverMap, ivec3(clamp(at, ivec2(0), ivec2(int(COVER_RES) - 1)), lvl), 0);
        }

        // Rounded stones in rows that do not line up: height 0..1 of the nearest, and its own number.
        vec2 setts(vec2 m, vec2 size, float square) {
            vec2 p = m / size;
            float row = floor(p.y);
            p.x += 0.5 * mod(row, 2.0) + 0.35 * ghash(ivec2(int(row), 71));
            ivec2 cell = ivec2(floor(p));
            vec2 f = abs(fract(p) - 0.5) * 2.0;
            // Joints as wide on every side, whatever the shape of the stone.
            vec2 in_ = (1.0 - f) * size * 0.5 / min(size.x, size.y);
            float joint = min(in_.x, in_.y) - square * 0.06 * exp(-40.0 * (in_.x * in_.x + in_.y * in_.y));
            return vec2(smoothstep(0.02, mix(0.16, 0.05, 1.0 - square), joint), ghash(cell));
        }

        // How bright a paved surface is. A pixel of road some way off covers a strip far longer than it
        // is wide, so it is looked at in five places along that strip: stones then show five times as far.
        float paving(vec2 m, vec2 along, float wide, vec2 size, float square, float gap) {
            float longest = length(along);
            float near = 1.0 - smoothstep(0.35, 1.0, max(wide, longest / 5.0) / min(size.x, size.y));
            if (near < 0.01) return 0.92;
            float sum = 0.0;
            for (int i = -2; i <= 2; i++) {
                vec2 stone = setts(m + along * (float(i) / 5.0), size, square);
                sum += mix(gap, 0.84 + 0.32 * stone.y, stone.x);
            }
            return mix(0.92, sum / 5.0, near);
        }

        void groundCover(vec2 en, int lvl, float pixM, float bare, float broad, vec3 e2, vec3 n2,
                         inout vec3 color, inout vec3 n, inout float hid, out vec3 laidOn) {
            // How much of it is bare earth, how much grows, and how much is stone.
            laidOn = vec3(0.0);
            vec2 m = groundM(en), mx = dFdx(m), my = dFdy(m);
            if (lvl >= GROUND_LEVELS || uGroundOn < 0.5) return;
            vec2 uv = groundUv(en, lvl);
            vec2 strip = dot(mx, mx) > dot(my, my) ? mx : my;
            // At a silhouette the neighbouring pixel lies on other ground altogether.
            strip *= min(1.0, 2.0 / max(length(strip), 1e-4));
            float wide = abs(mx.x * my.y - mx.y * my.x) / max(length(strip), 1e-4);
            // Mended here, sunk there, and dirtier where nobody walks.
            float wear = (gwave(m / 2.6 + 13.0).x - 0.5) * (1.0 - smoothstep(0.6, 2.0, pixM)) + 0.7 * (gwave(m / 0.8 + 57.0).x - 0.5) * (1.0 - smoothstep(0.2, 0.7, pixM));
            float patchy = (gwave(m / 7.0).x - 0.5) * (1.0 - smoothstep(1.2, 3.5, pixM))
                         + (0.5 * gwave(m / 1.9 + 31.0).x - 0.25) * (1.0 - smoothstep(0.3, 1.0, pixM));
            float grain = (gwave(m / 0.31).x + gwave(m / 0.13 + 7.0).x - 1.0) * (1.0 - smoothstep(0.05, 0.3, pixM));

            // ---- fields: colours blend between texels, the rows come from the nearest one ----
            // Over three by three of them: with two by two, a slanting hedge line comes out as a saw.
            vec2 t = uv * COVER_RES;
            ivec2 at = ivec2(floor(t));
            vec2 f = t - vec2(at);
            vec2 w0 = 0.5 * (1.0 - f) * (1.0 - f), w2 = 0.5 * f * f, w1 = 1.0 - w0 - w2;
            vec3 sum = vec3(0.0);
            float amount = 0.0, over = 0.0;
            for (int i = 0; i < 9; i++) {
                ivec2 o = ivec2(i % 3, i / 3);
                vec4 c = coverTexel(at + o - 1, lvl);
                int k = int(c.r * 255.0 + 0.5);
                if (k == 0 || k > 19) continue;
                float w = (o.x == 0 ? w0.x : o.x == 1 ? w1.x : w2.x) * (o.y == 0 ? w0.y : o.y == 1 ? w1.y : w2.y);
                sum += w * COVER[k] * (0.84 + 0.32 * c.b) * mix(vec3(1.0), vec3(1.06, 1.0, 0.90), fract(c.b * 7.3));
                amount += w;
                // Grazing land is the grass that was there before, only shorter.
                over += w * (k == 6 ? 0.40 : k == 18 ? 0.80 : k == 7 ? 0.55 : k == 5 ? 0.65 : 1.0);
            }
            if (amount > 0.01) {
                vec3 field = sum / amount;
                vec4 c = coverTexel(ivec2(floor(uv * COVER_RES)), lvl);
                int k = clamp(int(c.r * 255.0 + 0.5), 0, 19);
                float turn = c.g * 3.14159265;
                vec2 across = vec2(cos(turn), -sin(turn));
                float x = dot(m, across), rowsM = ROWS[k].x;
                float seen = 1.0 - smoothstep(0.18, 0.5, pixM / rowsM);
                float wobble = 0.10 * (gwave(m / 2.3).x - 0.5);
                float row = 0.5 + 0.5 * cos(6.2831853 * (x / rowsM + wobble));
                if (k >= 1 && k <= 13) {
                    // Medieval ploughs always turned the sod the same way, which heaped the strips
                    // up into broad ridges. They still show in the grass centuries later.
                    float ridge = 1.0 - smoothstep(1.2, 4.0, pixM);
                    float phase = 6.2831853 * x / 8.0;
                    field *= 1.0 + 0.07 * cos(phase) * ridge;
                    vec3 slant = (e2 * across.x + n2 * across.y) * (sin(phase) * 0.10 * ridge
                               + sin(6.2831853 * (x / rowsM + wobble)) * ROWS[k].y * 0.45 * seen);
                    if (k < 11 || k == 13) n = normalize(n + slant * amount);
                }
                vec3 between = k == 11 || k == 13 || k == 8 ? vec3(0.40, 0.31, 0.21) : field * 0.55;
                field = mix(field, between, ROWS[k].y * (1.0 - row) * seen);
                field = mix(field, field * mix(1.0, 0.8, ROWS[k].y), 1.0 - seen);
                // Flowers in the hay meadow, dandelions and thistles in the fallow.
                if ((k == 7 || k == 5) && pixM < 0.30) {
                    // They stand in drifts, each sort where it likes it.
                    vec2 cell = m / 0.13;
                    ivec2 at_ = ivec2(floor(cell));
                    float bud = ghash(at_), drift = gwave(m / 3.1 + 91.0).x;
                    vec2 off = fract(cell) - (0.5 + 0.55 * (vec2(ghash(at_ + 17), ghash(at_ + 41)) - 0.5));
                    float size = (0.012 + 0.012 * fract(bud * 77.0)) / 0.13, blur = pixM / 0.13;
                    // Smaller than a pixel, a flower is a tint and no longer a dot.
                    float dot_ = (1.0 - smoothstep(size, size + max(blur, 0.04), length(off))) * min(1.0, 2.0 * size / max(blur, 1e-3));
                    vec3 bloom = drift > 0.58 ? vec3(0.90, 0.88, 0.82) : drift > 0.42 ? vec3(0.90, 0.74, 0.16) : vec3(0.58, 0.40, 0.66);
                    field = mix(field, bloom, step(0.86 + 0.22 * abs(drift - 0.5), bud) * dot_ * (1.0 - smoothstep(0.12, 0.30, pixM)));
                }
                if (k == 15 || k == 16) {
                    mat2 laid = mat2(across.x, -across.y, across.y, across.x);
                    field *= paving(laid * m, laid * strip, wide, k == 15 ? vec2(0.19, 0.15) : vec2(0.72, 0.46), k == 15 ? 1.0 : 0.0, k == 15 ? 0.50 : 0.60);
                    field = mix(field, COVER[14] * 0.9, 0.55 * smoothstep(0.10, 0.55, wear)) * (1.0 + 0.30 * wear);
                }
                field *= 1.0 + 0.20 * patchy + 0.22 * grain;
                color = mix(color, field, over * (1.0 - bare));
                hid = max(hid, over * (1.0 - bare));
                laidOn = (k == 15 || k == 16 ? vec3(0.0, 0.0, 1.0) : k == 4 || k == 14 || k == 17 || k == 19 ? vec3(1.0, 0.0, 0.0)
                       : k == 11 || k == 13 ? vec3(0.7, 0.3, 0.0) : vec3(0.0, 1.0, 0.0)) * (over * (1.0 - bare));
            }

            // ---- roads ----
            vec2 way = textureLod(wayMap, vec3(uv, float(lvl)), 0.0).rg;
            if (way.x > 0.01) {
                float ragged = clamp(way.x * 1.35 - 0.35 * (1.0 - way.x) * (1.0 + 1.6 * patchy), 0.0, 1.0);
                // A street over a paved square has no verges.
                ragged *= mix(1.0, smoothstep(0.25, 0.75, way.y), laidOn.z);
                vec3 worn = mix(COVER[14], COVER[17], smoothstep(0.05, 0.6, patchy + 0.2 * broad)) * (1.0 + 0.30 * grain + 0.10 * patchy);
                vec3 paved = vec3(0.47, 0.425, 0.365) * paving(m, strip, wide, vec2(0.21, 0.17), 1.0, 0.45);
                paved = mix(paved, COVER[14] * 0.85, 0.65 * smoothstep(0.08, 0.5, wear)) * (1.0 + 0.32 * wear + 0.15 * patchy);
                color = mix(color, mix(worn, paved, way.y), ragged);
                hid = max(hid, ragged);
                laidOn = mix(laidOn, vec3(1.0 - way.y, 0.0, way.y), ragged);
            }

            // ---- river and lake beds, and the wet stones at the edge ----
            float deep = inlandAt(en, lvl).r;
            if (deep > -3.0) {
                vec3 pebbles = mix(vec3(0.36, 0.34, 0.30), vec3(0.52, 0.48, 0.41), clamp(0.5 + 0.8 * patchy, 0.0, 1.0)) * (1.0 + 0.45 * grain);
                vec3 silt = vec3(0.30, 0.27, 0.20);
                float strand = smoothstep(-0.9 + 0.5 * patchy, -0.15, deep);
                pebbles *= mix(1.0, 0.62, smoothstep(-0.25, -0.02, deep));
                color = mix(color, mix(pebbles, silt, smoothstep(0.6, 2.0, deep)), strand);
                hid = max(hid, strand);
            }
        }
        """;

    /// <summary>The clipmap mesh again, lifted from the river bed to the surface of the water.</summary>
    public const string InlandVertexMain = """

        layout(location = 0) in vec2 aPos;
        layout(location = 1) in float aInner;
        uniform int   uLevel;
        uniform vec2  uInnerDelta;
        uniform float uMorph;
        uniform mat4  uViewProj;
        out vec3 vDir, vRel;
        out vec2 vEn;
        out float vLevel;

        // The depth a coarser ring's mesh carries, as pyrMeshElev is for the ground.
        float meshDepth(vec2 en, int lvl, vec2 gridAnchor) {
            float v = 2.0 * pyrExtentOf(lvl) / PYR_GRID;
            vec2 t = (en - gridAnchor) / v, f = floor(t), w = t - f, p0 = gridAnchor + f * v;
            return mix(mix(max(inlandAt(p0, lvl).r, -3.0), max(inlandAt(p0 + vec2(v, 0.0), lvl).r, -3.0), w.x),
                       mix(max(inlandAt(p0 + vec2(0.0, v), lvl).r, -3.0), max(inlandAt(p0 + vec2(v, v), lvl).r, -3.0), w.x), w.y);
        }

        void main() {
            // Exactly the terrain's vertex, down to the morph.
            vec2 en = pyrCentre[uLevel] + aPos * pyrExtentOf(uLevel) + uInnerDelta * aInner;
            float a = uMorph * clamp((max(abs(aPos.x), abs(aPos.y)) - 0.8) / 0.2, 0.0, 1.0);
            float e = pyrElev(en, uLevel), deep = max(inlandAt(en, uLevel).r, -3.0);
            if (a > 0.0) {
                e = mix(e, pyrMeshElev(en, uLevel + 1, pyrCentre[uLevel]), a);
                if (uLevel + 1 < GROUND_LEVELS) deep = mix(deep, meshDepth(en, uLevel + 1, pyrCentre[uLevel]), a);
            }
            vEn = en;
            vLevel = float(uLevel) + a;
            vec3 sd = tangentToSphere(en - pyrAnchorOff);
            vDir = camPos + sd;
            vRel = sd + vDir * (e * heightScale + deep / 6371000.0) - camPos * cameraAltitude();
            gl_Position = uViewProj * vec4(vRel, 1.0);
        }
        """;

    /// <summary>River and lake water. Writes premultiplied colour.</summary>
    public const string InlandFragmentMain = """

        out vec4 fragColor;
        in vec3 vDir, vRel;
        in vec2 vEn;
        in float vLevel;
        uniform float uPixelAngle;
        uniform float uSeaTime;

        // Slope of the ripples at a place, carried along by the current.
        vec2 ripples(vec2 m, float pixM) {
            vec2 s = vec2(0.0);
            float size = 3.1, tall = 0.030;
            for (int i = 0; i < 4; i++) {
                float keep = 1.0 - smoothstep(0.15, 0.5, pixM / size);
                if (keep > 0.0) s += gwave(m / size + float(i) * 17.3).yz * (tall / size * 1.9 * keep);
                m = vec2(0.80 * m.x - 0.60 * m.y, 0.60 * m.x + 0.80 * m.y);
                size *= 0.43; tall *= 0.50;
            }
            return s;
        }

        // Broken water: big boils carrying small ones. Sizes too fine for the pixel give their mean.
        float frothOf(vec2 m, float pixM) {
            float s = 0.0, size = 5.3, part = 0.34;
            for (int i = 0; i < 5; i++) {
                float keep = 1.0 - smoothstep(0.25 * size, 0.7 * size, pixM);
                float w = keep > 0.0 ? gwave(m / size + float(i) * 11.7).x : 0.5;
                s += part * mix(0.5, w, keep);
                m = vec2(0.80 * m.x - 0.60 * m.y, 0.60 * m.x + 0.80 * m.y);
                size *= 0.46; part *= 0.80;
            }
            return clamp((s / 1.143 - 0.5) * 1.7 + 0.5, 0.0, 1.0);
        }

        void main() {
            int lvl = clamp(int(vLevel + 0.5), pyrLodBase, pyrLodTop);
            vec4 water = inlandAt(vEn, lvl);
            float deep = water.r;
            if (deep <= 0.0) discard;
            float dist = length(vRel);
            if (underLid(dist)) discard;
            gl_FragDepth = depthOf(dist);

            vec3 up = normalize(vDir), view = vRel / dist;
            vec3 e2 = normalize(east - up * dot(up, east)), n2 = cross(up, e2);
            float facing = max(-dot(view, up), 0.02);
            float pixM = dist * uPixelAngle * 6371000.0 / sqrt(facing);
            vec2 m = groundM(vEn), flow = water.gb;
            float speed = length(flow), rapid = water.a;

            // A pattern dragged by the current stretches into threads, so two copies take turns,
            // each starting afresh while the other is the one on show.
            float turn = uSeaTime / 2.6, a = fract(turn), b = fract(turn + 0.5), swap = abs(2.0 * a - 1.0);
            vec2 drift = flow + vec2(0.22, 0.13);
            vec2 ma = m - drift * (a - 0.5) * 2.6, mb = m - drift * (b - 0.5) * 2.6 + 5.7;
            vec2 slope = mix(ripples(ma, pixM), ripples(mb, pixM), swap) * (0.6 + 0.9 * min(speed, 2.0) + 2.5 * rapid);
            slope += dropRings(m, uSeaTime, pixM);
            vec3 n = normalize(up - e2 * slope.x - n2 * slope.y);

            float elev = pyrElev(vEn, lvl), sunny = cloudSun(vRel * 6371000.0);
            vec4 climate = sampleCube(fields, up);
            float temp = clamp(climate.b - lapse * (max(0.0, elev) - max(0.0, climate.r * 2.0 - 1.0)), 0.0, 1.0);

            vec3 light = daylit(ambientAt(up), max(dot(up, sunWorld), 0.0) * mix(0.24, 1.0, sunny));
            // Rivers carry silt; still water is clearer and greener.
            float moving = smoothstep(0.05, 0.4, speed);
            vec3 body = mix(vec3(0.055, 0.150, 0.150), vec3(0.150, 0.165, 0.110), 0.65 * moving);
            float murk = mix(0.55, 0.95, moving);
            // Swamp water is steeped in peat: black from above, brown at the rim.
            float bog = (1.0 - moving) * smoothstep(0.05, 0.35, natureAt(vEn, lvl).b);
            body = mix(body, vec3(0.040, 0.036, 0.022), bog);
            murk = mix(murk, 3.2, bog);
            float alpha = (1.0 - exp(-deep * murk * (0.7 + 0.5 / max(facing, 0.25)))) * smoothstep(0.0, 0.05, deep);
            vec3 lit = light + moonLight(up, up);

            float fres = 0.02 + 0.98 * pow(1.0 - max(dot(-view, n), 0.0), 5.0);
            vec3 mirrored = reflect(view, n);
            mirrored -= up * min(dot(mirrored, up), 0.0) * 2.0;
            // Banks and trees stand in the mirror image near the edge.
            float open = 0.62 + 0.38 * smoothstep(0.03, 0.30, dot(mirrored, up));
            fres *= smoothstep(0.0, 0.08, deep);
            vec3 color = mix(body * lit * alpha, skyGlow(mirrored) * open, fres);
            color += vec3(1.0, 0.95, 0.85) * (pow(max(dot(mirrored, sunWorld), 0.0), 220.0) * 0.8 * daylightAt(up) * sunny * sunny);
            float cover = mix(alpha, 1.0, fres);

            // White water where the bed is steep, and a line of scum along quick banks.
            float froth = mix(frothOf(ma, pixM), frothOf(mb, pixM), swap);
            // Rapids are tongues of white between dark smooth water, not a sheet of it.
            float foam = 0.92 * smoothstep(0.62, 0.86, froth + 0.42 * rapid - 0.10) * smoothstep(0.05, 0.35, rapid)
                       + 0.35 * moving * smoothstep(0.55, 0.75, froth) * (1.0 - smoothstep(0.05, 0.30, deep));
            foam = clamp(foam, 0.0, 0.9) * smoothstep(0.0, 0.05, deep);
            color = mix(color, vec3(0.90, 0.94, 0.95) * lit, foam);
            cover = mix(cover, 1.0, foam);

            // Frozen over where it is always winter.
            float ice = 1.0 - smoothstep(iceTemp - 0.01, iceTemp + 0.03, temp);
            if (ice > 0.0) {
                float cracks = smoothstep(0.035, 0.0, abs(gwave(m / 9.0).x - 0.5)) * (1.0 - smoothstep(0.3, 1.5, pixM));
                vec3 sheet = mix(vec3(0.72, 0.83, 0.88), vec3(0.93, 0.96, 0.98), gwave(m / 23.0).x) * (1.0 - 0.25 * cracks) * lit;
                color = mix(color, sheet, ice);
                cover = mix(cover, 1.0, ice);
            }

            float fog = fogOf(dist, cameraAltitude(), elev * heightScale);
            fragColor = vec4(mix(color, hazeColor(view) * cover, fog), cover);
        }
        """;
}
