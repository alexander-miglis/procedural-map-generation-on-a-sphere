// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where people live, store and work.
public static partial class Architecture
{
    private const float QuarterTurn = MathF.PI / 2;

    // ---- Parts shared by the houses ---------------------------------------------------------------

    /// <summary>
    /// A chimney stack with its smoke. It starts inside the roof, so its foot needs no care.
    /// </summary>
    private static void Chimney(Mason m, float x, float z, float foot, float top, float w, float d, KitMaterial material, uint tint)
    {
        if (m.Far)
        {
            m.Block(material, Times(tint, 0.85f), x, foot, z, w, top - foot, d);
            m.Anchor("chimney", new(x, top + 0.3f, z), Vector3.UnitY);
            return;
        }
        m.Block(material, tint, x, foot, z, w, top - foot - 0.3f, d, Sides.Bottom | Sides.Top);
        m.Block(material, Times(tint, 0.9f), x, top - 0.3f, z, w + 0.16f, 0.2f, d + 0.16f, Sides.None);
        m.Block(material, tint, x, top - 0.1f, z, w * 0.9f, 0.1f, d * 0.9f);
        // The flue: a dark patch a little above the cap reads as a hole.
        if (m.Near)
            m.Block(KitMaterial.Brick, Rgb(0.7f, 0.62f, 0.6f), x, top, z, Math.Min(w, d) * 0.45f, 0.28f, Math.Min(w, d) * 0.45f);
        m.Anchor("chimney", new(x, top + 0.3f, z), Vector3.UnitY);
    }

    /// <summary>A little gabled window standing on a roof that falls towards +z.</summary>
    /// <param name="front">Where its face stands.</param>
    /// <param name="foot">Height of the roof's surface there.</param>
    /// <param name="slope">How steep the big roof is.</param>
    private static void Dormer(Mason m, float x, float front, float foot, float slope, float width, float height,
                               KitMaterial wall, uint wallTint, uint oak, RoofPlan like)
    {
        if (m.Far)
        {
            m.Anchor("window", new(x, foot + 0.2f + (height - 0.38f) / 2, front + 0.02f), Vector3.UnitZ);
            return;
        }
        float rise = width * 0.55f, deep = (height + rise) / slope + 0.35f;
        using var _ = m.At(x, foot - 0.12f, front);
        var window = new Opening(0, 0.32f, width - 0.5f, height - 0.38f) { Frame = 0.09f, FrameTint = oak, Depth = 0.1f, Uprights = 1, Levels = 1 };
        m.Gable(new Facade(Vector3.Zero, Vector3.UnitX), width, height, rise, [window], wall, wallTint);
        float side = m.Near ? 1 : 0.95f;
        m.Wall(Facade.Around(1, -width / 2, width / 2, -deep, 0), deep, height, [], wall, Times(wallTint, side));
        m.Wall(Facade.Around(3, -width / 2, width / 2, -deep, 0), deep, height, [], wall, Times(wallTint, side));
        m.Roof(new RoofPlan(width, -deep, 0, height, rise)
        {
            Material = like.Material, Tint = like.Tint, EdgeTint = oak, Eave = 0.14f, VergeFront = 0.16f, VergeBack = 0, Thick = 0.07f, Along = 1, Up = 1
        });
    }

    /// <summary>
    /// The timber frame on the face of one storey: sill and plate, posts between the bays, rails around
    /// the windows, and braces in the panels that have room for one.
    /// </summary>
    /// <param name="style">0 close studs, 1 long braces, 2 saltires, 3 a mixture as the carpenter felt.</param>
    /// <param name="corners">Whether to draw the posts at the ends, for a house whose sides are blank.</param>
    /// <param name="flat">Draw the timbers as flat bands, for the sides nobody walks past.</param>
    private static void Framing(Mason m, in Facade f, float w, float h, IReadOnlyList<Opening> openings, int bays, int style, uint oak, bool corners, bool flat = false)
    {
        if (m.Far) return;
        float half = w / 2;
        Facade face = f;
        void Strip(float x0, float y0, float x1, float y1, float width, float proud, bool ends = false) =>
            m.Bar(face, oak, x0, y0, x1, y1, width, proud, ends, KitMaterial.Timber, flat);
        // The window in the gable above belongs to the gable's own timbers.
        openings = openings.Where(o => o.Y < h).ToList();
        Strip(-half, 0.11f, half, 0.11f, 0.22f, 0.07f, corners);
        // Upstairs the sill beam is seen from underneath.
        if (m.Middle && f.Origin.Y > 0.5f) m.Quad(KitMaterial.Timber, Times(oak, 0.7f), f.At(-half, 0), f.At(half, 0), f.At(half, 0, 0.042f), f.At(-half, 0, 0.042f), f.Right);
        Strip(-half, h - 0.1f, half, h - 0.1f, 0.2f, 0.075f, corners);
        for (int i = corners ? 0 : 1; i <= (corners ? bays : bays - 1); i++)
        {
            float inset = 0.104f, x = Math.Clamp(-half + w * i / bays, -half + inset, half - inset);
            // Where a window or a door is in the way the post stops at its frame.
            float from = 0.22f;
            foreach (Opening o in openings.Where(o => x > o.Left - 0.16f && x < o.Right + 0.16f).OrderBy(o => o.Y))
            {
                if (o.Y - 0.1f > from) Strip(x, from, x, o.Y - 0.1f, 0.18f, 0.06f);
                from = o.Top + 0.1f;
            }
            bool end = i == 0 || i == bays;
            Strip(x, from, x, h - 0.2f, end ? 0.2f : 0.18f, end ? 0.082f : 0.06f);
            if (end && m.Middle)
            {
                // The end of a row is seen from the side, where a board that floats before the wall would show it.
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float edge = x + t * 0.1f;
                    Vector3 a = f.At(edge, from), b = f.At(edge, from, 0.049f), c = f.At(edge, h - 0.2f, 0.049f), d = f.At(edge, h - 0.2f);
                    if (t < 0) m.Quad(KitMaterial.Timber, oak, a, b, c, d); else m.Quad(KitMaterial.Timber, oak, b, a, d, c);
                }
            }
        }
        for (int i = 0; i < bays; i++)
        {
            float x0 = -half + w * i / bays + 0.09f, x1 = -half + w * (i + 1) / bays - 0.09f, middle = (x0 + x1) / 2;
            Opening? window = null;
            foreach (Opening o in openings) if (o.Left < x1 - 0.05f && o.Right > x0 + 0.05f) window = o;
            int look = style == 3 ? m.Trim.NextInt(3) : style;
            if (window is { } hole)
            {
                if (hole.Y < 0.5f) continue;
                float rail = hole.Y - 0.18f;
                Strip(x0, rail, x1, rail, 0.14f, 0.052f);
                if (m.Near && hole.Top < h - 0.45f) Strip(x0, hole.Top + 0.17f, x1, hole.Top + 0.17f, 0.12f, 0.05f);
                if (m.Near) Panel(x0, x1, 0.22f, rail - 0.07f, look);
                continue;
            }
            float waist = h * 0.52f;
            if (look == 0)
            {
                Strip(middle, 0.22f, middle, h - 0.2f, 0.15f, 0.048f);
                continue;
            }
            Strip(x0, waist, x1, waist, 0.15f, 0.05f);
            if (look == 1)
            {
                // One long brace, leaning towards the nearer corner of the house.
                bool left = middle < 0;
                Strip(left ? x0 : x1, h - 0.45f, left ? x1 : x0, 0.24f, 0.15f, 0.042f);
            }
            else if (m.Near)
            {
                Panel(x0, x1, 0.22f, waist - 0.07f, 2);
                Panel(x0, x1, waist + 0.07f, h - 0.2f, 1);
            }
        }

        void Panel(float x0, float x1, float y0, float y1, int look)
        {
            if (y1 - y0 < 0.25f) return;
            float inset = 0.05f;
            // A brace in a long low panel would lie almost flat and hold nothing up.
            if (x1 - x0 > 2 * (y1 - y0)) look = 0;
            if (look == 0)
            {
                int studs = Math.Max(1, (int)MathF.Round((x1 - x0) / 0.5f) - 1);
                for (int k = 1; k <= studs; k++)
                {
                    float x = x0 + (x1 - x0) * k / (studs + 1);
                    Strip(x, y0, x, y1, 0.13f, 0.04f);
                }
                return;
            }
            Strip(x0 + inset, y0 + 0.02f, x1 - inset, y1 - 0.02f, 0.12f, 0.038f);
            if (look == 2) Strip(x0 + inset, y1 - 0.02f, x1 - inset, y0 + 0.02f, 0.12f, 0.031f);
        }
    }

    /// <summary>The timbers of a gable: rafters, collar, and struts between them.</summary>
    private static void GableFraming(Mason m, in Facade f, float w, float h, float rise, uint oak)
    {
        if (m.Far) return;
        float half = w / 2, slope = rise / half, slant = 0.1f * MathF.Sqrt(1 + slope * slope);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Bar(f, oak, s * (half - 0.05f), h - slant + 0.05f * slope, s * 0.03f, h + rise - slant - 0.03f * slope, 0.19f, s > 0 ? 0.064f : 0.069f);
        float collar = h + rise * 0.56f, reach = half * 0.44f - 0.12f;
        m.Bar(f, oak, -reach, collar, reach, collar, 0.16f, 0.055f);
        if (!m.Near) return;
        m.Bar(f, oak, 0, collar + 0.08f, 0, h + rise - 0.45f, 0.15f, 0.05f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float foot = half * 0.62f;
            m.Bar(f, oak, s * foot, h, s * foot, h + rise * 0.38f - 0.22f, 0.15f, 0.05f);
            // Posts beside the attic window, up to the collar.
            m.Bar(f, oak, s * Math.Min(0.58f, reach), h, s * Math.Min(0.58f, reach), collar - 0.08f, 0.13f, 0.044f);
        }
    }

    /// <summary>The four corner posts of a framed storey, shared by the faces on either side of them.</summary>
    private static void CornerPosts(Mason m, float x0, float x1, float z0, float z1, float y, float h, uint oak)
    {
        if (m.Far) return;
        const float inside = 0.2f, proud = 0.086f;
        // They hang a little below the floor they stand on, clear of the boards under it.
        Sides skip = Sides.Top;
        if (y > 0.05f) y -= 0.02f;
        else (h, skip) = (h - 0.02f, skip | Sides.Bottom);
        m.Box(KitMaterial.Timber, oak, new(x1 - inside, y, z1 - inside), new(x1 + proud, y + h, z1 + proud), skip);
        m.Box(KitMaterial.Timber, oak, new(x0 - proud, y, z1 - inside), new(x0 + inside, y + h, z1 + proud), skip);
        m.Box(KitMaterial.Timber, oak, new(x1 - inside, y, z0 - proud), new(x1 + proud, y + h, z0 + inside), skip);
        m.Box(KitMaterial.Timber, oak, new(x0 - proud, y, z0 - proud), new(x0 + inside, y + h, z0 + inside), skip);
    }

    /// <summary>
    /// The underside of an upper floor that reaches out over the street: boards, the ends of the joists,
    /// and brackets from the wall below.
    /// </summary>
    private static void Jetty(Mason m, float x0, float x1, float z0, float z1, float y, uint oak, int brackets)
    {
        if (z1 - z0 < 0.02f) return;
        m.Quad(KitMaterial.Planks, Times(oak, 0.8f), new(x0, y, z0 - 0.05f), new(x1, y, z0 - 0.05f), new(x1, y, z1), new(x0, y, z1), Vector3.UnitX);
        if (!m.Near) return;
        int joists = Math.Max(3, (int)MathF.Round((x1 - x0) / 0.62f));
        for (int i = 0; i < joists; i++)
        {
            float x = x0 + 0.12f + (x1 - x0 - 0.24f) * i / (joists - 1);
            m.Box(KitMaterial.Timber, oak, new(x - 0.07f, y - 0.17f, z0 - 0.02f), new(x + 0.07f, y + 0.002f, z1 + 0.035f), Sides.Top | Sides.Back, Vector3.UnitZ);
        }
        for (int i = 0; i < brackets; i++)
        {
            float x = x0 + 0.14f + (x1 - x0 - 0.28f) * i / Math.Max(1, brackets - 1);
            m.Beam(KitMaterial.Timber, Times(oak, 0.92f), new(x, y - 0.85f, z0 - 0.02f), new(x, y - 0.13f, z1 - 0.07f), 0.13f, 0.13f, false);
        }
    }

    /// <summary>A stone step before a door.</summary>
    private static void Step(Mason m, float x, float z, float width, uint stone)
    {
        if (m.Near) m.Block(KitMaterial.Ashlar, Times(stone, 0.9f), x, 0, z + 0.22f, width, 0.15f, 0.55f);
    }

    /// <summary>A pentice: a small lean-to roof on brackets over a door or a shop window.</summary>
    private static void Pentice(Mason m, float x0, float x1, float y, float z, float reach, KitMaterial material, uint tint, uint oak)
    {
        if (m.Far) return;
        float drop = reach * 0.55f, thick = 0.06f;
        Vector3 a = new(x0, y, z), b = new(x1, y, z), c = new(x1, y - drop, z + reach), d = new(x0, y - drop, z + reach), t = new(0, thick, 0);
        m.Quad(material, tint, d + t, c + t, b + t, a + t, a - d);
        m.Quad(KitMaterial.Planks, Times(oak, 0.8f), a, b, c, d, a - d);
        m.Quad(KitMaterial.Timber, oak, d, c, c + t, d + t, Vector3.UnitX);
        m.Quad(KitMaterial.Timber, oak, c, b, b + t, c + t, b - c);
        m.Quad(KitMaterial.Timber, oak, a, d, d + t, a + t, a - d);
        if (!m.Near) return;
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.1f, x1 - 0.1f])
            m.Beam(KitMaterial.Timber, oak, new(x, y - drop - 0.55f, z - 0.02f), new(x, y - drop + 0.02f, z + reach * 0.85f), 0.08f, 0.08f, false);
    }

    /// <summary>Evenly spaced windows along a wall.</summary>
    private static List<Opening> Row(int count, float wall, Opening like)
    {
        var row = new List<Opening>();
        for (int i = 0; i < count; i++) row.Add(like with { X = wall * ((i + 0.5f) / count - 0.5f) });
        return row;
    }

    // ---- Cottage ----------------------------------------------------------------------------------

    /// <summary>
    /// A villager's cottage: one low floor of daub, timber or field stone under a deep thatch.
    /// Door and long side to +z.
    /// </summary>
    public static KitMesh Cottage(int seed, int lod = Near)
    {
        var rng = new Rng(seed);
        var m = new Mason("cottage", seed, lod);
        float w = Draw(rng, 7.4f, 10.5f), d = Draw(rng, 4.6f, 5.7f), h = Draw(rng, 2.15f, 2.4f);
        float rise = d / 2 * Draw(rng, 1.15f, 1.4f), sag = Draw(rng, 0.06f, 0.22f);
        bool framed = Chance(rng, 0.5f), rubble = !framed && Chance(rng, 0.45f), hipped = Chance(rng, 0.4f), hearth = Chance(rng, 0.8f);
        float doorAt = Draw(rng, -0.18f, 0.18f) * w, side = Chance(rng, 0.5f) ? 1 : -1;
        bool shed = Chance(rng, 0.35f);
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), reed = Reed(rng), paint = Paint(rng);
        KitMaterial wall = rubble ? KitMaterial.Rubble : KitMaterial.Plaster;
        uint wallTint = rubble ? stone : framed && lod == Far ? Distant(lime, oak) : lime;
        float hw = w / 2, hd = d / 2;

        var glass = new Opening(0, 0.95f, 0.75f, 0.72f) { FrameTint = oak, Uprights = 1, Levels = 0, Sill = rubble, Shutters = Chance(rng, 0.6f) ? paint : 0 };
        var front = new List<Opening> { new(doorAt, 0, 0.95f, 1.85f, Head.Flat, Fill.Door) { Tint = paint, FrameTint = oak } };
        front.Add(glass with { X = (doorAt - hw) / 2 - 0.15f });
        front.Add(glass with { X = (doorAt + hw) / 2 + 0.15f });
        var back = new List<Opening> { glass with { X = w * 0.22f, Shutters = 0 } };
        var end = new List<Opening> { glass with { X = 0, Shutters = 0 } };

        int bays = Math.Max(4, (int)MathF.Round(w / 1.5f));
        for (int k = 0; k < 4; k++)
        {
            Facade f = Facade.Around(k, -hw, hw, -hd, hd);
            float wide = k % 2 == 0 ? w : d;
            bool stack = hearth && k == (side > 0 ? 1 : 3), leanTo = shed && k == (side > 0 ? 3 : 1);
            List<Opening> holes = k == 0 ? front : k == 2 ? back : stack || leanTo ? [] : end;
            if (k % 2 == 1 && !hipped) m.Gable(f, wide, h, rise, holes, wall, wallTint);
            else m.Wall(f, wide, h, holes, wall, wallTint);
            if (framed)
            {
                Framing(m, f, wide, h, holes, k % 2 == 0 ? bays : 3, 1, oak, false);
                if (k % 2 == 1 && !hipped) GableFraming(m, f, wide, h, rise, oak);
            }
        }
        if (framed) CornerPosts(m, -hw, hw, -hd, hd, 0, h, oak);
        Step(m, doorAt, hd, 1.3f, stone);

        using (m.At(0, 0, 0, QuarterTurn))
        {
            if (hipped) m.Hip(KitMaterial.Thatch, reed, d, w, h, rise, 0.45f, 0.38f);
            else
                m.Roof(new RoofPlan(d, -hw, hw, h, rise)
                {
                    Material = KitMaterial.Thatch, Tint = reed, Thick = 0.32f, Eave = 0.42f, Undercut = 0.14f, Sag = sag, Along = 6, Up = 3,
                    Kick = 0.1f, VergeFront = 0.28f, VergeBack = 0.28f, GableMaterial = wall, GableTint = wallTint
                });
        }
        if (hearth)
        {
            // Built against the gable from the ground up, or through the ridge when the end is hipped.
            float top = h + rise + 1.0f, x = hipped ? side * hw * 0.35f : side * (hw + 0.33f);
            if (!hipped && !m.Far) m.Block(KitMaterial.Rubble, stone, side * (hw + 0.36f), 0, 0, 0.84f, h * 0.8f, 1.7f);
            Chimney(m, x, 0, hipped ? h : m.Far ? 0 : h * 0.7f, top, 0.75f, 0.85f, KitMaterial.Rubble, stone);
        }
        if (shed)
        {
            // A lean-to for the pig and the firewood.
            float low = 1.35f, deep = 1.9f, wide = d * 0.7f, x0 = -side * hw, x1 = -side * (hw + deep);
            float a = Math.Min(x0, x1), b = Math.Max(x0, x1), high = h - 0.12f;
            foreach (int k in (ReadOnlySpan<int>)[0, 1, 2, 3])
            {
                if (k == (side > 0 ? 1 : 3)) continue;
                Facade f = Facade.Around(k, a, b, -wide / 2, wide / 2);
                bool rakes = k % 2 == 0;
                if (!rakes) m.Wall(f, wide, low, [], KitMaterial.Planks, oak);
                else
                {
                    bool right = f.Right.X * side < 0;
                    m.Wall(f, [new(-deep / 2, 0), new(deep / 2, 0), new(deep / 2, right ? low : high), new(-deep / 2, right ? high : low)],
                           k == 0 ? [new Opening(0, 0, 0.8f, 1.3f, Head.Flat, Fill.Door) { Frame = 0.08f, FrameTint = oak, Depth = 0.08f }] : [],
                           KitMaterial.Planks, oak, false);
                }
            }
            float o = 0.2f, fall = (high - low) / deep;
            Vector3 P(float x, float z, float up) => new(-side * (hw + x), high - x * fall + up, z);
            float zf = wide / 2 + o, zb = -zf;
            Vector3 slope = new(side, fall, 0);
            void Skin(KitMaterial mat, uint tint, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 grain)
            {
                if (side > 0) m.Quad(mat, tint, p, q, r, s, grain); else m.Quad(mat, tint, s, r, q, p, grain);
            }
            float t = 0.16f;
            Skin(KitMaterial.Thatch, reed, P(deep + o, zb, t), P(deep + o, zf, t), P(0, zf, t), P(0, zb, t), slope);
            Skin(KitMaterial.Planks, oak, P(0, zb, 0), P(0, zf, 0), P(deep + o, zf, 0), P(deep + o, zb, 0), slope);
            Skin(KitMaterial.Thatch, Times(reed, 0.75f), P(deep + o, zb, 0), P(deep + o, zf, 0), P(deep + o, zf, t), P(deep + o, zb, t), default);
            Skin(KitMaterial.Thatch, Times(reed, 0.75f), P(deep + o, zf, 0), P(0, zf, 0), P(0, zf, t), P(deep + o, zf, t), default);
            Skin(KitMaterial.Thatch, Times(reed, 0.75f), P(0, zb, 0), P(deep + o, zb, 0), P(deep + o, zb, t), P(0, zb, t), default);
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }

    // ---- Town house -------------------------------------------------------------------------------

    /// <summary>
    /// A timber-framed town house: a workshop or a shop at street level, one to three living floors
    /// above it, each reaching a little farther over the street than the one below.
    /// </summary>
    /// <param name="width">Along the street, 4.5 to 9 m; 0 lets the seed choose between 5 and 7.</param>
    /// <param name="storeys">Floors with full walls, 1 to 4; 0 lets the seed choose 2 or 3.</param>
    /// <param name="terraced">Blank flat party walls at exactly half the width to either side, and
    /// nothing reaching past them, so that houses can stand shoulder to shoulder.</param>
    /// <param name="depth">Back from the street, 4 to 14 m; 0 lets the seed choose between 7.5 and 10.5.</param>
    public static KitMesh TownHouse(int seed, float width = 0, int storeys = 0, bool terraced = false, int lod = Near, float depth = 0)
    {
        var rng = new Rng(seed);
        var m = new Mason(terraced ? "terraced house" : "town house", seed, lod);
        float drawn = Draw(rng, 5, 7);
        int drawnStoreys = Chance(rng, 0.55f) ? 3 : 2;
        float w = width > 0 ? Math.Clamp(width, 4.2f, 9) : drawn, drawnDepth = Draw(rng, 7.5f, 10.5f), d = depth > 0 ? Math.Clamp(depth, 4, 14) : drawnDepth;
        int floors = storeys > 0 ? Math.Clamp(storeys, 1, 4) : drawnStoreys;
        bool gabled = Chance(rng, 0.62f);
        float reach = Chance(rng, 0.85f) ? Draw(rng, 0.28f, 0.5f) : 0;
        int once = rng.NextInt(3);
        int ground = rng.NextInt(4), style = rng.NextInt(4), shop = rng.NextInt(3);
        uint lime = Limewash(rng), oak = Oak(rng), stone = Stone(rng), tiles = Tiles(rng), paint = Paint(rng), dye = Dye(rng);
        bool slate = Chance(rng, 0.22f), shutters = Chance(rng, 0.55f), bricks = Chance(rng, 0.3f);
        float pitch = Draw(rng, 1.15f, 1.45f), doorSide = Chance(rng, 0.5f) ? 1 : -1, sag = Draw(rng, 0.03f, 0.14f);
        float stackAt = Draw(rng, -0.3f, 0.3f);
        int dormers = 1 + rng.NextInt(2);

        // Street level: field stone, brick, dressed stone, or framed like the rest.
        (KitMaterial Wall, uint Tint) street = ground switch
        {
            0 => (KitMaterial.Rubble, stone), 1 => (KitMaterial.Brick, tiles), 2 => (KitMaterial.Ashlar, stone), _ => (KitMaterial.Plaster, lime)
        };
        KitMaterial upper = bricks && ground == 1 ? KitMaterial.Brick : KitMaterial.Plaster;
        uint upperTint = upper == KitMaterial.Brick ? Rgb(1, 0.95f, 0.9f) : lime;
        // Far off no timbers are drawn, so a framed wall takes the colour they would blend into. A party wall has none.
        uint framedTint = !m.Far ? upperTint : upper == KitMaterial.Brick ? Times(upperTint, 0.75f) : Distant(upperTint, oak);

        float hw = w / 2, hd = d / 2, y = 0, front = hd;
        int bays = Math.Max(2, (int)MathF.Round(w / 1.65f));
        float bay = w / bays;
        var shared = new RoofPlan(1, 0, 1, 0, 1)
        {
            Material = slate ? KitMaterial.Slate : KitMaterial.RoofTile, Tint = slate ? Times(stone, 0.95f) : tiles, EdgeTint = oak, Sag = sag, Thick = 0.11f,
            GableMaterial = upper, GableTint = terraced && !gabled ? upperTint : framedTint, Kick = 0.08f
        };

        for (int k = 0; k < floors; k++)
        {
            bool top = k == floors - 1;
            float h = k == 0 ? 2.85f : Storey - 0.05f * k, before = front;
            // Some builders pushed out every floor, some only the first.
            if (k > 0 && (once != 0 || k == 1)) front += reach;
            float deep = front + hd, middle = (front - hd) / 2;
            bool framed = k > 0 || ground == 3;
            KitMaterial wall = k == 0 ? street.Wall : upper;
            if (k > 0) Jetty(m, -hw, hw, before, front, y, oak, bays + 1);

            float rise = gabled ? hw * pitch : 0;
            float sideRise = gabled ? 0 : deep / 2 * pitch * 0.86f;
            var glass = new Opening(0, 0.92f, Math.Min(1.05f, shutters && k > 0 ? (bay - 0.14f) / 2 : bay - 0.62f), 1.12f)
            {
                FrameTint = oak, Uprights = bay > 1.7f ? 2 : 1, Shutters = shutters && k > 0 && bay > 1.75f ? paint : 0, Tint = White
            };

            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, front, y);
                float wide = s % 2 == 0 ? w : deep;
                bool blank = terraced && s % 2 == 1;
                uint tint = k == 0 ? street.Tint : blank ? upperTint : framedTint;
                int cells = s % 2 == 0 ? bays : Math.Max(3, (int)MathF.Round(deep / 2.1f));
                var holes = new List<Opening>();
                if (s == 0 && k == 0)
                {
                    int at = doorSide > 0 ? bays - 1 : 0;
                    float x = -hw + bay * (at + 0.5f);
                    holes.Add(new Opening(x, 0, Math.Min(1.05f, bay - 0.5f), Door, ground is 0 or 2 ? Head.Round : Head.Flat, Fill.Door)
                    {
                        Tint = paint, FrameTint = ground is 0 or 2 ? stone : oak, Frame = 0.14f,
                        FrameMaterial = ground is 0 or 2 ? KitMaterial.Ashlar : KitMaterial.Timber, Depth = 0.2f
                    });
                    Step(m, x, hd, 1.35f, stone);
                    float rest = w - bay, centre = -doorSide * bay / 2;
                    if (shop > 0)
                    {
                        // The shop: a wide hatch, its shutter let down as a counter.
                        float hatch = Math.Min(2.6f, rest - 0.7f);
                        holes.Add(new Opening(centre, 0.9f, hatch, 1.35f, Head.Flat, Fill.Dark) { FrameTint = oak, Depth = 0.45f, Frame = 0.13f });
                        if (!m.Far)
                        {
                            m.Slab(f, KitMaterial.Planks, oak, centre - hatch / 2 + 0.02f, centre + hatch / 2 - 0.02f, 0.80f, 0.87f, 0.62f, f.Right);
                            m.Anchor("torch", f.At(centre, 1.9f, 0.1f), f.Out);
                        }
                        else m.Anchor("torch", f.At(centre, 1.9f, 0.1f), f.Out);
                        if (shop == 2) Pentice(m, centre - hatch / 2 - 0.15f, centre + hatch / 2 + 0.15f, reach > 0 ? 2.62f : 2.75f, hd, 0.8f, KitMaterial.Planks, Rgb(0.9f, 0.86f, 0.8f), oak);
                    }
                    else
                        for (int i = 0; i < bays; i++)
                            if (i != at) holes.Add(glass with { X = -hw + bay * (i + 0.5f), Shutters = 0, Sill = ground != 3 });
                }
                else if (s == 0)
                {
                    for (int i = 0; i < bays; i++)
                        if (bays <= 3 || (i + k + once) % 3 != 0) holes.Add(glass with { X = -hw + bay * (i + 0.5f) });
                }
                else if (s == 2 || !blank)
                    for (int i = 0; i < cells; i++)
                        if ((i + k) % 2 == 0) holes.Add(glass with { X = wide * ((i + 0.5f) / cells - 0.5f), Shutters = 0, W = Math.Min(glass.W, 0.8f), Uprights = 1 });
                if (s == 2 && k == 0) holes.RemoveAll(o => o.Y > 0 && MathF.Abs(o.X) > wide);

                float gable = !top ? 0 : s % 2 == 0 ? rise : sideRise;
                if (gable > 0)
                {
                    if (s == 0 || !blank && s != 2)
                        holes.Add(new Opening(0, h + 0.42f, 0.72f, 0.95f) { FrameTint = oak, Uprights = 1, Depth = 0.12f });
                    m.Gable(f, wide, h, gable, holes, wall, tint);
                }
                else m.Wall(f, wide, h, holes, wall, tint, !blank);

                if (framed && !blank)
                {
                    Framing(m, f, wide, h, holes, cells, s == 0 ? style : 1, oak, terraced, s != 0 && !terraced);
                    if (gable > 0) GableFraming(m, f, wide, h, gable, oak);
                }
            }
            if (framed && !terraced) CornerPosts(m, -hw, hw, -hd, front, y, h, oak);
            y += h;
            if (!top) continue;

            // In a row the edge of the roof clears the party wall by a finger, and disappears in the neighbour's.
            float past = terraced ? 0.012f : 0.3f;
            if (gabled)
            {
                m.Roof(shared with { Span = w, Back = -hd, Front = front, WallTop = y, Rise = rise, Eave = past, VergeFront = 0.32f, VergeBack = 0.2f });
                float back = -hd + d * 0.3f, x = hw * 0.45f * -doorSide;
                Chimney(m, x, back, y, y + rise + 0.75f, 0.6f, 0.8f, KitMaterial.Brick, Rgb(0.95f, 0.9f, 0.86f));
            }
            else
            {
                using (m.At(0, 0, middle, QuarterTurn))
                    m.Roof(shared with { Span = deep, Back = -hw, Front = hw, WallTop = y, Rise = sideRise, Eave = 0.4f, VergeFront = past, VergeBack = past });
                Chimney(m, w * stackAt, middle - 0.5f, y + sideRise * 0.5f, y + sideRise + 0.8f, 0.85f, 0.6f, KitMaterial.Brick, Rgb(0.95f, 0.9f, 0.86f));
                float slope = sideRise / (deep / 2), set = 0.75f;
                int count = w > 5.6f ? dormers : 1;
                for (int i = 0; i < count; i++)
                    Dormer(m, w * ((i + 0.5f) / count - 0.5f) * 0.9f, front - set, y + set * slope + 0.12f, slope, 1.35f, 1.15f, KitMaterial.Plaster, lime, oak, shared);
            }
        }
        m.Mesh.Footprint = new(hw, hd);
        return m.Mesh;
    }
}
