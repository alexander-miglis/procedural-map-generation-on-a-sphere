using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>Draws towns, roads, sea lanes and borders on the map projections.</summary>
internal static class CivilizationOverlay
{
    private static readonly SKColor Ink = new(0x2B, 0x20, 0x18);
    private static readonly SKColor Parchment = new(0xF4, 0xEA, 0xD0);

    public static void Draw(SKCanvas canvas, Planet planet, MapProjection projection, RenderOptions options, float lineScale)
    {
        Civilization civ = Inhabitants.For(planet, options);

        // On a globe half the planet is behind the other half, and AppendSegment only clips the limb.
        var globe = projection as OrthographicProjection;
        bool Hidden(Vec3 p) => globe != null && p.Dot(globe.ToViewer) < 0;

        // Zoomed in there is room for more, so symbols grow and lesser places get their names.
        double zoom = globe != null ? globe.Radius / (0.47 * Math.Min(projection.Width, projection.Height)) : 1;
        float scale = lineScale * (float)Math.Clamp(Math.Pow(zoom, 0.3), 1, 2.2);

        if (options.ShowRealms) DrawBorders(canvas, planet, civ, projection, Hidden, scale);
        if (options.ShowSeaLanes) DrawLanes(canvas, planet, civ, projection, Hidden, scale);
        if (options.ShowRoads) DrawRoads(canvas, planet, civ, projection, Hidden, scale);
        List<SKRect>? lettered = options.ShowTradeRoutes ? TradeOverlay.Draw(canvas, planet, projection, options, Hidden, scale, zoom) : null;
        if (options.ShowSettlements) DrawSettlements(canvas, civ, projection, Hidden, scale, zoom, lettered);
    }

    private static void DrawBorders(SKCanvas canvas, Planet planet, Civilization civ, MapProjection projection,
                                    Func<Vec3, bool> hidden, float scale)
    {
        var mesh = planet.Mesh;
        using var path = new SKPath();
        for (int s = 0; s < mesh.SideCount; s++)
        {
            int opposite = mesh.Halfedges[s];
            if (opposite < s) continue;
            int a = civ.RegionRealm[mesh.SideBeginRegion(s)], b = civ.RegionRealm[mesh.SideEndRegion(s)];
            if (a == b || a < 0 || b < 0 || hidden(mesh.TriangleXyz[s / 3])) continue;
            projection.AppendTriangleEdge(s / 3, opposite / 3, path);
        }
        using var paint = Stroke(new SKColor(0x9A, 0x22, 0x22, 170), 1.3f * scale);
        paint.PathEffect = SKPathEffect.CreateDash(new[] { 5 * scale, 3 * scale }, 0);
        canvas.DrawPath(path, paint);
    }

    private static void DrawLanes(SKCanvas canvas, Planet planet, Civilization civ, MapProjection projection,
                                  Func<Vec3, bool> hidden, float scale)
    {
        using var path = new SKPath();
        foreach (Route lane in civ.SeaLanes)
            Trace(planet, civ, lane, projection, hidden, path);
        using var paint = Stroke(new SKColor(0xD8, 0xE4, 0xF2, 120), 0.8f * scale);
        paint.PathEffect = SKPathEffect.CreateDash(new[] { 1.5f * scale, 4 * scale }, 0);
        canvas.DrawPath(path, paint);
    }

    private static void DrawRoads(SKCanvas canvas, Planet planet, Civilization civ, MapProjection projection,
                                  Func<Vec3, bool> hidden, float scale)
    {
        foreach (var (grade, width, alpha) in new[]
                 { (RoadGrade.Track, 0.45f, 130), (RoadGrade.Road, 0.8f, 190), (RoadGrade.Highway, 1.6f, 255) })
        {
            using var path = new SKPath();
            foreach (Route road in civ.Roads)
                if (road.Grade == grade) Trace(planet, civ, road, projection, hidden, path);
            using var paint = Stroke(new SKColor(0x6B, 0x3E, 0x1E, (byte)alpha), width * scale);
            canvas.DrawPath(path, paint);
        }
    }

    private static void Trace(Planet planet, Civilization civ, Route route, MapProjection projection,
                              Func<Vec3, bool> hidden, SKPath path)
    {
        // The ends are the towns themselves; between them, the regions' centres.
        Vec3 At(int i) => i == 0 ? civ.Settlements[route.From].Position
                        : i == route.Regions.Length - 1 ? civ.Settlements[route.To].Position
                        : planet.Mesh.RegionXyz[route.Regions[i]];
        for (int i = 1; i < route.Regions.Length; i++)
        {
            Vec3 a = At(i - 1), b = At(i);
            if (!hidden(a) && !hidden(b)) projection.AppendSegment(a, b, path);
        }
    }

    private static void DrawSettlements(SKCanvas canvas, Civilization civ, MapProjection projection,
                                        Func<Vec3, bool> hidden, float scale, double zoom, List<SKRect>? lettered)
    {
        using var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        using var edge = Stroke(Ink, 0.8f * scale);
        using var halo = Stroke(Parchment.WithAlpha(215), 2.6f * scale);
        using var text = new SKPaint { IsAntialias = true, Color = Ink };
        using var face = SKTypeface.FromFamilyName("Georgia");
        List<SKRect> taken = lettered ?? new();

        foreach (Settlement s in civ.Settlements.OrderByDescending(s => s.Rank).ThenByDescending(s => s.Population))
        {
            if (hidden(s.Position) || !projection.ProjectPoint(s.Position, out SKPoint at)) continue;
            if (at.X < 0 || at.Y < 0 || at.X > projection.Width || at.Y > projection.Height) continue;

            float r = scale * (s.Rank switch { SettlementRank.Capital => 3.8f, SettlementRank.City => 2.6f, _ => 1.1f });
            fill.Color = s.Rank == SettlementRank.Capital ? new SKColor(0xC4, 0x2B, 0x22) : s.IsPort ? new SKColor(0x2F, 0x62, 0xA8) : Ink;
            if (s.Rank == SettlementRank.Capital)
            {
                canvas.DrawRect(at.X - r, at.Y - r, 2 * r, 2 * r, fill);
                canvas.DrawRect(at.X - r, at.Y - r, 2 * r, 2 * r, edge);
            }
            else
            {
                canvas.DrawCircle(at, r, fill);
                if (s.Rank == SettlementRank.City) canvas.DrawCircle(at, r, edge);
            }

            bool named = s.Rank == SettlementRank.Capital || (s.Rank == SettlementRank.City && zoom > 1.8) || zoom > 6;
            if (!named) continue;
            using var font = new SKFont(face, scale * (s.Rank switch { SettlementRank.Capital => 11, SettlementRank.City => 9, _ => 7.5f }));
            float w = font.MeasureText(s.Name), h = font.Size;
            var box = new SKRect(at.X + r + 2 * scale, at.Y - h * 0.6f, at.X + r + 2 * scale + w, at.Y + h * 0.5f);
            if (taken.Any(t => t.IntersectsWith(box))) continue;
            taken.Add(box);
            canvas.DrawText(s.Name, box.Left, at.Y + h * 0.33f, font, halo);
            canvas.DrawText(s.Name, box.Left, at.Y + h * 0.33f, font, text);
        }
    }

    private static SKPaint Stroke(SKColor color, float width) => new()
    {
        IsAntialias = true, Style = SKPaintStyle.Stroke, Color = color, StrokeWidth = width,
        StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round
    };
}
