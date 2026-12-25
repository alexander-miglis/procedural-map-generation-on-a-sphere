// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Harbours and canals.
public static partial class Architecture
{
    /// <summary>From the face of a quay, at z = +half of this, back to the street behind it.</summary>
    public const float QuayWidth = 5;

    /// <summary>
    /// A stretch of quay along x, its face to the water at +z. y = 0 is the water: the pavement lies
    /// <paramref name="height"/> above it and the wall goes down to <paramref name="depth"/> below.
    /// Stretches laid end to end run on without a joint.
    /// </summary>
    public static KitMesh Quay(int seed, float length, float height = 1.7f, float depth = 4, int lod = Near)
    {
        length = Math.Max(1, length);
        var works = Works.Of(seed);
        var m = new Mason("quay", seed, lod) { Damp = false, Tidal = true };
        var rng = new Rng(seed);
        float half = length / 2, z1 = QuayWidth / 2, cope = 0.32f;
        uint tint = works.Tint, oak = Rgb(0.62f, 0.55f, 0.48f);

        void Face(in Facade f, float wide)
        {
            // Cut at the tide marks, where the colour changes.
            ReadOnlySpan<float> cuts = m.Far ? [-depth, 0.7f, height] : [-depth, 0.1f, 0.42f, 0.7f, height];
            for (int i = 0; i + 1 < cuts.Length; i++)
            {
                float a = Math.Min(cuts[i], height), b = Math.Min(cuts[i + 1], height);
                if (b - a > 1e-3f) m.Quad(KitMaterial.Ashlar, tint, f.At(-wide, a), f.At(wide, a), f.At(wide, b), f.At(-wide, b));
            }
        }
        for (int s = 0; s < 4; s++) Face(Facade.Around(s, -half, half, -z1, z1), s % 2 == 0 ? half : z1);
        float edge = m.Far ? z1 : z1 - 0.55f;
        m.Quad(KitMaterial.Cobble, White, new(-half, height, edge), new(half, height, edge), new(half, height, -z1), new(-half, height, -z1));
        if (!m.Far)
        {
            // The coping: long dressed slabs a hand's breadth proud of the wall.
            var f = new Facade(new(0, 0, z1), Vector3.UnitX);
            float top = height + 0.05f, o = 0.09f, low = height - cope;
            m.Quad(KitMaterial.Ashlar, works.Dressed, f.At(-half, low, o), f.At(half, low, o), f.At(half, top, o), f.At(-half, top, o));
            m.Quad(KitMaterial.Ashlar, works.Dressed, f.At(-half, top, o), f.At(half, top, o), f.At(half, top, -0.55f), f.At(-half, top, -0.55f), Vector3.UnitX);
            m.Quad(KitMaterial.Ashlar, works.Dressed, f.At(-half, low), f.At(half, low), f.At(half, low, o), f.At(-half, low, o));
            m.Quad(KitMaterial.Ashlar, works.Dressed, f.At(half, height, -0.55f), f.At(-half, height, -0.55f), f.At(-half, top, -0.55f), f.At(half, top, -0.55f));
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3[] end = [f.At(s * half, low), f.At(s * half, height), f.At(s * half, height, -0.55f), f.At(s * half, top, -0.55f), f.At(s * half, top, o), f.At(s * half, low, o)];
                // Two convex halves of an L.
                Vector3[] lip = [end[5], end[0], f.At(s * half, top), end[4]], step = [f.At(s * half, height), end[2], end[3], f.At(s * half, top)];
                if (s < 0) { Array.Reverse(lip); Array.Reverse(step); }
                m.Poly(KitMaterial.Ashlar, works.Dressed, lip);
                m.Poly(KitMaterial.Ashlar, works.Dressed, step);
            }
            int fenders = Math.Max(1, (int)MathF.Round(length / 3.5f));
            for (int i = 0; i < fenders; i++)
            {
                float x = -half + length * (i + 0.5f) / fenders;
                m.Block(KitMaterial.Timber, oak, x, -Math.Min(depth, 1.4f), z1 + 0.13f, 0.26f, Math.Min(depth, 1.4f) + height - cope - 0.03f, 0.26f, Sides.Bottom | Sides.Back);
            }
            int posts = Math.Max(1, (int)MathF.Round(length / 7));
            for (int i = 0; i < posts; i++)
            {
                float x = -half + length * (i + 0.5f) / posts + (fenders % 2 == posts % 2 ? 0.6f : 0);
                m.Lathe(KitMaterial.Timber, oak, x, z1 - 0.85f, m.Pick(8, 5, 0), [new(0.19f, height), new(0.17f, height + 0.62f), new(0.22f, height + 0.68f), new(0.21f, height + 0.8f), new(0.02f, height + 0.86f)]);
                if (!m.Near) continue;
                // A ring in the wall below it, and rope still made fast.
                m.Lathe(KitMaterial.Rope, White, x, z1 - 0.85f, 8, [new(0.19f, height + 0.28f), new(0.235f, height + 0.3f), new(0.235f, height + 0.46f), new(0.18f, height + 0.48f)]);
                using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(x, 0.95f, z1 + 0.02f)))
                    m.Lathe(KitMaterial.Iron, White, 0, 0, 8, [new(0.1f, 0), new(0.14f, 0), new(0.14f, 0.035f), new(0.1f, 0.035f), new(0.1f, 0)]);
            }
            m.Tidal = false;
            int goods = m.Near ? (int)(length / 6) : 0;
            for (int i = 0; i < goods; i++)
            {
                // Cargo waiting for a boat or a cart, clear of the ends.
                float x = Math.Clamp(-half + length * (i + (float)rng.Range(0.25, 0.75)) / goods, -half + 1, half - 1), z = Draw(rng, -1.6f, 0.4f);
                if (half < 1.2f) break;
                Cargo(m, rng, x, height, z, works.Timber);
            }
        }
        m.Mesh.Footprint = new(half, z1);
        return m.Mesh;
    }

    /// <summary>A small heap of goods: casks, crates or sacks.</summary>
    private static void Cargo(Mason m, Rng rng, float x, float y, float z, uint oak)
    {
        int kind = rng.NextInt(3);
        float turn = Draw(rng, 0, 1.5f);
        using var _ = m.At(x, y, z, turn);
        switch (kind)
        {
            case 0:
                Barrel(m, 0, 0, 0, 0.32f, 0.9f, oak);
                Barrel(m, 0.68f, 0, 0.12f, 0.32f, 0.9f, oak);
                break;
            case 1:
                m.Block(KitMaterial.Planks, White, 0, 0, 0, 0.9f, 0.75f, 0.8f);
                m.Block(KitMaterial.Planks, Rgb(0.9f, 0.82f, 0.7f), 0.85f, 0, 0.1f, 0.7f, 0.6f, 0.7f);
                using (m.At(0.1f, 0.75f, 0, 0.35f)) m.Block(KitMaterial.Planks, Rgb(0.95f, 0.9f, 0.82f), 0, 0, 0, 0.65f, 0.5f, 0.6f);
                break;
            default:
                for (int i = 0; i < 4; i++)
                    m.Lathe(KitMaterial.Canvas, Rgb(0.9f, 0.84f, 0.72f), i % 2 * 0.55f, i / 2 * 0.5f, 7, [new(0.22f, 0), new(0.3f, 0.2f), new(0.27f, 0.5f), new(0.09f, 0.66f), new(0.13f, 0.74f), new(0.01f, 0.72f)]);
                break;
        }
    }

    /// <summary>
    /// A timber jetty on piles, along z: the shore end is at -z, the head at +z. y = 0 is the water.
    /// </summary>
    public static KitMesh Jetty(int seed, float length, float width = 3, float height = 1.4f, float depth = 4, int lod = Near)
    {
        length = Math.Max(2, length);
        var rng = new Rng(seed);
        var m = new Mason("jetty", seed, lod) { Damp = false, Tidal = true };
        uint oak = Times(Choose(rng, [Rgb(0.92f, 0.90f, 0.88f), Rgb(0.80f, 0.70f, 0.60f)]), Draw(rng, 0.85f, 1));
        float hw = width / 2, hl = length / 2, deck = 0.09f;
        // Laid board by board near by, each a little out of line with the next.
        if (m.Near)
        {
            int boards = (int)MathF.Round(length / 0.42f);
            float step = length / boards;
            for (int i = 0; i < boards; i++)
            {
                float z0 = -hl + step * i + 0.012f, z1 = -hl + step * (i + 1) - 0.012f, a = (float)m.Trim.Range(-0.07, 0.03), b = (float)m.Trim.Range(-0.07, 0.03);
                m.Box(KitMaterial.Planks, Times(oak, (float)m.Trim.Range(0.86, 1)), new(-hw + a, height - deck, z0), new(hw - b, height + (float)m.Trim.Range(-0.012, 0.004), z1), Sides.None, Vector3.UnitX);
            }
        }
        else m.Box(KitMaterial.Planks, oak, new(-hw, height - deck, -hl), new(hw, height, hl), Sides.None, Vector3.UnitX);

        int bents = Math.Max(2, (int)MathF.Round(length / m.Pick(3, 3, 6)) + 1);
        for (int i = 0; i < bents; i++)
        {
            float z = -hl + 0.25f + (length - 0.5f) * i / (bents - 1);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                // Every other pile runs on up to tie a boat to.
                bool tall = i % 2 == (s > 0 ? 1 : 0) || i == bents - 1;
                float top = tall ? height + 0.75f : height - deck, x = s * (hw - 0.02f), r = 0.15f;
                if (m.Far) { m.Block(KitMaterial.Timber, Times(oak, 0.8f), x, -depth, z, 0.26f, depth + top, 0.26f); continue; }
                if (m.Near) m.Lathe(KitMaterial.Timber, Times(oak, 0.85f), x, z, 7, [new(r * 1.1f, -depth), new(r * 1.06f, 0.1f), new(r, 0.7f), new(r * 0.95f, top - 0.04f), new(0.02f, top)]);
                else m.Block(KitMaterial.Timber, Times(oak, 0.85f), x, -depth, z, 0.26f, depth + top, 0.26f);
            }
            if (m.Far) continue;
            m.Beam(KitMaterial.Timber, Times(oak, 0.8f), new(-hw - 0.15f, height - deck - 0.27f, z), new(hw + 0.15f, height - deck - 0.27f, z), 0.18f, 0.2f);
            if (!m.Near) continue;
            m.Beam(KitMaterial.Timber, Times(oak, 0.75f), new(-hw, -0.4f, z + 0.1f), new(hw, height - 0.45f, z + 0.1f), 0.12f, 0.12f);
            m.Beam(KitMaterial.Timber, Times(oak, 0.75f), new(hw, -0.4f, z - 0.1f), new(-hw, height - 0.45f, z - 0.1f), 0.12f, 0.12f);
        }
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, Times(oak, 0.8f), new(s * (hw - 0.32f), height - deck - 0.085f, -hl + 0.02f), new(s * (hw - 0.32f), height - deck - 0.085f, hl - 0.02f), 0.16f, 0.17f);
        // A lantern at the head, and a ladder down to the boats.
        float lx = hw - 0.02f, lz = hl - 0.25f, lamp = height + 2.5f;
        if (!m.Far)
        {
            m.Block(KitMaterial.Timber, oak, lx, height + 0.6f, lz, 0.12f, 2.1f, 0.12f);
            m.Beam(KitMaterial.Timber, oak, new(lx, lamp + 0.05f, lz - 0.02f), new(lx - 0.62f, lamp + 0.05f, lz - 0.02f), 0.07f, 0.07f);
            m.Block(KitMaterial.Glass, Rgb(1, 0.95f, 0.8f), lx - 0.5f, lamp - 0.36f, lz - 0.02f, 0.17f, 0.26f, 0.17f, Sides.None);
            m.Block(KitMaterial.Iron, White, lx - 0.5f, lamp - 0.1f, lz - 0.02f, 0.23f, 0.12f, 0.23f, Sides.None);
        }
        m.Anchor("torch", new(lx - 0.5f, lamp - 0.23f, lz), Vector3.UnitZ);
        if (m.Near && length > 6)
        {
            float z = hl - 1.6f, x = -hw - 0.1f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(x, -0.9f, z + s * 0.24f), new(x, height + 0.45f, z + s * 0.24f), 0.08f, 0.08f);
            for (float y = -0.6f; y < height - 0.1f; y += 0.32f) m.Beam(KitMaterial.Timber, oak, new(x, y, z - 0.24f), new(x, y, z + 0.24f), 0.05f, 0.05f, false);
        }
        m.Mesh.Footprint = new(hw + 0.15f, hl);
        return m.Mesh;
    }

    /// <summary>
    /// A treadwheel crane for a quay: a turning timber house on a stone drum, a wheel on either side that
    /// two men walk in, and a long jib reaching out over the water (+z). Stands on the pavement.
    /// </summary>
    public static KitMesh HarbourCrane(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("harbour crane", seed, lod);
        uint oak = Oak(rng), stone = Stone(rng), boards = Times(oak, 0.95f);
        bool slate = Chance(rng, 0.5f);
        float body = 2.3f, h = Draw(rng, 2.7f, 3.1f), reach = Draw(rng, 6.6f, 8), tip = Draw(rng, 8.4f, 9.6f), wheel = 1.95f;
        const float bw = 2.3f, bd = 3.4f;
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, m.Pick(16, 10, 6), [new(2.05f, 0), new(1.95f, 0.75f), new(0.03f, 0.8f)]);
        m.Lathe(KitMaterial.Timber, oak, 0, 0, m.Pick(10, 6, 4), [new(0.42f, 0.75f), new(0.38f, body)]);
        if (!m.Far)
            for (int i = 0; i < 4; i++)
                using (m.At(0, 0, 0, QuarterTurn * (i + 0.5f)))
                    m.Beam(KitMaterial.Timber, oak, new(0, 0.6f, 1.6f), new(0, body - 0.1f, 0.3f), 0.2f, 0.24f, false);
        // The house.
        m.Block(KitMaterial.Planks, oak, 0, body, 0, bw, 0.24f, bd, Sides.None, Vector3.UnitX);
        Shell(m, bw / 2 - 0.06f, bd / 2 - 0.06f, h, 1.15f, false, KitMaterial.Planks, boards, s => s == 0
            ? [new Opening(0, 0.35f, 1.1f, 1.9f, Head.Flat, Fill.Dark) { FrameTint = oak, Depth = 0.5f }]
            : s == 2 ? [new Opening(0, 0.25f, 0.85f, 1.9f, Head.Flat, Fill.Door) { FrameTint = oak }] : [], body + 0.2f);
        m.Roof(new RoofPlan(bw - 0.12f, -bd / 2 + 0.06f, bd / 2 - 0.06f, body + 0.2f + h, 1.15f)
        {
            Material = slate ? KitMaterial.Slate : KitMaterial.Planks, Tint = slate ? White : Rgb(0.75f, 0.68f, 0.6f), EdgeTint = oak, Eave = 0.25f, VergeFront = 0.45f, VergeBack = 0.3f, Thick = 0.08f, Along = 1, Up = 1,
            GableMaterial = KitMaterial.Planks, GableTint = boards
        });
        // The wheels, open drums on one axle.
        float axle = body + 1.55f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float w0 = s * (bw / 2 + 0.16f), wide = 0.95f;
            using var _ = m.Within(Matrix4x4.CreateRotationZ(-MathF.PI / 2) * Matrix4x4.CreateTranslation(Math.Min(w0, w0 + s * wide), axle, 0));
            int sides = m.Pick(20, 12, 8);
            if (m.Far) { m.Lathe(KitMaterial.Planks, Times(oak, 0.7f), 0, 0, sides, [new(0.02f, 0), new(wheel, 0), new(wheel, wide), new(0.02f, wide)]); continue; }
            m.Lathe(KitMaterial.Planks, oak, 0, 0, sides, [new(wheel, 0), new(wheel, wide), new(wheel - 0.16f, wide), new(wheel - 0.16f, 0), new(wheel, 0)]);
            foreach (float y in (ReadOnlySpan<float>)[0.07f, wide - 0.07f])
                for (int k = 0; k < m.Pick(4, 2, 0); k++)
                {
                    float a = MathF.PI * k / m.Pick(4, 2, 1);
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                    m.Beam(KitMaterial.Timber, Times(oak, 0.9f), -way * (wheel - 0.08f) + Vector3.UnitY * (y + k * 0.004f), way * (wheel - 0.08f) + Vector3.UnitY * (y + k * 0.004f), 0.13f, 0.1f, false);
                }
            m.Lathe(KitMaterial.Timber, oak, 0, 0, 8, [new(0.02f, -0.02f), new(0.17f, -0.02f), new(0.17f, wide + 0.12f), new(0.02f, wide + 0.12f)]);
        }
        // The jib: two spars that meet at the pulley, held back from the ridge.
        Vector3 head = new(0, tip, reach);
        float footY = body + h * 0.75f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Beam(KitMaterial.Timber, oak, new(s * 0.72f, footY, bd / 2 - 0.5f), head + new Vector3(s * 0.14f, 0, 0), m.Far ? 0.4f : 0.22f, 0.26f);
            if (m.Far) break;
            if (m.Near)
                m.Beam(KitMaterial.Timber, oak, new(s * 0.72f, body + 0.3f, bd / 2 - 0.02f), Vector3.Lerp(new(s * 0.72f, footY, bd / 2 - 0.5f), head, 0.5f), 0.15f, 0.15f, false);
        }
        if (!m.Far)
        {
            float ridge = body + 0.2f + h + 1.15f;
            for (int k = 1; k <= m.Pick(4, 0, 0); k++)
            {
                float t = k / 5f;
                Vector3 c = Vector3.Lerp(new(0, footY, bd / 2 - 0.5f), head, t);
                float half = 0.72f + (0.14f - 0.72f) * t;
                m.Beam(KitMaterial.Timber, oak, c - Vector3.UnitX * half, c + Vector3.UnitX * half, 0.12f, 0.12f, false);
            }
            m.Beam(KitMaterial.Rope, White, new(0, ridge + 0.1f, -bd / 2 + 0.6f), head + new Vector3(0, 0.12f, -0.1f), 0.06f, 0.06f, false);
            using (m.Within(Matrix4x4.CreateRotationZ(-MathF.PI / 2) * Matrix4x4.CreateTranslation(-0.09f, tip - 0.02f, reach + 0.1f)))
                m.Lathe(KitMaterial.Iron, White, 0, 0, m.Pick(10, 6, 0), [new(0.02f, 0), new(0.26f, 0), new(0.26f, 0.18f), new(0.02f, 0.18f)]);
            // The load on its way ashore.
            float z = reach + 0.36f, load = Draw(rng, 1.4f, 3.4f);
            m.Beam(KitMaterial.Rope, White, new(0, tip, z), new(0, load + 1.45f, z), 0.045f, 0.045f, false);
            m.Block(KitMaterial.Iron, White, 0, load + 1.3f, z, 0.1f, 0.2f, 0.1f, Sides.None);
            if (m.Near)
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        m.Beam(KitMaterial.Rope, White, new(0, load + 1.32f, z), new(sx * 0.45f, load + 0.8f, z + sz * 0.4f), 0.03f, 0.03f, false);
            m.Block(KitMaterial.Planks, Rgb(0.95f, 0.9f, 0.82f), 0, load, z, 0.95f, 0.8f, 0.85f, Sides.None);
        }
        else Draw(rng, 0, 1);
        m.Mesh.Footprint = new(bw / 2 + 1.25f, 2.05f);
        return m.Mesh;
    }

    /// <summary>
    /// A lighthouse: a tapering stone tower with a gallery and an open lantern, its fire at a "beacon"
    /// anchor, and the keeper's cottage against its foot.
    /// </summary>
    public static KitMesh Lighthouse(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("lighthouse", seed, lod);
        float r0 = Draw(rng, 3.2f, 3.9f), r1 = r0 * 0.62f, h = Draw(rng, 17, 25), side = Chance(rng, 0.5f) ? 1 : -1;
        uint stone = Stone(rng), oak = Oak(rng), tiles = Tiles(rng), paint = Paint(rng);
        bool limed = Chance(rng, 0.5f), cottage = Chance(rng, 0.75f);
        KitMaterial wall = limed ? KitMaterial.Plaster : KitMaterial.Ashlar;
        uint tint = limed ? White : stone;
        int sides = m.Pick(20, 12, 8);
        float R(float y) => r0 + (r1 - r0) * MathF.Pow(y / h, 0.8f);
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, sides, [new(r0 + 0.5f, 0), new(r0 + 0.4f, 1.1f), new(R(1.3f), 1.3f)]);
        var shaft = new List<Vector2>();
        int cuts = m.Pick(4, 3, 1);
        for (int i = 0; i <= cuts; i++) { float y = 1.25f + (h - 1.25f) * i / cuts; shaft.Add(new(R(y), y)); }
        m.Lathe(wall, tint, 0, 0, sides, shaft.ToArray());
        if (!m.Far)
            foreach (float t in (ReadOnlySpan<float>)[0.36f, 0.68f])
                m.Lathe(KitMaterial.Ashlar, stone, 0, 0, sides, [new(R(h * t) - 0.05f, h * t - 0.15f), new(R(h * t) + 0.12f, h * t - 0.1f), new(R(h * t) + 0.12f, h * t + 0.1f), new(R(h * t) - 0.05f, h * t + 0.15f)]);

        void Hole(float angle, float y, float w, float high, bool door)
        {
            Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
            float r = door ? r0 + 0.45f : R(y);
            var f = new Facade(way * (r * MathF.Cos(MathF.PI / sides) - 0.1f), new(way.Z, 0, -way.X));
            m.Anchor(door ? "door" : "window", way * (r + 0.2f) + Vector3.UnitY * (door ? 0 : y + high / 2), way);
            if (m.Far) return;
            float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.2f;
            m.Slab(f, KitMaterial.Ashlar, stone, -w / 2 - 0.2f, w / 2 + 0.2f, door ? 0 : y - 0.2f, y + high + 0.25f, proud, default, -0.7f);
            m.Quad(door ? KitMaterial.Planks : KitMaterial.Glass, door ? paint : White, f.At(-w / 2, y, proud + 0.015f), f.At(w / 2, y, proud + 0.015f), f.At(w / 2, y + high, proud + 0.015f), f.At(-w / 2, y + high, proud + 0.015f));
        }
        Hole(0, 0.02f, 1.1f, Door, true);
        for (int i = 0; i < 5; i++) Hole(i * 1.35f + 0.2f, h * (0.24f + 0.14f * i), 0.5f, 0.95f, false);

        // Gallery, parapet, lantern.
        float g = r1 + 0.75f, top = h;
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, sides, m.Far ? [new(r1 - 0.05f, top - 0.5f), new(g, top), new(g, top + 1.0f), new(0.05f, top + 1.0f)]
            : [new(r1 - 0.05f, top - 0.9f), new(g, top - 0.1f), new(g, top + 0.95f), new(g - 0.25f, top + 0.95f), new(g - 0.25f, top + 0.1f), new(0.05f, top + 0.12f)]);
        float lr = r1 * 0.78f, lh = 2.7f;
        int posts = 8;
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, posts, [new(lr, top + 0.1f), new(lr, top + 1.05f), new(lr - 0.25f, top + 1.05f), new(lr - 0.25f, top + 0.1f)], false);
        if (!m.Far)
            for (int i = 0; i < posts; i++)
            {
                float a = MathF.Tau * i / posts;
                m.Block(KitMaterial.Ashlar, stone, MathF.Sin(a) * (lr - 0.14f), top + 1.0f, MathF.Cos(a) * (lr - 0.14f), 0.24f, lh - 0.9f, 0.24f, Sides.Bottom | Sides.Top);
            }
        else m.Lathe(KitMaterial.Glass, Rgb(1, 0.9f, 0.7f), 0, 0, posts, [new(lr - 0.1f, top + 1.0f), new(lr - 0.1f, top + lh)], false);
        if (!m.Far)
        {
            m.Lathe(KitMaterial.Iron, White, 0, 0, 8, [new(0.12f, top + 0.12f), new(0.12f, top + 0.9f), new(0.55f, top + 1.35f), new(0.42f, top + 1.35f), new(0.05f, top + 1.05f)]);
            if (m.Near) m.Lathe(KitMaterial.Timber, Rgb(0.4f, 0.25f, 0.18f), 0, 0, 6, [new(0.4f, top + 1.2f), new(0.25f, top + 1.6f), new(0.03f, top + 1.75f)]);
        }
        m.Lathe(KitMaterial.Slate, White, 0, 0, posts, [new(0.05f, top + lh + 0.3f), new(lr + 0.4f, top + lh - 0.05f), new(lr + 0.4f, top + lh + 0.1f), new(0.05f, top + lh + 2.4f)], false);
        m.Anchor("beacon", new(0, top + 1.45f, 0), Vector3.UnitZ);
        Flagpole(m, 0, top + lh + 2.3f, 0, 1.6f, oak);

        float wide = 6.2f, deep = 4.8f, high = 2.5f, rise = deep / 2 * 1.05f, cx = side * (r0 + wide / 2 - 0.4f);
        if (cottage)
        {
            using var _ = m.At(cx, 0, 0);
            Shell(m, wide / 2, deep / 2, high, rise, true, KitMaterial.Plaster, White, s => s == 0
                ? [new Opening(-side * 0.6f, 0, 1.0f, Door, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak }, new Opening(side * 1.5f, 0.95f, 0.85f, 1.0f) { FrameTint = oak, Shutters = paint, Sill = true }]
                : s == (side > 0 ? 3 : 1) ? [] : [new Opening(0, 0.95f, 0.8f, 1.0f) { FrameTint = oak }]);
            using (m.At(0, 0, 0, QuarterTurn))
                m.Roof(new RoofPlan(deep, -wide / 2, wide / 2, high, rise) { Tint = tiles, EdgeTint = oak, Sag = 0.05f, VergeFront = side > 0 ? 0.25f : 0.04f, VergeBack = side > 0 ? 0.04f : 0.25f, GableTint = White });
            Chimney(m, side * wide * 0.32f, 0, high, high + rise + 0.7f, 0.6f, 0.6f, KitMaterial.Rubble, stone);
        }
        m.Mesh.Footprint = new(cottage ? r0 + wide : r0 + 0.5f, r0 + 0.5f);
        return m.Mesh;
    }

    /// <summary>
    /// A canal lock, along z. y = 0 is the lower water, at the +z end; the upper water stands
    /// <paramref name="rise"/> above it at the -z end. The renderer draws the water itself, inside
    /// <paramref name="width"/>. The path along both sides lies at <see cref="LockPath"/>.
    /// </summary>
    /// <param name="chamber">Length between the two pairs of gates.</param>
    /// <param name="depth">Of the water, at either level.</param>
    public static KitMesh CanalLock(int seed, float chamber = 22, float width = 5, float rise = 2.2f, float depth = 2, int lod = Near, float open = 0)
    {
        var works = Works.Of(seed);
        var m = new Mason("canal lock", seed, lod) { Damp = false, Tidal = true };
        uint oak = Rgb(0.60f, 0.53f, 0.47f), limed = Rgb(1, 1, 0.98f);
        float hw = width / 2, hc = chamber / 2, wing = 4.2f, thick = 1.9f, top = rise + LockPath(rise) - rise, end = hc + wing;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float a = s > 0 ? hw : -hw - thick, b = s > 0 ? hw + thick : -hw;
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, a, b, -end, end);
                float half = k % 2 == 0 ? thick / 2 : end;
                ReadOnlySpan<float> cuts = m.Far ? [-depth, 0.7f, top] : [-depth, 0.1f, 0.4f, 0.7f, top - 0.3f];
                for (int i = 0; i + 1 < cuts.Length; i++) m.Quad(KitMaterial.Ashlar, works.Tint, f.At(-half, cuts[i]), f.At(half, cuts[i]), f.At(half, cuts[i + 1]), f.At(-half, cuts[i + 1]));
            }
            if (m.Far) { m.Quad(KitMaterial.Ashlar, works.Dressed, new(a, top, end), new(b, top, end), new(b, top, -end), new(a, top, -end)); continue; }
            m.Box(KitMaterial.Ashlar, works.Dressed, new(a - 0.07f, top - 0.3f, -end - 0.07f), new(b + 0.07f, top, end + 0.07f), Sides.None, Vector3.UnitX);
            for (int i = 0; i < 3 && m.Near; i++)
                m.Lathe(KitMaterial.Timber, oak, s * (hw + 0.7f), (i - 1) * hc * 0.62f, 8, [new(0.16f, top), new(0.15f, top + 0.5f), new(0.19f, top + 0.56f), new(0.02f, top + 0.7f)]);
        }
        // The step in the bed under the upper gates.
        float bed = rise - depth;
        m.Box(KitMaterial.Ashlar, works.Tint, new(-hw, -depth, -end), new(hw, bed, -hc + 0.35f), Sides.Bottom | Sides.Left | Sides.Right);

        foreach (int gate in (ReadOnlySpan<int>)[-1, 1])
        {
            float z = gate * hc, low = gate < 0 ? bed : -depth, high = rise + 0.45f, lean = hw * 0.36f, leafLength = MathF.Sqrt(hw * hw + lean * lean);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                // Hung at the wall, meeting in a point against the higher water, and folded back along it to let a boat by.
                float turn = float.Lerp(MathF.Atan2(lean, hw), 1.52f, open) * s;
                using var _ = m.At(s * hw, 0, z, turn);
                float lower = s > 0 ? 0 : 0.012f, inner = -s * (leafLength - 0.01f), a = Math.Min(0, inner), b = Math.Max(0, inner);
                m.Box(KitMaterial.Planks, oak, new(a, low, -0.11f), new(b, high - lower, 0.11f), Sides.Bottom);
                float beam = high + 0.42f;
                float tail = s * 3.4f;
                m.Beam(KitMaterial.Timber, oak, new(inner * 0.96f, beam, 0), new(tail, beam + 0.06f, 0), 0.3f, 0.34f);
                if (m.Far) continue;
                // The end of the balance beam is limed, to be seen at night.
                m.Beam(KitMaterial.Plaster, limed, new(tail * 0.93f, beam + 0.055f, 0), new(tail * 1.004f, beam + 0.062f, 0), 0.32f, 0.36f);
                var f = new Facade(new(inner / 2, 0, 0.11f), Vector3.UnitX);
                float half = leafLength / 2 - 0.02f;
                foreach (float y in (ReadOnlySpan<float>)[low + 0.2f, (low + high) / 2, high - 0.12f]) m.Bar(f, Times(oak, 0.85f), 0.012f - half, y, half - 0.012f, y, 0.2f, 0.07f);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Bar(f, Times(oak, 0.85f), t * (half - 0.1f), low, t * (half - 0.1f), high, 0.2f, 0.085f, m.Near);
                    m.Block(KitMaterial.Timber, oak, inner / 2 + t * (half - 0.12f), high, 0, 0.2f, 0.3f, 0.2f, Sides.Bottom | Sides.Top);
                }
                // The paddle rod and its rack, wound up by a windlass.
                m.Block(KitMaterial.Iron, White, inner * 0.55f, high, 0.2f, 0.09f, 1.5f, 0.07f, Sides.Bottom);
                if (!m.Near) continue;
                m.Block(KitMaterial.Timber, oak, inner * 0.55f + 0.15f, high - 0.3f, 0.2f, 0.14f, 1.2f, 0.12f, Sides.None);
                // A footboard along the gate for whoever crosses.
                m.Box(KitMaterial.Planks, oak, new(Math.Min(inner * 0.98f, 0), high - 0.02f - lower, -0.62f), new(Math.Max(inner * 0.98f, 0), high + 0.04f - lower, -0.12f), Sides.None, Vector3.UnitX);
                m.Beam(KitMaterial.Timber, oak, new(inner * 0.97f, high + 1.0f, -0.6f), new(-s * 0.05f, high + 1.0f, -0.6f), 0.06f, 0.08f);
                foreach (float t in (ReadOnlySpan<float>)[0.05f, 0.5f, 0.95f]) m.Block(KitMaterial.Timber, oak, inner * t, high, -0.6f, 0.07f, 0.97f, 0.07f, Sides.Bottom);
            }
        }
        m.Mesh.Footprint = new(hw + thick, end);
        return m.Mesh;
    }

    /// <summary>Height of the towpath of a lock above its lower water.</summary>
    public static float LockPath(float rise) => rise + 0.7f;
}
