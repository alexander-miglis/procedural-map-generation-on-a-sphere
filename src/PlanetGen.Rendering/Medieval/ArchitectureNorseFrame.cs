// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

// How a northern town house is put together: storeys of any walling under a roof of any shape. The Slavs build with it too.
public static partial class Architecture
{
    /// <summary>What a storey is walled with. Painted boards are drawn on plaster, for the photograph of boards is too dark to take a pale colour.</summary>
    private enum NorseStuff { Boards, Painted, Logs, Rubble, Ashlar, Plaster, Brick, Framed, FramedBrick, Round }

    /// <param name="Post">The colour of its timbers, corner boards or battens.</param>
    private readonly record struct NorseCoat(NorseStuff Stuff, uint Tint, uint Post)
    {
        public KitMaterial Material => Stuff switch
        {
            NorseStuff.Boards or NorseStuff.Logs => KitMaterial.Planks, NorseStuff.Rubble => KitMaterial.Rubble, NorseStuff.Ashlar => KitMaterial.Ashlar,
            NorseStuff.Brick or NorseStuff.FramedBrick => KitMaterial.Brick, NorseStuff.Round => KitMaterial.Timber, _ => KitMaterial.Plaster
        };
        public bool Timbered => Stuff is NorseStuff.Framed or NorseStuff.FramedBrick;
        /// <summary>What it looks like from a hill, timbers and all.</summary>
        public uint Afar => Stuff == NorseStuff.Framed ? Distant(Tint, Post) : Stuff == NorseStuff.FramedBrick ? Mix(Tint, Post, 0.3f) : Stuff == NorseStuff.Round ? Times(Tint, 0.86f) : Tint;
        /// <summary>The colour of a side that only a neighbour sees.</summary>
        public NorseCoat Plain => Stuff switch
        {
            NorseStuff.Logs or NorseStuff.Painted => new(NorseStuff.Boards, Times(Tint, 0.8f), Post), NorseStuff.Round => new(NorseStuff.Boards, Times(Tint, 0.8f), Post),
            NorseStuff.Framed => new(NorseStuff.Plaster, Times(Tint, 0.9f), Post), NorseStuff.FramedBrick => new(NorseStuff.Brick, Tint, Post), _ => this
        };
    }

    /// <summary>What lies on a roof.</summary>
    /// <param name="Edge">Colour of the boards along the verges.</param>
    private readonly record struct NorseCover(KitMaterial Material, uint Tint, float Thick, uint Edge, KitMaterial EdgeWork = KitMaterial.Timber)
    {
        public bool Soft => Material == KitMaterial.Thatch;
    }

    /// <summary>
    /// Roofs of flat slopes that share their edges: covering above, boards below, and rims all round where no other
    /// slope joins on. The slopes are given as they lie on the tops of the walls and may be listed either way round.
    /// </summary>
    /// <param name="lift">How much higher the covering is, straight up.</param>
    /// <param name="wallTop">On the far model the lowest edge comes down to it, and a lid there closes the roof.</param>
    /// <param name="flush">Whether a rim that looks this way lies against a neighbour, and so has no board.</param>
    private static void NorseShell(Mason m, NorseCover c, List<Vector3[]> slopes, float lift, float wallTop, KitMaterial end, uint endTint, Func<Vector3, bool>? flush = null)
    {
        float low = float.MaxValue;
        var faces = new List<Vector3[]>();
        foreach (Vector3[] slope in slopes)
        {
            var clean = new List<Vector3>();
            foreach (Vector3 p in slope) if (clean.Count == 0 || Vector3.DistanceSquared(p, clean[^1]) > 1e-5f) clean.Add(p);
            while (clean.Count > 1 && Vector3.DistanceSquared(clean[0], clean[^1]) <= 1e-5f) clean.RemoveAt(clean.Count - 1);
            if (clean.Count < 3) continue;
            Vector3 sum = Vector3.Zero;
            for (int i = 1; i + 1 < clean.Count; i++) sum += Vector3.Cross(clean[i] - clean[0], clean[i + 1] - clean[0]);
            if (sum.Y < 0) clean.Reverse();
            // A hair into the walls, so that no light comes in between.
            faces.Add(clean.Select(p => p - 0.006f * Vector3.UnitY).ToArray());
            low = Math.Min(low, faces[^1].Min(p => p.Y));
        }
        Vector3 up = Vector3.UnitY * lift;
        float foot = Math.Min(low + lift, wallTop - 0.02f);
        Vector3 High(Vector3 p) => m.Far && p.Y < low + 0.01f ? p with { Y = foot } : p + up;
        bool Joined(int face, Vector3 a, Vector3 b, out int other)
        {
            for (other = 0; other < faces.Count; other++)
                for (int k = 0; k < faces[other].Length && other != face; k++)
                    if (Vector3.DistanceSquared(faces[other][k], b) < 1e-5f && Vector3.DistanceSquared(faces[other][(k + 1) % faces[other].Length], a) < 1e-5f) return true;
            return false;
        }

        KitMaterial rim = c.Soft ? KitMaterial.Thatch : c.EdgeWork;
        uint rimTint = c.Soft ? Times(c.Tint, 0.72f) : c.Edge;
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        for (int f = 0; f < faces.Count; f++)
        {
            Vector3[] face = faces[f];
            int n = face.Length;
            var top = new Vector3[n];
            for (int i = 0; i < n; i++) { top[i] = High(face[i]); min = Vector3.Min(min, top[i]); max = Vector3.Max(max, top[i]); }
            m.Poly(c.Material, c.Tint, top);
            if (!m.Far)
            {
                var under = new Vector3[n];
                for (int i = 0; i < n; i++) under[i] = face[n - 1 - i];
                m.Poly(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), under);
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 a = face[i], b = face[(i + 1) % n];
                if (Joined(f, a, b, out int other))
                {
                    if (!m.Near || c.Soft || f > other) continue;
                    // A line of ridge tiles, or a board, where two slopes fall away from each other.
                    Vector3 middle = Vector3.Zero, normal = Vector3.Normalize(Vector3.Cross(face[1] - face[0], face[2] - face[0]));
                    foreach (Vector3 p in faces[other]) middle += p / faces[other].Length;
                    if (Vector3.Dot(middle - a, normal) > -0.05f) continue;
                    Vector3 stretch = Vector3.Normalize(b - a) * (MathF.Abs(a.Y - b.Y) > 0.5f ? -0.06f : 0.003f);
                    m.Beam(c.Material, Times(c.Tint, 0.86f), a + up - stretch, b + up + stretch, 0.2f, 0.1f);
                    continue;
                }
                if (m.Far)
                {
                    if (a.Y < low + 0.01f && b.Y < low + 0.01f) continue;
                    Vector3 p = High(a), q = High(b);
                    m.Poly(end, endTint, [p with { Y = foot }, q with { Y = foot }, q, p]);
                    continue;
                }
                Vector3 away = Vector3.Normalize(Vector3.Cross(b - a, Vector3.UnitY));
                bool leans = MathF.Abs(a.Y - b.Y) > 0.2f, plain = flush != null && flush(away);
                if (m.Near && leans && !plain && !c.Soft)
                {
                    // Of two that meet one lies just before the other.
                    Vector3 shift = up * 0.35f + away * (b.Y > a.Y ? 0.026f : 0.02f);
                    m.Beam(c.EdgeWork, c.Edge, a + shift, b + shift, 0.05f, lift * 0.7f + 0.14f);
                    m.Quad(rim, rimTint, a, b, b + up, a + up, b - a);
                    continue;
                }
                m.Quad(rim, rimTint, a, b, b + up, a + up, rim == KitMaterial.Timber ? b - a : default);
                // The log that keeps the sods from sliding off.
                if (m.Near && c.Soft && !leans && !plain)
                {
                    Vector3 lie = up * (1.03f + f / 2 % 2 * 0.05f) - away * 0.1f, short_ = Vector3.Normalize(b - a) * 0.02f;
                    m.Beam(KitMaterial.Timber, c.Edge, a + lie + short_, b + lie - short_, 0.13f, 0.13f);
                }
            }
        }
        if (m.Far) m.Quad(KitMaterial.Planks, Rgb(0.62f, 0.56f, 0.5f), new(min.X, foot, min.Z), new(max.X, foot, min.Z), new(max.X, foot, max.Z), new(min.X, foot, max.Z));
    }

    /// <summary>The painted surround of an opening, which is what the eye catches from across the square.</summary>
    /// <param name="thick">With edges, for fronts, where one may look along the wall.</param>
    private static void NorseSurround(Mason m, in Facade f, IReadOnlyList<Opening> holes, bool thick = false)
    {
        if (!m.Middle) return;
        foreach (Opening o in holes)
        {
            if (o.Frame <= 0 || o.Fill == Fill.Open) continue;
            float b = o.Frame, low = o.Y < 0.05f ? o.Y : o.Y - b, high = (o.Head == Head.Flat ? o.Top : o.Top - o.W * 0.16f) + b;
            float l = o.Left - b, r = o.Right + b, z = thick ? 0.033f : 0.022f;
            if (thick) NorseStrip(m, f, o.FrameMaterial, o.FrameTint, l, r, low, high, z);
            else m.Quad(o.FrameMaterial, o.FrameTint, f.At(l, low, z), f.At(r, low, z), f.At(r, high, z), f.At(l, high, z));
        }
    }

    /// <summary>A board on a wall with a left and a right edge, so that one who looks along the wall does not see behind it.</summary>
    private static void NorseStrip(Mason m, in Facade f, KitMaterial material, uint tint, float l, float r, float low, float high, float z)
    {
        m.Quad(material, tint, f.At(l, low, z), f.At(r, low, z), f.At(r, high, z), f.At(l, high, z));
        m.Quad(material, tint, f.At(l, low), f.At(l, low, z), f.At(l, high, z), f.At(l, high));
        m.Quad(material, tint, f.At(r, low, z), f.At(r, low), f.At(r, high), f.At(r, high, z));
    }

    /// <summary>A wall without height draws nothing but what is fitted into it.</summary>
    private static readonly Vector2[] NorseNothing = [new(-0.1f, 0), new(0.1f, 0), new(0.1f, 0), new(-0.1f, 0)];

    /// <summary>
    /// A house in the making: a box that grows storey by storey and then gets its roof. Its front is the wall at Z1.
    /// Storeys of one walling are a single band on the far model, so everything has to be raised through here.
    /// </summary>
    private sealed class NorseFrame(Mason m, float x0, float x1, float z0, float z1)
    {
        public float X0 = x0, X1 = x1, Z0 = z0, Z1 = z1;
        /// <summary>Where the next storey begins.</summary>
        public float Y;
        /// <summary>Sides that stand against a neighbour: blind up to <see cref="Clear"/>, and nothing may reach past them.</summary>
        public Sides Blank;
        /// <summary>Sides that are buried in something else and not drawn at all.</summary>
        public Sides Skip;
        public float Clear = 7.4f;
        /// <summary>How far towards the street anything of the house may stand out.</summary>
        public float Limit = z1 + 1;
        public uint Trim = White;
        public KitMaterial TrimWork = KitMaterial.Timber;
        /// <summary>How its round logs and their carved windows are painted.</summary>
        public SlavicLook Look;
        /// <summary>Whether bands mark its floors, as on the brick houses of the Slavs.</summary>
        public bool East;
        /// <summary>The wall that stands before its roof, wherever a gable of brick or plaster is not cut off; and whether the last roof got one.</summary>
        public SlavicPeak Crown;
        public bool Crowned, Pinnacles;
        /// <summary>The top of the roof, and how steep its front or right slope is.</summary>
        public float Ridge, Slope;
        private float _lift, _foot, _start;
        private bool _open, _across, _logs, _onLogs, _capped, _over;
        private NorseCoat _band;

        public float Width => X1 - X0;
        public float Deep => Z1 - Z0;
        public Facade Side(int s, float y = 0) => Facade.Around(s, X0, X1, Z0, Z1, y);
        public bool Blind(int s) => Blank.HasFlag((Sides)(1 << s));

        /// <summary>One storey.</summary>
        /// <param name="holes">What is in each side (0 front, 1 right, 2 back, 3 left), given its width.</param>
        /// <param name="reach">How far its front stands out over the one below.</param>
        /// <param name="bays">Of the timber frame on the front, with its <paramref name="style"/> as in Framing.</param>
        public void Raise(float h, NorseCoat c, Func<int, float, IEnumerable<Opening>>? holes = null, float reach = 0, int bays = 3, int style = 1, bool bare = false)
        {
            if (reach != 0) { if (_logs) Cap(true, c.Stuff != NorseStuff.Round); Reach(0, reach, c.Post); }
            _onLogs = _logs && reach == 0;
            _logs = c.Stuff == NorseStuff.Round;
            if (_onLogs && !_logs) Cap(true);
            _capped = !_logs;
            if (m.Far && _open && c != _band) Close();
            if (m.Far && !_open) { _foot = Y; _start = Z1; _band = c; _open = true; }
            for (int s = 0; s < 4; s++)
            {
                if (Skip.HasFlag((Sides)(1 << s))) continue;
                bool blind = Blind(s);
                float w = s % 2 == 0 ? Width : Deep;
                List<Opening> open = blind && Y < Clear || holes == null ? [] : [.. holes(s, w)];
                Face(Side(s, Y), s, w, h, blind ? c.Plain : c, open, blind || bare, s == 0 ? bays : Math.Max(2, (int)(w / 2.2f)), style);
            }
            Y += h;
        }

        /// <summary>Lets the next storey stand out over the last one, on the ends of its joists.</summary>
        public void Reach(float sides, float front, uint post, float back = 0)
        {
            // From a hill a small jetty is not worth a wall of its own.
            bool slight = m.Far && _open && sides + back == 0 && front < 0.3f;
            if (!slight) Close();
            _over = sides > 0 || back > 0;
            float a = X0, b = X1, c = Z0, d = Z1;
            X0 -= sides; X1 += sides; Z1 += front; Z0 -= back;
            if (slight) return;
            _logs = false;
            uint shade = Times(post, 0.7f);
            m.Quad(KitMaterial.Planks, shade, new(X0, Y, sides > 0 || back > 0 ? Z0 : d), new(X1, Y, sides > 0 || back > 0 ? Z0 : d), new(X1, Y, Z1), new(X0, Y, Z1), Vector3.UnitX);
            if (!m.Near || front < 0.1f) return;
            int n = Math.Max(3, (int)MathF.Round((b - a) / 0.7f));
            for (int i = 0; i < n; i++)
            {
                float x = a + 0.12f + (b - a - 0.24f) * i / (n - 1);
                m.Box(KitMaterial.Timber, post, new(x - 0.08f, Y - 0.207f, d - 0.02f), new(x + 0.08f, Y + 0.002f, Z1 - 0.05f), Sides.Top | Sides.Back, Vector3.UnitZ);
            }
        }

        /// <summary>Logs lie a little behind the line of the walls: closes the joint above them, and the underside of what stands on them.</summary>
        public void Cap(bool under = false, bool above = true, float high = 0.05f)
        {
            if (m.Far || _capped || m.Near && !under) return;
            _capped = true;
            for (int s = 0; s < 4; s++)
            {
                if (Skip.HasFlag((Sides)(1 << s)) || Blind(s)) continue;
                Facade f = Side(s, Y);
                float half = (s % 2 == 0 ? Width : Deep) / 2, back = m.Near ? -0.115f : Blank == Sides.None ? -0.05f : -0.012f;
                if (m.Middle && above) m.Quad(KitMaterial.Timber, Times(Look.Log, 0.86f), f.At(-half - back, 0, back), f.At(half + back, 0, back), f.At(half + back, high, back), f.At(-half - back, high, back), f.Right);
                float low = -0.003f - s % 2 * 0.003f;
                if (under) m.Quad(KitMaterial.Planks, Times(Look.Log, 0.6f), f.At(-half, low, back), f.At(half, low, back), f.At(half, low), f.At(-half, low), f.Right);
            }
        }

        /// <summary>Ends a band of storeys on the far model.</summary>
        public void Close()
        {
            if (!m.Far || !_open) return;
            _open = false;
            if (Y - _foot < 0.01f) return;
            if (_foot > 0.1f && Z1 > _start + 0.01f) m.Quad(KitMaterial.Planks, Times(_band.Post, 0.7f), new(X0, _foot, _start), new(X1, _foot, _start), new(X1, _foot, Z1), new(X0, _foot, Z1), Vector3.UnitX);
            for (int s = 0; s < 4; s++)
            {
                if (Skip.HasFlag((Sides)(1 << s))) continue;
                NorseCoat c = Blind(s) ? _band.Plain : _band;
                m.Wall(Side(s, _foot), s % 2 == 0 ? Width : Deep, Y - _foot, [], c.Material, c.Afar);
            }
        }

        private void Face(Facade f, int s, float w, float h, NorseCoat c, List<Opening> open, bool plain, int bays, int style)
        {
            if (m.Far)
            {
                if (c.Stuff == NorseStuff.Round)
                {
                    // Where the logs will put them.
                    float half_ = h / Math.Max(2, (int)MathF.Round(h / Look.Thick)) / 2;
                    open = open.Select(o => { float low = o.Y < 0.12f ? 0 : MathF.Round(o.Y / half_) * half_; return o with { Y = low, H = MathF.Round(o.Top / half_) * half_ - low }; }).ToList();
                }
                if (open.Count > 0) m.Wall(f, NorseNothing, open, c.Material, c.Tint, false);
                return;
            }
            float half = w / 2;
            Vector2[] shape = [new(-half, 0), new(half, 0), new(half, h), new(-half, h)];
            bool front = s == 0;
            if (c.Stuff == NorseStuff.Round)
            {
                bool row = Blank.HasFlag(Sides.Left) || Blank.HasFlag(Sides.Right);
                SlavicLogs(m, f, w, h, open, s == 2 || row && s != 0 ? Look with { Plain = true } : Look, row ? 0 : 3, s % 2 == 1, 0, true);
                if (row) foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    if (m.Middle && s == 2) m.Quad(SlavicPaintwork, Look.Paint, f.At(t * (half - 0.12f) - 0.12f, 0, 0.001f), f.At(t * (half - 0.12f) + 0.12f, 0, 0.001f), f.At(t * (half - 0.12f) + 0.12f, h, 0.001f), f.At(t * (half - 0.12f) - 0.12f, h, 0.001f));
                    else if (m.Middle) NorseStrip(m, f, SlavicPaintwork, Look.Paint, t * (half - 0.12f) - 0.112f, t * (half - 0.12f) + 0.112f, 0, h, 0.04f);
                    else m.Slab(f, SlavicPaintwork, Look.Paint, t * (half - 0.12f) - (s == 2 ? 0.117f : 0.112f), t * (half - 0.12f) + (s == 2 ? 0.117f : 0.112f), 0.01f + s % 2 * 0.003f, h - 0.006f - s % 2 * 0.003f, 0.05f, default, -0.11f);
                // They lie on a beam, for they are round below.
                if (m.Middle && f.Origin.Y > 0.5f && !_onLogs) m.Quad(KitMaterial.Timber, c.Tint, f.At(-half, s % 2 * 0.002f), f.At(half, s % 2 * 0.002f), f.At(half, s % 2 * 0.002f, row ? -0.013f : -0.051f), f.At(-half, s % 2 * 0.002f, row ? -0.013f : -0.051f), f.Right);
                if (m.Near && f.Origin.Y > 0.5f) m.Slab(f, SlavicPaintwork, Look.Accent, 0.012f - half, half - 0.012f, (_over ? -0.004f : -0.05f) - s % 2 * 0.004f, 0.10f + s % 2 * 0.004f, 0.02f, f.Right, -0.14f);
                return;
            }
            if (c.Stuff == NorseStuff.Logs && m.Near && s != 2)
            {
                NorseFace(m, NorseWall.Logs, f, shape, open, c.Tint, s % 2 == 1);
                foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Slab(f, KitMaterial.Timber, c.Post, t * (half - 0.104f) - 0.11f, t * (half - 0.104f) + 0.11f, 0, h - 0.01f, 0.13f, Vector3.UnitY, -0.02f);
                return;
            }
            if (s != 2) NorseSurround(m, f, open, f.Origin.Y < (front ? 4.5f : 3.4f) && (front || Blank == Sides.None));
            if (c.Stuff == NorseStuff.Logs && m.Middle && !open.Exists(o => o.Fill == Fill.Open))
            {
                m.Quad(KitMaterial.Planks, c.Tint, f.At(-half, 0), f.At(half, 0), f.At(half, h), f.At(-half, h), f.Right);
                m.Wall(f, NorseNothing, open, c.Material, c.Tint, false);
                return;
            }
            m.Wall(f, shape, open, c.Material, c.Tint, front);
            if (plain) return;
            if (East && front && f.Origin.Y > 0.5f && c.Stuff is NorseStuff.Brick or NorseStuff.Plaster && TrimWork != KitMaterial.Timber)
            {
                if (m.Near) m.Slab(f, TrimWork, Trim, -half, half, 0.01f, 0.16f, 0.07f, f.Right);
                else if (f.Origin.Y < 4.5f) NorseStrip(m, f, TrimWork, Trim, -half, half, 0.01f, 0.16f, 0.02f);
                else m.Quad(TrimWork, Trim, f.At(-half, 0.01f, 0.015f), f.At(half, 0.01f, 0.015f), f.At(half, 0.16f, 0.015f), f.At(-half, 0.16f, 0.015f), f.Right);
            }
            if (c.Timbered)
            {
                if (m.Middle && s == 2) return;
                Framing(m, f, w, h, open, bays, front ? style : 1, c.Post, true, !front && (Blank == Sides.None || m.Middle));
                // At a corner that stands free one looks along the wall, behind the timbers.
                if (!front && Blank == Sides.None)
                    foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    {
                        if (m.Middle && t != (s == 1 ? 1 : -1)) continue;
                        float x = t * (half - 0.006f);
                        float high = h - 0.01f, proud = m.Near ? 0.041f : 0.049f;
                        m.Both(KitMaterial.Timber, c.Post, f.At(x, 0.01f), f.At(x, 0.01f, proud), f.At(x, high, proud), f.At(x, high));
                    }
                if (m.Middle && !front && Blank == Sides.None && f.Origin.Y > 0.5f) m.Quad(KitMaterial.Timber, c.Post, f.At(-half, 0.217f, 0.043f), f.At(half, 0.217f, 0.043f), f.At(half, 0.217f), f.At(-half, 0.217f), f.Right);
                if (m.Middle && front && f.Origin.Y > 0.5f) m.Quad(KitMaterial.Timber, c.Post, f.At(-half, 0.22f, 0.042f), f.At(half, 0.22f, 0.042f), f.At(half, 0.22f), f.At(-half, 0.22f), f.Right);
                return;
            }
            if (c.Stuff is NorseStuff.Boards or NorseStuff.Painted && (front || m.Near && s != 2))
            {
                // Boards at the corners and one along the floor.
                float in_ = front ? 0.09f : 0.105f;
                bool upper = f.Origin.Y > 0.5f && front;
                foreach (int t in (ReadOnlySpan<int>)[-1, 1])
                    if (m.Middle && TrimWork == KitMaterial.Timber) continue;
                    else if (m.Middle) NorseStrip(m, f, TrimWork, Trim, t * (half - 0.1f) - 0.09f, t * (half - 0.1f) + 0.09f, 0, h, 0.012f);
                    else m.Bar(f, Trim, t * (half - in_), 0, t * (half - in_), h, 0.18f, front ? 0.055f : 0.03f, false, TrimWork);
                if (upper && m.Middle) NorseStrip(m, f, TrimWork, Trim, 0.19f - half, half - 0.19f, 0.03f, 0.21f, 0.015f);
                else if (upper) m.Bar(f, Trim, -half + 0.18f, in_, half - 0.18f, in_, 0.18f, 0.06f, false, TrimWork);
            }
            if (c.Stuff == NorseStuff.Painted && m.Near && front) NorseBattens(m, f, half - 0.2f, f.Origin.Y > 0.5f ? 0.18f : 0, h, open, c.Post);
        }

        /// <summary>
        /// The roof, its ridge running back from the street, or along it if <paramref name="across"/>.
        /// </summary>
        /// <param name="holes">What is in the gables, by side, measured from the top of the walls.</param>
        /// <param name="clip">How much of the front (or right) gable is cut off by a hip, from 0 to 1; the back one's is <paramref name="clipBack"/>, by itself the same.</param>
        /// <param name="lean">How far the ridge lies towards the right, or the street.</param>
        /// <returns>Height of the ridge.</returns>
        public float Cover(bool across, float rise, NorseCover c, NorseCoat gable, Func<int, IEnumerable<Opening>>? holes = null, float clip = 0, float clipBack = -1, float eave = 0.35f,
                           float verge = 0.4f, float lean = 0, float sag = 0)
        {
            Close();
            Cap();
            if (clipBack < 0) clipBack = clip;
            if (gable.Stuff == NorseStuff.Round) gable = new(NorseStuff.Boards, Times(gable.Tint, 0.9f), gable.Post);
            Crowned = Crown != SlavicPeak.None && clip <= 0 && gable.Stuff is NorseStuff.Brick or NorseStuff.Plaster && !(across && Blank != Sides.None);
            // Behind a level wall the roof falls to the street too.
            bool screen = Crowned && Crown == SlavicPeak.Screen && !across;
            if (Crowned) lean = 0;
            if (screen) clip = 1;
            float middle = across ? (Z0 + Z1) / 2 : (X0 + X1) / 2, half = (across ? Deep : Width) / 2, v0 = across ? X0 : Z0, v1 = across ? X1 : Z1, y = Y, long_ = v1 - v0;
            Vector3 P(float u, float h, float v) => across ? new(v, h, middle + u) : new(middle + u, h, v);
            // The sides of the house the two slopes and the two ends look to.
            int right = across ? 0 : 1, left = across ? 2 : 3, fore = across ? 1 : 0, aft = across ? 3 : 2;
            float Over(int side, float by) => Blind(side) || Skip.HasFlag((Sides)(1 << side)) ? 0.014f : by;
            float slope = rise / (half - lean), lift = c.Thick * MathF.Sqrt(1 + slope * slope), peak = y + rise;
            Vector2 End(float t, int side)
            {
                // How far the ridge stops short of the wall, and how far the eave or the cut edge stands out from it.
                if (t <= 0) return new(-Over(side, verge), Over(side, verge));
                float run = Math.Min(t * half, long_ / 2 * (clip > 0 && clipBack > 0 ? 1 : 1.6f)), steep = rise * t / run;
                return new(run, t >= 1 ? eave * (rise / half) / steep : Over(side, verge));
            }
            // A gable that stands free has the roof end behind it.
            bool Free(int side) => Crowned && side != 2 && !Skip.HasFlag((Sides)(1 << side));
            Vector2 e1 = End(clip, fore), e0 = End(clipBack, aft);
            float shy = m.Far ? 0.01f : 0.2f;
            if (Free(fore)) e1 = new(screen ? e1.X : shy, -shy);
            if (Free(aft)) e0 = new(shy, -shy);
            Vector3 r1 = P(lean, peak, v1 - e1.X), r0 = P(lean, peak, v0 + e0.X);
            var slopes = new List<Vector3[]>();
            var cut = new Vector3[2, 2];
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                float w = half - s * lean, down = rise / w, o = Over(s > 0 ? right : left, eave);
                Vector3 E(float v) => P(s * (half + o), y - o * down, v);
                Vector3 K(float t, float run, float past, float v, int way)
                {
                    float h = rise * (1 - t) - past * rise * t / run;
                    return P(lean + s * w * (1 - h / rise), y + h, v + way * past);
                }
                Vector3 k1 = clip > 0 ? K(clip, e1.X, e1.Y, v1, 1) : r1, k0 = clipBack > 0 ? K(clipBack, e0.X, e0.Y, v0, -1) : r0;
                cut[0, s > 0 ? 0 : 1] = k1; cut[1, s > 0 ? 0 : 1] = k0;
                Vector3 a = E(v1 + e1.Y), b = E(v0 - e0.Y);
                if (sag > 0 && !m.Far && clip + clipBack <= 0)
                {
                    Vector3 sunk = (r0 + r1) / 2 - Vector3.UnitY * sag;
                    slopes.Add([a, (a + b) / 2, sunk, r1]);
                    slopes.Add([(a + b) / 2, b, r0, sunk]);
                }
                else slopes.Add([a, b, k0, r0, r1, k1]);
            }
            if (clip > 0) slopes.Add([cut[0, 0], cut[0, 1], r1]);
            if (clipBack > 0) slopes.Add([cut[1, 0], cut[1, 1], r0]);
            NorseShell(m, c, slopes, lift, Y, gable.Material, gable.Afar, away => (Blank.HasFlag(Sides.Right) && away.X > 0.9f) || (Blank.HasFlag(Sides.Left) && away.X < -0.9f) || (Free(fore) && (across ? away.X : away.Z) > 0.9f) || (Free(aft) && across && away.X < -0.9f));

            foreach (int s in across ? (ReadOnlySpan<int>)[1, 3] : (ReadOnlySpan<int>)[0, 2])
            {
                float t = s == fore ? clip : clipBack, sign = s is 0 or 3 ? 1 : -1;
                if (Free(s) && s != 2) SlavicParapet(m, Side(s, Y), half, rise, Crown == SlavicPeak.Screen && across ? SlavicPeak.Stepped : Crown, new(gable.Material, m.Far ? gable.Afar : gable.Tint, TrimWork, Trim, new(c.Material, c.Tint), default, default), holes == null || screen ? [] : [.. holes(s)], Pinnacles && s == 0);
                if (t >= 1 || Skip.HasFlag((Sides)(1 << s))) continue;
                Facade f = Side(s, Y);
                NorseCoat g = Blind(s) ? gable.Plain : gable;
                // Boards over logs stand where the logs meet.
                if (_logs && gable.Stuff == NorseStuff.Boards && !Blind(s))
                {
                    f = new(f.At(0, 0, -0.09f), f.Right);
                    if (m.Middle) m.Both(g.Material, g.Tint, f.At(-half, 0, 0.09f), f.At(half, 0, 0.09f), f.At(half, 0), f.At(-half, 0));
                }
                List<Opening> open = Blind(s) && Y < Clear || holes == null ? [] : [.. holes(s)];
                if (m.Far) { if (open.Count > 0) m.Wall(f, NorseNothing, open, g.Material, g.Tint, false); continue; }
                float at = sign * lean, h = rise * (1 - t);
                Vector2[] shape = t <= 0 ? [new(-half, 0), new(half, 0), new(at, rise)] : [new(-half, 0), new(half, 0), new(half * t + at * (1 - t), h), new(at * (1 - t) - half * t, h)];
                NorseSurround(m, f, open);
                m.Wall(f, shape, open, g.Material, g.Tint, false);
                if (g.Timbered && t <= 0) GableFraming(m, f, 2 * half, 0, rise, g.Post);
                else if (g.Timbered || g.Stuff is NorseStuff.Boards or NorseStuff.Painted && !Blind(s))
                {
                    if (m.Near) m.Bar(f, g.Timbered ? g.Post : Trim, -half, 0.09f, half, 0.09f, 0.18f, 0.05f, false, TrimWork, s == 2);
                    else if (s != 2) NorseStrip(m, f, TrimWork, g.Timbered ? g.Post : Trim, 0.03f - half, half - 0.03f, 0.03f, 0.21f, 0.012f);
                }
            }
            (Ridge, Slope, _lift, _across) = (peak + lift, slope, lift, across);
            return Ridge;
        }

        /// <summary>Takes the roof of a house that stands at a right angle to it, for windows in the slopes to its sides.</summary>
        public void Lean(NorseFrame house) => (Y, Ridge, Slope, _lift, _across) = (house.Y, house.Ridge, house.Slope, house._lift, true);

        /// <summary>The height of the covering over a point, for what stands on the roof.</summary>
        public float Surface(float x, float z) => Ridge - (_across ? Math.Max(0, MathF.Abs(z - (Z0 + Z1) / 2)) : MathF.Abs(x - (X0 + X1) / 2)) * Slope;

        /// <summary>
        /// A gabled window on the front slope, or, with no set-back, a gable that carries on the wall. The ridge runs along the street.
        /// </summary>
        /// <param name="set">How far its face stands behind the front wall.</param>
        /// <param name="h">Height of its cheeks above the sill.</param>
        /// <param name="shed">Whether it has a single slope instead of a gable.</param>
        public void Dormer(float x, float set, float w, float h, float rise, NorseCoat c, NorseCover cover, IReadOnlyList<Opening> open, bool shed = false, float verge = 0.2f)
        {
            float z = Z1 - set, foot = Y + set * Slope + _lift - (set > 0 ? 0.14f : _lift), hw = w / 2, back = (Y + set * Slope + _lift - foot + h) / Slope;
            // It must not look over the ridge, for it has no back.
            rise = Math.Min(rise, Ridge - 0.25f - foot - h);
            float deep = (h + (shed ? 0 : rise)) / Slope + 0.1f;
            var f = new Facade(new(x, foot, z), Vector3.UnitX);
            if (m.Far) { m.Wall(f, NorseNothing, open, c.Material, c.Tint, false); if (w < 2.4f) return; }
            NorseSurround(m, f, open);
            if (m.Far) m.Wall(f, w, h, [], c.Material, c.Afar, false);
            else if (shed) m.Wall(f, w, h, open, c.Material, c.Tint);
            else m.Gable(f, w, h, rise, open, c.Material, c.Tint);
            if (c.Timbered && w > 2) { Framing(m, f, w, h, open.Select(o => o.Top > h - 0.3f ? o with { H = h - 0.305f - o.Y } : o).ToList(), 2, 0, c.Post, true); if (!shed && open.All(o => o.Top < h)) GableFraming(m, f, w, h, rise, c.Post); }
            else if (c.Stuff is NorseStuff.Boards or NorseStuff.Painted && w > 2) foreach (int t in (ReadOnlySpan<int>)[-1, 1]) m.Bar(f, Trim, t * (hw - 0.08f), 0, t * (hw - 0.08f), h, 0.16f, 0.04f, false, TrimWork);
            uint cheek = m.Far ? c.Afar : c.Tint;
            float inset = h / Slope + 0.15f, tilt = shed ? Slope * 0.35f : 0, far = h / (Slope - tilt) + 0.1f;
            if (shed) inset = far;
            m.Poly(c.Material, cheek, [new(x + hw, foot, z), new(x + hw, foot + h + inset * tilt, z - inset), new(x + hw, foot + h, z)]);
            m.Poly(c.Material, cheek, [new(x - hw, foot, z), new(x - hw, foot + h, z), new(x - hw, foot + h + inset * tilt, z - inset)]);
            float o = Math.Min(verge, 0.2f), over = z + verge, y = foot + h;
            var slopes = new List<Vector3[]>();
            if (shed)
            {
                slopes.Add([new(x - hw - o, y - verge * tilt, over), new(x + hw + o, y - verge * tilt, over), new(x + hw + o, y + far * tilt, z - far), new(x - hw - o, y + far * tilt, z - far)]);
                NorseShell(m, cover, slopes, cover.Thick * 0.7f, y, c.Material, cheek);
                return;
            }
            float fall = rise / hw;
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
                slopes.Add([new(x + s * (hw + o), y - o * fall, over), new(x + s * (hw + o), y - o * fall, z - inset), new(x, y + rise, z - deep), new(x, y + rise, over)]);
            NorseShell(m, cover, slopes, cover.Thick * 0.8f * MathF.Sqrt(1 + fall * fall), y, c.Material, cheek);
        }

        /// <summary>A chimney that comes out of the roof at a place, so much above the ridge.</summary>
        /// <param name="minor">One of several, which is not seen from a hill.</param>
        public void Stack(float x, float z, float above, float w, KitMaterial material, uint tint, bool minor = false)
        {
            if (m.Far && minor) m.Anchor("chimney", new(x, Ridge + above + 0.3f, z), Vector3.UnitY);
            else Chimney(m, x, z, Math.Min(Surface(x, z), Ridge) - 1.1f, Ridge + above, w, w, material, tint);
        }
    }

    /// <summary>Slim laths over the joints of painted boards, wherever no window is in the way.</summary>
    private static void NorseBattens(Mason m, Facade f, float half, float y0, float y1, IReadOnlyList<Opening> open, uint tint)
    {
        int n = Math.Max(2, (int)(half * 2 / 0.42f));
        for (int i = 1; i < n; i++)
        {
            float x = -half + 2 * half * i / n, from = y0;
            foreach (Opening o in open.Where(o => x > o.Left - o.Frame - (o.Shutters != 0 ? o.W / 2 : 0) - 0.03f && x < o.Right + o.Frame + (o.Shutters != 0 ? o.W / 2 : 0) + 0.03f).OrderBy(o => o.Y))
            {
                if (o.Y - o.Frame - 0.1f > from + 0.1f) m.Bar(f, tint, x, from, x, o.Y - o.Frame - 0.1f, 0.05f, 0.05f, false, KitMaterial.Plaster, true);
                from = o.Top + o.Frame;
            }
            if (from < y1 - 0.1f) m.Bar(f, tint, x, from, x, y1, 0.05f, 0.05f, false, KitMaterial.Plaster, true);
        }
    }

    /// <summary>
    /// Deals the feature number <paramref name="which"/> of a house its share of <paramref name="of"/> kinds, so that sixteen
    /// seeds in a row have every kind of each feature equally often, and no two of them the same hand.
    /// </summary>
    private static int NorseDeal(int seed, int which, int of)
    {
        int a = seed & 3, b = seed >> 2 & 3, c = seed >> 4;
        int card = (which % 5) switch { 0 => a + 4 * b, 1 => b + 4 * (a ^ b), 2 => (a ^ b) + 4 * a, 3 => (a ^ (b * 2 % 4 + b / 2)) + 4 * b, _ => (b ^ (a * 2 % 4 + a / 2)) + 4 * (3 - a) };
        return (card * (which % 2 == 0 ? 1 : 5) + which * 3 + c * 7) % 16 * of / 16;
    }
}
