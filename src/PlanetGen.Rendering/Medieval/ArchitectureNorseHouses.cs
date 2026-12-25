// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the Norse live and trade: board and log houses, gable to the street, under shingle or turf.
public static partial class Architecture
{
    /// <summary>What a Norse household paints with: tar, red ochre boiled in blubber, yellow ochre, or nothing at all.</summary>
    private static uint NorsePaint(int which, Rng rng) => Times((which & 7) switch
    {
        0 or 3 => Rgb(0.98f, 0.36f, 0.25f), 1 => Rgb(1.00f, 0.80f, 0.40f), 2 or 6 => Rgb(0.62f, 0.49f, 0.40f), 4 => Rgb(1.00f, 0.98f, 0.95f), 5 => Rgb(1.00f, 0.66f, 0.42f), _ => Rgb(0.86f, 0.30f, 0.24f)
    }, Draw(rng, 0.88f, 1));

    /// <summary>
    /// The two boards along a gable, run on past each other above the ridge. Some households have the ends
    /// cut into beasts.
    /// </summary>
    private static void NorseHorns(Mason m, float hw, float foot, float peak, float z, float past, uint tint, float beast)
    {
        if (m.Far) return;
        float slope = (peak - foot) / hw;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float at = z + (s > 0 ? 0.035f : -0.025f);
            Vector3 low = new(s * hw, foot, at), high = new(-s * past, peak + past * slope, at);
            m.Beam(KitMaterial.Timber, tint, m.Near ? low : new(s * past * 0.8f, peak - past * 0.8f * slope, at), high, 0.05f, 0.22f);
            if (beast > 0 && m.Near)
                m.Beam(KitMaterial.Timber, tint, high - new Vector3(0, 0.05f, 0), high + new Vector3(-s * beast * 0.5f, beast * 0.35f, 0), 0.045f, 0.13f);
        }
    }

    /// <summary>The beam under the point of a gable that goods are hoisted by, with its own small roof.</summary>
    private static void NorseHoist(Mason m, float y, float z, float reach, uint post, uint shingle, bool hood)
    {
        if (m.Far) return;
        m.Beam(KitMaterial.Timber, post, new(0, y, z - 0.1f), new(0, y, z + reach), 0.17f, 0.22f);
        if (hood)
            m.Roof(new RoofPlan(0.9f, z - 0.05f, z + reach - 0.1f, y + 0.12f, 0.55f) { Material = KitMaterial.Slate, Tint = shingle, EdgeTint = post, Thick = 0.06f, Eave = 0.14f, VergeFront = 0.12f, VergeBack = 0, Along = 1, Up = 1 });
        if (!m.Near) return;
        m.Beam(KitMaterial.Timber, post, new(0, y - 0.75f, z - 0.02f), new(0, y - 0.08f, z + reach * 0.62f), 0.1f, 0.12f, false);
        m.Beam(KitMaterial.Rope, White, new(0, y - 0.05f, z + reach - 0.22f), new(0, y - 1.7f, z + reach - 0.22f), 0.035f, 0.035f, false);
        m.Block(KitMaterial.Iron, White, 0, y - 1.86f, z + reach - 0.22f, 0.12f, 0.17f, 0.05f, Sides.None);
    }

    /// <summary>
    /// The house of a merchant who owns ships: a stone cellar, two or three boarded floors standing out
    /// over it, hatches and a hoist in the gable, and more carving than his neighbours like.
    /// </summary>
    private static KitMesh NorseMerchant(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse merchant house", seed, lod);
        NorseLook c = NorseLook.Of(seed + 1, rng);
        c = c with { Board = NorsePaint(seed * 3 + 1, rng) };
        bool logs = Chance(rng, 0.4f), high = Chance(rng, 0.6f);
        float hw = Draw(rng, 3.5f, 3.85f), hd = Draw(rng, 5.2f, 5.6f), ground = Draw(rng, 2.7f, 3.1f), h = high ? 5.0f : 2.7f, pitch = Draw(rng, 1.15f, 1.45f), over = 0.42f, z = -0.5f;
        uint turf = Chance(rng, 0.25f) ? NorseTurf(rng) : 0, leaf = Paint(rng);
        Opening pane = NorsePane(0, 0.9f, 1.0f, 1.15f, c, Chance(rng, 0.4f) ? leaf : 0), slit = NorseSlit(0, 1.1f, 0.65f, 1.1f, c);
        Opening hatch = new(0, 0.3f, 1.25f, 1.85f, Head.Flat, Fill.Boards) { FrameTint = c.Trim, Frame = 0.15f, Depth = 0.14f, Tint = leaf };
        float ridge;
        using (m.At(0, 0, z))
        {
            ridge = NorseLoft(m, hw, hd, ground, over, h, (hw + over) * pitch, Draw(rng, 0, 0.5f), logs && !high ? NorseWall.Logs : NorseWall.Boards, c,
                s => s switch
                {
                    0 => [new Opening(-1.5f, 0, 1.7f, 2.25f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = c.Dressed, Frame = 0.28f, Depth = 0.35f, Tint = leaf, Landmark = true },
                          new Opening(1.6f, 0.9f, 1.9f, 1.2f, Head.Flat, Fill.Dark) { FrameTint = c.Trim, Frame = 0.14f, Depth = 0.4f }],
                    2 => [slit], _ => Row(2, 2 * hd, slit)
                },
                s =>
                {
                    var holes = new List<Opening>();
                    for (int k = 0; k < (high ? 2 : 1); k++)
                    {
                        float y = k * 2.45f;
                        if (s == 0) { holes.Add(hatch with { Y = y + 0.3f }); holes.Add(pane with { X = -2.45f, Y = y + 0.9f }); holes.Add(pane with { X = 2.45f, Y = y + 0.9f }); }
                        else holes.AddRange(Row(s == 2 ? 2 : 3, 2 * (s == 2 ? hw : hd), pane with { Y = y + 0.9f, Shutters = 0 }).Where((_, i) => s == 2 || (i + k) % 2 == 0));
                    }
                    if (s == 0) holes.Add(hatch with { Y = h + 0.35f, W = 1.05f, H = 1.5f });
                    return holes;
                }, 1.45f, turf);
            float front = hd + over;
            NorseHoist(m, ground + h + 2.45f, front, 1.25f, c.Post, c.Shingle, true);
            if (m.Near)
            {
                var f = new Facade(new(0, ground, front), Vector3.UnitX);
                m.Bar(f, c.Trim, 0.02f - hw - over, 0.14f, hw + over - 0.02f, 0.14f, 0.28f, 0.06f, true);
                NorseKnot(m, f, -hw * 0.98f, 0.14f, hw * 0.98f, 0.14f, 0.08f, c.Post, 0.065f);
                m.Block(KitMaterial.Ashlar, c.Dressed, -1.5f, 0, hd + 0.3f, 2.3f, 0.16f, 0.6f);
                Barrel(m, 3.2f, 0, hd + 0.42f, 0.32f, 0.85f, c.Post);
            }
            Chimney(m, hw * 0.4f, -hd * 0.35f, ground + h + 1.2f, ridge + 0.8f, 0.95f, 0.8f, KitMaterial.Rubble, c.Stone);
            m.Anchor("torch", new(0.1f, 2.2f, hd + 0.3f), Vector3.UnitZ);
        }
        m.Mesh.Footprint = new(4.5f, 6.5f);
        return m.Mesh;
    }

    /// <summary>
    /// A cottage of logs under turf: one room and an entry, or a storehouse whose upper floor stands out
    /// over a narrow foot, out of the reach of mice and snow. Door and long side to +z.
    /// </summary>
    private static KitMesh NorseCottage(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse cottage", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3, rng);
        c = c with { Board = Times(Choose(rng, [Rgb(0.95f, 0.80f, 0.66f), Rgb(0.80f, 0.62f, 0.50f), Rgb(1, 0.97f, 0.93f), Rgb(0.98f, 0.52f, 0.38f)]), Draw(rng, 0.9f, 1)) };
        uint turf = Chance(rng, 0.88f) ? NorseTurf(rng) : 0, leaf = Paint(rng);
        bool loft = Chance(rng, 0.3f);
        float side = Chance(rng, 0.5f) ? 1 : -1, pitch = Draw(rng, 0.72f, 0.95f);
        if (loft)
        {
            // The storehouse on its staddle stones.
            float hw = 1.75f, hl = 2.35f, over = 0.42f, low = 2.0f, up = 1.95f, lift = 0.55f;
            using (m.At(0, 0, -0.1f, QuarterTurn))
            {
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 0, 1])
                        if (!m.Far) m.Taper(KitMaterial.Rubble, c.Stone, sx * (hw - 0.36f), 0, sz * (hl - 0.36f), 0.42f, 0.42f, 0.6f, 0.6f, lift + 0.01f, false);
                if (m.Far) m.Block(KitMaterial.Rubble, Times(c.Stone, 0.5f), 0, 0, 0, 2 * hw - 0.6f, lift + 0.01f, 2 * hl - 0.6f, Sides.Bottom | Sides.Top);
                m.Quad(KitMaterial.Planks, Times(c.Post, 0.7f), new(-hw, lift, -hl), new(hw, lift, -hl), new(hw, lift, hl), new(-hw, lift, hl));
                for (int s = 0; s < 4; s++)
                {
                    float wide = 2 * (s % 2 == 0 ? hw : hl);
                    NorseFace(m, NorseWall.Logs, Facade.Around(s, -hw, hw, -hl, hl, lift), [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, low), new(-wide / 2, low)],
                        s == 3 ? [new Opening(0, 0.14f, 0.95f, 1.6f, Head.Round, Fill.Door) { FrameTint = c.Trim, Frame = 0.17f, Tint = leaf, Landmark = true }] : [], c.Board);
                }
                NorseNotches(m, -hw, hw, -hl, hl, lift + 0.02f, low, c.Board);
                float y = lift + low, x = hw + over, z = hl + over;
                m.Quad(KitMaterial.Planks, Times(c.Post, 0.7f), new(-x, y, -z), new(x, y, -z), new(x, y, z), new(-x, y, z));
                float top = NorseHall(m, x, z, y, up, x * pitch * 1.1f, 0, NorseWall.Boards, c, s => s == 3 ? Row(2, 2 * z, NorseLight(0, 0.6f, 0.6f, 0.9f, c.Trim)) : s % 2 == 0 ? [NorseLight(0, 0.7f, 0.6f, 0.9f, c.Trim)] : [], 0.8f, turf, 0.4f, 0.35f);
                m.Anchor("chimney", new(0, top + 0.3f, 0), Vector3.UnitY);
            }
            if (m.Near)
                for (int i = 0; i < 2; i++) m.Block(KitMaterial.Ashlar, c.Dressed, 0, 0, hw + 0.55f - i * 0.28f, 1.3f - i * 0.1f, 0.24f * (i + 1), 0.5f);
        }
        else
        {
            float hw = Draw(rng, 2.15f, 2.4f), hl = Draw(rng, 3.0f, 3.35f), h = Draw(rng, 2.05f, 2.4f), door = side * hl * 0.42f;
            Opening pane = NorsePane(0, 0.85f, 0.85f, 0.75f, c, Chance(rng, 0.5f) ? leaf : 0);
            float top;
            using (m.At(0, 0, -0.2f, QuarterTurn))
            {
                top = NorseHall(m, hw, hl, 0, h, hw * pitch, 0, NorseWall.Logs, c,
                    s => s switch { 3 => [new Opening(door, 0, 1.0f, 1.75f, Head.Flat, Fill.Door) { FrameTint = c.Trim, Frame = 0.16f, Tint = leaf }, pane with { X = -side * hl * 0.36f }], 1 => [pane with { X = 0.6f, Shutters = 0 }], _ => [pane with { Shutters = 0 }] },
                    0, turf, 0.45f, 0.4f);
                if (m.Near) for (int s = 0; s < 4; s++) { float w = s % 2 == 0 ? hw : hl; NorseFoot(m, Facade.Around(s, -hw, hw, -hl, hl), -w - 0.1f, w + 0.1f, 0.26f - s % 2 * 0.012f, 0.14f + s % 2 * 0.012f, c.Stone); }
                foreach (int e in (ReadOnlySpan<int>)[-1, 1]) NorseHorns(m, hw + 0.3f, h, top - 0.05f, e * (hl + 0.5f), 0.4f, c.Trim, seed % 2 == 0 ? 0.5f : 0);
                if (Chance(rng, 0.55f)) Chimney(m, 0.2f, side * hl * 0.45f, h + 0.5f, top + 0.7f, 0.75f, 0.75f, KitMaterial.Rubble, c.Stone);
                else NorseLouvre(m, top - 0.05f, side * hl * 0.3f, 0.65f, c);
            }
            // Firewood stacked under the eave.
            if (m.Near)
                for (int i = 0; i < 7; i++)
                    m.Beam(KitMaterial.Timber, Times(White, (float)m.Trim.Range(0.7, 1)), new(-door - 0.7f + i % 4 * 0.24f + i / 4 * 0.12f, 0.12f + i / 4 * 0.2f, hw - 0.2f), new(-door - 0.7f + i % 4 * 0.24f + i / 4 * 0.12f, 0.12f + i / 4 * 0.2f, hw + 0.45f), 0.2f, 0.2f);
        }
        m.Mesh.Footprint = new(3.5f, 2.75f);
        return m.Mesh;
    }

    /// <summary>
    /// The old longhouse: bowed walls under a turf roof like a ship turned over, propped from outside, with
    /// the hearth's smoke leaving by the ridge. The door is in the long side; the ridge runs along x.
    /// </summary>
    private static KitMesh NorseLonghouse(int seed, float length, float depth, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("norse longhouse", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 4, rng);
        float hl = length / 2 - Draw(rng, 0.3f, 1.2f), bow = Draw(rng, 0.10f, 0.18f), hw = (depth / 2 - 0.35f) / (1 + bow), h = Draw(rng, 1.9f, 2.4f), pitch = Draw(rng, 1.15f, 1.4f), hump = Draw(rng, 0.5f, 0.9f);
        float rise = hw * pitch, door = (Chance(rng, 0.5f) ? 1 : -1) * hl * Draw(rng, 0.25f, 0.45f);
        uint cover = Chance(rng, 0.75f) ? NorseTurf(rng) : 0, leaf = Paint(rng);
        bool heads = Chance(rng, 0.6f), porch = Chance(rng, 0.5f);
        NorseWall kind = Chance(rng, 0.5f) ? NorseWall.Logs : NorseWall.Boards;
        int bays = length < 12 ? 6 : 8, cuts = m.Pick(bays, bays == 6 ? 2 : 4, 2);
        float Half(float x) => hw * (1 + bow * (1 - x * x / (hl * hl)));
        // Walls that bow: each stretch is a straight wall of its own, and all of them reach up into the roof.
        float stretch = 2 * hl / bays, from = -hl + stretch * Math.Clamp(MathF.Floor((door + hl) / stretch), 0, bays - 1), low = kind == NorseWall.Logs ? 0.12f : 0;
        door = from + stretch / 2;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
            for (int i = 0; i < cuts; i++)
            {
                float x0 = s * (-hl + 2 * hl * i / cuts), x1 = s * (-hl + 2 * hl * (i + 1) / cuts);
                Vector3 a = new(x0, 0, s * Half(x0)), b = new(x1, 0, s * Half(x1));
                var f = new Facade((a + b) / 2, Vector3.Normalize(b - a));
                float wide = Vector3.Distance(a, b), lift = hump * 0.25f * (1 - MathF.Pow((x0 + x1) / 2 / hl, 2)) + 0.1f;
                List<Opening> holes = [];
                if (s > 0 && door > Math.Min(x0, x1) && door < Math.Max(x0, x1)) holes.Add(new Opening((door - f.Origin.X) / f.Right.X, 0, 1.1f, 1.72f, Head.Flat, Fill.Door) { FrameTint = c.Trim, Tint = leaf, Frame = 0.18f, Landmark = true });
                else if (m.Near && i % 3 == 1) holes.Add(new Opening(0, 0.95f, 0.5f, 0.4f, Head.Flat, Fill.Dark) { FrameTint = c.Trim, Frame = 0.09f });
                NorseFace(m, kind, f, [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, h + lift), new(-wide / 2, h + lift)], holes, c.Board);
                if (!m.Near) continue;
                Vector3 foot = a + f.Out * 0.75f, head = a + f.Out * (0.02f + low) + Vector3.UnitY * (h - 0.2f);
                // Props all along, but not where the porch stands.
                if (i > 0 && !(porch && s > 0 && MathF.Abs(a.X - door) < stretch)) m.Beam(KitMaterial.Timber, c.Post, foot with { Y = -0.08f }, head, 0.18f, 0.18f, false);
                NorseFoot(m, f, -wide / 2 - 0.015f, wide / 2 + 0.015f, 0.3f - (i & 1) * 0.012f, 0.16f, c.Stone);
                // An upright covers the joint between two stretches, and one the corner.
                m.Block(KitMaterial.Timber, c.Post, a.X * (i > 0 ? 1 : 1 - 0.09f / hl), 0.05f, a.Z + s * 0.03f, 0.26f, h - 0.1f, 0.24f, Sides.Top | Sides.Bottom);
                if (i == cuts - 1) m.Block(KitMaterial.Timber, c.Post, b.X * (1 - 0.09f / hl), 0.05f, b.Z + s * 0.03f, 0.26f, h - 0.1f, 0.24f, Sides.Top | Sides.Bottom);
            }
        // The coarse walls lie a little inside the bow; the anchor does not follow them.
        m.Mesh.Anchors.Clear();
        m.Anchor("door", new(door, 0, Half(door) + 0.05f), Vector3.UnitZ);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            var f = new Facade(new(s * hl, 0, 0), -Vector3.UnitZ * s);
            m.Gable(f, 2 * hw, h, rise, [new Opening(0, h + rise * 0.5f, 0.6f, 0.45f, Head.Flat, Fill.Dark) { FrameTint = c.Trim, Frame = 0.1f }, NorsePane(0, 0.9f, 0.7f, 0.65f, c)], KitMaterial.Planks, c.Board);
            if (m.Near) NorseGable(m, f, hw, h, rise, c);
        }
        float thick = cover != 0 ? 0.3f : 0.18f, peak = h + rise + thick * MathF.Sqrt(1 + pitch * pitch);
        using (m.At(0, 0, 0, QuarterTurn))
        {
            NorseRoof(m, new RoofPlan(2 * hw, -hl, hl, h, rise)
            {
                Material = cover != 0 ? KitMaterial.Thatch : KitMaterial.Slate, Tint = cover != 0 ? cover : c.Shingle, EdgeTint = c.Post, Thick = thick, Eave = 0.45f, VergeFront = 0.45f, VergeBack = 0.45f,
                Sag = -hump, Bow = bow, Up = 2, GableMaterial = KitMaterial.Planks, GableTint = c.Board
            });
            foreach (int e in (ReadOnlySpan<int>)[1, -1])
                if (heads) using (m.At(0, peak - 0.1f, e * (hl + 0.35f), e > 0 ? 0 : MathF.PI)) NorseDragon(m, 1.3f, c.Trim);
                else NorseHorns(m, hw + 0.3f, h, peak - 0.05f, e * (hl + 0.56f), 0.6f, c.Trim, 0.6f);
            float t = Draw(rng, -0.3f, 0.3f);
            NorseLouvre(m, peak + hump * (1 - t * t) - 0.05f, t * hl, 1.0f, c);
        }
        if (porch && !m.Far) using (m.At(door, 0, Half(door) - 0.1f)) NorsePorch(m, 2.1f, 0.85f, 2.05f, 1.25f, c, 0, false);
        m.Mesh.Footprint = new(length / 2, depth / 2);
        return m.Mesh;
    }

    /// <summary>
    /// A farmer's house of logs under turf, long side to the yard. One end may go up a floor for the loft
    /// where guests and grain are kept, reached by an outside gallery.
    /// </summary>
    private static KitMesh NorseFarmhouse(int seed, int lod)
    {
        if (seed % 3 == 2) return NorseLonghouse(seed, 11, 6.5f, lod);
        var rng = new Rng(seed);
        var m = new Mason("norse farmhouse", seed, lod);
        NorseLook c = NorseLook.Of(seed + seed / 3 + 1, rng);
        c = c with { Board = Times(Choose(rng, [Rgb(0.92f, 0.74f, 0.58f), Rgb(0.76f, 0.58f, 0.46f), Rgb(1, 0.95f, 0.9f)]), Draw(rng, 0.9f, 1)) };
        uint turf = NorseTurf(rng), leaf = Paint(rng);
        float side = Chance(rng, 0.5f) ? 1 : -1, hw = Draw(rng, 2.35f, 2.6f), h = Draw(rng, 2.1f, 2.35f), pitch = Draw(rng, 0.7f, 0.9f), loft = 2.1f, hl = 5.0f - loft, x = -side * loft;
        Opening pane = NorsePane(0, 0.85f, 0.85f, 0.75f, c, Chance(rng, 0.5f) ? leaf : 0);
        float top;
        using (m.At(x, 0, -0.35f, QuarterTurn))
        {
            top = NorseHall(m, hw, hl + 0.2f, 0, h, hw * pitch, 0, NorseWall.Logs, c,
                s => s switch { 3 => [new Opening(side * 1.1f, 0, 1.05f, 1.78f, Head.Flat, Fill.Door) { FrameTint = c.Trim, Frame = 0.17f, Tint = leaf, Landmark = true }, pane with { X = -side * 1.2f }], 1 => [pane with { Shutters = 0 }], _ => (s == 0) == (side < 0) ? [pane with { Shutters = 0 }] : [] },
                0, turf, 0.45f, 0.4f);
            Chimney(m, 0, -side * hl * 0.2f, h + 0.6f, top + 0.75f, 0.8f, 0.8f, KitMaterial.Rubble, c.Stone);
            NorseHorns(m, hw + 0.3f, h, top - 0.05f, -side * (hl + 0.7f), 0.4f, c.Trim, 0.5f);
        }
        // The loft end: logs below, and a boarded floor standing out over them.
        using (m.At(side * 3.1f, 0, -0.35f, QuarterTurn))
        {
            float lw = hw - 0.12f, over = 0.4f, up = 2.0f;
            for (int s = 0; s < 4; s++)
            {
                float wide = 2 * (s % 2 == 0 ? lw : loft);
                NorseFace(m, NorseWall.Logs, Facade.Around(s, -lw, lw, -loft, loft), [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, h + 0.15f), new(-wide / 2, h + 0.15f)],
                    s == 3 ? [new Opening(0, 0, 0.95f, 1.7f, Head.Round, Fill.Door) { FrameTint = c.Trim, Frame = 0.17f, Tint = leaf }] : [], c.Board);
            }
            NorseNotches(m, -lw, lw, -loft, loft, 0, h + 0.15f, c.Board);
            float y = h + 0.15f, a = lw + over, b = loft + over - 0.1f;
            m.Quad(KitMaterial.Planks, Times(c.Post, 0.7f), new(-a, y, -b), new(a, y, -b), new(a, y, b), new(-a, y, b));
            NorseHall(m, a, b, y, up, a * (pitch + 0.15f), 0, NorseWall.Boards, c with { Board = Times(c.Board, 0.85f) },
                s => s == 3 ? Row(2, 2 * b, NorseLight(0, 0.7f, 0.65f, 0.95f, c.Trim)) : s % 2 == 0 ? [NorseLight(0, 0.8f, 0.6f, 0.9f, c.Trim)] : [], m.Far ? 0 : 0.85f, turf, 0.4f, 0.35f);
        }
        m.Mesh.Footprint = new(5.5f, 3.25f);
        return m.Mesh;
    }
}
