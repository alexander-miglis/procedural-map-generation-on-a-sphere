namespace PlanetGen.App;

/// <summary>What people look like: skin, eyes, hair, cloth, leather and mail, in the light everything else stands in.</summary>
internal static class PersonGlsl
{
    /// <summary>Needs FrameGlsl, PyramidGlsl and ShadeGlsl before it. The same for the picture and for the sun's map.</summary>
    public const string Vertex = """

        const int TINTS = 64;                   // as many as PersonRenderer hands over
        layout(location = 0) in vec3 aAt;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in float aOpen;
        layout(location = 3) in vec2 aUv;
        layout(location = 4) in vec2 aMetres;
        layout(location = 5) in uvec4 aBones;
        layout(location = 6) in vec4 aShare;
        layout(location = 7) in uvec4 aStuff;   // what it is made of, which picture, which colour, flags
        uniform samplerBuffer personBones;      // per person: where they stand, their colours, their bones
        uniform int uPerson;                    // where theirs begin
        uniform mat4 uViewProj;
        uniform float uForShadow;

        out vec3 vRel, vNormal, vMade;          // metres from the eye; and where on the body it was made
        out vec2 vUv, vMetres;
        out float vOpen;
        flat out vec3 vUp, vTint, vOther;       // up; its colour; and for skin that of the hair in it
        flat out ivec4 vStuff;
        flat out vec4 vSelf;                    // how solid, age, a number of their own
        #ifdef DEPTH_PER_PIXEL
        out float vAway;
        #endif

        // Height of the drawn mesh, metres: the ring that covers the place, morph and all.
        float personGround(vec2 en) {
            int lvl = pyrLodBase;
            while (lvl < pyrLodTop) {
                vec2 d = abs(en - pyrCentre[lvl]);
                if (max(d.x, d.y) <= pyrExtentOf(lvl)) break;
                lvl++;
            }
            vec2 at = abs(en - pyrCentre[lvl]) / pyrExtentOf(lvl);
            float morph = lvl < pyrLodTop ? clamp((max(at.x, at.y) - 0.8) / 0.2, 0.0, 1.0) : 0.0;
            float e = pyrMeshElev(en, lvl, pyrCentre[lvl]);
            if (morph > 0.0) e = mix(e, pyrMeshElev(en, lvl + 1, pyrCentre[lvl]), morph);
            return e * heightScale * 6371000.0;
        }

        vec4 person(int i) { return texelFetch(personBones, uPerson + i); }

        void main() {
            vec4 place = person(0), ahead = person(1), high = person(2);
            vSelf = person(3);
            vec4 x = vec4(0.0), y = vec4(0.0), z = vec4(0.0);
            for (int k = 0; k < 4; k++) {
                if (aShare[k] <= 0.0) continue;
                int b = 4 + TINTS + int(aBones[k]) * 3;
                x += person(b) * aShare[k];
                y += person(b + 1) * aShare[k];
                z += person(b + 2) * aShare[k];
            }
            vec4 made = vec4(aAt, 1.0);
            vec3 at = vec3(dot(x, made), dot(y, made), dot(z, made)) * high.w;
            vec3 n = vec3(dot(x.xyz, aNormal), dot(y.xyz, aNormal), dot(z.xyz, aNormal));
            vec3 up = high.xyz, forward = normalize(ahead.xyz - up * dot(up, ahead.xyz)), side = cross(up, forward);
            vec3 foot = place.xyz;
            if (ahead.w > 1.5) {
                // Afoot: on the ground as it is drawn, which is not quite where it is.
                vec3 sd = up - camPos;
                vec2 t = vec2(dot(sd, east), dot(sd, north));
                foot += up * (personGround(pyrAnchorOff + t * (1.0 + dot(t, t) / 6.0)) - place.w);
            }
            vRel = foot + side * at.x + up * at.y + forward * at.z;
            vNormal = side * n.x + up * n.y + forward * n.z;
            vMade = aAt;
            vUv = aUv;
            vMetres = aMetres;
            vOpen = aOpen;
            vUp = up;
            vTint = person(4 + int(aStuff.z)).rgb;
            vOther = person(4 + min(int(aStuff.w), TINTS - 1)).rgb;
            vStuff = ivec4(aStuff);
            gl_Position = uViewProj * vec4(vRel / 6371000.0, 1.0);
        #ifdef DEPTH_PER_PIXEL
            vAway = length(vRel) / 6371000.0;
        #else
            if (uForShadow < 0.5) gl_Position.z = depthOf(length(vRel) / 6371000.0) * gl_Position.w;
        #endif
        }
        """;

    private const string Pictures = """

        in vec3 vRel, vNormal, vMade;
        in vec2 vUv, vMetres;
        in float vOpen;
        flat in vec3 vUp, vTint, vOther;
        flat in ivec4 vStuff;
        flat in vec4 vSelf;
        #ifdef DEPTH_PER_PIXEL
        in float vAway;
        #endif
        uniform sampler2DArray personSkins;     // colour, and relief in alpha
        uniform sampler2DArray personHair;
        uniform sampler2DArray personSmall;     // folds, lashes, brows, eyes
        uniform sampler2DArray personWeave;     // brightness, normal x and y, how it shines
        uniform float personWeaveMetres[16];

        const int SKIN = 0, EYE = 1, HAIR = 2, FRINGE = 3, WOOL = 4, LINEN = 5, LEATHER = 6, FUR = 7, MAIL = 8, STEEL = 9, QUILT = 10, SILK = 11, BRASS = 12, STRAW = 13, KIT = 14;
        """;

    public const string ShadowFragment = Pictures + """

        void main() {
            if (vStuff.x == HAIR && texture(personHair, vec3(vUv, float(vStuff.y))).a < 0.4) discard;
            if (vStuff.x == FRINGE) discard;
        }
        """;

    /// <summary>Needs SunShadows.Glsl before it too.</summary>
    public const string Fragment = Pictures + """

        out vec4 fragColor;
        uniform sampler2DArray kitAlbedo;
        uniform sampler2DArray kitNormal;
        uniform float kitTile[18];

        // Along u and across it over the surface, from how both change on the screen.
        void axes(vec2 uv, vec3 n, out vec3 t, out vec3 b) {
            vec3 p1 = dFdx(vRel), p2 = dFdy(vRel);
            vec2 d1 = dFdx(uv), d2 = dFdy(uv);
            float det = d1.x * d2.y - d2.x * d1.y;
            if (abs(det) < 1e-4 * (dot(d1, d1) + dot(d2, d2)) + 1e-14) { t = normalize(cross(vUp, n) + 1e-4); b = cross(n, t); return; }
            t = (p1 * d2.y - p2 * d1.y) / det;
            t = normalize(t - n * dot(n, t));
            b = cross(n, t) * sign(det) * sign(dot(cross(p1, p2), n));
        }

        // A highlight as rough surfaces have them.
        float glint(vec3 n, vec3 l, vec3 v, float rough, float f0) {
            vec3 h = normalize(l + v);
            float nl = max(dot(n, l), 0.0), nv = max(dot(n, v), 0.05), nh = max(dot(n, h), 0.0), a = rough * rough, a2 = a * a;
            float d = nh * nh * (a2 - 1.0) + 1.0, k = (rough + 1.0) * (rough + 1.0) / 8.0;
            float f = f0 + (1.0 - f0) * pow(1.0 - max(dot(h, v), 0.0), 5.0);
            return nl * min(a2 / (3.14159 * d * d), 40.0) * f / (4.0 * (nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
        }

        // Slow light and dark, for dirt.
        float smudge(vec2 p) {
            vec2 i = floor(p), f = p - i;
            f = f * f * (3.0 - 2.0 * f);
            vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i + vec2(1, 0), vec2(127.1, 311.7)), dot(i + vec2(0, 1), vec2(127.1, 311.7)), dot(i + 1.0, vec2(127.1, 311.7)))) * 43758.5453);
            return mix(mix(h.x, h.y, f.x), mix(h.z, h.w, f.x), f.y);
        }

        uniform float uTurn;
        float grain(vec2 p) { return fract(52.9829189 * fract(dot(p + 5.588238 * uTurn, vec2(0.06711056, 0.00583715)))); }

        void main() {
        #ifdef DEPTH_PER_PIXEL
            gl_FragDepth = depthOf(vAway);
        #endif
            if (vSelf.x < 1.0 && grain(gl_FragCoord.xy) > vSelf.x) discard;
            int stuff = vStuff.x;
            float dist = length(vRel);
            vec3 view = vRel / dist, up = vUp, n = normalize(vNormal);
            // Cloth has a wrong side, and shows it.
            bool inside = stuff > FRINGE && dot(n, view) > 0.0 && !gl_FrontFacing;
            if (inside) n = -n;
            // Whatever is seen looks at least a little this way, however sharply the cloth is folded there.
            if (stuff > FRINGE && dot(n, view) > -0.05) n = normalize(n - (dot(n, view) + 0.05) * view);

            vec3 albedo = vTint, t, b;
            float open = vOpen, rough = 0.8, f0 = 0.04, metal = 0.0, sheen = 0.0;
            vec3 wrap = vec3(0.0);
            vec4 pic = vec4(1.0);

            if (stuff == SKIN) {
                vec4 s = texture(personSkins, vec3(vUv, float(vStuff.y)));
                albedo = min(s.rgb * vTint * 2.0, vec3(0.97));
                // Where hair grows the skin is darker by it, shaven or not.
                float grown = max(vMetres.x, vMetres.y);
                if (grown > 0.0) {
                    float stubs = grain(floor(vUv * 1400.0)) * (1.0 - smoothstep(1.0, 3.0, dist)) + 0.5 * smoothstep(1.0, 3.0, dist);
                    float dark = smoothstep(0.0, 0.55, vMetres.x) * vMetres.x * 0.88 + vMetres.y * (0.35 + 0.5 * stubs) * 0.75;
                    albedo = mix(albedo, vOther * 0.55 + albedo * 0.12, clamp(dark, 0.0, 0.92));
                }
                axes(vUv, n, t, b);
                vec2 step_ = vec2(1.0) / vec2(textureSize(personSkins, 0).xy);
                float dx = texture(personSkins, vec3(vUv + vec2(step_.x, 0.0), float(vStuff.y))).a - s.a;
                float dy = texture(personSkins, vec3(vUv + vec2(0.0, step_.y), float(vStuff.y))).a - s.a;
                n = normalize(n - (t * dx + b * dy) * 1.1);
                rough = 0.50 - 0.10 * (s.a - 0.5);
                f0 = 0.028;
                wrap = vec3(0.42, 0.20, 0.13);
                open *= mix(0.72, 1.0, smoothstep(0.25, 0.55, s.a));
            }
            else if (stuff == EYE) {
                pic = texture(personSmall, vec3(vUv, float(vStuff.y)));
                // The white of the eye is not white, and the iris is whatever colour they were born with.
                vec2 c = vUv.y > 0.5 ? vec2(0.29, 0.70) : vec2(0.705, 0.295);
                float r = length(vUv - c);
                float iris = 1.0 - smoothstep(0.108, 0.118, r);
                float l = dot(pic.rgb, vec3(0.33));
                albedo = mix(pic.rgb * vec3(0.98, 0.93, 0.90), vTint * (0.35 + 1.5 * l), iris);
                albedo *= mix(1.0, 0.05, 1.0 - smoothstep(0.040, 0.048, r));
                // Under the upper lid and its lashes it is always dark.
                float lid = smoothstep(0.10, -0.10, vUv.y - c.y + 0.02);
                open *= mix(1.0, 0.45, 1.0 - lid);
                rough = 0.09;
                f0 = 0.045;
                wrap = vec3(0.25);
            }
            else if (stuff == HAIR || stuff == FRINGE) {
                pic = stuff == HAIR ? texture(personHair, vec3(vUv, float(vStuff.y))) : texture(personSmall, vec3(vUv, float(vStuff.y)));
                // Strands thinner than a pixel would vanish with distance: let less do the further off they are.
                float cut = stuff == HAIR ? mix(0.42, 0.28, smoothstep(2.0, 12.0, dist)) : 0.42;
                if (pic.a < cut + (stuff == HAIR ? 0.24 : vStuff.w == 1 ? 0.0 : 0.7) * (grain(gl_FragCoord.xy) - 0.5)) discard;
                float l = dot(pic.rgb, vec3(0.3, 0.59, 0.11));
                albedo = vTint * (stuff == HAIR || vStuff.w == 1 ? 0.22 + 1.25 * l : 0.7);
                if (dot(n, view) > 0.0) n = -n;
                rough = 0.45;
                wrap = vec3(0.35);
                open *= 0.55 + 0.45 * smoothstep(0.1, 0.5, l);
            }
            else if (stuff == KIT) {
                vec2 uv = vec2(vMetres.x, -vMetres.y) / kitTile[vStuff.y];
                albedo = texture(kitAlbedo, vec3(uv, float(vStuff.y))).rgb * vTint;
                axes(uv, n, t, b);
                vec3 q = texture(kitNormal, vec3(uv, float(vStuff.y))).xyz * 2.0 - 1.0;
                n = normalize(t * q.x - b * q.y + n * max(q.z, 0.2));
                rough = 0.6;
            }
            else {
                // Folds first, then the threads.
                if (vStuff.y < 255) {
                    vec3 f = texture(personSmall, vec3(vUv, float(vStuff.y))).rgb;
                    axes(vUv, n, t, b);
                    vec2 q = (f.xy * 2.0 - 1.0) * (inside ? -1.0 : 1.0);
                    n = normalize(t * q.x - b * q.y + n * sqrt(max(1.0 - dot(q, q), 0.08)));
                    open *= clamp(f.z * 1.25, 0.0, 1.15);
                }
                int w = stuff - WOOL;
                vec4 th = texture(personWeave, vec3(vMetres / personWeaveMetres[w], float(w)));
                axes(vMetres, n, t, b);
                vec2 q = (th.yz * 2.0 - 1.0) * (1.0 - 0.6 * smoothstep(3.0, 14.0, dist));
                n = normalize(t * q.x - b * q.y + n * sqrt(max(1.0 - dot(q, q), 0.1)));
                albedo *= 2.0 * th.x;
                if (stuff == WOOL) { rough = 0.95; sheen = 0.30; wrap = vec3(0.12); }
                else if (stuff == LINEN) { rough = 0.85; sheen = 0.12; wrap = vec3(0.15); }
                else if (stuff == LEATHER) { rough = mix(0.62, 0.38, th.w); f0 = 0.045; }
                else if (stuff == FUR) { rough = 0.8; sheen = 0.45; wrap = vec3(0.3); }
                else if (stuff == MAIL) { rough = 0.38; metal = 0.85; open *= 0.35 + 0.65 * th.w; }
                else if (stuff == STEEL) { rough = mix(0.30, 0.55, th.w); metal = 0.9; }
                else if (stuff == QUILT) { rough = 0.9; sheen = 0.12; open *= 0.6 + 0.4 * th.w; }
                else if (stuff == SILK) { rough = 0.42; f0 = 0.06; sheen = 0.55; }
                else if (stuff == BRASS) { rough = 0.28; metal = 0.9; }
                else { rough = 0.8; }
                // The strip that is turned in at a rim has no folds, and is as much at the light as the rim.
                if (inside && vStuff.y < 255) { open *= 0.5; albedo *= 0.85; }
                // Roads are mud: whatever hangs low has some of it, and rags have it everywhere.
                if (metal == 0.0) {
                    float worn = vStuff.w == 1 ? 1.0 : 0.0, spots = smudge(vMetres * 9.0) * 0.6 + smudge(vMetres * 31.0) * 0.4;
                    float mud = max(smoothstep(0.42, 0.02, vMade.y) * 0.75, worn * 0.55) * smoothstep(0.25, 0.75, spots + 0.25 * smoothstep(0.25, 0.0, vMade.y));
                    albedo = mix(albedo, albedo * vec3(0.50, 0.44, 0.36) + vec3(0.035, 0.026, 0.016), mud);
                    if (worn > 0.0 && smudge(vMetres * 14.0 + 7.0) + 0.35 * smudge(vMetres * 60.0) < 0.20 + 0.42 * smoothstep(0.62, 0.40, vMade.y)) discard;
                }
            }

            // Rain darkens cloth and polishes skin, snow lies on the shoulders.
            vec2 laid = laidAt(up);
            float skyward = dot(n, up);
            laid.x *= smoothstep(-0.4, 0.5, skyward);
            laid.y *= smoothstep(0.45, 0.8, dot(normalize(vNormal), up)) * (stuff == EYE || stuff == SKIN ? 0.0 : 0.75);
            albedo = mix(albedo * mix(1.0, stuff == SKIN ? 0.92 : 0.62, laid.x), vec3(0.91, 0.935, 0.97), laid.y);
            rough = mix(rough, min(rough, 0.34), laid.x * 0.7);

            float amb = ambientAt(up), day = daylightAt(up);
            // A sun that has set still faces whoever stands upright: they would glow over dark ground.
            float shade = objectShadow(vRel, normalize(vNormal)) * smoothstep(-0.04, 0.02, dot(sunWorld, up));
            float nl = dot(n, sunWorld);
            // Light that enters skin comes out again beside where it went in, red the farthest.
            vec3 lit = clamp((vec3(nl) + wrap) / (1.0 + wrap), 0.0, 1.0);
            lit = mix(lit, lit * lit * (3.0 - 2.0 * lit), 0.35) * shade;
            float sky = open * (0.60 + 0.40 * smoothstep(-0.9, 0.7, skyward));
            // As everything round them is lit; but skin takes in its red deeper than the rest.
            lit *= mix(0.75, 1.0, open);
            vec3 light = daylit(amb * sky, lit.g);
            if (stuff == SKIN) light = vec3(daylit(amb * sky, lit.r).r, light.g, daylit(amb * sky, lit.b).b);
            vec3 diffuse = albedo * (light + moonLight(n, up) * sky + fireLight(vRel, n, up) * mix(0.6, 1.0, open));

            vec3 v = -view, r = reflect(view, n);
            float edge = 1.0 - max(dot(n, v), 0.0);
            vec3 mirrored = skyGlow(normalize(r + up * max(0.0, 0.15 - dot(r, up)))) * mix(0.25, 1.0, smoothstep(-0.35, 0.35, dot(r, up)));
            float shine = f0 + (max(1.0 - rough, f0) - f0) * pow(edge, 5.0);
            // Metal in the open mirrors the ground as much as the sky, and is never as blue as that.
            if (metal > 0.0) {
                vec3 ground = vec3(0.23, 0.23, 0.17) * (amb + (1.0 - amb) * day * 0.6);
                mirrored = mix(ground, skyGlow(normalize(r + up * max(0.0, 0.1 - dot(r, up)))) * 0.85, smoothstep(-0.25, 0.30, dot(r, up)));
                mirrored = mix(vec3(dot(mirrored, vec3(0.33))), mirrored, 0.55);
            }
            vec3 color = diffuse * (1.0 - metal);
            color += mirrored * shine * open * (stuff == HAIR || stuff == FRINGE ? 0.3 : 1.0) * (1.0 - metal);
            color += albedo * metal * (mirrored * (0.75 - 0.35 * rough) * open + 0.10 * amb);
            float sun = shade * day;
            if (stuff == SKIN) {
                color += vec3(1.0, 0.95, 0.88) * sun * (0.75 * glint(n, sunWorld, v, rough, f0) + 0.25 * glint(n, sunWorld, v, 0.30, f0)) * 1.6 * open;
            }
            else if (stuff == HAIR || stuff == FRINGE) {
                // Each strand is a cylinder: it shines in a band across the hair, twice, once in its own colour.
                axes(vUv, n, t, b);
                vec3 h = normalize(sunWorld + v), strand = normalize(b + n * (0.10 + 0.25 * (pic.g - 0.3)));
                float s1 = sqrt(max(1.0 - pow(dot(strand, h), 2.0), 0.0)), s2 = sqrt(max(1.0 - pow(dot(normalize(strand + n * 0.18), h), 2.0), 0.0));
                color += sun * smoothstep(-0.1, 0.4, nl) * open * (0.13 * pow(s1, 90.0) * vec3(1.0, 0.95, 0.88) + 0.35 * pow(s2, 22.0) * albedo);
            }
            else {
                vec3 tone = mix(vec3(1.0, 0.95, 0.88), albedo * 1.6, metal);
                float f = mix(f0, 0.75, metal);
                color += tone * sun * glint(n, sunWorld, v, rough, f) * (stuff == EYE ? 0.9 : 1.2) * mix(open, 1.0, 0.3);
            }
            // The nap of cloth catches light from the side.
            if (sheen > 0.0) color += albedo * sheen * pow(edge, 3.0) * (amb * sky + 0.8 * (1.0 - amb) * smoothstep(-0.3, 0.6, nl) * shade);
            if (stuff == EYE) {
                // A window of sky in the wet of the eye: without it the eye is dead.
                float window = smoothstep(0.80, 0.93, dot(r, normalize(up * 0.75 + normalize(vNormal) * 0.4 - view * 0.35)));
                color += skyGlow(up) * window * 0.55 * open * (0.25 + 0.75 * day);
            }
            fragColor = vec4(mix(color, hazeColor(view), fogOf(dist / 6371000.0, cameraAltitude(), cameraAltitude() + dot(vRel, camPos) / 6371000.0)), 1.0);
        }
        """;
}
