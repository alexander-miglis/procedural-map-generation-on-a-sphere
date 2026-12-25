// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using S = PlanetGen.Rendering.Medieval.Architecture.IberianStand;

namespace PlanetGen.Rendering.Medieval;

// The house of many: a corral, where forty people share a well, and what else was cut up into rooms.
public static partial class Architecture
{
    /// <summary>What all parts of one building share: its colours, and its luck.</summary>
    private readonly record struct IberianMakings(IberianSkin Low, IberianSkin High, IberianCover Cover, uint Oak, uint Paint, uint Dye, float Side, int Extra)
    {
        public static IberianMakings Of(C low, C high, int clay, Rng rng)
        {
            float side = Chance(rng, 0.5f) ? 1 : -1;
            IberianSkin a = IberianCoated(low, rng), b = high == low ? a : IberianCoated(high, rng);
            return new(a, b, IberianCover.Of(clay, rng), Architecture.Oak(rng), IberianPaint(rng), Architecture.Dye(rng), side, rng.NextInt(6));
        }

        /// <summary>Of what stands on the roof.</summary>
        public uint Lime => High.Wall == KitMaterial.Plaster && High.Studs == 0 ? High.Tint : Rgb(1, 0.96f, 0.88f);
        /// <summary>The upper wall without any trim.</summary>
        public IberianSkin Plain => High with { Quoins = false, Bands = false, Earth = false, Skirt = 0 };
    }

    /// <summary>The part of a higher house's side that shows over a lower one beside it.</summary>
    /// <param name="right">It is the right side that shows.</param>
    private static void IberianShoulder(Mason m, in IberianBody tall, float from, bool right)
    {
        IberianSkin skin = tall.Above;
        Facade f = Facade.Around(right ? 1 : 3, tall.X0, tall.X1, tall.Z0, tall.Z1);
        float half = tall.Deep / 2, top = tall.Outline(right ? 1 : 3, tall.Z1).Max(p => p.Y);
        Vector2[] shape = tall.Outline(right ? 1 : 3, tall.Z1);
        shape[0].Y = shape[1].Y = from;
        m.Wall(f, shape, [], skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall, skin.Tint, false);
    }

    /// <summary>Windows as the poor have them: each let into the wall by somebody else, one of them walled up again.</summary>
    private static void IberianPoorRooms(Mason m, IberianFront front, float y, float room, float x0, float x1, int count, int extra, int k)
    {
        float bay = (x1 - x0) / count;
        for (int i = 0; i < count; i++)
        {
            float x = x0 + bay * (i + 0.5f) + 0.2f * MathF.Sin(i * 2.7f + k * 1.9f + extra), up = y + 0.95f + 0.16f * ((i * 3 + k + extra) % 3 - 1), h = Math.Min(0.95f, room - up + y - 0.35f);
            switch ((i * 5 + k * 3 + extra) % 7)
            {
                case 0: front.Slit(x, up + 0.25f, 0.42f, 0.5f); break;
                case 1 or 4: front.Window(x, up, 0.62f, h, true); break;
                case 2:
                    front.Taken.Add(new Opening(x, up, 0.7f, h));
                    front.Later(() => { if (!m.Far) m.Slab(front.Plane(up), KitMaterial.Brick, Rgb(1, 0.90f, 0.78f), x - 0.34f, x + 0.34f, up, up + h, 0.013f); });
                    break;
                default: front.Window(x, up, 0.6f, h - 0.1f); break;
            }
        }
    }

    /// <summary>Behind a gallery: a door and a hole for light for each household.</summary>
    private static List<Opening> IberianHouseholds(Mason m, in IberianSkin skin, float half, float y, int rooms, uint paint, int extra)
    {
        var holes = new List<Opening>();
        for (int i = 0; i < rooms; i++)
        {
            float x = -half + 2 * half * (i + 0.5f) / rooms, way = (i + extra) % 2 == 0 ? 1 : -1;
            holes.Add(skin.Door(x - way * 0.42f, 0.82f, 1.95f, Head.Flat, (i + extra) % 3 == 0 ? Rgb(0.80f, 0.66f, 0.52f) : paint) with { Y = y, Frame = m.Near ? 0.1f : 0 });
            if (2 * half / rooms > 1.7f) holes.Add(skin.Glass(x + way * 0.5f, y + 1.15f, 0.45f, 0.55f) with { Frame = m.Near ? 0.07f : 0, Uprights = 0, Levels = 1 });
        }
        return holes;
    }

    /// <summary>A flight of wooden steps inside a gallery, from one floor to the next.</summary>
    private static void IberianFlight(Mason m, in Facade f, float x0, float x1, float y0, float y1, float back, uint oak)
    {
        if (m.Far) return;
        foreach (float z in (ReadOnlySpan<float>)[-back, -back + 0.72f]) m.Beam(KitMaterial.Timber, oak, f.At(x0, y0 + 0.02f, z), f.At(x1, y1 - 0.12f, z), 0.06f, 0.2f, false);
        if (!m.Near) return;
        int steps = (int)MathF.Round((y1 - y0) / 0.3f);
        for (int i = 1; i < steps; i++)
        {
            float x = x0 + (x1 - x0) * i / steps, y = y0 + (y1 - y0) * i / steps;
            m.Both(KitMaterial.Planks, oak, f.At(Math.Min(x, x + 0.26f), y, -back + 0.72f), f.At(Math.Max(x, x + 0.26f), y, -back + 0.72f), f.At(Math.Max(x, x + 0.26f), y, -back), f.At(Math.Min(x, x + 0.26f), y, -back), f.Right);
        }
    }

    /// <param name="Plan">0 a court open to the street, 1 galleries along the whole front, 2 boxes standing on one another's shoulders, 3 the palace of a family that is gone.</param>
    /// <param name="Round">What carries the galleries at street level, and <paramref name="Above"/> on the floors over it.</param>
    private readonly record struct IberianCorralCard(int Plan, int Floors, C Low, C High, R Crest, int Clay, S Round, S Above, int Extra = 0);

    private static readonly IberianCorralCard[] IberianCorralPack =
    [
        new(0, 3, C.White, C.White, R.Eaves, 0, S.Posts, S.Posts),
        new(1, 4, C.Rubble, C.Ochre, R.Eaves, 1, S.Piers, S.Posts, 1),
        new(3, 4, C.Gold, C.Studs, R.Eaves, 0, S.None, S.None),
        new(2, 3, C.White, C.White, R.Terrace, 0, S.None, S.None),
        new(1, 3, C.White, C.White, R.Eaves, 0, S.Columns, S.Posts),
        new(0, 3, C.Rubble, C.Studs, R.Gable, 1, S.None, S.Posts, 1),
        new(3, 4, C.Toledo, C.White, R.Terrace, 1, S.None, S.None, 1),
        new(1, 4, C.Brick, C.Brick, R.Shed, 0, S.Piers, S.Piers),
        new(2, 3, C.Adobe, C.Adobe, R.Terrace, 1, S.None, S.None, 1),
        new(0, 3, C.Oxblood, C.Oxblood, R.Terrace, 2, S.Columns, S.Posts, 1),
        new(3, 3, C.Rubble, C.Nogged, R.Hip, 3, S.None, S.None),
        new(1, 3, C.Rubble, C.Rose, R.Gable, 2, S.Posts, S.Posts, 1)
    ];

    private static KitMesh IberianTenement(int seed, int lod)
    {
        const float hw = 4.96f, z0 = -5.9f, z1 = 5.8f;
        var rng = new Rng(seed * 29 + 3);
        var m = new Mason("iberian tenement", seed, lod);
        IberianCorralCard card = IberianCorralPack[(seed & 0x7fffffff) % IberianCorralPack.Length];
        IberianMakings of = IberianMakings.Of(card.Low, card.High, card.Clay, rng);
        float ground = Draw(rng, 2.9f, 3.2f), each = Draw(rng, 2.45f, 2.65f);
        switch (card.Plan)
        {
            case 0: IberianCorral(m, card, of, hw, z0, z1, ground, each); break;
            case 1: IberianLanding(m, card, of, hw, z0, z1, ground, each); break;
            case 2: IberianBoxes(m, card, of, hw, z0, z1, ground, each); break;
            default: IberianOldPalace(m, card, of, hw, z0, z1, ground, each); break;
        }
        m.Mesh.Footprint = new(5, 6);
        return m.Mesh;
    }

    /// <summary>Two wings and a higher house at the back, about a court with the well and the washing of everybody.</summary>
    private static void IberianCorral(Mason m, IberianCorralCard card, IberianMakings of, float hw, float z0, float z1, float ground, float each)
    {
        const float cx = 1.95f, zb = -1.7f, wall = 0.3f, deep = 1.1f;
        bool flat = card.Crest == R.Terrace, gable = card.Crest == R.Gable;
        float attic = ground + each, wings = attic + (flat ? 0.75f : 0.3f), high = attic + each + (flat ? 1.0f : 0.35f);
        IberianSkin plain = of.Plain;
        Vector4 c = new(-cx, zb, cx, z1 - wall);

        // ---- The wings.
        for (int s = -1; s <= 1; s += 2)
        {
            float a = s < 0 ? -hw : cx, b = s < 0 ? -cx : hw, w = b - a;
            var wing = new IberianBody(a, b, zb, z1, wings)
            {
                Top = flat ? IberianCap.Flat : gable ? IberianCap.Gable : s < 0 ? IberianCap.Right : IberianCap.Left, Rise = gable ? w / 2 * 0.46f : w * 0.3f, Split = card.Low != card.High ? ground - 0.05f : 0, Below = of.Low, Above = of.High,
                Cover = of.Cover, Oak = of.Oak, Floors = [ground], Parapet = 0.73f, Hidden = Sides.Back | (s < 0 ? Sides.Right : Sides.Left), Party = s < 0 ? Sides.Left : Sides.Right
            };
            var front = new IberianFront(m, wing, of.Oak, of.Paint, 1);
            if (s == of.Side) front.Shop(0, 1.5f, (IberianTrade)(1 + (of.Extra * 5 + 2) % 11), of.Dye, 1 + of.Extra % 2, of.Extra % 2 == 0);
            else { front.Door(-0.6f, 0.85f, 2.0f, Head.Flat); front.Slit(0.7f, 1.4f, 0.45f, 0.6f); }
            if (s == of.Side) IberianPoorRooms(m, front, ground, each, -w / 2, w / 2, 2, of.Extra, 1);
            else { front.Add(front.Skin(ground).Glass(0, ground + 0.04f, 0.85f, 1.9f)); front.Corridor(-w / 2 + 0.02f, w / 2 - 0.02f, ground, attic + (flat ? 0 : 0.2f), false, true); }
            IberianRaise(m, wing, k => k == 0 ? front.Holes : []);
            front.Trim();
            // Along the street wall of the court the wing goes on.
            float x = s * cx;
            m.Quad(plain.Wall, plain.Tint, new(x, 0, s < 0 ? z1 : z1 - wall), new(x, 0, s < 0 ? z1 - wall : z1), new(x, wings, s < 0 ? z1 - wall : z1), new(x, wings, s < 0 ? z1 : z1 - wall));
            if (flat && m.Near) IberianWashing(m, new(x + s * 1.5f, attic + 1.5f, z1 - 0.8f), new(x + s * 1.5f, attic + 1.5f, zb + 0.8f), of.Dye, 5);
            if (flat && m.Near) foreach (float z in (ReadOnlySpan<float>)[z1 - 0.8f, zb + 0.8f]) m.Block(KitMaterial.Timber, of.Oak, x + s * 1.5f, attic, z, 0.07f, 1.55f, 0.07f);
        }

        // ---- The house at the back, one storey higher.
        IberianRaise(m, new IberianBody(-hw, hw, z0, zb, wings) { Top = IberianCap.None, Above = plain with { Studs = 0 }, Party = Sides.Left | Sides.Right | Sides.Back, Hidden = Sides.Front, Skirt = 0 },
            k => k == 2 ? [plain.Door(1.4f, 0.9f, 2, Head.Flat, of.Paint), plain.Glass(-2, 1.3f, 0.6f, 0.7f), plain.Glass(2.2f, ground + 1, 0.6f, 0.7f)] : []);
        var house = new IberianBody(-hw, hw, z0, zb, high) { Foot = wings, Top = flat ? IberianCap.Flat : IberianCap.Eaves, Rise = (zb - z0) / 2 * 0.42f, Sag = 0.1f, Above = plain, Cover = of.Cover, Oak = of.Oak, Party = Sides.Left | Sides.Right | Sides.Back, Parapet = 0.8f };
        var top = new IberianFront(m, house, of.Oak, of.Paint, 2);
        IberianPoorRooms(m, top, attic + 0.32f, each, -1.95f, 1.95f, card.Extra == 0 ? 1 : 2, of.Extra + 3, 2);
        top.Slit(of.Side * 3.6f, attic + 1.55f, 0.5f, 0.55f);
        IberianRaise(m, house, k => k == 0 ? top.Holes : k == 2 ? [plain.Glass(0.6f, attic + 1.2f, 0.6f, 0.8f)] : []);
        top.Trim();

        // ---- The court: galleries at the back and along one wing.
        int along = card.High == C.Studs ? 0 : of.Side > 0 ? 3 : 1;
        IberianSkin inner = plain with { Studs = 0, Wall = KitMaterial.Plaster, Frame = of.Oak, Dress = KitMaterial.Timber };
        foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
        {
            float half = s == 2 ? cx : (z1 - wall - zb) / 2;
            bool open = s == 2 || s == along;
            for (int k = 0; k < 2; k++)
            {
                float y = k == 0 ? 0 : ground, to = k == 0 ? ground : flat && open ? attic + 0.01f : wings;
                List<Opening> holes = open || k == 0 ? IberianHouseholds(m, inner, half, y + (k > 0 ? 0.02f : 0), s == 2 ? 1 : m.Far ? 1 : 3, of.Paint, of.Extra + k + s) : [inner.Glass(-1.6f, y + 0.9f, 0.6f, 0.8f), inner.Glass(1.3f, y + 1.0f, 0.6f, 0.8f)];
                // Anchors are the same from everywhere, so what is left out from afar keeps them.
                if (m.Far && s != 2 && (open || k == 0)) holes = IberianHouseholds(m, inner, half, y + (k > 0 ? 0.02f : 0), 3, of.Paint, of.Extra + k + s);
                IberianCourtSide(m, c, s, y, to, open ? k == 0 ? card.Round : card.Above : S.None, inner, of.Oak, holes, deep, open && (s == 2 ? along == 3 : s == 1), open && (s == 2 ? along == 1 : s == 3), k > 0 ? 0.92f : 0);
                if (to < wings && k == 1) { Facade g = IberianInside(s, c).Face; m.Quad(inner.Wall, inner.Tint, g.At(-half, to), g.At(half, to), g.At(half, wings), g.At(-half, wings)); }
            }
        }
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.95f, 0.86f), new(-cx - deep, 0.03f, z1), new(cx + deep, 0.03f, z1), new(cx + deep, 0.03f, zb - deep), new(-cx - deep, 0.03f, zb - deep));
        if (m.Near) IberianWell(m, -of.Side * 0.55f, 0.6f, 0.03f, Rgb(1, 0.94f, 0.82f), of.Oak);
        IberianWashing(m, new(-cx, ground + 1.0f, 3.2f), new(cx, ground + 1.3f, 3.6f), of.Dye, 4);
        IberianWashing(m, new(-cx, attic - 0.3f, 1.2f), new(cx, attic - 0.1f, 0.8f), Rgb(0.90f, 0.70f, 0.30f), 3);

        // ---- What parts it from the street: a wall with a gate, or a beam only.
        if (card.Extra == 0)
        {
            const float h = 2.85f;
            var gate = new Opening(0, 0, 1.7f, 2.3f, Head.Round, m.Far ? Fill.Dark : Fill.Open) { Depth = wall, Frame = 0.24f, FrameMaterial = KitMaterial.Brick, FrameTint = Rgb(1, 0.92f, 0.82f), Landmark = m.Far };
            m.Wall(new(new(0, 0, z1), Vector3.UnitX), 2 * cx, h, [gate], of.Low.Wall, of.Low.Tint, false);
            m.Wall(new(new(0, 0, z1 - wall), -Vector3.UnitX), 2 * cx, h, m.Far ? [] : [gate with { Depth = 0, Frame = 0 }], of.Low.Wall, Times(of.Low.Tint, 0.9f), false);
            m.Box(KitMaterial.RoofTile, of.Cover.Clay, new(-cx, h, z1 - wall - 0.08f), new(cx, h + 0.12f, z1 + 0.08f), Sides.Left | Sides.Right);
        }
        else
        {
            m.Beam(KitMaterial.Timber, of.Oak, new(-cx, ground - 0.2f, z1 - 0.15f), new(cx, ground - 0.2f, z1 - 0.15f), 0.22f, 0.26f, false);
            IberianArbour(m, -cx, cx, z1 - 2.6f, z1 - 0.1f, ground + 0.02f, of.Oak, false);
        }
        IberianSmoke(m, of.Extra % 3, of.Side * 3.6f, z0 + 1.1f, high - (flat ? 0.4f : -0.3f), high + (flat ? 0.9f : 1.6f), of.Lime, of.Cover.Clay);
        IberianSmoke(m, (of.Extra + 1) % 3, -of.Side * 4.2f, 1.4f, wings - (flat ? 0.5f : 0.1f), wings + 1.5f, of.Lime, of.Cover.Clay);
    }

    /// <summary>A house that is all gallery towards the street: one door after the other on every floor, and one stair for all.</summary>
    private static void IberianLanding(Mason m, IberianCorralCard card, IberianMakings of, float hw, float z0, float z1, float ground, float each)
    {
        float tw = card.Extra == 1 ? 2.7f : 0, zb = z0 + 2.6f, deep = 1.35f;
        int floors = card.Floors;
        float attic = ground + each * (floors - 1), high = attic + 0.05f;
        float a = of.Side > 0 ? -hw : -hw + tw, b = of.Side > 0 ? hw - tw : hw, half = (b - a) / 2;
        var levels = new float[floors];
        for (int k = 1; k < floors; k++) levels[k] = ground + each * (k - 1);
        IberianSkin plain = of.Plain, inner = plain with { Studs = 0, Wall = plain.Studs != 0 ? KitMaterial.Plaster : plain.Wall };
        IberianCap cap = card.Crest switch { R.Shed => IberianCap.Shed, R.Gable => IberianCap.Gable, _ => IberianCap.Eaves };
        float span = cap == IberianCap.Gable ? half : z1 - zb;
        var body = new IberianBody(a, b, zb, z1, high)
        {
            Top = cap, Rise = cap == IberianCap.Gable ? span * 0.44f : span * (cap == IberianCap.Shed ? 0.26f : 0.21f), Above = plain, Cover = of.Cover, Oak = of.Oak, Sag = 0.12f, Eave = 0.5f, Floors = [.. levels.Skip(1)],
            Hidden = Sides.Front | (tw == 0 ? Sides.None : of.Side > 0 ? Sides.Right : Sides.Left), Party = Sides.Left | Sides.Right
        };
        IberianRaise(m, body, s =>
        {
            var holes = new List<Opening>();
            if (s == 2) for (int k = 0; k < floors; k++) { holes.Add(plain.Glass(-half * 0.5f, levels[k] + 1.1f, 0.6f, 0.75f)); if (k > 0) holes.Add(plain.Glass(half * 0.45f, levels[k] + 1.0f, 0.6f, 0.8f)); else holes.Add(plain.Door(half * 0.4f, 0.9f, 2.0f, Head.Flat, of.Paint)); }
            return holes;
        });
        if (cap == IberianCap.Gable)
        {
            // Over the uppermost gallery the gable, with a hole for the pigeons.
            Facade f = new(new((a + b) / 2, 0, z1), Vector3.UnitX);
            m.Wall(f, [new(-half, high), new(half, high), new(0, high + body.Rise)], [plain.Glass(0, high + 0.35f, 0.5f, 0.55f, Head.Round) with { Frame = 0.08f }], plain.Studs != 0 ? KitMaterial.Plaster : plain.Wall, plain.Tint, false);
        }

        // ---- The galleries.
        Vector4 c = new(a, z1, b, z1 + 1);
        Facade face = IberianInside(2, c).Face;
        int rooms = tw > 0 ? 3 : 4;
        for (int k = 0; k < floors; k++)
        {
            float top = k + 1 < floors ? levels[k + 1] : high;
            IberianCourtSide(m, c, 2, levels[k], top, k == 0 ? card.Round : card.Above, k == 0 ? of.Low with { Quoins = false } : inner, of.Oak, IberianHouseholds(m, inner, half - 0.1f, levels[k] + (k > 0 ? 0.02f : 0), rooms, of.Paint, of.Extra + k), deep, false, false, k > 0 ? 0.92f : 0);
            if (k + 1 < floors && tw == 0)
            {
                float way = (k + of.Extra) % 2 == 0 ? 1 : -1;
                IberianFlight(m, face, way * (half - 2.4f), way * (half - 0.4f), levels[k] + 0.02f, top, deep * 0.62f, of.Oak);
            }
            if (k > 0 && k != 2) IberianWashing(m, face.At(-half + 0.2f + (k % 2) * half * 0.8f, top - 0.45f, 0.1f), face.At(half * 0.2f + (k % 2) * half * 0.7f, top - 0.45f, 0.1f), k == 1 ? of.Dye : Rgb(0.88f, 0.66f, 0.30f), 4);
            else if (k == 2) for (int i = 0; i < 3; i++) { Vector3 p = face.At(-half * 0.5f + i * half * 0.45f, 0, 0.05f); IberianPlant(m, p.X, p.Z - 0.18f, levels[k] + 0.92f, 0.12f, of.Dye); }
        }
        if (tw > 0)
        {
            // The stair tower stands beside it, whitewashed or not, its slits climbing with the steps.
            var tower = new IberianBody(of.Side > 0 ? b : -hw, of.Side > 0 ? hw : a, zb, z1, high + body.Rise + 0.7f)
            {
                Top = of.Extra % 2 == 0 ? IberianCap.Flat : IberianCap.Shed, Rise = 1.5f, Parapet = 0.7f, Above = of.Low with { Bands = false, Quoins = false }, Cover = of.Cover, Oak = of.Oak, Eave = 0.3f, Hidden = of.Side > 0 ? Sides.Left : Sides.Right, Party = Sides.Left | Sides.Right, Skirt = 0.9f
            };
            var front = new IberianFront(m, tower, of.Oak, of.Paint, 3);
            front.Door(0, 1.05f, 2.2f, Head.Round);
            for (int k = 1; k <= floors; k++) front.Slit(k % 2 == 0 ? 0.55f : -0.55f, ground + each * (k - 1) + 0.2f, 0.42f, 0.8f, k == floors ? Head.Round : Head.Flat);
            IberianRaise(m, tower, s => s == 0 ? front.Holes : s == 2 ? [plain.Glass(0, ground + 1, 0.6f, 0.8f)] : []);
            front.Trim();
            IberianShoulder(m, tower, high, of.Side < 0);
            IberianAge(m, front, tower, tower, of.Extra | 1, tw, of.Side, ground, of.Paint);
        }
        IberianSmoke(m, of.Extra % 3, a + 0.9f, zb + 1.2f, high + 0.2f, high + body.Rise + 0.9f, of.Lime, of.Cover.Clay);
        IberianSmoke(m, 2, b - 1.6f, zb + 1.4f, high + 0.2f, high + body.Rise + 0.8f, of.Lime, of.Cover.Clay);
        IberianBehind(m, hw, z0, zb, 1, of.Side, ground, high, of.Low, of.Cover, of.Oak, of.Paint, of.Extra);
    }

    /// <summary>White boxes on one another's shoulders, the roof of one the terrace of the next.</summary>
    private static void IberianBoxes(Mason m, IberianCorralCard card, IberianMakings of, float hw, float z0, float z1, float ground, float each)
    {
        const float split = 0.4f, step = 1.12f, crest = 0.8f;
        bool earth = card.Extra == 1;
        float way = of.Side, zm = -0.6f, zn = -1.4f, first = ground + each, second = first + each;
        IberianSkin[] skins = earth
            ? [of.Low, of.Low with { Tint = Times(of.Low.Tint, 0.9f) }, of.Low with { Tint = Mix(of.Low.Tint, White, 0.35f) }, of.Low with { Tint = Mix(of.Low.Tint, Rgb(0.95f, 0.66f, 0.48f), 0.4f) }]
            : [of.Low, of.Low with { Tint = Rgb(1, 0.86f, 0.62f) }, of.Low with { Tint = Rgb(0.80f, 0.90f, 1) }, of.Low];
        IberianBody Box(float a, float b, float from, float to, float deck, IberianSkin skin) => new(way > 0 ? a : -b, way > 0 ? b : -a, from, to, deck + crest) { Top = IberianCap.Flat, Parapet = crest, Above = skin, Cover = of.Cover, Oak = of.Oak, Skirt = 0.8f, Paving = earth ? KitMaterial.Earth : KitMaterial.Plaster, PavingTint = earth ? Rgb(1, 0.92f, 0.78f) : Rgb(0.94f, 0.90f, 0.82f) };
        IberianBody low = Box(-hw, split, zm, z1, ground, skins[0]), stair = Box(split, hw, zn, z1 - step, first, skins[1]), back = Box(-hw, split, z0, zm, first, skins[2]), high = Box(split, hw, z0, zn, second, skins[3]);
        if (!earth) high = high with { Top = IberianCap.Shed, Rise = 1.2f, High = second + 0.2f };

        // ---- The street: two families below, and a stair to the third.
        var one = new IberianFront(m, low, of.Oak, of.Paint, 4);
        one.Door(way * -1.6f, 0.9f, 2.0f, of.Extra % 2 == 0 ? Head.Round : Head.Flat);
        one.Window(way * -0.35f, 1.25f, 0.6f, 0.75f, false, true);
        one.Paint = Rgb(0.84f, 0.66f, 0.42f);
        one.Door(way * 1.5f, 0.9f, 2.0f, Head.Flat);
        var two = new IberianFront(m, stair, of.Oak, of.Paint, 3);
        float half = stair.Wide / 2;
        two.Add(two.Skin(ground).Door(-way * (half - 0.75f), 0.9f, 2.0f, Head.Flat, of.Paint) with { Y = ground + 0.02f, Frame = 0.12f });
        two.Window(way * 0.7f, ground + 0.9f, 0.7f, 0.9f, true);
        two.Taken.Add(new Opening(0, 0, 2 * half, ground, Head.Flat, Fill.Open));
        two.Later(() => IberianStair(m, two.Plane(0), way * (half - 0.05f), -way * (half - 1.45f), ground, 1.35f, 1.0f, skins[1].Wall, skins[1].Tint));
        var three = new IberianFront(m, back, of.Oak, of.Paint, 3);
        three.Add(three.Skin(first).Door(-way * 0.9f, 0.85f, 1.95f, Head.Flat, of.Paint) with { Y = ground + 0.02f, Frame = 0.12f });
        three.Window(way * 0.9f, ground + 0.95f, 0.65f, 0.8f, true);
        var four = new IberianFront(m, high, of.Oak, of.Paint, 3);
        four.Add(four.Skin(second).Door(way * 0.9f, 0.85f, 1.9f, Head.Flat, of.Paint) with { Y = first + 0.02f, Frame = 0.12f });
        four.Window(-way * 0.7f, first + 0.95f, 0.6f, 0.75f);
        List<Opening> Behind(IberianBody b, int floors)
        {
            var holes = new List<Opening>();
            for (int k = 0; k < floors; k++) holes.Add(k == 0 ? b.Above.Door(0.7f, 0.85f, 1.9f, Head.Flat, of.Paint) with { Frame = 0.12f } : b.Above.Glass(k % 2 == 0 ? 0.8f : -0.6f, ground + each * (k - 1) + 1, 0.6f, 0.75f));
            return holes;
        }
        IberianRaise(m, low, s => s == 0 ? one.Holes : []);
        IberianRaise(m, stair, s => s == 0 ? two.Holes : []);
        IberianRaise(m, back, s => s == 0 ? three.Holes : s == 2 ? Behind(back, 2) : []);
        IberianRaise(m, high, s => s == 0 ? four.Holes : s == 2 ? Behind(high, 3) : s == (way > 0 ? 3 : 1) ? [skins[3].Glass(0.4f, first + 1.0f, 0.55f, 0.7f)] : []);
        foreach (IberianFront f in (IberianFront[])[one, two, three, four]) f.Trim();
        if (m.Near) IberianAge(m, one, low, low, of.Extra | 1, low.Wide, -way, ground, of.Paint);

        // ---- On the terraces.
        void On(in IberianBody b, float deck, int kind) => IberianOnTerrace(m, b.X0 + 0.4f, b.X1 - 0.4f, b.Z0 + 1.5f, b.Z1 - 0.4f, deck, way, kind, of.Oak, of.Dye);
        On(low, ground, of.Extra % 2 == 0 ? 3 : 1);
        On(stair, first, 0);
        On(back, first, of.Extra % 2 == 0 ? 2 : 5);
        if (earth)
        {
            // The poles of the ceilings stand out of the walls, and a ladder does for a stair.
            foreach (IberianBody b in (IberianBody[])[low, stair, high])
                for (int i = 0; i < m.Pick(7, 4, 0); i++) { float x = b.X0 + b.Wide * (i + 0.5f) / m.Pick(7, 4, 1); m.Beam(KitMaterial.Timber, of.Oak, new(x, b.Deck - 0.12f, b.Z1 - 0.02f), new(x, b.Deck - 0.12f, b.Z1 + 0.34f), 0.13f, 0.13f); }
            IberianLadder(m, new(way * -3.9f, ground, zm + 0.75f), new(way * -3.9f, first + crest + 0.5f, zm + 0.05f), of.Oak);
        }
        IberianSmoke(m, of.Extra % 3, way * -4.3f, z0 + 0.8f, first + (m.Far ? crest : 0), first + 1.7f, of.Lime, of.Cover.Clay);
        IberianSmoke(m, (of.Extra + 1) % 3, way * 4.3f, zn - 0.9f, second, second + 1.9f, of.Lime, of.Cover.Clay);
        IberianSmoke(m, 2, way * 4.3f, 1.2f, first + (m.Far ? crest : 0), first + 1.5f, of.Lime, of.Cover.Clay);
    }

    /// <summary>A ladder of poles, from its foot to its upper end; it stands square to z.</summary>
    private static void IberianLadder(Mason m, Vector3 foot, Vector3 top, uint oak)
    {
        if (m.Far) return;
        Vector3 out1 = new(0.24f, 0, 0);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, oak, foot + out1 * s, top + out1 * s, 0.07f, 0.07f);
        int rungs = m.Near ? (int)((top.Y - foot.Y) / 0.36f) : 0;
        for (int i = 1; i < rungs; i++) { Vector3 p = Vector3.Lerp(foot, top, (float)i / rungs); m.Beam(KitMaterial.Timber, oak, p - out1, p + out1, 0.04f, 0.04f, false); }
    }

    /// <summary>A house of stone with arms over a gate that has been walled up, and what three generations of lodgers have put on top of it.</summary>
    private static void IberianOldPalace(Mason m, IberianCorralCard card, IberianMakings of, float hw, float z0, float z1, float ground, float each)
    {
        ground += 0.7f;
        float way = of.Side, zb = z0 + 2.4f, w = 6.1f, cut = -hw + w, jetty = card.High is C.Studs or C.Nogged ? 0.4f : 0;
        int floors = card.Floors;
        bool flat = card.Crest == R.Terrace;
        float Level(int k) => ground + each * (k - 1);
        float attic = Level(floors), high = attic + (flat ? 1.0f : 0.35f), side = Level(floors - 1) + 0.3f;
        IberianSkin poor = IberianCoated(card.Low == C.Toledo ? C.Ochre : C.White, new Rng(of.Extra + 5));
        IberianBody Body(float a, float b, float top) => new(way > 0 ? a : -b, way > 0 ? b : -a, zb, z1 - jetty, top) { Split = ground - 0.05f, Jetty = jetty, Below = of.Low, Above = of.High, Cover = of.Cover, Oak = of.Oak, Party = Sides.Left | Sides.Right | (of.High.Studs != 0 ? Sides.Back : Sides.None), Skirt = 0 };
        IberianBody great = Body(-hw, cut, high) with { Top = flat ? IberianCap.Flat : card.Crest == R.Hip ? IberianCap.Hip : IberianCap.Gable, Rise = w / 2 * (card.Crest == R.Hip ? 0.36f : 0.42f), Floors = Enumerable.Range(1, floors - 1).Select(Level).ToArray(), Sag = 0.12f };
        // The other part has lost its upper floor, and what is there now is lime over whatever lay about.
        IberianBody less = Body(cut, hw, side) with { Top = IberianCap.Eaves, Rise = (z1 - zb) / 2 * 0.34f, Jetty = 0, Z1 = z1 - jetty, Above = poor with { Quoins = false }, Floors = [], Sag = 0.14f, Hidden = way > 0 ? Sides.Left : Sides.Right };

        // ---- The gate, and the door in it.
        var front = new IberianFront(m, great, of.Oak, of.Paint, 7);
        uint stone = Mix(of.Low.Tint, White, 0.5f), brick = Rgb(1, 0.92f, 0.82f);
        float gx = way * 0.7f, gw = 2.7f, gh = 3.2f;
        Head head = card.Extra == 1 ? Head.Pointed : Head.Round;
        front.Taken.Add(new Opening(gx, 0, gw, gh));
        if (!m.Far) front.Holes.Add(new Opening(gx, 0, gw, gh, head, Fill.Open) { Depth = 0.17f, Frame = 0.42f, FrameMaterial = KitMaterial.Ashlar, FrameTint = stone });
        front.Later(() =>
        {
            Facade f = front.Plane(0), g = new(f.At(gx, 0, -0.17f), f.Right);
            Opening[] left = [of.Low.Door(-way * 0.45f, 0.95f, 2.05f, Head.Flat, of.Paint) with { Frame = 0.12f, FrameMaterial = KitMaterial.Timber, FrameTint = of.Oak }, of.Low.Glass(way * 0.6f, 1.5f, 0.5f, 0.55f) with { Frame = 0.08f }];
            if (m.Far) { m.Anchor("door", g.At(left[0].X, 0, 0.02f), g.Out); m.Anchor("window", g.At(left[1].X, 1.775f, 0.02f), g.Out); m.Quad(KitMaterial.Brick, brick, f.At(gx - gw / 2, 0, 0.03f), f.At(gx + gw / 2, 0, 0.03f), f.At(gx + gw * 0.3f, gh, 0.03f), f.At(gx - gw * 0.3f, gh, 0.03f)); return; }
            m.Wall(g, gw + 0.1f, gh + 0.04f, left, KitMaterial.Brick, brick, false);
        });
        front.Later(() => IberianArms(m, front.Plane(0), -way * 1.75f, 2.6f, 0.75f, IberianMarble, of.Dye));
        front.Shut(-way * 1.75f - 0.6f, 2.2f, -way * 1.75f + 0.6f, 3.7f);
        front.Slit(-way * 1.9f, 1.1f, 0.45f, 0.6f);
        for (int k = 1; k < floors; k++)
        {
            float y = Level(k);
            if (k == 2) { for (int i = 0; i < 3; i++) front.Add(front.Skin(y).Glass((i - 1) * 1.75f, y + 0.04f, 0.8f, 1.9f)); front.Corridor(-w / 2 + 0.02f, w / 2 - 0.02f, y, y + each - 0.12f, false, false, jetty > 0 ? 0.48f : 0.8f); }
            else IberianPoorRooms(m, front, y, each, -w / 2, w / 2, k > 2 ? 3 : 4, of.Extra, k);
        }
        var annex = new IberianFront(m, less, of.Oak, of.Paint, 4);
        annex.Door(-way * 0.7f, 0.9f, 2.05f, Head.Flat);
        annex.Window(way * 0.75f, 1.3f, 0.65f, 0.85f, false, true);
        for (int k = 1; k < floors - 1; k++) IberianPoorRooms(m, annex, Level(k), each, -less.Wide / 2, less.Wide / 2, 2, of.Extra + 2, k);
        List<Opening> Behind(IberianBody b, int count)
        {
            var holes = new List<Opening>();
            for (int k = 0; k < count; k++) { holes.Add(k == 0 ? of.Low.Door(0.8f, 0.9f, 2.0f, Head.Flat, of.Paint) : b.Above.Glass(0.9f, Level(k) + 1, 0.6f, 0.8f)); if (b.Wide > 5) holes.Add((k == 0 ? of.Low : b.Above).Glass(-1.3f, k == 0 ? 1.4f : Level(k) + 0.9f, 0.6f, 0.8f)); }
            return holes;
        }
        IberianRaise(m, great, s => s == 0 ? front.Holes : s == 2 ? Behind(great, floors) : s == (way > 0 ? 1 : 3) ? [of.High.Glass(0.8f, attic - 1.45f, 0.55f, 0.75f)] : []);
        IberianRaise(m, less, s => s == 0 ? annex.Holes : s == 2 ? Behind(less, floors - 1) : []);
        front.Trim();
        annex.Trim();
        IberianAge(m, annex, less, less, of.Extra | 1, less.Wide, way, ground, of.Paint);
        if (m.Near) IberianWashing(m, less.Front(ground).At(-1.2f, Level(floors - 1) - 0.2f, 0.35f), less.Front(ground).At(1.2f, Level(floors - 1) - 0.2f, 0.35f), of.Dye, 4);

        // ---- And on the roof whoever came last.
        if (flat)
        {
            float a = great.X0 + 0.3f, b = great.X1 - 0.3f;
            IberianRaise(m, new IberianBody(way > 0 ? a + 2.4f : a, way > 0 ? b : b - 2.4f, zb + 0.3f, zb + 3.2f, great.Deck + 2.2f) { Foot = m.Far ? high : great.Deck, Top = way > 0 ? IberianCap.Left : IberianCap.Right, Rise = 0.7f, Above = poor with { Quoins = false, Bands = false, Skirt = 0 }, Cover = of.Cover, Oak = of.Oak, Eave = m.Far ? 0 : 0.2f }, s => s == 0 ? [poor.Door(-0.8f, 0.8f, 1.8f, Head.Flat, of.Paint) with { Y = great.Deck + 0.02f, Frame = 0.1f }, poor.Glass(0.6f, great.Deck + 1.0f, 0.55f, 0.6f)] : []);
            IberianOnTerrace(m, a + 0.1f, b - 0.1f, z1 - jetty - 3.4f, z1 - jetty - 0.4f, great.Deck, way, 0, of.Oak, of.Dye);
        }
        IberianSmoke(m, of.Extra % 3, way * (cut - 1.0f), zb + 4.4f, high - (flat ? 0.7f : 0), high + great.Rise + 0.4f, of.Lime, of.Cover.Clay);
        IberianSmoke(m, 2, way * (hw - 0.7f), zb + 1.6f, side + 0.3f, side + less.Rise + 0.9f, of.Lime, of.Cover.Clay);
        IberianSmoke(m, 0, way * (-hw + 0.7f), zb + 1.0f, high - (flat ? 0.7f : -0.2f), high + (flat ? 1.4f : great.Rise + 0.4f), of.Lime, of.Cover.Clay);
        IberianBehind(m, hw, z0, zb, 1, way, ground, side, of.Low, of.Cover, of.Oak, of.Paint, of.Extra);
    }
}
