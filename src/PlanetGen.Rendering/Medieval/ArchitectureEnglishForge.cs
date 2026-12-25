// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Iron and corn: the smith's fire, which the street has to be kept from, and the barn, which has to be kept from any fire at all.
public static partial class Architecture
{
    /// <summary>A smithy.</summary>
    /// <param name="plan">0 the forge under a roof on posts before the house; 1 beside a gabled house, open on two sides; 2 a hall with a gable and a wide arch to the street, the hearth against its flank.</param>
    private static KitMesh EnglishSmithy(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan)
    {
        var rng = new Rng(seed * 37 + 41);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        const float hw = 3.55f, z0 = -3.1f;
        float s = n / 3 % 2 == 0 ? 1 : -1, high = 2.75f;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(k.Framed && floors == 1 ? 1 : i, i == 0 ? high + (plan == 2 ? 0.35f : 0) : Draw(rng, 2.2f, 2.5f), 3, 0);
        bool low = !(k.Framed && floors == 1);

        if (plan == 0)
        {
            const float front = 0.75f;
            float home = -s * 2.35f, up = floors > 1 ? high + 0.25f : high - 0.12f, reach = 2.75f;
            EnglishHouse house = EnglishRange(m, k, storeys, -hw, hw, z0, front, top, k.Pitch * (top == EnglishTop.Eaves ? 0.85f : 0.8f), (i, at, w, tall) => at switch
            {
                0 => i == 0 ? [k.Door(home, 1.0f, 2.1f, low)] : Row(3, w, k.Window(0, 0.8f, 0.8f, 1.0f)),
                2 => Row(2, w, k.Window(0, 1.0f, 0.75f, 0.95f, low && i == 0)),
                _ => [k.Window(0, 1.0f, 0.7f, 0.9f, low && i == 0), .. i == floors - 1 && top == EnglishTop.Eaves ? new List<Opening> { k.Window(0, tall + 0.5f, 0.55f, 0.7f) with { Shutters = 0, Levels = 0 } } : []]
            });
            Facade f = Facade.Around(0, -hw, hw, z0, front);
            EnglishLeanTo(m, f, 0.12f - hw, hw - 0.12f, reach, 2.1f, up, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 3);
            float fx = s * 1.5f;
            EnglishForge(m, k, fx, front, 0, house.Eaves + (floors > 1 ? 1.2f : house.Rise * 0.75f), 0.95f, up - 0.35f);
            EnglishAnvil(m, k, s * -0.35f, front + 1.55f, -s * 0.4f);
            House(house);
            Yard(s * (hw - 0.8f), front + reach - 0.4f, -s * (hw - 0.9f), front + reach + 0.35f);
            if (floors == 1 && house.Across) EnglishRoofLight(m, k, home * (top == EnglishTop.Hip ? 0.5f : 1), house.Front, house.Eaves, house.Slope, house.Rise, n, false, true);
        }
        else if (plan == 1)
        {
            float wide = 3.7f, x0 = s > 0 ? hw - wide : -hw, x1 = x0 + wide, z1 = 3.25f, back = -2.6f, edge = s > 0 ? x0 : x1, reach = 2 * hw - wide - 0.12f;
            EnglishHouse house = EnglishRange(m, k, storeys, x0, x1, z0, z1, top, k.Pitch * (top == EnglishTop.Eaves ? 0.7f : 1), (i, at, w, tall) => at switch
            {
                0 => i == 0 ? [k.Door(s * 0.95f, 0.95f, 2.1f, low), k.Window(-s * 0.7f, 0.95f, 1.0f, 1.15f, low)] : [.. Row(2, w, k.Window(0, 0.8f, 0.8f, 1.1f)), .. i == floors - 1 && top is not (EnglishTop.Hip or EnglishTop.Eaves) ? new List<Opening> { EnglishAttic(k, tall, 0, 2.8f) } : []],
                2 => Row(1, w, k.Window(0, 1.0f, 0.75f, 0.95f, low && i == 0)),
                _ => (at == 1) == (s > 0) || i > 0 && high + 2.4f > 4.4f ? Row(2, w, k.Window(0, i == 0 ? 1.0f : 1.15f, 0.7f, 0.9f, low && i == 0)) : []
            });
            Facade wall = Facade.Around(s > 0 ? 3 : 1, x0, x1, z0, z1);
            float mid = (z0 + z1) / 2, a = s > 0 ? back - mid : -(3.05f - mid), b = s > 0 ? 3.05f - mid : -(back - mid);
            EnglishLeanTo(m, wall, a, b, reach, 2.15f, high + (floors > 1 ? 0.7f : 0.0f), k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 4);
            float cx = edge - s * reach / 2;
            // Its back is a wall of stone, with an inside and an outside.
            m.Box(k.Low, Times(k.LowTint, 0.92f), new(cx - reach / 2 + 0.24f, 0, back + 0.06f), new(cx + reach / 2 - 0.02f, 2.1f, back + 0.32f), Sides.Bottom);
            EnglishForge(m, k, cx + s * 0.35f, back + 0.32f, 0, house.Eaves + (floors > 1 ? 0.7f : house.Rise * 0.9f), 0.95f, 2.0f);
            EnglishAnvil(m, k, cx - s * 0.2f, 0.85f, 0.35f);
            House(house);
            Yard(cx - s * 0.75f, 2.9f, edge - s * 0.55f, 3.2f);
        }
        else
        {
            const float wide = 5.4f, z1 = 2.75f;
            float cx = -s * (hw - wide / 2), arch = 0;
            EnglishHouse hall = EnglishRange(m, k, storeys, cx - wide / 2, cx + wide / 2, z0, z1, top, k.Pitch * (top == EnglishTop.Eaves ? 0.8f : 0.85f), (i, at, w, tall) => at switch
            {
                0 => i == 0 ? [new Opening(arch, 0, 2.9f, 2.6f, low && k.LowCut ? Head.Round : Head.Flat, Fill.Dark) { FrameMaterial = low && k.LowCut ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = low && k.LowCut ? k.Dressed : k.Oak, Frame = 0.24f, Depth = 0.7f, Landmark = true }, .. floors == 1 && top is not (EnglishTop.Hip or EnglishTop.Eaves) ? new List<Opening> { Hay(tall) } : []]
                    : [.. Row(2, w, k.Window(0, 0.75f, 0.9f, 1.05f)), .. top is not (EnglishTop.Hip or EnglishTop.Eaves) ? new List<Opening> { Hay(tall) } : []],
                2 => i == 0 ? [k.Door(1.3f, 0.95f, 2.05f, low)] : Row(2, w, k.Window(0, 0.8f, 0.75f, 0.95f)),
                _ => (at == 1) == (s > 0) ? [k.Window((at == 1 ? 1 : -1) * 1.9f, 1.05f, 0.75f, 0.9f, low && i == 0)] : Row(2, w, k.Window(0, 1.05f, 0.75f, 0.9f, low && i == 0))
            });
            // The door of the smith himself is beside the arch.
            m.Anchor("torch", new(cx + arch + 1.75f, 2.2f, z1 + 0.12f), Vector3.UnitZ);
            using (m.At(cx + arch, 0, 0))
            {
                // What can be seen in the dark is the fire.
                if (!m.Far) m.Quad(KitMaterial.Plaster, Rgb(1, 0.48f, 0.14f), new(-0.75f, 0.85f, z1 - 0.66f), new(0.15f, 0.85f, z1 - 0.66f), new(0.0f, 1.12f, z1 - 0.66f), new(-0.55f, 1.2f, z1 - 0.66f));
                m.Anchor("torch", new(-0.3f, 1.1f, z1 - 0.5f), Vector3.UnitZ);
            }
            // The hearth is built out of the flank, as wide as a man is tall, and narrows on its way up.
            float side = cx + s * wide / 2, t0 = Math.Min(side, side + s * 1.15f), t1 = Math.Max(side, side + s * 1.15f), up = hall.Eaves * 0.8f, zc = -0.5f;
            m.Box(k.Stack, k.StackTint, new(t0, 0, zc - 1.05f), new(t1, up, zc + 1.05f), Sides.Bottom | (s > 0 ? Sides.Left : Sides.Right) | (m.Far ? 0 : Sides.Top));
            if (!m.Far) using (m.At(side + s * 0.575f, up, zc)) m.Taper(k.Stack, k.StackTint, 0, 0, 0, 1.15f, 2.1f, 0.85f, 1.0f, 0.8f, false, true);
            Chimney(m, side + s * 0.575f, zc, up + (m.Far ? 0 : 0.75f), hall.Ridge + 0.7f, 0.85f, 1.0f, k.Stack, k.StackTint);
            EnglishAnvil(m, k, cx + arch - 0.5f, z1 + 0.75f, 0.3f);
            Yard(side + s * 0.55f, z1 - 0.1f, cx - s * (wide / 2 - 0.55f), z1 + 0.42f);
            if (hall.Across) EnglishRoofLight(m, k, cx, hall.Front, hall.Eaves, hall.Slope, hall.Rise, n, hall.Rise > 3.2f && !k.French, true);
        }
        float sx = plan switch { 0 => s * (hw - 0.4f), 1 => s * (hw - 0.3f), _ => -s * (hw - 0.4f) }, sz = plan switch { 0 => floors > 1 ? 0.75f : 3.35f, 1 => 3.25f, _ => 2.75f };
        EnglishSign(m, sx, plan == 0 && floors == 1 ? 2.05f : high + (floors > 1 ? 0.9f : -0.15f), sz, EnglishTrade.Horseshoe, 0, k.Gilt, 1.1f);
        m.Mesh.Footprint = new(4, 3.5f);
        return m.Mesh;

        // Where he lives he has a hearth as well.
        void House(EnglishHouse house) => house.Stack(m, plan == 0 ? -s * 0.6f : s * 0.5f, house.Across ? -0.15f : -0.45f, 0.7f, 0.7f, 0.8f, k.Stack, k.StackTint);

        Opening Hay(float tall) => new(0, tall + 0.35f, 0.95f, 1.15f, Head.Flat, Fill.Boards) { FrameTint = k.Oak, Frame = 0.1f, Tint = k.Paint, Depth = 0.1f };

        // A trough to quench in, a wheel that waits for its tyre, bars and tyres against the wall, the grindstone.
        void Yard(float tx, float tz, float wx, float wz)
        {
            CampTrough(m, k.Oak, tx, tz, 1.15f, 0.5f, 0, n % 2 == 0);
            if (!m.Near) return;
            using (m.Within(Matrix4x4.CreateRotationY(QuarterTurn) * Matrix4x4.CreateRotationX(-0.25f) * Matrix4x4.CreateTranslation(wx, 0, wz))) CampWheel(m, k.Oak, new(0, 0.55f, 0), 0.54f, 8, 14);
        }
    }

    /// <summary>A forge with its back to -z: a hearth of brick, embers, the hood over them, and the chimney that goes on up through whatever roof there is.</summary>
    /// <param name="top">Height of the chimney above the ground.</param>
    /// <param name="half">Half its breadth.</param>
    /// <param name="hood">Height at which the hood has become the chimney.</param>
    private static void EnglishForge(Mason m, EnglishLook k, float x, float z, float turn, float top, float half, float hood)
    {
        using var _ = m.At(x, 0, z + 0.02f, turn);
        uint brick = k.Stack == KitMaterial.Brick ? Times(k.StackTint, 0.94f) : Rgb(0.95f, 0.80f, 0.72f);
        if (!m.Far)
        {
            m.Box(KitMaterial.Brick, brick, new(-half, 0, 0), new(half, 0.82f, 1.15f), Sides.Bottom | Sides.Back);
            m.Box(KitMaterial.Iron, Rgb(0.36f, 0.24f, 0.2f), new(0.35f - half, 0.82f, 0.2f), new(half - 0.35f, 0.9f, 0.95f), Sides.Bottom | Sides.Back);
            m.Quad(KitMaterial.Plaster, Rgb(1, 0.46f, 0.12f), new(-0.3f, 0.915f, 0.82f), new(0.32f, 0.915f, 0.78f), new(0.26f, 0.915f, 0.36f), new(-0.24f, 0.915f, 0.34f));
            float from = hood - 0.85f;
            m.Taper(KitMaterial.Brick, Times(brick, 0.96f), 0, from, 0.6f, 2 * half, 1.16f, 0.8f, 0.7f, 0.85f, false, true);
        }
        Chimney(m, 0, 0.6f, m.Far ? 1.6f : hood - 0.05f, top + 0.9f, 0.78f, 0.68f, k.Stack, k.StackTint);
        m.Anchor("torch", new(0, 1.1f, 0.62f), Vector3.UnitZ);
        if (!m.Near) return;
        // The bellows beside it.
        m.Beam(KitMaterial.Hide, Rgb(0.7f, 0.5f, 0.36f), new(half + 0.55f, 0.72f, 0.55f), new(half - 0.02f, 0.66f, 0.55f), 0.42f, 0.3f);
        m.Block(KitMaterial.Timber, k.Oak, half + 0.45f, 0, 0.55f, 0.5f, 0.57f, 0.12f, Sides.Bottom, Vector3.UnitY);
    }

    /// <summary>An anvil on a block of oak, a hammer on it and tongs beside it.</summary>
    private static void EnglishAnvil(Mason m, EnglishLook k, float x, float z, float turn)
    {
        if (m.Far) return;
        using var _ = m.At(x, 0, z, turn);
        m.Lathe(KitMaterial.Timber, k.Oak, 0, 0, m.Pick(8, 5, 0), [new(0.31f, 0), new(0.28f, 0.52f), new(0.02f, 0.52f)]);
        m.Box(KitMaterial.Iron, Rgb(0.7f, 0.7f, 0.74f), new(-0.26f, 0.72f, -0.09f), new(0.26f, 0.84f, 0.09f), Sides.None);
        if (!m.Near) return;
        m.Block(KitMaterial.Iron, Rgb(0.6f, 0.6f, 0.64f), 0, 0.52f, 0, 0.26f, 0.2f, 0.17f, Sides.Bottom | Sides.Top);
        m.Beam(KitMaterial.Iron, Rgb(0.7f, 0.7f, 0.74f), new(0.24f, 0.79f, 0), new(0.48f, 0.81f, 0), 0.08f, 0.07f);
        m.Beam(KitMaterial.Timber, Times(k.Oak, 1.1f), new(-0.2f, 0.865f, 0.04f), new(0.14f, 0.865f, -0.04f), 0.035f, 0.035f);
        m.Box(KitMaterial.Iron, Rgb(0.5f, 0.5f, 0.54f), new(0.11f, 0.842f, -0.11f), new(0.19f, 0.92f, 0.03f), Sides.Bottom);
    }

    /// <summary>A barn: a threshing floor between two great doors, the sheaves to either side up to the rafters.</summary>
    /// <param name="plan">0 the doors in a porch as high as a loaded wagon; 1 flush with the wall under a roof cut back for them; 2 of masonry between buttresses, with slits for the air; 3 two porches.</param>
    private static KitMesh EnglishBarn(string name, int seed, int lod, EnglishLook k, EnglishTop top, int plan)
    {
        var rng = new Rng(seed * 31 + 47);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        bool thatch = k.Cover == KitMaterial.Thatch, porch = plan is 0 or 3;
        float s = n / 2 % 2 == 0 ? 1 : -1, hw = thatch ? 6.5f : 6.66f, z0 = thatch ? -3.5f : -3.6f, z1 = porch ? 2.6f : 3.4f, high = Draw(rng, 2.7f, 3.1f) + (plan == 1 ? 0.5f : 0), tall = 3.3f;
        EnglishHouse barn = EnglishRange(m, k, [k.Floor(k.Framed || k.Low != k.High ? 1 : 0, high, m.Middle ? 4 : 6)], -hw, hw, z0, z1, top, k.Pitch * (top == EnglishTop.Hip ? 0.95f : 0.88f), Holes, true, 0, 0.7f);
        Facade f = Facade.Around(0, -hw, hw, z0, z1);
        float[] ways = plan == 3 ? [-3.1f, 3.1f] : [plan == 1 ? s * 1.6f : 0];

        // Oak rots where it stands on the ground, so it does not.
        if (k.Low != k.High || k.Framed)
            for (int e = 0; e < 4 && !m.Far; e++)
            {
                Facade g = Facade.Around(e, -hw, hw, z0, z1);
                float half = e % 2 == 0 ? hw + 0.09f : (z1 - z0) / 2, at = -half;
                if (e == 0) foreach (float x in ways) { float r = porch ? 1.75f : 1.62f; Plinth(g, at, x - r); at = x + r; }
                Plinth(g, at, half);
            }
        foreach (float x in ways)
        {
            if (!porch) continue;
            float w = plan == 3 ? 1.65f : 1.85f, front = 3.85f;
            EnglishHouse gate = EnglishRange(m, k, [k.Floor(k.Framed || k.Low != k.High ? 1 : 0, tall, 2)], x - w, x + w, z1 - 1.9f, front, top == EnglishTop.Hip ? EnglishTop.HalfHip : EnglishTop.Gable, k.Pitch * 0.85f, (_, at, _, h) => at == 0 ? [Gate(0, 2 * w - 0.75f, 3.05f)] : []);
            m.Anchor("torch", new(x + w - 0.15f, 2.3f, front + 0.14f), Vector3.UnitZ);
        }
        if (!porch) m.Anchor("torch", new(ways[0] + 1.75f, 2.3f, z1 + 0.14f), Vector3.UnitZ);
        if (plan == 2)
        {
            foreach (int e in (ReadOnlySpan<int>)[0, 2]) for (int i = 0; i < 4; i++) Buttress(m, Facade.Around(e, -hw, hw, z0, z1), (i < 2 ? -1 : 1) * (i % 3 == 0 ? hw - 0.32f : 2.45f), high * 0.86f, 0.6f, e == 0 ? 0.55f : 0.3f, k.Low, k.LowTint, k.Dressed);
            if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) if (top == EnglishTop.Eaves) using (m.At(t * hw, 0, barn.Middle)) EnglishCross(m, k with { Gilt = k.Dressed }, barn.Ridge - 0.02f);
        }
        if (n % 3 == 1) EnglishLouvre(m, 0, barn.Ridge - 0.12f, barn.Middle, 1.2f, 1.2f, 0.7f, k, false, QuarterTurn);

        // What fell off the wagon.
        uint hay = Rgb(1, 0.88f, 0.56f);
        float z = porch ? 4.1f : z1 + 0.35f, first = ways[^1];
        CampHeap(m, KitMaterial.Straw, hay, first + 0.5f, z, 0.85f, 0.45f, 0.24f);
        if (m.Near)
        {
            float x = first < 1 ? 4.6f : -0.1f;
            for (int i = 0; i < 3; i++) CampHeap(m, KitMaterial.Straw, Times(hay, 0.9f + 0.05f * i), x + 0.62f * i, z1 + 0.45f, 0.36f, 0.36f, 0.95f, 0.06f);
            using (m.Within(Matrix4x4.CreateRotationY(QuarterTurn) * Matrix4x4.CreateRotationX(-0.22f) * Matrix4x4.CreateTranslation(plan == 3 ? 0.9f - 2 * hw / 3 - 1.8f : -4.3f, 0, z1 + 0.4f))) CampWheel(m, k.Oak, new(0, 0.62f, 0), 0.6f, 8, 14);
        }
        m.Mesh.Footprint = new(7, 4);
        return m.Mesh;

        Opening Gate(float x, float w, float h) => new(x, 0, w, h, k.Cut && !k.Framed ? Head.Round : Head.Flat, Fill.Door)
        { FrameMaterial = k.Cut && !k.Framed ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = k.Cut && !k.Framed ? k.Dressed : k.Oak, Frame = 0.17f, Tint = n % 2 == 0 ? k.Paint : k.Oak, Depth = 0.22f, Landmark = true };

        void Plinth(in Facade g, float a, float b) => m.Slab(g, KitMaterial.Rubble, k.Low == KitMaterial.Rubble ? k.LowTint : Rgb(0.9f, 0.88f, 0.84f), a, b, 0.004f, 0.55f, 0.09f);

        List<Opening> Holes(int i, int side, float wide, float up)
        {
            var slit = new Opening(0, 1.0f, 0.2f, 1.0f, Head.Flat, Fill.Dark) { FrameMaterial = k.Cut && !k.Framed ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = k.Cut && !k.Framed ? k.Dressed : k.Oak, Frame = 0.08f, Depth = 0.25f };
            var owl = new Opening(0, up + Peak(wide) * 0.45f, 0.36f, 0.42f, k.Cut && !k.Framed ? Head.Round : Head.Flat, Fill.Dark) { FrameMaterial = slit.FrameMaterial, FrameTint = slit.FrameTint, Frame = 0.08f, Depth = 0.2f };
            if (side % 2 == 1) return top == EnglishTop.Eaves ? [slit with { X = -1.4f }, slit with { X = 1.4f }, owl] : [slit with { X = -1.4f }, slit with { X = 1.4f }];
            if (side == 2) return [Gate(plan == 1 ? -s * 1.6f : 0, 2.4f, 2.5f) with { Fill = Fill.Boards, Landmark = false }, slit with { X = -4.4f }, slit with { X = 4.4f }];
            List<Opening> holes = plan switch { 1 => [Gate(s * 1.6f, 2.9f, up - 0.3f)], 2 => [Gate(0, 2.7f, Math.Min(2.75f, up - 0.2f))], _ => [] };
            foreach (float x in plan == 3 ? (ReadOnlySpan<float>)[-5.6f, 0, 5.6f] : plan == 1 ? [-s * 1.6f, -s * 4.8f, s * 4.8f] : [-5.2f, -3.4f, 3.4f, 5.2f]) if (plan != 2 || MathF.Abs(x) < 5) holes.Add(slit with { X = x });
            return holes;
        }

        float Peak(float wide) => k.Pitch * 0.88f * wide / 2;
    }
}
