// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What stands where a northern town thins out: cottages, farmers' houses and barns.
public static partial class Architecture
{
    /// <summary>
    /// A cottage: a low house along the lane with a window in its roof, a gable with a lean-to beside it, a house behind a
    /// pentice where the work is done, or one under a half hipped roof with a porch before its door.
    /// </summary>
    private static KitMesh NorseCroft(Mason m, int seed, Rng rng, NorseHome c)
    {
        int kind = seed % 4, more = seed / 4;
        if ((more + kind) % 3 == 1) c = NorseLogged(c);
        else if (more % 2 == 0) c = c.Poor(seed, rng);
        c = c with { Crown = SlavicPeak.None, Arch = Head.Flat, Carve = c.Carve with { Plain = true, Thick = 0.4f } };
        float side = (more & 1) == 0 ? 1 : -1, h = Draw(rng, 2.2f, 2.45f), pitch = Draw(rng, 0.95f, 1.2f);
        uint wood = c.Look.Post;
        // Every other one has the roof of the country and not of the town.
        NorseCover cover = (more + seed) % 2 == 0 ? c.Roof : c.East ? new(KitMaterial.Thatch, Reed(rng), 0.24f, wood) : NorseGreen(c, rng), little = cover with { Thick = cover.Thick * 0.8f };
        NorseCoat gable = c.Main.Stuff is NorseStuff.Round or NorseStuff.Logs ? c.Boards : c.Main;
        Opening pane = c.Pane(0.75f, 0.9f, seed % 3 == 0) with { Y = 0.9f }, small = c.Pane(0.5f, 0.6f) with { Y = 1.05f };
        float door = 0, front = 2.0f;
        if (kind == 0)
        {
            NorseFrame b = c.Frame(m, -3.15f, 3.15f, -2.45f, front);
            door = side * 0.4f;
            b.Raise(h, c.Main, (s, w) => s == 0 ? [c.Door(door, 0.95f, 1.85f), pane with { X = side * 2.05f }, pane with { X = -side * 1.7f, W = 1.05f, Shutters = 0, Uprights = 2 }] : s == 2 ? [small] : [small with { X = 0.6f }]);
            b.Cover(true, b.Deep / 2 * pitch, cover, gable, s => [small with { Y = 0.7f }], more % 3 == 2 ? 0.45f : 0, -1, 0.42f, 0.32f);
            b.Dormer(-side * 1.35f, 0.5f, 1.4f, 0.95f, 0.65f, gable, little, [small with { Y = 0.2f }], more % 2 == 0);
            b.Stack(side * 2.0f, (b.Z0 + b.Z1) / 2 - 0.35f, 0.5f, 0.7f, c.FlueWork, c.Flue);
            NorseWoodpile(m, -side * 2.4f - 0.6f, -side * 2.4f + 0.6f, 0, front + 0.02f, 0.75f, 0.42f);
        }
        else if (kind == 1)
        {
            float cut = side * 1.2f;
            front = 2.35f;
            NorseFrame b = c.Frame(m, side > 0 ? -3.2f : cut, side > 0 ? cut : 3.2f, -2.45f, front);
            door = -side * 1.9f;
            float mid = (b.X0 + b.X1) / 2;
            b.Raise(h + 0.75f, c.Main, (s, w) => s == 0 ? [c.Door(door - mid, 0.95f, 1.85f), pane with { X = side * 0.95f }] : s == 2 ? [small] : s == (side > 0 ? 3 : 1) ? Row(2, w, small) : []);
            b.Cover(false, b.Width / 2 * pitch * 1.15f, cover, gable, s => s == 0 ? [c.Hatch(0.25f, 0.8f, 1.1f)] : [small with { Y = 0.5f }], more % 3 == 2 ? 0.4f : 0, -1, 0.3f, 0.35f, 0, more % 3 == 2 ? 0 : 0.1f);
            if (more % 3 != 2) NorseFinish(m, b, c, 1, 0.35f);
            b.Stack(mid - side * 0.8f, -0.9f, 0.5f, 0.7f, c.FlueWork, c.Flue);
            NorseLeanTo(m, c, little, c.Boards, cut, side * 3.2f, -2.1f, 1.45f, 1.75f, h + 0.45f, 0.22f, (s, w) => s == 0 && !m.Far ? [c.Hatch(0.02f, 0.9f, 1.55f)] : []);
            NorseCask(m, side * 2.75f, 0, 1.85f, 0.28f, 0.75f, wood);
        }
        else if (kind == 2)
        {
            front = 1.0f;
            NorseFrame b = c.Frame(m, -3.15f, 3.15f, -2.45f, front);
            door = -side * 0.9f;
            b.Raise(h, c.Main, (s, w) => s == 0 ? [c.Door(door, 0.95f, 1.85f), pane with { X = side * 0.75f, Shutters = 0 }, pane with { X = side * 2.2f, Shutters = 0 }] : s == 2 ? [small] : [small]);
            b.Raise(0.75f, gable, bare: true);
            b.Cover(true, b.Deep / 2 * pitch * 1.1f, cover, gable, s => [small with { Y = 0.5f }], 0, -1, 0.3f, 0.32f, 0, 0.08f);
            NorsePentice(m, c, little, -3.13f, 3.13f, front - 0.04f, h + 0.42f, 2.95f, 1.98f, 3);
            NorseWoodpile(m, -side * 2.35f - 0.65f, -side * 2.35f + 0.65f, 0, front + 0.02f, 1.15f, 0.45f);
            NorseBench(m, side * 1.45f - 0.8f, side * 1.45f + 0.8f, front + 0.3f, wood);
            b.Stack(side * 1.9f, b.Z0 + 1.2f, 0.5f, 0.7f, c.FlueWork, c.Flue);
        }
        else
        {
            front = 1.75f;
            NorseFrame b = c.Frame(m, -3.15f, 3.15f, -2.45f, front);
            door = side * 1.5f;
            b.Raise(0.35f, new(NorseStuff.Rubble, c.Look.Stone, wood), bare: true);
            NorseBed(m, b, c.Look.Stone);
            b.Raise(h, c.Main, (s, w) => s == 0 ? [c.Door(door, 0.95f, 1.85f) with { Y = 0.02f }, pane with { X = -side * 0.4f }, pane with { X = -side * 2.0f }] : s == 2 ? [small] : [small with { X = 0.5f }]);
            b.Cover(true, b.Deep / 2 * pitch * 1.1f, cover, gable, s => [small with { Y = 0.45f }], 0.5f, -1, 0.4f, 0.34f);
            if (c.East) SlavicPorch(m, door, front, 0.35f, 1.5f, 1.1f, 1.95f, c.Carve with { Plain = false }, more % 2 == 0);
            else if (!m.Far) using (m.At(door, 0.02f, front)) NorsePorch(m, 1.6f, 1.0f, 2.3f, 0.9f, c.Look with { Trim = c.Trim }, 0, false);
            if (m.Near && !c.East) m.Block(KitMaterial.Rubble, c.Look.Stone, door, 0, front + 0.32f, 1.1f, 0.33f, 0.62f);
            b.Stack(-side * 1.2f, b.Z0 + 1.5f, 0.5f, 0.75f, c.FlueWork, c.Flue);
        }
        m.Mesh.Footprint = new(3.5f, 2.75f);
        return m.Mesh;
    }

    /// <summary>The top of a stone foot, which shows where the logs on it lie behind its edge.</summary>
    private static void NorseBed(Mason m, NorseFrame b, uint stone)
    {
        if (!m.Far) m.Quad(KitMaterial.Rubble, stone, new(b.X0, b.Y - 0.002f, b.Z1), new(b.X1, b.Y - 0.002f, b.Z1), new(b.X1, b.Y - 0.002f, b.Z0), new(b.X0, b.Y - 0.002f, b.Z0));
    }

    /// <summary>
    /// A farmer's house: the byre under a lower roof at its end, a tall gable before a low range, a house with a hay gable over
    /// its door, or a floor that stands out over logs all round and has a gallery to the yard.
    /// </summary>
    private static KitMesh NorseSteading(Mason m, int seed, Rng rng, NorseHome c)
    {
        int kind = seed % 4, more = seed / 4;
        NorseHome logs = NorseLogged(c);
        logs = logs with { Carve = logs.Carve with { Plain = true, Thick = 0.42f } };
        c = c with { Crown = SlavicPeak.None, Arch = Head.Flat, Carve = logs.Carve };
        float side = (more & 1) == 0 ? 1 : -1, h = Draw(rng, 2.4f, 2.6f), pitch = Draw(rng, 0.85f, 1.1f), hw = 5.15f;
        uint wood = c.Look.Post;
        NorseCover rural = c.East ? new(KitMaterial.Thatch, Reed(rng), 0.24f, wood) : NorseGreen(c, rng), cover = more % 2 == 0 ? c.Roof : rural, little = cover with { Thick = cover.Thick * 0.8f };
        NorseCoat board = c.Boards;
        Opening pane = c.Pane(0.85f, 1.05f, seed % 3 == 1), small = c.Pane(0.55f, 0.65f) with { Y = 1.1f }, hatch = c.Hatch(0.2f, 1.0f, 1.4f), barn = c.Hatch(0.02f, 1.9f, 2.0f);
        if (kind == 0)
        {
            float cut = side * 0.9f;
            NorseFrame b = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, -2.95f, 2.6f), byre = logs.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, -2.6f, 2.2f);
            float mid = (b.X0 + b.X1) / 2;
            b.Raise(h, c.Foot, (s, w) => s == 0 ? [c.Door(side * 1.7f, 1.0f, 1.95f), pane with { X = side * 0.1f, Shutters = 0 }, pane with { X = -side * 1.7f, Shutters = 0 }] : s == 2 ? Row(2, w, small) : s == (side > 0 ? 3 : 1) ? Row(2, w, small) : []);
            b.Raise(1.15f, c.Main, (s, w) => s == 0 ? Row(3, w, small with { Y = 0.25f, H = 0.6f, W = 0.7f }) : [], c.Main.Stuff == NorseStuff.Brick ? 0 : 0.25f);
            byre.Skip = side > 0 ? Sides.Left : Sides.Right;
            byre.Raise(h - 0.2f, logs.Main, (s, w) => s == 0 ? [barn with { X = -side * 0.4f }] : s == 2 ? [small] : [small with { Y = 1.3f }]);
            byre.Close();
            float a = byre.X0, e = byre.X1;
            if (side > 0) byre.X0 = cut - 0.6f; else byre.X1 = cut + 0.6f;
            byre.Skip = Sides.None;
            byre.Cover(true, byre.Deep / 2 * 0.85f, more % 2 == 0 ? rural : little, board, s => [small with { Y = 0.7f }], 0, -1, 0.38f, 0.3f);
            (byre.X0, byre.X1) = (a, e);
            b.Cover(true, b.Deep / 2 * pitch, cover, c.Main, s => [small with { Y = 0.9f }], more % 3 == 1 ? 0.4f : 0, -1, 0.4f, 0.24f);
            b.Stack(mid + side * 0.6f, -0.5f, 0.6f, 0.85f, c.FlueWork, c.Flue);
            NorseHay(m, side * 3.4f, 0, 2.9f, 0.7f, 0.7f);
            NorseBench(m, mid - 0.4f - side, mid + 0.9f - side, 2.95f, wood);
        }
        else if (kind == 1)
        {
            float cut = side * 0.95f;
            NorseFrame b = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, -2.9f, 2.85f), low = logs.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, -2.6f, 1.7f);
            low.Skip = side > 0 ? Sides.Right : Sides.Left;
            low.Raise(h, logs.Main, (s, w) => s == 0 ? [c.Door(side * 1.5f, 1.0f, 1.9f), pane with { X = -side * 0.1f, Shutters = 0 }, pane with { X = -side * 1.7f, Shutters = 0 }] : s == 2 ? Row(2, w, small) : [small]);
            low.Close();
            float a = low.X0, e = low.X1;
            if (side > 0) low.X1 = (cut + hw) / 2; else low.X0 = (cut - hw) / 2;
            low.Skip = Sides.None;
            low.Cover(true, low.Deep / 2 * pitch, cover, board, s => [small with { Y = 0.6f }], 0, -1, 0.42f, 0.3f);
            (low.X0, low.X1) = (a, e);
            low.Dormer((a + e) / 2 - side * 0.3f, 0.5f, 1.5f, 0.95f, 0.7f, board, little, [small with { Y = 0.2f }], more % 2 == 0);
            b.Raise(h, c.Foot, (s, w) => s == 0 ? [c.Door(0, 1.5f, 2.05f) with { Fill = Fill.Boards }] : s == 2 ? [small] : s == (side > 0 ? 1 : 3) ? Row(2, w, small) : []);
            b.Raise(h * 0.95f, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == 2 ? [small] : s == (side > 0 ? 1 : 3) ? Row(2, w, small) : [], c.Main.Stuff == NorseStuff.Brick ? 0 : 0.3f);
            b.Cover(false, b.Width / 2 * pitch * 1.25f, cover, c.Main, s => s == 0 ? [hatch] : [small with { Y = 0.5f }], 0, -1, 0.22f, 0.35f, 0, 0.08f);
            NorseFinish(m, b, c, 1 + more % 3, 0.35f);
            low.Stack((a + e) / 2 - side * 1.1f, low.Z0 + 1.6f, 0.7f, 0.8f, c.FlueWork, c.Flue);
            NorseWoodpile(m, -side * 3.0f - 0.9f, -side * 3.0f + 0.9f, 0, 1.72f, 0.8f, 0.45f);
        }
        else if (kind == 2)
        {
            NorseFrame b = c.Frame(m, -hw, hw, -2.95f, 2.15f);
            float door = side * 0.7f;
            b.Limit = 4.1f;
            b.Raise(0.35f, new(NorseStuff.Rubble, c.Look.Stone, wood), bare: true);
            NorseBed(m, b, c.Look.Stone);
            b.Raise(h, c.Main, (s, w) => s == 0 ? [c.Door(door, 1.05f, 2.0f) with { Y = 0.02f }, pane with { X = door + side * 1.9f }, pane with { X = door + side * 3.4f }, pane with { X = door - side * 1.9f }, pane with { X = door - side * 3.7f }] : s == 2 ? Row(3, w, small) : Row(2, w, small));
            b.Cover(true, b.Deep / 2 * pitch * 1.15f, cover, c.Main, s => [small with { Y = 0.9f }], more % 3 == 0 ? 0.45f : 0, -1, 0.42f, 0.3f);
            b.Dormer(door, 0, 2.7f, 1.2f, 1.6f, board, little, [hatch with { Y = 0.12f }], false, 0.4f);
            using (m.At(door, 0, 0)) NorseHoist(m, b.Y + 2.0f, b.Z1, 1.1f, wood, c.Look.Shingle, false);
            b.Dormer(door - side * 3.2f, 0.6f, 1.4f, 0.95f, 0.7f, board, little, [small with { Y = 0.18f }], more % 2 == 0);
            for (int i = 0; i < (m.Near ? 2 : 0); i++) m.Block(KitMaterial.Rubble, c.Look.Stone, door, 0, b.Z1 + 0.42f - i * 0.2f, 1.7f - i * 0.2f, 0.16f * (i + 1), 0.6f - i * 0.1f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) b.Stack(s * 3.7f, -1.0f, s == side ? 0.6f : 0.4f, 0.8f, c.FlueWork, c.Flue, s != side);
            NorseBench(m, door - side * 2.8f - 0.9f, door - side * 2.8f + 0.9f, b.Z1 + 0.3f, wood);
        }
        else
        {
            NorseFrame b = logs.Frame(m, -hw + 0.45f, hw - 0.45f, -2.5f, 1.75f);
            b.Limit = 4.1f;
            b.Raise(h, logs.Main, (s, w) => s == 0 ? [c.Door(side * 0.6f, 1.05f, 1.9f), barn with { X = side * 3.0f, W = 1.6f }, pane with { X = -side * 1.4f, Shutters = 0 }, pane with { X = -side * 3.2f, Shutters = 0 }] : s == 2 ? Row(2, w, small) : [small]);
            b.Cap(true);
            b.Reach(0.4f, 0.3f, wood, 0.35f);
            float deck = b.Y;
            NorseCoat upper = c.Main.Stuff == NorseStuff.Brick ? board : c.Main;
            b.Raise(h * 0.95f, upper, (s, w) => s == 0 ? [c.Door(side * 0.6f, 0.95f, 1.85f) with { Y = 0.17f, Fill = Fill.Boards }, pane with { X = -side * 1.4f, Shutters = 0, H = 0.95f, Y = 1.05f }, pane with { X = -side * 3.3f, Shutters = 0, H = 0.95f, Y = 1.05f }, pane with { X = side * 2.9f, Shutters = 0, H = 0.95f, Y = 1.05f }] : s == 2 ? Row(3, w, small) : [pane with { Shutters = 0 }]);
            float slope = pitch * 0.9f;
            b.Cover(true, b.Deep / 2 * slope, cover, upper.Stuff == NorseStuff.Round ? board : upper, s => [small with { Y = 0.6f }], more % 3 == 1 ? 0.45f : 0, -1, 1.2f, 0.26f);
            NorseGallery(m, b.Side(0), 0.02f - b.Width / 2, b.Width / 2 - 0.02f, deck + 0.165f, 0.98f, b.Y - 0.86f * slope + 0.05f, 0, 4, c.East ? NorseRail.Carved : more % 2 == 0 ? NorseRail.Bars : NorseRail.Crosses, wood, c.East ? c.Trim : wood, 3, c.East ? c.TrimWork : KitMaterial.Timber);
            b.Stack(-side * 1.6f, -1.0f, 0.6f, 0.85f, c.FlueWork, c.Flue);
            NorseWoodpile(m, -side * 2.3f - 0.8f, -side * 2.3f + 0.8f, 0, 1.78f, 0.8f, 0.45f);
        }
        m.Mesh.Footprint = new(5.5f, 3.25f);
        return m.Mesh;
    }

    /// <summary>
    /// A barn: boards with a gabled porch for the wagon, a threshing floor between two cribs of logs, stone under a great hipped
    /// roof, or a tall nave with a low aisle on either side.
    /// </summary>
    private static KitMesh NorseFieldBarn(Mason m, int seed, Rng rng, NorseHome c)
    {
        int kind = seed % 4, more = seed / 4;
        const float hw = 6.6f;
        float side = (more & 1) == 0 ? 1 : -1, pitch = Draw(rng, 0.9f, 1.15f);
        uint wood = c.Look.Post;
        NorseHome logs = NorseLogged(c);
        logs = logs with { Carve = logs.Carve with { Plain = true, Thick = 0.46f } };
        c = c with { Crown = SlavicPeak.None, Arch = Head.Flat };
        NorseCover rural = c.East ? new(KitMaterial.Thatch, Reed(rng), 0.26f, wood) : NorseGreen(c, rng), cover = more % 2 == 0 ? rural : c.Roof, little = cover with { Thick = cover.Thick * 0.8f };
        // Boards go grey here, for nobody paints a barn but the rich.
        NorseCoat board = new(NorseStuff.Boards, more % 3 == 2 && !c.East ? c.Boards.Tint : Choose(rng, [Rgb(0.95f, 0.86f, 0.76f), Rgb(0.74f, 0.60f, 0.48f), Rgb(0.86f, 0.70f, 0.54f)]), wood), stone = new(NorseStuff.Rubble, c.Look.Stone, wood);
        NorseHome plain = c with { Trim = wood, TrimWork = KitMaterial.Timber, Leaf = Times(wood, 1.25f) };
        Opening gate = plain.Door(0, 2.9f, 2.8f) with { Frame = 0.2f, Landmark = true }, slit = plain.Hatch(1.5f, 0.5f, 0.55f) with { Frame = 0.09f }, hatch = plain.Hatch(0.2f, 1.2f, 1.4f);
        if (kind == 0)
        {
            NorseFrame b = plain.Frame(m, -hw, hw, -3.8f, 2.1f), porch = plain.Frame(m, side * 1.2f - 2.1f, side * 1.2f + 2.1f, -0.6f, 3.75f);
            b.Raise(0.55f, stone, bare: true);
            b.Raise(2.75f, board, (s, w) => s == 0 ? [slit with { X = -side * 3.0f }, slit with { X = -side * 5.2f }, slit with { X = side * 5.0f }] : Row(s == 2 ? 4 : 2, w, slit));
            float rise = b.Deep / 2 * pitch * 1.1f;
            b.Cover(true, rise, cover, board, s => [hatch], more % 3 == 1 ? 0.45f : 0, -1, 0.42f, 0.3f);
            porch.Skip = Sides.Back;
            porch.Raise(3.35f, board, (s, w) => s == 0 ? [gate] : []);
            porch.Close();
            porch.Skip = Sides.None;
            porch.Cover(false, Math.Min(2.1f * pitch * 1.1f, rise - 0.6f), little, board, s => s == 0 ? [hatch with { Y = 0.3f, W = 0.9f, H = 0.9f }] : [], 0, 0, 0.3f, 0.35f);
            for (int i = 0; i < 2; i++) using (m.At(-side * 1.6f - side * i * 2.9f, 0, (b.Z0 + b.Z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 0.9f, c.Look);
        }
        else if (kind == 1)
        {
            const float bay = 1.95f;
            float up = Draw(rng, 2.7f, 3.0f), at = side * 0.6f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                NorseFrame crib = logs.Frame(m, s < 0 ? -hw + 0.3f : at + bay, s < 0 ? at - bay : hw - 0.3f, -3.4f, 2.9f);
                crib.Raise(up, logs.Main, (q, w) => q == 0 ? [plain.Hatch(0.6f, 0.8f, 1.2f)] : q == (s > 0 ? 1 : 3) ? [slit] : []);
                crib.Close();
            }
            // The floor between them, behind doors that a wagon goes through.
            var f = new Facade(new(at, 0, 2.4f), Vector3.UnitX);
            m.Wall(f, 2 * bay + 0.2f, up, [gate with { H = up - 0.3f, Landmark = true }], board.Material, board.Tint, false);
            m.Wall(new(new(at, 0, -3.0f), -Vector3.UnitX), 2 * bay + 0.2f, up, [], board.Material, board.Tint, false);
            NorseFrame b = plain.Frame(m, -hw, hw, -3.7f, 3.2f);
            b.Y = up;
            m.Quad(KitMaterial.Planks, Times(wood, 0.7f), new(-hw, up, -3.7f), new(hw, up, -3.7f), new(hw, up, 3.2f), new(-hw, up, 3.2f), Vector3.UnitZ);
            b.Raise(1.35f, board, (s, w) => s == 0 ? [hatch with { X = at, Y = 0.05f, H = 1.1f }, .. Row(5, w, slit with { Y = 0.4f }).Where(o => MathF.Abs(o.X - at) > 1.3f)] : Row(2, w, slit with { Y = 0.4f }));
            b.Cover(true, b.Deep / 2 * pitch, cover, board, s => [hatch], more % 3 == 0 ? 0.4f : 0, -1, 0.42f, 0.3f);
            NorseHay(m, at - side * 3.4f, 0, 3.7f, 0.7f, 0.65f);
        }
        else if (kind == 2)
        {
            NorseCover great = more % 3 == 0 ? c.Roof : rural;
            little = great with { Thick = great.Thick * 0.8f };
            NorseFrame b = plain.Frame(m, -hw, hw, -3.8f, 3.3f);
            b.Raise(2.3f, stone, (s, w) => s == 0 ? [gate with { X = side * 1.3f, H = 2.25f }, slit with { X = -side * 2.2f, Y = 1.2f }, slit with { X = -side * 4.6f, Y = 1.2f }, slit with { X = side * 4.9f, Y = 1.2f }] : Row(s == 2 ? 4 : 2, w, slit with { Y = 1.2f }));
            b.Cover(true, b.Deep / 2 * pitch * 1.25f, great, board, null, 1, 1, 0.45f);
            b.Dormer(side * 1.3f, 0, 3.9f, 1.05f, 1.9f, board, little, [hatch with { Y = 0.25f, H = 1.1f }], false, 0.45f);
            b.Dormer(-side * 3.0f, 0.8f, 1.6f, 0.7f, 0.6f, board, little, [slit with { Y = 0.08f, H = 0.5f, W = 0.8f }], true);
            using (m.At(-side * 1.2f, 0, (b.Z0 + b.Z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 1.0f, c.Look);
        }
        else
        {
            NorseFrame b = plain.Frame(m, -3.3f, 3.3f, -3.8f, 3.5f);
            b.Raise(0.5f, stone, bare: true);
            b.Raise(4.0f, board, (s, w) => s == 0 ? [gate with { Y = 0.0f, H = 2.6f }, hatch with { Y = 3.0f, H = 0.8f }] : s == 2 ? Row(2, w, slit) : []);
            b.Cover(false, 3.3f * pitch * 1.15f, cover, board, s => s == 0 ? [hatch with { Y = 0.5f }] : [slit with { Y = 0.7f }], more % 2 == 0 ? 0.35f : 0, -1, 0.4f, 0.4f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                NorseLeanTo(m, plain, little, more % 3 == 1 ? stone : board, s * 3.3f, s * hw, -3.5f, 2.6f + (s == side ? 0.5f : 0), 2.1f, 3.9f, 0.3f, (q, w) => m.Far || q == 2 ? [] : q == 0 ? [plain.Hatch(0.02f, 1.1f, 1.7f)] : Row(3, w, slit with { Y = 1.0f }));
            NorseLouvre(m, b.Ridge - 0.06f, -0.6f, 1.1f, c.Look);
        }
        m.Mesh.Footprint = new(7, 4);
        return m.Mesh;
    }

    private static KitMesh NorseCottage(int seed, int lod)
    {
        // Half of them are of the old kind, of logs under sods.
        if (seed % 2 == 0) return NorseHut(seed / 2, lod);
        var rng = new Rng(seed * 401 + 97);
        return NorseCroft(new Mason("norse cottage", seed, lod), seed / 2, rng, NorseHome.Of(seed / 2, 19, rng));
    }

    private static KitMesh NorseFarmhouse(int seed, int lod)
    {
        if (seed % 5 == 1) return NorseLoftFarm(seed / 5, lod);
        if (seed % 5 == 4) return NorseLonghouse(seed / 5, 11, 6.5f, lod);
        var rng = new Rng(seed * 409 + 101);
        return NorseSteading(new Mason("norse farmhouse", seed, lod), seed, rng, NorseHome.Of(seed, 20, rng));
    }

    private static KitMesh NorseBarn(int seed, int lod)
    {
        var rng = new Rng(seed * 419 + 103);
        return NorseFieldBarn(new Mason("norse barn", seed, lod), seed, rng, NorseHome.Of(seed, 21, rng));
    }

    private static KitMesh SlavicCottage(int seed, int lod)
    {
        // Half of them are the izba of the forest.
        if (seed % 2 == 0) return SlavicIzba(seed / 2, lod);
        var rng = new Rng(seed * 421 + 107);
        return NorseCroft(new Mason("slavic cottage", seed, lod), seed / 2, rng, SlavicHome(seed / 2, 22, rng));
    }

    private static KitMesh SlavicFarmhouse(int seed, int lod)
    {
        if (seed % 5 is 1 or 4) return SlavicLongIzba(seed / 5 * 2 + seed % 5 / 4, lod);
        var rng = new Rng(seed * 431 + 109);
        return NorseSteading(new Mason("slavic farmhouse", seed, lod), seed, rng, SlavicHome(seed, 23, rng));
    }

    private static KitMesh SlavicBarn(int seed, int lod)
    {
        var rng = new Rng(seed * 433 + 113);
        return NorseFieldBarn(new Mason("slavic barn", seed, lod), seed, rng, SlavicHome(seed, 24, rng));
    }
}
