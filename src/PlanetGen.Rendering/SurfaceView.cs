using System.Globalization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// First-person perspective view from the planet's surface: a camera standing metres-to-kilometres
/// above the ground, rays marched against the same height function the globe shader evaluates
/// (baked tectonic field plus anchored fractal octaves), with sky, sun and distance fog.
///
/// Where the quadtree-mesh planet engines (Michelic's CESCG paper, cube-sphere quadtrees, octree
/// marching cubes) get level of detail by subdividing geometry near the camera, this gets the same
/// effect per ray sample: the octave count is derived from each sample's distance, so near samples
/// evaluate fine octaves and far ones stop early. No geometry is built, which keeps it inside the
/// Skia renderer -- the trade being that there is no collision mesh to walk on.
///
/// Distances are in planet radii; heights in radial units (elevation 1.0 = 9 km on an Earth-sized
/// planet). Altitude along a ray is expanded as A(t) = A0 + t*cv + t^2*(1-cv^2)/2 rather than
/// computed from |origin + t*dir| - 1, which would cancel catastrophically in single precision --
/// the same trick that makes the deep-zoom globe work. The quadratic term is the planet's
/// curvature, which is what drops distant terrain below the horizon.
/// </summary>
public static class SurfaceView
{
    /// <summary>Radial height of elevation 1.0: 9 km on a 6371 km planet.</summary>
    private const double HeightScale = 9000.0 / 6371000.0;

    /// <summary>Metres per planet radius, for converting the eye height option.</summary>
    private const double PlanetRadiusMeters = 6371000.0;

    private static readonly object Gate = new();
    private static SKRuntimeEffect? _effect;
    private static string? _compileError;

    // SkSL enforces a hard program-cost budget of roughly loop-body times trip-count, measured
    // empirically at about 200 gradient-noise evaluations per program. The march is therefore
    // split: rays intersect a cheap 4-octave silhouette surface (44 steps), and the hit point is
    // shaded with 12-octave detail -- finer octaves become shading, not geometry. The same trick
    // mesh planet engines use, with the LOD split imposed by the compiler instead of a quadtree.
    private const string Sksl = """
        uniform shader fields;
        uniform shader lut;
        uniform shader rivers;
        uniform float2 lutSize;

        uniform float2 screen;      // canvas size in pixels
        uniform float3 camPos;      // unit vector: surface point the camera stands on
        uniform float3 camFwd;      // view direction (world)
        uniform float3 camRight;
        uniform float3 camUp;
        uniform float  eyeAlt;      // camera height above the local ground, radial units
        uniform float  tanHalfFov;
        uniform float  pixAng;      // radians per pixel at unit distance

        uniform float3 east;        // local frame at camPos
        uniform float3 north;
        uniform float3 sunWorld;    // sun direction in world space

        uniform float detailFreq;
        uniform float detailAmp;
        uniform float ridged;
        uniform float lapse;
        uniform float ambient;
        uniform float iceTemp;
        uniform float beachLevel;
        uniform float heightScale;  // radial units per elevation unit

        uniform half4 deepColor;
        uniform half4 shallowColor;
        uniform half4 iceColor;
        uniform half4 beachColor;
        uniform half4 riverTint;

        uniform float3 anchorCell[26];
        uniform float3 anchorFrac[26];
        uniform float ampTab[26];   // banded-persistence amplitudes, from AmplitudeTable()

        const float PERIOD = 1021.0;
        // Per-octave lattice rotation; must match ComputeAnchors.RotateOctave (column-major).
        const float3x3 OCT_ROT = float3x3(0.62161, 0.64647, 0.44229, -0.78333, 0.51305, 0.35101, 0.00000, -0.56464, 0.82534);
        const int MARCH_STEPS = 32;   // trimmed when cube-atlas sampling raised per-step cost
        const int MARCH_OCT = 4;        // octaves the silhouette surface is marched against
        const int SHADE_OCT = 10;       // octaves evaluated at the hit for shading
        const float T_MAX = 0.05;       // ~320 km; beyond this everything is under the horizon

        float3 hash3(float3 p) {
            // Multipliers ~0.43/0.39/0.48: consecutive integer cells land far apart in the unit
            // interval. With ~0.1 multipliers, cells ten apart hashed nearly alike, printing a
            // visible superlattice grid onto the terrain.
            p = fract(p * float3(0.43470, 0.38907, 0.48108));
            p += dot(p, p.yxz + 33.33);
            return -1.0 + 2.0 * fract((p.xxy + p.yxx) * p.zyx);
        }

        float corner(float3 cell, float3 f, float3 o) {
            return dot(hash3(mod(cell + o, PERIOD)), f - o);
        }

        float gnoise(float3 cellBase, float3 local) {
            float3 i = floor(local);
            float3 f = local - i;
            float3 u = f * f * (3.0 - 2.0 * f);
            float3 b = cellBase + i;
            return mix(mix(mix(corner(b, f, float3(0,0,0)), corner(b, f, float3(1,0,0)), u.x),
                           mix(corner(b, f, float3(0,1,0)), corner(b, f, float3(1,1,0)), u.x), u.y),
                       mix(mix(corner(b, f, float3(0,0,1)), corner(b, f, float3(1,0,1)), u.x),
                           mix(corner(b, f, float3(0,1,1)), corner(b, f, float3(1,1,1)), u.x), u.y), u.z);
        }

        // Terrain-character helpers shared by the march and shading surfaces: highlands are rough
        // and ridged, plains gentle (mask noise is omitted here to stay inside the cost budget).
        float roughOf(float baseElev) {
            return mix(0.30, 1.35, smoothstep(-0.05, 0.55, baseElev));
        }
        float ridgeOf(float baseElev) {
            return clamp(ridged * (0.4 + 0.9 * smoothstep(-0.05, 0.55, baseElev)), 0.0, 1.0);
        }

        float detailMarch(float3 sd, float ridge) {
            float3 dq = sd * detailFreq;
            float sum = 0.0;
            for (int i = 0; i < MARCH_OCT; i++) {
                float n = gnoise(anchorCell[i], anchorFrac[i] + dq);
                float r = 1.0 - 2.0 * abs(n);
                sum += ampTab[i] * mix(n, r, ridge);
                dq = OCT_ROT * dq * 2.0;
                
            }
            return sum * 0.5 * detailAmp;
        }

        float detailShade(float3 sd, float ridge, float lodOct) {
            float3 dq = sd * detailFreq;
            float sum = 0.0;
            for (int i = 0; i < SHADE_OCT; i++) {
                float w = clamp(lodOct - float(i), 0.0, 1.0);
                if (w <= 0.0) break;
                float n = gnoise(anchorCell[i], anchorFrac[i] + dq);
                float r = 1.0 - 2.0 * abs(n);
                sum += ampTab[i] * w * mix(n, r, ridge);
                dq = OCT_ROT * dq * 2.0;
                
            }
            return sum * 0.5 * detailAmp;
        }

        // ---- cube-sphere atlas sampling (mirror of CubeMap.cs; keep constants in sync) ----
        const float FACE_RES = 1024.0;
        const float GUTTER = 2.0;
        const float FACE_INNER = FACE_RES - 2.0 * GUTTER;

        float2 cubeSt(float3 p) {
            float3 a = abs(p);
            float face;
            float2 uv;
            if (a.x >= a.y && a.x >= a.z) { face = p.x > 0.0 ? 0.0 : 1.0; uv = float2(p.y, p.z) / a.x; }
            else if (a.y >= a.z)          { face = p.y > 0.0 ? 2.0 : 3.0; uv = float2(p.x, p.z) / a.y; }
            else                          { face = p.z > 0.0 ? 4.0 : 5.0; uv = float2(p.x, p.y) / a.z; }
            float2 st = GUTTER + (uv * 0.5 + 0.5) * FACE_INNER;
            float2 origin = float2(mod(face, 3.0), floor(face / 3.0)) * FACE_RES;
            return st + origin;
        }
        half4 fieldsCube(float3 p) { return fields.eval(cubeSt(p)); }
        half4 riversCube(float3 p) { return rivers.eval(cubeSt(p)); }

        float baseElevAt(float3 sd) {
            return fieldsCube(camPos + sd).r * 2.0 - 1.0;
        }

        // Surface-projected offset of a ray point: tangential part with the first curvature
        // correction, never normalising a near-unit vector.
        float3 surfDelta(float3 v) {
            float3 vt = v - camPos * dot(camPos, v);
            return vt - camPos * (0.5 * dot(vt, vt));
        }

        // Radial height (planet radii) of the silhouette surface the rays march against.
        float marchHeight(float3 sd) {
            float baseElev = baseElevAt(sd);
            float e = baseElev + detailMarch(sd, ridgeOf(baseElev)) * roughOf(baseElev);
            return max(e, 0.0) * heightScale;   // the ocean surface clamps at sea level
        }

        // Shading-quality elevation with river carving, in elevation units (signed).
        float shadeElev(float3 sd, float lodOct) {
            float baseElev = baseElevAt(sd);
            float valley = riversCube(camPos + sd).r;
            float suppress = (1.0 - 0.75 * valley);
            return baseElev
                 + detailShade(sd, ridgeOf(baseElev), lodOct) * roughOf(baseElev) * suppress
                 - 0.05 * valley;
        }

        float lodFor(float t) {
            float footprint = max(t, 1e-6) * pixAng;
            return log2(max(1.0, 0.5 / (footprint * detailFreq)));
        }

        half4 sky(float3 dir) {
            float up = clamp(dot(dir, camPos), -0.1, 1.0);
            half3 horizon = half3(0.74, 0.82, 0.92);
            half3 zenith = half3(0.25, 0.45, 0.78);
            half3 c = mix(horizon, zenith, half(pow(max(up, 0.0), 0.6)));
            float s = max(dot(dir, sunWorld), 0.0);
            c += half3(1.0, 0.95, 0.85) * half(pow(s, 900.0) * 1.2 + pow(s, 10.0) * 0.12);
            return half4(clamp(c, half3(0.0), half3(1.5)), 1.0);
        }

        half4 main(float2 coord) {
            float2 ndc = (coord - screen * 0.5) / (screen.y * 0.5);
            float3 dir = normalize(camFwd + camRight * (ndc.x * tanHalfFov) - camUp * (ndc.y * tanHalfFov));

            float cv = dot(dir, camPos);           // vertical component of the ray
            float curve = 0.5 * (1.0 - cv * cv);   // planet curvature: drops terrain below horizon

            // Stand on the ground the rays will actually march against: measure it here rather
            // than trusting a CPU estimate that cannot include the fractal detail.
            float ground = marchHeight(float3(0.0));
            float alt0 = ground + eyeAlt;
            float3 originDelta = camPos * alt0;    // eye sits radially above the surface point

            float t = 3e-7;                        // ~2 m
            float hit = -1.0;
            float prevT = t;
            float prevGap = 1e-3;

            for (int i = 0; i < MARCH_STEPS; i++) {
                float alt = alt0 + t * cv + t * t * curve;

                // Above every possible peak and climbing, or out of range: sky.
                if (alt > heightScale * 1.4 && cv + 2.0 * t * curve > 0.0) break;
                if (t > T_MAX) break;

                float gap = alt - marchHeight(surfDelta(originDelta + dir * t));

                if (gap < 0.0) {
                    // Bracketed: place the hit by linear interpolation of the two gaps.
                    hit = prevT + (t - prevT) * prevGap / max(prevGap - gap, 1e-9);
                    break;
                }

                prevT = t;
                prevGap = gap;
                // Sphere-tracing-style step: proportional to clearance (terrain slopes in radial
                // units are well under one), floored so distant skimming rays still advance.
                t += max(3e-7, max(t * 0.045, gap * 1.8));
            }

            if (hit < 0.0) return sky(dir);

            float3 sd = surfDelta(originDelta + dir * hit);
            float lod = lodFor(hit);
            float altHit = alt0 + hit * cv + hit * hit * curve;

            float elev = shadeElev(sd, lod);
            bool water = altHit <= 1e-7 && elev <= 0.02;

            float baseElev = baseElevAt(sd);
            half4 f = fieldsCube(camPos + sd);
            float valley = riversCube(camPos + sd).r;
            float moisture = clamp(float(f.g), 0.0, 1.0);
            float temp = clamp(float(f.b) - lapse * (max(0.0, elev) - max(0.0, baseElev)), 0.0, 1.0);

            half4 color;
            float3 n;
            if (water) {
                float depth = clamp(-baseElev, 0.0, 1.0);
                color = mix(shallowColor, deepColor, half(depth));
                if (temp < iceTemp) color = iceColor;
                n = camPos;
                float3 r = reflect(dir, n);
                color += half4(half3(1.0, 0.97, 0.9) * half(pow(max(dot(r, sunWorld), 0.0), 120.0) * 0.7), 0.0);
            } else {
                if (temp < iceTemp) color = iceColor;
                else if (elev < beachLevel) color = beachColor;
                else color = lut.eval(float2(moisture * lutSize.x, temp * lutSize.y));

                if (temp >= iceTemp && valley > 0.01)
                    color = half4(mix(color.rgb, riverTint.rgb, half(0.30 * valley)), color.a);

                // Normal from height differences at the ray-footprint scale: the octaves beyond
                // the marched surface appear here, as shading rather than geometry. True geometric
                // slopes at these wavelengths tilt normals by a degree or two -- invisible under
                // Lambert -- so shading normals are exaggerated, the usual terrain-rendering cheat
                // standing in for the albedo variation (rock, vegetation) real ground has.
                float eps = max(hit * pixAng * 1.5, 5e-8);
                float hE = shadeElev(sd + east * eps, lod);
                float hN = shadeElev(sd + north * eps, lod);
                float boost = 9.0 * heightScale / eps;
                float gx = (hE - elev) * boost;
                float gy = (hN - elev) * boost;
                n = normalize(camPos - east * gx - north * gy);
            }

            float lambert = max(dot(n, sunWorld), 0.0);
            float shade = ambient + (1.0 - ambient) * lambert;
            color = half4(clamp(color.rgb * half(shade), half(0.0), half(1.2)), 1.0);

            // Aerial perspective: fade towards the horizon colour with distance.
            float fog = 1.0 - exp(-hit * 35.0);
            half3 fogColor = half3(0.74, 0.82, 0.92);
            return half4(mix(color.rgb, fogColor, half(fog)), 1.0);
        }
        """;

    private static SKRuntimeEffect? Effect
    {
        get
        {
            lock (Gate)
            {
                if (_effect != null || _compileError != null) return _effect;
                _effect = SKRuntimeEffect.CreateShader(Sksl, out string errors);
                if (_effect == null) _compileError = string.IsNullOrEmpty(errors) ? "unknown error" : errors;
                return _effect;
            }
        }
    }

    /// <summary>Compile diagnostics, or null when the shader built successfully.</summary>
    public static string? CompileError
    {
        get { _ = Effect; return _compileError; }
    }

    /// <summary>Draws the surface view. Returns false when the shader is unavailable.</summary>
    public static bool Draw(SKCanvas canvas, Planet planet, RenderOptions options,
                            TerrainAtlas atlas, int width, int height)
    {
        var effect = Effect;
        if (effect == null) return false;

        // Camera surface point and local frame.
        double lat = options.CameraLatitude * Math.PI / 180.0;
        double lon = options.CameraLongitude * Math.PI / 180.0;
        Vec3 position = Vec3.FromLatLon(lat, lon);
        Vec3.TangentFrame(position, out Vec3 east, out Vec3 north);

        double heading = options.HeadingDegrees * Math.PI / 180.0;
        double pitch = Math.Clamp(options.PitchDegrees, -85, RenderOptions.MaxPitchDegrees) * Math.PI / 180.0;
        Vec3 forwardFlat = (north * Math.Cos(heading) + east * Math.Sin(heading)).Normalized();
        Vec3 forward = (forwardFlat * Math.Cos(pitch) + position * Math.Sin(pitch)).Normalized();
        // right = forward x up; with up radial this lands on east when facing north.
        Vec3 right = forward.Cross(position).LengthSquared > 1e-12
            ? forward.Cross(position).Normalized()
            : east;
        Vec3 up = right.Cross(forward).Normalized();
        // Camera roll (right-drag horizontally), matching the GL renderer.
        double rollRad = Math.Clamp(options.SurfaceRollDegrees, -60, 60) * Math.PI / 180.0;
        if (Math.Abs(rollRad) > 1e-9)
        {
            Vec3 r0 = right, u0 = up;
            double cr = Math.Cos(rollRad), sr = Math.Sin(rollRad);
            right = (r0 * cr + u0 * sr).Normalized();
            up = (u0 * cr - r0 * sr).Normalized();
        }

        // Height above the local ground; the shader measures the ground itself, since only it
        // knows the fractal detail at the camera's feet.
        double eyeAltitude = Math.Max(2, options.EyeHeightMeters) / PlanetRadiusMeters;

        double fov = Math.Clamp(options.SurfaceFovDegrees, 20, 120) * Math.PI / 180.0;
        double tanHalf = Math.Tan(fov / 2);

        double meshFrequency = Math.Sqrt(planet.RegionCount) / 2.0;
        double detailFrequency = Math.Max(4.0, meshFrequency * options.DetailFrequencyScale);

        ContinuousTerrain.ComputeAnchors(position, detailFrequency, planet.Options.Seed,
            out float[] anchorCell, out float[] anchorFrac, out float[] maskCell, out float[] maskFrac);

        // Honour the day/night clock: the sun's local direction at the camera.
        (double azDeg, double altDeg) = options.SunAt(options.CameraLatitude, options.CameraLongitude);
        double az = azDeg * Math.PI / 180.0;
        double alt = altDeg * Math.PI / 180.0;
        Vec3 sun = (east * (Math.Cos(alt) * Math.Sin(az))
                  + north * (Math.Cos(alt) * Math.Cos(az))
                  + position * Math.Sin(alt)).Normalized();

        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);
        using var fieldShader = SKShader.CreateImage(atlas.Fields, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);
        using var lutShader = SKShader.CreateImage(atlas.BiomeLut, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);
        using var riverShader = SKShader.CreateImage(atlas.Rivers, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);

        var riverTint = Palette.Lerp(Palette.Of(Biome.ShallowWater), Palette.Of(Biome.Ocean), 0.35);

        using var uniforms = new SKRuntimeEffectUniforms(effect)
        {
            ["lutSize"] = new[] { (float)atlas.BiomeLut.Width, (float)atlas.BiomeLut.Height },
            ["screen"] = new[] { (float)width, (float)height },
            ["camPos"] = ToFloats(position),
            ["camFwd"] = ToFloats(forward),
            ["camRight"] = ToFloats(right),
            ["camUp"] = ToFloats(up),
            ["eyeAlt"] = (float)eyeAltitude,
            ["tanHalfFov"] = (float)tanHalf,
            ["pixAng"] = (float)(2 * tanHalf / height),
            ["east"] = ToFloats(east),
            ["north"] = ToFloats(north),
            ["sunWorld"] = ToFloats(sun),
            ["detailFreq"] = (float)detailFrequency,
            ["detailAmp"] = (float)options.DetailAmplitude,
            ["ridged"] = (float)Math.Clamp(options.DetailRidged, 0, 1),
            ["lapse"] = (float)planet.Options.TemperatureLapseRate,
            ["ambient"] = (float)options.Ambient,
            ["iceTemp"] = (float)Biomes.IceTemperature,
            ["beachLevel"] = 0.015f,
            ["heightScale"] = (float)(HeightScale * Math.Clamp(options.SurfaceRelief, 0.25, 8)),
            ["deepColor"] = ToColorF(Palette.Of(Biome.DeepOcean)),
            ["shallowColor"] = ToColorF(Palette.Of(Biome.ShallowWater)),
            ["iceColor"] = ToColorF(Palette.Of(Biome.Ice)),
            ["beachColor"] = ToColorF(Palette.Of(Biome.Beach)),
            ["riverTint"] = ToColorF(riverTint),
            ["anchorCell"] = anchorCell,
            ["anchorFrac"] = anchorFrac,
            ["ampTab"] = ContinuousTerrain.AmplitudeTable()
        };
        _ = maskCell; _ = maskFrac; // the surface shader forgoes the variety mask for cost

        using var children = new SKRuntimeEffectChildren(effect)
        {
            ["fields"] = fieldShader,
            ["lut"] = lutShader,
            ["rivers"] = riverShader
        };

        using var shader = effect.ToShader(uniforms, children);
        using var paint = new SKPaint { Shader = shader, IsAntialias = false };
        canvas.DrawRect(new SKRect(0, 0, width, height), paint);
        return true;
    }

    private static float[] ToFloats(Vec3 v) => new[] { (float)v.X, (float)v.Y, (float)v.Z };

    private static float[] ToColorF(SKColor c)
        => new[] { c.Red / 255f, c.Green / 255f, c.Blue / 255f, 1f };
}
