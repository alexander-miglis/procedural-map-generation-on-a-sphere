// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Houses of many hands: what the poor share, and the great house about its yard. Both peoples of the north build them so.
public static partial class Architecture
{
    /// <summary>The way a gable is ended by the people whose house it is.</summary>
    private static void NorseFinish(Mason m, NorseFrame b, NorseHome c, int kind, float verge) 
    {
        if (c.East) SlavicTowel(m, b, c, verge);
        else NorseFinial(m, b, c, kind, verge);
    }

    /// <summary>
    /// A tenement: a tall house with a low one leant on it and stairs between, galleries in front of every floor, three
    /// gables of three builders, or two wings about a slip of a court with the washing across it.
    /// </summary>
    private static KitMesh NorseRookery(Mason m, int seed, Rng rng, NorseHome c)
    {
        int kind = seed % 4, tall = c.Main.Stuff == NorseStuff.Round ? 0 : NorseDeal(seed, 7, 2);
        const float hw = 4.98f, hd = 6;
        float side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.45f, 2.65f), h = Draw(rng, 2.25f, 2.4f);
        uint wood = c.Look.Post;
        Opening pane = c.Pane(0.68f, 0.85f) with { Y = 1.0f, Frame = 0.08f }, shut = c.Hatch(1.0f, 0.62f, 0.85f) with { Frame = 0.08f }, door = c.Door(0, 0.88f, 1.86f) with { Y = 0.02f, Fill = Fill.Boards, Frame = 0.1f };
        // No two windows in a row are kept alike: one is boarded up, one has shutters, one was never cut.
        IEnumerable<Opening> Holes(int n, float w, int salt) => Row(n, w, pane).Select((o, i) => ((i * 3 + salt + seed) % 7) switch { 1 => shut with { X = o.X, Y = 1 }, 3 => o with { Shutters = c.Leaf, W = 0.6f }, 5 => o with { H = 0.6f, Y = 1.25f }, _ => o });
        NorseCover patched = c.Roof with { Tint = Times(c.Roof.Tint, 0.88f) };

        void Low(NorseFrame b, float x0, float x1, int floors, float reach, float over)
        {
            // Stairs go up along the front to and fro, each flight ending on a gallery that covers the rest of the width.
            float run = Math.Min(2.7f, (x1 - x0) * 0.55f), z = b.Z1;
            for (int k = 1; k < floors; k++)
            {
                float y0 = k == 1 ? 0 : ground + (k - 2) * h, y1 = ground + (k - 1) * h;
                bool right = (k + (side > 0 ? 0 : 1)) % 2 == 1;
                float a = right ? x0 : x1, e = right ? x0 + run : x1 - run;
                NorseStairs(m, a + (right ? 0.009f : -0.009f), y0, e, y1, z + 0.075f, z + reach - 0.141f, wood, wood);
                // What the next gallery stands on where this one leaves room for the stairs.
                if (k + 1 < floors && m.Near) m.Beam(KitMaterial.Timber, wood, new(right ? x0 + 0.08f : x1 - 0.08f, k == 1 ? 0 : y1 - 0.14f, z + reach - 0.05f), new(right ? x0 + 0.08f : x1 - 0.08f, y1 + h - 0.14f, z + reach - 0.05f), 0.15f, 0.15f, false);
                float top = k == floors - 1 ? b.Y - reach * over + 0.04f : y1 + h - 0.14f;
                NorseGallery(m, b.Side(0), (right ? e : x0) - (b.X0 + b.X1) / 2, (right ? x1 : e) - (b.X0 + b.X1) / 2, y1 + 0.005f, reach, top, k == 1 ? 0 : y1 - 0.14f, 2, (seed + k) % 3 == 0 ? NorseRail.Boards : NorseRail.Bars, wood, wood, right ? 2 : 1);
            }
        }
        IEnumerable<Opening> Doors(float w, int k, int salt) => [door with { X = -w * 0.3f }, door with { X = w * 0.3f }, .. Holes(2, w * 0.35f, salt + k), .. w > 7 ? [pane with { X = -w * 0.44f }, pane with { X = w * 0.44f }] : (IEnumerable<Opening>)[]];

        if (kind == 0)
        {
            float cut = side * 0.45f, z1 = 5.35f;
            NorseFrame b = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, -5.6f, z1, NorseBothSides), low = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, -5.6f, 4.2f, side > 0 ? Sides.Left : Sides.Right);
            low.Skip = side > 0 ? Sides.Right : Sides.Left;
            b.Limit = hd + 0.9f;
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Door(-1.2f, 0.95f, 1.95f), .. Holes(1, w, 1).Select(o => o with { X = 0.2f }), c.Door(1.42f, 0.9f, 1.9f)] : s == 2 ? Holes(2, w, 2) : []);
            for (int k = 1; k < 4 + tall; k++) { int f = k; b.Raise(h, c.Main, (s, w) => s == 0 ? Holes(3, w, f * 2) : s == 2 ? Holes(2, w, f) : [pane], k == 2 ? 0.3f : 0); }
            b.Cover(false, b.Width / 2 * Draw(rng, 0.9f, 1.25f), c.Roof, c.Main, s => [pane with { Y = 0.5f }], seed / 8 % 2 == 0 ? 0 : 0.4f, 0, 0.014f, 0.35f, 0, seed / 8 % 2 == 0 ? 0.22f : 0);
            low.Raise(ground, c.Foot, (s, w) => s == 0 ? Doors(w, 0, 3) : s == 2 ? Holes(2, w, 5) : []);
            for (int k = 1; k < 3; k++) { int f = k; low.Raise(k == 2 ? h + 0.35f : h, c.Main with { Tint = Times(c.Main.Tint, 0.9f) }, (s, w) => s == 0 ? Doors(w, f, 4) : s == 2 ? Holes(2, w, f) : []); }
            float pitch = Draw(rng, 0.55f, 0.7f);
            (low.Skip, low.Blank) = (Sides.None, NorseBothSides);
            low.Cover(true, low.Deep / 2 * pitch, patched, c.Main, null, 0, -1, 1.35f, 0.014f, 0, 0.2f);
            Low(low, low.X0 + 0.02f, low.X1 - 0.02f, 3, 1.2f, pitch);
            b.Stack((b.X0 + b.X1) / 2 + side, -2, 0.7f, 0.8f, c.FlueWork, c.Flue);
            low.Stack((low.X0 + low.X1) / 2 - side * 0.6f, -1.5f, 0.8f, 0.7f, c.FlueWork, c.Flue, true);
            NorseMend(m, b.Side(0, ground + h), 0.05f, 0.2f, 0.7f, 1.6f, Rgb(0.95f, 0.86f, 0.74f));
            NorseWashing(m, new(b.X0 + 0.3f, ground + 2 * h - 0.1f, z1 + 0.62f), new(b.X1 - 0.3f, ground + 2 * h, z1 + 0.62f), 0.8f, seed);
        }
        else if (kind == 1)
        {
            int n = 3 + tall;
            // Behind galleries nobody shows his studs.
            if (c.Main.Timbered) c = c with { Main = c.Main with { Stuff = c.Main.Stuff == NorseStuff.Framed ? NorseStuff.Plaster : NorseStuff.Brick } };
            NorseFrame b = c.Frame(m, -hw, hw, -5.6f, 4.3f, NorseBothSides);
            float pitch = Draw(rng, 0.62f, 0.8f), last = h + 0.45f;
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? Doors(w, 0, 1) : s == 2 ? Holes(4, w, 2) : []);
            for (int k = 1; k < n; k++) { int f = k; b.Raise(k == n - 1 ? last : h, c.Main, (s, w) => s == 0 ? Doors(w, f, 1) : s == 2 ? Holes(4, w, f) : [pane]); }
            b.Cover(true, b.Deep / 2 * pitch, c.Roof, c.Main, s => [pane with { Y = 0.7f }], 0, -1, 1.4f, 0.014f, 0, 0.28f);
            Low(b, -hw + 0.02f, hw - 0.02f, n, 1.25f, pitch);
            for (int i = 0; i < 2; i++) b.Dormer((i * 2 - 1) * (1.9f + tall), 0.9f, 1.3f, 0.95f, 0.6f, c.Main, patched, [pane with { Y = 0.12f, H = 0.7f }], i == seed / 4 % 2);
            foreach (float x in (ReadOnlySpan<float>)[-3.1f, 0.4f, 3.3f]) b.Stack(x, -1.9f + x * 0.1f, 0.5f + x * 0.06f, 0.68f, c.FlueWork, c.Flue, x == 0.4f);
            NorseWashing(m, new(-hw + 3.0f, ground + h + 0.1f, 5.62f), new(hw - 0.4f, ground + h + 0.15f, 5.62f), 0.75f, seed);
        }
        else if (kind == 2)
        {
            ReadOnlySpan<float> cuts = side > 0 ? [-hw, -1.75f, 1.35f, hw] : [-hw, -1.35f, 1.75f, hw];
            for (int i = 0; i < 3; i++)
            {
                int at = i, floors = i == 1 ? 3 + tall : (i == 0) == side > 0 ? 3 : 4 - tall;
                NorseHome d = i == 1 ? c : c with { Main = c.Main with { Tint = i == 0 ? Times(c.Main.Tint, 0.84f) : Mix(c.Main.Tint, Rgb(0.94f, 0.86f, 0.74f), 0.55f) }, Roof = i == 0 ? c.Roof : patched };
                NorseFrame b = d.Frame(m, cuts[i], cuts[i + 1], -5.6f + i % 2 * 0.3f, 5.0f + (i == 1 ? 0.05f : i * 0.12f), NorseBothSides);
                b.Limit = hd + 0.9f;
                b.Raise(ground + i * 0.06f, c.Foot, (s, w) => s == 0 ? [door with { X = -0.7f, Y = 0, H = 1.95f }, .. Holes(1, w, at).Select(o => o with { X = 0.75f })] : s == 2 ? Holes(1, w, at) : []);
                for (int k = 1; k < floors; k++)
                {
                    int f = k;
                    b.Raise(h, d.Main, (s, w) => s == 0 ? at == 1 && f == 1 ? [door with { X = 0.55f }, pane with { X = -0.8f }] : Holes(2, w, f + at) : s == 2 ? Holes(1, w, f) : [pane], (k + at) % 3 == 1 ? 0.28f : 0);
                }
                bool cross = i == (seed / 4 % 3);
                b.Cover(cross, cross ? b.Deep / 2 * 0.62f : b.Width / 2 * Draw(rng, 1.2f, 1.7f), d.Roof, d.Main, s => cross ? [] : [pane with { Y = 0.45f, W = 0.55f, H = 0.7f }], 0, 0, cross ? 0.35f : 0.014f, cross ? 0.014f : 0.35f, 0, 0.12f);
                b.Stack((cuts[i] + cuts[i + 1]) / 2 + 0.6f, -2.5f + i, 0.5f, 0.66f, c.FlueWork, c.Flue, i == 1);
                if (i == 2) NorseMend(m, b.Side(0, ground + h), 0, 0.15f, 0.55f, 1.5f, Rgb(0.95f, 0.86f, 0.74f));
            }
            float mid = (cuts[1] + cuts[2]) / 2;
            NorseStairs(m, mid - 2.9f, 0, mid - 0.15f, ground + 0.06f, 5.45f, 6.25f, wood, wood);
            NorseGallery(m, new Facade(new(0, 0, 5.05f), Vector3.UnitX), mid - 0.15f, mid + 1.4f, ground + 0.06f, 1.22f, ground + 1.1f, 0, 1, NorseRail.Bars, wood, wood, 2);
            NorseWashing(m, new(-4.3f, ground + 2 * h - 0.2f, 6.05f), new(0.4f, ground + 2 * h - 0.35f, 6.1f), 0.85f, seed);
            NorseWashing(m, new(0.8f, ground + 2 * h - 0.3f, 6.1f), new(4.4f, ground + 2 * h - 0.1f, 6.0f), 0.7f, seed + 3);
        }
        else
        {
            const float court = 2.05f, back = 0.4f;
            int n = 3 + tall;
            NorseFrame b = c.Frame(m, -hw, hw, -5.6f, back, NorseBothSides);
            float pitch = Draw(rng, 0.7f, 0.95f);
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [door with { X = 0.9f, Y = 0 }, pane with { X = -0.9f }] : s == 2 ? Holes(4, w, 2) : []);
            for (int k = 1; k < n; k++) { int f = k; b.Raise(k == n - 1 ? h + 0.5f : h, c.Main, (s, w) => s == 0 ? [door with { X = 0.75f }, pane with { X = -0.95f }] : s == 2 ? Holes(2, w, f) : [pane]); }
            b.Cover(true, b.Deep / 2 * pitch, c.Roof, c.Main, s => [pane with { Y = 0.7f }], 0, -1, 0.4f, 0.014f, 0, 0.15f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                NorseFrame wing = c.Frame(m, s < 0 ? 0.006f - hw : court, s < 0 ? -court : hw - 0.006f, back, 5.3f, s < 0 ? Sides.Left : Sides.Right);
                wing.Skip = Sides.Back; wing.Limit = hd + 0.9f;
                int floors = s > 0 == side > 0 ? n : n - 1, one = s;
                wing.Raise(ground, c.Foot, (q, w) => q == 0 ? [door with { X = -one * 0.75f, Y = 0 }, pane with { X = one * 0.6f }] : [pane, door with { X = (one > 0 ? 1 : -1) * 1.6f, Y = 0 }]);
                for (int k = 1; k < floors; k++) { int f = k; wing.Raise(h, c.Main with { Tint = s == side ? c.Main.Tint : Times(c.Main.Tint, 0.9f) }, (q, w) => q == 0 ? Holes(2, w, f + one) : [pane], k == 1 ? 0.3f : 0); }
                // Its ridge runs back into the slope of the long roof.
                float peak = wing.Width / 2 * Draw(rng, 1.05f, 1.45f);
                wing.Close();
                wing.Z0 -= Math.Max(0.1f, (wing.Y + peak - b.Y) / pitch);
                bool cut = s > 0 == (seed / 8 % 2 == 0);
                wing.Cover(false, peak, s == side ? c.Roof : patched, c.Main, q => q == 0 ? [cut ? pane with { Y = 0.25f, H = 0.4f } : pane with { Y = 0.5f, W = 0.6f }] : [], cut ? 0.45f : 0, 0, 0.25f, 0.35f);
                wing.Stack((wing.X0 + wing.X1) / 2 + s * 0.5f, 2.6f, 0.6f, 0.68f, c.FlueWork, c.Flue, s != side);
                if (s > 0) NorseMend(m, wing.Side(0, ground), 0, 0.3f, 0.5f, 1.5f, Rgb(0.95f, 0.86f, 0.74f));
            }
            for (int k = 1; k < n; k++)
            {
                float y0 = k == 1 ? 0 : ground + (k - 2) * h, y1 = ground + (k - 1) * h;
                if (k == 1) NorseStairs(m, -court + 0.02f, y0, 0.35f, y1, back + 1.15f, back + 2.0f, wood, wood);
                NorseGallery(m, b.Side(0), -court + 0.01f, court - 0.01f, y1, 1.1f, y1 + h - (k == n - 1 ? 0.05f : 0.14f), k == 1 ? 0 : y1 - 0.14f, 2, NorseRail.Bars, wood, wood, 0);
                if (k < 3) NorseWashing(m, new(-court, y1 + 1.3f, 3.0f + k * 0.6f), new(court, y1 + 1.2f, 3.1f + k * 0.55f), 0.8f, seed + k);
            }
            b.Stack(-side * 1.4f, -2.4f, 0.6f, 0.75f, c.FlueWork, c.Flue);
        }
        if (m.Near) NorseCask(m, side * 0.15f, 0, 6.2f, 0.3f, 0.8f, wood);
        if (m.Near) NorseWoodpile(m, -side * 4.3f - 0.5f, -side * 4.3f + 0.5f, 0, kind == 3 ? 5.62f : kind == 1 ? 5.65f : 5.62f, 0.9f, 0.45f);
        m.Anchor("torch", new(side * 0.9f, 2.2f, 5.6f), Vector3.UnitZ);
        m.Mesh.Footprint = new(5, 6);
        return m.Mesh;
    }

    private static KitMesh NorseTenement(int seed, int lod)
    {
        var rng = new Rng(seed * 211 + 19);
        return NorseRookery(new Mason("norse tenement", seed, lod), seed, rng, NorseHome.Of(seed, 10, rng).Poor(seed + seed / 4, rng));
    }

    /// <summary>
    /// A great house about its yard. A gate passage leads in under the front range, which is one long roof, two gables with
    /// the gate between them, a tall house beside a low gate, or a tower over the gate; wings with galleries run back to the
    /// hall, and in the yard is a well or a tree.
    /// </summary>
    private static KitMesh NorseGreatYard(Mason m, int seed, Rng rng, NorseHome c)
    {
        const float hw = 8.48f, z1 = 9.55f, z0 = 4.3f, gate = 1.55f, high = 3.1f;
        int kind = seed % 4, n = 2 + NorseDeal(seed, 7, 2), yard = seed / 4 % 2;
        float side = (seed / 2 & 1) == 0 ? 1 : -1, g = kind is 1 or 3 ? 0 : side * 4.1f, h = Draw(rng, 2.55f, 2.8f), ground = high + 0.15f;
        if (c.Main.Stuff == NorseStuff.Round) n = 2;
        bool shutters = seed % 3 != 1;
        uint wood = c.Look.Post;
        Opening pane = c.Pane(0.95f, 1.2f, shutters), small = c.Pane(0.75f, 0.95f), light = c.Round(0.8f, 1.35f), hatch = c.Hatch(0.2f, 1.1f, 1.8f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };

        // The front: two blocks below with the passage between them, and over them houses side by side.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float a = s < 0 ? -hw : g + gate, e = s < 0 ? g - gate : hw;
            NorseFrame b = c.Frame(m, a, e, z0, z1, NorseBothSides);
            b.Raise(ground, c.Foot, (q, w) => q == 0 ? w > 4 ? [.. Row(w > 7 ? 3 : 2, w, small with { Y = 1.2f })] : [small with { Y = 1.2f }] : q == 2 ? [c.Door(0, 1.0f, 2.0f), .. w > 4 ? [small with { X = w * 0.3f }] : (IEnumerable<Opening>)[]] : []);
            b.Close();
        }
        NorseSoffit(m, g - gate, g + gate, z0, z1, ground + 0.004f, wood);
        const float thick = 0.6f;
        var arch = new Opening(0, 0, 2.5f, high - 0.35f, m.Far ? Head.Flat : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = c.East ? c.TrimWork : KitMaterial.Ashlar, FrameTint = c.East ? c.Trim : c.Look.Dressed, Frame = 0.26f, Depth = thick, Landmark = true };
        NorseCoat stone = c.Foot.Stuff == NorseStuff.Logs ? new(NorseStuff.Rubble, c.Look.Stone, wood) : c.Foot;
        m.Wall(new Facade(new(g, 0, z1), Vector3.UnitX), 2 * gate, ground, [arch], stone.Material, stone.Tint, false);
        if (!m.Far) m.Wall(new Facade(new(g, 0, z1 - thick), -Vector3.UnitX), 2 * gate, ground, [arch with { Frame = 0, Depth = 0 }], stone.Material, Times(stone.Tint, 0.85f), false);
        if (m.Near) foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            // The two leaves of the gate stand open against the passage walls.
            float x = g + s * (gate - 0.09f);
            m.Box(KitMaterial.Planks, c.Leaf, new(Math.Min(x, x - s * 0.08f), 0.05f, z1 - thick - 1.35f), new(Math.Max(x, x - s * 0.08f), high - 0.45f, z1 - thick - 0.05f), Sides.None, Vector3.UnitY);
        }
        m.Anchor("door", new(g, 0, z1 - thick), Vector3.UnitZ);

        IEnumerable<Opening> Front(int s, float w, int k, int count) => s switch { 0 => Row(count, w, pane with { Shutters = w < 2.2f * count ? 0 : pane.Shutters }).Select((o, i) => (i * 2 + k + seed) % 5 == 0 ? light with { X = o.X } : o), 2 => Row(Math.Max(1, count - 1), w, small), _ => [] };
        NorseFrame House(float a, float e, int floors, int count, bool gable, float jetty, float clip = 0)
        {
            NorseFrame b = c.Frame(m, a, e, z0, z1, NorseBothSides);
            b.Clear = 0; b.Limit = 10.9f; b.Y = ground;
            for (int k = 1; k < floors; k++) { int f = k; b.Raise(h, c.Main, (s, w) => Front(s, w, f, count), k == 1 ? jetty : 0); }
            float rise = gable ? b.Width / 2 * Draw(rng, 1.15f, 1.45f) : b.Deep / 2 * Draw(rng, 0.95f, 1.2f);
            b.Cover(!gable, rise, c.Roof, c.Main, s => gable ? [s == 0 ? hatch with { Y = 0.4f } : small with { Y = 0.7f }] : [small with { Y = 0.8f }], clip, -1, gable ? 0.014f : 0.45f, gable ? 0.45f : 0.014f);
            return b;
        }
        switch (kind)
        {
            case 0:
            {
                NorseFrame b = House(-hw, hw, n, 6, false, 0.35f);
                b.Dormer(g, 0, 3.6f, 1.5f, 2.2f, c.Main, little, [hatch], false, 0.4f);
                for (int i = 0; i < 3; i++) b.Dormer(-side * (0.2f + i * 3.0f), 0.8f, 1.5f, 1.1f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.8f }], seed / 4 % 2 == 1);
                using (m.At(g, 0, 0)) NorseHoist(m, b.Y + 2.5f, b.Z1, 0.85f, wood, c.Look.Shingle, true);
                b.Stack(-side * 6.2f, 6.4f, 0.6f, 0.95f, c.FlueWork, c.Flue); b.Stack(side * 7.2f, 6.2f, 0.5f, 0.8f, c.FlueWork, c.Flue);
                break;
            }
            case 1:
            {
                NorseFrame l = House(-hw, -gate - 0.3f, n + (side > 0 ? 1 : 0), side > 0 ? 3 : 2, true, 0.35f, seed / 4 % 4 == 2 ? 0.4f : 0), r = House(gate + 0.3f, hw, n + (side > 0 ? 0 : 1), side > 0 ? 2 : 3, true, 0.35f), mid = House(-gate - 0.3f, gate + 0.3f, n, 2, false, 0);
                if (seed / 4 % 4 != 2) NorseFinish(m, l, c, 1 + seed / 4 % 3, 0.45f);
                NorseFinish(m, r, c, 1 + seed / 4 % 3, 0.45f);
                mid.Dormer(0, 0.6f, 1.4f, 1.1f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.8f }]);
                l.Stack(-6.4f, 6.6f, 0.6f, 0.9f, c.FlueWork, c.Flue); r.Stack(6.4f, 6.8f, 0.6f, 0.9f, c.FlueWork, c.Flue);
                break;
            }
            case 2:
            {
                float cut = g - side * (gate + 0.35f), far = g + side * (gate + 0.3f);
                NorseFrame b = House(side > 0 ? -hw : cut, side > 0 ? cut : hw, n + 1, 4, true, 0.4f, seed / 8 % 2 == 0 ? 0 : 0.35f), low = House(Math.Min(cut, side * hw), Math.Max(cut, side * hw), n - 1, 2, false, 0);
                if (seed / 8 % 2 == 0) NorseFinish(m, b, c, 1 + seed / 4 % 3, 0.45f);
                using (m.At((b.X0 + b.X1) / 2, 0, 0)) NorseHoist(m, b.Y + 2.6f, b.Z1, 0.8f, wood, c.Look.Shingle, true);
                b.Stack(-side * 5.6f, 6.8f, 0.7f, 1.0f, c.FlueWork, c.Flue); low.Stack(far + side * 1.4f, 6.4f, 0.6f, 0.75f, c.FlueWork, c.Flue);
                break;
            }
            default:
            {
                NorseFrame l = House(-hw, -gate - 0.5f, n, 3, false, 0.3f), r = House(gate + 0.5f, hw, n, 3, false, 0.3f), t = c.Frame(m, -gate - 0.5f, gate + 0.5f, z0, z1 + 0.36f, c.Main.Stuff == NorseStuff.Round ? NorseBothSides : Sides.None);
                (t.Y, t.Clear) = (ground + 0.003f, 0);
                NorseSoffit(m, t.X0, t.X1, z1, t.Z1, ground + 0.01f, wood);
                t.Raise(h * (n - 1) + 1.6f, c.Main, (s, w) => s == 0 ? [pane with { Shutters = 0, Uprights = 2, W = 1.8f }, .. n > 2 ? [pane with { Y = h + 0.95f, Shutters = 0, Uprights = 2, W = 1.8f }] : (IEnumerable<Opening>)[]] : s == 2 ? [small] : []);
                t.Reach(0.25f, 0.25f, wood, 0.25f);
                t.Blank = Sides.None;
                t.Raise(2.4f, c.Boards, (s, w) => Row(3, w, light with { Y = 0.65f }));
                t.Cover(false, Draw(rng, 3.6f, 5.4f), c.Roof, c.Boards, null, 1, 1, 0.4f);
                using (m.At(0, 0, (t.Z0 + t.Z1) / 2)) NorseVane(m, t.Ridge - 0.1f, 1.1f, c.Look);
                l.Dormer(-5.2f, 0.7f, 1.5f, 1.1f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.8f }]); r.Dormer(5.2f, 0.7f, 1.5f, 1.1f, 0.8f, c.Main, little, [small with { Y = 0.18f, H = 0.8f }]);
                l.Stack(-6.6f, 6.4f, 0.6f, 0.9f, c.FlueWork, c.Flue); r.Stack(4.3f, 6.2f, 0.5f, 0.8f, c.FlueWork, c.Flue);
                break;
            }
        }

        // The wings, lower than the front, and their galleries over the yard.
        const float inner = 4.7f, end = -4.7f;
        float walk = ground + 0.1f, up = Math.Min(h, 2.6f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            int face = s < 0 ? 1 : 3;
            bool loggia = s == side || seed / 8 % 2 == 0;
            NorseFrame b = c.Frame(m, s < 0 ? -hw + 0.02f : inner, s < 0 ? -inner : hw - 0.02f, end, z0, s < 0 ? Sides.Left : Sides.Right);
            b.Raise(walk, c.Foot, (q, w) => q == face ? [c.Door(-2.4f, 1.0f, 2.0f), new Opening(1.6f, 0, 2.2f, 2.3f, Head.Flat, Fill.Boards) { Tint = c.Leaf, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.16f, Depth = 0.2f }] : [], 0, 3, 1, true);
            b.Raise(up, c.Main, (q, w) => q == face ? loggia ? [c.Door(0.5f, 0.95f, 1.95f) with { Y = 0.03f }, small with { X = -2.6f }, small with { X = 3.0f }] : Row(3, w, pane with { Head = Head.Flat }) : [], 0, 3, 1, true);
            float rise = b.Width / 2 * 0.955f, fall = rise / (b.Width / 2);
            b.Cover(false, rise, c.Roof, c.Main, null, 0, 0, loggia ? 1.3f : 0.4f, 0.2f);
            if (loggia) NorseGallery(m, b.Side(face), -4.4f, 4.4f, walk, 1.15f, b.Y - 1.1f * fall + 0.05f, 0, 4, (NorseRail)(1 + (seed / 4 + (s > 0 ? 1 : 0)) % 3), wood, c.Trim, 0, c.TrimWork);
            b.Stack(s * 7.2f, -0.6f, 0.6f, 0.7f, c.FlueWork, c.Flue, true);
        }

        // The hall across the back, with its own stair and porch.
        NorseFrame hall = c.Frame(m, -hw, hw, -9.75f, end, NorseBothSides);
        hall.Clear = 0;
        hall.Raise(ground - 0.3f, stone, (s, w) => s == 0 ? [c.Door(-side * 2.4f, 1.0f, 1.9f), small with { X = side * 2.6f, Y = 1.3f }] : s == 2 ? Row(2, w, small) : []);
        float floor = ground - 0.3f;
        hall.Raise(4.0f, c.Main, (s, w) => s == 0 ? [c.Door(0, 1.33f, 2.4f, true) with { Y = 0.02f }, light with { X = -2.93f, W = 1.0f, H = 2.1f }, light with { X = 2.93f, W = 1.0f, H = 2.1f }] : s == 2 ? Row(3, w, pane with { H = 1.7f, Shutters = 0, Head = Head.Flat }) : []);
        hall.Cover(true, hall.Deep / 2 * Draw(rng, 1.25f, 1.5f), c.Roof, c.Main, s => [light with { Y = 0.9f }], seed / 4 % 3 == 1 ? 0.4f : 0, -1, 0.45f, 0.014f);
        hall.Stack(-side * 5, -7.6f, 0.7f, 1.1f, c.FlueWork, c.Flue); hall.Stack(side * 5.4f, -7.0f, 0.5f, 0.9f, c.FlueWork, c.Flue);
        uint step = c.East ? c.Look.Dressed : c.Look.Stone;
        NorseStairs(m, side * 4.4f, 0, side * 0.9f, floor, end + 0.06f, end + 1.2f, step, wood, KitMaterial.Rubble);
        if (!m.Far) m.Box(KitMaterial.Rubble, step, new(-1.0f + (side < 0 ? 0.1f : 0), 0, end), new(1.0f - (side > 0 ? 0.1f : 0), floor + 0.015f, end + 1.2f), Sides.Bottom | Sides.Back);

        if (!m.Far) m.Quad(KitMaterial.Cobble, Rgb(0.92f, 0.88f, 0.82f), new(-inner, 0.02f, z0), new(inner, 0.02f, z0), new(inner, 0.02f, end), new(-inner, 0.02f, end));
        if (!m.Far) m.Quad(KitMaterial.Cobble, Rgb(0.86f, 0.82f, 0.76f), new(g - gate, 0.02f, z1), new(g + gate, 0.02f, z1), new(g + gate, 0.02f, z0), new(g - gate, 0.02f, z0));
        float wx = -side * 1.5f;
        if (yard == 0)
        {
            using var _ = m.At(wx, 0, 0.6f);
            if (!m.Far) WellRing(m, 0.95f, 0.9f, KitMaterial.Rubble, c.Look.Stone);
            if (!m.Far) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Timber, wood, new(s * 1.1f, 0, 0), new(s * 1.1f, 2.3f, 0), 0.16f, 0.16f, false);
            NorseShell(m, little with { Thick = 0.08f }, [[new(-1.5f, 2.1f, 0.9f), new(1.5f, 2.1f, 0.9f), new(1.5f, 2.9f, 0), new(-1.5f, 2.9f, 0)], [new(1.5f, 2.1f, -0.9f), new(-1.5f, 2.1f, -0.9f), new(-1.5f, 2.9f, 0), new(1.5f, 2.9f, 0)]], 0.1f, 2.2f, KitMaterial.Planks, wood);
        }
        else NorseTree(m, wx, 0.4f, 6.2f, Choose(rng, [Rgb(0.42f, 0.62f, 0.28f), Rgb(0.55f, 0.62f, 0.26f), Rgb(0.36f, 0.55f, 0.30f)]));
        for (int i = 0; i < (c.East ? 1 : 3) && m.Near; i++) NorseCask(m, side * (3.1f - i % 2 * 0.5f), 0, z0 - 0.6f - i * 0.62f, 0.32f, 0.85f, wood);
        NorseSign(m, g + gate + 0.5f, high + 0.1f, z1 + 0.02f, 0.85f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Look.Trim);
        m.Anchor("torch", new(g - gate - 0.35f, 2.4f, z1 + 0.15f), Vector3.UnitZ); m.Anchor("torch", new(g + gate + 0.35f, 2.4f, z1 + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(8.5f, 10);
        return m.Mesh;
    }

    private static KitMesh NorseCourtyardHouse(int seed, int lod)
    {
        var rng = new Rng(seed * 227 + 23);
        return NorseGreatYard(new Mason("norse courtyard house", seed, lod), seed, rng, NorseHome.Of(seed, 11, rng));
    }
}
