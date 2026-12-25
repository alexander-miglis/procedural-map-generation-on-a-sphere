// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>What the Norse build their own way: tarred timber, stave churches and mead halls.</summary>
public static partial class Architecture
{
    private static IEnumerable<Regional> Norse() =>
    [
        new(Structure.Cathedral, (s, _, l) => NorseCathedral(s, l), 16000, 3200, 600),
        new(Structure.Palace, (s, _, l) => NorsePalace(s, l), 14000, 3000, 500),
        new(Structure.TownHall, (s, _, l) => NorseTownHall(s, l), 9000, 2000, 350),
        new(Structure.TownHouse, (s, _, l) => NorseTownHouse(s, l), 2700, 600, 60),
        new(Structure.TerracedHouse, (s, _, l) => NorseTerracedHouse(s, l), 2700, 600, 60),
        new(Structure.MerchantHouse, (s, _, l) => NorseMerchantHouse(s, l), 4200, 720, 160),
        new(Structure.Cottage, (s, _, l) => NorseCottage(s, l), 2700, 600, 60),
        new(Structure.Longhouse, (s, _, l) => NorseLonghouse(s, 18, 6, l), 2700, 600, 60),
        new(Structure.Farmhouse, (s, _, l) => NorseFarmhouse(s, l), 2700, 600, 60),
        new(Structure.Barn, (s, _, l) => NorseBarn(s, l), 2700, 600, 110),
        new(Structure.Inn, (s, _, l) => NorseInn(s, l), 4200, 1000, 160),
        new(Structure.Smithy, (s, _, l) => NorseSmithy(s, l), 2700, 600, 110),
        new(Structure.Warehouse, (s, _, l) => NorseWarehouse(s, l), 4200, 1000, 160),
        new(Structure.Keep, (s, _, l) => NorseKeep(s, l), 7000, 1500, 300),
        new(Structure.Church, (s, _, l) => NorseChurch(s, l), 4500, 950, 200),
        new(Structure.Chapel, (s, _, l) => NorseChapel(s, l), 4500, 950, 200),
        new(Structure.Abbey, (s, _, l) => NorseAbbey(s, l), 14000, 3000, 500),
        new(Structure.College, (s, _, l) => NorseCollege(s, l), 14000, 3000, 500),
        new(Structure.Gatehouse, (s, _, l) => NorseGate(s, l), 3000, 1150, 290),
        new(Structure.SquareTower, (s, _, l) => NorseTower(s, false, l), 1600, 600, 100),
        new(Structure.RoundTower, (s, _, l) => NorseTower(s, true, l), 1600, 600, 100),
        new(Structure.CurtainWall, (s, w, l) => NorseCurtain(s, w, l), 900, 200, 30),
        new(Structure.BellTower, (s, _, l) => NorseBelfry(s, l), 5000, 1100, 200),
        new(Structure.WaysideCross, (s, _, l) => NorseWayside(s, l), 1500, 350, 60),
        new(Structure.TriumphalArch, (s, _, l) => NorseTriumph(s, l), 3000, 1150, 290),
        new(Structure.Lighthouse, (s, _, l) => NorseBeacon(s, l), 4000, 1000, 200),
        new(Structure.NarrowHouse, (s, _, l) => NorseNarrowHouse(s, l), 2200, 450, 50),
        new(Structure.WideHouse, (s, _, l) => NorseWideHouse(s, l), 3600, 700, 110),
        new(Structure.CornerHouse, (s, _, l) => NorseCornerHouse(s, l), 3600, 700, 110),
        new(Structure.TowerHouse, (s, _, l) => NorseTowerHouse(s, l), 3600, 700, 110),
        new(Structure.ArcadeHouse, (s, _, l) => NorseArcadeHouse(s, l), 3600, 700, 110),
        new(Structure.Tenement, (s, _, l) => NorseTenement(s, l), 3600, 700, 110),
        new(Structure.CourtyardHouse, (s, _, l) => NorseCourtyardHouse(s, l), 7000, 1500, 260),
        new(Structure.Bakery, (s, _, l) => NorseBakery(s, l), 3600, 700, 110),
        new(Structure.Workshop, (s, _, l) => NorseWorkshop(s, l), 3600, 700, 110),
        new(Structure.Brewery, (s, _, l) => NorseBrewery(s, l), 4200, 900, 160),
        new(Structure.Bathhouse, (s, _, l) => NorseBathhouse(s, l), 4200, 900, 160),
        new(Structure.Granary, (s, _, l) => NorseGranary(s, l), 4200, 900, 160),
        new(Structure.Almshouse, (s, _, l) => NorseAlmshouse(s, l), 4200, 900, 160),
        new(Structure.Stables, (s, _, l) => NorseStables(s, l), 4200, 900, 160),
    ];

    // ---- What it is painted with ------------------------------------------------------------------

    /// <summary>The colours of one Norse building: how long ago it was tarred, and what its carver could afford.</summary>
    /// <param name="Shingle">Split pine, drawn with the slate photograph, whose courses are the same.</param>
    /// <param name="Trim">Carvings, window frames and barge boards.</param>
    private readonly record struct NorseLook(uint Board, uint Post, uint Shingle, uint Trim, uint Stone, uint Dressed, uint Gilt)
    {
        public static NorseLook Of(int seed, Rng rng)
        {
            float worn = Draw(rng, 0.93f, 1);
            // Fresh tar is nearly black, the sun turns it to honey on the south side, and rain washes it to silver.
            var (board, post, shingle) = (seed & 3) switch
            {
                0 => (Rgb(0.66f, 0.50f, 0.39f), Rgb(0.58f, 0.46f, 0.38f), Rgb(0.80f, 0.61f, 0.46f)),
                1 => (Rgb(1.00f, 0.68f, 0.44f), Rgb(0.88f, 0.58f, 0.40f), Rgb(0.98f, 0.70f, 0.50f)),
                2 => (Rgb(0.58f, 0.47f, 0.40f), Rgb(0.52f, 0.43f, 0.37f), Rgb(1.00f, 0.95f, 0.86f)),
                _ => (Rgb(0.84f, 0.56f, 0.38f), Rgb(0.62f, 0.46f, 0.36f), Rgb(0.72f, 0.58f, 0.47f))
            };
            uint trim = Choose(rng, [Rgb(0.98f, 0.40f, 0.27f), Rgb(1.00f, 0.80f, 0.45f), Rgb(1.00f, 0.88f, 0.70f), Rgb(0.90f, 0.46f, 0.30f)]);
            uint stone = Times(Choose(rng, [White, Rgb(0.90f, 0.91f, 0.94f), Rgb(0.86f, 0.84f, 0.80f), Rgb(0.95f, 0.90f, 0.86f)]), Draw(rng, 0.9f, 1));
            return new(Times(board, worn), Times(post, worn), Times(shingle, worn), trim, stone, Times(Mix(stone, White, 0.5f), 0.96f), Rgb(1.00f, 0.80f, 0.36f));
        }
    }

    private enum NorseWall { Boards, Logs, Stone }

    /// <summary>Grass on birch bark. It is thick, and the reed photograph tinted green has the blades of it.</summary>
    private static uint NorseTurf(Rng rng) => Times(Choose(rng, [Rgb(0.44f, 0.64f, 0.32f), Rgb(0.50f, 0.68f, 0.34f), Rgb(0.54f, 0.65f, 0.40f)]), Draw(rng, 0.88f, 1));

    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>A flat face turned so that it looks the way it is told, whatever order its corners come in.</summary>
    private static void NorseSkin(Mason m, KitMaterial material, uint tint, Vector3 outward, ReadOnlySpan<Vector3> corners, Vector3 grain = default)
    {
        Vector3 sum = Vector3.Zero;
        for (int i = 1; i + 1 < corners.Length; i++) sum += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
        if (Vector3.Dot(sum, outward) >= 0) { m.Poly(material, tint, corners, grain); return; }
        Span<Vector3> turned = stackalloc Vector3[corners.Length];
        for (int i = 0; i < corners.Length; i++) turned[i] = corners[corners.Length - 1 - i];
        m.Poly(material, tint, turned, grain);
    }

    /// <summary>
    /// The beast on the end of a ridge: a neck that rears out over the gable, an open mouth and a curled
    /// crest. It stands at the local origin and looks to +z; its neck begins behind the origin, inside the ridge.
    /// </summary>
    /// <param name="size">Roughly its height.</param>
    private static void NorseDragon(Mason m, float size, uint tint)
    {
        Vector3 P(float x, float z, float y) => new Vector3(x, y, z) * size;
        if (m.Far && size < 1.2f) return;
        if (m.Far)
        {
            // A fang on the skyline.
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                NorseSkin(m, KitMaterial.Timber, tint, new(s, 0, 0), [P(0, -0.2f, -0.2f), P(0, 0.6f, 0.3f), P(0, 1.1f, 1.15f), P(0, 0.45f, 0.75f)]);
            return;
        }
        void Limb(ReadOnlySpan<Vector4> way)
        {
            // Each knot is z, y, half its height and half its thickness.
            Span<Vector3> ring = stackalloc Vector3[way.Length * 4];
            for (int i = 0; i < way.Length; i++)
            {
                Vector4 a = way[Math.Max(0, i - 1)], b = way[Math.Min(way.Length - 1, i + 1)], c = way[i];
                Vector2 along = Vector2.Normalize(new Vector2(b.X - a.X, b.Y - a.Y));
                Vector2 rise = new(-along.Y, along.X);
                for (int k = 0; k < 4; k++)
                {
                    float up = k < 2 ? -1 : 1, side = k is 0 or 3 ? 1 : -1;
                    ring[i * 4 + k] = P(side * c.W, c.X + rise.X * up * c.Z, c.Y + rise.Y * up * c.Z);
                }
            }
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vector3 middle = Vector3.Zero, grain = default;
                for (int k = 0; k < 8; k++) middle += ring[i * 4 + k] / 8;
                grain = ring[i * 4 + 4] - ring[i * 4];
                for (int k = 0; k < 4; k++)
                {
                    Vector3 a = ring[i * 4 + k], b = ring[i * 4 + (k + 1) % 4], c = ring[i * 4 + 4 + (k + 1) % 4], d = ring[i * 4 + 4 + k];
                    NorseSkin(m, KitMaterial.Timber, k == 0 ? Times(tint, 0.8f) : tint, (a + b + c + d) / 4 - middle, [a, b, c, d], grain);
                }
            }
            NorseSkin(m, KitMaterial.Timber, tint, ring[0] - ring[4], [ring[0], ring[1], ring[2], ring[3]]);
            int last = (way.Length - 1) * 4;
            if (way[^1].Z > 0.012f) NorseSkin(m, KitMaterial.Timber, tint, ring[last] - ring[last - 4], [ring[last], ring[last + 1], ring[last + 2], ring[last + 3]]);
        }
        if (m.Middle)
        {
            Limb([new(-0.25f, -0.12f, 0.16f, 0.08f), new(0.45f, 0.35f, 0.14f, 0.07f), new(0.66f, 0.95f, 0.13f, 0.07f), new(1.25f, 1.05f, 0.05f, 0.04f)]);
            return;
        }
        if (size < 1.45f)
        {
            Limb([new(-0.25f, -0.12f, 0.16f, 0.085f), new(0.45f, 0.32f, 0.14f, 0.08f), new(0.66f, 0.95f, 0.13f, 0.08f), new(1.32f, 1.16f, 0.05f, 0.045f)]);
            Limb([new(0.70f, 0.94f, 0.06f, 0.055f), new(1.20f, 0.86f, 0.015f, 0.03f)]);
            Limb([new(0.72f, 1.08f, 0.07f, 0.04f), new(0.40f, 1.42f, 0.015f, 0.02f)]);
            return;
        }
        Limb([new(-0.3f, -0.14f, 0.17f, 0.085f), new(0.2f, 0.06f, 0.16f, 0.085f), new(0.5f, 0.38f, 0.13f, 0.075f), new(0.6f, 0.78f, 0.115f, 0.07f),
              new(0.76f, 1.04f, 0.13f, 0.08f), new(1.02f, 1.12f, 0.085f, 0.065f), new(1.34f, 1.18f, 0.05f, 0.045f)]);
        // The lower jaw, and the crest curling back.
        Limb([new(0.72f, 0.96f, 0.06f, 0.055f), new(0.98f, 0.90f, 0.045f, 0.045f), new(1.22f, 0.84f, 0.025f, 0.03f)]);
        Limb([new(0.72f, 1.10f, 0.07f, 0.04f), new(0.55f, 1.36f, 0.05f, 0.03f), new(0.36f, 1.42f, 0.01f, 0.02f)]);
    }

    /// <summary>The carved comb along a ridge, from z0 to z1 at height y.</summary>
    private static void NorseCrest(Mason m, float y, float z0, float z1, float size, uint tint)
    {
        if (m.Far) return;
        float t = size * 0.07f, board = size * 0.35f;
        m.Box(KitMaterial.Timber, tint, new(-t, y - 0.1f, z0), new(t, y + board, z1), Sides.Bottom, Vector3.UnitZ);
        if (!m.Near) return;
        int count = Math.Max(1, (int)((z1 - z0) / size));
        float step = (z1 - z0) / count;
        for (int i = 0; i < count; i++)
        {
            float z = z0 + step * (i + 0.5f), w = step * 0.32f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                NorseSkin(m, KitMaterial.Timber, tint, new(s, 0, 0), [new(0, y + board, z - w * 0.5f), new(0, y + board, z + w * 0.5f),
                    new(0, y + size * 0.68f, z + w), new(0, y + size, z), new(0, y + size * 0.68f, z - w)]);
        }
    }

    /// <summary>
    /// A lean-to roof round all four sides of a body: from the walls of the tier below (half its width and
    /// depth, and their top) up to the walls of the narrower tier above. Centred on the local origin.
    /// </summary>
    private static void NorseSkirt(Mason m, float xw, float zw, float wallTop, float xi, float zi, float high, float eave, uint shingle, uint rim)
    {
        const float thick = 0.2f;
        float lid = wallTop - 0.28f, low = m.Far ? lid : lid + thick, xo = xw + eave, zo = zw + eave;
        xi -= 0.04f; zi -= 0.04f;
        int up = m.Near ? 2 : 1;
        Vector3 Corner(int sx, int sz, float t) =>
            new(sx * float.Lerp(xo, xi, t), float.Lerp(low, high, t) - (high - low) * 0.22f * t * (1 - t), sz * float.Lerp(zo, zi, t));
        for (int j = 0; j < up; j++)
        {
            float a = j / (float)up, b = (j + 1) / (float)up;
            for (int s = 0; s < 4; s++)
            {
                var (sx0, sz0, sx1, sz1) = s switch { 0 => (-1, 1, 1, 1), 1 => (1, 1, 1, -1), 2 => (1, -1, -1, -1), _ => (-1, -1, -1, 1) };
                m.Quad(KitMaterial.Slate, shingle, Corner(sx0, sz0, a), Corner(sx1, sz1, a), Corner(sx1, sz1, b), Corner(sx0, sz0, b),
                       Vector3.UnitY * 2 - new Vector3((sx0 + sx1) / 2f, 0, (sz0 + sz1) / 2f));
            }
        }
        for (int s = 0; s < 4 && !m.Far; s++)
        {
            Facade f = Facade.Around(s, -xo, xo, -zo, zo, lid);
            float w = s % 2 == 0 ? xo : zo;
            m.Quad(KitMaterial.Timber, rim, f.At(-w, 0), f.At(w, 0), f.At(w, thick), f.At(-w, thick), f.Right);
        }
        m.Quad(KitMaterial.Planks, Times(rim, 0.6f), new(-xo, lid, -zo), new(xo, lid, -zo), new(xo, lid, zo), new(-xo, lid, zo));
    }

    /// <summary>A row of small round arches over a boarded breastwork, with a walk behind it.</summary>
    private static void NorseArcade(Mason m, Facade f, float width, float height, float pitch, float sill, NorseLook c, bool ends = false)
    {
        const float thick = 0.16f;
        int n = Math.Max(1, (int)MathF.Round(width / pitch));
        float cell = width / n;
        var arch = new Opening(0, sill, Math.Min(cell - 0.5f, 1.9f * (height - sill - 0.36f)), height - sill - 0.36f, Head.Round, Fill.Open) { Frame = 0, Depth = thick };
        if (!m.Near)
        {
            // From farther off the walk is only its shadow; from a hill the shadow is one band.
            arch = arch with { Fill = Fill.Dark, Landmark = true };
            if (m.Far) arch = arch with { W = width - 1.2f, Head = Head.Flat };
            m.Wall(f, width, height, m.Far ? [arch] : Row(n, width, arch), KitMaterial.Planks, c.Board);
            return;
        }
        // Laid by hand rather than cut out of a wall: a church has a hundred of these arches.
        float half = width / 2, jamb = cell / 2 - arch.W / 2, top = arch.Top;
        uint inside = Times(c.Board, 0.8f);
        void Strip(float x0, float x1, float y0, float y1)
        {
            m.Quad(KitMaterial.Planks, c.Board, f.At(x0, y0), f.At(x1, y0), f.At(x1, y1), f.At(x0, y1));
            m.Quad(KitMaterial.Planks, inside, f.At(x1, y0, -thick), f.At(x0, y0, -thick), f.At(x0, y1, -thick), f.At(x1, y1, -thick));
        }
        Strip(-half, half, 0, sill);
        Strip(-half, half, top, height);
        for (int i = 0; i <= n; i++) Strip(Math.Max(-half, -half + cell * i - jamb), Math.Min(half, -half + cell * i + jamb), sill, top);
        for (int i = 0; i < n; i++)
        {
            Vector2[] edge = (arch with { X = -half + cell * (i + 0.5f) }).Outline(3);
            for (int k = 0; k < edge.Length; k++)
            {
                Vector2 p = edge[k], q = edge[(k + 1) % edge.Length];
                m.Quad(KitMaterial.Timber, Times(c.Trim, 0.85f), f.At(p), f.At(q), f.At(q, -thick), f.At(p, -thick), f.Right * (q - p).X + Vector3.UnitY * (q - p).Y);
                if (k is < 2 or > 7) continue;
                Vector2 corner = new(k < 5 ? edge[1].X : edge[0].X, top);
                m.Poly(KitMaterial.Planks, c.Board, [f.At(corner), f.At(q), f.At(p)]);
                m.Poly(KitMaterial.Planks, inside, [f.At(p, -thick), f.At(q, -thick), f.At(corner, -thick)]);
            }
            if (i == 0) continue;
            // A turned post on each pier, with a cube for a capital.
            float x = -half + cell * i;
            m.Bar(f, c.Trim, x, sill, x, arch.Spring, 0.16f, 0.09f);
            m.Bar(f, c.Trim, x - 0.16f, arch.Spring + 0.08f, x + 0.16f, arch.Spring + 0.08f, 0.2f, 0.12f, ends);
        }
        m.Bar(f, c.Post, -half, sill - 0.09f, half, sill - 0.09f, 0.16f, 0.1f);
    }

    /// <summary>A small window laid on a wall rather than cut into it, for the rows high up under the eaves.</summary>
    private static void NorseEyelet(Mason m, Facade f, float x, float y, float w, float h, uint trim)
    {
        m.Anchor("window", f.At(x, y + h / 2, 0.02f), f.Out);
        if (m.Far) return;
        Vector2[] edge = new Opening(x, y, w, h, Head.Round).Outline(m.Near ? 2 : 1);
        var pane = new Vector3[edge.Length];
        for (int i = 0; i < edge.Length; i++) pane[i] = f.At(edge[i], 0.088f);
        m.Poly(KitMaterial.Glass, White, pane);
        if (!m.Near) return;
        var middle = new Vector2(x, y + h / 2);
        for (int i = 0; i < edge.Length; i++)
        {
            Vector2 a = edge[i], b = edge[(i + 1) % edge.Length];
            Vector2 Out(Vector2 p) => p + new Vector2(MathF.Sign(p.X - middle.X) * 0.13f * (MathF.Abs(p.X - middle.X) > 0.05f ? 1 : 0), p.Y > middle.Y ? 0.13f * (p.Y - middle.Y) / (h / 2) : -0.13f);
            m.Quad(KitMaterial.Timber, trim, f.At(Out(a), 0.004f), f.At(Out(b), 0.004f), f.At(b, 0.088f), f.At(a, 0.088f), f.Right * (b - a).X + Vector3.UnitY * (b - a).Y);
        }
    }

    /// <summary>
    /// A wall in one of the three ways the Norse build one. Logs are only round close by; from farther
    /// off they are boards that lie down.
    /// </summary>
    private static void NorseFace(Mason m, NorseWall kind, Facade f, ReadOnlySpan<Vector2> outline, IReadOnlyList<Opening> holes, uint tint, bool eave = true)
    {
        if (m.Middle)
        {
            var plain = new List<Opening>();
            foreach (Opening o in holes)
            {
                // Shutters and surround are one board here, in the colour of the shutters if there are any.
                bool leaves = o.Shutters != 0 && o.Head == Head.Flat;
                float side = leaves ? o.W / 2 : o.Frame;
                plain.Add(o with { Shutters = 0 });
                // The painted surround of an opening is what the eye catches from across the square.
                float a = o.Left - side, b = o.Right + side, low = o.Y < 0.05f ? o.Y : o.Y - o.Frame, high = (o.Head == Head.Flat ? o.Top : o.Top - o.W * 0.16f) + o.Frame;
                if (o.Frame <= 0 || o.Fill == Fill.Open) continue;
                if (kind == NorseWall.Stone && o.Fill == Fill.Glass) m.Quad(o.FrameMaterial, o.FrameTint, f.At(a, low, 0.012f), f.At(b, low, 0.012f), f.At(b, high, 0.012f), f.At(a, high, 0.012f));
                else m.Slab(f, leaves ? KitMaterial.Planks : o.FrameMaterial, leaves ? o.Shutters : o.FrameTint, a, b, low, high, 0.03f);
            }
            holes = plain;
        }
        if (kind != NorseWall.Logs)
        {
            m.Wall(f, outline, holes, kind == NorseWall.Stone ? KitMaterial.Rubble : KitMaterial.Planks, tint, eave);
            return;
        }
        if (!m.Near)
        {
            var corners = new Vector3[outline.Length];
            for (int i = 0; i < corners.Length; i++) corners[i] = f.At(outline[i]);
            m.Poly(KitMaterial.Planks, tint, corners, f.Right);
            // A wall without height draws nothing but its windows.
            m.Wall(f, [new(-0.1f, 0), new(0.1f, 0), new(0.1f, 0), new(-0.1f, 0)], holes, KitMaterial.Planks, tint, false);
            return;
        }
        m.Wall(f, outline, holes, KitMaterial.Timber, Times(tint, 0.62f), false);
        float bottom = float.MaxValue, top = float.MinValue, shoulder = float.MaxValue, widest = 0;
        foreach (Vector2 p in outline) { bottom = Math.Min(bottom, p.Y); top = Math.Max(top, p.Y); widest = Math.Max(widest, MathF.Abs(p.X)); }
        foreach (Vector2 p in outline) if (p.Y > bottom + 0.1f) shoulder = Math.Min(shoulder, p.Y);
        Vector2[] shape = outline.ToArray();
        (float, float) Span(float y)
        {
            float l = float.MaxValue, r = float.MinValue;
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
                if ((a.Y - y) * (b.Y - y) > 0 || MathF.Abs(a.Y - b.Y) < 1e-4f) continue;
                float x = a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
                (l, r) = (Math.Min(l, x), Math.Max(r, x));
            }
            return (l, r);
        }
        void Courses(float from, float to)
        {
            int n = Math.Max(1, (int)MathF.Round((to - from) / NorseLog(shoulder - bottom)));
            for (int i = 0; i < n; i++)
            {
                float y0 = from + (to - from) * i / n, y1 = from + (to - from) * (i + 1) / n, ym = (y0 + y1) / 2;
                var (l0, r0) = Span(Math.Min(y0 + 1e-3f, top)); var (l1, r1) = Span(Math.Max(bottom, y1 - 1e-3f));
                float left = Math.Max(l0, l1), right = Math.Min(r0, r1);
                uint shade = Times(tint, (float)m.Trim.Range(0.86, 1) * (eave && y1 > to - 0.4f ? 0.72f : 1));
                var cuts = new List<(float, float)> { (left, right) };
                foreach (Opening o in holes)
                {
                    if (o.Y - o.Frame > y1 - 0.04f || o.Top + o.Frame < y0 + 0.04f) continue;
                    float a = o.Left - o.Frame, b = o.Right + o.Frame;
                    cuts = cuts.SelectMany(c => (IEnumerable<(float, float)>)[(c.Item1, Math.Min(c.Item2, a)), (Math.Max(c.Item1, b), c.Item2)]).Where(c => c.Item2 - c.Item1 > 0.06f).ToList();
                }
                foreach (var (a, b) in cuts)
                {
                    var slide = new Vector2((float)m.Trim.Range(0, 3), (float)m.Trim.Range(0, 3));
                    m.Quad(KitMaterial.Timber, Times(shade, 0.8f), f.At(a, y0, 0.004f), f.At(b, y0, 0.004f), f.At(b, ym, 0.085f), f.At(a, ym, 0.085f), f.Right, slide);
                    m.Quad(KitMaterial.Timber, shade, f.At(a, ym, 0.085f), f.At(b, ym, 0.085f), f.At(b, y1, 0.004f), f.At(a, y1, 0.004f), f.Right, slide);
                    m.Poly(KitMaterial.Timber, shade, [f.At(b, y0, 0.004f), f.At(b, y1, 0.004f), f.At(b, ym, 0.085f)]);
                    m.Poly(KitMaterial.Timber, shade, [f.At(a, y0, 0.004f), f.At(a, ym, 0.085f), f.At(a, y1, 0.004f)]);
                }
            }
        }
        Courses(bottom, Math.Min(shoulder, top));
        if (top > shoulder + 0.3f) Courses(shoulder, top);
    }

    /// <summary>Thickness of the logs in a wall of a height: great halls are built of great pines.</summary>
    private static float NorseLog(float wall) => wall > 3 ? 0.46f : 0.34f;

    /// <summary>Where the logs of two walls cross at a corner, their ends stand out past each other.</summary>
    private static void NorseNotches(Mason m, float x0, float x1, float z0, float z1, float y, float h, uint tint)
    {
        if (m.Far) return;
        foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
            foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
            {
                float x = sx > 0 ? x1 : x0, z = sz > 0 ? z1 : z0;
                if (m.Middle)
                {
                    m.Block(KitMaterial.Timber, tint, x + sx * 0.06f, y > 0.1f ? y + 0.03f : y, z + sz * 0.06f, 0.3f, h - 0.05f, 0.3f, y > 0.1f ? Sides.None : Sides.Bottom, Vector3.UnitX);
                    continue;
                }
                int n = Math.Max(1, (int)MathF.Round(h / NorseLog(h)));
                float step = h / n;
                for (int i = 0; i < n; i++)
                {
                    float a = y + step * i + 0.03f, b = a + step - 0.06f;
                    uint shade = Times(tint, (float)m.Trim.Range(0.8, 1));
                    Sides skip = i == 0 && y < 0.1f ? Sides.Bottom : Sides.None;
                    if (i % 2 == 0) m.Box(KitMaterial.Timber, shade, new(sx > 0 ? x : x - 0.24f, a, z - (sz > 0 ? 0.22f : 0.03f)), new(sx > 0 ? x + 0.24f : x, b, z + (sz > 0 ? 0.03f : 0.22f)), skip | (sx > 0 ? Sides.Left : Sides.Right), Vector3.UnitX);
                    else m.Box(KitMaterial.Timber, shade, new(x - (sx > 0 ? 0.22f : 0.03f), a, sz > 0 ? z : z - 0.24f), new(x + (sx > 0 ? 0.03f : 0.22f), b, sz > 0 ? z + 0.24f : z), skip | (sz > 0 ? Sides.Back : Sides.Front), Vector3.UnitZ);
                }
            }
    }

    /// <summary>
    /// The course of boulders a timber wall stands on, without the side that lies on the ground. Where two
    /// of them meet they want different heights, or their tops would lie in one another.
    /// </summary>
    private static void NorseFoot(Mason m, Facade f, float x0, float x1, float high, float proud, uint tint)
    {
        m.Quad(KitMaterial.Rubble, tint, f.At(x0, 0, proud), f.At(x1, 0, proud), f.At(x1, high, proud), f.At(x0, high, proud));
        m.Quad(KitMaterial.Rubble, tint, f.At(x1, 0, proud), f.At(x1, 0), f.At(x1, high), f.At(x1, high, proud));
        m.Quad(KitMaterial.Rubble, tint, f.At(x0, 0), f.At(x0, 0, proud), f.At(x0, high, proud), f.At(x0, high));
        m.Quad(KitMaterial.Rubble, tint, f.At(x0, high, proud), f.At(x1, high, proud), f.At(x1, high), f.At(x0, high));
    }

    /// <summary>
    /// Two carved stems that wind about each other, up a door post or along a board: the Urnes manner.
    /// </summary>
    private static void NorseKnot(Mason m, Facade f, float x0, float y0, float x1, float y1, float swing, uint tint, float proud = 0.05f)
    {
        if (!m.Near) return;
        Vector2 from = new(x0, y0), way = new Vector2(x1, y1) - from;
        float length = way.Length();
        way /= length;
        Vector2 across = new(-way.Y, way.X);
        int waves = Math.Max(1, (int)MathF.Round(length / (swing * 6))), steps = waves * 5;
        for (int strand = 0; strand < 2; strand++)
        {
            Vector2 At(int i) => from + way * (length * i / steps) + across * (swing * MathF.Sin(MathF.Tau * waves * i / steps + strand * MathF.PI));
            for (int i = 0; i < steps; i++)
            {
                Vector2 a = At(i), b = At(i + 1);
                m.Bar(f, strand == 0 ? tint : Times(tint, 0.86f), a.X, a.Y, b.X, b.Y, swing * 0.5f, 2 * (proud + strand * 0.014f + (i & 1) * 0.004f), false, KitMaterial.Timber, true);
            }
        }
    }

    /// <summary>A round-headed church window in a timber frame.</summary>
    private static Opening NorseLight(float x, float y, float w, float h, uint trim) => new(x, y, w, h, Head.Round)
    {
        FrameTint = trim, Frame = 0.14f, Depth = 0.14f, Uprights = w > 0.9f ? 1 : 0, Levels = h > 1.8f ? 2 : 1
    };

    /// <summary>A door with a broad carved frame.</summary>
    private static Opening NorseDoor(float x, float w, float h, NorseLook c) => new(x, 0, w, h, Head.Round, Fill.Door)
    {
        FrameTint = c.Trim, Frame = 0.34f, Depth = 0.28f, Tint = Times(c.Trim, 0.8f), Landmark = true
    };

    /// <summary>
    /// A hall under one ridged roof along local z, with beasts on its gables. The ridge may rise in the
    /// middle like the back of a ship turned over.
    /// </summary>
    /// <param name="hump">How much higher the middle of the ridge is than its ends.</param>
    /// <param name="beast">Size of the dragon heads, or 0 for none.</param>
    /// <param name="turf">Colour of the grass on the roof, or 0 for shingles.</param>
    /// <returns>Height of the ridge at its ends.</returns>
    private static float NorseHall(Mason m, float hw, float hl, float y, float h, float rise, float hump, NorseWall kind, NorseLook c,
                                   Func<int, IReadOnlyList<Opening>> holes, float beast, uint turf = 0, float eave = 0.6f, float verge = 0.55f, bool crest = false)
    {
        uint wall = kind == NorseWall.Stone ? c.Stone : c.Board;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, -hw, hw, -hl, hl, y);
            if (s % 2 == 0)
            {
                // Above a stone hall the gable is boarded.
                NorseFace(m, kind, f, [new(-hw, 0), new(hw, 0), new(hw, h), new(0, h + rise), new(-hw, h)], holes(s), wall, false);
                if (m.Near && kind != NorseWall.Stone) NorseGable(m, f, hw, h, rise, c);
                continue;
            }
            // Under a humped roof the middle of the eave stands higher, and the wall has to reach it.
            float lift = hump * 0.25f;
            NorseFace(m, kind, f, lift < 0.02f ? [new(-hl, 0), new(hl, 0), new(hl, h), new(-hl, h)]
                : [new(-hl, 0), new(hl, 0), new(hl, h), new(hl * 0.5f, h + lift * 0.75f), new(0, h + lift), new(-hl * 0.5f, h + lift * 0.75f), new(-hl, h)], holes(s), wall);
        }
        if (kind == NorseWall.Logs) NorseNotches(m, -hw, hw, -hl, hl, y, h, c.Board);
        float thick = turf != 0 ? 0.3f : 0.18f, slope = rise / hw;
        NorseRoof(m, new RoofPlan(2 * hw, -hl, hl, y + h, rise)
        {
            Material = turf != 0 ? KitMaterial.Thatch : KitMaterial.Slate, Tint = turf != 0 ? turf : c.Shingle, EdgeTint = c.Post, UnderTint = Times(c.Board, 0.6f), Thick = thick,
            Eave = eave, VergeFront = verge, VergeBack = verge, Sag = -hump, Up = 2,
            GableMaterial = kind == NorseWall.Stone ? KitMaterial.Rubble : KitMaterial.Planks, GableTint = wall
        });
        float peak = y + h + rise + thick * MathF.Sqrt(1 + slope * slope);
        if (beast > 0)
            foreach (int e in (ReadOnlySpan<int>)[1, -1])
                using (m.At(0, peak - 0.05f * beast, e * (hl + verge - 0.1f), e > 0 ? 0 : MathF.PI)) NorseDragon(m, beast, c.Trim);
        if (crest && hump < 0.02f) NorseCrest(m, peak + 0.03f, -hl - verge + 0.3f, hl + verge - 0.3f, 0.75f, c.Post);
        return peak;
    }

    /// <summary>
    /// A ridged roof whose ridge rises in the middle (a negative Sag) and whose eaves may swell (Bow). The
    /// mason's own roof divides its upper and lower side along opposite diagonals, which on slopes twisted
    /// as much as these would let the boards out through the shingles.
    /// </summary>
    private static void NorseRoof(Mason m, RoofPlan r)
    {
        bool straight = r is { Sag: 0, Bow: 0 };
        if (straight && !m.Far) { m.Roof(r); return; }
        float half = r.Span / 2, slope = r.Rise / half, lift = r.Thick * MathF.Sqrt(1 + slope * slope);
        int along = m.Near ? 8 : 4, up = m.Near ? r.Up : 1;
        float from = r.Back - r.VergeBack, to = r.Front + r.VergeFront;
        Vector3 Point(int side, int i, int j, bool cover)
        {
            float t = i / (float)along, s = j / (float)up, bent = 1 - (2 * t - 1) * (2 * t - 1);
            float wide = half * (1 + r.Bow * bent), x = (wide + r.Eave) * (1 - s);
            float y = r.WallTop + r.Rise * (1 - x / wide) - 0.01f - r.Sag * bent * (0.25f + 0.75f * s) + (cover ? lift : 0);
            return new(side * x, y, from + (to - from) * t);
        }
        if (m.Far)
        {
            // A solid of eight slopes and a lid, its ridge still humped, for that is what shows from a hill.
            float foot = r.WallTop - r.Eave * slope + lift, half1 = half + r.Eave, half2 = half * (1 + r.Bow) + r.Eave, peak = r.WallTop + r.Rise + lift, middle = (from + to) / 2;
            Vector3 E(int side, int k) => new(side * (k == 1 ? half2 : half1), foot, k == 0 ? from : k == 1 ? middle : to);
            Vector3 R(int k) => new(0, k == 1 ? peak - r.Sag : peak, k == 0 ? from : k == 1 ? middle : to);
            int step = straight ? 2 : 1;
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                for (int k = 0; k < 2; k += step)
                    NorseSkin(m, r.Material, r.Tint, new(side, 1, 0), [E(side, k), E(side, k + step), R(k + step), R(k)], new(-side, slope, 0));
            NorseSkin(m, r.GableMaterial, r.GableTint, Vector3.UnitZ, [E(-1, 2), E(1, 2), R(2)]);
            NorseSkin(m, r.GableMaterial, r.GableTint, -Vector3.UnitZ, [E(-1, 0), E(1, 0), R(0)]);
            NorseSkin(m, KitMaterial.Planks, r.UnderTint, -Vector3.UnitY, straight ? [E(-1, 0), E(1, 0), E(1, 2), E(-1, 2)] : [E(-1, 0), E(1, 0), E(1, 1), E(1, 2), E(-1, 2), E(-1, 1)]);
            return;
        }
        bool sod = r.Material == KitMaterial.Thatch;
        KitMaterial edge = sod ? KitMaterial.Thatch : KitMaterial.Timber;
        uint rim = sod ? Times(r.Tint, 0.7f) : r.EdgeTint;
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var above = new Vector3[along + 1, up + 1];
            var below = new Vector3[up + 1, along + 1];
            for (int i = 0; i <= along; i++)
                for (int j = 0; j <= up; j++)
                {
                    int at = side > 0 ? along - i : i;
                    above[i, j] = Point(side, at, j, true);
                    below[j, i] = Point(side, at, j, false);
                }
            m.Sheet(r.Material, r.Tint, above);
            m.Sheet(KitMaterial.Planks, r.UnderTint, below);
            for (int i = 0; i < along; i++)
                NorseSkin(m, edge, rim, new(side, 0, 0), [above[i, 0], above[i + 1, 0], below[0, i + 1], below[0, i]], sod ? default : Vector3.UnitZ);
            foreach (int end in (ReadOnlySpan<int>)[0, along])
                for (int j = 0; j < up; j++)
                {
                    Vector3 a = Point(side, end, j, false), d = Point(side, end, j + 1, false);
                    NorseSkin(m, edge, rim, new(0, 0, end == 0 ? -1 : 1), [a, Point(side, end, j, true), Point(side, end, j + 1, true), d], sod ? default : d - a);
                }
        }
        if (!m.Near) return;
        // A log along the ridge holds the topmost course down, and barge boards close the verges.
        for (int i = 0; i < along; i++)
        {
            Vector3 a = Point(1, i, up, true), b = Point(1, i + 1, up, true);
            if (i == 0) a.Z -= 0.04f;
            if (i == along - 1) b.Z += 0.04f;
            m.Beam(KitMaterial.Timber, r.EdgeTint, a, b, 0.26f, 0.2f);
        }
        foreach (int end in (ReadOnlySpan<int>)[0, along])
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 shift = new(0, -0.1f, (end == 0 ? 1 : -1) * (side > 0 ? 0.05f : 0.058f));
                m.Beam(KitMaterial.Timber, r.EdgeTint, Point(side, end, 0, false) + shift, Point(side, end, up, false) + shift, 0.07f, 0.26f);
            }
    }

    /// <summary>What the carver adds to a boarded gable: a tie beam, crossed struts and a king post.</summary>
    private static void NorseGable(Mason m, Facade f, float hw, float h, float rise, NorseLook c)
    {
        float at = rise * 0.52f, reach = hw * 0.42f;
        m.Bar(f, c.Post, 0.02f - hw, h, hw - 0.02f, h, 0.26f, 0.11f, true);
        m.Bar(f, c.Post, -reach, h + at, reach, h + at, 0.2f, 0.1f);
        m.Bar(f, c.Trim, 0, h + at + 0.1f, 0, h + rise - 0.5f, 0.2f, 0.09f);
        if (hw < 2.5f) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Bar(f, c.Trim, s * hw * 0.78f, h + 0.13f, s * 0.12f, h + at - 0.1f, 0.18f, s > 0 ? 0.08f : 0.072f);
            if (hw > 3) NorseKnot(m, f, s * hw * 0.3f, h + 0.45f, s * hw * 0.12f, h + at * 0.55f, 0.15f, c.Trim);
        }
    }

    /// <summary>A smoke louvre astride a ridge that runs along local z.</summary>
    private static void NorseLouvre(Mason m, float y, float z, float size, NorseLook c)
    {
        m.Anchor("chimney", new(0, y + size * 1.6f, z), Vector3.UnitY);
        using var _ = m.At(0, 0, z);
        if (m.Far)
        {
            m.Taper(KitMaterial.Slate, c.Shingle, 0, y - size, 0, size * 1.1f, size * 1.6f, size * 0.1f, size * 1.4f, size * 2.1f);
            return;
        }
        m.Block(KitMaterial.Planks, Rgb(0.3f, 0.27f, 0.25f), 0, y - size * 0.8f, 0, size * 0.8f, size * 1.4f, size * 1.2f);
        if (m.Near)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                for (int k = 0; k < 2; k++)
                    m.Block(KitMaterial.Timber, c.Post, s * size * 0.42f, y + size * (0.12f + 0.24f * k), 0, 0.08f, 0.08f, size * 1.24f, s > 0 ? Sides.Left : Sides.Right, Vector3.UnitZ);
        m.Roof(new RoofPlan(size * 0.9f, -size * 0.65f, size * 0.65f, y + size * 0.55f, size * 0.6f)
        {
            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Post, Thick = 0.07f, Eave = size * 0.22f, VergeFront = size * 0.2f, VergeBack = size * 0.2f, Along = 1, Up = 1,
            GableMaterial = KitMaterial.Planks, GableTint = c.Board
        });
    }

    /// <summary>
    /// A square timber turret in diminishing stages, each under a skirt of shingles, with a steep spire
    /// and a gilded vane. Centred on the local origin.
    /// </summary>
    /// <param name="foot">Where its lowest walls begin, usually inside a roof.</param>
    /// <param name="stages">Half the width of each stage and the height its walls end at.</param>
    /// <param name="shown">Height from which the lowest stage stands clear of the roof below it.</param>
    /// <param name="belfry">Which stage the bells hang in.</param>
    private static float NorseTurret(Mason m, float foot, float shown, ReadOnlySpan<Vector2> stages, float spire, int belfry, NorseLook c, float beast)
    {
        float y = foot;
        for (int k = 0; k < stages.Length; k++)
        {
            float half = stages[k].X, top = stages[k].Y, clear = Math.Max(shown, y);
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, -half, half, -half, half, y);
                float room = top - clear, sill = clear - y + room * 0.24f;
                var holes = new List<Opening>();
                if (k == belfry && half < 1.5f) holes.Add(new Opening(0, sill, half, room * 0.6f, Head.Round, Fill.Boards) { FrameTint = c.Trim, Frame = 0.13f, Depth = half * 0.2f, Tint = Rgb(0.34f, 0.30f, 0.27f), Landmark = s == 0 });
                else if (k == belfry)
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        holes.Add(new Opening(t * half * 0.44f, sill, half * 0.6f, room * 0.58f, Head.Round, Fill.Boards) { FrameTint = c.Trim, Frame = 0.13f, Depth = Math.Min(0.3f, half * 0.2f), Tint = Rgb(0.34f, 0.30f, 0.27f), Landmark = s == 0 });
                else NorseEyelet(m, f, 0, sill, Math.Min(1.1f, half * 0.45f), Math.Min(2.2f, room * 0.55f), c.Trim);
                m.Wall(f, 2 * half, top - y, holes, KitMaterial.Planks, c.Board);
                if (m.Near)
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                        m.Bar(f, c.Post, t * (half - 0.12f), clear - y - 0.5f, t * (half - 0.12f), top - y, 0.24f, s % 2 == 0 ? 0.09f : 0.08f);
            }
            if (k + 1 == stages.Length) { y = top; break; }
            float next = stages[k + 1].X, high = top + (half - next) * 1.25f;
            NorseSkirt(m, half, half, top, next, next, high, half * 0.16f + 0.15f, c.Shingle, c.Post);
            y = high - 0.25f;
        }
        float last = stages[^1].X;
        m.Hip(KitMaterial.Slate, c.Shingle, 2 * last, 2 * last, y, spire, last * 0.2f + 0.15f, 0.12f, spire * 0.12f);
        if (beast > 0 && !m.Far)
            for (int s = 0; s < 4; s++)
                using (m.At(0, 0, 0, QuarterTurn * s))
                {
                    // A gablet at the foot of each side of the spire.
                    float w = last * 1.15f, r = w * 0.75f, z = last + 0.12f;
                    if (m.Middle && beast < 0.75f)
                    {
                        // On a small spire only its three faces are left of it.
                        Vector3 peak = new(0, y + r + 0.14f, z + 0.12f), into = new(0, y + r + 0.14f, z - last * 0.8f), low = new(w / 2 + 0.12f, y - 0.05f - s * 0.006f, z + 0.12f);
                        Vector3 other = low with { X = -low.X };
                        NorseSkin(m, KitMaterial.Planks, c.Board, Vector3.UnitZ, [other, low, peak]);
                        NorseSkin(m, KitMaterial.Slate, c.Shingle, new(1, 1, 0), [low, low with { Z = into.Z }, into, peak], new(-1, 1, 0));
                        NorseSkin(m, KitMaterial.Slate, c.Shingle, new(-1, 1, 0), [other, other with { Z = into.Z }, into, peak], new(1, 1, 0));
                        NorseSkin(m, KitMaterial.Planks, c.Post, -Vector3.UnitY, [low, other, other with { Z = into.Z }, low with { Z = into.Z }]);
                        continue;
                    }
                    m.Gable(new Facade(new(0, y - 0.35f, z), Vector3.UnitX), w, 0.4f, r, [], KitMaterial.Planks, c.Board);
                    m.Roof(new RoofPlan(w, z - last * 0.8f, z, y + 0.05f, r) { Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, Thick = 0.08f, Eave = 0.12f, VergeFront = 0.16f, VergeBack = 0, Along = 1, Up = 1 });
                    if (m.Near || beast > 0.75f) using (m.At(0, y + r + 0.12f, z + 0.1f)) NorseDragon(m, beast, c.Trim);
                }
        NorseVane(m, y + spire, Math.Max(1.2f, last * 0.8f), c);
        return y + spire;
    }

    /// <summary>A gilded weather vane, cut like those from the stems of longships.</summary>
    private static void NorseVane(Mason m, float y, float size, NorseLook c)
    {
        if (m.Far) return;
        m.Beam(KitMaterial.Iron, White, new(0, y - 0.3f, 0), new(0, y + size * 1.25f, 0), size * 0.05f, size * 0.05f);
        Span<Vector3> plate = [new(0, y + size * 0.4f, 0), new(size * 0.55f, y + size * 0.62f, 0), new(size * 0.9f, y + size * 1.1f, 0), new(0, y + size * 1.1f, 0)];
        m.Poly(KitMaterial.Plaster, c.Gilt, plate);
        Span<Vector3> other = [new(0, y + size * 1.1f, 0), new(size * 0.9f, y + size * 1.1f, 0), new(size * 0.55f, y + size * 0.62f, 0), new(0, y + size * 0.4f, 0)];
        m.Poly(KitMaterial.Plaster, c.Gilt, other);
    }

    /// <summary>A steep gabled hood on carved posts before a door in a wall whose foot is z = 0 of the local frame.</summary>
    private static void NorsePorch(Mason m, float width, float deep, float h, float rise, NorseLook c, float beast, bool arches = true)
    {
        float hw = width / 2, post = Math.Clamp(width * 0.06f, 0.2f, 0.5f);
        uint gable = c.Board;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            int rows = m.Far ? 1 : 2;
            for (int k = 0; k < rows; k++)
            {
                float x = s * (hw - post * 0.6f), z = k == 0 ? deep - post * 0.6f : deep * 0.42f;
                if (m.Far) { m.Block(KitMaterial.Timber, c.Post, x, 0, z, post, h, post, Sides.Bottom | Sides.Top); continue; }
                m.Block(KitMaterial.Ashlar, c.Dressed, x, 0, z, post * 1.7f, 0.35f, post * 1.7f);
                m.Lathe(KitMaterial.Timber, c.Trim, x, z, m.Pick(8, 5, 4), [new(post * 0.62f, 0.35f), new(post * 0.5f, h * 0.8f), new(post * 0.8f, h * 0.9f), new(post * 0.8f, h)]);
            }
            if (!m.Far) m.Block(KitMaterial.Timber, c.Post, s * (hw - post * 0.6f), h - 0.02f, deep / 2 - 0.05f, post * 1.1f, 0.24f, deep - 0.1f, Sides.Back, Vector3.UnitZ);
        }
        var f = new Facade(new(0, h, deep), Vector3.UnitX);
        m.Gable(f, width, 0.28f, rise, [], KitMaterial.Planks, gable);
        m.Wall(new Facade(new(0, h, deep - 0.2f), -Vector3.UnitX), [new(-hw, 0), new(hw, 0), new(hw, 0.28f), new(0, 0.28f + rise), new(-hw, 0.28f)], [], KitMaterial.Planks, Times(gable, 0.7f), false);
        m.Quad(KitMaterial.Timber, Times(c.Post, 0.7f), new(-hw, h, deep - 0.2f), new(hw, h, deep - 0.2f), new(hw, h, deep), new(-hw, h, deep), Vector3.UnitX);
        if (m.Near)
        {
            m.Bar(f, c.Trim, -hw, 0.14f, hw, 0.14f, 0.28f, 0.08f, true);
            NorseKnot(m, f, -hw * 0.6f, 0.28f + rise * 0.16f, hw * 0.6f, 0.28f + rise * 0.16f, rise * 0.05f, c.Trim);
            m.Bar(f, c.Trim, 0, 0.3f + rise * 0.3f, 0, 0.28f + rise * 0.9f, 0.16f, 0.07f);
            if (arches)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    m.Beam(KitMaterial.Timber, c.Trim, new(s * (hw - post), h - width * 0.16f, deep - 0.12f), new(s * (hw - post - width * 0.17f), h + 0.05f, deep - 0.12f), 0.14f, 0.18f, false);
        }
        m.Roof(new RoofPlan(width, -0.4f, deep, h + 0.28f, rise)
        {
            Material = KitMaterial.Slate, Tint = c.Shingle, EdgeTint = c.Trim, UnderTint = Times(c.Board, 0.6f), Thick = 0.13f, Eave = 0.3f, VergeFront = 0.35f, VergeBack = 0, Along = 1, Up = 1,
            GableMaterial = KitMaterial.Planks, GableTint = gable
        });
        if (beast > 0) using (m.At(0, h + 0.38f + rise, deep + 0.25f)) NorseDragon(m, beast, c.Trim);
    }
}
