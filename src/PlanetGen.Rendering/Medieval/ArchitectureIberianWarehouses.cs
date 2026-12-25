// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// Where the goods of the harbour wait: arsenals, exchanges, stores with a hoist, vaults. The front faces the water, +z.
public static partial class Architecture
{
    /// <param name="Plan">0 naves side by side, as they build for galleys, 1 the exchange of the merchants, 2 a tall gable with doors one above the other, 3 a loft over open bays, 4 vaults with a clerk's tower.</param>
    /// <param name="Way">0 or 1: three naves or two, battlements or a gallery, alone or with a shed, a tower with tiles or with a terrace.</param>
    private readonly record struct IberianStoreCard(int Plan, C Low, C High, int Clay, S Stand, int Way = 0);

    private static readonly IberianStoreCard[] IberianStorePack =
    [
        new(0, C.Rubble, C.Rubble, 0, S.None),
        new(2, C.White, C.White, 1, S.None),
        new(1, C.Gold, C.Gold, 0, S.None),
        new(3, C.Rubble, C.Studs, 1, S.Posts),
        new(4, C.White, C.White, 0, S.None),
        new(2, C.Toledo, C.Toledo, 3, S.Piers, 1),
        new(0, C.White, C.White, 0, S.None, 1),
        new(1, C.Brick, C.Brick, 1, S.None, 1),
        new(3, C.White, C.White, 0, S.Piers),
        new(4, C.Toledo, C.Ochre, 0, S.None, 1),
        new(2, C.Rubble, C.Nogged, 1, S.Posts, 1),
        new(0, C.Brick, C.Brick, 3, S.None)
    ];

    private static KitMesh IberianWarehouse(int seed, int lod)
    {
        const float hw = 5.35f, z0 = -8.8f, z1 = 8.0f;
        const Sides both = Sides.Left | Sides.Right;
        var rng = new Rng(seed * 67 + 11);
        var m = new Mason("iberian warehouse", seed, lod);
        IberianStoreCard card = IberianStorePack[(seed & 0x7fffffff) % IberianStorePack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side, gate = 0;
        IberianSkin plain = of.Plain, low = of.Low with { Quoins = false, Bands = false, Earth = false };
        uint stone = Mix(IberianGold(rng), White, 0.6f);
        int goods = rng.NextInt(5);
        (float, float) Span(float a, float b) => way > 0 ? (a, b) : (-b, -a);
        Facade quay = new(new(0, 0, z1), Vector3.UnitX);
        switch (card.Plan)
        {
            case 0:
            {
                // Built for the king's galleys, which are gone; now there is wool in one nave and wine in the next.
                int naves = card.Way == 0 ? 3 : 2;
                float wide = 2 * hw / naves, high = naves == 3 ? 4.7f : 5.0f;
                bool pointed = card.Low != C.White;
                for (int i = 0; i < naves; i++)
                {
                    float x0 = -hw + wide * i;
                    Sides hidden = (i > 0 ? Sides.Left : Sides.None) | (i < naves - 1 ? Sides.Right : Sides.None), party = both & ~hidden;
                    var nave = new IberianBody(x0, x0 + wide, z0 + 0.004f * (i % 2), z1, high) { Top = IberianCap.Gable, Rise = wide * 0.36f, Above = of.Low, Below = of.Low, Cover = of.Cover, Oak = of.Oak, Hidden = hidden, Party = party, Eave = 0.02f, Verge = 0.05f + 0.03f * (i % 2), Sag = 0.08f, Skirt = 0.9f };
                    var front = new IberianFront(m, nave, of.Oak, i % 2 == 0 ? of.Paint : of.Oak, 1);
                    front.Door(0, wide - 1.2f, naves == 3 ? 3.5f : 4.0f, pointed ? Head.Pointed : Head.Round);
                    front.Add(front.Skin(4).Glass(0, high + (naves == 3 ? 0.15f : 0.5f), 0.6f, 0.6f, Head.Circle) with { Frame = 0.12f });
                    IberianRaise(m, nave, s => s == 0 ? front.Holes : s == 2 ? [plain.Door(0, 1.4f, 2.3f, Head.Round, of.Paint), plain.Glass(0, 3.6f, 0.8f, 1.0f, Head.Round)] : []);
                    front.Trim();
                }
                gate = naves == 3 ? 0 : -way * wide / 2;
                uint pier = of.Low.Wall == KitMaterial.Plaster ? of.Low.Tint : stone;
                for (int i = 1; i < naves; i++) Buttress(m, quay, -hw + wide * i, high * 0.86f, 0.75f, 0.7f, of.Low.Wall == KitMaterial.Plaster ? KitMaterial.Plaster : KitMaterial.Ashlar, pier, stone);
                IberianGoods(m, way * (hw - (naves == 2 ? 2.6f : 1.35f)), z1 + 0.42f, goods, of);
                break;
            }
            case 1:
            {
                // Here a merchant's word is good, and the scales are the king's.
                bool open = card.Way == 1;
                float back = open ? z1 - 7.6f : z0;
                uint field = of.Extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f);
                IberianBody hall = IberianHouseOn(m, of, new(-hw, hw, back, z1, 2, 4.4f, open ? 3.0f : 3.5f, open ? R.Arches : R.Merlons, null, open ? U.Windows : U.Twins) { Party = both, Kept = 5, Bays = 3, Slope = 0.4f, Hidden = Sides.None }, front =>
                {
                    if (open) front.Moorish(0, 2.4f, 3.3f, field, IberianHead.Keel); else front.Door(0, 2.6f, 3.5f, Head.Pointed);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) front.Window(s * 3.4f, 1.5f, 1.0f, 1.5f, false, true, open ? Head.Flat : Head.Pointed);
                    front.Later(() => IberianArms(m, front.Plane(4.6f), way * 1.75f, open ? 4.9f : 4.75f, 1.1f, stone, of.Dye));
                }, more: s => s == 2 && !open ? [plain.Door(0, 2.0f, 2.8f, Head.Round, of.Paint), plain.Glass(-3, 5.4f, 0.8f, 1.2f, Head.Round), plain.Glass(3, 5.4f, 0.8f, 1.2f, Head.Round)] : []);
                if (open) Behind(back, 4.5f, 0.4f);
                else
                {
                    // From here they look out for sails.
                    float deck = m.Far ? hall.High : hall.Deck, tx = way > 0 ? hw - 3.5f : 0.3f - hw;
                    IberianLookout(m, tx, tx + 3.2f, z1 - 4.4f, z1 - 1.2f, deck, hall.High + 2.6f, plain, of.Cover, of.Oak, true);
                    m.Anchor("flag", new(tx + 1.6f, hall.High + 3.5f, z1 - 2.8f), Vector3.UnitY);
                }
                IberianGoods(m, -way * 3.4f, z1 + 0.42f, goods, of);
                break;
            }
            case 2:
            {
                bool shed = card.Way == 1;
                var (a, b) = shed ? Span(-hw, 2.1f) : (-hw, hw);
                float high = shed ? 6.3f : 6.6f;
                var hall = new IberianBody(a, b, z0, z1, high) { Top = IberianCap.Gable, Rise = (b - a) / 2 * 0.52f, Above = of.High, Below = of.Low, Split = of.High != of.Low ? 3.4f : 0, Cover = of.Cover, Oak = of.Oak, Floors = [3.4f], Sag = 0.12f, Verge = 0.03f, Eave = 0.02f, Party = !shed ? both : way > 0 ? Sides.Left : Sides.Right, Skirt = 0.95f };
                var front = new IberianFront(m, hall, of.Oak, of.Paint, 4);
                front.Door(0, 2.6f, 3.0f, Head.Round);
                IberianLoft(m, front, of, 0, 3.95f, 1.4f, 1.85f, shed ? 1.9f : 0);
                if (!shed) IberianLoft(m, front, of, 0, 6.75f, 1.2f, 1.45f, 3.6f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * (shed ? 2.55f : 3.5f);
                    front.Slit(x, 1.5f, 0.55f, 0.9f, shed ? Head.Flat : Head.Round);
                    if (shed) front.Window(x, 4.2f, 0.8f, 1.1f); else front.Window(x, 4.2f, 0.9f, 1.2f, true);
                }
                IberianRaise(m, hall, s => s == 0 ? front.Holes : s == 2 ? [plain.Door(0, 1.8f, 2.6f, Head.Round, of.Paint), plain.Glass(-2, 4.4f, 0.8f, 1.0f), plain.Glass(2, 4.4f, 0.8f, 1.0f)] : s == (way > 0 ? 1 : 3) && shed ? [plain.Glass(-5.5f, 4.6f, 0.7f, 0.8f), plain.Glass(0, 4.6f, 0.7f, 0.8f), plain.Glass(5.5f, 4.6f, 0.7f, 0.8f)] : []);
                front.Trim();
                gate = hall.Middle;
                if (shed)
                {
                    var (c, d) = Span(2.1f, hw);
                    IberianHouseOn(m, of with { High = of.Low }, new(c, d, z0 + 3.0f, z1 - 1.0f, 1, 3.0f, 0, R.Shed, null, U.Slits) { Kept = 0, Hidden = way > 0 ? Sides.Left : Sides.Right, Party = way > 0 ? Sides.Right : Sides.Left, Open = new(card.Stand, c, d, 5.0f, 1), Slope = 0.1f, Eave = 0.25f }, inside: rear => rear.Door(0, 1.3f, 2.2f, Head.Flat));
                    IberianGoods(m, (c + d) / 2, z1 - 2.2f, goods, of, 0.03f);
                    IberianGoods(m, (c + d) / 2 + way * 0.1f, z1 - 4.0f, (goods + 2) % 5, of, 0.03f);
                }
                else IberianGoods(m, way * 3.7f, z1 + 0.42f, goods, of);
                break;
            }
            case 3:
            {
                // Carts are loaded in the dry; what must not get damp is over their heads.
                float back = z1 - 7.4f;
                IberianBody hall = IberianHouseOn(m, of, new(-hw, hw, back, z1, 2, 3.7f, 3.0f, R.Eaves, null, U.Slits) { Open = new(card.Stand, -hw, hw, 3.6f, card.Stand == S.Posts ? 4 : 3), Party = both, Kept = 2, Bare = true, Slope = 0.42f }, front =>
                {
                    IberianLoft(m, front, of, -way * 1.8f, 4.0f, 1.4f, 1.85f, 1.7f);
                    IberianLoft(m, front, of, way * 3.6f, 4.0f, 1.4f, 1.85f, 0.4f);
                    foreach (float x in (ReadOnlySpan<float>)[-4.2f, 0.9f]) front.Window(way * x, 4.6f, 0.8f, 1.0f, card.High == C.White);
                }, inside: rear =>
                {
                    rear.Door(-way * 0.2f, 2.4f, 2.8f, Head.Round);
                    rear.Window(way * 3.6f, 1.4f, 0.9f, 1.1f, false, true);
                });
                Behind(back, 4.3f, 0.4f);
                gate = -way * 0.2f;
                quay = new(new(0, 0, z1 - 3.6f), Vector3.UnitX);
                IberianGoods(m, -way * 3.6f, z1 - 2.6f, goods, of, 0.03f);
                IberianGoods(m, way * 3.4f, z1 - 1.5f, (goods + 1) % 5, of, 0.03f);
                break;
            }
            default:
            {
                // Vaults do not burn, and neither does what is under them. A clerk counts it all from the tower.
                const float wide = 2 * hw / 3, tall = 3.3f, deep = 4.0f;
                var (a, b) = Span(-hw, hw - wide);
                var (c, d) = Span(hw - wide, hw);
                float[] into = [(a + b) / 2 - wide / 2, (a + b) / 2 + wide / 2];
                bool stony = low.Wall != KitMaterial.Plaster;
                uint shell = Mix(IberianLime(rng), White, 0.4f);
                var cellar = new IberianBody(a, b, z0, z1 - 0.3f, tall) { Top = IberianCap.None, Above = low with { Skirt = of.Low.Skirt }, Oak = of.Oak, Cover = of.Cover, Hidden = way > 0 ? Sides.Right : Sides.Left, Party = way > 0 ? Sides.Left : Sides.Right };
                var front = new IberianFront(m, cellar, of.Oak, of.Paint, 2);
                foreach (float x in into) front.Door(x - cellar.Middle, 2.1f, 2.75f, Head.Round);
                IberianRaise(m, cellar, s => s == 0 ? front.Holes : s == 2 ? [plain.Glass(-wide / 2, 1.9f, 0.7f, 0.8f), plain.Glass(wide / 2, 1.9f, 0.7f, 0.8f)] : []);
                front.Trim();
                IberianRaise(m, new IberianBody(c, d, z0, z1 - deep, tall) { Top = IberianCap.None, Above = low, Oak = of.Oak, Cover = of.Cover, Hidden = Sides.Front | (way > 0 ? Sides.Left : Sides.Right), Party = way > 0 ? Sides.Right : Sides.Left }, s => s == 2 ? [plain.Door(0, 1.3f, 2.2f, Head.Round, of.Paint)] : []);
                for (int i = 0; i < 3; i++)
                {
                    float x = i < 2 ? into[i] : (c + d) / 2, end = i < 2 ? z1 - 0.3f : z1 - deep + 0.05f;
                    IberianTunnel(m, x, wide / 2, z0, end, tall, 0.8f, KitMaterial.Plaster, shell, low.Wall, low.Tint, 0);
                    if (m.Near && i < 2) IberianEye(m, new(new(x, 0, end), Vector3.UnitX), 0, tall + 0.35f, 0.5f, 0.5f);
                }
                IberianBody tower = IberianHouseOn(m, of, new(c, d, z1 - deep, z1, 3, 3.5f, 2.8f, card.Way == 0 ? R.Hip : R.Merlons, null, U.Shutters) { Kept = 3, Bays = 1, Eave = 0.02f, Slope = 0.6f, Party = way > 0 ? Sides.Right : Sides.Left }, f =>
                {
                    f.Door(0, 1.1f, 2.2f, Head.Round);
                    if (card.Way == 0) { f.Twin(0, 7.05f, 1.5f, 1.45f, IberianHead.Round); f.Shut(-1.2f, 6.4f, 1.2f, 9); }
                    f.Later(() => IberianArms(m, f.Plane(3), way * 1.0f, 2.5f, 0.7f, stone, of.Dye));
                }, more: s => s == 2 ? [plain.Glass(0, 6.9f, 0.7f, 1.1f, Head.Round)] : s == (way > 0 ? 3 : 1) ? [plain.Glass(0, 6.9f, 0.7f, 1.1f, Head.Round)] : []);
                if (card.Way == 0 && !m.Far) IberianCornice(m, c, d, z1 - deep, z1, tower.High - 0.18f, 0.1f, 0.02f, Mix(of.High.Frame, White, 0.4f));
                m.Anchor("flag", new((c + d) / 2, tower.Peak + 0.1f, z1 - deep / 2), Vector3.UnitY);
                gate = (c + d) / 2;
                IberianGoods(m, (a + b) / 2, z1 + 0.2f, goods, of);
                break;
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", quay.At(gate + s * 1.75f, 2.4f, 0.25f), Vector3.UnitZ);
        m.Mesh.Footprint = new(5.5f, 9);
        return m.Mesh;

        // The long store behind a house on the quay, its gable to the yards.
        void Behind(float front, float high, float slope) =>
            IberianRaise(m, new IberianBody(-hw, hw, z0, front, high) { Top = IberianCap.Gable, Rise = hw * slope, Above = low, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front, Party = both, Skirt = 0, Eave = 0.02f, Verge = 0.05f },
                s => s == 2 ? [plain.Door(0, 1.8f, 2.6f, Head.Round, of.Paint), plain.Glass(-3, 1.6f, 0.8f, 1.0f), plain.Glass(3, 1.6f, 0.8f, 1.0f)] : []);
    }

    /// <summary>A door high in a front, through which goods go in and out, and its hoist.</summary>
    /// <param name="drop">How far the load hangs down; 0 if there is no hoist of its own.</param>
    private static void IberianLoft(Mason m, IberianFront front, IberianMakings of, float x, float y, float w, float h, float drop)
    {
        front.Add(front.Skin(y).Door(x, w, h, Head.Flat, of.Paint) with { Y = y, Fill = Fill.Boards, Frame = 0.14f });
        if (drop > 0) front.Later(() => IberianHoist(m, front.Plane(y), x, y + h + 0.42f, 0.85f, drop, of.Oak));
    }

    /// <summary>What the last ship brought, not two metres wide and less than one deep.</summary>
    /// <param name="kind">0 bales, 1 casks, 2 jars, 3 crates and a coil of rope, 4 sacks.</param>
    private static void IberianGoods(Mason m, float x, float z, int kind, in IberianMakings of, float y = 0)
    {
        if (m.Far) return;
        float way = of.Side;
        uint wood = Rgb(0.95f, 0.80f, 0.62f);
        switch (kind)
        {
            case 0:
                IberianBales(m, x - 0.43f, z + 0.05f, of.Oak, 0);
                break;
            case 1:
                for (int i = 0; i < 2; i++) CampCask(m, Times(wood, 0.9f + 0.1f * i), x + way * (0.45f - 0.82f * i), y, z - 0.03f, 0.37f, 1.0f, i == 0);
                if (m.Near) CampCask(m, Times(wood, 0.8f), x + way * 1.02f, y, z + 0.12f, 0.24f, 0.62f, false);
                break;
            case 2:
                for (int i = 0; i < m.Pick(4, 3, 0); i++) IberianJar(m, x + way * (0.85f - 0.56f * i), z + 0.1f * (i % 2) - 0.05f, y, 0.25f - 0.02f * (i % 3), 0.85f - 0.1f * (i % 3), Rgb(0.90f, 0.62f + 0.05f * (i % 2), 0.44f));
                break;
            case 3:
                CampCrate(m, wood, x - way * 0.35f, y, z, 0.8f, 0.6f, 0.62f, 0.06f);
                if (m.Near) CampCrate(m, Times(wood, 0.86f), x - way * 0.3f, y + 0.6f, z, 0.6f, 0.42f, 0.5f, -0.14f);
                m.Lathe(KitMaterial.Rope, Rgb(0.86f, 0.76f, 0.60f), x + way * 0.6f, z + 0.02f, m.Pick(12, 7, 4), [new(0.38f, y), new(0.40f, y + 0.12f), new(0.36f, y + 0.27f), new(0.24f, y + 0.27f), new(0.2f, y + 0.05f), new(0.01f, y + 0.05f)]);
                break;
            default:
                for (int i = 0; i < m.Pick(4, 2, 0); i++) CampFullSack(m, Rgb(0.95f, 0.86f - 0.04f * (i % 2), 0.70f), x + way * (0.75f - 0.5f * i), y, z + 0.08f * (i % 2), 0.25f, 0.72f - 0.06f * (i % 3), i == 1, IberianStraw);
                break;
        }
    }
}
