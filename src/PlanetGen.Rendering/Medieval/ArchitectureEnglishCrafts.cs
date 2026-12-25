// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where a town gets its bread, its beer and its bath, on either side of the Channel.
public static partial class Architecture
{
    // ---- Bread --------------------------------------------------------------------------------------

    /// <summary>A baker's house: loaves on the counter in front, and the oven where everybody can see that it is lit.</summary>
    /// <param name="plan">0 the oven stands under a roof of its own beside the house; 1 behind a house as wide as the plot, with a rack of loaves in front; 2 it bulges out of a bakehouse built on.</param>
    private static KitMesh EnglishBakery(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan, EnglishShop shop, EnglishTrade trade)
    {
        var rng = new Rng(seed * 19 + 17);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1, w = plan == 1 ? 7.1f : 4.9f, z1 = 4.75f - (k.Framed ? 0.3f : 0), z0 = plan == 1 ? -2.6f : -4.6f, cx = plan == 1 ? 0 : s * (3.62f - w / 2), high = 3.05f;
        uint clay = Rgb(1, 0.82f, 0.70f);
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(i, i == 0 ? high : Draw(rng, 2.5f, 2.8f), plan == 1 ? 4 : 3, i == 1 ? 0.3f : 0);
        EnglishHouse house = EnglishRange(m, k, storeys, cx - w / 2, cx + w / 2, z0, z1, top, k.Pitch * (top == EnglishTop.Eaves ? 0.72f : 0.95f), Openings);
        bool dressed = k.Cut && !k.Framed;
        if (dressed) using (m.At(cx, 0, 0)) FrenchQuoins(m, k.Town, w / 2, z1, house.Eaves - 0.3f, true);
        else if (k.LowCut || k.Low != k.High) using (m.At(cx, 0, 0)) FrenchQuoins(m, k.Town, w / 2, z1, high - 0.03f, true);
        if (house.Across)
            for (int i = 0, count = plan == 1 ? 2 : 1; i < count; i++) EnglishRoofLight(m, k, cx + (i - (count - 1) / 2f) * 3.4f, house.Front, house.Eaves, house.Slope, house.Rise, n, n % 2 == 0, i == 0);

        // The chimney of the oven is the widest in the street, and stands outside the wall from the ground up.
        float side = cx - s * w / 2, ox = plan == 1 ? -s * 1.2f : -s * 2.52f, oz = plan == 1 ? -3.25f : plan == 0 ? 1.7f : 1.55f, up = house.Ridge + Draw(rng, 0.5f, 1.0f);
        KitMaterial stack = k.Stack == KitMaterial.Ashlar ? k.Low : k.Stack;
        uint stackTint = k.Stack == KitMaterial.Ashlar ? k.LowTint : k.StackTint;
        if (plan == 1)
        {
            if (!m.Far) m.Taper(stack, stackTint, ox + s * 1.9f, 0, z0 - 0.4f, 1.5f, 0.9f, 1.5f, 0.9f, 2.6f, false);
            if (!m.Far) m.Taper(stack, stackTint, ox + s * 1.9f, 2.6f, z0 - 0.4f, 1.5f, 0.9f, 0.9f, 0.8f, 0.7f, false);
            Chimney(m, ox + s * 1.9f, z0 - 0.4f, m.Far ? 0 : 3.3f, up, 0.9f, 0.8f, stack, stackTint);
        }
        else
        {
            float at = side - s * 0.48f, back = plan == 0 ? 0.1f : -0.5f;
            if (!m.Far) m.Taper(stack, stackTint, at, 0, back, 1.0f, 1.6f, 1.0f, 1.6f, 3.4f, false);
            if (!m.Far) m.Taper(stack, stackTint, at, 3.4f, back, 1.0f, 1.6f, 0.8f, 0.9f, 0.8f, false);
            Chimney(m, at, back, m.Far ? 0 : 4.2f, up, 0.8f, 0.9f, stack, stackTint);
        }
        house.Stack(m, plan == 1 ? s * 0.8f : s * 0.5f, house.Across ? 0.2f : -0.5f, 0.8f, 0.55f, 0.75f, k.Stack, k.StackTint);

        // Looking out of the side wall, from the front to the back on the left and the other way round on the right.
        Facade wall = Facade.Around(s > 0 ? 3 : 1, cx - w / 2, cx + w / 2, z0, z1);
        float Along(float z) => (z - (z0 + z1) / 2) * s;
        void Lean(float za, float zb, float reach, float low, float peak, List<Opening>? front, int ends, List<Opening>? facing, int posts)
        {
            float a = Math.Min(Along(za), Along(zb)), b = Math.Max(Along(za), Along(zb));
            EnglishLeanTo(m, wall, a, b, reach, low, peak, k.Low, Times(k.LowTint, 0.96f), k.Cover, k.CoverTint, k.Oak, front, ends, s > 0 ? null : facing, s > 0 ? facing : null, posts);
        }
        float room = 3.7f + side * s;
        if (plan == 0)
        {
            EnglishOven(m, ox, oz, 1.02f, k.Low, k.LowTint, clay);
            Lean(0.95f, 3.55f, room, 2.4f, 3.75f, null, 0, null, 2);
            Lean(-4.5f, -0.75f, room, 2.2f, 3.3f, [], 3, [k.Window(0, 1.1f, 0.8f, 0.8f, true)], 0);
            EnglishFirewood(m, new Facade(new(ox, 0, -0.75f), Vector3.UnitX), -1.1f, 1.1f, 1.5f, k.Oak);
        }
        else if (plan == 2)
        {
            Lean(-4.5f, oz, room, 2.5f, 4.0f, [k.Window(0, 1.1f, 0.8f, 0.8f, true)], 3, [], 0);
            // Half of the oven stands out of the front, under tiles of its own.
            m.Lathe(k.Low, Times(k.LowTint, 0.94f), ox, oz - 0.1f, m.Pick(12, 8, 6), [new(1.12f, 0), new(1.12f, 1.55f)]);
            m.Lathe(k.Cover, k.CoverTint, ox, oz - 0.1f, m.Pick(12, 8, 6), m.Far ? [new(1.14f, 1.55f), new(0.02f, 2.5f)] : [new(1.05f, 1.5f), new(1.3f, 1.44f), new(1.3f, 1.54f), new(0.02f, 2.55f)]);
            m.Anchor("torch", new(ox + s * 0.95f, 2.0f, oz + 0.12f), Vector3.UnitZ);
            EnglishFirewood(m, new Facade(new(side - s * 0.02f, 0, 3.35f), new(0, 0, s)), -0.8f, 1.0f, 1.2f, k.Oak);
        }
        else
        {
            EnglishOven(m, ox, oz, 1.25f, k.Low, k.LowTint, clay, MathF.PI);
            if (m.Near) EnglishFirewood(m, new Facade(new(s * 2.6f, 0, z0), -Vector3.UnitX), -0.9f, 0.7f, 1.3f, k.Oak);
        }

        // Flour, and what is ready.
        float px = plan == 1 ? s * 1.5f : ox;
        if (m.Near)
        {
            if (plan != 1)
                for (int i = 0; i < 2; i++) CampFullSack(m, Rgb(0.98f, 0.94f, 0.84f), px + (i - 0.5f) * 0.62f, 0, 4.25f + 0.2f * i, 0.25f, 0.72f, i == 1, Rgb(1, 0.98f, 0.94f));
            CampBasket(m, Rgb(0.9f, 0.76f, 0.5f), plan == 1 ? -s * 3.1f : px - s * 0.4f, 0, plan == 1 ? 5.0f : 3.75f, 0.3f, 0.34f, KitMaterial.Plaster, Rgb(0.88f, 0.60f, 0.32f), 6);
            // The peel, leaning where it was put down.
            if (plan == 0)
            {
                m.Beam(KitMaterial.Timber, k.Oak, new(side - s * 0.35f, 0.02f, 3.2f), new(side - s * 0.05f, 2.0f, 3.2f), 0.045f, 0.045f, false);
                m.Beam(KitMaterial.Planks, Rgb(0.96f, 0.86f, 0.7f), new(side - s * 0.09f, 1.75f, 3.2f), new(side - s * 0.03f, 2.2f, 3.2f), 0.34f, 0.03f, true, Vector3.UnitX);
            }
        }
        using (m.At(cx, 0, 0)) EnglishSign(m, s * (w / 2 - 0.35f), high + (k.Framed ? 0.85f : 0.4f), house.Face[Math.Min(1, floors - 1)], trade, 0, k.Gilt, 1.15f);
        m.Mesh.Footprint = new(4, 5);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float tall)
        {
            if (i == 0 && at == 0) return EnglishStreetFloor(m, k, Facade.Around(0, cx - w / 2, cx + w / 2, z0, z1), wide, tall, s, shop, EnglishTrade.Loaf, shop == EnglishShop.Arches ? 2 : 1 + n % 3);
            if (at == 0)
            {
                List<Opening> holes = Row(plan == 1 ? 4 - n % 2 : 2, wide, k.Window(0, 0.8f, k.Shut ? 0.8f : 1.15f, Math.Min(1.45f, tall - 1.15f)));
                if (i == floors - 1 && top is not (EnglishTop.Eaves or EnglishTop.Hip)) holes.Add(EnglishAttic(k, tall, 0, 3.5f));
                return holes;
            }
            if (i == 0) return at == 2 && plan != 1 ? [k.Door(0.8f, 0.95f, 2.1f), k.Window(-1.2f, 1, 0.8f, 1.0f, true)] : [];
            return at == 2 ? Row(2, wide, k.Window(0, 0.9f, 0.75f, 1.0f)) : Row(2, wide, k.Window(0, 0.9f, 0.8f, 1.05f));
        }
    }

    // ---- Beer ---------------------------------------------------------------------------------------

    /// <summary>A brewery: the hall with the coppers and the malt loft over it, the kiln with its cowl, and a yard full of casks.</summary>
    /// <param name="plan">0 a gable to the street, the kiln beside it; 1 the hall across the plot behind a yard, the kiln in front; 2 two gables side by side, the kiln behind them.</param>
    /// <param name="round">A round kiln under a cone, rather than a square one.</param>
    private static KitMesh EnglishBrewery(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan, bool round)
    {
        var rng = new Rng(seed * 43 + 23);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1, front = plan == 1 ? 1.1f : 6.5f - (k.Framed ? 0.3f : 0), back = plan == 2 ? -3.0f : -6.6f;
        float x0 = plan switch { 0 => s > 0 ? -1.75f : -6.05f, _ => -6.05f }, x1 = plan switch { 0 => s > 0 ? 6.05f : 1.75f, _ => 6.05f }, w = x1 - x0, cx = (x0 + x1) / 2;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(i, i == 0 ? 3.9f : i == floors - 1 ? 2.4f : 2.9f, plan == 0 ? 4 : 6, i == 1 ? 0.3f : 0);
        float gate = plan == 2 ? -s * w / 4 : plan == 1 ? s * 1.4f : cx;
        float r = plan == 2 ? 1.75f : round ? 1.95f : 1.9f, kx = plan switch { 0 => -s * 4.05f, 1 => -s * 4.0f, _ => s * 3.2f }, kz = plan switch { 0 => 2.4f, 1 => 3.115f, _ => -4.9f };
        EnglishHouse hall = EnglishRange(m, k, storeys, x0, x1, back, front, top, k.Pitch * (top == EnglishTop.Eaves ? 0.75f : top == EnglishTop.Twin ? 1 : 0.8f), Openings);
        if (k.Cut && !k.Framed) using (m.At(cx, 0, 0)) FrenchQuoins(m, k.Town, w / 2, front, hall.Eaves - 0.3f, true);

        // The kiln where the malt is dried: a hearth below, a hair cloth above, and the reek goes out through the cowl.
        float kiln = plan == 2 ? hall.Eaves + 0.6f : 5.6f, peak = Draw(rng, 3.6f, 4.4f);
        if (round)
        {
            m.Lathe(k.Low, k.LowTint, kx, kz, m.Pick(16, 9, 7), [new(r + 0.05f, 0), new(r, kiln)]);
            m.Lathe(k.Cover, k.CoverTint, kx, kz, m.Pick(16, 9, 7), m.Far ? [new(r, kiln), new(1.1f, kiln + peak * 0.5f), new(0.4f, kiln + peak)] : [new(r - 0.1f, kiln - 0.06f), new(r + 0.24f, kiln - 0.1f), new(r + 0.24f, kiln), new(r * 0.72f, kiln + peak * 0.37f), new(0.84f, kiln + peak * 0.71f), new(0.42f, kiln + peak)]);
            if (m.Near) m.Lathe(KitMaterial.Ashlar, k.Dressed, kx, kz, 16, [new(r + 0.02f, kiln * 0.5f), new(r + 0.1f, kiln * 0.5f + 0.02f), new(r + 0.1f, kiln * 0.5f + 0.16f), new(r + 0.02f, kiln * 0.5f + 0.18f)]);
        }
        else
        {
            for (int e = 0; e < 4; e++)
            {
                Facade f = Facade.Around(e, kx - r, kx + r, kz - r, kz + r);
                List<Opening> holes = e == 2 ? [] : [new Opening(0, 3.4f, 0.5f, 0.8f, Head.Round, Fill.Dark) { Frame = 0.1f, FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Depth = 0.25f }];
                if (e == 0) holes.Add(k.Door(0, 1.0f, 2.0f));
                if (m.Far) EnglishFar(m, f, holes);
                m.Wall(f, 2 * r, kiln, m.Far ? [] : holes, k.Low, k.LowTint);
            }
            // Its roof goes up so steeply that the cowl stands on what is left of the point.
            float eave = m.Far ? 0 : 0.24f;
            if (!m.Far) using (m.At(kx, 0, kz)) m.Box(KitMaterial.Timber, k.Oak, new(-r - eave, kiln - 0.12f, -r - eave), new(r + eave, kiln, r + eave), Sides.Top);
            m.Taper(k.Cover, k.CoverTint, kx, kiln, kz, 2 * (r + eave), 2 * (r + eave), 0.8f, 0.8f, peak, false);
            if (m.Near && k.Cut) using (m.At(kx, 0, 0)) FrenchQuoins(m, k.Town, r, kz + r, kiln - 0.13f, true);
        }
        if (round) { m.Anchor("door", new(kx, 0, kz + r + 0.02f), Vector3.UnitZ); if (!m.Far) m.Box(KitMaterial.Planks, k.Paint, new(kx - 0.5f, 0, kz + r - 0.4f), new(kx + 0.5f, 2.0f, kz + r + 0.08f), Sides.Bottom | Sides.Back, Vector3.UnitY); }
        // The hearth of the coppers comes first: that is the smoke one looks for.
        hall.Stack(m, plan == 0 ? s * 0.55f : plan == 1 ? s * 0.7f : -s * 0.96f, plan == 1 ? -0.4f : -0.45f, 1.1f, 0.95f, 1.5f, k.Stack, k.StackTint);
        EnglishLouvre(m, kx, kiln + peak - 0.1f, kz, 1.0f, 1.0f, 0.75f, k with { Cover = KitMaterial.Planks, CoverTint = Rgb(0.98f, 0.95f, 0.88f) }, true);
        if (plan != 2) EnglishLouvre(m, plan == 0 ? cx : -s * 1.0f, hall.Ridge - 0.1f, plan == 0 ? hall.Middle - 0.6f : hall.Middle, 1.3f, 2.0f, 0.8f, k, false, plan == 0 ? 0 : QuarterTurn);
        if (plan == 0)
        {
            float middle = (front + back) / 2, p = (back + 0.2f - middle) * s, q = (kz - r + 0.3f - middle) * s;
            EnglishLeanTo(m, Facade.Around(s > 0 ? 3 : 1, x0, x1, back, front), Math.Min(p, q), Math.Max(p, q), 3.9f, 2.6f, 4.2f, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, [k.Window(-1.4f, 1.1f, 0.8f, 0.9f, true), k.Window(1.4f, 1.1f, 0.8f, 0.9f, true)]);
        }

        // The gable or the dormer the sacks go up to.
        if (top == EnglishTop.Eaves)
            EnglishDormer(m, gate, hall.Front - 0.03f, hall.Eaves + 0.12f, hall.Slope, 2.1f, 2.3f, 1.4f, EnglishLucam.Hoist, k.High, k.HighTint, k.Oak, k.Cover, k.CoverTint, null, EnglishTimber.None, true);
        else EnglishHoist(m, gate, hall.Eaves + hall.Rise * 0.5f + 0.2f, hall.Front, 0.8f - (hall.Front - front) * 0.3f, hall.Rise * 0.5f + 0.9f, k.Oak, EnglishTrade.Cask);

        // Casks: the great one, and those that go out to the inns.
        float yz = plan == 1 ? 4.6f : front + 0.02f, yx = plan switch { 0 => -s * 3.4f, 1 => s * 3.6f, _ => s * 3.7f };
        uint stave = Rgb(0.90f, 0.72f, 0.54f);
        if (plan == 2) yz = front;
        if (plan == 0) yz = 5.3f;
        if (plan != 2)
        {
            foreach (int e in (ReadOnlySpan<int>)[-1, 1]) if (!m.Far) m.Block(KitMaterial.Timber, k.Oak, yx, 0, yz - 0.15f + e * 0.6f, 3.4f, 0.24f, 0.18f, Sides.Bottom, Vector3.UnitX);
            for (int i = 0; i < 2; i++) EnglishTun(m, yx + (i - 0.5f) * 1.7f, 0.24f, yz - 0.15f, 0.8f, 1.7f, Times(stave, 0.94f + 0.06f * i));
        }
        float ax = plan switch { 0 => -s * 5.6f, 1 => s * 0.5f, _ => -s * 0.2f }, az = plan switch { 0 => 5.9f, 1 => 5.7f, _ => front + 0.45f };
        if (m.Near)
        {
            for (int i = 0; i < 3; i++) EnglishCask(m, ax + 0.72f * i * (plan == 0 ? s * 0.4f : 1), 0, az - (plan == 0 ? 0.1f : 0), 0.33f, 0.88f, Times(stave, 0.88f + 0.05f * i));
            if (plan != 0) EnglishCask(m, ax + 0.36f, 0.88f, az, 0.33f, 0.88f, stave);
        }
        using (m.At(gate, 0, 0)) EnglishSign(m, s * 1.9f, 3.68f, front, EnglishTrade.Tankard, k.Paint, k.Gilt, 1.1f);
        m.Anchor("torch", new(gate - s * 1.75f, 2.7f, front + 0.12f), Vector3.UnitZ);
        m.Mesh.Footprint = new(6.5f, 7);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float tall)
        {
            bool last = i == floors - 1;
            float off = gate - cx, rise = k.Pitch * (top == EnglishTop.Twin ? w / 4 : 0.4f * w);
            Opening small = k.Window(0, i == 0 ? 1.4f : 0.7f, 0.9f, i == 0 ? 1.3f : last ? 1.0f : 1.3f, i == 0);
            if (at == 0)
            {
                var holes = new List<Opening>();
                if (i == 0)
                {
                    holes.Add(k.Door(off, 2.6f, 3.0f) with { Landmark = true });
                    foreach (Opening o in Row(plan == 0 ? 2 : 4, wide * 0.94f, small)) if (MathF.Abs(o.X - off) > 2.2f && !(plan == 1 && MathF.Abs(o.X - kx) < r + 0.6f)) holes.Add(o);
                    return holes;
                }
                foreach (Opening o in Row(plan == 0 ? 3 : 6, wide * 0.96f, small)) if (!(top == EnglishTop.Eaves && last && MathF.Abs(o.X - off) < 0.4f)) holes.Add(o);
                if (last && top != EnglishTop.Eaves) holes.Add(new Opening(top == EnglishTop.Twin ? off : 0, tall + rise * 0.12f, 1.15f, Math.Min(1.8f, rise * 0.32f), Head.Flat, Fill.Boards) { FrameTint = k.Oak, Frame = 0.1f, Tint = k.Paint, Depth = 0.1f });
                return holes;
            }
            if (at == 2) return i == 0 ? [] : Row(3, wide, small);
            bool kilnSide = plan == 0 && at == (s > 0 ? 3 : 1);
            return kilnSide && i == 0 ? [] : Row(plan == 1 ? 2 : 4, wide, small);
        }
    }

    // ---- The bath -----------------------------------------------------------------------------------

    /// <summary>A bathhouse: a porch to undress in, a hall full of tubs under louvres that let out the steam, and the flues of its boilers.</summary>
    /// <param name="plan">0 a nave with aisles behind a porch of columns; 1 two storeys with a gallery for those who have bathed; 2 two wings about a pool.</param>
    private static KitMesh EnglishBathhouse(string name, int seed, int lod, EnglishLook k, EnglishTop top, int plan, int louvres)
    {
        var rng = new Rng(seed * 47 + 29);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1;
        Opening light = new(0, 2.6f, 0.62f, 1.0f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.13f, Depth = 0.22f, Uprights = 1, Levels = 0 };
        uint water = Rgb(0.62f, 0.86f, 0.90f), copper = Rgb(1, 0.66f, 0.42f);
        EnglishHouse hall;
        switch (plan)
        {
            case 0:
            {
                const float hw = 3.2f, z1 = 3.6f, z0 = -6.7f, aisle = 2.4f;
                hall = EnglishRange(m, k, [new(5.6f, k.High, k.HighTint) { Frame = k.Frame, Bays = 3 }], -hw, hw, z0, z1, top, k.Pitch * 0.75f, (i, at, wide, high) => at % 2 == 1
                    ? Row(5, wide, light with { Y = 4.2f, H = 0.85f })
                    : at == 0 ? [k.Door(0, 1.5f, 2.6f), .. Row(3, 5.4f, light with { Y = 4.1f, H = 1.1f })] : Row(2, wide, light));
                for (int e = -1; e <= 1; e += 2)
                {
                    Facade wall = Facade.Around(e > 0 ? 1 : 3, -hw, hw, z0, z1);
                    float half = (z1 - z0) / 2;
                    List<Opening> face = [light with { X = 0, Y = 1.3f }];
                    EnglishLeanTo(m, wall, -half + 0.02f, half - 0.02f, aisle, 2.75f, 4.0f, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, Row(4, 2 * half, light with { Y = 1.3f }), 3, e > 0 ? face : null, e > 0 ? null : face);
                }
                Porch(-5.6f, 5.6f, z1, 2.8f, 2.7f, 3.75f, 5);
                break;
            }
            case 1:
            {
                const float hw = 5.55f, z0 = -6.6f;
                float z1 = 3.7f;
                hall = EnglishRange(m, k, [k.Floor(0, 3.3f, 5), k.Floor(1, 2.8f, 5)], -hw, hw, z0, z1, top, k.Pitch * 0.62f, (i, at, wide, high) =>
                    at == 0 ? i == 0 ? [k.Door(0, 1.4f, 2.5f), k.Window(-3.4f, 1.3f, 1.0f, 1.2f, true), k.Window(3.4f, 1.3f, 1.0f, 1.2f, true)] : [k.Door(0, 1.0f, 2.1f, false) with { Y = 0.02f }, k.Window(-3.6f, 0.9f, 1.1f, 1.2f), k.Window(-1.8f, 0.9f, 1.1f, 1.2f), k.Window(1.8f, 0.9f, 1.1f, 1.2f), k.Window(3.6f, 0.9f, 1.1f, 1.2f)]
                    : Row(at == 2 ? 3 : 4, wide, i == 0 ? light with { Y = 1.6f } : k.Window(0, 0.9f, 0.8f, 1.1f)), true, 0, 0.6f);
                Facade f = Facade.Around(0, -hw, hw, z0, z1);
                const float reach = 2.3f;
                EnglishGallery(m, f, -hw + 0.05f, hw - 0.05f, 3.3f, reach, k.Oak, 6, 3.3f, 2.35f, n / 2 % 3, 3);
                using (m.Within(MonumentFrameOf(f, 0, 3.3f)))
                    EnglishLeanTo(m, new Facade(Vector3.Zero, Vector3.UnitX), -hw + 0.02f, hw - 0.02f, reach + 0.1f, 2.4f, 2.78f, k.High, k.HighTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 0);
                EnglishLine(m, new(-5.2f, 5.1f, z1 + reach - 0.35f), new(-0.6f, 5.1f, z1 + reach - 0.35f), 0.9f, false, m.Pick(6, 3, 0));
                break;
            }
            default:
            {
                const float hw = 5.55f, z0 = -6.6f, z1 = -0.6f, wing = 3.5f;
                hall = EnglishRange(m, k, [k.Floor(0, 4.4f, 5)], -hw, hw, z0, z1, EnglishTop.Eaves, k.Pitch * 0.85f, (i, at, wide, high) =>
                    at == 0 ? [k.Door(0, 1.4f, 2.5f), .. Row(2, 3.8f, light with { Y = 2.0f, H = 1.3f })] : at == 2 ? Row(5, wide, light) : [light]);
                for (int e = -1; e <= 1; e += 2)
                {
                    float a = e > 0 ? hw - wing : 0.03f - hw, b = e > 0 ? hw - 0.03f : -hw + wing;
                    EnglishHouse side = EnglishRange(m, k, [k.Floor(0, 3.3f, 3)], a, b, z1 - 0.5f, 5.4f, top, k.Pitch * 0.9f, (i, at, wide, high) =>
                        at == 0 ? [k.Window(-0.8f, 1.2f, 0.74f, 1.2f, true), k.Window(0.8f, 1.2f, 0.74f, 1.2f, true), .. top == EnglishTop.Hip ? new List<Opening>() : [EnglishAttic(k, high, 0, 2.4f)]]
                        : at == (e > 0 ? 3 : 1) ? [k.Door(e * 1.6f, 1.0f, 2.1f), light with { X = -e * 0.6f, Y = 1.4f }] : at == 2 ? [] : Row(3, wide, light with { Y = 1.5f }));
                    side.Stack(m, e * 0.5f, -0.1f, 0.9f, 0.6f, 0.9f, k.Stack, k.StackTint);
                }
                // The pool, with a rim to sit on.
                m.Lathe(KitMaterial.Ashlar, k.Dressed, 0, 3.2f, m.Pick(16, 8, 6), m.Far ? [new(1.75f, 0), new(1.75f, 0.5f), new(0.01f, 0.5f)] : [new(1.8f, 0), new(1.8f, 0.42f), new(1.88f, 0.44f), new(1.88f, 0.55f), new(1.5f, 0.55f), new(1.5f, 0.36f)], false);
                if (!m.Far) m.Lathe(KitMaterial.Glass, water, 0, 3.2f, m.Pick(16, 8, 6), [new(1.52f, 0.40f), new(0.01f, 0.41f)], false);
                Porch(-2.0f, 2.0f, z1, 1.7f, 2.6f, 3.4f, 4);
                break;
            }
        }
        // Boilers all along the back.
        for (int i = plan == 2 ? 1 : 0; i < (plan == 2 ? 2 : 3); i++)
        {
            if (plan == 0) Chimney(m, (i - 1) * 2.0f, -6.7f + 0.55f, 2, hall.Ridge + 0.7f - 0.5f * MathF.Abs(i - 1), 0.75f, 0.9f, k.Stack, k.StackTint);
            else hall.Stack(m, (i - 1) * 0.62f, plan == 1 ? -0.85f : -0.55f, 0.6f + 0.3f * (i % 2), 0.7f, 0.9f, k.Stack, k.StackTint);
        }
        for (int i = 0; i < louvres; i++)
        {
            float t = (i + 0.5f) / louvres - 0.5f, size = louvres == 1 ? 1.9f : 1.35f;
            if (hall.Across) EnglishLouvre(m, t * (top == EnglishTop.Hip && plan == 1 ? 5.2f : 9.0f), hall.Ridge - 0.12f, hall.Middle, size, size * 1.35f, 0.7f + size * 0.2f, k, true, QuarterTurn);
            else EnglishLouvre(m, 0, hall.Ridge - 0.12f, hall.Middle + 0.4f + t * 8.4f, size, size * 1.35f, 0.7f + size * 0.2f, k, true);
        }
        // What tells a stranger what kind of house this is.
        float sx = plan == 2 ? -s * 3.8f : s * (plan == 0 ? 5.3f : 5.0f), sz = plan switch { 0 => 6.4f, 1 => 6.0f, _ => 5.4f };
        EnglishSign(m, sx - (plan == 2 ? 0 : s * 0.4f), plan == 1 ? 3.0f : plan == 0 ? 2.55f : 3.2f, sz, EnglishTrade.Tub, 0, copper, plan == 0 ? 0.8f : 1.1f);
        if (m.Near)
        {
            float tx = plan == 2 ? 0 : -s * 3.4f, tz = plan == 0 ? 5.0f : plan == 1 ? 4.9f : 6.2f;
            EnglishTub(m, tx, tz, 0.72f, 0.62f, k.Oak, KitMaterial.Glass, water);
            if (plan != 2) EnglishTub(m, tx + s * 1.7f, tz + 0.2f, 0.5f, 0.5f, k.Oak, KitMaterial.Glass, water);
            CampPot(m, KitMaterial.Iron, copper, new(tx + s * 0.95f, 0, tz + 0.75f), 0.2f, 0.3f, water, false);
        }
        EnglishFirewood(m, Facade.Around(2, -5.6f, 5.6f, plan == 0 ? -6.7f : -6.6f, 0), -2.6f, 2.6f, 1.3f, k.Oak);
        m.Mesh.Footprint = new(6, 7);
        return m.Mesh;

        // Columns under a lean-to roof: stone where there is money, else turned oak.
        void Porch(float a, float b, float z, float reach, float high, float up, int columns)
        {
            EnglishLeanTo(m, new Facade(new(0, 0, z), Vector3.UnitX), a, b, reach, high, up, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, k.Cut ? 0 : columns);
            m.Anchor("torch", new(1.25f, 2.3f, z + 0.12f), Vector3.UnitZ);
            if (!k.Cut || m.Far) return;
            m.Box(KitMaterial.Ashlar, Times(k.Dressed, 0.94f), new(a, 0, z), new(b, 0.14f, z + reach), Sides.Bottom | Sides.Back);
            for (int i = 0; i < columns; i++)
            {
                float x = a + 0.28f + (b - a - 0.56f) * i / (columns - 1), at = z + reach - 0.26f;
                m.Lathe(KitMaterial.Ashlar, k.Dressed, x, at, m.Pick(8, 5, 0), m.Near ? [new(0.24f, 0.13f), new(0.24f, 0.26f), new(0.16f, 0.32f), new(0.15f, high - 0.5f), new(0.25f, high - 0.26f), new(0.25f, high - 0.2f), new(0.02f, high - 0.2f)] : [new(0.18f, 0.13f), new(0.18f, high - 0.2f)]);
            }
        }
    }
}
