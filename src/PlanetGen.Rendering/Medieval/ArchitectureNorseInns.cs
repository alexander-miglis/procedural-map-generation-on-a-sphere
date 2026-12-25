// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What travellers look for in a northern town: the inn, the smith and the stores at the harbour.
public static partial class Architecture
{
    /// <summary>A table with a bench on either side of it, and jugs left standing.</summary>
    private static void NorseTable(Mason m, float x, float z, uint wood)
    {
        if (m.Far) return;
        m.Box(KitMaterial.Planks, wood, new(x - 0.85f, 0.70f, z - 0.3f), new(x + 0.85f, 0.76f, z + 0.3f), Sides.None, Vector3.UnitX);
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, wood, x + s * 0.62f, 0, z, 0.1f, 0.7f, 0.46f, Sides.Bottom | Sides.Top);
        NorseBench(m, x - 0.85f, x + 0.85f, z - 0.55f, wood);
        for (int i = 0; i < 3; i++) m.Lathe(KitMaterial.Plaster, i == 1 ? Rgb(0.42f, 0.50f, 0.34f) : Rgb(0.72f, 0.40f, 0.26f), x - 0.5f + i * 0.46f, z + (i - 1) * 0.1f, 6, [new(0.06f, 0.76f), new(0.09f, 0.86f), new(0.05f, 0.97f), new(0.01f, 0.95f)]);
    }

    /// <summary>
    /// An inn: a long house with a gate for carts at its end, a tall gable with a lower wing for the stables, two wings about a
    /// court with a gallery, or a house behind a pentice where one drinks in the dry, with the stairs in a turret.
    /// </summary>
    private static KitMesh NorseHostel(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 6.65f, z0 = -5.05f, z1 = 4.6f;
        int kind = seed % 4, more = seed / 4;
        bool logs = c.Main.Stuff == NorseStuff.Round, still = c.Main.Stuff is NorseStuff.Brick;
        if (logs) c = c with { Carve = c.Carve with { Thick = 0.48f, Plain = true }, Foot = c.Foot.Stuff == NorseStuff.Round ? new(NorseStuff.Plaster, Rgb(1, 0.97f, 0.91f), c.Look.Post) : c.Foot };
        float side = (more & 1) == 0 ? 1 : -1, ground = Draw(rng, 3.05f, 3.25f), h = Draw(rng, 2.4f, 2.6f), door, front = z1;
        uint wood = c.Look.Post;
        bool shutters = seed % 3 == 0 && !logs && c.Arch == Head.Flat;
        Opening pane = c.Pane(shutters ? 0.78f : 0.92f, 1.15f, shutters), low = c.Pane(1.15f, 1.2f), small = c.Pane(0.65f, 0.85f) with { Y = 1 }, hatch = c.Hatch(0.2f, 1.1f, 1.6f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        Opening Arch(float x) => new(x, 0, m.Far ? 2.2f : 2.7f, 2.7f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.22f, Depth = 1.8f, Landmark = true };
        void Gate(float x, float z) { NorseGateway(m, x, z, 2.7f, 2.7f, 1.8f, c.Leaf); m.Anchor("door", new(x, 0, z - 1.7f), Vector3.UnitZ); }

        if (kind == 0)
        {
            float gate = side * 4.1f;
            door = side * 1.35f;
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
            b.Limit = 6.4f; b.Pinnacles = more % 2 == 1;
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [Arch(gate), c.Door(door, 1.2f, 2.15f, true), low with { X = -side * 0.7f }, low with { X = -side * 2.8f }, low with { X = -side * 4.9f }] : Row(s == 2 ? 4 : 2, w, small));
            Gate(gate, z1);
            bool walk = more % 2 == 0;
            b.Raise(walk ? h + 0.45f : h, c.Main, (s, w) => s != 0 ? Row(s == 2 ? 4 : 2, w, small) : walk ? [c.Door(side * 0.9f, 1.0f, 1.95f) with { Y = 0.05f, Fill = Fill.Boards }, .. new[] { -5.4f, -3.4f, -1.4f, 3.2f, 5.3f }.Select(x => pane with { X = side * x, Shutters = 0 })] : Row(6, w, pane), walk || still ? 0 : 0.32f);
            float slope = Draw(rng, 0.78f, 0.95f);
            if (walk) NorseGallery(m, b.Side(0), 0.02f - hw, hw - 0.02f, ground + 0.045f, 1.0f, b.Y - 0.86f * slope + 0.05f, ground - 0.1f, 6, (NorseRail)(1 + more / 2 % 3), wood, c.Trim, 3, c.TrimWork);
            if (walk && !m.Far) for (int i = 0; i <= 6; i += m.Near ? 1 : 3) m.Beam(KitMaterial.Timber, wood, new((i - 3) * 2.17f, ground - 1.0f, z1 - 0.05f), new((i - 3) * 2.17f, ground - 0.12f, z1 + 0.9f), 0.13f, 0.17f);
            b.Cover(true, b.Deep / 2 * slope, c.Roof, c.Main, s => Row(2, 5, small with { Y = 0.8f }), more % 3 == 1 ? 0.4f : 0, -1, walk ? 1.15f : 0.42f, 0.2f);
            for (int i = 0; i < 3; i++) b.Dormer((i - 1) * 4.1f - side * 0.4f, 0.8f, 1.5f, 1.1f, 0.8f, logs || still ? c.Boards : c.Main, little, [small with { Y = 0.2f, H = 0.8f, W = 0.8f }], (more / 2 + i) % 2 == 0);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) b.Stack(s * 4.4f, -1.2f, s == side ? 0.4f : 0.7f, 0.95f, c.FlueWork, c.Flue);
        }
        else if (kind == 1)
        {
            float cut = -side * 0.9f, gate = -side * 4.0f;
            NorseFrame b = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, z0, z1), wing = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0 + 0.8f, z1 - 1.1f);
            float mid = (b.X0 + b.X1) / 2, half = b.Width / 2;
            b.Limit = 6.4f; b.Pinnacles = more % 2 == 0;
            int inner = side > 0 ? 3 : 1;
            door = mid - side * 1.6f;
            wing.Skip = side > 0 ? Sides.Right : Sides.Left;
            wing.Raise(ground, c.Foot, (s, w) => s == 0 ? [Arch(gate - (wing.X0 + wing.X1) / 2)] : s == 2 ? Row(2, w, small) : [small]);
            Gate(gate, wing.Z1);
            wing.Raise(1.5f, c.Boards, (s, w) => s == 0 ? [hatch with { Y = 0.05f, H = 1.25f }, small with { X = w * 0.34f, Y = 0.45f, H = 0.7f }, small with { X = -w * 0.34f, Y = 0.45f, H = 0.7f }] : s == 2 ? Row(2, w, small with { Y = 0.4f }) : [small with { Y = 0.4f }]);
            wing.Close();
            float a = wing.X0, e = wing.X1;
            if (side > 0) wing.X1 = mid; else wing.X0 = mid;
            wing.Skip = Sides.None; wing.Crown = SlavicPeak.None;
            wing.Cover(true, wing.Deep / 2 * 0.85f, little, c.Boards, s => [small with { Y = 0.6f }], more % 2 == 0 ? 0.45f : 0, more % 2 == 0 ? 0.45f : 0, 0.42f, 0.24f);
            (wing.X0, wing.X1) = (a, e);
            wing.Dormer((a + e) / 2 - side * 0.9f, 0.6f, 1.5f, 1.0f, 0.75f, c.Boards, little, [small with { Y = 0.18f, H = 0.75f }], more % 2 == 0);
            b.Raise(ground, c.Foot, (s, w) => s == inner ? [] : s != 0 ? Row(2, w, small) : [c.Door(door - mid, 1.2f, 2.15f, true), low with { X = side * 0.35f }, low with { X = side * 2.4f }]);
            for (int k = 0; k < 2; k++) { int floor = k; b.Raise(h, c.Main, (s, w) => s == inner ? floor == 0 ? [] : [small with { X = inner == 3 ? 3.4f : -3.4f }] : s != 0 ? Row(2, w, small) : floor == 0 ? Row(4, w, pane) : Row(3, w, pane), k == 0 && !still ? 0.32f : 0); }
            bool clip = c.Crown == SlavicPeak.None && more % 3 == 1;
            b.Cover(false, half * Draw(rng, 1.05f, 1.3f), c.Roof, c.Main, s => s == 2 ? Row(2, 5, small with { Y = 0.7f }) : [pane with { X = -0.95f, Y = 0.6f, Shutters = 0 }, pane with { X = 0.95f, Y = 0.6f, Shutters = 0 }], clip ? 0.4f : 0, -1, 0.3f, 0.4f, 0, clip || c.Crown != SlavicPeak.None ? 0 : 0.12f);
            if (!clip) NorseFinish(m, b, c, 2 + more % 3, 0.4f);
            b.Stack(mid + side * half * 0.5f, -1.4f, 0.6f, 0.95f, c.FlueWork, c.Flue);
            wing.Stack((a + e) / 2 - side * 1.6f, wing.Z0 + 2.2f, 0.5f, 0.75f, c.FlueWork, c.Flue, true);
            NorseHay(m, -side * 6.0f, 0, wing.Z1 + 0.75f, 0.6f, 0.55f);
        }
        else if (kind == 2)
        {
            const float cut = 2.5f, back = 0.6f;
            door = 0;
            NorseFrame hall = c.Frame(m, -cut, cut, z0 + 1.25f, back);
            hall.Skip = NorseBothSides;
            hall.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(0, 1.3f, 2.2f, true), low with { X = 1.65f, W = 0.95f }, low with { X = -1.65f, W = 0.95f }] : [small]);
            hall.Raise(h + 0.3f, c.Main, (s, w) => s == 0 ? [c.Door(side * 0.5f, 0.95f, 1.95f) with { Y = 0.05f, Fill = Fill.Boards }, pane with { X = -side * 1.4f, Shutters = 0 }] : [small]);
            hall.Close();
            (hall.X0, hall.X1, hall.Skip, hall.Crown) = (-4.5f, 4.5f, Sides.None, SlavicPeak.None);
            float slope = 0.8f;
            hall.Cover(true, hall.Deep / 2 * slope, c.Roof, c.Boards, null, 0, 0, 1.4f, 0.014f);
            (hall.X0, hall.X1) = (-cut, cut);
            NorseGallery(m, new Facade(new(0, 0, back), Vector3.UnitX), 0.02f - cut, cut - 0.02f, ground + 0.045f, 1.25f, hall.Y - 1.12f * slope + 0.05f, 0, 2, (NorseRail)(1 + more % 3), wood, c.Trim, 0, c.TrimWork);
            hall.Stack(side * 0.9f, z0 + 2.4f, 0.9f, 0.9f, c.FlueWork, c.Flue);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                bool first = s == side;
                NorseFrame b = c.Frame(m, s > 0 ? cut : -hw, s > 0 ? hw : -cut, z0 - 0.2f, first ? z1 : z1 - 0.6f);
                int inner = s > 0 ? 3 : 1;
                float mid = (b.X0 + b.X1) / 2, fore = (b.Z1 - b.Z0) / 2 - 1.7f;
                b.Limit = 6.4f; b.Pinnacles = first;
                b.Raise(ground, c.Foot, (q, w) => q == inner ? [small with { X = inner == 3 ? fore : -fore }] : q != 0 ? Row(2, w, small) : first ? [low with { X = -0.95f }, low with { X = 0.95f }] : [c.Hatch(0.02f, 1.9f, 2.25f)]);
                for (int k = 0; k < (first && !logs ? 2 : 1); k++) b.Raise(h, c.Main, (q, w) => q == inner ? [small with { X = inner == 3 ? fore : -fore }] : q != 0 ? Row(2, w, small) : Row(2, w, pane), k == 0 && !still ? 0.28f : 0);
                b.Cover(false, b.Width / 2 * Draw(rng, 1.35f, 1.6f), c.Roof, c.Main, q => [first ? small with { Y = 0.6f, W = 0.8f, H = 1.0f } : hatch with { Y = 0.35f, W = 0.95f, H = 1.3f }], 0, 0, 0.3f, 0.38f);
                NorseFinish(m, b, c, first ? 2 + more % 3 : 1, 0.38f);
                if (first) b.Stack(mid + s * 1.0f, -1.2f, 0.5f, 0.8f, c.FlueWork, c.Flue, true);
            }
            NorseTable(m, -side * 1.2f, 3.1f, wood);
        }
        else
        {
            const float wall = 3.0f;
            float cut = side * 3.95f;
            door = side * 1.0f;
            NorseFrame b = c.Frame(m, -hw, hw, z0, wall);
            b.Limit = 6.4f;
            b.Raise(ground + 0.1f, c.Foot, (s, w) => s == 0 ? [c.Door(door, 1.2f, 2.15f, true), low with { X = -side * 1.0f }, low with { X = -side * 3.1f }, low with { X = -side * 5.2f }] : Sides4(s, w));
            int n = logs ? 1 : 1 + NorseDeal(seed, 7, 2);
            for (int k = 0; k < n; k++) b.Raise(h, c.Main, (s, w) => s != 0 ? Sides4(s, w) : new[] { -5.3f, -3.2f, -1.1f, 1.0f }.Select(x => pane with { X = side * x }).Append(small with { X = side * 2.9f }));
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.85f, 1.05f), c.Roof, c.Main, s => [small with { Y = 0.7f }], c.Crown == SlavicPeak.None ? 0.45f : 0, -1, 0.42f, 0.2f);
            for (int i = 0; i < 2; i++) b.Dormer(-side * (1.0f + i * 3.4f), 0.7f, 1.5f, 1.1f, 0.8f, logs || still ? c.Boards : c.Main, little, [small with { Y = 0.2f, H = 0.8f, W = 0.8f }], more % 2 == 0);
            NorsePentice(m, c, little, side > 0 ? -hw + 0.02f : cut + 0.1f, side > 0 ? cut - 0.1f : hw - 0.02f, wall - 0.02f, ground + 0.05f, 5.4f, 2.4f, 4, 0);
            // The stairs.
            NorseFrame t = c.Frame(m, side > 0 ? cut : -hw - 0.1f, side > 0 ? hw + 0.1f : cut, 1.3f, z1 - 0.2f);
            float mid = (t.X0 + t.X1) / 2;
            int inside = side > 0 ? 3 : 1, near = side > 0 ? 1 : 3;
            t.Skip = Sides.Back;
            t.Raise(ground - 0.4f, c.Foot, (s, w) => s == 0 ? [small with { X = 0.4f, W = 0.5f }] : s == near ? [small with { W = 0.5f }] : []);
            float up = b.Y - t.Y + 0.9f;
            t.Raise(up / 2, c.Main, (s, w) => s == 0 ? [small with { X = -0.4f, W = 0.5f }] : s == near ? [small with { W = 0.5f }] : []);
            t.Raise(up / 2, c.Main, (s, w) => s == 0 ? [small with { X = 0.4f, W = 0.5f }] : s == near ? [small with { W = 0.5f }] : []);
            t.Close();
            (t.Skip, t.Z0) = (Sides.None, 0.9f);
            t.Cover(false, Draw(rng, 2.8f, 3.8f), c.Roof with { Thick = 0.1f, Material = c.Roof.Soft ? KitMaterial.Slate : c.Roof.Material, Tint = c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint }, c.Main, null, 1, 1, 0.26f);
            using (m.At(mid, 0, (t.Z0 + t.Z1) / 2)) NorseVane(m, t.Ridge, 0.9f, c.Look);
            NorseTable(m, -side * 1.6f, 4.2f, wood);
            NorseTable(m, -side * 4.6f, 4.25f, wood);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) b.Stack(s * 4.6f - side * 1.2f, -2.0f, s == side ? 0.4f : 0.7f, 0.95f, c.FlueWork, c.Flue);
            front = 5.35f;
        }
        float post = kind == 2 ? side * 2.75f : kind == 3 ? cutSign() : door - side * 1.0f, yard = kind == 3 ? z1 - 0.2f : z1;
        NorseSign(m, post, ground - 0.1f, yard, 1.15f, more % 2 == 0 ? NorseEmblem.Jug : NorseEmblem.Cask, c.Trim, c.Leaf);
        if (kind is 0 or 1)
        {
            float x = kind == 0 ? -side * 3.7f : side * 4.3f;
            NorseTable(m, x, z1 + 0.95f, wood);
            NorseCask(m, x - side * 1.35f, 0, z1 + 0.5f, 0.32f, 0.88f, wood);
        }
        else NorseCask(m, kind == 2 ? side * 4.6f : side * 5.4f, 0, yard + 0.45f, 0.34f, 0.9f, wood);
        m.Anchor("torch", new(door + side * 1.0f, 2.35f, kind == 2 ? 0.8f : kind == 3 ? 3.2f : z1 + 0.15f), Vector3.UnitZ);
        m.Anchor("torch", new(-side * 5.0f, 2.35f, kind == 3 ? 3.2f : kind == 1 ? 3.7f : z1 + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(7, 5.5f);
        return m.Mesh;

        float cutSign() => side * 5.0f;
        // Where the turret stands at the front corner there is no room for a window.
        IEnumerable<Opening> Sides4(int s, float w) => s == 2 ? Row(4, w, small) : s == (side > 0 ? 1 : 3) ? [small with { X = side * 0.3f }, small with { X = side * 2.6f }] : Row(2, w, small);
    }

    /// <summary>
    /// A smithy: the forge behind posts below a hay loft or a dwelling, in a shed beside the smith's house, or behind arches of
    /// stone under a broad low roof.
    /// </summary>
    private static KitMesh NorseForge(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 3.82f, z0 = -3.35f, z1 = 3.1f;
        int kind = seed % 3, more = seed / 3;
        float side = (more & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.8f, 3.0f), h = Draw(rng, 2.3f, 2.45f), zb = 0.35f;
        uint wood = c.Look.Post;
        if (c.Main.Stuff == NorseStuff.Round) c = c with { Carve = c.Carve with { Thick = 0.44f, Plain = true } };
        // Sparks fly here: nothing below is of wood.
        NorseCoat stone = c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot : new(NorseStuff.Rubble, c.Look.Stone, wood);
        NorseCover rural = c.East ? new(KitMaterial.Planks, Rgb(0.92f, 0.92f, 0.94f), 0.09f, wood) : NorseGreen(c, rng), little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        Opening pane = c.Pane(0.85f, 1.05f), small = c.Pane(0.6f, 0.75f) with { Y = 1.1f }, hatch = c.Hatch(0.15f, 1.0f, 1.4f);
        float a = -hw, e = hw, hearth;
        if (kind == 0)
        {
            if (c.Crown is SlavicPeak.Keel) c = c with { Crown = SlavicPeak.Stepped };
            hearth = side * 1.7f;
            NorseFrame low = c.Frame(m, 0.004f - hw, hw - 0.004f, z0 + 0.004f, zb), b = c.Frame(m, -hw, hw, z0, z1);
            low.Raise(ground, stone, (s, w) => s == 0 ? [c.Door(-side * 2.6f, 1.0f, 2.0f)] : s == 2 ? Row(2, w, small) : [small], bare: true);
            low.Close();
            NorseOpenFront(m, c, 0.003f - hw, hw - 0.003f, zb, z1, ground, 2, stone);
            b.Y = ground - 0.002f; b.Limit = 4.4f;
            bool home = more % 2 == 0;
            NorseCoat upper = home ? c.Main : c.Boards;
            b.Raise(home ? h : 0.95f, upper, (s, w) => !home ? [] : s == 0 ? Row(3, w, pane) : Row(s == 2 ? 2 : 1, w, small), home && c.Main.Stuff != NorseStuff.Brick ? 0.25f : 0);
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.85f, 1.05f), c.Roof, upper, s => [small with { Y = 0.6f }], c.Crown == SlavicPeak.None && more / 2 % 2 == 1 ? 0.45f : 0, -1, 0.4f, 0.16f);
            if (home) b.Dormer(-side * 1.2f, 0.6f, 1.5f, 1.05f, 0.75f, c.Boards, little, [small with { Y = 0.2f }], more % 4 == 0);
            else
            {
                b.Dormer(-side * 1.2f, 0, 2.3f, 1.0f, 1.4f, c.Boards, little, [hatch with { Y = 0.05f, H = 1.3f }], false, 0.35f);
                using (m.At(-side * 1.2f, 0, 0)) NorseHoist(m, b.Y + 1.75f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            }
            b.Stack(hearth, zb + 0.55f, 0.7f, 1.05f, KitMaterial.Brick, Rgb(0.92f, 0.86f, 0.82f));
        }
        else if (kind == 1)
        {
            float cut = side * 0.45f;
            (a, e) = side > 0 ? (cut, hw) : (-hw, cut);
            hearth = (a + e) / 2 + side * 0.35f;
            ground = 2.6f;
            NorseFrame house = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0, z1 - 0.1f), low = c.Frame(m, a, e, z0 + 0.4f, -0.2f), loft = c.Frame(m, a, e, z0 + 0.4f, z1 - 0.5f);
            Sides inner = side > 0 ? Sides.Left : Sides.Right;
            zb = -0.2f;
            low.Skip = inner;
            low.Raise(ground, stone, (s, w) => s == 2 || s == (side > 0 ? 1 : 3) ? [small] : [], bare: true);
            low.Close();
            NorseOpenFront(m, c, a, e, zb, z1 - 0.5f, ground, 1, stone);
            loft.Y = ground; loft.Skip = inner;
            loft.Raise(0.4f, c.Boards, bare: true);
            loft.Close();
            loft.Skip = Sides.None; loft.Crown = SlavicPeak.None;
            if (side > 0) loft.X0 = cut - 1.4f; else loft.X1 = cut + 1.4f;
            loft.Cover(true, loft.Deep / 2 * 0.75f, more % 2 == 0 ? rural : c.Roof, c.Boards, s => [c.Hatch(0.4f, 0.8f, 0.8f)], 0, -1, 0.34f, 0.16f);
            float mid = (house.X0 + house.X1) / 2;
            house.Limit = 4.4f;
            int outer = side > 0 ? 3 : 1;
            house.Raise(2.75f, c.Foot, (s, w) => s == 0 ? [c.Door(-side * 1.1f, 1.0f, 2.0f, true), pane with { X = side * 0.8f }] : s == 2 ? [small] : s == outer ? Row(2, w, small) : []);
            house.Raise(h, c.Main, (s, w) => s == 0 ? Row(2, w, pane) : s == 2 ? [small] : s == outer ? Row(2, w, small) : [], c.Main.Stuff == NorseStuff.Brick ? 0 : 0.28f);
            house.Cover(false, house.Width / 2 * Draw(rng, 1.2f, 1.5f), c.Roof, c.Main, s => s == 0 ? [hatch with { Y = 0.3f }] : [small with { Y = 0.5f }], 0, 0, 0.16f, 0.38f, 0, c.Crown == SlavicPeak.None ? 0.1f : 0);
            NorseFinish(m, house, c, 1 + more % 4, 0.38f);
            loft.Stack(hearth, zb + 0.55f, 1.3f, 1.0f, KitMaterial.Brick, Rgb(0.92f, 0.86f, 0.82f));
            house.Stack(mid - side * 0.9f, -1.6f, 0.4f, 0.75f, c.FlueWork, c.Flue, true);
        }
        else
        {
            hearth = side * 1.75f;
            NorseFrame low = c.Frame(m, -hw, hw, z0, zb), b = c.Frame(m, -hw, hw, z0, z1);
            low.Raise(ground, stone, (s, w) => s == 0 ? [c.Door(-side * 2.4f, 1.0f, 2.0f)] : s == 2 ? Row(2, w, small) : [small], bare: true);
            low.Close();
            NorseArches(m, hw, zb, z1, ground, c.Arch == Head.Pointed ? 3 : 2, stone.Material, stone.Tint, c.Arch == Head.Pointed ? Head.Pointed : Head.Round, stone.Stuff == NorseStuff.Rubble ? KitMaterial.Ashlar : KitMaterial.Plaster, stone.Stuff == NorseStuff.Rubble ? c.Look.Dressed : Rgb(1, 0.97f, 0.90f));
            NorseSoffit(m, -hw, hw, zb - 0.02f, z1 - 0.44f, ground + 0.003f, wood);
            b.Y = ground;
            float rise = Draw(rng, 2.5f, 3.1f);
            b.Cover(true, rise, more % 2 == 0 ? rural : c.Roof, c.Boards, null, more % 2 == 0 ? 1 : 0.5f, -1, 0.4f, 0.16f);
            using (m.At(-side * 0.7f, 0, (z0 + z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 0.95f, c.Look);
            b.Stack(hearth, zb + 0.55f, 0.6f, 1.05f, KitMaterial.Brick, Rgb(0.92f, 0.86f, 0.82f));
        }

        // The fire under its hood, the anvil on a block, water, and iron leant on the wall.
        float back = zb + 0.6f;
        if (!m.Far)
        {
            m.Block(KitMaterial.Brick, Rgb(0.80f, 0.74f, 0.70f), hearth, 0, back, 1.6f, 0.82f, 1.15f);
            m.Block(KitMaterial.Plaster, Rgb(1, 0.46f, 0.14f), hearth, 0.82f, back + 0.1f, 0.8f, 0.06f, 0.55f);
            m.Taper(KitMaterial.Brick, Rgb(0.74f, 0.68f, 0.65f), hearth, 1.75f, back - 0.05f, 1.6f, 1.1f, 0.85f, 0.8f, ground - 1.76f, false, true);
        }
        float x = hearth - side * (kind == 1 ? 0.9f : 1.6f), z = back + 1.5f, front = kind == 1 ? z1 - 0.5f : z1;
        if (m.Near)
        {
            m.Lathe(KitMaterial.Timber, wood, x, z, 8, [new(0.28f, 0), new(0.26f, 0.55f), new(0.02f, 0.55f)]);
            m.Block(KitMaterial.Iron, White, x, 0.55f, z, 0.22f, 0.16f, 0.18f);
            m.Block(KitMaterial.Iron, White, x, 0.71f, z, 0.5f, 0.13f, 0.18f, Sides.None);
            m.Beam(KitMaterial.Iron, White, new(x + 0.25f, 0.8f, z), new(x + 0.48f, 0.82f, z), 0.09f, 0.07f);
            for (int i = 0; i < 4; i++) m.Beam(KitMaterial.Iron, White, new(hearth - side * (1.05f + i * 0.13f), 0, zb + 0.4f), new(hearth - side * (1.05f + i * 0.13f), 1.5f + i % 3 * 0.2f, zb + 0.03f), 0.035f, 0.035f);
        }
        NorseCask(m, hearth + side * (kind == 1 ? 0 : 1.2f), 0, front - 0.65f, 0.28f, 0.7f, wood);
        if (kind != 2) NorseHitch(m, side > 0 ? -hw + 0.2f : hw - 2.0f, side > 0 ? -hw + 2.0f : hw - 0.2f, z1 + 0.85f, wood);
        NorseSign(m, kind == 1 ? side * 0.62f : 0, ground - 0.12f, front, 0.95f, more % 2 == 0 ? NorseEmblem.Horseshoe : NorseEmblem.Hammer, c.Trim, c.Look.Trim);
        m.Anchor("torch", new(hearth, 1.1f, back + 0.2f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4, 3.5f);
        return m.Mesh;
    }

    /// <summary>
    /// A store at the harbour: one broad gable, three narrow ones in a row as three owners built them, a house on posts with the
    /// wharf running in below it, or a long front with two hoists and a wing behind it.
    /// </summary>
    private static KitMesh NorseDepot(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 5.15f, z0 = -8.6f, z1 = 8.1f;
        int kind = seed % 4, more = seed / 4, n = 2 + NorseDeal(seed, 7, 2);
        float side = (more & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.8f, 3.05f), h = Draw(rng, 2.3f, 2.5f);
        uint wood = c.Look.Post;
        if (c.Main.Stuff == NorseStuff.Round) { n = 2; c = c with { Carve = c.Carve with { Thick = 0.52f, Plain = true } }; }
        NorseCoat stone = c.Foot.Stuff is NorseStuff.Brick or NorseStuff.Plaster ? c.Foot : new(NorseStuff.Rubble, c.Look.Stone, wood);
        Opening hatch = c.Hatch(0.15f, 1.3f, 1.8f), light = c.Hatch(0.95f, 0.65f, 0.75f) with { Frame = 0.09f }, small = c.Pane(0.6f, 0.75f) with { Y = 1.1f };
        Opening Gate(float x, float w = 2.2f, float up = 2.4f) => c.Door(x, w, up, true) with { Frame = 0.2f, Depth = 0.3f, Landmark = true };
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        float goods = side * 3.4f;
        if (kind == 0)
        {
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
            b.Limit = 9.9f; b.Pinnacles = more % 2 == 0;
            b.Raise(ground, stone, (s, w) => s == 0 ? [Gate(0), light with { X = -3.2f, Y = 1.4f }, light with { X = 3.2f, Y = 1.4f }] : Row(s == 2 ? 2 : 4, w, light with { Y = 1.4f }));
            for (int k = 0; k < n; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? [hatch, hatch with { X = 2.9f, W = 0.95f, Y = 0.5f, H = 1.4f }, hatch with { X = -2.9f, W = 0.95f, Y = 0.5f, H = 1.4f }] : Row(s == 2 ? 2 : 4, w, light), k == 0 && c.Main.Stuff != NorseStuff.Brick ? 0.3f : 0);
            bool clip = c.Crown == SlavicPeak.None && more % 2 == 1;
            float rise = hw * Draw(rng, 1.15f, 1.4f);
            b.Cover(false, rise, c.Roof, c.Main, s => [hatch with { Y = 0.3f }, light with { X = -2.4f, Y = 0.7f }, light with { X = 2.4f, Y = 0.7f }], clip ? 0.38f : 0, -1, 0.3f, 0.4f, 0, clip || c.Crown != SlavicPeak.None ? 0 : 0.15f);
            if (!clip) NorseFinish(m, b, c, 3 + more / 2 % 2, 0.4f);
            NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.2f : 2.6f), b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, !b.Crowned);
            foreach (float z in (ReadOnlySpan<float>)[3.0f, -3.5f]) NorseLouvre(m, b.Ridge - 0.06f, z, 1.0f, c.Look);
        }
        else if (kind == 1)
        {
            float wide = 2 * hw / 3;
            for (int i = 0; i < 3; i++)
            {
                NorseHome d = i == 1 ? c : c.East ? SlavicHome(seed * 3 + i * 5 + 1, 25, rng) : NorseHome.Of(seed * 3 + i * 5 + 1, 25, rng);
                if (d.Main.Stuff == NorseStuff.Round) d = SlavicBricked(d, rng, SlavicPeak.Raked);
                NorseFrame b = d.Frame(m, -hw + i * wide + (i > 0 ? 0.01f : 0), -hw + (i + 1) * wide - (i < 2 ? 0.01f : 0), z0 + i * 0.35f, z1 - (i + more) % 3 * 0.3f, i == 0 ? Sides.Right : i == 2 ? Sides.Left : NorseBothSides);
                int floors = 2 + (i + seed / 4) % 2, outer = i == 0 ? 3 : i == 2 ? 1 : -1;
                float mid = (b.X0 + b.X1) / 2;
                b.Clear = 99; b.Limit = 9.9f;
                b.Raise(ground, stone, (s, w) => s == 0 ? [i == 1 ? Gate(0, 1.7f, 2.25f) : d.Hatch(0.02f, 1.5f, 2.1f)] : s == 2 ? [light with { Y = 1.4f }] : s == outer ? Row(4, w, light with { Y = 1.4f }) : []);
                for (int k = 0; k < floors; k++) b.Raise(h, d.Main, (s, w) => s == 0 ? [d.Hatch(0.15f, 1.15f, 1.7f)] : s == 2 ? [light] : s == outer ? Row(4, w, light) : [], k == 0 && d.Main.Stuff != NorseStuff.Brick ? 0.28f : 0);
                float rise = wide / 2 * Draw(rng, 1.4f, 1.8f);
                b.Cover(false, rise, d.Roof, d.Main, s => [d.Hatch(0.25f, 0.85f, 1.3f)], 0, -1, i == 1 ? 0.014f : 0.28f, 0.42f, 0, d.Crown == SlavicPeak.None ? 0.08f : 0);
                NorseFinish(m, b, d, i == 1 ? 3 : 1, 0.42f);
                using (m.At(mid, 0, 0)) NorseHoist(m, b.Y + (b.Crowned ? -0.2f : 1.85f), b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            }
        }
        else if (kind == 2)
        {
            const float back = 4.9f;
            NorseFrame low = c.Frame(m, 0.004f - hw, hw - 0.004f, z0, back), b = c.Frame(m, -hw, hw, z0, z1);
            low.Raise(ground, stone, (s, w) => s == 0 ? [Gate(-side * 2.4f), Gate(side * 1.6f)] : Row(s == 2 ? 2 : 3, w, light with { Y = 1.4f }), bare: true);
            low.Close();
            // Posts as thick as masts stand in the wharf.
            NorseSoffit(m, -hw, hw, back - 0.02f, z1, ground + 0.003f, wood);
            for (int i = 0; i <= 4; i++)
            {
                float x = Math.Clamp(-hw + 2 * hw * i / 4, -hw + 0.25f, hw - 0.25f);
                NorsePillar(m, x, z1 - 0.26f, 0, ground - 0.24f, 0.36f, KitMaterial.Timber, wood, false, wood, i == 0 ? 2 : i == 4 ? 1 : 3);
            }
            if (!m.Far) m.Box(KitMaterial.Timber, wood, new(0.01f - hw, ground - 0.26f, z1 - 0.42f), new(hw - 0.01f, ground - 0.01f, z1 - 0.05f), Sides.Top, Vector3.UnitX);
            b.Y = ground; b.Limit = 9.9f; b.Pinnacles = more % 2 == 0;
            // The ridge lies over the hatches.
            float axis = c.Crown == SlavicPeak.None ? side * 1.4f : 0;
            NorseCoat top = c.Crown == SlavicPeak.None && more % 2 == 0 ? c.Boards : c.Main;
            for (int k = 0; k < n; k++) b.Raise(h, k == n - 1 ? top : c.Main, (s, w) => s == 0 ? [hatch with { X = axis }, light with { X = axis - side * 2.4f }, light with { X = side * 3.9f }, light with { X = -side * 3.9f }] : Row(s == 2 ? 2 : 4, w, light), 0);
            float rise = b.Width / 2 * Draw(rng, 1.0f, 1.25f);
            b.Cover(false, rise, c.Roof, top, s => [hatch with { X = s == 0 ? axis : 0, Y = 0.3f }], 0, -1, 0.3f, 0.45f, axis);
            using (m.At(axis, 0, 0))
            {
                NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.2f : 2.6f), b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, !b.Crowned);
                NorseLouvre(m, b.Ridge - 0.06f, -1.5f, 1.1f, c.Look);
            }
            goods = side * 3.6f;
        }
        else
        {
            const float back = -2.4f;
            NorseFrame b = c.Frame(m, -hw, hw, back, z1), rear = c.Frame(m, -hw + 0.5f, hw - 0.5f, z0, back);
            b.Limit = 9.9f;
            rear.Skip = Sides.Front; rear.Crown = SlavicPeak.None;
            rear.Raise(ground, stone, (s, w) => Row(2, w, light with { Y = 1.4f }));
            rear.Raise(h - 0.5f, c.Boards, (s, w) => Row(2, w, light with { Y = 0.7f }));
            rear.Close();
            (rear.Skip, rear.Z1) = (Sides.None, back + 1.5f);
            rear.Cover(false, rear.Width / 2 * 0.62f, little, c.Boards, s => s == 2 ? [hatch with { Y = 0.3f, H = 1.4f }] : [], 0, 0, 0.35f, 0.35f);
            b.Raise(ground, stone, (s, w) => s == 0 ? [Gate(-2.6f), Gate(2.6f), light with { Y = 1.4f }] : s == 2 ? [] : Row(2, w, light with { Y = 1.4f }));
            for (int k = 0; k < n; k++) { bool top = k == n - 1; b.Raise(h, c.Main, (s, w) => s == 0 ? [hatch with { X = -2.6f }, hatch with { X = 2.6f }, light, light with { X = 4.3f }, light with { X = -4.3f }] : s == 2 ? top ? Row(2, w, light with { Y = 1.2f }) : [] : Row(3, w, light), k == 0 && c.Main.Stuff != NorseStuff.Brick ? 0.3f : 0); }
            b.Cover(true, b.Deep / 2 * Draw(rng, 0.72f, 0.88f), c.Roof, c.Main, s => [light with { Y = 0.8f }], c.Crown == SlavicPeak.None && more % 2 == 0 ? 0.42f : 0, -1, 0.4f, 0.24f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                b.Dormer(s * 2.6f, 0, 2.9f, 1.4f, 1.9f, c.Main.Stuff is NorseStuff.Round ? c.Boards : c.Main, little, [hatch with { H = 1.7f }], false, 0.4f);
                using (m.At(s * 2.6f, 0, 0)) NorseHoist(m, b.Y + 2.35f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            }
            using (m.At(0, 0, (back + z1) / 2, QuarterTurn)) NorseLouvre(m, b.Ridge - 0.06f, 0, 1.05f, c.Look);
            goods = 0;
        }
        float quay = kind == 2 ? 6.4f : z1 + 0.55f;
        for (int i = 0; i < 2; i++) NorseCask(m, goods + (i - 0.5f) * 0.8f, 0, quay + i * 0.12f, 0.34f, 0.92f, wood);
        if (m.Near)
        {
            m.Block(KitMaterial.Planks, Rgb(0.95f, 0.88f, 0.78f), goods + (kind == 3 ? 0 : -Math.Sign(goods) * 1.5f), 0, quay + (kind == 3 ? 0.75f : 0), 0.85f, 0.65f, 0.6f, Sides.Bottom);
            for (int i = 0; i < 2; i++) NorseSack(m, goods - (goods > 0 ? 2.25f + i * 0.5f : -2.25f - i * 0.5f), 0, quay - 0.05f + i * 0.1f, 0.27f, Rgb(0.95f, 0.86f, 0.68f));
        }
        m.Anchor("torch", new(kind == 1 ? 0.98f : kind == 3 ? 0.9f : side * 1.6f, 2.5f, (kind == 2 ? 4.9f : z1) + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(5.5f, 9);
        return m.Mesh;
    }

    private static KitMesh NorseInn(int seed, int lod)
    {
        var rng = new Rng(seed * 439 + 127);
        return NorseHostel(new Mason("norse inn", seed, lod), seed, rng, NorseHome.Of(seed, 26, rng));
    }

    private static KitMesh NorseSmithy(int seed, int lod)
    {
        var rng = new Rng(seed * 443 + 131);
        return NorseForge(new Mason("norse smithy", seed, lod), seed, rng, NorseHome.Of(seed, 27, rng));
    }

    private static KitMesh NorseWarehouse(int seed, int lod)
    {
        var rng = new Rng(seed * 449 + 137);
        return NorseDepot(new Mason("norse warehouse", seed, lod), seed, rng, NorseHome.Of(seed, 28, rng));
    }

    private static KitMesh SlavicInn(int seed, int lod)
    {
        var rng = new Rng(seed * 457 + 139);
        return NorseHostel(new Mason("slavic inn", seed, lod), seed, rng, SlavicHome(seed, 29, rng));
    }

    private static KitMesh SlavicSmithy(int seed, int lod)
    {
        var rng = new Rng(seed * 461 + 149);
        return NorseForge(new Mason("slavic smithy", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 30, rng)));
    }

    private static KitMesh SlavicWarehouse(int seed, int lod)
    {
        var rng = new Rng(seed * 463 + 151);
        return NorseDepot(new Mason("slavic warehouse", seed, lod), seed, rng, SlavicWorking(SlavicHome(seed, 31, rng)));
    }
}
