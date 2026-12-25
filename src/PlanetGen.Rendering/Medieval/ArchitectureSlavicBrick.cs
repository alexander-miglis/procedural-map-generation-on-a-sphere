// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What the Slavs build in brick: the town halls of the Vistula and the Baltic, walls, towers and gates.
public static partial class Architecture
{
    // ---- Parts of a brick house -------------------------------------------------------------------

    /// <summary>Red brick with whitewashed blind fields, under tiles.</summary>
    private static SlavicCoat SlavicGothicCoat(Rng rng)
    {
        SlavicSkin tiles = Chance(rng, 0.7f) ? new(KitMaterial.RoofTile, Rgb(1, 0.82f, 0.74f)) : new(KitMaterial.Slate, Rgb(0.95f, 0.98f, 1));
        SlavicSkin green = new(KitMaterial.Plaster, Rgb(0.36f, 0.60f, 0.50f));
        return new(KitMaterial.Brick, SlavicRed(rng), KitMaterial.Plaster, Rgb(1, 0.98f, 0.93f), tiles, green, green);
    }

    /// <summary>A blind arch: whitewash inside a roll of moulded brick. From afar only the white is left.</summary>
    /// <param name="pane">Whether a narrow window stands in it.</param>
    private static void SlavicNiche(Mason m, in Facade f, float x, float y, float w, float h, SlavicArch kind, in SlavicCoat c, bool frame = true, bool pane = false)
    {
        float rise = Math.Min(h * 0.9f, kind == SlavicArch.Round ? w / 2 : w * 0.8f);
        if (m.Far)
        {
            if (w * h > 2.4f) m.Quad(c.TrimWork, c.Trim, f.At(x - w / 2, y, 0.03f), f.At(x + w / 2, y, 0.03f), f.At(x + w / 2, y + h - rise * 0.5f, 0.03f), f.At(x - w / 2, y + h - rise * 0.5f, 0.03f));
            return;
        }
        Vector2[] edge = SlavicLegs(SlavicCurve(kind, w, rise, m.Pick(w > 1.4f ? 3 : 2, 1, 1)), x, y + h - rise, y);
        var corners = new Vector3[edge.Length];
        for (int i = 0; i < corners.Length; i++) corners[i] = f.At(edge[i], m.Near ? 0.015f : 0.01f);
        m.Poly(c.TrimWork, c.Trim, corners);
        if (pane)
        {
            float half = w * 0.2f, low = y + h * 0.12f, high = y + h - rise - 0.05f;
            m.Quad(KitMaterial.Glass, White, f.At(x - half, low, 0.03f), f.At(x + half, low, 0.03f), f.At(x + half, high, 0.03f), f.At(x - half, high, 0.03f));
        }
        if (m.Near && frame) SlavicMould(m, f, edge, Math.Clamp(w * 0.13f, 0.08f, 0.2f), 0.10f, c.Wall, Times(c.Tint, 0.88f), 0, 1);
    }

    /// <summary>A slim square pillar that ends in a point.</summary>
    private static void SlavicPinnacle(Mason m, float x, float z, float size, float foot, float top, float point, in SlavicCoat c)
    {
        if (!m.Far) m.Block(c.Wall, Times(c.Tint, 0.94f), x, foot, z, size, top - foot, size, m.Near ? Sides.None : Sides.Bottom | Sides.Top);
        m.Taper(c.Wall, Times(c.Tint, 0.86f), x, top - 0.01f, z, size * (m.Near ? 1.35f : 1), size * (m.Near ? 1.35f : 1), m.Far ? 0 : 0.04f, m.Far ? 0 : 0.04f, point, false, m.Near);
    }

    /// <summary>
    /// A gable of upright panels, each stepping up higher than the last, with whitewashed niches and pinnacles
    /// between: it stands in front of the roof and hides it. Drawn from the wall's top at y.
    /// </summary>
    /// <param name="panels">An odd number.</param>
    /// <param name="fine">Whether a small one keeps all its steps from afar, too.</param>
    private static void SlavicCrowGable(Mason m, in Facade f, float width, float y, float rise, int panels, float thick, in SlavicCoat c, bool pinnacles, SlavicArch head = SlavicArch.Pointed, bool fine = false)
    {
        if (m.Far && width < 7 && !fine) panels = 3;
        float w = width / panels, slope = rise / (width / 2);
        int mid = panels / 2;
        const float face = 0.05f;
        Facade g = f;
        float Top(int i)
        {
            int k = Math.Abs(i - mid);
            // Level with the roof at the panel's inner edge, and a course or two above it.
            return i < 0 || i >= panels ? y : y + rise - Math.Max(0, (k - 0.5f) * w) * slope + (k == 0 ? 0.9f : 0.6f);
        }
        for (int i = 0; i < panels; i++)
        {
            float a = -width / 2 + i * w, b = a + w, top = Top(i), left = Top(i - 1), right = Top(i + 1);
            m.Quad(c.Wall, c.Tint, f.At(a, y, face), f.At(b, y, face), f.At(b, top, face), f.At(a, top, face));
            m.Quad(c.Wall, c.Tint, f.At(b, y, -thick), f.At(a, y, -thick), f.At(a, top, -thick), f.At(b, top, -thick));
            if (left < top) m.Quad(c.Wall, c.Tint, f.At(a, left, -thick), f.At(a, left, face), f.At(a, top, face), f.At(a, top, -thick));
            if (right < top) m.Quad(c.Wall, c.Tint, f.At(b, right, face), f.At(b, right, -thick), f.At(b, top, -thick), f.At(b, top, face));
            if (m.Near)
            {
                // Tiles laid along the step to keep the rain out of the brick.
                float o = 0.09f, up = 0.13f, p = left < top ? a - o : a, q = right < top ? b + o : b;
                Vector3 P(float x, float h, float z) => g.At(x, h, z);
                m.Quad(c.Roof.Material, c.Roof.Tint, P(p, top + up * 0.4f, face + o), P(q, top + up * 0.4f, face + o), P(q, top + up, (face - thick) / 2), P(p, top + up, (face - thick) / 2), f.Right);
                m.Quad(c.Roof.Material, c.Roof.Tint, P(q, top + up * 0.4f, -thick - o), P(p, top + up * 0.4f, -thick - o), P(p, top + up, (face - thick) / 2), P(q, top + up, (face - thick) / 2), f.Right);
                m.Quad(c.Roof.Material, Times(c.Roof.Tint, 0.7f), P(p, top, face + o), P(q, top, face + o), P(q, top + up * 0.4f, face + o), P(p, top + up * 0.4f, face + o), f.Right);
                m.Quad(c.Roof.Material, Times(c.Roof.Tint, 0.7f), P(q, top, -thick - o), P(p, top, -thick - o), P(p, top + up * 0.4f, -thick - o), P(q, top + up * 0.4f, -thick - o), f.Right);
                m.Quad(c.Wall, Times(c.Tint, 0.8f), P(p, top, -thick - o), P(q, top, -thick - o), P(q, top, face + o), P(p, top, face + o));
                m.Poly(c.Roof.Material, Times(c.Roof.Tint, 0.7f), [P(q, top, face + o), P(q, top, -thick - o), P(q, top + up * 0.4f, -thick - o), P(q, top + up, (face - thick) / 2), P(q, top + up * 0.4f, face + o)]);
                m.Poly(c.Roof.Material, Times(c.Roof.Tint, 0.7f), [P(p, top, -thick - o), P(p, top, face + o), P(p, top + up * 0.4f, face + o), P(p, top + up, (face - thick) / 2), P(p, top + up * 0.4f, -thick - o)]);
            }
            else m.Quad(c.Wall, Times(c.Tint, 0.8f), f.At(a, top, face), f.At(b, top, face), f.At(b, top, -thick), f.At(a, top, -thick));

            Facade n = new(f.At(0, 0, face), f.Right);
            float x = (a + b) / 2, wide = w * 0.56f, room = top - y - 1.0f;
            if (room > wide * 5 && !m.Far)
            {
                SlavicNiche(m, n, x, y + 0.45f, wide, room * 0.46f, head, c, true, i == mid);
                SlavicNiche(m, n, x, y + 0.45f + room * 0.54f, wide, room * 0.46f, head, c);
            }
            else if (!m.Far || panels > 3) SlavicNiche(m, n, x, y + 0.45f, wide, room, head, c, panels > 3);
        }
        if (!m.Near) m.Quad(c.Wall, c.Tint, f.At(-width / 2, y), f.At(width / 2, y), f.At(width / 2, y, face), f.At(-width / 2, y, face));
        if (m.Far)
        {
            Vector3 crest = f.At(0, 0, (face - thick) / 2);
            if (pinnacles && panels > 3) SlavicPinnacle(m, crest.X, crest.Z, thick, 0, Top(mid), 1.6f, c);
            return;
        }
        for (int i = 0; i <= panels && pinnacles; i++)
        {
            float x = -width / 2 + i * w, size = Math.Min(thick + 0.2f, m.Near ? 0.62f : 0.65f);
            x = Math.Clamp(x, -width / 2 + size / 2 - 0.03f, width / 2 - size / 2 + 0.03f);
            Vector3 at = f.At(x, 0, (face - thick) / 2);
            float top = Math.Max(Top(i - 1), Top(i)) + 0.75f;
            SlavicPinnacle(m, at.X, at.Z, size, y - (m.Near ? 0.6f : 0), top, 1.3f, c);
        }
    }

    /// <summary>
    /// A steep roof on a tower with any number of sides, its foot laid flatter. A lookout sits in it if
    /// asked for: a small box with a tent of its own. Returns the height of the tip.
    /// </summary>
    /// <param name="shut">Boarded below, for a roof that stands on posts.</param>
    private static float SlavicSpire(Mason m, float x, float y, float z, int sides, float flat, float h, float eave, SlavicSkin skin, float lookout = 0, bool ball = false, bool shut = false)
    {
        float k = 1 / MathF.Cos(MathF.PI / sides), foot = (flat + eave) * k, neck = flat * 0.30f * k, at = y + h * 0.62f, tip = y + h;
        if (m.Far)
        {
            m.Lathe(skin.Material, skin.Tint, x, z, sides, flat < 1.6f ? [new(flat * k, y - 0.06f), new(0, tip)] : [new(0, y - 0.06f), new(foot, y - 0.06f), new(0, tip)], false, 0.5f);
            return tip;
        }
        Vector2 inner = new(lookout > 0 || shut ? 0 : (flat - 0.35f) * k, y - 0.1f), edge = new(foot, y - 0.1f), lip = new(foot, y + 0.07f), knee = new(flat * 0.86f * k, y + h * 0.13f);
        if (lookout > 0)
            m.Lathe(skin.Material, skin.Tint, x, z, sides, [inner, edge, lip, knee, new(neck, at), new(neck, at + lookout), new(neck + 0.3f, at + lookout - 0.06f), new(0.03f, tip)], false, 0.5f);
        else m.Lathe(skin.Material, skin.Tint, x, z, sides, [inner, edge, lip, knee, new(0.03f, tip)], false, 0.5f);
        if (lookout > 0 && m.Near)
            for (int i = 0; i < sides; i += sides > 4 ? 2 : 1)
            {
                Facade f = SlavicFacet(x, at, z, neck / k, MathF.Tau * i / sides);
                float w = Math.Min(0.34f, neck * 0.3f);
                m.Quad(KitMaterial.Iron, Rgb(0.22f, 0.2f, 0.19f), f.At(-w, lookout * 0.25f, 0.02f), f.At(w, lookout * 0.25f, 0.02f), f.At(w, lookout * 0.8f, 0.02f), f.At(-w, lookout * 0.8f, 0.02f));
            }
        if (ball && m.Near)
        {
            int from = m.Mesh.Vertices.Count;
            float r = 0.16f + flat * 0.03f;
            m.Lathe(KitMaterial.Plaster, SlavicGoldTint, x, z, 8, [new(0.03f, tip - r), new(r * 0.8f, tip - r * 0.6f), new(r, tip), new(r * 0.7f, tip + r * 0.7f), new(0.03f, tip + r)], true);
            SlavicSheen(m, from);
        }
        return tip;
    }

    /// <summary>A turret that grows out of a corner, with a pointed roof.</summary>
    private static void SlavicBartizan(Mason m, float x, float z, float r, float foot, float top, float point, in SlavicCoat c, SlavicSkin skin)
    {
        int sides = m.Pick(8, 6, 4);
        float k = 1 / MathF.Cos(MathF.PI / sides);
        m.Lathe(c.Wall, c.Tint, x, z, sides, m.Far ? [new(0, foot - r), new(r * k, foot), new(r * k, top)] : [new(0.05f, foot - r * 1.5f), new(r * k, foot), new(r * k, top)], false, 0.5f);
        if (m.Near)
        {
            m.Lathe(c.TrimWork, c.Trim, x, z, sides, [new(r * k - 0.01f, top - 0.4f), new((r + 0.1f) * k, top - 0.3f), new((r + 0.1f) * k, top - 0.12f)], false, 0.5f);
            for (int i = 0; i < sides; i += 2)
            {
                Facade f = SlavicFacet(x, 0, z, r, MathF.Tau * i / sides);
                float low = top - Math.Min(2, (top - foot) * 0.65f), high = low + Math.Min(1.2f, (top - foot) * 0.35f);
                m.Quad(KitMaterial.Iron, Rgb(0.22f, 0.2f, 0.19f), f.At(-r * 0.16f, low, 0.018f), f.At(r * 0.16f, low, 0.018f), f.At(r * 0.16f, high, 0.018f), f.At(-r * 0.16f, high, 0.018f));
            }
        }
        SlavicSpire(m, x, top, z, sides, r, point, 0.22f, skin);
    }

    // ---- Merlons ----------------------------------------------------------------------------------

    /// <summary>
    /// One merlon cut like a swallow's tail. <paramref name="part"/> is 0 for a whole one, -1 or 1 when only its left
    /// or right half stands, at the end of a stretch of wall.
    /// </summary>
    private static void SlavicMerlon(Mason m, in Facade f, float a, float b, float y, float h, float thick, KitMaterial wall, uint tint, int part = 0)
    {
        float mid = part < 0 ? b : part > 0 ? a : (a + b) / 2, notch = y + h * 0.62f, top = y + h;
        uint dark = Times(tint, 0.92f), cap = Times(tint, 1.0f);
        if (part <= 0)
        {
            m.Quad(wall, tint, f.At(a, y), f.At(mid, y), f.At(mid, notch), f.At(a, top));
            m.Quad(wall, dark, f.At(mid, y, -thick), f.At(a, y, -thick), f.At(a, top, -thick), f.At(mid, notch, -thick));
            m.Quad(wall, cap, f.At(a, top), f.At(mid, notch), f.At(mid, notch, -thick), f.At(a, top, -thick));
        }
        if (part >= 0)
        {
            m.Quad(wall, tint, f.At(mid, y), f.At(b, y), f.At(b, top), f.At(mid, notch));
            m.Quad(wall, dark, f.At(b, y, -thick), f.At(mid, y, -thick), f.At(mid, notch, -thick), f.At(b, top, -thick));
            m.Quad(wall, cap, f.At(mid, notch), f.At(b, top), f.At(b, top, -thick), f.At(mid, notch, -thick));
        }
        m.Quad(wall, tint, f.At(a, y, -thick), f.At(a, y), f.At(a, part > 0 ? notch : top), f.At(a, part > 0 ? notch : top, -thick));
        m.Quad(wall, tint, f.At(b, y), f.At(b, y, -thick), f.At(b, part < 0 ? notch : top, -thick), f.At(b, part < 0 ? notch : top));
    }

    /// <summary>
    /// A parapet with swallow-tail merlons. It begins and ends with half a merlon, so that stretches run on
    /// into each other.
    /// </summary>
    private static void SlavicMerlons(Mason m, in Facade f, float x0, float x1, float y, float thick, KitMaterial wall, uint tint, float breast = 0.8f, float merlon = 1.35f, float pitch = 2.6f, bool ends = true)
    {
        // Small ones melt into a line sooner.
        bool plain = m.Far || m.Middle && merlon < 0.8f;
        float high = y + breast + (plain ? merlon * 0.5f : 0);
        m.Quad(wall, tint, f.At(x0, y), f.At(x1, y), f.At(x1, high), f.At(x0, high));
        m.Quad(wall, Times(tint, 0.92f), f.At(x1, y, -thick), f.At(x0, y, -thick), f.At(x0, high, -thick), f.At(x1, high, -thick));
        m.Quad(wall, tint, f.At(x0, high), f.At(x1, high), f.At(x1, high, -thick), f.At(x0, high, -thick));
        if (ends)
        {
            m.Quad(wall, tint, f.At(x1, y), f.At(x1, y, -thick), f.At(x1, high, -thick), f.At(x1, high));
            m.Quad(wall, tint, f.At(x0, y, -thick), f.At(x0, y), f.At(x0, high), f.At(x0, high, -thick));
        }
        if (plain) return;
        int count = Math.Max(1, (int)MathF.Round((x1 - x0) / pitch));
        float step = (x1 - x0) / count, half = step * 0.31f;
        for (int i = 0; i <= count; i++)
        {
            float x = x0 + i * step;
            if (i == 0) SlavicMerlon(m, f, x0, x0 + half, high, merlon, thick, wall, tint, 1);
            else if (i == count) SlavicMerlon(m, f, x1 - half, x1, high, merlon, thick, wall, tint, -1);
            else SlavicMerlon(m, f, x - half, x + half, high, merlon, thick, wall, tint);
        }
    }

    /// <summary>The parapet of a square tower: four of them, the second pair stopping against the first.</summary>
    private static void SlavicCrown(Mason m, float x, float z, float half, float y, KitMaterial wall, uint tint, float thick = 0.45f, float breast = 0.8f, float merlon = 1.35f, float pitch = 2.2f)
    {
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            float run = s % 2 == 0 ? half : half - thick;
            SlavicMerlons(m, f, -run, run, y, thick, wall, tint, breast, merlon, pitch, s % 2 == 0);
        }
    }

    // ---- Town hall --------------------------------------------------------------------------------

    /// <summary>
    /// The four walls of a hall: tall pointed windows to the great chamber on the first floor, a frieze of
    /// white niches under the eaves, below it arches or small windows.
    /// </summary>
    /// <param name="open">Sides, as bits, that are seen at all.</param>
    /// <param name="door">Side with the door in its middle bay, or -1.</param>
    private static void SlavicHall(Mason m, float x0, float x1, float z0, float z1, float h, float bay, in SlavicCoat c, int door, int arcade, int open = 15)
    {
        SlavicCoat coat = c;
        SlavicCoat brick = c with { TrimWork = c.Wall, Trim = Times(c.Tint, 0.90f) };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float wide = s % 2 == 0 ? x1 - x0 : z1 - z0;
            bool plain = (open >> s & 1) == 0;
            int bays = Math.Max(1, (int)MathF.Round(wide / bay));
            float w = wide / bays, sill = h * 0.40f;
            var holes = new List<Opening>();
            if (!plain)
            {
                var tall = new Opening(0, sill, Math.Min(1.5f, w * 0.36f), h * 0.33f, Head.Pointed) { Frame = 0.17f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.3f, Uprights = s == 0 ? 1 : 0, Levels = s == 0 ? 2 : 1 };
                holes.AddRange(Row(bays, wide, tall));
                if (s == arcade) holes.AddRange(Row(bays, wide, new Opening(0, 0, w * 0.62f, h * 0.30f, Head.Pointed, Fill.Dark) { Frame = 0, Depth = 0.9f }));
                else holes.AddRange(Row(bays, wide, new Opening(0, h * 0.12f, 0.75f, 1.1f, Head.Round) { Frame = s == 2 ? 0 : 0.13f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.25f, Uprights = 0 }));
                if (s == door) holes[bays + bays / 2] = new Opening(holes[bays + bays / 2].X, 0, Math.Min(2.4f, w * 0.6f), h * 0.29f, Head.Pointed, Fill.Door) { Frame = 0.34f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.6f, Tint = Rgb(0.75f, 0.5f, 0.38f), Landmark = true };
            }
            m.Wall(f, wide, h, holes, c.Wall, c.Tint);
            if (m.Far || plain) continue;
            SlavicCourse(m, f, wide / 2, h * 0.34f, 0.24f, 0.14f, coat, s % 2 == 0);
            if (m.Near) SlavicCourse(m, f, wide / 2, h - 0.3f, 0.3f, 0.2f, coat, s % 2 == 0);
            for (int i = 0; i <= bays && m.Near; i++)
            {
                // Lisenes tie the bays together from the ground to the eaves.
                float x = Math.Clamp(-wide / 2 + i * w, -wide / 2 + 0.31f, wide / 2 - 0.31f);
                SlavicStrip(m, f, x - 0.29f, x + 0.29f, 0, h - 0.3f, 0.12f, brick);
            }
            for (int i = 0; i < bays; i++)
                for (int k = 0; k < 3; k++)
                    SlavicNiche(m, f, -wide / 2 + (i + 0.5f) * w + (k - 1) * w * 0.25f, h - 2.0f, w * 0.15f, 1.45f, SlavicArch.Pointed, coat, false);
        }
    }

    /// <summary>
    /// The tower of a town hall: a square shaft whose upper half is all tall white niches, and one of three
    /// heads: 0 four corner turrets round a low tent, 1 an octagon with a spire, 2 merlons and a tent with a lookout.
    /// </summary>
    /// <param name="foot">Where it leaves the roofs of the house.</param>
    private static void SlavicTownTower(Mason m, float x, float z, float half, float foot, float h, int head, in SlavicCoat c, SlavicSkin roof, bool gate)
    {
        SlavicCoat coat = c, brick = c with { TrimWork = c.Wall, Trim = Times(c.Tint, 0.90f) };
        int tiers = h - foot > 16 ? 3 : 2;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            var holes = new List<Opening>();
            if (gate && s == 0)
            {
                holes.Add(new Opening(0, 0, half * 0.72f, half * 1.05f, Head.Pointed, Fill.Door) { Frame = 0.36f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.7f, Tint = Rgb(0.72f, 0.48f, 0.36f), Landmark = true });
                holes.Add(new Opening(0, half * 1.05f + 1.6f, 1.3f, 3.2f, Head.Pointed) { Frame = 0.17f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.3f, Levels = 2 });
            }
            m.Wall(f, 2 * half, h, holes, c.Wall, c.Tint, false);
            float tier = (h - 1.2f - foot) / tiers, wide = 2 * half;
            for (int t = 0; t < tiers; t++)
            {
                float y = foot + t * tier + 0.7f;
                int count = m.Far ? 1 : 3;
                for (int i = 0; i < count && (!m.Far || t > 0 || tiers < 3); i++)
                    SlavicNiche(m, f, m.Far ? 0 : (i - 1) * wide * 0.27f, y, wide * (m.Far ? 0.44f : 0.17f), tier - 1.5f, SlavicArch.Pointed, coat, true, t == tiers - 1 || i == 1);
                m.Anchor("window", f.At(0, y + tier * 0.4f, 0.1f), f.Out);
                if (!m.Far) SlavicCourse(m, f, half, y - 0.55f, 0.26f, 0.15f, t % 2 == 0 ? coat : brick, s % 2 == 0);
            }
            if (m.Near)
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    SlavicStrip(m, f, t * (half - 0.36f) - 0.35f, t * (half - 0.36f) + 0.35f, 0, h - 0.7f, 0.11f, brick, t);
            // A corbel table carries the head.
            if (!m.Far) SlavicCourse(m, f, half, h - 0.7f, 0.7f, 0.32f, brick, s % 2 == 0);
            if (!m.Far) SlavicTeeth(m, f, -half + 0.1f, half - 0.1f, h - 1.05f, half > 4 ? 0.44f : 0.34f, c.TrimWork, c.Trim);
        }
        float o = m.Far ? half : half + 0.2f, tip;
        float lid = h + (m.Far ? 0 : 0.03f);
        m.Quad(KitMaterial.Cobble, White, new(x - o, lid, z + o), new(x + o, lid, z + o), new(x + o, lid, z - o), new(x - o, lid, z - o));
        if (head == 0)
        {
            float r = half * 0.27f;
            for (int s = 0; s < 4 && !m.Far; s++)
            {
                Facade f = Facade.Around(s, x - half, x + half, z - half, z + half, h);
                m.Wall(f, 2 * (half - r), 2.4f, [], c.Wall, c.Tint, false);
                m.Wall(new Facade(f.At(0, 0, -0.4f), -f.Right), 2 * (half - r), 2.4f, [], c.Wall, c.Tint, false);
                m.Quad(c.TrimWork, c.Trim, f.At(-half + r, 2.4f), f.At(half - r, 2.4f), f.At(half - r, 2.4f, -0.4f), f.At(-half + r, 2.4f, -0.4f));
                for (int i = 0; i < 4; i++) SlavicNiche(m, f, (i - 1.5f) * (half - r) * 0.44f, 0.4f, half * 0.18f, 1.5f, SlavicArch.Pointed, coat, false);
            }
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    SlavicBartizan(m, x + sx * half, z + sz * half, r, h - 3, h + 3.4f, r * 3.4f, c, roof);
            if (m.Far) m.Box(c.Wall, c.Tint, new(x - half, h, z - half), new(x + half, h + 2.2f, z + half));
            tip = SlavicSpire(m, x, h + (m.Far ? 2.2f : 0.5f), z, 4, half * 0.86f, half * 2.1f - (m.Far ? 1.7f : 0), 0, roof);
        }
        else if (head == 1)
        {
            float flat = half * 0.80f, k = 1 / MathF.Cos(MathF.PI / 8), up = half * 1.15f, face = 2 * flat * MathF.Tan(MathF.PI / 8);
            if (!m.Far) SlavicCrown(m, x, z, half + 0.3f, h, c.Wall, c.Tint, 0.35f, 0.95f, 0.6f, half > 4 ? 2.4f : 1.5f);
            m.Lathe(c.Wall, c.Tint, x, z, 8, [new(flat * k, h), new(flat * k, h + up)], false, 0.5f);
            for (int i = 0; i < 8; i += m.Far ? 2 : 1) SlavicNiche(m, SlavicFacet(x, h, z, flat, MathF.Tau * i / 8), 0, up * 0.2f, face * 0.5f, up * 0.66f, SlavicArch.Pointed, coat, true, true);
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                {
                    if (m.Far) { SlavicPinnacle(m, x + sx * (half - 0.4f), z + sz * (half - 0.4f), 0.8f, h, h, half * 1.5f, c); continue; }
                    SlavicBartizan(m, x + sx * half, z + sz * half, half * 0.165f + (half > 4 ? 0.02f : 0), h - 1.6f, h + 2.4f, half * 1.0f, c, roof);
                }
            tip = SlavicSpire(m, x, h + up + 0.05f, z, 8, flat, half * 3.9f, 0.3f, roof, half * 0.36f, true);
        }
        else
        {
            SlavicCrown(m, x, z, half + (m.Far ? 0 : 0.3f), h, c.Wall, c.Tint);
            float eave = h + 2.35f;
            if (!m.Far)
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        m.Block(c.Wall, c.Tint, x + sx * (half - 0.6f), h, z + sz * (half - 0.6f), 0.6f, eave - h, 0.6f);
            tip = SlavicSpire(m, x, eave, z, 4, half, half * 2.9f, 0.5f, roof, half * 0.42f, true);
        }
        Flagpole(m, x, tip - 0.1f, z, 2.6f, White);
    }

    /// <summary>
    /// A town hall of the brick country between the Vistula and the Baltic: 0 as in Torun, a block with
    /// turrets and a mighty tower; 1 Krakow, the tower beside it with a crowned spire; 2 Luebeck, a screen of
    /// brick with wind holes; 3 one great gable to the market; 4 the tower in the middle of the front.
    /// </summary>
    private static KitMesh SlavicTownHall(int seed, int lod)
    {
        var rng = new Rng(seed * 1543 + 7);
        var m = new Mason("slavic town hall", seed, lod);
        int style = seed % 5;
        SlavicCoat c = SlavicGothicCoat(rng);
        SlavicSkin copper = Chance(rng, 0.5f) ? c.Dome : c.Roof;
        float h = Draw(rng, 10, 11.5f);
        bool pins = style is not (2 or 3);

        // A roof with a gable of brick at each end; the ridge along x or z.
        void Roofed(float x0, float x1, float z0, float z1, float top, float rise, bool alongX, int panels, int ends = 3, float eave = 0.35f, float inset = 0.03f)
        {
            float span = alongX ? z1 - z0 : x1 - x0, run = alongX ? x1 - x0 : z1 - z0;
            using (alongX ? m.At((x0 + x1) / 2, 0, (z0 + z1) / 2, QuarterTurn) : m.At((x0 + x1) / 2, 0, (z0 + z1) / 2))
            {
                bool a = (ends & 1) != 0, b = (ends & 2) != 0;
                m.Roof(new RoofPlan(span, -run / 2 + (a ? 0.27f : 0) + inset, run / 2 - (b ? 0.27f : 0) - inset, top, rise)
                {
                    Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = eave, VergeBack = 0, VergeFront = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint
                });
                if (b) SlavicCrowGable(m, new Facade(new(0, 0, run / 2), Vector3.UnitX), span, top, rise, panels, 0.5f, c, pins);
                if (!a && !m.Far) m.Poly(c.Wall, c.Tint, [new(span / 2, top, -run / 2), new(-span / 2, top, -run / 2), new(0, top + rise, -run / 2)]);
                if (!b && !m.Far) m.Poly(c.Wall, c.Tint, [new(-span / 2, top, run / 2), new(span / 2, top, run / 2), new(0, top + rise, run / 2)]);
                if (a) SlavicCrowGable(m, new Facade(new(0, 0, -run / 2), -Vector3.UnitX), span, top, rise, panels, 0.5f, c, pins);
            }
        }

        switch (style)
        {
            case 0:
            {
                SlavicHall(m, -13, 13, -8, 8, h, 3.7f, c, 0, -1);
                Roofed(-13, 13, -8, 8, h, 8.4f, true, 5);
                // A gable over the door and its short roof, running back into the great one.
                using (m.At(0, 0, 0)) m.Roof(new RoofPlan(7.6f, 2.8f, 7.6f, h, 4.0f) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.05f, VergeBack = 0, VergeFront = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
                SlavicCrowGable(m, new Facade(new(0, 0, 8.02f), Vector3.UnitX), 7.6f, h, 4.0f, 3, 0.5f, c, true);
                SlavicTownTower(m, -6.6f, -1.6f, 4.1f, h + 6, Draw(rng, 29, 33), 0, c, c.Roof, false);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        SlavicBartizan(m, sx * 13, sz * 8, 1.05f, h - 3.4f, h + 2.8f, 4.6f, c, copper);
                break;
            }
            case 1:
            {
                SlavicHall(m, -5.4f, 13, -8.5f, 6.6f, h, 3.6f, c, 0, 0);
                Roofed(-5.4f, 13, -8.5f, 6.6f, h, 8.0f, true, 5, 2);
                SlavicTownTower(m, -9, 3.4f, 3.95f, h - 1.5f, Draw(rng, 27, 31), 1, c, copper, true);
                SlavicHall(m, -12.4f, -5.4f, -8.2f, -0.4f, h * 0.72f, 3.4f, c, -1, -1, 12);
                using (m.At(-8.9f, 0, -4.3f)) m.Hip(c.Roof.Material, c.Roof.Tint, 7, 7.8f, h * 0.72f, 4.2f, 0.4f, 0.14f);
                SlavicLoggia(m, -4.6f, 12.8f, 6.6f, 3.2f, 4.4f, 5, c);
                break;
            }
            case 2:
            {
                SlavicHall(m, -13, 13, -9.4f, 6.8f, h, 4.8f, c, 0, 0);
                for (int i = 0; i < 3; i++) Roofed(-13 + i * 26 / 3f, -13 + (i + 1) * 26 / 3f, -9.4f, 6.8f, h, i == 1 ? 3.95f : 3.8f, false, 3, 1, m.Far ? 0 : 0.03f, i == 1 ? 0.07f : 0.03f);
                SlavicScreen(m, new Facade(new(0, 0, 6.8f), Vector3.UnitX), 26, h, 8.2f, c, copper);
                SlavicLoggia(m, -12.6f, 12.6f, 6.8f, 3.0f, 4.3f, 5, c);
                SlavicTownTower(m, 4.33f, -5.5f, 2.9f, h + 4.5f, Draw(rng, 28, 31), 1, c, copper, false);
                break;
            }
            case 3:
            {
                SlavicHall(m, -4.4f, 13, -9.4f, 9.2f, h, 3.5f, c, 0, 0);
                Roofed(-4.4f, 13, -9.4f, 9.2f, h, 9.6f, false, 7);
                SlavicTownTower(m, -8.6f, 4.6f, 4.15f, h - 1.5f, Draw(rng, 26, 30), 2, c, c.Roof, true);
                SlavicHall(m, -12.4f, -4.4f, -9.1f, 0.6f, h * 0.7f, 3.4f, c, -1, -1, 12);
                using (m.At(-8.4f, 0, -4.25f)) m.Hip(c.Roof.Material, c.Roof.Tint, 8, 9.7f, h * 0.7f, 4.4f, 0.4f, 0.14f);
                break;
            }
            default:
            {
                SlavicHall(m, -13, 13, -9.4f, 5, h, 3.7f, c, -1, 0);
                Roofed(-13, 13, -9.4f, 5, h, 7.6f, true, 5);
                SlavicTownTower(m, 0, 5.4f, 3.7f, h - 1, Draw(rng, 29, 33), 1, c, copper, true);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicLoggia(m, s > 0 ? 3.7f : -12.6f, s > 0 ? 12.6f : -3.7f, 5, 3.0f, 4.2f, 3, c, s < 0 ? 1 : 2);
                break;
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 2.3f + (style is 1 or 3 ? -8.8f : 0), 2.7f, (style is 1 ? 7.4f : style == 3 ? 8.8f : style == 4 ? 9.1f : style == 0 ? 8.0f : 9.8f) + 0.35f), Vector3.UnitZ);
        m.Mesh.Footprint = new(13.6f, 10);
        return m.Mesh;
    }

    /// <summary>An open walk of pointed arches before the ground floor, under a lean-to roof. x runs along the front, z is the wall behind.</summary>
    /// <param name="ends">1 if its left end is open, 2 its right; the others run into a wall.</param>
    private static void SlavicLoggia(Mason m, float x0, float x1, float z, float deep, float h, int bays, in SlavicCoat c, int ends = 3)
    {
        float wide = x1 - x0, front = z + deep, thick = 0.5f, up = deep * 0.55f, o = m.Far ? 0 : 0.3f;
        var f = new Facade(new((x0 + x1) / 2, 0, front), Vector3.UnitX);
        var arch = new Opening(0, 0, wide / bays * 0.72f, h * 0.82f, Head.Pointed, Fill.Open) { Frame = 0, Depth = thick };
        if (!m.Near)
        {
            m.Wall(f, wide, h, m.Far ? [] : Row(bays, wide, arch with { Fill = Fill.Dark }), c.Wall, c.Tint, false);
            for (int i = 0; i < bays && m.Far; i++)
            {
                float x = wide * ((i + 0.5f) / bays - 0.5f);
                m.Quad(KitMaterial.Iron, Rgb(0.24f, 0.22f, 0.21f), f.At(x - arch.W / 2, 0, 0.03f), f.At(x + arch.W / 2, 0, 0.03f), f.At(x + arch.W / 2, h * 0.65f, 0.03f), f.At(x - arch.W / 2, h * 0.65f, 0.03f));
            }
            m.Wall(new Facade(new(x1, 0, z + deep / 2), -Vector3.UnitZ), deep, h, [], c.Wall, c.Tint, false);
            m.Wall(new Facade(new(x0, 0, z + deep / 2), Vector3.UnitZ), deep, h, [], c.Wall, c.Tint, false);
        }
        else
        {
            List<Opening> holes = Row(bays, wide, arch);
            m.Wall(f, wide, h, holes, c.Wall, c.Tint, false);
            m.Wall(new Facade(f.At(0, 0, -thick), -f.Right), wide - 2 * thick, h, holes.Select(a => a with { X = -a.X, Depth = 0 }).ToList(), c.Wall, Times(c.Tint, 0.85f), false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                if ((ends & (s < 0 ? 1 : 2)) == 0) continue;
                var side = new Facade(new(s > 0 ? x1 : x0, 0, z + deep / 2), new(0, 0, -s));
                var end = arch with { X = s * thick * 0.5f, W = deep * 0.6f, H = h * 0.76f };
                m.Wall(side, deep, h, [end], c.Wall, c.Tint, false);
                m.Wall(new Facade(side.At(end.X, 0, -thick), -side.Right), deep - thick, h, [end with { X = 0, Depth = 0 }], c.Wall, Times(c.Tint, 0.85f), false);
            }
            for (int i = 0; i < bays && m.Near; i++) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Pointed, arch.W, arch.W * 0.8f, 4), holes[i].X, arch.H - arch.W * 0.8f, 0), 0.16f, 0.08f, c.TrimWork, c.Trim, 0, 1);
            SlavicCourse(m, f, wide / 2, h - 0.28f, 0.28f, 0.14f, c, true);
            // A paved floor one step up, and the ceiling.
            m.Box(KitMaterial.Ashlar, White, new(x0 - 0.05f, 0, z), new(x1 + 0.05f, 0.07f, front + 0.05f), Sides.Bottom | Sides.Back);
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.52f, 0.45f), new(x0 + 0.1f, h - 0.01f, z), new(x1 - 0.1f, h - 0.01f, z), new(x1 - 0.1f, h - 0.01f, front - 0.1f), new(x0 + 0.1f, h - 0.01f, front - 0.1f));
        }
        // The roof, closed at its ends.
        Vector3 a0 = new(x0 - o, h, front + o), b0 = new(x1 + o, h, front + o), b1 = new(x1 + o, h + up, z), a1 = new(x0 - o, h + up, z);
        m.Quad(c.Roof.Material, c.Roof.Tint, a0, b0, b1, a1, a1 - a0);
        Vector3 q0 = new(x0 - o, h, z), q1 = new(x1 + o, h, z);
        m.Poly(c.Wall, c.Tint, [b0, q1, b1]);
        m.Poly(c.Wall, c.Tint, [q0, a0, a1]);
        if (!m.Far)
        {
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.52f, 0.45f), a0, new(x0, h, front), new(x1, h, front), b0);
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.52f, 0.45f), q0, new(x0, h, z), new(x0, h, front), a0);
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.52f, 0.45f), b0, new(x1, h, front), new(x1, h, z), q1);
        }
    }

    /// <summary>
    /// The front of Luebeck's town hall: a wall that stands high above the eaves, pierced by great round
    /// holes so that the wind does not push it over, between turrets with pointed roofs.
    /// </summary>
    private static void SlavicScreen(Mason m, in Facade f, float width, float y, float rise, in SlavicCoat c, SlavicSkin roof)
    {
        const float thick = 0.6f;
        const int fields = 3;
        float w = width / fields;
        var g = new Facade(f.At(0, y, 0.04f), f.Right);
        var hole = new Opening(0, rise * 0.50f, w * 0.30f, w * 0.30f, Head.Circle, Fill.Open) { Frame = 0, Depth = thick };
        for (int i = 0; i < fields; i++)
        {
            // Each field on its own, so that one hole does not cut up the brickwork of the others.
            float x = -width / 2 + (i + 0.5f) * w;
            var part = new Facade(g.At(x, 0), g.Right);
            m.Wall(part, w, rise, m.Far ? [] : [hole], c.Wall, c.Tint, false);
            m.Wall(new Facade(part.At(0, 0, -thick), -g.Right), w, rise, m.Far ? [] : [hole with { Depth = 0 }], c.Wall, c.Tint, false);
            if (m.Far) m.Quad(KitMaterial.Slate, Rgb(0.6f, 0.66f, 0.75f), part.At(0, hole.Y, 0.05f), part.At(hole.W / 2, hole.Y + hole.H / 2, 0.05f), part.At(0, hole.Top, 0.05f), part.At(-hole.W / 2, hole.Y + hole.H / 2, 0.05f));
            SlavicRing(m, part, hole.Y + hole.H / 2, hole.W / 2, 0.24f, 0.13f, 12, c);
            for (int k = 0; k < 4; k++) SlavicNiche(m, part, (k - 1.5f) * w * 0.22f, 0.5f, w * 0.13f, rise * 0.38f, SlavicArch.Pointed, c, true, k is 1 or 2);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicNiche(m, part, s * w * 0.30f, rise * 0.50f, w * 0.13f, rise * 0.32f, SlavicArch.Pointed, c);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Quad(c.Wall, c.Tint, g.At(s * width / 2, 0, s > 0 ? 0 : -thick), g.At(s * width / 2, 0, s > 0 ? -thick : 0), g.At(s * width / 2, rise, s > 0 ? -thick : 0), g.At(s * width / 2, rise, s > 0 ? 0 : -thick));
        m.Quad(c.Wall, Times(c.Tint, 0.8f), g.At(-width / 2, rise), g.At(width / 2, rise), g.At(width / 2, rise, -thick), g.At(-width / 2, rise, -thick));
        if (!m.Far)
        {
            SlavicBar(m, g, c.TrimWork, c.Trim, -width / 2 - 0.08f, width / 2 + 0.08f, rise * 0.93f, rise + 0.12f, -thick - 0.1f, 0.14f);
        }
        for (int i = 0; i <= fields; i++)
        {
            Vector3 at = g.At(-width / 2 + i * w, 0, -thick / 2);
            SlavicBartizan(m, at.X, at.Z, 0.95f, y - 2.4f, y + rise + 1.6f, 4.8f, c, roof);
        }
    }

    /// <summary>A closed box in a wall's coordinates.</summary>
    private static void SlavicBar(Mason m, in Facade f, KitMaterial material, uint tint, float x0, float x1, float y0, float y1, float z0, float z1)
    {
        m.Slab(f, material, tint, x0, x1, y0, y1, z1, f.Right, z0);
        m.Quad(material, tint, f.At(x1, y0, z0), f.At(x0, y0, z0), f.At(x0, y1, z0), f.At(x1, y1, z0), f.Right);
    }

    /// <summary>A round moulding about a hole in the middle of a wall.</summary>
    private static void SlavicRing(Mason m, in Facade f, float y, float r, float wide, float proud, int count, in SlavicCoat c)
    {
        if (!m.Near) return;
        for (int i = 0; i < count; i++)
        {
            float a = MathF.Tau * i / count, b = MathF.Tau * (i + 1) / count;
            Vector2 p = new(MathF.Cos(a), MathF.Sin(a)), q = new(MathF.Cos(b), MathF.Sin(b)), o = new(0, y);
            float mid = r + wide * 0.4f, far = r + wide;
            m.Quad(c.TrimWork, c.Trim, f.At(p * far + o), f.At(q * far + o), f.At(q * mid + o, proud), f.At(p * mid + o, proud));
            m.Quad(c.TrimWork, Times(c.Trim, 0.9f), f.At(p * mid + o, proud), f.At(q * mid + o, proud), f.At(q * r + o), f.At(p * r + o));
        }
    }
}
