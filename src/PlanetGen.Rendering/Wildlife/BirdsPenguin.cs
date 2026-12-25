using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The penguin: it stands upright, has flippers for wings, and flies under water.</summary>
internal static partial class Birds
{
    private static Form Penguin(int who)
    {
        uint slate = Rgb(.24f, .28f, .34f), black = Rgb(.075f, .075f, .085f), white = Rgb(.98f, .97f, .94f), gold = Rgb(.96f, .66f, .16f), lemon = Rgb(.98f, .90f, .62f), pink = Rgb(.90f, .48f, .30f);
        // The dark back ends at the flippers; on the head the black closes under the chin.
        float Line(float s) => s < 1.25f ? Mix(.50f, .44f, Smooth(0, .9f, s)) : s < 2.0f ? Mix(.44f, .40f, (s - 1.25f) / .75f) : .5f;
        uint Coat(float s, float a)
        {
            if (s > 2.02f) return s < 2.40f && a is > .30f and < .66f ? gold : black;
            if (s > 1.30f && a > Line(s) && a < .66f) return Blend(gold, lemon, Smooth(1.9f, 1.3f, s));
            return a < Line(s) ? s > 1.5f ? black : slate : s > .92f ? Blend(white, lemon, Smooth(.9f, 1.4f, s) * .9f) : white;
        }
        var adult = new Form
        {
            Body = .50f, Deep = .275f, Wide = .275f, Carriage = 82, Aloft = 0, Rise = .02f, Trunk = new([.26f, .40f, .46f, .47f, .46f, .42f, .34f], [.24f, .42f, .52f, .54f, .51f, .45f, .36f], [.42f, .74f, .92f, 1, .97f, .85f, .66f]),
            Neck = .15f, NeckMid = .076f, NeckTop = .054f, Stand = [86, 88, 80, 40], Flight = [4, 2, 0, 0], Reach = [60, 20, -20, -40], HeadReach = -40, Bow = -22, HeadLevel = 8,
            Head = .115f, HeadDeep = .086f, HeadWide = .074f, Crown = [.94f, .96f, .76f], Throat = [.94f, .92f, .76f],
            Beak = new(.092f, .024f, .018f, [1, .82f, .64f, .42f, .14f], [1, .84f, .66f, .42f, .12f], [1, .78f, .58f, .38f, .14f], [0, -4, -12, -22, -30], (t, up) => !up && t is > .08f and < .72f ? pink : black) { Lower = .95f, Follow = .9f, Slope = -2 },
            Eye = new(.0062f, Rgb(.22f, .13f, .08f)) { Along = .60f, Round = .38f, Rim = Rgb(.16f, .155f, .16f) },
            Leg = new() { Tibia = .070f, Tarsus = .038f, Toe = .092f, Thin = .0135f, Thigh = .034f, Feathered = 1.25f, Spread = .058f, Along = -.42f, Below = .10f, Straight = .84f, Ahead = .03f, Web = true, Ink = Rgb(.15f, .14f, .14f), Feathers = white, Claw = .22f, Hind = 0 },
            Wing = new() { Span = .86f, Chord = .085f, Ink = new() { Coverts = slate, UnderCoverts = white, Primaries = slate } }, Flippers = true,
            Tail = new() { Length = .095f, Width = .075f, Shut = 16, Open = 22, Slope = -16, Flight = 0, Feathers = 5, Ink = (_, _, _) => black },
            Coat = Coat, Line = Line, Cuts = [2.02f], Walk = .26f, Swim = 1.7f, Grain = 3.6f, Pecks = [.2f, .7f, 1, 1, .8f, 1, .9f, .4f], Scale = who == 0 ? 1.08f : who == 2 ? 1.11f : 1.15f
        };
        if (who < 3) return adult;
        // A chick in its thick brown down.
        uint down = Rgb(.46f, .37f, .29f), light = Rgb(.58f, .48f, .38f);
        return adult.Young(.80f, (s, a) => s > 2.6f ? Rgb(.26f, .21f, .18f) : Blend(down, light, a * .8f + .2f * Mottle(s, a)), down, Rgb(.13f, .12f, .12f)) with
        {
            Deep = .36f, Wide = .35f, NeckMid = .100f, NeckTop = .064f, Neck = .11f, Flippers = true, Leg = adult.Leg with { Feathers = down }, Wing = adult.Wing with { Span = .80f, Chord = .098f, Ink = new() { Coverts = down, UnderCoverts = light, Primaries = down } }, Grain = 2.6f
        };
    }

    /// <summary>
    /// A stiff left flipper: one blade from the shoulder, bent once at the wrist. Arm is how far it stands off the flank
    /// (0 hangs down along the body, 90 straight out), Stroke swings it forward, Twist turns its edge.
    /// </summary>
    private static void DrawFlipper(BirdMesh m, Figure g, int lod)
    {
        Form f = g.F;
        WingForm w = f.Wing;
        float length = w.Span / 2 - f.Wide * .5f + .06f;
        Vector3 root = new(f.Wide * .38f, f.Deep * .04f, f.Body * .33f);
        float off = Rad(g.P.Arm), swing = Rad(g.P.Stroke), bend = Rad(g.P.Hand);
        // In the body's frame: straight out to the side, turned back along the trunk, and up over it.
        Vector3 Way(float a) => new Vector3(MathF.Sin(a) * MathF.Cos(swing), MathF.Sin(a) * MathF.Sin(swing), -MathF.Cos(a));
        Vector3 at = root;
        int rows = lod == 0 ? 7 : lod == 1 ? 4 : 3, columns = lod == 0 ? 8 : 4;
        var slices = new BirdSlice[rows];
        float[] wide = [.62f, .92f, 1, .94f, .82f, .62f, .30f];
        for (int i = 0; i < rows; i++)
        {
            float t = i / (float)(rows - 1);
            Vector3 way = Way(off + bend * Smooth(.15f, .6f, t));
            // The front edge is the one that is away from the trunk's tail.
            Vector3 flat = Vector3.Normalize(new Vector3(-MathF.Sin(swing), MathF.Cos(swing), 0)), edge = Vector3.Cross(flat, way);
            // Held against the flank it shows its broad side.
            float twist = Rad(g.P.Twist) * (0.4f + .6f * t) + Rad(76) * Smooth(64, 14, g.P.Arm);
            (edge, flat) = (edge * MathF.Cos(twist) + flat * MathF.Sin(twist), flat * MathF.Cos(twist) - edge * MathF.Sin(twist));
            float half = Curve(wide, t) * w.Chord / 2, thick = w.Chord * Mix(.15f, .06f, t);
            slices[i] = new BirdSlice(g.InBody(at), g.BodyWay(edge), g.BodyWay(flat), half, thick, thick);
            at += way * (length / (rows - 1));
        }
        Vector3 tip = g.InBody(at - Way(off + bend) * (length / (rows - 1) * .72f));
        m.Skin = f.Plumage;
        uint above = w.Ink.Coverts, below = w.Ink.Under;
        m.Loft(slices, columns, (_, a) => a <= .5f ? above : below, r => -r * length / rows, w.Chord * 2.2f, g.InBody(root with { X = f.Wide * .2f, Z = root.Z + .02f }), tip);
    }

    private static Stance PenguinPose(Form f, int who, Motion motion, float phase, float stride)
    {
        float a = MathF.Tau * phase;
        Stance p;
        switch (motion)
        {
            case Motion.Swim:
                // It rows with both flippers at once; feet and tail steer behind.
                p = InAir(f, 0);
                p.Spread = false;
                p.Head = -2;
                p.At.Y = -.018f * MathF.Cos(a - .6f);
                p.Pitch = 3 * MathF.Sin(a);
                p.Arm = 68;
                p.Hand = 8;
                p.Stroke = 6 + 40 * MathF.Cos(a);
                p.Twist = -24 * MathF.Sin(a);
                p.Fan = 0;
                return p;
            case Motion.Lie:
            {
                // On its belly on the ice.
                p = InAir(f, 2);
                p.Spread = false;
                p.Tail = 0;
                p.Fan = 0;
                p.At.Y = .51f * f.Deep;
                p.Left.At.Y += p.At.Y;
                p.Right.At.Y += p.At.Y;
                float look = Keyed([0, 0, 1, 1, 1, .4f, 0, 0], phase);
                p.Neck = [6, Mix(14, 40, look), Mix(18, 50, look), Mix(8, 24, look)];
                p.Head = Mix(0, 6, look);
                p.Turn = 26 * MathF.Sin(a) * look;
                p.Arm = 26 + 2 * MathF.Sin(a);
                p.Stroke = 0;
                p.Hand = 6;
                break;
            }
            case Motion.Walk:
            {
                p = Walking(f, false, phase, stride);
                // From one foot to the other, the flippers held out.
                float side = MathF.Sin(a + .4f);
                p.Roll = -9 * side;
                p.Sway = .020f * side;
                p.Arm = 26 + 4 * MathF.Cos(2 * a);
                p.Stroke = -12;
                p.Hand = 8;
                break;
            }
            default:
            {
                p = motion == Motion.Feed ? OnFoot(f, f.Carriage) : Standing(f, who, phase);
                p.Arm = 13 + 3 * MathF.Sin(a);
                p.Hand = 3;
                p.Stroke = -6;
                if (motion != Motion.Feed) break;
                // It bows, lays its head back and preens the breast.
                float down = Keyed(f.Pecks, phase);
                p.Neck = Blend(f.Stand, [84, 66, 6, -58], down);
                p.Head = Mix(f.HeadLevel, -104, down);
                p.Arm += 9 * down;
                break;
            }
        }
        return p;
    }
}
