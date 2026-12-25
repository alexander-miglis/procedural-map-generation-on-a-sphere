// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What keeps a French town safe, after Carcassonne, and what guides ships to it.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>
    /// A door at the foot of a round tower, in a frame deep enough to stand clear of the sloping foot.
    /// </summary>
    private static void FrenchFootDoor(Mason m, in FrenchTown t, float x, float z, float r, float batter, int sides, float angle, float w, float h)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        float flat = r * MathF.Cos(MathF.PI / sides) - 0.05f, proud = r + batter + 0.12f - flat;
        m.Anchor("door", new Vector3(x, 0, z) + way * (r + batter + 0.15f), way);
        var f = new Facade(new Vector3(x, 0, z) + way * flat, new(way.Z, 0, -way.X));
        if (m.Far && w < 1.5f) return;
        m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 - 0.28f, w / 2 + 0.28f, 0, h + 0.4f, proud);
        Vector2[] leaf = new Opening(0, 0.02f, w, h, Head.Pointed).Outline(m.Pick(4, 2, 1));
        var corners = new Vector3[leaf.Length];
        for (int i = 0; i < leaf.Length; i++) corners[i] = f.At(leaf[i], proud + 0.015f);
        m.Poly(KitMaterial.Planks, m.Far ? FrenchGloom : t.Oak, corners);
    }

    /// <summary>
    /// A fighting gallery around the top of a square tower: walls with loopholes, set out on brackets,
    /// so that stones can be dropped through the floor along the foot of the wall.
    /// </summary>
    private static void FrenchBrattice(Mason m, in FrenchTown t, float x0, float x1, float z0, float z1, float y, float o, float tall, float pitch = 2.1f)
    {
        for (int s = 0; s < 4; s++)
        {
            float wide = (s % 2 == 0 ? x1 - x0 : z1 - z0) + 2 * o;
            Facade f = Facade.Around(s, x0, x1, z0, z1), g = Facade.Around(s, x0 - o, x1 + o, z0 - o, z1 + o, y);
            m.Wall(g, wide, tall, Row(Math.Max(1, (int)MathF.Round(wide / pitch)), wide, new Opening(0, 0.65f, 0.42f, 0.85f, Head.Flat, Fill.Dark) { Frame = 0, Depth = 0.25f }), t.Face, t.Stone);
            if (m.Near) { Corbels(m, f, -wide / 2 + o, wide / 2 - o, y, o, t.Dressed, 0.72f); continue; }
            float half = wide / 2, foot = y - (m.Far ? 0.5f : 0.9f);
            m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.85f), f.At(o - half, foot), f.At(half - o, foot), f.At(half, y, o), f.At(-half, y, o));
        }
        if (m.Near) m.Quad(KitMaterial.Ashlar, t.Dressed, new(x0 - o, y, z0 - o), new(x1 + o, y, z0 - o), new(x1 + o, y, z1 + o), new(x0 - o, y, z1 + o));
    }

    /// <summary>
    /// An open lantern: slim columns with pointed arches between them, and a stone spire over it. What
    /// burns in it is seen from every side.
    /// </summary>
    /// <param name="y">Its floor.</param>
    private static void FrenchLantern(Mason m, in FrenchTown t, float x, float y, float z, float r, float tall, float spire)
    {
        int n = 8, columns = m.Far ? 4 : 8;
        float flat = r * MathF.Cos(MathF.PI / n), top = y + tall;
        for (int i = 0; i < columns; i++)
        {
            float a = MathF.Tau * (i * n / columns + 0.5f) / n;
            m.Lathe(KitMaterial.Ashlar, t.Dressed, x + MathF.Sin(a) * (r - 0.16f), z + MathF.Cos(a) * (r - 0.16f), m.Pick(6, 4, 3), [new(m.Far ? 0.2f : 0.16f, y), new(m.Far ? 0.2f : 0.16f, top + 0.05f)]);
            if (!m.Near) continue;
            // Two leaning stones make a pointed arch.
            Facade f = FrenchOn(x, z, r, n, MathF.Tau * i / n);
            float half = r * MathF.Sin(MathF.PI / n) - 0.1f;
            m.Beam(KitMaterial.Ashlar, t.Dressed, f.At(-half, top - 1.1f, -0.13f), f.At(0, top + 0.05f, -0.13f), 0.2f, 0.18f, false);
            m.Beam(KitMaterial.Ashlar, t.Dressed, f.At(half, top - 1.1f, -0.134f), f.At(0, top + 0.05f, -0.134f), 0.2f, 0.18f, false);
        }
        m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, m.Far ? [new(0.05f, top), new(r, top), new(0.05f, top + spire)] : [new(0.05f, top), new(r + 0.16f, top), new(r + 0.16f, top + 0.4f), new(r * 0.92f, top + 0.6f), new(0.05f, top + spire)], false, 0.5f);
        if (m.Near)
            for (int i = 0; i < n; i++)
            {
                // Gablets over the arches, and leaves of stone climbing the edges of the spire.
                float a = MathF.Tau * (i + 0.5f) / n;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                FrenchPinnacle(m, x + way.X * (r - 0.02f), top + 0.35f, z + way.Z * (r - 0.02f), 0.16f, 1.7f, t.Dressed);
                for (int k = 1; k < 6; k++)
                {
                    float up = 0.6f + (spire - 0.6f) * k / 6.5f, at = r * 0.92f * (1 - k / 6.5f);
                    m.Block(KitMaterial.Ashlar, t.Dressed, x + way.X * at, top + up, z + way.Z * at, 0.17f, 0.22f, 0.17f, Sides.None);
                }
            }
        FrenchEpi(m, x, top + spire, z, 1.6f);
    }

    /// <summary>The iron basket the fire of a lighthouse burns in. The flames themselves are left to the renderer.</summary>
    private static void FrenchCresset(Mason m, float x, float y, float z, float r)
    {
        m.Anchor("beacon", new(x, y + 1.5f, z), Vector3.UnitY);
        if (m.Far) return;
        uint iron = Rgb(0.62f, 0.55f, 0.50f);
        m.Lathe(KitMaterial.Iron, iron, x, z, m.Pick(10, 6, 0), [new(r * 0.5f, y), new(r * 0.24f, y + 0.25f), new(r * 0.24f, y + 0.7f), new(r, y + 1.05f), new(r, y + 1.4f), new(r - 0.1f, y + 1.4f), new(0.05f, y + 1.15f)]);
        if (!m.Near) return;
        // Billets of oak, stacked crosswise.
        for (int i = 0; i < 4; i++)
        {
            float a = MathF.PI * i / 4;
            Vector3 way = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * (r * 0.62f);
            m.Beam(KitMaterial.Timber, Rgb(0.34f, 0.27f, 0.22f), new Vector3(x, y + 1.24f + 0.09f * i, z) - way, new Vector3(x, y + 1.24f + 0.09f * i, z) + way, 0.14f, 0.13f);
        }
    }

    // ---- The town wall ------------------------------------------------------------------------------

    /// <summary>
    /// A stretch of wall to measure, laid out as <see cref="CurtainWall"/>, so that the towers and gates of
    /// either sort meet it at the walk. Its parapet stands out on close-set brackets.
    /// </summary>
    private static KitMesh FrenchCurtainWall(int seed, float length, int lod)
    {
        length = Math.Max(1.5f, length);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        var m = new Mason("french curtain wall", seed, lod);
        const float batter = 0.38f, foot = 1.9f, o = 0.38f;
        float half = length / 2, h = WallThickness / 2;
        var front = new Facade(new(0, foot, h), Vector3.UnitX);
        var back = new Facade(new(0, 0, -h), -Vector3.UnitX);
        m.Quad(KitMaterial.Ashlar, t.Block, new(-half, 0, h + batter), new(half, 0, h + batter), new(half, foot, h), new(-half, foot, h));
        var loops = new List<Opening>();
        int count = (int)MathF.Round(length / 6);
        for (int i = 0; i < count; i++) loops.Add(new Opening(-half + length * (i + 0.5f) / count, i % 2 == 0 ? 1.0f : 2.0f, 0.15f, 1.5f, Head.Flat, Fill.Dark) { Frame = 0, Depth = 0.3f });
        m.Wall(front, length, WallWalk - foot, loops, t.Face, t.Stone);
        m.Wall(back, length, WallWalk, [], t.Face, t.Stone, false);
        m.Quad(KitMaterial.Cobble, Times(t.Block, 0.95f), new(-half, WallWalk, h), new(half, WallWalk, h), new(half, WallWalk, -h), new(-half, WallWalk, -h), Vector3.UnitX);
        Battlement(m, new Facade(new(0, 0, h + o), Vector3.UnitX), -half, half, WallWalk, 0.5f, t.Face, t.Stone, t.Dressed);
        m.Quad(KitMaterial.Ashlar, m.Far ? Times(t.Dressed, 0.8f) : t.Dressed, new(-half, WallWalk, h), new(half, WallWalk, h), new(half, WallWalk, h + o), new(-half, WallWalk, h + o));
        if (m.Middle) m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.85f), new(-half, WallWalk - 0.7f, h + 0.01f), new(half, WallWalk - 0.7f, h + 0.01f), new(half, WallWalk, h + o - 0.04f), new(-half, WallWalk, h + o - 0.04f));
        Corbels(m, new Facade(new(0, 0, h), Vector3.UnitX), -half, half, WallWalk, o, t.Dressed, 0.82f);
        if (m.Near)
        {
            m.Box(KitMaterial.Ashlar, t.Dressed, new(-half, WallWalk, -h), new(half, WallWalk + 0.22f, -h + 0.3f), Sides.Bottom);
            // The foot is laid in blocks, and a band of them ends it.
            m.Slab(front, KitMaterial.Ashlar, t.Dressed, -half, half, -0.06f, 0.18f, 0.05f);
        }
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 P(float y, float z) => new(s * half, y, z);
            Vector3[] section = [P(0, h), P(0, -h), P(WallWalk, -h), P(WallWalk, h)], toe = [P(0, h + batter), P(0, h), P(foot, h)];
            if (s < 0) { Array.Reverse(section); Array.Reverse(toe); }
            m.Poly(t.Face, t.Stone, section);
            m.Poly(KitMaterial.Ashlar, t.Block, toe);
            if (!m.Middle) continue;
            Vector3[] bracket = [P(WallWalk - 0.7f, h + 0.01f), P(WallWalk, h + 0.01f), P(WallWalk, h + o - 0.04f)];
            if (s < 0) Array.Reverse(bracket);
            m.Poly(KitMaterial.Ashlar, t.Dressed, bracket);
        }
        m.Mesh.Footprint = new(half, WallHalfDepth);
        return m.Mesh;
    }

    /// <summary>
    /// A round wall tower under a tall blue cone. Doors at the height of the wall walk open to -x and +x,
    /// and one at the foot to the town, as on the common one.
    /// </summary>
    private static KitMesh FrenchRoundTower(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french round tower", seed, lod);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        int look = (seed & 0xFFFF) % 5;
        const float r = 4.0f, batter = 0.45f;
        float top = WallWalk + (look == 1 ? 3.6f : Draw(rng, 4.0f, 6.4f)), hat = look switch { 0 => 9.5f, 1 => 8.0f, 2 => 11.5f, 3 => 7.0f, _ => 10.0f };
        FrenchCrown crown = look is 1 or 4 ? FrenchCrown.Double : FrenchCrown.Gallery;
        int n = FrenchSides(m, 16);
        float peak = FrenchTour(m, t, 0, 0, r, top, hat, crown, 16, batter, true, 2.0f);
        if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, n, [new(r - 0.01f, WallWalk - 0.55f), new(r + 0.1f, WallWalk - 0.45f), new(r + 0.1f, WallWalk - 0.25f), new(r - 0.01f, WallWalk - 0.15f)], true, 0.5f);
        foreach (float a in (ReadOnlySpan<float>)[0, 0.95f, -0.95f]) FrenchTowerLight(m, t, 0, 0, r, n, a, 3.0f, 0.16f, 1.5f, Fill.Dark);
        foreach (float a in (ReadOnlySpan<float>)[0.5f, -0.5f]) FrenchTowerLight(m, t, 0, 0, r, n, a, top - 3.2f, 0.16f, 1.5f, Fill.Dark);
        FrenchFootDoor(m, t, 0, 0, r, batter, n, MathF.PI, 1.1f, 2.1f);
        foreach (int s in (ReadOnlySpan<int>)[1, -1]) FrenchTowerLight(m, t, 0, 0, r, n, s * QuarterTurn, WallWalk + 0.02f, 0.95f, 1.9f, Fill.Door);
        FrenchTowerLight(m, t, 0, 0, r, n, MathF.PI + 0.78f, WallWalk + 1.2f, 0.75f, 1.4f);
        FrenchTowerLight(m, t, 0, 0, r, n, 0, top - 2.9f, 0.6f, 1.2f);
        Flagpole(m, 0, peak + 1.4f, 0, 1.6f, t.Oak);
        m.Mesh.Footprint = new(r + batter, r + batter);
        return m.Mesh;
    }

    /// <summary>A square wall tower with a roofed gallery and the pavilion roof of a town house. Doors as on the round one.</summary>
    private static KitMesh FrenchSquareTower(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french square tower", seed, lod);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        int look = (seed & 0xFFFF) % 5;
        const float h = 3.8f, o = 0.42f, tall = 1.9f;
        float top = WallWalk + Draw(rng, 4.0f, 6.0f), rise = look % 2 == 0 ? 8.5f : 7.0f;
        bool turrets = look is 1 or 2, open = look == 3;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -h, h, -h, h);
            var holes = new List<Opening>();
            Opening slit = new(0, 3.2f, 0.16f, 1.5f, Head.Flat, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.12f, Depth = 0.3f };
            var door = new Opening(0, 0, 1.0f, 2.0f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.2f, Depth = 0.3f, Tint = t.Shutter };
            Opening light = FrenchCroisee(0, top - 3.1f, 1.0f, 1.7f, t);
            if (s == 0) holes.AddRange([slit with { X = -1.7f }, slit with { X = 1.7f }, light]);
            else if (s == 2) holes.AddRange([door with { W = 1.15f }, light with { Y = WallWalk + 0.7f }]);
            else holes.Add(door with { Y = WallWalk + 0.02f });
            m.Wall(f, 2 * h, top, holes, t.Face, t.Stone);
            if (m.Far) continue;
            for (int k = 0; k < (s == 2 ? 2 : 1); k++)
            {
                // The sloping foot leaves room for the door to the town.
                float a = s == 2 && k == 1 ? 0.8f : -h, b = s == 2 && k == 0 ? -0.8f : h, la = a == -h ? a - 0.4f : a, lb = b == h ? b + 0.4f : b;
                m.Quad(KitMaterial.Ashlar, t.Block, f.At(la, 0, 0.4f), f.At(lb, 0, 0.4f), f.At(b, 2.2f, 0.003f), f.At(a, 2.2f, 0.003f));
                if (b != h) m.Poly(KitMaterial.Ashlar, t.Block, [f.At(b, 0, 0.4f), f.At(b, 0), f.At(b, 2.2f)]);
                if (a != -h) m.Poly(KitMaterial.Ashlar, t.Block, [f.At(a, 0), f.At(a, 0, 0.4f), f.At(a, 2.2f)]);
            }
        }
        float eaves = top + tall, peak;
        if (open)
        {
            // An open walk behind merlons, and a smaller house inside it.
            const float g = h + o, inner = 2.5f;
            for (int s = 0; s < 4; s++)
            {
                float run = s % 2 == 0 ? g : g - 0.45f;
                Battlement(m, Facade.Around(s, -g, g, -g, g), -run, run, top, 0.45f, t.Face, t.Stone, t.Dressed, trim: s % 2 == 0 ? 0 : 0.051f);
                Corbels(m, Facade.Around(s, -h, h, -h, h), -h, h, top, o, t.Dressed, 0.72f);
                m.Wall(Facade.Around(s, -inner, inner, -inner, inner, top), 2 * inner, 3.4f, [], t.Face, t.Stone);
            }
            m.Quad(KitMaterial.Ashlar, t.Dressed, new(-g, top, -g), new(g, top, -g), new(g, top, g), new(-g, top, g));
            m.Quad(KitMaterial.Cobble, t.Block, new(-h, top + 0.05f, h), new(h, top + 0.05f, h), new(h, top + 0.05f, -h), new(-h, top + 0.05f, -h));
            FrenchComble(m, t, 0, 0, 2 * inner, 2 * inner, top + 3.4f, rise, true, 1.8f, false, 1);
            peak = top + 3.4f + rise;
        }
        else
        {
            FrenchBrattice(m, t, -h, h, -h, h, top, o, tall);
            FrenchComble(m, t, 0, 0, 2 * (h + o), 2 * (h + o), eaves, rise, true, 1.8f, false, look == 0 ? 0.62f : 1);
            peak = eaves + rise;
            float slope = rise / (h + o);
            FrenchLucarne(m, t, 0, eaves + 0.03f, h + o + 0.1f, 0, slope, 1.9f, 2.4f, 1.8f, false);
        }
        if (turrets)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                int n = m.Pick(8, 6, 4);
                float x = s * (h + o), z = h + o;
                m.Lathe(t.Face, t.Stone, x, z, n, [new(0.05f, top - 1.3f), new(0.85f, top + 0.1f), new(0.85f, eaves + 0.5f)], true, 0.5f);
                FrenchHat(m, x, z, 0.85f, eaves + 0.5f, 3.6f, t.Slate, n, true, 0.2f, 1.1f);
            }
        Flagpole(m, look == 0 && !open ? 1.6f : 0, peak + 1.2f, 0, 1.6f, t.Oak);
        m.Mesh.Footprint = new(h + 0.4f, h + 0.4f);
        return m.Mesh;
    }

    /// <summary>
    /// A town gate after the Porte Narbonnaise: two round towers under blue cones, a house with a steep
    /// roof between them, a niche with the Virgin over the arch. Its passage and the places where the
    /// walls join are those of the common <see cref="Gatehouse"/>.
    /// </summary>
    private static KitMesh FrenchGatehouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french gatehouse", seed, lod);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        int look = (seed & 0xFFFF) % 5;
        const float r = 3.1f, tx = GateWidth / 2 + r - 0.25f, tz = 0.6f, z0 = -4.3f, z1 = 2.4f, o = 0.42f;
        float top = WallWalk + (look == 2 ? 3.8f : 2.4f), high = WallWalk + Draw(rng, 3.4f, 5.0f), deep = z1 - z0, rise = look == 2 ? 7.5f : 6.0f, hat = look switch { 1 => 6.5f, 2 => 8.5f, 3 => 10, _ => 8 };
        var gate = new Opening(0, 0, GateWidth, GateHeight, look % 2 == 0 ? Head.Pointed : Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.45f, Depth = deep };
        Opening light = FrenchCroisee(0, GateHeight + 1.5f, 1.1f, top - GateHeight - 2.6f, t);
        m.Wall(new Facade(new(0, 0, z1), Vector3.UnitX), 2 * tx, top, [gate, light with { X = -1.45f, W = 0.8f, Uprights = 0 }, light with { X = 1.45f, W = 0.8f, Uprights = 0 }], t.Face, t.Stone);
        m.Wall(new Facade(new(0, 0, z0), -Vector3.UnitX), 2 * tx, top, [gate with { Depth = 0 }, light with { X = -3.2f }, light, light with { X = 3.2f }], t.Face, t.Stone);
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -tx, tx, z0, z1), deep, top, [], t.Face, t.Stone);
        FrenchGirdle(m, -tx, tx, z0, z1, top - 0.27f, 0.29f, 0.3f, t.Dressed, 14);

        // A gallery over the arch, from tower to tower.
        {
            float slope = rise / (deep / 2), reach = tx - r * 0.45f, b = top + 1.0f;
            var f = new Facade(new(0, 0, z1), Vector3.UnitX);
            if (look != 2)
            {
                m.Quad(t.Face, t.Stone, f.At(-reach, top, o), f.At(reach, top, o), f.At(reach, b, o), f.At(-reach, b, o));
                m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(-reach, b, o), f.At(reach, b, o), f.At(reach, top + 1.3f, -1.35f / slope), f.At(-reach, top + 1.3f, -1.35f / slope));
                if (m.Near) m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(-reach, top), f.At(reach, top), f.At(reach, top, o), f.At(-reach, top, o));
                else m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.85f), f.At(-reach, top - 0.7f), f.At(reach, top - 0.7f), f.At(reach, top, o), f.At(-reach, top, o));
                Corbels(m, f, -reach, reach, top, o, t.Dressed, 0.7f);
                for (int i = -1; i < 2 && m.Near; i++) m.Quad(KitMaterial.Iron, Rgb(0.3f, 0.28f, 0.27f), f.At(i * 1.2f - 0.12f, top + 0.12f, o + 0.012f), f.At(i * 1.2f + 0.12f, top + 0.12f, o + 0.012f), f.At(i * 1.2f + 0.12f, top + 0.8f, o + 0.012f), f.At(i * 1.2f - 0.12f, top + 0.8f, o + 0.012f));
            }
            if (m.Near)
                using (m.At(0, GateHeight + 0.75f, z1))
                {
                    // The Virgin keeps the gate.
                    var g = new Facade(Vector3.Zero, Vector3.UnitX);
                    m.Slab(g, KitMaterial.Ashlar, t.Dressed, -0.42f, 0.42f, 0, 0.22f, 0.5f);
                    m.Lathe(KitMaterial.Plaster, Rgb(0.62f, 0.72f, 0.92f), 0, 0.26f, 6, [new(0.2f, 0.22f), new(0.22f, 1.25f), new(0.09f, 1.4f), new(0.14f, 1.58f), new(0.03f, 1.75f)]);
                    m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0.22f, 4, [new(0.1f, 1.9f), new(0.46f, 1.9f), new(0.46f, 2.08f), new(0.03f, 3.0f)], false, 0.5f);
                }
        }
        FrenchComble(m, t, 0, (z0 + z1) / 2, 2 * tx, deep, top, rise, true, 1.7f, look is 0 or 2 or 3, 0.8f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchLucarne(m, t, s * 1.7f, top + 0.03f, z0 - 0.1f, MathF.PI, rise / (deep / 2), 1.8f, 2.3f, 1.7f, false, 0.9f, true);

        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s * tx, wall = high + (look == 4 && s > 0 ? 2.6f : 0);
            FrenchCrown crown = look == 1 || look == 4 && s > 0 ? FrenchCrown.Double : look == 2 ? FrenchCrown.Plain : FrenchCrown.Gallery;
            int sides = crown == FrenchCrown.Double ? 10 : 16, n = FrenchSides(m, sides);
            float peak = FrenchTour(m, t, x, tz, r, crown == FrenchCrown.Plain ? wall + 1.5f : wall, hat, crown, sides, 0.42f, true, 1.9f);
            foreach (float a in (ReadOnlySpan<float>)[0.05f, 0.95f, -0.85f])
                FrenchTowerLight(m, t, x, tz, r, n, a * s, 2.7f, 0.16f, 1.5f, Fill.Dark);
            foreach (float a in (ReadOnlySpan<float>)[-0.45f, 1.2f]) FrenchTowerLight(m, t, x, tz, r, n, a * s, 6.4f, 0.16f, 1.5f, Fill.Dark);
            FrenchTowerLight(m, t, x, tz, r, n, s * 0.4f, wall - 2.6f, 0.75f, 1.5f);
            Flagpole(m, x, peak + 1.2f, tz, 1.6f, t.Oak);
            m.Anchor("torch", new(s * (GateWidth / 2 + 0.75f), 2.7f, z1 + 0.35f), Vector3.UnitZ);
            if (!m.Near) continue;
            m.Beam(KitMaterial.Timber, t.Oak, new(s * (GateWidth / 2 + 0.75f), 2.05f, z1 - 0.05f), new(s * (GateWidth / 2 + 0.75f), 2.6f, z1 + 0.35f), 0.08f, 0.08f);
            // The door leaf, thrown back against the wall of the passage.
            float px = s * (GateWidth / 2 - 0.02f), ix = s * (GateWidth / 2 - 0.14f);
            m.Box(KitMaterial.Planks, t.Oak, new(Math.Min(px, ix), 0.05f, z0 + 0.5f), new(Math.Max(px, ix), GateHeight - GateWidth * 0.8f + 0.9f, z0 + 0.5f + GateWidth / 2), s > 0 ? Sides.Right : Sides.Left);
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);
        if (!m.Far)
        {
            float hung = 2.75f, z = z1 - 0.9f;
            int uprights = m.Pick(9, 5, 0);
            for (int i = 0; i < uprights; i++)
            {
                float x = GateWidth / 2 * (2 * (i + 0.5f) / uprights - 1);
                m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.72f, 0.66f), new(x, hung, z), new(x, GateHeight, z), 0.075f, 0.075f, false);
            }
            for (int k = 0; k < 3 && m.Near; k++)
            {
                float y = hung + 0.12f + k * 0.45f, reach = GateWidth / 2 * Math.Clamp((GateHeight - y) / (GateWidth * 0.4f), 0.2f, 1);
                m.Beam(KitMaterial.Timber, t.Oak, new(-reach, y, z), new(reach, y, z), 0.11f, 0.11f, false);
            }
        }
        m.Mesh.Footprint = new(tx + r + 0.42f, 4.75f);
        return m.Mesh;
    }

    // ---- The donjon ---------------------------------------------------------------------------------

    /// <summary>
    /// A donjon. The kings of France built them round, or of several rounds together, so that no corner
    /// could be mined: the seed picks one after Vincennes, Étampes, Châteaudun, Coucy or Provins.
    /// </summary>
    private static KitMesh FrenchKeep(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french keep", seed, lod);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        int look = (seed & 0xFFFF) % 5;
        float side = Chance(rng, 0.5f) ? 1 : -1, face = 0, flag = 0;
        Vector3 pole = default;
        // Windows of the lord's floors around a drum.
        void Lights(float x, float z, float r, int sides, ReadOnlySpan<float> angles, float from, float to, int rows, float w)
        {
            int n = FrenchSides(m, sides);
            for (int k = 0; k < rows; k++)
                foreach (float a in angles)
                    FrenchTowerLight(m, t, x, z, r, n, a + (k % 2) * MathF.Tau / sides, from + (to - from) * k / rows, k == 0 ? 0.2f : w, k == 0 ? 1.6f : 2.3f, k == 0 ? Fill.Dark : Fill.Glass);
        }
        switch (look)
        {
            case 0:
            {
                // Vincennes: a square with a tower on every corner, and a walk around the roof.
                const float h = 6.6f, r = 2.9f, at = 7.0f;
                float top = Draw(rng, 21, 23), rise = 8.5f;
                float[] joints = [5.4f, 10.4f, 15.4f];
                for (int s = 0; s < 4; s++)
                {
                    var holes = new List<Opening>();
                    if (s == 0) holes.Add(new Opening(0, 0, 2.2f, 3.8f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.8f, Tint = t.Oak, Landmark = true });
                    for (int k = 0; k < 3; k++)
                        for (int i = -1; i < 2; i += 2) holes.Add(FrenchCroisee(i * 1.75f, joints[k] + 1.0f, 1.35f, 2.9f, t) with { Landmark = s % 2 == 0 && k == 1 });
                    FrenchStoreys(m, t, Facade.Around(s, -h, h, -h, h), 2 * h, top, 0, joints, holes, false);
                }
                FrenchBrattice(m, t, -h, h, -h, h, top, 0.5f, 2.0f, 2.8f);
                FrenchComble(m, t, 0, 0, 2 * h + 1, 2 * h + 1, top + 2, rise, true, 2.4f, true, 0.7f);
                foreach (int s in (ReadOnlySpan<int>)[0, 2])
                {
                    Vector3 p = Facade.Around(s, -h, h, -h, h).At(0, top + 2.03f, 0.6f);
                    FrenchLucarne(m, t, p.X, p.Y, p.Z, s * QuarterTurn, rise / (h + 0.5f), 2.3f, 3.0f, 2.4f);
                }
                for (int c = 0; c < 4; c++)
                {
                    float x = (c % 2 * 2 - 1) * at, z = (1 - c / 2 * 2) * at, a = MathF.Atan2(x, z), peak = FrenchTour(m, t, x, z, r, top + 1.4f, 8.0f, FrenchCrown.Double, 12, 0.5f, true, 2.0f);
                    Lights(x, z, r, 12, [a - MathF.PI / 4, a + MathF.PI / 4], 4, top - 0.5f, 4, 0.7f);
                    if (c == 0) pole = new(x, peak + 1.4f, z);
                }
                Chimney(m, side * 3.2f, -2.2f, top + 6, top + rise + 3.6f, 2.0f, 1.0f, KitMaterial.Ashlar, t.Block);
                face = h;
                break;
            }
            case 1:
            {
                // Étampes: a clover of four towers around a taller one.
                const float r = 5.0f, at = 4.3f;
                float top = Draw(rng, 17, 20);
                for (int c = 0; c < 4; c++)
                {
                    float x = (c % 2 * 2 - 1) * at, z = (1 - c / 2 * 2) * at, a = MathF.Atan2(x, z);
                    FrenchTour(m, t, x, z, r, top + 0.07f * c, 8.5f, FrenchCrown.Gallery, 16, 0.6f, true, 2.0f);
                    Lights(x, z, r, 16, [a - MathF.PI / 4, a, a + MathF.PI / 4], 4, top - 0.5f, 3, 1.0f);
                }
                int n = FrenchSides(m, 16);
                m.Lathe(t.Face, t.Stone, 0, 0, n, [new(3.6f, top - 1), new(3.6f, top + 9.5f)], true, 0.5f);
                for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, 0, 0, 3.6f, n, i * QuarterTurn, top + 6.2f, 0.95f, 2.0f);
                if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, n, [new(3.59f, top + 9), new(3.8f, top + 9.3f), new(3.8f, top + 9.52f)], true, 0.5f);
                FrenchHat(m, 0, 0, m.Near ? 3.8f : 3.6f, top + 9.5f, 9.5f, t.Slate, n, true, 0.35f, 2.4f);
                pole = new(0, top + 20.6f, 0);
                // A house for the door between the two front lobes.
                face = 9.6f;
                m.Wall(new Facade(new(0, 0, face), Vector3.UnitX), 4.4f, 6.2f, [new Opening(0, 0, 2.2f, 3.8f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.7f, Tint = t.Oak, Landmark = true }], KitMaterial.Ashlar, t.Block);
                foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -2.2f, 2.2f, 5.2f, face), face - 5.2f, 6.2f, [], KitMaterial.Ashlar, t.Block);
                FrenchComble(m, t, 0, (face + 5.2f) / 2, 4.4f, face - 5.2f, 6.2f, 4.2f, true, 1.4f, false, 1);
                break;
            }
            case 2 or 3:
            {
                // Châteaudun and Coucy: one huge drum, as high as three houses, with its stair beside it.
                bool open = look == 3;
                float r = open ? 8.6f : 7.9f, top = Draw(rng, 20, 23) - (open ? 1.5f : 0), hat = open ? 9.5f : 14.5f, batter = 0.8f;
                float peak = FrenchTour(m, t, 0, 0, r, top, hat, open ? FrenchCrown.Double : FrenchCrown.Gallery, 24, batter, true, 2.8f);
                int n = FrenchSides(m, 24);
                Lights(0, 0, r, 24, [0.52f, -0.52f, 1.57f, -1.57f, 2.62f, -2.62f], 4.2f, top + 1, 4, 1.25f);
                if (!m.Far)
                    foreach (float y in (ReadOnlySpan<float>)[8.0f, 12.6f])
                        m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, n, m.Near ? [new(r - 0.01f, y), new(r + 0.14f, y + 0.08f), new(r + 0.14f, y + 0.24f), new(r - 0.01f, y + 0.36f)] : [new(r - 0.01f, y), new(r + 0.1f, y + 0.1f), new(r - 0.01f, y + 0.36f)], true, 0.5f);
                float sx = side * r * 0.76f, sz = -r * 0.76f;
                FrenchTour(m, t, sx, sz, 2.3f, top + (open ? 5 : 3.5f), open ? 6.5f : 7.5f, FrenchCrown.Plain, 12, 0.35f, true, 1.8f);
                for (int k = 0; k < 4; k++) FrenchTowerLight(m, t, sx, sz, 2.3f, FrenchSides(m, 12), MathF.Atan2(sx, sz) + (k % 2 - 0.5f) * 0.8f, 3.5f + k * 5, 0.35f, 1.5f, k == 3 ? Fill.Glass : Fill.Dark);
                if (!open && !m.Far)
                    for (int i = 0; i < 6; i++)
                    {
                        // Peepholes on the great cone.
                        float a = MathF.Tau * (i + 0.5f) / 6, up = i % 2 == 0 ? 0.28f : 0.5f, ring = (r + 0.55f) * (1 - up) * 0.985f;
                        FrenchPeep(m, t, MathF.Sin(a) * ring, top + 2.1f + hat * up, MathF.Cos(a) * ring, a, hat / (r + 0.55f), 1.1f);
                    }
                if (!open) Chimney(m, -side * 3.0f, 2.2f, top + 8, top + 15.5f, 1.9f, 1.0f, KitMaterial.Ashlar, t.Block);
                else m.Anchor("chimney", new(0, peak, 0), Vector3.UnitY);
                FrenchFootDoor(m, t, 0, 0, r, batter, n, 0, 2.2f, 3.6f);
                face = r + batter;
                pole = new(0, peak + 2.0f, 0);
                break;
            }
            default:
            {
                // Provins: an octagon that grows out of a square, a turret on each corner of it.
                const float h = 7.6f, r = 7.0f, low = 10.5f;
                float top = Draw(rng, 19, 21);
                for (int s = 0; s < 4; s++)
                {
                    var holes = new List<Opening>();
                    if (s == 0) holes.Add(new Opening(0, 0, 2.2f, 3.8f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.8f, Tint = t.Oak, Landmark = true });
                    for (int i = -1; i < 2; i += 2) holes.Add(FrenchCroisee(i * 2.6f, 6.2f, 1.2f, 2.4f, t));
                    FrenchStoreys(m, t, Facade.Around(s, -h, h, -h, h), 2 * h, low, 0, [5.2f], holes, false);
                }
                // The leads around the foot of the octagon.
                m.Quad(KitMaterial.Slate, Times(t.Slate, 0.85f), new(-h, low, h), new(h, low, h), new(h, low, -h), new(-h, low, -h));
                if (!m.Far) for (int s = 0; s < 4; s++) FrenchBalustrade(m, Facade.Around(s, -h, h, -h, h), -h + 1.5f, h - 1.5f, low + 0.02f, 1.0f, 0.25f, t.Dressed);
                float peak = FrenchTour(m, t, 0, 0, r, top, 12.5f, FrenchCrown.Gallery, 8, 0, false, 2.8f);
                int n = FrenchSides(m, 8);
                for (int i = 0; i < 8; i++) FrenchTowerLight(m, t, 0, 0, r, n, MathF.Tau * i / 8, low + 2.4f, 1.3f, 2.8f);
                for (int c = 0; c < 4; c++)
                {
                    float x = (c % 2 * 2 - 1) * (h - 0.3f), z = (1 - c / 2 * 2) * (h - 0.3f), a = MathF.Atan2(x, z);
                    FrenchTour(m, t, x, z, 2.3f, low + 4.5f, 6.8f, FrenchCrown.Plain, 12, 0.4f, true, 1.7f);
                    int k = FrenchSides(m, 12);
                    foreach (float y in (ReadOnlySpan<float>)[3.6f, 8.2f]) FrenchTowerLight(m, t, x, z, 2.3f, k, a, y, 0.3f, 1.5f, Fill.Dark);
                    FrenchTowerLight(m, t, x, z, 2.3f, k, a, low + 1.6f, 0.7f, 1.6f);
                }
                Chimney(m, side * 2.6f, -2.0f, top + 7, top + 13.5f, 1.8f, 1.0f, KitMaterial.Ashlar, t.Block);
                face = h;
                pole = new(0, peak + 2.0f, 0);
                break;
            }
        }
        flag = pole.Y;
        Flagpole(m, pole.X, flag, pole.Z, 2.0f, t.Oak);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.9f, 2.9f, face + 0.3f), Vector3.UnitZ);
        if (!m.Far)
            for (int i = 0; i < 2; i++) m.Block(KitMaterial.Ashlar, t.Dressed, 0, 0, face + 0.5f - 0.2f * i, 3.6f - 0.6f * i, 0.15f + 0.12f * i, 0.9f - 0.4f * i, Sides.Bottom | Sides.Back);
        m.Mesh.Footprint = new(10.5f, 10.5f);
        return m.Mesh;
    }

    // ---- The light for ships ------------------------------------------------------------------------

    /// <summary>
    /// A harbour light: a strong pale tower that could stand a siege, and on it a turret or a lantern of
    /// stone in which a fire burns at night. After the Tour de la Lanterne at La Rochelle and the Tour de
    /// Constance at Aigues-Mortes.
    /// </summary>
    private static KitMesh FrenchLighthouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french lighthouse", seed, lod);
        FrenchTown t = FrenchTown.Of(seed) with { Face = KitMaterial.Ashlar };
        int look = (seed & 0xFFFF) % 5;
        // The Black Prince's tower at Cordouan had eight sides, the others are round.
        bool round = look != 2, tiered = look == 3;
        float side = Chance(rng, 0.5f) ? 1 : -1, r = look switch { 2 => 3.5f, 3 => 3.8f, 4 => 3.3f, _ => 3.8f };
        float top = look switch { 0 => Draw(rng, 14.5f, 16.5f), 1 => Draw(rng, 11.5f, 13), 2 => Draw(rng, 17, 19), 3 => Draw(rng, 9, 10), _ => Draw(rng, 13.5f, 15) };
        const float batter = 0.5f, o = 0.5f;
        int near = round ? 20 : 8, n = round ? m.Pick(20, 12, 8) : 8;
        float ring = r + o, deck = top + 0.1f;

        // The drum, its foot in great blocks that the spray can beat on.
        if (m.Far) m.Lathe(t.Face, t.Stone, 0, 0, n, [new(r + batter * 0.6f, 0), new(r, top - 0.9f), new(ring, top), new(ring, top + 1.2f), new(0.05f, top + 1.2f)], round, 0.5f);
        else
        {
            m.Lathe(KitMaterial.Ashlar, t.Block, 0, 0, n, [new(r + batter, 0), new(r + 0.003f, 3.0f)], round, 0.5f);
            m.Lathe(t.Face, t.Stone, 0, 0, n, [new(r, 2.9f), new(r, top)], round, 0.5f);
            FrenchRingCorbels(m, 0, 0, r, top, o, 1.05f, t.Dressed, n);
            if (m.Near) m.Lathe(t.Face, t.Stone, 0, 0, n, [new(r - 0.03f, top), new(ring, top)], round, 0.5f);
            FrenchMerlons(m, t, 0, 0, ring, top, 0.36f, n, 0.8f, 0.7f);
            m.Lathe(KitMaterial.Cobble, t.Block, 0, 0, n, [new(ring - 0.3f, deck - 0.02f), new(0.05f, deck)], round, 0.5f);
            foreach (float y in (ReadOnlySpan<float>)[top * 0.36f, top * 0.68f])
                m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, n, m.Near ? [new(r - 0.01f, y), new(r + 0.11f, y + 0.08f), new(r + 0.11f, y + 0.22f), new(r - 0.01f, y + 0.32f)] : [new(r - 0.01f, y), new(r + 0.08f, y + 0.1f), new(r - 0.01f, y + 0.32f)], round, 0.5f);
        }
        FrenchFootDoor(m, t, 0, 0, r, batter, n, 0, 1.3f, 2.5f);
        foreach (float a in (ReadOnlySpan<float>)[0, 1.571f, -1.571f, 3.1416f]) FrenchTowerLight(m, t, 0, 0, r, n, a, top * 0.36f + 1.0f, 0.2f, 1.5f, Fill.Dark);
        foreach (float a in (ReadOnlySpan<float>)[0, 1.571f, -1.571f, 3.1416f]) FrenchTowerLight(m, t, 0, 0, r, n, a, top * 0.68f + 0.9f, 0.8f, 1.7f);
        m.Anchor("torch", new(1.15f, 2.6f, r + batter + 0.3f), Vector3.UnitZ);

        // A slim round turret, its foot on the walk.
        void Turret(float x, float z, float tr, float from, float to)
        {
            int k = m.Pick(12, 8, 6);
            m.Lathe(t.Face, t.Stone, x, z, k, [new(tr, from), new(tr, to)], true, 0.5f);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, k, [new(tr - 0.01f, to - 0.5f), new(tr + 0.2f, to - 0.15f), new(tr + 0.2f, to)], true, 0.5f);
        }
        switch (look)
        {
            case 0:
            {
                // Aigues-Mortes: the fire stands in the open, on a turret at the edge of the walk.
                float x = side * 1.5f, z = -1.3f, tr = 1.5f, up = top + Draw(rng, 6.5f, 8);
                int k = m.Pick(12, 8, 6);
                Turret(x, z, tr, top, up);
                float rim = tr + (m.Far ? 0 : 0.2f);
                m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, k, m.Far ? [new(rim, up), new(0.05f, up)] : [new(rim, up), new(rim, up + 0.55f), new(rim - 0.3f, up + 0.55f), new(rim - 0.3f, up + 0.12f), new(0.05f, up + 0.12f)], true, 0.5f);
                if (m.Near)
                    for (int i = 0; i < 6; i++)
                    {
                        // Bars that keep the burning logs from falling.
                        float a = MathF.Tau * (i + 0.5f) / 6;
                        Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                        m.Beam(KitMaterial.Iron, Rgb(0.62f, 0.55f, 0.50f), new Vector3(x, up + 0.5f, z) + way * (rim - 0.15f), new Vector3(x, up + 2.6f, z) + way * (rim - 0.45f), 0.08f, 0.08f);
                    }
                FrenchCresset(m, x, up + 0.12f, z, 0.7f);
                foreach (float a in (ReadOnlySpan<float>)[0, 2.09f, 4.19f]) FrenchTowerLight(m, t, x, z, tr, k, a, up - 2.6f, 0.4f, 1.3f);
                // The stair comes up under a hat of its own.
                float sx = -side * 1.9f, sz = -1.2f;
                FrenchTour(m, t, sx, sz, 1.0f, top + 2.6f, 3.2f, FrenchCrown.Plain, 8, 0, true, 1.2f);
                Flagpole(m, sx, top + 6.6f, sz, 1.6f, t.Oak);
                break;
            }
            case 1 or 4:
            {
                // La Rochelle: an open lantern at the foot of a great spire of stone.
                float lr = look == 1 ? 2.5f : 2.0f, floor = top + (look == 1 ? 1.6f : 3.4f), spire = look == 1 ? 10.5f : 8.5f;
                m.Lathe(t.Face, t.Stone, 0, 0, 8, [new(lr + 0.12f, top), new(lr + 0.12f, floor), new(0.05f, floor)], false, 0.5f);
                FrenchLantern(m, t, 0, floor, 0, lr, 3.3f, spire);
                FrenchCresset(m, 0, floor, 0, 0.75f);
                if (look == 4) for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, 0, 0, lr + 0.12f, 8, i * QuarterTurn, top + 1.2f, 0.7f, 1.5f);
                float sx = side * (r - 0.35f), sz = -1.2f, up = top + 4.2f;
                FrenchTour(m, t, sx, sz, 0.95f, up, 3.6f, FrenchCrown.Plain, 8, 0, true, 1.2f);
                Flagpole(m, sx, up + 4.4f, sz, 1.4f, t.Oak);
                break;
            }
            case 2:
            {
                // Cordouan: a bare platform with a fire on a stone hearth, and a hermit's hut under it.
                float up = top + 2.4f, hr = 1.7f;
                m.Lathe(KitMaterial.Ashlar, t.Block, 0, 0, 8, [new(hr + 0.3f, top), new(hr, up), new(0.05f, up)], false, 0.5f);
                FrenchCresset(m, 0, up, 0, 0.95f);
                float sx = side * 2.1f, sz = -2.1f;
                FrenchTour(m, t, sx, sz, 0.9f, top + 1.7f, 2.2f, FrenchCrown.Plain, 8, 0, true, 1.0f);
                Flagpole(m, sx, top + 4.6f, sz, 1.4f, t.Oak);
                break;
            }
            default:
            {
                // A second, slimmer drum on the first, and a small lantern on that.
                float r2 = 2.5f, up = top + Draw(rng, 7.5f, 9), rim = r2 + 0.35f;
                int k = round ? m.Pick(16, 10, 8) : 8;
                m.Lathe(t.Face, t.Stone, 0, 0, k, m.Far ? [new(r2, top), new(r2, up - 0.6f), new(rim, up), new(0.05f, up)] : [new(r2, top), new(r2, up)], true, 0.5f);
                if (!m.Far)
                {
                    FrenchRingCorbels(m, 0, 0, r2, up, 0.35f, 0.8f, t.Dressed, k);
                    m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, k, [new(r2 - 0.03f, up), new(rim, up), new(rim, up + 0.8f), new(rim - 0.2f, up + 0.8f), new(rim - 0.2f, up + 0.12f), new(0.05f, up + 0.12f)], true, 0.5f);
                }
                for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, 0, 0, r2, k, i * QuarterTurn + 0.785f, top + 3.6f, 0.7f, 1.6f);
                FrenchLantern(m, t, 0, up + 0.12f, 0, 1.75f, 2.9f, 6.0f);
                FrenchCresset(m, 0, up + 0.12f, 0, 0.65f);
                Flagpole(m, side * 2.4f, top + 0.1f, -2.4f, 5.0f, t.Oak);
                break;
            }
        }
        m.Mesh.Footprint = new(r + batter, r + batter);
        return m.Mesh;
    }
}
