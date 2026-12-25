// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where people work with their hands in sight of the street.
public static partial class Architecture
{
    /// <summary>Whose workshop it is, by what stands in it.</summary>
    private enum EnglishCraft { Weaver, Dyer, Tanner, Potter, Cooper, Carpenter }

    /// <summary>A craftsman's house: he lives in one half of it, works in the other behind open posts, and dries what he has made in the loft above.</summary>
    /// <param name="plan">0 a gabled house with the shop under a roof of its own beside it; 1 all under one long roof; 2 the shop under a gable to the street, the house behind and beside it.</param>
    private static KitMesh EnglishWorkshop(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan, EnglishCraft craft)
    {
        var rng = new Rng(seed * 53 + 31);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1, high = 3.0f;
        const float hw = 4.42f, z0 = -5.1f;
        float home = plan == 2 ? 3.6f : 3.9f, split = s * (hw - home), z1 = plan == 1 ? 4.6f : 4.8f, zs = plan == 1 ? 4.6f - (k.Framed ? 0.3f : 0) : plan == 2 ? 4.7f : 3.7f, zb = -0.5f;
        float hx0 = Math.Min(split, s * hw), hx1 = Math.Max(split, s * hw), wx0 = Math.Min(-s * hw, split), wx1 = Math.Max(-s * hw, split), ww = wx1 - wx0, wx = (wx0 + wx1) / 2;

        // Where the family lives.
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(i, i == 0 ? high : Draw(rng, 2.4f, 2.7f), 2, i == 1 ? 0.3f : 0);
        float front = (plan == 2 ? 3.4f : plan == 1 ? zs : z1 - (k.Framed ? 0.3f : 0));
        EnglishHouse house = EnglishRange(m, k, storeys, plan == 1 ? -hw : hx0, plan == 1 ? hw : hx1, z0, front, top, k.Pitch * (top == EnglishTop.Eaves ? 0.72f : 1), HomeOpenings);
        KitMaterial back = k.Low;
        // The loft over the shop: slats all round, so that the wind goes through.
        float loft = plan == 1 ? 0 : 2.2f, over = high + loft;
        EnglishHouse shop = house;
        if (plan != 1)
        {
            var slats = new EnglishStorey(loft, KitMaterial.Planks, Times(k.Oak, 1.05f));
            shop = EnglishRange(m, k with { Frame = EnglishTimber.None }, [slats], wx0, wx1, z0 + 0.6f, zs, plan == 2 ? EnglishTop.Gable : EnglishTop.Eaves, plan == 2 ? 1.25f : k.Pitch * 0.62f, (_, _, _, _) => [], true, high);
            for (int e = 0; e < 4; e++)
            {
                if (e == (s > 0 ? 1 : 3) || e == 2) continue;
                Facade f = Facade.Around(e, wx0, wx1, z0 + 0.6f, zs, high);
                float half = (e % 2 == 0 ? ww : zs - z0 - 0.6f) / 2;
                if (e == 0 || !m.Far) EnglishLoft(m, f, 0.25f - half, half - 0.25f, 0.32f, loft - 0.25f, k.Oak, e == 0 ? 3 : 4);
            }
        }
        Shop();

        if (house.Across && plan != 1) EnglishRoofLight(m, k, (hx0 + hx1) / 2, house.Front, house.Eaves, house.Slope, house.Rise, n, true, true);
        if (plan == 1) for (int t = -1; t <= 1; t += 2) EnglishRoofLight(m, k, t * 2.2f, house.Front, house.Eaves, house.Slope, house.Rise, n + 1, t * s > 0, t > 0);
        house.Stack(m, plan == 1 ? s * 0.8f : house.Across ? s * 0.3f : s * 0.55f, house.Across ? -0.3f : -0.2f, 0.9f, 0.75f, 1.1f, k.Stack, k.StackTint);
        EnglishTrade sign = craft switch { EnglishCraft.Weaver or EnglishCraft.Dyer => EnglishTrade.Cloth, EnglishCraft.Tanner => EnglishTrade.Boot, EnglishCraft.Potter => EnglishTrade.Pot, EnglishCraft.Cooper => EnglishTrade.Cask, _ => EnglishTrade.Star };
        EnglishSign(m, split + s * 0.3f, high - 0.15f, front, sign, k.Paint, k.Gilt, 1);
        m.Mesh.Footprint = new(4.75f, 5.5f);
        return m.Mesh;

        List<Opening> HomeOpenings(int i, int at, float wide, float tall)
        {
            if (plan == 1)
            {
                // Under one roof only the upper floor runs across; below it the shop is left open.
                float door = s * (hw - 1.0f);
                if (i == 0 && at == 0) return [k.Door(door, 0.95f, 2.15f), k.Window(door - s * 1.75f, 0.95f, 1.1f, 1.3f, true), new Opening(wx, 0, ww - 0.5f, high - 0.35f, Head.Flat, m.Far ? Fill.Dark : Fill.Open) { Frame = 0, Depth = 0.29f, Landmark = true }];
                if (at == 0) return Row(5, wide, k.Window(0, 0.85f, 0.9f, Math.Min(1.3f, tall - 1.15f)));
                return i == 0 ? at == 2 ? [k.Door(1.2f, 0.95f, 2.1f)] : [] : Row(2, wide, k.Window(0, 0.9f, 0.8f, 1.05f));
            }
            bool hidden = at == (s > 0 ? 3 : 1);
            if (i == 0) return at == 0 ? [k.Door(s * (wide / 2 - 0.95f), 0.95f, 2.15f), k.Window(-s * (wide / 2 - 1.15f), 0.95f, 1.1f, 1.3f, true)] : at == 2 ? [k.Window(0, 1, 0.8f, 1.1f, true)] : [];
            List<Opening> holes = Row(at == 0 ? 2 : hidden ? 0 : 2, wide, k.Window(0, 0.85f, at == 0 && !k.Shut ? 1.05f : 0.8f, Math.Min(1.35f, tall - 1.15f)));
            if (i == floors - 1 && at == 0 && top is not (EnglishTop.Eaves or EnglishTop.Hip)) holes.Add(EnglishAttic(k, tall, 0, 3.2f));
            return holes;
        }

        // The shop itself: a back wall, one side wall, posts in front, and his work in it.
        void Shop()
        {
            float zf = zs - 0.14f, free = -s * hw;
            Facade behind = new(new(wx, 0, zb), Vector3.UnitX);
            uint inside = Times(k.LowTint, 0.86f);
            // Under one roof the front wall of the house is cut away; its inner side needs a face of its own.
            float wall = plan == 1 ? 0.25f : 0;
            float bx0 = wx0 + (s > 0 ? wall : 0), bx1 = wx1 - (s > 0 ? 0 : wall);
            if (!m.Far || plan != 1) m.Wall(new Facade(new((bx0 + bx1) / 2, 0, zb), Vector3.UnitX), bx1 - bx0, high, m.Far ? [] : [new Opening(-s * 0.9f, 0, 0.95f, 2.05f, Head.Flat, Fill.Boards) { Tint = k.Paint, FrameTint = k.Oak }], back, inside, false);
            if (plan != 1)
            {
                // What lies behind the shop is a store, walled on the outside.
                m.Wall(new Facade(new(wx, 0, z0 + 0.6f), -Vector3.UnitX), ww, high, [], back, k.LowTint, false);
                m.Wall(Facade.Around(s > 0 ? 3 : 1, wx0, wx1, z0 + 0.6f, zb), zb - z0 - 0.6f, high, [], back, k.LowTint, false);
                m.Quad(KitMaterial.Planks, Times(k.Oak, 0.65f), new(wx0, high - 0.004f, zb), new(wx1, high - 0.004f, zb), new(wx1, high - 0.004f, zs), new(wx0, high - 0.004f, zs), Vector3.UnitZ);
            }
            else if (!m.Far)
            {
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    m.Wall(new Facade(new(e < 0 ? bx0 : bx1, 0, (zb + zs - 0.3f) / 2), new(0, 0, e)), zs - 0.3f - zb, high, [], back, inside, false);
                m.Quad(KitMaterial.Planks, Times(k.Oak, 0.65f), new(bx0, high - 0.02f, zb), new(bx1, high - 0.02f, zb), new(bx1, high - 0.02f, zs - 0.3f), new(bx0, high - 0.02f, zs - 0.3f), Vector3.UnitZ);
                m.Wall(new Facade(new((bx0 + bx1) / 2, 0, zs - 0.3f), -Vector3.UnitX), bx1 - bx0, high - 0.02f, [new Opening(-(wx - (bx0 + bx1) / 2), 0, ww - 0.5f, high - 0.35f, Head.Flat, Fill.Open) { Frame = 0, Depth = 0.01f }], back, inside, false);
            }
            if (!m.Far)
            {
                // Posts, the free side open as well where the roof is its own.
                int count = plan == 1 ? 2 : 3;
                for (int i = 0; i < count; i++)
                {
                    float x = plan == 1 ? wx + (i - 0.5f) * 1.7f : free + s * (0.13f + i * (ww - 0.3f) / (count - 1));
                    bool rising = s > 0 || plan == 1;
                    Post(x, zf, rising ? i < count - 1 || plan == 1 : i > 0, rising ? i > 0 || plan == 1 : i < count - 1);
                }
                if (plan != 1) Post(free + s * 0.13f, (zb + zf) / 2, false, false);
                if (plan != 1) foreach (float z in (ReadOnlySpan<float>)[zf]) m.Box(KitMaterial.Timber, k.Oak, new(wx0 + 0.01f, high - 0.26f, z - 0.12f), new(wx1 - 0.01f, high - 0.002f, z + 0.139f), Sides.Top, Vector3.UnitX);
                if (plan != 1) m.Box(KitMaterial.Timber, k.Oak, new(free + s * 0.13f - 0.129f, high - 0.24f, zb), new(free + s * 0.13f + 0.129f, high - 0.002f, zf - 0.12f), Sides.Top | Sides.Ends, Vector3.UnitZ);
            }
            m.Anchor("torch", new(split - s * 0.35f, 2.2f, zs + (plan == 0 ? 0.05f : 0.12f)), Vector3.UnitZ);
            using (m.At(wx, 0, 0)) EnglishCraftScene(m, k, craft, ww - 0.5f, zb + (plan == 1 ? 0.05f : 0), zs, s, n, high);
        }

        void Post(float x, float z, bool right, bool left)
        {
            m.Block(KitMaterial.Timber, k.Oak, x, 0, z, 0.22f, high - 0.26f, 0.22f, Sides.Bottom | Sides.Top, Vector3.UnitY);
            if (!m.Near) return;
            m.Block(KitMaterial.Ashlar, k.Dressed, x, 0, z, 0.34f, 0.2f, 0.34f);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                if (t > 0 ? right : left) m.Beam(KitMaterial.Timber, k.Oak, new(x + t * 0.06f, high - 0.95f, z), new(x + t * 0.74f, high - 0.19f, z), 0.12f, 0.14f, false);
        }
    }

    /// <summary>What a craftsman has about him: his tools, what he is working on, and what is ready.</summary>
    /// <param name="wide">Breadth of the shop, which lies about x = 0 between <paramref name="back"/> and <paramref name="front"/>.</param>
    /// <param name="s">On which side the house is.</param>
    private static void EnglishCraftScene(Mason m, EnglishLook k, EnglishCraft craft, float wide, float back, float front, float s, int n, float high)
    {
        float half = wide / 2;
        if (m.Far)
        {
            if (craft == EnglishCraft.Potter) m.Anchor("torch", new(s * (half - 0.95f), 1.05f, back + 2.19f), Vector3.UnitZ);
            return;
        }
        uint oak = Times(k.Oak, 0.95f), pale = Rgb(0.92f, 0.78f, 0.58f);
        switch (craft)
        {
            case EnglishCraft.Weaver:
            {
                // The loom: four posts, the warp stretched between two beams, and the web coming towards the bench.
                float x = -s * 0.7f, z = front - 1.7f;
                foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                {
                    foreach (int b in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x + a * 0.85f, 0, z + b * 0.6f, 0.12f, b < 0 ? 1.95f : 1.05f, 0.12f, Sides.Bottom, Vector3.UnitY);
                    m.Box(KitMaterial.Timber, oak, new(x + a * 0.85f - 0.05f, 0.9f, z - 0.54f), new(x + a * 0.85f + 0.05f, 1.02f, z + 0.54f), Sides.Ends, Vector3.UnitZ);
                }
                m.Box(KitMaterial.Timber, oak, new(x - 0.79f, 1.78f, z - 0.66f), new(x + 0.79f, 1.9f, z - 0.54f), Sides.Left | Sides.Right, Vector3.UnitX);
                m.Both(KitMaterial.Cloth, Dye(m.Trim), new(x - 0.7f, 0.98f, z + 0.62f), new(x + 0.7f, 0.98f, z + 0.62f), new(x + 0.7f, 0.96f, z), new(x - 0.7f, 0.96f, z));
                m.Both(KitMaterial.Canvas, Rgb(0.98f, 0.95f, 0.86f), new(x - 0.7f, 0.96f, z), new(x + 0.7f, 0.96f, z), new(x + 0.7f, 1.8f, z - 0.6f), new(x - 0.7f, 1.8f, z - 0.6f));
                if (m.Near)
                {
                    m.Box(KitMaterial.Timber, oak, new(x - 0.8f, 1.0f, z + 0.1f), new(x + 0.8f, 1.42f, z + 0.16f), Sides.None, Vector3.UnitX);
                    EnglishBench(m, new Facade(new(x, 0, z + 0.85f), Vector3.UnitX), -0.6f, 0.6f, oak, open: true);
                    CampWheel(m, oak, new(s * (half - 0.7f), 0.62f, front - 1.3f), 0.46f, 6, 12);
                    CampBasket(m, Rgb(0.9f, 0.78f, 0.55f), s * (half - 0.55f), 0, front - 0.65f, 0.3f, 0.36f, KitMaterial.Cloth, Rgb(0.96f, 0.93f, 0.84f), 5);
                }
                EnglishTable(m, s * 0.9f, back + 0.5f, 2.0f, oak, EnglishTrade.Cloth);
                EnglishLine(m, new(-half, high - 0.42f, front - 0.42f), new(-half + 1.4f, high - 0.42f, front - 0.42f), 1.2f, true, 2);
                break;
            }
            case EnglishCraft.Dyer:
            {
                // Three vats, one of them over a fire, and the street hung with colours.
                uint[] dyes = [Rgb(0.16f, 0.26f, 0.62f), Rgb(0.72f, 0.16f, 0.14f), Rgb(0.92f, 0.70f, 0.16f)];
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * 1.45f, z = front - 1.3f - 0.5f * (i % 2);
                    if (i == 1)
                    {
                        m.Lathe(KitMaterial.Brick, Rgb(0.95f, 0.8f, 0.7f), x, z, m.Pick(9, 6, 0), [new(0.72f, 0), new(0.68f, 0.6f), new(0.5f, 0.62f)]);
                        m.Lathe(KitMaterial.Iron, Rgb(1, 0.66f, 0.42f), x, z, m.Pick(9, 6, 0), [new(0.52f, 0.6f), new(0.58f, 0.95f), new(0.5f, 0.95f), new(0.48f, 0.86f)]);
                        m.Lathe(KitMaterial.Plaster, dyes[i], x, z, m.Pick(9, 6, 0), [new(0.5f, 0.87f), new(0.01f, 0.88f)]);
                    }
                    else EnglishTub(m, x, z, 0.62f, 0.85f, oak, KitMaterial.Plaster, dyes[i]);
                    if (m.Near) m.Beam(KitMaterial.Timber, pale, new(x - 0.35f, 0.75f, z + 0.1f), new(x + 0.5f, 1.65f, z - 0.2f), 0.05f, 0.05f, false);
                }
                EnglishLine(m, new(-half, high - 0.32f, front + 0.2f), new(half, high - 0.32f, front + 0.2f), 1.15f, true, m.Pick(7, 5, 0));
                EnglishLine(m, new(-half, high - 0.35f, back + 1.2f), new(half, high - 0.35f, back + 1.2f), 1.6f, true, m.Pick(6, 0, 0));
                break;
            }
            case EnglishCraft.Tanner:
            {
                for (int i = 0; i < 3; i++) EnglishTub(m, (i - 1) * 1.35f, back + 1.1f, 0.58f, 0.5f, Times(oak, 0.8f), KitMaterial.Plaster, Rgb(0.36f, 0.22f, 0.14f));
                // Skins laced into frames.
                for (int i = 0; i < 2; i++)
                {
                    float x = (i == 0 ? -1 : 1) * half * 0.52f;
                    using var _ = m.Within(Matrix4x4.CreateRotationX(-0.16f) * Matrix4x4.CreateTranslation(x, 0.03f, front - 0.75f));
                    foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                    {
                        m.Block(KitMaterial.Timber, oak, e * 0.72f, 0, 0, 0.09f, 2.0f, 0.09f, Sides.Bottom, Vector3.UnitY);
                        m.Box(KitMaterial.Timber, oak, new(-0.675f, e < 0 ? 0.25f : 1.82f, -0.04f), new(0.675f, e < 0 ? 0.34f : 1.91f, 0.04f), Sides.Left | Sides.Right, Vector3.UnitX);
                    }
                    Vector3[] skin = [new(-0.36f, 0.42f, 0), new(-0.12f, 0.6f, 0), new(0.14f, 0.58f, 0), new(0.4f, 0.42f, 0), new(0.52f, 0.85f, 0), new(0.46f, 1.35f, 0), new(0.55f, 1.72f, 0), new(0.14f, 1.68f, 0), new(-0.14f, 1.74f, 0), new(-0.52f, 1.7f, 0), new(-0.44f, 1.2f, 0)];
                    // The outline is hollow between the legs, so it is laid out from its middle.
                    for (int j = 0; j < skin.Length; j++)
                    {
                        Vector3 a = skin[j], b = skin[(j + 1) % skin.Length], c = new(0, 1.12f, 0);
                        uint hide = i == 0 ? Rgb(0.86f, 0.62f, 0.44f) : Rgb(0.66f, 0.44f, 0.30f);
                        m.Poly(KitMaterial.Hide, hide, [c, a, b]);
                        m.Poly(KitMaterial.Hide, hide, [c, b, a]);
                    }
                    if (m.Near) foreach (int e in (ReadOnlySpan<int>)[-1, 1]) for (int j = 0; j < 3; j++) m.Beam(KitMaterial.Rope, White, new(e * 0.68f, 0.7f + 0.45f * j, 0), new(e * 0.48f, 0.75f + 0.42f * j, 0), 0.02f, 0.02f, false);
                }
                CampHeap(m, KitMaterial.Earth, Rgb(0.74f, 0.46f, 0.30f), s * (half - 0.6f), back + 2.4f, 0.65f, 0.55f, 0.5f);
                if (m.Near) for (int i = 0; i < 3; i++) m.Block(KitMaterial.Hide, Times(Rgb(0.72f, 0.5f, 0.36f), 1 - 0.12f * i), -s * (half - 0.7f), 0.12f * i, back + 2.5f, 0.9f - 0.08f * i, 0.115f, 0.6f);
                break;
            }
            case EnglishCraft.Potter:
            {
                // The kiln stands at the back with its fire showing, the ware on boards.
                EnglishOven(m, s * (half - 0.95f), back + 1.25f, 0.82f, KitMaterial.Brick, Rgb(0.9f, 0.76f, 0.68f), Rgb(1, 0.80f, 0.66f));
                for (int j = 0; j < 3; j++)
                {
                    float y = 0.45f + 0.6f * j;
                    m.Box(KitMaterial.Planks, oak, new(-half + 0.1f, y - 0.05f, back + 0.1f), new(half - 2.2f, y, back + 0.5f), Sides.Back, Vector3.UnitX);
                    if (s > 0) EnglishWares(m, new Facade(new(0, y, back + 0.3f), Vector3.UnitX), -half + 0.15f, half - 2.3f, EnglishTrade.Pot, 0.1f);
                }
                // The wheel, with a pot growing on it.
                float x = -s * 0.75f, z = front - 1.35f;
                m.Lathe(KitMaterial.Planks, oak, x, z, m.Pick(12, 7, 0), [new(0.5f, 0.12f), new(0.5f, 0.24f), new(0.06f, 0.25f), new(0.06f, 0.7f), new(0.27f, 0.7f), new(0.27f, 0.76f), new(0.02f, 0.76f)]);
                m.Lathe(KitMaterial.Plaster, Rgb(0.72f, 0.48f, 0.36f), x, z, m.Pick(9, 6, 0), [new(0.1f, 0.76f), new(0.17f, 0.9f), new(0.12f, 1.05f), new(0.09f, 1.0f)]);
                for (int i = 0; i < m.Pick(4, 2, 0); i++) CampJar(m, (i % 2 == 0 ? -1 : 1) * (half - 0.35f - 0.2f * i), front - 0.45f - 0.25f * (i / 2), 0.2f + 0.03f * (i % 3), 0.5f + 0.09f * i, Choose(m.Trim, [Rgb(0.84f, 0.52f, 0.36f), Rgb(0.74f, 0.44f, 0.30f), Rgb(0.60f, 0.62f, 0.46f)]));
                break;
            }
            case EnglishCraft.Cooper:
            {
                for (int i = 0; i < 3; i++) EnglishCask(m, -half + 0.55f + 0.8f * i, 0, back + 0.55f, 0.36f, 0.95f, Times(pale, 0.86f + 0.07f * (i % 3)));
                if (m.Near) for (int i = 0; i < 2; i++) EnglishCask(m, -half + 0.95f + 0.8f * i, 0.95f, back + 0.55f, 0.36f, 0.95f, Times(pale, 0.95f));
                EnglishTun(m, s * (half - 0.75f), 0.05f, back + 1.2f, 0.66f, 1.4f, Times(pale, 0.92f));
                // One is being raised: staves standing in a hoop, splayed at the top.
                float x = -s * 0.5f, z = front - 1.3f;
                int staves = m.Pick(11, 7, 0);
                for (int i = 0; i < staves; i++)
                {
                    var (sin, cos) = MathF.SinCos(MathF.Tau * i / staves);
                    m.Beam(KitMaterial.Planks, Times(pale, 0.88f + 0.05f * (i % 4)), new(x + sin * 0.46f, 0, z + cos * 0.46f), new(x + sin * 0.32f, 0.95f, z + cos * 0.32f), 0.15f, 0.03f, true, new Vector3(sin, 0.1f, cos));
                }
                m.Lathe(KitMaterial.Iron, White, x, z, m.Pick(11, 7, 0), [new(0.37f, 0.84f), new(0.36f, 0.92f), new(0.33f, 0.92f)]);
                if (m.Near)
                {
                    EnglishBench(m, new Facade(new(x + s * 1.35f, 0, z), Vector3.UnitZ), -0.7f, 0.7f, oak, open: true);
                    for (int i = 0; i < 5; i++) m.Beam(KitMaterial.Planks, Times(pale, 0.9f + 0.03f * i), new(s * (half - 0.15f), 0.05f, front - 0.5f - 0.14f * i), new(s * (half + 0.1f), 1.5f, front - 0.6f - 0.14f * i), 0.13f, 0.04f, true, Vector3.UnitX);
                }
                break;
            }
            default:
            {
                // Two trestles with a beam on them, and what has been squared already.
                float z = front - 1.25f;
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Box(KitMaterial.Timber, oak, new(e * 0.95f - 0.07f, 0.68f, z - 0.5f), new(e * 0.95f + 0.07f, 0.8f, z + 0.5f), Sides.None, Vector3.UnitZ);
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1]) if (m.Near) foreach (int u in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(e * 0.95f + u * 0.24f, 0, z + t * 0.4f), new(e * 0.95f, 0.7f, z + t * 0.34f), 0.07f, 0.07f, false);
                }
                m.Box(KitMaterial.Timber, pale, new(-1.9f, 0.8f, z - 0.13f), new(1.8f, 1.04f, z + 0.13f), Sides.None, Vector3.UnitX);
                if (m.Near) m.Box(KitMaterial.Timber, Times(pale, 0.92f), new(-1.5f, 0.8f, z + 0.18f), new(1.95f, 0.98f, z + 0.36f), Sides.None, Vector3.UnitX);
                for (int j = 0; j < 3; j++) for (int i = 0; i < 4 - j; i++) if (m.Near || i == 0) m.Box(KitMaterial.Timber, Times(pale, 0.8f + 0.05f * ((i + j) % 4)), new(-half + 0.1f, 0.2f * j + 0.004f * i, back + 0.1f + 0.24f * i + 0.12f * j), new(half - 0.5f - 0.13f * ((i * 3 + j) % 4), 0.2f * j + 0.19f, back + (m.Near ? 0.32f + 0.24f * i : 1.0f) + 0.12f * j), Sides.Bottom, Vector3.UnitX);
                // A window frame that somebody has ordered leans against the post.
                if (m.Near)
                    using (m.Within(Matrix4x4.CreateRotationX(-0.2f) * Matrix4x4.CreateTranslation(s * (half - 0.65f), 0.02f, back + 2.0f)))
                    {
                        foreach (int e in (ReadOnlySpan<int>)[-1, 0, 1]) m.Block(KitMaterial.Timber, pale, e * 0.42f, 0, 0, 0.09f, 1.5f, 0.09f, Sides.None, Vector3.UnitY);
                        foreach (float y in (ReadOnlySpan<float>)[0.02f, 0.86f, 1.39f]) m.Box(KitMaterial.Timber, Times(pale, 0.95f), new(-0.375f, y, -0.04f), new(0.375f, y + 0.09f, 0.04f), Sides.Left | Sides.Right, Vector3.UnitX);
                    }
                CampHeap(m, KitMaterial.Straw, Rgb(1, 0.9f, 0.7f), 0.2f, z, 1.2f, 0.7f, 0.12f);
                break;
            }
        }
    }
}
