using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// Bakes the planet's per-region fields into cube-sphere atlas textures (see <see cref="CubeMap"/>)
/// the terrain shaders sample.
///
/// The fields are drawn as Delaunay triangles with one colour per vertex, so Skia interpolates them
/// barycentrically. That is the step that turns a Voronoi mosaic into a continuous surface: sampling
/// the result gives a smooth value anywhere on the sphere instead of a piecewise-constant cell value.
///
/// Cube faces have no polar singularity, so the pole-encircling triangles bake like any others --
/// the equirectangular predecessor had to skip them and smear the gap, which produced flat disc
/// "caps" at the poles.
/// </summary>
public static class FieldTexture
{
    /// <summary>
    /// Triangles whose face coordinates fall within this bound take part in a face's bake. Covers
    /// the gutter ring plus a full triangle's extent of slack, so shapes that merely poke into the
    /// gutter from a neighbouring face are still rasterised.
    /// </summary>
    private const double FaceMargin = 1.2;

    /// <summary>
    /// Draws every Delaunay triangle into a cube atlas, one colour per vertex. Shared by all the
    /// bakes so they cannot disagree about the parameterisation.
    /// </summary>
    private static SKBitmap RasteriseRegions(Planet planet, int faceRes, int gutter, Func<int, SKColor> encode)
    {
        var bitmap = new SKBitmap(new SKImageInfo(faceRes * 3, faceRes * 2,
                                                  SKColorType.Rgba8888, SKAlphaType.Opaque));
        var mesh = planet.Mesh;
        int triangleCount = mesh.TriangleCount;

        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        // Vertex colours are modulated with the paint colour, which defaults to opaque black
        // and would multiply every vertex to zero. White passes them through unchanged.
        using var paint = new SKPaint { IsAntialias = false, Color = SKColors.White };

        var vertices = new List<SKPoint>(triangleCount);
        var colors = new List<SKColor>(triangleCount);

        for (int face = 0; face < 6; face++)
        {
            vertices.Clear();
            colors.Clear();

            for (int t = 0; t < triangleCount; t++)
            {
                int a = mesh.Triangles[3 * t], b = mesh.Triangles[3 * t + 1], c = mesh.Triangles[3 * t + 2];

                if (!CubeMap.TryProjectToFace(mesh.RegionXyz[a], face, out double ua, out double va) ||
                    !CubeMap.TryProjectToFace(mesh.RegionXyz[b], face, out double ub, out double vb) ||
                    !CubeMap.TryProjectToFace(mesh.RegionXyz[c], face, out double uc, out double vc))
                    continue;

                double nearest = Math.Min(Math.Min(
                    Math.Max(Math.Abs(ua), Math.Abs(va)),
                    Math.Max(Math.Abs(ub), Math.Abs(vb))),
                    Math.Max(Math.Abs(uc), Math.Abs(vc)));
                if (nearest > FaceMargin) continue;

                vertices.Add(new SKPoint(CubeMap.ToTilePixel(ua, faceRes, gutter), CubeMap.ToTilePixel(va, faceRes, gutter)));
                vertices.Add(new SKPoint(CubeMap.ToTilePixel(ub, faceRes, gutter), CubeMap.ToTilePixel(vb, faceRes, gutter)));
                vertices.Add(new SKPoint(CubeMap.ToTilePixel(uc, faceRes, gutter), CubeMap.ToTilePixel(vc, faceRes, gutter)));
                colors.Add(encode(a));
                colors.Add(encode(b));
                colors.Add(encode(c));
            }

            int ox = face % 3 * faceRes, oy = face / 3 * faceRes;
            canvas.Save();
            canvas.ClipRect(new SKRect(ox, oy, ox + faceRes, oy + faceRes));
            canvas.Translate(ox, oy);
            // Build the vertex object explicitly and hold it across the draw. The array overload of
            // DrawVertices creates an SKVertices internally and passes only its native handle down,
            // so the wrapper is unreachable for the duration of the native call and its finaliser is
            // free to release the SkVertices while Skia is still reading it. That is a segfault
            // inside sk_canvas_draw_vertices, non-deterministic and more likely the bigger the mesh:
            // .NET 8 almost never collected in that window, .NET 10 does it regularly above ~60k
            // regions. The `using` keeps a strong reference to the end of the draw and frees the
            // native object deterministically afterwards.
            using var verts = SKVertices.CreateCopy(SKVertexMode.Triangles, vertices.ToArray(), colors.ToArray());
            canvas.DrawVertices(verts, SKBlendMode.Modulate, paint);
            canvas.Restore();
        }

        return bitmap;
    }

    /// <summary>Elevation on a bare (gutterless) grid, for the erosion solver to work on.</summary>
    internal static float[] RasteriseElevationGrid(Planet planet, int faceRes)
    {
        using var bitmap = RasteriseRegions(planet, faceRes, 0, r =>
        {
            double e = Math.Clamp(planet.RegionElevation[r], -1, 1);
            byte v = (byte)Math.Round((e + 1) * 0.5 * 255);
            return new SKColor(v, v, v);
        });

        var height = new float[6 * faceRes * faceRes];
        for (int face = 0; face < 6; face++)
        {
            int ox = face % 3 * faceRes, oy = face / 3 * faceRes;
            int b = face * faceRes * faceRes;
            for (int y = 0; y < faceRes; y++)
                for (int x = 0; x < faceRes; x++)
                    height[b + y * faceRes + x] = bitmap.GetPixel(ox + x, oy + y).Red / 255f * 2f - 1f;
        }
        return height;
    }

    /// <summary>
    /// Channel layout: R = elevation remapped from -1..1 into 0..1, G = moisture, B = temperature.
    /// When <paramref name="erosion"/> is supplied its eroded height replaces the elevation channel,
    /// so every renderer sampling this atlas inherits the drainage networks.
    /// </summary>
    public static SKBitmap BakeFields(Planet planet, ErodedTerrain? erosion = null)
    {
        var bitmap = RasteriseRegions(planet, CubeMap.FaceRes, CubeMap.Gutter, r => new SKColor(
            (byte)Math.Round((Math.Clamp(planet.RegionElevation[r], -1, 1) + 1) * 0.5 * 255),
            (byte)Math.Round(Math.Clamp(planet.RegionMoisture[r], 0, 1) * 255),
            (byte)Math.Round(Math.Clamp(planet.RegionTemperature[r], 0, 1) * 255)));

        if (erosion != null) WriteElevation(bitmap, erosion);
        return bitmap;
    }

    /// <summary>Replaces the atlas elevation channel with the eroded field, gutters included.</summary>
    private static unsafe void WriteElevation(SKBitmap bitmap, ErodedTerrain erosion)
    {
        uint* pixels = (uint*)bitmap.GetPixels();
        int width = bitmap.Width;
        double inner = CubeMap.FaceInner;

        for (int face = 0; face < 6; face++)
        {
            (int ox, int oy) = CubeMap.TileOrigin(face);
            for (int y = 0; y < CubeMap.FaceRes; y++)
            {
                double v = (y + 0.5 - CubeMap.Gutter) / inner * 2 - 1;
                for (int x = 0; x < CubeMap.FaceRes; x++)
                {
                    double u = (x + 0.5 - CubeMap.Gutter) / inner * 2 - 1;

                    // Gutter texels lie outside this face; route them through the sphere so they
                    // carry the neighbouring face's values and bilinear sampling stays seamless.
                    (int sourceFace, double su, double sv) = CubeMap.Project(CubeMap.FaceToDirection(face, u, v));
                    float h = erosion.Sample(sourceFace, su, sv);

                    int index = (oy + y) * width + ox + x;
                    byte encoded = (byte)Math.Clamp((h + 1) * 0.5 * 255, 0, 255);
                    pixels[index] = (pixels[index] & 0xFFFFFF00u) | encoded;   // RGBA8888: R is the low byte
                }
            }
        }
    }

    /// <summary>
    /// Signed distance to the coastline (PLAN.md 3.4), encoded into R with 0.5 as the waterline.
    ///
    /// The encoding is square-root, not linear, and that is the whole trick. A byte spread
    /// linearly over the +-500 km the field can reach gives 4 km per step, so "you are standing on
    /// the beach" and "you are 4 km inland" decode to the same number -- the field is useless for
    /// precisely the question it is asked most. Square root spends most of the byte near zero:
    /// ~50 m per step at the coast, degrading to kilometres out in the deep ocean, where nothing
    /// cares.
    /// </summary>
    public static SKBitmap BakeShoreDistance(ShoreDistance shore)
    {
        const double Range = 0.08;
        var bitmap = new SKBitmap(new SKImageInfo(CubeMap.FaceRes * 3, CubeMap.FaceRes * 2,
                                                  SKColorType.Rgba8888, SKAlphaType.Opaque));
        unsafe
        {
            uint* pixels = (uint*)bitmap.GetPixels();
            int width = bitmap.Width;
            double inner = CubeMap.FaceInner;
            for (int face = 0; face < 6; face++)
            {
                (int ox, int oy) = CubeMap.TileOrigin(face);
                for (int y = 0; y < CubeMap.FaceRes; y++)
                {
                    double v = (y + 0.5 - CubeMap.Gutter) / inner * 2 - 1;
                    for (int x = 0; x < CubeMap.FaceRes; x++)
                    {
                        double u = (x + 0.5 - CubeMap.Gutter) / inner * 2 - 1;
                        float d = shore.Sample(CubeMap.FaceToDirection(face, u, v).Normalized());
                        double t = Math.Clamp(d / Range, -1, 1);
                        double q = Math.Sign(t) * Math.Sqrt(Math.Abs(t));
                        byte e = (byte)Math.Clamp((q * 0.5 + 0.5) * 255, 0, 255);
                        pixels[(oy + y) * width + ox + x] = 0xFF000000u | e;   // RGBA8888: R low
                    }
                }
            }
        }
        return bitmap;
    }

    /// <summary>
    /// Terrain archetype weights (PLAN.md 2.1): R alpine, G dune sea, B mesa/plateau, A badlands.
    /// Whatever is left over is ordinary rolling country. The shader blends its noise *parameters*
    /// by these weights rather than evaluating a separate operator per archetype, which keeps the
    /// cost at one fractal evaluation while still giving each region its own character.
    /// </summary>
    public static SKBitmap BakeArchetypes(Planet planet)
    {
        // Drawn as two opaque layers and merged by hand. As one colour with badlands in the alpha
        // channel, the canvas took that weight for a transparency: it multiplied the other three
        // by it and stored an opaque alpha, so every place on the planet read as pure badlands.
        var classifier = new ArchetypeClassifier(planet);
        var weights = new ArchetypeClassifier.Weights[planet.RegionCount];
        for (int r = 0; r < weights.Length; r++) weights[r] = classifier.Of(r);

        using var first = RasteriseRegions(planet, CubeMap.FaceRes, CubeMap.Gutter, r => new SKColor(
            (byte)Math.Round(weights[r].Alpine * 255),
            (byte)Math.Round(weights[r].Dunes * 255),
            (byte)Math.Round(weights[r].Mesa * 255)));
        using var second = RasteriseRegions(planet, CubeMap.FaceRes, CubeMap.Gutter, r => new SKColor(
            (byte)Math.Round(weights[r].Badlands * 255), 0, 0));

        var merged = new SKBitmap(new SKImageInfo(first.Width, first.Height,
                                                  SKColorType.Rgba8888, SKAlphaType.Unpremul));
        unsafe
        {
            uint* rgb = (uint*)first.GetPixels(), last = (uint*)second.GetPixels(), to = (uint*)merged.GetPixels();
            for (int i = 0; i < first.Width * first.Height; i++)
                to[i] = (rgb[i] & 0x00FFFFFFu) | (last[i] << 24);   // RGBA8888: R is the low byte
        }
        return merged;
    }

    /// <summary>
    /// Rasterises the smoothed river network into the cube atlas: R = valley proximity (soft,
    /// wide), G = flow strength. The terrain shaders use it to carve valleys, damp detail noise
    /// along channels, and tint riverbeds.
    /// </summary>
    public static SKBitmap BakeRivers(IReadOnlyList<RiverPolyline> rivers)
    {
        var bitmap = new SKBitmap(new SKImageInfo(CubeMap.AtlasWidth, CubeMap.AtlasHeight,
                                                  SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);

        // Kilometres of world per face texel (a face spans a quarter circumference edge to edge;
        // treating the planet as Earth-sized for stroke widths, as elsewhere).
        double kmPerTexel = 40075.0 / 4.0 / CubeMap.FaceInner;

        const int buckets = 5;
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };

        var grouped = new List<RiverPolyline>[buckets];
        for (int i = 0; i < buckets; i++) grouped[i] = new List<RiverPolyline>();
        foreach (var river in rivers)
        {
            int bucket = Math.Clamp((int)(river.Strength.Average() * buckets), 0, buckets - 1);
            grouped[bucket].Add(river);
        }

        for (int face = 0; face < 6; face++)
        {
            (int ox, int oy) = CubeMap.TileOrigin(face);
            canvas.Save();
            canvas.ClipRect(new SKRect(ox, oy, ox + CubeMap.FaceRes, oy + CubeMap.FaceRes));
            canvas.Translate(ox, oy);

            for (int b = 0; b < buckets; b++)
            {
                if (grouped[b].Count == 0) continue;

                double bucketStrength = (b + 0.5) / buckets;
                float valleyTexels = (float)Math.Clamp((10 + 60 * bucketStrength) / kmPerTexel, 1.5, 12);
                paint.StrokeWidth = valleyTexels;
                paint.MaskFilter?.Dispose();
                paint.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, valleyTexels * 0.7f);

                foreach (var river in grouped[b])
                {
                    using var path = BuildFacePath(river.Points, face);
                    if (path == null) continue;
                    paint.Color = new SKColor(0xFF, (byte)(river.Strength.Average() * 255), 0);
                    canvas.DrawPath(path, paint);
                }
            }

            canvas.Restore();
        }

        paint.MaskFilter?.Dispose();
        return bitmap;
    }

    /// <summary>Projects a polyline onto one face, breaking the path where it leaves the face.</summary>
    private static SKPath? BuildFacePath(Vec3[] points, int face)
    {
        SKPath? path = null;
        bool penDown = false;

        foreach (var point in points)
        {
            bool visible = CubeMap.TryProjectToFace(point, face, out double u, out double v)
                        && Math.Abs(u) <= FaceMargin && Math.Abs(v) <= FaceMargin;

            if (!visible)
            {
                penDown = false;
                continue;
            }

            path ??= new SKPath();
            float x = CubeMap.ToTilePixel(u), y = CubeMap.ToTilePixel(v);
            if (penDown) path.LineTo(x, y);
            else path.MoveTo(x, y);
            penDown = true;
        }

        return path;
    }

    /// <summary>
    /// Bakes the land biome palette into a lookup table indexed by moisture (x) and temperature (y),
    /// so the shader reproduces exactly the same classification as the CPU renderer without having
    /// to restate the Whittaker table in SkSL.
    /// </summary>
    public static SKBitmap BakeBiomeLut(int size = 128)
    {
        var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Opaque));

        // One biome gives way to the next over a few percent of moisture or warmth, not at a line.
        const int Blend = 4;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int dy = -Blend; dy <= Blend; dy++)
            for (int dx = -Blend; dx <= Blend; dx++)
            {
                double moisture = (Math.Clamp(x + dx, 0, size - 1) + 0.5) / size, temperature = (Math.Clamp(y + dy, 0, size - 1) + 0.5) / size;
                SKColor c = Palette.GroundOf(Biomes.Classify(0.3, moisture, temperature));
                (r, g, b, n) = (r + c.Red, g + c.Green, b + c.Blue, n + 1);
            }
            bitmap.SetPixel(x, y, new SKColor((byte)(r / n), (byte)(g / n), (byte)(b / n)));
        }

        return bitmap;
    }
}
