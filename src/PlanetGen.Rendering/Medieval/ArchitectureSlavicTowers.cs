// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The Slav houses that are seen from afar down a street: those on its corners, and the towers of old families.
public static partial class Architecture
{
    /// <summary>A house's materials in the terms of the great buildings of its people.</summary>
    private static SlavicCoat SlavicCoatOf(Mason m, NorseHome c)
    {
        var skin = new SlavicSkin(c.Roof.Soft ? KitMaterial.Slate : c.Roof.Material, c.Roof.Soft ? c.Look.Shingle : c.Roof.Tint);
        return new(c.Main.Material, m.Far ? c.Main.Afar : c.Main.Tint, c.TrimWork, c.Trim, skin, skin, skin);
    }

    /// <summary>A small framed window on a turret, whose wall has no hole for it.</summary>
    private static void SlavicLight(Mason m, Facade f, float y, float w, float h, NorseHome c, bool drawn = true)
    {
        m.Anchor("window", f.At(0, y + h / 2, 0.1f), f.Out);
        if (m.Far || !drawn) return;
        const float edge = 0.09f;
        m.Quad(c.TrimWork, c.Trim, f.At(-w / 2 - edge, y - edge, 0.016f), f.At(w / 2 + edge, y - edge, 0.016f), f.At(w / 2 + edge, y + h + edge, 0.016f), f.At(-w / 2 - edge, y + h + edge, 0.016f));
        m.Quad(KitMaterial.Glass, White, f.At(-w / 2, y, 0.03f), f.At(w / 2, y, 0.03f), f.At(w / 2, y + h, 0.03f), f.At(-w / 2, y + h, 0.03f));
    }

    /// <summary>
    /// A house where two streets meet: a round turret on the corner beside a crowned gable; a gable for each street; a corner
    /// cut back behind one post; or a terem of logs with a balcony to both.
    /// </summary>
    private static KitMesh SlavicCornerHouse(int seed, int lod)
    {
        const int salt = 4;
        var rng = new Rng(seed * 157 + 13);
        var m = new Mason("slavic corner house", seed, lod);
        NorseHome c = SlavicHome(seed, salt, rng);
        int kind = seed % 4, n = 3 + NorseDeal(seed, 7, 2);
        var peak = (SlavicPeak)(1 + (seed / 4 + kind) % 4);
        const float hw = 3.78f, z0 = -3.8f, z1 = 3.75f;
        float side = (seed / 4 & 1) == 0 ? 1 : -1, ground = Draw(rng, 2.95f, 3.25f), h = Draw(rng, 2.5f, 2.75f);
        c = kind switch { 0 => SlavicBricked(c, rng, peak), 1 => SlavicBricked(c, rng, peak == SlavicPeak.Screen ? SlavicPeak.Stepped : peak), 3 => SlavicLogged(c), _ => c with { Crown = SlavicPeak.None, Arch = Head.Flat } };
        // Such houses take the mightiest pines.
        c = c with { Carve = c.Carve with { Thick = 0.42f } };
        int open = side > 0 ? 1 : 3;
        // Along the side the wall's x runs the other way on the right than on the left.
        float Fore(float z) => side > 0 ? -(z - (z0 + z1) / 2) : z - (z0 + z1) / 2;
        NorseFrame b = c.Frame(m, -hw, hw, z0, z1);
        b.Limit = 5.1f; b.Pinnacles = seed / 8 % 2 == 0;
        bool shutters = c.Arch == Head.Flat && seed % 3 != 0;
        Opening pane = c.Pane(0.9f, 1.3f, shutters), small = c.Pane(0.65f, 0.85f), hatch = c.Hatch(0.35f, 0.95f, 1.5f);
        if (kind == 2)
        {
            const float cut = 2.3f;
            NorseFrame back = c.Frame(m, -hw, hw, z0, z1 - cut), front = c.Frame(m, side > 0 ? 0.006f - hw : -hw + cut, side > 0 ? hw - cut : hw - 0.006f, z1 - cut, z1);
            back.Raise(ground, c.Foot, (s, w) => s == 0 ? [] : s == 2 ? Row(2, w, small) : [small]);
            back.Close();
            front.Skip = Sides.Back;
            front.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(-side * 0.6f, 2.4f)] : s == open ? [c.Door(0, 1.05f, 2.15f, true)] : []);
            front.Close();
            NorseCounter(m, (front.X0 + front.X1) / 2 - side * 0.6f - 1.1f, (front.X0 + front.X1) / 2 - side * 0.6f + 1.1f, 0.93f, z1, c.Look.Post, seed % 5);
            NorseSoffit(m, side > 0 ? hw - cut : -hw, side > 0 ? hw : -hw + cut, z1 - cut, z1, ground, c.Look.Post);
            NorsePillar(m, side * (hw - 0.26f), z1 - 0.26f, 0, ground - 0.23f, 0.36f, KitMaterial.Plaster, c.Carve.Paint, true, c.Look.Post, side > 0 ? 1 : 2);
            b.Y = ground;
        }
        else
        {
            b.Raise(ground, c.Foot, (s, w) => s == 0 ? [c.Shop(side * 2.0f, 2.2f), c.Door(-side * 0.7f, 1.05f, 2.15f, true), small with { X = -side * 2.6f, Y = 1.1f }]
                : s == open ? [c.Shop(Fore(z1 - 1.7f), 2.2f), small with { X = Fore(z0 + 2.4f), Y = 1.1f }] : s == 2 ? Row(2, w, small) : [small]);
            NorseCounter(m, side * 2.0f - 1.05f, side * 2.0f + 1.05f, 0.93f, z1, c.Look.Post, seed % 5);
        }
        float flue = z0 + 2.2f;
        if (kind == 3)
        {
            // A terem: on one roof two barrels cross, on the other sits a tent with a lookout.
            for (int k = 1; k < 3; k++) b.Raise(h + 0.1f, c.Main, (s, w) => s == 0 || s == open ? k == 1 ? [pane with { X = -2.4f, W = 0.75f }, c.Door(0, 0.9f, 1.95f) with { Y = 0.02f }, pane with { X = 2.4f, W = 0.75f }] : Row(s == 0 ? 3 : 2, w * 0.96f, pane with { W = 0.75f }) : k == 1 ? [small] : []);
            foreach (int s in (ReadOnlySpan<int>)[0, open]) SlavicBalcony(m, b.Side(s), -1.55f, 1.55f, ground + 0.03f, s == 0 ? 0.95f : 0.8f, 0, c.Carve);
            float mid = (z0 + z1) / 2;
            using var _ = m.At(0, 0, mid);
            if (seed / 4 % 2 == 0)
            {
                SlavicLook look = c.Carve;
                float rise = Draw(rng, 4.4f, 5.4f), hd = b.Deep / 2;
                b.Cap(m.Middle);
                uint field = seed / 8 % 2 == 0 ? Rgb(1, 0.94f, 0.86f) : look.Accent;
                // From afar the walls go up behind the foot of the roof, or the sky shows between.
                float top = b.Y, shy = m.Far ? 0.002f : 0;
                if (m.Far) b.Raise(0.04f, c.Main);
                b.Close(); b.Y = top;
                SlavicBarrelRoof(m, b.Width, top, shy - hd, hd - shy, rise, SlavicArch.Barrel, look, field, true, 0.4f);
                using (m.At(0, 0.02f, 0, QuarterTurn)) SlavicBarrelRoof(m, b.Deep, top, shy - hw, hw - shy, rise, SlavicArch.Barrel, look, field, true, 0.4f);
                (b.Ridge, b.Slope) = (b.Y + rise, 0);
                SlavicApple(m, 0, b.Ridge + 0.12f, hd + 0.2f, 0.2f);
            }
            else
            {
                b.Close();
                b.Cap();
                float tip = SlavicSpire(m, 0, b.Y, 0, 4, hw, Draw(rng, 5.4f, 6.6f), 0.45f, SlavicCoatOf(m, c).Roof, 1.35f, true);
                (b.Ridge, b.Slope) = (b.Y + 2.9f, 0);
                Flagpole(m, 0, tip - 0.1f, 0, 1.6f, c.Carve.Accent);
            }
            Chimney(m, -side * 2.2f, flue - mid, b.Y + 0.4f, b.Ridge + 0.5f, 0.7f, 0.7f, c.FlueWork, c.Flue);
        }
        else
        {
            for (int k = 1; k < n; k++)
            {
                int floor = k;
                b.Raise(h, c.Main, (s, w) => s == 2 ? Row(2, w, small) : s != 0 && s != open ? [small] : kind == 0 ? Row(3, w * 0.9f, pane with { Shutters = 0, W = 0.85f }).Where((_, i) => i != (s == 0 == side > 0 ? 2 : 0))
                    : Row(3, w * 0.98f, kind == 1 && floor == 2 && s == 0 ? pane with { W = 1.0f } : pane), 0);
            }
            float rise = kind == 2 ? Draw(rng, 3.8f, 4.8f) : hw * Draw(rng, 1.15f, 1.45f);
            b.Cover(false, rise, c.Roof, c.Main, s => [s == 0 && kind != 2 ? hatch : small with { Y = 0.45f, H = 0.9f }], kind == 2 ? 0.45f : 0, kind == 2 ? 0.45f : 0, 0.35f, 0.4f);
            if (kind == 0)
            {
                // The turret grows out of the corner above the shop and looks over the eaves.
                const float t = 1.08f;
                float x = side * (hw - 0.75f), z = z1 - 0.45f, top = b.Y + 2.3f;
                SlavicCoat coat = SlavicCoatOf(m, c);
                SlavicBartizan(m, x, z, t, ground + 0.7f, top, Draw(rng, 3.2f, 5.0f), coat, coat.Roof);
                for (int k = 1; k < n; k++)
                    foreach (int s in (ReadOnlySpan<int>)[0, 1]) SlavicLight(m, SlavicFacet(x, 0, z, t, s * side * MathF.PI / 2), ground + (k - 1) * h + 1.05f, 0.42f, 1.05f, c, s == 0 || m.Near);
                if (m.Near) for (int k = 1; k < n; k++) m.Lathe(c.TrimWork, c.Trim, x, z, 8, [new((t - 0.01f) * 1.082f, ground + k * h), new((t + 0.06f) * 1.082f, ground + k * h + 0.03f), new((t + 0.06f) * 1.082f, ground + k * h + 0.14f), new((t - 0.01f) * 1.082f, ground + k * h + 0.17f)], false, 0.5f);
            }
            else if (kind == 1)
            {
                NorseFrame wing = c.Frame(m, side > 0 ? 0 : -hw, side > 0 ? hw : 0, z1 - 6.2f, z1 - 0.75f);
                wing.Y = b.Y; wing.Skip = side > 0 ? Sides.Left : Sides.Right;
                wing.Cover(true, wing.Deep / 2 * b.Slope * 0.98f, c.Roof, c.Main, s => [hatch]);
                NorseHoist(m, b.Y + 2.2f, b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, false);
            }
            b.Stack(-side * hw * 0.5f, flue, 0.6f, 0.8f, c.FlueWork, c.Flue);
        }
        NorseSign(m, side * 0.3f, ground - 0.1f, z1, 0.95f, (NorseEmblem)(seed * 5 % 12), c.Trim, c.Leaf);
        NorseCask(m, -side * (hw - 0.4f), 0, z1 + 0.4f, 0.3f, 0.8f, c.Look.Post);
        m.Anchor("torch", new(-side * 1.6f, 2.3f, z1 + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(4.2f, 4.2f);
        return m.Mesh;
    }

    /// <summary>
    /// The tower of an old family: brick with tall blind arches under merlons and a spire; white walls with a timber loft and a
    /// tent, as at Pskov; logs in stages under a barrel; or narrow brick floors behind a crowned gable, a bay on its front.
    /// </summary>
    private static KitMesh SlavicTowerHouse(int seed, int lod)
    {
        const int salt = 6;
        var rng = new Rng(seed * 179 + 17);
        var m = new Mason("slavic tower house", seed, lod);
        NorseHome c = SlavicHome(seed, salt, rng);
        int kind = seed % 4, n = 4 + NorseDeal(seed, 7, 3), more = seed / 4;
        const float zc = -0.1f;
        float side = (more & 1) == 0 ? 1 : -1, half = kind == 1 ? 3.15f : 3.4f, h = Draw(rng, 2.7f, 2.95f), ground = Draw(rng, 3.2f, 3.6f);
        c = kind switch
        {
            0 => SlavicBricked(c with { Main = c.Main with { Stuff = NorseStuff.Boards } }, rng, SlavicPeak.None),
            1 => c with { Main = new(NorseStuff.Plaster, Times(White, Draw(rng, 0.92f, 1)), c.Look.Post), Trim = seed / 8 % 2 == 0 ? White : Rgb(0.90f, 0.72f, 0.52f), TrimWork = KitMaterial.Plaster, Crown = SlavicPeak.None, Arch = Head.Round },
            2 => SlavicLogged(c), _ => SlavicBricked(c, rng, (SlavicPeak)(1 + more % 4))
        };
        if (kind == 2) { n = more % 2 == 1 ? 4 : Math.Min(n, 5); c = c with { Carve = c.Carve with { Thick = 0.44f } }; }
        NorseFrame b = c.Frame(m, -half, half, zc - half, zc + half);
        b.Limit = 5.1f; b.Pinnacles = true;
        SlavicCoat coat = SlavicCoatOf(m, c);
        NorseCoat foot = kind == 0 ? c.Main : kind == 1 ? more % 2 == 0 ? new(NorseStuff.Rubble, Rgb(1, 0.97f, 0.92f), c.Look.Post) : c.Main : c.Foot.Stuff == NorseStuff.Round ? new(NorseStuff.Rubble, c.Look.Stone, c.Look.Post) : c.Foot;
        Opening pane = c.Pane(0.85f, 1.35f), small = c.Pane(0.6f, 0.9f), slit = c.Pane(0.45f, 0.9f) with { Head = c.Arch, Uprights = 0, Y = 1.1f };
        bool high = kind is 1 or 2;
        Opening gate = c.Door(high ? side * 1.2f : 0, 1.2f, 2.2f, true) with { Frame = 0.22f, Depth = 0.35f, Landmark = true };
        b.Raise(ground, foot, (s, w) => s == 0 ? high ? [slit with { X = -side * 1.4f }] : [gate, slit with { X = 2.2f }, slit with { X = -2.2f }] : [slit with { Y = 1.4f }]);
        if (high)
        {
            // Those who can afford a tower go in on the first floor.
            KitMaterial work = kind == 2 ? KitMaterial.Planks : foot.Material;
            uint tint = kind == 2 ? c.Look.Post : foot.Tint;
            NorseStairs(m, -side * 3.0f, 0, side * 0.45f, ground, b.Z1 + (kind == 2 ? 0.08f : -0.02f), b.Z1 + 0.86f, tint, c.Look.Post, work);
            if (!m.Far) m.Box(work, tint, new(Math.Min(side * 0.45f, side * 2.0f), kind == 2 ? ground - 0.3f : 0, b.Z1), new(Math.Max(side * 0.45f, side * 2.0f), ground + 0.015f, b.Z1 + 0.86f), Sides.Back | (kind == 2 ? Sides.None : Sides.Bottom));
        }
        void Courses(int from, int to)
        {
            // Bands round the sides too, for a tower has no neighbours at that height.
            for (int k = from; k < to && m.Near; k += 2) for (int s = 0; s < 4; s++) SlavicCourse(m, b.Side(s), half, ground + k * h - 0.2f, 0.2f, 0.09f, coat, s % 2 == 0);
        }
        if (kind == 0)
        {
            n++;
            b.East = false;
            for (int k = 1; k < n; k++) { int f = k; b.Raise(h, c.Main, (s, w) => f == 1 ? s == 2 ? [small] : Row(s == 0 ? 2 : 1, w * 0.8f, pane) : []); }
            // Tall blind arches, two storeys high, with windows in some of them.
            float low = ground + h + 0.35f, tall = (n - 2) * h - 1.5f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = b.Side(s);
                if (m.Far && s != 2) SlavicNiche(m, f, 0, low + 0.2f, half * 0.95f, tall - 0.4f, SlavicArch.Pointed, coat);
                for (int i = -1; i <= 1 && !m.Far; i++)
                {
                    float x = i * half * 0.6f;
                    if (tall > 6) for (int k = 0; k < 2; k++) SlavicNiche(m, f, x, low + k * (tall / 2 + 0.1f), 1.15f, tall / 2 - 0.25f, SlavicArch.Pointed, coat, i == 0 || m.Near, i == 0);
                    else SlavicNiche(m, f, x, low, 1.15f, tall, SlavicArch.Pointed, coat, true, i == 0);
                }
                m.Anchor("window", f.At(0, low + tall * 0.3f, 0.1f), f.Out); m.Anchor("window", f.At(0, low + tall * 0.75f, 0.1f), f.Out);
                if (m.Far) continue;
                SlavicCourse(m, f, half, low - 0.45f, 0.24f, 0.12f, coat, s % 2 == 0);
                SlavicCourse(m, f, half, b.Y - 0.42f, 0.4f, 0.2f, coat with { TrimWork = coat.Wall, Trim = Times(coat.Tint, 0.9f) }, s % 2 == 0);
                if (m.Near) SlavicTeeth(m, f, -half + 0.1f, half - 0.1f, b.Y - 0.74f, 0.34f, c.TrimWork, c.Trim);
            }
            b.Close();
            float y = b.Y, o = m.Far ? half : half + 0.2f;
            m.Quad(KitMaterial.Cobble, White, new(-o, y, zc + o), new(o, y, zc + o), new(o, y, zc - o), new(-o, y, zc - o));
            SlavicCrown(m, 0, zc, o, y, coat.Wall, coat.Tint, 0.4f, 0.6f, 0.78f, 1.7f);
            float point = Draw(rng, 4.6f, 8.0f);
            SlavicSpire(m, 0, y + 0.3f, zc, more % 4 < 2 ? 4 : 8, half - 0.75f, point, 0.15f, coat.Roof, more % 4 == 1 ? 1.2f : 0, true);
            if (more % 2 == 0) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicBartizan(m, s * (half - 0.15f), zc + half - 0.15f, 0.62f, y - 1.6f, y + 1.9f, 2.4f, coat, coat.Roof);
            Chimney(m, -side * 1.9f, zc - 1.9f, y - 0.5f, y + point * 0.55f, 0.8f, 0.8f, c.FlueWork, c.Flue);
        }
        else if (kind == 1)
        {
            for (int k = 1; k < n; k++) { int f = k; b.Raise(h, c.Main, (s, w) => s == 0 && f == 1 ? [gate, slit with { X = -side * 1.2f }] : s == 0 ? Row(f % 2 == 0 ? 2 : 1, w * 0.8f, pane with { X = 0, W = 0.7f }) : (s + f) % 2 == 0 ? [slit with { X = (f - 2) * 0.6f }] : []); }
            Courses(2, n);
            // The loft for the watch hangs out on every side.
            bool logs = more % 2 == 0;
            b.Reach(0.45f, 0.5f, c.Look.Post, 0.4f);
            NorseCoat loft = logs ? c.Boards : new(NorseStuff.Boards, Rgb(0.95f, 0.90f, 0.84f), c.Look.Post);
            b.Raise(2.5f, loft, (s, w) => Row(s % 2 == 0 ? 3 : 2, w * 0.9f, c.Pane(0.8f, 1.0f) with { Head = Head.Flat, FrameTint = c.Carve.Paint }));
            b.Close();
            float spire = Draw(rng, 5.4f, 8.4f), mid = (b.Z0 + b.Z1) / 2;
            SlavicSpire(m, 0, b.Y, mid, 4, b.Width / 2, spire, m.Far ? 0.02f : 0.12f, coat.Roof, more % 4 < 2 ? 1.3f : 0, true);
            Chimney(m, -side * 1.7f, mid - 1.7f, b.Y + 0.5f, b.Y + spire * 0.62f, 0.75f, 0.75f, KitMaterial.Plaster, White);
        }
        else if (kind == 2)
        {
            for (int k = 1; k < n; k++)
            {
                int f = k;
                bool last = k == n - 1;
                b.Raise(last ? h * 1.05f : h * 0.94f, c.Main, (s, w) => s == 0 ? f == 1 ? [gate with { Head = Head.Flat, H = 2.05f, W = 1.05f }, small with { X = -side * 1.5f }] : last ? [c.Door(0, 0.9f, 1.95f) with { Y = 0.02f }, pane with { X = -2.0f, W = 0.7f }, pane with { X = 2.0f, W = 0.7f }] : Row(2, w * 0.86f, pane with { W = 0.75f }) : s == 2 ? [] : f % 2 == 0 || last ? [small] : []);
                // The best room is at the top, with a balcony before it.
                if (last) SlavicBalcony(m, b.Side(0), -half * 0.8f, half * 0.8f, b.Y - h * 1.05f + 0.03f, 0.95f, 0, c.Carve);
            }
            b.Cap(m.Middle);
            float rise = half * Draw(rng, 1.5f, 1.9f), top = b.Y, shy = m.Far ? 0.002f : 0;
            if (m.Far) b.Raise(0.04f, c.Main);
            b.Close(); b.Y = top;
            uint field = more % 4 < 2 ? Rgb(1, 0.94f, 0.86f) : c.Carve.Accent;
            using (m.At(0, 0, zc))
            {
                SlavicBarrelRoof(m, b.Width, top, shy - half, half - shy, rise, SlavicArch.Barrel, c.Carve, field, true, 0.5f);
                if (more % 2 == 1) using (m.At(0, 0.02f, 0, QuarterTurn)) SlavicBarrelRoof(m, b.Deep, top, shy - half, half - shy, rise, SlavicArch.Barrel, c.Carve, field, true, 0.3f);
                SlavicApple(m, 0, b.Y + rise + 0.12f, half + 0.3f, 0.2f);
            }
            Chimney(m, -side * 1.8f, zc - 1.8f, b.Y + 0.5f, b.Y + rise + 0.6f, 0.7f, 0.7f, KitMaterial.Plaster, White);
        }
        else
        {
            n++;
            for (int k = 1; k < n; k++) { int f = k; b.Raise(h, c.Main, (s, w) => s == 0 ? f is 1 or 2 ? [small with { X = -2.3f }, small with { X = 2.3f }] : Row(3, w * 0.94f, pane with { Shutters = 0 }) : s == 2 ? [small] : (s + f) % 2 == 0 ? [small] : []); }
            Courses(2, n);
            NorseBay(m, b.Side(0), ground + 0.6f, 2.2f, 0.75f, 2 * h - 1.0f, 2, c);
            b.Cover(false, half * Draw(rng, 1.2f, 1.5f), c.Roof, c.Main, s => [s == 0 ? c.Hatch(0.35f, 0.95f, 1.5f) : small with { Y = 0.7f }], 0, 0, 0.3f, 0.35f);
            NorseHoist(m, b.Y + (b.Crowned && c.Crown == SlavicPeak.Screen ? -0.3f : 2.2f), b.Z1, b.Limit - b.Z1, c.Look.Post, c.Look.Shingle, false);
            b.Stack(-side * 1.7f, zc - 1.6f, 0.6f, 0.85f, c.FlueWork, c.Flue);
        }
        m.Anchor("torch", new(gate.X + 1.05f, (high ? ground : 0) + 2.2f, zc + half + 0.15f), Vector3.UnitZ);
        m.Mesh.Footprint = new(3.8f, 4.2f);
        return m.Mesh;
    }
}
