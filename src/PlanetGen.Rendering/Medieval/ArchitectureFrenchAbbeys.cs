// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The older, rounder churches of the French country, and the houses of monks and scholars.
public static partial class Architecture
{
    // ---- Parts ------------------------------------------------------------------------------------

    /// <summary>How a steeple ends.</summary>
    private enum FrenchHead { StoneSpire, Saddleback, Pavilion, Needle }

    /// <summary>A narrow window with a round head and deep, dressed sides.</summary>
    private static Opening FrenchRound(float x, float y, float w, float h, in FrenchTown t) => new(x, y, w, h, Head.Round)
    {
        FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.17f, Depth = 0.35f, Uprights = 0, Levels = 1
    };

    /// <summary>
    /// The body of a church: a nave under a steep roof, if wanted between two aisles under lean-to roofs,
    /// buttresses between the windows. Its long axis is z; the west front looks to +z.
    /// </summary>
    /// <param name="hn">Half the width of the nave, and ha that of nave and aisles together, or 0 for none.</param>
    /// <param name="front">The holes in its west wall; null if something else stands there.</param>
    private static void FrenchNave(Mason m, in FrenchTown t, float hn, float ha, float z0, float z1, float high, float low, float rise, int bays, bool pointed, List<Opening>? front, bool back = true)
    {
        float run = z1 - z0, mid = (z0 + z1) / 2;
        FrenchTown town = t;
        Opening Light(float x, float y, float w, float h) => pointed ? FrenchOgive(x, y, w * 1.25f, h, town, w > 0.8f ? 1 : 0) with { Frame = 0.17f } : FrenchRound(x, y, w, h, town);
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            int side = s == 1 ? 1 : -1;
            bool aisle = ha > 0;
            float wall = aisle ? ha : hn, h = aisle ? low : high, lean = aisle ? (ha - hn) * 0.62f : 0;
            Facade f = Facade.Around(s, -wall, wall, z0, z1);
            m.Wall(f, run, h, Row(bays, run, Light(0, h * 0.34f, 0.85f, h * 0.42f)), FrenchWall, t.Stone);
            if (!m.Far)
                for (int i = 0; i <= bays; i++)
                {
                    float x = Math.Clamp(run * (i / (float)bays - 0.5f), -run / 2 + 0.4f, run / 2 - 0.4f);
                    if (m.Middle && i % 2 == 1) continue;
                    FrenchShaft(m, f, KitMaterial.Ashlar, t.Block, x, 0.75f, aisle ? 0.55f : 0.7f, h * 0.78f);
                }
            if (!aisle) continue;
            Facade g = Facade.Around(s, -hn, hn, z0, z1, low + lean);
            m.Wall(g, run, high - low - lean, Row(bays, run, Light(0, 0.45f, 0.75f, Math.Max(0.9f, high - low - lean - 1.2f))), FrenchWall, t.Stone);
            // The roof of the aisle leans against the nave.
            float slope = lean / (ha - hn), e = m.Far ? 0 : 0.35f, drop = m.Far ? 0 : 0.1f;
            Vector3 P(float x, float y, float z) => new(side * x, y, z);
            void Face(KitMaterial mat, uint tint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 grain = default) { if (side > 0) m.Quad(mat, tint, a, b, c, d, grain); else m.Quad(mat, tint, d, c, b, a, grain); }
            Vector3 up = new(-side, slope, 0);
            Face(KitMaterial.Slate, t.Slate, P(ha + e, low - e * slope, z1), P(ha + e, low - e * slope, z0), P(hn, low + lean, z0), P(hn, low + lean, z1), up);
            if (!m.Far)
            {
                Face(KitMaterial.Slate, Times(t.Slate, 0.6f), P(ha + e, low - e * slope - drop, z1), P(ha + e, low - e * slope - drop, z0), P(ha + e, low - e * slope, z0), P(ha + e, low - e * slope, z1));
                Face(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), P(ha, low - e * slope - drop, z1), P(ha, low - e * slope - drop, z0), P(ha + e, low - e * slope - drop, z0), P(ha + e, low - e * slope - drop, z1));
            }
            foreach (int k in (ReadOnlySpan<int>)[1, -1])
            {
                float z = k > 0 ? z1 : z0;
                Vector3[] end = [P(hn, 0, z), P(ha, 0, z), P(ha, low, z), P(hn, low + lean, z)];
                Vector3[] tip = [P(ha, low - e * slope - drop, z), P(ha + e, low - e * slope - drop, z), P(ha + e, low - e * slope, z), P(ha, low, z)];
                if (side * k < 0) { Array.Reverse(end); Array.Reverse(tip); }
                m.Poly(FrenchWall, t.Stone, end);
                if (!m.Far) m.Poly(FrenchWall, t.Stone, tip);
            }
        }
        if (front != null) m.Gable(new Facade(new(0, 0, z1), Vector3.UnitX), 2 * hn, high, rise, front, FrenchWall, t.Stone);
        if (back) m.Gable(new Facade(new(0, 0, z0), -Vector3.UnitX), 2 * hn, high, rise, [], FrenchWall, t.Stone);
        if (!m.Far && hn > 0)
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
                if (m.Near) m.Slab(Facade.Around(s, -hn, hn, z0, z1), KitMaterial.Ashlar, t.Dressed, -run / 2, run / 2, high - 0.5f, high - 0.28f, 0.12f);
        using (m.At(0, 0, mid))
            m.Roof(new RoofPlan(2 * hn, -run / 2, run / 2, high, rise)
            {
                Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = t.Oak, Eave = 0.32f, VergeFront = front != null ? 0.12f : 0.02f, VergeBack = back ? 0.12f : 0.02f, Thick = 0.1f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = t.Stone
            });
    }

    /// <summary>A round east end: a drum with a cone against the gable, and windows that look to the sunrise.</summary>
    /// <param name="turn">The way it bulges out.</param>
    private static void FrenchApse(Mason m, in FrenchTown t, float x, float z, float r, float h, float rise, float turn, int lights, bool pointed)
    {
        // Few enough sides for a window to fit on one.
        int n = m.Pick(12, 10, 6);
        // The flat sides, not the corners, meet the walls of the choir.
        float lamp = r + 0.1f;
        r = (r + 0.02f) / MathF.Cos(MathF.PI / n);
        m.Lathe(FrenchWall, t.Stone, x, z, n, [new(r, 0), new(r, h)], true, 0.5f);
        if (m.Near) m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, n, [new(r - 0.01f, h - 0.4f), new(r + 0.14f, h - 0.2f), new(r + 0.14f, h + 0.01f)], true, 0.5f);
        FrenchHat(m, x, z, r, h, rise, t.Slate, n, true, 0.28f, 1.0f);
        for (int i = 0; i < lights; i++)
        {
            float a = turn + (i - (lights - 1) / 2f) * MathF.Tau / 8;
            Vector3 way = new(MathF.Sin(a), 0, MathF.Cos(a));
            m.Anchor("window", new Vector3(x, h * 0.55f, z) + way * lamp, way);
            FrenchBlind(m, t, FrenchOn(x, z, r, n, a), h * 0.32f, Math.Min(0.85f, r * 0.3f), h * 0.45f, false, false, pointed ? Head.Pointed : Head.Round);
        }
    }

    /// <summary>
    /// A square steeple: a plain shaft, a bell stage with coupled openings on all sides, and one of four
    /// heads. Returns the height of its tip.
    /// </summary>
    /// <param name="foot">Where it starts; anything below is inside the church.</param>
    /// <param name="bells">Height of the floor of the bell stage.</param>
    /// <param name="door">A door in its front.</param>
    private static float FrenchSteeple(Mason m, in FrenchTown t, float x, float z, float h2, float foot, float bells, float top, FrenchHead head, float rise, bool pointed, Opening? door = null, bool along = false, bool cross = true)
    {
        float w = 2 * h2, stage = top - bells;
        FrenchTown town = t;
        Head arch = pointed ? Head.Pointed : Head.Round;
        for (int s = 0; s < 4; s++)
        {
            Facade f = Facade.Around(s, x - h2, x + h2, z - h2, z + h2, foot);
            var holes = new List<Opening>();
            if (s == 0 && door is { } d) holes.Add(d);
            if (bells - foot > 6) holes.Add((pointed ? FrenchOgive(0, bells - foot - 3.4f, 0.8f, 2.0f, t, 0) : FrenchRound(0, bells - foot - 3.4f, 0.7f, 1.9f, t)) with { Fill = Fill.Dark, Uprights = 0, Levels = 0 });
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                holes.Add(FrenchBells(k * w * 0.205f, bells - foot + 0.6f, w * 0.24f, stage - 1.5f, t) with { Head = arch, Landmark = s < 2 });
            float[] joints = bells - foot > 9 ? [(bells - foot) * 0.5f, bells - foot] : [bells - foot];
            if (bells - foot < 0.5f) joints = [];
            FrenchStoreys(m, t, f, w, top - foot, 0, joints, holes, s % 2 == 0);
            if (m.Far) continue;
            foreach (int k in (ReadOnlySpan<int>)[-1, 1])
                // Flat shafts up the corners; they hold the thin walls of the bell stage together.
                if (m.Near && foot < 0.5f) FrenchShaft(m, f, KitMaterial.Ashlar, t.Block, k * (h2 - 0.45f), 0.8f, 0.5f, (bells - foot) * 0.86f);
        }
        FrenchGirdle(m, x - h2, x + h2, z - h2, z + h2, top - 0.3f, 0.32f, 0.26f, t.Dressed);
        float tip = top + rise;
        switch (head)
        {
            case FrenchHead.Saddleback:
            {
                using var _ = m.At(x, 0, z, along ? QuarterTurn : 0);
                if (!m.Far)
                    foreach (int k in (ReadOnlySpan<int>)[1, -1])
                    {
                        Vector3[] gable = [new(-k * h2, top, k * h2), new(k * h2, top, k * h2), new(0, top + rise, k * h2)];
                        m.Poly(FrenchWall, t.Stone, gable);
                        if (m.Near) FrenchLouvre(m, t, new Facade(new(0, top, k * h2), k * Vector3.UnitX), rise * 0.22f, 0.7f, 1.4f, false);
                    }
                m.Roof(new RoofPlan(w, -h2, h2, top, rise) { Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = t.Oak, Eave = 0.3f, VergeFront = 0.14f, VergeBack = 0.14f, Thick = 0.1f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = t.Stone });
                if (cross) FrenchCross(m, 0, tip, h2 - 0.2f, 1.4f);
                break;
            }
            case FrenchHead.Pavilion:
                FrenchComble(m, t, x, z, w, w, top, rise, true, 1.4f, false, 1);
                if (cross) FrenchCross(m, x, tip + 1.2f, z, 1.4f);
                break;
            default:
            {
                bool stone = head == FrenchHead.StoneSpire;
                float r = h2 / MathF.Cos(MathF.PI / 8), o = m.Near ? 0.26f : 0, lid = top + (m.Far ? 0 : 0.03f);
                m.Quad(KitMaterial.Ashlar, t.Dressed, new(x - h2 - o, lid, z + h2 + o), new(x + h2 + o, lid, z + h2 + o), new(x + h2 + o, lid, z - h2 - o), new(x - h2 - o, lid, z - h2 - o));
                if (stone)
                {
                    r *= 0.97f;
                    m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z, 8, m.Far ? [new(r, top), new(0.05f, tip)] : [new(r, top), new(r * 0.95f, top + 1.0f), new(r * 0.90f, top + 1.15f), new(0.05f, tip)], false, 0.5f);
                }
                else m.Lathe(KitMaterial.Slate, t.Slate, x, z, 8, m.Far ? [new(r, top), new(0.05f, tip)] : [new(r + 0.1f, top + 0.05f), new(r * 0.80f, top + rise * 0.10f), new(0.05f, tip)], false, 0.5f);
                foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                    foreach (int sz in (ReadOnlySpan<int>)[-1, 1]) FrenchPinnacle(m, x + sx * (h2 - 0.25f), top, z + sz * (h2 - 0.25f), 0.42f, rise * 0.33f, stone ? t.Dressed : t.Slate);
                for (int i = 0; i < 4 && !m.Far; i++)
                {
                    float a = i * QuarterTurn, back = h2 * (stone ? 0.80f : 0.72f);
                    FrenchPeep(m, stone ? t with { Slate = t.Dressed } : t, x + MathF.Sin(a) * back, top + rise * 0.13f, z + MathF.Cos(a) * back, a, rise / h2, h2 * 0.36f);
                }
                FrenchEpi(m, x, tip, z, 0.9f);
                if (cross) FrenchCross(m, x, tip + 0.6f, z, 1.6f);
                break;
            }
        }
        return tip;
    }

    // ---- The parish -----------------------------------------------------------------------------------

    /// <summary>
    /// A country church, as round-arched and thick-walled as the year 1100 left it: with a stone spire as
    /// in Saintonge, a saddleback tower as around Paris, an eight-sided tower over the crossing as in the
    /// Auvergne, or a tall needle of slate.
    /// </summary>
    private static KitMesh FrenchChurch(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french church", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        bool pointed = look >= 3, aisles = look is 0 or 2 or 4;
        float side = Chance(rng, 0.5f) ? 1 : -1, hn = aisles ? 3.0f : 3.7f, ha = aisles ? 5.3f : 0, high = aisles ? Draw(rng, 8.6f, 9.4f) : Draw(rng, 7.6f, 8.2f), low = 4.6f, rise = hn * 1.45f;
        Opening door = new(0, 0, 1.9f, 3.5f, pointed ? Head.Pointed : Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.55f, Depth = 0.8f, Tint = t.Shutter, Landmark = true };
        float tip, flagX = 0, flagZ;
        // The west tower stands before the nave and is its porch; the others keep a plain gable there.
        bool west = look is 0 or 3;
        float zf = west ? 8.4f : 13.2f, z0 = -7.5f;
        List<Opening>? front = west ? [] : [door, pointed ? new Opening(0, 5.0f, 2.6f, 2.6f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.3f, Depth = 0.45f, Uprights = 1, Levels = 1, Landmark = true } : FrenchRound(0, 5.0f, 0.9f, 2.3f, t)];
        if (!pointed && !west)
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) front!.Add(FrenchRound(s * 1.7f, 4.8f, 0.7f, 1.8f, t));
        FrenchNave(m, t, hn, ha, z0, zf, high, low, rise, west ? 4 : 5, pointed, front, true);
        if (west)
        {
            const float h2 = 2.75f;
            float zt = zf + h2 - 0.4f;
            tip = look == 0 ? FrenchSteeple(m, t, 0, zt, h2, 0, 12.0f, 17.5f, FrenchHead.StoneSpire, 9.5f, false, door) : FrenchSteeple(m, t, 0, zt, h2, 0, 11.5f, 16, FrenchHead.Needle, 15, true, door);
            flagZ = zt;
        }
        else if (look == 1)
        {
            // In the corner between nave and choir.
            float x = side * 3.6f;
            tip = FrenchSteeple(m, t, x, -7.2f, 2.3f, 0, 12.4f, 17.2f, FrenchHead.Saddleback, 4.6f, false, null, side > 0);
            flagX = x; flagZ = -7.2f;
        }
        else if (look == 2)
        {
            // A transept, and over the crossing two stages of an octagon.
            using (m.At(0, 0, -5.0f, QuarterTurn))
                FrenchNave(m, t, 2.9f, 0, -5.9f, 5.9f, high - 0.4f, 0, 4.1f, 1, false, [FrenchRound(0, 2.8f, 0.9f, 3.0f, t)], true);
            const float r = 2.85f;
            float from = high + 1.2f, up = high + 8.6f;
            m.Lathe(KitMaterial.Ashlar, t.Block, 0, -5.0f, 8, [new(r + 0.35f, from), new(r + 0.35f, from + 2.8f), new(r, from + 3.1f), new(r, up)], false, 0.5f);
            for (int i = 0; i < 8; i++) FrenchOculus(m, t, FrenchOn(0, -5.0f, r, 8, MathF.Tau * i / 8), from + 3.7f, 1.0f, up - from - 4.6f, i % 2 == 0);
            FrenchHat(m, 0, -5.0f, r, up, 5.6f, t.Slate, 8, false, 0.35f, 1.4f);
            tip = up + 5.6f + 0.8f; flagZ = -5.0f;
            FrenchCross(m, 0, tip, -5.0f, 1.6f);
        }
        else
        {
            // Flamboyant, with a flèche of lead and slate astride the ridge.
            float y = high + rise, z = -3;
            m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.95f), 0, z, 8, m.Far ? [new(1.05f, y - 1.4f), new(0.8f, y + 2.6f), new(0.05f, y + 13)] : [new(1.15f, y - 1.6f), new(1.05f, y + 0.4f), new(0.8f, y + 0.6f), new(0.8f, y + 2.7f), new(1.12f, y + 2.8f), new(0.05f, y + 13)], false, 0.5f);
            for (int i = 0; i < 8 && m.Near; i++) FrenchLouvre(m, t, FrenchOn(0, z, 0.8f, 8, MathF.Tau * i / 8), y + 0.95f, 0.4f, 1.5f, false);
            FrenchEpi(m, 0, y + 13, z, 1.2f);
            FrenchCross(m, 0, y + 13.8f, z, 1.5f);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                // Two stair turrets hold the front together.
                FrenchTour(m, t, s * (hn + 0.15f), zf - 0.2f, 0.95f, high + 1.2f, 3.8f, FrenchCrown.Plain, 8, 0.2f, false, 1.0f);
            }
            tip = y + 13; flagZ = z;
        }
        // The choir, lower than the nave, and its apse.
        float chancel = look == 1 ? 2.9f : hn - 0.25f;
        FrenchApse(m, t, 0, look == 2 ? -9.4f : -10.4f, chancel, high - 1.6f, chancel * 1.25f, MathF.PI, 3, pointed);
        {
            float ze = look == 2 ? -9.4f : -10.4f;
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, -chancel, chancel, ze, z0 + 0.5f), z0 + 0.5f - ze, high - 1.6f, [], FrenchWall, t.Stone);
            using (m.At(0, 0, (ze + z0 + 0.5f) / 2))
                m.Roof(new RoofPlan(2 * chancel, -(z0 + 0.5f - ze) / 2, (z0 + 0.5f - ze) / 2, high - 1.6f, chancel * 1.25f) { Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = t.Oak, Eave = 0.28f, VergeFront = 0.02f, VergeBack = 0.02f, Thick = 0.06f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = t.Stone });
        }
        if (!west && m.Near)
        {
            // A band across the front, and a row of blind arches in the gable.
            var f = new Facade(new(0, 0, zf), Vector3.UnitX);
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, -hn, hn, 4.2f, 4.42f, 0.16f);
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, -hn * 0.92f, hn * 0.92f, high - 0.1f, high + 0.12f, 0.14f);
            for (int i = -1; i < 2; i++) FrenchOculus(m, t, new Facade(f.At(i * 1.15f, 0), f.Right), high + 0.6f, 0.62f, i == 0 ? 2.0f : 1.3f, false);
        }
        Step(m, 0, west ? 13.5f : zf, 3.3f, t.Dressed);
        m.Anchor("flag", new(flagX, tip + 0.4f, flagZ), Vector3.UnitY);
        m.Anchor("torch", new(1.8f, 2.6f, (west ? 13.5f : zf) + 0.3f), Vector3.UnitZ);
        m.Mesh.Footprint = new(aisles ? 5.9f : 4.4f, 13.9f);
        return m.Mesh;
    }

    /// <summary>Slats under a round arch, laid on a side of an octagon.</summary>
    private static void FrenchOculus(Mason m, in FrenchTown t, in Facade f, float y, float w, float h, bool landmark)
    {
        if (m.Far && !landmark) return;
        var o = new Opening(0, y, w, h, Head.Round);
        Facade face = f;
        float proud = m.Near ? 0.09f : 0.035f;
        void Lay(Opening a, KitMaterial mat, uint tint, float p)
        {
            Vector2[] edge = a.Outline(m.Pick(4, 2, 1));
            var c = new Vector3[edge.Length];
            for (int i = 0; i < c.Length; i++) c[i] = face.At(edge[i], p);
            m.Poly(mat, tint, c);
        }
        if (m.Near)
        {
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, -w / 2 - 0.13f, w / 2 + 0.13f, y - 0.12f, o.Spring, 0.08f);
            Lay(o with { W = w + 0.26f, H = h + 0.13f }, KitMaterial.Ashlar, t.Dressed, 0.075f);
        }
        Lay(o, KitMaterial.Planks, Rgb(0.36f, 0.34f, 0.34f), proud);
        if (m.Near) m.Bar(f, t.Dressed, 0, y, 0, y + h - 0.1f, 0.1f, 0.16f, false, KitMaterial.Ashlar);
    }

    /// <summary>A chapel: one room and an apse, a bell in a gable or in a slate turret.</summary>
    private static KitMesh FrenchChapel(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french chapel", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 4;
        bool pointed = look is 1 or 3;
        float hn = Draw(rng, 2.55f, 2.8f), high = Draw(rng, 4.6f, 5.2f), rise = hn * (pointed ? 1.75f : 1.35f), z0 = -2.9f, z1 = 5.6f, y = high + rise;
        List<Opening> front =
        [
            new(0, 0, 1.3f, 2.6f, pointed ? Head.Pointed : Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.36f, Depth = 0.5f, Tint = t.Shutter, Landmark = true },
            new(0, high - 0.6f, 1.3f, 1.3f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.2f, Depth = 0.35f, Uprights = 1, Levels = 1 }
        ];
        FrenchNave(m, t, hn, 0, z0, z1, high, 0, rise, 3, pointed, front, true);
        FrenchApse(m, t, 0, z0, hn - 0.2f, high - 0.5f, hn * 1.3f, MathF.PI, 3, pointed);
        if (look is 0 or 2)
        {
            // A bell gable: the wall goes up past the roof with one or two arches in it.
            float w = look == 0 ? 1.7f : 2.7f, top = y + 1.9f, from = high + rise * (1 - w / 2 / hn) - 0.2f, z = z1 - 0.35f, half = w / 2;
            var arch = new Opening(0, y - from + 0.1f, 0.62f, 1.25f, Head.Round, Fill.Open) { Frame = 0, Depth = 0.7f };
            List<Opening> holes = look == 0 ? [arch] : [arch with { X = -0.6f }, arch with { X = 0.6f }];
            if (m.Far) holes = holes.Select(o => o with { Fill = Fill.Dark, Landmark = true }).ToList();
            m.Gable(new Facade(new(0, from, z + 0.4f), Vector3.UnitX), w, top - from, w * 0.42f, holes, KitMaterial.Ashlar, t.Dressed);
            m.Gable(new Facade(new(0, from, z - 0.3f), -Vector3.UnitX), w, top - from, w * 0.42f, holes.Select(o => o with { X = -o.X, Depth = 0 }).ToList(), KitMaterial.Ashlar, t.Dressed);
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3[] end = [new(s * half, from, z + 0.4f), new(s * half, from, z - 0.3f), new(s * half, top, z - 0.3f), new(s * half, top, z + 0.4f)];
                Vector3[] cap = [new(s * half, top, z + 0.4f), new(s * half, top, z - 0.3f), new(0, top + w * 0.42f, z - 0.3f), new(0, top + w * 0.42f, z + 0.4f)];
                if (s < 0) { Array.Reverse(end); Array.Reverse(cap); }
                m.Poly(KitMaterial.Ashlar, t.Dressed, end);
                m.Poly(KitMaterial.Ashlar, t.Dressed, cap);
                if (look == 0 && s < 0 || !m.Near) continue;
                float bx = look == 0 ? 0 : s * 0.6f;
                m.Lathe(KitMaterial.Iron, Rgb(1, 0.78f, 0.45f), bx, z + 0.05f, 7, [new(0.03f, y + 0.45f), new(0.24f, y + 0.45f), new(0.15f, y + 0.72f), new(0.13f, y + 0.9f), new(0.02f, y + 1.0f)]);
            }
            FrenchCross(m, 0, top + w * 0.42f, z + 0.05f, 1.3f);
            m.Anchor("flag", new(0, top + w * 0.42f + 0.3f, z), Vector3.UnitY);
        }
        else
        {
            float z = z1 - 1.6f, r = 0.75f, up = y + 2.1f;
            m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.95f), 0, z, look == 1 ? 8 : 4, m.Far ? [new(r, y - 1.2f), new(r, up), new(0.05f, up + 5.2f)] : [new(r + 0.14f, y - 1.3f), new(r, y + 0.3f), new(r, up), new(r + 0.3f, up + 0.05f), new(0.05f, up + 5.2f)], false, 0.5f);
            for (int i = 0; i < 4 && m.Near; i++) FrenchLouvre(m, t, FrenchOn(0, z, r, look == 1 ? 8 : 4, i * QuarterTurn), y + 0.65f, look == 1 ? 0.3f : 0.4f, 1.25f, false);
            FrenchEpi(m, 0, up + 5.2f, z, 0.9f);
            FrenchCross(m, 0, up + 5.8f, z, 1.0f);
            m.Anchor("flag", new(0, up + 5.6f, z), Vector3.UnitY);
        }
        Step(m, 0, z1, 2.2f, t.Dressed);
        m.Mesh.Footprint = new(hn + 0.7f, 5.9f);
        return m.Mesh;
    }

    // ---- The monks ------------------------------------------------------------------------------------

    /// <summary>
    /// One side of a cloister: an arcade on a low wall, a lean-to roof from it back to the building
    /// behind. Local x runs along it, the garth is at +z.
    /// </summary>
    /// <param name="deep">Width of the walk.</param>
    /// <param name="ends">Closed at both ends, rather than opening into the next walk.</param>
    private static void FrenchCloister(Mason m, in FrenchTown t, float x0, float x1, float z, float deep, bool pointed, bool ends)
    {
        float w = x1 - x0, cx = (x0 + x1) / 2, h = 3.3f, back = 4.9f, e = 0.3f, slope = (back - h) / deep;
        // The eaves of two walks cross in the corners of the garth.
        float under = h - e * slope - (ends ? 0.05f : 0.07f);
        int count = Math.Max(3, (int)MathF.Round(w / 2.9f));
        var f = new Facade(new(cx, 0, z), Vector3.UnitX);
        var arch = new Opening(0, 0.85f, w / count * 0.72f, 1.95f, pointed ? Head.Pointed : Head.Round, m.Near ? Fill.Open : Fill.Dark) { Frame = 0, Depth = 0.45f };
        m.Wall(f, w, h, m.Far ? [] : Row(count, w, arch), KitMaterial.Ashlar, t.Dressed);
        if (m.Far) m.Quad(KitMaterial.Iron, Rgb(0.4f, 0.37f, 0.35f), f.At(-w / 2 + 0.4f, 0.9f, 0.05f), f.At(w / 2 - 0.4f, 0.9f, 0.05f), f.At(w / 2 - 0.4f, 2.5f, 0.05f), f.At(-w / 2 + 0.4f, 2.5f, 0.05f));
        if (m.Near)
        {
            m.Wall(new Facade(new(cx, 0, z - 0.45f), -Vector3.UnitX), w, h, Row(count, w, arch with { Depth = 0 }), KitMaterial.Ashlar, Times(t.Dressed, 0.9f));
            m.Quad(KitMaterial.Cobble, t.Block, new(x0, 0.06f, z - 0.45f), new(x1, 0.06f, z - 0.45f), new(x1, 0.06f, z - deep), new(x0, 0.06f, z - deep));
            m.Quad(KitMaterial.Planks, Times(t.Oak, 0.7f), new(x0, h - 0.02f, z - deep), new(x1, h - 0.02f, z - deep), new(x1, h - 0.02f, z - 0.45f), new(x0, h - 0.02f, z - 0.45f));
            for (int i = 0; i < count; i++)
            {
                // A pair of columns divides every arch, as at Fontenay and Moissac.
                float x = x0 + w * (i + 0.5f) / count;
                m.Lathe(KitMaterial.Ashlar, t.Dressed, x, z - 0.22f, 4, [new(0.10f, 0.85f), new(0.10f, 2.0f), new(0.19f, 2.75f)], false, 0.5f);
            }
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            // Where two walks meet, only the space under the roof is closed.
            float x = s < 0 ? x0 : x1;
            Vector3[] end = ends ? [new(x, 0, z), new(x, 0, z - deep), new(x, back + 0.05f, z - deep), new(x, h, z)] : [new(x, h - 0.02f, z), new(x, h - 0.02f, z - deep), new(x, back + 0.05f, z - deep), new(x, h, z)];
            if (s < 0) Array.Reverse(end);
            m.Poly(KitMaterial.Ashlar, t.Block, end);
        }
        m.Quad(KitMaterial.Ashlar, t.Block, new(x1, 0, z - deep), new(x0, 0, z - deep), new(x0, back + 0.05f, z - deep), new(x1, back + 0.05f, z - deep));
        m.Quad(KitMaterial.Slate, t.Slate, new(x0, h - e * slope + 0.05f, z + e), new(x1, h - e * slope + 0.05f, z + e), new(x1, back + 0.05f, z - deep), new(x0, back + 0.05f, z - deep), new(0, slope, -1));
        if (m.Far) return;
        m.Quad(KitMaterial.Slate, Times(t.Slate, 0.6f), new(x0, under, z + e), new(x1, under, z + e), new(x1, h - e * slope + 0.05f, z + e), new(x0, h - e * slope + 0.05f, z + e));
        m.Quad(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), new(x0, under, z), new(x1, under, z), new(x1, under, z + e), new(x0, under, z + e));
    }

    /// <summary>
    /// An abbey after Cluny, Fontenay and Jumièges: a Romanesque church along one side, and beside it a
    /// cloister between the chapter house, the refectory and the guest range on the street.
    /// </summary>
    private static KitMesh FrenchAbbey(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french abbey", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        float side = look % 2 == 0 ? -1 : 1;
        bool pointed = look == 4;

        // ---- The church.
        const float hn = 3.9f, ha = 6.7f;
        float cx = side * 15.4f, high = Draw(rng, 12.5f, 13.5f), low = 6.4f, rise = 5.4f, zf = look is 0 or 3 ? 18.4f : 20.6f, zc = -9.0f, flag;
        using (m.At(cx, 0, 0))
        {
            Opening door = new(0, 0, 2.6f, 4.6f, pointed ? Head.Pointed : Head.Round, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.75f, Depth = 1.0f, Tint = t.Shutter, Landmark = true };
            List<Opening> front = [door];
            if (look == 1)
                // Cistercians want no towers and no roses: two rows of plain lights.
                for (int k = 0; k < 2; k++)
                    for (int i = -1; i < 2; i++) front.Add(FrenchRound(i * 2.1f, 6.2f + 3.4f * k, 0.95f, 2.5f, t) with { Landmark = true });
            else front.Add(new Opening(0, 7.0f, 3.4f, 3.4f, Head.Circle) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.4f, Depth = 0.5f, Uprights = 2, Levels = 2, Landmark = true });
            FrenchNave(m, t, hn, ha, zc - 0.4f, zf, high, low, rise, 6, pointed, front, true);
            // The transept.
            using (m.At(0, 0, zc, QuarterTurn))
                FrenchNave(m, t, 3.7f, 0, -8.4f, 8.4f, high - 0.3f, 0, 5.0f, 1, pointed, [(pointed ? FrenchOgive(0, 5.6f, 1.5f, 4.6f, t) : FrenchRound(0, 5.6f, 1.2f, 4.2f, t)) with { Landmark = true }], true);
            // The choir, its apse, and small apses on either side.
            float ze = -17.6f, down = high - 1.0f;
            foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, 0.2f - hn, hn - 0.2f, ze, zc), zc - ze, down, Row(2, zc - ze, FrenchRound(0, 5.5f, 0.9f, 3.4f, t)), FrenchWall, t.Stone);
            using (m.At(0, 0, (ze + zc) / 2))
                m.Roof(new RoofPlan(2 * hn - 0.4f, -(zc - ze) / 2, (zc - ze) / 2, down, 4.8f) { Material = KitMaterial.Slate, Tint = t.Slate, EdgeTint = t.Oak, Eave = 0.3f, VergeFront = 0.02f, VergeBack = 0.02f, Thick = 0.08f, Along = 1, Up = 1, GableMaterial = FrenchWall, GableTint = t.Stone });
            FrenchApse(m, t, 0, ze, hn - 0.26f, down, 4.8f, MathF.PI, 3, pointed);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) FrenchApse(m, t, s * 6.0f, zc - 3.6f, 2.0f, 5.6f, 2.8f, MathF.PI, 1, pointed);

            // ---- Its towers.
            float peak;
            if (look is 0 or 2)
            {
                // The octagon over the crossing at Cluny: two arcaded stages and a pyramid of slate.
                const float r = 3.6f;
                float from = high + 1.0f, up = high + 12.5f;
                m.Lathe(KitMaterial.Ashlar, t.Block, 0, zc, 8, m.Far ? [new(r + 0.4f, from), new(r, up)] : [new(r + 0.4f, from), new(r + 0.4f, from + 4.4f), new(r + 0.16f, from + 4.6f), new(r + 0.16f, from + 8.2f), new(r, from + 8.4f), new(r, up)], false, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    float a = MathF.Tau * i / 8;
                    if (!m.Far) FrenchOculus(m, t, FrenchOn(0, zc, r + 0.16f, 8, a), from + 5.0f, 1.3f, 2.7f, false);
                    FrenchOculus(m, t, FrenchOn(0, zc, m.Far ? r + 0.25f : r, 8, a), from + 8.7f, 1.3f, 2.4f, i % 2 == 0);
                }
                FrenchHat(m, 0, zc, r, up, look == 0 ? 9.5f : 6.5f, t.Slate, 8, false, 0.35f, 1.8f);
                peak = up + (look == 0 ? 9.5f : 6.5f);
                FrenchCross(m, 0, peak + 1.2f, zc, 2.0f);
            }
            else if (look == 4) peak = FrenchSteeple(m, t, 0, zc, 3.4f, high - 0.5f, high + 5.6f, high + 12, FrenchHead.Needle, 14, true);
            else
            {
                float y = high + rise;
                m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.95f), 0, zc, 8, m.Far ? [new(1.3f, y - 1.4f), new(0.95f, y + 3), new(0.05f, y + 11)] : [new(1.4f, y - 1.6f), new(1.3f, y + 0.4f), new(0.95f, y + 0.7f), new(0.95f, y + 3), new(1.3f, y + 3.1f), new(0.05f, y + 11)], false, 0.5f);
                for (int i = 0; i < 8 && m.Near; i++) FrenchLouvre(m, t, FrenchOn(0, zc, 0.95f, 8, MathF.Tau * i / 8), y + 1.0f, 0.45f, 1.7f, false);
                peak = y + 11;
                FrenchEpi(m, 0, peak, zc, 1.4f);
            }
            if (look is 0 or 3)
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                    FrenchSteeple(m, t, s * 5.0f, zf - 0.6f, 2.5f, 0, look == 0 ? 13.5f : 17, look == 0 ? 18.5f : 23, look == 0 ? FrenchHead.StoneSpire : FrenchHead.Pavilion, look == 0 ? 8.5f : 4.0f, false);
            flag = peak;
            m.Anchor("torch", new(2.4f, 3.2f, zf + 0.35f), Vector3.UnitZ);
        }
        m.Anchor("flag", new(cx, flag + 1.6f, zc), Vector3.UnitY);

        // ---- The cloister and the ranges around it. Drawn for a church on the left, and mirrored by hand.
        float x0 = -7.6f, x1 = 23.2f, g0 = -5.0f, g1 = 11.0f;
        (float A, float B) X(float a, float b) => side < 0 ? (a, b) : (-b, -a);
        int[] Sides4(int f, int r, int b, int l) => side < 0 ? [f, r, b, l] : [f, l, b, r];
        {
            // Chapter house and dormitory.
            var (a, b) = X(x0 + 0.3f, x1);
            FrenchBuild(m, t, new FrenchRange(a, b, g0 - 11.0f, g0 - 3.0f, 8.6f, 5.6f, true) { Floors = [4.6f], Bays = Sides4(5, 1, 4, 1), Dormers = [2, 0, 0, 0], Stacks = 1, Shown = 0 });
            // Refectory: one tall room.
            (a, b) = X(x1 - 8.0f, x1 + 0.4f);
            FrenchBuild(m, t, new FrenchRange(a, b, g0 - 3.0f, g1 + 3.0f, 8.0f, 5.8f, false) { Bays = Sides4(0, 3, 0, 4), Chapel = true });
            // Guests and the gate, on the street.
            (a, b) = X(x0 + 0.8f, x1 + 0.4f);
            var gate = new Opening(side < 0 ? -9.5f : 9.5f, 0, 3.0f, 3.9f, Head.Round, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.4f };
            FrenchBuild(m, t, new FrenchRange(a, b, g1 + 3.0f, g1 + 9.6f, 7.4f, 5.2f, true) { Floors = [4.4f], Bays = Sides4(5, 1, 0, 1), Dormers = [3, 0, 0, 0], Stacks = 1, Shown = 1, Gate = null });
            // A gatehouse of its own stands before it.
            float gx = side < 0 ? -1.2f : 1.2f;
            FrenchComble(m, t, gx, g1 + 9.6f, 5.0f, 4.4f, 9.2f, 5.6f, true, 1.5f, false, 0.8f);
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, gx - 2.5f, gx + 2.5f, g1 + 7.4f, g1 + 11.8f);
                float wide = s % 2 == 0 ? 5.0f : 4.4f;
                List<Opening> holes = s == 0 ? [gate with { X = 0, Fill = Fill.Door, Tint = t.Oak, Depth = 0.7f, Landmark = true }, FrenchRound(-0.75f, 5.8f, 0.9f, 2.0f, t), FrenchRound(0.75f, 5.8f, 0.9f, 2.0f, t)] : [];
                m.Wall(f, wide, 9.2f, holes, KitMaterial.Ashlar, t.Block);
            }
            m.Anchor("torch", new(gx + 2.1f, 2.9f, g1 + 12.1f), Vector3.UnitZ);
            // A garden wall shuts the gap between the church and the guests.
            (a, b) = X(-8.8f, x0 + 1.0f);
            m.Box(KitMaterial.Ashlar, t.Block, new(a, 0, g1 + 7.4f), new(b, 4.4f, g1 + 8.0f), Sides.Bottom | Sides.Left | Sides.Right);
        }
        {
            var (a, b) = X(-8.66f, x1 - 8.0f);
            float mx = (a + b) / 2, mz = (g0 + g1) / 2, hx = (b - a) / 2 - 3.0f, hz = (g1 - g0) / 2;
            for (int s = 0; s < 4; s++)
            {
                // Each walk is drawn in a place turned towards the garden.
                float along = s % 2 == 0 ? hx : hz, reach = s % 2 == 0 ? hz : hx;
                using var _ = m.At(mx, 0, mz, s * QuarterTurn);
                FrenchCloister(m, t, -along - (s % 2 == 0 ? 3.0f : 0), along + (s % 2 == 0 ? 3.0f : 0), -reach, 3.0f, pointed, s % 2 == 0);
            }
            m.Quad(KitMaterial.Straw, Rgb(0.42f, 0.62f, 0.26f), new(mx - hx, 0.04f, mz + hz), new(mx + hx, 0.04f, mz + hz), new(mx + hx, 0.04f, mz - hz), new(mx - hx, 0.04f, mz - hz));
            if (!m.Far)
            {
                // Two gravel paths and the fountain where they cross.
                m.Quad(KitMaterial.Cobble, t.Block, new(mx - hx, 0.07f, mz + 0.8f), new(mx + hx, 0.07f, mz + 0.8f), new(mx + hx, 0.07f, mz - 0.8f), new(mx - hx, 0.07f, mz - 0.8f));
                m.Quad(KitMaterial.Cobble, t.Block, new(mx - 0.8f, 0.08f, mz + hz), new(mx + 0.8f, 0.08f, mz + hz), new(mx + 0.8f, 0.08f, mz - hz), new(mx - 0.8f, 0.08f, mz - hz));
                m.Lathe(KitMaterial.Ashlar, t.Dressed, mx, mz, 6, m.Near ? [new(1.7f, 0.05f), new(1.7f, 0.8f), new(1.45f, 0.8f), new(1.45f, 0.35f), new(0.3f, 0.35f), new(0.22f, 1.6f), new(0.8f, 1.8f), new(0.8f, 1.95f), new(0.1f, 1.9f), new(0.02f, 2.6f)] : [new(1.7f, 0.05f), new(1.7f, 0.8f), new(0.3f, 0.6f), new(0.05f, 2.4f)], false, 0.5f);
            }
        }
        m.Mesh.Footprint = new(24, 23);
        return m.Mesh;
    }

    // ---- The scholars -----------------------------------------------------------------------------------

    /// <summary>
    /// A college of the university of Paris: ranges of rooms around a court, a hall with great windows
    /// across the back, a chapel with a needle along one side, stairs in turrets, a gate to the street.
    /// </summary>
    private static KitMesh FrenchCollege(int seed, int lod)
    {
        var rng = new Rng(seed);
        var m = new Mason("french college", seed, lod);
        FrenchTown t = FrenchTown.Of(seed);
        int look = (seed & 0xFFFF) % 5;
        float side = look % 2 == 0 ? 1 : -1, hx = 18.4f, front = 17.2f, back = -17.4f, rooms = Draw(rng, 8.2f, 9.0f), hall = rooms + (look == 3 ? 3.6f : 1.2f);
        // The chapel may lie along the court, or with its great window to the street.
        bool street = look is 1 or 4;
        (float A, float B) X(float a, float b) => side > 0 ? (a, b) : (-b, -a);
        var gate = new Opening(0, 0, 3.2f, 4.2f, Head.Pointed, Fill.Open) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.45f };

        // The hall across the back.
        FrenchBuild(m, t, new FrenchRange(-hx, hx, back, back + 8.6f, hall, 8.2f, true) { Floors = look == 3 ? [4.4f, 8.2f] : [4.4f], Bays = [8, 1, 7, 1], Dormers = [look == 3 ? 5 : 4, 0, 4, 0], Stacks = 4, Shown = 1, Arcade = 0 });
        // Rooms along one side.
        var (a, b) = X(-hx + 0.03f, -hx + 7.4f);
        FrenchBuild(m, t, new FrenchRange(a, b, back + 8.6f, front - 7.6f, rooms - 0.07f, 6.8f, false) { Floors = [4.2f], Bays = [0, 4, 0, 4], Dormers = [0, 3, 0, 3], Stacks = 2, Shown = side > 0 ? 2 : 8 });
        // The gate range on the street, shorter where the chapel comes forward.
        (a, b) = X(-hx, street ? hx - 9.0f : hx);
        float gx = (a + b) / 2;
        FrenchBuild(m, t, new FrenchRange(a, b, front - 7.6f, front, rooms, 6.8f, true) { Floors = [4.9f], Bays = [street ? 5 : 7, 1, street ? 5 : 7, 1], Dormers = [street ? 4 : 4, 0, 3, 0], Stacks = 3, Shown = 1, Gate = gate });
        {
            // The chapel.
            float cx = side * (hx - 4.5f), z0 = back + 8.6f, z1 = street ? front + 0.4f : front - 7.6f, high = rooms + 2.6f, rise = 8.0f, mid = (z0 + z1) / 2;
            using (m.At(cx, 0, 0))
            {
                List<Opening>? west = street ? [new Opening(0, 0, 1.9f, 3.6f, Head.Pointed, Fill.Door) { FrameMaterial = KitMaterial.Ashlar, FrameTint = t.Dressed, Frame = 0.5f, Depth = 0.7f, Tint = t.Shutter, Landmark = true }, FrenchOgive(0, 5.2f, 3.4f, 6.6f, t, 3) with { Landmark = true, Frame = 0.3f }] : [];
                FrenchNave(m, t, 4.1f, 0, z0, z1, high, 0, rise, street ? 5 : 4, true, west, true);
            }
            float y = high + rise, zf = mid + (street ? 4 : 0);
            m.Lathe(KitMaterial.Slate, Times(t.Slate, 0.95f), cx, zf, 8, m.Far ? [new(1.1f, y - 1.2f), new(0.85f, y + 2.6f), new(0.05f, y + 11)] : [new(1.25f, y - 1.4f), new(1.1f, y + 0.4f), new(0.85f, y + 0.6f), new(0.85f, y + 2.6f), new(1.15f, y + 2.7f), new(0.05f, y + 11)], false, 0.5f);
            for (int i = 0; i < 8 && m.Near; i++) FrenchLouvre(m, t, FrenchOn(cx, zf, 0.85f, 8, MathF.Tau * i / 8), y + 0.95f, 0.42f, 1.4f, false);
            FrenchEpi(m, cx, y + 11, zf, 1.3f);
            FrenchCross(m, cx, y + 12, zf, 1.4f);
        }
        // The gatehouse: two hung turrets, the founder's arms.
        float gatehouse = rooms + 3.2f;
        for (int s = 0; s < 4; s++)
        {
            if (s == 2) continue;
            Facade f = Facade.Around(s, gx - 3.0f, gx + 3.0f, front - 0.8f, front + 0.5f);
            List<Opening> holes = s == 0 ? [m.Far ? gate with { Fill = Fill.Dark, Landmark = true } : gate with { Depth = 0.5f, W = 3.14f, H = 4.15f }, FrenchCroisee(0, 5.9f, 1.8f, 2.7f, t)] : [];
            m.Wall(f, s == 0 ? 6.0f : 1.3f, gatehouse, holes, FrenchWall, t.Stone);
        }
        m.Wall(new Facade(new(gx, rooms - 1, front - 0.8f), -Vector3.UnitX), 6.0f, gatehouse - rooms + 1, [], FrenchWall, t.Stone);
        FrenchComble(m, t, gx, front - 1.6f, 6.0f, 4.2f, gatehouse, 6.0f, true, 1.7f, true, 0.7f);
        m.Wall(new Facade(new(gx, rooms + 1, front - 3.7f), -Vector3.UnitX), 6.0f, gatehouse - rooms - 1, [], FrenchWall, t.Stone);
        foreach (int s in (ReadOnlySpan<int>)[1, 3]) m.Wall(Facade.Around(s, gx - 3.0f, gx + 3.0f, front - 3.7f, front - 0.8f, rooms - 0.6f), 2.9f, gatehouse - rooms + 0.6f, [], FrenchWall, t.Stone);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            int n = m.Pick(10, 8, 5);
            float x = gx + s * 3.0f, z = front + 0.5f, up = gatehouse + 1.4f;
            m.Lathe(FrenchWall, t.Stone, x, z, n, m.Far ? [new(0.05f, 4.6f), new(0.95f, 6.0f), new(0.95f, up)] : [new(0.05f, 4.4f), new(0.6f, 5.2f), new(0.95f, 6.0f), new(0.95f, up)], true, 0.5f);
            FrenchHat(m, x, z, 0.95f, up, 4.6f, t.Slate, n, true, 0.26f, 1.2f);
            FrenchTowerLight(m, t, x, z, 0.95f, n, 0, 7.4f, 0.42f, 1.5f);
            m.Anchor("torch", new(gx + s * 2.2f, 2.9f, front + 0.85f), Vector3.UnitZ);
        }
        m.Anchor("door", new(gx, 0, front + 0.5f), Vector3.UnitZ);
        if (m.Near)
        {
            var f = new Facade(new(gx, 0, front + 0.5f), Vector3.UnitX);
            m.Slab(f, KitMaterial.Ashlar, t.Dressed, -0.55f, 0.55f, 4.75f, 5.7f, 0.14f);
            m.Slab(f, KitMaterial.Cloth, t.Banner, -0.38f, 0.38f, 4.85f, 5.6f, 0.2f, default, 0.13f);
        }
        Flagpole(m, gx, gatehouse + 7.4f, front - 1.6f, 2.0f, t.Oak);

        // The court: paving, turrets with the stairs in the corners, a mulberry tree's worth of shade left to the renderer.
        float c0 = back + 8.6f, c1 = front - 7.6f, x0 = side > 0 ? -hx + 7.4f : -hx + 8.6f, x1 = side > 0 ? hx - 8.6f : hx - 7.4f;
        m.Quad(KitMaterial.Cobble, Times(t.Block, 0.95f), new(x0, 0.05f, c1), new(x1, 0.05f, c1), new(x1, 0.05f, c0), new(x0, 0.05f, c0));
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            if (s > 0 && look == 2) continue;
            float r = 1.75f, x = s < 0 ? x0 + 1.0f : x1 - 1.4f, up = hall + 2.6f;
            FrenchTour(m, t, x, c0 + 0.9f, r, up, 6.4f, FrenchCrown.Plain, 8, 0.15f, false, 1.6f);
            int n = FrenchSides(m, 8);
            for (int i = 0; i < 4; i++) FrenchTowerLight(m, t, x, c0 + 0.9f, r, n, -s * MathF.PI / 4 * (i % 2), 2.0f + i * (up - 4.0f) / 4, 0.7f, 1.6f);
            FrenchFootDoor(m, t, x, c0 + 0.9f, r, 0.15f, n, 0, 0.9f, 1.75f);
        }
        if (m.Near)
        {
            float wx = (x0 + x1) / 2;
            m.Lathe(KitMaterial.Ashlar, t.Dressed, wx, 0.5f, 8, [new(1.05f, 0.05f), new(1.05f, 1.0f), new(0.8f, 1.0f), new(0.8f, 0.3f), new(0.04f, 0.3f)], false, 0.5f);
            foreach (int k in (ReadOnlySpan<int>)[-1, 1]) m.Block(KitMaterial.Timber, t.Oak, wx + k * 0.92f, 1.0f, 0.5f, 0.15f, 1.4f, 0.15f);
            m.Lathe(KitMaterial.Slate, t.Slate, wx, 0.5f, 8, [new(0.05f, 2.35f), new(1.3f, 2.35f), new(1.3f, 2.43f), new(0.04f, 4.0f)], false, 0.5f);
        }
        m.Mesh.Footprint = new(18.9f, 17.9f);
        return m.Mesh;
    }
}
