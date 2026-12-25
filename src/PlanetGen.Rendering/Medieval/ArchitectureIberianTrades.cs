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

// Iberian bakers and craftsmen: the house, and before, beside or behind it the work.
public static partial class Architecture
{
    // ---- The bakery ---------------------------------------------------------------------------------

    /// <param name="Plan">0 the oven in the yard, 1 beside the house and open to the street, 2 the oven of a whole quarter under a dome, 3 a house over a porch.</param>
    private readonly record struct IberianBakeCard(int Plan, int Floors, C Low, C High, R Crest, int Clay, U Upper, S Stand = S.None);

    private static readonly IberianBakeCard[] IberianBakePack =
    [
        new(1, 2, C.White, C.White, R.Eaves, 0, U.Balconies),
        new(3, 2, C.Rubble, C.Ochre, R.Posts, 1, U.Shutters, S.Piers),
        new(2, 1, C.White, C.White, R.Terrace, 0, U.Slits),
        new(0, 3, C.Toledo, C.Toledo, R.Gable, 0, U.Windows),
        new(1, 2, C.Rose, C.Rose, R.Terrace, 2, U.Box),
        new(2, 1, C.Brick, C.Brick, R.Merlons, 0, U.Slits),
        new(3, 2, C.Gold, C.Studs, R.Eaves, 3, U.Windows, S.Posts),
        new(0, 2, C.White, C.White, R.Arches, 1, U.Long)
    ];

    private static KitMesh IberianBakery(int seed, int lod)
    {
        const float hw = 3.96f, z0 = -4.9f, z1 = 4.7f;
        var rng = new Rng(seed * 31 + 7);
        var m = new Mason("iberian bakery", seed, lod);
        IberianBakeCard card = IberianBakePack[(seed & 0x7fffffff) % IberianBakePack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float ground = Draw(rng, 3.2f, 3.5f), each = Draw(rng, 2.6f, 2.8f), way = of.Side;
        uint clay = Choose(rng, [Rgb(1, 0.96f, 0.88f), Rgb(0.92f, 0.74f, 0.54f), Rgb(0.86f, 0.64f, 0.46f)]);
        const Sides both = Sides.Left | Sides.Right;
        IberianSkin plain = of.Plain;
        List<Opening> Back(int s, params Opening[] at) => s == 2 ? [.. at] : [];
        void Goods(float x, float z, float y)
        {
            CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), x, y, z, 0.3f, 0.42f, KitMaterial.Plaster, Rgb(0.90f, 0.62f, 0.34f), 5);
            CampFullSack(m, Rgb(0.98f, 0.92f, 0.80f), x + way * 0.62f, y, z - 0.1f, 0.27f, 0.8f, false, 0);
        }
        switch (card.Plan)
        {
            case 0:
            {
                // The shop at the street, the oven behind it, its flue against the house.
                const float zb = -0.6f;
                float ox = way * 1.7f, oz = -3.0f;
                IberianBody house = IberianHouseOn(m, of, new(-hw, hw, zb, z1, card.Floors, ground, each, card.Crest, D.Arch, card.Upper) { Kept = 2, Trade = IberianTrade.Baker, Awning = 1, Party = both },
                    more: s => Back(s, plain.Door(way * 1.7f, 1.2f, 2.2f, Head.Round, of.Paint), plain.Glass(-way * 1.4f, ground + 1, 0.7f, 0.9f)));
                IberianStack(m, of, house, way * 3.2f, zb - 0.36f, 2, 0.3f, true);
                IberianOven(m, ox, oz, 1.55f, 0.95f, 0.95f, clay, KitMaterial.Plaster, true);
                // Wood for a month under a roof of its own.
                float a = way > 0 ? -hw : 0.4f, b = way > 0 ? -0.4f : hw;
                IberianTiled(m, new(a, b, z0 + 0.05f, zb, zb, 2.2f, 3.1f, 3.1f) { Eave0 = 0.02f, Open = true }, of.Cover);
                IberianLogs(m, (a + b) / 2, z0 + 1.0f, 0, 13, 6, Rgb(0.9f, 0.76f, 0.62f));
                foreach (float x in (ReadOnlySpan<float>)[a + 0.12f, b - 0.12f]) m.Block(KitMaterial.Timber, of.Oak, x, 0, z0 + 0.2f, 0.16f, 2.2f, 0.16f);
                IberianStack(m, of, house, -way * 3.2f, 1.6f, of.Extra % 2);
                break;
            }
            case 1:
            {
                // Whoever passes sees the fire, and that is the best of signs.
                float cut = way * -0.5f, ox = way * 1.75f, oz = 1.55f;
                float a = way > 0 ? -hw : cut, b = way > 0 ? cut : hw;
                IberianBody house = IberianHouseOn(m, of, new(a, b, z0 + 1.2f, z1, card.Floors, ground, each, card.Crest, null, card.Upper) { Party = way > 0 ? Sides.Left : Sides.Right, Bays = 1, Kept = 0 }, front =>
                {
                    front.Shop(-way * 0.74f, 1.55f, IberianTrade.Baker, of.Dye, 1, of.Extra % 2 == 0);
                    front.Door(way * 1.13f, 0.85f, 2.05f, Head.Round);
                }, more: s => s == 2 ? [plain.Door(0.6f, 0.9f, 2, Head.Flat, of.Paint), plain.Glass(-0.6f, ground + 1, 0.7f, 0.9f)] : s == (way > 0 ? 1 : 3) ? [plain.Glass(way * -1.4f, ground + 1.3f, 0.6f, 0.8f)] : []);
                float c = way > 0 ? cut : -hw, d = way > 0 ? hw : cut;
                IberianOven(m, ox, oz, 1.5f, 0.95f, 1.0f, clay, KitMaterial.Plaster, true);
                IberianSmoke(m, 2, ox + way * 0.2f, oz - 1.5f, 0, house.High + (house.Top == IberianCap.Flat ? 1.3f : house.Rise + 0.6f), of.Lime, of.Cover.Clay);
                // The bakehouse behind it, and a roof over the man at the peel.
                IberianRaise(m, new IberianBody(c, d, z0, oz - 1.65f, 2.7f) { Top = IberianCap.Shed, Rise = 1.0f, Above = plain, Cover = of.Cover, Oak = of.Oak, Party = way > 0 ? Sides.Right : Sides.Left },
                    s => s == 2 && !m.Far ? [plain.Glass(0, 1.3f, 0.8f, 0.7f)] : s == 0 ? [plain.Door(way * 0.9f, 0.85f, 1.9f, Head.Flat, of.Paint) with { Frame = 0.1f }] : []);
                IberianTiled(m, new(c + (way > 0 ? 0.02f : 0), d - (way > 0 ? 0 : 0.02f), oz + 1.45f, z1, oz + 1.45f, 3.1f, 2.55f, 3.1f) { Eave1 = 0.3f, Open = true }, of.Cover);
                if (!m.Far) m.Beam(KitMaterial.Timber, of.Oak, new(c + 0.03f, 2.45f, z1 - 0.12f), new(d - 0.03f, 2.45f, z1 - 0.12f), 0.16f, 0.2f);
                if (!m.Far) m.Beam(KitMaterial.Timber, of.Oak, new(c + 0.03f, 2.98f, oz + 1.6f), new(d - 0.03f, 2.98f, oz + 1.6f), 0.16f, 0.2f);
                foreach (float x in (ReadOnlySpan<float>)[c + 0.12f, d - 0.12f]) { if (m.Far && x * way < 1) continue; m.Block(KitMaterial.Timber, of.Oak, x, 0, z1 - 0.12f, 0.17f, 2.4f, 0.17f, Sides.Bottom | Sides.Top); if (!m.Far) m.Block(KitMaterial.Timber, of.Oak, x, 0, oz + 1.6f, 0.17f, 2.9f, 0.17f); }
                IberianLogs(m, way * 3.2f, 3.7f, 0, 5, 5, Rgb(0.9f, 0.76f, 0.62f));
                if (m.Near) m.Beam(KitMaterial.Planks, Sapwood, new(ox - way * 1.2f, 0.05f, 3.6f), new(ox - way * 1.45f, 2.3f, 3.05f), 0.05f, 0.05f);
                Goods(way * 0.25f, z1 - 0.45f, 0);
                IberianStack(m, of, house, -way * 3.3f, 0.4f, of.Extra % 2);
                break;
            }
            case 2:
            {
                // The oven of the quarter: everybody brings dough and pays with a loaf. The dome over the fire is seen from everywhere.
                IberianBody hall = IberianHouseOn(m, of, new(-hw, hw, z0 + 1.6f, z1 - 0.4f, 1, 4.0f, 0, card.Crest, null, U.Slits) { Party = both, Bare = true }, front =>
                {
                    front.Moorish(0, 1.35f, 2.6f, of.Extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f));
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) front.Shop(s * 2.6f, 1.6f, IberianTrade.Baker, s > 0 ? of.Dye : Rgb(0.92f, 0.72f, 0.30f), s == (int)way ? 1 : 0, true);
                    if (card.Crest == R.Terrace) foreach (int s in (ReadOnlySpan<int>)[-1, 0, 1]) front.Slit(s * 2.4f, 3.35f, 0.36f, 0.42f);
                });
                float cz = (z0 + z1) / 2 + 0.6f, dome = 2.2f, foot = m.Far ? hall.High : hall.Deck;
                IberianStack(m, of, hall, way * 2.9f, z0 + 2.3f, 2, 1.9f);
                m.Block(KitMaterial.Plaster, plain.Wall == KitMaterial.Plaster ? plain.Tint : Rgb(1, 0.95f, 0.86f), 0, foot, cz, 2 * dome + 0.3f, hall.High + 0.35f - foot, 2 * dome + 0.3f);
                IberianVault(m, 0, cz, dome, hall.High + 0.35f, 0.82f, card.Low == C.Brick ? KitMaterial.Brick : KitMaterial.Plaster, card.Low == C.Brick ? Rgb(1, 0.90f, 0.78f) : Rgb(0.98f, 0.96f, 0.90f), 1);
                // Behind it the wood, under a low roof.
                IberianRaise(m, new IberianBody(-hw, hw, z0, z0 + 1.6f, 2.3f) { Top = IberianCap.Shed, Rise = 0.01f, Above = plain, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front, Party = both }, s => s == 2 ? [plain.Door(way, 1.4f, 1.9f, Head.Flat, of.Paint)] : []);
                Goods(-way * 1.25f, z1 - 0.05f, 0);
                break;
            }
            default:
            {
                // Under the porch one waits in the shade until the bread is done.
                const float zb = -2.4f;
                IberianBody house = IberianHouseOn(m, of, new(-hw, hw, zb, z1, card.Floors, ground, each, card.Crest, null, card.Upper) { Party = both, Open = new(card.Stand, -hw, hw, 2.5f, card.Stand == S.Posts ? 3 : 2) }, inside: rear =>
                {
                    rear.Shop(-way * 1.3f, 2.3f, IberianTrade.Baker, of.Dye, 0, true);
                    rear.Door(way * 1.9f, 1.0f, 2.1f, Head.Round);
                }, more: s => Back(s, plain.Glass(way * 2.6f, 1.45f, 0.6f, 0.8f), plain.Glass(-way * 1.4f, ground + 1, 0.7f, 0.9f), plain.Glass(way * 1.4f, ground + 1, 0.7f, 0.9f)));
                IberianStack(m, of, house, way * 1.2f, zb - 0.32f, 2, 0.4f, true);
                // The oven stands out of the back wall like an apse.
                IberianOven(m, way * 1.2f, zb - 0.45f, 1.9f, 1.0f, 0.85f, clay, KitMaterial.Plaster, false);
                IberianLogs(m, -way * 2.3f, zb - 0.6f, 0, 11, 6, Rgb(0.9f, 0.76f, 0.62f));
                Goods(way * 0.6f, z1 - 2.1f, 0.03f);
                Vector3 p = new(-way * 1.3f, ground - 0.02f, z1);
                IberianSign(m, new(p with { Y = 0 }, Vector3.UnitX), 0, ground - 0.05f, IberianTrade.Baker, of.Dye);
                IberianStack(m, of, house, -way * 3.1f, 0.8f, of.Extra % 2);
                break;
            }
        }
        if (card.Plan != 3) IberianSign(m, new(new(0, 0, card.Plan == 2 ? z1 - 0.4f : z1), Vector3.UnitX), card.Plan == 2 ? way * 1.2f : -way * 3.1f, ground - 0.1f, IberianTrade.Baker, of.Dye);
        m.Mesh.Footprint = new(4, 5);
        return m.Mesh;
    }

    /// <summary>A smooth low dome, as over a bath or a public oven, with rows of small holes for light and steam.</summary>
    /// <param name="flat">Its height as a part of its radius.</param>
    /// <param name="rows">Rows of holes near by; 0 for none.</param>
    private static void IberianVault(Mason m, float x, float z, float r, float y, float flat, KitMaterial coat, uint tint, int rows)
    {
        int sides = m.Pick(14, 8, 6), steps = m.Pick(5, 3, 2);
        var cap = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) { float a = QuarterTurn * i / steps; cap[i] = new(Math.Max(0.02f, r * MathF.Cos(a)), y + r * flat * MathF.Sin(a)); }
        m.Lathe(coat, tint, x, z, sides, cap);
        if (!m.Near) return;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < 8 - j * 3; i++)
            {
                // A star of glass in a collar of clay.
                float t = MathF.Tau * (i + 0.5f * j) / (8 - j * 3), a = 0.62f + 0.42f * j;
                Vector3 n = Vector3.Normalize(new(MathF.Sin(t) * MathF.Cos(a) * flat, MathF.Sin(a), MathF.Cos(t) * MathF.Cos(a) * flat)), p = new(x + MathF.Sin(t) * r * MathF.Cos(a), y + r * flat * MathF.Sin(a), z + MathF.Cos(t) * r * MathF.Cos(a));
                m.Beam(KitMaterial.Plaster, Rgb(0.84f, 0.56f, 0.40f), p - n * 0.1f, p + n * 0.1f, 0.24f, 0.24f);
                Vector3 u = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n)) * 0.075f, v = Vector3.Cross(n, u), c = p + n * 0.106f;
                m.Quad(KitMaterial.Glass, White, c - u - v, c + u - v, c + u + v, c - u + v);
            }
        m.Lathe(coat, Times(tint, 0.94f), x, z, 7, [new(0.16f, y + r * flat - 0.04f), new(0.13f, y + r * flat + 0.18f), new(0.01f, y + r * flat + 0.26f)]);
    }

    // ---- The workshop -------------------------------------------------------------------------------

    /// <param name="Plan">0 the ground floor open to the street, 1 a shed on posts before the house, 2 a yard beside it.</param>
    private readonly record struct IberianWorkCard(IberianTrade Trade, int Plan, int Floors, C Low, C High, R Crest, int Clay, U Upper, S Stand);

    private static readonly IberianWorkCard[] IberianWorkPack =
    [
        new(IberianTrade.Weaver, 0, 2, C.White, C.White, R.Posts, 0, U.Windows, S.Posts),
        new(IberianTrade.Dyer, 1, 2, C.Ochre, C.Ochre, R.Terrace, 0, U.Shutters, S.Posts),
        new(IberianTrade.Tanner, 2, 2, C.Rubble, C.Rubble, R.Posts, 1, U.Slits, S.None),
        new(IberianTrade.Potter, 2, 2, C.White, C.White, R.Eaves, 0, U.Balconies, S.None),
        new(IberianTrade.Cooper, 0, 2, C.Toledo, C.White, R.Eaves, 2, U.Corridor, S.Piers),
        new(IberianTrade.Carpenter, 1, 2, C.Rubble, C.Studs, R.Gable, 1, U.Windows, S.Posts),
        new(IberianTrade.Dyer, 0, 2, C.White, C.White, R.Posts, 2, U.Slits, S.Columns),
        new(IberianTrade.Weaver, 2, 3, C.Brick, C.Brick, R.Arches, 0, U.Twins, S.None),
        new(IberianTrade.Potter, 1, 1, C.Adobe, C.Adobe, R.Posts, 2, U.Slits, S.Posts),
        new(IberianTrade.Tanner, 0, 2, C.Gold, C.Oxblood, R.Posts, 3, U.Slits, S.Piers),
        new(IberianTrade.Cooper, 2, 2, C.White, C.White, R.Terrace, 0, U.Box, S.None),
        new(IberianTrade.Carpenter, 0, 3, C.Rubble, C.Nogged, R.Eaves, 0, U.Windows, S.Posts)
    ];

    private static KitMesh IberianWorkshop(int seed, int lod)
    {
        const float hw = 4.7f, z0 = -5.4f, z1 = 5.3f;
        const Sides both = Sides.Left | Sides.Right;
        var rng = new Rng(seed * 37 + 1);
        var m = new Mason("iberian workshop", seed, lod);
        IberianWorkCard card = IberianWorkPack[(seed & 0x7fffffff) % IberianWorkPack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float ground = Draw(rng, 3.3f, 3.6f), each = Draw(rng, 2.6f, 2.8f), way = of.Side;
        IberianSkin plain = of.Plain;
        bool hangs = card.Trade is IberianTrade.Dyer or IberianTrade.Tanner or IberianTrade.Weaver;
        IberianBody house;
        switch (card.Plan)
        {
            case 0:
            {
                // One works in the opening, where the light is, and the street looks on.
                const float zb = z0 + 2.6f;
                float a = way > 0 ? -hw + 2.7f : -hw, b = way > 0 ? hw : hw - 2.7f;
                house = IberianHouseOn(m, of, new(-hw, hw, zb, z1, card.Floors, ground, each, card.Crest, null, card.Upper) { Party = both, Open = new(card.Stand, a, b, 3.3f, 2), Slope = 0.36f }, front =>
                {
                    front.Door(-way * (hw - 1.3f), 1.0f, 2.1f, card.Stand == S.Piers ? Head.Round : Head.Flat);
                }, rear => { rear.Door(way * 0.2f, 0.95f, 2.0f, Head.Flat); rear.Window(way * 2.6f, 1.2f, 0.9f, 0.9f); },
                    s => s == 2 ? [plain.Door(-2, 1.0f, 2.1f, Head.Flat, of.Paint), plain.Glass(1.5f, 1.3f, 0.7f, 0.9f), plain.Glass(-2, ground + 1, 0.7f, 0.9f), plain.Glass(1.8f, ground + 1, 0.7f, 0.9f)] : []);
                IberianCraft(m, of, card.Trade, new(a + 0.3f, z1 - 3.2f, b - 0.3f, z1 - 0.7f), 0.03f, ground);
                IberianSign(m, new(new(0, 0, z1), Vector3.UnitX), -way * 1.9f, ground - 0.25f, card.Trade, of.Dye);
                IberianBehind(m, hw, z0, zb, 1, way, ground, house.High, of.Low, of.Cover, of.Oak, of.Paint, of.Extra);
                break;
            }
            case 1:
            {
                const float mid = 0.3f;
                house = IberianHouseOn(m, of, new(-hw, hw, z0, mid, card.Floors, ground + 0.4f, each, card.Crest, null, card.Upper) { Party = both }, front =>
                {
                    front.Door(way * 0.6f, 1.1f, 2.15f, Head.Flat);
                    front.Window(-way * 2.6f, 1.2f, 0.9f, 1.0f);
                    front.Window(way * 3.2f, 1.2f, 0.9f, 1.0f);
                }, more: s => s == 2 ? [plain.Door(1.6f, 1.0f, 2.1f, Head.Flat, of.Paint), plain.Glass(-1.5f, 1.3f, 0.7f, 0.9f), plain.Glass(1.2f, ground + 1.4f, 0.7f, 0.9f)] : []);
                IberianShed(m, -hw + 0.01f, hw - 0.01f, mid, z1, ground + 0.15f, 2.75f, 4, of, card.Low);
                IberianCraft(m, of, card.Trade, new(-hw + 0.6f, mid + 0.4f, hw - 0.6f, z1 - 0.7f), 0.03f, 2.9f);
                IberianSign(m, new(new(0, 0, z1 - 0.3f), Vector3.UnitX), way * 2.6f, 2.72f, card.Trade, of.Dye);
                break;
            }
            default:
            {
                // The yard: its wall is low enough to look over, and its gate stands open.
                float cut = way * -0.2f, a = way > 0 ? -hw : cut, b = way > 0 ? cut : hw, c = way > 0 ? cut : -hw, d = way > 0 ? hw : cut;
                house = IberianHouseOn(m, of, new(a, b, z0 + 2.0f, z1, card.Floors, ground, each, card.Crest, D.Plain, card.Upper) { Kept = card.Trade == IberianTrade.Potter ? 0 : 1, Party = way > 0 ? Sides.Left : Sides.Right }, more: s =>
                    s == 2 ? [plain.Door(0.8f, 0.95f, 2.0f, Head.Flat, of.Paint), plain.Glass(-0.9f, ground + 1, 0.7f, 0.9f)] : s == (way > 0 ? 1 : 3) ? [plain.Door(way * -1.6f, 1.0f, 2.05f, Head.Flat, of.Paint), plain.Glass(way * 1.0f, 1.2f, 0.9f, 0.9f), plain.Glass(way * -0.6f, ground + 1, 0.7f, 0.9f)] : []);
                IberianFence(m, c, d, z0, z1, 1.75f, (c + d) / 2 - way * 0.3f, 2.1f, plain, of.Cover.Clay, -way * hw, house.Z0);
                IberianShed(m, c + (way > 0 ? 0 : 0.31f), d - (way > 0 ? 0.31f : 0), z0 + 0.31f, z0 + 3.4f, 3.0f, 2.35f, 2, of, null);
                bool kiln = card.Trade == IberianTrade.Potter;
                if (kiln)
                {
                    IberianOven(m, way * 3.0f, 0.4f, 1.15f, 0.5f, 2.3f, Rgb(1, 0.88f, 0.76f), KitMaterial.Brick, true);
                    m.Anchor("chimney", new(way * 3.0f, 3.2f, 0.4f), Vector3.UnitY);
                }
                IberianCraft(m, of, card.Trade, kiln ? new(way > 0 ? 0.3f : -4.1f, z0 + 0.8f, way > 0 ? 4.1f : -0.3f, z0 + 3) : new(way > 0 ? 0.3f : -4.1f, -1.2f, way > 0 ? 4.1f : -0.3f, 2.6f), 0.03f, 0);
                if (kiln) for (int i = 0; i < 5; i++) IberianJar(m, way * (0.45f + i * 0.5f), 2.3f + 0.35f * (i % 2), 0, 0.22f, 0.5f + 0.15f * (i % 3), IberianGood(IberianTrade.Potter, i % 2));
                IberianSign(m, new(new(0, 0, z1), Vector3.UnitX), way * -0.6f, ground - 0.25f, card.Trade, of.Dye);
                break;
            }
        }
        if (hangs && card.Crest == R.Posts)
        {
            // The loft is for drying, and one sees from far away what trade it is.
            float top = house.High - 0.35f;
            int count = house.Wide > 7 ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                float x = house.X0 + house.Wide * (i + 0.5f) / count;
                if (card.Trade == IberianTrade.Tanner) IberianHung(m, KitMaterial.Hide, IberianHide(i), new(x, top, house.Z1 + 0.1f), Vector3.UnitX, 0.95f, 1.35f, true);
                else IberianHung(m, KitMaterial.Cloth, IberianDyed(i + of.Extra, card.Trade), new(x, top, house.Z1 + 0.1f), Vector3.UnitX, 0.8f, card.Trade == IberianTrade.Dyer ? 2.6f : 1.5f + 0.4f * (i % 2));
            }
        }
        IberianStack(m, of, house, card.Plan == 2 ? way * -3.9f : -way * 3.8f, (house.Z0 + house.Z1) / 2 - 1, of.Extra % 3);
        m.Mesh.Footprint = new(4.75f, 5.5f);
        return m.Mesh;
    }

    private static uint IberianHide(int i) => (i % 3) switch { 0 => Rgb(0.86f, 0.64f, 0.44f), 1 => Rgb(0.62f, 0.42f, 0.30f), _ => Rgb(0.96f, 0.84f, 0.66f) };
    private static uint IberianDyed(int i, IberianTrade trade) => trade == IberianTrade.Weaver && i % 2 == 1 ? Rgb(0.98f, 0.94f, 0.84f) : (i % 5) switch { 0 => Rgb(0.74f, 0.20f, 0.16f), 1 => Rgb(0.92f, 0.70f, 0.20f), 2 => Rgb(0.22f, 0.34f, 0.60f), 3 => Rgb(0.34f, 0.50f, 0.28f), _ => Rgb(0.58f, 0.24f, 0.36f) };

    /// <summary>A roof of tiles on posts, against a wall at its back.</summary>
    /// <param name="high">Where it meets the wall, and <paramref name="low"/> at the posts.</param>
    /// <param name="foot">The stuff of the low walls at its ends, or none.</param>
    private static void IberianShed(Mason m, float x0, float x1, float z0, float z1, float high, float low, int bays, in IberianMakings of, C? foot)
    {
        IberianTiled(m, new(x0, x1, z0, z1, z0, high, low, high) { Eave1 = 0.3f, Open = true }, of.Cover);
        float line = z1 - 0.15f;
        for (int i = 0; i <= bays; i++)
        {
            if (m.Far && (foot == null || i % bays != 0)) continue;
            float x = Math.Clamp(x0 + (x1 - x0) * i / bays, x0 + 0.13f, x1 - 0.13f);
            m.Block(KitMaterial.Timber, of.Oak, x, 0, line, 0.18f, low - (m.Far ? 0 : 0.25f), 0.18f, Sides.Bottom | Sides.Top);
            if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (x + s * 0.6f > x0 && x + s * 0.6f < x1) m.Beam(KitMaterial.Timber, of.Oak, new(x + s * 0.06f, low - 0.75f, line), new(x + s * 0.6f, low - 0.2f, line), 0.09f, 0.1f, false);
        }
        if (m.Far) return;
        m.Beam(KitMaterial.Timber, of.Oak, new(x0 + 0.02f, low - 0.15f, line), new(x1 - 0.02f, low - 0.15f, line), 0.18f, 0.2f);
        if (m.Near) for (int i = 0; i < bays * 2; i++) { float x = x0 + (x1 - x0) * (i + 0.5f) / (bays * 2); m.Beam(KitMaterial.Timber, of.Oak, new(x, high - 0.13f, z0), new(x, low - 0.08f, z1 - 0.05f), 0.1f, 0.12f); }
        if (foot == null) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { float x = s < 0 ? x0 + 0.12f : x1 - 0.12f; m.Block(of.Low.Wall, of.Low.Tint, x, 0, (z0 + line) / 2 - 0.05f, 0.24f, 0.95f, line - z0 - 0.1f, Sides.Bottom | Sides.Back); }
    }

    /// <summary>A yard with a wall about it, and a gate in the wall to the street.</summary>
    /// <param name="edge">Where the plot ends beyond the house beside the yard, and <paramref name="rear"/> the back of that house.</param>
    private static void IberianFence(Mason m, float x0, float x1, float z0, float z1, float h, float gate, float wide, in IberianSkin skin, uint clay, float edge, float rear)
    {
        const float t = 0.3f;
        KitMaterial wall = skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall;
        uint tint = skin.Tint;
        void Piece(float a, float b, float c, float d, Sides open)
        {
            m.Box(wall, tint, new(a, 0, c), new(b, h, d), open | Sides.Bottom | Sides.Top);
            m.Box(KitMaterial.RoofTile, clay, new(a, h, c), new(b, h + (m.Far ? 0 : 0.1f), d), m.Far ? Sides.Front | Sides.Right | Sides.Back | Sides.Left | Sides.Bottom : Sides.Bottom);
        }
        bool left = edge > x0, right = edge < x1;
        float a0 = Math.Min(edge, x0), a1 = Math.Max(edge, x1);
        Piece(x0, gate - wide / 2, z1 - t, z1, left ? Sides.None : Sides.Left);
        Piece(gate + wide / 2, x1, z1 - t, z1, right ? Sides.None : Sides.Right);
        Piece(a0, a1, z0, z0 + t, Sides.None);
        Piece(a0, a0 + t, z0 + t, left ? z1 - t : rear, Sides.Front | Sides.Back);
        Piece(a1 - t, a1, z0 + t, right ? z1 - t : rear, Sides.Front | Sides.Back);
        if (m.Far) return;
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.94f, 0.84f), new(x0, 0.02f, z1), new(x1, 0.02f, z1), new(x1, 0.02f, z0), new(x0, 0.02f, z0));
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.94f, 0.84f), new(left ? x1 : a0, 0.02f, rear), new(left ? a1 : x0, 0.02f, rear), new(left ? a1 : x0, 0.02f, z0), new(left ? x1 : a0, 0.02f, z0));
    }

    /// <summary>The work itself, in a space open to the street.</summary>
    /// <param name="a">Left, back, right and front of the space.</param>
    /// <param name="high">Its ceiling, to hang things from; 0 under the sky.</param>
    private static void IberianCraft(Mason m, in IberianMakings of, IberianTrade trade, Vector4 a, float y, float high)
    {
        if (m.Far) return;
        float w = a.Z - a.X, d = a.W - a.Y, x = (a.X + a.Z) / 2, z = (a.Y + a.W) / 2, way = of.Side;
        uint oak = of.Oak;
        switch (trade)
        {
            case IberianTrade.Weaver:
                IberianLoom(m, x - way * w * 0.24f, z, y, oak, of.Dye);
                if (w > 5) IberianLoom(m, x + way * w * 0.24f, z - 0.2f, y, oak, Rgb(0.92f, 0.72f, 0.30f));
                CampBasket(m, Rgb(0.95f, 0.82f, 0.6f), x + way * w * 0.12f, y, a.W - 0.2f, 0.34f, 0.4f, KitMaterial.Plaster, Rgb(0.96f, 0.92f, 0.82f), 6);
                if (high > 0) for (int i = 0; i < 3; i++) IberianHung(m, KitMaterial.Cloth, IberianDyed(i * 2, trade), new(a.X + w * (0.3f + i * 0.28f), y + 2.5f, a.Y + 0.15f), Vector3.UnitX, 0.7f, 1.5f);
                break;
            case IberianTrade.Dyer:
                for (int i = 0; i < 4; i += m.Pick(1, 3, 4)) CampCask(m, Rgb(0.80f, 0.64f, 0.48f), a.X + w * (0.14f + 0.24f * i), y, a.W - 0.5f - 0.8f * (i % 2), 0.52f, 0.85f, false, false, IberianDyed(i + 1, trade));
                if (high > 0)
                {
                    m.Beam(KitMaterial.Timber, oak, new(a.X, high - 0.5f, z - 0.2f), new(a.Z, high - 0.5f, z - 0.2f), 0.09f, 0.09f);
                    for (int i = 0; i < 4; i++) IberianHung(m, KitMaterial.Cloth, IberianDyed(i, trade), new(a.X + w * (0.2f + 0.2f * i), high - 0.47f, z - 0.2f), Vector3.UnitX, w * 0.15f, 1.3f + 0.2f * (i % 2));
                }
                break;
            case IberianTrade.Tanner:
                for (int i = 0; i < 3; i++)
                {
                    float px = a.X + w * (0.2f + 0.3f * i), pz = a.W - 0.6f;
                    m.Lathe(KitMaterial.Rubble, Rgb(1, 0.94f, 0.84f), px, pz, m.Pick(9, 6, 4), [new(0.62f, y), new(0.60f, y + 0.5f), new(0.45f, y + 0.5f), new(0.45f, y + 0.38f)]);
                    m.Lathe(KitMaterial.Plaster, i == 1 ? Rgb(0.86f, 0.80f, 0.66f) : Rgb(0.40f, 0.24f, 0.14f), px, pz, m.Pick(9, 6, 4), [new(0.45f, y + 0.38f), new(0.01f, y + 0.385f)]);
                }
                for (int i = 0; i < 3; i++)
                {
                    // Stretched in a frame until it is dry.
                    float px = a.X + w * (0.18f + 0.32f * i), pz = a.Y + 0.25f, half = Math.Min(0.62f, w * 0.16f - 0.05f);
                    if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { m.Block(KitMaterial.Timber, oak, px + s * half, y, pz, 0.08f, 1.95f, 0.08f); m.Beam(KitMaterial.Timber, oak, new(px - half + 0.04f, y + 1.05f + s * 0.8f, pz), new(px + half - 0.04f, y + 1.05f + s * 0.8f, pz), 0.07f, 0.07f); }
                    IberianHung(m, KitMaterial.Hide, IberianHide(i), new(px, y + 1.8f, pz), Vector3.UnitX, half * 1.75f, 1.45f, true);
                }
                break;
            case IberianTrade.Potter:
                for (int k = 0; k < 2; k++)
                {
                    float sy = y + 0.55f + 0.75f * k;
                    m.Block(KitMaterial.Planks, oak, x, sy, a.Y + 0.25f, w * 0.8f, 0.05f, 0.42f, Sides.None);
                    for (int i = 0; i < m.Pick(6, 3, 0); i++) IberianJar(m, a.X + w * (0.16f + 0.68f * i / m.Pick(5, 2, 1)), a.Y + 0.25f, sy + 0.05f, 0.14f, 0.3f + 0.08f * ((i + k) % 3), IberianGood(trade, i + k));
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x + s * w * 0.38f, y, a.Y + 0.25f, 0.08f, 1.9f, 0.4f);
                // The wheel, with a bowl growing on it.
                m.Lathe(KitMaterial.Planks, oak, x + way * w * 0.2f, z + 0.4f, m.Pick(10, 6, 4), [new(0.5f, y), new(0.5f, y + 0.1f), new(0.09f, y + 0.12f), new(0.07f, y + 0.72f), new(0.3f, y + 0.74f), new(0.3f, y + 0.79f), new(0.01f, y + 0.79f)]);
                IberianJar(m, x + way * w * 0.2f, z + 0.4f, y + 0.79f, 0.16f, 0.24f, Rgb(0.78f, 0.52f, 0.38f));
                CampHeap(m, KitMaterial.Earth, Rgb(1, 0.72f, 0.52f), x - way * w * 0.25f, a.W - 0.7f, 0.7f, 0.55f, 0.5f, 0.12f, y);
                break;
            case IberianTrade.Cooper:
                for (int i = 0; i < 4; i += m.Pick(1, 2, 4)) CampCask(m, Rgb(0.95f, 0.76f, 0.56f), a.X + 0.45f + i * 0.78f, y, a.Y + 0.5f, 0.36f, 0.95f, false);
                if (m.Near) for (int i = 0; i < 2; i++) CampCask(m, Rgb(0.90f, 0.70f, 0.50f), a.X + 0.84f + i * 0.78f, y + 0.95f, a.Y + 0.5f, 0.36f, 0.95f, false);
                CampCask(m, Rgb(0.95f, 0.76f, 0.56f), a.Z - 0.6f, y, a.W - 0.6f, 0.5f, 1.15f, true);
                m.Block(KitMaterial.Planks, oak, x + way * 0.2f, y + 0.45f, z + 0.5f, 1.5f, 0.1f, 0.3f, Sides.None);
                if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(x + way * 0.2f + s * 0.5f, y, z + 0.5f), new(x + way * 0.2f + s * 0.5f, y + 0.46f, z + 0.5f), 0.08f, 0.24f, false);
                if (m.Near) CampHeap(m, KitMaterial.Straw, Rgb(1, 0.92f, 0.74f), x + way * 0.3f, z + 0.7f, 0.7f, 0.5f, 0.12f, 0.1f, y);
                break;
            default:
                IberianTrestle(m, x, z + 0.3f, y, Math.Min(2.6f, w * 0.55f), oak);
                IberianBoards(m, a.X + 0.3f, a.Y, y, 6, Sapwood);
                for (int i = 0; i < 4; i++) m.Block(KitMaterial.Planks, Times(Sapwood, 0.85f + 0.07f * (i % 3)), a.Z - 0.9f, y + i * 0.09f, a.W - 0.7f, 1.9f - 0.1f * (i % 2), 0.08f, 0.5f, i == 0 ? Sides.Bottom : Sides.None);
                CampWheel(m, Rgb(0.90f, 0.72f, 0.54f), new(a.Z - 0.15f, y + 0.62f, a.Y + 0.9f), 0.62f, 8, 14);
                break;
        }
    }
}
