using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>How birds move.</summary>
internal static partial class Birds
{
    /// <summary>Share of a step that a walking foot is down: five eighths, so that it lands and leaves on a pose.</summary>
    private const float Down = .625f;

    /// <summary>
    /// A stance on the ground: the tops of the legs stay over the feet however the body tips about them.
    /// </summary>
    private static Stance OnFoot(Form f, float pitch, float lower = 0)
    {
        LegForm l = f.Leg;
        Vector3 standing = Limbs.Pitch(Hip(f), Rad(f.Carriage)), hip = Limbs.Pitch(Hip(f), Rad(pitch));
        float ahead = .02f * f.Body * MathF.Cos(Rad(f.Carriage)) - standing.Z + l.Ahead, reach = l.Straight * (l.Tibia + l.Tarsus);
        float high = MathF.Sqrt(MathF.Max(.05f * reach * reach, reach * reach - ahead * ahead)) + Sole(l) - lower;
        Vector3 top = new(0, high, standing.Z);
        return new Stance
        {
            At = top - new Vector3(0, hip.Y, hip.Z), Pitch = pitch, Neck = f.Stand, Head = f.HeadLevel, Tail = f.Tail.Slope,
            Left = new Footing { At = new(l.Spread, Sole(l), standing.Z + ahead) }, Right = new Footing { At = new(-l.Spread, Sole(l), standing.Z + ahead) }
        };
    }

    private static float[] Blend(float[] a, float[] b, float t) => [Mix(a[0], b[0], t), Mix(a[1], b[1], t), Mix(a[2], b[2], t), Mix(a[3], b[3], t)];

    private static Stance Posed(Species s, Form f, int who, Motion motion, float phase, float stride)
    {
        Stance p = f.Flippers ? PenguinPose(f, who, motion, phase, stride) : Moving(s, f, who, motion, phase, stride);
        if (motion is Motion.Fly or Motion.Glide or Motion.Swim || f.Tail.Length <= 0) return p;
        // A tail that would go into the ground is carried higher.
        float root = p.At.Y + Limbs.Pitch(TailRoot(f), Rad(p.Pitch)).Y, most = MathF.Asin(Math.Clamp((root - .02f * f.Body) / (f.Tail.Length * (1 - MathF.Min(0, f.Tail.Wedge)) + .06f * f.Body), -.2f, 1)) * 180 / MathF.PI;
        p.Tail = MathF.Max(p.Tail, p.Pitch - most);
        return p;
    }

    private static Stance Moving(Species s, Form f, int who, Motion motion, float phase, float stride) => motion switch
    {
        Motion.Lie => Showing(f, phase),
        Motion.Feed => Feeding(s, f, phase),
        Motion.Walk or Motion.Run => Walking(f, motion == Motion.Run, phase, stride),
        Motion.Fly => Flying(f, phase),
        Motion.Glide => Gliding(f, phase),
        Motion.Swim => Afloat(f, phase, stride),
        _ => Standing(f, who, phase)
    };

    /// <summary>Looks one way, then the other. Birds hold their heads still and turn them quickly.</summary>
    private static Stance Standing(Form f, int who, float phase)
    {
        Stance p = OnFoot(f, f.Carriage);
        float breath = MathF.Sin(MathF.Tau * phase);
        p.Turn = Keyed([0, 32, 34, 34, 4, -26, -28, -26], phase + who * .25f);
        p.Head += Keyed([0, 3, 0, 4, 0, -3, 2, 0], phase);
        p.Neck = [p.Neck[0], p.Neck[1] + breath * .8f, p.Neck[2], p.Neck[3]];
        p.At.Y += .004f * f.Deep * breath;
        p.Tail += Keyed([0, 0, 3, 0, 0, 0, 0, 0], phase);
        if (f.OneLegged)
        {
            // Drawn up into the feathers of the belly.
            Vector3 hip = p.At + Limbs.Pitch(Hip(f), Rad(p.Pitch));
            p.Right = new Footing { At = new(-f.Leg.Spread * .8f, hip.Y - f.Leg.Tibia * .62f, hip.Z + f.Leg.Tarsus * .46f), Toes = -80 };
            p.Left.At.X *= .35f;
        }
        return p;
    }

    /// <summary>A peacock with his train up, turning slowly to and fro.</summary>
    private static Stance Showing(Form f, float phase)
    {
        Stance p = OnFoot(f, f.Carriage + 12);
        p.Special = f.Showy ? 10 + phase : 0;
        p.Neck = [f.Stand[0] + 14, 104 + 2 * MathF.Sin(MathF.Tau * phase), 100, 74];
        p.Turn = Keyed([0, 14, 24, 14, 0, -14, -24, -14], phase);
        p.Tail += f.Showy ? 62 : 0;
        p.Fan = f.Showy ? .7f : 0;
        return p;
    }

    /// <summary>Head down. How far everything has to bend for the bill to reach the ground is found by trying.</summary>
    private static Stance Feeding(Species s, Form f, float phase)
    {
        Stance At(float k, float crouch)
        {
            Stance p = OnFoot(f, f.Carriage + f.Bow * k, crouch);
            p.Neck = Blend(f.Stand, f.Reach, k);
            p.Head = Mix(f.HeadLevel, f.HeadReach, k);
            p.Tail = MathF.Min(f.Tail.Slope - f.Bow * k * .3f, p.Pitch + 18);
            return p;
        }
        float floor = f.Beak.Depth * .1f, bent = .1f, gap = 100;
        for (float k = .1f; k < 1.5f && gap > 0; k += .02f)
        {
            float left = Lowest(new Figure(f, At(k, 0))) - floor;
            if (left < gap) (bent, gap) = (k, left);
        }
        // What the neck is too short for is made up by bending the legs.
        float peck = Keyed(f.Pecks, phase);
        Stance now = At(bent * peck, MathF.Min(MathF.Max(0, gap), .42f * (f.Leg.Tibia + f.Leg.Tarsus)) * Smooth(.3f, 1, peck));
        now.Turn = Keyed([0, 4, 8, 4, -6, -10, -4, 0], phase) * (s == Species.Flamingo ? 3.4f : 1);
        return now;

        static float Lowest(Figure g) => MathF.Min(BillLine(g, 1, true).At.Y, MathF.Min(BillLine(g, .5f, false).At.Y - g.F.Beak.Depth * .4f, g.Middle(2.6f).Y - g.F.HeadDeep * .55f));
    }

    private static Stance Walking(Form f, bool run, float phase, float stride)
    {
        LegForm l = f.Leg;
        float down = run ? .375f : f.Hops ? .5f : Down;
        // Long steps bring it lower.
        float reach = l.Tibia + l.Tarsus, half = stride * down / 2, lower = MathF.Max(0, l.Straight * reach - MathF.Sqrt(MathF.Max(.2f * reach * reach, reach * reach * .985f - half * half)));
        Stance p = OnFoot(f, f.Carriage + (run ? -3 : 0), MathF.Min(lower, reach * .28f));
        float ground = p.Left.At.Z - .07f * stride;
        Footing Foot(float at, float x)
        {
            var (ahead, swing, stance) = Limbs.Step(at, stride, down);
            // The toes hang while it swings and are flat again when it lands; their tips stay clear of the ground.
            float lift = MathF.Sin(MathF.PI * swing), hang = swing > 0 ? MathF.Min(62, MathF.Asin(MathF.Min(1, .60f * l.Tarsus / l.Toe)) * 180 / MathF.PI) * MathF.Sin(MathF.PI * MathF.Pow(swing, .62f)) : 0;
            float high = MathF.Max(Sole(l) + lift * (run ? .42f : .30f) * MathF.Min(l.Tarsus, stride * .5f), hang > 0 ? l.Toe * MathF.Sin(Rad(hang)) + Sole(l) * MathF.Cos(Rad(hang)) : 0);
            return new Footing { At = new(x * (f.Hops ? 1 : Mix(.75f, 1, lift)), high, ground + ahead), Toes = -hang };
        }
        if (f.Hops)
        {
            p.Left = Foot(phase, l.Spread);
            p.Right = Foot(phase, -l.Spread);
            float up = MathF.Max(0, MathF.Sin(MathF.Tau * (phase - .5f)));
            p.At.Y += up * .30f * reach - .10f * reach * MathF.Max(0, MathF.Sin(MathF.Tau * phase));
            p.Left.At.Y += up * .12f * reach;
            p.Right.At.Y += up * .12f * reach;
            p.Pitch += 7 * MathF.Cos(MathF.Tau * (phase - .5f));
            return p;
        }
        p.Left = Foot(phase, l.Spread);
        p.Right = Foot(phase + .5f, -l.Spread);
        float beat = MathF.Tau * 2 * phase, side = MathF.Sin(MathF.Tau * (phase + .06f));
        // Highest over the leg that stands, and leaning to it.
        p.At.Y -= .022f * reach * MathF.Cos(beat - .9f) * (run ? 2 : 1);
        p.Sway = side * l.Spread * (l.Tarsus < f.Deep ? .42f : .22f);
        p.Roll = -side * (l.Tarsus < f.Deep * .6f ? 5.5f : 1.6f);
        p.Tail += 2 * MathF.Sin(beat);
        if (f.Nod > 0)
        {
            // Twice in a cycle the head stays where it is while the body walks on, and is then thrown ahead.
            float t = phase * 2 % 1, on = t < .62f ? .5f - t / .62f : -.5f + Smooth(.62f, 1, t), k = on * f.Nod / MathF.Max(.02f, f.Neck);
            p.Neck = [p.Neck[0] - 20 * k, p.Neck[1] - 48 * k, p.Neck[2] - 40 * k, p.Neck[3] - 14 * k];
        }
        else p.Neck = [p.Neck[0], p.Neck[1] + 2.5f * MathF.Sin(beat), p.Neck[2] + 2.5f * MathF.Sin(beat), p.Neck[3]];
        return p;
    }

    private static Stance InAir(Form f, float pitch)
    {
        LegForm l = f.Leg;
        var p = new Stance { Pitch = pitch, Neck = f.Flight, Head = f.HeadFlight, Tail = f.Tail.Flight, Fan = 1, Spread = true };
        Vector3 hip = Limbs.Pitch(Hip(f), Rad(pitch));
        p.Tucked = !l.Trail;
        Vector3 at = l.Trail ? hip + Slope(Rad(180 + pitch + 3)) * ((l.Tibia + l.Tarsus) * .992f)
            : Limbs.Pitch(new Vector3(0, -.24f * f.Deep, MathF.Max(-.50f * f.Body, l.Along * f.Body - l.Tibia * .5f - l.Tarsus)), Rad(pitch));
        p.Left = new Footing { At = at with { X = l.Spread * .7f }, Toes = -168 };
        p.Right = new Footing { At = at with { X = -l.Spread * .7f }, Toes = -168 };
        return p;
    }

    /// <summary>
    /// A wing beat. Up at 0, down at a half. On the way down the wing is spread, its front edge pressed down and the
    /// ends of its feathers bent up; on the way up it is half closed, and the hand hangs behind the arm.
    /// </summary>
    private static Stance Flying(Form f, float phase)
    {
        WingForm w = f.Wing;
        Stance p = InAir(f, f.Aloft);
        float shut = 0, at = phase;
        if (w.Bounds)
        {
            // One beat in five eighths of the time, and then a dart with closed wings.
            at = MathF.Min(1, phase / .625f);
            shut = phase > .625f ? MathF.Min(1, MathF.Sin(MathF.PI * (phase - .625f) / .375f) * 1.4f) : 0;
        }
        float a = MathF.Tau * at, press = MathF.Sin(a), up = MathF.Pow(MathF.Max(0, -MathF.Sin(a)), 1.2f);
        p.Arm = w.Rise + 4 + w.Beat * .84f * MathF.Cos(a);
        p.Hand = w.Rise + w.Beat * 1.18f * MathF.Cos(a - .55f) - 26 * up * w.Close;
        p.Fold = MathF.Max(w.Close * up, w.Glide * .5f);
        p.Twist = -.24f * MathF.Max(0, press) + .20f * MathF.Max(0, -press);
        p.Bend = .13f * MathF.Max(0, press) - .05f * MathF.Max(0, -press);
        p.Stroke = -9 * MathF.Cos(a);
        if (shut > 0)
        {
            p.Fold = Mix(p.Fold, .96f, shut);
            p.Arm = Mix(p.Arm, -18, shut);
            p.Hand = Mix(p.Hand, -30, shut);
            p.Bend *= 1 - shut;
        }
        p.Fan = .30f + .22f * MathF.Max(0, press);
        // The body rises on the stroke down and falls on the way up, a little late.
        float heave = (w.Bounds ? .16f * f.Deep : MathF.Min(.034f * w.Span, .42f * f.Deep)) * w.Beat / 42;
        p.At.Y = -heave * MathF.Cos(a - .5f);
        p.Pitch += 1.6f * press;
        p.Tail += 3 * MathF.Cos(a - .8f);
        // A stretched neck takes it up, so that the eyes go straight on. One that is laid in a fold stays as it is.
        float laid = Math.Clamp((f.Flight.Max() - f.Flight.Min()) / 90, 0, 1), take = f.Neck > 0 ? (1 - laid) * MathF.Min(9, heave / MathF.Max(f.Neck, .05f) * 34) * MathF.Cos(a - .5f) : 0;
        p.Neck = [p.Neck[0] + take * .7f, p.Neck[1] + take, p.Neck[2] + take, p.Neck[3] + take * .4f];
        p.Left.At.Y += p.At.Y;
        p.Right.At.Y += p.At.Y;
        return p;
    }

    /// <summary>On still wings: rocking a little, the ends of the feathers trembling.</summary>
    private static Stance Gliding(Form f, float phase)
    {
        WingForm w = f.Wing;
        Stance p = InAir(f, f.Aloft);
        float slow = MathF.Sin(MathF.Tau * phase), quick = MathF.Sin(MathF.Tau * phase * 2 + 1);
        p.Arm = w.Rise * 1.5f + 1.2f * slow;
        p.Hand = w.Rise * .6f + w.Droop + 2.2f * slow + .8f * quick;
        p.Fold = w.Glide;
        p.Bend = .045f + .012f * quick;
        p.Fan = .8f + .12f * slow;
        p.Roll = 2.2f * MathF.Sin(MathF.Tau * phase + 1);
        p.Head += 2 * quick;
        p.Turn = Keyed([0, 0, 12, 14, 8, -4, -12, -6], phase);
        p.Tail += 1.5f * quick;
        return p;
    }

    /// <summary>Afloat, the waterline at y = 0, paddling with one foot after the other.</summary>
    private static Stance Afloat(Form f, float phase, float stride)
    {
        LegForm l = f.Leg;
        float bob = MathF.Sin(MathF.Tau * phase * 2);
        var p = new Stance
        {
            Pitch = f.Afloat + .8f * bob, Neck = f.Swims.Length > 0 ? f.Swims : f.Stand, Head = f.HeadLevel, Tail = f.Tail.Slope + 4,
            At = new Vector3(0, f.Deep * (.5f - f.Draught) + .006f * f.Deep * bob, 0), Turn = Keyed([0, 0, 10, 12, 4, -8, -8, -2], phase)
        };
        p.Neck = [p.Neck[0], p.Neck[1] - 2.5f * bob, p.Neck[2] - 2.5f * bob, p.Neck[3]];
        Vector3 hip = p.At + Limbs.Pitch(Hip(f), Rad(p.Pitch));
        Footing Paddle(float at, float x)
        {
            at -= MathF.Floor(at);
            // Pushed back with the web open, drawn forward with it closed.
            float swing = MathF.Cos(MathF.Tau * at), drawn = MathF.Max(0, -MathF.Sin(MathF.Tau * at)), leg = (l.Tibia + l.Tarsus) * .84f;
            Vector3 way = Slope(Rad(-100 + 34 * swing));
            return new Footing { At = hip with { X = x } + way * leg, Toes = -18 - 46 * drawn };
        }
        p.Left = Paddle(phase, l.Spread);
        p.Right = Paddle(phase + .5f, -l.Spread);
        return p;
    }
}
