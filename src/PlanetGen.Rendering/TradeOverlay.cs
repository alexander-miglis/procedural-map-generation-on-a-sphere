using System.Runtime.CompilerServices;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// Draws what is bought and sold, after the manner of the old sea charts: the map faded to parchment, roads in
/// red and lanes in blue, broader where more goes along them, with barbs the way the goods go, a roundel for
/// what most of it is, and the great routes lettered along their course.
/// </summary>
internal static class TradeOverlay
{
    private static readonly SKColor Ink = new(0x2B, 0x20, 0x18), Parchment = new(0xF4, 0xEA, 0xD0);
    private static readonly SKColor FaintRoad = new(0xA9, 0x6B, 0x2C), GreatRoad = new(0xA8, 0x26, 0x1A);
    private static readonly SKColor FaintLane = new(0x3E, 0x7C, 0x9C), GreatLane = new(0x12, 0x3F, 0x78);

    /// <summary>How many roads and lanes there is room for on a frame of nine hundred pixels.</summary>
    private const int MostRoads = 650, MostLanes = 130;

    /// <summary>The course of every road and lane on the sphere, bent smooth.</summary>
    private sealed class Courses
    {
        public required Vec3[]?[] Roads { get; init; }
        public required Vec3[]?[] Lanes { get; init; }
    }

    private static readonly ConditionalWeakTable<TradeNetwork, Courses> Known = new();

    /// <summary>The goods there are roundels of on a canvas, for the key. It is drawn later, when the canvas is no longer clipped to the map.</summary>
    private static readonly ConditionalWeakTable<SKCanvas, List<Good>> SeenOn = new();

    /// <summary>One road or lane that is to be drawn.</summary>
    /// <param name="Line">On the canvas, in pieces where it leaves the visible side or the map is cut.</param>
    /// <param name="Way">1 if most goes from its start to its end, -1 if the other way, 0 if it is much the same.</param>
    private sealed record Strand(bool Sea, int Id, double Share, List<SKPoint[]> Line, int Way, Good Main, bool Great);

    /// <returns>Where there is lettering now, for whoever comes after to keep clear of.</returns>
    public static List<SKRect> Draw(SKCanvas canvas, Planet planet, MapProjection projection, RenderOptions options,
                                    Func<Vec3, bool> hidden, float scale, double zoom)
    {
        SettledLand land = Inhabitants.LandFor(planet, options);
        TradeNetwork trade = TradeNetwork.Of(land);
        Courses courses = Known.GetValue(trade, t => Trace(t, land));
        var taken = new List<SKRect>();

        // The dark of the deep sea is lifted first, or it would come through the parchment as mud.
        using (var veil = new SKPaint { Color = new SKColor(0x46, 0x50, 0x52), BlendMode = SKBlendMode.Screen })
        {
            canvas.DrawRect(0, 0, projection.Width, projection.Height, veil);
            veil.BlendMode = SKBlendMode.SrcOver;
            veil.Color = new SKColor(0xF0, 0xE2, 0xC0, 72);
            canvas.DrawRect(0, 0, projection.Width, projection.Height, veil);
        }

        // Which way the goods go that made the route great, whatever else there is on the road.
        var great = new Dictionary<(bool Sea, int Id), bool>();
        foreach (TradeLeg leg in trade.Routes.SelectMany(r => r.Legs)) great.TryAdd((leg.Sea, leg.Id), leg.Outward);
        List<Strand> strands = Choose(trade, land, courses, projection, hidden, great, zoom);

        using var pen = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        foreach (bool under in new[] { true, false })
            foreach (Strand s in strands)
            {
                float width = WidthOf(s) * scale;
                pen.StrokeWidth = under ? width + 1.7f * scale : width;
                pen.Color = under ? Parchment.WithAlpha((byte)(s.Great ? 190 : 70 + 110 * s.Share)) : ColorOf(s);
                // Ships leave no mark behind them.
                pen.PathEffect = s.Sea && !under ? SKPathEffect.CreateDash(new[] { 5.5f * scale, 2.2f * scale + width }, 0) : null;
                using var path = PathOf(s.Line);
                canvas.DrawPath(path, pen);
            }
        pen.PathEffect = null;

        foreach (Strand s in strands) if (s.Great || s.Share > 0.35) DrawBarbs(canvas, s, scale);
        DrawStops(canvas, trade, projection, hidden, scale);
        DrawNames(canvas, trade, courses, projection, hidden, scale, taken);
        SeenOn.AddOrUpdate(canvas, DrawRoundels(canvas, strands, projection, scale, taken));
        return taken;
    }

    private static float WidthOf(Strand s) => (float)((s.Great ? 1.15 : 0.3) + 2.2 * Math.Pow(s.Share, 1.5));

    private static SKColor ColorOf(Strand s)
    {
        double t = Math.Clamp(s.Great ? 0.6 + s.Share : s.Share * 1.3, 0, 1);
        SKColor c = s.Sea ? Palette.Lerp(FaintLane, GreatLane, t) : Palette.Lerp(FaintRoad, GreatRoad, t);
        return c.WithAlpha((byte)(s.Great ? 245 : 120 + 120 * t));
    }

    // ---------------------------------------------------------------- courses

    private static Courses Trace(TradeNetwork trade, SettledLand land)
    {
        var people = land.People;
        var roads = new Vec3[]?[people.Roads.Count];
        Work.For(roads.Length, i =>
        {
            if (!trade.IsOpen(i)) return;
            // The plan runs from the middle of one cell of the mesh to the next, which is a crooked way to go.
            Route road = people.Roads[i];
            Vec3[] way = road.Regions.Select(r => people.Planet.Mesh.RegionXyz[r]).ToArray();
            way[0] = people.Settlements[road.From].Position;
            way[^1] = people.Settlements[road.To].Position;
            roads[i] = Bend(way, 2);
        });
        var lanes = new Vec3[]?[land.Sea.Lanes.Count];
        for (int i = 0; i < lanes.Length; i++)
        {
            if (!trade.IsOpenAtSea(i)) continue;
            SeaLane lane = land.Sea.Lanes[i];
            // From the quay itself, so that road and lane meet in the town.
            Vec3[] way = land.Sea.StagesOf(i).Prepend(people.Settlements[lane.From].Position).Append(people.Settlements[lane.To].Position).ToArray();
            lanes[i] = Bend(way, 3);
        }
        return new Courses { Roads = roads, Lanes = lanes };
    }

    /// <summary>Takes the kinks out of a line, leaving its ends where they are.</summary>
    private static Vec3[] Bend(Vec3[] way, int passes)
    {
        for (int pass = 0; pass < passes; pass++)
        {
            var next = (Vec3[])way.Clone();
            for (int i = 1; i + 1 < way.Length; i++) next[i] = (way[i - 1] + way[i] * 2 + way[i + 1]).Normalized();
            way = next;
        }
        for (int pass = 0; pass < 2 && way.Length > 2; pass++)
        {
            // Chaikin: every corner is cut off, twice.
            var next = new List<Vec3> { way[0] };
            for (int i = 0; i + 1 < way.Length; i++)
            {
                if (i > 0) next.Add((way[i] * 3 + way[i + 1]).Normalized());
                if (i + 2 < way.Length) next.Add((way[i] + way[i + 1] * 3).Normalized());
            }
            next.Add(way[^1]);
            way = next.ToArray();
        }
        return way;
    }

    /// <summary>A line as it lies on the canvas, cut where it goes out of sight or round the back of the map.</summary>
    private static List<SKPoint[]> Lay(IEnumerable<Vec3> way, MapProjection projection, Func<Vec3, bool> hidden)
    {
        var pieces = new List<SKPoint[]>();
        var piece = new List<SKPoint>();
        void Cut()
        {
            if (piece.Count > 1) pieces.Add(piece.ToArray());
            piece.Clear();
        }
        float seam = projection.HidesFarSide ? float.PositiveInfinity : projection.Width * 0.25f;
        foreach (Vec3 p in way)
        {
            if (hidden(p) || !projection.ProjectPoint(p, out SKPoint at)) { Cut(); continue; }
            if (piece.Count > 0 && Math.Abs(piece[^1].X - at.X) > seam) Cut();
            piece.Add(at);
        }
        Cut();
        return pieces;
    }

    private static SKPath PathOf(List<SKPoint[]> line)
    {
        var path = new SKPath();
        foreach (SKPoint[] piece in line) path.AddPoly(piece, close: false);
        return path;
    }

    /// <summary>The busiest of what is in sight, as much of it as there is room for, and all of the great routes; the least first.</summary>
    private static List<Strand> Choose(TradeNetwork trade, SettledLand land, Courses courses, MapProjection projection,
                                       Func<Vec3, bool> hidden, Dictionary<(bool, int), bool> great, double zoom)
    {
        var frame = new SKRect(-20, -20, projection.Width + 20, projection.Height + 20);
        bool InSight(Vec3 p) => !hidden(p) && projection.ProjectPoint(p, out SKPoint at) && frame.Contains(at);
        var result = new List<Strand>();
        foreach (bool sea in new[] { true, false })
        {
            Vec3[]?[] ways = sea ? courses.Lanes : courses.Roads;
            // From far off the trunk roads are what matters. Close to, it is which has the most carts on it.
            double close = Geo.Smooth(2, 5, zoom);
            double Share(int i) => sea ? trade.LaneShare(i) : close * trade.RoadShare(i) + (1 - close) * Math.Pow(trade.ThroughRoad(i), 1.5);
            var seen = Enumerable.Range(0, ways.Length)
                .Where(i => ways[i] is { } w && (InSight(w[0]) || InSight(w[^1]) || InSight(w[w.Length / 2])))
                .OrderByDescending(i => great.ContainsKey((sea, i))).ThenByDescending(Share).ThenBy(i => i)
                .Take(sea ? MostLanes : MostRoads).Where(i => Share(i) > 0.03).ToList();
            foreach (int i in seen)
            {
                var (there, back) = sea ? trade.LaneTonnes(i) : trade.RoadTonnes(i);
                bool named = great.TryGetValue((sea, i), out bool outward);
                int way = named ? outward ? 1 : -1 : there > 1.25 * back ? 1 : back > 1.25 * there ? -1 : 0;
                // Close to, the road as it is and not as it was planned.
                Vec3[] course = !sea && zoom > 14 && land.Roads.StagesOf(i) is { } stages ? Bend(stages, 1) : ways[i]!;
                result.Add(new Strand(sea, i, Share(i), Lay(course, projection, hidden), way,
                                      sea ? trade.MainGoodAtSea(i) : trade.MainGoodOn(i), named));
            }
        }
        return result.OrderBy(s => s.Great).ThenBy(s => s.Share).ToList();
    }

    // ---------------------------------------------------------------- marks

    /// <summary>A place on a line and the way it runs there.</summary>
    private static bool Along(SKPoint[] line, float at, out SKPoint point, out SKPoint ahead)
    {
        for (int i = 1; i < line.Length; i++)
        {
            SKPoint step = line[i] - line[i - 1];
            float length = step.Length;
            if (at <= length && length > 0)
            {
                ahead = new SKPoint(step.X / length, step.Y / length);
                point = new SKPoint(line[i - 1].X + ahead.X * at, line[i - 1].Y + ahead.Y * at);
                return true;
            }
            at -= length;
        }
        point = ahead = default;
        return false;
    }

    private static float LengthOf(SKPoint[] line)
    {
        float sum = 0;
        for (int i = 1; i < line.Length; i++) sum += (line[i] - line[i - 1]).Length;
        return sum;
    }

    private static void DrawBarbs(SKCanvas canvas, Strand s, float scale)
    {
        if (s.Way == 0) return;
        float size = (1.7f + WidthOf(s) * 0.8f) * scale, gap = 42 * scale;
        using var fill = new SKPaint { IsAntialias = true, Color = Palette.Lerp(ColorOf(s).WithAlpha(255), SKColors.Black, 0.25) };
        foreach (SKPoint[] line in s.Line)
        {
            float length = LengthOf(line);
            if (length < 14 * scale) continue;
            int count = Math.Max(1, (int)(length / gap));
            for (int i = 0; i < count; i++)
            {
                if (!Along(line, length * (i + 0.5f) / count, out SKPoint at, out SKPoint ahead)) continue;
                float dx = ahead.X * s.Way * size, dy = ahead.Y * s.Way * size;
                using var barb = new SKPath();
                barb.MoveTo(at.X + dx * 1.3f, at.Y + dy * 1.3f);
                barb.LineTo(at.X - dx - dy, at.Y - dy + dx);
                barb.LineTo(at.X - dx * 0.35f, at.Y - dy * 0.35f);
                barb.LineTo(at.X - dx + dy, at.Y - dy - dx);
                barb.Close();
                canvas.DrawPath(barb, fill);
            }
        }
    }

    /// <summary>The towns that the great routes go through.</summary>
    private static void DrawStops(SKCanvas canvas, TradeNetwork trade, MapProjection projection, Func<Vec3, bool> hidden, float scale)
    {
        using var fill = new SKPaint { IsAntialias = true, Color = Parchment };
        using var edge = new SKPaint { IsAntialias = true, Color = Ink, Style = SKPaintStyle.Stroke, StrokeWidth = 0.7f * scale };
        foreach (int stop in trade.Routes.SelectMany(r => r.Stops).Distinct())
        {
            Settlement town = trade.People.Settlements[stop];
            if (hidden(town.Position) || !projection.ProjectPoint(town.Position, out SKPoint at)) continue;
            float r = (town.Rank == SettlementRank.Town ? 1.3f : 1.9f) * scale;
            canvas.DrawCircle(at, r, fill);
            canvas.DrawCircle(at, r, edge);
        }
    }

    // ---------------------------------------------------------------- lettering

    private static void DrawNames(SKCanvas canvas, TradeNetwork trade, Courses courses, MapProjection projection,
                                  Func<Vec3, bool> hidden, float scale, List<SKRect> taken)
    {
        using var face = SKTypeface.FromFamilyName("Georgia", SKFontStyle.Italic);
        using var halo = new SKPaint { IsAntialias = true, Color = Parchment.WithAlpha(225), Style = SKPaintStyle.Stroke, StrokeWidth = 3 * scale, StrokeJoin = SKStrokeJoin.Round };
        using var text = new SKPaint { IsAntialias = true };
        foreach (TradeRoute route in trade.Routes)
        {
            var way = new List<Vec3>();
            foreach (TradeLeg leg in route.Legs)
            {
                Vec3[] course = (leg.Sea ? courses.Lanes[leg.Id] : courses.Roads[leg.Id])!;
                way.AddRange(leg.Outward ? course : course.Reverse());
            }
            using var font = new SKFont(face, 11.5f * scale) { Edging = SKFontEdging.Antialias };
            float width = font.MeasureText(route.Name);
            text.Color = Palette.Lerp(route.BySea ? GreatLane : GreatRoad, SKColors.Black, 0.35);

            (float Bent, SKPoint[] Under, List<SKRect> Boxes)? best = null;
            foreach (SKPoint[] piece in Lay(way, projection, hidden))
            {
                float length = LengthOf(piece);
                for (float at = 0; at + width * 1.06f < length; at += Math.Max(width * 0.3f, 12))
                {
                    // Letters stand on a line much calmer than the road is.
                    const int steps = 6;
                    var under = new SKPoint[steps + 1];
                    for (int i = 0; i <= steps; i++) Along(piece, at + width * 1.06f * i / steps, out under[i], out _);
                    for (int pass = 0; pass < 3; pass++)
                        for (int i = 1; i < steps; i++)
                            under[i] = new SKPoint((under[i - 1].X + 2 * under[i].X + under[i + 1].X) / 4, (under[i - 1].Y + 2 * under[i].Y + under[i + 1].Y) / 4);
                    SKPoint chord = under[^1] - under[0];
                    if (chord.Length < width * 0.86f) continue;
                    float bent = LengthOf(under) / chord.Length - 1 + 0.12f * Math.Abs(chord.Y) / chord.Length;
                    if (best != null && best.Value.Bent <= bent) continue;
                    if (chord.X < 0) Array.Reverse(under);
                    float high = font.Size * 0.62f;
                    var boxes = under.Select(p => new SKRect(p.X - high, p.Y - high * 1.9f, p.X + high, p.Y + high * 0.4f)).ToList();
                    var frame = new SKRect(0, 0, projection.Width, projection.Height);
                    if (boxes.Any(b => !frame.Contains(b) || taken.Any(t => t.IntersectsWith(b)))) continue;
                    best = (bent, under, boxes);
                }
            }
            if (best is not { } found) continue;
            // Over the hump of a curve the letters need more room than the line under them has, so it goes on a little.
            SKPoint[] ground = found.Under;
            SKPoint back = ground[0] - ground[1], on = ground[^1] - ground[^2];
            using var line = new SKPath();
            line.MoveTo(ground[0] + new SKPoint(back.X * 0.5f, back.Y * 0.5f));
            for (int i = 0; i + 1 < ground.Length; i++)
                line.QuadTo(ground[i], new SKPoint((ground[i].X + ground[i + 1].X) / 2, (ground[i].Y + ground[i + 1].Y) / 2));
            line.LineTo(ground[^1] + new SKPoint(on.X * 0.5f, on.Y * 0.5f));
            using var measure = new SKPathMeasure(line);
            float start = Math.Max(0, (measure.Length - width) / 2), off = -4.2f * scale;
            canvas.DrawTextOnPath(route.Name, line, start, off, SKTextAlign.Left, font, halo);
            canvas.DrawTextOnPath(route.Name, line, start, off, SKTextAlign.Left, font, text);
            taken.AddRange(found.Boxes);
        }
    }

    // ---------------------------------------------------------------- what is carried

    private static List<Good> DrawRoundels(SKCanvas canvas, List<Strand> strands, MapProjection projection, float scale, List<SKRect> taken)
    {
        float r = 5.4f * scale;
        var placed = new List<(SKPoint At, Good Good)>();
        var frame = new SKRect(r, r, projection.Width - r, projection.Height - r);
        foreach (Strand s in Enumerable.Reverse(strands))
        {
            if (!s.Great && s.Share < 0.3) continue;
            foreach (SKPoint[] line in s.Line)
            {
                if (LengthOf(line) < 5 * r || !Along(line, LengthOf(line) * 0.5f, out SKPoint at, out _)) continue;
                var box = new SKRect(at.X - r, at.Y - r, at.X + r, at.Y + r);
                if (!frame.Contains(box) || taken.Any(t => t.IntersectsWith(box))) continue;
                if (placed.Any(p => (p.At - at).Length < (p.Good == s.Main ? 13 : 5) * r)) continue;
                placed.Add((at, s.Main));
                taken.Add(box);
                Roundel(canvas, s.Main, at, r, s.Sea);
            }
        }
        return placed.Select(p => p.Good).Distinct().Order().ToList();
    }

    /// <summary>What the pictures mean, on a slip of parchment in the corner.</summary>
    public static void DrawKey(SKCanvas canvas, int width, int height, float scale)
    {
        if (!SeenOn.TryGetValue(canvas, out List<Good>? goods)) return;
        using var face = SKTypeface.FromFamilyName("Georgia");
        using var font = new SKFont(face, 9.5f * scale) { Edging = SKFontEdging.Antialias };
        using var title = new SKFont(face, 12 * scale) { Edging = SKFontEdging.Antialias };
        using var text = new SKPaint { IsAntialias = true, Color = Ink };
        using var fill = new SKPaint { IsAntialias = true, Color = Parchment.WithAlpha(238) };
        using var line = new SKPaint { IsAntialias = true, Color = Ink, Style = SKPaintStyle.Stroke, StrokeWidth = 0.8f * scale };

        float pad = 9 * scale, row = 14.5f * scale, r = 5.4f * scale;
        int rows = (goods.Count + 1) / 2;
        float column = goods.Select(g => font.MeasureText(Wares.Of(g).Name)).DefaultIfEmpty(0).Max() + 2 * r + 17 * scale;
        float wide = Math.Max(2 * column, 150 * scale) + 2 * pad + 5 * scale, tall = 2 * pad + 32 * scale + rows * row;
        var slip = new SKRect(width - wide - 12 * scale, height - tall - 12 * scale, width - 12 * scale, height - 12 * scale);
        canvas.DrawRect(slip, fill);
        canvas.DrawRect(slip, line);
        slip.Inflate(-2.2f * scale, -2.2f * scale);
        line.StrokeWidth = 0.4f * scale;
        canvas.DrawRect(slip, line);

        float x = slip.Left + pad, y = slip.Top + pad + 8 * scale;
        canvas.DrawText("Trade", x, y, title, text);
        y += 15 * scale;
        line.StrokeWidth = 2 * scale;
        float half = (slip.Width - 2 * pad) / 2;
        foreach (bool sea in new[] { false, true })
        {
            float at = x + (sea ? half : 0);
            line.Color = sea ? GreatLane : GreatRoad;
            line.PathEffect = sea ? SKPathEffect.CreateDash(new[] { 5.5f * scale, 3.4f * scale }, 0) : null;
            canvas.DrawLine(at, y - 3 * scale, at + 22 * scale, y - 3 * scale, line);
            canvas.DrawText(sea ? "by sea" : "by road", at + 28 * scale, y, font, text);
        }
        y += 6 * scale;
        for (int i = 0; i < goods.Count; i++)
        {
            var at = new SKPoint(x + r + (i / rows) * half, y + (i % rows + 0.5f) * row);
            Roundel(canvas, goods[i], at, r, null);
            canvas.DrawText(Wares.Of(goods[i]).Name, at.X + r + 5 * scale, at.Y + 3.3f * scale, font, text);
        }
    }

    /// <summary>A coin with a picture of the goods on it, rimmed red for the road and blue for the sea.</summary>
    internal static void Roundel(SKCanvas canvas, Good good, SKPoint at, float r, bool? sea)
    {
        using var fill = new SKPaint { IsAntialias = true, Color = Parchment };
        using var rim = new SKPaint { IsAntialias = true, Color = sea == null ? Ink : sea.Value ? GreatLane : GreatRoad, Style = SKPaintStyle.Stroke, StrokeWidth = r * 0.2f };
        canvas.DrawCircle(at, r, fill);
        canvas.DrawCircle(at, r, rim);
        var (color, picture) = TradeEmblems.Of(good);
        canvas.Save();
        canvas.Translate(at.X, at.Y);
        canvas.Scale(r * 0.072f);
        fill.Color = color;
        canvas.DrawPath(picture, fill);
        canvas.Restore();
    }
}

/// <summary>A small picture and a colour for each of the goods. Drawn in a box from -10 to 10.</summary>
internal static class TradeEmblems
{
    private static readonly (SKColor Color, SKPath Picture)[] Table = Wares.All.Select(w => Draw(w.Good)).ToArray();

    public static (SKColor Color, SKPath Picture) Of(Good good) => Table[(int)good];

    private static string Disc(double x, double y, double r)
        => FormattableString.Invariant($"M{x - r} {y} a{r} {r} 0 1 0 {2 * r} 0 a{r} {r} 0 1 0 {-2 * r} 0 Z ");

    private static (SKColor, SKPath) Draw(Good good)
    {
        // Pictures with a hole in them say so.
        var (color, hollow, data) = good switch
        {
            Good.Grain => (0xB8860Bu, false, "M-.8 10 L.8 10 L.8 -4 L-.8 -4Z M0 -10 C2.4 -8 2.4 -6 0 -4 C-2.4 -6 -2.4 -8 0 -10Z "
                + "M1 -2 C2 -6 5 -7 7 -6 C6 -3 4 -1 1 -1Z M-1 -2 C-2 -6 -5 -7 -7 -6 C-6 -3 -4 -1 -1 -1Z "
                + "M1 3 C2 -1 5 -2 7 -1 C6 2 4 4 1 4Z M-1 3 C-2 -1 -5 -2 -7 -1 C-6 2 -4 4 -1 4Z"),
            Good.Flour => (0xA08C6Au, false, "M-3.5 -9 L3.5 -9 L2 -6 C9 -3 8 9 5 9 L-5 9 C-8 9 -9 -3 -2 -6Z"),
            Good.Ale => (0xA5661Fu, true, "M-7 -7 L3 -7 L3 -4 L8 -4 L8 5 L3 5 L3 9 L-7 9Z M3 -1.5 L3 2.5 L5.5 2.5 L5.5 -1.5Z"),
            Good.Wine => (0x7B1838u, false, "M-6 -9 L6 -9 C7 -2 4 1 1.2 2 L1.2 7 L5 9 L-5 9 L-1.2 7 L-1.2 2 C-4 1 -7 -2 -6 -9Z"),
            Good.OliveOil => (0x6B7A1Eu, false, "M0 -10 C4 -4 7 0 7 3.5 C7 7.5 3.5 9.5 0 9.5 C-3.5 9.5 -7 7.5 -7 3.5 C-7 0 -4 -4 0 -10Z"),
            Good.SaltFish => (0x3F6F87u, true, "M-10 0 C-6 -7 3 -7 6 -1 L10 -5 L10 5 L6 1 C3 7 -6 7 -10 0Z " + Disc(-5.5, -1, 1.1)),
            Good.Salt => (0x7C8A94u, false, "M-10 7 L-4 -3 L0 -8 L4 -3 L10 7Z"),
            Good.Honey => (0xD08A12u, true, "M0 -9.5 L8.3 -4.7 L8.3 4.7 L0 9.5 L-8.3 4.7 L-8.3 -4.7Z M0 -4.8 L-4.2 -2.4 L-4.2 2.4 L0 4.8 L4.2 2.4 L4.2 -2.4Z"),
            Good.Spices => (0xA63A14u, false, Disc(-4.4, 3.5, 3.9) + Disc(4.4, 3.5, 3.9) + Disc(0, -4.2, 3.9)),
            Good.Wool => (0x8D8268u, false, Disc(-4.5, 1.5, 4.6) + Disc(4.5, 1.5, 4.6) + Disc(0, -3, 5) + Disc(0, 4, 4.6)),
            Good.Cloth => (0xB3202Cu, false, "M-8 -8 L8 -8 L8 -3.6 L-8 -3.6Z M-8 -2.2 L8 -2.2 L8 2.2 L-8 2.2Z M-8 3.6 L8 3.6 L8 8 L-8 8Z"),
            Good.Linen => (0x4F6FB5u, false, string.Concat(Enumerable.Range(0, 5).Select(i => Disc(5.4 * Math.Sin(i * 1.2566), -5.4 * Math.Cos(i * 1.2566), 3.5)))),
            Good.Silk => (0x9A2C84u, false, "M-10 -5 C-3 -12 3 0 10 -6 L10 4 C3 10 -3 -2 -10 5Z"),
            Good.Dyes => (0x2F4C9Eu, false, Disc(-1.5, 2, 6.4) + Disc(6.4, -5, 2.9) + Disc(-4, -7.6, 1.9)),
            Good.Furs => (0x6E4A2Bu, false, "M0 -10 L2 -6.5 L8 -9 L5.5 -3 L6 4 L9 9 L3 6.5 L0 10 L-3 6.5 L-9 9 L-6 4 L-5.5 -3 L-8 -9 L-2 -6.5Z"),
            Good.Hides => (0x8C5A33u, false, "M-10 -9 C-4 -4 4 -4 10 -9 C5 -3 5 3 10 9 C4 4 -4 4 -10 9 C-5 3 -5 -3 -10 -9Z"),
            Good.Timber => (0x5F6B2Bu, true, Disc(-4.6, 4, 4.4) + Disc(4.6, 4, 4.4) + Disc(0, -4.2, 4.4) + Disc(-4.6, 4, 1.8) + Disc(4.6, 4, 1.8) + Disc(0, -4.2, 1.8)),
            Good.Tar => (0x33302Eu, true, "M-5 -9 L5 -9 C8 -4 8 4 5 9 L-5 9 C-8 4 -8 -4 -5 -9Z M-6.8 -5 L6.8 -5 L7 -3 L-7 -3Z M-7 3 L7 3 L6.8 5 L-6.8 5Z"),
            Good.Stone => (0x77736Au, false, "M-9 -7.5 L-.8 -7.5 L-.8 -.8 L-9 -.8Z M.8 -7.5 L9 -7.5 L9 -.8 L.8 -.8Z M-5 .8 L5 .8 L5 7.5 L-5 7.5Z"),
            Good.Iron => (0x474E57u, false, "M-10 -7 L9 -7 L9 -2 C4 -2 3 0 3 3 L7 6 L7 9 L-7 9 L-7 6 L-3 3 C-3 0 -5 -2 -10 -7Z"),
            Good.Copper => (0xB3612Bu, false, "M-6 -5 L6 -5 L10 6 L-10 6Z"),
            Good.Silver => (0x6A7F92u, true, Disc(0, 0, 9) + "M-1.4 -6.4 L1.4 -6.4 L1.4 -1.4 L6.4 -1.4 L6.4 1.4 L1.4 1.4 L1.4 6.4 L-1.4 6.4 L-1.4 1.4 L-6.4 1.4 L-6.4 -1.4 L-1.4 -1.4Z"),
            Good.Tools => (0x39424Eu, false, "M0 -11 L1.8 -8 L1.8 3 L6.5 3 L6.5 5.4 L1.5 5.4 L1.5 10.5 L-1.5 10.5 L-1.5 5.4 L-6.5 5.4 L-6.5 3 L-1.8 3 L-1.8 -8Z"),
            Good.Pottery => (0xA4512Bu, false, "M-4 -9.5 L4 -9.5 L2.6 -5.5 C9 -2 8 6 3.4 9.5 L-3.4 9.5 C-8 6 -9 -2 -2.6 -5.5Z"),
            Good.Books => (0x5B2E6Bu, true, "M-7.5 -9 L7.5 -9 L7.5 9 L-7.5 9Z M-4.5 -5.6 L-4.5 -3.4 L4.5 -3.4 L4.5 -5.6Z M-4.5 -1.2 L-4.5 1 L4.5 1 L4.5 -1.2Z"),
            _ => (0x5A3B1Eu, false, "M-8 -9 L-4 -9 L-4 1 C-4 6 4 6 4 1 L4 -9 L8 -9 L8 1 C8 11.5 -8 11.5 -8 1Z")
        };
        SKPath path = SKPath.ParseSvgPathData(data);
        path.FillType = hollow ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
        return (new SKColor((byte)(color >> 16), (byte)(color >> 8), (byte)color), path);
    }
}
