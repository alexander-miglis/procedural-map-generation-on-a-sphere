// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a town builds together: churches, halls, markets, wells.
public static partial class Architecture
{
    // ---- Parts shared by the churches -------------------------------------------------------------

    /// <summary>
    /// A stepped buttress against a wall: two stages, each with a sloping top.
    /// </summary>
    private static void Buttress(Mason m, in Facade f, float x, float height, float width, float reach, KitMaterial wall, uint tint, uint cap)
    {
        if (m.Far) return;
        float a = x - width / 2, b = x + width / 2, stage = m.Near ? height * 0.55f : height;
        void Stage(in Facade g, float low, float high, float r, float next)
        {
            float slope = (r - next) * 1.3f;
            m.Quad(wall, tint, g.At(a, low, r), g.At(b, low, r), g.At(b, high, r), g.At(a, high, r));
            m.Quad(KitMaterial.Ashlar, cap, g.At(a, high, r), g.At(b, high, r), g.At(b, high + slope, next), g.At(a, high + slope, next));
            m.Poly(wall, tint, [g.At(b, low, r), g.At(b, low), g.At(b, high + slope), g.At(b, high + slope, next), g.At(b, high, r)]);
            m.Poly(wall, tint, [g.At(a, low), g.At(a, low, r), g.At(a, high, r), g.At(a, high + slope, next), g.At(a, high + slope)]);
        }
        if (!m.Near)
        {
            Stage(f, 0, stage * 0.92f, reach, 0.01f);
            return;
        }
        Stage(f, 0, stage, reach, reach * 0.62f);
        Stage(f, stage + reach * 0.38f * 1.3f, height - reach * 0.8f, reach * 0.62f, 0.01f);
    }

    /// <summary>An iron cross on a gable or a spire, seen from the front.</summary>
    private static void Cross(Mason m, float x, float y, float z, float height)
    {
        if (!m.Near) return;
        uint gilt = Rgb(1, 0.95f, 0.85f);
        m.Beam(KitMaterial.Iron, gilt, new(x, y - 0.2f, z), new(x, y + height, z), height * 0.07f, height * 0.07f);
        m.Beam(KitMaterial.Iron, gilt, new(x - height * 0.28f, y + height * 0.66f, z), new(x + height * 0.28f, y + height * 0.66f, z), height * 0.055f, height * 0.055f);
    }

    private static Opening Lancet(float x, float y, float w, float h, uint stone, float frame = 0.16f) => new(x, y, w, h, Head.Pointed)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = frame, Depth = 0.28f, Uprights = w > 0.9f ? 1 : 0, Levels = h > 2.2f ? 2 : 1
    };

    /// <summary>The openings of a belfry: louvres, so that the bells are heard and the rain stays out.</summary>
    private static Opening Louvre(float x, float y, float w, float h, uint stone) => new(x, y, w, h, Head.Pointed, Fill.Boards)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.17f, Depth = 0.3f, Tint = Rgb(0.42f, 0.38f, 0.35f)
    };

    // ---- Churches ---------------------------------------------------------------------------------

    /// <summary>
    /// A parish church: a tower at the west end (+z) with the door in it, a nave with buttresses and
    /// pointed windows, a lower chancel to the east.
    /// </summary>
    public static KitMesh ParishChurch(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("parish church", seed, lod);
        float w = Draw(rng, 8, 10), length = Draw(rng, 15, 20), h = Draw(rng, 5.6f, 7), rise = w / 2 * Draw(rng, 1.15f, 1.4f);
        float t = Draw(rng, 5.0f, 6.0f), high = Draw(rng, 14, 18), cw = w * 0.68f, cl = Draw(rng, 6, 8), ch = h * 0.8f;
        int cap = rng.NextInt(3);
        KitMaterial wall = Chance(rng, 0.3f) ? KitMaterial.Ashlar : Chance(rng, 0.25f) ? KitMaterial.Plaster : KitMaterial.Rubble;
        uint stone = Stone(rng), tint = wall == KitMaterial.Plaster ? Rgb(1, 0.98f, 0.94f) : Stone(rng), paint = Paint(rng);
        bool slate = Chance(rng, 0.55f), porch = Chance(rng, 0.6f), apse = Chance(rng, 0.45f);
        KitMaterial roof = slate ? KitMaterial.Slate : KitMaterial.RoofTile;
        uint roofTint = slate ? White : Tiles(rng), oak = Oak(rng);
        float total = length + t + cl, z1 = total / 2 - t, z0 = z1 - length, east = z0 - cl;
        float hw = w / 2;
        var plan = new RoofPlan(w, z0, z1 + 0.3f, h, rise)
        {
            Material = roof, Tint = roofTint, EdgeTint = oak, Eave = 0.4f, VergeFront = 0, VergeBack = 0.06f, Along = 1, Up = 2, GableMaterial = wall, GableTint = tint
        };

        // Nave.
        int bays = (int)MathF.Round(length / 4.4f);
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            var holes = Row(bays, length, Lancet(0, 1.9f, 1.1f, h - 2.9f, stone));
            if (porch && s == 1) holes.RemoveAt(0);
            m.Wall(f, length, h, holes, wall, tint);
            for (int i = 0; i <= bays; i++)
                Buttress(m, f, length * (i / (float)bays - 0.5f) * 0.96f, h - 0.5f, 0.6f, 0.75f, wall, tint, stone);
        }
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
            m.Gable(Facade.Around(s, -hw, hw, z0, z1), w, h, rise, [], wall, tint);
        m.Roof(plan);

        // Chancel, with a flat end and a great window, or a rounded one.
        float crise = cw / 2 * (rise / hw);
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -cw / 2, cw / 2, east, z0);
            m.Wall(f, cl, ch, Row(2, cl, Lancet(0, 1.9f, 0.85f, ch - 2.7f, stone)), wall, tint);
        }
        var end = Facade.Around(2, -cw / 2, cw / 2, east, z0);
        m.Gable(end, cw, ch, crise, apse ? [] : [Lancet(0, 1.8f, 2.0f, ch - 0.9f, stone, 0.22f) with { Uprights = 2, Levels = 2 }], wall, tint);
        if (!apse)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, end, s * (cw / 2 - 0.35f), ch - 0.3f, 0.6f, 0.75f, wall, tint, stone);
        m.Roof(plan with { Span = cw, Back = east, Front = z0 + 0.3f, WallTop = ch, Rise = crise, VergeBack = 0.25f });
        if (apse)
        {
            float r = cw * 0.42f, top = ch * 0.86f;
            int sides = m.Pick(16, 10, 8);
            m.Lathe(wall, tint, 0, east, sides, [new(r, 0), new(r, top)]);
            m.Lathe(roof, roofTint, 0, east, sides, [new(r * 0.8f, top - 0.1f), new(r + 0.3f, top - 0.1f), new(r + 0.3f, top + 0.02f), new(0.05f, top + r * 1.05f)]);
            foreach (float a in (ReadOnlySpan<float>)[-0.8f, 0, 0.8f])
            {
                Vector3 way = new(MathF.Sin(a + MathF.PI), 0, MathF.Cos(a + MathF.PI));
                var f = new Facade(new Vector3(0, 0, east) + way * (r * MathF.Cos(MathF.PI / sides) - 0.02f), new(way.Z, 0, -way.X));
                float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.09f;
                if (!m.Far) m.Slab(f, KitMaterial.Ashlar, stone, -0.42f, 0.42f, 1.7f, top - 0.6f, proud, default, -0.2f);
                if (!m.Far) m.Quad(KitMaterial.Glass, White, f.At(-0.28f, 1.85f, proud + 0.012f), f.At(0.28f, 1.85f, proud + 0.012f), f.At(0.28f, top - 0.75f, proud + 0.012f), f.At(-0.28f, top - 0.75f, proud + 0.012f));
                m.Anchor("window", f.At(0, top / 2 + 0.5f, proud + 0.05f), f.Out);
            }
        }

        // Tower.
        float ht = t / 2, tz = z1 + ht;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -ht, ht, z1, z1 + t);
            var holes = new List<Opening>();
            if (s == 0)
            {
                holes.Add(new Opening(0, 0, 1.7f, 3.0f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.4f, Depth = 0.55f, Tint = paint, Landmark = true });
                holes.Add(Lancet(0, 5.0f, 1.3f, 3.0f, stone, 0.2f));
            }
            else if (s != 2) holes.Add(Lancet(0, 5.4f, 0.6f, 1.8f, stone));
            holes.Add(Louvre(-t * 0.19f, high - 3.7f, 0.95f, 2.6f, stone));
            holes.Add(Louvre(t * 0.19f, high - 3.7f, 0.95f, 2.6f, stone));
            m.Wall(f, t, high, holes, wall, tint);
            if (m.Far) continue;
            foreach (float y in (ReadOnlySpan<float>)[high * 0.42f + 1.6f, high - 4.3f])
            {
                float reach = ht + (s % 2 == 0 ? 0.1f : 0);
                m.Slab(f, KitMaterial.Ashlar, stone, -reach, reach, y, y + 0.18f, 0.1f);
            }
            if (s != 2)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, f, k * (ht - 0.36f), high * 0.62f, 0.7f, 0.85f, wall, tint, stone);
        }
        Step(m, 0, z1 + t, 3.0f, stone);
        using (m.At(0, high, tz))
        {
            float o = 0.2f, a = ht + o;
            if (cap == 0)
                // A saddleback or pyramid, straight on the walls.
                m.Hip(roof, roofTint, t, t, 0, t * 0.95f, 0.35f, 0.13f);
            else
            {
                m.Quad(KitMaterial.Ashlar, stone, new(-a, 0, -a), new(a, 0, -a), new(a, 0, a), new(-a, 0, a));
                m.Quad(KitMaterial.Slate, White, new(-a, 0.1f, a), new(a, 0.1f, a), new(a, 0.1f, -a), new(-a, 0.1f, -a));
                for (int s = 0; s < 4; s++)
                {
                    float run = a - (s % 2 == 0 ? 0 : 0.35f);
                    Battlement(m, Facade.Around(s, -a, a, -a, a), -run, run, 0, 0.35f, wall, tint, stone, 0.7f, 0.65f, trim: s % 2 == 0 ? 0 : 0.051f);
                }
                if (cap == 2)
                    m.Lathe(roof, roofTint, 0, 0, 8, [new(ht * 0.95f, 0), new(ht * 0.93f, 0.6f), new(0.04f, t * 2.1f)], false, 0.5f);
            }
        }
        float peak = high + (cap == 0 ? t * 0.95f : cap == 2 ? t * 2.1f : 1.3f);
        Cross(m, 0, cap == 1 ? h + rise + 0.2f : peak, cap == 1 ? z0 : tz, 1.5f);
        if (cap == 1) Flagpole(m, 0, high, tz, 4, oak);
        if (porch)
        {
            // The south porch, where contracts are sworn and beggars sit.
            using var _ = m.At(hw, 0, z1 - length / bays / 2, QuarterTurn);
            float pw = 2.9f, ph = 2.5f, deep = 2.6f, pr = 1.9f;
            m.Gable(new Facade(new(0, 0, deep), Vector3.UnitX), pw, ph, pr,
                [new Opening(0, 0, 1.5f, 2.55f, Head.Pointed, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.24f, Depth = 1.2f }], wall, tint);
            m.Wall(Facade.Around(1, -pw / 2, pw / 2, 0, deep), deep, ph, [], wall, tint);
            m.Wall(Facade.Around(3, -pw / 2, pw / 2, 0, deep), deep, ph, [], wall, tint);
            m.Roof(new RoofPlan(pw, -0.3f, deep, ph, pr) { Material = roof, Tint = roofTint, EdgeTint = oak, Eave = 0.25f, VergeFront = 0.22f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = wall, GableTint = tint });
        }
        m.Mesh.Footprint = new(hw + (porch ? 2.6f : 0.75f), total / 2 + (apse ? cw * 0.42f : 0.75f));
        return m.Mesh;
    }

    /// <summary>
    /// A chapel by the road or on a harbour rock: one small room, a bell in an arch on the gable.
    /// </summary>
    public static KitMesh Chapel(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("chapel", seed, lod);
        float w = Draw(rng, 5, 6.4f), length = Draw(rng, 7.5f, 11), h = Draw(rng, 3.4f, 4.2f), rise = w / 2 * Draw(rng, 1.2f, 1.45f);
        KitMaterial wall = Chance(rng, 0.45f) ? KitMaterial.Plaster : KitMaterial.Rubble;
        uint stone = Stone(rng), tint = wall == KitMaterial.Plaster ? Limewash(rng) : Stone(rng), paint = Paint(rng), oak = Oak(rng);
        bool slate = Chance(rng, 0.6f);
        float hw = w / 2, hl = length / 2;
        Shell(m, hw, hl, h, rise, false, wall, tint, s => s switch
        {
            0 =>
            [
                new Opening(0, 0, 1.25f, 2.35f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.26f, Depth = 0.35f, Tint = paint, Landmark = true },
                new Opening(0, h + 0.35f, 1.1f, 1.1f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.17f, Uprights = 1, Levels = 1 }
            ],
            2 => [Lancet(0, 1.4f, 1.2f, h - 0.6f, stone, 0.2f)],
            _ => Row(3, length, Lancet(0, 1.35f, 0.7f, h - 2.0f, stone))
        });
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
            foreach (float t in (ReadOnlySpan<float>)[-0.47f, -0.165f, 0.165f, 0.47f])
                Buttress(m, Facade.Around(s, -hw, hw, -hl, hl), Math.Clamp(t * length, 0.37f - hl, hl - 0.37f), h - 0.4f, 0.5f, 0.6f, wall, tint, stone);
        m.Roof(new RoofPlan(w, -hl, hl - 0.4f, h, rise)
        {
            Material = slate ? KitMaterial.Slate : KitMaterial.RoofTile, Tint = slate ? White : Tiles(rng), EdgeTint = oak, Eave = 0.3f, VergeFront = 0.05f, VergeBack = 0.22f, Along = 1, GableMaterial = wall, GableTint = tint
        });
        // The front gable stands up as a parapet and carries the bell.
        float top = h + rise, slope = rise / hw, lift = 0.42f;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 a = new(s * hw, h, hl), b = new(0, top, hl), up = new(0, lift, 0), back = new(0, 0, -0.4f);
            void Face(KitMaterial mat, uint shade, Vector3 p, Vector3 q, Vector3 r, Vector3 u) { if (s > 0) m.Quad(mat, shade, p, q, r, u); else m.Quad(mat, shade, u, r, q, p); }
            Face(wall, tint, a, a + up, b + up, b);
            Face(wall, tint, b + back, b + up + back, a + up + back, a + back);
            Face(KitMaterial.Ashlar, stone, a + up, a + up + back, b + up + back, b + up);
            Face(wall, tint, a, a + back, a + back + up, a + up);
        }
        float by = top + 0.05f, bw = 1.25f, bh = 1.7f, sunk = bw / 2 * slope;
        var belfry = new Facade(new(0, by, hl - 0.03f), Vector3.UnitX);
        if (!m.Far)
        {
            var arch = new Opening(0, 0.45f, 0.62f, 0.95f, Head.Round, Fill.Open) { Frame = 0, Depth = 0.5f };
            m.Block(KitMaterial.Ashlar, stone, 0, by - sunk, hl - 0.28f, bw, sunk, 0.5f, Sides.Bottom | Sides.Top);
            m.Wall(belfry, bw, bh, [arch], KitMaterial.Ashlar, stone, false);
            m.Wall(new Facade(new(0, by, hl - 0.53f), -Vector3.UnitX), bw, bh, [arch with { Depth = 0 }], KitMaterial.Ashlar, stone, false);
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -bw / 2, bw / 2, hl - 0.53f, hl - 0.03f, by), 0.5f, bh, [], KitMaterial.Ashlar, stone, false);
            using (m.At(0, by + bh, hl - 0.28f, QuarterTurn)) m.Taper(KitMaterial.Ashlar, stone, 0, 0, 0, 0.62f, bw + 0.16f, 0.62f * 0.05f, bw + 0.16f, 0.42f, true, true);
            if (m.Near) m.Lathe(KitMaterial.Iron, Rgb(1, 0.85f, 0.5f), 0, hl - 0.28f, 8, [new(0.02f, by + 0.72f), new(0.2f, by + 0.72f), new(0.13f, by + 0.95f), new(0.09f, by + 1.12f), new(0.01f, by + 1.18f)]);
        }
        else m.Block(KitMaterial.Ashlar, stone, 0, by - sunk, hl - 0.28f, bw, bh + sunk, 0.5f);
        Cross(m, 0, by + bh + 0.4f, hl - 0.28f, 0.8f);
        m.Mesh.Footprint = new(hw + 0.6f, hl);
        return m.Mesh;
    }

    /// <summary>
    /// A cathedral for a capital, seventy metres long: twin west towers with a rose window between
    /// them, a high nave over lower aisles, flying buttresses, transepts and a rounded choir.
    /// The west front faces +z.
    /// </summary>
    public static KitMesh Cathedral(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("cathedral", seed, lod);
        float nw = Draw(rng, 11, 13), aw = Draw(rng, 5.2f, 6.2f), high = Draw(rng, 20, 25), low = high * 0.42f;
        int bays = 6 + rng.NextInt(2), choir = 3;
        float bay = Draw(rng, 5.4f, 6.2f), tw = aw + 2.4f, tall = high * Draw(rng, 1.65f, 1.95f), rise = nw / 2 * Draw(rng, 1.25f, 1.5f);
        bool spires = Chance(rng, 0.6f), crossing = Chance(rng, 0.6f);
        uint stone = Stone(rng), dressed = Times(Mix(stone, White, 0.6f), 0.98f), roofTint = Chance(rng, 0.7f) ? White : Rgb(0.62f, 0.80f, 0.72f), oak = Oak(rng);
        const KitMaterial wall = KitMaterial.Ashlar, lead = KitMaterial.Slate;
        float hn = nw / 2, ha = hn + aw, transept = nw * 0.95f, reach = ha + 5;
        float length = tw + bays * bay + transept + choir * bay + ha * 0.8f;
        float zFront = length / 2, zNave = zFront - tw, zCross = zNave - bays * bay, zChoir = zCross - transept, zEnd = zChoir - choir * bay;

        Opening Great(float x, float y, float w, float h) => new(x, y, w, h, Head.Pointed)
        {
            FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.28f, Depth = 0.6f, Uprights = 2, Levels = 3
        };

        void Hall(float z0, float z1, int count)
        {
            float run = z1 - z0, step = run / count;
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                int side = s == 1 ? 1 : -1;
                // The aisle, and above its roof the clerestory of the nave.
                Facade outer = Facade.Around(s, -ha, ha, z0, z1);
                m.Wall(outer, run, low, Row(count, run, Great(0, 2.2f, 2.3f, low - 3.2f)), wall, stone);
                Facade upper = Facade.Around(s, -hn, hn, z0, z1, low);
                m.Wall(upper, run, high - low, Row(count, run, Great(0, aw * 0.55f + 0.9f, 2.7f, high - low - aw * 0.55f - 2.2f)), wall, stone);
                float top = low + aw * 0.55f, t = 0.16f;
                Vector3 a = new(side * (ha + 0.35f), low - 0.18f, 0), b = new(side * hn, top, 0), up = new(0, t, 0);
                Vector3 Z(Vector3 v, float z) => v with { Z = z };
                void Lay(KitMaterial mat, uint tint, Vector3 p, Vector3 q, Vector3 r, Vector3 u, Vector3 grain) { if (side > 0) m.Quad(mat, tint, p, q, r, u, grain); else m.Quad(mat, tint, u, r, q, p, grain); }
                Lay(lead, roofTint, Z(a + up, z1), Z(a + up, z0), Z(b + up, z0), Z(b + up, z1), b - a);
                Lay(KitMaterial.Ashlar, dressed, Z(a - up * 1.5f, z1), Z(a - up * 1.5f, z0), Z(a + up, z0), Z(a + up, z1), default);
                Lay(KitMaterial.Ashlar, dressed, Z(a - up * 1.5f, z0), Z(a - up * 1.5f, z1), Z(new Vector3(side * ha, low - 0.42f, 0), z1), Z(new Vector3(side * ha, low - 0.42f, 0), z0), default);
                if (z0 == zEnd)
                {
                    // Where the aisle stops against the round of the choir.
                    Vector3[] stop = [new(side * hn, low * 0.7f, z0), new(side * ha, low * 0.7f, z0), new(side * ha, low + t, z0), new(side * hn, top + t, z0)];
                    if (side > 0) Array.Reverse(stop);
                    m.Poly(wall, stone, stop);
                }
                if (!m.Far) m.Slab(upper, KitMaterial.Ashlar, dressed, -run / 2, run / 2, high - low - 0.55f, high - low - 0.2f, 0.22f);

                for (int i = 0; i <= count; i++)
                {
                    float z = z0 + step * i;
                    if (m.Far) { if (i % 2 == 0) m.Block(wall, dressed, side * (ha + 0.8f), 0, z, 1.6f, low * 1.45f, 1.0f); continue; }
                    // The pier that takes the thrust, its pinnacle for weight, and the flyer.
                    float px = side * (ha + 0.85f), pier = low * 1.5f;
                    using (m.At(px, 0, z))
                    {
                        m.Block(wall, stone, 0, 0, 0, 1.9f, low * 0.95f, 1.15f);
                        m.Block(wall, stone, 0, low * 0.95f, 0, 1.35f, pier - low * 0.95f, 0.95f);
                        m.Lathe(KitMaterial.Ashlar, dressed, 0, 0, 4, [new(0.72f, pier), new(0.70f, pier + 0.5f), new(0.03f, pier + 3.0f)], false, 0.5f);
                    }
                    Vector3 from = new(px - side * 0.4f, pier - 1.6f, z), to = new(side * (hn - 0.05f), high - 3.0f, z);
                    m.Beam(KitMaterial.Ashlar, dressed, from, to, 0.55f, 0.75f, false);
                    if (!m.Near) continue;
                    // The arch under it, in three straight pieces.
                    Vector3 lean = new(from.X, pier - 4.4f, z), knee = Vector3.Lerp(from, to, 0.35f) - new Vector3(0, 0.95f, 0), crown = Vector3.Lerp(from, to, 0.72f) - new Vector3(0, 0.55f, 0);
                    m.Beam(KitMaterial.Ashlar, stone, lean, knee, 0.42f, 0.6f, false);
                    m.Beam(KitMaterial.Ashlar, stone, knee, crown, 0.40f, 0.6f, false);
                    m.Beam(KitMaterial.Ashlar, stone, crown, to - new Vector3(0, 0.5f, 0), 0.38f, 0.6f, false);
                }
            }
        }
        Hall(zCross, zNave, bays);
        Hall(zEnd, zChoir, choir);

        // It runs on between the towers, up to the back of the west gable.
        var main = new RoofPlan(nw, zEnd, zFront - 1.8f, high, rise)
        {
            Material = lead, Tint = roofTint, Eave = 0.45f, VergeFront = 0, VergeBack = 0.05f, Thick = 0.2f, Along = 1, Up = 2, GableMaterial = wall, GableTint = stone, EdgeTint = White
        };
        m.Roof(main);
        // Transepts, with a gable and a window as tall as the nave's.
        using (m.At(0, 0, (zCross + zChoir) / 2, QuarterTurn))
        {
            float ht = transept / 2, tr = ht * (rise / hn);
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -ht, ht, -reach, reach);
                m.Gable(f, transept, high, tr,
                [
                    new Opening(0, 0, 2.4f, 4.4f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.6f, Depth = 0.9f, Tint = oak, Landmark = true },
                    Great(0, 6.2f, 5.2f, high - 8.2f) with { Uprights = 3, Landmark = true, Frame = 0.4f },
                    new Opening(0, high + 0.6f, 1.8f, 1.8f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.25f, Depth = 0.4f }
                ], wall, stone);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    Buttress(m, f, k * (ht - 0.6f), high * 0.95f, 1.2f, 1.5f, wall, stone, dressed);
                    if (!m.Far) using (m.At(0, 0, s == 0 ? reach : -reach)) m.Lathe(KitMaterial.Ashlar, dressed, k * (ht - 0.6f), s == 0 ? -0.6f : 0.6f, 4, [new(0.95f, high), new(0.9f, high + 1.6f), new(0.03f, high + 5.4f)], false, 0.5f);
                }
            }
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
                m.Wall(Facade.Around(s, -ht, ht, -reach, reach), 2 * reach, high, [Great(-reach + 2.6f, low * 0.9f, 2.4f, high * 0.45f), Great(reach - 2.6f, low * 0.9f, 2.4f, high * 0.45f)], wall, stone);
            m.Roof(main with { Span = transept, Back = -reach, Front = reach, WallTop = high - 0.03f, Rise = tr, VergeFront = 0.25f, VergeBack = 0.25f });
        }
        // The choir ends in a half-round with a ring of chapels below it. The full round is drawn; the
        // other half is inside the building.
        {
            int sides = m.Pick(20, 12, 8);
            float r = hn, ring = ha, top = low * 0.95f;
            m.Lathe(wall, stone, 0, zEnd, sides, [new(r, low * 0.8f), new(r, high)], false);
            m.Lathe(lead, roofTint, 0, zEnd, sides, [new(r * 0.9f, high - 0.1f), new(r + 0.45f, high - 0.1f), new(r + 0.45f, high + 0.12f), new(0.05f, high + rise * 0.98f)]);
            m.Lathe(wall, stone, 0, zEnd, sides, [new(ring, 0), new(ring, top)], false);
            m.Lathe(lead, roofTint, 0, zEnd, sides, [new(ring - 0.2f, top - 0.1f), new(ring + 0.35f, top - 0.1f), new(ring + 0.35f, top + 0.08f), new(r - 0.1f, top + aw * 0.5f)]);
            // The windows of the near model, whatever is drawn of them.
            for (int i = 0; i < 20; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / 20;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                if (way.Z > -0.05f) continue;
                m.Anchor("window", new Vector3(0, top / 2 + 0.5f, zEnd) + way * (ring + 0.1f), way);
                m.Anchor("window", new Vector3(0, (high + top + aw * 0.5f) / 2, zEnd) + way * (r + 0.1f), way);
            }
            for (int i = 0; i < sides; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / sides;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                if (way.Z > -0.05f) continue;
                float flat = MathF.Cos(MathF.PI / sides);
                foreach (var (radius, y, w, h) in (ReadOnlySpan<(float, float, float, float)>)[(ring, 2.2f, 1.7f, top - 3.4f), (r, top + aw * 0.5f + 0.6f, 1.25f, high - top - aw * 0.5f - 2f)])
                {
                    var f = new Facade(new Vector3(0, 0, zEnd) + way * (radius * flat), new(way.Z, 0, -way.X));
                    var o = Great(0, y, w, h);
                    if (m.Far || m.Middle && i % 2 == 1) continue;
                    // A blind opening: the frame stands on the wall and the glass lies on it.
                    Vector2[] edge = o.Outline(m.Pick(4, 2, 1));
                    var pane = new Vector3[edge.Length];
                    for (int k = 0; k < edge.Length; k++) pane[k] = f.At(edge[k], 0.05f);
                    m.Poly(KitMaterial.Glass, White, pane);
                    if (!m.Near) continue;
                    m.Slab(f, KitMaterial.Ashlar, dressed, -w / 2 - 0.3f, -w / 2, y - 0.3f, o.Spring + 0.5f, 0.2f);
                    m.Slab(f, KitMaterial.Ashlar, dressed, w / 2, w / 2 + 0.3f, y - 0.3f, o.Spring + 0.5f, 0.2f);
                    m.Bar(f, dressed, 0, y, 0, y + h - 0.1f, 0.12f, 0.12f, false, KitMaterial.Ashlar);
                }
                if (m.Near || m.Middle && i % 2 == 0)
                {
                    float b = MathF.Tau * i / sides;
                    Vector3 out2 = new(MathF.Sin(b), 0, MathF.Cos(b));
                    var f = new Facade(new Vector3(0, 0, zEnd) + out2 * (ring - 0.1f), new(out2.Z, 0, -out2.X));
                    Buttress(m, f, 0, top + 0.4f, 0.9f, 1.4f, wall, stone, dressed);
                }
            }
        }

        // The west front.
        float face = zFront - 0.6f;
        {
            var f = new Facade(new(0, 0, face), Vector3.UnitX);
            float rose = nw * 0.62f, ry = high * 0.50f;
            var portal = new Opening(0, 0, 4.0f, 7.2f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.7f, Depth = 1.6f, Tint = oak, Landmark = true };
            m.Gable(f, nw, high, rise,
            [
                portal,
                new Opening(0, ry, rose, rose, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.55f, Depth = 0.7f, Uprights = 0, Levels = 0, Landmark = true },
                new Opening(0, high + 0.5f, 2.0f, 2.0f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.3f, Depth = 0.5f }
            ], wall, stone);
            // The far model stands its west wall and roof in one plane; keep the wall in front.
            m.Wall(new Facade(new(0, 0, face - 1.6f), -Vector3.UnitX), [new(-hn, high - 1), new(hn, high - 1), new(hn, high), new(0, high + rise), new(-hn, high)], [], wall, stone, false);
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 a = new(s * hn, high, face), b = new(0, high + rise, face), back = new(0, 0, -1.6f);
                Vector3[] cope = [a, a + back, b + back, b];
                if (s < 0) Array.Reverse(cope);
                m.Poly(KitMaterial.Ashlar, dressed, cope);
            }
            if (m.Near)
            {
                // Tracery: spokes from a small eye to a ring of petals.
                float cy = ry + rose / 2;
                for (int i = 0; i < 12; i++)
                {
                    float a = MathF.Tau * i / 12, a1 = MathF.Tau * (i + 1) / 12, r0 = rose * 0.09f, r1 = rose * 0.495f, r2 = rose * 0.33f;
                    var g = new Facade(new(0, 0, face - 0.62f), Vector3.UnitX);
                    m.Bar(g, dressed, MathF.Cos(a) * r0, cy + MathF.Sin(a) * r0, MathF.Cos(a) * r1, cy + MathF.Sin(a) * r1, 0.13f, 0.2f, false, KitMaterial.Ashlar);
                    m.Bar(g, dressed, MathF.Cos(a) * r2, cy + MathF.Sin(a) * r2, MathF.Cos(a1) * r2, cy + MathF.Sin(a1) * r2, 0.12f, 0.17f, false, KitMaterial.Ashlar);
                    m.Bar(g, dressed, MathF.Cos(a) * r0, cy + MathF.Sin(a) * r0, MathF.Cos(a1) * r0, cy + MathF.Sin(a1) * r0, 0.16f, 0.23f, false, KitMaterial.Ashlar);
                }
                // A gallery of niches under the rose.
                for (int i = 0; i < 9; i++)
                {
                    float x = (nw - 1.2f) * ((i + 0.5f) / 9 - 0.5f);
                    m.Slab(f, KitMaterial.Ashlar, dressed, x - 0.13f, x + 0.13f, 8.35f, ry - 0.75f, 0.22f);
                }
                m.Slab(f, KitMaterial.Ashlar, dressed, -hn, hn, 8.0f, 8.35f, 0.32f);
                m.Slab(f, KitMaterial.Ashlar, dressed, -hn, hn, ry - 0.75f, ry - 0.55f, 0.3f);
            }
            if (!m.Far)
            {
                // A steep canopy over the portal.
                m.Bar(f, dressed, -3.1f, 6.0f, 0, 9.6f, 0.4f, 0.5f, true, KitMaterial.Ashlar);
                m.Bar(f, dressed, 3.1f, 6.0f, 0, 9.6f, 0.4f, 0.46f, true, KitMaterial.Ashlar);
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float cx = s * (hn + tw / 2 - 0.3f), h2 = tw / 2;
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, cx - h2, cx + h2, zFront - tw, zFront);
                var holes = new List<Opening>();
                if (k == 0) holes.Add(new Opening(0, 0, 2.3f, 4.8f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.55f, Depth = 1.1f, Tint = oak, Landmark = true });
                bool outer = k == 0 || k == (s > 0 ? 1 : 3);
                if (outer) holes.Add(Great(0, 7.6f, 2.2f, high * 0.32f));
                if (outer) holes.Add(Great(0, 9.2f + high * 0.32f, 2.2f, high * 0.26f));
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    holes.Add(Louvre(t * tw * 0.21f, high + 2.4f, 1.6f, tall - high - 4.6f, dressed) with { Frame = 0.25f, Depth = 0.5f, Landmark = k == 0 });
                m.Wall(f, tw, tall, holes, wall, stone);
                if (!m.Far)
                {
                    foreach (float y in (ReadOnlySpan<float>)[6.6f, 8.4f + high * 0.32f, high + 1.2f, tall - 1.2f])
                        m.Slab(f, KitMaterial.Ashlar, dressed, -h2 - (k % 2 == 0 ? 0.18f : 0), h2 + (k % 2 == 0 ? 0.18f : 0), y, y + 0.3f, 0.18f);
                    if (outer)
                        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, f, t * (h2 - 0.63f), high * 1.12f, 1.2f, 1.3f, wall, stone, dressed);
                }
                float o = 0.25f, run = h2 + o - (k % 2 == 0 ? 0 : 0.4f);
                Battlement(m, Facade.Around(k, cx - h2 - o, cx + h2 + o, zFront - tw - o, zFront + o), -run, run, tall, 0.4f, wall, stone, dressed, 1.0f, 0.7f, trim: k % 2 == 0 ? 0 : 0.051f);
            }
            using (m.At(cx, tall, zFront - h2))
            {
                float a = h2 + 0.25f;
                m.Quad(KitMaterial.Ashlar, dressed, new(-a, 0, -a), new(a, 0, -a), new(a, 0, a), new(-a, 0, a));
                m.Quad(lead, roofTint, new(-a, 0.1f, a), new(a, 0.1f, a), new(a, 0.1f, -a), new(-a, 0.1f, -a));
                if (spires) m.Lathe(lead, roofTint, 0, 0, 8, [new(h2 * 0.9f, 0.05f), new(h2 * 0.88f, 1.4f), new(0.05f, tw * 2.7f)], false, 0.5f);
                foreach (int px in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int pz in (ReadOnlySpan<int>)[-1, 1])
                        if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, px * (h2 - 0.25f), pz * (h2 - 0.25f), 4, [new(0.62f, 0), new(0.6f, 2.2f), new(0.03f, 5.2f)], false, 0.5f);
                if (spires) Cross(m, 0, tw * 2.7f, 0, 2.4f);
                else m.Anchor("flag", new(0, 5, 0), Vector3.UnitY);
            }
        }
        // Over the crossing: a square lantern tower, or only a needle on the ridge.
        using (m.At(0, 0, (zCross + zChoir) / 2))
        {
            if (crossing)
            {
                float a = hn * 0.92f, top = high + rise + 9;
                for (int k = 0; k < 4; k++)
                {
                    Facade f = Facade.Around(k, -a, a, -a, a, high - 1);
                    m.Wall(f, 2 * a, top - high + 1, [Great(-a * 0.42f, rise + 2.4f, 1.9f, 5.8f), Great(a * 0.42f, rise + 2.4f, 1.9f, 5.8f)], wall, stone);
                    if (!m.Far) m.Slab(f, KitMaterial.Ashlar, dressed, -a - (k % 2 == 0 ? 0.2f : 0), a + (k % 2 == 0 ? 0.2f : 0), rise + 1.5f, rise + 1.8f, 0.2f);
                }
                m.Hip(lead, roofTint, 2 * a, 2 * a, top, a * 2.4f, 0.4f, 0.2f);
                Cross(m, 0, top + a * 2.4f, 0, 2.6f);
            }
            else
            {
                float r = nw * 0.11f, y = high + rise - 0.8f;
                m.Lathe(lead, roofTint, 0, 0, 8, [new(r, y), new(r, y + 4), new(r * 1.35f, y + 3.9f), new(r * 1.35f, y + 4.1f), new(0.03f, y + 18)], false, 0.5f);
                Cross(m, 0, y + 18, 0, 1.8f);
            }
        }
        Cross(m, 0, high + rise + 0.1f, face - 0.4f, 1.8f);
        m.Mesh.Footprint = new(reach + 1.5f, length / 2);
        return m.Mesh;
    }

    // ---- Halls and markets ------------------------------------------------------------------------

    /// <summary>
    /// A market hall: an open arcade at street level where the stalls stand in the dry, and a
    /// timber-framed council chamber above it.
    /// </summary>
    public static KitMesh MarketHall(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("market hall", seed, lod);
        int nx = 4 + rng.NextInt(2), nz = 2;
        float bay = Draw(rng, 2.9f, 3.3f), w = nx * bay, d = nz * bay * 1.15f, ground = 3.5f, h = 2.9f, reach = 0.4f;
        bool columns = Chance(rng, 0.5f), slate = Chance(rng, 0.4f);
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), tiles = Tiles(rng);
        int style = rng.NextInt(4);
        float hw = w / 2, hd = d / 2;
        for (int i = 0; i <= nx; i++)
            for (int k = 0; k <= nz; k++)
            {
                if (m.Far && (i % 2 == 1 || k == 1)) continue;
                float x = -hw + 0.25f + (w - 0.5f) * i / nx, z = -hd + 0.25f + (d - 0.5f) * k / nz;
                if (m.Far)
                {
                    m.Block(columns ? KitMaterial.Ashlar : KitMaterial.Timber, columns ? stone : oak, x, 0, z, 0.4f, ground + 0.02f, 0.4f, Sides.Bottom | Sides.Top);
                    continue;
                }
                if (columns)
                {
                    m.Block(KitMaterial.Ashlar, stone, x, 0, z, 0.62f, 0.4f, 0.62f);
                    m.Lathe(KitMaterial.Ashlar, stone, x, z, m.Pick(10, 6, 4), [new(0.24f, 0.4f), new(0.21f, ground - 0.55f)]);
                    m.Block(KitMaterial.Ashlar, stone, x, ground - 0.6f, z, 0.58f, 0.3f, 0.58f, Sides.None);
                }
                else
                {
                    m.Block(KitMaterial.Ashlar, stone, x, 0, z, 0.5f, 0.35f, 0.5f);
                    m.Block(KitMaterial.Timber, oak, x, 0.35f, z, 0.3f, ground - 0.4f, 0.3f, Sides.Bottom | Sides.Top);
                }
                if (!m.Near) continue;
                // Knee braces, or the springing of little arches, on both axes.
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    if (i + t >= 0 && i + t <= nx) m.Beam(KitMaterial.Timber, oak, new(x, ground - 1.15f, z + t * 0.003f), new(x + t * 0.95f, ground - 0.25f, z + t * 0.003f), 0.16f, 0.16f, false);
                    if (k + t >= 0 && k + t <= nz) m.Beam(KitMaterial.Timber, oak, new(x + t * 0.003f, ground - 1.15f, z), new(x + t * 0.003f, ground - 0.25f, z + t * 0.95f), 0.16f, 0.16f, false);
                }
            }
        if (!m.Far)
        {
            for (int k = 0; k <= nz; k++)
                m.Block(KitMaterial.Timber, oak, 0, ground - 0.3f, -hd + 0.25f + (d - 0.5f) * k / nz, w, 0.301f, 0.28f, Sides.Top, Vector3.UnitX);
            for (int i = 0; i <= nx; i++)
                m.Block(KitMaterial.Timber, oak, -hw + 0.25f + (w - 0.5f) * i / nx, ground - 0.26f, 0, 0.24f, 0.26f, d + 2 * reach - 0.1f, Sides.Top, Vector3.UnitZ);
        }
        float x1 = hw + reach, z1 = hd + reach, rise = z1 * Draw(rng, 1.1f, 1.25f);
        m.Quad(KitMaterial.Planks, Times(oak, 0.75f), new(-x1, ground, -z1), new(x1, ground, -z1), new(x1, ground, z1), new(-x1, ground, z1), Vector3.UnitX);
        var glass = new Opening(0, 0.95f, 1.35f, 1.4f) { FrameTint = oak, Uprights = 2, Levels = 1 };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -x1, x1, -z1, z1, ground);
            float wide = 2 * (s % 2 == 0 ? x1 : z1);
            int bays = s % 2 == 0 ? nx : 3;
            List<Opening> holes = Row(bays, wide, glass);
            if (s % 2 == 1)
            {
                holes = [holes[1]];
                holes.Add(new Opening(0, h + 0.5f, 0.8f, 1.1f) { FrameTint = oak });
                m.Gable(f, wide, h, rise, holes, KitMaterial.Plaster, m.Far ? Distant(lime, oak) : lime);
                GableFraming(m, f, wide, h, rise, oak);
            }
            else m.Wall(f, wide, h, holes, KitMaterial.Plaster, m.Far ? Distant(lime, oak) : lime);
            Framing(m, f, wide, h, holes, bays, style, oak, false, s == 2);
        }
        CornerPosts(m, -x1, x1, -z1, z1, ground, h, oak);
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(2 * z1, -x1, x1, ground + h, rise)
            {
                Material = slate ? KitMaterial.Slate : KitMaterial.RoofTile, Tint = slate ? White : tiles, EdgeTint = oak, Sag = 0.1f, Eave = 0.45f, VergeFront = 0.35f, VergeBack = 0.35f,
                GableMaterial = KitMaterial.Plaster, GableTint = m.Far ? Distant(lime, oak) : Times(lime, 0.8f)
            });
        // The market bell, rung to open and close trade.
        float ridge = ground + h + rise;
        if (!m.Far)
        {
            m.Block(KitMaterial.Planks, oak, 0, ridge - 0.7f, 0, 1.3f, 1.1f, 1.3f);
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    m.Block(KitMaterial.Timber, oak, sx * 0.55f, ridge + 0.4f, sz * 0.55f, 0.14f, 1.1f, 0.14f);
            if (m.Near) m.Lathe(KitMaterial.Iron, Rgb(1, 0.85f, 0.5f), 0, 0, 8, [new(0.02f, ridge + 0.62f), new(0.3f, ridge + 0.62f), new(0.2f, ridge + 0.92f), new(0.14f, ridge + 1.15f), new(0.01f, ridge + 1.25f)]);
        }
        else m.Block(KitMaterial.Planks, Times(oak, 0.75f), 0, ridge - 0.7f, 0, 1.3f, 2.2f, 1.3f, Sides.Bottom | Sides.Top);
        m.Hip(slate ? KitMaterial.Slate : KitMaterial.RoofTile, slate ? White : tiles, 1.3f, 1.3f, ridge + 1.45f, 1.5f, 0.22f, 0.08f);
        Flagpole(m, 0, ridge + 2.9f, 0, 1.4f, oak);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * (hw - bay), 2.4f, hd - 0.1f), Vector3.UnitZ);
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>
    /// A guildhall: a stone arcade below, two framed floors above it under three street gables, a steep
    /// slate roof and a stair tower with a banner.
    /// </summary>
    public static KitMesh Guildhall(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("guildhall", seed, lod);
        int bays = 5;
        float bay = Draw(rng, 3.1f, 3.5f), w = bays * bay, d = Draw(rng, 11, 13), ground = 4.3f, h = 3.0f, reach = 0.45f, side = Chance(rng, 0.5f) ? 1 : -1;
        bool framed = Chance(rng, 0.6f), slate = Chance(rng, 0.7f);
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), dressed = Times(Mix(stone, White, 0.5f), 0.98f), tiles = slate ? White : Tiles(rng), paint = Paint(rng), dye = Dye(rng);
        int style = 1 + rng.NextInt(3);
        KitMaterial cover = slate ? KitMaterial.Slate : KitMaterial.RoofTile, upper = framed ? KitMaterial.Plaster : KitMaterial.Ashlar;
        uint upperTint = framed ? m.Far ? Distant(lime, oak) : lime : stone;
        float hw = w / 2, hd = d / 2, front = hd + (framed ? reach : 0), z = (front - hd) / 2, deep = front + hd;

        // The arcade is a real one: a walk three metres deep behind five arches.
        const float walk = 3.0f;
        var arch = new Opening(0, 0, bay - 1.05f, 3.5f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.22f, Depth = 0.6f };
        var face = Facade.Around(0, -hw, hw, -hd, hd);
        var small = new Opening(0, 1.6f, 1.1f, 1.8f, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed };
        List<Opening> Flank(int s, Opening passage)
        {
            // The ends of the walk are open too.
            float at = (s == 1 ? -1 : 1) * (hd - walk / 2 - 0.25f);
            return [passage with { X = at, W = 1.9f, H = 3.2f, Depth = 0.5f }, .. Row(2, d, small).Select(o => o with { X = o.X - at * 0.42f })];
        }
        if (m.Far)
        {
            // From far off the walk is only its shadow.
            var shadow = arch with { Fill = Fill.Dark, Landmark = true };
            m.Wall(face, w, ground, Row(bays, w, shadow), KitMaterial.Ashlar, stone);
            // The windows behind the arches still shine through them at night.
            Facade deepIn = Facade.Around(0, -hw, hw, -hd, hd - walk);
            for (int i = 0; i < bays; i++) if (i != 2) m.Anchor("window", deepIn.At(w * ((i + 0.5f) / bays - 0.5f), 1.95f, 0.02f), deepIn.Out);
            m.Anchor("door", deepIn.At(0, 0, 0.02f), deepIn.Out);
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hw, hw, -hd, hd), d, ground, Flank(s, shadow), KitMaterial.Ashlar, stone);
            m.Wall(Facade.Around(2, -hw, hw, -hd, hd), w, ground, Row(4, w, small), KitMaterial.Ashlar, stone);
        }
        else Arcade();

        if (framed) Jetty(m, -hw, hw, hd, front, ground, oak, bays + 1);
        void Arcade()
        {
            m.Wall(face, w, ground, Row(bays, w, arch), KitMaterial.Ashlar, stone);
            m.Wall(new Facade(new(0, 0, hd - 0.6f), -Vector3.UnitX), w, ground, Row(bays, w, arch with { Depth = 0, Frame = 0 }), KitMaterial.Ashlar, stone);
            var inner = Facade.Around(0, -hw, hw, -hd, hd - walk);
            m.Wall(inner, w, ground, [.. Row(bays, w, new Opening(0, 1.0f, 1.2f, 1.9f, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.16f }).Where((_, i) => i != 2),
                new Opening(0, 0, 1.8f, 3.1f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.3f, Tint = paint, Depth = 0.4f }], KitMaterial.Ashlar, stone);
            m.Quad(KitMaterial.Planks, Times(oak, 0.7f), new(-hw, ground - 0.02f, hd - walk), new(hw, ground - 0.02f, hd - walk), new(hw, ground - 0.02f, hd - 0.6f), new(-hw, ground - 0.02f, hd - 0.6f));
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                m.Wall(Facade.Around(s, -hw, hw, -hd, hd), d, ground, Flank(s, arch), KitMaterial.Ashlar, stone);
                m.Wall(new Facade(new((s == 1 ? 1 : -1) * (hw - 0.5f), 0, hd - walk / 2 - 0.3f), (s == 1 ? 1 : -1) * Vector3.UnitZ), walk - 0.6f, ground, [arch with { X = (s == 1 ? 1 : -1) * 0.05f, W = 1.9f, H = 3.2f, Depth = 0, Frame = 0 }], KitMaterial.Ashlar, stone);
            }
            m.Wall(Facade.Around(2, -hw, hw, -hd, hd), w, ground, Row(4, w, small), KitMaterial.Ashlar, stone);
        }
        float rise = deep / 2 * 1.15f;
        var glass = new Opening(0, 0.9f, 1.7f, 1.55f, framed ? Head.Flat : Head.Pointed)
        {
            FrameTint = framed ? oak : dressed, FrameMaterial = framed ? KitMaterial.Timber : KitMaterial.Ashlar, Frame = framed ? 0.12f : 0.2f, Uprights = 3, Levels = 1
        };
        for (int floor = 0; floor < 2; floor++)
        {
            float y = ground + floor * h;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, front, y);
                float wide = s % 2 == 0 ? w : deep;
                int cells = s % 2 == 0 ? bays : 3;
                List<Opening> holes = Row(cells, wide, glass with { W = s == 0 ? 1.7f : 1.05f, Uprights = s == 0 ? 3 : 1 });
                if (floor == 1 && s % 2 == 1)
                {
                    holes.Add(glass with { Y = h + 0.7f, W = 1.0f, Uprights = 1, H = 1.5f });
                    m.Gable(f, wide, h, rise, holes, upper, upperTint);
                    if (framed) GableFraming(m, f, wide, h, rise, oak);
                }
                else m.Wall(f, wide, h, holes, upper, upperTint);
                if (framed) Framing(m, f, wide, h, holes, cells, s == 0 ? style : 1, oak, false, s != 0);
                else if (!m.Far) m.Slab(f, KitMaterial.Ashlar, dressed, -wide / 2 - (s % 2 == 0 ? 0.1f : 0), wide / 2 + (s % 2 == 0 ? 0.1f : 0), -0.1f, 0.12f, 0.1f);
            }
            if (framed) CornerPosts(m, -hw, hw, -hd, front, y, h, oak);
        }
        float eaves = ground + 2 * h;
        var plan = new RoofPlan(deep, -hw, hw, eaves, rise)
        {
            Material = cover, Tint = tiles, EdgeTint = oak, Eave = 0.45f, VergeFront = 0.35f, VergeBack = 0.35f, Along = 1, GableMaterial = upper, GableTint = upperTint
        };
        using (m.At(0, 0, z, QuarterTurn)) m.Roof(plan);
        // Three gables towards the square.
        float gw = bay * 1.36f, gh = 1.5f, gr = gw / 2 * 1.45f, slope = rise / (deep / 2);
        for (int i = -1; i <= 1; i++)
        {
            float run = Math.Min(deep / 2, (gh + gr) / slope + 0.4f);
            using var _ = m.At(i * bay * 1.72f, eaves - 0.02f, front + 0.02f);
            var f = new Facade(Vector3.Zero, Vector3.UnitX);
            var hole = glass with { Y = 0.55f, W = 1.6f, H = 1.5f };
            m.Gable(f, gw, gh, gr, [hole], upper, upperTint);
            if (framed) GableFraming(m, f, gw, gh, gr, oak);
            m.Wall(Facade.Around(1, -gw / 2, gw / 2, -run, 0), run, gh, [], upper, upperTint);
            m.Wall(Facade.Around(3, -gw / 2, gw / 2, -run, 0), run, gh, [], upper, upperTint);
            m.Roof(new RoofPlan(gw, -run, 0, gh, gr) { Material = cover, Tint = tiles, EdgeTint = oak, Eave = 0.28f, VergeFront = 0.3f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = upper, GableTint = upperTint });
        }
        // The stair tower.
        {
            float r = 1.9f, x = side * (hw + 0.4f), tz = -hd + 2.6f, top = eaves + 3.4f;
            m.Lathe(KitMaterial.Ashlar, stone, x, tz, 8, [new(r + 0.2f, 0), new(r + 0.2f, 0.7f), new(r, 0.9f), new(r, top - 0.2f), new(r + 0.18f, top), new(r + 0.18f, top + 0.1f)], false, 0.5f);
            m.Lathe(cover, tiles, x, tz, 8, [new(r * 0.8f, top + 0.05f), new(r + 0.5f, top + 0.05f), new(r + 0.5f, top + 0.18f), new(0.04f, top + 5.2f)], false, 0.5f);
            float flat = r * MathF.Cos(MathF.PI / 8);
            for (int i = 0; i < 4; i++)
            {
                var f = new Facade(new(x + side * flat, 2.0f + i * 2.5f, tz), -Vector3.UnitZ * side);
                if (m.Near) m.Slab(f, KitMaterial.Ashlar, dressed, -0.3f, 0.3f, 0, 1.35f, 0.05f);
                if (!m.Far) m.Quad(KitMaterial.Glass, White, f.At(-0.16f, 0.14f, 0.062f), f.At(0.16f, 0.14f, 0.062f), f.At(0.16f, 1.2f, 0.062f), f.At(-0.16f, 1.2f, 0.062f));
                m.Anchor("window", f.At(0, 0.7f, 0.08f), f.Out);
            }
            Flagpole(m, x, top + 5.1f, tz, 2.2f, oak);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Chimney(m, s * hw * 0.55f, z - 1.6f, eaves + rise * 0.5f, eaves + rise + 1.1f, 1.1f, 0.75f, KitMaterial.Brick, Rgb(0.92f, 0.88f, 0.85f));
            m.Anchor("torch", new(s * bay * 0.5f, 2.6f, hd + 0.25f), Vector3.UnitZ);
            if (m.Near)
            {
                // Guild banners between the arches.
                var f = new Facade(new(s * bay * 1.5f, 0, hd), Vector3.UnitX);
                m.Slab(f, KitMaterial.Cloth, dye, -0.32f, 0.32f, 2.0f, 3.9f, 0.09f, default, 0.06f);
                m.Slab(f, KitMaterial.Timber, oak, -0.42f, 0.42f, 3.88f, 3.95f, 0.13f);
            }
        }
        m.Mesh.Footprint = new(hw + 2.4f, hd);
        return m.Mesh;
    }

    /// <summary>
    /// A market stall under a striped awning. The seed decides what it sells.
    /// </summary>
    public static KitMesh MarketStall(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("market stall", seed, lod);
        float w = Draw(rng, 2.6f, 3.6f), d = Draw(rng, 1.9f, 2.3f), high = Draw(rng, 2.5f, 2.8f), back = Draw(rng, 1.95f, 2.15f);
        uint oak = Oak(rng), dye = Dye(rng), pale = Rgb(0.96f, 0.93f, 0.85f);
        int trade = rng.NextInt(4), stripes = m.Pick(6, 3, 1);
        bool striped = Chance(rng, 0.7f), ridge = Chance(rng, 0.45f);
        float hw = w / 2, hd = d / 2;
        if (!m.Far)
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                {
                    // As high as the cloth is there, at the lower edge of the post.
                    float at = sz * (hd - 0.06f), t = (hd + 0.45f - at - 0.045f) / (d + 0.6f);
                    float tall = ridge ? back - 0.02f : float.Lerp(high - 0.06f, back + 0.02f, t + 0.09f / (d + 0.6f));
                    m.Block(KitMaterial.Timber, oak, sx * (hw - 0.06f), 0, at, 0.09f, tall - 0.03f, 0.09f);
                }
        // The cloth, sagging a little between the poles.
        for (int i = 0; i < stripes; i++)
        {
            float x0 = -hw - 0.15f + (w + 0.3f) * i / stripes, x1 = -hw - 0.15f + (w + 0.3f) * (i + 1) / stripes, zf = hd + 0.45f, zb = -hd - 0.15f;
            uint tint = striped && i % 2 == 1 ? pale : dye;
            if (m.Far && striped) tint = Mix(dye, pale, 0.5f);
            float Front(float x) => (ridge ? back - 0.02f : high + 0.02f) - (ridge ? 0.14f : 0.08f);
            if (ridge)
            {
                float top = back + 0.75f;
                m.Both(KitMaterial.Cloth, tint, new(x0, Front(x0), zf), new(x1, Front(x1), zf), new(x1, top, 0), new(x0, top, 0));
                m.Both(KitMaterial.Cloth, tint, new(x1, back - 0.05f, zb), new(x0, back - 0.05f, zb), new(x0, top, 0), new(x1, top, 0));
            }
            else m.Both(KitMaterial.Cloth, tint, new(x0, Front(x0), zf), new(x1, Front(x1), zf), new(x1, back + 0.02f, zb), new(x0, back + 0.02f, zb));
            // The valance hangs off the front edge.
            if (!m.Far) m.Both(KitMaterial.Cloth, Times(tint, 0.92f), new(x0, Front(x0) - 0.24f, zf + 0.02f), new(x1, Front(x1) - 0.24f, zf + 0.02f), new(x1, Front(x1), zf), new(x0, Front(x0), zf));
        }
        if (ridge && m.Near) m.Beam(KitMaterial.Timber, oak, new(-hw - 0.1f, back + 0.69f, 0), new(hw + 0.1f, back + 0.69f, 0), 0.07f, 0.07f);
        if (ridge && m.Near)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, s * (hw - 0.06f), 0, 0, 0.08f, back + 0.68f, 0.08f);

        float table = 0.86f, tz = hd - 0.45f;
        m.Box(KitMaterial.Planks, oak, new(-hw + 0.14f, table - 0.07f, tz - 0.42f), new(hw - 0.14f, table, tz + 0.42f), Sides.None, Vector3.UnitX);
        if (m.Far) m.Box(KitMaterial.Planks, Times(oak, 0.7f), new(-hw + 0.2f, 0, tz - 0.36f), new(hw - 0.2f, table - 0.07f, tz + 0.36f), Sides.Bottom | Sides.Top);
        else
        {
            m.Box(KitMaterial.Cloth, trade == 1 ? pale : Times(dye, 0.85f), new(-hw + 0.13f, 0.12f, tz + 0.405f), new(hw - 0.13f, table - 0.02f, tz + 0.43f), Sides.None);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Block(KitMaterial.Timber, oak, s * (hw - 0.3f), 0, tz - 0.3f, 0.09f, table - 0.07f, 0.09f, Sides.Bottom | Sides.Top);
        }
        int wares = m.Pick(6, 3, 0);
        for (int i = 0; i < wares; i++)
        {
            float x = (w - 0.75f) * ((i + 0.5f) / wares - 0.5f), z = tz + (i % 2 == 0 ? 0.08f : -0.06f), s = (w - 0.75f) / wares * 0.86f;
            switch (trade)
            {
                case 0:
                {
                    // Fruit and roots, heaped in crates.
                    uint fruit = (i % 4) switch { 0 => Rgb(0.80f, 0.24f, 0.16f), 1 => Rgb(0.45f, 0.62f, 0.24f), 2 => Rgb(0.92f, 0.58f, 0.20f), _ => Rgb(0.78f, 0.72f, 0.34f) };
                    m.Block(KitMaterial.Planks, White, x, table, z, s, 0.17f, 0.52f, Sides.Bottom, Vector3.UnitX);
                    m.Taper(KitMaterial.Cobble, fruit, x, table + 0.171f, z, s * 0.9f, 0.46f, s * 0.35f, 0.18f, 0.13f);
                    break;
                }
                case 1:
                {
                    // Bolts of cloth.
                    uint bolt = (i % 5) switch { 0 => Rgb(0.72f, 0.2f, 0.2f), 1 => Rgb(0.28f, 0.38f, 0.64f), 2 => Rgb(0.88f, 0.74f, 0.32f), 3 => Rgb(0.32f, 0.48f, 0.32f), _ => Rgb(0.6f, 0.35f, 0.55f) };
                    float r = s * 0.36f;
                    using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(x, table + r, z - 0.32f)))
                        m.Lathe(KitMaterial.Cloth, bolt, 0, 0, m.Pick(8, 5, 0), [new(0.01f, 0), new(r, 0), new(r, 0.64f), new(0.01f, 0.64f)]);
                    break;
                }
                case 2:
                {
                    // Pots and jugs.
                    uint clay = i % 2 == 0 ? Rgb(0.95f, 0.72f, 0.56f) : Rgb(0.62f, 0.68f, 0.56f);
                    float r = s * 0.34f, y = table;
                    m.Lathe(KitMaterial.Plaster, clay, x, z, m.Pick(9, 5, 0), [new(r * 0.55f, y), new(r, y + r * 1.0f), new(r * 0.85f, y + r * 1.7f), new(r * 0.45f, y + r * 2.1f), new(r * 0.6f, y + r * 2.5f), new(r * 0.4f, y + r * 2.4f), new(0.01f, y + r * 1.9f)]);
                    break;
                }
                default:
                    // Loaves, cheeses, sacks.
                    m.Lathe(i % 2 == 0 ? KitMaterial.Hide : KitMaterial.Canvas, i % 2 == 0 ? Rgb(1, 0.92f, 0.7f) : White, x, z, m.Pick(9, 5, 0),
                            [new(s * 0.40f, table), new(s * 0.44f, table + 0.09f), new(s * 0.30f, table + 0.19f), new(0.01f, table + 0.23f)]);
                    break;
            }
        }
        if (m.Near)
        {
            // A barrel and a basket on the ground beside it.
            float bx = -hw + 0.3f, bz = -hd + 0.4f;
            Barrel(m, bx, 0, bz, 0.29f, 0.8f, oak);
            m.Lathe(KitMaterial.Straw, Rgb(0.85f, 0.75f, 0.62f), hw - 0.4f, -hd + 0.45f, 10, [new(0.2f, 0), new(0.28f, 0.34f), new(0.25f, 0.34f), new(0.2f, 0.2f), new(0.01f, 0.24f)]);
        }
        // A light on the post by the front corner, clear of the cloth.
        m.Anchor("torch", new(hw + 0.10f, back - 0.50f, hd - 0.02f), Vector3.UnitZ);
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>A cask, standing.</summary>
    private static void Barrel(Mason m, float x, float y, float z, float radius, float height, uint oak)
    {
        int sides = m.Pick(10, 6, 4);
        float r = radius * 0.84f;
        m.Lathe(KitMaterial.Planks, oak, x, z, sides, [new(r, y), new(radius, y + height * 0.33f), new(radius, y + height * 0.67f), new(r, y + height), new(r - 0.03f, y + height - 0.03f), new(0.01f, y + height - 0.03f)]);
        if (!m.Near) return;
        foreach (float t in (ReadOnlySpan<float>)[0.12f, 0.36f, 0.64f, 0.88f])
        {
            float at = t < 0.33f ? r + (radius - r) * t / 0.33f : t > 0.67f ? radius - (radius - r) * (t - 0.67f) / 0.33f : radius;
            m.Lathe(KitMaterial.Iron, White, x, z, sides, [new(at, y + height * t - 0.025f), new(at + 0.012f, y + height * t - 0.02f), new(at + 0.012f, y + height * t + 0.02f), new(at, y + height * t + 0.025f)]);
        }
    }

    /// <summary>
    /// The town well: a dressed stone ring under its own little roof, with a windlass and a bucket.
    /// </summary>
    public static KitMesh Well(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("well", seed, lod);
        float r = Draw(rng, 0.85f, 1.1f), h = 0.85f;
        uint stone = Stone(rng), oak = Oak(rng), tiles = Tiles(rng);
        bool ashlar = Chance(rng, 0.5f), thatch = Chance(rng, 0.35f);
        WellRing(m, r, h, ashlar ? KitMaterial.Ashlar : KitMaterial.Rubble, stone);
        float x = r + 0.02f, eave = 2.25f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Block(KitMaterial.Timber, oak, s * x, 0, 0, 0.17f, eave + 0.55f, 0.17f);
            if (!m.Near) continue;
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, oak, new(s * x, eave - 0.6f, 0), new(s * x, eave + 0.02f, t * 0.62f), 0.09f, 0.09f, false);
        }
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(1.5f, -x, x, eave, 0.8f)
            {
                Material = thatch ? KitMaterial.Thatch : KitMaterial.RoofTile, Tint = thatch ? White : tiles, EdgeTint = oak, Eave = 0.2f, VergeFront = 0.3f, VergeBack = 0.3f, Thick = thatch ? 0.16f : 0.07f, Along = 1, Up = 1,
                GableMaterial = KitMaterial.Planks, GableTint = oak
            });
        if (!m.Far)
        {
            using (m.Within(Matrix4x4.CreateRotationZ(-MathF.PI / 2) * Matrix4x4.CreateTranslation(-x, 1.55f, 0)))
                m.Lathe(KitMaterial.Timber, oak, 0, 0, m.Pick(8, 5, 0), [new(0.01f, -0.22f), new(0.05f, -0.22f), new(0.05f, 0.1f), new(0.11f, 0.1f), new(0.11f, 2 * x - 0.1f), new(0.05f, 2 * x - 0.1f), new(0.05f, 2 * x + 0.12f), new(0.01f, 2 * x + 0.12f)]);
            m.Beam(KitMaterial.Rope, White, new(0.1f, 1.5f, 0.1f), new(0.1f, 0.98f, 0.1f), 0.035f, 0.035f, false);
            m.Lathe(KitMaterial.Planks, oak, 0.1f, 0.1f, m.Pick(8, 5, 0), [new(0.01f, 0.72f), new(0.12f, 0.72f), new(0.155f, 1.0f), new(0.13f, 1.0f), new(0.11f, 0.9f), new(0.01f, 0.9f)]);
            if (m.Near)
            {
                m.Beam(KitMaterial.Iron, White, new(x + 0.12f, 1.55f, 0), new(x + 0.14f, 1.25f, 0.12f), 0.035f, 0.035f);
                m.Beam(KitMaterial.Iron, White, new(x + 0.12f, 1.26f, 0.12f), new(x + 0.34f, 1.26f, 0.12f), 0.035f, 0.035f);
            }
        }
        m.Mesh.Footprint = new(x + 0.35f, r + 0.15f);
        return m.Mesh;
    }

    private static void WellRing(Mason m, float r, float h, KitMaterial wall, uint stone)
    {
        int sides = m.Pick(16, 8, 6);
        float inner = r - 0.28f;
        m.Lathe(wall, stone, 0, 0, sides, [new(r + 0.06f, 0), new(r, 0.18f), new(r, h - 0.12f)]);
        m.Lathe(KitMaterial.Ashlar, stone, 0, 0, sides, [new(r, h - 0.12f), new(r + 0.07f, h - 0.12f), new(r + 0.07f, h), new(inner, h), new(inner, h - 0.5f)]);
        // Dark water, not far down.
        m.Lathe(KitMaterial.Plaster, Rgb(0.05f, 0.08f, 0.09f), 0, 0, sides, [new(inner, h - 0.5f), new(0.02f, h - 0.499f)]);
    }
}
