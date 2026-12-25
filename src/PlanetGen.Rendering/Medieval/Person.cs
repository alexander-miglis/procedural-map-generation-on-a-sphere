using System.Numerics;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Society;

namespace PlanetGen.Rendering.Medieval;

/// <summary>
/// One particular person, close enough to be looked in the eye: what they are made of, and how they move.
/// Everything about them follows from the <see cref="Figure"/> and their age.
/// </summary>
public sealed class Person
{
    private readonly Dress _dress;
    private readonly Doing _doing;
    private readonly long _who;
    private readonly PersonRig _rig;
    private readonly PersonRig.Hold[] _holds = new PersonRig.Hold[2];
    private PersonRig.Stance[]? _steps;
    private readonly double _round;
    private readonly int _age;
    private readonly float _head;

    /// <summary>Built when it is first asked for, which any thread may do.</summary>
    public PersonMesh Mesh { get; }
    public int BoneCount => _rig.BoneCount;
    /// <summary>Metres of the world to a metre of the mesh.</summary>
    public float Scale => _dress.Height / 1.7f;

    internal Person(PersonAssets assets, PersonRig rig, in Figure who, RealmColours colours, int age)
    {
        (_who, _doing, _rig, _age) = (who.Who, who.Doing, rig, age);
        _dress = Dress.Of(who.Role, who.Woman, who.Look, colours, age).For(who.Doing);
        _round = Townsfolk.Round(who.Role, who.Woman, who.Doing, age);
        // The bodies of the boy and the girl are those of somebody of nine.
        _head = _dress.Years > 0 ? (float)(Stature.Head(_dress.Years) / Stature.Head(MadeAt)) : 0;
        Body = PersonOutfit.BodyOf(assets, _dress, who, age);
        var s = new PersonStitcher(rig, Body);
        new PersonOutfit(s, assets, rig, Body, _dress, who, age).PutOn();
        Mesh = s.Done();
        for (int i = 0; i < 2; i++)
            _holds[i] = (i == 0 ? _dress.Left : _dress.Right) switch { Thing.None => PersonRig.Hold.Nothing, Thing.Hoop or Thing.Knuckles or Thing.Faggot => PersonRig.Hold.Nothing, Thing.Bowl or Thing.Book or Thing.Doll => PersonRig.Hold.Palm, _ => PersonRig.Hold.Shaft };
    }

    private Person(Person other, in Figure who, Dress dress)
    {
        (_who, _doing, _rig, _dress, _holds, Mesh, Body, _age, _head) = (who.Who, who.Doing, other._rig, dress, other._holds, other.Mesh, other.Body, other._age, other._head);
        _round = Townsfolk.Round(who.Role, who.Woman, who.Doing, _age);
    }

    /// <summary>
    /// The same person, in what they are made of now, at something else.
    /// </summary>
    /// <param name="same">Whether that is also what they wear and hold for it. If not this will do for the moment it takes to change.</param>
    public Person As(in Figure who, RealmColours colours, out bool same)
    {
        Dress dress = Dress.Of(who.Role, who.Woman, who.Look, colours, _age).For(who.Doing);
        same = dress == _dress;
        return new Person(this, who, dress);
    }

    internal int Body { get; }

    private const int MadeAt = 9;

    private double Chance(int what, long when = 0) => Geo.Hash(_who, what, when);

    /// <summary>Where all bones are at a moment.</summary>
    /// <param name="moved">See <see cref="Figure.Moved"/>.</param>
    /// <param name="seconds">The clock on the wall, for what goes on whatever they do.</param>
    public void Bones(double moved, double seconds, Span<Matrix4x4> to)
    {
        double phase = moved / _round;
        float at = _doing is Doing.Fall ? (float)Math.Clamp(phase, 0, 7 / 8.0) : (float)(phase - Math.Floor(phase));
        PersonRig.Stance s = PersonRig.At(_dress, _doing, at, ref _steps);
        if (_doing is Doing.Walk or Doing.Run or Doing.Carry or Doing.Hoop or Doing.Fetch or Doing.Drive) Gait(s, at);
        if (_doing is Doing.Stand or Doing.Guard or Doing.Talk && (_dress.Cape is Dress.Capes.Long or Dress.Capes.Short)) Cloaked(s);
        _rig.Solve(s, Body, Alive(seconds), _holds, _dress.Barefoot ? 0 : 0.008f, true, to);
    }

    /// <summary>
    /// Nobody walks quite like anybody else. The feet are left where the pose has them, or they would slide; what differs
    /// is how much the hips sway and the shoulders turn, how upright they are and how far the arms swing.
    /// </summary>
    private void Gait(PersonRig.Stance s, float at)
    {
        float sway = (float)(Chance(20) - 0.4) * 0.030f, turn = (float)(Chance(21) - 0.5) * 0.14f, lean = (float)(Chance(22) - 0.5) * 0.10f, swing = 0.7f + 0.6f * (float)Chance(23), wave = MathF.Sin(at * MathF.Tau);
        Matrix4x4 About(Vector3 p, Matrix4x4 m) => Matrix4x4.CreateTranslation(-p) * m * Matrix4x4.CreateTranslation(p);
        var aside = Matrix4x4.CreateTranslation(sway * wave, 0, 0);
        s.Hips *= aside;
        Matrix4x4 upper = About(s.Hips.Translation, Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateRotationY(turn * wave));
        s.Chest = s.Chest * aside * upper;
        s.Skull = s.Skull * aside * About(s.Hips.Translation, Matrix4x4.CreateRotationX(lean * 0.4f));
        for (int i = 0; i < 2; i++)
        {
            // Hands that carry something have it where it was.
            if ((i == 0 ? _dress.Left : _dress.Right) != Thing.None || _doing == Doing.Carry) continue;
            Vector3 was = s.Shoulder[i], now = Vector3.Transform(was, aside * upper), arm = s.Wrist[i] - was, bend = s.Elbow[i] - was;
            s.Shoulder[i] = now;
            s.Wrist[i] = now + arm with { Z = arm.Z * swing };
            s.Elbow[i] = now + bend with { Z = bend.Z * swing };
        }
    }

    /// <summary>Nobody has their hands behind their back outside of their cloak: then they hang under it.</summary>
    private static void Cloaked(PersonRig.Stance s)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 down = Vector3.TransformNormal(-Vector3.UnitY, s.Chest), ahead = Vector3.TransformNormal(Vector3.UnitZ, s.Chest), aside = Vector3.TransformNormal(Vector3.UnitX, s.Chest) * (i == 0 ? 1 : -1);
            if (Vector3.Dot(s.Wrist[i] - s.Shoulder[i], ahead) > 0) continue;
            s.Elbow[i] = s.Shoulder[i] + down * 0.27f + aside * 0.02f - ahead * 0.02f;
            s.Wrist[i] = s.Elbow[i] + down * 0.24f + ahead * 0.07f;
            s.Hinge[i] = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitX, s.Chest));
            s.Pointed[i] = 0;
        }
    }

    /// <summary>Blinks, glances and small turns of the head: chance at whole numbers of the clock, and a smooth way between.</summary>
    private PersonRig.Life Alive(double seconds)
    {
        var life = new PersonRig.Life { HeadSize = _head };
        if (_doing is Doing.Dead) { life.Blink = 1; return life; }
        bool asleep = _doing == Doing.Lie;
        double t = seconds + Chance(1) * 1000;
        bool hard = _doing is Doing.Run or Doing.Fight or Doing.Hammer or Doing.Carry or Doing.Hoop or Doing.Gallop or Doing.Fence or Doing.Ring;
        life.Breath = (float)Math.Sin(t * (asleep ? 1.2 : hard ? 3.4 : 1.7) * (0.9 + 0.2 * Chance(9))) * (hard ? 1.6f : 1);

        // Every few seconds, at no fixed time, for a sixth of one.
        double beat = 2.6 + 2.2 * Chance(2), n = Math.Floor(t / beat), into = t - n * beat - Chance(3, (long)n) * (beat - 0.4);
        life.Blink = asleep ? 1 : (float)Math.Max(0, 1 - Math.Abs(into - 0.085) / 0.085);
        if (life.Blink > 0) life.Blink = life.Blink * life.Blink * (3 - 2 * life.Blink);
        if (asleep) return life;

        // The eyes jump and then rest; the head follows slowly, and less far.
        double pace = 1.1 + 0.9 * Chance(4), g = Math.Floor(t / pace);
        float Jump(int what, float far)
        {
            float a = (float)(Chance(what, (long)g - 1) - 0.5) * far, b = (float)(Chance(what, (long)g) - 0.5) * far, k = (float)Math.Clamp((t / pace - g) * pace / 0.06, 0, 1);
            return a + (b - a) * k * k * (3 - 2 * k);
        }
        life.GazeAcross = Jump(5, 0.5f);
        life.GazeUp = Jump(6, 0.18f) - 0.03f;
        life.HeadAcross = (float)(0.05 * Math.Sin(t * 0.43) + 0.04 * Math.Sin(t * 0.71 + 2));
        life.HeadUp = (float)(0.022 * Math.Sin(t * 0.53 + 1));
        life.HeadTilt = (float)(0.018 * Math.Sin(t * 0.37) + 0.05 * (Chance(7) - 0.5));
        // The whole choir on one breath; and whoever is up before the class says it by heart.
        if (_doing == Doing.Sing) life.Jaw = (float)(0.13 * Math.Max(0, Math.Sin(seconds * 0.9) + 0.75) * (0.75 + 0.25 * Math.Sin(seconds * 2.7)));
        if (_doing is Doing.Talk or Doing.Recite)
        {
            double syllable = Math.Sin(t * 17) * 0.5 + Math.Sin(t * 11.3 + 1) * 0.5, turnToSpeak = Math.Sin(t * 0.9 + Chance(8) * 6);
            life.Jaw = (float)(Math.Max(0, syllable) * Math.Clamp(turnToSpeak * 3, 0, 1) * 0.13);
        }
        return life;
    }
}

/// <summary>The people of a world: what they can be made of, once, and a way to make them.</summary>
public sealed class PersonMaker
{
    private readonly PersonRig _rig;
    public PersonAssets Assets { get; }

    public PersonMaker(PersonAssets assets)
    {
        Assets = assets;
        _rig = new PersonRig(assets);
    }

    public int BoneCount => _rig.BoneCount;

    public Person Make(in Figure who, RealmColours colours, int age) => new(Assets, _rig, who, colours, age);
}
