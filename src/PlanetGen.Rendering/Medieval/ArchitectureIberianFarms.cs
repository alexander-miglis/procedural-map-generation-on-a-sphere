// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using K = PlanetGen.Rendering.Medieval.Architecture.IberianCap;
using O = PlanetGen.Rendering.Medieval.Architecture.IberianThing;
using W = PlanetGen.Rendering.Medieval.Architecture.IberianUse;

namespace PlanetGen.Rendering.Medieval;

// Farms: houses, byres, cart sheds, barns, dovecotes and corn chests on legs, one beside the other as the family could afford them.
public static partial class Architecture
{
    /// <summary>What a part of a farm is for. Legs is a chest for corn on legs of stone (horreo), Dove a round dovecote.</summary>
    internal enum IberianUse { Home, Byre, Cart, Barn, Legs, Tower, Dove }

    /// <param name="Wide">Its share of the front, in metres.</param>
    /// <param name="Back">How far its front stands behind that of the others.</param>
    private readonly record struct IberianPart(W Use, float Wide, int Floors, K Top, C Low, C High, O With = O.None, float Back = 0);

    /// <summary>Puts the parts side by side, from left to right or the other way round, in one sort of tiles.</summary>
    /// <param name="tall">See <see cref="IberianDwelling"/>.</param>
    private static KitMesh IberianSteading(string name, int seed, int lod, Structure plot, float z0, float z1, (int Clay, IberianPart[] Parts)[] pack, float tall)
    {
        var rng = new Rng(seed * 29 + 7);
        var m = new Mason(name, seed, lod);
        var (clay, parts) = pack[(seed & 0x7fffffff) % pack.Length];
        IberianMakings of = IberianMakings.Of(C.White, C.White, clay, rng);
        var (width, depth) = Footprint.Of(plot);
        bool turned = of.Side < 0;
        float x = -parts.Sum(p => p.Wide) / 2;
        // Who whitewashes, whitewashes everything.
        var coats = new Dictionary<C, IberianSkin>();
        IberianSkin Coat(C c) => coats.TryGetValue(c, out IberianSkin skin) ? skin : coats[c] = IberianCoated(c, rng);
        for (int i = 0; i < parts.Length; i++)
        {
            int at = turned ? parts.Length - 1 - i : i;
            IberianPart p = parts[at];
            IberianPart? left = i > 0 ? parts[turned ? at + 1 : at - 1] : null, right = i < parts.Length - 1 ? parts[turned ? at - 1 : at + 1] : null;
            IberianPartOn(m, of with { Low = Coat(p.Low), High = Coat(p.High), Side = left == null && right != null ? -1 : right == null && left != null ? 1 : of.Side }, rng, p, clay, x, x + p.Wide, z0, z1 - p.Back, left, right, tall, (float)width);
            x += p.Wide;
        }
        m.Mesh.Footprint = new((float)width / 2, (float)depth / 2);
        return m.Mesh;
    }

    /// <param name="left">What stands against its left side, and <paramref name="right"/> against the other.</param>
    private static void IberianPartOn(Mason m, IberianMakings of, Rng rng, IberianPart p, int clay, float x0, float x1, float z0, float z1, IberianPart? left, IberianPart? right, float tall, float plotted)
    {
        static bool Solid(IberianPart? n) => n is { Use: W.Home or W.Byre or W.Barn or W.Tower };
        // From afar a low part has no wall where a deeper and higher one is.
        bool Covers(IberianPart? n) => m.Far && n is { Use: W.Home or W.Byre or W.Barn } q && q.Floors >= p.Floors && q.Back <= p.Back && q.Top == K.Eaves && (q.With & (O.Stair | O.Porch | O.Gallery | O.Gate | O.Buttress)) == 0 && q.Use != p.Use;
        float w = x1 - x0, mid = (x0 + x1) / 2, hw = w / 2, side = of.Side;
        bool free = !Solid(left) && !Solid(right), straw = clay == 5;
        float slope = straw ? 0.9f : 0.4f;
        Sides party = (Solid(left) ? Sides.Left : 0) | (Solid(right) ? Sides.Right : 0), hidden = p.Use is W.Byre or W.Cart && p.Floors == 1 ? (Covers(left) ? Sides.Left : 0) | (Covers(right) ? Sides.Right : 0) : Sides.None;
        IberianSkin plain = of.Low with { Quoins = false, Bands = false };
        Opening Hole(float x, float y, float a, float b, Head head = Head.Flat) => of.Low.Glass(x, y, a, b, head) with { Fill = Fill.Dark, Frame = 0.08f, Depth = 0.25f };
        switch (p.Use)
        {
            case W.Home:
                // The hearth is at the free end, where it cannot set fire to the hay.
                IberianDwelling(m, of, rng, new(p.Floors, p.Low, p.High, p.Top, clay, p.With), x0, x1, z0, z1, m.Far && plotted > 12 ? 1 : 3, tall, free);
                break;
            case W.Byre:
            {
                bool loft = p.Floors == 2;
                float high = loft ? 4.4f : 2.35f, reach = p.Top == K.Gable ? hw : p.Top == K.Shed ? (z1 - z0) * 0.62f : (z1 - z0) / 2;
                var body = new IberianBody(x0, x1, z0 + 0.12f, z1 - 0.12f, high)
                {
                    Top = p.Top, Rise = reach * slope, Below = of.Low, Above = p.High == p.Low ? plain : of.High, Split = loft && p.High != p.Low ? 2.4f : 0, Cover = of.Cover, Oak = of.Oak, Party = party, Hidden = hidden, Skirt = 0.7f, Eave = m.Far ? 0 : 0.3f, Verge = 0.05f, Parapet = 0.3f, Paving = KitMaterial.Earth, PavingTint = IberianClayed
                };
                var front = new IberianFront(m, body, of.Oak, of.Oak, 0);
                float dx = w > 4.5f ? -side * hw * 0.35f : 0;
                front.Add(front.Skin(0).Door(dx, 1.5f, 1.85f, Head.Flat, of.Oak) with { Frame = 0.14f });
                if (w > 4.1f) front.Add(Hole(dx + side * 1.6f, 1.2f, 0.45f, 0.35f));
                if (w > 5.2f) front.Add(Hole(dx + side * 2.7f, 1.2f, 0.45f, 0.35f));
                if (loft)
                {
                    front.Add(front.Skin(3).Door(0, 1.2f, 1.4f, Head.Flat, of.Paint) with { Y = 2.55f, Fill = Fill.Boards, Frame = 0.1f });
                    if (p.With.HasFlag(O.Wood) && m.Near) front.Later(() => IberianLadder(m, new(mid + 0.35f, 0, z1 + 0.75f), new(mid + 0.35f, 2.7f, z1 - 0.05f), of.Oak));
                }
                IberianRaise(m, body, s => s == 0 ? front.Holes : s == 2 ? [Hole(0, 1.2f, 0.5f, 0.4f)] : []);
                front.Trim();
                if (p.With.HasFlag(O.Jars)) IberianTrough(m, mid + side * 0.4f, z1 + 0.35f, 1.5f, Mix(plain.Tint, White, 0.4f));
                break;
            }
            case W.Cart:
                IberianOpenShed(m, of, x0, x1, z0 + 0.14f, z1 - 0.2f, 2.3f, slope, !Solid(left), !Solid(right), hidden);
                break;
            case W.Barn:
                IberianBarnOn(m, of, p, x0, x1, z0, z1, slope, party);
                break;
            case W.Tower:
            {
                float each = 2.6f, high = 0.4f + each * p.Floors;
                var body = new IberianBody(x0, x1, z1 - w - 0.3f, z1, high) { Top = p.Top, Rise = hw * 0.55f, Below = of.Low, Above = of.High, Cover = of.Cover, Oak = of.Oak, Eave = p.Top == K.Hip ? 0.12f : 0.3f, Skirt = 0.8f, Floors = [.. Enumerable.Range(1, p.Floors - 1).Select(k => 0.3f + each * k)] };
                var front = new IberianFront(m, body, of.Oak, of.Paint, 2);
                front.Window(0, 1.2f, 0.7f, 0.9f, false, true);
                for (int k = 1; k < p.Floors; k++)
                    if (k == p.Floors - 1) front.Twin(0, 0.3f + each * k + 0.65f, 1.3f, 1.35f); else front.Window(0, 0.3f + each * k + 0.75f, 0.75f, 1.1f, true);
                IberianRaise(m, body, s => s == 0 ? front.Holes : [plain.Glass(0, high - 1.75f, 0.7f, 1.1f, Head.Round)]);
                front.Trim();
                break;
            }
            case W.Legs: IberianHorreo(m, of, x0 + 0.35f, x1 - 0.3f, z0 + 0.9f, z1 - 0.5f, straw); break;
            default: IberianDovecote(m, of, mid, (z0 + z1) / 2, hw - 0.12f); break;
        }
    }

    /// <summary>A roof over carts: a wall at the back, posts before it, and a wall at every end where nobody else has one.</summary>
    private static void IberianOpenShed(Mason m, in IberianMakings of, float x0, float x1, float z0, float z1, float high, float slope, bool left, bool right, Sides hidden)
    {
        float zc = (z0 + z1) / 2, half = (z1 - z0) / 2, top = high + half * slope;
        if (m.Far)
        {
            var body = new IberianBody(x0, x1, z0, z1, high) { Rise = half * slope, Above = of.Low, Below = of.Low, Cover = of.Cover, Oak = of.Oak, Eave = 0, Skirt = 0, Hidden = hidden | Sides.Front };
            IberianRaise(m, body, s => []);
            m.Quad(KitMaterial.Plaster, IberianDim, new(x0, 0, z1), new(x1, 0, z1), new(x1, high, z1), new(x0, high, z1));
            return;
        }
        const float t = 0.28f;
        KitMaterial wall = of.Low.Studs != 0 ? KitMaterial.Plaster : of.Low.Wall;
        uint tint = of.Low.Tint, dim = Times(tint, 0.8f);
        IberianTiled(m, new(x0, x1, z0, z1, zc, high, high, top) { Open = true, Verge0 = 0.05f, Verge1 = 0.05f }, of.Cover);
        m.Quad(wall, tint, new(x1, 0, z0), new(x0, 0, z0), new(x0, high, z0), new(x1, high, z0));
        m.Quad(wall, dim, new(x0, 0, z0 + t), new(x1, 0, z0 + t), new(x1, high, z0 + t), new(x0, high, z0 + t));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (!(s < 0 ? left : right)) continue;
            float x = s < 0 ? x0 : x1, i = x - s * t;
            Vector3 A(float at, float y, float z) => new(at, y, z);
            Vector3[] face = [A(x, 0, z1), A(x, 0, z0), A(x, high, z0), A(x, top, zc), A(x, high, z1)], rear = [A(i, 0, z0), A(i, 0, z1), A(i, high, z1), A(i, top, zc), A(i, high, z0)];
            if (s < 0) { Array.Reverse(face); Array.Reverse(rear); }
            m.Poly(wall, tint, face);
            m.Poly(wall, dim, rear);
            m.Quad(wall, tint, new(Math.Min(x, i), 0, z1), new(Math.Max(x, i), 0, z1), new(Math.Max(x, i), high, z1), new(Math.Min(x, i), high, z1));
        }
        int bays = Math.Max(1, (int)MathF.Round((x1 - x0) / 3.0f));
        for (int i = 0; i <= bays; i++)
        {
            if (i == 0 && left || i == bays && right) continue;
            float x = Math.Clamp(x0 + (x1 - x0) * i / bays, x0 + 0.13f, x1 - 0.13f);
            m.Block(KitMaterial.Timber, of.Oak, x, 0, z1 - 0.15f, 0.22f, high - 0.2f, 0.22f, Sides.Bottom | Sides.Top);
            if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (x + s * 0.7f > x0 && x + s * 0.7f < x1) m.Beam(KitMaterial.Timber, of.Oak, new(x + s * 0.06f, high - 0.85f, z1 - 0.15f), new(x + s * 0.7f, high - 0.16f, z1 - 0.15f), 0.1f, 0.11f, false);
        }
        m.Beam(KitMaterial.Timber, of.Oak, new(x0 + 0.02f, high - 0.1f, z1 - 0.15f), new(x1 - 0.02f, high - 0.1f, z1 - 0.15f), 0.2f, 0.22f);
        if (!m.Near) return;
        for (int i = 1; i < bays; i++) m.Beam(KitMaterial.Timber, of.Oak, new(x0 + (x1 - x0) * i / bays, high - 0.1f, z0 + t), new(x0 + (x1 - x0) * i / bays, high - 0.1f, z1 - 0.05f), 0.16f, 0.19f);
        float hx = x0 + (x1 - x0) * 0.32f, wx = x0 + (x1 - x0) * 0.72f;
        CampHeap(m, KitMaterial.Straw, IberianStraw, hx, z0 + 1.4f, 1.0f, 0.95f, 1.1f, 0.12f);
        using (m.Within(Matrix4x4.CreateRotationY(QuarterTurn) * Matrix4x4.CreateRotationX(-0.2f) * Matrix4x4.CreateTranslation(wx, 0.66f, z0 + t + 0.3f))) CampWheel(m, of.Oak, Vector3.Zero, 0.66f, 8, 12);
        IberianLogs(m, wx - 0.2f, z1 - 1.0f, 0, 5, 3, IberianBark);
    }

    /// <summary>A chest of boards or stones on legs with flat stones on top, over which no mouse climbs.</summary>
    private static void IberianHorreo(Mason m, IberianMakings of, float x0, float x1, float z0, float z1, bool straw)
    {
        const float deck = 1.95f;
        float high = deck + 1.75f, w = x1 - x0, d = z1 - z0;
        uint stone = Mix(of.Low.Tint, White, 0.3f), wood = Times(of.Oak, 1.05f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = (x0 + x1) / 2 + s * (w / 2 - 0.35f), z = (z0 + z1) / 2 + t * (d / 2 - 0.4f);
                if (m.Far) continue;
                m.Taper(KitMaterial.Ashlar, stone, x, 0, z, 0.55f, 0.55f, 0.34f, 0.34f, deck - 0.38f, false);
                m.Block(KitMaterial.Ashlar, stone, x, deck - 0.38f, z, 0.85f, 0.13f, 0.85f, Sides.None);
            }
        if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, of.Oak, new((x0 + x1) / 2 + s * (w / 2 - 0.35f), deck - 0.13f, z0 + 0.03f), new((x0 + x1) / 2 + s * (w / 2 - 0.35f), deck - 0.13f, z1 - 0.03f), 0.24f, 0.22f);
        // From a hill it is a chest with a shadow under it.
        if (!m.Far) m.Quad(KitMaterial.Planks, Times(wood, 0.6f), new(x0, deck, z0), new(x1, deck, z0), new(x1, deck, z1), new(x0, deck, z1), Vector3.UnitZ);
        IberianSkin chest = new(KitMaterial.Planks, wood, 0, KitMaterial.Timber, of.Oak, false);
        var body = new IberianBody(x0, x1, z0, z1, high) { Foot = m.Far ? 0 : deck, Top = K.Gable, Rise = w / 2 * (straw ? 0.95f : 0.5f), Above = chest, Cover = of.Cover, Oak = of.Oak, Skirt = 0, Eave = m.Far ? 0 : 0.28f, Verge = 0.25f };
        IberianRaise(m, body, s => s == 0 ? m.Far ? [new Opening(0, 0, w - 0.7f, deck - 0.2f, Head.Flat, Fill.Dark) { Frame = 0, Landmark = true }] : [chest.Door(0, 0.75f, 1.35f, Head.Flat, of.Paint) with { Y = deck + 0.12f, Frame = 0.09f, Fill = Fill.Boards, Depth = 0.1f }] : []);
        if (m.Far) return;
        // Slits between the boards let the wind through.
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = body.Wall(s);
            int posts = m.Pick(4, 1, 0);
            for (int i = 0; i <= posts; i++) m.Slab(f, KitMaterial.Timber, of.Oak, -d / 2 + (d - 0.14f) * i / posts, -d / 2 + 0.14f + (d - 0.14f) * i / posts, deck, high - 0.02f, 0.05f);
            if (m.Near) for (int i = 0; i < posts; i++) foreach (float y in (ReadOnlySpan<float>)[0.45f, 0.85f, 1.25f]) { float a = -d / 2 + 0.22f + (d - 0.14f) * i / posts, b = a + d / posts - 0.3f; m.Quad(KitMaterial.Plaster, IberianDark, f.At(a, deck + y, 0.01f), f.At(b, deck + y, 0.01f), f.At(b, deck + y + 0.07f, 0.01f), f.At(a, deck + y + 0.07f, 0.01f)); }
        }
        // The steps do not reach it, or a mouse would.
        for (int i = 0; i < 4; i++) if (m.Near) m.Block(KitMaterial.Ashlar, stone, (x0 + x1) / 2, 0, z1 + 0.42f + 0.24f * (3 - i) - 0.36f, 0.95f, 0.32f * (i + 1), 0.24f, Sides.Bottom);
        if (m.Middle) m.Block(KitMaterial.Ashlar, stone, (x0 + x1) / 2, 0, z1 + 0.35f, 0.95f, 0.9f, 0.9f, Sides.Bottom);
    }

    /// <summary>A round tower for pigeons, their doors under the eaves.</summary>
    private static void IberianDovecote(Mason m, in IberianMakings of, float x, float z, float r)
    {
        const float h = 4.4f;
        int sides = m.Pick(14, 10, 6);
        float rise = r * 0.62f, brim = r + 0.16f;
        KitMaterial wall = of.Low.Wall;
        m.Lathe(wall, of.Low.Tint, x, z, sides, [new(r, 0), new(r * 0.96f, h)], true, 0.5f);
        if (m.Far) { m.Lathe(of.Cover.Pan, of.Cover.Under, x, z, sides, [new(r * 0.96f, h), new(0.02f, h + rise)], true, 0.5f); return; }
        m.Lathe(of.Cover.Pan, of.Cover.Under, x, z, sides, [new(r * 0.9f, h), new(brim, h - 0.1f), new(brim, h + 0.03f), new(0.42f, h + rise * 0.82f)], true, 0.5f);
        // A lantern in the middle, where they go in and out.
        m.Lathe(KitMaterial.Plaster, of.Lime, x, z, 6, [new(0.52f, h + rise * 0.6f), new(0.5f, h + rise + 0.45f)], false);
        m.Lathe(of.Cover.Pan, of.Cover.Under, x, z, 6, [new(0.45f, h + rise + 0.42f), new(0.72f, h + rise + 0.40f), new(0.02f, h + rise + 0.85f)], false);
        Facade f = new(new(x, 0, z + r * 0.985f), Vector3.UnitX);
        m.Slab(f, KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), -0.55f, 0.55f, 0, 1.8f, 0.06f, default, -0.25f);
        m.Quad(KitMaterial.Planks, of.Paint, f.At(-0.38f, 0, 0.075f), f.At(0.38f, 0, 0.075f), f.At(0.38f, 1.6f, 0.075f), f.At(-0.38f, 1.6f, 0.075f));
        if (!m.Near) return;
        m.Lathe(KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), x, z, sides, [new(r * 0.975f, h - 1.5f), new(r * 0.975f + 0.12f, h - 1.46f), new(r * 0.975f + 0.12f, h - 1.38f), new(r * 0.97f, h - 1.34f)], true, 0.5f);
        for (int i = -2; i <= 2; i++)
        {
            float a = i * 0.42f;
            Facade g = new(new(x + MathF.Sin(a) * r * 0.965f, 0, z + MathF.Cos(a) * r * 0.965f), new(MathF.Cos(a), 0, -MathF.Sin(a)));
            m.Slab(g, KitMaterial.Plaster, IberianDark, -0.09f, 0.09f, h - 1.05f, h - 0.8f, 0.05f, default, -0.1f);
        }
    }

    // ---- The packs ----------------------------------------------------------------------------------

    private static readonly (int, IberianPart[])[] IberianFarmPack =
    [
        (1, [new(W.Byre, 3.6f, 1, K.Eaves, C.Rubble, C.Rubble, O.Jars, 0.3f), new(W.Home, 7.2f, 2, K.Gable, C.Rubble, C.Rubble, O.Stair | O.Wood)]),
        (0, [new(W.Home, 7.5f, 1, K.Eaves, C.White, C.White, O.Arbour | O.Hearth), new(W.Tower, 3.3f, 3, K.Hip, C.White, C.White)]),
        (3, [new(W.Home, 10.7f, 2, K.Eaves, C.Rubble, C.Studs, O.Gallery | O.Wood)]),
        (0, [new(W.Byre, 3.7f, 1, K.Flat, C.Earth, C.Earth, O.None, 0.5f), new(W.Home, 7.0f, 2, K.Flat, C.Earth, C.Earth, O.Arbour | O.Jars)]),
        (1, [new(W.Cart, 4.2f, 1, K.Eaves, C.Ochre, C.Ochre), new(W.Home, 6.6f, 2, K.Hip, C.Ochre, C.Ochre, O.Bench)]),
        (5, [new(W.Legs, 3.6f, 1, K.Gable, C.Rubble, C.Rubble), new(W.Home, 7.2f, 1, K.Eaves, C.Rubble, C.Rubble, O.Wood)]),
        (2, [new(W.Home, 10.7f, 1, K.Eaves, C.White, C.White, O.Hearth | O.Bench | O.Jars)]),
        (0, [new(W.Byre, 4.4f, 2, K.Eaves, C.Rose, C.Rose, O.Wood, 0.3f), new(W.Home, 6.3f, 2, K.Gable, C.Rose, C.Rose, O.Arbour)]),
        (1, [new(W.Tower, 3.4f, 3, K.Merlons, C.Toledo, C.Toledo), new(W.Home, 7.3f, 1, K.Eaves, C.Toledo, C.Toledo, O.Porch)])
    ];

    private static KitMesh IberianFarm(int seed, int lod)
    {
        // Every fourth is the long white house of an estate.
        int n = seed & 0x7fffffff;
        if (n % 4 == 0) return IberianFarmhouse(seed, lod, n / 4 % 3);
        return IberianSteading("iberian farm", n - n / 4 - 1, lod, Structure.Farmhouse, -3.1f, 2.75f, IberianFarmPack, 0.25f);
    }

    /// <summary>In the cold and wet mountains man and beast live in one row under straw or old tiles.</summary>
    private static readonly (int, IberianPart[])[] IberianLongPack =
    [
        (5, [new(W.Byre, 6.2f, 1, K.Eaves, C.Rubble, C.Rubble, O.Jars), new(W.Home, 7.8f, 1, K.Eaves, C.Rubble, C.Rubble, O.Hearth | O.Wood), new(W.Legs, 3.6f, 1, K.Gable, C.Rubble, C.Rubble)]),
        (3, [new(W.Cart, 4.0f, 1, K.Eaves, C.Rubble, C.Rubble), new(W.Byre, 5.3f, 2, K.Eaves, C.Rubble, C.Rubble), new(W.Home, 8.4f, 2, K.Eaves, C.Rubble, C.Studs, O.Gallery)]),
        (1, [new(W.Home, 7.8f, 2, K.Gable, C.Rubble, C.White, O.Stair | O.Wood), new(W.Byre, 5.8f, 1, K.Eaves, C.Rubble, C.Rubble), new(W.Cart, 3.8f, 1, K.Eaves, C.Rubble, C.Rubble)]),
        (5, [new(W.Home, 8.6f, 1, K.Eaves, C.White, C.White, O.Hearth | O.Bench), new(W.Byre, 5.4f, 1, K.Eaves, C.White, C.White, O.None, 0.3f), new(W.Cart, 3.6f, 1, K.Eaves, C.Rubble, C.Rubble)]),
        (1, [new(W.Byre, 7.0f, 2, K.Eaves, C.Rubble, C.Adobe, O.Wood), new(W.Home, 10.4f, 1, K.Eaves, C.Rubble, C.Rubble, O.Porch)]),
        (3, [new(W.Home, 7.6f, 2, K.Eaves, C.Toledo, C.Toledo, O.Stair), new(W.Byre, 6.0f, 1, K.Eaves, C.Rubble, C.Rubble, O.Jars), new(W.Legs, 3.8f, 1, K.Gable, C.Rubble, C.Rubble)]),
        (0, [new(W.Cart, 4.4f, 1, K.Eaves, C.White, C.White), new(W.Home, 8.4f, 2, K.Eaves, C.White, C.White, O.Gallery | O.Wood), new(W.Byre, 4.8f, 1, K.Eaves, C.White, C.White, O.None, 0.4f)]),
        (5, [new(W.Byre, 5.0f, 2, K.Gable, C.Rubble, C.Rubble, O.Wood), new(W.Home, 9.2f, 1, K.Eaves, C.Rubble, C.Rubble, O.Porch | O.Hearth), new(W.Cart, 3.4f, 1, K.Eaves, C.Rubble, C.Rubble)]),
        (1, [new(W.Tower, 4.2f, 3, K.Hip, C.Rubble, C.Rubble), new(W.Home, 8.4f, 1, K.Eaves, C.Rubble, C.Rubble, O.Hearth | O.Bench), new(W.Byre, 5.0f, 1, K.Eaves, C.Rubble, C.Rubble, O.Jars)]),
        (0, [new(W.Byre, 5.4f, 1, K.Eaves, C.Rubble, C.Rubble), new(W.Home, 7.2f, 2, K.Gable, C.Rubble, C.Nogged, O.Wood), new(W.Byre, 5.0f, 2, K.Eaves, C.Rubble, C.Rubble, O.Wood, 0.4f)]),
        (5, [new(W.Legs, 3.6f, 1, K.Gable, C.Rubble, C.Rubble), new(W.Home, 13.6f, 1, K.Eaves, C.Rubble, C.Rubble, O.Hearth | O.Wood | O.Bench)]),
        (3, [new(W.Home, 9.0f, 1, K.Eaves, C.Ochre, C.Ochre, O.Porch), new(W.Barn, 8.6f, 1, K.Eaves, C.Rubble, C.Rubble, O.Buttress)])
    ];

    private static KitMesh IberianLonghouse(int seed, int lod) => IberianSteading("iberian longhouse", seed, lod, Structure.Longhouse, -2.75f, 2.45f, IberianLongPack, 0.1f);

    // ---- Barns --------------------------------------------------------------------------------------

    private static readonly (int, IberianPart[])[] IberianBarnPack =
    [
        (0, [new(W.Barn, 13.6f, 1, K.Eaves, C.Rubble, C.Rubble, O.Gate | O.Buttress)]),
        (1, [new(W.Cart, 4.4f, 1, K.Eaves, C.White, C.White), new(W.Barn, 9.2f, 1, K.Gable, C.White, C.White, O.Hay)]),
        (5, [new(W.Barn, 9.4f, 1, K.Eaves, C.Rubble, C.Adobe, O.Gate), new(W.Legs, 3.9f, 1, K.Gable, C.Rubble, C.Rubble)]),
        (0, [new(W.Barn, 13.6f, 1, K.Eaves, C.Brick, C.Brick, O.Arches)]),
        (2, [new(W.Dove, 4.2f, 1, K.Hip, C.White, C.White), new(W.Barn, 9.4f, 1, K.Eaves, C.Adobe, C.Adobe, O.Wood)]),
        (3, [new(W.Barn, 8.0f, 1, K.Gable, C.Rubble, C.Rubble, O.Hay | O.Buttress), new(W.Byre, 5.6f, 1, K.Eaves, C.Rubble, C.Rubble, O.Jars, 0.6f)]),
        (2, [new(W.Barn, 13.6f, 1, K.Eaves, C.Ochre, C.Ochre, O.Arches | O.Wood)]),
        (1, [new(W.Byre, 4.6f, 2, K.Eaves, C.Toledo, C.Toledo, O.Wood, 0.4f), new(W.Barn, 9.0f, 1, K.Eaves, C.Toledo, C.Toledo, O.Gate)])
    ];

    private static KitMesh IberianBarn(int seed, int lod) => IberianSteading("iberian barn", seed, lod, Structure.Barn, -3.8f, 3.55f, IberianBarnPack, 0);

    /// <summary>A barn a cart can drive into: buttresses, a porch over the gate, or open arches under the eaves for the wind.</summary>
    private static void IberianBarnOn(Mason m, IberianMakings of, IberianPart p, float x0, float x1, float z0, float z1, float slope, Sides party)
    {
        float w = x1 - x0, mid = (x0 + x1) / 2, hw = w / 2, side = of.Side;
        bool gable = p.Top == K.Gable, arches = p.With.HasFlag(O.Arches), gate = p.With.HasFlag(O.Gate), props = p.With.HasFlag(O.Buttress), hay = p.With.HasFlag(O.Hay);
        float zf = z1 - (gate ? 1.1f : props ? 0.5f : 0), high = gable ? 3.5f : 3.9f, rise = (gable ? hw : (zf - z0) / 2) * slope;
        var body = new IberianBody(x0, x1, z0 + (props ? 0.45f : 0), zf, high) { Top = p.Top, Rise = rise, Below = of.Low, Above = of.High, Split = p.Low != p.High ? 2.1f : 0, Cover = of.Cover, Oak = of.Oak, Party = party, Skirt = 0.8f, Eave = m.Far ? 0 : 0.34f, Verge = 0.1f, Sag = arches ? 0 : 0.12f };
        var front = new IberianFront(m, body, of.Oak, of.Oak, 1);
        float gx = gable || gate ? 0 : -side * hw * 0.42f;
        const float gw = 2.5f, gh = 2.9f;
        Opening Slot(float x, float y, float a, float b) => front.Skin(y).Glass(x, y, a, b) with { Fill = Fill.Dark, Frame = 0.1f, Depth = 0.3f };
        if (!gate) front.Add(of.Low.Door(gx, gw, gh, arches ? Head.Round : Head.Flat, of.Oak) with { Frame = 0.26f, FrameMaterial = of.Low.Wall is KitMaterial.Rubble or KitMaterial.Brick ? KitMaterial.Brick : KitMaterial.Timber, FrameTint = of.Low.Wall is KitMaterial.Rubble or KitMaterial.Brick ? Rgb(1, 0.92f, 0.84f) : of.Oak });
        else front.Shut(-1.7f, 0, 1.7f, 9);
        if (arches)
        {
            // Pillars of brick, and between them only the hay.
            int n = 3;
            float from = gx + side * (gw / 2 + 0.55f), to = side * (hw - 0.5f), bay = (to - from) / n;
            for (int i = 0; i < n; i++) front.Add(new Opening(from + bay * (i + 0.5f), 1.1f, MathF.Abs(bay) - 0.5f, 2.3f, Head.Round, Fill.Dark) { Frame = 0.2f, FrameMaterial = KitMaterial.Brick, FrameTint = Rgb(1, 0.92f, 0.84f), Depth = 0.35f, Landmark = true });
        }
        else for (float x = hw - 1.1f; x > 0; x -= 2.3f) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (MathF.Abs(s * x - gx) > 2.0f) front.Add(Slot(s * x, 1.9f + (p.Low != p.High ? 0.4f : 0), 0.22f, 0.95f));
        if (hay)
        {
            front.Add(front.Skin(high).Door(0, 1.2f, 1.45f, Head.Flat, of.Paint) with { Y = high - 0.1f, Fill = Fill.Boards, Frame = 0.12f });
            front.Later(() => IberianHoist(m, front.Plane(high), 0, high + 1.75f, 0.9f, 1.6f, of.Oak));
        }
        IberianRaise(m, body, s => s == 0 ? front.Holes : s == 2 ? [of.Low.Door(side * hw * 0.7f, 1.1f, 2.0f, Head.Flat, of.Oak) with { Frame = 0.14f }, Slot(-side * hw * 0.2f, 2.3f, 0.22f, 0.9f)] : [Slot(0, 2.5f, 0.24f, 0.95f)]);
        front.Trim();
        uint stone = Mix(of.Low.Tint, White, 0.25f);
        if (props && !m.Far)
            for (int s = 0; s <= 2; s += 2)
            {
                Facade f = body.Wall(s);
                foreach (float x in (ReadOnlySpan<float>)[-hw + 0.45f, -hw * 0.45f, hw * 0.45f, hw - 0.45f])
                {
                    if (s == 0 && MathF.Abs(x - gx) < 1.9f) continue;
                    // Leaning against the wall, with a slope for the rain.
                    Vector3 P(float dx, float y, float z) => f.At(x + dx, y, z);
                    m.Quad(KitMaterial.Rubble, stone, P(-0.35f, 0, 0.5f), P(0.35f, 0, 0.5f), P(0.35f, 2.2f, 0.4f), P(-0.35f, 2.2f, 0.4f));
                    m.Quad(KitMaterial.Ashlar, stone, P(-0.35f, 2.2f, 0.4f), P(0.35f, 2.2f, 0.4f), P(0.35f, 2.9f, 0), P(-0.35f, 2.9f, 0));
                    m.Poly(KitMaterial.Rubble, stone, [P(0.35f, 0, 0.5f), P(0.35f, 0, 0), P(0.35f, 2.9f, 0), P(0.35f, 2.2f, 0.4f)]);
                    m.Poly(KitMaterial.Rubble, stone, [P(-0.35f, 0, 0), P(-0.35f, 0, 0.5f), P(-0.35f, 2.2f, 0.4f), P(-0.35f, 2.9f, 0)]);
                }
            }
        if (gate)
        {
            // The way in for a load of hay is as high as the eaves, and has a roof of its own.
            const float half = 1.75f;
            float r = half * slope, up = high - 0.35f, back = body.Z1 - Math.Min(2.4f, (up + r - high + 0.2f) / slope + 0.4f);
            var porch = new IberianBody(mid - half, mid + half, body.Z1, z1, up) { Top = K.None, Above = of.Low with { Quoins = false }, Skirt = 0.8f, Hidden = Sides.Back };
            Facade f = porch.Front(0);
            List<Opening> door = [of.Low.Door(0, gw, gh, Head.Round, of.Oak) with { Frame = 0.4f, FrameMaterial = of.Low.Wall == KitMaterial.Plaster ? of.Low.Dress : KitMaterial.Brick, FrameTint = of.Low.Wall == KitMaterial.Plaster ? of.Low.Frame : Rgb(1, 0.92f, 0.84f), Landmark = true }];
            KitMaterial wall = of.Low.Studs != 0 ? KitMaterial.Plaster : of.Low.Wall;
            m.Wall(f, [new(-half, 0), new(half, 0), new(half, up), new(0, up + r), new(-half, up)], door, wall, of.Low.Tint);
            IberianSurrounds(m, f, door);
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) { Facade g = Facade.Around(s, mid - half, mid + half, body.Z1, z1); float h = (z1 - body.Z1) / 2; m.Quad(wall, of.Low.Tint, g.At(-h, 0), g.At(h, 0), g.At(h, up), g.At(-h, up)); }
            using (m.At(mid, 0, 0, QuarterTurn)) IberianTiled(m, new(-z1, -back, -half, half, 0, up, up, up + r) { Eave0 = m.Far ? 0 : 0.18f, Eave1 = m.Far ? 0 : 0.18f, Verge0 = 0.15f }, of.Cover);
        }
        if (p.With.HasFlag(O.Wood)) IberianLogs(m, mid + side * hw * 0.55f, zf + 0.37f, 0, 8, 4, IberianBark);
        if (arches && m.Near) for (int i = 0; i < 2; i++) CampHeap(m, KitMaterial.Straw, IberianStraw, mid + side * (hw * 0.25f + i * 2.2f), zf + 0.35f, 0.7f, 0.4f, 0.4f, 0.1f);
    }
}
