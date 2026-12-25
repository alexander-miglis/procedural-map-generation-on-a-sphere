// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Houses with a space of their own between the street and the door: over an arcade, about a yard, up an outside stair.
public static partial class Architecture
{
    // ---- Over an arcade -----------------------------------------------------------------------------

    /// <summary>What carries the front of a house over an arcade.</summary>
    private enum EnglishArcade { Round, Pointed, Posts }

    /// <summary>A house whose upper floors reach over an arcade, with the shop at the back of it.</summary>
    /// <param name="floors">Storeys above the arcade.</param>
    private static KitMesh EnglishArcadeHouse(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, EnglishArcade kind, int bays, EnglishTrade trade)
    {
        var rng = new Rng(seed * 23 + 9);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = Chance(rng, 0.5f) ? 1 : -1, high = Draw(rng, 3.3f, 3.8f), deep = 2.9f;
        const float hw = 3.93f, z0 = -5.88f;
        float z1 = 5.98f - (k.Framed ? 0.3f : 0.06f), shop = z1 - deep;
        bool twin = top == EnglishTop.Twin;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(1, Draw(rng, 2.6f, 3.0f) + (i == 0 && k.Wealth > 1 ? 0.3f : 0), m.Near ? 4 : i == 0 && !twin ? 3 : 2, i is 1 or 2 ? 0.3f : 0);
        var house = new EnglishHouse
        {
            X0 = -hw, X1 = hw, Z0 = z0, Z1 = z1, Storeys = storeys, Base = high, Top = top, Cover = k.Cover, CoverTint = k.CoverTint, Oak = k.Oak, Dressed = k.Dressed, Pitch = k.Pitch * (top == EnglishTop.Eaves ? 0.72f : 0.9f), Lean = 0.6f, Clip = 0.5f,
            Sag = k.Wealth == 2 ? 0 : 0.08f, Verge = k.Framed ? 0.3f : 0.14f, Brackets = 5, Holes = Openings
        };
        house.Raise(m);

        // Behind the arcade.
        for (int e = 0; e < 4; e++)
        {
            Facade f = Facade.Around(e, -hw, hw, z0, shop);
            float wide = e % 2 == 0 ? 2 * hw : shop - z0;
            List<Opening> holes = e switch
            {
                0 => EnglishStreetFloor(m, k, f, wide, high, s, (EnglishShop)(1 + n % 4), trade, n % 2 * 3),
                2 => [k.Door(-1.9f, 0.95f, 2.1f), k.Window(1.5f, 1, 0.8f, 1.1f, true)],
                _ => []
            };
            if (m.Far) EnglishFar(m, f, holes.ConvertAll(o => o with { Landmark = false }));
            m.Wall(f, wide, high, m.Far ? [] : holes, k.Low, k.LowTint, e == 0);
        }
        m.Quad(KitMaterial.Planks, Times(k.Oak, 0.7f), new(-hw, high, shop - 0.01f), new(hw, high, shop - 0.01f), new(hw, high, z1), new(-hw, high, z1), Vector3.UnitZ);
        for (int i = 0; i < 6 && m.Near; i++) m.Box(KitMaterial.Timber, Times(k.Oak, 0.85f), new(-hw + 0.9f + i * 1.22f, high - 0.2f, shop), new(-hw + 1.06f + i * 1.22f, high, z1 - 0.4f), Sides.Top | Sides.Ends, Vector3.UnitZ);

        Facade front = Facade.Around(0, -hw, hw, z0, z1);
        const float thick = 0.45f;
        if (kind == EnglishArcade.Posts && !m.Far)
        {
            for (int i = 0; i <= bays; i++)
            {
                float x = -hw + 0.16f + (2 * hw - 0.32f) * i / bays, z = z1 - 0.2f;
                m.Block(KitMaterial.Ashlar, k.Dressed, x, 0, z, 0.36f, 0.4f, 0.36f, Sides.Bottom);
                m.Block(KitMaterial.Timber, k.Oak, x, 0.4f, z, 0.25f, high - 0.7f, 0.25f, Sides.Bottom | Sides.Top, Vector3.UnitY);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    if (t < 0 && i == 0 || t > 0 && i == bays) continue;
                    if (m.Near) for (int c = 0; c < 2; c++) m.Beam(KitMaterial.Timber, k.Oak, new(x + t * (0.08f + 0.36f * c), high - 1.15f + 0.55f * c, z), new(x + t * (0.44f + 0.36f * c), high - (c == 0 ? 0.6f : 0.28f), z), 0.17f, 0.17f, false);
                    else m.Beam(KitMaterial.Timber, k.Oak, new(x + t * 0.08f, high - 1.15f, z), new(x + t * 0.8f, high - 0.28f, z), 0.17f, 0.17f, false);
                }
            }
            m.Box(KitMaterial.Timber, k.Oak, new(-hw, high - 0.3f, z1 - 0.36f), new(hw, high - 0.002f, z1 - 0.03f), Sides.Top, Vector3.UnitX);
            foreach (int e in (ReadOnlySpan<int>)[-1, 1]) m.Box(KitMaterial.Timber, k.Oak, new(e * (hw - 0.13f) - 0.13f, high - 0.3f, shop), new(e * (hw - 0.13f) + 0.13f, high - 0.002f, z1 - 0.36f), Sides.Top | Sides.Ends, Vector3.UnitZ);
        }
        else
        {
            var head = kind == EnglishArcade.Pointed ? Head.Pointed : Head.Round;
            float each = (2 * hw - 0.3f) / bays, w = each - 0.62f;
            List<Opening> arches = Row(bays, 2 * hw - 0.3f, new Opening(0, 0, w, Math.Min(high - 0.55f, 0.9f + w * 1.05f), kind == EnglishArcade.Posts ? Head.Flat : head, m.Far ? Fill.Dark : Fill.Open)
            {
                Depth = thick - 0.01f, Frame = 0, FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Landmark = true, Tint = Rgb(0.3f, 0.28f, 0.27f)
            });
            if (m.Far) EnglishFar(m, front, arches);
            m.Wall(front, 2 * hw, high, m.Far ? [] : arches, k.Low, k.LowTint);
            // A way through to the arcade of the house next door.
            var way = new Opening(0.12f, 0, deep - thick - 0.9f, Math.Min(high - 0.6f, 2.7f), head, Fill.Open) { Depth = 0.29f, Frame = 0 };
            for (int e = 1; e < 4; e += 2)
            {
                Facade f = Facade.Around(e, -hw, hw, shop, z1);
                Opening o = way with { X = e == 1 ? way.X : -way.X };
                m.Wall(f, deep, high, m.Far ? [] : [o], k.Low, k.LowTint);
                if (!m.Far) m.Wall(new Facade(f.At(0, 0, -0.3f), -f.Right), deep, high, [o with { X = -o.X, Depth = 0.01f }], k.Low, Times(k.LowTint, 0.85f), false);
            }
            if (!m.Far)
            {
                m.Wall(new Facade(front.At(0, 0, -thick), -front.Right), 2 * hw, high, arches.ConvertAll(o => o with { X = -o.X, Depth = 0.01f }), k.Low, Times(k.LowTint, 0.85f), false);
                foreach (Opening o in arches)
                    if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Slab(front, KitMaterial.Ashlar, k.Dressed, o.X + t * (o.W / 2 + 0.14f) - 0.13f, o.X + t * (o.W / 2 + 0.14f) + 0.13f, o.Spring - 0.16f, o.Spring, 0.06f);
            }
        }
        if (!m.Far && !(kind == EnglishArcade.Posts && k.Framed) && (m.Near || !k.Framed)) m.Slab(front, KitMaterial.Ashlar, k.Dressed, 0.004f - hw, hw - 0.004f, high - 0.12f, high + 0.08f, 0.07f);
        if (k.Cut && !k.Framed && m.Near) FrenchQuoins(m, k.Town, hw, z1, house.Eaves - 0.3f, false, high + 0.1f);

        if (house.Across)
            for (int i = 0, count = n % 3 == 0 ? 1 : 2; i < count; i++) EnglishRoofLight(m, k, (i - (count - 1) / 2f) * 3.6f, house.Front, house.Eaves, house.Slope, house.Rise, n / 2, count == 1 || k.Cut, i == 0);
        else if (top == EnglishTop.Hip) EnglishRoofLight(m, k, 0, house.Front, house.Eaves, house.Rise / (house.Lean * hw), house.Rise, n, true, true);
        house.Stack(m, s * 0.84f, house.Across ? -0.2f : -0.35f, Draw(rng, 0.7f, 1.2f), 0.7f, 1.2f, k.Stack, k.StackTint);
        house.Stack(m, -s * 0.84f, 0.05f, Draw(rng, 0.6f, 1.0f), 0.65f, 0.9f, k.Stack, k.StackTint);
        EnglishSign(m, -s * 1.4f, high - 0.1f, z1 - thick - 0.05f - 1.2f, trade, k.Paint, k.Gilt, 0.8f);
        m.Mesh.Footprint = new(4, 6);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float tall)
        {
            if (at == 2) return Row(3, wide, k.Window(0, 0.9f, 0.75f, 1.1f));
            if (at != 0) return [];
            bool hall = i == 0 && k.Wealth > 1;
            int count = k.Framed ? 4 - n % 2 : 2 + (n + i) % 2;
            if (hall && !k.Framed) count = 3;
            float pane = Math.Min(wide / count - 0.55f, k.Shut ? 0.95f : hall ? 1.6f : 1.3f);
            List<Opening> holes = Row(count, wide, k.Window(0, 0.8f, pane, Math.Min(hall ? 2.0f : 1.6f, tall - 1.15f)));
            if (i == floors - 1 && top is EnglishTop.Gable or EnglishTop.HalfHip or EnglishTop.Stepped or EnglishTop.Coped && i == floors - 1) holes.Add(EnglishAttic(k, tall, 0, 4));
            if (i == floors - 1 && top == EnglishTop.Twin) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(EnglishAttic(k, tall, t * wide / 4, 3));
            return holes;
        }
    }

    // ---- About a yard -------------------------------------------------------------------------------

    /// <summary>A great house: a range to the street with a gate through it, the hall at the back, lodgings along one side or both, and a yard between them.</summary>
    /// <param name="gallery">0 none, otherwise the rail of the open gallery along the side range, as for <see cref="EnglishGallery"/> plus one.</param>
    private static KitMesh EnglishCourtyardHouse(string name, int seed, int lod, EnglishLook k, EnglishLook yard, int floors, EnglishTop top, bool both, bool tower, int gallery)
    {
        var rng = new Rng(seed * 31 + 13);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1;
        const float hw = 8.43f, inner = 4.75f, back = -4.35f;
        float z1 = 9.95f - (k.Framed ? 0.32f : 0.1f), zf = z1 - 5.0f, gx = (n % 3) switch { 0 => 0, 1 => s * 3.0f, _ => -s * 4.2f };
        const float gw = 2.8f;

        // To the street.
        var street = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) street[i] = k.Floor(i, i == 0 ? 3.75f : Draw(rng, 2.8f, 3.3f), m.Near ? 7 : 5, i == 1 ? 0.32f : 0);
        EnglishHouse Range(EnglishLook look, EnglishStorey[] storeys, float x0, float x1, float a, float b, EnglishTop roof, float pitch, Func<int, int, float, float, List<Opening>> holes)
        {
            var house = new EnglishHouse
            {
                X0 = x0, X1 = x1, Z0 = a, Z1 = b, Storeys = storeys, Top = roof, Cover = look.Cover, CoverTint = look.CoverTint, Oak = look.Oak, Dressed = look.Dressed, Pitch = pitch, Holes = holes, Brackets = 8, Sag = k.Wealth > 1 ? 0 : 0.08f, Lean = 0.6f
            };
            house.Raise(m);
            return house;
        }
        EnglishHouse front = Range(k, street, -hw, hw, zf, z1, top, top == EnglishTop.Twin ? 1.1f : k.Pitch * 0.78f, (i, at, wide, high) =>
        {
            Facade f = Facade.Around(at, -hw, hw, zf, z1);
            float mirror = at == 0 ? 1 : -1;
            var holes = new List<Opening>();
            if (at % 2 == 1) return holes;
            if (i == 0) holes.Add(new Opening(mirror * gx, 0, gw, 3.1f, k.French && n % 2 == 0 ? Head.Pointed : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = at == 0 ? 0.3f : 0.2f, Depth = 0.34f, Landmark = at == 0, Tint = Rgb(0.3f, 0.28f, 0.27f) });
            int count = at == 0 ? k.Framed && i > 0 ? 7 : 5 : 4;
            Opening like = k.Window(0, i == 0 ? 1.0f : 0.85f, k.Shut ? 0.95f : at == 0 ? 1.25f : 0.9f, Math.Min(at == 0 ? 1.75f : 1.3f, high - 1.25f), i == 0);
            foreach (Opening o in Row(count, wide, like)) if (i > 0 || MathF.Abs(o.X - mirror * gx) > gw / 2 + o.W / 2 + 0.5f) holes.Add(o);
            if (i == 0 && at == 0) { m.Anchor("torch", f.At(gx - 1.85f, 2.4f, 0.12f), f.Out); m.Anchor("torch", f.At(gx + 1.85f, 2.4f, 0.12f), f.Out); }
            if (i == floors - 1 && top == EnglishTop.Twin && at == 0) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(EnglishAttic(k, high, t * wide / 4, 4));
            return holes;
        });
        if (!m.Far)
        {
            // The passage under it.
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                var wall = new Facade(new(gx + t * (gw / 2 + 0.02f), 0, (zf + z1) / 2), new(0, 0, t));
                m.Wall(wall, z1 - zf - 0.04f, 3.3f, [], k.Low, Times(k.LowTint, 0.85f), false);
            }
            m.Quad(KitMaterial.Planks, Times(k.Oak, 0.7f), new(gx - gw / 2 - 0.02f, 3.3f, zf + 0.02f), new(gx + gw / 2 + 0.02f, 3.3f, zf + 0.02f), new(gx + gw / 2 + 0.02f, 3.3f, z1 - 0.02f), new(gx - gw / 2 - 0.02f, 3.3f, z1 - 0.02f), Vector3.UnitX);
            // The walls over the arches, seen from under them.
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                m.Wall(new Facade(new(gx, 0, t > 0 ? z1 - 0.35f : zf + 0.35f), new(-t, 0, 0)), gw + 0.04f, 3.3f, [new Opening(0, 0, gw, 3.1f, k.French && n % 2 == 0 ? Head.Pointed : Head.Round, Fill.Open) { Depth = 0.01f, Frame = 0 }], k.Low, Times(k.LowTint, 0.85f), false);
            // One leaf of the gate stands open against the wall.
            m.Box(KitMaterial.Planks, Times(k.Paint, 0.9f), new(gx - gw / 2 + 0.01f, 0.05f, z1 - 1.75f), new(gx - gw / 2 + 0.09f, 2.35f, z1 - 0.42f), Sides.Left, Vector3.UnitY);
            m.Box(KitMaterial.Planks, Times(k.Paint, 0.9f), new(gx + gw / 2 - 0.09f, 0.05f, z1 - 1.75f), new(gx + gw / 2 - 0.01f, 2.35f, z1 - 0.42f), Sides.Right, Vector3.UnitY);
        }
        if (k.Cut && !k.Framed)
        {
            FrenchQuoins(m, k.Town, hw, z1, front.Eaves - 0.3f, false);
            for (int i = 1; i < floors && !m.Far; i++) m.Slab(Facade.Around(0, -hw, hw, zf, z1), KitMaterial.Ashlar, k.Dressed, 0.004f - hw, hw - 0.004f, front.Foot[i] - 0.1f, front.Foot[i] + 0.08f, 0.08f);
        }
        if (front.Across)
            for (int i = 0, count = 1 + (n + 2) % 3; i < count; i++) EnglishRoofLight(m, k, (i - (count - 1) / 2f) * (count == 2 ? 7.6f : 5.2f) + (count == 1 ? s * 2.4f : 0), front.Front, front.Eaves, front.Slope, front.Rise, n / 2, count < 3 || k.Cut, i != 1);
        front.Stack(m, s * 0.95f, front.Across ? -0.15f : 0, 1.0f, 0.8f, 1.5f, k.Stack, k.StackTint);

        // The hall, with the kitchen's chimney.
        EnglishStorey[] halls = [yard.Floor(0, 4.3f, 5), yard.Floor(1, 2.9f, m.Near ? 6 : 4)];
        EnglishHouse hall = Range(yard, halls, -hw, hw, -9.9f, back, EnglishTop.Eaves, yard.Pitch * 0.9f, (i, at, wide, high) =>
        {
            if (at != 0) return [];
            var holes = new List<Opening>();
            if (i == 0) holes.Add(yard.Door(-s * 1.2f, 1.3f, 2.6f));
            foreach (float x in (ReadOnlySpan<float>)[-3.4f, 1.3f, 3.6f]) holes.Add(yard.Window(s * x, i == 0 ? 1.1f : 0.8f, 1.4f, i == 0 ? 2.5f : 1.5f, i == 0));
            return holes;
        });
        m.Anchor("torch", new(-s * 1.2f + 1.0f, 2.4f, back + 0.12f), Vector3.UnitZ);
        for (int i = 0; i < 3 && m.Near; i++) m.Box(KitMaterial.Ashlar, Times(yard.Dressed, 0.95f), new(-s * 1.2f - 1.3f + i * 0.12f, 0.16f * i, back), new(-s * 1.2f + 1.3f - i * 0.12f, 0.16f * (i + 1) - 0.004f, back + 1.1f - i * 0.32f), Sides.Bottom | Sides.Back);
        EnglishRoofLight(m, yard, s * 2.4f, hall.Front, hall.Eaves, hall.Slope, hall.Rise, n, yard.Cut);
        hall.Stack(m, -s * 0.5f, 0.35f, 1.1f, 0.9f, 1.7f, yard.Stack, yard.StackTint);

        // Lodgings along the side.
        float length = zf - back, wide = hw - inner;
        for (int t = -1; t <= 1; t += 2)
        {
            if (t != s && !both) continue;
            using var _ = m.At(t * hw, 0, (zf + back) / 2, -t * QuarterTurn);
            bool open = gallery > 0 && t == s;
            EnglishStorey[] low = [yard.Floor(0, 3.0f, 4), yard.Floor(1, 2.6f, m.Near ? 5 : 2)];
            EnglishHouse side = Range(yard, low, -length / 2, length / 2, 0.32f, wide, EnglishTop.Eaves, yard.Pitch * 0.8f, (i, at, across, high) =>
            {
                if (at != 0) return [];
                if (i == 0) return [yard.Window(-2.9f, 1, 1.0f, 1.3f, true), yard.Door(-0.6f, 1.0f, 2.15f), yard.Door(2.5f, 2.2f, 2.3f) with { Tint = yard.Oak }];
                return open ? [yard.Door(-2.6f, 0.9f, 2.0f, false) with { Y = 0.02f }, yard.Window(-0.6f, 0.9f, 0.9f, 1.1f), yard.Door(1.4f, 0.9f, 2.0f, false) with { Y = 0.02f }, yard.Window(3.2f, 0.9f, 0.9f, 1.1f)]
                            : Row(4, across, yard.Window(0, 0.85f, 0.95f, 1.2f));
            });
            if (!open) { EnglishRoofLight(m, yard, 0, side.Front, side.Eaves, side.Slope, side.Rise, n); continue; }
            Facade f = Facade.Around(0, -length / 2, length / 2, 0, side.Front);
            float end = length / 2 - 0.05f, stop = end - 2.9f;
            EnglishGallery(m, f, -end, stop, 3.0f, 1.25f, yard.Oak, 4, 3.0f, 0, gallery - 1, 0);
            EnglishFlight(m, f, end, stop, 3.0f, 1.15f, n % 2 == 0, KitMaterial.Ashlar, yard.LowTint, yard.Oak);
        }
        if (!both)
        {
            // A wall on the other side, and what is kept under a roof against it.
            float x = -s * hw;
            foreach (int e in (ReadOnlySpan<int>)[1, 3])
                m.Wall(Facade.Around(e, Math.Min(x, x + s * 0.4f), Math.Max(x, x + s * 0.4f), back, zf), length, 3.2f, [], KitMaterial.Rubble, yard.LowTint, false);
            m.Box(KitMaterial.Ashlar, yard.Dressed, new(Math.Min(x, x + s * 0.44f), 3.2f, back), new(Math.Max(x, x + s * 0.44f), 3.34f, zf), Sides.Ends);
            var f = new Facade(new(x + s * 0.4f, 0, (back + zf) / 2), new(0, 0, -s));
            EnglishFirewood(m, f, -0.6f, 1.6f, 1.3f, yard.Oak);
            if (m.Near)
            {
                using (m.Within(MonumentFrameOf(f, 0, 0))) Pentice(m, -1.2f, 2.4f, 2.6f, 0, 1.3f, yard.Cover, yard.CoverTint, yard.Oak);
                for (int i = 0; i < 3; i++) EnglishCask(m, x + s * 0.95f, 0, (back + zf) / 2 + s * (1.6f + 0.75f * i), 0.33f, 0.85f, Times(yard.Oak, 0.9f));
            }
        }
        if (tower) EnglishCornerTurret(m, yard with { Cut = true, Frame = EnglishTimber.None }, -s * (both ? inner - 0.35f : hw - 2.0f), back + 0.45f, 1.3f, 0, hall.Foot[1], hall.Eaves + 1.7f, 3.6f, -s * -0.7f);

        // The well.
        float wx = -s * 0.6f, wz = 1.2f;
        using (m.At(wx, 0, wz))
        {
            WellRing(m, 0.75f, 0.85f, KitMaterial.Ashlar, yard.Dressed);
            if (!m.Far)
            {
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, yard.Oak, t * 0.86f, 0, 0, 0.15f, 2.3f, 0.15f, Sides.Bottom, Vector3.UnitY);
                m.Beam(KitMaterial.Timber, yard.Oak, new(-0.9f, 1.75f, 0), new(0.9f, 1.75f, 0), 0.16f, 0.16f, false);
                m.Roof(new RoofPlan(1.9f, -0.8f, 0.8f, 2.25f, 0.8f) { Material = yard.Cover, Tint = yard.CoverTint, EdgeTint = yard.Oak, Eave = 0.1f, VergeFront = 0.05f, VergeBack = 0.05f, Thick = 0.07f, Along = 1, Up = 1 });
                if (m.Near) { m.Beam(KitMaterial.Rope, White, new(0, 1.7f, 0.05f), new(0, 0.95f, 0.05f), 0.035f, 0.035f, false); EnglishTub(m, 1.35f, 0.3f, 0.24f, 0.34f, yard.Oak, KitMaterial.Glass, Rgb(0.6f, 0.7f, 0.8f)); }
            }
        }
        m.Mesh.Footprint = new(8.5f, 10);
        return m.Mesh;
    }

    // ---- For the poor -------------------------------------------------------------------------------

    /// <summary>
    /// A house let by the room: galleries and an outside stair to reach them by, washing across the yard, and every wall mended with something else.
    /// </summary>
    /// <param name="shape">0 a yard on the right, open to the street; 1 the same on the left; 2 galleries all along the front; 3 two old houses knocked into one.</param>
    private static KitMesh EnglishTenement(string name, int seed, int lod, EnglishLook k, EnglishLook other, int floors, EnglishTop top, int shape)
    {
        var rng = new Rng(seed * 37 + 21);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        const float hw = 4.93f, z0 = -5.9f;
        float s = shape == 1 ? -1 : 1, storey = Draw(rng, 2.45f, 2.6f);
        EnglishStorey[] Storeys(EnglishLook look, int count, float reach = 0)
        {
            var list = new EnglishStorey[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = look.Floor(i, i == 0 ? 2.8f : storey, m.Middle ? look == k ? 3 : 2 : count < 5 ? 4 : 3, i == 1 ? reach : 0);
                // The top was put on last, in boards.
                if (i == count - 1 && count > 3 && n % 2 == 0) list[i] = list[i] with { Wall = KitMaterial.Planks, Tint = Times(Rgb(0.86f, 0.80f, 0.74f), Draw(rng, 0.8f, 1)), Frame = EnglishTimber.None };
            }
            return list;
        }
        List<Opening> Small(EnglishLook look, int count, float wide, float high, bool low = false) => Row(count, wide, look.Window(0, 0.95f, 0.72f, Math.Min(1.05f, high - 1.25f), low) with { Levels = 0 });
        EnglishHouse Raise(EnglishLook look, EnglishStorey[] storeys, float x0, float x1, float a, float b, EnglishTop roof, int open, Func<int, int, float, float, List<Opening>> holes)
        {
            var house = new EnglishHouse
            {
                X0 = x0, X1 = x1, Z0 = a, Z1 = b, Storeys = storeys, Top = roof, Cover = look.Cover, CoverTint = look.CoverTint, Oak = look.Oak, Dressed = look.Dressed, Pitch = look.Pitch * (roof == EnglishTop.Eaves ? 0.7f : 0.85f), Holes = holes, Open = open,
                Brackets = 4, Sag = Draw(rng, 0.1f, 0.2f), Clip = 0.5f
            };
            house.Raise(m);
            return house;
        }
        EnglishHouse a, b;
        if (shape < 2)
        {
            float x = s * 0.15f, z = 1.1f, reach = 1.35f;
            // One wing comes forward to the street, the other stands back behind the stair.
            a = Raise(k, Storeys(k, floors, 0.25f), Math.Min(-s * hw, x), Math.Max(-s * hw, x), z0, 5.68f, top, s > 0 ? 1 : 3, (i, at, wide, high) =>
            {
                Facade f = Facade.Around(at, Math.Min(-s * hw, x), Math.Max(-s * hw, x), z0, 5.68f);
                if (at == 0 && i == 0)
                {
                    m.Anchor("torch", f.At(-s * 0.35f, 2.1f, 0.12f), f.Out);
                    Step(m, f.At(-s * 1.2f, 0).X, 5.68f, 1.4f, k.Dressed);
                    return [k.Door(-s * 1.2f, 0.95f, 2.05f), k.Window(s * 1.1f, 1, 1.0f, 1.1f, true)];
                }
                if (at == 0) { List<Opening> row = Small(k, 3, wide, high); if (i == floors - 1 && top != EnglishTop.Eaves) row.Add(EnglishAttic(k, high, 0, 3) with { W = 0.65f }); return row; }
                if (at == 2) return Small(k, 2, wide, high, i == 0);
                if (at != (s > 0 ? 1 : 3)) return [];
                // Towards the yard only the part before the other wing can be seen.
                float ahead = at == 1 ? -1 : 1, middle = (z0 + 5.68f) / 2;
                return i == 0 ? [k.Window(ahead * (3.6f - middle), 1, 0.75f, 1.0f, true)] : [k.Window(ahead * (2.6f - middle), 0.95f, 0.72f, 1.0f), k.Window(ahead * (4.5f - middle), 0.95f, 0.72f, 1.0f)];
            });
            float bx0 = Math.Min(x, s * hw), bx1 = Math.Max(x, s * hw);
            int less = Math.Max(3, floors - 1);
            b = Raise(other, Storeys(other, less), bx0, bx1, z0, z, EnglishTop.Eaves, 0, (i, at, wide, high) =>
                at == 0 ? i == 0 ? [other.Door(s * 1.0f, 0.95f, 2.05f), other.Window(-s * 1.1f, 1, 0.8f, 1.0f, true)] : [other.Door(-s * 1.5f, 0.85f, 1.95f, false) with { Y = 0.03f }, other.Window(-s * 0.2f, 0.95f, 0.7f, 1.0f), other.Window(s * 1.3f, 0.95f, 0.7f, 1.0f)]
                : at == 2 ? Small(other, 2, wide, high, i == 0) : []);
            Facade yard = Facade.Around(0, bx0, bx1, z0, z);
            float half = (bx1 - bx0) / 2;
            for (int i = 1; i < less; i++)
            {
                float foot = b.Foot[i];
                EnglishGallery(m, yard, 0.035f - half, half - 0.035f, foot, reach, other.Oak, 3, i == 1 ? foot : storey - 0.99f, 0, (n + i) % 3, 0);
                if (i + 1 < less || !m.Near) continue;
                // A roof of boards over the topmost.
                using (m.Within(MonumentFrameOf(yard, 0, foot))) Pentice(m, 0.02f - half, half - 0.02f, storey - 0.05f, 0, reach + 0.15f, KitMaterial.Planks, Rgb(0.8f, 0.76f, 0.7f), other.Oak);
            }
            // Up to the first gallery along the party wall, from the street.
            var stair = new Facade(new(s * hw, 0, z + reach), new(0, 0, s));
            EnglishFlight(m, stair, 3.0f * s, -0.05f * s, b.Foot[1], 1.0f, n % 3 == 0, KitMaterial.Rubble, k.LowTint, other.Oak);
            for (int i = 0; i < m.Pick(2, 1, 0); i++)
                EnglishLine(m, new(x + s * 0.02f, b.Foot[1 + i] + 1.75f, z + reach + 0.6f + 0.9f * i), new(s * (hw - 0.1f), b.Foot[1 + i] + 1.7f, z + reach + 0.5f + 0.9f * i), 0.85f, false, m.Pick(6, 3, 0));
            if (m.Near) foreach (float e in (ReadOnlySpan<float>)[z + reach + 0.6f, z + reach + 1.5f]) m.Block(KitMaterial.Timber, other.Oak, s * (hw - 0.09f), 0, e, 0.12f, b.Foot[2] + 2.0f, 0.12f, Sides.Bottom, Vector3.UnitY);
            if (m.Near) EnglishTub(m, x + s * 0.75f, 3.4f, 0.42f, 0.5f, other.Oak, KitMaterial.Glass, Rgb(0.7f, 0.76f, 0.8f));
        }
        else if (shape == 2)
        {
            float z = 4.75f, reach = 1.1f;
            a = b = Raise(k, Storeys(k, floors), -hw, hw, z0, z, top, 0, (i, at, wide, high) =>
            {
                if (at % 2 == 1) return [];
                if (at == 2) return Small(k, 4, wide, high, i == 0);
                if (i == 0)
                {
                    Facade f = Facade.Around(0, -hw, hw, z0, z);
                    m.Anchor("torch", f.At(0, 2.2f, 0.12f), f.Out);
                    return [k.Door(-3.4f, 0.95f, 2.05f), k.Window(-1.6f, 1, 0.8f, 1.0f, true), k.Door(0.9f, 0.95f, 2.05f), k.Window(2.5f, 1, 0.8f, 1.0f, true)];
                }
                List<Opening> row = [k.Door(-3.6f, 0.85f, 1.95f, false) with { Y = 0.03f }, k.Window(-2.1f, 0.95f, 0.72f, 1.0f), k.Window(-0.6f, 0.95f, 0.72f, 1.0f), k.Door(0.8f, 0.85f, 1.95f, false) with { Y = 0.03f }, k.Window(2.2f, 0.95f, 0.72f, 1.0f), k.Window(3.7f, 0.95f, 0.72f, 1.0f)];
                if (i == floors - 1 && top is EnglishTop.Gable or EnglishTop.HalfHip && i == floors - 1) row.Add(EnglishAttic(k, high, 0, 4));
                return row;
            });
            Facade front = Facade.Around(0, -hw, hw, z0, z);
            for (int i = 1; i < floors; i++)
            {
                EnglishGallery(m, front, 0.03f - hw, hw - (i == 1 ? 1.1f : 0.03f), a.Foot[i], reach, k.Oak, 5, i == 1 ? a.Foot[1] : storey - 0.99f, 0, (n / 4 + i) % 3, 0);
                if (m.Near && i < floors - (n % 2)) EnglishLine(m, new(-1.5f, a.Foot[i] + 1.9f, z + reach - 0.12f), new(3.2f, a.Foot[i] + 1.85f, z + reach - 0.12f), 0.8f, false, m.Pick(6, 3, 0));
            }
            EnglishFlight(m, front, hw - 0.03f - 3.0f, hw - 1.05f, a.Foot[1], 1.0f, false, KitMaterial.Planks, White, k.Oak);
        }
        else
        {
            float x = Draw(rng, -0.7f, 0.7f), z = 5.0f;
            List<Opening> Face(EnglishLook look, EnglishTop roof, int count, int i, int at, float wide, float high, float door)
            {
                if (at % 2 == 1) return [];
                if (i == 0 && at == 0) return [look.Door(door, 0.95f, 2.05f), look.Window(-door * 0.8f, 1, 0.8f, 1.05f, true)];
                List<Opening> row = Small(look, at == 0 ? 3 : 2, wide, high, i == 0);
                if (i == 1 && at == 0) row[door > 0 ? 0 : 2] = look.Door(row[door > 0 ? 0 : 2].X, 0.85f, 1.95f, false) with { Y = 0.03f };
                if (i == count - 1 && at == 0 && roof != EnglishTop.Eaves) row.Add(EnglishAttic(look, high, 0, 3) with { W = 0.65f });
                return row;
            }
            int less = floors - 1;
            a = Raise(k, Storeys(k, floors), -hw, x, z0, z, top, 0, (i, at, wide, high) => Face(k, top, floors, i, at, wide, high, -1.3f));
            b = Raise(other, Storeys(other, less), x, hw, z0, z - 0.25f, top == EnglishTop.Eaves ? EnglishTop.Gable : EnglishTop.Eaves, 0, (i, at, wide, high) => Face(other, top == EnglishTop.Eaves ? EnglishTop.Gable : EnglishTop.Eaves, less, i, at, wide, high, 1.3f));
            m.Anchor("torch", new(-hw + 0.45f, 2.1f, z + 0.12f), Vector3.UnitZ);
            Facade front = Facade.Around(0, -hw, hw, z0, z);
            EnglishGallery(m, front, x - 1.7f, x + 1.7f, a.Foot[1], 1.15f, k.Oak, 3, a.Foot[1], 0, n / 4 % 3, 0);
            EnglishFlight(m, new Facade(new(0, 0, z), Vector3.UnitX), n % 2 == 0 ? x + 4.2f : x - 4.2f, n % 2 == 0 ? x + 1.7f : x - 1.7f, a.Foot[1], 0.95f, n % 3 == 1, KitMaterial.Rubble, k.LowTint, k.Oak);
            if (!m.Far) EnglishLine(m, new(x - 2.4f, a.Foot[2] + 1.9f, z + 0.55f), new(x + 2.6f, a.Foot[2] + 1.8f, z + 0.5f), 0.8f, false, m.Pick(7, 3, 0));
            if (m.Near) foreach (float e in (ReadOnlySpan<float>)[x - 2.4f, x + 2.6f]) m.Beam(KitMaterial.Timber, k.Oak, new(e, a.Foot[2] + 1.9f, z - 0.3f), new(e, a.Foot[2] + 1.9f, z + 0.75f), 0.08f, 0.08f);
        }
        if (a.Across) EnglishRoofLight(m, k, (a.Left + a.Right) / 2, a.Front, a.Eaves, a.Slope, a.Rise, 1);
        if (b != a && b.Across) EnglishRoofLight(m, other, (b.Left + b.Right) / 2 + 0.3f, b.Front, b.Eaves, b.Slope, b.Rise, 1);
        a.Stack(m, shape == 2 ? 0.8f : -0.8f * s, -0.2f, 0.9f, 0.6f, 1.3f, k.Stack, k.StackTint);
        b.Stack(m, shape == 2 ? -0.8f : 0.8f * s, -0.45f, 1.1f, 0.6f, 0.9f, other.Stack, other.StackTint);
        for (int i = 0; i < 4; i++)
        {
            float x = (float)m.Trim.Range(-4.2, -0.8) * s, y = (float)m.Trim.Range(0.4, 7);
            if (shape is 0 or 1 && a.Storeys[Math.Min(floors - 1, (int)(y / 2.7f))].Wall == KitMaterial.Plaster && !k.Framed) EnglishPatch(m, new Facade(new(x, 0, a.Front), Vector3.UnitX), 0, y, 0.55f, KitMaterial.Rubble, k.LowTint, 0.006f + 0.003f * i);
        }
        m.Mesh.Footprint = new(5, 6);
        return m.Mesh;
    }
}
