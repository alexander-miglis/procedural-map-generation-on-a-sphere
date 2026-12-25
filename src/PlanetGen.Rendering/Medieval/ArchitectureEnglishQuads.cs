// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Houses built round a court: the college with its lawn, and the palace of a great lord.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>
    /// One wing of a house round a court: a wall on each side that shows, and a ridged roof that may run on into the next wing.
    /// </summary>
    /// <param name="along">Whether the ridge runs along x.</param>
    /// <param name="holes">What each side has, or null for a side that is built against something.</param>
    /// <param name="crested">Whether a battlement stands on its long sides, with the gutter behind it. The caller draws it.</param>
    /// <param name="halved">Whether its long walls are cut in the middle, where a buttress hides the seam: two kinds of windows side by side cost less so.</param>
    /// <param name="run0">How far the roof goes on past the end at the lower coordinate; run1 past the other one.</param>
    private static void EnglishRange(Mason m, float x0, float x1, float z0, float z1, float eaves, float rise, bool along, Func<int, List<Opening>?> holes, bool crested,
                                     in EnglishMasonry t, float run0 = 0, float run1 = 0, float storey = 0, bool halved = false)
    {
        for (int s = 0; s < 4; s++)
        {
            List<Opening>? all = holes(s);
            if (all is null) continue;
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float width = s % 2 == 0 ? x1 - x0 : z1 - z0;
            bool end = along == (s % 2 == 1);
            if (end)
            {
                m.Gable(f, width, eaves, rise, all, t.Wall, t.Tint);
                EnglishCoping(m, f, width, eaves, rise, t, false);
            }
            else if (halved)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                    m.Wall(f, k < 0 ? [new(-width / 2, 0), new(0, 0), new(0, eaves), new(-width / 2, eaves)] : [new(0, 0), new(width / 2, 0), new(width / 2, eaves), new(0, eaves)],
                           all.FindAll(o => o.X * k > 0), t.Wall, t.Tint, !crested);
            else m.Wall(f, width, eaves, all, t.Wall, t.Tint, !crested);
            foreach (Opening o in all) if (s != 2 && o.Fill == Fill.Glass && o.Head == Head.Pointed) EnglishTracery(m, f, o, t.Dressed);
            if (!m.Near) continue;
            // The courses of the long sides go round the corners, those of the gables stop behind them.
            float reach = width / 2 + (end ? -0.01f : 0.09f), lift = along ? 0 : 0.012f;
            if (storey > 0) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -reach, reach, storey - 0.09f + lift, storey + 0.09f + lift, end ? 0.07f : along ? 0.09f : 0.08f);
            if (crested && !end) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -reach, reach, eaves - 0.13f + lift, eaves + 0.08f + lift, 0.11f);
        }
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, half = (along ? x1 - x0 : z1 - z0) / 2, span = along ? z1 - z0 : x1 - x0;
        // A roof behind a gable of stone stops short of it, one that dies into a wing runs on.
        bool closed0 = holes(along ? 3 : 2) is not null, closed1 = holes(along ? 1 : 0) is not null;
        float a = -half + (closed0 ? m.Far ? 0 : 0.3f : -run0), b = half - (closed1 ? m.Far ? 0 : 0.3f : -run1);
        using var _ = m.At(cx, 0, cz, along ? QuarterTurn : 0);
        // Where two wings meet, their roofs must not have their undersides in one plane.
        m.Roof(new RoofPlan(crested && !m.Far ? span - 0.7f : span, a, b, m.Far && !along ? eaves - 0.02f : eaves, rise)
        {
            Material = t.Cover, Tint = t.CoverTint, EdgeTint = t.Oak, Eave = crested ? 0 : 0.3f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = t.Wall, GableTint = t.Tint
        });
    }

    /// <summary>A battlement on a stretch of one side of a wing.</summary>
    private static void EnglishCrest(Mason m, in Facade f, float x0, float x1, float eaves, in EnglishMasonry t, bool ends = false, bool plain = false) =>
        EnglishBattlement(m, f, x0 + 0.012f, x1 - 0.012f, eaves, 0.35f, t.Wall, t.Tint, t.Dressed, 0.45f, 0.55f, ends, plain);

    /// <summary>Rooms on two floors: a small window above another in every bay, and in some a door.</summary>
    /// <param name="shown">Whether the upper row is still drawn on the far model.</param>
    private static List<Opening> EnglishRooms(ReadOnlySpan<float> bays, float low, float up, in EnglishMasonry t, int door = -1, bool shown = false)
    {
        var all = new List<Opening>();
        for (int i = 0; i < bays.Length; i++)
        {
            if (i == door) all.Add(new Opening(bays[i], 0, 1.3f, 2.5f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.26f, Depth = 0.35f, Tint = t.Oak });
            else all.Add(EnglishCasement(bays[i], low, 1.3f, 1.4f, t.Dressed));
            all.Add(EnglishCasement(bays[i], up, 1.4f, 1.7f, t.Dressed) with { Landmark = shown && i % 2 == 0 });
        }
        return all;
    }

    /// <summary>The middles of so many equal bays between two points.</summary>
    private static float[] EnglishBays(float from, float to, int count)
    {
        var bays = new float[count];
        for (int i = 0; i < count; i++) bays[i] = from + (to - from) * (i + 0.5f) / count;
        return bays;
    }

    /// <summary>A stack of tall chimney shafts, eight-sided and side by side on one foot, that smoke together.</summary>
    /// <param name="turn">Along which way the shafts stand in line.</param>
    /// <param name="faint">Whether the far model can do without it.</param>
    private static void EnglishStack(Mason m, float x, float z, float foot, float neck, float top, int shafts, KitMaterial wall, uint tint, uint dressed, float turn = 0, bool faint = false)
    {
        using var _ = m.At(x, 0, z, turn);
        float pitch = 0.72f, wide = shafts * pitch + 0.25f;
        if (m.Far)
        {
            if (!faint) m.Block(wall, Times(tint, 0.9f), 0, foot, 0, wide * 0.92f, top - foot, 0.8f);
            m.Anchor("chimney", new(0, top + 0.3f, 0), Vector3.UnitY);
            return;
        }
        m.Block(wall, tint, 0, foot, 0, wide, neck - foot, 1.0f, Sides.Bottom | Sides.Top);
        if (m.Near) m.Taper(KitMaterial.Ashlar, dressed, 0, neck, 0, wide + 0.16f, 1.16f, wide - 0.1f, 0.8f, 0.22f, true, true);
        else m.Taper(wall, tint, 0, neck, 0, wide, 1.0f, wide - 0.45f, 0.5f, top - neck);
        for (int i = 0; i < shafts && m.Near; i++)
        {
            float cx = (i - (shafts - 1) / 2f) * pitch;
            // Each has its own height, as each has its own hearth.
            float up = top - 0.10f * (i % 2);
            MonumentPrism(m, wall, i % 2 == 0 ? tint : Times(tint, 0.93f), 6, [new(0.26f, neck + 0.12f), new(0.24f, up - 0.45f), new(0.37f, up - 0.20f), new(0.34f, up), new(0.02f, up)], cx);
        }
        m.Anchor("chimney", new(0, top + 0.3f, 0), Vector3.UnitY);
    }

    /// <summary>
    /// A gatehouse about the local origin: a cart can ride through it along z, there are rooms over the arch, and a turret stands on every corner.
    /// </summary>
    /// <param name="w">Half its width; d is half its depth.</param>
    /// <param name="r">From the middle of a turret to its side.</param>
    /// <param name="cap">How the turrets end, as for <see cref="EnglishTurret"/>.</param>
    /// <param name="floors">Where each storey over the arch begins.</param>
    /// <param name="clear">From where up its flanks show over the roofs beside it.</param>
    private static void EnglishGatehouse(Mason m, float w, float d, float high, float r, int cap, float pass, float arch, float[] floors, float clear, in EnglishMasonry t, int arms)
    {
        KitMaterial wall = t.Wall;
        uint tint = t.Tint, dressed = t.Dressed;
        var way = new Opening(0, 0, pass, arch, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.45f, Depth = 2 * d };
        float first = floors[0], inner = w - r * 0.92f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -w, w, -d, d);
            float width = s % 2 == 0 ? 2 * w : 2 * d, clearHalf = width / 2 - r * 0.92f;
            if (s % 2 == 0) m.Wall(f, width, first, [s == 0 ? way : way with { Depth = 0 }], wall, tint, false);
            var rooms = new List<Opening>();
            for (int i = 0; i < floors.Length; i++)
            {
                float y = floors[i], h = (i + 1 < floors.Length ? floors[i + 1] : high) - y;
                if (s % 2 == 1)
                {
                    if (y > clear) rooms.Add(EnglishCasement(0, y - first + 0.9f, 1.3f, h - 1.7f, dressed));
                    continue;
                }
                if (i == 0 && s == 2 && floors.Length > 2 && m.Far) m.Anchor("window", f.At(0, y + 0.55f + (h - 1.1f) * 0.55f, Math.Min(1.7f, inner * 0.52f) + 0.05f), f.Out);
                else if (i == 0 && (s == 0 || floors.Length > 2)) EnglishOriel(m, f, 0, y + 0.55f, Math.Min(1.7f, inner * 0.52f), h + (floors.Length > 2 && s == 0 ? floors[2] - floors[1] : 0) - 1.1f, t, t.Paint);
                else if (i > 1 || s == 2 || floors.Length < 3)
                    foreach (int k in (ReadOnlySpan<int>)[-1, 1]) rooms.Add(EnglishCasement(k * inner * 0.44f, y - first + 0.8f, Math.Min(1.7f, inner * 0.5f), h - 1.6f, dressed) with { Landmark = s == 0 });
                else foreach (int k in (ReadOnlySpan<int>)[-1, 1]) rooms.Add(EnglishCasement(k * inner * 0.72f, y - first + 0.8f, 0.8f, h - 1.6f, dressed));
            }
            m.Wall(new Facade(f.At(0, first), f.Right), width, high - first, rooms, wall, tint);
            foreach (float y in floors)
                if (m.Near && (s == 0 || y >= clear || s == 2)) m.Slab(f, KitMaterial.Ashlar, dressed, -clearHalf, clearHalf, y - 0.11f, y + 0.11f, 0.12f);
            if (m.Near) m.Slab(f, KitMaterial.Ashlar, dressed, -clearHalf, clearHalf, high - 0.16f, high + 0.08f, 0.13f);
            if (!m.Far || s % 2 == 0) EnglishBattlement(m, f, -clearHalf, clearHalf, high, 0.4f, wall, tint, dressed, 0.55f, 0.65f, false);
            if (s != 0) continue;
            for (int k = -1; k <= 1 && !m.Far; k += 2)
            {
                // The arms of the founder and of the king on either side of the oriel's foot.
                if (m.Near) MonumentShield(m, f, k * (pass / 2 + 0.05f), first - 1.15f, 0.74f, 0.92f, 0.10f, k > 0 ? t.Paint : t.Second, k > 0 ? t.Second : t.Paint, (arms + k + 3) % 3);
                // The leaves of the gate stand open against the sides of the passage.
                if (m.Near) m.Block(KitMaterial.Planks, t.Oak, k * (pass / 2 - 0.09f), 0.05f, d - 1.0f - pass * 0.25f, 0.10f, arch - pass * 0.8f + 0.2f, pass * 0.5f, Sides.None);
            }
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Anchor("torch", f.At(k * (pass / 2 + 0.75f), 2.9f, 0.38f), f.Out);
                if (m.Near) m.Beam(KitMaterial.Iron, White, f.At(k * (pass / 2 + 0.75f), 2.35f, -0.02f), f.At(k * (pass / 2 + 0.75f), 2.85f, 0.38f), 0.07f, 0.07f);
            }
            m.Anchor("door", f.At(0, 0, 0.02f), f.Out);
        }
        float lid = high + (m.Far ? 0 : 0.12f), rim = m.Far ? 0 : 0.05f;
        m.Quad(KitMaterial.Slate, t.Lead, new(-w + rim, lid, d - rim), new(w - rim, lid, d - rim), new(w - rim, lid, -d + rim), new(-w + rim, lid, -d + rim));
        foreach (int cx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int cz in (ReadOnlySpan<int>)[-1, 1])
                EnglishTurret(m, cx * w, cz * d, r, high + 1.9f, wall, tint, t, cap, cz > 0 ? [first, high] : [high]);
    }

    /// <summary>What lies in the court: grass with gravelled paths across it, or cobbles.</summary>
    private static void EnglishCourt(Mason m, float x0, float x1, float z0, float z1, bool grass, float way, in EnglishMasonry t)
    {
        // It is level ground, so the damp that darkens the foot of a wall would make all of it dark.
        m.Damp = false;
        void Floor(KitMaterial material, uint shade, float a, float b, float c, float d, float y) => m.Quad(material, shade, new(a, y, d), new(b, y, d), new(b, y, c), new(a, y, c));
        Floor(KitMaterial.Cobble, grass ? Rgb(0.92f, 0.86f, 0.74f) : Rgb(0.80f, 0.78f, 0.74f), x0, x1, z0, z1, 0.05f);
        if (grass)
        {
            uint lawn = Rgb(0.40f, 0.55f, 0.27f);
            const float path = 1.0f, rim = 1.5f;
            float cz = (z0 + z1) / 2;
            if (m.Far) Floor(KitMaterial.Straw, lawn, x0 + rim, x1 - rim, z0 + rim, z1 - rim, 0.20f);
            else
                foreach (int a in (ReadOnlySpan<int>)[0, 1])
                    foreach (int b in (ReadOnlySpan<int>)[0, 1])
                        Floor(KitMaterial.Straw, (a + b) % 2 == 0 ? lawn : Times(lawn, 0.94f), a == 0 ? x0 + rim : way + path, a == 0 ? way - path : x1 - rim, b == 0 ? z0 + rim : cz + path, b == 0 ? cz - path : z1 - rim, 0.09f);
        }
        m.Damp = true;
    }

    // ---- College ----------------------------------------------------------------------------------

    /// <summary>
    /// A house of scholars round a lawn, after Oxford and Cambridge: rooms on two floors, a gate tower on the street, and across
    /// the court the chapel and the hall under one long roof.
    /// </summary>
    private static KitMesh EnglishCollege(int seed, int lod)
    {
        var rng = new Rng(seed * 3 + 1409);
        var m = new Mason("college", seed, lod);
        // Stone, but brick by the river Cam.
        EnglishMasonry t = EnglishMasonryOf(rng, seed % 4 == 1);
        // 0 a square tower over the gate, 1 a gate with four turrets, 2 a lower gate and a bell tower on the corner, as at Magdalen.
        int kind = seed % 3, side = (seed / 3 + seed) % 2 == 0 ? -1 : 1;
        const float hx = 18.2f, front = 16.7f, back = -17.1f, deep = 6.6f, wing = 6.4f, hall = 8.8f;
        float eaves = Draw(rng, 6.2f, 6.7f), rise = Draw(rng, 3.2f, 3.6f), high = Draw(rng, 9.6f, 10.4f), pitch = Draw(rng, 4.6f, 5.4f), storey = 3.3f;
        float court = front - deep, inner = hx - wing, foot = back + hall;
        float gz = front - deep / 2 + 0.1f, gate = kind == 0 ? 3.7f : 3.5f, tx = kind == 2 ? 0 : new[] { -3.4f, 0, 0, 2.8f }[rng.NextInt(4)];
        float corner = 3.45f, cornerX = -side * (hx - corner + 0.25f);

        // The front, left and right of the gate.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            bool towered = kind == 2 && s == -side;
            float x0 = s < 0 ? towered ? cornerX + corner : -hx : tx + gate, x1 = s < 0 ? tx - gate : towered ? cornerX - corner : hx, mid = (x0 + x1) / 2;
            int bays = Math.Max(2, (int)MathF.Round((x1 - x0) / 3.0f));
            // Towards the court only what the side wing leaves free.
            float a = s < 0 ? -inner : x0, b = s < 0 ? x1 : inner;
            int few = Math.Max(1, (int)MathF.Round((b - a) / 3.0f));
            EnglishRange(m, x0, x1, court, front, eaves, rise, true, side4 => side4 switch
            {
                0 => EnglishRooms(EnglishBays(-(x1 - x0) / 2, (x1 - x0) / 2, bays), 1.0f, storey + 0.85f, t, -1, true),
                2 => EnglishRooms(EnglishBays(mid - b, mid - a, few), 1.0f, storey + 0.85f, t, few / 2),
                _ => (side4 == 1) == (s > 0) && !towered ? [EnglishCasement(0, 1.0f, 1.5f, 1.4f, t.Dressed), EnglishCasement(0, storey + 0.85f, 1.9f, 1.9f, t.Dressed)] : null
            }, true, t, 0.3f, 0.3f, storey);
            if (!m.Far) EnglishCrest(m, Facade.Around(0, x0, x1, court, front), -(x1 - x0) / 2, (x1 - x0) / 2, eaves, t);
            if (!m.Far) EnglishCrest(m, Facade.Around(2, x0, x1, court, front), mid - b - (s > 0 ? 0.35f : 0), mid - a + (s < 0 ? 0.35f : 0), eaves, t, false, true);
            foreach (int k in (ReadOnlySpan<int>)[0, 1])
                if (!towered && x1 - x0 > 12 || k == 0) EnglishStack(m, x0 + (x1 - x0) * (k == 0 ? 0.33f : 0.74f), front - deep / 2 - 0.9f, eaves + rise * 0.5f, eaves + rise + 0.5f, eaves + rise + 2.4f, 2 + (seed + k) % 2, t.Wall, t.Tint, t.Dressed, 0, true);
        }

        // The wings with the scholars' rooms.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x0 = s < 0 ? -hx : inner, x1 = s < 0 ? -inner : hx, length = court - foot;
            EnglishRange(m, x0, x1, foot, court, eaves, rise, false, side4 => side4 % 2 == 0 ? null
                : EnglishRooms(EnglishBays(-length / 2, length / 2, 5), 1.0f, storey + 0.85f, t, (side4 == 1) == (s < 0) ? s < 0 ? 1 : 3 : -1, false), true, t, 0.25f, deep / 2 - 0.05f, storey);
            foreach (int q in (ReadOnlySpan<int>)[1, 3]) if (!m.Far) EnglishCrest(m, Facade.Around(q, x0, x1, foot, court), -length / 2, length / 2, eaves, t, false, true);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                // The hearths stand against the outer wall, and their stacks rise from the ground.
                EnglishStack(m, s * (hx + 0.11f), (foot + court) / 2 + k * length * 0.3f, 0, eaves + 1.6f, eaves + rise + 2.2f, 2, t.Wall, t.Tint, t.Dressed, QuarterTurn, k > 0);
        }

        EnglishCollegeHall(m, t, hx, back, foot, inner, high, pitch, side, seed);

        // The gate.
        float tall = kind == 2 ? Draw(rng, 11.5f, 12.5f) : Draw(rng, 16.5f, 19.5f);
        using (m.At(tx, 0, gz))
        {
            if (kind == 0)
            {
                var way = new Opening(0, 0, 3.5f, 4.7f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.45f, Depth = 2 * gate };
                EnglishTower(m, gate, tall, 0.5f, [5.6f, tall - Math.Min(gate * 1.25f, 5.4f) - 1.45f], s => s switch
                {
                    0 => [way, EnglishLight(0, 6.6f, 2.4f, 3.7f, t.Dressed)],
                    2 => [way with { Depth = 0 }, EnglishLight(0, 6.6f, 2.0f, 3.4f, t.Dressed)],
                    _ => []
                }, 0, t, t.Wall, t.Tint, 0, 0, false);
                Facade f = Facade.Around(0, -gate, gate, -gate, gate);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    m.Anchor("torch", f.At(k * 2.3f, 2.9f, 0.38f), f.Out);
                    if (!m.Near) continue;
                    m.Beam(KitMaterial.Iron, White, f.At(k * 2.3f, 2.35f, -0.02f), f.At(k * 2.3f, 2.85f, 0.38f), 0.07f, 0.07f);
                    MonumentShield(m, f, k * 1.95f, 4.25f, 0.74f, 0.92f, 0.10f, k > 0 ? t.Paint : t.Second, k > 0 ? t.Second : t.Paint, seed % 3);
                    m.Block(KitMaterial.Planks, t.Oak, k * 1.66f, 0.05f, gate - 1.9f, 0.10f, 2.1f, 1.7f, Sides.None);
                    // The founder and the saint of the house, either side of the window.
                    m.Taper(KitMaterial.Ashlar, t.Dressed, k * 2.15f, 6.35f, gate + 0.22f, 0.26f, 0.12f, 0.66f, 0.56f, 0.45f, true, true);
                    Sculpt(m, MonumentPerson(k > 0 ? Likeness.Scholar : Likeness.King, PlanetGen.Core.Civilization.Culture.English, seed + k, 1), MonumentLimestone, new(tx + k * 2.15f, 6.78f, gz + gate + 0.26f), 0, 1.1f);
                }
                m.Anchor("door", f.At(0, 0, 0.02f), f.Out);
                Flagpole(m, 0, tall + 0.1f, 0, 5.5f, t.Oak);
            }
            else EnglishGatehouse(m, gate, gate, tall, kind == 1 ? 1.15f : 0.95f, kind == 1 ? seed % 2 : 2, 3.5f, 4.7f, kind == 1 ? [5.6f, 9.6f, 13.2f] : [5.6f], eaves + rise, t, seed);
            if (kind != 0) Flagpole(m, 0, tall + 0.1f, 0, 5.5f, t.Oak);
        }
        if (kind == 2)
            using (m.At(cornerX, 0, front - corner + 0.15f))
            {
                float up = Draw(rng, 24, 27), sill = up - Math.Min(corner * 1.25f, 5.4f) - 1.0f;
                EnglishTower(m, corner, up, 0.45f, [storey + 0.02f, 7.6f, sill - 0.45f], s => s == 0 || (s == 1) == (side < 0) && s != 2
                    ? [EnglishLight(0, 3.9f, 1.3f, 2.8f, t.Dressed), EnglishLight(0, 8.4f, 1.3f, 3.4f, t.Dressed)] : [EnglishLight(0, 9.2f, 0.9f, 2.4f, t.Dressed)], 0, t, t.Wall, t.Tint, 0);
            }

        // The lawn, and what stands where its paths cross.
        EnglishCourt(m, -inner, inner, foot, court, true, tx, t);
        m.Quad(KitMaterial.Cobble, Rgb(0.92f, 0.86f, 0.74f), new(tx - 1.7f, 0.04f, gz + gate), new(tx + 1.7f, 0.04f, gz + gate), new(tx + 1.7f, 0.04f, gz - gate), new(tx - 1.7f, 0.04f, gz - gate));
        using (m.At(tx, 0, (foot + court) / 2)) EnglishCentre(m, seed / 2 % 3, t, seed, new(tx, 0, (foot + court) / 2));
        m.Mesh.Footprint = new(18.9f, 17.9f);
        return m.Mesh;
    }

    /// <summary>Something for the middle of a court: a sundial on a pillar, a well house, or the founder.</summary>
    /// <param name="at">Where that is, for the figure, which does not follow the local frame.</param>
    private static void EnglishCentre(Mason m, int what, in EnglishMasonry t, int seed, Vector3 at)
    {
        if (m.Far)
        {
            m.Taper(KitMaterial.Ashlar, t.Dressed, 0, 0, 0, 1.4f, 1.4f, 0, 0, 3.8f, false);
            return;
        }
        float y = 0.6f;
        if (m.Near) MonumentSteps(m, KitMaterial.Ashlar, t.Dressed, 8, 1.9f, 3, 0.2f, 0.4f);
        else m.Taper(KitMaterial.Ashlar, t.Dressed, 0, 0, 0, 3.4f, 3.4f, 2.0f, 2.0f, y);
        if (what == 0)
        {
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, [new(0.42f, y), new(0.42f, y + 0.4f), new(0.22f, y + 0.6f), new(0.19f, y + 3.0f), new(0.36f, y + 3.2f), new(0.36f, y + 3.35f), new(0.02f, y + 3.35f)]);
            m.Block(KitMaterial.Plaster, Rgb(0.93f, 0.90f, 0.80f), 0, y + 3.34f, 0, 0.62f, 0.72f, 0.62f, Sides.None);
            m.Lathe(KitMaterial.Plaster, MonumentGilt.Tint, 0, 0, m.Pick(8, 6, 4), [new(0.02f, y + 4.04f), new(0.17f, y + 4.20f), new(0.17f, y + 4.32f), new(0.02f, y + 4.50f)]);
            for (int i = 0; i < 4 && m.Near; i++)
            {
                // A blue face with a gilt gnomon to every wind.
                Facade f = Facade.Around(i, -0.31f, 0.31f, -0.31f, 0.31f, y + 3.34f);
                m.Quad(KitMaterial.Plaster, Rgb(0.22f, 0.33f, 0.60f), f.At(-0.25f, 0.10f, 0.004f), f.At(0.25f, 0.10f, 0.004f), f.At(0.25f, 0.62f, 0.004f), f.At(-0.25f, 0.62f, 0.004f));
                m.Beam(KitMaterial.Plaster, MonumentGilt.Tint, f.At(0, 0.52f, -0.01f), f.At(0, 0.22f, 0.20f), 0.03f, 0.03f);
            }
            return;
        }
        if (what == 1)
        {
            // A conduit: the water comes by a leaden pipe from the hill, and runs from four spouts.
            MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Near
                ? [new(0.95f, y), new(0.95f, y + 0.35f), new(0.80f, y + 0.45f), new(0.80f, y + 1.9f), new(0.98f, y + 2.05f), new(0.98f, y + 2.2f), new(0.72f, y + 2.3f), new(0.05f, y + 4.6f)]
                : [new(0.88f, y), new(0.82f, y + 2.1f), new(0.95f, y + 2.2f), new(0.05f, y + 4.6f)]);
            for (int i = 0; i < 8 && m.Near; i += 2)
            {
                Facade f = MonumentSide(i, 8, 0.80f, y);
                EnglishBlank(m, f, 0, 0.6f, 0.36f, 1.1f, KitMaterial.Ashlar, Times(t.Dressed, 0.55f), t.Dressed, 0.05f);
            }
            using (m.At(0, y + 4.5f, 0)) MonumentCross(m, KitMaterial.Ashlar, t.Dressed, 0.9f, 0.12f, 0);
            return;
        }
        MonumentPrism(m, KitMaterial.Ashlar, t.Dressed, 8, m.Near ? [new(0.72f, y), new(0.72f, y + 0.25f), new(0.56f, y + 0.4f), new(0.56f, y + 1.5f), new(0.74f, y + 1.7f), new(0.74f, y + 1.85f), new(0.02f, y + 1.85f)] : [new(0.6f, y), new(0.56f, y + 1.6f), new(0.7f, y + 1.85f), new(0.02f, y + 1.85f)]);
        Sculpt(m, MonumentPerson(Likeness.Scholar, PlanetGen.Core.Civilization.Culture.English, seed, 1), MonumentBronze, at + new Vector3(0, y + 1.84f, 0), 0, 1.35f);
    }

    /// <summary>Chapel and hall end to end along the back of the court.</summary>
    /// <param name="side">On which side the chapel lies.</param>
    private static void EnglishCollegeHall(Mason m, in EnglishMasonry t, float hx, float back, float foot, float inner, float high, float pitch, int side, int seed)
    {
        EnglishMasonry u = t;
        // The windows of the chapel reach far down; those of the hall sit over the panelling, under them is the cellar.
        Opening chapel = EnglishLight(0, 2.4f, 2.3f, high - 3.3f, t.Dressed), hall = EnglishLight(0, 3.7f, 1.9f, high - 4.7f, t.Dressed);
        float[] court = EnglishBays(0, inner - 0.1f, 3), rear = EnglishBays(0, hx - 0.8f, 4);
        List<Opening> Long(bool front)
        {
            var all = new List<Opening>();
            // Looked at from behind, left and right change places.
            int turn = front ? 1 : -1;
            float[] bays = front ? court : rear;
            for (int i = 0; i < bays.Length; i++)
            {
                all.Add(chapel with { X = turn * side * bays[i], Landmark = front || i % 2 == 0 });
                if (!front || i < 2) all.Add(hall with { X = -turn * side * bays[i], Landmark = front || i % 2 == 1 });
            }
            if (front) all.Add(new Opening(-side * court[1], 0, 1.5f, 2.8f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = u.Dressed, Frame = 0.3f, Depth = 0.4f, Tint = u.Paint });
            return all;
        }
        Opening great = EnglishLight(0, 3.2f, 4.4f, high - 1.2f, t.Dressed);
        EnglishRange(m, -hx, hx, back, foot, high, pitch, true, s => s switch
        {
            0 => Long(true),
            2 => Long(false),
            _ => (s == 1) == (side > 0) ? [great] : [great with { Y = 5.2f, W = 3.2f, H = high - 3.0f, Uprights = 3 }]
        }, true, t, 0, 0, 0, true);
        foreach (int s in (ReadOnlySpan<int>)[0, 2])
        {
            Facade f = Facade.Around(s, -hx, hx, back, foot);
            EnglishCrest(m, f, -hx, hx, high, t, m.Far, s == 2);
            if (m.Far) continue;
            float[] bays = s == 0 ? court : rear;
            float half = (bays[1] - bays[0]) / 2;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                for (int i = 0; i < bays.Length + (s == 0 ? 0 : 1); i++)
                {
                    float x = k * (bays[0] - half + i * 2 * half);
                    if (i == 0 && k > 0) continue;
                    Buttress(m, f, x, high - 0.4f, 0.6f, s == 0 ? 0.7f : 0.55f, t.Wall, t.Tint, t.Dressed);
                    Vector3 p = f.At(x, 0, -0.16f);
                    if (m.Near || s == 0) EnglishPinnacle(m, t.Dressed, p.X, high - 0.1f, p.Z, 0.46f, 3.1f);
                }
        }
        // The high table has the light of a bay window.
        EnglishOriel(m, Facade.Around(0, -hx, hx, back, foot), -side * court[2], 3.4f, 1.45f, high - 5.2f, t, t.Paint);
        float ridge = high + pitch, mid = (back + foot) / 2;
        EnglishFleche(m, -side * hx * 0.5f, ridge, mid, 0.85f, 7.5f, t);
        EnglishStack(m, -side * hx * 0.22f, back + 0.2f, 0, high + 1.6f, ridge + 1.6f, 3, t.Wall, t.Tint, t.Dressed);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            // Stair turrets at the end of the chapel.
            if (k < 0 || !m.Far) EnglishTurret(m, side * (hx - 0.55f), k < 0 ? back + 0.55f : foot - 0.55f, 0.85f, high + 2.4f, t.Wall, t.Tint, t, 2, [high]);
    }
}
