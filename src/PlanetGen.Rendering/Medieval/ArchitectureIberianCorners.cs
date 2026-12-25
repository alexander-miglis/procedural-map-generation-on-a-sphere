// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;
using C = PlanetGen.Rendering.Medieval.Architecture.IberianCoat;
using R = PlanetGen.Rendering.Medieval.Architecture.IberianCrest;
using U = PlanetGen.Rendering.Medieval.Architecture.IberianUpper;

namespace PlanetGen.Rendering.Medieval;

// Iberian houses that make a street worth walking down: the one at the corner, the tower of an old family, and what stands on arches.
public static partial class Architecture
{
    // ---- What houses stand on -----------------------------------------------------------------------

    /// <summary>What carries the house over a porch: round arches on piers, horseshoes on marble, pointed arches, posts of timber, columns under a beam.</summary>
    internal enum IberianStand { None, Piers, Moorish, Pointed, Posts, Columns }

    /// <summary>A part of the ground floor left open to the street, under the rooms above. It reaches the front, and the side walls it touches are open too.</summary>
    private readonly record struct IberianRecess(IberianStand Kind, float X0, float X1, float Deep, int Bays);

    /// <summary>
    /// The ground floor of a house with a porch in it.
    /// </summary>
    /// <param name="b">The storey: its High is the floor of the rooms above.</param>
    /// <param name="holes">Openings of the four walls, and as the fifth those of the wall at the back of the porch, all counted from the middle of the wall they are in.</param>
    private static void IberianUnder(Mason m, IberianBody b, IberianRecess r, uint oak, Func<int, List<Opening>> holes)
    {
        IberianSkin skin = b.Above;
        float inner = b.Z1 - r.Deep, high = b.High, skirt = b.Skirt;
        Sides party = b.Party;
        bool left = r.X0 <= b.X0 + 0.01f, right = r.X1 >= b.X1 - 0.01f;
        Facade front = new(new(b.Middle, 0, b.Z1), Vector3.UnitX), rear = new(new(b.Middle, 0, inner), Vector3.UnitX);
        void Piece(in Facade f, float x0, float x1, List<Opening> openings, bool plain = false)
        {
            float mid = (x0 + x1) / 2, half = (x1 - x0) / 2;
            if (half < 0.02f) return;
            Facade g = new(f.At(mid, 0), f.Right);
            var mine = openings.Where(o => o.X > x0 && o.X < x1).Select(o => o with { X = o.X - mid }).ToList();
            m.Wall(g, 2 * half, high, mine, skin.Wall, skin.Tint, f.Origin.Z == inner);
            if (m.Far || plain) return;
            IberianSurrounds(m, g, mine, half);
            IberianCourses(m, g, half, 0, high, skin, skirt, [], mine);
        }
        if (m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[0, 2, 1, 3]) { Facade f = Facade.Around(s, b.X0, b.X1, b.Z0, b.Z1); float half = s % 2 == 0 ? b.Wide / 2 : b.Deep / 2; Piece(f, -half, half, holes(s)); }
            foreach (Opening o in holes(4)) if (o.Fill is Fill.Glass or Fill.Door) m.Anchor(o.Fill == Fill.Glass ? "window" : "door", o.Fill == Fill.Glass ? rear.At(o.X, o.Y + o.H / 2, 0.02f) : rear.At(o.X, o.Y, 0.02f), rear.Out);
            // The shade in it, with a point where there are arches.
            float gap = (r.X1 - r.X0) / r.Bays, top = r.Kind >= IberianStand.Posts ? high - 0.35f : high - 0.45f;
            for (int i = 0; i < r.Bays; i++)
            {
                float a = r.X0 - b.Middle + gap * i + 0.28f, c = a + gap - 0.56f;
                m.Quad(KitMaterial.Plaster, IberianDim, front.At(a, 0, 0.04f), front.At(c, 0, 0.04f), front.At(c, top, 0.04f), front.At(a, top, 0.04f));
            }
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                if (s == 1 ? !right : !left) continue;
                Facade f = Facade.Around(s, b.X0, b.X1, inner, b.Z1);
                m.Quad(KitMaterial.Plaster, IberianDim, f.At(-r.Deep / 2 + 0.3f, 0, 0.04f), f.At(r.Deep / 2 - 0.3f, 0, 0.04f), f.At(r.Deep / 2 - 0.3f, top, 0.04f), f.At(-r.Deep / 2 + 0.3f, top, 0.04f));
            }
            return;
        }

        // ---- The walls that are left.
        float w = b.Wide / 2, d = b.Deep / 2;
        Piece(front, -w, r.X0 - b.Middle, holes(0));
        Piece(front, r.X1 - b.Middle, w, holes(0));
        Piece(Facade.Around(2, b.X0, b.X1, b.Z0, b.Z1), -w, w, holes(2));
        Piece(Facade.Around(1, b.X0, b.X1, b.Z0, b.Z1), right ? -d + r.Deep : -d, d, holes(1), party.HasFlag(Sides.Right));
        Piece(Facade.Around(3, b.X0, b.X1, b.Z0, b.Z1), -d, left ? d - r.Deep : d, holes(3), party.HasFlag(Sides.Left));
        Piece(rear, r.X0 - b.Middle, r.X1 - b.Middle, holes(4));
        // Where the porch does not reach a side there is a wall across it.
        if (!left) m.Quad(skin.Wall, Times(skin.Tint, 0.94f), new(r.X0, 0, b.Z1), new(r.X0, 0, inner), new(r.X0, high, inner), new(r.X0, high, b.Z1));
        if (!right) m.Quad(skin.Wall, Times(skin.Tint, 0.94f), new(r.X1, 0, inner), new(r.X1, 0, b.Z1), new(r.X1, high, b.Z1), new(r.X1, high, inner));

        // ---- The ceiling and the floor.
        m.Quad(KitMaterial.Planks, Times(oak, 0.8f), new(r.X0, high, inner), new(r.X1, high, inner), new(r.X1, high, b.Z1), new(r.X0, high, b.Z1), Vector3.UnitX);
        m.Quad(KitMaterial.Ashlar, Rgb(0.94f, 0.90f, 0.82f), new(r.X0, 0.03f, b.Z1), new(r.X1, 0.03f, b.Z1), new(r.X1, 0.03f, inner), new(r.X0, 0.03f, inner));
        const float thick = 0.46f;
        if (m.Near)
        {
            int joists = Math.Max(2, (int)MathF.Round((r.X1 - r.X0) / 0.95f));
            for (int i = 0; i < joists; i++)
            {
                float x = r.X0 + (r.X1 - r.X0) * (i + 0.5f) / joists;
                m.Beam(KitMaterial.Timber, oak, new(x, high - 0.1f, inner), new(x, high - 0.1f, b.Z1 - thick), 0.13f, 0.17f, false);
            }
        }

        // ---- What holds the house up.
        void Line(in Facade f, float x0, float x1, int bays, bool cheek0, bool cheek1, bool ends)
        {
            if (r.Kind is IberianStand.Posts or IberianStand.Columns)
            {
                bool wood = r.Kind == IberianStand.Posts;
                const float beam = 0.34f;
                float under = high - beam;
                for (int i = ends ? 0 : 1; i <= bays; i++)
                {
                    float x = Math.Clamp(x0 + (x1 - x0) * i / bays, x0 + 0.2f, x1 - 0.2f);
                    if (!ends && i == bays) break;
                    Vector3 at = f.At(x, 0, -0.2f);
                    m.Block(KitMaterial.Ashlar, skin.Quoins ? skin.Tint : Rgb(1, 0.94f, 0.84f), at.X, 0, at.Z, 0.40f, wood ? 0.5f : 0.24f, 0.40f);
                    if (wood)
                    {
                        m.Beam(KitMaterial.Timber, oak, f.At(x, 0.5f, -0.2f), f.At(x, under, -0.2f), 0.24f, 0.24f, false);
                        if (m.Near) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) if (x + t * 0.7f > x0 && x + t * 0.7f < x1) m.Beam(KitMaterial.Timber, oak, f.At(x + t * 0.06f, under - 0.66f, -0.2f), f.At(x + t * 0.66f, under + 0.02f, -0.2f), 0.14f, 0.15f, false);
                    }
                    else
                    {
                        m.Lathe(KitMaterial.Plaster, Rgb(1, 0.94f, 0.82f), at.X, at.Z, m.Pick(9, 5, 4), [new(0.17f, 0.24f), new(0.145f, under - 0.3f)]);
                        m.Taper(KitMaterial.Ashlar, Rgb(1, 0.94f, 0.82f), at.X, under - 0.3f, at.Z, 0.28f, 0.28f, 0.42f, 0.42f, 0.18f, true, true);
                        m.Beam(KitMaterial.Timber, oak, f.At(Math.Max(x - 0.5f, x0 + 0.01f), under - 0.06f, -0.2f), f.At(Math.Min(x + 0.5f, x1 - 0.01f), under - 0.06f, -0.2f), 0.25f, 0.12f);
                    }
                }
                m.Beam(KitMaterial.Timber, oak, f.At(x0 + (ends ? 0.01f : 0.36f), high - beam / 2, -0.2f), f.At(x1 - (ends ? 0.01f : 0), high - beam / 2, -0.2f), ends ? 0.32f : 0.30f, beam - 0.02f);
                return;
            }
            IberianHead head = r.Kind switch { IberianStand.Moorish => IberianHead.Horseshoe, IberianStand.Pointed => IberianHead.Keel, _ => IberianHead.Round };
            bool brick = skin.Wall is KitMaterial.Brick or KitMaterial.Rubble, marble = r.Kind == IberianStand.Moorish;
            var order = new IberianOrder(head, skin.Wall, skin.Tint, marble ? White : brick ? Rgb(1, 0.90f, 0.80f) : Mix(skin.Frame, White, 0.3f), marble ? Rgb(0.78f, 0.40f, 0.30f) : brick ? Rgb(0.94f, 0.82f, 0.72f) : Mix(skin.Frame, White, 0.45f))
            { Ring = marble ? KitMaterial.Plaster : brick ? KitMaterial.Brick : KitMaterial.Ashlar, Band = 0.2f, Shaft = marble ? 0.14f : 0, Steps = (1, 3) };
            const float cheek = 0.5f;
            float a = cheek0 ? cheek : 0.02f, z = cheek1 ? cheek : 0.02f, bay = (x1 - x0 - a - z) / bays;
            // The first and the last arch rest on cheeks of the same width, so the narrow end is made good by a little wall.
            float spring = Math.Min(high - 0.42f - bay * 0.5f * (head == IberianHead.Keel ? 1.25f : head == IberianHead.Horseshoe ? 1.2f : 1), high * 0.66f);
            Facade g = new(f.At((x0 + a + x1 - z) / 2, 0), f.Right);
            IberianArcade(m, g, -(x1 - z - x0 - a) / 2, (x1 - z - x0 - a) / 2, 0, spring, high, bays, thick, order, Math.Max(a, z), Math.Max(a, z) - (cheek0 && cheek1 ? thick : 0));
        }
        Line(front, r.X0 - b.Middle, r.X1 - b.Middle, r.Bays, true, true, true);
        int deepBays = Math.Max(1, (int)MathF.Round(r.Deep / 2.9f));
        // Along a side the first support is the one at the corner of the front.
        if (right) Side(1);
        if (left) Side(3);
        void Side(int s)
        {
            Facade f = Facade.Around(s, r.X0, r.X1, inner, b.Z1);
            if (r.Kind is IberianStand.Posts or IberianStand.Columns)
            {
                float x0 = s == 1 ? 0.36f : 0, x1 = r.Deep - (s == 1 ? 0 : 0.36f);
                m.Beam(KitMaterial.Timber, oak, f.At(x0 - r.Deep / 2, high - 0.17f, -0.2f), f.At(x1 - r.Deep / 2, high - 0.17f, -0.2f), 0.30f, 0.31f, false);
                return;
            }
            Line(f, -r.Deep / 2, r.Deep / 2, deepBays, true, true, true);
            // Its inner face goes on to the wall at the back.
            float e = s == 1 ? r.X1 - thick : r.X0 + thick, z0 = inner, z1 = inner + 0.46f;
            if (s == 1) m.Quad(skin.Wall, Times(skin.Tint, 0.9f), new(e, 0, z0), new(e, 0, z1), new(e, high, z1), new(e, high, z0)); else m.Quad(skin.Wall, Times(skin.Tint, 0.9f), new(e, 0, z1), new(e, 0, z0), new(e, high, z0), new(e, high, z1));
        }
    }

    private static readonly uint IberianDim = Rgb(0.34f, 0.27f, 0.22f);

    /// <summary>An eight-sided turret on a corbel, for the corner of a house.</summary>
    /// <param name="y0">Its floor, and <paramref name="y1"/> its eaves.</param>
    /// <param name="crown">Merlons round a flat top, rather than a cone of tiles.</param>
    /// <param name="side">1 or -1: the side whose faces have the lights.</param>
    private static void IberianGarita(Mason m, float x, float z, float r, float y0, float y1, in IberianSkin skin, in IberianCover cover, bool crown, float side, int lights)
    {
        uint tint = skin.Tint, frame = skin.Frame;
        KitMaterial wall = skin.Studs != 0 ? KitMaterial.Plaster : skin.Wall;
        float half = r * MathF.Tan(MathF.PI / 8), tip = y0 - r * 1.05f, high = r * 1.45f, light = Math.Min(1.2f, y1 - y0 - 1.1f);
        IberianSkin dress = skin;
        if (m.Far)
        {
            m.Block(wall, tint, x, y0 - 0.4f, z, r * 1.8f, y1 - y0 + 0.4f, r * 1.8f, Sides.None);
            if (!crown) m.Taper(cover.Pan, cover.Under, x, y1, z, r * 1.95f, r * 1.95f, 0.02f, 0.02f, high, false, true);
        }
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI / 4;
            Vector3 n = new(MathF.Sin(a), 0, MathF.Cos(a)), right = new(n.Z, 0, -n.X), c = new(x, 0, z);
            Facade f = new(c + n * r, right);
            // The front, the corner and the side have windows.
            bool open = k == 0 || (side > 0 ? k is 1 or 2 : k is 7 or 6), lit = open && k % 2 == 0;
            var holes = new List<Opening>();
            if (lit) for (int i = 0; i < lights; i++) holes.Add(dress.Glass(0, y0 + 0.75f + i * 2.8f, half * 0.95f, light, Head.Round) with { Frame = 0.1f, Uprights = 0 });
            if (m.Far) { foreach (Opening o in holes) m.Anchor("window", f.At(o.X, o.Y + o.H / 2, 0.02f), f.Out); continue; }
            m.Wall(f, [new(-half, y0), new(half, y0), new(half, y1), new(-half, y1)], holes, wall, tint, !crown);
            m.Quad(KitMaterial.Ashlar, Mix(frame, White, 0.4f), Low(-1, tip, 0.25f), Low(1, tip, 0.25f), f.At(half, y0), f.At(-half, y0));
            Vector3 Low(int s, float y, float t) => (c + n * r * t + right * (s * half * t)) with { Y = y };
            Vector3 Rim(int s, float o, float y) => (c + n * (r + o) + right * (s * (r + o) * MathF.Tan(MathF.PI / 8))) with { Y = y };
            if (crown)
            {
                m.Quad(wall, Times(tint, 0.9f), Rim(1, -0.22f, y1 - 0.8f), Rim(-1, -0.22f, y1 - 0.8f), Rim(-1, -0.22f, y1), Rim(1, -0.22f, y1));
                m.Quad(KitMaterial.Ashlar, Mix(frame, White, 0.3f), Rim(-1, 0, y1), Rim(1, 0, y1), Rim(1, -0.22f, y1), Rim(-1, -0.22f, y1), n);
                m.Poly(KitMaterial.Brick, White, [Rim(-1, -0.22f, y1 - 0.8f), Rim(1, -0.22f, y1 - 0.8f), new(x, y1 - 0.8f, z)]);
                m.Slab(f, wall, tint, -half * 0.62f, half * 0.62f, y1, y1 + 0.42f, -0.01f, default, -0.21f);
                Vector3 back = f.At(0, 0, -0.21f);
                Facade g = new(back, -right);
                m.Quad(wall, Times(tint, 0.9f), g.At(-half * 0.62f, y1), g.At(half * 0.62f, y1), g.At(half * 0.62f, y1 + 0.42f), g.At(-half * 0.62f, y1 + 0.42f));
                continue;
            }
            Vector3 apex = new(x, y1 + high, z);
            m.Poly(cover.Pan, k % 2 == 0 ? cover.Under : Times(cover.Under, 0.95f), [Rim(-1, 0.13f, y1 - 0.02f), Rim(1, 0.13f, y1 - 0.02f), apex], apex - f.At(0, y1));
            m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.54f, 0.48f), Rim(1, 0.13f, y1 - 0.02f), Rim(-1, 0.13f, y1 - 0.02f), f.At(-half, y1 - 0.02f), f.At(half, y1 - 0.02f), right);
        }
        if (m.Far || crown) return;
        m.Taper(KitMaterial.Iron, IberianGilt, x, y1 + high - 0.1f, z, 0.12f, 0.12f, 0.02f, 0.02f, 0.5f, false);
    }

    // ---- The house at the corner --------------------------------------------------------------------

    /// <summary>What marks the corner of a corner house.</summary>
    internal enum IberianNook { Turret, Boxes, Porch, Lantern, Twins, Crown }

    private readonly record struct IberianCornerCard(int Floors, C Low, C High, R Crest, int Clay, IberianNook Nook, U Upper, IberianStand Porch = IberianStand.None);

    private static readonly IberianCornerCard[] IberianCornerPack =
    [
        new(2, C.White, C.White, R.Terrace, 0, IberianNook.Lantern, U.Balconies),
        new(3, C.Toledo, C.Toledo, R.Hip, 0, IberianNook.Turret, U.Windows),
        new(2, C.Gold, C.Gold, R.Arches, 1, IberianNook.Twins, U.Windows),
        new(3, C.Rubble, C.Ochre, R.Hip, 2, IberianNook.Porch, U.Long, IberianStand.Posts),
        new(3, C.Brick, C.Brick, R.Hip, 1, IberianNook.Porch, U.Twins, IberianStand.Moorish),
        new(2, C.White, C.White, R.Posts, 0, IberianNook.Boxes, U.Windows),
        new(3, C.Gold, C.Gold, R.Terrace, 0, IberianNook.Crown, U.Twins),
        new(2, C.Rubble, C.White, R.Gable, 3, IberianNook.Porch, U.Corridor, IberianStand.Columns),
        new(3, C.Oxblood, C.Oxblood, R.Hip, 2, IberianNook.Boxes, U.Shutters),
        new(3, C.Rose, C.Rose, R.Terrace, 0, IberianNook.Porch, U.Balconies, IberianStand.Piers),
        new(2, C.Earth, C.Earth, R.Merlons, 0, IberianNook.Lantern, U.Twins),
        new(3, C.White, C.White, R.Hip, 4, IberianNook.Turret, U.Shutters)
    ];

    private static KitMesh IberianCornerHouse(int seed, int lod)
    {
        const float hw = 4.05f, z1 = 4.1f, z0 = -4.1f, eave = 0.14f;
        var rng = new Rng(seed * 11 + 3);
        var m = new Mason("iberian corner house", seed, lod);
        IberianCornerCard card = IberianCornerPack[(seed & 0x7fffffff) % IberianCornerPack.Length];
        float side = Chance(rng, 0.5f) ? 1 : -1;
        IberianSkin low = IberianCoated(card.Low, rng), high = card.High == card.Low ? low : IberianCoated(card.High, rng);
        IberianCover cover = IberianCover.Of(card.Clay, rng);
        uint oak = Oak(rng), paint = IberianPaint(rng), dye = Dye(rng);
        var trade = (IberianTrade)(1 + rng.NextInt(9));
        int extra = rng.NextInt(6), awning = rng.NextInt(3);
        bool iron = Chance(rng, 0.5f), porch = card.Porch != IberianStand.None, loft = card.Crest is R.Posts or R.Arches, flat = card.Crest is R.Terrace or R.Merlons;
        float ground = Draw(rng, 3.4f, 3.7f), each = Draw(rng, 2.75f, 3.0f);
        float attic = ground + each * (card.Floors - 1), eaves = attic + (loft ? 0 : flat ? 1.1f : 0.35f);
        var levels = new float[card.Floors];
        for (int k = 1; k < card.Floors; k++) levels[k] = ground + each * (k - 1);
        IberianCap top = card.Crest switch { R.Terrace => IberianCap.Flat, R.Merlons => IberianCap.Merlons, R.Gable => IberianCap.Gable, R.Hip => IberianCap.Hip, _ => IberianCap.None };
        var body = new IberianBody(-hw, hw, z0, z1, eaves)
        {
            Top = top, Rise = top == IberianCap.Gable ? hw * 0.46f : hw * 0.40f, Eave = eave, Verge = 0.03f, Split = !porch && card.High != card.Low ? ground - 0.05f : 0, Below = low, Above = high, Cover = cover, Oak = oak,
            Floors = [.. levels.Skip(1)], Skirt = Draw(rng, 0.8f, 1.1f), Foot = porch && !m.Far ? ground : 0, Paving = Chance(rng, 0.5f) ? KitMaterial.Plaster : KitMaterial.Brick, PavingTint = Rgb(0.94f, 0.88f, 0.80f)
        };
        var fronts = new IberianFront[4];
        for (int s = 0; s < 4; s++) fronts[s] = new IberianFront(m, body, oak, paint, s == 0 ? 6 : s == 2 ? 0 : 4, s);
        IberianFront front = fronts[0], near = fronts[side > 0 ? 1 : 3];
        // On the wall at either side, which way the street lies.
        static float Fore(int s) => s == 1 ? -1 : 1;
        int close = side > 0 ? 1 : 3;

        // ---- What the corner itself has.
        const float nook = 3.7f, r = 1.08f;
        float tx = side * (hw - r + 0.03f), tz = z1 - r + 0.74f, ty = ground + 0.35f;
        bool turret = card.Nook is IberianNook.Turret or IberianNook.Crown;
        if (turret)
        {
            front.Shut(tx - r - 0.25f, ty - 1.2f, tx + r + 1, 99);
            near.Shut(Math.Min(Fore(close) * 5, Fore(close) * 2.2f), ty - 1.2f, Math.Max(Fore(close) * 5, Fore(close) * 2.2f), 99);
        }
        if (card.Nook == IberianNook.Boxes)
            for (int k = 1; k < card.Floors; k++)
            {
                float bx = side * (hw - 0.95f);
                if (k == 1 || extra % 2 == 0) { front.Box(bx, levels[k], 1.8f, Math.Min(2.05f, each - 0.4f), Mix(oak, paint, 0.6f), k == card.Floors - 1 || extra % 2 != 0); front.Shut(bx - 1.1f, levels[k], bx + 1.1f, levels[k] + 2.2f); }
            }
        if (card.Nook == IberianNook.Twins)
        {
            // Two windows that meet at the corner, for whoever wants to see down both streets.
            front.Twin(side * (hw - 1.0f), levels[1] + 0.7f, 1.35f, 1.7f, IberianHead.Horseshoe);
            near.Twin(Fore(close) * (z1 - 1.0f), levels[1] + 0.7f, 1.35f, 1.7f, IberianHead.Horseshoe);
            front.Shut(side * (hw - 1.0f) - 1, levels[1], side * (hw - 1.0f) + 1, levels[1] + 2.6f);
            near.Shut(Fore(close) * (z1 - 1.0f) - 1, levels[1], Fore(close) * (z1 - 1.0f) + 1, levels[1] + 2.6f);
        }

        // ---- At street level.
        var under = body with { High = ground, Foot = 0, Top = IberianCap.None, Above = low, Split = 0, Floors = [] };
        var street = new IberianFront[5];
        for (int s = 0; s < 4; s++) street[s] = porch ? new IberianFront(m, under, oak, paint, 0, s) : fronts[s];
        var recess = new IberianRecess(card.Porch, side > 0 ? hw - nook : -hw, side > 0 ? hw : nook - hw, 3.3f, 1);
        if (porch)
        {
            var hall = new IberianFront(m, under with { Z1 = z1 - recess.Deep }, oak, paint, 0);
            street[4] = hall;
            front.Taken.Add(new Opening((recess.X0 + recess.X1) / 2, 0, nook, ground + 0.5f, Head.Flat, Fill.Open));
            float mid = (recess.X0 + recess.X1) / 2;
            hall.Shop(mid - side * 0.68f, 1.6f, trade, dye, 0);
            hall.Door(mid + side * 1.0f, 0.9f, 2.1f, Head.Flat);
            street[0].Door(-side * 2.9f, 1.05f, 2.2f);
            street[0].Slit(-side * 1.3f, 1.5f, 0.55f, 0.8f);
        }
        else
        {
            float sw = 2.3f, sx = side * (hw - 0.82f - sw / 2);
            bool arch = card.Low is C.Gold or C.Brick or C.Toledo or C.White && extra % 2 == 0;
            front.Shop(sx, sw, trade, dye, turret ? 0 : awning, arch, false, 0.78f);
            near.Shop(Fore(close) * (z1 - 0.6f - sw / 2), sw, trade, dye, 0, arch, true, 0.78f);
            if (card.Low is C.White or C.Earth) front.Moorish(-side * 2.4f, 1.15f, 2.4f, extra % 2 == 0 ? Rgb(0.96f, 0.74f, 0.46f) : Rgb(0.42f, 0.60f, 0.66f)); else front.Door(-side * 2.4f, 1.15f, 2.4f, card.Low == C.Gold ? Head.Pointed : Head.Round);
        }
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            // A back door, and a window or two that light the stair and the store.
            float f = Fore(s);
            street[s].Door(-f * 2.7f, 0.95f, 2.05f, Head.Flat);
            if (s != close) street[s].Window(f * 2.2f, 1.2f, 0.8f, 1.1f);
            if (s != close || !porch) street[s].Window(-f * 0.6f, 1.35f, 0.7f, 0.9f);
        }

        // ---- The floors above, on all sides.
        for (int k = 1; k < card.Floors; k++)
        {
            float room = (k + 1 < card.Floors ? levels[k + 1] : attic) - levels[k];
            U sort = k == 1 ? card.Upper : card.Upper is U.Twins ? U.Twins : card.Upper is U.Shutters or U.Balconies ? U.Shutters : U.Windows;
            IberianStorey(front, sort, k, levels[k], room, 2 * hw, 3, side, paint, oak, iron, cover.Clay, extra, false, true);
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
                IberianStorey(fronts[s], sort is U.Twins && k == 1 ? U.Twins : sort is U.Shutters ? U.Shutters : (k + extra) % 2 == 0 ? U.Slits : U.Windows, k, levels[k], room, z1 - z0, sort is U.Twins && k == 1 ? 2 : 3, 1, paint, oak, iron, cover.Clay, extra + s, false, true);
            fronts[2].Window(1.6f, levels[k] + 0.95f, 0.8f, 1.0f);
            fronts[2].Window(-1.8f, levels[k] + 0.95f, 0.7f, 0.9f);
        }

        if (porch)
        {
            IberianUnder(m, under, recess, oak, s => street[s].Holes);
            IberianRaise(m, body with { Skirt = 0, Foot = ground }, s => fronts[s].Holes);
        }
        else IberianRaise(m, body, s => fronts[s].Holes);
        foreach (IberianFront f in fronts) f.Trim();
        if (porch) foreach (IberianFront f in street) f.Trim();
        if (card.Nook == IberianNook.Turret || card.Nook == IberianNook.Crown)
            IberianGarita(m, tx, tz, r, ty, eaves + (flat ? 1.7f : 1.3f), high with { Bands = false }, cover, card.Nook == IberianNook.Crown, side, card.Floors - 1);

        // ---- Over the roofs.
        uint lime = high.Wall == KitMaterial.Plaster ? high.Tint : Rgb(1, 0.96f, 0.88f);
        if (loft) IberianLookout(m, -hw, hw, z0, z1, eaves, eaves + 2.45f, high, cover, oak, card.Crest == R.Arches, eave);
        float roof = loft ? eaves + 2.45f : eaves;
        if (top == IberianCap.Hip) IberianCornice(m, -hw, hw, z0, z1, eaves - 0.16f, 0.09f, 0.16f, Mix(high.Frame, White, 0.4f));
        IberianSmoke(m, extra % 3, -side * (flat ? hw - 0.6f : 1.7f), flat ? z0 + 0.7f : -1.2f, flat ? (m.Far ? eaves : body.Deck) : roof + 0.6f, roof + (flat ? 1.2f : 2.3f), lime, cover.Clay);
        if (flat)
        {
            IberianStairHead(m, side > 0 ? -hw + 0.3f : hw - 2.4f, side > 0 ? -hw + 2.4f : hw - 0.3f, z0 + 1.6f, z0 + 4.2f, body.High, body.Deck, high, cover, paint);
            if (card.Nook == IberianNook.Lantern) IberianLookout(m, side > 0 ? hw - 3.22f : -hw + 0.02f, side > 0 ? hw - 0.02f : -hw + 3.22f, z1 - 3.22f, z1 - 0.02f, m.Far ? body.High : body.Deck, body.High + 1.75f, high with { Bands = false }, cover, oak, card.High != C.White, 0.13f);
            else IberianOnTerrace(m, -hw + 0.4f, hw - 0.4f, 0.4f, z1 - 0.5f, body.Deck, -side, extra, oak, dye);
        }
        if (!turret) IberianSign(m, front.Plane(ground), side * (porch ? 0.2f - 0.6f : 0.35f), ground - 0.05f, trade, dye);
        IberianAge(m, front, body, body, extra | 1, 2 * hw, -side, ground, paint, false);
        m.Mesh.Footprint = new(4.2f, 4.2f);
        return m.Mesh;
    }
}
