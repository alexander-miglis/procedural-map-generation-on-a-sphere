namespace PlanetGen.App;

/// <summary>Shaders of the caves: the hole in the terrain, the rock around and inside it, and the water.</summary>
internal static class CaveGlsl
{
    public const int Most = 8;

    /// <summary>
    /// The mouths near the camera, for the passes that have to know about them. Needs PyramidGlsl.
    /// Everything is in metres from the eye, worked out in doubles on the processor.
    /// </summary>
    public const string Mouths = """

        uniform int   uCaveCount;
        uniform vec4  uCaveA[8];   // from the eye to the threshold; half the mouth's width
        uniform vec4  uCaveB[8];   // unit vector going in; the mouth's height
        uniform vec4  uCaveC[8];   // fall of the floor going in, the cut's two ends, how open: 0 painted, 1 cut
        uniform vec4  uCaveD[8];   // a hollow: metres in, radius, depth; how much narrower the mouth is at its top
        uniform vec4  uCaveE[8];   // the threshold in the pyramid's frame, its height above the sea, room to keep clear
        uniform float uCaveEye;    // metres above the sea the distances were taken from

        /// Height of the drawn mesh of one ring.
        float caveGround(vec2 en, int lvl) { return pyrMeshElev(en, lvl, pyrCentre[lvl]) * heightScale * 6371000.0; }

        /// Where the ground has to make way for a cave: 1 to be cut, below that only darkened.
        /// rel is from the eye in planet radii, lvl the ring being drawn.
        float caveHole(vec3 rel, vec3 up, int lvl, out float dark) {
            dark = 0.0;
            vec3 m = rel * 6371000.0 - camPos * (uCaveEye - cameraAltitude() * 6371000.0);
            for (int i = 0; i < 8; i++) {
                if (i >= uCaveCount) break;
                vec3 p = m - uCaveA[i].xyz;
                float d2 = dot(p, p);
                if (d2 > 2500.0) continue;
                // The rings further out are coarser. The mouth goes up and down with what is drawn.
                float y = dot(p, up) - (caveGround(uCaveE[i].xy, lvl) - uCaveE[i].z) * step(0.5, float(lvl));
                float z = dot(p, uCaveB[i].xyz), h = y + uCaveC[i].x * max(z, 0.0), tall = uCaveB[i].w;
                float x2 = max(d2 - dot(p, up) * dot(p, up) - z * z, 0.0);
                float inside = 0.0;
                // The teeth of a coarse mesh reach further in than those of a fine one.
                float to = uCaveC[i].z + (lvl > 0 ? 1.5 * exp2(float(lvl)) : 0.0);
                if (z > uCaveC[i].y && z < to && h > (z < 0.6 ? 0.1 : -0.4)) {
                    float half_ = uCaveA[i].w * (1.0 - uCaveD[i].w * clamp(h / tall, 0.0, 1.0)) + 0.8;
                    float v = max(h, 0.0) / (tall + 0.8);
                    inside = x2 / (half_ * half_) + v * v < 1.0 ? 1.0 : 0.0;
                }
                if (uCaveD[i].y > 0.0) {
                    float a = z - uCaveD[i].x, r = uCaveD[i].y + 0.4, b = (y - 0.8) / (uCaveD[i].z + 1.2);
                    if ((x2 + a * a) / (r * r) + b * b < 1.0) inside = 1.0;
                }
                if (inside > 0.5) {
                    if (uCaveC[i].w > 0.999) return 1.0;
                    dark = max(dark, uCaveC[i].w);
                }
            }
            return 0.0;
        }

        /// Whether a point is where the way in has to be kept clear of plants.
        bool caveClear(vec3 rel) {
            vec3 m = rel * 6371000.0 - camPos * (uCaveEye - cameraAltitude() * 6371000.0);
            for (int i = 0; i < 8; i++) {
                if (i >= uCaveCount) break;
                vec3 p = m - uCaveA[i].xyz - uCaveB[i].xyz * (uCaveD[i].y > 0.0 ? uCaveD[i].x : -3.0);
                if (dot(p, p) < uCaveE[i].w * uCaveE[i].w) return true;
            }
            return false;
        }

        /// How much of the light the sea still has where it runs in under an arch.
        float caveShade(vec3 rel) {
            vec3 m = rel * 6371000.0 - camPos * (uCaveEye - cameraAltitude() * 6371000.0);
            float light = 1.0;
            for (int i = 0; i < 8; i++) {
                if (i >= uCaveCount) break;
                vec3 p = m - uCaveA[i].xyz;
                float d2 = dot(p, p);
                if (d2 > 2500.0 || uCaveC[i].w < 0.999) continue;
                float z = dot(p, uCaveB[i].xyz), x = sqrt(max(d2 - z * z, 0.0));
                light = min(light, mix(1.0, 0.30, smoothstep(-2.0, 9.0, z) * (1.0 - smoothstep(uCaveA[i].w, uCaveA[i].w + 3.0, x))));
            }
            return light;
        }
        """;

    /// <summary>What the eye's height is taken to be when it is under the ground.</summary>
    public const string VertexMain = """

        layout(location = 0) in vec3 aPos;     // metres on the cave's axes: right, up, in
        layout(location = 1) in vec4 aNormal;  // w: what it is made of
        layout(location = 2) in vec4 aLight;   // open sky, light off the walls (both as square roots), wet, follows the ground
        layout(location = 3) in float aGround; // height of the ground it was built on
        layout(location = 4) in vec2 aAlong;   // metres in from the mouth; 1 outside, 0 under the roof

        uniform mat4 uViewProj;
        uniform vec3 uAt;                      // from the eye to the threshold, metres
        uniform vec3 uRight, uUp, uIn;
        uniform float uLevel0;                 // the threshold's height above the sea
        uniform float uRise;                   // 1 close by; the outside sinks into the ground as it goes to 0
        uniform float uCaveEye;

        out vec3 vRel, vLocal, vNormal;
        out vec4 vLight;
        out float vAlong;
        out float vOut;                        // 1 outside, 0 under the roof
        out vec2 vMottle;                      // the ground's own mottling: broad, and grit where it shows
        flat out int vStuff;
        uniform int uMatOct;

        void main() {
            vec3 at = uAt + uRight * aPos.x + uUp * aPos.y + uIn * aPos.z;
            float shift = 0.0;
            if (aLight.w > 0.0) {
                vec3 sd = (at + camPos * uCaveEye) / 6371000.0;
                vec2 t = vec2(dot(sd, east), dot(sd, north));
                vec2 en = pyrAnchorOff + t * (1.0 + dot(t, t) / 6.0);
                int lvl = pyrLodBase;
                while (lvl < pyrLodTop) {
                    vec2 d = abs(en - pyrCentre[lvl]);
                    if (max(d.x, d.y) <= pyrExtentOf(lvl)) break;
                    lvl++;
                }
                vec2 ring = abs(en - pyrCentre[lvl]) / pyrExtentOf(lvl);
                float morph = lvl < pyrLodTop ? clamp((max(ring.x, ring.y) - 0.8) / 0.2, 0.0, 1.0) : 0.0;
                float e = pyrMeshElev(en, lvl, pyrCentre[lvl]);
                if (morph > 0.0) e = mix(e, pyrMeshElev(en, lvl + 1, pyrCentre[lvl]), morph);
                shift = (clamp(e * heightScale * 6371000.0 - uLevel0 - aGround, -12.0, 12.0) - 4.0 * (1.0 - uRise)) * aLight.w;
            }
            at += uUp * shift + camPos * (uCaveEye - cameraAltitude() * 6371000.0);
            vRel = at / 6371000.0;
            vLocal = aPos;
            vNormal = aNormal.xyz;
            vStuff = int(aNormal.w * 127.0 + 0.5);
            vLight = aLight;
            vAlong = aAlong.x;
            vOut = aAlong.y;
            vec3 sdM = vRel - camPos * dot(vRel, camPos);
            vMottle = vec2(bandNoise(sdM, uMatOct, 3, 0.5), aAlong.y > 0.0 ? bandNoise(sdM, uMatOct + 5, 3, 0.5) : 0.0);
            gl_Position = uViewProj * vec4(vRel, 1.0);
        }
        """;

    public const string FragmentMain = """

        out vec4 fragColor;
        in vec3 vRel, vLocal, vNormal;
        in vec4 vLight;
        in float vAlong;
        in float vOut;
        in vec2 vMottle;
        flat in int vStuff;

        uniform vec3 uRight, uUp, uIn;
        uniform float uPixelAngle;
        uniform int uMacroLevel;
        uniform int uKind;          // CaveKind
        uniform vec4 uCountry;      // moisture, temperature, ash, lamp

        /// Lumps, breaks and grain of the rock: a height in metres and its slope. What a pixel cannot hold fades out.
        vec4 relief(vec3 p, float px, float sharp) {
            vec4 sum = vec4(0.0);
            float w = 1.0 - smoothstep(0.30, 0.90, px);
            if (w > 0.0) {
                vec4 n = noised(vec3(300.0), p * 0.85);
                // Folded noise has creases, and creases read as breaks in stone.
                float s = mix(1.0, n.x < 0.0 ? -1.0 : 1.0, sharp);
                sum += w * 0.26 * s * vec4(n.x, n.yzw * 0.85);
            }
            w = 1.0 - smoothstep(0.10, 0.30, px);
            if (w > 0.0) {
                vec4 n = noised(vec3(320.0), p * 2.6);
                float s = mix(1.0, n.x < 0.0 ? -1.0 : 1.0, 0.55 * sharp);
                sum += w * 0.070 * s * vec4(n.x, n.yzw * 2.6);
            }
            w = 1.0 - smoothstep(0.03, 0.09, px);
            if (w > 0.0) {
                vec4 n = noised(vec3(340.0), p * 8.3);
                sum += w * 0.017 * vec4(n.x, n.yzw * 8.3);
            }
            return sum;
        }

        vec2 groundSlope(vec2 en, int lvl) {
            float s = pyrSpacingOf(lvl);
            return vec2(pyrElev(en + vec2(s, 0.0), lvl) - pyrElev(en - vec2(s, 0.0), lvl),
                        pyrElev(en + vec2(0.0, s), lvl) - pyrElev(en - vec2(0.0, s), lvl)) * heightScale / (2.0 * s);
        }

        void main() {
            vec3 relX = dFdx(vRel), relY = dFdy(vRel);
            float dist = length(vRel);
            gl_FragDepth = depthOf(dist);
            vec3 view = vRel / dist;
            float px = dist * uPixelAngle * 6371000.0;
            vec3 flat_ = normalize(vNormal);
            bool drip = vStuff == 1, block = vStuff == 2, sea = uKind == 1, lava = uKind == 5;
            bool limy = uKind == 3 || uKind == 4;
            float deep = smoothstep(0.0, 9.0, vAlong) * (1.0 - vOut);

            vec3 stretch = drip ? vec3(2.2, 0.35, 2.2) : lava && !block ? vec3(0.45, 1.0, 0.45) : vec3(1.0);
            float strength = drip ? 0.30 : lava ? 0.65 : 1.0;
            vec4 rough = relief(vLocal * stretch, px, drip ? 0.0 : limy || lava ? 0.45 : 1.0) * strength;
            vec3 slope = rough.yzw * stretch;
            slope -= flat_ * dot(slope, flat_);
            vec3 nl = normalize(flat_ - slope * 0.9);
            vec3 n = normalize(uRight * nl.x + uUp * nl.y + uIn * nl.z);
            vec3 smooth_ = normalize(uRight * flat_.x + uUp * flat_.y + uIn * flat_.z);

            vec3 sdM = vRel - camPos * dot(vRel, camPos);
            float broad = vMottle.x;
            float own = 0.75 * gnoiseV(vec3(360.0), vLocal * 0.55) + 0.5 * gnoiseV(vec3(380.0), vLocal * 1.7) * (1.0 - smoothstep(0.1, 0.4, px));
            float level = smoothstep(0.45, 0.85, abs(flat_.y));
            float moisture = uCountry.x, temp = uCountry.y;
            // The hill's own photograph, laid as it is laid outside, so the mouth is cut from one stone.
            float ash = ashAt(uCountry.z, broad, 0.0);
            vec3 sdV = sdM + uUp * (cameraAltitude() + dot(vRel, uUp));
            int typeA, typeB;
            rockTypes(sdV, moisture, temp, uCountry.z, vec2(0.0, 700.0 * broad), typeA, typeB);
            vec3 tint = mix(rockTint(typeA, broad), cinderTint(uCountry.z, broad), ash), rock = tint;
            RockTexel photo = RockTexel(vec3(1.0), 0.0, vec3(0.0));
            vec3 lumps = vec3(0.0);
            if (uRockOn > 0.5) {
                RockPlace place = rockPlace(vRel, normalize(camPos + sdM), smooth_, px, cameraAltitude(), vec3(0.0), relX, relY);
                photo = rockAt(typeA, place);
                lumps = rockToWorld(place, photo.slope);
                rock *= photo.shade;
            }
            // The mask that says where limestone is runs a little wider than its colour does.
            if (limy) rock = mix(rock, vec3(0.74, 0.70, 0.61) * photo.shade, 0.55 * deep);
            vec3 color = rock * (1.0 + 0.22 * own + 0.7 * rough.x);

            // Beds: each its own shade, parted by a broken dark line.
            if (!lava && !drip) {
                float bed = vLocal.y * 0.62 + 1.3 * gnoiseV(vec3(410.0), vec3(vLocal.x * 0.10, vLocal.y * 0.35, vLocal.z * 0.10)) + 0.12 * own;
                float line = abs(fract(bed) - 0.5) * 2.0;
                color *= 1.0 - 0.30 * smoothstep(-0.1, 0.4, own) * smoothstep(0.60, 1.0, line) * (1.0 - smoothstep(0.1, 0.5, px)) * (1.0 - level);
                color *= 1.0 + 0.10 * hash3(vec3(floor(bed), 7.0, 3.0)).x * (1.0 - level);
            }
            if (lava && !block) {
                // Glazed walls, near black and rusty, with flow lines along them.
                vec3 glaze = mix(vec3(0.25, 0.225, 0.22), vec3(0.42, 0.26, 0.18), smoothstep(-0.2, 0.7, own + 0.6 * broad));
                float flow = gnoiseV(vec3(430.0), vec3(vAlong * 0.10, vLocal.y * 5.0, 3.0));
                color = mix(color, glaze * mix(vec3(1.0), photo.shade, 0.6) * (1.0 + 0.45 * flow * (1.0 - smoothstep(0.05, 0.2, px))), deep);
            }
            if (drip || limy) {
                // Flowstone: cream and ochre, running down the walls from the cracks.
                float runs = gnoiseV(vec3(450.0), vec3(vLocal.x * 0.8, vLocal.y * 0.13, vLocal.z * 0.8));
                vec3 stone = mix(vec3(0.82, 0.75, 0.62), vec3(0.66, 0.47, 0.30), smoothstep(-0.25, 0.45, runs + 0.4 * own));
                stone *= 0.95 + 0.30 * own;
                if (drip) stone *= 0.92 + 0.25 * gnoiseV(vec3(470.0), vec3(vLocal.x * 2.0, vLocal.y * 9.0, vLocal.z * 2.0)) * (1.0 - smoothstep(0.02, 0.07, px));
                color = mix(color, stone, drip ? 0.88 : 0.50 * deep * smoothstep(0.0, 0.4, runs) * (1.0 - 0.5 * level));
            }
            // Floors gather silt and sand.
            float floorish = smoothstep(0.55, 0.90, nl.y) * (vStuff == 0 ? 1.0 : 0.0);
            vec3 silt = sea ? mix(beachColor.rgb, vec3(0.62, 0.55, 0.44), 0.5) : lava ? vec3(0.21, 0.18, 0.17) : mix(rock * 0.75, vec3(0.42, 0.34, 0.26), 0.55);
            color = mix(color, silt * (1.0 + 0.5 * own), floorish * deep * (lava ? 0.7 : 0.8) * smoothstep(-0.35, 0.25, own + 0.2));

            float moss = (1.0 - smoothstep(1.0, 14.0, vAlong)) * smoothstep(0.45, 0.75, moisture) * smoothstep(0.3, 0.45, temp) * smoothstep(0.05, 0.4, own + 0.25 * nl.y) * (lava || sea ? 0.0 : 1.0);
            color = mix(color, vec3(0.20, 0.27, 0.11), 0.5 * moss);

            // Dripstone and silt lie over the lumps of it.
            lumps *= uRockRelief * (drip ? 0.0 : 1.0 - 0.8 * floorish * deep) * (1.0 - 0.5 * moss);

            vec2 en = pyrAnchorOff + vec2(dot(sdM, east), dot(sdM, north));
            if (vOut > 0.0) {
                // Out of doors whatever is not bare rock looks like the ground around it, by the terrain's own rule.
                int lvl = pyrLevelAt(en, 0.0);
                float far = length(groundSlope(en, clamp(max(lvl, uMacroLevel), pyrLodBase, pyrLodTop)));
                float near = length(groundSlope(en, max(lvl, min(uMacroLevel, 3))));
                vec4 arch = sampleCube(archetypes, normalize(camPos + sdM));
                float bias = 0.30 - 0.16 * (arch.x + arch.w) + 0.10 * arch.y;
                float bare = max(smoothstep(bias, bias + 0.30, far), smoothstep(0.62, 1.05, near + 0.5 * broad));
                bare = max(bare, ash);
                vec3 ground = soilTint(textureLod(lut, vec2(moisture, temp), 0.0).rgb * (1.0 + 0.30 * broad + 0.25 * vMottle.y), moisture, temp, bare, far, broad);
                vec3 terrain = tint * photo.shade;
                ground = mix(ground, terrain, smoothstep(0.35, 0.65, bare + 1.6 * photo.height * 4.0 * bare * (1.0 - bare)));
                float cold = smoothstep(iceTemp + 0.10, iceTemp + 0.02, temp);
                ground = mix(ground, vec3(0.94, 0.96, 0.99), cold * (1.0 - smoothstep(0.45, 0.85, far)));
                if (temp < iceTemp) ground = mix(iceColor.rgb, terrain, smoothstep(0.9, 1.5, near));
                vec3 e2 = normalize(east - uUp * dot(uUp, east)), up2 = uUp;
                float hid = 0.0;
                vec3 laidOn;
                groundCover(en, lvl, px / max(dot(-view, uUp), 0.12), bare, broad, e2, cross(uUp, e2), ground, up2, hid, laidOn);
                float lies = smoothstep(0.62, 0.84, nl.y + 0.30 * own) * (block ? 0.45 + 0.55 * cold : 1.0) * (sea ? 0.0 : 1.0);
                color = mix(color, ground, lies * vOut);
                lumps *= 1.0 - max(hid, 0.6 * (1.0 - bare)) * lies * vOut;
            }
            n = normalize(n - (lumps - n * dot(lumps, n)));

            // Damp stone is dark and shines.
            float open = vLight.x * vLight.x, off = vLight.y * vLight.y;
            float wet = clamp(vLight.z + (limy ? 0.35 * deep * smoothstep(0.0, 0.5, own + 0.3) : 0.0), 0.0, 1.0);
            color *= 1.0 - 0.42 * vLight.z - 0.12 * wet;

            // ---- light ----
            float amb = ambientAt(uUp), day = daylightAt(uUp);
            float hollow_ = 1.0 + 1.9 * clamp(rough.x, -0.14, 0.10);
            // The hill the mouth is in may stand between it and the sun.
            float sunlit = max(dot(n, sunWorld), 0.0) * step(0.0, dot(smooth_, sunWorld));
            if (sunlit > 0.0 && open > 0.004) {
                sunlit *= objectShadow(vRel * 6371000.0, smooth_);
                vec2 to = vec2(dot(sunWorld, east), dot(sunWorld, north));
                float rise = dot(sunWorld, camPos), run = max(length(to), 1e-4), h = cameraAltitude() + dot(vRel, camPos), d = 14.0 / 6371000.0;
                for (int i = 0; i < 9 && uShadowSteps > 0; i++) {
                    vec2 at = en + to / run * d;
                    float gap = h + d * rise / run - pyrElev(at, pyrLevelAt(at, d * 0.5)) * heightScale;
                    sunlit *= smoothstep(-0.02, 0.10, gap / d + 0.02);
                    d *= 1.7;
                }
            } else sunlit = 0.0;
            // Daylight that has been handed from wall to wall. The sun's share of it is a guess: the
            // brighter the day outside, the more comes in. An eye in there gets used to the dark, and
            // these colours are for the eye: hence the root.
            float soft = amb * open + (amb + 0.35 * day * max(dot(sunWorld, uUp), 0.0)) * off;
            soft = mix(0.80 * pow(soft, 0.58), soft, vOut);
            vec3 bare_ = color;
            vec3 light = mix(vec3(soft) * hollow_ + 0.6 * sunlit, daylit(soft * hollow_, sunlit), vOut);
            light *= mix(vec3(1.0), vec3(0.94, 0.98, 1.05), deep);
            color = color * (light + moonLight(n, uUp) * open);
            color += skyGlow(reflect(view, n)) * (0.16 * max(dot(n, uUp), 0.0) * open * (1.0 - 0.6 * deep));
            // A lamp carried at the eye, burning only where it is dark.
            if (uCountry.w > 0.0) {
                float m = dist * 6371000.0, face = max(dot(-view, n), 0.0);
                float glow = (lava ? 1.9 : 1.35) * uCountry.w * (1.0 - 0.8 * vOut) / (1.0 + m * m / 110.0);
                vec3 warm = vec3(1.0, 0.86, 0.68);
                color += bare_ * warm * (glow * (0.18 + 0.82 * face) * hollow_);
                color += warm * (glow * wet * 0.30 * pow(face, 24.0));
            }
            color += wet * open * 0.10 * skyGlow(camPos) * pow(1.0 - max(dot(-view, n), 0.0), 4.0);

            float alt = cameraAltitude();
            fragColor = vec4(mix(color, hazeColor(view), fogOf(dist, alt, alt + dot(vRel, camPos)) * mix(1.0, 0.35, deep)), 1.0);
        }
        """;

    /// <summary>Pools, and the sea where it runs into a cave. The sea's own pass draws wherever the ground is under water; this one the rest.</summary>
    public const string WaterMain = """

        out vec4 fragColor;
        in vec3 vRel, vLocal, vNormal;
        in vec4 vLight;
        in float vAlong;
        in float vOut;
        flat in int vStuff;

        uniform vec3 uRight, uUp, uIn;
        uniform float uPixelAngle;
        uniform int uKind;
        uniform vec4 uCountry;
        uniform sampler3D caveAir;   // metres to the rock, on the cave's axes
        uniform vec3 uAirFrom, uAirSize;

        float air(vec3 p) { return textureLod(caveAir, (p - uAirFrom) / uAirSize, 0.0).r * 4.2333; }

        /// Whether a point has a corner about it that nothing is known of. Between that and the air the
        /// numbers pass through nought, and there is no rock there.
        bool unknown(vec3 uvw) {
            ivec3 size = textureSize(caveAir, 0), at = ivec3(floor(uvw * vec3(size) - 0.5));
            for (int i = 0; i < 8; i++)
                if (texelFetch(caveAir, clamp(at + ivec3(i & 1, (i >> 1) & 1, i >> 2), ivec3(0), size - 1), 0).r < -0.995) return true;
            return false;
        }

        void main() {
            float dist = length(vRel);
            gl_FragDepth = depthOf(dist);
            vec3 view = vRel / dist;
            float px = dist * uPixelAngle * 6371000.0;
            vec3 sd = vRel + camPos * cameraAltitude();
            vec3 sdM = sd - camPos * dot(sd, camPos);
            vec2 enM = vec2(dot(sdM, east), dot(sdM, north)) * R_METERS;
            vec2 en = enM / R_METERS + pyrAnchorOff;
            vec3 n = uUp;
            bool sea = uKind == 1;
            float depth = 0.0;
            // How deep it is here, felt for downwards.
            for (int i = 1; i <= 6; i++) { float d = float(i) * 0.45; if (air(vLocal - vec3(0.0, d, 0.0)) < 0.0) { float a = air(vLocal - vec3(0.0, d - 0.45, 0.0)), b = air(vLocal - vec3(0.0, d, 0.0)); depth = d - 0.45 * clamp(-b / max(a - b, 1e-3), 0.0, 1.0); break; } depth = d; }
            if (sea) {
                if (waterDepthAt(en, dist * uPixelAngle / max(dot(-view, uUp), 0.02)) > 0.02) discard;
                float calm = exp(-max(vAlong, 0.0) / 22.0);
                vec4 r1 = noised(vec3(0.0), nCoord(1, NS_RIPPLE, enM, uSeaTime * 0.55));
                vec4 r2 = noised(vec3(0.0), nCoord(2, NS_FINE, enM, uSeaTime * 0.90));
                vec2 s = (r1.yz * 0.07 + r2.yz * 0.045) * (0.25 + 0.75 * calm) * (1.0 - smoothstep(0.3, 1.2, px));
                n = normalize(uUp - east * s.x - north * s.y);
            } else {
                // Hardly a breath of wind down here; a drip now and then.
                vec4 r = noised(vec3(500.0), vec3(vLocal.xz * 1.3, uSeaTime * 0.35));
                n = normalize(uUp - (uRight * r.y + uIn * r.z) * 0.012 * (1.0 - smoothstep(0.2, 0.8, px)));
            }
            float open = vLight.x * vLight.x, off = vLight.y * vLight.y, amb = ambientAt(uUp), day = daylightAt(uUp);
            float light = amb * open + (amb + 0.35 * day * max(dot(sunWorld, uUp), 0.0)) * off;
            light = 0.80 * pow(light, 0.58);
            // Where the sea's own pass leaves off, the two have to be one water.
            float within = smoothstep(-2.0, 9.0, vAlong);
            if (sea) light = mix(daylit(amb, max(dot(sunWorld, uUp), 0.0)).g, light, within);
            vec3 body = sea ? mix(mix(vec3(0.20, 0.42, 0.42), shallowColor.rgb, 0.45), mix(vec3(0.05, 0.20, 0.25), shallowColor.rgb, 0.3), smoothstep(0.5, 3.0, depth)) : vec3(0.05, 0.16, 0.17);

            // What is mirrored is found by following the reflection through the cave.
            vec3 r = reflect(view, n);
            r -= uUp * min(dot(r, uUp), 0.0) * 2.0;
            vec3 local = vec3(dot(r, uRight), dot(r, uUp), dot(r, uIn));
            float t = 0.15, hit = 1.0;
            for (int i = 0; i < 40; i++) {
                vec3 p = vLocal + local * t;
                vec3 uvw = (p - uAirFrom) / uAirSize;
                if (any(lessThan(uvw, vec3(0.0))) || any(greaterThan(uvw, vec3(1.0)))) { hit = 0.0; break; }
                float a = air(p);
                if (a < 0.05) { if (unknown(uvw)) hit = 0.0; break; }
                t += max(a, 0.12);
            }
            vec3 stone = bedrock(sdM, uCountry.x, uCountry.y, uCountry.z, 0.0) * (1.0 + 0.14 * gnoiseV(vec3(360.0), (vLocal + local * t) * 0.8));
            float lamp = 0.95 * uCountry.w / (1.0 + (dist * 6371000.0 + t) * (dist * 6371000.0 + t) / 80.0);
            vec3 mirrored = mix(skyGlow(r), stone * (vec3(light) + vec3(1.0, 0.80, 0.56) * lamp * 0.7), hit);
            float fresnel = 0.03 + 0.85 * pow(1.0 - max(dot(-view, n), 0.0), 5.0);
            float path = depth / max(dot(-view, uUp), 0.12);
            float cover = 1.0 - exp(-path / (sea ? 3.0 : 4.5));
            vec3 lit = body * (vec3(light * 1.3) + vec3(1.0, 0.80, 0.56) * uCountry.w / (1.0 + dist * dist * 9.66e11) * 0.6);
            float alpha = clamp(cover + fresnel * (1.0 - cover), 0.0, 1.0) * smoothstep(0.0, 0.06, depth);
            vec3 color = mix(lit, mirrored, fresnel / max(cover + fresnel * (1.0 - cover), 1e-3));
            if (sea) {
                // Froth along the rock where the swell slaps it.
                float edge = air(vLocal), beat = 0.5 + 0.5 * sin(uSeaTime * 0.9 + vLocal.z * 0.35);
                float lace = 0.5 + 0.5 * gnoiseV(vec3(0.0), nCoord(1, NS_RIPPLE, enM, uSeaTime * 0.3)) + 0.4 * gnoiseV(vec3(0.0), nCoord(2, NS_FINE, enM, uSeaTime * 0.6));
                float froth = (1.0 - smoothstep(0.10 + 0.5 * beat, 0.5 + 1.1 * beat, edge)) * smoothstep(0.35, 0.75, lace) * exp(-max(vAlong, 0.0) / 18.0) * (1.0 - smoothstep(0.3, 1.5, px));
                color = mix(color, vec3(0.93, 0.96, 0.98) * light, froth);
                alpha = max(alpha, froth);
            }
            if (sea) color *= mix(1.0, 0.30, within * (1.0 - smoothstep(9.0, 22.0, vAlong)));
            float alt = cameraAltitude();
            fragColor = vec4(mix(color, hazeColor(view), fogOf(dist, alt, alt + dot(vRel, camPos))), alpha);
        }
        """;
}
