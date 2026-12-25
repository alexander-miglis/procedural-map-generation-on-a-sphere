// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// The seat of a prince or a boyar: a terem, many houses grown together, each under a roof of its own.
public static partial class Architecture
{
    /// <summary>Roofs of a terem: a barrel to the front, two that cross, a tent, a square onion, a hipped roof, a plain gable.</summary>
    private enum SlavicTop { Barrel, Cross, Tent, Kub, Hip, Gable }

    /// <summary>One house of a terem: rooms of logs on a stone basement. X and Z are its middle.</summary>
    private readonly record struct SlavicKlet(float X, float Z, float W, float D, float Stone, float Logs, SlavicTop Roof, float Rise)
    {
        /// <summary>Sides, as bits (front 1, right 2, back 4, left 8), that lie inside a neighbour, and those that have no windows.</summary>
        public int Hidden { get; init; }
        public int Blind { get; init; }
        /// <summary>Whether the way in is through its front, at the height of the floor above the basement.</summary>
        public bool Entry { get; init; }

        /// <summary>The same house in a plan turned left for right.</summary>
        public SlavicKlet Turned(int side) => side > 0 ? this : this with { X = -X, Hidden = Swap(Hidden), Blind = Swap(Blind) };
        private static int Swap(int bits) => bits & 5 | (bits & 2) << 2 | (bits & 8) >> 2;
    }

    // ---- Parts of a terem -------------------------------------------------------------------------

    /// <summary>A roof like a square onion, four bellied sides that close to a point.</summary>
    private static void SlavicKub(Mason m, float x, float y, float z, float hx, float hz, float rise, SlavicSkin skin)
    {
        int steps = m.Pick(8, 4, 3), from = m.Mesh.Vertices.Count;
        Vector2[] curve = SlavicCurve(SlavicArch.Barrel, 2, rise, steps);
        for (int s = 0; s < 4; s++)
        {
            var p = new Vector3[2, steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = Math.Max(curve[i].X, 0.02f), w = (s % 2 == 0 ? hx : hz) * a, d = (s % 2 == 0 ? hz : hx) * a;
                Facade f = Facade.Around(s, x - hx, x + hx, z - hz, z + hz, y + curve[i].Y);
                float back = d - (s % 2 == 0 ? hz : hx);
                p[0, i] = f.At(-w, 0, back); p[1, i] = f.At(w, 0, back);
            }
            int first = m.Mesh.Vertices.Count;
            m.Sheet(skin.Material, skin.Tint, p);
            // The rows of shingles get shorter upwards, the shingles do not.
            List<KitVertex> all = m.Mesh.Vertices;
            Vector3 along = Vector3.Normalize(all[first + steps + 1].Position - all[first].Position);
            for (int i = first; i < all.Count; i++) all[i] = all[i] with { Uv = new(Vector3.Dot(all[i].Position, along), all[i].Uv.Y) };
        }
        if (skin.Gilt) SlavicSheen(m, from);
    }

    /// <summary>A gilded apple on a spike.</summary>
    private static void SlavicApple(Mason m, float x, float y, float z, float r)
    {
        if (m.Far) return;
        int from = m.Mesh.Vertices.Count, sides = m.Pick(8, 5, 0);
        m.Lathe(KitMaterial.Plaster, SlavicGoldTint, x, z, sides, m.Near ? [new(r * 0.5f, y - r), new(r * 0.3f, y), new(r, y + r * 0.9f), new(r * 0.75f, y + r * 1.7f), new(0.02f, y + r * 3.6f)] : [new(r * 0.4f, y - r), new(r, y + r), new(0.02f, y + r * 3.6f)], true);
        SlavicSheen(m, from);
    }

    /// <summary>The windows of a stone storey, each under a little keel, between strips and mouldings.</summary>
    /// <param name="cellar">Small deep windows only.</param>
    private static void SlavicChamber(Mason m, in Facade f, float w, float h, float bay, in SlavicCoat c, bool cellar, bool blind, bool corner, Opening? door = null)
    {
        int bays = Math.Max(1, (int)MathF.Round(w / bay));
        var light = new Opening(0, h * (cellar ? 0.36f : 0.30f), cellar ? 0.6f : 0.85f, h * (cellar ? 0.30f : 0.36f), Head.Round) { Frame = cellar ? 0.13f : 0.18f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.35f, Uprights = 0, Levels = cellar ? 1 : 2 };
        List<Opening> holes = blind ? [] : Row(bays, w * 0.97f, light);
        if (door is Opening d)
        {
            holes.RemoveAll(o => MathF.Abs(o.X - d.X) < (o.W + d.W) / 2 + 0.7f);
            holes.Add(d);
        }
        m.Wall(f, w, h, holes, c.Wall, c.Tint, !cellar);
        if (m.Far) return;
        SlavicCourse(m, f, w / 2, h - 0.3f, 0.3f, cellar ? 0.12f : 0.24f, c, corner);
        if (cellar) return;
        if (m.Near && !blind && f.Out.Z > -0.5f)
        {
            SlavicTeeth(m, f, -w / 2 + 0.4f, w / 2 - 0.4f, h - 0.68f, 0.36f, c.TrimWork, c.Trim);
            foreach (Opening o in holes)
                if (o.Fill == Fill.Glass) SlavicMould(m, f, SlavicLegs(SlavicCurve(SlavicArch.Keel, o.W + 0.62f, o.W * 0.5f + 0.62f, 3), o.X, o.Spring, o.Y - 0.1f), 0.14f, 0.14f, c.TrimWork, c.Trim, 0, 1);
        }
        foreach (int t in (ReadOnlySpan<int>)[-1, 1]) SlavicStrip(m, f, t * (w / 2 - 0.26f) - 0.25f, t * (w / 2 - 0.26f) + 0.25f, 0, h - 0.3f, 0.12f, c, t);
    }

    /// <summary>One house of the terem with its roof.</summary>
    private static void SlavicHouse(Mason m, SlavicKlet k, SlavicLook look, SlavicCoat c, SlavicSkin roof, uint field)
    {
        float hw = k.W / 2, hd = k.D / 2, top = k.Stone + k.Logs;
        look = look with { Roof = roof };
        using var at = m.At(k.X, 0, k.Z);
        if (k.Stone <= 1) m.Box(look.Base, look.BaseTint, new(-hw + 0.05f, 0, -hd + 0.05f), new(hw - 0.05f, k.Stone - 0.012f, hd - 0.05f));
        int storeys = Math.Max(1, (int)MathF.Round(k.Logs / 2.9f));
        float tier = k.Logs / storeys;
        for (int s = 0; s < 4; s++)
        {
            if ((k.Hidden >> s & 1) != 0) continue;
            bool blind = (k.Blind >> s & 1) != 0;
            float w = s % 2 == 0 ? k.W : k.D;
            var door = new Opening(0, 0, 1.25f, 2.1f, Head.Flat, Fill.Door) { Tint = Rgb(0.9f, 0.6f, 0.44f) };
            if (k.Stone > 1) SlavicChamber(m, Facade.Around(s, -hw, hw, -hd, hd), w, k.Stone, 3.1f, c, true, blind || k.Entry && s == 0, s % 2 == 0);
            if (k.Logs <= 0) continue;
            var holes = new List<Opening>();
            for (int i = 0; i < storeys && !blind; i++)
            {
                var glass = new Opening(0, i * tier + 0.95f, 0.8f, 1.2f) { Uprights = 1, Levels = 1 };
                bool first = i == 0 && s == 0 && (k.Entry || k.Stone < 1);
                if (i == 0 && (storeys > 2 || s == 2 && storeys > 1)) continue;
                int count = Math.Max(1, (int)((w - 0.6f) / (s == 2 ? 4.4f : s == 0 ? 2.1f : 3.8f)));
                if (first && count % 2 == 0) count++;
                List<Opening> row = Row(count, w * 0.95f, glass);
                if (first) row[count / 2] = door with { X = row[count / 2].X, Y = 0 };
                holes.AddRange(row);
            }
            Facade f = Facade.Around(s, -hw, hw, -hd, hd, k.Stone);
            SlavicLogs(m, f, w, k.Logs, holes, look with { Plain = s != 0 }, 3, s % 2 == 1);
            if (m.Far) continue;
            for (int i = 1; i < storeys && !blind; i++) m.Slab(f, SlavicPaintwork, look.Paint, -w / 2 + 0.24f, w / 2 - 0.24f, i * tier - 0.16f, i * tier + 0.02f, 0.08f, f.Right, -0.11f);
        }
        // The beams the logs lie on, painted, hide the change from stone to wood.
        if (!m.Far && k.Stone > 1 && k.Logs > 0) m.Box(SlavicPaintwork, look.Accent, new(-hw - 0.13f, k.Stone - 0.14f, -hd - 0.13f), new(hw + 0.13f, k.Stone + 0.04f, hd + 0.13f), Sides.None);

        var front = new Facade(new(0, 0, hd - 0.06f), Vector3.UnitX);
        switch (k.Roof)
        {
            case SlavicTop.Barrel:
                SlavicBarrelRoof(m, k.W, top, -hd, hd, k.Rise, SlavicArch.Barrel, look, field, k.W < 6, 0.55f);
                if (k.W >= 6)
                    for (int i = -1; i <= 1; i++) SlavicPane(m, front, i * hw * 0.40f, top + k.Rise * 0.07f, 0.75f, i == 0 ? 1.45f : 1.0f, look);
                if (k.Rise > 6) SlavicBalcony(m, new Facade(new(0, 0, hd - 0.02f), Vector3.UnitX), -hw * 0.62f, hw * 0.62f, top + 0.02f, 0.9f, 0, look);
                SlavicApple(m, 0, top + k.Rise, hd + 0.3f, 0.2f);
                break;
            case SlavicTop.Cross:
                SlavicBarrelRoof(m, k.W, top, -hd, hd, k.Rise, SlavicArch.Barrel, look, field, true, 0.5f);
                using (m.At(0, 0.02f, 0, QuarterTurn)) SlavicBarrelRoof(m, k.D, top, -hw, hw, k.Rise, SlavicArch.Barrel, look, field, true, 0.5f);
                for (int s = 0; s < 4; s++) SlavicApple(m, s % 2 == 0 ? 0 : (s - 2) * (hw + 0.3f), top + k.Rise, s % 2 == 0 ? (1 - s) * (hd + 0.3f) : 0, 0.2f);
                break;
            case SlavicTop.Tent:
            {
                // Four small barrels lead over from the wall to the tent.
                float tip = SlavicSpire(m, 0, top, 0, 4, hw, k.Rise, 0.55f, roof, hw * 0.36f, true);
                Flagpole(m, 0, tip - 0.1f, 0, 2.4f, look.Accent);
                break;
            }
            case SlavicTop.Kub:
                SlavicKub(m, 0, top, 0, hw, hd, k.Rise, roof);
                SlavicApple(m, 0, top + k.Rise - 0.15f, 0, 0.34f);
                break;
            case SlavicTop.Hip:
                if (k.W <= k.D) m.Hip(roof.Material, roof.Tint, k.W, k.D, top, k.Rise, 0.45f, 0.1f);
                else using (m.At(0, 0, 0, QuarterTurn)) m.Hip(roof.Material, roof.Tint, k.D, k.W, top, k.Rise, 0.45f, 0.1f);
                break;
            default:
                foreach (int s in (ReadOnlySpan<int>)[0, 2])
                {
                    Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                    f = new(f.At(0, 0, -0.09f), f.Right);
                    if (!m.Far) SlavicBoards(m, f, k.W, top, k.Rise, Times(look.Log, 0.9f));
                    if (s == 0) for (int i = -1; i <= 1; i++) SlavicPane(m, f, i * hw * 0.34f, top + 0.3f, 0.65f, i == 0 ? 1.2f : 0.8f, look);
                }
                m.Roof(new RoofPlan(k.W, -hd, hd, top, k.Rise) { Material = roof.Material, Tint = roof.Tint, EdgeTint = look.Paint, Thick = 0.1f, Eave = 0.45f, VergeFront = 0.6f, VergeBack = 0.4f, Along = 1, Up = 1, GableMaterial = KitMaterial.Planks, GableTint = Times(look.Log, 0.9f) });
                SlavicHorse(m, top + k.Rise + 0.12f, hd + 0.5f, 1, look.Log);
                break;
        }
    }

    /// <summary>
    /// The red porch: a stair outside the house, between parapets and under roofs of its own, from a tented
    /// porch in the court up to the rooms above the basement. It leads from +z to the wall at z.
    /// </summary>
    private static void SlavicStair(Mason m, float x, float z, float floor, float w, in SlavicLook look, in SlavicCoat c, SlavicSkin roof, bool barrel)
    {
        const float land = 2.5f, rail = 0.95f, thick = 0.24f, low = 0.3f, clear = 2.35f;
        SlavicCoat coat = c;
        float hw = w / 2, a = z + land, run = floor * 1.45f, b = a + run, end = b + 2.6f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float o = x + s * hw, i = o - s * thick;
            var f = new Facade(new(o, 0, 0), new(0, 0, -s));
            // In the facade's own x, which runs from the stair's foot to its head on the right and back on the left.
            float U(float at) => -s * at;
            void Face(float side, float[] at, float[] high, float foot0, float foot1, uint tint, bool outward)
            {
                Vector3 P(float zz, float y) => new(side, y, zz);
                Vector3[] q = [P(at[1], foot1), P(at[0], foot0), P(at[0], high[0]), P(at[1], high[1])];
                if (s > 0 == outward) Array.Reverse(q);
                m.Quad(coat.Wall, tint, q[0], q[1], q[2], q[3]);
            }
            var arch = new Opening((U(z) + U(a)) / 2, 0, 1.3f, floor * 0.66f, Head.Round, Fill.Dark) { Frame = 0.16f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.5f };
            float u0 = Math.Min(U(z), U(a)), u1 = Math.Max(U(z), U(a));
            m.Wall(f, [new(u0, 0), new(u1, 0), new(u1, floor + rail), new(u0, floor + rail)], m.Far ? [] : [arch], c.Wall, c.Tint, false);
            Face(o, [b, a], [low + rail, floor + rail], 0, 0, c.Tint, true);
            if (!m.Far)
            {
                Face(i, [b, a], [low + rail, floor + rail], 0, floor - 0.4f, Times(c.Tint, 0.9f), false);
                Face(i, [a, z], [floor + rail, floor + rail], floor, floor, Times(c.Tint, 0.9f), false);
            }
            // The coping.
            void Cap(float z0, float y0, float z1, float y1)
            {
                Vector3 p = new(o, y0, z0), q = new(o, y1, z1), r = new(i, y1, z1), t = new(i, y0, z0);
                if (s > 0) m.Quad(coat.TrimWork, coat.Trim, t, p, q, r); else m.Quad(coat.TrimWork, coat.Trim, p, t, r, q);
            }
            if (!m.Far)
            {
                Cap(b, low + rail, a, floor + rail);
                Cap(a, floor + rail, z, floor + rail);
            }
            if (!m.Far) m.Quad(c.Wall, c.Tint, new(Math.Min(o, i), 0, b), new(Math.Max(o, i), 0, b), new(Math.Max(o, i), low + rail, b), new(Math.Min(o, i), low + rail, b));
            if (m.Near)
            {
                // Sunk panels keep step with the stair.
                for (int k = 0; k < 3; k++)
                {
                    float t0 = (k + 0.15f) / 3, t1 = (k + 0.85f) / 3, za = b - run * t0, zb = b - run * t1, ya = low + (floor - low) * t0, yb = low + (floor - low) * t1, d = o + s * 0.02f;
                    Vector3[] q = [new(d, ya + 0.12f, za), new(d, yb + 0.12f, zb), new(d, yb + 0.72f, zb), new(d, ya + 0.72f, za)];
                    if (s < 0) Array.Reverse(q);
                    m.Quad(SlavicPaintwork, look.Accent, q[0], q[1], q[2], q[3]);
                }
            }
            float inner = o - s * thick / 2;
            SlavicPost(m, inner, z + 0.2f, floor + rail, clear - rail, 0.13f, look.Paint, true);
            SlavicPost(m, inner, a - 0.15f, floor + rail, clear - rail, 0.13f, look.Paint, true);
            SlavicPost(m, inner, (a + b) / 2, (low + floor) / 2 + rail, clear - rail, 0.13f, look.Paint, true);
            SlavicPost(m, inner, b - 0.15f, low + rail, clear - rail, 0.14f, look.Paint, true);
            SlavicPost(m, x + s * (hw - 0.05f), end - 0.18f, low, clear, 0.16f, look.Paint, true);
        }
        // Floors and steps between the parapets.
        float l = x - hw + thick, e = x + hw - thick;
        if (!m.Far) m.Quad(KitMaterial.Planks, look.Log, new(l, floor + 0.025f, a), new(e, floor + 0.025f, a), new(e, floor + 0.025f, z), new(l, floor + 0.025f, z), Vector3.UnitX);
        int steps = m.Pick(13, 5, 0);
        if (m.Far)
        {
            // Filled up to the parapets.
            m.Quad(c.Wall, Times(c.Tint, 0.8f), new(x - hw, low + rail, b), new(x + hw, low + rail, b), new(x + hw, floor + rail, a), new(x - hw, floor + rail, a), Vector3.UnitX);
            m.Quad(c.Wall, Times(c.Tint, 0.8f), new(x - hw, floor + rail, a), new(x + hw, floor + rail, a), new(x + hw, floor + rail, z), new(x - hw, floor + rail, z), Vector3.UnitX);
            m.Quad(c.Wall, Times(c.Tint, 0.8f), new(x - hw, low, b), new(x + hw, low, b), new(x + hw, low + rail, b), new(x - hw, low + rail, b), Vector3.UnitX);
        }
        for (int i = 0; i < steps; i++)
        {
            float z0 = b - run * i / steps, z1 = b - run * (i + 1) / steps, y0 = low + (floor - low) * i / steps, y1 = low + (floor - low) * (i + 1) / steps;
            m.Quad(KitMaterial.Ashlar, Rgb(0.9f, 0.88f, 0.86f), new(l, y0, z0), new(e, y0, z0), new(e, y1, z0), new(l, y1, z0), Vector3.UnitX);
            m.Quad(KitMaterial.Ashlar, White, new(l, y1, z0), new(e, y1, z0), new(e, y1, z1), new(l, y1, z1), Vector3.UnitX);
        }
        m.Box(KitMaterial.Ashlar, White, new(x - hw - 0.25f, 0, b), new(x + hw + 0.25f, low, end), Sides.Bottom | Sides.Back, Vector3.UnitX);
        if (m.Near) m.Box(KitMaterial.Ashlar, White, new(x - hw * 0.8f, 0, end), new(x + hw * 0.8f, low / 2, end + 0.35f), Sides.Bottom | Sides.Back, Vector3.UnitX);

        // The roof over the flight climbs with it, boarded below.
        float ro = hw + 0.3f, up = hw * 0.75f, ha = floor + clear, hb = low + clear;
        Vector3 R(float dx, float y, float zz) => new(x + dx, y, zz);
        m.Quad(roof.Material, roof.Tint, R(ro, hb, b), R(ro, ha, a), R(0, ha + up, a), R(0, hb + up, b), new(-1, up / ro, 0));
        m.Quad(roof.Material, roof.Tint, R(-ro, ha, a), R(-ro, hb, b), R(0, hb + up, b), R(0, ha + up, a), new(1, up / ro, 0));
        m.Poly(SlavicPaintwork, look.Accent, [R(-ro, hb, b), R(ro, hb, b), R(0, hb + up, b)]);
        m.Quad(SlavicPaintwork, look.Paint, R(-ro, ha, a), R(ro, ha, a), R(ro, hb, b), R(-ro, hb, b), Vector3.UnitX);

        // The landing before the door, under a barrel.
        using (m.At(x, 0, 0))
        {
            Vector2[] curve = SlavicCurve(SlavicArch.Barrel, w, hw * 1.35f, m.Pick(5, 3, 2));
            SlavicVault(m, curve, ha + 0.02f, z, a, m.Far ? 0 : 0.25f, 0, m.Far ? 0.001f : 0.09f, roof, SlavicPaintwork, look.Paint, true, true, false, true);
            SlavicField(m, new Facade(new(0, 0, a), Vector3.UnitX), 0, ha + 0.02f, curve, SlavicPaintwork, look.Accent);
            m.Box(SlavicPaintwork, look.Paint, new(-hw, ha - 0.16f, z), new(hw, ha + 0.02f, a + 0.02f), m.Far ? Sides.Back | Sides.Top | Sides.Left | Sides.Right : Sides.Back, Vector3.UnitX);
        }
        // The lower porch.
        float top = low + clear + 0.02f;
        m.Box(SlavicPaintwork, look.Paint, new(x - hw - 0.12f, top, b - 0.02f), new(x + hw + 0.12f, top + 0.24f, end), m.Far ? Sides.Top : Sides.None, Vector3.UnitX);
        using (m.At(x, 0, (b + end) / 2))
        {
            if (barrel) SlavicBarrelRoof(m, w + 0.2f, top + 0.24f, -(end - b) / 2, (end - b) / 2 - 0.05f, hw * 1.45f, SlavicArch.Barrel, look with { Roof = roof }, look.Accent, false, 0.25f);
            else
            {
                SlavicSpire(m, 0, top + 0.24f, 0, 4, (w + 0.1f) / 2, w * 1.35f, 0.3f, roof, 0, false);
                SlavicApple(m, 0, top + 0.2f + w * 1.35f, 0, 0.17f);
            }
        }
    }

    /// <summary>A fence of boards between posts, along x or along z.</summary>
    /// <param name="first">Whether a post stands at its lower end, and <paramref name="last"/> at its upper one.</param>
    private static void SlavicFence(Mason m, float x0, float z0, float x1, float z1, float h, in SlavicLook look, bool first = true, bool last = true)
    {
        const float t = 0.07f;
        bool across = MathF.Abs(x1 - x0) > MathF.Abs(z1 - z0);
        Vector3 min = new(Math.Min(x0, x1) - (across ? 0 : t), 0, Math.Min(z0, z1) - (across ? t : 0)), max = new(Math.Max(x0, x1) + (across ? 0 : t), h, Math.Max(z0, z1) + (across ? t : 0));
        uint boards = Times(look.Log, 0.9f);
        m.Box(KitMaterial.Planks, boards, min, max, Sides.Bottom, Vector3.UnitY);
        if (m.Far) return;
        float length = across ? max.X - min.X : max.Z - min.Z;
        int count = Math.Max(1, (int)MathF.Round(length / 4.3f));
        for (int i = first ? 0 : 1; i <= (last ? count : count - 1); i++)
        {
            float x = across ? min.X + length * i / count : x0, z = across ? z0 : min.Z + length * i / count;
            m.Block(KitMaterial.Timber, look.Log, x, 0, z, 0.26f, h + 0.25f, 0.26f, Sides.Bottom | (m.Near ? Sides.Top : Sides.None));
            if (m.Near) m.Taper(KitMaterial.Timber, look.Log, x, h + 0.25f, z, 0.26f, 0.26f, 0.02f, 0.02f, 0.22f, false);
        }
        if (!m.Near) return;
        // A little roof along the top keeps the ends of the boards dry.
        if (across) m.Box(SlavicPaintwork, look.Accent, new(min.X + 0.02f, h - 0.02f, z0 - 0.15f), new(max.X - 0.02f, h + 0.08f, z0 + 0.15f), Sides.None, Vector3.UnitX);
        else m.Box(SlavicPaintwork, look.Accent, new(x0 - 0.15f, h - 0.02f, min.Z + 0.02f), new(x0 + 0.15f, h + 0.08f, max.Z - 0.02f), Sides.None, Vector3.UnitZ);
    }

    /// <summary>The gate of a court: posts, a painted beam and a barrel roof, wide enough for a sledge.</summary>
    private static void SlavicYardGate(Mason m, float x, float z, in SlavicLook look, SlavicSkin roof)
    {
        const float half = 1.9f, h = 3.5f, d = 0.75f;
        using var at = m.At(x, 0, z);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Block(KitMaterial.Timber, look.Log, s * (half + 0.22f), 0, 0, 0.44f, h, 0.44f, Sides.Bottom | Sides.Top);
            if (m.Near) m.Box(KitMaterial.Planks, Times(look.Log, 0.85f), new(s > 0 ? half - 0.1f : -half, 0.1f, -1.95f), new(s > 0 ? half : -half + 0.1f, h - 0.4f, -0.23f), Sides.None, Vector3.UnitY);
        }
        m.Box(SlavicPaintwork, look.Paint, new(-half - 0.7f, h, -d), new(half + 0.7f, h + 0.3f, d), Sides.None, Vector3.UnitX);
        SlavicBarrelRoof(m, 2 * half + 1.0f, h + 0.3f, -d + 0.05f, d - 0.05f, 2.7f, SlavicArch.Barrel, look with { Roof = roof }, look.Accent, false, 0.25f);
        SlavicApple(m, 0, h + 3.0f, 0, 0.16f);
    }

    // ---- The palace -------------------------------------------------------------------------------

    /// <summary>
    /// A boyar's or a prince's palace round a court open to the street (+z): 0 and 3 a terem of logs grown
    /// room by room, 2 one built to a plan with twin towers, 1 and 4 stone chambers in terraces under a gilded roof.
    /// </summary>
    private static KitMesh SlavicPalace(int seed, int lod)
    {
        var rng = new Rng(seed * 1877 + 23);
        var m = new Mason("slavic palace", seed, lod);
        int style = seed % 5, side = Chance(rng, 0.5f) ? 1 : -1;
        SlavicLook look = SlavicPainted(rng);
        bool brick = style is 3 or 4;
        SlavicCoat c = SlavicChurchCoat(rng, brick);
        SlavicSkin green = new(KitMaterial.RoofTile, Rgb(0.42f, 0.84f, 0.62f)), red = new(KitMaterial.RoofTile, Rgb(1, 0.66f, 0.54f)), silver = new(KitMaterial.Planks, Rgb(0.90f, 0.93f, 0.98f)), blue = new(KitMaterial.Slate, Rgb(0.62f, 0.86f, 1));
        (SlavicSkin main, SlavicSkin other) = style switch { 0 => (green, silver), 1 => (SlavicGold, green), 2 => (silver, red), 3 => (red, green), _ => (green, blue) };
        look = look with { Thick = 0.56f, Paint = White, Accent = style switch { 0 => Rgb(0.70f, 0.22f, 0.16f), 1 => Rgb(0.66f, 0.24f, 0.18f), 2 => Rgb(0.22f, 0.42f, 0.74f), 3 => Rgb(0.20f, 0.46f, 0.36f), _ => Rgb(0.24f, 0.40f, 0.66f) } };
        c = c with { Trim = brick ? SlavicWhite : style == 1 ? Rgb(0.94f, 0.50f, 0.38f) : Rgb(1, 0.96f, 0.9f) };
        uint field = Chance(rng, 0.5f) ? Rgb(1, 0.95f, 0.86f) : Rgb(1, 0.84f, 0.56f);
        float gate;

        void House(SlavicKlet k, SlavicSkin roof) => SlavicHouse(m, k.Turned(side), look, c, roof, field);

        if (style is 0 or 3)
        {
            float wide = Draw(rng, 10.4f, 11.4f), high = Draw(rng, 8.8f, 9.8f);
            House(new(-2, -8.4f, wide, 11, 3.3f, 5.8f, SlavicTop.Barrel, wide * 0.70f) { Blind = 10, Entry = true }, main);
            House(new(-2 + wide / 2 + 3.6f, -9.5f, 7.6f, 7.6f, 3.4f, high, SlavicTop.Tent, Draw(rng, 10, 11.5f)) { Blind = 8 }, style == 0 ? main : other);
            House(new(-2 - wide / 2 - 4.2f, -9.1f, 9, 9, 3.2f, 3.6f, style == 0 ? SlavicTop.Kub : SlavicTop.Cross, style == 0 ? 7.6f : 6.4f) { Hidden = 2 }, other);
            House(new(-18.5f, 1.4f, 6.6f, 12.4f, 2.7f, 3.1f, SlavicTop.Barrel, 5.2f) { Blind = 4 }, main);
            House(new(18.6f, 2.6f, 6.4f, 9.6f, 0.4f, 3.2f, SlavicTop.Gable, 3.6f) { Blind = 6 }, style == 0 ? silver : other);
            Chimney(m, side * 18.6f, -0.5f, 3.6f, 8.2f, 0.9f, 0.9f, KitMaterial.Plaster, White);
            SlavicPrivate(m, side * (wide / 2 + 10.2f), -8.8f, 4.0f, 8.4f, c, main, style == 0);
            SlavicStair(m, side * -2f, -2.9f, 3.3f, 3.0f, look, c, style == 0 ? main : other, false);
            gate = side * 2.0f;
        }
        else if (style == 2)
        {
            House(new(0, -8, 12.4f, 12.4f, 3.6f, 5.6f, SlavicTop.Cross, 8.6f) { Entry = true, Blind = 10 }, main);
            for (int s = -1; s <= 1; s += 2)
            {
                SlavicKlet Pair(SlavicKlet k) => s > 0 ? k : k.Turned(-1);
                SlavicHouse(m, Pair(new(8.7f, -8.9f, 5.4f, 6.8f, 3.4f, 3.0f, SlavicTop.Hip, 2.6f) { Hidden = 10 }), look, c, other, field);
                SlavicHouse(m, Pair(new(15, -8.6f, 7.6f, 7.6f, 3.6f, 8.6f, SlavicTop.Tent, 10.5f) { Blind = 8 }), look, c, main, field);
                SlavicHouse(m, Pair(new(18.4f, 2.2f, 6.6f, 11.6f, 2.7f, 3.1f, SlavicTop.Barrel, 5.2f) { Blind = 4 }), look, c, other, field);
            }
            SlavicStair(m, 0, -1.8f, 3.6f, 3.4f, look, c, other, true);
            gate = 0;
        }
        else
        {
            SlavicTerraces(m, side * -1.5f, c, look, main, other, field);
            House(new(15.6f, -9.4f, 6.8f, 6.8f, 13.4f, 0, SlavicTop.Tent, 9.6f) { Blind = 8 }, other);
            House(new(18.6f, 2.4f, 6.6f, 11.4f, 2.7f, 3.1f, style == 1 ? SlavicTop.Barrel : SlavicTop.Hip, style == 1 ? 5.2f : 3.4f) { Blind = 4 }, other);
            SlavicPrivate(m, side * -18.4f, -8.6f, 3.9f, 8.4f, c, SlavicGold, true);
            SlavicStair(m, side * -1.5f, -2.2f, 3.2f, 3.2f, look, c, main.Gilt ? other : main, style == 1);
            gate = side * -4.5f;
        }

        // The court is shut off from the street by a fence with a gate.
        const float street = 15.2f;
        float left = side > 0 ? style is 1 or 4 ? -4.4f : 7.4f : style == 2 ? 8 : 7.2f, right = side > 0 ? style == 2 ? 8 : 7.2f : style is 1 or 4 ? -4.4f : 7.4f;
        SlavicFence(m, -21.6f, left, -21.6f, street - 0.15f, 2.3f, look, true, false);
        SlavicFence(m, 21.6f, right, 21.6f, street - 0.15f, 2.3f, look, true, false);
        SlavicFence(m, -21.67f, street, gate - 2.1f, street, 2.3f, look, true, false);
        SlavicFence(m, gate + 2.1f, street, 21.67f, street, 2.3f, look, false, true);
        SlavicYardGate(m, gate, street, look, main.Gilt ? other : main);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Anchor("torch", new(gate + s * 2.4f, 2.4f, street + 0.35f), Vector3.UnitZ);
        m.Mesh.Footprint = new(22.6f, 16);
        return m.Mesh;
    }

    /// <summary>The family's own church: a small white or brick cube with five domes, joined to the palace.</summary>
    private static void SlavicPrivate(Mason m, float x, float z, float half, float h, in SlavicCoat c, SlavicSkin skin, bool five)
    {
        SlavicCoat coat = c with { Dome = SlavicGold };
        SlavicCube(m, x - half, x + half, z - half, z + half, 0, h, [0.31f, 0.38f, 0.31f], [0.31f, 0.38f, 0.31f], SlavicArch.Keel, coat, false, false, 1, 1.4f);
        float r = half * 0.33f;
        SlavicTurret(m, x, h + 1.2f, z, r, r * 1.9f, 1.3f, SlavicHat.Onion, SlavicGold, coat, 6, false);
        if (five)
            foreach (int sx in (ReadOnlySpan<int>)[-1, 1])
                foreach (int sz in (ReadOnlySpan<int>)[-1, 1])
                    SlavicTurret(m, x + sx * half * 0.60f, h + 0.6f, z + sz * half * 0.60f, r * 0.58f, r * 1.35f, 0.7f, SlavicHat.Onion, skin.Gilt ? SlavicGold : skin, coat, 4, false);
        SlavicApse(m, x, z - half - 0.2f, half * 0.57f, h * 0.7f, 1, false, coat);
    }

    /// <summary>
    /// Stone chambers in terraces, every floor smaller than the one below and with a walk round it, a gilded
    /// or tiled roof on the last: the terem palace of the Kremlin.
    /// </summary>
    private static void SlavicTerraces(Mason m, float x, in SlavicCoat c, in SlavicLook look, SlavicSkin roof, SlavicSkin other, uint field)
    {
        ReadOnlySpan<Vector4> floors = [new(13.2f, 6.2f, 3.2f, 0), new(12.2f, 5.4f, 4.6f, 0), new(9.8f, 4.2f, 4.0f, 0), new(5.6f, 3.0f, 3.4f, 0)];
        const float zc = -8.4f;
        float y = 0;
        for (int i = 0; i < floors.Length; i++)
        {
            float hw = floors[i].X, hd = floors[i].Y, h = floors[i].Z;
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - hw, x + hw, zc - hd, zc + hd, y);
                Opening? door = s != 0 || i == 0 ? null : new Opening(0, 0.04f, 1.4f, 2.5f, Head.Round, Fill.Door) { Frame = 0.3f, FrameMaterial = c.TrimWork, FrameTint = c.Trim, Depth = 0.45f, Tint = Rgb(0.85f, 0.55f, 0.4f) };
                SlavicChamber(m, f, s % 2 == 0 ? 2 * hw : 2 * hd, h, i == 0 ? 3.4f : s == 2 ? 6.0f : s == 0 ? 3.1f : 4.2f, c, i == 0, i == 0 && s == 2, s % 2 == 0, door);
            }
            y += h;
            if (i == floors.Length - 1) break;
            m.Quad(KitMaterial.Ashlar, White, new(x - hw, y, zc + hd), new(x + hw, y, zc + hd), new(x + hw, y, zc - hd), new(x - hw, y, zc - hd));
            if (m.Far || i == 0) continue;
            // A low parapet of openwork round the walk.
            for (int s = 0; s < 4; s++)
            {
                Facade f = Facade.Around(s, x - hw, x + hw, zc - hd, zc + hd, y);
                float w = (s % 2 == 0 ? hw : hd - 0.2f);
                SlavicBar(m, f, c.Wall, c.Tint, -w, w, 0, 0.8f, -0.2f, 0);
                if (m.Near)
                {
                    SlavicBar(m, f, c.TrimWork, c.Trim, -w - (s % 2 == 0 ? 0.05f : -0.05f), w + (s % 2 == 0 ? 0.05f : -0.05f), 0.8f, 0.92f, -0.25f, 0.05f);
                    int n = (int)(2 * w / 0.9f);
                    for (int k = 0; k < n; k++)
                    {
                        float at = (k + 0.5f - n / 2f) * 2 * w / n;
                        m.Quad(SlavicPaintwork, look.Accent, f.At(at, 0.14f, 0.02f), f.At(at + 0.28f, 0.42f, 0.02f), f.At(at, 0.7f, 0.02f), f.At(at - 0.28f, 0.42f, 0.02f));
                    }
                }
            }
        }
        // A tall hipped roof, gilded in the pattern of a chequer, with a crest.
        float rx = floors[^1].X, rz = floors[^1].Y;
        int from = m.Mesh.Vertices.Count;
        using (m.At(x, 0, zc, QuarterTurn)) m.Hip(roof.Material, roof.Tint, 2 * rz, 2 * rx, y, 4.6f, 0.4f, 0.1f);
        if (roof.Gilt) SlavicSheen(m, from);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            SlavicApple(m, x + s * (rx - rz), y + 4.7f, zc, 0.24f);
            // Belvederes at the ends of the second walk, open to the court.
            if (!m.Far)
                using (m.At(x + s * 8.4f, 0, zc + 3.0f))
                {
                    float h = floors[0].Z + floors[1].Z + floors[2].Z;
                    foreach (int a in (ReadOnlySpan<int>)[-1, 1])
                        foreach (int b in (ReadOnlySpan<int>)[-1, 1]) SlavicPost(m, a * 0.8f, b * 0.8f, h, 2.3f, 0.13f, look.Paint, true);
                    m.Box(SlavicPaintwork, look.Paint, new(-1, h + 2.3f, -1), new(1, h + 2.5f, 1), Sides.None);
                    SlavicSpire(m, 0, h + 2.5f, 0, 4, 1.0f, 2.8f, 0.2f, other);
                }
        }
        Chimney(m, x + rx * 0.5f, zc - rz * 0.4f, y, y + 4.4f, 0.8f, 0.8f, KitMaterial.Plaster, White);
    }
}
