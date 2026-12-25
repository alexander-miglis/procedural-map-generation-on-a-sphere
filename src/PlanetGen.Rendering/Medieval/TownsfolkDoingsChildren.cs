using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// What children do. As everywhere else measures are those of somebody 1.7 m tall; what has a size of its own, such as a
/// bench or the place where two hands meet, is given in metres of the world and made larger by as much as the child is small.
/// </summary>
internal static partial class Doings
{
    private static void Childish(Pose o, Dress k, Doing doing, int i, float p)
    {
        float world = 1.7f / k.Height, stride = Dress.Stride(k.Role, k.Woman, doing, k.Years);
        switch (doing)
        {
            case Doing.Ring: InARing(o, k, p, stride, world); break;
            case Doing.Hoop: Bowl(o, k, p, stride); break;
            case Doing.Gallop: Ride(o, k, p, stride); break;
            case Doing.Crouch: Crouch(o, p); break;
            case Doing.Fence: Fight(o, k, i); break;
            case Doing.Boast: Cheer(o, k, p); break;
            case Doing.Kick: Kick(o, i); break;
            case Doing.Doll: Cradle(o, k, p); break;
            case Doing.Learn: Learn(o, k, p, 0.30f * world); break;
            case Doing.Sing: Sing(o, k, p); break;
            case Doing.Recite: Recite(o, k, p); break;
            case Doing.Herd:
                Stand(o, k, p, false);
                // Tapping their own leg with it.
                Pose.Arm arm = o.Reach(1, 0.25f, -0.02f, 0.08f, V(0.4f, 0, -1));
                arm.Axis = V(-0.15f, -0.65f + 0.12f * MathF.Max(0, Sin(3 * p)), 0.7f);
                break;
            case Doing.Fetch: Walk(o, k, p, stride, 0); break;
            case Doing.Gather: Walk(o, k, p, stride, 0); Armful(o); break;
            case Doing.Drive:
                Walk(o, k, p, stride, 0);
                o.Reach(1, 0.24f, 0.16f + 0.03f * Sin(p), 0.24f, V(0.5f, -0.5f, -1)).Axis = V(-0.05f, 0.55f + 0.15f * Sin(p), 0.8f);
                break;
            default: Stand(o, k, p, false); break;
        }
    }

    /// <summary>Hand in hand, facing the middle and skipping to their own left, which is +X.</summary>
    private static void InARing(Pose o, Dress k, float p, float stride, float world)
    {
        Walk(o, k, p, stride, 0);
        const float Around = 1.25f;
        // The steps go straight to the side; the hips turn after them, and the chest stays with the hands.
        Matrix4x4 aside = Matrix4x4.CreateRotationY(MathF.PI / 2), toes = Matrix4x4.CreateRotationY(MathF.PI / 2 - 0.35f);
        for (int i = 0; i < 2; i++)
        {
            Pose.Leg leg = o.Legs[i];
            leg.Ankle = Vector3.TransformNormal(leg.Ankle, aside);
            leg.Toe = Vector3.TransformNormal(leg.Toe, toes);
            leg.Up = Vector3.TransformNormal(leg.Up, toes);
            leg.Bend = Vector3.TransformNormal(leg.Bend, toes);
            // They skip rather than walk.
            leg.Ankle.Y += 0.03f * MathF.Max(0, Cos(2 * p));
        }
        float hop = 0.022f * Cos(2 * p);
        o.Hip = V(0, o.Hip.Y - 0.012f + hop, o.Hip.X);
        o.Turn = V(0.02f, Around + 0.08f * Cos(p), 0.03f * Sin(p));
        o.Back = V(0.02f, -Around * 0.86f - 0.10f * Cos(p), 0);
        // Leaning out a little, as the round pulls them.
        o.Head = V(-0.10f, 0.10f + 0.10f * Sin(p), 0.05f * Sin(p));
        o.Wind = V(-0.08f, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            // Core's Game puts them so far apart that hands meet 0.42 m to either side.
            Pose.Arm arm = o.ReachTo(i, V(s * 0.375f, 0.80f, 0.09f) * world + V(0, hop * 0.5f, 0), V(0.3f, -1, -0.3f));
            arm.Fingers = V(s, -0.10f, 0.12f);
        }
    }

    /// <summary>After a hoop as high as their hips, with a stick to keep it going.</summary>
    private static void Bowl(Pose o, Dress k, float p, float stride)
    {
        Run(o, k, p, stride);
        // The eyes are on the hoop.
        o.Head.X = 0.02f;
        float tap = MathF.Max(0, Sin(p + 0.1f)), sway = 0.03f * Sin(p);
        Pose.Arm stick = o.ReachTo(1, V(-0.20f, 0.94f + 0.03f * tap, 0.46f + 0.03f * tap), V(0.7f, -0.5f, -0.8f));
        stick.Axis = V(0.12f, 0.16f - 0.42f * tap, 1);
        Pose.Arm hoop = o.Arms[0];
        hoop.Put = V(-0.12f + sway * 0.5f, 0, 1.12f);
        hoop.Axis = V(0.05f + 0.5f * sway, 1, 0);
        hoop.Face = V(0.4f * sway, 0, 1);
    }

    /// <summary>A stick between the legs, and both hands at its neck.</summary>
    private static void Ride(Pose o, Dress k, float p, float stride)
    {
        Run(o, k, p, stride);
        float hop = 0.03f * Cos(2 * (p - 0.19f)), rear = 0.05f * Sin(2 * p);
        o.Hip.Y += hop * 0.5f;
        o.Back.X = 0.04f - rear;
        o.Back.Y *= 0.35f;
        o.Head = V(-0.06f, -0.4f * o.Back.Y, 0);
        Pose.Arm right = o.ReachTo(1, V(-0.035f, 0.92f + hop, 0.40f), V(1, -0.5f, -0.6f));
        right.Axis = V(0.02f, 0.62f + rear, 0.80f);
        right.Face = V(0, -0.75f, 0.62f);
        o.ReachTo(0, V(0.03f, 1.02f + hop, 0.50f), V(1, -0.5f, -0.6f)).Fingers = V(-0.8f, 0.1f, 0.5f);
    }

    /// <summary>Over the bones on the ground: one is thrown up, and the others are swept in before it is down.</summary>
    private static void Crouch(Pose o, float p)
    {
        float w = Sin(p);
        o.Hip = V(0.01f * w, 0.32f, -0.13f);
        o.Turn = V(0.34f, 0.04f * w, 0);
        o.Back = V(0.40f + 0.02f * w, 0.04f * w, 0);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        // In the first half it is in the air.
        float up = p < 0.42f ? 4 * (p / 0.42f) * (1 - p / 0.42f) : 0, down = MathF.Max(0, Sin(p));
        o.Head = V(0.02f - 0.22f * up, 0.05f * w, 0);
        o.Plant(0, 0.14f, 0.08f, 0.35f, -0.40f);
        o.Plant(1, 0.14f, -0.02f, 0.35f, -0.50f);
        o.Legs[0].Bend = V(0.55f, 0.25f, 1);
        o.Legs[1].Bend = V(-0.55f, 0.25f, 1);
        // The left arm rests across the knees.
        Pose.Arm left = o.ReachTo(0, V(0.08f, 0.47f, 0.34f), V(1, 0.1f, -0.4f)), right;
        left.Fingers = V(-0.8f, -0.4f, 0.4f);
        var caught = V(-0.12f, 0.42f, 0.50f);
        right = o.ReachTo(1, Vector3.Lerp(caught, V(-0.02f, 0.12f, 0.60f), down * down * (3 - 2 * down)), V(1, 0.2f, -0.5f));
        right.Fingers = V(0.2f, -0.4f * down, 0.9f);
        right.Open = true;
        left.Put = V(0, 0, 0.66f);
        right.Put = p < 0.42f ? caught + V(0, 0.02f + 0.50f * up, 0.05f) : right.Hand + V(0, 0.015f, 0.05f);
    }

    /// <summary>At a ball on the ground before the right foot, which it leaves at pose 0.</summary>
    private static void Kick(Pose o, int i)
    {
        float swing = At(i, 0.30f, 0.62f, 0.30f, 0.03f, 0.00f, -0.02f, -0.28f, -0.46f), lift = At(i, 0.05f, 0.34f, 0.14f, 0, 0, 0.01f, 0.12f, 0.24f),
            tilt = At(i, -0.10f, 0.45f, 0.10f, 0, 0, -0.15f, -0.60f, -0.95f), turn = At(i, -0.10f, 0.28f, 0.20f, 0.03f, 0, -0.08f, -0.28f, -0.34f);
        o.Hip = V(0.03f, At(i, 0.850f, 0.860f, 0.868f, 0.880f, 0.882f, 0.868f, 0.850f, 0.840f), At(i, 0.05f, 0.06f, 0.05f, 0, 0, 0.01f, 0.02f, 0.02f));
        o.Turn = V(0.04f, turn * 0.6f, 0);
        o.Back = V(At(i, 0.12f, -0.06f, 0.00f, 0.02f, 0.04f, 0.10f, 0.20f, 0.24f), -turn * 1.4f, 0);
        o.Head = V(At(i, 0.18f, 0.02f, -0.04f, 0, 0.05f, 0.12f, 0.16f, 0.18f), turn * 0.8f, 0);
        o.Plant(0, 0.09f, 0.06f, 0.18f);
        o.Plant(1, At(i, 0.05f, 0.03f, 0.07f, 0.12f, 0.13f, 0.12f, 0.09f, 0.08f), swing, 0.12f, tilt, lift);
        for (int a = 0; a < 2; a++)
        {
            float s = a == 0 ? 1 : -1;
            // The arms go the other way, and out, to stay on one foot.
            o.Reach(a, 0.30f + 0.10f * MathF.Abs(turn), 0.06f + 0.10f * MathF.Abs(turn), 0.06f + s * turn * 0.6f, V(0.6f, -0.2f, -1));
        }
    }

    /// <summary>A doll in the arms, rocked.</summary>
    private static void Cradle(Pose o, Dress k, float p)
    {
        float w = Sin(p);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        if (k.Woman) OnHeels(o);
        else CrossLegged(o, p);
        float seat = o.Hip.Y;
        o.Back = V(0.12f + 0.01f * Sin(2 * p), 0.10f * w, 0.05f * w);
        o.Head = V(0.34f + 0.05f * Sin(p + 0.2f), 0.16f, 0.10f + 0.05f * w);
        Pose.Arm left = o.Reach(0, 0.10f, 0.205f, 0.235f, V(1, -0.8f, -0.4f));
        left.Fingers = V(-0.85f, 0.15f, 0.35f);
        left.Axis = V(0.93f, 0.30f, 0.05f);
        left.Face = V(-0.15f, 0.55f, -0.75f);
        left.AxisInChest = true;
        left.Put = null;
        // The other hand pats it.
        o.Reach(1, 0.04f, 0.195f + 0.02f * MathF.Max(0, Sin(3 * p)), 0.29f, V(1, -0.8f, -0.4f)).Fingers = V(0.8f, 0.25f, -0.2f);
        o.Seat = 0;
        o.Hip.Y = seat;
    }

    /// <summary>On a form, over a board with the letters on it; now and then a look at whoever teaches them.</summary>
    private static void Learn(Pose o, Dress k, float p, float seat)
    {
        float w = Sin(p), up = MathF.Max(0, MathF.Min(1, 3 * Sin(p + k.Look * 0.17f) - 1.2f)), swing = 0.05f * Sin(3 * p) * (1 - up);
        o.Seat = seat;
        o.SeatFront = 0.16f;
        o.Hip = V(0, seat + 0.085f, 0);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            bool forward = (k.Look % 2 == 0) == (i == 0);
            o.Plant(i, 0.10f, (forward ? 0.46f : 0.34f) + swing * s, 0.18f, forward ? 0 : -0.15f);
            o.Legs[i].Bend = V(s * 0.14f, 1, 0.5f);
        }
        o.Back = V(0.26f - 0.12f * up + 0.012f * Sin(2 * p), 0.04f * w, 0.02f * w);
        o.Head = V(0.36f - 0.52f * up, 0.10f * up * w, 0.05f * w);
        var board = V(-0.09f, seat + 0.27f, 0.32f);
        Pose.Arm right = o.ReachTo(1, board, V(1, -0.5f, -0.4f));
        right.Axis = V(0.10f, 0.80f, 0.55f);
        right.Face = V(0, 0.55f, -0.80f);
        // A finger goes along the line.
        o.ReachTo(0, board + V(0.13f - 0.06f * (p * 4 - MathF.Floor(p * 4)) * (1 - up), 0.10f, 0.02f), V(1, -0.5f, -0.4f)).Fingers = V(-0.75f, 0.35f, 0.5f);
    }

    /// <summary>In a choir, with folded hands and the chin up.</summary>
    private static void Sing(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        float swell = Sin(p);
        o.Back = V(-0.03f - 0.02f * swell, 0, 0.02f * Sin(p + 0.2f));
        o.Head = V(-0.12f - 0.05f * swell, 0.05f * Sin(p + 0.3f), 0.03f * Sin(2 * p));
        o.Breath = 0.5f + 0.5f * swell;
        for (int i = 0; i < 2; i++)
        {
            o.Plant(i, 0.085f, 0, 0.2f);
            Pose.Arm arm = o.Reach(i, 0.021f, 0.24f + 0.01f * swell, 0.225f, V(0.8f, -0.9f, -0.4f));
            arm.Fingers = V(0, 0.85f, 0.5f);
            arm.Open = true;
        }
    }

    /// <summary>Before the class, hands behind them, rocking on their feet.</summary>
    private static void Recite(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        o.Hip.X = 0.018f * Sin(p);
        o.Back = V(-0.05f, 0.05f * Sin(p), 0.03f * Sin(p));
        o.Head = V(-0.10f + 0.06f * Sin(2 * p), 0.10f * Sin(p), 0);
        o.Reach(0, 0.02f, 0.030f, -0.185f, V(1, -0.1f, -0.1f)).Fingers = V(-0.8f, -0.5f, 0);
        o.Reach(1, 0.02f, 0.050f, -0.165f, V(1, -0.1f, -0.1f)).Fingers = V(0.8f, -0.5f, 0);
    }

    /// <summary>A bundle of sticks across both arms.</summary>
    private static void Armful(Pose o)
    {
        o.Back.X -= 0.09f;
        o.Back.Y *= 0.4f;
        for (int i = 0; i < 2; i++)
            o.Reach(i, 0.17f, 0.115f, 0.29f, V(0.9f, -0.8f, -0.7f)).Fingers = V(i == 0 ? -0.5f : 0.5f, 0.15f, 0.8f);
        Pose.Arm right = o.Arms[1];
        right.Axis = V(1, 0.10f, 0.05f);
        right.Face = V(0, 1, 0);
        right.Put = V(0, o.Hip.Y + 0.215f, 0.295f + o.Hip.Z);
    }
}
