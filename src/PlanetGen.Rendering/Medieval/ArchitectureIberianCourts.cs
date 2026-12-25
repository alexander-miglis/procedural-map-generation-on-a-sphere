// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// Iberian houses that look inward: the great one about its patio, and the corral, where forty people share a well.
public static partial class Architecture
{
    /// <summary>
    /// One storey of one side of a court: a plain wall, or a gallery with a wall behind it.
    /// </summary>
    /// <param name="side">As in <see cref="IberianInside"/>.</param>
    /// <param name="holes">Openings in the wall, or in the wall behind the gallery, counted from its middle, to the right of whoever looks at it.</param>
    /// <param name="deep">Of the gallery, which is taken out of the rooms.</param>
    /// <param name="left">The gallery goes on round the corner on the left, and <paramref name="right"/> on the right.</param>
    /// <param name="rail">Height of its breastwork, for an upper floor.</param>
    private static void IberianCourtSide(Mason m, Vector4 c, int side, float y, float top, S kind, in IberianSkin skin, uint oak, List<Opening> holes, float deep = 1.6f, bool left = false, bool right = false, float rail = 0)
    {
        var (f, wide) = IberianInside(side, c);
        float half = wide / 2;
        const float thick = 0.3f;
        KitMaterial wall = skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall;
        uint tint = skin.Tint, dim = Times(tint, 0.9f);
        if (kind == S.None)
        {
            m.Wall(f, [new(-half, y), new(half, y), new(half, top), new(-half, top)], holes, wall, tint);
            if (!m.Far) IberianSurrounds(m, f, holes);
            return;
        }
        var rear = new Facade(f.At(0, 0, -deep), f.Right);
        float a = -half - (left ? deep : 0), b = half + (right ? deep : 0);
        if (m.Far)
        {
            foreach (Opening o in holes) if (o.Fill is Fill.Glass or Fill.Door) m.Anchor(o.Fill == Fill.Glass ? "window" : "door", o.Fill == Fill.Glass ? rear.At(o.X, o.Y + o.H / 2, 0.02f) : rear.At(o.X, o.Y, 0.02f), rear.Out);
            m.Quad(wall, tint, f.At(-half, y), f.At(half, y), f.At(half, top), f.At(-half, top));
            m.Quad(KitMaterial.Plaster, IberianDim, f.At(0.3f - half, y + rail, 0.04f), f.At(half - 0.3f, y + rail, 0.04f), f.At(half - 0.3f, top - 0.5f, 0.04f), f.At(0.3f - half, top - 0.5f, 0.04f));
            return;
        }

        bool arches = kind is not (S.Posts or S.Columns);
        if (m.Middle && arches) left = right = false;
        if (m.Middle && arches && (rail > 0 || side != 0))
        {
            // From here arches are painted on, but for those one sees through the gate.
            foreach (Opening o in holes) if (o.Fill is Fill.Glass or Fill.Door) m.Anchor(o.Fill == Fill.Glass ? "window" : "door", o.Fill == Fill.Glass ? rear.At(o.X, o.Y + o.H / 2, 0.02f) : rear.At(o.X, o.Y, 0.02f), rear.Out);
            if (rail > 0) m.Quad(wall, tint, f.At(-half, y), f.At(half, y), f.At(half, y + rail), f.At(-half, y + rail));
            IberianArcade(m, f, -half, half, y + rail, top - 1.3f, top, Math.Max(2, (int)(wide / 2)), thick, new IberianOrder(IberianHead.Round, wall, tint, White, White) { Band = 0, Plain = true, Painted = true });
            return;
        }

        // ---- Behind it.
        m.Wall(rear, [new(a, y), new(b, y), new(b, top), new(a, top)], holes, wall, dim);
        IberianSurrounds(m, rear, holes);
        m.Quad(KitMaterial.Planks, Times(oak, 0.85f), f.At(a, top - 0.01f, -deep), f.At(b, top - 0.01f, -deep), f.At(right ? half : b, top - 0.01f), f.At(left ? -half : a, top - 0.01f), f.Right);
        if (y > 0.5f) m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), f.At(left ? -half : a, y + 0.01f), f.At(right ? half : b, y + 0.01f), f.At(b, y + 0.01f, -deep), f.At(a, y + 0.01f, -deep));
        if (!left) m.Quad(wall, dim, f.At(-half, y), f.At(-half, y, -deep), f.At(-half, top, -deep), f.At(-half, top));
        if (!right) m.Quad(wall, dim, f.At(half, y, -deep), f.At(half, y), f.At(half, top), f.At(half, top, -deep));

        // ---- What it stands on.
        float foot = y + rail;
        if (kind is S.Posts or S.Columns)
        {
            int bays = Math.Max(1, (int)MathF.Round(wide / (m.Middle ? 3.2f : 2.3f)));
            m.Beam(KitMaterial.Timber, oak, f.At(-half, top - 0.12f, -0.14f), f.At(half, top - 0.12f, -0.14f), 0.24f + (side % 2) * 0.01f, 0.25f, false);
            // A post at a corner belongs to one side only.
            for (int i = side % 2; i <= bays - side % 2; i++)
            {
                float x = -half + 0.14f + (wide - 0.28f) * i / bays;
                if (kind == S.Posts) m.Beam(KitMaterial.Timber, oak, f.At(x, y, -0.14f), f.At(x, top - 0.25f, -0.14f), 0.17f, 0.17f, false);
                else { Vector3 p = f.At(x, 0, -0.14f); m.Lathe(KitMaterial.Plaster, IberianMarble, p.X, p.Z, m.Pick(6, 4, 4), [new(0.12f, y), new(0.105f, top - 0.38f), new(0.17f, top - 0.25f)]); }
                if (m.Near) m.Beam(KitMaterial.Timber, oak, f.At(Math.Max(x - 0.42f, 0.012f - half), top - 0.32f, -0.14f), f.At(Math.Min(x + 0.42f, half - 0.012f), top - 0.32f, -0.14f), 0.18f, 0.13f);
            }
            if (rail <= 0) return;
            float high = y + rail;
            m.Beam(KitMaterial.Timber, oak, f.At(-half + (side % 2) * 0.05f, high - 0.04f, -0.12f), f.At(half - (side % 2) * 0.05f, high - 0.04f, -0.12f), 0.09f, 0.08f, false);
            int bars = m.Near ? (int)(wide / 0.4f) : 0;
            for (int i = 1; i < bars; i++)
            {
                float x = -half + wide * i / bars;
                m.Both(KitMaterial.Timber, oak, f.At(x - 0.025f, y, -0.12f), f.At(x + 0.025f, y, -0.12f), f.At(x + 0.025f, high - 0.06f, -0.12f), f.At(x - 0.025f, high - 0.06f, -0.12f));
            }
            if (m.Middle) m.Both(KitMaterial.Planks, oak, f.At(-half, y + 0.3f, -0.12f), f.At(half, y + 0.3f, -0.12f), f.At(half, y + 0.55f, -0.12f), f.At(-half, y + 0.55f, -0.12f), f.Right);
            m.Slab(f, KitMaterial.Timber, oak, -half, half, y - 0.14f, y + 0.02f, 0.03f);
            return;
        }
        var order = new IberianOrder(kind == S.Moorish ? IberianHead.Horseshoe : kind == S.Pointed ? IberianHead.Keel : IberianHead.Round, wall, tint, White, kind == S.Moorish ? Rgb(0.80f, 0.42f, 0.30f) : Mix(skin.Frame, White, 0.4f))
        { Band = m.Near && kind == S.Moorish ? 0.15f : 0, Shaft = kind == S.Piers ? 0 : rail > 0 ? 0.085f : 0.11f, Steps = (1, 3), Plain = rail > 0 };
        int n = Math.Max(1, (int)MathF.Round(wide / ((m.Middle ? 1.35f : 1) * (rail > 0 ? 2.1f : 2.6f))));
        float bay = wide / n, spring = Math.Max(foot + 0.5f, top - 0.42f - bay * (kind == S.Pointed ? 0.68f : kind == S.Moorish ? 0.62f : 0.5f));
        IberianArcade(m, f, -half, half, foot, spring, top, n, thick, order, 0, left && right ? thick : 0);
        if (rail <= 0) return;
        m.Quad(wall, tint, f.At(-half, y), f.At(half, y), f.At(half, foot), f.At(-half, foot));
        m.Quad(wall, dim, f.At(right ? half + thick : half, y, -thick), f.At(left ? -half - thick : -half, y, -thick), f.At(left ? -half - thick : -half, foot, -thick), f.At(right ? half + thick : half, foot, -thick));
        m.Slab(f, KitMaterial.Ashlar, IberianMarble, -half + 0.012f + 0.05f * (side % 2), half - 0.012f - 0.05f * (side % 2), foot - 0.08f, foot + 0.02f, 0.04f, default, -thick - 0.02f);
    }

    /// <summary>A well with a beam over it for the rope.</summary>
    private static void IberianWell(Mason m, float x, float z, float y, uint stone, uint oak)
    {
        if (m.Far) { m.Block(KitMaterial.Ashlar, stone, x, y, z, 1.1f, 0.85f, 1.1f); return; }
        m.Lathe(KitMaterial.Ashlar, stone, x, z, m.Pick(9, 6, 4), [new(0.66f, y), new(0.62f, y + 0.85f), new(0.45f, y + 0.85f), new(0.45f, y + 0.3f), new(0.02f, y + 0.3f)]);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x + s * 0.6f, y, z, 0.12f, 2.1f, 0.12f);
        m.Beam(KitMaterial.Timber, oak, new(x - 0.75f, y + 2.12f, z), new(x + 0.75f, y + 2.12f, z), 0.13f, 0.13f);
        if (!m.Near) return;
        m.Beam(KitMaterial.Rope, White, new(x, y + 2.06f, z), new(x, y + 1.15f, z), 0.03f, 0.03f, false);
        m.Lathe(KitMaterial.Planks, oak, x, z, 7, [new(0.02f, y + 0.9f), new(0.12f, y + 0.9f), new(0.15f, y + 1.18f), new(0.02f, y + 1.14f)]);
    }

    /// <summary>What a court is for besides light.</summary>
    /// <param name="kind">0 a tree and hedges, 1 a long pool, 2 a well, 3 a fountain, 4 a vine over tables and jars, 5 two orange trees.</param>
    private static void IberianInCourt(Mason m, Vector4 c, int kind, uint stone, uint oak, uint dye)
    {
        float x = (c.X + c.Z) / 2, z = (c.Y + c.W) / 2, w = c.Z - c.X, d = c.W - c.Y;
        const float y = 0.04f;
        switch (kind)
        {
            case 0:
                IberianTree(m, x, z, y, 4.6f);
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianHedge(m, x + s * w * 0.28f - 0.3f, x + s * w * 0.28f + 0.3f, z - d * 0.24f, z + d * 0.24f, y, 0.6f);
                break;
            case 1:
                IberianPool(m, x - 0.8f, x + 0.8f, z - d * 0.3f, z + d * 0.3f, y);
                if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianHedge(m, x + s * 1.75f - 0.3f, x + s * 1.75f + 0.3f, z - d * 0.3f, z + d * 0.3f, y, 0.55f);
                break;
            case 2:
                IberianWell(m, x - w * 0.12f, z, y, stone, oak);
                IberianTree(m, x + w * 0.27f, z - d * 0.2f, y, 3.6f);
                break;
            case 3:
                if (m.Far) { m.Block(KitMaterial.Ashlar, stone, x, y, z, 1.7f, 0.6f, 1.7f); break; }
                m.Lathe(KitMaterial.Ashlar, stone, x, z, 8, [new(1.35f, y), new(1.35f, y + 0.5f), new(1.12f, y + 0.5f), new(1.12f, y + 0.32f)], false, 0.5f);
                m.Lathe(KitMaterial.Glass, IberianWater, x, z, 8, [new(1.13f, y + 0.36f), new(0.01f, y + 0.37f)], false, 0.5f);
                m.Lathe(KitMaterial.Plaster, IberianMarble, x, z, m.Pick(8, 5, 4), [new(0.16f, y + 0.3f), new(0.12f, y + 1.0f), new(0.5f, y + 1.18f), new(0.02f, y + 1.1f)]);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { IberianPlant(m, x + s * w * 0.4f, z + d * 0.4f, y, 0.2f, dye); IberianPlant(m, x + s * w * 0.4f, z - d * 0.4f, y, 0.2f, dye); }
                break;
            case 4:
                IberianArbour(m, c.X + 0.3f, x + w * 0.1f, z - d * 0.32f, z + d * 0.32f, 2.5f, oak, true);
                if (!m.Far) m.Block(KitMaterial.Planks, oak, x - w * 0.2f, y + 0.66f, z, 0.9f, 0.08f, 2.0f, Sides.None);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x - w * 0.2f, y, z + s * 0.75f, 0.6f, 0.66f, 0.1f, Sides.Bottom | Sides.Top);
                for (int i = 0; i < 4; i++) IberianJar(m, c.Z - 0.45f, z - d * 0.3f + i * 0.72f, y, 0.3f, 0.95f, Rgb(0.88f, 0.60f, 0.42f));
                break;
            default:
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianTree(m, x + s * w * 0.24f, z + s * d * 0.18f, y, 3.4f);
                IberianWell(m, x, z, y, stone, oak);
                break;
        }
    }

    // ---- The great house ----------------------------------------------------------------------------

    /// <param name="Gate">0 a horseshoe, 1 a round arch, 2 a pointed one.</param>
    /// <param name="Wings">0 as high as the front, 1 low with terraces on them, 2 one only, and a garden wall on the other side.</param>
    /// <param name="Tail">The part at the back: 0 as high as the front, 1 low.</param>
    /// <param name="Tower">0 none, 1 a room above the corner of the front, 2 an open one, 3 a high tower.</param>
    private readonly record struct IberianCourtCard(C Low, C High, R Crest, int Clay, int Gate, U Upper, int Wings, int Tail, S Round, S Above, int Plant, int Tower);

    private static readonly IberianCourtCard[] IberianCourtPack =
    [
        new(C.White, C.White, R.Eaves, 0, 0, U.Balconies, 0, 1, S.Moorish, S.Posts, 1, 2),
        new(C.Gold, C.Gold, R.Arches, 0, 1, U.Balconies, 0, 0, S.Piers, S.Piers, 2, 0),
        new(C.Toledo, C.Toledo, R.Eaves, 1, 2, U.Windows, 2, 1, S.Posts, S.Posts, 2, 3),
        new(C.Ochre, C.Ochre, R.Terrace, 0, 0, U.Box, 1, 0, S.Moorish, S.None, 3, 1),
        new(C.Brick, C.Brick, R.Posts, 0, 0, U.Twins, 0, 1, S.Pointed, S.Posts, 0, 0),
        new(C.White, C.White, R.Terrace, 2, 1, U.Long, 1, 1, S.Columns, S.None, 5, 2),
        new(C.Gold, C.Gold, R.Eaves, 4, 2, U.Twins, 0, 0, S.Moorish, S.Posts, 2, 1),
        new(C.Rubble, C.White, R.Eaves, 3, 1, U.Corridor, 2, 1, S.Posts, S.Posts, 4, 0),
        new(C.Oxblood, C.Oxblood, R.Eaves, 2, 1, U.Shutters, 0, 1, S.Piers, S.None, 5, 1),
        new(C.Earth, C.Earth, R.Merlons, 0, 0, U.Twins, 1, 0, S.Moorish, S.Posts, 1, 0),
        new(C.Rose, C.Rose, R.Arches, 1, 1, U.Balconies, 2, 0, S.Columns, S.Piers, 0, 2),
        new(C.Rubble, C.Studs, R.Eaves, 1, 1, U.Windows, 0, 1, S.Posts, S.Posts, 4, 0)
    ];

    private static KitMesh IberianCourtyardHouse(int seed, int lod)
    {
        const float hw = 8.38f, z0 = -9.85f, z1 = 9.75f;
        var rng = new Rng(seed * 17 + 9);
        var m = new Mason("iberian courtyard house", seed, lod);
        IberianCourtCard card = IberianCourtPack[(seed & 0x7fffffff) % IberianCourtPack.Length];
        float side = Chance(rng, 0.5f) ? 1 : -1;
        IberianSkin low = IberianCoated(card.Low, rng), high = card.High == card.Low ? low : IberianCoated(card.High, rng);
        // Inside it is whitewashed whatever it is outside, unless the stone was dear.
        IberianSkin inside = card.Low is C.Gold or C.Brick ? low with { Quoins = false } : IberianCoated(C.White, rng) with { Quoins = false };
        IberianCover cover = IberianCover.Of(card.Clay, rng);
        uint oak = Oak(rng), paint = IberianPaint(rng), dye = Dye(rng), stone = Mix(IberianGold(rng), White, 0.5f);
        int extra = rng.NextInt(6);
        bool one = card.Wings == 2, flat = card.Crest is R.Terrace or R.Merlons, loft = card.Crest is R.Posts or R.Arches, high0 = card.Wings == 0;
        float ground = Draw(rng, 3.9f, 4.3f), upper = Draw(rng, 3.3f, 3.6f), attic = ground + upper, eaves = attic + (loft ? 2.1f : flat ? 1.1f : 0.35f);
        float zf = z1 - 5.7f, zb = z0 + 4.4f, cw = Draw(rng, 3.7f, 4.1f);
        Vector4 c = one ? side > 0 ? new(-hw + 0.3f, zb, 3.4f, zf) : new(-3.4f, zb, hw - 0.3f, zf) : new(-cw, zb, cw, zf);
        const float deep = 1.7f;

        // ---- The part on the street, with the gate in it.
        var face = new IberianBody(-hw, hw, zf, z1, eaves)
        {
            Top = card.Crest switch { R.Terrace => IberianCap.Flat, R.Merlons => IberianCap.Merlons, _ => IberianCap.Eaves }, Rise = 5.7f / 2 * 0.40f, Split = card.Low != card.High ? ground - 0.05f : 0, Below = low, Above = high,
            Cover = cover, Oak = oak, Floors = [ground, attic + (loft ? 0.02f : 0)], Hidden = Sides.Back, Sill = loft ? attic + 0.85f : 0, Skirt = Draw(rng, 0.9f, 1.2f), Paving = KitMaterial.Plaster, PavingTint = Rgb(0.94f, 0.88f, 0.80f)
        };
        var front = new IberianFront(m, face, oak, paint, 14);
        float gx = card.Gate == 1 && one ? side * 1.2f : (extra % 3 - 1) * 1.1f, gw = 2.3f, gh = 3.1f;
        bool painted = card.Gate != 1 && !m.Near;
        uint field = extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f);
        var portal = new IberianPortal(gx, 0, gw, gh, Fill.Open, new IberianOrder(card.Gate == 2 ? IberianHead.Keel : IberianHead.Horseshoe, low.Wall, low.Tint, White, card.Gate == 2 ? Mix(stone, White, 0.2f) : Rgb(0.78f, 0.38f, 0.28f)) { Band = 0.4f, Steps = (1, 5) }) { Margin = 0.2f, Alfiz = 0.16f, Frame = stone, FieldTint = card.Gate == 2 ? stone : field, Field = card.Gate == 2 ? KitMaterial.Ashlar : KitMaterial.Plaster };
        if (card.Gate == 1)
        {
            front.Holes.Add(new Opening(gx, 0, gw, gh, Head.Round, m.Far ? Fill.Dark : Fill.Open) { Depth = 0.5f, Frame = 0.5f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Landmark = m.Far });
            front.Taken.Add(front.Holes[^1]);
        }
        else
        {
            front.Taken.Add(portal.Hole);
            if (m.Near) front.Holes.Add(portal.Hole);
            front.Later(() => IberianGate(m, front.Plane(0), portal));
        }
        front.Shut(gx - gw / 2 - 0.9f, 0, gx + gw / 2 + 0.9f, 3);
        float[] at = [-6.9f, -4.4f, 4.4f, 6.9f];
        for (int i = 0; i < 4; i++)
        {
            float x = at[i] + gx * 0.3f;
            if (i == (side > 0 ? 3 : 0) && card.Low != C.Gold) front.Shop(x, 1.9f, (IberianTrade)(1 + rng.NextInt(9)), dye, extra % 3, card.Gate != 2);
            else front.Window(x, 1.45f, 0.95f, 1.35f, false, true);
        }
        if (card.Upper is U.Balconies or U.Twins or U.Shutters)
        {
            // Over the gate hang the arms, and the windows keep clear of them.
            front.Later(() => IberianArms(m, front.Plane(ground), gx, ground + upper * 0.5f, 1.0f, stone, dye));
            front.Shut(gx - 0.9f, ground, gx + 0.9f, attic);
        }
        IberianStorey(front, card.Upper, 1, ground, upper, 2 * hw, 6, side, paint, oak, extra % 2 == 0, cover.Clay, extra, false, true);
        IberianSolanaOver(m, front, face, loft, card.Crest == R.Arches, attic, eaves, oak, true, false);
        List<Opening> Beside(int s, float to)
        {
            var holes = new List<Opening>();
            if (s % 2 == 1) for (int i = 0; i < 2; i++) holes.Add(high.Glass((i * 2 - 1) * 1.4f, ground + 1.2f, 0.6f, 0.9f));
            return holes;
        }
        IberianRaise(m, face, s => s == 0 ? front.Holes : Beside(s, eaves));
        front.Trim();
        IberianAge(m, front, face, face, extra | 1, 2 * hw, side, ground, paint, false);

        // ---- The passage, open from the street to the court.
        float zi = zf + (card.Round != S.None ? deep : 0), ph = gh + 0.35f, arch = card.Gate == 1 ? gw / 2 : portal.Radius, pw = arch + 0.2f;
        if (!m.Far && !painted)
        {
            uint dim = Times(inside.Tint, 0.8f);
            m.Quad(KitMaterial.Plaster, dim, new(gx - pw, 0, z1 - 0.5f), new(gx - pw, 0, zi + 0.4f), new(gx - pw, ph, zi + 0.4f), new(gx - pw, ph, z1 - 0.5f));
            m.Quad(KitMaterial.Plaster, dim, new(gx + pw, 0, zi + 0.4f), new(gx + pw, 0, z1 - 0.5f), new(gx + pw, ph, z1 - 0.5f), new(gx + pw, ph, zi + 0.4f));
            m.Quad(KitMaterial.Planks, Times(oak, 0.7f), new(gx - pw, ph, zi + 0.4f), new(gx + pw, ph, zi + 0.4f), new(gx + pw, ph, z1 - 0.5f), new(gx - pw, ph, z1 - 0.5f), Vector3.UnitX);
            Facade inner = new(new(gx, 0, z1 - 0.5f), -Vector3.UnitX);
            // The back of the front wall round the arch.
            var mouth = card.Gate == 1 ? new IberianPortal(0, 0, gw, gh, Fill.Open, new IberianOrder(IberianHead.Round, low.Wall, dim, White, White) { Band = 0, Steps = (2, 3) }) : portal;
            var curve = new IberianCurve(mouth.Order, mouth.Reach, mouth.Spring, mouth.Order.Steps.Low, mouth.Order.Steps.High, false);
            IberianSpandrels(m, inner, 0, pw, ph, curve.Inner, curve.Centre, KitMaterial.Plaster, dim);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Quad(KitMaterial.Plaster, dim, inner.At(s > 0 ? curve.Neck : -pw, 0), inner.At(s > 0 ? pw : -curve.Neck, 0), inner.At(s > 0 ? pw : -curve.Neck, mouth.Spring), inner.At(s > 0 ? curve.Neck : -pw, mouth.Spring));
            // And that of the wall to the court, round a hole with a flat head.
            Facade outer = new(new(gx, 0, zi + 0.4f), Vector3.UnitX);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Quad(KitMaterial.Plaster, dim, outer.At(s > 0 ? gw / 2 : -pw, 0), outer.At(s > 0 ? pw : -gw / 2, 0), outer.At(s > 0 ? pw : -gw / 2, ph), outer.At(s > 0 ? gw / 2 : -pw, ph));
            m.Quad(KitMaterial.Plaster, dim, outer.At(-gw / 2, gh - 0.3f), outer.At(gw / 2, gh - 0.3f), outer.At(gw / 2, ph), outer.At(-gw / 2, ph));
        }

        // ---- The wings and the back.
        IberianSkin plain = (card.High == C.Studs ? inside : high) with { Quoins = false, Bands = false, Earth = false, Skirt = 0 };
        float wings = high0 || one ? attic + 0.35f : ground + 0.9f, tail = card.Tail == 0 ? attic + 0.35f : ground + 0.35f;
        for (int s = -1; s <= 1; s += 2)
        {
            float a = s < 0 ? -hw : c.Z, b = s < 0 ? c.X : hw;
            if (one && s != side)
            {
                // A garden wall, and the neighbour behind it.
                Facade g = Facade.Around(s > 0 ? 1 : 3, -hw, hw, zb, zf);
                float half = (zf - zb) / 2;
                m.Quad(plain.Wall, plain.Tint, g.At(-half, 0), g.At(half, 0), g.At(half, 3), g.At(-half, 3));
                m.Quad(plain.Wall, Times(plain.Tint, 0.92f), g.At(half, 0, -0.3f), g.At(-half, 0, -0.3f), g.At(-half, 3, -0.3f), g.At(half, 3, -0.3f));
                m.Quad(KitMaterial.RoofTile, cover.Clay, g.At(-half, 3), g.At(half, 3), g.At(half, 3, -0.3f), g.At(-half, 3, -0.3f), g.Out);
                continue;
            }
            bool terrace = card.Wings == 1;
            float rise = terrace ? 0 : (b - a) * 0.30f, outer = s < 0 ? a : b;
            IberianRaise(m, new IberianBody(a, b, zb, zf, wings) { Top = terrace ? IberianCap.Flat : s < 0 ? IberianCap.Right : IberianCap.Left, Rise = rise, Above = plain, Cover = cover, Oak = oak, Eave = 0.34f, Parapet = 0.88f, Hidden = (s < 0 ? Sides.Right : Sides.Left) | Sides.Front | Sides.Back, Party = s < 0 ? Sides.Left : Sides.Right },
                k => k == (s < 0 ? 3 : 1) ? [plain.Glass(1.2f, wings - 1.9f, 0.6f, 0.8f)] : []);
            // Over a lower wing the house goes on, before and behind.
            float deck = !terrace || m.Far ? wings : wings - 0.88f;
            if (eaves > deck + 0.1f) m.Quad(plain.Wall, plain.Tint, new(b, deck, zf), new(a, deck, zf), new(a, eaves, zf), new(b, eaves, zf));
            if (wings > tail + 0.1f) m.Quad(plain.Wall, plain.Tint, new(b, tail, zb), new(a, tail, zb), new(a, wings, zb), new(b, wings, zb));
            if (!terrace)
            {
                // The ends of its roof stand over those of its neighbours.
                Vector3 up = new(outer, wings + rise, 0), fore = new(0, 0, zf - 0.005f), rear = new(0, 0, zb + 0.005f), p = new(a, wings, 0), q = new(b, wings, 0);
                if (eaves < wings + rise) m.Poly(plain.Wall, plain.Tint, [p + fore, q + fore, up + fore]);
                m.Poly(plain.Wall, plain.Tint, [q + rear, p + rear, up + rear]);
            }
            if (tail > deck + 0.1f) m.Quad(plain.Wall, plain.Tint, new(a, deck, zb), new(b, deck, zb), new(b, tail, zb), new(a, tail, zb));
        }
        IberianRaise(m, new IberianBody(-hw, hw, z0, zb, tail) { Top = IberianCap.Shed, Rise = 4.4f * 0.32f, Above = plain, Cover = cover, Oak = oak, Hidden = Sides.Front, Sag = 0.1f },
            k => k == 2 ? [plain.Door(-side * 5, 1.5f, 2.4f, Head.Round, paint), plain.Glass(side * 4.5f, 1.4f, 0.7f, 0.9f), plain.Glass(1.0f, tail - 1.8f, 0.7f, 0.9f)] : []);

        if (eaves > attic + 0.36f) m.Quad(plain.Wall, plain.Tint, new(c.Z, attic + 0.35f, zf), new(c.X, attic + 0.35f, zf), new(c.X, eaves, zf), new(c.Z, eaves, zf));
        if (one)
        {
            // Beyond the garden wall the strip as wide as it is thick.
            float a = side > 0 ? -hw : c.Z, b = side > 0 ? c.X : hw;
            m.Quad(plain.Wall, plain.Tint, new(b, 0, zf), new(a, 0, zf), new(a, eaves, zf), new(b, eaves, zf));
            m.Quad(plain.Wall, plain.Tint, new(a, 0, zb), new(b, 0, zb), new(b, tail, zb), new(a, tail, zb));
        }

        // ---- The court: the street side first, then round to the right.
        bool[] ring = [card.Round != S.None, card.Round != S.None && !one && card.Plant != 2, card.Round != S.None, card.Round != S.None && !one && card.Plant != 2];
        for (int s = 0; s < 4; s++)
        {
            if (one && s == (side > 0 ? 3 : 1)) continue;
            var (_, wide) = IberianInside(s, c);
            bool l = ring[(s + 1) % 4], r = ring[(s + 3) % 4], back = s == 2;
            float to = s == 0 ? attic + 0.35f : back ? tail : wings, mid = (c.X + c.Z) / 2;
            var doors = new List<Opening>();
            // Seen from the court, what is to the right in the street is to the left.
            if (s == 0) { if (!painted) doors.Add(new Opening(mid - gx, 0, gw, gh - 0.3f, Head.Flat, m.Far ? Fill.Dark : Fill.Open) { Depth = 0.4f, Frame = 0.3f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone }); doors.Add(inside.Glass(wide * (mid > gx ? -0.36f : 0.36f), 1.2f, 0.8f, 1.1f)); }
            else { doors.Add(inside.Door(-wide * 0.22f, 1.1f, 2.3f, Head.Round, paint)); doors.Add(inside.Glass(wide * 0.24f, 1.1f, 0.9f, 1.2f)); }
            bool two = to > ground + 2;
            bool under = ring[s] && !two;
            if (under)
            {
                // Over the gallery the wall goes on, up to the eaves or as a parapet.
                Facade f = IberianInside(s, c).Item1;
                m.Quad(inside.Wall, inside.Tint, f.At(-wide / 2, ground), f.At(wide / 2, ground), f.At(wide / 2, to), f.At(-wide / 2, to));
            }
            IberianCourtSide(m, c, s, 0, two || under ? ground : to, ring[s] ? card.Round : S.None, inside, oak, doors, deep, ring[s] && l, ring[s] && r);
            if (!two) continue;
            S over = card.Above != S.None && (s == 0 || high0 || back) ? card.Above : S.None;
            bool Two(int k) => k % 4 == 0 || (k % 4 == 2 ? card.Tail == 0 : high0) && !(one && k % 4 == (side > 0 ? 3 : 1));
            var lights = new List<Opening> { inside.Glass(-wide * 0.27f, ground + 0.95f, 0.85f, 1.3f), inside.Door(wide * 0.15f, 0.95f, 2.1f, Head.Flat, paint) with { Y = ground + 0.02f } };
            if (over == S.None) lights = [inside.Glass(-wide * 0.27f, ground + 0.95f, 0.85f, 1.3f), inside.Glass(wide * 0.2f, ground + 0.95f, 0.85f, 1.3f)];
            IberianCourtSide(m, c, s, ground, to, over, inside, oak, lights, deep, over != S.None && Two(s + 1), over != S.None && Two(s + 3), 0.95f);
        }
        if (card.Plant == 2 && !one)
            for (int s = 1; s < 4; s += 2)
            {
                if (s != (side > 0 ? 1 : 3)) continue;
                var (f, wide) = IberianInside(s, c);
                IberianStair(m, f, s == 1 ? wide / 2 - 0.4f : 0.4f - wide / 2, s == 1 ? wide / 2 - 5.2f : 5.2f - wide / 2, ground, 1.3f, 1.0f, inside.Wall, inside.Tint);
            }
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.96f, 0.88f), new(-hw + 0.3f, 0.04f, zf + 2), new(hw - 0.3f, 0.04f, zf + 2), new(hw - 0.3f, 0.04f, zb - 2), new(-hw + 0.3f, 0.04f, zb - 2));
        IberianInCourt(m, c, card.Plant, stone, oak, dye);

        // ---- Over the roofs.
        uint lime = high.Wall == KitMaterial.Plaster && high.Studs == 0 ? high.Tint : Rgb(1, 0.96f, 0.88f);
        float tw = 4.3f, ta = side > 0 ? hw - tw - 0.02f : -hw + 0.02f;
        IberianSkin upon = high with { Quoins = false, Bands = high.Bands };
        if (card.Tower == 2) IberianLookout(m, ta, ta + tw, zf + 0.7f, z1 - 0.02f, eaves - (flat && !m.Far ? 0.95f : 0), eaves + 2.4f, upon with { Bands = false }, cover, oak, extra % 2 == 0, 0.0f);
        else if (card.Tower > 0)
        {
            float th = eaves + (card.Tower == 3 ? 5.6f : 2.9f);
            var tower = new IberianBody(ta, ta + tw, zf + 0.7f, z1 - 0.02f, th) { Foot = eaves - (flat && !m.Far ? 0.95f : 0), Top = card.Tower == 3 && card.Low != C.Gold ? IberianCap.Merlons : IberianCap.Hip, Rise = 1.1f, Eave = 0.01f, Above = upon, Cover = cover, Oak = oak, Skirt = 0, Floors = card.Tower == 3 ? [eaves + 2.8f] : [] };
            var room = new IberianFront(m, tower, oak, paint, 3);
            for (float y = eaves + 0.55f; y < th - 1.5f; y += 2.8f) if (card.Tower == 3 && y < eaves + 1) room.Slit(0, y + 0.3f, 0.45f, 0.9f, Head.Round); else if (card.Upper == U.Twins || extra % 2 == 0) room.Twin(0, y, 1.7f, 1.5f); else { room.Window(-0.9f, y, 0.8f, 1.2f); room.Window(0.9f, y, 0.8f, 1.2f); }
            IberianRaise(m, tower, s => s == 0 ? room.Holes : [upon.Glass(0, th - 2.2f, 0.7f, 1.2f, Head.Round)]);
            room.Trim();
        }
        if (flat) IberianStairHead(m, -side * 6 - 1, -side * 6 + 1.2f, zf + 0.02f, zf + 2.6f, face.High, face.Deck, high, cover, paint);
        if (flat && card.Crest == R.Terrace) IberianOnTerrace(m, -5, 3, z1 - 3, z1 - 0.6f, face.Deck, -side, extra, oak, dye);
        IberianSmoke(m, extra % 3, -side * 3.4f, zf + 1.4f, eaves - (flat ? 0.6f : 0), eaves + (flat ? 1.3f : 1.7f), lime, cover.Clay);
        IberianSmoke(m, (extra + 1) % 3, side * 5.6f, z0 + 1.2f, tail + 0.8f, tail + 2.2f, lime, cover.Clay);
        m.Mesh.Footprint = new(8.5f, 10);
        return m.Mesh;
    }
}
