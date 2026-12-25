// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Houses that are not the ordinary one: of the rich, of the far north and the hot south, and of trades.
public static partial class Architecture
{
    /// <summary>
    /// Four walls round a rectangle on the origin.
    /// </summary>
    /// <param name="rise">Height of the gables above the walls, 0 for none.</param>
    /// <param name="ridgeAlongX">Whether the gables stand left and right instead of front and back.</param>
    /// <param name="holes">Openings per side: 0 front, 1 right, 2 back, 3 left.</param>
    private static void Shell(Mason m, float hw, float hd, float h, float rise, bool ridgeAlongX, KitMaterial wall, uint tint,
                              Func<int, IReadOnlyList<Opening>> holes, float y = 0, bool eave = true)
    {
        for (int k = 0; k < 4; k++)
        {
            Facade f = Facade.Around(k, -hw, hw, -hd, hd, y);
            float wide = 2 * (k % 2 == 0 ? hw : hd);
            if (rise > 0 && k % 2 == 1 == ridgeAlongX) m.Gable(f, wide, h, rise, holes(k), wall, tint);
            else m.Wall(f, wide, h, holes(k), wall, tint, eave);
        }
    }

    /// <summary>
    /// A stepped parapet over a gable whose plane is z = 0 of the local frame, facing +z. The gable
    /// itself is the wall below; this is what stands above the roof line.
    /// </summary>
    private static void StepGable(Mason m, float width, float wallTop, float rise, int steps, float thick, KitMaterial wall, uint tint, uint cap)
    {
        float half = width / 2, lift = 0.42f, crown = 0.42f;
        float X(int k) => half + (crown - half) * k / steps;
        float Line(float x) => wallTop + rise * (1 - x / half);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            void Face(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                // Counter-clockwise on the right half; the left half is its mirror image.
                Vector3 F(Vector2 p) => new(s * p.X, p.Y, 0);
                Vector3 B(Vector2 p) => new(s * p.X, p.Y, -thick);
                if (s > 0)
                {
                    m.Quad(wall, tint, F(a), F(b), F(c), F(d));
                    m.Quad(wall, tint, B(d), B(c), B(b), B(a));
                }
                else
                {
                    m.Quad(wall, tint, F(d), F(c), F(b), F(a));
                    m.Quad(wall, tint, B(a), B(b), B(c), B(d));
                }
            }
            void Edge(Vector2 a, Vector2 b, KitMaterial material, uint shade)
            {
                Vector3 a0 = new(s * a.X, a.Y, 0), b0 = new(s * b.X, b.Y, 0), back = new(0, 0, -thick);
                if (s > 0) m.Quad(material, shade, a0, a0 + back, b0 + back, b0);
                else m.Quad(material, shade, a0 + back, a0, b0, b0 + back);
            }
            if (m.Far)
            {
                // From far off the steps run together into one line, half way up them.
                float up = lift + rise / steps / 2;
                Vector2 foot = new(half, wallTop), ridge = new(0, wallTop + rise);
                Vector2 low = foot + new Vector2(0, up), high = ridge + new Vector2(0, up);
                Face(ridge, foot, low, high);
                Edge(foot, low, wall, tint);
                Edge(low, high, wall, tint);
                continue;
            }
            float below = wallTop;
            for (int k = 0; k <= steps; k++)
            {
                float outer = X(k), inner = k == steps ? 0 : X(k + 1), top = k == steps ? Line(0) + lift * 0.9f : Line(inner) + lift;
                Face(new(inner, Line(inner)), new(outer, Line(outer)), new(outer, top), new(inner, top));
                Edge(new(outer, below), new(outer, top), wall, tint);
                Edge(new(outer, top), new(inner, top), wall, tint);
                if (m.Near)
                {
                    // A coping stone on every step, reaching a little past it on all sides.
                    float a = Math.Min(s * (outer + 0.06f), s * inner), b = Math.Max(s * (outer + 0.06f), s * inner);
                    if (k == steps && s < 0) { below = top; continue; }
                    if (k == steps) a = -outer - 0.06f;
                    m.Box(KitMaterial.Ashlar, cap, new(a, top - 0.02f, -thick - 0.05f), new(b, top + 0.09f, 0.05f), Sides.None);
                }
                below = top;
            }
        }
    }

    /// <summary>
    /// The stone house of a merchant: three tall floors, dressed windows, an arched portal, stepped
    /// gables, and often a stair turret at a corner.
    /// </summary>
    public static KitMesh MerchantHouse(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("merchant house", seed, lod);
        float w = Draw(rng, 8.2f, 10.5f), d = Draw(rng, 10.5f, 13.5f);
        int floors = Chance(rng, 0.6f) ? 3 : 2;
        KitMaterial wall = rng.NextInt(3) switch { 0 => KitMaterial.Ashlar, 1 => KitMaterial.Brick, _ => KitMaterial.Rubble };
        uint stone = Stone(rng), tint = wall == KitMaterial.Brick ? Rgb(1, 0.94f, 0.9f) : Stone(rng), paint = Paint(rng);
        bool slate = Chance(rng, 0.6f), turret = Chance(rng, 0.6f), pointed = Chance(rng, 0.5f);
        uint roof = slate ? Rgb(0.95f, 0.97f, 1) : Tiles(rng);
        float pitch = Draw(rng, 1.25f, 1.5f), side = Chance(rng, 0.5f) ? 1 : -1;
        int steps = 4 + rng.NextInt(2);
        float hw = w / 2, hd = d / 2, rise = hw * pitch, y = 0;
        float[] heights = [3.3f, 3.0f, 2.7f];
        float total = heights.Take(floors).Sum();

        var window = new Opening(0, 0.95f, 1.15f, 1.6f, pointed ? Head.Pointed : Head.Flat)
        {
            FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.17f, Depth = 0.24f, Uprights = 1, Levels = 1, Sill = true
        };
        int bays = w > 9.2f ? 4 : 3;
        for (int k = 0; k < floors; k++)
        {
            bool top = k == floors - 1;
            float h = heights[k];
            int level = k;
            IReadOnlyList<Opening> Holes(int s)
            {
                Opening like = window with { H = h - 1.55f };
                if (s == 0)
                {
                    List<Opening> row = Row(bays, w, like);
                    if (level == 0)
                    {
                        int at = side > 0 ? 1 : bays - 2;
                        row[at] = new Opening(row[at].X, 0, 1.5f, 2.6f, pointed ? Head.Pointed : Head.Round, Fill.Door)
                        {
                            FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.26f, Depth = 0.4f, Tint = paint, Landmark = true
                        };
                    }
                    if (top) row.Add(like with { X = 0, Y = h + 0.7f, W = 0.9f, H = 1.35f });
                    if (top && rise > 5.4f) row.Add(new Opening(0, h + 2.9f, 0.7f, 0.7f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.13f, Uprights = 1, Levels = 1 });
                    return row;
                }
                return Row(s == 2 ? 2 : 3, s == 2 ? w : d, like with { W = 0.95f, Uprights = 1, Sill = false });
            }
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, hd, y);
                if (top && s % 2 == 0) m.Gable(f, w, h, rise, Holes(s), wall, tint);
                else m.Wall(f, s % 2 == 0 ? w : d, h, Holes(s), wall, tint, top);
                // A string course marks every floor.
                if (k > 0 && !m.Far)
                {
                    float half = (s % 2 == 0 ? hw : hd) + (s % 2 == 0 ? 0.09f : 0);
                    m.Slab(f, KitMaterial.Ashlar, stone, -half, half, -0.09f, 0.09f, s % 2 == 0 ? 0.09f : 0.09f, f.Right);
                }
            }
            y += h;
        }
        Step(m, Row(bays, w, window)[side > 0 ? 1 : bays - 2].X, hd, 2.1f, stone);
        const float thick = 0.42f;
        using (m.At(0, 0, hd)) StepGable(m, w, total, rise, steps, thick, wall, tint, stone);
        using (m.At(0, 0, -hd, MathF.PI)) StepGable(m, w, total, rise, steps, thick, wall, tint, stone);
        m.Roof(new RoofPlan(w, -hd + thick * 0.5f, hd - thick * 0.5f, total, rise)
        {
            Material = slate ? KitMaterial.Slate : KitMaterial.RoofTile, Tint = roof, Eave = 0.3f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 2,
            GableMaterial = wall, GableTint = tint
        });
        Chimney(m, -side * hw * 0.5f, -hd * 0.35f, total, total + rise + 0.9f, 0.7f, 1.0f, wall, tint);
        Chimney(m, side * hw * 0.5f, hd * 0.25f, total, total + rise + 0.7f, 0.7f, 0.8f, wall, tint);

        if (turret)
        {
            // The stair, in its own round tower half sunk into a back corner.
            float r = 1.45f, x = side * (hw + 0.35f), z = -hd + 2.4f, top = total + 1.5f;
            int sides = m.Pick(14, 8, 6);
            m.Lathe(wall, tint, x, z, sides, [new(r, 0), new(r, top)]);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, stone, x, z, sides, [new(r, top - 0.25f), new(r + 0.14f, top - 0.1f), new(r + 0.14f, top)]);
            m.Lathe(slate ? KitMaterial.Slate : KitMaterial.RoofTile, roof, x, z, sides, [new(0.1f, top - 0.12f), new(r + 0.36f, top - 0.12f), new(r + 0.36f, top - 0.02f), new(0.02f, top + 3.4f)]);
            for (int i = 0; i < 3; i++)
            {
                var f = new Facade(new Vector3(x + side * r, 1.4f + i * total / 3.2f, z), -Vector3.UnitZ * side);
                // Slit windows that climb with the stair, proud of the curve so that a flat pane sits on it.
                if (!m.Far) m.Slab(f, KitMaterial.Ashlar, stone, -0.26f, 0.26f, 0, 1.1f, 0.03f, default, -0.15f);
                if (!m.Far) m.Quad(KitMaterial.Glass, White, f.At(-0.13f, 0.12f, 0.04f), f.At(0.13f, 0.12f, 0.04f), f.At(0.13f, 0.98f, 0.04f), f.At(-0.13f, 0.98f, 0.04f));
                m.Anchor("window", f.At(0, 0.55f, 0.06f), f.Out);
            }
            m.Anchor("flag", new(x, top + 3.4f, z), Vector3.UnitY);
        }
        m.Mesh.Footprint = new(hw + (turret ? 1.8f : 0), hd);
        return m.Mesh;
    }

    /// <summary>
    /// The longhouse of a cold coast: a low bow-sided hall under one great roof of turf or thatch that
    /// rises in the middle like an upturned boat. The door is in the long side, the ridge along x.
    /// </summary>
    public static KitMesh Longhouse(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("longhouse", seed, lod);
        float length = Draw(rng, 14, 23), w = Draw(rng, 5.4f, 6.4f), h = Draw(rng, 1.75f, 2.1f), bow = Draw(rng, 0.08f, 0.16f);
        float rise = w / 2 * Draw(rng, 1.2f, 1.4f), door = Draw(rng, -0.25f, 0.25f) * length;
        bool turf = Chance(rng, 0.45f), dragons = Chance(rng, 0.7f);
        uint oak = Times(Rgb(0.86f, 0.78f, 0.70f), Draw(rng, 0.8f, 1)), paint = Paint(rng);
        uint cover = turf ? Rgb(0.52f, 0.66f, 0.36f) : Times(Reed(rng), 0.94f);
        float hl = length / 2, hw = w / 2;
        int cuts = m.Pick(8, 4, 2);

        // The walls follow the bow, boarded upright.
        float Half(float x) => hw * (1 + bow * (1 - x * x / (hl * hl)));
        // The door stands in the middle of one of the eight stretches of the finest model, at every level.
        float stretch = length / 8, from = -hl + stretch * Math.Clamp(MathF.Floor((door + hl) / stretch), 0, 7);
        door = from + stretch / 2;
        Vector3 left = new(from, 0, Half(from)), right = new(from + stretch, 0, Half(from + stretch));
        var porch = new Facade((left + right) / 2, Vector3.Normalize(right - left));
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
            for (int i = 0; i < cuts; i++)
            {
                float x0 = s * (-hl + length * i / cuts), x1 = s * (-hl + length * (i + 1) / cuts);
                Vector3 a = new(x0, 0, s * Half(x0)), b = new(x1, 0, s * Half(x1));
                var f = new Facade((a + b) / 2, Vector3.Normalize(b - a));
                float wide = Vector3.Distance(a, b);
                bool here = s > 0 && door >= Math.Min(x0, x1) && door < Math.Max(x0, x1);
                List<Opening> holes = [];
                if (here) holes.Add(new Opening((door - f.Origin.X) / f.Right.X, 0, 1.1f, 1.7f, Head.Flat, Fill.Door) { FrameTint = oak, Tint = paint, Frame = 0.16f, Landmark = true });
                m.Wall(f, wide, h, holes, KitMaterial.Planks, oak);
                if (m.Near)
                {
                    // Raking posts take the thrust of the roof from outside.
                    Vector3 foot = a + f.Out * 0.85f, head = a + f.Out * 0.02f + Vector3.UnitY * (h - 0.25f);
                    if (i > 0) m.Beam(KitMaterial.Timber, Times(oak, 0.85f), foot with { Y = -0.08f }, head, 0.17f, 0.17f, false);
                    m.Slab(f, KitMaterial.Rubble, White, -wide / 2, wide / 2, 0, 0.28f, 0.14f);
                }
            }
        // The straighter walls of the coarse models lie a little inside the bow; the anchor does not follow them.
        m.Mesh.Anchors.RemoveAll(a => a.Kind == "door");
        m.Anchor("door", porch.At(0, 0, 0.02f), porch.Out);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            var f = new Facade(new(s * hl, 0, 0), -Vector3.UnitZ * s);
            m.Gable(f, w, h, rise, [new Opening(0, h + rise * 0.55f, 0.5f, 0.42f, Head.Flat, Fill.Dark) { FrameTint = oak, Frame = 0.09f }], KitMaterial.Planks, Times(oak, 0.95f));
            m.Bar(f, oak, -hw, h, hw, h, 0.24f, 0.06f, true);
        }
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(w, -hl, hl, h, rise)
            {
                Material = KitMaterial.Thatch, Tint = cover, Thick = 0.3f, Eave = 0.5f, Undercut = 0.1f, Sag = -0.55f, Bow = bow, Along = 8, Up = 3,
                VergeFront = 0.45f, VergeBack = 0.45f, GableMaterial = KitMaterial.Planks, GableTint = Times(oak, 0.9f)
            });
        float peak = h + rise + 0.3f * MathF.Sqrt(1 + MathF.Pow(rise / hw, 2));
        if (!m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
                foreach (int t in (ReadOnlySpan<int>)[1, -1])
                {
                    // Barge boards that cross above the ridge.
                    float x = s * (hl + 0.5f + (t > 0 ? 0.03f : -0.03f)), slope = rise / hw, over = 0.55f;
                    Vector3 low = new(x, h - 0.55f * slope + 0.22f, t * (hw + 0.5f)), high = new(x, peak - 0.1f + over * slope, -t * over);
                    m.Beam(KitMaterial.Timber, dragons ? Over(oak, Rgb(1, 0.72f, 0.6f)) : oak, low, high, 0.055f, 0.26f);
                    // The beast at the end of the board, looking up and out.
                    if (dragons && m.Near) m.Beam(KitMaterial.Timber, Over(oak, Rgb(1, 0.72f, 0.6f)), high - new Vector3(0, 0.12f, 0), high + new Vector3(0, 0.32f, -t * 0.34f), 0.05f, 0.17f);
                }
            // The smoke hole under its own small roof.
            float crown = peak + 0.5f;
            m.Block(KitMaterial.Planks, Rgb(0.4f, 0.36f, 0.33f), 0, crown - 0.35f, 0, 1.3f, 0.55f, 0.73f);
            using (m.At(0, 0, 0, QuarterTurn))
                m.Roof(new RoofPlan(0.7f, -0.65f, 0.65f, crown + 0.18f, 0.3f) { Material = KitMaterial.Planks, Tint = oak, Eave = 0.15f, VergeFront = 0.15f, VergeBack = 0.15f, Thick = 0.05f, Along = 1, Up = 1 });
        }
        m.Anchor("chimney", new(0, peak + 1.1f, 0), Vector3.UnitY);
        m.Mesh.Footprint = new(hl + 0.4f, hw * (1 + bow) + 0.9f);
        return m.Mesh;
    }

    /// <summary>
    /// A house for a hot dry country: thick limewashed walls, small windows, flat roofs with parapets
    /// where the family sleeps in summer, one or two blocks stacked by whoever inherited it.
    /// </summary>
    public static KitMesh PlasterHouse(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("plaster house", seed, lod);
        float w = Draw(rng, 7, 11), d = Draw(rng, 6, 8.5f), h = Draw(rng, 3.0f, 3.4f), up = Draw(rng, 2.7f, 3.0f);
        int blocks = 1 + rng.NextInt(3);
        float share = Draw(rng, 0.45f, 0.7f), side = Chance(rng, 0.5f) ? 1 : -1;
        bool dome = Chance(rng, 0.25f), awning = Chance(rng, 0.55f), stairs = Chance(rng, 0.75f);
        uint lime = Times(Choose(rng, [White, White, Rgb(1, 0.95f, 0.85f), Rgb(0.96f, 0.80f, 0.60f), Rgb(0.92f, 0.70f, 0.52f), Rgb(0.88f, 0.76f, 0.62f)]), Draw(rng, 0.94f, 1));
        uint paint = Choose(rng, [Rgb(0.36f, 0.56f, 0.78f), Rgb(0.42f, 0.62f, 0.50f), White, Rgb(0.85f, 0.60f, 0.40f)]), dye = Dye(rng), oak = Rgb(0.85f, 0.75f, 0.64f);
        float hw = w / 2, hd = d / 2;

        void Cube(float x, float z, float y, float cw, float cd, float ch, bool door, int windows)
        {
            const float parapet = 0.7f, thick = 0.28f;
            float a = cw / 2, b = cd / 2;
            using var _ = m.At(x, y, z);
            var small = new Opening(0, 1.35f, 0.62f, 0.85f) { Frame = 0, Depth = 0.32f, Uprights = 1, Levels = 1, Shutters = 0 };
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -a, a, -b, b);
                float wide = s % 2 == 0 ? cw : cd;
                List<Opening> holes = Row(s == 0 ? windows : 2, wide, small);
                if (door && s == 0)
                {
                    int at = windows / 2;
                    holes[at] = new Opening(holes[at].X, 0, 1.15f, 2.15f, Head.Round, Fill.Door) { Frame = 0.16f, FrameMaterial = KitMaterial.Plaster, FrameTint = Over(lime, Rgb(0.92f, 0.94f, 0.98f)), Depth = 0.4f, Tint = paint, Landmark = true };
                }
                m.Wall(f, wide, ch + parapet, holes, KitMaterial.Plaster, lime, false);
                if (m.Near && y == 0 || m.Near && s % 2 == 0)
                    for (float t = -wide / 2 + 0.7f; t < wide / 2 - 0.4f; t += 1.05f)
                        // The ends of the roof poles stick out of the wall: too long to be worth sawing off.
                        m.Slab(f, KitMaterial.Timber, oak, t - 0.08f, t + 0.08f, ch - 0.22f, ch - 0.07f, 0.34f, f.Out);
            }
            if (m.Far) { m.Quad(KitMaterial.Plaster, Times(lime, 0.9f), new(-a, ch + parapet, b), new(a, ch + parapet, b), new(a, ch + parapet, -b), new(-a, ch + parapet, -b)); return; }
            // The roof terrace, a tray inside the parapet.
            float ia = a - thick, ib = b - thick, top = ch + parapet;
            m.Quad(KitMaterial.Plaster, Times(lime, 0.86f), new(-ia, ch, ib), new(ia, ch, ib), new(ia, ch, -ib), new(-ia, ch, -ib));
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -a, a, -b, b, top), g = Facade.Around(s, -ia, ia, -ib, ib, ch);
                float o = s % 2 == 0 ? a : b, i = s % 2 == 0 ? ia : ib;
                m.Quad(KitMaterial.Plaster, lime, f.At(-o, 0), f.At(o, 0), g.At(i, parapet), g.At(-i, parapet), f.Right);
                m.Quad(KitMaterial.Plaster, Times(lime, 0.86f), g.At(i, 0), g.At(-i, 0), g.At(-i, parapet), g.At(i, parapet));
            }
        }

        Cube(0, 0, 0, w, d, h, true, 3);
        float upper = w * share, ux = side * (hw - upper / 2 - 0.02f), deep = d * 0.8f, uz = -(d - deep) / 2 + 0.02f;
        if (blocks > 1) Cube(ux, uz, h - 0.01f, upper, deep, up, false, 2);
        if (blocks > 2) Cube(ux + side * upper * 0.1f, uz - 0.3f, h + up - 0.02f, upper * 0.55f, deep * 0.6f, 2.5f, false, 1);
        float free = w - (blocks > 1 ? upper : 0), fx = blocks > 1 ? -side * (hw - free / 2) : 0;
        if (dome)
        {
            float r = Math.Min(free, d) * 0.3f, y = blocks > 1 ? h : h;
            var arc = new Vector2[m.Pick(6, 4, 3)];
            for (int i = 0; i < arc.Length; i++)
            {
                float t = i / (arc.Length - 1f) * MathF.PI / 2;
                arc[i] = new(Math.Max(0.02f, r * MathF.Cos(t)), y + 0.55f + r * 0.92f * MathF.Sin(t));
            }
            m.Lathe(KitMaterial.Plaster, lime, fx, 0, m.Pick(14, 8, 5), [new(r, y - 0.05f), .. arc]);
        }
        else if (awning && blocks > 1 && free > 2.4f)
        {
            // Four poles and a cloth over the open half of the roof.
            float ax = free / 2 - 0.55f, az = hd - 0.7f, y = h, high = 2.1f;
            if (!m.Far)
            {
                if (m.Near)
                    foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                        foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                            m.Block(KitMaterial.Timber, oak, fx + sx * ax, y, sz * az, 0.09f, high + (sz < 0 ? 0.25f : 0), 0.09f);
                Vector3 P(int sx, int sz) => new(fx + sx * (ax + 0.15f), y + high + (sz < 0 ? 0.27f : 0.02f), sz * (az + 0.15f));
                m.Both(KitMaterial.Cloth, dye, P(-1, 1), P(1, 1), P(1, -1), P(-1, -1));
            }
        }
        if (stairs && blocks > 1 && !m.Far)
        {
            // Up the outside wall to the terrace.
            int treads = m.Pick(12, 4, 0);
            float run = Math.Min(d - 0.8f, 4.6f), x0 = -side * hw, wide = 0.95f, zs = hd - 0.2f;
            for (int i = 0; i < treads; i++)
            {
                float z1 = zs - run * i / treads, z0 = zs - run, top = (h - 0.05f) * (i + 1) / treads;
                float next = zs - run * (i + 1) / treads;
                float a = Math.Min(x0, x0 - side * wide), b = Math.Max(x0, x0 - side * wide);
                m.Box(KitMaterial.Plaster, lime, new(a, 0, i == treads - 1 ? z0 : next), new(b, top, z1),
                      Sides.Bottom | (side > 0 ? Sides.Right : Sides.Left) | (i == treads - 1 ? 0 : Sides.Back));
            }
        }
        m.Mesh.Footprint = new(hw + (stairs && blocks > 1 ? 1 : 0), hd);
        return m.Mesh;
    }

    /// <summary>
    /// A barn: weatherboards on a stone foot, a cart door high enough for a loaded wagon, thatch or tiles.
    /// </summary>
    public static KitMesh Barn(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("barn", seed, lod);
        float w = Draw(rng, 11, 16), d = Draw(rng, 7, 8.6f), h = Draw(rng, 3.2f, 3.9f), rise = d / 2 * Draw(rng, 1.1f, 1.3f);
        bool thatch = Chance(rng, 0.55f), porch = Chance(rng, 0.5f), hipped = Chance(rng, 0.35f);
        uint oak = Choose(rng, [White, Rgb(0.78f, 0.68f, 0.60f), Rgb(0.55f, 0.48f, 0.44f), Rgb(0.90f, 0.52f, 0.42f)]), stone = Stone(rng);
        uint cover = thatch ? Reed(rng) : Tiles(rng);
        KitMaterial roof = thatch ? KitMaterial.Thatch : KitMaterial.RoofTile;
        float hw = w / 2, hd = d / 2, plinth = 0.55f;
        var gate = new Opening(0, 0, 3.2f, 3.0f, Head.Flat, Fill.Door) { FrameTint = Times(oak, 0.8f), Tint = Times(oak, 0.85f), Frame = 0.2f, Depth = 0.12f, Landmark = true };
        var hatch = new Opening(0, h + rise * 0.18f, 1.2f, 1.3f, Head.Flat, Fill.Boards) { FrameTint = Times(oak, 0.8f), Tint = Times(oak, 0.8f), Frame = 0.12f, Depth = 0.08f };
        var slit = new Opening(0, 1.6f, 0.16f, 0.9f, Head.Flat, Fill.Dark) { Frame = 0, Depth = 0.1f };
        Shell(m, hw, hd, h, hipped ? 0 : rise, true, KitMaterial.Planks, oak, s => s switch
        {
            0 => porch ? [] : [gate],
            2 => [slit with { X = -w * 0.3f }, slit with { X = w * 0.3f }],
            1 => hipped ? [] : [hatch],
            _ => []
        });
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd);
            float half = s % 2 == 0 ? hw : hd, reach = half + (s % 2 == 0 ? 0.12f : 0);
            if (!m.Far)
            {
                bool open = s == 0;
                if (open)
                {
                    m.Slab(f, KitMaterial.Rubble, stone, -reach, -1.85f, 0, plinth, 0.12f);
                    m.Slab(f, KitMaterial.Rubble, stone, 1.85f, reach, 0, plinth, 0.12f);
                }
                else m.Slab(f, KitMaterial.Rubble, stone, -reach, reach, 0, plinth, 0.12f);
            }
            if (!m.Near) continue;
            int bays = s % 2 == 0 ? 5 : 2;
            for (int i = 0; i <= bays; i++)
            {
                float x = Math.Clamp(-half + 2 * half * i / bays, -half + 0.12f, half - 0.12f);
                if (s == 0 && MathF.Abs(x) < 1.95f) continue;
                m.Bar(f, Times(oak, 0.85f), x, plinth, x, h, 0.22f, 0.07f);
            }
            m.Bar(f, Times(oak, 0.85f), -half, h - 0.12f, half, h - 0.12f, 0.22f, 0.085f, true);
        }
        using (m.At(0, 0, 0, QuarterTurn))
        {
            if (hipped) m.Hip(roof, cover, d, w, h, rise, 0.45f, thatch ? 0.36f : 0.14f);
            else
                m.Roof(new RoofPlan(d, -hw, hw, h, rise)
                {
                    Material = roof, Tint = cover, EdgeTint = oak, Thick = thatch ? 0.32f : 0.13f, Eave = 0.45f, Undercut = thatch ? 0.12f : 0, Sag = 0.16f, Along = 6, Up = thatch ? 3 : 2,
                    GableMaterial = KitMaterial.Planks, GableTint = oak, VergeFront = 0.35f, VergeBack = 0.35f
                });
        }
        if (porch)
        {
            // A gabled porch, so that a wagon can be unloaded in the dry.
            float pw = 4.4f, reach = 1.9f, ph = 3.4f, pr = pw / 2 * (rise / hd) * 0.85f, back = Math.Min(hd, (ph + pr - h) / (rise / hd) + 1.2f);
            using var _ = m.At(0, 0, hd + reach);
            m.Gable(new Facade(Vector3.Zero, Vector3.UnitX), pw, ph, pr, [gate], KitMaterial.Planks, oak);
            m.Wall(Facade.Around(1, -pw / 2, pw / 2, -reach - back, 0), reach + back, ph, [], KitMaterial.Planks, oak);
            m.Wall(Facade.Around(3, -pw / 2, pw / 2, -reach - back, 0), reach + back, ph, [], KitMaterial.Planks, oak);
            m.Roof(new RoofPlan(pw, -reach - back, 0, ph, pr)
            {
                Material = roof, Tint = cover, EdgeTint = oak, Thick = thatch ? 0.3f : 0.12f, Eave = 0.35f, VergeFront = 0.35f, VergeBack = 0, Along = 1, Up = 2, GableMaterial = KitMaterial.Planks, GableTint = oak
            });
        }
        m.Mesh.Footprint = new(hw, hd + (porch ? 1.9f : 0));
        return m.Mesh;
    }

    /// <summary>
    /// A smithy: a stone workshop open to the street under a wide roof on posts, the forge glowing at the
    /// back, the anvil on its block, the trough beside it.
    /// </summary>
    public static KitMesh Smithy(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("smithy", seed, lod);
        float w = Draw(rng, 7, 8.8f), d = Draw(rng, 5, 6), h = Draw(rng, 2.7f, 3.0f), side = Chance(rng, 0.5f) ? 1 : -1;
        float open = Draw(rng, 3.0f, 3.8f), rise = (d + open) / 2 * 0.8f;
        uint stone = Stone(rng), oak = Oak(rng), tiles = Tiles(rng), paint = Paint(rng);
        int n = seed & 0xFFFF, cover = n % 4;
        rise *= 0.85f + 0.15f * (n / 2 % 3);
        KitMaterial wall = (n % 5) switch { 1 => KitMaterial.Brick, 2 => KitMaterial.Planks, 3 => KitMaterial.Plaster, _ => KitMaterial.Rubble };
        if (wall != KitMaterial.Rubble) stone = wall == KitMaterial.Brick ? Rgb(0.98f, 0.92f, 0.88f) : wall == KitMaterial.Planks ? Times(oak, 1.15f) : Limewash(rng);
        KitMaterial roof = cover switch { 1 => KitMaterial.Slate, 3 => KitMaterial.Thatch, _ => KitMaterial.RoofTile };
        tiles = cover switch { 1 => Stone(rng), 2 => Times(tiles, 0.62f), 3 => Reed(rng), _ => tiles };
        float hw = w / 2, total = d + open, hd = total / 2, inner = hd - open;
        // The closed half stands at the back; the roof runs on over the yard in front.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, inner);
            if (s == 0)
                m.Wall(f, w, h + 0.3f, [new Opening(-side * w * 0.27f, 0, 1.0f, Door, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak }], wall, stone);
            else if (s == 2) m.Wall(f, w, h, Row(2, w, new Opening(0, 1.1f, 0.8f, 0.9f) { FrameTint = oak }), wall, stone);
            else
            {
                // The side walls carry the gable of the whole roof, open yard included.
                bool right = s == 1;
                float a = d / 2, slope = rise / hd, apex = right ? a - hd : hd - a;
                // Along the facade, the ridge stands above the middle of the whole depth.
                float mid = right ? -(0 - (-hd + inner) / 2) : (0 - (-hd + inner) / 2);
                float High(float x) => h + rise - MathF.Abs(x - mid) * slope;
                Vector2[] shape = MathF.Abs(mid) < a - 0.01f
                    ? [new(-a, 0), new(a, 0), new(a, High(a)), new(mid, High(mid)), new(-a, High(-a))]
                    : [new(-a, 0), new(a, 0), new(a, High(a)), new(-a, High(-a))];
                m.Wall(f, shape, [new Opening(0, 1.1f, 0.8f, 0.9f) { FrameTint = oak }], wall, stone, false);
            }
        }
        // Above the front wall up to the roof, boards.
        {
            var f = new Facade(new(0, 0, inner), Vector3.UnitX);
            float top = h + rise * (1 - MathF.Abs(inner) / hd) + 0.05f;
            m.Quad(KitMaterial.Planks, Times(oak, 0.8f), f.At(-hw, h + 0.3f), f.At(hw, h + 0.3f), f.At(hw, top), f.At(-hw, top));
        }
        using (m.At(0, 0, 0, QuarterTurn))
            m.Roof(new RoofPlan(total, -hw, hw, h, rise)
            {
                Material = roof, Tint = tiles, EdgeTint = oak, Eave = 0.4f, Sag = 0.1f, Thick = cover == 3 ? 0.3f : 0.12f, GableMaterial = KitMaterial.Planks, GableTint = Times(oak, 0.9f)
            });
        // Posts and braces along the open front.
        int posts = 3;
        for (int i = 0; i < posts; i++)
        {
            float x = -hw + 0.15f + (w - 0.3f) * i / (posts - 1);
            m.Block(KitMaterial.Timber, oak, x, 0, hd - 0.16f, 0.24f, h, 0.24f, Sides.Bottom | Sides.Top);
            if (!m.Near) continue;
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                if (i + t >= 0 && i + t < posts) m.Beam(KitMaterial.Timber, oak, new(x, h - 0.95f, hd - 0.16f), new(x + t * 0.85f, h - 0.12f, hd - 0.16f), 0.13f, 0.13f, false);
        }
        if (!m.Far)
        {
            m.Block(KitMaterial.Timber, oak, 0, h - 0.26f, hd - 0.16f, w, 0.26f, 0.2f, Sides.None, Vector3.UnitX);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Block(KitMaterial.Timber, oak, s * (hw - 0.15f), h - 0.25f, inner + open / 2, 0.2f, 0.24f, open - 0.3f, Sides.None, Vector3.UnitZ);
        }
        // The forge against the wall, its hood running into the chimney.
        float fx = side * w * 0.22f;
        if (!m.Far)
        {
            m.Block(KitMaterial.Brick, Rgb(0.8f, 0.75f, 0.72f), fx, 0, inner + 0.65f, 1.8f, 0.85f, 1.25f);
            m.Block(KitMaterial.Iron, Rgb(0.5f, 0.3f, 0.2f), fx, 0.85f, inner + 0.68f, 1.2f, 0.09f, 0.75f);
            using (m.At(fx, 1.85f, inner + 0.6f)) m.Taper(KitMaterial.Brick, Rgb(0.75f, 0.7f, 0.68f), 0, 0, 0, 1.8f, 1.25f, 0.85f, 0.75f, 1.0f, false, true);
        }
        m.Anchor("torch", new(fx, 1.0f, inner + 0.7f), Vector3.UnitZ);
        Chimney(m, fx, inner + 0.55f, m.Far ? h : 2.8f, h + rise + 1.0f, 0.85f, 0.75f, KitMaterial.Brick, Rgb(0.9f, 0.85f, 0.82f));
        if (m.Near)
        {
            // Anvil on an oak block, trough, and a rack of iron.
            float ax = -side * 0.5f, az = inner + open * 0.55f;
            m.Lathe(KitMaterial.Timber, oak, ax, az, 8, [new(0.3f, 0), new(0.28f, 0.55f), new(0.02f, 0.55f)]);
            m.Block(KitMaterial.Iron, White, ax, 0.55f, az, 0.24f, 0.1f, 0.2f);
            m.Block(KitMaterial.Iron, White, ax, 0.65f, az, 0.14f, 0.08f, 0.12f);
            m.Block(KitMaterial.Iron, White, ax, 0.73f, az, 0.5f, 0.12f, 0.17f, Sides.None);
            m.Beam(KitMaterial.Iron, White, new(ax + 0.25f, 0.81f, az), new(ax + 0.47f, 0.83f, az), 0.09f, 0.07f);
            float tx = -side * (hw - 0.9f), tz = hd - 1.0f;
            m.Block(KitMaterial.Planks, oak, tx, 0, tz, 1.3f, 0.5f, 0.55f, Sides.Bottom, Vector3.UnitX);
            m.Block(KitMaterial.Glass, Rgb(0.8f, 0.9f, 0.9f), tx, 0.44f, tz, 1.15f, 0.07f, 0.4f);
            for (int i = 0; i < 5; i++)
                m.Beam(KitMaterial.Iron, White, new(side * (hw - 0.5f - i * 0.16f), -0.03f, inner + 0.5f), new(side * (hw - 0.5f - i * 0.16f), 1.5f + i % 3 * 0.25f, inner + 0.03f), 0.035f, 0.035f);
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>
    /// An inn: the widest house in the street, with an arch for carts, one or two rows of guest rooms over
    /// it, framed and jettied or plain, a painted sign on an iron bracket and lanterns by the door.
    /// </summary>
    public static KitMesh Inn(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("inn", seed, lod);
        float w = Draw(rng, 12.5f, 15.5f), d = Draw(rng, 8, 9.5f), reach = Draw(rng, 0.35f, 0.5f), side = Chance(rng, 0.5f) ? 1 : -1;
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), tiles = Tiles(rng), paint = Paint(rng), dye = Dye(rng);
        int style = rng.NextInt(4);
        bool plastered = Chance(rng, 0.4f);
        int n = seed & 0xFFFF, cover = n / 2 % 4, floors = n % 6 == 5 ? 2 : 1;
        // Every third is of one piece from the ground to the eaves, and those may have a hipped roof.
        bool plain = n % 3 == 2, hipped = plain && n % 2 == 0, thatch = cover == 3;
        if (plain) reach = 0;
        KitMaterial street = plain && n % 4 == 1 ? KitMaterial.Brick : plastered ? KitMaterial.Plaster : KitMaterial.Rubble, upper = plain ? street : KitMaterial.Plaster;
        uint streetTint = street == KitMaterial.Brick ? White : plastered ? lime : stone, upperTint = plain ? streetTint : m.Far ? Distant(lime, oak) : lime;
        float hw = w / 2, hd = d / 2, h0 = 3.3f, h1 = 2.6f, front = hd + reach, archX = side * (hw - 2.3f), top = h0 + floors * h1;
        KitMaterial roof = cover switch { 1 => KitMaterial.Slate, 3 => KitMaterial.Thatch, _ => KitMaterial.RoofTile };
        tiles = cover switch { 1 => stone, 2 => Times(tiles, 0.62f), 3 => Reed(rng), _ => tiles };

        var glass = new Opening(0, 1.0f, 1.05f, 1.2f) { FrameTint = oak, Uprights = 2 };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd);
            List<Opening> holes = [];
            if (s == 0)
            {
                holes.Add(new Opening(archX, 0, 2.9f, 2.95f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = 0.3f, Depth = 0.7f, Tint = oak, Landmark = true });
                float doorX = -side * 0.4f;
                holes.Add(new Opening(doorX, 0, 1.15f, Door, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak, Frame = 0.16f, Depth = 0.25f });
                float from = -side * 1.4f, to = -side * hw;
                for (int i = 0; i < 2; i++) holes.Add(glass with { X = from + (to - from) * (i + 0.5f) / 2, W = 1.3f, Shutters = 0, Sill = true });
                Step(m, doorX, hd, 1.6f, stone);
                m.Anchor("torch", f.At(doorX + side * 1.0f, 2.05f, 0.25f), f.Out);
                if (m.Near)
                {
                    Vector3 lamp = f.At(doorX + side * 1.0f, 2.05f, 0.25f);
                    m.Block(KitMaterial.Glass, Rgb(1, 0.95f, 0.8f), lamp.X, lamp.Y - 0.14f, lamp.Z, 0.16f, 0.26f, 0.16f, Sides.None);
                    m.Block(KitMaterial.Iron, White, lamp.X, lamp.Y + 0.12f, lamp.Z, 0.22f, 0.05f, 0.22f, Sides.None);
                    m.Beam(KitMaterial.Iron, White, new(lamp.X, lamp.Y + 0.2f, hd - 0.02f), new(lamp.X, lamp.Y + 0.2f, lamp.Z + 0.05f), 0.04f, 0.04f);
                }
            }
            else holes = Row(s == 2 ? 5 : 3, s == 2 ? w : d, glass with { W = 0.8f, Uprights = 1 });
            m.Wall(f, s % 2 == 0 ? w : d, h0, holes, street, streetTint);
        }
        if (!plain) Jetty(m, -hw, hw, hd, front, h0, oak, 5);
        float deep = front + hd, middle = (front - hd) / 2, rise = deep / 2 * (hipped ? 0.95f : 1.12f);
        for (int k = 0; k < 4 * floors; k++)
        {
            int s = k % 4;
            Facade f = Facade.Around(s, -hw, hw, -hd, front, h0 + k / 4 * h1);
            float wide = s % 2 == 0 ? w : deep;
            int bays = s % 2 == 0 ? 7 : 4;
            var holes = new List<Opening>();
            for (int i = 0; i < bays; i++)
                if (s == 0 ? i % 2 == 0 || i == 3 : i % 2 == 1) holes.Add(glass with { X = wide * ((i + 0.5f) / bays - 0.5f), Y = 0.9f, H = 1.1f, W = 0.95f });
            if (s % 2 == 1 && !hipped && k / 4 == floors - 1)
            {
                holes.Add(glass with { X = 0, Y = h1 + 0.5f, W = 0.8f, H = 1.0f, Uprights = 1 });
                m.Gable(f, wide, h1, rise, holes, upper, upperTint);
                if (!plain) GableFraming(m, f, wide, h1, rise, oak);
            }
            else m.Wall(f, wide, h1, holes, upper, upperTint);
            if (!plain) Framing(m, f, wide, h1, holes, bays, s == 0 ? style : 1, oak, false, s != 0);
        }
        if (!plain) CornerPosts(m, -hw, hw, -hd, front, h0, h1, oak);
        var plan = new RoofPlan(deep, -hw, hw, top, rise)
        {
            Material = roof, Tint = tiles, EdgeTint = oak, Eave = 0.42f, Sag = 0.14f, Along = 6, GableMaterial = upper, GableTint = upperTint, VergeFront = 0.3f, VergeBack = 0.3f,
            Thick = thatch ? 0.32f : 0.12f, Undercut = thatch ? 0.12f : 0
        };
        using (m.At(0, 0, middle, QuarterTurn))
            if (hipped) m.Hip(roof, tiles, deep, w, top, rise, 0.42f, thatch ? 0.34f : 0.14f);
            else m.Roof(plan);
        float slope = rise / (deep / 2), set = 0.8f;
        int lights = floors > 1 ? 0 : hipped ? 2 : 3 - n / 3 % 3;
        for (int i = 0; i < lights; i++) Dormer(m, w * (i - (lights - 1) * 0.5f) * 0.29f, front - set, top + set * slope + (thatch ? 0.3f : 0.12f), slope, 1.45f, 1.2f, KitMaterial.Plaster, lime, oak, plan with { Thick = 0.12f, Undercut = 0 });
        float ridge = top + rise;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            Chimney(m, s * hw * (hipped ? 0.3f : 0.62f), middle - 0.6f, ridge - 1.6f, ridge + 0.9f, 1.0f, 0.7f, KitMaterial.Brick, Rgb(0.95f, 0.9f, 0.86f));

        // The sign, hung out over the street at right angles to the wall.
        float signX = -side * 1.55f, signY = h0 + 0.1f, signZ = front;
        if (!m.Far)
        {
            m.Beam(KitMaterial.Iron, White, new(signX, signY + 1.25f, signZ - 0.05f), new(signX, signY + 1.25f, signZ + 1.35f), 0.05f, 0.05f);
            if (m.Near)
            {
                m.Beam(KitMaterial.Iron, White, new(signX, signY + 0.65f, signZ - 0.02f), new(signX, signY + 1.22f, signZ + 0.75f), 0.035f, 0.035f);
                foreach (float z in (ReadOnlySpan<float>)[0.45f, 1.15f])
                    m.Beam(KitMaterial.Iron, White, new(signX, signY + 1.23f, signZ + z), new(signX, signY + 1.02f, signZ + z), 0.02f, 0.02f, false);
            }
            m.Box(KitMaterial.Planks, dye, new(signX - 0.035f, signY + 0.28f, signZ + 0.35f), new(signX + 0.035f, signY + 1.03f, signZ + 1.25f), Sides.None);
            if (m.Near)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Whatever the device was, from the street it is a pale shape on a painted board.
                    var f = new Facade(new(signX + s * 0.036f, signY + 0.655f, signZ + 0.8f), -Vector3.UnitZ * s);
                    m.Poly(KitMaterial.Cloth, Rgb(0.98f, 0.86f, 0.52f), [f.At(0, -0.27f, 0.006f), f.At(0.27f, 0.02f, 0.006f), f.At(0.17f, 0.25f, 0.006f), f.At(-0.17f, 0.25f, 0.006f), f.At(-0.27f, 0.02f, 0.006f)]);
                }
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    /// <summary>
    /// A warehouse for a harbour or a river front: tall and narrow, loading doors one above the other in
    /// the gable, and a hoist beam under the ridge. The gable faces the water, +z.
    /// </summary>
    public static KitMesh Warehouse(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("warehouse", seed, lod);
        float w = Draw(rng, 7.5f, 10), d = Draw(rng, 12, 17), rise = w / 2 * Draw(rng, 1.2f, 1.5f);
        int floors = 2 + rng.NextInt(3), kind = rng.NextInt(3);
        KitMaterial wall = kind switch { 0 => KitMaterial.Brick, 1 => KitMaterial.Rubble, _ => KitMaterial.Planks };
        uint oak = Oak(rng), stone = Stone(rng), tiles = Tiles(rng), paint = Paint(rng);
        uint tint = kind == 0 ? Rgb(1, 0.94f, 0.9f) : kind == 1 ? stone : Choose(rng, [White, Rgb(0.62f, 0.54f, 0.50f), Rgb(0.92f, 0.50f, 0.40f), Rgb(0.95f, 0.80f, 0.56f)]);
        bool stepped = kind == 0 && Chance(rng, 0.6f);
        const float h = 2.75f;
        float hw = w / 2, hd = d / 2, top = h * floors;
        KitMaterial frame = kind == 2 ? KitMaterial.Timber : KitMaterial.Ashlar;
        uint frameTint = kind == 2 ? oak : stone;
        var light = new Opening(0, 1.2f, 0.72f, 0.9f, kind == 2 ? Head.Flat : Head.Round) { FrameMaterial = frame, FrameTint = frameTint, Frame = 0.12f, Depth = 0.2f, Shutters = kind == 2 ? paint : 0 };

        for (int k = 0; k < 4; k++)
        {
            Facade f = Facade.Around(k, -hw, hw, -hd, hd);
            var holes = new List<Opening>();
            for (int floor = 0; floor < floors; floor++)
            {
                float y = floor * h;
                if (k == 0)
                {
                    holes.Add(new Opening(0, y + (floor == 0 ? 0 : 0.25f), floor == 0 ? 2.3f : 1.45f, floor == 0 ? 2.45f : 1.95f, floor == 0 && kind != 2 ? Head.Round : Head.Flat, Fill.Door)
                    {
                        FrameMaterial = frame, FrameTint = frameTint, Frame = 0.18f, Depth = 0.28f, Tint = paint, Landmark = true
                    });
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) holes.Add(light with { X = s * w * 0.33f, Y = y + 1.1f });
                }
                else if (k == 2) holes.AddRange(Row(3, w, light with { Y = y + 1.1f, Shutters = 0 }));
                else holes.AddRange(Row(4, d, light with { Y = y + 1.1f, Shutters = 0 }));
            }
            if (k == 0) holes.Add(new Opening(0, top + 0.35f, 1.3f, 1.75f, Head.Flat, Fill.Door) { FrameMaterial = frame, FrameTint = frameTint, Frame = 0.16f, Depth = 0.25f, Tint = paint });
            if (k % 2 == 0) m.Gable(f, w, top, rise, holes, wall, tint);
            else m.Wall(f, d, top, holes, wall, tint);
            if (m.Near && kind == 2)
            {
                float half = k % 2 == 0 ? hw : hd;
                for (int floor = 1; floor <= floors; floor++) m.Bar(f, oak, -half, floor * h - 0.05f, half, floor * h - 0.05f, 0.22f, 0.06f, true);
            }
        }
        if (stepped)
        {
            using (m.At(0, 0, hd)) StepGable(m, w, top, rise, 4, 0.4f, wall, tint, stone);
            using (m.At(0, 0, -hd, MathF.PI)) StepGable(m, w, top, rise, 4, 0.4f, wall, tint, stone);
        }
        m.Roof(new RoofPlan(w, stepped ? -hd + 0.2f : -hd, stepped ? hd - 0.2f : hd, top, rise)
        {
            Tint = tiles, EdgeTint = oak, Eave = 0.3f, VergeFront = stepped ? 0 : 0.4f, VergeBack = stepped ? 0 : 0.25f, Sag = stepped ? 0 : 0.1f, GableMaterial = wall, GableTint = tint
        });
        // The hoist: beam, block, rope and a bale on its way up.
        float beamY = top + rise * 0.72f;
        if (!m.Far)
        {
            m.Beam(KitMaterial.Timber, oak, new(0, beamY, hd - 0.1f), new(0, beamY, hd + 1.5f), 0.2f, 0.24f);
            if (m.Near)
            {
                float hang = beamY * 0.55f;
                m.Beam(KitMaterial.Timber, oak, new(0, beamY - 0.9f, hd - 0.02f), new(0, beamY - 0.1f, hd + 0.9f), 0.12f, 0.12f, false);
                m.Block(KitMaterial.Iron, White, 0, beamY - 0.42f, hd + 1.25f, 0.14f, 0.3f, 0.2f, Sides.None);
                m.Beam(KitMaterial.Rope, White, new(0, beamY - 0.4f, hd + 1.25f), new(0, hang + 0.7f, hd + 1.25f), 0.04f, 0.04f, false);
                m.Block(KitMaterial.Planks, Rgb(0.95f, 0.88f, 0.78f), 0, hang, hd + 1.25f, 0.8f, 0.7f, 0.65f, Sides.None);
            }
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }
}
