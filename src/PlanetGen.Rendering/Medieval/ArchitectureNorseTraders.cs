// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the rich of a northern town live over their wares.
public static partial class Architecture
{
    /// <summary>
    /// The house of a merchant: a broad gable with the gate below and hatches above it, a house along the street with a hoist
    /// gable, a hall with a tall store beside it, or a hipped house with a lantern on the roof from which he looks out for his ships.
    /// </summary>
    private static KitMesh NorseTrader(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 4.12f, hd = 6.5f, z0 = -6.05f;
        int kind = seed % 4, more = seed / 4, n = 3 + NorseDeal(seed, 7, 2);
        if (c.Main.Timbered) n = 3;
        if (c.Main.Stuff == NorseStuff.Round) { n = 3; c = c with { Carve = c.Carve with { Thick = 0.46f } }; }
        // Fire must not reach the wares from below: the ground floor is of stone.
        if (c.Foot.Stuff is not (NorseStuff.Rubble or NorseStuff.Ashlar or NorseStuff.Plaster or NorseStuff.Brick)) c = c with { Foot = seed % 3 == 0 ? new(NorseStuff.Plaster, Rgb(0.97f, 0.94f, 0.87f), c.Look.Post) : new(NorseStuff.Rubble, c.Look.Stone, c.Look.Post) };
        float side = (more & 1) == 0 ? 1 : -1, z1 = 5.75f, ground = Draw(rng, 3.0f, 3.35f), h = Draw(rng, 2.45f, 2.7f);
        bool shutters = seed % 3 == 1 && c.Arch == Head.Flat;
        Opening pane = c.Pane(shutters ? 0.6f : 0.92f, 1.2f, shutters), hatch = c.Hatch(0.2f, 1.15f, 1.8f), small = c.Pane(0.7f, 0.95f);
        Opening Gate(float x, float w = 2.1f, float high = 2.65f) => c.Door(x, w, high, true) with { Frame = 0.24f, Depth = 0.35f, Landmark = true };
        IEnumerable<Opening> Sides_(int s, float w, int k) => Row(s == 2 ? 2 : 3, w, small with { Y = 1 }).Where((_, i) => s == 2 || (i + k) % 3 != 0);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        uint wood = c.Look.Post;
        float gate = 0;

        if (kind == 0)
        {
            // The gate lies under the hatches, or beside a shop.
            gate = more % 3 == 0 ? 0 : side * 1.9f;
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
            b.Limit = hd + 0.9f;
            b.Pinnacles = more % 2 == 0;
            b.Raise(ground, c.Foot, (s, w) => s != 0 ? Sides_(s, w, 0) : gate == 0 ? [Gate(0), pane with { X = 2.7f, Shutters = 0 }, pane with { X = -2.7f, Shutters = 0 }] : [Gate(gate), c.Shop(-side * 1.6f, 2.9f, 1.35f)]);
            if (gate != 0) NorseCounter(m, -side * 1.6f - 1.4f, -side * 1.6f + 1.4f, 0.93f, b.Z1, wood, seed % 5);
            for (int k = 1; k < n; k++)
            {
                int floor = k;
                b.Raise(h, c.Main, (s, w) => s != 0 ? Sides_(s, w, floor) : floor == 1 && more % 2 == 1 ? Row(4, w, pane) : [hatch, pane with { X = 1.75f }, pane with { X = -1.75f }, pane with { X = 3.2f }, pane with { X = -3.2f }],
                    c.Main.Stuff == NorseStuff.Brick || floor > 2 ? 0 : 0.3f / floor);
                if (floor == 1) Carved(b);
            }
            bool cut = c.Crown == SlavicPeak.None && more % 4 == 1;
            float rise = hw * Draw(rng, 1.15f, 1.45f);
            b.Cover(false, rise, c.Roof, c.Main, s => s == 2 ? Row(2, 2 * hw, small with { Y = 0.7f }) : [hatch with { Y = 0.3f, W = 1.05f, H = 1.65f }, small with { X = 1.75f, Y = 0.5f }, small with { X = -1.75f, Y = 0.5f }], cut ? 0.4f : 0, -1, 0.34f, 0.42f, 0, cut || c.Crown != SlavicPeak.None ? 0 : 0.14f);
            if (!cut) NorseFinish(m, b, c, 2 + more % 3, 0.42f);
            NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.3f : 2.35f), b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, !b.Crowned);
            Stacks(b, z0 + 3.4f, 1.9f);
        }
        else if (kind == 1)
        {
            NorseFrame b = c.Frame(m, -hw, hw, -5.2f, z1);
            b.Limit = hd + 0.9f;
            float hoist = side * 1.35f, bay = -side * 2.3f;
            gate = hoist;
            b.Raise(ground, c.Foot, (s, w) => s != 0 ? Sides_(s, w, 0) : [Gate(gate), pane with { X = bay, W = 1.5f, Shutters = 0, Uprights = 2 }]);
            n = Math.Min(n, 3);
            for (int k = 1; k < n; k++)
            {
                int floor = k;
                b.Raise(h, c.Main, (s, w) => s != 0 ? Sides_(s, w, floor) : [hatch with { X = hoist }, pane with { X = hoist + 1.75f * side }, pane with { X = hoist - 1.6f * side, W = 0.6f, Shutters = 0 }], floor == 1 && c.Main.Stuff != NorseStuff.Brick ? 0.25f : 0);
                if (floor == 1) Carved(b);
            }
            if (c.Main.Stuff != NorseStuff.Round) NorseBay(m, new Facade(b.Side(0).At(bay, 0), Vector3.UnitX), ground + 0.45f, 2.0f, 0.6f, (n - 1) * h - 1.35f, n - 1, c);
            float rise = b.Deep / 2 * Draw(rng, 0.74f, 0.92f);
            b.Cover(true, rise, c.Roof, c.Main, s => Row(2, 5, small with { Y = 0.7f }), c.Crown == SlavicPeak.None && more % 2 == 1 ? 0.4f : 0, -1, 0.42f, 0.32f);
            NorseCoat gable = c.Main.Stuff == NorseStuff.Round ? c.Boards : c.Main;
            b.Dormer(hoist, 0, 3.2f, 1.6f, 2.0f, gable, little, [c.Hatch(0.15f, 1.15f, 1.75f)], false, 0.4f);
            using (m.At(hoist, 0, 0)) NorseHoist(m, b.Y + 2.55f, b.Z1, b.Limit - b.Z1, wood, c.Look.Shingle, false);
            b.Dormer(bay, 0.8f, 1.5f, 1.1f, 0.8f, gable, little, [small with { Y = 0.2f, H = 0.8f }], more % 3 == 1);
            Stacks(b, (b.Z0 + b.Z1) / 2 - 1.2f, 2.8f);
        }
        else if (kind == 2)
        {
            // The family lives in the lower house and the wares in the tall one.
            float part = side * 0.92f, a0 = Math.Min(-side * hw, part), a1 = Math.Max(-side * hw, part), b0 = Math.Min(part + side * 0.02f, side * hw), b1 = Math.Max(part + side * 0.02f, side * hw), hall = (a0 + a1) / 2, store = (b0 + b1) / 2;
            Sides inner = side > 0 ? Sides.Right : Sides.Left, outer = side > 0 ? Sides.Left : Sides.Right;
            int near = side > 0 ? 1 : 3;
            NorseCoat bare = c.East ? c.Main.Stuff == NorseStuff.Brick ? new(NorseStuff.Plaster, Rgb(1, 0.96f, 0.88f), wood) : new(NorseStuff.Brick, SlavicRed(rng), wood) : c.Main with { Tint = Times(c.Main.Tint, 0.82f) };
            NorseHome d = c with { Main = bare };
            NorseFrame b = c.Frame(m, a0, a1, z0 + 0.6f, z1, inner), t = d.Frame(m, b0, b1, z0, z1 + 0.2f);
            (b.Clear, b.Limit, t.Limit) = (99, hd + 0.9f, hd + 0.9f);
            t.Skip = m.Far ? Sides.None : outer;
            gate = -side * 1.0f;
            int low = Math.Min(n, 3), tall = low + 1;
            b.Raise(ground, c.Foot, (s, w) => s == near ? [] : s != 0 ? Sides_(s, w, 0) : [Gate(gate - hall, 1.5f, 2.45f), pane with { X = -side * 1.45f, W = 1.2f, Shutters = 0 }]);
            for (int k = 1; k < low; k++)
            {
                int floor = k;
                b.Raise(h, c.Main, (s, w) => s == near ? [] : s != 0 ? Sides_(s, w, floor) : more % 2 == 0 ? Row(3, w, pane) : [pane with { W = 2.4f, Uprights = 3, Shutters = 0, Head = Head.Flat }, pane with { X = side * 1.9f, W = 0.6f, Shutters = 0 }], floor == 1 && c.Main.Stuff != NorseStuff.Brick ? 0.3f : 0);
                if (floor == 1) Carved(b);
            }
            float rise = b.Width / 2 * Draw(rng, 1.1f, 1.35f);
            b.Cover(false, rise, c.Roof, c.Main, s => s == 2 ? [small with { Y = 0.6f }] : [c.Round(0.85f, 1.35f) with { Y = 0.45f }], 0, -1, 0.34f, 0.4f);
            NorseFinish(m, b, c, 2 + more % 3, 0.4f);
            b.Stack(hall - side * 0.9f, z0 + 4.2f, 0.6f, 0.85f, c.FlueWork, c.Flue);
            t.Skip = Sides.None;
            t.Raise(ground, c.Foot, (s, w) => s == 0 ? [d.Hatch(0.02f, 1.7f, 2.2f)] : s == near || s == 2 ? [small with { Y = 1.3f, W = 0.6f, H = 0.7f }] : []);
            for (int k = 1; k < tall; k++) { int floor = k; t.Raise(h * 0.94f, d.Main, (s, w) => s == 0 ? [d.Hatch(0.2f, 1.1f, 1.7f)] : s == near ? Row(2, w, small with { Y = 0.9f, W = 0.6f, H = 0.75f }) : s == 2 ? [small with { Y = 0.9f, W = 0.6f }] : []); }
            float peak = t.Width / 2 * Draw(rng, 1.5f, 1.9f);
            t.Cover(false, peak, c.Roof with { Tint = Times(c.Roof.Tint, 0.9f) }, d.Main, s => [d.Hatch(0.25f, 0.8f, 1.2f)], 0, -1, 0.3f, 0.5f);
            NorseFinish(m, t, c, 1, 0.5f);
            using (m.At(store, 0, 0)) NorseHoist(m, t.Y + (t.Crowned ? -0.25f : 1.75f), t.Z1, t.Limit - t.Z1, wood, c.Look.Shingle, false);
        }
        else
        {
            NorseFrame b = c.Frame(m, -hw, hw, -4.9f, 5.1f);
            b.Limit = hd + 0.9f;
            gate = side * 0.4f;
            b.Raise(ground, c.Foot, (s, w) => s != 0 ? Sides_(s, w, 0) : [Gate(gate), pane with { X = gate - 2.7f * side, W = 1.3f, Shutters = 0 }, pane with { X = gate + 2.3f * side, Shutters = 0 }]);
            n = 3;
            for (int k = 1; k < n; k++)
            {
                bool open = k == 2;
                int floor = k;
                b.Raise(open ? h + 0.35f : h, c.Main, (s, w) => s != 0 ? Sides_(s, w, floor) : open ? [c.Door(0, 1.0f, 1.95f) with { Y = 0.03f, Fill = Fill.Boards }, pane with { X = 2.2f, Shutters = 0 }, pane with { X = -2.2f, Shutters = 0 }] : Row(4, w, pane), 0);
            }
            float rise = Draw(rng, 3.3f, 4.1f), deck = b.Y - h - 0.35f;
            NorseGallery(m, b.Side(0), 0.05f - hw, hw - 0.05f, deck + 0.045f, 1.1f, b.Y - 0.86f, deck - 0.12f, 4, more % 2 == 0 ? NorseRail.Carved : NorseRail.Crosses, wood, c.Trim, 3, c.TrimWork);
            // It hangs from the wall on struts.
            if (!m.Far) for (int i = 0; i <= 4; i += m.Near ? 1 : 2)
            {
                float x = (hw - 0.17f) * (i - 2) / 2;
                m.Beam(KitMaterial.Timber, wood, new(x, deck - 1.2f, b.Z1 - 0.05f), new(x, deck - 0.14f, b.Z1 + 0.98f), 0.14f, 0.18f, false);
            }
            b.Cover(false, rise, c.Roof, c.Main, null, 1, 1, 0.34f);
            NorseShell(m, little, [[new(-hw - 0.1f, b.Y - 0.34f, b.Z1), new(hw + 0.1f, b.Y - 0.34f, b.Z1), new(hw + 0.1f, b.Y - 0.86f, b.Z1 + 1.32f), new(-hw - 0.1f, b.Y - 0.86f, b.Z1 + 1.32f)]], little.Thick * 1.05f, b.Y - 0.84f, KitMaterial.Planks, wood);
            // The lantern stands astride the ridge.
            float zc = (b.Z0 + b.Z1) / 2, r = 1.0f;
            NorseCoat boards = c.Main.Stuff is NorseStuff.Round or NorseStuff.Brick ? c.Boards : c.Main;
            NorseFrame top = c.Frame(m, -r, r, zc - r, zc + r);
            top.Y = b.Ridge - 1.2f;
            top.Raise(2.75f, boards, (s, w) => [c.Round(0.95f, 1.15f) with { Y = 1.35f }]);
            top.Cover(false, Draw(rng, 1.5f, 2.6f), c.Roof with { Thick = 0.1f, Material = c.Roof.Soft ? KitMaterial.Slate : c.Roof.Material, Tint = c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint }, boards, null, 1, 1, 0.3f);
            using (m.At(0, 0, zc)) if (more % 2 == 0 || c.East) NorseVane(m, top.Ridge, 0.9f, c.Look); else using (m.At(0, top.Ridge - 0.2f, 0)) NorseDragon(m, 1.0f, c.Trim);
            Stacks(b, z0 + 4.4f, 2.4f);
        }

        // Wares on their way in, and a dry step before the gate.
        float street = kind == 3 ? 5.1f : z1;
        if (m.Near) m.Block(KitMaterial.Ashlar, c.Look.Dressed, gate, 0, street + 0.3f, 2.5f, 0.14f, 0.6f);
        float x_ = gate + (gate * side > 0 ? -1 : 1) * side * 1.75f;
        if (kind != 0 || gate == 0)
        {
            NorseCask(m, x_, 0, street + 0.4f, 0.33f, 0.9f, wood);
            if (more % 2 == 0) NorseCask(m, x_ + Math.Sign(x_ - gate) * 0.72f, 0, street + 0.42f, 0.3f, 0.8f, wood);
            else for (int i = 0; i < 2; i++) NorseSack(m, x_ + Math.Sign(x_ - gate) * (0.62f + i * 0.5f), 0, street + 0.38f + i * 0.08f, 0.26f, Rgb(0.95f, 0.88f, 0.74f));
        }
        NorseSign(m, gate + (gate > 0 ? -1 : 1) * 1.55f, ground - 0.15f, street, 0.95f, more % 2 == 0 ? NorseEmblem.Key : NorseEmblem.Fish, c.Trim, c.Leaf);
        m.Anchor("torch", new(gate + (gate > 0 ? -1 : 1) * 1.4f, 2.4f, street + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.5f, 6.5f);
        return m.Mesh;

        // Beasts wind along the board under the first floor of a Norse house.
        void Carved(NorseFrame b)
        {
            if (c.East || !m.Near || more % 2 == 1) return;
            NorseKnot(m, b.Side(0, ground), -b.Width / 2 + 0.2f, 0.09f, b.Width / 2 - 0.2f, 0.09f, 0.07f, c.Look.Post, 0.065f);
        }

        void Stacks(NorseFrame b, float z, float x)
        {
            b.Stack(-side * x, z, kind == 3 ? 0.1f : 0.6f, 0.95f, c.FlueWork, c.Flue);
            if (more % 2 == 0) b.Stack(side * x, z + 0.8f, kind == 3 ? 0 : 0.35f, 0.75f, c.FlueWork, c.Flue, true);
        }
    }

    private static KitMesh NorseMerchantHouse(int seed, int lod)
    {
        var rng = new Rng(seed * 389 + 83);
        return NorseTrader(new Mason("norse merchant house", seed, lod), seed, rng, NorseHome.Of(seed, 17, rng));
    }

    private static KitMesh SlavicMerchantHouse(int seed, int lod)
    {
        // Of the old chambers with their barrel roofs and roofed stairs every town has some.
        if (seed % 4 == 3 && seed / 4 % 3 < 2) return SlavicChambers(seed / 4, lod);
        var rng = new Rng(seed * 397 + 89);
        return NorseTrader(new Mason("slavic merchant house", seed, lod), seed, rng, SlavicHome(seed, 18, rng));
    }
}
