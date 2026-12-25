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

// What travellers and their goods need: a bed, a horseshoe, and a dry floor under a lock.
public static partial class Architecture
{
    // ---- Inns ---------------------------------------------------------------------------------------

    /// <param name="Plan">0 a gate and a yard with galleries, 1 a low house on the road with a porch, 2 three floors over arches, 3 a framed house with long balconies, 4 a flat-roofed caravan house.</param>
    private readonly record struct IberianInnCard(int Plan, C Low, C High, int Clay, S Stand, R Crest);

    private static readonly IberianInnCard[] IberianInnPack =
    [
        new(0, C.White, C.White, 0, S.None, R.Eaves),
        new(2, C.Brick, C.Brick, 1, S.Moorish, R.Posts),
        new(3, C.Rubble, C.Studs, 1, S.Posts, R.Eaves),
        new(1, C.White, C.White, 2, S.Piers, R.Eaves),
        new(4, C.Ochre, C.Ochre, 0, S.None, R.Terrace),
        new(0, C.Toledo, C.Toledo, 3, S.None, R.Arches),
        new(2, C.Gold, C.Rose, 0, S.Piers, R.Eaves),
        new(1, C.Rubble, C.Rubble, 1, S.Posts, R.Eaves),
        new(4, C.White, C.White, 4, S.None, R.Merlons),
        new(3, C.Toledo, C.Nogged, 0, S.Columns, R.Gable)
    ];

    private static KitMesh IberianInn(int seed, int lod)
    {
        const float hw = 6.85f, z0 = -5.4f, z1 = 5.25f;
        const Sides both = Sides.Left | Sides.Right;
        var rng = new Rng(seed * 59 + 3);
        var m = new Mason("iberian inn", seed, lod);
        IberianInnCard card = IberianInnPack[(seed & 0x7fffffff) % IberianInnPack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side, doorX;
        IberianSkin plain = of.Plain;
        uint stone = Mix(IberianGold(rng), White, 0.6f), cask = Rgb(0.95f, 0.76f, 0.56f);
        uint field = of.Extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f);
        (float, float) Span(float a, float b) => way > 0 ? (a, b) : (-b, -a);
        List<Opening> Rear(float y, params float[] xs) => [plain.Door(way * 1.0f, 1.2f, 2.2f, Head.Round, of.Paint) with { Frame = m.Near ? 0.2f : 0 }, .. xs.Select(x => plain.Glass(x, y, 0.8f, 1.1f) with { Frame = m.Near ? 0.12f : 0 })];
        Facade street = new(new(0, 0, z1), Vector3.UnitX);
        float signY = 3.35f;
        switch (card.Plan)
        {
            case 0:
            {
                // Mules and carts go through the gate; everybody else sleeps along the galleries of the yard.
                const float zi = 0.3f;
                float gate = way * 1.3f;
                doorX = -way * 1.9f;
                IberianBody face = IberianHouseOn(m, of, new(-hw, hw, zi, z1, 2, 3.6f, 2.9f, card.Crest, null, U.Balconies) { Party = both, Kept = 8, Bays = 5 }, front =>
                {
                    if (card.Low == C.White) front.Moorish(gate, 2.2f, 3.05f, field); else front.Door(gate, 2.5f, 3.05f, Head.Round);
                    front.Door(doorX, 1.2f, 2.3f, Head.Round);
                    foreach (float x in (ReadOnlySpan<float>)[-3.9f, -5.7f, 4.2f, 5.8f]) front.Window(way * x, 1.35f, 0.9f, 1.2f, false, true);
                    front.Shut(gate - 1.6f, 0, gate + 1.6f, 3.5f);
                }, more: s => s == 2 ? [plain.Glass(3.5f, 4.4f, 0.8f, 1.1f), plain.Glass(0.5f, 4.4f, 0.8f, 1.1f)] : []);
                float wide = 4.4f, deep = zi - z0, cx = -way * (hw - wide / 2), cz = (zi + z0) / 2;
                IberianMakings lime = of with { High = of.Low, Side = way };
                using (m.At(cx, 0, cz, way * QuarterTurn))
                    IberianHouseOn(m, lime, new(-deep / 2, deep / 2, -wide / 2, wide / 2 - 0.8f, 2, 2.9f, 2.5f, R.Eaves, null, U.Corridor) { Party = Sides.Back | both, Kept = 0, Bays = 3, Eave = 0.9f, Slope = 0.36f }, front =>
                    {
                        IberianStall(m, front, -1.6f, 1.2f, 2.1f, of.Paint, of.Oak);
                        front.Door(0.4f, 1.0f, 2.05f, Head.Flat);
                        front.Window(1.9f, 1.2f, 0.7f, 0.8f);
                    });
                var (a, b) = Span(-hw + wide - 0.8f, hw);
                IberianBound(m, of.Low, of.Cover.Clay, a, b, z0, z0 + 0.32f, 2.2f);
                IberianBound(m, of.Low, of.Cover.Clay, way > 0 ? b - 0.32f : a, way > 0 ? b : a + 0.32f, z0 + 0.32f, zi, 2.2f, Sides.Front | Sides.Back);
                if (!m.Far) m.Quad(KitMaterial.Cobble, Rgb(1, 0.94f, 0.84f), new(a, 0.02f, zi), new(b, 0.02f, zi), new(b, 0.02f, z0), new(a, 0.02f, z0));
                IberianWell(m, way * 1.2f, -2.6f, 0.02f, stone, of.Oak);
                IberianTree(m, way * 4.6f, -3.0f, 0.02f, 3.8f);
                IberianTrough(m, way * 5.2f, z1 + 0.3f, 1.8f, stone);
                IberianStack(m, of, face, way * 5.6f, zi + 1.4f, 0);
                IberianStack(m, of, face, -way * 3.2f, zi + 1.4f, 1);
                break;
            }
            case 1:
            {
                // A day's ride from anywhere: smoke, shade, wine and fleas.
                var (a, b) = Span(-hw, 3.0f);
                var (c, d) = Span(3.0f, hw);
                float mid = (a + b) / 2;
                doorX = mid + way * 0.9f;
                IberianBody hall = IberianHouseOn(m, of, new(a, b, -2.6f, z1 - 0.2f, 1, 3.2f, 0, R.Eaves, null, U.Slits) { Open = new(card.Stand, a, b, 2.5f, 4), Bare = true, Kept = 0, Slope = 0.44f, Party = way > 0 ? Sides.Left : Sides.Right }, inside: rear =>
                {
                    rear.Door(way * 0.9f, 1.4f, 2.3f, Head.Round);
                    foreach (float x in (ReadOnlySpan<float>)[-3.6f, -1.5f, 3.4f]) rear.Window(way * x, 1.2f, 0.9f, 1.1f, card.Low == C.White);
                }, more: s => s == 2 ? Rear(1.4f, -2.6f, 3.0f) : []);
                IberianBody tall = IberianHouseOn(m, of, new(c, d, -2.6f, z1, 3, 3.0f, 2.6f, R.Hip, null, U.Shutters) { Kept = 4, Bays = 1, Eave = 0.02f, Party = way > 0 ? Sides.Right : Sides.Left }, front =>
                {
                    front.Door(0, 1.9f, 2.5f, Head.Round);
                    front.Twin(0, 6.35f, 1.5f, 1.4f, IberianHead.Round);
                    front.Shut(-1.2f, 5.7f, 1.2f, 8.3f);
                }, more: s => s == 2 ? [plain.Glass(0, 6.6f, 0.8f, 1.1f)] : s == (way > 0 ? 3 : 1) ? [plain.Glass(0, 6.5f, 0.8f, 1.2f, Head.Round)] : []);
                if (!m.Far) IberianCornice(m, c, d, -2.6f, z1, tall.High - 0.18f, 0.1f, 0.02f, Mix(of.High.Frame, White, 0.4f));
                // The stable runs along behind, with a yard beside it.
                float back = -2.6f;
                IberianRaise(m, new IberianBody(a, b, z0, back, 2.3f) { Top = IberianCap.Fore, Rise = 1.0f, Hidden = Sides.Front, Above = plain, Cover = of.Cover, Oak = of.Oak, Skirt = 0, Party = both }, s => s == 2 ? [plain.Door(-1.8f, 1.5f, 1.8f, Head.Flat, of.Oak) with { Frame = 0.12f }, plain.Glass(1.8f, 1.1f, 0.5f, 0.4f)] : []);
                IberianStack(m, of, hall, mid - way * 3.2f, -0.6f, 0, 0.5f);
                IberianStack(m, of, hall, mid + way * 2.6f, -0.9f, 1);
                IberianTable(m, mid - way * 2.6f, z1 - 1.4f, 0.03f, of.Oak);
                if (m.Near) IberianRail(m, (c + d) / 2 - 1.5f, (c + d) / 2 + 0.4f, z1 + 0.75f, of.Oak);
                IberianButts(m, mid + way * 3.3f, z1 - 2.1f, 0.03f, 0.36f, 2, 1, cask, of.Oak);
                signY = 3.4f;
                street = new(new(0, 0, z1 - 0.2f), Vector3.UnitX);
                break;
            }
            case 2:
            {
                doorX = way * 0.8f;
                IberianBody body = IberianHouseOn(m, of, new(-hw, hw, -3.2f, z1, 3, 3.7f, 2.8f, card.Crest, null, U.Balconies) { Open = new(card.Stand, -hw, hw, 2.8f, 5), Party = both, Kept = 10, Bays = 5, Slope = 0.4f }, inside: rear =>
                {
                    rear.Door(doorX, 1.6f, 2.6f, Head.Round);
                    rear.Door(-way * 5.2f, 1.9f, 2.6f, Head.Round);
                    foreach (float x in (ReadOnlySpan<float>)[-2.2f, 3.2f, 5.4f]) rear.Window(way * x, 1.2f, 1.0f, 1.3f, false, true);
                }, more: s => s == 2 ? [.. Rear(4.7f, -5, -2, 1, 4), .. Rear(7.5f, -5, 1).Skip(1)] : []);
                IberianBehind(m, hw, z0, -3.2f, 1, way, 3, body.High, of.Low, of.Cover, of.Oak, of.Paint, of.Extra);
                IberianTable(m, -way * 1.9f, z1 - 1.35f, 0.03f, of.Oak);
                IberianTable(m, way * 4.1f, z1 - 1.45f, 0.03f, of.Oak);
                IberianStack(m, of, body, way * 5.9f, -1.6f, 0);
                IberianStack(m, of, body, -way * 5.2f, -1.4f, 2);
                break;
            }
            case 3:
            {
                doorX = way * 1.0f;
                bool gable = card.Crest == R.Gable;
                // Two houses that became one: the older one stands with its gable to the street.
                var (a, b) = Span(-hw, gable ? 0.9f : 1.6f);
                var (c, d) = Span((gable ? 0.9f : 1.6f) + 0.043f, hw);
                IberianBody old = IberianHouseOn(m, of, new(a, b, -3.38f, z1 - 0.2f, 3, 3.2f, 2.6f, R.Gable, null, U.Corridor) { Jetty = 0.34f, Kept = 6, Slope = 0.55f, Party = way > 0 ? Sides.Left : Sides.Right, Bays = 3 }, front =>
                {
                    front.Door(way * (gable ? 2.2f : 2.6f), 1.3f, 2.3f, Head.Round);
                    front.Window(-way * 0.2f, 1.2f, 1.1f, 1.1f, true);
                    front.Window(-way * 2.6f, 1.2f, 1.1f, 1.1f, true);
                }, more: s => s == 2 ? [plain.Glass(-2, 4.2f, 0.8f, 1.1f), plain.Glass(2, 4.2f, 0.8f, 1.1f), plain.Glass(0, 6.9f, 0.8f, 1.1f)] : []);
                doorX = (a + b) / 2 + way * (gable ? 2.2f : 2.6f);
                IberianBody late = IberianHouseOn(m, of with { High = of.Low }, new(c, d, -3.38f, z1 - 0.35f, 2, 3.5f, 2.6f, R.Eaves, null, U.Corridor) { Kept = 3, Party = way > 0 ? Sides.Right : Sides.Left, Bays = 3, Eave = 0.9f }, front =>
                {
                    front.Door(0, 2.4f, 2.9f, Head.Round);
                }, more: s => s == 2 ? [plain.Glass(-1.4f, 4.4f, 0.8f, 1.1f), plain.Glass(1.4f, 4.4f, 0.8f, 1.1f)] : []);
                IberianBehind(m, hw, z0, -3.38f, 1, way, 3, late.High, of.Low, of.Cover, of.Oak, of.Paint, of.Extra);
                IberianStack(m, of, old, (a + b) / 2 - way * 2.4f, -1.2f, 2);
                IberianStack(m, of, late, (c + d) / 2 + way * 1.4f, -0.4f, 0);
                CampCask(m, cask, (a + b) / 2 + way * 1.05f, 0, z1 + 0.25f, 0.36f, 0.95f, true);
                street = new(new(0, 0, z1 - 0.2f), Vector3.UnitX);
                signY = 3.0f;
                break;
            }
            default:
            {
                // Round a court with a pool, its back to the street: whoever comes with camels or silk stays here.
                const float zi = 0.1f, zb = z0 + 3.2f;
                doorX = 0;
                IberianBody face = IberianHouseOn(m, of, new(-hw, hw, zi, z1, 2, 3.7f, 2.9f, card.Crest, null, U.Box) { Party = both, Hidden = Sides.Back, Kept = 7, Bays = 5 }, front =>
                {
                    front.Moorish(0, 2.0f, 3.1f, field);
                    front.Shut(-1.6f, 0, 1.6f, 3.6f);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { front.Window(s * 2.9f, 1.5f, 0.8f, 1.1f, false, true); front.Slit(s * 5.4f, 1.7f, 0.5f, 0.9f, Head.Round); }
                });
                Vector4 yard = new(-3.4f, zb, 3.4f, zi);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    IberianRaise(m, new IberianBody(s < 0 ? -hw : yard.Z, s < 0 ? yard.X : hw, zb, zi, 4.4f) { Top = IberianCap.Flat, Parapet = 0.6f, Above = plain, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front | Sides.Back | (s < 0 ? Sides.Right : Sides.Left), Party = both }, _ => []);
                IberianBody tail = new(-hw, hw, z0, zb, 4.4f) { Top = IberianCap.Shed, Rise = 1.0f, Above = plain, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front };
                IberianRaise(m, tail, s => s == 2 ? Rear(2.6f, -4.5f, 4.5f) : []);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Quad(plain.Wall, plain.Tint, new(s < 0 ? yard.X : hw, 4.4f - (m.Far ? 0 : 0.6f), zi), new(s < 0 ? -hw : yard.Z, 4.4f - (m.Far ? 0 : 0.6f), zi), new(s < 0 ? -hw : yard.Z, face.High, zi), new(s < 0 ? yard.X : hw, face.High, zi));
                for (int s = 0; s < 4; s++)
                {
                    IberianCourtSide(m, yard, s, 0, s == 0 ? face.High : 4.4f, S.None, (s == 0 ? plain : IberianCoated(C.White, rng)) with { Skirt = 0 }, of.Oak, s == 0 ? [plain.Door(0, 1.8f, 2.6f, Head.Round, of.Paint)] : [plain.Door(-0.6f, 1.0f, 2.2f, Head.Round, of.Paint), plain.Glass(1.0f, 1.2f, 0.7f, 1)]);
                }
                m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(yard.X, 0.04f, zi), new(yard.Z, 0.04f, zi), new(yard.Z, 0.04f, zb), new(yard.X, 0.04f, zb));
                if (!m.Far) IberianPool(m, -1.3f, 1.3f, -1.5f, -0.6f, 0.04f);
                float deck = m.Far ? face.High : face.Deck, tx = way > 0 ? hw - 3.9f : 0.3f - hw;
                IberianLookout(m, tx, tx + 3.6f, zi + 0.02f, zi + 3.2f, deck, face.High + 2.4f, plain, of.Cover, of.Oak, true);
                m.Anchor("flag", new(tx + 1.8f, face.High + 3.2f, zi + 1.6f), Vector3.UnitY);
                IberianStack(m, of, face, -way * 5.8f, zi + 0.8f, 1);
                IberianTrough(m, way * 4.4f, z1 + 0.32f, 2.0f, stone);
                IberianRail(m, way > 0 ? -5.8f : 2.8f, way > 0 ? -2.8f : 5.8f, z1 + 0.55f, of.Oak);
                break;
            }
        }
        // Whoever comes late looks for a light and a picture.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", street.At(doorX + s * 1.15f, 2.15f, 0.25f), Vector3.UnitZ);
        IberianSign(m, street, doorX - way * (card.Plan == 0 || card.Plan == 4 ? 1.55f : 1.3f), signY, IberianTrade.Host, of.Dye);
        m.Mesh.Footprint = new(7, 5.5f);
        return m.Mesh;
    }

    /// <summary>A table with its two benches, and something to drink on it.</summary>
    private static void IberianTable(Mason m, float x, float z, float y, uint oak)
    {
        if (m.Far) return;
        m.Block(KitMaterial.Planks, oak, x, y + 0.7f, z, 1.7f, 0.07f, 0.72f, Sides.None, Vector3.UnitX);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Block(KitMaterial.Planks, Times(oak, 0.92f), x, y + 0.4f, z + s * 0.68f, 1.6f, 0.06f, 0.28f, Sides.None, Vector3.UnitX);
            if (!m.Near) continue;
            m.Block(KitMaterial.Timber, oak, x + s * 0.62f, y, z, 0.1f, 0.7f, 0.56f, Sides.Bottom | Sides.Top);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, oak, x + t * 0.6f, y, z + s * 0.68f, 0.08f, 0.4f, 0.24f, Sides.Bottom | Sides.Top);
        }
        if (!m.Near) return;
        IberianJar(m, x - 0.25f, z + 0.05f, y + 0.77f, 0.09f, 0.27f, Rgb(0.86f, 0.56f, 0.40f));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Lathe(KitMaterial.RoofTile, Rgb(1, 0.90f, 0.76f), x + 0.2f + s * 0.22f, z + s * 0.16f, 5, [new(0.04f, y + 0.77f), new(0.05f, y + 0.87f), new(0.01f, y + 0.85f)]);
    }

    // ---- Smithies -----------------------------------------------------------------------------------

    /// <param name="Plan">0 a house over an open forge, 1 a forge under a roof on posts, 2 a hall with a chimney as wide as itself, 3 a forge with a frame for shoeing oxen beside it.</param>
    private readonly record struct IberianForgeCard(int Plan, C Low, C High, int Clay, S Stand);

    private static readonly IberianForgeCard[] IberianForgePack =
    [
        new(0, C.Rubble, C.Rubble, 0, S.Piers),
        new(1, C.White, C.White, 1, S.Posts),
        new(3, C.Toledo, C.Toledo, 3, S.Piers),
        new(2, C.Rubble, C.Rubble, 2, S.None),
        new(0, C.Rubble, C.Studs, 1, S.Posts),
        new(1, C.Brick, C.Brick, 3, S.Posts),
        new(3, C.White, C.White, 0, S.Moorish),
        new(2, C.Adobe, C.Adobe, 1, S.None)
    ];

    private static KitMesh IberianSmithy(int seed, int lod)
    {
        const float hw = 3.9f, z0 = -3.4f, z1 = 3.1f;
        var rng = new Rng(seed * 61 + 7);
        var m = new Mason("iberian smithy", seed, lod);
        IberianForgeCard card = IberianForgePack[(seed & 0x7fffffff) % IberianForgePack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side;
        IberianSkin plain = of.Plain;
        List<Opening> Rear(int s) => s == 2 ? [plain.Door(-way * 1.8f, 1.0f, 2.0f, Head.Flat, of.Paint) with { Frame = 0.12f }, plain.Glass(way * 1.4f, 1.3f, 0.7f, 0.7f)] : [];
        switch (card.Plan)
        {
            case 0:
            {
                IberianBody body = IberianHouseOn(m, of, new(-hw, hw, z0, z1, 2, 3.1f, 2.4f, R.Eaves, null, card.High == C.Studs ? U.Windows : U.Shutters) { Open = new(card.Stand, way > 0 ? -hw : -1.0f, way > 0 ? 1.0f : hw, 3.0f, 2), Kept = 3, Bays = 3 }, front =>
                {
                    front.Door(way * 2.6f, 1.0f, 2.1f, Head.Round);
                }, inside: rear => { }, more: Rear);
                IberianForge(m, -way * 2.2f, z1 - 2.3f, -way * 0.7f, z1 - 1.0f, 3.0f, of.Oak);
                IberianStack(m, of, body, -way * 2.2f, z1 - 3.0f, 2, 0.3f);
                break;
            }
            case 1:
            {
                // The house is small; the work is under the roof before it.
                IberianBody body = IberianHouseOn(m, of, new(-hw, hw, z0, -0.2f, 1, 3.3f, 0, R.Eaves, null, U.Slits) { Kept = 1, Slope = 0.46f }, front =>
                {
                    front.Door(way * 2.5f, 1.0f, 2.05f, Head.Flat);
                    front.Window(way * 0.6f, 1.2f, 0.7f, 0.8f);
                }, more: Rear);
                IberianShed(m, -hw, hw, -0.195f, z1, 3.15f, 2.5f, 3, of, null);
                IberianForge(m, -way * 2.2f, 0.45f, -way * 0.5f, 1.9f, 2.75f, of.Oak);
                IberianStack(m, of, body, -way * 2.2f, -0.75f, 2, 0.4f);
                break;
            }
            case 2:
            {
                // The hammer pond is behind; the draught of this chimney needs no bellows.
                var body = new IberianBody(-hw, hw, z0, z1 - 0.2f, 2.9f) { Top = IberianCap.Eaves, Rise = 1.35f, Above = of.Low, Below = of.Low, Cover = of.Cover, Oak = of.Oak, Skirt = 0.8f, Sag = 0.1f, Verge = 0.06f };
                var front = new IberianFront(m, body, of.Oak, of.Paint, 1);
                float gx = -way * 1.1f, w = 2.9f, h = 2.35f;
                front.Add(of.Low.Door(gx, w, h, Head.Round, of.Oak) with { Fill = m.Near ? Fill.Open : Fill.Dark, Frame = 0.32f, FrameMaterial = KitMaterial.Brick, FrameTint = Rgb(1, 0.92f, 0.84f), Depth = 0.35f, Landmark = true });
                front.Door(way * 2.7f, 0.95f, 2.0f, Head.Flat);
                IberianRaise(m, body, s => s == 0 ? front.Holes : Rear(s));
                front.Trim();
                if (m.Near)
                {
                    // What one sees through the arch.
                    uint dim = Rgb(0.42f, 0.36f, 0.32f);
                    float a = gx - w / 2 - 0.15f, b = gx + w / 2 + 0.15f, back = z1 - 3.4f, face = z1 - 0.55f;
                    m.Quad(KitMaterial.Rubble, dim, new(a, 0, back), new(b, 0, back), new(b, 2.6f, back), new(a, 2.6f, back));
                    m.Quad(KitMaterial.Rubble, Times(dim, 0.85f), new(a, 0, face), new(a, 0, back), new(a, 2.6f, back), new(a, 2.6f, face));
                    m.Quad(KitMaterial.Rubble, Times(dim, 0.85f), new(b, 0, back), new(b, 0, face), new(b, 2.6f, face), new(b, 2.6f, back));
                    m.Quad(KitMaterial.Planks, Times(dim, 0.8f), new(a, 2.6f, back), new(b, 2.6f, back), new(b, 2.6f, face), new(a, 2.6f, face));
                    m.Quad(KitMaterial.Earth, Rgb(0.6f, 0.52f, 0.46f), new(a, 0.02f, z1 - 0.2f), new(b, 0.02f, z1 - 0.2f), new(b, 0.02f, back), new(a, 0.02f, back));
                }
                IberianForge(m, gx - way * 0.55f, z1 - 2.7f, gx + way * 0.6f, z1 - 1.3f, 2.5f, of.Oak, m.Near);
                float cx = gx, cz = -0.9f, top = 6.6f;
                m.Taper(card.Low == C.Adobe ? KitMaterial.Plaster : KitMaterial.Rubble, of.Low.Tint, cx, 2.8f, cz, 3.0f, 2.8f, 1.15f, 1.05f, top - 2.8f, m.Far);
                if (!m.Far)
                {
                    m.Block(KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), cx, top - 0.12f, cz, 1.35f, 0.2f, 1.25f, Sides.None);
                    m.Block(KitMaterial.Plaster, IberianDark, cx, top + 0.08f, cz, 0.7f, 0.015f, 0.6f);
                }
                m.Anchor("chimney", new(cx, top + 0.3f, cz), Vector3.UnitY);
                break;
            }
            default:
            {
                // An ox cannot stand on three legs, so it is hung up in this frame while it is shod.
                var (a, b) = way > 0 ? (-1.4f, hw) : (-hw, 1.4f);
                IberianBody body = IberianHouseOn(m, of, new(a, b, z0, z1 - 0.3f, 1, 3.2f, 0, R.Hip, null, U.Slits) { Open = new(card.Stand, a + 0.35f, b - 0.35f, 2.9f, 2), Kept = 0, Bare = true, Slope = 0.46f }, inside: rear => rear.Door(way * 1.6f, 0.95f, 2.05f, Head.Flat), more: s => s == 2 ? [plain.Glass(0, 1.3f, 0.7f, 0.7f)] : []);
                float fx = body.Middle - way * 1.2f;
                IberianForge(m, fx, z1 - 2.5f, body.Middle + way * 0.4f, z1 - 1.1f, 3.0f, of.Oak);
                IberianStack(m, of, body, fx, z1 - 3.3f, 2, 0.4f);
                IberianOxFrame(m, -way * 2.75f, z1 - 1.6f, of.Oak, Mix(of.Low.Tint, White, 0.4f));
                if (!m.Far) IberianBound(m, of.Low, of.Cover.Clay, way > 0 ? -hw : b, way > 0 ? a : hw, z0, z0 + 0.3f, 1.7f, way > 0 ? Sides.Right : Sides.Left);
                if (m.Near) IberianLogs(m, -way * 2.7f, z0 + 0.75f, 0, 7, 4, IberianBark);
                break;
            }
        }
        IberianSign(m, new(new(0, 0, card.Plan == 3 ? z1 - 0.3f : card.Plan == 2 ? z1 - 0.2f : card.Plan == 1 ? -0.2f : z1), Vector3.UnitX), way * (card.Plan == 3 ? 3.4f : card.Plan == 2 ? 1.65f : 1.55f), card.Plan == 0 ? 3.1f : 2.65f, IberianTrade.Smith, of.Dye);
        m.Mesh.Footprint = new(4, 3.5f);
        return m.Mesh;
    }

    /// <summary>The fire under its hood against a wall at the back, the anvil before it, and water for the hot iron.</summary>
    /// <param name="ax">Where the anvil stands, with <paramref name="az"/>.</param>
    /// <param name="ceiling">Where the hood goes through the roof.</param>
    private static void IberianForge(Mason m, float x, float z, float ax, float az, float ceiling, uint oak, bool shown = true)
    {
        // It counts as a light at any distance.
        m.Anchor("torch", new(x, 1.05f, z + 0.1f), Vector3.UnitZ);
        if (m.Far || !shown) return;
        uint brick = Rgb(0.92f, 0.84f, 0.78f), iron = Rgb(0.62f, 0.60f, 0.60f);
        m.Block(KitMaterial.Brick, brick, x, 0, z, 1.6f, 0.82f, 1.15f);
        m.Quad(KitMaterial.Plaster, Rgb(1, 0.46f, 0.14f), new(x - 0.45f, 0.835f, z + 0.42f), new(x + 0.45f, 0.835f, z + 0.42f), new(x + 0.45f, 0.835f, z - 0.3f), new(x - 0.45f, 0.835f, z - 0.3f));
        m.Taper(KitMaterial.Brick, Times(brick, 0.9f), x, 1.8f, z - 0.08f, 1.6f, 1.1f, 0.7f, 0.6f, ceiling - 1.8f, m.Middle, true);
        if (!m.Near) return;
        CampHeap(m, KitMaterial.Rubble, Rgb(0.24f, 0.20f, 0.20f), x, z + 0.05f, 0.62f, 0.4f, 0.12f, 0.1f, 0.82f);
        m.Lathe(KitMaterial.Timber, oak, ax, az, 8, [new(0.28f, 0), new(0.26f, 0.55f), new(0.02f, 0.55f)]);
        m.Block(KitMaterial.Iron, iron, ax, 0.55f, az, 0.24f, 0.1f, 0.2f);
        m.Block(KitMaterial.Iron, iron, ax, 0.65f, az, 0.14f, 0.08f, 0.12f);
        m.Block(KitMaterial.Iron, iron, ax, 0.73f, az, 0.5f, 0.12f, 0.17f, Sides.None);
        m.Beam(KitMaterial.Iron, iron, new(ax + 0.25f, 0.81f, az), new(ax + 0.47f, 0.83f, az), 0.09f, 0.07f);
        float s = ax > x ? 1 : -1;
        CampCask(m, Rgb(0.80f, 0.64f, 0.48f), x + s * 1.2f, 0, z + 0.1f, 0.3f, 0.6f, false, false, IberianWater);
        // The bellows, on the side away from the anvil.
        m.Block(KitMaterial.Hide, Rgb(0.62f, 0.42f, 0.30f), x - s * 0.4f, 0.95f, z - 0.35f, 0.5f, 0.3f, 0.4f, Sides.None);
    }

    /// <summary>Four posts of stone and the beams between them, with straps for an ox.</summary>
    private static void IberianOxFrame(Mason m, float x, float z, uint oak, uint stone)
    {
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                if (!m.Far || t > 0) m.Taper(KitMaterial.Ashlar, stone, x + s * 0.6f, 0, z + t * 0.95f, 0.32f, 0.32f, 0.26f, 0.26f, 2.0f, true);
            if (!m.Far) m.Beam(KitMaterial.Timber, oak, new(x + s * 0.6f, 1.55f, z - 1.3f), new(x + s * 0.6f, 1.55f, z + 1.3f), 0.14f, 0.16f);
        }
        if (m.Far) return;
        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, new(x - 0.85f, 1.78f, z + t * 0.95f), new(x + 0.85f, 1.78f, z + t * 0.95f), 0.13f, 0.13f);
        if (!m.Near) return;
        foreach (float dz in (ReadOnlySpan<float>)[-0.35f, 0.35f])
        {
            Vector3 a = new(x - 0.53f, 1.5f, z + dz), b = new(x - 0.3f, 0.85f, z + dz), c = new(x + 0.3f, 0.85f, z + dz), d = new(x + 0.53f, 1.5f, z + dz), w = new(0, 0, 0.09f);
            m.Both(KitMaterial.Hide, Rgb(0.58f, 0.38f, 0.26f), a - w, a + w, b + w, b - w);
            m.Both(KitMaterial.Hide, Rgb(0.58f, 0.38f, 0.26f), b - w, b + w, c + w, c - w);
            m.Both(KitMaterial.Hide, Rgb(0.58f, 0.38f, 0.26f), c - w, c + w, d + w, d - w);
        }
    }
}
