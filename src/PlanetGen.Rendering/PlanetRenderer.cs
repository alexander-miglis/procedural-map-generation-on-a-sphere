using PlanetGen.Core.Generation;
using PlanetGen.Core.Geometry;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>Draws a <see cref="Planet"/> onto a Skia canvas.</summary>
public static class PlanetRenderer
{
    /// <summary>How strongly the elevation gradient tilts the shading normal.</summary>
    private const double NormalBump = 12.0;

    /// <summary>
    /// Draws <paramref name="planet"/> onto <paramref name="canvas"/>.
    ///
    /// Setting fastPreview drops antialiasing on the cell fills. The cells tile watertight so
    /// there are no seams to smooth between them, and at high resolution antialiasing tens of
    /// thousands of polygons is the single biggest cost in the frame -- so the interactive pass
    /// uses it and the final frame does not.
    /// </summary>
    public static void Render(SKCanvas canvas, Planet planet, RenderOptions options, int width, int height,
                              bool fastPreview = false)
    {
        if (options.Projection == ProjectionKind.Surface)
        {
            canvas.Clear(options.Background);
            if (SurfaceView.Draw(canvas, planet, options, AtlasFor(planet, options.RiverThreshold), width, height))
                return;

            // No usable shader on this machine: show the globe instead of a blank canvas.
            var fallback = options.Clone();
            fallback.Projection = ProjectionKind.Globe;
            Render(canvas, planet, fallback, width, height, fastPreview);
            return;
        }

        var projection = MapProjection.Create(options.Projection, width, height, options);
        var mesh = planet.Mesh;

        // Project every Voronoi corner once, up front. Cells and every edge overlay then work from
        // triangle indices instead of re-projecting shared corners.
        projection.Prepare(mesh);

        canvas.Clear(options.Background);

        if (options.ShowStarfield && options.Projection == ProjectionKind.Globe)
            DrawStarfield(canvas, width, height, planet.Options.Seed);

        using var outline = projection.CreateOutline();

        canvas.Save();
        canvas.ClipPath(outline, SKClipOperation.Intersect, antialias: true);

        // A base fill means the hairline gaps between cells read as ocean, not as background.
        using (var basePaint = new SKPaint { IsAntialias = true, Color = Palette.Of(Biome.DeepOcean) })
            canvas.DrawPath(outline, basePaint);

        bool continuous = options.ContinuousTerrain
                       && options.ColorMode == ColorMode.Biome
                       && projection is OrthographicProjection globeProjection
                       && ContinuousTerrain.Draw(canvas, planet, options, globeProjection,
                                                 AtlasFor(planet, options.RiverThreshold), width, height);

        if (!continuous) DrawRegions(canvas, planet, options, projection, fastPreview);

        // Stroke widths are authored against a 900px frame. Without this a river stays 2px wide
        // whether the globe is 500 or 2160 pixels tall, so on a 4K display every line feature
        // thins to an invisible hairline.
        float lineScale = (float)Math.Max(0.5, Math.Min(width, height) / 900.0);

        if (options.ShowCellEdges) DrawCellEdges(canvas, planet, projection, lineScale);
        if (options.ShowDelaunay) DrawDelaunay(canvas, planet, projection, lineScale);
        // The shader draws its own (detail-refined) coast, which the mesh coastline would contradict.
        if (options.ShowCoastline && !continuous) DrawCoastline(canvas, planet, projection, options, lineScale);
        if (options.ShowRivers) DrawRivers(canvas, planet, projection, options, lineScale);
        if (options.ShowRealms || options.ShowSeaLanes || options.ShowRoads || options.ShowSettlements || options.ShowTradeRoutes)
            CivilizationOverlay.Draw(canvas, planet, projection, options, lineScale);
        if (options.ShowPlateBoundaries) DrawPlateBoundaries(canvas, planet, projection, options, lineScale);
        if (options.ShowGraticule) DrawGraticule(canvas, projection, options, lineScale);
        if (options.ShowWind) DrawWind(canvas, planet, projection, lineScale);
        if (options.ShowRegionPoints) DrawRegionPoints(canvas, planet, projection, lineScale);

        canvas.Restore();

        DrawOutlineStroke(canvas, outline, options, lineScale);
        if (options.ShowTradeRoutes) TradeOverlay.DrawKey(canvas, width, height, lineScale);
        if (options.ShowLegend) DrawLegend(canvas, planet, options, width, height, lineScale);
    }

    // Building river curves and baking textures costs real time, so keep them for whichever
    // planet (and river threshold) is being drawn. Rendering happens from both the UI thread and
    // a worker, hence the lock.
    private static readonly object AtlasGate = new();
    private static Planet? _cachePlanet;
    private static double _cacheThreshold = double.NaN;
    private static List<RiverPolyline>? _smoothedRivers;
    private static TerrainAtlas? _atlas;

    private static void EnsureRiverCache(Planet planet, double threshold)
    {
        if (ReferenceEquals(_cachePlanet, planet) && threshold == _cacheThreshold && _smoothedRivers != null)
            return;

        _smoothedRivers = RiverGeometry.Smooth(planet.BuildRiverPolylines(threshold), planet.Options.Seed);
        _atlas?.Dispose();
        _atlas = null;
        _cachePlanet = planet;
        _cacheThreshold = threshold;
    }

    private static List<RiverPolyline> SmoothedRiversFor(Planet planet, double threshold)
    {
        lock (AtlasGate)
        {
            EnsureRiverCache(planet, threshold);
            return _smoothedRivers!;
        }
    }

    /// <summary>What has to be worked out about a planet before it can be drawn on a globe or a map.</summary>
    public sealed class Maps
    {
        internal Planet Planet { get; }
        internal double Threshold { get; }
        internal List<RiverPolyline> Rivers { get; }
        internal TerrainAtlas Atlas { get; }

        /// <summary>Takes seconds, so not on the thread of a window. Then <see cref="Use"/> them there.</summary>
        public Maps(Planet planet, double riverThreshold)
        {
            (Planet, Threshold) = (planet, riverThreshold);
            Rivers = RiverGeometry.Smooth(planet.BuildRiverPolylines(riverThreshold), planet.Options.Seed);
            Atlas = TerrainAtlas.Build(planet, Rivers);
        }
    }

    /// <summary>Whether <see cref="Render"/> can draw this planet without working out its <see cref="Maps"/> first.</summary>
    public static bool Ready(Planet planet, double riverThreshold)
    {
        lock (AtlasGate) return ReferenceEquals(_cachePlanet, planet) && _cacheThreshold == riverThreshold && _atlas != null;
    }

    /// <summary>Puts these maps in the place of the ones in use.</summary>
    public static void Use(Maps maps)
    {
        lock (AtlasGate)
        {
            _atlas?.Dispose();
            (_cachePlanet, _cacheThreshold, _smoothedRivers, _atlas) = (maps.Planet, maps.Threshold, maps.Rivers, maps.Atlas);
        }
    }

    private static TerrainAtlas AtlasFor(Planet planet, double threshold)
    {
        lock (AtlasGate)
        {
            EnsureRiverCache(planet, threshold);
            return _atlas ??= TerrainAtlas.Build(planet, _smoothedRivers!);
        }
    }

    /// <summary>Renders to a new bitmap. Convenient for file export and for offscreen caching.</summary>
    public static SKBitmap RenderToBitmap(Planet planet, RenderOptions options, int width, int height,
                                          bool fastPreview = false)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
            Render(canvas, planet, options, width, height, fastPreview);
        return bitmap;
    }

    public static void SavePng(Planet planet, RenderOptions options, int width, int height, string path)
    {
        using var bitmap = RenderToBitmap(planet, options, width, height);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        data.SaveTo(stream);
    }

    // ------------------------------------------------------------------ regions

    private static void DrawRegions(SKCanvas canvas, Planet planet, RenderOptions options,
                                    MapProjection projection, bool fastPreview)
    {
        var mesh = planet.Mesh;
        int n = mesh.RegionCount;

        var lighting = new Lighting(options, projection);
        double spacing = 2.0 / Math.Sqrt(Math.Max(1, n));

        using var paint = new SKPaint { IsAntialias = !fastPreview, Style = SKPaintStyle.Fill };
        using var path = new SKPath();

        var globe = projection as OrthographicProjection;
        Vec3 toViewer = globe?.ToViewer ?? default;
        double cullDot = -Math.Min(0.5, 4 * spacing);

        for (int r = 0; r < n; r++)
        {
            // Cheap early reject on the far hemisphere; the margin keeps cells that straddle
            // the limb, which AppendRing then culls exactly.
            if (globe != null && mesh.RegionXyz[r].Dot(toViewer) < cullDot) continue;

            path.Rewind();
            if (!projection.AppendRing(mesh.TrianglesOf(r), path)) continue;

            paint.Color = Palette.Shade(BaseColor(planet, options, r), lighting.Factor(planet, r, spacing));
            canvas.DrawPath(path, paint);
        }
    }

    private static SKColor BaseColor(Planet planet, RenderOptions options, int r)
    {
        double e = planet.RegionElevation[r];

        SKColor color = options.ColorMode switch
        {
            ColorMode.Biome => Palette.Of(planet.RegionBiome[r]),
            ColorMode.Elevation => Palette.Elevation(e),
            ColorMode.Moisture => e < 0 ? new SKColor(0x22, 0x2A, 0x3A) : Palette.Moisture(planet.RegionMoisture[r]),
            ColorMode.Temperature => Palette.Temperature(planet.RegionTemperature[r]),
            ColorMode.Plates => Palette.PlateColor(planet.RegionPlate[r], planet.PlateIsOceanic[planet.RegionPlate[r]]),
            ColorMode.Relief => e < 0 ? new SKColor(0x33, 0x3B, 0x4A) : Palette.Lerp(new SKColor(0x6E, 0x6A, 0x62), new SKColor(0xEA, 0xE6, 0xDE), Math.Clamp(e, 0, 1)),
            ColorMode.LandAndSea => e < 0 ? new SKColor(0x24, 0x3A, 0x66) : new SKColor(0x9C, 0xA8, 0x7E),
            _ => SKColors.Magenta
        };

        // Lighten high ground and darken the deeps so relief reads even in flat colour modes.
        if (options.ElevationTint > 0 && options.ColorMode is ColorMode.Biome or ColorMode.LandAndSea)
        {
            double t = options.ElevationTint * (e >= 0 ? e * 0.7 : e * 0.5);
            color = Palette.Lerp(color, t >= 0 ? SKColors.White : SKColors.Black, Math.Abs(t));
        }

        return color;
    }

    /// <summary>Combines terrain hill shading with the whole-sphere lit/unlit gradient.</summary>
    private sealed class Lighting
    {
        private readonly RenderOptions _options;
        private readonly OrthographicProjection? _globe;
        private readonly double _lx, _ly, _lz;      // sun direction in the local east/north/up frame
        private readonly double _flatShade;
        private readonly Vec3 _viewSun;

        public Lighting(RenderOptions options, MapProjection projection)
        {
            _options = options;
            _globe = projection as OrthographicProjection;

            // Honour the day/night clock: the sun's local direction at the view centre.
            (double azDeg, double altDeg) = options.SunAt(options.CameraLatitude, options.CameraLongitude);
            double az = azDeg * Math.PI / 180.0;
            double alt = altDeg * Math.PI / 180.0;
            _lx = Math.Cos(alt) * Math.Sin(az);
            _ly = Math.Cos(alt) * Math.Cos(az);
            _lz = Math.Sin(alt);

            // Shading of perfectly flat ground, used to normalise so flat terrain stays unshaded.
            _flatShade = options.Ambient + (1 - options.Ambient) * Math.Max(0, _lz);
            if (_flatShade <= 1e-6) _flatShade = 1e-6;

            // Same direction, but interpreted in screen space for the globe's overall lighting.
            _viewSun = new Vec3(_lx, _ly, _lz).Normalized();
        }

        public double Factor(Planet planet, int r, double spacing)
        {
            double light = 1.0;

            if (_options.HillshadeStrength > 0)
            {
                Vec3 p = planet.Mesh.RegionXyz[r];
                Vec3.TangentFrame(p, out Vec3 east, out Vec3 north);
                Vec3 g = planet.RegionGradient[r];

                // Gradient expressed as rise per neighbour step, which is scale independent.
                double ge = g.Dot(east) * spacing * NormalBump;
                double gn = g.Dot(north) * spacing * NormalBump;

                double len = Math.Sqrt(ge * ge + gn * gn + 1);
                double nx = -ge / len, ny = -gn / len, nz = 1 / len;

                double lambert = Math.Max(0, nx * _lx + ny * _ly + nz * _lz);
                double shade = _options.Ambient + (1 - _options.Ambient) * lambert;
                light *= 1 + _options.HillshadeStrength * (shade / _flatShade - 1);
            }

            if (_globe != null && _options.GlobeLighting > 0)
            {
                Vec3 p = planet.Mesh.RegionXyz[r];
                var viewNormal = new Vec3(
                    p.Dot(_globe.Right), p.Dot(_globe.Up), p.Dot(_globe.ToViewer));
                double lambert = Math.Max(0, viewNormal.Dot(_viewSun));
                light *= 1 - _options.GlobeLighting * (1 - lambert);
            }

            return light;
        }
    }

    // ------------------------------------------------------------------ overlays

    private static void DrawCoastline(SKCanvas canvas, Planet planet, MapProjection projection, RenderOptions options, float lineScale)
    {
        var mesh = planet.Mesh;
        using var path = new SKPath();
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = (float)options.CoastlineWidth * lineScale,
            Color = new SKColor(0x14, 0x1C, 0x28, 0xC0)
        };

        for (int s = 0; s < mesh.SideCount; s++)
        {
            int opposite = mesh.Halfedges[s];
            if (opposite < s) continue;

            int a = mesh.SideBeginRegion(s), b = mesh.SideEndRegion(s);
            bool landA = planet.RegionElevation[a] >= 0;
            bool landB = planet.RegionElevation[b] >= 0;
            if (landA == landB) continue;

            AppendDualEdge(mesh, s, projection, path);
        }

        canvas.DrawPath(path, paint);
    }

    /// <summary>Kilometres across an Earth-sized planet's diameter, for physical river widths.</summary>
    private const double PlanetDiameterKm = 12742.0;

    private static void DrawRivers(SKCanvas canvas, Planet planet, MapProjection projection, RenderOptions options, float lineScale)
    {
        var rivers = SmoothedRiversFor(planet, options.RiverThreshold);

        // On the globe, cull rivers outside the visible cap: at deep zoom that is almost all of
        // them, and projecting tens of thousands of hidden segments would dominate the frame.
        var globe = projection as OrthographicProjection;
        Vec3 toViewer = globe?.ToViewer ?? default;
        double minDot = -2;
        double pxPerKm = 0;
        if (globe != null)
        {
            double visible = Math.Min(1.0, 0.75 * Math.Max(projection.Width, projection.Height) / globe.Radius);
            minDot = Math.Sqrt(Math.Max(0, 1 - visible * visible)) - 0.03;
            pxPerKm = 2 * globe.Radius / PlanetDiameterKm;
        }

        // Bucket by width so a handful of DrawPath calls cover thousands of segments.
        const int buckets = 6;
        var paths = new SKPath[buckets];
        for (int i = 0; i < buckets; i++) paths[i] = new SKPath();

        foreach (var river in rivers)
        {
            Vec3[] pts = river.Points;
            double[] strength = river.Strength;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                if (globe != null && pts[i].Dot(toViewer) < minDot && pts[i + 1].Dot(toViewer) < minDot)
                    continue;

                double s = 0.5 * (strength[i] + strength[i + 1]);
                int bucket = Math.Clamp((int)(s * buckets), 0, buckets - 1);
                projection.AppendSegment(pts[i], pts[i + 1], paths[bucket]);
            }
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            Color = new SKColor(0x3E, 0x6E, 0xA8)
        };

        for (int i = 0; i < buckets; i++)
        {
            double s = (i + 0.5) / buckets;

            // Map-style width for reading the network at a distance...
            double widthPx = options.RiverWidth * (0.35 + 1.15 * s) * lineScale;

            // ...converging to the river's physical width once zoomed close enough for it to
            // matter. Capped: past that the baked valley in the terrain shader carries the scale,
            // and the polyline resolution could not support kilometre-crisp banks anyway.
            if (pxPerKm > 0)
            {
                double widthKm = 0.2 + 6.0 * s * s;
                widthPx = Math.Max(widthPx, Math.Min(400, widthKm * pxPerKm));
            }

            paint.StrokeWidth = (float)widthPx;
            canvas.DrawPath(paths[i], paint);
            paths[i].Dispose();
        }

        // A lake is a wide place in the river. Its radius is physical, with a floor so that it can
        // be found on a world map.
        paint.Style = SKPaintStyle.Fill;
        foreach (Lake lake in planet.Lakes)
        {
            if (globe != null && lake.Position.Dot(toViewer) < minDot) continue;
            if (!projection.ProjectPoint(lake.Position, out SKPoint at)) continue;
            double radiusPx = Math.Max(lake.RadiusKm * pxPerKm, (lake.RadiusKm > 3 ? 1.6 : 0.7) * lineScale);
            canvas.DrawCircle(at, (float)radiusPx, paint);
        }
    }

    private static void DrawPlateBoundaries(SKCanvas canvas, Planet planet, MapProjection projection, RenderOptions options, float lineScale)
    {
        var mesh = planet.Mesh;
        using var converging = new SKPath();
        using var diverging = new SKPath();

        for (int s = 0; s < mesh.SideCount; s++)
        {
            int opposite = mesh.Halfedges[s];
            if (opposite < s) continue;

            int a = mesh.SideBeginRegion(s), b = mesh.SideEndRegion(s);
            if (planet.RegionPlate[a] == planet.RegionPlate[b]) continue;

            double compression = (planet.RegionCompression[a] + planet.RegionCompression[b]) / 2;
            AppendDualEdge(mesh, s, projection, compression > 0 ? converging : diverging);
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = (float)options.PlateBoundaryWidth * lineScale
        };

        paint.Color = new SKColor(0xFF, 0x5A, 0x3C, 0xE0);
        canvas.DrawPath(converging, paint);
        paint.Color = new SKColor(0x4C, 0xC9, 0xF0, 0xE0);
        canvas.DrawPath(diverging, paint);
    }

    private static void DrawCellEdges(SKCanvas canvas, Planet planet, MapProjection projection, float lineScale)
    {
        var mesh = planet.Mesh;
        using var path = new SKPath();
        for (int s = 0; s < mesh.SideCount; s++)
        {
            if (mesh.Halfedges[s] < s) continue;
            AppendDualEdge(mesh, s, projection, path);
        }
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 0.6f * lineScale,
            Color = new SKColor(0x00, 0x00, 0x00, 0x50)
        };
        canvas.DrawPath(path, paint);
    }

    private static void DrawDelaunay(SKCanvas canvas, Planet planet, MapProjection projection, float lineScale)
    {
        var mesh = planet.Mesh;
        using var path = new SKPath();
        for (int s = 0; s < mesh.SideCount; s++)
        {
            if (mesh.Halfedges[s] < s) continue;
            projection.AppendSegment(mesh.RegionXyz[mesh.SideBeginRegion(s)],
                                     mesh.RegionXyz[mesh.SideEndRegion(s)], path);
        }
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 0.5f * lineScale,
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x40)
        };
        canvas.DrawPath(path, paint);
    }

    private static void DrawRegionPoints(SKCanvas canvas, Planet planet, MapProjection projection, float lineScale)
    {
        var mesh = planet.Mesh;
        float radius = (mesh.RegionCount > 20000 ? 0.7f : mesh.RegionCount > 4000 ? 1.0f : 1.6f) * lineScale;
        using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(0xFF, 0xE0, 0x60, 0xC0) };
        for (int r = 0; r < mesh.RegionCount; r++)
        {
            if (!projection.ProjectPoint(mesh.RegionXyz[r], out SKPoint pt)) continue;
            canvas.DrawCircle(pt, radius, paint);
        }
    }

    private static void DrawGraticule(SKCanvas canvas, MapProjection projection, RenderOptions options, float lineScale)
    {
        int step = Math.Clamp(options.GraticuleStep, 5, 90);
        using var path = new SKPath();

        for (int latDeg = -90 + step; latDeg <= 90 - step; latDeg += step)
        {
            double lat = latDeg * Math.PI / 180.0;
            for (int lonDeg = -180; lonDeg < 180; lonDeg += 3)
            {
                Vec3 a = Vec3.FromLatLon(lat, lonDeg * Math.PI / 180.0);
                Vec3 b = Vec3.FromLatLon(lat, (lonDeg + 3) * Math.PI / 180.0);
                projection.AppendSegment(a, b, path);
            }
        }

        for (int lonDeg = -180; lonDeg < 180; lonDeg += step)
        {
            double lon = lonDeg * Math.PI / 180.0;
            for (int latDeg = -87; latDeg < 87; latDeg += 3)
            {
                Vec3 a = Vec3.FromLatLon(latDeg * Math.PI / 180.0, lon);
                Vec3 b = Vec3.FromLatLon((latDeg + 3) * Math.PI / 180.0, lon);
                projection.AppendSegment(a, b, path);
            }
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 0.7f * lineScale,
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x38)
        };
        canvas.DrawPath(path, paint);
    }

    private static void DrawWind(SKCanvas canvas, Planet planet, MapProjection projection, float lineScale)
    {
        var mesh = planet.Mesh;
        int stride = Math.Max(1, mesh.RegionCount / 700);
        double length = 2.2 / Math.Sqrt(mesh.RegionCount);

        using var path = new SKPath();
        for (int r = 0; r < mesh.RegionCount; r += stride)
        {
            Vec3 p = mesh.RegionXyz[r];
            Vec3 w = planet.RegionWind[r];
            Vec3 tip = (p + w * length).Normalized();
            Vec3 tail = (p - w * length).Normalized();

            projection.AppendSegment(tail, tip, path);

            // Small arrowhead: two short strokes back from the tip.
            Vec3 side = tip.Cross(w).Normalized() * (length * 0.35);
            Vec3 back = (tip - w * (length * 0.5)).Normalized();
            projection.AppendSegment(tip, (back + side).Normalized(), path);
            projection.AppendSegment(tip, (back - side).Normalized(), path);
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.0f * lineScale,
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x9A)
        };
        canvas.DrawPath(path, paint);
    }

    /// <summary>Appends the Voronoi edge dual to Delaunay side <paramref name="s"/>.</summary>
    private static void AppendDualEdge(SphereMesh mesh, int s, MapProjection projection, SKPath path)
        => projection.AppendTriangleEdge(SphereMesh.SideInnerTriangle(s), mesh.SideOuterTriangle(s), path);

    // ------------------------------------------------------------------ chrome

    private static void DrawStarfield(SKCanvas canvas, int width, int height, int seed)
    {
        var rng = new Rng(seed ^ 0x57A45);
        using var paint = new SKPaint { IsAntialias = true };
        int count = Math.Max(60, width * height / 5000);
        for (int i = 0; i < count; i++)
        {
            float x = (float)rng.Range(0, width);
            float y = (float)rng.Range(0, height);
            float r = (float)rng.Range(0.3, 1.3);
            byte a = (byte)rng.Range(40, 210);
            paint.Color = new SKColor(0xFF, 0xFF, 0xFF, a);
            canvas.DrawCircle(x, y, r, paint);
        }
    }

    private static void DrawOutlineStroke(SKCanvas canvas, SKPath outline, RenderOptions options, float lineScale)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f * lineScale,
            Color = options.Projection == ProjectionKind.Globe
                ? new SKColor(0x9C, 0xC4, 0xFF, 0x70)
                : new SKColor(0xFF, 0xFF, 0xFF, 0x50)
        };
        canvas.DrawPath(outline, paint);
    }

    private static void DrawLegend(SKCanvas canvas, Planet planet, RenderOptions options, int width, int height, float lineScale)
    {
        using var font = new SKFont(SKTypeface.Default, 12 * lineScale);
        using var text = new SKPaint { IsAntialias = true, Color = new SKColor(0xE8, 0xEC, 0xF4) };
        using var swatch = new SKPaint { IsAntialias = true };
        using var panel = new SKPaint { IsAntialias = true, Color = new SKColor(0x08, 0x0C, 0x16, 0xC8) };

        var entries = options.ColorMode == ColorMode.Biome
            ? Palette.LegendOrder.Select(b => (Biomes.DisplayName(b), Palette.Of(b))).ToList()
            : new List<(string, SKColor)>();

        string title = options.ColorMode switch
        {
            ColorMode.Biome => "Biomes",
            ColorMode.Elevation => "Elevation",
            ColorMode.Moisture => "Rainfall",
            ColorMode.Temperature => "Temperature",
            ColorMode.Plates => "Tectonic plates",
            ColorMode.Relief => "Relief",
            _ => "Land and sea"
        };

        float pad = 10 * lineScale, rowHeight = 16 * lineScale, swatchSize = 11 * lineScale;
        float panelWidth = 168 * lineScale;
        float panelHeight = pad * 2 + rowHeight * (entries.Count + 1) + (entries.Count == 0 ? 24 : 8) * lineScale;
        float x = 12 * lineScale, y = height - panelHeight - 12 * lineScale;

        canvas.DrawRoundRect(new SKRect(x, y, x + panelWidth, y + panelHeight), 6 * lineScale, 6 * lineScale, panel);

        float cursor = y + pad + 11 * lineScale;
        canvas.DrawText(title, x + pad, cursor, font, text);
        cursor += rowHeight + 4 * lineScale;

        foreach ((string name, SKColor color) in entries)
        {
            swatch.Color = color;
            canvas.DrawRect(new SKRect(x + pad, cursor - swatchSize + 2 * lineScale, x + pad + swatchSize, cursor + 2 * lineScale), swatch);
            canvas.DrawText(name, x + pad + swatchSize + 7 * lineScale, cursor, font, text);
            cursor += rowHeight;
        }

        if (entries.Count == 0)
        {
            using var smallFont = new SKFont(SKTypeface.Default, 11 * lineScale);
            canvas.DrawText($"{planet.RegionCount:N0} regions", x + pad, cursor, smallFont, text);
            cursor += 14 * lineScale;
            canvas.DrawText($"{planet.LandFraction:P0} land", x + pad, cursor, smallFont, text);
        }
    }
}
