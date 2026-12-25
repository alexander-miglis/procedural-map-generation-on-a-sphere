// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where Iberians pray: a mosque that was made a church, Romanesque fortresses of God, brick parish churches.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>
    /// Ridged roofs side by side, one over each aisle, with the gutters between them. Their ends slope as
    /// well, and a parapet all round hides where they start.
    /// </summary>
    private static void IberianFurrows(Mason m, float x0, float x1, float z0, float z1, float y, float rise, int count, uint tint)
    {
        float w = (x1 - x0) / count;
        for (int i = 0; i < count; i++)
        {
            float a = x0 + w * i, b = a + w, c = (a + b) / 2, run = w * 0.5f;
            Vector3 fl = new(a, y, z1), fr = new(b, y, z1), bl = new(a, y, z0), br = new(b, y, z0), top = new(c, y + rise, z1 - run), end = new(c, y + rise, z0 + run);
            m.Quad(KitMaterial.RoofTile, tint, fr, br, end, top, new(-1, rise / w * 2, 0));
            m.Quad(KitMaterial.RoofTile, tint, bl, fl, top, end, new(1, rise / w * 2, 0));
            m.Poly(KitMaterial.RoofTile, tint, [fl, fr, top], new(0, 1, -1));
            m.Poly(KitMaterial.RoofTile, tint, [br, bl, end], new(0, 1, 1));
            if (m.Near) m.Beam(KitMaterial.RoofTile, Times(tint, 0.85f), end, top, 0.26f, 0.16f);
        }
    }

    /// <summary>
    /// A doorway of the Romanesque kind: arch within arch, each a step farther back, a slim column in
    /// every step. The hole for it is <see cref="IberianPorch"/>.
    /// </summary>
    /// <param name="w">Clear width of the door; the outermost arch is two steps wider for each ring.</param>
    /// <param name="spring">Height of the capitals.</param>
    private static void IberianArchivolts(Mason m, in Facade f, float x, float w, float spring, int rings, float step, KitMaterial wall, uint tint, uint a, uint b, uint leaf)
    {
        m.Anchor("door", f.At(x, 0, 0.02f), f.Out);
        float inner = w / 2, outer = inner + rings * step, top = spring + outer + 0.3f, half = outer + 0.3f;
        Vector2[] rim = IberianRim(IberianHead.Round, 0, m.Near ? 5 : 2, 0);
        Facade face = f;
        if (!m.Near)
        {
            for (int k = m.Middle ? 0 : 1; k < 2; k++)
            {
                float r = k == 0 ? outer : inner + (m.Far ? step : 0), z = 0.035f + k * 0.03f;
                var shape = new List<Vector3> { f.At(x - r, 0, z), f.At(x + r, 0, z) };
                foreach (Vector2 p in rim) shape.Add(face.At(x + p.X * r, spring + p.Y * r, z));
                m.Poly(k == 0 ? KitMaterial.Ashlar : KitMaterial.Planks, k == 0 ? Times(a, 0.8f) : Times(leaf, 0.7f), shape.ToArray());
            }
            return;
        }
        var edge = new Vector2[rim.Length];
        for (int i = 0; i < rim.Length; i++) edge[i] = rim[i] * outer + new Vector2(0, spring);
        IberianSpandrels(m, f, x, half, top, edge, spring, wall, tint);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float l = s < 0 ? x - half : x + outer, r = s < 0 ? x - outer : x + half;
            m.Quad(wall, tint, f.At(l, 0), f.At(r, 0), f.At(r, spring), f.At(l, spring));
        }
        const float deep = 0.32f;
        for (int k = 0; k <= rings; k++)
        {
            float r = outer - k * step, z = -k * deep, back = k == rings ? z - 0.3f : z - deep;
            uint shade = k % 2 == 0 ? a : b;
            Vector3 P(int i, float radius, float depth) => face.At(x + rim[i].X * radius, spring + rim[i].Y * radius, depth);
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                m.Quad(KitMaterial.Ashlar, Times(shade, 0.85f), P(i, r, z), P(i + 1, r, z), P(i + 1, r, back), P(i, r, back));
                if (k < rings) m.Quad(KitMaterial.Ashlar, k % 2 == 0 ? b : a, P(i, r, back), P(i + 1, r, back), P(i + 1, r - step, back), P(i, r - step, back));
            }
            m.Quad(wall, Times(tint, 0.85f), f.At(x + r, 0, z), f.At(x + r, spring, z), f.At(x + r, spring, back), f.At(x + r, 0, back));
            m.Quad(wall, Times(tint, 0.85f), f.At(x - r, spring, z), f.At(x - r, 0, z), f.At(x - r, 0, back), f.At(x - r, spring, back));
            if (k == rings) break;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                float l = s < 0 ? x - r : x + r - step;
                m.Quad(wall, tint, f.At(l, 0, back), f.At(l + step, 0, back), f.At(l + step, spring, back), f.At(l, spring, back));
                Vector3 at = f.At(x + s * (r - step * 0.42f), 0, back + step * 0.36f);
                m.Lathe(KitMaterial.Ashlar, a, at.X, at.Z, 6, [new(step * 0.32f, at.Y), new(step * 0.28f, at.Y + spring - 0.34f), new(step * 0.42f, at.Y + spring - 0.06f), new(step * 0.42f, at.Y + spring)]);
            }
        }
        float floor = -rings * deep - 0.3f;
        m.Quad(KitMaterial.Planks, leaf, f.At(x - inner, 0, floor), f.At(x + inner, 0, floor), f.At(x + inner, spring + inner, floor), f.At(x - inner, spring + inner, floor));
        m.Quad(KitMaterial.Iron, IberianDark, f.At(x - 0.02f, 0, floor + 0.02f), f.At(x + 0.02f, 0, floor + 0.02f), f.At(x + 0.02f, spring + inner, floor + 0.02f), f.At(x - 0.02f, spring + inner, floor + 0.02f));
    }

    private static Opening IberianPorch(float x, float w, float spring, int rings, float step)
    {
        float half = w / 2 + rings * step + 0.3f;
        return new(x, 0, 2 * half, spring + half, Head.Flat, Fill.Open) { Frame = 0, Depth = 0 };
    }

    private static Opening IberianSlit(float x, float y, float w, float h, uint stone) => new(x, y, w, h, Head.Round)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = stone, Frame = Math.Max(0.18f, w * 0.22f), Depth = 0.42f, Uprights = w > 1.1f ? 1 : 0, Levels = h > 2 ? 2 : 1
    };

    /// <summary>
    /// A bell tower of the Moorish kind: nets of brickwork on its flanks, twin windows one above the
    /// other where the ramp inside turns, then the bells, and a smaller lantern on top of them.
    /// </summary>
    /// <param name="shaft">Height of the plain part, to the floor of the bells.</param>
    /// <param name="lantern">0 for a tiled roof straight on the bells, 1 for a small second stage, 2 for one with a dome.</param>
    /// <returns>Where the roof ends.</returns>
    private static float IberianMinaret(Mason m, float x, float z, float half, float shaft, float bells, int lantern, in IberianOrder o, uint dressed, uint net, uint clay)
    {
        var small = o with { Band = Math.Min(o.Band, 0.24f), Shaft = 0.14f, Steps = (1, 2) };
        int rows = Math.Clamp((int)((shaft - 9) / 6.5f), 2, 3);
        float low = Math.Min(9, shaft * 0.3f), storey = (shaft - low - 1.6f) / rows, field = half * 0.52f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half);
            var cut = new List<Opening>();
            for (int i = 0; i < rows; i++) cut.Add(IberianPane(0, low + storey * i + storey * 0.28f, Math.Min(1.7f, half * 0.42f), Math.Min(3.0f, storey * 0.55f)));
            m.Wall(f, 2 * half, shaft, m.Near ? cut : [], o.Wall, o.Tint, false);
            foreach (Opening c in cut) IberianTwin(m, f, c.X, c.Y, c.W, c.H, o, 2, false);
            if (m.Far) continue;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
            {
                float c = k * half * 0.62f, y0 = low + 0.3f, y1 = shaft - 2.2f;
                m.Quad(KitMaterial.Plaster, Times(net, m.Near ? 0.62f : 0.78f), f.At(c - field / 2, y0, 0.008f), f.At(c + field / 2, y0, 0.008f), f.At(c + field / 2, y1, 0.008f), f.At(c - field / 2, y1, 0.008f));
                if (m.Near) IberianNet(m, f, c - field / 2, c + field / 2, y0, y1, 3, half * 0.036f, o.Wall == KitMaterial.Brick ? KitMaterial.Brick : KitMaterial.Plaster, o.Wall == KitMaterial.Brick ? White : net);
            }
            // A blind arcade under the cornice.
            if (m.Near)
                foreach (Opening b in Row(4, 2 * half - 1.4f, new Opening(0, shaft - 1.75f, half * 0.22f, 1.15f, Head.Round)))
                {
                    Vector2[] rim = b.Outline(2);
                    var pane = new Vector3[rim.Length];
                    for (int i = 0; i < rim.Length; i++) pane[i] = f.At(rim[i], 0.01f);
                    m.Poly(KitMaterial.Plaster, Times(net, 0.5f), pane);
                }
        }
        IberianCornice(m, x - half, x + half, z - half, z + half, shaft, 0.28f, 0.35f, dressed);
        float y = shaft + 0.35f, r = half - 0.15f;
        IberianBelfry(m, x, z, r, y, bells, m.Near ? 3 : 2, Math.Min(half * 0.16f, 0.48f) , small);
        y += bells;
        IberianCornice(m, x - r, x + r, z - r, z + r, y, 0.32f, 0.35f, dressed);
        y += 0.35f;
        if (lantern == 0)
        {
            IberianHip(m, x - r, x + r, z - r, z + r, y + 0.1f, r * 0.75f, 0.45f, clay, 0.6f);
            return y + r * 0.75f;
        }
        IberianCrown(m, x - r, x + r, z - r, z + r, y, 0.4f, o.Wall, o.Tint, dressed, 0.55f, 1.0f, 1.5f);
        float q = r * 0.56f, stage = bells * 0.72f;
        IberianBelfry(m, x, z, q, y, stage, m.Near ? 2 : 1, 0.4f, small with { Band = 0, Plain = true, Painted = true }, false);
        y += stage;
        IberianCornice(m, x - q, x + q, z - q, z + q, y, 0.22f, 0.25f, dressed);
        y += 0.25f;
        if (lantern == 1)
        {
            IberianHip(m, x - q, x + q, z - q, z + q, y + 0.05f, q * 1.15f, 0.25f, clay, 0.5f);
            return y + q * 1.15f;
        }
        IberianDome(m, x, z, q * 0.86f, y, q * 0.45f, o.Wall, o.Tint, KitMaterial.Plaster, Rgb(0.42f, 0.62f, 0.66f), dressed, 1.05f, true);
        return y + q * 2.4f;
    }

    // ---- Cathedral --------------------------------------------------------------------------------

    /// <summary>
    /// The mother church of a great city: more often than not the mosque of its former masters, else a
    /// Romanesque one built to be defended.
    /// </summary>
    private static KitMesh IberianCathedral(int seed, int lod) => (seed & 0x7fffffff) % 5 is 1 or 4 ? IberianFortress(seed, lod) : IberianMosque(seed, lod);

    /// <summary>
    /// A mosque made into a cathedral, after Cordoba and Seville: a walled court of orange trees with the
    /// minaret beside its gate, a wide low hall under many parallel roofs, and out of the middle of it the
    /// high nave and dome that the bishops could not do without.
    /// </summary>
    private static KitMesh IberianMosque(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian cathedral", seed, lod);
        bool brick = Chance(rng, 0.4f), dome = Chance(rng, 0.7f);
        uint gold = IberianGold(rng), clay = IberianClay(rng), oak = Oak(rng);
        KitMaterial wall = brick ? KitMaterial.Brick : KitMaterial.Ashlar;
        KitMaterial skin = brick ? KitMaterial.Plaster : KitMaterial.Ashlar;
        uint tint = brick ? Rgb(1, 0.92f, 0.82f) : gold, coat = brick ? IberianTapial(rng) : gold, dressed = brick ? Rgb(1, 0.93f, 0.78f) : Mix(gold, White, 0.5f), red = Rgb(0.80f, 0.36f, 0.25f), pale = Rgb(1, 0.95f, 0.84f), field = Rgb(0.86f, 0.50f, 0.36f);
        float side = Chance(rng, 0.5f) ? 1 : -1, h = Draw(rng, 8.0f, 9.2f), depth = Draw(rng, 21, 26), high = Draw(rng, 16.5f, 20), shaft = Draw(rng, 27, 35), half = Draw(rng, 4.1f, 4.8f), bells = Draw(rng, 6, 7.5f);
        int lantern = 1 + rng.NextInt(2), aisles = 6 + rng.NextInt(3);
        const float hw = 15.6f, front = 41.0f, back = -41.4f, deep = 3.1f, yard = 6.6f;
        float zc = front - depth;
        var arches = new IberianOrder(IberianHead.Horseshoe, wall, tint, pale, red) { Band = 0.42f, Shaft = 0.2f, Steps = (1, 4) };

        // ---- The outer wall with its buttresses, and between them the gates.
        foreach (int s in (ReadOnlySpan<int>)[1, 3, 2])
        {
            Facade f = Facade.Around(s, -hw, hw, back, zc);
            float wide = s == 2 ? 2 * hw : zc - back;
            int bays = s == 2 ? 5 : (int)MathF.Round(wide / 6.6f);
            float bay = wide / bays;
            var gates = new List<IberianPortal>();
            var lights = new List<Opening>();
            for (int i = 0; i < bays; i++)
            {
                float x = bay * (i + 0.5f) - wide / 2;
                if (i % 2 == 0) lights.Add(IberianSlit(x, h * 0.44f, 1.2f, 2.6f, dressed));
                else gates.Add(new(x, 0, 1.9f, 3.5f, Fill.Door, arches with { Band = 0.5f, Steps = (1, 3) })
                {
                    Depth = 0.45f, Margin = 0.36f, Alfiz = 0.2f, Frame = dressed, FieldTint = i % 4 == 1 ? Rgb(0.84f, 0.45f, 0.32f) : Rgb(0.95f, 0.74f, 0.48f), Leaf = Rgb(0.70f, 0.50f, 0.36f)
                });
            }
            m.Wall(f, wide, h, m.Near ? [.. gates.Select(g => g.Hole), .. lights] : lights, skin, coat, false);
            for (int i = 0; i < gates.Count; i++)
            {
                IberianPortal g = gates[i];
                // From afar one on each side is enough, but torches and people still find them all.
                if (m.Far && i != 1) m.Anchor("door", f.At(g.X, 0, 0.02f), f.Out);
                else IberianGate(m, f, g);
                if (!m.Near) continue;
                // Beside each gate a pair of blind lattice windows, over it a moulding.
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = g.X + k * (g.Half + 0.62f), y = g.Spring - 0.3f;
                    m.Quad(KitMaterial.Plaster, field, f.At(x - 0.42f, y, 0.008f), f.At(x + 0.42f, y, 0.008f), f.At(x + 0.42f, y + 1.7f, 0.008f), f.At(x - 0.42f, y + 1.7f, 0.008f));
                    if (s != 2 && i % 2 == 1) IberianNet(m, f, x - 0.42f, x + 0.42f, y, y + 1.7f, 2, 0.09f, KitMaterial.Plaster, pale);
                }
                m.Slab(f, KitMaterial.Ashlar, dressed, g.X - g.Half - 1.1f, g.X + g.Half + 1.1f, g.Top + 0.3f, g.Top + 0.5f, 0.12f);
            }
            for (int i = 0; i <= bays; i++)
            {
                if (m.Far && i % 3 != 0) continue;
                Vector3 at = f.At(Math.Clamp(bay * i - wide / 2, -wide / 2 + 0.88f, wide / 2 - 0.88f), 0, 0.2f);
                using var _ = m.At(at.X, 0, at.Z, MathF.Atan2(f.Out.X, f.Out.Z));
                if (m.Far)
                {
                    m.Taper(skin, coat, 0, 0, 0, 1.7f, 1.3f, 1.5f, 0, h + 1.4f, false);
                    continue;
                }
                m.Block(skin, coat, 0, 0, 0, 1.7f, h + 1.1f, 1.3f, Sides.Bottom | Sides.Top);
                m.Taper(wall, dressed, 0, h + 1.1f, 0, 1.7f, 1.3f, 0, 0, 1.0f, false);
            }
            IberianMerlons(m, f, s == 2 ? -hw : 0.5f - wide / 2, s == 2 ? hw : wide / 2 - 0.5f, h, 0.5f, skin, coat, dressed, 0.6f, 1.05f, 2.6f, s == 2 ? 1 : 0);
        }
        IberianFurrows(m, -hw + 0.45f, hw - 0.45f, back + 0.45f, zc - 0.45f, h + 0.05f, 31f / aisles * 0.30f, m.Far ? (aisles + 1) / 2 : aisles, clay);

        // ---- The court. The hall opens to it along its whole front.
        var court = new Vector4(-hw + deep, zc, hw - deep, front - deep);
        IberianGalleries(m, court, 0, 2.7f, 5.0f, deep - 0.5f, true, 5.2f, 0.46f, arches with { Wall = skin, Tint = coat, Painted = true, Steps = (1, 3) }, oak, Rgb(0.6f, 0.42f, 0.3f));
        var (nave, across) = IberianInside(2, court);
        m.Quad(skin, coat, nave.At(-hw, 5.0f), nave.At(hw, 5.0f), nave.At(hw, h), nave.At(-hw, h));
        IberianMerlons(m, nave, -hw, hw, h, 0.5f, skin, coat, dressed, 0.6f, 1.05f, 2.6f, 1);
        if (!m.Far) m.Slab(nave, KitMaterial.Ashlar, dressed, -across / 2, across / 2, h - 0.6f, h - 0.35f, 0.14f);
        foreach (int s in (ReadOnlySpan<int>)[0, 1, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, zc, front);
            float wide = s == 0 ? 2 * hw : depth;
            m.Wall(f, wide, yard, [], skin, coat, false);
            IberianMerlons(m, f, -wide / 2, wide / 2, yard, 0.5f, skin, coat, dressed, 0.5f, 1.0f, 2.9f, s == 0 ? 1 : 2);
            // The galleries lean against it, and fall towards the trees.
            var (inner, _) = IberianInside(s, new(-hw + 0.5f, zc - (s == 0 ? 0 : deep), hw - 0.5f, front - 0.5f));
            float run = deep - 0.5f + 0.45f, reach = s == 0 ? hw - 0.5f : (front - 0.5f - zc + deep) / 2;
            if (s == 0) IberianLean(m, inner, -reach, reach, 6.5f, 4.85f, run, clay, 2.2f, run, -run, false);
            else if (s == 1) IberianLean(m, inner, -reach + deep, reach, 6.5f, 4.85f, run, clay, 2.2f, 0, -run, false);
            else IberianLean(m, inner, -reach, reach - deep, 6.5f, 4.85f, run, clay, 2.2f, run, 0, false);
        }
        float cz = (court.Y + court.W) / 2;
        m.Quad(KitMaterial.Cobble, Rgb(1, 0.93f, 0.82f), new(-hw + 0.4f, 0.05f, front - 0.4f), new(hw - 0.4f, 0.05f, front - 0.4f), new(hw - 0.4f, 0.05f, zc - deep), new(-hw + 0.4f, 0.05f, zc - deep));
        IberianPool(m, -1.6f, 1.6f, cz - 1.6f, cz + 1.6f, 0.05f);
        int rows = m.Pick(3, 2, 1), files = m.Pick(2, 2, 1);
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < files; j++)
            {
                float x = (court.Z - court.X) * (files == 1 ? 0.25f : 0.62f * j - 0.31f), z = cz + (court.W - court.Y) * 0.82f * ((i + 0.5f) / rows - 0.5f);
                IberianTree(m, x, z, 0.04f, 4.2f);
            }

        // ---- The gate of the court, and the tower beside it.
        const float gz = front + 0.75f, gw = 7.6f, gh = 10.4f;
        float gx = -side * 1.5f;
        var gate = new IberianPortal(0, 0, 3.0f, 5.0f, Fill.Door, arches with { Band = 0.7f, Steps = (1, 5) })
        {
            Depth = 0.55f, Margin = 0.5f, Alfiz = 0.26f, Frame = dressed, FieldTint = Rgb(0.84f, 0.45f, 0.32f), Leaf = Rgb(0.85f, 0.62f, 0.34f)
        };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, gx - gw / 2, gx + gw / 2, front - 1.6f, gz);
            float wide = s % 2 == 0 ? gw : gz - front + 1.6f;
            m.Wall(f, wide, gh, s == 0 && m.Near ? [gate.Hole] : [], wall, tint, false);
            if (s != 0) continue;
            IberianGate(m, f, gate);
            if (m.Far) continue;
            float y0 = gate.Top + 0.45f, y1 = gh - 0.4f;
            m.Quad(KitMaterial.Plaster, field, f.At(-gw / 2 + 0.5f, y0, 0.008f), f.At(gw / 2 - 0.5f, y0, 0.008f), f.At(gw / 2 - 0.5f, y1, 0.008f), f.At(-gw / 2 + 0.5f, y1, 0.008f));
            IberianNet(m, f, -gw / 2 + 0.5f, gw / 2 - 0.5f, y0, y1, 8, 0.12f, KitMaterial.Plaster, pale);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, KitMaterial.Ashlar, dressed, k * (gw / 2 - 0.2f) - 0.2f, k * (gw / 2 - 0.2f) + 0.2f, 0, gh, 0.14f);
        }
        if (m.Far) m.Quad(wall, tint, new(gx - gw / 2, gh, gz), new(gx + gw / 2, gh, gz), new(gx + gw / 2, gh, front - 1.6f), new(gx - gw / 2, gh, front - 1.6f));
        else IberianCrown(m, gx - gw / 2, gx + gw / 2, front - 1.6f, gz, gh, 0.4f, wall, tint, dressed, 0.5f, 1.0f, 1.6f);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(gx + k * (gw / 2 - 0.2f), 2.7f, gz + 0.45f), Vector3.UnitZ);

        float tx = side * (hw + 0.7f - half), tz = front + 0.72f - half;
        float peak = IberianMinaret(m, tx, tz, half, shaft, bells, lantern, arches, dressed, brick ? pale : Mix(gold, White, 0.7f), clay);
        Cross(m, tx, peak, tz, 1.8f);

        // ---- The cathedral inside the mosque: nave, transept and what stands over their crossing.
        float nw = Draw(rng, 9.0f, 10.5f), zx = back + (zc - back) * Draw(rng, 0.40f, 0.50f), rise = nw / 2 * 0.52f, zn0 = back + 7, zn1 = zc - 7;
        const float arm = 12.6f;
        var tiles = new RoofPlan(nw, zn0, zn1, high, rise) { Tint = clay, Eave = 0.45f, VergeFront = 0.05f, VergeBack = 0.05f, Along = 1, Up = 1, GableMaterial = skin, GableTint = coat, EdgeTint = oak, Thick = 0.13f };
        // One vessel of the cross in its own frame, its ridge along z; `centre` is where the other one meets it.
        void Ship(float from, float to, float centre, int count)
        {
            float length = to - from, tall = high - h;
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -nw / 2, nw / 2, from, to, h);
                bool Clear(float x, float room) => MathF.Abs(f.At(x, 0).Z - centre) > nw / 2 + room;
                m.Wall(f, length, tall, Row(count, length, IberianSlit(0, tall * 0.32f, 1.5f, tall * 0.52f, dressed) with { Levels = 1, Uprights = 0 }).Where(o => Clear(o.X, 0.9f)).ToList(), skin, coat);
                if (m.Far) continue;
                for (int i = 0; i <= count; i++)
                {
                    float x = Math.Clamp(length * (i / (float)count - 0.5f), -length / 2 + 0.72f, length / 2 - 0.72f);
                    if (!Clear(x, 0.8f)) continue;
                    Vector3 at = f.At(x, 0, 0.3f);
                    m.Block(skin, coat, at.X, h, at.Z, 0.9f, tall - 0.5f, 1.4f, Sides.Bottom | Sides.Top);
                    m.Taper(KitMaterial.Ashlar, dressed, at.X, high - 0.5f, at.Z, 0.9f, 1.4f, 0, 0, 2.6f, false);
                }
            }
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
                m.Gable(Facade.Around(s, -nw / 2, nw / 2, from, to, h), nw, tall, rise,
                    [new Opening(0, tall * 0.42f, 3.0f, 3.0f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.34f, Depth = 0.4f, Uprights = s == 0 ? 3 : 1, Levels = s == 0 ? 3 : 2 }], skin, coat);
        }
        Ship(zn0, zn1, zx, 6);
        IberianSaddle(m, tiles, 1.8f);
        using (m.At(0, 0, zx, QuarterTurn))
        {
            Ship(-arm, arm, 0, 4);
            // A little lower than the nave's, so that they do not share a surface.
            IberianSaddle(m, tiles with { Back = -arm, Front = arm, WallTop = high - 0.02f }, 1.8f);
        }
        float drum = nw * 0.47f, crown = high + rise * 0.55f;
        for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -drum - 0.1f, drum + 0.1f, zx - drum - 0.1f, zx + drum + 0.1f, high - 0.6f), 2 * drum + 0.2f, crown + 1.8f - high, [], wall, tint, false);
        IberianCornice(m, -drum - 0.1f, drum + 0.1f, zx - drum - 0.1f, zx + drum + 0.1f, crown + 1.2f, 0.25f, 0.3f, dressed);
        if (dome) IberianDome(m, 0, zx, drum, crown + 1.45f, 3.0f, wall, tint, brick ? KitMaterial.Plaster : KitMaterial.RoofTile, brick ? Rgb(0.42f, 0.62f, 0.66f) : clay, dressed, 1.0f, true);
        else
        {
            // A lantern tower with corner pinnacles instead.
            float lt = crown + 1.5f, lh = 5.0f, r = drum - 0.1f;
            IberianBelfry(m, 0, zx, r, lt, lh, m.Near ? 3 : 2, 0.5f, arches with { Band = 0.2f, Shaft = 0.13f, Steps = (1, 3), Plain = true }, false);
            IberianCornice(m, -r, r, zx - r, zx + r, lt + lh, 0.25f, 0.3f, dressed);
            IberianHip(m, -r, r, zx - r, zx + r, lt + lh + 0.35f, r * 0.62f, 0.35f, clay, 0.7f);
            if (!m.Far)
                foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                        m.Taper(KitMaterial.Ashlar, dressed, a * (r - 0.1f), lt + lh + 0.3f, zx + b * (r - 0.1f), 0.8f, 0.8f, 0, 0, 2.6f, false);
        }
        m.Mesh.Footprint = new(hw + 0.85f, 41.8f);
        return m.Mesh;
    }

    /// <summary>
    /// A Romanesque cathedral that doubles as a stronghold, after Zamora, Toro and Avila: thick golden
    /// walls with slits for windows, one mighty tower, rounded apses with battlements, and over the
    /// crossing a dome covered in stone scales between four small turrets.
    /// </summary>
    private static KitMesh IberianFortress(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian cathedral", seed, lod);
        uint gold = IberianGold(rng), dressed = Mix(gold, White, 0.5f), clay = IberianClay(rng), oak = Oak(rng);
        const KitMaterial wall = KitMaterial.Ashlar;
        float side = Chance(rng, 0.5f) ? 1 : -1, nw = Draw(rng, 9.4f, 10.6f), aw = Draw(rng, 5.2f, 5.8f), high = Draw(rng, 16, 18.5f), low = high * 0.58f, shaft = Draw(rng, 27, 34), half = Draw(rng, 4.9f, 5.5f);
        float ha = nw / 2 + aw, arm = Math.Min(16.0f, ha + 4.6f), zf = 39.5f, zx = -15.5f, cross = nw + 0.6f, zn = zx + cross / 2, ze = zx - cross / 2 - 7, rise = nw / 2 * 0.5f, run = zf - zn;
        bool armoured = Chance(rng, 0.6f);
        const int bays = 7;
        var arches = new IberianOrder(IberianHead.Round, wall, gold, dressed, Mix(gold, dressed, 0.3f)) { Ring = wall, Band = 0.34f, Shaft = 0.16f, Steps = (1, 4) };

        // ---- Aisles and nave.
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -ha, ha, zn, zf), g = Facade.Around(s, -nw / 2, nw / 2, zn, zf, low);
            m.Wall(f, run, low, Row(bays, run, IberianSlit(0, low * 0.42f, 0.95f, low * 0.36f, dressed)), wall, gold);
            m.Wall(g, run, high - low, Row(bays, run, IberianSlit(0, (high - low) * 0.42f, 1.2f, (high - low) * 0.40f, dressed)), wall, gold);
            for (int i = 0; i <= bays; i++) Buttress(m, f, Math.Clamp(run * (i / (float)bays - 0.5f), -run / 2 + 0.6f, run / 2 - 0.6f), low - 0.3f, 1.1f, 0.85f, wall, gold, dressed);
            // They stop behind the west front.
            IberianLean(m, g, s == 1 ? 0.4f - run / 2 : -run / 2, s == 1 ? run / 2 : run / 2 - 0.4f, 2.4f, -0.25f, aw + 0.45f, clay, 1.1f);
            if (m.Far) continue;
            // Corbels under the eaves, a face on every one of them.
            m.Slab(g, wall, dressed, -run / 2, run / 2, high - low - 0.35f, high - low - 0.02f, 0.28f);
            Corbels(m, new Facade(g.Origin - Vector3.UnitY * low, g.Right), -run / 2, run / 2, high - 0.35f, 0.24f, dressed, 1.1f);
        }
        var tiles = new RoofPlan(nw, zn - 0.4f, zf - 0.9f, high, rise) { Tint = clay, Eave = 0.45f, VergeFront = 0, VergeBack = 0.05f, Along = 1, Up = 1, GableMaterial = wall, GableTint = gold, EdgeTint = oak, Thick = 0.13f };
        IberianSaddle(m, tiles, 0.95f);

        // ---- The west front: a gable with a rose, a porch of arches within arches.
        var west = new Facade(new(0, 0, zf), Vector3.UnitX);
        const float door = 2.4f, spring = 3.0f, step = 0.42f;
        var rose = new Opening(0, high * 0.62f, 3.6f, 3.6f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.42f, Depth = 0.55f, Uprights = 3, Levels = 3, Landmark = true };
        // The middle stands up with its gable; the aisles end in half gables beside it.
        m.Wall(west, [new(-nw / 2, 0), new(nw / 2, 0), new(nw / 2, high + 0.55f), new(0, high + rise + 0.8f), new(-nw / 2, high + 0.55f)], m.Near ? [rose, IberianPorch(0, door, spring, 4, step)] : [rose], wall, gold, false);
        IberianArchivolts(m, west, 0, door, spring, 4, step, wall, gold, dressed, Mix(gold, dressed, 0.2f), Rgb(0.7f, 0.5f, 0.36f));
        Vector3 back = new(0, 0, -0.8f);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            var f = new Facade(new(s * (nw / 2 + aw / 2), 0, zf), Vector3.UnitX);
            // Drawn for the right side, and turned round for the left one.
            void Face(KitMaterial material, uint tint, params Vector3[] c) { if (s < 0) Array.Reverse(c); m.Poly(material, tint, c); }
            Vector2[] shape = [new(-aw / 2, 0), new(aw / 2, 0), new(aw / 2, s > 0 ? low + 0.4f : low + 3.2f), new(-aw / 2, s > 0 ? low + 3.2f : low + 0.4f)];
            m.Wall(f, shape, [IberianSlit(0, low * 0.45f, 0.9f, low * 0.3f, dressed)], wall, gold, false);
            // Their backs and tops, since they stand clear of the roof.
            Vector3 up = f.At(-s * aw / 2, low + 3.2f), down = f.At(s * aw / 2, low + 0.4f), foot = f.At(s * aw / 2, low);
            Face(KitMaterial.Ashlar, dressed, up, down, down + back, up + back);
            Face(wall, gold, f.At(s * aw / 2, low * 0.8f, -0.8f), f.At(-s * aw / 2, low * 0.8f, -0.8f), up + back, down + back);
            Face(wall, gold, foot, foot + back, down + back, down);
            Vector3 eave = west.At(s * nw / 2, high + 0.55f), peak1 = west.At(0, high + rise + 0.8f), base1 = west.At(s * nw / 2, high);
            Face(KitMaterial.Ashlar, dressed, eave, eave + back, peak1 + back, peak1);
            Face(wall, gold, base1, base1 + back, eave + back, eave);
            Buttress(m, west, s * (nw / 2 - 0.1f), high * 0.72f, 1.2f, 0.85f, wall, gold, dressed);
        }
        m.Poly(wall, gold, [west.At(nw / 2, high - 1, -0.8f), west.At(-nw / 2, high - 1, -0.8f), west.At(-nw / 2, high + 0.55f, -0.8f), west.At(0, high + rise + 0.8f, -0.8f), west.At(nw / 2, high + 0.55f, -0.8f)]);

        // ---- Transepts.
        using (m.At(0, 0, zx, QuarterTurn))
        {
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -cross / 2, cross / 2, -arm, arm);
                m.Wall(f, 2 * arm, high, [IberianSlit(-arm + 3, high * 0.45f, 1.2f, 3.2f, dressed), IberianSlit(arm - 3, high * 0.45f, 1.2f, 3.2f, dressed)], wall, gold);
                if (!m.Far) m.Slab(f, wall, dressed, -arm, arm, high - 0.33f, high - 0.04f, 0.28f);
            }
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -cross / 2, cross / 2, -arm, arm);
                bool south = s == (side > 0 ? 2 : 0);
                // The bishop's door is on the side away from the tower.
                var own = new IberianPortal(0, 0, 1.9f, 3.6f, Fill.Door, arches with { Head = IberianHead.Lobed, Band = 0.6f, Lobes = 5 }) { Margin = 0.4f, FieldTint = dressed, Field = wall, Frame = dressed };
                List<Opening> cut = [rose with { Y = high * 0.55f, W = 2.8f, H = 2.8f, Landmark = false }];
                if (south && m.Near) cut.Add(own.Hole);
                m.Gable(f, cross, high, rise, cut, wall, gold);
                if (south) IberianGate(m, f, own);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) Buttress(m, f, k * (cross / 2 - 0.7f), high * 0.8f, 1.3f, 0.9f, wall, gold, dressed);
            }
            IberianSaddle(m, tiles with { Span = cross, Back = -arm, Front = arm, WallTop = high - 0.02f, VergeFront = 0.2f, VergeBack = 0.2f }, 0.95f);
        }

        // ---- The choir and its three apses, like bastions.
        float zs = zx - cross / 2;
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
            m.Wall(Facade.Around(s, -nw / 2, nw / 2, ze, zs), zs - ze, high, [IberianSlit(0, high * 0.6f, 1.1f, 2.6f, dressed)], wall, gold);
        m.Gable(Facade.Around(2, -nw / 2, nw / 2, ze, zs), nw, high, rise, [], wall, gold);
        IberianSaddle(m, tiles with { Back = ze, Front = zs + 0.4f, VergeBack = 0.1f }, 0.95f);
        void Apse(float x, float z, float r, float top, int slits, bool crown)
        {
            int sides = m.Pick(20, 14, 8);
            m.Lathe(wall, gold, x, z, sides, m.Far ? [new(r, 0), new(r, top)] : [new(r + 0.35f, 0), new(r, 1.4f), new(r, top)]);
            if (!m.Far)
            {
                m.Lathe(KitMaterial.Ashlar, dressed, x, z, sides, [new(r, top * 0.42f), new(r + 0.12f, top * 0.42f + 0.04f), new(r + 0.12f, top * 0.42f + 0.24f), new(r, top * 0.42f + 0.28f)]);
                m.Lathe(KitMaterial.Ashlar, dressed, x, z, sides, [new(r, top - 0.45f), new(r + 0.28f, top - 0.2f), new(r + 0.28f, top)]);
            }
            for (int i = 0; i < slits; i++)
            {
                float a = MathF.PI + (slits == 1 ? 0 : (i / (slits - 1f) - 0.5f) * 2.0f);
                IberianPatch(m, new(x, 0, z), a, r, top * 0.5f, top * 0.78f, 0.3f, sides, dressed);
            }
            if (crown) IberianRoundCrown(m, x, z, m.Far ? r : r + 0.28f, top, 0.5f, (int)(r * 3.6f), wall, gold, dressed, 0.9f, 1.1f);
            else m.Lathe(KitMaterial.RoofTile, clay, x, z, sides, [new(r * 0.9f, top - 0.05f), new(r + 0.45f, top - 0.05f), new(r + 0.45f, top + 0.08f), new(0.05f, top + r * 0.5f)]);
        }
        Apse(0, ze, nw / 2 - 0.35f, armoured ? high * 0.86f : high * 0.8f, 3, armoured);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) Apse(s * (nw / 2 + 3.0f), zs - 0.2f, 2.7f, low, 1, false);

        // ---- The scaled dome over the crossing.
        float r0 = nw * 0.46f, seat = high + rise * 0.5f + 1.2f;
        const float drum = 4.2f;
        for (int s = 0; s < 4; s++) m.Wall(Facade.Around(s, -r0 - 0.2f, r0 + 0.2f, zx - r0 - 0.2f, zx + r0 + 0.2f, high - 0.6f), 2 * r0 + 0.4f, seat - high + 0.3f, [], wall, gold, false);
        IberianCornice(m, -r0 - 0.2f, r0 + 0.2f, zx - r0 - 0.2f, zx + r0 + 0.2f, seat - 0.3f, 0.2f, 0.3f, dressed);
        uint scale = Rgb(1, 0.94f, 0.82f);
        int round = m.Pick(16, 12, 8), steps = m.Pick(7, 4, 3);
        m.Lathe(wall, gold, 0, zx, round, [new(r0, seat), new(r0, seat + drum)]);
        if (!m.Far) m.Lathe(KitMaterial.Ashlar, dressed, 0, zx, round, [new(r0, seat + drum - 0.3f), new(r0 + 0.22f, seat + drum - 0.1f), new(r0 + 0.22f, seat + drum + 0.08f), new(r0 * 0.97f, seat + drum + 0.1f)]);
        var cap = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            // Pointed and swelling, a gourd rather than a half ball.
            float a = QuarterTurn * i / steps;
            cap[i] = new(i == steps ? 0.02f : r0 * (m.Far ? 1 : 0.98f) * MathF.Cos(a) * (1 + 0.10f * MathF.Sin(2 * a)), seat + drum + (m.Far ? 0 : 0.06f) + r0 * 1.22f * MathF.Sin(a));
        }
        m.Lathe(KitMaterial.Slate, scale, 0, zx, round, cap);
        if (m.Near)
            for (int k = 0; k < 16; k++)
            {
                // Ribs that make a melon of it.
                float t = MathF.Tau * k / 16;
                Vector3 way = new(MathF.Sin(t), 0, MathF.Cos(t));
                for (int i = 0; i + 2 < steps; i++) m.Beam(KitMaterial.Ashlar, dressed, new Vector3(0, cap[i].Y, zx) + way * cap[i].X, new Vector3(0, cap[i + 1].Y, zx) + way * cap[i + 1].X, 0.24f, 0.2f, false, way);
            }
        for (int k = 0; k < 8; k++) IberianPatch(m, new(0, seat, zx), MathF.Tau * (k + 0.5f) / 8, r0, 0.65f, drum - 0.95f, 0.34f, round, dressed, k % 2 == 0);
        // Four turrets where the square turns into the round, each with a scaled cap of its own.
        foreach (int a in (ReadOnlySpan<int>)[-1, 1])
            foreach (int b in (ReadOnlySpan<int>)[-1, 1])
            {
                float q = r0 * 0.27f, x = a * (r0 - 0.1f) * 0.93f, z = zx + b * (r0 - 0.1f) * 0.93f, top = seat + drum * 0.86f;
                int sides = m.Pick(8, 6, 4);
                m.Lathe(wall, dressed, x, z, sides, m.Far ? [new(q * 1.12f, seat - 0.1f), new(q * 1.12f, top + 0.2f)] : [new(q, seat - 0.1f), new(q, top), new(q * 1.12f, top + 0.05f), new(q * 1.12f, top + 0.2f)]);
                m.Lathe(KitMaterial.Slate, scale, x, z, sides, m.Far ? [new(q * 1.12f, top + 0.2f), new(0.03f, top + q * 2.4f)] : [new(q * 1.12f, top + 0.2f), new(q * 0.86f, top + q * 1.1f), new(0.03f, top + q * 2.2f)]);
            }
        float peak = seat + drum + r0 * 1.22f;
        if (m.Near) m.Lathe(KitMaterial.Ashlar, dressed, 0, zx, 6, [new(0.3f, peak - 0.15f), new(0.42f, peak + 0.25f), new(0.12f, peak + 0.6f), new(0.02f, peak + 0.8f)]);
        Cross(m, 0, peak + 0.6f, zx, 1.6f);

        // ---- The tower: more arches in each storey than in the one below.
        float tx = side * (16.2f - half), tz = zf + 1.0f - half, plain = shaft * 0.40f, each = (shaft - plain) / 3;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, tx - half, tx + half, tz - half, tz + half);
            var cut = new List<Opening> { IberianSlit(0, plain * 0.55f, 0.6f, 2.0f, dressed) };
            for (int k = 0; k < 3; k++)
                cut.AddRange(Row(k + 1, 2 * half - 1.6f, new Opening(0, plain + each * k + 0.5f, 1.55f, each - 1.2f, Head.Round, Fill.Boards) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.3f, Depth = 0.6f, Tint = Rgb(0.34f, 0.29f, 0.26f), Landmark = true }));
            m.Wall(f, 2 * half, shaft, cut, wall, gold, false);
            if (m.Far) continue;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, wall, gold, k * (half - 0.5f) - 0.5f, k * (half - 0.5f) + 0.5f, 0, shaft, s % 2 == 0 ? 0.22f : 0.2f);
        }
        if (!m.Far)
            for (int k = 0; k < 3; k++) IberianCornice(m, tx - half, tx + half, tz - half, tz + half, plain + each * k - 0.1f, 0.3f, 0.3f, dressed);
        IberianCornice(m, tx - half, tx + half, tz - half, tz + half, shaft, 0.4f, 0.4f, dressed);
        if (armoured) IberianCrown(m, tx - half - 0.2f, tx + half + 0.2f, tz - half - 0.2f, tz + half + 0.2f, shaft + 0.4f, 0.5f, wall, gold, dressed, 0.9f, 1.2f, 1.6f, true);
        IberianHip(m, tx - half + 0.7f, tx + half - 0.7f, tz - half + 0.7f, tz + half - 0.7f, shaft + (armoured ? 0.9f : 0.6f), half * 0.55f, armoured ? 0 : 0.9f, clay, 0.8f);
        Cross(m, tx, shaft + 1 + half * 0.55f, tz, 1.8f);
        foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", west.At(k * 3.6f, 2.8f, 0.4f), Vector3.UnitZ);
        m.Mesh.Footprint = new(16.4f, 40.6f);
        return m.Mesh;
    }

    /// <summary>A round-headed light in a round wall: a flat frame of dressed stone standing just proud of the curve.</summary>
    /// <param name="foot">The middle of the round at the height the others are counted from.</param>
    private static void IberianPatch(Mason m, Vector3 foot, float angle, float r, float y0, float y1, float half, int sides, uint dressed, bool middle = true)
    {
        Vector3 way = new(MathF.Sin(angle), 0, MathF.Cos(angle));
        float flat = r * MathF.Cos(MathF.PI / sides) - 0.02f, proud = r - flat + 0.07f;
        var f = new Facade(foot + way * flat, new(way.Z, 0, -way.X));
        m.Anchor("window", foot + way * (r + 0.1f) + Vector3.UnitY * ((y0 + y1) / 2), way);
        if (m.Far || (m.Middle && !middle)) return;
        m.Slab(f, KitMaterial.Ashlar, dressed, -half - 0.28f, half + 0.28f, y0 - 0.2f, y1 + 0.32f, proud, default, -0.25f);
        m.Poly(KitMaterial.Glass, White, [f.At(-half, y0, proud + 0.012f), f.At(half, y0, proud + 0.012f), f.At(half, y1 - 0.15f, proud + 0.012f), f.At(0, y1 + 0.12f, proud + 0.012f), f.At(-half, y1 - 0.15f, proud + 0.012f)]);
    }
}
