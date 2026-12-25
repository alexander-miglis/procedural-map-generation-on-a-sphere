// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What keeps a town safe: walls, towers, gates, the keep.
public static partial class Architecture
{
    // ---- The measures every piece of a town wall shares, so that they fit together -----------------

    /// <summary>Height of the walk along the top of a town wall; tower doors open onto it.</summary>
    public const float WallWalk = 7.0f;
    /// <summary>Height of the wall to the top of its merlons.</summary>
    public const float WallTop = WallWalk + Breast + Merlon;
    /// <summary>Thickness of the wall at the height of the walk, centred on z = 0.</summary>
    public const float WallThickness = 2.2f;
    /// <summary>How far a segment reaches to either side of its centre line, foot and parapet included.</summary>
    public const float WallHalfDepth = WallThickness / 2 + 0.4f;
    /// <summary>
    /// Distance from the centre of a round or square tower at which the wall should end. It lies inside
    /// the tower, so the end is buried whatever way the wall comes in.
    /// </summary>
    public const float TowerJoin = 3.0f;
    /// <summary>The same for the gatehouse, along its x axis.</summary>
    public const float GatehouseJoin = 7.0f;
    /// <summary>Clear width and height of the gate passage. Its road runs along z, through x = 0.</summary>
    public const float GateWidth = 4.2f, GateHeight = 4.7f;

    private const float Breast = 1.0f, Merlon = 0.9f, Overhang = 0.26f;

    /// <summary>
    /// The stone and roofing of one town's fortifications. All pieces take it from the seed alone, so a
    /// town that gives the same seed to all its walls gets walls that match.
    /// </summary>
    private readonly record struct Works(KitMaterial Wall, uint Tint, uint Dressed, KitMaterial Roof, uint RoofTint, uint Timber, uint Banner)
    {
        public static Works Of(int seed)
        {
            var rng = new Rng(seed ^ 0x5A17);
            uint tint = Stone(rng);
            bool ashlar = Chance(rng, 0.25f), slate = Chance(rng, 0.6f);
            return new Works(ashlar ? KitMaterial.Ashlar : KitMaterial.Rubble, tint, Times(Mix(tint, White, 0.5f), 0.97f),
                             slate ? KitMaterial.Slate : KitMaterial.RoofTile, slate ? White : Tiles(rng), Oak(rng), Dye(rng));
        }
    }

    /// <summary>
    /// A battlement along the top of a straight wall. It begins and ends with half a merlon, so that
    /// segments run on into each other and corners come out solid.
    /// </summary>
    /// <param name="f">Its outer face; y is measured from the facade's origin.</param>
    /// <param name="trim">How much shorter the copings are at the ends, where they meet others at a corner.</param>
    private static void Battlement(Mason m, in Facade f, float x0, float x1, float y, float thick, KitMaterial wall, uint tint, uint cap,
                                   float breast = Breast, float merlon = Merlon, bool ends = true, float trim = 0)
    {
        void Block(in Facade g, float a, float b, float low, float high, bool sides, KitMaterial material, uint shade, float reach, bool bottom)
        {
            m.Quad(material, shade, g.At(a, low, reach), g.At(b, low, reach), g.At(b, high, reach), g.At(a, high, reach));
            m.Quad(material, Times(shade, 0.92f), g.At(b, low, -thick - reach), g.At(a, low, -thick - reach), g.At(a, high, -thick - reach), g.At(b, high, -thick - reach));
            m.Quad(material, shade, g.At(a, high, reach), g.At(b, high, reach), g.At(b, high, -thick - reach), g.At(a, high, -thick - reach));
            if (bottom) m.Quad(material, shade, g.At(a, low, -thick - reach), g.At(b, low, -thick - reach), g.At(b, low, reach), g.At(a, low, reach));
            if (!sides) return;
            m.Quad(material, shade, g.At(b, low, reach), g.At(b, low, -thick - reach), g.At(b, high, -thick - reach), g.At(b, high, reach));
            m.Quad(material, shade, g.At(a, low, -thick - reach), g.At(a, low, reach), g.At(a, high, reach), g.At(a, high, -thick - reach));
        }
        if (m.Far)
        {
            Block(f, x0, x1, y, y + breast + merlon * 0.6f, ends, wall, tint, 0, false);
            return;
        }
        Block(f, x0, x1, y, y + breast, ends, wall, tint, 0, false);
        float length = x1 - x0;
        int count = Math.Max(1, (int)MathF.Round(length / 2.0f));
        float pitch = length / count, half = pitch * 0.31f;
        for (int i = 0; i <= count; i++)
        {
            float a = Math.Max(x0, x0 + i * pitch - half), b = Math.Min(x1, x0 + i * pitch + half);
            Block(f, a, b, y + breast, y + breast + merlon, true, wall, tint, 0, false);
            // A coping slab throws the rain off; the last one stops flush so that neighbours do not collide.
            if (m.Near) Block(f, Math.Max(a, x0 + trim), Math.Min(b, x1 - trim), y + breast + merlon, y + breast + merlon + 0.1f, true, KitMaterial.Ashlar, cap, 0.05f, true);
        }
    }

    /// <summary>The same around the top of a round tower.</summary>
    private static void RingBattlement(Mason m, float x, float z, float radius, float y, float thick, int merlons, KitMaterial wall, uint tint, uint cap,
                                       float breast = Breast, float merlon = Merlon)
    {
        int sides = merlons * 2;
        float inner = radius - thick;
        if (m.Far)
        {
            // From afar the platform is a lid at the height of the breastwork.
            float top = y + breast + merlon * 0.6f;
            m.Lathe(wall, tint, x, z, sides, [new(radius, y), new(radius, top), new(0.05f, top)]);
            return;
        }
        m.Lathe(wall, tint, x, z, sides, [new(radius, y), new(radius, y + breast), new(inner, y + breast), new(inner, y)]);
        for (int i = 0; i < merlons; i++)
        {
            float a = MathF.Tau * 2 * i / sides, b = MathF.Tau * (2 * i + 1) / sides;
            Vector3 P(float t, float r, float h) => new(x + MathF.Sin(t) * r, h, z + MathF.Cos(t) * r);
            void Lump(float r0, float r1, float h0, float h1, KitMaterial material, uint shade, bool bottom)
            {
                m.Quad(material, shade, P(a, r1, h0), P(b, r1, h0), P(b, r1, h1), P(a, r1, h1));
                m.Quad(material, shade, P(b, r0, h0), P(a, r0, h0), P(a, r0, h1), P(b, r0, h1));
                m.Quad(material, shade, P(a, r1, h1), P(b, r1, h1), P(b, r0, h1), P(a, r0, h1));
                m.Quad(material, shade, P(b, r1, h0), P(b, r0, h0), P(b, r0, h1), P(b, r1, h1));
                m.Quad(material, shade, P(a, r0, h0), P(a, r1, h0), P(a, r1, h1), P(a, r0, h1));
                if (bottom) m.Quad(material, shade, P(a, r0, h0), P(b, r0, h0), P(b, r1, h0), P(a, r1, h0));
            }
            Lump(inner, radius, y + breast, y + breast + merlon, wall, tint, false);
            if (m.Near) Lump(inner - 0.05f, radius + 0.05f, y + breast + merlon, y + breast + merlon + 0.1f, KitMaterial.Ashlar, cap, true);
        }
    }

    /// <summary>A row of stone brackets under something that stands out from the wall.</summary>
    private static void Corbels(Mason m, in Facade f, float x0, float x1, float y, float reach, uint tint, float spacing = 1.0f)
    {
        if (!m.Near) return;
        int count = Math.Max(1, (int)MathF.Round((x1 - x0) / spacing));
        for (int i = 0; i < count; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / count, a = x - 0.14f, b = x + 0.14f, low = y - reach * 1.7f;
            // A quarter-round in two facets.
            float mid = y - reach * 0.75f;
            m.Quad(KitMaterial.Ashlar, tint, f.At(a, low), f.At(b, low), f.At(b, mid, reach * 0.8f), f.At(a, mid, reach * 0.8f));
            m.Quad(KitMaterial.Ashlar, tint, f.At(a, mid, reach * 0.8f), f.At(b, mid, reach * 0.8f), f.At(b, y, reach - 0.01f), f.At(a, y, reach - 0.01f));
            m.Poly(KitMaterial.Ashlar, tint, [f.At(b, low), f.At(b, y), f.At(b, y, reach - 0.01f), f.At(b, mid, reach * 0.8f)]);
            m.Poly(KitMaterial.Ashlar, tint, [f.At(a, low), f.At(a, mid, reach * 0.8f), f.At(a, y, reach - 0.01f), f.At(a, y)]);
        }
    }

    /// <summary>
    /// The sloping foot of a wall. Its ends are closed; where two meet around a corner they are mitred.
    /// </summary>
    private static void Batter(Mason m, in Facade f, float x0, float x1, float reach, float h, in Works works, bool mitreLeft, bool mitreRight)
    {
        float a = x0 - (mitreLeft ? reach : 0), b = x1 + (mitreRight ? reach : 0);
        m.Quad(works.Wall, works.Tint, f.At(a, 0, reach), f.At(b, 0, reach), f.At(x1, h, 0.003f), f.At(x0, h, 0.003f));
        m.Poly(works.Wall, works.Tint, [f.At(b, 0, reach), f.At(x1, 0), f.At(x1, h)]);
        m.Poly(works.Wall, works.Tint, [f.At(x0, 0), f.At(a, 0, reach), f.At(x0, h)]);
    }

    private static Opening Loop(float x, float y) => new(x, y, 0.13f, 1.15f, Head.Flat, Fill.Dark) { Frame = 0, Depth = 0.35f };

    /// <summary>A flagpole with its anchor. The flag itself flies, so it is left to the renderer.</summary>
    private static void Flagpole(Mason m, float x, float y, float z, float height, uint oak)
    {
        if (m.Near) m.Lathe(KitMaterial.Timber, oak, x, z, 5, [new(0.06f, y), new(0.035f, y + height), new(0.004f, y + height + 0.05f)]);
        m.Anchor("flag", new(x, y + height, z), Vector3.UnitY);
    }

    /// <summary>
    /// A stretch of town wall of any length, along x, its outside to +z. Both ends are flat at exactly
    /// half the length, so stretches can be laid end to end or run into towers (see <see cref="TowerJoin"/>).
    /// </summary>
    /// <param name="seed">Chooses the stone. Give all the walls and towers of one town the same.</param>
    public static KitMesh CurtainWall(int seed, float length, int lod = Near)
    {
        length = Math.Max(1.5f, length);
        var works = Works.Of(seed);
        var m = new Mason("curtain wall", seed, lod);
        float half = length / 2, t = WallThickness / 2, batter = 0.38f, foot = 1.5f;
        var front = new Facade(new(0, foot, t), Vector3.UnitX);
        var back = new Facade(new(0, 0, -t), -Vector3.UnitX);

        // The foot leans out, so that dropped stones bounce towards whoever stands below.
        m.Quad(works.Wall, works.Tint, new(-half, 0, t + batter), new(half, 0, t + batter), new(half, foot, t), new(-half, foot, t));
        var loops = new List<Opening>();
        int count = (int)MathF.Round(length / 6);
        for (int i = 0; i < count; i++) loops.Add(Loop(-half + length * (i + 0.5f) / count, i % 2 == 0 ? 1.3f : 2.6f));
        m.Wall(front, length, WallWalk - foot, loops, works.Wall, works.Tint);
        m.Wall(back, length, WallWalk, [], works.Wall, works.Tint, false);
        m.Quad(KitMaterial.Cobble, Times(works.Tint, 0.95f), new(-half, WallWalk, t), new(half, WallWalk, t), new(half, WallWalk, -t), new(-half, WallWalk, -t), Vector3.UnitX);

        var parapet = new Facade(new(0, 0, t + Overhang), Vector3.UnitX);
        Battlement(m, parapet, -half, half, WallWalk, 0.5f, works.Wall, works.Tint, works.Dressed);
        m.Quad(KitMaterial.Ashlar, works.Dressed, new(-half, WallWalk, t), new(half, WallWalk, t), new(half, WallWalk, t + Overhang), new(-half, WallWalk, t + Overhang));
        Corbels(m, new Facade(new(0, 0, t), Vector3.UnitX), -half, half, WallWalk, Overhang, works.Dressed);
        if (m.Near)
        {
            // A kerb along the inner edge of the walk, and the holes the scaffold poles left.
            m.Box(KitMaterial.Ashlar, works.Dressed, new(-half, WallWalk, -t), new(half, WallWalk + 0.22f, -t + 0.3f));
            int holes = (int)(length / 3.2f);
            for (int i = 0; i < holes; i++)
                m.Quad(KitMaterial.Iron, Rgb(0.25f, 0.23f, 0.22f), back.At(-half + length * (i + 0.5f) / holes - 0.08f, 3.4f, 0.006f), back.At(-half + length * (i + 0.5f) / holes + 0.08f, 3.4f, 0.006f),
                       back.At(-half + length * (i + 0.5f) / holes + 0.08f, 3.56f, 0.006f), back.At(-half + length * (i + 0.5f) / holes - 0.08f, 3.56f, 0.006f));
        }
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3 P(float y, float z) => new(s * half, y, z);
            Vector3[] section = [P(0, t), P(0, -t), P(WallWalk, -t), P(WallWalk, t)], toe = [P(0, t + batter), P(0, t), P(foot, t)];
            if (s < 0) { Array.Reverse(section); Array.Reverse(toe); }
            m.Poly(works.Wall, works.Tint, section);
            m.Poly(works.Wall, works.Tint, toe);
        }
        m.Mesh.Footprint = new(half, WallHalfDepth);
        return m.Mesh;
    }

    /// <summary>
    /// A round wall tower. Doors at the height of the wall walk open to -x and +x; another at the foot,
    /// to the town (-z).
    /// </summary>
    /// <param name="height">To the fighting platform; 0 for a storey and a half above the wall walk.</param>
    /// <param name="roofed">A pointed roof over the platform; left out, the seed decides.</param>
    public static KitMesh RoundTower(int seed, float radius = 4.4f, float height = 0, bool? roofed = null, int lod = Near)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("round tower", seed, lod);
        float drawn = Draw(rng, 4.2f, 6.0f);
        bool roof = roofed ?? Chance(rng, 0.55f);
        float r = Math.Max(3.6f, radius), top = height > 0 ? height : WallWalk + drawn;
        int merlons = m.Pick(10, 8, 5), sides = merlons * 2;
        float ring = r + 0.35f;

        m.Lathe(works.Wall, works.Tint, 0, 0, sides, m.Far ? [new(r + 0.3f, 0), new(r, top)] : [new(r + 0.55f, 0), new(r, 2.2f), new(r, top)]);
        // Corbelled out for the platform.
        m.Lathe(KitMaterial.Ashlar, works.Dressed, 0, 0, sides, m.Far ? [new(r - 0.05f, top - 0.5f), new(ring, top)] : [new(r, top - 0.75f), new(ring, top - 0.15f), new(ring, top)]);
        if (!m.Far) m.Lathe(KitMaterial.Ashlar, works.Dressed, 0, 0, sides, [new(r, WallWalk - 0.5f), new(r + 0.1f, WallWalk - 0.45f), new(r + 0.1f, WallWalk - 0.25f), new(r, WallWalk - 0.2f)]);
        RingBattlement(m, 0, 0, ring, top, 0.5f, merlons, works.Wall, works.Tint, works.Dressed);
        if (!m.Far) m.Lathe(KitMaterial.Cobble, works.Tint, 0, 0, sides, [new(ring - 0.45f, top + 0.05f), new(0.05f, top + 0.06f)]);

        void Patch(float angle, float y, float w, float h, KitMaterial material, uint tint, string? anchor)
        {
            // A flat panel standing just proud of the curve, with cheeks that run back into it.
            Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle)), right = new(way.Z, 0, -way.X);
            // The one at the foot has to stand clear of the batter there.
            float flat = (y < 1 ? r + 0.5f : r) * MathF.Cos(MathF.PI / sides) - 0.02f;
            var f = new Facade(way * flat, right);
            if (anchor != null) m.Anchor(anchor, way * ((y < 1 ? r + 0.5f : r) + 0.2f) + Vector3.UnitY * (anchor == "door" ? y : y + h / 2), way);
            if (m.Far) return;
            float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.09f;
            m.Slab(f, KitMaterial.Ashlar, works.Dressed, -w / 2 - 0.18f, w / 2 + 0.18f, y, y + h + 0.2f, proud, default, -0.4f);
            m.Quad(material, tint, f.At(-w / 2, y + 0.02f, proud + 0.012f), f.At(w / 2, y + 0.02f, proud + 0.012f), f.At(w / 2, y + h, proud + 0.012f), f.At(-w / 2, y + h, proud + 0.012f));
        }
        uint dark = Rgb(0.22f, 0.2f, 0.19f);
        for (int i = 0; i < 3; i++)
            foreach (float y in (ReadOnlySpan<float>)[3.2f, top - 2.9f])
                Patch((i - 1) * 0.95f + (y > 5 ? 0.45f : 0), y, 0.14f, 1.2f, KitMaterial.Iron, dark, null);
        Patch(MathF.PI, 0.05f, 1.1f, Door, KitMaterial.Planks, works.Timber, "door");
        Patch(MathF.PI / 2, WallWalk + 0.02f, 0.95f, 1.9f, KitMaterial.Planks, works.Timber, "door");
        Patch(-MathF.PI / 2, WallWalk + 0.02f, 0.95f, 1.9f, KitMaterial.Planks, works.Timber, "door");
        Patch(MathF.PI + 0.7f, WallWalk + 1.2f, 0.5f, 0.9f, KitMaterial.Glass, White, "window");
        Patch(0, top - 1.8f, 0.5f, 0.9f, KitMaterial.Glass, White, "window");

        if (roof)
        {
            // On posts above the merlons, wide enough to keep the archers dry.
            float eave = top + Breast + Merlon + 0.15f, reach = ring + 0.35f, peak = eave + r * 1.75f;
            if (m.Near)
                for (int i = 0; i < 6; i++)
                {
                    float a = MathF.Tau * (i + 0.5f) / 6;
                    m.Block(KitMaterial.Timber, works.Timber, MathF.Sin(a) * (ring - 0.75f), top, MathF.Cos(a) * (ring - 0.75f), 0.2f, eave - top + 0.3f, 0.2f);
                }
            if (m.Near)
                m.Lathe(works.Roof, works.RoofTint, 0, 0, sides, [new(0.1f, eave + 0.8f), new(reach, eave - 0.05f), new(reach, eave + 0.1f), new(reach * 0.62f, eave + (peak - eave) * 0.30f), new(0.05f, peak)]);
            else m.Lathe(works.Roof, works.RoofTint, 0, 0, sides, [new(0.1f, eave), new(reach, eave), new(0.05f, peak)]);
            Flagpole(m, 0, peak - 0.2f, 0, 2.2f, works.Timber);
        }
        else Flagpole(m, 0, top, 0, 5.5f, works.Timber);
        m.Mesh.Footprint = new(r + 0.55f, r + 0.55f);
        return m.Mesh;
    }

    /// <summary>
    /// A square wall tower, half in front of the wall and half behind it. Doors as on the round one.
    /// </summary>
    public static KitMesh SquareTower(int seed, float width = 7.6f, float height = 0, bool? roofed = null, int lod = Near)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("square tower", seed, lod);
        float drawn = Draw(rng, 4.4f, 6.2f);
        bool roof = roofed ?? Chance(rng, 0.45f);
        float h = Math.Max(7, width) / 2, top = height > 0 ? height : WallWalk + drawn, o = 0.3f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -h, h, -h, h);
            var holes = new List<Opening>();
            var door = new Opening(0, 0, 1.0f, 1.95f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.18f, Depth = 0.3f, Tint = works.Timber };
            var light = new Opening(0, top - 2.6f, 0.6f, 1.15f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.13f, Uprights = 0, Levels = 1 };
            if (s == 0) { holes.Add(Loop(-h * 0.45f, 3.4f)); holes.Add(Loop(h * 0.45f, 3.4f)); holes.Add(light); }
            else if (s == 2) { holes.Add(door with { W = 1.15f }); holes.Add(light with { Y = WallWalk + 0.6f }); }
            else holes.Add(door with { Y = WallWalk + 0.02f });
            m.Wall(f, 2 * h, top, holes, works.Wall, works.Tint);
            if (!m.Far)
            {
                // It leaves room for the door to the town.
                if (s == 2) { Batter(m, f, -h, -0.78f, 0.3f, 1.2f, works, true, false); Batter(m, f, 0.78f, h, 0.3f, 1.2f, works, false, true); }
                else Batter(m, f, -h, h, 0.3f, 1.2f, works, true, true);
                Corbels(m, f, -h, h, top, o, works.Dressed);
            }
            Facade g = Facade.Around(s, -h - o, h + o, -h - o, h + o);
            float run = s % 2 == 0 ? h + o : h + o - 0.5f;
            Battlement(m, g, -run, run, top, 0.5f, works.Wall, works.Tint, works.Dressed, trim: s % 2 == 0 ? 0 : 0.051f);
        }
        m.Quad(KitMaterial.Ashlar, works.Dressed, new(-h - o, top, -h - o), new(h + o, top, -h - o), new(h + o, top, h + o), new(-h - o, top, h + o));
        m.Quad(KitMaterial.Cobble, works.Tint, new(-h, top + 0.05f, h), new(h, top + 0.05f, h), new(h, top + 0.05f, -h), new(-h, top + 0.05f, -h));
        if (roof)
        {
            float eave = top + Breast + Merlon + 0.45f;
            if (!m.Far)
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                        m.Block(KitMaterial.Timber, works.Timber, sx * (h - 0.35f), top, sz * (h - 0.35f), 0.26f, eave - top + 0.2f, 0.26f);
            m.Hip(works.Roof, works.RoofTint, 2 * h, 2 * h, eave, h * 1.35f, 0.75f, 0.14f);
            Flagpole(m, 0, eave + h * 1.35f, 0, 2.2f, works.Timber);
        }
        else Flagpole(m, 0, top, 0, 5.5f, works.Timber);
        m.Mesh.Footprint = new(h + 0.3f, h + 0.3f);
        return m.Mesh;
    }

    /// <summary>
    /// The town gate: a vaulted passage between two round towers, its portcullis half raised and its
    /// doors thrown open. The road runs along z, <see cref="GateWidth"/> wide; walls join along x at
    /// <see cref="GatehouseJoin"/>.
    /// </summary>
    public static KitMesh Gatehouse(int seed, int lod = Near)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("gatehouse", seed, lod);
        bool roofed = Chance(rng, 0.6f);
        const float r = 3.3f, tx = GateWidth / 2 + r - 0.25f;
        float top = WallWalk + 2.6f, high = WallWalk + Draw(rng, 4.6f, 6.0f), z0 = -3.6f, z1 = 2.2f, deep = z1 - z0;
        var gate = new Opening(0, 0, GateWidth, GateHeight, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.42f, Depth = deep };
        var light = new Opening(0, GateHeight + 1.6f, 0.75f, 1.5f, Head.Pointed) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.15f, Depth = 0.3f, Uprights = 0, Levels = 1 };

        var front = new Facade(new(0, 0, z1), Vector3.UnitX);
        m.Wall(front, 2 * tx, top, [gate, light with { X = -1.1f }, light with { X = 1.1f }], works.Wall, works.Tint);
        var back = new Facade(new(0, 0, z0), -Vector3.UnitX);
        m.Wall(back, 2 * tx, top, [gate with { Depth = 0 }, light with { X = -1.3f }, light with { X = 1.3f }], works.Wall, works.Tint);
        // The house over the gate ends inside the towers in front, but stands free of them behind.
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
            m.Wall(Facade.Around(s, -tx, tx, z0, z1), deep, top, [], works.Wall, works.Tint, false);
        float o = 0.3f;
        Battlement(m, new Facade(new(0, 0, z1 + o), Vector3.UnitX), -tx, tx, top, 0.5f, works.Wall, works.Tint, works.Dressed, Breast, Merlon, false);
        Battlement(m, new Facade(new(0, 0, z0), -Vector3.UnitX), -tx, tx, top, 0.5f, works.Wall, works.Tint, works.Dressed);
        m.Quad(KitMaterial.Ashlar, works.Dressed, new(-tx, top, z1 - 0.02f), new(tx, top, z1 - 0.02f), new(tx, top, z1 + o), new(-tx, top, z1 + o));
        Corbels(m, front, -tx + r, tx - r, top, o, works.Dressed, 0.8f);
        m.Quad(KitMaterial.Cobble, works.Tint, new(-tx, top + 0.03f, z1), new(tx, top + 0.03f, z1), new(tx, top + 0.03f, z0), new(-tx, top + 0.03f, z0));

        int merlons = m.Pick(8, 7, 4), sides = merlons * 2;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = s * tx, z = 1.0f, ring = r + 0.3f;
            m.Lathe(works.Wall, works.Tint, x, z, sides, m.Far ? [new(r + 0.25f, 0), new(r, high)] : [new(r + 0.45f, 0), new(r, 1.8f), new(r, high)]);
            m.Lathe(KitMaterial.Ashlar, works.Dressed, x, z, sides, m.Far ? [new(r - 0.05f, high - 0.5f), new(ring, high)] : [new(r, high - 0.6f), new(ring, high - 0.12f), new(ring, high)]);
            RingBattlement(m, x, z, ring, high, 0.45f, merlons, works.Wall, works.Tint, works.Dressed);
            if (!m.Far) m.Lathe(KitMaterial.Cobble, works.Tint, x, z, sides, [new(ring - 0.4f, high + 0.05f), new(0.05f, high + 0.06f)]);
            if (!m.Far)
                foreach (float a in (ReadOnlySpan<float>)[0.05f, 0.95f, -0.85f])
                    foreach (float y in (ReadOnlySpan<float>)[2.8f, 7.4f])
                    {
                        float t = a * s + (y > 5 ? 0.4f * s : 0);
                        Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                        var f = new Facade(new Vector3(x, 0, z) + way * (r * MathF.Cos(MathF.PI / sides) - 0.02f), new(way.Z, 0, -way.X));
                        float proud = r * (1 - MathF.Cos(MathF.PI / sides)) + 0.08f;
                        m.Slab(f, KitMaterial.Ashlar, works.Dressed, -0.24f, 0.24f, y, y + 1.5f, proud);
                        m.Quad(KitMaterial.Iron, Rgb(0.22f, 0.2f, 0.19f), f.At(-0.07f, y + 0.12f, proud + 0.012f), f.At(0.07f, y + 0.12f, proud + 0.012f), f.At(0.07f, y + 1.36f, proud + 0.012f), f.At(-0.07f, y + 1.36f, proud + 0.012f));
                    }
            if (roofed)
            {
                float eave = high + Breast + Merlon + 0.12f, reach = ring + 0.3f, peak = eave + r * 1.9f;
                if (m.Near)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float a = MathF.Tau * (i + 0.5f) / 5;
                        m.Block(KitMaterial.Timber, works.Timber, x + MathF.Sin(a) * (ring - 0.65f), high, z + MathF.Cos(a) * (ring - 0.65f), 0.18f, eave - high + 0.3f, 0.18f);
                    }
                    m.Lathe(works.Roof, works.RoofTint, x, z, sides, [new(0.1f, eave + 0.8f), new(reach, eave - 0.05f), new(reach, eave + 0.1f), new(reach * 0.6f, eave + (peak - eave) * 0.32f), new(0.05f, peak)]);
                }
                else m.Lathe(works.Roof, works.RoofTint, x, z, sides, [new(0.1f, eave), new(reach, eave), new(0.05f, peak)]);
                Flagpole(m, x, peak - 0.2f, z, 2, works.Timber);
            }
            else Flagpole(m, x, high, z, 4.5f, works.Timber);
            m.Anchor("torch", new(s * (GateWidth / 2 + 0.75f), 2.7f, z1 + 0.35f), Vector3.UnitZ);
            if (m.Near)
            {
                m.Beam(KitMaterial.Timber, works.Timber, new(s * (GateWidth / 2 + 0.75f), 2.05f, z1 - 0.05f), new(s * (GateWidth / 2 + 0.75f), 2.6f, z1 + 0.35f), 0.08f, 0.08f);
                // The door leaf, thrown back against the wall of the passage.
                float px = s * (GateWidth / 2 - 0.02f), ix = s * (GateWidth / 2 - 0.14f);
                m.Box(KitMaterial.Planks, works.Timber, new(Math.Min(px, ix), 0.05f, z0 + 0.5f), new(Math.Max(px, ix), GateHeight - GateWidth / 2 + 0.3f, z0 + 0.5f + GateWidth / 2), s > 0 ? Sides.Right : Sides.Left);
            }
        }
        m.Anchor("door", new(0, 0, z1), Vector3.UnitZ);

        // The portcullis, hoisted to just above the head of a rider.
        if (!m.Far)
        {
            float hung = 2.75f, z = z1 - 0.9f, half = GateWidth / 2, spring = GateHeight - half;
            int uprights = m.Pick(9, 5, 0);
            for (int i = 0; i < uprights; i++)
            {
                float x = half * (2 * (i + 0.5f) / uprights - 1);
                m.Beam(KitMaterial.Iron, Rgb(0.8f, 0.72f, 0.66f), new(x, hung, z), new(x, GateHeight, z), 0.075f, 0.075f, false);
                if (m.Near) using (m.At(x, hung - 0.22f, z)) m.Taper(KitMaterial.Iron, White, 0, 0, 0, 0.005f, 0.005f, 0.09f, 0.09f, 0.22f, false);
            }
            if (m.Near)
                for (int k = 0; k < 4; k++)
                {
                    float y = hung + 0.12f + k * 0.5f, reach = y < spring ? half : MathF.Sqrt(Math.Max(0, half * half - (y - spring) * (y - spring)));
                    m.Beam(KitMaterial.Timber, works.Timber, new(-reach, y, z), new(reach, y, z), 0.11f, 0.11f, false);
                }
        }
        m.Mesh.Footprint = new(tx + r + 0.45f, 4.75f);
        return m.Mesh;
    }

    /// <summary>
    /// The keep: a square great tower with corner turrets, its door a floor above the ground at the head
    /// of a walled stair.
    /// </summary>
    public static KitMesh Keep(int seed, int lod = Near)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("keep", seed, lod);
        float w = Draw(rng, 15, 19), d = Draw(rng, 13, 16), h = Draw(rng, 19, 24), side = Chance(rng, 0.5f) ? 1 : -1;
        bool roofed = Chance(rng, 0.6f);
        float hw = w / 2, hd = d / 2, o = 0.3f, tw = 1.9f, up = 4.2f, extra = 3.6f;
        var glass = new Opening(0, 0, 1.0f, 2.0f, Head.Round) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.22f, Depth = 0.55f, Uprights = 1, Levels = 1, Sill = true };

        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd);
            float wide = s % 2 == 0 ? w : d;
            var holes = new List<Opening>();
            int bays = 3;
            for (int i = 0; i < bays; i++)
            {
                float x = (wide - 2 * tw) * ((i + 0.5f) / bays - 0.5f);
                if (s != 0) holes.Add(Loop(x, 2.4f));
                if (!(s == 0 && i == 1)) holes.Add(glass with { X = x, Y = up + 3.6f, H = 1.8f });
                holes.Add(glass with { X = x, Y = up + 8.4f, W = 1.15f, H = 2.5f });
            }
            if (s == 0)
                holes.Add(new Opening(0, up, 1.7f, 2.9f, Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = works.Dressed, Frame = 0.4f, Depth = 0.7f, Tint = works.Timber, Landmark = true });
            m.Wall(f, wide, h, holes, works.Wall, works.Tint);
            if (!m.Far)
            {
                // Flat buttresses between the bays, and a sloping foot.
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = t * (wide - 2 * tw) / 6;
                    if (s == 0 && m.Middle) continue;
                    m.Slab(f, KitMaterial.Ashlar, works.Dressed, x - 0.45f, x + 0.45f, s == 0 ? up + 3.2f : 0, h - 1.1f, 0.28f);
                }
                m.Slab(f, KitMaterial.Ashlar, works.Dressed, -wide / 2 + tw, wide / 2 - tw, up + 7.3f, up + 7.55f, 0.16f);
                Corbels(m, f, -wide / 2 + tw, wide / 2 - tw, h, o, works.Dressed);
                if (s != 0) Batter(m, f, -wide / 2, wide / 2, 0.7f, 2, works, false, false);
            }
            Facade g = Facade.Around(s, -hw - o, hw + o, -hd - o, hd + o);
            float run = (s % 2 == 0 ? hw : hd) - tw + 0.4f;
            Battlement(m, g, -run, run, h, 0.55f, works.Wall, works.Tint, works.Dressed, ends: false);
        }
        m.Quad(KitMaterial.Ashlar, works.Dressed, new(-hw - o, h, -hd - o), new(hw + o, h, -hd - o), new(hw + o, h, hd + o), new(-hw - o, h, hd + o));
        m.Quad(KitMaterial.Cobble, works.Tint, new(-hw, h + 0.05f, hd), new(hw, h + 0.05f, hd), new(hw, h + 0.05f, -hd), new(-hw, h + 0.05f, -hd));
        for (int c = 0; c < 4; c++)
        {
            float cx = (c % 2 == 0 ? -1 : 1) * (hw - tw + 0.65f), cz = (c < 2 ? -1 : 1) * (hd - tw + 0.65f), top = h + extra;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, cx - tw, cx + tw, cz - tw, cz + tw);
                bool outer = s switch { 0 => cz > 0, 2 => cz < 0, 1 => cx > 0, _ => cx < 0 };
                m.Wall(f, 2 * tw, top, outer ? [Loop(0, 5), Loop(0, 11), Loop(0, h + 0.8f)] : [], works.Wall, works.Tint);
                if (outer && !m.Far) Batter(m, f, -tw, tw, 0.6f, 2.4f, works, true, true);
                Facade g = Facade.Around(s, cx - tw - 0.2f, cx + tw + 0.2f, cz - tw - 0.2f, cz + tw + 0.2f);
                float run = tw + 0.2f - (s % 2 == 0 ? 0 : 0.45f);
                Battlement(m, g, -run, run, top, 0.45f, works.Wall, works.Tint, works.Dressed, 0.8f, 0.8f, trim: s % 2 == 0 ? 0 : 0.051f);
            }
            using (m.At(cx, top, cz))
            {
                float a = tw + 0.2f;
                m.Quad(KitMaterial.Ashlar, works.Dressed, new(-a, 0, -a), new(a, 0, -a), new(a, 0, a), new(-a, 0, a));
                m.Quad(KitMaterial.Cobble, works.Tint, new(-tw, 0.04f, tw), new(tw, 0.04f, tw), new(tw, 0.04f, -tw), new(-tw, 0.04f, -tw));
            }
            if (c == 3) Flagpole(m, cx, top, cz, 5, works.Timber);
        }
        if (roofed)
        {
            using var _ = m.At(0, h, 0, w > d ? QuarterTurn : 0);
            float a = Math.Min(w, d) - 2 * tw - 1.2f, b = Math.Max(w, d) - 2 * tw - 1.2f;
            m.Block(works.Wall, works.Tint, 0, 0, 0, a, 0.9f, b, Sides.Bottom | Sides.Top);
            m.Hip(works.Roof, works.RoofTint, a, b, 0.9f, a * 0.42f, 0.25f, 0.12f);
        }
        // The stair climbs along the front to a landing before the door.
        float land = 2.6f, wideStair = 2.2f, run2 = hw - 0.34f;
        float lx0 = -side * 1.4f, lx1 = side * 1.7f;
        m.Box(works.Wall, works.Tint, new(Math.Min(lx0, lx1), 0, hd), new(Math.Max(lx0, lx1), up - 0.03f, hd + land), Sides.Bottom | Sides.Back);
        int steps = m.Pick(14, 5, 1);
        for (int i = 0; i < steps; i++)
        {
            float a = lx1 + side * run2 * i / steps, b = lx1 + side * run2 * (i + 1) / steps, y = up * (1 - (i + 1f) / (steps + 1));
            if (m.Far) y = up * 0.5f;
            m.Box(works.Wall, works.Tint, new(Math.Min(a, b), 0, hd), new(Math.Max(a, b), y, hd + wideStair), Sides.Bottom | (side > 0 ? Sides.Left : Sides.Right));
        }
        if (!m.Far)
        {
            // Its parapet, in one slope beside the steps.
            float z0 = hd + wideStair, z1 = hd + wideStair + 0.4f, end = lx1 + side * run2, rail = 0.95f;
            Vector3 A(float x, float y, float z) => new(x, y, z);
            float yTop = up + rail, yEnd = up / (steps + 1) + rail * 0.8f;
            Vector3[] outer = [A(lx1, 0, z1), A(end, 0, z1), A(end, yEnd, z1), A(lx1, yTop, z1)];
            Vector3[] inner = [A(end, 0, z0), A(lx1, 0, z0), A(lx1, yTop, z0), A(end, yEnd, z0)];
            Vector3[] cap = [A(lx1, yTop, z1), A(end, yEnd, z1), A(end, yEnd, z0), A(lx1, yTop, z0)];
            Vector3[] stop = [A(end, 0, z1), A(end, 0, z0), A(end, yEnd, z0), A(end, yEnd, z1)], start = [A(lx1, up - 0.03f, z0), A(lx1, up - 0.03f, z1), A(lx1, yTop, z1), A(lx1, yTop, z0)];
            if (side < 0) foreach (Vector3[] face in new[] { outer, inner, cap, stop, start }) Array.Reverse(face);
            m.Poly(works.Wall, works.Tint, outer);
            m.Poly(works.Wall, works.Tint, inner);
            m.Poly(KitMaterial.Ashlar, works.Dressed, cap);
            m.Poly(works.Wall, works.Tint, stop);
            m.Poly(works.Wall, works.Tint, start);
            m.Box(works.Wall, works.Tint, new(Math.Min(lx0, lx1), up - 0.03f, hd + land - 0.35f), new(Math.Max(lx0, lx1), up + rail, hd + land));
            float ex = side > 0 ? lx0 : lx0 - 0.35f;
            m.Box(works.Wall, works.Tint, new(ex, up - 0.03f, hd), new(ex + 0.35f, up + rail, hd + land - 0.35f), Sides.Bottom | Sides.Back | Sides.Front);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 1.35f, up + 2.1f, hd + 0.25f), Vector3.UnitZ);
        m.Mesh.Footprint = new(hw + 1.3f, hd + 2.7f);
        return m.Mesh;
    }

    /// <summary>
    /// A palisade of sharpened logs, along x, for a village that cannot pay a mason.
    /// </summary>
    public static KitMesh Palisade(int seed, float length, int lod = Near)
    {
        length = Math.Max(0.6f, length);
        var rng = new Rng(seed ^ 0x3C1);
        var m = new Mason("palisade", seed, lod);
        uint oak = Times(Rgb(0.88f, 0.80f, 0.70f), Draw(rng, 0.85f, 1));
        float half = length / 2, high = 3.3f;
        if (m.Far)
        {
            m.Box(KitMaterial.Planks, Times(oak, 0.8f), new(-half, 0, -0.12f), new(half, high - 0.1f, 0.12f));
            m.Mesh.Footprint = new(half, 0.35f);
            return m.Mesh;
        }
        int count = Math.Max(2, (int)MathF.Round(length / (m.Near ? 0.29f : 0.58f)));
        float pitch = length / count, r = pitch * (m.Near ? 0.53f : 0.56f);
        for (int i = 0; i < count; i++)
        {
            float x = -half + pitch * (i + 0.5f), h = high + (float)m.Trim.Range(-0.16, 0.16), z = (float)m.Trim.Range(-0.03, 0.03);
            uint shade = Times(oak, (float)m.Trim.Range(0.78, 1));
            m.Lathe(KitMaterial.Timber, shade, x, z, m.Pick(6, 4, 0), [new(r, 0), new(r * 0.94f, h - 0.45f), new(0.02f, h)], m.Near, 0.5f);
        }
        if (m.Near)
        {
            foreach (float y in (ReadOnlySpan<float>)[0.9f, 2.35f])
                m.Beam(KitMaterial.Timber, oak, new(-half, y, -r - 0.06f), new(half, y, -r - 0.06f), 0.15f, 0.17f);
            int props = Math.Max(1, (int)(length / 3.2f));
            for (int i = 0; i < props; i++)
            {
                float x = -half + length * (i + 0.5f) / props;
                m.Beam(KitMaterial.Timber, oak, new(x, -0.05f, -1.5f), new(x, 2.3f, -r - 0.1f), 0.15f, 0.15f);
            }
        }
        m.Mesh.Footprint = new(half, 0.35f);
        return m.Mesh;
    }

    /// <summary>
    /// A timber watchtower: four raking legs, a railed platform under a small roof, a ladder, and a
    /// fire basket to give the alarm.
    /// </summary>
    public static KitMesh Watchtower(int seed, int lod = Near)
    {
        var works = Works.Of(seed);
        var rng = new Rng(seed);
        var m = new Mason("watchtower", seed, lod);
        float h = Draw(rng, 8.5f, 12), foot = Draw(rng, 2.1f, 2.5f), head = 1.55f;
        bool thatch = Chance(rng, 0.5f);
        uint oak = works.Timber;
        float Reach(float y) => foot + (head - foot) * y / h;
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
            {
                m.Beam(KitMaterial.Timber, oak, new(sx * foot, -0.08f, sz * foot), new(sx * head, h, sz * head), 0.26f, 0.26f, false);
                m.Block(KitMaterial.Timber, oak, sx * (head + 0.1f), h + 0.1f, sz * (head + 0.1f), 0.18f, 2.2f, 0.18f, Sides.Bottom);
            }
        int tiers = m.Pick(3, 2, 0);
        for (int k = 0; k < tiers; k++)
        {
            float y0 = h * k / tiers + (k == 0 ? 0.5f : 0.1f), y1 = h * (k + 1) / tiers - 0.1f, a = Reach(y0), b = Reach(y1);
            for (int s = 0; s < 4; s++)
            {
                using var _ = m.At(0, 0, 0, s * QuarterTurn);
                m.Beam(KitMaterial.Timber, oak, new(-a, y0, a), new(b, y1, b), 0.13f, 0.13f, false);
                if (m.Near) m.Beam(KitMaterial.Timber, Times(oak, 0.92f), new(a, y0, a + 0.12f), new(-b, y1, b + 0.12f), 0.13f, 0.1f, false);
                if (m.Near && k > 0) m.Beam(KitMaterial.Timber, oak, new(-a - 0.1f, y0 - 0.1f + s % 2 * 0.03f, a), new(a + 0.1f, y0 - 0.1f + s % 2 * 0.03f, a), 0.16f, 0.16f);
            }
        }
        float p = head + 0.75f;
        m.Box(KitMaterial.Planks, oak, new(-p, h, -p), new(p, h + 0.12f, p), Sides.None, Vector3.UnitX);
        if (!m.Far)
        {
            // Boarded breastwork on all sides, but for the gap at the ladder.
            for (int s = 0; s < 4; s++)
            {
                using var _ = m.At(0, 0, 0, s * QuarterTurn);
                float from = s == 2 ? -p + 1.3f : -p;
                float inset = s % 2 == 0 ? 0 : 0.08f;
                m.Box(KitMaterial.Planks, Times(oak, 0.95f), new(from + inset, h + 0.12f, p - 0.08f), new(p - inset, h + 1.1f, p), Sides.Bottom);
                if (m.Near) m.Beam(KitMaterial.Timber, oak, new(from, h + 1.14f, p - 0.04f), new(p, h + 1.14f, p - 0.04f), 0.16f, 0.09f + inset * 0.2f);
            }
        }
        else m.Block(KitMaterial.Planks, oak, 0, h + 0.12f, 0, 2 * p - 0.02f, 0.9f, 2 * p - 0.02f);
        float eave = h + 2.25f;
        m.Hip(thatch ? KitMaterial.Thatch : KitMaterial.Planks, thatch ? White : Rgb(0.8f, 0.72f, 0.64f), 2 * head + 0.4f, 2 * head + 0.4f, eave, 1.7f, 0.65f, thatch ? 0.25f : 0.09f);
        if (m.Near)
        {
            // Up the back, through the gap.
            float lx = -p + 0.65f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                m.Beam(KitMaterial.Timber, oak, new(-lx + s * 0.22f, -0.05f, -p - 1.3f), new(-lx + s * 0.22f, h + 1.0f, -p - 0.06f), 0.07f, 0.09f);
            int rungs = (int)(h / 0.34f);
            for (int i = 1; i < rungs; i++)
            {
                float t = i / (float)rungs, y = (h + 1.0f) * t, z = -p - 1.3f + 1.24f * t;
                m.Beam(KitMaterial.Timber, oak, new(-lx - 0.22f, y, z), new(-lx + 0.22f, y, z), 0.045f, 0.045f, false);
            }
        }
        // The alarm fire hangs out over the front.
        Vector3 fire = new(p - 0.3f, h + 1.35f, p + 0.55f);
        if (!m.Far)
        {
            m.Beam(KitMaterial.Timber, oak, new(p - 0.3f, h + 0.9f, p - 0.1f), new(p - 0.3f, h + 0.95f, p + 0.6f), 0.1f, 0.1f);
            m.Lathe(KitMaterial.Iron, White, fire.X, fire.Z, m.Pick(8, 5, 0), [new(0.05f, h + 1.0f), new(0.24f, h + 1.32f), new(0.16f, h + 1.3f), new(0.02f, h + 1.2f)]);
        }
        m.Anchor("torch", fire, Vector3.UnitY);
        m.Mesh.Footprint = new(foot + 0.15f, foot + 0.15f);
        return m.Mesh;
    }
}
