// Parameters are described where their name does not say enough.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

// What stands and hangs before the houses of the north: signs, casks, washing, stairs, galleries, ovens. Front to +z.
public static partial class Architecture
{
    private enum NorseEmblem { Pretzel, Loaf, Fish, Boot, Shears, Key, Jug, Cask, Hammer, Tub, Spindle, Horseshoe }

    /// <summary>The outlines an emblem is cut from, in a square of 1 around the origin.</summary>
    private static Vector2[][] NorseCut(NorseEmblem what) => what switch
    {
        NorseEmblem.Loaf => [[new(-0.42f, -0.16f), new(0.42f, -0.16f), new(0.46f, 0.02f), new(0.3f, 0.2f), new(-0.3f, 0.2f), new(-0.46f, 0.02f)]],
        NorseEmblem.Fish => [[new(-0.18f, 0), new(0.08f, -0.17f), new(0.34f, -0.1f), new(0.46f, 0.02f), new(0.3f, 0.14f), new(0.08f, 0.18f)], [new(-0.46f, -0.18f), new(-0.14f, 0), new(-0.36f, 0)], [new(-0.36f, 0), new(-0.14f, 0), new(-0.46f, 0.2f)]],
        NorseEmblem.Boot => [[new(-0.22f, -0.4f), new(0.04f, -0.4f), new(0.04f, 0.42f), new(-0.24f, 0.42f)], [new(0.04f, -0.4f), new(0.4f, -0.4f), new(0.4f, -0.24f), new(0.04f, -0.1f)]],
        NorseEmblem.Shears => [[new(-0.05f, -0.05f), new(0.28f, 0.42f), new(0.12f, 0.44f), new(-0.13f, 0.02f)], [new(0.13f, 0.02f), new(-0.12f, 0.44f), new(-0.28f, 0.42f), new(0.05f, -0.05f)], [new(-0.3f, -0.42f), new(-0.08f, -0.42f), new(0.06f, -0.06f), new(-0.14f, -0.06f)], [new(0.08f, -0.42f), new(0.3f, -0.42f), new(0.14f, -0.06f), new(-0.02f, -0.06f)]],
        NorseEmblem.Key => [[new(-0.07f, -0.44f), new(0.07f, -0.44f), new(0.07f, 0.12f), new(-0.07f, 0.12f)], [new(-0.2f, 0.12f), new(0.2f, 0.12f), new(0.26f, 0.3f), new(0.12f, 0.45f), new(-0.12f, 0.45f), new(-0.26f, 0.3f)], [new(0.07f, -0.42f), new(0.28f, -0.42f), new(0.28f, -0.2f), new(0.07f, -0.2f)]],
        NorseEmblem.Jug => [[new(-0.18f, -0.42f), new(0.18f, -0.42f), new(0.3f, -0.1f), new(0.12f, 0.24f), new(-0.12f, 0.24f), new(-0.3f, -0.1f)], [new(-0.12f, 0.24f), new(0.12f, 0.24f), new(0.18f, 0.42f), new(-0.18f, 0.42f)], [new(0.26f, -0.02f), new(0.42f, 0.02f), new(0.4f, 0.3f), new(0.3f, 0.2f)], [new(0.3f, 0.2f), new(0.4f, 0.3f), new(0.15f, 0.34f)]],
        NorseEmblem.Cask => [[new(-0.22f, -0.4f), new(0.22f, -0.4f), new(0.33f, 0), new(0.22f, 0.4f), new(-0.22f, 0.4f), new(-0.33f, 0)]],
        NorseEmblem.Hammer => [[new(-0.06f, -0.44f), new(0.06f, -0.44f), new(0.06f, 0.14f), new(-0.06f, 0.14f)], [new(-0.34f, 0.14f), new(0.26f, 0.14f), new(0.38f, 0.28f), new(0.26f, 0.42f), new(-0.34f, 0.42f)]],
        NorseEmblem.Tub => [[new(-0.3f, -0.34f), new(0.3f, -0.34f), new(0.42f, 0.16f), new(-0.42f, 0.16f)], [new(-0.42f, 0.16f), new(-0.26f, 0.16f), new(-0.26f, 0.36f), new(-0.42f, 0.36f)], [new(0.26f, 0.16f), new(0.42f, 0.16f), new(0.42f, 0.36f), new(0.26f, 0.36f)]],
        NorseEmblem.Spindle => [[new(-0.05f, -0.46f), new(0.05f, -0.46f), new(0.05f, 0.46f), new(-0.05f, 0.46f)], [new(0.05f, -0.24f), new(0.28f, 0), new(0.05f, 0.28f)], [new(-0.05f, -0.24f), new(-0.05f, 0.28f), new(-0.28f, 0)]],
        NorseEmblem.Horseshoe => [[new(-0.36f, -0.36f), new(-0.2f, -0.36f), new(-0.2f, 0.06f), new(-0.38f, 0.1f)], [new(0.2f, -0.36f), new(0.36f, -0.36f), new(0.38f, 0.1f), new(0.2f, 0.06f)], [new(-0.38f, 0.1f), new(-0.2f, 0.06f), new(0, 0.2f), new(0, 0.42f), new(-0.24f, 0.34f)], [new(0.2f, 0.06f), new(0.38f, 0.1f), new(0.24f, 0.34f), new(0, 0.42f), new(0, 0.2f)]],
        _ => []
    };

    /// <summary>A sign on an iron arm, seen by whoever comes along the street. A baker hangs out the pretzel itself.</summary>
    /// <param name="reach">How far the arm stands out from the wall at <paramref name="z"/>.</param>
    private static void NorseSign(Mason m, float x, float y, float z, float reach, NorseEmblem what, uint board, uint paint)
    {
        if (m.Far) return;
        float size = Math.Min(0.72f, reach * 0.82f), at = z + reach - size / 2 - 0.02f, middle = y - 0.16f - size / 2;
        m.Beam(KitMaterial.Iron, Wrought, new(x, y, z - 0.05f), new(x, y, z + reach), 0.045f, 0.05f, m.Near);
        if (m.Near)
        {
            m.Beam(KitMaterial.Iron, Wrought, new(x, y + 0.42f, z - 0.02f), new(x, y + 0.02f, z + reach * 0.72f), 0.03f, 0.03f, false);
            foreach (int s in (ReadOnlySpan<int>)[-1, 1]) m.Beam(KitMaterial.Iron, Wrought, new(x, y, at + s * size * 0.32f), new(x, y - 0.2f, at + s * size * 0.32f), 0.02f, 0.02f, false);
        }
        if (what == NorseEmblem.Pretzel)
        {
            // One roll of dough, crossed over itself.
            ReadOnlySpan<Vector2> knot = [new(-0.10f, 0.02f), new(0.12f, -0.18f), new(0.34f, -0.34f), new(0.48f, -0.08f), new(0.40f, 0.26f), new(0.14f, 0.32f), new(0, 0.10f), new(-0.14f, 0.32f), new(-0.40f, 0.26f), new(-0.48f, -0.08f), new(-0.34f, -0.34f), new(-0.12f, -0.18f), new(0.10f, 0.02f)];
            for (int i = 0; i + 1 < knot.Length; i++)
            {
                Vector2 a = knot[i] * size * 1.15f, b = knot[i + 1] * size * 1.15f;
                float side = i * 0.005f;
                m.Beam(KitMaterial.Plaster, paint, new(x + side, middle + a.Y, at + a.X), new(x + side, middle + b.Y, at + b.X), size * 0.13f, size * 0.15f);
            }
            return;
        }
        m.Block(KitMaterial.Planks, board, x, middle - size / 2, at, 0.06f, size, size, Sides.None);
        foreach (Vector2[] cut in NorseCut(what))
            foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            {
                var face = new Vector3[cut.Length];
                for (int i = 0; i < face.Length; i++) face[i] = new(x + s * 0.04f, middle + cut[i].Y * size * 0.88f, at + cut[i].X * size * 0.88f);
                NorseSkin(m, KitMaterial.Plaster, paint, new(s, 0, 0), face);
            }
    }

    // ---- Wares ------------------------------------------------------------------------------------

    /// <summary>A cask with two hoops, standing, or lying with its head to the street.</summary>
    private static void NorseCask(Mason m, float x, float y, float z, float r, float h, uint wood, bool lying = false)
    {
        if (m.Far) return;
        using var _ = m.Within((lying ? Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, r, -h / 2) : Matrix4x4.Identity) * Matrix4x4.CreateTranslation(x, y, z));
        float end = r * 0.82f;
        if (m.Middle) { m.Lathe(KitMaterial.Planks, wood, 0, 0, 5, lying ? [new(0.01f, 0), new(r * 0.9f, 0), new(r * 0.9f, h), new(0.01f, h)] : [new(end, 0), new(r, h / 2), new(end, h), new(0.01f, h)]); return; }
        if (lying) m.Lathe(KitMaterial.Planks, Times(wood, 0.8f), 0, 0, 8, [new(0.01f, 0.03f), new(end, 0)]);
        m.Lathe(KitMaterial.Planks, wood, 0, 0, 8, [new(end, 0), new(r, h * 0.5f), new(end, h), new(end - 0.03f, h - 0.03f), new(0.01f, h - 0.03f)]);
        foreach (float t in (ReadOnlySpan<float>)[0.2f, 0.8f])
        {
            // Close about the staves, or one sees through between.
            Vector2 At(float y) => new(end + (r - end) * (1 - MathF.Abs(1 - 2 * y / h)) + 0.005f, y);
            m.Lathe(KitMaterial.Iron, Wrought, 0, 0, 8, [At(h * t - 0.035f), At(h * t + 0.035f)]);
        }
    }

    private static void NorseSack(Mason m, float x, float y, float z, float r, uint cloth)
    {
        if (!m.Near) return;
        m.Lathe(KitMaterial.Canvas, cloth, x, z, m.Pick(7, 4, 0), [new(r * 0.8f, y), new(r, y + r * 0.8f), new(r * 0.42f, y + r * 2.0f), new(r * 0.5f, y + r * 2.3f), new(0.01f, y + r * 2.2f)]);
    }

    /// <summary>Split wood stacked against a wall, its sawn ends to the front.</summary>
    private static void NorseWoodpile(Mason m, float x0, float x1, float y, float z, float h, float deep)
    {
        if (m.Far) return;
        m.Box(KitMaterial.Timber, Rgb(0.6f, 0.52f, 0.44f), new(x0, y, z), new(x1, y + h - 0.05f, z + deep - 0.042f), Sides.Bottom, Vector3.UnitZ);
        if (!m.Near) return;
        int across = Math.Max(2, (int)((x1 - x0) / 0.3f)), up = Math.Max(2, (int)(h / 0.26f));
        for (int i = 0; i < across; i++)
            for (int j = 0; j < up; j++)
            {
                float r = 0.11f + (float)m.Trim.Range(0, 0.03), cx = x0 + (x1 - x0) * (i + 0.5f + j % 2 * 0.4f) / (across + 0.4f), cy = y + (h - 0.12f) * (j + 0.5f) / up, cz = z + deep - 0.04f + (float)m.Trim.Range(0, 0.012);
                uint tint = Times(Rgb(1, 0.90f, 0.74f), (float)m.Trim.Range(0.75, 1));
                m.Poly(KitMaterial.Timber, tint, [new(cx - r, cy - r, cz), new(cx + r, cy - r * 0.8f, cz), new(cx + r * 0.8f, cy + r, cz), new(cx - r * 0.6f, cy + r, cz)]);
            }
    }

    /// <summary>A rope from one point to another with the washing on it.</summary>
    private static void NorseWashing(Mason m, Vector3 a, Vector3 b, float drop, int seed)
    {
        if (m.Far) return;
        Vector3 At(float t) => Vector3.Lerp(a, b, t) - Vector3.UnitY * (0.18f * 4 * t * (1 - t));
        Vector3 out_ = Vector3.Normalize(Vector3.Cross(b - a, Vector3.UnitY)) * 0.05f;
        if (m.Near) for (int i = 0; i < 4; i++) m.Beam(KitMaterial.Rope, White, At(i / 4f), At((i + 1) / 4f), 0.025f, 0.025f, false);
        ReadOnlySpan<uint> dyes = [Rgb(1, 0.97f, 0.9f), Rgb(0.80f, 0.30f, 0.24f), Rgb(0.95f, 0.92f, 0.84f), Rgb(0.36f, 0.46f, 0.66f), Rgb(0.90f, 0.76f, 0.42f), Rgb(0.85f, 0.82f, 0.76f), Rgb(0.45f, 0.55f, 0.36f)];
        int n = Math.Max(2, (int)(Vector3.Distance(a, b) / (m.Near ? 0.75f : 1.1f)));
        for (int i = 0; i < n; i++)
        {
            float t0 = (i + 0.14f) / n, t1 = (i + 0.86f) / n, long_ = drop * (0.55f + (seed * 7 + i * 5) % 6 * 0.09f);
            Vector3 p = At(t0), q = At(t1), d = Vector3.UnitY * long_, w = out_ * ((i & 1) == 0 ? 1 : -1);
            m.Both(KitMaterial.Cloth, dyes[(seed + i * 3) % dyes.Length], p - d + w, q - d * 0.96f + w, q, p);
        }
    }

    // ---- Stairs and galleries ---------------------------------------------------------------------

    /// <summary>
    /// A straight flight along x, from the ground at x0 up to a floor at x1, between two depths. It may go either way.
    /// </summary>
    /// <param name="rail">Colour of the hand rail on its front, or 0 for none.</param>
    private static void NorseStairs(Mason m, float x0, float y0, float x1, float y1, float z0, float z1, uint wood, uint rail, KitMaterial work = KitMaterial.Planks)
    {
        if (m.Far) return;
        float way = MathF.Sign(x1 - x0), long_ = MathF.Abs(x1 - x0), high = y1 - y0;
        int n = Math.Max(3, (int)MathF.Round(high / 0.22f));
        bool solid = work != KitMaterial.Planks;
        void Side(float z, bool front, ReadOnlySpan<Vector3> p)
        {
            NorseSkin(m, solid ? work : KitMaterial.Timber, wood, new(0, 0, front ? 1 : -1), p, solid ? default : new Vector3(x1 - x0, high, 0));
        }
        if (m.Middle) NorseSkin(m, work, wood, Vector3.UnitY, [new(x0, y0, z0), new(x0, y0, z1), new(x1, y1, z1), new(x1, y1, z0)]);
        for (int i = 0; i < n && m.Near; i++)
        {
            float a = x0 + way * long_ * i / n, b = x0 + way * long_ * (i + 1) / n, y = y0 + high * (i + 1) / n, low = y0 + high * i / n, l = Math.Min(a, b), r = Math.Max(a, b);
            m.Quad(work, wood, new(l, y, z1), new(r, y, z1), new(r, y, z0), new(l, y, z0), Vector3.UnitX);
            NorseSkin(m, work, Times(wood, 0.8f), new(-way, 0, 0), [new(a, low, z0), new(a, low, z1), new(a, y, z1), new(a, y, z0)], Vector3.UnitZ);
        }
        // Stringers, or for a flight of stone its whole flank.
        float over = high / n, last = x1 - way * long_ / n;
        foreach (float z in (ReadOnlySpan<float>)[z0, z1])
        {
            bool front = z > z0;
            if (solid && (!front || m.Middle)) Side(z, front, [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z)]);
            else if (solid)
            {
                Side(z, front, [new(x0, y0, z), new(x1, y0, z), new(x1, y1 + 0.02f, z), new(last, y1 + 0.02f, z), new(x0, y0 + over + 0.02f, z)]);
                // It rises a little over the treads.
                Side(z, !front, [new(x0, y0, z), new(x1, y1 - over, z), new(x1, y1 + 0.02f, z), new(last, y1 + 0.02f, z), new(x0, y0 + over + 0.02f, z)]);
            }
            else
            {
                Side(z, front, [new(x0, y0, z), new(x0 + way * 0.3f, y0, z), new(x1, y1 - 0.3f, z), new(x1, y1 + 0.02f, z), new(last, y1 + 0.02f, z), new(x0, y0 + over + 0.02f, z)]);
                Side(z, !front, [new(x0, y0, z), new(x0 + way * 0.3f, y0, z), new(x1, y1 - 0.3f, z), new(x1, y1 + 0.02f, z), new(last, y1 + 0.02f, z), new(x0, y0 + over + 0.02f, z)]);
            }
        }
        if (!solid) NorseSkin(m, KitMaterial.Planks, Times(wood, 0.6f), -Vector3.UnitY, [new(x0 + way * 0.3f, y0, z0), new(x1, y1 - 0.3f, z0), new(x1, y1 - 0.3f, z1), new(x0 + way * 0.3f, y0, z1)], Vector3.UnitZ);
        if (!solid) NorseSkin(m, KitMaterial.Planks, Times(wood, 0.6f), new(way, 0, 0), [new(x1, y1 - 0.3f, z0), new(x1, y1 - 0.3f, z1), new(x1, y1, z1), new(x1, y1, z0)]);
        if (rail == 0 || !m.Near) return;
        m.Beam(KitMaterial.Timber, rail, new(x0, y0 + 1.05f, z1 - 0.055f), new(x1, y1 + 0.98f, z1 - 0.055f), 0.08f, 0.09f);
        for (int i = 0; i <= 3; i++)
        {
            float t = i / 3f, x = x0 + (x1 - x0) * (0.05f + 0.9f * t), y = y0 + high * (0.05f + 0.9f * t);
            m.Beam(KitMaterial.Timber, rail, new(x, y, z1 - 0.055f), new(x, y + 1.0f, z1 - 0.055f), 0.07f, 0.07f, false);
        }
    }

    /// <summary>What keeps people from falling off a gallery.</summary>
    private enum NorseRail { Boards, Bars, Crosses, Carved }

    /// <summary>
    /// A gallery along a wall: a floor, posts up to whatever is above and a rail. It is drawn in the coordinates of the wall.
    /// </summary>
    /// <param name="y">Height of its floor.</param>
    /// <param name="top">Where its posts end, and <paramref name="foot"/> where they begin.</param>
    /// <param name="ends">1 closes the left end with a rail, 2 the right.</param>
    private static void NorseGallery(Mason m, Facade f, float x0, float x1, float y, float deep, float top, float foot, int bays, NorseRail kind, uint wood, uint paint, int ends = 3, KitMaterial work = KitMaterial.Timber, bool floor = true)
    {
        // Nobody builds a rail of the bricks that frame the windows.
        if (work == KitMaterial.Brick) (work, paint) = (KitMaterial.Timber, wood);
        if (m.Far)
        {
            // Its shadow and its rail are one dark and one light band.
            if (floor && ends != 0) m.Both(KitMaterial.Planks, paint, f.At(x0, y - 0.1f, deep), f.At(x1, y - 0.1f, deep), f.At(x1, y + 0.95f, deep), f.At(x0, y + 0.95f, deep), f.Right);
            return;
        }
        if (floor) m.Slab(f, KitMaterial.Planks, wood, x0, x1, y - 0.14f, y, deep, f.Out);
        int posts = m.Middle ? Math.Max(1, bays / 2) : bays;
        for (int i = 0; i <= posts; i++)
        {
            float x = Math.Clamp(x0 + (x1 - x0) * i / posts, x0 + 0.08f, x1 - 0.08f);
            m.Beam(work, paint, f.At(x, foot, deep - 0.09f), f.At(x, top, deep - 0.09f), 0.15f, 0.15f, false);
            if (m.Near && kind != NorseRail.Boards && i < bays) m.Beam(work, paint, f.At(x + 0.05f, top - 0.5f, deep - 0.09f), f.At(x + 0.45f, top - 0.04f, deep - 0.09f), 0.09f, 0.1f, false);
        }
        float front = deep - 0.06f;
        Span(x0, x1, x => f.At(x, 0, front), f.Out);
        if ((ends & 1) != 0) Span(0.05f, front, z => f.At(x0 + 0.05f, -0.009f, z), -f.Right);
        if ((ends & 2) != 0) Span(0.05f, front, z => f.At(x1 - 0.05f, -0.009f, z), f.Right);

        void Span(float a, float b, Func<float, Vector3> at, Vector3 away)
        {
            Vector3 up = Vector3.UnitY;
            Vector3 P(float t, float h, float proud = 0) => at(t) + up * (y + h) + away * proud;
            void Pane(KitMaterial material, uint tint, float s0, float h0, float s1, float h1)
            {
                NorseSkin(m, material, tint, away, [P(s0, h0), P(s1, h0), P(s1, h1), P(s0, h1)]);
                NorseSkin(m, material, Times(tint, 0.8f), -away, [P(s0, h0), P(s1, h0), P(s1, h1), P(s0, h1)]);
            }
            if (m.Middle || kind == NorseRail.Boards)
            {
                Pane(work == KitMaterial.Timber ? KitMaterial.Planks : work, paint, a, 0, b, kind == NorseRail.Boards ? 0.92f : 0.8f);
                if (m.Near) m.Beam(work, wood, P(a, 0.95f), P(b, 0.95f), 0.13f, 0.08f, false);
                return;
            }
            m.Beam(work, wood, P(a, 0.96f), P(b, 0.96f), 0.12f, 0.09f, false);
            int n = Math.Max(1, (int)MathF.Round((b - a) / (kind == NorseRail.Bars ? 0.3f : kind == NorseRail.Carved ? 0.34f : 1.0f)));
            for (int i = 0; i < n; i++)
            {
                float s0 = a + (b - a) * i / n, s1 = a + (b - a) * (i + 1) / n, s = (s0 + s1) / 2, w = (s1 - s0) / 2;
                if (kind == NorseRail.Crosses)
                {
                    m.Beam(work, paint, P(s0, 0.05f), P(s1, 0.92f), 0.05f, 0.08f, false, away);
                    m.Beam(work, paint, P(s0, 0.92f, -0.05f), P(s1, 0.05f, -0.05f), 0.05f, 0.08f, false, away);
                }
                else if (kind == NorseRail.Bars) m.Beam(work, paint, P(s, 0), P(s, 0.92f), 0.06f, 0.06f, false);
                else
                {
                    // A board sawn to a waist.
                    Vector3[] cut = [P(s - w * 0.7f, 0), P(s + w * 0.7f, 0), P(s + w * 0.28f, 0.32f), P(s + w * 0.72f, 0.62f), P(s + w * 0.4f, 0.92f), P(s - w * 0.4f, 0.92f), P(s - w * 0.72f, 0.62f), P(s - w * 0.28f, 0.32f)];
                    foreach (int half in (ReadOnlySpan<int>)[0, 1])
                    {
                        Vector3[] part = half == 0 ? [cut[0], cut[1], cut[2], cut[7]] : [cut[7], cut[2], cut[3], cut[4], cut[5], cut[6]];
                        NorseSkin(m, work, paint, away, part);
                        NorseSkin(m, work, Times(paint, 0.8f), -away, part);
                    }
                }
            }
        }
    }

    /// <summary>An upright stave or stone pillar with a foot and a head, and struts to the beam it carries.</summary>
    /// <param name="round">Turned; otherwise square.</param>
    /// <param name="arms">Whether struts go left and right to the beam.</param>
    private static void NorsePillar(Mason m, float x, float z, float y, float h, float size, KitMaterial work, uint tint, bool round, uint strut, int arms = 3)
    {
        if (m.Far) { m.Block(work, tint, x, y, z, size, h + 0.23f, size, Sides.Bottom | Sides.Top); return; }
        bool stone = work is KitMaterial.Ashlar or KitMaterial.Rubble or KitMaterial.Brick;
        if (m.Near || size > 0.3f) m.Block(stone ? work : KitMaterial.Ashlar, stone ? tint : Rgb(0.9f, 0.88f, 0.84f), x, y, z, size * 1.5f, 0.28f, size * 1.5f);
        else (y, h) = (y - 0.28f, h + 0.28f);
        if (round) m.Lathe(work, tint, x, z, m.Pick(8, 5, 0), m.Middle ? [new(size * 0.55f, y + 0.28f), new(size * 0.46f, y + h * 0.86f), new(size * 0.8f, y + h)] : [new(size * 0.6f, y + 0.28f), new(size * 0.44f, y + h * 0.5f), new(size * 0.5f, y + h * 0.86f), new(size * 0.8f, y + h - 0.12f), new(size * 0.8f, y + h)]);
        else
        {
            m.Block(work, tint, x, y + 0.28f, z, size, h - 0.28f, size, Sides.Bottom | Sides.Top);
            if (stone && m.Near) m.Block(work, Times(tint, 1), x, y + h - 0.3f, z, size * 1.35f, 0.18f, size * 1.35f, Sides.None);
        }
        if (!m.Near || strut == 0) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            if ((arms & (s < 0 ? 1 : 2)) != 0) m.Beam(KitMaterial.Timber, strut, new(x + s * size * 0.4f, y + h - 0.75f, z), new(x + s * 0.72f, y + h + 0.03f, z), 0.13f, 0.15f, false);
    }

    // ---- Shops and hearths ------------------------------------------------------------------------

    /// <summary>The board before a shop window with wares on it. The window is in a wall at <paramref name="z"/>.</summary>
    /// <param name="wares">0 loaves, 1 jugs, 2 fish, 3 cloth, 4 cheeses.</param>
    private static void NorseCounter(Mason m, float x0, float x1, float y, float z, uint wood, int wares)
    {
        if (m.Far) return;
        m.Box(KitMaterial.Planks, wood, new(x0, y - 0.07f, z - 0.02f), new(x1, y, z + 0.48f), Sides.Back, Vector3.UnitX);
        if (!m.Near) return;
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.15f, x1 - 0.15f]) m.Beam(KitMaterial.Timber, wood, new(x, y - 0.5f, z - 0.02f), new(x, y - 0.06f, z + 0.38f), 0.07f, 0.07f, false);
        int n = Math.Max(2, (int)((x1 - x0) / 0.3f));
        for (int i = 0; i < n; i++)
        {
            float x = x0 + (x1 - x0) * (i + 0.5f) / n, d = z + 0.26f + (i % 2) * 0.06f, shade = (float)m.Trim.Range(0.8, 1);
            switch (wares)
            {
                case 0: m.Lathe(KitMaterial.Plaster, Times(Rgb(0.80f, 0.54f, 0.28f), shade), x, d, 6, [new(0.13f, y), new(0.12f, y + 0.07f), new(0.01f, y + 0.12f)]); break;
                case 1: m.Lathe(KitMaterial.Plaster, Times(i % 3 == 0 ? Rgb(0.42f, 0.50f, 0.34f) : Rgb(0.72f, 0.40f, 0.26f), shade), x, d, 6, [new(0.07f, y), new(0.12f, y + 0.12f), new(0.05f, y + 0.24f), new(0.07f, y + 0.29f), new(0.01f, y + 0.26f)]); break;
                case 2: m.Box(KitMaterial.Plaster, Times(Rgb(0.62f, 0.68f, 0.72f), shade), new(x - 0.05f, y, d - 0.18f), new(x + 0.05f, y + 0.05f, d + 0.16f)); break;
                case 3: m.Block(KitMaterial.Cloth, (i % 4) switch { 0 => Rgb(0.75f, 0.24f, 0.2f), 1 => Rgb(0.30f, 0.40f, 0.62f), 2 => Rgb(0.88f, 0.74f, 0.36f), _ => Rgb(0.40f, 0.52f, 0.34f) }, x, y, d, 0.24f, 0.12f + i % 3 * 0.05f, 0.34f); break;
                default: m.Lathe(KitMaterial.Plaster, Times(Rgb(0.95f, 0.80f, 0.42f), shade), x, d, 6, [new(0.12f, y), new(0.13f, y + 0.1f), new(0.01f, y + 0.1f)]); break;
            }
        }
    }

    /// <summary>A cloth stretched from a wall over the wares before it, on two poles.</summary>
    private static void NorseAwning(Mason m, float x0, float x1, float y, float z, float reach, uint cloth, uint stripe, uint pole)
    {
        if (m.Far) return;
        float drop = reach * 0.42f;
        int n = m.Near && stripe != 0 ? Math.Max(3, (int)((x1 - x0) / 0.42f)) : 1;
        for (int i = 0; i < n; i++)
        {
            float a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n;
            uint tint = i % 2 == 0 ? cloth : stripe;
            m.Both(KitMaterial.Canvas, tint, new(a, y - drop, z + reach), new(b, y - drop, z + reach), new(b, y, z), new(a, y, z));
            if (m.Near) m.Both(KitMaterial.Canvas, Times(tint, 0.9f), new(a, y - drop - 0.2f, z + reach + 0.01f), new(b, y - drop - 0.2f, z + reach + 0.01f), new(b, y - drop, z + reach), new(a, y - drop, z + reach));
        }
        if (!m.Near) return;
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.05f, x1 - 0.05f]) m.Beam(KitMaterial.Timber, pole, new(x, y - drop - 0.75f, z), new(x, y - drop - 0.02f, z + reach - 0.03f), 0.05f, 0.05f, false);
    }

    /// <summary>A baker's oven: a dome of clay on a stone bench, its mouth to +z.</summary>
    private static void NorseOven(Mason m, float x, float z, float r, float bench, KitMaterial wall, uint stone, uint clay)
    {
        m.Block(wall, stone, x, 0, z, 2 * r, bench, 2 * r);
        m.Lathe(KitMaterial.Plaster, clay, x, z, m.Pick(12, 7, 5), m.Far ? [new(r * 0.96f, bench), new(r * 0.7f, bench + r * 0.75f), new(0.02f, bench + r)] : [new(r * 0.95f, bench), new(r * 0.93f, bench + r * 0.4f), new(r * 0.7f, bench + r * 0.78f), new(r * 0.35f, bench + r * 0.98f), new(0.02f, bench + r * 1.03f)]);
        if (m.Far) return;
        var f = new Facade(new(x, bench, z + r), Vector3.UnitX);
        float w = r * 0.42f;
        m.Box(KitMaterial.Brick, White, new(x - w - 0.2f, bench, z + r * 0.4f), new(x + w + 0.2f, bench + r * 0.72f, z + r), Sides.Bottom | Sides.Back);
        Vector2[] mouth = new Opening(0, 0.02f, 2 * w, r * 0.52f, Head.Round).Outline(m.Pick(3, 2, 1));
        var dark = new Vector3[mouth.Length];
        for (int i = 0; i < dark.Length; i++) dark[i] = f.At(mouth[i], 0.012f);
        m.Poly(KitMaterial.Iron, Rgb(0.30f, 0.16f, 0.10f), dark);
        if (m.Near) m.Quad(KitMaterial.Plaster, Rgb(1, 0.50f, 0.16f), f.At(-w * 0.6f, 0.03f, 0.02f), f.At(w * 0.6f, 0.03f, 0.02f), f.At(w * 0.35f, 0.14f, 0.02f), f.At(-w * 0.35f, 0.14f, 0.02f));
    }

    private static void NorseBench(Mason m, float x0, float x1, float z, uint wood)
    {
        if (m.Far) return;
        m.Box(KitMaterial.Planks, wood, new(x0, 0.40f, z - 0.17f), new(x1, 0.47f, z + 0.17f), Sides.None, Vector3.UnitX);
        if (!m.Near) return;
        int n = Math.Max(2, (int)((x1 - x0) / 1.8f) + 1);
        for (int i = 0; i < n; i++) m.Block(KitMaterial.Timber, wood, x0 + 0.15f + (x1 - x0 - 0.3f) * i / (n - 1), 0, z, 0.1f, 0.4f, 0.28f, Sides.Bottom | Sides.Top);
    }

    /// <summary>A long trough hewn from a trunk, with water in it.</summary>
    private static void NorseTrough(Mason m, float x0, float x1, float z, uint wood, uint fill)
    {
        if (m.Far) return;
        const float half = 0.3f, wall = 0.07f, high = 0.55f;
        float level = m.Near ? high - 0.1f : high - 0.004f;
        m.Box(KitMaterial.Timber, wood, new(x0, 0, z - half), new(x1, high, z + half), Sides.Bottom | Sides.Top, Vector3.UnitX);
        m.Quad(KitMaterial.Plaster, fill, new(x0, level, z + half), new(x1, level, z + half), new(x1, level, z - half), new(x0, level, z - half));
        if (!m.Near) return;
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
        {
            m.Box(KitMaterial.Timber, wood, new(x0 - 0.003f, high - 0.14f, z + (s > 0 ? half - wall : -half - 0.004f)), new(x1 + 0.003f, high, z + (s > 0 ? half + 0.004f : wall - half)), Sides.Bottom, Vector3.UnitX);
            float x = s > 0 ? x1 : x0;
            m.Box(KitMaterial.Timber, wood, new(x - (s > 0 ? 0.1f : 0.004f), high - 0.14f, z - half + wall), new(x + (s > 0 ? 0.004f : 0.1f), high - 0.005f, z + half - wall), Sides.Bottom, Vector3.UnitZ);
        }
    }

    /// <summary>A broad-leaved tree in a yard.</summary>
    private static void NorseTree(Mason m, float x, float z, float h, uint leaf)
    {
        m.Lathe(KitMaterial.Timber, Rgb(0.8f, 0.72f, 0.64f), x, z, m.Pick(6, 4, 3), [new(0.24f, 0), new(0.15f, h * 0.5f)]);
        int sides = m.Pick(8, 5, 4);
        void Ball(float dx, float y, float dz, float r, uint tint) => m.Lathe(KitMaterial.Thatch, tint, x + dx, z + dz, sides, m.Far ? [new(0.02f, y - r * 0.8f), new(r, y), new(0.02f, y + r)] : [new(0.02f, y - r * 0.8f), new(r * 0.85f, y - r * 0.35f), new(r, y + r * 0.15f), new(r * 0.6f, y + r * 0.75f), new(0.02f, y + r)]);
        Ball(0, h * 0.72f, 0, h * 0.28f, leaf);
        if (m.Far) return;
        Ball(h * 0.16f, h * 0.58f, h * 0.08f, h * 0.19f, Times(leaf, 0.86f));
        if (m.Near) Ball(-h * 0.15f, h * 0.62f, -h * 0.06f, h * 0.18f, Times(leaf, 0.93f));
    }

    /// <summary>A gateway cut into a front that does not go through: a deep reveal with a pair of doors at its back.</summary>
    private static void NorseGateway(Mason m, float x, float z, float w, float h, float deep, uint leaf)
    {
        if (m.Far) return;
        m.Quad(KitMaterial.Planks, Times(leaf, 0.7f), new(x - w / 2 - 0.05f, 0, z - deep + 0.01f), new(x + w / 2 + 0.05f, 0, z - deep + 0.01f), new(x + w / 2 + 0.05f, h + 0.05f, z - deep + 0.01f), new(x - w / 2 - 0.05f, h + 0.05f, z - deep + 0.01f));
        if (!m.Near) return;
        var f = new Facade(new(x, 0, z - deep + 0.01f), Vector3.UnitX);
        m.Bar(f, Times(leaf, 0.4f), 0, 0, 0, h, 0.05f, 0.03f, false, KitMaterial.Timber, true);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1])
            foreach (float t in (ReadOnlySpan<float>)[0.2f, 0.75f]) m.Bar(f, Wrought, s * w * 0.48f, h * t, s * w * 0.1f, h * t, 0.09f, 0.04f, false, KitMaterial.Iron, true);
    }
}
