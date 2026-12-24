// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a French town is proud of besides its church: the belfry, the king's gate, the calvary, the garden.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>A turret hung on a corner high up, on a cone of corbelled stone.</summary>
    /// <param name="foot">Where it is as wide as it gets.</param>
    private static void FrenchGuerite(Mason m, in FrenchTown t, float x, float z, float r, float foot, float top, float hat, float epi = 1.2f)
    {
        int n = m.Pick(8, 6, 4);
        m.Lathe(t.Face, t.Stone, x, z, n, m.Near ? [new(0.05f, foot - 1.7f * r), new(r * 0.62f, foot - 0.75f * r), new(r, foot - 0.2f), new(r, top)] : [new(0.05f, foot - 1.6f * r), new(r, foot), new(r, top)], true, 0.5f);
        if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(r - 0.01f, top - 0.34f), new(r + 0.13f, top - 0.16f), new(r + 0.13f, top)], true, 0.5f);
        FrenchHat(m, x, z, r, top, hat, t.Slate, n, true, 0.26f, epi);
        if (!m.Near) return;
        float a = MathF.Atan2(x, z);
        foreach (float side in (ReadOnlySpan<float>)[-0.785f, 0.785f]) FrenchTowerLight(m, t, x, z, r, n, a + side, foot + (top - foot) * 0.35f, 0.24f, 0.8f, Fill.Dark);
    }

    /// <summary>A pinnacle that is part of the outline, and so stays on the far model.</summary>
    private static void FrenchSpike(Mason m, float x, float y, float z, float r, float h, uint tint)
    {
        // Without a moulding to stand on it has to keep within the wall.
        if (m.Near) FrenchPinnacle(m, x, y, z, r, h, tint);
        else m.Lathe(KitMaterial.Ashlar, tint, x, z, 4, [new(r * 0.56f, y), new(0.03f, y + h)], false, 0.5f);
    }

    /// <summary>
    /// A slender tower of slate that grows out of a roof: a skirt, a lantern with louvres for the bells of
    /// the clock, and a point. Returns the height of its tip.
    /// </summary>
    /// <param name="r0">Radius of the skirt at its foot, r that of the lantern.</param>
    private static float FrenchCampanile(Mason m, in FrenchTown t, float x, float z, float y, float r0, float r, float skirt, float lantern, float point, int sides = 8)
    {
        float a = y + skirt, b = a + lantern, tip = b + point;
        m.Lathe(KitMaterial.Slate, t.Slate, x, z, sides, m.Far ? [new(r0, y), new(r, a), new(r, b), new(0.05f, tip)] : [new(r0, y), new(r, a), new(r, b), new(r + 0.32f, b + 0.02f), new(r + 0.32f, b + 0.12f), new(r * 0.72f, b + point * 0.22f), new(0.05f, tip)], false, 0.5f);
        float w = 2 * r * MathF.Sin(MathF.PI / sides) - 0.36f;
        for (int i = 0; i < sides; i++) FrenchLouvre(m, t, FrenchOn(x, z, r, sides, MathF.Tau * i / sides), a + lantern * 0.18f, Math.Min(w, 0.9f), lantern * 0.68f, false);
        return tip;
    }

    /// <summary>The king's arms: three gold lilies on blue, in a stone frame.</summary>
    private static void FrenchArms(Mason m, in FrenchTown t, in Facade f, float x, float y, float h)
    {
        if (m.Far) return;
        float w = h * 0.8f;
        Facade g = f;
        void Plate(KitMaterial mat, uint tint, float k, float proud) => m.Poly(mat, tint, [g.At(x - w / 2 * k, y + h * (0.5f - 0.08f * k), proud), g.At(x, y + h * (0.5f - 0.5f * k), proud), g.At(x + w / 2 * k, y + h * (0.5f - 0.08f * k), proud), g.At(x + w / 2 * k, y + h * (0.5f + 0.5f * k), proud), g.At(x - w / 2 * k, y + h * (0.5f + 0.5f * k), proud)]);
        if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, x - w * 0.68f, x + w * 0.68f, y - h * 0.1f, y + h * 1.14f, 0.07f);
        Plate(KitMaterial.Cloth, Rgb(0.20f, 0.32f, 0.72f), 1, m.Near ? 0.078f : 0.04f);
        if (!m.Near) return;
        foreach (var (u, v) in (ReadOnlySpan<(float, float)>)[(-0.21f, 0.74f), (0.21f, 0.74f), (0, 0.34f)])
        {
            float s = h * 0.13f, cx = x + u * w, cy = y + v * h;
            m.Poly(KitMaterial.Plaster, FrenchGilt, [f.At(cx, cy - s, 0.088f), f.At(cx + s * 0.8f, cy + s * 0.25f, 0.088f), f.At(cx, cy + s * 1.2f, 0.088f), f.At(cx - s * 0.8f, cy + s * 0.25f, 0.088f)]);
        }
    }

    /// <summary>A saint or a king in a niche: a bracket, a painted figure, a dark hollow behind and a canopy with a spike over it.</summary>
    /// <param name="h">Height of the figure.</param>
    private static void FrenchNiche(Mason m, in FrenchTown t, in Facade f, float x, float y, float h, uint robe, bool crown = false)
    {
        if (m.Far) return;
        float w = h * 0.52f, flush = m.Near ? 0.012f : 0.005f;
        m.Poly(KitMaterial.Ashlar, Times(t.Block, 0.5f), [f.At(x - w / 2, y, flush), f.At(x + w / 2, y, flush), f.At(x + w / 2, y + h * 1.05f, flush), f.At(x, y + h * 1.3f, flush), f.At(x - w / 2, y + h * 1.05f, flush)]);
        Vector3 p = f.At(x, 0, h * 0.17f + 0.03f);
        float r = h * 0.15f;
        if (m.Middle)
        {
            m.Lathe(KitMaterial.Plaster, robe, p.X, p.Z, 4, [new(0.03f, y - h * 0.2f), new(r, y), new(r * 0.95f, y + h * 0.74f), new(0.03f, y + h)], false, 0.5f);
            return;
        }
        m.Lathe(KitMaterial.Plaster, robe, p.X, p.Z, h > 1.3f ? 6 : 4, [new(r * 1.1f, y), new(r * 0.85f, y + h * 0.5f), new(r * 1.1f, y + h * 0.76f), new(r * 0.36f, y + h * 0.83f)], true, 0.5f);
        m.Lathe(KitMaterial.Plaster, Rgb(1, 0.84f, 0.72f), p.X, p.Z, h > 1.3f ? 5 : 4, h > 1.3f ? [new(r * 0.34f, y + h * 0.82f), new(r * 0.56f, y + h * 0.90f), new(r * 0.48f, y + h * 0.96f), new(0.02f, y + h)] : [new(r * 0.34f, y + h * 0.82f), new(r * 0.56f, y + h * 0.92f), new(0.02f, y + h)]);
        if (crown) m.Lathe(KitMaterial.Plaster, FrenchGilt, p.X, p.Z, 5, [new(r * 0.55f, y + h * 0.945f), new(r * 0.72f, y + h * 1.03f), new(r * 0.3f, y + h * 1.0f)]);
        m.Lathe(KitMaterial.Ashlar, t.Dressed, p.X, p.Z, 4, [new(0.05f, y - h * 0.3f), new(r * 1.9f, y - h * 0.06f), new(r * 1.9f, y), new(0.05f, y)], false, 0.5f);
        m.Lathe(KitMaterial.Ashlar, t.Dressed, p.X, p.Z, 4, h > 1.3f ? [new(0.05f, y + h * 1.12f), new(r * 1.9f, y + h * 1.12f), new(r * 1.9f, y + h * 1.24f), new(r * 0.8f, y + h * 1.34f), new(0.03f, y + h * 1.8f)] : [new(0.05f, y + h * 1.12f), new(r * 1.9f, y + h * 1.12f), new(r * 0.9f, y + h * 1.3f), new(0.03f, y + h * 1.7f)], false, 0.5f);
    }

    // ---- The belfry -----------------------------------------------------------------------------------

    /// <summary>
    /// The belfry of a free town, where the charter is kept and the watch looks out: after Douai with its
    /// crowd of turrets, Bruges with a lantern of stone, Bergues in brick, Tournai with a needle between
    /// four shafts, or Béthune with a wooden carillon over the gallery.
    /// </summary>
    private static KitMesh FrenchBellTower(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french bell tower", seed, lod);
        int look = (seed & 0xFFFF) % 5;
        FrenchTown t = FrenchTown.Of(seed);
        if (look == 2) t = t with { Face = KitMaterial.Brick, Stone = Rgb(1, 0.93f, 0.84f) };
        Opening door = new(0, 0, 1.9f, 3.7f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.7f, Tint = t.Shutter, Landmark = true };
        FrenchTown town = t;

        // A length of the shaft, with the same openings on every side and the door in front.
        void Tier(float h2, float y0, float y1, float[] joints, params Opening[] holes)
        {
            for (int s = 0; s < 4; s++)
            {
                var own = holes.Select(o => o with { Landmark = o.Landmark && (s < 2 || o.W > 1.2f) }).ToList();
                if (s == 0 && y0 < 0.5f) own.Insert(0, door);
                FrenchStoreys(m, town, Facade.Around(s, -h2, h2, -h2, h2, y0), 2 * h2, y1 - y0, 0, joints, own, s % 2 == 0);
            }
        }
        void Dials(float h2, float y, float r) { for (int s = 0; s < 4; s++) FrenchDial(m, Facade.Around(s, -h2, h2, -h2, h2), y, r); }
        void Shafts(float h2, float w, float reach, float h)
        {
            for (int s = 0; s < 4 && !m.Far; s++)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) FrenchShaft(m, Facade.Around(s, -h2, h2, -h2, h2), KitMaterial.Ashlar, town.Block, k * (h2 - w / 2 - 0.05f), w, reach, h);
        }
        void Corners(Action<int, int> put) { foreach (int sx in (ReadOnlySpan<int>)[-1, 1]) foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) put(sx, sz); }
        // The walk around the top: paving, and a rail between whatever stands on the corners.
        void Walk(float h2, float y, float corner)
        {
            float up = m.Far ? y : y + 0.03f;
            m.Quad(KitMaterial.Cobble, town.Block, new(-h2, up, h2), new(h2, up, h2), new(h2, up, -h2), new(-h2, up, -h2));
            for (int s = 0; s < 4; s++) FrenchBalustrade(m, Facade.Around(s, -h2, h2, -h2, h2), corner - h2, h2 - corner, y + 0.03f, 1.0f, 0.2f, town.Dressed, 0.7f);
        }

        float tip, body;
        switch (look)
        {
            case 0:
            {
                body = 3.9f;
                float top = Draw(rng, 22.5f, 24.5f), bells = top - 6.6f, dial = bells - 2.6f;
                Tier(body, 0, top, [5.9f, bells - 0.6f], FrenchOgive(0, 7.4f, 1.3f, 4.2f, t), FrenchBells(-1.45f, bells, 1.35f, 4.7f, t), FrenchBells(1.45f, bells, 1.35f, 4.7f, t));
                Shafts(body, 0.95f, 0.6f, 9.5f);
                Dials(body, dial, 1.35f);
                FrenchGirdle(m, -body, body, -body, body, top - 0.32f, 0.35f, 0.3f, t.Dressed);
                Walk(body, top, 1.0f);
                Corners((sx, sz) => FrenchGuerite(m, town, sx * body, sz * body, 1.1f, top - 1.6f, top + 3.0f, 5.0f));
                // The roof of Douai: lucarnes in rows, a gilded point on every one.
                float y = top + 1.7f;
                m.Lathe(t.Face, t.Stone, 0, 0, 8, [new(3.0f, top), new(3.0f, y)], false, 0.5f);
                m.Lathe(KitMaterial.Slate, t.Slate, 0, 0, 8, m.Far ? [new(3.0f, y), new(1.2f, y + 7.0f)] : [new(2.9f, y - 0.05f), new(3.35f, y - 0.05f), new(3.35f, y + 0.07f), new(2.5f, y + 1.4f), new(1.2f, y + 7.0f)], false, 0.5f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * QuarterTurn;
                    using var _ = m.At(0, 0, 0, a);
                    FrenchLucarne(m, t, 0, y + 1.2f, 2.42f, 0, 4.4f, 1.35f, 1.7f, 1.4f, false, 0.9f, true);
                    if (m.Far) continue;
                    FrenchPeep(m, t, 0, y + 4.6f, 1.62f, 0, 4.4f, 0.62f);
                }
                for (int i = 0; i < 4 && m.Near; i++) FrenchPeep(m, t, MathF.Sin((i + 0.5f) * QuarterTurn) * 1.92f, y + 3.1f, MathF.Cos((i + 0.5f) * QuarterTurn) * 1.92f, (i + 0.5f) * QuarterTurn, 4.4f, 0.62f);
                tip = FrenchCampanile(m, t, 0, 0, y + 6.9f, 1.23f, 1.05f, 0.5f, 1.9f, 4.6f);
                break;
            }
            case 1:
            {
                body = 3.95f;
                const float h2 = 3.05f, r = 2.85f;
                float a = Draw(rng, 15.5f, 16.5f), b = a + 8.4f, c = b + Draw(rng, 9.0f, 10.0f);
                Tier(body, 0, a, [5.8f, a - 4.9f], FrenchOgive(-1.3f, 6.7f, 1.05f, 3.2f, t, 0), FrenchOgive(1.3f, 6.7f, 1.05f, 3.2f, t, 0));
                Shafts(body, 0.95f, 0.6f, 9.0f);
                Dials(body, a - 2.4f, 1.6f);
                FrenchGirdle(m, -body, body, -body, body, a - 0.32f, 0.35f, 0.32f, t.Dressed);
                Walk(body, a, 0.5f);
                Corners((sx, sz) => FrenchSpike(m, sx * (body - 0.25f), a, sz * (body - 0.25f), 0.62f, 5.6f, town.Dressed));
                Tier(h2, a, b, [], FrenchBells(-1.2f, 1.7f, 1.15f, 5.4f, t), FrenchBells(1.2f, 1.7f, 1.15f, 5.4f, t));
                FrenchGirdle(m, -h2, h2, -h2, h2, b - 0.3f, 0.33f, 0.28f, t.Dressed);
                float lid = m.Far ? b : b + 0.03f;
                m.Quad(KitMaterial.Cobble, t.Block, new(-h2, lid, h2), new(h2, lid, h2), new(h2, lid, -h2), new(-h2, lid, -h2));
                Corners((sx, sz) => FrenchSpike(m, sx * (h2 - 0.15f), b, sz * (h2 - 0.15f), 0.58f, 6.0f, town.Dressed));
                // Eight tall windows to let the carillon out over the plain.
                m.Lathe(t.Face, t.Stone, 0, 0, 8, m.Far ? [new(r, b), new(r, c), new(r + 0.3f, c), new(r + 0.3f, c + 1.0f), new(0.05f, c + 1.0f)] : [new(r, b), new(r, c)], false, 0.5f);
                for (int i = 0; i < 8; i++) FrenchLouvre(m, t, FrenchOn(0, 0, r, 8, MathF.Tau * i / 8), b + 1.5f, 1.25f, c - b - 2.7f, i % 2 == 0);
                if (!m.Far)
                {
                    m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, 8, [new(r - 0.02f, c - 0.5f), new(r + 0.34f, c), new(r + 0.34f, c + 1.0f), new(r + 0.1f, c + 1.0f), new(r + 0.1f, c + 0.1f), new(0.05f, c + 0.1f)], false, 0.5f);
                    FrenchHat(m, 0, 0, r - 0.55f, c + 0.7f, 3.2f, t.Slate, 8, false, 0.25f, 1.2f);
                    m.Lathe(t.Face, t.Stone, 0, 0, 8, [new(r - 0.55f, c), new(r - 0.55f, c + 0.7f)], false, 0.5f);
                }
                for (int i = 0; i < 8; i++)
                {
                    float at = MathF.Tau * (i + 0.5f) / 8;
                    if (!m.Far || i % 2 == 0) FrenchSpike(m, MathF.Sin(at) * (r + 0.12f), c + 0.3f, MathF.Cos(at) * (r + 0.12f), 0.32f, 3.4f, t.Dressed);
                }
                tip = c + 3.9f;
                break;
            }
            case 2:
            {
                body = 3.8f;
                float top = Draw(rng, 21.5f, 23.5f), bells = top - 5.4f;
                Tier(body, 0, top, [5.6f, bells - 0.7f], FrenchBells(-1.95f, bells, 1.1f, 4.0f, t) with { Head = Head.Round }, FrenchBells(0, bells, 1.1f, 4.0f, t) with { Head = Head.Round }, FrenchBells(1.95f, bells, 1.1f, 4.0f, t) with { Head = Head.Round });
                for (int s = 0; s < 4; s++)
                {
                    // Tall blind arches lighten the brick, stone binds its corners.
                    Facade f = Facade.Around(s, -body, body, -body, body);
                    float y0 = 5.8f, y1 = bells - 0.9f;
                    if (m.Near)
                    {
                        foreach (float x in (ReadOnlySpan<float>)[-1.27f, 0, 1.27f]) m.Slab(f, t.Face, t.Stone, x - 0.2f, x + 0.2f, y0, y1 - 0.9f, 0.16f);
                        m.Slab(f, t.Face, t.Stone, -body + 0.01f, body - 0.01f, y1 - 0.9f, y1, 0.17f);
                    }
                    for (int i = 0; i < (int)((bells - 1) / 1.3f) && m.Near; i++)
                        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                        {
                            float w = (i + s) % 2 == 0 ? 0.75f : 0.45f, y = i * 1.3f, x = k * (body - w / 2);
                            if (y < y1 - 1.6f) m.Slab(f, KitMaterial.Ashlar, t.Dressed, x - w / 2, x + w / 2, y, y + 0.66f, s % 2 == 0 ? 0.045f : 0.05f);
                        }
                    float clock = y0 + (y1 - y0) * 0.55f;
                    if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -1.85f, 1.85f, clock - 1.85f, clock + 1.85f, 0.19f);
                    FrenchDial(m, new Facade(f.At(0, 0, m.Near ? 0.19f : 0), f.Right), clock, 1.55f);
                }
                FrenchGirdle(m, -body, body, -body, body, top - 0.32f, 0.35f, 0.3f, t.Dressed);
                Walk(body, top, 1.0f);
                Corners((sx, sz) => FrenchGuerite(m, town, sx * body, sz * body, 1.05f, top - 1.4f, top + 2.6f, 4.4f));
                const float inner = 2.75f;
                for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -inner, inner, -inner, inner, top), 2 * inner, 1.6f, [], t.Face, t.Stone);
                FrenchComble(m, t, 0, 0, 2 * inner, 2 * inner, top + 1.6f, 7.4f, true, 0, false, 1);
                for (int i = 0; i < 4; i++) using (m.At(0, 0, 0, i * QuarterTurn)) FrenchLucarne(m, t, 0, top + 2.3f, 2.5f, 0, 2.7f, 1.4f, 1.8f, 1.3f, false, 0.9f, true);
                tip = FrenchCampanile(m, t, 0, 0, top + 7.0f, 0.95f, 0.85f, 0.7f, 1.8f, 4.0f);
                break;
            }
            case 3:
            {
                body = 3.35f;
                float top = Draw(rng, 23, 25), bells = top - 7.4f;
                Tier(body, 0, top, [6.2f, bells - 0.7f], FrenchOgive(-1.0f, 7.4f, 0.95f, 3.6f, t, 0), FrenchOgive(1.0f, 7.4f, 0.95f, 3.6f, t, 0), FrenchBells(-1.0f, bells, 1.25f, 5.7f, t), FrenchBells(1.0f, bells, 1.25f, 5.7f, t));
                Dials(body, bells - 2.7f, 1.15f);
                FrenchGirdle(m, -body, body, -body, body, top - 0.32f, 0.35f, 0.26f, t.Dressed);
                Corners((sx, sz) => FrenchTour(m, town, sx * (body + 0.1f), sz * (body + 0.1f), 0.98f, top + 2.4f, 5.2f, FrenchCrown.Plain, 8, 0.2f, false, 1.2f));
                float r = body / MathF.Cos(MathF.PI / 8), rise = 15.5f;
                m.Quad(KitMaterial.Ashlar, t.Dressed, new(-body, top + (m.Far ? 0 : 0.04f), body), new(body, top + (m.Far ? 0 : 0.04f), body), new(body, top + (m.Far ? 0 : 0.04f), -body), new(-body, top + (m.Far ? 0 : 0.04f), -body));
                m.Lathe(KitMaterial.Slate, t.Slate, 0, 0, 8, m.Far ? [new(r, top), new(0.05f, top + rise)] : [new(r + 0.05f, top + 0.05f), new(r * 0.78f, top + 1.7f), new(0.05f, top + rise)], false, 0.5f);
                for (int i = 0; i < 4 && !m.Far; i++)
                {
                    float a = i * QuarterTurn, slope = (rise - 1.7f) / (body * 0.78f);
                    using var _ = m.At(0, 0, 0, a);
                    foreach (float up in m.Near ? (ReadOnlySpan<float>)[1.9f, 6.2f] : [1.9f]) FrenchPeep(m, t, 0, top + up, body * 0.78f - (up - 1.7f) / slope + 0.02f, 0, slope, up < 3 ? 1.2f : 0.7f);
                }
                FrenchEpi(m, 0, top + rise, 0, 2.2f);
                tip = top + rise + 0.4f;
                break;
            }
            default:
            {
                body = 3.9f;
                const float o = 0.42f, tall = 1.9f, q = 1.41421f;
                float top = Draw(rng, 17.5f, 19), walk = top + tall, edge = body + o;
                Tier(body, 0, top, [5.6f, top - 5.6f], FrenchOgive(0, 6.8f, 1.2f, 3.4f, t), FrenchCroisee(-2.2f, top - 3.6f, 0.9f, 1.9f, t), FrenchCroisee(2.2f, top - 3.6f, 0.9f, 1.9f, t));
                Shafts(body, 0.95f, 0.6f, 8.6f);
                Dials(body, top - 2.9f, 1.3f);
                FrenchBrattice(m, t, -body, body, -body, body, top, o, tall, 1.7f);
                Corners((sx, sz) => FrenchGuerite(m, town, sx * (edge - 0.1f), sz * (edge - 0.1f), 0.95f, top + 0.6f, walk + 1.7f, 3.8f));
                // The carillon is carpenters' work: boxes of oak under slate, each narrower than the one below.
                float y = walk;
                void Skirt(float from, float to, float up, uint slate)
                {
                    m.Lathe(KitMaterial.Slate, slate, 0, 0, 4, m.Far ? [new(from * q, y), new(to * q, y + up), new(0.05f, y + up)] : [new((from - 0.15f) * q, y - 0.05f), new((from + 0.32f) * q, y - 0.05f), new((from + 0.32f) * q, y + 0.07f), new(to * q, y + up), new(0.05f, y + up)], false, 0.5f);
                    y += up;
                }
                Skirt(edge, 2.34f, 2.2f, t.Slate);
                foreach (var (half, high, count) in (ReadOnlySpan<(float, float, int)>)[(2.35f, 3.9f, 3)])
                {
                    m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.92f), 0, 0, 4, [new(half * q, y - 0.3f), new(half * q, y + high)], false, 0.5f);
                    for (int s = 0; s < 4; s++)
                        for (int k = 0; k < count; k++)
                        {
                            Facade f = Facade.Around(s, -half, half, -half, half);
                            FrenchLouvre(m, t, new Facade(f.At(2 * half * ((k + 0.5f) / count - 0.5f), 0), f.Right), y + 0.7f, 0.95f, high - 1.2f, k == 1);
                        }
                    y += high;
                }
                Skirt(2.35f, 1.35f, 1.5f, t.Slate);
                tip = FrenchCampanile(m, t, 0, 0, y - 0.25f, 1.5f, 1.4f, 0.3f, 2.6f, 6.5f);
                break;
            }
        }
        if (look is not (1 or 3)) FrenchEpi(m, 0, tip, 0, 1.6f);
        Flagpole(m, 0, tip + 0.9f, 0, 1.8f, t.Oak);
        Step(m, 0, body, 3.2f, t.Dressed);
        m.Anchor("torch", new(1.7f, 2.7f, body + 0.35f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.9f, 4.9f);
        return m.Mesh;
    }

    // ---- The calvary ------------------------------------------------------------------------------------

    /// <summary>
    /// A cross where roads meet: a plain one on a shaft, one under a roof of slate, a calvary of Brittany
    /// with its crowd of figures, a montjoie of the king's road, or a lantern of the dead.
    /// </summary>
    private static KitMesh FrenchWaysideCross(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french wayside cross", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        // What is carved from a single block shows no joints.
        uint stone = t.Block, fine = t.Dressed, carved = Rgb(0.86f, 0.83f, 0.76f);
        int sides = look is 1 or 2 || m.Far ? 4 : 8;
        float phase = 0.5f, k = look is 1 or 2 ? 1.38f : 1;

        // Three steps to kneel on.
        float r0 = (look == 2 ? 1.85f : 1.9f) * k, tread = 0.36f * k, step = look == 4 ? 0.3f : 0.24f;
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, sides, m.Far
            ? [new(r0, 0), new(r0 - 2 * tread, 3 * step), new(0.05f, 3 * step)]
            : [new(r0, 0), new(r0, step), new(r0 - tread, step), new(r0 - tread, 2 * step), new(r0 - 2 * tread, 2 * step), new(r0 - 2 * tread, 3 * step), new(0.05f, 3 * step)], false, phase);
        float y = 3 * step;

        // A cross with a body on it; arms along x.
        void Crucifix(float x, float foot, float z, float h, float thick, bool christ, float reach)
        {
            float bar = foot + h * 0.68f;
            m.Beam(KitMaterial.Plaster, carved, new(x, foot, z), new(x, foot + h, z), thick, thick);
            m.Beam(KitMaterial.Plaster, carved, new(x - reach, bar, z), new(x + reach, bar, z), thick * 0.92f, thick * 0.92f);
            if (!m.Near) return;
            foreach (var (px, py) in (ReadOnlySpan<(float, float)>)[(x - reach, bar), (x + reach, bar), (x, foot + h)])
                m.Block(KitMaterial.Plaster, carved, px, py - thick * 0.75f, z, thick * 1.5f, thick * 1.5f, thick * 1.3f, Sides.None);
            if (!christ) return;
            uint skin = Rgb(1, 0.90f, 0.78f);
            float front = z + thick * 0.75f, s = Math.Min(h * 0.36f, 0.95f);
            m.Lathe(KitMaterial.Plaster, skin, x, front, 5, [new(0.02f, bar - s * 1.15f), new(s * 0.09f, bar - s * 0.7f), new(s * 0.12f, bar - s * 0.35f), new(s * 0.15f, bar - s * 0.06f), new(s * 0.05f, bar + s * 0.02f)]);
            m.Lathe(KitMaterial.Plaster, skin, x, front + 0.01f, 5, [new(s * 0.05f, bar), new(s * 0.09f, bar + s * 0.1f), new(0.02f, bar + s * 0.22f)]);
            m.Lathe(KitMaterial.Cloth, White, x, front, 5, [new(s * 0.13f, bar - s * 0.62f), new(s * 0.17f, bar - s * 0.38f), new(s * 0.1f, bar - s * 0.36f)]);
            foreach (int side in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Plaster, skin, new(x + side * s * 0.1f, bar - s * 0.1f, front), new(x + side * reach * 0.86f, bar + s * 0.08f, z + thick * 0.55f), s * 0.07f, s * 0.07f);
        }
        void Figure(float x, float foot, float z, float h, uint robe)
        {
            if (m.Far) return;
            float r = h * 0.16f;
            m.Lathe(KitMaterial.Plaster, robe, x, z, m.Near ? 6 : 3, m.Near ? [new(r * 1.1f, foot), new(r * 0.76f, foot + h * 0.5f), new(r * 0.95f, foot + h * 0.72f), new(r * 0.34f, foot + h * 0.81f), new(r * 0.52f, foot + h * 0.86f), new(r * 0.48f, foot + h * 0.94f), new(0.02f, foot + h)] : [new(r, foot), new(r, foot + h * 0.74f), new(0.03f, foot + h)]);
        }

        switch (look)
        {
            case 0:
            {
                // A shaft of eight sides on a square block, a carved knot, the cross.
                float shaft = Draw(rng, 3.4f, 4.2f);
                m.Block(KitMaterial.Ashlar, fine, 0, y, 0, 1.0f, 0.9f, 1.0f);
                if (m.Near) m.Block(KitMaterial.Ashlar, fine, 0, y + 0.9f, 0, 1.16f, 0.14f, 1.16f, Sides.None);
                y += m.Near ? 1.04f : 0.9f;
                m.Lathe(KitMaterial.Ashlar, stone, 0, 0, m.Pick(8, 6, 4), m.Near ? [new(0.3f, y), new(0.3f, y + 0.2f), new(0.19f, y + 0.4f), new(0.15f, y + shaft), new(0.32f, y + shaft + 0.24f), new(0.32f, y + shaft + 0.42f), new(0.05f, y + shaft + 0.5f)] : [new(0.24f, y), new(0.17f, y + shaft), new(0.3f, y + shaft + 0.42f), new(0.05f, y + shaft + 0.45f)], false, phase);
                y += shaft + 0.4f;
                Crucifix(0, y, 0, 1.9f, 0.17f, true, 0.57f);
                if (m.Near) for (int i = 0; i < 4; i++) FrenchArms(m, t, new Facade(new Vector3(MathF.Sin(i * QuarterTurn), 3 * step + 0.2f, MathF.Cos(i * QuarterTurn)) * new Vector3(0.5f, 1, 0.5f), new(MathF.Cos(i * QuarterTurn), 0, -MathF.Sin(i * QuarterTurn))), 0, 0, 0.5f);
                break;
            }
            case 1:
            {
                // Four posts carry a roof of slate over the cross, to keep the rain off the paint.
                float tall = 3.3f, half = 0.98f;
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        m.Lathe(KitMaterial.Ashlar, fine, sx * half, sz * half, m.Pick(8, 4, 3), m.Near ? [new(0.2f, y), new(0.2f, y + 0.25f), new(0.13f, y + 0.35f), new(0.13f, y + tall - 0.35f), new(0.22f, y + tall - 0.12f), new(0.22f, y + tall + 0.02f)] : [new(0.15f, y), new(0.15f, y + tall + 0.02f)], true, 0.5f);
                float up = y + tall, e = half + 0.2f, q = 1.41421f;
                if (m.Near)
                    for (int s = 0; s < 4; s++)
                    {
                        // Curved braces of oak under the plate.
                        Facade f = Facade.Around(s, -half, half, -half, half);
                        foreach (int side in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, t.Oak, f.At(side * (half - 0.05f), up - 0.85f, 0), f.At(side * (half - 0.7f), up + 0.02f, 0), 0.11f, 0.11f, false);
                    }
                m.Lathe(KitMaterial.Timber, t.Oak, 0, 0, 4, [new(0.05f, up), new(e * q, up), new(e * q, up + 0.22f)], false, 0.5f);
                m.Lathe(KitMaterial.Slate, t.Slate, 0, 0, 4, m.Near ? [new((e - 0.05f) * q, up + 0.2f), new((e + 0.3f) * q, up + 0.2f), new((e + 0.3f) * q, up + 0.28f), new(e * 0.7f * q, up + 0.95f), new(0.05f, up + 3.1f)] : [new((e - 0.05f) * q, up + 0.2f), new((e + 0.3f) * q, up + 0.2f), new(0.05f, up + 3.1f)], false, 0.5f);
                FrenchEpi(m, 0, up + 3.1f, 0, 1.1f);
                m.Block(KitMaterial.Ashlar, stone, 0, y, 0, 0.8f, 0.6f, 0.8f);
                Crucifix(0, y + 0.6f, 0, 2.3f, 0.17f, true, 0.66f);
                break;
            }
            case 2:
            {
                // Brittany: a base like a little chapel, the Passion acted out on top of it, three crosses.
                float tall = 1.7f, w = 1.15f, d = 0.95f;
                float deck = y + tall + 0.18f;
                m.Block(KitMaterial.Ashlar, stone, 0, y, 0, 2 * w, deck - y, 2 * d);
                FrenchGirdle(m, -w, w, -d, d, deck - 0.2f, 0.2f, 0.14f, fine);
                uint grey = Rgb(0.90f, 0.88f, 0.82f);
                foreach (var (x, z, h) in (ReadOnlySpan<(float, float, float)>)[(-0.95f, 0.72f, 0.95f), (-0.6f, 0.76f, 1.0f), (-0.22f, 0.7f, 0.86f), (0.3f, 0.74f, 0.98f), (0.68f, 0.7f, 1.02f), (0.98f, 0.62f, 0.92f), (-0.8f, -0.7f, 0.98f), (0.0f, -0.74f, 1.0f), (0.75f, -0.7f, 0.94f)]) Figure(x, deck, z, h, grey);
                if (m.Near)
                    for (int s = 0; s < 4; s++)
                    {
                        Facade f = Facade.Around(s, -w, w, -d, d);
                        foreach (int side in (ReadOnlySpan<int>)[-1, 1]) FrenchNiche(m, t, f, side * 0.52f, y + 0.36f, 0.72f, grey);
                    }
                Crucifix(0, deck, -0.05f, 4.0f, 0.19f, true, 0.72f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Crucifix(s * 0.86f, deck, -0.1f, 2.15f, 0.13f, false, 0.4f);
                break;
            }
            case 3:
            {
                // Where the bearers of a dead king rested, his son raised a spire: niches, gables, a cross.
                (float R, float H)[] tiers = [(1.02f, 2.5f), (0.74f, 2.1f), (0.48f, 1.6f)];
                for (int i = 0; i < 3; i++)
                {
                    var (r, h) = tiers[i];
                    if (m.Far) m.Lathe(KitMaterial.Ashlar, stone, 0, 0, 4, [new(r, y), new(tiers[Math.Min(2, i + 1)].R, y + h + 0.24f)], false, 0.5f);
                    else m.Lathe(KitMaterial.Ashlar, stone, 0, 0, 6, m.Near ? [new(r, y), new(r, y + h), new(r + 0.12f, y + h + 0.02f), new(r + 0.12f, y + h + 0.16f), new(tiers[Math.Min(2, i + 1)].R - 0.02f, y + h + 0.26f)] : [new(r, y), new(r, y + h), new(tiers[Math.Min(2, i + 1)].R - 0.02f, y + h + 0.24f)], false, 0.5f);
                    for (int s = 0; s < 6; s++)
                    {
                        float a = MathF.Tau * s / 6, b = a + MathF.PI / 6;
                        if (i < 2 && (m.Near || s % 2 == 0)) FrenchNiche(m, t, FrenchOn(0, 0, r, 6, a), 0, y + 0.55f, h * 0.42f, i == 0 ? Rgb(0.42f, 0.52f, 0.86f) : fine, i == 0);
                        if (m.Near) m.Lathe(KitMaterial.Ashlar, fine, MathF.Sin(b) * (r + 0.05f), MathF.Cos(b) * (r + 0.05f), 4, [new(0.03f, y + h * 0.2f), new(0.13f, y + h * 0.35f), new(0.13f, y + h * 0.75f), new(0.03f, y + h * 1.33f)], false, 0.5f);
                    }
                    y += h + 0.2f;
                }
                m.Lathe(KitMaterial.Ashlar, fine, 0, 0, m.Far ? 4 : 6, [new(0.47f, y), new(0.05f, y + 2.2f)], false, 0.5f);
                Crucifix(0, y + 2.1f, 0, 1.0f, 0.1f, false, 0.3f);
                break;
            }
            default:
            {
                // A lamp burned in it all night, to keep the dead company.
                float tall = Draw(rng, 4.6f, 5.6f), r = 0.62f;
                m.Lathe(KitMaterial.Ashlar, stone, 0, 0, m.Far ? 5 : 8, m.Near ? [new(r + 0.2f, y), new(r + 0.2f, y + 0.5f), new(r, y + 0.75f), new(r, y + tall), new(r + 0.18f, y + tall + 0.16f), new(r + 0.18f, y + tall + 0.32f), new(0.05f, y + tall + 0.32f)] : [new(r + 0.1f, y), new(r, y + tall), new(r + 0.18f, y + tall + 0.32f), new(0.05f, y + tall + 0.32f)], false, 0.5f);
                if (m.Near) for (int i = 0; i < 8; i++) { float a = MathF.Tau * (i + 0.5f) / 8; m.Lathe(KitMaterial.Ashlar, fine, MathF.Sin(a) * r, MathF.Cos(a) * r, 5, [new(0.09f, y + 0.6f), new(0.09f, y + tall + 0.05f)]); }
                float lamp = y + tall + 0.32f;
                m.Lathe(KitMaterial.Glass, White, 0, 0, m.Pick(8, 6, 4), [new(0.36f, lamp), new(0.36f, lamp + 1.02f)], true, 0.5f);
                for (int i = 0; i < 4; i++) m.Anchor("window", new Vector3(MathF.Sin(i * QuarterTurn) * 0.4f, lamp + 0.5f, MathF.Cos(i * QuarterTurn) * 0.4f), new(MathF.Sin(i * QuarterTurn), 0, MathF.Cos(i * QuarterTurn)));
                for (int i = 0; i < 8 && !m.Far; i++) { float a = MathF.Tau * (i + 0.5f) / 8; m.Lathe(KitMaterial.Ashlar, fine, MathF.Sin(a) * 0.56f, MathF.Cos(a) * 0.56f, m.Pick(5, 3, 3), [new(0.09f, lamp - 0.01f), new(0.09f, lamp + 1.02f)]); }
                m.Lathe(KitMaterial.Ashlar, fine, 0, 0, m.Far ? 5 : 8, m.Near ? [new(0.05f, lamp + 1.0f), new(0.82f, lamp + 1.0f), new(0.82f, lamp + 1.16f), new(0.62f, lamp + 1.4f), new(0.05f, lamp + 3.2f)] : [new(0.05f, lamp + 1.0f), new(0.82f, lamp + 1.0f), new(0.05f, lamp + 3.2f)], false, 0.5f);
                // The stone table the service was read at.
                m.Block(KitMaterial.Ashlar, stone, 0, 3 * step, 0.85f, 0.9f, 0.75f, 0.42f);
                if (m.Near) m.Block(KitMaterial.Ashlar, fine, 0, 3 * step + 0.75f, 0.87f, 1.06f, 0.12f, 0.56f, Sides.None);
                Crucifix(0, lamp + 3.05f, 0, 0.8f, 0.09f, false, 0.24f);
                break;
            }
        }
        m.Mesh.Footprint = new(1.95f, 1.95f);
        return m.Mesh;
    }

    // ---- The king's gate ----------------------------------------------------------------------------------

    /// <summary>
    /// The gate a king enters his good town by, with his arms and his forefathers over it: after the Porte
    /// Cailhau and the Great Bell of Bordeaux, the gates of Dijon and Nancy, and the painted arches put up
    /// for royal entries. The way through runs along z.
    /// </summary>
    private static KitMesh FrenchTriumphalArch(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french king's gate", seed, lod);
        FrenchTown t = FrenchTown.Of(seed), town = t;
        int look = (seed & 0xFFFF) % 5;
        const float wide = 4.6f;
        float side = Chance(rng, 0.5f) ? 1 : -1, z0 = look == 2 ? -1.6f : -2.6f, z1 = look == 2 ? 1.6f : 2.6f, high = look is 2 or 3 ? 6.0f : 6.6f, peak;
        uint blue = Rgb(0.36f, 0.48f, 0.86f), red = Rgb(0.86f, 0.36f, 0.30f), pale = Rgb(0.98f, 0.95f, 0.88f);
        var gate = new Opening(0, 0, wide, high, look is 2 or 3 ? Head.Round : Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.55f, Depth = z1 - z0 };
        var front = new Facade(new(0, 0, z1), Vector3.UnitX);
        var back = new Facade(new(0, 0, z0), -Vector3.UnitX);

        // The block over the way. What opens in front opens at the back as well.
        void Block(float hx, float top, params Opening[] holes)
        {
            for (int s = 0; s < 4; s++)
            {
                List<Opening> own = s % 2 == 1 ? [] : [gate with { Depth = s == 0 ? z1 - z0 : 0 }, .. holes.Select(o => o.Fill == Fill.Open ? o with { Depth = s == 0 ? z1 - z0 : 0, Fill = m.Far ? Fill.Dark : Fill.Open } : o)];
                FrenchStoreys(m, town, Facade.Around(s, -hx, hx, z0, z1), s % 2 == 0 ? 2 * hx : z1 - z0, top, 0, [high + 0.75f], own, s % 2 == 0);
            }
        }
        void Pair(float x, float y, float h, uint robe, bool crown) { foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchNiche(m, town, front, s * x, y, h, robe, crown); }
        void Leads(float hx, float y) => m.Quad(KitMaterial.Cobble, town.Block, new(-hx, y, z1), new(hx, y, z1), new(hx, y, z0), new(-hx, y, z0));

        switch (look)
        {
            case 0:
            {
                const float hx = 4.9f, top = 13.0f, o = 0.42f, tall = 1.8f;
                Opening light = FrenchCroisee(0, 9.3f, 1.1f, 2.1f, t);
                Block(hx, top, light with { X = -2.7f }, light with { X = 2.7f });
                FrenchNiche(m, t, front, 0, 8.6f, 2.1f, blue, true);
                Pair(3.35f, 3.4f, 1.7f, pale, false);
                FrenchArms(m, t, back, 0, 8.6f, 1.9f);
                FrenchBrattice(m, t, -hx, hx, z0, z1, top, o, tall, 1.6f);
                FrenchComble(m, t, 0, 0, 2 * (hx + o), z1 - z0 + 2 * o, top + tall, 8.2f, true, 2.0f, true, 0.75f);
                float slope = 8.2f / (z1 + o);
                foreach (int s in (ReadOnlySpan<int>)[0, 1]) using (m.At(0, 0, 0, s * MathF.PI)) FrenchLucarne(m, t, 0, top + tall + 0.05f, z1 + o - 0.12f, 0, slope, 2.0f, 2.6f, 2.2f, true, 1.1f);
                // Two turrets that do not match, as the money came in.
                float tx = hx + 0.35f, tz = z1 - 1.0f;
                FrenchTour(m, t, side * tx, tz, 1.45f, 14.6f, 7.0f, FrenchCrown.Gallery, 12, 0.3f, true, 1.6f);
                peak = FrenchTour(m, t, -side * tx, tz, 1.45f, 18.4f, 7.8f, FrenchCrown.Plain, 12, 0.3f, true, 1.6f);
                int n = FrenchSides(m, 12);
                for (int i = 0; i < 4; i++) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchTowerLight(m, t, s * tx, tz, 1.45f, n, 0, 3.2f + 3.1f * i, 0.4f, 1.4f, i < 2 ? Fill.Dark : Fill.Glass);
                Flagpole(m, -side * tx, peak + 1.0f, tz, 1.5f, t.Oak);
                m.Mesh.Footprint = new(7.2f, 3.6f);
                break;
            }
            case 1:
            {
                // Three ways through; saints below, kings above, and the reigning one in a lantern on top.
                const float hx = 6.0f, top = 11.6f;
                var foot = new Opening(0, 0, 1.6f, 3.2f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.32f };
                Block(hx, top, foot with { X = -4.05f }, foot with { X = 4.05f });
                Pair(4.05f, 4.5f, 1.6f, pale, false);
                Pair(1.9f, 8.0f, 1.8f, blue, true);
                Pair(4.05f, 8.0f, 1.8f, red, true);
                FrenchArms(m, t, front, 0, 8.0f, 1.9f);
                FrenchArms(m, t, back, 0, 8.0f, 1.9f);
                FrenchGirdle(m, -hx, hx, z0, z1, top - 0.3f, 0.33f, 0.3f, t.Dressed);
                Leads(hx, m.Far ? top : top + 0.03f);
                for (int s = 0; s < 4; s++) FrenchBalustrade(m, Facade.Around(s, -hx, hx, z0, z1), s % 2 == 0 ? 1.0f - hx : z0 + 1, s % 2 == 0 ? hx - 1.0f : z1 - 1, top + 0.03f, 1.0f, 0.2f, t.Dressed);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        FrenchTour(m, t, sx * (hx + 0.1f), sz * (z1 - 0.1f), 1.0f, top + 1.9f, 5.2f, FrenchCrown.Plain, 8, 0.2f, false, 1.3f);
                float floor = top + 0.7f;
                m.Lathe(KitMaterial.Ashlar, t.Block, 0, 0, 8, [new(1.95f, top), new(1.95f, floor), new(0.05f, floor)], false, 0.5f);
                FrenchLantern(m, t, 0, floor, 0, 1.75f, 3.0f, 5.4f);
                if (!m.Far)
                {
                    m.Lathe(KitMaterial.Plaster, blue, 0, 0, m.Pick(8, 5, 0), m.Near ? [new(0.46f, floor), new(0.34f, floor + 0.9f), new(0.42f, floor + 1.5f), new(0.14f, floor + 1.68f)] : [new(0.42f, floor), new(0.36f, floor + 1.5f), new(0.05f, floor + 2.0f)]);
                    if (m.Near) m.Lathe(KitMaterial.Plaster, Rgb(1, 0.84f, 0.72f), 0, 0, 6, [new(0.13f, floor + 1.66f), new(0.2f, floor + 1.82f), new(0.17f, floor + 1.95f)]);
                    if (m.Near) m.Lathe(KitMaterial.Plaster, FrenchGilt, 0, 0, 6, [new(0.18f, floor + 1.92f), new(0.25f, floor + 2.1f), new(0.05f, floor + 2.04f)]);
                }
                peak = floor + 8.4f;
                Flagpole(m, 0, peak + 1.2f, 0, 1.5f, t.Oak);
                m.Mesh.Footprint = new(7.3f, 3.8f);
                break;
            }
            case 2:
            {
                // Bordeaux again: the bell that calls the town to arms hangs in an arch between two towers.
                const float hx = 4.0f, top = 15.0f, tx = 4.45f, r = 2.1f;
                var loft = new Opening(0, 9.9f, 3.3f, 4.1f, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.4f, Landmark = true };
                Block(hx, top, loft);
                foreach (Facade f in (ReadOnlySpan<Facade>)[front, back]) FrenchDial(m, f, 8.3f, 1.15f);
                if (!m.Far)
                {
                    m.Beam(KitMaterial.Timber, t.Oak, new(-1.7f, 13.0f, 0), new(1.7f, 13.0f, 0), 0.3f, 0.32f, false);
                    m.Lathe(KitMaterial.Iron, Rgb(1, 0.78f, 0.45f), 0, 0, m.Pick(12, 8, 0), m.Near ? [new(0.05f, 10.75f), new(1.14f, 10.7f), new(1.1f, 10.95f), new(0.78f, 11.6f), new(0.66f, 12.4f), new(0.4f, 12.75f), new(0.05f, 12.85f)] : [new(0.05f, 10.7f), new(1.14f, 10.7f), new(0.68f, 12.2f), new(0.05f, 12.85f)]);
                }
                FrenchGirdle(m, -hx, hx, z0, z1, top - 0.3f, 0.32f, 0.25f, t.Dressed, 5);
                FrenchComble(m, t, 0, 0, 2 * hx, z1 - z0, top, 3.4f, true, 0, false, 0.4f);
                peak = FrenchCampanile(m, t, 0, 0, top + 1.5f, 0.85f, 0.7f, 1.7f, 1.5f, 3.4f);
                FrenchEpi(m, 0, peak, 0, 1.3f);
                int n = FrenchSides(m, 16);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float up = FrenchTour(m, t, s * tx, 0, r, top - 0.4f, 7.6f, FrenchCrown.Gallery, 16, 0.35f, true, 1.9f);
                    for (int i = 0; i < 3; i++) foreach (float a in (ReadOnlySpan<float>)[0, MathF.PI]) FrenchTowerLight(m, t, s * tx, 0, r, n, a, 3.4f + 3.8f * i, i == 0 ? 0.2f : 0.54f, 1.6f, i == 0 ? Fill.Dark : Fill.Glass);
                    FrenchGirdleRing(m, t, s * tx, 0, r, n, 7.0f);
                    FrenchGirdleRing(m, t, s * tx, 0, r, n, 10.8f);
                    if (s < 0) Flagpole(m, s * tx, up + 1.2f, 0, 1.5f, t.Oak);
                }
                m.Mesh.Footprint = new(tx + r + 0.3f, r + 0.4f);
                break;
            }
            case 3:
            {
                // A tall pavilion with a turret on each corner.
                const float hx = 4.7f, top = 13.4f;
                Opening light = FrenchCroisee(0, 9.2f, 1.2f, 2.5f, t);
                Block(hx, top, light with { X = -1.15f }, light with { X = 1.15f });
                Pair(3.45f, 3.0f, 1.8f, pale, false);
                Pair(3.45f, 8.4f, 1.9f, blue, true);
                FrenchArms(m, t, front, 0, 6.95f, 1.5f);
                FrenchGirdle(m, -hx, hx, z0, z1, top - 0.3f, 0.32f, 0.3f, t.Dressed);
                FrenchComble(m, t, 0, 0, 2 * hx, z1 - z0, top, 9.0f, true, 0, true, 0.85f);
                foreach (int s in (ReadOnlySpan<int>)[0, 1]) using (m.At(0, 0, 0, s * MathF.PI)) FrenchLucarne(m, t, 0, top + 0.05f, z1 - 0.12f, 0, 9.0f / z1, 2.1f, 2.8f, 2.2f, true, 1.1f);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) FrenchGuerite(m, t, sx * hx, sz * z1, 1.05f, 10.6f, top + 1.9f, 5.0f, 1.3f);
                peak = FrenchCampanile(m, t, 0, 0, top + 5.6f, 0.95f, 0.8f, 2.8f, 1.7f, 3.8f);
                FrenchEpi(m, 0, peak, 0, 1.4f);
                Flagpole(m, 0, peak + 0.8f, 0, 1.6f, t.Oak);
                m.Mesh.Footprint = new(5.9f, 3.8f);
                break;
            }
            default:
            {
                // Two strong towers of the last war, dressed up for the peace.
                const float hx = 4.4f, top = 11.4f, tx = 4.45f, r = 2.05f, tz = 0.9f;
                Opening light = FrenchCroisee(0, 8.3f, 0.9f, 1.8f, t);
                Block(hx, top, light with { X = -1.55f }, light with { X = 1.55f });
                FrenchNiche(m, t, front, 0, 7.7f, 1.8f, blue, true);
                FrenchArms(m, t, back, 0, 8.1f, 1.8f);
                FrenchGirdle(m, -hx, hx, z0, z1, top - 0.3f, 0.32f, 0.3f, t.Dressed);
                FrenchComble(m, t, 0, 0, 2 * hx, z1 - z0, top, 5.6f, true, 0, true, 0.7f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchPeep(m, t, s * 1.1f, top + 0.9f, z1 * (1 - 0.8f / 5.6f), 0, 5.6f / z1, 0.9f);
                peak = FrenchCampanile(m, t, 0, 0, top + 3.5f, 0.95f, 0.8f, 2.0f, 1.7f, 4.4f);
                FrenchEpi(m, 0, peak, 0, 1.4f);
                int n = FrenchSides(m, 12);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    FrenchTour(m, t, s * tx, tz, r, 11.8f, 6.8f, FrenchCrown.Double, 12, 0.35f, true, 1.7f);
                    FrenchTowerLight(m, t, s * tx, tz, r, n, s * 0.5f, 3.0f, 0.18f, 1.5f, Fill.Dark);
                    FrenchTowerLight(m, t, s * tx, tz, r, n, 0, 7.9f, 0.8f, 1.7f);
                    FrenchGirdleRing(m, t, s * tx, tz, r, n, 6.6f);
                }
                Flagpole(m, 0, peak + 0.8f, 0, 1.6f, t.Oak);
                m.Mesh.Footprint = new(tx + r + 0.35f, 3.6f);
                break;
            }
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * (wide / 2 + 0.75f), 2.6f, z1 + (look == 2 ? 0.75f : 0.35f)), Vector3.UnitZ);
        return m.Mesh;
    }

    /// <summary>A band around a round tower.</summary>
    private static void FrenchGirdleRing(Mason m, in FrenchTown t, float x, float z, float r, int sides, float y)
    {
        if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, sides, [new(r - 0.01f, y), new(r + 0.12f, y + 0.08f), new(r + 0.12f, y + 0.26f), new(r - 0.01f, y + 0.36f)], true, 0.5f);
    }

    // ---- The garden -----------------------------------------------------------------------------------------

    /// <summary>
    /// A summer house for a public garden: a round one of oak and slate, an arcade of stone, a dovecote on
    /// pillars, a hall of two roofs one over the other, or an arbour with lattices for the roses.
    /// </summary>
    private static KitMesh FrenchPavilion(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french garden pavilion", seed, lod);
        FrenchTown t = FrenchTown.Of(seed), town = t;
        int look = (seed & 0xFFFF) % 5, n = look switch { 0 => 12, 3 => 6, _ => 8 }, sides = m.Far ? 6 : look == 0 ? m.Pick(16, 10, 6) : look == 2 ? m.Pick(16, 8, 6) : n;
        bool round = look is 0 or 2;
        const float floor = 0.36f;
        float r = look switch { 2 => 2.35f, _ => 2.85f }, head = Draw(rng, 3.0f, 3.3f);

        // Two steps up to a paved floor.
        m.Lathe(KitMaterial.Ashlar, t.Block, 0, 0, sides, m.Far ? [new(3.6f, 0), new(3.2f, floor), new(0.05f, floor)] : [new(3.65f, 0), new(3.65f, floor / 2), new(3.3f, floor / 2), new(3.3f, floor), new(0.05f, floor)], round, 0.5f);

        // Posts stand on the corners, so that a gap looks to the front.
        Vector3 On(float a, float radius, float y) => new(MathF.Sin(a) * radius, y, MathF.Cos(a) * radius);
        int posts = look == 0 ? 8 : n;
        float Turn(int i) => MathF.Tau * (i + 0.5f) / posts;
        // From far off every other one will do.
        int each = m.Far && posts > 6 ? 2 : 1;
        void Frame(float top, bool stone)
        {
            for (int i = 0; i < posts; i += each)
            {
                Vector3 p = On(Turn(i), m.Far ? r * 0.85f : r, 0);
                if (stone) m.Lathe(KitMaterial.Ashlar, town.Dressed, p.X, p.Z, m.Pick(8, 5, 3), m.Near ? [new(0.26f, floor), new(0.26f, floor + 0.2f), new(0.17f, floor + 0.32f), new(0.16f, top - 0.5f), new(0.28f, top - 0.24f), new(0.28f, top + 0.02f), new(0.05f, top + 0.02f)] : [new(0.19f, floor), new(0.19f, top + 0.02f)]);
                else m.Lathe(KitMaterial.Timber, town.Oak, p.X, p.Z, m.Pick(6, 4, 3), m.Near ? [new(0.17f, floor), new(0.17f, floor + 0.35f), new(0.12f, floor + 0.45f), new(0.12f, top + 0.02f)] : [new(0.13f, floor), new(0.13f, top + 0.02f)]);
                if (!m.Near) continue;
                if (stone)
                {
                    // Two leaning stones make a pointed arch.
                    Facade f = FrenchOn(0, 0, r, posts, MathF.Tau * i / posts);
                    float half = r * MathF.Sin(MathF.PI / posts) - 0.12f;
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Ashlar, town.Dressed, f.At(s * half, top - 0.95f, s * 0.002f), f.At(0, top + 0.05f, s * 0.002f), 0.24f, 0.22f);
                }
                else
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3 q = On(Turn(i + s), r, 0), way = Vector3.Normalize(q - p);
                        m.Beam(KitMaterial.Timber, town.Oak, p + new Vector3(0, top - 0.75f, 0), p + way * 0.7f + new Vector3(0, top + 0.02f, 0), 0.1f, 0.1f, false);
                    }
            }
        }
        // The plate the rafters stand on, and a boarded ceiling.
        void Plate(float top, bool stone)
        {
            var (mat, tint) = stone ? (KitMaterial.Ashlar, town.Dressed) : (KitMaterial.Timber, town.Oak);
            float o = r + 0.2f, i = r - 0.2f;
            if (m.Near) m.Lathe(mat, tint, 0, 0, sides, [new(i, top + 0.26f), new(i, top), new(o, top), new(o, top + 0.28f)], round, 0.5f);
            else m.Lathe(mat, tint, 0, 0, sides, [new(o - 0.15f, top), new(o, top), new(o, top + 0.28f)], round, 0.5f);
            m.Lathe(KitMaterial.Planks, Times(town.Oak, 0.85f), 0, 0, sides, [new(0.05f, m.Near ? top + 0.26f : top), new(m.Near ? i : o - 0.15f, m.Near ? top + 0.26f : top)], round, 0.5f);
        }
        // A rail all round, but for the way in.
        void Rail(int kind)
        {
            for (int i = 1; i < posts && !m.Far; i++)
            {
                Vector3 a = On(Turn(i - 1), r, 0), b = On(Turn(i), r, 0);
                if (kind == 0 && look != 3 && i == posts / 2) continue;
                // Where two rails meet on a post, one lies a hair higher.
                float lift = i % 2 * 0.004f;
                Vector3 At(float k, float y) => Vector3.Lerp(a, b, k) + new Vector3(0, y + lift, 0);
                m.Beam(KitMaterial.Timber, town.Oak, At(0, floor + 0.95f), At(1, floor + 0.95f), 0.12f, 0.1f, false);
                if (m.Middle) continue;
                m.Beam(KitMaterial.Timber, town.Oak, At(0, floor + 0.2f), At(1, floor + 0.2f), 0.09f, 0.08f, false);
                if (kind == 0) for (int k = 1; k < 5; k++) m.Beam(KitMaterial.Timber, town.Oak, At(k / 5f, floor + 0.2f), At(k / 5f, floor + 0.92f), 0.06f, 0.06f, false);
                else
                {
                    // Laths for the roses to climb.
                    m.Beam(KitMaterial.Timber, town.Oak, At(0, head - 0.75f), At(1, head - 0.75f), 0.07f, 0.07f, false);
                    for (int k = 0; k < 4; k++)
                    {
                        float u = k / 4f, v = (k + 1) / 4f, low = floor + 0.2f, up = head - 0.75f;
                        m.Beam(KitMaterial.Timber, Times(town.Oak, 1.1f), At(u, low), At(v, up), 0.045f, 0.03f, false);
                        m.Beam(KitMaterial.Timber, Times(town.Oak, 1.1f), At(v, low), At(u, up), 0.04f, 0.026f, false);
                    }
                }
            }
        }
        // The great roof, hollow in its lines, open at the top for a lantern.
        void Slates(float y, float from, float to, float up, float over = 0.55f) =>
            m.Lathe(KitMaterial.Slate, town.Slate, 0, 0, sides, m.Far ? look == 2 ? [new(from, y), new((from + to) / 2, y + up * 0.45f), new(to, y + up)] : [new(from, y), new(to, y + up)] : m.Middle ? [new(from - 0.1f, y - 0.02f), new(from + over, y - 0.02f), new(from * 0.66f + to * 0.34f, y + up * 0.36f), new(to, y + up)] : [new(from - 0.1f, y - 0.02f), new(from + over, y - 0.02f), new(from + over, y + 0.09f), new(from * 0.72f + to * 0.28f, y + up * 0.30f), new(from * 0.34f + to * 0.66f, y + up * 0.64f), new(to, y + up)], round, 0.5f);

        float tip;
        switch (look)
        {
            case 0 or 4:
            {
                Frame(head, false);
                Plate(head, false);
                Rail(look == 0 ? 0 : 1);
                Slates(head + 0.28f, r + 0.2f, 0.72f, look == 0 ? 2.9f : 2.3f);
                tip = FrenchCampanile(m, t, 0, 0, head + 0.2f + (look == 0 ? 2.9f : 2.3f), 0.78f, 0.6f, 0.2f, 0.9f, look == 0 ? 2.0f : 1.5f);
                FrenchEpi(m, 0, tip, 0, 1.2f);
                // A stone table to put the wine on.
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, m.Pick(10, 6, 0), m.Near ? [new(0.42f, floor), new(0.24f, floor + 0.15f), new(0.2f, floor + 0.6f), new(0.82f, floor + 0.68f), new(0.82f, floor + 0.8f), new(0.05f, floor + 0.8f)] : [new(0.25f, floor), new(0.25f, floor + 0.68f), new(0.82f, floor + 0.7f), new(0.05f, floor + 0.8f)]);
                break;
            }
            case 1:
            {
                float top = head + 0.3f;
                Frame(top, true);
                Plate(top, true);
                for (int i = 0; i < 8 && m.Near; i++)
                {
                    Vector3 p = On(Turn(i), r + 0.02f, 0);
                    FrenchPinnacle(m, p.X, top + 0.27f, p.Z, 0.17f, 1.7f, t.Dressed);
                }
                m.Lathe(KitMaterial.Slate, t.Slate, 0, 0, sides, m.Far ? [new(r + 0.2f, top + 0.28f), new(0.05f, top + 5.0f)] : [new(r - 0.1f, top + 0.26f), new(r + 0.24f, top + 0.26f), new(r * 0.62f, top + 1.55f), new(r * 0.26f, top + 3.3f), new(0.05f, top + 5.4f)], false, 0.5f);
                tip = top + 5.4f;
                FrenchEpi(m, 0, tip, 0, 1.6f);
                // Water runs from a basin on a stem into a lower one.
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, 8, m.Near ? [new(1.15f, floor), new(1.15f, floor + 0.62f), new(0.95f, floor + 0.62f), new(0.95f, floor + 0.25f), new(0.26f, floor + 0.25f), new(0.18f, floor + 1.15f), new(0.62f, floor + 1.35f), new(0.62f, floor + 1.45f), new(0.12f, floor + 1.4f), new(0.03f, floor + 2.0f)] : [new(1.15f, floor), new(1.15f, floor + 0.62f), new(0.2f, floor + 0.4f), new(0.05f, floor + 1.9f)], false, 0.5f);
                break;
            }
            case 2:
            {
                // Pillars with a wide cap, that no marten can climb; above them the house of the doves.
                float under = floor + 2.35f, drum = 2.95f, top = under + 2.6f;
                for (int i = 0; i < posts; i += each)
                {
                    Vector3 p = On(Turn(i), m.Far ? r * 0.85f : r, 0);
                    m.Lathe(KitMaterial.Ashlar, t.Dressed, p.X, p.Z, m.Pick(8, 5, 3), m.Near ? [new(0.24f, floor), new(0.18f, under - 0.5f), new(0.44f, under - 0.42f), new(0.44f, under - 0.3f), new(0.2f, under - 0.12f), new(0.2f, under + 0.02f)] : [new(0.2f, floor), new(0.2f, under + 0.02f)]);
                }
                m.Lathe(KitMaterial.Timber, Times(t.Oak, 0.9f), 0, 0, sides, [new(0.05f, under), new(drum + 0.08f, under), new(drum + 0.08f, under + 0.24f), new(drum - 0.02f, under + 0.25f)], true, 0.5f);
                m.Lathe(KitMaterial.Plaster, Rgb(1, 0.95f, 0.84f), 0, 0, sides, [new(drum, under + 0.2f), new(drum, top)], true, 0.5f);
                float half = drum * MathF.Sin(MathF.PI / sides);
                for (int i = 0; i < sides && !m.Far; i++)
                {
                    // Oak on every edge, struts between, and holes to fly in by.
                    Facade f = FrenchOn(0, 0, drum, sides, MathF.Tau * i / sides);
                    float a = i % 2 == 0 ? -half : half;
                    if (m.Middle)
                    {
                        Vector3 p = On(MathF.Tau * (i + 0.5f) / sides, drum - 0.02f, 0);
                        m.Lathe(KitMaterial.Timber, t.Oak, p.X, p.Z, 3, [new(0.09f, under + 0.2f), new(0.09f, top)]);
                        continue;
                    }
                    m.Bar(f, t.Oak, 0.065f - half, under + 0.25f, 0.065f - half, top, 0.13f, 0.05f);
                    m.Bar(f, t.Oak, -half, under + 1.3f, half, under + 1.3f, 0.11f, 0.045f);
                    m.Bar(f, t.Oak, a * 0.8f, under + 0.3f, -a * 0.8f, under + 1.25f, 0.1f, 0.035f);
                    if (i % 4 != 0) continue;
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Quad(KitMaterial.Iron, Rgb(0.25f, 0.23f, 0.22f), f.At(k * 0.24f - 0.09f, under + 1.65f, 0.012f), f.At(k * 0.24f + 0.09f, under + 1.65f, 0.012f), f.At(k * 0.24f + 0.09f, under + 1.95f, 0.012f), f.At(k * 0.24f - 0.09f, under + 1.95f, 0.012f));
                    m.Slab(f, KitMaterial.Planks, t.Oak, -0.45f, 0.45f, under + 1.52f, under + 1.6f, 0.22f);
                }
                Slates(top, drum, 0.62f, 2.8f, 0.45f);
                tip = FrenchCampanile(m, t, 0, 0, top + 2.72f, 0.68f, 0.52f, 0.2f, 0.8f, 1.7f);
                FrenchEpi(m, 0, tip, 0, 1.1f);
                if (m.Near)
                    // The ladder for the boy who takes the eggs.
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        Vector3 low = new(s * 0.24f, floor, -1.15f), up = new(s * 0.24f, under, -0.35f);
                        m.Beam(KitMaterial.Timber, t.Oak, low, up, 0.07f, 0.07f, false);
                        if (s > 0) for (int k = 1; k < 7; k++) m.Beam(KitMaterial.Timber, t.Oak, Vector3.Lerp(low, up, k / 7f), Vector3.Lerp(low, up, k / 7f) - new Vector3(0.48f, 0, 0), 0.05f, 0.05f, false);
                    }
                break;
            }
            default:
            {
                // Smoke, warm air and music go out between the two roofs.
                Frame(head, false);
                Plate(head, false);
                Rail(0);
                const float neck = 1.55f;
                float y = head + 0.28f + 1.5f, up = y + 0.9f;
                Slates(head + 0.28f, r + 0.2f, neck, 1.5f);
                m.Lathe(KitMaterial.Timber, t.Oak, 0, 0, 6, [new(neck, y - 0.1f), new(neck, up)], false, 0.5f);
                for (int i = 0; i < 6; i++) FrenchLouvre(m, t, FrenchOn(0, 0, neck, 6, MathF.Tau * i / 6), y + 0.14f, 0.9f, 0.58f, false);
                m.Lathe(KitMaterial.Slate, t.Slate, 0, 0, 6, m.Far ? [new(neck, up), new(0.05f, up + 3.0f)] : [new(neck - 0.1f, up - 0.02f), new(neck + 0.5f, up - 0.02f), new(neck + 0.5f, up + 0.08f), new(neck * 0.6f, up + 1.0f), new(0.05f, up + 3.4f)], false, 0.5f);
                tip = up + 3.4f;
                FrenchEpi(m, 0, tip, 0, 1.5f);
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Block, 0, 0, 6, [new(0.95f, floor), new(0.95f, floor + 0.45f), new(0.05f, floor + 0.45f)], false, 0.5f);
                break;
            }
        }
        m.Anchor("torch", On(Turn(0), r + 0.3f, 2.2f), Vector3.UnitZ);
        m.Mesh.Footprint = new(3.65f, 3.65f);
        return m.Mesh;
    }
}
