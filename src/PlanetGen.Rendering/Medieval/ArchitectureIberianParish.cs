// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Smaller houses of God: parish churches, hermitages, and the brick towers that carry their bells.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>
    /// The storeys of a brick tower in the Mudejar way, one letter each from the bottom up: a net of
    /// ribs over glazed tiles (n), blind arches (a), a twin window (w), a chequer of tiles (t) or nothing.
    /// A course stands out between each two, and flat pilasters hold the corners.
    /// </summary>
    /// <param name="edge">Width of the pilasters.</param>
    /// <param name="deep">Give the ribs of the nets sides, for a tower one walks up to.</param>
    private static void IberianLace(Mason m, float x, float z, float half, float y0, float y1, string storeys, in IberianOrder o, uint glaze, uint pale, float edge, int across, bool deep)
    {
        int n = storeys.Length;
        uint shade = Rgb(0.62f, 0.36f, 0.27f);
        float each = (y1 - y0) / n, a = half - edge - 0.1f;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - half, x + half, z - half, z + half, y0);
            var panes = new List<Opening>();
            for (int k = 0; k < n; k++) if (storeys[k] == 'w') panes.Add(IberianPane(0, each * k + each * 0.2f, Math.Min(a * 1.15f, 2.3f), Math.Min(each * 0.6f, 3.2f)));
            m.Wall(f, 2 * half, y1 - y0, m.Near ? panes : [], o.Wall, o.Tint, false);
            foreach (Opening w in panes) IberianTwin(m, f, w.X, w.Y, w.W, w.H, o, 2, deep);
            for (int k = 0; k < n; k++)
            {
                float low = each * k + 0.2f, high = each * (k + 1) - 0.42f;
                if (storeys[k] is 'n' or 't' || (m.Far && storeys[k] == 'a'))
                    m.Quad(KitMaterial.Plaster, storeys[k] switch { 't' => m.Far ? Mix(pale, glaze, 0.5f) : pale, 'a' => shade, _ => m.Near ? glaze : Mix(glaze, o.Tint, 0.4f) }, f.At(-a, low, 0.009f), f.At(a, low, 0.009f), f.At(a, high, 0.009f), f.At(-a, high, 0.009f));
                if (m.Far) continue;
                if (storeys[k] == 'n') IberianNet(m, f, -a, a, low, high, across, a * 0.055f + 0.03f, o.Wall, Times(o.Tint, 1.0f), !deep || !m.Near);
                if (storeys[k] == 'a') IberianArcadeBlind(m, f, -a, a, low, high, across + 1, shade, pale);
                if (storeys[k] == 't')
                {
                    // Lozenges of glazed tile set in white, point to point.
                    int wide = across * 2 - (deep ? 1 : 2);
                    float r = a / wide;
                    int up = Math.Max(1, (int)((high - low) / (r * 3.4f)));
                    float tall = (high - low) / up / 2;
                    for (int i = 0; i < wide * up; i++)
                    {
                        float at = -a + r * (2 * (i % wide) + 1), c = low + tall * (2 * (i / wide) + 1);
                        m.Quad(KitMaterial.Plaster, (i % wide + i / wide) % 2 == 0 ? glaze : shade, f.At(at, c - tall * 0.92f, 0.016f), f.At(at + r * 0.92f, c, 0.016f), f.At(at, c + tall * 0.92f, 0.016f), f.At(at - r * 0.92f, c, 0.016f));
                    }
                }
            }
            if (m.Far) continue;
            // Those of the front and back go round the corner, where they meet the others.
            float reach = s % 2 == 0 ? half + 0.10f : half, proud = s % 2 == 0 ? 0.14f : 0.12f;
            m.Slab(f, o.Wall, Times(o.Tint, 0.97f), -reach, -half + edge, 0, y1 - y0, proud);
            m.Slab(f, o.Wall, Times(o.Tint, 0.97f), half - edge, reach, 0, y1 - y0, proud);
        }
        if (m.Far) return;
        for (int k = 0; k + 1 < n; k++) IberianCornice(m, x - half, x + half, z - half, z + half, y0 + each * (k + 1) - 0.3f, 0.2f, 0.2f, dressedOf(o), o.Wall);
        static uint dressedOf(in IberianOrder o) => Mix(o.Tint, White, 0.35f);
    }

    /// <summary>
    /// A gable that carries bells (espadana): a wall above the roof with an arch for each of them, and a
    /// smaller one on top where there are three.
    /// </summary>
    /// <param name="f">The front it stands on.</param>
    /// <param name="foot">Where the wall leaves what is under it, and <paramref name="y"/> the sill of the arches.</param>
    /// <returns>Where the point of it is.</returns>
    private static float IberianBellGable(Mason m, in Facade f, float x, float foot, float y, float half, int bells, KitMaterial wall, uint tint, uint dressed, uint clay)
    {
        const float thick = 0.62f, cheek = 0.42f, proud = 0.06f;
        int row = Math.Min(bells, 2);
        float w = 2 * (half - cheek) / row, h = w * 0.95f + 0.75f, top = y + h;
        Facade face = f;
        var o = new IberianOrder(IberianHead.Round, wall, tint, dressed, dressed) { Ring = KitMaterial.Ashlar, Band = 0.13f, Shaft = 0, Steps = (1, 4) };
        void Block(float a, float b, float low, float high)
        {
            var g = new Facade(face.At(0, 0, proud), face.Right);
            m.Quad(wall, tint, g.At(a, low), g.At(b, low), g.At(b, high), g.At(a, high));
            m.Quad(wall, tint, g.At(b, low, -thick), g.At(a, low, -thick), g.At(a, high, -thick), g.At(b, high, -thick));
            m.Quad(wall, tint, g.At(b, low), g.At(b, low, -thick), g.At(b, high, -thick), g.At(b, high));
            m.Quad(wall, tint, g.At(a, low, -thick), g.At(a, low), g.At(a, high), g.At(a, high, -thick));
        }
        void Arches(float cx, float r, float low, float high, int bays)
        {
            var g = new Facade(face.At(0, 0, proud), face.Right);
            float side = r - (bays == 1 ? r * 0.42f : cheek);
            if (m.Far)
            {
                Block(cx - r, cx + r, low, high);
                foreach (Facade w in (ReadOnlySpan<Facade>)[g, new(g.At(2 * cx, 0, -thick), -g.Right)])
                    m.Quad(KitMaterial.Plaster, IberianDark, w.At(cx - side * 0.8f, low + 0.1f, 0.03f), w.At(cx + side * 0.8f, low + 0.1f, 0.03f), w.At(cx + side * 0.8f, high - 0.5f, 0.03f), w.At(cx - side * 0.8f, high - 0.5f, 0.03f));
                return;
            }
            IberianArcade(m, g, cx - r + r - side, cx + side, low, low + (high - low) * 0.48f, high, bays, thick, o, r - side, r - side, true);
            m.Quad(wall, tint, g.At(cx + r, low), g.At(cx + r, low, -thick), g.At(cx + r, high, -thick), g.At(cx + r, high));
            m.Quad(wall, tint, g.At(cx - r, low, -thick), g.At(cx - r, low), g.At(cx - r, high), g.At(cx - r, high, -thick));
            uint bronze = Rgb(0.80f, 0.66f, 0.38f);
            for (int i = 0; i < bays && !m.Far; i++)
            {
                float bay = 2 * side / bays, q = bay * 0.25f, lip = low + (high - low) * 0.22f;
                Vector3 at = g.At(cx - side + bay * (i + 0.5f), 0, -thick / 2);
                m.Lathe(KitMaterial.Plaster, Times(bronze, 0.75f), at.X, at.Z, m.Pick(8, 5, 4), [new(0.02f, lip + 0.05f), new(q * 0.8f, lip + 0.03f), new(q, lip), new(q * 0.62f, lip + q * 0.9f), new(q * 0.5f, lip + q * 1.5f), new(0.02f, lip + q * 1.8f)]);
                if (m.Near) m.Beam(KitMaterial.Timber, White, g.At(cx - side + bay * i + 0.05f, lip + q * 1.75f, -thick / 2), g.At(cx - side + bay * (i + 1) - 0.05f, lip + q * 1.75f, -thick / 2), 0.12f, 0.12f);
            }
        }
        Block(x - half, x + half, foot, y);
        Arches(x, half, y, top, row);
        if (!m.Far) m.Quad(KitMaterial.Ashlar, dressed, f.At(x - half, y, proud), f.At(x + half, y, proud), f.At(x + half, y, proud - thick), f.At(x - half, y, proud - thick));
        void Ledge(float a, float b, float at) => m.Beam(KitMaterial.Ashlar, dressed, face.At(a - 0.14f, at + 0.1f, proud - thick / 2), face.At(b + 0.14f, at + 0.1f, proud - thick / 2), thick + 0.28f, 0.2f);
        float peak = top, r1 = half;
        if (bells > 2)
        {
            if (!m.Far) Ledge(x - half, x + half, top);
            else m.Quad(KitMaterial.Ashlar, dressed, f.At(x - half, top, proud), f.At(x + half, top, proud), f.At(x + half, top, proud - thick), f.At(x - half, top, proud - thick));
            r1 = half * 0.52f;
            float base1 = m.Far ? top : top + 0.2f;
            Arches(x, r1, base1, base1 + h * 0.86f, 1);
            peak = base1 + h * 0.86f;
        }
        if (!m.Far) { Ledge(x - r1, x + r1, peak); peak += 0.2f; }
        // The small tiled gable over it all.
        float rise = r1 * 0.62f;
        Vector3 l = f.At(x - r1, peak, proud), r2 = f.At(x + r1, peak, proud), t = f.At(x, peak + rise, proud), back = -f.Out * thick;
        m.Poly(wall, tint, [l, r2, t]);
        m.Poly(wall, tint, [r2 + back, l + back, t + back]);
        m.Quad(KitMaterial.RoofTile, clay, r2, r2 + back, t + back, t, t - r2);
        m.Quad(KitMaterial.RoofTile, clay, l + back, l, t, t + back, t - l);
        return peak + rise;
    }

    // ---- Parish church ----------------------------------------------------------------------------

    /// <summary>
    /// A parish church: of brick, with a tower built by Moorish masons; of golden stone, with an arcaded
    /// porch along its side where the parish meets; or white, with its bells in a gable over the door.
    /// </summary>
    private static KitMesh IberianChurch(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian church", seed, lod);
        int turn = (seed & 0x7fffffff) % 6, plan = "010212"[turn] - '0';
        bool banded = turn == 2;
        uint gold = IberianGold(rng), pale = Mix(gold, White, 0.5f), clay = IberianClay(rng), oak = Oak(rng), lime = IberianLime(rng), red = Rgb(0.78f, 0.38f, 0.28f);
        uint glaze = Choose(rng, [Rgb(0.26f, 0.50f, 0.40f), Rgb(0.30f, 0.46f, 0.60f), Rgb(0.36f, 0.56f, 0.44f)]), ochre = Choose(rng, [Rgb(1, 0.76f, 0.40f), Rgb(1, 0.88f, 0.66f), Rgb(0.90f, 0.52f, 0.36f)]);
        float side = Chance(rng, 0.5f) ? 1 : -1, h = Draw(rng, 7.4f, 8.8f), shaft = Draw(rng, 15, 18.5f);
        KitMaterial wall = plan == 0 ? banded ? KitMaterial.Rubble : KitMaterial.Brick : plan == 1 ? KitMaterial.Ashlar : KitMaterial.Plaster;
        uint tint = plan == 0 ? banded ? Mix(gold, White, 0.3f) : Rgb(1, 0.92f, 0.82f) : plan == 1 ? gold : lime, dressed = plan == 0 ? Rgb(1, 0.93f, 0.78f) : plan == 1 ? pale : ochre;
        uint brick = Rgb(1, 0.92f, 0.82f);
        var skin = new IberianSkin(wall, tint, plan == 2 ? ochre : 0, plan == 0 ? KitMaterial.Brick : KitMaterial.Ashlar, plan == 0 ? brick : dressed, banded);
        var arches = new IberianOrder(plan == 0 ? IberianHead.Horseshoe : IberianHead.Round, plan == 0 ? KitMaterial.Brick : wall, plan == 0 ? brick : tint, Rgb(1, 0.95f, 0.84f), plan == 0 ? red : pale)
        {
            Ring = plan == 0 ? KitMaterial.Plaster : KitMaterial.Ashlar, Marble = pale, Band = 0.24f, Shaft = 0.11f, Steps = (1, 4)
        };

        // The nave stands against one side of the plot, and leaves the other to a tower and an aisle or a porch.
        float nh = plan == 2 ? Draw(rng, 4.0f, 4.4f) : 3.7f, nx = plan == 2 ? -side * 0.9f : -side * 1.8f, rise = nh * 0.50f;
        const float zf = 13.1f, zb = -9.9f;
        float x0 = nx - nh, x1 = nx + nh, wx = nx + side * nh, ox = side * 5.55f;
        int party = side > 0 ? 1 : 3;
        float[] bands = [3.6f, h - 1.9f];

        var portal = new IberianPortal(0, 0, 1.9f, 3.4f, Fill.Door, arches with { Band = plan == 2 ? 0.4f : 0.46f, Steps = (1, 5) })
        {
            Depth = 0.5f, Margin = 0.3f, Alfiz = plan == 0 ? 0.18f : 0, Frame = plan == 0 ? pale : dressed, Field = plan == 2 ? KitMaterial.Ashlar : KitMaterial.Plaster, FieldTint = plan == 2 ? ochre : Rgb(0.92f, 0.64f, 0.42f), Leaf = Rgb(0.72f, 0.52f, 0.36f)
        };
        const float door = 1.7f, spring = 2.1f, step = 0.34f;
        Opening slit = IberianSlit(0, h * 0.46f, 0.8f, h * 0.27f, dressed) with { FrameMaterial = skin.Dress, FrameTint = plan == 0 ? brick : dressed };
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x0, x1, zb, zf);
            float wide = s % 2 == 0 ? 2 * nh : zf - zb;
            var cut = new List<Opening>();
            if (s == 0)
            {
                cut.Add(new Opening(0, h * 0.78f, 1.7f, 1.7f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.3f, Depth = 0.4f, Uprights = 2, Levels = 2 });
                if (m.Near) cut.Add(plan == 1 ? IberianPorch(0, door, spring, 3, step) : portal.Hole);
            }
            // Over the roof beside it there is only room for small ones.
            else if (s == party) cut.AddRange(Row(5, wide, slit with { Y = h - 1.75f, H = 1.0f, Levels = 1, W = 0.6f, Frame = 0.16f }).Where(o => plan == 2 || MathF.Abs(f.At(o.X, 0).Z - (plan == 0 ? 11.5f : -7.6f)) > 2.6f));
            else if (s != 2) cut.AddRange(Row(5, wide, slit));
            if (s % 2 == 0 && !m.Far) m.Gable(f, wide, h, rise, cut, wall, tint);
            else m.Wall(f, wide, h, cut, wall, tint, s % 2 == 1);
            if (s == 0 && plan == 1) IberianArchivolts(m, f, 0, door, spring, 3, step, wall, tint, dressed, Mix(gold, dressed, 0.2f), Rgb(0.7f, 0.5f, 0.36f));
            else if (s == 0) IberianGate(m, f, portal);
            if (s == party || m.Far) continue;
            if (plan != 1) IberianSkirting(m, f, wide / 2, 0.9f, skin, s == 2 ? default : bands, 0, s == 0 ? portal.Half : 0);
            if (s == 2) continue;
            if (plan == 0)
            {
                // Under the eaves a row of blind arches, and flat pilasters from the ground up to it.
                IberianArcadeBlind(m, f, -wide / 2 + 0.7f, wide / 2 - 0.7f, h - 1.45f, h - 0.4f, s == 0 ? m.Near ? 8 : 5 : m.Near ? 20 : 6, Rgb(0.62f, 0.36f, 0.27f), brick);
                if (s != 0 && m.Near) for (int i = 1; i < 5; i++) m.Slab(f, KitMaterial.Brick, brick, wide * (i / 5f - 0.5f) - 0.32f, wide * (i / 5f - 0.5f) + 0.32f, 0, h - 1.55f, 0.13f);
            }
            else if (s != 0) for (int i = 0; i <= 5; i++) Buttress(m, f, Math.Clamp(wide * (i / 5f - 0.5f), -wide / 2 + 0.5f, wide / 2 - 0.5f), plan == 1 ? h - 0.5f : h * 0.62f, 0.85f, 0.5f, wall, tint, dressed);
            if (plan == 1 && s != 0)
            {
                m.Slab(f, wall, dressed, -wide / 2, wide / 2, h - 0.3f, h - 0.03f, 0.22f);
                Corbels(m, f, -wide / 2, wide / 2, h - 0.3f, 0.2f, dressed, 1.7f);
            }
        }
        using (m.At(nx, 0, 0))
            IberianSaddle(m, new RoofPlan(2 * nh, zb, zf, h, rise) { Tint = clay, Eave = 0.36f, VergeFront = plan == 2 ? 0.02f : 0.14f, VergeBack = 0.14f, Along = 1, Up = 1, GableMaterial = wall, GableTint = tint, EdgeTint = clay }, 0.62f);

        // ---- The apse.
        {
            float r = nh * 0.80f, top = h * 0.80f, cz = zb + 0.02f;
            int sides = plan == 0 ? 12 : m.Pick(15, 12, 8);
            KitMaterial apse = plan == 0 ? KitMaterial.Brick : wall;
            uint coat = plan == 0 ? brick : tint;
            m.Lathe(apse, coat, nx, cz, sides, !m.Near || plan == 2 ? [new(r, 0), new(r, top)] : [new(r + 0.18f, 0), new(r + 0.18f, 0.7f), new(r, 0.9f), new(r, top)], plan != 0, 0.5f);
            if (plan == 0)
                for (int k = 4; k <= 8 && !m.Far; k++)
                {
                    // Tiers of blind arches climb round it, as on the apses of Toledo.
                    float a = MathF.Tau * k / 12, flat = r * MathF.Cos(MathF.PI / 12), w = r * MathF.Sin(MathF.PI / 12);
                    Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                    var f = new Facade(new Vector3(nx, 0, cz) + way * flat, new(way.Z, 0, -way.X));
                    for (int j = 0; j < m.Pick(2, 1, 0); j++) IberianArcadeBlind(m, f, -w + 0.1f, w - 0.1f, 1.3f + j * (top - 1.8f) / 2, 1.1f + (j + (m.Near ? 1 : 2)) * (top - 1.8f) / 2, 1, j == 0 ? Rgb(0.62f, 0.36f, 0.27f) : glaze, brick);
                }
            else
            {
                for (int k = -1; k <= 1; k++) IberianPatch(m, new(nx, 0, cz), MathF.PI + k * MathF.Tau / 8, r, top * 0.42f, top * 0.74f, 0.24f, sides, dressed);
                if (plan == 1 && m.Near) m.Lathe(KitMaterial.Ashlar, dressed, nx, cz, sides, [new(r, top * 0.34f), new(r + 0.1f, top * 0.34f + 0.05f), new(r + 0.1f, top * 0.34f + 0.2f), new(r, top * 0.34f + 0.25f)], true, 0.5f);
            }
            m.Lathe(KitMaterial.RoofTile, clay, nx, cz, sides, m.Far ? [new(r, top), new(0.03f, top + r * 0.46f)] : m.Middle ? [new(r * 0.9f, top - 0.04f), new(r + 0.3f, top), new(0.03f, top + r * 0.5f)] : [new(r * 0.9f, top - 0.06f), new(r + 0.3f, top - 0.06f), new(r + 0.3f, top + 0.08f), new(0.03f, top + r * 0.5f)], false, 0.5f);
        }

        // ---- What stands on the other side.
        float b0 = Math.Min(wx, ox), b1 = Math.Max(wx, ox), wing = b1 - b0;
        const float half = 1.82f;
        float tx = side * (5.62f - half), tz = plan == 0 ? 13.3f - half : -7.6f;
        // Outer wall or arcade, two ends whose tops follow the roof, and the roof.
        void Low(float za, float zc, float eave, float high, bool open)
        {
            Facade f = Facade.Around(party, b0, b1, za, zc), on = Facade.Around(party, x0, x1, za, zc);
            float wide = zc - za;
            if (open)
            {
                const float rail = 0.75f, thick = 0.42f, cheek = 0.5f;
                int bays = (int)MathF.Round(wide / (m.Near ? 1.95f : 4.2f));
                IberianArcade(m, f, -wide / 2 + cheek, wide / 2 - cheek, rail, rail + 1.35f, eave, bays, thick, arches with { Steps = (1, 3) }, cheek, cheek - thick);
                m.Quad(wall, tint, f.At(-wide / 2, 0), f.At(wide / 2, 0), f.At(wide / 2, rail), f.At(-wide / 2, rail));
                if (!m.Far)
                {
                    m.Quad(wall, Times(tint, 0.9f), f.At(wide / 2, 0, -thick), f.At(-wide / 2, 0, -thick), f.At(-wide / 2, rail, -thick), f.At(wide / 2, rail, -thick));
                    m.Beam(KitMaterial.Ashlar, dressed, f.At(-wide / 2 + 0.01f, rail - 0.045f, 0.015f - thick / 2), f.At(wide / 2 - 0.01f, rail - 0.045f, 0.015f - thick / 2), thick + 0.13f, 0.15f);
                    m.Quad(KitMaterial.Cobble, pale, new(b0, 0.05f, zc), new(b1, 0.05f, zc), new(b1, 0.05f, za), new(b0, 0.05f, za));
                }
            }
            else
            {
                m.Wall(f, wide, eave, Row(3, wide, slit with { Y = 1.7f, H = 1.3f, W = 0.6f, Frame = 0.16f, Levels = 1 }), wall, tint);
                if (plan != 1) IberianSkirting(m, f, wide / 2 - 0.008f, 0.9f, skin, default, 0, 0, true);
            }
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                // The tower closes the other end of a porch.
                if (open && s == 2) continue;
                Facade e = Facade.Around(s, b0, b1, za, zc);
                float inner = s == 0 ? -side : side, a = wing / 2;
                Vector2[] shape = [new(-a, 0), new(a, 0), new(a, inner > 0 ? high : eave), new(-a, inner < 0 ? high : eave)];
                if (!open) { m.Wall(e, shape, [], wall, tint, false); continue; }
                // One walks in at the end that looks at the square.
                IberianArcade(m, e, -a + 0.55f, a - 0.55f, 0, 1.75f, eave, 1, 0.42f, arches with { Shaft = 0, Steps = (1, 4) }, 0.55f, 0.55f - 0.42f);
                m.Poly(wall, tint, [e.At(-a, eave), e.At(a, eave), e.At(inner * a, high)]);
                if (!m.Far) m.Poly(wall, Times(tint, 0.9f), [e.At(a, eave, -0.42f), e.At(-a, eave, -0.42f), e.At(inner * a, high, -0.42f)]);
            }
            IberianLean(m, on, -wide / 2 - (open ? 0.1f : 0), wide / 2, high, eave - 0.13f, wing + 0.36f, clay, 0.66f);
        }
        if (plan == 0) Low(zb + 0.4f, tz - half, 3.9f, 5.6f, false);
        else if (plan == 1) Low(tz + half, zf - 0.6f, 3.35f, 4.9f, true);
        else Low(zb + 2.5f, 3.5f, 3.4f, 4.6f, false);

        if (plan != 2)
        {
            var o = arches with { Band = 0.16f, Steps = (1, 2) };
            float bells = 3.4f, foot = plan == 0 ? 5.2f : h;
            uint under = plan == 0 ? banded ? tint : brick : tint;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, tx - half, tx + half, tz - half, tz + half);
                List<Opening> cut = [];
                if (plan == 0 && s % 2 == 0) cut.Add(Loop(0, 2.6f));
                m.Wall(f, 2 * half, foot, cut, plan == 0 && !banded ? KitMaterial.Brick : wall, under, false);
                if (banded) IberianSkirting(m, f, half, 0, skin, [1.9f, 3.2f, 4.5f]);
            }
            if (plan == 0)
            {
                if (!m.Far) IberianCornice(m, tx - half, tx + half, tz - half, tz + half, foot - 0.12f, 0.22f, 0.22f, Mix(brick, White, 0.35f), KitMaterial.Brick);
                IberianLace(m, tx, tz, half, foot, shaft, new[] { "awn", "nwa", "wan" }[rng.NextInt(3)], o, glaze, Rgb(1, 0.96f, 0.86f), 0.34f, 3, false);
            }
            else
                for (int s = 0; s < 4; s++)
                {
                    // Romanesque towers open up as they rise.
                    Facade f = Facade.Around(s, tx - half, tx + half, tz - half, tz + half, foot);
                    Opening light = IberianPane(0, (shaft - foot) * 0.42f, 1.5f, 2.1f);
                    m.Wall(f, 2 * half, shaft - foot, m.Near ? [light] : [], wall, tint, false);
                    IberianTwin(m, f, light.X, light.Y, light.W, light.H, o, 2, false);
                }
            if (plan == 1 && m.Near) IberianCornice(m, tx - half, tx + half, tz - half, tz + half, foot + (shaft - foot) * 0.36f, 0.1f, 0.22f, dressed);
            uint course = plan == 0 ? Mix(brick, White, 0.35f) : dressed;
            KitMaterial of = plan == 0 ? KitMaterial.Brick : KitMaterial.Ashlar;
            IberianCornice(m, tx - half, tx + half, tz - half, tz + half, shaft, 0.2f, 0.25f, course, of);
            IberianBelfry(m, tx, tz, half - 0.06f, shaft + 0.25f, bells, m.Near ? 2 : 1, 0.36f, o);
            IberianCornice(m, tx - half, tx + half, tz - half, tz + half, shaft + bells + 0.25f, 0.16f, 0.22f, course, of);
            float eaves = shaft + bells + 0.47f;
            IberianHip(m, tx - half, tx + half, tz - half, tz + half, eaves, half * (plan == 0 ? 0.62f : 0.9f), 0.32f, clay, 0.5f);
            Cross(m, tx, eaves + half * (plan == 0 ? 0.62f : 0.9f), tz, 1.3f);
        }
        else
        {
            Facade f = Facade.Around(0, x0, x1, zb, zf);
            float peak = IberianBellGable(m, f, 0, h + 0.2f, h + rise + 0.35f, 1.75f, Chance(rng, 0.6f) ? 3 : 2, wall, tint, dressed, clay);
            Cross(m, nx, peak, zf - 0.3f, 1.2f);
            if (!m.Far)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Flat pilasters with a pinnacle on each corner of the front.
                    m.Slab(f, KitMaterial.Plaster, ochre, k * (nh - 0.3f) - 0.3f, k * (nh - 0.3f) + 0.3f, 0, h, 0.1f);
                    m.Block(KitMaterial.Ashlar, dressed, nx + k * (nh - 0.12f), h - 0.1f, zf - 0.26f, 0.66f, 0.85f, 0.66f);
                    m.Taper(KitMaterial.Ashlar, dressed, nx + k * (nh - 0.12f), h + 0.75f, zf - 0.26f, 0.66f, 0.66f, 0, 0, 1.3f, false);
                }
        }
        m.Mesh.Footprint = new(6, 14);
        return m.Mesh;
    }

    // ---- Hermitage --------------------------------------------------------------------------------

    /// <summary>
    /// A hermitage outside the town: a square cell under a dome, a short nave before it, an arched porch
    /// for pilgrims caught by the noon, and one bell.
    /// </summary>
    private static KitMesh IberianChapel(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian chapel", seed, lod);
        int turn = (seed & 0x7fffffff) % 5, style = "00301"[turn] - '0';
        IberianSkin skin = IberianSkin.Of(style, rng);
        uint gold = IberianGold(rng), dressed = style == 0 ? Mix(gold, White, 0.5f) : skin.Frame, clay = IberianClay(rng), oak = Oak(rng);
        uint cover = Choose(rng, [Rgb(0.42f, 0.58f, 0.62f), skin.Skirt != 0 ? skin.Tint : Rgb(1, 0.96f, 0.88f), Rgb(1, 0.96f, 0.90f), Rgb(0.95f, 0.80f, 0.58f)]);
        bool tiled = Chance(rng, 0.45f), porch = turn != 1 && turn != 3, bell = Chance(rng, 0.8f);
        float hc = 3.05f, high = Draw(rng, 4.6f, 5.4f), hn = Draw(rng, 2.3f, 2.55f), low = Draw(rng, 3.5f, 3.9f), rise = hn * 0.48f, drum = Draw(rng, 0.9f, 1.6f);
        const float z0 = -5.7f;
        float zc = z0 + 2 * hc, zf = porch ? 3.4f : 5.4f;
        var arches = new IberianOrder(style == 1 ? IberianHead.Horseshoe : IberianHead.Round, skin.Wall, skin.Tint, dressed, style == 1 ? Rgb(0.78f, 0.38f, 0.28f) : dressed) { Ring = KitMaterial.Ashlar, Marble = Mix(gold, White, 0.55f), Band = 0.2f, Shaft = 0.12f, Steps = (1, 4) };
        float[] bands = [2.7f, high - 0.4f];

        // ---- The cell and its dome.
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hc, hc, z0, zc);
            List<Opening> cut = s % 2 == 1 ? [skin.Glass(0, 1.9f, 0.7f, 1.3f, Head.Round) with { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed }] : [];
            m.Wall(f, 2 * hc, high, cut, skin.Wall, skin.Tint, false);
            if (s != 0) IberianSkirting(m, f, hc, 0.8f, skin, bands);
            if (style == 3) IberianQuoins(m, f, s, hc, high, dressed, 0, 0);
        }
        IberianCornice(m, -hc, hc, z0, zc, high, 0.2f, 0.26f, dressed);
        float mid = (z0 + zc) / 2;
        IberianDome(m, 0, mid, hc - 0.3f, high + 0.25f, drum, skin.Wall, skin.Tint, tiled ? KitMaterial.RoofTile : KitMaterial.Plaster, tiled ? clay : cover, dressed, 1.0f);
        if (!m.Far)
            foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                foreach (int b in (ReadOnlySpan<int>)[-1, 1])
                    m.Taper(KitMaterial.Ashlar, dressed, a * (hc - 0.22f), high + 0.24f, mid + b * (hc - 0.22f), 0.56f, 0.56f, 0, 0, 0.95f, false);

        // ---- The nave.
        var portal = new IberianPortal(0, 0, 1.35f, 2.55f, Fill.Door, arches with { Band = 0.3f }) { Depth = 0.4f, Margin = 0.16f, Alfiz = style == 1 ? 0.13f : 0, Frame = dressed, FieldTint = Rgb(0.92f, 0.66f, 0.44f), Field = style == 1 ? KitMaterial.Plaster : skin.Wall, Leaf = Rgb(0.70f, 0.50f, 0.36f) };
        if (style != 1) portal = portal with { FieldTint = skin.Tint };
        foreach (int s in (ReadOnlySpan<int>)[0, 1, 3])
        {
            Facade f = Facade.Around(s, -hn, hn, zc, zf);
            float wide = s == 0 ? 2 * hn : zf - zc;
            List<Opening> cut = s == 0
                ? [new Opening(0, low + rise * 0.12f, 0.8f, 0.8f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed, Frame = 0.16f, Uprights = 1, Levels = 2 }]
                : [skin.Glass(0, 1.5f, 0.55f, 1.05f, Head.Round) with { FrameMaterial = KitMaterial.Ashlar, FrameTint = dressed }];
            // Over a porch there is no room for the round one.
            if (s == 0 && porch) cut.Clear();
            if (s == 0 && m.Near) cut.Add(portal.Hole);
            if (s == 0 && !m.Far) m.Gable(f, wide, low, rise, cut, skin.Wall, skin.Tint);
            else m.Wall(f, wide, low, cut, skin.Wall, skin.Tint, s != 0);
            if (s == 0) IberianGate(m, f, portal);
            IberianSkirting(m, f, s == 0 ? wide / 2 : wide / 2 - 0.008f, 0.8f, skin, [2.7f], 0, s == 0 ? portal.Half : 0);
            if (style == 3 && s == 0) IberianQuoins(m, f, 0, hn, low, dressed, 0, 0);
            if (style == 3 && s != 0) IberianQuoins(m, f, s, wide / 2, low, dressed, s == 1 ? 0 : 99, s == 3 ? 0 : 99);
        }
        IberianSaddle(m, new RoofPlan(2 * hn, zc, zf, low, rise) { Tint = clay, Eave = 0.28f, VergeFront = bell ? 0.02f : 0.12f, VergeBack = 0, Along = 1, Up = 1, GableMaterial = skin.Wall, GableTint = skin.Tint, EdgeTint = clay }, 0.46f);
        if (bell)
        {
            var f = new Facade(new(0, 0, zf), Vector3.UnitX);
            float peak = IberianBellGable(m, f, 0, low + 0.25f, low + rise + 0.25f, 0.82f, 1, skin.Wall, skin.Tint, dressed, clay);
            Cross(m, 0, peak, zf - 0.3f, 0.8f);
        }
        else Cross(m, 0, low + rise + 0.25f, zf, 0.9f);

        // ---- The porch.
        if (porch)
        {
            const float reach = 2.2f, brow = 2.75f, thick = 0.4f, cheek = 0.45f;
            float ph = hn, back = low - 0.12f;
            Facade f = new(new(0, 0, zf + reach), Vector3.UnitX), on = new(new(0, 0, zf), Vector3.UnitX);
            IberianArcade(m, f, -ph + cheek, ph - cheek, 0, 1.55f, brow, m.Far ? 1 : 3, thick, arches with { Band = 0.17f }, cheek, cheek - thick);
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade e = Facade.Around(s, -ph, ph, zf, zf + reach);
                float a = reach / 2, wall = s == 1 ? a : -a;
                IberianArcade(m, e, -a + 0.4f, a - 0.4f, 0, 1.45f, brow, 1, thick, arches with { Shaft = 0, Band = 0.17f }, 0.4f, 0.4f);
                m.Poly(skin.Wall, skin.Tint, [e.At(-a, brow), e.At(a, brow), e.At(wall, back)]);
                if (!m.Far) m.Poly(skin.Wall, Times(skin.Tint, 0.88f), [e.At(a, brow, -thick), e.At(-a, brow, -thick), e.At(wall, back, -thick)]);
            }
            IberianLean(m, on, -ph - 0.12f, ph + 0.12f, back, brow - 0.16f, reach + 0.22f, clay, 0.5f);
            m.Quad(KitMaterial.Brick, Rgb(1, 0.92f, 0.82f), new(-ph, 0.05f, zf + reach), new(ph, 0.05f, zf + reach), new(ph, 0.05f, zf), new(-ph, 0.05f, zf));
            if (!m.Far)
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(skin.Wall, skin.Tint, k * (portal.Half + 0.55f), 0.05f, zf + 0.2f, 0.95f, 0.42f, 0.38f, Sides.Bottom | Sides.Back);
        }
        m.Mesh.Footprint = new(3.4f, 5.9f);
        return m.Mesh;
    }

    // ---- Bell tower -------------------------------------------------------------------------------

    /// <summary>
    /// A tower of bells on its own, all in brick lace and glazed tiles, after Teruel, Utebo and Ateca. Some
    /// stand over a street that runs through them; some turn from four sides to eight on the way up.
    /// </summary>
    private static KitMesh IberianBellTower(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("iberian bell tower", seed, lod);
        int kind = (seed & 0x7fffffff) % 5;
        bool street = kind is 0 or 2 or 3, eight = kind is 1 or 3;
        uint brick = Rgb(1, 0.92f, 0.80f), pale = Rgb(1, 0.96f, 0.86f), gold = IberianGold(rng), clay = IberianClay(rng), oak = Oak(rng);
        uint glaze = Choose(rng, [Rgb(0.24f, 0.50f, 0.38f), Rgb(0.28f, 0.44f, 0.60f), Rgb(0.34f, 0.56f, 0.46f)]), course = Mix(brick, White, 0.35f);
        float half = Draw(rng, 3.7f, 4.1f), foot = street ? 7.2f : 5.4f, shaft = foot + Draw(rng, 13.5f, 17.5f), bells = Draw(rng, 5.2f, 6.2f), edge = half * 0.17f;
        string storeys = new[] { "ntwa", "atnw", "nwta", "tnaw" }[rng.NextInt(4)];
        var o = new IberianOrder(kind == 4 ? IberianHead.Horseshoe : IberianHead.Keel, KitMaterial.Brick, brick, pale, glaze) { Marble = Mix(gold, White, 0.5f), Band = 0.24f, Shaft = 0.13f, Steps = (1, 3) };

        // ---- The foot, with the street or a door in it.
        var portal = new IberianPortal(0, 0, 1.7f, 3.2f, Fill.Door, o with { Band = 0.4f, B = Rgb(0.78f, 0.38f, 0.28f), Steps = (1, 4) }) { Depth = 0.5f, Margin = 0.3f, Alfiz = 0.18f, Frame = o.Marble, FieldTint = glaze, Leaf = Rgb(0.70f, 0.50f, 0.36f) };
        if (street && !m.Far)
        {
            var front = new Facade(new(0, 0, half), Vector3.UnitX);
            float gate = half * 0.56f;
            IberianArcade(m, front, -gate, gate, 0, 2.3f, foot, 1, 2 * half, o with { Band = 0.5f, Shaft = 0, B = Rgb(0.78f, 0.38f, 0.28f), Steps = (2, 6) }, half - gate, half - gate, true);
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -half, half, -half, half);
                m.Wall(f, 2 * half, foot, [Loop(0, 3.2f)], o.Wall, brick, false);
            }
        }
        else
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half);
                if (street)
                {
                    m.Wall(f, 2 * half, foot, [], o.Wall, brick, false);
                    if (s % 2 == 0) m.Quad(KitMaterial.Plaster, IberianDark, f.At(-half * 0.42f, 0, 0.03f), f.At(half * 0.42f, 0, 0.03f), f.At(half * 0.42f, foot * 0.66f, 0.03f), f.At(-half * 0.42f, foot * 0.66f, 0.03f));
                }
                else m.Wall(f, 2 * half, foot, s == 0 ? m.Near ? [portal.Hole] : [] : [Loop(0, 2.6f)], o.Wall, brick, false);
                if (s == 0 && !street) IberianGate(m, f, portal);
            }
        // The stair opens off the passage, so that is where the ringers come out.
        if (street) m.Anchor("door", new(0, 0, half + 0.02f), Vector3.UnitZ);
        if (!m.Far)
        {
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    // A foot of stone under the pilasters.
                    float a = k * (half - edge / 2 - 0.05f), w = edge / 2 + 0.05f + (s % 2 == 0 ? 0.10f : 0);
                    if (s % 2 == 0) a += k * 0.05f;
                    w = s % 2 == 0 ? edge / 2 + 0.10f : w;
                    m.Slab(f, KitMaterial.Ashlar, o.Marble, a - w, a + w, 0, foot - 0.1f, s % 2 == 0 ? 0.18f : 0.16f);
                }
            }
            IberianCornice(m, -half, half, -half, half, foot - 0.12f, 0.26f, 0.24f, course, KitMaterial.Brick);
        }
        IberianLace(m, 0, 0, half, foot, shaft, storeys, o, glaze, pale, edge, m.Near ? 5 : 3, true);

        // ---- The bells.
        IberianCornice(m, -half, half, -half, half, shaft, 0.28f, 0.32f, course, KitMaterial.Brick);
        float y = shaft + 0.32f, r = half - 0.12f;
        if (eight)
        {
            // Eight sides from here on, with a pinnacle on every corner that is left over.
            IberianCrown(m, -half, half, -half, half, y, 0.34f, KitMaterial.Brick, brick, course, 0.7f, 0.9f, 1.7f);
            float q = half * 0.86f, stage = bells + 1.2f;
            m.Lathe(KitMaterial.Brick, brick, 0, 0, 8, m.Far ? [new(q, y), new(q, y + stage), new(q * 0.8f, y + stage)] : [new(q, y), new(q, y + stage)], false, 0.5f);
            for (int k = 0; k < 8; k++)
            {
                float a = MathF.Tau * k / 8, flat = q * MathF.Cos(MathF.PI / 8), w = q * MathF.Sin(MathF.PI / 8);
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                var f = new Facade(new Vector3(0, y, 0) + way * flat, new(way.Z, 0, -way.X));
                float low = stage * 0.34f, head = stage * 0.80f;
                if (m.Far && k % 2 == 1) continue;
                m.Poly(KitMaterial.Plaster, IberianDark, [f.At(-w * 0.42f, low, 0.05f), f.At(w * 0.42f, low, 0.05f), f.At(w * 0.42f, head - w * 0.5f, 0.05f), f.At(0, head, 0.05f), f.At(-w * 0.42f, head - w * 0.5f, 0.05f)]);
                if (m.Far) continue;
                m.Poly(KitMaterial.Plaster, pale, [f.At(-w * 0.62f, low - 0.2f, 0.02f), f.At(w * 0.62f, low - 0.2f, 0.02f), f.At(w * 0.62f, head - w * 0.4f, 0.02f), f.At(0, head + 0.35f, 0.02f), f.At(-w * 0.62f, head - w * 0.4f, 0.02f)]);
                if (m.Near) m.Slab(f, KitMaterial.Ashlar, o.Marble, -0.07f, 0.07f, low, head - w * 0.35f, 0.14f);
                if (m.Near) m.Slab(f, KitMaterial.Ashlar, o.Marble, -w * 0.62f, w * 0.62f, low - 0.3f, low - 0.1f, 0.12f);
                if (m.Near) IberianArcadeBlind(m, f, -w * 0.8f, w * 0.8f, 0.9f, low - 0.45f, 2, Rgb(0.62f, 0.36f, 0.27f), pale);
            }
            y += stage;
            if (!m.Far) m.Lathe(KitMaterial.Brick, course, 0, 0, 8, [new(q, y - 0.35f), new(q + 0.24f, y - 0.1f), new(q + 0.24f, y + 0.08f), new(q * 0.8f, y + 0.1f)], false, 0.5f);
            if (kind == 1)
            {
                // A spire of glazed tiles, green and white by turns.
                float up = q * 2.6f;
                int rings = m.Pick(5, 3, 1);
                for (int i = 0; i < rings; i++)
                {
                    float a = i / (float)rings, b = (i + 1f) / rings;
                    m.Lathe(KitMaterial.Slate, i % 2 == 0 ? Mix(glaze, White, 0.35f) : Rgb(1, 0.97f, 0.88f), 0, 0, 8, [new(Math.Max(0.03f, q * 0.95f * (1 - a)), y + 0.05f + up * a), new(Math.Max(0.03f, q * 0.95f * (1 - b)), y + 0.05f + up * b)], false, 0.5f);
                }
                Cross(m, 0, y + up, 0, 1.8f);
            }
            else IberianDome(m, 0, 0, q * 0.86f, y, 1.5f, KitMaterial.Brick, brick, KitMaterial.Plaster, glaze, course, 1.1f);
        }
        else
        {
            IberianBelfry(m, 0, 0, r, y, bells, m.Near ? 2 : 1, 0.55f, o with { Band = 0.26f, Shaft = 0.17f });
            y += bells;
            IberianCornice(m, -r, r, -r, r, y, 0.26f, 0.3f, course, KitMaterial.Brick);
            y += 0.3f;
            // A second, lower row of openings for the small bells, and a crown or tiles on top.
            float q = r - 0.35f, stage = 2.5f;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -q, q, -q, q, y);
                m.Wall(f, 2 * q, stage, m.Far ? [] : Row(4, 2 * q - 0.5f, new Opening(0, 0.45f, 0.72f, 1.5f, Head.Round, Fill.Dark) { Frame = 0.12f, FrameMaterial = KitMaterial.Plaster, FrameTint = glaze, Depth = 0.35f }), o.Wall, brick, false);
            }
            y += stage;
            IberianCornice(m, -q, q, -q, q, y, 0.2f, 0.25f, course, KitMaterial.Brick);
            y += 0.25f;
            if (kind == 4) IberianHip(m, -q, q, -q, q, y, q * 0.8f, 0.4f, clay, 0.62f);
            else IberianCrown(m, -q, q, -q, q, y, 0.4f, KitMaterial.Brick, brick, course, 0.7f, 1.0f, 1.5f);
            if (kind == 4) Cross(m, 0, y + q * 0.8f, 0, 1.8f);
            else Flagpole(m, 0, y, 0, 4.5f, oak);
        }
        m.Mesh.Footprint = new(4.6f, 4.6f);
        return m.Mesh;
    }
}
