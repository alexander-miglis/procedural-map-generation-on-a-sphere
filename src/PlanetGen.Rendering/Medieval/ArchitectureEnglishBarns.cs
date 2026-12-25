// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a town keeps: its corn, its horses, and those who have nobody else.
public static partial class Architecture
{
    // ---- Corn ---------------------------------------------------------------------------------------

    /// <summary>A granary: low floors one over the other with a row of vents to each, and a hoist in the gable that serves them all.</summary>
    /// <param name="plan">0 on staddle stones, out of reach of the rats; 1 over an undercroft of arches; 2 of masonry between buttresses.</param>
    /// <param name="louvres">How many vents stand on its ridge.</param>
    private static KitMesh EnglishGranary(string name, int seed, int lod, EnglishLook k, int floors, EnglishTop top, int plan, int louvres)
    {
        var rng = new Rng(seed * 59 + 37);
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        float s = n % 2 == 0 ? 1 : -1, foot = plan == 0 ? 0.86f : 0, hw = plan == 2 ? 3.8f : 4.1f, reach = k.Framed && plan == 1 ? 0.25f : 0;
        float z0 = -8.0f, z1 = plan == 0 ? 7.3f : 8.05f - reach;
        var storeys = new EnglishStorey[floors];
        for (int i = 0; i < floors; i++) storeys[i] = k.Floor(plan == 0 ? i + 1 : i, i == 0 ? plan == 0 ? 2.5f : 3.4f : Draw(rng, 2.15f, 2.4f), 4, i == 1 ? reach : 0) with { Frame = !k.Framed || plan == 1 && i == 0 ? EnglishTimber.None : i == (plan == 1 ? 1 : 0) ? k.Frame : EnglishTimber.Panels };
        EnglishHouse house = EnglishRange(m, k, storeys, -hw, hw, z0, z1, top, k.Pitch * (top == EnglishTop.Hip ? 0.8f : 0.9f), Openings, true, foot, 0.75f);
        if (plan == 0) Staddles();
        if (plan == 2)
        {
            for (int e = 1; e <= 3; e += 2)
                for (int i = 0; i <= 4; i++) Buttress(m, Facade.Around(e, -hw, hw, z0, z1), (i - 2) * (z1 - z0 - 0.7f) / 4, house.Eaves * 0.78f, 0.62f, 0.5f, k.Low, k.LowTint, k.Dressed);
            foreach (int e in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, Facade.Around(0, -hw, hw, z0, z1), e * (hw - 0.32f), house.Eaves * 0.8f, 0.62f, 0.5f, k.Low, k.LowTint, k.Dressed);
        }
        if (k.Cut && !k.Framed && plan != 2 && k.French) FrenchQuoins(m, k.Town, hw, house.Front, house.Eaves - 0.3f, true);

        // The corn goes up on a rope and comes down on a man's back.
        if (top == EnglishTop.Hip)
        {
            float lean = house.Rise / (house.Lean * hw);
            EnglishDormer(m, 0, house.Front - 0.03f, house.Eaves + 0.12f, lean, 2.2f, 2.2f, 1.5f, EnglishLucam.Hoist, k.High, k.HighTint, k.Oak, k.Cover, k.CoverTint, null, k.Frame, true);
            for (int e = -1; e <= 1; e += 2)
                using (m.At(0, 0, 0, e * QuarterTurn))
                    for (int i = -1; i <= 1; i += 2) EnglishDormer(m, i * 3.0f, hw - 0.4f, house.Eaves + 0.4f * house.Slope + 0.1f, house.Slope, 1.3f, 1.05f, 0.75f, EnglishLucam.Gabled, k.High, k.HighTint, k.Oak, k.Cover, k.CoverTint,
                                  new Opening(0, 0.35f, 0.62f, 0.6f, Head.Flat, Fill.Dark) { FrameTint = k.Oak, Frame = 0.08f, Depth = 0.1f }, EnglishTimber.None, e * s > 0);
        }
        else EnglishHoist(m, 0, house.Eaves + house.Rise * 0.52f + 0.1f, house.Front, 0.85f - reach * 0.4f, house.Rise * 0.52f + 1.3f, k.Oak, EnglishTrade.Star);
        for (int i = 0; i < louvres; i++) EnglishLouvre(m, 0, house.Ridge - 0.12f, house.Middle + ((i + 0.5f) / louvres - 0.5f) * (top == EnglishTop.Hip ? 7 : 12), 1.25f, 1.6f, 0.75f, k, false);

        if (m.Near)
        {
            uint sack = Rgb(0.92f, 0.84f, 0.68f);
            for (int i = 0; i < 4; i++) CampFullSack(m, Times(sack, 0.9f + 0.05f * (i % 3)), s * (2.0f + 0.52f * (i % 3)), i == 3 ? 0.62f : 0, z1 + 0.42f + (i == 3 ? 0 : 0.1f * (i % 2)), 0.27f, 0.72f, i == 2, Rgb(0.95f, 0.78f, 0.42f));
            using (m.Within(Matrix4x4.CreateRotationY(QuarterTurn) * Matrix4x4.CreateRotationX(-0.22f) * Matrix4x4.CreateTranslation(-s * (hw - 0.9f), 0, z1 + 0.35f))) CampWheel(m, k.Oak, new(0, 0.55f, 0), 0.54f, 8, 14);
        }
        m.Anchor("torch", new(s * (plan == 1 ? 1.75f : 1.25f), foot + 2.2f, z1 + 0.12f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.5f, 8.5f);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float wide, float tall)
        {
            var holes = new List<Opening>();
            bool under = plan == 1 && i == 0;
            if (at % 2 == 1)
            {
                if (under) return Row(4, wide, new Opening(0, 0, 2.3f, 2.7f, Head.Round, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.2f, Depth = 0.3f });
                List<Opening> row = Row(plan == 2 || k.Framed ? 4 : 5, plan == 2 ? wide - 0.7f : wide, Vent(0));
                for (int j = 0; j < row.Count; j++) holes.Add(Vent(j + i * 2 + at) with { X = row[j].X, Frame = k.Framed ? 0 : 0.09f });
                return holes;
            }
            if (at == 2) { foreach (int t in (ReadOnlySpan<int>)[-1, 1]) if (!under) holes.Add(Vent(i + t + 1) with { X = t * hw * 0.42f }); return holes; }
            if (i == 0)
            {
                holes.Add(k.Door(0, plan == 1 ? 2.6f : 1.5f, plan == 1 ? 2.9f : plan == 0 ? 2.0f : 2.4f, plan > 0) with { Landmark = true });
                if (under) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(new Opening(t * 2.75f, 1.3f, 0.6f, 0.9f, Head.Flat, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.12f, Depth = 0.25f });
            }
            else holes.Add(new Opening(0, 0.24f, 1.15f, tall - 0.55f, Head.Flat, Fill.Boards) { FrameTint = k.Oak, Frame = 0.1f, Tint = k.Paint, Depth = 0.1f });
            if (!under) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(Vent(i + t + 1) with { X = t * hw * 0.6f });
            if (i < floors - 1 || top == EnglishTop.Hip) return holes;
            // The last floor is under the roof itself.
            float rise = k.Pitch * 0.9f * hw;
            holes.Add(new Opening(0, tall + rise * 0.08f, 1.1f, Math.Min(1.7f, rise * 0.3f), Head.Flat, Fill.Boards) { FrameTint = k.Oak, Frame = 0.1f, Tint = k.Paint, Depth = 0.1f });
            return holes;
        }

        // Some are shut, others let the wind through.
        Opening Vent(int i) => new Opening(0, 0.75f, 0.56f, 0.72f, Head.Flat, (i * 5 + n) % 4 < 2 ? Fill.Dark : Fill.Boards)
        { FrameMaterial = k.Framed || !k.Cut ? KitMaterial.Timber : KitMaterial.Ashlar, FrameTint = k.Framed || !k.Cut ? k.Oak : k.Dressed, Frame = 0.09f, Tint = k.Paint, Depth = 0.1f };

        void Staddles()
        {
            m.Box(KitMaterial.Timber, k.Oak, new(-hw - 0.05f, foot - 0.2f, z0 - 0.05f), new(hw + 0.05f, foot + 0.012f, z1 + 0.05f), Sides.None, Vector3.UnitX);
            if (m.Far) { m.Box(KitMaterial.Rubble, Rgb(0.42f, 0.4f, 0.38f), new(-hw + 0.3f, 0, z0 + 0.3f), new(hw - 0.3f, foot - 0.2f, z1 - 0.3f), Sides.Bottom | Sides.Top); return; }
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (j == 1 && i is not (0 or 5)) continue;
                    float x = (j - 1) * (hw - 0.4f), z = z0 + 0.4f + (z1 - z0 - 0.8f) * i / 5;
                    m.Lathe(KitMaterial.Ashlar, Times(k.Dressed, 0.9f), x, z, m.Pick(7, 4, 0), m.Near ? [new(0.25f, 0), new(0.16f, 0.44f), new(0.38f, 0.47f), new(0.3f, 0.6f), new(0.12f, 0.67f)] : [new(0.24f, 0), new(0.3f, 0.67f)]);
                }
            // The steps stop short of the door: a man can step across, a rat cannot.
            for (int i = 0; i < 3; i++) m.Block(KitMaterial.Ashlar, Times(k.Dressed, 0.88f + 0.05f * i), 0, 0, z1 + 0.42f + 0.32f * i, 1.7f, 0.66f - 0.2f * i, 0.32f);
        }
    }

    // ---- Charity --------------------------------------------------------------------------------------

    /// <summary>An almshouse: one door and one window to each old man or woman, all under one roof, and a chapel to pray for whoever paid for it.</summary>
    /// <param name="plan">0 a covered walk before the doors; 1 two storeys, the upper doors along a gallery; 2 the chapel in the middle between two low wings.</param>
    /// <param name="top">The roof of the chapel.</param>
    /// <param name="spire">How high the point of its bell turret goes, for each metre of its width.</param>
    private static KitMesh EnglishAlmshouse(string name, int seed, int lod, EnglishLook k, int plan, EnglishTop top, float spire)
    {
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        const float hw = 9.7f, z0 = -3.8f, cw = 4.4f;
        float s = n / 2 % 2 == 0 ? 1 : -1, z1 = plan == 0 ? 1.7f : plan == 1 ? 2.2f : 2.7f, cz = plan == 2 ? 3.75f : 3.5f, c0 = plan == 2 ? -cw / 2 : s > 0 ? hw - cw : -hw, c1 = c0 + cw, cx = (c0 + c1) / 2;
        int floors = plan == 1 ? 2 : 1;
        var hearths = new List<(EnglishHouse House, float U)>();
        if (plan == 2) { Wing(-hw, c0 + 0.06f); Wing(c1 - 0.06f, hw); }
        else if (s > 0) Wing(-hw, c0 + 0.06f);
        else Wing(c1 - 0.06f, hw);

        // Stone is for God, whatever the rest is built of.
        EnglishLook holy = k with { Frame = EnglishTimber.None, High = k.Low, HighTint = k.LowTint, Cut = true };
        EnglishHouse chapel = EnglishRange(m, holy, [new(plan == 1 ? 5.9f : 4.6f, k.Low, k.LowTint)], c0, c1, z0, cz, top, k.Pitch * 1.1f, (_, at, wide, high) => at == 0
            ? plan == 1 || n % 2 == 1
                ? [k.Door(0, 1.3f, 2.35f), Light(0, 3.1f, 1.5f, high - 2.7f, 2), .. Rose(high)]
                : [Light(0, 1.35f, 2.0f, high - 1.2f, 3), .. Rose(high)]
            : at == 2 ? [Light(0, 1.8f, 1.1f, 2.4f, 1)]
            : plan != 2 && at == (s > 0 ? 1 : 3) ? Row(3, wide, Light(0, 1.6f, 0.62f, high - 2.4f, 0)) : []);
        foreach (int e in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, Facade.Around(0, c0, c1, z0, cz), e * (cw / 2 - 0.3f), chapel.Eaves * 0.8f, 0.55f, 0.45f, k.Low, k.LowTint, k.Dressed);
        EnglishBell(m, cx, chapel.Ridge - 0.1f, top == EnglishTop.Hip ? chapel.Middle + 0.5f : chapel.Front - 1.1f, 0.95f, spire, k);
        foreach (var (house, u) in hearths) house.Stack(m, u, -0.24f, 0.8f, 1.0f, 0.62f, k.Stack, k.StackTint);
        m.Mesh.Footprint = new(10, 4);
        return m.Mesh;

        Opening Light(float x, float y, float w, float h, int bars) => new(x, y, w, h, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.18f, Depth = 0.28f, Uprights = bars, Levels = bars > 1 ? 1 : 0, Landmark = w > 1.4f };
        List<Opening> Rose(float high) => top == EnglishTop.Hip ? [] : [new Opening(0, high + 1.0f, 0.8f, 0.8f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = k.Dressed, Frame = 0.14f, Depth = 0.22f, Uprights = 1, Levels = 1 }];

        void Wing(float a, float b)
        {
            float wide = b - a, half = wide / 2, mid = (a + b) / 2;
            int rooms = (int)MathF.Round(wide / 3.0f);
            float apart = half / rooms - (plan == 2 ? 0.635f : 0.72f);
            bool frame = floors == 1 && k.Framed;
            var storeys = new EnglishStorey[floors];
            for (int i = 0; i < floors; i++) storeys[i] = k.Floor(frame ? 1 : i, i == 0 ? floors == 1 ? 3.2f : 2.75f : 2.8f, 2 * rooms);
            EnglishHouse row = EnglishRange(m, k, storeys, a, b, z0 + 0.15f, z1, EnglishTop.Eaves, k.Pitch * (plan == 2 ? 1.0f : 0.85f), (i, at, w, tall) =>
            {
                if (at % 2 == 1) return at == (a < -9 ? 3 : 1) ? [k.Window(0.3f, 0.95f, 0.8f, 1.1f, i == 0)] : [];
                if (at == 2) return Row(rooms, w - 0.8f, k.Window(0, 1.0f, 0.75f, 1.0f, i == 0));
                var holes = new List<Opening>();
                for (int r = 0; r < rooms; r++)
                {
                    // Two doors side by side, then two windows: neighbours share a bench.
                    float t = r % 2 == 0 ? 1 : -1, x = At(r);
                    holes.Add(k.Door(x + t * apart, 0.86f, 1.95f, i == 0 && !frame) with { Y = i == 0 ? 0 : 0.02f, Landmark = plan != 0 && i == 0 });
                    holes.Add(k.Window(x - t * apart, 0.85f, plan == 2 ? 0.7f : 0.85f, 1.0f, i == 0 && !frame) with { Shutters = 0 });
                }
                return holes;
            });
            Facade f = Facade.Around(0, a, b, z0, z1);
            for (int r = 0; r < rooms; r++)
            {
                float t = r % 2 == 0 ? 1 : -1, x = At(r) - t * apart, other = r % 2 == 1 && r + 1 < rooms ? At(r + 1) - apart : x;
                if (r % 2 == 0 && r > 0) continue;
                EnglishBench(m, f, Math.Max(-half + 0.1f, x - 0.52f), other + 0.52f, k.Wealth > 1 ? k.Dressed : k.Oak, k.Wealth > 1);
            }
            for (int r = 1; r < rooms; r += 2) hearths.Add((row, At(r) / half - 0.5f * wide / rooms / half));
            if (plan == 0)
                EnglishLeanTo(m, f, -half + 0.02f, half - 0.02f, 1.9f, 2.2f, 2.72f, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, rooms + 1);
            else if (plan == 1)
            {
                EnglishGallery(m, f, -half + 0.05f, half - 0.05f, 2.75f, 1.35f, k.Oak, rooms + 1, 2.75f, 2.2f, n % 3);
                using (m.Within(MonumentFrameOf(f, 0, 2.75f)))
                    EnglishLeanTo(m, new Facade(Vector3.Zero, Vector3.UnitX), -half + 0.02f, half - 0.02f, 1.45f, 2.25f, 2.6f, k.High, k.HighTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 0, true);
                EnglishFlight(m, f, a < -9 ? -half + 0.2f : half - 0.2f, a < -9 ? -half + 2.9f : half - 2.9f, 2.75f, 0.95f, false, k.Low, k.LowTint, k.Oak);
            }
            if (plan > 0) for (int r = 0; r < rooms; r += plan == 1 ? 2 : 1) EnglishRoofLight(m, k, mid + At(r) + 0.02f, row.Front, row.Eaves, row.Slope, row.Rise, plan == 1 ? 0 : 1 + n % 2, false, true);
            for (int r = 0; r < rooms; r += 2) m.Anchor("torch", f.At(At(r) + half / rooms, 2.05f, 0.12f), f.Out);
            float At(int r) => -half + wide * (r + 0.5f) / rooms;
        }
    }

    /// <summary>A bell in an open turret astride a ridge.</summary>
    /// <param name="y">Height of the ridge.</param>
    /// <param name="spire">Height of its roof for each metre of its width.</param>
    private static void EnglishBell(Mason m, float x, float y, float z, float w, float spire, EnglishLook k)
    {
        using var _ = m.At(x, y, z);
        float half = w / 2, top = 1.75f, tip = top + w * spire;
        if (m.Far)
        {
            m.Block(KitMaterial.Planks, Times(k.Oak, 0.75f), 0, -w, 0, w, top + w, w, Sides.Bottom | Sides.Top);
            m.Taper(k.Cover, k.CoverTint, 0, top, 0, w, w, 0.03f, 0.03f, tip - top);
            return;
        }
        m.Block(k.Framed || !k.French ? KitMaterial.Planks : k.Cover, k.Framed || !k.French ? k.Oak : k.CoverTint, 0, -w, 0, w, w + 0.45f, w, Sides.Bottom);
        foreach (int a in (ReadOnlySpan<int>)[-1, 1]) foreach (int b in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, k.Oak, a * (half - 0.07f), 0.45f, b * (half - 0.07f), 0.13f, top - 0.45f, 0.13f, Sides.Bottom | Sides.Top, Vector3.UnitY);
        m.Lathe(KitMaterial.Iron, Rgb(1, 0.78f, 0.42f), 0, 0, m.Pick(9, 5, 0), m.Near ? [new(0.3f, 0.78f), new(0.21f, 0.98f), new(0.17f, 1.22f), new(0.02f, 1.34f)] : [new(0.02f, 0.79f), new(0.3f, 0.78f), new(0.02f, 1.34f)]);
        if (m.Near) m.Lathe(KitMaterial.Iron, Rgb(0.4f, 0.32f, 0.22f), 0, 0, 9, [new(0.02f, 0.86f), new(0.29f, 0.785f)]);
        m.Box(KitMaterial.Timber, k.Oak, new(-half - 0.1f, top - 0.02f, -half - 0.1f), new(half + 0.1f, top + 0.08f, half + 0.1f), Sides.Top);
        m.Taper(k.Cover, k.CoverTint, 0, top + 0.08f, 0, w + 0.2f, w + 0.2f, 0.03f, 0.03f, tip - top - 0.08f);
        if (m.Near) EnglishCross(m, k, tip);
    }

    /// <summary>A gilded cross on the point of a small roof.</summary>
    private static void EnglishCross(Mason m, EnglishLook k, float y)
    {
        m.Box(KitMaterial.Plaster, k.Gilt, new(-0.025f, y - 0.05f, -0.025f), new(0.025f, y + 0.62f, 0.025f), Sides.Bottom);
        m.Box(KitMaterial.Plaster, k.Gilt, new(-0.18f, y + 0.36f, -0.022f), new(0.18f, y + 0.41f, 0.022f), Sides.None);
    }

    // ---- Horses ---------------------------------------------------------------------------------------

    /// <summary>A stable: a row of half doors with straw behind them, hay overhead, a trough and a rail to tie up to.</summary>
    /// <param name="plan">0 a low range with a hoist to its hay; 1 stalls behind open posts and a coach house at the end; 2 a range with a round tower for the pigeons; 3 two storeys, a loft of slats over an arch in the middle.</param>
    private static KitMesh EnglishStables(string name, int seed, int lod, EnglishLook k, EnglishTop top, int plan)
    {
        var m = new Mason(name, seed, lod);
        int n = seed & 0xFFFF;
        const float hw = 8.12f, z0 = -4.2f;
        float s = n / 2 % 2 == 0 ? 1 : -1, z1 = plan == 1 ? 1.5f : 2.9f, end = plan switch { 1 => 5.0f, 2 => 3.2f, _ => 0 };
        float a = s > 0 ? -hw : end > 0 ? -hw + end - 0.06f : -hw, b = s > 0 && end > 0 ? hw - end + 0.06f : hw, wide = b - a, mid = (a + b) / 2;
        uint hay = Rgb(1, 0.88f, 0.56f);
        // Where the horses look out.
        float[] doors = plan switch
        {
            0 => [-6.3f, -3.4f, 0.1f, 3.4f, 6.3f],
            3 => [-6.4f, -3.5f, 3.5f, 6.4f],
            2 => [mid - 4.6f, mid - 1.55f, mid + 1.5f, mid + 4.6f],
            _ => []
        };
        var storeys = new List<EnglishStorey> { k.Floor(plan != 3 && k.Framed && k.Wealth < 2 && plan != 1 ? 1 : 0, plan == 3 ? 3.3f : 3.0f, 5) };
        if (plan == 3) storeys.Add(new EnglishStorey(2.0f, k.Framed ? k.High : KitMaterial.Planks, k.Framed ? k.HighTint : Times(k.Oak, 1.05f)) { Frame = k.Frame, Bays = 6 });
        EnglishHouse range = EnglishRange(m, k, [.. storeys], a, b, z0, z1, plan is 1 or 2 ? EnglishTop.Eaves : top, k.Pitch * (plan == 3 ? 0.75f : 0.95f), Openings, true, 0, 0.8f);
        Facade f = Facade.Around(0, a, b, z0, z1);
        for (int i = 0; i < doors.Length; i++) HalfDoor(doors[i] - mid, i);

        if (plan == 1)
        {
            // The horses stand with their heads to the wall, under a roof on posts.
            EnglishLeanTo(m, f, -wide / 2 + 0.02f, wide / 2 - 0.02f, 2.6f, 2.25f, 2.75f, k.Low, k.LowTint, k.Cover, k.CoverTint, k.Oak, null, 0, null, null, 5, true);
            if (!m.Far)
                for (int i = 0; i < 4; i++)
                {
                    float x = -wide / 2 + wide * (i + 0.5f) / 4;
                    using (m.Within(MonumentFrameOf(f, 0, 0)))
                    {
                        if (i > 0) m.Box(KitMaterial.Planks, Times(k.Oak, 0.95f), new(x - wide / 8 - 0.05f, 0.35f, 0.02f), new(x - wide / 8 + 0.05f, 1.35f, 2.2f), Sides.Back, Vector3.UnitZ);
                        if (m.Near && i % 2 == 0) CampManger(m, k.Oak, hay, x, 0.6f, 1.7f);
                        else m.Box(KitMaterial.Planks, Times(k.Oak, 0.9f), new(x - 0.9f, 0.55f, 0.02f), new(x + 0.9f, 0.95f, 0.5f), Sides.Back, Vector3.UnitX);
                        CampHeap(m, KitMaterial.Straw, hay, x, 1.35f, 1.1f, 0.9f, 0.14f);
                    }
                }
            // A gable to the street, wide enough for a coach.
            float e0 = s > 0 ? hw - end : -hw, e1 = e0 + end;
            EnglishHouse coach = EnglishRange(m, k, [k.Floor(0, 3.6f, 3), k.Floor(1, 2.3f, 3, 0.25f)], e0, e1, z0 - 0.04f, 3.68f, top, k.Pitch, (i, at, w, tall) => at == 0
                ? i == 0 ? [k.Door(0, 2.8f, 3.05f) with { Landmark = true }] : [k.Window(-1.15f, 0.8f, 0.85f, 1.05f), k.Window(1.15f, 0.8f, 0.85f, 1.05f), .. top == EnglishTop.Hip ? new List<Opening>() : [EnglishAttic(k, tall, 0, 3.4f)]]
                : at == (s > 0 ? 1 : 3) ? Row(2, w, k.Window(0, 0.9f, 0.8f, 1.05f, i == 0)) : at == 2 ? Row(2, w, k.Window(0, 0.9f, 0.8f, 1.05f, i == 0)) : []);
            coach.Stack(m, s * 0.5f, -0.3f, 0.9f, 0.7f, 0.9f, k.Stack, k.StackTint);
        }
        else range.Stack(m, plan == 2 ? -s * 0.86f : s * 0.86f, -0.3f, 0.8f, 0.7f, 0.8f, k.Stack, k.StackTint);
        if (plan == 2) Pigeons();
        if (plan is 0 or 2 or 3)
        {
            // Hay goes up through a door in the roof, and some of it comes down again.
            float x = plan == 3 ? 0 : plan == 2 ? mid : 1.7f, w = plan == 3 ? 3.4f : 2.3f, set = 0.03f, high = plan == 3 ? 1.6f : 1.9f;
            EnglishDormer(m, x, range.Front - set, range.Eaves + set * range.Slope + 0.1f, range.Slope, w, high, w * 0.55f, EnglishLucam.Hoist, plan == 3 ? k.High : k.Framed ? k.High : KitMaterial.Planks, plan == 3 || k.Framed ? k.HighTint : k.Oak, k.Oak, k.Cover, k.CoverTint,
                new Opening(0, 0.12f, 1.25f, high - 0.25f, Head.Flat, Fill.Dark) { FrameTint = k.Oak, Frame = 0.1f, Depth = 0.3f }, k.Frame, true);
            if (!m.Far) CampHeap(m, KitMaterial.Straw, hay, x, range.Front - set - 0.12f, 0.5f, 0.3f, 0.55f, 0.12f, range.Eaves + 0.14f, 0, true);
            if (plan != 3) for (int t = -1; t <= 1; t += 2) if (t * s < 0 || plan == 0) EnglishRoofLight(m, k, plan == 2 ? mid + t * 4.2f : t * 5.2f, range.Front, range.Eaves, range.Slope, range.Rise, 1 + n % 2, false, true);
        }

        // What stands before it.
        float yard = plan == 1 ? 4.55f : z1 + 0.6f, tx = plan switch { 0 => -5.0f, 1 => -s * 5.6f, 2 => mid + s * 3.0f, _ => -5.0f };
        CampTrough(m, k.Oak, tx, yard + (plan == 1 ? 0.2f : 0), 2.2f, 0.62f, 0, n % 2 == 1);
        if (!m.Far && plan != 1)
        {
            float rx = plan == 2 ? mid - s * 2.6f : 5.0f, rz = z1 + 1.55f;
            for (int i = -1; i <= 1; i++) m.Block(KitMaterial.Timber, k.Oak, rx + 1.4f * i, 0, rz, 0.13f, 1.12f, 0.13f, Sides.Bottom, Vector3.UnitY);
            m.Box(KitMaterial.Timber, Times(k.Oak, 1.08f), new(rx - 1.65f, 0.92f, rz + 0.066f), new(rx + 1.65f, 1.03f, rz + 0.16f), Sides.None, Vector3.UnitX);
            if (m.Near) foreach (float x in (ReadOnlySpan<float>)[-0.8f, 0.6f]) using (m.Within(Matrix4x4.CreateTranslation(rx + x, 1.02f, rz + 0.12f))) CampHitch(m, 0, 0, 1);
        }
        if (m.Near && plan != 2)
        {
            CampHeap(m, KitMaterial.Earth, Rgb(0.66f, 0.50f, 0.32f), plan == 1 ? -s * 2.9f : 1.7f, plan == 1 ? 4.7f : z1 + 0.75f, 0.8f, 0.45f, 0.5f);
            CampHeap(m, KitMaterial.Straw, hay, plan == 1 ? -s * 3.0f : 1.6f, plan == 1 ? 4.7f : z1 + 0.75f, 0.5f, 0.3f, 0.6f);
        }
        EnglishSign(m, plan == 1 ? s * (hw - end) + (s > 0 ? 0.3f : -0.3f) : plan == 2 ? mid : -1.6f, plan == 1 ? 3.3f : 2.75f, plan == 1 ? 3.7f : z1, EnglishTrade.Horseshoe, 0, k.Gilt, 0.9f);
        m.Mesh.Footprint = new(8.5f, 4.5f);
        return m.Mesh;

        List<Opening> Openings(int i, int at, float w, float tall)
        {
            var small = new Opening(0, i == 0 ? 1.5f : 0.7f, 0.6f, 0.6f, Head.Flat, Fill.Dark) { FrameTint = k.Oak, Frame = 0.08f, Depth = 0.12f };
            if (i == 1) return at == 0 ? [.. Row(6, w, small with { W = 1.5f, H = 0.75f, Fill = Fill.Boards, Tint = k.Paint }).Where(o => MathF.Abs(o.X) > 1.7f)] : at == 2 ? Row(4, w, small) : Row(2, w, small);
            if (at == 2) return Row(5, w, small);
            if (at % 2 == 1) return (at == 1) == (b > hw - 0.1f) || (at == 3) == (a < 0.1f - hw) ? [k.Window(0.4f, 1.1f, 0.8f, 0.9f, true)] : [];
            if (plan == 1) return [k.Door(-s * (w / 2 - 0.9f), 0.95f, 2.05f)];
            var holes = new List<Opening>();
            foreach (float x in doors) holes.Add(new Opening(x - mid, 0, 1.24f, 2.2f, k.LowCut && k.Cut && !k.Framed ? Head.Round : Head.Flat, Fill.Dark)
            { FrameMaterial = k.LowCut && !k.Framed ? KitMaterial.Ashlar : KitMaterial.Timber, FrameTint = k.LowCut && !k.Framed ? k.Dressed : k.Oak, Frame = 0.13f, Depth = 0.3f, Landmark = true });
            if (plan == 3) holes.Add(k.Door(0, 2.7f, 2.85f) with { Landmark = true });
            if (plan == 0) holes.Add(k.Door(1.72f, 0.9f, 2.0f));
            if (plan == 2) holes.Add(k.Door(-s * (w / 2 - 0.62f), 0.8f, 2.0f) with { Frame = 0.1f });
            return holes;
        }

        // Its lower leaf is shut; the upper one stands open against the wall.
        void HalfDoor(float x, int i)
        {
            if (m.Far) return;
            float front = m.Near ? -0.08f : 0.05f, t = i % 2 == 0 ? 1 : -1, half = 0.615f;
            uint leaf = Times(k.Paint, 1.0f - 0.08f * (i % 2));
            m.Quad(KitMaterial.Planks, leaf, f.At(x - half, 0.03f, front), f.At(x + half, 0.03f, front), f.At(x + half, 1.16f, front), f.At(x - half, 1.16f, front), Vector3.UnitY);
            m.Quad(KitMaterial.Straw, hay, f.At(x - half, 1.14f, m.Near ? -0.13f : 0.046f), f.At(x + half, 1.14f, m.Near ? -0.13f : 0.046f), f.At(x + half, i % 3 == 1 ? 1.72f : 1.48f, m.Near ? -0.29f : 0.046f), f.At(x - half, 1.6f, m.Near ? -0.29f : 0.046f));
            if (!m.Near) return;
            m.Quad(KitMaterial.Planks, leaf, f.At(x - half, 1.16f, front), f.At(x + half, 1.16f, front), f.At(x + half, 1.16f, front - 0.05f), f.At(x - half, 1.16f, front - 0.05f), Vector3.UnitX);
            foreach (float y in (ReadOnlySpan<float>)[0.22f, 0.92f]) m.Bar(new Facade(f.At(0, 0, front), f.Right), Times(k.Oak, 0.9f), x - half + 0.03f, y, x + half - 0.03f, y, 0.11f, 0.03f);
            float a0 = x + t * 0.78f, a1 = x + t * 1.38f;
            m.Slab(f, KitMaterial.Planks, leaf, Math.Min(a0, a1), Math.Max(a0, a1), 1.22f, 2.14f, 0.07f, Vector3.UnitY);
            foreach (float y in (ReadOnlySpan<float>)[1.36f, 1.98f]) m.Slab(f, KitMaterial.Iron, White, Math.Min(a0, a1) + 0.02f, Math.Max(a0, a1) - 0.04f, y - 0.03f, y + 0.03f, 0.082f);
        }

        // Only a lord may keep them, and he wants that seen.
        void Pigeons()
        {
            float r = 1.72f, x = s * (hw - r + 0.1f), z = 1.15f, high = 6.6f;
            int sides = m.Pick(16, 9, 7);
            m.Lathe(k.Low, k.LowTint, x, z, sides, [new(r + 0.04f, 0), new(r, high)]);
            if (m.Near) foreach (float y in (ReadOnlySpan<float>)[3.4f, high - 0.22f]) m.Lathe(KitMaterial.Ashlar, k.Dressed, x, z, sides, [new(r + 0.01f, y), new(r + 0.12f, y + 0.03f), new(r + 0.12f, y + 0.13f), new(r + 0.01f, y + 0.2f)]);
            m.Lathe(k.Cover, k.CoverTint, x, z, sides, m.Far ? [new(r, high), new(0.45f, high + 2.6f)] : [new(r - 0.1f, high - 0.04f), new(r + 0.2f, high - 0.08f), new(r + 0.2f, high), new(1.0f, high + 1.35f), new(0.42f, high + 2.6f)]);
            EnglishLouvre(m, x, high + 2.55f, z, 0.62f, 0.62f, 0.55f, k, false);
            m.Anchor("door", new(x, 0, z + r + 0.02f), Vector3.UnitZ);
            if (!m.Far) m.Box(KitMaterial.Planks, k.Paint, new(x - 0.42f, 0, z + r - 0.4f), new(x + 0.42f, 1.85f, z + r + 0.07f), Sides.Bottom | Sides.Back, Vector3.UnitY);
            if (!m.Near) return;
            for (int i = 0; i < 16; i++)
                using (m.At(x, 0, z, (i + 0.5f) * MathF.Tau / 16))
                {
                    var g = new Facade(new(0, 0, r * MathF.Cos(MathF.PI / 16) + 0.03f), Vector3.UnitX);
                    if (i % 2 == 0) for (int j = 0; j < 2; j++) m.Quad(KitMaterial.Iron, Rgb(0.2f, 0.18f, 0.17f), g.At(-0.1f, 4.6f + 0.7f * j), g.At(0.1f, 4.6f + 0.7f * j), g.At(0.1f, 4.86f + 0.7f * j), g.At(-0.1f, 4.86f + 0.7f * j));
                    else if (i % 4 == 1) m.Slab(g, KitMaterial.Ashlar, k.Dressed, -0.3f, 0.3f, 4.42f, 4.5f, 0.16f);
                }
        }
    }
}
