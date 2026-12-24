// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// The shape of a hull, as a function: how far out the planking is for every station along the ship and
/// every height from keel to sheer. Everything that touches the hull (rails, decks, bulwarks, the
/// feet of the shrouds) asks this rather than the triangles, so it all lands on the same surface at
/// every level of detail.
///
/// Station u runs from -1 at the stern to +1 at the bow, h from 0 at the keel to 1 at the sheer.
/// Points are given for the port side, +X.
/// </summary>
internal sealed class HullForm
{
    public required float HalfBeam { get; init; }
    /// <summary>Height of the keel and of the sheer line at a station.</summary>
    public required Func<float, float> KeelLine { get; init; }
    public required Func<float, float> SheerLine { get; init; }
    /// <summary>The profiles of stern and stem: where they are along the ship at a given height.</summary>
    public required Func<float, float> Stern { get; init; }
    public required Func<float, float> Bow { get; init; }
    /// <summary>The midship section as (h, share of the half beam), h rising from 0 to 1.</summary>
    public required Vector2[] Section { get; init; }
    /// <summary>How much of the midship width is left at (station, h): 0 closes the hull to a stem.</summary>
    public required Func<float, float, float> Plan { get; init; }

    public float Width(float h)
    {
        h = Math.Clamp(h, 0, 1);
        int i = 0;
        while (i + 2 < Section.Length && Section[i + 1].X < h) i++;
        Vector2 a = Section[i], b = Section[i + 1];
        return a.Y + (b.Y - a.Y) * Math.Clamp((h - a.X) / (b.X - a.X), 0, 1);
    }

    private float[] _u = [], _h = [];
    private Vector3[] _grid = [];

    /// <summary>
    /// The same hull as the flat pieces it is going to be drawn with. With few stations the planking cuts
    /// corners that the true curve does not, and a deck fitted to the curve would come out through it.
    /// </summary>
    public HullForm Cut(float[] u, float[] rows)
    {
        HullForm cut = (HullForm)MemberwiseClone();
        var grid = new Vector3[u.Length * rows.Length];
        for (int i = 0; i < u.Length; i++)
            for (int j = 0; j < rows.Length; j++) grid[i * rows.Length + j] = Smooth(u[i], rows[j]);
        (cut._u, cut._h, cut._grid) = (u, rows, grid);
        return cut;
    }

    public float Keel(float u) => At(u, 0).Y;
    public float Sheer(float u) => At(u, 1).Y;

    public Vector3 At(float u, float h, float inset = 0)
    {
        Vector3 p = _grid.Length == 0 ? Smooth(u, h) : Facet(u, h);
        return p with { X = MathF.Max(0, p.X - inset) };
    }

    private Vector3 Smooth(float u, float h)
    {
        float y = float.Lerp(KeelLine(u), SheerLine(u), h);
        // The two halves have to meet in exactly the same point on the centreline to be watertight.
        float x = MathF.Abs(u) >= 1 && Plan(u, h) <= 0.001f ? 0 : HalfBeam * Width(h) * MathF.Max(0, Plan(u, h));
        return new Vector3(x, y, float.Lerp(Stern(y), Bow(y), (u + 1) / 2));
    }

    private Vector3 Facet(float u, float h)
    {
        (int i, float s) = Cell(_u, u);
        (int j, float t) = Cell(_h, h);
        int n = _h.Length;
        // Exactly the grid's own point on a line of the grid, or the hull would open up along it.
        Vector3 Along(int row) => s <= 0 ? _grid[i * n + row] : s >= 1
            ? _grid[(i + 1) * n + row] : Vector3.Lerp(_grid[i * n + row], _grid[(i + 1) * n + row], s);
        return t <= 0 ? Along(j) : t >= 1 ? Along(j + 1) : Vector3.Lerp(Along(j), Along(j + 1), t);

        static (int, float) Cell(float[] at, float v)
        {
            int k = 0;
            while (k + 2 < at.Length && at[k + 1] <= v) k++;
            return (k, Math.Clamp((v - at[k]) / (at[k + 1] - at[k]), 0, 1));
        }
    }

    public Vector3 AtHeight(float u, float y, float inset = 0)
    {
        float keel = Keel(u);
        return At(u, Math.Clamp((y - keel) / (Sheer(u) - keel), 0, 1), inset) with { Y = y };
    }

    /// <summary>The heights of a cut hull's plank edges, from the lowest one the lining has to go down to.</summary>
    public float[] Lined(float[] u, Func<float, float> deck)
    {
        int first = _h.Length - 2;
        while (first > 0 && u.Any(at => At(at, _h[first]).Y > deck(at))) first--;
        return _h[first..];
    }

    /// <summary>The station at which a given height is at a given distance along the ship.</summary>
    public float Station(float z, float y)
    {
        float aft = -1, fore = 1;
        for (int i = 0; i < 22; i++)
        {
            float mid = (aft + fore) / 2;
            if (AtHeight(mid, y).Z < z) aft = mid;
            else fore = mid;
        }
        return (aft + fore) / 2;
    }

    /// <summary>Stations that crowd towards the ends, where a bluff bow does all its turning.</summary>
    public static float[] Stations(int half, params ReadOnlySpan<float> also)
    {
        var u = new List<float>();
        for (int i = -half; i <= half; i++)
            u.Add(Math.Abs(i) == half ? Math.Sign(i) : MathF.Sin(MathF.PI / 2 * i / half));
        foreach (float extra in also)
        {
            // An existing station gives way to one that was asked for, or there would be slivers between them.
            u.RemoveAll(v => MathF.Abs(v) < 1 && MathF.Abs(v - extra) < 0.35f / half);
            u.Add(extra);
        }
        u.Sort();
        return [.. u];
    }
}

/// <summary>Planks, rails, decks and castles.</summary>
internal static class Shipwright
{
    /// <summary>
    /// The outer skin, one strip per strake so that every plank edge shows as an edge. In a clinker hull each
    /// strake overlaps the one below it, and the shadow it throws on that one is painted in: the step
    /// itself is five centimetres, gone from any distance, while the line it draws is not.
    /// </summary>
    public static void Planking(MoverMesh m, HullForm hull, float[] u,
                                float[] rows, uint wood, uint bottom, bool clinker,
                                ref MoverRng rng, uint? topStrake = null)
    {
        for (int r = 0; r + 1 < rows.Length; r++)
        {
            int strake = r;
            uint plank = Tint.Scale(topStrake is { } painted && r == rows.Length - 2 ? painted : wood,
                                    rng.Range(0.92f, 1.06f));
            float shadow = clinker ? 0.62f : 0.84f;
            uint Shade(int k, int c)
            {
                float y = hull.At(u[c], rows[strake + k]).Y;
                uint t = Tint.Mix(bottom, plank, Math.Clamp((y + 0.05f) / 0.30f, 0, 1));
                return k == 1 ? Tint.Scale(t, shadow) : t;
            }
            m.With(KitMaterial.Planks);
            m.BothSides(() => m.Sheet(2, u.Length, (k, c) => hull.At(u[c], rows[strake + k]),
                                      (k, c) => new Vector2(hull.At(u[c], rows[strake + k]).Z, rows[strake + k] * 4),
                                      Shade));
        }
        // A blunt end is closed by a transom, plank for plank.
        foreach (float end in (ReadOnlySpan<float>)[-1f, 1f])
        {
            if (hull.Plan(end, 1) <= 0.001f) continue;
            for (int r = 0; r + 1 < rows.Length; r++)
            {
                Vector3 a = hull.At(end, rows[r]), b = hull.At(end, rows[r + 1]);
                if (b.X < 1e-4f) continue;
                Vector3 a2 = a with { X = -a.X }, b2 = b with { X = -b.X };
                uint t = Tint.Mix(bottom, wood, Math.Clamp((a.Y + 0.05f) / 0.30f, 0, 1));
                m.With(KitMaterial.Planks, Tint.Scale(t, rng.Range(0.85f, 1)));
                if (end < 0) m.Quad(a, a2, b2, b);
                else m.Quad(a2, a, b, b2);
            }
        }
    }

    /// <summary>A timber that follows the hull a little proud of it: a wale or a rubbing strake.</summary>
    public static void Wale(MoverMesh m, HullForm hull, float[] u, Func<float,
                            float> h, float height, float proud, uint tint)
    {
        m.With(KitMaterial.Timber, tint);
        Vector3 At(int c, float dy, float outward)
        {
            float half = height / (hull.Sheer(u[c]) - hull.Keel(u[c])) / 2;
            Vector3 p = hull.At(u[c], Math.Clamp(h(u[c]) + dy * half, 0, 1));
            return p with { X = p.X + outward };
        }
        Vector2 Uv(int k, int c) => new(hull.At(u[c], 0.5f).Z, k * height);
        m.BothSides(() =>
        {
            m.Sheet(2, u.Length, (k, c) => At(c, k == 0 ? -1 : 1, proud), Uv);
            m.Sheet(2, u.Length, (k, c) => At(c, 1, k == 0 ? proud : -0.03f), Uv);
            m.Sheet(2, u.Length, (k, c) => At(c, -1, k == 0 ? -0.03f : proud), Uv);
            // On a transom the timber ends in the open.
            if (hull.Plan(-1, 1) > 0.001f)
                m.Quad(At(0, -1, proud), At(0, -1, -0.03f), At(0, 1, -0.03f), At(0, 1, proud));
        });
    }

    /// <summary>The cap on top of the bulwark, which covers the thickness of the planking.</summary>
    public static void Rail(MoverMesh m, HullForm hull, float[] u, float width, float height, uint tint, int lod)
    {
        m.With(KitMaterial.Timber, tint);
        Vector3 At(int c, bool outer, bool top)
        {
            Vector3 p = hull.At(u[c], 1);
            return new Vector3(outer ? p.X + 0.05f : MathF.Max(0, p.X - width),
                               p.Y + (top ? height * 0.4f : -height * 0.6f), p.Z);
        }
        Vector2 Uv(int k, int c) => new(hull.At(u[c], 1).Z, k * width);
        m.BothSides(() =>
        {
            m.Sheet(2, u.Length, (k, c) => At(c, k == 0, true), Uv);
            if (lod < 2) m.Sheet(2, u.Length, (k, c) => At(c, true, k == 1), Uv);
            if (lod < 2) m.Sheet(2, u.Length, (k, c) => At(c, false, k == 0), Uv);
            if (lod < 1) m.Sheet(2, u.Length, (k, c) => At(c, k == 1, false), Uv);
        });
        foreach (float end in (ReadOnlySpan<float>)[-1f, 1f])
        {
            if (hull.Plan(end, 1) <= 0.001f || MathF.Abs((end < 0 ? u[0] : u[^1]) - end) > 1e-4f) continue;
            // Across the transom. A hair higher than the sides, so that the corners do not fight.
            Vector3 p = hull.At(end, 1) + new Vector3(0.05f, -height * 0.1f + 0.004f, end * (0.05f - width / 2));
            m.Beam(p, p with { X = -p.X }, width, height, Vector3.UnitY);
        }
    }

    /// <summary>
    /// The inside of the bulwark, from the rail down past the deck or the bottom boards. It is cut into the same
    /// triangles as the planking, thickness for thickness: the pieces of a hull are not flat, and two
    /// linings of one that are split along different diagonals come out through each other.
    /// </summary>
    public static void Inside(MoverMesh m, HullForm hull, float[] u, Func<float,
                              float> deck, float thickness, uint tint)
    {
        float[] rows = hull.Lined(u, deck);
        m.With(KitMaterial.Planks);
        Vector3 At(int c, int k) => hull.At(u[c], rows[k], thickness);
        uint Shade(int k) => Tint.Scale(tint, float.Lerp(0.55f, 0.82f, k / (rows.Length - 1f)));
        m.BothSides(() => m.Sheet(u.Length, rows.Length, At, (c, k) => new Vector2(At(c, k).Z, At(c, k).Y),
                                  (_, k) => Shade(k)));
        for (int c = 0; c < u.Length; c++)
        {
            Vector3 rim = At(c, rows.Length - 1);
            uint port = m.Corner(rim, Vector3.UnitY, default, tint);
            m.Corner(rim with { X = -rim.X }, Vector3.UnitY, default, tint);
            if (c > 0) m.Mesh.Lid.AddRange([port - 2, port - 1, port, port, port - 1, port + 1]);
        }
        foreach (float end in (ReadOnlySpan<float>)[-1f, 1f])
        {
            if (hull.Plan(end, 1) <= 0.001f) continue;
            int c = end < 0 ? 0 : u.Length - 1;
            Vector3 inward = new(0, 0, -end * thickness);
            for (int k = 0; k + 1 < rows.Length; k++)
            {
                Vector3 low = At(c, k) + inward, top = At(c, k + 1) + inward;
                m.Colour = Tint.Scale(tint, 0.7f);
                if (end < 0) m.Quad(low with { X = -low.X }, low, top, top with { X = -top.X });
                else m.Quad(low, low with { X = -low.X }, top with { X = -top.X }, top);
            }
        }
    }

    public readonly record struct Hatch(float Aft, float Fore, float Half, float Floor);

    /// <summary>
    /// The deck, with a hole in it where the hold is open. The stations at both ends of the hatch have to
    /// be among <paramref name="u"/>.
    /// </summary>
    public static void Deck(MoverMesh m, HullForm hull, float[] u, Func<float,
                            float> deck, float thickness, uint tint, Hatch? hatch = null)
    {
        // Its edge runs on under the lining, so that there is nothing to see down between them.
        Vector3 Edge(float at) => hull.AtHeight(at, deck(at), thickness * 0.4f);
        m.With(KitMaterial.Planks, tint);
        for (int c = 0; c + 1 < u.Length; c++)
        {
            Vector3 a = Edge(u[c]), b = Edge(u[c + 1]);
            Vector3 a2 = a with { X = -a.X }, b2 = b with { X = -b.X };
            if (hatch is { } w && u[c] >= w.Aft - 1e-4f && u[c + 1] <= w.Fore + 1e-4f)
            {
                Vector3 ha = a with { X = w.Half }, hb = b with { X = w.Half };
                Vector3 ha2 = a with { X = -w.Half }, hb2 = b with { X = -w.Half };
                m.Quad(ha, hb, b, a);
                m.Quad(a2, b2, hb2, ha2);
                // Down into the hold.
                uint dark = Tint.Scale(tint, 0.42f);
                m.Quad(ha with { Y = w.Floor }, hb with { Y = w.Floor }, hb, ha, dark);
                m.Quad(hb2 with { Y = w.Floor }, ha2 with { Y = w.Floor }, ha2, hb2, dark);
                m.Quad(ha2 with { Y = w.Floor }, hb2 with { Y = w.Floor },
                       hb with { Y = w.Floor }, ha with { Y = w.Floor }, Tint.Scale(tint, 0.30f));
                if (u[c] <= w.Aft + 1e-4f) m.Quad(ha2 with { Y = w.Floor }, ha with { Y = w.Floor }, ha, ha2, dark);
                if (u[c + 1] >= w.Fore - 1e-4f)
                    m.Quad(hb with { Y = w.Floor }, hb2 with { Y = w.Floor }, hb2, hb, dark);
            }
            else
                m.Quad(a2, b2, b, a);
        }
    }

    public static void Coaming(MoverMesh m, float z0, float z1, float half, float y, float height, uint tint)
    {
        m.With(KitMaterial.Timber, tint);
        const float t = 0.12f;
        m.Box(new(half - 0.01f, y - 0.03f, z0 - t), new(half + t, y + height, z1 + t), MoverMesh.Sides.Bottom);
        m.Box(new(-half - t, y - 0.03f, z0 - t), new(-half + 0.01f, y + height, z1 + t), MoverMesh.Sides.Bottom);
        m.Box(new(-half + 0.01f, y - 0.03f, z0 - t), new(half - 0.01f, y + height * 0.96f, z0 + 0.01f),
              MoverMesh.Sides.Bottom | MoverMesh.Sides.Left | MoverMesh.Sides.Right);
        m.Box(new(-half + 0.01f, y - 0.03f, z1 - 0.01f), new(half - 0.01f, y + height * 0.96f, z1 + t),
              MoverMesh.Sides.Bottom | MoverMesh.Sides.Left | MoverMesh.Sides.Right);
    }

    /// <summary>
    /// Sternpost, keel and stem as one squared timber standing proud of the planking, so that the seam
    /// where the two sides meet is covered from the outside and the hull has a cutwater.
    /// </summary>
    /// <param name="aboveStern">How far the sternpost stands up past the sheer.</param>
    /// <param name="aboveBow">The same for the stem.</param>
    /// <param name="loose">How far the timber may stray from the seam to be made of fewer pieces.</param>
    public static void Backbone(MoverMesh m, HullForm hull, float[] u,
                                float[] rows, float loose, float half, float proud,
                                float aboveStern, float aboveBow, uint tint)
    {
        var seam = new List<Vector3>();
        for (int j = rows.Length - 1; j > 0; j--) seam.Add(hull.At(-1, rows[j]));
        foreach (float station in u) seam.Add(hull.At(station, 0));
        for (int j = 1; j < rows.Length; j++) seam.Add(hull.At(1, rows[j]));
        Vector3 Past(Vector3 end, Vector3 before, float above) => end + (end - before) * (above / (end.Y - before.Y));
        seam[0] = Past(seam[0], seam[1], aboveStern);
        seam[^1] = Past(seam[^1], seam[^2], aboveBow);

        var path = new List<Vector3> { seam[0] };
        Thin(0, seam.Count - 1);
        void Thin(int a, int b)
        {
            Vector3 run = Vector3.Normalize(seam[b] - seam[a]);
            int far = -1;
            float most = loose;
            for (int i = a + 1; i < b; i++)
            {
                float off = Vector3.Cross(seam[i] - seam[a], run).Length();
                if (off > most) (far, most) = (i, off);
            }
            if (far < 0) { path.Add(seam[b]); return; }
            Thin(a, far);
            Thin(far, b);
        }
        var outer = new Vector3[path.Count];
        var inner = new Vector3[path.Count];
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 before = i > 0 ? Vector3.Normalize(path[i] - path[i - 1]) : default;
            Vector3 after = i + 1 < path.Count ? Vector3.Normalize(path[i + 1] - path[i]) : default;
            Vector3 along = Vector3.Normalize(before + after);
            // The timber runs down the stern, forward and up the stem; turning that by a quarter points out of the
            // ship.
            var away = new Vector3(0, -along.Z, along.Y);
            float corner = i > 0 && i + 1 < path.Count ? 1 / MathF.Max(0.6f, Vector3.Dot(along, after)) : 1;
            outer[i] = path[i] + away * proud * corner;
            inner[i] = path[i] - away * 0.10f * corner;
        }
        Vector3 x = new(half, 0, 0);
        m.With(KitMaterial.Timber, tint);
        for (int i = 0; i + 1 < path.Count; i++)
        {
            m.Quad(outer[i] + x, outer[i + 1] + x, outer[i + 1] - x, outer[i] - x);
            m.Quad(inner[i] - x, inner[i + 1] - x, inner[i + 1] + x, inner[i] + x);
            m.Quad(inner[i] + x, inner[i + 1] + x, outer[i + 1] + x, outer[i] + x);
            m.Quad(outer[i] - x, outer[i + 1] - x, inner[i + 1] - x, inner[i] - x);
        }
        m.Quad(inner[0] - x, inner[0] + x, outer[0] + x, outer[0] - x);
        m.Quad(outer[^1] - x, outer[^1] + x, inner[^1] + x, inner[^1] - x);
    }

    // ---- castles ----

    /// <summary>
    /// A closed outline seen from above, going forward along the port side and back along the starboard
    /// one, as the walls of a castle need it.
    /// </summary>
    public static Vector3[] Outline(ReadOnlySpan<Vector3> port)
    {
        var loop = new List<Vector3>();
        foreach (Vector3 p in port) loop.Add(p);
        for (int i = port.Length - 1; i >= 0; i--)
            if (port[i].X > 1e-3f) loop.Add(port[i] with { X = -port[i].X });
        return [.. loop];
    }

    /// <summary>
    /// A walled platform: outer planking from the lower outline to the upper, a deck inside and the inner
    /// face of the parapet.
    /// </summary>
    /// <param name="parapet">How far the wall stands above the deck.</param>
    public static void Castle(MoverMesh m, Vector3[] lower, Vector3[] upper,
                              float parapet, uint wood, uint band, uint deck, int lod, bool underside)
    {
        int n = lower.Length;
        Vector3 Inner(int i)
        {
            Vector3 before = Level(upper[i] - upper[(i + n - 1) % n]), after = Level(upper[(i + 1) % n] - upper[i]);
            Vector3 inward = Level(new Vector3(before.Z + after.Z, 0, -before.X - after.X)) * -1;
            float corner = MathF.Min(2.2f,
                                     1 / MathF.Max(0.3f, Vector3.Dot(inward, -new Vector3(after.Z, 0, -after.X))));
            return upper[i] + inward * 0.13f * corner;
        }
        static Vector3 Level(Vector3 v) => Vector3.Normalize(v with { Y = 0 });

        // The inner face leans as the outer one does, or the foot of a wall that flares would come through it.
        Vector3 Foot(int i) => Inner(i) + Vector3.Lerp(lower[i], upper[i], Share(i)) - upper[i];
        float Share(int i) => 1 - parapet / MathF.Max(parapet + 0.01f, upper[i].Y - lower[i].Y);
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            // Two courses: bare wood below, the parapet in the owner's colour.
            Vector3 mi = Vector3.Lerp(lower[i], upper[i], Share(i)), mj = Vector3.Lerp(lower[j], upper[j], Share(j));
            m.With(KitMaterial.Planks, wood);
            if (lod < 2)
            {
                m.Quad(lower[j], lower[i], mi, mj, Tint.Scale(wood, 0.88f));
                m.Quad(mj, mi, upper[i], upper[j], band);
                m.Quad(Inner(i), Inner(j), upper[j], upper[i], Tint.Scale(wood, 1.05f));
                m.Quad(Foot(i), Foot(j), Inner(j), Inner(i), Tint.Scale(wood, 0.7f));
            }
            else
                m.Quad(lower[j], lower[i], upper[i], upper[j], Tint.Mix(wood, band, 0.4f));
        }
        var floor = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            int k = n - 1 - i;
            floor[i] = lod < 2 ? Foot(k) : upper[k];
        }
        m.With(KitMaterial.Planks, deck);
        // Laid athwart from wall to wall: the plan may be hollow along the sides, which a fan from one corner would not
        // follow.
        for (int i = 0; i + 1 < n - 1 - i; i++)
            if (i + 1 == n - 2 - i) m.Flat([floor[i], floor[i + 1], floor[n - 1 - i]]);
            else m.Quad(floor[i], floor[i + 1], floor[n - 2 - i], floor[n - 1 - i]);
        if (underside)
        {
            m.With(KitMaterial.Planks, Tint.Scale(deck, 0.5f));
            m.Flat(lower);
        }
    }

    /// <summary>The square teeth along the top of a parapet.</summary>
    public static void Merlons(MoverMesh m, Vector3[] outline, float spacing,
                               float height, uint tint, int skipEdge = -1)
    {
        m.With(KitMaterial.Planks, tint);
        for (int i = 0; i < outline.Length; i++)
        {
            if (i == skipEdge) continue;
            Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
            Vector3 along = b - a;
            float length = along.Length();
            int count = Math.Max(1, (int)MathF.Round(length / spacing));
            along /= length;
            Vector3 inward = Vector3.Normalize(new Vector3(-along.Z, 0, along.X));
            for (int k = 0; k < count; k++)
            {
                Vector3 mid = a + along * (length * (k + 0.5f) / count)
                    + inward * 0.066f + new Vector3(0, height / 2 - 0.01f, 0);
                float half = length / count * 0.29f;
                m.Beam(mid - along * half, mid + along * half, 0.115f, height, Vector3.UnitY, bottom: false);
            }
        }
    }

    /// <summary>Shields hung along a wall, each parted down the middle in the two colours.</summary>
    /// <param name="up">The way up the wall, if it leans.</param>
    public static void Pavises(MoverMesh m, Vector3 a, Vector3 b, int count,
                               float size, uint left, uint right, Vector3? up = null)
    {
        Vector3 along = Vector3.Normalize(b - a), rise = up is { } lean ? Vector3.Normalize(lean) : Vector3.UnitY;
        Vector3 outward = Vector3.Normalize(Vector3.Cross(rise, along));
        m.With(KitMaterial.Cloth);
        for (int k = 0; k < count; k++)
        {
            Vector3 c = Vector3.Lerp(a, b, (k + 0.5f) / count) + outward * 0.03f;
            Vector3 x = along * size * 0.40f, y = rise * (size * 0.5f), ridge = outward * 0.07f;
            (uint t0, uint t1) = k % 2 == 0 ? (left, right) : (right, left);
            m.Flat([c - y, c - y * 0.1f - x, c + y - x, c + y + ridge], t0);
            m.Flat([c + y + ridge, c + y + x, c - y * 0.1f + x, c - y], t1);
            m.Flat([c + y + x, c + y + ridge, c + y - x], t0);
        }
    }
}
