// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where strangers are put up, and where what they came for is stored.
public static partial class Architecture
{
    /// <summary>An inn: a way in for carts, a taproom with its light and its benches to the street, and beds for whoever can pay.</summary>
    /// <param name="plan">0 a long range over a gate, with a wing and its gallery behind; 1 two gables to the street and a court between them, a gallery along its back; 2 one great house, the horses under a roof beside it.</param>
    private static KitMesh EnglishInn(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan, EnglishTrade sign)
    {
        var rng = new Rng(seed * 47 + 29);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        bool thatch = k.Cover == KitMaterial.Thatch;
        float s = n / 2 % 2 == 0 ? 1 : -1, hw = thatch ? 6.5f : 6.66f, z0 = thatch ? -5.0f : -5.1f, z1 = 5.4f - (k.Framed ? 0.32f : 0), ground = 3.05f, reach = k.Framed ? 0.3f : 0;
        var high = new float[floors];
        for (int i = 0; i < floors; i++) high[i] = i == 0 ? ground : Draw(rng, 2.4f, 2.65f);
        EnglishStorey[] Storeys(int bays, float less = 0, bool flush = false) => [.. high.Select((h, i) => k.Floor(i, h - (i == floors - 1 ? less : 0) + (flush && i == 0 ? -0.04f : 0), bays, i == 1 && !flush ? reach : 0) with { Frame = !k.Framed || i == 0 && k.Low != k.High ? EnglishTimber.None : i == 1 ? k.Frame : EnglishTimber.Panels })];
        float door, front = z1;

        switch (plan)
        {
            case 1:
            {
                float wide = 4.2f, back = 0.7f;
                door = 0.95f * s;
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x0 = t > 0 ? hw - wide : -hw, side = t;
                    EnglishHouse wing = EnglishRange(m, k, Storeys(2), x0, x0 + wide, z0, z1, top, k.Pitch * 0.9f, (i, at, w, tall) => at switch
                    {
                        0 => i == 0 ? [k.Window(0, 0.9f, 2.0f, 1.45f, true)] : [.. Row(k.Shut ? 2 : 1, w, k.Window(0, 0.8f, k.Shut ? 0.8f : 1.9f, 1.3f)), .. i == floors - 1 && top != EnglishTop.Hip ? new List<Opening> { EnglishAttic(k, tall, 0, 3) } : []],
                        2 => Row(1, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)),
                        // The windows to the court are only where the court is.
                        _ => (at == 1) == (side > 0) ? Row(2, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)) : [k.Window((at == 1 ? -1 : 1) * 3.4f, 0.95f, 0.8f, 1.05f, i == 0)]
                    });
                    wing.Stack(m, side * 0.45f, -0.3f, 0.9f, 0.7f, 1.0f, k.Stack, k.StackTint);
                    m.Anchor("torch", new(side * (hw - wide / 2 + 1.35f), 2.2f, z1 + 0.12f), Vector3.UnitZ);
                }
                float c0 = -hw + wide - 0.06f, c1 = -c0;
                EnglishHouse hall = EnglishRange(m, k, Storeys(3, 0.35f, true), c0, c1, z0 + 0.08f, back, EnglishTop.Eaves, k.Pitch * 0.62f, (i, at, w, tall) => at switch
                {
                    0 when i == 0 => [k.Door(-s * 0.95f, 2.0f, 2.35f) with { Tint = k.Oak, Landmark = true }, k.Door(door, 1.0f, 2.15f)],
                    0 => i == 1 ? [k.Door(-1.1f, 0.85f, 1.9f, false), k.Door(1.1f, 0.85f, 1.9f, false), k.Window(0, 0.95f, 0.75f, 0.95f) with { Shutters = 0 }] : Row(3, w, k.Window(0, 0.9f, 0.75f, 1.0f)),
                    2 => Row(2, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)),
                    _ => []
                });
                Facade f = Facade.Around(0, c0, c1, z0 + 0.08f, back);
                EnglishGallery(m, f, 0.09f - c1, c1 - 0.09f, ground, 1.35f, k.Oak, 4, ground, floors == 2 ? 2.0f : 2.2f, n % 3, 0);
                if (floors == 2 && hall.Slope < 1.4f) EnglishRoofLight(m, k, 0, hall.Front, hall.Eaves, hall.Slope, hall.Rise, n, false, true);
                EnglishTable(m, 0, 3.7f, 2.0f, k.Oak, EnglishTrade.Tankard);
                if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) EnglishBench(m, new Facade(new(0, 0, 3.7f + (t > 0 ? 0.45f : -0.85f)), Vector3.UnitX), -1.0f, 1.0f, k.Oak, open: true);
                m.Anchor("torch", new(door + s * 0.75f, 2.1f, back + 0.12f), Vector3.UnitZ);
                Step(m, door, back, 1.4f, k.Dressed);
                break;
            }
            case 2:
            {
                float shed = 2.75f, x0 = s > 0 ? -hw : -hw + shed, x1 = x0 + 2 * hw - shed, mid = (x0 + x1) / 2, w0 = x1 - x0;
                door = mid + s * 0.4f;
                EnglishHouse house = EnglishRange(m, k, Storeys(5), x0, x1, -3.4f, z1, top, k.Pitch * (top == EnglishTop.Eaves ? 0.62f : 0.7f), (i, at, w, tall) => at switch
                {
                    0 when i == 0 => [k.Door(door - mid, 1.2f, 2.3f), k.Window(door - mid - 2.6f, 0.9f, 2.1f, 1.45f, true), k.Window(door - mid + 2.6f, 0.9f, 2.1f, 1.45f, true)],
                    0 => Row(5, w, k.Window(0, 0.8f, k.Shut ? 0.75f : 1.1f, 1.25f)),
                    2 => Row(4, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)),
                    _ => (at == 1) == (s > 0) && i == 0 ? [] : Row(3, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0))
                });
                Lamps(door, 0.95f);
                using (m.At(mid, 0, 0)) Corners(w0 / 2, house);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) house.Stack(m, t * 0.62f, house.Across ? -0.15f : 0.2f * t, 0.9f, 1.1f, 0.8f, k.Stack, k.StackTint);
                if (house.Across) for (int i = 0; i < 3; i++) EnglishRoofLight(m, k, mid + (i - 1) * w0 * 0.29f, house.Front, house.Eaves, house.Slope, house.Rise, n + n / 3, i == 1 && n % 2 == 0, i == 1);
                // A roof for the horses, open to the street and to the side.
                Facade wall = Facade.Around(s > 0 ? 1 : 3, x0, x1, -3.4f, z1);
                float deep = z1 + 3.4f, a = s > 0 ? -deep / 2 + 1.3f : -deep / 2 + 0.1f, b = s > 0 ? deep / 2 - 0.1f : deep / 2 - 1.3f;
                EnglishLeanTo(m, wall, a, b, shed - 0.35f, 2.2f, 2.98f, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 4);
                float sx = s * (hw - shed / 2 - 0.1f);
                if (!m.Far)
                {
                    m.Box(KitMaterial.Planks, Times(k.Oak, 0.9f), new(sx - 1.0f, 0.55f, -3.1f), new(sx + 1.0f, 0.95f, -2.6f), Sides.Bottom, Vector3.UnitX);
                    CampHeap(m, KitMaterial.Straw, Rgb(1, 0.88f, 0.56f), sx, -1.2f, 1.0f, 1.3f, 0.16f);
                    CampTrough(m, k.Oak, sx, z1 - 0.25f, 1.6f, 0.55f, 0, n % 2 == 1);
                }
                break;
            }
            default:
            {
                float deep = 5.9f, zb = z1 - deep, gate = -s * (hw - 2.15f), wide = 4.7f, yard = s * (hw - wide);
                door = s * 1.1f;
                EnglishHouse range = EnglishRange(m, k, Storeys(floors > 2 ? 4 : 6), -hw, hw, zb, z1, top, k.Pitch * (top == EnglishTop.Eaves ? 0.86f : 0.9f), (i, at, w, tall) =>
                {
                    var arch = k.Door(gate, 2.7f, 2.7f) with { Tint = k.Oak, Landmark = true, Depth = 0.45f };
                    if (at == 0 && i == 0) return [arch, k.Door(door, 1.1f, 2.2f), k.Window(door + s * 2.6f, 0.9f, 2.4f, 1.45f, true), k.Window(door - s * 1.45f, 0.95f, 0.8f, 1.35f, true)];
                    if (at == 0) return k.Shut || i > 1 || n % 3 != 1 ? Row(floors > 2 ? 4 : k.Framed ? 5 : 6 - n % 2, w, k.Window(0, 0.8f, k.Shut ? 0.75f : 1.1f, 1.25f)) : Row(3, w, k.Window(0, 0.8f, 2.4f, 1.25f));
                    if (at == 2) return i == 0 ? [arch with { X = -gate, Landmark = false }] : Row(floors > 2 ? 3 : 4, w, k.Window(0, 0.95f, 0.8f, 1.05f));
                    return Row(floors > 2 ? 1 : 2, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0));
                });
                Lamps(door, 0.9f);
                Corners(hw, range);
                m.Anchor("torch", new(gate + s * 1.75f, 2.3f, z1 + 0.12f), Vector3.UnitZ);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) range.Stack(m, t * (top == EnglishTop.Hip ? 0.95f : 0.6f), -0.14f, 0.95f, 1.0f, 0.75f, k.Stack, k.StackTint);
                int lights = k.Framed ? 2 : 2 + n % 2;
                for (int i = 0; i < lights; i++) EnglishRoofLight(m, k, 2 * hw * ((i + 0.5f) / lights - 0.5f) * 0.86f, range.Front, range.Eaves, range.Slope, range.Rise, n, lights == 2 && n % 4 == 0, i == 0);
                // The beds for those who come with a cart are over the yard.
                float edge = s * (hw - 0.05f), w0 = Math.Min(yard, edge), w1 = Math.Max(yard, edge);
                EnglishHouse wing = EnglishRange(m, k, Storeys(floors > 2 ? 2 : 3, 0.5f, true), w0, w1, z0, zb + 0.06f, EnglishTop.Gable, k.Pitch * 0.72f, (i, at, w, tall) => at switch
                {
                    0 => [],
                    2 => Row(2, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)),
                    _ => (at == 1) == (s > 0) ? Row(floors > 2 ? 1 : 2, w, k.Window(0, 0.95f, 0.8f, 1.05f, i == 0)) : i > 1 ? Row(1, w, k.Window(0, 0.95f, 0.8f, 1.05f)) : [k.Door(-0.9f, 0.85f, 1.9f, i == 0), k.Window(0.9f, 0.95f, 0.8f, 1.05f, i == 0)]
                });
                Facade court = Facade.Around(s > 0 ? 3 : 1, w0, w1, z0, zb);
                EnglishGallery(m, court, 0.1f - (zb - z0) / 2, (zb - z0) / 2 - 0.1f, ground, 1.25f, k.Oak, 3, ground, 1.0f, n % 3, 3);
                break;
            }
        }

        // The sign hangs out as far as the law allows.
        float at0 = plan == 1 ? s * (hw - 0.4f) : door - s * 1.25f;
        EnglishSign(m, at0, ground + (k.Framed ? 0.95f : 0.55f), z1 + reach, sign, n % 3 == 0 ? 0 : k.Cloth, k.Gilt, 1.15f);
        if (plan != 1)
        {
            Facade f = new(new(0, 0, z1), Vector3.UnitX);
            float x = door + s * 2.6f;
            EnglishBench(m, f, x - 1.0f, x + 1.0f, k.Oak);
            Step(m, door, z1, 1.6f, k.Dressed);
        }
        if (!m.Far)
        {
            float x = plan == 2 ? door - s * 4.7f : plan == 1 ? -s * (hw - 1.0f) : s * (hw - 0.55f);
            EnglishCask(m, x, 0, z1 + 0.42f, 0.33f, 0.85f, Rgb(0.86f, 0.72f, 0.54f));
            if (m.Near) EnglishCask(m, x - s * 0.72f, 0, z1 + 0.38f, 0.33f, 0.85f, Rgb(0.80f, 0.66f, 0.50f));
        }
        m.Mesh.Footprint = new(7, 5.5f);
        return m.Mesh;

        void Corners(float half, EnglishHouse house)
        {
            if (k.Cut && !k.Framed) FrenchQuoins(m, k.Town, half, z1, house.Eaves - (house.Across || top == EnglishTop.Hip ? 0.06f : 0.3f), true);
            else if (k.LowCut || k.Low != k.High) FrenchQuoins(m, k.Town, half, z1, ground - 0.03f, true);
        }

        void Lamps(float x, float apart) { foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(x + t * apart, 2.15f, front + 0.12f), Vector3.UnitZ); }
    }

    /// <summary>A warehouse: goods go in at the bottom and up on a rope, a door on every floor to swing them through.</summary>
    /// <param name="plan">0 one great gable to the street; 1 two of them; 2 the eaves to the street and a lucam in the middle, a second roof behind the first.</param>
    private static KitMesh EnglishWarehouse(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan)
    {
        var rng = new Rng(seed * 43 + 37);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        const float hw = 5.18f, z0 = -8.65f;
        float s = n % 2 == 0 ? 1 : -1, reach = k.Framed ? 0.26f : 0, z1 = 8.75f - reach * Math.Min(2, floors - 1), split = plan == 2 ? -0.2f : z0;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(i, i == 0 ? 3.4f : Draw(rng, 2.35f, 2.6f), plan == 2 ? 3 : 4, i is 1 or 2 ? reach : 0) with { Frame = !k.Framed || i == 0 && k.Low != k.High ? EnglishTimber.None : i == 1 ? k.Frame : EnglishTimber.Panels };
        EnglishTop roof = plan switch { 0 => top, 1 => EnglishTop.Twin, _ => EnglishTop.Eaves };
        EnglishHouse house = EnglishRange(m, k, storeys, -hw, hw, split, z1, roof, k.Pitch * (plan == 2 ? 0.8f : 0.86f), Openings, true, 0, 0.8f);
        if (plan == 2) EnglishRange(m, k, [.. storeys.Select((e, i) => e with { Reach = 0, High = e.High - (i == floors - 1 ? 0.6f : 0), Frame = EnglishTimber.None })], 0.05f - hw, hw - 0.05f, z0, split + 0.06f, EnglishTop.Eaves, k.Pitch * 0.72f, (i, at, w, tall) => at == 0 ? [] : Vents(i, at, w));
        if (k.Cut && !k.Framed) FrenchQuoins(m, k.Town, hw, z1, house.Eaves - (roof == EnglishTop.Eaves ? 0.06f : 0.3f), true);

        float far = house.Front;
        if (plan == 0 && top != EnglishTop.Hip) EnglishHoist(m, 0, house.Eaves + house.Rise * 0.5f + 0.1f, far, Math.Min(1.0f, 9.69f - far), house.Rise * 0.5f + 2.1f, k.Oak, n % 2 == 0 ? EnglishTrade.Cask : EnglishTrade.Star);
        else if (plan == 1) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) EnglishHoist(m, t * hw / 2, house.Eaves + house.Rise * 0.62f, far, Math.Min(0.95f, 9.69f - far), t * s > 0 ? 3.6f : 1.6f, k.Oak, t > 0 ? EnglishTrade.Cask : EnglishTrade.Star);
        else
        {
            float slope = plan == 2 ? house.Slope : house.Rise / (house.Lean * hw);
            EnglishDormer(m, 0, far - 0.03f, house.Eaves + 0.12f, slope, 2.4f, 2.1f, 1.5f, EnglishLucam.Hoist, k.Framed ? k.High : KitMaterial.Planks, k.Framed ? k.HighTint : k.Oak, k.Oak, k.Cover, k.CoverTint, null, k.Frame, true);
            if (plan == 2 && !k.Framed) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) EnglishRoofLight(m, k, t * 3.3f, far, house.Eaves, house.Slope, house.Rise, n, false, false);
        }
        // Somebody has to sit in the warm and count.
        house.Stack(m, plan == 1 ? s * 0.5f : s * 0.6f, plan == 2 ? -0.14f : -0.62f, 0.7f, 0.7f, 0.9f, k.Stack, k.StackTint);

        m.Anchor("torch", new(s * (plan == 1 ? 0.35f : 1.85f), 2.5f, z1 + 0.12f), Vector3.UnitZ);
        uint pale = Rgb(0.90f, 0.76f, 0.56f);
        if (!m.Far)
        {
            float x = -s * (hw - 0.75f), z = z1 + 0.42f;
            CampCrate(m, pale, x, 0, z - 0.02f, 0.85f, 0.7f, 0.66f, 0.06f * s);
            if (m.Near)
            {
                CampCrate(m, Times(pale, 0.9f), x + s * 0.06f, 0.71f, z - 0.04f, 0.62f, 0.5f, 0.52f, -0.12f * s);
                for (int i = 0; i < 2; i++) EnglishCask(m, x + s * (0.88f + 0.68f * i), 0, z, 0.31f, 0.84f, Times(pale, 0.9f + 0.08f * i));
                CampFullSack(m, Rgb(0.92f, 0.84f, 0.68f), s * (hw - 0.6f), 0, z, 0.28f, 0.72f, false, White);
                CampRopeCoil(m, s * (hw - 1.3f), 0, z, 0.28f);
            }
        }
        m.Mesh.Footprint = new(5.5f, 9);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float tall)
        {
            if (at != 0) return plan == 2 && at == 2 ? [] : Vents(i, at, wide);
            var holes = new List<Opening>();
            float[] ways = plan == 1 ? [-wide / 4, wide / 4] : [0];
            foreach (float x in ways)
            {
                if (i == 0) holes.Add(k.Door(x, plan == 1 ? 2.3f : 2.8f, 2.85f) with { Landmark = true, Tint = k.Paint });
                else holes.Add(Hatch(x, 0.2f, 1.35f, tall - 0.5f));
            }
            float set = plan == 1 ? 0 : wide * 0.34f;
            if (i == 0 && plan == 1) holes.Add(k.Window(0, 1.2f, 0.6f, 0.9f, true) with { Shutters = 0 });
            else if (i == 0) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(n % 3 == 0 && !k.Framed ? k.Door(t * set, 1.5f, 2.4f) with { Fill = Fill.Boards, Tint = k.Paint } : k.Window(t * set, 1.1f, 1.0f, 1.1f, true) with { Shutters = 0 });
            else foreach (float x in plan == 1 ? (ReadOnlySpan<float>)[0] : [-set, set]) holes.Add(Vent(i + (int)(x * 3)) with { X = x });
            if (i < floors - 1 || plan == 2 || top == EnglishTop.Hip) return holes;
            float rise = Gable(wide);
            foreach (float x in ways) holes.Add(Hatch(x, tall + rise * 0.06f, 1.2f, Math.Min(1.7f, rise * 0.38f)));
            return holes;
        }

        // How high the gables are, before the house is built.
        float Gable(float wide) => k.Pitch * 0.86f * (plan == 1 ? wide / 4 : wide / 2);

        Opening Hatch(float x, float y, float w, float h) => new(x, y, w, h, Head.Flat, Fill.Boards) { FrameMaterial = k.Cut && !k.Framed ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = k.Cut && !k.Framed ? k.Dressed : k.Oak, Frame = 0.12f, Tint = k.Paint, Depth = 0.14f };

        List<Opening> Vents(int i, int at, float wide)
        {
            int count = at == 2 || plan == 2 || k.Framed ? 3 : 4;
            List<Opening> row = Row(count, wide, Vent(0));
            for (int j = 0; j < count; j++) row[j] = Vent(i * 3 + j * 2 + at) with { X = row[j].X, Y = i == 0 ? 1.5f : 0.85f, Frame = m.Near && at != 2 ? 0.08f : 0 };
            return row;
        }

        Opening Vent(int i) => new(0, 0.85f, 0.62f, 0.8f, Head.Flat, (i * 5 + n) % 4 < 2 ? Fill.Dark : Fill.Boards)
        { FrameMaterial = k.Framed || !k.Cut ? KitMaterial.Timber : KitMaterial.Ashlar, FrameTint = k.Framed || !k.Cut ? k.Oak : k.Dressed, Frame = 0.09f, Tint = k.Paint, Depth = 0.12f };
    }
}
