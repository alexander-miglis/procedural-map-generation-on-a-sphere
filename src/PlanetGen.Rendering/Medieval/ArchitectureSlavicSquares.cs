// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The broad houses of a Slav town, and those with a covered walk below, as they stand round its market.
public static partial class Architecture
{
    /// <summary>The same household in a house of round logs, whatever its walls were.</summary>
    private static NorseHome SlavicLogged(NorseHome c) => c.Main.Stuff == NorseStuff.Round ? c : c with
    {
        Main = new(NorseStuff.Round, c.Carve.Log, c.Look.Post), Trim = c.Carve.Paint, TrimWork = KitMaterial.Plaster, Crown = SlavicPeak.None, Arch = Head.Flat, Roof = c.Roof with { Edge = c.Carve.Paint, EdgeWork = KitMaterial.Plaster },
        Foot = c.Foot.Stuff == NorseStuff.Round || c.Foot == c.Main ? new(NorseStuff.Plaster, Rgb(1, 0.98f, 0.93f), c.Look.Post) : c.Foot
    };

    /// <summary>The same in brick, with one of the gables that go with it.</summary>
    private static NorseHome SlavicBricked(NorseHome c, Rng rng, SlavicPeak crown)
    {
        uint red = Times(SlavicRed(rng), 0.95f);
        if (c.Main.Stuff is NorseStuff.Brick or NorseStuff.Plaster) return c with { Crown = crown };
        return c with { Main = new(NorseStuff.Brick, red, c.Look.Post), Trim = Rgb(1, 0.98f, 0.93f), TrimWork = KitMaterial.Plaster, Crown = crown, Arch = Head.Pointed, FlueWork = KitMaterial.Brick, Flue = red };
    }

    /// <summary>A gateway in a front, with its doors far back in it.</summary>
    private static Opening SlavicGate(Mason m, NorseHome c, float x, float w = 2.5f, float h = 2.6f) => new(x, 0, w, h, m.Far ? Head.Flat : c.Arch == Head.Pointed ? Head.Pointed : Head.Round, m.Far ? Fill.Dark : Fill.Open) { FrameMaterial = c.TrimWork, FrameTint = c.Trim, Frame = 0.2f, Depth = 1.8f, Landmark = true };

    /// <summary>
    /// A broad house: two gables of two owners side by side; long eaves with one great gable in them; rooms of logs under two
    /// roofs that do not match, with a gallery; or a level brick wall with a blind arcade that hides the roof.
    /// </summary>
    private static KitMesh SlavicWideHouse(int seed, int lod)
    {
        const int salt = 2;
        var rng = new Rng(seed * 137 + 9);
        var m = new Mason("slavic wide house", seed, lod);
        NorseHome c = SlavicHome(seed, salt, rng);
        int kind = seed % 4, n = NorseDeal(seed, 7, 2) + 2;
        const float hw = 5.48f, hd = 5, z0 = -4.75f;
        float z1 = 4.55f, side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.9f, 3.25f), h = Draw(rng, 2.45f, 2.7f);
        if (kind == 2) c = SlavicLogged(c);
        if (kind == 3) c = SlavicBricked(c, rng, SlavicPeak.Screen);
        bool shutters = c.Arch == Head.Flat && seed % 3 != 1;
        Opening pane = c.Pane(0.9f, 1.25f, shutters), small = c.Pane(0.65f, 0.85f), hatch = c.Hatch(0.25f, 1.05f, 1.7f);
        NorseCover little = c.Roof with { Thick = c.Roof.Thick * 0.8f };
        if (kind == 0)
        {
            NorseHome other = SlavicHome(seed + 21, salt + 3, rng);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                bool first = s == side;
                NorseHome d = first ? c : other;
                bool logs = d.Main.Stuff == NorseStuff.Round;
                int floors = first ? n : 5 - n;
                float a = s < 0 ? -hw : 0.01f, b1 = s < 0 ? -0.01f : hw, mid = (a + b1) / 2, half = (b1 - a) / 2;
                NorseFrame b = d.Frame(m, a, b1, z0, z1 - (first ? 0 : 0.25f), NorseBothSides);
                b.Limit = hd + 0.9f; b.Pinnacles = seed / 4 % 2 == 0;
                Opening light = d.Pane(0.85f, 1.2f, d.Arch == Head.Flat && first);
                b.Raise(ground, d.Foot, (q, w) => q == 2 ? [small] : q != 0 ? [] : first ? [SlavicGate(m, d, 0.35f * s, 2.4f)] : [d.Door(-s * 1.7f, 1.05f, 2.15f, true), d.Shop(s * 0.55f, 2.2f)]);
                if (first) { NorseGateway(m, mid + 0.35f * s, b.Z1, 2.4f, 2.6f, 1.8f, d.Leaf); m.Anchor("door", new(mid + 0.35f * s, 0, b.Z1 - 1.7f), Vector3.UnitZ); }
                else NorseCounter(m, mid + s * 0.55f - 1.05f, mid + s * 0.55f + 1.05f, 0.93f, b.Z1, d.Look.Post, seed % 5);
                for (int k = 1; k < floors; k++) b.Raise(h, d.Main, (q, w) => q is 1 or 3 ? [small] : q == 2 ? Row(2, w, small) : Row(3, w * 0.96f, light with { W = light.Shutters != 0 ? 0.7f : 0.85f }), k == 1 && d.Main.Stuff != NorseStuff.Brick ? 0.3f : 0);
                float rise = half * Draw(rng, 1.3f, 1.65f);
                if (logs && seed / 4 % 2 == 0)
                {
                    SlavicBarrelTop(m, b, d, rise * 1.1f, SlavicArch.Keel, Rgb(1, 0.94f, 0.86f), true);
                    using (m.At(mid, 0, 0)) SlavicBalcony(m, new Facade(new(0, 0, b.Z1), Vector3.UnitX), -half * 0.6f, half * 0.6f, b.Y + 0.02f, 0.75f, 0, d.Carve);
                }
                else
                {
                    b.Cover(false, rise, d.Roof, d.Main, q => q == 0 ? [first ? d.Hatch(0.35f, 0.95f, 1.45f) : small with { Y = 0.6f, H = 1.05f, Head = d.Arch }] : [small with { Y = 0.6f }], 0, -1, 0.014f, 0.4f);
                    NorseFinish(m, b, d, 0, 0.4f);
                }
                if (first) using (m.At(mid, 0, 0)) NorseHoist(m, b.Y + (d.Crown == SlavicPeak.Screen ? -0.3f : 2.1f), b.Z1, b.Limit - b.Z1, d.Look.Post, d.Look.Shingle, false);
                b.Stack(mid + s * half * 0.45f, z0 + 3.2f, 0.6f, 0.75f, d.FlueWork, d.Flue);
            }
        }
        else if (kind == 2)
        {
            // Two houses of logs grown together: a long low roof, and a taller part under a barrel or a gable of its own.
            float cut = side * 0.9f;
            NorseFrame low = c.Frame(m, side > 0 ? -hw : cut, side > 0 ? cut : hw, z0, 3.65f, NorseBothSides), b = c.Frame(m, side > 0 ? cut : -hw, side > 0 ? hw : cut, z0, z1, NorseBothSides);
            low.Clear = b.Clear = ground; low.Limit = b.Limit = hd + 0.9f;
            float lw = low.Width / 2, bw = b.Width / 2, lc = (low.X0 + low.X1) / 2, bc = (b.X0 + b.X1) / 2, pitch = Draw(rng, 0.8f, 1.05f);
            low.Raise(ground, c.Foot, (s, w) => s == 0 ? [SlavicGate(m, c, side * 1.35f, 2.4f), small with { X = -side * 1.1f, Y = 1.2f }, small with { X = -side * 2.4f, Y = 1.2f }] : s == 2 ? Row(2, w, small) : []);
            NorseGateway(m, lc + side * 1.35f, low.Z1, 2.4f, 2.6f, 1.8f, c.Leaf); m.Anchor("door", new(lc + side * 1.35f, 0, low.Z1 - 1.7f), Vector3.UnitZ);
            low.Raise(h + 0.3f, c.Main, (s, w) => s == 0 ? [c.Door(side * 2.05f, 0.95f, 1.95f) with { Y = 0.02f }, .. Row(3, w * 0.74f, pane with { Shutters = 0, W = 0.7f, H = 1.1f }).Select(o => o with { X = o.X - side * 0.75f })] : s == 2 ? Row(2, w, small) : []);
            low.Cover(true, low.Deep / 2 * pitch, c.Roof, c.Boards, null, 0, -1, 1.15f, 0.014f, 0.1f);
            // The gallery hangs before the rooms on turned posts.
            NorseGallery(m, new Facade(new(0, 0, low.Z1), Vector3.UnitX), low.X0 + 0.02f, low.X1 - 0.02f, ground + 0.02f, 1.0f, ground + h + 0.3f - 0.9f * pitch, 0, 4, NorseRail.Carved, c.Carve.Log, c.Trim, side > 0 ? 1 : 2, KitMaterial.Plaster);
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(-side * 0.7f, 2.0f), c.Door(side * 1.35f, 1.05f, 2.15f, true)] : s == 2 ? [small] : []);
            NorseCounter(m, bc - side * 0.7f - 0.95f, bc - side * 0.7f + 0.95f, 0.93f, z1, c.Look.Post, (seed + 1) % 5);
            for (int k = 1; k < 2 + n / 2; k++) b.Raise(h, c.Main, (s, w) => s == 0 ? Row(3, w * 0.94f, pane with { Shutters = 0, W = 0.75f, H = 1.1f }) : s == 2 ? [small] : [], k == 1 ? 0.25f : 0);
            float rise = bw * Draw(rng, 1.4f, 1.8f);
            if (seed / 4 % 4 is 0 or 3) SlavicBarrelTop(m, b, c, rise * 1.05f, SlavicArch.Keel, seed % 8 < 4 ? c.Carve.Accent : Rgb(1, 0.94f, 0.86f), true);
            else { b.Cover(false, rise, c.Roof, c.Boards, s => s == 0 ? [c.Hatch(0.04f, 0.8f, 1.75f)] : [small with { Y = 0.6f }], 0, 0, 0.014f, 0.95f); SlavicTowel(m, b, c, 0.95f); }
            using (m.At(bc, 0, 0)) SlavicBalcony(m, new Facade(new(0, 0, b.Z1), Vector3.UnitX), -bw * 0.68f, bw * 0.68f, b.Y + 0.02f, 0.9f, seed / 4 % 4 is 0 or 3 ? 0 : rise * 0.3f, c.Carve);
            b.Stack(bc - side * 0.8f, -1.6f, 0.5f, 0.75f, KitMaterial.Plaster, White);
            low.Stack(lc - side * 1.4f, -1.0f, 0.6f, 0.75f, KitMaterial.Plaster, White);
        }
        else
        {
            bool screen = kind == 3;
            NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
            b.Limit = hd + 0.9f; b.Pinnacles = true;
            float gate = side * (hw - 2.1f), shop = -side * (hw - 1.85f), reach = c.Main.Stuff == NorseStuff.Brick || screen ? 0 : 0.3f;
            b.Raise(ground, c.Foot, (s, w) => s == 2 ? Row(3, w, small) : s != 0 ? [] : [SlavicGate(m, c, gate), c.Door(side * 0.35f, 1.05f, 2.15f, true), c.Shop(shop, 2.2f)]);
            NorseGateway(m, gate, z1, 2.5f, 2.6f, 1.8f, c.Leaf); m.Anchor("door", new(gate, 0, z1 - 1.7f), Vector3.UnitZ);
            NorseCounter(m, shop - 1.05f, shop + 1.05f, 0.93f, z1, c.Look.Post, (seed + 2) % 5);
            int floors = screen ? n + 1 : c.Main.Stuff == NorseStuff.Round ? 3 : n + seed / 8 % 2, across = c.Main.Stuff == NorseStuff.Round ? 4 : 5;
            for (int k = 1; k < floors; k++) { int f = k; b.Raise(h, c.Main, (s, w) => s == 2 ? Row(3, w, small) : s != 0 ? [small] : screen ? Row(f == 1 ? 4 : 5, w * 0.94f, f == 1 ? pane with { W = 1.15f, H = 1.4f, Shutters = 0 } : pane with { Shutters = 0 }) : Row(across, w * 0.98f, pane), k == 1 ? reach : 0); }
            float rise = b.Deep / 2 * Draw(rng, 0.8f, 1.05f);
            if (screen)
            {
                // The wall runs level from neighbour to neighbour, and only the chimneys look over it.
                b.Cover(true, Math.Min(rise, 3.4f), c.Roof, c.Main, null, 0, -1, 0.014f, 0.014f);
                SlavicParapet(m, b.Side(0, b.Y), hw - 0.006f, 4.4f, SlavicPeak.Screen, new(c.Main.Material, m.Far ? c.Main.Afar : c.Main.Tint, c.TrimWork, c.Trim, new(c.Roof.Material, c.Roof.Tint), default, default), [], true);
                NorseBay(m, new Facade(new(gate, 0, b.Z1), Vector3.UnitX), ground + 0.5f, 2.1f, 0.7f, h - 0.4f, 1, c);
            }
            else
            {
                b.Cover(true, rise, c.Roof, c.Main, s => [small with { Y = 0.8f }], 0, -1, 0.45f, 0.014f);
                // One great gable carries the front on up through the eaves.
                float gx = side * (seed / 4 % 4 < 2 ? 1.2f : -1.0f), gw = 2.35f, up = 1.5f;
                NorseFrame g = c.Frame(m, gx - gw, gx + gw, b.Z1 - 4.2f, b.Z1 + 0.008f);
                g.Y = b.Y; g.Skip = Sides.Back; g.Limit = b.Limit; g.Pinnacles = seed / 4 % 2 == 1;
                if (g.Crown == SlavicPeak.Screen) g.Crown = SlavicPeak.Stepped;
                g.Raise(up, c.Main, (s, w) => s == 0 ? Row(3, w * 0.96f, small with { Y = 0.35f, W = 0.6f }) : []);
                float peak = gw * Draw(rng, 1.15f, 1.4f);
                g.Close(); g.Z0 = Math.Max(z0 + 0.6f, b.Z1 - (up + peak) / b.Slope - 0.3f);
                g.Cover(false, Math.Min(peak, b.Ridge - g.Y - 0.4f), little, c.Main, s => s == 0 ? [hatch with { Y = 0.39f, H = 1.35f, W = 0.9f }] : [], 0, 0, 0.25f, 0.4f);
                NorseFinish(m, g, c, 0, 0.4f);
                foreach (float x in (ReadOnlySpan<float>)[-4.2f, -2.4f, 2.4f, 4.2f])
                    if (MathF.Abs(x - gx) > gw + 0.9f) b.Dormer(x, 0.9f, 1.15f, 0.95f, 0.6f, c.Main.Stuff == NorseStuff.Round ? c.Boards : c.Main, little, [small with { Y = 0.18f, H = 0.7f, W = 0.6f }], seed / 4 % 2 == 0);
            }
            b.Stack(-side * 3.6f, z0 + 3.4f, 0.7f, 0.9f, c.FlueWork, c.Flue);
            b.Stack(side * 3.9f, z0 + 3.8f, 0.5f, 0.75f, c.FlueWork, c.Flue, true);
            NorseSign(m, shop + side * 1.45f, ground - 0.1f, z1 - 0.02f, 0.95f, (NorseEmblem)(seed * 7 % 12), c.Trim, c.Leaf);
        }
        if (seed % 3 == 0) NorseBench(m, -0.75f, 0.75f, z1 + 0.4f, c.Look.Post);
        m.Anchor("torch", new(0, 2.4f, z1 + 0.1f), Vector3.UnitZ);
        m.Mesh.Footprint = new(5.5f, 5);
        return m.Mesh;
    }

    /// <summary>
    /// A house over a covered walk: on turned and painted posts, as in the wooden towns; on pointed arches of brick; on round
    /// ones under wash, as at Krakow; or half-timbered on squared posts, as on the lower Vistula.
    /// </summary>
    private static KitMesh SlavicArcadeHouse(int seed, int lod)
    {
        const int salt = 8;
        var rng = new Rng(seed * 193 + 19);
        var m = new Mason("slavic arcade house", seed, lod);
        NorseHome c = SlavicHome(seed, salt, rng);
        int walk = seed % 4, n = 2 + NorseDeal(seed, 6, 2);
        const float hw = 3.98f, z0 = -5.6f, deep = 2.5f;
        float z1 = 5.55f, side = Chance(rng, 0.5f) ? 1 : -1, ground = Draw(rng, 3.05f, 3.35f), h = Draw(rng, 2.5f, 2.75f);
        SlavicPeak peak = (SlavicPeak)(1 + seed / 4 % 4);
        c = walk switch
        {
            0 => SlavicLogged(c), 1 => SlavicBricked(c with { Main = c.Main with { Stuff = NorseStuff.Boards } }, rng, peak == SlavicPeak.Keel ? SlavicPeak.Stepped : peak),
            2 => c.Main.Stuff == NorseStuff.Plaster ? c with { Crown = peak } : c with { Main = new(NorseStuff.Plaster, Choose(rng, [Rgb(1, 0.80f, 0.46f), Rgb(1, 0.97f, 0.90f), Rgb(0.96f, 0.70f, 0.58f), Rgb(0.72f, 0.84f, 0.76f)]), c.Look.Post), Trim = White, TrimWork = KitMaterial.Plaster, Crown = peak, Arch = Head.Round },
            _ => c with { Main = new(seed / 4 % 2 == 0 ? NorseStuff.FramedBrick : NorseStuff.Framed, seed / 4 % 2 == 0 ? SlavicRed(rng) : Rgb(1, 0.96f, 0.88f), c.Look.Post), Trim = White, TrimWork = KitMaterial.Plaster, Crown = SlavicPeak.None, Arch = Head.Flat }
        };
        bool logs = walk == 0, shutters = c.Arch == Head.Flat && !logs;
        Opening pane = c.Pane(0.9f, 1.3f, shutters), small = c.Pane(0.65f, 0.85f);
        NorseFrame shop = c.Frame(m, -hw, hw, z0, z1 - deep, NorseBothSides);
        NorseCoat below = logs ? c.Foot : walk == 3 ? c.Foot.Stuff == NorseStuff.Round ? new(NorseStuff.Brick, c.Flue, c.Look.Post) : c.Foot : c.Main;
        shop.Raise(ground, below, (s, w) => s == 0 ? [c.Shop(side * 2.0f, 2.6f, 1.4f), c.Door(-side * 0.35f, 1.1f, 2.15f, true), c.Shop(-side * 2.55f, 1.9f, 1.4f)] : s == 2 ? Row(2, w, small) : []);
        shop.Close();
        NorseCounter(m, side * 2.0f - 1.25f, side * 2.0f + 1.25f, 0.93f, shop.Z1, c.Look.Post, seed % 5);
        NorseCounter(m, -side * 2.55f - 0.9f, -side * 2.55f + 0.9f, 0.93f, shop.Z1, c.Look.Post, (seed + 2) % 5);
        NorseSoffit(m, -hw, hw, z1 - deep - 0.02f, z1, ground + 0.004f, c.Look.Post);
        if (walk is 1 or 2) NorseArches(m, hw, z1 - deep, z1, ground, 3, c.Main.Material, c.Main.Tint, walk == 1 ? Head.Pointed : Head.Round, c.TrimWork, c.Trim);
        else
        {
            int bays = walk == 0 ? 4 : 3;
            for (int i = 0; i <= bays; i++)
                NorsePillar(m, Math.Clamp(-hw + 2 * hw * i / bays, -hw + 0.3f, hw - 0.3f), z1 - 0.26f, 0, ground - 0.22f, walk == 0 ? 0.3f : 0.32f, walk == 0 ? KitMaterial.Plaster : KitMaterial.Timber, walk == 0 ? c.Carve.Paint : c.Look.Post, walk == 0, walk == 0 ? c.Carve.Accent : c.Look.Post, (i > 0 ? 1 : 0) | (i < bays ? 2 : 0));
            if (!m.Far) m.Box(walk == 0 ? KitMaterial.Plaster : KitMaterial.Timber, walk == 0 ? c.Carve.Accent : c.Look.Post, new(0.004f - hw, ground - 0.24f, z1 - 0.44f), new(hw - 0.004f, ground - 0.01f, z1 - 0.045f), Sides.Top, Vector3.UnitX);
        }

        NorseFrame b = c.Frame(m, -hw, hw, z0, z1, NorseBothSides);
        b.Limit = 6.9f; b.Y = ground; b.Pinnacles = seed / 8 % 2 == 0;
        bool bay = walk == 2 && seed / 4 % 2 == 1;
        for (int k = 1; k < n + 1; k++)
        {
            int f = k;
            b.Raise(h, c.Main, (s, w) => s == 2 ? Row(2, w, small) : s != 0 ? [small with { X = 1.5f }] : bay && f == 1 ? [pane with { X = -2.9f, W = 0.8f, Shutters = 0 }, pane with { X = 2.9f, W = 0.8f, Shutters = 0 }]
                : walk == 1 && f == 1 ? Row(3, w, pane with { W = 1.5f, H = 1.55f, Uprights = 2 }) : Row(f % 2 == 1 ? 4 : 3, w * 0.98f, pane with { W = f % 2 == 1 ? 0.8f : 0.9f }), k == 2 && walk == 3 ? 0.3f : 0, 4, seed / 4 % 4);
        }
        if (bay) NorseBay(m, new Facade(new(0, 0, b.Z1), Vector3.UnitX), ground + 0.5f, 3.0f, 0.8f, h - 0.35f, 1, c);
        float rise = hw * Draw(rng, 1.15f, 1.5f), stack = 0.6f;
        bool pair = seed / 4 % 4 == 2 && walk is 1 or 2, barrel = logs && seed / 4 % 2 == 0;
        if (pair)
        {
            b.Close();
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                NorseHome d = c with { Crown = walk == 1 ? SlavicPeak.Stepped : SlavicPeak.Keel };
                NorseFrame half = d.Frame(m, s < 0 ? -hw : 0.02f, s < 0 ? -0.02f : hw, b.Z0, b.Z1, NorseBothSides);
                (half.Limit, half.Y) = (b.Limit, b.Y);
                half.Cover(false, hw / 2 * 1.55f, c.Roof, c.Main, q => q == 0 ? [small with { Y = 0.5f, H = 0.95f, Head = c.Arch }] : []);
                if (s > 0) half.Stack(hw * 0.5f - side * 0.9f, z0 + 3.4f, stack, 0.8f, c.FlueWork, c.Flue);
            }
        }
        else
        {
            if (barrel) SlavicBarrelTop(m, b, c, rise * 1.05f, SlavicArch.Keel, seed / 8 % 2 == 0 ? Rgb(1, 0.94f, 0.86f) : c.Carve.Accent, true);
            else
            {
                bool cut = walk == 3 && seed / 8 % 2 == 1;
                b.Cover(false, rise, c.Roof, c.Main, s => s == 0 ? logs ? [c.Hatch(0.04f, 0.85f, 1.8f), .. Row(2, 4.4f, small with { Y = 0.45f, W = 0.55f })] : [c.Hatch(0.35f, 1.05f, 1.6f), .. Row(2, 4.6f, small with { Y = 0.5f, H = 1.0f, W = 0.7f, Head = c.Arch })] : [small with { Y = 0.7f }], cut ? 0.4f : 0, 0, 0.014f, logs ? 0.95f : 0.42f, 0, cut || c.Crown != SlavicPeak.None ? 0 : 0.1f);
                if (!cut) SlavicTowel(m, b, c, logs ? 0.95f : 0.42f);
                if (walk == 3 || walk == 1) NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.3f : 2.3f), b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, walk == 3 && !cut);
            }
            if (logs) SlavicBalcony(m, b.Side(0), -hw * 0.62f, hw * 0.62f, b.Y + 0.02f, 0.9f, barrel ? 0 : rise * 0.32f, c.Carve);
            b.Stack(-side * hw * 0.5f, z0 + 3.6f, stack, 0.85f, c.FlueWork, c.Flue);
        }
        NorseSign(m, side * 0.55f, ground - 0.3f, z1 - 0.02f, 0.9f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Leaf);
        NorseCask(m, -side * 3.5f, 0, z1 - deep + 0.45f, 0.3f, 0.85f, c.Look.Post);
        m.Anchor("torch", new(-side * 1.3f, 2.3f, z1 - deep + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4, 6);
        return m.Mesh;
    }
}
