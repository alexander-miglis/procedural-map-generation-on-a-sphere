// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the Norse pray and learn: parish stave churches, chapels, a grey stone abbey and a college of timber halls.
public static partial class Architecture
{
    /// <summary>
    /// A lean-to along a wall that is z = 0 of the local frame, <paramref name="deep"/> metres out from it:
    /// an aisle behind a wall of its own, or a covered walk behind an arcade of posts.
    /// </summary>
    /// <param name="half">Half its length along x.</param>
    /// <param name="low">Height of its front; <paramref name="high"/> where its roof meets the wall.</param>
    /// <param name="holes">Openings of the front wall, or null for an arcade.</param>
    private static void NorsePent(Mason m, float half, float deep, float low, float high, NorseLook c, NorseWall kind, IReadOnlyList<Opening>? holes, Sides ends = Sides.None, float sill = 0.3f)
    {
        const float thick = 0.15f, eave = 0.42f;
        var f = new Facade(new(0, 0, deep), Vector3.UnitX);
        uint tint = kind == NorseWall.Stone ? c.Stone : c.Board;
        KitMaterial wall = kind == NorseWall.Stone ? KitMaterial.Rubble : KitMaterial.Planks;
        if (holes == null) NorseArcade(m, f, 2 * half, low, 2.5f, low * sill, c);
        else NorseFace(m, kind, f, [new(-half, 0), new(half, 0), new(half, low), new(-half, low)], holes, tint);
        float slope = (high - low) / deep, foot = low - eave * slope;
        float left = -half - (ends.HasFlag(Sides.Left) ? 0.3f : 0), right = half + (ends.HasFlag(Sides.Right) ? 0.3f : 0);
        Vector3 P(float x, float y, float z) => new(x, y, z);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (!ends.HasFlag(s > 0 ? Sides.Right : Sides.Left)) continue;
            float x = s * half, v = s > 0 ? right : left;
            NorseSkin(m, wall, tint, new(s, 0, 0), [P(x, 0, 0), P(x, 0, deep), P(x, low, deep), P(x, high, 0)]);
            if (!m.Far) NorseSkin(m, KitMaterial.Timber, c.Post, new(s, 0, 0), [P(v, foot, deep + eave), P(v, foot + thick, deep + eave), P(v, high + thick, -0.05f), P(v, high, -0.05f)], new(0, slope, -1));
        }
        float skin = m.Far ? 0 : thick;
        NorseSkin(m, KitMaterial.Slate, c.Shingle, new(0, 1, 0), [P(left, foot + skin, deep + eave), P(right, foot + skin, deep + eave), P(right, high + skin, -0.05f), P(left, high + skin, -0.05f)], new(0, slope, -1));
        NorseSkin(m, KitMaterial.Planks, Times(c.Board, 0.6f), new(0, -1, 0), [P(left, foot, deep + eave), P(right, foot, deep + eave), P(right, high, -0.05f), P(left, high, -0.05f)], new(0, slope, -1));
        if (!m.Far) NorseSkin(m, KitMaterial.Timber, c.Post, new(0, 0, 1), [P(left, foot, deep + eave), P(right, foot, deep + eave), P(right, foot + thick, deep + eave), P(left, foot + thick, deep + eave)], Vector3.UnitX);
    }

    /// <summary>
    /// The square at the corner of a covered walk, where two of its lean-to roofs meet and no arcade stands.
    /// </summary>
    /// <param name="x">The corner of the yard; the walls behind the walk lie <paramref name="deep"/> farther out, to (sx, sz).</param>
    private static void NorseTurn(Mason m, float x, float z, int sx, int sz, float deep, float low, float high, NorseLook c)
    {
        float wx = x + sx * (deep + 0.05f), wz = z + sz * (deep + 0.05f), up = high + (high - low) / deep * 0.05f;
        if (!m.Far) m.Block(KitMaterial.Timber, c.Post, x + sx * 0.05f, 0, z + sz * 0.05f, 0.26f, low + 0.1f, 0.26f, Sides.Bottom | Sides.Top);
        foreach (float lift in m.Far ? (ReadOnlySpan<float>)[0] : [0.15f, 0])
        {
            // Each of the two slopes is half of the square, cut along the line where they meet.
            bool above = lift > 0 || m.Far;
            Vector3 a = new(x, low + lift, z), b = new(wx, up + lift, wz), way = new(0, above ? 1 : -1, 0);
            NorseSkin(m, above ? KitMaterial.Slate : KitMaterial.Planks, above ? c.Shingle : Times(c.Board, 0.6f), way, [a, new(wx, up + lift, z), b], new(sx, 0.5f, 0));
            NorseSkin(m, above ? KitMaterial.Slate : KitMaterial.Planks, above ? c.Shingle : Times(c.Board, 0.6f), way, [a, b, new(x, up + lift, wz)], new(0, 0.5f, sz));
        }
    }

    /// <summary>The round end of a church, its middle at the local origin, under a cone with a knob or a turret of its own.</summary>
    private static void NorseApse(Mason m, float r, float h, float rise, NorseLook c, bool stone, int lights)
    {
        int sides = m.Pick(14, 8, 5);
        m.Lathe(stone ? KitMaterial.Rubble : KitMaterial.Planks, stone ? c.Stone : c.Board, 0, 0, sides, [new(r, 0), new(r, h)], false);
        m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, m.Far ? [new(r + 0.02f, h - 0.02f), new(0.05f, h + rise)]
            : [new(r - 0.2f, h - 0.18f), new(r + 0.4f, h - 0.18f), new(r + 0.4f, h - 0.03f), new(r * 0.55f, h + rise * 0.42f), new(0.05f, h + rise)], false);
        for (int i = 0; i < lights; i++)
        {
            // Lights are cut in the middle of a side, away from the nave.
            int side = (int)MathF.Round(sides / 2f - 0.5f + (i - (lights - 1) / 2f) * sides * 0.17f);
            float a = MathF.Tau * (side + 0.5f) / sides;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            float at = MathF.PI + (i - (lights - 1) / 2f) * 1.0f;
            m.Anchor("window", new(MathF.Sin(at) * (r + 0.1f), h * 0.62f, MathF.Cos(at) * (r + 0.1f)), new(MathF.Sin(at), 0, MathF.Cos(at)));
            if (m.Far) continue;
            var f = new Facade(way * (r * MathF.Cos(MathF.PI / sides)), new(way.Z, 0, -way.X));
            float w = Math.Min(0.32f, r * 0.14f), y0 = h * 0.42f, y1 = h * 0.8f;
            m.Slab(f, stone ? KitMaterial.Ashlar : KitMaterial.Timber, stone ? c.Dressed : c.Trim, -w - 0.12f, w + 0.12f, y0 - 0.12f, y1 + 0.12f, 0.06f, Vector3.UnitY);
            m.Quad(KitMaterial.Glass, White, f.At(-w, y0, 0.07f), f.At(w, y0, 0.07f), f.At(w, y1, 0.07f), f.At(-w, y1, 0.07f));
        }
    }

    /// <summary>
    /// A parish stave church. The tall middle stands on its staves over a lower roof and an open gallery,
    /// with a choir and a round end behind it. A turret rides on the ridge, or a tower of timber stands
    /// before the west front, or a second pair of gables crosses the first.
    /// </summary>
    private static KitMesh NorseChurch(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse church", seed, lod);
        NorseLook c = NorseLook.Of(seed + (seed >> 2) + 1, rng);
        int plan = (int)((uint)seed % 3);
        float hx = Draw(rng, 2.5f, 2.8f), slope = Draw(rng, 1.7f, 2.0f), high = Draw(rng, 7.6f, 8.6f), ridge;
        const float aisle = 1.35f, gallery = 1.05f, size = 0.6f;
        float hz = plan == 1 ? 3.9f : 4.7f, z = plan == 1 ? 1.6f : 2.9f, front = z + hz + aisle + gallery;
        using (m.At(0, 0, z)) ridge = NorseTiers(m, hx, hz, aisle, gallery, 2.45f, 4.9f, high, hx * slope, c, Sides.None, 3, 1.4f, size);

        // The choir, with a boarded walk round its foot, and its round end.
        float back = z - hz - aisle - gallery, cw = 1.95f, chl = 2.6f, cz = back - chl + 0.7f, wall = high - 2.3f;
        using (m.At(0, 0, cz))
        {
            NorseHall(m, cw, chl, 2.4f, wall - 2.4f, cw * slope, 0, NorseWall.Boards, c, s => s % 2 == 0 ? [] : [NorseLight(0, wall - 4.7f, 0.7f, 1.4f, c.Trim)], 1.05f, 0, 0.4f, 0.4f);
            for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -cw - 1.2f, cw + 1.2f, -chl - 0.3f, chl), 2 * (s % 2 == 0 ? cw + 1.2f : (2 * chl + 0.3f) / 2), 2.3f, [], KitMaterial.Planks, c.Board);
            using (m.At(0, 0, -0.15f)) NorseSkirt(m, cw + 1.2f, chl + 0.15f, 2.3f, cw, chl - 0.2f, 3.5f, 0.35f, c.Shingle, c.Post);
        }
        using (m.At(0, 0, cz - chl - 0.1f)) NorseApse(m, 1.75f, wall - 0.9f, 3.4f, c, false, 3);

        switch (plan)
        {
            case 0:
                using (m.At(0, 0, z)) NorseTurret(m, ridge - 2.4f, ridge + 0.25f, [new(1.25f, ridge + 2.5f), new(0.8f, ridge + 4.3f)], Draw(rng, 3.8f, 5.0f), 0, c, 0.5f);
                using (m.At(0, 0, front)) NorsePortal(m, 3.3f, 3.6f, 2.9f, 0.95f, c, 1.0f);
                break;
            case 1:
                // The tower stands on a foot of its own and is entered through.
                using (m.At(0, 0, front + 2.3f))
                {
                    float half = 2.45f, top = Draw(rng, 10.5f, 12.0f);
                    NorseTurret(m, 0, 4.0f, [new(half, top), new(half * 0.72f, top + 3.3f)], Draw(rng, 5.0f, 6.5f), 1, c, 0.6f);
                    if (!m.Far) using (m.At(0, 0, half)) NorsePorch(m, 2.7f, 1.35f, 2.6f, 2.2f, c, 0.9f, false);
                    var f = new Facade(new(0, 0, half + 0.02f), Vector3.UnitX);
                    if (!m.Far) m.Slab(f, KitMaterial.Timber, c.Trim, -0.95f, 0.95f, 0, 2.55f, 0.08f, Vector3.UnitY);
                    m.Quad(KitMaterial.Planks, Times(c.Trim, 0.6f), f.At(-0.68f, 0.02f, 0.095f), f.At(0.68f, 0.02f, 0.095f), f.At(0.68f, 2.3f, 0.095f), f.At(-0.68f, 2.3f, 0.095f), Vector3.UnitY);
                    m.Anchor("door", f.At(0, 0, 0.1f), f.Out);
                    if (m.Near) for (int s = 1; s < 4; s++) NorseFoot(m, Facade.Around(s, -half, half, -half, half), -half - 0.1f, half + 0.1f, 0.4f - s % 2 * 0.012f, 0.14f + s % 2 * 0.012f, c.Stone);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.2f, 2.0f, half + 0.3f), Vector3.UnitZ);
                }
                using (m.At(0, 0, z)) NorseVane(m, ridge, 0.9f, c);
                break;
            default:
                // Gables to north and south at the crossing, and the turret over it.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    using (m.At(s * hx, 0, z, s * QuarterTurn))
                    {
                        float w = 1.75f, up = high - 0.5f, deep = aisle + 0.55f;
                        m.Gable(new Facade(new(0, 4.2f, deep), Vector3.UnitX), 2 * w, up - 4.2f, w * slope, m.Far ? [] : [NorseLight(0, up - 5.9f, 0.8f, 1.9f, c.Trim)], KitMaterial.Planks, c.Board);
                        if (m.Far) m.Anchor("window", new(0, up - 0.75f, deep + 0.02f), Vector3.UnitZ);
                        foreach (int k in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(k, -w, w, -0.2f, deep, 4.2f), deep + 0.2f, up - 4.2f, [], KitMaterial.Planks, c.Board);
                        if (!m.Far) m.Quad(KitMaterial.Planks, Times(c.Post, 0.7f), new(-w, 4.2f, -0.2f), new(w, 4.2f, -0.2f), new(w, 4.2f, deep), new(-w, 4.2f, deep));
                        m.Roof(new RoofPlan(2 * w, 0.2f - hx, deep, up, w * slope)
                        {
                            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.16f, Eave = 0.35f, VergeFront = 0.42f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board
                        });
                        using (m.At(0, up + w * slope + 0.2f, deep + 0.32f)) NorseDragon(m, 1.1f, c.Trim);
                    }
                using (m.At(0, 0, z)) NorseTurret(m, ridge - 2.8f, ridge + 0.25f, [new(1.4f, ridge + 2.8f)], Draw(rng, 5.5f, 7.0f), 0, c, 0.6f);
                using (m.At(0, 0, front)) NorsePortal(m, 3.3f, 3.6f, 2.9f, 0.95f, c, 1.0f);
                break;
        }
        m.Mesh.Footprint = new(6, 14);
        return m.Mesh;
    }

    /// <summary>
    /// A chapel: one small room and a smaller choir. Of staves, with a lower roof round its foot; of logs
    /// under turf; or of stone with a boarded belfry. The door is in the gable, to +z.
    /// </summary>
    private static KitMesh NorseChapel(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse chapel", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3, rng);
        int plan = (int)((uint)seed % 3);
        float slope = Draw(rng, 1.55f, 1.9f), top;
        uint turf = plan == 1 ? NorseTurf(rng) : 0;
        NorseWall kind = plan switch { 0 => NorseWall.Boards, 1 => NorseWall.Logs, _ => NorseWall.Stone };
        Opening light = plan == 2 ? NorseSlit(0, 1.6f, 0.45f, 1.4f, c) : NorseLight(0, 1.5f, 0.6f, 1.3f, c.Trim);
        if (plan == 0)
        {
            float hw = 1.75f, hl = 2.7f, h = Draw(rng, 5.2f, 5.9f), z = 1.2f, ax = hw + 1.15f, az = hl + 1.0f, low = 2.35f;
            using (m.At(0, 0, z))
            {
                top = NorseHall(m, hw, hl, 2.0f, h - 2.0f, hw * slope, 0, NorseWall.Boards, c,
                    s => s % 2 == 1 ? Row(3, 2 * hl, light with { Y = h - 3.8f, H = 1.1f }) : [light with { Y = h - 3.7f, H = 1.3f }], 1.2f, 0, 0.4f, 0.45f, true);
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -ax, ax, -az, az);
                    m.Wall(f, 2 * (s % 2 == 0 ? ax : az), low, [], KitMaterial.Planks, c.Board);
                    for (int i = 0; i < 2 && s % 2 == 1; i++) NorseEyelet(m, f, (i - 0.5f) * 3.2f, 0.9f, 0.5f, 0.9f, c.Trim);
                    if (!m.Near) continue;
                    NorseFoot(m, f, -(s % 2 == 0 ? ax : az) - 0.1f, (s % 2 == 0 ? ax : az) + 0.1f, 0.35f - s % 2 * 0.012f, 0.12f + s % 2 * 0.012f, c.Stone);
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, c.Post, t * ((s % 2 == 0 ? ax : az) - 0.11f), 0.36f, t * ((s % 2 == 0 ? ax : az) - 0.11f), low, 0.22f, s % 2 == 0 ? 0.08f : 0.07f);
                }
                NorseSkirt(m, ax, az, low, hw, hl, low + 1.35f, 0.35f, c.Shingle, c.Post);
                using (m.At(0, 0, az)) NorsePortal(m, 2.3f, 2.75f, 2.1f, 0.6f, c, 0.8f);
                NorseTurret(m, top - 1.6f, top + 0.15f, [new(0.75f, top + 1.6f)], 2.6f, 0, c, 0);
            }
            using (m.At(0, 0, z - az - 0.9f)) NorseApse(m, 1.7f, 3.1f, 2.6f, c, false, 3);
        }
        else
        {
            float hw = plan == 1 ? 2.35f : 2.6f, hl = 3.0f, h = plan == 1 ? 3.0f : 3.7f, z = 1.7f;
            if (plan == 1) slope *= 0.8f;
            Opening door = plan == 1 ? new Opening(0, 0, 1.15f, 2.0f, Head.Round, Fill.Door) { FrameTint = c.Trim, Frame = 0.2f, Tint = Times(c.Trim, 0.8f), Landmark = true }
                : new(0, 0, 1.2f, 2.2f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.32f, Depth = 0.4f, Tint = Times(c.Trim, 0.8f), Landmark = true };
            using (m.At(0, 0, z))
            {
                top = NorseHall(m, hw, hl, 0, h, hw * slope, 0, kind, c, s => s switch { 0 => [door, light with { Y = h + 0.5f, H = 1.0f }], 2 => [], _ => Row(2, 2 * hl, light) }, 1.15f, turf, 0.45f, 0.45f, plan == 2);
                using (m.At(0, 0, hl - 1.1f)) NorseTurret(m, top - 1.7f, top + 0.2f, [new(0.85f, top + 1.8f)], Draw(rng, 2.6f, 3.6f), 0, c, plan == 2 ? 0.4f : 0);
                if (plan == 1) using (m.At(0, 0, hl)) NorsePorch(m, 2.2f, 1.0f, 2.25f, 1.3f, c, 0.7f, false);
                if (m.Near)
                    for (int s = 0; s < 4; s++)
                    {
                        float w = s % 2 == 0 ? hw : hl;
                        Facade f = Facade.Around(s, -hw, hw, -hl, hl);
                        if (s > 0) NorseFoot(m, f, -w - 0.12f, w + 0.12f, 0.36f - s % 2 * 0.012f, 0.15f + s % 2 * 0.012f, c.Stone);
                        else foreach (int t in (ReadOnlySpan<int>)[-1, 1]) NorseFoot(m, f, t > 0 ? 0.95f : -w - 0.12f, t > 0 ? w + 0.12f : -0.95f, 0.36f, 0.15f, c.Stone);
                    }
            }
            float cw = hw - 0.55f, chl = 1.6f;
            using (m.At(0, 0, z - hl - chl))
                NorseHall(m, cw, chl + 0.2f, 0, h - 0.5f, cw * slope, 0, kind, c, s => s % 2 == 1 ? [light] : s == 2 && plan == 1 ? [light] : [], plan == 1 ? 0.9f : 0, turf, 0.4f, plan == 1 ? 0.4f : 0.15f);
            if (plan == 2) using (m.At(0, 0, z - hl - 2 * chl)) NorseApse(m, 1.75f, 2.7f, 2.3f, c, true, 3);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (plan > 0) m.Anchor("torch", new(s * 0.95f, 1.9f, 4.95f), Vector3.UnitZ);
        m.Mesh.Footprint = new(3.5f, 6);
        return m.Mesh;
    }

    /// <summary>
    /// The abbey: a long stone church in the round-arched manner, austere but for its towers, and beside it a
    /// cloister, a shingled walk on timber posts about a garth of herb beds, with the halls of the brothers
    /// on its other three sides.
    /// </summary>
    private static KitMesh NorseAbbey(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse abbey", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 2, rng);
        int plan = (int)((uint)seed % 3);
        float side = Chance(rng, 0.5f) ? 1 : -1, cx = -side * 15.4f, pitch = Draw(rng, 1.35f, 1.6f), high = Draw(rng, 11.5f, 13.0f), top;
        uint turf = Chance(rng, 0.35f) ? NorseTurf(rng) : 0;
        Opening Arch(float x, float y, float w, float h) => NorseSlit(x, y, w, h, c) with { Frame = 0.24f, Depth = 0.45f };
        Opening door = new(0, 0, 2.1f, 3.4f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.6f, Depth = 0.8f, Tint = Times(c.Trim, 0.8f), Landmark = true };

        // The church: nave and aisles, transept, choir and round end.
        const float hw = 4.1f, aisle = 2.9f, hl = 12.6f, zNave = 6.2f, zCross = -9.6f;
        using (m.At(cx, 0, zNave))
        {
            top = NorseHall(m, hw, hl, 0, high, hw * pitch, 0, NorseWall.Stone, c, s => s switch
            {
                0 => plan == 1 ? [] : [door, Arch(-1.5f, 6.2f, 0.9f, 2.6f), Arch(1.5f, 6.2f, 0.9f, 2.6f), Arch(0, high - 0.6f, 1.0f, 2.4f)],
                2 => [], _ => Row(7, 2 * hl, Arch(0, high - 3.4f, 0.85f, 2.1f))
            }, 1.7f, 0, 0.55f, 0.55f, true);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                using (m.At(s * hw, 0, 0, s * QuarterTurn))
                {
                    bool cloister = s == side;
                    NorsePent(m, hl - 0.4f, aisle, 4.6f, 7.4f, c, NorseWall.Stone, Row(7, 2 * hl - 1, Arch(0, cloister ? 3.1f : 1.9f, 0.7f, cloister ? 1.1f : 1.8f)), Sides.Left | Sides.Right);
                    if (!m.Near || cloister) continue;
                    // Flat strips between the lights, all the ornament the rule allows.
                    var f = new Facade(new(0, 0, aisle), Vector3.UnitX);
                    for (int i = 0; i <= 7; i++) { float x = (i / 7f - 0.5f) * (2 * hl - 1.5f); m.Slab(f, KitMaterial.Ashlar, c.Dressed, x - 0.32f, x + 0.32f, 0, 4.1f, 0.2f); }
                }
            if (plan != 1) using (m.At(0, 0, hl)) NorsePorch(m, 4.6f, 2.4f, 4.2f, 2.9f, c, 1.4f);
            else using (m.At(0, 0, hl + 1.2f)) NorseStoneTower(m, 3.7f, high + 7.5f, Draw(rng, 9, 12), c, true, true);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.75f, 2.6f, hl + (plan == 1 ? 5.2f : 0.35f)), Vector3.UnitZ);
        }
        using (m.At(cx, 0, zCross, QuarterTurn))
            NorseHall(m, 3.44f, 7.35f, 0, high - 1.2f, 3.5f * pitch, 0, NorseWall.Stone, c, s => s % 2 == 1 ? [] : [Arch(-1.3f, 2.4f, 0.8f, 2.2f), Arch(1.3f, 2.4f, 0.8f, 2.2f), Arch(0, high - 4.6f, 1.0f, 2.6f)], 1.3f, 0, 0.5f, 0.5f);
        using (m.At(cx, 0, zCross - 7.2f))
            NorseHall(m, 3.4f, 3.9f, 0, high - 2.6f, 3.4f * pitch, 0, NorseWall.Stone, c, s => s % 2 == 1 ? Row(2, 7.8f, Arch(0, 3.6f, 0.8f, 2.4f)).Skip(s == 1 ? 1 : 0).Take(1).ToList() : [], 0, 0, 0.45f, 0.2f);
        using (m.At(cx, 0, zCross - 11.0f)) NorseApse(m, 2.95f, high - 4.6f, 3.6f, c, true, 3);
        using (m.At(cx, 0, zCross))
            switch (plan)
            {
                case 0: NorseStoneTower(m, 3.9f, high + 8.5f, Draw(rng, 8, 11), c, false, true); break;
                case 1: NorseTurret(m, top - 5, top - 0.6f, [new(1.9f, top + 3.0f)], 7, 0, c, 0.8f); break;
                default:
                    // A lantern of timber on a stone stump, as money ran out or wind blew.
                    NorseStump(3.8f, high + 4.2f);
                    NorseTurret(m, high + 4.1f, high + 4.1f, [new(4.2f, high + 8.6f), new(2.9f, high + 12.2f)], Draw(rng, 6, 8), 0, c, 1.0f);
                    break;
            }

        // The halls about the garth: x and z are measured from the wall of the aisle and the middle of the court.
        float inner = -8.4f + 0.05f, x0 = inner, x1 = 15.3f, z0 = -11.0f, z1 = 9.6f, middle = (x0 + 22.8f) / 2;
        Opening slit = Arch(0, 1.3f, 0.5f, 1.2f), pane = Arch(0, 4.6f, 0.8f, 1.7f);
        // To the street: guests and cellarer, with the gate of the house.
        using (m.At(side * ((x0 + 23.0f) / 2), 0, z1 + 3.7f, QuarterTurn))
        {
            float l = (23.0f - x0) / 2, ridge = NorseHall(m, 3.7f, l, 0, 6.6f, 3.7f * pitch, 0, NorseWall.Stone, c, s => s switch
            {
                3 => [door with { X = -4.5f, W = 2.4f, H = 3.0f, Frame = 0.45f }, .. Row(8, 2 * l, slit).Where(o => MathF.Abs(o.X + 4.5f) > 2.4f), .. Row(8, 2 * l, pane)],
                1 => Row(8, 2 * l, pane), _ => [pane with { X = -1.3f }, pane with { X = 1.3f }]
            }, 1.4f, turf, 0.55f, 0.45f);
            Chimney(m, 0.5f, l * 0.45f, 8, ridge + 1.0f, 1.3f, 1.0f, KitMaterial.Rubble, c.Stone);
            Chimney(m, 0.5f, -l * 0.62f, 8, ridge + 1.0f, 1.3f, 1.0f, KitMaterial.Rubble, c.Stone);
        }
        // The brothers sleep in the long hall farthest from the church.
        using (m.At(side * (x1 + 3.75f), 0, (z0 + z1) / 2))
            NorseHall(m, 3.75f, (z1 - z0) / 2 + 3.2f, 0, 6.3f, 3.75f * pitch, 0, NorseWall.Stone, c, s => s % 2 == 0 ? s == 2 ? [pane] : [] : [.. Row(7, z1 - z0 + 2, pane), .. s == (side > 0 ? 1 : 3) ? Row(7, z1 - z0 + 2, slit) : []], 0, turf, 0.55f, 0.45f);
        // The refectory, taller, with lights from floor to eave.
        using (m.At(side * (x0 + 20.9f) / 2, 0, z0 - 3.9f, QuarterTurn))
        {
            float l = (20.9f - x0) / 2, ridge = NorseHall(m, 3.9f, l, 0, 7.4f, 3.9f * pitch, 0, NorseWall.Stone, c, s => s switch { 1 => Row(6, 2 * l, Arch(0, 2.4f, 1.0f, 3.4f)), 3 => Row(6, 2 * l, pane with { Y = 4.9f }), _ => [] }, 1.5f, turf, 0.55f, 0.45f);
            NorseLouvre(m, ridge, -side * 3, 1.3f, c);
            Chimney(m, 0, side * l * 0.6f, 9, ridge + 1.1f, 1.4f, 1.1f, KitMaterial.Rubble, c.Stone);
        }
        // The walk, and the garth inside it.
        const float walk = 2.7f, low = 2.7f, head = 4.1f;
        float gx = (x1 - x0) / 2, gz = (z1 - z0) / 2, mx = side * (x0 + x1) / 2, mz = (z0 + z1) / 2;
        for (int s = 0; s < 4; s++)
            using (m.At(mx + (s == 1 ? gx : s == 3 ? -gx : 0), 0, mz + (s == 0 ? gz : s == 2 ? -gz : 0), s * QuarterTurn + MathF.PI))
                NorsePent(m, (s % 2 == 0 ? gx : gz) - walk, walk, low, head, c, NorseWall.Boards, null, Sides.None, 0.3f - s % 2 * 0.004f);
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) NorseTurn(m, mx + sx * (gx - walk), mz + sz * (gz - walk), sx, sz, walk, low, head, c);
        if (!m.Far)
        {
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                {
                    float w = (gx - walk) * 0.62f, d = (gz - walk) * 0.62f;
                    m.Block(KitMaterial.Timber, c.Post, mx + sx * (w / 2 + 1.0f), 0, mz + sz * (d / 2 + 1.0f), w, 0.3f, d, Sides.Bottom | Sides.Top);
                    m.Block(KitMaterial.Thatch, NorseBed(sx + sz * 2), mx + sx * (w / 2 + 1.0f), 0, mz + sz * (d / 2 + 1.0f), w, 0.3f, d, Sides.Bottom | Sides.Front | Sides.Back | Sides.Left | Sides.Right);
                }
            m.Lathe(KitMaterial.Rubble, c.Stone, mx, mz, m.Pick(12, 8, 6), [new(1.0f, 0), new(0.95f, 0.85f), new(0.65f, 0.85f), new(0.65f, 0.2f), new(0.04f, 0.2f)]);
        }
        m.Mesh.Footprint = new(24, 23);
        return m.Mesh;

        uint NorseBed(int k) => (k & 3) switch { 0 => Rgb(0.42f, 0.58f, 0.30f), 1 => Rgb(0.56f, 0.62f, 0.36f), 2 => Rgb(0.48f, 0.52f, 0.40f), _ => Rgb(0.60f, 0.56f, 0.34f) };

        void NorseStump(float half, float up)
        {
            for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -half, half, -half, half), 2 * half, up, [Arch(0, up - 2.6f, 0.9f, 1.8f)], KitMaterial.Rubble, c.Stone);
            NorseOutreach(m, half, half, up, 0.4f, c);
        }
    }

    /// <summary>
    /// A college: halls of stone and timber round a yard with a covered walk, where the sons of jarls learn
    /// law and letters. Closed to the street by a range with a gate tower or a pair of corner towers; or open to
    /// it between the gables of two wings.
    /// </summary>
    private static KitMesh NorseCollege(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse college", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 3, rng);
        int plan = (int)((uint)seed % 3);
        float pitch = Draw(rng, 1.15f, 1.35f), side = Chance(rng, 0.5f) ? 1 : -1, over = 0.42f;
        uint turf = Chance(rng, 0.3f) ? NorseTurf(rng) : 0;
        NorseWall upper = plan == 1 ? NorseWall.Logs : NorseWall.Boards;
        Opening pane = NorsePane(0, 0.95f, 1.0f, 1.2f, c), slit = NorseSlit(0, 1.1f, 0.6f, 1.2f, c), light = NorseLight(0, 1.2f, 1.0f, 2.2f, c.Trim);
        Opening gate = new(0, 0, 2.7f, 2.9f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.45f, Depth = 0.6f, Tint = Times(c.Trim, 0.8f), Landmark = true };
        bool open = plan == 1;
        const float yard = 10.6f, zf = 9.9f, zb = -8.8f;

        // The great hall across the back: lights through its whole height, a louvre, beasts on the gables.
        float ridge;
        using (m.At(0, 0, zb - 4.0f, QuarterTurn))
        {
            ridge = NorseLoft(m, 4.0f, 17.3f, 3.35f, over, 4.4f, (4.0f + over) * (pitch + 0.15f), Draw(rng, 0.4f, 1.0f), NorseWall.Boards, c,
                s => s % 2 == 0 ? [slit] : Row(s == 1 ? 9 : 5, s == 1 ? 34 : 19, slit),
                s => s % 2 == 0 ? [light with { X = -1.7f }, light with { X = 1.7f }, light with { Y = 5.2f }] : Row(8, 34, light), 2.0f, 0, true);
            NorseLouvre(m, ridge + 0.6f, 0, 1.6f, c);
            Chimney(m, 0.6f, side * 9.5f, 8, ridge + 0.8f, 1.2f, 1.0f, KitMaterial.Rubble, c.Stone);
        }
        // Rooms for masters and scholars down both sides.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float a = zb - 2.0f, b = open ? 17.0f : zf + 2.0f, l = (b - a) / 2;
            using var _ = m.At(s * (yard + 3.4f), 0, (a + b) / 2);
            float up = NorseLoft(m, 3.4f, l, 3.2f, over - 0.04f, 2.7f, (3.4f + over) * pitch, 0, upper, c,
                k => k % 2 == 0 ? k == 0 && open ? [slit with { X = -1.4f }, slit with { X = 1.4f }] : [] : k == (s > 0 ? 3 : 1) ? Row(4, 2 * l - 4, slit) : Row(5, 2 * l - 3, slit),
                k => k % 2 == 0 ? k == 0 && open ? [.. Row(2, 6.8f, pane), pane with { Y = 3.7f }] : [] : Row(5, 2 * l - 3, pane), open ? 1.7f : 0, turf);
            Chimney(m, 0, l * 0.2f, 6, up + 0.8f, 1.1f, 0.9f, KitMaterial.Rubble, c.Stone);
        }
        float street = zf + 7.0f;
        if (!open)
        {
            using (m.At(0, 0, zf + 3.5f, QuarterTurn))
                NorseLoft(m, 3.5f, 17.55f, 3.28f, over, 2.8f, (3.5f + over) * pitch, 0, NorseWall.Boards, c,
                    s => s == 3 ? [gate, .. Row(9, 34, slit).Where((_, i) => i != 4)] : s == 1 ? [] : [slit],
                    s => s % 2 == 0 ? [.. Row(2, 7, pane), pane with { Y = 3.9f }] : Row(9, 34, pane).Where((_, i) => plan != 0 || i != 4 || s != 3).ToList(), 1.8f, turf);
            if (plan == 0)
            {
                // The gate tower: stone to the eaves of the range, then boards, a belfry and a spire.
                float half = 3.0f, up = 8.2f;
                using (m.At(0, 0, street - 1.8f))
                {
                    for (int s = 0; s < 4; s++)
                        m.Wall(Facade.Around(s, -half, half, -half, half), 2 * half, up, s == 0 ? [gate, slit with { Y = 5.2f, X = -1.0f }, slit with { Y = 5.2f, X = 1.0f }] : s == 2 ? [] : [slit with { Y = 5.2f }], KitMaterial.Rubble, c.Stone);
                    NorseOutreach(m, half, half, up, 0.4f, c);
                    NorseTurret(m, up, up, [new(half + 0.4f, up + 5.2f), new(2.1f, up + 9.0f)], Draw(rng, 6.5f, 8.5f), 1, c, 1.0f);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.95f, 2.6f, half + 0.3f), Vector3.UnitZ);
                }
            }
            else
            {
                // A gable over the gate, and a tower at each end of the front that do not match.
                using (m.At(0, 0, street)) NorsePorch(m, 4.6f, 1.2f, 6.5f, 4.2f, c, 1.7f, false);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Anchor("torch", new(s * 1.9f, 2.6f, street + 0.3f), Vector3.UnitZ);
                    float half = 2.9f, up = s == side ? 11.6f : 9.2f;
                    using (m.At(s * 15.8f, 0, street - 1.6f))
                    {
                        for (int k = 0; k < 4; k++)
                            m.Wall(Facade.Around(k, -half, half, -half, half), 2 * half, up, k == 0 ? [slit with { Y = 2.2f }, slit with { Y = 6.4f }] : k == (s > 0 ? 1 : 3) ? [slit with { Y = 4.6f }] : [], KitMaterial.Rubble, c.Stone);
                        float peak = NorseHoard(m, half, half, up, 0.4f, 2.6f, s == side ? 7.2f : 5.2f, c, s != side, 1.2f, 2);
                        if (s == side) NorseVane(m, peak, 1.2f, c);
                    }
                }
            }
        }
        else
        {
            // Open to the street but for a low wall, and a gate with a roof of its own.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Box(KitMaterial.Rubble, c.Stone, new(s > 0 ? 2.3f : -yard - 0.1f, 0, 13.6f), new(s > 0 ? yard + 0.1f : -2.3f, 2.1f, 14.3f), Sides.Bottom | (s > 0 ? Sides.Right : Sides.Left));
                if (m.Near) m.Box(KitMaterial.Cobble, c.Stone, new(s > 0 ? 2.25f : -yard - 0.1f, 2.1f, 13.52f), new(s > 0 ? yard + 0.1f : -2.25f, 2.26f, 14.38f), s > 0 ? Sides.Right : Sides.Left);
                m.Anchor("torch", new(s * 2.9f, 2.5f, 14.6f), Vector3.UnitZ);
            }
            using (m.At(0, 0, 12.6f)) NorsePorch(m, 4.9f, 2.6f, 3.9f, 3.6f, c, 1.7f);
            m.Anchor("door", new(0, 0, 14.0f), Vector3.UnitZ);
            // The bell tower stands where the hall and one of the wings meet.
            using (m.At(side * (yard - 1.6f), 0, zb - 0.4f))
            {
                for (int k = 0; k < 4; k++) m.Wall(Facade.Around(k, -2.7f, 2.7f, -2.7f, 2.7f), 5.4f, 11.5f, k is 0 or 1 or 3 ? [slit with { Y = 3.0f }, slit with { Y = 8.0f }] : [], KitMaterial.Rubble, c.Stone);
                NorseOutreach(m, 2.7f, 2.7f, 11.5f, 0.4f, c);
                NorseTurret(m, 11.5f, 11.5f, [new(3.1f, 15.6f), new(2.0f, 18.8f)], Draw(rng, 6.0f, 8.0f), 1, c, 1.0f);
            }
        }
        // The covered walk along the hall and both wings.
        const float walk = 2.1f, low = 2.35f, head = 3.05f;
        float near = open ? 13.0f : zf, mid = (zb + walk + near) / 2, run = (near - zb - walk) / 2;
        using (m.At(0, 0, zb)) NorsePent(m, yard - walk, walk, low, head, c, NorseWall.Boards, null, Sides.None, 0.296f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            using (m.At(s * yard, 0, mid, -s * QuarterTurn)) NorsePent(m, run, walk, low, head, c, NorseWall.Boards, null, !open ? Sides.None : s > 0 ? Sides.Right : Sides.Left);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) NorseTurn(m, s * (yard - walk), zb + walk, s, -1, walk, low, head, c);
        m.Lathe(KitMaterial.Rubble, c.Stone, 0, 1, m.Pick(12, 8, 5), [new(1.1f, 0), new(1.05f, 0.85f), new(0.75f, 0.85f), new(0.75f, 0.15f), new(0.04f, 0.15f)]);
        Flagpole(m, side * 17.0f, ridge - 0.3f, zb - 4.3f, 2.8f, c.Post);
        m.Mesh.Footprint = new(19, 18);
        return m.Mesh;
    }
}
