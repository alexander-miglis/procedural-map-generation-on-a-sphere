// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where a Slavic village prays: churches and chapels of logs under tents, barrels and shingled onions, and small white ones of stone.
public static partial class Architecture
{
    // ---- Parts of a wooden church -----------------------------------------------------------------

    /// <summary>Aspen shingles gone silver, which look like fish scales, on domes; the roofs of the same house in boards or shingles.</summary>
    private static SlavicSkin SlavicShingle(Rng rng) => new(KitMaterial.Slate, Choose(rng, [Rgb(1, 0.97f, 0.93f), Rgb(0.95f, 0.97f, 1), Rgb(1, 0.90f, 0.78f)]));

    /// <summary>The colours of a wooden church: great logs, hardly any paint.</summary>
    private static SlavicLook SlavicChurchLook(Rng rng, SlavicSkin roof)
    {
        SlavicLook look = SlavicPainted(rng) with { Thick = 0.5f, Plain = true, Roof = roof };
        return Chance(rng, 0.45f) ? look with { Paint = Rgb(0.66f, 0.54f, 0.42f), Accent = Rgb(0.52f, 0.42f, 0.33f) } : look with { Paint = White };
    }

    /// <summary>A dome on a wooden neck. Returns the height of its tip.</summary>
    private static float SlavicPoppy(Mason m, float x, float y, float z, float r, float neck, in SlavicLook look, SlavicSkin skin)
    {
        if (m.Far && r < 1.2f)
        {
            SlavicTurned(m, skin, x, y, z, 4, [new(r * 0.68f, 0), new(r * 1.36f, neck + r * 0.55f), new(0, neck + r * 2.55f)]);
            return y + neck + r * 2.55f;
        }
        if (m.Middle && r < 0.8f)
        {
            if (r < 0.7f) SlavicTurned(m, skin, x, y, z, 5, [new(r * 0.82f, 0), new(r * 0.80f, neck), new(r * 1.28f, neck + r * 0.6f), new(0, neck + r * 2.55f)]);
            else SlavicTurned(m, skin, x, y, z, 5, [new(r * 0.82f, 0), new(r * 0.80f, neck), new(r * 1.28f, neck + r * 0.6f), new(r * 0.66f, neck + r * 1.4f), new(0, neck + r * 2.55f)]);
            return y + neck + r * 2.55f;
        }
        // The far dome of this size has four sides, and so has its neck.
        int sides = m.Pick(r > 0.9f ? 10 : 8, 6, r > 3 ? 8 : r > 2 ? 5 : 4);
        if (!m.Far) m.Lathe(look.Roof.Material, Times(look.Roof.Tint, 0.92f), x, z, sides, m.Near && r > 0.8f ? [new(r * 0.6f, y + 0.02f), new(r * 1.02f, y), new(r * 0.86f, y + neck * 0.3f), new(r * 0.8f, y + neck)] : [new(r * 0.74f, y), new(m.Middle && r < 1.1f ? r : r * 0.8f, y + neck)]);
        else m.Lathe(look.Roof.Material, Times(look.Roof.Tint, 0.92f), x, z, sides, [new(r, y), new(r, y + neck)]);
        return SlavicCupola(m, x, y + neck, z, r, SlavicHat.Onion, skin);
    }

    /// <summary>
    /// A bochka over the end of a log wall: it runs along local z over x = 0, with a field of boards in front.
    /// Its back is buried in what stands behind it.
    /// </summary>
    private static void SlavicBochka(Mason m, float w, float y, float z0, float z1, float rise, in SlavicLook look, uint field)
    {
        bool large = m.Near && w > 3.4f, plain = m.Far || m.Middle && w < 3.4f;
        // From some way off the logs are a flat wall a little behind their fronts, and the barrel stands on that.
        if (m.Middle) w -= 0.1f;
        // The small ones stand high up, and nobody sees under their verges.
        Vector2[] curve = SlavicCurve(SlavicArch.Barrel, w, rise, m.Pick(w > 3.4f ? 6 : 4, w > 5 ? 3 : 2, 2));
        SlavicVault(m, curve, y, z0, z1, plain ? 0 : large ? 0.32f : 0.018f, 0, plain ? 0.001f : 0.09f, look.Roof, SlavicPaintwork, look.Paint, true, large, false, !plain);
        var f = new Facade(new(0, 0, plain ? z1 : large ? z1 - 0.02f : z1 + 0.016f), Vector3.UnitX);
        SlavicField(m, f, 0, y, curve, KitMaterial.Planks, field);
        if (!m.Far) m.Quad(KitMaterial.Planks, field, f.At(-w / 2, y, -0.12f), f.At(w / 2, y, -0.12f), f.At(w / 2, y), f.At(-w / 2, y), f.Right);
    }

    /// <summary>A body of logs with eight sides, which carries a tent better than four do.</summary>
    /// <param name="ends">Whether the ends of the logs show at the corners; the builders of Kizhi sawed them off flush.</param>
    private static void SlavicEight(Mason m, float x, float z, float flat, float y0, float y1, in SlavicLook look, bool ends = true)
    {
        float k = 1 / MathF.Cos(MathF.PI / 8), h = y1 - y0;
        if (m.Near)
        {
            int count = Math.Max(2, (int)MathF.Round(h / look.Thick));
            for (int i = 0; i < count; i++)
            {
                float a = y0 + h * i / count, b = y0 + h * (i + 1) / count;
                m.Lathe(KitMaterial.Timber, Times(look.Log, (float)m.Trim.Range(0.86, 1.0)), x, z, 8, [new((flat - 0.11f) * k, a), new(flat * k, (a + b) / 2), new((flat - 0.11f) * k, b)], false, 0.5f);
            }
        }
        else m.Lathe(KitMaterial.Timber, Times(look.Log, 0.86f), x, z, 8, [new((flat - 0.03f) * k, y0), new((flat - 0.03f) * k, y1)], false, 0.5f);
        int cuts = ends ? m.Pick(Math.Max(2, (int)(h / 0.95f)), 1, 0) : 0;
        for (int i = 0; i < 8; i++)
        {
            float a = MathF.Tau * (i + 0.5f) / 8;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), side = new(way.Z, 0, -way.X), o = new(x, 0, z);
            for (int j = 0; j < cuts; j++)
            {
                // The ends of the logs where two sides are notched together.
                float a0 = y0 + h * j / cuts, a1 = y0 + h * (j + 1) / cuts, w = 0.17f, reach = flat * k + 0.15f + j % 2 * 0.07f, back = flat * k - 0.35f;
                Vector3 P(float y, float s, float r) => o + way * r + side * s + Vector3.UnitY * y;
                uint tint = Times(look.Log, 0.88f + j % 3 * 0.05f);
                m.Quad(KitMaterial.Timber, Rgb(0.95f, 0.86f, 0.72f), P(a0, -w, reach), P(a0, w, reach), P(a1, w, reach), P(a1, -w, reach), side);
                m.Quad(KitMaterial.Timber, tint, P(a0, w, reach), P(a0, w, back), P(a1, w, back), P(a1, w, reach), way);
                m.Quad(KitMaterial.Timber, tint, P(a0, -w, back), P(a0, -w, reach), P(a1, -w, reach), P(a1, -w, back), way);
                if (j % 2 == 0 && !m.Near || j % 2 == 1 || j == cuts - 1) m.Quad(KitMaterial.Timber, tint, P(a1, -w, reach), P(a1, w, reach), P(a1, w, back), P(a1, -w, back), way);
                if (j % 2 == 1) m.Quad(KitMaterial.Timber, tint, P(a0, -w, back), P(a0, w, back), P(a0, w, reach), P(a0, -w, reach), way);
            }
        }
    }

    /// <summary>The step out under a tent or a roof, a flared band of logs, and above it a steep skirt of shingles.</summary>
    private static void SlavicFlare(Mason m, float x, float z, int sides, float flat, float y, float by, float h, in SlavicLook look)
    {
        if (m.Far) return;
        float k = 1 / MathF.Cos(MathF.PI / sides);
        m.Lathe(KitMaterial.Timber, Times(look.Log, 0.9f), x, z, sides, [new((flat - 0.02f) * k, y), new((flat + by) * k, y + h)], false, 0.5f);
    }

    /// <summary>A box of logs: a room of a church. Sides in <paramref name="hidden"/> (as bits: front, right, back, left) lie inside a neighbour.</summary>
    /// <param name="flush">Whether only the logs of front and back run past the corners.</param>
    /// <param name="down">How far the far model's walls go on below, where it has no stone foot.</param>
    private static void SlavicRoom(Mason m, float x0, float x1, float z0, float z1, float y0, float y1, in SlavicLook look, int hidden, Func<int, IReadOnlyList<Opening>> holes, bool flush = false, float down = 0)
    {
        for (int s = 0; s < 4; s++)
        {
            if ((hidden >> s & 1) != 0) continue;
            // Next to a neighbour the logs run into it; elsewhere past the corner.
            int left = (hidden >> ((s + 3) % 4) & 1) != 0 ? 0 : 1, right = (hidden >> ((s + 1) % 4) & 1) != 0 ? 0 : 2;
            // The other two then stop behind the front.
            bool shut = flush && s % 2 == 1;
            float front = shut && !m.Far ? z1 - (m.Near ? 0.11f : 0.05f) : z1;
            SlavicLogs(m, Facade.Around(s, x0, x1, z0, front, y0), s % 2 == 0 ? x1 - x0 : front - z0, y1 - y0, holes(s), look, shut ? 0 : left | right, s % 2 == 1, down);
        }
    }

    /// <summary>The refectory: a low heated hall before the church proper, ridge along z, its front a gable with the door and a porch.</summary>
    /// <param name="behind">Whether its back shows past what it leans on.</param>
    private static void SlavicRefectory(Mason m, float hw, float z0, float z1, float foot, float h, in SlavicLook look, float porch, bool barrel, bool behind = false)
    {
        SlavicLook l = look;
        float w = 2 * hw, rise = hw * 1.05f, top = foot + h;
        if (!m.Far) m.Box(look.Base, look.BaseTint, new(-hw + 0.06f, 0, z0), new(hw - 0.06f, foot - 0.03f, z1 - 0.06f), behind ? Sides.Bottom : Sides.Bottom | Sides.Back);
        var glass = new Opening(0, 1.1f, 0.6f, 0.9f) { Uprights = 1, Levels = 1 };
        var door = new Opening(0, 0, 1.25f, 2.05f, Head.Flat, Fill.Door) { Tint = Rgb(0.9f, 0.62f, 0.46f), Landmark = true };
        int count = Math.Max(1, (int)((z1 - z0) / 2.7f));
        SlavicRoom(m, -hw, hw, z0, z1, foot, top, look, behind ? 0 : 4, s => s == 2 ? [] : s == 0 ? [door, glass with { X = -hw * 0.66f }, glass with { X = hw * 0.66f }] : Row(count, (z1 - z0) * 0.94f, glass), false, foot);
        var f = new Facade(new(0, 0, z1 - 0.09f), Vector3.UnitX);
        uint boards = Times(look.Log, 0.92f);
        if (!m.Far) SlavicBoards(m, f, w, top, rise, boards);
        if (!m.Far && behind) SlavicBoards(m, new Facade(new(0, 0, z0 + 0.09f), -Vector3.UnitX), w, top, rise, boards);
        SlavicPane(m, f, 0, top + rise * 0.30f, 0.5f, 0.6f, look);
        m.Roof(new RoofPlan(w, behind ? z0 : z0 - 0.9f, z1, top, rise) { Material = look.Roof.Material, Tint = look.Roof.Tint, EdgeTint = look.Paint, Thick = 0.09f, Eave = 0.45f, VergeFront = 0.5f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = boards });
        SlavicHorse(m, top + rise + 0.2f, z1 + 0.35f, 1, look.Log);
        if (!m.Far) SlavicPorch(m, 0, z1, foot, 2.7f, porch, 2.4f, l, barrel);
    }

    // ---- Church -----------------------------------------------------------------------------------

    /// <summary>
    /// A parish church, the altar to the back (-z): 0 of logs with a crowd of shingled domes on barrels as at
    /// Kizhi, 1 one tall tent over logs, 2 a small white one of stone like the one on the Nerl, 3 brick with five
    /// domes and a wall of bells, 4 the three towers in a row of the Carpathians.
    /// </summary>
    private static KitMesh SlavicChurch(int seed, int lod)
    {
        var rng = new Rng(seed * 1231 + 29);
        var m = new Mason("slavic church", seed, lod);
        switch (seed % 5)
        {
            case 0: SlavicManyDomed(m, rng); break;
            case 1: SlavicTented(m, rng); break;
            case 2: SlavicWhiteChurch(m, rng, false); break;
            case 3: SlavicWhiteChurch(m, rng, true); break;
            default: SlavicThreeTowers(m, rng); break;
        }
        m.Mesh.Footprint = new(6, 14);
        return m.Mesh;
    }

    private static void SlavicManyDomed(Mason m, Rng rng)
    {
        SlavicSkin scales = SlavicShingle(rng);
        SlavicLook look = SlavicChurchLook(rng, scales) with { Thick = 0.7f };
        uint field = look.Log;
        const float zc = -7.2f, arm = 5.5f, half = 2.1f;
        float foot = Draw(rng, 0.6f, 0.9f), low = foot + Draw(rng, 4.6f, 5.2f), flat = 3.7f, mid = low + Draw(rng, 3.4f, 4.0f), upper = 2.45f, high = mid + Draw(rng, 3.2f, 3.8f), k = 1 / MathF.Cos(MathF.PI / 8);

        // A cross of four short arms round an octagon.
        if (m.Far) m.Lathe(KitMaterial.Timber, Times(look.Log, 0.86f), 0, zc, 4, [new((flat - 0.03f) * 1.4142f, 0), new((flat - 0.03f) * 1.4142f, mid)], false);
        else
        {
            m.Lathe(look.Base, look.BaseTint, 0, zc, 8, [new((flat - 0.08f) * k, 0), new((flat - 0.08f) * k, foot + 0.05f)], false, 0.5f);
            SlavicEight(m, 0, zc, flat, foot, mid, look, false);
        }
        for (int s = 0; s < 4; s++)
        {
            using var at = m.At(0, 0, zc, s * QuarterTurn);
            float reach = s == 0 ? flat + 0.8f : arm;
            var glass = new Opening(0, 1.5f, 0.75f, 1.3f) { Uprights = 1, Levels = 2 };
            if (!m.Far) m.Box(look.Base, look.BaseTint, new(-half + 0.06f, 0, flat - 0.6f), new(half - 0.06f, foot - 0.012f, reach - 0.06f), Sides.Bottom | Sides.Back);
            // The west arm is only a gable above the hall.
            if (s != 0 || !m.Far) SlavicRoom(m, -half, half, flat - 0.6f, reach, foot, low, look, 4, e => e == 0 && s != 0 && s != 2 ? [glass] : [], true, foot);
            SlavicBochka(m, 2 * half, low, flat - 1.15f, reach, 3.0f, look, field);
            SlavicPoppy(m, 0, low + 2.45f, reach - 0.75f, 0.66f, 0.95f, look, scales);
            if (m.Far) continue;
            // A second tier of barrels over the first, against the last octagon.
            SlavicBochka(m, 2.7f, mid - 0.04f, upper - 0.9f, flat + 0.25f, 2.1f, look, field);
            SlavicPoppy(m, 0, mid + 1.6f, flat - 0.55f, 0.56f, 0.8f, look, scales);
        }
        // The roof between the tiers, and the last octagon with the great dome.
        if (m.Far) m.Lathe(look.Roof.Material, look.Roof.Tint, 0, zc, 4, [new((flat - 0.03f) * 1.4142f, mid), new(upper, mid + 1.0f)], false);
        else m.Lathe(look.Roof.Material, look.Roof.Tint, 0, zc, 8, m.Middle ? [new((flat - 0.3f) * k, mid - 0.12f), new((flat + 0.45f) * k, mid - 0.08f), new((upper - 0.2f) * k, mid + 1.1f)] : [new((flat - 0.3f) * k, mid - 0.15f), new((flat + 0.45f) * k, mid - 0.12f), new((flat + 0.45f) * k, mid - 0.02f), new((upper - 0.2f) * k, mid + 1.1f)], false, 0.5f);
        SlavicEight(m, 0, zc, upper, m.Far ? mid + 0.5f : mid + 0.7f, high, look, false);
        for (int i = 1; i < 8; i += 2) SlavicPane(m, SlavicFacet(0, 0, zc, upper, MathF.Tau * i / 8), 0, high - 1.5f, 0.45f, 0.8f, look);
        m.Lathe(look.Roof.Material, look.Roof.Tint, 0, zc, 8, m.Far ? [new((upper - 0.035f) * k, high), new(0.98f, high + 1.2f)] : m.Middle ? [new((upper - 0.3f) * k, high - 0.12f), new((upper + 0.4f) * k, high - 0.08f), new(0.85f, high + 1.3f)] : [new((upper - 0.3f) * k, high - 0.15f), new((upper + 0.4f) * k, high - 0.12f), new((upper + 0.4f) * k, high - 0.02f), new(1.1f, high + 1.3f)], false, 0.5f);
        SlavicPoppy(m, 0, high + 0.9f, zc, Draw(rng, 1.45f, 1.6f), 1.6f, look, scales);
        SlavicRefectory(m, 3.3f, zc + flat + 0.7f, 8.4f, foot, 3.1f, look, 2.3f, Chance(rng, 0.5f), true);
    }

    private static void SlavicTented(Mason m, Rng rng)
    {
        SlavicSkin scales = SlavicShingle(rng), tent = Chance(rng, 0.5f) ? scales : new(KitMaterial.Planks, Rgb(0.95f, 0.93f, 0.92f));
        SlavicLook look = SlavicChurchLook(rng, tent);
        uint field = look.Log;
        float half = Draw(rng, 4.4f, 4.8f), zc = -5.2f, foot = Draw(rng, 0.6f, 0.9f), low = foot + Draw(rng, 5.6f, 6.6f), flat = half * 0.93f, high = low + Draw(rng, 4.2f, 5.4f), k = 1 / MathF.Cos(MathF.PI / 8);
        m.Box(look.Base, look.BaseTint, new(-half + 0.06f, 0, zc - half + 0.06f), new(half - 0.06f, foot - 0.012f, zc + half - 0.06f));
        var glass = new Opening(0, 1.6f, 0.75f, 1.25f) { Uprights = 1, Levels = 2 };
        SlavicRoom(m, -half, half, zc - half, zc + half, foot, low, look, 0, s => s % 2 == 1 ? [glass with { X = -half * 0.45f }, glass with { X = half * 0.45f }, glass with { X = 0, Y = 3.9f, H = 0.9f }] : []);
        // Four little barrels or plain slopes lead from four sides over to eight.
        m.Lathe(tent.Material, tent.Tint, 0, zc, 4, m.Far ? [new(half * 1.414f, low), new(half * 1.414f * 0.64f, low + 1.9f)] : [new((half - 0.3f) * 1.414f, low - 0.1f), new((half + 0.4f) * 1.414f, low - 0.08f), new((half + 0.4f) * 1.414f, low + 0.03f), new(half * 0.9f, low + 1.9f)], false, 0.5f);
        SlavicEight(m, 0, zc, flat, m.Far ? low : low - 0.2f, high, look);
        for (int i = 0; i < 8; i += 2) SlavicPane(m, SlavicFacet(0, 0, zc, flat, MathF.Tau * i / 8), 0, high - 2.4f, 0.65f, 1.1f, look);
        // The tent, on a flare that throws the water clear.
        SlavicFlare(m, 0, zc, 8, flat, high - 1.1f, 0.55f, 1.1f, look);
        float h = Draw(rng, 12, 15), wide = flat + (m.Far ? 0.2f : 0.55f), neck = 0.72f;
        m.Lathe(tent.Material, tent.Tint, 0, zc, 8, m.Far ? [new(0.05f, high - 0.05f), new(wide * k, high - 0.05f), new(0.02f, high + h + 1)]
            : [new((wide - 0.4f) * k, high - 0.04f), new((wide + 0.35f) * k, high - 0.06f), new((wide + 0.35f) * k, high + 0.05f), new(flat * 0.88f * k, high + h * 0.13f), new(neck, high + h)], false, 0.5f);
        if (m.Near)
            for (int i = 0; i < 8; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 8;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), o = new(0, 0, zc);
                m.Beam(KitMaterial.Planks, Times(tent.Tint, 0.85f), o + way * flat * 0.88f * k + Vector3.UnitY * (high + h * 0.13f), o + way * neck + Vector3.UnitY * (high + h), 0.2f, 0.12f, false);
            }
        SlavicPoppy(m, 0, high + h - 0.25f, zc, Draw(rng, 0.95f, 1.1f), 1.0f, look, scales);
        // The altar stands out to the back under a barrel with a dome of its own.
        const float apse = 2.7f;
        float back = zc - half;
        m.Box(look.Base, look.BaseTint, new(-apse + 0.06f, 0, back - 3.3f + 0.06f), new(apse - 0.06f, foot - 0.012f, back), Sides.Bottom | Sides.Front);
        SlavicRoom(m, -apse, apse, back - 3.3f, back, foot, foot + 3.6f, look, 1, s => s == 2 ? [glass with { Y = 1.2f, H = 1.0f }] : []);
        using (m.At(0, 0, back, MathF.PI))
        {
            SlavicBochka(m, 2 * apse, foot + 3.6f, -0.05f, 3.3f, 3.5f, look, field);
            SlavicPoppy(m, 0, foot + 6.5f, 1.9f, 0.72f, 1.0f, look, scales);
        }
        // Chapels to both sides on some of them, with the same barrels; stairs and hall to the west.
        SlavicRefectory(m, 3.3f, zc + half, 9.8f, foot, 3.2f, look, 2.4f, true);
    }

    /// <summary>A small church of white stone or brick: one or five domes over a cube with rounded or keeled gables, a low porch before it.</summary>
    private static void SlavicWhiteChurch(Mason m, Rng rng, bool brick)
    {
        SlavicCoat c = SlavicChurchCoat(rng, brick);
        bool helmet = !brick && Chance(rng, 0.5f), arcade = !brick && Chance(rng, 0.6f);
        c = brick ? c with { Dome = SlavicPaintedDome(rng) with { Stars = 0 } } : c with { Roof = new(KitMaterial.Plaster, Rgb(0.40f, 0.56f, 0.48f)), Great = Chance(rng, 0.6f) ? SlavicGold : new(KitMaterial.Plaster, Rgb(0.42f, 0.47f, 0.54f)) };
        float half = Draw(rng, 4.6f, 5.0f), length = brick ? 9.4f : Draw(rng, 10, 11), h = brick ? Draw(rng, 8.4f, 9.4f) : Draw(rng, 9.6f, 11), apse = half * 0.52f, z0 = -13.4f + apse, z1 = z0 + length, zc = (z0 + z1) / 2;
        SlavicArch kind = brick ? SlavicArch.Keel : SlavicArch.Round;
        SlavicCube(m, -half, half, z0, z1, 0, h, [0.31f, 0.38f, 0.31f], brick ? [0.31f, 0.38f, 0.31f] : [0.30f, 0.37f, 0.33f], kind, c, false, arcade, 1, 1.3f);
        SlavicApse(m, 0, z0 - 0.1f, apse, h * 0.70f, 1, false, c);
        if (!brick && !m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicApse(m, s * half * 0.70f, z0 + 0.2f, half * 0.29f, h * 0.64f, 0, false, c);
        float roof = h + (brick ? 1.5f : half * 0.38f), r = half * (brick ? 0.31f : 0.38f);
        SlavicTurret(m, 0, roof + (brick ? 0 : 0.35f), zc, r, r * (brick ? 2.1f : 2.0f), brick ? 1.5f : 1.0f, helmet ? SlavicHat.Helmet : SlavicHat.Onion, c.Great, c, 6, false);
        if (brick)
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) SlavicTurret(m, sx * half * 0.60f, h + 0.7f, zc + sz * length * 0.30f, r * 0.58f, r * 1.4f, 0.7f, SlavicHat.Onion, c.Dome, c, 4, false);

        // The low hall to the west with its porch and, on its front, the bells in an open wall.
        float nw = half * Draw(rng, 1.35f, 1.55f), n1 = brick ? 7.2f : 6.0f, low = 3.9f, rise = nw * 0.34f;
        var door = new Opening(0, 0, 1.6f, 2.9f, Head.Round, Fill.Door) { Frame = 0.24f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.5f, Tint = Rgb(0.82f, 0.5f, 0.36f), Landmark = true };
        var light = new Opening(0, 1.2f, 0.7f, 1.5f, Head.Round) { Frame = 0.16f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.35f, Uprights = 0, Levels = 2 };
        float run = n1 - z1;
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -nw / 2, nw / 2, z1, n1);
            m.Wall(f, run, low, Row(2, run, light), c.Wall, c.Tint);
            SlavicCourse(m, f, run / 2, low - 0.32f, 0.3f, 0.18f, c, false);
            SlavicStrip(m, f, s == 1 ? -run / 2 : run / 2 - 0.5f, s == 1 ? -run / 2 + 0.5f : run / 2, 0, low - 0.32f, 0.12f, c, s == 1 ? -1 : 1);
        }
        m.Roof(new RoofPlan(nw, z1 - 0.12f, n1 - (m.Far ? 0 : 0.3f), low, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.4f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
        SlavicBellWall(m, new Facade(new(0, 0, n1), Vector3.UnitX), nw, low + rise + Draw(rng, 0.8f, 1.6f), door, c, brick ? 3 : 2, low);
        if (m.Near)
        {
            m.Box(KitMaterial.Ashlar, White, new(-1.7f, 0, n1), new(1.7f, 0.16f, n1 + 1.5f), Sides.Bottom | Sides.Back);
            m.Box(KitMaterial.Ashlar, White, new(-1.3f, 0.15f, n1), new(1.3f, 0.3f, n1 + 0.9f), Sides.Bottom | Sides.Back);
        }
    }

    /// <summary>
    /// The west front as a wall that rises above the roof and holds the bells in open arches, under little
    /// gables: what Pskov and Novgorod have for a belfry.
    /// </summary>
    /// <param name="y">Where the arches begin.</param>
    /// <param name="eaves">Height of the hall behind.</param>
    private static void SlavicBellWall(Mason m, in Facade f, float w, float y, Opening door, in SlavicCoat c, int bells, float eaves)
    {
        const float thick = 0.95f;
        float bay = w * (bells == 3 ? 0.88f : 0.72f) / bells, wide = bells * bay, h = bay * 1.45f, top = y + h, hw = w / 2;
        var arch = new Opening(0, y - eaves + 0.15f, bay * 0.60f, h - 0.55f, Head.Round, Fill.Open) { Frame = 0, Depth = thick };
        Facade g = f;
        Vector3 P(float x, float yy, float z) => g.At(x, yy, z);
        m.Wall(f, w, eaves, [door], c.Wall, c.Tint, false);
        // Above the hall the wall narrows to the belfry with sloping shoulders.
        float shoulder = y - 0.2f;
        foreach (int back in (ReadOnlySpan<int>)[0, 1])
        {
            Facade a = back == 0 ? new(f.At(0, eaves), f.Right) : new(f.At(0, eaves, -thick), -f.Right);
            List<Opening> holes = Row(bells, wide, back == 0 ? arch : arch with { Depth = 0 });
            // Only from near by does one look through.
            if (m.Far || m.Middle && back == 1) holes = [];
            else if (m.Middle) holes = Row(bells, wide, arch with { Fill = Fill.Dark });
            m.Wall(a, wide, top - eaves, holes, c.Wall, back == 0 ? c.Tint : Times(c.Tint, 0.9f), false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Poly(c.Wall, back == 0 ? c.Tint : Times(c.Tint, 0.9f), s > 0 ? [a.At(wide / 2, 0), a.At(hw, 0), a.At(wide / 2, shoulder - eaves)] : [a.At(-hw, 0), a.At(-wide / 2, 0), a.At(-wide / 2, shoulder - eaves)]);
            for (int i = 0; i < bells; i++)
            {
                float x = (i - (bells - 1) / 2f) * bay;
                if (m.Far) { if (back == 0) m.Quad(KitMaterial.Iron, Rgb(0.24f, 0.22f, 0.2f), a.At(x - arch.W / 2, arch.Y, 0.03f), a.At(x + arch.W / 2, arch.Y, 0.03f), a.At(x + arch.W / 2, arch.Top - 0.3f, 0.03f), a.At(x - arch.W / 2, arch.Top - 0.3f, 0.03f)); continue; }
                if (m.Near && back == 0) SlavicMould(m, a, SlavicLegs(SlavicCurve(SlavicArch.Round, arch.W, arch.W / 2, 4), x, arch.Spring, arch.Y), 0.16f, 0.1f, c.TrimWork, c.Trim, 0, 1);
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector3 lo = P(s * hw, eaves, 0), hi = P(s * wide / 2, shoulder, 0), back = -f.Out * thick, up = Vector3.UnitY * (top - shoulder);
            if (s > 0) { m.Quad(c.Roof.Material, c.Roof.Tint, lo, lo + back, hi + back, hi); m.Quad(c.Wall, c.Tint, hi, hi + back, hi + back + up, hi + up); }
            else { m.Quad(c.Roof.Material, c.Roof.Tint, lo + back, lo, hi, hi + back); m.Quad(c.Wall, c.Tint, hi + back, hi, hi + up, hi + back + up); }
        }
        if (!m.Far)
        {
            foreach (int back in (ReadOnlySpan<int>)[0, 1])
            {
                Facade a = back == 0 ? f : new(f.At(0, 0, -thick), -f.Right);
                m.Slab(a, c.TrimWork, c.Trim, -wide / 2 - 0.12f, wide / 2 + 0.12f, top - 0.24f, top, 0.14f, f.Right);
                if (back == 0) m.Slab(a, c.TrimWork, c.Trim, -hw, hw, eaves - 0.32f, eaves - 0.02f, 0.18f, f.Right);
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, f, s * (hw - 0.3f) - 0.29f, s * (hw - 0.3f) + 0.29f, 0, eaves - 0.32f, 0.14f, c, s);
            float gate = door.W;
            SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, gate + 0.8f, gate * 0.5f + 0.85f, m.Pick(6, 3, 1)), 0, door.Spring, 0), 0.26f, 0.28f, c.TrimWork, c.Trim);
        }
        // Each bell under a small gable of its own, all on one roof.
        using (m.Within(new Matrix4x4(f.Right.X, 0, f.Right.Z, 0, 0, 1, 0, 0, f.Out.X, 0, f.Out.Z, 0, f.Origin.X, 0, f.Origin.Z, 1)))
        {
            Vector2[] curve = SlavicCurve(SlavicArch.Keel, wide, wide * 0.42f, m.Pick(6, 3, 2));
            SlavicVault(m, curve, top, -thick, 0, m.Far ? 0 : 0.22f, m.Far ? 0 : 0.22f, m.Far ? 0.001f : 0.1f, c.Roof, c.TrimWork, c.Trim, true, true, false, true);
            SlavicField(m, new Facade(new(0, 0, 0), Vector3.UnitX), 0, top, curve, c.Wall, c.Tint);
            SlavicField(m, new Facade(new(0, 0, -thick), -Vector3.UnitX), 0, top, curve, c.Wall, c.Tint);
            float tip = top + wide * 0.42f;
            if (!m.Far) m.Lathe(c.TrimWork, c.Trim, 0, -thick / 2, m.Pick(8, 6, 0), [new(0.3f, tip - 0.35f), new(0.3f, tip + 0.6f)]);
            if (!m.Far) SlavicCupola(m, 0, tip + 0.6f, -thick / 2, 0.36f, SlavicHat.Onion, c.Great);
        }
        if (!m.Near) return;
        int from = m.Mesh.Vertices.Count;
        for (int i = 0; i < bells; i++)
        {
            Vector3 b = f.At((i - (bells - 1) / 2f) * bay, eaves + arch.Top - 0.2f, -thick / 2);
            float r = arch.W * (0.30f - i * 0.03f);
            m.Lathe(KitMaterial.Plaster, Rgb(0.62f, 0.44f, 0.20f), b.X, b.Z, 7, [new(0.02f, b.Y - r * 1.9f), new(r, b.Y - r * 1.95f), new(r * 0.62f, b.Y - r * 1.0f), new(0.02f, b.Y - r * 0.2f)]);
            m.Beam(KitMaterial.Timber, Rgb(0.6f, 0.5f, 0.42f), b - f.Right * arch.W * 0.5f - Vector3.UnitY * r * 0.2f, b + f.Right * arch.W * 0.5f - Vector3.UnitY * r * 0.2f, 0.12f, 0.12f, false);
        }
        SlavicSheen(m, from);
    }

    /// <summary>One room of a Carpathian church with the tower on it: roofs and walls in turn, each smaller than the last, and an onion.</summary>
    private static void SlavicStepped(Mason m, float z, float half, float foot, float wall, int tiers, float grow, in SlavicLook look, SlavicSkin roof, SlavicSkin top, float skirt)
    {
        const float q = 1.4142f;
        SlavicLook l = look;
        float y = foot + wall, r = half;
        // The long eaves that keep the lower logs dry, on brackets.
        if (!m.Far) m.Lathe(roof.Material, roof.Tint, 0, z, 4, [new((r - 0.12f) * q, skirt - 0.95f + 0.02f), new((r + 1.25f) * q, skirt - 0.98f), new((r + 1.25f) * q, skirt - 0.88f), new((r - 0.12f) * q, skirt + 0.45f)], false, 0.5f);
        for (int t = 0; t <= tiers; t++)
        {
            float next = t == tiers ? 0.62f : r * (t == 0 ? 0.70f : 0.68f), up = (r - next) * grow, eave = m.Far ? 0 : 0.42f, point = t == tiers ? 0.6f : 0;
            m.Lathe(roof.Material, roof.Tint, 0, z, 4, m.Far ? [new((r + eave) * q, y), new((next - point) * q, y + up + point * grow)] : [new((r - 0.2f) * q, y - 0.12f), new((r + eave) * q, y - 0.1f), new((r + eave) * q, y), new((r * 0.55f + next * 0.45f) * q, y + up * 0.38f), new(next * q, y + up), ..t == tiers ? [new Vector2(0.02f, y + up + 0.3f)] : Array.Empty<Vector2>()], false, 0.5f);
            y += up;
            if (t == tiers) break;
            float drum = next * 0.62f;
            m.Lathe(t == 0 ? KitMaterial.Timber : roof.Material, t == 0 ? Times(l.Log, 0.92f) : Times(roof.Tint, 0.9f), 0, z, 4, [new(next * q, y - 0.1f), new(next * q, y + drum)], false, 0.5f);
            for (int s = 0; s < 4; s++) if (next > 1.2f) SlavicPane(m, Facade.Around(s, -next, next, z - next, z + next), 0, y + drum * 0.25f, 0.42f, 0.5f, look);
            y += drum;
            r = next;
        }
        SlavicPoppy(m, 0, y - 0.25f, z, 0.62f + half * 0.06f, 0.7f, look, top);
    }

    private static void SlavicThreeTowers(Mason m, Rng rng)
    {
        SlavicSkin shingle = new(KitMaterial.Slate, Choose(rng, [Rgb(1, 0.80f, 0.62f), Rgb(1, 0.88f, 0.74f), Rgb(0.92f, 0.86f, 0.80f)])), top = Chance(rng, 0.4f) ? SlavicGold : shingle;
        SlavicLook look = SlavicChurchLook(rng, shingle) with { Thick = 0.42f };
        // The middle one is the highest with the Boykos, the one over the door with the Lemkos.
        bool west = Chance(rng, 0.45f);
        float foot = Draw(rng, 0.5f, 0.8f), a = Draw(rng, 2.6f, 2.8f), b = Draw(rng, 3.6f, 3.9f), c = Draw(rng, 2.6f, 2.8f), zb = -1.6f, wall = Draw(rng, 4.4f, 5.0f);
        float za = zb - b - a, zc = zb + b + c, skirt = foot + 3.5f, grow = Draw(rng, 1.25f, 1.55f);
        var glass = new Opening(0, 1.0f, 0.6f, 0.95f) { Uprights = 1, Levels = 1 };
        var door = new Opening(0, 0, 1.3f, 2.05f, Head.Flat, Fill.Door) { Tint = Rgb(0.9f, 0.62f, 0.46f), Landmark = true };
        void Room(float z, float half, int hidden, Func<int, IReadOnlyList<Opening>> holes)
        {
            if (!m.Far) m.Box(look.Base, look.BaseTint, new(-half + 0.06f, 0, z - half + 0.06f), new(half - 0.06f, foot - 0.012f, z + half - 0.06f), Sides.Bottom);
            SlavicRoom(m, -half, half, z - half, z + half, foot, foot + wall, look, hidden, holes, false, foot);
        }
        Room(za, a, 1, s => s == 2 ? [] : [glass]);
        Room(zb, b, 0, s => s % 2 == 1 ? [glass with { X = -b * 0.4f }, glass with { X = b * 0.4f }] : []);
        Room(zc, c, 4, s => s == 0 ? [door] : [glass]);
        SlavicStepped(m, za, a, foot, wall, 1, grow, look, shingle, top, skirt);
        SlavicStepped(m, zb, b, foot, wall + 0.9f, west ? 1 : 3, grow, look, shingle, top, skirt + 0.06f);
        SlavicStepped(m, zc, c, foot, wall + (west ? 5.2f : 0), west ? 2 : 1, west ? grow * 1.25f : grow, look, shingle, top, skirt - 0.05f);
        // From afar the three eaves are one.
        if (m.Far) m.Taper(shingle.Material, shingle.Tint, 0, skirt - 0.95f, (za - a + zc + c) / 2, 2 * b + 2.2f, zc + c - za + a + 2.4f, 2 * a - 0.1f, zc + c - za + a - 1, 1.5f, false, true);
        // The walls above the rooms, up to where the towers' roofs begin.
        void Rise(float z, float half, float by)
        {
            if (by <= 0) return;
            if (by < 2) { float up = foot + wall + (m.Middle ? 0.05f : 0); SlavicRoom(m, -half, half, z - half, z + half, up, foot + wall + by, look, 0, _ => []); return; }
            // The belfry over the door is boarded and leans in, with small round holes for the sound.
            const float q = 1.4142f;
            m.Lathe(KitMaterial.Planks, Times(look.Log, 0.95f), 0, z, 4, [new((half - 0.05f) * q, foot + wall - 0.05f), new(m.Far ? half * q : half * q - 0.27f, foot + wall + by)], false, 0.5f);
            for (int s = 0; s < 4 && !m.Far; s++)
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    Facade f = Facade.Around(s, -half, half, z - half, z + half, foot + wall + by - 1.7f);
                    m.Quad(KitMaterial.Iron, Rgb(0.22f, 0.2f, 0.19f), f.At(t * half * 0.4f - 0.3f, 0, 0), f.At(t * half * 0.4f + 0.3f, 0, 0), f.At(t * half * 0.4f + 0.3f, 1.0f, 0), f.At(t * half * 0.4f - 0.3f, 1.0f, 0));
                }
        }
        Rise(zb, b, 0.9f);
        Rise(zc, c, west ? 5.2f : 0);
        if (m.Near)
        {
            // Brackets under the long eaves.
            foreach ((float z, float half) in (ReadOnlySpan<(float, float)>)[(za, a), (zb, b), (zc, c)])
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    for (int i = -1; i <= 1; i++)
                        m.Beam(KitMaterial.Timber, Times(look.Log, 0.9f), new(s * (half - 0.05f), foot + 1.5f, z + i * half * 0.8f), new(s * (half + 1.05f), foot + 2.68f, z + i * half * 0.8f), 0.16f, 0.18f, false);
        }
        if (!m.Far) SlavicPorch(m, 0, zc + c, foot, 2.5f, 1.7f, 2.42f, look, false);
    }

    // ---- Chapel -----------------------------------------------------------------------------------

    /// <summary>
    /// A chapel for a lane or a graveyard: 0 one room of logs with a gallery and an onion on its ridge, 1 a white
    /// cube with a gilded dome, 2 eight-sided logs under a tent, 3 brick with a stepped gable, as in the west.
    /// </summary>
    private static KitMesh SlavicChapel(int seed, int lod)
    {
        var rng = new Rng(seed * 1451 + 31);
        var m = new Mason("slavic chapel", seed, lod);
        SlavicSkin scales = SlavicShingle(rng);
        SlavicLook look = SlavicChurchLook(rng, scales);
        switch (seed % 4)
        {
            case 0:
            {
                float hw = Draw(rng, 2.5f, 2.8f), foot = Draw(rng, 0.4f, 0.7f), h = Draw(rng, 3.0f, 3.5f), z0 = -5.6f, z1 = 2.6f, top = foot + h, rise = hw * Draw(rng, 1.35f, 1.6f), zm = (z0 + z1) / 2;
                look = look with { Thick = 0.4f };
                m.Box(look.Base, look.BaseTint, new(-hw + 0.06f, 0, z0 + 0.06f), new(hw - 0.06f, foot - 0.012f, z1 - 0.06f));
                var glass = new Opening(0, 1.2f, 0.55f, 0.8f) { Uprights = 1, Levels = 1 };
                SlavicRoom(m, -hw, hw, z0, z1, foot, top, look, 0, s => s == 0 ? [new Opening(0, 0, 1.15f, 2.0f, Head.Flat, Fill.Door) { Tint = Rgb(0.9f, 0.62f, 0.46f), Landmark = true }] : s == 2 ? [] : Row(2, 7, glass));
                uint boards = Times(look.Log, 0.92f);
                var f = new Facade(new(0, 0, z1 - 0.09f), Vector3.UnitX);
                if (!m.Far) { SlavicBoards(m, f, 2 * hw, top, rise, boards); SlavicBoards(m, new Facade(new(0, 0, z0 + 0.09f), -Vector3.UnitX), 2 * hw, top, rise, boards); }
                SlavicPane(m, f, 0, top + rise * 0.24f, 0.5f, 0.7f, look);
                m.Roof(new RoofPlan(2 * hw, z0, z1, top, rise) { Material = scales.Material, Tint = scales.Tint, EdgeTint = look.Paint, Thick = 0.09f, Eave = 0.5f, VergeFront = 0.6f, VergeBack = 0.4f, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = boards });
                SlavicHorse(m, top + rise + 0.2f, z1 + 0.42f, 1, look.Log);
                m.Block(KitMaterial.Planks, look.Log, 0, top + rise - 1.2f, zm, 1.3f, 1.8f, 1.5f);
                SlavicPoppy(m, 0, top + rise + 0.6f, zm, Draw(rng, 0.7f, 0.85f), 0.9f, look, Chance(rng, 0.35f) ? SlavicGold : scales);
                // An open gallery across the front, where people wait out the rain.
                m.Box(KitMaterial.Planks, look.Log, new(-hw - 0.2f, 0, z1), new(hw + 0.2f, foot, z1 + 2.2f), Sides.Bottom, Vector3.UnitX);
                foreach (float x in (ReadOnlySpan<float>)[-hw, -0.8f, 0.8f, hw]) SlavicPost(m, x, z1 + 2.0f, foot, h - 0.9f, 0.11f, look.Paint);
                float eave = foot + h - 0.9f;
                Vector3 p0 = new(-hw - 0.45f, eave - 0.05f, z1 + 2.45f), p1 = new(hw + 0.45f, eave - 0.05f, z1 + 2.45f), p2 = new(hw + 0.45f, eave + 1.15f, z1 - 0.05f), p3 = new(-hw - 0.45f, eave + 1.15f, z1 - 0.05f), thick = Vector3.UnitY * (m.Far ? 0 : 0.1f);
                m.Quad(scales.Material, scales.Tint, p0 + thick, p1 + thick, p2 + thick, p3 + thick, p3 - p0);
                m.Quad(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), p3, p2, p1, p0, p3 - p0);
                if (!m.Far)
                {
                    m.Quad(SlavicPaintwork, look.Paint, p2, p3, p3 + thick, p2 + thick);
                    m.Quad(SlavicPaintwork, look.Paint, p0, p1, p1 + thick, p0 + thick);
                    m.Quad(SlavicPaintwork, look.Paint, p1, p2, p2 + thick, p1 + thick);
                    m.Quad(SlavicPaintwork, look.Paint, p3, p0, p0 + thick, p3 + thick);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    {
                        m.Both(SlavicPaintwork, Times(look.Accent, 0.95f), new(s * 0.8f, foot, z1 + 2.0f), new(s * hw, foot, z1 + 2.0f), new(s * hw, foot + 0.9f, z1 + 2.0f), new(s * 0.8f, foot + 0.9f, z1 + 2.0f));
                        m.Both(SlavicPaintwork, Times(look.Accent, 0.95f), new(s * hw, foot, z1 + 0.05f), new(s * hw, foot, z1 + 2.0f), new(s * hw, foot + 0.9f, z1 + 2.0f), new(s * hw, foot + 0.9f, z1 + 0.05f));
                    }
                    m.Box(KitMaterial.Planks, Times(look.Log, 0.9f), new(-0.75f, 0, z1 + 2.2f), new(0.75f, foot * 0.5f, z1 + 2.55f), Sides.Bottom | Sides.Back, Vector3.UnitX);
                }
                else m.Box(KitMaterial.Planks, Times(look.Log, 0.6f), new(-hw, foot, z1), new(hw, eave + 0.2f, z1 + 1.9f), Sides.Bottom | Sides.Back | Sides.Top);
                if (m.Far)
                {
                    m.Poly(KitMaterial.Planks, Times(look.Log, 0.6f), [new(hw, eave + 0.2f, z1 + 1.9f), new(hw, eave + 0.2f, z1), new(hw, eave + 1.12f, z1)]);
                    m.Poly(KitMaterial.Planks, Times(look.Log, 0.6f), [new(-hw, eave + 0.2f, z1), new(-hw, eave + 0.2f, z1 + 1.9f), new(-hw, eave + 1.12f, z1)]);
                }
                break;
            }
            case 1:
            {
                bool brick = Chance(rng, 0.35f);
                SlavicCoat c = SlavicChurchCoat(rng, brick) with { Dome = SlavicGold, Roof = new(KitMaterial.Plaster, Rgb(0.40f, 0.56f, 0.48f)) };
                float half = Draw(rng, 2.73f, 3.03f), h = Draw(rng, 5.4f, 6.4f), zc = -1.6f, r = half * 0.40f;
                SlavicCube(m, -half, half, zc - half, zc + half, 0, h, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], brick ? SlavicArch.Keel : SlavicArch.Round, c, false, false, 1, 1.0f);
                SlavicApse(m, 0, zc - half - 0.1f, half * 0.55f, h * 0.68f, 1, false, c);
                SlavicTurret(m, 0, h + 0.9f, zc, r, r * 1.9f, 0.9f, Chance(rng, 0.4f) ? SlavicHat.Helmet : SlavicHat.Onion, Chance(rng, 0.6f) ? SlavicGold : SlavicPaintedDome(rng), c, 6, false);
                SlavicVestibule(m, zc + half, 1.5f, 5.6f - zc - half, 3.2f, c);
                break;
            }
            case 2:
            {
                float flat = Draw(rng, 2.8f, 3.1f), foot = Draw(rng, 0.4f, 0.7f), h = Draw(rng, 3.4f, 4.2f), zc = -1.8f, top = foot + h, up = Draw(rng, 5.6f, 7.4f), k = 1 / MathF.Cos(MathF.PI / 8), neck = 0.44f;
                look = look with { Thick = 0.4f };
                m.Lathe(look.Base, look.BaseTint, 0, zc, 8, [new((flat - 0.08f) * k, 0), new((flat - 0.08f) * k, foot - 0.012f)], false, 0.5f);
                m.Lathe(look.Base, look.BaseTint, 0, zc, 8, [new((flat - 0.08f) * k, foot - 0.012f), new((flat - 0.5f) * k, foot - 0.01f)], false, 0.5f);
                SlavicEight(m, 0, zc, flat, foot, top, look);
                for (int i = 1; i < 8; i++) if (i != 4) SlavicPane(m, SlavicFacet(0, 0, zc, flat, MathF.Tau * i / 8), 0, foot + 1.3f, 0.55f, 0.95f, look);
                m.Anchor("door", new(0, foot, zc + flat + 0.1f), Vector3.UnitZ);
                if (!m.Far)
                {
                    var f = new Facade(new(0, foot, zc + flat), Vector3.UnitX);
                    m.Slab(f, SlavicPaintwork, look.Paint, -0.75f, 0.75f, 0, 2.2f, 0.09f, default, -0.12f);
                    m.Quad(KitMaterial.Planks, Rgb(0.9f, 0.62f, 0.46f), f.At(-0.55f, 0.04f, 0.105f), f.At(0.55f, 0.04f, 0.105f), f.At(0.55f, 2.0f, 0.105f), f.At(-0.55f, 2.0f, 0.105f));
                }
                SlavicFlare(m, 0, zc, 8, flat, top - 0.8f, 0.42f, 0.8f, look);
                float wide = flat + 0.42f;
                m.Lathe(scales.Material, scales.Tint, 0, zc, 8, m.Far ? [new(0.05f, top - 0.05f), new(wide * k, top - 0.05f), new(0.02f, top + up + 0.6f)]
                    : [new((wide - 0.3f) * k, top - 0.03f), new((wide + 0.3f) * k, top - 0.05f), new((wide + 0.3f) * k, top + 0.05f), new(flat * 0.88f * k, top + up * 0.15f), new(neck, top + up)], false, 0.5f);
                if (m.Near)
                    for (int i = 0; i < 8; i++)
                    {
                        float a = MathF.Tau * (i + 0.5f) / 8;
                        Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), o = new(0, 0, zc);
                        m.Beam(KitMaterial.Planks, Times(scales.Tint, 0.85f), o + way * flat * 0.88f * k + Vector3.UnitY * (top + up * 0.15f), o + way * neck + Vector3.UnitY * (top + up), 0.14f, 0.09f, false);
                    }
                SlavicPoppy(m, 0, top + up - 0.2f, zc, Draw(rng, 0.62f, 0.75f), 0.7f, look, Chance(rng, 0.35f) ? SlavicGold : scales);
                SlavicPorch(m, 0, zc + flat, foot, 2.3f, 5.3f - zc - flat, 2.4f, look, Chance(rng, 0.5f));
                break;
            }
            default:
            {
                SlavicCoat c = SlavicGothicCoat(rng);
                float hw = Draw(rng, 2.9f, 3.2f), h = Draw(rng, 5.0f, 6.0f), z0 = -3.6f, z1 = 5.6f, rise = hw * 1.5f, run = z1 - z0;
                var tall = new Opening(0, 1.5f, 0.95f, h * 0.56f, Head.Pointed) { Frame = 0.17f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.35f, Uprights = 1, Levels = 2 };
                var door = new Opening(0, 0, 1.5f, 2.9f, Head.Pointed, Fill.Door) { Frame = 0.3f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.6f, Tint = Rgb(0.75f, 0.5f, 0.38f), Landmark = true };
                for (int s = 0; s < 4; s++)
                {
                    if (s == 2) continue;
                    Facade f = Facade.Around(s, -hw, hw, z0, z1);
                    float w = s == 0 ? 2 * hw : run;
                    m.Wall(f, w, h, s == 0 ? [door] : Row(3, run, tall), c.Wall, c.Tint);
                    if (m.Far) continue;
                    SlavicCourse(m, f, w / 2, h - 0.3f, 0.3f, 0.16f, c, s == 0);
                    SlavicTeeth(m, f, -w / 2 + 0.2f, w / 2 - 0.2f, h - 0.62f, 0.3f, c.TrimWork, c.Trim);
                    if (s == 0) { foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicNiche(m, f, t * hw * 0.62f, 1.4f, 0.75f, h * 0.5f, SlavicArch.Pointed, c); continue; }
                    // Buttresses between the windows, their heads sloping back into the wall.
                    for (int i = 0; i <= 3; i++)
                    {
                        float x = Math.Clamp(run * (i / 3f - 0.5f), -run / 2 + 0.32f, run / 2 - 0.32f), a = x - 0.3f, b = x + 0.3f, up = h * 0.72f, d = 0.5f;
                        m.Quad(c.Wall, c.Tint, f.At(a, 0, d), f.At(b, 0, d), f.At(b, up, d), f.At(a, up, d));
                        m.Quad(c.Wall, c.Tint, f.At(b, 0, d), f.At(b, 0), f.At(b, up), f.At(b, up, d));
                        m.Quad(c.Wall, c.Tint, f.At(a, 0), f.At(a, 0, d), f.At(a, up, d), f.At(a, up));
                        m.Quad(c.Roof.Material, c.Roof.Tint, f.At(a, up, d), f.At(b, up, d), f.At(b, up + 0.8f), f.At(a, up + 0.8f));
                        m.Poly(c.Wall, c.Tint, [f.At(b, up, d), f.At(b, up), f.At(b, up + 0.8f)]);
                        m.Poly(c.Wall, c.Tint, [f.At(a, up), f.At(a, up, d), f.At(a, up + 0.8f)]);
                    }
                }
                m.Roof(new RoofPlan(2 * hw, z0 - 0.1f, z1 - 0.3f, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.35f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
                SlavicCrowGable(m, new Facade(new(0, 0, z1), Vector3.UnitX), 2 * hw, h, rise, 5, 0.45f, c, true, fine: true);
                // The nave is a little wider than the choir, which ends in five sides of an octagon.
                m.Quad(c.Wall, c.Tint, new(-hw + 0.4f, 0, z0), new(-hw, 0, z0), new(-hw, h, z0), new(-hw + 0.4f, h, z0));
                m.Quad(c.Wall, c.Tint, new(hw, 0, z0), new(hw - 0.4f, 0, z0), new(hw - 0.4f, h, z0), new(hw, h, z0));
                float flat = hw - 0.07f, k = 1 / MathF.Cos(MathF.PI / 8), ze = z0 - 0.2f + (flat * k - flat) + 0.9f;
                m.Lathe(c.Wall, c.Tint, 0, ze, 8, [new(flat * k, 0), new(flat * k, h)], false, 0.5f);
                m.Lathe(c.Roof.Material, c.Roof.Tint, 0, ze, 8, m.Far ? [new(flat * k, h), new(0.05f, h + rise)] : [new((flat - 0.2f) * k, h - 0.05f), new((flat + 0.35f) * k, h - 0.04f), new((flat + 0.35f) * k, h + 0.06f), new(0.05f, h + rise)], false, 0.5f);
                foreach (int i in (ReadOnlySpan<int>)[3, 4, 5])
                {
                    Facade f = SlavicFacet(0, 0, ze, flat, MathF.Tau * i / 8);
                    m.Anchor("window", f.At(0, 1.5f + h * 0.28f, 0.1f), f.Out);
                    if (m.Far) continue;
                    Vector2[] pane = SlavicLegs(SlavicCurve(SlavicArch.Pointed, 0.9f, 0.75f, m.Pick(3, 1, 1)), 0, 0.8f + h * 0.56f, 1.5f);
                    var corners = new Vector3[pane.Length];
                    for (int j = 0; j < corners.Length; j++) corners[j] = f.At(pane[j], 0.03f);
                    m.Poly(KitMaterial.Glass, White, corners);
                    SlavicMould(m, f, pane, 0.17f, 0.1f, c.TrimWork, c.Trim, 0, 1);
                }
                // A slim turret for the bell astride the ridge.
                float zt = 1.2f, foot = h + rise - 0.7f;
                m.Lathe(c.Dome.Material, c.Dome.Tint, 0, zt, m.Pick(6, 6, 4), m.Far ? [new(0.45f, foot), new(0.45f, foot + 2), new(0, foot + 5)] : [new(0.5f, foot), new(0.45f, foot + 2.0f), new(0.66f, foot + 1.95f), new(0.3f, foot + 2.9f), new(0.03f, foot + 5)], false);
                if (m.Near) for (int i = 0; i < 6; i++) { Facade f = SlavicFacet(0, foot, zt, 0.42f, MathF.Tau * (i + 0.5f) / 6); m.Quad(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), f.At(-0.12f, 1.1f, 0.02f), f.At(0.12f, 1.1f, 0.02f), f.At(0.12f, 1.75f, 0.02f), f.At(-0.12f, 1.75f, 0.02f)); }
                SlavicCross(m, 0, foot + 4.9f, zt, 0.9f);
                break;
            }
        }
        m.Mesh.Footprint = new(3.5f, 6);
        return m.Mesh;
    }

    /// <summary>A small porch of stone before a chapel: walls with a keeled doorway under a barrel.</summary>
    private static void SlavicVestibule(Mason m, float z, float hw, float deep, float h, in SlavicCoat c)
    {
        float front = z + deep, w = 2 * hw;
        var door = new Opening(0, 0, 1.35f, 2.45f, Head.Round, Fill.Door) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.45f, Tint = Rgb(0.82f, 0.5f, 0.36f), Landmark = true };
        for (int s = 0; s < 4; s++)
        {
            if (s == 2) continue;
            Facade f = Facade.Around(s, -hw, hw, z, front);
            m.Wall(f, s == 0 ? w : deep, h, s == 0 ? [door] : [], c.Wall, c.Tint, false);
            SlavicCourse(m, f, (s == 0 ? w : deep) / 2, h - 0.25f, 0.25f, 0.16f, c, s == 0);
        }
        var g = new Facade(new(0, 0, front), Vector3.UnitX);
        if (!m.Far) SlavicMould(m, g, SlavicLegs(SlavicCurve(SlavicArch.Keel, 1.95f, 1.35f, m.Pick(5, 3, 1)), 0, door.Spring, 0), 0.2f, 0.2f, c.TrimWork, c.Trim);
        Vector2[] curve = SlavicCurve(SlavicArch.Keel, w, hw * 1.15f, m.Pick(5, 3, 2));
        SlavicVault(m, curve, h, z, front, m.Far ? 0 : 0.26f, 0, m.Far ? 0.001f : 0.1f, c.Roof, c.TrimWork, c.Trim, true, true, false, true);
        SlavicField(m, g, 0, h, curve, c.Wall, c.Tint);
        SlavicIconPanel(m, g, h + 0.12f, 0.8f, c);
        if (m.Near) m.Box(KitMaterial.Ashlar, White, new(-1.1f, 0, front), new(1.1f, 0.16f, front + 0.6f), Sides.Bottom | Sides.Back);
    }

    /// <summary>A small icon in a gable, gold with a dark figure.</summary>
    private static void SlavicIconPanel(Mason m, in Facade f, float y, float w, in SlavicCoat c)
    {
        if (m.Far) return;
        float h = w * 1.2f;
        m.Quad(KitMaterial.Plaster, SlavicGoldTint, f.At(-w / 2, y, 0.02f), f.At(w / 2, y, 0.02f), f.At(w / 2, y + h, 0.02f), f.At(-w / 2, y + h, 0.02f));
        if (!m.Near) return;
        m.Quad(KitMaterial.Plaster, Rgb(0.45f, 0.12f, 0.12f), f.At(-w * 0.26f, y, 0.035f), f.At(w * 0.26f, y, 0.035f), f.At(w * 0.16f, y + h * 0.56f, 0.035f), f.At(-w * 0.16f, y + h * 0.56f, 0.035f));
        m.Quad(KitMaterial.Plaster, Rgb(0.95f, 0.88f, 0.62f), f.At(-w * 0.13f, y + h * 0.60f, 0.04f), f.At(0, y + h * 0.50f, 0.04f), f.At(w * 0.13f, y + h * 0.60f, 0.04f), f.At(0, y + h * 0.80f, 0.04f));
        _ = c;
    }
}
