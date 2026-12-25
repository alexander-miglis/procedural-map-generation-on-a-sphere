// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Long low buildings of a northern town: rooms for its old people, and stalls for its horses. The Slavs build them on the same plans.
public static partial class Architecture
{
    /// <summary>A turret astride a ridge, open above, with a bell in it.</summary>
    /// <param name="foot">Where its boarded foot begins, inside the roof; <paramref name="shown"/> is where the ridge lets it go.</param>
    private static void NorseBellcote(Mason m, NorseHome c, float x, float z, float foot, float shown, float half, float point)
    {
        float sill = shown + 0.45f, top = sill + half * 2.5f;
        uint skin = c.East ? c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint : c.Look.Shingle;
        KitMaterial cover = c.East && !c.Roof.Soft ? c.Roof.Material : KitMaterial.Slate;
        using var _ = m.At(x, 0, z);
        NorseCoat board = c.Boards;
        if (m.Far) m.Block(board.Material, Times(board.Tint, 0.7f), 0, foot, 0, 2 * half, top - foot, 2 * half, Sides.Top | Sides.Bottom);
        else
        {
            m.Block(board.Material, board.Tint, 0, foot, 0, 2 * half, sill - foot, 2 * half, Sides.Bottom);
            if (m.Middle) m.Block(KitMaterial.Timber, Times(c.Look.Post, 0.45f), 0, sill, 0, 1.7f * half, top - sill, 1.7f * half, Sides.Top | Sides.Bottom);
            else
            {
                m.Block(KitMaterial.Timber, c.Trim, 0, sill - 0.05f, 0, 2 * half + 0.16f, 0.1f, 2 * half + 0.16f, Sides.None);
                foreach (int a in (ReadOnlySpan<int>)[-1, 1]) foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                    m.Beam(KitMaterial.Timber, c.Look.Post, new(a * (half - 0.08f), sill, b * (half - 0.08f)), new(a * (half - 0.08f), top + 0.05f, b * (half - 0.08f)), 0.15f, 0.15f, false);
                m.Quad(KitMaterial.Planks, Times(c.Look.Post, 0.6f), new(-half, top - 0.05f, -half), new(half, top - 0.05f, -half), new(half, top - 0.05f, half), new(-half, top - 0.05f, half));
                NorseBell(m, 0, sill + half * 0.7f, 0, half * 0.52f, c.Look.Post);
                m.Lathe(KitMaterial.Iron, Rgb(0.3f, 0.24f, 0.18f), 0, 0, 9, [new(0.01f, sill + half * 0.7f), new(half * 0.45f, sill + half * 0.7f)]);
            }
        }
        if (c.East)
        {
            float tip = SlavicSpire(m, 0, top, 0, 4, half, point, 0.22f, new(cover, skin), 0, false, true);
            SlavicCross(m, 0, tip - 0.1f, 0, 0.9f);
        }
        else
        {
            m.Hip(cover, skin, 2 * half, 2 * half, top, point, 0.24f, 0.08f, point * 0.12f);
            NorseVane(m, top + point, 0.55f, c.Look);
        }
    }

    /// <summary>
    /// An almshouse: a row of rooms with a door each, a bench before them, and at one end or in the middle a small chapel
    /// with its bell. Some have a covered walk along the doors, some windows in the roof.
    /// </summary>
    private static KitMesh NorseAlmsrow(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 9.5f, z0 = -3.55f;
        int kind = seed % 4;
        float side = (seed / 4 & 1) == 0 ? 1 : -1, h = Draw(rng, 2.5f, 2.7f), z1 = 2.75f, wide = Draw(rng, 4.3f, 4.8f), pitch = Draw(rng, 0.95f, 1.2f);
        uint wood = c.Look.Post;
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        Opening pane = c.Pane(0.75f, 0.9f, seed / 4 % 2 == 0) with { Y = 1.05f }, small = c.Pane(0.6f, 0.75f) with { Y = 1.15f };
        Head holy = c.Arch == Head.Flat ? Head.Round : c.Arch;
        Opening light = new(0, 1.3f, 0.7f, 1.7f, holy) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.13f, Depth = 0.16f, Uprights = 1, Levels = 1 }, eye = light with { Head = Head.Circle, Y = 0.8f, W = 0.95f, H = 0.95f };
        NorseCoat stone = new(c.East ? NorseStuff.Brick : NorseStuff.Rubble, c.East ? c.Main.Stuff == NorseStuff.Brick ? c.Main.Tint : c.Flue : c.Look.Stone, wood);
        if (c.East && c.FlueWork != KitMaterial.Brick) stone = new(NorseStuff.Plaster, c.Flue, wood);

        // Doors stand in pairs, so that two rooms share a chimney.
        List<Opening> Rooms(int n, float w)
        {
            var open = new List<Opening>();
            for (int i = 0; i < n; i++)
            {
                float mid = -w / 2 + w * (i + 0.5f) / n, way = i % 2 == 0 ? 1 : -1;
                open.Add(c.Door(mid + way * w / n * 0.27f, 0.92f, 1.95f) with { Tint = i % 3 == 1 ? Mix(c.Leaf, wood, 0.6f) : c.Leaf });
                open.Add(pane with { X = mid - way * w / n * 0.2f });
            }
            return open;
        }
        void Seats(NorseFrame b, int n, float z)
        {
            // Between one pair of doors and the next.
            float w = b.Width / n;
            for (int i = 0; i + 1 < n; i += 2) NorseBench(m, b.X0 + w * i + 0.15f, b.X0 + w * i + w * 0.55f, z + 0.24f, wood);
        }
        void Flues(NorseFrame b, int n, float set)
        {
            for (int i = 0; i < n; i++) b.Stack(b.X0 + b.Width * (i + 0.5f) / n, (b.Z0 + b.Z1) / 2 - set, 0.45f - i % 2 * 0.15f, 0.72f, c.FlueWork, c.Flue, i % 2 == 1);
        }
        // Its ridge runs on into the higher roof beside it.
        void Into(NorseFrame b, float x)
        {
            if (b.Skip == Sides.Right) b.X1 = x; else b.X0 = x;
            b.Close();
            b.Skip = Sides.None;
        }
        float cut = side * (hw - wide), front = z1, shrine = side * (hw - wide / 2);

        if (kind is 0 or 1)
        {
            // The chapel stands across the end of the row, its gable to the street.
            float hip = seed / 8 % 2 == 0 ? 0 : 0.45f;
            bool walk = kind == 1;
            float wall = walk ? 1.55f : z1;
            NorseFrame b = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0, wall), holyrood = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, -3.97f, 3.55f);
            b.Skip = side > 0 ? Sides.Right : Sides.Left;
            b.Raise(h, walk || c.Main.Stuff == NorseStuff.Round ? c.Main : c.Foot, (s, w) => s == 0 ? Rooms(5, w) : s == 2 ? Row(5, w, small) : Row(2, w, small));
            if (walk) { b.Close(); b.Z1 = 3.12f; NorseSoffit(m, b.X0, b.X1, wall, b.Z1, h, wood); }
            float a = b.X0, e = b.X1;
            Into(b, shrine);
            b.Cover(true, b.Deep / 2 * pitch * (walk ? 0.85f : 1), c.Roof, c.Boards, s => [small with { Y = 0.5f }], side < 0 ? hip : 0, side > 0 ? hip : 0, 0.4f, 0.35f);
            (b.X0, b.X1) = (a, e);
            if (walk && !m.Far)
            {
                m.Box(KitMaterial.Timber, wood, new(b.X0 + 0.02f, h - 0.25f, b.Z1 - 0.3f), new(b.X1 - 0.02f, h - 0.012f, b.Z1 - 0.06f), Sides.Top, Vector3.UnitX);
                for (int i = 0; i < 6; i++) NorsePillar(m, b.X0 + 0.2f + (b.Width - 0.4f) * i / 5, b.Z1 - 0.18f, 0, h - 0.24f, 0.2f, c.East ? c.TrimWork : KitMaterial.Timber, c.East ? c.Trim : wood, c.East, wood, i == 0 ? 2 : i == 5 ? 1 : 3);
            }
            Flues(b, 3, 0.7f);
            Seats(b, 5, wall);
            holyrood.Crown = c.East && c.Crown == SlavicPeak.None ? SlavicPeak.Keel : c.Crown; holyrood.Limit = 4.9f;
            NorseCoat nave = !c.East ? seed / 4 % 2 == 0 ? c.Main : stone : c.Main.Stuff == NorseStuff.Round ? c.Main : stone;
            holyrood.Raise(h + 0.8f, nave, (s, w) => s == 0 ? [c.Door(0, 1.15f, 2.15f, true) with { Landmark = true }] : s == 2 || s != (side > 0 ? 1 : 3) ? [] : Row(2, w, light with { Y = 1.15f }));
            holyrood.Skip = Sides.None;
            holyrood.Cover(false, wide / 2 * Draw(rng, 1.45f, 1.7f), little with { Material = c.Roof.Soft ? KitMaterial.Slate : c.Roof.Material, Tint = c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint }, nave.Stuff == NorseStuff.Round ? c.Boards : nave, s => s == 0 ? [eye] : [], 0, 0, 0.35f, 0.4f);
            if (c.East) SlavicTowel(m, holyrood, c, 0.4f); else NorseFinial(m, holyrood, c, 2 + seed / 4 % 2, 0.4f);
            NorseBellcote(m, c, shrine, -0.9f, holyrood.Ridge - 1.1f, holyrood.Ridge, 0.55f, c.East ? 1.9f : 1.5f);
            front = 3.55f;
        }
        else if (kind == 2)
        {
            // The chapel in the middle, and on either side a wing by another builder.
            const float t = 2.2f;
            float at = side * 1.1f;
            NorseFrame nave = c.Frame(m, at - t, at + t, -3.97f, 3.5f), a = c.Frame(m, side > 0 ? -hw : at + t, side > 0 ? at - t : hw, z0, z1);
            NorseHome other = NorseLogged(c);
            NorseFrame e = other.Frame(m, side > 0 ? at + t : -hw, side > 0 ? hw : at - t, z0 + 0.3f, z1 - 0.35f);
            a.Skip = side > 0 ? Sides.Right : Sides.Left; e.Skip = side > 0 ? Sides.Left : Sides.Right;
            a.Raise(h + 0.2f, c.Foot, (s, w) => s == 0 ? Rooms(3, w) : s == 2 ? Row(3, w, small) : [small]);
            Vector4 ends = new(a.X0, a.X1, e.X0, e.X1);
            Into(a, at);
            a.Cover(true, a.Deep / 2 * pitch, c.Roof, c.Boards, s => [small with { Y = 0.6f }], side < 0 ? 0.4f : 0, side > 0 ? 0.4f : 0, 0.35f, 0.35f);
            e.Raise(h - 0.15f, other.Main, (s, w) => s == 0 ? Rooms(2, w).Select(o => o.Fill == Fill.Glass ? o with { Shutters = 0 } : o) : s == 2 ? Row(2, w, small) : [small]);
            Into(e, at);
            e.Cover(true, e.Deep / 2 * pitch * 0.92f, little with { Tint = Times(c.Roof.Tint, 0.86f) }, other.Boards, s => [small with { Y = 0.5f }], 0, -1, 0.4f, 0.4f, 0, 0.1f);
            (a.X0, a.X1, e.X0, e.X1) = (ends.X, ends.Y, ends.Z, ends.W);
            Flues(a, 2, 0.6f); Flues(e, 1, 0.6f);
            Seats(a, 3, a.Z1); Seats(e, 2, e.Z1);
            nave.Crown = c.East && c.Crown == SlavicPeak.None ? SlavicPeak.Stepped : c.Crown; nave.Limit = 4.9f;
            nave.Raise(h + 1.1f, stone, (s, w) => s == 0 ? [c.Door(0, 1.2f, 2.2f, true) with { Landmark = true }] : []);
            nave.Cover(false, t * Draw(rng, 1.4f, 1.65f), little, c.East ? stone : c.Boards, s => s == 0 ? [eye] : [], 0, 0, 0.35f, 0.4f);
            if (!c.East) NorseFinial(m, nave, c, 3 - seed / 4 % 2, 0.4f);
            NorseBellcote(m, c, at, 1.3f, nave.Ridge - 1.1f, nave.Ridge, 0.55f, c.East ? 2.0f : 1.6f);
            shrine = at; front = 3.5f;
        }
        else
        {
            // One long roof with a window for every room; the chapel is its last bay, and shows a gable and a tall light.
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
            float row = 2 * hw - wide, mid = -side * wide / 2;
            NorseCoat low = c.Main.Stuff is NorseStuff.Boards or NorseStuff.Painted ? stone : c.Main;
            b.Raise(h, low, (s, w) => s == 0 ? [.. Rooms(5, row - 0.3f).Select(o => o with { X = o.X + mid }), c.Door(shrine, 1.15f, 2.1f, true)] : s == 2 ? Row(6, w, small) : s == (side > 0 ? 1 : 3) ? [light with { Y = 0.7f, H = 1.6f }] : Row(2, w, small));
            float rise = b.Deep / 2 * Draw(rng, 1.15f, 1.35f);
            b.Cover(true, rise, c.Roof, c.Main, s => s == (side > 0 ? 1 : 3) ? [eye] : [small with { Y = 0.5f }, small with { Y = 2.0f, W = 0.5f, H = 0.6f }], 0, -1, 0.4f, 0.35f);
            for (int i = 0; i < 4; i++) b.Dormer(mid - row / 2 + row * (i + 0.6f) / 4.2f, 0.45f, 1.35f, 1.0f, 0.7f, c.Main.Stuff == NorseStuff.Round ? c.Boards : c.Main, little, [c.Pane(0.7f, 0.75f) with { Y = 0.16f }], (i + seed / 4) % 3 == 1);
            b.Dormer(shrine, 0, 3.0f, 0.7f, 2.0f, c.Main.Stuff == NorseStuff.Round ? c.Boards : c.Main, little, [eye with { Y = 0.45f }], false, 0.35f);
            for (int i = 0; i < 3; i++) b.Stack(mid - row / 2 + row * (i + 0.42f) / 3, (b.Z0 + b.Z1) / 2 - 0.6f, 0.5f - i % 2 * 0.2f, 0.75f, c.FlueWork, c.Flue, i == 1);
            NorseBellcote(m, c, side * (hw - 1.1f), (b.Z0 + b.Z1) / 2, b.Ridge - 1.0f, b.Ridge, 0.6f, c.East ? 2.2f : 1.7f);
            for (int i = 0; i < 2; i++) NorseBench(m, mid - row * 0.29f + i * row * 0.4f - 0.9f, mid - row * 0.29f + i * row * 0.4f + 0.9f, z1 + 0.24f, wood);
        }
        NorseCask(m, -side * (hw - 0.45f), 0, (kind == 1 ? 1.55f : z1) + 0.42f, 0.32f, 0.9f, wood);
        m.Anchor("torch", new(shrine + side * 1.0f, 2.3f, front + 0.12f), Vector3.UnitZ);
        m.Mesh.Footprint = new(10, 4);
        return m.Mesh;
    }

    /// <summary>The lower half of a stable door, shut, with straw behind it, and the upper half swung back against the wall.</summary>
    /// <param name="swung">Which way the upper half hangs, or 0 if it is not to be seen.</param>
    private static void NorseHalfDoor(Mason m, Facade f, float x, float w, float h, uint leaf, uint wood, int swung)
    {
        if (m.Far) return;
        float l = x - w / 2 + 0.012f, r = x + w / 2 - 0.012f;
        if (m.Middle) { m.Quad(KitMaterial.Planks, leaf, f.At(l, 0.03f, -0.1f), f.At(r, 0.03f, -0.1f), f.At(r, 1.2f, -0.1f), f.At(l, 1.2f, -0.1f)); return; }
        m.Slab(f, KitMaterial.Planks, leaf, l, r, 0.04f, 1.2f, -0.09f, default, -0.15f);
        foreach (float y in (ReadOnlySpan<float>)[0.25f, 0.98f]) m.Quad(KitMaterial.Timber, wood, f.At(l + 0.03f, y - 0.06f, -0.082f), f.At(r - 0.03f, y - 0.06f, -0.082f), f.At(r - 0.03f, y + 0.06f, -0.082f), f.At(l + 0.03f, y + 0.06f, -0.082f), f.Right);
        m.Quad(KitMaterial.Thatch, Rgb(1, 0.86f, 0.52f), f.At(l, 0.95f, -0.2f), f.At(r, 0.95f, -0.2f), f.At(r - 0.1f, 1.38f, -0.4f), f.At(l + 0.25f, 1.52f, -0.4f));
        if (swung == 0) return;
        float a = x + swung * (w / 2 + 0.16f), b = a + swung * w * 0.94f;
        m.Slab(f, KitMaterial.Planks, leaf, Math.Min(a, b), Math.Max(a, b), 1.22f, h - 0.03f, 0.13f, default, 0.06f);
        foreach (float y in (ReadOnlySpan<float>)[1.38f, h - 0.2f]) m.Quad(KitMaterial.Timber, wood, f.At(Math.Min(a, b) + 0.03f, y - 0.05f, 0.136f), f.At(Math.Max(a, b) - 0.03f, y - 0.05f, 0.136f), f.At(Math.Max(a, b) - 0.03f, y + 0.05f, 0.136f), f.At(Math.Min(a, b) + 0.03f, y + 0.05f, 0.136f), f.Right);
    }

    /// <summary>A rail to tie horses to.</summary>
    private static void NorseHitch(Mason m, float x0, float x1, float z, uint wood)
    {
        if (m.Far) return;
        m.Beam(KitMaterial.Timber, wood, new(x0, 1.0f, z), new(x1, 1.0f, z), 0.12f, 0.12f);
        int n = Math.Max(1, (int)MathF.Round((x1 - x0) / 1.9f));
        for (int i = 0; i <= n; i++) if (m.Near || i % n == 0) m.Beam(KitMaterial.Timber, wood, new(x0 + 0.12f + (x1 - x0 - 0.24f) * i / n, 0, z), new(x0 + 0.12f + (x1 - x0 - 0.24f) * i / n, 0.96f, z), 0.13f, 0.13f, false);
    }

    private static void NorseHay(Mason m, float x, float y, float z, float r, float h)
    {
        if (m.Far) return;
        m.Lathe(KitMaterial.Thatch, Rgb(1, 0.86f, 0.52f), x, z, m.Pick(8, 5, 0), m.Near ? [new(r, y), new(r * 0.9f, y + h * 0.35f), new(r * 0.55f, y + h * 0.8f), new(0.02f, y + h)] : [new(r, y), new(r * 0.75f, y + h * 0.6f), new(0.02f, y + h)]);
    }

    /// <summary>
    /// Stables: half doors in a row below a loft for the hay. By the seed under one long roof with a hoist in its gable, on
    /// both sides of a gatehouse, before the groom's house, or open to the yard between posts.
    /// </summary>
    private static KitMesh NorseMews(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 8.05f, z0 = -4.05f;
        int kind = seed % 4;
        float side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.75f, 2.95f), pitch = Draw(rng, 0.85f, 1.1f);
        uint wood = c.Look.Post, water = Rgb(0.42f, 0.52f, 0.56f);
        // The poorer half of them has sods or straw above it.
        NorseCover main = (seed + seed / 4) % 2 != 0 ? c.Roof : c.East ? new(KitMaterial.Thatch, Reed(rng), 0.24f, wood) : NorseGreen(c, rng), little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        NorseCoat board = c.Boards;
        Opening stall = new(0, 0, 1.25f, 2.2f, Head.Flat, Fill.Dark) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.13f, Depth = 0.45f };
        Opening hatch = c.Hatch(0.1f, 1.2f, 1.6f), vent = c.Hatch(0.35f, 0.6f, 0.6f) with { Frame = 0.09f }, small = c.Pane(0.6f, 0.6f) with { Y = 1.5f }, pane = c.Pane(0.8f, 1.05f);
        void Halves(NorseFrame b, List<Opening> doors)
        {
            Facade f = b.Side(0);
            int i = 0;
            // The upper leaf is seen where there is wall enough for it.
            bool room = b.Width / doors.Count > 2.75f;
            foreach (Opening o in doors) NorseHalfDoor(m, f, o.X, o.W, o.H, i % 3 == 2 ? Mix(c.Leaf, wood, 0.5f) : c.Leaf, wood, !room || i++ % 2 != 0 ? 0 : i == doors.Count ? -1 : 1);
        }
        float yard = 1.6f, trough = 0;

        if (kind == 0)
        {
            // One long roof; hay goes in through a gable over the doors.
            NorseFrame b = c.Frame(m, -hw, hw, z0, yard);
            b.Limit = 5.4f;
            List<Opening> doors = [.. Row(5, 2 * hw, stall)];
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? doors : s == 2 ? Row(5, w, small) : Row(2, w, small));
            Halves(b, doors);
            b.Raise(1.35f, board, (s, w) => s == 0 ? Row(4, w, vent).Where(o => MathF.Abs(o.X - side * 2.0f) > 1.9f) : s == 2 ? [] : Row(2, w, vent), 0.4f);
            b.Cover(true, b.Deep / 2 * pitch * 1.1f, main, board, s => [hatch with { Y = 0.4f, W = 1.0f, H = seed / 8 % 2 == 0 ? 1.4f : 0.8f }], seed / 8 % 2 == 0 ? 0 : 0.45f, -1, 0.45f, 0.4f);
            b.Dormer(side * 2.0f, 0, 3.0f, 0.75f, 1.8f, board, little, [hatch], false, 0.4f);
            using (m.At(side * 2.0f, 0, 0)) NorseHoist(m, b.Y + 2.15f, b.Z1, 1.3f, wood, c.Look.Shingle, false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) using (m.At(s * 4.6f, 0, (b.Z0 + b.Z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 0.9f, c.Look);
            NorseHay(m, side * 2.0f, 0, 3.6f, 1.1f, 1.0f);
            trough = -side * 4.2f;
        }
        else if (kind == 1)
        {
            // A gatehouse with rooms over the way in, and the stalls to its left and right.
            const float t = 2.35f;
            float at = side * 0.9f;
            NorseFrame gate = c.Frame(m, at - t, at + t, z0 - 0.32f, 3.1f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                NorseFrame b = c.Frame(m, s > 0 ? at + t : -hw, s > 0 ? hw : at - t, z0 + 0.2f, yard);
                b.Skip = s > 0 ? Sides.Left : Sides.Right; b.Limit = 5.4f;
                List<Opening> doors = [.. Row(b.Width > 6 ? 3 : 2, b.Width, stall)];
                b.Raise(ground, c.Foot, (q, w) => q == 0 ? doors : q == 2 ? Row(2, w, small) : Row(2, w, small));
                Halves(b, doors);
                b.Raise(0.7f, board);
                float a = b.X0, e = b.X1, hip = s == side ? 0 : 0.5f;
                b.Close();
                if (s > 0) b.X0 = at + 0.4f; else b.X1 = at - 0.4f;
                b.Skip = Sides.None;
                b.Cover(true, b.Deep / 2 * pitch, main, board, q => [vent with { Y = 0.5f, W = 0.9f, H = 0.7f }], s > 0 ? hip : 0, s < 0 ? hip : 0, 0.45f, 0.35f);
                (b.X0, b.X1) = (a, e);
                b.Dormer((b.X0 + b.X1) / 2, 0.35f, 1.6f, 0.95f, 0.8f, board, little, [vent with { Y = 0.12f, W = 0.95f, H = 0.7f }], s == side);
            }
            gate.Limit = 5.4f; gate.Pinnacles = seed / 8 % 2 == 0;
            gate.Raise(ground + 0.45f, c.Foot, (s, w) => s == 0 ? [new Opening(0, 0, 2.7f, 2.75f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.22f, Depth = 2.4f, Landmark = true }] : []);
            NorseGateway(m, at, 3.1f, 2.7f, 2.75f, 2.4f, c.Leaf);
            m.Anchor("door", new(at, 0, 0.8f), Vector3.UnitZ);
            gate.Raise(2.5f, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == 2 ? [pane] : [pane with { Shutters = 0 }], c.Main.Stuff == NorseStuff.Brick ? 0 : 0.3f);
            gate.Cover(false, t * Draw(rng, 1.3f, 1.6f), c.Roof, c.Main, s => s == 0 ? [hatch with { Y = 0.35f, W = 1.0f, H = 1.45f }] : [small with { Y = 0.7f }], 0, 0, 0.35f, 0.4f);
            NorseFinish(m, gate, c, 1 + seed / 4 % 3, 0.4f);
            gate.Stack(at + side * 1.1f, -2.0f, 0.5f, 0.75f, c.FlueWork, c.Flue);
            using (m.At(at, 0, 0)) NorseSign(m, -t + 0.3f, ground + 0.2f, 3.1f, 1.0f, NorseEmblem.Horseshoe, c.Trim, c.Look.Trim);
            NorseHay(m, at - side * 4.3f, 0, 3.4f, 0.95f, 0.9f);
            trough = at + side * 4.4f;
        }
        else if (kind == 2)
        {
            // The groom lives at the end of the row, and a pentice keeps the rain off the doors.
            float cut = side * 3.9f;
            NorseFrame b = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0, 0.75f), home = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, z0 - 0.42f, 3.3f);
            b.Skip = side > 0 ? Sides.Right : Sides.Left; home.Limit = 5.4f;
            List<Opening> doors = [.. Row(4, b.Width, stall)];
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? doors : s == 2 ? Row(4, w, small) : Row(2, w, small));
            Halves(b, doors);
            b.Raise(1.6f, board, (s, w) => s == 0 ? [hatch with { X = -side * 1.6f, Y = 0.2f, H = 1.2f }, vent with { X = side * 1.4f }, vent with { X = side * 4.0f }] : s == 2 ? [] : Row(2, w, vent));
            float a = b.X0, e = b.X1;
            b.Close();
            if (side > 0) b.X1 = (cut + hw) / 2; else b.X0 = (cut - hw) / 2 - 0.05f;
            b.Skip = Sides.None;
            b.Cover(true, b.Deep / 2 * pitch * 1.15f, main, board, s => [vent with { Y = 0.7f, W = 0.8f, H = 0.8f }], 0, -1, 0.4f, 0.4f, 0, 0.14f);
            (b.X0, b.X1) = (a, e);
            NorsePentice(m, c, little, b.X0, b.X1 - 0.004f, 0.77f, ground + 0.12f, 3.0f, 2.25f, 4, 0);
            home.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(-side * 0.95f, 1.0f, 2.05f, true), pane with { X = side * 0.75f, Shutters = 0 }] : s == 2 ? [small] : s == (side > 0 ? 1 : 3) ? Row(3, w, small) : []);
            for (int k = 0; k < (c.Main.Stuff == NorseStuff.Round ? 1 : 1 + seed / 8 % 2); k++) home.Raise(2.4f, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == 2 ? [pane] : s == (side > 0 ? 1 : 3) ? Row(3, w, pane) : [], k == 0 && c.Main.Stuff != NorseStuff.Brick ? 0.3f : 0);
            home.Skip = Sides.None;
            home.Cover(false, home.Width / 2 * Draw(rng, 1.3f, 1.6f), c.Roof, c.Main, s => [pane with { Y = 0.5f, W = 0.7f, H = 0.95f, Shutters = 0 }], 0, 0, 0.35f, 0.4f);
            NorseFinish(m, home, c, 1 + seed / 4 % 3, 0.4f);
            home.Stack((home.X0 + home.X1) / 2 - side * 0.7f, -1.6f, 0.6f, 0.85f, c.FlueWork, c.Flue);
            NorseSign(m, cut + side * 0.3f, ground - 0.1f, 3.3f, 1.0f, NorseEmblem.Horseshoe, c.Trim, c.Look.Trim);
            NorseHay(m, -side * 7.0f, 0, 3.75f, 0.8f, 0.75f);
            trough = -side * 1.4f; yard = 2.2f;
        }
        else
        {
            // Open between its posts, a manger along the back, and the hay above on a floor that stands out.
            const float back = -1.1f;
            float tack = side * 4.2f, a = side > 0 ? -hw : tack, e = side > 0 ? tack : hw;
            yard = 2.0f;
            NorseFrame low = c.Frame(m, -hw, hw, z0, back), room = c.Frame(m, side > 0 ? tack : -hw, side > 0 ? hw : tack, back, yard), b = c.Frame(m, -hw, hw, z0, yard);
            low.Raise(ground, c.Foot, (s, w) => s == 2 ? Row(4, w, small) : s == 0 ? [] : [small], bare: true);
            low.Close();
            room.Skip = Sides.Back;
            room.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(side * 0.95f, 1.0f, 2.0f), pane with { X = -side * 0.75f, Shutters = 0 }] : []);
            room.Close();
            if (m.Far) m.Box(KitMaterial.Planks, Rgb(0.3f, 0.27f, 0.24f), new(a + 0.01f, 0, back), new(e - 0.01f, ground, yard - 0.02f), Sides.Top | Sides.Bottom | Sides.Back);
            NorseSoffit(m, a, e, back, yard, ground, wood);
            if (!m.Far)
            {
                m.Box(KitMaterial.Timber, wood, new(a + 0.02f, ground - 0.27f, yard - 0.3f), new(e - 0.02f, ground - 0.012f, yard - 0.06f), Sides.Top, Vector3.UnitX);
                for (int i = 0; i <= 4; i++)
                {
                    float x = Math.Clamp(a + (e - a) * i / 4, a + 0.16f, e - 0.16f);
                    NorsePillar(m, x, yard - 0.195f, 0, ground - 0.262f, 0.24f, KitMaterial.Timber, wood, false, wood, i == 0 ? 2 : i == 4 ? 1 : 3);
                    if (i is > 0 and < 4 && m.Near) m.Box(KitMaterial.Planks, Times(wood, 1.15f), new(x - 0.05f, 0.25f, back), new(x + 0.05f, 1.35f, yard - 0.34f), Sides.Back, Vector3.UnitZ);
                }
                m.Quad(KitMaterial.Thatch, Rgb(0.9f, 0.76f, 0.46f), new(a + 0.05f, 0.03f, yard - 0.35f), new(e - 0.05f, 0.03f, yard - 0.35f), new(e - 0.05f, 0.03f, back), new(a + 0.05f, 0.03f, back));
                m.Box(KitMaterial.Planks, wood, new(a + 0.02f, 0.62f, back), new(e - 0.02f, 0.98f, back + 0.45f), Sides.Back | Sides.Top, Vector3.UnitX);
                m.Quad(KitMaterial.Thatch, Rgb(1, 0.86f, 0.52f), new(a + 0.02f, 0.94f, back + 0.45f), new(e - 0.02f, 0.94f, back + 0.45f), new(e - 0.02f, 1.3f, back + 0.02f), new(a + 0.02f, 1.3f, back + 0.02f));
                foreach (int s in (ReadOnlySpan<int>)[-1, 1]) { float x = s < 0 ? a + 0.024f : e - 0.024f; NorseSkin(m, KitMaterial.Thatch, Rgb(0.9f, 0.76f, 0.46f), new(s, 0, 0), [new(x, 0.94f, back + 0.45f), new(x, 0.94f, back + 0.02f), new(x, 1.3f, back + 0.02f)]); }
            }
            b.Y = ground;
            b.Raise(1.5f, board, (s, w) => s == 0 ? [hatch with { X = -side * 1.8f, H = 1.35f }, .. Row(5, w, vent).Where(o => MathF.Abs(o.X + side * 1.8f) > 1.2f)] : s == 2 ? [] : Row(2, w, vent), 0.45f);
            b.Cover(true, b.Deep / 2 * pitch, main, board, s => [hatch with { Y = 0.35f, W = 0.9f, H = seed / 8 % 2 == 0 ? 0.7f : 1.35f }], seed / 8 % 2 == 0 ? 0.5f : 0, -1, 0.45f, 0.4f);
            for (int i = 0; i < 2; i++) b.Dormer((i * 2 - 1) * 3.6f, 0.9f, 1.7f, 0.85f, 0.8f, board, little, [vent with { Y = 0.14f, W = 1.0f, H = 0.6f }], (seed / 4 + i) % 2 == 0);
            b.Stack(side * 6.0f, -2.2f, 0.4f, 0.75f, c.FlueWork, c.Flue);
            NorseHay(m, -side * 1.8f, 0, 3.85f, 0.75f, 0.7f);
            trough = -side * 5.4f;
        }
        NorseTrough(m, trough - 1.1f, trough + 1.1f, 3.9f, wood, water);
        NorseHitch(m, trough + (trough > 0 ? -4.6f : 1.6f), trough + (trough > 0 ? -1.6f : 4.6f), 4.05f, wood);
        m.Anchor("torch", new(side * 0.4f, 2.45f, yard + 0.12f), Vector3.UnitZ);
        m.Mesh.Footprint = new(8.5f, 4.5f);
        return m.Mesh;
    }

    private static KitMesh NorseAlmshouse(int seed, int lod)
    {
        var rng = new Rng(seed * 307 + 79);
        return NorseAlmsrow(new Mason("norse almshouse", seed, lod), seed, rng, NorseHome.Of(seed, 17, rng));
    }

    private static KitMesh NorseStables(int seed, int lod)
    {
        var rng = new Rng(seed * 311 + 83);
        return NorseMews(new Mason("norse stables", seed, lod), seed, rng, NorseHome.Of(seed, 18, rng));
    }
}
