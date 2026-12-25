// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The great towers of the Slavs: a prince's keep, and the fires that lead ships to their harbours.
public static partial class Architecture
{
    // ---- Keep -------------------------------------------------------------------------------------

    /// <summary>The walls of a great square tower: two rows of windows, a frieze of white fields, strips and mouldings.</summary>
    private static void SlavicDonjon(Mason m, float x, float z, float half, float h, SlavicArch head, in SlavicCoat c, KitMaterial footing, uint pale, bool door, int blind = 0)
    {
        SlavicCoat coat = c;
        float w = 2 * half;
        m.Lathe(footing, pale, x, z, 4, [new((half + (m.Far ? 0.2f : 0.7f)) * MathF.Sqrt(2), 0), new(half * MathF.Sqrt(2), 2.6f)], false, 0.5f);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half, 2.6f);
            float high = h - 2.6f;
            var light = new Opening(0, high * 0.22f, 0.95f, high * 0.13f + 0.6f, Head.Round) { Frame = 0.22f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.5f, Uprights = 0, Levels = 2 };
            var holes = new List<Opening>();
            if ((blind >> s & 1) == 0)
            {
                holes.AddRange(Row(3, w * 0.92f, light));
                holes.AddRange(Row(3, w * 0.92f, light with { Y = high * 0.50f, W = 1.15f }));
            }
            m.Wall(f, w, high, holes, c.Wall, c.Tint);
            if (s == 0 && door) SlavicPostern(m, Facade.Around(0, x - half, x + half, z - half, z + half), 0, 1.7f, 2.9f, 0.75f, c, -0.1f);
            if (m.Far) continue;
            SlavicCourse(m, f, half, -0.05f, 0.3f, 0.18f, c with { TrimWork = footing, Trim = pale }, s % 2 == 0);
            SlavicCourse(m, f, half, high * 0.43f, 0.3f, 0.16f, c, s % 2 == 0);
            SlavicCourse(m, f, half, high - 0.55f, 0.55f, 0.4f, c, s % 2 == 0);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, f, t * (half - 0.56f) - 0.55f, t * (half - 0.56f) + 0.55f, 0.25f, high - 0.55f, 0.14f, c with { TrimWork = c.Wall, Trim = Times(c.Tint, 0.92f) }, t);
            SlavicTeeth(m, f, -half + 0.2f, half - 0.2f, high - 1.05f, 0.5f, c.TrimWork, c.Trim);
            for (int i = 0; i < 5; i++) SlavicNiche(m, f, (i - 2) * w * 0.16f, high * 0.78f, w * 0.095f, high * 0.15f, head, coat, true, i % 2 == 0);
            // The upper windows sit under hoods.
            if (m.Near)
                foreach (Opening o in holes)
                    if (o.Y > high * 0.4f) SlavicMould(m, f, SlavicLegs(SlavicCurve(head == SlavicArch.Pointed ? SlavicArch.Pointed : SlavicArch.Keel, o.W + 0.9f, o.W * 0.5f + 0.95f, 4), o.X, o.Spring, o.Y), 0.2f, 0.18f, c.TrimWork, c.Trim, 0, 1);
        }
    }

    /// <summary>
    /// The great tower of a town: 0 square and stepped like a kremlin's tallest, 1 round and white as at
    /// Kamenets, 2 a castle of the Baltic with stepped gables, 3 eight-sided, 4 square with a round tower at each corner.
    /// </summary>
    private static KitMesh SlavicKeep(int seed, int lod)
    {
        var rng = new Rng(seed * 1361 + 13);
        var m = new Mason("slavic keep", seed, lod);
        SlavicCoat c = SlavicWorks(seed);
        (KitMaterial footing, uint pale) = SlavicFooting(seed);
        SlavicLook look = SlavicPainted(rng) with { Roof = c.Roof };
        int style = seed % 5;
        uint timber = Rgb(0.72f, 0.60f, 0.50f), boards = Rgb(0.8f, 0.72f, 0.66f);
        const float breast = 0.9f, merlon = 1.6f;
        switch (style)
        {
            case 0:
            {
                float half = Draw(rng, 7.8f, 8.3f), h = Draw(rng, 21, 24), lid = h + (m.Far ? 0 : 0.03f), o = m.Far ? 0 : 0.4f;
                SlavicDonjon(m, 0, -1.2f, half, h, SlavicArch.Keel, c, footing, pale, true);
                m.Quad(KitMaterial.Planks, boards, new(-half - o, lid, half + o - 1.2f), new(half + o, lid, half + o - 1.2f), new(half + o, lid, -half - o - 1.2f), new(-half - o, lid, -half - o - 1.2f));
                if (!m.Far) SlavicCrown(m, 0, -1.2f, half + 0.4f, h, c.Wall, c.Tint, 0.55f, breast, merlon, 3.9f);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) SlavicBartizan(m, sx * half, -1.2f + sz * half, 1.3f, h - 2.6f, h + 3.4f, 4.6f, c, c.Roof);
                // Two slimmer storeys, the upper of eight sides, then the tent.
                float w = half * 0.66f, up = 5.4f, y = h + up;
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -w, w, -1.2f - w, -1.2f + w, h);
                    m.Wall(f, 2 * w, up, [], c.Wall, c.Tint, false);
                    m.Anchor("window", f.At(0, up * 0.6f, 0.1f), f.Out);
                    if (m.Far) continue;
                    for (int i = -1; i <= 1; i++) SlavicNiche(m, f, i * w * 0.6f, 1.5f, w * 0.38f, up - 2.4f, SlavicArch.Round, c, true, true);
                    SlavicCourse(m, f, w, up - 0.4f, 0.4f, 0.3f, c, s % 2 == 0);
                    for (int i = -1; i <= 1; i++) SlavicKokoshnik(m, new Facade(f.At(0, up + 0.02f), f.Right), i * w * 0.65f, 0, w * 0.63f, w * 0.44f, SlavicArch.Keel, 1.4f, c, c.Tint);
                }
                m.Quad(c.Roof.Material, c.Roof.Tint, new(-w, y, w - 1.2f), new(w, y, w - 1.2f), new(w, y, -w - 1.2f), new(-w, y, -w - 1.2f));
                float flat = w * 0.80f, k = 1 / MathF.Cos(MathF.PI / 8), oct = 3.4f;
                m.Lathe(c.Wall, c.Tint, 0, -1.2f, 8, [new(flat * k, y), new(flat * k, y + oct)], false, 0.5f);
                for (int i = 0; i < 8 && !m.Far; i += m.Pick(1, 2, 1)) SlavicNiche(m, SlavicFacet(0, y, -1.2f, flat, MathF.Tau * i / 8), 0, 0.9f, 1.3f, oct - 1.4f, SlavicArch.Round, c, true, true);
                float tip = SlavicSpire(m, 0, y + oct, -1.2f, 8, flat, Draw(rng, 11, 13), 0.5f, c.Roof, 1.3f, true);
                Flagpole(m, 0, tip - 0.1f, -1.2f, 3, timber);
                using (m.At(0, 0, 0)) SlavicPorch(m, 0, half - 1.2f, 0.4f, 3.4f, 2.9f, 3.0f, look, true);
                break;
            }
            case 1:
            {
                float r = Draw(rng, 7.0f, 7.5f), h = Draw(rng, 24, 28), zc = -1.4f, ring = r + 0.55f, k = MathF.Cos(MathF.PI / 16);
                if (m.Far)
                {
                    m.Lathe(footing, pale, 0, zc, 8, [new(r + 0.3f, 0), new(r, 3)], false, 0.5f);
                    m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(r, 3), new(r, h), new(ring, h), new(ring, h + 1.7f), new(0.05f, h + 1.71f)], false, 0.5f);
                }
                else
                {
                    m.Lathe(footing, pale, 0, zc, 16, [new(r + 0.8f, 0), new(r, 3)], false, 0.5f);
                    m.Lathe(c.Wall, c.Tint, 0, zc, 16, [new(r, 3), new(r, h - 1)], false, 0.5f);
                    m.Lathe(c.TrimWork, c.Trim, 0, zc, 16, m.Near ? [new(r - 0.02f, h - 1.5f), new(r + 0.2f, h - 1.3f), new(r + 0.2f, h - 0.9f), new(ring + 0.05f, h - 0.4f), new(ring + 0.05f, h), new(0.05f, h + 0.02f)] : [new(r - 0.02f, h - 1.2f), new(ring + 0.02f, h), new(0.05f, h + 0.02f)], false, 0.5f);
                    foreach (float y in (ReadOnlySpan<float>)[h * 0.30f, h * 0.62f]) if (m.Near) m.Lathe(c.TrimWork, c.Trim, 0, zc, 16, [new(r - 0.02f, y - 0.2f), new(r + 0.16f, y - 0.1f), new(r + 0.16f, y + 0.1f), new(r - 0.02f, y + 0.2f)], false, 0.5f);
                    SlavicRingCrown(m, 0, zc, ring, h, c, breast, merlon, 0.6f);
                }
                for (int i = 0; i < 16; i += m.Pick(1, 1, 2))
                {
                    Facade f = SlavicFacet(0, 0, zc, r * (m.Far ? MathF.Cos(MathF.PI / 8) : k), MathF.Tau * i / 16);
                    bool light = i % 2 == 0;
                    if (light) m.Anchor("window", SlavicFacet(0, 0, zc, r * k, MathF.Tau * i / 16).At(0, h * 0.76f, 0.1f), f.Out);
                    SlavicNiche(m, f, 0, h * 0.68f, 1.5f, h * 0.20f, SlavicArch.Round, c, true, light);
                    if (i % 4 == 2) SlavicNiche(m, f, 0, h * 0.38f, 1.3f, h * 0.15f, SlavicArch.Round, c, true, true);
                    else if (m.Near && i % 2 == 0) SlavicSlit(m, f, 0, h * 0.42f, 1.5f, c);
                    if (m.Near && i % 2 == 1) SlavicSlit(m, f, 0, h * 0.19f, 1.4f, c);
                }
                SlavicPostern(m, SlavicFacet(0, 0, zc, r * k, 0), 0, 1.7f, 2.9f, 0.9f, c, -0.1f);
                // The inner drum with its tent, and a stair turret that climbs past the platform.
                float inner = r * 0.62f, up = 5.2f;
                m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(inner / MathF.Cos(MathF.PI / 8), h), new(inner / MathF.Cos(MathF.PI / 8), h + up)], false, 0.5f);
                for (int i = 0; i < 8 && !m.Far; i++) SlavicNiche(m, SlavicFacet(0, h, zc, inner, MathF.Tau * i / 8), 0, 1.4f, inner * 0.42f, up - 2.1f, SlavicArch.Round, c, true, true);
                float tip = SlavicSpire(m, 0, h + up, zc, 8, inner, Draw(rng, 10, 12.5f), 0.55f, c.Roof, 1.3f, true);
                Flagpole(m, 0, tip - 0.1f, zc, 3, timber);
                float t = 1.9f, tx = (r + 0.7f) * 0.82f, tz = zc - (r + 0.7f) * 0.57f, high = h + 5.5f;
                m.Lathe(c.Wall, c.Tint, tx, tz, m.Pick(12, 8, 4), [new(t, 0), new(t, high)]);
                if (!m.Far) m.Lathe(c.TrimWork, c.Trim, tx, tz, m.Pick(12, 8, 0), [new(t - 0.02f, high - 0.5f), new(t + 0.2f, high - 0.2f), new(t + 0.2f, high), new(t - 0.4f, high + 0.02f)]);
                SlavicCupola(m, tx, high, tz, t, SlavicHat.Helmet, SlavicGold, true);
                for (int i = 0; i < 5 && m.Near; i++)
                {
                    Facade f = SlavicFacet(tx, 4 + i * h * 0.19f, tz, t * MathF.Cos(MathF.PI / 12), MathF.Tau * (3.5f - i % 2) / 12);
                    SlavicSlit(m, f, 0, 0, 1.0f, c);
                }
                break;
            }
            case 2:
            {
                // The palace of a castellan, a tall tower at its corner, a small yard between them behind a wall.
                float x0 = -10, x1 = 2.2f, z0 = -10.2f, z1 = 6.4f, h = Draw(rng, 11.5f, 13), w = x1 - x0, xc = (x0 + x1) / 2, rise = w * 0.62f, tx = 5.9f, tz = -5.6f, half = 4.3f, high = Draw(rng, 26, 30);
                SlavicCoat g = SlavicGothicCoat(rng) with { Tint = c.Tint, Roof = new(KitMaterial.RoofTile, Rgb(1, 0.76f, 0.64f)) };
                SlavicHall(m, x0, x1, z0, z1, h, 4.6f, g, 0, -1);
                using (m.At(xc, 0, 0))
                {
                    m.Roof(new RoofPlan(w, z0 + 0.36f, z1 - 0.36f, h, rise) { Material = g.Roof.Material, Tint = g.Roof.Tint, Eave = 0.4f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = g.Wall, GableTint = g.Tint });
                    SlavicCrowGable(m, new Facade(new(0, 0, z1), Vector3.UnitX), w, h, rise, seed % 2 == 0 ? 7 : 5, 0.55f, g, true);
                    SlavicCrowGable(m, new Facade(new(0, 0, z0), -Vector3.UnitX), w, h, rise, 5, 0.55f, g, false);
                }
                SlavicTownTower(m, tx, tz, half, 9, high, seed % 2 == 0 ? 2 : 1, g, g.Roof, false);
                // The side wall ends against the front of the tower.
                float yard = 5.4f, y1 = 4.6f, right = tx + half, end = tz + half;
                var front = new Facade(new((x1 + right) / 2, 0, y1), Vector3.UnitX);
                var gate = new Opening(0, 0, 2.6f, 3.4f, Head.Pointed, Fill.Door) { Frame = 0.36f, FrameMaterial = g.TrimWork, FrameTint = g.Trim, Depth = 0.7f, Tint = Rgb(0.75f, 0.52f, 0.4f), Landmark = true };
                m.Wall(front, right - x1, yard, [gate], g.Wall, g.Tint, false);
                m.Wall(new Facade(new(right, 0, (y1 + end) / 2), -Vector3.UnitZ), y1 - end, yard, [], g.Wall, g.Tint, false);
                m.Wall(new Facade(new((x1 + right) / 2, 0, y1 - 0.8f), -Vector3.UnitX), right - x1, yard, [], g.Wall, Times(g.Tint, 0.85f), false);
                m.Wall(new Facade(new(right - 0.8f, 0, (y1 + end) / 2), Vector3.UnitZ), y1 - end, yard, [], g.Wall, Times(g.Tint, 0.85f), false);
                if (!m.Far) SlavicCourse(m, front, (right - x1) / 2, yard - 0.3f, 0.3f, 0.14f, g, false);
                SlavicMerlons(m, front, -(right - x1) / 2, (right - x1) / 2, yard, 0.8f, g.Wall, g.Tint, 0.6f, 1.2f, 2.6f);
                SlavicMerlons(m, new Facade(new(right, 0, (y1 - 0.8f + end) / 2), -Vector3.UnitZ), -(y1 - 0.8f - end) / 2, (y1 - 0.8f - end) / 2, yard, 0.8f, g.Wall, g.Tint, 0.6f, 1.2f, 2.6f, false);
                break;
            }
            case 3:
            {
                float flat = Draw(rng, 7.2f, 7.8f), h = Draw(rng, 22, 25), k = 1 / MathF.Cos(MathF.PI / 8), zc = -1.6f, ring = flat + 0.45f, face = 2 * flat * MathF.Tan(MathF.PI / 8);
                m.Lathe(footing, pale, 0, zc, 8, [new((flat + (m.Far ? 0.3f : 0.75f)) * k, 0), new(flat * k, 2.8f)], false, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    Facade f = SlavicFacet(0, 2.8f, zc, flat, MathF.Tau * i / 8);
                    float high = h - 2.8f;
                    var light = new Opening(0, high * 0.18f, 0.95f, 2.6f, Head.Round) { Frame = 0.22f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.5f, Uprights = 0, Levels = 2 };
                    m.Wall(f, face, high, i % 2 == 0 ? [light, light with { Y = high * 0.45f, W = 1.15f }] : [], c.Wall, c.Tint);
                    if (i == 0) SlavicPostern(m, SlavicFacet(0, 0, zc, flat, 0), 0, 1.7f, 2.9f, 0.8f, c, -0.1f);
                    if (m.Far) continue;
                    if (m.Near) m.Slab(f, c.TrimWork, c.Trim, -face / 2, face / 2, high * 0.38f, high * 0.38f + 0.3f, 0.16f, f.Right);
                    if (i % 2 == 1) SlavicNiche(m, f, 0, high * 0.14f, face * 0.42f, high * 0.20f, SlavicArch.Keel, c);
                    if (i % 2 == 1) SlavicNiche(m, f, 0, high * 0.44f, face * 0.42f, high * 0.20f, SlavicArch.Keel, c, true, true);
                    for (int j = -1; j <= 1; j++) SlavicNiche(m, f, j * face * 0.28f, high * 0.72f, face * 0.18f, high * 0.17f, SlavicArch.Keel, c, true, j == 0);
                    SlavicTeeth(m, f, -face / 2 + 0.2f, face / 2 - 0.2f, high - 1.3f, 0.5f, c.TrimWork, c.Trim);
                }
                if (!m.Far)
                {
                    m.Lathe(c.TrimWork, c.Trim, 0, zc, 8, [new(flat * k - 0.02f, h - 0.8f), new((ring + 0.05f) * k, h - 0.35f), new((ring + 0.05f) * k, h), new(0.05f, h + 0.02f)], false, 0.5f);
                    m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(ring * k, h), new(ring * k, h + breast), new((ring - 0.55f) * k, h + breast), new((ring - 0.55f) * k, h)], false, 0.5f);
                    float wide = 2 * ring * MathF.Tan(MathF.PI / 8);
                    for (int i = 0; i < 8; i++)
                    {
                        Facade f = SlavicFacet(0, h + breast, zc, ring - 0.012f, MathF.Tau * i / 8);
                        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicMerlon(m, f, t * wide * 0.25f - 0.75f, t * wide * 0.25f + 0.75f, 0, merlon, 0.5f, c.Wall, c.Tint);
                    }
                }
                else m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(flat * k, h), new(ring * k, h), new(ring * k, h + 2.6f), new(0.05f, h + 2.61f)], false, 0.5f);
                float tip = SlavicCanopy(m, 0, zc, 8, ring - 0.1f, h, h + breast + merlon + 0.3f, Draw(rng, 13, 16), flat - 1.4f, c.Roof, 1.7f, timber);
                Flagpole(m, 0, tip - 0.1f, zc, 3, timber);
                using (m.At(0, 0, 0)) SlavicPorch(m, 0, flat + zc, 0.4f, 3.6f, 3.2f, 3.0f, look, true);
                break;
            }
            default:
            {
                float half = Draw(rng, 6.9f, 7.3f), h = Draw(rng, 18, 20), zc = -1.0f, r = 2.6f, lid = h + (m.Far ? 0 : 0.03f), o = m.Far ? 0 : 0.4f;
                SlavicDonjon(m, 0, zc, half, h, SlavicArch.Round, c, footing, pale, true);
                m.Quad(KitMaterial.Planks, boards, new(-half - o, lid, half + o + zc), new(half + o, lid, half + o + zc), new(half + o, lid, -half - o + zc), new(-half - o, lid, -half - o + zc));
                if (!m.Far) SlavicCrown(m, 0, zc, half + 0.4f, h, c.Wall, c.Tint, 0.55f, breast, merlon, 3.6f);
                SlavicSkin cap = new(KitMaterial.Plaster, Rgb(0.34f, 0.56f, 0.46f));
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float x = sx * (half + 0.55f), z = zc + sz * (half + 0.55f), high = h + (sz < 0 ? 5.5f : 3.5f);
                        // As many sides as the far dome has, or one looks up into it past the wall.
                        m.Lathe(c.Wall, c.Tint, x, z, m.Pick(16, 8, 5), m.Near ? [new(r + 0.45f, 0), new(r, 2.2f), new(r, high)] : [new(r, 0), new(r, high)], true, m.Far ? 0 : 0.5f);
                        if (!m.Far) m.Lathe(c.TrimWork, c.Trim, x, z, m.Pick(16, 8, 0), m.Near ? [new(r - 0.02f, high - 0.9f), new(r + 0.3f, high - 0.35f), new(r + 0.3f, high), new(r - 0.4f, high + 0.02f)] : [new(r - 0.02f, high - 0.7f), new(r + 0.3f, high), new(r - 0.4f, high + 0.02f)], true, 0.5f);
                        if (m.Near) m.Lathe(c.TrimWork, c.Trim, x, z, 16, [new(r - 0.02f, h * 0.55f), new(r + 0.16f, h * 0.55f + 0.2f), new(r - 0.02f, h * 0.55f + 0.4f)], true, 0.5f);
                        for (int i = 0; i < 4 && m.Near; i++)
                        {
                            float a = MathF.Atan2(sx, sz) + (i % 2 - 0.5f) * 0.785f;
                            SlavicSlit(m, SlavicFacet(x, i < 2 ? 5.5f : high - 4.4f, z, r * MathF.Cos(MathF.PI / 16), MathF.Round(a / (MathF.Tau / 16)) * MathF.Tau / 16), 0, 0, 1.3f, c);
                        }
                        SlavicCupola(m, x, high, z, r, SlavicHat.Helmet, sz < 0 ? SlavicGold : cap);
                    }
                float w = half * 0.62f, up = 5.6f;
                for (int s = 0; s < 4; s++)
                {
                    Facade f = Facade.Around(s, -w, w, zc - w, zc + w, h);
                    m.Wall(f, 2 * w, up, [], c.Wall, c.Tint, false);
                    m.Anchor("window", f.At(0, up * 0.6f, 0.1f), f.Out);
                    if (m.Far) continue;
                    for (int i = -1; i <= 1; i++) SlavicNiche(m, f, i * w * 0.62f, 1.6f, w * 0.42f, up - 2.6f, SlavicArch.Round, c, true, true);
                    SlavicCourse(m, f, w, up - 0.4f, 0.4f, 0.3f, c, s % 2 == 0);
                }
                float tip = SlavicSpire(m, 0, h + up, zc, 4, w, Draw(rng, 11, 13), 0.6f, c.Roof, 1.5f, true);
                Flagpole(m, 0, tip - 0.1f, zc, 3, timber);
                break;
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", style == 2 ? new(6.2f + s * 2.0f, 2.6f, 5.0f) : new(s * 2.4f, 2.6f, style == 4 ? 7.6f : 8.4f), Vector3.UnitZ);
        m.Mesh.Footprint = new(10.8f, 10.8f);
        return m.Mesh;
    }

    // ---- Lighthouse -------------------------------------------------------------------------------

    /// <summary>A fire of logs in an iron basket on a hearth of stone. The flames are somebody else's work.</summary>
    /// <param name="hearth">Height of the hearth above the platform at <paramref name="y"/>.</param>
    private static void SlavicBeacon(Mason m, float y, float hearth, float r)
    {
        float top = y + hearth;
        m.Anchor("beacon", new(0, top + 0.45f, 0), Vector3.UnitY);
        if (m.Far) return;
        m.Lathe(KitMaterial.Rubble, Rgb(0.8f, 0.76f, 0.72f), 0, 0, m.Pick(10, 6, 0), [new(r * 1.1f, y), new(r, top), new(0.05f, top + 0.01f)]);
        uint iron = Rgb(0.7f, 0.62f, 0.56f);
        for (int i = 0; i < 8 && m.Near; i++)
        {
            float a = MathF.Tau * i / 8;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            m.Beam(KitMaterial.Iron, iron, way * (r * 0.62f) + Vector3.UnitY * top, way * (r * 0.92f) + Vector3.UnitY * (top + 0.62f), 0.06f, 0.06f);
        }
        if (m.Near) m.Lathe(KitMaterial.Iron, iron, 0, 0, 8, [new(r * 0.84f, top + 0.40f), new(r * 0.86f, top + 0.50f), new(r * 0.78f, top + 0.50f), new(r * 0.76f, top + 0.40f), new(r * 0.84f, top + 0.40f)]);
        for (int i = 0; i < (m.Near ? 5 : 2); i++)
        {
            float a = i * 1.9f, l = r * 0.75f;
            Vector3 way = new(MathF.Sin(a) * l, 0, MathF.Cos(a) * l), up = Vector3.UnitY * (top + 0.12f + i * 0.08f);
            m.Beam(KitMaterial.Timber, Rgb(0.34f, 0.25f, 0.20f), up - way, up + way + Vector3.UnitY * 0.1f, 0.16f, 0.16f);
        }
    }

    /// <summary>
    /// A fire for ships. Even seeds: a tapering tower of logs with eight sides on a foot of boulders, the fire
    /// under a tent of planks. Odd ones: a brick tower of a Baltic harbour, the fire behind its battlements.
    /// </summary>
    private static KitMesh SlavicLighthouse(int seed, int lod)
    {
        var rng = new Rng(seed * 1709 + 5);
        var m = new Mason("slavic lighthouse", seed, lod);
        if (seed % 2 == 0)
        {
            SlavicLook look = SlavicPainted(rng);
            float r0 = Draw(rng, 3.1f, 3.5f), r1 = Draw(rng, 2.1f, 2.4f), foot = Draw(rng, 1.2f, 2.2f), h = Draw(rng, 13, 19), deck = foot + h, k = 1 / MathF.Cos(MathF.PI / 8), turn = MathF.PI / 8;
            float R(float y) => r0 + (r1 - r0) * (y - foot) / h;
            m.Lathe(KitMaterial.Rubble, Rgb(0.92f, 0.90f, 0.88f), 0, 0, m.Pick(16, 8, 8), m.Far ? [new((r0 + 0.5f) * k, 0), new((r0 - 0.05f) * k, foot + 0.1f)] : [new((r0 + 0.95f) * k, 0), new((r0 + 0.8f) * k, foot * 0.55f), new((r0 + 0.45f) * k, foot), new((r0 - 0.4f) * k, foot + 0.05f)], !m.Far, 0.5f);
            if (m.Near)
            {
                int count = (int)MathF.Round(h / 0.42f);
                for (int i = 0; i < count; i++)
                {
                    // Every log a little round, every course a little farther in.
                    float y0 = foot + h * i / count, y1 = foot + h * (i + 1) / count, mid = (y0 + y1) / 2;
                    m.Lathe(KitMaterial.Timber, Times(look.Log, (float)m.Trim.Range(0.84, 1.0)), 0, 0, 8, [new((R(y0) - 0.10f) * k, y0), new(R(mid) * k, mid), new((R(y1) - 0.10f) * k, y1)], false, 0.5f);
                }
            }
            else m.Lathe(KitMaterial.Timber, Times(look.Log, 0.86f), 0, 0, 8, [new((r0 - 0.05f) * k, foot), new((r1 - 0.05f) * k, deck)], false, 0.5f);
            for (int i = 0; i < 8 && !m.Far; i++)
            {
                // The ends of the logs where two sides are notched together.
                float a = MathF.Tau * (i + 0.5f) / 8;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), side = new(way.Z, 0, -way.X);
                int cuts = m.Pick(9, 1, 0);
                for (int j = 0; j < cuts; j++)
                {
                    float y0 = foot + (h - 0.8f) * j / cuts, y1 = foot + (h - 0.8f) * (j + 1) / cuts, w = 0.17f, reach = 0.20f + j % 2 * 0.05f;
                    Vector3 P(float y, float s, float o) => way * (R(y) * k + o) + side * s + Vector3.UnitY * y;
                    uint tint = Times(look.Log, 0.9f + j % 3 * 0.05f);
                    m.Quad(KitMaterial.Timber, Rgb(0.95f, 0.86f, 0.72f), P(y0, -w, reach), P(y0, w, reach), P(y1, w, reach), P(y1, -w, reach), side);
                    m.Quad(KitMaterial.Timber, tint, P(y0, w, reach), P(y0, w, -0.2f), P(y1, w, -0.2f), P(y1, w, reach), way);
                    m.Quad(KitMaterial.Timber, tint, P(y0, -w, -0.2f), P(y0, -w, reach), P(y1, -w, reach), P(y1, -w, -0.2f), way);
                    if (j == 0) m.Quad(KitMaterial.Timber, tint, P(y0, -w, -0.2f), P(y0, w, -0.2f), P(y0, w, reach), P(y0, -w, reach), way);
                    if (m.Near || j == cuts - 1) m.Quad(KitMaterial.Timber, tint, P(y1, -w, reach), P(y1, w, reach), P(y1, w, -0.2f), P(y1, -w, -0.2f), way);
                    if (m.Near && j > 0 && j % 2 == 1) m.Quad(KitMaterial.Timber, tint, P(y0, -w, -0.2f), P(y0, w, -0.2f), P(y0, w, reach), P(y0, -w, reach), way);
                }
            }
            // Windows up the stair, and the door above two steps.
            for (int i = 0; i < 4; i++)
            {
                float y = foot + h * (0.30f + 0.17f * i), lean = (r0 - r1) / h;
                Facade f = SlavicFacet(0, y, 0, R(y) + 0.02f, MathF.Tau * (i * 3 % 8) / 8);
                SlavicPane(m, f, 0, 0, 0.5f, 0.7f, look with { Plain = true });
            }
            var front = new Facade(new(0, 0, r0 + 0.10f), Vector3.UnitX);
            m.Anchor("door", front.At(0, foot, 0.2f), front.Out);
            if (!m.Far)
            {
                m.Slab(front, SlavicPaintwork, look.Paint, -0.72f, 0.72f, foot, foot + 2.2f, 0.12f, default, -0.4f);
                m.Quad(KitMaterial.Planks, look.Accent, front.At(-0.5f, foot + 0.05f, 0.135f), front.At(0.5f, foot + 0.05f, 0.135f), front.At(0.5f, foot + 2.0f, 0.135f), front.At(-0.5f, foot + 2.0f, 0.135f));
                int steps = m.Pick(5, 2, 0);
                for (int i = 0; i < steps; i++)
                {
                    float top = foot * (steps - i) / steps, z = r0 + 0.1f + i * 1.15f / steps;
                    m.Box(KitMaterial.Ashlar, Rgb(0.9f, 0.88f, 0.86f), new(-0.85f, 0, z), new(0.85f, top, z + 1.15f / steps), Sides.Bottom | Sides.Back, Vector3.UnitX);
                }
            }
            // The platform on its brackets.
            float wide = r1 + 1.05f, rail = 1.0f, open = Draw(rng, 3.0f, 3.5f);
            if (m.Far) m.Lathe(KitMaterial.Planks, look.Log, 0, 0, 8, [new((r1 - 0.1f) * k, deck - 0.5f), new(wide * k, deck - 0.05f), new(wide * k, deck + rail), new(0.05f, deck + rail)], false, 0.5f);
            else
            {
                m.Lathe(KitMaterial.Planks, look.Log, 0, 0, 8, [new((r1 - 0.2f) * k, deck - 0.2f), new(wide * k, deck - 0.2f), new(wide * k, deck), new(0.05f, deck + 0.01f)], false, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    float a = MathF.Tau * i / 8, b = MathF.Tau * (i + 0.5f) / 8, face = 2 * (wide - 0.1f) * MathF.Tan(MathF.PI / 8);
                    Facade f = SlavicFacet(0, deck, 0, wide - 0.1f, a);
                    if (m.Near)
                    {
                        // Flat carved balusters below a rail.
                        m.Beam(SlavicPaintwork, look.Accent, f.At(-face / 2, rail), f.At(face / 2, rail), 0.11f, 0.09f, false);
                        for (int j = 0; j < 6; j++) { float x = (j - 2.5f) * face / 6; m.Both(SlavicPaintwork, look.Paint, f.At(x - 0.1f, 0.02f), f.At(x + 0.1f, 0.02f), f.At(x + 0.1f, rail - 0.03f), f.At(x - 0.1f, rail - 0.03f)); }
                    }
                    else m.Both(SlavicPaintwork, Times(look.Paint, 0.85f), f.At(-face / 2, 0), f.At(face / 2, 0), f.At(face / 2, rail), f.At(-face / 2, rail));
                    Vector3 way = new(MathF.Sin(b), 0, MathF.Cos(b));
                    SlavicPost(m, way.X * (wide - 0.12f) * k, way.Z * (wide - 0.12f) * k, deck, open, 0.12f, look.Paint, i % 2 == 0 || m.Middle);
                    if (m.Near) m.Beam(KitMaterial.Timber, look.Log, way * R(deck - 1.5f) * k + Vector3.UnitY * (deck - 1.5f), way * (wide - 0.25f) * k + Vector3.UnitY * (deck - 0.15f), 0.18f, 0.18f, false);
                }
            }
            if (m.Far)
                for (int i = 0; i < 4; i++) m.Block(KitMaterial.Timber, look.Paint, MathF.Sin(i * 1.571f + turn) * (wide - 0.12f) * k, deck + rail, MathF.Cos(i * 1.571f + turn) * (wide - 0.12f) * k, 0.24f, open - rail, 0.24f, Sides.Bottom | Sides.Top);
            SlavicBeacon(m, deck, 0.75f, 0.75f);
            // Boards on a steep tent, with an opening under its cap for the smoke.
            SlavicSkin roof = Chance(rng, 0.5f) ? new(KitMaterial.Planks, Rgb(0.90f, 0.90f, 0.92f)) : new(KitMaterial.Planks, Rgb(0.95f, 0.74f, 0.56f));
            float tip = SlavicSpire(m, 0, deck + open, 0, 8, wide - 0.05f, Draw(rng, 5.0f, 6.6f), 0.35f, roof, 0.7f, false, true);
            Flagpole(m, 0, tip - 0.1f, 0, 1.6f, look.Log);
            m.Mesh.Footprint = new(4.4f, 4.4f);
            return m.Mesh;
        }

        {
            SlavicCoat c = SlavicGothicCoat(rng);
            // Round, or with eight sides, in two or three stages, each a hand's breadth slimmer.
            bool round = seed % 4 == 1;
            int stages = seed % 8 < 4 ? 3 : 2, sides = round ? 16 : 8;
            float r0 = round ? 3.75f : 3.64f, step = 0.38f, h = Draw(rng, 15, 21), foot = 1.6f, k = MathF.Cos(MathF.PI / (m.Far ? 8 : sides)), stage = (h - foot) / stages;
            m.Lathe(KitMaterial.Rubble, Rgb(0.94f, 0.92f, 0.90f), 0, 0, m.Far ? 8 : sides, [new((r0 + (m.Far ? 0.2f : 0.5f)) / k, 0), new(r0 / k, foot)], false, 0.5f);
            for (int t = 0; t < stages; t++)
            {
                float r = r0 - t * step, y = foot + t * stage, top = y + stage;
                m.Lathe(c.Wall, c.Tint, 0, 0, m.Far ? 8 : sides, [new(r / k, y), new(r / k, m.Far ? top : top - 0.1f)], false, 0.5f);
                if (!m.Far) m.Lathe(c.TrimWork, c.Trim, 0, 0, sides, m.Near ? [new((r - 0.02f) / k, top - 0.55f), new((r + 0.14f) / k, top - 0.4f), new((r + 0.14f) / k, top - 0.12f), new((r - step) / k, top + 0.1f)] : [new((r - 0.02f) / k, top - 0.5f), new((r + 0.12f) / k, top - 0.1f), new((r - step) / k, top + 0.1f)], false, 0.5f);
                else m.Lathe(c.TrimWork, c.Trim, 0, 0, 8, [new(r / k, top), new((r - step) / k, top + 0.1f)], false, 0.5f);
                float face = 2 * r * MathF.Tan(MathF.PI / (m.Far ? 8 : sides));
                for (int i = 0; i < sides; i++)
                {
                    Facade f = SlavicFacet(0, y, 0, r, MathF.Tau * i / sides);
                    bool pane = (i * 8 / sides + t * 3) % 4 == 0 && i % (sides / 8) == 0;
                    if (pane) m.Anchor("window", f.At(0, stage * 0.45f, 0.1f), f.Out);
                    if (round && i % 2 == 1 || t == 0 && i == 0) continue;
                    if (!round || m.Far) SlavicNiche(m, f, 0, stage * 0.16f, face * (m.Far ? 0.62f : 0.56f), stage * 0.66f, SlavicArch.Pointed, c, true, pane);
                    else SlavicNiche(m, f, 0, stage * 0.16f, face * 0.78f, stage * 0.66f, SlavicArch.Round, c, true, pane);
                }
            }
            SlavicPostern(m, SlavicFacet(0, 0, 0, r0, 0), 0, 1.25f, 2.3f, 0.62f, c, -0.1f);
            // The fighting platform, the hearth raised so that the fire looks over the merlons.
            float rt = r0 - stages * step + 0.02f, ring = rt + 0.55f, breast = 0.8f, merlon = 1.2f;
            if (m.Far) m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(rt / k, h), new(ring / k, h + 0.3f), new(ring / k, h + 1.6f), new(0.05f, h + 1.61f)], false, 0.5f);
            else
            {
                m.Lathe(c.Wall, Times(c.Tint, 0.9f), 0, 0, sides, [new(rt / k, h - 0.3f), new(ring / k, h + 0.35f), new(ring / k, h + 0.7f), new(0.05f, h + 0.71f)], false, 0.5f);
                if (round) SlavicRingCrown(m, 0, 0, ring, h + 0.7f, c, breast, merlon, 0.4f);
                else
                {
                    m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(ring / k, h + 0.7f), new(ring / k, h + 0.7f + breast), new((ring - 0.4f) / k, h + 0.7f + breast), new((ring - 0.4f) / k, h + 0.7f)], false, 0.5f);
                    float wide = 2 * ring * MathF.Tan(MathF.PI / 8);
                    for (int i = 0; i < 8; i++) SlavicMerlon(m, SlavicFacet(0, h + 0.7f + breast, 0, ring - 0.012f, MathF.Tau * i / 8), -wide * 0.29f, wide * 0.29f, 0, merlon, 0.36f, c.Wall, c.Tint);
                }
            }
            SlavicBeacon(m, h + 0.7f, 2.0f, 0.95f);
            uint timber = Rgb(0.66f, 0.54f, 0.44f);
            float px = -(ring - 0.7f) * 0.7f, pz = -(ring - 0.7f) * 0.7f;
            Flagpole(m, px, h + 0.7f, pz, 5.2f, timber);
            if (m.Near)
            {
                // The beam that hauls up the wood.
                m.Beam(KitMaterial.Timber, timber, new(ring - 0.9f, h + 0.7f, 0), new(ring - 0.9f, h + 3.4f, 0), 0.2f, 0.2f);
                m.Beam(KitMaterial.Timber, timber, new(ring - 1.6f, h + 3.2f, 0), new(ring + 1.0f, h + 3.5f, 0), 0.18f, 0.2f);
                m.Beam(KitMaterial.Rope, White, new(ring + 0.85f, h + 3.4f, 0), new(ring + 0.85f, h - 3.5f, 0), 0.04f, 0.04f, false);
            }
            m.Mesh.Footprint = new(4.4f, 4.4f);
            return m.Mesh;
        }
    }
}
