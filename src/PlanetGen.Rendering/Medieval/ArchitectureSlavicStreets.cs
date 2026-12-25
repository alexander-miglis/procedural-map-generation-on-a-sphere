// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The houses of a Slav street: tall brick gables with whitewashed blind arches, coloured wash, and log houses between them.
public static partial class Architecture
{
    /// <summary>
    /// A house of the row, its narrow side to the street. Those of brick or plaster end in a gable wall, a level one, or half a
    /// hip; those of logs in a barrel roof, a balcony under the boards, or a plain gable.
    /// </summary>
    /// <param name="floors">Storeys below the roof, for sixteen seeds.</param>
    /// <param name="party">Whether it stands between neighbours, wall to wall.</param>
    private static KitMesh SlavicRowHouse(string name, int seed, float width, float depth, ReadOnlySpan<int> floors, int salt, bool party, int lod)
    {
        var rng = new Rng(seed * 103 + salt);
        var m = new Mason(name, seed, lod);
        NorseHome c = SlavicHome(seed, salt, rng);
        bool logs = c.Main.Stuff == NorseStuff.Round, brick = c.Main.Stuff == NorseStuff.Brick;
        int n = floors[NorseDeal(seed, salt + 1, 16)], top = NorseDeal(seed, salt + 4, 4), front = NorseDeal(seed, salt + 2, 4), out_ = NorseDeal(seed, salt + 3, 4), extra = NorseDeal(seed, salt, 8);
        if (logs) n = Math.Min(n, 3 + seed / 4 % 2);
        // By itself it shows its logs all round: they are thicker, and a third floor stands on a ground floor of stone.
        if (logs && !party) c = c with { Carve = c.Carve with { Thick = n > 2 ? 0.50f : 0.40f }, Foot = n > 2 && c.Foot.Stuff == NorseStuff.Round ? new(NorseStuff.Plaster, Rgb(1, 0.97f, 0.91f), c.Look.Post) : c.Foot };
        var flank = (NorseFlank)(party ? 0 : NorseDeal(seed, salt + 6, 3));
        float side = Chance(rng, 0.5f) ? 1 : -1, wing = seed / 2 % 2 == 0 ? 1 : -1, hw = party ? width / 2 - 0.02f : width / 2 - (flank == NorseFlank.None ? 0.45f : 0.95f), hd = depth / 2, ground = Draw(rng, 2.75f, 3.15f), h = Draw(rng, 2.4f, 2.7f), pitch = Draw(rng, 1.25f, 1.75f);
        int bays = hw > 2.4f && (party || !logs || n < 3) ? 3 : 2;
        bool hatches = front == 2, shop = extra % 2 == 0, shutters = !logs && c.Arch == Head.Flat && front != 1;
        using var place = m.At(flank == NorseFlank.None ? 0 : -wing * 0.6f, 0, 0);
        float cell = 2 * hw / bays, wide = Math.Min(shutters ? cell * 0.45f : cell - 0.75f, 0.95f);
        NorseFrame b = c.Frame(m, -hw, hw, -hd + Draw(rng, 0.2f, 0.5f), hd - 0.35f - Draw(rng, 0, 0.3f), party ? NorseBothSides : Sides.None);
        b.Limit = hd + 0.9f;
        b.Pinnacles = seed % 2 == 0;
        Opening pane = c.Pane(wide, Math.Min(Draw(rng, 1.15f, 1.45f), h - 1.2f), shutters), hatch = c.Hatch(0.25f, 1.0f, 1.65f), small = c.Pane(0.65f, 0.85f);
        IEnumerable<Opening> Plain(int s, float w) => s == 2 ? Row(2, w, small with { Y = 1 }).Skip(seed % 2) : Row(party || logs ? 1 : 2, w, small with { Y = 1 });
        // The first floor has a door where the stairs come up.
        int built = flank == NorseFlank.None ? -1 : wing > 0 ? 1 : 3;
        IEnumerable<Opening> Flank(int k, float w) => k > 1 || flank != NorseFlank.Stairs ? Plain(built, w) : [c.Door(wing * (1.1f + (b.Z0 + b.Z1) / 2), 0.85f, 1.85f) with { Y = 0.03f, Fill = Fill.Boards }];
        float door = side * (hw - 0.85f), rest = -side * 0.62f;
        b.Raise(ground, c.Foot, (s, w) => s != 0 ? s == built ? [] : Plain(s, w).Take(1)
            : shop ? [c.Door(door, 1.0f, 2.1f, true), c.Shop(rest, 2 * hw - 2.2f, 1.3f)] : bays == 3 ? [c.Door(door, 1.05f, 2.15f, true), pane with { X = -side * hw * 0.08f, Shutters = 0 }, pane with { X = -side * hw * 0.68f, Shutters = 0 }] : [c.Door(door, 1.05f, 2.15f, true), pane with { X = rest, Shutters = 0, W = 1.0f }]);
        if (m.Near && c.Foot.Stuff != NorseStuff.Rubble) NorseFoot(m, b.Side(0), -hw + 0.01f, hw - 0.01f, 0.28f, 0.09f, c.Look.Stone);
        if (shop) NorseCounter(m, rest - hw + 1.1f, rest + hw - 1.1f, 0.93f, b.Z1, c.Look.Post, seed % 5);

        bool bay = !logs && extra is 1 or 5 && n > 2, balcony = logs && top is 1 or 2;
        for (int k = 1; k < n; k++)
        {
            int floor = k, kind = bay && k < 3 ? 4 : front;
            // Timber may stand out over the street, brick does not.
            float reach = bay && k > 1 || brick || c.Main.Stuff == NorseStuff.Plaster && out_ > 1 ? 0 : k == 1 ? 0.3f : out_ == 0 && k == 2 && !logs ? 0.22f : 0;
            b.Raise(h, c.Main, (s, w) => s == built ? Flank(floor, w) : s != 0 ? Plain(s, w) : kind switch
            {
                4 => bays == 3 ? [pane with { X = hw * 0.72f, Shutters = 0, W = 0.6f }, pane with { X = -hw * 0.72f, Shutters = 0, W = 0.6f }] : [pane with { X = -side * hw * 0.55f, Shutters = 0, W = 0.7f }],
                2 => bays == 3 ? [hatch, small with { X = hw * 0.68f }, small with { X = -hw * 0.68f }] : [hatch with { X = side * hw * 0.42f }, small with { X = -side * hw * 0.5f }],
                1 when !logs => floor % 2 == 1 ? [pane with { W = hw * 0.95f, Head = Head.Flat, Uprights = 3 }] : Row(bays + 1, w, pane with { W = 0.6f }),
                3 => Row(bays, w, pane).Where((_, i) => (i + floor) % bays != 0 || floor == 1),
                _ => Row(bays, w, pane)
            }, reach);
        }
        if (bay)
        {
            // Two floors of a bay beside the axis of the house.
            float x = bays == 3 ? 0 : side * hw * 0.42f;
            NorseBay(m, new Facade(b.Side(0).At(x, 0), Vector3.UnitX), ground + 0.55f, bays == 3 ? 1.9f : 1.6f, 0.62f, 2 * h - 1.0f, 2, c, true);
        }

        float verge = balcony ? 0.95f : 0.4f, rise = hw * pitch, eave = party ? 0.014f : 0.34f;
        Opening high = hatches ? c.Hatch(0.35f, 0.95f, 1.45f) : small with { Y = 0.55f, W = 0.75f, H = 1.0f, Head = c.Arch };
        float stack = b.Z0 + b.Deep * Draw(rng, 0.25f, 0.45f);
        if (logs && top == 0)
        {
            SlavicBarrelTop(m, b, c, hw * Draw(rng, 1.45f, 1.8f), party ? SlavicArch.Keel : SlavicArch.Barrel, seed % 8 < 4 ? Rgb(1, 0.94f, 0.86f) : Times(c.Carve.Log, 0.92f), true);
            if (extra % 3 != 0) SlavicBalcony(m, b.Side(0), -hw * 0.64f, hw * 0.64f, b.Y + 0.02f, Math.Min(0.8f, b.Limit - b.Z1), 0, c.Carve);
        }
        else
        {
            bool cut = !logs && c.Crown == SlavicPeak.None && top % 2 == 0;
            b.Cover(false, rise, c.Roof, c.Main, s => s == 2 ? [small with { Y = 0.6f }] : balcony ? [c.Hatch(0.04f, 0.8f, 1.7f), .. bays == 3 ? Row(2, hw * 1.4f, small with { Y = 0.5f, W = 0.45f, H = 0.6f }) : []] : [high], cut ? 0.45f : 0, 0, eave, verge, 0, cut || c.Crown != SlavicPeak.None ? 0 : Draw(rng, 0.02f, 0.12f));
            if (balcony) SlavicBalcony(m, b.Side(0), -hw * 0.72f, hw * 0.72f, b.Y + 0.02f, Math.Min(0.92f, b.Limit - b.Z1), rise * 0.28f, c.Carve);
            NorseFinish(m, b, c, 0, verge);
            if (hatches && !balcony) NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.3f : 2.05f), b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, false);
        }
        b.Stack(-side * hw * 0.5f, stack, 0.5f + 0.4f * (seed % 2), 0.7f, c.FlueWork, c.Flue);

        float sill = hd - 0.35f;
        if (shop) NorseSign(m, side * (hw - 1.66f), ground - 0.05f, hd - 0.4f, 0.95f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Leaf);
        if (extra == 2) NorseAwning(m, rest - hw + 1.0f, rest + hw - 1.0f, 2.5f, sill - 0.2f, 0.85f, Rgb(0.95f, 0.90f, 0.78f), seed % 2 == 0 ? Rgb(0.30f, 0.44f, 0.66f) : 0, c.Look.Post);
        if (extra is 1 or 4) NorseCask(m, -side * (hw - 0.45f), 0, hd + 0.2f, 0.29f, 0.8f, c.Look.Post);
        if (extra is 3 or 7) NorseBench(m, rest - 0.7f, rest + 0.7f, sill + 0.25f, c.Look.Post);
        NorseBesides(m, c, b, flank, wing, ground, n > 2);
        m.Anchor("torch", new(door - side * 0.75f, 2.1f, hd - 0.2f), Vector3.UnitZ);
        m.Mesh.Footprint = new(width / 2, depth / 2);
        return m.Mesh;
    }

    private static KitMesh SlavicNarrowHouse(int seed, int lod) => SlavicRowHouse("slavic narrow house", seed, 4.4f, 11, [3, 4, 4, 5, 3, 4, 3, 4, 4, 5, 3, 4, 4, 3, 4, 3], 0, true, lod);
    private static KitMesh SlavicTownHouse(int seed, int lod) => SlavicRowHouse("slavic town house", seed, 6.5f, 10, [2, 3, 2, 3, 3, 2, 4, 2, 3, 3, 2, 3, 2, 4, 3, 2], 20, false, lod);
    private static KitMesh SlavicTerracedHouse(int seed, int lod) => SlavicRowHouse("slavic terraced house", seed, 5.5f, 10, [2, 3, 3, 4, 3, 2, 3, 3, 4, 3, 2, 3, 3, 3, 2, 4], 5, true, lod);
}
