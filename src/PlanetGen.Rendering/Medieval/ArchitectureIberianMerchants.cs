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

// Where Iberian money lives: great gates with arms over them, corner towers, loggias, and lookouts from which one counts one's ships.
public static partial class Architecture
{
    /// <summary>Ring is built about a court, Casona stands on arches with a balcony between two walls, Loggia has its stair outside, Lookout a tower on its terrace.</summary>
    internal enum IberianPlan { Ring, Palace, Casona, Tower, Loggia, Lookout, Frame }

    /// <param name="Back">Behind it: 1 a yard, 2 a yard with a wing in it.</param>
    private readonly record struct IberianMerchantCard(IberianPlan Plan, C Low, C High, int Floors, R Crest, int Clay, U Upper, int Back);

    private static readonly IberianMerchantCard[] IberianMerchantPack =
    [
        new(IberianPlan.Ring, C.Gold, C.Gold, 2, R.Arches, 0, U.Balconies, 0),
        new(IberianPlan.Lookout, C.White, C.White, 3, R.Mirador, 0, U.Box, 1),
        new(IberianPlan.Casona, C.Rubble, C.Rubble, 2, R.Eaves, 1, U.Corridor, 2),
        new(IberianPlan.Palace, C.Brick, C.Brick, 3, R.Arches, 4, U.Twins, 1),
        new(IberianPlan.Tower, C.Toledo, C.Toledo, 2, R.Eaves, 2, U.Balconies, 1),
        new(IberianPlan.Loggia, C.Gold, C.Gold, 3, R.Hip, 0, U.Twins, 2),
        new(IberianPlan.Palace, C.Ochre, C.Ochre, 3, R.Posts, 2, U.Balconies, 2),
        new(IberianPlan.Frame, C.Rubble, C.Studs, 3, R.Gable, 1, U.Corridor, 1),
        new(IberianPlan.Ring, C.White, C.White, 2, R.Posts, 0, U.Balconies, 0),
        new(IberianPlan.Tower, C.White, C.White, 2, R.Terrace, 0, U.Box, 2),
        new(IberianPlan.Palace, C.Earth, C.Earth, 2, R.Merlons, 0, U.Twins, 2),
        new(IberianPlan.Casona, C.Toledo, C.Oxblood, 3, R.Eaves, 3, U.Corridor, 1)
    ];

    private static KitMesh IberianMerchantHouse(int seed, int lod)
    {
        IberianMerchantCard card = IberianMerchantPack[(seed & 0x7fffffff) % IberianMerchantPack.Length];
        if (card.Plan == IberianPlan.Ring) return IberianPatioHouse(seed, lod, card.Low == C.Gold ? 3 : 0);
        const float hw = 4.4f, z0 = -6.35f;
        var rng = new Rng(seed * 19 + 3);
        var m = new Mason("iberian merchant house", seed, lod);
        var of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float side = of.Side, ground = Draw(rng, 3.5f, 3.8f), each = Draw(rng, 2.95f, 3.2f), z1 = 6.1f, zb = -1.9f;
        int extra = of.Extra;
        uint stone = Mix(IberianGold(rng), White, 0.45f), field = extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f);
        var trade = (IberianTrade)(1 + rng.NextInt(9));
        var house = new IberianHouse(-hw, hw, zb, z1, card.Floors, ground, each, card.Crest, null, card.Upper) { Party = Sides.Left | Sides.Right, Kept = 7, Slope = 0.4f };
        List<Opening> Rear(int s)
        {
            if (s != 2) return [];
            var holes = new List<Opening>();
            for (int k = 1; k < card.Floors; k++) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(of.Plain.Glass(t * hw * 0.45f, ground + each * (k - 1) + 0.9f, 0.8f, 1.2f) with { Frame = m.Near ? 0.12f : 0 });
            return holes;
        }
        // The gate of the family, with their arms over it.
        void Gate(IberianFront front, float x, float w, float h, bool arms)
        {
            if (card.Low is C.Gold or C.Ochre) front.Add(front.Skin(0).Door(x, w, h, Head.Round, of.Paint) with { Frame = 0.5f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Depth = 0.45f });
            else front.Moorish(x, w, h, field, card.Low == C.Brick ? IberianHead.Keel : IberianHead.Horseshoe);
            front.Later(() => { foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", front.Plane(0).At(x + s * (w / 2 + 0.75f), 2.1f, 0.25f), Vector3.UnitZ); });
            if (!arms) return;
            front.Later(() => IberianArms(m, front.Plane(ground), x, ground + each * 0.36f, 1.05f, stone, of.Dye));
            front.Shut(x - 0.95f, ground, x + 0.95f, ground + each - 0.1f);
        }

        IberianBody body;
        float smokeX = -side * (hw - 0.7f), smokeZ = zb + 1.2f;
        switch (card.Plan)
        {
            case IberianPlan.Palace:
                float gx = (extra % 3 - 1) * 0.7f;
                body = IberianHouseOn(m, of, house with { Bays = 3 }, f =>
                {
                    Gate(f, gx, 1.75f, 2.95f, true);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) f.Window((s * hw + gx + s * 1.1f) / 2, 1.45f, 0.95f, 1.35f, false, true);
                }, null, Rear);
                break;
            case IberianPlan.Lookout:
                body = IberianHouseOn(m, of, house, f =>
                {
                    Gate(f, side * 1.9f, 1.6f, 2.8f, false);
                    f.Window(-side * 0.7f, 1.45f, 0.9f, 1.35f, false, true);
                    f.Window(-side * 3.0f, 1.45f, 0.9f, 1.35f, false, true);
                }, null, Rear);
                // From up there one sees the sails before the harbour master does.
                float deck = m.Far ? body.High : body.Deck, tx = side > 0 ? -hw + 0.02f : hw - 3.02f, top = body.Deck + 6.4f;
                IberianLookout(m, tx, tx + 3.0f, z1 - 3.9f, z1 - 0.75f, deck, top, of.Plain, of.Cover, of.Oak, true);
                if (!m.Far)
                    for (int s = 0; s < 4; s++)
                    {
                        Facade f = Facade.Around(s, tx, tx + 3.0f, z1 - 3.9f, z1 - 0.75f);
                        float half = s % 2 == 0 ? 1.5f : 1.575f;
                        m.Slab(f, KitMaterial.Ashlar, of.High.Frame, -half + 0.01f, half - 0.01f, top - 2.35f + (s % 2) * 0.007f, top - 2.2f + (s % 2) * 0.007f, 0.08f - (s % 2) * 0.007f);
                        IberianEye(m, f, 0, top - 3.9f, 0.5f, 0.95f);
                    }
                m.Anchor("window", new(tx + 1.5f, top - 0.9f, z1 - 0.73f), Vector3.UnitZ);
                m.Anchor("flag", new(tx + 1.5f, top + 0.75f, z1 - 2.3f), Vector3.UnitY);
                IberianStairHead(m, side > 0 ? hw - 2.4f : -hw + 0.3f, side > 0 ? hw - 0.3f : -hw + 2.4f, zb + 0.02f, zb + 2.6f, body.High, body.Deck, of.High, of.Cover, of.Paint);
                IberianOnTerrace(m, -hw + 0.4f, hw - 0.4f, zb + 2.9f, z1 - 4.2f, body.Deck, side, extra, of.Oak, of.Dye);
                smokeZ = zb + 0.7f;
                break;
            case IberianPlan.Casona:
                float zf = 5.7f;
                body = IberianHouseOn(m, of with { Low = of.Low with { Quoins = false } }, house with
                {
                    Z1 = zf, Eave = 0.95f, Bays = 3, Open = new(card.Low == C.Rubble ? S.Piers : S.Pointed, -hw + 0.75f, hw - 0.75f, 2.7f, 2), Bare = true
                }, f =>
                {
                    for (int k = 1; k < card.Floors; k++)
                    {
                        float y = ground + each * (k - 1);
                        for (int i = -1; i <= 1; i++) if (k == 1 || i != 0) f.Add(f.Skin(y).Glass(i * 2.6f, y + 0.04f, 1.0f, 2.15f)); else f.Window(0, y + 0.9f, 0.9f, 1.2f);
                        if (k == card.Floors - 1) f.Corridor(-hw + 0.36f, hw - 0.36f, y, y + each - 0.2f, false, false, 0.86f);
                        else for (int i = -1; i <= 1; i++) { float x = i * 2.6f; f.Later(() => IberianBalcony(m, f.Plane(y), x - 0.8f, x + 0.8f, y + 0.02f, 0.62f, stone, Rgb(0.62f, 0.58f, 0.56f), true, 0.32f)); }
                    }
                }, f =>
                {
                    f.Door(side * 0.9f, 1.5f, 2.6f, Head.Round);
                    f.Window(-side * 1.9f, 1.3f, 0.95f, 1.2f, false, true);
                }, Rear);
                // Between two walls of cut stone the gallery is safe from the neighbours' fires.
                float gy = ground + each * (card.Floors - 2), gh = body.High - 0.02f, low = gh - 0.9f * house.Slope;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float a = s > 0 ? hw - 0.34f : -hw, b = a + 0.34f;
                    float y = gy - 0.05f, ze = zf + 0.9f;
                    m.Quad(KitMaterial.Ashlar, stone, new(a, y, ze), new(b, y, ze), new(b, low, ze), new(a, low, ze));
                    m.Quad(KitMaterial.Ashlar, stone, new(a, y, zf), new(b, y, zf), new(b, y, ze), new(a, y, ze));
                    m.Quad(KitMaterial.Ashlar, stone, new(b, y, ze), new(b, y, zf), new(b, gh, zf), new(b, low, ze));
                    m.Quad(KitMaterial.Ashlar, stone, new(a, y, zf), new(a, y, ze), new(a, low, ze), new(a, gh, zf));
                    if (!m.Far) m.Taper(KitMaterial.Ashlar, stone, (a + b) / 2, gy - 0.6f, zf + 0.2f, 0.33f, 0.4f, 0.33f, 0.4f, 0.55f, false, true);
                }
                break;
            case IberianPlan.Tower:
                body = IberianTowered(m, of, card, house, side, field, stone, trade);
                smokeX = -side * (hw - 1.4f);
                break;
            case IberianPlan.Loggia:
                body = IberianLoggia(m, of, house, side, stone);
                smokeX = side * (hw - 1.2f);
                break;
            default:
                body = IberianHouseOn(m, of, house with { Z1 = 5.85f, Jetty = 0.38f, Slope = 0.52f, Bays = 3, Door = D.Arch, Trade = trade, Awning = 1 + extra % 2, Verge = 0.32f }, f =>
                {
                    float y = ground + each * 2 + 0.35f;
                    f.Add(of.High.Door(0, 1.15f, 1.6f, Head.Flat, of.Paint) with { Y = y });
                    f.Later(() => IberianHoist(m, f.Plane(y), 0, y + 1.95f, 0.85f, 2.0f, of.Oak));
                }, null, Rear);
                break;
        }
        if (m.Near && card.Plan is IberianPlan.Palace or IberianPlan.Tower) IberianBales(m, -side * (hw - 1.1f), z1 + 0.42f, of.Oak, extra);
        IberianStack(m, of, body, smokeX, smokeZ, extra % 3);
        IberianBehind(m, hw, z0, zb, card.Back, side, ground, card.Plan == IberianPlan.Tower ? ground + 0.6f : body.High, of.Low, of.Cover, of.Oak, of.Paint, extra);
        m.Mesh.Footprint = new(4.5f, 6.5f);
        return m.Mesh;
    }

    /// <summary>A small dark hole high in a wall, with a round head; seen only from below.</summary>
    private static void IberianEye(Mason m, in Facade f, float x, float y, float w, float h)
    {
        float r = w / 2;
        m.Poly(KitMaterial.Plaster, IberianDark, [f.At(x - r, y, 0.012f), f.At(x + r, y, 0.012f), f.At(x + r, y + h - r, 0.012f), f.At(x + r * 0.6f, y + h - r * 0.2f, 0.012f), f.At(x - r * 0.6f, y + h - r * 0.2f, 0.012f), f.At(x - r, y + h - r, 0.012f)]);
    }

    /// <summary>What came in with the last mules: bales of wool, corded, and a cask.</summary>
    private static void IberianBales(Mason m, float x, float z, uint oak, int kind)
    {
        uint cloth = Rgb(0.93f, 0.86f, 0.72f), rope = Rgb(0.8f, 0.7f, 0.55f);
        void Bale(float bx, float by, float bz)
        {
            m.Block(KitMaterial.Canvas, cloth, bx, by, bz, 0.78f, 0.46f, 0.5f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Rope, rope, bx + s * 0.2f, by + 0.004f, bz, 0.045f, 0.47f, 0.52f, Sides.Bottom);
        }
        Bale(x, 0, z - 0.1f);
        Bale(x + 0.86f, 0, z - 0.06f);
        if (kind % 2 == 0) Bale(x + 0.4f, 0.46f, z - 0.08f);
        else IberianJar(m, x - 0.68f, z - 0.1f, 0, 0.24f, 0.8f, Rgb(0.90f, 0.62f, 0.44f));
    }

    /// <summary>The house beside a tower of the same family, one storey and a half higher than its roof.</summary>
    private static IberianBody IberianTowered(Mason m, IberianMakings of, IberianMerchantCard card, IberianHouse h, float side, uint field, uint stone, IberianTrade trade)
    {
        const float hw = 4.4f, tw = 3.5f;
        float tx0 = side > 0 ? hw - tw : -hw, tx1 = tx0 + tw, attic = h.Ground + h.Each * (h.Floors - 1), tz0 = h.Z1 - 3.9f;
        bool terrace = card.Crest == R.Terrace;
        IberianBody body = IberianHouseOn(m, of, h with { X0 = side > 0 ? -hw : tx1, X1 = side > 0 ? tx0 : hw, Z1 = h.Z1 - 0.18f, Bays = 2, Kept = 4, Party = side > 0 ? Sides.Left : Sides.Right }, f =>
        {
            f.Moorish(side * 0.9f, 1.5f, 2.75f, field, terrace ? IberianHead.Horseshoe : IberianHead.Keel);
            f.Window(-side * 1.45f, 1.45f, 0.95f, 1.3f, false, true);
        }, null, s => s == 2 ? [of.Plain.Glass(0, h.Ground + 0.9f, 0.8f, 1.2f)] : []);
        float high = attic + (terrace ? 3.9f : 5.4f);
        var tower = new IberianBody(tx0, tx1, tz0, h.Z1, high)
        {
            Top = terrace ? IberianCap.Hip : IberianCap.Merlons, Rise = 1.15f, Eave = 0.02f, Verge = 0.02f, Below = of.Low, Above = of.High, Cover = of.Cover, Oak = of.Oak, Floors = [h.Ground, attic, attic + 2.7f], Skirt = 0.95f
        };
        var front = new IberianFront(m, tower, of.Oak, of.Paint, 4);
        front.Window(0, 1.45f, 0.9f, 1.3f, false, true);
        front.Later(() => IberianArms(m, front.Plane(h.Ground), 0, h.Ground + 0.7f, 0.95f, stone, of.Dye));
        front.Twin(0, attic + 0.75f, 1.5f, 1.6f, terrace ? IberianHead.Horseshoe : IberianHead.Round);
        if (!terrace) front.Slit(0, attic + 3.45f, 0.5f, 0.9f, Head.Round);
        IberianRaise(m, tower, s => s == 0 ? front.Holes : [of.Plain.Glass(0, high - 2.2f, 0.7f, 1.2f, Head.Round)]);
        front.Trim();
        if (terrace && !m.Far) IberianCornice(m, tx0, tx1, tz0, h.Z1, high - 0.18f, 0.1f, 0.02f, Mix(of.High.Frame, White, 0.4f));
        // Behind the tower the house is lower.
        IberianSkin plain = of.Plain;
        IberianRaise(m, new IberianBody(tx0, tx1, h.Z0, tz0, h.Ground + 0.7f) { Top = IberianCap.Fore, Rise = 1.25f, Hidden = Sides.Front, Above = plain, Cover = of.Cover, Oak = of.Oak, Party = side > 0 ? Sides.Right : Sides.Left, Skirt = 0, Eave = 0.1f }, s => []);
        return body;
    }

    /// <summary>A stone block with its door at the head of a stair, and beside it a loggia over the arch of the stores.</summary>
    private static IberianBody IberianLoggia(Mason m, IberianMakings of, IberianHouse h, float side, uint stone)
    {
        const float hw = 4.4f, bw = 4.3f, zf = 5.75f;
        float bx0 = side > 0 ? hw - bw : -hw, bx1 = bx0 + bw, ground = 2.9f, head = 3.2f;
        IberianBody block = IberianHouseOn(m, of, h with { X0 = bx0, X1 = bx1, Z1 = zf, Ground = ground, Bays = 1, Kept = 4, Bare = true, Party = side > 0 ? Sides.Right : Sides.Left, Eave = 0.02f }, f =>
        {
            float land = -side * (bw / 2 - 0.95f), up = ground + 0.02f;
            f.Add(f.Skin(up).Door(land, 1.1f, 2.2f, Head.Round, of.Paint) with { Y = up, Frame = 0.32f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone });
            f.Later(() => IberianStair(m, f.Plane(0), side * (bw / 2 - 0.1f), -side * (bw / 2 - 1.75f), ground, 1.7f, 0.95f, KitMaterial.Ashlar, stone));
            f.Later(() => IberianArms(m, f.Plane(up), side * 0.95f, up + 0.85f, 0.95f, stone, of.Dye));
            f.Twin(0, ground + h.Each + 0.7f, 1.7f, 1.6f, IberianHead.Round);
        }, null, s => s == 2 ? [of.Plain.Glass(0, ground + 0.9f, 0.8f, 1.2f), of.Plain.Glass(0, ground + h.Each + 0.9f, 0.8f, 1.2f)] : [of.Plain.Glass(1.0f, ground + h.Each + 1.0f, 0.7f, 1.1f, Head.Round)]);
        float x0 = side > 0 ? -hw : bx1, x1 = side > 0 ? bx0 : hw, half = (x1 - x0) / 2;
        IberianSkin skin = of.High with { Quoins = false };
        var wing = new IberianBody(x0, x1, h.Z0, zf - 0.12f, ground + head)
        {
            Top = IberianCap.Eaves, Rise = 1.45f, Above = skin, Below = skin, Cover = of.Cover, Oak = of.Oak, Party = side > 0 ? Sides.Left : Sides.Right, Hidden = side > 0 ? Sides.Right : Sides.Left, Sill = ground + 0.85f, Floors = [ground], Skirt = 0.95f, Eave = 0.4f
        };
        var front = new IberianFront(m, wing, of.Oak, of.Paint, 3);
        front.Add(skin.Door(0, 2.3f, 2.4f, Head.Round, of.Oak) with { Frame = 0.42f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Depth = 0.4f });
        IberianRaise(m, wing, s => s == 0 ? front.Holes : s == 2 ? [skin.Door(0, 1.0f, 2.1f, Head.Flat, of.Paint), skin.Glass(0, ground + 0.9f, 0.8f, 1.2f)] : []);
        IberianSolana(m, new Facade(new(wing.Middle, 0, wing.Z1), Vector3.UnitX), half, ground, head, 2.2f, 3, true, skin.Wall, skin.Tint, of.Oak, new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, stone, stone) { Ring = KitMaterial.Ashlar });
        front.Trim();
        return block;
    }
}
