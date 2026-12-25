using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The bones of a mammal, and how a pose of them carries the hide.</summary>
internal static partial class Mammals
{
    /// <summary>Rows of bones. The spine runs from the rump forward, legs from the hip or shoulder down, the rest outward.</summary>
    private enum Row : byte { Spine, Neck, Head, Tail, HindLeft, HindRight, ForeLeft, ForeRight, EarLeft, EarRight, Snout }

    private const int Rows = 11;

    /// <summary>Joints of the standing animal, row by row; a row it does not have is null.</summary>
    private sealed class Rig
    {
        public readonly Vector3[]?[] Rest = new Vector3[]?[Rows];

        /// <summary>Place on the spine at a distance ahead.</summary>
        public float OnSpine(float z)
        {
            Vector3[] j = Rest[(int)Row.Spine]!;
            int i = 0;
            while (i + 2 < j.Length && j[i + 1].Z < z) i++;
            return i + Math.Clamp((z - j[i].Z) / (j[i + 1].Z - j[i].Z), 0, 1);
        }
    }

    /// <summary>Joints in a pose, and the turn of each bone since the animal stood square.</summary>
    private sealed class Posed(Rig rig)
    {
        public readonly Vector3[]?[] At = new Vector3[]?[Rows];
        public readonly Quaternion[]?[] Turn = new Quaternion[]?[Rows];
        /// <summary>The turn of whatever a row grows out of.</summary>
        public readonly Quaternion[] Root = new Quaternion[Rows];

        /// <summary>How much of a bone, from the joint on, shares in the bend there.</summary>
        private static float Soft(int row) => (Row)row switch
        {
            Row.HindLeft or Row.HindRight or Row.ForeLeft or Row.ForeRight => 0.34f,
            Row.Head or Row.EarLeft or Row.EarRight => 0.10f,
            _ => 0.5f
        };

        /// <summary>
        /// Where a point of the hide goes. Next to a joint it turns by something between the two bones, about the joint
        /// itself, so that a bent knee keeps its thickness.
        /// </summary>
        public Vector3 Carry(int row, float at, Vector3 p, out Quaternion turn, bool stiff = false)
        {
            Vector3[] rest = rig.Rest[row]!, now = At[row]!;
            Quaternion[] turns = Turn[row]!;
            int i = Math.Clamp((int)at, 0, rest.Length - 2);
            float t = Math.Clamp(at - i, 0, 1), soft = Soft(row);
            turn = turns[i];
            if (t < soft)
            {
                float w = t / soft;
                turn = Quaternion.Slerp(i > 0 ? turns[i - 1] : Root[row], turn, i > 0 ? 0.5f + 0.5f * Ease(w) : w * (2 - w));
            }
            else if (t > 1 - soft && i + 1 < turns.Length)
            {
                float w = (1 - t) / soft;
                turn = Quaternion.Slerp(turns[i + 1], turn, 0.5f + 0.5f * Ease(w));
            }
            Vector3 there = Vector3.Lerp(now[i] + Vector3.Transform(p - rest[i], turn), now[i + 1] + Vector3.Transform(p - rest[i + 1], turn), t);
            int near = t < 0.5f ? i : i + 1;
            if (!stiff && row != (int)Row.Spine && near > 0 && near + 1 < now.Length && MathF.Abs(at - near) > 0.005f)
            {
                // In the crook of a sharp bend the hide of one bone stops at that of the other.
                Vector3 middle = Vector3.Normalize(Vector3.Normalize(now[near] - now[near - 1]) + Vector3.Normalize(now[near + 1] - now[near]));
                float past = Vector3.Dot(there - now[near], middle);
                if (at < near ? past > 0 : past < 0) there -= middle * past;
            }
            return there;
        }

        /// <summary>Lays a row out from where its root is, each bone with a turn of its own.</summary>
        public void Lay(Row row, Vector3 root, Quaternion under, Func<int, Quaternion> turn)
        {
            Vector3[] rest = rig.Rest[(int)row]!;
            var at = new Vector3[rest.Length];
            var turns = new Quaternion[rest.Length - 1];
            at[0] = root;
            for (int i = 0; i + 1 < rest.Length; i++)
            {
                turns[i] = turn(i);
                at[i + 1] = at[i] + Vector3.Transform(rest[i + 1] - rest[i], turns[i]);
            }
            (At[(int)row], Turn[(int)row], Root[(int)row]) = (at, turns, under);
        }

        /// <summary>Puts the joints of a row at given places; the turns follow from them.</summary>
        public void Put(Row row, Vector3[] joints, Quaternion under)
        {
            Vector3[] rest = rig.Rest[(int)row]!;
            var turns = new Quaternion[rest.Length - 1];
            for (int i = 0; i < turns.Length; i++) turns[i] = Between(rest[i + 1] - rest[i], joints[i + 1] - joints[i]);
            (At[(int)row], Turn[(int)row], Root[(int)row]) = (joints, turns, under);
        }

        /// <summary>
        /// A corner with all the rows that have a share in it. Turns and ways are mixed as dual quaternions: the mean of two
        /// places would fall in towards the bend, and leave a neck that goes down with a dent at the withers.
        /// </summary>
        public Corner Move(in Corner c)
        {
            Vector3 p = Carry(c.Bones, c.At, c.P, out Quaternion first, c.Stiff);
            Corner moved = c;
            if (c.SecondShare <= 0 && c.ThirdShare <= 0)
            {
                moved.P = p;
                moved.N = Vector3.Transform(c.N, first);
                return moved;
            }
            var turn = default(Quaternion);
            var way = default(Quaternion);
            void Mix(Vector3 to, Quaternion q, float share, Vector3 from)
            {
                if (Quaternion.Dot(q, first) < 0) q = -q;
                turn += q * share;
                way += new Quaternion(to - Vector3.Transform(from, q), 0) * q * share;
            }
            Mix(p, first, 1 - c.SecondShare - c.ThirdShare, c.P);
            if (c.SecondShare > 0) Mix(Carry(c.Second, c.SecondAt, c.P, out Quaternion second, c.Stiff), second, c.SecondShare, c.P);
            if (c.ThirdShare > 0) Mix(Carry(c.Third, c.ThirdAt, c.P, out Quaternion third, c.Stiff), third, c.ThirdShare, c.P);
            float size = 1 / turn.Length();
            turn *= size;
            Quaternion gone = way * size * Quaternion.Conjugate(turn);
            moved.P = Vector3.Transform(c.P, turn) + new Vector3(gone.X, gone.Y, gone.Z);
            moved.N = Vector3.Transform(c.N, turn);
            return moved;
        }
    }

    /// <summary>Nose up for a positive angle; what hangs down swings ahead.</summary>
    private static Quaternion Nod(float angle) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle);

    /// <summary>To the left for a positive angle.</summary>
    private static Quaternion Look(float angle) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);

    /// <summary>The turn from one direction to another without a roll about it.</summary>
    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        static Quaternion Frame(Vector3 along)
        {
            along = Vector3.Normalize(along);
            Vector3 side = Vector3.Normalize(Vector3.UnitX - along * along.X), up = Vector3.Cross(along, side);
            return Quaternion.CreateFromRotationMatrix(new Matrix4x4(side.X, side.Y, side.Z, 0, up.X, up.Y, up.Z, 0,
                                                                     along.X, along.Y, along.Z, 0, 0, 0, 0, 1));
        }
        return Quaternion.Normalize(Frame(to) * Quaternion.Conjugate(Frame(from)));
    }

    // ---- what a body does ----

    /// <summary>How it goes when it goes fast.</summary>
    private enum Pace : byte
    {
        /// <summary>Horses, deer: one leap to a stride, with the legs gathered under the body.</summary>
        Gallop,
        /// <summary>Dogs and cats: two leaps, one stretched and one gathered, and the back bends with them.</summary>
        Sprint,
        /// <summary>Hares: both hind feet land together, ahead of where the fore feet were.</summary>
        Bound,
        Trot,
        /// <summary>Camels: both legs of a side at once.</summary>
        Amble,
        /// <summary>Elephants never leave the ground.</summary>
        Rush
    }

    /// <summary>The timing of a gait. Feet are left hind, right hind, left fore, right fore, and all of it in eighths.</summary>
    private readonly record struct Beat(float HindLeft, float HindRight, float ForeLeft, float ForeRight, float Down);

    private static Beat BeatOf(Form f, bool run, bool twice)
    {
        // A young one takes two steps to its mother's one, and so has only four poses for each.
        if (twice) return run ? new(0, 0, 0.5f, 0.5f, 0.25f) : f.Hops ? new(0, 0, 0.5f, 0.5f, 0.5f) : new(0, 0.5f, 0.5f, 0, 0.5f);
        if (!run) return f.Hops ? new(0, 0, 0.5f, 0.625f, 0.375f) : new(0, 0.5f, 0.25f, 0.75f, f.Heavy ? 0.75f : 0.625f);
        return f.Pace switch
        {
            Pace.Gallop => new(0, 0.125f, 0.375f, 0.5f, f.Airy ? 0.125f : 0.25f),
            Pace.Sprint => new(0, 0.125f, 0.625f, 0.5f, f.Airy ? 0.125f : 0.25f),
            Pace.Bound => new(0, 0, 0.5f, 0.625f, f.Airy ? 0.125f : 0.25f),
            Pace.Trot => new(0, 0.5f, 0.5f, 0, 0.375f),
            Pace.Amble => new(0, 0.5f, 0, 0.5f, 0.375f),
            _ => new(0, 0.5f, 0.25f, 0.75f, 0.5f)
        };
    }

    private static float Wave(float phase) => MathF.Cos(MathF.Tau * phase);
    private static float Ease(float t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);

    /// <summary>Sets the bones for a motion.</summary>
    private static Posed Take(Model model, Motion motion, float phase, float stride, bool twice)
    {
        Form f = model.Form;
        Rig rig = model.Rig;
        float h = f.Size;
        var posed = new Posed(rig);
        bool run = motion == Motion.Run, walk = motion == Motion.Walk, swim = motion == Motion.Swim, goes = run || walk || swim;
        if (goes && twice)
        {
            phase = phase * 2 % 1;
            stride /= 2;
        }

        // ---- the back ----
        float bob = 0, pitch = 0, flex = 0;
        if (walk && f.Hops)
        {
            bob = 0.03f * Wave(phase - 0.9f);
            flex = 0.5f * f.Flex * Wave(phase - 0.94f);
        }
        else if (walk) bob = 0.008f * Wave(2 * (phase - 3 / 16f));
        else if (run)
            switch (f.Pace)
            {
                case Pace.Gallop:
                    bob = 0.032f * Wave(phase - 0.875f);
                    pitch = 0.075f * Wave(phase - 0.06f);
                    flex = f.Flex * Wave(phase - 0.9f);
                    break;
                case Pace.Sprint:
                case Pace.Bound:
                    bob = 0.03f * Wave(2 * (phase - 0.93f)) + 0.015f * Wave(phase - 0.93f);
                    pitch = 0.10f * Wave(phase - 0.12f);
                    flex = f.Flex * Wave(phase - 0.94f);
                    break;
                case Pace.Rush: bob = 0.008f * Wave(2 * (phase - 0.2f)); break;
                default: bob = -0.018f * Wave(2 * (phase - 3 / 16f)) - 0.012f; break;
            }
        else if (motion == Motion.Stand) bob = 0.0025f * Wave(phase);
        if (swim) pitch = 0.05f;

        float drop = 0;
        if (motion == Motion.Lie) drop = f.LieDrop * h;
        if (swim) drop = f.Float * h;
        float crouch = 0;

        void Spine()
        {
            Vector3[] j = rig.Rest[(int)Row.Spine]!;
            float b = pitch - crouch;
            float[] share = [1, 0.75f, 0, -0.5f, -0.6f];
            var turns = new Quaternion[5];
            for (int i = 0; i < 5; i++) turns[i] = Nod(b + flex * share[i]);
            var at = new Vector3[6];
            // Turned about a point over the hind feet when the front goes down, else about the middle.
            Vector3 centre = crouch > 0 ? j[1] : (j[2] + j[3]) / 2;
            Vector3 now = centre + new Vector3(0, (bob + 0.10f * MathF.Max(0, flex)) * h - drop + 0.0025f * h * (goes ? 0 : 1), 0);
            at[2] = now + Vector3.Transform(j[2] - centre, turns[2]);
            at[3] = now + Vector3.Transform(j[3] - centre, turns[2]);
            for (int i = 3; i < 5; i++) at[i + 1] = at[i] + Vector3.Transform(j[i + 1] - j[i], turns[i]);
            for (int i = 2; i > 0; i--) at[i - 1] = at[i] + Vector3.Transform(j[i - 1] - j[i], turns[i - 1]);
            (posed.At[0], posed.Turn[0], posed.Root[0]) = (at, turns, turns[0]);
        }

        Vector3 OnSpine(Vector3 p, out Quaternion q) => posed.Carry(0, rig.OnSpine(p.Z), p, out q);

        // ---- neck and head ----
        float bow = 0, headTurn = 0, look = 0;
        void Head()
        {
            Vector3[] neck = rig.Rest[(int)Row.Neck]!, head = rig.Rest[(int)Row.Head]!;
            Vector3 root = OnSpine(neck[0], out Quaternion under);
            int bones = neck.Length - 1;
            float body = pitch - crouch + flex * -0.5f;
            posed.Lay(Row.Neck, root, under, i =>
            {
                float t = (i + 1f) / bones;
                return Look(look * 0.55f * t) * Nod(body * (1 - t) * 0.6f + bow * MathF.Pow(t, motion == Motion.Feed ? 0.28f : f.Root));
            });
            Vector3 poll = posed.Carry((int)Row.Neck, bones, head[0], out Quaternion top);
            Quaternion skull = Look(look) * Nod(headTurn);
            posed.Lay(Row.Head, poll, top, _ => skull);
        }

        float NoseHeight()
        {
            Spine();
            Head();
            Vector3[] j = posed.At[(int)Row.Head]!;
            return j[1].Y + Vector3.Transform(new Vector3(0, -f.Chin * h, 0), posed.Turn[(int)Row.Head]![0]).Y;
        }

        switch (motion)
        {
            case Motion.Stand:
                look = 0.42f * MathF.Sin(MathF.Tau * phase) * f.Curious;
                bow = 0.03f * Wave(phase * 2) * f.Curious;
                headTurn = 0.04f * Wave(phase + 0.1f);
                break;
            case Motion.Lie:
                look = 0.35f * MathF.Sin(MathF.Tau * phase) * f.Curious;
                bow = f.LieBow + 0.02f * Wave(phase);
                headTurn = f.LieBow * 0.5f + 0.03f * Wave(phase + 0.2f);
                break;
            case Motion.Walk:
                bow = f.WalkBow + 0.045f * Wave(2 * (phase - 0.08f));
                headTurn = f.WalkBow * 0.5f + 0.02f * Wave(2 * (phase - 0.2f));
                look = 0.02f * MathF.Sin(MathF.Tau * phase);
                break;
            case Motion.Run:
                bow = f.RunBow + 0.06f * Wave(phase - 0.55f);
                headTurn = f.RunHead + 0.04f * Wave(phase - 0.6f);
                break;
            case Motion.Swim:
                bow = f.SwimBow + 0.02f * Wave(phase * 2);
                headTurn = f.SwimHead + 0.02f * Wave(phase * 2 + 0.2f);
                break;
            case Motion.Feed when f.Browses:
                bow = 0.10f + 0.03f * Wave(phase);
                headTurn = 0.30f + 0.06f * Wave(phase * 2);
                look = 0.10f * MathF.Sin(MathF.Tau * phase);
                break;
            case Motion.Feed when rig.Rest[(int)Row.Snout] is not null:
                bow = -0.05f;
                headTurn = 0.05f * Wave(phase);
                break;
            case Motion.Feed:
            {
                // Down until the lips are at the ground; if the neck is too short for that, the fore legs give.
                float want = 0.012f * h;
                headTurn = -f.FeedHead;
                for (int step = 0; step < 14; step++, crouch = step * 0.03f)
                {
                    bow = -f.FeedMost;
                    if (NoseHeight() <= want || step == 13)
                    {
                        float low = -f.FeedMost, high = 0.6f;
                        for (int k = 0; k < 16; k++)
                        {
                            bow = (low + high) / 2;
                            if (NoseHeight() > want) high = bow;
                            else low = bow;
                        }
                        break;
                    }
                }
                // Cropping: small tugs, and a step to the side with the lips.
                float tug = f.Tears ? 0.05f * MathF.Max(0, Wave(2 * phase)) : 0.018f * MathF.Max(0, Wave(2 * phase));
                bow += tug;
                headTurn += tug * 0.6f;
                look = (f.Tears ? 0.10f : 0.16f) * MathF.Sin(MathF.Tau * phase);
                break;
            }
        }
        Spine();
        Head();

        // ---- ears, tail, snout ----
        for (int side = 0; side < 2; side++)
        {
            Row row = side == 0 ? Row.EarLeft : Row.EarRight;
            if (rig.Rest[(int)row] is not { } ear) continue;
            Vector3 root = posed.Carry((int)Row.Head, 0.2f, ear[0], out Quaternion skull);
            float flick = motion is Motion.Stand or Motion.Lie or Motion.Feed ? 0.22f * MathF.Pow(MathF.Max(0, Wave(phase - 0.2f - 0.45f * side)), 6) : 0;
            float back = run ? f.EarsBack : walk ? 0.06f * Wave(2 * phase) : 0, flap = f.EarFlap * Wave(phase + 0.02f * side) * (side == 0 ? 1 : -1);
            Quaternion turn = skull * Look(flap + (side == 0 ? flick : -flick)) * Nod(back);
            posed.Lay(row, root, skull, _ => turn);
        }

        if (rig.Rest[(int)Row.Tail] is { } tail)
        {
            Vector3 root = OnSpine(tail[0], out Quaternion rump);
            float lift = run ? f.TailRun : walk ? f.TailWalk : 0, swish = (run ? 0.10f : walk ? 0.12f : swim ? 0.2f : 0.16f) * f.TailSwing;
            int bones = tail.Length - 1;
            posed.Lay(Row.Tail, root, rump, i =>
            {
                float t = (i + 1f) / bones, late = phase - 0.16f * i;
                float up = lift * MathF.Min(1, 0.55f + 0.6f * t) + (run ? 0.10f * t * Wave(late - 0.2f) : 0) + (motion == Motion.Lie ? f.TailLie * (1 - 0.6f * t) : 0);
                // The tail points back, so that lifting it is a nod the other way.
                return Look(swish * t * MathF.Sin(MathF.Tau * late)) * Nod(-up + (pitch + flex) * 0.6f);
            });
        }

        if (rig.Rest[(int)Row.Snout] is { } snout)
        {
            Vector3 root = posed.Carry((int)Row.Head, 1, snout[0], out Quaternion skull);
            int bones = snout.Length - 1;
            float curl = motion == Motion.Feed ? MathF.Max(0, Wave(phase - 0.5f)) : 0;
            posed.Lay(Row.Snout, root, skull, i =>
            {
                float t = (i + 0.5f) / bones, late = phase - 0.12f * i;
                float a = (run ? 0.35f : 0.05f) * t * Wave(walk || run ? 2 * late : late);
                // To the ground, and up into the mouth.
                if (motion == Motion.Feed) a += -0.12f + (i < 2 ? 0.25f : -0.75f * MathF.Pow(t, 1.4f) * 3.2f) * curl;
                return Look(0.10f * t * MathF.Sin(MathF.Tau * late)) * Nod(a);
            });
        }

        // ---- legs ----
        for (int leg = 0; leg < 4; leg++)
        {
            bool hind = leg < 2, left = (leg & 1) == 0;
            Row row = (Row)((int)Row.HindLeft + leg);
            if (motion == Motion.Lie)
            {
                Fold(posed, rig, f, row, hind, left);
                continue;
            }
            float ahead = 0, lift = 0, tilt = 0;
            if (swim)
            {
                float p = phase - (hind == left ? 0 : 0.5f);
                ahead = 0.20f * h * Wave(p) + (hind ? -0.10f : 0.02f) * h;
                lift = h * (0.16f + 0.10f * MathF.Max(0, -MathF.Sin(MathF.Tau * p)));
                tilt = -0.7f - 0.4f * MathF.Sin(MathF.Tau * p);
                // Down with the body, which floats.
                lift -= drop;
            }
            else if (goes)
            {
                Beat beat = BeatOf(f, run, twice);
                float land = leg switch { 0 => beat.HindLeft, 1 => beat.HindRight, 2 => beat.ForeLeft, _ => beat.ForeRight };
                (ahead, lift, tilt) = Tread(phase - land, stride, beat.Down, run, f, hind);
                if (run && f.Pace is Pace.Sprint or Pace.Bound) ahead += (hind ? f.Hops ? -0.14f : 0.10f : 0.02f) * h;
            }
            else if (motion == Motion.Feed && crouch > 0 && !hind) ahead = (left ? 0.10f : -0.05f) * h * MathF.Min(1, crouch * 6);
            Reach(posed, rig, f, row, hind, ahead, lift, tilt, OnSpine);
        }
        return posed;
    }

    /// <summary>
    /// A foot along its stride. Down, it goes back at just the pace of the animal. In the air it trails on a little, comes
    /// ahead past where it is to land, and is drawn back to meet the ground.
    /// </summary>
    private static (float Ahead, float Lift, float Tilt) Tread(float phase, float stride, float down, bool run, Form f, bool hind)
    {
        phase -= MathF.Floor(phase + 1e-4f);
        float reach = stride * down / 2;
        if (phase <= down + 1e-4f)
        {
            float gone = phase / down;
            return (reach - stride * phase, 0, gone > 0.55f && !run ? -0.45f * f.ToeOff * (gone - 0.55f) / 0.45f : 0);
        }
        float s = (phase - down) / (1 - down), s2 = s * s, s3 = s2 * s;
        float slope = -stride * (1 - down) * (run ? 0.62f : 0.25f);
        float ahead = (2 * s3 - 3 * s2 + 1) * -reach + (s3 - 2 * s2 + s) * slope + (-2 * s3 + 3 * s2) * reach + (s3 - s2) * slope;
        float up = MathF.Sin(MathF.PI * MathF.Pow(s, 0.85f));
        float lift = (run ? (hind ? f.RunLift * 0.8f : f.RunLift) : f.WalkLift) * f.Size * up;
        float fold = (run ? 1.15f : 0.8f) * f.ToeOff;
        float tilt = -fold * MathF.Sin(MathF.PI * MathF.Pow(s, 0.7f)) * (1 - 0.45f * s) - 0.45f * f.ToeOff * MathF.Pow(1 - s, 3);
        return (ahead, lift, tilt);
    }

    /// <summary>Folds a leg between a shoulder or hip that goes with the back and a foot that is where it has to be.</summary>
    private static void Reach(Posed posed, Rig rig, Form f, Row row, bool hind, float ahead, float lift, float tilt,
                              Carrier onSpine)
    {
        Vector3[] rest = rig.Rest[(int)row]!;
        Vector3 root = onSpine(rest[0], out Quaternion under);
        Vector3 tip = rest[4] + new Vector3(0, lift, ahead), lower = tip + Limbs.Pitch(rest[3] - rest[4], tilt);
        static float Angle(Vector3 v) => MathF.Atan2(v.Z, -v.Y);
        Vector3 bone = rest[1] - rest[0], line0 = rest[3] - rest[0], line = lower - root;
        float first = Vector3.Distance(rest[1], rest[2]), second = Vector3.Distance(rest[2], rest[3]), longest = (first + second) * 0.999f;
        float shorter = MathF.Max(0, 1 - line.Length() / line0.Length());
        float turn = (Angle(line) - Angle(line0)) * f.Follow + (hind ? 1.5f : -1.3f) * shorter, most = Angle(line) - Angle(bone);
        // If the foot is out of reach, the upper bone goes towards it as far as it must.
        Vector3 Knee(float share) => root + Limbs.Pitch(bone, turn + (most - turn) * share);
        float low = 0, high = 1;
        if (Vector3.Distance(Knee(0), lower) > longest)
        {
            for (int i = 0; i < 12; i++)
            {
                float middle = (low + high) / 2;
                if (Vector3.Distance(Knee(middle), lower) > longest) low = middle;
                else high = middle;
            }
        }
        else high = 0;
        Vector3 upper = Knee(high), along = Vector3.Normalize(lower - upper);
        Vector3 joint = Limbs.Joint(upper, lower, first, second, Limbs.Pitch(along, hind ? -MathF.PI / 2 : MathF.PI / 2));
        posed.Put(row, [root, upper, joint, lower, tip], under);
    }

    private delegate Vector3 Carrier(Vector3 p, out Quaternion turn);

    /// <summary>
    /// A leg of an animal that lies on its breast: the hind ones folded beside it, the fore ones out in front, as a
    /// dog has them, or with the feet tucked back, as a cow has them.
    /// </summary>
    private static void Fold(Posed posed, Rig rig, Form f, Row row, bool hind, bool left)
    {
        Vector3[] j = rig.Rest[(int)row]!;
        float h = f.Size, side = left ? 1 : -1;
        Vector3 root = posed.Carry(0, rig.OnSpine(j[0].Z), j[0], out Quaternion under);
        float L(int i) => Vector3.Distance(j[i], j[i + 1]);
        // The next joint along: at a height, so far out, ahead or behind.
        Vector3 Next(Vector3 from, float length, float y, float x, float way)
        {
            float dy = Math.Clamp(y - from.Y, -length * 0.98f, length * 0.98f), dx = x - from.X;
            float dz = MathF.Sqrt(MathF.Max(0.0004f, length * length - dy * dy - dx * dx * 0.5f));
            return from + new Vector3(dx, dy, dz * way);
        }
        float thick = f.LieThick * h;
        if (hind)
        {
            float wide = MathF.Abs(j[1].X) + f.LieOut * h;
            Vector3 knee = Next(root, L(0), MathF.Max(thick * 2.6f, root.Y - L(0) * 0.35f), side * wide, 1);
            Vector3 hock = Next(knee, L(1), thick * 1.1f, side * (wide + 0.01f * h), -1);
            Vector3 lower = Next(hock, L(2), MathF.Max(0.5f * thick, f.Paws ? j[3].Y : thick * 0.6f), side * (wide + 0.02f * h), 1);
            posed.Put(row, [root, knee, hock, lower, Next(lower, L(3), f.Paws ? j[4].Y : thick * 0.5f, side * (wide + 0.02f * h), 1)], under);
        }
        else
        {
            float wide = MathF.Abs(j[1].X) + f.LieOut * 0.4f * h;
            Vector3 elbow = Next(root, L(0), thick * 1.3f, side * wide, -1);
            if (f.Paws)
            {
                Vector3 wrist = Next(elbow, L(1), thick * 1.0f, side * wide * 0.95f, 1);
                Vector3 lower = Next(wrist, L(2), j[3].Y, side * wide * 0.92f, 1);
                posed.Put(row, [root, elbow, wrist, lower, Next(lower, L(3), j[4].Y, side * wide * 0.92f, 1)], under);
            }
            else
            {
                Vector3 wrist = Next(elbow, L(1), thick * 2.4f, side * wide, 1);
                Vector3 lower = Next(wrist, L(2), thick * 0.8f, side * wide * 0.8f, -1);
                posed.Put(row, [root, elbow, wrist, lower, Next(lower, L(3), thick * 0.5f, side * wide * 0.75f, -1)], under);
            }
        }
    }
}
