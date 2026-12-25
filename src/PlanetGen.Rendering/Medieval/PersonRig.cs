using System.Numerics;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// Moves the skeleton of <see cref="PersonAssets"/> the way Townsfolk move.
/// </summary>
/// <remarks>
/// Hands, feet, hips, chest and head are taken from <see cref="Doings"/>, so that somebody is doing the same thing at the
/// same moment whichever way they are drawn; elbows, knees, shoulders and fingers are worked out here for the body in
/// question. Between two poses it is those few things that are blended, not corners, so limbs keep their length and feet
/// stay where they were put down.
///
/// Below the waist, clothes do not follow the legs but a set of bones of their own, laid out on a skirt stretched round
/// both legs. Metres are those of somebody 1.7 m tall, the ground is at y = 0 and they face +Z, their left at +X.
/// </remarks>
internal sealed class PersonRig
{
    public const int Columns = 12;
    /// <summary>How far down the legs the rows of the skirt's bones are, metres from the hips.</summary>
    private static readonly float[] Rows = [-0.03f, 0.12f, 0.26f, 0.40f, 0.56f, 0.80f];

    private readonly PersonAssets _assets;
    private readonly int _hips, _spine1, _spine2, _chest, _neck, _head, _jaw, _lids;
    private readonly int[] _eye, _clavicle, _arm, _armTurn, _forearm, _wristTurn, _hand, _thigh, _shin, _foot, _toes;
    private readonly int[][] _fingers;
    private readonly int[] _armBones;
    private readonly Rest[] _rest;

    /// <summary>The body's bones, the skirt's, and one for whatever is held in each hand.</summary>
    public int BoneCount { get; }
    public int FirstSkirt { get; }
    public int Held(int side) => FirstSkirt + Columns * Rows.Length + side;

    /// <summary>A body as it was made, in the metres of the poses.</summary>
    private sealed class Rest
    {
        public float Scale;
        public Vector3[] Joint = [], End = [];
        public Vector3 Origin;
        public Matrix4x4[] Skirt = [];
        public float Thigh, Shin, Ankle;
        public float[] Upper = new float[2], Fore = new float[2];
        public Matrix4x4[] ArmFrame = new Matrix4x4[2], ForeFrame = new Matrix4x4[2], HandFrame = new Matrix4x4[2], ThighFrame = new Matrix4x4[2],
            ShinFrame = new Matrix4x4[2], FootFrame = new Matrix4x4[2];
        public Vector3[] Grip = new Vector3[2];
        /// <summary>For every finger bone the axis it curls about.</summary>
        public Vector3[][] Curl = [new Vector3[15], new Vector3[15]];
    }

    public PersonRig(PersonAssets assets)
    {
        _assets = assets;
        int B(string n) => assets.Bone[n];
        int[] Two(string n) => [B(n + ".L"), B(n + ".R")];
        (_hips, _spine1, _spine2, _chest, _neck, _head, _jaw, _lids) = (B("hips"), B("spine1"), B("spine2"), B("chest"), B("neck"), B("head"), B("jaw"), B("lids"));
        (_eye, _clavicle, _arm, _armTurn, _forearm, _wristTurn) = (Two("eye"), Two("clavicle"), Two("arm"), Two("armturn"), Two("forearm"), Two("wristturn"));
        (_hand, _thigh, _shin, _foot, _toes) = (Two("hand"), Two("thigh"), Two("shin"), Two("foot"), Two("toes"));
        _fingers = [[.. from f in Enumerable.Range(1, 5) from k in Enumerable.Range(1, 3) select B($"finger{f}{k}.L")],
                    [.. from f in Enumerable.Range(1, 5) from k in Enumerable.Range(1, 3) select B($"finger{f}{k}.R")]];
        _armBones = [.. _armTurn, .. _forearm, .. _wristTurn, .. _hand, .. _fingers[0], .. _fingers[1]];
        FirstSkirt = assets.BoneNames.Length;
        BoneCount = FirstSkirt + Columns * Rows.Length + 2;
        _rest = [.. Enumerable.Range(0, assets.Bodies.Length).Select(Make)];
    }

    public float ScaleOf(int body) => _rest[body].Scale;
    /// <summary>The middle of the hips of a body as it was made: what poses measure from.</summary>
    public Vector3 Origin(int body) => _rest[body].Origin;
    public float Throat(int body) => _rest[body].Joint[_neck].Y;
    public bool IsArm(int bone) => Array.IndexOf(_armBones, bone) >= 0;
    /// <summary>Of the head or the throat, on which hats are fitted.</summary>
    public bool IsHead(int bone) => bone == _head || bone == _neck || bone == _jaw || bone == _lids;
    /// <summary>How far down the arm a place is, a half at the elbow and one at the wrist; and the place on the bone beside it.</summary>
    public (float Way, Vector3 On, Vector3 Along) DownArm(int body, Vector3 at)
    {
        Rest r = _rest[body];
        int i = at.X > 0 ? 0 : 1;
        Vector3 s = r.Joint[_arm[i]], e = r.Joint[_forearm[i]], w = r.Joint[_hand[i]], u = e - s, f = w - e;
        float a = Vector3.Dot(at - s, u) / u.LengthSquared(), b = Vector3.Dot(at - e, f) / f.LengthSquared();
        return b > 0 ? (0.5f + b / 2, e + f * b, f) : (Math.Min(a, 1) / 2, s + u * a, u);
    }
    public Vector3 Joint(int body, string bone) => _rest[body].Joint[_assets.Bone[bone]];

    private Rest Make(int body)
    {
        var r = new Rest { Scale = 1.7f / _assets.Tall[body] };
        r.Joint = [.. _assets.Joints[body].Select(j => j * r.Scale)];
        r.End = [.. _assets.Ends[body].Select(j => j * r.Scale)];
        Vector3 J(int b) => r.Joint[b];
        r.Origin = new Vector3(0, J(_thigh[0]).Y - Pose.Joint, J(_thigh[0]).Z);
        r.Thigh = Vector3.Distance(J(_thigh[0]), J(_shin[0]));
        r.Shin = Vector3.Distance(J(_shin[0]), J(_foot[0]));
        r.Ankle = J(_foot[0]).Y;
        for (int i = 0; i < 2; i++)
        {
            Vector3 shoulder = J(_arm[i]), elbow = J(_forearm[i]), wrist = J(_hand[i]), hip = J(_thigh[i]), knee = J(_shin[i]), ankle = J(_foot[i]);
            r.Upper[i] = Vector3.Distance(shoulder, elbow);
            r.Fore[i] = Vector3.Distance(elbow, wrist);
            Vector3 bend = Vector3.Cross(wrist - shoulder, elbow - (shoulder + wrist) / 2);
            r.ArmFrame[i] = Axes(elbow - shoulder, bend);
            r.ForeFrame[i] = Axes(wrist - elbow, bend);
            Vector3 toe = J(_toes[i]) - ankle;
            toe.Y = 0;
            toe = Vector3.Normalize(toe);
            Vector3 hinge = Vector3.Cross(ankle - hip, toe);
            r.ThighFrame[i] = Axes(knee - hip, hinge);
            r.ShinFrame[i] = Axes(ankle - knee, hinge);
            r.FootFrame[i] = Axes(Vector3.UnitY, Vector3.Cross(Vector3.UnitY, toe));
            // The hand: along the fingers, and across it toward the thumb.
            int[] f = _fingers[i];
            Vector3 way = Vector3.Normalize((J(f[3]) + J(f[6]) + J(f[9])) / 3 - wrist), thumb = J(f[3]) - J(f[12]);
            r.HandFrame[i] = Axes(way, thumb);
            thumb = new Vector3(r.HandFrame[i].M11, r.HandFrame[i].M12, r.HandFrame[i].M13);
            // Out of the palm: the left hand's is on the other side of the same cross product.
            Vector3 palm = Vector3.Cross(way, thumb) * (i == 0 ? 1 : -1);
            r.Grip[i] = (J(f[3]) + J(f[6]) + J(f[9]) + J(f[12])) / 4 * 0.75f + wrist * 0.25f + palm * 0.028f;
            for (int k = 0; k < 15; k++)
            {
                Vector3 along = Vector3.Normalize(r.End[f[k]] - J(f[k]));
                // The thumb closes across the palm, the others onto it.
                Vector3 toward = k < 3 ? palm * 0.5f - thumb * 0.8f : palm;
                r.Curl[i][k] = Vector3.Normalize(Vector3.Cross(along, toward));
            }
        }
        var stand = new Stance { Hips = Matrix4x4.CreateTranslation(r.Origin) };
        for (int i = 0; i < 2; i++) (stand.Hip[i], stand.Knee[i], stand.Ankle[i]) = (J(_thigh[i]), J(_shin[i]), J(_foot[i]));
        r.Skirt = new Matrix4x4[Columns * Rows.Length];
        Skirt(stand, r.Skirt);
        for (int i = 0; i < r.Skirt.Length; i++) r.Skirt[i] = Inverse(r.Skirt[i]);
        return r;
    }

    /// <summary>X toward <paramref name="side"/>, Y along <paramref name="along"/>.</summary>
    private static Matrix4x4 Axes(Vector3 along, Vector3 side)
    {
        Vector3 y = Vector3.Normalize(along), x = side - y * Vector3.Dot(side, y);
        x = x.LengthSquared() < 1e-10f ? Vector3.Normalize(Vector3.Cross(y, MathF.Abs(y.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ)) : Vector3.Normalize(x);
        Vector3 z = Vector3.Cross(x, y);
        return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
    }

    /// <summary>Of a matrix that only turns and moves.</summary>
    private static Matrix4x4 Inverse(Matrix4x4 m)
    {
        Vector3 t = m.Translation;
        m.Translation = default;
        m = Matrix4x4.Transpose(m);
        m.Translation = -Vector3.TransformNormal(t, m);
        return m;
    }

    private static Matrix4x4 Turn(Matrix4x4 m) { m.Translation = default; return m; }

    /// <summary>Turns about a point that itself has moved.</summary>
    private static Matrix4x4 About(Vector3 rest, Matrix4x4 turn, Vector3 now)
    {
        turn.Translation = now - Vector3.TransformNormal(rest, turn);
        return turn;
    }

    private static Matrix4x4 Mix(Matrix4x4 a, Matrix4x4 b, float t) =>
        Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(Turn(a)), Quaternion.CreateFromRotationMatrix(Turn(b)), t));

    // ---------------------------------------------------------------- what they are at

    /// <summary>What matters of a pose, in a form that can be blended.</summary>
    internal sealed class Stance
    {
        public Matrix4x4 Hips = Matrix4x4.Identity, Chest = Matrix4x4.Identity, Skull = Matrix4x4.Identity;
        public readonly Vector3[] Shoulder = new Vector3[2], Elbow = new Vector3[2], Wrist = new Vector3[2], Hinge = new Vector3[2], Fingers = new Vector3[2],
            Hip = new Vector3[2], Knee = new Vector3[2], Ankle = new Vector3[2], Toe = new Vector3[2], Up = new Vector3[2];
        public readonly Matrix4x4[] Held = [Matrix4x4.Identity, Matrix4x4.Identity];
        /// <summary>0 when the hand goes on from the arm, 1 when it has a way of its own.</summary>
        public readonly float[] Pointed = new float[2], Open = new float[2], Shrug = new float[2];
        public float Breath, Seat, SeatFront, Lap = 10;
        public Vector3 Wind;

        public static Stance From(Pose o)
        {
            var s = new Stance { Hips = o.Pelvis, Chest = o.Chest, Skull = o.Skull, Breath = o.Breath, Seat = o.Seat, SeatFront = o.SeatFront, Lap = o.Lap, Wind = o.Wind };
            for (int i = 0; i < 2; i++)
            {
                Pose.Arm a = o.Arms[i];
                (s.Shoulder[i], s.Elbow[i], s.Wrist[i], s.Hinge[i], s.Held[i], s.Shrug[i]) = (a.Shoulder, a.Elbow, a.Wrist, a.Hinge, a.Held, a.Shrug);
                s.Fingers[i] = a.Fingers ?? Vector3.Normalize(a.Wrist - a.Elbow);
                s.Pointed[i] = a.Fingers is null ? 0 : 1;
                s.Open[i] = a.Open ? 1 : 0;
                Pose.Leg l = o.Legs[i];
                (s.Hip[i], s.Knee[i], s.Ankle[i], s.Toe[i], s.Up[i]) = (l.Hip, l.Knee, l.Ankle, l.Toe, l.Up);
            }
            return s;
        }

        private static Matrix4x4 Blend(ReadOnlySpan<Matrix4x4> m, ReadOnlySpan<float> w)
        {
            Quaternion first = Quaternion.CreateFromRotationMatrix(Turn(m[1])), sum = default;
            Vector3 at = default;
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = Quaternion.CreateFromRotationMatrix(Turn(m[i]));
                sum += q * ((Quaternion.Dot(q, first) < 0 ? -1 : 1) * w[i]);
                at += m[i].Translation * w[i];
            }
            Matrix4x4 r = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(sum));
            r.Translation = at;
            return r;
        }

        /// <summary>A smooth line through four poses, one after another, at a place between the middle two.</summary>
        public static Stance Between(Stance a, Stance b, Stance c, Stance d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            Span<float> w = [(-t + 2 * t2 - t3) / 2, (2 - 5 * t2 + 3 * t3) / 2, (t + 4 * t2 - 3 * t3) / 2, (t3 - t2) / 2];
            float w0 = w[0], w1 = w[1], w2 = w[2], w3 = w[3];
            Vector3 V(Vector3 p, Vector3 q, Vector3 r, Vector3 s) => p * w0 + q * w1 + r * w2 + s * w3;
            var o = new Stance
            {
                Hips = Blend([a.Hips, b.Hips, c.Hips, d.Hips], w), Chest = Blend([a.Chest, b.Chest, c.Chest, d.Chest], w), Skull = Blend([a.Skull, b.Skull, c.Skull, d.Skull], w),
                Breath = float.Lerp(b.Breath, c.Breath, t), Seat = float.Lerp(b.Seat, c.Seat, t), SeatFront = b.SeatFront, Lap = float.Lerp(b.Lap, c.Lap, t),
                Wind = Vector3.Lerp(b.Wind, c.Wind, t)
            };
            for (int i = 0; i < 2; i++)
            {
                o.Shoulder[i] = V(a.Shoulder[i], b.Shoulder[i], c.Shoulder[i], d.Shoulder[i]);
                o.Elbow[i] = V(a.Elbow[i], b.Elbow[i], c.Elbow[i], d.Elbow[i]);
                o.Wrist[i] = V(a.Wrist[i], b.Wrist[i], c.Wrist[i], d.Wrist[i]);
                o.Hinge[i] = Vector3.Lerp(b.Hinge[i], c.Hinge[i], t);
                o.Fingers[i] = Vector3.Lerp(b.Fingers[i], c.Fingers[i], t);
                o.Hip[i] = V(a.Hip[i], b.Hip[i], c.Hip[i], d.Hip[i]);
                o.Knee[i] = V(a.Knee[i], b.Knee[i], c.Knee[i], d.Knee[i]);
                // Feet go straight from place to place: a smooth line would carry one that stands past where it stands.
                o.Ankle[i] = Vector3.Lerp(b.Ankle[i], c.Ankle[i], t);
                o.Toe[i] = Vector3.Lerp(b.Toe[i], c.Toe[i], t);
                o.Up[i] = Vector3.Lerp(b.Up[i], c.Up[i], t);
                o.Held[i] = Blend([a.Held[i], b.Held[i], c.Held[i], d.Held[i]], w);
                o.Pointed[i] = float.Lerp(b.Pointed[i], c.Pointed[i], t);
                o.Open[i] = float.Lerp(b.Open[i], c.Open[i], t);
                o.Shrug[i] = float.Lerp(b.Shrug[i], c.Shrug[i], t);
            }
            return o;
        }
    }

    /// <summary>Those doings that are written down pose by pose; the others can be asked for at any moment.</summary>
    private static bool InSteps(Doing d) => d is Doing.Hammer or Doing.Drink or Doing.Fight or Doing.Shoot or Doing.Shove or Doing.Cower or Doing.Fall or Doing.Dead or Doing.Fence or Doing.Kick;

    /// <param name="steps">Kept by the caller for as long as dress and doing stay the same.</param>
    /// <param name="phase">0 to 1 for the round.</param>
    internal static Stance At(Dress dress, Doing doing, float phase, ref Stance[]? steps)
    {
        if (!InSteps(doing))
        {
            phase -= MathF.Floor(phase);
            return Stance.From(Doings.Of(dress, doing, (int)(phase * 8), phase));
        }
        Stance[] all = steps ??= [.. Enumerable.Range(0, Creatures.PosesPerCycle).Select(i => Stance.From(Doings.Of(dress, doing, i)))];
        bool once = doing is Doing.Fall or Doing.Dead;
        float at = doing == Doing.Dead ? 7 : once ? Math.Clamp(phase * 8, 0, 7) : (phase - MathF.Floor(phase)) * 8;
        int k = Math.Min((int)at, 7);
        Stance S(int i) => all[once ? Math.Clamp(i, 0, 7) : (i + 8) & 7];
        return Stance.Between(S(k - 1), S(k), S(k + 1), S(k + 2), at - k);
    }

    // ---------------------------------------------------------------- the skirt

    /// <summary>
    /// Where the skirt's bones are: a ring round the hips that goes over into one round both legs, whatever those are doing.
    /// The same thing done for the body as it was made and as it stands says how each has moved.
    /// </summary>
    /// <param name="loose">Metres it stands off further below the hips. It was draped to touch the legs here and there, and they would come through as soon as they move.</param>
    private static void Skirt(Stance s, Span<Matrix4x4> to, float loose = 0)
    {
        Vector3 pelvisX = Vector3.TransformNormal(Vector3.UnitX, s.Hips), pelvisDown = -Vector3.TransformNormal(Vector3.UnitY, s.Hips), pelvisZ = Vector3.TransformNormal(Vector3.UnitZ, s.Hips);

        Vector3 Along(int i, float d)
        {
            if (d <= 0) return s.Hip[i] + pelvisDown * d;
            float thigh = Vector3.Distance(s.Hip[i], s.Knee[i]), shin = Vector3.Distance(s.Knee[i], s.Ankle[i]);
            return d < thigh ? Vector3.Lerp(s.Hip[i], s.Knee[i], d / thigh) : s.Knee[i] + (s.Ankle[i] - s.Knee[i]) * ((d - thigh) / shin);
        }

        const int rings = 8;    // one more above and below than there are rows, to take differences from
        Span<Vector3> p = stackalloc Vector3[rings * Columns];
        for (int r = 0; r < rings; r++)
        {
            float d = r == 0 ? Rows[0] - 0.1f : r == rings - 1 ? Rows[^1] + 0.1f : Rows[r - 1];
            // Crossed legs have only so much lap to lie on.
            if (s.Lap < 1 && d > 0) d *= Math.Min(1, s.Lap / 0.6f);
            d += Pose.Joint;
            float k = Math.Clamp(d / 0.8f, 0, 1);
            Vector3 l = Along(0, d), q = Along(1, d);
            Vector3 up = (Along(0, d - 0.08f) + Along(1, d - 0.08f)) - (Along(0, d + 0.08f) + Along(1, d + 0.08f));
            up = up.LengthSquared() < 1e-8f ? -pelvisDown : Vector3.Normalize(up);
            Vector3 x = pelvisX - up * Vector3.Dot(pelvisX, up);
            x = x.LengthSquared() < 1e-6f ? pelvisX : Vector3.Normalize(x);
            Vector3 z = Vector3.Cross(x, up), apart = l - q;
            apart -= up * Vector3.Dot(apart, up);
            float far = apart.Length(), rx = 0.075f + 0.025f * k, rz = 0.115f + 0.03f * k;
            // Over a leg that lies level it does not hang clear of it, it lies on it.
            float level = 1 - MathF.Abs(up.Y);
            level = level * level * (3 - 2 * level) * 0.9f;
            rx += (0.088f - rx) * level;
            rz += (0.095f - rz) * level;
            float off = loose * Math.Clamp((d - Pose.Joint) / 0.2f, 0, 1);
            rx += off;
            rz += off;
            for (int c = 0; c < Columns; c++)
            {
                (float sin, float cos) = MathF.SinCos(MathF.Tau * c / Columns);
                Vector3 way = x * cos + z * sin;
                float side = Math.Clamp(far < 1e-4f ? 0 : Vector3.Dot(way, apart) / MathF.Max(0.02f, far) * 1.15f, -1, 1);
                side = 0.5f + 0.25f * side * (3 - side * side);
                Vector3 at = Vector3.Lerp(q, l, side) + x * (cos * rx) + z * (sin * rz) + s.Wind * (d * d);
                float floor = s.Seat > 0 && at.Z < s.SeatFront ? s.Seat : 0;
                at.Y = MathF.Max(at.Y, floor + 0.012f);
                p[r * Columns + c] = at;
            }
        }
        for (int r = 0; r < Rows.Length; r++)
            for (int c = 0; c < Columns; c++)
            {
                Vector3 up = p[r * Columns + c] - p[(r + 2) * Columns + c], round = p[(r + 1) * Columns + (c + 1) % Columns] - p[(r + 1) * Columns + (c + Columns - 1) % Columns];
                Matrix4x4 m = Axes(up.LengthSquared() < 1e-8f ? -pelvisDown : up, round);
                m.Translation = p[(r + 1) * Columns + c];
                to[r * Columns + c] = m;
            }
    }

    /// <summary>
    /// The four bones a corner of the cloth goes by: its own share of the body's, and as much of the skirt's as it hangs free.
    /// </summary>
    internal (byte[] Bones, byte[] Share) Hang(PersonAssets.Part part, int body)
    {
        if (part.Hang.Length == 0) return (part.Bones, part.Share);
        Rest rest = _rest[body];
        Vector3[] at = part.At[body]!;
        byte[] bones = (byte[])part.Bones.Clone(), share = (byte[])part.Share.Clone();
        Span<(int Bone, float Share)> all = stackalloc (int, float)[8];
        Vector3 hip = (rest.Joint[_thigh[0]] + rest.Joint[_thigh[1]]) / 2;
        for (int v = 0; v < part.Places; v++)
        {
            float h = part.Hang[v] / 255f;
            if (h <= 0) continue;
            for (int k = 0; k < 4; k++) all[k] = (part.Bones[v * 4 + k], part.Share[v * 4 + k] / 255f * (1 - h));
            Vector3 p = at[v] * rest.Scale;
            float d = rest.Origin.Y - p.Y;
            int r = 0;
            while (r < Rows.Length - 2 && Rows[r + 1] < d) r++;
            float t = Math.Clamp((d - Rows[r]) / (Rows[r + 1] - Rows[r]), 0, 1);
            t = t * t * (3 - 2 * t);
            float wide = 1 + 1.2f * Math.Clamp(d, 0, 0.8f);
            float a = MathF.Atan2((p.Z - hip.Z) * wide, p.X) / MathF.Tau * Columns;
            int c = (int)MathF.Floor(a);
            float u = a - c;
            u = u * u * (3 - 2 * u);
            int Of(int row, int column) => FirstSkirt + row * Columns + ((column % Columns) + Columns) % Columns;
            all[4] = (Of(r, c), h * (1 - t) * (1 - u));
            all[5] = (Of(r, c + 1), h * (1 - t) * u);
            all[6] = (Of(r + 1, c), h * t * (1 - u));
            all[7] = (Of(r + 1, c + 1), h * t * u);
            all.Sort((x, y) => y.Share.CompareTo(x.Share));
            float sum = all[0].Share + all[1].Share + all[2].Share + all[3].Share;
            int left = 255;
            for (int k = 3; k >= 0; k--)
            {
                int w = k == 0 ? left : (int)(all[k].Share / sum * 255);
                left -= w;
                bones[v * 4 + k] = (byte)all[k].Bone;
                share[v * 4 + k] = (byte)w;
            }
        }
        return (bones, share);
    }

    // ---------------------------------------------------------------- the skeleton

    /// <summary>What a face and a pair of shoulders do of themselves. Radians, but for what runs from 0 to 1.</summary>
    internal struct Life
    {
        public float Blink, GazeAcross, GazeUp, HeadAcross, HeadUp, HeadTilt, Jaw, Breath;
        /// <summary>The head beside that of the body as it was made; nothing for the same.</summary>
        public float HeadSize;
    }

    /// <summary>What a hand is closed round.</summary>
    internal enum Hold : byte { Nothing, Shaft, Palm, Flat }

    /// <summary>Where every bone is: matrices from the body as it was made to the body as it stands.</summary>
    /// <param name="sole">Thickness of what is under the foot, metres.</param>
    internal void Solve(Stance s, int body, in Life life, ReadOnlySpan<Hold> holds, float sole, bool skirt, Span<Matrix4x4> to)
    {
        Rest rest = _rest[body];
        Vector3 J(int b) => rest.Joint[b];
        Vector3 away = -rest.Origin;
        float ankleHigh = rest.Ankle + sole;

        // Feet first: they are where they are, and the hips come down to where these legs can reach the ground.
        Span<Vector3> ankle = stackalloc Vector3[2], up = stackalloc Vector3[2], toe = stackalloc Vector3[2];
        float lower = 0;
        for (int i = 0; i < 2; i++)
        {
            up[i] = Vector3.Normalize(s.Up[i]);
            toe[i] = Vector3.Normalize(s.Toe[i] - up[i] * Vector3.Dot(s.Toe[i], up[i]));
            ankle[i] = s.Ankle[i] + up[i] * (ankleHigh - Pose.AnkleHeight);
            Vector3 hip = Vector3.Transform(J(_thigh[i]) + away, s.Hips), d = hip - ankle[i];
            float reach = (rest.Thigh + rest.Shin) * 0.9965f, flat = d.X * d.X + d.Z * d.Z;
            if (flat < reach * reach && d.Y > 0) lower = MathF.Min(lower, MathF.Sqrt(reach * reach - flat) - d.Y);
        }
        lower = MathF.Max(lower, -0.12f);
        Matrix4x4 Down(Matrix4x4 m) { m.M42 += lower; return m; }
        Matrix4x4 from = Matrix4x4.CreateTranslation(away), hips = from * Down(s.Hips), chest = from * Down(s.Chest);

        to[_hips] = hips;
        to[_spine1] = About(J(_spine1), Mix(hips, chest, 0.30f), Vector3.Lerp(Vector3.Transform(J(_spine1), hips), Vector3.Transform(J(_spine1), chest), 0.15f));
        to[_spine2] = About(J(_spine2), Mix(hips, chest, 0.72f), Vector3.Lerp(Vector3.Transform(J(_spine2), hips), Vector3.Transform(J(_spine2), chest), 0.72f));
        to[_chest] = chest;

        // The head, on a neck that bends half as far.
        Matrix4x4 skull = Matrix4x4.CreateRotationZ(life.HeadTilt) * Matrix4x4.CreateRotationX(-life.HeadUp) * Matrix4x4.CreateRotationY(life.HeadAcross) * Turn(s.Skull);
        to[_neck] = About(J(_neck), Mix(chest, skull, 0.5f), Vector3.Transform(J(_neck), chest));
        Matrix4x4 head = to[_head] = About(J(_head), skull, Vector3.Transform(J(_head), to[_neck]));
        to[_jaw] = About(J(_jaw), Matrix4x4.CreateRotationX(life.Jaw) * Turn(head), Vector3.Transform(J(_jaw), head));
        Matrix4x4 gaze = Matrix4x4.CreateRotationX(-life.GazeUp) * Matrix4x4.CreateRotationY(life.GazeAcross) * Turn(head);
        for (int i = 0; i < 2; i++) to[_eye[i]] = About(J(_eye[i]), gaze, Vector3.Transform(J(_eye[i]), head));
        // Both upper lids turn about the line through both eyes, and go along with where these look.
        Vector3 eyes = (J(_eye[0]) + J(_eye[1])) / 2;
        to[_lids] = About(eyes, Matrix4x4.CreateRotationX(life.Blink * 0.62f - life.GazeUp * 0.45f) * Turn(head), Vector3.Transform(eyes, head));

        if (life.HeadSize > 0)
        {
            // Children's heads are ahead of the rest of them. Everything on it grows from where it sits on the neck.
            Vector3 seat = J(_head);
            var grow = Matrix4x4.CreateScale(life.HeadSize);
            foreach (int b in (ReadOnlySpan<int>)[_head, _jaw, _lids, _eye[0], _eye[1]])
            {
                Vector3 pivot = b == _lids ? eyes : J(b);
                Matrix4x4 m = Turn(to[b]);
                m.Translation = Vector3.Transform(seat + (pivot - seat) * life.HeadSize, head);
                to[b] = Matrix4x4.CreateTranslation(-pivot) * grow * m;
            }
        }

        for (int i = 0; i < 2; i++) Leg(rest, s, i, ankle[i], up[i], toe[i], hips, to);
        for (int i = 0; i < 2; i++) Arm(rest, s, i, lower, holds[i], chest, to);

        // Air makes the chest rounder, and whatever lies on it with it; nothing that hangs from it is moved.
        Vector3 lungs = J(_chest) + new Vector3(0, 0.06f, 0.02f);
        to[_chest] = Matrix4x4.CreateTranslation(-lungs) * Matrix4x4.CreateScale(1 + 0.006f * life.Breath, 1 + 0.004f * life.Breath, 1 + 0.018f * life.Breath) * Matrix4x4.CreateTranslation(lungs) * chest;

        if (!skirt) return;
        var here = new Stance { Hips = Down(s.Hips), Seat = s.Seat, SeatFront = s.SeatFront, Lap = s.Lap, Wind = s.Wind };
        for (int i = 0; i < 2; i++)
        {
            here.Hip[i] = Vector3.Transform(J(_thigh[i]), to[_thigh[i]]);
            here.Knee[i] = Vector3.Transform(J(_shin[i]), to[_shin[i]]);
            here.Ankle[i] = ankle[i];
        }
        Span<Matrix4x4> cloth = to.Slice(FirstSkirt, Columns * Rows.Length);
        Skirt(here, cloth, 0.02f);
        for (int i = 0; i < cloth.Length; i++) cloth[i] = rest.Skirt[i] * cloth[i];
    }

    private void Leg(Rest rest, Stance s, int i, Vector3 ankle, Vector3 up, Vector3 toe, Matrix4x4 hips, Span<Matrix4x4> to)
    {
        Vector3 hip = Vector3.Transform(rest.Joint[_thigh[i]], hips);
        Vector3 bend = s.Knee[i] - (s.Hip[i] + s.Ankle[i]) / 2, along = Vector3.Normalize(ankle - hip);
        bend -= along * Vector3.Dot(bend, along);
        // A leg that is nearly straight bends the way its foot points.
        bend = bend.LengthSquared() < 1e-6f ? toe : Vector3.Normalize(bend) + toe * MathF.Max(0, 1 - bend.Length() / 0.05f);
        Vector3 knee = Limbs.Joint(hip, ankle, rest.Thigh, rest.Shin, bend), hinge = Vector3.Cross(ankle - hip, bend);
        to[_thigh[i]] = About(rest.Joint[_thigh[i]], Matrix4x4.Transpose(rest.ThighFrame[i]) * Axes(knee - hip, hinge), hip);
        to[_shin[i]] = About(rest.Joint[_shin[i]], Matrix4x4.Transpose(rest.ShinFrame[i]) * Axes(ankle - knee, hinge), knee);
        Matrix4x4 foot = Matrix4x4.Transpose(rest.FootFrame[i]) * Axes(up, Vector3.Cross(up, toe));
        to[_foot[i]] = foot = About(rest.Joint[_foot[i]], foot, ankle);
        // The toes stay on the ground when the heel comes up.
        Vector3 ball = Vector3.Transform(rest.Joint[_toes[i]], foot);
        float raised = MathF.Asin(Math.Clamp(-toe.Y, -1, 1)), near = 1 - Math.Clamp((ball.Y - 0.05f) / 0.06f, 0, 1);
        Vector3 side = Vector3.Normalize(Vector3.Cross(up, toe));
        to[_toes[i]] = About(rest.Joint[_toes[i]], Turn(foot) * Matrix4x4.CreateFromAxisAngle(side, -Math.Clamp(raised, 0, 0.9f) * near), ball);
    }

    private static readonly float[] Relaxed = [0.10f, 0.15f, 0.15f, 0.28f, 0.34f, 0.18f, 0.34f, 0.40f, 0.22f, 0.40f, 0.45f, 0.25f, 0.46f, 0.50f, 0.28f],
        Fist = [0.35f, 0.55f, 0.55f, 1.15f, 1.35f, 0.75f, 1.20f, 1.40f, 0.80f, 1.25f, 1.40f, 0.80f, 1.30f, 1.40f, 0.80f],
        Cup = [0.05f, 0.25f, 0.20f, 0.45f, 0.45f, 0.30f, 0.45f, 0.50f, 0.30f, 0.48f, 0.50f, 0.30f, 0.50f, 0.50f, 0.30f],
        Spread = [0.0f, 0.05f, 0.05f, 0.06f, 0.10f, 0.06f, 0.08f, 0.12f, 0.08f, 0.10f, 0.14f, 0.08f, 0.12f, 0.16f, 0.08f];

    private void Arm(Rest rest, Stance s, int i, float lower, Hold hold, Matrix4x4 chest, Span<Matrix4x4> to)
    {
        float sign = i == 0 ? 1 : -1;
        Vector3 J(int b) => rest.Joint[b];
        var drop = new Vector3(0, lower, 0);
        Vector3 theirShoulder = s.Shoulder[i] + drop, theirWrist = s.Wrist[i] + drop, theirElbow = s.Elbow[i] + drop;

        // The collar bone goes up with the arm.
        Vector3 upper = Vector3.Normalize(theirElbow - theirShoulder), chestUp = Vector3.TransformNormal(Vector3.UnitY, chest);
        float raise = 0.32f * Math.Clamp(Vector3.Dot(upper, chestUp) + 0.35f, 0, 1.3f) + s.Shrug[i] * 5;
        Matrix4x4 clavicle = to[_clavicle[i]] = About(J(_clavicle[i]), Matrix4x4.CreateRotationZ(sign * (raise - 0.06f)) * Turn(chest), Vector3.Transform(J(_clavicle[i]), chest));
        Vector3 shoulder = Vector3.Transform(J(_arm[i]), clavicle);

        // Where the hand goes. What is held or touched is somewhere, but an arm that swings only swings from its own shoulder.
        Vector3 hinge = s.Hinge[i], fore = Vector3.Normalize(theirWrist - theirElbow);
        float mine = rest.Upper[i] + rest.Fore[i], theirs = Pose.UpperArm + Pose.Forearm, far = Vector3.Distance(theirWrist, theirShoulder);
        Vector3 loose = shoulder + (theirWrist - theirShoulder) * (mine / theirs), wrist = theirWrist;
        Matrix4x4 thing = s.Held[i];
        thing.M42 += lower;
        Vector3 way = Vector3.Lerp(fore, Vector3.Normalize(s.Fingers[i]), s.Pointed[i]), thumb;
        if (hold == Hold.Shaft)
        {
            // The fist lies across the shaft, and the wrist is behind the fist.
            Vector3 shaft = Vector3.TransformNormal(Vector3.UnitY, thing);
            if (Vector3.Dot(shaft, Vector3.Cross(way, hinge)) < -0.35f) shaft = -shaft;
            way -= shaft * Vector3.Dot(way, shaft);
            way = way.LengthSquared() < 0.02f ? Vector3.Normalize(Vector3.Cross(hinge, shaft)) : Vector3.Normalize(way);
            // Fingers point a little down along the shaft, as they do.
            way = Vector3.Normalize(way + fore * 0.35f);
            thumb = shaft;
        }
        else thumb = Vector3.Cross(way, hinge);
        thumb -= way * Vector3.Dot(thumb, way);
        thumb = thumb.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(thumb);
        way = Vector3.Normalize(way);
        Matrix4x4 hand = Matrix4x4.Transpose(rest.HandFrame[i]) * Axes(way, thumb);
        if (hold is Hold.Shaft or Hold.Palm)
            wrist = theirWrist - Vector3.TransformNormal(rest.Grip[i] - J(_hand[i]), hand);
        else
            wrist = Vector3.Lerp(theirWrist, loose, Math.Clamp((far / theirs - 0.72f) / 0.2f, 0, 1));
        Vector3 d = wrist - shoulder;
        float most = mine * 0.997f, long_ = d.Length();
        if (long_ > most) wrist = shoulder + d * (most / long_);
        Vector3 pole = theirElbow - (theirShoulder + theirWrist) / 2;
        if (pole.LengthSquared() < 1e-5f) pole = Vector3.Cross(hinge, theirWrist - theirShoulder);
        Vector3 elbow = Limbs.Joint(shoulder, wrist, rest.Upper[i], rest.Fore[i], pole);
        Vector3 bend = Vector3.Cross(wrist - shoulder, elbow - (shoulder + wrist) / 2);
        if (bend.LengthSquared() < 1e-8f) bend = hinge;

        Matrix4x4 turned = Matrix4x4.Transpose(rest.ArmFrame[i]) * Axes(elbow - shoulder, bend);
        // At the shoulder the arm only swings; the turning about itself comes in on the way to the elbow.
        Vector3 was = Vector3.Normalize(Vector3.TransformNormal(J(_forearm[i]) - J(_arm[i]), clavicle)), now = Vector3.Normalize(elbow - shoulder);
        Matrix4x4 swung = Turn(clavicle) * Matrix4x4.CreateFromQuaternion(Shortest(was, now));
        to[_arm[i]] = About(J(_arm[i]), Mix(swung, turned, 0.45f), shoulder);
        to[_armTurn[i]] = About(J(_arm[i]), turned, shoulder);
        Matrix4x4 lowerArm = Matrix4x4.Transpose(rest.ForeFrame[i]) * Axes(wrist - elbow, bend);
        // The forearm turns with the hand, but bends at the wrist only.
        Vector3 on = Vector3.Normalize(wrist - elbow);
        Matrix4x4 handAlong = hand * Matrix4x4.CreateFromQuaternion(Shortest(Vector3.Normalize(Vector3.TransformNormal(J(_hand[i]) - J(_forearm[i]), hand)), on));
        to[_forearm[i]] = About(J(_forearm[i]), Mix(lowerArm, handAlong, 0.25f), elbow);
        to[_wristTurn[i]] = About(J(_forearm[i]), Mix(lowerArm, handAlong, 0.75f), elbow);
        Matrix4x4 palm = to[_hand[i]] = About(J(_hand[i]), hand, wrist);

        float open = s.Open[i];
        for (int k = 0; k < 15; k++)
        {
            float curl = hold switch
            {
                Hold.Shaft => Fist[k],
                Hold.Palm => Cup[k],
                Hold.Flat => Spread[k],
                _ => float.Lerp(Relaxed[k], Spread[k], open)
            };
            Matrix4x4 parent = k % 3 == 0 ? palm : to[_fingers[i][k - 1]];
            int b = _fingers[i][k];
            to[b] = About(J(b), Matrix4x4.CreateFromAxisAngle(rest.Curl[i][k], curl) * Turn(parent), Vector3.Transform(J(b), parent));
        }
        // What is held goes where the hand got to.
        if (hold is Hold.Shaft or Hold.Palm) thing.Translation += Vector3.Transform(rest.Grip[i], palm) - theirWrist;
        to[Held(i)] = thing;
    }

    private static Quaternion Shortest(Vector3 a, Vector3 b)
    {
        float d = Vector3.Dot(a, b);
        if (d < -0.9999f) return Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(a, MathF.Abs(a.X) < 0.8f ? Vector3.UnitX : Vector3.UnitY)), MathF.PI);
        Vector3 c = Vector3.Cross(a, b);
        return Quaternion.Normalize(new Quaternion(c, 1 + d));
    }
}
