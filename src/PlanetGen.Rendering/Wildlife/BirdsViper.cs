using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The viper: a stout body with a zigzag down its back, winding along or lying coiled.</summary>
internal static partial class Birds
{
    private sealed record Serpent(float Length, float Thick, float Head, uint Ground, uint Zigzag, uint Belly, float Eye, float Scale);

    private static KitMesh Snake(int who, int lod, Motion motion, float phase, float stride)
    {
        Serpent f = who switch
        {
            0 => new(.74f, .0185f, .040f, Rgb(.62f, .45f, .28f), Rgb(.27f, .17f, .10f), Rgb(.46f, .38f, .28f), .0019f, 1.05f),
            1 => new(.70f, .0165f, .037f, Rgb(.66f, .66f, .60f), Rgb(.10f, .10f, .10f), Rgb(.30f, .30f, .30f), .0019f, .95f),
            2 => new(.74f, .0180f, .040f, Rgb(.66f, .36f, .20f), Rgb(.32f, .13f, .08f), Rgb(.52f, .36f, .26f), .0019f, 1),
            _ => new(.70f, .0205f, .058f, Rgb(.76f, .54f, .34f), Rgb(.36f, .21f, .13f), Rgb(.56f, .46f, .34f), .0044f, .30f)
        };
        stride /= f.Scale;
        bool winds = motion == Motion.Walk;
        Vector3[] path = winds ? Winding(f, phase, stride) : Coiled(f, phase);
        var m = new BirdMesh("Viper") { Grain = 7 / MathF.Sqrt(f.Scale), Skin = KitMaterial.Scale, Frame = Matrix4x4.CreateScale(f.Scale) };

        // The body, and then the head with its narrow neck and wide jaws. Shares of the length of each.
        int body = lod switch { 0 => 46, 1 => 19, _ => 11 };
        (float T, float Half, float Top, float Low)[] head = lod switch
        {
            0 => [(.04f, .24f, .21f, .21f), (.22f, .40f, .25f, .23f), (.42f, .41f, .27f, .23f), (.64f, .32f, .26f, .20f), (.84f, .24f, .22f, .16f), (.96f, .16f, .15f, .12f)],
            1 => [(.05f, .24f, .21f, .21f), (.35f, .41f, .26f, .23f), (.85f, .24f, .22f, .16f)],
            _ => [(.35f, .40f, .27f, .23f)]
        };
        int rows = body + head.Length + 2;
        Vector3 neck = path[^1], along = Vector3.Normalize(path[^1] - path[^3]);
        along = Vector3.Normalize(along with { Y = along.Y * .3f + (winds ? 0 : -.10f) });
        Vector3 left = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along)), over = Vector3.Cross(along, left);
        var slices = new BirdSlice[rows];
        for (int r = 0; r < body; r++)
        {
            float t = (r + .3f) / body, thick = f.Thick * Girth(t);
            slices[r + 1] = Body(t, thick);
        }
        for (int i = 0; i < head.Length; i++) slices[body + 1 + i] = new(neck + along * (head[i].T * f.Head), left, over, head[i].Half * f.Head, head[i].Top * f.Head, head[i].Low * f.Head);
        slices[0] = Body(0, 0);
        slices[^1] = new(neck + along * (1.01f * f.Head) - over * (.02f * f.Head), left, over, 0, 0, 0);

        BirdSlice Body(float t, float thick)
        {
            float x = t * (path.Length - 1);
            int i = Math.Min((int)x, path.Length - 2);
            Vector3 at = Vector3.Lerp(path[i], path[i + 1], x - i), way = Vector3.Normalize(path[Math.Min(i + 2, path.Length - 1)] - path[Math.Max(i - 1, 0)]);
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way));
            // The path is on the ground; the middle of the body is as high as it is thick.
            return new(at + new Vector3(0, thick * .92f, 0), side, Vector3.Cross(way, side), thick * 1.05f, thick, thick * .92f);
        }

        // Columns go round from the belly by the left, over the back, to the belly. Twice two of them are in one place:
        // the edges of the dark band.
        float[] angles = lod switch { 0 => [-1, -.66f, -.38f, 0, 0, 0, 0, .38f, .66f, 1], 1 => [-1, -.45f, 0, 0, 0, 0, .45f, 1], _ => [-1, -.33f, .33f, 1] };
        int columns = angles.Length, l1 = columns / 2 - 2;
        (float From, float To) Band(int r)
        {
            // It swings from side to side, one row to the next, and on the head it is a mark that opens backwards.
            int h = r - body - 1;
            if (h >= 0) return h switch { 0 => (-.16f, .16f), 1 => (-.24f, .24f), 2 => (-.13f, .13f), 3 => (-.05f, .05f), _ => (-.02f, .02f) };
            float swing = r % 2 == 0 ? .105f : -.105f, wide = r < 3 ? .10f : .125f;
            return (swing - wide, swing + wide);
        }
        var p = new Vector3[rows * columns];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < columns; c++)
        {
            float a = angles[c];
            if (lod < 2 && c >= l1 && c < l1 + 4) a = c < l1 + 2 ? Band(r).From : Band(r).To;
            p[r * columns + c] = slices[r].At(a, .92f);
        }
        uint spot = Tint.Mix(f.Zigzag, f.Ground, .35f);
        uint Ink(int r, int c)
        {
            float a = angles[c];
            bool face = r > body;
            if (lod == 2) return MathF.Abs(a) > .9f ? f.Belly : Tint.Mix(f.Ground, f.Zigzag, .35f);
            if (c > l1 && c < l1 + 3) return f.Zigzag;
            if (MathF.Abs(a) > .9f) return f.Belly;
            // A stripe from the eye to the corner of the jaw, a pale lip under it.
            if (face) return MathF.Abs(a) is > .3f and < .5f ? r - body is >= 1 and <= 4 ? f.Zigzag : f.Ground : MathF.Abs(a) > .6f ? Tint.Mix(f.Belly, Rgb(.92f, .86f, .72f), .6f) : f.Ground;
            // Spots on the flanks where the band swings away.
            if (MathF.Abs(a) is > .3f and < .5f) return (r % 2 == 0) == (a < 0) ? spot : f.Ground;
            return MathF.Abs(a) > .6f ? Tint.Mix(f.Ground, f.Belly, .5f) : f.Ground;
        }
        float round = MathF.Tau * f.Thick;
        m.Patch(rows, columns, p, (r, c) => new Vector2(r <= body ? r * f.Length / body : f.Length + (r - body) * f.Head / (head.Length + 1), round * angles[c] / 2 + c * .0004f) * m.Grain, Ink,
                closed: true, pointStart: true, pointEnd: true, columnSeam: lod == 2 ? null : c => c == l1 || c == l1 + 2);
        if (lod == 2) return m.Mesh;

        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 eye = neck + along * (.60f * f.Head) + left * (sign * .315f * f.Head) + over * (.105f * f.Head), outward = Vector3.Normalize(left * sign + along * .3f + over * .2f);
            DrawReptileEye(m, eye - outward * (f.Eye * .2f), outward, (along, left, over), f.Eye, Rgb(.50f, .19f, .09f), f.Ground, lod);
            if (lod > 0) continue;
            // A ledge over the eye, which is what makes it look angry.
            Vector3 ledge = neck + left * (sign * .255f * f.Head) + over * (.185f * f.Head);
            m.Rod([ledge + along * (.42f * f.Head), ledge + along * (.60f * f.Head) + left * (sign * .035f * f.Head), ledge + along * (.78f * f.Head) - over * (.03f * f.Head)], [0, .058f * f.Head, 0], 4, _ => Tint.Mix(f.Ground, f.Zigzag, .3f), true, true);
        }
        if (lod == 0) DrawTongue(m, neck + along * (.93f * f.Head) - over * (.04f * f.Head), along, left, f.Head * (.08f + .62f * Keyed(winds ? [0, 0, 1, .7f, 1, 0, 0, 0] : [0, 0, 0, 0, 1, .7f, 1, 0], phase)), .0007f, Rgb(.12f, .07f, .08f));
        return m.Mesh;
    }

    /// <summary>Half the thickness at a place from the tip of the tail to the neck, as a share of the thickest.</summary>
    private static float Girth(float t) => Curve([.10f, .34f, .62f, .84f, .96f, 1, 1, .95f, .82f, .56f], t);

    /// <summary>
    /// Every part of the body passes where the part before it was, along a wave that is fixed to the ground: one wave
    /// is one stride.
    /// </summary>
    private static Vector3[] Winding(Serpent f, float phase, float stride)
    {
        const int steps = 120;
        var p = new Vector3[steps + 1];
        float k = MathF.Tau / stride, wave = stride * .155f, z = f.Length * .40f, ds = f.Length / steps;
        for (int i = 0; i <= steps; i++)
        {
            // From the head backwards; the head keeps nearer to the middle.
            float s = i * ds, high = wave * Mix(.45f, 1, Smooth(0, .26f * f.Length, s)), angle = k * z + MathF.Tau * phase, slope = high * k * MathF.Cos(angle);
            p[steps - i] = new Vector3(high * MathF.Sin(angle), .010f * Smooth(.10f * f.Length, 0, s), z);
            z -= ds / MathF.Sqrt(1 + slope * slope);
        }
        return p;
    }

    /// <summary>A flat coil from the outside in; then the neck rises, turns back and lays the head over the coils.</summary>
    private static Vector3[] Coiled(Serpent f, float phase)
    {
        const int steps = 160;
        var p = new Vector3[steps + 1];
        float ds = f.Length / steps, breath = 1 + .012f * MathF.Sin(MathF.Tau * phase), neck = f.Length * .84f, look = Rad(Keyed([0, 0, 4, 8, 8, 2, -4, -2], phase));
        var turn = new float[steps + 1];
        for (int i = 1; i <= steps; i++)
        {
            float s = i * ds, r = MathF.Sqrt(MathF.Max(.032f * .032f, .088f * .088f - .0118f * s)) * breath;
            turn[i] = turn[i - 1] + ds * Mix(1 / r, -1 / .070f, Smooth(neck - .02f, neck + .03f, s));
        }
        Vector3 at = default, middle = default;
        for (int i = 0; i <= steps; i++)
        {
            float s = i * ds, a = turn[i] - turn[steps] + look * Smooth(neck, f.Length, s);
            p[i] = at with { Y = f.Thick * 1.75f * Smooth(neck - .07f, neck + .05f, s) };
            at += new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * ds;
            if (s < neck) middle += p[i] with { Y = 0 } / (neck / ds);
        }
        for (int i = 0; i <= steps; i++) p[i] -= middle;
        return p;
    }
}
