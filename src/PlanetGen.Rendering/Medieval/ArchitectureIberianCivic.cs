// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What an Iberian town is proud of: the ayuntamiento, the mosque that became a cathedral, the alcazar.
public static partial class Architecture
{
    /// <summary>Corner stones of dressed blocks at both ends of a wall, long where its neighbour's are short. Near only.</summary>
    /// <param name="turn">Which side of the building it is, so that the corners bond.</param>
    /// <param name="left">Courses below this are left out at the left end, or below <paramref name="right"/> at the right one.</param>
    private static void IberianQuoins(Mason m, in Facade f, int turn, float half, float top, uint tint, float left, float right)
    {
        if (!m.Near) return;
        int count = Math.Max(1, (int)MathF.Round(top / 0.6f));
        float h = top / count;
        for (int i = 0; i < count; i++)
        {
            float wide = (i + turn) % 2 == 0 ? 0.8f : 0.45f, a = h * i + 0.012f, b = a + h - 0.024f;
            if (h * i >= left) m.Quad(KitMaterial.Ashlar, tint, f.At(-half - 0.012f, a, 0.012f), f.At(-half + wide, a, 0.012f), f.At(-half + wide, b, 0.012f), f.At(-half - 0.012f, b, 0.012f));
            if (h * i >= right) m.Quad(KitMaterial.Ashlar, tint, f.At(half - wide, a, 0.012f), f.At(half + 0.012f, a, 0.012f), f.At(half + 0.012f, b, 0.012f), f.At(half - wide, b, 0.012f));
        }
    }

    /// <summary>The ends of the rafters under an eave.</summary>
    private static void IberianRafters(Mason m, in Facade f, float x0, float x1, float y, float reach, uint oak, float spacing = 0.8f)
    {
        if (!m.Near) return;
        int count = Math.Max(2, (int)MathF.Round((x1 - x0) / spacing));
        for (int i = 0; i < count; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / count, a = x - 0.065f, b = x + 0.065f;
            m.Quad(KitMaterial.Timber, oak, f.At(a, y - 0.16f, reach * 0.8f), f.At(b, y - 0.16f, reach * 0.8f), f.At(b, y, reach * 0.86f), f.At(a, y, reach * 0.86f), f.Right);
            m.Quad(KitMaterial.Timber, Times(oak, 0.8f), f.At(a, y - 0.16f), f.At(b, y - 0.16f), f.At(b, y - 0.16f, reach * 0.8f), f.At(a, y - 0.16f, reach * 0.8f), f.Out);
            m.Quad(KitMaterial.Timber, oak, f.At(b, y - 0.16f, reach * 0.8f), f.At(b, y - 0.16f), f.At(b, y), f.At(b, y, reach * 0.86f), f.Out);
            m.Quad(KitMaterial.Timber, oak, f.At(a, y - 0.16f), f.At(a, y - 0.16f, reach * 0.8f), f.At(a, y, reach * 0.86f), f.At(a, y), f.Out);
        }
    }

    // ---- Town hall --------------------------------------------------------------------------------

    /// <summary>
    /// A town hall: the market sits under its arches, the council looks down from the long balcony or
    /// an arcaded gallery, and a square tower keeps the bell that rules the working day.
    /// </summary>
    private static KitMesh IberianTownHall(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian town hall", seed, lod);
        // Golden stone, whitewash with stone about the openings, or brick.
        int look = (seed & 0x7fffffff) % 3;
        float w = Draw(rng, 23.6f, 25.6f), d = Draw(rng, 14, 16.4f), h1 = Draw(rng, 4.8f, 5.4f), h2 = Draw(rng, 4.4f, 5.0f), attic = Chance(rng, 0.5f) ? 2.3f : 0;
        float tw = Draw(rng, 5.6f, 6.6f), side = Chance(rng, 0.5f) ? 1 : -1, rising = Draw(rng, 4.5f, 7.5f);
        bool central = Chance(rng, 0.3f), loggia = look != 1 && Chance(rng, 0.6f), merlons = Chance(rng, 0.45f);
        // Three rows of arches with a tower on top of them would be too much of a good thing.
        if (central && loggia) attic = 0;
        uint gold = IberianGold(rng), lime = IberianLime(rng), clay = IberianClay(rng), oak = Oak(rng), dye = Dye(rng), skirt = IberianSkirt(rng), paint = Paint(rng);
        KitMaterial wall = look switch { 0 => KitMaterial.Ashlar, 1 => KitMaterial.Plaster, _ => KitMaterial.Brick };
        uint tint = look switch { 0 => gold, 1 => lime, _ => Rgb(1, 0.90f, 0.80f) }, dressed = look switch { 0 => Mix(gold, White, 0.5f), 1 => gold, _ => Rgb(1, 0.94f, 0.80f) };
        uint red = Rgb(0.80f, 0.40f, 0.28f), pale = Rgb(1, 0.95f, 0.84f);
        var arches = new IberianOrder(look == 0 && Chance(rng, 0.5f) ? IberianHead.Round : look == 2 ? IberianHead.Keel : IberianHead.Horseshoe, wall, tint, pale, look == 0 ? Rgb(0.96f, 0.80f, 0.56f) : red)
        {
            Shaft = look == 2 ? 0 : 0.19f, Band = 0.34f
        };
        float hw = w / 2, z1 = 8.6f, z0 = z1 - d, top = h1 + h2 + attic, g = 3.4f, zg = z1 - g, thick = 0.55f;
        // The front is open from the free corner to the tower, or right across if the tower rides on the roof.
        float tx = central ? side * w * 0.12f : side * (hw + 0.75f - tw / 2), tz = central ? z1 - 0.7f - tw / 2 : z1 + 0.75f - tw / 2;
        float xa = !central && side < 0 ? tx + tw / 2 : -hw, xb = !central && side > 0 ? tx - tw / 2 : hw, run = xb - xa;
        var front = new Facade(new((xa + xb) / 2, 0, z1), Vector3.UnitX);

        // ---- The ground floor: a covered market behind seven or eight arches.
        const float cheek = 0.72f;
        int bays = (int)MathF.Round((run - 2 * cheek) / 3.05f);
        IberianArcade(m, front, -run / 2 + cheek, run / 2 - cheek, 0, 2.55f, h1, bays, thick, arches, cheek, cheek);
        var gate = new IberianPortal(0, 0, 1.9f, 3.1f, Fill.Door, arches with { Band = 0.36f, Shaft = 0.1f }) { Leaf = Times(paint, 0.85f), Frame = dressed, FieldTint = look == 1 ? Rgb(0.95f, 0.72f, 0.42f) : red };
        var inside = new Facade(new((xa + xb) / 2, 0, zg), Vector3.UnitX);
        var low = new Opening(0, 1.1f, 1.0f, 1.6f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.16f, Depth = 0.25f, Uprights = 1, Levels = 2 };
        if (m.Far)
        {
            // Seen from a hill the arcade is a wall with shadows in it, so only the anchors are left of what lies behind.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("window", inside.At(s * run * 0.3f, 1.9f, 0.02f), Vector3.UnitZ);
            m.Anchor("door", inside.At(0, 0, 0.02f), Vector3.UnitZ);
        }
        else
        {
            m.Wall(inside, run, h1, IberianHoles(m, [low with { X = -run * 0.3f }, low with { X = run * 0.3f }], gate.Hole), wall, Times(tint, 0.9f));
            IberianGate(m, inside, gate);
            // Its paving and its ceiling of beams.
            m.Quad(KitMaterial.Cobble, Rgb(1, 0.95f, 0.88f), new(xa, 0.05f, z1 - thick), new(xb, 0.05f, z1 - thick), new(xb, 0.05f, zg), new(xa, 0.05f, zg));
            m.Quad(KitMaterial.Planks, Times(oak, 0.9f), new(xa, h1 - 0.02f, zg), new(xb, h1 - 0.02f, zg), new(xb, h1 - 0.02f, z1 - thick), new(xa, h1 - 0.02f, z1 - thick), Vector3.UnitX);
            if (m.Near)
                for (int i = 0; i < bays * 2; i++)
                {
                    float x = xa + run * (i + 0.5f) / (bays * 2);
                    m.Beam(KitMaterial.Timber, oak, new(x, h1 - 0.14f, zg), new(x, h1 - 0.14f, z1 - thick), 0.18f, 0.24f, false);
                }
        }
        // The walls round the rest of the ground floor, with an arch at the open end of the passage.
        var small = new Opening(0, 1.7f, 0.85f, 1.05f) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.14f, Depth = 0.3f, Uprights = 1, Levels = 1 };
        foreach (int s in (ReadOnlySpan<int>)[1, 2, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, z0, s == 2 ? z1 : zg);
            float wide = s == 2 ? w : zg - z0;
            m.Wall(f, wide, h1, Row(s == 2 ? 4 : 2, wide, small), wall, tint, false);
            foreach (Opening o in Row(s == 2 ? 4 : 2, wide, small)) IberianGrille(m, f, o.X, o.Y - 0.1f, o.W + 0.1f, o.H + 0.2f);
            if (look == 1 && !m.Far) m.Slab(f, KitMaterial.Plaster, skirt, -wide / 2, wide / 2, 0, 0.95f, 0.03f);
            if (s == 2) continue;
            // The passage ends in an arch, unless the tower stands there.
            bool blind = !central && s == (side > 0 ? 1 : 3);
            Facade e = Facade.Around(s, -hw, hw, zg, z1);
            if (blind || m.Far) m.Quad(wall, tint, e.At(-g / 2, 0), e.At(g / 2, 0), e.At(g / 2, h1), e.At(-g / 2, h1));
            else IberianArcade(m, e, -g / 2 + cheek, g / 2 - cheek, 0, 2.55f, h1, 1, thick, arches, cheek, cheek);
        }

        // ---- The council's floor, over all of it.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1, h1);
            float wide = s % 2 == 0 ? w : d;
            if (s == 0 && loggia) continue;
            var pane = new Opening(0, 0.95f, 1.15f, 2.2f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.2f, Depth = 0.28f, Uprights = 1, Levels = 2, Sill = true };
            if (s != 0)
            {
                // Beside an open gallery they keep to the rooms behind it.
                float room = s != 2 && loggia ? wide - 2.5f : wide, shift = s == 2 ? 0 : (wide - room) / 2 * (s == 1 ? 1 : -1);
                m.Wall(f, wide, top - h1, Row(s == 2 ? 4 : loggia ? 2 : 3, room, pane).Select(o => o with { X = o.X + shift }).ToList(), wall, tint);
                continue;
            }
            // Doors onto the balcony, each a pair of small arches under one frame.
            int doors = Math.Clamp(bays / 2 * 2 - 1, 4, 5);
            var cut = new List<Opening>();
            float step = run / doors, at = (xa + xb) / 2;
            for (int i = 0; i < doors; i++) cut.Add(IberianPane(at + step * (i - (doors - 1) / 2f), 0.06f, 1.5f, 2.75f));
            m.Wall(f, wide, top - h1, m.Near ? cut : [], wall, tint);
            foreach (Opening o in cut) IberianTwin(m, f, o.X, o.Y, o.W, o.H, arches with { Marble = IberianMarble, Head = IberianHead.Horseshoe });
        }
        float zb = z1 - 2.5f;
        if (loggia)
        {
            // An open gallery instead: twice as many arches as below, on a parapet.
            int upper = m.Middle ? bays - 2 : bays * 2 - (central ? 2 : 0);
            const float rail = 0.95f, slim = 0.42f;
            IberianArcade(m, front, -run / 2 + cheek, run / 2 - cheek, h1 + rail, h1 + 2.25f, h1 + h2, upper, slim, arches with { Band = 0.17f, Shaft = 0.1f, Steps = (1, 3) }, cheek);
            m.Quad(wall, tint, front.At(-run / 2, h1), front.At(run / 2, h1), front.At(run / 2, h1 + rail), front.At(-run / 2, h1 + rail));
            if (attic > 0) m.Quad(wall, tint, front.At(-run / 2, h1 + h2), front.At(run / 2, h1 + h2), front.At(run / 2, top), front.At(-run / 2, top));
            var rear = new Facade(new((xa + xb) / 2, h1, zb), Vector3.UnitX);
            var leaf = new Opening(0, 0.02f, 1.2f, 2.6f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.18f, Depth = 0.2f, Uprights = 1, Levels = 2 };
            if (m.Far) foreach (Opening o in Row(3, run, leaf)) m.Anchor("window", rear.At(o.X, o.Y + o.H / 2, 0.02f), Vector3.UnitZ);
            else
            {
                m.Wall(rear, run, h2, Row(3, run, leaf), wall, Times(tint, 0.92f));
                m.Slab(front, KitMaterial.Ashlar, dressed, -run / 2 + cheek, run / 2 - cheek, h1 + rail - 0.1f, h1 + rail + 0.03f, 0.06f, default, -slim - 0.04f);
                m.Quad(wall, Times(tint, 0.85f), front.At(run / 2, h1, -slim), front.At(-run / 2, h1, -slim), front.At(-run / 2, h1 + rail, -slim), front.At(run / 2, h1 + rail, -slim));
                m.Quad(KitMaterial.Planks, Times(oak, 0.9f), new(xa, h1 + h2 - 0.02f, zb), new(xb, h1 + h2 - 0.02f, zb), new(xb, h1 + h2 - 0.02f, z1 - slim), new(xa, h1 + h2 - 0.02f, z1 - slim), Vector3.UnitX);
                m.Quad(KitMaterial.Brick, White, new(xa, h1 + 0.05f, z1 - slim), new(xb, h1 + 0.05f, z1 - slim), new(xb, h1 + 0.05f, zb), new(xa, h1 + 0.05f, zb));
                // The inside of the end walls of the gallery.
                m.Quad(wall, Times(tint, 0.85f), new(xb - 0.02f, h1, zb), new(xb - 0.02f, h1, z1 - slim), new(xb - 0.02f, h1 + h2, z1 - slim), new(xb - 0.02f, h1 + h2, zb));
                m.Quad(wall, Times(tint, 0.85f), new(xa + 0.02f, h1, z1 - slim), new(xa + 0.02f, h1, zb), new(xa + 0.02f, h1 + h2, zb), new(xa + 0.02f, h1 + h2, z1 - slim));
            }
        }
        else IberianBalcony(m, front, -run / 2 + 0.7f, run / 2 - 0.7f, h1 + 0.02f, 0.95f, look == 1 ? oak : dressed, look == 1 ? Times(paint, 0.8f) : Rgb(0.75f, 0.72f, 0.70f), look != 1, 0.35f);

        // ---- Under the eaves, a row of little arches to dry whatever wants drying.
        if (attic > 0 && !m.Far)
        {
            var above = new Facade(new((xa + xb) / 2, top - attic, z1), Vector3.UnitX);
            int count = bays * (loggia ? 3 : 4) / 2;
            foreach (Opening o in Row(count, run - 1.2f, new Opening(0, 0.55f, 0.82f, 1.2f, Head.Round, Fill.Dark)))
                if (m.Middle)
                    m.Quad(KitMaterial.Plaster, IberianDark, above.At(o.Left, o.Y, 0.035f), above.At(o.Right, o.Y, 0.035f), above.At(o.Right, o.Top, 0.035f), above.At(o.Left, o.Top, 0.035f));
                else
                {
                    Vector2[] rim = o.Outline(3), wide = (o with { X = o.X, Y = o.Y - 0.02f, W = o.W + 0.3f, H = o.H + 0.17f }).Outline(3);
                    var pane = new Vector3[rim.Length];
                    for (int i = 0; i < rim.Length; i++) pane[i] = above.At(rim[i], 0.012f);
                    m.Poly(KitMaterial.Plaster, IberianDark, pane);
                    for (int i = 1; i < rim.Length; i++)
                    {
                        int j = (i + 1) % rim.Length;
                        m.Quad(KitMaterial.Ashlar, dressed, above.At(wide[i], 0.002f), above.At(wide[j], 0.002f), above.At(rim[j], 0.09f), above.At(rim[i], 0.09f));
                        m.Quad(KitMaterial.Ashlar, Times(dressed, 0.7f), above.At(rim[i], 0.09f), above.At(rim[j], 0.09f), above.At(rim[j]), above.At(rim[i]));
                    }
                }
            m.Slab(above, KitMaterial.Ashlar, dressed, -run / 2, run / 2, 0.28f, 0.44f, 0.12f);
        }
        if (!m.Far)
        {
            m.Slab(front, KitMaterial.Ashlar, dressed, -run / 2, run / 2, h1 - 0.22f, h1 - 0.003f, 0.14f);
            foreach (int s in (ReadOnlySpan<int>)[1, 2, 3]) m.Slab(Facade.Around(s, -hw, hw, z0, z1), KitMaterial.Ashlar, dressed, -(s == 2 ? hw : d / 2), s == 2 ? hw : d / 2, h1 - 0.2f, h1, 0.09f);
            foreach (int s in (ReadOnlySpan<int>)[0, 1, 3]) IberianRafters(m, Facade.Around(s, -hw, hw, z0, z1), -(s % 2 == 0 ? hw : d / 2), s % 2 == 0 ? hw : d / 2, top - 0.12f, 0.6f, oak, 2.3f);
            if (look != 2) for (int s = 0; s < 4; s++) IberianQuoins(m, Facade.Around(s, -hw, hw, z0, z1), s, s % 2 == 0 ? hw : d / 2, top - 0.2f, dressed, s < 2 ? h1 : 0.9f, s is 0 or 3 ? h1 : 0.9f);
        }
        IberianHip(m, -hw, hw, z0, z1, top, d / 2 * 0.42f, 0.62f, clay, 0.95f);

        // ---- The tower.
        float ty = top + rising, ht = tw / 2, foot = central ? top - 0.1f : 0, bell = Draw(rng, 3.7f, 4.6f);
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, tx - ht, tx + ht, tz - ht, tz + ht);
            bool seen = s == 0 || (!central && s == (side > 0 ? 1 : 3));
            float y = central ? top + rising * 0.4f : h1 + 1.0f;
            bool lower = seen || central;
            Opening upper = IberianPane(0, Math.Min(top + rising * 0.42f + 1.0f, ty - 2.7f), 1.5f, 2.1f), council = IberianPane(0, y, 1.7f, 2.5f);
            var cut = new List<Opening>();
            if (m.Near) { cut.Add(upper); if (lower && !central) cut.Add(council); }
            Facade g0 = new(f.Origin + Vector3.UnitY * foot, f.Right);
            m.Wall(g0, tw, ty - foot, cut.Select(o => o with { Y = o.Y - foot }).ToList(), wall, tint, false);
            IberianTwin(m, f, upper.X, upper.Y, upper.W, upper.H, arches);
            if (lower && !central) IberianTwin(m, f, council.X, council.Y, council.W, council.H, arches);
            if (m.Far) continue;
            if (look == 1 && !central) m.Slab(f, KitMaterial.Plaster, skirt, -ht, ht, 0, 0.95f, 0.03f);
            if (look != 2) IberianQuoins(m, f, s, ht, ty, dressed, central ? top - 0.5f : 0.9f, central ? top - 0.5f : 0.9f);
            else if (ty - 0.3f - upper.Top > 1.0f)
            {
                // A band of glazed white with a net of bricks over it, as in Aragon.
                float low1 = Math.Max(upper.Top + 0.3f, ty - 1.9f);
                m.Quad(KitMaterial.Plaster, Rgb(1, 0.98f, 0.9f), f.At(-ht + 0.4f, low1, 0.008f), f.At(ht - 0.4f, low1, 0.008f), f.At(ht - 0.4f, ty - 0.3f, 0.008f), f.At(-ht + 0.4f, ty - 0.3f, 0.008f));
                IberianNet(m, f, -ht + 0.4f, ht - 0.4f, low1, ty - 0.3f, 8, 0.13f, KitMaterial.Brick, White);
            }
            if (s == 0) IberianArms(m, f, 0, central ? top + 0.55f : 2.4f, central ? 0.9f : 1.1f, dressed, dye);
        }
        if (!m.Far && !central) IberianCornice(m, tx - ht, tx + ht, tz - ht, tz + ht, h1 - 0.24f, 0.12f, 0.32f, dressed);
        IberianCornice(m, tx - ht, tx + ht, tz - ht, tz + ht, ty, 0.22f, 0.28f, dressed);
        float by = ty + 0.28f, reach = ht - 0.12f, cap = by + bell;
        IberianBelfry(m, tx, tz, reach, by, bell, 2, 0.5f, arches with { Band = 0.2f, Shaft = 0.13f, Steps = (1, 3) });
        IberianCornice(m, tx - reach, tx + reach, tz - reach, tz + reach, cap, 0.25f, 0.24f, dressed);
        if (merlons)
        {
            IberianCrown(m, tx - reach, tx + reach, tz - reach, tz + reach, cap + 0.24f, 0.34f, wall, tint, dressed, 0.45f, 0.85f, 1.15f, true);
            IberianDome(m, tx, tz, reach * 0.62f, cap + 0.24f, 1.5f, wall, tint, KitMaterial.RoofTile, clay, dressed);
            m.Anchor("flag", new(tx, cap + 1.9f + reach * 0.62f, tz), Vector3.UnitY);
        }
        else
        {
            IberianHip(m, tx - reach, tx + reach, tz - reach, tz + reach, cap + 0.3f, reach * 0.62f, 0.5f, clay, 0.5f);
            Flagpole(m, tx, cap + reach * 0.62f + 0.3f, tz, 2.4f, oak);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Anchor("torch", front.At(s * (run / 2 - 0.35f), 2.5f, 0.3f), Vector3.UnitZ);
        if (m.Near)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, oak, front.At(s * (run / 2 - 0.35f), 1.95f, 0.02f), front.At(s * (run / 2 - 0.35f), 2.45f, 0.28f), 0.07f, 0.07f);
        m.Mesh.Footprint = new(hw + 0.4f, 9.2f);
        return m.Mesh;
    }

    // ---- Palace -----------------------------------------------------------------------------------

    /// <summary>A square tower of a castle: windows high up where they are safe, a moulding, pointed merlons.</summary>
    /// <param name="lights">Twin windows in each wall that has any.</param>
    /// <param name="seen">The sides that show, as they are counted by <see cref="Facade.Around"/>.</param>
    private static void IberianTurret(Mason m, float x0, float x1, float z0, float z1, float top, float sill, int lights, ReadOnlySpan<int> seen, in IberianOrder o, uint dressed, bool earth, float merlon = 1.1f)
    {
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, z0, z1);
            float wide = s % 2 == 0 ? x1 - x0 : z1 - z0;
            bool shows = seen.Contains(s);
            var cut = new List<Opening>();
            if (shows) for (int i = 0; i < lights; i++) cut.Add(IberianPane(wide * 0.78f * ((i + 0.5f) / lights - 0.5f), sill, 1.45f, 2.3f));
            m.Wall(f, wide, top, m.Near ? cut : [], o.Wall, o.Tint, false);
            foreach (Opening c in cut) IberianTwin(m, f, c.X, c.Y, c.W, c.H, o, 2, false);
            if (!shows) continue;
            if (earth) { IberianPutlogs(m, f, -wide / 2 + 0.4f, wide / 2 - 0.4f, 1.2f, sill - 0.6f); IberianPutlogs(m, f, -wide / 2 + 0.4f, wide / 2 - 0.4f, sill + 2.6f, top - 0.3f); }
            else IberianQuoins(m, f, s, wide / 2, top, dressed, seen.Contains((s + 3) % 4) ? 0 : top, seen.Contains((s + 1) % 4) ? 0 : top);
        }
        if (!m.Far) IberianCornice(m, x0, x1, z0, z1, top - 0.3f, 0.10f, 0.24f, dressed);
        IberianCrown(m, x0, x1, z0, z1, top, 0.45f, o.Wall, o.Tint, dressed, 0.9f, merlon, 1.55f, true);
    }

    /// <summary>
    /// An alcazar: from outside a fortress of bare walls and square towers, inside a garden with a pool
    /// between arcades as fine as lace. In red rammed earth after the Alhambra, in limewashed ochre and
    /// brick after Seville, or in golden stone with round towers after the Aljaferia.
    /// </summary>
    private static KitMesh IberianPalace(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian palace", seed, lod);
        int look = (seed & 0x7fffffff) % 3;
        uint gold = IberianGold(rng), earth = IberianTapial(rng), clay = IberianClay(rng), oak = Oak(rng), dye = Dye(rng);
        KitMaterial wall = look == 2 ? KitMaterial.Ashlar : KitMaterial.Plaster;
        uint tint = look switch { 0 => earth, 1 => Rgb(1, 0.83f, 0.58f), _ => gold }, dressed = look switch { 0 => Rgb(1, 0.84f, 0.64f), 1 => Rgb(1, 0.95f, 0.86f), _ => Mix(gold, White, 0.5f) };
        uint red = Rgb(0.78f, 0.38f, 0.28f), pale = Rgb(1, 0.96f, 0.86f), stucco = look == 2 ? Rgb(1, 0.93f, 0.80f) : Rgb(1, 0.92f, 0.78f);
        float h = Draw(rng, 7.6f, 8.6f), arcade = 4.7f, great = Draw(rng, 17, 21), corner = Draw(rng, 11.5f, 14), side = Chance(rng, 0.5f) ? 1 : -1;
        float gw = Draw(rng, 9.5f, 11.5f), tw = Draw(rng, 8.6f, 10.4f), cw = Draw(rng, 6.0f, 7.2f), shift = Chance(rng, 0.5f) ? 0 : Draw(rng, -7, 7);
        bool cloister = Chance(rng, 0.45f), parapet = look != 1, belvedere = Chance(rng, 0.5f) && !(cloister && look != 2);
        const float ox = 21.8f, z0 = -14.7f, z1 = 14.5f;
        var outer = new Vector4(-ox, z0, ox, z1);
        var court = new Vector4(-14.0f, -5.9f, 14.0f, 7.2f);
        var plain = new IberianOrder(IberianHead.Horseshoe, wall, tint, pale, red) { Band = 0.3f };
        var lace = new IberianOrder(look == 0 ? IberianHead.Lobed : look == 1 ? IberianHead.Lobed : IberianHead.Horseshoe, KitMaterial.Plaster, stucco, pale, look == 0 ? Rgb(0.98f, 0.80f, 0.56f) : red)
        {
            Band = 0.36f, Shaft = 0.12f, Lobes = look == 0 || cloister ? 5 : 7
        };

        // ---- The outer walls, blind near the ground.
        int[] rows = [8, 5, 8, 5];
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -ox, ox, z0, z1);
            float wide = s % 2 == 0 ? 2 * ox : z1 - z0;
            var cut = new List<Opening>();
            for (int i = 0; i < rows[s]; i++)
            {
                float x = wide * 0.86f * ((i + 0.5f) / rows[s] - 0.5f);
                // Not where a tower or the gate stands before the wall.
                bool taken = s switch { 0 => MathF.Abs(x) < gw / 2 + 0.9f || MathF.Abs(x) > ox - cw - 0.7f, 2 => MathF.Abs(x + shift) < tw / 2 + 0.9f, _ => s == 1 ? x < z0 + cw + 1 : x > -z0 - cw - 1 };
                if (!taken) cut.Add(IberianPane(x, 4.4f, 1.3f, 2.1f));
            }
            m.Wall(f, wide, h, m.Near ? cut : [], wall, tint, false);
            foreach (Opening c in cut) IberianTwin(m, f, c.X, c.Y, c.W, c.H, plain, 2, s == 0);
            if (look == 0) IberianPutlogs(m, f, -wide / 2 + 0.6f, wide / 2 - 0.6f, 0.9f, 4.2f);
            // A foot of rubble keeps the damp out of the earth.
            if (!m.Far) m.Slab(f, look == 2 ? KitMaterial.Ashlar : KitMaterial.Rubble, look == 2 ? dressed : Rgb(1, 0.90f, 0.76f), -wide / 2 - (s % 2 == 0 ? 0.12f : 0), wide / 2 + (s % 2 == 0 ? 0.12f : 0), 0, 1.0f, 0.12f);
            if (parapet) IberianMerlons(m, f, -wide / 2, wide / 2, h, 0.45f, wall, tint, dressed, 0.8f, 0.9f, 1.9f, s % 2 == 0 ? 1 : 2);
            else if (!m.Far) m.Slab(f, KitMaterial.Ashlar, dressed, -wide / 2, wide / 2, h - 0.5f, h - 0.3f, 0.12f);
        }

        // ---- The court: galleries below, windows above, water in the middle.
        IberianGalleries(m, court, 0, 2.35f, arcade, 2.7f, cloister, look == 2 ? 3.1f : 3.9f, 0.42f, lace, oak, Rgb(0.62f, 0.42f, 0.28f));
        for (int s = 0; s < 4; s++)
        {
            bool open = cloister || s % 2 == 0;
            float foot = open ? arcade : 0;
            var (f, wide) = IberianInside(s, court, foot);
            int lights = s % 2 == 0 ? 4 : 2;
            var cut = new List<Opening>();
            for (int i = 0; i < lights; i++) cut.Add(IberianPane(wide * ((i + 0.5f) / lights - 0.5f), arcade + 0.75f - foot, 1.3f, Math.Min(2.0f, h - arcade - 1.3f)));
            m.Wall(f, wide, h - foot, m.Near ? cut : [], KitMaterial.Plaster, stucco);
            foreach (Opening c in cut) IberianTwin(m, f, c.X, c.Y, c.W, c.H, lace with { Head = IberianHead.Horseshoe }, 2, false);
            if (m.Far) continue;
            float stop = wide / 2 - (s % 2 == 0 ? 0 : 0.1f);
            m.Slab(f, KitMaterial.Plaster, dressed, -stop, stop, arcade - foot + 0.06f, arcade - foot + 0.26f, 0.1f);
            // Stucco lace between the windows.
            if (look != 2 && m.Near)
                for (int i = 0; i + 1 < lights; i++)
                {
                    float x = wide * ((i + 1f) / lights - 0.5f), half = wide / lights / 2 - 1.15f;
                    m.Quad(KitMaterial.Plaster, Rgb(0.90f, 0.62f, 0.44f), f.At(x - half, arcade - foot + 0.7f, 0.008f), f.At(x + half, arcade - foot + 0.7f, 0.008f), f.At(x + half, h - foot - 0.7f, 0.008f), f.At(x - half, h - foot - 0.7f, 0.008f));
                    IberianNet(m, f, x - half, x + half, arcade - foot + 0.7f, h - foot - 0.7f, 6, 0.1f, KitMaterial.Plaster, pale);
                }
            if (open) continue;
            // A band of glazed tiles and a door in the plain walls.
            m.Slab(f, KitMaterial.Plaster, Rgb(0.30f, 0.52f, 0.62f), -wide / 2, wide / 2, 0, 1.15f, 0.015f);
            IberianDoorway(m, f, 0, 0, 1.6f, 2.9f, lace, Rgb(0.62f, 0.42f, 0.28f));
        }
        float cz = (court.Y + court.W) / 2;
        m.Quad(KitMaterial.Ashlar, Rgb(1, 0.94f, 0.84f), new(court.X - 3, 0.05f, court.W + 3), new(court.Z + 3, 0.05f, court.W + 3), new(court.Z + 3, 0.05f, court.Y - 3), new(court.X - 3, 0.05f, court.Y - 3));
        float pool = Draw(rng, 6.5f, 9.5f), broad = Draw(rng, 1.2f, 2.2f);
        IberianPool(m, -pool, pool, cz - broad, cz + broad, 0.05f);
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float hz = cz + s * (broad + 1.15f);
                IberianHedge(m, -pool, pool, hz - 0.35f, hz + 0.35f, 0.04f, 0.75f);
                int trees = m.Pick(look == 2 ? 3 : 2, 1, 0);
                for (int i = 0; i < trees; i++) IberianTree(m, pool * 1.5f * ((i + 0.5f) / trees - 0.5f), cz + s * (broad + 2.6f), 0.04f, 2.9f);
            }

        // ---- Roofs.
        float slope = 1.75f;
        Vector4 seat = parapet ? outer + new Vector4(0.45f, 0.45f, -0.45f, -0.45f) : outer;
        IberianRing(m, seat, court, parapet ? h + 0.1f : h, slope, 0.55f, clay, 1.4f, parapet ? 0 : 0.42f);

        // ---- The gate.
        const float gz = 15.4f;
        float gh = h + Draw(rng, 2.6f, 3.8f);
        {
            var gate = new IberianPortal(0, 0, 3.0f, 4.4f, Fill.Door, plain with { Band = 0.62f, Steps = (2, 5) })
            {
                Depth = 0.75f, Margin = 0.5f, Alfiz = 0.24f, Frame = dressed, FieldTint = look == 2 ? Rgb(0.84f, 0.50f, 0.36f) : Rgb(0.95f, 0.72f, 0.46f), Leaf = Rgb(0.72f, 0.52f, 0.36f)
            };
            var f = new Facade(new(0, 0, gz), Vector3.UnitX);
            float sill = gate.Top + 0.8f;
            var high = IberianPane(0, sill, 2.9f, Math.Min(2.3f, gh - sill - 0.7f));
            m.Wall(f, gw, gh, m.Near ? [gate.Hole, high] : [], wall, tint, false);
            IberianGate(m, f, gate);
            IberianTwin(m, f, high.X, high.Y, high.W, high.H, plain with { Head = lace.Head == IberianHead.Lobed ? IberianHead.Keel : IberianHead.Horseshoe }, 3);
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -gw / 2, gw / 2, z1 - 5, gz), gz - z1 + 5, gh, [], wall, tint, false);
            m.Wall(Facade.Around(2, -gw / 2, gw / 2, z1 - 5, gz), gw, gh, [], wall, tint, false);
            if (!m.Far)
            {
                // Lace again on both sides of the gate, under a moulding.
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * (gw / 2 + gate.Half) / 2, half = Math.Max(0.4f, gw / 2 - gate.Half - 0.5f) / 2, low = 2.2f, up = gate.Top;
                    m.Quad(KitMaterial.Plaster, Rgb(0.88f, 0.60f, 0.42f), f.At(x - half, low, 0.008f), f.At(x + half, low, 0.008f), f.At(x + half, up, 0.008f), f.At(x - half, up, 0.008f));
                    IberianNet(m, f, x - half, x + half, low, up, 2, 0.12f, KitMaterial.Plaster, pale);
                    IberianArms(m, f, s * (gw / 2 - 1.35f), sill + 0.2f, 1.2f, dressed, dye);
                }
                m.Slab(f, KitMaterial.Ashlar, dressed, -gw / 2, gw / 2, gate.Top + 0.25f, gate.Top + 0.45f, 0.13f);
            }
            if (look == 1)
            {
                for (int s = 0; s < 4; s++) IberianRafters(m, Facade.Around(s, -gw / 2, gw / 2, z1 - 5, gz), -(s % 2 == 0 ? gw / 2 : 2.9f), s % 2 == 0 ? gw / 2 : 2.9f, gh - 0.1f, 0.75f, oak, 0.9f);
                IberianHip(m, -gw / 2, gw / 2, z1 - 5, gz, gh, 1.7f, 0.8f, clay, 0.7f);
            }
            else IberianCrown(m, -gw / 2, gw / 2, z1 - 5, gz, gh, 0.45f, wall, tint, dressed, 0.8f, 1.0f, 1.45f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", f.At(s * (gate.Half + 0.3f), 2.4f, 0.35f), Vector3.UnitZ);
        }

        // ---- The towers. The great one keeps the throne room.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (look == 2)
            {
                float r = cw / 2, x = s * (ox - r * 0.63f), z = z1 - r * 0.63f;
                m.Lathe(wall, tint, x, z, m.Pick(16, 12, 8), m.Far ? [new(r, 0), new(r, corner)] : [new(r + 0.3f, 0), new(r, 1.6f), new(r, corner)]);
                if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, x, z, m.Pick(16, 12, 8), [new(r, corner - 0.35f), new(r + 0.12f, corner - 0.25f), new(r + 0.12f, corner - 0.05f), new(r, corner)]);
                IberianRoundCrown(m, x, z, r, corner, 0.45f, 12, wall, tint, dressed, 0.9f, 1.1f);
            }
            else IberianTurret(m, s < 0 ? -ox - 0.6f : ox + 0.6f - cw, s < 0 ? -ox - 0.6f + cw : ox + 0.6f, z1 + 0.8f - cw, z1 + 0.8f, corner, corner - 3.4f, 1, s < 0 ? [0, 1, 3] : [0, 1, 3], plain, dressed, look == 0);
        }
        float tz = z0 - 0.7f;
        IberianTurret(m, shift - tw / 2, shift + tw / 2, tz, tz + Math.Min(tw, 9.2f), great, great - 3.8f, 2, [0, 1, 2, 3], plain, dressed, look == 0, 1.25f);
        Flagpole(m, shift, great, tz + Math.Min(tw, 9.2f) / 2, 6, oak);
        if (belvedere)
        {
            // A small lookout on the back corner, open to the evening breeze.
            float x = -side * (ox - 3.3f), z = z0 + 3.4f, half = 2.7f, by = h + 1.6f;
            foreach (int s in (ReadOnlySpan<int>)[0, 1, 2, 3]) m.Wall(Facade.Around(s, x - half, x + half, z - half, z + half, h - 0.5f), 2 * half, by - h + 0.5f, [], wall, tint, false);
            IberianCornice(m, x - half, x + half, z - half, z + half, by, 0.12f, 0.2f, dressed);
            IberianBelfry(m, x, z, half - 0.1f, by + 0.2f, 3.1f, m.Near ? 2 : 1, 0.4f, plain with { Band = 0, Shaft = 0.1f, Steps = (1, 3), Plain = true }, false);
            IberianHip(m, x - half + 0.1f, x + half - 0.1f, z - half + 0.1f, z + half - 0.1f, by + 3.3f, 1.4f, 0.6f, clay, 0.6f);
        }
        // Over the hall beside the court, a dome.
        float dx = side * (ox + court.Z) / 2, r0 = Draw(rng, 3.2f, 3.42f);
        for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, dx - r0 - 0.3f, dx + r0 + 0.3f, cz - r0 - 0.3f, cz + r0 + 0.3f, h - 0.4f), 2 * r0 + 0.6f, 2.0f, [], wall, tint, false);
        IberianCornice(m, dx - r0 - 0.3f, dx + r0 + 0.3f, cz - r0 - 0.3f, cz + r0 + 0.3f, h + 1.6f, 0.1f, 0.2f, dressed);
        IberianDome(m, dx, cz, r0, h + 1.75f, 1.6f, KitMaterial.Plaster, stucco, look == 1 ? KitMaterial.Plaster : KitMaterial.RoofTile, look == 1 ? IberianGilt : clay, dressed, look == 0 ? 0.8f : 1.05f, look == 2);
        m.Mesh.Footprint = new(ox + 0.8f, 15.6f);
        return m.Mesh;
    }
}
