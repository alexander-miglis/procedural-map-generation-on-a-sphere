using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Bills and eyes, and what some have on their heads.</summary>
internal static partial class Birds
{
    private static readonly uint Black = Rgb(.045f, .04f, .04f);
    private static readonly uint Glint = Rgb(1, 1, 1);

    /// <summary>The middle line of a bill at t (0 .. 1), and which ways are along and up there.</summary>
    private static (Vector3 At, Vector3 Along, Vector3 Up, Vector3 Side) BillLine(Figure g, float t, bool upper)
    {
        Beak k = g.F.Beak;
        BirdSlice face = g.Slice(3);
        Vector3 ahead = g.Along(3), at = face.Centre, along = ahead;
        float length = k.Length * (upper ? 1 : k.Lower), slope = Rad(k.Slope + (upper ? 0 : -k.Gape));
        const int steps = 24;
        Vector3 Way(float x)
        {
            float a = slope + Rad(Curve(k.Bend, x) * (upper ? 1 : k.Follow));
            return ahead * MathF.Cos(a) + face.Up * MathF.Sin(a);
        }
        for (int i = 0; i < steps * t - 1e-4f; i++) at += Way((i + .5f) / steps) * (length * MathF.Min(1, steps * t - i) / steps);
        along = Way(t);
        return (at, along, Vector3.Cross(along, face.Side), face.Side);
    }

    private static void DrawBill(BirdMesh m, Figure g, int lod)
    {
        Beak k = g.F.Beak;
        m.Skin = KitMaterial.Skin;
        int rows = lod == 0 ? k.Rows : lod == 1 || k.Length > g.F.Head ? 2 : 1, sides = lod == 0 ? k.Sides : 5 - lod;
        if (lod == 0 && g.F.Body < .13f) (rows, sides) = (Math.Min(rows, 3), 5);
        for (int half = 0; half < (lod == 0 ? 2 : 1); half++)
        {
            bool upper = half == 0;
            var slices = new BirdSlice[rows];
            var t = new float[rows];
            for (int i = 0; i < rows; i++)
            {
                // Closer together towards the tip, where it bends.
                float x = t[i] = lod > 0 ? i * .55f : .97f * MathF.Pow(i / (float)rows, .85f);
                var (at, along, up, side) = BillLine(g, x, upper);
                // Its root is hidden in the feathers of the face.
                if (i == 0) at -= g.Along(3) * (k.Length * .05f);
                float high = Curve(k.Up, x) * k.Depth / 2, low = Curve(k.Down, x) * k.Depth / 2, wide = Curve(k.Wide, x) * k.Width / 2;
                slices[i] = lod > 0 ? new(at, side, up, wide, high, low)
                    : upper ? new(at, side, up, wide, high, high * .10f) : new(at - up * (high * .02f), side, up, wide * .90f, high * .08f, low);
            }
            uint Ink(int r, float a)
            {
                uint c = k.Ink(t[r], upper);
                // The gap between the halves.
                return lod == 0 && (upper ? a > .75f : a < .25f) ? Tint.Scale(c, k.Gape > 4 ? .35f : .6f) : c;
            }
            m.Loft(slices, sides, Ink, r => t[r] * k.Length, MathF.PI * k.Depth, lod == 0 ? slices[0].Centre - g.Along(3) * (g.F.Head * .3f) : null, BillLine(g, 1, upper).At);
        }
    }

    private static void DrawEyes(BirdMesh m, Figure g, int lod)
    {
        if (lod == 2) return;
        EyeForm e = g.F.Eye;
        bool small = g.F.Body < .13f;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float s = 2 + e.Along;
            var (at, outward) = g.Skin(s, e.Round, sign);
            Vector3 ahead = g.Along(3), up = g.Slice(3).Up;
            outward = Vector3.Normalize(outward + ahead * MathF.Tan(Rad(e.Ahead)));
            uint skin = g.F.Coat(s, e.Round), rim = e.Rim ?? Tint.Scale(skin, .55f);
            m.Skin = KitMaterial.Skin;
            float r = e.Radius;
            if (lod == 1)
            {
                m.Dome(at - outward * (r * .4f), outward, up, r * .98f, r * .85f, 4, [(1, Black)]);
                continue;
            }
            // Its rim goes down into the skin all round.
            if (small) m.Dome(at, outward, up, r * 1.3f, r, 6, [(1, rim), (.80f, rim), (.80f, Black)], rise: [-.45f, .10f, .10f, .48f]);
            else m.Dome(at, outward, up, r * 1.24f, r, 8, [(1, rim), (.83f, rim), (.83f, e.Iris), (e.Pupil * .83f, e.Iris), (e.Pupil * .83f, Black)], rise: [-.45f, .08f, .08f, .34f, .34f, .46f]);
            // The light of the sky in it, on the same side for both.
            Vector3 light = Vector3.Normalize(outward + up * .62f + ahead * .35f);
            m.Dome(at + outward * (r * .36f) + (light - outward * Vector3.Dot(light, outward)) * (r * .52f), light, up, r * .19f, r * .12f, 4, [(1, Glint)]);
            if (e.Brow > 0)
            {
                Vector3 side = Vector3.Normalize(outward - ahead * Vector3.Dot(outward, ahead));
                Vector3 Ledge(float z, float y, float x) => at + ahead * (z * r) + up * (y * r) + side * (x * r);
                float b = e.Brow;
                uint dark = Tint.Scale(skin, .86f);
                m.Skin = KitMaterial.Feather;
                m.Rod([Ledge(-2.2f, 1.05f, -.7f), Ledge(-.8f, 1.02f, b * .10f - .22f), Ledge(.6f, .80f, b * .30f - .22f), Ledge(1.8f, .24f, b * .05f - .22f), Ledge(2.7f, -.1f, -.8f)],
                      [0, .40f * r, .46f * r, .36f * r, 0], 5, _ => dark, true, true);
            }
        }
    }

    // ---- extras ----

    /// <summary>Feathers from a place on the head, narrow and curved: a crest, a plume, a ruff.</summary>
    /// <param name="slope">Which way it leaves, in the plane of the head: 0 ahead, 90 up, 180 back.</param>
    private static void Plume(BirdMesh m, Figure g, float s, float round, float slope, float length, float width, float sag, uint tint, uint tip, int rows = 4)
    {
        BirdSlice c = g.Slice(s);
        Vector3 d = g.Along(s);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 root = c.Centre + (c.At(sign > 0 ? 2 - round : round) - c.Centre) * .85f, way = d * MathF.Cos(Rad(slope)) + c.Up * MathF.Sin(Rad(slope));
            way = Vector3.Normalize(way + c.Side * (sign * .12f * MathF.Sin(round * MathF.PI)));
            Vector3 up = Vector3.Normalize(Vector3.Cross(way, c.Side));
            if (up.Y < 0 && MathF.Abs(slope) > 90) up = -up;
            m.Skin = KitMaterial.Fur;
            m.Blade(rows, r =>
            {
                float t = r / (rows - 1f);
                Vector3 tangent = Vector3.Normalize(way - Vector3.UnitY * (2 * sag * t));
                Vector3 across = Vector3.Normalize(Vector3.Cross(up, tangent)) * (width * (1 - .55f * t));
                return (root + way * (length * t) - Vector3.UnitY * (sag * length * t * t), across, Vector3.Normalize(Vector3.Cross(tangent, across)));
            }, (r, _) => r == rows - 1 ? tip : tint, length, width);
        }
    }
}
