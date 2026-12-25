// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the towns of the north work: bakers, craftsmen, brewers. The Slavs' houses for it differ in walls, gables and roofs, not in plan.
public static partial class Architecture
{
    /// <summary>
    /// A ground floor without a front: side walls, posts and a beam before a back wall that is raised by itself.
    /// </summary>
    /// <param name="zb">Where the back wall stands.</param>
    /// <param name="bays">Spaces between the posts.</param>
    private static void NorseOpenFront(Mason m, NorseHome c, float x0, float x1, float zb, float z1, float h, int bays, NorseCoat wall)
    {
        const float thick = 0.3f;
        uint post = c.Look.Post;
        NorseCoat w = wall.Plain;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s < 0 ? x0 : x1, a = Math.Min(x, x - s * thick), b = Math.Max(x, x - s * thick);
            m.Box(w.Material, w.Tint, new(a, 0, zb), new(b, h, z1), Sides.Top | Sides.Bottom);
        }
        NorseSoffit(m, x0, x1, zb, z1, h + 0.001f, post);
        if (m.Far) return;
        m.Box(KitMaterial.Timber, post, new(x0 + thick, h - 0.28f, z1 - 0.3f), new(x1 - thick, h - 0.01f, z1 - 0.04f), Sides.Top | Sides.Left | Sides.Right, Vector3.UnitX);
        for (int i = 1; i < bays; i++) NorsePillar(m, x0 + (x1 - x0) * i / bays, z1 - 0.18f, 0, h - 0.27f, 0.26f, c.TrimWork == KitMaterial.Timber || !c.East ? KitMaterial.Timber : c.TrimWork, c.East ? c.Trim : post, c.East, post, 3);
    }

    /// <summary>A baker's: the house, and the oven where all can see it: in a shed beside it, in a yard before it, in an arch of the front, or bulging out of the bakehouse.</summary>
    private static KitMesh NorseBakehouse(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 3.98f, hd = 5;
        int kind = seed % 4, n = 2 + NorseDeal(seed, 7, 2);
        float side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.75f, 3.0f), h = Draw(rng, 2.4f, 2.6f);
        uint wood = c.Look.Post, clay = Choose(rng, [Rgb(0.90f, 0.76f, 0.60f), Rgb(0.95f, 0.90f, 0.80f), Rgb(0.82f, 0.62f, 0.48f)]);
        bool shutters = seed % 3 == 1;
        Opening pane = c.Pane(0.9f, 1.1f, shutters), small = c.Pane(0.7f, 0.85f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        IEnumerable<Opening> Upper(int s, float w, int count) => s == 0 ? Row(count, w * 0.97f, pane) : s == 2 ? Row(2, w, small) : [small];
        float shop, signX, signZ;
        void Flue(float x, float z, float top) => Chimney(m, x, z, 0, top, 1.1f, 1.1f, KitMaterial.Brick, White);

        if (kind == 0)
        {
            // The oven stands in an open shed against the side of the house.
            float cut = side * 0.95f, a = side > 0 ? -hw : cut, e = side > 0 ? cut : hw, l = side > 0 ? cut : -hw, r = side > 0 ? hw : cut;
            NorseFrame b = c.Frame(m, a, e, -4.7f, 4.6f, NorseBothSides);
            b.Limit = hd + 0.9f;
            shop = -side * 0.55f; signX = side * 0.72f; signZ = 4.6f;
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(shop, 2.2f), c.Door(-shop * 3.1f, 0.95f, 2.0f, true)] : s == 2 ? Row(2, w, small) : []);
            shop += (a + e) / 2;
            for (int k = 1; k < n; k++) b.Raise(h, c.Main, (s, w) => Upper(s, w, shutters ? 2 : 3), k == 1 ? 0.3f : 0);
            b.Cover(false, b.Width / 2 * Draw(rng, 1.1f, 1.45f), c.Roof, c.Main, s => [small with { Y = 0.6f }], seed / 8 % 2 == 0 ? 0 : 0.4f, 0, 0.014f, 0.4f, 0, 0);
            if (seed / 8 % 2 == 0) NorseFinish(m, b, c, seed / 4 % 3, 0.4f);
            float mid = (l + r) / 2;
            // Back wall, then a slope down from the house, on posts.
            float inner = cut, outer = side * hw, high = 3.9f, low = 2.55f, z1 = 3.1f;
            foreach (int q in (ReadOnlySpan<int>)[-1, 1])
            {
                float z = q > 0 ? -2.2f : -2.5f;
                NorseSkin(m, c.Foot.Material, c.Foot.Tint, new(0, 0, q), [new(inner, 0, z), new(outer, 0, z), new(outer, low, z), new(inner, high, z)]);
            }
            NorseSkin(m, c.Foot.Material, c.Foot.Tint, new(side, 0, 0), [new(outer, 0, -2.5f), new(outer, 0, -2.2f), new(outer, low, -2.2f), new(outer, low, -2.5f)]);
            NorseShell(m, little, [[new(inner, high, z1), new(outer, low, z1), new(outer, low, -2.6f), new(inner, high, -2.6f)]], 0.11f, 2.6f, KitMaterial.Planks, c.Main.Afar, v => v.X * side > 0.9f || v.X * side < -0.9f);
            foreach (float z in (ReadOnlySpan<float>)[z1 - 0.3f, 0.2f]) NorsePillar(m, outer - side * 0.2f, z, 0, low - 0.04f, 0.2f, KitMaterial.Timber, wood, false, 0);
            if (!m.Far) m.Beam(KitMaterial.Timber, wood, new(outer - side * 0.2f, low - 0.03f, z1 - 0.05f), new(outer - side * 0.2f, low - 0.03f, -2.2f), 0.16f, 0.16f);
            NorseOven(m, mid, -0.55f, 1.12f, 0.85f, KitMaterial.Rubble, c.Look.Stone, clay);
            Flue(mid - side * 0.4f, -2.35f, 5.6f);
            NorseWoodpile(m, mid - 0.9f, mid + 0.9f, 0, 0.8f, 0.5f, 0.35f);
        }
        else if (kind == 1)
        {
            // The oven's mouth glows at the back of a broad arch.
            NorseFrame b = c.Frame(m, -hw, hw, -4.7f, 4.6f, NorseBothSides);
            b.Limit = hd + 0.9f;
            shop = -side * 2.1f; signX = side * 0.12f; signZ = 4.6f;
            float at = side * 2.0f;
            b.Raise(ground + 0.2f, c.Foot, (s, w) => s == 0 ? [c.Shop(shop, 1.9f), c.Door(-side * 0.35f, 0.95f, 2.0f, true), new Opening(at, 0, 2.5f, 2.45f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = KitMaterial.Brick, FrameTint = White, Frame = 0.22f, Depth = 1.7f, Landmark = true }] : s == 2 ? Row(3, w, small) : []);
            for (int k = 1; k < n; k++) b.Raise(h, c.Main, (s, w) => Upper(s, w, 4), k == 1 ? 0.3f : 0);
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.8f, 1.0f), c.Roof, c.Main, s => [small with { Y = 0.8f }], seed / 8 % 2 == 0 ? 0 : 0.4f, -1, 0.45f, 0.014f, 0, 0);
            for (int i = 0; i < 2; i++) b.Dormer((i * 2 - 1) * 1.9f, 0.7f, 1.4f, 1.05f, 0.75f, c.Main, little, [small with { Y = 0.18f, H = 0.75f }], seed / 4 % 2 == 1);
            if (!m.Far)
            {
                var back = new Facade(new(at, 0, 4.6f - 1.69f), Vector3.UnitX);
                m.Quad(KitMaterial.Brick, Rgb(0.8f, 0.72f, 0.68f), back.At(-1.35f, 0), back.At(1.35f, 0), back.At(1.35f, 2.6f), back.At(-1.35f, 2.6f));
                m.Slab(back, KitMaterial.Rubble, c.Look.Stone, -1.1f, 1.1f, 0.62f, 0.8f, 0.35f);
                Vector2[] mouth = new Opening(0, 0.82f, 1.1f, 0.85f, Head.Round).Outline(m.Pick(4, 2, 1));
                m.Poly(KitMaterial.Iron, Rgb(0.30f, 0.16f, 0.10f), mouth.Select(p => back.At(p, 0.02f)).ToArray());
                m.Quad(KitMaterial.Plaster, Rgb(1, 0.48f, 0.14f), back.At(-0.42f, 0.84f, 0.03f), back.At(0.42f, 0.84f, 0.03f), back.At(0.3f, 1.12f, 0.03f), back.At(-0.3f, 1.12f, 0.03f));
            }
            b.Stack(at, 0.2f, 0.9f, 1.25f, KitMaterial.Brick, White);
        }
        else if (kind == 2)
        {
            // A low bakehouse before a tall house, the dome of the oven coming out of its corner.
            NorseFrame b = c.Frame(m, -hw, hw, -4.7f, -0.2f, NorseBothSides), low = c.Frame(m, side > 0 ? 0.006f - hw : -1.5f, side > 0 ? 1.5f : hw - 0.006f, -0.2f, 4.5f, side > 0 ? Sides.Left : Sides.Right);
            low.Skip = Sides.Back; low.Limit = hd + 0.9f;
            shop = -side * 0.7f; signX = side * 1.25f; signZ = 4.5f;
            b.Raise(ground, c.Foot, (s, w) => s == 2 ? Row(3, w, small) : []);
            for (int k = 1; k < n + 1; k++) { int f = k; b.Raise(h, c.Main, (s, w) => s != 0 ? Upper(s, w, 3) : f == 1 ? [] : Upper(s, w, 3).Where(o => o.X * side < 1)); }
            b.Cover(true, b.Deep / 2 * Draw(rng, 1.2f, 1.5f), c.Roof, c.Main, s => [small with { Y = 0.7f }], seed / 8 % 2 == 0 ? 0 : 0.45f, -1, 0.4f, 0.014f);
            low.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(shop + side * 1.24f - side * 0.3f, 2.3f), c.Door(-side * 1.9f, 0.95f, 2.0f, true)] : []);
            low.Cover(false, low.Width / 2 * 0.85f, little, c.Main, s => s == 0 ? [c.Hatch(0.35f, 0.9f, 1.2f)] : [], 0, 0, 0.014f, 0.4f);
            shop += side * 0.94f - side * 1.24f;
            float x = side * 2.65f, z = 1.35f;
            NorseOven(m, x, z, 1.28f, 1.0f, KitMaterial.Rubble, c.Look.Stone, clay);
            Flue(side * 2.9f, 0.2f, b.Ridge + 0.5f);
            NorseWoodpile(m, side > 0 ? 1.7f : -3.9f, side > 0 ? 3.9f : -1.7f, 0, 3.35f, 0.9f, 0.4f);
        }
        else
        {
            // The oven stands in a corner of the yard under a roof of its own.
            NorseFrame b = c.Frame(m, side > 0 ? 0.012f - hw : -0.55f, side > 0 ? 0.55f : hw - 0.012f, -0.9f, 4.55f, side > 0 ? Sides.Left : Sides.Right), back = c.Frame(m, -hw, hw, -4.7f, -0.9f, NorseBothSides);
            b.Skip = Sides.Back; b.Limit = hd + 0.9f;
            shop = -side * 1.35f; signX = side * 0.35f; signZ = 4.55f;
            int yard = side > 0 ? 1 : 3;
            back.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(side * 2.4f, 1.0f, 2.0f)] : s == 2 ? Row(3, w, small) : []);
            for (int k = 1; k < n; k++) back.Raise(h, c.Main, (s, w) => s == 0 ? [pane with { X = side * 2.4f }] : s == 2 ? Row(3, w, small) : [small]);
            back.Cover(true, back.Deep / 2 * 1.1f, c.Roof, c.Main, s => [small with { Y = 0.5f, H = 0.7f }], 0, -1, 0.4f, 0.014f);
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(-side * 0.1f + side * 0.45f, 1.9f), c.Door(-side * 1.55f, 0.95f, 2.0f, true)] : s == yard ? [small] : []);
            shop = -side * (hw - 0.55f) / 2 - side * 0.0f + side * 0.35f;
            for (int k = 1; k < n; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == yard ? [pane with { Shutters = 0 }] : [], k == 1 ? 0.3f : 0);
            b.Close(); (b.Z0, b.Skip) = (-4.69f, Sides.None);
            b.Cover(false, b.Width / 2 * Draw(rng, 1.25f, 1.6f), c.Roof, c.Main, s => [small with { Y = 0.55f }], 0, 0, 0.3f, 0.4f, 0, 0.08f);
            NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.4f);
            float x = side * 2.45f, z = 2.1f, w2 = 1.42f;
            if (!m.Far) NorseOven(m, x, z - 0.35f, 1.12f, 0.9f, KitMaterial.Brick, White, clay);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) foreach (int q in m.Far ? (ReadOnlySpan<int>)[1] : (ReadOnlySpan<int>)[-1, 1]) NorsePillar(m, x + s * (w2 - 0.12f), z + q * 1.75f, 0, 2.5f, 0.18f, KitMaterial.Timber, wood, false, 0);
            NorseShell(m, little, [[new(x + w2 + 0.1f, 2.4f, z + 2.1f), new(x + w2 + 0.1f, 2.4f, z - 2.1f), new(x, 3.7f, z - 2.1f), new(x, 3.7f, z + 2.1f)], [new(x - w2 - 0.1f, 2.4f, z - 2.1f), new(x - w2 - 0.1f, 2.4f, z + 2.1f), new(x, 3.7f, z + 2.1f), new(x, 3.7f, z - 2.1f)]], 0.11f, 2.5f, KitMaterial.Planks, wood);
            Flue(x, z - 1.95f + 0.45f, 5.1f);
            back.Stack(-side * 2, -3.4f, 0.5f, 0.8f, c.FlueWork, c.Flue, true);
        }
        NorseCounter(m, shop - 0.95f, shop + 0.95f, 0.93f, signZ, wood, 0);
        if (seed / 4 % 2 == 1) NorseAwning(m, shop - 1.2f, shop + 1.2f, ground - 0.12f, signZ + 0.03f, 1.0f, Rgb(0.98f, 0.92f, 0.78f), seed % 3 == 0 ? Rgb(0.76f, 0.28f, 0.2f) : seed % 3 == 1 ? Rgb(0.84f, 0.62f, 0.26f) : 0, wood);
        NorseSign(m, signX, ground - 0.02f, signZ + 0.02f, 0.95f, seed % 3 == 2 ? NorseEmblem.Loaf : NorseEmblem.Pretzel, c.Trim, Rgb(0.80f, 0.50f, 0.22f));
        for (int i = 0; i < 3; i++) NorseSack(m, shop - side * (1.35f - i % 2 * 0.4f), 0, signZ + 0.4f + i / 2 * 0.45f, 0.28f, Rgb(0.98f, 0.93f, 0.82f));
        m.Anchor("torch", new(shop, 2.55f, signZ + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4, 5);
        return m.Mesh;
    }

    /// <summary>
    /// A craftsman's house: his trade goes by the seed and shows in the open front, and above it is the loft where cloth, hides
    /// or yarn dry in the wind.
    /// </summary>
    private static KitMesh NorseWorkhouse(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 4.73f, z0 = -5.2f, z1 = 4.95f, recess = 3.1f;
        var trade = (NorseTrade)(seed % 6);
        int shape = (seed / 6 + seed) % 4;
        bool dries = trade is NorseTrade.Weaver or NorseTrade.Dyer or NorseTrade.Tanner;
        float side = (seed / 2 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.95f, 3.2f), h = Draw(rng, 2.4f, 2.6f);
        uint wood = c.Look.Post;
        Opening pane = c.Pane(0.9f, 1.1f, seed % 3 == 0), small = c.Pane(0.7f, 0.85f), hatch = c.Hatch(0.2f, 1.1f, 1.75f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        float open0 = -hw, open1 = hw;

        void Below(float a, float e, float back)
        {
            NorseFrame low = c.Frame(m, a + 0.004f, e - 0.004f, z0, back, NorseBothSides);
            low.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(side * w * 0.32f, 1.0f, 2.05f), c.Hatch(1.0f, 1.2f, 0.95f) with { X = -side * w * 0.2f }] : s == 2 ? Row(2, w, small) : []);
            low.Close();
            NorseOpenFront(m, c, a, e, back, z1, ground, e - a > 7 ? 3 : 2, c.Foot);
        }
        // An upper floor with its front left open behind a rail, and things on a pole in it.
        void Drying(NorseFrame b, float tall, float under)
        {
            const float walk = 1.05f;
            float y = b.Y, front = b.Z1;
            b.Close();
            b.Z1 = front - walk;
            m.Quad(KitMaterial.Planks, Times(wood, 1.1f), new(b.X0, y, front - walk), new(b.X0, y, front), new(b.X1, y, front), new(b.X1, y, front - walk), Vector3.UnitX);
            if (m.Near) m.Box(KitMaterial.Timber, wood, new(b.X0 + 0.004f, y - 0.18f, front - 0.03f), new(b.X1 - 0.004f, y + 0.03f, front + 0.02f), Sides.None, Vector3.UnitX);
            b.Raise(tall, c.Boards, (s, w) => s == 0 ? [c.Door(side * 1.0f, 0.9f, 1.9f) with { Y = 0.03f, Fill = Fill.Boards }, c.Hatch(0.9f, 0.8f, 0.9f) with { X = -side * 1.6f }] : s == 2 ? Row(2, w, small) : [small]);
            b.Close();
            NorseGallery(m, b.Side(0), 0.01f + b.X0 - (b.X0 + b.X1) / 2, b.X1 - (b.X0 + b.X1) / 2 - 0.01f, y, walk, y + tall - under, y, 3, seed % 2 == 0 ? NorseRail.Bars : NorseRail.Crosses, wood, wood, 3, KitMaterial.Timber, false);
            if (dries) NorseHangings(m, trade, b.X0 + 0.35f, b.X1 - 0.35f, y + tall - under - 0.12f, front - 0.34f, 1.65f, seed);
            else NorseCask(m, b.X0 + 0.8f, y, front - 0.6f, 0.28f, 0.75f, wood);
        }

        if (shape == 0)
        {
            Below(-hw, hw, z1 - recess);
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
            b.Limit = 6.3f; b.Y = ground;
            b.Raise(h, c.Main, (s, w) => s == 0 ? Row(3, w, pane) : s == 2 ? Row(2, w, small) : []);
            Drying(b, 2.35f, 0);
            b.Z1 = z1;
            b.Cover(false, hw * Draw(rng, 0.95f, 1.2f), c.Roof, c.Boards, s => s == 0 ? [hatch with { Y = 0.35f }] : [small with { Y = 0.7f }], 0, 0, 0.014f, 0.45f, 0, 0.1f);
            if (!m.Far) m.Quad(KitMaterial.Planks, Times(wood, 0.8f), new(-hw, b.Y - 0.004f, z1 - 1.05f), new(hw, b.Y - 0.004f, z1 - 1.05f), new(hw, b.Y - 0.004f, z1), new(-hw, b.Y - 0.004f, z1), Vector3.UnitX);
            NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.45f);
            NorseHoist(m, b.Y + 2.45f, z1, 0.95f, wood, c.Look.Shingle, true);
            b.Stack(-side * 2.3f, -1.9f, 0.6f, 0.9f, c.FlueWork, c.Flue);
        }
        else if (shape == 1)
        {
            Below(-hw, hw, z1 - recess);
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
            b.Limit = 6.3f; b.Y = ground;
            for (int k = 0; k < 1 + seed / 8 % 2; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? Row(4, w, pane) : s == 2 ? Row(2, w, small) : [small], k == 0 ? 0.35f : 0);
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.72f, 0.9f), c.Roof, c.Main, s => [small with { Y = 0.9f }], 0, -1, 0.45f, 0.014f, 0.5f);
            b.Dormer(side * 1.6f, 0, 2.9f, 1.4f, 1.9f, c.Main, little, [hatch], false, 0.4f);
            using (m.At(side * 1.6f, 0, 0)) NorseHoist(m, b.Y + 2.4f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            b.Dormer(-side * 2.4f, 0.8f, 1.5f, 1.05f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.75f }], seed % 2 == 0);
            if (dries) NorseHangings(m, trade, -hw + 0.3f, hw - 0.3f, ground - 0.42f, z1 + 0.5f, 1.35f, seed);
            b.Stack(-side * 2.6f, -1.4f, 0.6f, 0.9f, c.FlueWork, c.Flue);
        }
        else if (shape == 2)
        {
            // A tall house, and beside it an open shed for the work.
            float cut = side * 0.55f, a = side > 0 ? -hw : cut, e = side > 0 ? cut : hw;
            NorseFrame b = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, z0, z1, NorseBothSides);
            b.Clear = ground; b.Limit = 6.3f;
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(-side * 0.75f, 1.8f), c.Door(side * 1.35f, 1.0f, 2.0f, true)] : s == 2 ? Row(2, w, small) : []);
            NorseCounter(m, (b.X0 + b.X1) / 2 - side * 0.75f - 0.85f, (b.X0 + b.X1) / 2 - side * 0.75f + 0.85f, 0.93f, z1, wood, trade == NorseTrade.Potter ? 1 : trade == NorseTrade.Weaver ? 3 : 4);
            int inner = side > 0 ? 3 : 1;
            for (int k = 0; k < 2; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == 2 ? Row(2, w, small) : s == inner && k > 0 ? Row(2, w, small) : [], k == 0 ? 0.3f : 0);
            b.Cover(false, b.Width / 2 * Draw(rng, 1.25f, 1.6f), c.Roof, c.Main, s => [hatch with { Y = 0.3f, H = 1.5f, W = 1.0f }], 0, 0, 0.014f, 0.4f, 0, 0.1f);
            NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.4f);
            using (m.At((b.X0 + b.X1) / 2, 0, 0)) NorseHoist(m, b.Y + 2.1f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            Below(a, e, z1 - recess - 0.6f);
            NorseFrame loft = c.Frame(m, a, e, z0, z1, NorseBothSides);
            loft.Y = ground;
            loft.Raise(0.9f, c.Boards);
            loft.Cover(true, loft.Deep / 2 * 0.62f, little, c.Boards, null, 0, -1, 0.45f, 0.014f, 0.8f, 0.15f);
            loft.Dormer((a + e) / 2, 0.5f, 1.9f, 1.15f, 0.8f, c.Boards, little, [c.Hatch(0.12f, 1.1f, 0.95f)], true);
            if (dries) NorseHangings(m, trade, a + 0.3f, e - 0.3f, ground - 0.38f, z1 + 0.28f, 1.4f, seed);
            b.Stack((b.X0 + b.X1) / 2 + side * 0.9f, -1.9f, 0.6f, 0.85f, c.FlueWork, c.Flue);
            (open0, open1) = (a, e);
        }
        else
        {
            // Two drying floors one above the other, under a hipped roof.
            Below(-hw, hw, z1 - recess);
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
            b.Limit = 6.3f; b.Y = ground;
            float eave = 0.5f, pitch = Draw(rng, 0.8f, 1.05f);
            Drying(b, 2.4f, 0);
            b.Z1 = z1;
            b.Reach(0, 0.25f, wood);
            b.Raise(h * 0.95f, c.Main, (s, w) => s == 0 ? Row(4, w, pane) : s == 2 ? Row(2, w, small) : [small]);
            b.Cover(true, b.Deep / 2 * pitch, c.Roof, c.Main, s => [small with { Y = 0.4f, H = 0.7f }], 0.5f, -1, eave, 0.014f);
            m.Quad(KitMaterial.Planks, Times(wood, 0.8f), new(-hw, ground + 2.396f, z1 - 1.05f), new(hw, ground + 2.396f, z1 - 1.05f), new(hw, ground + 2.396f, z1), new(-hw, ground + 2.396f, z1), Vector3.UnitX);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) b.Dormer(s * 2.1f, 0.8f, 1.4f, 1.05f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.75f }], seed % 2 == 0);
            b.Stack(-side * 1.4f, -1.5f, 0.6f, 0.9f, c.FlueWork, c.Flue);
        }
        NorseCraft(m, trade, open0 + 0.35f, open1 - 0.35f, z1 - recess, z1, ground, wood, seed);
        NorseSign(m, (open0 + open1) / 2 + side * 0.25f, ground - 0.14f, z1 - 0.02f, 0.92f, NorseEmblemOf(trade), c.Trim, c.Look.Trim);
        m.Anchor("torch", new(open0 + 0.5f, 2.4f, z1 + 0.05f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.75f, 5.5f);
        return m.Mesh;
    }

    /// <summary>
    /// A brewery: the malt house with its cowls and hoist, the brewhouse with a wide door and a great chimney, and casks
    /// wherever there is room.
    /// </summary>
    private static KitMesh NorseBrewhouse(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 6.45f, hd = 7;
        int kind = seed % 4, n = 3 + (c.Main.Stuff == NorseStuff.Round ? 0 : NorseDeal(seed, 7, 2));
        float side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 3.3f, 3.7f), h = Draw(rng, 2.4f, 2.6f);
        uint wood = c.Look.Post;
        Opening vent = c.Hatch(0.8f, 0.65f, 0.75f), hatch = c.Hatch(0.2f, 1.25f, 1.9f), pane = c.Pane(0.95f, 1.15f), small = c.Pane(0.7f, 0.9f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.85f };
        Opening Wide(float x) => new(x, 0, 2.7f, 2.75f, Head.Round, Fill.Door) { FrameMaterial = c.East ? c.TrimWork : KitMaterial.Ashlar, FrameTint = c.East ? c.Trim : c.Look.Dressed, Frame = 0.26f, Depth = 0.35f, Tint = c.Leaf, Landmark = true };
        NorseCoat stone = c.Foot.Stuff is NorseStuff.Boards or NorseStuff.Painted or NorseStuff.Logs or NorseStuff.Round ? new(NorseStuff.Rubble, c.Look.Stone, wood) : c.Foot;
        NorseCoat loft = c.Main.Stuff == NorseStuff.Round ? c.Boards : c.Main;
        IEnumerable<Opening> Malt(int s, float w, int k) => s == 0 ? [hatch, vent with { X = -w * 0.32f }, vent with { X = w * 0.32f }] : s == 2 ? Row(m.Middle ? 1 : 3, w, vent) : Row(4, w, vent);
        void Cowl(NorseFrame b, float z, float size) { using var _ = m.At((b.X0 + b.X1) / 2, 0, 0); NorseLouvre(m, b.Ridge - 0.06f, z, size, c.Look); }
        void Heap(float x, float z)
        {
            // Casks lying in a heap, held by a chock.
            for (int i = 0; i < 3; i++) NorseCask(m, x + (i - 1) * 0.86f, 0, z, 0.42f, 1.05f, Rgb(0.9f, 0.76f, 0.6f), true);
            for (int i = 0; i < 2; i++) NorseCask(m, x + (i - 0.5f) * 0.86f, 0.74f, z, 0.42f, 1.05f, Rgb(0.82f, 0.68f, 0.54f), true);
        }
        float front, heap, stand;

        if (kind is 0 or 2)
        {
            // Malt house and brewhouse side by side, their gables to the street, or the brewhouse turned the other way.
            float cut = side * 0.75f;
            NorseFrame b = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, -6.6f, 5.9f), low = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, -6.6f, kind == 0 ? 4.6f : 3.4f);
            low.Skip = side > 0 ? Sides.Left : Sides.Right;
            b.Limit = hd + 0.9f;
            int near = side > 0 ? 1 : 3;
            b.Raise(ground, stone, (s, w) => s == 0 ? [Wide(0), small with { X = -w * 0.37f, Y = 1.3f }, small with { X = w * 0.37f, Y = 1.3f }] : s == 2 ? Row(2, w, small) : s == near ? [] : Row(3, w, small with { Y = 1.3f }));
            for (int k = 1; k < n; k++) { int f = k; b.Raise(h, k == 1 ? c.Main : loft, (s, w) => s == near && f == 1 ? [] : Malt(s, w, f), k == 1 ? 0.35f : 0); }
            b.Cover(false, b.Width / 2 * Draw(rng, 1.0f, 1.3f), c.Roof, c.Main, s => [hatch with { Y = 0.5f }, vent with { X = -1.7f, Y = 0.7f }, vent with { X = 1.7f, Y = 0.7f }], kind == 2 ? 0.35f : 0, 0, 0.3f, 0.45f, 0, 0);
            if (kind == 0) NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.45f);
            using (m.At((b.X0 + b.X1) / 2, 0, 0)) NorseHoist(m, b.Y + 2.75f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, true);
            low.Raise(ground + 0.5f, stone, (s, w) => s == 0 ? [Wide(-side * 0.6f), small with { X = side * 1.9f, Y = 1.3f, W = 0.8f, H = 1.3f }] : s == 2 ? Row(2, w, pane) : Row(3, w, pane));
            low.Skip = Sides.None;
            if (kind == 0) low.Cover(false, low.Width / 2 * 1.15f, little, c.Boards, s => [hatch with { Y = 0.3f }], 0, 0, 0.3f, 0.4f);
            else low.Cover(true, low.Deep / 2 * 0.72f, little, c.Boards, s => [vent with { Y = 1.2f }], 0, -1, 0.4f, 0.3f, 0, 0.12f);
            low.Stack((low.X0 + low.X1) / 2 + side * 1.2f, -2.2f, 1.6f, 1.45f, KitMaterial.Brick, White);
            Cowl(b, 2.4f, 1.15f); Cowl(b, -1.6f, 1.15f);
            front = low.Z1; heap = (low.X0 + low.X1) / 2 + side * 1.2f; stand = 5.95f;
            if (kind == 2)
            {
                // A pentice for the casks.
                NorseShell(m, little, [[new(low.X0 + 0.05f, 3.25f, front + 0.02f), new(low.X1 + 0.1f, 3.25f, front + 0.02f), new(low.X1 + 0.1f, 2.35f, front + 2.6f), new(low.X0 + 0.05f, 2.35f, front + 2.6f)]], 0.1f, 2.4f, KitMaterial.Planks, wood);
                for (int i = 0; i < 3; i++) NorsePillar(m, low.X0 + 0.25f + (low.X1 - low.X0 - 0.5f) * i / 2, front + 2.4f, 0, 2.38f, 0.2f, KitMaterial.Timber, wood, false, 0);
                heap = (low.X0 + low.X1) / 2 + side * 0.9f; front += 0.5f;
            }
        }
        else if (kind == 1)
        {
            // One long house, its high roof full of malt, and a yard of casks before it.
            NorseFrame b = c.Frame(m, -hw, hw, -6.6f, 3.6f);
            b.Limit = hd + 0.9f;
            b.Raise(ground, stone, (s, w) => s == 0 ? [Wide(side * 1.2f), .. new[] { -4.9f, -2.9f, 4.6f }.Select(x => pane with { X = side * x }), c.Door(-side * 1.3f, 1.05f, 2.1f, true)] : Row(3, w, pane));
            b.Raise(h, c.Main, (s, w) => Row(s % 2 == 0 ? 6 : 4, w, vent), 0.4f);
            b.Cover(true, b.Deep / 2 * Draw(rng, 1.1f, 1.35f), c.Roof, c.Main, s => [vent with { Y = 0.7f, X = -1.2f }, vent with { Y = 0.7f, X = 1.2f }, vent with { Y = 2.7f }], 0.4f, -1, 0.5f, 0.45f);
            b.Dormer(side * 1.2f, 0, 3.5f, 1.7f, 2.3f, c.Main, little, [hatch], false, 0.45f);
            using (m.At(side * 1.2f, 0, 0)) NorseHoist(m, b.Y + 2.75f, b.Z1, 1.2f, wood, c.Look.Shingle, true);
            for (int i = 0; i < 2; i++) b.Dormer(-side * (1.9f + i * 2.4f), 1.2f, 1.6f, 0.9f, 0.7f, c.Boards, little, [vent with { Y = 0.12f, W = 0.9f, H = 0.65f }], true);
            foreach (float x in (ReadOnlySpan<float>)[-2.6f, 2.6f])
                using (m.At(x, 0, (b.Z0 + b.Z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 1.2f, c.Look);
            b.Stack(-side * 4.6f, -4.4f, 1.2f, 1.45f, KitMaterial.Brick, White);
            front = 3.9f; heap = -side * 4.2f; stand = 5.3f;
            NorseTrough(m, side * 4.9f - 1.2f, side * 4.9f + 1.2f, 4.6f, wood, Rgb(0.42f, 0.52f, 0.56f));
        }
        else
        {
            // A kiln like a tower, with one great cowl, between a malt floor and the brewhouse.
            const float t = 2.45f;
            float x = side * 1.2f;
            NorseFrame b = c.Frame(m, -hw, hw, -6.6f, 1.6f), kiln = c.Frame(m, x - t, x + t, -0.6f, 5.4f);
            b.Raise(ground, stone, (s, w) => s == 0 ? [Wide(-side * 4.2f), pane with { X = side * 5.0f }] : Row(3, w, pane));
            b.Raise(h, c.Main, (s, w) => Row(s % 2 == 0 ? 5 : 3, w, vent), 0);
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.95f, 1.15f), c.Roof, c.Main, s => [vent with { Y = 0.7f }, vent with { Y = 2.2f }], seed / 8 % 2 == 0 ? 0 : 0.4f, -1, 0.45f, 0.4f);
            b.Dormer(-side * 4.2f, 0, 2.7f, 1.4f, 1.8f, c.Main, little, [hatch with { H = 1.75f }], false, 0.4f);
            kiln.Raise(ground + 0.4f, stone, (s, w) => s == 0 ? [c.Door(0, 1.3f, 2.2f, true)] : s == 2 ? [] : [vent with { X = side * (s == 1 ? -1 : 1) * 1.6f }]);
            kiln.Raise(h * 1.6f, c.East ? loft : c.Boards, (s, w) => s == 2 ? [] : [hatch with { Y = 0.4f }, vent with { X = -1.6f, Y = 2.4f }, vent with { X = 1.6f, Y = 2.4f }], 0);
            kiln.Cover(false, Draw(rng, 4.4f, 5.4f), c.Roof, c.Main, null, 1, 1, 0.35f);
            using (m.At(x, 0, 2.4f)) NorseLouvre(m, kiln.Ridge - 0.5f, 0, 1.5f, c.Look);
            using (m.At(x, 0, 0)) NorseHoist(m, kiln.Y - 1.35f, 5.4f, 1.2f, wood, c.Look.Shingle, true);
            b.Stack(-side * 3.0f, -3.6f, 1.2f, 1.4f, KitMaterial.Brick, White);
            front = 2.0f; heap = -side * 3.3f; stand = 5.9f;
        }
        Heap(heap, front + 0.65f);
        for (int i = 0; i < m.Pick(c.East ? 2 : 3, c.East ? 0 : 1, 0); i++) NorseCask(m, heap - 0.8f + i * 0.8f, 0, front + 1.75f + i % 2 * 0.3f, 0.34f, 0.95f, i % 2 == 0 ? wood : Rgb(0.9f, 0.76f, 0.6f));
        NorseSign(m, kind is 0 or 2 ? side * 0.4f : side * 3.1f, ground - 0.1f, kind is 0 or 2 ? 5.95f : kind == 1 ? 3.65f : 1.65f, 1.0f, NorseEmblem.Cask, c.Trim, c.Look.Trim);
        for (int i = 0; i < m.Pick(3, 1, 0); i++) NorseSack(m, -heap * 0.6f + i * 0.5f, 0, stand + 0.3f, 0.3f, Rgb(0.95f, 0.86f, 0.68f));
        m.Anchor("torch", new(-side * 0.2f, 2.8f, kind is 0 or 2 ? 6.05f : 3.8f), Vector3.UnitZ);
        m.Mesh.Footprint = new(6.5f, 7);
        return m.Mesh;
    }

    private static KitMesh NorseBakery(int seed, int lod)
    {
        var rng = new Rng(seed * 233 + 29);
        return NorseBakehouse(new Mason("norse bakery", seed, lod), seed, rng, NorseHome.Of(seed, 12, rng));
    }

    private static KitMesh NorseWorkshop(int seed, int lod)
    {
        var rng = new Rng(seed * 239 + 31);
        return NorseWorkhouse(new Mason("norse workshop", seed, lod), seed, rng, NorseHome.Of(seed, 13, rng));
    }

    private static KitMesh NorseBrewery(int seed, int lod)
    {
        var rng = new Rng(seed * 241 + 37);
        return NorseBrewhouse(new Mason("norse brewery", seed, lod), seed, rng, NorseHome.Of(seed, 14, rng));
    }
}
