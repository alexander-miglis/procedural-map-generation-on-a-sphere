using System.Globalization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// Renders the globe as a continuous surface evaluated per pixel, instead of filling one polygon
/// per Voronoi cell.
///
/// The coarse mesh supplies the large-scale structure through <see cref="TerrainAtlas"/>; on top of
/// that the shader adds fractal octaves whose count is derived from the zoom level, so closing in on
/// the surface keeps revealing finer terrain. Octaves fade in fractionally rather than switching on,
/// and each octave only ever *adds* higher frequencies -- coarser scales never shift -- so the
/// terrain stays stable while you zoom into it.
///
/// Detail is not uniform: its amplitude and ridge character are driven by the tectonic base
/// elevation plus a low-frequency variety mask, so highlands break into ridged mountain ranges
/// while plains stay gentle (the layered-noise-with-masks approach from heightmap terrain
/// generators such as Seed of Andromeda). River corridors from the baked river texture carve
/// valleys and suppress detail so channels stay open.
///
/// Deep zoom works because nothing large ever meets anything small in single precision: pixels are
/// unprojected as an offset from the camera centre (never normalising a near-unit vector), and the
/// noise lattice coordinates of the camera are computed per octave in double precision on the CPU
/// and passed in as anchors, so the shader only ever handles small deltas. That carries the usable
/// zoom range to roughly a million to one -- metre scale on an Earth-sized planet.
/// </summary>
public static class ContinuousTerrain
{
    /// <summary>Must match MAX_OCT in the shader. 26 octaves reach ~10 cm wavelengths.</summary>
    public const int MaxOctaves = 26;

    /// <summary>
    /// Per-octave amplitudes with banded persistence: 0.50 for the macro octaves, 0.55 meso,
    /// 0.68 micro. A flat 0.5-persistence fBm starves fine scales (octave 20 contributes a tenth
    /// of a millimetre); real ground carries more energy there, and this is what keeps new
    /// structure arriving as the camera closes in -- the "zooming into a fractal" feel.
    /// Shared by all terrain shaders via the ampTab uniform.
    /// </summary>
    public static float[] AmplitudeTable()
    {
        var table = new float[MaxOctaves];
        double amp = 1.0;
        for (int i = 0; i < MaxOctaves; i++)
        {
            table[i] = (float)amp;
            amp *= i < 6 ? 0.50 : i < 14 ? 0.55 : 0.68;
        }
        return table;
    }

    /// <summary>Noise lattice wrap period, matching PERIOD in the shader. The lattice repeats every
    /// Period cells; at the base frequency that is several planet circumferences, and higher
    /// octaves repeat over so many cells it is unobservable.</summary>
    private const double Period = 1021.0;

    /// <summary>Vertical relief per unit of elevation, in radians. Sets how strong slopes read.</summary>
    private const float ReliefScale = 0.05f;

    private static readonly object Gate = new();
    private static SKRuntimeEffect? _effect;
    private static string? _compileError;

    private const string Sksl = """
        uniform shader fields;      // equirectangular: R elevation, G moisture, B temperature
        uniform shader lut;         // biome palette indexed by (moisture, temperature)
        uniform shader rivers;      // R valley proximity, G flow strength
        uniform float2 lutSize;

        uniform float2 center;      // globe centre in device pixels
        uniform float  radius;      // globe radius in device pixels
        uniform float3 camRight;
        uniform float3 camUp;
        uniform float3 camFwd;      // points at the viewer

        uniform float3 sunLocal;    // sun in the local east/north/up frame
        uniform float3 sunView;     // sun in view space, for the whole-sphere terminator

        uniform float detailFreq;   // frequency of the first added octave, cycles per radian
        uniform float detailAmp;    // total amplitude of the added detail
        uniform float octaves;      // fractional octave count, from the zoom level
        uniform float ridged;       // base blend towards ridged (crest-forming) noise
        uniform float pixelAngle;   // radians subtended by one device pixel

        uniform float lapse;        // temperature lost per unit elevation
        uniform float ambient;
        uniform float hillshade;
        uniform float globeLight;
        uniform float iceTemp;
        uniform float beachLevel;
        uniform float elevTint;
        uniform float riverCarve;

        uniform half4 deepColor;
        uniform half4 shallowColor;
        uniform half4 seaIceColor;
        uniform half4 iceColor;
        uniform half4 beachColor;
        uniform half4 riverTint;

        // Camera lattice coordinates per octave, precomputed in double precision on the CPU.
        uniform float3 anchorCell[26];
        uniform float3 anchorFrac[26];
        uniform float ampTab[26];   // banded-persistence amplitudes, from AmplitudeTable()
        uniform float3 maskCell;    // same, for the low-frequency roughness mask
        uniform float3 maskFrac;

        const int MAX_OCT = 26;
        const float PERIOD = 1021.0;
        // Per-octave lattice rotation; must match ComputeAnchors.RotateOctave (column-major).
        const float3x3 OCT_ROT = float3x3(0.62161, 0.64647, 0.44229, -0.78333, 0.51305, 0.35101, 0.00000, -0.56464, 0.82534);

        // Fract-based hash (Hoskins): stays well-conditioned for the wrapped lattice range,
        // unlike sin-based hashes whose argument reduction degrades at large inputs.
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

        // Gradient noise on a lattice whose origin is the per-octave camera anchor. Wrapping the
        // cell id keeps hash inputs small; shared corners wrap identically on both sides, so the
        // field stays continuous across the wrap.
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

        // Fixed per-octave amplitudes (no renormalisation): raising the octave count adds finer
        // frequencies without altering the shape already on screen.
        float detailAt(float3 delta, float ridge) {
            float3 dq = delta * detailFreq;
            float sum = 0.0;
            for (int i = 0; i < MAX_OCT; i++) {
                float w = clamp(octaves - float(i), 0.0, 1.0);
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

        float baseElevAt(float3 p) {
            return fieldsCube(p).r * 2.0 - 1.0;
        }

        float3 eastAt(float3 p) {
            float len = length(p.xy);
            if (len < 1e-5) return float3(0.0, p.z >= 0.0 ? -1.0 : 1.0, 0.0);
            return float3(-p.y, p.x, 0.0) / len;
        }

        half4 main(float2 coord) {
            float2 d = (coord - center) / radius;
            float r2 = dot(d, d);
            if (r2 > 1.0) return half4(0.0);

            // Orthographic unprojection, kept camera-relative: the offset from the camera centre
            // is built from small quantities only. Forming and normalising the absolute point
            // would throw away exactly the precision deep zoom needs.
            float w = sqrt(max(0.0, 1.0 - r2));
            float3 delta = camRight * d.x - camUp * d.y - camFwd * (r2 / (1.0 + w));
            float3 p = camFwd + delta; // absolute point; only used for texture UVs and frames

            half4 f = fieldsCube(p);
            half4 rv = riversCube(p);

            float valley = float(rv.r);
            float baseElev = float(f.r) * 2.0 - 1.0;
            float moisture = clamp(float(f.g), 0.0, 1.0);

            // Terrain character: highlands are rough and ridged, plains gentle, with a
            // low-frequency mask adding variety so lowlands are not uniformly flat.
            float highland = smoothstep(-0.05, 0.55, baseElev);
            float mask = 0.5 + 0.5 * gnoise(maskCell, maskFrac + delta * (detailFreq * 0.35));
            float rough = mix(0.30, 1.35, highland) * (0.55 + 0.65 * mask);
            float ridge = clamp(ridged * (0.4 + 0.9 * highland), 0.0, 1.0);

            // Rivers keep their channels open: damp the detail along the corridor and carve down.
            float suppress = (1.0 - 0.70 * smoothstep(0.10, 0.45, valley) - 0.26 * smoothstep(0.35, 0.52, valley)) * rough;
            float dRaw = detailAt(delta, ridge);
            float elev = baseElev + dRaw * suppress - riverCarve * valley;

            // The baked temperature already includes the lapse for the base elevation; only the
            // difference the added detail makes needs correcting.
            float temp = clamp(float(f.b) - lapse * (max(0.0, elev) - max(0.0, baseElev)), 0.0, 1.0);

            half4 color;
            if (elev < 0.0) {
                float depth = clamp(-elev, 0.0, 1.0);
                color = mix(shallowColor, deepColor, half(depth));
                if (temp < iceTemp) color = seaIceColor;
            } else if (temp < iceTemp) {
                color = iceColor;
            } else if (elev < beachLevel) {
                color = beachColor;
            } else {
                color = lut.eval(float2(moisture * lutSize.x, temp * lutSize.y));
            }

            // Match the polygon renderer: lighten high ground, deepen the ocean floor.
            if (elevTint > 0.0) {
                float t = elevTint * (elev >= 0.0 ? elev * 0.7 : elev * 0.5);
                half3 target = t >= 0.0 ? half3(1.0) : half3(0.0);
                color = half4(mix(color.rgb, target, half(abs(t))), color.a);
            }

            // Wet tint along river corridors (the water line itself is drawn as a vector stroke).
            if (elev >= 0.0 && temp >= iceTemp && valley > 0.01)
                color = half4(mix(color.rgb, riverTint.rgb, half(0.30 * valley)), color.a);

            float light = 1.0;
            if (hillshade > 0.0) {
                float3 east = eastAt(p);
                float3 north = cross(p, east);

                // Detail slope at pixel scale; base-field slope at a coarser step, because the
                // baked field's texels are far larger than a deep-zoom pixel.
                float eps = max(pixelAngle, 1e-9);
                float gx = (detailAt(delta + east * eps, ridge) - dRaw) / eps * suppress;
                float gy = (detailAt(delta + north * eps, ridge) - dRaw) / eps * suppress;

                float epsB = max(pixelAngle, 2.5e-4);
                gx += (baseElevAt(p + east * epsB) - baseElevAt(p - east * epsB)) / (2.0 * epsB);
                gy += (baseElevAt(p + north * epsB) - baseElevAt(p - north * epsB)) / (2.0 * epsB);

                float3 n = normalize(float3(-gx * ReliefScaleC, -gy * ReliefScaleC, 1.0));
                float lambert = max(dot(n, sunLocal), 0.0);
                float shaded = ambient + (1.0 - ambient) * lambert;
                // 'flat' is a reserved word in SkSL, hence the name.
                float flatLight = ambient + (1.0 - ambient) * max(sunLocal.z, 0.0);
                light *= 1.0 + hillshade * (shaded / max(flatLight, 1e-4) - 1.0);
            }

            if (globeLight > 0.0) {
                float3 viewNormal = float3(d.x, -d.y, w);
                float lambert = max(dot(viewNormal, sunView), 0.0);
                light *= 1.0 - globeLight * (1.0 - lambert);
            }

            color = half4(clamp(color.rgb * half(light), half(0.0), half(1.0)), 1.0);

            // Feather the limb by one pixel so the silhouette is not stair-stepped.
            float edge = clamp((1.0 - sqrt(r2)) * radius, 0.0, 1.0);
            return half4(color.rgb * half(edge), half(edge));
        }
        """;

    private static SKRuntimeEffect? Effect
    {
        get
        {
            lock (Gate)
            {
                if (_effect != null || _compileError != null) return _effect;

                string source = Sksl.Replace("ReliefScaleC",
                    ReliefScale.ToString("0.0######", CultureInfo.InvariantCulture));

                _effect = SKRuntimeEffect.CreateShader(source, out string errors);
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

    /// <summary>
    /// Fractional octave count for a given globe radius in pixels. Chosen so the finest octave sits
    /// near one pixel: as the globe grows on screen, more octaves become worth evaluating.
    /// </summary>
    public static float OctavesFor(double radiusPixels, double detailFrequency)
    {
        double finest = Math.Max(1.0, radiusPixels / 6.0);           // cycles per radian at pixel scale
        double octaves = Math.Log2(finest / Math.Max(1e-3, detailFrequency));
        return (float)Math.Clamp(octaves, 0.0, MaxOctaves);
    }

    /// <summary>Draws the globe. Returns false if the shader is unavailable, so callers can fall back.</summary>
    public static bool Draw(SKCanvas canvas, Planet planet, RenderOptions options,
                            OrthographicProjection projection, TerrainAtlas atlas, int width, int height)
    {
        var effect = Effect;
        if (effect == null) return false;

        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);
        using var fieldShader = SKShader.CreateImage(atlas.Fields,
            SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);
        using var lutShader = SKShader.CreateImage(atlas.BiomeLut,
            SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);
        using var riverShader = SKShader.CreateImage(atlas.Rivers,
            SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, sampling);

        double radius = projection.Radius;
        double pixelAngle = radius > 0 ? 1.0 / radius : 1.0;

        // Detail starts just past what the mesh itself can express, so it adds sub-cell structure
        // rather than fighting the tectonic shapes.
        double meshFrequency = Math.Sqrt(planet.RegionCount) / 2.0;
        double detailFrequency = Math.Max(4.0, meshFrequency * options.DetailFrequencyScale);

        ComputeAnchors(projection.ToViewer, detailFrequency, planet.Options.Seed,
                       out float[] anchorCell, out float[] anchorFrac,
                       out float[] maskCell, out float[] maskFrac);

        // Honour the day/night clock: the sun's local direction at the view centre.
        (double azDeg, double altDeg) = options.SunAt(options.CameraLatitude, options.CameraLongitude);
        float az = (float)(azDeg * Math.PI / 180.0);
        float alt = (float)(altDeg * Math.PI / 180.0);
        var sunLocal = new[]
        {
            (float)(Math.Cos(alt) * Math.Sin(az)),
            (float)(Math.Cos(alt) * Math.Cos(az)),
            (float)Math.Sin(alt)
        };

        var riverTint = Palette.Lerp(Palette.Of(Biome.ShallowWater), Palette.Of(Biome.Ocean), 0.35);

        using var uniforms = new SKRuntimeEffectUniforms(effect)
        {
            ["lutSize"] = new[] { (float)atlas.BiomeLut.Width, (float)atlas.BiomeLut.Height },
            ["center"] = new[] { projection.Center.X, projection.Center.Y },
            ["radius"] = (float)radius,
            ["camRight"] = ToFloats(projection.Right),
            ["camUp"] = ToFloats(projection.Up),
            ["camFwd"] = ToFloats(projection.ToViewer),
            ["sunLocal"] = sunLocal,
            ["sunView"] = sunLocal,
            ["detailFreq"] = (float)detailFrequency,
            ["detailAmp"] = (float)options.DetailAmplitude,
            ["octaves"] = OctavesFor(radius, detailFrequency),
            ["ridged"] = (float)Math.Clamp(options.DetailRidged, 0, 1),
            ["pixelAngle"] = (float)pixelAngle,
            ["lapse"] = (float)planet.Options.TemperatureLapseRate,
            ["ambient"] = (float)options.Ambient,
            ["hillshade"] = (float)options.HillshadeStrength,
            ["globeLight"] = (float)options.GlobeLighting,
            ["iceTemp"] = (float)Biomes.IceTemperature,
            ["beachLevel"] = 0.015f,
            ["elevTint"] = (float)options.ElevationTint,
            ["riverCarve"] = 0.05f,
            ["deepColor"] = ToColorF(Palette.Of(Biome.DeepOcean)),
            ["shallowColor"] = ToColorF(Palette.Of(Biome.ShallowWater)),
            ["seaIceColor"] = ToColorF(Palette.Of(Biome.SeaIce)),
            ["iceColor"] = ToColorF(Palette.Of(Biome.Ice)),
            ["beachColor"] = ToColorF(Palette.Of(Biome.Beach)),
            ["riverTint"] = ToColorF(riverTint),
            ["anchorCell"] = anchorCell,
            ["anchorFrac"] = anchorFrac,
            ["ampTab"] = AmplitudeTable(),
            ["maskCell"] = maskCell,
            ["maskFrac"] = maskFrac
        };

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

    /// <summary>
    /// Computes the camera's noise-lattice coordinates per octave in double precision: the integer
    /// lattice cell (wrapped to the hash period) and the fractional position inside it. The shader
    /// adds only small pixel deltas to these, which is what keeps the noise stable at deep zoom --
    /// float alone runs out of mantissa near octave frequencies in the millions.
    /// Shared with <see cref="SurfaceView"/>, whose rays use the same anchored lattice.
    /// </summary>
    public static void ComputeAnchors(Vec3 camera, double detailFrequency, int seed,
                                       out float[] anchorCell, out float[] anchorFrac,
                                       out float[] maskCell, out float[] maskFrac)
    {
        anchorCell = new float[MaxOctaves * 3];
        anchorFrac = new float[MaxOctaves * 3];
        ComputeAnchors(camera, detailFrequency, seed, anchorCell, anchorFrac);

        maskCell = new float[3];
        maskFrac = new float[3];
        WarpAnchor(camera, detailFrequency, seed, maskCell, maskFrac);
    }

    /// <summary>The same for as many octaves as there is room for, coarsest first.</summary>
    internal static void ComputeAnchors(Vec3 camera, double detailFrequency, int seed, Span<float> cell, Span<float> frac)
    {
        // Each octave lives on a rotated copy of the lattice (the shaders rotate their deltas the
        // same way). Without this, ridged noise puts crests along the shared grid: gradient noise
        // is exactly zero at every lattice corner, and 1-2|n| turns those zeros into ridge lines.
        double cx = camera.X, cy = camera.Y, cz = camera.Z;
        double f = detailFrequency;
        for (int i = 0; i * 3 < cell.Length; i++)
        {
            Anchor(cx, cy, cz, f, seed, i, cell, frac, i * 3);
            (cx, cy, cz) = RotateOctave(cx, cy, cz);
            f *= 2;
        }
    }

    /// <summary>The low-frequency mask's coordinates alone, for callers that need no octaves yet.</summary>
    internal static void WarpAnchor(Vec3 camera, double detailFrequency, int seed, Span<float> cell, Span<float> frac)
        => Anchor(camera.X, camera.Y, camera.Z, detailFrequency * 0.35, seed, MaxOctaves, cell, frac, 0);

    /// <summary>
    /// One lattice coordinate at the given frequency, split into the wrapped integer cell and the
    /// fraction inside it. <paramref name="salt"/> offsets each layer so none repeats another.
    /// </summary>
    internal static void Anchor(double x, double y, double z, double frequency, int seed, int salt,
                                Span<float> cells, Span<float> fracs, int offset)
    {
        double seedBase = (seed & 0xFFFF) * 0.61803398874989;
        Span<double> c = stackalloc double[] { x, y, z };
        for (int j = 0; j < 3; j++)
        {
            double a = c[j] * frequency + seedBase * (13.7 + salt * 7.13 + j * 3.9);
            double cell = Math.Floor(a);
            double wrapped = cell % Period;
            if (wrapped < 0) wrapped += Period;
            cells[offset + j] = (float)wrapped;
            fracs[offset + j] = (float)(a - cell);
        }
    }

    /// <summary>
    /// The fixed per-octave lattice rotation, matching OCT_ROT in the shaders (column-major, so
    /// this is m*v with the same columns). The rotation angle is ~61 degrees around a skew axis:
    /// no small power returns to the identity, so octave lattices never re-align. (An earlier
    /// version rotated by exactly 90 degrees -- R^4 = I -- which re-aligned every fourth octave
    /// and let ridged crests reinforce into a visible world-space grid.)
    /// </summary>
    internal static (double x, double y, double z) RotateOctave(double x, double y, double z)
        => (0.62161 * x - 0.78333 * y,
            0.64647 * x + 0.51305 * y - 0.56464 * z,
            0.44229 * x + 0.35101 * y + 0.82534 * z);

    private static float[] ToFloats(Vec3 v) => new[] { (float)v.X, (float)v.Y, (float)v.Z };

    private static float[] ToColorF(SKColor c)
        => new[] { c.Red / 255f, c.Green / 255f, c.Blue / 255f, 1f };
}
