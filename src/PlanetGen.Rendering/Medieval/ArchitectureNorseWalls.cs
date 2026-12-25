// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// How the Norse fortify a town: boulders below, tarred timber above, and a roof over every man on watch.
public static partial class Architecture
{
    /// <summary>All pieces of one town's wall take their colours from the seed alone, so that they match.</summary>
    private static NorseLook NorseWorks(int seed) => NorseLook.Of(seed, new Rng(seed ^ 0x5A17));

    /// <summary>A hatch in the boards of a hoarding, to shoot and to drop things from.</summary>
    private static Opening NorseHatch(float y, float w, float h, uint trim) => new(0, y, w, h, Head.Flat, Fill.Dark) { FrameTint = trim, Frame = 0.09f, Depth = 0.2f };

    /// <summary>
    /// The struts and the floor of something that stands out over a stone body on all four sides.
    /// </summary>
    /// <param name="hx">Half the width of the stone; <paramref name="hz"/> half its depth.</param>
    private static void NorseOutreach(Mason m, float hx, float hz, float y, float over, NorseLook c, float spacing = 2.3f)
    {
        float x = hx + over, z = hz + over;
        m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-x, y, -z), new(x, y, -z), new(x, y, z), new(-x, y, z), Vector3.UnitX);
        if (!m.Near) return;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hx, hx, -hz, hz, y);
            float wide = 2 * (s % 2 == 0 ? hx : hz);
            int n = Math.Max(2, (int)MathF.Round(wide / spacing));
            for (int i = 0; i < n; i++)
            {
                float at = -wide / 2 + wide * (i + 0.5f) / n;
                m.Beam(KitMaterial.Timber, c.Post, f.At(at, -over * 1.7f, -0.12f), f.At(at, 0.13f, over - 0.15f), 0.165f, 0.2f, false);
            }
        }
    }

    /// <summary>
    /// A boarded fighting floor standing out over the top of a square tower, under a steep roof: a pyramid,
    /// or a ridge along local z with beasts on it.
    /// </summary>
    /// <returns>Height of the top of the roof.</returns>
    private static float NorseHoard(Mason m, float hx, float hz, float y, float over, float high, float rise, NorseLook c, bool ridge, float beast, int hatches = 3)
    {
        NorseOutreach(m, hx, hz, y, over, c);
        float x = hx + over, z = hz + over;
        IReadOnlyList<Opening> Holes(int s) => Row(hatches, 2 * (s % 2 == 0 ? x : z), NorseHatch(high * 0.42f, 0.62f, 0.66f, c.Trim));
        if (ridge) return NorseHall(m, x, z, y, high, rise, 0, NorseWall.Boards, c, s => m.Far ? [] : s % 2 == 0 ? [.. Holes(s), NorseHatch(high + rise * 0.3f, 0.7f, 0.9f, c.Trim)] : Holes(s), beast, 0, 0.5f, 0.55f, true);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -x, x, -z, z, y);
            float wide = 2 * (s % 2 == 0 ? x : z);
            NorseFace(m, NorseWall.Boards, f, [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, high), new(-wide / 2, high)], m.Far ? [] : Holes(s), c.Board);
            if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, c.Post, t * (wide / 2 - 0.12f), 0, t * (wide / 2 - 0.12f), high, 0.24f, s % 2 == 0 ? 0.09f : 0.08f);
            if (m.Near) m.Bar(f, c.Trim, -wide / 2 + 0.24f, 0.13f, wide / 2 - 0.24f, 0.13f, 0.26f, 0.07f);
        }
        m.Hip(KitMaterial.Slate, c.Shingle, 2 * x, 2 * z, y + high, rise, 0.5f, 0.15f, rise * 0.14f);
        return y + high + rise;
    }

    /// <summary>The same round a drum of stone: many-sided, under a cone.</summary>
    private static float NorseRing(Mason m, float r, float y, float over, float high, float rise, NorseLook c)
    {
        int sides = m.Pick(12, 12, 8);
        float o = r + over, eave = o + 0.5f, top = y + high;
        m.Lathe(KitMaterial.Planks, Times(c.Post, 0.75f), 0, 0, sides, [new(r - 0.3f, y - 0.01f), new(o, y)], false);
        m.Lathe(KitMaterial.Planks, c.Board, 0, 0, sides, [new(o, y), new(o, top)], false);
        float flat = o * MathF.Cos(MathF.PI / sides), half = o * MathF.Sin(MathF.PI / sides);
        for (int i = 0; i < sides && !m.Far; i++)
        {
            float a = MathF.Tau * (i + 0.5f) / sides;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            var f = new Facade(way * flat + Vector3.UnitY * y, new(way.Z, 0, -way.X));
            float proud = m.Near ? 0.046f : 0.015f;
            if (m.Near) m.Slab(f, KitMaterial.Timber, c.Trim, -0.4f, 0.4f, high * 0.42f - 0.1f, high * 0.42f + 0.76f, 0.04f);
            m.Quad(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), f.At(-0.3f, high * 0.42f, proud), f.At(0.3f, high * 0.42f, proud), f.At(0.3f, high * 0.42f + 0.66f, proud), f.At(-0.3f, high * 0.42f + 0.66f, proud));
            if (!m.Near) continue;
            m.Beam(KitMaterial.Timber, c.Post, f.At(half, 0, -0.02f), f.At(half, high - 0.05f, -0.02f), 0.2f, 0.2f, true, f.Out);
            m.Beam(KitMaterial.Timber, c.Post, f.At(0, -over * 1.8f, r - flat - 0.2f), f.At(0, 0.13f, -0.17f), 0.18f, 0.2f, false);
        }
        m.Lathe(KitMaterial.Slate, c.Shingle, 0, 0, sides, m.Far ? [new(o - 0.4f, top - 0.2f), new(eave, top - 0.2f), new(0.05f, top + rise)]
            : [new(o - 0.4f, top - 0.32f), new(eave, top - 0.32f), new(eave, top - 0.16f), new(eave * 0.6f, top + rise * 0.31f), new(0.05f, top + rise)], false);
        return top + rise;
    }

    /// <summary>
    /// A door or a light in a drum of stone: a dressed surround let into the curve.
    /// </summary>
    /// <param name="r">Radius of the drum there, and <paramref name="sides"/> its corners.</param>
    private static void NorsePatch(Mason m, float angle, float r, int sides, float y, float w, float h, NorseLook c, KitMaterial material, uint tint, string? anchor)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        if (anchor != null) m.Anchor(anchor, way * (r + 0.25f) + Vector3.UnitY * (anchor == "door" ? y : y + h / 2), way);
        if (m.Far) return;
        var f = new Facade(way * (r * MathF.Cos(MathF.PI / sides) - 0.02f), new(way.Z, 0, -way.X));
        float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.1f;
        m.Slab(f, KitMaterial.Ashlar, c.Dressed, -w / 2 - 0.2f, w / 2 + 0.2f, y < 0.1f ? 0 : y - 0.12f, y + h + 0.22f, proud, Vector3.UnitY, -0.6f);
        m.Quad(material, tint, f.At(-w / 2, y + 0.01f, proud + 0.012f), f.At(w / 2, y + 0.01f, proud + 0.012f), f.At(w / 2, y + h, proud + 0.012f), f.At(-w / 2, y + h, proud + 0.012f), Vector3.UnitY);
    }

    /// <summary>
    /// A stretch of town wall along x, its outside to +z: boulders laid dry with a leaning face, logs over
    /// them, and a shingled gallery along the top, boarded to the field and open to the town. Both ends are
    /// flat at exactly half the length.
    /// </summary>
    private static KitMesh NorseCurtain(int seed, float length, int lod)
    {
        length = Math.Max(1.5f, length);
        NorseLook c = NorseWorks(seed);
        var m = new Mason("norse curtain wall", seed, lod);
        const float t = WallThickness / 2, foot = 4.3f, batter = 0.36f, front = t + 0.28f, eaveF = front + 0.32f, eaveB = -t - 0.3f, high = 1.95f, lid = 0.13f, tuck = 0.13f;
        float half = length / 2, eave = WallWalk + high, ridge = eave + 1.25f, middle = (eaveF + eaveB) / 2;
        Vector3 P(float x, float y, float z) => new(x, y, z);
        void Face(KitMaterial material, uint tint, float y0, float z0, float y1, float z1, bool outward, Vector3 grain = default)
        {
            // A strip along the whole length, from one line of the section to another above it.
            if (outward) m.Quad(material, tint, P(-half, y0, z0), P(half, y0, z0), P(half, y1, z1), P(-half, y1, z1), grain);
            else m.Quad(material, tint, P(half, y0, z0), P(-half, y0, z0), P(-half, y1, z1), P(half, y1, z1), grain);
        }
        Face(KitMaterial.Rubble, c.Stone, 0, t + batter, foot, t, true);
        Face(KitMaterial.Rubble, c.Stone, 0, -t, foot, -t, false);
        uint shade = Times(c.Board, 0.8f), dark = Times(c.Board, 0.55f);
        if (m.Far)
        {
            Face(KitMaterial.Planks, c.Board, foot, t, eave + tuck, front, true, Vector3.UnitX);
            Face(KitMaterial.Planks, dark, foot, -t, eave + tuck - 0.03f, -t, false, Vector3.UnitX);
        }
        else
        {
            const float set = 0.09f;
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var f = new Facade(new(0, foot, s * (t - set)), Vector3.UnitX * s);
                NorseFace(m, NorseWall.Logs, f, [new(-half, 0), new(half, 0), new(half, WallWalk - 0.18f - foot), new(-half, WallWalk - 0.18f - foot)], [], s > 0 ? c.Board : shade, false);
            }
            // The ledge the bottom log lies on.
            m.Quad(KitMaterial.Rubble, c.Stone, P(-half, foot, t), P(half, foot, t), P(half, foot, t - set), P(-half, foot, t - set));
            m.Quad(KitMaterial.Rubble, c.Stone, P(-half, foot, -t + set), P(half, foot, -t + set), P(half, foot, -t), P(-half, foot, -t));
            // Floor of the gallery, a little thicker than its boards for the joists.
            Face(KitMaterial.Timber, c.Post, WallWalk - 0.18f, -t, WallWalk, -t, false, Vector3.UnitX);
            m.Quad(KitMaterial.Planks, c.Post, P(-half, WallWalk, front), P(half, WallWalk, front), P(half, WallWalk, -t), P(-half, WallWalk, -t), Vector3.UnitZ);
            m.Quad(KitMaterial.Planks, dark, P(-half, WallWalk - 0.18f, -t), P(half, WallWalk - 0.18f, -t), P(half, WallWalk - 0.18f, front), P(-half, WallWalk - 0.18f, front), Vector3.UnitZ);
            int bays = Math.Max(1, (int)MathF.Round(length / 3.4f));
            float bay = length / bays;
            var boards = new Facade(new(0, WallWalk - 0.18f, front), Vector3.UnitX);
            Opening hatch = NorseHatch(1.15f, 0.55f, 0.62f, c.Trim) with { Depth = 0.12f, Fill = m.Near ? Fill.Open : Fill.Dark };
            var holes = Row(bays, length, hatch).ToList();
            m.Wall(boards, length, high + 0.18f + tuck, holes, KitMaterial.Planks, c.Board);
            var within = new Facade(new(0, WallWalk - 0.18f, front - 0.12f), -Vector3.UnitX);
            m.Wall(within, length, high + 0.18f + 2 * tuck - 0.02f, m.Near ? Row(bays, length, hatch with { Depth = 0, Frame = 0 }).ToList() : [], KitMaterial.Planks, shade);
            for (int i = 0; i < bays; i++)
            {
                // Posts to the town side in the middle of each bay, so that two stretches never share one.
                float x = -half + bay * (i + 0.5f);
                m.Block(KitMaterial.Timber, c.Post, x, WallWalk, -t + 0.11f, 0.2f, high - 0.05f, 0.2f, Sides.Bottom | Sides.Top);
                if (!m.Near) continue;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, c.Trim, P(x, eave - 0.75f, -t + 0.11f + s * 0.004f), P(x + s * 0.62f, eave - 0.06f, -t + 0.11f + s * 0.004f), 0.1f, 0.12f, false);
                m.Beam(KitMaterial.Timber, c.Post, P(x + bay * 0.25f, WallWalk - 1.0f, t - 0.22f), P(x + bay * 0.25f, WallWalk - 0.1f, front - 0.12f), 0.16f, 0.16f, false);
                m.Bar(boards, c.Post, x + bay * 0.25f, 0.02f, x + bay * 0.25f, high + 0.12f, 0.16f, 0.06f);
            }
            if (m.Near)
            {
                m.Beam(KitMaterial.Timber, c.Post, P(-half, WallWalk + 0.95f, -t + 0.11f), P(half, WallWalk + 0.95f, -t + 0.11f), 0.09f, 0.12f);
                m.Beam(KitMaterial.Timber, c.Post, P(-half, eave - 0.1f, -t + 0.11f), P(half, eave - 0.1f, -t + 0.11f), 0.18f, 0.2f);
            }
        }
        // The roof. Its underside shows to whoever walks below it.
        float inner = m.Far ? 0 : lid;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            float at = s > 0 ? eaveF : eaveB, low = eave - 0.16f;
            NorseSkin(m, KitMaterial.Slate, c.Shingle, new(0, 1, s), [P(-half, low + inner, at), P(half, low + inner, at), P(half, ridge + inner, middle), P(-half, ridge + inner, middle)], new(0, ridge - low, middle - at));
            NorseSkin(m, KitMaterial.Planks, dark, new(0, -1, -s), [P(-half, low, at), P(half, low, at), P(half, ridge, middle), P(-half, ridge, middle)], new(0, ridge - low, middle - at));
            if (!m.Far) NorseSkin(m, KitMaterial.Timber, c.Post, new(0, 0, s), [P(-half, low, at), P(half, low, at), P(half, low + inner, at), P(-half, low + inner, at)], Vector3.UnitX);
        }
        if (m.Near) m.Beam(KitMaterial.Timber, c.Post, P(0.004f - half, ridge + lid + 0.02f, middle), P(half - 0.004f, ridge + lid + 0.02f, middle), 0.24f, 0.18f);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            // Close by, the round logs begin a finger's breadth outside the plane they are laid on.
            float x = s * half, low = eave - 0.16f, core = m.Near ? 0.086f : 0.09f;
            NorseSkin(m, KitMaterial.Rubble, c.Stone, new(s, 0, 0), [P(x, 0, t + batter), P(x, 0, -t), P(x, foot, -t), P(x, foot, t)]);
            if (m.Far) { NorseSkin(m, KitMaterial.Planks, dark, new(s, 0, 0), [P(x, foot, t), P(x, foot, -t), P(x, eave + tuck - 0.03f, -t), P(x, ridge, middle), P(x, eave + tuck, front)]); continue; }
            NorseSkin(m, KitMaterial.Timber, dark, new(s, 0, 0), [P(x, foot, t - core), P(x, foot, -t + core), P(x, WallWalk - 0.18f, -t + core), P(x, WallWalk - 0.18f, t - core)]);
            NorseSkin(m, KitMaterial.Timber, dark, new(s, 0, 0), [P(x, WallWalk - 0.18f, -t), P(x, WallWalk, -t), P(x, WallWalk, front - 0.12f), P(x, WallWalk - 0.18f, front - 0.12f)]);
            NorseSkin(m, KitMaterial.Timber, shade, new(s, 0, 0), [P(x, WallWalk - 0.18f, front - 0.12f), P(x, eave + tuck, front - 0.12f), P(x, eave + tuck, front), P(x, WallWalk - 0.18f, front)]);
            foreach (float at in (ReadOnlySpan<float>)[eaveF, eaveB]) NorseSkin(m, KitMaterial.Timber, c.Post, new(s, 0, 0), [P(x, low, at), P(x, low + lid, at), P(x, ridge + lid, middle), P(x, ridge, middle)]);
        }
        m.Mesh.Footprint = new(half, WallHalfDepth);
        return m.Mesh;
    }

    /// <summary>
    /// A wall tower, square or round: boulders and rubble to above the walk, then a boarded fighting floor
    /// standing out under a steep shingled roof. Doors open on the walk to -x and +x, and at the foot to
    /// the town (-z), where those of the common towers are.
    /// </summary>
    private static KitMesh NorseTower(int seed, bool round, int lod)
    {
        var rng = new Rng(seed);
        NorseLook c = NorseWorks(seed);
        var m = new Mason(round ? "norse round tower" : "norse square tower", seed, lod);
        float top = WallWalk + Draw(rng, 3.4f, 4.6f), high = Draw(rng, 2.2f, 2.6f), over = 0.45f;
        uint leaf = Times(c.Trim, 0.8f);
        bool ridge = (seed & 1) == 1;
        float peak;
        if (round)
        {
            const float r = 3.85f;
            int sides = m.Pick(20, 14, 8);
            m.Lathe(KitMaterial.Rubble, c.Stone, 0, 0, sides, m.Far ? [new(r + 0.3f, 0), new(r, top)] : [new(r + 0.45f, 0), new(r + 0.36f, 1.1f), new(r, 2.4f), new(r, top)]);
            NorsePatch(m, MathF.PI, r + 0.38f, sides, 0.03f, 1.1f, Door, c, KitMaterial.Planks, leaf, "door");
            foreach (int s in (ReadOnlySpan<int>)[1, -1]) NorsePatch(m, s * MathF.PI / 2, r, sides, WallWalk + 0.02f, 0.95f, 1.85f, c, KitMaterial.Planks, leaf, "door");
            NorsePatch(m, MathF.PI + 0.7f, r, sides, WallWalk + 1.0f, 0.5f, 0.95f, c, KitMaterial.Glass, White, "window");
            NorsePatch(m, 0, r, sides, top - 2.6f, 0.5f, 0.95f, c, KitMaterial.Glass, White, "window");
            foreach (int s in (ReadOnlySpan<int>)[1, -1]) NorsePatch(m, s * 0.75f, r, sides, 3.6f, 0.2f, 1.2f, c, KitMaterial.Iron, Rgb(0.22f, 0.2f, 0.19f), null);
            peak = NorseRing(m, r, top, over, high, Draw(rng, 5.2f, 6.8f), c);
        }
        else
        {
            const float half = 3.65f;
            Opening door = new(0, 0, 1.0f, 1.9f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.2f, Depth = 0.3f, Tint = leaf };
            Opening slit = NorseSlit(0, top - 2.4f, 0.55f, 1.1f, c);
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half);
                Opening loop = Loop(0, 3.6f);
                m.Wall(f, 2 * half, top, s switch { 0 => [loop with { X = -1.6f }, loop with { X = 1.6f }, slit], 2 => [door with { W = 1.15f }, slit with { Y = WallWalk + 0.7f }], _ => [door with { Y = WallWalk + 0.02f }] }, KitMaterial.Rubble, c.Stone);
                if (m.Far) continue;
                // Great boulders at the foot, and dressed stones up the corners.
                if (s != 2) NorseFoot(m, f, -half - 0.3f + s % 2 * 0.02f, half + 0.3f - s % 2 * 0.02f, 1.1f - s % 2 * 0.012f, 0.3f + s % 2 * 0.02f, Times(c.Stone, 0.93f));
                else foreach (int t in (ReadOnlySpan<int>)[-1, 1]) NorseFoot(m, f, t > 0 ? 0.85f : -half - 0.3f, t > 0 ? half + 0.3f : -0.85f, 1.1f, 0.3f, Times(c.Stone, 0.93f));
                if (!m.Near) continue;
                for (int i = 0; i < 6; i++)
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float y = 1.15f + i * 1.25f, w = (i + s) % 2 == 0 ? 0.62f : 0.36f;
                        if (y + 1.2f > top - 0.8f) continue;
                        float x0 = t > 0 ? half - w : -half - 0.012f, x1 = t > 0 ? half + 0.012f : -half + w;
                        m.Quad(KitMaterial.Ashlar, c.Dressed, f.At(x0, y, 0.012f), f.At(x1, y, 0.012f), f.At(x1, y + 1.2f, 0.012f), f.At(x0, y + 1.2f, 0.012f));
                    }
            }
            peak = NorseHoard(m, half, half, top, over, high, ridge ? 4.9f : Draw(rng, 5.2f, 6.6f), c, ridge, 1.1f, ridge ? 2 : 3);
        }
        if (!ridge || round) NorseVane(m, peak - 0.1f, 1.0f, c);
        else if (m.Near) m.Beam(KitMaterial.Timber, c.Post, new(0, peak - 0.3f, 0), new(0, peak + 1.75f, 0), 0.1f, 0.1f);
        m.Anchor("flag", new(0, peak + (ridge && !round ? 1.75f : 1.15f), 0), Vector3.UnitY);
        m.Mesh.Footprint = new(4.5f, 4.5f);
        return m.Mesh;
    }

    /// <summary>
    /// The town gate: a vaulted passage through a stone foot, and over it a long timber loft under a roof
    /// with beasts on its gables. A turret astride the ridge or a gabled bay over the road marks it from
    /// afar. The road runs along z, and the walk of the town wall leads in at both ends.
    /// </summary>
    private static KitMesh NorseGate(int seed, int lod)
    {
        var rng = new Rng(seed);
        NorseLook c = NorseWorks(seed);
        var m = new Mason("norse gatehouse", seed, lod);
        const float hx = 7.3f, z0 = -4.0f, z1 = 2.7f, deep = z1 - z0, mid = (z0 + z1) / 2, over = 0.5f, ground = WallWalk - 0.12f;
        float h = Draw(rng, 3.02f, 3.4f), pitch = Draw(rng, 1.15f, 1.35f);
        uint leaf = Times(c.Trim, 0.8f);
        Opening gate = new(0, 0, GateWidth, GateHeight, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.5f, Depth = deep };
        Opening slit = NorseSlit(0, 2.6f, 0.3f, 1.3f, c), pane = NorsePane(0, 1.0f, 0.95f, 1.15f, c);
        m.Wall(new Facade(new(0, 0, z1), Vector3.UnitX), 2 * hx, ground, [gate, slit with { X = -4.9f }, slit with { X = 4.9f }], KitMaterial.Rubble, c.Stone);
        m.Wall(new Facade(new(0, 0, z0), -Vector3.UnitX), 2 * hx, ground, [gate with { Depth = 0 }, new Opening(-4.9f, 0, 1.1f, 1.95f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.2f, Depth = 0.3f, Tint = leaf }], KitMaterial.Rubble, c.Stone);
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hx, hx, z0, z1), deep, ground, [], KitMaterial.Rubble, c.Stone);
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                // Two leaning buttresses of boulders shoulder the arch.
                float x = s * 4.9f;
                using (m.At(x, 0, z1)) m.Taper(KitMaterial.Rubble, Times(c.Stone, 0.95f), 0, 0, 0.0f, 3.4f, 1.5f, 3.0f, 0.5f, 2.35f);
            }

        // The loft. Only the long sides stand out, for the wall runs up to the short ones.
        float zb = z0 - over, zf = z1 + over, half = (zf - zb) / 2, rise = half * pitch, ridge;
        m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-hx, ground, zb), new(hx, ground, zb), new(hx, ground, zf), new(-hx, ground, zf), Vector3.UnitZ);
        if (m.Near)
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
                for (int i = 0; i < 9; i++)
                {
                    float x = (i - 4) * 1.72f, z = s > 0 ? z1 : z0;
                    m.Beam(KitMaterial.Timber, c.Post, new(x, ground - 0.85f, z - s * 0.12f), new(x, ground + 0.12f, z + s * (over - 0.16f)), 0.2f, 0.2f, false);
                }
        bool turret = (seed & 1) == 0;
        using (m.At(0, 0, mid, QuarterTurn))
        {
            NorseWall kind = (seed & 3) == 1 ? NorseWall.Logs : NorseWall.Boards;
            Opening way = new(0, WallWalk + 0.02f - ground, 1.0f, 1.85f, Head.Flat, Fill.Door) { FrameTint = c.Trim, Frame = 0.15f, Tint = leaf };
            // The walk of the wall runs along the middle of the wall, not of the gate.
            ridge = NorseHall(m, half, hx, ground, h, rise, 0, kind, c, s => s switch
            {
                0 => [way with { X = mid }, pane with { Y = h + 0.6f }], 2 => [way with { X = -mid }, pane with { Y = h + 0.6f }],
                3 => turret ? Row(5, 2 * hx, pane) : [pane with { X = -5.0f }, pane with { X = 5.0f }], _ => Row(4, 2 * hx, pane)
            }, 1.44f, 0, 0.6f, 0.5f, !turret);
        }
        if (turret)
            using (m.At(0, 0, mid)) NorseTurret(m, ridge - 2.6f, ridge + 0.3f, [new(1.6f, ridge + 3.4f)], Draw(rng, 4.6f, 5.8f), 0, c, 0);
        else
        {
            // The bay from which the gate is held, its floor open over whoever knocks.
            float w = 2.75f, front = zf + 0.55f, up = ground + h + 0.5f, high = w * 1.45f;
            var f = new Facade(new(0, ground - 0.5f, front), Vector3.UnitX);
            m.Gable(f, 2 * w, up - ground + 0.5f, high, m.Far ? [] : [NorseLight(-1.1f, 1.5f, 0.85f, 1.6f, c.Trim), NorseLight(1.1f, 1.5f, 0.85f, 1.6f, c.Trim), NorseLight(0, up - ground + 1.0f, 0.8f, 1.5f, c.Trim)], KitMaterial.Planks, c.Board);
            if (m.Far) foreach (var (x, y) in ((float, float)[])[(-1.1f, 2.3f), (1.1f, 2.3f), (0, up - ground + 1.75f)]) m.Anchor("window", f.At(x, y, 0.02f), f.Out);
            if (m.Near) NorseGable(m, f, w, up - ground + 0.5f, high, c);
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -w, w, z1 - 0.3f, front, ground - 0.5f), front - z1 + 0.3f, up - ground + 0.5f, [], KitMaterial.Planks, c.Board);
            m.Quad(KitMaterial.Planks, Times(c.Post, 0.75f), new(-w, ground - 0.5f, z1 - 0.3f), new(w, ground - 0.5f, z1 - 0.3f), new(w, ground - 0.5f, front), new(-w, ground - 0.5f, front), Vector3.UnitZ);
            m.Roof(new RoofPlan(2 * w, mid, front, up, high)
            {
                Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.16f, Eave = 0.4f, VergeFront = 0.5f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = c.Board
            });
            using (m.At(0, up + high + 0.18f, front + 0.4f)) NorseDragon(m, 1.44f, c.Trim);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s * (GateWidth / 2 + 0.75f);
            m.Anchor("torch", new(x, 2.7f, z1 + 0.35f), Vector3.UnitZ);
            Flagpole(m, s * hx * 0.93f, ridge - 0.3f, mid, 2.6f, c.Post);
            if (m.Far) continue;
            // Each leaf of the gate, thrown back against the wall of the passage.
            float px = s * (GateWidth / 2 - 0.02f), ix = s * (GateWidth / 2 - 0.15f);
            m.Box(KitMaterial.Planks, leaf, new(Math.Min(px, ix), 0.05f, z0 + 0.6f), new(Math.Max(px, ix), GateHeight - GateWidth / 2 + 0.3f, z0 + 0.6f + GateWidth / 2), s > 0 ? Sides.Right : Sides.Left);
            if (!m.Near) continue;
            for (int k = 0; k < 3; k++) m.Box(KitMaterial.Iron, White, new(Math.Min(ix, ix - s * 0.03f), 0.5f + k * 0.8f, z0 + 0.7f), new(Math.Max(ix, ix - s * 0.03f), 0.62f + k * 0.8f, z0 + 0.45f + GateWidth / 2), s > 0 ? Sides.Right : Sides.Left);
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);
        m.Mesh.Footprint = new(hx, 5.5f);
        return m.Mesh;
    }

    /// <summary>
    /// The stronghold of a jarl. A square tower with a hoarding under a steep roof; or a stone foot with two
    /// floors of logs over it and a stair tower at the corner; or a round tower with a hall leaning on it.
    /// </summary>
    private static KitMesh NorseKeep(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse keep", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3, rng);
        uint leaf = Times(c.Trim, 0.8f);
        float side = Chance(rng, 0.5f) ? 1 : -1;
        Opening slit = NorseSlit(0, 0, 0.8f, 1.7f, c), door = new(0, 0, 1.7f, 2.6f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.4f, Depth = 0.6f, Tint = leaf, Landmark = true };
        switch ((int)((uint)seed % 3))
        {
            case 0: Square(); break;
            case 1: Logs(); break;
            default: Drum(); break;
        }
        m.Mesh.Footprint = new(11, 11);
        return m.Mesh;

        // Stone steps along the front up to a landing, with a hood over the door.
        void Stair(float hz, float up, float run)
        {
            float z = hz + 2.0f;
            m.Box(KitMaterial.Rubble, c.Stone, new(-1.7f, 0, hz), new(1.7f, up - 0.03f, z + 0.5f), Sides.Bottom | Sides.Back);
            int steps = m.Pick(13, 5, 1);
            for (int i = 0; i < steps; i++)
            {
                float a = side * (1.7f + run * i / steps), b = side * (1.7f + run * (i + 1) / steps), y = m.Far ? up * 0.5f : up * (1 - (i + 1f) / (steps + 1));
                m.Box(KitMaterial.Rubble, c.Stone, new(Math.Min(a, b), 0, hz), new(Math.Max(a, b), y, z), Sides.Bottom | Sides.Back | (side > 0 ? Sides.Left : Sides.Right));
            }
            if (!m.Far)
            {
                Vector3 a = new(side * 1.8f, up + 0.95f, z - 0.12f), b = new(side * (1.7f + run - 0.2f), 0.95f + up / (steps + 1), z - 0.12f);
                m.Beam(KitMaterial.Timber, c.Trim, a, b, 0.12f, 0.12f);
                for (int i = 0; i <= 3; i++) { Vector3 at = Vector3.Lerp(a, b, 0.03f + i / 3f * 0.94f); m.Block(KitMaterial.Timber, c.Trim, at.X, at.Y - 1.5f, at.Z, 0.1f, 1.48f, 0.1f, Sides.Bottom | Sides.Top); }
            }
            using (m.At(0, up, hz)) NorsePorch(m, 3.3f, 2.4f, 2.9f, 2.6f, c, 1.2f, false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.35f, up + 2.0f, hz + 0.25f), Vector3.UnitZ);
        }

        // The rubble body of a square keep, with a leaning foot and flat strips up its corners.
        void Body(float hx, float hz, float top, Func<int, IReadOnlyList<Opening>> holes)
        {
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hx, hx, -hz, hz);
                float wide = s % 2 == 0 ? hx : hz;
                m.Wall(f, 2 * wide, top, holes(s), KitMaterial.Rubble, c.Stone);
                if (m.Far) continue;
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    m.Slab(f, KitMaterial.Ashlar, c.Dressed, t > 0 ? wide - 1.1f : -wide - (s % 2 == 0 ? 0.2f : 0), t > 0 ? wide + (s % 2 == 0 ? 0.2f : 0) : -wide + 1.1f, 0, top - 0.02f, 0.2f);
                if (s > 0) m.Slab(f, KitMaterial.Rubble, Times(c.Stone, 0.94f), -wide + 1.1f, wide - 1.1f, 0, 1.3f, 0.35f);
            }
        }

        void Square()
        {
            float hx = Draw(rng, 6.4f, 7.4f), hz = Draw(rng, 5.8f, 6.5f), h = Draw(rng, 13.5f, 16.0f), up = 3.8f, high = Draw(rng, 2.5f, 2.9f);
            using (m.At(0, 0, -1.6f))
            {
                Body(hx, hz, h, s => [.. s == 0 ? (Opening[])[door with { Y = up }] : [Loop(-2.2f, 2.6f), Loop(2.2f, 2.6f)],
                    .. Row(s % 2 == 0 ? 3 : 2, 2 * (s % 2 == 0 ? hx : hz) - 2, slit with { Y = 8.4f }), .. Row(2, 2 * (s % 2 == 0 ? hx : hz) - 2, slit with { Y = h - 2.9f, H = 1.3f })]);
                bool ridge = hx > 7 || Chance(rng, 0.3f);
                float rise = Draw(rng, 8.0f, 9.5f), peak;
                if (ridge) using (m.At(0, 0, 0, QuarterTurn)) peak = NorseHoard(m, hz, hx, h, 0.85f, high, rise, c, true, 2.2f, 5);
                else peak = NorseHoard(m, hx, hz, h, 0.85f, high, rise, c, false, 0, 5);
                // A lookout rides on the roof.
                if (ridge) NorseTurret(m, peak - 2.4f, peak + 0.3f, [new(1.35f, peak + 2.6f)], 3.8f, 0, c, 0.6f);
                else NorseTurret(m, peak - 3.6f, peak - 1.4f, [new(1.45f, peak + 1.4f)], 4.4f, 0, c, 0.6f);
                m.Anchor("flag", new(0, peak + (ridge ? 7.6f : 7.0f), 0), Vector3.UnitY);
                Chimney(m, -side * hx * 0.6f, -hz * 0.55f, h + high, peak - 1.5f, 1.2f, 1.0f, KitMaterial.Rubble, c.Stone);
                Stair(hz, up, hx - 1.9f);
            }
        }

        void Logs()
        {
            float hx = Draw(rng, 7.2f, 7.9f), hz = Draw(rng, 5.6f, 6.2f), ground = Draw(rng, 5.6f, 6.4f), h = Draw(rng, 5.4f, 6.0f), pitch = Draw(rng, 1.25f, 1.45f), up = 0, x = -side * 1.6f, ridge;
            Opening pane = NorsePane(0, 1.1f, 1.0f, 1.15f, c);
            using (m.At(x, 0, -1.4f))
            {
                Body(hx, hz, ground, s => s == 0 ? [door with { Y = up }, slit with { X = -hx * 0.55f, Y = 2.8f }, slit with { X = hx * 0.55f, Y = 2.8f }] : Row(2, 2 * (s % 2 == 0 ? hx : hz) - 2, slit with { Y = 2.8f }));
                NorseOutreach(m, hx, hz, ground, 0.7f, c);
                using (m.At(0, 0, 0, QuarterTurn))
                {
                    float w = hz + 0.7f, l = hx + 0.7f;
                    ridge = NorseHall(m, w, l, ground, h, w * pitch, Draw(rng, 0.3f, 0.9f), NorseWall.Logs, c, s =>
                    {
                        int n = s % 2 == 0 ? 2 : 4;
                        float wide = 2 * (s % 2 == 0 ? w : l);
                        return s % 2 == 0 ? [.. Row(n, wide, pane), .. Row(n + 1, wide, pane with { Y = 3.9f }), pane with { Y = h + 1.6f }] : [.. Row(n, wide, pane), .. Row(n, wide, pane with { Y = 3.9f })];
                    }, 2.2f);
                    NorseLouvre(m, ridge + 0.5f, -side * 2.2f, 1.3f, c);
                }
                NorsePorchAt(hz);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.6f, 2.5f, hz + 0.3f), Vector3.UnitZ);
            }
            // The stair tower at the corner, stone nearly to its hoarding.
            float half = 2.55f, top = ground + h + 3.0f;
            using (m.At(side * 7.4f, 0, 5.6f))
            {
                for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -half, half, -half, half), 2 * half, top, s == 0 ? [slit with { Y = 3.2f, W = 0.5f }, slit with { Y = 8.6f, W = 0.5f }] : s == 2 ? [] : [slit with { Y = 5.8f, W = 0.5f }], KitMaterial.Rubble, c.Stone);
                if (!m.Far) for (int s = 0; s < 4; s++) NorseFoot(m, Facade.Around(s, -half, half, -half, half), -half - 0.25f + s % 2 * 0.02f, half + 0.25f - s % 2 * 0.02f, 1.2f - s % 2 * 0.012f, 0.25f + s % 2 * 0.02f, Times(c.Stone, 0.93f));
                float peak = NorseHoard(m, half, half, top, 0.5f, 2.3f, 6.4f, c, false, 0, 2);
                NorseVane(m, peak, 1.2f, c);
                m.Anchor("flag", new(0, peak + 1.8f, 0), Vector3.UnitY);
            }
        }
        void NorsePorchAt(float hz) { using (m.At(0, 0, hz)) NorsePorch(m, 4.0f, 2.6f, 3.6f, 1.75f, c, 1.2f, false); }

        void Drum()
        {
            float r = Draw(rng, 5.6f, 6.2f), h = Draw(rng, 13.5f, 16.5f), high = Draw(rng, 2.4f, 2.8f), x = side * 3.6f, z = -3.6f;
            int sides = m.Pick(24, 16, 10);
            using (m.At(x, 0, z))
            {
                m.Lathe(KitMaterial.Rubble, c.Stone, 0, 0, sides, m.Far ? [new(r + 0.4f, 0), new(r, h)] : [new(r + 0.7f, 0), new(r + 0.55f, 1.4f), new(r + 0.1f, 2.8f), new(r, h)]);
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, c.Dressed, 0, 0, sides, [new(r, h * 0.55f), new(r + 0.18f, h * 0.55f + 0.04f), new(r + 0.18f, h * 0.55f + 0.3f), new(r - 0.05f, h * 0.55f + 0.36f)]);
                for (int i = 0; i < 9; i++)
                    NorsePatch(m, i * 0.72f + 0.1f, r + 0.05f, sides, i % 3 == 0 ? 6.4f : i % 3 == 1 ? 9.6f : h - 2.9f, 0.6f, 1.3f, c, KitMaterial.Glass, White, "window");
                float peak = NorseRing(m, r, h, 0.8f, high, Draw(rng, 7.6f, 9.2f), c);
                NorseTurret(m, peak - 3.4f, peak - 1.2f, [new(1.3f, peak + 1.3f)], 4.0f, 0, c, 0.55f);
                m.Anchor("flag", new(0, peak + 6.4f, 0), Vector3.UnitY);
            }
            // The hall that leans on it: stone below, logs above, its gable and door to the front.
            float hw = 4.3f, hl = 6.4f, ground = 4.0f, pitch = Draw(rng, 1.25f, 1.45f), hx = -side * 4.7f, hz = 2.4f, ridge;
            Opening pane = NorsePane(0, 1.0f, 1.0f, 1.15f, c);
            using (m.At(hx, 0, hz))
            {
                ridge = NorseLoft(m, hw, hl, ground, 0.55f, 3.1f, (hw + 0.55f) * pitch, 0.5f, NorseWall.Logs, c,
                    s => s switch { 0 => [door], 2 => [slit with { Y = 1.4f }], _ => Row(3, 2 * hl, slit with { Y = 1.4f }) },
                    s => s % 2 == 0 ? [.. Row(2, 2 * hw, pane), pane with { Y = 4.3f }] : Row(3, 2 * hl, pane), 2.0f);
                NorseLouvre(m, ridge + 0.45f, 0, 1.2f, c);
                NorsePorchAt(hl + 0.05f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.6f, 2.5f, hl + 0.3f), Vector3.UnitZ);
            }
            // A lower wall closes the yard between the two.
            float y0 = side > 0 ? hx + hw : x + r - 0.6f, edge = side * 10.4f, from = -side * 0.35f;
            m.Box(KitMaterial.Rubble, c.Stone, new(Math.Min(from, edge), 0, 7.4f), new(Math.Max(from, edge), 3.2f, 8.2f), Sides.Bottom);
            m.Box(KitMaterial.Rubble, c.Stone, new(edge - (side > 0 ? 0.8f : 0), 0, z), new(edge + (side > 0 ? 0 : 0.8f), 3.19f, 7.4f), Sides.Bottom | Sides.Front);
            if (m.Near) m.Box(KitMaterial.Cobble, c.Stone, new(Math.Min(from, edge) - 0.06f, 3.2f, 7.33f), new(Math.Max(from, edge) + 0.06f, 3.36f, 8.27f), Sides.None);
        }
    }
}
