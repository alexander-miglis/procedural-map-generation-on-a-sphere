// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a working building is put together from: a range, a lean-to, a louvre, an oven, a hoist, slats for drying behind.
public static partial class Architecture
{
    /// <summary>One range of a larger building: its walls, its frame and its roof.</summary>
    private static EnglishHouse EnglishRange(Mason m, EnglishLook k, EnglishStorey[] storeys, float x0, float x1, float z0, float z1, EnglishTop top, float pitch, Func<int, int, float, float, List<Opening>> holes,
                                             bool free = true, float footing = 0, float lean = 0.7f)
    {
        var house = new EnglishHouse
        {
            X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Storeys = storeys, Top = top, Cover = k.Cover, CoverTint = k.CoverTint, Oak = k.Oak, Dressed = k.Dressed, Pitch = pitch, Holes = holes, Free = free, Base = footing, Lean = lean,
            Sag = k.Wealth == 2 ? 0 : k.Wealth == 1 ? 0.06f : 0.12f, Verge = k.Framed ? 0.28f : 0.14f, Brackets = 5
        };
        house.Raise(m);
        return house;
    }

    /// <summary>
    /// A lean-to against a wall: closed, or open in front between posts.
    /// </summary>
    /// <param name="a">Where along the wall it begins; it ends at <paramref name="b"/>.</param>
    /// <param name="high">Height of its outer wall, and <paramref name="up"/> where its roof meets the building.</param>
    /// <param name="front">What is in its outer wall; null if there is none.</param>
    /// <param name="ends">Which of its ends are walled: 1 the left one, 2 the right one.</param>
    /// <param name="tight">Whether its roof has to stay within its ends.</param>
    private static void EnglishLeanTo(Mason m, in Facade f, float a, float b, float reach, float high, float up, KitMaterial wall, uint tint, KitMaterial cover, uint coverTint, uint oak,
                                      List<Opening>? front, int ends = 3, List<Opening>? left = null, List<Opening>? right = null, int posts = 4, bool tight = false)
    {
        using var _ = m.Within(MonumentFrameOf(f, 0, 0));
        float slope = (up - high) / reach, wide = b - a, over = m.Far || tight ? 0 : 0.16f, eave = m.Far ? 0.02f : 0.28f, t = m.Far ? 0 : 0.09f;
        void Side(Facade g, float w, ReadOnlySpan<Vector2> shape, List<Opening> holes, bool eaves)
        {
            if (m.Far) EnglishFar(m, g, holes);
            m.Wall(g, shape, m.Far ? [] : holes, wall, tint, eaves);
        }
        if (front != null) Side(new Facade(new((a + b) / 2, 0, reach), Vector3.UnitX), wide, [new(-wide / 2, 0), new(wide / 2, 0), new(wide / 2, high), new(-wide / 2, high)], front, true);
        if ((ends & 2) != 0) Side(Facade.Around(1, a, b, 0, reach), reach, [new(-reach / 2, 0), new(reach / 2, 0), new(reach / 2, up), new(-reach / 2, high)], right ?? [], false);
        if ((ends & 1) != 0) Side(Facade.Around(3, a, b, 0, reach), reach, [new(-reach / 2, 0), new(reach / 2, 0), new(reach / 2, high), new(-reach / 2, up)], left ?? [], false);
        Vector3 P(float x, float z, float lift) => new(x, high + (reach - z) * slope + lift, z);
        float x0 = a - over, x1 = b + over, z1 = reach + eave;
        Vector3 grain = new(0, slope, -1);
        m.Quad(cover, coverTint, P(x0, z1, t), P(x1, z1, t), P(x1, 0, t), P(x0, 0, t), grain);
        if (m.Far)
        {
            if (front == null) m.Quad(KitMaterial.Planks, Times(oak, 0.7f), P(x0, 0, 0), P(x1, 0, 0), P(x1, z1, 0), P(x0, z1, 0), grain);
            return;
        }
        m.Quad(KitMaterial.Planks, Times(oak, 0.7f), P(x0, 0, -0.012f), P(x1, 0, -0.012f), P(x1, z1, -0.012f), P(x0, z1, -0.012f), grain);
        m.Quad(KitMaterial.Timber, oak, P(x0, z1, -0.012f), P(x1, z1, -0.012f), P(x1, z1, t), P(x0, z1, t), Vector3.UnitX);
        m.Quad(KitMaterial.Timber, oak, P(x1, z1, -0.012f), P(x1, 0, -0.012f), P(x1, 0, t), P(x1, z1, t), grain);
        m.Quad(KitMaterial.Timber, oak, P(x0, 0, -0.012f), P(x0, z1, -0.012f), P(x0, z1, t), P(x0, 0, t), grain);
        // It may be wider than what it leans on.
        m.Quad(KitMaterial.Timber, oak, P(x1, 0, -0.012f), P(x0, 0, -0.012f), P(x0, 0, t), P(x1, 0, t), Vector3.UnitX);
        if (front != null) return;
        float beam = high - 0.02f, z = reach - 0.12f;
        m.Box(KitMaterial.Timber, oak, new(a + 0.02f, beam - 0.2f, z - 0.09f), new(b - 0.02f, beam, z + 0.09f), Sides.None, Vector3.UnitX);
        for (int i = 0; i < posts; i++)
        {
            float x = a + 0.12f + (wide - 0.24f) * i / Math.Max(1, posts - 1);
            m.Block(KitMaterial.Timber, oak, x, 0, z, 0.18f, beam - 0.2f, 0.18f, Sides.Bottom | Sides.Top, Vector3.UnitY);
            if (!m.Near) continue;
            m.Block(KitMaterial.Ashlar, Rgb(0.8f, 0.78f, 0.74f), x, 0, z, 0.3f, 0.16f, 0.3f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                if (!(s < 0 && i == 0 || s > 0 && i == posts - 1)) m.Beam(KitMaterial.Timber, oak, new(x + s * 0.05f, beam - 0.8f, z), new(x + s * Math.Min(0.62f, wide / posts * 0.4f), beam - 0.13f, z), 0.1f, 0.12f, false);
        }
    }

    /// <summary>A little house of slats astride a ridge, to let out steam or the reek of malt.</summary>
    /// <param name="y">Height of the ridge.</param>
    /// <param name="smokes">Whether anything comes out of it to be seen.</param>
    private static void EnglishLouvre(Mason m, float x, float y, float z, float w, float d, float high, EnglishLook k, bool smokes, float turn = 0)
    {
        using var _ = m.At(x, y, z, turn);
        float drop = w * 0.75f, top = high, rise = w * 0.75f, inset = m.Far ? 0 : 0.12f;
        m.Box(m.Far ? KitMaterial.Planks : KitMaterial.Iron, m.Far ? Times(k.Oak, 0.7f) : Rgb(0.28f, 0.25f, 0.23f), new(-w / 2 + inset, m.Far ? -drop : 0, -d / 2 + inset), new(w / 2 - inset, top, d / 2 - inset), Sides.Bottom | Sides.Top);
        if (!m.Far)
        {
            m.Box(KitMaterial.Planks, k.Oak, new(-w / 2, -drop, -d / 2), new(w / 2, 0.12f, d / 2), Sides.Bottom, Vector3.UnitX);
            for (int e = 0; e < 4; e++)
            {
                Facade f = Facade.Around(e, -w / 2, w / 2, -d / 2, d / 2, 0.1f);
                EnglishSlats(m, f, -(e % 2 == 0 ? w : d) / 2 + 0.114f, (e % 2 == 0 ? w : d) / 2 - 0.114f, 0, top - 0.12f, k.Oak, m.Pick(3, 2, 0), -0.112f);
            }
            if (m.Near) foreach (int a in (ReadOnlySpan<int>)[-1, 1]) foreach (int b in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, k.Oak, a * (w / 2 - 0.045f), 0.1f, b * (d / 2 - 0.045f), 0.11f, top - 0.1f, 0.11f, Sides.Bottom | Sides.Top, Vector3.UnitY);
        }
        m.Hip(k.Cover, k.CoverTint, w, d, top, rise, m.Far ? 0.02f : 0.18f, m.Far ? 0.02f : 0.08f);
        if (m.Near) m.Lathe(KitMaterial.Plaster, k.Gilt, 0, 0, 4, [new(0.04f, top + rise), new(0.1f, top + rise + 0.3f), new(0.01f, top + rise + 0.75f)]);
        if (smokes) m.Anchor("chimney", new(0, top + rise * 0.6f, 0), Vector3.UnitY);
    }

    /// <summary>Boards set aslant in a frame, so that the wind gets in and the rain does not.</summary>
    /// <param name="deep">How far behind the facade their upper edges are, as a negative number.</param>
    private static void EnglishSlats(Mason m, in Facade f, float x0, float x1, float y0, float y1, uint oak, int count, float deep = 0.012f)
    {
        for (int i = 0; i < count; i++)
        {
            float step = (y1 - y0) / count, a = y0 + step * i + 0.02f, b = a + step * 0.62f, o = deep + (m.Near ? 0.1f : 0.007f);
            uint tint = Times(oak, 0.92f + 0.04f * (i % 3));
            m.Quad(KitMaterial.Planks, tint, f.At(x0, a, o), f.At(x1, a, o), f.At(x1, b, deep + 0.005f), f.At(x0, b, deep + 0.005f), f.Right);
            if (m.Near) m.Quad(KitMaterial.Planks, Times(tint, 0.6f), f.At(x0, a, deep + 0.005f), f.At(x1, a, deep + 0.005f), f.At(x1, a, o), f.At(x0, a, o), f.Right);
        }
    }

    /// <summary>A stretch of wall that is all slats, dark behind them, in a frame of oak.</summary>
    private static void EnglishLoft(Mason m, in Facade f, float x0, float x1, float y0, float y1, uint oak, int bays)
    {
        if (m.Far) { m.Quad(KitMaterial.Planks, Times(oak, 0.5f), f.At(x0, y0, 0.018f), f.At(x1, y0, 0.018f), f.At(x1, y1, 0.018f), f.At(x0, y1, 0.018f)); return; }
        m.Quad(KitMaterial.Iron, Rgb(0.26f, 0.24f, 0.22f), f.At(x0, y0, 0.01f), f.At(x1, y0, 0.01f), f.At(x1, y1, 0.01f), f.At(x0, y1, 0.01f));
        EnglishSlats(m, f, x0, x1, y0, y1, oak, m.Pick(Math.Max(4, (int)((y1 - y0) / 0.24f)), 4, 0), 0.012f);
        for (int i = 0; i <= bays; i++) m.Bar(f, oak, x0 + (x1 - x0) * i / bays, y0, x0 + (x1 - x0) * i / bays, y1, 0.13f, m.Near ? 0.13f : 0.04f);
        m.Bar(f, oak, x0 - 0.06f, y0, x1 + 0.06f, y0, 0.14f, m.Near ? 0.14f : 0.045f, true);
        m.Bar(f, oak, x0 - 0.06f, y1, x1 + 0.06f, y1, 0.14f, m.Near ? 0.14f : 0.045f, true);
    }

    /// <summary>A baker's or a potter's oven: a dome of brick on a round foot, its mouth to +z of the turned frame, with a light in it.</summary>
    private static void EnglishOven(Mason m, float x, float z, float r, KitMaterial foot, uint footTint, uint clay, float turn = 0)
    {
        using var _ = m.At(x, 0, z, turn);
        int n = m.Pick(12, 8, 6);
        if (m.Far) { m.Lathe(KitMaterial.Brick, clay, 0, 0, n, [new(r, 0), new(r, 0.9f), new(r * 0.7f, 1.6f), new(0.02f, 1.85f)]); m.Anchor("torch", new(0, 1.05f, r + 0.12f), Vector3.UnitZ); return; }
        m.Lathe(foot, footTint, 0, 0, n, [new(r + 0.04f, 0), new(r + 0.04f, 0.72f), new(r - 0.06f, 0.72f)]);
        m.Lathe(KitMaterial.Brick, clay, 0, 0, n, m.Near ? [new(r - 0.05f, 0.7f), new(r - 0.05f, 0.95f), new(r * 0.86f, 1.32f), new(r * 0.62f, 1.62f), new(r * 0.32f, 1.8f), new(0.02f, 1.86f)] : [new(r - 0.05f, 0.7f), new(r * 0.8f, 1.4f), new(0.02f, 1.86f)]);
        // Its mouth, in a front of brick with an arch.
        m.Box(foot, footTint, new(-0.62f, 0, r * 0.6f), new(0.62f, 0.8f, r + 0.26f), Sides.Bottom | Sides.Back);
        m.Box(KitMaterial.Brick, Times(clay, 0.92f), new(-0.55f, 0.8f, r * 0.6f), new(0.55f, 1.62f, r + 0.12f), Sides.Bottom);
        var f = new Facade(new(0, 0.82f, r + 0.12f), Vector3.UnitX);
        Vector2[] arch = [new(-0.3f, 0), new(0.3f, 0), new(0.3f, 0.3f), new(0.2f, 0.5f), new(0, 0.58f), new(-0.2f, 0.5f), new(-0.3f, 0.3f)];
        var mouth = new Vector3[arch.Length];
        for (int i = 0; i < arch.Length; i++) mouth[i] = f.At(arch[i], 0.02f);
        m.Poly(KitMaterial.Iron, Rgb(0.2f, 0.12f, 0.09f), mouth);
        // The glow of the embers along its floor.
        m.Quad(KitMaterial.Plaster, Rgb(1, 0.46f, 0.12f), f.At(-0.24f, 0.02f, 0.035f), f.At(0.24f, 0.02f, 0.035f), f.At(0.15f, 0.17f, 0.035f), f.At(-0.17f, 0.15f, 0.035f));
        m.Anchor("torch", new(0, 1.05f, r + 0.12f), Vector3.UnitZ);
    }

    /// <summary>A beam out of a gable with a wheel, a rope, and what hangs on it.</summary>
    /// <param name="drop">How far down the load hangs.</param>
    private static void EnglishHoist(Mason m, float x, float y, float z, float reach, float drop, uint oak, EnglishTrade load)
    {
        if (m.Far) return;
        m.Beam(KitMaterial.Timber, oak, new(x, y, z - 0.1f), new(x, y, z + reach), 0.16f, 0.2f);
        if (!m.Near) return;
        float at = z + reach - 0.16f;
        m.Beam(KitMaterial.Timber, oak, new(x, y - 0.75f, z), new(x, y - 0.08f, z + reach * 0.7f), 0.11f, 0.11f, false);
        using (m.Within(Matrix4x4.CreateRotationZ(QuarterTurn) * Matrix4x4.CreateTranslation(x + 0.04f, y - 0.24f, at)))
            m.Lathe(KitMaterial.Planks, Times(oak, 0.9f), 0, 0, 8, [new(0.02f, -0.02f), new(0.13f, -0.02f), new(0.13f, 0.08f), new(0.02f, 0.08f)]);
        m.Beam(KitMaterial.Rope, White, new(x + 0.02f, y - 0.24f, at + 0.13f), new(x + 0.02f, y - drop, at + 0.13f), 0.035f, 0.035f, false);
        if (load == EnglishTrade.Cask)
            using (m.Within(Matrix4x4.CreateRotationZ(QuarterTurn) * Matrix4x4.CreateTranslation(x + 0.02f, y - drop - 0.28f, at + 0.13f))) EnglishCask(m, 0, -0.36f, 0, 0.27f, 0.72f, Times(oak, 1), true);
        else m.Lathe(KitMaterial.Canvas, Rgb(0.92f, 0.84f, 0.70f), x + 0.02f, at + 0.13f, 7, [new(0.02f, y - drop - 0.72f), new(0.24f, y - drop - 0.68f), new(0.27f, y - drop - 0.35f), new(0.08f, y - drop - 0.08f), new(0.12f, y - drop + 0.02f), new(0.01f, y - drop + 0.02f)]);
    }

    /// <summary>A bench of one board along a wall, or <paramref name="open"/> to be seen from behind.</summary>
    private static void EnglishBench(Mason m, in Facade f, float x0, float x1, uint oak, bool stone = false, bool open = false)
    {
        if (!m.Near) return;
        KitMaterial of = stone ? KitMaterial.Ashlar : KitMaterial.Planks;
        m.Slab(f, of, oak, x0, x1, 0.41f, 0.48f, 0.42f, f.Right);
        if (open) m.Quad(of, oak, f.At(x1, 0.41f, 0), f.At(x0, 0.41f, 0), f.At(x0, 0.48f, 0), f.At(x1, 0.48f, 0), f.Right);
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.2f, x1 - 0.3f]) m.Slab(f, of, Times(oak, 0.85f), x, x + 0.1f, 0.003f, 0.41f, 0.34f);
        if (open) foreach (float x in (ReadOnlySpan<float>)[x0 + 0.2f, x1 - 0.3f]) m.Quad(of, Times(oak, 0.85f), f.At(x + 0.1f, 0, 0), f.At(x, 0, 0), f.At(x, 0.41f, 0), f.At(x + 0.1f, 0.41f, 0));
    }

    /// <summary>A trestle table along x with goods on it.</summary>
    private static void EnglishTable(Mason m, float x, float z, float w, uint oak, EnglishTrade trade)
    {
        if (m.Far) return;
        m.Box(KitMaterial.Planks, oak, new(x - w / 2, 0.76f, z - 0.35f), new(x + w / 2, 0.83f, z + 0.35f), Sides.None, Vector3.UnitX);
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(x + s * (w / 2 - 0.2f), 0, z + t * 0.32f), new(x + s * (w / 2 - 0.2f), 0.77f, z + t * 0.08f), 0.07f, 0.07f, false);
        EnglishWares(m, new Facade(new(x, 0.83f, z), Vector3.UnitX), 0.1f - w / 2, w / 2 - 0.1f, trade, 0.5f);
    }
}
