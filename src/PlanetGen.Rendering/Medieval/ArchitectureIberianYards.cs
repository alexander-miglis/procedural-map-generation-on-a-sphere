// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using D = PlanetGen.Rendering.Medieval.Architecture.IberianDoor;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// What Iberian trades have in common: the house that belongs to the work, ovens, casks, cloth, timber.
public static partial class Architecture
{
    /// <summary>One house as a part of something larger, in the manner of the houses in rows.</summary>
    /// <param name="Ground">Height of the ground floor, and <paramref name="Each"/> of those over it.</param>
    private readonly record struct IberianHouse(float X0, float X1, float Z0, float Z1, int Floors, float Ground, float Each, R Crest, D? Door, U Upper)
    {
        public IberianTrade Trade { get; init; }
        public int Awning { get; init; }
        /// <summary>Windows the far model may keep.</summary>
        public int Kept { get; init; } = 4;
        public Sides Hidden { get; init; }
        public Sides Party { get; init; }
        public float Jetty { get; init; }
        public float Slope { get; init; } = 0.38f;
        public float Eave { get; init; } = 0.36f;
        public float Verge { get; init; } = 0.006f;
        /// <summary>The front between the storeys is left to the caller.</summary>
        public bool Bare { get; init; }
        /// <summary>Openings side by side on an upper floor; 0 for as many as there is room for.</summary>
        public int Bays { get; init; }
        /// <summary>The part of the ground floor that is open to the street, if any.</summary>
        public IberianRecess Open { get; init; }
    }

    /// <summary>Draws the house and returns its body, for what stands on it or beside it.</summary>
    /// <param name="plan">Adds to the front before the rest is planned, or keeps parts of it free.</param>
    /// <param name="inside">Plans the wall at the back of the open ground floor.</param>
    /// <param name="more">Openings of the other three sides.</param>
    private static IberianBody IberianHouseOn(Mason m, IberianMakings of, IberianHouse h, Action<IberianFront>? plan = null, Action<IberianFront>? inside = null, Func<int, List<Opening>>? more = null)
    {
        float w = h.X1 - h.X0, depth = h.Z1 - h.Z0, attic = h.Ground + h.Each * (h.Floors - 1);
        bool loft = h.Crest is R.Posts or R.Arches, flat = h.Crest is R.Terrace or R.Merlons or R.Mirador, porch = h.Open.Kind != S.None;
        float[] levels = Enumerable.Range(1, h.Floors - 1).Select(k => h.Ground + h.Each * (k - 1)).ToArray();
        IberianCap cap = h.Crest switch { R.Gable => IberianCap.Gable, R.Fore => IberianCap.Fore, R.Shed => IberianCap.Shed, R.Hip => IberianCap.Hip, R.Terrace or R.Mirador => IberianCap.Flat, R.Merlons => IberianCap.Merlons, _ => IberianCap.Eaves };
        float reach = cap switch { IberianCap.Gable => w / 2, IberianCap.Hip => Math.Min(w, depth) / 2, IberianCap.Fore or IberianCap.Shed => depth * 0.72f, _ => depth / 2 };
        IberianSkin low = of.Low, high = h.Floors > 1 || loft ? of.High : of.Low;
        var body = new IberianBody(h.X0, h.X1, h.Z0, h.Z1, attic + (loft ? 2.0f : flat ? 1.05f : 0.35f))
        {
            Top = cap, Rise = reach * h.Slope, Split = !porch && h.Floors > 1 && (low != high || h.Jetty > 0) ? h.Ground - 0.05f : 0, Jetty = h.Jetty, Below = low, Above = high, Cover = of.Cover, Oak = of.Oak,
            Floors = [.. levels, attic + (loft ? 0.02f : 0)], Party = h.Party | (high.Studs != 0 ? Sides.Back : Sides.None), Hidden = h.Hidden, Sill = loft ? attic + 0.85f : 0, Sag = of.Extra % 2 == 0 ? 0.1f : 0, Eave = h.Eave, Verge = h.Verge, Foot = porch ? h.Ground : 0, Skirt = porch ? 0 : 0.95f,
            Paving = of.Extra % 2 == 0 ? KitMaterial.Plaster : KitMaterial.Brick, PavingTint = Rgb(0.94f, 0.88f, 0.80f)
        };
        var front = new IberianFront(m, body, of.Oak, of.Paint, h.Kept);
        plan?.Invoke(front);
        if (h.Door is { } door) IberianDoors(m, front, door, w, of.Side, h.Ground, h.Trade, of.Dye, h.Awning, of.Extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f));
        int bays = h.Bays > 0 ? h.Bays : w > 9 ? 4 : w > 6.8f ? 3 : w < 5 ? 1 : 2;
        if (!h.Bare) for (int k = 1; k < h.Floors; k++) IberianStorey(front, k == 1 ? h.Upper : h.Upper is U.Shutters or U.Twins ? h.Upper : U.Windows, k, levels[k - 1], (k < levels.Length ? levels[k] : attic) - levels[k - 1], w, bays, of.Side, of.Paint, of.Oak, of.Extra % 3 == 0, of.Cover.Clay, of.Extra, high.Studs != 0, true);
        IberianSolanaOver(m, front, body, loft, h.Crest == R.Arches, attic, body.High, of.Oak, w > 7, w < 5);
        List<Opening> Of(int s) => s == 0 ? front.Holes : more?.Invoke(s) ?? [];
        if (porch)
        {
            var under = body with { High = h.Ground, Foot = 0, Top = IberianCap.None, Above = low, Below = low, Split = 0, Sill = 0, Jetty = 0, Skirt = 0.95f, Floors = [] };
            var rear = new IberianFront(m, under with { Z1 = h.Z1 - h.Open.Deep }, of.Oak, of.Paint, 0);
            inside?.Invoke(rear);
            IberianUnder(m, under, h.Open, of.Oak, s => s == 4 ? rear.Holes : Of(s).Where(o => o.Y < h.Ground - 0.1f).ToList());
            IberianRaise(m, body, s => Of(s).Where(o => o.Y >= h.Ground - 0.1f).ToList());
            rear.Trim();
        }
        else IberianRaise(m, body, Of);
        front.Trim();
        if (h.Crest == R.Terrace && depth > 4)
        {
            float a = Math.Min(2.1f, w * 0.4f), x = of.Side > 0 ? h.X0 + 0.28f : h.X1 - 0.28f - a;
            IberianStairHead(m, x, x + a, h.Z0 + 0.02f, h.Z0 + 2.6f, body.High, body.Deck, high, of.Cover, of.Paint);
            IberianOnTerrace(m, h.X0 + 0.4f, h.X1 - 0.4f, h.Z0 + 3.1f, h.Z1 - 0.4f, body.Deck, of.Side, of.Extra, of.Oak, of.Dye);
        }
        IberianAge(m, front, body, body, of.Extra, w, of.Side, h.Ground, of.Paint, h.Party.HasFlag(Sides.Left) && h.Party.HasFlag(Sides.Right));
        return body;
    }

    /// <summary>A chimney through the roof of a body, as high as it has to be to draw.</summary>
    /// <param name="outside">It stands on the ground against the wall.</param>
    private static void IberianStack(Mason m, in IberianMakings of, in IberianBody b, float x, float z, int kind, float more = 0, bool outside = false)
    {
        bool flat = b.Top is IberianCap.Flat or IberianCap.Merlons;
        IberianSmoke(m, kind, x, z, outside ? 0 : flat ? m.Far ? b.High : b.Deck : b.High + b.Rise * 0.2f, b.High + (flat ? 1.0f : b.Rise + 0.8f) + more, of.Lime, of.Cover.Clay);
    }

    /// <summary>A baker's or a potter's oven: a dome of clay on a square foot, its mouth towards +z of the local frame.</summary>
    /// <param name="foot">Height of what the dome stands on.</param>
    /// <param name="tall">How much higher than half round: a potter's is a bottle.</param>
    private static void IberianOven(Mason m, float x, float z, float r, float foot, float tall, uint clay, KitMaterial coat, bool lit)
    {
        uint brick = Rgb(1, 0.92f, 0.82f);
        if (foot > 0.1f) m.Block(KitMaterial.Rubble, Rgb(1, 0.95f, 0.86f), x, 0, z, 2.1f * r, foot, 2.1f * r);
        int steps = m.Pick(5, 3, 2);
        var dome = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) { float a = QuarterTurn * i / steps; dome[i] = new(Math.Max(0.02f, r * MathF.Cos(a)), foot + r * tall * MathF.Sin(a)); }
        m.Lathe(coat, clay, x, z, m.Pick(12, 8, 5), dome);
        if (m.Far) return;
        // The mouth, in a front of bricks that stands out of the dome.
        float w = r * 0.62f, h = r * 0.66f, front = z + r * 1.04f;
        Facade f = new(new(x, 0, front), Vector3.UnitX);
        m.Box(KitMaterial.Brick, brick, new(x - w, foot, z + r * 0.3f), new(x + w, foot + h * 1.35f, front));
        m.Poly(KitMaterial.Plaster, IberianDark, [f.At(-w * 0.55f, foot + 0.12f, 0.012f), f.At(w * 0.55f, foot + 0.12f, 0.012f), f.At(w * 0.55f, foot + h * 0.62f, 0.012f), f.At(w * 0.3f, foot + h * 0.92f, 0.012f), f.At(-w * 0.3f, foot + h * 0.92f, 0.012f), f.At(-w * 0.55f, foot + h * 0.62f, 0.012f)]);
        if (lit) m.Quad(KitMaterial.Plaster, Rgb(1, 0.50f, 0.16f), f.At(-w * 0.42f, foot + 0.14f, 0.024f), f.At(w * 0.42f, foot + 0.14f, 0.024f), f.At(w * 0.25f, foot + h * 0.4f, 0.024f), f.At(-w * 0.3f, foot + h * 0.34f, 0.024f));
        if (m.Near) m.Slab(f, KitMaterial.Ashlar, Rgb(1, 0.94f, 0.84f), -w, w, foot - 0.02f, foot + 0.09f, 0.22f);
    }

    /// <summary>Split wood in a heap against a wall, the ends towards +z.</summary>
    private static void IberianLogs(Mason m, float x, float z, float y, int wide, int high, uint bark)
    {
        if (m.Far) return;
        const float r = 0.11f, step = 0.225f;
        if (m.Middle) { m.Block(KitMaterial.Timber, bark, x, y, z, wide * step, high * step * 0.9f, 0.7f); return; }
        for (int j = 0; j < high; j++)
            for (int i = 0; i < wide - j % 2; i++)
            {
                float u = x + (i - (wide - 1 - j % 2) / 2f) * step, v = y + r + j * step * 0.88f, d = 0.34f + 0.05f * ((i * 3 + j) % 3);
                CampLog(m, Times(bark, 0.85f + 0.08f * ((i + j * 2) % 3)), new(u, v, z - 0.34f), new(u, v, z + d), r, r, 5, Sapwood);
            }
    }

    /// <summary>A length of dyed cloth or a hide, hung up by its upper edge.</summary>
    /// <param name="from">Middle of the upper edge, and <paramref name="along"/> the way it runs.</param>
    private static void IberianHung(Mason m, KitMaterial stuff, uint tint, Vector3 from, Vector3 along, float w, float h, bool ragged = false)
    {
        Vector3 a = from - along * (w / 2), b = from + along * (w / 2), down = new(0, -h, 0), way = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitY)) * (m.Near ? 0.07f : 0);
        if (m.Far) { m.Quad(stuff, tint, a + down, b + down, b, a); return; }
        if (!m.Near) { m.Both(stuff, tint, a + down, b + down, b, a, Vector3.UnitY); return; }
        if (ragged)
        {
            // A skin as it comes: a neck, four legs, and nothing straight about it.
            Vector3 mid = from + down * 0.5f, side = along * (w / 2);
            Vector3[] rim = [from + down * 1.0f - side * 0.25f, from + down + side * 0.25f, from + down * 0.86f + side, from + down * 0.66f + side * 0.72f, from + down * 0.26f + side * 0.78f, from + down * 0.1f + side, from + side * 0.4f, from - side * 0.4f, from + down * 0.1f - side, from + down * 0.26f - side * 0.78f, from + down * 0.66f - side * 0.72f, from + down * 0.86f - side];
            for (int i = 0; i < rim.Length; i++) { m.Poly(stuff, tint, [mid + way, rim[i], rim[(i + 1) % rim.Length]]); m.Poly(stuff, Times(tint, 0.8f), [mid + way, rim[(i + 1) % rim.Length], rim[i]]); }
            return;
        }
        Vector3 c = down * 0.55f + way;
        m.Both(stuff, tint, a + c, b + c - way * 1.6f, b, a, Vector3.UnitY);
        m.Both(stuff, tint, a + down, b + down, b + c - way * 1.6f, a + c, Vector3.UnitY);
    }

    /// <summary>A loom with a piece of cloth on it, its weaver's side towards +z.</summary>
    private static void IberianLoom(Mason m, float x, float z, float y, uint oak, uint dye)
    {
        if (m.Far) return;
        const float w = 0.85f, d = 0.75f, h = 1.75f;
        m.Quad(KitMaterial.Cloth, dye, new(x - w + 0.12f, y + 0.85f, z + d), new(x + w - 0.12f, y + 0.85f, z + d), new(x + w - 0.12f, y + 1.0f, z - d), new(x - w + 0.12f, y + 1.0f, z - d), Vector3.UnitZ);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x + s * w, y, z + t * d, 0.11f, t < 0 ? h : 1.0f, 0.11f);
            if (m.Near) m.Beam(KitMaterial.Timber, oak, new(x + s * w, y + 0.95f, z - d), new(x + s * w, y + 0.95f, z + d), 0.09f, 0.12f, false);
        }
        if (!m.Near) return;
        m.Beam(KitMaterial.Timber, oak, new(x - w, y + h - 0.05f, z - d), new(x + w, y + h - 0.05f, z - d), 0.12f, 0.12f);
        m.Beam(KitMaterial.Timber, oak, new(x - w, y + 0.86f, z + d + 0.03f), new(x + w, y + 0.86f, z + d + 0.03f), 0.15f, 0.15f);
        for (int i = 0; i < 2; i++) m.Both(KitMaterial.Cloth, Rgb(0.96f, 0.92f, 0.80f), new(x - w + 0.15f, y + 0.92f, z - 0.15f - i * 0.2f), new(x + w - 0.15f, y + 0.92f, z - 0.15f - i * 0.2f), new(x + w - 0.15f, y + 1.45f, z - 0.15f - i * 0.2f), new(x - w + 0.15f, y + 1.45f, z - 0.15f - i * 0.2f));
        m.Block(KitMaterial.Planks, oak, x, y, z + d + 0.5f, 1.1f, 0.5f, 0.28f);
    }

    /// <summary>Boards leaning against a wall that faces +z.</summary>
    private static void IberianBoards(Mason m, float x, float z, float y, int count, uint wood)
    {
        if (m.Far) return;
        if (m.Middle) count = Math.Min(count, 2);
        for (int i = 0; i < count; i++)
        {
            float u = x + i * (m.Middle ? 0.5f : 0.27f), high = 2.1f + 0.35f * ((i * 5) % 3);
            m.Beam(KitMaterial.Planks, Times(wood, 0.85f + 0.07f * ((i * 2) % 3)), new(u, y + 0.03f, z + 0.55f + 0.05f * (i % 2)), new(u + 0.06f * (i % 3 - 1), y + high, z + 0.06f), m.Middle ? 0.4f : 0.22f, 0.05f);
        }
    }

    /// <summary>A trunk on two trestles, half sawn into boards.</summary>
    private static void IberianTrestle(Mason m, float x, float z, float y, float length, uint oak)
    {
        if (m.Far) return;
        CampLog(m, Rgb(0.8f, 0.7f, 0.6f), new(x - length / 2, y + 0.95f, z), new(x + length / 2, y + 0.95f, z), 0.17f, 0.15f, m.Pick(8, 5, 4), Sapwood);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                if (m.Near || t > 0) m.Beam(KitMaterial.Timber, oak, new(x + s * length * 0.32f + t * 0.041f, y, z + t * 0.42f), new(x + s * length * 0.32f + t * 0.041f, y + 1.12f, z - t * 0.2f), 0.08f, 0.08f);
        if (!m.Near) return;
        m.Both(KitMaterial.Iron, Rgb(1, 1, 1), new(x + 0.2f, y + 0.5f, z - 0.05f), new(x + 0.2f, y + 0.62f, z + 0.75f), new(x + 0.2f, y + 0.72f, z + 0.75f), new(x + 0.2f, y + 0.72f, z - 0.05f));
        CampHeap(m, KitMaterial.Straw, Rgb(1, 0.92f, 0.74f), x + 0.2f, z + 0.1f, 0.6f, 0.45f, 0.14f, 0.1f, y);
    }

    /// <summary>A beam over a door in the loft with a wheel, a rope and a load on it.</summary>
    /// <param name="y">Height of the beam.</param>
    private static void IberianHoist(Mason m, in Facade f, float x, float y, float reach, float drop, uint oak)
    {
        if (m.Far) return;
        m.Beam(KitMaterial.Timber, oak, f.At(x, y, -0.05f), f.At(x, y, reach), 0.16f, 0.2f);
        if (!m.Near) return;
        m.Beam(KitMaterial.Timber, oak, f.At(x, y - 0.65f, 0), f.At(x, y - 0.08f, reach * 0.7f), 0.1f, 0.1f, false);
        Vector3 p = f.At(x, y - 0.14f, reach - 0.14f);
        m.Beam(KitMaterial.Rope, White, p, p - new Vector3(0, drop, 0), 0.035f, 0.035f, false);
        CampFullSack(m, Rgb(0.95f, 0.88f, 0.74f), p.X, p.Y - drop - 0.6f, p.Z, 0.24f, 0.66f, false, 0);
        m.Lathe(KitMaterial.Canvas, Rgb(0.80f, 0.74f, 0.62f), p.X, p.Z, 6, [new(0.01f, p.Y - drop - 0.60f), new(0.2f, p.Y - drop - 0.59f)]);
    }
}
