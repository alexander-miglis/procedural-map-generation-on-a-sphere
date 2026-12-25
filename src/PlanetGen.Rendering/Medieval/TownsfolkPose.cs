// Only the parameters whose names do not say enough are described.
#pragma warning disable CS1573

using System.Numerics;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// How somebody 1.7 m tall holds themselves, by what matters to the eye: where the hips are and how the back
/// is bent, where the hands are and where the feet. Elbows and knees follow from those.
///
/// Angles are pitch (forward), yaw (to the left) and roll (to the right). Index 0 is the left side, which is
/// +X, and 1 the right. "Outward" is away from the middle on either side.
/// </summary>
internal sealed class Pose
{
    public const float Thigh = 0.43f, Shin = 0.42f, UpperArm = 0.28f, Forearm = 0.25f, AnkleHeight = 0.085f;

    /// <summary>Height of the neck above the hips, which the head turns about.</summary>
    public const float Neck = 0.555f;
    /// <summary>The legs begin inside the hips, a little above where the trunk is measured from.</summary>
    public const float Joint = 0.04f;
    /// <summary>Height the back bends at.</summary>
    private const float Waist = 0.12f;

    public sealed class Arm
    {
        /// <summary>Seen from the chest (metres above the hips, as when upright) or from the ground.</summary>
        public Vector3 Hand, Bend = new(0, -0.4f, -1);
        public bool InChest = true;
        /// <summary>Which way the fingers go; nothing to go on from the forearm.</summary>
        public Vector3? Fingers;
        public bool Open;
        /// <summary>Whatever is held: which way its far end is, which way it faces, and where it is if not in the hand.</summary>
        public Vector3 Axis = Vector3.UnitY, Face = Vector3.UnitZ;
        public Vector3? Put;
        public bool AxisInChest;
        /// <summary>How much of it is below the hand, for what is measured up from its foot.</summary>
        public float Below;
        /// <summary>Lifts the shoulder.</summary>
        public float Shrug;

        // Worked out.
        public Vector3 Shoulder, Elbow, Wrist, Hinge;
        public Matrix4x4 Held;
    }

    public sealed class Leg
    {
        public Vector3 Ankle, Bend = Vector3.UnitZ, Toe = Vector3.UnitZ, Up = Vector3.UnitY;
        // Worked out.
        public Vector3 Hip, Knee, Hinge;
    }

    public Vector3 Hip = new(0, 0.885f, 0), Turn, Back, Head;
    public readonly Arm[] Arms = [new(), new()];
    public readonly Leg[] Legs = [new(), new()];
    /// <summary>Air in the chest, 0 to 1.</summary>
    public float Breath;
    /// <summary>How far out of the way of the wind of their own running the clothes blow, metres at a metre down.</summary>
    public Vector3 Wind;
    /// <summary>Height of what they sit on, and how far in front of the hips it reaches.</summary>
    public float Seat, SeatFront = 0.26f;
    /// <summary>The length of leg that a skirt can cover, for somebody who sits on crossed ones.</summary>
    public float Lap = 10;
    /// <summary>How far back a bowstring is drawn, metres, and where the arrow is: 1 on the string, 0 not there.</summary>
    public float Draw, Arrow;
    /// <summary>For drummers and for flags: where in the round.</summary>
    public float Phase;
    /// <summary>Lays the whole figure down.</summary>
    public Matrix4x4 Whole = Matrix4x4.Identity;

    public Matrix4x4 Pelvis, Chest, Skull;
    private float _flex;

    // ---- setting it up ----

    /// <summary>A foot on the ground, turned out by <paramref name="yaw"/>, rolled onto its toe (negative) or its heel.</summary>
    /// <param name="z">Of the point under the ankle when the foot is flat.</param>
    public Leg Plant(int i, float outward, float z, float yaw = 0.12f, float tilt = 0, float lift = 0)
    {
        float s = i == 0 ? 1 : -1;
        Matrix4x4 turn = Matrix4x4.CreateRotationY(s * yaw);
        var pivot = new Vector3(0, 0, tilt > 0 ? -0.075f : 0.145f);
        Leg leg = Legs[i];
        leg.Ankle = new Vector3(s * outward, lift, z)
            + Vector3.TransformNormal(pivot + Limbs.Pitch(new Vector3(0, AnkleHeight, 0) - pivot, tilt), turn);
        leg.Toe = Vector3.TransformNormal(Limbs.Pitch(Vector3.UnitZ, tilt), turn);
        leg.Up = Vector3.TransformNormal(Limbs.Pitch(Vector3.UnitY, tilt), turn);
        leg.Bend = Vector3.TransformNormal(Vector3.UnitZ, turn);
        return leg;
    }

    /// <summary>A leg that does not stand on its foot.</summary>
    public Leg Rest(int i, Vector3 ankle, Vector3 knee, Vector3 toe, Vector3 up)
    {
        Leg leg = Legs[i];
        (leg.Ankle, leg.Bend, leg.Toe, leg.Up) = (ankle, knee, toe, up);
        return leg;
    }

    /// <summary>A hand held somewhere about the body, given from the chest and mirrored for the right.</summary>
    public Arm Reach(int i, float outward, float y, float z, Vector3? bend = null)
    {
        float s = i == 0 ? 1 : -1;
        Arm arm = Arms[i];
        arm.Hand = new Vector3(s * outward, y, z);
        Vector3 b = bend ?? new Vector3(0.45f, -0.5f, -0.9f);
        arm.Bend = b with { X = s * b.X };
        arm.InChest = true;
        return arm;
    }

    /// <summary>A hand held at a place over the ground.</summary>
    public Arm ReachTo(int i, Vector3 at, Vector3? bend = null)
    {
        Arm arm = Reach(i, 0, 0, 0, bend);
        arm.Hand = at;
        arm.InChest = false;
        return arm;
    }

    // ---- working it out ----

    public Pose Solve()
    {
        Pelvis = Angles(Turn) * Matrix4x4.CreateTranslation(Hip) * Whole;
        Matrix4x4 low = Matrix4x4.CreateTranslation(0, -Waist, 0), high = Matrix4x4.CreateTranslation(0, Waist, 0);
        Chest = low * Angles(Back) * high * Pelvis;
        Skull = Matrix4x4.CreateTranslation(0, -Neck, 0) * Angles(Head) * Matrix4x4.CreateTranslation(0, Neck, 0) * Chest;

        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1;
            Leg leg = Legs[i];
            leg.Hip = Vector3.Transform(new Vector3(s * 0.085f, Joint, 0), Pelvis);
            leg.Ankle = Vector3.Transform(leg.Ankle, Whole);
            leg.Bend = Vector3.TransformNormal(leg.Bend, Whole);
            leg.Toe = Vector3.TransformNormal(leg.Toe, Whole);
            leg.Up = Vector3.TransformNormal(leg.Up, Whole);
            leg.Knee = Limbs.Joint(leg.Hip, leg.Ankle, Thigh, Shin, leg.Bend);
            leg.Hinge = Hinge(leg.Ankle - leg.Hip, leg.Bend);

            Arm arm = Arms[i];
            arm.Shoulder = Vector3.Transform(new Vector3(s * 0.172f, 0.462f + arm.Shrug, 0), Chest);
            Matrix4x4 from = arm.InChest ? Chest : Whole;
            Vector3 hand = Vector3.Transform(arm.Hand, from), bend = Vector3.TransformNormal(arm.Bend, from);
            // An arm is never pulled longer: what is out of reach is not reached.
            Vector3 d = hand - arm.Shoulder;
            float far = d.Length(), most = (UpperArm + Forearm) * 0.995f;
            if (far > most) hand = arm.Shoulder + d * (most / far);
            arm.Wrist = hand;
            arm.Elbow = Limbs.Joint(arm.Shoulder, hand, UpperArm, Forearm, bend);
            arm.Hinge = Hinge(hand - arm.Shoulder, bend);
            if (arm.Fingers is { } f) arm.Fingers = Vector3.Normalize(Vector3.TransformNormal(f, from));

            Matrix4x4 axes = arm.AxisInChest ? Chest : Whole;
            Vector3 along = Vector3.Normalize(Vector3.TransformNormal(arm.Axis, axes));
            Vector3 at = arm.Put is { } put ? Vector3.Transform(put, Whole) : hand - along * arm.Below;
            arm.Held = Weave.Frame(at, along, Vector3.TransformNormal(arm.Face, axes));
        }

        Vector3 thighs = Vector3.Normalize(Vector3.Normalize(Legs[0].Knee - Legs[0].Hip) + Vector3.Normalize(Legs[1].Knee - Legs[1].Hip)
                                           + 0.001f * Down);
        _flex = Math.Clamp(MathF.Atan2(Vector3.Dot(thighs, Forward), Vector3.Dot(thighs, Down)), -0.5f, 1.9f);
        return this;
    }

    private Vector3 Down => -Vector3.TransformNormal(Vector3.UnitY, Pelvis);
    private Vector3 Forward => Vector3.TransformNormal(Vector3.UnitZ, Pelvis);

    private static Matrix4x4 Angles(Vector3 a) =>
        Matrix4x4.CreateRotationY(a.Y) * Matrix4x4.CreateRotationX(a.X) * Matrix4x4.CreateRotationZ(a.Z);

    private static Vector3 Hinge(Vector3 along, Vector3 bend)
    {
        Vector3 h = Vector3.Cross(along, bend);
        return h.LengthSquared() < 1e-9f ? Vector3.UnitX : Vector3.Normalize(h);
    }

    // ---- the surface of the clothes ----

    /// <summary>The trunk at one height: its half widths and how far forward the middle is.</summary>
    public readonly record struct Girth(float Y, float X, float Z, float Middle);

    /// <summary>The shape clothes are hung on.</summary>
    public sealed class Figure
    {
        public Girth[] Trunk = [];
        /// <summary>Length of the skirt along the leg, and how much room it leaves round each leg at the hem.</summary>
        public float Skirt = 0.33f;
        /// <summary>Of everything worn, so that all of it bunches up alike.</summary>
        public float Longest = 0.33f;
        public Vector2 Room = new(0.105f, 0.16f);

        public Girth At(float y)
        {
            int i = 1;
            while (i < Trunk.Length - 1 && Trunk[i].Y < y) i++;
            Girth a = Trunk[i - 1], b = Trunk[i];
            float t = Math.Clamp((y - a.Y) / (b.Y - a.Y), 0, 1);
            return new Girth(y, a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t, a.Middle + (b.Middle - a.Middle) * t);
        }
    }

    /// <summary>
    /// A point of the clothes. Above the hips it is on the trunk; below, it is on a skirt stretched round both
    /// legs, whatever those are doing, so that nothing anybody does puts a knee through it.
    /// </summary>
    /// <param name="t">Metres above the hips, or minus metres down along the legs.</param>
    /// <param name="a">Round the body: 0 is the left side, a quarter turn the front.</param>
    /// <param name="out">Metres off the innermost layer.</param>
    public Vector3 Surface(Figure f, float t, float a, float @out)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        Vector3 p;
        if (t >= 0)
        {
            Girth g = f.At(t);
            float swell = Breath * 0.008f * Math.Clamp((t - 0.1f) / 0.2f, 0, 1) * MathF.Max(0, s);
            var off = new Vector3((g.X + @out) * c, 0, (g.Z + @out) * s + swell);
            if (t < 0.12f) off = Limbs.Pitch(off, _flex / 2 * (1 - t / 0.12f));
            Vector3 local = off + new Vector3(0, t, g.Middle);
            float k = Math.Clamp((t - 0.04f) / 0.27f, 0, 1);
            p = Vector3.Lerp(Vector3.Transform(local, Pelvis), Vector3.Transform(local, Chest), k * k * (3 - 2 * k));
        }
        else
        {
            float d = -t, most = MathF.Max(f.Skirt, 0.01f);
            if (Lap < f.Longest) d *= Lap / f.Longest;
            d += Joint;
            float k = MathF.Min(1, -t / most);
            Vector3 l = Along(0, d), r = Along(1, d);
            Vector3 up = Weave.Direction(Along(0, d + 0.07f) + Along(1, d + 0.07f), Along(0, d - 0.07f) + Along(1, d - 0.07f));
            Vector3 x = Vector3.TransformNormal(Vector3.UnitX, Pelvis);
            x -= up * Vector3.Dot(x, up);
            x = x.LengthSquared() < 1e-6f ? Legs[0].Hinge : Vector3.Normalize(x);
            Vector3 z = Vector3.Cross(x, up), apart = l - r;
            apart -= up * Vector3.Dot(apart, up);
            Girth hip = f.Trunk[0];
            float w = MathF.Max(0.02f, hip.X - 0.085f), rx = w + (f.Room.X - w) * k + @out, rz = hip.Z + (f.Room.Y - hip.Z) * k + @out;
            // Over a leg that lies level it does not hang clear of it, it lies on it.
            float level = 1 - MathF.Abs(up.Y);
            level = level * level * (3 - 2 * level) * 0.9f;
            rx += (MathF.Min(rx, 0.086f + @out) - rx) * level;
            rz += (MathF.Min(rz, 0.093f + @out) - rz) * level;
            float side = Vector3.Dot(x * c + z * s, apart) / MathF.Max(0.02f, apart.Length());
            side = Math.Clamp(side * 0.95f, -1, 1);
            side = 0.5f + 0.25f * side * (3 - side * side);
            p = Vector3.Lerp(r, l, side) + x * (c * rx) + z * (s * rz + hip.Middle * (1 - k));
            p += Wind * (d * d);
        }
        p.Y = MathF.Max(p.Y, Floor(p) + 0.008f + @out * 0.35f);
        return p;
    }

    public float Floor(Vector3 p) => Seat > 0 && p.Z < SeatFront ? Seat : 0;

    /// <summary>The middle of a leg so many metres from the hip, measured along it.</summary>
    public Vector3 Along(int i, float d)
    {
        Leg leg = Legs[i];
        if (d <= 0) return leg.Hip + Down * d;
        float thigh = Vector3.Distance(leg.Hip, leg.Knee), shin = Vector3.Distance(leg.Knee, leg.Ankle);
        return d < thigh ? Vector3.Lerp(leg.Hip, leg.Knee, d / thigh)
            : leg.Knee + (leg.Ankle - leg.Knee) * ((d - thigh) / shin);
    }
}
