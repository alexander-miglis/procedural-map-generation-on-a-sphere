using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Landscape.Towns;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Tents and what goes with them, and the goods that stand about in a town. This file has the way in and
/// the small things the others are put together from: poles, ropes, cloth, sacks, casks, wheels, arms.
/// </summary>
public static partial class Architecture
{
    /// <summary>
    /// The maker of everything from <see cref="Structure.Tent"/> on. A town or camp uses about five of each,
    /// so the seed picks one of five forms outright; what is left to chance is measure and wear.
    /// </summary>
    private static KitMesh FieldKit(Structure what, int seed, int lod)
    {
        var m = new Mason(what.ToString(), seed, lod);
        var rng = new Rng(unchecked(seed * 64 + (int)what));
        int form = (int)((uint)seed % 5);
        switch (what)
        {
            case Structure.Tent: SoldiersTent(m, rng, form); break;
            case Structure.CommandTent: CommandTent(m, rng, form); break;
            case Structure.CampFire: CampFire(m, rng, form); break;
            case Structure.WeaponRack: WeaponRack(m, rng, form); break;
            case Structure.WarBanner: WarBanner(m, rng, form); break;
            case Structure.Stakes: Stakes(m, rng, form); break;
            case Structure.SupplyWagon: SupplyWagon(m, rng, form); break;
            case Structure.HorseLine: HorseLine(m, rng, form); break;
            case Structure.CargoCrates: CargoCrates(m, rng, form); break;
            case Structure.Barrels: Barrels(m, rng, form); break;
            case Structure.Sacks: Sacks(m, rng, form); break;
            case Structure.TimberStack: TimberStack(m, rng, form); break;
            case Structure.WoolBales: WoolBales(m, rng, form); break;
            case Structure.FishRack: FishRack(m, rng, form); break;
            case Structure.Pillory: Pillory(m, rng, form); break;
            case Structure.Bench: Bench(m, rng, form); break;
            case Structure.LeanTo: LeanTo(m, rng, form); break;
            case Structure.Signpost: Signpost(m, rng, form); break;
            default: HandCart(m, rng, form); break;
        }
        var (width, depth) = Footprint.Of(what);
        m.Mesh.Footprint = new Vector2((float)width / 2, (float)depth / 2);
        return m.Mesh;
    }

    // ---- What it is painted with ------------------------------------------------------------------

    /// <summary>Polished metal goes on plaster as well: the photograph of iron is of a rusty bar, nearly black.</summary>
    private static readonly uint Gilt = Rgb(1.00f, 0.74f, 0.26f), Steel = Rgb(0.60f, 0.63f, 0.68f);
    private static readonly uint Char = Rgb(0.26f, 0.22f, 0.20f);
    /// <summary>Freshly cut wood, on plaster: the photographs of timber are all of old wood.</summary>
    private static readonly uint Sapwood = Rgb(0.92f, 0.74f, 0.52f);

    private static uint CampWood(Rng rng) => Times(Choose(rng,
        [Rgb(0.95f, 0.92f, 0.86f), Rgb(0.90f, 0.76f, 0.60f), Rgb(0.78f, 0.66f, 0.54f), Rgb(1.00f, 0.90f, 0.72f)]), Draw(rng, 0.9f, 1));

    private static uint Sacking(Rng rng) => Times(Choose(rng,
        [Rgb(0.86f, 0.76f, 0.58f), Rgb(0.78f, 0.68f, 0.50f), Rgb(0.95f, 0.88f, 0.74f), Rgb(0.72f, 0.60f, 0.44f)]), Draw(rng, 0.9f, 1));

    /// <summary>
    /// Metal or fur against a colour, as heralds want it. Tent and banner of the same seed are of one lord.
    /// </summary>
    private static (uint Field, uint Charge) Livery(int form) => form switch
    {
        0 => (Rgb(0.70f, 0.11f, 0.09f), Rgb(0.99f, 0.95f, 0.86f)),
        1 => (Rgb(0.13f, 0.24f, 0.54f), Rgb(0.98f, 0.74f, 0.24f)),
        2 => (Rgb(0.13f, 0.36f, 0.20f), Rgb(0.99f, 0.96f, 0.88f)),
        3 => (Rgb(0.72f, 0.12f, 0.09f), Rgb(0.98f, 0.74f, 0.24f)),
        _ => (Rgb(0.15f, 0.14f, 0.16f), Rgb(0.98f, 0.76f, 0.28f))
    };

    // ---- Poles, logs and ropes ----------------------------------------------------------------------

    private enum Cut { Open, Tip, Both }

    /// <summary>A round body along a line of points: a pole, a log, a rope. It has to begin with some thickness.</summary>
    // cut: Colour of the sawn ends, or 0 for the same as the skin.
    private static void CampTube(Mason m, KitMaterial material, uint tint, ReadOnlySpan<Vector3> path, ReadOnlySpan<float> radii,
                                 int sides, Cut ends = Cut.Both, uint cut = 0)
    {
        int n = path.Length;
        var skin = new Vector3[sides + 1, n];
        Vector3 side = default;
        for (int j = 0; j < n; j++)
        {
            Vector3 along = Vector3.Normalize(path[Math.Min(j + 1, n - 1)] - path[Math.Max(j - 1, 0)]);
            side = j == 0 ? Vector3.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY, along) : side - along * Vector3.Dot(side, along);
            side = Vector3.Normalize(side);
            Vector3 up = Vector3.Cross(along, side);
            float r = radii[Math.Min(j, radii.Length - 1)];
            for (int i = 0; i <= sides; i++)
            {
                var (s, c) = MathF.SinCos(MathF.Tau * (i % sides) / sides);
                skin[i, j] = path[j] + (side * c + up * s) * r;
            }
        }
        m.Sheet(material, tint, skin, true, true);
        if (ends == Cut.Open) return;
        KitMaterial face = cut == 0 ? material : KitMaterial.Plaster;
        var ring = new Vector3[sides];
        for (int i = 0; i < sides; i++) ring[i] = skin[i, n - 1];
        if (radii[^1] > 0.005f) m.Poly(face, cut == 0 ? tint : cut, ring);
        if (ends != Cut.Both) return;
        for (int i = 0; i < sides; i++) ring[i] = skin[sides - 1 - i, 0];
        m.Poly(face, cut == 0 ? tint : cut, ring);
    }

    /// <summary>A pole from the ground up: its foot is drawn a little into it, so that a raked one is cut off level.</summary>
    private static void CampPole(Mason m, uint tint, Vector3 foot, Vector3 top, float r0, float r1, int sides = 0, uint cut = 0)
    {
        Vector3 way = Vector3.Normalize(top - foot);
        if (foot.Y < 0.01f) foot -= way * ((r0 * 0.9f + 0.005f) / Math.Max(0.35f, way.Y));
        // From afar a spike of three faces does, a little too thick so that it is still there.
        if (m.Far) { CampTube(m, KitMaterial.Timber, tint, [foot, top + way * 0.1f], [Math.Min(r0 * 1.6f, 0.09f), 0], 3, Cut.Open); return; }
        CampTube(m, KitMaterial.Timber, tint, [foot, top], [r0, r1], sides > 0 ? sides : m.Pick(6, 4, 3), Cut.Tip, cut);
    }

    /// <summary>A trunk lying or standing free, its sawn ends pale.</summary>
    private static void CampLog(Mason m, uint bark, Vector3 a, Vector3 b, float r0, float r1, int sides = 0, uint cut = 0) =>
        CampTube(m, KitMaterial.Timber, bark, [a, b], [r0, r1], sides > 0 ? sides : m.Pick(7, 5, 4), Cut.Both, cut == 0 ? Sapwood : cut);

    /// <summary>A rope or chain. Both ends are tied to something, so they stay open; from afar there is none.</summary>
    private static void CampRope(Mason m, Vector3 a, Vector3 b, float sag = 0, float r = 0.011f, KitMaterial material = KitMaterial.Rope, uint tint = White)
    {
        if (m.Far) return;
        int pieces = !m.Near || sag <= 0 ? 1 : Vector3.Distance(a, b) > 1.6f ? 4 : 2;
        Span<Vector3> path = stackalloc Vector3[pieces + 1];
        for (int i = 0; i <= pieces; i++)
        {
            float t = i / (float)pieces;
            path[i] = Vector3.Lerp(a, b, t) - Vector3.UnitY * (4 * sag * t * (1 - t));
        }
        CampTube(m, material, tint, path, [m.Near ? r : r * 1.4f], 3, Cut.Open);
    }

    /// <summary>A tent peg, leaning the way (ox, oz) says, and the rope that ends at it, if there is one.</summary>
    private static void CampPeg(Mason m, uint wood, float x, float z, float ox, float oz, Vector3 from = default, float sag = 0.03f)
    {
        var head = new Vector3(x + ox * 0.07f, 0.17f, z + oz * 0.07f);
        if (m.Near) CampPole(m, wood, new(x, 0, z), head, 0.017f, 0.021f, 4);
        if (from != default) CampRope(m, from, head - Vector3.UnitY * 0.05f, sag);
    }

    // ---- Cloth --------------------------------------------------------------------------------------

    /// <summary>
    /// A smooth sheet with its weave laid out on every row from the middle of that row, and the rows as far apart as
    /// they are on the average. Laid out along the foot alone it would bunch up wherever a piece runs together.
    /// </summary>
    private static void CampSheet(Mason m, KitMaterial material, uint tint, Vector3[,] p, bool closed = false)
    {
        List<KitVertex> vertices = m.Mesh.Vertices;
        int first = vertices.Count, nu = p.GetLength(0), nv = p.GetLength(1);
        m.Sheet(material, tint, p, true, closed);
        Vector2 start = vertices[first].Uv;
        float along = 0;
        for (int j = 0; j < nv; j++)
        {
            float width = 0, u = 0;
            if (j > 0) for (int i = 0; i < nu; i++) along += Vector3.Distance(p[i, j], p[i, j - 1]) / nu;
            for (int i = 1; i < nu; i++) width += Vector3.Distance(p[i, j], p[i - 1, j]);
            for (int i = 0; i < nu; i++)
            {
                if (i > 0) u += Vector3.Distance(p[i, j], p[i - 1, j]);
                KitVertex v = vertices[first + i * nv + j];
                vertices[first + i * nv + j] = v with { Uv = start + new Vector2(u - width / 2, along) };
            }
        }
    }

    /// <summary>
    /// A sheet of cloth: two skins back to back, since the renderer shows only the front of each. The second
    /// is a copy of the first turned over; folded along the other diagonals it would show through.
    /// </summary>
    private static void CampCloth(Mason m, KitMaterial material, uint outside, uint inside, Vector3[,] p)
    {
        List<KitVertex> vertices = m.Mesh.Vertices;
        List<uint> indices = m.Mesh.Indices;
        int firstVertex = vertices.Count, firstIndex = indices.Count;
        CampSheet(m, material, outside, p);
        int endVertex = vertices.Count, endIndex = indices.Count;
        Vector3 dye = Unpack(inside) / Vector3.Max(Unpack(outside), new Vector3(0.02f));
        for (int i = firstVertex; i < endVertex; i++)
        {
            KitVertex v = vertices[i];
            // Linen lets some light through, so its underside is not as dark as that of a floor.
            float light = v.Normal.Y > 0.3f ? 0.8f : v.Normal.Y < -0.3f ? 1.3f : 1;
            vertices.Add(v with { Normal = -v.Normal, Uv = v.Uv with { X = -v.Uv.X }, Tint = Pack(Unpack(v.Tint) * dye * light) });
        }
        uint shift = (uint)(endVertex - firstVertex);
        for (int t = firstIndex; t < endIndex; t += 3)
        {
            indices.Add(indices[t] + shift);
            indices.Add(indices[t + 2] + shift);
            indices.Add(indices[t + 1] + shift);
        }
    }

    /// <summary>
    /// A door flap or curtain, thrown open about its hinge.
    /// </summary>
    // hinge: Where it is sewn on, from the ground up.
    // free: Where its other edge would hang if it were closed.
    // low: How far it is turned outwards at the foot, radians; high is the same at the top.
    private static void CampFlap(Mason m, KitMaterial material, uint outside, uint inside, Vector3[] hinge, Vector3[] free,
                                 float low, float high, float gather = 0.9f, float ripple = 0.05f)
    {
        int across = m.Pick(4, 2, 1), n = hinge.Length;
        var p = new Vector3[across + 1, n];
        for (int j = 0; j < n; j++)
        {
            float t = j / (n - 1f), turn = float.Lerp(low, high, t);
            Vector3 reach = free[j] - hinge[j];
            if (hinge[j].X < free[j].X) turn = -turn;
            reach = Vector3.TransformNormal(reach, Matrix4x4.CreateRotationY(turn)) * gather;
            Vector3 aside = Vector3.Cross(Vector3.UnitY, reach);
            if (aside.LengthSquared() > 1e-8f) aside = Vector3.Normalize(aside);
            for (int i = 0; i <= across; i++)
            {
                float s = i / (float)across;
                p[i, j] = hinge[j] + reach * s + aside * (m.Near ? ripple * (i % 2 == 0 ? -1 : 1) * (i == 0 ? 0 : 1) * (1 - 0.6f * t) : 0);
            }
        }
        CampCloth(m, material, outside, inside, p);
    }

    /// <summary>A blanket or tarpaulin thrown over things: it lies on what is highest and hangs down at the edges.</summary>
    // height: Height of what lies underneath, metres above the ground.
    private static void CampTarp(Mason m, KitMaterial material, uint tint, float x0, float x1, float z0, float z1, int nx, int nz, Func<float, float, float> height)
    {
        var p = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
            {
                float x = float.Lerp(x0, x1, i / (float)nx), z = float.Lerp(z1, z0, j / (float)nz), slack = m.Near ? (float)m.Trim.Range(-0.02, 0.02) : 0;
                p[i, j] = new(x + slack, height(x, z) + slack * 0.5f, z - slack);
            }
        CampCloth(m, material, tint, Times(tint, 0.6f), p);
    }

    // ---- Heraldry -----------------------------------------------------------------------------------

    private enum Arms { Plain, Pale, Fess, Quarterly, Cross, Chevron, Bend, Paly, Barry, Lozenge, Chief }

    /// <summary>
    /// Painted cloth or a painted board: a surface divided the way heralds do, every field drawn as a piece of
    /// its own instead of one lying on another, which would flicker from a distance.
    /// </summary>
    // at: The surface in the model's own coordinates: (0..1 to the right, 0..1 up) seen from the front.
    // back: Colour of the reverse, or 0 where the dye goes through.
    private static void CampArms(Mason m, KitMaterial material, Arms arms, uint field, uint charge, Func<float, float, Vector3> at, int nu, int nv, uint back = 0)
    {
        if (m.Far)
        {
            // What the division comes to when it is a few pixels wide.
            arms = arms switch { Arms.Pale or Arms.Quarterly or Arms.Paly => Arms.Pale, Arms.Barry or Arms.Chief => Arms.Chief, Arms.Fess => Arms.Fess, _ => Arms.Plain };
        }
        Vector3 origin = at(0, 0), right = Vector3.Normalize(at(1, 1) - at(0, 1)), up = at(0.5f, 1) - at(0.5f, 0);
        up = Vector3.Normalize(up - right * Vector3.Dot(up, right));

        Vector3 Normal(float u, float v)
        {
            const float d = 0.03f;
            u = Math.Clamp(u, 0.05f, 0.95f);
            v = Math.Clamp(v, 0.12f, 0.95f);
            return Vector3.Normalize(Vector3.Cross(at(u + d, v) - at(u - d, v), at(u, v + d) - at(u, v - d)));
        }

        void Skin(uint tint, Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool reverse)
        {
            int cu = Math.Max(1, (int)MathF.Ceiling(nu * Math.Max(Vector2.Distance(a, b), Vector2.Distance(c, d)) - 0.1f));
            int cv = Math.Max(1, (int)MathF.Ceiling(nv * Math.Max(Vector2.Distance(a, d), Vector2.Distance(b, c)) - 0.1f));
            uint first = (uint)m.Mesh.Vertices.Count;
            var points = new Vector3[(cu + 1) * (cv + 1)];
            for (int j = 0; j <= cv; j++)
                for (int i = 0; i <= cu; i++)
                {
                    Vector2 w = Vector2.Lerp(Vector2.Lerp(a, b, i / (float)cu), Vector2.Lerp(d, c, i / (float)cu), j / (float)cv);
                    Vector3 p = at(w.X, w.Y), n = Normal(w.X, w.Y);
                    points[j * (cu + 1) + i] = p;
                    var uv = new Vector2(Vector3.Dot(p - origin, right) * (reverse ? -1 : 1), Vector3.Dot(p - origin, up));
                    // The reverse is seen through the cloth, a little duller.
                    m.Mesh.Vertices.Add(new KitVertex(p, reverse ? -n : n, uv, Times(tint, (0.74f + 0.26f * Smooth(p.Y / 0.9f)) * (reverse ? 0.9f : 1)), material));
                }
            void Triangle(int i, int j, int k)
            {
                if (Vector3.Cross(points[j] - points[i], points[k] - points[i]).Length() < 2e-5f) return;
                m.Mesh.Indices.Add(first + (uint)i);
                m.Mesh.Indices.Add(first + (uint)(reverse ? k : j));
                m.Mesh.Indices.Add(first + (uint)(reverse ? j : k));
            }
            for (int j = 0; j < cv; j++)
                for (int i = 0; i < cu; i++)
                {
                    int o = j * (cu + 1) + i;
                    Triangle(o, o + 1, o + cu + 2);
                    Triangle(o, o + cu + 2, o + cu + 1);
                }
        }

        // Pieces that share an edge must step along it equally often, or light shows between them where the surface curves:
        // long edges run along v on both sides of a line, short ones along u.
        void Piece(uint tint, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            Skin(tint, new(ax, ay), new(bx, by), new(cx, cy), new(dx, dy), false);
            // Divided the same way behind, even where it is all one colour: otherwise light shows at the edges.
            Skin(back == 0 ? tint : back, new(ax, ay), new(bx, by), new(cx, cy), new(dx, dy), true);
        }
        void Block(uint tint, float x0, float y0, float x1, float y1) => Piece(tint, x0, y0, x1, y0, x1, y1, x0, y1);

        switch (arms)
        {
            case Arms.Pale:
                Block(field, 0, 0, 0.5f, 1);
                Block(charge, 0.5f, 0, 1, 1);
                break;
            case Arms.Fess:
                Block(field, 0, 0, 1, 0.36f);
                Block(charge, 0, 0.36f, 1, 0.68f);
                Block(field, 0, 0.68f, 1, 1);
                break;
            case Arms.Quarterly:
                Block(charge, 0, 0, 0.5f, 0.5f);
                Block(field, 0.5f, 0, 1, 0.5f);
                Block(field, 0, 0.5f, 0.5f, 1);
                Block(charge, 0.5f, 0.5f, 1, 1);
                break;
            case Arms.Cross:
                foreach (var (y0, y1) in ((float, float)[])[(0, 0.44f), (0.44f, 0.68f), (0.68f, 1)])
                {
                    uint arm = y0 == 0.44f ? charge : field;
                    Block(arm, 0, y0, 0.38f, y1);
                    Block(charge, 0.38f, y0, 0.62f, y1);
                    Block(arm, 0.62f, y0, 1, y1);
                }
                break;
            case Arms.Chevron:
                Piece(field, 0, 0, 0.5f, 0, 0.5f, 0.56f, 0, 0.2f);
                Piece(field, 0.5f, 0, 1, 0, 1, 0.2f, 0.5f, 0.56f);
                Piece(charge, 0, 0.2f, 0.5f, 0.56f, 0.5f, 0.82f, 0, 0.46f);
                Piece(charge, 0.5f, 0.56f, 1, 0.2f, 1, 0.46f, 0.5f, 0.82f);
                Piece(field, 0, 0.46f, 0.5f, 0.82f, 0.5f, 1, 0, 1);
                Piece(field, 0.5f, 0.82f, 1, 0.46f, 1, 1, 0.5f, 1);
                break;
            case Arms.Bend:
                Piece(field, 0, 0, 0.8f, 0, 0, 0.8f, 0, 0.8f);
                Piece(charge, 1, 0.2f, 0.8f, 0, 1, 0, 1, 0);
                Piece(charge, 0.8f, 0, 1, 0.2f, 0.2f, 1, 0, 0.8f);
                Piece(charge, 0, 0.8f, 0.2f, 1, 0, 1, 0, 1);
                Piece(field, 1, 0.2f, 1, 1, 0.2f, 1, 0.2f, 1);
                break;
            case Arms.Paly:
                for (int i = 0; i < 6; i++) Block(i % 2 == 0 ? field : charge, i / 6f, 0, (i + 1) / 6f, 1);
                break;
            case Arms.Barry:
                for (int i = 0; i < 6; i++) Block(i % 2 == 0 ? field : charge, 0, i / 6f, 1, (i + 1) / 6f);
                break;
            case Arms.Lozenge:
                Piece(charge, 0.5f, 0, 1, 0.5f, 0.5f, 1, 0, 0.5f);
                Piece(field, 0, 0, 0.5f, 0, 0, 0.5f, 0, 0.5f);
                Piece(field, 1, 0.5f, 0.5f, 0, 1, 0, 1, 0);
                Piece(field, 1, 0.5f, 1, 1, 0.5f, 1, 0.5f, 1);
                Piece(field, 0, 0.5f, 0.5f, 1, 0, 1, 0, 1);
                break;
            case Arms.Chief:
                Block(field, 0, 0, 1, 0.64f);
                Block(charge, 0, 0.64f, 1, 1);
                break;
            default:
                Block(field, 0, 0, 1, 1);
                break;
        }
    }

    /// <summary>A shield, its middle at the origin of <paramref name="place"/> and its face to +z.</summary>
    // kind: 0 heater, 1 kite, 2 round.
    private static void CampShield(Mason m, Matrix4x4 place, int kind, Arms arms, uint field, uint charge)
    {
        var (w, h) = kind switch { 0 => (0.52f, 0.64f), 1 => (0.54f, 0.98f), _ => (0.72f, 0.72f) };
        float Wide(float v) => kind switch
        {
            0 => v > 0.55f ? 1 : MathF.Sqrt(Math.Max(0.004f, 1 - MathF.Pow((0.55f - v) / 0.55f, 2))),
            1 => v > 0.7f ? MathF.Sqrt(Math.Max(0.02f, 1 - MathF.Pow((v - 0.7f) / 0.33f, 2))) : 0.05f + 0.95f * MathF.Pow(v / 0.7f, 0.72f),
            _ => MathF.Sqrt(Math.Max(0.02f, 1 - MathF.Pow(2 * v - 1, 2)))
        };
        if (m.Far) arms = arms == Arms.Pale ? arms : Arms.Plain;
        Vector3 At(float u, float v)
        {
            float x = (2 * u - 1) * Wide(v);
            float bow = kind == 2 ? 0.10f * (x * x + (2 * v - 1) * (2 * v - 1)) : 0.09f * x * x;
            Vector3 p = Vector3.Transform(new Vector3(x * w / 2, (v - 0.5f) * h, -bow), place);
            return p with { Y = Math.Max(0, p.Y) };
        }
        CampArms(m, KitMaterial.Plaster, arms, field, charge, At, m.Pick(3, 2, 1), m.Far && kind != 2 ? 1 : m.Pick(6, 2, 2), Rgb(0.42f, 0.33f, 0.25f));
        if (!m.Near || kind == 0) return;
        using (m.Within(Matrix4x4.CreateRotationX(MathF.PI / 2) * place))
            m.Lathe(KitMaterial.Plaster, Steel, 0, 0, 7, [new(0.085f, -0.008f), new(0.075f, 0.035f), new(0.01f, 0.06f)]);
    }

    // ---- Arms and armour ------------------------------------------------------------------------------

    /// <summary>A flat blade with a ridge down each side.</summary>
    // across: The way its edges point.
    // belly: Where it is widest, 0 at the foot .. 1 at the point.
    private static void CampBlade(Mason m, uint steel, Vector3 foot, Vector3 tip, Vector3 across, float width, float thick, float belly = 0.3f)
    {
        Vector3 way = Vector3.Normalize(tip - foot), flat = Vector3.Normalize(Vector3.Cross(across, way)) * (thick / 2), mid = Vector3.Lerp(foot, tip, belly);
        Vector3 edge = Vector3.Normalize(across - way * Vector3.Dot(across, way)) * (width / 2);
        if (!m.Near) { m.Both(KitMaterial.Plaster, steel, foot, mid + edge, tip, mid - edge, way); return; }
        foreach (int s in (ReadOnlySpan<int>)[1, -1])
            foreach (int t in (ReadOnlySpan<int>)[1, -1])
            {
                Vector3 e = mid + edge * s, ridge = mid + flat * t;
                // The ridge runs from foot to point, the two bevels fall away to the edges.
                if (s * t > 0) { m.Poly(KitMaterial.Plaster, steel, [foot, e, ridge], way); m.Poly(KitMaterial.Plaster, steel, [ridge, e, tip], way); }
                else { m.Poly(KitMaterial.Plaster, steel, [foot, ridge, e], way); m.Poly(KitMaterial.Plaster, steel, [ridge, tip, e], way); }
            }
    }

    /// <summary>A spear or, with an axe on it, a halberd, from butt to socket; the head goes on from there.</summary>
    private static void CampSpear(Mason m, uint shaft, Vector3 butt, Vector3 socket, int kind = 0, uint pennon = 0)
    {
        Vector3 way = Vector3.Normalize(socket - butt), across = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
        if (butt.Y < 0.01f) butt -= way * 0.02f;
        if (m.Far)
        {
            Vector3 half = across * 0.028f;
            m.Both(KitMaterial.Timber, shaft, butt - half, butt + half, socket + way * 0.2f + half, socket + way * 0.2f - half, way);
            return;
        }
        Cut cut = butt.Y > 0.4f ? Cut.Both : Cut.Open;
        if (m.Near) CampTube(m, KitMaterial.Timber, shaft, [butt, socket, socket + way * 0.04f], [0.016f, 0.016f, 0], 5, cut);
        else CampTube(m, KitMaterial.Timber, shaft, [butt, socket + way * 0.1f], [0.027f, 0], 3, cut);
        CampBlade(m, Steel, socket - way * 0.03f, socket + way * (kind == 1 ? 0.34f : 0.27f), across, kind == 1 ? 0.045f : 0.075f, 0.026f);
        if (kind == 1)
        {
            // The axe with its curved edge, and the beak behind it.
            Vector3 neck = socket - way * 0.13f;
            Vector3[] axe = [neck - way * 0.035f, neck + across * 0.13f - way * 0.13f, neck + across * 0.19f - way * 0.03f, neck + across * 0.18f + way * 0.07f, neck + across * 0.11f + way * 0.14f, neck + way * 0.05f];
            m.Poly(KitMaterial.Plaster, Steel, axe, way);
            m.Poly(KitMaterial.Plaster, Steel, axe.Reverse().ToArray(), way);
            if (m.Middle) return;
            Vector3[] beak = [neck + way * 0.045f, neck - across * 0.13f - way * 0.03f, neck - way * 0.03f];
            m.Poly(KitMaterial.Plaster, Steel, beak, way);
            m.Poly(KitMaterial.Plaster, Steel, beak.Reverse().ToArray(), way);
        }
        if (pennon == 0) return;
        Vector3 top = socket - way * 0.05f, low = top - way * 0.24f, end = (top + low) / 2 + across * 0.46f + Vector3.UnitZ * 0.05f, bend = Vector3.UnitZ * 0.05f;
        Vector3 a = Vector3.Lerp(low, end, 0.5f) + bend, b = Vector3.Lerp(top, end, 0.5f) + bend;
        m.Both(KitMaterial.Cloth, pennon, low, a, b, top);
        m.Both(KitMaterial.Cloth, Times(pennon, 0.9f), a, end - way * 0.02f, end + way * 0.02f, b);
    }

    /// <summary>A helmet over the point given: a kettle hat, or a pointed one with a nose guard.</summary>
    private static void CampHelmet(Mason m, Vector3 at, bool kettle)
    {
        using (m.At(at.X, at.Y, at.Z))
        {
            if (m.Far) return;
            int sides = m.Pick(8, 5, 3);
            if (m.Middle)
                m.Lathe(KitMaterial.Plaster, Steel, 0, 0, sides, kettle ? [new(0.01f, -0.03f), new(0.17f, -0.03f), new(0.10f, 0.08f), new(0.01f, 0.15f)] : [new(0.01f, -0.02f), new(0.12f, -0.02f), new(0.10f, 0.10f), new(0.01f, 0.24f)]);
            else if (kettle)
                m.Lathe(KitMaterial.Plaster, Steel, 0, 0, sides, [new(0.01f, -0.025f), new(0.20f, -0.03f), new(0.115f, 0.02f), new(0.10f, 0.11f), new(0.01f, 0.155f)]);
            else
            {
                m.Lathe(KitMaterial.Plaster, Steel, 0, 0, sides, [new(0.02f, 0.02f), new(0.118f, 0), new(0.112f, 0.09f), new(0.065f, 0.18f), new(0.01f, 0.24f)]);
                m.Box(KitMaterial.Plaster, Times(Steel, 0.85f), new(-0.016f, -0.075f, 0.108f), new(0.016f, 0.05f, 0.125f), Sides.None);
            }
        }
    }

    // ---- Vessels and loads ----------------------------------------------------------------------------

    /// <summary>A field stone, no two alike, half sunk into the ground.</summary>
    private static void CampStone(Mason m, uint tint, float x, float z, float size, float y = 0)
    {
        float turn = (float)m.Trim.Range(0, 6), sx = (float)m.Trim.Range(0.85, 1.25), sz = (float)m.Trim.Range(0.75, 1.05), sy = (float)m.Trim.Range(0.8, 1.2);
        using (m.Within(Matrix4x4.CreateScale(sx, sy, sz) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(x, y, z)))
            if (m.Near) m.Lathe(KitMaterial.Plaster, tint, 0, 0, 6, [new(size * 0.92f, 0), new(size, size * 0.42f), new(size * 0.62f, size * 0.82f), new(0.01f, size * 0.92f)], false);
            else m.Lathe(KitMaterial.Plaster, tint, 0, 0, 4, [new(size, 0), new(size * 0.7f, size * 0.8f), new(0.01f, size * 0.85f)], false);
    }

    /// <summary>A low heap: straw, ash, hay, grain.</summary>
    // lump: How uneven it is, 0 to about 0.2.
    private static void CampHeap(Mason m, KitMaterial material, uint tint, float x, float z, float rx, float rz, float height, float lump = 0.1f, float y = 0,
                                 int sides = 0, bool steep = false)
    {
        if (sides == 0) sides = m.Pick(10, 6, 4);
        int rings = m.Pick(3, 2, 1);
        var skin = new Vector3[sides + 1, rings + 1];
        for (int i = 0; i < sides; i++)
        {
            var (s, c) = MathF.SinCos(MathF.Tau * i / sides);
            float wide = 1 + (m.Near ? 0.6f * (float)m.Trim.Range(-lump, lump) : 0);
            for (int j = 0; j <= rings; j++)
            {
                float t = j / (float)rings, r = 1 - (steep ? MathF.Pow(t, 1.7f) : t);
                if (j == rings) r = 0;
                float up = steep ? 1 - MathF.Pow(1 - t, 1.6f) : MathF.Sin(t * MathF.PI / 2);
                if (m.Near && j is > 0 and < 3) up *= 1 + (float)m.Trim.Range(-lump, lump);
                skin[i, j] = new(x + s * r * rx * wide, y + height * up, z + c * r * rz * wide);
            }
        }
        for (int j = 0; j <= rings; j++) skin[sides, j] = skin[0, j];
        List<KitVertex> vertices = m.Mesh.Vertices;
        int first = vertices.Count;
        m.Sheet(material, tint, skin, true, true);
        // Strewn, not woven: the texture lies on it from above, let out half as far as the slope is longer than its plan.
        for (int i = 0; i <= sides; i++)
        {
            float along = 0;
            for (int j = rings; j >= 0; j--)
            {
                if (j < rings) along += Vector3.Distance(skin[i, j], skin[i, j + 1]);
                Vector2 plan = new(skin[i, j].X - x, z - skin[i, j].Z);
                int k = first + i * (rings + 1) + j;
                vertices[k] = vertices[k] with { Uv = plan.Length() < 1e-4f ? Vector2.Zero : plan * (0.5f + 0.5f * along / plan.Length()) };
            }
        }
    }

    /// <summary>
    /// A stuffed body lying along z: a sack, a wool bale, a bedroll. It rests flat on the ground of the local frame.
    /// </summary>
    // square: 1 for a round section, less for one that has been pressed into a box.
    // end: How full it is at its ends. Below a half it is sewn flat there, like a pillow.
    // bands: Ropes tied round it.
    private static void CampSack(Mason m, KitMaterial material, uint tint, Vector3 foot, float length, float width, float height, float turn,
                                 float square = 0.8f, float end = 0.35f, int bands = 0, uint band = White, int sides = 0)
    {
        if (sides == 0) sides = m.Pick(8, 5, 4);
        bool sewn = end < 0.6f;
        float[] cuts = !m.Near ? [-1, -0.6f, 0.6f, 1] : sewn ? [-1, -0.88f, -0.5f, 0.5f, 0.88f, 1] : [-1, -0.93f, -0.35f, 0.35f, 0.93f, 1];
        // Breadth and thickness along it.
        (float X, float Y) Full(float s)
        {
            float a = MathF.Abs(s);
            if (sewn) return (1 - 0.16f * a * a * a, m.Middle && a > 0.9f ? 0.25f : Math.Max(0.07f, MathF.Sqrt(1 - MathF.Pow(a, 2.8f))));
            float k = a > 0.98f ? end * 0.75f : a > 0.9f ? (1 + end) / 2 : a > 0.5f ? 0.98f : 1;
            return (k, k);
        }
        float Angle(int i) => MathF.Tau * (i % sides + 0.5f) / sides;
        float most = 0;
        for (int i = 0; i < sides; i++) most = Math.Max(most, -MathF.Sin(Angle(i)));
        Vector3 Point(float s, float a, float proud)
        {
            var (sin, cos) = MathF.SinCos(a);
            var (kx, ky) = Full(s);
            float x = MathF.Sign(cos) * MathF.Pow(MathF.Abs(cos), square), y = MathF.Sign(sin) * Math.Min(1, MathF.Pow(MathF.Abs(sin) / most, square));
            // Its weight presses it flat below; only the ends lift off the ground, and not by much.
            float low = height * (sewn ? 0.2f : 0.35f) * (1 - ky) * (1 - ky);
            return new Vector3((width / 2 * kx + proud) * x, low + height / 2 * ky * (1 + y) + Math.Max(0, proud * y), s * length / 2);
        }
        // The skin runs straight from cut to cut, and so must what is tied round it.
        Vector3 Skin(float s, float a, float proud)
        {
            int k = 1;
            while (k < cuts.Length - 1 && cuts[k] < s) k++;
            return Vector3.Lerp(Point(cuts[k - 1], a, proud), Point(cuts[k], a, proud), (s - cuts[k - 1]) / (cuts[k] - cuts[k - 1]));
        }
        using (m.At(foot.X, foot.Y, foot.Z, turn))
        {
            if (m.Far) { m.Taper(material, tint, 0, 0, 0, width * 0.98f, length, width * 0.72f, length * 0.86f, height * 0.94f); return; }
            var skin = new Vector3[sides + 1, cuts.Length];
            for (int i = 0; i <= sides; i++) for (int j = 0; j < cuts.Length; j++) skin[i, j] = Point(cuts[j], Angle(i), 0);
            CampSheet(m, material, tint, skin, true);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++) ring[i] = Point(1, Angle(i), 0);
            m.Poly(material, Times(tint, 0.92f), ring);
            for (int i = 0; i < sides; i++) ring[i] = Point(-1, Angle(sides - 1 - i), 0);
            m.Poly(material, Times(tint, 0.92f), ring);
            if (!m.Near) return;
            // Over the top from one lower edge to the other: nobody sees the rope it is lying on.
            int start = sides * 3 / 4;
            for (int b = 0; b < bands; b++)
            {
                float s = bands == 1 ? 0 : -0.62f + 1.24f * b / (bands - 1);
                // A ridge with both its edges in the cloth, which nobody can look under.
                var strap = new Vector3[sides, 3];
                for (int i = 0; i < sides; i++) for (int j = 0; j < 3; j++) strap[i, j] = Skin(s + (j - 1) * 0.04f / length, Angle(start + i), j == 1 ? 0.016f : -0.004f);
                m.Sheet(KitMaterial.Rope, band, strap);
            }
        }
    }

    /// <summary>A soft body turned about the vertical: like a lathe's, but lit as one round thing from foot to neck.</summary>
    // lump: How far it is from being round.
    private static void CampTurned(Mason m, KitMaterial material, uint tint, int sides, ReadOnlySpan<Vector2> profile, float lump = 0)
    {
        var skin = new Vector3[sides + 1, profile.Length];
        for (int i = 0; i <= sides; i++)
        {
            var (s, c) = MathF.SinCos(MathF.Tau * (i % sides) / sides);
            float wide = 1 + lump * MathF.Sin(i % sides * 2.3f);
            for (int j = 0; j < profile.Length; j++) skin[i, j] = new(s * profile[j].X * wide, profile[j].Y, c * profile[j].X * wide);
        }
        CampSheet(m, material, tint, skin, true);
    }

    /// <summary>A full sack standing on its end: tied off, or rolled open so that one sees what is in it.</summary>
    private static void CampFullSack(Mason m, uint tint, float x, float y, float z, float r, float h, bool open, uint inside)
    {
        int sides = m.Pick(9, 6, 4);
        float turn = (float)m.Trim.Range(0, 6), lean = m.Near ? (float)m.Trim.Range(-0.09, 0.09) : 0;
        using (m.Within(Matrix4x4.CreateScale(1, 1, 0.82f) * Matrix4x4.CreateRotationY(turn) * Shear(lean, -lean * 0.6f) * Matrix4x4.CreateTranslation(x, y, z)))
        {
            if (m.Far) { m.Taper(KitMaterial.Canvas, tint, 0, 0, 0, r * 1.8f, r * 1.8f, r * 1.1f, r * 1.1f, h * 0.88f); return; }
            if (open)
            {
                // Its mouth is rolled down over itself.
                CampTurned(m, KitMaterial.Canvas, tint, sides, m.Near
                    ? [new(r * 0.86f, 0), new(r * 1.05f, h * 0.2f), new(r * 0.99f, h * 0.64f), new(r * 1.12f, h * 0.70f), new(r * 1.12f, h * 0.81f), new(r * 0.99f, h * 0.86f), new(r * 0.87f, h * 0.79f)]
                    : [new(r * 0.9f, 0), new(r * 1.04f, h * 0.75f), new(r * 0.88f, h * 0.80f)], m.Near ? 0.03f : 0);
                // What is in it begins inside the thickness of the roll.
                m.Lathe(KitMaterial.Plaster, inside, 0, 0, sides, [new(r * (m.Near ? 0.94f : 0.88f), h * (m.Near ? 0.79f : 0.80f)), new(r * 0.5f, h * 0.90f), new(0.01f, h * 0.93f)]);
                return;
            }
            if (m.Near)
            {
                CampTurned(m, KitMaterial.Canvas, tint, sides, [new(r * 0.86f, 0), new(r * 1.06f, h * 0.17f), new(r * 1.02f, h * 0.48f), new(r * 0.70f, h * 0.72f), new(r * 0.24f, h * 0.86f)], 0.05f);
                // What is left over above the string stands up in a ruff.
                m.Lathe(KitMaterial.Canvas, tint, 0, 0, sides, [new(r * 0.21f, h * 0.86f), new(r * 0.42f, h * 0.985f), new(r * 0.34f, h), new(0.01f, h * 0.90f)]);
                m.Lathe(KitMaterial.Rope, White, 0, 0, sides, [new(r * 0.22f, h * 0.83f), new(r * 0.29f, h * 0.86f), new(r * 0.22f, h * 0.89f)]);
            }
            else CampTurned(m, KitMaterial.Canvas, tint, sides, [new(r * 0.95f, 0), new(r, h * 0.5f), new(r * 0.3f, h * 0.86f), new(r * 0.27f, h * 0.98f), new(0, h * 0.9f)]);
        }
    }

    /// <summary>Leans what stands upright without tilting its foot.</summary>
    private static Matrix4x4 Shear(float x, float z)
    {
        Matrix4x4 lean = Matrix4x4.Identity;
        lean.M21 = x;
        lean.M23 = z;
        return lean;
    }

    /// <summary>A cask standing in the local frame. For one lying down turn the frame first.</summary>
    // fine: Full staves and four hoops; otherwise it is one of many.
    // both: Whether its lower end can be seen as well.
    // open: 0 for a closed one, else the colour of what is in it.
    private static void CampCask(Mason m, uint tint, float x, float y, float z, float r, float h, bool fine = true, bool both = false, uint open = 0, uint hoop = 0)
    {
        float n = r * 0.83f, sunk = open != 0 ? h * 0.14f : 0.035f;
        if (hoop == 0) hoop = Rgb(0.72f, 0.66f, 0.62f);
        if (m.Far)
        {
            m.Lathe(KitMaterial.Planks, Times(tint, 0.95f), x, z, 4, both ? [new(0.01f, y), new(r * 0.95f, y), new(r * 0.95f, y + h), new(0.01f, y + h)] : [new(r * 0.95f, y), new(r * 0.95f, y + h), new(0.01f, y + h)]);
            return;
        }
        if (m.Middle)
        {
            if (both) m.Lathe(KitMaterial.Planks, tint, x, z, 6, [new(0.01f, y), new(n, y), new(r, y + h / 2), new(n, y + h), new(0.01f, y + h)]);
            else m.Lathe(KitMaterial.Planks, tint, x, z, 6, [new(n, y), new(r, y + h / 2), new(n, y + h), new(0.01f, y + h)]);
            return;
        }
        int sides = fine ? 12 : both ? 8 : 9;
        float mid = r * 0.955f;
        // The hoops are bands of the skin itself: laid over it they would show their backs from the end.
        if (fine)
        {
            Band(KitMaterial.Iron, hoop, [0, 0.055f]);
            Band(KitMaterial.Planks, tint, [0.055f, 0.27f]);
            Band(KitMaterial.Iron, hoop, [0.27f, 0.32f]);
            Band(KitMaterial.Planks, tint, [0.32f, 0.5f, 0.69f]);
            Band(KitMaterial.Iron, hoop, [0.69f, 0.74f]);
            Band(KitMaterial.Planks, tint, [0.74f, 0.945f]);
            Band(KitMaterial.Iron, hoop, [0.945f, 1]);
        }
        else
        {
            Band(KitMaterial.Iron, hoop, [0, 0.07f]);
            Band(KitMaterial.Planks, tint, [0.07f, 0.36f, 0.64f, 0.93f]);
            Band(KitMaterial.Iron, hoop, [0.93f, 1]);
        }
        void Band(KitMaterial material, uint colour, ReadOnlySpan<float> at)
        {
            Span<Vector2> profile = stackalloc Vector2[at.Length];
            for (int i = 0; i < at.Length; i++) profile[i] = new(Belly(at[i]), y + h * at[i]);
            m.Lathe(material, colour, x, z, sides, profile);
        }
        uint head = Times(tint, 0.8f);
        m.Lathe(KitMaterial.Planks, head, x, z, sides, [new(n, y + h), new(n - 0.028f, y + h), new(n - 0.028f, y + h - sunk)]);
        // The boards of the head lie flat instead of running round.
        m.Lathe(open != 0 ? KitMaterial.Earth : KitMaterial.Planks, open != 0 ? open : head, x, z, sides, [new(n - 0.028f, y + h - sunk), new(0.01f, y + h - sunk + (open != 0 ? 0.03f : 0))]);
        if (both) m.Lathe(KitMaterial.Planks, head, x, z, sides, [new(0.01f, y + 0.03f), new(n - 0.028f, y + 0.03f), new(n - 0.028f, y), new(n, y)]);
        float Belly(float t) => fine
            ? t < 0.25f ? float.Lerp(n, mid, t / 0.25f) : t < 0.5f ? float.Lerp(mid, r, (t - 0.25f) / 0.25f) : t < 0.75f ? float.Lerp(r, mid, (t - 0.5f) / 0.25f) : float.Lerp(mid, n, (t - 0.75f) / 0.25f)
            : t < 0.36f ? float.Lerp(n, r, t / 0.36f) : t < 0.64f ? r : float.Lerp(r, n, (t - 0.64f) / 0.36f);
    }

    /// <summary>A packing case of boards nailed on battens.</summary>
    // lid: Whether it is nailed up; an open one shows straw.
    private static void CampCrate(Mason m, uint tint, float x, float y, float z, float w, float h, float d, float turn, bool lid = true)
    {
        using (m.At(x, y, z, turn))
        {
            Vector3 grain = Vector3.UnitX;
            if (!m.Near)
            {
                m.Box(KitMaterial.Planks, tint, new(-w / 2, 0, -d / 2), new(w / 2, h, d / 2), Sides.Bottom, grain);
                return;
            }
            const float b = 0.022f, wide = 0.075f;
            float iw = w / 2 - b, id = d / 2 - b, top = lid ? h - 0.03f : h;
            m.Box(KitMaterial.Planks, tint, new(-iw, 0, -id), new(iw, top, id), lid ? Sides.Bottom | Sides.Top : Sides.Bottom | Sides.Top, grain);
            uint batten = Times(tint, 0.86f);
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, -iw, iw, -id, id);
                float half = k % 2 == 0 ? iw : id;
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    // Two posts meet in every corner, both out to its edge.
                    float c = s * (half - wide / 2 + b);
                    // Boards end against the post, so only its face and its inner edge show.
                    m.Quad(KitMaterial.Timber, batten, f.At(c - wide / 2, 0, b), f.At(c + wide / 2, 0, b), f.At(c + wide / 2, top, b), f.At(c - wide / 2, top, b));
                    float inner = c - s * wide / 2;
                    if (s < 0) m.Quad(KitMaterial.Timber, batten, f.At(inner, 0, b), f.At(inner, 0), f.At(inner, top), f.At(inner, top, b));
                    else m.Quad(KitMaterial.Timber, batten, f.At(inner, 0), f.At(inner, 0, b), f.At(inner, top, b), f.At(inner, top));
                }
            }
            // Whoever sits before a stack looks up at the overhang.
            if (y > 0.01f) m.Quad(KitMaterial.Planks, Times(tint, 0.9f), new(-iw, 0, -id), new(iw, 0, -id), new(iw, 0, id), new(-iw, 0, id), grain);
            if (lid)
            {
                m.Box(KitMaterial.Planks, Times(tint, 1.0f), new(-w / 2 - 0.012f, top, -d / 2 - 0.012f), new(w / 2 + 0.012f, h, d / 2 + 0.012f), Sides.None, grain);
                return;
            }
            // The rim, the inside of the boards, and straw.
            for (int k = 0; k < 4; k++)
            {
                Facade f = Facade.Around(k, -iw, iw, -id, id);
                float half = k % 2 == 0 ? iw : id;
                m.Quad(KitMaterial.Timber, batten, f.At(-half - b, h, b), f.At(half + b, h, b), f.At(half - 0.02f, h, -0.02f), f.At(-half + 0.02f, h, -0.02f), f.Right);
                m.Quad(KitMaterial.Planks, Times(tint, 0.6f), f.At(half - 0.02f, h - 0.14f, -0.02f), f.At(-half + 0.02f, h - 0.14f, -0.02f), f.At(-half + 0.02f, h, -0.02f), f.At(half - 0.02f, h, -0.02f), f.Right);
            }
            m.Quad(KitMaterial.Straw, White, new(-iw, h - 0.10f, id), new(iw, h - 0.10f, id), new(iw, h - 0.07f, -id), new(-iw, h - 0.07f, -id));
        }
    }

    /// <summary>A chest with a rounded lid and iron straps.</summary>
    private static void CampChest(Mason m, uint tint, float x, float y, float z, float w, float h, float d, float turn)
    {
        using (m.At(x, y, z, turn))
        {
            float box = h * 0.62f;
            m.Box(KitMaterial.Planks, tint, new(-w / 2, 0, -d / 2), new(w / 2, box, d / 2), Sides.Bottom | Sides.Top, Vector3.UnitX);
            int n = m.Pick(5, 2, 1);
            Vector3[,] Lid(float wide, float proud, float at)
            {
                var p = new Vector3[2, n + 1];
                for (int j = 0; j <= n; j++)
                {
                    var (s, c) = MathF.SinCos(MathF.PI * j / n);
                    for (int i = 0; i < 2; i++) p[i, j] = new(at + (i - 0.5f) * wide, box + s * (h - box + proud), c * (d / 2 + proud));
                }
                return p;
            }
            if (m.Far) m.Quad(KitMaterial.Planks, tint, new(-w / 2, box, d / 2), new(w / 2, box, d / 2), new(w / 2, box, -d / 2), new(-w / 2, box, -d / 2));
            else
            {
                Vector3[,] lid = Lid(w, 0, 0);
                m.Sheet(KitMaterial.Planks, Times(tint, 0.94f), lid);
                foreach (int s in (ReadOnlySpan<int>)[0, 1])
                {
                    var end = new Vector3[n + 1];
                    for (int j = 0; j <= n; j++) end[j] = lid[s, s == 0 ? j : n - j];
                    m.Poly(KitMaterial.Planks, Times(tint, 0.9f), end, Vector3.UnitZ);
                }
            }
            if (!m.Near) return;
            foreach (float at in (ReadOnlySpan<float>)[-w * 0.32f, w * 0.32f])
            {
                m.Sheet(KitMaterial.Iron, Wrought, Lid(0.045f, 0.006f, at));
                m.Quad(KitMaterial.Iron, Wrought, new(at - 0.0225f, 0, d / 2 + 0.006f), new(at + 0.0225f, 0, d / 2 + 0.006f), new(at + 0.0225f, box, d / 2 + 0.006f), new(at - 0.0225f, box, d / 2 + 0.006f));
            }
            m.Box(KitMaterial.Iron, Wrought, new(-0.05f, box - 0.11f, d / 2), new(0.05f, box + 0.02f, d / 2 + 0.02f), Sides.Back);
        }
    }

    // heads: How many apples, cabbages or tufts of wool lie on top, for whoever looks closely.
    private static void CampBasket(Mason m, uint tint, float x, float y, float z, float r, float h, KitMaterial inside, uint fill, int heads = 0)
    {
        if (m.Far) return;
        int sides = m.Pick(10, 6, 4);
        m.Lathe(KitMaterial.Straw, tint, x, z, sides, m.Near ? [new(r * 0.76f, y), new(r, y + h * 0.9f), new(r * 1.05f, y + h), new(r * 0.92f, y + h), new(r * 0.86f, y + h * 0.8f)] : [new(r * 0.8f, y), new(r, y + h)]);
        m.Lathe(inside, fill, x, z, sides, [new(m.Near ? r * 0.9f : r, y + h * (m.Near ? 0.85f : 1)), new(0.01f, y + h * 1.12f)]);
        if (!m.Near || heads == 0) return;
        float size = r * (heads < 7 ? 0.42f : 0.34f);
        for (int i = 0; i < heads; i++)
        {
            var (s, c) = MathF.SinCos(MathF.Tau * i / (heads - 1) + 0.4f);
            float off = i == heads - 1 ? 0 : r * 0.55f, at = y + h * (off > 0 ? 0.97f : 1.10f);
            m.Lathe(inside, Times(fill, 0.86f + 0.07f * (i % 3)), x + s * off, z + c * off, 6, [new(size, at), new(size * 0.70f, at + size * 0.66f), new(0.01f, at + size * 0.84f)]);
        }
    }

    /// <summary>A cooking pot or bucket, open, with something in it.</summary>
    private static void CampPot(Mason m, KitMaterial material, uint tint, Vector3 foot, float r, float h, uint fill, bool round)
    {
        if (m.Far) return;
        int sides = m.Pick(9, 6, 4);
        float y = foot.Y;
        if (round)
            m.Lathe(material, tint, foot.X, foot.Z, sides, m.Near
                ? [new(0.01f, y), new(r * 0.66f, y + h * 0.08f), new(r, y + h * 0.42f), new(r * 0.92f, y + h * 0.78f), new(r * 0.74f, y + h * 0.88f), new(r * 0.86f, y + h), new(r * 0.72f, y + h), new(r * 0.68f, y + h * 0.84f)]
                : [new(0.01f, y), new(r, y + h * 0.4f), new(r * 0.8f, y + h)]);
        else
            m.Lathe(material, tint, foot.X, foot.Z, sides, m.Near ? [new(0.01f, y), new(r * 0.82f, y), new(r, y + h), new(r - 0.02f, y + h), new(r - 0.03f, y + h * 0.8f)] : [new(0.01f, y), new(r * 0.82f, y), new(r, y + h)]);
        // Farther off it is full to the brim, which saves the inside of its wall.
        float at = m.Near ? 0.84f : 1, wide = m.Near ? round ? 0.72f : 0.95f : round ? 0.8f : 1;
        m.Lathe(KitMaterial.Plaster, fill, foot.X, foot.Z, sides, [new(r * wide, y + h * at), new(0.01f, y + h * at + 0.004f)]);
    }

    // ---- Wheels ---------------------------------------------------------------------------------------

    /// <summary>A spoked cart wheel, its axle along x, its outer face towards the side of the hub's sign.</summary>
    private static void CampWheel(Mason m, uint wood, Vector3 hub, float r, int spokes, int segments)
    {
        int face = hub.X < 0 ? -1 : 1;
        float w = 0.032f, deep = 0.085f;
        if (m.Far)
        {
            foreach (int s in (ReadOnlySpan<int>)[1, -1])
            {
                var p = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    var (sin, cos) = MathF.SinCos(s * MathF.Tau * (k + 0.5f) / 5);
                    p[k] = hub + new Vector3(0, (cos + 0.03f) * r * 1.03f, sin * r * 1.06f);
                    p[k].Y = Math.Max(0, p[k].Y);
                }
                m.Poly(KitMaterial.Timber, Times(wood, 0.72f), p);
            }
            return;
        }
        if (m.Middle) segments = 7;
        // One vertex stands on the ground, whatever the count.
        Vector3 At(int i, float radius, float x)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI + MathF.Tau * (i % segments) / segments);
            return hub + new Vector3(x, cos * radius, sin * radius);
        }
        void Ring(KitMaterial material, uint tint, float r0, float x0, float r1, float x1)
        {
            var p = new Vector3[segments + 1, 2];
            for (int i = 0; i <= segments; i++) { p[i, 0] = At(i, r0, x0); p[i, 1] = At(i, r1, x1); }
            m.Sheet(material, tint, p, true, true);
        }
        Ring(KitMaterial.Iron, Wrought, r, -w, r, w);
        if (m.Middle)
        {
            // Its rim is a wedge here, flat outside and running to an edge inside: closed with three rings.
            if (face > 0) { Ring(KitMaterial.Timber, wood, r, w, r - deep, w); Ring(KitMaterial.Timber, wood, r - deep, w, r, -w); }
            else { Ring(KitMaterial.Timber, wood, r - deep, -w, r, -w); Ring(KitMaterial.Timber, wood, r, w, r - deep, -w); }
            for (int k = 0; k < 2; k++)
            {
                var (sin, cos) = MathF.SinCos(MathF.PI * (k + 0.25f) / 2);
                Vector3 way = new(0, cos, sin), across = Vector3.Cross(Vector3.UnitX, way) * 0.05f, end = way * (r - deep), shift = new((k - 0.5f) * 0.02f, 0, 0);
                m.Both(KitMaterial.Timber, wood, hub + shift - end - across, hub + shift - end + across, hub + shift + end + across, hub + shift + end - across, way);
            }
            return;
        }
        Ring(KitMaterial.Timber, wood, r, w, r - deep, w);
        Ring(KitMaterial.Timber, wood, r - deep, -w, r, -w);
        Ring(KitMaterial.Timber, Times(wood, 0.8f), r - deep, w, r - deep, -w);
        for (int k = 0; k < spokes; k++)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * (k + 0.5f) / spokes);
            Vector3 way = new(0, cos, sin);
            // Dished: the spokes lean outwards from the nave to the rim.
            CampTube(m, KitMaterial.Timber, wood, [hub + way * 0.06f + new Vector3(face * 0.035f, 0, 0), hub + way * (r - deep * 0.7f)], [0.027f, 0.021f], 3, Cut.Open);
        }
        CampTube(m, KitMaterial.Timber, Times(wood, 0.85f), [hub - new Vector3(face * 0.10f, 0, 0), hub + new Vector3(face * 0.05f, 0, 0), hub + new Vector3(face * 0.17f, 0, 0)], [0.07f, 0.095f, 0.055f], 6);
    }
}
