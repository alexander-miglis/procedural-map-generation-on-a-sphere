// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The kremlin: walls with swallow-tail merlons, towers under wooden tents, gates, the great tower.
public static partial class Architecture
{
    // ---- What walls and towers share --------------------------------------------------------------

    /// <summary>
    /// The stone of one town's walls. There are three sorts of curtain wall and more of towers, so all
    /// of them count by threes: 0 red brick with white dressings, 1 white limestone, 2 dark brick on boulders.
    /// </summary>
    private static SlavicCoat SlavicWorks(int seed)
    {
        SlavicSkin grey = new(KitMaterial.Planks, Rgb(0.88f, 0.84f, 0.80f)), brown = new(KitMaterial.Planks, Rgb(0.92f, 0.70f, 0.52f)), shingle = new(KitMaterial.Slate, Rgb(1, 0.82f, 0.66f));
        return (((seed % 3) + 3) % 3) switch
        {
            0 => new(KitMaterial.Brick, Rgb(1, 0.76f, 0.67f), KitMaterial.Plaster, Rgb(1, 0.98f, 0.94f), grey, SlavicGold, SlavicGold),
            1 => new(KitMaterial.Ashlar, Rgb(1, 0.98f, 0.93f), KitMaterial.Plaster, Rgb(1, 0.97f, 0.90f), brown, SlavicGold, SlavicGold),
            _ => new(KitMaterial.Brick, Rgb(0.90f, 0.66f, 0.56f), KitMaterial.Brick, Rgb(1, 0.90f, 0.80f), shingle, SlavicGold, SlavicGold)
        };
    }

    /// <summary>What the brick stands on.</summary>
    private static (KitMaterial Material, uint Tint) SlavicFooting(int seed) => seed % 3 == 2 ? (KitMaterial.Rubble, Rgb(0.95f, 0.93f, 0.92f)) : (KitMaterial.Ashlar, Rgb(1, 0.98f, 0.94f));

    /// <summary>A narrow loop with a stone round it, laid on the wall.</summary>
    private static void SlavicSlit(Mason m, in Facade f, float x, float y, float h, in SlavicCoat c)
    {
        if (m.Far) return;
        const float w = 0.09f;
        if (m.Near) m.Slab(f, c.TrimWork, c.Trim, x - 0.26f, x + 0.26f, y - 0.16f, y + h + 0.18f, 0.06f, default, -0.12f);
        else m.Quad(c.TrimWork, c.Trim, f.At(x - 0.26f, y - 0.16f, 0.019f), f.At(x + 0.26f, y - 0.16f, 0.019f), f.At(x + 0.26f, y + h + 0.18f, 0.019f), f.At(x - 0.26f, y + h + 0.18f, 0.019f));
        m.Quad(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), f.At(x - w, y, 0.067f), f.At(x + w, y, 0.067f), f.At(x + w, y + h, 0.067f), f.At(x - w, y + h, 0.067f));
    }

    /// <summary>A small door in a stone frame that stands out from the wall, or from its sloping foot.</summary>
    private static void SlavicPostern(Mason m, in Facade f, float y, float w, float h, float proud, in SlavicCoat c, float back = -0.3f)
    {
        m.Anchor("door", f.At(0, y, proud + 0.05f), f.Out);
        if (m.Far) return;
        m.Slab(f, c.TrimWork, c.Trim, -w / 2 - 0.22f, w / 2 + 0.22f, y, y + h + 0.24f, proud, default, back);
        m.Quad(KitMaterial.Planks, Rgb(0.85f, 0.62f, 0.46f), f.At(-w / 2, y + 0.04f, proud + 0.015f), f.At(w / 2, y + 0.04f, proud + 0.015f), f.At(w / 2, y + h, proud + 0.015f), f.At(-w / 2, y + h, proud + 0.015f));
    }

    /// <summary>The parapet of a round tower with sixteen sides, a swallow-tail merlon on every second one.</summary>
    private static void SlavicRingCrown(Mason m, float x, float z, float ring, float y, in SlavicCoat c, float breast, float merlon, float thick = 0.45f)
    {
        const int sides = 16;
        m.Lathe(c.Wall, c.Tint, x, z, sides, [new(ring, y), new(ring, y + breast), new(ring - thick, y + breast), new(ring - thick, y)], false, 0.5f);
        float flat = ring * MathF.Cos(MathF.PI / sides), w = 2 * flat * MathF.Tan(MathF.PI / sides) * 0.84f;
        for (int i = 0; i < sides; i += 2) SlavicMerlon(m, SlavicFacet(x, y + breast, z, flat - 0.012f, MathF.Tau * i / sides), -w / 2, w / 2, 0, merlon, thick - 0.05f, c.Wall, c.Tint);
    }

    /// <summary>The wooden tent over a tower's platform, on posts that stand inside the merlons.</summary>
    /// <param name="stands">How far from the middle the posts stand.</param>
    private static float SlavicCanopy(Mason m, float x, float z, int sides, float flat, float floor, float eave, float h, float stands, SlavicSkin skin, float lookout, uint timber)
    {
        if (!m.Far)
            for (int i = 0; i < 4; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 4, r = sides == 4 ? stands * MathF.Sqrt(2) : stands;
                m.Block(KitMaterial.Timber, timber, x + MathF.Sin(a) * r, floor, z + MathF.Cos(a) * r, 0.3f, eave - floor, 0.3f, Sides.Bottom | Sides.Top);
            }
        return SlavicSpire(m, x, eave, z, sides, flat, h, 0.4f, skin, lookout, true, true);
    }

    // ---- Curtain wall -----------------------------------------------------------------------------

    /// <summary>
    /// A stretch of kremlin wall along x, its outside to +z, both ends flat at exactly half the length.
    /// Inside, wide blind arches carry the walk.
    /// </summary>
    private static KitMesh SlavicCurtainWall(int seed, float length, int lod)
    {
        length = Math.Max(1.5f, length);
        var m = new Mason("slavic curtain wall", seed, lod);
        SlavicCoat c = SlavicWorks(seed);
        (KitMaterial footing, uint pale) = SlavicFooting(seed);
        const float t = WallThickness / 2, batter = 0.38f, foot = 1.5f, over = 0.16f;
        float half = length / 2;
        var front = new Facade(new(0, foot, t), Vector3.UnitX);
        var back = new Facade(new(0, 0, -t), -Vector3.UnitX);

        m.Quad(footing, pale, new(-half, 0, t + batter), new(half, 0, t + batter), new(half, foot, t), new(-half, foot, t));
        int bays = Math.Max(1, (int)MathF.Round(length / 5.6f));
        m.Wall(front, length, WallWalk - foot, [], c.Wall, c.Tint);
        for (int i = 0; i < bays && length > 3; i++) SlavicSlit(m, front, -half + length * (i + 0.5f) / bays, i % 2 == 0 ? 1.1f : 2.7f, 0.95f, c);
        float bay = length / bays;
        var arch = new Opening(0, 0.5f, bay * 0.68f, 4.9f, Head.Round, Fill.Dark) { Frame = 0, Depth = 0.7f };
        m.Wall(back, length, WallWalk, m.Near && bay > 3 ? Row(bays, length, arch with { H = Math.Min(5.4f, 2.7f + bay * 0.34f) }) : [], c.Wall, c.Tint, false);
        m.Quad(KitMaterial.Cobble, Times(c.Tint, 0.95f), new(-half, WallWalk, t), new(half, WallWalk, t), new(half, WallWalk, -t), new(-half, WallWalk, -t), Vector3.UnitX);

        // A roll of white stone runs along the top of the foot, another under the merlons.
        if (m.Near)
        {
            // They stop a hair short of the ends, which other stretches touch.
            float run = half - 0.006f;
            m.Slab(front, footing, pale, -run, run, -0.1f, 0.1f, 0.12f, front.Right);
            SlavicTeeth(m, front, -run, run, WallWalk - foot - 0.42f, 0.4f, c.Wall, Times(c.Tint, 0.9f));
            m.Slab(front, c.TrimWork, c.Trim, -run, run, WallWalk - foot - 0.02f, WallWalk - foot + 0.18f, over + 0.05f, front.Right);
            m.Box(KitMaterial.Ashlar, pale, new(-run, WallWalk, -t + 0.006f), new(run, WallWalk + 0.2f, -t + 0.3f), Sides.Bottom);
        }
        float at = m.Far ? 0 : over;
        if (m.Middle) m.Quad(c.Wall, c.Tint, new(-half, WallWalk, t), new(half, WallWalk, t), new(half, WallWalk, t + at), new(-half, WallWalk, t + at));
        SlavicMerlons(m, new Facade(new(0, 0, t + at), Vector3.UnitX), -half, half, WallWalk, 0.5f, c.Wall, c.Tint, 0.75f, 1.45f, 3.0f);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 P(float y, float z) => new(s * half, y, z);
            Vector3[] section = [P(0, t), P(0, -t), P(WallWalk, -t), P(WallWalk, t)], toe = [P(0, t + batter), P(0, t), P(foot, t)];
            if (s < 0) { Array.Reverse(section); Array.Reverse(toe); }
            m.Poly(c.Wall, c.Tint, section);
            m.Poly(footing, pale, toe);
        }
        m.Mesh.Footprint = new(half, WallHalfDepth);
        return m.Mesh;
    }

    // ---- Towers in the wall -----------------------------------------------------------------------

    /// <summary>
    /// A round tower of a kremlin: loops, a crown of merlons on a cornice, a wooden tent. Doors open to
    /// the walk at -x and +x and at its foot to the town (-z).
    /// </summary>
    private static KitMesh SlavicRoundTower(int seed, int lod)
    {
        var rng = new Rng(seed * 733 + 19);
        var m = new Mason("slavic round tower", seed, lod);
        SlavicCoat c = SlavicWorks(seed);
        (KitMaterial footing, uint pale) = SlavicFooting(seed);
        const int sides = 16;
        const float r = 3.85f, breast = 0.8f, merlon = 1.35f;
        float top = WallWalk + Draw(rng, 4.2f, 6.4f), ring = r + 0.38f, eave = top + breast + merlon + 0.25f, k = MathF.Cos(MathF.PI / sides);
        // One in two has a slimmer storey on the platform instead of an open one.
        bool stage = seed % 5 is 1 or 4;
        uint timber = Rgb(0.72f, 0.60f, 0.50f);
        if (m.Far)
        {
            if (!stage) m.Lathe(footing, pale, 0, 0, 8, [new(r + 0.15f, 0), new(r, 1.7f)], false, 0.5f);
            m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(r, stage ? 0 : 1.7f), new(r, top), new(ring, top), new(ring, stage ? top + 1.4f : eave), new(0.05f, stage ? top + 1.41f : eave + 0.01f)], false, 0.5f);
        }
        else
        {
            m.Lathe(footing, pale, 0, 0, sides, [new(r + 0.42f, 0), new(r, 1.7f)], false, 0.5f);
            m.Lathe(c.Wall, c.Tint, 0, 0, sides, [new(r, 1.7f), new(r, top - 0.5f)], false, 0.5f);
            m.Lathe(c.TrimWork, c.Trim, 0, 0, sides, m.Near ? [new(r - 0.02f, top - 0.95f), new(r + 0.16f, top - 0.8f), new(r + 0.16f, top - 0.45f), new(ring + 0.04f, top - 0.2f), new(ring + 0.04f, top), new(0.05f, top + 0.02f)] : [new(r - 0.02f, top - 0.7f), new(ring + 0.02f, top), new(0.05f, top + 0.02f)], false, 0.5f);
            if (m.Near) m.Lathe(footing, pale, 0, 0, sides, [new(r - 0.02f, 1.6f), new(r + 0.12f, 1.68f), new(r + 0.12f, 1.84f), new(r - 0.02f, 1.92f)], false, 0.5f);
            if (m.Near) m.Lathe(c.TrimWork, c.Trim, 0, 0, sides, [new(r - 0.02f, WallWalk - 0.45f), new(r + 0.1f, WallWalk - 0.38f), new(r + 0.1f, WallWalk - 0.22f), new(r - 0.02f, WallWalk - 0.15f)], false, 0.5f);
            SlavicRingCrown(m, 0, 0, ring, top, c, breast, merlon);
        }
        for (int i = 0; i < sides; i++)
        {
            Facade f = SlavicFacet(0, 0, 0, r * k, MathF.Tau * i / sides);
            if (i is 1 or 15 or 13 or 3) SlavicSlit(m, f, 0, 3.4f, 1.0f, c);
            if (i is 0 or 2 or 14 or 7 or 9) SlavicSlit(m, f, 0, top - 2.6f, 1.0f, c);
            if (i is 0 or 7) m.Anchor("window", f.At(0, top - 2.1f, 0.1f), f.Out);
            if (i == 8) SlavicPostern(m, f, 0, 1.0f, 2.0f, 0.52f, c, -0.1f);
            if (i is 4 or 12) SlavicPostern(m, f, WallWalk + 0.02f, 0.85f, 1.85f, 0.1f, c);
        }
        float tip;
        if (stage)
        {
            float flat = r * 0.66f, up = 3.6f, face = 2 * flat * MathF.Tan(MathF.PI / 8);
            m.Lathe(c.Wall, c.Tint, 0, 0, 8, [new(flat / MathF.Cos(MathF.PI / 8), top), new(flat / MathF.Cos(MathF.PI / 8), top + up)], false, 0.5f);
            for (int i = 0; i < 8; i++) SlavicNiche(m, SlavicFacet(0, top, 0, flat, MathF.Tau * i / 8), 0, breast + 0.25f, face * 0.5f, up - breast - 0.75f, SlavicArch.Round, c, true, true);
            tip = SlavicSpire(m, 0, top + up, 0, 8, flat, r * Draw(rng, 1.9f, 2.4f), 0.4f, c.Roof, 0.9f, true);
        }
        else tip = SlavicCanopy(m, 0, 0, 8, ring - 0.1f, top, eave, r * Draw(rng, 1.9f, 2.5f), r - 0.75f, c.Roof, seed % 5 == 3 ? 0 : 1.1f, timber);
        Flagpole(m, 0, tip - 0.1f, 0, 2.0f, timber);
        m.Mesh.Footprint = new(4.45f, 4.45f);
        return m.Mesh;
    }

    /// <summary>A square tower of a kremlin, half before the wall and half behind it, with doors as the round one has.</summary>
    private static KitMesh SlavicSquareTower(int seed, int lod)
    {
        var rng = new Rng(seed * 857 + 31);
        var m = new Mason("slavic square tower", seed, lod);
        SlavicCoat c = SlavicWorks(seed);
        (KitMaterial footing, uint pale) = SlavicFooting(seed);
        const float h = 3.75f, breast = 0.8f, merlon = 1.35f;
        float top = WallWalk + Draw(rng, 4.4f, 6.6f), eave = top + breast + merlon + 0.25f, q = MathF.Sqrt(2);
        bool stage = seed % 5 is 0 or 2;
        uint timber = Rgb(0.72f, 0.60f, 0.50f);
        m.Lathe(footing, pale, 0, 0, 4, [new((h + (m.Far ? 0.1f : 0.4f)) * q, 0), new(h * q, 1.7f)], false, 0.5f);
        for (int s = 0; s < 4; s++)
        {
            const float from = 1.7f;
            Facade f = Facade.Around(s, -h, h, -h, h), g = new(f.At(0, from), f.Right);
            m.Wall(g, 2 * h, (m.Far ? stage ? top + 1.4f : eave : top) - from, [], c.Wall, c.Tint, !m.Far);
            if (s == 2) SlavicPostern(m, f, 0, 1.0f, 2.0f, 0.5f, c, -0.1f);
            else if (s != 0) SlavicPostern(m, f, WallWalk + 0.02f, 0.85f, 1.85f, 0.1f, c);
            m.Anchor("window", f.At(0, top - 2.2f, 0.1f), f.Out);
            if (m.Far) continue;
            if (m.Near)
            {
                SlavicCourse(m, f, h, 1.62f, 0.2f, 0.12f, c with { TrimWork = footing, Trim = pale }, s % 2 == 0);
                SlavicCourse(m, f, h, top - 0.35f, 0.35f, 0.33f, c, s % 2 == 0);
                SlavicTeeth(m, f, -h + 0.1f, h - 0.1f, top - 0.76f, 0.4f, c.TrimWork, c.Trim);
                if (s is 0 or 2) SlavicCourse(m, f, h, WallWalk - 0.4f, 0.2f, 0.1f, c, false);
            }
            else SlavicCourse(m, f, h, top - 0.45f, 0.45f, 0.33f, c, s % 2 == 0);
            if (s == 0) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicSlit(m, f, t * h * 0.45f, 3.4f, 1.0f, c);
            // Three white fields high up, the middle one with a window.
            float sill = Math.Max(top - 3.2f, WallWalk + 2.4f);
            for (int i = -1; i <= 1; i++) SlavicNiche(m, f, i * h * 0.56f, sill, i == 0 ? 1.0f : 0.8f, top - 1.2f - sill, seed % 3 == 1 ? SlavicArch.Round : SlavicArch.Keel, c, true, i == 0 || s == 0);
        }
        float lid = m.Far ? stage ? top + 1.4f : eave : top + 0.03f, o = m.Far ? h : h + 0.28f;
        m.Quad(KitMaterial.Planks, Rgb(0.8f, 0.72f, 0.66f), new(-o, lid, o), new(o, lid, o), new(o, lid, -o), new(-o, lid, -o));
        if (!m.Far) SlavicCrown(m, 0, 0, h + 0.3f, top, c.Wall, c.Tint, 0.45f, breast, merlon);
        float tip;
        if (stage)
        {
            // A slimmer storey stands on the platform and has the tent.
            float half = h * 0.66f, up = 3.7f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half, top);
                m.Wall(f, 2 * half, up, [], c.Wall, c.Tint, false);
                for (int i = -1; i <= 1; i++) SlavicNiche(m, f, i * half * 0.6f, breast + 0.3f, half * 0.4f, up - breast - 0.7f, SlavicArch.Round, c, true, i == 0);
            }
            tip = SlavicSpire(m, 0, top + up, 0, 4, half, h * Draw(rng, 2.0f, 2.5f), 0.45f, c.Roof, 1.0f, true);
        }
        else tip = SlavicCanopy(m, 0, 0, 4, h + 0.05f, top, eave, h * Draw(rng, 1.8f, 2.4f), h - 0.7f, c.Roof, seed % 5 == 1 ? 0 : 1.2f, timber);
        Flagpole(m, 0, tip - 0.1f, 0, 2.0f, timber);
        m.Mesh.Footprint = new(4.4f, 4.4f);
        return m.Mesh;
    }

    // ---- Gate -------------------------------------------------------------------------------------

    /// <summary>An icon over a gate: gold ground, a figure in red and blue with a halo, under a little keel.</summary>
    private static void SlavicIcon(Mason m, in Facade f, float y, float w, float h, in SlavicCoat c)
    {
        if (m.Far) return;
        Facade g = f;
        void Leaf(uint tint, float z, params ReadOnlySpan<Vector2> p)
        {
            var q = new Vector3[p.Length];
            for (int i = 0; i < q.Length; i++) q[i] = g.At(p[i].X * w, y + p[i].Y * h, z);
            m.Poly(KitMaterial.Plaster, tint, q);
        }
        Vector2[] frame = SlavicLegs(SlavicCurve(SlavicArch.Keel, w, w * 0.55f, m.Pick(5, 2, 1)), 0, y + h - w * 0.55f, y);
        var field = new Vector3[frame.Length];
        for (int i = 0; i < field.Length; i++) field[i] = f.At(frame[i], 0.02f);
        // The keel is hollow at its shoulders: fanned out from the middle of the foot.
        for (int i = 0; i + 1 < field.Length; i++) m.Poly(KitMaterial.Plaster, SlavicGoldTint, [f.At(0, y, 0.02f), field[i], field[i + 1]]);
        Leaf(Rgb(0.55f, 0.13f, 0.12f), m.Near ? 0.04f : 0.027f, new(-0.30f, 0.02f), new(0.30f, 0.02f), new(0.20f, 0.52f), new(-0.20f, 0.52f));
        if (m.Near) Leaf(Rgb(0.16f, 0.24f, 0.48f), 0.055f, new(-0.10f, 0.02f), new(0.26f, 0.02f), new(0.17f, 0.48f), new(0.02f, 0.50f));
        if (m.Near)
        {
            Leaf(Rgb(0.95f, 0.88f, 0.62f), 0.045f, new(-0.17f, 0.60f), new(-0.10f, 0.50f), new(0.10f, 0.50f), new(0.17f, 0.60f), new(0.12f, 0.72f), new(-0.12f, 0.72f));
            Leaf(Rgb(0.62f, 0.42f, 0.30f), 0.06f, new(-0.08f, 0.60f), new(0, 0.52f), new(0.08f, 0.60f), new(0.06f, 0.68f), new(-0.06f, 0.68f));
        }
        SlavicMould(m, f, frame, w * 0.12f, 0.22f, c.TrimWork, c.Trim);
    }

    /// <summary>
    /// The gate of a kremlin. The road runs along z through x = 0; the walls join at x = +-7. 0 and 3 rise in
    /// stages to a tent, 1 is a golden gate with a church on it, 2 and 4 a tower between two round ones.
    /// </summary>
    private static KitMesh SlavicGatehouse(int seed, int lod)
    {
        var rng = new Rng(seed * 1123 + 3);
        var m = new Mason("slavic gatehouse", seed, lod);
        SlavicCoat c = SlavicWorks(seed);
        (KitMaterial footing, uint pale) = SlavicFooting(seed);
        int style = seed % 5;
        bool twin = style is 2 or 4;
        float half = twin ? 4.3f : 4.7f, z1 = twin ? 3.6f : 4.6f, z0 = twin ? -4.4f : -4.6f, deep = z1 - z0, zc = (z0 + z1) / 2;
        float top = style switch { 0 => 13.4f, 1 => 11.2f, 3 => 12.0f, _ => 12.6f };
        uint timber = Rgb(0.72f, 0.58f, 0.46f);
        var gate = new Opening(0, 0, GateWidth, GateHeight, Head.Round, Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.4f, Depth = deep };
        SlavicArch head = style == 1 ? SlavicArch.Round : twin ? SlavicArch.Pointed : SlavicArch.Keel;

        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -half, half, z0, z1);
            float w = s % 2 == 0 ? 2 * half : deep;
            m.Wall(f, w, top, s switch { 0 => [gate], 2 => [gate with { Depth = 0 }], _ => [] }, c.Wall, c.Tint);
            if (m.Far) continue;
            // The stone foot stops at the road.
            if (s % 2 == 0)
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float inner = GateWidth / 2 + 0.9f, a = t > 0 ? inner : -half - 0.2f, b = t > 0 ? half + 0.2f : -inner;
                    if (twin) { if (s == 0) continue; }
                    if (m.Near) m.Slab(f, footing, pale, a, b, 0, 1.5f, 0.2f);
                    else m.Quad(footing, pale, f.At(a + (t < 0 ? 0.2f : 0), 0, 0.019f), f.At(b - (t > 0 ? 0.2f : 0), 0, 0.019f), f.At(b - (t > 0 ? 0.2f : 0), 1.5f, 0.019f), f.At(a + (t < 0 ? 0.2f : 0), 1.5f, 0.019f));
                }
            else if (m.Near && !twin) m.Slab(f, footing, pale, -w / 2, w / 2, 0, 1.5f, 0.2f);
            SlavicCourse(m, f, w / 2, top - 0.4f, 0.4f, 0.33f, c, s % 2 == 0);
            if (style != 1) SlavicTeeth(m, f, -w / 2 + 0.1f, w / 2 - 0.1f, top - 0.84f, 0.42f, c.TrimWork, c.Trim);
            if (s % 2 == 1) { for (int i = -1; i <= 1 && style != 1 && m.Near; i++) SlavicNiche(m, f, i * w * 0.27f, top - 3.0f, 1.0f, 1.9f, head, c, false, i == 0); continue; }
            // The arch steps back in a second ring, and strips at the corners run up to the cornice.
            if (m.Near) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Round, GateWidth + 0.86f, GateWidth / 2 + 0.43f, 7), 0, GateHeight - GateWidth / 2, 0), 0.45f, 0.35f, c.Wall, Times(c.Tint, 0.9f));
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, f, t * (half - 0.42f) - 0.4f, t * (half - 0.42f) + 0.4f, 0, top - 0.4f, 0.16f, c, t);
            if (s == 0)
            {
                SlavicIcon(m, f, GateHeight + 1.1f, 1.7f, 2.9f, c);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicNiche(m, f, t * half * 0.52f, GateHeight + 1.2f, 1.0f, 2.5f, head, c, true, true);
            }
            for (int i = 0; i < 5 && style != 1; i++) SlavicNiche(m, f, (i - 2) * half * 0.34f, top - 2.9f, 0.9f, 1.8f, head, c, false, i % 2 == 0);
        }
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -half, half, z0, z1);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("window", f.At(t * half * 0.52f, GateHeight + 2.4f, 0.1f), f.Out);
        }
        float o = m.Far ? 0 : 0.28f, gap = m.Far ? 0 : 0.03f, lid = top + gap;
        m.Quad(KitMaterial.Planks, Rgb(0.8f, 0.72f, 0.66f), new(-half - o, lid, z1 + o), new(half + o, lid, z1 + o), new(half + o, lid, z0 - o), new(-half - o, lid, z0 - o));

        // Shoulders that the walls run into, with doors to the walk.
        const float join = 7.35f;
        float sz = 1.9f, high = twin ? WallWalk + 0.02f : WallWalk + 2.6f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (twin)
            {
                // Round towers to either side, before the wall and behind it.
                float r = 2.65f, x = s * (half + 0.55f), z = 1.35f, up = WallWalk + 4.6f, ring = r + 0.3f;
                m.Lathe(c.Wall, c.Tint, x, z, m.Pick(16, 10, 6), m.Far ? [new(r, 0), new(r, up), new(ring, up), new(ring, up + 1.4f)] : [new(r + 0.35f, 0), new(r, 1.6f), new(r, up - 0.4f), new(ring + 0.03f, up - 0.1f), new(ring + 0.03f, up), new(0.05f, up + 0.02f)], !m.Near, 0.5f);
                if (m.Near) SlavicRingCrown(m, x, z, ring, up, c, 0.7f, 0.95f, 0.35f);
                else if (m.Middle) m.Lathe(c.Wall, c.Tint, x, z, 10, [new(ring, up), new(ring, up + 1.2f), new(ring - 0.35f, up + 1.2f), new(ring - 0.35f, up)], true, 0.5f);
                SlavicSpire(m, x, up + (m.Far ? 1.38f : 1.75f), z, m.Far ? 6 : 8, ring - 0.1f, r * 2.3f, 0.35f, c.Roof, 0, true, true);
                if (m.Near) for (int i = 0; i < 4; i++) m.Block(KitMaterial.Timber, timber, x + MathF.Sin(i * 1.571f + 0.6f) * (r - 0.6f), up, z + MathF.Cos(i * 1.571f + 0.6f) * (r - 0.6f), 0.22f, 1.75f, 0.22f, Sides.Top | Sides.Bottom);
                float k = MathF.Cos(MathF.PI / 16);
                foreach (int i in (ReadOnlySpan<int>)[0, s > 0 ? 2 : 14, s > 0 ? 3 : 13])
                {
                    Facade f = SlavicFacet(x, 0, z, r * k, MathF.Tau * i / 16);
                    if (m.Near) SlavicSlit(m, f, 0, i == 0 ? 3.0f : 5.4f, 1.0f, c);
                    if (m.Near && i != 3 && i != 13) SlavicSlit(m, f, 0, up - 2.2f, 1.0f, c);
                }
                // A block behind the round tower takes the wall in.
                float a = s * half, b = s * join;
                m.Box(c.Wall, c.Tint, new(Math.Min(a, b), 0, -sz), new(Math.Max(a, b), up - 1.2f, sz * 0.6f), Sides.Bottom | (s > 0 ? Sides.Left : Sides.Right));
                SlavicPostern(m, new Facade(new(b, 0, -0.1f), new(0, 0, -s)), WallWalk + 0.02f, 0.85f, 1.8f, 0.1f, c);
                continue;
            }
            for (int e = 0; e < 4; e++)
            {
                if (e == (s > 0 ? 3 : 1)) continue;
                float x0 = Math.Min(s * half, s * join), x1 = Math.Max(s * half, s * join);
                Facade f = Facade.Around(e, x0, x1, -sz, sz);
                float w = e % 2 == 0 ? x1 - x0 : 2 * sz;
                m.Wall(f, w, high, [], c.Wall, c.Tint);
                if (e % 2 == 1) SlavicPostern(m, f, WallWalk + 0.02f, 0.85f, 1.85f, 0.1f, c);
                else
                {
                    SlavicSlit(m, f, 0, 4.0f, 1.0f, c);
                    // It begins where the foot of the great tower ends.
                    bool left = e == 0 == s > 0;
                    if (m.Near) m.Slab(f, footing, pale, -w / 2 + (left ? 0.2f : 0), w / 2 - (left ? 0 : 0.2f), 0, 1.5f, 0.2f);
                    else if (m.Middle) m.Quad(footing, pale, f.At(-w / 2, 0, 0.019f), f.At(w / 2, 0, 0.019f), f.At(w / 2, 1.5f, 0.019f), f.At(-w / 2, 1.5f, 0.019f));
                }
                if (!m.Far) SlavicMerlons(m, new Facade(f.At(0, 0, 0.12f), f.Right), e % 2 == 0 ? -w / 2 - (e == 0 == s > 0 ? 0 : 0.12f) : -w / 2 + 0.33f, e % 2 == 0 ? w / 2 + (e == 0 == s > 0 ? 0.12f : 0) : w / 2 - 0.33f, high, 0.45f, c.Wall, c.Tint, 0.7f, m.Middle ? 0.79f : 1.2f, 2.4f, e % 2 == 0);
                float reach = e % 2 == 0 ? w / 2 + 0.12f : w / 2;
                if (!m.Far) m.Quad(c.Wall, Times(c.Tint, 0.8f), f.At(-reach, high), f.At(reach, high), f.At(reach, high, 0.12f), f.At(-reach, high, 0.12f));
            }
            m.Quad(KitMaterial.Cobble, White, new(Math.Min(s * half, s * join), high + gap, sz), new(Math.Max(s * half, s * join), high + gap, sz), new(Math.Max(s * half, s * join), high + gap, -sz), new(Math.Min(s * half, s * join), high + gap, -sz));
        }

        float tip;
        if (style == 1)
        {
            // The church of the golden gate.
            float w = 3.1f;
            if (!m.Far) SlavicSkirt();
            SlavicCube(m, -w, w, zc - w, zc + w, top, 6.2f, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], SlavicArch.Keel, c with { Roof = new(KitMaterial.Plaster, Rgb(0.42f, 0.56f, 0.48f)) }, false, false, 1, 1.2f);
            SlavicTurret(m, 0, top + 7.2f, zc, 1.55f, 2.7f, 1.0f, SlavicHat.Helmet, SlavicGold, c, 6, false);
            tip = top + 14;
            m.Anchor("flag", new(half - 0.5f, top + 5.2f, z1 - 0.5f), Vector3.UnitY);
            if (m.Near) m.Lathe(KitMaterial.Timber, timber, half - 0.5f, z1 - 0.5f, 5, [new(0.06f, top), new(0.035f, top + 5.2f), new(0.004f, top + 5.25f)]);
        }
        else if (twin)
        {
            // A high roof with a lantern, as over the gates of Krakow.
            SlavicSkirt();
            tip = SlavicSpire(m, 0, top + (m.Far ? 0 : 0.5f), zc, 4, 3.3f, m.Far ? 10 : 9.5f, 0.1f, style == 2 ? new(KitMaterial.RoofTile, Rgb(1, 0.76f, 0.64f)) : c.Roof, 1.3f, true);
            Flagpole(m, 0, tip - 0.1f, zc, 2.2f, timber);
        }
        else
        {
            SlavicSkirt();
            // A slimmer storey of white arches, an octagon where the watch looks out, and the tent.
            float w = 3.4f, up = style == 0 ? 5.6f : 4.4f, flat = 2.7f, k = 1 / MathF.Cos(MathF.PI / 8), oct = 3.0f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -w, w, zc - w, zc + w, top);
                m.Wall(f, 2 * w, up, [], c.Wall, c.Tint, false);
                m.Anchor("window", f.At(0, up * 0.55f, 0.1f), f.Out);
                if (m.Far) continue;
                for (int i = -1; i <= 1; i++) SlavicNiche(m, f, i * w * 0.6f, 1.3f, 1.25f, up - 2.2f, SlavicArch.Round, c, true, true);
                SlavicCourse(m, f, w, up - 0.35f, 0.35f, 0.25f, c, s % 2 == 0);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicKokoshnik(m, new Facade(f.At(0, up + 0.02f), f.Right), t * w * 0.49f, 0, w * 0.64f, w * 0.48f, SlavicArch.Keel, 1.0f, c, c.Tint);
            }
            m.Quad(c.Roof.Material, c.Roof.Tint, new(-w, top + up, zc + w), new(w, top + up, zc + w), new(w, top + up, zc - w), new(-w, top + up, zc - w));
            float y = top + up;
            m.Lathe(c.Wall, c.Tint, 0, zc, 8, [new(flat * k, y), new(flat * k, y + oct)], false, 0.5f);
            for (int i = 0; i < 8; i += m.Far ? 2 : 1)
            {
                Facade f = SlavicFacet(0, y, zc, flat, MathF.Tau * i / 8);
                Vector2[] look = SlavicLegs(SlavicCurve(SlavicArch.Round, 1.24f, 0.62f, m.Pick(4, 2, 1)), 0, 1.85f, 0.55f);
                var dark = new Vector3[look.Length];
                for (int j = 0; j < dark.Length; j++) dark[j] = f.At(look[j], 0.02f);
                m.Poly(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), dark);
                if (m.Near) SlavicMould(m, f, look, 0.18f, 0.12f, c.TrimWork, c.Trim, 0, 1);
            }
            if (!m.Far) m.Lathe(c.TrimWork, c.Trim, 0, zc, 8, [new(flat * k - 0.02f, y + oct - 0.3f), new((flat + 0.2f) * k, y + oct - 0.15f), new((flat + 0.2f) * k, y + oct), new((flat - 0.3f) * k, y + oct + 0.02f)], false, 0.5f);
            tip = SlavicSpire(m, 0, y + oct + 0.1f, zc, 8, flat, style == 0 ? 10.5f : 8.6f, 0.4f, style == 0 ? new(KitMaterial.RoofTile, Rgb(0.42f, 0.80f, 0.60f)) : c.Roof, style == 0 ? 0 : 0.9f, true);
            Flagpole(m, 0, tip - 0.1f, zc, 2.4f, timber);
        }

        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Anchor("torch", new(s * (GateWidth / 2 + 0.95f), 2.7f, z1 + 0.5f), Vector3.UnitZ);
            if (!m.Near) continue;
            m.Beam(KitMaterial.Timber, timber, new(s * (GateWidth / 2 + 0.95f), 2.05f, z1 + 0.1f), new(s * (GateWidth / 2 + 0.95f), 2.6f, z1 + 0.5f), 0.08f, 0.08f);
            float px = s * (GateWidth / 2 - 0.02f), ix = s * (GateWidth / 2 - 0.14f);
            m.Box(KitMaterial.Planks, Rgb(0.8f, 0.6f, 0.46f), new(Math.Min(px, ix), 0.05f, z0 + 0.5f), new(Math.Max(px, ix), GateHeight - GateWidth / 2 + 0.3f, z0 + 0.5f + GateWidth / 2), s > 0 ? Sides.Right : Sides.Left);
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);
        if (!m.Far)
        {
            // The grille, hoisted to just above the head of a rider.
            float hung = 2.75f, z = z1 - 0.9f, wide = GateWidth / 2, spring = GateHeight - wide;
            int bars = m.Pick(9, 5, 0);
            for (int i = 0; i < bars; i++)
            {
                float x = wide * (2 * (i + 0.5f) / bars - 1);
                m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.72f, 0.66f), new(x, hung - 0.2f, z), new(x, spring + MathF.Sqrt(Math.Max(0, wide * wide - x * x)) + 0.05f, z), 0.075f, 0.075f, false);
            }
            for (int i = 0; i < 4 && m.Near; i++)
            {
                float y = hung + 0.12f + i * 0.5f, reach = y < spring ? wide : MathF.Sqrt(Math.Max(0, wide * wide - (y - spring) * (y - spring)));
                m.Beam(KitMaterial.Timber, timber, new(-reach, y, z), new(reach, y, z), 0.11f, 0.11f, false);
            }
        }
        m.Mesh.Footprint = new(join + 0.1f, 5.2f);
        return m.Mesh;

        // The merlons round the great platform.
        void SlavicSkirt()
        {
            if (m.Far) return;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half - 0.3f, half + 0.3f, z0 - 0.3f, z1 + 0.3f);
                float run = s % 2 == 0 ? half + 0.3f : deep / 2 + 0.3f - 0.45f;
                SlavicMerlons(m, f, -run, run, top, 0.45f, c.Wall, c.Tint, 0.8f, 1.35f, 3.2f, s % 2 == 0);
            }
        }
    }
}
