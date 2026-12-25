// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The house of the monks: their church, and on its sunny side the cloister with everything they needed round it.
public static partial class Architecture
{
    /// <summary>
    /// An abbey after Fountains and Gloucester. The church lies along the back with its tower over the crossing; before it the
    /// cloister with glazed walks round a lawn, the dormitory on the east side and the cellars on the west, the refectory with
    /// the gate along the street, and an eight-sided chapter house on its own in the corner.
    /// </summary>
    private static KitMesh EnglishAbbey(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1613);
        var m = new Mason("english abbey", seed, lod);
        EnglishMasonry t = EnglishMasonryOf(rng, false);
        // The choir points one way or the other; everything is laid out by u, which grows towards the choir.
        int side = (seed + seed / 3) % 2 == 0 ? 1 : -1, crown = seed % 3;
        float X(float u) => side * u;
        (float X0, float X1) Span(float a, float b) => side > 0 ? (a, b) : (-b, -a);
        const float west = -22.6f, east = 22.6f, cz = -14.2f, nave = 3.6f, aisle = 6.9f, tu = 5.4f, arm = 3.5f, reach = 8.2f, low = 7.0f, lean = 9.2f, choirEnd = 18.6f;
        const float walkTop = 4.7f, front = 21.6f, frontBack = 14.2f, dormOut = 8.9f, dormIn = 1.9f, cellarIn = -16.8f;
        float eaves = Draw(rng, 12.2f, 12.8f), rise = Draw(rng, 4.2f, 4.7f), tower = Draw(rng, 27, 30) - (crown == 0 ? 0 : 2);
        EnglishMasonry u = t;

        // ---- The church
        var (n0, n1) = Span(west, east);
        float[] naveBays = EnglishBays(west + 1, dormIn, 5), choirBays = EnglishBays(dormOut, choirEnd, 3);
        var upper = new List<Opening>();
        foreach (float at in (float[])[.. naveBays, .. choirBays]) upper.Add(EnglishLight(X(at), lean + 0.45f, 1.04f, eaves - lean - 1.0f, t.Dressed) with { Levels = 1 });
        int endOfNave = side > 0 ? 3 : 1;
        EnglishRange(m, n0, n1, cz - nave, cz + nave, eaves, rise, true, s => s switch
        {
            0 => upper,
            2 => upper.ConvertAll(o => o with { X = -o.X, Uprights = 0 }),
            _ => s == endOfNave
                ? [EnglishLight(0, 5.6f, 4.6f, eaves - 3.6f, u.Dressed), new Opening(0, 0, 2.5f, 4.4f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = u.Dressed, Frame = 0.5f, Depth = 0.7f, Tint = u.Paint, Landmark = true }]
                : [EnglishLight(0, 3.4f, 4.8f, eaves - 1.2f, u.Dressed)]
        }, true, t);
        var (a0, a1) = Span(tu - arm, tu + arm);
        EnglishRange(m, a0, a1, cz - reach, cz + reach, eaves, rise, false, s => s switch
        {
            // Towards the cloister the roof of the dormitory leaves room for a rose only.
            0 => [new Opening(0, eaves - 0.5f, 2.9f, 2.9f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = u.Dressed, Frame = 0.3f, Depth = 0.4f, Uprights = 3, Levels = 3, Landmark = true }],
            2 => [EnglishLight(0, 4.2f, 3.8f, eaves - 2.6f, u.Dressed)],
            _ => []
        }, true, t);
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, 0, 0, cz - nave, cz + nave);
            int turn = (s == 0 ? 1 : -1) * side;
            // Only what looks at the cloister has battlements; the monks were not made of money.
            void Piece(float from, float to)
            {
                if (s == 0 && to < east) EnglishCrest(m, f, Math.Min(turn * from, turn * to), Math.Max(turn * from, turn * to), eaves, u, m.Far);
                else if (!m.Far) EnglishParapetWall(m, f, Math.Min(turn * from, turn * to), Math.Max(turn * from, turn * to), eaves, u);
            }
            Piece(west, tu - arm);
            Piece(tu + arm, east);
            for (int k = -1; k <= 1 && !m.Far; k += 2)
            {
                Facade g = Facade.Around(k > 0 ? 1 : 3, a0, a1, cz, cz);
                float from = s == 0 ? nave : -reach, to = s == 0 ? reach : -nave;
                EnglishParapetWall(m, g, k > 0 ? -to : from, k > 0 ? -from : to, eaves, t);
            }
        }

        // The aisles, lower, with their roofs leaning on the nave.
        foreach (int zs in (ReadOnlySpan<int>)[-1, 1])
            foreach (int choir in (ReadOnlySpan<int>)[0, 1])
            {
                float from = choir == 0 ? west : dormOut, to = choir == 0 ? dormIn : choirEnd;
                var (x0, x1) = Span(from, to);
                // The walk of the cloister stands before the aisle, so its windows sit over the roof of the walk.
                bool cloister = zs > 0 && choir == 0;
                int s = zs > 0 ? 0 : 2;
                Facade f = Facade.Around(s, x0, x1, cz - aisle, cz + aisle);
                // From a hill the parapet is a part of the wall.
                float mid = (x0 + x1) / 2, w = x1 - x0, top = m.Far ? low + 0.72f : low;
                float[] bays = choir == 0 ? naveBays : choirBays;
                Opening like = cloister ? EnglishLight(0, walkTop + 0.4f, 1.04f, 1.6f, t.Dressed) : EnglishLight(0, 1.5f, 1.9f, 4.6f, t.Dressed) with { Uprights = 1, Levels = zs > 0 ? 2 : 1, Landmark = false };
                var all = new List<Opening>();
                foreach (float at in bays) all.Add(like with { X = zs * (X(at) - mid) });
                m.Wall(f, w, top, all, t.Wall, t.Tint, false);
                float zo = cz + zs * (m.Far ? aisle : aisle - 0.35f), zi = cz + zs * nave, l = zs > 0 ? x0 : x1, r = zs > 0 ? x1 : x0;
                m.Quad(KitMaterial.Slate, t.Lead, new(l, m.Far ? top : low + 0.05f, zo), new(r, m.Far ? top : low + 0.05f, zo), new(r, lean, zi), new(l, lean, zi));
                if (!m.Far) m.Block(KitMaterial.Ashlar, t.Dressed, mid, low, cz + zs * (aisle - 0.175f), w - 0.02f, 0.72f, 0.35f);
                if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2, w / 2, low - 0.14f, low + 0.08f, 0.11f);
                // The end that shows.
                float end = choir == 0 ? west : choirEnd;
                int q = (end > 0) == (side > 0) ? 1 : 3;
                var e = new Facade(new(X(end), 0, cz + zs * (nave + aisle) / 2), q == 1 ? -Vector3.UnitZ : Vector3.UnitZ);
                float h = (aisle - nave) / 2;
                bool outside = e.Right.Z * zs > 0;
                m.Wall(e, [new(-h, 0), new(h, 0), new(h, outside ? top : lean), new(-h, outside ? lean : top)], choir == 0 ? [EnglishLight(0, 1.7f, 1.3f, 4.0f, t.Dressed)] : [], t.Wall, t.Tint, false);
                if (!m.Far) m.Beam(KitMaterial.Ashlar, t.Dressed, e.At(outside ? h : -h, low + 0.08f, -0.15f), e.At(outside ? -h : h, lean + 0.08f, -0.15f), 0.44f, 0.30f, true, Vector3.UnitY);
                if (cloister || m.Far) continue;
                float pitch = bays[1] - bays[0];
                for (int i = 0; i <= bays.Length; i++)
                {
                    // Where the aisle meets the transept there is no need of a pier.
                    if (i == (choir == 0 ? bays.Length : 0)) continue;
                    // Each pier outside carries a pinnacle, and an arch over the roof that props the high wall.
                    float at = X(bays[0] + (i - 0.5f) * pitch) - mid;
                    if (choir == 1) at = Math.Clamp(at, -w / 2 + 0.35f, w / 2 - 0.35f);
                    Buttress(m, f, zs * at, low - 0.3f, 0.6f, 0.68f, t.Wall, t.Tint, t.Dressed);
                    if (m.Middle && zs < 0) continue;
                    Vector3 p = f.At(zs * at, 0, -0.17f);
                    EnglishPinnacle(m, t.Dressed, p.X, low + 0.5f, p.Z, 0.52f, 3.4f);
                    if (m.Near && (i > 0 || choir > 0)) m.Beam(KitMaterial.Ashlar, t.Dressed, new(p.X, low + 1.0f, p.Z), new(p.X, eaves - 0.95f, cz + zs * (nave - 0.45f)), 0.34f, 0.42f, false);
                }
            }
        // The west front between two stair turrets, and the piers of the east end.
        foreach (int zs in (ReadOnlySpan<int>)[-1, 1])
        {
            EnglishTurret(m, X(west + 0.35f), cz + zs * (nave + 0.15f), 0.95f, eaves + 2.8f, t.Wall, t.Tint, t, seed % 4 == 3 && crown < 2 ? 1 : 2, [eaves]);
            if (m.Far) continue;
            m.Block(KitMaterial.Ashlar, t.Dressed, X(east - 0.25f), 0, cz + zs * (nave - 0.05f), 0.95f, eaves + 0.6f, 0.95f, Sides.Bottom | Sides.Top);
            EnglishPinnacle(m, t.Dressed, X(east - 0.25f), eaves + 0.6f, cz + zs * (nave - 0.05f), 0.95f, 4.2f);
        }
        using (m.At(X(tu), 0, cz))
        {
            const float half = 3.8f;
            float sill = tower - Math.Min(half * 1.25f, 5.4f) - 1.0f;
            EnglishTower(m, half, tower, 0.32f, [sill - 0.45f], _ => [], crown, t, t.Wall, t.Tint, half * Draw(rng, 3.6f, 4.4f), low + 0.6f);
            if (crown == 0) Flagpole(m, 0, tower + 0.1f, 0, 5.5f, t.Oak);
        }

        EnglishCloister(m, t, X, Span, cz + aisle, frontBack, cellarIn, dormIn, walkTop, seed, out float gu);

        // ---- The houses round it
        // The wings stand back a little from the gables of the church and of the refectory, so that their eaves end behind those.
        const float shy = 0.42f;
        var (d0, d1) = Span(dormIn, dormOut - shy);
        float dormBack = cz + reach, dz = (dormBack + frontBack) / 2, dw = frontBack - dormBack;
        // In the middle of its outer side the passage to the chapter house goes off.
        const float chapterZ = 3.4f;
        // Its roof ends within that of the refectory before it would show in the great window of the gable.
        EnglishRange(m, d0, d1, dormBack, frontBack, 7.2f, 3.3f, false, s => s switch
        {
            0 or 2 => null,
            _ => (s == 1) == (side > 0)
                ? EnglishRooms(EnglishBays(-dw / 2 + 0.4f, dw / 2 - 0.4f, 4), 1.1f, 4.7f, u)
                : Row(4, dw - 3, EnglishCasement(0, walkTop + 0.55f, 1.2f, 1.4f, u.Dressed))
        }, false, t, 0.2f, 2.35f, 3.9f);
        var (c0, c1) = Span(west + shy, cellarIn);
        float cellarBack = cz + aisle, cw = frontBack - cellarBack;
        EnglishRange(m, c0, c1, cellarBack, frontBack, 6.9f, 3.1f, false, s => s switch
        {
            0 or 2 => null,
            _ => (s == 1) == (side < 0)
                ? EnglishRooms(EnglishBays(-cw / 2 + 0.3f, cw / 2 - 0.3f, 3), 1.1f, 4.5f, u, 1)
                : Row(3, cw - 4, EnglishCasement(0, walkTop + 0.45f, 1.2f, 1.2f, u.Dressed))
        }, false, t, 0.2f, 2.3f, 3.7f);
        // Its roof is higher than the parapet of the aisle that it runs up to.
        m.Poly(t.Wall, t.Tint, [new(c1, 6.92f, cellarBack - 0.17f), new(c0, 6.92f, cellarBack - 0.17f), new((c0 + c1) / 2, 9.98f, cellarBack - 0.17f)]);
        EnglishStack(m, X((dormIn + dormOut) / 2 + 1.6f), dz - 5.4f, 8.6f, 11.6f, 13.4f, 2, t.Wall, t.Tint, t.Dressed, QuarterTurn, true);

        const float gw = 3.1f;
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
        {
            float from = k < 0 ? west : gu + gw, to = k < 0 ? gu - gw : dormOut;
            var (x0, x1) = Span(from, to);
            float w = x1 - x0, mid = (x0 + x1) / 2;
            int bays = Math.Max(1, (int)MathF.Round(w / 3.9f)), outer = k < 0 == (side > 0) ? 3 : 1;
            // Only what stands before the garth has light from it.
            float g0 = Math.Max(from, cellarIn), g1 = Math.Min(to, dormIn);
            var yard = new List<Opening>();
            foreach (float at in EnglishBays(g0, g1, Math.Max(1, (int)((g1 - g0) / 3.2f)))) yard.Add(EnglishCasement(mid - X(at), walkTop + 0.7f, 1.3f, 1.7f, t.Dressed));
            // Its roof runs on into that of the gate, up to where the window over the arch begins.
            EnglishRange(m, x0, x1, frontBack, front, 8.0f, 3.7f, true, s => s == 0 ? Row(bays, w, EnglishLight(0, 2.4f, 1.8f, 4.6f, u.Dressed) with { Uprights = 1, Levels = 2 }) : s == 2 ? yard
                : s == outer ? [EnglishLight(0, 2.8f, 2.6f, 5.6f, u.Dressed)] : null, false, t, gw - 1.25f, gw - 1.25f);
            Facade f = Facade.Around(0, x0, x1, frontBack, front);
            // Next to the gate its own buttress does for both.
            for (int i = 0; i <= bays && !m.Far; i++) if (i != (k * side < 0 ? bays : 0)) Buttress(m, f, Math.Clamp(-w / 2 + w * i / bays, -w / 2 + 0.35f, w / 2 - 0.35f), 7.4f, 0.6f, 0.65f, t.Wall, t.Tint, t.Dressed);
        }
        EnglishFleche(m, X(west + 6), 11.7f, (front + frontBack) / 2, 0.6f, 5.0f, t);
        EnglishAbbeyGate(m, t, X(gu), gw, frontBack - 0.42f, front + 0.55f, seed);
        EnglishChapterHouse(m, t, X(16.4f), chapterZ, X(dormOut - shy), side);

        // The garden of the infirmarian, with the brothers' graves, behind a wall.
        var (y0, y1) = Span(dormOut, 22.9f);
        m.Block(KitMaterial.Ashlar, t.Tint, (y0 + y1) / 2, 0, front - 0.3f, y1 - y0, 2.1f, 0.4f);
        m.Block(KitMaterial.Ashlar, t.Tint, X(22.7f), 0, (front + 9.6f) / 2 - 0.25f, 0.4f, 2.1f, front - 9.6f - 0.5f, m.Far ? Sides.Bottom | Sides.Front : Sides.Bottom);
        if (!m.Far)
        {
            m.Block(KitMaterial.Ashlar, t.Dressed, (y0 + y1) / 2, 2.1f, front - 0.3f, y1 - y0 + 0.02f, 0.18f, 0.56f, Sides.None);
            m.Block(KitMaterial.Ashlar, t.Dressed, X(22.7f), 2.1f, (front + 9.6f) / 2 - 0.28f, 0.56f, 0.17f, front - 9.6f - 0.6f, Sides.None);
            m.Damp = false;
            uint[] herbs = [Rgb(0.42f, 0.56f, 0.28f), Rgb(0.55f, 0.60f, 0.30f), Rgb(0.50f, 0.46f, 0.52f), Rgb(0.36f, 0.50f, 0.32f)];
            for (int i = 0; i < 6; i++)
            {
                float bx = X(11.4f + i % 3 * 2.7f), bz = 13.0f + i / 3 * 3.3f;
                m.Block(KitMaterial.Straw, herbs[(i + seed) % 4], bx, 0, bz, 1.98f, 0.36f, 2.38f);
            }
            for (int i = 0; i < 3 && m.Near; i++)
            {
                float gx = X(19.9f + i % 2 * 1.4f), gz = 13.2f + i / 2 * 2.8f;
                using var _ = m.At(gx, 0, gz);
                m.Block(KitMaterial.Ashlar, t.Dressed, 0, 0, 0, 0.17f, 1.05f + 0.1f * (i % 3), 0.14f);
                m.Block(KitMaterial.Ashlar, t.Dressed, 0, 0.66f, 0, 0.62f, 0.17f, 0.12f, Sides.None);
            }
            m.Damp = true;
        }
        m.Mesh.Footprint = new(23.6f, 22.8f);
        return m.Mesh;
    }

    /// <summary>A plain parapet along the top of a wall, for where a battlement would be wasted.</summary>
    private static void EnglishParapetWall(Mason m, in Facade f, float x0, float x1, float y, in EnglishMasonry t)
    {
        using var _ = m.Within(MonumentFrameOf(f, (x0 + x1) / 2, y));
        m.Block(KitMaterial.Ashlar, t.Dressed, 0, 0, -0.175f, x1 - x0 - 0.024f, 0.75f, 0.35f);
    }

    /// <summary>The square of lawn with a glazed walk on all four sides, where the monks read and washed and said nothing.</summary>
    /// <param name="gate">The bay, by its u, that stands open towards the gate.</param>
    private static void EnglishCloister(Mason m, in EnglishMasonry t, Func<float, float> X, Func<float, float, (float, float)> Span, float z0, float z1, float u0, float u1, float top, int seed, out float gate)
    {
        const float deep = 2.7f, wall = 3.3f;
        float g0 = u0 + deep, g1 = u1 - deep, h0 = z0 + deep, h1 = z1 - deep;
        float[] across = EnglishBays(g0, g1, 4), down = EnglishBays(-(h1 - h0) / 2, (h1 - h0) / 2, 4);
        gate = across[1 + seed / 2 % 2];
        var (x0, x1) = Span(g0, g1);
        var (o0, o1) = Span(u0, u1);
        float mid = (x0 + x1) / 2;
        EnglishCourt(m, x0, x1, h0, h1, true, mid, t);
        for (int s = 0; s < 4; s++)
        {
            // Walls that look inwards: the one on the far side faces the viewer.
            Facade f = s switch { 0 => Facade.Around(0, x0, x1, 0, h0), 1 => Facade.Around(1, 0, x0, h0, h1), 2 => Facade.Around(2, x0, x1, h1, 0), _ => Facade.Around(3, x1, 0, h0, h1) };
            float w = s % 2 == 0 ? x1 - x0 : h1 - h0;
            var all = new List<Opening>();
            foreach (float at in s % 2 == 0 ? across : down)
            {
                float x = s == 0 ? X(at) - mid : s == 2 ? mid - X(at) : at;
                if (s == 2 && at == gate && !m.Far) all.Add(new Opening(x, 0, 2.2f, 2.8f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.22f, Depth = 0.35f });
                else if (s != 2 || at != gate) all.Add(EnglishLight(x, 0.8f, 2.1f, 2.2f, t.Dressed) with { Uprights = 1, Levels = 1, Depth = 0.3f, Frame = 0, Landmark = false });
            }
            m.Wall(f, w, wall, all, KitMaterial.Ashlar, t.Dressed, false);
            if (s == 2 && !m.Far)
                // Through the gate one sees its other face.
                m.Wall(new Facade(f.At(0, 0, -0.35f), -f.Right), w, wall, all.FindAll(o => o.Fill == Fill.Open).ConvertAll(o => o with { X = -o.X, Depth = 0, Frame = 0 }), KitMaterial.Ashlar, Times(t.Dressed, 0.8f), false);
            if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 + (s % 2 == 0 ? 0 : 0.16f), w / 2 - (s % 2 == 0 ? 0 : 0.16f), wall - 0.10f, wall + 0.12f, 0.16f);
            for (int i = 1; i < 4 && m.Near; i++) Buttress(m, f, w * (i / 4f - 0.5f), wall - 0.2f, 0.42f, 0.42f, KitMaterial.Ashlar, t.Dressed, t.Dressed);
            // The roof leans on the houses; at the corners its slopes meet in a valley.
            float lip = m.Near ? 0.16f : 0, y = wall + (m.Near ? 0.12f : 0);
            m.Quad(KitMaterial.Slate, t.Lead, f.At(-w / 2 + lip, y, lip), f.At(w / 2 - lip, y, lip), f.At(w / 2 + deep, top, -deep), f.At(-w / 2 - deep, top, -deep));
            // Who comes in by the gate looks up at its boards.
            if (s == 2 && !m.Far) m.Quad(KitMaterial.Planks, t.Oak, f.At(w / 2, wall - 0.02f, -0.02f), f.At(-w / 2, wall - 0.02f, -0.02f), f.At(-w / 2 - deep, top - 0.12f, -deep), f.At(w / 2 + deep, top - 0.12f, -deep));
        }
        Vector3 middle = new(mid, 0, (h0 + h1) / 2);
        // The trough where they wash before they eat.
        using (m.At(middle.X, 0, middle.Z))
        {
            if (m.Far) return;
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(1.45f, 0), new(1.35f, 0.85f), new(1.10f, 0.85f), new(1.10f, 0.6f)]);
            MonumentWater(m, 8, 1.12f, 0.66f);
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Near ? [new(0.30f, 0.6f), new(0.22f, 1.5f), new(0.42f, 1.75f), new(0.42f, 1.9f), new(0.04f, 3.1f)] : [new(0.30f, 0.6f), new(0.30f, 1.8f), new(0.04f, 3.1f)]);
        }
    }

    /// <summary>The gate of the abbey: a gabled house in the row with an arch through it, and the founders over the arch.</summary>
    private static void EnglishAbbeyGate(Mason m, in EnglishMasonry t, float x, float half, float z0, float z1, int seed)
    {
        const float eaves = 9.0f, rise = 4.6f;
        // No higher than the roof of the cloister walk that it comes out under.
        var way = new Opening(0, 0, 3.4f, 4.35f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.45f, Depth = z1 - z0 };
        EnglishMasonry u = t;
        // From a hill the arch is no more than a dark spot.
        if (m.Far) way = way with { Fill = Fill.Dark, Landmark = true };
        bool far = m.Far;
        EnglishRange(m, x - half, x + half, z0, z1, eaves, rise, false, s => s switch
        {
            0 => [way, EnglishLight(0, 6.1f, 2.4f, 4.4f, u.Dressed)],
            2 => far ? [EnglishLight(0, 6.4f, 1.6f, 3.2f, u.Dressed)] : [way with { Depth = 0, Frame = 0 }, EnglishLight(0, 6.4f, 1.6f, 3.2f, u.Dressed)],
            _ => []
        }, false, t);
        Facade f = Facade.Around(0, x - half, x + half, z0, z1);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
        {
            Buttress(m, f, k * (half - 0.36f), eaves - 0.6f, 0.7f, 0.5f, t.Wall, t.Tint, t.Dressed);
            m.Anchor("torch", f.At(k * 2.25f, 2.9f, 0.38f), f.Out);
            if (!m.Near) continue;
            m.Beam(KitMaterial.Iron, White, f.At(k * 2.25f, 2.35f, -0.02f), f.At(k * 2.25f, 2.85f, 0.38f), 0.07f, 0.07f);
            m.Block(KitMaterial.Planks, t.Oak, x + k * 1.61f, 0.05f, z1 - 1.9f, 0.10f, 2.1f, 1.6f, Sides.None);
            Vector3 p = f.At(k * 1.85f, 0, 0.24f);
            m.Taper(KitMaterial.Ashlar, t.Dressed, p.X, 5.85f, p.Z, 0.26f, 0.12f, 0.62f, 0.52f, 0.42f, true, true);
            Sculpt(m, MonumentPerson(k > 0 ? Likeness.Saint : Likeness.Queen, Culture.English, seed + k, 1), MonumentLimestone, new(p.X, 6.25f, p.Z + 0.03f), 0, 1.05f);
        }
        m.Anchor("door", f.At(0, 0, 0.02f), f.Out);
        m.Quad(KitMaterial.Cobble, Rgb(0.92f, 0.86f, 0.74f), new(x - 1.65f, 0.04f, z1), new(x + 1.65f, 0.04f, z1), new(x + 1.65f, 0.04f, z0), new(x - 1.65f, 0.04f, z0));
    }

    /// <summary>
    /// The chapter house, an octagon that is nearly all window under a steep lead roof, and the vestibule that leads to it.
    /// </summary>
    /// <param name="wall">Where the wall stands from which the vestibule comes.</param>
    private static void EnglishChapterHouse(Mason m, in EnglishMasonry t, float x, float z, float wall, int side)
    {
        const float r = 5.2f, high = 8.6f, rise = 8.4f;
        float half = r * MathF.Tan(MathF.PI / 8), corner = r / MathF.Cos(MathF.PI / 8);
        using (m.At(x, 0, z))
        {
            for (int i = 0; i < 8; i++)
            {
                Facade f = MonumentSide(i, 8, r);
                // Side 2 looks to +x and side 6 to -x; one of them has the way in.
                bool way = i == (side > 0 ? 6 : 2), dim = i % 4 != 2 && (i > 4) == (side > 0) && i % 4 != 0;
                Opening light = way ? EnglishLight(0, 5.6f, 1.6f, 2.2f, t.Dressed) : EnglishLight(0, 2.2f, 2.5f, 5.4f, t.Dressed);
                // The sides next to the way in have their windows walled up behind the tracery, for the stalls of the prior and the abbot.
                m.Wall(f, 2 * half, high, dim ? [] : [light], t.Wall, t.Tint, false);
                if (dim && !m.Far) EnglishBlank(m, f, 0, light.Y, light.W, light.H, KitMaterial.Ashlar, Times(t.Dressed, 0.6f), t.Dressed, 0.2f);
                if (!dim) EnglishTracery(m, f, light, t.Dressed);
            }
            if (m.Far) MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(r, high), new(0.05f, high + rise)]);
            else
            {
                MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Near ? [new(r - 0.02f, high - 0.35f), new(r + 0.18f, high - 0.1f), new(r + 0.18f, high + 0.75f), new(r - 0.16f, high + 0.75f), new(r - 0.16f, high + 0.1f)] : [new(r, high), new(r, high + 0.75f), new(r - 0.4f, high + 0.76f)]);
                MonumentPrism(m, KitMaterial.Slate, t.Lead, 8, [new(r - 0.12f, high + 0.25f), new(r * 0.5f, high + rise * 0.48f), new(0.05f, high + rise)]);
            }
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 8;
                using var _ = m.At(MathF.Sin(a) * (corner - 0.1f), 0, MathF.Cos(a) * (corner - 0.1f), a);
                Buttress(m, new Facade(Vector3.Zero, Vector3.UnitX), 0, high - 0.5f, 0.62f, 0.95f, t.Wall, t.Tint, t.Dressed);
                EnglishPinnacle(m, t.Dressed, 0, high - 0.2f, 0.12f, 0.56f, 3.6f, true);
            }
            if (!m.Far) using (m.At(0, high + rise - 0.1f, 0)) MonumentCross(m, KitMaterial.Plaster, MonumentGilt.Tint, 1.7f, 0.12f, 3);
        }
        float from = Math.Min(wall, x - side * (r - 0.3f)), to = Math.Max(wall, x - side * (r - 0.3f));
        EnglishRange(m, from, to, z - 1.9f, z + 1.9f, 3.9f, 1.8f, true, s => s % 2 == 0 ? [] : null, false, t);
    }
}
