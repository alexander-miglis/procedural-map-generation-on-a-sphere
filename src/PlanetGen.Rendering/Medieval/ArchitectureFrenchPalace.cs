// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The château, as the Très Riches Heures paint it.
public static partial class Architecture
{
    /// <summary>One range of a great house: how it is cut into floors and bays, and what stands on its roof.</summary>
    private readonly record struct FrenchRange(float X0, float X1, float Z0, float Z1, float Height, float Rise, bool Along)
    {
        /// <summary>Heights of the floors above the first.</summary>
        public float[] Floors { get; init; } = [];
        /// <summary>Windows in a row on each side, front first and then to the right around it; 0 for a blank wall.</summary>
        public int[] Bays { get; init; } = [0, 0, 0, 0];
        /// <summary>Dormers on each side.</summary>
        public int[] Dormers { get; init; } = [0, 0, 0, 0];
        /// <summary>Chimneys along the ridge.</summary>
        public int Stacks { get; init; }
        /// <summary>One bit for each side whose dormers are drawn from far off.</summary>
        public int Shown { get; init; } = 15;
        /// <summary>Tall pointed windows through all the floors, for a chapel.</summary>
        public bool Chapel { get; init; }
        /// <summary>A passage from front to back.</summary>
        public Opening? Gate { get; init; }
        /// <summary>The side with an arcade along the ground, or -1.</summary>
        public int Arcade { get; init; } = -1;
    }

    /// <summary>Walls, cornice, roof, dormers and chimneys of one range.</summary>
    private static void FrenchBuild(Mason m, in FrenchTown t, in FrenchRange r)
    {
        float w = r.X1 - r.X0, d = r.Z1 - r.Z0, cx = (r.X0 + r.X1) / 2, cz = (r.Z0 + r.Z1) / 2;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, r.X0, r.X1, r.Z0, r.Z1);
            float wide = s % 2 == 0 ? w : d;
            var holes = new List<Opening>();
            int bays = r.Bays[s];
            for (int i = 0; i < bays; i++)
            {
                float x = wide * ((i + 0.5f) / bays - 0.5f);
                if (r.Chapel)
                {
                    holes.Add(FrenchOgive(x, 2.6f, Math.Min(1.7f, wide / bays - 1.5f), r.Height - 4.0f, t, 1) with { Landmark = true });
                    continue;
                }
                for (int k = 0; k <= r.Floors.Length; k++)
                {
                    float y = k == 0 ? 0 : r.Floors[k - 1], top = k == r.Floors.Length ? r.Height : r.Floors[k], h = Math.Min(2.7f, top - y - 1.6f);
                    if (r.Gate is { } g && s % 2 == 0 && MathF.Abs(x) < g.W / 2 + 1.2f && y < g.H) continue;
                    if (k == 0 && s == r.Arcade)
                        holes.Add(new Opening(x, 0, Math.Min(2.6f, wide / bays * 0.66f), top - 1.0f, Head.Pointed, Fill.Dark) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.2f, Depth = 1.4f });
                    else holes.Add(FrenchCroisee(x, y + (k == 0 ? 1.5f : 0.95f), k == 0 ? 1.0f : 1.35f, k == 0 ? h - 0.4f : h, t));
                }
            }
            if (r.Gate is { } gate && s % 2 == 0) holes.Add(m.Far ? gate with { Fill = Fill.Dark, Landmark = true } : gate with { Depth = s == 0 ? d : 0, Frame = s == 0 ? gate.Frame : 0 });
            FrenchStoreys(m, t, f, wide, r.Height, 0, r.Floors, holes, s % 2 == 0);
        }
        FrenchGirdle(m, r.X0, r.X1, r.Z0, r.Z1, r.Height - 0.27f, 0.29f, 0.36f, t.Dressed);
        FrenchComble(m, t, cx, cz, w, d, r.Height, r.Rise, r.Along);
        float span = r.Along ? d : w, slope = r.Rise / (span / 2);
        for (int s = 0; s < 4; s++)
        {
            int count = r.Dormers[s];
            Facade f = Facade.Around(s, r.X0, r.X1, r.Z0, r.Z1);
            float wide = s % 2 == 0 ? w : d, inset = span * 0.24f, turn = s * QuarterTurn;
            for (int i = 0; i < count; i++)
            {
                float x = (wide - 2 * inset) * ((i + 0.5f) / count - 0.5f);
                Vector3 p = f.At(x, 0, 0.12f);
                bool big = i % 2 == 0;
                FrenchLucarne(m, t, p.X, r.Height + 0.03f, p.Z, turn, slope, big ? 2.1f : 1.8f, big ? 3.0f : 2.4f, big ? 2.3f : 1.8f, big, 1.0f, (r.Shown >> s & 1) == 0);
                if (i + 1 == count || m.Far || m.Middle && (s == 2 || i % 2 == 1)) continue;
                float at = x + (wide - 2 * inset) / count / 2, up = r.Rise * 0.46f;
                Vector3 q = f.At(at, r.Height + up, -span / 2 * 0.46f);
                FrenchPeep(m, t, q.X, q.Y, q.Z, turn, slope, 0.85f);
            }
        }
        for (int i = 0; i < r.Stacks; i++)
        {
            float length = (r.Along ? w : d) - span * 0.7f, at = length * (r.Stacks == 1 ? 0.12f : i / (r.Stacks - 1f) - 0.5f), side = (i % 2 == 0 ? 1 : -1) * span * 0.13f;
            float x = r.Along ? cx + at : cx + side, z = r.Along ? cz + side : cz + at;
            if (m.Far && (i % 2 == 1 || !r.Along)) m.Anchor("chimney", new(x, r.Height + r.Rise + 2.2f, z), Vector3.UnitY);
            else Chimney(m, x, z, r.Height + r.Rise * 0.5f, r.Height + r.Rise + 1.9f, r.Along ? 1.7f : 0.85f, r.Along ? 0.85f : 1.7f, KitMaterial.Ashlar, t.Block);
        }
    }

    /// <summary>
    /// A stretch of wall with a roofed fighting gallery that stands out on brackets, from x0 to x1 along
    /// x, its outside to +z.
    /// </summary>
    private static void FrenchGallery(Mason m, in FrenchTown t, float x0, float x1, float z, float thick, float walk)
    {
        float cx = (x0 + x1) / 2, w = x1 - x0, o = 0.5f, tall = 1.9f, front = z + thick / 2, back = z - thick / 2;
        var f = new Facade(new(cx, 0, front), Vector3.UnitX);
        m.Wall(f, w, walk, [], FrenchWall, t.Stone);
        m.Wall(new Facade(new(cx, 0, back), -Vector3.UnitX), w, walk + tall, [], FrenchWall, t.Stone);
        var g = new Facade(new(cx, walk, front + o), Vector3.UnitX);
        int loops = Math.Max(1, (int)MathF.Round(w / 2.2f));
        var row = Row(loops, w, new Opening(0, 0.7f, 0.5f, 0.75f, Head.Flat, Fill.Dark) { Frame = 0, Depth = 0.3f });
        m.Wall(g, w, tall, row, FrenchWall, t.Stone);
        if (m.Far) m.Quad(FrenchWall, Times(t.Stone, 0.7f), new(x0, walk - 0.5f, front), new(x1, walk - 0.5f, front), new(x1, walk, front + o), new(x0, walk, front + o));
        else
        {
            m.Quad(KitMaterial.Ashlar, t.Dressed, new(x0, walk, front), new(x1, walk, front), new(x1, walk, front + o), new(x0, walk, front + o));
            if (m.Middle) m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.85f), new(x0, walk - 0.9f, front + 0.01f), new(x1, walk - 0.9f, front + 0.01f), new(x1, walk, front + o - 0.05f), new(x0, walk, front + o - 0.05f));
            Corbels(m, f, -w / 2, w / 2, walk, o, t.Dressed, 0.75f);
            m.Quad(KitMaterial.Ashlar, t.Block, new(x0, 0, front + 0.5f), new(x1, 0, front + 0.5f), new(x1, 2.2f, front), new(x0, 2.2f, front));
        }
        using (m.At(cx, 0, (front + o + back) / 2, QuarterTurn))
            m.Roof(new RoofPlan(thick + o, -w / 2, w / 2, walk + tall, 2.9f) { Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = Rgb(0.6f, 0.55f, 0.52f), Eave = 0.25f, VergeFront = 0, VergeBack = 0, Along = 1, Up = 1, Thick = 0.1f, GableMaterial = FrenchWall, GableTint = t.Stone });
    }

    /// <summary>
    /// A château: ranges around a court, great round towers on the corners with their tall blue cones,
    /// a gatehouse, a stair turret in the court, and everywhere chimneys, dormers, pinnacles and gilded
    /// points. The seed picks one of five houses: Saumur, Pierrefonds, Langeais, Vincennes and Ussé are
    /// what they were drawn after.
    /// </summary>
    private static KitMesh FrenchPalace(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french palace", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        float tx = 18.3f, tz = 11.3f, r = 3.9f, side = Chance(rng, 0.5f) ? 1 : -1;
        bool forward = look == 2, chapel = look is 1 or 3 or 4, donjon = look is 1 or 3;
        float main = Draw(rng, 12.6f, 13.8f), low = look == 3 ? 10.5f : Draw(rng, 8.6f, 9.4f), top = main + Draw(rng, 1.5f, 3f);

        // ---- The ranges. The great one lies across the back of the court, or at Langeais along the street.
        float[] three = [4.6f, main - 4.2f], two = [4.4f];
        float z0 = forward ? 5.4f : -14.6f, z1 = z0 + 9.2f;
        var hall = new Opening(0, 0, 3.7f, 4.4f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.45f };
        FrenchBuild(m, t, new FrenchRange(-tx, tx, z0, z1, main, 9.6f, true)
        {
            Floors = three, Bays = [7, 0, 7, 0], Dormers = [5, 0, 5, 0], Stacks = 4, Shown = 1, Gate = forward ? hall : null, Arcade = forward ? 2 : 0
        });
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float a = s * 15.0f, b = s * 21.4f;
            bool holy = chapel && s == side;
            FrenchBuild(m, t, new FrenchRange(Math.Min(a, b), Math.Max(a, b), forward ? -tz : -8, forward ? 8 : tz, holy ? low + 2.2f : low, holy ? 8.4f : 6.6f, false)
            {
                Floors = holy ? [] : two, Bays = [0, 4, 0, 4], Dormers = holy ? [0, 0, 0, 0] : [0, 3, 0, 3], Stacks = holy ? 0 : 2, Shown = s > 0 ? 2 : 8, Chapel = holy
            });
            if (!holy) continue;
            // The chapel carries a needle.
            float y = low + 2.2f + 8.4f, x = s * 18.2f, z = forward ? -2 : 2;
            if (m.Far) m.Lathe(KitMaterial.Slate, t.Slate, x, z, 4, [new(0.9f, y - 1.2f), new(0.05f, y + 9.5f)], false);
            else m.Lathe(KitMaterial.Slate, t.Slate, x, z, 6, [new(1.05f, y - 1.3f), new(0.95f, y + 0.4f), new(0.7f, y + 0.8f), new(0.7f, y + 2.6f), new(0.95f, y + 2.8f), new(0.05f, y + 9.5f)], false);
            FrenchEpi(m, x, y + 9.5f, z, 1.6f);
        }

        // ---- The corner towers. Each house has its own way of crowning them.
        for (int c = 0; c < 4; c++)
        {
            int sx = c % 2 == 0 ? -1 : 1, sz = c < 2 ? 1 : -1;
            bool great = donjon && sz < 0 && sx == -side, before = sz > 0;
            float radius = great ? 5.0f : look == 4 && sx == side && before ? 3.3f : r, x = sx * (tx + 3.9f - radius), z = sz * (tz + 3.9f - radius);
            float wall = great ? main + 9 : look switch { 0 => top + 1.5f, 1 => top - (before ? 3 : 0), 2 => before ? top + 1 : low + 0.5f, 3 => top - 1.5f, _ => top + (sx == side ? 2.5f : -2) - (before ? 1 : 0) };
            FrenchCrown crown = great ? FrenchCrown.Double : look switch
            {
                0 => FrenchCrown.Double, 1 => FrenchCrown.Gallery, 2 => before ? FrenchCrown.Gallery : FrenchCrown.Plain, 3 => FrenchCrown.Gallery, _ => sx == side ? FrenchCrown.Double : FrenchCrown.Gallery
            };
            // Saumur has eight-sided towers.
            bool round = look != 0;
            float hat = great ? 11.5f : 9.5f + (look == 4 ? 1.5f : 0);
            float peak = FrenchTour(m, t, x, z, radius, wall, hat, crown, round ? 16 : 8, 0.45f, round, 2.4f);
            if (c == 0) Flagpole(m, x, peak + 1.6f, z, 1.6f, t.Oak);
            int n = FrenchSides(m, round ? 16 : 8), rows = wall > 13 ? 3 : 2;
            float outward = MathF.Atan2(sx, sz);
            for (int k = 0; k < rows; k++)
                foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                    FrenchTowerLight(m, t, x, z, radius, n, outward + a * MathF.PI / 4 + (k == 1 && round ? 0.38f * a : 0), 3.6f + k * (wall - 5.0f) / rows,
                                     k == 0 ? 0.35f : 0.95f, k == 0 ? 1.3f : 2.0f, k == 0 ? Fill.Dark : Fill.Glass);
        }

        // ---- Towards the street: a gatehouse between two walls with a roofed walk, the court behind it.
        float gx = 4.15f, gr = 2.25f, face = forward ? z1 : 13.9f;
        if (!forward)
        {
            FrenchBuild(m, t, new FrenchRange(-gx, gx, 8.4f, face, look == 3 ? 10.5f : 8.6f, 7.2f, true)
            {
                Floors = [5.4f], Bays = [2, 0, 2, 0], Dormers = [1, 0, 1, 0], Shown = 1, Gate = hall with { W = 3.4f }
            });
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchGallery(m, t, Math.Min(s * gx, s * (tx - 1.2f)), Math.Max(s * gx, s * (tx - 1.2f)), 12.9f, 2.0f, look == 3 ? 7.4f : 5.6f);
        }
        else
        {
            // Langeais closes its court with a low wall and a garden gate.
            var arch = new Opening(0, 0, 2.6f, 3.6f, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.3f, Depth = 0.7f };
            m.Wall(new Facade(new(0, 0, -11.2f), -Vector3.UnitX), 30.4f, 4.6f, [arch], FrenchWall, t.Stone, false);
            m.Wall(new Facade(new(0, 0, -10.5f), Vector3.UnitX), 30.4f, 4.6f, [arch with { Depth = 0, Frame = 0 }], FrenchWall, t.Stone, false);
            m.Box(KitMaterial.Ashlar, t.Dressed, new(-15.2f, 4.6f, -11.35f), new(15.2f, 4.85f, -10.35f), Sides.Left | Sides.Right);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float gate = forward ? main + 0.5f : look == 3 ? 12.5f : 10.6f, z = forward ? z1 - 0.3f : 13.1f;
            FrenchTour(m, t, s * gx, z, gr, gate, look == 4 ? 7.5f : 6.2f, look is 1 or 3 ? FrenchCrown.Gallery : FrenchCrown.Plain, 12, 0.35f, true, 1.7f);
            int n = FrenchSides(m, 12);
            FrenchTowerLight(m, t, s * gx, z, gr, n, s * 0.3f, 3.0f, 0.3f, 1.2f, Fill.Dark);
            FrenchTowerLight(m, t, s * gx, z, gr, n, 0, gate - 3.6f, 0.8f, 1.7f);
            m.Anchor("torch", new(s * 2.0f, 3.0f, face + 0.35f), Vector3.UnitZ);
        }
        m.Anchor("door", new(0, 0, face), Vector3.UnitZ);
        if (m.Near)
        {
            // The arms of the house over the gate.
            var f = new Facade(new(0, 0, face), Vector3.UnitX);
            m.Slab(f, KitMaterial.Cloth, t.Banner, -0.6f, 0.6f, 5.7f, 7.3f, 0.12f);
            m.Slab(f, KitMaterial.Plaster, FrenchGilt, -0.12f, 0.12f, 5.95f, 7.05f, 0.18f);
            m.Slab(f, KitMaterial.Plaster, FrenchGilt, -0.4f, 0.4f, 6.4f, 6.62f, 0.17f);
        }

        // ---- In the court: paving, the great stair, and a well.
        float c0 = forward ? -10.6f : -5.4f, c1 = forward ? 5.4f : 12;
        m.Quad(KitMaterial.Cobble, Times(t.Block, 0.95f), new(-15, 0.05f, c1), new(15, 0.05f, c1), new(15, 0.05f, c0), new(-15, 0.05f, c0));
        {
            float x = -side * 6.2f, z = forward ? z0 - 0.7f : z1 + 0.7f, up = main + 3.4f, turn = forward ? MathF.PI : 0;
            FrenchTour(m, t, x, z, 2.45f, up, 7.6f, FrenchCrown.Plain, 8, 0.2f, false, 1.9f);
            int n = FrenchSides(m, 8);
            for (int i = 0; i < 6; i++) FrenchTowerLight(m, t, x, z, 2.45f, n, turn + (i % 3 - 1) * MathF.PI / 4, 1.9f + i * (up - 4.2f) / 5, 0.85f, 1.9f);
            if (m.Near)
            {
                float wx = side * 5.5f, wz = forward ? -4 : 4;
                m.Lathe(KitMaterial.Ashlar, t.Dressed, wx, wz, 8, [new(1.0f, 0.05f), new(1.0f, 1.0f), new(0.75f, 1.0f), new(0.75f, 0.3f), new(0.04f, 0.3f)], false, 0.5f);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, t.Oak, wx + k * 0.88f, 1.0f, wz, 0.15f, 1.5f, 0.15f);
                m.Lathe(KitMaterial.Slate, t.Slate, wx, wz, 8, [new(0.05f, 2.4f), new(1.25f, 2.4f), new(1.25f, 2.48f), new(0.04f, 4.2f)], false, 0.5f);
            }
        }
        m.Mesh.Footprint = new(23, 16);
        return m.Mesh;
    }
}
