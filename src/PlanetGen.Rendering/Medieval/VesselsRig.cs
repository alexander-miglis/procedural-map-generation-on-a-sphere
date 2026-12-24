// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>Masts, sails and ropes.</summary>
internal static class Rigger
{
    /// <summary>
    /// Thickness of a rope by detail level. A real shroud is three centimetres, which is less than a pixel from
    /// eighty metres on; further away it is drawn thicker so that the rigging greys out instead of
    /// sparkling and vanishing.
    /// </summary>
    public static float RopeRadius(int lod) => lod switch { 0 => 0.028f, 1 => 0.065f, _ => 0.13f };

    public static void Mast(MoverMesh m, Vector3 foot, float top, float radius, int lod)
    {
        m.With(KitMaterial.Timber, Tint.Rgb(0.92f, 0.82f, 0.68f));
        float thick = lod == 0 ? 1 : lod == 1 ? 1.15f : 1.5f;
        m.Pole(foot, foot with { Y = top }, radius * thick, radius * 0.55f * thick,
               lod == 0 ? 8 : lod == 1 ? 5 : 3, caps: lod < 2);
    }

    /// <param name="Centre">Middle of the yard, which hangs in front of the mast.</param>
    /// <param name="Head">Half the width of the sail along the yard.</param>
    /// <param name="Foot">Half its width along the lower edge.</param>
    /// <param name="Drop">Height of the sail.</param>
    /// <param name="Belly">How far the wind blows it forward.</param>
    public readonly record struct SquareSail(Vector3 Centre, float Head, float Foot, float Drop, float Belly);

    /// <summary>A yard with its sail set or rolled up under it, and the ropes that hold them.</summary>
    /// <param name="sheets">Where the lower corners are made fast on the port side; mirrored for the other.</param>
    /// <param name="mastTop">Where the lifts go up to.</param>
    /// <param name="brace">Angle of the yard from square across, radians.</param>
    public static void Square(MoverMesh m, SquareSail sail, RealmColours colours,
                              bool furled, float brace, Vector3 mastTop,
                              Vector3 sheets, Vector3 braces, int lod)
    {
        float cos = MathF.Cos(brace), sin = MathF.Sin(brace);
        Vector3 across = new(cos, 0, -sin), ahead = new(sin, 0, cos);
        float yardHalf = sail.Head * 1.08f, yardRadius = 0.020f * sail.Head + 0.03f;
        int sides = lod == 0 ? 6 : lod == 1 ? 4 : 3;
        float thick = lod == 0 ? 1 : lod == 1 ? 1.3f : 2;
        m.With(KitMaterial.Timber, Tint.Rgb(0.86f, 0.74f, 0.58f));
        if (lod < 2)
            m.Pole([sail.Centre - across * yardHalf, sail.Centre, sail.Centre + across * yardHalf],
                   [yardRadius * 0.6f * thick, yardRadius * thick, yardRadius * 0.6f * thick], sides);
        else
            m.Pole(sail.Centre - across * yardHalf, sail.Centre + across * yardHalf,
                   yardRadius * thick, yardRadius * thick, 3);

        Vector3 At(float a, float b)
        {
            float half = float.Lerp(sail.Head, sail.Foot, b);
            // The foot is cut in an arch so that it clears the deck and one can see under it.
            float drop = sail.Drop * b - sail.Drop * 0.10f * b * b * (1 - a * a);
            float belly = sail.Belly * MathF.Sin(MathF.PI * MathF.Pow(b, 0.85f) * 0.84f) * (1 - 0.72f * a * a);
            return sail.Centre + new Vector3(0, -yardRadius * thick - drop, 0)
                + across * (a * half) + ahead * (belly + yardRadius * 0.5f);
        }

        float rope = RopeRadius(lod);
        if (furled)
        {
            Furled(m, sail.Centre - across * sail.Head * 0.97f, sail.Centre + across * sail.Head * 0.97f,
                   yardRadius * thick,
                   0.075f * MathF.Sqrt(sail.Drop * sail.Head) * 0.62f, colours, lod);
        }
        else
        {
            Cloth(m, At, SailCells(colours, lod, sail.Drop / (2 * sail.Head), sail.Head > 5.2f),
                  lod, sail.Head, sail.Drop);
            m.With(KitMaterial.Rope, Tint.Grey(0.8f));
            if (lod < 2)
                foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
                    m.Line(At(s, 1), sheets with { X = sheets.X * s }, rope);
        }
        if (lod < 2)
        {
            m.With(KitMaterial.Rope, Tint.Grey(0.8f));
            foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
            {
                Vector3 tip = sail.Centre + across * (s * yardHalf * 0.97f);
                m.Line(tip, mastTop, rope);
                if (lod == 0) m.Line(tip, braces with { X = braces.X * s }, rope);
            }
        }
    }

    private static void Furled(MoverMesh m, Vector3 a, Vector3 b, float yard,
                               float radius, RealmColours colours, int lod)
    {
        int pieces = lod == 0 ? Vector3.Distance(a, b) > 9.5f ? 10 : 6 : lod == 1 ? 5 : 1,
        sides = lod == 0 ? 6 : lod == 1 ? 5 : 3;
        Vector3 along = Vector3.Normalize(b - a), under = -Vector3.UnitY, aside = Vector3.Cross(along, -under);
        if (lod == 2) radius *= 1.3f;
        var rings = new Ring[pieces + 1];
        for (int i = 0; i <= pieces; i++)
        {
            float t = i / (float)pieces;
            // Pinched wherever a gasket ties it to the yard, slack in between, and thickest in the middle.
            float full = lod == 2 ? 1 : i % 2 == 0 ? 0.70f : 1;
            full *= 0.62f + 0.38f * MathF.Sin(MathF.PI * t);
            uint tint = colours.Pattern == SailPattern.Plain || lod == 2
                ? Tint.Mix(colours.Field, colours.Charge, lod == 2 ? 0.3f : 0)
                      : (i / 2) % 2 == 0 ? colours.Field : colours.Charge;
            Vector3 at = Vector3.Lerp(a, b, t) + under * (yard + radius * full * 0.80f);
            rings[i] = new Ring(at, aside * radius * full, Vector3.Cross(along, aside) * radius * full,
                                Tint.Scale(tint, i % 2 == 0 ? 0.75f : 0.97f));
        }
        m.With(KitMaterial.Canvas);
        m.Tube(rings, sides, true, true);
        if (lod > 0) return;
        m.With(KitMaterial.Rope);
        for (int i = 0; i <= pieces; i += 2)
        {
            Ring r = rings[i];
            float loop = r.Side.Length() + 0.035f;
            Vector3 mid = r.Centre + new Vector3(0, yard * 0.6f, 0);
            Vector3 side = Vector3.Normalize(r.Side), up = Vector3.UnitY;
            m.Tube([new Ring(mid - along * 0.05f, side * loop, Vector3.Cross(along, side) * (loop + yard * 0.8f),
                             Tint.Grey(0.8f)),
                    new Ring(mid + along * 0.05f, side * loop, Vector3.Cross(along, side) * (loop + yard * 0.8f),
                             Tint.Grey(0.8f))], 5, true, true);
        }
    }

    /// <summary>
    /// A three-cornered sail on a slanting yard.
    /// </summary>
    /// <param name="tack">The low front corner.</param>
    /// <param name="peak">The high after one, at the other end of the yard.</param>
    /// <param name="clew">The free corner, held by the sheet.</param>
    public static void Lateen(MoverMesh m, Vector3 tack, Vector3 peak,
                              Vector3 clew, float belly, RealmColours colours, bool furled, Vector3 sheet, int lod)
    {
        Vector3 yard = Vector3.Normalize(peak - tack);
        float thick = lod == 0 ? 1 : lod == 1 ? 1.3f : 2;
        m.With(KitMaterial.Timber, Tint.Rgb(0.86f, 0.74f, 0.58f));
        m.Pole(tack - yard * 0.4f, peak + yard * 0.4f, 0.12f * thick, 0.06f * thick, lod == 0 ? 6 : 3);
        Vector3 lee = Vector3.UnitX;
        Vector3 below = Vector3.Normalize(clew - Vector3.Lerp(tack, peak, 0.5f));
        if (furled)
        {
            Vector3 d = new(0, 0.02f, 0);
            Furled(m, tack + yard * 0.3f - d, peak - yard * 0.3f - d, 0.10f * thick, 0.24f, colours, lod);
            return;
        }
        Vector3 At(float a, float b)
        {
            // a runs from the tack to the leech, b from the yard down to the foot; all of a = -1 is the tack.
            float t = (a + 1) / 2;
            Vector3 p = Vector3.Lerp(tack, Vector3.Lerp(peak, clew, b), t);
            return p + below * 0.14f * thick * t
                + lee * (belly * MathF.Sin(MathF.PI * MathF.Min(1, t * 0.88f)) * MathF.Sin(MathF.PI * (0.12f
                                                                                                       + 0.76f * b)));
        }
        RealmColours cut = colours with { Pattern = colours.Pattern == SailPattern.Stripes
                                          ? SailPattern.Stripes : SailPattern.Halves };
        Cloth(m, At, SailCells(cut, lod, 1, false), lod, 3, 6, wedge: true);
        if (lod == 2) return;
        m.With(KitMaterial.Rope, Tint.Grey(0.8f));
        m.Line(clew, sheet, RopeRadius(lod));
    }

    // ---- sailcloth ----

    private readonly record struct Cell(Vector2[] Corners, uint Colour);

    /// <summary>
    /// The sail cut into convex pieces of one colour each, in the sail's own flat square (across -1..1,
    /// down 0..1). The device is sewn into the cloth, not laid over it, so there is nothing to
    /// z-fight and its edges stay sharp.
    /// </summary>
    private static List<Cell> SailCells(RealmColours c, int lod, float aspect, bool large)
    {
        int columns = lod == 0 ? large ? 6 : 4 : lod == 1 ? 4 : 1, rows = lod == 0 ? large ? 6 : 4 : lod == 1 ? 3 : 1;
        SailPattern pattern = c.Pattern;
        if (pattern == SailPattern.Stripes) columns = lod == 0 ? 7 : lod == 1 ? 5 : 3;
        if (pattern == SailPattern.Quarters) rows = lod == 0 ? rows : 2;
        if (pattern is SailPattern.Halves or SailPattern.Quarters && lod == 2) columns = 2;
        bool charged = pattern is SailPattern.Cross or SailPattern.Roundel or SailPattern.Lozenge
            or SailPattern.Saltire or SailPattern.Chevron;
        if (charged && lod == 1) columns = rows = 2;
        // From afar only the size of the patch of colour is left of a device, not its shape.
        if (charged && lod == 2 && pattern != SailPattern.Cross) pattern = SailPattern.Lozenge;

        uint Ground(int i, int j) => pattern switch
        {
            SailPattern.Stripes => i % 2 == 0 ? c.Field : c.Charge,
            SailPattern.Halves => 2 * i < columns ? c.Field : c.Charge,
            SailPattern.Quarters => 2 * i < columns == 2 * j < rows ? c.Field : c.Charge,
            _ => c.Field
        };

        // Half planes n.p <= d; a point belongs to a piece of the device when it satisfies all of them.
        // Heights are measured in half widths, so that a roundel is round.
        float tall = 2 * aspect;
        var device = new List<Vector3[]>();
        Vector3 Plane(float nx, float ny, float d) => new(nx, ny * tall, d + ny * tall * 0.47f);
        switch (pattern)
        {
            case SailPattern.Cross:
                device.Add([Plane(1, 0, 0.15f), Plane(-1, 0, 0.15f)]);
                if (lod < 2)
                {
                    device.Add([Plane(0, 1, 0.15f), Plane(0, -1, 0.15f), Plane(1, 0, -0.15f)]);
                    device.Add([Plane(0, 1, 0.15f), Plane(0, -1, 0.15f), Plane(-1, 0, -0.15f)]);
                }
                break;
            case SailPattern.Saltire:
                float k = 0.7071f, w = 0.13f;
                device.Add([Plane(k, k, w), Plane(-k, -k, w)]);
                device.Add([Plane(k, -k, w), Plane(-k, k, w), Plane(k, k, -w)]);
                device.Add([Plane(k, -k, w), Plane(-k, k, w), Plane(-k, -k, -w)]);
                break;
            case SailPattern.Roundel:
                var disc = new Vector3[lod == 0 ? 10 : 6];
                for (int i = 0; i < disc.Length; i++)
                {
                    float a = MathF.Tau * (i + 0.5f) / disc.Length;
                    disc[i] = Plane(MathF.Cos(a), MathF.Sin(a), 0.45f);
                }
                device.Add(disc);
                break;
            case SailPattern.Lozenge:
                float r = lod == 2 ? 0.50f : 0.42f;
                device.Add([Plane(0.78f, 0.62f, r), Plane(-0.78f, 0.62f, r),
                            Plane(0.78f, -0.62f, r), Plane(-0.78f, -0.62f, r)]);
                break;
            case SailPattern.Chevron:
                device.Add([Plane(0.6f, -0.8f, 0.26f), Plane(-0.6f, 0.8f, 0.02f), Plane(-1, 0, 0)]);
                device.Add([Plane(-0.6f, -0.8f, 0.26f), Plane(0.6f, 0.8f, 0.02f), Plane(1, 0, 0)]);
                break;
        }

        var cells = new List<Cell>();
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < columns; i++)
            {
                float a0 = -1 + 2f * i / columns, a1 = -1 + 2f * (i + 1) / columns,
                b0 = j / (float)rows, b1 = (j + 1f) / rows;
                var outside = new List<Vector2[]> { new Vector2[] { new(a0, b0),
                                                                    new(a1, b0), new(a1, b1), new(a0, b1) } };
                foreach (Vector3[] piece in device)
                {
                    var left = new List<Vector2[]>();
                    foreach (Vector2[] whole in outside)
                    {
                        Vector2[] rest = whole;
                        foreach (Vector3 plane in piece)
                        {
                            (Vector2[] within, Vector2[] beyond) = Split(rest, plane);
                            if (beyond.Length >= 3) left.Add(beyond);
                            rest = within;
                            if (rest.Length < 3) break;
                        }
                        if (rest.Length >= 3) cells.Add(new Cell(rest, c.Charge));
                    }
                    outside = left;
                }
                foreach (Vector2[] p in outside) cells.Add(new Cell(p, Ground(i, j)));
            }
        return Joined(cells);
    }

    /// <summary>
    /// Gives neighbouring pieces the same corners along the seam they share. The sail is curved, so a corner of
    /// one that lies halfway along a side of the other would leave a slit.
    /// </summary>
    private static List<Cell> Joined(List<Cell> cells)
    {
        static Vector2 Snap(Vector2 p) => new(MathF.Round(p.X * 4096) / 4096, MathF.Round(p.Y * 4096) / 4096);
        var corners = new HashSet<Vector2>();
        foreach (Cell cell in cells)
            for (int i = 0; i < cell.Corners.Length; i++)
                corners.Add(cell.Corners[i] = Snap(cell.Corners[i]));
        var joined = new List<Cell>(cells.Count);
        foreach (Cell cell in cells)
        {
            var p = new List<Vector2>();
            for (int i = 0; i < cell.Corners.Length; i++)
            {
                Vector2 a = cell.Corners[i], b = cell.Corners[(i + 1) % cell.Corners.Length], run = b - a;
                if (a == b) continue;
                p.Add(a);
                float length = run.LengthSquared();
                p.AddRange(corners.Where(q => q != a && q != b)
                                  .Select(q => (Point: q, T: Vector2.Dot(q - a, run) / length))
                                  .Where(q => q.T is > 0 and < 1 && Vector2.Distance(q.Point, a + run * q.T) < 1.5e-3f)
                                  .OrderBy(q => q.T).Select(q => q.Point));
            }
            if (p.Count < 3) continue;
            // Fanned out from a corner that is not in line with any two that follow each other.
            int best = -1;
            float widest = 1e-5f;
            for (int s = 0; s < p.Count; s++)
            {
                float least = float.MaxValue;
                for (int i = 1; i + 1 < p.Count; i++)
                {
                    Vector2 u = p[(s + i) % p.Count] - p[s], v = p[(s + i + 1) % p.Count] - p[s];
                    least = MathF.Min(least, MathF.Abs(u.X * v.Y - u.Y * v.X));
                }
                if (least > widest) (best, widest) = (s, least);
            }
            if (best >= 0)
                joined.Add(new Cell([.. Enumerable.Range(0, p.Count).Select(i => p[(best + i) % p.Count])],
                                    cell.Colour));
            else
            {
                Vector2 middle = Snap(p.Aggregate(Vector2.Zero, (sum, q) => sum + q) / p.Count);
                for (int i = 0; i < p.Count; i++)
                    joined.Add(new Cell([middle, p[i], p[(i + 1) % p.Count]], cell.Colour));
            }
        }
        return joined;
    }

    private static (Vector2[] Within, Vector2[] Beyond) Split(Vector2[] p, Vector3 plane)
    {
        const float near = 2e-3f;
        float Side(Vector2 q) => plane.X * q.X + plane.Y * q.Y - plane.Z;
        var within = new List<Vector2>();
        var beyond = new List<Vector2>();
        bool anyIn = false, anyOut = false;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Length];
            float da = Side(a), db = Side(b);
            if (da < -near) anyIn = true;
            if (da > near) anyOut = true;
            if (da <= near) within.Add(a);
            if (da >= -near) beyond.Add(a);
            if ((da < -near && db > near) || (da > near && db < -near))
            {
                Vector2 cut = Vector2.Lerp(a, b, da / (da - db));
                within.Add(cut);
                beyond.Add(cut);
            }
        }
        return (anyIn ? [.. within] : [], anyOut ? [.. beyond] : []);
    }

    /// <summary>
    /// Both faces of a sail, a finger apart. Of two faces so close only the one turned to the camera should be
    /// drawn: with back faces culled there is nothing for them to fight over.
    /// </summary>
    private static void Cloth(MoverMesh m, Func<float, float, Vector3> at,
                              List<Cell> cells, int lod, float half, float drop, bool wedge = false)
    {
        const float apart = 0.012f;
        Vector3 Normal(float a, float b)
        {
            const float e = 0.01f;
            float a0 = MathF.Max(wedge ? -0.98f : -1, a - e), a1 = MathF.Min(1, MathF.Max(a0 + e, a + e)),
            b0 = MathF.Max(0, b - e), b1 = MathF.Min(1, b + e);
            float am = MathF.Max(a0, a);
            // Across x down points to the back of the sail; the front is the other way.
            return Vector3.Normalize(Vector3.Cross(at(am, b1) - at(am, b0), at(a1, b) - at(a0, b)));
        }
        m.With(KitMaterial.Canvas);
        foreach (float face in (ReadOnlySpan<float>)[1f, -1f])
        {
            var seen = new Dictionary<(Vector2, uint), uint>();
            uint Corner(Vector2 p, uint colour)
            {
                if (seen.TryGetValue((p, colour), out uint i)) return i;
                Vector3 n = Normal(p.X, p.Y) * face;
                // Cloth is grubbier along the yard and the foot, and the lee side is in its own shade.
                float worn = 1 - 0.13f * MathF.Pow(MathF.Abs(2 * p.Y - 1), 3);
                i = m.Corner(at(p.X, p.Y) + n * apart, n, new Vector2(p.Y * drop, p.X * half),
                             Tint.Scale(colour, worn * (face > 0 ? 1 : 0.90f)));
                seen[(p, colour)] = i;
                return i;
            }
            foreach (Cell cell in cells)
                for (int i = 1; i + 1 < cell.Corners.Length; i++)
                {
                    Vector2 a = cell.Corners[0], b = cell.Corners[i], c = cell.Corners[i + 1];
                    if (Vector3.Cross(at(b.X, b.Y) - at(a.X, a.Y), at(c.X, c.Y) - at(a.X, a.Y)).Length() < 2e-5f)
                        continue;
                    if (face > 0) m.Triangle(Corner(a, cell.Colour), Corner(c, cell.Colour), Corner(b, cell.Colour));
                    else m.Triangle(Corner(a, cell.Colour), Corner(b, cell.Colour), Corner(c, cell.Colour));
                }
        }
        if (lod > 0) return;

        // The bolt rope closes the edge between the two faces.
        m.With(KitMaterial.Rope);
        void Edge(Func<float, Vector2> line, int pieces)
        {
            Vector3 Rim(int i, int k)
            {
                Vector2 p = line(i / (float)pieces);
                return at(p.X, p.Y) + Normal(p.X, p.Y) * (k == 0 ? apart : -apart);
            }
            m.Sheet(pieces + 1, 2, Rim, (i, k) => new Vector2(i * 0.5f, k * 0.03f));
        }
        Edge(t => new Vector2(1, t), 8);
        if (!wedge) Edge(t => new Vector2(-1, 1 - t), 8);
        Edge(t => new Vector2(1 - 2 * t, 1), 8);
        Edge(t => new Vector2(-1 + 2 * t, 0), 6);
    }

    // ---- standing rigging ----

    /// <summary>Shrouds from the mast down to the ship's side, with ratlines to climb by close up.</summary>
    /// <param name="feet">Along the ship on the port side, in order; mirrored.</param>
    public static void Shrouds(MoverMesh m, Vector3 top, ReadOnlySpan<Vector3> feet, bool ratlines, int lod)
    {
        float rope = RopeRadius(lod);
        m.With(KitMaterial.Rope, Tint.Rgb(0.42f, 0.36f, 0.30f));
        foreach (float s in (ReadOnlySpan<float>)[1f, -1f])
        {
            for (int i = 0; i < feet.Length; i++)
            {
                if (lod > 0 && i % 2 == 1 && feet.Length > 2) continue;
                m.Line(feet[i] with { X = feet[i].X * s }, top, rope);
            }
            if (!ratlines || lod > 0 || feet.Length < 2) continue;
            for (int k = 1; k <= 7; k++)
            {
                float t = k * 0.105f;
                Vector3 a = Vector3.Lerp(feet[0], top, t), b = Vector3.Lerp(feet[^1], top, t);
                m.Line(a with { X = a.X * s }, b with { X = b.X * s }, rope * 0.6f);
            }
        }
    }

    public static void Stay(MoverMesh m, Vector3 a, Vector3 b, int lod)
    {
        m.With(KitMaterial.Rope, Tint.Rgb(0.42f, 0.36f, 0.30f));
        m.Line(a, b, RopeRadius(lod));
    }

    /// <summary>
    /// A long streamer at the masthead. It flies ahead, since the wind that fills the sails comes from
    /// behind.
    /// </summary>
    public static void Pennant(MoverMesh m, Vector3 at, float length, float height, RealmColours colours, int lod)
    {
        m.Streamer(at, new Vector3(length * 0.34f, 0, length * 0.94f),
                   height, length * 0.055f, colours.Strong, Tint.Mix(colours.Strong, colours.Pale, 0.6f),
                   lod == 0 ? 7 : lod == 1 ? 3 : 1, 0.02f);
        m.Anchor("flag", at, Vector3.UnitY);
    }
}
