// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// Where the French pray: from the wayside chapel to Reims.
public static partial class Architecture
{
    /// <summary>A gilded cross on a gable or a spire.</summary>
    private static void FrenchCross(Mason m, float x, float y, float z, float height)
    {
        if (!m.Near) return;
        m.Beam(KitMaterial.Plaster, FrenchGilt, new(x, y - 0.3f, z), new(x, y + height, z), height * 0.06f, height * 0.06f);
        m.Beam(KitMaterial.Plaster, FrenchGilt, new(x - height * 0.26f, y + height * 0.68f, z), new(x + height * 0.26f, y + height * 0.68f, z), height * 0.05f, height * 0.05f);
    }

    /// <summary>A saint on a bracket, or a king in his row: a robe, shoulders and a head.</summary>
    private static void FrenchFigure(Mason m, float x, float y, float z, float h, uint tint)
    {
        if (!m.Near) return;
        float r = h * 0.15f;
        m.Lathe(KitMaterial.Ashlar, tint, x, z, 4, [new(r, y), new(r * 1.05f, y + h * 0.74f), new(r * 0.4f, y + h * 0.82f), new(r * 0.62f, y + h * 0.92f), new(0.02f, y + h)], true, 0.5f);
    }

    /// <summary>
    /// A half arch that carries the thrust of a high vault over the aisle to its pier. Local x is
    /// outwards; it lies in the plane z = 0.
    /// </summary>
    /// <param name="drop">How much deeper it is at the pier than at the wall.</param>
    private static void FrenchFlyer(Mason m, uint tint, float xo, float yo, float xi, float yi, float drop, float width)
    {
        if (!m.Near)
        {
            m.Beam(KitMaterial.Ashlar, tint, new(xo, yo - 0.4f, 0), new(xi, yi - 0.4f, 0), width, 0.8f, false);
            return;
        }
        const int k = 4;
        float w = width / 2;
        Vector3 Top(int i, float z) => new(xo + (xi - xo) * i / k, yo + (yi - yo) * i / k, z);
        Vector3 Low(int i, float z) => Top(i, z) - new Vector3(0, 0.55f + drop * (1 - MathF.Sin(i / (float)k * MathF.PI / 2)), 0);
        for (int i = 0; i < k; i++)
        {
            m.Quad(KitMaterial.Ashlar, tint, Low(i + 1, w), Low(i, w), Top(i, w), Top(i + 1, w));
            m.Quad(KitMaterial.Ashlar, tint, Low(i, -w), Low(i + 1, -w), Top(i + 1, -w), Top(i, -w));
            m.Quad(KitMaterial.Ashlar, tint, Low(i, w), Low(i + 1, w), Low(i + 1, -w), Low(i, -w));
        }
        m.Quad(KitMaterial.Ashlar, tint, Top(k, w), Top(0, w), Top(0, -w), Top(k, -w));
    }

    /// <summary>A pier beside the aisle with a pinnacle for weight, and two flyers one above the other.</summary>
    private static void FrenchAbutment(Mason m, in FrenchTown t, float hn, float ha, float low, float high)
    {
        float set = high * 0.76f;
        if (m.Far)
        {
            // A fin of the same outline.
            const float w = 0.5f;
            float x = ha + 1.9f, near = ha - 0.5f, peak = set + 2;
            float at = peak + (high - 1.5f - peak) * (x - near) / (x - hn);
            m.Quad(KitMaterial.Ashlar, t.Dressed, new(x, 0, w), new(x, 0, -w), new(x, peak, -w), new(x, peak, w));
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3[] pier = [new(near, 0, s * w), new(x, 0, s * w), new(x, peak, s * w), new(near, at, s * w)];
                Vector3[] arm = [new(hn, high * 0.72f, s * w), new(near, high * 0.5f, s * w), new(near, at, s * w), new(hn, high - 1.5f, s * w)];
                if (s < 0) { Array.Reverse(pier); Array.Reverse(arm); }
                m.Poly(KitMaterial.Ashlar, t.Dressed, pier);
                m.Poly(KitMaterial.Ashlar, t.Dressed, arm);
            }
            m.Quad(KitMaterial.Ashlar, t.Dressed, new(hn, high - 1.5f, w), new(x, peak, w), new(x, peak, -w), new(hn, high - 1.5f, -w));
            m.Quad(KitMaterial.Ashlar, t.Dressed, new(near, high * 0.5f, w), new(hn, high * 0.72f, w), new(hn, high * 0.72f, -w), new(near, high * 0.5f, -w));
            return;
        }
        float foot = low + 1.6f;
        m.Box(KitMaterial.Ashlar, t.Block, new(ha - 0.7f, 0, -0.62f), new(ha + 2.2f, foot, 0.62f), Sides.Bottom | Sides.Left);
        m.Box(KitMaterial.Ashlar, t.Block, new(ha + 0.35f, foot, -0.48f), new(ha + 1.95f, set, 0.48f), Sides.Bottom);
        if (m.Near)
        {
            // A saint keeps watch in a niche below the pinnacle.
            m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.55f), new(ha + 1.965f, set - 3.6f, 0.3f), new(ha + 1.965f, set - 3.6f, -0.3f), new(ha + 1.965f, set - 1.1f, -0.3f), new(ha + 1.965f, set - 1.1f, 0.3f));
        }
        FrenchPinnacle(m, ha + 1.15f, set, 0, 0.66f, 6.2f, t.Dressed);
        FrenchFlyer(m, t.Dressed, ha + 0.4f, set - 0.6f, hn - 0.05f, high - 1.6f, 3.0f, 0.55f);
        FrenchFlyer(m, t.Dressed, ha + 0.4f, high * 0.47f, hn - 0.05f, high * 0.62f, 2.0f, 0.55f);
    }

    /// <summary>
    /// A cathedral portal: orders of arches stepping back to the doors, a carved field over them, and a
    /// steep gable against the front.
    /// </summary>
    /// <param name="w">Width of the porch it stands in, between two buttresses.</param>
    private static void FrenchPortal(Mason m, in FrenchTown t, float x, float z, float w, float wide, float high, float wall, float rise, float reach)
    {
        using var _ = m.At(x, 0, z);
        var front = new Facade(new(0, 0, reach), Vector3.UnitX);
        m.Anchor("door", new(0, 0, 0.1f), Vector3.UnitZ);
        var mouth = new Opening(0, 0, wide, high, Head.Pointed, Fill.Dark);
        if (m.Far)
        {
            m.Poly(KitMaterial.Ashlar, t.Dressed, [new(-w / 2, 0, 0.1f), new(w / 2, 0, 0.1f), new(w / 2, wall, 0.1f), new(0, wall + rise, 0.1f), new(-w / 2, wall, 0.1f)]);
            m.Poly(KitMaterial.Planks, Rgb(0.45f, 0.38f, 0.34f), [new(-wide / 2, 0, 0.2f), new(wide / 2, 0, 0.2f), new(wide / 2, high * 0.6f, 0.2f), new(0, high, 0.2f), new(-wide / 2, high * 0.6f, 0.2f)]);
            return;
        }
        if (m.Middle) m.Gable(front, w, wall, rise, [mouth with { Fill = Fill.Boards, Tint = Rgb(0.55f, 0.46f, 0.4f) }], KitMaterial.Ashlar, t.Dressed);
        else m.Gable(front, w, wall, rise, [mouth with { Fill = Fill.Open, Frame = 0, Depth = 0 }], KitMaterial.Ashlar, t.Dressed);
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
        {
            Vector3[] slope = [new(s * w / 2, wall, reach), new(s * w / 2, wall, 0), new(0, wall + rise, 0), new(0, wall + rise, reach)];
            if (s < 0) Array.Reverse(slope);
            m.Poly(KitMaterial.Ashlar, Times(t.Block, 0.9f), slope);
        }
        if (m.Middle) return;
        // The steps in outline as the wall cuts them, each order narrower and lower than the one before.
        int steps = wide > 2.6f ? 6 : 4;
        const int orders = 4;
        float deep = reach - 0.05f;
        for (int k = 0; k < orders; k++)
        {
            Vector2[] a = (mouth with { W = wide - 0.42f * k, H = high - 0.30f * k }).Outline(steps), b = (mouth with { W = wide - 0.42f * (k + 1), H = high - 0.30f * (k + 1) }).Outline(steps);
            float z0 = -deep * k / orders, z1 = -deep * (k + 1) / orders;
            uint shade = Times(k % 2 == 0 ? t.Dressed : t.Block, 0.95f - 0.07f * k);
            for (int i = 1; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                m.Quad(KitMaterial.Ashlar, shade, front.At(a[i], z0), front.At(a[j], z0), front.At(a[j], z1), front.At(a[i], z1));
                if (k + 1 < orders) m.Quad(KitMaterial.Ashlar, Times(shade, 0.92f), front.At(a[i], z1), front.At(a[j], z1), front.At(b[j], z1), front.At(b[i], z1));
            }
        }
        {
            Vector2[] last = (mouth with { W = wide - 0.42f * (orders - 1), H = high - 0.30f * (orders - 1) }).Outline(steps);
            var field = new Vector3[last.Length];
            for (int i = 0; i < field.Length; i++) field[i] = front.At(last[i], -deep);
            m.Poly(KitMaterial.Ashlar, Times(t.Block, 0.82f), field);
            float half = (wide - 0.42f * (orders - 1)) / 2, door = high * 0.52f;
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                // Two leaves with a pillar between them, a lintel, and rows of little figures above.
                float x0 = Math.Min(s * 0.16f, s * (half - 0.12f)), x1 = Math.Max(s * 0.16f, s * (half - 0.12f));
                m.Quad(KitMaterial.Planks, t.Shutter, front.At(x0, 0.02f, 0.03f - deep), front.At(x1, 0.02f, 0.03f - deep), front.At(x1, door, 0.03f - deep), front.At(x0, door, 0.03f - deep));
                foreach (float y in (ReadOnlySpan<float>)[door * 0.2f, door * 0.75f])
                    m.Quad(KitMaterial.Iron, White, front.At(x0 + 0.05f, y, 0.045f - deep), front.At(x1 - 0.05f, y, 0.045f - deep), front.At(x1 - 0.05f, y + 0.1f, 0.045f - deep), front.At(x0 + 0.05f, y + 0.1f, 0.045f - deep), Vector3.UnitX);
                // The apostles on the jambs.
                for (int k = 0; k < (wide > 4 ? 3 : 2); k++)
                    FrenchFigure(m, s * (wide / 2 - 0.42f * (k + 0.42f)), 1.1f, reach - deep * (k + 0.72f) / orders, Math.Min(2.3f, high * 0.28f), Times(t.Dressed, 0.97f));
            }
            m.Slab(front, KitMaterial.Ashlar, t.Dressed, -half, half, door, door + 0.22f, 0.16f - deep, default, -deep);
            for (int i = wide > 4 ? -2 : 0; i <= (wide > 4 ? 2 : 0); i++) FrenchFigure(m, i * half * 0.3f, door + 0.24f, reach - deep + 0.12f, (i == 0 ? 0.36f : 0.24f) * high * 0.62f, t.Dressed);
        }
        // Crockets up the gable, and a finial.
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            m.Bar(front, t.Dressed, s * (w / 2 - 0.1f), wall, 0, wall + rise - 0.1f, 0.34f, s > 0 ? 0.20f : 0.17f, true, KitMaterial.Ashlar);
        FrenchPinnacle(m, 0, wall + rise - 0.5f, reach - 0.1f, 0.24f, 2.2f, t.Dressed);
    }

    /// <summary>
    /// A cathedral after Amiens, Reims and Chartres: a nave twice as high as its aisles, two tiers of
    /// flyers, three portals under a row of kings and a rose, twin towers, a needle over the crossing
    /// and a crown of chapels at the east end.
    /// </summary>
    private static KitMesh FrenchCathedral(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french cathedral", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        float nw = Draw(rng, 11, 12), hn = nw / 2, aw = Draw(rng, 4.6f, 5.1f), ha = hn + aw, high = Draw(rng, 27, 29.5f), low = high * 0.36f, rise = hn * Draw(rng, 1.85f, 2.05f);
        float tw = 8.4f, tall = high * Draw(rng, 1.66f, 1.8f);
        const int bays = 6, choir = 3;
        const float zFront = 40, zEnd = -27.6f;
        float zNave = zFront - tw, cross = nw * 0.92f, bay = (zNave - zEnd - cross) / (bays + choir), zCross = zNave - bays * bay, zChoir = zCross - cross, reach = 15.2f;
        // Chartres and Reims have sheets of old copper; the others slate, or grey lead.
        var (cover, roofTint) = look switch
        {
            1 or 3 => (KitMaterial.Plaster, Times(Rgb(0.52f, 0.76f, 0.68f), Draw(rng, 0.92f, 1))),
            _ => (KitMaterial.Slate, t.Slate)
        };
        const KitMaterial block = KitMaterial.Ashlar;
        float crown = high + 0.4f;
        Opening Great(float x, float y, float w, float h) => FrenchOgive(x, y, w, h, t, w > 1.8f ? 3 : 1) with { Frame = 0.26f, Depth = 0.55f, Levels = w > 1.8f ? 2 : 1 };

        void Hall(float z0, float z1, int count)
        {
            float run = z1 - z0, step = run / count;
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                int side = s == 1 ? 1 : -1;
                Facade aisle = Facade.Around(s, -ha, ha, z0, z1);
                m.Wall(aisle, run, low, [], FrenchWall, t.Stone);
                for (int i = 0; i < count; i++) FrenchBlind(m, t, new Facade(aisle.At(run * ((i + 0.5f) / count - 0.5f), 0), aisle.Right), 2.4f, 2.4f, low - 3.6f, true);
                Facade upper = Facade.Around(s, -hn, hn, z0, z1, low);
                float sill = aw * 0.45f + 1.4f;
                m.Wall(upper, run, (m.Far ? crown : high) - low, [], FrenchWall, t.Stone);
                for (int i = 0; i < count; i++) FrenchBlind(m, t, new Facade(upper.At(run * ((i + 0.5f) / count - 0.5f), 0), upper.Right), sill, 2.9f, high - low - sill - 1.3f, true, true);
                float top = low + aw * 0.45f;
                Vector3 a = new(side * (ha + 0.35f), low - 0.16f, 0), b = new(side * hn, top, 0), up = new(0, 0.16f, 0);
                Vector3 Z(Vector3 v, float z) => v with { Z = z };
                void Lay(KitMaterial mat, uint tint, Vector3 p, Vector3 q, Vector3 r, Vector3 u, Vector3 grain) { if (side > 0) m.Quad(mat, tint, p, q, r, u, grain); else m.Quad(mat, tint, u, r, q, p, grain); }
                Lay(cover, roofTint, Z(a + up, z1), Z(a + up, z0), Z(b + up, z0), Z(b + up, z1), b - a);
                Lay(block, t.Dressed, Z(a - up * 1.6f, z1), Z(a - up * 1.6f, z0), Z(a + up, z0), Z(a + up, z1), default);
                Lay(block, t.Dressed, Z(a - up * 1.6f, z0), Z(a - up * 1.6f, z1), Z(new Vector3(side * ha, low - 0.42f, 0), z1), Z(new Vector3(side * ha, low - 0.42f, 0), z0), default);
                if (!m.Far)
                {
                    // The gallery at the foot of the roof, and the band under the high windows.
                    m.Slab(upper, block, t.Dressed, -run / 2, run / 2, high - low - 0.65f, high - low + 0.55f, 0.55f);
                    m.Slab(upper, block, t.Dressed, -run / 2, run / 2, sill - 0.75f, sill - 0.5f, 0.2f);
                }
                for (int i = 0; i <= count; i++)
                {
                    // The transept and the towers stand where the first and last would be.
                    float z = z0 + step * i;
                    if (i == 0 && z0 < zChoir - 1 || z > zNave - 1 || MathF.Abs(z - zCross) < 0.1f || MathF.Abs(z - zChoir) < 0.1f) continue;
                    if (m.Far && i % 2 == (z0 < zChoir - 1 ? 0 : 1)) continue;
                    using (m.At(0, 0, z, side > 0 ? 0 : MathF.PI)) FrenchAbutment(m, t, hn, ha, low, high);
                }
            }
        }
        Hall(zCross, zNave, bays);
        Hall(zEnd, zChoir, choir);

        var main = new RoofPlan(nw, zEnd, zFront - 4.2f, crown, rise)
        {
            Material = cover, Tint = roofTint, Eave = 0.3f, VergeFront = 0, VergeBack = 0.05f, Thick = 0.2f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = t.Stone, EdgeTint = White
        };
        m.Roof(main);
        m.Wall(new Facade(new(0, 0, zFront - 4.25f), Vector3.UnitX), [new(-hn, high - 1), new(hn, high - 1), new(hn, crown), new(0, crown + rise), new(-hn, crown)], [], FrenchWall, t.Stone, false);
        if (!m.Far)
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -hn, hn, zEnd, zFront - 4.25f, high), zFront - 4.25f - zEnd, 0.41f, [], FrenchWall, t.Stone);
        if (m.Near)
        {
            // A gilded comb along the ridge.
            float y = crown + rise + 0.22f;
            for (float z = zEnd + 1; z < zFront - 5; z += 1.5f)
                if (z < zChoir + 0.5f || z > zCross - 0.5f) m.Lathe(KitMaterial.Plaster, FrenchGilt, 0, z, 3, [new(0.09f, y - 0.1f), new(0.01f, y + 0.85f)], false);
        }

        // ---- The transepts: a rose and a row of lancets in each, between stair turrets.
        using (m.At(0, 0, (zCross + zChoir) / 2, QuarterTurn))
        {
            float ht = cross / 2, tr = ht * (rise / hn), eye = cross * 0.60f;
            foreach (int s in (ReadOnlySpan<int>)[0, 2])
            {
                Facade f = Facade.Around(s, -ht, ht, -reach, reach);
                var holes = new List<Opening>
                {
                    new(0, 0, 2.4f, 4.4f, Head.Pointed, Fill.Door) { FrameMaterial = block, FrameTint = t.Dressed, Frame = 0.6f, Depth = 0.9f, Tint = t.Shutter, Landmark = true },
                    new(0, high - eye - 2.0f, eye, eye, Head.Circle) { FrameMaterial = block, FrameTint = t.Dressed, Frame = 0.45f, Depth = 0.6f, Uprights = 0, Levels = 0, Landmark = true },
                    new(0, high + tr * 0.22f, 2.0f, 2.0f, Head.Circle) { FrameMaterial = block, FrameTint = t.Dressed, Frame = 0.25f, Depth = 0.4f, Uprights = 0, Levels = 0 }
                };
                float ly = 6.8f, lh = high - eye - 3.6f - ly;
                for (int i = 0; i < 4; i++) holes.Add(Great((i - 1.5f) * cross * 0.185f, ly, 1.35f, lh));
                FrenchStoreys(m, t, f, cross, crown, tr, [6.2f, high - eye - 3.1f, high - 1.2f], holes);
                if (m.Near) FrenchRoseTracery(m, t, f, high - eye / 2 - 2.0f, eye, 0.6f, 8);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = k * ht, z = s == 0 ? reach - 0.2f : 0.2f - reach;
                    int n = m.Pick(8, 6, 4);
                    m.Lathe(block, t.Block, x, z, n, [new(1.25f, 0), new(1.1f, high + 2.5f)], false, 0.5f);
                    if (m.Near) m.Lathe(block, t.Dressed, x, z, n, [new(1.1f, high + 2.1f), new(1.3f, high + 2.3f), new(1.3f, high + 2.55f)], false, 0.5f);
                    m.Lathe(block, t.Dressed, x, z, n, [new(m.Near ? 1.3f : 1.1f, high + 2.5f), new(0.04f, high + 8.6f)], false, 0.5f);
                }
            }
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
                {
                Facade f = Facade.Around(s, -ht, ht, -reach, reach);
                m.Wall(f, 2 * reach, crown, [], FrenchWall, t.Stone);
                foreach (int k in (ReadOnlySpan<int>)[-1, 1]) FrenchBlind(m, t, new Facade(f.At(k * (reach - 2.9f), 0), f.Right), low + 1.5f, 2.2f, high - low - 3.4f, true);
            }
            m.Roof(main with { Span = cross, Back = -reach, Front = reach, WallTop = crown - 0.03f, Rise = tr, VergeFront = 0.02f, VergeBack = 0.02f });
        }

        // ---- The east end: a many-sided apse, a walk around it, and a wreath of chapels.
        {
            int sides = m.Pick(16, 12, 8);
            // Drawn a little larger, so that the flat sides of the polygon meet the straight walls.
            float flat = MathF.Cos(MathF.PI / sides), ring = (ha - 0.02f) / flat, apse = (hn - 0.02f) / flat, top = low, lean = aw * 0.45f;
            m.Lathe(FrenchWall, t.Stone, 0, zEnd, sides, [new(apse, low * 0.8f), new(apse, crown)], false, 0.5f);
            m.Lathe(cover, roofTint, 0, zEnd, sides, m.Far ? [new(apse, crown), new(0.05f, crown + rise)] : [new(apse - 0.1f, crown - 0.05f), new(apse + 0.32f, crown - 0.05f), new(apse + 0.32f, crown + 0.12f), new(0.05f, crown + rise + 0.2f)], true, 0.5f);
            m.Lathe(FrenchWall, t.Stone, 0, zEnd, sides, [new(ring, 0), new(ring, top)], false, 0.5f);
            m.Lathe(cover, roofTint, 0, zEnd, sides, m.Far ? [new(ring, top), new(hn - 0.1f, top + lean)] : [new(ring - 0.1f, top - 0.1f), new(ring + 0.35f, top - 0.1f), new(ring + 0.35f, top + 0.06f), new(hn - 0.1f, top + lean)], true, 0.5f);
            for (int i = -3; i <= 3; i++)
            {
                float a = MathF.PI + i * MathF.Tau / 16;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
                float sill = top + lean + 0.7f, h = high - sill - 1.3f;
                m.Anchor("window", new Vector3(0, sill + h / 2, zEnd) + way * (hn + 0.1f), way);
                if (m.Far || m.Middle && Math.Abs(i) == 3) continue;
                FrenchBlind(m, t, FrenchOn(0, zEnd, apse, sides, a), sill, 1.45f, h);
            }
            for (int i = -2; i <= 2; i++)
            {
                // A chapel to every second side, the middle one deeper than the rest.
                float a = MathF.PI + i * MathF.Tau / 9.4f, r = i == 0 ? 2.9f : 2.55f, h = low * 0.80f;
                Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a)), at = new Vector3(0, 0, zEnd) + way * (ha + (i == 0 ? 0.8f : 0.35f));
                int n = m.Pick(10, 8, 5);
                if (!m.Far || i % 2 == 0)
                {
                    m.Lathe(FrenchWall, t.Stone, at.X, at.Z, n, [new(r, 0), new(r, h)], false, 0.5f);
                    m.Lathe(cover, roofTint, at.X, at.Z, n, m.Far ? [new(r, h), new(0.05f, h + r * 1.7f)] : m.Middle ? [new(r - 0.1f, h - 0.02f), new(r + 0.28f, h - 0.02f), new(0.05f, h + r * 1.7f)] : [new(r - 0.1f, h - 0.05f), new(r + 0.28f, h - 0.05f), new(r + 0.28f, h + 0.08f), new(0.05f, h + r * 1.7f)], true, 0.5f);
                }
                if (i == 0) FrenchEpi(m, at.X, h + r * 1.7f, at.Z, 1.3f);
                foreach (int k in (ReadOnlySpan<int>)[-1, 0, 1])
                {
                    float b = a + k * MathF.Tau / 10;
                    Vector3 out2 = new(MathF.Sin(b), 0, MathF.Cos(b));
                    m.Anchor("window", at + out2 * (r + 0.1f) + Vector3.UnitY * (h / 2 + 0.6f), out2);
                    if (m.Far || m.Middle && k != 0) continue;
                    FrenchBlind(m, t, FrenchOn(at.X, at.Z, r, n, b), 2.0f, 0.95f, h - 3.0f);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                if (m.Far && i is not (1 or 4)) continue;
                float a = MathF.PI + (i - 2.5f) * MathF.Tau / 9.4f;
                using (m.At(0, 0, zEnd, a - MathF.PI / 2)) FrenchAbutment(m, t, hn, ha, low, high);
            }
        }

        // ---- The west front.
        float inner = hn - 0.35f, screen = high + 1.5f, gallery = high + 5.2f, rose = 8.2f, ry = high - rose - 0.6f, kings = ry - 4.4f;
        const float pw = 1.5f, stand = 1.9f;
        {
            var f = new Facade(new(0, 0, zFront - 0.3f), Vector3.UnitX);
            m.Wall(f, 2 * inner, screen, [new Opening(0, ry, rose, rose, Head.Circle) { FrameMaterial = block, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.7f, Uprights = 0, Levels = 0, Landmark = true }], FrenchWall, t.Stone);
            m.Wall(new Facade(new(0, screen - 3, zFront - 1.1f), -Vector3.UnitX), 2 * inner, 3, [], FrenchWall, t.Stone, false);
            m.Quad(block, t.Dressed, new(-inner, screen, zFront - 0.3f), new(inner, screen, zFront - 0.3f), new(inner, screen, zFront - 1.1f), new(-inner, screen, zFront - 1.1f));
            if (m.Near) FrenchRoseTracery(m, t, f, ry + rose / 2, rose, 0.7f, 12);
            FrenchKings(m, t, f, -inner + pw / 2, inner - pw / 2, kings, 3.0f, 7);
            FrenchPortal(m, t, 0, zFront - 0.3f, 2 * inner - pw, 5.0f, 9.0f, 8.0f, kings - 8.4f, 1.9f);
            // An open arcade joins the towers in front of the roof.
            int columns = m.Pick(7, 4, 0);
            float g0 = screen, g1 = gallery - 0.7f;
            for (int i = 0; i < columns; i++)
            {
                float x = 2 * inner * ((i + 0.5f) / columns - 0.5f);
                m.Lathe(block, t.Dressed, x, zFront - 0.7f, m.Pick(6, 4, 0), [new(0.17f, g0), new(0.17f, g1)]);
                if (m.Near && i + 1 < columns)
                    foreach (int k in (ReadOnlySpan<int>)[0, 1])
                    {
                        float half = inner / columns, c = x + half;
                        m.Beam(block, t.Dressed, new(c + (k == 0 ? -half : half), g1 - 0.75f, zFront - 0.7f + 0.004f * k), new(c, g1 + 0.05f, zFront - 0.7f + 0.004f * k), 0.3f, 0.16f, false);
                    }
            }
            m.Box(block, t.Dressed, new(-inner, g1, zFront - 1.05f), new(inner, gallery, zFront - 0.35f), Sides.Left | Sides.Right);
            if (m.Far) m.Both(FrenchWall, Times(t.Stone, 0.7f), new(-inner, g0, zFront - 0.7f), new(inner, g0, zFront - 0.7f), new(inner, g1, zFront - 0.7f), new(-inner, g1, zFront - 0.7f));
            // The leads between the screen and the gable of the nave.
            m.Quad(KitMaterial.Slate, Times(t.Slate, 0.8f), new(-inner - 0.4f, high - 0.9f, zFront - 1.12f), new(inner + 0.4f, high - 0.9f, zFront - 1.12f), new(inner + 0.4f, high - 0.9f, zFront - 4.4f), new(-inner - 0.4f, high - 0.9f, zFront - 4.4f));
        }
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            // At Chartres one tower was finished three hundred years after the other, and many never were.
            bool stump = look == 4 && side < 0, spire = look == 1 || look == 4 && side > 0;
            float cx = side * (inner + tw / 2), h2 = tw / 2, top = stump ? high + 5.5f : look == 1 && side < 0 ? tall - 2.5f : tall, belfry = high + 2.6f;
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, cx - h2, cx + h2, zFront - tw, zFront);
                var holes = new List<Opening>();
                bool outer = k == (side > 0 ? 1 : 3);
                if (k == 0 || outer)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1]) holes.Add(Great(s * tw * 0.165f, ry, 1.75f, rose) with { Uprights = 1, Landmark = k == 0 });
                if (outer) holes.Add(Great(0, 3.0f, 2.4f, 8.0f));
                if (!stump)
                    foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                        holes.Add(FrenchBells(s * tw * 0.175f, belfry + 1.2f, 1.7f, top - belfry - 3.4f, t) with { Frame = k == 0 || outer || !m.Near ? 0.24f : 0, Depth = 0.7f, Landmark = k == 0 || outer });
                FrenchStoreys(m, t, f, tw, top, 0, k == 0 || outer ? [kings - 0.35f, belfry - 0.4f, top - 0.9f] : [belfry - 0.4f, top - 0.9f], holes, k % 2 == 0);
                if (k == 0) FrenchKings(m, t, f, -h2 + pw / 2, h2 - pw / 2, kings, 3.0f, 5);
                if (m.Far || k == 2 || k != 0 && !outer) continue;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float x = s * (h2 - pw / 2 + (k == 0 && s == -side ? pw / 2 : 0));
                    FrenchShaft(m, f, block, t.Block, x, pw, stand, ry - 0.6f);
                    FrenchShaft(m, f, block, t.Block, x, pw * 0.8f, stand * 0.62f, belfry - 0.6f);
                    Vector3 p = f.At(x, 0, stand * 0.72f), q = f.At(x, 0, stand * 0.34f);
                    FrenchPinnacle(m, p.X, ry - 0.6f, p.Z, 0.55f, 5.6f, t.Dressed);
                    FrenchPinnacle(m, q.X, belfry - 0.6f, q.Z, 0.5f, 5.2f, t.Dressed);
                }
            }
            FrenchPortal(m, t, cx + side * 0.35f, zFront, tw - pw * 1.6f, 3.2f, 6.9f, 6.2f, kings - 7.4f, 1.6f);
            using (m.At(cx, top, zFront - h2))
            {
                float a = h2 + (m.Far ? 0 : 0.2f);
                m.Box(block, t.Dressed, new(-a, m.Far ? 0 : -0.35f, -a), new(a, m.Near ? 0.06f : 0.9f, a), m.Far ? Sides.Bottom : Sides.None);
                for (int k = 0; k < 4 && m.Near; k++) FrenchBalustrade(m, Facade.Around(k, -a, a, -a, a), -a + (k % 2 == 0 ? 0 : 0.27f), a - (k % 2 == 0 ? 0 : 0.27f), 0.06f, 1.3f, 0.22f, t.Dressed, 1.25f);
                // Turrets climb the corners of the bell stage and end in spikes.
                foreach (int px in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int pz in (ReadOnlySpan<int>)[-1, 1])
                    {
                        float inset = m.Far ? 0.62f : 0.15f, x = px * (h2 - inset), z = pz * (h2 - inset), r = 0.85f, from = belfry - top + 0.5f;
                        int n = m.Pick(6, 6, 4);
                        if (stump) { FrenchPinnacle(m, x, 0.06f, z, 0.5f, 3.6f, t.Dressed); continue; }
                        if (!m.Far) m.Lathe(block, t.Block, x, z, n, [new(0.05f, from - 1.2f), new(r, from), new(r, 1.6f)], false, 0.5f);
                        m.Lathe(block, t.Dressed, x, z, n, m.Far ? [new(r, 0), new(0.04f, 5.8f)] : [new(r, 1.6f), new(r + 0.15f, 1.75f), new(r * 0.86f, 2.1f), new(0.04f, 6.4f)], false, 0.5f);
                    }
                if (spire)
                {
                    // The stone spire of Chartres and Senlis, with gabled lights at its foot.
                    float tip = tw * (side > 0 ? 3.1f : 2.75f), r = h2 * 0.93f;
                    m.Lathe(block, t.Dressed, 0, 0, 8, m.Far ? [new(r, 0.5f), new(0.05f, tip)] : [new(r, 0.05f), new(r * 0.95f, 2.0f), new(r * 0.90f, 2.2f), new(0.05f, tip)], false, 0.5f);
                    if (!m.Far)
                        for (int i = 0; i < 4; i++)
                        {
                            float b = MathF.Tau * i / 4;
                            using var _ = m.At(MathF.Sin(b) * r * 0.94f, 0.06f, MathF.Cos(b) * r * 0.94f, b);
                            m.Gable(new Facade(Vector3.Zero, Vector3.UnitX), 2.1f, 3.6f, 3.0f, m.Near ? [FrenchBells(0, 0.6f, 0.9f, 3.0f, t) with { Frame = 0 }] : [], block, t.Dressed);
                            foreach (int s in (ReadOnlySpan<int>)[1, -1])
                            {
                                Vector3 e = new(s * 1.05f, 3.6f, 0), c = new(0, 6.6f, 0), run = new(0, 0, -2.6f), g = new(s * 1.05f, 0, 0);
                                if (s > 0) { m.Quad(block, t.Dressed, e, e + run, c + run, c); m.Quad(block, t.Block, g, g + run, e + run, e); }
                                else { m.Quad(block, t.Dressed, c, c + run, e + run, e); m.Quad(block, t.Block, e, e + run, g + run, g); }
                            }
                        }
                    FrenchCross(m, 0, tip, 0, 2.6f);
                }
                else FrenchComble(m, t, 0, 0, tw - 1.5f, tw - 1.5f, m.Near ? 0.35f : 0.9f, stump ? 5.5f : look == 2 ? 6.5f : 3.2f, true, 1.8f, false, 1);
                if (side > 0) m.Anchor("flag", new(0, spire ? tw * 3.1f + 0.5f : 9, 0), Vector3.UnitY);
            }
        }

        // ---- The needle over the crossing: lead on oak, two open stages, gilded to the tip.
        using (m.At(0, crown + rise, (zCross + zChoir) / 2))
        {
            float r = 1.75f, tip = high * Draw(rng, 0.92f, 1.12f);
            uint lead = cover == KitMaterial.Slate ? Times(roofTint, 0.95f) : roofTint;
            if (m.Far) m.Lathe(cover, lead, 0, 0, 6, [new(r, -2), new(r * 0.8f, 5), new(0.05f, tip)], false, 0.5f);
            else
            {
                m.Lathe(cover, lead, 0, 0, 8, [new(r * 1.25f, -2.4f), new(r * 1.2f, 0.5f), new(r, 1.0f), new(r, 4.4f), new(r * 1.18f, 4.6f), new(r * 0.72f, 5.2f), new(r * 0.68f, 8.0f), new(r * 0.86f, 8.2f), new(r * 0.5f, 8.9f), new(0.05f, tip)], false, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    float a = MathF.Tau * i / 8, b = a + MathF.PI / 8;
                    FrenchLouvre(m, t, FrenchOn(0, 0, r, 8, a), 1.5f, 0.75f, 2.7f, false);
                    if (!m.Near) continue;
                    FrenchLouvre(m, t, FrenchOn(0, 0, r * 0.7f, 8, a), 5.6f, 0.5f, 2.2f, false);
                    m.Lathe(KitMaterial.Plaster, FrenchGilt, MathF.Sin(b) * r * 1.12f, MathF.Cos(b) * r * 1.12f, 4, [new(0.14f, 4.4f), new(0.12f, 5.6f), new(0.02f, 7.6f)], false);
                }
            }
            FrenchEpi(m, 0, tip, 0, 2.4f);
            FrenchCross(m, 0, tip + 1.6f, 0, 2.4f);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(s * 3.4f, 3.2f, zFront + 1.9f), Vector3.UnitZ);
        m.Mesh.Footprint = new(16.6f, 42.2f);
        return m.Mesh;
    }

    /// <summary>
    /// A tall wall built storey by storey, with a moulding on every joint. Each storey is cut for its own
    /// openings only, which on a front with many of them takes half the triangles.
    /// </summary>
    /// <param name="rise">Of the gable on top of it, or 0.</param>
    /// <param name="past">Whether the mouldings reach round the corners, for the faces that meet others.</param>
    private static void FrenchStoreys(Mason m, in FrenchTown t, in Facade f, float w, float h, float rise, ReadOnlySpan<float> joints, List<Opening> holes, bool past = false)
    {
        float half = w / 2;
        // In the order the storeys are built in, or the lamps would change places with the level of detail.
        float[] cuts = joints.ToArray();
        holes = holes.OrderBy(o => cuts.Count(y => o.Y >= y)).ToList();
        if (!m.Near)
        {
            if (rise > 0) m.Gable(f, w, h, rise, holes, t.Face, t.Stone); else m.Wall(f, w, h, holes, t.Face, t.Stone, false);
        }
        else
            for (int k = 0; k <= joints.Length; k++)
            {
                bool last = k == joints.Length;
                float y0 = k == 0 ? 0 : joints[k - 1], y1 = last ? h : joints[k];
                var storey = new Facade(f.At(0, y0), f.Right);
                List<Opening> own = holes.Where(o => o.Y >= y0 && (last || o.Y < y1)).Select(o => o with { Y = o.Y - y0 }).ToList();
                if (last && rise > 0) m.Gable(storey, w, h - y0, rise, own, t.Face, t.Stone); else m.Wall(storey, w, y1 - y0, own, t.Face, t.Stone, last);
            }
        if (m.Far) return;
        float end = half + (past ? 0.2f : -0.004f);
        foreach (float y in joints)
            if (m.Near) m.Slab(f, KitMaterial.Ashlar, t.Dressed, -end, end, y - 0.14f, y + 0.2f, 0.2f);
            // Long enough to meet the one around the corner, or its back shows.
            else m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(-half - 0.05f, y - 0.14f, 0.05f), f.At(half + 0.05f, y - 0.14f, 0.05f), f.At(half + 0.05f, y + 0.2f, 0.05f), f.At(-half - 0.05f, y + 0.2f, 0.05f));
    }

    /// <summary>A square buttress against a wall, with a sloping top.</summary>
    private static void FrenchShaft(Mason m, in Facade f, KitMaterial wall, uint tint, float x, float w, float reach, float h)
    {
        float a = x - w / 2, b = x + w / 2, up = h + 0.7f;
        m.Quad(wall, tint, f.At(a, 0, reach), f.At(b, 0, reach), f.At(b, h, reach), f.At(a, h, reach));
        m.Quad(wall, tint, f.At(b, 0, reach), f.At(b, 0), f.At(b, h), f.At(b, h, reach));
        m.Quad(wall, tint, f.At(a, 0), f.At(a, 0, reach), f.At(a, h, reach), f.At(a, h));
        m.Quad(KitMaterial.Ashlar, tint, f.At(a, h, reach), f.At(b, h, reach), f.At(b, up), f.At(a, up));
        m.Poly(wall, tint, [f.At(b, h, reach), f.At(b, h), f.At(b, up)]);
        m.Poly(wall, tint, [f.At(a, h), f.At(a, h, reach), f.At(a, up)]);
    }

    /// <summary>The stone lace of a rose: an eye, spokes, and a ring of petals inside the rim.</summary>
    private static void FrenchRoseTracery(Mason m, in FrenchTown t, in Facade f, float cy, float d, float deep, int petals)
    {
        var g = new Facade(f.Origin - f.Out * (deep - 0.05f), f.Right);
        uint tint = t.Dressed;
        void Rod(float a, float ra, float b, float rb, float w, float p, bool flat = true) =>
            m.Bar(g, tint, MathF.Cos(a) * ra, cy + MathF.Sin(a) * ra, MathF.Cos(b) * rb, cy + MathF.Sin(b) * rb, w, flat ? 2 * p : p, false, KitMaterial.Ashlar, flat);
        for (int i = 0; i < petals; i++)
        {
            float a = MathF.Tau * i / petals, n = MathF.Tau * (i + 1) / petals, half = (a + n) / 2;
            Rod(a, d * 0.09f, a, d * 0.37f, 0.13f, 0.22f, false);
            Rod(a, d * 0.1f, n, d * 0.1f, 0.14f, 0.25f);
            // Each petal ends in a point against the rim.
            Rod(a, d * 0.37f, half, d * 0.47f, 0.12f, 0.19f);
            Rod(half, d * 0.47f, n, d * 0.37f, 0.12f, 0.17f);
            if (d > 7) Rod(a, d * 0.36f, a, d * 0.495f, 0.1f, 0.15f);
        }
    }

    /// <summary>The row of kings over the portals.</summary>
    private static void FrenchKings(Mason m, in FrenchTown t, in Facade f, float x0, float x1, float y, float h, int count)
    {
        if (m.Far) return;
        m.Quad(KitMaterial.Ashlar, Times(t.Block, 0.45f), f.At(x0, y, 0.03f), f.At(x1, y, 0.03f), f.At(x1, y + h, 0.03f), f.At(x0, y + h, 0.03f));
        m.Slab(f, KitMaterial.Ashlar, t.Dressed, x0, x1, y - 0.3f, y, 0.62f);
        m.Slab(f, KitMaterial.Ashlar, t.Dressed, x0, x1, y + h - 0.35f, y + h, 0.58f);
        float step = (x1 - x0) / count;
        for (int i = 0; i <= count; i++)
        {
            float x = x0 + step * i;
            if (m.Middle && i % 2 == 1) continue;
            float a = Math.Max(x0, x - 0.11f), b = Math.Min(x1, x + 0.11f);
            if (m.Middle) (a, b) = (Math.Max(x0, x - 0.22f), Math.Min(x1, x + 0.22f));
            m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(a, y, 0.5f), f.At(b, y, 0.5f), f.At(b, y + h - 0.35f, 0.5f), f.At(a, y + h - 0.35f, 0.5f));
            m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(b, y, 0.5f), f.At(b, y, 0.03f), f.At(b, y + h - 0.35f, 0.03f), f.At(b, y + h - 0.35f, 0.5f));
            m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(a, y, 0.03f), f.At(a, y, 0.5f), f.At(a, y + h - 0.35f, 0.5f), f.At(a, y + h - 0.35f, 0.03f));
            if (!m.Near || i == count) continue;
            Vector3 p = f.At(x + step / 2, y, 0.3f);
            FrenchFigure(m, p.X, y, p.Z, h * 0.74f, t.Dressed);
        }
    }

    /// <summary>A pointed window laid on a wall that has no hole: glass between two mullions and a hood.</summary>
    /// <param name="grand">With tracery and a moulded frame, for the big ones.</param>
    private static void FrenchBlind(Mason m, in FrenchTown t, in Facade f, float y, float w, float h, bool grand = false, bool landmark = false, Head head = Head.Pointed)
    {
        // The big ones light a hall, and are the only ones that hang their own lamp.
        if (grand) m.Anchor("window", f.At(0, y + h / 2, 0.02f), f.Out);
        if (m.Far && !landmark) return;
        var o = new Opening(0, y, w, h, head);
        Vector2[] edge = o.Outline(m.Pick(grand ? 4 : 2, 1, 1));
        var pane = new Vector3[edge.Length];
        for (int i = 0; i < edge.Length; i++) pane[i] = f.At(edge[i], 0.04f);
        m.Poly(KitMaterial.Glass, White, pane);
        if (!m.Near) return;
        float rim = grand ? 0.26f : 0.19f, proud = grand ? 0.24f : 0.17f;
        Vector2 middle = new(0, o.Spring);
        Vector2 Out(Vector2 p) => p.Y < o.Spring + 0.01f ? p + new Vector2(p.X > 0 ? rim : -rim, 0) : p + Vector2.Normalize(p - middle) * rim;
        for (int i = 1; i < edge.Length; i++)
        {
            // The frame stands off the wall, so the glass seems to lie deep in it.
            Vector2 a = edge[i], b = edge[(i + 1) % edge.Length];
            m.Quad(KitMaterial.Ashlar, t.Dressed, f.At(Out(a), 0.01f), f.At(Out(b), 0.01f), f.At(b, proud), f.At(a, proud));
            m.Quad(KitMaterial.Ashlar, Times(t.Dressed, 0.8f), f.At(a, proud), f.At(b, proud), f.At(b, 0.04f), f.At(a, 0.04f));
        }
        for (int i = 1; i <= (grand ? 2 : 1); i++)
        {
            float x = grand ? w * (i / 3f - 0.5f) : 0;
            m.Bar(f, t.Dressed, x, y, x, grand ? o.Spring + (o.Top - o.Spring) * 0.55f : y + h - 0.12f, 0.1f, 0.13f, false, KitMaterial.Ashlar, true);
        }
        if (grand) m.Bar(f, t.Dressed, -w / 2, o.Spring - 0.2f, w / 2, o.Spring - 0.2f, 0.1f, 0.12f, false, KitMaterial.Ashlar, true);
        m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 - rim, w / 2 + rim, y - 0.2f, y, proud + 0.05f);
    }
}
