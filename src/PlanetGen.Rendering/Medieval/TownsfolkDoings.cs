using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// The eight poses of everything people do. What goes round and round is written as waves; what has a beat to
/// it (a blow, a shove, a fall) is written down pose by pose, eight numbers to a line, because it is the
/// uneven timing that makes a blow look like one.
/// </summary>
internal static partial class Doings
{
    private const float Tau = MathF.Tau;

    /// <summary>Length from the lower end to the hand, for what stands on the ground.</summary>
    private static float Grip(Thing t) => t switch { Thing.Stick => 0.86f, Thing.Crutch => 0.95f, Thing.Banner => 1.12f, _ => 1.10f };

    private static bool Stands(Thing t) => t is >= Thing.Staff and <= Thing.Banner;
    private static bool Shouldered(Thing t) => t is >= Thing.Hoe and <= Thing.Broom;

    /// <param name="i">Which pose of the round.</param>
    /// <param name="at">Anywhere between two poses, 0 to 1 for the round, for those doings that are written as waves.</param>
    public static Pose Of(Dress k, Doing doing, int i, float? at = null)
    {
        float p = at ?? i / 8f;
        var o = new Pose { Phase = p };
        switch (doing)
        {
            case Doing.Walk: Walk(o, k, p, Dress.Stride(k.Role, k.Woman, doing, k.Years), 0); break;
            case Doing.March: Walk(o, k, p, Dress.Stride(k.Role, k.Woman, doing, k.Years), 1); break;
            case Doing.Carry: Walk(o, k, p, Dress.Stride(k.Role, k.Woman, doing, k.Years), 0); Load(o, k, p); break;
            case Doing.Run: Run(o, k, p, Dress.Stride(k.Role, k.Woman, doing, k.Years)); break;
            case Doing.Guard: Stand(o, k, p, true); break;
            case Doing.Talk: Talk(o, k, p); break;
            case Doing.Sit: Sit(o, k, p); break;
            case Doing.SitGround: SitGround(o, k, p); break;
            case Doing.Lie: Lie(o, k, p); break;
            case Doing.Kneel: Kneel(o, k, p); break;
            case Doing.Beg: Beg(o, k, p); break;
            case Doing.Hammer: Hammer(o, i); break;
            case Doing.Sweep: Sweep(o, p); break;
            case Doing.Drink: Drink(o, k, i); break;
            case Doing.Cheer: Cheer(o, k, p); break;
            case Doing.Fight: Fight(o, k, i); break;
            case Doing.Shoot: Shoot(o, i); break;
            case Doing.Shove: Shove(o, i); break;
            case Doing.Cower: Cower(o, p, i); break;
            case Doing.Fall: Fall(o, k, i); break;
            case Doing.Dead: Fall(o, k, 7); break;
            case Doing.Scrub: Scrub(o, k, p); break;
            case Doing.Rub: Rub(o, k, p); break;
            case Doing.Wave: WaveTo(o, k, p); break;
            case Doing.Eat: Eat(o, k, p); break;
            case Doing.Point: Point(o, k, p); break;
            case Doing.Dance: Dance(o, k, p); break;
            case >= Doing.Ring: Childish(o, k, doing, i, p); break;
            default: Stand(o, k, p, false); break;
        }
        if (k.Stoop > 0 && doing is not (Doing.Lie or Doing.Fall or Doing.Dead or Doing.Cower or Doing.Kneel))
        {
            // The back is bent, and the head held up again to see where one is going.
            o.Back.X += k.Stoop;
            o.Head.X -= k.Stoop * 0.72f;
            o.Hip.Z -= k.Stoop * 0.10f;
        }
        return o.Solve();
    }

    private static float Sin(float turns) => MathF.Sin(Tau * turns);
    private static float Cos(float turns) => MathF.Cos(Tau * turns);

    // ---- on their feet and going somewhere ----

    private const float WalkDown = 5 / 8f, RunDown = 3 / 8f;

    private static void Walk(Pose o, Dress k, float p, float stride, float drill)
    {
        stride /= k.Height / 1.7f;
        float c = Cos(p), s = Sin(p), twist = MathF.Min(1, stride / 1.35f);
        // Lowest with both feet down, highest over the one that carries.
        o.Hip = new Vector3(0.017f * s, 0.862f - 0.014f * Cos(2 * p) - 0.02f * k.Stoop, 0);
        if (stride > 1.4f) o.Hip.Y -= 0.014f;
        o.Turn = new Vector3(0.01f, -0.10f * c * twist, 0.040f * s);
        o.Back = new Vector3(0.045f - 0.03f * drill, 0.21f * c * twist, -0.055f * s);
        o.Head = new Vector3(-0.02f + 0.015f * Cos(2 * p), -0.10f * c * twist, 0.015f * s);
        o.Breath = 0.5f + 0.5f * Sin(p);
        o.Wind = new Vector3(0, 0, -0.05f - 0.03f * drill);
        for (int i = 0; i < 2; i++)
        {
            float own = p + i * 0.5f;
            (float ahead, float swing, float stance) = Limbs.Step(own, stride, WalkDown);
            float tilt = 0;
            if (swing > 0)
            {
                float e = swing * swing * (3 - 2 * swing);
                tilt = -0.62f + 0.90f * e - 0.35f * MathF.Sin(MathF.PI * swing);
            }
            else
                tilt = stance < 0.2f ? 0.28f * (1 - stance / 0.2f) : stance > 0.55f ? -0.62f * MathF.Pow((stance - 0.55f) / 0.45f, 1.5f) : 0;
            tilt *= MathF.Min(1, stride / 1.25f);
            // The hips are ahead of the middle of the step: the leg behind is the one that pushes.
            o.Plant(i, k.Gown || k.Woman ? 0.065f : 0.082f, ahead - 0.025f * stride, 0.10f, tilt, (0.055f + 0.05f * drill) * MathF.Sin(MathF.PI * swing));
        }
        for (int i = 0; i < 2; i++) SwingArm(o, i, p, (0.40f + 0.16f * drill) * twist, 0.30f - 0.12f * drill, 0.20f);
        Holding(o, k, p, stride, drill > 0 ? Doing.March : Doing.Walk);
    }

    /// <summary>An arm let go, swinging against the leg on its side.</summary>
    private static void SwingArm(Pose o, int i, float p, float swing, float bent, float more)
    {
        float own = p + i * 0.5f, a = 0.04f - swing * Cos(own), b = a + bent + more * MathF.Sin(Tau * (own - 0.25f));
        o.Reach(i, 0.172f + 0.045f, 0.462f - MathF.Cos(a) * Pose.UpperArm - MathF.Cos(b) * Pose.Forearm,
                MathF.Sin(a) * Pose.UpperArm + MathF.Sin(b) * Pose.Forearm, new Vector3(0.35f, -0.2f, -1));
    }

    private static void Run(Pose o, Dress k, float p, float stride)
    {
        stride /= k.Height / 1.7f;
        float c = Cos(p - 0.06f), s = Sin(p);
        // Both feet are off the ground for an eighth of the round after each push.
        o.Hip = new Vector3(0.012f * s, 0.848f - 0.036f * Cos(2 * (p - 0.1875f)), 0);
        o.Turn = new Vector3(0.12f, -0.17f * c, 0.05f * s);
        o.Back = new Vector3(0.13f + k.Belly * 0.5f, 0.34f * c, -0.06f * s);
        o.Head = new Vector3(-0.16f, -0.15f * c, 0);
        o.Wind = k.Gown ? new Vector3(0, 0.02f, -0.13f) : new Vector3(0, 0.05f, -0.24f);
        o.Breath = 0.5f + 0.5f * Cos(2 * p);
        // The foot comes down nearly under them and leaves far behind.
        float shift = -0.085f * stride / 2.4f;
        for (int i = 0; i < 2; i++)
        {
            float own = p + i * 0.5f;
            (float ahead, float swing, float stance) = Limbs.Step(own, stride, RunDown);
            float tilt, lift = 0;
            if (swing > 0)
            {
                float e = swing * swing * (3 - 2 * swing);
                tilt = -0.95f + 1.10f * e - 0.75f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, swing * 1.25f)), 2);
                lift = 0.30f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(swing, 0.72f)), 1.3f);
                if (k.Gown) lift *= 0.7f;
            }
            else tilt = stance < 0.34f ? 0.15f * (1 - stance / 0.34f) : -0.95f * MathF.Pow((stance - 0.34f) / 0.66f, 1.4f);
            o.Plant(i, 0.06f, ahead + shift, 0.05f, tilt, lift);
        }
        for (int i = 0; i < 2; i++)
        {
            float own = p + i * 0.5f, a = -0.16f - 0.62f * Cos(own - 0.03f), b = a + 1.55f - 0.25f * Cos(own);
            o.Reach(i, 0.205f - 0.07f * MathF.Max(0, MathF.Sin(a)), 0.462f - MathF.Cos(a) * Pose.UpperArm - MathF.Cos(b) * Pose.Forearm,
                    MathF.Sin(a) * Pose.UpperArm + MathF.Sin(b) * Pose.Forearm, new Vector3(0.45f, -0.3f, -1));
        }
        Holding(o, k, p, stride, Doing.Run);
    }

    /// <summary>A sack on the right shoulder, or a basket on the head.</summary>
    private static void Load(Pose o, Dress k, float p)
    {
        if (k.HeadBasket)
        {
            o.Back.X = 0;
            o.Head = new Vector3(0, -(o.Back.Y + o.Turn.Y), -(o.Back.Z + o.Turn.Z));
            o.Reach(1, 0.19f, 0.86f, 0.05f, new Vector3(1, -0.3f, 0.15f)).Fingers = Vector3.UnitY;
            o.Arms[1].Open = true;
            return;
        }
        o.Hip.X += 0.02f;
        o.Hip.Y -= 0.012f;
        o.Back = new Vector3(0.17f, o.Back.Y * 0.5f, -0.10f + o.Back.Z * 0.5f);
        o.Head = new Vector3(-0.08f, 0.05f, -0.16f);
        o.Reach(1, 0.20f, 0.565f, 0.22f, new Vector3(0.75f, -0.8f, 0.25f)).Fingers = new Vector3(0.35f, 0.5f, -0.4f);
        o.Reach(0, 0.18f, 0.10f, 0.03f, new Vector3(1, 0, -0.45f));
    }

    // ---- what is in the hands ----

    /// <summary>Puts the hands where whatever they hold wants them, on the way or standing.</summary>
    private static void Holding(Pose o, Dress k, float p, float stride, Doing doing)
    {
        bool moving = doing is Doing.Walk or Doing.March or Doing.Run;
        float bob = moving ? 0.012f * Cos(2 * p) : 0;
        // The neck of the sack on their back.
        if (k.Sack && k.Role == Role.Thief) o.Reach(1, 0.155f, 0.455f, 0.185f, new Vector3(0.7f, -1, 0.1f)).Fingers = new Vector3(0.5f, 0.7f, -0.3f);
        for (int i = 0; i < 2; i++)
        {
            Thing t = i == 0 ? k.Left : k.Right;
            float s = i == 0 ? 1 : -1;
            Pose.Arm arm = o.Arms[i];
            if (t == Thing.None) continue;
            if (Stands(t) && doing == Doing.March || t == Thing.Spear && doing == Doing.Walk && k.Look % 2 == 1)
            {
                if (t is Thing.Banner)
                {
                    // Butt in a socket at the belt.
                    arm = o.ReachTo(i, new Vector3(-0.13f, 1.22f + bob, 0.25f), new Vector3(0.6f, -0.9f, -0.2f));
                    arm.Axis = new Vector3(0.03f + 0.02f * Sin(p), 1, 0.10f + 0.02f * Cos(2 * p));
                    arm.Below = 0.40f;
                    continue;
                }
                // Sloped over the shoulder.
                arm = o.Reach(i, 0.185f, 0.235f, 0.25f, new Vector3(0.35f, -1, -0.35f));
                arm.Axis = new Vector3(s * 0.05f, 0.80f, -0.62f);
                arm.Below = 0.95f;
                continue;
            }
            if (Stands(t) && doing == Doing.Run)
            {
                // At the trail.
                arm = o.Reach(i, 0.27f, 0.02f + bob, 0.02f - 0.08f * Cos(p + 0.5f), new Vector3(0.5f, 0, -1));
                arm.Axis = t == Thing.Banner ? new Vector3(0, 0.8f, 0.55f) : new Vector3(0.02f, 0.13f, 1);
                arm.Below = t == Thing.Banner ? 0.9f : 1.05f;
                continue;
            }
            if (t == Thing.Crutch)
            {
                // Its fork is under the arm, so it goes where the shoulder goes.
                (float ahead, float swing) = Stake(p, stride, moving);
                var tip = new Vector3(s * 0.33f, 0.09f * MathF.Sin(MathF.PI * swing), 0.05f + ahead);
                o.Hip.Y -= 0.012f;
                arm.Shrug = 0.03f;
                var pit = new Vector3(s * 0.235f, 1.235f, 0.02f + 0.30f * k.Stoop);
                Vector3 up = Vector3.Normalize(pit - tip);
                o.ReachTo(i, tip + up * 0.86f, new Vector3(0.7f, 0.1f, -1));
                arm.Below = 0.86f;
                arm.Axis = up;
                arm.Face = Vector3.UnitX;
                continue;
            }
            if (Stands(t) && t != Thing.Banner && !(t == Thing.Spear && moving))
            {
                // Planted with the other foot, and still for as long as that is.
                (float ahead, float swing) = Stake(p, stride, moving);
                float reach = Grip(t);
                var tip = new Vector3(s * (moving ? 0.29f : 0.31f), 0.09f * MathF.Sin(MathF.PI * swing), 0.20f + ahead);
                Vector3 hand = moving ? new Vector3(s * 0.27f, reach - 0.02f, 0.27f + 0.08f * Cos(p)) : new Vector3(s * 0.285f, reach, 0.19f);
                Vector3 up = Vector3.Normalize(hand - tip);
                o.ReachTo(i, tip + up * reach, new Vector3(0.6f, -0.6f, -0.8f));
                arm.Below = reach;
                arm.Axis = up;
                continue;
            }
            if (Stands(t))
            {
                // Carried upright, clear of the ground on the way.
                float reach = Grip(t);
                float high = moving ? 0.10f + bob : 0;
                float z = t == Thing.Banner ? 0.27f : 0.17f;
                o.ReachTo(i, new Vector3(s * 0.28f, reach + high, z), new Vector3(0.6f, -0.6f, -0.8f));
                arm.Axis = new Vector3(0, 1, moving ? 0.05f + 0.015f * Cos(p) : 0.02f);
                arm.Below = reach;
                if (t == Thing.Banner && k.Left == Thing.None)
                    o.ReachTo(0, new Vector3(-0.20f, reach + high + 0.22f, z + 0.01f), new Vector3(0.5f, -1, 0.1f));
                continue;
            }
            if (Shouldered(t))
            {
                if (moving)
                {
                    arm = o.Reach(i, 0.175f, 0.245f + bob * 0.4f, 0.27f, new Vector3(0.35f, -1, -0.35f));
                    arm.Axis = new Vector3(s * 0.06f, 0.66f, -0.78f);
                    arm.Face = new Vector3(0, -0.78f, -0.66f);
                    arm.AxisInChest = true;
                }
                else
                {
                    // Leant on.
                    arm = o.ReachTo(i, new Vector3(s * 0.27f, 1.16f, 0.25f), new Vector3(0.6f, -0.6f, -0.8f));
                    arm.Axis = t is Thing.Shovel ? new Vector3(0, -1, -0.03f) : new Vector3(0, 1, 0.02f);
                    arm.Face = new Vector3(0, 0, 1);
                }
                continue;
            }
            switch (t)
            {
                case Thing.Shield:
                    arm = o.Reach(i, 0.235f, 0.16f + bob * 0.5f, 0.20f, new Vector3(0.75f, -0.5f, -0.9f));
                    arm.Axis = new Vector3(0, 1, -0.05f);
                    arm.Face = new Vector3(s * 0.90f, 0, 0.42f);
                    arm.AxisInChest = true;
                    break;
                case Thing.Basket:
                    arm = o.Reach(i, 0.235f, 0.145f + bob * 0.4f, 0.16f, new Vector3(0.9f, -0.3f, -0.9f));
                    arm.Face = new Vector3(0, 0, 1);
                    break;
                case Thing.Pail:
                    // Its weight keeps the arm straight.
                    float sway = moving ? 0.05f * Cos(p + i * 0.5f) : 0;
                    arm = o.Reach(i, 0.255f, -0.055f, 0.03f - sway, new Vector3(0.3f, 0, -1));
                    arm.Axis = new Vector3(0, 1, sway);
                    break;
                case Thing.Jug:
                    arm = o.Reach(i, 0.13f, 0.17f, 0.27f, new Vector3(0.8f, -0.8f, -0.5f));
                    o.Reach(1 - i, -0.04f, 0.05f, 0.27f, new Vector3(0.8f, -0.8f, -0.5f));
                    arm.Axis = new Vector3(0, 1, 0);
                    break;
                case Thing.Book:
                    if (k.Role == Role.Priest)
                    {
                        arm = o.Reach(i, 0.05f, 0.21f, 0.235f, new Vector3(0.8f, -0.8f, -0.4f));
                        arm.Axis = new Vector3(0.35f, 1, -0.25f);
                        arm.Face = new Vector3(0, 0.25f, 1);
                    }
                    else
                    {
                        // Under the arm.
                        arm = o.Reach(i, 0.215f, 0.02f, 0.13f, new Vector3(0.5f, 0, -1));
                        arm.Axis = new Vector3(0, 1, -0.25f);
                        arm.Face = new Vector3(s, 0, 0);
                    }
                    break;
                case Thing.Tankard:
                    arm = o.Reach(i, 0.16f, 0.17f, 0.27f, new Vector3(0.6f, -0.8f, -0.8f));
                    arm.Face = new Vector3(s * -1, 0, 0.4f);
                    break;
                case Thing.Purse:
                    arm = o.Reach(i, 0.10f, 0.19f, 0.25f, new Vector3(0.7f, -0.8f, -0.5f));
                    break;
                case Thing.Bow:
                    if (doing == Doing.Run) goto default;
                    arm = o.Reach(i, 0.245f, moving ? 0.0f : 0.02f, 0.10f, new Vector3(0.4f, -0.1f, -1));
                    arm.Axis = new Vector3(0, 1, moving ? 0.55f : 0.16f);
                    arm.Face = new Vector3(s * 0.2f, 0, 1);
                    break;
                case Thing.Lute:
                    Strum(o, k, p);
                    break;
                case Thing.DrumStick:
                    if (doing == Doing.Run) goto default;
                    // Left, right, with the feet.
                    float beat = moving ? MathF.Max(0, Cos(2 * p + i)) : MathF.Max(0, Cos(2 * p + i * 0.5f));
                    arm = o.Reach(i, i == 0 ? 0.24f : -0.02f, 0.21f + 0.10f * (1 - beat), 0.25f, new Vector3(0.9f, -0.6f, -0.6f));
                    arm.Axis = Vector3.Normalize(new Vector3(i == 0 ? -0.35f : 0.75f, -0.15f - 0.35f * beat, 0.75f));
                    arm.AxisInChest = true;
                    break;
                case Thing.Distaff:
                    arm = o.Reach(i, 0.20f, 0.20f, 0.20f, new Vector3(0.9f, -0.4f, -0.9f));
                    arm.Axis = new Vector3(s * 0.25f, 1, 0.05f);
                    if (!moving)
                        o.Reach(1 - i, -0.02f, 0.30f + 0.05f * Sin(p * 2), 0.27f, new Vector3(0.8f, -0.8f, -0.4f));
                    break;
                case Thing.Baton:
                    arm = o.Reach(i, moving ? 0.23f : 0.20f, 0.10f + bob, 0.20f, new Vector3(0.6f, -0.3f, -1));
                    arm.Axis = moving ? new Vector3(0.10f, 0.55f, 0.75f) : new Vector3(0.45f, 0.75f, 0.35f);
                    break;
                case Thing.Sword:
                    // Grounded between the feet.
                    if (doing == Doing.Guard)
                    {
                        arm = o.ReachTo(i, new Vector3(0, 0.99f, 0.30f), new Vector3(1, -0.45f, -0.3f));
                        o.ReachTo(1 - i, new Vector3(0.015f, 1.055f, 0.285f), new Vector3(1, -0.45f, -0.3f));
                        arm.Axis = new Vector3(0, -1, 0.03f);
                        arm.Face = Vector3.UnitX;
                        break;
                    }
                    goto default;
                default:
                    // Hanging from the hand, the business end forward.
                    if (moving) arm.Axis = new Vector3(0, -0.15f - 0.25f * Cos(p + 0.5f), 1);
                    else arm.Axis = new Vector3(0, -0.35f, 1);
                    arm.Face = new Vector3(0, -1, 0);
                    break;
            }
        }
    }

    /// <summary>How far a stick's foot is along, going with the left foot.</summary>
    private static (float Ahead, float Swing) Stake(float p, float stride, bool moving)
    {
        if (!moving) return (0, 0);
        (float ahead, float swing, _) = Limbs.Step(p, stride, WalkDown);
        return (ahead, swing);
    }

    private static void Strum(Pose o, Dress k, float p)
    {
        Pose.Arm neck = o.Reach(0, 0.36f, 0.33f + 0.01f * Sin(p * 2), 0.27f, new Vector3(0.5f, -1, -0.2f));
        neck.Axis = Vector3.Normalize(new Vector3(0.88f, 0.36f, 0.16f));
        neck.Face = new Vector3(-0.12f, 0.12f, 1);
        neck.AxisInChest = true;
        o.Reach(1, 0.045f, 0.175f + 0.045f * Sin(p * 4), 0.285f, new Vector3(1, -0.15f, -0.25f)).Fingers = new Vector3(0.9f, -0.35f, 0.1f);
    }

    // ---- on the spot ----

    private static void Stand(Pose o, Dress k, float p, bool onWatch)
    {
        // Weight on one leg, and a slow shift of it; nobody stands like a post for long but a guard.
        bool drill = onWatch || k.Armed;
        float side = k.Look % 2 == 0 ? 1 : -1, ease = drill ? 0.25f : k.Gown ? 0.7f : 1, w = Sin(p);
        o.Hip = new Vector3(side * 0.026f * ease + 0.010f * w, 0.885f - 0.004f * ease, 0);
        o.Turn = new Vector3(0, 0.03f * w * ease, side * 0.055f * ease);
        o.Back = new Vector3(0.012f * Sin(p + 0.2f) - (drill ? 0.02f : 0), 0.03f * w, -side * 0.075f * ease);
        // They look about: a glance to one side and a longer one to the other.
        float glance = drill ? 0.35f : 0.30f;
        o.Head = new Vector3(0.03f + 0.03f * Sin(p + 0.35f), glance * (Sin(p + k.Look * 0.13f) * 0.7f + 0.3f * Sin(2 * p)), side * 0.03f * ease);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        int rest = side > 0 ? 1 : 0;
        if (drill)
        {
            o.Plant(0, onWatch ? 0.15f : 0.12f, 0, 0.30f);
            o.Plant(1, onWatch ? 0.15f : 0.12f, 0, 0.30f);
        }
        else
        {
            o.Plant(1 - rest, 0.085f, -0.02f, 0.18f);
            o.Plant(rest, k.Gown ? 0.11f : 0.15f, k.Gown ? 0.06f : 0.11f, 0.42f);
        }
        for (int i = 0; i < 2; i++)
        {
            o.Reach(i, 0.225f, -0.045f, 0.055f, new Vector3(0.4f, 0, -1));
            o.Arms[i].Shrug = 0.004f * Sin(2 * p);
        }
        Pastime(o, k, p, onWatch);
        Holding(o, k, p, 1, onWatch ? Doing.Guard : Doing.Stand);
    }

    /// <summary>What people do with hands that have nothing in them.</summary>
    private static void Pastime(Pose o, Dress k, float p, bool onWatch)
    {
        bool left = k.Left == Thing.None, right = k.Right == Thing.None;
        if (left && right)
        {
            int way = onWatch ? 3 : k.Role is Role.Monk or Role.Priest or Role.Noble && k.Woman ? 1 : k.Role == Role.Child ? 5 : (k.Look + (int)k.Role) % 4;
            if (way == 2 && (k.Belly > 0.06f || k.Woman)) way = 1;
            switch (way)
            {
                case 0:
                    // One hand on the hip.
                    Akimbo(o, k, k.Look % 4 < 2 ? 0 : 1);
                    break;
                case 1:
                    // Folded in front.
                    float f = 0.17f + k.Belly * 1.6f + (k.Wide ? 0.02f : 0);
                    o.Reach(0, 0.01f, 0.115f, f + 0.03f, new Vector3(1, -0.35f, -0.5f)).Fingers = new Vector3(-0.9f, -0.3f, 0.25f);
                    o.Reach(1, 0.02f, 0.10f, f, new Vector3(1, -0.35f, -0.5f)).Fingers = new Vector3(0.9f, -0.3f, 0.25f);
                    break;
                case 2:
                    // Arms crossed.
                    o.Reach(0, -0.105f, 0.285f, 0.175f + k.Belly, new Vector3(0.75f, -1, 0.05f)).Fingers = new Vector3(-0.9f, 0.35f, -0.2f);
                    o.Reach(1, -0.095f, 0.255f, 0.205f + k.Belly, new Vector3(0.75f, -1, 0.05f)).Fingers = new Vector3(0.9f, 0.3f, -0.3f);
                    o.Back.X -= 0.03f;
                    break;
                case 3:
                    // Behind the back.
                    o.Reach(0, 0.02f, 0.045f, -0.185f, new Vector3(1, -0.1f, -0.1f)).Fingers = new Vector3(-0.8f, -0.5f, 0);
                    o.Reach(1, 0.02f, 0.065f, -0.165f, new Vector3(1, -0.1f, -0.1f)).Fingers = new Vector3(0.8f, -0.5f, 0);
                    break;
                default:
                    // A child cannot keep still.
                    o.Back.Y += 0.22f * Sin(p);
                    o.Hip.X += 0.015f * Sin(p);
                    o.Reach(0, 0.24f, -0.03f, 0.05f + 0.10f * Sin(p), new Vector3(0.4f, 0, -1));
                    o.Reach(1, 0.24f, -0.03f, 0.05f - 0.10f * Sin(p), new Vector3(0.4f, 0, -1));
                    break;
            }
        }
        else if (left && k.Look % 3 == 1) Akimbo(o, k, 0);
        else if (right && k.Look % 3 == 1) Akimbo(o, k, 1);
        else if (right && k.Scabbard) o.Reach(1, 0.10f, 0.13f, 0.165f + k.Belly, new Vector3(0.9f, -0.6f, -0.5f));
    }

    private static void Akimbo(Pose o, Dress k, int i)
    {
        o.Reach(i, 0.165f * k.Broad + k.Belly, 0.095f, 0.045f, new Vector3(1, 0.05f, -0.55f)).Fingers = new Vector3(i == 0 ? -0.5f : 0.5f, -0.45f, 0.75f);
        o.Arms[i].Shrug += 0.012f;
    }

    private static void Talk(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        int hand = k.Right == Thing.None ? k.Left == Thing.None ? k.Look % 2 : 1 : 0;
        // Something is being explained: up, out, and down on the point.
        float beat = Sin(p), quick = Sin(2 * p + 0.1f);
        o.Head = new Vector3(0.05f + 0.07f * Sin(2 * p), 0.12f * Sin(p + 0.3f), 0.09f * Sin(p + 0.1f));
        o.Back.X += 0.03f + 0.03f * Sin(p + 0.6f);
        o.Back.Y += (hand == 0 ? -1 : 1) * 0.07f * beat;
        Pose.Arm arm = o.Reach(hand, 0.215f + 0.07f * beat, 0.25f + 0.065f * quick, 0.29f + 0.05f * Cos(p), new Vector3(0.55f, -1, -0.45f));
        arm.Fingers = new Vector3(hand == 0 ? 0.35f : -0.35f, 0.40f + 0.35f * quick, 0.8f);
        arm.Open = true;
        int other = 1 - hand;
        if ((other == 0 ? k.Left : k.Right) != Thing.None) return;
        if (k.Look % 3 == 0)
        {
            arm = o.Reach(other, 0.20f + 0.05f * beat, 0.21f - 0.05f * quick, 0.26f, new Vector3(0.55f, -1, -0.45f));
            arm.Fingers = new Vector3(other == 0 ? 0.35f : -0.35f, 0.3f, 0.8f);
            arm.Open = true;
        }
        else if (k.Look % 3 == 1) Akimbo(o, k, other);
        else o.Reach(other, 0.03f, 0.13f, 0.18f + k.Belly * 1.5f, new Vector3(1, -0.5f, -0.5f));
    }

    private static void Sit(Pose o, Dress k, float p)
    {
        float seat = 0.45f * 1.7f / k.Height, w = Sin(p);
        o.Seat = seat;
        o.Hip = new Vector3(0, seat + 0.085f, 0);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        bool dangling = seat > 0.52f;
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            if (dangling)
            {
                // Too short to reach the ground, so they swing.
                float kick = 0.22f * Sin(p * 2 + i * 0.5f);
                o.Rest(i, new Vector3(s * 0.10f, seat + 0.03f - 0.40f, 0.44f + kick), new Vector3(0, 0.6f, 1), Limbs.Pitch(Vector3.UnitZ, kick * 1.5f - 0.2f), Limbs.Pitch(Vector3.UnitY, kick * 1.5f - 0.2f));
                continue;
            }
            bool forward = (k.Look % 2 == 0) == (i == 0);
            o.Plant(i, k.Gown ? 0.105f : 0.135f, forward ? 0.50f : 0.36f, 0.20f, forward ? 0 : -0.12f);
            o.Legs[i].Bend = new Vector3(s * 0.12f, 1, 0.5f);
        }
        o.Head = new Vector3(0.05f, 0.35f * Sin(p + k.Look * 0.17f), 0.03f * w);
        if (k.Left == Thing.Lute)
        {
            o.Back = new Vector3(0.10f + 0.02f * Sin(2 * p), 0, 0.02f * w);
            o.Head = new Vector3(0.12f, 0.20f + 0.1f * w, 0.08f * Sin(p * 2));
            Holding(o, k, p, 1, Doing.Stand);
            return;
        }
        int way = k.Role is Role.Noble or Role.Priest or Role.Monk || k.Woman ? 1 : k.Role == Role.Child ? 2 : (k.Look + (int)k.Role) % 3;
        o.Turn = new Vector3(way == 0 ? 0.10f : -0.04f, 0, 0);
        switch (way)
        {
            case 0:
                // Leaning on the knees.
                o.Back = new Vector3(0.40f + 0.015f * Sin(2 * p), 0.04f * w, 0.02f);
                o.Head.X = -0.28f;
                for (int i = 0; i < 2; i++)
                    o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.035f, seat + 0.20f - 0.015f * i, 0.54f), new Vector3(1, -0.9f, -0.2f)).Fingers = new Vector3(i == 0 ? -0.6f : 0.6f, -0.6f, 0.5f);
                break;
            case 1:
                // Hands in the lap.
                o.Back = new Vector3(0.05f + 0.012f * Sin(2 * p), 0.03f * w, 0);
                for (int i = 0; i < 2; i++)
                    o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.02f, seat + 0.215f + 0.015f * i + (k.Gown ? 0.02f : 0), 0.235f + k.Belly), new Vector3(1, -0.4f, -0.5f)).Fingers = new Vector3(i == 0 ? -0.9f : 0.9f, -0.2f, 0.35f);
                break;
            default:
                // A hand on either knee.
                o.Back = new Vector3(0.10f + 0.015f * Sin(2 * p), 0.05f * w, 0.02f * w);
                for (int i = 0; i < 2; i++)
                    o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.14f, seat + 0.205f, 0.355f), new Vector3(1, 0.1f, -0.6f)).Fingers = new Vector3(0, -0.35f, 1);
                break;
        }
    }

    private static void CrossLegged(Pose o, float p)
    {
        o.Hip = new Vector3(0, 0.105f, 0);
        o.Turn = new Vector3(-0.10f, 0, 0);
        o.Lap = 0.36f;
        o.Rest(0, new Vector3(-0.10f, 0.085f, 0.235f), new Vector3(1, 0.42f, 0.45f), new Vector3(-0.9f, 0.05f, 0.30f), new Vector3(0.1f, 0.40f, 0.9f));
        o.Rest(1, new Vector3(0.11f, 0.085f, 0.355f), new Vector3(-1, 0.42f, 0.45f), new Vector3(0.9f, 0.05f, 0.30f), new Vector3(-0.1f, 0.40f, 0.9f));
    }

    private static void SitGround(Pose o, Dress k, float p)
    {
        float w = Sin(p);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        o.Head = new Vector3(0.04f, 0.32f * Sin(p + k.Look * 0.17f), 0.03f * w);
        if (!k.Gown && k.Look % 3 != 2)
        {
            CrossLegged(o, p);
            o.Back = new Vector3(0.30f + 0.015f * Sin(2 * p), 0.03f * w, 0.015f * w);
            o.Head.X = -0.14f;
            for (int i = 0; i < 2; i++)
                o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.27f, 0.275f, 0.30f), new Vector3(0.9f, -0.6f, -0.6f)).Fingers = new Vector3(i == 0 ? -0.3f : 0.3f, -0.5f, 0.8f);
        }
        else if (k.Woman && k.Look % 3 != 2)
        {
            OnHeels(o);
            o.Back = new Vector3(0.10f + 0.012f * Sin(2 * p), 0.03f * w, 0);
            for (int i = 0; i < 2; i++)
                o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.03f, 0.435f + 0.012f * i, 0.24f), new Vector3(1, -0.4f, -0.5f)).Fingers = new Vector3(i == 0 ? -0.9f : 0.9f, -0.2f, 0.35f);
        }
        else
        {
            // One knee up with an arm round it, and the other hand on the ground behind.
            int up = k.Look % 2;
            float s = up == 0 ? 1 : -1;
            o.Hip = new Vector3(0, 0.10f, 0);
            o.Turn = new Vector3(-0.24f, 0, 0);
            o.Back = new Vector3(0.26f + 0.015f * Sin(2 * p), s * 0.05f, s * -0.03f);
            o.Head.X = 0.06f;
            o.Plant(up, 0.125f, 0.36f, 0.12f).Bend = new Vector3(s * 0.08f, 1, 0.3f);
            o.Plant(1 - up, 0.15f, k.Gown ? 0.55f : 0.68f, 0.25f, k.Gown ? 0 : 0.35f).Bend = new Vector3(-s * 0.35f, 1, 0.3f);
            o.ReachTo(up, new Vector3(s * 0.08f, 0.44f, 0.345f), new Vector3(1, -0.6f, 0)).Fingers = new Vector3(-s * 0.9f, -0.2f, 0.1f);
            o.ReachTo(1 - up, new Vector3(-s * 0.27f, 0.045f, -0.19f), new Vector3(0.5f, 0.1f, -1)).Fingers = new Vector3(-s * 0.4f, -0.12f, -0.9f);
            o.Arms[1 - up].Open = true;
        }
        if (k.Left == Thing.Lute)
        {
            o.Back.X = 0.12f;
            Holding(o, k, p, 1, Doing.Stand);
        }
        else LayBeside(o, k, 0.52f);
    }

    private static void OnHeels(Pose o)
    {
        o.Hip = new Vector3(0, 0.215f, -0.02f);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            o.Rest(i, new Vector3(s * 0.075f, 0.055f, -0.10f), new Vector3(s * 0.12f, 0.15f, 1), new Vector3(-s * 0.15f, -0.10f, -1), new Vector3(0, -1, 0.1f));
        }
    }

    /// <summary>What a soldier has with him lies ready at his side.</summary>
    private static void LayBeside(Pose o, Dress k, float outward)
    {
        for (int i = 0; i < 2; i++)
        {
            Thing t = i == 0 ? k.Left : k.Right;
            if (t == Thing.None) continue;
            Lay(o.Arms[i], t, new Vector3((i == 0 ? 1 : -1) * outward, 0, 0), new Vector3((i == 0 ? 1 : -1) * 0.06f, 0, 1));
        }
    }

    private static void Lay(Pose.Arm arm, Thing t, Vector3 at, Vector3 along)
    {
        arm.Axis = along;
        arm.Face = Vector3.UnitY;
        arm.AxisInChest = false;
        // A blade lies on its flat, a shield on its back.
        if (t is Thing.Sword or Thing.Knife) arm.Face = Vector3.Cross(along, Vector3.UnitY);
        arm.Put = at + new Vector3(0, t == Thing.Shield ? 0.05f : t == Thing.Banner ? 0.05f : 0.03f, 0) - (Stands(t) ? along * 0.95f : default);
    }

    private static void Lie(Pose o, Dress k, float p)
    {
        // On the right side with the knees drawn up, head towards -Z, made as if standing and then laid down.
        float breath = Sin(p);
        o.Hip = Vector3.Zero;
        o.Turn = new Vector3(0.10f, 0, 0);
        o.Back = new Vector3(0.22f + 0.012f * breath, 0, 0.05f);
        o.Head = new Vector3(0.16f, 0, 0.16f);
        o.Breath = 0.5f + 0.5f * breath;
        o.Rest(0, new Vector3(-0.015f, -0.64f, -0.03f), new Vector3(0.05f, 0.1f, 1), new Vector3(0, -0.75f, 0.65f), new Vector3(0, 0.65f, 0.75f));
        o.Rest(1, new Vector3(-0.105f, -0.70f, -0.22f), new Vector3(0, 0.1f, 1), new Vector3(0, -0.75f, 0.65f), new Vector3(0, 0.65f, 0.75f));
        // One hand under the cheek, the other let fall in front.
        o.Reach(1, 0.150f, 0.62f, 0.19f, new Vector3(0.1f, -0.7f, 0.7f)).Fingers = new Vector3(0.1f, 0.9f, -0.35f);
        o.Arms[1].Open = true;
        o.Reach(0, -0.09f, 0.22f + 0.004f * breath, 0.31f, new Vector3(0.5f, -0.8f, 0.4f)).Fingers = new Vector3(-0.7f, 0.2f, 0.6f);
        o.Arms[0].Open = true;
        o.Whole = Matrix4x4.CreateRotationZ(-MathF.PI / 2) * Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0.155f, 0);
        if (!k.Armed) return;
        // In what they lay down in, with everything to hand.
        for (int i = 0; i < 2; i++)
        {
            Thing t = i == 0 ? k.Left : k.Right;
            if (t == Thing.None) continue;
            Pose.Arm arm = o.Arms[i];
            Lay(arm, t, new Vector3(i == 0 ? 0.42f : 0.36f, 0, i == 0 ? -0.35f : 0), -Vector3.UnitZ);
            // These are places on the ground and not on the sleeper.
            Matrix4x4.Invert(o.Whole, out Matrix4x4 back);
            arm.Put = Vector3.Transform(arm.Put!.Value, back);
            arm.Axis = Vector3.TransformNormal(arm.Axis, back);
            arm.Face = Vector3.TransformNormal(arm.Face, back);
        }
    }

    private static void KneelDown(Pose o)
    {
        o.Hip = new Vector3(0, 0.475f, 0.02f);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            o.Rest(i, new Vector3(s * 0.085f, 0.058f, -0.355f), new Vector3(s * 0.1f, 0, 1), new Vector3(0, -0.12f, -1), new Vector3(0, -1, 0.12f));
        }
    }

    private static void Kneel(Pose o, Dress k, float p)
    {
        KneelDown(o);
        float w = Sin(p);
        o.Back = new Vector3(0.13f + 0.02f * w, 0, 0.012f * Sin(p + 0.2f));
        o.Head = new Vector3(0.36f + 0.05f * Sin(p + 0.2f), 0, 0);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        for (int i = 0; i < 2; i++)
        {
            o.Reach(i, 0.021f, 0.30f, 0.235f + k.Belly, new Vector3(0.7f, -1, -0.3f)).Fingers = new Vector3(0, 0.85f, 0.5f);
            o.Arms[i].Open = true;
        }
    }

    private static void Beg(Pose o, Dress k, float p)
    {
        float w = Sin(p), bob = Sin(2 * p);
        o.Breath = 0.5f + 0.5f * bob;
        bool kneels = k.Look % 2 == 0 || k.Gown;
        if (kneels) OnHeels(o);
        else CrossLegged(o, p);
        float up = o.Hip.Y;
        o.Back = new Vector3(0.24f + 0.03f * w, 0.05f * w, 0);
        o.Head = new Vector3(-0.24f + 0.06f * bob, 0.22f * Sin(p + 0.25f), 0.09f * w);
        if (k.Right == Thing.Bowl)
        {
            // Held out in both hands, lifted a little to whoever goes by.
            for (int i = 0; i < 2; i++)
            {
                o.ReachTo(i, new Vector3((i == 0 ? 1 : -1) * 0.075f, up + 0.30f + 0.03f * bob, 0.50f), new Vector3(0.7f, -1, -0.2f)).Fingers = new Vector3(i == 0 ? -0.35f : 0.35f, 0.15f, 0.9f);
                o.Arms[i].Open = true;
            }
            o.Arms[1].Put = new Vector3(0, up + 0.31f + 0.03f * bob, 0.555f);
        }
        else
        {
            Pose.Arm arm = o.ReachTo(1, new Vector3(-0.17f + 0.05f * w, up + 0.37f + 0.03f * bob, 0.50f), new Vector3(0.6f, -1, -0.2f));
            arm.Fingers = new Vector3(-0.1f, 0.10f, 1);
            arm.Open = true;
            if (kneels) o.ReachTo(0, new Vector3(0.10f, up + 0.15f, 0.27f), new Vector3(1, -0.2f, -0.5f)).Fingers = new Vector3(-0.4f, -0.5f, 0.8f);
            else o.ReachTo(0, new Vector3(0.27f, 0.275f, 0.30f), new Vector3(0.9f, -0.6f, -0.6f)).Fingers = new Vector3(-0.3f, -0.5f, 0.8f);
        }
    }

    private static T At<T>(int i, params ReadOnlySpan<T> keys) => keys[i];
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static void Hammer(Pose o, int i)
    {
        // Pose 0 is the blow. It bounces, goes up slowly and comes down in a quarter of the time.
        float bend = At(i, 0.30f, 0.27f, 0.21f, 0.14f, 0.08f, 0.05f, 0.10f, 0.22f);
        o.Hip = V(0, 0.865f - bend * 0.04f, -0.05f * bend);
        o.Turn = V(0.10f, At(i, 0.10f, 0.08f, 0.02f, -0.06f, -0.12f, -0.14f, -0.06f, 0.05f), 0);
        o.Back = V(bend, At(i, 0.18f, 0.12f, 0.0f, -0.14f, -0.24f, -0.27f, -0.12f, 0.08f), 0);
        o.Head = V(0.22f - bend * 0.2f, 0, 0);
        o.Plant(0, 0.13f, 0.16f, 0.15f);
        o.Plant(1, 0.14f, -0.13f, 0.45f);
        Pose.Arm arm = o.ReachTo(1, At(i, V(-0.12f, 0.95f, 0.52f), V(-0.14f, 1.04f, 0.50f), V(-0.20f, 1.20f, 0.41f), V(-0.27f, 1.40f, 0.26f),
                                          V(-0.30f, 1.55f, 0.13f), V(-0.31f, 1.60f, 0.08f), V(-0.25f, 1.46f, 0.28f), V(-0.17f, 1.20f, 0.46f)),
                                 V(0.8f, -0.5f, -0.6f));
        arm.Axis = At(i, V(0.12f, -0.02f, 1), V(0.10f, 0.28f, 1), V(0.05f, 0.70f, 0.75f), V(0, 1, 0.15f), V(0.05f, 0.95f, -0.40f), V(0.05f, 0.88f, -0.55f), V(0, 1, 0.25f), V(0.08f, 0.55f, 0.9f));
        arm.Face = V(0, -1, 0);
        // The other hand keeps the work still.
        o.ReachTo(0, V(0.13f, 0.93f + 0.01f * bend, 0.46f), V(0.8f, -0.4f, -0.6f)).Fingers = V(-0.35f, -0.35f, 0.9f);
    }

    private static void Sweep(Pose o, float p)
    {
        float w = Sin(p), c = Cos(p);
        o.Hip = V(0.03f * w, 0.862f, 0);
        o.Turn = V(0.08f, 0.10f * w, 0.02f * w);
        o.Back = V(0.20f, 0.18f * w, 0);
        o.Head = V(0.22f, -0.05f * w, 0);
        o.Plant(0, 0.13f, 0.13f, 0.2f);
        o.Plant(1, 0.13f, -0.11f, 0.4f);
        // The brush keeps to the ground and is lifted a finger on the way back.
        float reach = 1.36f, swing = 0.50f * w;
        Vector3 hand = V(-0.06f - 0.05f * w, 1.17f, 0.24f);
        float low = 0.02f + 0.05f * MathF.Max(0, c), level = MathF.Sqrt(reach * reach - (hand.Y - low) * (hand.Y - low));
        Vector3 brush = V(hand.X + MathF.Sin(swing) * level, low, hand.Z + MathF.Cos(swing) * level), along = Vector3.Normalize(brush - hand);
        Pose.Arm arm = o.ReachTo(1, hand, V(0.9f, -0.4f, -0.5f));
        arm.Axis = along;
        arm.Face = Vector3.UnitZ;
        o.ReachTo(0, hand + along * 0.36f, V(0.8f, -0.5f, -0.5f)).Fingers = V(-0.8f, 0.1f, 0.4f);
    }

    private static void Drink(Pose o, Dress k, int i)
    {
        float p = i / 8f;
        Stand(o, k, p, false);
        // Four beats of holding it, and a long pull.
        float up = At(i, 0, 0, 0.08f, 0.62f, 1, 1, 0.72f, 0.15f);
        o.Head = V(0.04f - 0.34f * up, 0.18f * Sin(p) * (1 - up), 0);
        o.Back.X = 0.02f - 0.06f * up;
        Pose.Arm arm = o.Reach(1, 0.17f - 0.10f * up, 0.19f + 0.395f * up, 0.275f - 0.055f * up, V(0.8f, -0.9f + 0.5f * up, -0.3f));
        arm.Axis = Vector3.Normalize(V(0.05f, 1 - 0.55f * up, -0.75f * up));
        arm.Face = V(1, 0, 0.3f);
        if (k.Look % 2 == 0) Akimbo(o, k, 0);
    }

    private static void Cheer(Pose o, Dress k, float p)
    {
        float up = 0.5f + 0.5f * Cos(p), both = k.Right == Thing.None && k.Look % 2 == 0 ? 1 : 0;
        o.Hip = V(0.01f * Sin(p), 0.862f + 0.022f * up, 0);
        o.Back = V(-0.07f - 0.05f * up, 0.06f * Sin(p), 0.03f * Sin(p));
        o.Head = V(-0.16f, 0.12f * Sin(p + 0.1f), 0);
        // Up on the toes with every shout.
        o.Plant(0, 0.13f, 0.02f, 0.25f, -0.20f * up);
        o.Plant(1, 0.13f, -0.03f, 0.25f, -0.20f * up);
        for (int i = 0; i < 2; i++)
        {
            if (i == 1 || both > 0)
            {
                Pose.Arm arm = o.Reach(i, 0.23f + 0.02f * Sin(p), 0.80f + 0.16f * up, 0.10f - 0.04f * up, V(0.9f, -0.25f, 0.45f));
                arm.Fingers = Vector3.UnitY;
                arm.Axis = V(0.05f, 1, 0.12f - 0.2f * up);
                arm.Face = V(0, 0, 1);
                if (i == 1 && Stands(k.Right))
                {
                    arm.Axis = V(0, 1, 0.05f);
                    arm.Hand += V(0, -0.14f, 0.05f);
                }
            }
            else o.Reach(i, 0.21f, 0.12f + 0.05f * up, 0.20f, V(0.8f, -0.3f, -0.9f));
        }
        if (Stands(k.Right)) o.Arms[1].Below = Grip(k.Right);
    }

    // ---- short things, done with the hands ----

    /// <summary>Whatever they had in their hands stands or lies beside them.</summary>
    private static void SetDown(Pose o, Dress k)
    {
        LayBeside(o, k, 0.48f);
        for (int i = 0; i < 2; i++)
        {
            float stands = (i == 0 ? k.Left : k.Right) switch { Thing.Basket => 0.31f, Thing.Pail => 0.44f, Thing.Jug => 0.17f, _ => 0 };
            if (stands == 0) continue;
            (o.Arms[i].Axis, o.Arms[i].Face) = (Vector3.UnitY, Vector3.UnitZ);
            o.Arms[i].Put = V(i == 0 ? 0.48f : -0.48f, stands, 0.12f);
        }
    }

    /// <summary>The hand that can be spared: the right one if there is nothing in it.</summary>
    private static int Spare(Dress k) => k.Right == Thing.None || k.Left != Thing.None ? 1 : 0;

    private static void Scrub(Pose o, Dress k, float p)
    {
        // On their knees with the weight on the left hand, while the right goes round in front of them.
        float w = Sin(p), c = Cos(p);
        KneelDown(o);
        o.Hip = V(0.015f * c, 0.425f, -0.165f + 0.015f * w);
        o.Turn = V(0.45f, 0, 0);
        o.Back = V(0.74f + 0.04f * w, 0.05f * c, 0.03f * c);
        o.Head = V(-0.36f - 0.04f * w, 0.06f * c, 0);
        o.Breath = 0.5f + 0.5f * w;
        o.ReachTo(0, V(0.19f, 0.075f, 0.44f), V(0.9f, 0.3f, -0.5f)).Fingers = V(-0.15f, -0.30f, 1);
        o.ReachTo(1, V(-0.05f + 0.13f * c, 0.075f, 0.47f + 0.08f * w), V(0.9f, 0.4f, -0.4f)).Fingers = V(0.25f, -0.30f, 1);
        o.Arms[0].Open = o.Arms[1].Open = true;
        SetDown(o, k);
    }

    private static void Rub(Pose o, Dress k, float p)
    {
        // Two strokes a round, from the hips.
        float w = Sin(2 * p);
        o.Hip = V(0, 0.852f, -0.02f + 0.025f * w);
        o.Turn = V(0.12f, 0.02f * w, 0);
        o.Back = V(0.24f + 0.07f * w, 0, 0);
        o.Head = V(0.18f - 0.05f * w, 0.05f * Sin(p), 0);
        o.Breath = 0.5f + 0.5f * w;
        o.Plant(0, 0.12f, 0.17f, 0.15f);
        o.Plant(1, 0.13f, -0.15f, 0.40f);
        for (int i = 0; i < 2; i++)
            o.ReachTo(i, V(i == 0 ? 0.08f : -0.06f, 0.93f + 0.012f * i, 0.42f + k.Belly + (0.115f - 0.02f * i) * w), V(0.8f, -0.3f, -0.6f)).Fingers = V(i == 0 ? -0.4f : 0.4f, -0.45f, 0.8f);
        SetDown(o, k);
    }

    private static void WaveTo(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        int hand = Spare(k);
        float s = hand == 0 ? 1 : -1, w = Sin(2 * p);
        o.Head = V(-0.06f, 0.08f * Sin(p), 0.05f * s);
        o.Back.Z -= 0.05f * s;
        Pose.Arm arm = o.Reach(hand, 0.30f + 0.075f * w, 0.735f - 0.012f * w * w, 0.13f, V(1, -0.6f, 0.1f));
        arm.Fingers = V(s * (0.10f + 0.42f * w), 1, 0.1f);
        arm.Open = true;
        if (!Stands(hand == 0 ? k.Left : k.Right)) return;
        // With both hands full a spear is lifted for a greeting.
        o.Reach(hand, 0.27f, 0.50f + 0.05f * w, 0.24f, V(0.9f, -0.6f, -0.2f)).Fingers = null;
        arm.Axis = V(s * 0.04f, 1, 0.05f);
        arm.Open = false;
    }

    private static void Eat(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        // Up to the mouth in the first half, and down again to break off the next piece.
        float up = 0.5f - 0.5f * Cos(p);
        up = up * up * (3 - 2 * up);
        int hand = Spare(k), other = 1 - hand;
        o.Head = V(0.16f - 0.10f * up, 0.05f * Sin(p), 0);
        o.Back.X += 0.03f;
        o.Reach(hand, 0.06f + 0.03f * up, 0.24f + 0.335f * up, 0.255f - 0.075f * up + k.Belly * (1 - up), V(0.85f, -0.9f + 0.4f * up, -0.3f)).Fingers =
            V((hand == 0 ? -1 : 1) * (0.8f - 0.25f * up), 0.1f + 0.65f * up, 0.4f - 0.75f * up);
        if ((other == 0 ? k.Left : k.Right) == Thing.None)
            o.Reach(other, 0.03f, 0.22f, 0.25f + k.Belly, V(0.85f, -0.8f, -0.4f)).Fingers = V(other == 0 ? -0.7f : 0.7f, 0.1f, 0.6f);
    }

    private static void Point(Pose o, Dress k, float p)
    {
        Stand(o, k, p, false);
        // At something ahead and to one side, with a jab at it now and then and the face turned the same way.
        int hand = Spare(k);
        float s = hand == 0 ? 1 : -1, jab = MathF.Max(0, Sin(2 * p));
        o.Back.Y += 0.12f * s;
        o.Head = V(-0.05f, 0.24f * s + 0.05f * Sin(p), 0);
        Pose.Arm arm = o.Reach(hand, 0.29f, 0.49f + 0.025f * jab, 0.455f + 0.04f * jab, V(0.7f, -1, -0.2f));
        arm.Fingers = V(s * 0.22f, 0.08f, 1);
        arm.Open = true;
        if (!Stands(hand == 0 ? k.Left : k.Right)) return;
        // With both hands full it is the spear that shows the way.
        o.Reach(hand, 0.27f, 0.24f + 0.02f * jab, 0.24f + 0.07f * jab, V(0.7f, -0.6f, -0.8f)).Fingers = null;
        arm.Axis = V(s * 0.12f, 0.55f, 1);
        arm.Open = false;
    }

    private static void Dance(Pose o, Dress k, float p)
    {
        // A hop on one foot and a hop on the other, a hand on the hip and the other in the air, turn about.
        float w = Sin(p), hop = MathF.Abs(Sin(2 * p));
        o.Hip = V(-0.045f * w, 0.838f + 0.045f * hop, 0);
        o.Turn = V(0, 0.16f * w, 0.05f * w);
        o.Back = V(0.02f, -0.10f * w, -0.10f * w);
        o.Head = V(-0.06f, 0.20f * w, 0.08f * w);
        o.Wind = V(0, 0.02f * hop, -0.03f);
        o.Breath = 0.5f + 0.5f * Sin(2 * p);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1, own = MathF.Max(0, s * w), rest = MathF.Max(0, -s * w);
            o.Plant(i, 0.10f, 0.02f + (k.Gown ? 0.12f : 0.20f) * own, 0.25f, -0.35f * own - 0.12f * hop * rest, (k.Gown ? 0.11f : 0.20f) * own + 0.03f * hop * rest);
            float air = 0.5f - 0.5f * s * Cos(p);
            Pose.Arm arm = o.Reach(i, float.Lerp(0.20f * k.Broad + k.Belly, 0.27f, air), float.Lerp(0.10f, 0.76f, air), float.Lerp(0.05f, 0.13f, air), V(1, -0.2f, -0.35f + 0.4f * air));
            arm.Fingers = Vector3.Lerp(V(s * -0.5f, -0.45f, 0.75f), V(s * -0.25f, 1, 0.1f), air);
        }
        SetDown(o, k);
    }

    // ---- quarrels ----

    /// <summary>A man in a stance that he can hit from: left foot forward, knees bent.</summary>
    private static void Brace(Pose o, float lunge, float step, float crouch, bool lifted)
    {
        o.Hip = V(0.01f, 0.80f - crouch, 0.02f + lunge);
        o.Plant(0, 0.12f, 0.27f + step, 0.10f, 0, lifted ? 0.05f : 0);
        o.Plant(1, 0.13f, -0.27f, 0.75f, -0.25f * Math.Clamp(lunge * 6, 0, 1.6f));
    }

    private static void Fight(Pose o, Dress k, int i)
    {
        int way = k.Look % 3;
        float lunge = At(i, 0.00f, -0.04f, -0.06f, 0.03f, 0.13f, 0.14f, 0.08f, 0.02f), step = At(i, 0, 0.02f, 0.06f, 0.14f, 0.17f, 0.17f, 0.10f, 0.03f);
        Brace(o, lunge, step, At(i, 0.00f, 0.01f, 0.00f, 0.02f, 0.06f, 0.06f, 0.03f, 0.01f), i is 2 or 3 or 7);
        o.Head = V(0.02f, 0, 0);
        Pose.Arm right = o.Arms[1], left;
        Vector3 pole = V(0.9f, -0.5f, -0.5f);
        bool shield = k.Left == Thing.Shield;

        if (k.Right is Thing.Spear or Thing.Fork)
        {
            // Drawn back past the hip and driven home.
            float turn = At(i, -0.45f, -0.60f, -0.72f, -0.30f, 0.12f, 0.16f, -0.10f, -0.35f);
            o.Turn = V(0.06f, turn * 0.5f, 0);
            o.Back = V(At(i, 0.10f, 0.05f, 0.04f, 0.18f, 0.32f, 0.33f, 0.22f, 0.13f), turn * 0.6f, 0);
            o.Head = V(-0.08f, -turn * 0.9f, 0);
            if (shield)
            {
                // Over the rim of the shield.
                o.ReachTo(1, At(i, V(-0.28f, 1.32f, 0.02f), V(-0.30f, 1.42f, -0.10f), V(-0.30f, 1.48f, -0.18f), V(-0.24f, 1.47f, 0.24f), V(-0.14f, 1.38f, 0.66f), V(-0.13f, 1.35f, 0.68f), V(-0.20f, 1.36f, 0.36f), V(-0.26f, 1.33f, 0.12f)), V(0.9f, -0.2f, -0.6f));
                right.Axis = At(i, V(0.08f, 0.10f, 1), V(0.10f, 0.06f, 1), V(0.12f, 0.02f, 1), V(0.08f, -0.06f, 1), V(0.03f, -0.14f, 1), V(0.03f, -0.15f, 1), V(0.05f, 0, 1), V(0.08f, 0.08f, 1));
            }
            else
            {
                o.ReachTo(1, At(i, V(-0.24f, 0.98f, -0.02f), V(-0.27f, 0.99f, -0.12f), V(-0.29f, 1.00f, -0.20f), V(-0.22f, 1.08f, 0.10f), V(-0.12f, 1.18f, 0.40f), V(-0.12f, 1.18f, 0.42f), V(-0.18f, 1.08f, 0.20f), V(-0.23f, 1.00f, 0.05f)), V(0.7f, 0, -1));
                right.Axis = At(i, V(0.18f, 0.22f, 1), V(0.20f, 0.20f, 1), V(0.22f, 0.18f, 1), V(0.16f, 0.12f, 1), V(0.10f, 0.05f, 1), V(0.10f, 0.05f, 1), V(0.14f, 0.12f, 1), V(0.17f, 0.20f, 1));
                Vector3 far = right.Hand + Vector3.Normalize(right.Axis) * At(i, 0.50f, 0.52f, 0.54f, 0.46f, 0.38f, 0.38f, 0.44f, 0.48f);
                o.ReachTo(0, far, V(0.8f, -0.8f, -0.2f)).Fingers = V(-0.5f, 0.4f, 0.4f);
            }
            if (Stands(k.Right)) right.Below = 0.85f;
            right.Face = Vector3.UnitY;
        }
        else if (k.Right is Thing.Sword or Thing.Cudgel or Thing.Hammer or Thing.WoodenSword)
        {
            float turn = At(i, -0.20f, -0.45f, -0.62f, -0.20f, 0.30f, 0.45f, 0.20f, -0.05f);
            o.Turn = V(0.06f, turn * 0.4f, 0);
            o.Head = V(-0.06f, -turn * 0.8f, 0);
            switch (way)
            {
                case 0:
                    // From over the shoulder, down across to the left.
                    o.Back = V(At(i, 0.06f, 0.00f, -0.06f, 0.10f, 0.30f, 0.36f, 0.22f, 0.10f), turn * 0.7f, 0);
                    o.ReachTo(1, At(i, V(-0.26f, 1.16f, 0.30f), V(-0.32f, 1.45f, 0.08f), V(-0.27f, 1.66f, -0.02f), V(-0.18f, 1.58f, 0.38f), V(-0.04f, 1.20f, 0.62f), V(0.16f, 0.92f, 0.50f), V(0.04f, 0.94f, 0.42f), V(-0.16f, 1.05f, 0.34f)), pole);
                    right.Axis = At(i, V(0.15f, 0.90f, 0.42f), V(-0.10f, 0.95f, -0.35f), V(0.10f, 0.35f, -0.95f), V(0.10f, 0.80f, 0.60f), V(0.25f, -0.05f, 1), V(0.75f, -0.45f, 0.50f), V(0.65f, 0.25f, 0.70f), V(0.35f, 0.75f, 0.55f));
                    right.Face = At(i, V(0, -0.4f, 1), V(0, 0.3f, 1), V(0, 1, 0.35f), V(0, -0.5f, 0.8f), V(0.2f, -1, 0), V(0.4f, -0.8f, -0.4f), V(0.5f, -0.6f, 0), V(0, -0.5f, 1));
                    break;
                case 1:
                    // Flat, from the right, at the height of the ribs.
                    o.Back = V(At(i, 0.08f, 0.04f, 0.03f, 0.10f, 0.18f, 0.20f, 0.14f, 0.10f), turn * 0.95f, 0);
                    o.ReachTo(1, At(i, V(-0.27f, 1.14f, 0.28f), V(-0.42f, 1.22f, 0.10f), V(-0.50f, 1.26f, -0.08f), V(-0.42f, 1.24f, 0.34f), V(-0.08f, 1.18f, 0.62f), V(0.24f, 1.12f, 0.46f), V(0.12f, 1.05f, 0.42f), V(-0.12f, 1.08f, 0.34f)), pole);
                    right.Axis = At(i, V(0.10f, 0.92f, 0.38f), V(-0.55f, 0.70f, -0.30f), V(-0.60f, 0.25f, -0.75f), V(-0.75f, 0.10f, 0.55f), V(0.10f, 0.02f, 1), V(0.90f, 0.05f, 0.40f), V(0.75f, 0.40f, 0.50f), V(0.40f, 0.80f, 0.45f));
                    right.Face = At(i, V(1, 0, 0), V(0, 0, 1), V(-1, 0, 0.8f), V(0.6f, 0, 0.8f), V(1, 0, 0), V(0.4f, 0, -0.9f), V(0.5f, 0, -0.7f), V(1, 0, 0));
                    break;
                default:
                    // Straight at the face.
                    o.Back = V(At(i, 0.08f, 0.04f, 0.02f, 0.14f, 0.30f, 0.30f, 0.18f, 0.10f), turn * 0.8f, 0);
                    o.ReachTo(1, At(i, V(-0.27f, 1.12f, 0.26f), V(-0.30f, 1.20f, 0.06f), V(-0.32f, 1.26f, -0.10f), V(-0.22f, 1.32f, 0.36f), V(-0.06f, 1.40f, 0.72f), V(-0.04f, 1.38f, 0.72f), V(-0.12f, 1.22f, 0.48f), V(-0.22f, 1.14f, 0.34f)), pole);
                    right.Axis = At(i, V(0.12f, 0.75f, 0.65f), V(0.15f, 0.30f, 0.95f), V(0.16f, 0.12f, 1), V(0.10f, 0.05f, 1), V(0.03f, 0.03f, 1), V(0.05f, 0.05f, 1), V(0.20f, 0.45f, 0.9f), V(0.15f, 0.65f, 0.75f));
                    right.Face = V(0, 1, 0);
                    break;
            }
        }
        else
        {
            // Fists or a knife, jabbed.
            float turn = At(i, -0.25f, -0.45f, -0.55f, -0.10f, 0.40f, 0.38f, 0.05f, -0.15f);
            o.Turn = V(0.08f, turn * 0.5f, 0);
            o.Back = V(At(i, 0.16f, 0.14f, 0.12f, 0.18f, 0.26f, 0.26f, 0.20f, 0.17f), turn * 0.7f, 0);
            o.Head = V(-0.06f, -turn * 0.9f, 0);
            bool knife = k.Right == Thing.Knife;
            o.ReachTo(1, At(i, V(-0.17f, knife ? 1.08f : 1.30f, 0.32f), V(-0.24f, knife ? 1.02f : 1.25f, 0.16f), V(-0.27f, knife ? 0.98f : 1.24f, 0.06f), V(-0.18f, 1.18f, 0.42f), V(-0.02f, knife ? 1.22f : 1.40f, 0.72f), V(-0.01f, knife ? 1.22f : 1.40f, 0.70f), V(-0.10f, 1.22f, 0.46f), V(-0.15f, knife ? 1.10f : 1.30f, 0.36f)), V(0.8f, -0.7f, -0.6f));
            right.Axis = At(i, V(0.15f, 0.45f, 0.9f), V(0.1f, 0.2f, 1), V(0.1f, 0.05f, 1), V(0.05f, 0.05f, 1), V(0, 0.1f, 1), V(0, 0.1f, 1), V(0.1f, 0.25f, 1), V(0.15f, 0.4f, 0.9f));
            right.Face = V(0, -1, 0);
        }

        if (k.Right is Thing.Spear or Thing.Fork && !shield) return;
        if (shield)
        {
            // Up in front while the arm behind it winds up, aside when the blow goes in.
            left = o.ReachTo(0, At(i, V(0.17f, 1.14f, 0.42f), V(0.13f, 1.22f, 0.46f), V(0.10f, 1.26f, 0.46f), V(0.18f, 1.20f, 0.42f), V(0.32f, 1.08f, 0.26f), V(0.34f, 1.06f, 0.22f), V(0.26f, 1.10f, 0.32f), V(0.19f, 1.13f, 0.40f)), V(0.9f, -0.7f, -0.4f));
            left.Axis = V(0, 1, At(i, -0.05f, -0.12f, -0.16f, -0.10f, 0, 0, 0, -0.03f));
            left.Face = At(i, V(0.30f, 0, 1), V(0.10f, 0, 1), V(0.05f, 0, 1), V(0.35f, 0, 1), V(0.75f, 0, 0.7f), V(0.80f, 0, 0.65f), V(0.60f, 0, 0.8f), V(0.38f, 0, 1));
        }
        else if (k.Left == Thing.Banner)
        {
            left = o.ReachTo(0, V(0.34f, 1.14f, 0.12f), V(0.8f, -0.6f, -0.6f));
            left.Axis = V(0.10f, 1, -0.05f);
            left.Below = 1.12f;
        }
        else if (k.Right == Thing.Sword && k.Role is Role.Captain or Role.Noble or Role.Sergeant && way != 1)
        {
            // Both hands on the hilt.
            left = o.ReachTo(0, right.Hand - Vector3.Normalize(right.Axis) * 0.10f, V(0.9f, -0.7f, -0.3f));
            left.Fingers = V(-0.8f, 0.2f, 0.2f);
        }
        else
            // A fist to guard the chin.
            o.ReachTo(0, At(i, V(0.12f, 1.36f, 0.40f), V(0.08f, 1.34f, 0.46f), V(0.06f, 1.34f, 0.48f), V(0.12f, 1.36f, 0.40f), V(0.18f, 1.30f, 0.26f), V(0.19f, 1.30f, 0.26f), V(0.16f, 1.34f, 0.33f), V(0.13f, 1.36f, 0.38f)), V(0.8f, -0.9f, -0.2f));
    }

    private static void Shoot(Pose o, int i)
    {
        // Side on to what is shot at, the left arm out to it.
        float draw = At(i, 0, 0.10f, 0.55f, 1, 1, 0, 0, 0);
        o.Hip = V(0, 0.872f, 0);
        o.Turn = V(0, -1.20f, 0);
        o.Plant(0, 0.02f, 0.21f, 0);
        o.Plant(1, 0.02f, -0.21f, 0);
        for (int l = 0; l < 2; l++)
        {
            Matrix4x4 aside = Matrix4x4.CreateRotationY(-1.15f);
            Pose.Leg leg = o.Legs[l];
            leg.Toe = Vector3.TransformNormal(leg.Toe, aside);
            leg.Bend = Vector3.TransformNormal(leg.Bend, aside);
            Vector3 under = V(leg.Ankle.X, 0, l == 0 ? 0.21f : -0.21f);
            leg.Ankle = under + V(0, Pose.AnkleHeight, 0);
        }
        o.Back = V(0, -0.16f + 0.05f * draw, 0.03f * draw);
        o.Head = V(0.02f, 1.12f - 0.05f * draw, At(i, 0, 0.02f, 0.05f, 0.08f, 0.08f, 0.02f, 0, 0));
        float lift = At(i, 0.10f, 0.35f, 0.85f, 1, 1, 1, 0.75f, 0.30f);
        Vector3 bow = V(0.02f, 1.06f + 0.34f * lift, 0.62f + 0.10f * lift);
        Pose.Arm left = o.ReachTo(0, bow, V(0.5f, -0.8f, 0));
        left.Bend = V(-0.35f, -1, 0);
        left.Axis = Vector3.Normalize(V(-0.10f, 1, At(i, 0.35f, 0.22f, 0.06f, 0.02f, 0.02f, 0.14f, 0.20f, 0.40f)));
        left.Face = V(0, 0, 1);
        o.Draw = 0.56f * draw;
        o.Arrow = At(i, 1, 1, 1, 1, 1, 0.01f, 0.01f, 0.6f);
        // Back to the cheek; when it is gone the hand flies on past the ear, and then goes for the next.
        Vector3 brace = bow + V(0, 0, -0.17f);
        Vector3 hand = At(i, brace, bow + V(0, 0, -0.22f), bow + V(-0.01f, 0.0f, -0.48f), bow + V(-0.01f, 0.01f, -0.73f), bow + V(-0.01f, 0.01f, -0.73f),
                          V(-0.05f, 1.42f, -0.20f), V(-0.02f, 1.02f, -0.27f), V(0.0f, 1.12f, 0.12f));
        Pose.Arm right = o.ReachTo(1, hand, V(0, 0, 0));
        right.Bend = V(-0.45f, i is 6 ? 0.2f : -0.15f, -1);
        right.Fingers = V(0, 0.05f, 1);
        o.Breath = draw;
    }

    private static void Shove(Pose o, int i)
    {
        float push = At(i, 0.1f, 0, -0.25f, 0.55f, 1, 0.95f, 0.55f, 0.25f), step = At(i, 0, 0, 0.12f, 0.34f, 0.36f, 0.36f, 0.22f, 0.05f);
        o.Hip = V(0, 0.862f - 0.05f * MathF.Max(0, push), 0.24f * step / 0.36f * MathF.Max(0.2f, push));
        o.Turn = V(0.10f * push, 0, 0);
        o.Back = V(0.04f + 0.24f * push, 0, 0);
        o.Head = V(-0.10f * push - 0.02f, 0, 0);
        o.Plant(0, 0.11f, -0.10f, 0.30f, -0.35f * MathF.Max(0, push));
        o.Plant(1, 0.10f, step, 0.08f, 0, i is 2 or 6 or 7 ? 0.06f : 0);
        for (int k = 0; k < 2; k++)
        {
            Pose.Arm arm = o.Reach(k, 0.15f, 0.33f + 0.06f * MathF.Max(0, push), 0.23f + 0.27f * MathF.Max(-0.3f, push), V(0.8f, -0.9f, -0.4f));
            arm.Fingers = V(0, 1, 0.25f);
            arm.Open = true;
        }
    }

    private static void Cower(Pose o, float p, int i)
    {
        float shake = i % 2 == 0 ? 0.006f : -0.006f, w = Sin(p);
        // Down on the balls of the feet, small as can be, arms over the head.
        o.Hip = V(shake, 0.335f + 0.008f * w, -0.16f);
        o.Turn = V(0.42f, 0, 0);
        o.Back = V(0.52f + 0.02f * w, 0.02f * w, 0);
        o.Head = V(0.30f + 0.03f * w, 0.10f * w, 0);
        o.Plant(0, 0.12f, 0.07f, 0.15f, -0.45f);
        o.Plant(1, 0.12f, -0.02f, 0.15f, -0.55f);
        o.Legs[0].Bend = V(0.22f, 0.25f, 1);
        o.Legs[1].Bend = V(-0.22f, 0.25f, 1);
        for (int k = 0; k < 2; k++)
        {
            Pose.Arm arm = o.Reach(k, 0.045f, 0.835f - 0.01f * k, -0.01f + shake, V(1, 0.25f, 0.95f));
            arm.Fingers = V(k == 0 ? -0.8f : 0.8f, 0.1f, -0.5f);
            arm.Open = true;
        }
    }

    /// <summary>Struck down: onto the back, onto the face, or crumpled to one side. Pose 7 is how they stay.</summary>
    private static void Fall(Pose o, Dress k, int i)
    {
        int way = k.Look % 3;
        Pose.Leg l = o.Legs[0], r = o.Legs[1];
        o.Breath = At(i, 0.5f, 1, 0.6f, 0.4f, 0.2f, 0, 0, 0);
        Pose.Arm la = o.Arms[0], ra = o.Arms[1];
        switch (way)
        {
            case 0:
                o.Hip = At(i, V(0, 0.880f, 0), V(0, 0.865f, -0.05f), V(0.01f, 0.76f, -0.17f), V(0.02f, 0.55f, -0.31f), V(0.03f, 0.30f, -0.42f), V(0.03f, 0.135f, -0.47f), V(0.03f, 0.125f, -0.47f), V(0.03f, 0.115f, -0.47f));
                o.Turn = V(At(i, 0, -0.12f, -0.35f, -0.62f, -0.98f, -1.36f, -1.50f, -1.55f), 0.05f, 0);
                o.Back = V(At(i, 0, -0.22f, -0.12f, 0.10f, 0.22f, 0.10f, 0.0f, 0.0f), At(i, 0, -0.25f, -0.25f, -0.20f, -0.12f, -0.06f, 0, 0), 0);
                o.Head = V(At(i, 0, -0.30f, 0.05f, 0.35f, 0.45f, 0.10f, 0.12f, -0.05f), At(i, 0, 0, 0.1f, 0.2f, 0.3f, 0.45f, 0.65f, 0.75f), 0);
                o.Plant(0, 0.13f, At(i, 0.04f, 0.06f, 0.06f, 0.06f, 0.10f, 0.22f, 0.31f, 0.32f), 0.45f, At(i, 0, 0, 0.1f, 0.2f, 0.4f, 0.7f, 0.95f, 1.15f), 0);
                o.Plant(1, 0.13f, At(i, -0.04f, -0.12f, -0.14f, -0.06f, 0, 0.0f, -0.01f, -0.01f), 0.3f, 0, At(i, 0, 0.03f, 0, 0, 0, 0, 0, 0));
                l.Bend = V(0.4f, 0.6f, 1);
                r.Bend = At(i, V(-0.1f, 0, 1), V(-0.1f, 0, 1), V(-0.2f, 0.2f, 1), V(-0.3f, 0.6f, 1), V(-0.4f, 1, 0.6f), V(-0.6f, 1, 0.4f), V(-1, 0.65f, 0.3f), V(-1, 0.42f, 0.3f));
                o.ReachTo(0, At(i, V(0.24f, 0.84f, 0.05f), V(0.46f, 1.18f, 0.22f), V(0.58f, 1.22f, 0.10f), V(0.60f, 0.95f, -0.25f), V(0.60f, 0.55f, -0.60f), V(0.62f, 0.12f, -0.85f), V(0.63f, 0.06f, -0.92f), V(0.63f, 0.045f, -0.92f)), V(0.2f, 0.4f, -1));
                o.ReachTo(1, At(i, V(-0.26f, 0.84f, 0.08f), V(-0.42f, 1.10f, 0.34f), V(-0.50f, 1.15f, 0.20f), V(-0.52f, 0.85f, -0.10f), V(-0.48f, 0.50f, -0.42f), V(-0.42f, 0.14f, -0.62f), V(-0.42f, 0.05f, -0.62f), V(-0.42f, 0.045f, -0.62f)), V(1, 0.2f, -0.6f));
                break;
            case 1:
                o.Hip = At(i, V(0, 0.880f, 0), V(0, 0.84f, 0.04f), V(0, 0.68f, 0.04f), V(0, 0.48f, 0.06f), V(0, 0.42f, 0.10f), V(0, 0.26f, 0.12f), V(0, 0.145f, 0.10f), V(0, 0.130f, 0.10f));
                o.Turn = V(At(i, 0, 0.05f, -0.10f, 0.05f, 0.40f, 1.05f, 1.46f, 1.52f), 0, At(i, 0, 0, 0.03f, 0.06f, 0.08f, 0.05f, 0, 0));
                o.Back = V(At(i, 0, 0.32f, 0.38f, 0.30f, 0.34f, 0.10f, -0.06f, 0.0f), 0, 0);
                o.Head = V(At(i, 0, 0.1f, 0.30f, 0.45f, 0.30f, -0.25f, -0.10f, -0.05f), At(i, 0, 0, 0, 0.1f, 0.25f, 0.6f, 1.0f, 1.15f), 0);
                for (int j = 0; j < 2; j++)
                {
                    float s = j == 0 ? 1 : -1;
                    float back = At(i, 0.03f * s, 0.03f * s, -0.10f, -0.30f, -0.32f, -0.52f, -0.70f, -0.72f + 0.04f * s);
                    if (i < 3) o.Plant(j, 0.11f, back, 0.2f, At(i, 0, 0, -0.5f, 0, 0, 0, 0, 0));
                    else o.Rest(j, V(s * At(i, 0, 0, 0, 0.11f, 0.11f, 0.13f, 0.16f, 0.17f), 0.06f, back), V(s * 0.25f, -0.5f, 1), V(s * 0.35f, -0.15f, -1), V(0, -1, 0.1f));
                }
                o.ReachTo(0, At(i, V(0.24f, 0.84f, 0.05f), V(0.10f, 1.05f, 0.30f), V(0.10f, 0.92f, 0.34f), V(0.16f, 0.72f, 0.42f), V(0.26f, 0.45f, 0.62f), V(0.34f, 0.16f, 0.80f), V(0.36f, 0.06f, 0.86f), V(0.36f, 0.045f, 0.86f)), V(1, -0.1f, -0.7f));
                o.ReachTo(1, At(i, V(-0.26f, 0.84f, 0.08f), V(-0.34f, 1.00f, 0.25f), V(-0.36f, 0.85f, 0.28f), V(-0.36f, 0.62f, 0.35f), V(-0.36f, 0.40f, 0.52f), V(-0.40f, 0.16f, 0.34f), V(-0.42f, 0.06f, 0.24f), V(-0.42f, 0.045f, 0.22f)), V(1, 0.2f, 0.5f));
                break;
            default:
                o.Hip = At(i, V(0, 0.880f, 0), V(0.03f, 0.85f, -0.02f), V(0.08f, 0.70f, -0.03f), V(0.14f, 0.48f, -0.04f), V(0.20f, 0.28f, -0.04f), V(0.24f, 0.165f, -0.03f), V(0.24f, 0.155f, -0.02f), V(0.24f, 0.150f, -0.02f));
                o.Turn = V(At(i, 0, 0.10f, 0.20f, 0.20f, 0.10f, 0, -0.05f, -0.05f), 0, At(i, 0, -0.05f, -0.22f, -0.50f, -0.95f, -1.35f, -1.46f, -1.48f));
                o.Back = V(At(i, 0, 0.25f, 0.40f, 0.45f, 0.38f, 0.28f, 0.25f, 0.25f), 0, At(i, 0, 0.12f, 0.10f, 0.05f, 0.10f, -0.05f, -0.05f, -0.08f));
                o.Head = V(At(i, 0, 0.1f, 0.30f, 0.30f, 0.25f, 0.20f, 0.15f, 0.18f), 0, At(i, 0, 0.1f, 0.1f, 0.0f, 0.25f, 0.10f, -0.16f, -0.18f));
                o.Plant(0, 0.12f, 0.02f, 0.3f, 0);
                o.Plant(1, 0.12f, -0.03f, 0.3f, At(i, 0, 0, -0.3f, 0, 0, 0, 0, 0));
                if (i >= 3)
                {
                    o.Rest(0, At(i, default, default, default, V(0.10f, 0.08f, -0.10f), V(0.02f, 0.07f, -0.10f), V(-0.22f, 0.06f, -0.20f), V(-0.32f, 0.05f, -0.24f), V(-0.33f, 0.05f, -0.24f)), At(i, V(0, 0, 1), V(0, 0, 1), V(0, 0, 1), V(0.4f, 0.1f, 1), V(0.3f, 0.1f, 1), V(0.1f, 0.05f, 1), V(0, 0.05f, 1), V(0, 0.05f, 1)), At(i, V(0, 0, 1), V(0, 0, 1), V(0, 0, 1), V(0, 0, 1), V(-0.4f, 0, 1), V(-0.8f, 0, 0.6f), V(-0.9f, 0, 0.4f), V(-0.9f, 0, 0.4f)), At(i, V(0, 1, 0), V(0, 1, 0), V(0, 1, 0), V(0, 1, 0), V(0.6f, 1, 0), V(0.4f, 0.4f, 0.8f), V(0.4f, 0.1f, 0.9f), V(0.4f, 0.1f, 0.9f)));
                    o.Rest(1, At(i, default, default, default, V(-0.13f, 0.08f, -0.12f), V(-0.20f, 0.08f, -0.02f), V(-0.40f, 0.10f, 0.04f), V(-0.45f, 0.09f, 0.06f), V(-0.46f, 0.085f, 0.06f)), V(0, 0.15f, 1), At(i, V(0, 0, 1), V(0, 0, 1), V(0, 0, 1), V(0, 0, 1), V(-0.4f, 0, 1), V(-0.8f, 0, 0.6f), V(-0.9f, 0, 0.4f), V(-0.9f, 0, 0.4f)), At(i, V(0, 1, 0), V(0, 1, 0), V(0, 1, 0), V(0, 1, 0), V(0.6f, 1, 0), V(0.4f, 0.4f, 0.8f), V(0.4f, 0.1f, 0.9f), V(0.4f, 0.1f, 0.9f)));
                }
                o.ReachTo(0, At(i, V(0.24f, 0.84f, 0.05f), V(0.14f, 1.05f, 0.22f), V(0.20f, 0.95f, 0.26f), V(0.46f, 0.62f, 0.24f), V(0.72f, 0.28f, 0.26f), V(0.90f, 0.08f, 0.30f), V(0.92f, 0.05f, 0.32f), V(0.92f, 0.045f, 0.32f)), V(0.4f, -0.3f, 1));
                o.ReachTo(1, At(i, V(-0.26f, 0.84f, 0.08f), V(0.0f, 1.08f, 0.25f), V(0.02f, 0.95f, 0.28f), V(0.14f, 0.78f, 0.34f), V(0.38f, 0.50f, 0.40f), V(0.55f, 0.18f, 0.42f), V(0.56f, 0.06f, 0.40f), V(0.56f, 0.05f, 0.40f)), V(-0.4f, 0.5f, 0.7f));
                break;
        }
        // What was in the hand is let go of at the second pose and is down before they are.
        for (int j = 0; j < 2; j++)
        {
            Thing t = j == 0 ? k.Left : k.Right;
            if (t == Thing.None) continue;
            float s = j == 0 ? 1 : -1, down = At(i, 0, 0.05f, 0.35f, 0.80f, 1, 1, 1, 1);
            Pose.Arm arm = o.Arms[j];
            Vector3 along = way == 1 ? V(s * -0.25f, 0, 1) : V(s * 0.45f, 0, -1);
            var lies = way switch { 0 => V(s * 0.72f, 0, -0.55f), 1 => V(s * 0.62f, 0, 0.45f), _ => V(j == 0 ? 0.72f : -0.45f, 0, j == 0 ? -0.45f : 0.45f) };
            if (t == Thing.Shield) lies += V(0, 0, way == 1 ? 0.15f : 0.2f);
            along = Vector3.Normalize(along);
            Vector3 stood = Stands(t) ? V(s * 0.02f, 1, 0.05f) : t == Thing.Shield ? V(0, 1, 0) : t == Thing.Bow ? V(0, 1, 0.2f) : V(0, 0.25f, 1);
            Vector3 stoodFace = t == Thing.Shield ? V(s, 0, 0.4f) : t == Thing.Sword ? V(0, -1, 0.2f) : V(0, 0, 1);
            Vector3 from = arm.Hand - (Stands(t) ? Vector3.Normalize(stood) * 1.0f : default);
            if (i == 0 && Stands(t)) from.Y = MathF.Max(from.Y, 0.0f);
            Lay(arm, t, lies, along);
            arm.Put = Vector3.Lerp(from, arm.Put!.Value, down);
            arm.Axis = Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(stood), along, down));
            arm.Face = Vector3.Normalize(Vector3.Lerp(stoodFace, arm.Face, down) + V(0.001f, 0.001f, 0));
        }
    }
}
