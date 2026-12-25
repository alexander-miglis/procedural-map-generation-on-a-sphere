namespace PlanetGen.App;

/// <summary>
/// The weather's shaders. <see cref="Air"/> goes into every program that shades something, ahead of the
/// sky and haze: through it one overcast greys them all alike. The rest are passes of their own, which
/// <see cref="WeatherLayer"/> draws.
/// </summary>
public static class WeatherGlsl
{
    /// <summary>What the weather does to light and air. Needs only the camera frame.</summary>
    public const string Air = """

        uniform vec3 sunWorld;
        uniform float uWeatherOn;
        uniform vec4 uAir;            // over the eye: x cloud cover, y how dark it is under it, z lightning, w fall of the drops on water
        uniform vec4 uBank;           // fog on the ground: x how thick (1/radius), y the height it thins out over, z the ground, in radii
        uniform sampler2D skyDome;    // the clouds in the sky over the eye, and how much of the clear sky they leave
        uniform sampler2D cloudShade; // how much sun reaches the ground about the eye
        uniform vec4 uShadeBox;       // x 1 / half its width, y its plane over the eye, z the clouds' foot and w their top over that plane
        uniform samplerCube weatherMap;
        uniform vec4 uAsked;          // weather asked for by hand, and how far it overrules the map
        uniform float uAskedShare;
        const float LOW_M = 13000.0, HIGH_M = 30000.0;   // eye heights between which clouds turn from bodies into the view from space

        /// The weather over a place: x cover, y depth of the clouds, z damp, w frozen. See Sky.cs.
        /// The upper half of the map's last channel is the snow of a winter, which stays between showers.
        vec4 weatherAt(vec3 up) {
            vec4 s = textureLod(weatherMap, up, 0.0);
            return mix(vec4(s.xyz, min(s.w * 2.0, 1.0)), uAsked, uAskedShare);
        }

        /// x how wet the ground is, y how much snow lies on it.
        vec2 laidAt(vec3 up) {
            if (uWeatherOn < 0.5) return vec2(0.0);
            vec4 s = textureLod(weatherMap, up, 0.0);
            float winter = max(s.w * 2.0 - 1.0, 0.0);
            s = mix(vec4(s.xyz, min(s.w * 2.0, 1.0)), uAsked, uAskedShare);
            return vec2(smoothstep(0.35, 0.55, s.z) * (1.0 - s.w), max(smoothstep(0.35, 0.72, s.z) * s.w, 0.92 * winter));
        }

        vec4 domeOf(vec3 dir) {
            vec3 d = normalize(vec3(dot(dir, east), dot(dir, north), max(dot(dir, camPos), 0.0)) + 1e-5);
            return textureLod(skyDome, d.xy / (1.0 + d.z) * 0.5 + 0.5, 0.0);
        }

        /// How much air the ground fog puts along a ray, between two altitudes.
        float bankOf(float dist, float alt0, float altHit) {
            if (uBank.x <= 0.0) return 0.0;
            float a = max(alt0 - uBank.z, 0.0) / uBank.y, b = max(altHit - uBank.z, 0.0) / uBank.y, d = b - a;
            return dist * uBank.x * (abs(d) < 1e-3 ? exp(-0.5 * (a + b)) : (exp(-a) - exp(-b)) / d);
        }

        /// And out to the sky.
        float bankToSky(vec3 dir, float alt0) {
            if (uBank.x <= 0.0) return 0.0;
            return uBank.x * uBank.y * exp(-max(alt0 - uBank.z, 0.0) / uBank.y) / max(dot(dir, camPos) + 0.02, 0.012);
        }

        /// The colour of air full of water.
        vec3 greyAir() { return mix(vec3(0.71, 0.75, 0.79), vec3(0.32, 0.355, 0.40), uAir.y); }

        /// How much sun comes through the clouds to a point, in metres from the eye.
        float cloudSun(vec3 m) {
            if (uWeatherOn < 0.5) return 1.0;
            vec3 p = m / 6371000.0;
            float over = dot(p, camPos) - uShadeBox.y;
            p -= sunWorld * (over / max(dot(sunWorld, camPos), 0.12));
            vec2 at = vec2(dot(p, east), dot(p, north)) * uShadeBox.x;
            float edge = max(abs(at.x), abs(at.y));
            float near = edge < 1.0 ? textureLod(cloudShade, at * 0.5 + 0.5, 0.0).r : 1.0;
            float through = edge < 0.8 ? near : mix(near, 1.0 - 0.7 * weatherAt(normalize(camPos + m / 6371000.0)).x, smoothstep(0.8, 1.0, edge));
            // Above the clouds nothing is in the way. Seen from space they bring their shadows with them: see fromSpace.
            return mix(through, 1.0, max(smoothstep(uShadeBox.z, uShadeBox.w, over), smoothstep(LOW_M, HIGH_M, -uShadeBox.y * 6371000.0)));
        }

        /// The same for shading. Under a closed sky the light still has a side it comes from, or the
        /// land would lose its shape; what little there is casts next to no shadow.
        float sunLeft(vec3 m, float unshaded) {
            float sun = cloudSun(m);
            return mix(0.24 * mix(0.75, 1.0, unshaded), unshaded, sun);
        }

        /// Rings that drops make on water: the slope they add. Two sets of cells, each with its own drop at its own time.
        vec2 dropRings(vec2 m, float t, float pixM) {
            float seen = uAir.w * (1.0 - smoothstep(0.02, 0.07, pixM));
            if (seen <= 0.0) return vec2(0.0);
            vec2 slope = vec2(0.0);
            for (int k = 0; k < 3; k++) {
                float cell = 0.34 + 0.13 * float(k);
                vec2 q = m / cell + float(k) * 7.3, i = floor(q);
                uvec2 u = uvec2(ivec2(i)) * uvec2(1597334677u, 3812015801u) + uint(k) * 747796405u;
                uint h = (u.x ^ u.y) * 1597334677u;
                float turn = t * 1.7 + float(h & 1023u) / 1023.0, age = fract(turn);
                uint g = (h ^ uint(int(floor(turn)))) * 2654435769u;
                vec2 c = 0.3 + 0.4 * vec2(float(g >> 22u), float((g >> 12u) & 1023u)) / 1023.0;
                vec2 d = q - i - c;
                float r = length(d), ring = (r - age * 0.55) * 26.0;
                slope += d / max(r, 1e-3) * sin(ring) * exp(-ring * ring * 0.10) * (1.0 - age) * step(r, 0.62);
            }
            return slope * 0.30 * seen;
        }
        """;

    /// <summary>
    /// The clouds as a body: how thick they are at a point, and a walk through them along a ray.
    /// Needs the fields' cube map, the sky's colours and <see cref="Air"/>.
    /// </summary>
    public const string Clouds = """

        uniform sampler3D cloudNoise;   // r billows, g and b finer ones, a a smooth field
        uniform vec3 uNoiseAt[7];       // the eye's place in each copy of the noise, drift included
        uniform float uCloudLift;       // clouds stand clear of the ground the eye is on, radii
        uniform vec4 uBolt;             // a flash: where from the eye, in radii, and how bright
        uniform float uClouds;          // steps through the layer
        uniform vec3 uFallLean;         // how far the wind carries rain for every metre it falls
        const float RM = 6371000.0;
        const vec4 TILE = vec4(7300.0, 1310.0, 61000.0, 610000.0);   // metres a copy of the noise covers
        const vec3 WIDE = vec3(2900000.0, 47000.0, 13000.0);         // and the last three: whole weather systems, and ice
        // Copies lie turned against one another. Cut along its grain a copy shows that it repeats; now no
        // place on the planet cuts more than one of them that way. As CloudTurns in GlSurfaceRenderer.Weather.cs.
        const mat3 TURN = mat3(0.36, 0.48, -0.80, -0.80, 0.60, 0.0, 0.48, 0.64, 0.60), TURN2 = TURN * TURN, TURN3 = TURN2 * TURN;

        float groundUnder(vec3 up) { return max(sampleCube(fields, up).r * 2.0 - 1.0, 0.0) * heightScale + uCloudLift; }
        float footOf(vec4 s) { return mix(2000.0, 850.0, smoothstep(0.25, 0.75, s.y)) / RM; }
        float thickOf(vec4 s) { return mix(620.0, 7200.0, s.y * s.y * s.y * 0.8 + 0.2 * s.y) / RM; }

        /// Light of the open sky on a cloud.
        vec3 ambientSky(vec3 up) { return vec3(0.66, 0.71, 0.80) * mix(0.028 + 0.16 * moonSkyGlow(), 1.0, daylightAt(up)); }

        /// Far root: where a ray leaves the shell of altitude h, from inside it.
        float shellExit(float a0, float b, float h) {
            float c = a0 * (2.0 + a0) - h * (2.0 + h);
            float disc = b * b - c;
            if (disc < 0.0) return -1.0;
            float s = sqrt(disc);
            return b > 0.0 ? -c / (b + s) : -b + s;
        }

        float altitudeAt(float a0, float b, float t) {
            float x = a0 * (2.0 + a0) + t * (2.0 * b + t);
            return x / (1.0 + sqrt(max(1.0 + x, 0.0)));
        }

        float grainOf(float foot, float tile) { return log2(max(foot / tile * 128.0, 1.0)); }

        /// Where the wind has carried the air over a place from: this stirs banks of cloud into whorls and wisps.
        /// w is the unevenness of whole weather systems, 0..1.
        vec4 stirred(vec3 m, float foot) {
            vec4 n = textureLod(cloudNoise, uNoiseAt[4] + TURN3 * m / WIDE.x, max(grainOf(foot, WIDE.x), 1.0));
            return vec4(m + (n.rgb - 0.5) * 230000.0, n.a);
        }

        /// Cover with its unevenness: flocks, banks of cloud and clearings. The wider, the more it counts:
        /// were all alike, the sky would be speckled from here to the horizon.
        float coverAt(vec4 s, vec3 m, float foot) {
            vec4 air = stirred(m, foot);
            float wide = textureLod(cloudNoise, uNoiseAt[2] + TURN * mix(m, air.xyz, 0.35) / TILE.z, grainOf(foot, TILE.z)).a;
            float broad = textureLod(cloudNoise, uNoiseAt[3] + TURN2 * air.xyz / TILE.w, grainOf(foot, TILE.w)).a;
            float flock = textureLod(cloudNoise, uNoiseAt[2] * 4.0 + TURN * m / (TILE.z * 0.25) + 0.37, grainOf(foot, TILE.z * 0.25)).a;
            float even = 4.0 * s.x * (1.0 - s.x);
            return clamp(s.x + ((flock - 0.5) * 1.0 + (wide - 0.5) * 1.2 + (broad - 0.5) * 1.6 + (air.w - 0.5) * 1.0) * even, 0.0, 1.0);
        }

        /// Thickness of cloud at a point, 1/metre. m is metres from the eye, h the height in the layer 0..1.
        float cloudAt(vec4 s, float cover, vec3 m, float h, float foot, bool fine) {
            if (h <= 0.0 || h >= 1.0 || cover < 0.01) return 0.0;
            vec4 n = textureLod(cloudNoise, uNoiseAt[0] + TURN2 * m / TILE.x, grainOf(foot, TILE.x));
            float form = clamp((n.r + 0.55 * (n.g - 0.45)) , 0.0, 1.0);
            // Flat underneath, heaped above. A deep cloud holds its width and spreads into an anvil.
            float heap = smoothstep(0.0, 0.10, h) * (1.0 - smoothstep(0.25, 1.0, h));
            float tower = smoothstep(0.0, 0.05, h) * (1.0 - 0.55 * smoothstep(0.10, 0.55, h) + 0.45 * smoothstep(0.62, 0.86, h)) * (1.0 - smoothstep(0.90, 1.0, h));
            float sheet = smoothstep(0.0, 0.16, h) * (1.0 - smoothstep(0.55, 1.0, h));
            float shape = mix(mix(heap, sheet, smoothstep(0.75, 0.98, cover)), tower, smoothstep(0.7, 0.95, s.y));
            float d = form * shape - (1.0 - cover) * 0.88;
            if (d <= 0.0) return 0.0;
            d = min(d / (0.18 + 0.60 * cover), 1.0);
            if (fine) {
                float bits = textureLod(cloudNoise, uNoiseAt[1] + m / TILE.y, log2(max(foot / TILE.y * 128.0, 1.0))).g;
                d -= (1.0 - bits) * 0.42 * (1.0 - d) * (0.5 + 0.5 * h);
                if (d <= 0.0) return 0.0;
            }
            return d * mix(0.016, 0.030, s.y);
        }

        /// Colour of the sunlight that reaches the clouds over a place.
        vec3 sunAloft(vec3 up) {
            float t = dot(sunWorld, up);
            return mix(vec3(1.0, 0.46, 0.22), vec3(1.0, 0.975, 0.93), smoothstep(-0.04, 0.28, t)) * smoothstep(-0.12, 0.05, t);
        }

        /// Ice clouds far above the rest, combed out by the wind, with no body to speak of: how much of the light they keep.
        float iceAt(vec4 s, vec3 up, vec3 m, float foot) {
            vec4 air = stirred(m, foot);
            // Along the wind, which goes round the planet and wavers. Strands are the noise smeared out that way.
            vec3 round_ = cross(vec3(0.0, 0.0, 1.0), up);
            float wave = 2.4 * (air.w - 0.5) + 3.0 * (textureLod(cloudNoise, uNoiseAt[3] + TURN2 * m / TILE.w, max(grainOf(foot, TILE.w), 2.0)).a - 0.5);
            vec3 wind = normalize(round_ + cross(up, round_) * wave + 1e-4);
            float strands = 0.0, hair = 0.0;
            for (int i = 0; i < 7; i++) {
                float along = float(i) - 3.0;
                strands += textureLod(cloudNoise, uNoiseAt[5] + TURN3 * (m + wind * (along * 5200.0)) / WIDE.y, grainOf(foot, WIDE.y)).a;
                hair += textureLod(cloudNoise, uNoiseAt[6] + TURN * (m + wind * (along * 1500.0)) / WIDE.z, grainOf(foot, WIDE.z)).a;
            }
            float veil = textureLod(cloudNoise, uNoiseAt[3] + TURN2 * air.xyz / TILE.w + 0.41, grainOf(foot, TILE.w)).a;
            float thick = (veil - 0.5) * 2.0 + (strands / 7.0 - 0.5) * 2.4 + (hair / 7.0 - 0.5) * 1.2;
            return smoothstep(0.04, 0.95, thick) * (0.12 + 0.50 * smoothstep(0.05, 0.45, s.x));
        }

        /// How much cloud there is over a place, as seen from space: 0 none, 0.3 a haze of it, 1 solid. And in y how
        /// much of that is heaps with gaps between them.
        vec2 bankAt(vec4 s, vec3 m, float foot) {
            vec4 air = stirred(m, foot);
            vec3 q = mix(m, air.xyz, 0.35);
            vec4 broad = textureLod(cloudNoise, uNoiseAt[3] + TURN2 * air.xyz / TILE.w, grainOf(foot, TILE.w));
            vec4 wide = textureLod(cloudNoise, uNoiseAt[2] + TURN * q / TILE.z, grainOf(foot, TILE.z));
            vec4 fine = textureLod(cloudNoise, uNoiseAt[0] + TURN2 * m / TILE.x, grainOf(foot, TILE.x));
            float even = 0.25 + 3.0 * s.x * (1.0 - s.x);
            float much = s.x + ((air.w - 0.5) * 1.5 + (broad.a - 0.5) * 1.9 + (wide.a - 0.5) * 0.85) * even;
            float heaps = 1.0 - smoothstep(0.35, 0.85, much);
            // Close enough to tell one heap from the next they have edges; from farther off that is a haze of white.
            float close = 1.0 - smoothstep(60.0, 700.0, foot);
            much += ((wide.r - 0.5) * 0.45 * heaps + (fine.r - 0.5) * mix(0.22, 0.75, close) + (fine.g - 0.5) * 0.25 * close) * even;
            return vec2(max(much - 0.29, 0.0) * mix(1.5, 2.6, close), heaps);
        }

        /// How high a bank so thick stands, metres: heaps rise quickly and then spread.
        float reliefOf(vec4 s, vec3 m, float foot) { return 6500.0 * mix(0.8, 1.6, s.y) * (1.0 - exp(-1.3 * bankAt(s, m, foot).x)); }

        /// The clouds from far above, where the whole layer is a skin on the planet. Walking through it would
        /// only find grain, so it is taken for a relief, with light on the one side and shadow on the other.
        vec4 fromSpace(vec3 dir, float limit, float pixel) {
            float a0 = cameraAltitude(), b = (1.0 + a0) * dot(dir, camPos), level = 3000.0 / RM, t = 0.0;
            vec3 up = camPos;
            // They follow the lie of the land, as from below.
            for (int i = 0; i < 3; i++) {
                t = sphereEntry(a0, b, level);
                if (t <= 0.0) break;
                up = normalize(camPos * (1.0 + a0) + dir * t);
                level = groundUnder(up) + 3000.0 / RM;
            }
            if (t <= 0.0) return vec4(0.0, 0.0, 0.0, 1.0);
            vec3 m = dir * (t * RM);
            // A pixel on the far side of the globe is long and narrow: judge it by something in between.
            float foot = t * RM * pixel / sqrt(max(-dot(dir, up), 0.05));
            vec4 s = weatherAt(up);
            vec2 here = bankAt(s, m, foot);
            // Peaks reach through.
            float free = 1.0 - smoothstep(0.0, 6000.0 / RM, t - limit);
            float body = 1.0 - exp(-5.0 * here.x * here.x - 0.9 * here.x);

            // Toward the sun: what stands higher there throws its shadow here.
            float rise = dot(sunWorld, up), high = max(rise, 0.0);
            vec3 sunward = normalize(sunWorld - up * rise + 1e-5);
            float step_ = max(foot * 2.0, 3000.0), slope = 0.0, shade = 0.0;
            for (int k = 0; k < 4; k++) {
                // Compared like with like: both as blurred as they are far apart.
                float away = step_ * pow(2.2, float(k)), blur = max(foot, away * 0.6);
                float rises = reliefOf(s, m + sunward * away, blur) - reliefOf(s, m, blur);
                slope -= rises / away * 0.25;
                shade += 0.5 * smoothstep(0.0, 4000.0, rises - away * (high + 0.02));
            }
            // A slope towards the sun is bright. The lower the sun, the more that matters.
            float lit = clamp((high + 0.9 * slope + 0.14) / (high + 0.24), 0.0, 1.2) * exp(-1.2 * min(shade, 1.0));
            vec3 sunny = mix(vec3(1.0, 0.56, 0.34), vec3(1.0, 0.985, 0.955), smoothstep(-0.05, 0.20, rise)) * smoothstep(-0.10, 0.10, rise);
            vec3 c = sunny * (0.16 + 0.58 * lit) * (0.80 + 0.20 * min(here.x, 1.0)) + ambientSky(up) * 0.26;
            vec3 from = dir * t - uBolt.xyz;
            c += vec3(0.75, 0.80, 1.0) * (uBolt.w * 1.7 * exp(-dot(from, from) * RM * RM / 9.0e6));

            float ice = iceAt(s, up, m, foot);
            c = mix(c, sunny * 0.70 + ambientSky(up) * 0.26, ice);
            float solid = 1.0 - (1.0 - body * 0.97) * (1.0 - ice * 0.75);

            // And the shadow on the ground beside them.
            float reach = min(3600.0 / max(high, 0.09), 30000.0);
            float shut = bankAt(s, m + sunward * reach, max(foot, 1500.0)).x;
            float clear = 1.0 - 0.55 * (1.0 - exp(-3.5 * shut * shut)) * smoothstep(-0.02, 0.12, rise) * free;

            float haze = fogOf(t, a0, level);
            c = mix(c, vec3(0.74, 0.83, 0.96) * mix(0.02, 1.0, daylightAt(up)), haze * 0.75);
            solid *= free;
            return vec4(c * solid, (1.0 - solid) * clear);
        }

        /// Clouds along a ray: their light, and in a what they let through. away.x is where they begin
        /// and away.y where most of them is. limit is how far the ray goes before it hits something.
        vec4 cloudsAlong(vec3 dir, float limit, float jitter, float steps, float pixel, out vec2 away) {
            away = vec2(1e9);
            float a0 = cameraAltitude(), b = (1.0 + a0) * dot(dir, camPos);
            vec3 light = vec3(0.0);
            float clear = 1.0, sum = 0.0, seen = 0.0, whole = 0.0, parts = 0.0;

            // Ice clouds far above the rest: combed out by the wind, with no body to speak of.
            float g0 = groundUnder(camPos), high = g0 + 9200.0 / RM;
            float tHigh = a0 < high ? shellExit(a0, b, high) : sphereEntry(a0, b, high);
            if (tHigh > 0.0 && tHigh < limit) {
                vec3 up = normalize(camPos * (1.0 + a0) + dir * tHigh), m = dir * (tHigh * RM);
                vec4 s = weatherAt(up);
                float ice = iceAt(s, up, m, tHigh * RM * pixel);
                float toward = pow(max(dot(dir, sunWorld), 0.0), 6.0);
                vec3 c = sunAloft(up) * (0.80 + 0.35 * toward) + ambientSky(up) * 0.25;
                float haze = fogOf(tHigh, a0, high);
                c = mix(c, hazeColor(dir), haze);
                light = c * ice;
                clear = 1.0 - ice;
                sum = ice * 0.02 * tHigh; seen = ice * 0.02;
                if (ice > 0.02) away.x = tHigh;
            }
            // Seen from above they lie over the others, from below behind them.
            vec4 behind = vec4(light, clear);
            bool over = a0 > high;
            light = vec3(0.0); clear = 1.0;

            // Where the ray runs through the layer. The layer follows the lie of the land, so the ends
            // are found by asking again where the last answer came out.
            float t0 = 0.0, t1 = 0.0;
            vec4 s0 = weatherAt(camPos);
            float foot0 = g0 + footOf(s0), top0 = g0 + thickOf(s0) + footOf(s0);
            vec3 at = camPos;
            bool hits = true;
            if (a0 < foot0) {
                float lo = foot0, hi = top0;
                for (int i = 0; i < 3; i++) {
                    t0 = shellExit(a0, b, lo);
                    if (t0 < 0.0) break;
                    at = normalize(camPos * (1.0 + a0) + dir * t0);
                    vec4 s = weatherAt(at);
                    lo = max(groundUnder(at) + footOf(s), a0 * 1.00001);
                    hi = lo + thickOf(s);
                }
                t1 = shellExit(a0, b, hi);
                hits = t0 >= 0.0;
            } else {
                float hi = top0, lo = foot0;
                for (int i = 0; i < 3 && a0 > top0; i++) {
                    t0 = sphereEntry(a0, b, hi);
                    if (t0 < 0.0) { hits = false; break; }
                    at = normalize(camPos * (1.0 + a0) + dir * t0);
                    vec4 s = weatherAt(at);
                    lo = groundUnder(at) + footOf(s);
                    hi = lo + thickOf(s);
                    if (a0 <= hi) { t0 = 0.0; break; }
                }
                float down = sphereEntry(a0, b, lo);
                t1 = down > 0.0 ? down : shellExit(a0, b, hi);
            }
            t1 = min(t1, limit);
            if (hits && t1 > t0) {
                // Steps in proportion to how far off they are, as everything in the picture is.
                float lead = 400.0 / RM, grow = pow((t1 + lead) / (t0 + lead), 1.0 / steps);
                float dt = (t0 + lead) * (grow - 1.0);
                // From orbit the whole layer lies at one distance, and the ratio has no digits left.
                if (t1 + lead < 1.3 * (t0 + lead)) { grow = 1.0; dt = (t1 - t0) / steps; }
                float t = t0 + dt * jitter;
                float cosSun = dot(dir, sunWorld);
                float silver = 1.0 + 1.5 * pow(max(cosSun, 0.0), 10.0) + 0.25 * max(cosSun, 0.0);
                for (int i = 0; i < 96; i++) {
                    if (float(i) >= steps || t >= t1 || clear < 0.012) break;
                    vec3 m = dir * (t * RM);
                    float alt = altitudeAt(a0, b, t), foot = max(t * RM * pixel, dt * RM * 0.25);
                    vec3 up = normalize(camPos * (1.0 + a0) + dir * t);
                    vec4 s = weatherAt(up);
                    float cover = coverAt(s, m, foot);
                    float low = groundUnder(up) + footOf(s), thick = thickOf(s), h = (alt - low) / thick;
                    float d = cloudAt(s, cover, m, h, foot, foot < 260.0);
                    if (d > 0.0) {
                        // Toward the sun: how much cloud is in the way.
                        float slant = max(dot(sunWorld, up), 0.10), tau = 0.0, l = 45.0, gone = 0.0;
                        for (int k = 0; k < 5; k++) {
                            float mid = gone + l * 0.5;
                            tau += cloudAt(s, cover, m + sunWorld * mid, h + mid * slant / (thick * RM), max(foot, l * 0.5), false) * l;
                            gone += l; l *= 2.3;
                        }
                        // What comes straight through, and what is scattered about and dies out far more slowly.
                        vec3 sun = sunAloft(up) * (0.28 * exp(-tau * 0.8) * silver + 0.38 / (1.0 + 0.10 * tau));
                        // Under a deep cloud little light is left; its head stands in the open sky.
                        float gloom = smoothstep(0.35, 1.0, s.y) * smoothstep(0.35, 0.9, cover);
                        vec3 c = sun + ambientSky(up) * mix(0.70 - 0.46 * gloom, 0.52, smoothstep(0.0, 0.9, h));
                        vec3 from = dir * t - uBolt.xyz;
                        c += vec3(0.75, 0.80, 1.0) * (uBolt.w * 1.7 * exp(-dot(from, from) * RM * RM / 9.0e6));
                        float a = 1.0 - exp(-d * dt * RM);
                        c = mix(c, hazeColor(dir), fogOf(t, a0, alt));
                        light += c * (a * clear);
                        sum += a * clear * t; seen += a * clear;
                        // One pixel of a far cloud is many clouds and the gaps between them.
                        parts += a * clear;
                        whole += a * clear * mix(1.0, 0.10 + 0.86 * smoothstep(0.30, 1.0, cover), smoothstep(400.0, 3000.0, foot));
                        away.x = min(away.x, max(t - dt, t0));
                        clear *= 1.0 - a;
                    }
                    t += dt;
                    dt *= grow;
                }
            }
            float share = parts > 0.0 ? whole / parts : 1.0;
            vec4 low = vec4(light * share, 1.0 - (1.0 - clear) * share);
            vec4 all = over ? vec4(behind.rgb + low.rgb * behind.a, low.a * behind.a) : vec4(low.rgb + behind.rgb * low.a, low.a * behind.a);
            away.y = seen > 0.0 ? sum / seen : 1e9;
            return all;
        }

        /// Rain and snow seen from afar: grey curtains that hang from the clouds, leaning with the wind.
        float curtainAlong(vec3 dir, float limit, float jitter, float pixel) {
            float a0 = cameraAltitude(), b = (1.0 + a0) * dot(dir, camPos);
            float reach = min(limit, 90000.0 / RM), tau = 0.0;
            if (a0 > 30000.0 / RM) return 0.0;
            float from = 700.0 / RM;
            for (int i = 0; i < 12; i++) {
                float u0 = float(i) / 12.0, u1 = float(i + 1) / 12.0, u = mix(u0, u1, jitter);
                float t = from + (reach - from) * u * u, dt = (reach - from) * (u1 * u1 - u0 * u0);
                if (t > limit || reach <= from) break;
                vec3 up = normalize(camPos * (1.0 + a0) + dir * t), m = dir * (t * RM);
                vec4 s = weatherAt(up);
                if (s.z < 0.40) continue;
                float alt = altitudeAt(a0, b, t), low = groundUnder(up) + footOf(s);
                if (alt > low) continue;
                // The same all the way down: read where the drops set out.
                vec3 q = m + up * ((low - alt) * RM) - uFallLean * ((low - alt) * RM);
                float wide = textureLod(cloudNoise, uNoiseAt[2] + TURN * q / TILE.z, 1.0).a;
                float strands = textureLod(cloudNoise, uNoiseAt[0] + TURN2 * q / TILE.x, log2(max(t * RM * pixel / 57.0, 1.0))).a;
                float falls = smoothstep(0.50, 0.95, s.z + (wide - 0.5) * 1.3 + (strands - 0.5) * 0.35);
                tau += falls * dt * RM * mix(1.0 / 11000.0, 1.0 / 5000.0, s.w) * smoothstep(0.0, 0.25, 1.0 - alt / low + 0.05);
            }
            return tau;
        }
        """;

    /// <summary>Noise that repeats in every direction, one slice of the volume at a time.</summary>
    public const string NoiseMain = """

        out vec4 fragColor;
        uniform float uSlice;
        vec3 toss(ivec3 p, int wrap) {
            uvec3 q = uvec3((p % wrap + wrap) % wrap) * uvec3(1597334673u, 3812015801u, 2798796415u);
            uint n = (q.x ^ q.y ^ q.z) * 1597334673u;
            n ^= n >> 15u; n *= 2246822519u; n ^= n >> 13u;
            return vec3(uvec3(n, n * 16807u, n * 48271u) >> 12u) / 1048575.0;
        }
        float cells(vec3 p, int f) {
            p *= float(f);
            ivec3 i = ivec3(floor(p));
            vec3 r = p - vec3(i);
            float best = 9.0;
            for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                ivec3 o = ivec3(x, y, z);
                vec3 d = vec3(o) + toss(i + o, f) - r;
                best = min(best, dot(d, d));
            }
            return 1.0 - min(sqrt(best), 1.0);
        }
        float smooth_(vec3 p, int f) {
            p *= float(f);
            ivec3 i = ivec3(floor(p));
            vec3 r = p - vec3(i), u = r * r * r * (r * (r * 6.0 - 15.0) + 10.0);
            float v[8];
            for (int k = 0; k < 8; k++) {
                ivec3 o = ivec3(k & 1, (k >> 1) & 1, k >> 2);
                v[k] = dot(toss(i + o, f) * 2.0 - 1.0, r - vec3(o));
            }
            return mix(mix(mix(v[0], v[1], u.x), mix(v[2], v[3], u.x), u.y), mix(mix(v[4], v[5], u.x), mix(v[6], v[7], u.x), u.y), u.z);
        }
        void main() {
            vec3 p = vec3(gl_FragCoord.xy / 128.0, uSlice);
            float soft = 0.0, a = 1.0;
            for (int f = 3; f <= 48; f *= 2) { soft += a * smooth_(p, f); a *= 0.55; }
            float field = clamp(0.5 + 0.62 * soft, 0.0, 1.0);
            float big = 0.60 * cells(p, 5) + 0.27 * cells(p, 11) + 0.13 * cells(p, 23);
            float mid = 0.60 * cells(p, 9) + 0.27 * cells(p, 19) + 0.13 * cells(p, 37);
            float small = 0.65 * cells(p, 17) + 0.35 * cells(p, 35);
            // Billows, swept through by the smooth field so they do not stand in rows.
            float billow = clamp((mix(big, field, 0.42) - 0.24) / 0.50, 0.0, 1.0);
            fragColor = vec4(billow, clamp((mid - 0.15) / 0.65, 0.0, 1.0), clamp((small - 0.15) / 0.65, 0.0, 1.0), field);
        }
        """;

    /// <summary>How much sun gets to the ground about the eye, seen from above.</summary>
    public const string ShadeMain = """

        out vec4 fragColor;
        uniform float uShadeRes;
        void main() {
            vec2 at = (gl_FragCoord.xy / uShadeRes * 2.0 - 1.0) / uShadeBox.x;
            float a0 = cameraAltitude(), plane = a0 + uShadeBox.y;
            vec3 start = east * at.x + north * at.y + camPos * uShadeBox.y;
            vec3 up = normalize(camPos + east * at.x + north * at.y);
            vec4 s = weatherAt(up);
            float slant = max(dot(sunWorld, up), 0.12);
            float low = groundUnder(up) + footOf(s), thick = thickOf(s);
            float foot = 2.0 * RM / (uShadeBox.x * uShadeRes);
            float tau = 0.0, step_ = thick / 10.0;
            for (int i = 0; i < 10; i++) {
                float alt = low + (float(i) + 0.5) * step_;
                vec3 m = (start + sunWorld * ((alt - plane) / slant)) * RM;
                tau += cloudAt(s, coverAt(s, m, foot), m, (alt - low) / thick, max(foot, 60.0), false) * step_ * RM / max(slant, 0.35);
            }
            fragColor = vec4(exp(-tau * 0.55), 0.0, 0.0, 1.0);
        }
        """;

    /// <summary>The clouds over the eye as one picture of the sky, for water and glass to mirror.</summary>
    public const string DomeMain = """

        out vec4 fragColor;
        uniform float uDomeRes;
        void main() {
            vec2 q = gl_FragCoord.xy / uDomeRes * 2.0 - 1.0;
            float r2 = min(dot(q, q), 1.0);
            vec3 d = vec3(2.0 * q, 1.0 - r2) / (1.0 + r2);
            vec3 dir = normalize(east * d.x + north * d.y + camPos * max(d.z, 0.012));
            vec2 away;
            vec4 c = cloudsAlong(dir, 1e9, 0.5, uClouds * 0.5, 0.012, away);
            float veil = exp(-bankToSky(dir, cameraAltitude()) - curtainAlong(dir, 1e9, 0.5, 0.012));
            fragColor = vec4(c.rgb * veil + hazeColor(dir) * (1.0 - veil), c.a * veil);
        }
        """;

    /// <summary>The clouds in the picture, at a fraction of its size.</summary>
    public const string CloudMain = """

        layout(location = 0) out vec4 cloud;
        layout(location = 1) out vec4 place;
        uniform sampler2D depthTex;
        uniform vec2 uSmall, screen;
        uniform vec3 camFwd, camRight, camUp;
        uniform float tanHalfFov;
        void main() {
            vec2 uv = gl_FragCoord.xy / uSmall;
            vec2 ndc = (uv - 0.5) * vec2(screen.x / screen.y, 1.0) * 2.0;
            vec3 dir = normalize(camFwd + camRight * (ndc.x * tanHalfFov) + camUp * (ndc.y * tanHalfFov));
            // The farthest thing in this pixel's square: what is nearer is cut out when the two are put together.
            ivec2 p = ivec2(uv * screen), r = max(ivec2(screen / uSmall * 0.5), ivec2(1)), top = ivec2(screen) - 1;
            float far = texelFetch(depthTex, clamp(p, ivec2(0), top), 0).r;
            for (int i = 0; i < 4; i++)
                far = max(far, texelFetch(depthTex, clamp(p + ivec2((i & 1) * 2 - 1, (i & 2) - 1) * r, ivec2(0), top), 0).r);
            float limit = far >= 0.99999 ? 1e9 : distOf(far);
            // The sea is not in the depth.
            float a0 = cameraAltitude(), sea = sphereEntry(a0, (1.0 + a0) * dot(dir, camPos), 0.0);
            if (sea > 0.0) limit = min(limit, sea);
            float jitter = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715))));
            float pixel = 2.0 * tanHalfFov / uSmall.y;
            vec2 away = vec2(0.0);
            float space = smoothstep(LOW_M, HIGH_M, a0 * RM);
            vec4 c = space < 1.0 ? cloudsAlong(dir, limit, jitter, uClouds, pixel, away) : vec4(0.0);
            if (space > 0.0) c = mix(c, fromSpace(dir, limit, pixel), space);
            float veil = exp(-curtainAlong(dir, limit, jitter, pixel));
            cloud = vec4(c.rgb * veil + hazeColor(dir) * (1.0 - veil), c.a * veil);
            place = vec4(away, veil < 0.99 ? min(limit, 8000.0 / RM) : 1e9, 1.0);
        }
        """;

    /// <summary>Lays the clouds over the picture, and behind what stands before them.</summary>
    public const string OverMain = """

        out vec4 fragColor;
        uniform sampler2D cloudTex, cloudPlace, depthTex;
        uniform vec2 screen, uSmall;
        void main() {
            float scene = texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r;
            float d = scene >= 0.99999 ? 1e9 : distOf(scene);
            // Four taps half a texel off smooth away the grain the uneven first step leaves.
            vec2 uv = gl_FragCoord.xy / screen, o = 0.75 / uSmall;
            vec4 sum = vec4(0.0);
            float weight = 0.0;
            // From high up what stands before a cloud is a speck, and the gap between cloud and ground is lost beside the distance.
            float high = smoothstep(12000.0, 16000.0, cameraAltitude() * 6371000.0);
            for (int i = 0; i < 5; i++) {
                vec2 q = uv + (i == 4 ? vec2(0.0) : vec2(float((i & 1) * 2 - 1), float((i & 2) - 1)) * o);
                vec4 at = textureLod(cloudPlace, q, 0.0);
                vec4 c = textureLod(cloudTex, q, 0.0);
                float before = min(at.x, at.z);
                float shown = before > 1e8 ? 0.0 : smoothstep(before, max(before * 1.001, min(2.0 * at.y - before, before * 1.6)), d);
                sum += mix(vec4(0.0, 0.0, 0.0, 1.0), c, max(shown, high));
                weight += 1.0;
            }
            fragColor = sum / weight;
        }
        """;

    /// <summary>
    /// Drops and flakes. No buffer holds them: each finds its place in a box about the eye from its
    /// number, how far the air has fallen, and where the eye is, so they hang in the world and not on the lens.
    /// </summary>
    public const string DropVertexMain = """

        uniform mat4 uViewProj;
        uniform vec3 uBox, uBoxAt, uAhead;  // the box's size in metres, the eye's place in it, and how far ahead it is set
        uniform vec3 uFall;                 // east, north, up, m/s
        uniform vec4 uDrop;                 // x width, y seconds of blur, z opacity, w snow
        uniform float uPixelAngle, uClock;
        uniform int uSheltered;
        uniform sampler2DArrayShadow shelterMap;   // the country seen from above: under a roof nothing falls
        uniform vec3 shelterAcross, shelterAlong;
        uniform vec4 shelterBox;
        uniform float shelterDeep;
        out vec2 vAt;
        out float vAlpha, vDist, vLong;
        out vec3 vDir;

        float shelterAt(vec3 m) {
            vec2 at = (vec2(dot(m, shelterAcross), dot(m, shelterAlong)) - shelterBox.xy) * shelterBox.z;
            if (max(abs(at.x), abs(at.y)) > 0.97) return 1.0;
            return texture(shelterMap, vec4(at * 0.5 + 0.5, 0.0, 0.5 - 0.5 * (dot(m, camPos) - shelterDeep) * shelterBox.w));
        }

        vec3 toss(uint i) {
            uvec3 v = uvec3(i, i ^ 0x9E3779B9u, i * 747796405u + 2891336453u) * 1664525u + 1013904223u;
            v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
            v ^= v >> 16u;
            v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
            return vec3(v >> 8u) / 16777215.0;
        }
        void main() {
            uint i = uint(gl_VertexID / 6);
            int k = gl_VertexID % 6;
            vec2 corner = vec2(k == 1 || k == 2 || k == 4 ? 1.0 : -1.0, k == 2 || k == 4 || k == 5 ? 1.0 : -1.0);
            vec3 h = toss(i), h2 = toss(i + 7919u);
            vec3 p = (fract(h + uBoxAt - uAhead) - 0.5 + uAhead) * uBox;
            float snow = uDrop.w;
            p.xy += snow * 0.22 * sin(uClock * (0.8 + 1.6 * h2.xy) + 6.2831853 * h2.yz);
            float dist = length(p), size = uDrop.x * (0.7 + 0.6 * h2.z);
            float wide = max(size, dist * uPixelAngle * 0.75);
            vec3 along = uFall * (uDrop.y * (0.8 + 0.4 * h2.x));
            float half_ = 0.5 * length(along) + wide;
            vec3 axis = normalize(along + vec3(0.0, 0.0, -1e-4)), side = normalize(cross(axis, p / max(dist, 1e-3)) + 1e-5);
            vec3 at = p + axis * (corner.y * half_) + side * (corner.x * wide);
            vAt = corner;
            vLong = half_ / wide;
            vec2 q = abs(p.xy / uBox.xy - uAhead.xy) * 2.0;
            float edge = max(max(q.x, q.y), abs(p.z / uBox.z - uAhead.z) * 2.0);
            // A drop thinner than a pixel is drawn a pixel wide and that much fainter.
            vAlpha = uDrop.z * min(size / wide * 1.6, 1.0) * (0.45 + 0.55 * h2.x) * mix(smoothstep(0.5, 1.5, dist), smoothstep(0.9, 2.4, dist), snow) * (1.0 - smoothstep(0.7, 1.0, edge));

            vec2 en = pyrAnchorOff + p.xy / 6371000.0;
            float alt = cameraAltitude() + p.z / 6371000.0;
            float ground = pyrElev(en, clamp(pyrLodBase + 1, pyrLodBase, pyrLodTop)) * heightScale;
            bool gone = alt < max(ground, 0.0) || vAlpha < 0.004;
            vec3 m = east * at.x + north * at.y + camPos * at.z;
            if (uSheltered == 1) gone = gone || shelterAt(east * p.x + north * p.y + camPos * p.z) < 0.5;
            vDist = dist / 6371000.0;
            vDir = m / max(length(m), 1e-3);
            gl_Position = gone ? vec4(2.0, 2.0, 2.0, 1.0) : uViewProj * vec4(m / 6371000.0, 1.0);
        }
        """;

    public const string DropFragmentMain = """

        out vec4 fragColor;
        in vec2 vAt;
        in float vAlpha, vDist, vLong;
        in vec3 vDir;
        uniform vec4 uDrop;
        void main() {
            gl_FragDepth = depthOf(vDist);
            // A round flake, or a streak with round ends.
            vec2 q = vec2(vAt.x, max(abs(vAt.y) * vLong - (vLong - 1.0), 0.0));
            float r = length(q);
            float body = uDrop.w > 0.5 ? smoothstep(1.0, 0.35, r) : (1.0 - vAt.x * vAt.x) * (1.0 - pow(abs(vAt.y), 3.0));
            float a = vAlpha * body;
            if (a < 0.004) discard;
            vec3 c = uDrop.w > 0.5 ? vec3(0.96, 0.975, 1.0) * (ambientAt(camPos) + 0.36 * daylightAt(camPos)) : hazeColor(vDir) * 1.25 + vec3(0.05);
            fragColor = vec4(min(c, vec3(1.0)), a);
        }
        """;

    /// <summary>A stroke of lightning, segment by segment.</summary>
    public const string BoltVertexMain = """

        layout(location = 0) in vec3 aFrom;   // metres from the foot of the stroke: east, north, up
        layout(location = 1) in vec3 aTo;
        layout(location = 2) in vec2 aLook;   // width in metres, brightness
        uniform mat4 uViewProj;
        uniform vec3 uFoot;                   // the foot of the stroke from the eye, metres, east north up
        uniform float uPixelAngle;
        out float vAcross, vBright, vDist;
        void main() {
            int k = gl_VertexID % 6;
            vec2 corner = vec2(k == 1 || k == 2 || k == 4 ? 1.0 : -1.0, k == 2 || k == 4 || k == 5 ? 1.0 : 0.0);
            vec3 a = uFoot + aFrom, b = uFoot + aTo, p = mix(a, b, corner.y);
            float dist = length(p), wide = max(aLook.x, dist * uPixelAngle * 1.3) * 9.0;
            vec3 side = normalize(cross(normalize(b - a), p / dist) + 1e-6);
            p += side * (corner.x * wide) + normalize(b - a) * ((corner.y * 2.0 - 1.0) * wide * 0.06);
            vAcross = corner.x; vBright = aLook.y; vDist = dist / 6371000.0;
            gl_Position = uViewProj * vec4((east * p.x + north * p.y + camPos * p.z) / 6371000.0, 1.0);
        }
        """;

    public const string BoltFragmentMain = """

        out vec4 fragColor;
        in float vAcross, vBright, vDist;
        uniform float uGlow;
        void main() {
            gl_FragDepth = depthOf(vDist);
            float x = abs(vAcross);
            // Far too bright for rain to hide: the air takes the edge off it and spreads what it takes.
            float air = bankOf(vDist, cameraAltitude(), cameraAltitude());
            float core = smoothstep(0.17, 0.06, x) * exp(-0.16 * air), halo = pow(1.0 - x, 3.0) * 0.34 * exp(-0.08 * air);
            fragColor = vec4((vec3(0.96, 0.97, 1.0) * core + vec3(0.50, 0.56, 1.0) * halo) * (vBright * uGlow), 1.0);
        }
        """;
}
