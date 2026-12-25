// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What is built round a yard: the monastery behind its white walls, and the college with its cloister.
public static partial class Architecture
{
    // ---- Walls round a yard -----------------------------------------------------------------------

    /// <summary>
    /// A wall round a yard, open in the middle of its front for the gate. The corners are left to the towers.
    /// </summary>
    /// <param name="gap">Half the width that the gate takes up.</param>
    /// <param name="merlons">A parapet with small merlons; otherwise the wall has a roof of its own.</param>
    private static void SlavicYardWall(Mason m, float hx, float hz, float h, float thick, float gap, in SlavicCoat c, bool merlons)
    {
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz);
            float w = s % 2 == 0 ? hx : hz;
            foreach (int t in (ReadOnlySpan<int>)(s == 0 ? [-1, 1] : [0]))
            {
                // They end inside the towers, before they would run into one another.
                float a = t > 0 ? gap : -w + 1.5f, b = t < 0 ? -gap : w - 1.5f, run = b - a, mid = (a + b) / 2;
                if (m.Far && merlons)
                {
                    float high = h + 0.9f;
                    m.Quad(c.Wall, c.Tint, f.At(a, 0), f.At(b, 0), f.At(b, high), f.At(a, high));
                    m.Quad(c.Wall, Times(c.Tint, 0.95f), f.At(b, 0, -thick), f.At(a, 0, -thick), f.At(a, high, -thick), f.At(b, high, -thick));
                    m.Quad(c.Wall, c.Tint, f.At(a, high), f.At(b, high), f.At(b, high, -thick), f.At(a, high, -thick), f.Right);
                    continue;
                }
                m.Quad(c.Wall, c.Tint, f.At(a, 0), f.At(b, 0), f.At(b, h), f.At(a, h));
                m.Quad(c.Wall, Times(c.Tint, 0.95f), f.At(b, 0, -thick), f.At(a, 0, -thick), f.At(a, h, -thick), f.At(b, h, -thick));
                if (merlons)
                {
                    m.Quad(KitMaterial.Cobble, Times(c.Tint, 0.95f), f.At(a, h), f.At(b, h), f.At(b, h, -thick), f.At(a, h, -thick), f.Right);
                    SlavicMerlons(m, f, a, b, h, 0.4f, c.Wall, c.Tint, 0.55f, 0.78f, 2.7f, false);
                }
                else
                {
                    // Boards or tiles in two slopes.
                    float o = m.Far ? 0 : 0.28f, up = thick * 0.62f, lift = m.Far ? 0 : 0.07f;
                    Vector3 l0 = f.At(a, h, o), l1 = f.At(b, h, o), r0 = f.At(a, h + up, -thick / 2), r1 = f.At(b, h + up, -thick / 2), k0 = f.At(a, h, -thick - o), k1 = f.At(b, h, -thick - o), y = Vector3.UnitY * lift;
                    m.Quad(c.Roof.Material, c.Roof.Tint, l0 + y, l1 + y, r1 + y, r0 + y, r0 - l0);
                    m.Quad(c.Roof.Material, c.Roof.Tint, k1 + y, k0 + y, r0 + y, r1 + y, r0 - k0);
                    if (!m.Far)
                    {
                        m.Quad(KitMaterial.Planks, Rgb(0.7f, 0.62f, 0.54f), l0, l1, l1 + y, l0 + y, f.Right);
                        m.Quad(KitMaterial.Planks, Rgb(0.7f, 0.62f, 0.54f), k1, k0, k0 + y, k1 + y, f.Right);
                        m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.54f, 0.48f), k0, k1, l1, l0, f.Right);
                    }
                }
                if (m.Far) continue;
                var g = new Facade(f.At(mid, 0), f.Right);
                if (m.Near) m.Slab(g, c.TrimWork, Times(c.Trim, 0.94f), -run / 2, run / 2, 0, 0.55f, 0.16f, f.Right);
                m.Slab(g, c.TrimWork, c.Trim, -run / 2, run / 2, h - 0.45f, h - 0.2f, 0.12f, f.Right);
                int bays = Math.Max(1, (int)MathF.Round((run - 4) / 4.2f));
                for (int i = 0; i < bays; i++)
                {
                    float x = (run - 3.4f) * ((i + 0.5f) / bays - 0.5f);
                    if (c.Brick) SlavicNiche(m, g, x, 1.1f, 1.5f, h - 2.1f, SlavicArch.Round, c, false);
                    else if (s != 2) SlavicSlit(m, g, x, h * 0.45f, 0.8f, c);
                }
            }
        }
    }

    /// <summary>
    /// A tower at the corner of a yard, eight-sided, with a tent.
    /// </summary>
    /// <param name="head">0 plain eaves, 1 a crown of small merlons, 2 an onion on the tent.</param>
    private static void SlavicYardTower(Mason m, float x, float z, float flat, float h, int head, float tent, in SlavicCoat c, SlavicSkin roof)
    {
        int sides = m.Far ? 6 : 8;
        float k = 1 / MathF.Cos(MathF.PI / sides), over = m.Far ? 0 : 0.22f;
        if (m.Far)
        {
            m.Lathe(c.Wall, c.Tint, x, z, sides, [new(flat * k, 0), new(flat * k, h)], false, 0.5f);
            m.Lathe(roof.Material, roof.Tint, x, z, sides, [new((flat + 0.02f) * k, h - 0.02f), new(0, h + tent)], false, 0.5f);
            if (head == 2) SlavicTurned(m, SlavicGold, x, h + tent * 0.9f, z, 4, [new(0.2f, 0), new(0.42f, 0.5f), new(0, 1.4f)]);
        }
        else
        {
            m.Lathe(c.Wall, c.Tint, x, z, sides, m.Middle ? [new((flat + 0.2f) * k, 0), new(flat * k, h - 0.5f)] : [new((flat + 0.28f) * k, 0), new(flat * k, 1.2f), new(flat * k, h - 0.5f)], false, 0.5f);
            m.Lathe(c.TrimWork, c.Trim, x, z, sides, m.Middle ? [new(flat * k, h - 0.5f), new((flat + over) * k, h), new((flat - 0.4f) * k, h + 0.01f)] : [new(flat * k, h - 0.5f), new((flat + over) * k, h - 0.18f), new((flat + over) * k, h), new((flat - 0.4f) * k, h + 0.01f)], false, 0.5f);
        }
        float face = 2 * flat * MathF.Tan(MathF.PI / 8);
        for (int i = 0; i < 8; i++)
        {
            Facade f = SlavicFacet(x, 0, z, flat, MathF.Tau * i / 8);
            // Only what looks out of the yard is dressed, and the corner towards it stays plain.
            bool outward = f.Out.X * x > 0.1f || f.Out.Z * z > 0.1f;
            if (i == (z > 0 ? 0 : 4)) m.Anchor("window", f.At(0, h - 1.6f, 0.1f), f.Out);
            if (m.Far || !outward) continue;
            SlavicNiche(m, f, 0, h - 2.6f, face * 0.44f, 1.6f, SlavicArch.Round, c, c.Brick, true);
            if (m.Near && i % 2 == 0) SlavicSlit(m, f, 0, h * 0.34f, 0.9f, c);
        }
        if (m.Far) return;
        if (head == 2 && m.Middle) SlavicTurned(m, SlavicGold, x, h + tent * 0.9f, z, 5, [new(0.2f, 0), new(0.42f, 0.5f), new(0, 1.4f)]);
        else if (head == 2) { SlavicTent(m, x, h + 0.08f, z, flat, tent, c, roof, 0, false, SlavicGold, 0.35f); return; }
        SlavicSpire(m, x, h + 0.02f, z, sides, flat, tent, 0.35f, roof, head == 1 ? 0.8f : 0, true);
    }

    /// <summary>A range of cells or a refectory along a wall of the yard, with its ridge along z.</summary>
    /// <param name="face">The side with the windows and the door, 1 to +x, 3 to -x.</param>
    private static void SlavicCells(Mason m, float x0, float x1, float z0, float z1, float h, int face, in SlavicCoat c, int chimneys)
    {
        float span = x1 - x0, run = z1 - z0, rise = span * 0.62f, xc = (x0 + x1) / 2;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float w = s % 2 == 0 ? span : run;
            var door = new Opening(w * 0.12f, 0, 1.25f, 2.3f, Head.Round, Fill.Door) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.4f, Tint = Rgb(0.82f, 0.56f, 0.40f), Landmark = true };
            if (s == face) SlavicChamber(m, f, w, h, 4.3f, c, false, false, false, door);
            else SlavicChamber(m, f, w, h, 3.6f, c, false, s % 2 == 1, s % 2 == 0);
            if (s % 2 == 0 && !m.Far) m.Poly(c.Wall, c.Tint, [f.At(-w / 2, h), f.At(w / 2, h), f.At(0, h + rise)]);
            if (s == 0) SlavicIconPanel(m, new Facade(f.At(0, 0), f.Right), h + 0.4f, 0.8f, c);
        }
        using (m.At(xc, 0, 0))
            m.Roof(new RoofPlan(span, z0, z1, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.4f, VergeFront = 0.2f, VergeBack = 0.2f, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
        for (int i = 0; i < chimneys; i++) Chimney(m, xc + (face == 1 ? -0.9f : 0.9f), z0 + run * (i + 0.5f) / chimneys, h + rise * 0.4f, h + rise + 0.9f, 0.7f, 0.7f, c.Wall, c.Tint);
    }

    // ---- Abbey ------------------------------------------------------------------------------------

    /// <summary>
    /// A monastery: walls round a yard, towers at the corners, the church in the middle. 0 a great church with
    /// five domes and a belfry, 1 all of logs as in the far north, 2 red brick with the bells over the gate,
    /// 3 a stone tent, 4 a white church with one dome behind walls under shingles.
    /// </summary>
    private static KitMesh SlavicAbbey(int seed, int lod)
    {
        var rng = new Rng(seed * 1907 + 41);
        var m = new Mason("slavic abbey", seed, lod);
        int style = seed % 5;
        const float hx = 21.4f, hz = 20.4f;
        SlavicSkin tent = Chance(rng, 0.5f) ? new(KitMaterial.Planks, Rgb(0.88f, 0.84f, 0.80f)) : new(KitMaterial.Slate, Rgb(1, 0.82f, 0.66f));
        if (style == 1) { SlavicPogost(m, rng, hx, hz); m.Mesh.Footprint = new(24, 23); return m.Mesh; }

        bool brick = style == 2;
        SlavicCoat c = SlavicChurchCoat(rng, brick) with { Roof = new(KitMaterial.Plaster, Rgb(0.38f, 0.54f, 0.46f)) };
        SlavicCoat wall = c with { Roof = tent };
        float h = Draw(rng, 4.2f, 5.0f), flat = Draw(rng, 2.0f, 2.25f), tower = h + Draw(rng, 2.2f, 3.4f), top = Draw(rng, 4.4f, 6.0f), gap = style == 2 ? 3.4f : 4.1f;
        SlavicYardWall(m, hx, hz, h, 1.1f, gap, wall, style != 4);
        for (int i = 0; i < 4; i++)
            SlavicYardTower(m, (i % 2 == 0 ? -1 : 1) * hx, (i < 2 ? -1 : 1) * hz, flat, tower, style switch { 0 => 1, 3 => 2, _ => 0 }, top, wall, tent);
        // The yard is paved from the gate to the church.
        if (!m.Far) m.Box(KitMaterial.Cobble, Rgb(1, 0.96f, 0.9f), new(-2.1f, 0, 4), new(2.1f, m.Near ? 0.06f : 0.02f, hz - 1.2f), m.Near ? Sides.Bottom | Sides.Back : ~Sides.Top, Vector3.UnitZ);

        switch (style)
        {
            case 0:
            {
                SlavicCoat great = c with { Dome = Chance(rng, 0.5f) ? SlavicGold : new(KitMaterial.Plaster, Rgb(0.13f, 0.27f, 0.60f), false, SlavicGoldTint) };
                const float half = 6.4f, z0 = -13.0f, z1 = 0.8f, zc = (z0 + z1) / 2;
                float up = Draw(rng, 10.2f, 11.4f), r = 1.95f;
                SlavicCube(m, -half, half, z0, z1, 0, up, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], SlavicArch.Round, great, false, false, 1, 2.4f, true);
                SlavicTurret(m, 0, up + 2.2f, zc, r, r * 1.8f, 2.0f, SlavicHat.Onion, SlavicGold, great, 6, false);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) SlavicTurret(m, sx * half * 0.60f, up + 1.0f, zc + sz * 4.3f, r * 0.555f, r * 1.4f, 1.6f, SlavicHat.Onion, great.Dome, great, 5, false);
                SlavicApse(m, 0, z0 - 0.2f, half * 0.40f, up * 0.7f, 3, false, great);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (m.Near) SlavicApse(m, s * half * 0.68f, z0 + 0.1f, half * 0.25f, up * 0.62f, 0, false, great);
                using (m.At(0, 0, z1)) SlavicVestibule(m, 0, 2.2f, 3.4f, 4.4f, great);
                SlavicBelfry(m, -13.6f, 9.6f, 2.9f, 9.8f, 0, 3.8f, 6.9f, c, tent, false, true);
                SlavicCells(m, 14.2f, hx - 1.1f, -13.5f, 10.5f, 3.9f, 3, c, 2);
                SlavicGoldenGate(m, hz - 0.5f, gap, 2.5f, h + 1.9f, 3.6f, 4.6f, 0, 0, SlavicArch.Round, SlavicHat.Onion, SlavicGold, c, true);
                break;
            }
            case 2:
            {
                using (m.At(3.2f, 0, -5.0f)) SlavicWhiteChurch(m, rng, true);
                SlavicBelfry(m, 0, hz - 0.6f, gap, 9.4f, 0, 4.0f, 9.6f, c, tent, true, true);
                SlavicCells(m, -hx + 1.1f, -14.4f, -15.0f, 12.5f, 4.0f, 1, c, 3);
                break;
            }
            case 3:
            {
                SlavicTentChapel(m, rng, 0, -7.4f, c, brick);
                SlavicCells(m, 14.4f, hx - 1.1f, -14.0f, 11.0f, 3.9f, 3, c, 2);
                using (m.At(-13.4f, 0, -2.0f)) SlavicSmallChurch(m, 2.72f, 5.6f, c, SlavicPaintedDome(rng));
                SlavicGoldenGate(m, hz - 0.5f, gap, 2.5f, h + 1.9f, 3.6f, 4.6f, 0, 0, SlavicArch.Keel, SlavicHat.Onion, SlavicGold, c, true);
                break;
            }
            default:
            {
                using (m.At(-2.6f, 0, -5.4f)) SlavicWhiteChurch(m, rng, false);
                SlavicCells(m, 13.8f, hx - 1.1f, -15.0f, 8.5f, 4.2f, 3, wall, 2);
                SlavicBelfry(m, -14.4f, 9.4f, 2.7f, 7.4f, 2.6f, 3.4f, 5.6f, c, tent, false, false);
                SlavicGoldenGate(m, hz - 0.5f, gap, 2.5f, h + 1.9f, 3.6f, 4.6f, 0, 0, SlavicArch.Round, SlavicHat.Helmet, new(KitMaterial.Plaster, Rgb(0.42f, 0.47f, 0.54f)), wall, true);
                break;
            }
        }
        m.Mesh.Footprint = new(24, 23);
        return m.Mesh;
    }

    /// <summary>A small church with one dome round the origin, its door to the front.</summary>
    private static void SlavicSmallChurch(Mason m, float half, float h, in SlavicCoat c, SlavicSkin dome)
    {
        SlavicCube(m, -half, half, -half, half, 0, h, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], c.Brick ? SlavicArch.Keel : SlavicArch.Round, c, false, false, 1, 1.0f);
        float r = half * 0.40f;
        if (!m.Far) SlavicApse(m, 0, -half - 0.1f, half * 0.55f, h * 0.68f, 1, false, c);
        else m.Anchor("window", SlavicFacet(0, 0, -half - 0.1f, half * 0.55f + 0.2f, MathF.PI).At(0, h * 0.68f * 0.51f), -Vector3.UnitZ);
        SlavicTurret(m, 0, h + 0.9f, 0, r, r * 1.9f, 0.9f, SlavicHat.Onion, dome, c, 6, false);
        SlavicVestibule(m, half, 1.5f, 2.6f, 3.2f, c);
    }

    /// <summary>A church whose whole height is one tent of stone, over rows of keels.</summary>
    private static void SlavicTentChapel(Mason m, Rng rng, float x, float z, SlavicCoat c, bool brick)
    {
        using var at = m.At(x, 0, z);
        const float half = 4.9f;
        float h = Draw(rng, 7.2f, 8.4f), flat = 3.95f, oct = Draw(rng, 4.2f, 5.2f), k = 1 / MathF.Cos(MathF.PI / 8), y = h + 1.9f, face = 2 * flat * MathF.Tan(MathF.PI / 8);
        SlavicCube(m, -half, half, -half, half, 0, h, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], SlavicArch.Keel, c, false, false, 1, 2.2f);
        // A ring of keels leads over to the octagon.
        if (m.Near)
        {
            float ring = flat + 0.45f;
            m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(ring * k, h), new(ring * k, y), new((flat - 0.2f) * k, y + 0.01f)], false, 0.5f);
            for (int i = 0; i < 8; i++) SlavicKokoshnik(m, SlavicFacet(0, y + 0.02f, 0, ring + 0.12f, MathF.Tau * i / 8), 0, 0, face * 0.98f, face * 0.62f, SlavicArch.Keel, 0.9f, c, c.Tint);
        }
        m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(flat * k, m.Near ? y : h), new(flat * k, y + oct)], false, 0.5f);
        for (int i = 0; i < 8; i++)
        {
            Facade f = SlavicFacet(0, y, 0, flat, MathF.Tau * i / 8);
            if (i % 2 == 0) m.Anchor("window", f.At(0, oct * 0.62f, 0.1f), f.Out);
            if (m.Far) continue;
            SlavicNiche(m, f, 0, oct * 0.42f, face * 0.36f, oct * 0.44f, SlavicArch.Round, c, true, i % 2 == 0);
        }
        if (!m.Far) m.Lathe(c.TrimWork, c.Trim, 0, 0, 8, [new(flat * k - 0.02f, y + oct - 0.6f), new((flat + 0.3f) * k, y + oct - 0.3f), new((flat + 0.3f) * k, y + oct), new((flat - 0.3f) * k, y + oct + 0.03f)], false, 0.5f);
        SlavicSkin stone = brick ? new(KitMaterial.Brick, c.Tint) : new(KitMaterial.Plaster, Rgb(0.98f, 0.96f, 0.90f));
        SlavicTent(m, 0, y + oct + 0.08f, 0, flat, Draw(rng, 11.5f, 14), c with { Trim = brick ? c.Trim : Rgb(1, 0.84f, 0.60f) }, stone, 2, true, SlavicGold, 0.42f);
        SlavicApse(m, 0, -half - 0.1f, 2.6f, h * 0.72f, 3, false, c);
        // Porches with barrels on three sides, small chapels between them and the altar.
        SlavicVestibule(m, half, 1.9f, 3.0f, 3.7f, c);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            using (m.At(s * half, 0, 0, s * QuarterTurn)) SlavicVestibule(m, 0, 1.6f, 1.9f, 3.4f, c);
    }

    /// <summary>A churchyard of the north: two churches of logs, summer and winter, behind a wall of logs.</summary>
    private static void SlavicPogost(Mason m, Rng rng, float hx, float hz)
    {
        SlavicSkin scales = SlavicShingle(rng), boards = new(KitMaterial.Planks, Rgb(0.90f, 0.88f, 0.86f));
        SlavicLook look = SlavicChurchLook(rng, boards) with { Thick = 0.5f };
        const float foot = 0.45f, gap = 3.2f, thick = 0.9f;
        float h = Draw(rng, 2.7f, 3.2f), tower = Draw(rng, 5.0f, 6.0f), tent = Draw(rng, 4.2f, 5.4f);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz);
            float w = s % 2 == 0 ? hx : hz;
            foreach (int t in (ReadOnlySpan<int>)(s == 0 ? [-1, 1] : [0]))
            {
                float a = t > 0 ? gap : -w + 1.4f, b = t < 0 ? -gap : w - 1.4f, run = b - a, mid = (a + b) / 2;
                var g = new Facade(f.At(mid, foot), f.Right);
                float low = m.Far ? 0 : foot;
                if (!m.Far)
                {
                    m.Quad(look.Base, look.BaseTint, f.At(a, 0), f.At(b, 0), f.At(b, foot), f.At(a, foot));
                    m.Quad(look.Base, look.BaseTint, f.At(a, foot), f.At(b, foot), f.At(b, foot, -0.13f), f.At(a, foot, -0.13f), f.Right);
                    m.Quad(look.Base, look.BaseTint, f.At(b, 0, -thick), f.At(a, 0, -thick), f.At(a, foot, -thick), f.At(b, foot, -thick));
                }
                SlavicLogs(m, g, run, h, [], look, 0, down: foot);
                m.Quad(KitMaterial.Timber, Times(look.Log, 0.8f), f.At(b, low, -thick), f.At(a, low, -thick), f.At(a, foot + h, -thick), f.At(b, foot + h, -thick), f.Right);
                float o = m.Far ? 0 : 0.35f, y = foot + h, up = 0.75f;
                Vector3 l0 = f.At(a, y, o), l1 = f.At(b, y, o), r0 = f.At(a, y + up, -thick / 2), r1 = f.At(b, y + up, -thick / 2), k0 = f.At(a, y, -thick - o), k1 = f.At(b, y, -thick - o);
                m.Quad(boards.Material, boards.Tint, l0, l1, r1, r0, r0 - l0);
                m.Quad(boards.Material, boards.Tint, k1, k0, r0, r1, r0 - k0);
                if (!m.Far) m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.54f, 0.48f), k0, k1, l1, l0, f.Right);
            }
        }
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1 : 1) * hx, z = (i < 2 ? -1 : 1) * hz;
            const float flat = 2.1f;
            float k = 1 / MathF.Cos(MathF.PI / 8);
            if (m.Far)
            {
                float q = 1 / MathF.Cos(MathF.PI / 5);
                m.Lathe(KitMaterial.Timber, Times(look.Log, 0.86f), x, z, 5, [new(flat * q, 0), new(flat * q, tower)], false, 0.5f);
                m.Lathe(boards.Material, boards.Tint, x, z, 5, [new((flat + 0.02f) * q, tower - 0.02f), new(0, tower + tent)], false, 0.5f);
            }
            else
            {
                m.Lathe(look.Base, look.BaseTint, x, z, 8, [new((flat - 0.08f) * k, 0), new((flat - 0.08f) * k, foot + 0.05f)], false, 0.5f);
                SlavicEight(m, x, z, flat, foot, tower, look, m.Near);
                SlavicSpire(m, x, tower, z, 8, flat, tent, 0.5f, boards, 0.7f);
            }
            Facade f = SlavicFacet(x, 0, z, flat, z > 0 ? 0 : MathF.PI);
            SlavicPane(m, f, 0, tower - 1.5f, 0.55f, 0.6f, look);
        }
        // The gate: a tower of logs with the bells under its tent.
        {
            const float half = 3.3f;
            float low = 3.9f, z = hz - 0.4f, deck = low + 1.5f, bells = 2.6f;
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                SlavicRoom(m, t > 0 ? 1.7f : -half, t > 0 ? half : -1.7f, z - 2.2f, z + 2.2f, 0, low, look, 0, _ => [], true);
            SlavicRoom(m, -half - 0.02f, half + 0.02f, z - 2.22f, z + 2.22f, low, deck, look, 0, _ => []);
            m.Quad(KitMaterial.Planks, look.Log, new(-1.75f, low, z - 2.1f), new(1.75f, low, z - 2.1f), new(1.75f, low, z + 2.1f), new(-1.75f, low, z + 2.1f), Vector3.UnitZ);
            // Frames at the corners of the way close the joints between the logs.
            for (int i = 0; i < 4 && !m.Far; i++) m.Block(KitMaterial.Timber, look.Log, (i % 2 == 0 ? -1 : 1) * 1.79f, 0, z + (i < 2 ? -1 : 1) * 2.12f, 0.25f, low, 0.25f, Sides.Bottom | Sides.Top);
            // The floor of the bells ends where the logs do.
            float sunk = m.Pick(11, 7, 0) * 0.01f, floor = deck + m.Pick(13, 0, 0) * 0.01f;
            m.Quad(KitMaterial.Planks, look.Log, new(-half + sunk, floor, z + 2.2f - sunk), new(half - sunk, floor, z + 2.2f - sunk), new(half - sunk, floor, z - 2.2f + sunk), new(-half + sunk, floor, z - 2.2f + sunk), Vector3.UnitZ);
            if (m.Far) m.Box(KitMaterial.Timber, Times(look.Log, 0.4f), new(-half + 0.3f, deck, z - 1.9f), new(half - 0.3f, deck + bells, z + 1.9f), Sides.Bottom | Sides.Top);
            foreach (int sx in (ReadOnlySpan<int>)(m.Far ? [] : [-1, 1]))
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    m.Block(KitMaterial.Timber, look.Log, sx * (half - 0.3f), deck, z + sz * 1.9f, 0.32f, bells, 0.32f, Sides.Bottom | Sides.Top);
            using (m.At(0, 0, z))
            {
                // A roof longer than it is deep, with its tent in the middle.
                float y = deck + bells;
                m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.54f, 0.48f), new(-half - 0.4f, y, -2.6f), new(half + 0.4f, y, -2.6f), new(half + 0.4f, y, 2.6f), new(-half - 0.4f, y, 2.6f), Vector3.UnitX);
                m.Taper(boards.Material, boards.Tint, 0, y, 0, 2 * half + 0.8f, 5.2f, 2.0f, 2.0f, 2.2f, false);
                m.Block(KitMaterial.Planks, Times(look.Log, 0.95f), 0, y + 2.0f, 0, 1.9f, 1.0f, 1.9f, Sides.Bottom);
                SlavicSpire(m, 0, y + 3.0f, 0, 4, 0.95f, 3.4f, 0.3f, boards);
                SlavicPoppy(m, 0, y + 6.0f, 0, 0.36f, 0.4f, look, SlavicGold);
                if (m.Near)
                {
                    int from = m.Mesh.Vertices.Count;
                    for (int i = -1; i <= 1; i++)
                    {
                        float r = i == 0 ? 0.55f : 0.34f, b = y - 0.35f;
                        m.Lathe(KitMaterial.Plaster, Rgb(0.62f, 0.44f, 0.20f), i * 1.5f, 0, 9, [new(0.02f, b - r * 1.75f), new(r, b - r * 1.8f), new(r * 0.62f, b - r * 0.9f), new(0.02f, b)]);
                        m.Beam(KitMaterial.Timber, look.Log, new(i * 1.5f, b - 0.1f, 0), new(i * 1.5f, y, 0), 0.08f, 0.08f, false);
                    }
                    SlavicSheen(m, from);
                }
            }
            m.Anchor("door", new(0, 0, z + 2.2f), Vector3.UnitZ);
            SlavicIcon(m, new Facade(new(0, 0, z + 2.22f), Vector3.UnitX), low + 0.2f, 0.75f, 1.15f, SlavicChurchCoat(rng, false));
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(t * 2.1f, 2.5f, z + 2.7f), Vector3.UnitZ);
        }
        using (m.At(-9.2f, 0, -2.6f)) SlavicManyDomed(m, rng);
        using (m.At(9.6f, 0, -4.2f)) SlavicTented(m, rng);
    }

    // ---- College ----------------------------------------------------------------------------------

    /// <summary>
    /// The court of a college: arches of brick below, a wooden gallery above under the eaves, on all four sides.
    /// </summary>
    /// <param name="hx">Half the open court, up to the front of the arches.</param>
    /// <param name="deep">From the arches to the wall behind them.</param>
    private static void SlavicCloister(Mason m, float hx, float hz, float deep, float low, float high, float eaves, in SlavicCoat c, in SlavicLook look, float pitch)
    {
        SlavicLook l = look;
        const float thick = 0.45f;
        float deck = low + 0.25f, y = deck + high;
        for (int s = 0; s < 4; s++)
        {
            Facade outer = Facade.Around(s, -hx, hx, -hz, hz);
            // The side of the court that looks at the visitor from there.
            var f = new Facade(outer.At(0, 0), -outer.Right);
            var back = new Facade(outer.At(0, 0, deep), -outer.Right);
            float half = s % 2 == 0 ? hx : hz, wide = 2 * half, run = wide + 2 * deep;
            int bays = Math.Max(2, (int)MathF.Round(wide / pitch));
            float bay = wide / bays;
            var arch = new Opening(0, 0, bay - 0.62f, low - 0.45f, Head.Pointed, Fill.Open) { Frame = 0, Depth = thick };
            if (m.Near)
            {
                List<Opening> holes = Row(bays, wide, arch);
                m.Wall(f, wide, low, holes, c.Wall, c.Tint, false);
                m.Wall(new Facade(f.At(0, 0, -thick), -f.Right), wide + 2 * thick, low, holes.Select(a => a with { X = -a.X, Depth = 0 }).ToList(), c.Wall, Times(c.Tint, 0.85f), false);
                foreach (Opening o in holes) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Pointed, o.W, o.W * 0.8f, 3), o.X, o.Spring, 0), 0.15f, 0.08f, c.TrimWork, c.Trim, 0, 1);
            }
            else m.Wall(f, wide, low, m.Far ? [] : Row(bays, wide, arch with { Fill = Fill.Dark }), c.Wall, c.Tint, false);
            if (m.Far) m.Quad(KitMaterial.Iron, Rgb(0.26f, 0.23f, 0.22f), f.At(-half + 0.6f, 0, 0.02f), f.At(half - 0.6f, 0, 0.02f), f.At(half - 0.6f, low * 0.68f, 0.02f), f.At(-half + 0.6f, low * 0.68f, 0.02f));

            // The wall behind: doors below, windows to the gallery above.
            var glass = new Opening(0, deck + 0.75f, 0.9f, 1.4f, Head.Pointed) { Frame = 0.15f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.25f };
            m.Wall(back, run, eaves, Row(bays, wide, glass), c.Wall, c.Tint);
            for (int i = 0; i < bays && !m.Far; i += 2)
            {
                float x = wide * ((i + 0.5f) / bays - 0.5f);
                m.Slab(back, c.TrimWork, c.Trim, x - 0.75f, x + 0.75f, 0, 2.5f, 0.1f);
                m.Quad(KitMaterial.Planks, Rgb(0.8f, 0.56f, 0.42f), back.At(x - 0.55f, 0.04f, 0.115f), back.At(x + 0.55f, 0.04f, 0.115f), back.At(x + 0.55f, 2.2f, 0.115f), back.At(x - 0.55f, 2.2f, 0.115f));
            }

            // The gallery: its floor, boarded breast, posts with braces, and its roof.
            Vector3 P(float x, float yy, float z) => f.At(x, yy, z);
            float o0 = m.Far ? 0 : 0.35f;
            m.Quad(KitMaterial.Timber, l.Log, P(-half - 0.001f, low, 0.02f), P(half, low, 0.02f), P(half, deck, 0.02f), P(-half, deck, 0.02f), f.Right);
            if (m.Far)
            {
                m.Quad(KitMaterial.Planks, Times(l.Log, 0.9f), P(-half, deck, 0.02f), P(half, deck, 0.02f), P(half, deck + 0.95f, 0.02f), P(-half, deck + 0.95f, 0.02f));
                m.Quad(KitMaterial.Iron, Rgb(0.26f, 0.23f, 0.22f), P(-half, deck + 0.95f, -0.01f), P(half, deck + 0.95f, -0.01f), P(half, y, -0.01f), P(-half, y, -0.01f));
            }
            else
            {
                m.Quad(KitMaterial.Planks, l.Log, P(-half + 0.02f, deck, 0.02f), P(half - 0.02f, deck, 0.02f), P(half + deep, deck, -deep), P(-half - deep, deck, -deep), f.Right);
                m.Both(KitMaterial.Planks, Times(l.Log, 0.92f), P(-half, deck, 0), P(half, deck, 0), P(half, deck + 0.95f, 0), P(-half, deck + 0.95f, 0));
                m.Beam(KitMaterial.Timber, l.Log, P(-half + 0.09f, deck + 0.98f, 0), P(half - 0.09f, deck + 0.98f, 0), 0.16f, 0.1f, false);
                m.Beam(KitMaterial.Timber, l.Log, P(-half + 0.1f, y - 0.1f, 0), P(half - 0.1f, y - 0.1f, 0), 0.18f, 0.2f, false);
                for (int i = 0; i < bays; i++)
                {
                    float x = -half + i * bay;
                    Vector3 at = P(x, 0, 0);
                    m.Block(KitMaterial.Timber, l.Log, at.X, deck, at.Z, 0.2f, high - 0.18f, 0.2f, Sides.Bottom | Sides.Top);
                    if (!m.Near) continue;
                    m.Beam(KitMaterial.Timber, l.Log, P(x + 0.05f, y - 0.85f, 0), P(x + 0.7f, y - 0.18f, 0), 0.09f, 0.12f, false);
                    m.Beam(KitMaterial.Timber, l.Log, P(x + bay - 0.05f, y - 0.85f, 0), P(x + bay - 0.7f, y - 0.18f, 0), 0.09f, 0.12f, false);
                }
            }
            float rise = Math.Min(deep * 0.55f, eaves - y - 0.1f), fall = rise * o0 / deep;
            Vector3 a0 = P(-half + o0, y - fall, o0), b0 = P(half - o0, y - fall, o0), b1 = P(half + deep, y + rise, -deep), a1 = P(-half - deep, y + rise, -deep), t = Vector3.UnitY * (m.Far ? 0 : 0.08f);
            m.Quad(c.Roof.Material, c.Roof.Tint, a0 + t, b0 + t, b1 + t, a1 + t, P(0, y + rise, -deep) - P(0, y - fall, o0));
            if (m.Far) continue;
            m.Quad(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), a1, b1, b0, a0, f.Right);
            m.Quad(KitMaterial.Planks, Rgb(0.72f, 0.62f, 0.5f), a0, b0, b0 + t, a0 + t, f.Right);
        }
        m.Quad(KitMaterial.Cobble, White, new(-hx, 0.02f, hz), new(hx, 0.02f, hz), new(hx, 0.02f, -hz), new(-hx, 0.02f, -hz));
        // The well.
        if (m.Far) return;
        float wx = hx * 0.45f, wz = -hz * 0.3f;
        m.Lathe(KitMaterial.Ashlar, White, wx, wz, m.Pick(10, 6, 0), [new(0.95f, 0.02f), new(0.95f, 0.9f), new(0.7f, 0.9f), new(0.7f, 0.3f)], true);
        m.Lathe(KitMaterial.Iron, Rgb(0.2f, 0.22f, 0.25f), wx, wz, m.Pick(10, 6, 0), [new(0.7f, 0.3f), new(0.03f, 0.301f)], true);
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, l.Log, wx + s * 0.85f, 0.85f, wz, 0.16f, 1.7f, 0.16f, Sides.Bottom);
        SlavicHood(m, wx, 2.35f, 1.2f, 0.8f, wz - 0.8f, wz + 0.8f, c.Roof, l.Log);
    }

    /// <summary>
    /// A college as in Krakow: four wings of brick with stepped gables round a court with a cloister. 0 two gables
    /// to the street and an oriel over the gate, 1 a tower at the corner, 2 a great gable over the gate,
    /// 3 a white school of the brotherhoods with keeled gables and a chapel's dome on its ridge.
    /// </summary>
    private static KitMesh SlavicCollege(int seed, int lod)
    {
        var rng = new Rng(seed * 1997 + 43);
        var m = new Mason("slavic college", seed, lod);
        int style = seed % 4;
        SlavicCoat c = SlavicGothicCoat(rng);
        if (style == 3) c = c with { Wall = KitMaterial.Plaster, Tint = SlavicWhite, TrimWork = KitMaterial.Plaster, Trim = Choose(rng, [Rgb(1, 0.86f, 0.66f), Rgb(0.80f, 0.88f, 0.94f)]), Roof = new(KitMaterial.Plaster, Rgb(0.36f, 0.55f, 0.46f)) };
        SlavicLook look = SlavicPainted(rng) with { Roof = c.Roof };
        const float hx = 18.2f, hz = 17.0f, wing = 7.6f, deep = 2.4f;
        float h = Draw(rng, 8.6f, 9.6f), rise = Draw(rng, 6.4f, 7.4f), lower = h - 1.3f;
        SlavicArch head = style == 3 ? SlavicArch.Keel : SlavicArch.Pointed;
        bool pins = style != 3;

        SlavicHall(m, -hx, hx, -hz, hz, h, style == 1 ? 5.4f : 4.7f, c, 0, style == 2 ? 0 : -1);
        SlavicCloister(m, hx - wing - deep, hz - wing - deep, deep, 3.7f, 2.4f, h, c, look, 2.9f);

        // Wings to the sides from front to back with gables at both ends; between them those of the front and back.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            using (m.At(s * (hx - wing / 2), 0, 0))
            {
                m.Roof(new RoofPlan(wing, -hz + 0.3f, hz - 0.3f, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.35f, VergeBack = 0, VergeFront = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
                SlavicCrowGable(m, new Facade(new(0, 0, hz), Vector3.UnitX), wing, h, rise, 5, 0.45f, c, pins, head, true);
                SlavicCrowGable(m, new Facade(new(0, 0, -hz), -Vector3.UnitX), wing, h, rise, m.Far ? 3 : 5, 0.45f, c, false, head, false);
            }
        float between = hx - wing + 0.05f, ridge = rise * 0.86f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            using (m.At(0, 0, s * (hz - wing / 2), QuarterTurn))
                m.Roof(new RoofPlan(wing, -between, between, h, ridge) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.35f, VergeBack = 0, VergeFront = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
        SlavicValleys(m, hx, hz, wing, between, h, rise, ridge, c.Roof);
        if (m.Far)
            for (int s = 0; s < 4; s++)
            {
                // What is left of the windows from afar: a light course and a row of dark spots over it.
                Facade f = Facade.Around(s, -hx, hx, -hz, hz);
                float w = s % 2 == 0 ? hx : hz;
                m.Quad(c.TrimWork, c.Trim, f.At(-w, h * 0.33f, 0.02f), f.At(w, h * 0.33f, 0.02f), f.At(w, h * 0.38f, 0.02f), f.At(-w, h * 0.38f, 0.02f));
                for (int i = -2; i <= 2; i++)
                    if (i != 0 || s != 0) m.Quad(KitMaterial.Iron, Rgb(0.26f, 0.23f, 0.22f), f.At(i * w * 0.38f - 0.8f, h * 0.42f, 0.02f), f.At(i * w * 0.38f + 0.8f, h * 0.42f, 0.02f), f.At(i * w * 0.38f + 0.8f, h * 0.76f, 0.02f), f.At(i * w * 0.38f - 0.8f, h * 0.76f, 0.02f));
            }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Chimney(m, s * (hx - wing / 2 + 1.3f), -hz * 0.35f, h + rise * 0.5f, h + rise + 1.0f, 0.8f, 0.8f, c.Wall, c.Tint);
            Chimney(m, s * between * 0.5f, -hz + wing / 2 + 1.2f, h + ridge * 0.5f, h + ridge + 0.9f, 0.8f, 0.8f, c.Wall, c.Tint);
        }

        var front = new Facade(new(0, 0, hz), Vector3.UnitX);
        switch (style)
        {
            case 0:
                SlavicOriel(m, front, h * 0.38f, 2.2f, h * 0.46f, c);
                // A slim turret for the bell that rings the lessons.
                SlavicRidgeTurret(m, 0, hz - wing / 2, h + ridge - 0.5f, 0.8f, 2.4f, 4.4f, c);
                break;
            case 1:
            {
                SlavicTownTower(m, -hx + 3.0f, hz - 3.0f, 3.3f, h + 1, h + Draw(rng, 9, 11.5f), Chance(rng, 0.5f) ? 2 : 0, c, c.Roof, false);
                SlavicOriel(m, front, h * 0.38f, 2.2f, h * 0.46f, c);
                break;
            }
            case 2:
            {
                // The gable of the great hall stands over the arcade.
                const float w = 9.4f;
                using (m.At(0, 0, 0))
                    m.Roof(new RoofPlan(w, hz - wing, hz - 0.3f, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.05f, VergeBack = 0, VergeFront = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
                SlavicCrowGable(m, front, w, h, rise, 7, 0.5f, c, true, SlavicArch.Pointed, true);
                break;
            }
            default:
                SlavicTurret(m, 0, h + ridge + 0.6f, hz - wing / 2, 1.15f, 2.4f, 2.2f, SlavicHat.Onion, SlavicGold, c, 6, false);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicTurret(m, s * (hx - wing / 2), h + rise + 0.3f, 0, 0.7f, 1.6f, 1.6f, SlavicHat.Onion, SlavicPaintedDome(rng), c, 4, false);
                SlavicOriel(m, front, h * 0.38f, 2.2f, h * 0.46f, c);
                break;
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Anchor("torch", new(s * 2.2f, 2.6f, hz + 0.45f), Vector3.UnitZ);
            if (m.Near) m.Beam(KitMaterial.Iron, White, new(s * 2.2f, 2.1f, hz), new(s * 2.2f, 2.5f, hz + 0.45f), 0.07f, 0.07f);
        }
        m.Mesh.Footprint = new(19, 18);
        return m.Mesh;
    }

    /// <summary>
    /// Four wings round a court: where the roofs of front and back run into the higher ones at the sides, the
    /// corners between their ends and the valley.
    /// </summary>
    /// <param name="end">Where the roofs of front and back stop, from the middle.</param>
    private static void SlavicValleys(Mason m, float hx, float hz, float wing, float end, float h, float rise, float ridge, SlavicSkin skin)
    {
        // Both lie on their rafters by the thickness of the tiles; see Mason.Roof.
        float half = wing / 2;
        float Lift(float up) => 0.12f * MathF.Sqrt(1 + up * up / (half * half));
        float top = h + ridge + Lift(ridge), meet = hx - half - half * (1 - (top - h - Lift(rise)) / rise);
        float low = h + rise * (1 - (hx - half - end) / half) + Lift(rise), reach = half * (top - low) / ridge;
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                {
                    float zc = sz * (hz - half);
                    Vector3 a = new(sx * end, top - 0.01f, zc), b = new(sx * meet, top - 0.01f, zc), foot = new(sx * end, low - 0.01f, zc + e * reach);
                    m.Poly(skin.Material, skin.Tint, sx * e > 0 ? [a, foot, b] : [a, b, foot], a - foot);
                }
    }

    /// <summary>An oriel: three sides of an octagon hung on the wall, the apse of the chapel within.</summary>
    private static void SlavicOriel(Mason m, in Facade f, float y, float w, float h, in SlavicCoat c)
    {
        float flat = w / 2, k = 1 / MathF.Cos(MathF.PI / 8), face = 2 * flat * MathF.Tan(MathF.PI / 8);
        Vector3 at = f.At(0, 0, 0.1f);
        int sides = 8;
        m.Lathe(c.Wall, c.Tint, at.X, at.Z, sides, m.Far ? [new(0.05f, y - 1.2f), new(flat * k, y), new(flat * k, y + h)] : [new(0.05f, y - 1.5f), new(flat * 0.6f * k, y - 0.9f), new(flat * k, y - 0.2f), new(flat * k, y + h)], false, 0.5f);
        m.Lathe(c.Dome.Material, c.Dome.Tint, at.X, at.Z, sides, m.Far ? [new(flat * k, y + h), new(0.05f, y + h + 2.6f)] : [new((flat - 0.1f) * k, y + h - 0.03f), new((flat + 0.2f) * k, y + h - 0.04f), new((flat + 0.2f) * k, y + h + 0.05f), new(0.05f, y + h + 2.8f)], false, 0.5f);
        for (int i = 0; i < 8; i++)
        {
            Facade g = SlavicFacet(at.X, y, at.Z, flat, MathF.Tau * i / 8);
            if (Vector3.Dot(g.Out, f.Out) < -0.1f) continue;
            if (i == 0) m.Anchor("window", g.At(0, h * 0.5f, 0.1f), g.Out);
            if (Vector3.Dot(g.Out, f.Out) > 0.3f) SlavicNiche(m, g, 0, h * 0.16f, face * 0.62f, h * 0.70f, SlavicArch.Pointed, c, true, true);
        }
        if (!m.Far) m.Lathe(c.TrimWork, c.Trim, at.X, at.Z, sides, [new(flat * k, y - 0.2f), new((flat + 0.12f) * k, y - 0.12f), new((flat + 0.12f) * k, y + 0.05f), new(flat * k - 0.02f, y + 0.12f)], false, 0.5f);
    }

    /// <summary>A slim turret astride a ridge.</summary>
    private static void SlavicRidgeTurret(Mason m, float x, float z, float foot, float r, float h, float point, in SlavicCoat c)
    {
        m.Lathe(c.Dome.Material, c.Dome.Tint, x, z, m.Pick(6, 6, 4), m.Far ? [new(r, foot), new(r, foot + h), new(0, foot + h + point)] : [new(r, foot), new(r * 0.92f, foot + h), new(r * 1.35f, foot + h - 0.06f), new(r * 0.6f, foot + h + point * 0.3f), new(0.03f, foot + h + point)], false);
        for (int i = 0; i < 6 && !m.Far; i++)
        {
            Facade f = SlavicFacet(x, foot, z, r * 0.92f * MathF.Cos(MathF.PI / 6), MathF.Tau * (i + 0.5f) / 6);
            m.Quad(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), f.At(-r * 0.25f, h * 0.45f, 0.05f), f.At(r * 0.25f, h * 0.45f, 0.05f), f.At(r * 0.25f, h * 0.85f, 0.05f), f.At(-r * 0.25f, h * 0.85f, 0.05f));
        }
        Flagpole(m, x, foot + h + point - 0.1f, z, 1.6f, White);
    }
}
