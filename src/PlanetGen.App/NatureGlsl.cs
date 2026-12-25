namespace PlanetGen.App;

/// <summary>
/// Shaders for plants and stones: the near ones as models, the far ones as pictures of those models,
/// and the forest floor and canopy that the terrain shows under and beyond them.
/// </summary>
internal static class NatureGlsl
{
    /// <summary>Views of a model in its picture sheet: turns about it, and heights it is seen from.</summary>
    public const int Turns = 8, Rises = 4;

    /// <summary>Radians between two heights of view.</summary>
    public const float RiseStep = 0.4363323f;

    /// <summary>
    /// For every vertex shader here. Needs the renderer's frame, noise, pyramid, shading and shadow
    /// sources before it.
    /// </summary>
    private const string Placing = """

        uniform mat4  uViewProj;
        uniform float uEyeLevel;        // metres above the sea that places are measured from
        uniform float uForShadow;       // 1 when the sun is looking
        uniform float uPixelAngle;
        const float NATURE_R = 6371000.0;

        // Height of the drawn mesh, metres: the ring that covers the place, morph and all. The same as
        // KitRenderer's, so a tree stands on the ground a house does.
        float natureGround(vec2 en, out float spacing) {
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
            spacing = pyrSpacingOf(lvl) * NATURE_R * (1.0 + morph);
            return e * heightScale * NATURE_R;
        }

        // From metres measured from the eye, at sea level, to the foot of a plant on the ground.
        vec3 natureFoot(vec3 at, out vec2 en, out vec3 up, out float level) {
            vec3 sd = (at + camPos * uEyeLevel) / NATURE_R;
            vec2 t = vec2(dot(sd, east), dot(sd, north));
            en = pyrAnchorOff + t * (1.0 + dot(t, t) / 6.0);
            up = normalize(camPos * (NATURE_R + uEyeLevel) + at);
            float spacing;
            level = natureGround(en, spacing);
            return at + up * level + camPos * (uEyeLevel - cameraAltitude() * NATURE_R);
        }

        // How the ground rises to the east and to the north under something so wide.
        vec2 natureSlope(vec2 en, float reach) {
            float unused;
            vec2 r = vec2(reach / NATURE_R, 0.0);
            return vec2(natureGround(en + r, unused) - natureGround(en - r, unused), natureGround(en + r.yx, unused) - natureGround(en - r.yx, unused)) / (2.0 * reach);
        }

        // Depth goes by distance, as everywhere here, but is worked out per corner instead of per pixel:
        // a shader that writes its own depth cannot have hidden pixels thrown out before it runs, and in
        // a forest nearly all of them are hidden. Plants are small enough for the difference not to show.
        #ifdef DEPTH_PER_PIXEL
        out float vAway;
        #endif
        void natureProject(vec3 rel) {
            gl_Position = uViewProj * vec4(rel / NATURE_R, 1.0);
        #ifdef DEPTH_PER_PIXEL
            vAway = length(rel) / NATURE_R;
        #else
            if (uForShadow < 0.5) gl_Position.z = depthOf(length(rel) / NATURE_R) * gl_Position.w;
        #endif
        }

        // Loose stones are pieces of the rock they lie on.
        vec3 natureRockTint(vec2 en, vec3 up, float level) {
            vec3 sdV = tangentToSphere(en - pyrAnchorOff) + up * (level / NATURE_R);
            vec4 f = sampleCube(fields, up);
            float elev = level / (heightScale * NATURE_R);
            float temp = clamp(f.b - lapse * (max(0.0, elev) - max(0.0, f.r * 2.0 - 1.0)), 0.0, 1.0);
            int lvl = clamp(pyrCoverLevel(en), pyrLodBase, pyrLodTop);
            return bedrock(sdV, clamp(f.g, 0.0, 1.0), temp, pyrFire(en, lvl).x, 0.0);
        }

        // Grass is as green as the country it grows in, or a meadow would show where the blades of it stop.
        vec3 natureGrassTint(vec3 up, float level) {
            vec4 f = sampleCube(fields, up);
            float temp = clamp(f.b - lapse * (max(0.0, level / (heightScale * NATURE_R)) - max(0.0, f.r * 2.0 - 1.0)), 0.0, 1.0);
            float moisture = clamp(f.g, 0.0, 1.0);
            vec3 land = soilTint(textureLod(lut, vec2(moisture, temp), 0.0).rgb, moisture, temp, 0.0, 0.0, 0.0);
            return mix(vec3(1.0), clamp(land / vec3(0.40, 0.44, 0.21), 0.4, 2.2), 0.65);
        }

        out vec3 vAir;                  // colour of the haze in front, and how much of it
        out float vFog;
        void natureAir(vec3 rel, float level) {
            float dist = length(rel) / NATURE_R;
            vAir = hazeColor(normalize(rel));
            vFog = fogOf(dist, cameraAltitude(), level / NATURE_R);
        }
        """;

    /// <summary>Light on leaves, bark and stone. Colours are as displayed, like everywhere here.</summary>
    private const string Lighting = """

        in vec3 vAir;
        in float vFog;
        out vec4 fragColor;

        #ifdef DEPTH_PER_PIXEL
        in float vAway;
        void natureDepth() { gl_FragDepth = depthOf(vAway); }
        #else
        void natureDepth() { }
        #endif

        // Three looks at the shadow map where the ground takes nine: leaves are too restless to show it.
        float natureCast(vec3 m, vec3 n) {
            if (uSunMapOn < 0.5) return 1.0;
            for (int c = 0; c < 3; c++) {
                vec3 p = m + n * (3.6 / (2048.0 * sunBox[c].z) + 0.01);
                vec2 at = (vec2(dot(p, sunAcross), dot(p, sunAlong)) - sunBox[c].xy) * sunBox[c].z;
                float edge = max(abs(at.x), abs(at.y));
                if (edge > 0.97) continue;
                vec4 to = vec4(at * 0.5 + 0.5, float(c), min(0.5 - 0.5 * (dot(p, sunWorld) - sunDeep) * sunBox[c].w, 0.99999));
                const float R = 1.3 / 2048.0;
                float lit = (texture(sunMap, to + vec4(0.0, R, 0.0, 0.0)) + texture(sunMap, to + vec4(0.87 * R, -0.5 * R, 0.0, 0.0))
                           + texture(sunMap, to + vec4(-0.87 * R, -0.5 * R, 0.0, 0.0))) / 3.0;
                return c == 2 ? mix(lit, 1.0, smoothstep(0.8, 0.97, edge)) : lit;
            }
            return 1.0;
        }

        float natureShadow(vec3 m, vec3 n) { return sunLeft(m, natureCast(m, n)); }

        // Even in every direction, with no two neighbours alike, so a fade of a few steps looks smooth.
        // Each picture has its own, and the ones before smooth it out.
        uniform float uTurn;
        float natureDither(vec2 pixel) { return fract(52.9829189 * fract(dot(pixel + 5.588238 * uTurn, vec2(0.06711056, 0.00583715)))); }
        float natureDither() { return natureDither(gl_FragCoord.xy); }

        vec3 natureLight(vec3 albedo, float facing, float skyward, float open, float lit, float amb, float behind, vec3 moon) {
            // The sky lights the top of a crown and the light that filters through lifts its shaded side.
            float sky = amb * (0.86 + 0.26 * skyward) * (0.52 + 0.58 * open);
            float sun = (1.0 - ambient) * max(facing, 0.0) * lit * (0.62 + 0.78 * open);
            vec3 c = albedo * (sky * vec3(0.94, 1.0, 1.08) + sun * vec3(1.10, 1.04, 0.92) * daylightAt(camPos) + moon * open);
            // Leaves let light through, and it comes out yellower.
            return 1.09 * (c + albedo * vec3(1.05, 1.15, 0.45) * (behind * lit * open * 0.60 * daylightAt(camPos)));
        }
        """;

    // ---------------------------------------------------------------- near: the models themselves

    public const string NearVertexMain = Placing + """

        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec4 aNormal;      // and how much sky it sees
        layout(location = 2) in vec2 aUv;
        layout(location = 3) in vec4 aSkin;        // skin, sort, brightness
        layout(location = 4) in vec4 iAt;          // metres from the eye at sea level; scale
        layout(location = 5) in vec4 iTurn;        // turn, lean, shade, hue
        layout(location = 6) in vec4 iPlace;       // snow, crowd, wet, own number
        uniform vec4 uModel;            // the largest it measures, metres; 0 upright, 1 leaning with the ground, 2 spread over it; and up to which distance, times that size, it is drawn at the fine level and at all
        uniform float uGrass;           // 1 for grass
        uniform float uFine;            // 1 for the fine mesh, 0 for the coarse
        uniform float uShadowReach;

        out vec3 vRel, vNormal, vUp, vBody, vStone;
        out vec2 vUv;
        out float vOpen;
        flat out vec4 vSkin;            // layer, sort, snow, crowd
        out vec3 vTint;
        flat out vec2 vSpan;            // the part of the dither this copy fills

        void main() {
            vec2 en; vec3 up; float level;
            vec3 foot = natureFoot(iAt.xyz, en, up, level);
            float dist = length(foot), size = uModel.x * iAt.w;
            float fine = 1.0 - smoothstep(0.95, 1.05, dist / (uModel.z * size)), near = 1.0 - smoothstep(0.95, 1.05, dist / (uModel.w * size));
            vSpan = uFine > 0.5 ? vec2(0.0, fine) : vec2(fine, near);
            if (uForShadow > 0.5) vSpan = dist < uShadowReach ? vec2(0.0, 2.0) : vec2(0.0);

            vec3 e2 = normalize(east - up * dot(up, east)), n2 = cross(up, e2);
            vec3 stand = up;
            vec2 slope = uModel.y > 0.5 ? natureSlope(en, max(0.4, 0.45 * size)) : vec2(0.0);
            if (uModel.y < 1.5) stand = normalize(up - e2 * slope.x - n2 * slope.y);
            float c = cos(iTurn.x), s = sin(iTurn.x);
            vec3 mx = normalize(e2 * c + n2 * s - stand * dot(stand, e2 * c + n2 * s));
            stand = normalize(stand + mx * iTurn.y);
            mx = normalize(mx - stand * dot(stand, mx));
            vec3 mz = cross(mx, stand);

            vec3 out_ = (mx * aPos.x + mz * aPos.z) * iAt.w;
            vRel = foot + out_ + stand * (aPos.y * iAt.w);
            // What spreads over the ground stands upright all the same, each stalk at its own height.
            if (uModel.y > 1.5) vRel += up * clamp(dot(vec2(dot(out_, e2), dot(out_, n2)), slope), -0.7 * size, 0.7 * size);
            vNormal = mx * aNormal.x + stand * aNormal.y + mz * aNormal.z;
            vUp = up;
            vBody = aPos * iAt.w;
            vStone = aNormal.xyz;
            vUv = aUv;
            // Ground hides the light from below, and in a stand the neighbours hide it from the side.
            float high = clamp(aPos.y / max(uModel.x, 0.01), 0.0, 1.0);
            vOpen = clamp(aNormal.w, 0.0, 1.0) * mix(1.0, 0.56 + 0.44 * smoothstep(0.05, 0.75, high), iPlace.y);
            vec2 laid = laidAt(up);
            vSkin = vec4(aSkin.x, aSkin.y, max(iPlace.x, 0.70 * laid.y), iPlace.y);
            float leaf = step(0.5, aSkin.y) * step(aSkin.y, 1.5);
            vTint = vec3((aSkin.z / 128.0) * (0.84 + 0.30 * iTurn.z)) * mix(vec3(1.0), mix(vec3(0.90, 1.0, 0.92), vec3(1.14, 1.02, 0.84), iTurn.w), leaf);
            if (uGrass > 0.5) vTint *= natureGrassTint(up, level);
            if (aSkin.y > 1.5) vTint = natureRockTint(en, up, level) * (1.70 + 0.55 * iTurn.z) * mix(1.0, 0.72, iPlace.z);
            vTint *= 1.0 - 0.22 * laid.x;
            natureAir(vRel, level);
            natureProject(vRel);
            if (vSpan.y <= vSpan.x || (uCaveCount > 0 && caveClear(foot / NATURE_R))) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        }
        """;

    private const string NearCut = """

        uniform sampler2DArray plantSkins;
        // Averaging a leaf with the gaps around it takes it under the cut-off, and a tree seen from any
        // distance loses its crown. The smaller the copy, the more is let by.
        bool cutAway(vec4 skin, vec2 uv) {
            vec2 dx = dFdx(uv) * 512.0, dy = dFdy(uv) * 512.0;
            float lod = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1.0));
            return skin.a * (1.0 + 0.28 * lod) < 0.46;
        }
        """;

    public const string NearFragmentMain = Lighting + NearCut + """

        in vec3 vRel, vNormal, vUp, vBody, vStone;
        in vec2 vUv;
        in float vOpen;
        flat in vec4 vSkin;
        in vec3 vTint;
        flat in vec2 vSpan;

        void main() {
            natureDepth();
            float d = natureDither();
            if (d < vSpan.x || d >= vSpan.y) discard;
            vec3 n = normalize(vNormal), view = normalize(vRel), albedo;
            float open = vOpen, behind = 0.0, wrap = 0.0;
            if (vSkin.y > 1.5) {
                // Stone has no seams to hang a picture on: it is thrown on from three sides.
                vec3 w = pow(abs(normalize(vStone)), vec3(5.0)), p = vBody / 1.9;
                w /= w.x + w.y + w.z;
                vec4 t = texture(plantSkins, vec3(p.zy, vSkin.x)) * w.x + texture(plantSkins, vec3(p.xz, vSkin.x)) * w.y + texture(plantSkins, vec3(p.xy, vSkin.x)) * w.z;
                albedo = t.rgb * vTint;
                vec3 dp = dFdx(vRel), dq = dFdy(vRel);
                vec3 r1 = cross(dq, n), r2 = cross(n, dp);
                float det = dot(dp, r1);
                n = normalize(abs(det) * n - sign(det) * 0.05 * (dFdx(t.a) * r1 + dFdy(t.a) * r2));
                float moss = vSkin.w * smoothstep(0.35, 0.85, dot(n, vUp)) * smoothstep(0.35, 0.62, t.a + 0.12);
                albedo = mix(albedo, vec3(0.21, 0.27, 0.10), 0.75 * moss);
            } else {
                vec4 t = texture(plantSkins, vec3(vUv, vSkin.x));
                if (vSkin.y > 0.5) {
                    // A card seen on edge is a sliver that looks like nothing that grows.
                    vec3 flat_ = cross(dFdx(vRel), dFdy(vRel));
                    t.a *= smoothstep(0.04, 0.26, abs(dot(normalize(flat_ + 1e-12), view)));
                    if (cutAway(t, vUv)) discard;
                    // Whoever walks through a wood ends up inside a crown now and then, and would see nothing
                    // but needles: twigs right before the eye give way. Grass at the feet stays.
                    if (vBody.y > 0.9 && d >= smoothstep(1.2, 3.2, length(vRel))) discard;
                    wrap = 0.18;
                    behind = pow(max(dot(view, sunWorld), 0.0), 3.0) * (1.0 - max(dot(n, sunWorld), 0.0));
                } else {
                    vec3 dp = dFdx(vRel), dq = dFdy(vRel);
                    vec3 r1 = cross(dq, n), r2 = cross(n, dp);
                    float det = dot(dp, r1);
                    n = normalize(abs(det) * n - sign(det) * 0.035 * (dFdx(t.a) * r1 + dFdy(t.a) * r2));
                    float moss = vSkin.w * smoothstep(0.25, 0.8, dot(n, vUp) + 0.4 * (t.a - 0.5));
                    t.rgb = mix(t.rgb, vec3(0.20, 0.26, 0.09), 0.7 * moss);
                }
                albedo = t.rgb * vTint;
            }
            float skyward = dot(n, vUp);
            albedo = mix(albedo, vec3(0.90, 0.93, 0.97), vSkin.z * smoothstep(0.12, 0.78, skyward + 0.3 * (open - 0.6)));
            float lit = natureShadow(vRel, vUp + sunWorld);
            float facing = (dot(n, sunWorld) + wrap) / (1.0 + wrap);
            vec3 c = natureLight(albedo, facing, skyward, open, lit, ambientAt(vUp), behind, moonLight(n, vUp) + fireLight(vRel * 6371000.0, n, vUp));
            fragColor = vec4(mix(c, vAir, vFog), 1.0);
        }
        """;

    public const string NearShadowMain = NearCut + """

        in vec2 vUv;
        flat in vec4 vSkin;
        void main() {
            if (vSkin.y > 0.5 && vSkin.y < 1.5 && cutAway(texture(plantSkins, vec3(vUv, vSkin.x)), vUv)) discard;
        }
        """;

    // ---------------------------------------------------------------- far: pictures of the models

    public const string FarVertexMain = Placing + """

        layout(location = 0) in uvec4 iSown;
        // Where the tile is and half its width; its x and how many are sown in it; its y; and up. One
        // array, because every call to the driver counts when there are hundreds of tiles.
        uniform vec4 uSownTile[4];
        #define uTileAt uSownTile[0].xyz
        #define uTileX uSownTile[1].xyz
        #define uTileY uSownTile[2].xyz
        #define uTileUp uSownTile[3].xyz
        #define uTile vec2(uSownTile[0].w, uSownTile[1].w)
        uniform vec4 uReach;            // all are drawn to here; how fast they thin out beyond; and where the last ones go
        uniform vec2 uTaking;           // and the stretch over which they come in, for those that are not drawn close by
        uniform float uFollow;          // 1 for low things, which show it when they do not lie on the ground
        uniform float uSwitch;          // models are drawn up to this many times their size
        uniform float uShadowReach;
        uniform vec4 uBox[MODELS];      // radius and height for a size of 1; whether it is stone; or grass

        out vec2 vPlace;                // on the picture, 0..1
        flat out vec4 vPick;            // turn, rise, model, and how far the models have taken over
        flat out float vLod;
        flat out vec4 vLook;            // tint; snow
        flat out vec3 vSun, vMoon;      // the sun seen from the model
        out vec2 vLit;                  // sunshine that gets here; and how open it is
        flat out float vSky, vBehind;

        void main() {
            gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
            vec2 q = (vec2(iSown.x & 0xFFFFu, iSown.x >> 16) / 65535.0 * 2.0 - 1.0) * uTile.x;
            vec3 at = uTileAt + uTileX * q.x + uTileY * q.y - uTileUp * (dot(q, q) / (2.0 * NATURE_R));
            int model = int(iSown.y & 255u);
            float size = float(iSown.y >> 16) / 512.0, turn = float((iSown.y >> 8) & 255u) * (6.2831853 / 256.0);
            vec4 box = uBox[model];

            vec2 en; vec3 up; float level;
            vec3 foot = natureFoot(at, en, up, level);
            float dist = length(foot), rank = (float(gl_InstanceID) + 0.5) / uTile.y;
            float largest = max(2.0 * box.x, box.y) * size;
            float near = 1.0 - smoothstep(0.95, 1.05, dist / (uSwitch * largest));
            if (uForShadow > 0.5) near = dist < uShadowReach ? 1.0 : 0.0;
            if (near >= 1.0) return;
            if (uCaveCount > 0 && dist < 300.0 && caveClear(foot / NATURE_R)) return;

            // Fewer as they get smaller, each shrinking away in its own turn, and the rest grown to cover
            // for them. Stones are not grown.
            float keep = min(1.0, pow(uReach.x / max(dist, 1.0), uReach.y));
            float stay = clamp((keep * 1.12 - rank) / (0.12 * keep), 0.0, 1.0);
            stay *= clamp((uReach.w - dist * (0.94 + 0.12 * fract(rank * 61.8))) / (uReach.w - uReach.z), 0.0, 1.0);
            stay *= clamp((dist * (0.94 + 0.12 * fract(rank * 38.2)) - uTaking.x) / (uTaking.y - uTaking.x), 0.0, 1.0);
            if (stay <= 0.0) return;
            size *= smoothstep(0.0, 1.0, stay) * (box.z > 0.5 ? 1.0 : min(inversesqrt(keep), 1.7));

            vec3 e2 = normalize(east - up * dot(up, east)), n2 = cross(up, e2);
            vec3 mx = e2 * cos(turn) + n2 * sin(turn), mz = cross(mx, up);
            float high = box.y * size, wide = box.x * size;
            vec3 middle = foot + up * (0.5 * high);
            vec3 view = uForShadow > 0.5 ? -sunWorld : normalize(middle);
            float rise = clamp(asin(clamp(-dot(view, up), -1.0, 1.0)), 0.0, 1.35);
            vec3 side = cross(view, up);
            side = length(side) > 1e-3 ? normalize(side) : e2;
            vec3 lift = cross(side, view);
            float tall = 0.5 * high * cos(rise) + wide * sin(rise);
            vec2 corner = vec2(gl_VertexID & 1, gl_VertexID >> 1) * 2.0 - 1.0;
            vec3 rel = middle + side * (corner.x * wide) + lift * (corner.y * tall);
            if (uFollow > 0.5) {
                vec2 slope = natureSlope(en, max(0.4, wide));
                rel += up * clamp(corner.x * wide * dot(vec2(dot(side, e2), dot(side, n2)), slope), -wide, wide);
            }

            vPlace = corner * 0.5 + 0.5;
            float round = atan(-dot(view, mz), -dot(view, mx)) / 6.2831853 * TURNS;
            vPick = vec4(round, rise / RISE_STEP, float(model), near);
            float pixels = 2.0 * max(wide, tall) / max(length(rel) * uPixelAngle, 1e-6);
            vLod = clamp(log2(FRAME / max(pixels, 1.0)) - 0.25, 0.0, 5.0);
            if (uForShadow < 0.5) {
                float shade = float(iSown.z & 255u) / 255.0, hue = float((iSown.z >> 8) & 255u) / 255.0;
                float snow = float(iSown.w & 255u) / 255.0, crowd = float((iSown.w >> 8) & 255u) / 255.0, wet = float((iSown.w >> 16) & 255u) / 255.0;
                vLook = vec4(mix(vec3(0.90, 1.0, 0.92), vec3(1.14, 1.02, 0.84), hue) * (0.84 + 0.30 * shade), snow);
                if (box.w > 0.5) vLook.rgb *= natureGrassTint(up, level);
                if (box.z > 0.5) vLook.rgb = natureRockTint(en, up, level) * (1.70 + 0.55 * shade) * mix(1.0, 0.72, wet);
                vec2 laid = laidAt(up);
                vLook = vec4(vLook.rgb * (1.0 - 0.22 * laid.x), max(vLook.a, 0.70 * laid.y));
                vSun = vec3(dot(sunWorld, mx), dot(sunWorld, up), dot(sunWorld, mz));
                vMoon = moonLight(up, up);
                vBehind = pow(max(dot(view, sunWorld), 0.0), 3.0) * (box.z > 0.5 ? 0.0 : 1.0);
                vSky = ambientAt(up);
                // Light is looked up at the corners, a little up and sunward so that a tree does not stand in
                // its own shadow; between them it runs from shaded foot to sunlit top by itself.
                vec3 probe = foot + up * (high * mix(0.30, 0.95, vPlace.y)) + side * (corner.x * wide * 0.5);
                vLit.x = objectShadow(probe + sunWorld * (wide * 0.9), vec3(0.0));
                vLit.y = mix(1.0, 0.56 + 0.44 * smoothstep(0.05, 0.75, vPlace.y), crowd * cos(rise));
                natureAir(rel, level);
            } else { vLook = vec4(0.0); vSun = vMoon = vec3(0.0); vLit = vec2(0.0); vSky = vBehind = 0.0; vAir = vec3(0.0); vFog = 0.0; }
            natureProject(rel);
        }
        """;

    private const string FarPick = """

        uniform sampler2DArray plantViews;     // colour, coverage
        in vec2 vPlace;
        flat in vec4 vPick;
        flat in float vLod;

        // Two views that lie to either side of where one stands are mixed grain by grain, so that the
        // picture turns without a jump.
        vec3 viewAt(vec2 d) {
            float turn = floor(vPick.x) + step(d.x, smoothstep(0.25, 0.75, fract(vPick.x)));
            float rise = floor(vPick.y) + step(d.y, smoothstep(0.25, 0.75, fract(vPick.y)));
            vec2 cell = vec2(mod(turn, TURNS), min(rise, RISES - 1.0));
            const float pad = PAD / FRAME;
            return vec3((cell + pad + vPlace * (1.0 - 2.0 * pad)) / vec2(TURNS, RISES), vPick.z);
        }
        """;

    public const string FarFragmentMain = Lighting + FarPick + """

        uniform sampler2DArray plantFaces;     // which way it faces, how open it is
        flat in vec4 vLook;
        flat in vec3 vSun, vMoon;
        in vec2 vLit;
        flat in float vSky, vBehind;

        void main() {
            natureDepth();
            float d = natureDither();
            if (d < vPick.w) discard;
            vec3 at = viewAt(vec2(natureDither(gl_FragCoord.yx + vec2(31.0, 67.0)), natureDither(gl_FragCoord.xy + vec2(113.0, 19.0))));
            vec4 c = textureLod(plantViews, at, vLod);
            if (c.a < mix(0.46, 0.27, min(vLod * 0.33, 1.0))) discard;
            vec4 face = textureLod(plantFaces, at, max(vLod - 1.0, 0.0));
            vec3 n = normalize(face.xyz * 2.0 - 1.0 + vec3(0.0, 1e-3, 0.0));
            float open = face.a * vLit.y;
            vec3 albedo = mix(c.rgb * vLook.rgb, vec3(0.90, 0.93, 0.97), vLook.a * smoothstep(0.12, 0.78, n.y + 0.3 * (open - 0.6)));
            float facing = (dot(n, vSun) + 0.18) / 1.18;
            vec3 lit = natureLight(albedo, facing, n.y, open, vLit.x, vSky, vBehind * (1.0 - max(facing, 0.0)), vMoon);
            fragColor = vec4(mix(lit, vAir, vFog), 1.0);
        }
        """;

    public const string FarShadowMain = FarPick + """

        void main() {
            if (textureLod(plantViews, viewAt(vec2(0.5)), 0.0).a < 0.40) discard;
        }
        """;

    /// <summary>The numbers the far shaders need before anything else.</summary>
    public static string FarNumbers(int models) => $"""

        #define MODELS {models}
        #define TURNS {Turns}.0
        #define RISES {Rises}.0
        #define RISE_STEP {RiseStep.ToString("0.0######", System.Globalization.CultureInfo.InvariantCulture)}
        #define FRAME {NatureImpostors.Frame}.0
        #define PAD {NatureImpostors.Pad}.0

        """;

    // ---------------------------------------------------------------- taking the pictures

    public const string BakeVertex = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec4 aNormal;
        layout(location = 2) in vec2 aUv;
        layout(location = 3) in vec4 aSkin;
        uniform vec2 uBox;              // radius, height
        uniform vec2 uView;             // turn and rise, radians
        uniform float uInset;
        out vec3 vBody, vNormal;
        out vec2 vUv;
        out float vOpen, vBright;
        flat out vec2 vSkin;
        void main() {
            vec3 toEye = vec3(cos(uView.x) * cos(uView.y), sin(uView.y), sin(uView.x) * cos(uView.y));
            vec3 side = normalize(cross(-toEye, vec3(0.0, 1.0, 0.0))), lift = cross(side, -toEye);
            vec3 p = aPos - vec3(0.0, 0.5 * uBox.y, 0.0);
            float tall = 0.5 * uBox.y * cos(uView.y) + uBox.x * sin(uView.y), deep = uBox.x + uBox.y;
            gl_Position = vec4(vec2(dot(p, side) / uBox.x, dot(p, lift) / tall) * uInset, -dot(p, toEye) / deep, 1.0);
            vBody = aPos; vNormal = aNormal.xyz; vUv = aUv; vOpen = aNormal.w; vSkin = aSkin.xy; vBright = aSkin.z / 128.0;
        }
        """;

    public const string BakeFragment = """
        #version 330 core
        in vec3 vBody, vNormal;
        in vec2 vUv;
        in float vOpen, vBright;
        flat in vec2 vSkin;
        uniform sampler2DArray plantSkins;
        uniform float uWhole;           // 1 to paint the cards whole, for something to fill the gaps with
        layout(location = 0) out vec4 colour;
        layout(location = 1) out vec4 face;
        void main() {
            vec4 t;
            if (vSkin.y > 1.5) {
                vec3 w = pow(abs(normalize(vNormal)), vec3(5.0)), p = vBody / 1.9;
                w /= w.x + w.y + w.z;
                t = texture(plantSkins, vec3(p.zy, vSkin.x)) * w.x + texture(plantSkins, vec3(p.xz, vSkin.x)) * w.y + texture(plantSkins, vec3(p.xy, vSkin.x)) * w.z;
            } else t = texture(plantSkins, vec3(vUv, vSkin.x));
            if (vSkin.y > 0.5 && vSkin.y < 1.5 && uWhole < 0.5 && t.a < 0.45) discard;
            colour = vec4(t.rgb * vBright, 1.0);
            face = vec4(normalize(vNormal) * 0.5 + 0.5, clamp(vOpen, 0.0, 1.0));
        }
        """;

    /// <summary>Four by four samples to one, leaves counting and gaps not.</summary>
    public const string ShrinkFragment = """
        #version 330 core
        uniform sampler2D big;
        uniform sampler2D bigCover;
        uniform int uTimes;
        uniform float uPlain;           // 1 to keep the average of alpha as it is instead of coverage
        layout(location = 0) out vec4 small;
        void main() {
            ivec2 at = ivec2(gl_FragCoord.xy) * uTimes;
            vec4 sum = vec4(0.0), all = vec4(0.0);
            float cover = 0.0;
            for (int y = 0; y < uTimes; y++) for (int x = 0; x < uTimes; x++) {
                vec4 t = texelFetch(big, at + ivec2(x, y), 0);
                float w = texelFetch(bigCover, at + ivec2(x, y), 0).a;
                sum += t * w; all += t; cover += w;
            }
            float n = float(uTimes * uTimes);
            vec4 c = cover > 0.01 ? sum / cover : all / n;
            small = vec4(c.rgb, uPlain > 0.5 ? c.a : cover / n);
        }
        """;

    // ---------------------------------------------------------------- the map of woods and swamps

    /// <summary>Fills one level of the map. Needs the renderer's frame and noise, and <see cref="Rendering.Nature.Woodland.Glsl"/>.</summary>
    public const string MapMain = """

        layout(location = 0) out vec4 result;      // wooded; kind of trees; wet; age
        uniform vec2  genCentre, genAnchorOff;
        uniform float genExtent;
        uniform int   genLevel, genRes;
        uniform float lapse;
        uniform sampler2DArray heights, coasts, coverMap, wayMap, inlandMap;
        uniform int   uWorkedLevels;               // levels that have maps of fields, roads and water
        uniform vec4  uSwamps[64];                 // east and north of the camera, radius
        uniform int   uSwampCount;

        float heightAt(ivec2 p) { return texelFetch(heights, ivec3(clamp(p, ivec2(0), ivec2(genRes - 1)), genLevel), 0).r; }

        void main() {
            ivec2 p = ivec2(gl_FragCoord.xy);
            float z = heightAt(p), texel = 2.0 * genExtent / float(genRes) * EARTH_M;
            result = vec4(0.0, 0.0, 0.0, 0.5);
            if (z < 0.0) return;
            vec2 en = genCentre + (gl_FragCoord.xy / float(genRes) * 2.0 - 1.0) * genExtent;
            vec3 sd = tangentToSphere(en - genAnchorOff), dirW = normalize(camPos + sd);
            int k = clamp(int(32.0 / texel + 0.5), 1, 24);
            float slope = length(vec2(heightAt(p + ivec2(k, 0)) - heightAt(p - ivec2(k, 0)), heightAt(p + ivec2(0, k)) - heightAt(p - ivec2(0, k))))
                        * heightScale * EARTH_M / (2.0 * float(k) * texel);
            vec4 coast = texelFetch(coasts, ivec3(p, genLevel), 0), f = sampleCube(fields, dirW);
            float m = clamp(f.g, 0.0, 1.0), t = clamp(f.b - lapse * (max(0.0, z) - max(0.0, f.r * 2.0 - 1.0)), 0.0, 1.0);
            float share = woodShare(t, m, slope, coast.x, coast.y, coast.z + coast.w, sampleCube(rivers, dirW).r);
            vec3 wood = share > 0.004 ? woodland(sd, share, texel) : vec3(0.0);

            float wet = 0.0;
            vec2 at = (en - genAnchorOff) * EARTH_M;
            float ragged = -9.0;
            for (int i = 0; i < uSwampCount; i++) {
                float away = length(at - uSwamps[i].xy) / uSwamps[i].z;
                if (away > 1.6) continue;
                if (ragged < -8.0) ragged = texel < 60.0 ? woodPatches(sd, 7, 5.0) : 0.0;
                wet = max(wet, 1.0 - smoothstep(0.72, 1.10, away + 0.17 * ragged));
            }
            wet *= smoothstep(25.0, 75.0, coast.x);     // the beach is sand
            float cover = wood.x * (1.0 - 0.75 * wet);
            if (genLevel < uWorkedLevels) {
                // The map of fields and paving is finer than this one.
                int finer = max(textureSize(coverMap, 0).x / genRes, 1);
                float field = 0.0;
                for (int i = 0; i < finer * finer; i++)
                    if (texelFetch(coverMap, ivec3(p * finer + ivec2(i % finer, i / finer), genLevel), 0).a > 0.0) field = 1.0;
                float way = texelFetch(wayMap, ivec3(p, genLevel), 0).r, deep = texelFetch(inlandMap, ivec3(p, genLevel), 0).r;
                cover *= (1.0 - field) * (1.0 - smoothstep(0.05, 0.4, way)) * (1.0 - smoothstep(-0.6, -0.1, deep));
                wet *= 1.0 - field;
            }
            float broad = 1.0 - smoothstep(-0.25, 0.25, woodThreshold(woodConifers(t, m)) - wood.z);
            result = vec4(cover, mix(0.5 * broad, 1.0, woodTropical(t, m)), wet, 0.5 + 0.18 * wood.y);
        }
        """;

    // ---------------------------------------------------------------- the ground under all this

    /// <summary>Reading that map. Needs GroundGlsl.Maps before it.</summary>
    public const string Map = """

        uniform sampler2DArray natureMap;
        uniform float uNatureOn;
        vec4 natureAt(vec2 en, int lvl) {
            return uNatureOn < 0.5 ? vec4(0.0, 0.0, 0.0, 0.5) : textureLod(natureMap, vec3(groundUv(en, lvl), float(lvl)), 0.0);
        }
        """;

    /// <summary>Litter, moss and mud close by; farther off than trees are drawn, the tops of the trees.</summary>
    public const string Floor = Map + """

        uniform vec2 uCanopy;       // metres over which the drawn trees hand over to the painted ones

        /// Leaves lying about, one to a cell and not in every one: how much of a leaf is here, and which leaf.
        vec2 fallen(vec2 m, float cell, float share, float blur) {
            vec2 p = m / cell;
            ivec2 i = ivec2(floor(p));
            float own = ghash(i), turn = 6.2831853 * ghash(i + ivec2(37, 11));
            if (own > share) return vec2(0.0);
            vec2 d = p - vec2(i) - 0.5 - 0.22 * (vec2(ghash(i + ivec2(5, 71)), ghash(i + ivec2(83, 3))) - 0.5);
            d = vec2(d.x * cos(turn) + d.y * sin(turn), d.y * cos(turn) - d.x * sin(turn));
            // Pointed at both ends, and darker along the rib.
            float half_ = 0.19 * (1.0 - 6.6 * d.x * d.x), edge = blur / cell;
            return vec2((1.0 - smoothstep(half_ - edge, half_ + edge, abs(d.y))) * (0.72 + 0.28 * smoothstep(0.0, 0.05, abs(d.y))), fract(own * 57.31));
        }

        void natureFloor(vec2 en, int lvl, float distM, float acrossM, float pixM, float bare, vec3 up, vec3 e2, vec3 n2, inout vec3 color, inout vec3 n, inout float hid, inout vec3 laidOn) {
            vec4 w = natureAt(en, lvl);
            if (w.r < 0.004 && w.b < 0.004) {
                w.r = 0.0;
                if (uNatureOn < 0.5) return;
            }
            // Soil and leaves hide the rock on all but the steepest slopes.
            float rise = dot(n, up), cliff = bare * smoothstep(0.60, 1.05, sqrt(max(1.0 - rise * rise, 0.0)) / max(rise, 0.05));
            float wood = w.r * (1.0 - 0.8 * cliff), conifer = 1.0 - smoothstep(0.1, 0.4, w.g), jungle = smoothstep(0.6, 0.9, w.g);
            vec2 m = groundM(en);
            float far = smoothstep(uCanopy.x, uCanopy.y, distM);

            // ---- the forest floor ----
            if (wood > 0.004 && far < 1.0) {
                float patch_ = mix(0.5, gwave(m / 5.3 + 11.0).x * 0.65 + gwave(m / 1.7).x * 0.35, 1.0 - smoothstep(1.0, 4.0, pixM));
                float grain = (gwave(m / 0.19).x + gwave(m / 0.075 + 3.0).x - 1.0) * (1.0 - smoothstep(0.03, 0.20, pixM));
                vec3 litter = mix(mix(vec3(0.38, 0.29, 0.155), vec3(0.32, 0.23, 0.13), conifer), vec3(0.29, 0.215, 0.11), jungle);
                vec3 moss = mix(vec3(0.30, 0.36, 0.12), vec3(0.235, 0.31, 0.105), max(conifer, jungle));
                float moss_ = smoothstep(0.42, 0.66, patch_ + 0.10 * grain);
                vec3 ground = mix(litter, moss, moss_) * (1.0 + 0.55 * grain);
                // Single leaves, from last year's to this week's. Under conifers there are only needles.
                float close = (1.0 - smoothstep(0.008, 0.030, acrossM)) * (1.0 - 0.85 * conifer);
                if (close > 0.01) {
                    float many = 0.75 - 0.5 * moss_;
                    for (int i = 0; i < 3; i++) {
                        float cell = 0.085 - 0.017 * float(i);
                        vec2 leaf = fallen(mat2(0.80, 0.60, -0.60, 0.80) * m * (1.0 + 0.11 * float(i)) + 3.7 * float(i), cell, many, 0.7 * acrossM);
                        vec3 dry = mix(vec3(0.27, 0.17, 0.09), mix(vec3(0.50, 0.35, 0.17), vec3(0.47, 0.25, 0.10), fract(leaf.y * 9.7)), leaf.y);
                        ground = mix(ground, dry * mix(1.0, 0.75, jungle), 0.85 * leaf.x * close);
                    }
                }
                color = mix(color, ground, 0.88 * wood);
                hid = max(hid, 0.88 * wood);
                laidOn = mix(laidOn, vec3(0.0, 1.0, 0.0), 0.88 * wood);
                // Beyond the shadow maps the trees still keep the light off it.
                color *= 1.0 - 0.42 * wood * smoothstep(550.0, 1000.0, distM);
            }

            // ---- swamp: black peat, moss, straw-coloured sedge ----
            if (w.b > 0.01) {
                float a = gwave(m / 13.0).x, b = mix(0.5, gwave(m / 3.1 + 5.0).x, 1.0 - smoothstep(0.8, 3.0, pixM)), c = (gwave(m / 0.33).x - 0.5) * (1.0 - smoothstep(0.06, 0.3, pixM));
                float broad = gwave(m / 71.0 + 2.0).x, lie = 0.40 * a + 0.35 * b + 0.25 * broad;
                vec3 bog = mix(vec3(0.185, 0.135, 0.070), vec3(0.270, 0.300, 0.085), smoothstep(0.36, 0.50, lie));
                bog = mix(bog, vec3(0.440, 0.370, 0.140), 0.75 * smoothstep(0.52, 0.66, lie + 0.10 * (b - a))) * (1.0 + 0.7 * c);
                float into = smoothstep(0.08, 0.55, w.b + 0.35 * (a - 0.5)) * (1.0 - cliff);
                color = mix(color, bog, into);
                hid = max(hid, into);
                // Water stands in the lowest places: black from above, the colour of the sky from the side.
                float sheet = smoothstep(0.415, 0.385, lie + 0.05 * c) * smoothstep(0.50, 0.85, w.b) * smoothstep(0.978, 0.994, dot(n, up)) * into;
                float glance = 1.0 - clamp(acrossM / max(pixM, 1e-6), 0.0, 1.0);
                color = mix(color, mix(vec3(0.050, 0.043, 0.030), vec3(0.40, 0.49, 0.61), 0.03 + 0.97 * pow(glance, 4.0)), 0.94 * sheet);
                n = normalize(mix(n, up, sheet));
            }

            // ---- woods too far off to draw tree by tree ----
            float texelM = pyrSpacingOf(lvl) * 6371000.0;
            if (texelM < 60.0) {
                // The edge of a wood towards the sun is bright, and on the other side it throws a shadow.
                vec2 toSun = vec2(dot(sunWorld, e2), dot(sunWorld, n2));
                float high = max(dot(sunWorld, up), 0.16), across = max(length(toSun), 1e-3);
                float sunward = natureAt(en + toSun / across * min(15.0 * across / high, 70.0) / 6371000.0, lvl).r;
                float strong = smoothstep(500.0, 1100.0, distM) * smoothstep(0.0, 0.10, dot(sunWorld, up));
                color *= 1.0 - 0.45 * strong * max(sunward - w.r, 0.0);
                n = normalize(n + (e2 * toSun.x + n2 * toSun.y) / across * (0.55 * strong * far * max(wood - sunward, 0.0)));
            }
            if (w.r > 0.004 && far > 0.0) {
                wood = w.r;     // a crown hides the rock its tree stands on
                // Trees stand up, so a low view shows more of them than it would of a pattern on the ground.
                float pixT = sqrt(pixM * acrossM);
                vec3 crown = gwave(m / 8.5 + 40.0), stand = gwave(m / 47.0), wide = gwave(m / 170.0 + 9.0), region = gwave(m / 640.0 + 21.0);
                float seeCrown = 1.0 - smoothstep(2.0, 7.0, pixT), seeStand = 1.0 - smoothstep(12.0, 45.0, pixT), seeWide = 1.0 - smoothstep(50.0, 170.0, pixT), seeRegion = 1.0 - smoothstep(200.0, 600.0, pixT);
                vec3 leaves = mix(mix(vec3(0.224, 0.274, 0.074), vec3(0.128, 0.170, 0.055), conifer), vec3(0.150, 0.228, 0.060), jungle);
                float shade = 1.0 + 0.90 * (crown.x - 0.55) * seeCrown + 0.62 * (stand.x - 0.5) * seeStand + 0.42 * (wide.x - 0.5) * seeWide
                            + 0.30 * (region.x - 0.5) * seeRegion + 0.45 * (w.a - 0.5);
                leaves *= shade * mix(vec3(1.0), vec3(1.10, 1.01, 0.88), (stand.x * seeStand + wide.x * seeWide) * 0.5);
                color = mix(color, leaves, far * smoothstep(0.0, 0.85, wood));
                hid = max(hid, far * smoothstep(0.0, 0.85, wood));
                n = normalize(n - (e2 * crown.y + n2 * crown.z) * (0.42 * seeCrown * far * wood) - (e2 * stand.y + n2 * stand.z) * (0.20 * seeStand * far * wood));
            }
        }
        """;
}
