using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>The tables a bird is made from. Metres and degrees; angles in the plane of symmetry are 0 level ahead, 90 straight up.</summary>
internal static partial class Birds
{
    /// <summary>The outline of a trunk: how thick at seven places from the root of the tail to the root of the neck.</summary>
    private sealed record Trunk(float[] Top, float[] Low, float[] Half)
    {
        /// <summary>Most of them: full in the breast, tapering to the tail.</summary>
        public static readonly Trunk Egg = new([.17f, .31f, .42f, .48f, .49f, .45f, .36f], [.10f, .30f, .45f, .52f, .54f, .50f, .40f], [.30f, .62f, .86f, .98f, 1f, .90f, .66f]);
        /// <summary>Flat below, to float on.</summary>
        public static readonly Trunk Boat = new([.20f, .38f, .47f, .50f, .49f, .43f, .32f], [.10f, .36f, .47f, .50f, .50f, .49f, .42f], [.32f, .70f, .92f, 1f, .98f, .86f, .60f]);
        /// <summary>Long-legged ones: slim, deepest in front of the legs.</summary>
        public static readonly Trunk Slim = new([.22f, .38f, .47f, .50f, .48f, .42f, .30f], [.12f, .28f, .42f, .50f, .52f, .46f, .32f], [.34f, .66f, .90f, 1f, .97f, .80f, .50f]);
        /// <summary>Hunters: heavy in the breast and shoulders.</summary>
        public static readonly Trunk Chesty = new([.18f, .31f, .42f, .48f, .50f, .49f, .42f], [.12f, .27f, .40f, .49f, .53f, .54f, .48f], [.28f, .54f, .78f, .93f, 1f, .97f, .78f]);
    }

    /// <summary>
    /// A bill, along a middle line that bends as it goes. Up, Down and Wide are halves of Depth and Width along it;
    /// Bend is the slope against the head, degrees.
    /// </summary>
    private sealed record Beak(float Length, float Depth, float Width, float[] Up, float[] Down, float[] Wide, float[] Bend, Func<float, bool, uint> Ink)
    {
        /// <summary>How long the lower half is, of the upper one.</summary>
        public float Lower = 0.96f;
        /// <summary>How much of the upper half's bend the lower one follows.</summary>
        public float Follow = 1;
        /// <summary>Slope of the whole bill against the head.</summary>
        public float Slope = -6;
        /// <summary>Degrees it stands open.</summary>
        public float Gape = 0;
        public int Rows = 5, Sides = 6;
    }

    private sealed record LegForm
    {
        /// <summary>From where it leaves the belly to the ankle, from there to the foot, and the middle toe with its claw.</summary>
        public float Tibia = .05f, Tarsus = .06f, Toe = .05f;
        /// <summary>Radius of the bare leg, and of the feathers at the top.</summary>
        public float Thin = .004f, Thigh = .02f;
        /// <summary>How far down the feathers go: 1 to the ankle, 2 to the toes.</summary>
        public float Feathered = .85f;
        /// <summary>From the middle to a foot, and where the leg leaves the body: along it in shares of its length, below its axis in shares of its depth.</summary>
        public float Spread = .04f, Along = -.08f, Below = .30f;
        /// <summary>Where the foot stands ahead of the top of the leg.</summary>
        public float Ahead = .02f;
        /// <summary>1 straight, less crouching.</summary>
        public float Straight = .93f;
        public float Claw = .25f, Hind = .4f;
        public bool Web, TwoToes;
        public uint Ink = Tint.Rgb(.25f, .22f, .20f), Nail = Tint.Rgb(.10f, .09f, .08f), Feathers = Tint.White;
        /// <summary>Whether they trail behind the tail in flight rather than being tucked up.</summary>
        public bool Trail;
    }

    private sealed record WingForm
    {
        /// <summary>From tip to tip, and from front to back at the elbow.</summary>
        public float Span = 1, Chord = .2f;
        /// <summary>How much of a wing is arm, the rest is hand.</summary>
        public float Arm = .45f;
        /// <summary>0 a pointed wing, 1 a round one.</summary>
        public float Round = .5f;
        /// <summary>0 none, 1 the ends of the hand feathers stand apart like fingers.</summary>
        public float Fingers;
        public int Primaries = 8, Secondaries = 6;
        /// <summary>How far the hand is swept back, and how the arm and the hand are held when gliding: degrees above level.</summary>
        public float Sweep = 12, Rise = 6, Droop = 0;
        /// <summary>How far it beats to each side, how much it closes on the way up, and on still wings.</summary>
        public float Beat = 42, Close = .55f, Glide = .08f;
        /// <summary>Closes its wings altogether for a part of the cycle.</summary>
        public bool Bounds;
        /// <summary>Folded: its length, how much of that the hand feathers stick out beyond the rest, and how far down the side it reaches (0 .. 1).</summary>
        public float Folded = .3f, Beyond = .3f, Down = .58f;
        /// <summary>Height of the folded tips over the body's axis, in shares of its depth.</summary>
        public float Tips = .25f;
        /// <summary>How far behind the breast the folded wing begins, in shares of the body.</summary>
        public float From = .10f;
        public WingInk Ink = new();
    }

    private sealed record WingInk
    {
        public uint Coverts = Tint.Grey(.5f);
        public uint? Greater, Shoulder, Secondaries, Tertials, Primaries, Tips, Edge, Patch, UnderCoverts, UnderSecondaries, UnderPrimaries, UnderTips;
        /// <summary>Where the colour of the tips begins along a hand feather, and on how many of the outer ones there is any (share).</summary>
        public float TipFrom = .72f, TipShare = 1;
        /// <summary>A light spot just before the very end of the outer feathers.</summary>
        public uint? Mirror;

        public uint HandCoverts => Greater ?? Coverts;
        public uint Second => Secondaries ?? Coverts;
        public uint Prime => Primaries ?? Second;
        public uint Third => Tertials ?? Second;
        public uint Under => UnderCoverts ?? Tint.Mix(Coverts, Tint.White, .3f);
        public uint UnderSecond => UnderSecondaries ?? Tint.Mix(Second, Tint.White, .25f);
        public uint UnderPrime => UnderPrimaries ?? Tint.Mix(Prime, Tint.White, .2f);
    }

    private sealed record TailForm
    {
        public float Length = .1f, Width = .06f;
        /// <summary>Degrees from the outermost feather to the other when folded, and in flight.</summary>
        public float Shut = 8, Open = 45;
        /// <summary>How much shorter the outer feathers are than the middle ones; below 0 it is forked.</summary>
        public float Wedge = .1f;
        /// <summary>Slope against the body on foot, and in flight.</summary>
        public float Slope = -4, Flight = 0;
        public int Feathers = 7;
        /// <summary>Colour, by how far along (0 .. 1) and how far to the side (0 .. 1), from above or below.</summary>
        public Func<float, float, bool, uint> Ink = (_, _, _) => Tint.Grey(.4f);
        /// <summary>Metres the ends of the outer feathers bend outward, like a lyre.</summary>
        public float Lyre;
        /// <summary>How narrow the outer feathers are towards the end, 1 like the rest.</summary>
        public float Streamer = 1;
    }

    private sealed record EyeForm(float Radius, uint Iris)
    {
        /// <summary>Where it is: along the head (0 nape, 1 root of the bill) and round it (0 crown, 1 throat).</summary>
        public float Along = .60f, Round = .37f;
        public uint? Rim;
        /// <summary>A bony ledge over it, which gives eagles their look: how far it stands out, in radii of the eye.</summary>
        public float Brow;
        public float Pupil = .62f;
        /// <summary>Looks this many degrees ahead rather than straight to the side.</summary>
        public float Ahead = 7;
    }

    private sealed record Form
    {
        // The trunk, from the root of the tail to that of the neck.
        public float Body = .25f, Deep = .14f, Wide = .13f;
        public Trunk Trunk = Trunk.Egg;
        /// <summary>How the body is carried on foot, afloat and in flight.</summary>
        public float Carriage = 8, Afloat = 3, Aloft = 2;
        /// <summary>How deep it lies in the water, in shares of its depth.</summary>
        public float Draught = .32f;
        /// <summary>How far the root of the neck lies above the body's axis, in shares of its depth.</summary>
        public float Rise = .12f;

        public float Neck = .08f;
        /// <summary>Radius of the neck at its root, halfway and at the head; the root is that of the trunk if 0.</summary>
        public float NeckLow = 0, NeckMid = .04f, NeckTop = .032f;
        /// <summary>Slopes of the neck from its root to the head, standing, in flight, afloat, and reaching down.</summary>
        public float[] Stand = [40, 70, 70, 50], Flight = [10, 5, 5, 5], Swims = [], Reach = [-10, -50, -70, -60];
        public float HeadLevel = -4, HeadFlight = -4, HeadReach = -70;
        /// <summary>How far the body tips when it feeds.</summary>
        public float Bow = -18;

        /// <summary>From the nape to the root of the bill, crown to throat, and side to side.</summary>
        public float Head = .07f, HeadDeep = .06f, HeadWide = .05f;
        /// <summary>Crown, throat and half width at a quarter, a half and three quarters of the head, in halves of those.</summary>
        public float[] Crown = [.92f, 1.02f, .86f], Throat = [.90f, .98f, .92f], Cheek = [.90f, 1f, .84f];

        public required Beak Beak;
        public required EyeForm Eye;
        public required LegForm Leg;
        public required WingForm Wing;
        public TailForm Tail = new();

        /// <summary>
        /// Colour of the trunk (0 .. 1, tail to neck), the neck (1 .. 2) and the head (2 .. 3), by how far round
        /// (0 back .. 1 belly).
        /// </summary>
        public required Func<float, float, uint> Coat;
        /// <summary>Places along it where the colour changes at once.</summary>
        public float[] Cuts = [];
        /// <summary>Where a sharp line runs along the body, how far round.</summary>
        public Func<float, float>? Line;
        /// <summary>What the trunk and the neck are covered with: Fur is smooth plumage, Feather shows every single one.</summary>
        public KitMaterial Plumage = KitMaterial.Fur;
        /// <summary>From here on it is bare skin.</summary>
        public float Bare = 9;
        /// <summary>How much finer the feathers are than those of the skin, which are 5 cm.</summary>
        public float Grain = 2.4f;

        /// <summary>Metres in one cycle.</summary>
        public float Walk = .3f, Fly = 3.5f, Glide = 20, Swim = .5f, Run = 0;
        /// <summary>Keeps its head still in the world at each step, and jerks it on: metres.</summary>
        public float Nod;
        public bool Hops;
        /// <summary>Has a train to put up.</summary>
        public bool Showy;
        /// <summary>Stiff blades in the place of wings.</summary>
        public bool Flippers;
        /// <summary>Rests with one leg drawn up.</summary>
        public bool OneLegged;
        /// <summary>What it feeds like: how far down it is in each of the eight poses.</summary>
        public float[] Pecks = [1, .82f, 1, .86f, 1, .55f, .5f, .8f];
        /// <summary>What it has that others have not; drawn after the rest, for a detail level.</summary>
        public Action<BirdMesh, Figure, int>? Extra;
        /// <summary>Size of this one against the measurements above.</summary>
        public float Scale = 1;

        /// <summary>A young one: a bigger head and eyes, a shorter bill, neck, wing and tail, and longer legs for its size.</summary>
        public Form Young(float scale, Func<float, float, uint> coat, uint? feathers = null, uint? bill = null)
        {
            WingInk ink = feathers is { } w ? new WingInk { Coverts = w, Secondaries = Tint.Scale(w, .85f), Primaries = Tint.Scale(w, .7f) } : Wing.Ink;
            Func<float, float, bool, uint> tail = feathers is { } t ? (_, _, _) => Tint.Scale(t, .8f) : Tail.Ink;
            return this with
            {
                Scale = scale, Coat = coat, Cuts = [], Line = null,
                Head = Head * 1.14f, HeadDeep = HeadDeep * 1.2f, HeadWide = HeadWide * 1.2f, NeckMid = NeckMid * 1.12f, NeckTop = NeckTop * 1.16f, Neck = Neck * .92f,
                Eye = Eye with { Radius = Eye.Radius * 1.16f, Iris = Tint.Mix(Eye.Iris, Tint.Rgb(.22f, .16f, .10f), .6f) },
                Beak = Beak with { Length = Beak.Length * .82f, Depth = Beak.Depth * .95f, Ink = bill is { } b ? (_, up) => up ? b : Tint.Scale(b, .9f) : Beak.Ink },
                Leg = Leg with { Thin = Leg.Thin * 1.12f },
                Wing = Wing with { Span = Wing.Span * .92f, Beyond = Wing.Beyond * .7f, Folded = Wing.Folded * .92f, Ink = ink },
                Tail = Tail with { Length = Tail.Length * .75f, Ink = tail, Lyre = 0, Wedge = MathF.Max(Tail.Wedge, 0), Streamer = 1 }
            };
        }
    }

    /// <summary>A smooth line through values evenly spaced over 0 .. 1.</summary>
    private static float Curve(ReadOnlySpan<float> v, float t)
    {
        float x = Math.Clamp(t, 0, 1) * (v.Length - 1);
        int i = Math.Min((int)x, v.Length - 2);
        float f = x - i, a = v[i], b = v[i + 1], ta = i > 0 ? (b - v[i - 1]) / 2 : b - a, tb = i + 2 < v.Length ? (v[i + 2] - a) / 2 : b - a;
        // Flat at a turning point, so that it never swings past a value.
        if (i > 0 && (a - v[i - 1]) * (b - a) <= 0) ta = 0;
        if (i + 2 < v.Length && (b - a) * (v[i + 2] - b) <= 0) tb = 0;
        float f2 = f * f, f3 = f2 * f;
        return a * (2 * f3 - 3 * f2 + 1) + ta * (f3 - 2 * f2 + f) + b * (3 * f2 - 2 * f3) + tb * (f3 - f2);
    }

    /// <summary>Straight from one of the eight poses to the next, and from the last to the first.</summary>
    private static float Keyed(ReadOnlySpan<float> pose, float phase)
    {
        float x = (phase - MathF.Floor(phase)) * pose.Length;
        int i = (int)x % pose.Length;
        return Mix(pose[i], pose[(i + 1) % pose.Length], x - (int)x);
    }

    private static float Mix(float a, float b, float t) => a + (b - a) * t;

    private static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static float Rad(float degrees) => degrees * (MathF.PI / 180);

    /// <summary>A direction in the plane of symmetry.</summary>
    private static Vector3 Slope(float radians) => new(0, MathF.Sin(radians), MathF.Cos(radians));

    private static uint Rgb(float r, float g, float b) => Tint.Rgb(r, g, b);
}
