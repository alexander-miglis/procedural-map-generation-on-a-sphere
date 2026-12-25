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

// Where a town of the south brews: halls for casks, lofts for malt, and the kiln with its hood.
public static partial class Architecture
{
    // ---- What a brewer has --------------------------------------------------------------------------

    /// <summary>A cask on its side, one end towards +z.</summary>
    private static void IberianButt(Mason m, float x, float y, float z, float r, float length, uint tint)
    {
        if (m.Far) return;
        using var _ = m.Within(Matrix4x4.CreateRotationX(QuarterTurn) * Matrix4x4.CreateTranslation(x, y, z));
        int sides = m.Pick(9, 6, 4);
        float h = length / 2, head = r * 0.82f;
        if (m.Middle) { m.Lathe(KitMaterial.Planks, tint, 0, 0, sides, [new(0.01f, -h), new(r * 0.93f, -h), new(r * 0.93f, h), new(0.01f, h)]); return; }
        m.Lathe(KitMaterial.Planks, tint, 0, 0, sides, [new(0.01f, -h), new(head, -h), new(r, -h * 0.35f), new(r, h * 0.35f), new(head, h), new(head * 0.86f, h), new(head * 0.86f, h - 0.05f), new(0.01f, h - 0.049f)]);
        m.Lathe(KitMaterial.Iron, Rgb(1, 0.94f, 0.88f), 0, 0, sides, [new(r * 0.99f, h * 0.4f - 0.05f), new(r + 0.006f, h * 0.4f - 0.04f), new(r + 0.006f, h * 0.4f + 0.04f), new(r * 0.95f, h * 0.4f + 0.05f)]);
        m.Lathe(KitMaterial.Planks, Times(tint, 0.6f), 0, 0, 4, [new(0.05f, h - 0.06f), new(0.04f, h + 0.05f), new(0.01f, h + 0.05f)]);
    }

    /// <summary>Casks lying side by side on two timbers, one row or two.</summary>
    private static void IberianButts(Mason m, float x, float z, float y, float r, int count, int rows, uint tint, uint oak)
    {
        if (m.Far) return;
        float step = 2.06f * r, length = 2.5f * r, wide = count * step;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (m.Near || s > 0) m.Block(KitMaterial.Timber, oak, x, y, z + s * length * 0.3f, wide, 0.14f, 0.16f);
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < count - j; i++)
                IberianButt(m, x + (i - (count - 1 - j) / 2f) * step, y + 0.1f + r + j * r * 1.78f, z, r, length, Times(tint, 0.9f + 0.05f * ((i * 2 + j) % 3)));
    }

    /// <summary>A little house of slats astride a ridge, to let out steam, smoke or the damp of the malt.</summary>
    /// <param name="ridge">Height of the ridge it stands on, and <paramref name="foot"/> where its walls begin.</param>
    /// <param name="turned">The ridge below it runs away from the street.</param>
    private static void IberianLouvre(Mason m, float x, float z, float foot, float ridge, float along, float across, float tall, uint oak, in IberianCover cover, bool turned)
    {
        using var _ = m.At(x, 0, z, turned ? QuarterTurn : 0);
        float top = ridge + tall, a = along / 2, c = across / 2, rise = c * 0.8f;
        uint dark = Times(oak, 0.4f);
        IberianRaise(m, new IberianBody(-a, a, -c, c, top) { Foot = foot, Top = IberianCap.Eaves, Rise = rise, Eave = 0.2f, Above = new IberianSkin(KitMaterial.Planks, oak, 0, KitMaterial.Timber, oak, false), Cover = cover, Oak = oak, Skirt = 0, Party = Sides.Front | Sides.Right | Sides.Back | Sides.Left }, _ => []);
        for (int s = 0; s < 4; s++)
        {
            if (m.Far && s != (turned ? 1 : 0)) continue;
            Facade f = Facade.Around(s, -a, a, -c, c);
            float half = (s % 2 == 0 ? a : c) - 0.12f, low = ridge + 0.1f;
            m.Quad(KitMaterial.Planks, dark, f.At(-half, low, 0.012f), f.At(half, low, 0.012f), f.At(half, top - 0.1f, 0.012f), f.At(-half, top - 0.1f, 0.012f));
            if (!m.Near) continue;
            int slats = Math.Max(2, (int)MathF.Round((top - 0.1f - low) / 0.2f));
            for (int i = 0; i < slats; i++)
            {
                float y = low + (top - 0.1f - low) * (i + 0.15f) / slats;
                m.Both(KitMaterial.Planks, Times(oak, 1.1f), f.At(-half, y, 0.11f), f.At(half, y, 0.11f), f.At(half, y + 0.15f, 0.018f), f.At(-half, y + 0.15f, 0.018f), f.Right);
            }
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, f.At(t * (half + 0.045f), low - 0.05f, 0.05f), f.At(t * (half + 0.045f), top - 0.07f, 0.05f), 0.09f, 0.11f + 0.004f * (s % 2));
        }
    }

    /// <summary>The roof of a malt kiln: a steep pyramid of tiles, and on it a wooden hood that turns its back to the wind.</summary>
    /// <param name="half">Of the square tower below.</param>
    private static void IberianCowl(Mason m, float x, float z, float half, float y, float rise, in IberianCover cover, uint wood)
    {
        const float neck = 0.42f;
        float eave = m.Far ? 0 : 0.26f, foot = y - (m.Far ? 0 : 0.2f), top = y + rise;
        m.Taper(cover.Pan, cover.Under, x, foot, z, 2 * (half + eave), 2 * (half + eave), 2 * neck, 2 * neck, top - foot, false, !m.Far);
        if (m.Near)
        {
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - half - eave, x + half + eave, z - half - eave, z + half + eave);
                float h = half + eave, back = h - neck;
                IberianPipes(m, f.At(-h, foot), f.At(h, foot), f.At(neck, top, -back), f.At(-neck, top, -back), cover.Over, 0.4f, cover.Pipe);
            }
        }
        m.Taper(KitMaterial.Planks, wood, x, top - 0.05f, z, 0.98f, 0.98f, 0.74f, 0.74f, m.Far ? 0.9f : 0.75f, m.Far);
        if (m.Far) return;
        // The hood leans forward over its mouth.
        float up = top + 0.7f;
        Vector3 P(float px, float py, float pz) => new(x + px, up + py, z + pz);
        Vector3 a = P(-0.42f, 0, 0.42f), b = P(0.42f, 0, 0.42f), c = P(0.42f, 0, -0.42f), d = P(-0.42f, 0, -0.42f), e = P(-0.12f, 1.05f, 0.5f), g = P(0.12f, 1.05f, 0.5f), h0 = P(-0.12f, 1.1f, 0.22f), h1 = P(0.12f, 1.1f, 0.22f);
        m.Quad(KitMaterial.Planks, wood, c, d, h0, h1);
        m.Quad(KitMaterial.Planks, wood, d, a, e, h0);
        m.Quad(KitMaterial.Planks, wood, b, c, h1, g);
        m.Quad(KitMaterial.Planks, wood, e, g, h1, h0);
        m.Quad(KitMaterial.Planks, wood, d, c, b, a);
        m.Quad(KitMaterial.Planks, Times(wood, 0.25f), a, b, g, e);
        if (m.Near) m.Beam(KitMaterial.Timber, wood, P(0, 0.5f, -0.1f), P(0, 0.62f, -1.15f), 0.07f, 0.07f);
    }

    /// <summary>A wall about a yard, tiled on top.</summary>
    private static void IberianBound(Mason m, in IberianSkin skin, uint clay, float x0, float x1, float z0, float z1, float h, Sides skip = Sides.None)
    {
        m.Box(skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall, skin.Tint, new(x0, 0, z0), new(x1, h, z1), skip | Sides.Bottom | Sides.Top);
        if (m.Far) m.Quad(KitMaterial.RoofTile, clay, new(x0, h, z1), new(x1, h, z1), new(x1, h, z0), new(x0, h, z0));
        else m.Box(KitMaterial.RoofTile, clay, new(x0, h, z0), new(x1, h + 0.1f, z1));
    }

    // ---- The brewery --------------------------------------------------------------------------------

    /// <param name="Plan">0 a gabled hall and an open wing, 1 three naves, 2 a long house with a kiln, 3 a yard between two wings, 4 a terrace with the malt in a house of slats.</param>
    private readonly record struct IberianBrewCard(int Plan, C Low, C High, int Clay, S Stand = S.None);

    private static readonly IberianBrewCard[] IberianBrewPack =
    [
        new(0, C.White, C.White, 0, S.Piers),
        new(2, C.Rubble, C.Rubble, 1),
        new(4, C.Ochre, C.Ochre, 0, S.Piers),
        new(1, C.White, C.White, 3),
        new(3, C.Brick, C.Brick, 0),
        new(0, C.Rubble, C.Studs, 1, S.Posts),
        new(2, C.White, C.White, 2),
        new(1, C.Toledo, C.Toledo, 0),
        new(4, C.White, C.White, 1, S.Pointed),
        new(3, C.Gold, C.Rose, 2)
    ];

    private static KitMesh IberianBrewery(int seed, int lod)
    {
        const float hw = 6.35f, z0 = -6.85f, z1 = 6.5f;
        var rng = new Rng(seed * 41 + 5);
        var m = new Mason("iberian brewery", seed, lod);
        IberianBrewCard card = IberianBrewPack[(seed & 0x7fffffff) % IberianBrewPack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float way = of.Side;
        uint cask = Choose(rng, [Rgb(0.95f, 0.76f, 0.56f), Rgb(0.80f, 0.60f, 0.46f), Rgb(1, 0.84f, 0.64f)]), hood = Choose(rng, [Rgb(1, 0.98f, 0.92f), Rgb(0.80f, 0.70f, 0.60f)]);
        IberianSkin plain = of.Plain;
        // Two marks on a line from the middle to the side the house turns to, in order from left to right.
        (float, float) Span(float a, float b) => way > 0 ? (a, b) : (-b, -a);
        void Loft(IberianFront front, float x, float y, float w = 1.2f, float h = 1.7f)
        {
            front.Add(front.Skin(y).Door(x, w, h, Head.Flat, of.Paint) with { Y = y, Fill = Fill.Boards, Frame = 0.14f });
            front.Later(() => IberianHoist(m, front.Plane(y), x, y + h + 0.42f, 0.85f, 1.9f, of.Oak));
        }
        float stackX, stackZ, stackTop;
        switch (card.Plan)
        {
            case 0:
            {
                // Under the gable the vats, above them the malt; the full casks wait in the shade of the wing.
                float high = Draw(rng, 5.6f, 6.0f);
                var (a, b) = Span(-hw, 1.35f);
                var (c, d) = Span(1.35f, hw);
                var hall = new IberianBody(a, b, z0, z1, high) { Top = IberianCap.Gable, Rise = 1.9f, Above = of.High, Below = of.Low, Split = of.High != of.Low ? 3.4f : 0, Cover = of.Cover, Oak = of.Oak, Floors = [3.4f], Sag = 0.12f, Verge = 0.03f, Eave = 0.05f, Party = way > 0 ? Sides.Left : Sides.Right };
                var front = new IberianFront(m, hall, of.Oak, of.Paint, 3);
                front.Door(0, 2.5f, 3.0f, Head.Round);
                Loft(front, 0, 4.1f);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    front.Slit(s * 2.5f, 1.5f, 0.5f, 0.9f, Head.Round);
                    if (hall.Split == 0) front.Add(front.Skin(4).Glass(s * 2.3f, 4.3f, 0.7f, 0.7f, Head.Circle)); else front.Window(s * 2.3f, 4.2f, 0.8f, 1.1f);
                }
                IberianRaise(m, hall, s => s == 0 ? front.Holes : s == 2 ? [plain.Door(0, 1.4f, 2.3f, Head.Flat, of.Paint), plain.Glass(-2, 4.2f, 0.7f, 0.9f), plain.Glass(2, 4.2f, 0.7f, 0.9f)] : s == (way > 0 ? 1 : 3) ? [plain.Glass(-3, 4.6f, 0.6f, 0.6f), plain.Glass(0.6f, 4.6f, 0.6f, 0.6f), plain.Glass(4, 4.6f, 0.6f, 0.6f)] : []);
                front.Trim();
                IberianLouvre(m, hall.Middle, -1.2f, hall.High + 0.6f, hall.Peak, 2.6f, 1.5f, 0.9f, of.Oak, of.Cover, true);
                IberianHouseOn(m, of with { High = of.Low }, new(c, d, z0 + 3.2f, z1 - 0.9f, 1, 3.0f, 0, R.Shed, null, U.Slits) { Kept = 0, Hidden = way > 0 ? Sides.Left : Sides.Right, Party = way > 0 ? Sides.Right : Sides.Left, Open = new(card.Stand, c, d, 3.4f, 2), Slope = 0.2f }, inside: rear => rear.Door(way * -1.3f, 1.0f, 2.1f, Head.Flat));
                IberianButts(m, (c + d) / 2 + way * 0.5f, z1 - 3.3f, 0.03f, 0.48f, 3, 2, cask, of.Oak);
                foreach (int s in (ReadOnlySpan<int>)[0, 1]) CampCask(m, Times(cask, 1 - 0.1f * s), hall.Middle + way * (1.9f + 0.85f * s), 0, z1 + 0.42f, 0.38f, 1.0f, s == 0);
                (stackX, stackZ, stackTop) = (way * 2.1f, z0 + 2.4f, hall.Peak + 1.6f);
                IberianRaise(m, new IberianBody(way > 0 ? 1.35f : -4.6f, way > 0 ? 4.6f : -1.35f, z0 + 0.16f, z0 + 3.2f, 2.6f) { Top = way > 0 ? IberianCap.Right : IberianCap.Left, Rise = 1.0f, Above = of.Low with { Quoins = false }, Cover = of.Cover, Oak = of.Oak, Hidden = way > 0 ? Sides.Left : Sides.Right }, s => s == 2 ? [plain.Door(0, 1.0f, 2.0f, Head.Flat, of.Paint)] : []);
                IberianSign(m, new(new(0, 0, z1), Vector3.UnitX), hall.Middle - way * 2.5f, 3.3f, IberianTrade.Vintner, of.Dye);
                break;
            }
            case 1:
            {
                // Three naves, as they build for wine: cool, tall and white, a round light under each gable.
                float high = Draw(rng, 4.5f, 4.8f), third = 2 * hw / 3;
                var middle = new IberianBody(-third / 2 - 0.2f, third / 2 + 0.2f, z0, z1, high + 1.5f) { Top = IberianCap.Gable, Rise = 1.15f, Above = of.Low, Cover = of.Cover, Oak = of.Oak, Floors = [high] };
                var front = new IberianFront(m, middle, of.Oak, of.Paint, 2);
                if (card.Low == C.White) front.Moorish(0, 2.2f, 3.1f, Rgb(0.96f, 0.74f, 0.46f)); else front.Door(0, 2.3f, 3.1f, Head.Pointed);
                Loft(front, 0, high - 0.1f, 1.1f, 1.5f);
                IberianRaise(m, middle, s => s == 0 ? front.Holes : s == 2 ? [plain.Door(0, 1.4f, 2.3f, Head.Round, of.Paint), plain.Glass(0, 4.4f, 0.8f, 0.8f, Head.Circle)] : [plain.Glass(-3.6f, high + 0.45f, 0.6f, 0.5f), plain.Glass(0, high + 0.45f, 0.6f, 0.5f), plain.Glass(3.6f, high + 0.45f, 0.6f, 0.5f)]);
                front.Trim();
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    var side = new IberianBody(s < 0 ? -hw : middle.X1, s < 0 ? middle.X0 : hw, z0 + 0.3f, z1 - 0.5f, high - 0.9f) { Top = IberianCap.Gable, Rise = 1.0f, Above = of.Low, Cover = of.Cover, Oak = of.Oak, Hidden = s < 0 ? Sides.Right : Sides.Left, Party = s < 0 ? Sides.Left : Sides.Right };
                    var wing = new IberianFront(m, side, of.Oak, of.Paint, 1);
                    wing.Add(wing.Skin(0).Glass(0, 1.3f, 0.95f, 1.9f, Head.Round) with { Sill = true });
                    wing.Later(() => IberianGrille(m, wing.Plane(0), 0, 1.25f, 1.05f, 1.5f));
                    wing.Add(wing.Skin(3).Glass(0, high - 1.05f, 0.6f, 0.6f, Head.Circle) with { Frame = 0.1f });
                    IberianRaise(m, side, k => k == 0 ? wing.Holes : k == 2 ? [plain.Glass(0, 1.6f, 0.8f, 1.2f, Head.Round)] : []);
                    wing.Trim();
                }
                IberianLouvre(m, 0, -3.6f, middle.High + 0.5f, middle.Peak, 2.2f, 1.3f, 0.8f, of.Oak, of.Cover, true);
                IberianButts(m, way * 4.2f, z1 - 0.02f, 0, 0.42f, 3, 1, cask, of.Oak);
                CampCask(m, cask, -way * 2.7f, 0, z1 + 0.1f, 0.42f, 1.1f, true);
                for (int i = 0; i < 2; i++) IberianJar(m, -way * (4.0f + 0.95f * i), z1 + 0.05f, 0, 0.42f, 1.25f, Rgb(0.90f, 0.62f, 0.44f));
                IberianSign(m, new(new(0, 0, z1), Vector3.UnitX), way * 1.75f, 3.7f, IberianTrade.Vintner, of.Dye);
                (stackX, stackZ, stackTop) = (-way * 4.4f, -3.0f, middle.Peak + 1.0f);
                break;
            }
            case 2:
            {
                // The kiln stands at the back corner, and its hood is higher than the ridge.
                const float zb = -3.1f;
                float ground = 3.7f, high = Draw(rng, 5.7f, 6.1f);
                var hall = new IberianBody(-hw, hw, zb, z1 - 0.3f, high) { Top = IberianCap.Eaves, Rise = 1.9f, Above = of.Low, Cover = of.Cover, Oak = of.Oak, Floors = [ground], Sag = 0.14f, Party = Sides.Left | Sides.Right };
                var front = new IberianFront(m, hall, of.Oak, of.Paint, 4);
                float gx = -way * 1.0f;
                front.Door(gx, 2.6f, 3.0f, Head.Round);
                front.Door(way * 4.5f, 1.05f, 2.15f, Head.Round);
                front.Window(-way * 4.7f, 1.4f, 0.9f, 1.1f, false, true);
                front.Window(way * 2.4f, 1.4f, 0.9f, 1.1f, false, true);
                foreach (float x in (ReadOnlySpan<float>)[-4.7f, 2.4f, 4.6f]) front.Add(front.Skin(4).Glass(way * x, 4.25f, 0.8f, 0.95f) with { Fill = Fill.Boards, Tint = of.Paint });
                IberianRaise(m, hall, s => s == 0 ? front.Holes : s == 2 ? [plain.Door(way * 2.8f, 1.2f, 2.2f, Head.Flat, of.Paint), plain.Glass(way * 4.6f, 4.2f, 0.7f, 0.9f), plain.Glass(way * 1.2f, 4.2f, 0.7f, 0.9f)] : []);
                front.Trim();
                foreach (float x in (ReadOnlySpan<float>)[-6.0f, -3.35f, 1.25f, 3.45f, 6.0f]) Buttress(m, hall.Front(0), way * x, high * 0.78f, 0.62f, 0.85f, of.Low.Wall == KitMaterial.Plaster ? KitMaterial.Plaster : KitMaterial.Ashlar, of.Low.Wall == KitMaterial.Plaster ? of.Low.Tint : of.Low.Frame, of.Low.Frame);
                // A gable over the eaves, through which the grain goes in.
                var gable = new IberianBody(gx - 1.25f, gx + 1.25f, 1.75f, z1 - 0.26f, high + 1.22f) { Foot = high - 0.4f, Top = IberianCap.Gable, Rise = 0.55f, Eave = 0.2f, Verge = 0.1f, Above = of.Low with { Quoins = false, Bands = false }, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Back, Skirt = 0 };
                var loft = new IberianFront(m, gable, of.Oak, of.Paint, 1);
                Loft(loft, 0, high - 0.35f, 1.15f, 1.55f);
                IberianRaise(m, gable, s => s == 0 ? loft.Holes : []);
                loft.Trim();
                float kx = way * (hw - 2.15f);
                var kiln = new IberianBody(kx - 2.1f, kx + 2.1f, z0, z0 + 4.2f, high + 1.4f) { Top = IberianCap.None, Above = of.Low, Cover = of.Cover, Oak = of.Oak, Floors = [ground] };
                IberianRaise(m, kiln, s => s == 2 ? [plain.Door(0, 1.3f, 2.1f, Head.Round, of.Paint), plain.Glass(0, 4.4f, 0.6f, 0.9f)] : s == (way > 0 ? 3 : 1) ? [plain.Glass(way * -0.4f, 4.6f, 0.6f, 0.9f)] : []);
                IberianCowl(m, kx, z0 + 2.1f, 2.1f, kiln.High, 3.0f, of.Cover, hood);
                IberianRaise(m, new IberianBody(way > 0 ? -hw : -way * hw - 5.6f, way > 0 ? -hw + 5.6f : hw, z0 + 0.6f, zb, 2.5f) { Top = IberianCap.Fore, Rise = 1.1f, Above = of.Low with { Quoins = false }, Cover = of.Cover, Oak = of.Oak, Hidden = Sides.Front }, s => s == 2 ? [plain.Door(1.2f, 1.1f, 2.0f, Head.Flat, of.Paint), plain.Glass(-1.2f, 1.1f, 0.7f, 0.7f)] : []);
                IberianButts(m, way * 2.35f, z1 + 0.1f, 0, 0.36f, 2, 2, cask, of.Oak);
                CampCask(m, cask, -way * 4.0f, 0, z1 + 0.25f, 0.38f, 1.0f, true);
                IberianSign(m, hall.Front(0), way * 2.4f, 3.4f, IberianTrade.Vintner, of.Dye);
                (stackX, stackZ, stackTop) = (-way * 3.4f, zb + 1.4f, hall.Peak + 1.0f);
                break;
            }
            case 3:
            {
                // One sees the work from the street, over the wall: jars, vats, and the kiln at the end of the yard.
                var (a, b) = Span(-hw, -0.7f);
                var (c, d) = Span(-0.7f, hw);
                IberianBody hall = IberianHouseOn(m, of, new(a, b, z0 + 0.2f, z1, 2, 3.6f, 2.6f, R.Gable, null, U.Slits) { Party = way > 0 ? Sides.Left : Sides.Right, Bare = true, Kept = 3, Slope = 0.44f }, front =>
                {
                    front.Door(0, 2.4f, 2.9f, Head.Round);
                    Loft(front, 0, 3.9f);
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { front.Slit(s * 2.05f, 1.4f, 0.5f, 0.9f, Head.Round); front.Twin(s * 1.75f, 4.3f, 0.9f, 1.2f, IberianHead.Round); }
                }, more: s => s == 2 ? [plain.Door(0, 1.2f, 2.2f, Head.Flat, of.Paint), plain.Glass(0, 4.4f, 0.8f, 1)] : s == (way > 0 ? 1 : 3) ? [plain.Door(way * -2.0f, 1.3f, 2.3f, Head.Round, of.Paint), plain.Glass(way * -4.4f, 1.4f, 0.7f, 0.9f), plain.Glass(way * -4.4f, 4.4f, 0.7f, 0.9f), plain.Glass(way * -1.0f, 4.4f, 0.7f, 0.9f)] : []);
                var (e, g) = Span(-0.7f, 2.6f);
                IberianBody malt = IberianHouseOn(m, of, new(e, g, z0 + 0.2f, -1.6f, 1, 3.4f, 0, R.Posts, null, U.Slits) { Hidden = way > 0 ? Sides.Left : Sides.Right, Kept = 0, Slope = 0.36f }, front => front.Door(way * 0.7f, 1.1f, 2.1f, Head.Round), more: s => s == 2 ? [plain.Glass(0, 1.4f, 0.8f, 0.9f)] : []);
                float kx = way * 4.49f;
                var kiln = new IberianBody(kx - 1.86f, kx + 1.86f, z0 + 0.64f, z0 + 4.36f, 6.4f) { Top = IberianCap.None, Above = of.Low, Cover = of.Cover, Oak = of.Oak, Floors = [3.4f], Party = way > 0 ? Sides.Right : Sides.Left };
                IberianRaise(m, kiln, s => s == 0 ? [plain.Door(0, 1.4f, 2.1f, Head.Round, of.Paint), plain.Glass(0, 4.0f, 0.6f, 0.9f)] : s == 2 ? [plain.Glass(0, 4.0f, 0.6f, 0.9f)] : []);
                IberianCowl(m, kx, z0 + 2.5f, 1.86f, kiln.High, 2.8f, of.Cover, hood);
                float gate = way * 1.6f;
                IberianBound(m, of.Low, of.Cover.Clay, way > 0 ? c : gate + 1.3f, way > 0 ? gate - 1.3f : d, z1 - 0.32f, z1, 2.1f, way > 0 ? Sides.Left : Sides.Right);
                IberianBound(m, of.Low, of.Cover.Clay, way > 0 ? gate + 1.3f : c, way > 0 ? d : gate - 1.3f, z1 - 0.32f, z1, 2.1f);
                IberianBound(m, of.Low, of.Cover.Clay, way > 0 ? d - 0.32f : c, way > 0 ? d : c + 0.32f, z0 + 4.36f, z1 - 0.32f, 2.1f, Sides.Front | Sides.Back);
                if (!m.Far)
                {
                    m.Quad(KitMaterial.Cobble, Rgb(1, 0.94f, 0.84f), new(c, 0.02f, z1), new(d, 0.02f, z1), new(d, 0.02f, z0 + 4), new(c, 0.02f, z0 + 4));
                    // The vat, and a frame over it to lift the mash.
                    m.Lathe(KitMaterial.Planks, cask, way * 4.0f, 1.0f, m.Pick(12, 7, 4), [new(1.15f, 0.02f), new(1.0f, 1.15f), new(0.92f, 1.15f), new(0.94f, 0.9f)]);
                    m.Lathe(KitMaterial.Plaster, Rgb(0.80f, 0.62f, 0.36f), way * 4.0f, 1.0f, m.Pick(12, 7, 4), [new(0.94f, 0.9f), new(0.01f, 0.905f)]);
                    foreach (float y in (ReadOnlySpan<float>)[0.3f, 0.8f]) if (m.Near) m.Lathe(KitMaterial.Iron, White, way * 4.0f, 1.0f, 12, [new(1.165f - y * 0.13f, y - 0.04f), new(1.165f - y * 0.13f, y + 0.04f)]);
                }
                for (int i = 0; i < 4; i++) IberianJar(m, way * (2.0f + 1.02f * i), 4.6f + 0.5f * (i % 2), 0.02f, 0.45f, 1.4f, Rgb(0.90f, 0.62f + 0.03f * (i % 2), 0.44f));
                IberianButts(m, way * 1.0f, -0.9f, 0.02f, 0.4f, 3, 1, cask, of.Oak);
                IberianSign(m, new(new(0, 0, z1), Vector3.UnitX), hall.Middle - way * 2.45f, 3.2f, IberianTrade.Vintner, of.Dye);
                (stackX, stackZ, stackTop) = (way * 0.3f, malt.Z0 + 1.3f, hall.Peak + 0.9f);
                break;
            }
            default:
            {
                // On the flat roof stands the malt in a house of slats, where every wind goes through it.
                IberianBody hall = IberianHouseOn(m, of, new(-hw, hw, z0 + 0.1f, z1 - 0.2f, 2, 3.8f, 2.7f, R.Merlons, null, U.Slits) { Party = Sides.Left | Sides.Right, Kept = 4, Bare = true, Open = new(card.Stand, way > 0 ? -1.9f : -hw, way > 0 ? hw : 1.9f, 3.6f, 3) }, front =>
                {
                    front.Door(-way * 4.2f, 1.9f, 2.8f, Head.Round);
                    for (int i = 0; i < 4; i++) front.Window((i - 1.5f) * 3.1f, 4.7f, 0.9f, 1.2f, card.Low == C.White);
                }, rear => { rear.Door(way * 4.2f, 1.2f, 2.2f, Head.Round); },
                    s => s == 2 ? [plain.Door(0, 1.4f, 2.3f, Head.Round, of.Paint), plain.Glass(-3, 4.8f, 0.8f, 1), plain.Glass(3, 4.8f, 0.8f, 1)] : []);
                float hx = way * 1.4f, deck = m.Far ? hall.High : hall.Deck;
                IberianLoftOfSlats(m, hx - 3.1f, hx + 3.1f, -4.8f, 1.6f, deck, hall.High + 2.8f, of);
                IberianButts(m, way * 1.9f, z1 - 2.6f, 0.03f, 0.55f, 5, 2, cask, of.Oak);
                CampCask(m, cask, -way * 2.6f, 0, z1 + 0.3f, 0.4f, 1.05f, true);
                IberianSign(m, new(new(0, 0, z1 - 0.2f), Vector3.UnitX), -way * 2.6f, 3.5f, IberianTrade.Vintner, of.Dye);
                (stackX, stackZ, stackTop) = (-way * 4.4f, -4.4f, hall.High + 3.6f);
                break;
            }
        }
        // The flue of the copper.
        IberianSmoke(m, 0, stackX, stackZ, 2.0f, stackTop, of.Lime, of.Cover.Clay);
        m.Mesh.Footprint = new(6.5f, 7);
        return m.Mesh;
    }

    /// <summary>A room of slats on a flat roof, under tiles.</summary>
    private static void IberianLoftOfSlats(Mason m, float x0, float x1, float z0, float z1, float foot, float top, in IberianMakings of)
    {
        uint oak = of.Oak, dark = Times(oak, 0.35f);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float half = s % 2 == 0 ? (x1 - x0) / 2 : (z1 - z0) / 2;
            m.Quad(KitMaterial.Planks, m.Far ? Times(oak, 0.7f) : dark, f.At(-half, foot), f.At(half, foot), f.At(half, top), f.At(-half, top));
            if (m.Far) continue;
            int bays = s % 2 == 0 ? 3 : 3, slats = m.Pick(10, 0, 0);
            for (int i = s % 2; i <= bays - s % 2; i++) m.Beam(KitMaterial.Timber, oak, f.At(-half + 2 * half * i / bays, foot, 0.01f), f.At(-half + 2 * half * i / bays, top - 0.02f, 0.01f), 0.2f, 0.2f, false);
            for (int i = 0; i < slats; i++)
            {
                float y = foot + 0.15f + (top - foot - 0.3f) * i / slats, h = (top - foot - 0.3f) / slats * 0.72f;
                m.Both(KitMaterial.Planks, Times(oak, 1.1f), f.At(-half + 0.05f, y, 0.075f), f.At(half - 0.05f, y, 0.075f), f.At(half - 0.05f, y + h, 0.012f), f.At(-half + 0.05f, y + h, 0.012f), f.Right);
            }
        }
        IberianHipped(m, x0, x1, z0, z1, top, 1.5f, 0.4f, of.Cover);
    }
}
