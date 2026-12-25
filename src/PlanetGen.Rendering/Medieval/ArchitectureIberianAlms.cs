// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// Where the old and the poor of a town live by the kindness of a guild: small rooms in a row, and a chapel at their end.
public static partial class Architecture
{
    /// <param name="Plan">0 doors to the street, 1 a porch along the row, 2 two floors with a wooden gallery, 3 a pair of doors under every chimney.</param>
    /// <param name="Chapel">Its walls, and <paramref name="Crown"/> what is on it: 0 a gable with bells, 1 a dome, 2 a small tower.</param>
    private readonly record struct IberianAlmsCard(int Plan, C Coat, C Chapel, int Clay, S Stand, int Crown);

    private static readonly IberianAlmsCard[] IberianAlmsPack =
    [
        new(0, C.White, C.White, 0, S.None, 0),
        new(1, C.Brick, C.Brick, 0, S.Piers, 1),
        new(2, C.White, C.Rubble, 1, S.None, 2),
        new(3, C.Gold, C.Gold, 0, S.None, 0),
        new(1, C.Ochre, C.White, 2, S.Posts, 0),
        new(3, C.Toledo, C.Toledo, 1, S.None, 2),
        new(1, C.White, C.White, 0, S.Moorish, 0),
        new(0, C.Rose, C.White, 3, S.None, 1),
        new(2, C.Rubble, C.Gold, 0, S.None, 0),
        new(1, C.Rubble, C.Rubble, 0, S.Columns, 2)
    ];

    private static KitMesh IberianAlmshouse(int seed, int lod)
    {
        const float hw = 9.8f, z0 = -3.85f, z1 = 3.55f, nave = 5.4f;
        var rng = new Rng(seed * 59 + 13);
        var m = new Mason("iberian almshouse", seed, lod);
        IberianAlmsCard card = IberianAlmsPack[(seed & 0x7fffffff) % IberianAlmsPack.Length];
        IberianMakings of = IberianMakings.Of(card.Coat, card.Coat, card.Clay, rng), holy = IberianMakings.Of(card.Chapel, card.Chapel, card.Clay, rng) with { Cover = of.Cover };
        float way = of.Side;
        IberianSkin skin = of.Low, plain = of.Plain;
        uint stone = Mix(IberianGold(rng), White, 0.6f);
        (float, float) Span(float a, float b) => way > 0 ? (a, b) : (-b, -a);
        var (r0, r1) = Span(-hw, hw - nave);
        var (c0, c1) = Span(hw - nave, hw);
        float wide = r1 - r0, mid = (r0 + r1) / 2;
        Sides outer = way > 0 ? Sides.Left : Sides.Right, inner = way > 0 ? Sides.Right : Sides.Left;
        // The poor sit in the sun, and this is what the bench is for.
        void Bench(float a, float b, float z)
        {
            if (m.Far) return;
            m.Box(KitMaterial.Ashlar, stone, new(a, 0.36f, z), new(b, 0.48f, z + 0.42f), Sides.Back);
            for (int i = 0, n = Math.Max(1, (int)((b - a) / 1.5f)); i <= n; i++) m.Block(KitMaterial.Ashlar, stone, a + 0.2f + (b - a - 0.4f) * i / n, 0, z + 0.2f, 0.26f, 0.36f, 0.34f, Sides.Bottom | Sides.Top);
        }
        void Pots(float x, float z, float y = 0) { foreach (int s in (ReadOnlySpan<int>)[-1, 1]) IberianPlant(m, x + s * 0.72f, z, y, 0.16f, s > 0 ? of.Dye : 0); }
        float[] Rooms(int n) => [.. Enumerable.Range(0, n).Select(i => ((i + 0.5f) / n - 0.5f) * wide)];
        List<Opening> Rear(int n, float y = 1.4f) => [.. Rooms(n).Select(x => m.Middle ? plain.Glass(-x, y, 0.6f, 0.7f) with { Frame = 0 } : plain.Glass(-x, y, 0.6f, 0.7f))];

        float ridge;
        switch (card.Plan)
        {
            case 0:
            {
                var row = new IberianBody(r0, r1, z0, z1 - 0.7f, 3.1f) { Top = IberianCap.Eaves, Rise = 1.45f, Above = skin, Cover = of.Cover, Oak = of.Oak, Party = outer, Hidden = inner, Sag = 0.14f };
                var front = new IberianFront(m, row, of.Oak, of.Paint, 4);
                float[] rooms = Rooms(5);
                for (int i = 0; i < 5; i++)
                {
                    float x = rooms[i];
                    front.Door(x - 0.55f, 0.92f, 2.0f, i % 2 == 0 ? Head.Flat : Head.Round);
                    front.Window(x + 0.75f, 1.25f, 0.65f, 0.8f, i % 2 == 0, i % 2 == 1);
                    if (i < 4) Bench(row.Middle + x + 0.35f, row.Middle + x + 1.5f, row.Z1);
                }
                IberianRaise(m, row, s => s == 0 ? front.Holes : s == 2 ? Rear(5) : []);
                front.Trim();
                if (m.Near) Pots(row.Middle + rooms[2] - 0.55f, row.Z1 + 0.25f);
                foreach (int i in (ReadOnlySpan<int>)[0, 2, 4]) IberianStack(m, of, row, row.Middle + rooms[i] + 0.4f, row.Z0 + 2.2f, of.Extra % 2 == 0 ? 1 : 0);
                ridge = row.Peak;
                break;
            }
            case 1:
            {
                IberianBody row = IberianHouseOn(m, of, new(r0, r1, z0, z1, 1, 3.0f, 0, R.Eaves, null, U.Slits) { Bare = true, Kept = 0, Party = outer, Hidden = inner, Open = new(card.Stand, r0, r1, 2.2f, card.Stand == S.Moorish ? 4 : 5), Slope = 0.36f }, inside: rear =>
                {
                    foreach (float x in Rooms(5)) { rear.Door(x - 0.44f, 0.92f, 2.0f, Head.Flat); rear.Add(plain.Glass(x + 0.78f, 1.2f, 0.58f, 0.8f) with { Frame = m.Middle ? 0 : 0.13f, Sill = m.Near }); }
                }, more: s => s == 2 ? Rear(5) : []);
                Bench(row.Middle - 0.4f, row.Middle + 1.3f, z1 - 2.2f + 0.02f);
                Bench(row.Middle + 5.3f, row.Middle + 6.7f, z1 - 2.2f + 0.02f);
                foreach (int i in (ReadOnlySpan<int>)[0, 2, 4]) IberianStack(m, of, row, row.Middle + Rooms(5)[i] + 0.3f, row.Z0 + 1.8f, of.Extra % 2);
                ridge = row.Peak;
                break;
            }
            case 2:
            {
                // Those who can still climb live upstairs.
                var row = new IberianBody(r0, r1, z0, z1 - 0.8f, 5.6f) { Top = IberianCap.Eaves, Rise = 1.35f, Eave = 0.5f, Above = skin, Cover = of.Cover, Oak = of.Oak, Party = outer, Floors = [2.75f], Sag = 0.12f };
                var front = new IberianFront(m, row, of.Oak, of.Paint, 4);
                float[] rooms = Rooms(5);
                for (int k = 0; k < 2; k++)
                    foreach (float x in rooms) { front.Door(x - 0.5f, 0.9f, 1.95f, Head.Flat, 2.75f * k); front.Window(x + 0.72f, 2.75f * k + 1.15f, 0.62f, 0.8f, k == 0); }
                front.Corridor(-wide / 2 + 0.02f, wide / 2 - 0.02f, 2.69f, 5.35f, false, true, 0.95f);
                IberianRaise(m, row, s => s == 0 ? front.Holes : s == 2 ? [.. Rear(5), .. Rear(5, 4.0f)] : []);
                front.Trim();
                Bench(row.Middle + 0.1f, row.Middle + 1.7f, row.Z1);
                if (m.Near) IberianWashing(m, new(row.Middle - way * 1.9f, 4.65f, row.Z1 + 0.86f), new(row.Middle - way * 5.0f, 4.65f, row.Z1 + 0.86f), of.Dye, 4);
                foreach (int i in (ReadOnlySpan<int>)[1, 3]) IberianStack(m, of, row, row.Middle + rooms[i] + 0.3f, row.Z0 + 2.0f, of.Extra % 2);
                ridge = row.Peak;
                break;
            }
            default:
            {
                // Two rooms to a chimney, and it stands in the front, where the giver of it can be seen.
                var row = new IberianBody(r0, r1, z0, z1 - 0.75f, 3.3f) { Top = IberianCap.Eaves, Rise = 1.75f, Above = skin, Cover = of.Cover, Oak = of.Oak, Party = outer, Hidden = inner };
                var front = new IberianFront(m, row, of.Oak, of.Paint, 3);
                float each = wide / 3;
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * each;
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { front.Door(x + s * 1.02f, 0.9f, 2.0f, card.Coat == C.Gold ? Head.Pointed : Head.Round); front.Slit(x + s * 2.06f, 1.35f, 0.36f, 0.8f, card.Coat == C.Gold ? Head.Pointed : Head.Round); }
                }
                IberianRaise(m, row, s => s == 0 ? front.Holes : s == 2 ? Rear(6) : []);
                front.Trim();
                for (int i = 0; i < 3; i++)
                {
                    float x = row.Middle + (i - 1) * each, top = row.Peak + 1.1f, z = row.Z1 + 0.2f;
                    KitMaterial wall = skin.Wall == KitMaterial.Rubble ? KitMaterial.Brick : skin.Wall;
                    uint tint = skin.Wall == KitMaterial.Rubble ? Rgb(1, 0.92f, 0.84f) : skin.Tint;
                    m.Block(wall, tint, x, 0, z, 0.98f, m.Far ? top : 3.6f, 0.5f, Sides.Bottom | Sides.Back | (m.Far ? 0 : Sides.Top));
                    m.Anchor("chimney", new(x, top + 0.3f, z), Vector3.UnitY);
                    if (m.Far) { m.Quad(wall, tint, new(x + 0.49f, 2.5f, z - 0.25f), new(x - 0.49f, 2.5f, z - 0.25f), new(x - 0.49f, top, z - 0.25f), new(x + 0.49f, top, z - 0.25f)); continue; }
                    m.Taper(KitMaterial.Ashlar, stone, x, 3.6f, z - 0.06f, 0.98f, 0.62f, 0.66f, 0.5f, 0.45f, false);
                    m.Block(wall, tint, x, 4.05f, z - 0.06f, 0.66f, top - 4.05f, 0.5f);
                    m.Block(KitMaterial.Ashlar, stone, x, top, z - 0.06f, 0.86f, 0.14f, 0.7f, Sides.None);
                    if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Lathe(KitMaterial.Plaster, Rgb(0.84f, 0.52f, 0.38f), x + s * 0.17f, z - 0.06f, 7, [new(0.13f, top + 0.13f), new(0.1f, top + 0.55f), new(0.06f, top + 0.55f), new(0.05f, top + 0.4f), new(0.01f, top + 0.4f)]);
                    if (i < 2) Bench(x + each / 2 - 0.6f, x + each / 2 + 0.6f, row.Z1);
                }
                ridge = row.Peak;
                break;
            }
        }

        // ---- The chapel, higher than the row, its gable to the street.
        bool dome = card.Crown == 1;
        float eaves = Math.Max(5.0f, ridge + (dome ? 0.3f : -0.1f)), cx = (c0 + c1) / 2, face = z1 + (card.Plan == 1 ? 0 : -0.35f);
        var chapel = new IberianBody(c0, c1, z0, face, eaves) { Top = dome ? IberianCap.Flat : IberianCap.Gable, Parapet = 0.4f, Rise = 1.45f, Eave = 0.02f, Above = holy.Low, Cover = of.Cover, Oak = of.Oak, Party = way > 0 ? Sides.Right : Sides.Left };
        var gable = new IberianFront(m, chapel, of.Oak, of.Paint, 2);
        if (card.Stand == S.Moorish || card.Chapel == C.White && card.Crown == 0) gable.Moorish(0, 1.45f, 2.7f, Rgb(0.96f, 0.74f, 0.46f), IberianHead.Round);
        else gable.Door(0, 1.5f, 2.7f, card.Chapel is C.Gold or C.Brick ? Head.Pointed : Head.Round);
        gable.Add(gable.Skin(4).Glass(0, eaves - 1.35f, 0.95f, 0.95f, Head.Circle) with { Frame = 0.17f });
        IberianRaise(m, chapel, s => s == 0 ? gable.Holes : s == (way > 0 ? 3 : 1) ? [] : s == 2 ? [holy.Low.Glass(0, 2.6f, 0.7f, 1.5f, Head.Round)] : []);
        gable.Trim();
        uint dressed = Mix(holy.Low.Frame, White, 0.3f);
        // Bells hang a hand behind the gable, whose tiles run on before them.
        Facade bells = new(new(cx, 0, face - 0.08f), Vector3.UnitX);
        switch (card.Crown)
        {
            case 0:
                IberianBellGable(m, bells, 0, chapel.Peak - 0.95f, chapel.Peak + 0.25f, 1.05f, card.Plan == 3 ? 1 : 2, holy.Low.Wall, holy.Low.Tint, dressed, of.Cover.Clay);
                break;
            case 1:
                IberianDome(m, cx, (z0 + face) / 2 - 0.2f, 2.1f, m.Far ? chapel.High : chapel.Deck, 1.5f, holy.Low.Wall, holy.Low.Tint, KitMaterial.RoofTile, of.Cover.Clay, holy.Low.Frame, 0.85f);
                IberianBellGable(m, bells, way * -1.75f, eaves - (m.Far ? 0 : 0.02f), eaves + 0.45f, 0.72f, 1, holy.Low.Wall, holy.Low.Tint, dressed, of.Cover.Clay);
                break;
            default:
            {
                float tx = way > 0 ? c0 + 1.05f : c1 - 1.05f;
                IberianBelfry(m, tx, face - 1.3f, 1.0f, m.Far ? eaves : eaves - 0.2f, eaves + 2.2f, holy, of.Cover);
                break;
            }
        }
        m.Mesh.Footprint = new(10, 4);
        return m.Mesh;
    }

    /// <summary>A small square tower for one bell, open on four sides under a pointed roof.</summary>
    private static void IberianBelfry(Mason m, float x, float z, float half, float foot, float sill, in IberianMakings of, in IberianCover cover)
    {
        IberianSkin skin = of.Low with { Quoins = false };
        IberianRaise(m, new IberianBody(x - half, x + half, z - half, z + half, sill) { Foot = foot, Top = IberianCap.None, Above = skin, Cover = cover, Oak = of.Oak, Skirt = 0 }, _ => []);
        const float high = 1.7f, thick = 0.26f, cheek = 0.42f;
        uint dressed = Mix(skin.Frame, White, 0.3f);
        var order = new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, dressed, dressed) { Ring = KitMaterial.Ashlar, Band = 0.12f, Shaft = 0, Steps = (1, 4) };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            if (m.Far)
            {
                m.Quad(skin.Wall, skin.Tint, f.At(-half, sill), f.At(half, sill), f.At(half, sill + high), f.At(-half, sill + high));
                m.Quad(KitMaterial.Plaster, IberianDark, f.At(-half * 0.5f, sill + 0.1f, 0.03f), f.At(half * 0.5f, sill + 0.1f, 0.03f), f.At(half * 0.5f, sill + high - 0.4f, 0.03f), f.At(-half * 0.5f, sill + high - 0.4f, 0.03f));
                continue;
            }
            IberianArcade(m, f, -half + cheek, half - cheek, sill, sill + 0.85f, sill + high, 1, thick, order, cheek, cheek - thick);
        }
        if (!m.Far)
        {
            m.Quad(KitMaterial.Ashlar, dressed, new(x - half, sill, z + half), new(x + half, sill, z + half), new(x + half, sill, z - half), new(x - half, sill, z - half));
            float lip = sill + 0.45f;
            m.Lathe(KitMaterial.Plaster, Rgb(0.60f, 0.50f, 0.29f), x, z, m.Pick(9, 5, 4), [new(0.02f, lip + 0.05f), new(0.27f, lip + 0.03f), new(0.33f, lip), new(0.21f, lip + 0.3f), new(0.17f, lip + 0.5f), new(0.02f, lip + 0.62f)]);
            if (m.Near) m.Beam(KitMaterial.Timber, White, new(x - half + thick, lip + 0.6f, z), new(x + half - thick, lip + 0.6f, z), 0.13f, 0.13f, false);
        }
        IberianHipped(m, x - half, x + half, z - half, z + half, sill + high, 0.95f, 0.2f, cover, 0.36f);
        Cross(m, x, sill + high + 1.05f, z, 0.9f);
    }
}
