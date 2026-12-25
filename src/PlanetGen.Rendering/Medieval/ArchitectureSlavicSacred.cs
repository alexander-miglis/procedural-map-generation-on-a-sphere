// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the Slavs pray: cathedrals with a crowd of domes, wooden churches, white chapels, abbeys.
public static partial class Architecture
{
    // ---- Parts of a stone church ------------------------------------------------------------------

    /// <summary>
    /// The body of a church: walls in bays between flat strips, every bay ending in a gable of its own,
    /// and behind the gables the vaults themselves for a roof.
    /// </summary>
    /// <param name="across">Shares of the width the bays of the front and back take, and <paramref name="along"/> those of the sides, back to front.</param>
    /// <param name="portals">Whether the middle bays of front and sides have doors.</param>
    /// <param name="deep">How far the vaults run back from their gables; 0 for right across the building.</param>
    private static void SlavicCube(Mason m, float x0, float x1, float z0, float z1, float y, float h, float[] across, float[] along, SlavicArch kind, in SlavicCoat coat,
                                   bool portals = false, bool belt = false, int rows = 2, float deep = 0, bool box = false)
    {
        SlavicCoat c = coat;
        float strip = Math.Clamp(h * 0.05f, 0.35f, 0.9f);
        // A chapel has no windows to the back, where the apse stands.
        bool small = x1 - x0 < 10;
        if (m.Far && (rows == 0 || small || box))
        {
            for (int s = 0; s < 4 && rows > 0; s++)
            {
                Facade f = Facade.Around(s, x0, x1, z0, z1, y);
                float[] share = s % 2 == 0 ? across : along;
                float wide = s % 2 == 0 ? x1 - x0 : z1 - z0, at = -wide / 2;
                for (int i = 0; i < share.Length; i++)
                {
                    float w = share[s == 1 ? share.Length - 1 - i : i] * wide, x = at + w / 2;
                    bool door = portals && i == share.Length / 2 && s % 2 == 1;
                    if (door) m.Anchor("door", f.At(x, 0, 0.02f), f.Out);
                    if (s != 2 && rows > 1 && !door && !(s == 0 && i == share.Length / 2)) m.Anchor("window", f.At(x, h * 0.28f, 0.02f), f.Out);
                    if (s != 2 || !small) m.Anchor("window", f.At(x, h * 0.75f, 0.02f), f.Out);
                    at += w;
                }
            }
            // A row of small gables is a dark line from there.
            m.Box(c.Wall, c.Tint, new(x0, y, z0), new(x1, y + h, z1), Sides.Bottom | Sides.Top);
            m.Taper(c.Roof.Material, c.Roof.Tint, (x0 + x1) / 2, y + h, (z0 + z1) / 2, x1 - x0, z1 - z0, (x1 - x0) * 0.6f, (z1 - z0) * 0.6f, 1.8f);
            return;
        }
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1, y);
            float wide = s % 2 == 0 ? x1 - x0 : z1 - z0, at = -wide / 2;
            float[] share = s % 2 == 0 ? across : along;
            for (int i = 0; i < share.Length; i++)
            {
                float w = share[s == 1 ? share.Length - 1 - i : i] * wide, x = at + w / 2;
                bool middle = i == share.Length / 2, door = portals && middle && s % 2 == 1;
                float rise = w * (kind == SlavicArch.Round ? 0.5f : 0.6f);
                int steps = m.Pick(kind == SlavicArch.Round ? 4 : 6, w > 7 ? 3 : 2, kind == SlavicArch.Round && w > 7 ? 2 : 1);
                Vector2[] curve = SlavicCurve(kind, w, rise, steps);
                var holes = new List<Opening>();
                var light = new Opening(x, 0, Math.Clamp(w * 0.15f, 0.5f, 1.15f), 1, Head.Round) { Frame = 0.17f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.45f, Uprights = 0, Levels = 3 };
                if (s != 2 && rows > 1 && !door && !(s == 0 && middle)) holes.Add(light with { Y = h * 0.16f, H = h * 0.24f });
                if (rows > 0 && !(s == 2 && small)) holes.Add(light with { Y = h * 0.60f, H = h * 0.30f });
                float gate = Math.Min(w * 0.32f, 2.8f), high = Math.Min(h * 0.32f, gate * 1.9f);
                if (door) holes.Add(new Opening(x, 0, gate, high, Head.Round, Fill.Door) { Frame = 0.25f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 1.0f, Tint = Rgb(0.85f, 0.55f, 0.38f), Landmark = true });
                // The rounded head is a field of its own: cut together with the wall it would grid it finely all over.
                m.Wall(f, [new(x - w / 2, 0), new(x + w / 2, 0), new(x + w / 2, h), new(x - w / 2, h)], holes, c.Wall, c.Tint, false);
                if (kind == SlavicArch.Round) SlavicField(m, f, x, h, curve, c.Wall, c.Tint);

                if (!m.Far)
                {
                    SlavicStrip(m, f, i == 0 ? at : at - strip / 2, i == 0 ? at + strip : at + strip / 2, 0, kind == SlavicArch.Round ? h : h - 0.35f, 0.34f, c, i == 0 ? -1 : 0);
                    if (i == share.Length - 1) SlavicStrip(m, f, at + w - strip, at + w, 0, kind == SlavicArch.Round ? h : h - 0.35f, 0.34f, c, 1);
                    if (door)
                    {
                        // The portal steps back into the wall in rings, under a keel.
                        SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Round, gate + 0.56f, gate / 2 + 0.28f, 5), x, high - gate / 2, 0), 0.3f, 0.26f, c.TrimWork, Times(c.Trim, 0.95f));
                        SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, gate + 1.2f, gate / 2 + 1.2f, 6), x, high - gate / 2, 0), 0.38f, 0.46f, c.TrimWork, c.Trim);
                    }
                    // The heads of the strips at the corners, which one sees past the feet of the vaults.
                    if (m.Near && small && kind == SlavicArch.Round && (i == 0 || i == share.Length - 1))
                    {
                        float u = i == 0 ? at : at + w - strip;
                        m.Quad(c.TrimWork, c.Trim, f.At(u, h, 0.34f), f.At(u + strip, h, 0.34f), f.At(u + strip, h), f.At(u, h));
                    }
                    if (belt && s != 2 && (s != 0 || !small))
                        foreach (int t in (ReadOnlySpan<int>)(door || !small ? [-1, 1] : [0]))
                        {
                            float a = t <= 0 ? x - w / 2 + strip * (i == 0 ? 1 : 0.5f) : x + (door ? gate * 0.95f : 0), b = t >= 0 ? x + w / 2 - strip * (i == share.Length - 1 ? 1 : 0.5f) : x - (door ? gate * 0.95f : 0);
                            SlavicArcade(m, f, a, b, h * 0.44f, h * 0.12f, small ? 1.75f : 1.5f, c);
                        }
                    else if (rows > 1 && m.Near) m.Slab(f, c.TrimWork, c.Trim, x - w / 2 + strip, x + w / 2 - strip, h * 0.485f, h * 0.485f + 0.3f, 0.14f, f.Right);
                }
                if (kind == SlavicArch.Round)
                {
                    Vector2[] inner = SlavicOutside(curve, -strip * 0.52f);
                    for (int k = 0; k < inner.Length; k++) inner[k] += new Vector2(x, h);
                    SlavicMould(m, f, inner, strip * 0.52f, 0.34f, c.TrimWork, c.Trim, 0, 2);
                    // One vault serves the gables at both its ends.
                    if (s is 0 or 1)
                    {
                        bool side = s == 1;
                        float run = side ? x1 - x0 : z1 - z0;
                        using (side ? m.At((x0 + x1) / 2, y + h, (z0 + z1) / 2 - x, QuarterTurn) : m.At((x0 + x1) / 2 + x, y + h, (z0 + z1) / 2))
                            SlavicVault(m, curve, 0, -run / 2, run / 2, m.Near ? 0.42f + i % 2 * 0.03f : m.Middle ? 0.004f : 0, m.Near ? 0.42f + i % 2 * 0.03f : m.Middle ? 0.004f : 0, m.Near ? 0.16f : 0.001f, c.Roof, c.TrimWork, Times(c.Trim, 0.92f), false, m.Near, thin: true);
                    }
                }
                else SlavicKokoshnik(m, new Facade(f.At(0, h, 0), f.Right), x, 0, w * 0.92f, rise, kind, deep > 0 ? deep : wide * 0.3f, c, c.Tint);
                at += w;
            }
            if (kind != SlavicArch.Round) SlavicCourse(m, f, wide / 2, h - 0.35f, 0.36f, 0.46f, c, s % 2 == 0);
        }
        if (kind != SlavicArch.Round)
        {
            float o = m.Far ? 0 : 0.42f;
            m.Quad(c.Roof.Material, c.Roof.Tint, new(x0 - o, y + h + 0.02f, z1 + o), new(x1 + o, y + h + 0.02f, z1 + o), new(x1 + o, y + h + 0.02f, z0 - o), new(x0 - o, y + h + 0.02f, z0 - o));
        }
    }

    /// <summary>A belt of blind arches on little columns, which the masons of Vladimir ran round every wall.</summary>
    private static void SlavicArcade(Mason m, in Facade f, float x0, float x1, float y, float h, float pitch, in SlavicCoat c)
    {
        if (m.Middle) m.Quad(c.TrimWork, Times(c.Trim, 0.9f), f.At(x0, y, 0.05f), f.At(x1, y, 0.05f), f.At(x1, y + 0.35f, 0.05f), f.At(x0, y + 0.35f, 0.05f), f.Right);
        if (!m.Near || x1 - x0 < pitch) return;
        int count = Math.Max(1, (int)MathF.Round((x1 - x0) / pitch));
        float step = (x1 - x0) / count, post = step * 0.16f, spring = y + h - step * 0.42f;
        Vector2[] arch = SlavicCurve(SlavicArch.Round, step - post, step * 0.40f, 2), above = SlavicOutside(arch, post * 0.5f);
        m.Slab(f, c.TrimWork, c.Trim, x0, x1, y - 0.24f, y, 0.2f, f.Right);
        for (int i = 0; i < count; i++)
        {
            float x = x0 + step * (i + 0.5f), a = x - step / 2 - post / 2, b = a + post;
            Vector2 o = new(x, spring);
            for (int k = 0; k + 1 < arch.Length; k++)
            {
                Vector2 p0 = (above[k] + arch[k]) / 2 + o, p1 = (above[k + 1] + arch[k + 1]) / 2 + o;
                m.Quad(c.TrimWork, c.Trim, f.At(above[k] + o), f.At(above[k + 1] + o), f.At(p1, 0.17f), f.At(p0, 0.17f));
                m.Quad(c.TrimWork, Times(c.Trim, 0.85f), f.At(p0, 0.17f), f.At(p1, 0.17f), f.At(arch[k + 1] + o), f.At(arch[k] + o));
            }
            if (i == 0) continue;
            m.Quad(c.TrimWork, c.Trim, f.At(a, y, 0.15f), f.At(b, y, 0.15f), f.At(b, spring, 0.15f), f.At(a, spring, 0.15f));
            m.Quad(c.TrimWork, c.Trim, f.At(b, y, 0.15f), f.At(b, y), f.At(b, spring), f.At(b, spring, 0.15f));
            m.Quad(c.TrimWork, c.Trim, f.At(a, y), f.At(a, y, 0.15f), f.At(a, spring, 0.15f), f.At(a, spring));
        }
    }

    /// <summary>
    /// The round end of a church, to the back (-z). The full round is drawn; the other half is inside.
    /// </summary>
    private static void SlavicApse(Mason m, float x, float z, float r, float h, int windows, bool rich, in SlavicCoat c)
    {
        int sides = m.Pick(r > 3.8f ? 18 : 14, 8, r > 3.8f ? 6 : 5);
        m.Lathe(c.Wall, c.Tint, x, z, sides, [new(r, 0), new(r, h)]);
        if (m.Near || m.Middle && r > 1.6f)
            m.Lathe(c.TrimWork, c.Trim, x, z, sides, m.Near ? [new(r - 0.02f, h - 0.45f), new(r + 0.36f, h - 0.15f), new(r + 0.36f, h + 0.03f), new(r * 0.9f, h + 0.05f)] : [new(r - 0.02f, h - 0.45f), new(r + 0.36f, h + 0.03f), new(r * 0.9f, h + 0.05f)]);
        SlavicTurned(m, c.Roof, x, h, z, sides, m.Far ? [new(r, 0), new(r * 0.7f, r * 0.48f), new(0, r * 0.75f)] : m.Middle ? [r > 1.6f ? new(r + 0.33f, 0.04f) : new(r, 0), new(r * 0.78f, r * 0.40f), new(0, r * 0.75f)] : [new(r + 0.33f, 0.04f), new(r * 0.93f, r * 0.24f), new(r * 0.70f, r * 0.47f), new(r * 0.38f, r * 0.64f), new(0, r * 0.75f)]);
        float flat = r * MathF.Cos(MathF.PI / sides), step = MathF.Tau / sides;
        for (int k = 0; k < windows; k++)
        {
            float a = MathF.PI + (k - (windows - 1) / 2f) * 0.94f, w = Math.Min(0.8f, r * 0.2f), low = h * 0.34f, tall = h * 0.34f;
            m.Anchor("window", SlavicFacet(x, 0, z, r + 0.2f, a).At(0, low + tall / 2), SlavicFacet(x, 0, z, r, a).Out);
            if (m.Far) continue;
            // The nearest whole side, so that the pane lies flat on it.
            a = (MathF.Floor(a / step) + 0.5f) * step;
            Facade f = SlavicFacet(x, 0, z, flat, a);
            Vector2[] pane = SlavicLegs(SlavicCurve(SlavicArch.Round, w, w / 2, m.Pick(3, 1, 1)), 0, low + tall, low);
            var corners = new Vector3[pane.Length];
            for (int i = 0; i < corners.Length; i++) corners[i] = f.At(pane[i], 0.03f);
            m.Poly(KitMaterial.Glass, White, corners);
            SlavicMould(m, f, pane, w * 0.26f, 0.11f, c.TrimWork, c.Trim, -0.05f, 1);
        }
        if (!m.Near || !rich) return;
        float wide = 2 * (flat + 0.17f) * MathF.Tan(MathF.PI / sides), post = wide * 0.07f, spring = h - 0.75f - wide * 0.42f;
        for (int i = 0; i < sides; i++)
        {
            float a = (i + 0.5f) * step;
            if (MathF.Cos(a) > -0.1f) continue;
            SlavicMould(m, SlavicFacet(x, 0, z, flat, a), SlavicLegs(SlavicCurve(SlavicArch.Round, wide - post * 2, (wide - post * 2) * 0.42f, 3), 0, spring, 0), post, 0.17f, c.TrimWork, c.Trim, -0.12f, 1);
        }
    }

    /// <summary>A drum and its dome, on a square foot that hides where they come through the vaults.</summary>
    private static void SlavicTurret(Mason m, float x, float y, float z, float r, float h, float foot, SlavicHat hat, SlavicSkin skin, in SlavicCoat c, int windows, bool grand)
    {
        if (foot > 0 && (m.Near || m.Middle && r >= 1.1f)) m.Block(c.Wall, c.Tint, x, y - foot, z, r * 2.3f, foot, r * 2.3f);
        SlavicDrum(m, x, y, z, r, h, windows, c, grand, foot);
        SlavicCupola(m, x, y + h, z, r, hat, skin, grand);
    }

    // ---- Cathedral --------------------------------------------------------------------------------

    /// <summary>
    /// A cathedral of the east: a tall white or brick cube under five domes and more, apses to the back
    /// (-z), and joined to it at the west end (+z) a bell tower with a tent for a roof.
    /// </summary>
    private static KitMesh SlavicCathedral(int seed, int lod)
    {
        var rng = new Rng(seed * 1009 + 17);
        var m = new Mason("slavic cathedral", seed, lod);
        // 0 Vladimir and Moscow, 1 Novgorod, 2 brick with keeled gables, 3 the great tent of Kolomenskoye, 4 Kiev.
        int style = seed % 5;
        SlavicCoat c = SlavicChurchCoat(rng, style == 2);
        c = style switch
        {
            0 => c with { Wall = KitMaterial.Ashlar, Tint = Rgb(1, 0.99f, 0.95f), Dome = SlavicGold, Roof = new(KitMaterial.Plaster, Rgb(0.46f, 0.54f, 0.52f)) },
            1 => c with { Tint = Rgb(1, 0.94f, 0.84f), Dome = new(KitMaterial.Plaster, Rgb(0.44f, 0.49f, 0.55f)), Roof = new(KitMaterial.Plaster, Rgb(0.36f, 0.52f, 0.44f)) },
            2 => c with { Dome = new(KitMaterial.Plaster, Rgb(0.13f, 0.27f, 0.60f), false, SlavicGoldTint), Roof = new(KitMaterial.Plaster, Rgb(0.34f, 0.52f, 0.42f)) },
            4 => c with { Tint = Rgb(1, 0.88f, 0.76f), Trim = Rgb(1, 0.97f, 0.92f), Dome = Chance(rng, 0.5f) ? SlavicGold : new(KitMaterial.Plaster, Rgb(0.24f, 0.52f, 0.36f)), Roof = new(KitMaterial.Plaster, Rgb(0.30f, 0.50f, 0.38f)) },
            _ => c
        };
        if (style == 3) return SlavicTentChurch(m, rng, c);

        float w = style switch { 0 => Draw(rng, 25, 27), 1 => Draw(rng, 25, 28), 2 => Draw(rng, 23, 25), _ => 22 };
        float length = style switch { 0 => Draw(rng, 35, 39), 1 => Draw(rng, 31, 34), 2 => Draw(rng, 29, 33), _ => 26 };
        float h = style switch { 0 => Draw(rng, 17, 19), 1 => Draw(rng, 16, 18), 2 => Draw(rng, 13, 14.5f), _ => 15.5f };
        float half = Draw(rng, 5.6f, 6.3f), link = style == 4 ? 9 : Draw(rng, 14, 18), apse = w * 0.185f, bulge = apse + 1.2f;
        float gallery = style == 4 ? 5.2f : 0, total = 2 * half + link + length + bulge + 2 * gallery;
        float zTower = total / 2 - half, z1 = total / 2 - 2 * half - link - gallery, z0 = z1 - length, hw = w / 2, zc = (z0 + z1) / 2 - (style == 0 ? 2 : 0);

        float[] across = style == 1 ? [0.29f, 0.42f, 0.29f] : [0.305f, 0.39f, 0.305f], along = length > 30 ? [0.23f, 0.29f, 0.24f, 0.24f] : [0.3f, 0.4f, 0.3f];
        SlavicArch kind = style == 2 ? SlavicArch.Keel : SlavicArch.Round;
        SlavicCube(m, -hw, hw, z0, z1, 0, h, across, along, kind, c, style != 4, style == 0, style == 4 ? 1 : 2, 4.5f);
        float roof = h + w * across[1] / 2;
        if (style == 2)
        {
            // A second and a third row of kokoshniki, each farther in, climb to the drums.
            SlavicCube(m, -hw + 3, hw - 3, z0 + 3.4f, z1 - 3.4f, h, 3.6f, [0.33f, 0.34f, 0.33f], [0.25f, 0.25f, 0.25f, 0.25f], kind, c, rows: 0, deep: 3);
            roof = h + 3.6f;
        }

        // The domes: Christ in the middle, the evangelists round him.
        SlavicHat hat = style is 0 or 1 ? SlavicHat.Helmet : SlavicHat.Onion;
        float r = w * (style == 4 ? 0.165f : 0.152f), small = r * 0.68f, dx = w * (style == 2 ? 0.24f : 0.335f), dz = Math.Min(length * 0.30f, w * 0.36f);
        float drum = r * (style == 2 ? 2.1f : 1.75f);
        SlavicTurret(m, 0, roof + 0.7f, zc, r, drum, 2.6f, hat, SlavicGold, c, 8, true);
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                SlavicTurret(m, sx * dx, roof - (style == 2 ? -0.5f : 1.0f), zc + sz * dz, small, drum * 0.82f, 2.4f, hat, c.Dome, c, style is 2 or 4 ? 5 : 6, false);

        // Apses.
        float high = h * (style == 4 ? 0.8f : 0.72f), side = w * 0.145f;
        SlavicApse(m, 0, z0 - 0.9f, apse, high, 3, style == 0, c);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (!m.Far || style == 0) SlavicApse(m, s * w * 0.335f, z0 - 0.3f, side, high * 0.93f, 1, style == 0, c);
            else m.Anchor("window", SlavicFacet(s * w * 0.335f, 0, z0 - 0.3f, side + 0.2f, MathF.PI).At(0, high * 0.93f * 0.51f), -Vector3.UnitZ);
        }

        if (style == 1)
        {
            // Novgorod has a stair tower at the corner of the west front, with a sixth dome.
            float t = 3.1f, x = hw + t - 0.8f, z = z1 - t - 0.5f;
            m.Lathe(c.Wall, c.Tint, x, z, m.Pick(16, 10, 6), [new(t, 0), new(t, h + 1.5f), new(0.05f, h + 1.51f)]);
            for (int i = 0; i < 3; i++)
            {
                float a = 1.1f + i * 0.5f;
                a = (MathF.Floor(a / (MathF.Tau / 16)) + 0.5f) * MathF.Tau / 16;
                Facade f = SlavicFacet(x, 0, z, t * MathF.Cos(MathF.PI / 16), a);
                if (m.Near) m.Quad(KitMaterial.Glass, White, f.At(-0.22f, 3 + i * 4.2f, 0.03f), f.At(0.22f, 3 + i * 4.2f, 0.03f), f.At(0.22f, 4.5f + i * 4.2f, 0.03f), f.At(-0.22f, 4.5f + i * 4.2f, 0.03f));
            }
            SlavicTurret(m, x, h + 1.5f, z, t, 2.4f, 0, hat, c.Dome, c, 6, false);
        }
        if (gallery > 0) SlavicGalleries(m, hw, z0, z1, gallery, h, small, hat, c);

        // The narthex, low, between the church and the tower.
        float nw = style == 4 ? w * 0.72f : w * Draw(rng, 0.60f, 0.72f), n0 = z1 + gallery - 0.4f, n1 = zTower - half + 0.4f, low = h * 0.46f, run = n1 - n0;
        SlavicNarthex(m, nw, n0, n1, low, nw * 0.30f, c, style == 2 ? SlavicArch.Keel : SlavicArch.Round);

        SlavicSkin tent = style switch
        {
            0 => new(KitMaterial.Planks, Rgb(0.78f, 0.84f, 0.88f)), 1 => new(KitMaterial.Planks, Rgb(0.86f, 0.82f, 0.78f)), 2 => new(KitMaterial.RoofTile, Rgb(0.44f, 0.80f, 0.62f)), _ => new(KitMaterial.RoofTile, Rgb(0.40f, 0.74f, 0.54f))
        };
        float square = h * Draw(rng, 0.95f, 1.15f);
        SlavicBelfry(m, 0, zTower, half, square, style == 4 ? 0 : h * Draw(rng, 0.35f, 0.6f), 5.6f, half * Draw(rng, 3.0f, 3.6f), c, tent, style == 2, style != 1, true);
        m.Mesh.Footprint = new(Math.Max(hw + gallery, half) + 0.5f, total / 2);
        return m.Mesh;
    }

    /// <summary>The low hall that joins a church to its bell tower, ridge along z, with a porch to the south.</summary>
    private static void SlavicNarthex(Mason m, float w, float z0, float z1, float h, float rise, in SlavicCoat c, SlavicArch head)
    {
        float run = z1 - z0, hw = w / 2;
        int bays = Math.Max(2, (int)MathF.Round(run / 5.4f));
        var light = new Opening(0, h * 0.28f, 0.95f, h * 0.38f, Head.Round) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.4f, Uprights = 1, Levels = 2 };
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            List<Opening> holes = Row(bays, run, light);
            if (s == 1) holes[bays / 2] = new Opening(holes[bays / 2].X, 0, 1.8f, 3.1f, Head.Round, Fill.Door) { Frame = 0.3f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.6f, Tint = Rgb(0.8f, 0.5f, 0.36f) };
            m.Wall(f, run, h, holes, c.Wall, c.Tint);
            SlavicCourse(m, f, run / 2, h - 0.45f, 0.3f, 0.2f, c, false);
            SlavicTeeth(m, f, -run / 2 + 0.3f, run / 2 - 0.3f, h - 0.82f, 0.32f, c.TrimWork, c.Trim);
            if (m.Near)
                foreach (Opening o in holes)
                    SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, o.W + 0.9f, o.W * 0.5f + 0.75f, 4), o.X, o.Top - o.W / 2, o.Y), 0.16f, o.Fill == Fill.Door ? 0.3f : 0.12f, c.TrimWork, c.Trim, 0, o.Fill == Fill.Door ? 3 : 1);
        }
        foreach (int s in (ReadOnlySpan<int>)[0, 2]) m.Gable(Facade.Around(s, -hw, hw, z0, z1), w, h, rise, [], c.Wall, c.Tint);
        m.Roof(new RoofPlan(w, z0, z1, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.45f, VergeFront = 0.02f, VergeBack = 0.02f, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
    }

    /// <summary>
    /// Kiev's galleries: two storeys of arches round three sides, each roof lower than the last, and on
    /// them the eight lesser domes that make thirteen.
    /// </summary>
    private static void SlavicGalleries(Mason m, float hw, float z0, float z1, float deep, float h, float r, SlavicHat hat, in SlavicCoat c)
    {
        float low = h * 0.62f, x1 = hw + deep, zf = z1 + deep, zb = z0 + 1.2f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -x1, x1, zb, zf);
            float wide = s % 2 == 0 ? 2 * x1 : zf - zb;
            int bays = s % 2 == 0 ? 7 : 5;
            var arch = new Opening(0, 0.9f, Math.Min(2.55f, wide / bays * 0.62f), low * 0.40f, Head.Round, Fill.Dark) { Frame = 0, Depth = 0.7f };
            var holes = Row(bays, wide, arch);
            if (s == 0) holes[bays / 2] = arch with { X = 0, Y = 0, H = low * 0.45f, Fill = Fill.Door, Frame = 0.25f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Tint = Rgb(0.85f, 0.55f, 0.38f) };
            holes.AddRange(Row(bays, wide, arch with { Y = low * 0.60f, H = low * 0.27f, W = 1.0f, Fill = Fill.Glass, Depth = 0.35f, Uprights = 0, Frame = 0 }));
            m.Wall(f, wide, low, s == 2 ? [] : holes, c.Wall, c.Tint);
            if (m.Near) SlavicCourse(m, f, wide / 2, low * 0.53f, 0.25f, 0.2f, c, s % 2 == 0);
            SlavicCourse(m, f, wide / 2, low - 0.3f, 0.3f, 0.36f, c, s % 2 == 0);
            if (m.Near)
                for (int i = 0; i <= bays; i++)
                {
                    float x = Math.Clamp(wide * (i / (float)bays - 0.5f), -wide / 2 + 0.31f, wide / 2 - 0.31f);
                    SlavicStrip(m, f, x - 0.3f, x + 0.3f, 0, low * 0.53f, 0.13f, c);
                }
            // A lean-to roof up to the body of the church.
            if (s == 2) continue;
            float o = m.Far ? 0 : 0.35f, up = low + deep * 0.36f;
            float half = wide / 2;
            Vector3 a = f.At(-half - o * (s == 1 ? 0 : 1), low, o), b = f.At(half + o * (s == 3 ? 0 : 1), low, o);
            Vector3 q = f.At(half - (s == 3 ? 0 : deep), up, -deep), p = f.At(-half + (s == 1 ? 0 : deep), up, -deep);
            if (s == 1) { b = f.At(half, low, o); q = f.At(half, up, -deep); a = f.At(-half - o, low, o); p = f.At(-half + deep, up, -deep); }
            if (s == 3) { a = f.At(-half, low, o); p = f.At(-half, up, -deep); b = f.At(half + o, low, o); q = f.At(half - deep, up, -deep); }
            m.Quad(c.Roof.Material, c.Roof.Tint, a, b, q, p, p - a - f.Right * Vector3.Dot(p - a, f.Right));
            if (s != 0)
            {
                // Its open end, to the back.
                Vector3[] end = s == 1 ? [f.At(half, low, o), f.At(half, low, -deep), f.At(half, up, -deep)] : [f.At(-half, low, -deep), f.At(-half, low, o), f.At(-half, up, -deep)];
                m.Poly(c.Wall, c.Tint, end);
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            for (int i = 0; i < 4; i++)
            {
                // Two at each corner of the west, the rest along the sides.
                float x = i == 3 ? s * hw * 0.42f : s * (hw + deep * 0.45f), z = i == 3 ? z1 + deep * 0.45f : z1 + deep * 0.45f - i * (z1 - z0) * 0.40f;
                SlavicTurret(m, x, low + deep * 0.34f, z, r * (i == 0 ? 0.82f : 0.72f), r * (i == 0 ? 2.1f : 1.5f), 1.8f, hat, c.Dome, c, 4, false);
            }
    }

    /// <summary>
    /// The church as one great tent, as at Kolomenskoye: a cross-shaped foot, three rows of kokoshniki, an
    /// octagon, a tent as tall as all the rest, with galleries round the foot and four chapels at the corners.
    /// </summary>
    private static KitMesh SlavicTentChurch(Mason m, Rng rng, SlavicCoat c)
    {
        bool white = Chance(rng, 0.5f);
        c = c with
        {
            Wall = white ? KitMaterial.Plaster : KitMaterial.Brick, Tint = white ? SlavicWhite : SlavicRed(rng), Dome = new(KitMaterial.Plaster, Rgb(0.20f, 0.46f, 0.34f)),
            Trim = white ? Rgb(1, 0.93f, 0.84f) : SlavicWhite, Roof = new(KitMaterial.Plaster, Rgb(0.34f, 0.52f, 0.42f))
        };
        float zc = -19, core = 8.2f, arm = 11.6f, h = 15, deck = 4.4f, gx = 16.4f, gz = 17.5f;

        // The gallery: a deck on arches with a parapet, wide stairs down to the west.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -gx, gx, zc - gz, zc + gz);
            float wide = s % 2 == 0 ? 2 * gx : 2 * gz;
            int bays = 7;
            m.Wall(f, wide, deck + 1.1f, m.Middle && s == 2 ? [] : Row(bays, wide, new Opening(0, 0, wide / bays * 0.64f, deck * 0.76f, Head.Round, Fill.Dark) { Frame = 0, Depth = 0.8f }), c.Wall, c.Tint, false);
            SlavicCourse(m, f, wide / 2, deck - 0.25f, 0.3f, 0.2f, c, s % 2 == 0);
            Facade g = new(f.At(0, deck, -0.45f), -f.Right);
            if (m.Far) continue;
            m.Quad(c.Wall, c.Tint, g.At(-wide / 2 + 0.45f, 0), g.At(wide / 2 - 0.45f, 0), g.At(wide / 2 - 0.45f, 1.1f), g.At(-wide / 2 + 0.45f, 1.1f));
            m.Quad(c.TrimWork, c.Trim, f.At(-wide / 2, deck + 1.1f), f.At(wide / 2, deck + 1.1f), f.At(wide / 2 - 0.45f, deck + 1.1f, -0.45f), f.At(-wide / 2 + 0.45f, deck + 1.1f, -0.45f));
        }
        float lid = m.Far ? deck + 1.1f : deck;
        m.Quad(KitMaterial.Cobble, White, new(-gx, lid, zc + gz), new(gx, lid, zc + gz), new(gx, lid, zc - gz), new(-gx, lid, zc - gz));

        // The foot: a cross with short arms, three bays to every arm.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -arm, arm, zc - arm, zc + arm, lid);
            float high = h - lid, bay = 2 * core / 3, down = deck - lid;
            var light = new Opening(0, down + (h - deck) * 0.42f, 0.95f, (h - deck) * 0.36f, Head.Round) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.4f, Uprights = 0, Levels = 2 };
            m.Wall(f, 2 * core, high, s == 2 ? [] : [light with { X = -bay }, light with { X = bay }], c.Wall, c.Tint, false);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                // The sides of the arm, back to the next one.
                Facade g = new(f.At(t * core, 0, -(arm - core) / 2), -t * f.Out);
                m.Wall(g, arm - core, high, [], c.Wall, c.Tint, false);
                if (m.Near) SlavicKokoshnik(m, new Facade(g.At(0, high), g.Right), 0, 0, (arm - core) * 0.97f, 1.9f, SlavicArch.Keel, 1.2f, c, c.Tint);
            }
            for (int i = -1; i <= 1; i++) if (!m.Far || i == 0) SlavicKokoshnik(m, new Facade(f.At(0, high), f.Right), i * bay, 0, bay * (m.Far ? 2.6f : 0.92f), bay * 0.62f, SlavicArch.Keel, 2.6f, c, c.Tint);
            if (!m.Far)
                foreach (float x in (ReadOnlySpan<float>)[-core + 0.36f, -bay / 2, bay / 2, core - 0.36f]) m.Slab(f, c.TrimWork, c.Trim, x - 0.35f, x + 0.35f, 0, high - 0.4f, 0.26f);
            if (!m.Far) m.Slab(f, c.TrimWork, c.Trim, -core, core, high - 0.4f, high, 0.42f, f.Right);
            if (s == 2) continue;
            m.Anchor("door", f.At(0, deck - lid, 0.1f), f.Out);
            if (m.Far) continue;
            m.Quad(KitMaterial.Planks, Rgb(0.7f, 0.42f, 0.3f), f.At(-0.9f, 0.02f, 0.05f), f.At(0.9f, 0.02f, 0.05f), f.At(0.9f, 3.2f, 0.05f), f.At(-0.9f, 3.2f, 0.05f));
            SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, 1.9f, 1.5f, 5), 0, 2.4f, 0.02f), 0.42f, 0.4f, c.TrimWork, c.Trim);
        }
        m.Block(c.Wall, c.Tint, 0, lid, zc, 2 * core + 0.02f, h - lid - 0.02f, 2 * core + 0.02f);
        m.Quad(c.Roof.Material, c.Roof.Tint, new(-core, h + 0.03f, zc + arm), new(core, h + 0.03f, zc + arm), new(core, h + 0.03f, zc - arm), new(-core, h + 0.03f, zc - arm));
        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Quad(c.Roof.Material, c.Roof.Tint, new(t * (core + arm) / 2 - (arm - core) / 2, h + 0.03f, zc + core), new(t * (core + arm) / 2 + (arm - core) / 2, h + 0.03f, zc + core), new(t * (core + arm) / 2 + (arm - core) / 2, h + 0.03f, zc - core), new(t * (core + arm) / 2 - (arm - core) / 2, h + 0.03f, zc - core));

        // Kokoshniki in two rows, the upper standing over the joints of the lower, up to the octagon.
        float y = h, flat = core * 1.02f, k = 1 / MathF.Cos(MathF.PI / 8);
        for (int row = 0; row < 2; row++)
        {
            float ring = flat * (1.10f - row * 0.085f), step = 2.7f, face = 2 * ring * MathF.Tan(MathF.PI / 8);
            m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(ring * k, y), new(ring * k, y + step), new((ring - 1) * k, y + step + 0.01f)], false, row == 0 ? 0.5f : 0);
            for (int i = 0; i < 8 && !m.Far; i++)
                SlavicKokoshnik(m, SlavicFacet(0, y + 0.02f, zc, ring + 0.15f, MathF.Tau * (i + (row == 0 ? 0 : 0.5f)) / 8), 0, 0, face * 0.96f, face * 0.62f, SlavicArch.Keel, 1.6f, c, c.Tint);
            y += step;
        }
        // The octagon, with a window in every other side.
        float oct = 8.5f, side = 2 * flat * MathF.Tan(MathF.PI / 8);
        for (int i = 0; i < 8; i++)
        {
            Facade f = SlavicFacet(0, y - 0.5f, zc, flat * 0.93f, MathF.Tau * i / 8);
            float wide = side * 0.93f;
            m.Wall(f, wide, oct, i % 2 == 0 ? [new Opening(0, 2.2f, 1.1f, 3.9f, Head.Round) { Frame = 0.25f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.5f, Uprights = 0, Levels = 3 }] : [], c.Wall, c.Tint, false);
            if (m.Far) continue;
            if (m.Near || i % 2 == 0) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, wide * 0.62f, wide * 0.42f, 5), 0, oct * 0.60f, 0.9f), wide * 0.06f, 0.18f, c.TrimWork, c.Trim, 0, 1);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, c.TrimWork, c.Trim, t * (wide / 2 - 0.3f) - 0.3f, t * (wide / 2 - 0.3f) + 0.3f, 0.5f, oct - 0.5f, 0.24f);
        }
        y += oct - 0.5f;
        if (!m.Far) m.Lathe(c.TrimWork, c.Trim, 0, zc, 8, [new(flat * 0.93f * k - 0.02f, y - 0.7f), new((flat * 0.93f + 0.4f) * k, y - 0.4f), new((flat * 0.93f + 0.4f) * k, y), new((flat * 0.8f) * k, y + 0.03f)], false, 0.5f);
        SlavicSkin tent = white ? new(KitMaterial.Plaster, Rgb(0.98f, 0.96f, 0.90f)) : new(KitMaterial.Brick, SlavicRed(rng));
        SlavicTent(m, 0, y + 0.1f, zc, flat * 0.93f, Draw(rng, 24, 28), c with { Trim = white ? Rgb(1, 0.86f, 0.62f) : SlavicWhite }, tent, 3, true, SlavicGold, 0.35f);

        // Four chapels on the corners of the gallery, each with its own dome.
        SlavicSkin[] caps = [SlavicGold, new(KitMaterial.Plaster, Rgb(0.13f, 0.27f, 0.60f), false, SlavicGoldTint), new(KitMaterial.Plaster, Rgb(0.20f, 0.50f, 0.36f)), SlavicGold];
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1 : 1) * 12.6f, z = zc + (i < 2 ? -1 : 1) * 13.4f, r = 2.9f, high = 12.5f, foot = 0;
            m.Lathe(c.Wall, c.Tint, x, z, 8, !m.Near ? [new(r * k, foot), new(r * k, high), new(0.05f, high + 1.2f)] : [new(r * k, foot), new(r * k, high), new(0.05f, high + 0.01f)], false, 0.5f);
            float face = 2 * r * MathF.Tan(MathF.PI / 8);
            for (int j = 0; j < 8 && !m.Far; j++)
            {
                Facade f = SlavicFacet(x, 0, z, r, MathF.Tau * j / 8);
                if (j % 2 == 0 && m.Near) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Round, face * 0.66f, face * 0.33f, 2), 0, high - 1.6f, deck + 1.4f), face * 0.09f, 0.13f, c.TrimWork, c.Trim, 0, 1);
                if (j % 2 == 0) m.Quad(KitMaterial.Glass, White, f.At(-0.28f, deck + 3, 0.03f), f.At(0.28f, deck + 3, 0.03f), f.At(0.28f, deck + 5.2f, 0.03f), f.At(-0.28f, deck + 5.2f, 0.03f));
                if (m.Near) SlavicKokoshnik(m, SlavicFacet(x, high, z, r + 0.05f, MathF.Tau * j / 8), 0, 0, face * 0.9f, face * 0.62f, SlavicArch.Keel, 0.9f, c, c.Tint);
            }
            SlavicTurret(m, x, high + 0.9f, z, r * 0.62f, 3.2f, 0.9f, SlavicHat.Onion, caps[i], c, 5, false);
        }
        SlavicApse(m, 0, zc - arm - 0.5f, 3.6f, h * 0.7f, 3, false, c);

        // Stairs to the west, and there the tower.
        float half = 5.4f, zt = 36.2f, foots = zc + gz;
        int steps = m.Pick(12, 5, 1);
        for (int i = 0; i < steps; i++)
        {
            float top = m.Far ? deck * 0.6f : deck * (steps - i) / (steps + 0.2f), from = foots + 7.6f * i / steps, to = foots + 7.6f * (i + 1) / steps;
            m.Box(KitMaterial.Ashlar, White, new(-2.6f, 0, from), new(2.6f, top, to), Sides.Bottom | Sides.Back);
        }
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                for (int i = 0; i < 4; i += m.Near ? 1 : 3)
                {
                    // The stair is roofed on stout posts, like a porch.
                    float z = foots + 0.5f + i * 2.2f, foot = 0;
                    m.Lathe(c.TrimWork, c.Trim, s * 2.95f, z, m.Pick(8, 4, 0), [new(0.34f, foot), new(0.34f, 2.3f + deck * (1 - i / 3.6f)), new(0.46f, 2.7f + deck * (1 - i / 3.6f)), new(0.03f, 2.71f + deck * (1 - i / 3.6f))]);
                }
        {
            float a = foots + 0.1f, b = foots + 7.8f, ya = deck + 2.6f, yb = 2.7f, wide = 3.6f, up = 2.3f;
            Vector3 P(float x, float yy, float z) => new(x, yy, z);
            uint tint = c.Roof.Tint; KitMaterial mat = c.Roof.Material;
            m.Quad(mat, tint, P(wide, yb, b), P(wide, ya, a), P(0, ya + up, a), P(0, yb + up, b), new(-1, 0.7f, 0));
            m.Quad(mat, tint, P(-wide, ya, a), P(-wide, yb, b), P(0, yb + up, b), P(0, ya + up, a), new(1, 0.7f, 0));
            m.Poly(c.Wall, c.Tint, [P(-wide, yb, b), P(wide, yb, b), P(0, yb + up, b)]);
            m.Poly(c.Wall, c.Tint, [P(wide, ya, a), P(-wide, ya, a), P(0, ya + up, a)]);
            m.Quad(KitMaterial.Planks, Rgb(0.7f, 0.6f, 0.5f), P(-wide, ya, a), P(wide, ya, a), P(wide, yb, b), P(-wide, yb, b), Vector3.UnitX);
        }
        SlavicBelfry(m, 0, zt, half, 13, 0, 5.2f, half * 2.6f, c, tent, true, true);
        m.Mesh.Footprint = new(gx + 0.3f, 42);
        return m.Mesh;
    }
}
