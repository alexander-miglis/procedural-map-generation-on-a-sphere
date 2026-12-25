// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What a northern town owns in common: its bathhouse and its granary. The Slavs build theirs on the same plans.
public static partial class Architecture
{
    /// <summary>The same household's walls in logs, whatever it lives in.</summary>
    private static NorseHome NorseLogged(NorseHome c) => c.East ? SlavicLogged(c) : c with { Main = new(NorseStuff.Logs, Mix(c.Look.Board, Rgb(0.84f, 0.70f, 0.58f), 0.4f), c.Look.Post) };

    /// <summary>A roof of growing sods on birch bark, or for the Slavs, whose roofs are of split wood, their own.</summary>
    private static NorseCover NorseGreen(NorseHome c, Rng rng) => c.East ? c.Roof : new(KitMaterial.Thatch, NorseTurf(rng), 0.2f, c.Look.Post);

    /// <summary>A roof leant on a front and carried by a row of posts.</summary>
    /// <param name="wall">Where it leans, at the height <paramref name="high"/>; its eaves are at <paramref name="front"/> and <paramref name="low"/>.</param>
    private static void NorsePentice(Mason m, NorseHome c, NorseCover cover, float x0, float x1, float wall, float high, float front, float low, int bays, float over = 0.2f)
    {
        NorseShell(m, cover, [[new(x0 - over, high, wall), new(x1 + over, high, wall), new(x1 + over, low, front), new(x0 - over, low, front)]], cover.Thick * 1.05f, low + 0.03f, KitMaterial.Planks, c.Look.Post);
        if (m.Far) return;
        float z = front - 0.32f, y = low + (high - low) * 0.32f / (front - wall) - 0.03f;
        bool turned = c.East;
        m.Beam(KitMaterial.Timber, c.Look.Post, new(x0, y - 0.1f, z), new(x1, y - 0.1f, z), 0.2f, 0.22f);
        for (int i = 0; i <= bays; i++)
            NorsePillar(m, x0 + 0.13f + (x1 - x0 - 0.26f) * i / bays, z, 0, y - 0.2f, 0.22f, turned ? c.TrimWork : KitMaterial.Timber, turned ? c.Trim : c.Look.Post, turned, c.Look.Post, i == 0 ? 2 : i == bays ? 1 : 3);
    }

    /// <summary>A low room along the side of a house, its roof leant on the house's wall.</summary>
    /// <param name="inner">The wall of the house it stands against, and <paramref name="outer"/> its own.</param>
    /// <param name="high">Where its roof meets the house.</param>
    private static void NorseLeanTo(Mason m, NorseHome c, NorseCover cover, NorseCoat wall, float inner, float outer, float z0, float z1, float h, float high, float over, Func<int, float, IEnumerable<Opening>> holes)
    {
        float s = MathF.Sign(outer - inner), low = h - 0.05f, fall = (high - low) / MathF.Abs(outer - inner);
        NorseFrame b = c.Frame(m, Math.Min(inner, outer), Math.Max(inner, outer), z0, z1);
        b.Skip = s > 0 ? Sides.Left : Sides.Right;
        b.Raise(h, wall, holes);
        b.Close();
        // The wedge between its walls and the slope is boarded.
        NorseCoat board = wall.Stuff == NorseStuff.Round || wall.Stuff == NorseStuff.Logs || wall.Timbered ? c.Boards : wall;
        foreach (int q in (ReadOnlySpan<int>)[-1, 1])
        {
            float z = q > 0 ? z1 - 0.02f : z0 + 0.02f;
            if (!m.Far) NorseSkin(m, board.Material, board.Tint, new(0, 0, q), [new(inner, h, z), new(outer, h, z), new(inner, high, z)]);
        }
        float edge = outer + s * over, y = low - over * fall, along = Math.Min(over, 0.35f);
        if (m.Far)
        {
            NorseSkin(m, cover.Material, cover.Tint, Vector3.UnitY, [new(inner, high, z1), new(outer, h, z1), new(outer, h, z0), new(inner, high, z0)]);
            foreach (int q in (ReadOnlySpan<int>)[-1, 1]) NorseSkin(m, board.Material, board.Afar, new(0, 0, q), [new(inner, h, q > 0 ? z1 : z0), new(outer, h, q > 0 ? z1 : z0), new(inner, high, q > 0 ? z1 : z0)]);
            return;
        }
        NorseShell(m, cover, [[new(inner, high, z1 + along), new(edge, y, z1 + along), new(edge, y, z0 - along), new(inner, high, z0 - along)]], cover.Thick * 1.1f, h, board.Material, board.Afar);
    }

    /// <summary>What is built on to one side of a house that stands by itself.</summary>
    private enum NorseFlank { None, Shed, Stairs }

    /// <summary>
    /// A shed along the side of a house, or stairs up to a door on its first floor, with a gallery at their head and, if there
    /// is a floor above to hold it, a roof over that.
    /// </summary>
    /// <param name="wing">Which side: 1 right, -1 left.</param>
    /// <param name="ground">Height of the first floor.</param>
    private static void NorseBesides(Mason m, NorseHome c, NorseFrame b, NorseFlank what, float wing, float ground, bool roofed)
    {
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        float wall = wing > 0 ? b.X1 : b.X0;
        if (what == NorseFlank.Shed)
            NorseLeanTo(m, c, little, c.Boards, wall, wall + wing * 1.25f, b.Z0 + 0.5f, 2.6f, ground - 0.75f, ground - 0.12f, 0.2f, (s, w) => m.Far ? [] : s == 0 ? [c.Door(0, 0.75f, 1.6f) with { Fill = Fill.Boards, Frame = 0.09f }] : s == 2 ? [] : Row(2, w, c.Hatch(0.9f, 0.55f, 0.55f) with { Frame = 0.08f }));
        if (what != NorseFlank.Stairs) return;
        uint wood = c.Look.Post;
        using var _ = m.At(wall, 0, 0, wing * QuarterTurn);
        float foot = -wing * 3.4f, head = -wing * 0.5f, end = wing * 2.0f, x0 = Math.Min(head, end), x1 = Math.Max(head, end), y = ground + 0.02f;
        NorseStairs(m, foot, 0, head, y, 0.03f, 0.95f, wood, wood);
        NorseGallery(m, new Facade(Vector3.Zero, Vector3.UnitX), x0, x1, y, 0.98f, roofed ? ground + 2.1f : y + 0.98f, 0, 2, roofed ? NorseRail.Bars : NorseRail.Boards, wood, c.East ? c.Trim : wood, wing > 0 ? 2 : 1, c.East ? c.TrimWork : KitMaterial.Timber);
        if (roofed) NorseShell(m, little, [[new(x0 - 0.15f, ground + 2.6f, 0.01f), new(x1 + 0.15f, ground + 2.6f, 0.01f), new(x1 + 0.15f, ground + 2.06f, 1.15f), new(x0 - 0.15f, ground + 2.06f, 1.15f)]], little.Thick * 1.1f, ground + 2.08f, KitMaterial.Planks, wood);
    }

    /// <summary>An open tub with water in it.</summary>
    private static void NorseTub(Mason m, float x, float z, float r, float h, uint wood, uint fill)
    {
        if (m.Far) return;
        int sides = m.Pick(10, 6, 0);
        float level = m.Near ? h * 0.84f : h - 0.002f;
        m.Lathe(KitMaterial.Planks, wood, x, z, sides, m.Near ? [new(0.01f, 0.001f), new(r * 0.88f, 0), new(r, h), new(r - 0.05f, h), new(r - 0.06f, level - 0.02f)] : [new(0.01f, 0.001f), new(r * 0.88f, 0), new(r, h)]);
        m.Lathe(KitMaterial.Plaster, fill, x, z, sides, [new(m.Near ? r - 0.05f : r, level), new(0.01f, level)]);
        if (!m.Near) return;
        foreach (float t in (ReadOnlySpan<float>)[0.22f, 0.76f])
        {
            float y = h * t, w = r * (0.88f + 0.12f * t) + 0.008f;
            m.Lathe(KitMaterial.Iron, Wrought, x, z, sides, [new(w, y - 0.035f), new(w + 0.003f, y + 0.035f)]);
        }
    }

    /// <summary>A water butt high on four legs, with a spout that lets the water run down towards +z.</summary>
    private static void NorseCistern(Mason m, float x, float z, float up, float r, uint wood, uint shingle)
    {
        float leg = r * 0.82f, top = up + r * 1.35f;
        m.Lathe(KitMaterial.Planks, wood, x, z, m.Pick(10, 7, 5), m.Far ? [new(0.02f, up), new(r, up), new(r * 0.93f, top)] : [new(r, up), new(r * 0.93f, top)]);
        m.Lathe(KitMaterial.Slate, shingle, x, z, m.Pick(10, 7, 5), m.Far ? [new(0.02f, top - 0.08f), new(r * 1.15f, top - 0.08f), new(0.02f, top + r * 0.8f)] : [new(r * 1.15f, top - 0.08f), new(0.02f, top + r * 0.8f)]);
        if (m.Far) { m.Block(KitMaterial.Timber, Times(wood, 0.6f), x, 0, z, r, up, r, Sides.Bottom | Sides.Top); return; }
        m.Lathe(KitMaterial.Planks, Times(wood, 0.6f), x, z, m.Pick(10, 7, 5), [new(0.02f, top - 0.081f), new(r * 1.15f, top - 0.081f)]);
        m.Box(KitMaterial.Planks, Times(wood, 0.9f), new(x - r * 1.05f, up - 0.12f, z - r * 1.05f), new(x + r * 1.05f, up + 0.002f, z + r * 1.05f), Sides.None);
        foreach (int a in (ReadOnlySpan<int>)[-1, 1])
            foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, wood, new(x + a * leg * 1.12f, 0, z + b * leg * 1.12f), new(x + a * leg, up - 0.1f, z + b * leg), 0.17f, 0.17f, false);
        if (!m.Near) return;
        for (int s = 0; s < 4; s++)
            using (m.At(x, 0, z, s * QuarterTurn))
            {
                m.Beam(KitMaterial.Timber, wood, new(-leg * 1.08f, 0.5f, leg * 1.08f), new(leg * 1.02f, up - 0.4f, leg * 1.03f), 0.09f, 0.11f, false);
            }
        foreach (float t in (ReadOnlySpan<float>)[0.25f, 0.8f])
            m.Lathe(KitMaterial.Iron, Wrought, x, z, 10, [new(r * (1 - 0.07f * t) + 0.004f, up + (top - up) * t - 0.04f), new(r * (1 - 0.07f * t) + 0.007f, up + (top - up) * t + 0.04f)]);
        // The spout is a halved log, propped where it ends.
        Vector3 from = new(x, up + 0.18f, z + r * 0.85f), to = new(x, up * 0.62f, z + r + 1.35f);
        m.Beam(KitMaterial.Timber, Times(wood, 1.1f), from, to, 0.2f, 0.13f);
        m.Beam(KitMaterial.Timber, wood, new(x - 0.35f, 0, to.Z - 0.2f), new(x + 0.05f, to.Y - 0.02f, to.Z - 0.25f), 0.08f, 0.08f, false);
        m.Beam(KitMaterial.Timber, wood, new(x + 0.35f, 0, to.Z - 0.3f), new(x - 0.05f, to.Y - 0.02f, to.Z - 0.25f), 0.08f, 0.08f, false);
    }

    /// <summary>
    /// A bathhouse: low rooms of logs about a furnace, with louvres for the steam and a flue for every stove. It is a long house
    /// with a deep porch, a hall between aisles, a yard with a water butt, or two floors over an arcade.
    /// </summary>
    private static KitMesh NorseSteamHouse(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 5.5f, z0 = -6.45f;
        int kind = seed % 4;
        float side = (seed / 4 & 1) == 0 ? 1 : -1;
        uint wood = c.Look.Post, water = Rgb(0.46f, 0.60f, 0.62f);
        NorseHome logs = NorseLogged(c);
        NorseCover green = NorseGreen(c, rng), other = c.Roof with { Thick = c.Roof.Thick * 0.85f };
        NorseCoat stone = new(c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot.Stuff : NorseStuff.Rubble, c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot.Tint : c.Look.Stone, wood);
        Opening small = logs.Pane(0.6f, 0.6f) with { Y = 1.35f }, slot = c.Hatch(1.5f, 0.7f, 0.45f), round = new(0, 0.9f, 0.8f, 0.8f, Head.Circle) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.12f, Depth = 0.14f, Uprights = 1, Levels = 1 };
        void Vents(NorseFrame b, float size, params ReadOnlySpan<float> at)
        {
            foreach (float x in at) using (m.At(x, 0, (b.Z0 + b.Z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, size, c.Look);
        }
        float shut = 0, sign = 0, front = 5.1f;

        if (kind == 0)
        {
            // The roof comes down over a porch as long as the bathing rooms; the furnace has a house of stone at the end.
            float cut = side * 1.9f, wall = 2.75f;
            NorseFrame b = logs.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0, wall), hot = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, z0 - 0.02f, 3.9f);
            b.Skip = side > 0 ? Sides.Right : Sides.Left; hot.Limit = b.Limit = 7.9f;
            shut = (b.X0 + b.X1) / 2;
            b.Raise(2.75f, logs.Main, (s, w) => s == 0 ? [logs.Door(side * 1.7f, 1.15f, 2.05f), small with { X = -side * 0.2f }, small with { X = -side * 2.3f }] : Row(3, w, small));
            b.Close();
            b.Z1 = 5.0f;
            NorseSoffit(m, b.X0, b.X1, wall, b.Z1, b.Y, wood);
            b.Skip = Sides.None;
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.72f, 0.86f), green, logs.Boards, s => [slot with { Y = 1.0f }], 0, -1, 0.45f, 0.4f, 0.4f, 0.14f);
            for (int i = 0; i < 4 && !m.Far; i++) NorsePillar(m, b.X0 + 0.2f + (b.X1 - b.X0 - 0.4f) * i / 3, b.Z1 - 0.2f, 0, b.Y - 0.02f, 0.24f, c.East ? logs.TrimWork : KitMaterial.Timber, c.East ? logs.Trim : wood, c.East, wood, i == 0 ? 2 : i == 3 ? 1 : 3);
            hot.Raise(3.3f, stone, (s, w) => s == 0 ? [c.Door(-side * 0.7f, 1.1f, 2.05f, true), slot with { X = side * 1.0f, Y = 1.7f }] : s == (side > 0 ? 1 : 3) ? Row(3, w, slot) : []);
            hot.Skip = Sides.None;
            hot.Cover(false, hot.Width / 2 * Draw(rng, 1.15f, 1.4f), c.Roof, c.Main, s => [slot with { Y = 0.7f }], seed / 8 % 2 == 0 ? 0 : 0.5f, 0, 0.35f, 0.4f);
            if (seed / 8 % 2 == 0) NorseFinish(m, hot, c, 1 + seed / 4 % 3, 0.4f);
            hot.Stack((cut + side * hw) / 2 + side * 0.8f, -3.6f, 0.9f, 1.15f, c.FlueWork, c.Flue);
            hot.Stack((cut + side * hw) / 2 - side * 0.9f, -1.2f, 0.4f, 0.8f, c.FlueWork, c.Flue, true);
            Vents(b, 1.0f, shut - 2.1f, shut + 1.3f);
            using (m.At((cut + side * hw) / 2, 0, 0)) NorseLouvre(m, hot.Ridge - 0.06f, 1.2f, 1.1f, c.Look);
            NorseTub(m, -side * 4.4f, 3.75f, 0.62f, 0.75f, Rgb(0.9f, 0.76f, 0.6f), water);
            NorseBench(m, shut - side * 1.6f - 0.9f, shut - side * 1.6f + 0.9f, wall + 0.24f, wood);
            NorseWoodpile(m, (cut + side * hw) / 2 + side * 0.65f - 0.75f, (cut + side * hw) / 2 + side * 0.65f + 0.75f, 0, 3.92f, 1.4f, 0.55f);
            NorseTub(m, side * 3.0f, 5.5f, 0.5f, 0.6f, wood, water);
            sign = cut - side * 0.1f; front = 5.05f;
        }
        else if (kind == 1)
        {
            // A high hall that lets the steam out along its ridge, between two aisles.
            const float t = 2.75f;
            NorseFrame b = c.Frame(m, -t, t, z0, 5.0f);
            b.Limit = 7.9f;
            float low = 2.9f, clear = Draw(rng, 2.2f, 2.6f);
            b.Raise(low + 1.1f, stone, (s, w) => s == 0 ? [c.Door(0, 1.5f, 2.35f, true), small with { X = -1.75f, Y = 1.45f }, small with { X = 1.75f, Y = 1.45f }] : []);
            b.Raise(clear, c.Main, (s, w) => s == 0 ? [c.Pane(0.8f, 1.2f) with { X = -1.4f, Y = 0.7f }, c.Pane(0.8f, 1.2f) with { X = 1.4f, Y = 0.7f }] : s == 2 ? [] : Row(4, w, slot with { Y = 1.1f, W = 0.95f, H = 0.7f }), 0.3f);
            b.Cover(false, t * Draw(rng, 1.25f, 1.6f), c.Roof, c.Main, s => s == 0 ? [round] : [slot with { Y = 1 }], 0, 0, 0.4f, 0.45f);
            NorseFinish(m, b, c, 2 + seed / 4 % 2, 0.45f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float end = s == side ? 4.1f : 3.1f;
                NorseLeanTo(m, logs, green, logs.Main, s * t, s * hw, z0 + 0.4f + (s == side ? 0 : 1.2f), end, 2.45f, low + 1.1f, 0.4f, (q, w) => q == 0 ? [small with { X = 0 }] : q == 2 ? [] : Row(4, w, small));
                Chimney(m, s * 4.1f, s == side ? -3.2f : -1.4f, 2.2f, s == side ? 6.4f : 5.4f, 0.95f, 0.95f, c.FlueWork, c.Flue);
                NorseTub(m, s * 3.4f, end + 0.75f, 0.58f, 0.7f, Rgb(0.9f, 0.76f, 0.6f), water);
            }
            NorsePentice(m, c, other, -1.5f, 1.5f, 5.02f, 3.55f, 7.1f, 2.65f, 1);
            foreach (float z in (ReadOnlySpan<float>)[2.6f, -0.9f, -4.4f]) NorseLouvre(m, b.Ridge - 0.06f, z, 1.15f, c.Look);
            NorseWoodpile(m, side * 4.6f - 0.8f, side * 4.6f + 0.8f, 0, 4.15f, 1.2f, 0.5f);
            sign = 1.95f; front = 5.3f;
        }
        else if (kind == 2)
        {
            // Dressing room to the street, hot room across the back, and in the yard a butt that feeds the tubs.
            float cut = -side * 0.7f, back = -1.3f, mid = (cut - side * hw) / 2;
            NorseFrame hot = c.Frame(m, -hw, hw, z0, back), b = logs.Frame(m, side > 0 ? -hw + 0.01f : cut, side > 0 ? cut : hw - 0.01f, back, 4.9f);
            b.Skip = Sides.Back; b.Limit = 7.9f;
            hot.Raise(3.2f, stone, (s, w) => s == 0 ? [c.Door(side * 1.1f, 1.1f, 2.1f, true), slot with { X = side * 2.7f, Y = 1.7f }, slot with { X = side * 4.2f, Y = 1.7f }] : s == 2 ? Row(4, w, slot with { Y = 1.7f }) : Row(2, w, slot with { Y = 1.7f }));
            hot.Cover(true, hot.Deep / 2 * Draw(rng, 1.05f, 1.3f), c.Roof, c.Boards, s => [slot with { Y = 0.8f }], seed / 8 % 2 == 0 ? 0.5f : 0, -1, 0.4f, 0.4f);
            b.Raise(2.5f, logs.Main, (s, w) => s == 0 ? [logs.Door(side * 1.15f, 1.1f, 2.0f), small with { X = -side * 0.35f }, small with { X = -side * 1.6f }] : Row(3, w, small));
            if (c.East)
            {
                // Its upper floor reaches back to where the other roof is as high.
                b.Close();
                b.Z0 = back - 1.9f;
                b.Raise(2.3f, logs.Main, (s, w) => s == 0 ? Row(2, w, small with { Y = 0.9f, H = 0.8f, W = 0.7f }) : Row(2, w - 2.4f, small).Select(o => o with { X = o.X + (s == 1 ? -1.2f : 1.2f) }));
            }
            b.Close(); (b.Z0, b.Skip) = (z0 + 1.4f, Sides.None);
            b.Cover(false, b.Width / 2 * (c.East ? 1.2f : 0.95f), green, logs.Boards, s => s == 0 ? [slot with { Y = 0.6f }] : [], 0, 0, 0.4f, 0.75f, 0, 0.12f);
            NorseFinish(m, b, logs, 2, 0.75f);
            NorsePentice(m, c, other, side > 0 ? cut + 0.2f : -hw, side > 0 ? hw : cut - 0.2f, back + 0.02f, 3.05f, 1.2f, 2.35f, 3, 0);
            Vents(hot, 1.3f, side * 3.7f, side * 1.1f);
            Chimney(m, side * 4.9f, back - 1.0f, 1.8f, hot.Ridge + 0.7f, 1.0f, 1.0f, c.FlueWork, c.Flue);
            Chimney(m, side * 2.4f, z0 + 0.9f, 1.8f, hot.Ridge + 0.3f, 0.85f, 0.85f, c.FlueWork, c.Flue);
            using (m.At(mid, 0, 0)) NorseLouvre(m, b.Ridge - 0.06f, 1.6f, 0.95f, c.Look);
            NorseCistern(m, side * 3.9f, 3.1f, 2.7f, 0.95f, wood, c.Look.Shingle);
            NorseTub(m, side * 3.9f, 5.75f, 0.85f, 0.8f, Rgb(0.9f, 0.76f, 0.6f), water);
            NorseTub(m, side * 1.7f, 4.6f, 0.62f, 0.7f, wood, water);
            NorseWoodpile(m, side * 1.05f - 0.8f, side * 1.05f + 0.8f, 0, 1.3f, 1.0f, 0.5f);
            sign = side * 0.0f + mid + side * 1.95f; front = 4.95f;
        }
        else
        {
            // Two floors on an arcade: tubs and barbers below, benches and beds above, a great louvre over all.
            const float wall = 2.55f, z1 = 4.95f;
            bool arched = c.East || seed / 4 % 2 == 1;
            float ground = 3.35f;
            NorseFrame below = c.Frame(m, -hw, hw, z0, wall), b = c.Frame(m, -hw, hw, z0, z1);
            b.Limit = 7.9f; b.Y = ground;
            below.Raise(ground, stone, (s, w) => s == 0 ? [c.Door(side * 0.6f, 1.3f, 2.2f, true), c.Pane(0.8f, 1.1f) with { X = -side * 1.7f }, c.Pane(0.8f, 1.1f) with { X = side * 3.4f }, c.Door(-side * 4.0f, 1.0f, 2.05f)] : Row(3, w, slot with { Y = 1.8f }));
            below.Close();
            if (arched) NorseArches(m, hw, wall, z1, ground - 0.001f, 4, stone.Material, stone.Tint, c.Arch == Head.Pointed ? Head.Pointed : Head.Round, c.East ? c.TrimWork : KitMaterial.Ashlar, c.East ? c.Trim : c.Look.Dressed);
            else for (int i = 0; i < 5; i++) if (!m.Far) NorsePillar(m, -hw + 0.27f + (2 * hw - 0.54f) * i / 4, z1 - 0.27f, 0, ground - 0.25f, 0.32f, KitMaterial.Ashlar, c.Look.Dressed, true, wood, i == 0 ? 2 : i == 4 ? 1 : 3);
            if (!arched && !m.Far) m.Box(KitMaterial.Timber, wood, new(-hw + 0.02f, ground - 0.27f, z1 - 0.34f), new(hw - 0.02f, ground - 0.01f, z1 - 0.05f), Sides.Top, Vector3.UnitX);
            NorseSoffit(m, -hw, hw, wall, z1, ground + 0.003f, wood);
            b.Raise(2.7f, c.Main, (s, w) => s % 2 == 0 ? Row(5, w, c.Pane(0.8f, 1.15f, seed % 3 == 0)) : Row(4, w, c.Pane(0.7f, 1.0f)));
            float hip = seed / 8 % 2 == 0 ? 1 : 0.5f;
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.8f, 0.95f), c.Roof, c.Main, s => [slot with { Y = 1.2f }], hip, -1, 0.45f, 0.4f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) b.Dormer(s * 2.4f, 1.0f, 1.6f, 0.8f, 0.7f, c.Boards, other, [slot with { Y = 0.15f, W = 0.95f, H = 0.5f }], true);
            Vents(b, 1.7f, 0);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                Chimney(m, s * 3.1f, -2.6f, b.Y + 0.4f, b.Ridge + (s == side ? 0.5f : 0.1f), 0.95f, 0.95f, c.FlueWork, c.Flue);
                NorseTub(m, s * 4.55f, 3.75f, 0.6f, 0.75f, Rgb(0.9f, 0.76f, 0.6f), water);
            }
            NorseTub(m, -side * 1.4f, 5.7f, 0.55f, 0.7f, wood, water);
            sign = -side * 0.1f; front = z1;
        }
        NorseSign(m, sign, kind == 0 ? 2.65f : kind == 3 ? 3.2f : 2.75f, front, 1.0f, NorseEmblem.Tub, c.Trim, Rgb(0.78f, 0.44f, 0.24f));
        m.Anchor("torch", new(sign - side * 0.5f, 2.3f, front + 0.12f), Vector3.UnitZ);
        m.Mesh.Footprint = new(6, 7);
        return m.Mesh;
    }

    /// <summary>A foot of stone with a wide flat head, over which no mouse climbs.</summary>
    private static void NorseStaddle(Mason m, float x, float z, float h, uint stone)
    {
        m.Taper(KitMaterial.Rubble, stone, x, 0, z, 0.52f, 0.52f, 0.34f, 0.34f, h - 0.17f);
        m.Block(KitMaterial.Rubble, Times(stone, 1.05f), x, h - 0.17f, z, 0.78f, 0.17f, 0.78f, Sides.None);
    }

    /// <summary>
    /// A granary: a loft of logs on staddles whose upper floors stand out all round; a tall store on a stone foot with its
    /// hatches one over the other; two lofts one behind the other; or a brick or boarded gable under a roof with floors of its own.
    /// </summary>
    private static KitMesh NorseStorehouse(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 4.05f;
        int kind = seed % 4;
        float side = (seed / 4 & 1) == 0 ? 1 : -1, h = Draw(rng, 2.25f, 2.45f);
        uint wood = c.Look.Post;
        NorseHome logs = NorseLogged(c);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f }, green = NorseGreen(c, rng);
        Opening vent = c.Hatch(0.9f, 0.55f, 0.6f) with { Frame = 0.09f }, hatch = c.Hatch(0.12f, 1.2f, 1.75f), door = c.Door(0, 1.3f, 1.95f) with { Fill = Fill.Boards };
        NorseCoat stone = new(c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot.Stuff : NorseStuff.Rubble, c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot.Tint : c.Look.Stone, wood);

        // A floor on staddles, open to the wind below.
        void Legs(float x, float z0, float z1, float up, int along)
        {
            if (m.Far) { m.Box(KitMaterial.Rubble, Times(c.Look.Stone, 0.45f), new(-x + 0.5f, 0, z0 + 0.5f), new(x - 0.5f, up, z1 - 0.4f), Sides.Top | Sides.Bottom); return; }
            for (int i = 0; i <= along; i++)
                foreach (int s in (ReadOnlySpan<int>)[-1, 0, 1])
                    if (s != 0 || i == along || m.Near && i == 0) NorseStaddle(m, s * (x - 0.35f), z0 + 0.38f + (z1 - z0 - 0.76f) * i / along, up - 0.015f, c.Look.Stone);
            float w = m.Middle ? 0.05f : 0;
            m.Quad(KitMaterial.Planks, Times(wood, 0.6f), new(w - x, up + 0.006f, z0 + w), new(x - w, up + 0.006f, z0 + w), new(x - w, up + 0.006f, z1 - w), new(w - x, up + 0.006f, z1 - w), Vector3.UnitZ);
        }
        void Steps(float x, float z, float up)
        {
            // They stop short of the sill, so that nothing walks in from the ground.
            for (int i = 0; i < (m.Near ? 2 : 0); i++) m.Block(KitMaterial.Rubble, Times(c.Look.Stone, 1 - i * 0.05f), x, 0, z + 0.62f - i * 0.36f, 1.4f - i * 0.12f, up * (0.32f + i * 0.32f), 0.4f);
        }

        if (kind is 0 or 2)
        {
            float up = Draw(rng, 0.7f, 0.85f), z1 = kind == 0 ? 6.5f : 6.7f, z0 = kind == 0 ? -7.4f : 0.6f, x = kind == 0 ? 3.15f : 2.9f;
            bool hall = kind == 0;
            if (!hall)
            {
                // The older loft behind it, low and turned the other way, and a bridge from floor to floor.
                NorseFrame old = c.Frame(m, -hw, hw, -7.9f, -1.9f);
                old.Raise(1.0f, stone);
                old.Raise(2.6f, c.Boards, (s, w) => s == 0 ? [hatch with { X = side * 2.9f }] : Row(3, w, vent));
                old.Cover(true, old.Deep / 2 * Draw(rng, 0.95f, 1.15f), little, c.Boards, s => [vent with { Y = 0.8f }], 0.4f, -1, 0.4f, 0.4f);
                m.Box(KitMaterial.Planks, wood, new(-0.6f, up + 2.32f, -1.95f), new(0.6f, up + 2.46f, 0.7f), Sides.Front | Sides.Back);
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) if (m.Near) m.Beam(KitMaterial.Timber, wood, new(s * 0.55f, up + 3.35f, -1.9f), new(s * 0.55f, up + 3.35f, 0.2f), 0.09f, 0.09f, false);
            }
            Legs(x, z0, z1, up, hall ? 4 : 2);
            NorseFrame b = logs.Frame(m, -x, x, z0, z1);
            b.Limit = 9.3f; b.Y = up;
            b.Raise(2.3f, logs.Main, (s, w) => s == 0 ? [door with { X = -side * 0.4f, Y = 0.02f, Tint = c.Leaf }] : s == 2 ? [] : Row(hall ? 4 : 2, w, vent with { Y = 1.2f }));
            Steps(-side * 0.4f, z1, up);
            b.Cap(true);
            bool gallery = seed / 4 % 2 == 0;
            b.Reach(0.75f, gallery ? 0.3f : 0.85f, wood, hall ? 0.6f : 0.3f);
            NorseCoat loft = c.East && c.Main.Stuff == NorseStuff.Round ? c.Main : c.Boards;
            int floors = hall && loft.Stuff != NorseStuff.Round ? 2 + NorseDeal(seed, 7, 2) : 2;
            for (int k = 0; k < floors; k++)
            {
                int f = k;
                b.Raise(k == 0 ? h : h * 0.92f, loft, (s, w) => s == 0 ? [hatch with { X = f == 0 && gallery ? side * 0.9f : 0 }, vent with { X = -w * 0.33f }, vent with { X = w * 0.33f }] : s == 2 ? Row(2, w, vent) : Row(hall ? loft.Stuff == NorseStuff.Round ? 4 : 5 : 3, w, vent), k == 1 && gallery ? 0.74f : 0);
            }
            float rise = b.Width / 2 * Draw(rng, 1.0f, 1.3f), over = 0.95f;
            b.Cover(false, rise, hall ? c.Roof : green, c.Boards, s => s == 0 ? [hatch with { Y = 0.35f, W = 1.0f, H = 1.4f }] : [vent], 0, 0, 0.45f, over, 0, 0.16f);
            NorseFinish(m, b, c, 2 + seed / 4 % 2, over);
            NorseHoist(m, b.Y + 2.1f, b.Z1, 1.2f, wood, c.Look.Shingle, false);
            if (gallery) NorseGallery(m, new Facade(new(0, 0, b.Z1 - 0.74f), Vector3.UnitX), -b.Width / 2 + 0.012f, b.Width / 2 - 0.012f, up + 2.448f, 0.72f, up + 2.3f + h, up + 2.31f, 4, c.East ? NorseRail.Carved : seed % 8 == 0 ? NorseRail.Crosses : NorseRail.Bars, wood, c.East ? logs.Trim : wood, 3, c.East ? logs.TrimWork : KitMaterial.Timber);
        }
        else if (kind == 1)
        {
            // A tall store on a foot of stone.
            NorseFrame b = c.Frame(m, -hw, hw, -8.1f, 7.6f);
            b.Limit = 9.3f; b.Crown = SlavicPeak.None;
            int floors = c.Main.Stuff == NorseStuff.Round ? 2 : 2 + NorseDeal(seed, 7, 2);
            b.Raise(2.6f, stone, (s, w) => s == 0 ? [door with { X = -side * 1.4f, W = 1.7f, H = 2.1f, Head = Head.Round, Fill = Fill.Door }, vent with { X = side * 1.0f, Y = 1.3f }, vent with { X = side * 2.6f, Y = 1.3f }] : Row(s == 2 ? 2 : 5, w, vent with { Y = 1.4f }));
            for (int k = 0; k < floors; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? [hatch, vent with { X = -w * 0.34f }, vent with { X = w * 0.34f }] : Row(s == 2 ? 2 : c.Main.Stuff == NorseStuff.Round ? 4 : 5, w, vent), k == 0 ? 0.35f : 0);
            b.Cover(false, hw * Draw(rng, 1.05f, 1.3f), c.Roof, c.Main, s => [hatch with { Y = 0.35f }, vent with { X = -2.1f, Y = 0.5f }, vent with { X = 2.1f, Y = 0.5f }], 0.42f, 0.42f, 0.35f, 0.4f);
            NorseHoist(m, b.Y + 2.5f, b.Z1, 1.3f, wood, c.Look.Shingle, true);
            foreach (float z in (ReadOnlySpan<float>)[3.2f, -3.4f]) NorseLouvre(m, b.Ridge - 0.06f, z, 1.0f, c.Look);
        }
        else
        {
            // Most of its floors are in the roof, each with its row of hatches.
            NorseHome d = c.East ? SlavicBricked(c, rng, seed / 4 % 2 == 0 ? SlavicPeak.Stepped : SlavicPeak.Raked) : c;
            NorseFrame b = d.Frame(m, -hw, hw, -8.1f, 7.7f);
            b.Limit = 9.3f; b.Pinnacles = seed / 8 % 2 == 0;
            b.Raise(3.0f, d.East && d.Main.Stuff == NorseStuff.Brick ? d.Main : stone, (s, w) => s == 0 ? [door with { W = 2.0f, H = 2.3f, Head = d.Arch == Head.Pointed ? Head.Pointed : Head.Round, Fill = Fill.Door, FrameMaterial = d.TrimWork, FrameTint = d.Trim }, vent with { X = -2.6f, Y = 1.4f }, vent with { X = 2.6f, Y = 1.4f }] : Row(s == 2 ? 3 : 5, w, vent with { Y = 1.4f }));
            b.Raise(h, d.Main, (s, w) => s == 0 ? [hatch, vent with { X = -2.4f }, vent with { X = 2.4f }] : Row(s == 2 ? 3 : 5, w, vent));
            float rise = hw * Draw(rng, 1.7f, 1.95f);
            b.Cover(false, rise, c.Roof, d.Main, s => [hatch with { Y = 0.3f }, vent with { X = -2.2f, Y = 0.6f }, vent with { X = 2.2f, Y = 0.6f }, vent with { X = -0.75f, Y = 3.2f }, vent with { X = 0.75f, Y = 3.2f }], 0, 0, 0.4f, 0.35f);
            if (!d.East) NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.35f);
            NorseHoist(m, b.Y + 2.45f, b.Z1, 1.25f, wood, c.Look.Shingle, true);
            // The slopes look to the sides, so the hatches in them are set in a turned house.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                using (m.At(0, 0, -0.2f, s * QuarterTurn))
                {
                    var turned = new NorseFrame(m, -7.9f, 7.9f, -hw, hw) { Trim = c.Trim, TrimWork = c.TrimWork, Look = c.Carve };
                    turned.Lean(b);
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < 4 - row; i++) turned.Dormer((i - (3 - row) / 2f) * 3.6f, 0.75f + row * 1.55f, 1.3f, 0.7f, 0.5f, c.Boards, little, [vent with { Y = 0.12f, W = 0.7f, H = 0.45f }], true);
                }
        }
        if (kind is 1 or 3) for (int i = 0; i < 3; i++) NorseSack(m, side * (2.0f + i * 0.55f), 0, 8.15f + i % 2 * 0.2f, 0.3f, Rgb(0.95f, 0.86f, 0.68f));
        m.Anchor("torch", new(kind is 1 ? side * 0.1f : side * 1.5f, 2.7f, kind is 0 or 2 ? 7.4f : 7.75f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.5f, 8.5f);
        return m.Mesh;
    }

    private static KitMesh NorseBathhouse(int seed, int lod)
    {
        var rng = new Rng(seed * 277 + 61);
        return NorseSteamHouse(new Mason("norse bathhouse", seed, lod), seed, rng, NorseHome.Of(seed, 15, rng));
    }

    private static KitMesh NorseGranary(int seed, int lod)
    {
        var rng = new Rng(seed * 281 + 67);
        return NorseStorehouse(new Mason("norse granary", seed, lod), seed, rng, NorseHome.Of(seed, 16, rng));
    }
}
