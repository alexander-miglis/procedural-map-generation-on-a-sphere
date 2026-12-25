// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The houses of a Slavic town: logs over a stone ground floor, brick with a stepped gable, merchants' chambers.
public static partial class Architecture
{
    /// <summary>A gable filled by a barrel roof (a bochka), with a painted field and a window in it.</summary>
    /// <param name="z0">Back, and <paramref name="z1"/> the front of the walls that carry it; it runs along z over x = 0.</param>
    /// <param name="kind">Barrel, or Keel where nothing may reach over the walls at its sides.</param>
    private static void SlavicBarrelRoof(Mason m, float w, float y, float z0, float z1, float rise, SlavicArch kind, in SlavicLook look, uint field, bool window, float over = 0.5f, bool both = true)
    {
        int steps = m.Pick(w > 4 ? 7 : 5, w > 4 ? 4 : 3, 2);
        Vector2[] curve = SlavicCurve(kind, w, rise, steps);
        float reach = m.Near ? over : m.Far ? 0 : over * 0.6f;
        SlavicVault(m, curve, y, z0, z1, reach, both ? reach * 0.5f : 0, m.Far ? 0.001f : 0.12f, look.Roof, SlavicPaintwork, look.Paint, true, true, false, true);
        float back = m.Far ? 0 : 0.02f;
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            if (s < 0 && !both) continue;
            var f = new Facade(new(0, 0, s > 0 ? z1 - back : z0 + back), Vector3.UnitX * s);
            SlavicField(m, f, 0, y, curve, KitMaterial.Planks, field);
            // The wall below may be of logs, whose joint lies deeper.
            if (!m.Far) m.Quad(KitMaterial.Planks, field, f.At(-w / 2, y, -0.12f), f.At(w / 2, y, -0.12f), f.At(w / 2, y), f.At(-w / 2, y), f.Right);
            if (s < 0) continue;
            if (window) SlavicPane(m, m.Far ? new Facade(f.At(0, 0, -0.02f), f.Right) : f, 0, y + rise * 0.16f, w * 0.13f, rise * 0.24f, look);
            if (!m.Near || w < 3) continue;
            // Carved edging follows the curve inside the verge.
            Vector2[] trim = SlavicOutside(curve, -w * 0.045f);
            for (int i = 0; i < trim.Length; i++) trim[i] += new Vector2(0, y);
            SlavicMould(m, f, trim, w * 0.03f, 0.06f, SlavicPaintwork, look.Accent, 0, 2);
        }
    }

    /// <summary>
    /// A townsman's house, its gable to the street (+z): 0 two floors of logs with a balcony under the gable,
    /// 1 logs over a whitewashed or brick ground floor, 2 logs under a barrel roof, 3 brick with a stepped gable.
    /// </summary>
    /// <param name="party">It shares its side walls with its neighbours: they are flat, blind and at exactly half its width.</param>
    private static KitMesh SlavicTownHouse(int seed, int lod, bool party)
    {
        var rng = new Rng(seed * 613 + (party ? 5 : 3));
        var m = new Mason(party ? "slavic terraced house" : "slavic town house", seed, lod);
        SlavicLook look = SlavicPainted(rng);
        SlavicCoat brick = SlavicGothicCoat(rng);
        int kind = seed % 4;
        float hw = party ? 2.75f : Draw(rng, 2.7f, 2.9f), z1 = 4.0f, z0 = -Draw(rng, 4.1f, 4.7f), side = Chance(rng, 0.5f) ? 1 : -1;
        if (party) z0 = -4.6f;
        float deep = z1 - z0, wide = 2 * hw, zc = (z0 + z1) / 2;
        var glass = new Opening(0, 0.9f, 0.72f, 1.0f) { Uprights = 1, Levels = 1 };
        var door = new Opening(0, 0, 0.95f, 1.95f, Head.Flat, Fill.Door) { Tint = Rgb(0.85f, 0.66f, 0.5f) };

        if (kind == 3)
        {
            SlavicCoat c = brick with { Roof = new(KitMaterial.RoofTile, Rgb(1, 0.84f, 0.76f)) };
            float h = Draw(rng, 6.0f, 7.4f), rise = Draw(rng, 3.6f, 4.4f);
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, z0, z1);
                bool front = s == 0;
                float w = s % 2 == 0 ? wide : deep;
                var pane = new Opening(0, h * 0.52f, 0.85f, 1.5f, Head.Pointed) { Frame = 0.14f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.2f, Uprights = front ? 1 : 0, Levels = 1 };
                var holes = new List<Opening>();
                if (front)
                {
                    holes.AddRange(Row(3, wide * 0.94f, pane));
                    holes.Add(new Opening(side * wide * 0.26f, 0, 1.25f, 2.5f, Head.Pointed, Fill.Door) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.35f, Tint = Rgb(0.7f, 0.48f, 0.36f) });
                    holes.Add(pane with { X = -side * wide * 0.18f, Y = 1.0f, W = 1.6f, H = 1.55f, Head = Head.Flat, Uprights = 2 });
                }
                else if (s == 2) holes = Row(2, wide, pane with { Head = Head.Flat, H = 1.2f });
                else if (!party) holes = Row(2, deep, pane with { Head = Head.Flat, H = 1.2f });
                m.Wall(f, w, h, holes, c.Wall, c.Tint, !party || s % 2 == 0);
                if (!front) continue;
                if (!m.Far) m.Slab(f, c.TrimWork, c.Trim, -hw, hw, h * 0.45f, h * 0.45f + 0.2f, 0.1f, f.Right);
                if (m.Near) m.Slab(f, c.TrimWork, c.Trim, -hw, hw, h - 0.24f, h, 0.14f, f.Right);
                if (!m.Far) for (int i = 0; i < 6; i++) SlavicNiche(m, f, (i - 2.5f) * wide * 0.15f, h - 1.15f, wide * 0.085f, 0.75f, SlavicArch.Pointed, c, false);
            }
            m.Roof(new RoofPlan(wide, z0, z1 - 0.3f, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = party ? 0.014f : 0.3f, VergeFront = 0, VergeBack = 0.05f, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
            if (!m.Far) m.Poly(c.Wall, c.Tint, [new(hw, h, z0), new(-hw, h, z0), new(0, h + rise, z0)]);
            SlavicCrowGable(m, new Facade(new(0, 0, z1), Vector3.UnitX), wide, h, rise, 5, 0.42f, c, seed % 8 == 3);
            Chimney(m, -side * hw * 0.35f, z0 + deep * 0.3f, h, h + rise + 0.6f, 0.7f, 0.7f, c.Wall, c.Tint);
            m.Mesh.Footprint = new(hw + (party ? 0 : 0.3f), 5);
            return m.Mesh;
        }

        float foot = kind == 1 ? Draw(rng, 2.7f, 3.0f) : Draw(rng, 0.3f, 0.45f), logs = kind == 1 ? Draw(rng, 2.6f, 3.0f) : Draw(rng, 5.0f, 5.5f), top = foot + logs;
        int ends = party ? 0 : 3;
        // The ground floor: a low foot of stones, or a whole storey of brick or whitewashed stone.
        if (kind == 1)
        {
            bool red = seed % 8 == 1;
            KitMaterial wall = red ? KitMaterial.Brick : KitMaterial.Plaster;
            uint tint = red ? brick.Tint : White;
            var small = new Opening(0, 1.05f, 0.75f, 1.0f, Head.Round) { Frame = 0.16f, FrameMaterial = KitMaterial.Plaster, FrameTint = red ? White : look.Accent, Depth = 0.3f, Uprights = 0, Levels = 2 };
            for (int s = 0; s < 4; s++)
            {
                List<Opening> holes = s switch
                {
                    0 => [new Opening(side * hw * 0.42f, 0, 1.2f, 2.2f, Head.Round, Fill.Door) { Frame = 0.2f, FrameMaterial = KitMaterial.Plaster, FrameTint = red ? White : look.Accent, Depth = 0.35f, Tint = door.Tint }, small with { X = -side * hw * 0.24f }, small with { X = -side * hw * 0.70f }],
                    2 => [small],
                    _ => party ? [] : [small with { X = -deep * 0.25f }, small with { X = deep * 0.2f }]
                };
                m.Wall(Facade.Around(s, -hw, hw, z0, z1), s % 2 == 0 ? wide : deep, foot, holes, wall, tint);
            }
            // The beams of the upper floor lie on it.
            if (!m.Far) m.Box(SlavicPaintwork, look.Accent, new(-hw + (party ? 0.01f : -0.1f), foot - 0.13f, z0 - 0.1f), new(hw - (party ? 0.01f : -0.1f), foot + 0.04f, z1 + 0.12f), Sides.None);
        }
        else
        {
            m.Box(look.Base, look.BaseTint, new(-hw + (party ? 0 : 0.05f), 0, z0 + 0.05f), new(hw - (party ? 0 : 0.05f), foot - 0.012f, z1 - 0.05f));
            if (m.Near)
                for (int i = 0; i < 2; i++) m.Block(KitMaterial.Ashlar, look.BaseTint, side * hw * 0.55f, 0, z1 + 0.16f + 0.2f * (1 - i), 1.4f - i * 0.18f, foot * (i + 1) / 2.2f, 0.5f);
        }

        bool tall = kind != 1;
        float upper = tall ? 3.45f : 0.85f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1, foot);
            float w = s % 2 == 0 ? wide : deep;
            if (party && s % 2 == 1) { m.Wall(new(f.At(0, foot > 1 ? 0 : -0.012f), f.Right), w, logs + (foot > 1 ? 0 : 0.012f), [], KitMaterial.Planks, Times(look.Log, 0.8f), false); continue; }
            var holes = new List<Opening>();
            if (s == 0)
            {
                if (tall) holes.AddRange([door with { X = side * hw * 0.55f }, glass with { X = -side * hw * 0.10f }, glass with { X = -side * hw * 0.62f }]);
                holes.AddRange(Row(3, wide * 0.86f, glass with { Y = upper }));
            }
            else if (s == 2) { holes.Add(glass with { X = 0.6f, Y = upper }); if (tall) holes.Add(glass with { X = -0.8f }); }
            else { holes.AddRange(Row(2, deep * 0.9f, glass with { Y = upper })); if (tall) holes.Add(glass with { X = s == 1 ? 1.6f : -1.6f }); }
            SlavicLogs(m, f, w, logs, holes, look, ends, s % 2 == 1);
            if (m.Far) continue;
            if (party)
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    m.Slab(f, SlavicPaintwork, look.Paint, t * (hw - 0.12f) - 0.115f, t * (hw - 0.12f) + 0.115f, 0, logs, 0.05f, default, -0.11f);
            // A carved board marks the floor between.
            if (tall && s == 0) m.Slab(f, SlavicPaintwork, look.Paint, -hw + 0.24f, hw - 0.24f, 2.72f, 2.9f, 0.08f, f.Right, -0.11f);
        }

        SlavicSkin roof = look.Roof;
        if (kind == 2)
        {
            float rise = Draw(rng, 3.8f, 4.5f);
            SlavicBarrelRoof(m, party && !m.Far ? wide - 0.02f : wide, top, z0, z1, rise, party ? SlavicArch.Keel : SlavicArch.Barrel, look, seed % 8 == 2 ? Times(look.Log, 0.9f) : Rgb(1, 0.94f, 0.86f), true);
            if (!m.Far) SlavicBalcony(m, new Facade(new(0, 0, z1), Vector3.UnitX), -hw * 0.62f, hw * 0.62f, top + 0.02f, 0.75f, 0, look);
            Chimney(m, -side * hw * 0.45f, z0 + deep * 0.3f, top, top + rise * 0.92f, 0.65f, 0.65f, KitMaterial.Plaster, White);
        }
        else
        {
            float rise = Draw(rng, 3.2f, 4.0f);
            bool balcony = kind == 0;
            uint boards = Times(look.Log, 0.88f);
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -hw, hw, z0, z1);
                f = new(f.At(0, 0, -0.09f), f.Right);
                if (!m.Far) SlavicBoards(m, f, wide, top, rise, boards);
                // The boards stand a little behind the logs.
                if (m.Middle && party) m.Quad(KitMaterial.Planks, boards, f.At(-hw, top - 0.02f, 0.08f), f.At(hw, top - 0.02f, 0.08f), f.At(hw, top - 0.02f), f.At(-hw, top - 0.02f), f.Right);
                if (s == 2) continue;
                SlavicPane(m, f, 0, top + 0.12f, 0.8f, balcony ? 1.7f : 1.1f, look, KitMaterial.Planks);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicPane(m, f, t * hw * 0.42f, top + 0.5f, 0.42f, 0.55f, look);
            }
            if (balcony) SlavicBalcony(m, new Facade(new(0, 0, z1 - 0.09f), Vector3.UnitX), -hw * 0.68f, hw * 0.68f, top + 0.02f, 0.95f, rise * 0.30f + 0.15f, look);
            m.Roof(new RoofPlan(wide, z0, z1, top, rise)
            {
                Material = roof.Material, Tint = roof.Tint, EdgeTint = look.Paint == White ? Rgb(1, 0.95f, 0.88f) : look.Paint, Thick = 0.09f, Eave = party ? 0.014f : 0.4f, Along = 1, Up = 1,
                VergeFront = balcony ? 1.0f : 0.5f, VergeBack = 0.4f, GableMaterial = KitMaterial.Planks, GableTint = boards
            });
            if (m.Near)
            {
                // The towel: a carved board that hides the joint of the verges.
                var f = new Facade(new(0, 0, z1 + (balcony ? 1.0f : 0.5f)), Vector3.UnitX);
                SlavicBar(m, f, SlavicPaintwork, look.Accent, -0.13f, 0.13f, top + rise - 1.05f, top + rise - 0.1f, -0.02f, 0.05f);
                SlavicHorse(m, top + rise + 0.12f, z1 + (balcony ? 0.9f : 0.4f), 1, look.Log);
            }
            Chimney(m, -side * hw * 0.35f, z0 + deep * 0.3f, top, top + rise + 0.6f, 0.65f, 0.65f, KitMaterial.Plaster, White);
        }
        m.Mesh.Footprint = new(hw + (party ? 0 : 0.35f), 5);
        return m.Mesh;
    }

    /// <summary>
    /// A merchant's house: 0 a vaulted ground floor of brick with rooms of logs above, 1 white stone chambers with
    /// small windows and a roofed stair, 2 the tall brick gable of the Baltic towns.
    /// </summary>
    private static KitMesh SlavicMerchantHouse(int seed, int lod)
    {
        var rng = new Rng(seed * 1277 + 29);
        var m = new Mason("slavic merchant house", seed, lod);
        SlavicLook look = SlavicPainted(rng);
        SlavicCoat c = SlavicGothicCoat(rng);
        int kind = seed % 3;
        float hw = Draw(rng, 3.9f, 4.15f), z1 = 5.4f, z0 = -6.1f, deep = z1 - z0, wide = 2 * hw, side = Chance(rng, 0.5f) ? 1 : -1;
        var gate = new Opening(0, 0, 2.3f, 2.9f, Head.Round, Fill.Door) { Frame = 0.26f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.45f, Tint = Rgb(0.75f, 0.52f, 0.38f) };
        if (kind == 2)
        {
            float h = Draw(rng, 8.0f, 9.4f), rise = Draw(rng, 5.6f, 6.6f);
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -hw, hw, z0, z1);
                var pane = new Opening(0, h * 0.44f, 1.0f, 1.9f, Head.Pointed) { Frame = 0.16f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.25f, Uprights = s == 0 ? 1 : 0, Levels = s == 0 ? 2 : 1 };
                var holes = new List<Opening>();
                if (s == 0)
                {
                    holes.AddRange(Row(4, wide * 0.94f, pane));
                    holes.AddRange(Row(4, wide * 0.94f, pane with { Y = h * 0.73f, H = 1.3f, W = 0.8f }));
                    holes.Add(gate with { Head = Head.Pointed, W = 1.9f, H = 3.1f });
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1]) holes.Add(pane with { X = t * wide * 0.30f, Y = 1.1f, W = 1.35f, H = 1.8f, Head = Head.Pointed });
                }
                else holes.AddRange(Row(s == 2 ? 2 : 3, s % 2 == 0 ? wide : deep, pane with { H = 1.4f, Head = Head.Flat, W = 0.8f }));
                m.Wall(f, s % 2 == 0 ? wide : deep, h, holes, c.Wall, c.Tint);
                if (m.Far) continue;
                m.Slab(f, c.TrimWork, c.Trim, s % 2 == 0 ? -hw - 0.1f : -deep / 2, s % 2 == 0 ? hw + 0.1f : deep / 2, h * 0.40f, h * 0.40f + 0.22f, 0.1f, f.Right);
                if (m.Near) m.Slab(f, c.TrimWork, c.Trim, s % 2 == 0 ? -hw - 0.15f : -deep / 2, s % 2 == 0 ? hw + 0.15f : deep / 2, h - 0.25f, h, 0.15f, f.Right);
            }
            m.Roof(new RoofPlan(wide, z0 + 0.3f, z1 - 0.3f, h, rise) { Material = c.Roof.Material, Tint = c.Roof.Tint, Eave = 0.32f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, GableMaterial = c.Wall, GableTint = c.Tint });
            SlavicCrowGable(m, new Facade(new(0, 0, z1), Vector3.UnitX), wide, h, rise, seed % 2 == 0 ? 7 : 5, 0.48f, c, seed % 2 == 1);
            SlavicCrowGable(m, new Facade(new(0, 0, z0), -Vector3.UnitX), wide, h, rise, 5, 0.48f, c, false);
            Hoist(h + rise * 0.55f, z1);
            Chimney(m, side * hw * 0.35f, -2, h, h + rise + 0.7f, 0.9f, 0.7f, c.Wall, c.Tint);
            foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(t * 1.45f, 2.4f, z1 + 0.3f), Vector3.UnitZ);
            m.Mesh.Footprint = new(hw + 0.35f, 6.2f);
            return m.Mesh;
        }

        bool white = kind == 1;
        float ground = Draw(rng, 3.4f, 3.8f);
        KitMaterial wall = white ? KitMaterial.Plaster : KitMaterial.Brick;
        uint wash = white ? White : c.Tint;
        float stone = white ? ground + 3.1f : ground;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, z0, z1);
            var small = new Opening(0, 1.1f, 0.85f, 1.25f, Head.Round) { Frame = 0.2f, FrameMaterial = c.TrimWork, FrameTint = white ? look.Accent : c.Trim, Depth = 0.4f, Uprights = 0, Levels = 2 };
            var holes = new List<Opening>();
            if (s == 0)
            {
                holes.Add(gate with { X = white ? -side * hw * 0.40f : 0, FrameTint = small.FrameTint, W = white ? 1.9f : 2.3f, H = white ? 2.5f : 2.9f });
                holes.AddRange(white ? [small with { X = side * hw * 0.25f }, small with { X = side * hw * 0.68f }] : [small with { X = -hw * 0.68f }, small with { X = hw * 0.68f }]);
            }
            else holes.AddRange(Row(s == 2 ? 2 : 3, s == 2 ? wide : deep, small));
            if (white && s != 2) holes.AddRange(Row(s == 0 ? 4 : 5, s == 0 ? wide * 0.95f : deep, small with { Y = ground + 1.0f, H = 1.35f, W = 0.7f }));
            m.Wall(f, s % 2 == 0 ? wide : deep, stone, holes, wall, wash);
            if (m.Far || !white) continue;
            // A band of brick set on edge between the floors, as in Pskov.
            m.Slab(f, SlavicPaintwork, look.Accent, s % 2 == 0 ? -hw - (m.Near ? 0.22f : 0.1f) : -deep / 2, s % 2 == 0 ? hw + (m.Near ? 0.22f : 0.1f) : deep / 2, ground - 0.02f, ground + 0.16f, m.Near ? 0.22f : 0.1f, f.Right);
            SlavicTeeth(m, f, s % 2 == 0 ? -hw : -deep / 2, s % 2 == 0 ? hw : deep / 2, ground - 0.34f, 0.32f, KitMaterial.Plaster, White);
        }
        float top = stone;
        if (!white)
        {
            float logs = Draw(rng, 2.9f, 3.2f);
            top += logs;
            if (!m.Far) m.Box(SlavicPaintwork, look.Accent, new(-hw - 0.14f, stone - 0.15f, z0 - 0.14f), new(hw + 0.14f, stone + 0.04f, z1 + 0.14f), Sides.None);
            var glass = new Opening(0, 0.9f, 0.8f, 1.15f) { Uprights = 1, Levels = 1 };
            for (int s = 0; s < 4; s++)
                SlavicLogs(m, Facade.Around(s, -hw, hw, z0, z1, stone), s % 2 == 0 ? wide : deep, logs, s switch { 0 => Row(4, wide * 0.92f, glass), 2 => Row(2, wide, glass), _ => Row(4, deep * 0.95f, glass) }, look, 3, s % 2 == 1);
        }
        float up = Draw(rng, 4.4f, 5.0f);
        if (seed % 2 == 0)
        {
            SlavicBarrelRoof(m, wide, top, z0, z1, up + 0.6f, SlavicArch.Barrel, look, Rgb(1, 0.95f, 0.88f), false, 0.55f);
            var f = new Facade(new(0, 0, z1 - 0.06f), Vector3.UnitX);
            for (int i = -1; i <= 1; i++) SlavicPane(m, f, i * hw * 0.42f, top + 0.55f, 0.7f, i == 0 ? 1.3f : 0.95f, look);
            Hoist(top + up * 0.62f, z1);
        }
        else
        {
            uint boards = white ? Rgb(1, 0.92f, 0.84f) : Times(look.Log, 0.9f);
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -hw, hw, z0, z1);
                f = new(f.At(0, 0, -0.09f), f.Right);
                if (!m.Far && white) m.Poly(wall, wash, [f.At(-hw, top, 0.09f), f.At(hw, top, 0.09f), f.At(0, top + up, 0.09f)]);
                else if (!m.Far) SlavicBoards(m, f, wide, top, up, boards);
                if (s == 2) continue;
                if (white) f = new(f.At(0, 0, 0.09f), f.Right);
                for (int i = -1; i <= 1; i++) SlavicPane(m, f, i * hw * 0.38f, top + 0.35f, 0.7f, i == 0 ? 1.5f : 0.9f, look);
                if (!white) SlavicBalcony(m, f, -hw * 0.66f, hw * 0.66f, top + 0.02f, 0.95f, up * 0.3f + 0.2f, look);
            }
            m.Roof(new RoofPlan(wide, z0, z1, top, up)
            {
                Material = look.Roof.Material, Tint = look.Roof.Tint, EdgeTint = Rgb(1, 0.95f, 0.88f), Thick = 0.1f, Eave = 0.45f, Along = 1, Up = 1, VergeFront = white ? 0.4f : 0.95f, VergeBack = 0.4f,
                GableMaterial = white ? wall : KitMaterial.Planks, GableTint = white ? wash : boards
            });
            if (!white) SlavicHorse(m, top + up + 0.12f, z1 + 0.85f, 1, look.Log);
        }
        if (white) SlavicPorch(m, -side * hw * 0.40f, z1, 0.02f, 2.7f, 1.3f, 2.9f, look with { Roof = look.Roof }, true);
        Chimney(m, side * hw * 0.4f, -2.2f, top, top + up + 0.6f, 0.85f, 0.7f, KitMaterial.Plaster, White);
        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new((white ? -side * hw * 0.40f : 0) + t * 1.6f, 2.3f, z1 + 0.3f), Vector3.UnitZ);
        m.Mesh.Footprint = new(hw + 0.35f, 6.2f);
        return m.Mesh;

        // A beam with a wheel above the attic door, for hauling up the wares.
        void Hoist(float y, float z)
        {
            if (!m.Near) return;
            m.Beam(KitMaterial.Timber, look.Log, new(0, y, z - 0.3f), new(0, y, z + 0.95f), 0.18f, 0.22f);
            m.Beam(KitMaterial.Rope, White, new(0, y - 0.1f, z + 0.8f), new(0, y - 1.5f, z + 0.8f), 0.04f, 0.04f, false);
        }
    }
}
