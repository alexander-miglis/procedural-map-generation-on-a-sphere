// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The house of a great lord or of the king himself, before anybody drew a facade with a ruler.
public static partial class Architecture
{
    /// <summary>Lozenges of burnt bricks laid into a brick wall, one over the other.</summary>
    private static void EnglishDiaper(Mason m, in Facade f, float x, float y0, float y1, float w, in EnglishMasonry t)
    {
        if (!m.Near || t.Wall != KitMaterial.Brick) return;
        int count = Math.Max(1, (int)MathF.Round((y1 - y0) / (w * 1.35f)));
        float h = (y1 - y0) / count;
        uint burnt = Rgb(0.44f, 0.36f, 0.38f);
        for (int i = 0; i < count; i++)
        {
            Span<Vector2> p = [new(x, y0 + i * h), new(x + w / 2, y0 + (i + 0.5f) * h), new(x, y0 + (i + 1) * h), new(x - w / 2, y0 + (i + 0.5f) * h)];
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = p[k], b = p[(k + 1) % 4];
                m.Bar(f, burnt, a.X, a.Y, b.X, b.Y, 0.10f, 0.012f + 0.005f * (k % 2), false, KitMaterial.Brick, true);
            }
        }
    }

    /// <summary>
    /// A palace of brick with stone dressings round a cobbled court, after the early parts of Hampton Court, or in stone after
    /// Haddon and Penshurst: a gatehouse with four turrets, lodgings with tall chimneys, and across the court the great hall
    /// with its louvre, between the kitchens and the chapel.
    /// </summary>
    private static KitMesh EnglishPalace(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1511);
        var m = new Mason("english palace", seed, lod);
        // 0 lead caps and gabled wings, 1 battlements and corner turrets, 2 stone with a square tower, 3 stone caps and gabled wings.
        int kind = seed % 4, side = (seed / 4 + seed) % 2 == 0 ? 1 : -1;
        EnglishMasonry t = EnglishMasonryOf(rng, kind != 2);
        const float hx = 21.6f, front = 13.4f, back = -15.2f, deep = 6.4f, wing = 6.2f, hallDeep = 8.8f, storey = 3.7f;
        float eaves = Draw(rng, 7.0f, 7.5f), rise = Draw(rng, 3.4f, 3.9f), up = storey + 0.95f;
        float court = front - deep, inner = hx - wing, foot = back + hallDeep, gz = front - deep / 2 + 0.1f;
        const float gate = 4.5f, depth = 3.9f;
        bool gabled = kind is 0 or 3;
        float tx = kind == 2 ? side * 3.0f : 0;

        // The lodgings on the street side, left and right of the gate.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float end = gabled ? inner : hx, x0 = s < 0 ? -end : tx + gate, x1 = s < 0 ? tx - gate : end, mid = (x0 + x1) / 2, w = x1 - x0;
            float a = s < 0 ? -inner : x0, b = s < 0 ? x1 : inner;
            int bays = Math.Max(2, (int)MathF.Round(w / 3.4f)), few = Math.Max(2, (int)MathF.Round((b - a) / 4.0f));
            float[] street = EnglishBays(-w / 2, w / 2, bays);
            EnglishRange(m, x0, x1, court, front, eaves, rise, true, q => q switch
            {
                0 => EnglishRooms(street, 1.1f, up, t, -1, true),
                2 => EnglishRooms(EnglishBays(mid - b, mid - a, few), 1.1f, up, t, s < 0 ? 0 : few - 1),
                _ => !gabled && (q == 1) == (s > 0) ? [EnglishCasement(0, 1.1f, 1.6f, 1.5f, t.Dressed), EnglishCasement(0, up, 2.0f, 2.0f, t.Dressed)] : null
            }, true, t, s < 0 && gabled ? wing / 2 - 0.05f : 0.3f, s > 0 && gabled ? wing / 2 - 0.05f : 0.3f, storey);
            Facade f = Facade.Around(0, x0, x1, court, front);
            if (!m.Far) EnglishCrest(m, f, -w / 2, w / 2, eaves, t);
            if (!m.Far) EnglishCrest(m, Facade.Around(2, x0, x1, court, front), mid - b - (s > 0 && !gabled ? 0.35f : 0), mid - a + (s < 0 && !gabled ? 0.35f : 0), eaves, t, false, true);
            for (int i = 0; i + 1 < bays; i++) EnglishDiaper(m, f, (street[i] + street[i + 1]) / 2, storey + 0.35f, eaves - 0.35f, 1.0f, t);
            EnglishStack(m, x0 + w * 0.5f, front - deep / 2 - 0.9f, eaves + rise * 0.5f, eaves + rise + 0.6f, eaves + rise + 2.9f, 3, t.Wall, t.Tint, t.Dressed, 0, true);
        }

        // The wings beside the court. Some come forward to the street and show it a gable.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x0 = s < 0 ? -hx : inner, x1 = s < 0 ? -inner : hx, z1 = gabled ? front + 0.9f : court, length = z1 - foot, cz = (z1 + foot) / 2;
            // Behind it lies the kitchen, whose roof is as high, or the taller chapel; its ridge runs into either of them.
            float run = s == side ? 3.2f : hallDeep / 2 - 0.1f;
            float[] rooms = EnglishBays(-length / 2, length / 2, gabled ? 6 : 5), yard = EnglishBays(foot - cz, court - cz, 4);
            EnglishRange(m, x0, x1, foot, z1, eaves, rise, false, q => q switch
            {
                0 => gabled ? [EnglishCasement(0, 1.1f, 2.6f, 1.7f, t.Dressed) with { Uprights = 3 }, EnglishCasement(0, up, 3.0f, 2.2f, t.Dressed) with { Uprights = 3, Landmark = true }] : null,
                2 => null,
                _ => (q == 1) == (s > 0) ? EnglishRooms(q == 1 ? Array.ConvertAll(rooms, z => -z) : rooms, 1.1f, up, t)
                    : EnglishRooms(q == 1 ? Array.ConvertAll(yard, z => -z) : yard, 1.1f, up, t, 1)
            }, true, t, run, gabled ? 0 : deep / 2 - 0.05f, storey);
            Facade outer = Facade.Around(s > 0 ? 1 : 3, x0, x1, foot, z1), yardSide = Facade.Around(s > 0 ? 3 : 1, x0, x1, foot, z1);
            if (!m.Far)
            {
                EnglishCrest(m, outer, -length / 2, length / 2, eaves, t, false, true);
                float a = s > 0 ? foot - cz : cz - court, b = s > 0 ? court - cz : cz - foot;
                EnglishCrest(m, yardSide, a, b, eaves, t, true, true);
            }
            // The hearths stand between the windows.
            foreach (int k in (ReadOnlySpan<int>)[1, rooms.Length - 1])
                EnglishStack(m, s * (hx + 0.12f), foot + length * k / rooms.Length, 0, eaves + 1.9f, eaves + rise + 2.7f, 3, t.Wall, t.Tint, t.Dressed, QuarterTurn, k > 1);
            if (gabled)
            {
                Facade g = Facade.Around(0, x0, x1, foot, z1);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) EnglishDiaper(m, g, k * 2.3f, 0.6f, eaves - 0.4f, 1.0f, t);
                MonumentShield(m, g, 0, eaves + 0.9f, 0.9f, 1.1f, 0.10f, s > 0 ? t.Paint : t.Second, s > 0 ? t.Second : t.Paint, (seed + s + 1) % 3);
            }
            else if (kind == 1)
                EnglishTurret(m, s * (hx - 0.25f), front - 0.25f, 1.15f, eaves + 3.4f, t.Wall, t.Tint, t, 0, [storey, eaves]);
        }
        if (kind == 2)
            // The old tower, which stood here before the house.
            using (m.At(-side * (hx - 3.3f), 0, front - 3.2f))
                EnglishTower(m, 3.6f, 14.5f, 0.4f, [storey, 9.3f], q => q == 0 || (q == 1) == (side < 0) && q != 2 ? [EnglishCasement(0, 1.1f, 1.0f, 1.3f, t.Dressed), EnglishCasement(0, up, 1.6f, 1.9f, t.Dressed)] : [], 0, t, t.Wall, t.Tint, 0, 0, false);

        EnglishPalaceHall(m, t, hx, back, foot, inner, eaves, rise, side, seed);

        // The gate.
        float high = kind == 2 ? Draw(rng, 14, 15.5f) : Draw(rng, 17, 19.5f);
        using (m.At(tx, 0, gz))
        {
            EnglishGatehouse(m, gate, depth, high, 1.3f, kind switch { 0 => 1, 3 => 2, _ => 0 }, 3.8f, 5.0f, kind == 2 ? [6.0f, 10.2f] : [6.0f, 10.1f, 14.0f], eaves + rise, t, seed);
            Flagpole(m, 0, high + 0.1f, 0, 6.5f, t.Oak);
            foreach (int q in (ReadOnlySpan<int>)[1, 3])
                EnglishDiaper(m, Facade.Around(q, -gate, gate, -depth, depth), 1.75f, eaves + rise + 0.4f, high - 0.5f, 1.1f, t);
        }

        EnglishCourt(m, -inner, inner, foot, court, kind == 2, tx, t);
        m.Quad(KitMaterial.Cobble, Rgb(0.80f, 0.78f, 0.74f), new(tx - 1.85f, 0.04f, gz + depth), new(tx + 1.85f, 0.04f, gz + depth), new(tx + 1.85f, 0.04f, gz - depth), new(tx - 1.85f, 0.04f, gz - depth));
        Vector3 middle = new(kind == 2 ? tx : -side * 8, 0, (foot + court) / 2);
        using (m.At(middle.X, 0, middle.Z)) EnglishCentre(m, kind == 2 ? 0 : seed / 4 % 2 == 0 ? 1 : 2, t, seed, middle);
        m.Mesh.Footprint = new(22.9f, 15.9f);
        return m.Mesh;
    }

    /// <summary>The great hall across the court, with the kitchens at its low end and the chapel at its high end.</summary>
    /// <param name="side">On which side the chapel lies.</param>
    private static void EnglishPalaceHall(Mason m, in EnglishMasonry t, float hx, float back, float foot, float inner, float eaves, float rise, int side, int seed)
    {
        const float low = -9.6f, dais = 10.0f;
        float high = eaves + 3.4f, pitch = 5.9f, chapelHigh = eaves + 1.3f, chapelPitch = 4.6f;
        EnglishMasonry u = t;
        (float X0, float X1) Span(float a, float b) => side > 0 ? (a, b) : (-b, -a);

        // The kitchens.
        var (k0, k1) = Span(-hx, low);
        float kw = k1 - k0;
        EnglishRange(m, k0, k1, back, foot, eaves, rise, true, s => s switch
        {
            // Towards the court only the strip between the wing and the hall shows.
            0 => [new Opening(side * (low - inner) / 2 - (k0 + k1) / 2, 0, 1.6f, 2.7f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = u.Dressed, Frame = 0.28f, Depth = 0.35f, Tint = u.Oak }],
            2 => EnglishRooms(EnglishBays(-kw / 2, kw / 2, 3), 1.1f, 4.65f, u),
            _ => (s == 1) == (side < 0) ? [EnglishCasement(0, 1.1f, 1.8f, 1.6f, u.Dressed), EnglishCasement(0, 4.65f, 2.0f, 1.9f, u.Dressed)] : null
        }, true, t, 0.3f, 0.3f, 3.7f);
        foreach (int i in (ReadOnlySpan<int>)[0, 1])
            // A chimney wide enough to roast an ox under.
            EnglishStack(m, k0 + kw * (i + 1) / 3, back - 0.05f, 0, eaves + 2.2f, eaves + rise + 3.0f, 3, t.Wall, t.Tint, t.Dressed, 0, i == 1);

        // The chapel.
        var (c0, c1) = Span(dais, hx);
        float cw = c1 - c0;
        Opening light = EnglishLight(0, 2.3f, 2.0f, chapelHigh - 3.1f, t.Dressed);
        EnglishRange(m, c0, c1, back, foot, chapelHigh, chapelPitch, true, s => s switch
        {
            0 => [light with { X = side * ((dais + inner) / 2) - (c0 + c1) / 2 }],
            2 => Row(3, cw - 0.6f, light with { Landmark = false }),
            _ => (s == 1) == (side > 0) ? [EnglishLight(0, 2.8f, 4.2f, chapelHigh - 0.6f, u.Dressed)] : null
        }, true, t, 0.3f, 0.3f);
        if (!m.Far) EnglishFleche(m, side * (hx - 2.2f), chapelHigh + chapelPitch, (back + foot) / 2, 0.55f, 4.6f, t);

        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            if (m.Far) break;
            // Towards the court the kitchens have a battlement only as far as the wing.
            float from = s == 0 ? inner + 0.35f : hx;
            var (a0, a1) = Span(-from, low);
            var (b0, b1) = Span(dais, hx);
            Facade f = Facade.Around(s, 0, 0, back, foot);
            EnglishCrest(m, f, s == 0 ? a0 : -a1, s == 0 ? a1 : -a0, eaves, t, false, s == 2);
            EnglishCrest(m, f, s == 0 ? b0 : -b1, s == 0 ? b1 : -b0, chapelHigh, t, false, s == 2);
        }

        // The hall itself, higher than both.
        var (h0, h1) = Span(low, dais);
        float hw = h1 - h0, bay = hw / 5;
        Opening tall = EnglishLight(0, 4.0f, 2.1f, high - 5.0f, t.Dressed);
        var ways = new List<Opening>();
        for (int i = 0; i < 4; i++) ways.Add(tall with { X = side * (-hw / 2 + bay * (i + 0.5f)) });
        EnglishRange(m, h0, h1, back, foot, high, pitch, true, s => s switch { 0 => ways, 2 => Row(5, hw, tall with { Landmark = false, Levels = 2 }), _ => [] }, true, t);
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, h0, h1, back, foot);
            EnglishCrest(m, f, -hw / 2, hw / 2, high, t, m.Far, s == 2);
            for (int i = 0; i < 6 && !m.Far; i++)
            {
                float x = -hw / 2 + bay * i + (i == 0 ? 0.35f : i == 5 ? -0.35f : 0);
                Buttress(m, f, x, high - 0.4f, 0.62f, 0.62f, t.Wall, t.Tint, t.Dressed);
                if (s == 2 && (!m.Near || i % 2 == 1)) continue;
                Vector3 p = f.At(x, 0, -0.16f);
                EnglishPinnacle(m, t.Dressed, p.X, high - 0.1f, p.Z, 0.48f, 3.2f);
            }
        }
        // The bay of the high table, and the porch at the other end.
        Facade face = Facade.Around(0, h0, h1, back, foot);
        EnglishOriel(m, face, side * (hw / 2 - bay / 2), 2.6f, 1.65f, high - 3.7f, t, t.Paint);
        float px = side * (low + bay * 0.5f);
        const float pw = 1.75f, pd = 2.5f, ph = 3.3f;
        using (m.At(px, 0, foot))
        {
            for (int s = 0; s < 4; s++)
            {
                if (s == 2) continue;
                Facade f = Facade.Around(s, -pw, pw, 0, pd);
                if (s == 0) m.Gable(f, 2 * pw, ph, 1.9f, [new Opening(0, 0, 1.7f, 2.9f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.32f, Depth = 0.4f, Tint = t.Paint, Landmark = true }], t.Wall, t.Tint);
                else m.Wall(f, pd, ph, [], t.Wall, t.Tint);
                if (s == 0) EnglishCoping(m, f, 2 * pw, ph, 1.9f, t, true);
            }
            m.Roof(new RoofPlan(2 * pw, -0.4f, m.Far ? pd : pd - 0.3f, ph, 1.9f) { Material = t.Cover, Tint = t.CoverTint, EdgeTint = t.Oak, Eave = 0.15f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = t.Wall, GableTint = t.Tint });
        }
        // The smoke of the hearth in the middle of the floor goes out by the louvre.
        float ridge = high + pitch, mz = (back + foot) / 2;
        EnglishFleche(m, (h0 + h1) / 2, ridge, mz, 1.15f, 8.6f, t);
        m.Anchor("chimney", new((h0 + h1) / 2, ridge + 3.0f, mz), Vector3.UnitY);
    }
}
