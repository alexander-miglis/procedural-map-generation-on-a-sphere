// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the French govern, learn and show off.
public static partial class Architecture
{
    /// <summary>
    /// A hôtel de ville after Arras, Compiègne and Saint-Quentin: an open arcade along the square, the
    /// council's great windows over it, a cliff of slate with rows of dormers, and in the middle the
    /// belfry that a town was allowed when it had bought its freedom.
    /// </summary>
    private static KitMesh FrenchTownHall(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french town hall", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        // Three heads for the belfry; the walls under it with three bays or four, and either a row of
        // dormers or one great gable over each wing.
        int look = (seed & 0xFFFF) % 5, kind = look % 3, side = look == 3 ? 4 : 3;
        bool gables = look == 4;
        float bay = side == 4 ? Draw(rng, 2.45f, 2.6f) : Draw(rng, 3.15f, 3.4f), bw = Draw(rng, 5.4f, 6.0f), hb = bw / 2, hw = hb + side * bay, ground = Draw(rng, 4.6f, 5.0f), noble = Draw(rng, 5.0f, 5.5f);
        float front = 6.9f, back = -7.6f, deep = front - back, eaves = ground + noble, rise = Draw(rng, 9.8f, 11.2f), shaft = eaves + rise + Draw(rng, 2.5f, 5);
        bool flat = kind == 1, turrets = look != 1;
        const float walk = 3.1f, thick = 0.65f;
        // The end piers of the arcade are thin where the bays are narrow; the passage through them has to fit.
        float pier = Math.Min(0.42f, bay * 0.145f - 0.02f);
        float face = front + 0.85f, bz = face - hb, mid = (front + back) / 2;

        // ---- The arcade: three arches to either side of the belfry, a real walk behind them.
        var arch = new Opening(0, 0, bay * 0.71f, ground - 0.95f, kind == 1 ? Head.Round : Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = m.Near ? 0.24f : 0, Depth = thick };
        Opening shadow = arch with { Fill = Fill.Dark, Landmark = true };
        float wing = side * bay, at = hb + wing / 2;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            var f = new Facade(new(s * at, 0, front), Vector3.UnitX);
            m.Wall(f, wing, ground, Row(side, wing, m.Far ? shadow : arch), KitMaterial.Ashlar, t.Block);
            var inner = new Facade(new(s * at, 0, front - walk), Vector3.UnitX);
            List<Opening> shops = Row(side, wing, FrenchCroisee(0, 1.0f, 1.3f, 2.2f, t));
            shops[1] = new Opening(shops[1].X, 0, 1.4f, 2.7f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.22f, Tint = t.Shutter, Depth = 0.3f };
            if (m.Far)
                foreach (Opening o in shops) m.Anchor(o.Fill == Fill.Door ? "door" : "window", inner.At(o.X, o.Fill == Fill.Door ? 0 : o.Y + o.H / 2, 0.02f), inner.Out);
            else
            {
                m.Wall(new Facade(new(s * at, 0, front - thick), -Vector3.UnitX), wing, ground, Row(side, wing, arch with { Depth = 0, Frame = 0 }), KitMaterial.Ashlar, t.Block);
                m.Wall(inner, wing, ground, shops, FrenchWall, t.Stone);
                float x0 = Math.Min(s * hb, s * hw), x1 = Math.Max(s * hb, s * hw);
                m.Quad(KitMaterial.Planks, Times(t.Oak, 0.7f), new(x0, ground - 0.02f, front - walk), new(x1, ground - 0.02f, front - walk), new(x1, ground - 0.02f, front - thick), new(x0, ground - 0.02f, front - thick));
                m.Quad(KitMaterial.Cobble, t.Block, new(x0, 0.03f, front), new(x1, 0.03f, front), new(x1, 0.03f, front - walk), new(x0, 0.03f, front - walk));
            }
            // The ends of the walk are open too, and behind them a row of small windows.
            Facade end = Facade.Around(s > 0 ? 1 : 3, -hw, hw, back, front);
            float open = -s * (deep / 2 - walk / 2 - 0.12f);
            Opening gate = (m.Far ? shadow : arch) with { X = open, W = 1.8f, H = 3.3f, Depth = pier };
            m.Wall(end, deep, ground, [gate, .. Row(3, deep - walk, FrenchCroisee(0, 1.3f, 1.0f, 1.9f, t)).Select(o => o with { X = o.X + s * walk / 2 })], KitMaterial.Ashlar, t.Block);
            if (!m.Far) m.Wall(new Facade(new(s * (hw - pier), 0, front - walk / 2 - thick / 2), s * Vector3.UnitZ), walk - thick, ground, [arch with { X = s * (thick / 2 - 0.12f), W = 1.8f, H = 3.3f, Depth = 0, Frame = 0 }], KitMaterial.Ashlar, t.Block);
        }
        m.Wall(Facade.Around(2, -hw, hw, back, front), 2 * hw, ground, Row(6, 2 * hw, FrenchCroisee(0, 1.3f, 1.1f, 1.9f, t)), KitMaterial.Ashlar, t.Block);

        // ---- The council's floor.
        float tall = noble - 1.5f;
        Opening great = flat ? FrenchCroisee(0, 0.85f, 1.75f, tall, t) with { Frame = 0.22f, Levels = 1 } : FrenchOgive(0, 0.85f, bay * 0.55f, tall, t, side == 4 ? 1 : 2) with { Frame = 0.2f };
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            var f = new Facade(new(s * at, ground, front), Vector3.UnitX);
            m.Wall(f, wing, noble, Row(side, wing, great with { Landmark = true }), FrenchWall, t.Stone);
            if (m.Near)
                for (int i = 0; i <= side; i++)
                {
                    // Worthies of the town in canopied niches between the windows.
                    float x = wing * (i / (float)side - 0.5f);
                    if (i > 0 && i < side && side == 3)
                    {
                        m.Slab(f, KitMaterial.Ashlar, t.Dressed, x - 0.32f, x + 0.32f, 1.05f, 1.3f, 0.42f);
                        using (m.At(s * at + x, ground, front + 0.2f))
                        {
                            m.Lathe(KitMaterial.Ashlar, Times(t.Dressed, 0.95f), 0, 0, 4, [new(0.20f, 1.3f), new(0.21f, 2.45f), new(0.08f, 2.6f), new(0.13f, 2.78f), new(0.02f, 2.94f)]);
                            m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, 0, 4, [new(0.10f, 3.12f), new(0.36f, 3.12f), new(0.36f, 3.3f), new(0.03f, 4.3f)], false, 0.5f);
                        }
                    }
                    if (flat || i == side) continue;
                    // A crocketed gable over each window.
                    float c = x + bay / 2, half = bay * 0.37f, foot = 0.85f + tall - 1.0f;
                    m.Bar(f, t.Dressed, c - half, foot, c, foot + 2.0f, 0.16f, 0.2f, true, KitMaterial.Ashlar);
                    m.Bar(f, t.Dressed, c + half, foot, c, foot + 2.0f, 0.16f, 0.17f, true, KitMaterial.Ashlar);
                }
            m.Wall(Facade.Around(s > 0 ? 1 : 3, -hw, hw, back, front, ground), deep, noble, Row(4, deep, great with { W = 1.35f, Uprights = 1 }), FrenchWall, t.Stone);
        }
        m.Wall(Facade.Around(2, -hw, hw, back, front, ground), 2 * hw, noble, Row(6, 2 * hw, FrenchCroisee(0, 1.0f, 1.35f, 2.6f, t)), FrenchWall, t.Stone);
        FrenchGirdle(m, -hw, hw, back, front, ground - 0.12f, 0.32f, 0.16f, t.Dressed);
        FrenchGirdle(m, -hw, hw, back, front, eaves - 0.42f, 0.2f, 0.16f, t.Dressed);
        FrenchGirdle(m, -hw, hw, back, front, eaves - 0.22f, 0.26f, 0.42f, t.Dressed);

        // ---- The roof: a slope of slate as high as the walls under it.
        FrenchComble(m, t, 0, mid, 2 * hw, deep, eaves, rise);
        float slope = rise / (deep / 2);
        float Surface(float z) => eaves + (deep / 2 - MathF.Abs(z - mid)) * slope;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            Facade f = new(new(s * at, 0, front + 0.40f), Vector3.UnitX);
            if (gables)
            {
                FrenchLucarne(m, t, s * at, eaves + 0.03f, front + 0.12f, 0, slope, bay * 1.62f, 4.0f, 4.3f, true, 1.6f);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) FrenchBalustrade(m, f, k * bay * 1.13f - 0.85f, k * bay * 1.13f + 0.85f, eaves + 0.04f, 0.95f, 0.2f, t.Dressed);
            }
            else
                for (int i = 0; i < side; i++)
                {
                    float x = bay * (i - (side - 1) / 2f), gap = bay * 0.21f;
                    FrenchLucarne(m, t, s * at + x, eaves + 0.03f, front + 0.12f, 0, slope, bay * 0.6f, 2.75f, 2.1f, true, 1.0f, i == (s > 0 ? side - 1 : 0) || side == 4 && i == (s > 0 ? 0 : side - 1));
                    if (i > 0) FrenchBalustrade(m, f, x - bay / 2 - gap, x - bay / 2 + gap, eaves + 0.04f, 0.95f, 0.2f, t.Dressed);
                }
            // Two rows of peepholes, set between each other.
            foreach (var (k, h) in (ReadOnlySpan<(float, float)>)[(0.24f, 0.42f), (0.56f, 0.42f), (0.40f, 0.66f)])
            {
                if (h < 0.5f ? gables : !m.Near) continue;
                float x = s * (hb + wing * k), z = mid + deep / 2 * (1 - h);
                FrenchPeep(m, t, x, Surface(z), z, 0, slope, 0.95f);
                if (m.Near && h < 0.5f) FrenchPeep(m, t, x, Surface(2 * mid - z), 2 * mid - z, MathF.PI, slope, 0.95f);
            }
            for (int i = 0; i < 2; i++)
                FrenchLucarne(m, t, s * (2.4f + 5.2f * i), eaves + 0.03f, back - 0.12f, MathF.PI, slope, 1.9f, 2.4f, 1.9f, false, 1, true);
            Chimney(m, s * (hw - deep / 2 + 0.6f), mid - 2.6f, eaves + rise * 0.45f, eaves + rise + 1.9f, 1.7f, 0.9f, KitMaterial.Ashlar, t.Block);
            // Watch turrets hang on the front corners.
            if (!turrets) { FrenchPinnacle(m, s * hw, eaves, front, 0.42f, 4.2f, t.Dressed); continue; }
            int n = m.Pick(10, 6, 4);
            float r = 1.15f, y = ground + 1.4f, end = eaves + 2.5f;
            m.Lathe(m.Far ? FrenchWall : KitMaterial.Ashlar, t.Dressed, s * hw, front, n, m.Far ? [new(0.05f, y - 1.0f), new(r, y + 0.4f)] : m.Middle ? [new(0.05f, y - 1.6f), new(r + 0.05f, y + 0.4f)] : [new(0.05f, y - 1.6f), new(0.55f, y - 0.9f), new(0.62f, y - 0.55f), new(r + 0.08f, y + 0.15f), new(r + 0.08f, y + 0.4f), new(r, y + 0.45f)], true, 0.5f);
            m.Lathe(FrenchWall, t.Stone, s * hw, front, n, [new(r, y + 0.4f), new(r, end)], true, 0.5f);
            foreach (float a in (ReadOnlySpan<float>)[0, s * 1.4f]) FrenchTowerLight(m, t, s * hw, front, r, n, a, y + 1.9f, 0.4f, 1.3f);
            FrenchHat(m, s * hw, front, r, end, 4.6f, t.Slate, n, true, 0.28f, 1.3f);
        }

        // ---- The belfry.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hb, hb, bz - hb, face);
            var holes = new List<Opening>();
            if (s == 0)
            {
                holes.Add(new Opening(0, 0.3f, 2.5f, 4.0f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.9f, Tint = t.Oak, Landmark = true });
                holes.Add(FrenchOgive(0, ground + 1.15f, 2.1f, tall - 0.1f, t, 2) with { Frame = 0.3f, Landmark = true });
                holes.Add(FrenchCroisee(-hb * 0.42f, eaves + 2.2f, 1.0f, 2.3f, t));
                holes.Add(FrenchCroisee(hb * 0.42f, eaves + 2.2f, 1.0f, 2.3f, t));
            }
            // Slits for the stair, where the shaft has come clear of the roof.
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                holes.Add(FrenchCroisee(k * hb * 0.42f, eaves + rise * 0.62f + (s == 0 ? 0 : 1.2f), 0.6f, 2.4f, t) with { Fill = Fill.Dark, Frame = 0.13f });
            // The clock faces look over the ridge.
            m.Wall(f, bw, shaft, holes, FrenchWall, t.Stone);
            float dial = shaft - 1.75f, wide = 1.25f;
            if (!m.Far || s == 0) FrenchDial(m, f, dial, wide);
            if (m.Far) continue;
            foreach (float y in (ReadOnlySpan<float>)[eaves + 1.0f, eaves + 5.3f, shaft - 3.4f])
            {
                float run = hb + (s % 2 == 0 ? 0.14f : 0);
                if (s == 0 || y > eaves + 5) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -run, run, y, y + 0.25f, 0.14f);
            }
            if (s == 0)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    Buttress(m, f, k * (hb - 0.42f), eaves + 0.6f, 0.8f, 0.75f, KitMaterial.Ashlar, t.Block, t.Dressed);
                    if (m.Near) FrenchPinnacle(m, k * (hb - 0.42f), eaves - 0.2f, face + 0.32f, 0.3f, 2.8f, t.Dressed);
                }
        }
        if (m.Near)
        {
            // The balcony the edicts are read from.
            var f = new Facade(new(0, 0, face), Vector3.UnitX);
            Corbels(m, f, -1.5f, 1.5f, ground + 0.55f, 1.0f, t.Dressed, 0.75f);
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, -1.6f, 1.6f, ground + 0.55f, ground + 0.75f, 1.1f);
            FrenchBalustrade(m, new Facade(new(0, 0, face + 1.06f), Vector3.UnitX), -1.56f, 1.56f, ground + 0.75f, 0.95f, 0.16f, t.Dressed);
            m.Slab(f, KitMaterial.Cloth, t.Banner, -0.5f, 0.5f, eaves + 2.0f, eaves + 4.7f, 0.12f, default, 0.06f);
        }
        if (!m.Far) for (int i = 0; i < 2; i++) m.Block(KitMaterial.Ashlar, t.Dressed, 0, 0, face + 0.45f - 0.2f * i, 4.0f - 0.7f * i, 0.15f + 0.12f * i, 0.9f - 0.4f * i, Sides.Bottom | Sides.Back);

        // Its crown: a gallery on brackets, a turret at each corner, and one of three heads.
        float o2 = 0.45f, a2 = hb + o2, gallery = shaft + 1.05f;
        for (int s = 0; s < 4; s++)
        {
            Corbels(m, Facade.Around(s, -hb, hb, bz - hb, face), -hb, hb, shaft, o2, t.Dressed, 0.7f);
            if (!m.Far) FrenchBalustrade(m, Facade.Around(s, -a2, a2, bz - a2, bz + a2), -a2 + (s % 2 == 0 ? 0 : 0.25f), a2 - (s % 2 == 0 ? 0 : 0.25f), shaft + 0.2f, 1.0f, 0.2f, t.Dressed);
        }
        m.Box(KitMaterial.Ashlar, t.Dressed, new(-a2, shaft, bz - a2), new(a2, m.Far ? gallery : shaft + 0.2f, bz + a2), Sides.None);
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = sx * hb, z = bz + sz * hb, r = 0.72f;
                int n = m.Pick(8, 6, 4);
                m.Lathe(FrenchWall, t.Stone, x, z, n, m.Far ? [new(r, shaft), new(r, shaft + 3.0f)] : [new(0.05f, shaft - 1.6f), new(r, shaft - 0.2f), new(r, shaft + 3.0f)], true, 0.5f);
                FrenchHat(m, x, z, r, shaft + 3.0f, 3.4f, t.Slate, n, true, 0.22f, 1.0f);
            }
        float drum = hb * 0.78f, bells = shaft + Draw(rng, 5.6f, 6.6f);
        if (kind == 0)
        {
            // An open octagon under a needle, as at Compiègne.
            m.Lathe(FrenchWall, t.Stone, 0, bz, 8, [new(drum, shaft + 0.1f), new(drum, bells)], false, 0.5f);
            for (int i = 0; i < 8; i++) FrenchLouvre(m, t, FrenchOn(0, bz, drum, 8, MathF.Tau * i / 8), shaft + 1.5f, 0.95f, bells - shaft - 2.4f, i % 2 == 0);
            if (!m.Far) m.Lathe(KitMaterial.Ashlar, t.Dressed, 0, bz, 8, [new(drum, bells - 0.35f), new(drum + 0.25f, bells - 0.1f), new(drum + 0.25f, bells + 0.05f)], false, 0.5f);
            FrenchHat(m, 0, bz, m.Far ? drum : drum + 0.1f, bells, 11.5f, t.Slate, 8, false, 0.3f, 2.8f);
            if (!m.Far) for (int i = 0; i < 4; i++) { float a = MathF.Tau * i / 4; FrenchPeep(m, t, MathF.Sin(a) * drum * 0.80f, bells + 2.0f, bz + MathF.Cos(a) * drum * 0.80f, a, 4.5f, 0.75f); }
            Flagpole(m, 0, bells + 13.6f, bz, 1.6f, t.Oak);
        }
        else
        {
            // A square bell chamber under a pavilion roof, and on its ridge a lantern for the watchman.
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -drum, drum, bz - drum, bz + drum, shaft + 0.1f);
                float h = bells - shaft - 0.1f;
                m.Wall(f, 2 * drum, h, [FrenchBells(-drum * 0.42f, 1.5f, 1.05f, h - 2.4f, t), FrenchBells(drum * 0.42f, 1.5f, 1.05f, h - 2.4f, t)], FrenchWall, t.Stone);
            }
            FrenchGirdle(m, -drum, drum, bz - drum, bz + drum, bells - 0.3f, 0.3f, 0.25f, t.Dressed);
            float cap = kind == 1 ? 6.0f : 9.5f, neck = 0.8f;
            float cut = kind == 1 ? 0.72f : 1;
            FrenchComble(m, t, 0, bz, 2 * drum, 2 * drum, bells, cap, true, kind == 1 ? 0 : 2.4f, false, 1);
            float y = bells + cap * cut;
            if (kind == 1)
            {
                m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.9f), 0, bz, 8, [new(neck + 0.15f, y - 0.6f), new(neck + 0.15f, y + 0.25f), new(neck, y + 0.3f), new(neck, y + 2.2f)], false, 0.5f);
                if (m.Near) for (int i = 0; i < 8; i++) FrenchLouvre(m, t, FrenchOn(0, bz, neck, 8, MathF.Tau * i / 8), y + 0.55f, 0.36f, 1.4f, false);
                FrenchHat(m, 0, bz, neck, y + 2.2f, 4.2f, t.Slate, 8, false, 0.25f, 2.0f);
                Flagpole(m, 0, y + 7.6f, bz, 1.6f, t.Oak);
            }
            else
            {
                if (!m.Far) for (int i = 0; i < 4; i++) { float a = MathF.Tau * i / 4; FrenchPeep(m, t, MathF.Sin(a) * drum * 0.72f, bells + 2.8f, bz + MathF.Cos(a) * drum * 0.72f, a, cap / drum, 0.9f); }
                Flagpole(m, 0, y + 1.8f, bz, 1.8f, t.Oak);
            }
        }
        // A stair turret behind, for the clerks.
        FrenchTour(m, t, -hw * 0.45f, back + 0.2f, 1.55f, eaves + 2.6f, 5.2f, FrenchCrown.Plain, 8, 0.2f, false, 1.2f);
        for (int i = 0; i < 3; i++) FrenchTowerLight(m, t, -hw * 0.45f, back + 0.2f, 1.55f, 8, MathF.PI, 2.6f + 3.0f * i, 0.42f, 1.2f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.95f, 2.9f, face + 0.3f), Vector3.UnitZ);
        m.Mesh.Footprint = new(hw + 0.6f, 9.5f);
        return m.Mesh;
    }
}
