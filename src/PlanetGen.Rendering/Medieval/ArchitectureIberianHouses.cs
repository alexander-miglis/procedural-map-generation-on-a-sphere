// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where Iberians live: white houses with coloured feet, houses round a court, farms with a tower.
public static partial class Architecture
{
    /// <summary>What the walls of a house are made of, and how its doors and windows are framed.</summary>
    /// <param name="Skirt">Colour of the band along the foot; 0 for none.</param>
    /// <param name="Bands">Field stone between courses of brick, the way of the Mudejar masons.</param>
    private readonly record struct IberianSkin(KitMaterial Wall, uint Tint, uint Skirt, KitMaterial Dress, uint Frame, bool Bands)
    {
        /// <param name="style">0 whitewash, 1 rubble and brick, 2 coloured limewash, 3 golden blocks.</param>
        public static IberianSkin Of(int style, Rng rng)
        {
            uint lime = IberianLime(rng), skirt = IberianSkirt(rng), gold = IberianGold(rng);
            bool coloured = Chance(rng, 0.6f);
            uint wash = Choose(rng, [Rgb(1, 0.80f, 0.50f), Rgb(1, 0.72f, 0.55f), Rgb(1, 0.86f, 0.62f), Rgb(0.94f, 0.62f, 0.48f)]);
            return style switch
            {
                0 => new(KitMaterial.Plaster, lime, skirt, coloured ? KitMaterial.Plaster : KitMaterial.Ashlar, coloured ? skirt : Mix(gold, White, 0.5f), false),
                1 => new(KitMaterial.Rubble, Mix(gold, White, 0.3f), 0, KitMaterial.Brick, Rgb(1, 0.92f, 0.84f), true),
                2 => new(KitMaterial.Plaster, wash, coloured ? lime : Times(wash, 0.6f), KitMaterial.Plaster, lime, false),
                _ => new(KitMaterial.Ashlar, gold, 0, KitMaterial.Ashlar, Mix(gold, White, 0.55f), false)
            };
        }

        public Opening Glass(float x, float y, float w, float h, Head head = Head.Flat) => new(x, y, w, h, head) { FrameMaterial = Dress, FrameTint = Frame, Frame = 0.13f, Depth = 0.22f, Uprights = 1, Levels = h > 1.6f ? 2 : 1 };

        /// <summary>A window towards the street. It stays, as a dark patch, on the far model: a street of blank walls reads as a row of boxes. Where a gallery or a porch already breaks the wall it need not be kept.</summary>
        public Opening Street(float x, float y, float w, float h, bool kept = true) => Glass(x, y, w, h) with { Landmark = kept };

        public Opening Door(float x, float w, float h, Head head, uint leaf) => new(x, 0, w, h, head, Fill.Door) { FrameMaterial = Dress, FrameTint = Frame, Frame = 0.22f, Depth = 0.26f, Tint = leaf };
    }

    /// <summary>The painted foot of a wall, or its courses of brick, leaving out the door.</summary>
    /// <param name="floors">Heights at which a course of brick runs through.</param>
    /// <param name="closed">Give it ends, where no band on the next wall meets it.</param>
    private static void IberianSkirting(Mason m, in Facade f, float half, float h, in IberianSkin skin, ReadOnlySpan<float> floors, float door = 0, float gap = 0, bool closed = false)
    {
        if (m.Far) return;
        const float proud = 0.008f;
        Facade g = f;
        void Strip(KitMaterial material, uint tint, float y0, float y1, bool split)
        {
            float edge = half + proud;
            if (closed)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * edge, z0 = s < 0 ? 0 : proud, z1 = proud - z0;
                    m.Quad(material, tint, g.At(x, y0, z0), g.At(x, y0, z1), g.At(x, y1, z1), g.At(x, y1, z0));
                }
            if (!split || gap <= 0) m.Quad(material, tint, g.At(-edge, y0, proud), g.At(edge, y0, proud), g.At(edge, y1, proud), g.At(-edge, y1, proud));
            else
            {
                m.Quad(material, tint, g.At(-edge, y0, proud), g.At(door - gap, y0, proud), g.At(door - gap, y1, proud), g.At(-edge, y1, proud));
                m.Quad(material, tint, g.At(door + gap, y0, proud), g.At(edge, y0, proud), g.At(edge, y1, proud), g.At(door + gap, y1, proud));
            }
        }
        if (skin.Skirt != 0) Strip(skin.Wall, skin.Skirt, 0, h, true);
        if (!skin.Bands) return;
        Strip(KitMaterial.Brick, skin.Frame, 0.55f, 0.80f, true);
        foreach (float y in floors) Strip(KitMaterial.Brick, skin.Frame, y, y + 0.27f, false);
    }

    /// <summary>The painted or dressed frames of windows and doors at the middle distance, where the toolbox leaves them out: here half the colour of a street is in them.</summary>
    private static void IberianSurrounds(Mason m, in Facade f, List<Opening> openings)
    {
        if (!m.Middle) return;
        foreach (Opening o in openings)
        {
            if (o.Frame <= 0 || o.Fill == Fill.Open) continue;
            float below = o.Y < 0.05f ? 0 : o.Frame;
            Vector2[] rim = (o with { Y = o.Y - below, W = o.W + 2 * o.Frame, H = o.H + o.Frame + below }).Outline(2);
            var patch = new Vector3[rim.Length];
            for (int i = 0; i < rim.Length; i++) patch[i] = f.At(rim[i], 0.014f);
            m.Poly(o.FrameMaterial, o.FrameTint, patch);
        }
    }

    /// <summary>A white chimney under a little roof of two tiles.</summary>
    private static void IberianFlue(Mason m, float x, float z, float foot, float top, uint lime, uint clay)
    {
        m.Anchor("chimney", new(x, top + 0.25f, z), Vector3.UnitY);
        if (m.Far)
        {
            m.Block(KitMaterial.Plaster, lime, x, foot, z, 0.66f, top - foot, 0.56f);
            return;
        }
        m.Block(KitMaterial.Plaster, lime, x, foot, z, 0.62f, top - 0.42f - foot, 0.50f, Sides.Bottom);
        if (m.Near) m.Block(KitMaterial.Plaster, IberianDark, x, top - 0.42f, z, 0.44f, 0.2f, 0.34f, Sides.Bottom | Sides.Top);
        if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Plaster, lime, x + s * 0.27f, top - 0.42f, z, 0.08f, 0.2f, 0.50f, Sides.Bottom | Sides.Top);
        m.Taper(KitMaterial.RoofTile, clay, x, top - 0.22f, z, 0.76f, 0.70f, 0.76f, 0.04f, 0.32f, true, true);
    }

    /// <summary>The inside of a breastwork round a flat roof, and the tiled floor between. The outside belongs to the walls.</summary>
    private static void IberianDeck(Mason m, float x0, float x1, float z0, float z1, float floor, float top, float thick, KitMaterial wall, uint tint, uint cap)
    {
        if (m.Far)
        {
            // From afar the breastwork is a step in the outline and no more.
            m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(x0, top, z1), new(x1, top, z1), new(x1, top, z0), new(x0, top, z0));
            return;
        }
        Vector4 o = new(x0, z0, x1, z1), i = o + new Vector4(1, 1, -1, -1) * thick;
        static Vector3 At(Vector4 r, int k, float y) => (k & 3) switch { 0 => new(r.X, y, r.W), 1 => new(r.Z, y, r.W), 2 => new(r.Z, y, r.Y), _ => new(r.X, y, r.Y) };
        for (int k = 0; k < 4; k++)
        {
            m.Quad(wall, cap, At(o, k, top), At(o, k + 1, top), At(i, k + 1, top), At(i, k, top));
            m.Quad(wall, Times(tint, 0.94f), At(i, k + 1, floor), At(i, k, floor), At(i, k, top), At(i, k + 1, top));
        }
        m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), At(i, 0, floor), At(i, 1, floor), At(i, 2, floor), At(i, 3, floor));
    }

    /// <summary>
    /// The open gallery under the eaves where fruit and washing dry: arches or posts on a breastwork,
    /// and the room behind them. The wall below has to reach to the top of the breastwork.
    /// </summary>
    /// <param name="y">Its floor.</param>
    private static void IberianSolana(Mason m, in Facade f, float half, float y, float h, float deep, int bays, bool arches, KitMaterial wall, uint tint, uint oak, in IberianOrder o)
    {
        const float rail = 0.85f, thick = 0.3f;
        if (m.Far) bays = 1;
        m.Anchor("window", f.At(0, y + (rail + h) / 2, 0.02f), f.Out);
        float foot = y + rail, top = y + h, cheek = arches ? 0.36f : 0.02f;
        if (arches || m.Far)
            IberianArcade(m, f, -half + cheek, half - cheek, foot, foot + (h - rail) * 0.42f, top, bays, thick, o with { Wall = wall, Tint = tint, Band = 0, Shaft = 0.085f, Plain = true, Steps = (1, 2) }, cheek);
        if (m.Far) return;
        Facade rear = new(f.At(0, 0, -deep), f.Right);
        uint dim = Times(tint, 0.88f);
        m.Quad(wall, dim, rear.At(-half, y), rear.At(half, y), rear.At(half, top), rear.At(-half, top));
        m.Quad(KitMaterial.Planks, Times(oak, 0.9f), f.At(-half, top - 0.02f, -deep), f.At(half, top - 0.02f, -deep), f.At(half, top - 0.02f), f.At(-half, top - 0.02f), f.Right);
        m.Quad(KitMaterial.Brick, White, f.At(-half, y + 0.02f), f.At(half, y + 0.02f), f.At(half, y + 0.02f, -deep), f.At(-half, y + 0.02f, -deep));
        m.Quad(wall, dim, f.At(-half + 0.002f, y), f.At(-half + 0.002f, y, -deep), f.At(-half + 0.002f, top, -deep), f.At(-half + 0.002f, top));
        m.Quad(wall, dim, f.At(half - 0.002f, y, -deep), f.At(half - 0.002f, y), f.At(half - 0.002f, top), f.At(half - 0.002f, top, -deep));
        m.Quad(wall, dim, f.At(half, y, -thick), f.At(-half, y, -thick), f.At(-half, foot, -thick), f.At(half, foot, -thick));
        m.Slab(f, arches ? KitMaterial.Ashlar : KitMaterial.Timber, arches ? o.Marble : oak, -half + 0.01f, half - 0.01f, foot - 0.10f, foot + 0.02f, 0.06f, default, -thick - 0.02f);
        for (int i = 0; i < (m.Near ? bays / 2 + 1 : 1); i++)
        {
            float x = half * 1.5f * ((i + 0.5f) / (bays / 2 + 1) - 0.5f);
            m.Quad(KitMaterial.Planks, Times(oak, 0.8f), rear.At(x - 0.45f, y + 0.03f, 0.03f), rear.At(x + 0.45f, y + 0.03f, 0.03f), rear.At(x + 0.45f, y + Math.Min(1.95f, h - 0.15f), 0.03f), rear.At(x - 0.45f, y + Math.Min(1.95f, h - 0.15f), 0.03f));
        }
        if (arches) return;
        for (int i = 0; i <= bays; i++)
        {
            float x = -half + 0.12f + (2 * half - 0.24f) * i / bays;
            m.Beam(KitMaterial.Timber, oak, f.At(x, foot, -0.12f), f.At(x, top - 0.2f, -0.12f), 0.16f, 0.16f, false);
            if (!m.Near) continue;
            // A bolster on the post shortens what the beam has to span.
            m.Beam(KitMaterial.Timber, oak, f.At(Math.Max(x - 0.38f, -half + 0.012f), top - 0.27f, -0.12f), f.At(Math.Min(x + 0.38f, half - 0.012f), top - 0.27f, -0.12f), 0.17f, 0.14f);
        }
        m.Beam(KitMaterial.Timber, oak, f.At(-half + 0.012f, top - 0.11f, -0.12f), f.At(half - 0.012f, top - 0.11f, -0.12f), 0.2f, 0.18f);
    }

    /// <summary>A walled yard behind a house, with something in it.</summary>
    private static void IberianYard(Mason m, float hw, float z0, float z1, float h, in IberianSkin skin, uint clay, int kind)
    {
        const float t = 0.3f;
        KitMaterial wall = skin.Wall;
        uint tint = skin.Tint, dim = Times(tint, 0.92f);
        float deep = z1 - z0;
        foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            float half = s == 2 ? hw : deep / 2, a = s == 2 ? half - t : s == 1 ? half - t : half, b = s == 2 ? half - t : s == 1 ? half : half - t;
            m.Quad(wall, tint, f.At(-half, 0), f.At(half, 0), f.At(half, h), f.At(-half, h));
            // The inside, seen from the other side: b and a are where it begins and ends.
            m.Quad(wall, dim, f.At(a, 0, -t), f.At(-b, 0, -t), f.At(-b, h, -t), f.At(a, h, -t));
            m.Quad(KitMaterial.RoofTile, clay, f.At(-half, h), f.At(half, h), f.At(a, h, -t), f.At(-b, h, -t), f.Out);
        }
        m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(-hw + t, 0.04f, z1), new(hw - t, 0.04f, z1), new(hw - t, 0.04f, z0 + t), new(-hw + t, 0.04f, z0 + t));
        if (m.Far) return;
        float zc = (z0 + z1) / 2;
        if (kind == 0) IberianTree(m, hw * 0.35f, zc, 0.03f, 3.0f);
        else if (kind == 1)
        {
            m.Lathe(KitMaterial.Rubble, White, -hw * 0.35f, zc, m.Pick(8, 6, 4), [new(0.6f, 0.04f), new(0.6f, 0.85f), new(0.42f, 0.85f), new(0.42f, 0.5f), new(0.04f, 0.5f)]);
            if (m.Near) m.Beam(KitMaterial.Iron, IberianDark, new(-hw * 0.35f - 0.55f, 0.85f, zc), new(-hw * 0.35f, 1.9f, zc), 0.05f, 0.05f);
            if (m.Near) m.Beam(KitMaterial.Iron, IberianDark, new(-hw * 0.35f + 0.55f, 0.85f, zc), new(-hw * 0.35f, 1.9f, zc), 0.05f, 0.05f);
        }
        else IberianArbour(m, -hw + t, hw - t, z1 - 2.0f, z1, 2.25f, Rgb(0.8f, 0.68f, 0.56f), false);
    }

    /// <summary>A vine over poles, the shade of every southern door.</summary>
    /// <param name="posts">Whether its outer edge needs posts of its own.</param>
    private static void IberianArbour(Mason m, float x0, float x1, float z0, float z1, float y, uint oak, bool posts)
    {
        if (m.Far) return;
        uint green = Times(Rgb(0.42f, 0.60f, 0.22f), (float)m.Trim.Range(0.9, 1.1));
        int bays = Math.Max(1, (int)MathF.Round((x1 - x0) / 1.7f));
        if (posts)
            for (int i = 0; i <= bays; i++)
                m.Block(KitMaterial.Timber, oak, x0 + 0.1f + (x1 - x0 - 0.2f) * i / bays, 0, z1 - 0.1f, 0.11f, y, 0.11f, Sides.Bottom | Sides.Top);
        if (m.Near)
        {
            for (int i = 0; i <= bays * 2; i++)
            {
                float x = x0 + 0.1f + (x1 - x0 - 0.2f) * i / (bays * 2);
                m.Beam(KitMaterial.Timber, oak, new(x, y + 0.05f, z0), new(x, y + 0.05f, z1 + (posts ? 0.15f : 0)), 0.07f, 0.09f);
            }
            if (posts) m.Beam(KitMaterial.Timber, oak, new(x0, y - 0.05f, z1 - 0.1f), new(x1, y - 0.05f, z1 - 0.1f), 0.1f, 0.1f);
            // Leaves in patches of different height, with the sun between them.
            for (int i = 0; i < bays * 3; i++)
            {
                float x = x0 + (x1 - x0) * (i + 0.5f) / (bays * 3), z = (z0 + z1) / 2 + (float)m.Trim.Range(-0.2, 0.2), w = (x1 - x0) / (bays * 3) * 0.92f, d = (z1 - z0) * (float)m.Trim.Range(0.55, 0.8);
                m.Taper(KitMaterial.Thatch, Times(green, (float)m.Trim.Range(0.8, 1)), x, y + 0.08f, z, w, d, w * 0.6f, d * 0.7f, (float)m.Trim.Range(0.16, 0.3), true, true);
            }
        }
        else m.Taper(KitMaterial.Thatch, green, (x0 + x1) / 2, y, (z0 + z1) / 2, x1 - x0, (z1 - z0) * 0.8f, (x1 - x0) * 0.9f, (z1 - z0) * 0.6f, 0.25f, true, true);
    }

    // ---- In town ----------------------------------------------------------------------------------

    /// <summary>
    /// A town house: white, ochre or in bands of stone and brick, two or three low floors under a flat
    /// pitched roof whose eaves run along the street. Behind barred windows below it opens in balconies
    /// above; some have a gallery under the eaves, some a terrace instead of a roof, some a yard.
    /// </summary>
    /// <param name="row">Its side walls are blank, stand at exactly half the width, and nothing reaches past them.</param>
    private static KitMesh IberianHouse(string name, int seed, int lod, float w, float d, bool row)
    {
        var rng = new Rng(seed);
        var m = new Mason(name, seed, lod);
        // Dealt out rather than drawn, so that any dozen houses in a row have some of everything.
        int turn = (seed & 0x7fffffff) % 12, style = "001020300210"[turn] - '0', crest = "012001020010"[(turn * 5 + 3) % 12] - '0';
        IberianSkin skin = IberianSkin.Of(style, rng);
        uint clay = IberianClay(rng), oak = Oak(rng), paint = Choose(rng, [Rgb(0.36f, 0.52f, 0.66f), Rgb(0.42f, 0.56f, 0.40f), Rgb(0.62f, 0.34f, 0.26f), Rgb(0.80f, 0.62f, 0.44f), Rgb(0.70f, 0.52f, 0.38f)]);
        bool terrace = crest == 2, loft = crest == 1, yard = Chance(rng, 0.42f), arches = Chance(rng, 0.5f), iron = Chance(rng, 0.6f);
        int floors = Chance(rng, loft ? 0.2f : 0.5f) ? 3 : 2, hang = rng.NextInt(4), kind = rng.NextInt(3), gate = rng.NextInt(3);
        float ground = Draw(rng, 3.0f, 3.5f), upper = Draw(rng, 2.65f, 2.95f), side = Chance(rng, 0.5f) ? 1 : -1, slope = Draw(rng, 0.32f, 0.40f);

        float hw = row ? w / 2 : w / 2 - 0.1f, z1 = d / 2 - 0.35f, z0 = -d / 2 + 0.25f, zb = yard ? z0 + 3.2f : z0, deep = z1 - zb, zc = (z0 + z1) / 2 + (zb - z0) / 2;
        float attic = ground + upper * (floors - 1), top = terrace ? attic + 1.2f : attic + (loft ? 2.15f : 0.35f), rise = deep / 2 * slope;
        var arch = new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, skin.Frame, skin.Frame);
        var bands = new List<float>();
        for (int k = 1; k < floors; k++) { bands.Add(ground + upper * (k - 1) - 0.30f); if (k > 1 || hang == 3) bands.Add(ground + upper * (k - 1) + 0.55f); }
        bands.Add(attic - 0.28f);

        // Nothing goes round the corner where the neighbour's wall begins.
        float reach = row ? 0.008f : 0;

        // ---- Towards the street.
        Facade front = Facade.Around(0, -hw, hw, zb, z1);
        float dx = side * (hw - 1.2f), wx = -side * hw * 0.42f;
        var portal = new IberianPortal(dx, 0, 1.2f, 2.35f, Fill.Door, arch with { Head = IberianHead.Horseshoe, A = White, B = Rgb(0.78f, 0.38f, 0.28f), Band = 0.24f }) { Margin = 0.14f, Alfiz = 0.12f, Frame = skin.Frame, FieldTint = Rgb(1, 0.93f, 0.80f), Leaf = paint };
        bool moorish = gate == 0 && style != 3;
        var cut = new List<Opening>();
        Opening door = skin.Door(dx, 1.2f, 2.3f, gate == 1 ? Head.Flat : Head.Round, paint) with { FrameMaterial = style == 1 ? KitMaterial.Brick : KitMaterial.Ashlar, FrameTint = style == 1 ? skin.Frame : Rgb(1, 0.92f, 0.76f), Frame = 0.3f };
        if (moorish) { if (m.Near) cut.Add(portal.Hole); } else cut.Add(door);
        // The far model has triangles for only so many of them beside a tiled gate or a breastwork.
        bool kept = !loft && !(moorish && terrace);
        Opening bars = skin.Street(wx, 1.15f, 1.0f, 1.25f, kept && !moorish && !(terrace && floors > 2));
        cut.Add(bars);
        for (int k = 1; k < floors; k++)
        {
            float y = ground + upper * (k - 1);
            foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                cut.Add(k == 1 && (hang < 2 || (hang == 2 && b == side)) ? skin.Street(b * hw * 0.48f, y + 0.04f, 0.95f, 2.05f, kept) : skin.Street(b * hw * 0.48f, y + 0.95f, 0.8f, 1.1f, kept && !(moorish && k > 1)) with { Sill = true });
        }
        m.Wall(front, 2 * hw, loft ? attic + 0.85f : top, cut, skin.Wall, skin.Tint, !loft && !terrace);
        IberianSurrounds(m, front, cut);
        if (moorish) IberianGate(m, front, portal);
        IberianGrille(m, front, bars.X, bars.Y - 0.05f, bars.W + 0.12f, bars.H + 0.1f);
        IberianSkirting(m, front, hw - reach, 0.85f, skin, bands.ToArray(), dx, moorish ? portal.Half : 0.92f, row);
        uint rail = iron ? Rgb(0.62f, 0.58f, 0.56f) : oak;
        if (hang == 0) IberianBalcony(m, front, -hw + 0.35f, hw - 0.35f, ground + 0.02f, 0.75f, iron ? skin.Frame : oak, rail, iron);
        else if (hang < 3) foreach (int b in (ReadOnlySpan<int>)[-1, 1]) if (hang == 1 || b == side) IberianBalcony(m, front, b * hw * 0.48f - 0.78f, b * hw * 0.48f + 0.78f, ground + 0.02f, 0.62f, iron ? skin.Frame : oak, rail, iron);
        if (loft) IberianSolana(m, front, hw, attic, top - attic, 1.7f, arches ? 5 : 3, arches, skin.Wall, skin.Tint, oak, arch);

        // ---- The other sides.
        foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, zb, z1);
            float wide = s == 2 ? 2 * hw : deep;
            var holes = new List<Opening>();
            for (int k = 0; k < floors; k++)
            {
                float y = k == 0 ? 0 : ground + upper * (k - 1);
                if (s == 2)
                {
                    if (k == 0) holes.Add(skin.Door(-side * hw * 0.45f, 1.0f, 2.05f, Head.Flat, paint) with { Frame = 0.14f });
                    else holes.Add(skin.Glass(-hw * 0.45f, y + 0.95f, 0.75f, 1.0f));
                    holes.Add(skin.Glass(k == 0 ? side * hw * 0.45f : hw * 0.45f, y + 1.0f, 0.75f, 1.0f));
                }
                else if (!row) holes.Add(skin.Glass(deep * (k % 2 == 0 ? 0.2f : -0.16f), y + 1.05f, 0.65f, 0.95f));
            }
            if (s == 2 || terrace || m.Far) m.Wall(f, wide, top, holes, skin.Wall, skin.Tint, s == 2 && !terrace);
            else m.Gable(f, wide, top, rise, holes, skin.Wall, skin.Tint);
            IberianSurrounds(m, f, holes);
            if (!row || s == 2) IberianSkirting(m, f, wide / 2 - reach, 0.85f, skin, bands.ToArray(), s == 2 ? -side * hw * 0.45f : 0, s == 2 ? 0.66f : 0, row && !yard);
            if (style == 3 && !row) IberianQuoins(m, f, s, wide / 2, loft ? attic + 0.7f : top - 0.1f, skin.Frame, s == 1 ? 0 : 99, s == 3 ? 0 : 99);
        }
        if (style == 3 && !row) IberianQuoins(m, front, 0, hw, loft ? attic + 0.7f : top - 0.1f, skin.Frame, 0, 0);

        // ---- What keeps the rain off, or lets the evening in.
        uint lime = skin.Wall == KitMaterial.Plaster ? skin.Tint : Rgb(1, 0.96f, 0.88f);
        if (terrace)
        {
            float floor = attic + 0.25f;
            IberianDeck(m, -hw, hw, zb, z1, floor, top, 0.26f, skin.Wall, skin.Tint, skin.Skirt != 0 && style == 0 ? skin.Tint : skin.Frame);
            // The head of the stair, with a door to the terrace.
            float a = -side * hw + side * 0.26f, b = a + side * 2.0f, zs = zb + 0.26f + 2.5f;
            float x0 = Math.Min(a, b), x1 = Math.Max(a, b);
            if (m.Far) m.Box(skin.Wall, skin.Tint, new(x0, top, zb + 0.27f), new(x1, floor + 2.4f, zs));
            else
            {
                float mid = (x0 + x1) / 2;
                m.Box(skin.Wall, skin.Tint, new(x0, floor, zb + 0.27f), new(x1, floor + 2.0f, zs), Sides.Bottom | Sides.Top);
                IberianLean(m, new Facade(new(mid, floor + 2.0f, zb + 0.27f), Vector3.UnitX), x0 - mid, x1 - mid, 0.7f, -0.05f, zs - zb + 0.05f, clay, 0.42f);
                // No wall closes the upper ends of these tiles.
                if (m.Near) m.Beam(KitMaterial.RoofTile, Times(clay, 0.85f), new(x0 - 0.01f, floor + 2.85f, zb + 0.3f), new(x1 + 0.01f, floor + 2.85f, zb + 0.3f), 0.2f, 0.2f);
                m.Quad(skin.Wall, skin.Tint, new(x1, floor + 2.0f, zb + 0.27f), new(x0, floor + 2.0f, zb + 0.27f), new(x0, floor + 2.7f, zb + 0.27f), new(x1, floor + 2.7f, zb + 0.27f));
                foreach (int e in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = e < 0 ? x0 : x1;
                    Vector3[] wedge = [new(x, floor + 2.0f, zs), new(x, floor + 2.0f, zb + 0.27f), new(x, floor + 2.705f, zb + 0.27f)];
                    if (e < 0) Array.Reverse(wedge);
                    m.Poly(skin.Wall, skin.Tint, wedge);
                }
            }
            if (!m.Far)
            {
                float mx = (x0 + x1) / 2;
                m.Quad(KitMaterial.Planks, paint, new(mx - 0.42f, floor + 0.02f, zs + 0.02f), new(mx + 0.42f, floor + 0.02f, zs + 0.02f), new(mx + 0.42f, floor + 1.8f, zs + 0.02f), new(mx - 0.42f, floor + 1.8f, zs + 0.02f));
            }
            if (m.Near)
            {
                // Washing, and an awning against the noon sun.
                float lx = side * (hw - 0.6f), l0 = zb + 0.8f, l1 = z1 - 0.8f;
                uint dye = Dye(rng);
                for (int i = 0; i < 3; i++)
                {
                    float z = l0 + (l1 - l0) * (i + 0.5f) / 3;
                    m.Both(KitMaterial.Cloth, i == 1 ? dye : Rgb(1, 0.98f, 0.94f), new(lx, floor + 0.75f, z + 0.5f), new(lx, floor + 0.75f, z - 0.5f), new(lx, floor + 1.7f, z - 0.55f), new(lx, floor + 1.7f, z + 0.55f));
                }
                m.Beam(KitMaterial.Rope, White, new(lx, floor + 1.72f, l0), new(lx, floor + 1.72f, l1), 0.03f, 0.03f);
                foreach (float z in (ReadOnlySpan<float>)[l0, l1]) m.Block(KitMaterial.Timber, oak, lx, floor, z, 0.08f, 1.8f, 0.08f);
            }
            IberianFlue(m, side * (hw - 0.6f), zb + 0.55f, m.Far ? top : floor, top + 1.0f, lime, clay);
        }
        else
        {
            using (m.At(0, 0, zc, QuarterTurn))
                IberianSaddle(m, new RoofPlan(deep, -hw, hw, top, rise) { Tint = clay, Eave = 0.34f, VergeFront = row ? 0.006f : 0.10f, VergeBack = row ? 0.006f : 0.10f, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.44f);
            IberianRafters(m, front, -hw, hw, top + 0.0f, 0.34f, oak, 0.62f);
            IberianFlue(m, -side * (hw - 0.75f), zc - deep * 0.14f, top + rise * 0.4f, top + rise + 0.95f, lime, clay);
        }
        if (yard) IberianYard(m, hw, z0, zb, 2.5f, skin, clay, kind);
        m.Mesh.Footprint = new(row ? hw : hw + 0.1f, d / 2);
        return m.Mesh;
    }

    /// <summary>
    /// A house of the hot dry country: white cubes of different height stepped against each other, flat
    /// roofs to sleep on reached by a stair outside, small windows, a vine before the door.
    /// </summary>
    private static KitMesh IberianPlasterHouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian plaster house", seed, lod);
        IberianSkin skin = IberianSkin.Of(Chance(rng, 0.7f) ? 0 : 2, rng);
        uint clay = IberianClay(rng), oak = Oak(rng), paint = Choose(rng, [Rgb(0.32f, 0.50f, 0.70f), Rgb(0.42f, 0.56f, 0.40f), Rgb(0.62f, 0.34f, 0.26f), Rgb(0.72f, 0.54f, 0.40f)]);
        float side = Chance(rng, 0.5f) ? 1 : -1, tall = Draw(rng, 5.6f, 6.4f), low = Draw(rng, 3.0f, 3.4f), split = Draw(rng, 0.4f, 1.3f), step = Draw(rng, 1.4f, 2.2f);
        bool tiled = Chance(rng, 0.45f), vine = Chance(rng, 0.65f), third = Chance(rng, 0.5f);
        const float hw = 3.85f, z0 = -4.3f, z1 = 3.0f;
        // The tall part stands on the side away from `side`.
        float ax0 = side > 0 ? -hw : -split, ax1 = side > 0 ? split : hw, bx0 = side > 0 ? split : -hw, bx1 = side > 0 ? hw : -split, zb = z1 - step;

        // ---- The tall part.
        float aw = ax1 - ax0, ax = (ax0 + ax1) / 2, wallTop = tiled ? tall : tall + 0.7f, deep = z1 - z0, rise = aw / 2 * 0.36f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, ax0, ax1, z0, z1);
            float wide = s % 2 == 0 ? aw : deep;
            bool party = s == (side > 0 ? 1 : 3);
            var holes = new List<Opening>();
            if (s == 0)
            {
                holes.Add(skin.Door(-side * aw * 0.18f, 1.15f, 2.2f, Head.Round, paint));
                holes.Add(skin.Street(side * aw * 0.30f, 1.3f, 0.6f, 0.8f));
                holes.Add(skin.Street(-side * aw * 0.18f, 3.9f, 0.7f, 1.05f));
                holes.Add(skin.Street(side * aw * 0.28f, 3.9f, 0.7f, 1.05f));
            }
            else if (!party) { holes.Add(skin.Glass(wide * 0.2f, 1.35f, 0.6f, 0.8f)); holes.Add(skin.Glass(-wide * 0.18f, 4.0f, 0.65f, 0.9f)); }
            else holes.Add(skin.Door(side * ((z0 + z1) / 2 - (z0 + zb) / 2), 0.95f, 1.9f, Head.Flat, paint) with { Y = low + 0.06f, Frame = 0.12f });
            if (tiled && s % 2 == 0 && !m.Far) m.Gable(f, wide, wallTop, rise, holes, skin.Wall, skin.Tint);
            else m.Wall(f, wide, wallTop, holes, skin.Wall, skin.Tint, tiled && s % 2 == 1);
            IberianSurrounds(m, f, holes);
            if (!party) IberianSkirting(m, f, wide / 2, 0.8f, skin, default, s == 0 ? -side * aw * 0.18f : 0, s == 0 ? 0.82f : 0);
        }
        uint cap = skin.Tint;
        if (tiled)
            using (m.At(ax, 0, 0))
                IberianSaddle(m, new RoofPlan(aw, z0, z1, wallTop, rise) { Tint = clay, Eave = 0.22f, VergeFront = 0.12f, VergeBack = 0.12f, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.44f);
        else
        {
            IberianDeck(m, ax0, ax1, z0, z1, tall, wallTop, 0.26f, skin.Wall, skin.Tint, cap);
            if (m.Near)
                // Spouts throw the rare rain clear of the wall.
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.RoofTile, clay, new(ax + k * aw * 0.3f, tall + 0.08f, z1 - 0.05f), new(ax + k * aw * 0.3f, tall + 0.02f, z1 + 0.4f), 0.13f, 0.10f);
        }
        IberianFlue(m, side > 0 ? ax0 + 0.7f : ax1 - 0.7f, z0 + 1.0f, tiled ? tall + 0.1f : tall, wallTop + (tiled ? rise + 0.3f : 0.75f), skin.Tint, clay);

        // ---- The low part, whose roof is a terrace.
        float bw = bx1 - bx0, bd = zb - z0, bTop = low + 0.75f;
        foreach (int s in (ReadOnlySpan<int>)[0, 1, 2, 3])
        {
            if (s == (side > 0 ? 3 : 1)) continue;
            Facade f = Facade.Around(s, bx0, bx1, z0, zb);
            float wide = s % 2 == 0 ? bw : bd;
            Opening o = s == 0 ? skin.Glass(side * bw * 0.24f, 0.9f, 0.6f, 0.9f) : skin.Glass(wide * 0.15f, 1.35f, 0.6f, 0.8f);
            m.Wall(f, wide, bTop, [o], skin.Wall, skin.Tint, false);
            // Flush with the corners, or it would reach into the band of the tall part. The stair hides the front.
            if (s != 0) IberianSkirting(m, f, wide / 2 - 0.008f, 0.8f, skin, default);
        }
        IberianDeck(m, bx0, bx1, z0, zb, low, bTop, 0.24f, skin.Wall, skin.Tint, cap);

        // ---- The stair climbs along the front of the low part towards the tall one.
        int steps = m.Pick(13, 5, 1);
        float from = side * (hw - 0.15f), to = side > 0 ? split : -split, run = MathF.Abs(from - to), zs = zb + 0.95f;
        for (int i = 0; i < steps; i++)
        {
            float a = from + (to - from) * i / steps, b = from + (to - from) * (i + 1) / steps, y = m.Far ? low * 0.5f : low * (i + 1f) / steps;
            m.Box(skin.Wall, skin.Tint, new(Math.Min(a, b), 0, zb), new(Math.Max(a, b), y, zs), Sides.Bottom | Sides.Back | (side > 0 ? Sides.Left : Sides.Right));
        }
        if (third && !m.Far)
        {
            // Jars and a mat on the terrace.
            for (int i = 0; i < 3; i++) m.Lathe(KitMaterial.RoofTile, Rgb(1, 0.86f, 0.66f), bx0 + 0.6f + i * 0.62f, z0 + 0.65f, m.Pick(7, 4, 4), [new(0.12f, low), new(0.25f, low + 0.3f), new(0.12f, low + 0.62f), new(0.03f, low + 0.62f)]);
            if (m.Near) m.Quad(KitMaterial.Straw, Rgb(0.95f, 0.85f, 0.65f), new(bx0 + 0.5f, low + 0.02f, zb - 0.6f), new(bx1 - 0.6f, low + 0.02f, zb - 0.6f), new(bx1 - 0.6f, low + 0.02f, zb - 1.8f), new(bx0 + 0.5f, low + 0.02f, zb - 1.8f));
        }
        if (vine) IberianArbour(m, ax0 + 0.1f, ax1 - 0.1f, z1, 4.4f, 2.7f, oak, true);
        m.Mesh.Footprint = new(4, 4.5f);
        return m.Mesh;
    }

    /// <summary>
    /// The house of a rich family turned inwards: a closed front with one grand doorway, barred windows
    /// and an open gallery on top, and behind it a court with columns.
    /// </summary>
    private static KitMesh IberianMerchantHouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian merchant house", seed, lod);
        int style = "30312"[(seed & 0x7fffffff) % 5] - '0';
        IberianSkin skin = IberianSkin.Of(style, rng);
        uint gold = style == 3 ? skin.Tint : IberianGold(rng), dressed = Mix(gold, White, 0.5f), clay = IberianClay(rng), oak = Oak(rng), dye = Dye(rng);
        bool arches = Chance(rng, 0.65f), points = style == 3 && Chance(rng, 0.5f), wide3 = Chance(rng, 0.5f);
        float ground = Draw(rng, 3.8f, 4.2f), upper = Draw(rng, 3.2f, 3.6f), dx = (rng.NextInt(3) - 1) * 0.9f;
        int bays = 5 + rng.NextInt(3), plant = rng.NextInt(3);
        const float hw = 4.35f, z0 = -6.2f, z1 = 6.1f, cx = 1.75f, cz0 = -3.4f, cz1 = 1.3f;
        float attic = ground + upper, top = attic + 2.2f;
        var arch = new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, dressed, dressed) { Ring = KitMaterial.Ashlar };
        float[] bands = [ground - 0.32f, attic - 0.30f];

        // ---- The front.
        Facade front = Facade.Around(0, -hw, hw, z0, z1);
        var portal = new IberianPortal(dx, 0, 1.9f, 3.0f, Fill.Door, arch with { Band = 0.62f, B = Mix(gold, dressed, 0.3f), Steps = (1, 5) }) { Margin = 0.1f, Alfiz = 0, Depth = 0.5f, Field = KitMaterial.Ashlar, FieldTint = gold, Leaf = Mix(oak, White, 0.2f) };
        var cut = new List<Opening>();
        if (m.Near) cut.Add(portal.Hole);
        var bars = new List<Opening>();
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) bars.Add(skin.Street((s * hw + dx + s * portal.Half) / 2, 1.5f, 0.95f, 1.3f));
        cut.AddRange(bars);
        int lights = wide3 ? 3 : 2;
        for (int i = 0; i < lights; i++) cut.Add(skin.Street(lights == 3 ? (i - 1) * 2.75f : (i * 2 - 1) * 2.3f, ground + 0.05f, 1.05f, 2.2f) with { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.2f });
        m.Wall(front, 2 * hw, attic + 0.85f, cut, skin.Wall, skin.Tint, false);
        IberianSurrounds(m, front, cut);
        IberianGate(m, front, portal);
        foreach (Opening o in bars) IberianGrille(m, front, o.X, o.Y - 0.08f, o.W + 0.2f, o.H + 0.16f, 0.22f);
        IberianSkirting(m, front, hw, 0.95f, skin, bands, dx, portal.Half);
        if (!m.Far)
        {
            foreach (float y in (ReadOnlySpan<float>)[ground - 0.02f, attic]) if (style != 1) m.Slab(front, KitMaterial.Ashlar, dressed, -hw, hw, y - 0.22f, y - 0.04f, 0.10f);
            if (lights == 2) IberianArms(m, front, dx, ground + upper * 0.52f, 1.15f, dressed, dye);
        }
        for (int i = 0; i < lights; i++)
        {
            float x = lights == 3 ? (i - 1) * 2.75f : (i * 2 - 1) * 2.3f;
            IberianBalcony(m, front, x - 0.85f, x + 0.85f, ground + 0.02f, 0.6f, dressed, Rgb(0.62f, 0.58f, 0.56f), true);
        }
        if (points && m.Near)
        {
            // Every block of the upper floor cut to a point, for show.
            const int across = 11, up = 4;
            for (int j = 0; j < up; j++)
                for (int i = 0; i < across; i++)
                {
                    float w = 2 * hw / across, x = -hw + w * (i + 0.5f), y = ground + 0.35f + (upper - 0.7f) * (j + 0.5f) / up;
                    if (cut.Any(o => o.Y > ground && MathF.Abs(o.X - x) < o.W / 2 + 0.2f + w * 0.42f && y < o.Top + 0.65f)) continue;
                    if (lights == 2 && MathF.Abs(x - dx) < 1.0f) continue;
                    float r = w * 0.40f, q = (upper - 0.7f) / up * 0.40f;
                    Vector3 tip = front.At(x, y, 0.17f), a = front.At(x - r, y - q, 0.002f), b = front.At(x + r, y - q, 0.002f), c = front.At(x + r, y + q, 0.002f), d = front.At(x - r, y + q, 0.002f);
                    m.Poly(KitMaterial.Ashlar, dressed, [a, b, tip]);
                    m.Poly(KitMaterial.Ashlar, dressed, [b, c, tip]);
                    m.Poly(KitMaterial.Ashlar, dressed, [c, d, tip]);
                    m.Poly(KitMaterial.Ashlar, dressed, [d, a, tip]);
                }
        }
        IberianSolana(m, front, hw, attic, top - attic, 1.8f, arches ? bays : 4, arches, skin.Wall, skin.Tint, oak, arch);

        // ---- Sides and back.
        foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            float wide = s == 2 ? 2 * hw : z1 - z0;
            var holes = new List<Opening>();
            int n = s == 2 ? 2 : 3;
            for (int i = 0; i < n; i++)
            {
                float x = wide * ((i + 0.5f) / n - 0.5f);
                if (s == 2 && i == 0) holes.Add(skin.Door(x, 1.2f, 2.3f, Head.Flat, oak));
                else if (i != 1) holes.Add(skin.Glass(x, 1.6f, 0.7f, 0.95f));
                holes.Add(skin.Glass(x, ground + 0.95f, 0.8f, 1.2f));
            }
            m.Wall(f, wide, top, holes, skin.Wall, skin.Tint);
            IberianSurrounds(m, f, holes);
            IberianSkirting(m, f, wide / 2, 0.95f, skin, bands, s == 2 ? -wide / 4 : 0, s == 2 ? 0.82f : 0);
            if (style == 3) IberianQuoins(m, f, s, wide / 2, attic, dressed, s == 1 ? 0 : 99, s == 3 ? 0 : 99);
        }
        if (style == 3) IberianQuoins(m, front, 0, hw, attic, dressed, 0, 0);

        // ---- The court.
        var court = new Vector4(-cx, cz0, cx, cz1);
        var lace = arch with { Wall = KitMaterial.Plaster, Tint = IberianLime(rng), A = Rgb(1, 0.95f, 0.84f), B = Rgb(0.80f, 0.42f, 0.30f), Ring = KitMaterial.Plaster, Band = 0.16f, Shaft = 0.10f, Steps = (1, 3), Painted = true };
        IberianGalleries(m, court, 0, 2.3f, ground, 1.0f, true, 1.75f, 0.28f, lace, oak, Mix(oak, White, 0.2f));
        for (int s = 0; s < 4; s++)
        {
            var (f, wide) = IberianInside(s, court, ground);
            m.Wall(f, wide, top - ground, [skin.Glass(0, 0.9f, 0.9f, 1.3f) with { FrameMaterial = KitMaterial.Plaster, FrameTint = lace.B }], KitMaterial.Plaster, lace.Tint);
            if (m.Near) m.Slab(f, KitMaterial.Ashlar, dressed, -wide / 2 + (s % 2) * 0.08f, wide / 2 - (s % 2) * 0.08f, -0.16f, 0.04f, 0.07f);
        }
        m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(-cx - 1, 0.04f, cz1 + 1), new(cx + 1, 0.04f, cz1 + 1), new(cx + 1, 0.04f, cz0 - 1), new(-cx - 1, 0.04f, cz0 - 1));
        float zc = (cz0 + cz1) / 2;
        if (plant == 0) IberianTree(m, 0, zc, 0.03f, 3.6f);
        else if (plant == 1) IberianPool(m, -0.6f, 0.6f, zc - 0.9f, zc + 0.9f, 0.04f);
        else if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, 0, zc, m.Pick(8, 6, 4), [new(0.75f, 0.04f), new(0.75f, 0.9f), new(0.5f, 0.9f), new(0.5f, 0.5f), new(0.04f, 0.5f)]);
        IberianRing(m, new(-hw, z0, hw, z1), court, top, 1.15f, 0.38f, clay, 0.5f);
        IberianRafters(m, front, -hw, hw, top, 0.36f, oak, 0.6f);
        IberianFlue(m, -hw + 1.1f, z0 + 1.6f, top + 0.3f, top + 2.0f, Rgb(1, 0.97f, 0.9f), clay);
        IberianFlue(m, hw - 1.1f, 2.6f, top + 0.3f, top + 2.1f, Rgb(1, 0.97f, 0.9f), clay);
        m.Mesh.Footprint = new(4.5f, 6.5f);
        return m.Mesh;
    }

    // ---- In the country ---------------------------------------------------------------------------

    /// <summary>
    /// A labourer's cottage: one low white room or two under tiles, with a great hearth at the end and a
    /// bench by the door. In stone up in the hills, and in the marshes by the sea a steep thatched hut
    /// with a whitewashed gable.
    /// </summary>
    private static KitMesh IberianCottage(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian cottage", seed, lod);
        // White, white in bands, bare stone, or the hut of the marshes.
        int sort = "001020030120"[(seed & 0x7fffffff) % 12] - '0';
        bool hut = sort == 3;
        IberianSkin skin = IberianSkin.Of(sort == 1 ? 1 : 0, rng);
        if (sort == 2) skin = new(KitMaterial.Rubble, Mix(IberianGold(rng), White, 0.3f), 0, KitMaterial.Ashlar, Rgb(1, 0.94f, 0.82f), false);
        uint clay = IberianClay(rng), oak = Oak(rng), paint = Choose(rng, [Rgb(0.32f, 0.50f, 0.70f), Rgb(0.42f, 0.56f, 0.40f), Rgb(0.62f, 0.34f, 0.26f), Rgb(0.72f, 0.54f, 0.40f)]);
        float side = Chance(rng, 0.5f) ? 1 : -1, h = Draw(rng, 2.5f, 2.9f), slope = Draw(rng, 0.36f, 0.46f);
        bool vine = Chance(rng, 0.5f), oven = Chance(rng, 0.5f), lean = Chance(rng, 0.45f);
        const float hw = 3.3f, z1 = 2.15f, z0 = -2.55f;
        float deep = z1 - z0, zc = (z0 + z1) / 2;
        float[] bands = [h - 0.32f];

        if (hut)
        {
            // Its ridge runs back from the door, and the roof comes down to a man's shoulder.
            const float w = 2.45f, b = -2.6f, f1 = 2.35f;
            float rise = Draw(rng, 3.3f, 3.9f), eave = 2.0f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -w, w, b, f1);
                float wide = s % 2 == 0 ? 2 * w : f1 - b;
                List<Opening> holes = s switch
                {
                    0 => [skin.Door(-side * 0.75f, 1.0f, 1.95f, Head.Flat, paint), skin.Glass(side * 0.95f, 1.0f, 0.6f, 0.75f), skin.Glass(0, 3.0f, 0.5f, 0.6f)],
                    2 => [skin.Door(side * 0.6f, 0.95f, 1.9f, Head.Flat, paint)],
                    _ => [skin.Glass(0, 0.95f, 0.55f, 0.6f)]
                };
                if (s % 2 == 0 && !m.Far) m.Gable(f, wide, eave, rise, holes, skin.Wall, skin.Tint);
                else m.Wall(f, wide, eave, holes, skin.Wall, skin.Tint, s % 2 == 1);
                IberianSurrounds(m, f, holes);
                IberianSkirting(m, f, wide / 2, 0.6f, skin, default, s == 0 ? -side * 0.75f : side * 0.6f, s % 2 == 0 ? 0.72f : 0);
            }
            var thatch = new RoofPlan(2 * w, b, f1, eave, rise) { Material = KitMaterial.Thatch, Tint = Rgb(0.95f, 0.88f, 0.72f), EdgeTint = Rgb(0.7f, 0.6f, 0.45f), Eave = 0.4f, VergeFront = 0.35f, VergeBack = 0.3f, Thick = 0.32f, Along = 2, Up = 2, Undercut = 0.1f, GableMaterial = skin.Wall, GableTint = skin.Tint };
            m.Roof(thatch);
            // A cross on the point of the gable keeps lightning off.
            if (m.Near)
            {
                float peak = eave + rise + 0.75f;
                m.Beam(KitMaterial.Timber, oak, new(0, peak - 0.6f, f1 + 0.25f), new(0, peak + 0.55f, f1 + 0.25f), 0.07f, 0.07f);
                m.Beam(KitMaterial.Timber, oak, new(-0.26f, peak + 0.2f, f1 + 0.25f), new(0.26f, peak + 0.2f, f1 + 0.25f), 0.07f, 0.07f);
            }
            if (lean)
            {
                var wall = Facade.Around(side > 0 ? 1 : 3, -w, w, b, f1);
                float a = side > 0 ? -0.9f : -2.2f, e = side > 0 ? 2.2f : 0.9f;
                foreach (float x in (ReadOnlySpan<float>)[a + 0.1f, e - 0.1f]) if (!m.Far) m.Beam(KitMaterial.Timber, oak, wall.At(x, 0, 0.85f), wall.At(x, 1.45f, 0.85f), 0.1f, 0.1f, false);
            }
            m.Anchor("chimney", new(0, eave + rise + 0.6f, b + 1.2f), Vector3.UnitY);
            m.Mesh.Footprint = new(3.0f, 2.75f);
            return m.Mesh;
        }

        float riseHouse = deep / 2 * slope, doorX = side * 0.55f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            float wide = s % 2 == 0 ? 2 * hw : deep;
            List<Opening> holes = s switch
            {
                0 => [skin.Door(doorX, 1.1f, 2.05f, skin.Bands ? Head.Round : Head.Flat, paint) with { Frame = 0.2f }, skin.Street(doorX - side * 2.1f, 1.05f, 0.7f, 0.85f), skin.Street(doorX + side * 1.75f, 1.05f, 0.6f, 0.75f)],
                2 => [skin.Glass(-side * 1.2f, 1.2f, 0.55f, 0.65f), skin.Glass(side * 1.4f, 1.2f, 0.55f, 0.65f)],
                _ => s == (side > 0 ? 1 : 3) ? [skin.Glass(0, h - 0.1f, 0.55f, 0.6f)] : []
            };
            if (s % 2 == 1 && !m.Far) m.Gable(f, wide, h, riseHouse, holes, skin.Wall, skin.Tint);
            else m.Wall(f, wide, h, holes, skin.Wall, skin.Tint, s % 2 == 0);
            IberianSurrounds(m, f, holes);
            IberianSkirting(m, f, wide / 2, 0.7f, skin, bands, s == 0 ? doorX : 0, s == 0 ? 0.77f : 0);
        }
        using (m.At(0, 0, zc, QuarterTurn))
            IberianSaddle(m, new RoofPlan(deep, -hw, hw, h, riseHouse) { Tint = clay, Eave = 0.3f, VergeFront = 0.12f, VergeBack = 0.12f, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.44f);
        // The hearth is a room of its own under a chimney as broad as a cart.
        uint lime = skin.Wall == KitMaterial.Plaster ? skin.Tint : Rgb(1, 0.96f, 0.88f);
        float hx = -side * (hw - 0.75f), hz = zc - 0.45f, ridge = h + riseHouse;
        if (m.Far) m.Block(KitMaterial.Plaster, lime, hx, h, hz, 1.0f, riseHouse + 1.1f, 0.9f);
        else
        {
            m.Taper(KitMaterial.Plaster, lime, hx, h + 0.1f, hz, 1.35f, 1.25f, 0.75f, 0.65f, riseHouse + 0.75f, true);
            m.Taper(KitMaterial.RoofTile, clay, hx, ridge + 1.0f, hz, 0.95f, 0.85f, 0.95f, 0.04f, 0.34f, true, true);
            if (m.Near) foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Plaster, lime, hx + k * 0.32f, ridge + 0.84f, hz, 0.1f, 0.18f, 0.6f, Sides.Top);
        }
        m.Anchor("chimney", new(hx, ridge + 1.5f, hz), Vector3.UnitY);
        if (!m.Far)
        {
            // A bench of masonry, warm in the evening.
            float bx = doorX + side * 1.75f;
            m.Block(skin.Wall, skin.Tint, bx, 0, z1 + 0.2f, 1.5f, 0.45f, 0.4f, Sides.Bottom | Sides.Back);
        }
        if (oven && !m.Far)
        {
            // The oven bulges out of the end wall beside the hearth.
            float ox = -side * (hw + 0.05f);
            m.Lathe(KitMaterial.Plaster, Times(lime, 0.95f), ox, zc - 0.4f, m.Pick(10, 8, 6), [new(0.95f, 0), new(0.95f, 0.9f), new(0.8f, 1.35f), new(0.45f, 1.7f), new(0.04f, 1.8f)]);
        }
        if (vine) IberianArbour(m, doorX - 1.35f, doorX + 1.35f, z1, z1 + 1.2f, 2.35f, oak, true);
        m.Mesh.Footprint = new(3.5f, 2.75f);
        return m.Mesh;
    }

    /// <summary>
    /// A cortijo: the long white house of an estate, with a porch or a gate in it, a lower wing for the
    /// beasts, and often a squat tower from which the owner looks over his olives.
    /// </summary>
    private static KitMesh IberianFarmhouse(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian farmhouse", seed, lod);
        int turn = (seed & 0x7fffffff) % 6;
        IberianSkin skin = IberianSkin.Of("001002"[turn] - '0', rng);
        uint clay = IberianClay(rng), oak = Oak(rng), paint = Choose(rng, [Rgb(0.32f, 0.50f, 0.70f), Rgb(0.42f, 0.56f, 0.40f), Rgb(0.62f, 0.34f, 0.26f), Rgb(0.72f, 0.54f, 0.40f)]);
        float side = Chance(rng, 0.5f) ? 1 : -1, slope = Draw(rng, 0.34f, 0.42f);
        int plan = turn % 3;
        bool tower = plan != 1, porch = plan != 2;
        const float hw = 5.35f, z0 = -3.05f;
        float z1 = porch ? 1.45f : 2.6f, deep = z1 - z0, zc = (z0 + z1) / 2, high = Draw(rng, 5.3f, 5.9f), low = Draw(rng, 3.0f, 3.3f), wing = Draw(rng, 3.4f, 4.2f);
        // The wing is on `side`, the house takes the rest.
        float wx = side * (hw - wing), hx0 = side > 0 ? -hw : wx, hx1 = side > 0 ? wx : hw, wx0 = side > 0 ? wx : -hw, wx1 = side > 0 ? hw : wx, hcx = (hx0 + hx1) / 2, wcx = (wx0 + wx1) / 2, wide0 = hx1 - hx0;
        float[] bands = [2.75f, high - 0.32f];
        var arch = new IberianOrder(IberianHead.Round, skin.Wall, skin.Tint, skin.Frame, skin.Frame) { Ring = skin.Dress, Band = 0.2f, Shaft = 0, Steps = (1, 3) };

        // ---- The house.
        float rise = deep / 2 * slope, doorX = 0;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, hx0, hx1, z0, z1);
            float wide = s % 2 == 0 ? wide0 : deep;
            bool party = s == (side > 0 ? 1 : 3);
            var holes = new List<Opening>();
            if (s == 0)
            {
                // From afar the porch hides the door, but people still come out of it.
                if (porch && m.Far) m.Anchor("door", f.At(doorX, 0, 0.02f), f.Out);
                else holes.Add(skin.Door(doorX, 1.35f, 2.35f, Head.Round, paint));
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) holes.Add(skin.Glass(k * wide0 * 0.34f, 1.15f, 0.75f, 1.0f));
                for (int i = 0; i < 3; i++) holes.Add(skin.Street(wide0 * 0.34f * (i - 1), 3.75f, 0.75f, 1.05f, !(tower && porch)));
            }
            else if (s == 2) for (int i = 0; i < 2; i++) { holes.Add(skin.Glass(wide * (i - 0.5f) * 0.5f, 1.3f, 0.6f, 0.8f)); holes.Add(skin.Glass(wide * (i - 0.5f) * 0.5f, 3.8f, 0.65f, 0.9f)); }
            else if (!party) holes.Add(skin.Glass(0, 3.8f, 0.7f, 0.95f));
            if (s % 2 == 1 && !m.Far) m.Gable(f, wide, high, rise, holes, skin.Wall, skin.Tint);
            else m.Wall(f, wide, high, holes, skin.Wall, skin.Tint, s % 2 == 0);
            IberianSurrounds(m, f, holes);
            if (!party) IberianSkirting(m, f, wide / 2, 0.85f, skin, bands, doorX, s == 0 ? 0.9f : 0);
        }
        using (m.At(hcx, 0, zc, QuarterTurn))
            IberianSaddle(m, new RoofPlan(deep, -wide0 / 2, wide0 / 2, high, rise) { Tint = clay, Eave = 0.32f, VergeFront = 0.12f, VergeBack = 0.12f, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.46f);
        if (m.Far) m.Anchor("chimney", new(-side * (hw - 0.9f), high + rise + 1.2f, zc - 0.7f), Vector3.UnitY);
        else IberianFlue(m, -side * (hw - 0.9f), zc - 0.7f, high + 0.2f, high + rise + 0.95f, Rgb(1, 0.97f, 0.92f), clay);

        // ---- The wing, with the gate of the yard or a stable door in it.
        float back = z0 + 0.25f, fore = z1 - 0.35f, wd = fore - back, wr = wd / 2 * slope;
        foreach (int s in (ReadOnlySpan<int>)[0, 2, side > 0 ? 1 : 3])
        {
            Facade f = Facade.Around(s, wx0, wx1, back, fore);
            float wide = s % 2 == 0 ? wing : wd;
            List<Opening> holes = s switch
            {
                0 => [skin.Door(0, 1.9f, 2.35f, Head.Round, oak) with { Frame = 0.26f }],
                2 => [skin.Glass(0, 1.7f, 0.6f, 0.5f)],
                _ => [skin.Glass(0, 1.7f, 0.6f, 0.5f)]
            };
            if (s % 2 == 1 && !m.Far) m.Gable(f, wide, low, wr, holes, skin.Wall, skin.Tint);
            else m.Wall(f, wide, low, holes, skin.Wall, skin.Tint, s % 2 == 0);
            IberianSurrounds(m, f, holes);
            IberianSkirting(m, f, wide / 2 - 0.008f, 0.85f, skin, default, 0, s == 0 ? 1.21f : 0);
        }
        const float tw = 1.45f;
        using (m.At(wcx, 0, (back + fore) / 2, QuarterTurn))
            IberianSaddle(m, new RoofPlan(wd, -wing / 2, wing / 2, low, wr) { Tint = clay, Eave = 0.28f, VergeFront = side > 0 ? 0.12f : 0, VergeBack = side > 0 ? 0 : 0.12f, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.46f);

        // ---- The tower rises from the end of the wing.
        if (tower)
        {
            float tx = side * (hw - tw), tz = back + tw + 0.02f, th = high + 2.6f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, tx - tw - 0.02f, tx + tw + 0.02f, tz - tw - 0.04f, tz + tw);
                const float half = tw + 0.02f;
                m.Wall(f, 2 * half, th, [skin.Glass(0, th - 1.75f, 0.8f, 1.25f, Head.Round)], skin.Wall, skin.Tint);
                if (!m.Far) m.Slab(f, skin.Dress, skin.Frame, -half, half, th - 2.25f, th - 2.07f, s % 2 == 0 ? 0.07f : 0.05f);
            }
            if (m.Far) m.Taper(KitMaterial.RoofTile, clay, tx, th, tz - 0.02f, 2 * tw + 0.04f, 2 * tw + 0.04f, 0, 0, 0.95f, false);
            else IberianHip(m, tx - tw - 0.02f, tx + tw + 0.02f, tz - tw - 0.04f, tz + tw, th, 0.95f, 0.3f, clay, 0.42f);
        }

        // ---- The porch: arches along the front under a roof that leans on the house.
        if (porch)
        {
            const float reach = 1.75f, spring = 1.65f, brow = 2.75f;
            Facade f = new(new(hcx, 0, z1 + reach), Vector3.UnitX), wall = new(new(hcx, 0, z1), Vector3.UnitX);
            int bays = m.Far ? 1 : 3;
            float half = wide0 / 2, cheek = 0.42f;
            IberianArcade(m, f, -half + cheek, half - cheek, 0, spring, brow, bays, 0.36f, arch, cheek, cheek - 0.36f);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector3 a = f.At(k * half, 0), b = wall.At(k * half, 0), c = wall.At(k * half, brow + (m.Far ? 0.62f : 0.51f)), d = f.At(k * half, brow + (m.Far ? 0.12f : 0.02f));
                if (k > 0) m.Quad(skin.Wall, skin.Tint, a, b, c, d); else m.Quad(skin.Wall, skin.Tint, b, a, d, c);
                if (m.Far) continue;
                Vector3 t = new(-k * 0.3f, 0, 0);
                if (k > 0) m.Quad(skin.Wall, Times(skin.Tint, 0.88f), b + t, a + t, d + t, c + t); else m.Quad(skin.Wall, Times(skin.Tint, 0.88f), a + t, b + t, c + t, d + t);
            }
            float over = m.Far ? 0 : 0.08f;
            IberianLean(m, wall, -half - over, half + over, brow + 0.5f, brow - (m.Far ? 0 : 0.08f), reach + (m.Far ? 0.01f : 0.32f), clay, 0.46f, 0, 0, !m.Far);
        }
        else if (!m.Far) m.Block(skin.Wall, skin.Tint, hcx + wide0 * 0.34f, 0, z1 + 0.22f, 1.5f, 0.45f, 0.42f, Sides.Bottom | Sides.Back);
        m.Mesh.Footprint = new(5.5f, 3.25f);
        return m.Mesh;
    }
}
