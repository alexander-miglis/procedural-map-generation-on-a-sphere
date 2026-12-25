using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Butterflies: one build, and a different pattern for each individual.</summary>
internal static partial class Birds
{
    /// <summary>Half the span, the share of a wing inside its border, and the colours.</summary>
    /// <param name="Ink">By wing (true in front), ring (0 the root, 1 the edge of the field, 2 the inner edge of the border, 3 the rim), place round the rim from the front, upper side.</param>
    private sealed record Wings(float Span, float Field, Vector2[] Back, Func<bool, int, int, bool, uint> Ink, uint Body);

    // Outlines, from the front edge round to the body; to the side and ahead, in shares of half the span.
    private static readonly Vector2[] FrontWing = [new(.46f, .50f), new(.96f, .74f), new(.92f, .40f), new(.70f, .04f), new(.10f, -.06f)];
    private static readonly Vector2[] BackWing = [new(.56f, .06f), new(.80f, -.24f), new(.68f, -.62f), new(.36f, -.80f), new(.07f, -.52f)];

    private static readonly Vector2[] TailedWing = [new(.58f, .06f), new(.80f, -.26f), new(.64f, -.68f), new(.56f, -1.16f), new(.44f, -.76f), new(.07f, -.54f)];

    private static Wings Pattern(int who)
    {
        uint black = Rgb(.09f, .07f, .06f), white = Rgb(.96f, .95f, .90f);
        switch (who)
        {
            case 0:
            {
                uint orange = Rgb(.93f, .46f, .10f), rust = Rgb(.62f, .27f, .08f), tan = Rgb(.80f, .62f, .40f);
                return new(.047f, .74f, BackWing, (front, ring, at, upper) => ring switch
                {
                    0 => upper ? rust : tan,
                    1 => upper ? orange : Tint.Mix(orange, tan, front ? .3f : .7f),
                    2 => front && at == 1 ? white : black,
                    _ => at % 2 == 1 ? Tint.Mix(black, white, .35f) : black
                }, Rgb(.25f, .17f, .10f));
            }
            case 1:
            {
                uint blue = Rgb(.20f, .46f, .92f), deep = Rgb(.10f, .22f, .60f), grey = Rgb(.66f, .60f, .52f);
                return new(.041f, .84f, BackWing, (_, ring, _, upper) => ring switch
                {
                    0 => upper ? deep : grey,
                    1 => upper ? blue : Tint.Scale(grey, 1.12f),
                    2 => upper ? black : Rgb(.88f, .52f, .20f),
                    _ => white
                }, Rgb(.22f, .24f, .32f));
            }
            case 2:
            {
                uint yellow = Rgb(.96f, .86f, .42f), blue = Rgb(.26f, .42f, .72f), red = Rgb(.78f, .24f, .12f);
                return new(.052f, .70f, TailedWing, (front, ring, at, upper) => ring switch
                {
                    0 => front ? black : Tint.Mix(yellow, black, .25f),
                    1 => front && at == 0 ? Tint.Mix(yellow, black, .5f) : yellow,
                    2 => !front && at == 4 ? red : !front ? Tint.Mix(blue, black, .3f) : black,
                    _ => at % 2 == 1 ? Tint.Mix(yellow, black, .2f) : black
                }, black);
            }
            default:
            {
                uint cream = Rgb(.97f, .97f, .90f), green = Rgb(.80f, .82f, .56f);
                return new(.043f, .78f, BackWing, (front, ring, at, upper) => ring switch
                {
                    0 => Tint.Mix(cream, black, .30f),
                    1 => front && at == 3 ? black : upper ? cream : Tint.Mix(cream, green, front ? .3f : .9f),
                    2 => front && at is 1 or 2 ? upper ? black : green : upper ? cream : Tint.Mix(cream, green, front ? .3f : .9f),
                    _ => front && at is 0 or 1 ? upper ? black : green : upper ? cream : green
                }, Rgb(.30f, .30f, .28f));
            }
        }
    }

    private static KitMesh Butterfly(int who, int lod, Motion motion, float phase)
    {
        Wings f = Pattern(who);
        float a = MathF.Tau * phase, half = f.Span;
        bool flies = motion == Motion.Fly;
        // Up at 0. The wings nearly touch over the back; at rest they open slowly and close again.
        float lift = flies ? 28 + 52 * MathF.Cos(a) : Keyed([82, 80, 58, 26, 12, 14, 34, 66], phase), lag = flies ? 20 * MathF.Cos(a - 1.1f) - 6 : 0, sweep = flies ? 9 * MathF.Sin(a) : 0;
        var m = new BirdMesh("Butterfly") { Grain = 6, Skin = KitMaterial.Skin };
        float pitch = Rad(flies ? 16 + 7 * MathF.Sin(a) : 8);
        Vector3 at = flies ? new Vector3(0, -.24f * half * MathF.Cos(a - .5f), 0) : new Vector3(0, .115f * half, 0);
        m.Frame = Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateTranslation(at);

        m.BothSides(() =>
        {
            Wing(FrontWing, true);
            Wing(f.Back, false);
        });

        void Wing(Vector2[] rim, bool front)
        {
            Vector2 root = front ? new(.02f, .10f) : new(.02f, .02f);
            float below = front ? 0 : .012f;
            Vector3 Bent(Vector2 v)
            {
                float turn = Rad(front ? sweep : -sweep * .4f);
                v = new Vector2(v.X * MathF.Cos(turn) - v.Y * MathF.Sin(turn), v.Y * MathF.Cos(turn) + v.X * MathF.Sin(turn));
                float e = Rad(lift + lag * v.X - (front ? 0 : 3));
                return new Vector3(MathF.Cos(e) * v.X + .02f, MathF.Sin(e) * v.X + .05f - below, v.Y) * half;
            }
            int n = rim.Length;
            // The faces are a hair apart, less so in front and behind, and meet at the rim.
            for (int face = 0; face < 2; face++)
            {
                bool upper = face == 0;
                if (lod > 0)
                {
                    int[] of = lod == 1 ? [0, 1, 3, n - 1] : [1, 3];
                    var q = new Vector3[2 * of.Length];
                    for (int c = 0; c < of.Length; c++)
                    {
                        int k = upper ? of[c] : of[of.Length - 1 - c];
                        q[c] = Far(k, upper);
                        q[of.Length + c] = Far(-1, upper);
                    }
                    m.Patch(2, of.Length, q, (r, c) => new Vector2(r * .02f, c * .01f) * m.Grain, (r, c) => f.Ink(front, 1, r == 1 ? 1 : upper ? of[c] : of[of.Length - 1 - c], upper), pointEnd: true);
                    continue;
                }
                var p = new Vector3[4 * n];
                for (int r = 0; r < 4; r++)
                for (int c = 0; c < n; c++)
                {
                    int k = upper ? c : n - 1 - c;
                    Vector2 v = Vector2.Lerp(root, rim[k], r switch { 0 => 1, 1 or 2 => f.Field, _ => 0 });
                    // The field ends before the tail of a wing.
                    if (r is 1 or 2 && rim[k].Y < -1) v = Vector2.Lerp(root, (rim[k - 1] + rim[k + 1]) / 2 - new Vector2(0, .04f), f.Field);
                    p[r * n + c] = Bent(v) + (r is 1 or 2 ? Side(upper, v.X) * (c > 0 && c < n - 1 ? 1 : .3f) : default);
                }
                m.Patch(4, n, p, (r, c) => new Vector2((3 - r) * .012f, c * .010f) * m.Grain, (r, c) => f.Ink(front, 3 - r, r == 3 ? 0 : upper ? c : n - 1 - c, upper), pointEnd: true, rowSeam: r => r == 1, otherCut: !upper);
            }

            Vector3 Far(int k, bool upper) => k < 0 ? Bent(root) + Side(upper, root.X) : Bent(rim[k]) + Side(upper, rim[k].X);

            Vector3 Side(bool upper, float x)
            {
                float e = Rad(lift + lag * x);
                return new Vector3(-MathF.Sin(e), MathF.Cos(e), 0) * (upper ? .00016f : -.00016f);
            }
        }

        // Abdomen, chest and head in one, and the feelers with a knob at the end.
        uint body = f.Body;
        float droop = flies ? -.04f * MathF.Sin(a) : -.02f;
        if (lod == 2) return m.Mesh;
        Vector3[] line = [new(0, droop - .03f, -.62f), new(0, droop * .6f, -.40f), new(0, .02f, -.04f), new(0, .03f, .14f), new(0, .03f, .27f), new(0, .02f, .36f)];
        m.Skin = KitMaterial.Fur;
        if (lod == 1) m.Rod([.. line.Where((_, i) => i is 0 or 2 or 5).Select(v => v * half)], [0, .07f * half, 0], 3, _ => body, true, true);
        else
        {
            m.Rod([.. line.Select(v => v * half)], [0, .050f * half, .046f * half, .085f * half, .060f * half, 0], 4, i => i == 1 ? Tint.Scale(body, .8f) : body, true, true);
            for (int sign = -1; sign <= 1; sign += 2)
                m.Rod([new Vector3(sign * .02f, .06f, .30f) * half, new Vector3(sign * .19f, .19f, .70f) * half, new Vector3(sign * .20f, .20f, .74f) * half], [.004f * half, .012f * half, 0], 3, _ => Black, sharpEnd: true);
        }
        return m.Mesh;
    }
}
