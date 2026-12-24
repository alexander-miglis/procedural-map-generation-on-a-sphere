// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The great buildings of the Norse: stave churches, the king's hall, the hall of the thing.
public static partial class Architecture
{
    /// <summary>
    /// One arm of a stave church, centred on the local origin with its ridge along z: an open gallery round
    /// the foot, a lower roof over the aisles, and the tall middle under a steep gable. Each tier leans on
    /// the next.
    /// </summary>
    /// <param name="hx">Half the width of the middle; <paramref name="hz"/> half its length.</param>
    /// <param name="low">Height of the gallery, then of the aisle walls, then of the walls of the middle.</param>
    /// <param name="blind">Sides of the gallery that another arm covers.</param>
    /// <param name="lights">Windows along each long side.</param>
    /// <param name="size">Of its arches, windows and posts, next to those of a cathedral.</param>
    /// <returns>Height of the ridge.</returns>
    private static float NorseTiers(Mason m, float hx, float hz, float aisle, float gallery, float low, float mid, float high, float rise,
                                    NorseLook c, Sides blind, int lights, float beast, float size = 1)
    {
        float ax = hx + aisle, az = hz + aisle, gx = ax + gallery, gz = az + gallery;
        float first = low + gallery * 0.85f, second = mid + aisle * 1.2f;
        Sides Of(int s) => s switch { 0 => Sides.Front, 1 => Sides.Right, 2 => Sides.Back, _ => Sides.Left };
        for (int s = 0; s < 4; s++)
        {
            bool hidden = blind.HasFlag(Of(s)), end = s % 2 == 0;
            Facade g = Facade.Around(s, -gx, gx, -gz, gz);
            float wide = 2 * (end ? gx : gz);
            if (hidden)
            {
                m.Wall(g, wide, low, [], KitMaterial.Planks, c.Board);
                // It can be seen from within, down the length of the walk.
                if (m.Near) m.Wall(new Facade(g.Origin - g.Out * 0.16f, -g.Right), wide, low, [], KitMaterial.Planks, Times(c.Board, 0.8f));
            }
            else NorseArcade(m, g, wide, low, 3.0f, low * 0.28f, c);

            // Behind the gallery the aisle wall goes down to its sill; from farther off only its top shows.
            float foot = m.Near ? 0.02f : first - 0.4f;
            Facade a = Facade.Around(s, -ax, ax, -az, az, foot);
            float along = 2 * (end ? ax : az), room = mid - first;
            m.Wall(a, along, mid - foot, [], KitMaterial.Planks, c.Board);
            int small = hidden || (size < 1 && s == 2) ? 0 : end ? size < 1 ? 2 : 3 : lights;
            for (int i = 0; i < small; i++) NorseEyelet(m, a, along * ((i + 0.5f) / small - 0.5f), first - foot + room * 0.2f, 0.75f * size, room * 0.55f, c.Trim);

            Facade n = Facade.Around(s, -hx, hx, -hz, hz, second - 0.4f);
            float up = high - second + 0.4f, reach = 2 * (end ? hx : hz), tall = Math.Min(3.2f, (high - second) * 0.62f), broad = 1.15f * size;
            if (!end)
            {
                m.Wall(n, reach, up, Row(lights, reach, NorseLight(0, 0.4f + (high - second) * 0.2f, broad, tall, c.Trim)), KitMaterial.Planks, c.Board);
                continue;
            }
            List<Opening> holes = hidden || (size < 1 && s == 2) ? [] :
            [
                NorseLight(-hx * 0.42f, 0.4f + (high - second) * 0.2f, broad, tall, c.Trim), NorseLight(hx * 0.42f, 0.4f + (high - second) * 0.2f, broad, tall, c.Trim),
                NorseLight(0, up + rise * 0.12f, 1.2f * size, 2.0f * size, c.Trim) with { Landmark = true }
            ];
            m.Gable(n, reach, up, rise, holes, KitMaterial.Planks, c.Board);
            if (m.Near && !hidden) NorseGable(m, n, hx, up, rise, c);
        }
        NorseSkirt(m, gx, gz, low, ax, az, first, 0.55f * size, c.Shingle, c.Post);
        NorseSkirt(m, ax, az, mid, hx, hz, second, 0.55f * size, c.Shingle, c.Post);
        if (size < 1 ? m.Near : !m.Far)
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    if (!blind.HasFlag(sz > 0 ? Sides.Front : Sides.Back))
                    {
                        // The staves at the corners are whole pines.
                        m.Lathe(KitMaterial.Timber, c.Post, sx * hx, sz * hz, m.Pick(size < 1 ? 6 : 8, 5, 4), [new(0.34f * size, second - 0.5f), new(0.30f * size, high + 0.1f)]);
                        m.Lathe(KitMaterial.Timber, c.Post, sx * ax, sz * az, m.Pick(size < 1 ? 6 : 8, 5, 4), [new(0.32f * size, first - 0.5f), new(0.28f * size, mid)]);
                        m.Lathe(KitMaterial.Timber, c.Post, sx * gx, sz * gz, m.Pick(size < 1 ? 6 : 8, 5, 4), [new(0.28f * size, 0), new(0.25f * size, low)]);
                    }
        float slope = rise / hx, peak = high + rise + 0.2f * MathF.Sqrt(1 + slope * slope);
        m.Roof(new RoofPlan(2 * hx, -hz, hz, high, rise)
        {
            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, UnderTint = Times(c.Board, 0.6f), Thick = 0.2f, Eave = 0.75f * size, VergeFront = 0.8f * size, VergeBack = 0.8f * size,
            Along = 1, Up = 2, GableMaterial = KitMaterial.Planks, GableTint = c.Board
        });
        NorseCrest(m, peak + 0.03f, -hz - 0.5f * size, hz + 0.5f * size, 1.4f * size, c.Post);
        foreach (int e in (ReadOnlySpan<int>)[1, -1])
        {
            if (blind.HasFlag(e > 0 ? Sides.Front : Sides.Back)) continue;
            using (m.At(0, peak - 0.1f, e * (hz + 0.7f * size), e > 0 ? 0 : MathF.PI)) NorseDragon(m, beast, c.Trim);
        }
        return peak;
    }

    /// <summary>
    /// A carved doorway in a gabled housing of its own that stands out from a gallery. The gallery's wall is
    /// z = 0 of the local frame.
    /// </summary>
    private static void NorsePortal(Mason m, float width, float h, float rise, float deep, NorseLook c, float beast)
    {
        float hw = width / 2, back = 0.42f * h, dw = width * 0.40f, dh = Math.Min(h * 0.80f, dw * 2.1f);
        var f = new Facade(new(0, 0, deep), Vector3.UnitX);
        m.Gable(f, width, h, rise, [NorseDoor(0, dw, dh, c), NorseLight(0, h + rise * 0.1f, 0.7f, Math.Min(1.4f, rise * 0.36f), c.Trim)], KitMaterial.Planks, c.Board);
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hw, hw, -back, deep), deep + back, h, [], KitMaterial.Planks, c.Board);
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Lathe(KitMaterial.Timber, c.Trim, s * hw, deep, m.Pick(8, 5, 4), [new(0.24f, 0), new(0.2f, h)]);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s * (dw / 2 + 0.34f + (hw - dw / 2 - 0.34f) * 0.46f);
            if (width > 5) NorseKnot(m, f, x, 0.3f, x, h * 0.96f, Math.Min(0.22f, (hw - dw / 2 - 0.34f) * 0.3f), c.Trim);
            m.Anchor("torch", new(s * hw * 0.72f, dh * 0.8f, deep + 0.35f), Vector3.UnitZ);
        }
        if (m.Near) m.Bar(f, c.Post, -hw, h, hw, h, 0.24f, 0.1f, true);
        m.Roof(new RoofPlan(width, -back, deep, h, rise)
        {
            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.14f, Eave = 0.35f, VergeFront = 0.45f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board
        });
        if (beast > 0) using (m.At(0, h + rise + 0.15f, deep + 0.35f)) NorseDragon(m, beast, c.Trim);
        if (m.Near) m.Block(KitMaterial.Ashlar, c.Dressed, 0, 0, deep + 0.4f, dw + 1.2f, 0.16f, 0.8f);
    }

    /// <summary>A blind gable standing on the edge of a roof, its face at z = 0 of the local frame and its ridge running back.</summary>
    private static void NorseGablet(Mason m, float width, float h, float rise, float deep, NorseLook c, float beast)
    {
        m.Gable(new Facade(new(0, -0.4f, 0.12f), Vector3.UnitX), width, h + 0.4f, rise, [], KitMaterial.Planks, c.Board);
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -width / 2, width / 2, -deep, 0.12f, -0.4f), deep + 0.12f, h + 0.4f, [], KitMaterial.Planks, c.Board);
        m.Roof(new RoofPlan(width, -deep, 0.12f, h, rise)
        {
            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.12f, Eave = 0.25f, VergeFront = 0.35f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board
        });
        if (beast > 0) using (m.At(0, h + rise + 0.12f, 0.35f)) NorseDragon(m, beast, c.Trim);
    }

    /// <summary>
    /// A stone church tower in the round-arched manner that came north with the bishops: flat strips up the
    /// corners, pairs of arches for the bells, a shingled pyramid on top.
    /// </summary>
    private static void NorseStoneTower(Mason m, float half, float top, float spire, NorseLook c, bool door, bool gablets)
    {
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, -half, half);
            var holes = new List<Opening>();
            Opening Arch(float x, float y, float w, float h) => new(x, y, w, h, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.2f, Depth = 0.4f, Uprights = 0, Levels = 1 };
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                holes.Add(Arch(t * half * 0.36f, top - 5.2f, half * 0.42f, 3.4f) with { Fill = Fill.Boards, Tint = Rgb(0.4f, 0.36f, 0.33f), Landmark = true });
            if (s != 2)
            {
                holes.Add(Arch(0, top * 0.56f, 1.0f, 2.4f));
                if (s == 0 && door) holes.Add(new Opening(0, 0, half * 0.55f, half * 0.95f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.6f, Depth = 0.9f, Tint = Times(c.Trim, 0.8f), Landmark = true });
                else if (s == 0 || door) holes.Add(Arch(0, top * 0.2f, 0.8f, 1.9f));
            }
            m.Wall(f, 2 * half, top, holes, KitMaterial.Ashlar, c.Stone);
            if (m.Far) continue;
            foreach (float y in (ReadOnlySpan<float>)[top * 0.38f, top - 6.3f, top - 0.6f])
                m.Slab(f, KitMaterial.Ashlar, c.Dressed, -half - (s % 2 == 0 ? 0.16f : 0.002f), half + (s % 2 == 0 ? 0.16f : 0.002f), y, y + 0.3f, 0.16f);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                m.Slab(f, KitMaterial.Ashlar, c.Dressed, t > 0 ? half - 0.8f : -half - (s % 2 == 0 ? 0.12f : 0), t > 0 ? half + (s % 2 == 0 ? 0.12f : 0) : -half + 0.8f, 0, top - 0.62f, 0.12f);
            if (!m.Near || s == 2 || half < 5) continue;
            // The little blind arches under each string course, as at Lund.
            int teeth = (int)(2 * half / 1.3f);
            for (int i = 1; i < teeth - 1; i++)
            {
                float x = -half + 2 * half * (i + 0.5f) / teeth;
                m.Slab(f, KitMaterial.Ashlar, c.Dressed, x - 0.2f, x + 0.2f, top - 1.05f, top - 0.6f, 0.1f);
            }
        }
        m.Hip(KitMaterial.Slate, c.Shingle, 2 * half, 2 * half, top, spire, 0.55f, 0.16f, m.Near ? spire * 0.06f : 0);
        if (gablets && !m.Far)
            for (int s = 0; s < 4; s++)
                using (m.At(0, 0, 0, QuarterTurn * s))
                {
                    float w = half * 1.1f, r = w * 0.8f, z = half + 0.2f;
                    m.Gable(new Facade(new(0, top - 0.3f, z), Vector3.UnitX), w, 0.5f, r, [], KitMaterial.Planks, c.Board);
                    m.Roof(new RoofPlan(w, z - half * 0.75f, z, top + 0.2f, r) { Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.1f, Eave = 0.2f, VergeFront = 0.25f, VergeBack = 0, Along = 1, Up = 1 });
                    using (m.At(0, top + r + 0.35f, z + 0.15f)) NorseDragon(m, half * 0.3f, c.Trim);
                }
        NorseVane(m, top + spire, half * 0.4f, c);
    }

    /// <summary>
    /// The cathedral of a Norse realm: a stave church grown royal. Nave, transepts and choir each rise in
    /// three tiers of shingled roofs, with towers in one of four groupings: timber turrets beside the west
    /// front, one great stone tower, three towers in a row along the ridge as at Heddal, or twin stone towers
    /// as at Lund. The west front faces +z.
    /// </summary>
    private static KitMesh NorseCathedral(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse cathedral", seed, lod);
        NorseLook c = NorseLook.Of(seed + (seed >> 2), rng);
        int plan = seed & 3;
        float hx = Draw(rng, 5.8f, 6.8f), slope = Draw(rng, 1.65f, 1.9f), high = Draw(rng, 16.2f, 18.0f), tall = Draw(rng, 0.94f, 1.08f);
        const float zNave = 15.5f, zCross = -10, zChoir = -24;
        float ridge, cross;

        using (m.At(0, 0, zNave)) ridge = NorseTiers(m, hx, 16.5f, 3.2f, 2.8f, 3.6f, 8.9f, high, hx * slope, c, Sides.Back, 5, 2.6f);
        using (m.At(0, 0, zCross, QuarterTurn)) cross = NorseTiers(m, 5.0f, hx + 2.3f, 2.4f, 2.2f, 3.45f, 8.7f, high - 0.9f, 5.0f * slope, c, Sides.Right | Sides.Left, 2, 2.3f);
        using (m.At(0, 0, zChoir)) NorseTiers(m, 4.4f, 8.0f, 2.4f, 2.3f, 3.3f, 7.9f, high - 3.4f, 4.4f * slope, c, Sides.Front | Sides.Back, 3, 1.9f);

        // The round end of the choir, a turret of its own on top.
        {
            int sides = m.Pick(16, 10, 6);
            float z = zChoir - 9.6f, r = 4.3f, ring = 6.6f, wall = 9.0f;
            using var _ = m.At(0, 0, z);
            if (m.Far)
            {
                m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(ring, 0), new(ring, 3.0f)], false);
                m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, [new(ring, 3.0f), new(r, 5.6f)], false);
                m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(r, 5.6f), new(r, wall)], false);
                m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, [new(r, wall), new(2.1f, wall + 3.6f), new(2.3f, wall + 5.8f), new(0.04f, wall + 13.5f)], false);
            }
            else Round();
            void Round()
            {
            m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(ring, 0), new(ring, 3.2f)], false);
            m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, [new(ring - 0.3f, 2.95f), new(ring + 0.5f, 2.95f), new(ring + 0.5f, 3.15f), new(r - 0.1f, 5.6f)], false);
            m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(r, 5.2f), new(r, wall)], false);
            m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, [new(r - 0.3f, wall - 0.25f), new(r + 0.5f, wall - 0.25f), new(r + 0.5f, wall - 0.05f), new(2.0f, wall + 3.6f)], false);
            m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(2.1f, wall + 3.2f), new(2.1f, wall + 5.8f)], false);
            m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, [new(1.8f, wall + 5.6f), new(2.6f, wall + 5.6f), new(2.6f, wall + 5.8f), new(1.2f, wall + 8.4f), new(0.04f, wall + 13.5f)], false);
            }
            NorseVane(m, wall + 13.4f, 1.3f, c);
            for (int i = 0; i < 5; i++)
            {
                float a = MathF.PI + (i - 2) * 0.62f;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                m.Anchor("window", way * (r + 0.15f) + Vector3.UnitY * 7.2f, way);
                if (m.Far) continue;
                var f = new Facade(way * (r * MathF.Cos(MathF.PI / sides) - 0.05f), new(way.Z, 0, -way.X));
                float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.14f;
                m.Slab(f, KitMaterial.Timber, c.Trim, -0.5f, 0.5f, 6.0f, 8.4f, proud, Vector3.UnitY, -0.2f);
                m.Quad(KitMaterial.Glass, White, f.At(-0.34f, 6.15f, proud + 0.015f), f.At(0.34f, 6.15f, proud + 0.015f), f.At(0.34f, 8.25f, proud + 0.015f), f.At(-0.34f, 8.25f, proud + 0.015f));
            }
        }

        // Porches to north and south at the ends of the transepts, and gables along the nave to break its long eaves.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            using (m.At(s * (hx + 6.9f), 0, zCross, s * QuarterTurn)) NorsePortal(m, 4.6f, 5.4f, 4.4f, 2.6f, c, 1.3f);
            using (m.At(s * (hx + 6), 0, zNave + 3.5f, s * QuarterTurn)) NorsePortal(m, 3.8f, 4.6f, 3.6f, 1.2f, c, 1.1f);
            if (m.Far) continue;
            foreach (float z in (ReadOnlySpan<float>)[zNave - 2.0f, zNave + 9.0f])
                using (m.At(s * (hx + 3.2f), 8.75f, z, s * QuarterTurn)) NorseGablet(m, 3.6f, 0.4f, 3.4f, 3.0f, c, 1.0f);
        }

        float front = zNave + 22.5f, top = Math.Max(ridge, cross);
        switch (plan)
        {
            case 0:
            {
                // One great tower over the crossing, two slim ones where the west gallery turns.
                using (m.At(0, 0, zCross)) NorseTurret(m, top - 13, top + 0.2f, [new(4.7f, top + 6.5f * tall), new(3.4f, top + 12.0f * tall), new(2.2f, top + 16.4f * tall)], 11 * tall, 1, c, 1.3f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (m.At(s * (hx + 3.35f), 0, front - 3.4f)) NorseTurret(m, 0, 6.4f, [new(2.9f, 14.5f), new(2.1f, 19.5f)], 8.5f, 1, c, 0.9f);
                using (m.At(0, 0, front - 0.1f)) NorsePortal(m, 7.0f, 7.6f, 6.4f, 3.2f, c, 1.9f);
                break;
            }
            case 1:
            {
                // A stone tower before the west front, begun by a bishop who had seen Lund.
                using (m.At(0, 0, front - 2.7f)) NorseStoneTower(m, 5.9f, top + 3.5f, 15 * tall, c, true, true);
                using (m.At(0, 0, zCross)) NorseTurret(m, top - 11, top + 0.2f, [new(3.0f, top + 4.6f), new(1.9f, top + 8.4f)], 8.5f, 1, c, 1.0f);
                break;
            }
            case 2:
            {
                // Three towers along the ridge, the middle one the highest.
                using (m.At(0, 0, zCross)) NorseTurret(m, top - 13.5f, top + 0.2f, [new(4.9f, top + 6.0f * tall), new(3.9f, top + 11.0f * tall), new(2.8f, top + 15.4f * tall), new(1.8f, top + 19.0f * tall)], 9 * tall, 1, c, 1.2f);
                using (m.At(0, 0, zNave + 10.5f)) NorseTurret(m, ridge - 6, ridge + 0.2f, [new(2.9f, ridge + 4.6f), new(1.9f, ridge + 8.2f)], 7.5f, 0, c, 1.0f);
                using (m.At(0, 0, zChoir - 3)) NorseTurret(m, ridge - 11, ridge - 5.2f, [new(2.3f, ridge - 1.2f), new(1.5f, ridge + 1.8f)], 6.0f, 1, c, 0.8f);
                using (m.At(0, 0, front - 0.1f)) NorsePortal(m, 7.6f, 8.0f, 7.0f, 3.2f, c, 2.0f);
                break;
            }
            default:
            {
                // Twin stone towers, and the timber church between and behind them.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (m.At(s * (hx + 3.4f), 0, front - 2.2f)) NorseStoneTower(m, 3.9f, top - 1.5f, 10.5f * tall, c, false, false);
                using (m.At(0, 0, front - 0.1f)) NorsePortal(m, 8.4f, 9.0f, 7.4f, 2.6f, c, 1.9f);
                using (m.At(0, 0, zCross)) NorseTurret(m, top - 12.5f, top + 0.2f, [new(4.0f, top + 5.6f * tall), new(2.8f, top + 10.4f * tall)], 11 * tall, 1, c, 1.3f);
                break;
            }
        }
        m.Mesh.Footprint = new(17, 42.5f);
        return m.Mesh;
    }

    /// <summary>
    /// A block of two floors, its ridge along local z: a stone foot, and over it a timber floor that stands
    /// out on the ends of its joists under one great roof.
    /// </summary>
    /// <returns>Height of the ridge.</returns>
    private static float NorseLoft(Mason m, float hw, float hl, float ground, float over, float h, float rise, float hump, NorseWall kind, NorseLook c,
                                   Func<int, IReadOnlyList<Opening>> below, Func<int, IReadOnlyList<Opening>> above, float beast, uint turf = 0, bool crest = false)
    {
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hl, hl);
            m.Wall(f, 2 * (s % 2 == 0 ? hw : hl), ground, below(s), KitMaterial.Rubble, c.Stone);
        }
        if (over > 0.05f)
        {
            float x = hw + over, z = hl + over;
            m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-x, ground, -z), new(x, ground, -z), new(x, ground, z), new(-x, ground, z), Vector3.UnitZ);
            if (m.Near)
                for (int s = 0; s < 4; s++)
                {
                    // Joist ends in a row, like the teeth of a comb.
                    Facade f = Facade.Around(s, -hw, hw, -hl, hl);
                    float wide = 2 * (s % 2 == 0 ? hw : hl);
                    int n = (int)(wide / (wide > 26 ? 2.4f : 1.5f));
                    for (int i = 0; i < n; i++)
                    {
                        float at = -wide / 2 + wide * (i + 0.5f) / n;
                        m.Quad(KitMaterial.Timber, c.Post, f.At(at - 0.11f, ground - 0.24f, over - 0.02f), f.At(at + 0.11f, ground - 0.24f, over - 0.02f), f.At(at + 0.11f, ground, over - 0.02f), f.At(at - 0.11f, ground, over - 0.02f));
                        m.Quad(KitMaterial.Timber, c.Post, f.At(at - 0.11f, ground - 0.5f), f.At(at + 0.11f, ground - 0.5f), f.At(at + 0.11f, ground - 0.24f, over - 0.02f), f.At(at - 0.11f, ground - 0.24f, over - 0.02f));
                        m.Poly(KitMaterial.Timber, c.Post, [f.At(at + 0.11f, ground - 0.5f), f.At(at + 0.11f, ground), f.At(at + 0.11f, ground, over - 0.02f), f.At(at + 0.11f, ground - 0.24f, over - 0.02f)]);
                        m.Poly(KitMaterial.Timber, c.Post, [f.At(at - 0.11f, ground), f.At(at - 0.11f, ground - 0.5f), f.At(at - 0.11f, ground - 0.24f, over - 0.02f), f.At(at - 0.11f, ground, over - 0.02f)]);
                    }
                }
        }
        return NorseHall(m, hw + over, hl + over, ground, h, rise, hump, kind, c, above, beast, turf, 0.7f, 0.65f, crest);
    }

    /// <summary>A window for a log or board wall, sized to sit between the courses.</summary>
    private static Opening NorsePane(float x, float y, float w, float h, NorseLook c, uint shutters = 0) => new(x, y, w, h)
    {
        FrameTint = c.Trim, Frame = 0.13f, Depth = 0.13f, Uprights = w > 1.1f ? 2 : 1, Levels = 1, Shutters = shutters
    };

    private static Opening NorseSlit(float x, float y, float w, float h, NorseLook c) => new(x, y, w, h, Head.Round)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.18f, Depth = 0.34f, Uprights = 0, Levels = 1
    };

    /// <summary>
    /// The hall where the thing meets: a stone ground floor, a log or board floor standing out over it, a
    /// great shingled roof with beasts on its gables, and a bell turret to call the free men together. It
    /// comes as a long house with the turret astride the ridge, as a gabled hall with a tower at its corner,
    /// or with two gabled wings.
    /// </summary>
    private static KitMesh NorseTownHall(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse town hall", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3, rng);
        int plan = (int)((uint)seed % 3);
        NorseWall upper = Chance(rng, 0.6f) ? NorseWall.Logs : NorseWall.Boards;
        float ground = Draw(rng, 3.9f, 4.4f), h = Draw(rng, 3.3f, 3.7f), pitch = Draw(rng, 1.15f, 1.35f);
        float hump = Chance(rng, 0.5f) ? Draw(rng, 0.7f, 1.2f) : 0;
        Opening door = new(0, 0, 2.3f, 3.2f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.45f, Depth = 0.6f, Tint = Times(c.Trim, 0.8f), Landmark = true };
        Opening slit = NorseSlit(0, 1.35f, 0.9f, 1.7f, c), pane = NorsePane(0, 1.1f, 1.35f, 1.35f, c);
        const float over = 0.65f;

        if (plan == 1)
        {
            // Gable to the square, a lower wing beside it, and a tower with a stone foot in the corner.
            float side = Chance(rng, 0.5f) ? 1 : -1, hw = 6.6f, hl = 8.1f, x = -side * 6.2f, ridge;
            using (m.At(x, 0, -0.5f))
                ridge = NorseLoft(m, hw, hl, ground, over, h, (hw + over) * pitch, hump, upper, c,
                    s => s switch { 0 => [door, slit with { X = -4.4f }, slit with { X = 4.4f }], 2 => Row(2, 2 * hw, slit), _ => Row(4, 2 * hl, slit) },
                    s => s % 2 == 0 ? [.. Row(4, 2 * hw, pane), pane with { X = -1.3f, Y = h + 0.9f }, pane with { X = 1.3f, Y = h + 0.9f }] : Row(4, 2 * hl, pane), 2.0f, crest: true);
            float ww = 5.2f, wl = 6.6f;
            using (m.At(side * 6.3f, 0, -2.9f, QuarterTurn))
                NorseLoft(m, ww, wl, ground - 0.1f, over, h - 0.25f, (ww + over) * pitch, 0, upper, c,
                    s => s == 3 ? [slit with { X = -3 }, door with { X = 0.4f, W = 1.5f, H = 2.5f, Frame = 0.3f, Landmark = false }] : s == 1 ? Row(2, 2 * wl, slit) : Row(2, 2 * ww, slit),
                    s => s % 2 == 1 ? Row(4, 2 * wl, pane) : Row(3, 2 * ww, pane), 1.5f);
            float tx = side * 10.0f, tz = 6.1f, half = 3.1f, up = ground + h + 4.2f;
            using (m.At(tx, 0, tz))
            {
                for (int s = 0; s < 4; s++)
                    m.Wall(Facade.Around(s, -half, half, -half, half), 2 * half, up, s == 0 ? [slit with { Y = 2.2f }, slit with { Y = 7.4f }] : s == 2 ? [] : [slit with { Y = 5.4f }], KitMaterial.Rubble, c.Stone);
                m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-half - 0.5f, up - 0.1f, -half - 0.5f), new(half + 0.5f, up - 0.1f, -half - 0.5f), new(half + 0.5f, up - 0.1f, half + 0.5f), new(-half - 0.5f, up - 0.1f, half + 0.5f));
                NorseTurret(m, up - 0.1f, up - 0.1f, [new(half + 0.5f, up + 5.6f), new(half * 0.62f, up + 9.6f)], 7.5f, 0, c, 0.9f);
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(x + s * 2.1f, 2.6f, 7.9f), Vector3.UnitZ);
            if (m.Near) m.Block(KitMaterial.Ashlar, c.Dressed, x, 0, 8.2f, 4.2f, 0.18f, 1.4f);
            NorseLouvreAt(x, ridge, hump, -0.5f);
        }
        else
        {
            // The long house. In the third plan two gabled wings step forward at its ends.
            bool wings = plan == 2;
            if (wings) upper = NorseWall.Boards;
            float hw = wings ? 6.0f : 7.2f, hl = wings ? 7.86f : 12.6f, z = -1.6f, ridge;
            bool arcade = Chance(rng, 0.6f);
            using (m.At(0, 0, z, QuarterTurn))
                ridge = NorseLoft(m, hw, hl, ground, over, h, (hw + over) * pitch, hump, upper, c,
                    s => s switch { 3 => wings ? [door] : [door, .. Row(6, 2 * hl, slit).Where((_, i) => i is not (2 or 3))], 1 => Row(wings ? 4 : 6, 2 * hl, slit), _ => wings ? [] : Row(3, 2 * hw, slit) },
                    s => wings && s % 2 == 0 ? [] : s switch { 1 => Row(wings ? 5 : 7, 2 * hl, pane), 3 => wings ? Row(4, 2 * hl, pane).Where((_, i) => i is 0 or 3).ToList() : Row(8, 2 * hl, pane).Where((_, i) => i is not (3 or 4)).ToList(), _ => [.. Row(3, 2 * hw, pane), pane with { Y = h + 1.2f }] }, wings ? 0 : 2.1f, crest: true);
            if (wings)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (m.At(s * 9.1f, 0, 0))
                    {
                        // Of the side towards the yard only the first bay stands free of the long house.
                        int inner = s > 0 ? 3 : 1;
                        float bay = (s > 0 ? 1 : -1) * 6.4f;
                        NorseLoft(m, 3.9f, 8.6f, ground + 0.1f, over - 0.1f, h + 0.3f, (3.9f + over) * (pitch + 0.25f), 0, NorseWall.Logs, c,
                            k => k switch { 0 => [slit with { W = 1.2f, H = 2.0f }], 2 => [slit], _ => k == inner ? [slit with { X = bay }] : Row(2, 17, slit) },
                            k => k % 2 == 0 ? [.. Row(2, 7.8f, pane), pane with { Y = h + 1.3f, W = 1.0f }] : k == inner ? [pane with { X = bay }] : Row(3, 17, pane), 1.8f);
                    }
            // The porch goes up through both floors: judgments are read from its balcony.
            float face = z + hw + over;
            using (m.At(0, 0, face))
            {
                float deep = wings ? 2.6f : 2.9f, wide = 6.4f, floor = ground + 0.1f;
                NorsePorch(m, wide, deep, ground + h + 0.6f, wide / 2 * (pitch + 0.45f), c, 1.7f);
                if (!m.Far)
                {
                    float x = wide / 2 - 0.35f;
                    m.Box(KitMaterial.Planks, c.Post, new(-x, floor - 0.25f, -0.05f), new(x, floor, deep - 0.25f), Sides.Back, Vector3.UnitX);
                    m.Box(KitMaterial.Planks, c.Board, new(-x, floor, deep - 0.36f), new(x, floor + 1.0f, deep - 0.26f), Sides.None);
                    if (m.Near)
                    {
                        NorseKnot(m, new Facade(new(0, floor, deep - 0.26f), Vector3.UnitX), -x + 0.3f, 0.5f, x - 0.3f, 0.5f, 0.17f, c.Trim);
                        m.Beam(KitMaterial.Timber, c.Trim, new(-x, floor + 1.04f, deep - 0.31f), new(x, floor + 1.04f, deep - 0.31f), 0.2f, 0.1f);
                        for (int i = 0; i < 3; i++) m.Block(KitMaterial.Ashlar, c.Dressed, 0, 0, -over + 0.5f + i * 0.02f, 4.7f - i * 0.55f, 0.16f * (i + 1), 1.9f - i * 0.45f);
                    }
                }
                m.Anchor("door", new(0, floor, 0.02f), Vector3.UnitZ);
            }
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 2.0f, 2.7f, z + hw + 0.3f), Vector3.UnitZ);
            float half = Draw(rng, 2.5f, 2.9f), at = wings ? 0 : Choose(rng, [0, 0, 1]) * (Chance(rng, 0.5f) ? 5.5f : -5.5f);
            float crown = ridge + hump;
            using (m.At(at, 0, z)) NorseTurret(m, ridge - 4.5f, crown + 0.4f, [new(half, crown + 5.4f), new(half * 0.66f, crown + 8.8f)], Draw(rng, 6.5f, 8.5f), 0, c, 0.9f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                if (!wings && MathF.Abs(at) < 1) using (m.At(s * hl * 0.55f, 0, z, QuarterTurn)) NorseLouvre(m, ridge + hump * 0.7f, 0, 1.1f, c);
        }
        m.Mesh.Footprint = new(14, 10);
        return m.Mesh;

        void NorseLouvreAt(float x, float ridge, float hump, float z) { using (m.At(x, 0, z)) NorseLouvre(m, ridge + hump * 0.9f, -2.5f, 1.2f, c); }
    }

    /// <summary>
    /// The king's mead hall. A high-ridged hall with a pillared porch, and lower halls about a yard: guests
    /// on one side, the household on the other. In one plan the great hall turns its gable to the town, in
    /// another it stands on stone walls like the hall of Hakon in Bergen.
    /// </summary>
    private static KitMesh NorsePalace(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse palace", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 1, rng);
        int plan = (int)((uint)seed % 3);
        float pitch = Draw(rng, 1.3f, 1.5f), hump = Draw(rng, 1.4f, 2.2f);
        uint turf = Chance(rng, 0.35f) ? NorseTurf(rng) : 0;
        Opening light = NorseLight(0, 2.4f, 1.0f, 2.3f, c.Trim), pane = NorsePane(0, 1.3f, 1.1f, 1.1f, c);

        // The lower halls down either side of the yard, gables to the street.
        void Wings(float x, float z, float hl)
        {
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                using (m.At(s * x, 0, z))
                {
                    float hw = 4.3f, h = 3.8f;
                    float top = NorseHall(m, hw, hl, 0, h, hw * pitch, 0.7f, NorseWall.Logs, c,
                        k => k switch
                        {
                            0 => [pane with { X = -1.6f }, pane with { X = 1.6f }, pane with { Y = h + 1.0f }],
                            2 => [pane],
                            _ => k == (s > 0 ? 3 : 1) ? [.. Row(4, 2 * hl, pane).Where((_, i) => i != 1), NorseDoor(-2 * hl * 0.125f, 1.4f, 2.4f, c) with { Frame = 0.2f, Landmark = false }] : Row(4, 2 * hl, pane)
                        }, 1.6f, turf);
                    NorseLouvre(m, top + 0.6f, 0, 1.1f, c);
                }
        }

        if (plan == 1)
        {
            // The great hall runs back from the yard, gable first.
            float hw = 7.4f, hl = 10.9f, h = 6.4f, z = -1.6f, top;
            using (m.At(0, 0, z))
            {
                NorseAisle(m, hw, hl, 3.0f, 3.2f, c);
                top = NorseHall(m, hw, hl, 0, h, hw * pitch, hump, NorseWall.Boards, c,
                    s => s % 2 == 1 ? []
                        : [light with { X = -hw * 0.32f, Y = h + 1.0f }, light with { X = hw * 0.32f, Y = h + 1.0f }, light with { Y = h + 3.4f, H = 1.8f }], 3.0f, 0, 0.8f, 1.0f, false);
                foreach (float t in (ReadOnlySpan<float>)[-0.5f, 0, 0.5f]) NorseLouvre(m, top + hump * (1 - t * t), t * hl, 1.7f, c);
            }
            using (m.At(0, 0, z + hl + 2.75f)) NorsePortal(m, 5.4f, 5.4f, 4.4f, 0.9f, c, 0);
            using (m.At(0, 0, z + hl + 1.4f)) NorsePorch(m, 8.4f, 4.7f, 7.0f, 6.2f, c, 2.2f);
            Wings(17.6f, 3.0f, 9.5f);
            // Cross wings tie the side halls to the great one.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                using (m.At(s * 15.5f, 0, -9.8f, QuarterTurn))
                    NorseHall(m, 4.6f, 6.6f, 0, 5.0f, 4.6f * pitch, 0, NorseWall.Boards, c, k => k % 2 == 1 ? Row(3, 13.2f, light with { Y = 1.8f, H = 1.9f }) : [light], 1.8f, turf);
        }
        else
        {
            bool stone = plan == 2;
            float hw = 6.6f, hl = 18.6f, h = stone ? 9.0f : 6.8f, z = -8.4f, top;
            if (stone)
                using (m.At(0, 0, z, QuarterTurn))
                {
                    // Two floors of grey stone with a row of tall lights, and a timber gallery to reach the upper one.
                    Opening tall = NorseSlit(0, 4.8f, 1.3f, 3.2f, c) with { Uprights = 1 }, low = NorseSlit(0, 1.4f, 0.6f, 1.3f, c);
                    top = NorseHall(m, hw, hl, 0, h, hw * pitch, hump * 0.6f, NorseWall.Stone, c,
                        s => s switch
                        {
                            3 => [.. Row(8, 2 * hl, tall), .. Row(8, 2 * hl, low).Where((_, i) => i is not (3 or 4)), NorseSlit(0, 0, 2.4f, 3.6f, c) with { Fill = Fill.Door, Frame = 0.5f, Tint = Times(c.Trim, 0.8f), Landmark = true, Depth = 0.5f }],
                            1 => [.. Row(8, 2 * hl, tall), .. Row(8, 2 * hl, low)],
                            _ => [tall with { X = -2.4f, H = 3.6f }, tall with { X = 2.4f, H = 3.6f }, tall with { Y = h + 1.4f, H = 2.6f }]
                        }, 2.8f, 0, 0.7f, 0.7f);
                }
            else
                using (m.At(0, 0, z, QuarterTurn))
                {
                    NorseAisle(m, hw, hl, 2.4f, 3.3f, c);
                    top = NorseHall(m, hw, hl, 0, h, hw * pitch, hump, NorseWall.Boards, c,
                        s => s % 2 == 1 ? [] : [light with { X = -hw * 0.34f, Y = h + 0.6f }, light with { X = hw * 0.34f, Y = h + 0.6f }, light with { Y = h + 3.0f, H = 1.7f }], 3.0f, turf, 0.9f, 1.0f);
                }
            float bulge = stone ? hump * 0.6f : hump;
            using (m.At(0, 0, z, QuarterTurn))
                foreach (float t in (ReadOnlySpan<float>)[-0.62f, 0, 0.62f]) NorseLouvre(m, top + bulge * (1 - t * t), t * hl, 1.7f, c);
            float face = z + hw + (stone ? 0 : 2.4f);
            using (m.At(0, 0, face))
            {
                if (!stone)
                {
                    // The door stands in a housing of its own that comes forward through the walk.
                    using (m.At(0, 0, -0.4f)) NorsePortal(m, 5.6f, 6.0f, 4.6f, 1.05f, c, 0);
                    using (m.At(0, 0, 0.4f)) NorsePorch(m, 8.6f, 4.2f, 7.6f, 6.6f, c, 2.3f);
                }
                else NorsePorch(m, 7.6f, 4.0f, 6.6f, 5.8f, c, 2.0f);
            }
            Wings(17.9f, 6.6f, 7.8f);
            if (stone)
                // The king's own loft, a tower at the end of the hall.
                using (m.At(-16.2f, 0, z - 0.2f))
                    NorseTurret(m, 0, 4.0f, [new(4.9f, 13.5f), new(4.2f, 20.5f), new(3.1f, 25.5f)], 9, 2, c, 1.2f);
        }

        // A dry stone wall closes the yard, with a gateway between two carved posts.
        {
            float z = plan == 1 ? 13.4f : 14.6f, gate = plan == 1 ? 7.4f : 2.6f, edge = 13.2f, high = 1.5f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float x0 = s > 0 ? gate : -edge, x1 = s > 0 ? edge : -gate;
                m.Box(KitMaterial.Rubble, c.Stone, new(x0, 0, z - 0.35f), new(x1, high, z + 0.35f), Sides.Bottom);
                if (m.Near) m.Box(KitMaterial.Cobble, c.Stone, new(x0 - 0.05f, high, z - 0.42f), new(x1 + 0.05f, high + 0.16f, z + 0.42f), Sides.None);
                m.Block(KitMaterial.Timber, c.Trim, s * (gate - 0.35f), 0, z, 0.55f, 4.4f, 0.55f);
                if (!m.Far) using (m.At(s * (gate - 0.35f), 4.4f, z, s * QuarterTurn)) NorseDragon(m, 1.2f, c.Trim);
                NorseKnot(m, new Facade(new(s * (gate - 0.35f), 0, z + 0.275f), Vector3.UnitX), 0, 0.3f, 0, 4.2f, 0.14f, c.Post);
                m.Anchor("torch", new(s * (gate - 0.35f), 2.6f, z + 0.5f), Vector3.UnitZ);
            }
            if (!m.Far && plan != 1) m.Beam(KitMaterial.Timber, c.Post, new(-gate + 0.35f, 3.7f, z), new(gate - 0.35f, 3.7f, z), 0.3f, 0.4f, false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Flagpole(m, s * (plan == 1 ? 11.6f : 9.5f), 0, z - 1.4f, 9, c.Post);
        }
        m.Mesh.Footprint = new(23, 16);
        return m.Mesh;
    }

    /// <summary>A pillared walk under a lean-to roof all round a hall whose ridge runs along local z.</summary>
    private static void NorseAisle(Mason m, float hw, float hl, float deep, float h, NorseLook c)
    {
        float x = hw + deep, z = hl + deep;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -x, x, -z, z);
            NorseArcade(m, f, 2 * (s % 2 == 0 ? x : z), h, 2.3f, 0.95f, c);
        }
        NorseSkirt(m, x, z, h, hw, hl, h + deep * 0.75f, 0.5f, c.Shingle, c.Post);
    }
}
