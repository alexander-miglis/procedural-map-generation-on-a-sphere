// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

// What the Slavs build of logs: izbas, town houses, farms.
public static partial class Architecture
{
    // ---- Logs -------------------------------------------------------------------------------------

    /// <summary>The colours of a log house: the logs, the carved frames, what sets them off, the foot and the roof.</summary>
    private readonly record struct SlavicLook(uint Log, uint Paint, uint Accent, KitMaterial Base, uint BaseTint, SlavicSkin Roof)
    {
        /// <summary>Thickness of the logs. A palace takes the mightiest pines.</summary>
        public float Thick { get; init; } = 0.35f;
        /// <summary>Whether the windows go without their carved heads, as at the back of a great house.</summary>
        public bool Plain { get; init; }
    }

    /// <summary>Painted wood: the photograph of boards is too dark to take a white.</summary>
    private const KitMaterial SlavicPaintwork = KitMaterial.Plaster;
    /// <summary>Bare wood in the place of paint.</summary>
    private static readonly uint SlavicBare = Rgb(0.52f, 0.40f, 0.29f), SlavicBareDark = Rgb(0.42f, 0.32f, 0.24f);

    private static SlavicLook SlavicPainted(Rng rng)
    {
        uint log = Times(Choose(rng, [Rgb(1, 0.90f, 0.76f), Rgb(0.94f, 0.88f, 0.82f), Rgb(1, 0.84f, 0.64f), Rgb(0.86f, 0.80f, 0.76f)]), Draw(rng, 0.92f, 1));
        uint paint = Chance(rng, 0.7f) ? White : Choose(rng, [Rgb(0.62f, 0.80f, 1), Rgb(1, 0.86f, 0.50f), Rgb(0.72f, 0.90f, 0.80f)]);
        uint accent = Choose(rng, [Rgb(0.22f, 0.42f, 0.74f), Rgb(0.22f, 0.48f, 0.34f), Rgb(0.68f, 0.22f, 0.16f), Rgb(0.30f, 0.52f, 0.80f)]);
        SlavicSkin roof = Chance(rng, 0.5f) ? new(KitMaterial.Planks, Choose(rng, [Rgb(0.92f, 0.92f, 0.94f), Rgb(0.86f, 0.78f, 0.70f)])) : new(KitMaterial.Slate, Choose(rng, [Rgb(1, 0.84f, 0.68f), Rgb(1, 0.92f, 0.82f)]));
        bool rubble = Chance(rng, 0.6f);
        return new(log, paint, accent, rubble ? KitMaterial.Rubble : KitMaterial.Ashlar, rubble ? Stone(rng) : White, roof);
    }

    /// <summary>
    /// A wall of round logs, notched into the walls at its ends and running a hand's breadth past them.
    /// The openings give way to the logs: their sills and heads fall on whole and half ones.
    /// </summary>
    /// <param name="f">The plane that touches the logs from outside.</param>
    /// <param name="ends">1 if the logs run past the left corner, 2 the right.</param>
    /// <param name="down">How far the far model goes on below, in the place of a stone foot.</param>
    /// <param name="stacked">Whether it is a storey of several, which must neither lap over the next nor be open below.</param>
    /// <param name="odd">Whether its courses lie half a log higher, as those of every second wall do.</param>
    private static void SlavicLogs(Mason m, in Facade f, float w, float h, IReadOnlyList<Opening> openings, in SlavicLook look, int ends = 3, bool odd = false, float down = 0, bool stacked = false)
    {
        const float deep = 0.11f, past = 0.27f, back = -0.25f;
        float flat = m.Far ? 0 : ends == 0 ? -0.012f : -0.05f, over = ends == 0 || stacked ? 0 : -flat;
        // The topmost log ends at the corner: past it the eaves come down.
        const float under = 0.36f;
        Facade g = f;
        uint log = look.Log;
        float hw = w / 2;
        int count = Math.Max(2, (int)MathF.Round(h / look.Thick));
        float c = h / count, half = c / 2;
        var holes = new List<Opening>();
        foreach (Opening o in openings)
        {
            float low = o.Y < 0.12f ? 0 : MathF.Round(o.Y / half) * half, high = MathF.Round(o.Top / half) * half;
            holes.Add(o with { Y = low, H = high - low });
        }
        if (!m.Near)
        {
            float l = (ends & 1) == 0 ? -hw : -hw - flat, r = (ends & 2) == 0 ? hw : hw + flat;
            uint tint = Times(log, 0.86f);
            m.Quad(KitMaterial.Timber, tint, f.At(l, m.Far ? -down : 0, flat), f.At(r, m.Far ? -down : 0, flat), f.At(r, h + over, flat), f.At(l, h + over, flat), f.Right);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                if (m.Far || (ends & (s < 0 ? 1 : 2)) == 0) continue;
                float tip = s * (hw + past), near = s * (hw + flat), a = Math.Max(tip, near), b = Math.Min(tip, near);
                float up = h - under;
                m.Quad(KitMaterial.Timber, tint, f.At(b, 0, flat), f.At(a, 0, flat), f.At(a, up, flat), f.At(b, up, flat), f.Right);
                m.Quad(KitMaterial.Timber, tint, f.At(a, 0, back), f.At(b, 0, back), f.At(b, up, back), f.At(a, up, back), f.Right);
                m.Quad(KitMaterial.Timber, tint, f.At(b, up, flat), f.At(a, up, flat), f.At(a, up, back), f.At(b, up, back), f.Right);
                if (stacked && f.Origin.Y > 0.5f) m.Quad(KitMaterial.Timber, tint, f.At(b, 0.004f, back), f.At(a, 0.004f, back), f.At(a, 0.004f, flat), f.At(b, 0.004f, flat), f.Right);
                m.Quad(KitMaterial.Timber, log, f.At(tip, 0, s < 0 ? back : flat), f.At(tip, 0, s < 0 ? flat : back), f.At(tip, up, s < 0 ? flat : back), f.At(tip, up, s < 0 ? back : flat), Vector3.UnitZ);
            }
        }
        else
        {
            float l = -hw, r = hw;
            bool Hit(Opening o, float y) => y > o.Y && y < o.Top;
            void Strip(ReadOnlySpan<Vector2> rows, uint tint, Vector2 slide)
            {
                // Rows from the top down and x along the log, so that the grain runs with it.
                float y = (rows[0].X + rows[^1].X) / 2, at = l;
                y = rows.Length == 3 ? (rows[0].X + rows[1].X) / 2 : y;
                int from = m.Mesh.Vertices.Count;
                foreach (Opening o in holes.Where(o => Hit(o, y)).OrderBy(o => o.X)) { Piece(rows, at, o.Left); at = o.Right; }
                Piece(rows, at, r);
                for (int i = from; i < m.Mesh.Vertices.Count; i++) m.Mesh.Vertices[i] = m.Mesh.Vertices[i] with { Uv = m.Mesh.Vertices[i].Uv + slide };

                void Piece(ReadOnlySpan<Vector2> rows, float x0, float x1)
                {
                    if (x1 - x0 < 0.03f) return;
                    var p = new Vector3[rows.Length, 2];
                    for (int i = 0; i < rows.Length; i++) { p[i, 0] = g.At(x0, rows[i].X, rows[i].Y); p[i, 1] = g.At(x1, rows[i].X, rows[i].Y); }
                    m.Sheet(KitMaterial.Timber, tint, p);
                }
            }
            for (int i = 0; i < count + (odd ? 1 : 0); i++)
            {
                float y = i * c + (odd ? 0 : half), low = Math.Max(0, y - half), high = Math.Min(h, y + half);
                uint tint = Times(log, (float)m.Trim.Range(0.86, 1.0));
                var slide = new Vector2((float)m.Trim.Range(0, 5), (float)m.Trim.Range(0, 5));
                Vector2 top = new(high, -deep), mid = new(y, 0), foot = new(low, -deep);
                bool upper = high - y > 0.01f, lower = y - low > 0.01f, runs = high < h - under + half;
                l = -hw - ((ends & 1) != 0 && runs ? past : 0);
                r = hw + ((ends & 2) != 0 && runs ? past : 0);
                if (upper && lower && holes.All(o => Hit(o, y - half / 2) == Hit(o, y + half / 2))) Strip([top, mid, foot], tint, slide);
                else
                {
                    if (upper) Strip([top, mid], tint, slide);
                    if (lower) Strip([mid, foot], tint, slide);
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    if ((ends & (s < 0 ? 1 : 2)) == 0) continue;
                    // What shows of the log beyond the corner: its back and its sawn end.
                    float tip = s * (runs ? hw + past : hw), near = s * (hw - deep), a = Math.Max(tip, near), b = Math.Min(tip, near);
                    if (lower) m.Quad(KitMaterial.Timber, Times(tint, 0.8f), g.At(a, low, -deep), g.At(b, low, -deep), g.At(b, y, back), g.At(a, y, back), f.Right);
                    if (upper && runs) m.Quad(KitMaterial.Timber, Times(tint, 0.9f), g.At(a, y, back), g.At(b, y, back), g.At(b, high, -deep), g.At(a, high, -deep), f.Right);
                    if (!lower && stacked && g.Origin.Y > 0.5f) m.Quad(KitMaterial.Timber, Times(tint, 0.8f), g.At(b, y + 0.004f, back), g.At(a, y + 0.004f, back), g.At(a, y + 0.004f, 0), g.At(b, y + 0.004f, 0), f.Right);
                    var cap = new List<Vector3>();
                    if (lower) cap.Add(g.At(tip, low, -deep));
                    cap.Add(g.At(tip, y, 0));
                    if (upper) cap.Add(g.At(tip, high, -deep));
                    cap.Add(g.At(tip, y, back));
                    if (s > 0) cap.Reverse();
                    m.Poly(KitMaterial.Timber, Rgb(1, 0.93f, 0.80f), cap.ToArray());
                }
            }
        }
        if (m.Near && odd) m.Quad(KitMaterial.Timber, Times(log, 0.9f), f.At(-hw, h, 0), f.At(hw, h, 0), f.At(hw, h, -deep), f.At(-hw, h, -deep), f.Right);
        // The joint under the roof or the next floor is stopped with a board.
        float joint = ends == 0 ? hw : hw - deep;
        if (m.Near) m.Quad(KitMaterial.Planks, Times(log, 0.7f), f.At(-joint, h - 0.02f, -deep - 0.003f), f.At(joint, h - 0.02f, -deep - 0.003f), f.At(joint, h + 0.12f, -deep - 0.003f), f.At(-joint, h + 0.12f, -deep - 0.003f), f.Right);
        foreach (Opening o in holes) SlavicFit(m, f, o, look, flat);
    }

    /// <summary>A window or door alone, in a hole that is already there, with its carved frame.</summary>
    private static void SlavicFit(Mason m, in Facade f, Opening o, in SlavicLook look, float wall = 0)
    {
        if (m.Far)
        {
            if (o.Fill is Fill.Glass or Fill.Door) m.Anchor(o.Fill == Fill.Door ? "door" : "window", f.At(o.X, o.Fill == Fill.Door ? o.Y : o.Y + o.H / 2, 0.02f), f.Out);
            return;
        }
        if (m.Middle && o.Head == Head.Flat && o.Fill is Fill.Glass or Fill.Boards)
        {
            // Two boards on the logs, for there may be fifty of them on one house.
            float e = 0.15f, z = wall + 0.016f, low = o.Y < 0.1f ? o.Y : o.Y - e;
            if (o.Fill == Fill.Glass) m.Anchor("window", f.At(o.X, o.Y + o.H / 2, 0.02f), f.Out);
            m.Quad(SlavicPaintwork, look.Paint, f.At(o.Left - e, low, z), f.At(o.Right + e, low, z), f.At(o.Right + e, o.Top + e, z), f.At(o.Left - e, o.Top + e, z));
            m.Quad(o.Fill == Fill.Glass ? KitMaterial.Glass : KitMaterial.Planks, o.Fill == Fill.Glass ? White : o.Tint, f.At(o.Left, o.Y, z + 0.012f), f.At(o.Right, o.Y, z + 0.012f), f.At(o.Right, o.Top, z + 0.012f), f.At(o.Left, o.Top, z + 0.012f));
            return;
        }
        float b = m.Near ? 0 : 0.15f, foot = o.Fill == Fill.Glass ? o.Y - b : o.Y;
        // From farther off a painted board with a dark patch on it.
        m.Wall(f, [new(o.Left - b, foot), new(o.Right + b, foot), new(o.Right + b, o.Top + b), new(o.Left - b, o.Top + b)], [o with { Frame = 0, Depth = 0.24f }], SlavicPaintwork, look.Paint, false);
        SlavicSurround(m, f, o, look);
    }

    /// <summary>A window that is only laid on the wall, for gables and domes that are not cut.</summary>
    private static void SlavicPane(Mason m, in Facade f, float x, float y, float w, float h, in SlavicLook look, KitMaterial leaf = KitMaterial.Glass)
    {
        if (leaf == KitMaterial.Glass) m.Anchor("window", f.At(x, y + h / 2, 0.05f), f.Out);
        if (m.Far) return;
        float hw = w / 2, b = 0.13f;
        if (m.Middle) m.Quad(SlavicPaintwork, look.Paint, f.At(x - hw - b, y - b, 0.02f), f.At(x + hw + b, y - b, 0.02f), f.At(x + hw + b, y + h + b, 0.02f), f.At(x - hw - b, y + h + b, 0.02f));
        m.Quad(leaf, White, f.At(x - hw, y, 0.045f), f.At(x + hw, y, 0.045f), f.At(x + hw, y + h, 0.045f), f.At(x - hw, y + h, 0.045f));
        SlavicSurround(m, f, new Opening(x, y, w, h, Head.Flat, leaf == KitMaterial.Glass ? Fill.Glass : Fill.Boards), look);
    }

    /// <summary>The carved boards round a window: white, with a coloured head like a little gable.</summary>
    private static void SlavicSurround(Mason m, in Facade f, Opening o, in SlavicLook look)
    {
        if (!m.Near) return;
        const float b = 0.13f, proud = 0.09f;
        bool window = o.Fill == Fill.Glass || o.Fill == Fill.Boards && o.Y > 0.1f;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = o.X + s * (o.W / 2 + b / 2);
            // Its sides reach back into the joints between the logs.
            m.Quad(SlavicPaintwork, look.Paint, f.At(x - b / 2, o.Y, proud), f.At(x + b / 2, o.Y, proud), f.At(x + b / 2, o.Top, proud), f.At(x - b / 2, o.Top, proud));
            float right = s > 0 ? -0.11f : 0, left = s < 0 ? -0.11f : 0;
            m.Quad(SlavicPaintwork, look.Paint, f.At(x + b / 2, o.Y, proud), f.At(x + b / 2, o.Y, right), f.At(x + b / 2, o.Top, right), f.At(x + b / 2, o.Top, proud));
            m.Quad(SlavicPaintwork, look.Paint, f.At(x - b / 2, o.Y, left), f.At(x - b / 2, o.Y, proud), f.At(x - b / 2, o.Top, proud), f.At(x - b / 2, o.Top, left));
        }
        float half = o.W / 2 + b + 0.05f;
        if (window && look.Plain)
        {
            m.Quad(SlavicPaintwork, look.Paint, f.At(o.Left - b, o.Y, -0.11f), f.At(o.Right + b, o.Y, -0.11f), f.At(o.Right + b, o.Y, proud), f.At(o.Left - b, o.Y, proud), f.Right);
            m.Quad(SlavicPaintwork, look.Paint, f.At(o.Left - b, o.Y, proud), f.At(o.Right + b, o.Y, proud), f.At(o.Right + b, o.Y), f.At(o.Left - b, o.Y), f.Right);
        }
        else if (window) m.Slab(f, SlavicPaintwork, look.Accent, o.X - half, o.X + half, o.Y - 0.15f, o.Y + 0.012f, proud + 0.03f, f.Right, -0.08f);
        m.Slab(f, SlavicPaintwork, look.Paint, o.X - half, o.X + half, o.Top - 0.012f, o.Top + 0.13f, proud + 0.03f, f.Right, -0.08f);
        if (!look.Plain) SlavicCrest(m, f, o.X, o.Top + 0.13f, 2 * half - 0.1f, 0.24f + o.W * 0.14f, SlavicArch.Keel, proud, SlavicPaintwork, look.Accent, 3);
    }

    /// <summary>A board cut to a curve, standing out from the wall.</summary>
    private static void SlavicCrest(Mason m, in Facade f, float x, float y, float w, float rise, SlavicArch kind, float proud, KitMaterial material, uint tint, int steps)
    {
        Vector2[] curve = SlavicCurve(kind, w, rise, steps);
        SlavicField(m, f, x, y, curve, material, tint, proud);
        var o = new Vector2(x, y);
        for (int i = 0; i + 1 < curve.Length; i++)
            m.Quad(material, Times(tint, 0.9f), f.At(curve[i] + o, -0.08f), f.At(curve[i + 1] + o, -0.08f), f.At(curve[i + 1] + o, proud), f.At(curve[i] + o, proud));
    }

    // ---- Parts of a log house ---------------------------------------------------------------------

    /// <summary>A gable of upright boards over a log wall, with whatever window it has.</summary>
    private static void SlavicBoards(Mason m, in Facade f, float w, float y, float rise, uint tint, IReadOnlyList<Opening>? holes = null) =>
        m.Wall(f, [new(-w / 2, y - 0.05f), new(w / 2, y - 0.05f), new(w / 2, y), new(0, y + rise), new(-w / 2, y)], holes ?? [], KitMaterial.Planks, tint, false);

    /// <summary>A balcony hung on a wall: a floor on brackets, a rail with flat carved balusters, posts up to the roof.</summary>
    /// <param name="up">How high the posts go; less than the rail for none.</param>
    private static void SlavicBalcony(Mason m, in Facade f, float x0, float x1, float y, float deep, float up, in SlavicLook look)
    {
        if (m.Far) return;
        const float rail = 1.0f, thick = 0.12f;
        Facade g = f;
        m.Slab(f, KitMaterial.Planks, look.Log, x0, x1, y - thick, y, deep, f.Out);
        uint panel = look.Paint;
        if (m.Middle)
        {
            m.Both(SlavicPaintwork, Times(panel, 0.8f), f.At(x0, y, deep - 0.05f), f.At(x1, y, deep - 0.05f), f.At(x1, y + rail, deep - 0.05f), f.At(x0, y + rail, deep - 0.05f));
            m.Both(SlavicPaintwork, Times(panel, 0.8f), f.At(x1, y, deep - 0.05f), f.At(x1, y, 0), f.At(x1, y + rail, 0), f.At(x1, y + rail, deep - 0.05f));
            m.Both(SlavicPaintwork, Times(panel, 0.8f), f.At(x0, y, 0), f.At(x0, y, deep - 0.05f), f.At(x0, y + rail, deep - 0.05f), f.At(x0, y + rail, 0));
            return;
        }
        float front = deep - 0.09f;
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.07f, x1 - 0.07f])
        {
            m.Beam(KitMaterial.Timber, look.Paint, f.At(x, y, front), f.At(x, y + Math.Max(up, rail + 0.12f), front), 0.12f, 0.12f, up < rail + 0.2f);
            m.Beam(SlavicPaintwork, look.Accent, f.At(x, y + rail, 0), f.At(x, y + rail, front), 0.10f, 0.08f, false);
            m.Beam(KitMaterial.Timber, look.Log, f.At(x, y - 0.75f, 0), f.At(x, y - thick, deep * 0.75f), 0.11f, 0.11f, false);
        }
        m.Beam(SlavicPaintwork, look.Accent, f.At(x0 + 0.12f, y + rail, front), f.At(x1 - 0.12f, y + rail, front), 0.10f, 0.08f, false);
        int count = Math.Max(3, (int)((x1 - x0) / 0.36f));
        for (int i = 0; i < count; i++) Baluster(x0 + 0.13f + (x1 - x0 - 0.26f) * (i + 0.5f) / count, front, f.Right);
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.07f, x1 - 0.07f]) for (int i = 0; i < 2; i++) Baluster(x, front * (i + 0.6f) / 2.4f, f.Out);

        void Baluster(float x, float z, Vector3 along)
        {
            Vector3 at = g.At(x, y, z), w = along * 0.095f, h = Vector3.UnitY * (rail - 0.04f);
            m.Both(SlavicPaintwork, panel, at - w, at + w, at + w + h, at - w + h);
        }
    }

    /// <summary>A turned post, thick in the middle like a jug.</summary>
    private static void SlavicPost(Mason m, float x, float z, float y, float h, float r, uint tint, bool lean = false)
    {
        if (m.Far) return;
        if (m.Middle) { m.Block(SlavicPaintwork, tint, x, y, z, r * 1.8f, h, r * 1.8f, Sides.Bottom | Sides.Top); return; }
        if (lean) { m.Lathe(SlavicPaintwork, tint, x, z, 6, [new(r, y), new(r * 1.35f, y + h * 0.40f), new(r * 0.75f, y + h * 0.76f), new(r, y + h)], true); return; }
        m.Lathe(SlavicPaintwork, tint, x, z, 8, [new(r, y), new(r * 0.75f, y + h * 0.12f), new(r * 1.35f, y + h * 0.40f), new(r * 0.75f, y + h * 0.74f), new(r * 1.15f, y + h * 0.80f), new(r * 0.9f, y + h)], true);
    }

    /// <summary>A roofed porch before a door: a floor with steps, two turned posts, a little gable.</summary>
    /// <param name="z">The wall it stands against; it reaches to +z.</param>
    /// <param name="y">Height of its floor.</param>
    private static void SlavicPorch(Mason m, float x, float z, float y, float w, float deep, float h, in SlavicLook look, bool barrel)
    {
        float hw = w / 2, front = z + deep, top = y + h, rise = hw * (barrel ? 1.15f : 0.95f);
        if (m.Far) m.Box(KitMaterial.Planks, Times(look.Log, 0.7f), new(x - w * 0.46f, 0, z), new(x + w * 0.46f, top, front - 0.06f), Sides.Bottom | Sides.Back | Sides.Top);
        else if (y > 0.05f) m.Box(KitMaterial.Planks, look.Log, new(x - hw, 0, z - 0.25f), new(x + hw, y - 0.01f, front), Sides.Bottom | Sides.Back, Vector3.UnitX);
        int steps = m.Far ? 0 : Math.Max(1, (int)MathF.Round(y / 0.2f)) - 1;
        for (int i = 0; i < steps; i++)
        {
            float a = front + i * 0.27f, up = y * (steps - i) / (steps + 1);
            m.Box(KitMaterial.Planks, Times(look.Log, 0.9f), new(x - hw * 0.62f, 0, a), new(x + hw * 0.62f, up, a + 0.27f), Sides.Bottom | Sides.Back, Vector3.UnitX);
        }
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            SlavicPost(m, x + s * (hw - 0.12f), front - 0.14f, y, h, 0.105f, look.Paint);
            if (!m.Near) continue;
            m.Beam(SlavicPaintwork, look.Accent, new(x + s * (hw - 0.12f), y + 0.95f, z), new(x + s * (hw - 0.12f), y + 0.95f, front - 0.2f), 0.08f, 0.1f, false);
            m.Beam(SlavicPaintwork, look.Accent, new(x + s * (hw - 0.12f), y + 0.45f, z), new(x + s * (hw - 0.12f), y + 0.45f, front - 0.2f), 0.06f, 0.08f, false);
        }
        var f = new Facade(new(x, 0, front - 0.06f), Vector3.UnitX);
        if (barrel)
        {
            Vector2[] curve = SlavicCurve(SlavicArch.Barrel, w * 0.92f, rise, m.Pick(5, 2, 1));
            using (m.At(x, 0, 0))
                SlavicVault(m, curve, top, z, front - 0.06f, m.Far ? 0 : 0.2f, 0, m.Far ? 0.001f : 0.07f, look.Roof, SlavicPaintwork, look.Paint, true, true, false, true);
            SlavicField(m, f, 0, top, curve, SlavicPaintwork, look.Accent);
            if (m.Near) SlavicField(m, f, 0, top + 0.12f, SlavicCurve(SlavicArch.Barrel, w * 0.5f, rise * 0.6f, 4), SlavicPaintwork, look.Paint, 0.02f);
        }
        else
        {
            using (m.At(x, 0, 0))
                m.Roof(new RoofPlan(w * 0.92f, z, front, top, rise) { Material = look.Roof.Material, Tint = look.Roof.Tint, EdgeTint = look.Paint, Eave = 0.22f, VergeFront = 0.2f, VergeBack = 0, Thick = 0.07f, Along = 1, Up = 1, GableMaterial = SlavicPaintwork, GableTint = look.Accent });
            if (!m.Far) m.Poly(SlavicPaintwork, look.Accent, [f.At(-w * 0.46f, top), f.At(w * 0.46f, top), f.At(0, top + rise)]);
        }
        // The plate the little roof stands on, closed below. It begins where the casing of the door ends, whose
        // lintel lies at any height.
        if (!m.Far) m.Box(SlavicPaintwork, look.Paint, new(x - w * 0.46f, top - 0.165f, z + 0.125f), new(x + w * 0.46f, top, front - 0.052f), Sides.None, Vector3.UnitX);
    }

    /// <summary>The horse's head on the end of the hollowed log that lies along a ridge.</summary>
    private static void SlavicHorse(Mason m, float y, float z, float way, uint tint)
    {
        if (!m.Near) return;
        m.Beam(KitMaterial.Timber, tint, new(0, y - 0.05f, z - way * 0.5f), new(0, y + 0.12f, z + way * 0.25f), 0.17f, 0.2f);
        m.Beam(KitMaterial.Timber, tint, new(0, y + 0.08f, z + way * 0.2f), new(0, y + 0.55f, z + way * 0.38f), 0.15f, 0.2f);
        m.Beam(KitMaterial.Timber, tint, new(0, y + 0.52f, z + way * 0.30f), new(0, y + 0.40f, z + way * 0.72f), 0.13f, 0.15f);
    }

    // ---- Village houses ---------------------------------------------------------------------------

    /// <summary>An izba: one room of logs under a steep roof of straw or boards, three windows and a porch. The street is to +z.</summary>
    private static KitMesh SlavicCottage(int seed, int lod)
    {
        var rng = new Rng(seed * 379 + 11);
        var m = new Mason("slavic cottage", seed, lod);
        SlavicLook look = SlavicPainted(rng);
        bool gable = seed % 2 == 0, thatch = seed % 3 != 1, porch = seed % 4 < 2;
        float hw = Draw(rng, 2.7f, 3.0f), hd = gable ? Draw(rng, 2.2f, 2.4f) : Draw(rng, 2.0f, 2.3f), foot = Draw(rng, 0.25f, 0.5f), h = Draw(rng, 2.3f, 2.6f), zc = porch ? -0.35f : 0;
        float side = Chance(rng, 0.5f) ? 1 : -1, span = gable ? 2 * hw : 2 * hd, rise = span / 2 * Draw(rng, 0.95f, 1.2f);
        // Poor houses leave their frames unpainted.
        if (seed % 5 == 3) look = look with { Paint = SlavicBare, Accent = SlavicBareDark };
        var glass = new Opening(0, 0.85f, 0.62f, 0.75f) { Uprights = 1, Levels = 1 };
        var door = new Opening(side * hw * 0.62f, 0, 0.85f, 1.75f, Head.Flat, Fill.Door) { Tint = Rgb(0.85f, 0.7f, 0.56f) };
        using (m.At(0, 0, zc))
        {
            m.Box(look.Base, look.BaseTint, new(-hw + 0.05f, 0, -hd + 0.05f), new(hw - 0.05f, foot - 0.012f, hd - 0.05f));
            for (int s = 0; s < 4; s++)
            {
                List<Opening> holes = s switch
                {
                    0 => [door, glass with { X = -side * hw * 0.62f }, glass with { X = -side * hw * 0.06f }],
                    1 or 3 => [glass with { X = s == 1 ? 0.5f : -0.5f }],
                    _ => []
                };
                SlavicLogs(m, Facade.Around(s, -hw, hw, -hd, hd, foot), s % 2 == 0 ? 2 * hw : 2 * hd, h, holes, look, 3, s % 2 == 1);
            }
            float top = foot + h, run = gable ? hd : hw;
            uint boards = Times(look.Log, 0.85f);
            foreach (int s in gable ? (ReadOnlySpan<int>)[0, 2] : (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                f = new(f.At(0, 0, -0.09f), f.Right);
                if (!m.Far) SlavicBoards(m, f, span, top, rise, boards);
                if (s < 2) SlavicPane(m, f, 0, top + rise * 0.22f, 0.4f, 0.45f, look);
            }
            SlavicSkin roof = thatch ? new(KitMaterial.Thatch, Reed(rng)) : look.Roof;
            using (m.At(0, 0, 0, gable ? 0 : QuarterTurn))
            {
                m.Roof(new RoofPlan(span, -run, run, top, rise)
                {
                    Material = roof.Material, Tint = roof.Tint, EdgeTint = look.Paint, Thick = thatch ? 0.28f : 0.09f, Eave = thatch ? 0.42f : 0.38f, Undercut = thatch ? 0.12f : 0, Sag = thatch ? 0.1f : 0,
                    Along = thatch ? 4 : 1, Up = thatch ? 2 : 1, Kick = thatch ? 0.08f : 0, VergeFront = 0.4f, VergeBack = 0.35f, GableMaterial = KitMaterial.Planks, GableTint = boards
                });
                if (!thatch) SlavicHorse(m, top + rise + 0.12f, run + 0.3f, 1, look.Log);
            }
            if (porch) SlavicPorch(m, door.X, hd, foot, 1.5f, 1.1f, 1.95f, look, seed % 4 == 1);
            else for (int i = 0; i < 2 && m.Near; i++) m.Block(KitMaterial.Rubble, look.BaseTint, door.X, 0, hd + 0.2f + 0.2f * (1 - i), 1.25f - i * 0.17f, foot * (i + 1) / 2.05f, 0.5f);
            SlavicSmoke(m, gable ? -side * hw * 0.3f : -side * hw * 0.35f, gable ? -hd * 0.35f : -hd * 0.1f, top, top + rise + 0.55f, seed % 3 == 0);
        }
        m.Mesh.Footprint = new(hw + 0.3f, hd + 0.5f);
        return m.Mesh;
    }

    /// <summary>The way out for the smoke: a whitewashed stack, or in older houses a box of boards with a lid.</summary>
    private static void SlavicSmoke(Mason m, float x, float z, float foot, float top, bool boards)
    {
        if (!boards) { Chimney(m, x, z, foot, top, 0.6f, 0.6f, KitMaterial.Plaster, White); return; }
        m.Block(KitMaterial.Planks, Rgb(0.7f, 0.64f, 0.58f), x, foot, z, 0.5f, top - foot, 0.5f);
        if (!m.Far) m.Block(KitMaterial.Planks, Rgb(0.6f, 0.55f, 0.5f), x, top + 0.12f, z, 0.8f, 0.07f, 0.8f, Sides.None);
        if (m.Near) m.Block(KitMaterial.Timber, White, x, top, z, 0.1f, 0.12f, 0.4f, Sides.Bottom | Sides.Top);
        m.Anchor("chimney", new(x, top + 0.3f, z), Vector3.UnitY);
    }

    /// <summary>A farmer's house, broad side to the lane: the heated room, the cold room and the store in a line under one roof.</summary>
    private static KitMesh SlavicFarmhouse(int seed, int lod)
    {
        var rng = new Rng(seed * 733 + 19);
        var m = new Mason("slavic farmhouse", seed, lod);
        SlavicLook look = SlavicPainted(rng);
        float hw = Draw(rng, 4.6f, 5.0f), hd = Draw(rng, 2.4f, 2.65f), foot = Draw(rng, 0.5f, 0.9f), h = Draw(rng, 2.7f, 3.0f), rise = hd * Draw(rng, 1.0f, 1.25f), zc = -0.45f;
        float side = seed % 2 == 0 ? 1 : -1, split = side * hw * 0.24f;
        bool attic = seed % 3 != 0, barrel = seed % 4 == 1, thatch = seed % 5 == 2;
        var glass = new Opening(0, 0.95f, 0.72f, 0.95f) { Uprights = 1, Levels = 1 };
        using (m.At(0, 0, zc))
        {
            m.Box(look.Base, look.BaseTint, new(-hw + 0.05f, 0, -hd + 0.05f), new(hw - 0.05f, foot - 0.012f, hd - 0.05f));
            for (int s = 0; s < 4; s++)
            {
                List<Opening> holes = s switch
                {
                    0 => [new Opening(split, 0, 0.95f, 1.95f, Head.Flat, Fill.Door) { Tint = Rgb(0.8f, 0.62f, 0.5f) }, glass with { X = split - side * hw * 0.36f }, glass with { X = split - side * hw * 0.66f }, glass with { X = split - side * hw * 0.96f }, glass with { X = split + side * hw * 0.48f, Y = 1.2f, W = 0.5f, H = 0.5f }],
                    1 or 3 => [glass with { X = -hd * 0.42f }, glass with { X = hd * 0.42f }],
                    _ => [glass with { X = -hw * 0.4f }]
                };
                SlavicLogs(m, Facade.Around(s, -hw, hw, -hd, hd, foot), s % 2 == 0 ? 2 * hw : 2 * hd, h, holes, look, 3, s % 2 == 1);
            }
            float top = foot + h;
            uint boards = Times(look.Log, 0.88f);
            // The partition walls show: their logs come through the front too.
            if (m.Near)
                for (int i = 0; i < 8; i++)
                    m.Beam(KitMaterial.Timber, look.Log, new(split + side * 0.95f, foot + (i + 0.5f) * h / 8, hd - 0.1f), new(split + side * 0.95f, foot + (i + 0.5f) * h / 8, hd + 0.2f), 0.25f, 0.25f);
            foreach (int s in (ReadOnlySpan<int>)[1, 3])
            {
                Facade f = Facade.Around(s, -hw, hw, -hd, hd);
                f = new(f.At(0, 0, -0.09f), f.Right);
                if (!m.Far) SlavicBoards(m, f, 2 * hd, top, rise, boards);
                SlavicPane(m, f, 0, top + rise * 0.2f, 0.55f, 0.7f, look);
                if (attic) SlavicBalcony(m, f, -hd * 0.55f, hd * 0.55f, top + 0.05f, 0.6f, 0, look);
            }
            SlavicSkin roof = thatch ? new(KitMaterial.Thatch, Reed(rng)) : look.Roof;
            using (m.At(0, 0, 0, QuarterTurn))
            {
                m.Roof(new RoofPlan(2 * hd, -hw, hw, top, rise)
                {
                    Material = roof.Material, Tint = roof.Tint, EdgeTint = look.Paint, Thick = thatch ? 0.3f : 0.09f, Eave = 0.42f, Undercut = thatch ? 0.12f : 0, Along = 1, Up = thatch ? 2 : 1,
                    VergeFront = attic ? 0.75f : 0.45f, VergeBack = attic ? 0.75f : 0.45f, GableMaterial = KitMaterial.Planks, GableTint = boards
                });
                if (!thatch) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicHorse(m, top + rise + 0.12f, s * (hw + (attic ? 0.65f : 0.35f)), s, look.Log);
            }
            SlavicPorch(m, split, hd, foot, 1.9f, 1.35f, 2.15f, look, barrel);
            SlavicSmoke(m, split - side * hw * 0.5f, -hd * 0.2f, top, top + rise + 0.7f, false);
        }
        m.Mesh.Footprint = new(hw + 0.4f, 3.25f);
        return m.Mesh;
    }

    /// <summary>A long low house of logs sunk a little into the ground, straw almost to the grass: several families, or the lord's men.</summary>
    private static KitMesh SlavicLonghouse(int seed, int lod)
    {
        var rng = new Rng(seed * 911 + 23);
        var m = new Mason("slavic longhouse", seed, lod);
        SlavicLook look = SlavicPainted(rng);
        float hw = Draw(rng, 8.0f, 8.5f), hd = Draw(rng, 2.35f, 2.55f), h = Draw(rng, 2.0f, 2.35f), rise = hd * Draw(rng, 1.15f, 1.4f);
        int doors = 1 + seed % 3, rooms = 3 + seed % 2;
        bool planked = seed % 3 == 1;
        if (seed % 2 == 0) look = look with { Paint = SlavicBare, Accent = SlavicBareDark };
        var glass = new Opening(0, 0.9f, 0.5f, 0.55f) { Uprights = 1, Levels = 0 };
        for (int s = 0; s < 4; s++)
        {
            var holes = new List<Opening>();
            if (s == 0)
                for (int i = 0; i < 2 * rooms; i++)
                {
                    float x = 2 * hw * ((i + 0.5f) / (2 * rooms) - 0.5f);
                    bool door = i % 2 == 1 && i / 2 < doors;
                    holes.Add(door ? new Opening(x, 0, 0.95f, 1.75f, Head.Flat, Fill.Door) { Tint = Rgb(0.8f, 0.66f, 0.54f) } : glass with { X = x });
                }
            else if (s == 2) holes = Row(rooms, 2 * hw, glass);
            SlavicLogs(m, Facade.Around(s, -hw, hw, -hd, hd), s % 2 == 0 ? 2 * hw : 2 * hd, h, holes, look, 3, s % 2 == 1);
        }
        uint boards = Times(look.Log, 0.85f);
        foreach (int s in (ReadOnlySpan<int>)[1, 3])
        {
            Facade f = Facade.Around(s, -hw, hw, -hd, hd);
            f = new(f.At(0, 0, -0.09f), f.Right);
            if (!m.Far) SlavicBoards(m, f, 2 * hd, h, rise, boards);
            SlavicPane(m, f, 0, h + rise * 0.3f, 0.6f, 0.6f, look, KitMaterial.Planks);
        }
        SlavicSkin roof = planked ? look.Roof : new(KitMaterial.Thatch, Reed(rng));
        using (m.At(0, 0, 0, QuarterTurn))
        {
            m.Roof(new RoofPlan(2 * hd, -hw, hw, h, rise)
            {
                Material = roof.Material, Tint = roof.Tint, EdgeTint = look.Paint, Thick = planked ? 0.09f : 0.32f, Eave = 0.42f, Undercut = planked ? 0 : 0.14f, Sag = planked ? 0 : 0.12f, Along = planked ? 1 : 6, Up = planked ? 1 : 2,
                Kick = planked ? 0 : 0.08f, VergeFront = 0.42f, VergeBack = 0.42f, GableMaterial = KitMaterial.Planks, GableTint = boards
            });
            if (planked) foreach (int s in (ReadOnlySpan<int>)[-1, 1]) SlavicHorse(m, h + rise + 0.12f, s * (hw + 0.32f), s, look.Log);
        }
        for (int i = 0; i < 2; i++) SlavicSmoke(m, hw * (i == 0 ? -0.45f : 0.4f), 0, h + rise * 0.5f, h + rise + 0.6f, true);
        m.Mesh.Footprint = new(hw + 0.4f, hd + 0.45f);
        return m.Mesh;
    }
}
