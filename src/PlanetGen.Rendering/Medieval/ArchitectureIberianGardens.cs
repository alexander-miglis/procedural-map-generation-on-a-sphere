// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What stands in the squares and gardens of Iberian towns, and at the crossroads outside them.
public static partial class Architecture
{
    // ---- Garden kiosk -----------------------------------------------------------------------------

    /// <summary>
    /// A square of arches on slim columns under a band of stucco lace, open all round. The roof is the
    /// caller's.
    /// </summary>
    /// <param name="y">The floor it stands on.</param>
    /// <param name="lace">Height of the band over the arches.</param>
    /// <param name="eaves">How far below the top of the walls the roof reaches down; negative if it has none that hang over.</param>
    /// <param name="rich">Give the lace depth, for a kiosk that people stand before.</param>
    private static void IberianKiosk(Mason m, float x, float z, float half, float y, float spring, float top, float lace, int bays, float thick, in IberianOrder o, uint field, uint rib, uint oak, float eaves = -1, bool rich = true)
    {
        const float corner = 0.16f;
        if (m.Far)
        {
            // Only what the sky shows through: posts and what they carry.
            float w = 0.36f, at = half - w / 2;
            foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                    m.Block(o.Wall, o.Tint, x + a * at, y, z + b * at, w, spring + 0.3f - y, w, Sides.Bottom | Sides.Top);
            if (bays == 2) for (int s = 0; s < 4; s++) { Vector3 p = Facade.Around(s, x - at, x + at, z - at, z + at).At(0, 0); m.Block(KitMaterial.Plaster, o.Marble, p.X, y, p.Z, 0.2f, spring + 0.3f - y, 0.2f, Sides.Bottom | Sides.Top); }
            m.Box(o.Wall, o.Tint, new(x - half, spring + 0.3f, z - half), new(x + half, top + lace, z + half), Sides.Top);
            return;
        }
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            IberianArcade(m, f, -half + corner, half - corner, y, spring, top, m.Near ? bays : Math.Min(bays, 2), thick, o, corner, corner - thick, true);
            uint dim = Times(o.Tint, 0.88f);
            float up = top + lace;
            m.Quad(o.Wall, o.Tint, f.At(-half, top), f.At(half, top), f.At(half, up), f.At(-half, up));
            m.Quad(o.Wall, dim, f.At(half, top, -thick), f.At(-half, top, -thick), f.At(-half, up, -thick), f.At(half, up, -thick));
            float a = half - 0.12f;
            m.Quad(KitMaterial.Plaster, field, f.At(-a, top + 0.15f, 0.008f), f.At(a, top + 0.15f, 0.008f), f.At(a, up - 0.15f, 0.008f), f.At(-a, up - 0.15f, 0.008f));
            IberianNet(m, f, -a, a, top + 0.15f, up - 0.15f, m.Near && rich ? (int)(half * 4) : 5, 0.05f, KitMaterial.Plaster, rib, !m.Near || !rich);
            if (!rich) continue;
            if (m.Near) IberianFrame(m, f, -a, a, top + 0.15f, up - 0.15f, 0.08f, KitMaterial.Plaster, rib);
            if (eaves >= 0) IberianRafters(m, f, -half, half, up - eaves + 0.03f, 0.5f, oak, 0.5f);
        }
        float r = half - thick;
        m.Quad(KitMaterial.Planks, Times(oak, 0.9f), new(x - r, top + lace - 0.02f, z - r), new(x + r, top + lace - 0.02f, z - r), new(x + r, top + lace - 0.02f, z + r), new(x - r, top + lace - 0.02f, z + r));
    }

    /// <summary>A marble bowl on a stem, brim full.</summary>
    private static void IberianBowl(Mason m, float x, float z, float y, float r, float h, uint marble)
    {
        int sides = m.Pick(12, 8, 5);
        if (m.Far) m.Lathe(KitMaterial.Plaster, marble, x, z, sides, [new(r * 0.3f, y), new(r * 0.3f, y + h * 0.7f), new(r, y + h)]);
        else m.Lathe(KitMaterial.Plaster, marble, x, z, sides, [new(r * 0.42f, y), new(r * 0.42f, y + h * 0.12f), new(r * 0.16f, y + h * 0.2f), new(r * 0.2f, y + h * 0.66f), new(r * 0.75f, y + h * 0.78f), new(r, y + h), new(r * 0.86f, y + h), new(r * 0.8f, y + h * 0.9f)]);
        m.Lathe(KitMaterial.Glass, IberianWater, x, z, sides, [new(r * (m.Far ? 1 : 0.84f), y + h * (m.Far ? 1 : 0.94f)), new(0.03f, y + h * (m.Far ? 1.01f : 0.95f))]);
    }

    /// <summary>
    /// A kiosk in a garden, after those in the Court of the Lions, the temple in the cloister of
    /// Guadalupe and the domed summer houses of Seville. A bowl of water stands in it.
    /// </summary>
    private static KitMesh IberianPavilion(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian pavilion", seed, lod);
        int kind = (seed & 0x7fffffff) % 5;
        uint clay = IberianClay(rng), oak = Oak(rng), gold = IberianGold(rng), pale = Rgb(1, 0.95f, 0.84f), red = Rgb(0.80f, 0.42f, 0.30f);
        uint glaze = Choose(rng, [Rgb(0.26f, 0.48f, 0.42f), Rgb(0.28f, 0.46f, 0.62f)]), stucco = Choose(rng, [Rgb(1, 0.90f, 0.72f), Rgb(1, 0.84f, 0.64f), Rgb(1, 0.95f, 0.86f)]);
        const float half = 2.55f, floor = 0.36f;
        KitMaterial wall = kind == 2 ? KitMaterial.Brick : KitMaterial.Plaster;
        uint tint = kind == 2 ? Rgb(1, 0.92f, 0.82f) : stucco;
        IberianHead head = kind switch { 1 => IberianHead.Horseshoe, 2 => IberianHead.Keel, _ => IberianHead.Lobed };
        var o = new IberianOrder(head, wall, tint, pale, kind is 1 or 2 ? red : Mix(stucco, red, 0.35f)) { Band = 0.13f, Shaft = 0.07f, Lobes = kind == 4 ? 7 : 5, Steps = (1, 4), Marble = IberianMarble };

        // Two steps up, for sitting on. The floor is of tiles.
        m.Box(KitMaterial.Ashlar, Mix(gold, White, 0.6f), new(-3.6f, 0, -3.6f), new(3.6f, floor / 2, 3.6f));
        m.Box(KitMaterial.Ashlar, Mix(gold, White, 0.5f), new(-3.1f, floor / 2, -3.1f), new(3.1f, floor, 3.1f));
        if (!m.Far) m.Quad(KitMaterial.Brick, Rgb(1, 0.90f, 0.78f), new(-half + 0.3f, floor + 0.01f, half - 0.3f), new(half - 0.3f, floor + 0.01f, half - 0.3f), new(half - 0.3f, floor + 0.01f, -half + 0.3f), new(-half + 0.3f, floor + 0.01f, -half + 0.3f));

        float spring = floor + Draw(rng, 1.95f, 2.2f), top = spring + (kind == 1 ? 1.35f : 1.15f), lace = Draw(rng, 0.7f, 0.95f);
        int bays = kind == 4 ? 2 : 3;
        IberianKiosk(m, 0, 0, half, floor, spring, top, lace, bays, 0.3f, o, kind == 2 ? glaze : kind == 3 ? Rgb(0.40f, 0.58f, 0.70f) : Mix(stucco, red, 0.55f), kind == 2 ? tint : pale, oak, kind == 1 ? -1 : 0.62f * 0.6f * (kind == 4 ? 1.0f : 0.72f));
        float y = top + lace, peak;
        if (kind == 1)
        {
            IberianCornice(m, -half, half, -half, half, y, 0.2f, 0.2f, pale, KitMaterial.Plaster);
            IberianCrown(m, -half, half, -half, half, y + 0.2f, 0.24f, wall, tint, pale, 0.12f, 0.5f, 0.85f);
            IberianDome(m, 0, 0, half * 0.80f, y + 0.18f, 0.95f, wall, tint, KitMaterial.Plaster, Chance(rng, 0.5f) ? Rgb(1, 0.97f, 0.90f) : glaze, pale, 1.0f);
            peak = y + 1.1f + half * 0.8f;
        }
        else
        {
            float rise = half * (kind == 4 ? 1.0f : 0.72f);
            if (kind == 2 && !m.Far)
            {
                // A lantern of its own rises through the roof, under a glazed spire.
                float q = half * 0.42f, foot = y + rise * 0.45f, tall = 1.35f;
                IberianHip(m, -half, half, -half, half, y, rise, 0.6f, clay, 0.36f);
                m.Lathe(KitMaterial.Brick, tint, 0, 0, 8, [new(q, foot), new(q, y + rise + tall)], false, 0.5f);
                for (int k = 0; k < 8; k++)
                {
                    float a = MathF.Tau * k / 8;
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                    var f = new Facade(way * (q * MathF.Cos(MathF.PI / 8)), new(way.Z, 0, -way.X));
                    float w = q * 0.26f, low = y + rise + 0.1f, high = y + rise + tall - 0.18f;
                    m.Poly(KitMaterial.Plaster, IberianDark, [f.At(-w, low, 0.012f), f.At(w, low, 0.012f), f.At(w, high - w, 0.012f), f.At(0, high, 0.012f), f.At(-w, high - w, 0.012f)]);
                }
                float eaves = y + rise + tall;
                m.Lathe(KitMaterial.Slate, Mix(glaze, White, 0.35f), 0, 0, 8, [new(q * 0.9f, eaves - 0.03f), new(q + 0.22f, eaves - 0.03f), new(q + 0.22f, eaves + 0.05f), new(q * 0.5f, eaves + 1.0f), new(0.02f, eaves + 2.3f)], false, 0.5f);
                peak = eaves + 2.2f;
            }
            else
            {
                IberianHip(m, -half, half, -half, half, y, rise, 0.62f, clay, 0.34f);
                peak = y + rise;
            }
            if (m.Near) m.Lathe(KitMaterial.Plaster, IberianGilt, 0, 0, 6, [new(0.1f, peak - 0.05f), new(0.16f, peak + 0.2f), new(0.05f, peak + 0.4f), new(0.12f, peak + 0.6f), new(0.02f, peak + 1.0f)]);
        }
        if (kind != 4) IberianBowl(m, 0, 0, floor, 0.75f, 0.85f, IberianMarble);
        else if (!m.Far)
            // A bench round the inside instead.
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Plaster, pale, k * (half - 0.62f), floor, 0, 0.5f, 0.45f, 3.0f);
        m.Mesh.Footprint = new(3.6f, 3.6f);
        return m.Mesh;
    }

    // ---- Fountain ---------------------------------------------------------------------------------

    /// <summary>A body through rings one behind the other along z, for beasts cut in stone. The first ring is closed with a flat face.</summary>
    /// <param name="rings">Height of the middle, distance along z, half the width and half the height of each.</param>
    private static void IberianCarve(Mason m, KitMaterial material, uint tint, int sides, ReadOnlySpan<Vector4> rings)
    {
        var p = new Vector3[sides + 1, rings.Length];
        for (int i = 0; i <= sides; i++)
        {
            float t = MathF.Tau * (i % sides + 0.5f) / sides;
            for (int j = 0; j < rings.Length; j++) p[i, j] = new(MathF.Cos(t) * rings[j].Z, rings[j].X + MathF.Sin(t) * rings[j].W, rings[j].Y);
        }
        m.Sheet(material, tint, p, true, true);
        var rump = new Vector3[sides];
        for (int i = 0; i < sides; i++) rump[i] = p[sides - 1 - i, 0];
        m.Poly(material, tint, rump);
    }

    /// <summary>One of the stone lions that carry a basin on their backs, looking along local +z. As stiff as the real ones.</summary>
    private static void IberianLion(Mason m, float x, float z, float turn, float size, uint stone)
    {
        using var _ = m.At(x, 0.2f, z, turn);
        float s = size;
        uint spray = Rgb(0.86f, 0.95f, 1);
        if (m.Far)
        {
            m.Block(KitMaterial.Plaster, stone, 0, 0, -0.05f * s, 0.32f * s, 0.95f * s, 0.95f * s, Sides.Bottom | Sides.Back);
            return;
        }
        Vector4 R(float y, float along, float w, float h) => new(y * s, along * s, w * s, h * s);
        IberianCarve(m, KitMaterial.Plaster, stone, m.Pick(8, 5, 4), m.Near
            ? [R(0.62f, -0.58f, 0.13f, 0.16f),  R(0.62f, -0.32f, 0.18f, 0.20f), R(0.65f, -0.04f, 0.17f, 0.20f), R(0.74f, 0.10f, 0.23f, 0.28f), R(0.84f, 0.27f, 0.22f, 0.25f), R(0.84f, 0.32f, 0.13f, 0.15f), R(0.79f, 0.45f, 0.10f, 0.10f), R(0.79f, 0.47f, 0.02f, 0.02f)]
            : [R(0.62f, -0.55f, 0.16f, 0.19f), R(0.65f, -0.04f, 0.17f, 0.20f), R(0.82f, 0.22f, 0.22f, 0.26f), R(0.79f, 0.45f, 0.02f, 0.02f)]);
        if (m.Middle)
        {
            foreach (float at in (ReadOnlySpan<float>)[-0.4f, 0.1f]) m.Block(KitMaterial.Plaster, Times(stone, 0.92f), 0, 0, at * s, 0.32f * s, 0.55f * s, 0.13f * s, Sides.Bottom | Sides.Top);
            return;
        }
        foreach (int k in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Taper(KitMaterial.Plaster, stone, k * 0.12f * s, 0, 0.10f * s, 0.13f * s, 0.17f * s, 0.11f * s, 0.14f * s, 0.66f * s, false);
            m.Taper(KitMaterial.Plaster, stone, k * 0.12f * s, 0, -0.42f * s, 0.12f * s, 0.18f * s, 0.14f * s, 0.24f * s, 0.58f * s, false);
            // Paws and ears.
            m.Block(KitMaterial.Plaster, stone, k * 0.12f * s, 0, 0.21f * s, 0.12f * s, 0.08f * s, 0.10f * s, Sides.Bottom | Sides.Back);
            m.Taper(KitMaterial.Plaster, stone, k * 0.13f * s, 1.02f * s, 0.22f * s, 0.09f * s, 0.07f * s, 0.03f * s, 0.03f * s, 0.10f * s);
        }
        // The spout in the mouth, and the thread of water from it.
        m.Beam(KitMaterial.Iron, White, new(0, 0.77f * s, 0.44f * s), new(0, 0.77f * s, 0.54f * s), 0.045f, 0.045f);
        m.Both(KitMaterial.Cloth, spray, new(-0.02f, 0, 0.72f * s), new(0.02f, 0, 0.72f * s), new(0.02f, 0.76f * s, 0.54f * s), new(-0.02f, 0.76f * s, 0.54f * s));
    }

    /// <summary>
    /// Twelve lions with a marble basin on their backs, and channels that carry the water off to the four
    /// quarters, as in the court named after them. Some towns had to make do with eight, or with bowls.
    /// </summary>
    private static KitMesh IberianFountain(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian fountain", seed, lod);
        int kind = (seed & 0x7fffffff) % 5, lions = kind switch { 1 => 8, 3 => 0, _ => 12 };
        uint marble = Choose(rng, [IberianMarble, Rgb(1, 0.96f, 0.88f), Rgb(0.95f, 0.95f, 0.96f)]), gold = IberianGold(rng), paving = kind % 2 == 0 ? Mix(gold, White, 0.6f) : Rgb(1, 0.92f, 0.82f);
        uint glaze = Choose(rng, [Rgb(0.26f, 0.48f, 0.42f), Rgb(0.28f, 0.46f, 0.62f), Rgb(0.80f, 0.46f, 0.26f)]);
        const float edge = 4.95f, ditch = 0.24f, high = 0.14f;
        bool green = kind is 0 or 1 or 4;

        // ---- Four quarters of paving with the water running between them.
        m.Quad(KitMaterial.Glass, IberianWater, new(-edge, 0.07f, ditch), new(edge, 0.07f, ditch), new(edge, 0.07f, -ditch), new(-edge, 0.07f, -ditch));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Quad(KitMaterial.Glass, IberianWater, new(-ditch, 0.07f, s > 0 ? edge : -ditch), new(ditch, 0.07f, s > 0 ? edge : -ditch), new(ditch, 0.07f, s > 0 ? ditch : -edge), new(-ditch, 0.07f, s > 0 ? ditch : -edge));
        foreach (int a in (ReadOnlySpan<int>)[-1, 1])
            foreach (int b in (ReadOnlySpan<int>)[-1, 1])
            {
                float x0 = a < 0 ? -edge : ditch, x1 = a < 0 ? -ditch : edge, z0 = b < 0 ? -edge : ditch, z1 = b < 0 ? -ditch : edge;
                m.Box(KitMaterial.Ashlar, Mix(gold, White, 0.55f), new(x0, 0, z0), new(x1, high, z1));
                if (m.Far) continue;
                const float rim = 0.32f;
                m.Quad(KitMaterial.Brick, paving, new(x0 + rim, high + 0.008f, z1 - rim), new(x1 - rim, high + 0.008f, z1 - rim), new(x1 - rim, high + 0.008f, z0 + rim), new(x0 + rim, high + 0.008f, z0 + rim));
                if (!green) continue;
                // A clipped hedge round a rose bed or an orange tree in each quarter.
                float hx = a * 3.75f, hz = b * 3.75f, w = 0.85f, t = 0.24f;
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    IberianHedge(m, hx - w, hx + w, hz + k * w - (k > 0 ? t : 0), hz + k * w + (k > 0 ? 0 : t), high, 0.45f);
                    IberianHedge(m, hx + k * w - (k > 0 ? t : 0), hx + k * w + (k > 0 ? 0 : t), hz - w + t, hz + w - t, high, 0.42f);
                }
                m.Quad(KitMaterial.Earth, White, new(hx - w + t, high + 0.03f, hz + w - t), new(hx + w - t, high + 0.03f, hz + w - t), new(hx + w - t, high + 0.03f, hz - w + t), new(hx - w + t, high + 0.03f, hz - w + t));
                if (kind != 1 || m.Near) IberianTree(m, hx, hz, high, kind == 1 ? 1.3f : 2.5f);
            }

        // ---- A round of marble in the middle, with a gutter the lions spit into.
        int sides = m.Pick(24, 12, 8);
        m.Lathe(KitMaterial.Plaster, marble, 0, 0, sides, m.Far ? [new(2.45f, 0), new(2.45f, 0.2f), new(0.05f, 0.2f)] : [new(2.45f, 0), new(2.45f, 0.24f), new(2.33f, 0.24f), new(2.33f, 0.16f)]);
        if (!m.Far)
        {
            m.Lathe(KitMaterial.Glass, IberianWater, 0, 0, sides, [new(2.33f, 0.17f), new(1.93f, 0.17f)]);
            m.Lathe(KitMaterial.Plaster, marble, 0, 0, sides, [new(1.93f, 0.15f), new(1.93f, 0.2f), new(0.05f, 0.2f)]);
        }

        if (lions > 0)
        {
            float size = lions == 12 ? 0.92f : 1.12f, stand = lions == 12 ? 1.18f : 1.12f, seat = 0.2f + 0.80f * size, r = 1.36f;
            for (int i = 0; i < lions; i++)
            {
                float a = MathF.Tau * (i + 0.5f) / lions;
                IberianLion(m, MathF.Sin(a) * stand, MathF.Cos(a) * stand, a, size, Times(marble, i % 3 == 0 ? 0.96f : 0.92f));
            }
            // The basin has as many sides as there are lions, each with a line of verse for them.
            m.Lathe(KitMaterial.Plaster, Times(marble, 0.9f), 0, 0, m.Pick(8, 6, 4), [new(0.42f, 0.2f), new(0.34f, seat + 0.05f)]);
            m.Lathe(KitMaterial.Plaster, marble, 0, 0, m.Far ? 8 : lions, m.Far
                ? [new(0.4f, seat), new(r, seat + 0.2f), new(r, seat + 0.6f)]
                : [new(0.3f, seat), new(0.95f, seat + 0.06f), new(r, seat + 0.26f), new(r + 0.05f, seat + 0.28f), new(r + 0.05f, seat + 0.60f), new(r - 0.13f, seat + 0.60f), new(r - 0.18f, seat + 0.40f)], false);
            m.Lathe(KitMaterial.Glass, IberianWater, 0, 0, m.Far ? 8 : lions, [new(m.Far ? r : r - 0.15f, seat + (m.Far ? 0.6f : 0.52f)), new(0.03f, seat + (m.Far ? 0.61f : 0.53f))], false);
            if (m.Near)
                for (int i = 0; i < lions; i++)
                {
                    float a = MathF.Tau * (i + 0.5f) / lions, w = (r + 0.05f) * MathF.Sin(MathF.PI / lions) - 0.05f;
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                    var f = new Facade(way * ((r + 0.05f) * MathF.Cos(MathF.PI / lions)), new(way.Z, 0, -way.X));
                    m.Quad(KitMaterial.Plaster, glaze, f.At(-w, seat + 0.36f, 0.006f), f.At(w, seat + 0.36f, 0.006f), f.At(w, seat + 0.52f, 0.006f), f.At(-w, seat + 0.52f, 0.006f));
                }
            if (kind is 2 or 4) IberianBowl(m, 0, 0, seat + 0.45f, 0.62f, 0.95f, marble);
            else if (m.Near)
            {
                m.Lathe(KitMaterial.Plaster, marble, 0, 0, 6, [new(0.09f, seat + 0.45f), new(0.06f, seat + 0.8f), new(0.11f, seat + 0.9f), new(0.02f, seat + 0.95f)]);
                Jet(seat + 0.9f, 0.55f);
            }
        }
        else
        {
            // Two squares turned against each other make the star of the basin; two bowls stand in it.
            const float w = 1.34f, top = 0.78f;
            Vector3 Star(int i, float scale, float y)
            {
                float a = MathF.PI / 8 * i, r = scale * (i % 2 == 0 ? w * MathF.Sqrt(2) : w / MathF.Cos(MathF.PI / 8));
                return new(MathF.Sin(a) * r, y, MathF.Cos(a) * r);
            }
            for (int i = 0; i < 16; i++)
            {
                Vector3 a = Star(i, 1, 0.2f), b = Star(i + 1, 1, 0.2f), up = Vector3.UnitY * (top - 0.2f), n = Vector3.Normalize(Vector3.Cross(b - a, up)) * 0.006f;
                m.Quad(KitMaterial.Plaster, marble, a, b, b + up, a + up);
                m.Quad(KitMaterial.Plaster, marble, a + up, b + up, Star(i + 1, 0.86f, top), Star(i, 0.86f, top));
                m.Poly(KitMaterial.Glass, IberianWater, [Star(i, 0.86f, top), Star(i + 1, 0.86f, top), new(0, top, 0)]);
                if (m.Far) continue;
                Vector3 c = Vector3.Lerp(a, b, 0.12f) + n, d = Vector3.Lerp(a, b, 0.88f) + n;
                m.Quad(KitMaterial.Plaster, glaze, c + up * 0.2f, d + up * 0.2f, d + up * 0.75f, c + up * 0.75f);
            }
            IberianBowl(m, 0, 0, 0.7f, 1.05f, 1.15f, marble);
            IberianBowl(m, 0, 0, 1.78f, 0.55f, 0.85f, marble);
            if (m.Near) Jet(2.55f, 0.5f);
        }
        void Jet(float y, float h)
        {
            // Water thrown up and falling back: two crossed ribbons.
            for (int k = 0; k < 2; k++)
            {
                using var _ = m.At(0, 0, 0, k * QuarterTurn + 0.3f);
                m.Both(KitMaterial.Cloth, Rgb(0.86f, 0.95f, 1), new(-0.015f, y, 0), new(0.015f, y, 0), new(0.035f, y + h, 0), new(-0.035f, y + h, 0));
            }
        }
        m.Mesh.Footprint = new(edge, edge);
        return m.Mesh;
    }

    // ---- Wayside cross ----------------------------------------------------------------------------

    /// <summary>
    /// A cross of stone at a crossroads: Galician, on a tall shaft with the Crucified on one side and his
    /// mother on the other; or Valencian, under a little roof on four pillars.
    /// </summary>
    private static KitMesh IberianWaysideCross(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian wayside cross", seed, lod);
        int kind = (seed & 0x7fffffff) % 4;
        uint granite = Choose(rng, [Rgb(0.92f, 0.92f, 0.90f), Rgb(0.86f, 0.85f, 0.80f), Mix(IberianGold(rng), White, 0.4f)]), carved = Mix(granite, White, 0.4f), clay = IberianClay(rng), oak = Oak(rng);
        bool roofed = kind == 2, eight = kind is 1 or 3;
        int steps = roofed ? 2 : 3 + rng.NextInt(2);
        float wide = roofed ? 3.7f : 3.4f, y = 0;

        // ---- Steps to sit or kneel on.
        int seen = m.Far ? 1 : steps;
        for (int i = 0; i < seen; i++)
        {
            float w = wide - i * (roofed ? 0.8f : 0.62f), h = m.Far ? 0.27f * steps : 0.27f;
            if (m.Far) w = wide - 0.3f;
            if (eight) m.Lathe(KitMaterial.Ashlar, i % 2 == 0 ? granite : Times(granite, 0.94f), 0, 0, 8, [new(w * 0.54f, y), new(w * 0.54f, y + h), new(i == seen - 1 ? 0.05f : w * 0.54f - 0.45f, y + h)], false, 0.5f);
            else m.Box(KitMaterial.Ashlar, i % 2 == 0 ? granite : Times(granite, 0.94f), new(-w / 2, y, -w / 2), new(w / 2, y + h, w / 2));
            y += h;
        }

        // ---- The shaft on its block.
        float block = roofed ? 0.55f : Draw(rng, 0.7f, 1.0f), tall = roofed ? 0.95f : Draw(rng, 2.7f, 3.4f), size = roofed ? 1.15f : Draw(rng, 1.25f, 1.5f);
        if (m.Far) m.Block(KitMaterial.Ashlar, granite, 0, y, 0, 0.7f, block, 0.7f);
        else
        {
            m.Block(KitMaterial.Ashlar, granite, 0, y, 0, 0.78f, block * 0.8f, 0.78f, Sides.Bottom | Sides.Top);
            m.Taper(KitMaterial.Ashlar, carved, 0, y + block * 0.8f, 0, 0.78f, 0.78f, 0.42f, 0.42f, block * 0.2f);
        }
        y += block;
        if (kind == 1 && !m.Far)
        {
            // A stone table before it, for coffins and for loaves.
            m.Block(KitMaterial.Ashlar, carved, 0, y - 0.25f, 0.62f, 1.1f, 0.12f, 0.6f, Sides.None);
            m.Block(KitMaterial.Ashlar, granite, 0, y - block, 0.62f, 0.4f, block - 0.25f, 0.34f, Sides.Bottom | Sides.Top);
        }
        m.Lathe(KitMaterial.Ashlar, granite, 0, 0, m.Pick(8, 6, 4), [new(0.17f, y), new(0.13f, y + tall)], false, 0.5f);
        if (m.Near && kind != 2) m.Lathe(KitMaterial.Ashlar, carved, 0, 0, 8, [new(0.15f, y + tall * 0.5f), new(0.2f, y + tall * 0.51f), new(0.2f, y + tall * 0.535f), new(0.14f, y + tall * 0.545f)], false, 0.5f);
        y += tall;

        // ---- The capital, crowded with small figures.
        float cap = kind == 3 ? 0.62f : 0.34f, spread = kind == 3 ? 0.30f : 0.26f;
        if (m.Far) m.Block(KitMaterial.Ashlar, carved, 0, y, 0, 0.5f, cap, 0.5f, Sides.None);
        else
        {
            m.Lathe(KitMaterial.Ashlar, carved, 0, 0, 8, kind == 3
                ? [new(0.14f, y - 0.02f), new(spread, y + 0.1f), new(spread, y + cap - 0.1f), new(spread * 1.2f, y + cap - 0.04f), new(spread * 1.2f, y + cap), new(0.03f, y + cap + 0.01f)]
                : [new(0.14f, y - 0.02f), new(spread, y + cap * 0.72f), new(spread * 1.15f, y + cap * 0.74f), new(spread * 1.15f, y + cap), new(0.03f, y + cap + 0.01f)], false, 0.5f);
            if (m.Near)
                for (int k = 0; k < 8; k += kind == 3 ? 1 : 2)
                {
                    float a = MathF.Tau * k / 8, r = kind == 3 ? spread * 0.93f : spread * 0.86f;
                    using var _ = m.At(MathF.Sin(a) * r, y + (kind == 3 ? 0.12f : 0.02f), MathF.Cos(a) * r, a);
                    m.Taper(KitMaterial.Ashlar, granite, 0, 0, 0, 0.11f, 0.08f, 0.08f, 0.08f, cap * 0.5f, false, true);
                    m.Taper(KitMaterial.Ashlar, carved, 0, cap * 0.5f, 0, 0.07f, 0.09f, 0.05f, 0.06f, 0.09f);
                }
        }
        y += cap;

        // ---- The cross and those on it.
        float arm = size * 0.36f, at = y + size * 0.64f, thick = size * 0.13f;
        m.Block(KitMaterial.Ashlar, carved, 0, y - 0.02f, 0, thick, size + 0.02f, thick, Sides.Bottom);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Box(KitMaterial.Ashlar, carved, new(s < 0 ? -arm : thick / 2, at - thick / 2, -thick * 0.48f), new(s < 0 ? -thick / 2 : arm, at + thick / 2, thick * 0.48f), s < 0 ? Sides.Right : Sides.Left);
        if (kind == 3 && m.Near)
            // Knots at the ends of the arms, as goldsmiths give them.
            foreach (Vector3 end in (ReadOnlySpan<Vector3>)[new(-arm, at, 0), new(arm, at, 0), new(0, y + size, 0)])
                m.Block(KitMaterial.Ashlar, granite, end.X, end.Y - thick * 0.8f, 0, thick * 1.6f, thick * 1.6f, thick * 1.3f, Sides.None);
        if (m.Near)
        {
            float z = thick / 2;
            // He hangs towards the road.
            m.Taper(KitMaterial.Ashlar, granite, 0, y + size * 0.16f, z + 0.035f, 0.08f, 0.07f, 0.13f, 0.09f, size * 0.30f, true, true);
            m.Taper(KitMaterial.Ashlar, granite, 0, y + size * 0.46f, z + 0.035f, 0.12f, 0.08f, 0.17f, 0.09f, size * 0.17f, true, true);
            m.Taper(KitMaterial.Ashlar, granite, 0.015f, y + size * 0.645f, z + 0.045f, 0.075f, 0.08f, 0.06f, 0.07f, size * 0.10f, true, true);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Ashlar, granite, new(s * 0.06f, y + size * 0.60f, z + 0.035f), new(s * arm * 0.92f, at + 0.02f, z + 0.03f), 0.05f, 0.05f);
            if (kind != 3)
            {
                // She stands on the other side.
                m.Taper(KitMaterial.Ashlar, granite, 0, y + size * 0.12f, -z - 0.04f, 0.19f, 0.10f, 0.12f, 0.08f, size * 0.40f, true, true);
                m.Taper(KitMaterial.Ashlar, granite, 0, y + size * 0.52f, -z - 0.045f, 0.09f, 0.08f, 0.06f, 0.06f, size * 0.12f, true, true);
            }
        }

        if (roofed)
        {
            // Four pillars and a tiled hood keep the rain off the carving.
            const float half = 1.6f, pier = 0.32f;
            float foot = 0.27f, top = y + size + 0.35f;
            var o = new IberianOrder(IberianHead.Round, KitMaterial.Ashlar, granite, carved, carved) { Band = 0.16f, Shaft = 0, Steps = (1, 4) };
            if (m.Far)
            {
                foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                        m.Block(KitMaterial.Ashlar, granite, a * (half - pier / 2), foot, b * (half - pier / 2), pier, top - 0.9f - foot, pier, Sides.Bottom | Sides.Top);
                m.Box(KitMaterial.Ashlar, granite, new(-half, top - 0.9f, -half), new(half, top, half), Sides.Top);
            }
            else
                for (int s = 0; s < 4; s++)
                    IberianArcade(m, Facade.Around(s, -half, half, -half, half), -half + pier * 0.7f, half - pier * 0.7f, foot, top - 1.6f, top, 1, pier, o, pier * 0.7f, 0, true);
            float r = half - pier;
            if (!m.Far) m.Quad(KitMaterial.Planks, oak, new(-r, top - 0.02f, -r), new(r, top - 0.02f, -r), new(r, top - 0.02f, r), new(-r, top - 0.02f, r));
            IberianHip(m, -half, half, -half, half, top, 1.0f, 0.3f, clay, 0.46f);
        }
        m.Mesh.Footprint = new(1.95f, 1.95f);
        return m.Mesh;
    }
}
