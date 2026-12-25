using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours: birds of the sea and of open water.</summary>
internal static partial class Birds
{
    private static uint Blend(uint a, uint b, float t) => Tint.Mix(a, b, Math.Clamp(t, 0, 1));

    // ---- bills that several have ----

    private static Beak Dagger(float length, float depth, float width, Func<float, bool, uint> ink) =>
        new(length, depth, width, [1, .74f, .54f, .34f, .12f], [1, .80f, .60f, .36f, .10f], [1, .70f, .50f, .32f, .12f], [0, 0, 0, 0, 0], ink) { Slope = -3, Lower = .98f };

    private static Beak Hooked(float length, float depth, float width, Func<float, bool, uint> ink) =>
        new(length, depth, width, [.95f, 1.08f, 1.06f, .78f, .24f], [.85f, .74f, .62f, .44f, .12f], [1, .84f, .62f, .40f, .14f], [4, -2, -22, -62, -100], ink)
        { Lower = .70f, Follow = .22f, Slope = -8, Rows = 6 };

    private static Beak Strong(float length, float depth, float width, Func<float, bool, uint> ink) =>
        new(length, depth, width, [.95f, 1.02f, .96f, .66f, .18f], [1, .88f, .74f, .48f, .12f], [1, .78f, .56f, .36f, .12f], [5, 1, -7, -18, -34], ink) { Follow = .35f, Slope = -7 };

    private static Beak Flat(float length, float depth, float width, Func<float, bool, uint> ink) =>
        new(length, depth, width, [1, .66f, .40f, .32f, .20f], [.8f, .55f, .36f, .28f, .12f], [.80f, .80f, .94f, 1.06f, .72f], [-10, -6, 2, 6, -4], ink) { Slope = -16, Lower = .95f };

    // ---- species ----

    private static Form Gull(int who)
    {
        uint white = Rgb(1, 1, .99f), grey = who == 2 ? Rgb(.20f, .21f, .23f) : Rgb(.62f, .66f, .70f), black = Rgb(.09f, .09f, .10f), yellow = Rgb(.95f, .74f, .22f);
        var adult = new Form
        {
            Body = .27f, Deep = .150f, Wide = .145f, Carriage = 5, Aloft = 1, Rise = .14f, Trunk = Trunk.Boat, Draught = .24f,
            Neck = .080f, NeckMid = .044f, NeckTop = .035f, Stand = [30, 64, 68, 48], Flight = [8, 4, 4, 2], Reach = [-10, -40, -62, -50], HeadReach = -56, Bow = -26,
            Head = .080f, HeadDeep = .064f, HeadWide = .054f, Crown = [.94f, 1.0f, .82f], Throat = [.96f, .98f, .88f],
            Beak = new(.056f, .0205f, .015f, [1, .95f, .94f, .90f, .30f], [1, .92f, 1.10f, .66f, .14f], [1, .78f, .62f, .46f, .16f], [0, 0, -5, -26, -64],
                       (t, up) => !up && t > .42f && t < .74f ? Rgb(.84f, .22f, .12f) : t < .1f ? Tint.Scale(yellow, .92f) : yellow) { Follow = .12f, Lower = .92f, Slope = -7 },
            Eye = new(.0050f, Rgb(.90f, .84f, .52f)) { Rim = Rgb(.80f, .45f, .15f), Along = .60f, Round = .36f, Pupil = .50f },
            Leg = new() { Tibia = .055f, Tarsus = .066f, Toe = .060f, Thin = .0042f, Thigh = .030f, Feathered = .68f, Spread = .036f, Below = .34f, Web = true, Ink = who == 2 ? Rgb(.88f, .72f, .28f) : Rgb(.86f, .62f, .56f), Feathers = white, Hind = .22f },
            Wing = new()
            {
                Span = 1.42f, Chord = .19f, Arm = .47f, Round = .04f, Fingers = .12f, Primaries = 9, Secondaries = 7, Sweep = 24, Rise = 9, Droop = -14, Beat = 38, Close = .55f, Glide = .06f,
                Folded = .43f, Beyond = .36f, Down = .60f, Tips = .30f,
                Ink = new() { Coverts = grey, Tertials = grey, Secondaries = grey, Primaries = Tint.Mix(grey, white, .12f), Tips = black, TipFrom = .42f, TipShare = .62f, Edge = white, Mirror = white,
                              UnderCoverts = white, UnderSecondaries = Rgb(.88f, .89f, .91f), UnderPrimaries = Rgb(.86f, .87f, .89f), UnderTips = Rgb(.16f, .16f, .18f) }
            },
            Tail = new() { Length = .15f, Width = .080f, Shut = 6, Open = 62, Wedge = .06f, Slope = 1, Ink = (_, _, _) => white },
            Coat = (s, a) => s is > .10f and < .95f && a < .30f ? grey : s < .1f || a > .8f ? Rgb(.97f, .97f, .97f) : white, Cuts = [.95f],
            Walk = .28f, Fly = 3.4f, Glide = 26, Swim = .5f, Nod = .012f, Grain = 2.1f, Scale = who == 2 ? 1.12f : who == 0 ? .95f : 1
        };
        if (who < 3) return adult;
        uint brown = Rgb(.54f, .47f, .39f), pale = Rgb(.80f, .75f, .67f), dusk = Rgb(.24f, .21f, .19f);
        return adult.Young(.84f, (s, a) => s > 2 ? Blend(brown, pale, a * .9f + .1f) : Blend(brown, pale, Smooth(.35f, .9f, a) * .8f + .25f * MathF.Sin(s * 40 + a * 9)), brown, dusk) with
        {
            Wing = adult.Wing with { Span = 1.34f, Ink = new() { Coverts = Rgb(.60f, .52f, .43f), Greater = pale, Secondaries = Rgb(.38f, .32f, .27f), Primaries = dusk, UnderCoverts = brown, UnderPrimaries = Rgb(.48f, .43f, .38f) } },
            Tail = adult.Tail with { Length = .13f, Ink = (x, _, _) => x > .8f ? dusk : pale },
            Leg = adult.Leg with { Ink = Rgb(.62f, .50f, .46f), Feathers = pale }
        };
    }

    private static Form Puffin(int who)
    {
        uint white = Rgb(.98f, .97f, .95f), black = Rgb(.10f, .095f, .10f), orange = Rgb(.92f, .42f, .12f), slate = Rgb(.28f, .32f, .38f), cream = Rgb(.95f, .80f, .48f), red = Rgb(.80f, .22f, .10f);
        // The white of the breast ends in a sharp line at the collar and along the flank.
        float Line(float s) => s < .85f ? Mix(.50f, .56f, s / .85f) : s < 2 ? Mix(.56f, .62f, Smooth(.85f, 1.2f, s)) : .5f;
        uint Coat(float s, float a) => s < 1.0f ? a < Line(s) ? black : white : s < 2.12f ? black : a < .19f || a > .84f ? black : s < 2.36f ? Rgb(.70f, .70f, .72f) : Rgb(.92f, .91f, .90f);
        var adult = new Form
        {
            Body = .135f, Deep = .098f, Wide = .100f, Carriage = 46, Afloat = 4, Aloft = 4, Rise = .10f, Trunk = Trunk.Boat, Draught = .38f,
            Neck = .045f, NeckMid = .036f, NeckTop = .031f, Stand = [60, 66, 56, 30], Flight = [8, 6, 4, 0], Swims = [30, 62, 60, 30], Reach = [10, -30, -50, -50], HeadReach = -50, Bow = -50,
            Head = .052f, HeadDeep = .058f, HeadWide = .044f, Crown = [.92f, 1.02f, .92f], Throat = [.95f, 1, .92f],
            Beak = new(.046f, .040f, .015f, [1, 1.02f, .86f, .54f, .16f], [1, .86f, .62f, .36f, .10f], [1, .86f, .66f, .42f, .16f], [2, -2, -12, -26, -40],
                       (t, _) => t < .08f ? cream : t < .38f ? slate : t < .48f ? cream : red) { Follow = .5f, Slope = -8, Rows = 6 },
            Eye = new(.0036f, Rgb(.35f, .22f, .14f)) { Rim = red, Along = .56f, Round = .335f },
            Leg = new() { Tibia = .026f, Tarsus = .030f, Toe = .042f, Thin = .0034f, Thigh = .017f, Feathered = .8f, Spread = .026f, Along = -.26f, Below = .36f, Web = true, Ink = orange, Feathers = white, Hind = .0f },
            Wing = new() { Span = .58f, Chord = .092f, Arm = .42f, Round = .12f, Primaries = 7, Secondaries = 5, Sweep = 20, Rise = 4, Beat = 44, Close = .45f, Folded = .165f, Beyond = .24f, Down = .46f, Tips = .22f,
                           Ink = new() { Coverts = black, Primaries = Rgb(.13f, .12f, .12f), UnderCoverts = Rgb(.42f, .41f, .42f), UnderSecondaries = Rgb(.36f, .35f, .36f), UnderPrimaries = Rgb(.34f, .33f, .34f) } },
            Tail = new() { Length = .045f, Width = .045f, Shut = 14, Open = 60, Feathers = 5, Ink = (_, _, _) => black },
            Coat = Coat, Line = Line, Cuts = [1.0f, 2.12f], Walk = .12f, Fly = 2.0f, Swim = .3f, Grain = 4
        };
        return who switch
        {
            3 => adult.Young(.86f, (s, a) => s > 2.12f && a is > .19f and < .84f ? Rgb(.52f, .52f, .54f) : Coat(s, a), Rgb(.17f, .16f, .16f), Rgb(.36f, .28f, .25f)) with { Line = Line, Cuts = [1, 2.12f], Beak = adult.Beak with { Depth = .028f, Length = .038f, Ink = (t, _) => t < .5f ? Rgb(.30f, .29f, .31f) : Rgb(.55f, .30f, .20f) } },
            0 => adult with { Scale = .95f },
            _ => adult
        };
    }

    private static Form Cormorant(int who)
    {
        uint black = Rgb(.115f, .115f, .13f), bronze = Rgb(.24f, .20f, .16f), white = Rgb(.92f, .91f, .88f), yellow = Rgb(.88f, .66f, .26f);
        uint Coat(float s, float a) => s > 2.55f && a > .42f ? yellow : s > 2.22f && a > .58f || s is > 1.9f and < 2.4f && a > .80f ? white : s < .9f && a < .3f ? bronze : who == 1 && s is < .3f and > .1f && a is > .5f and < .75f ? white : black;
        var adult = new Form
        {
            Body = .36f, Deep = .165f, Wide = .165f, Carriage = 44, Afloat = -2, Aloft = 3, Trunk = Trunk.Slim, Draught = .62f, Rise = .10f,
            Neck = .25f, NeckMid = .037f, NeckTop = .029f, Stand = [66, 96, 92, 44], Flight = [14, 12, 6, 0], Swims = [34, 84, 88, 36], Reach = [10, -30, -70, -66], Bow = -44,
            HeadLevel = 12, Head = .095f, HeadDeep = .056f, HeadWide = .048f, Crown = [.86f, .86f, .72f], Throat = [.92f, .92f, .86f],
            Beak = new(.070f, .019f, .016f, [1, .66f, .56f, .62f, .24f], [1, .78f, .58f, .42f, .16f], [1, .72f, .52f, .42f, .18f], [0, 0, 0, -22, -86], (t, up) => t < .28f ? Blend(yellow, Rgb(.62f, .60f, .54f), t * 2) : up ? Rgb(.48f, .46f, .42f) : Rgb(.72f, .66f, .52f)) { Follow = .1f, Lower = .92f, Slope = -4 },
            Eye = new(.0050f, Rgb(.10f, .48f, .42f)) { Along = .60f, Round = .38f },
            Leg = new() { Tibia = .055f, Tarsus = .060f, Toe = .088f, Thin = .0064f, Thigh = .036f, Feathered = .8f, Spread = .046f, Along = -.30f, Below = .30f, Web = true, Ink = Rgb(.14f, .13f, .13f), Feathers = black },
            Wing = new() { From = .19f, Span = 1.42f, Chord = .215f, Arm = .50f, Round = .36f, Fingers = .32f, Primaries = 9, Secondaries = 7, Sweep = 14, Rise = 5, Beat = 36, Close = .45f, Folded = .335f, Beyond = .18f, Down = .54f, Tips = .34f,
                           Ink = new() { Coverts = bronze, Greater = Rgb(.17f, .15f, .14f), Secondaries = black, Primaries = black, UnderCoverts = black, UnderSecondaries = Rgb(.17f, .17f, .18f), UnderPrimaries = Rgb(.19f, .19f, .20f) } },
            Tail = new() { Length = .185f, Width = .075f, Shut = 12, Open = 48, Wedge = .30f, Slope = -6, Ink = (_, _, _) => black },
            Coat = Coat, Walk = .25f, Fly = 3.2f, Glide = 18, Swim = .7f, Grain = 2.4f, Scale = who == 0 ? .94f : 1
        };
        return who < 3 ? adult : adult.Young(.88f, (s, a) => Blend(Rgb(.30f, .25f, .21f), Rgb(.84f, .80f, .74f), Smooth(.5f, .8f, a) * (s > 2.6f ? .3f : 1)), Rgb(.30f, .25f, .21f), Rgb(.55f, .47f, .36f));
    }

    private static Form Pelican(int who)
    {
        uint white = Rgb(.99f, .97f, .94f), black = Rgb(.13f, .12f, .12f), pouch = Rgb(.94f, .66f, .28f), bill = Rgb(.66f, .64f, .62f), face = Rgb(.94f, .74f, .62f);
        uint Coat(float s, float a) => s > 2.5f && a is > .24f and < .74f ? face : s is > .84f and < 1.05f && a > .66f ? Rgb(.98f, .90f, .72f) : white;
        var adult = new Form
        {
            Body = .56f, Deep = .29f, Wide = .30f, Carriage = 8, Aloft = 3, Trunk = Trunk.Boat, Draught = .24f, Rise = .16f,
            Neck = .46f, NeckMid = .052f, NeckTop = .040f, Stand = [30, 118, 100, 58], Flight = [30, 150, 80, 2], Swims = [26, 120, 104, 60], Reach = [0, 34, -20, -50], Bow = -12, HeadLevel = -26, HeadFlight = -8, HeadReach = -48,
            Head = .15f, HeadDeep = .090f, HeadWide = .078f, Crown = [.88f, .86f, .66f], Throat = [.90f, .92f, .92f],
            Beak = new(.36f, .055f, .050f, [.90f, .52f, .36f, .34f, .20f], [1.10f, 2.0f, 1.75f, .80f, .16f], [1, .92f, .86f, .92f, .40f], [0, 0, 1, -4, -56], (t, up) => up ? t > .93f ? Rgb(.86f, .30f, .20f) : Blend(bill, Rgb(.80f, .62f, .58f), t) : Blend(pouch, Rgb(.90f, .74f, .56f), t * .8f)) { Follow = .05f, Lower = .95f, Slope = -4, Rows = 7, Sides = 8 },
            Eye = new(.0075f, Rgb(.42f, .16f, .10f)) { Along = .62f, Round = .36f, Rim = Rgb(.90f, .62f, .48f) },
            Leg = new() { Tibia = .10f, Tarsus = .115f, Toe = .125f, Thin = .0098f, Thigh = .055f, Feathered = .75f, Spread = .085f, Along = -.12f, Below = .34f, Web = true, Ink = Rgb(.92f, .66f, .46f), Feathers = white },
            Wing = new() { Span = 2.9f, Chord = .40f, Arm = .56f, Round = .55f, Fingers = .75f, Primaries = 9, Secondaries = 11, Sweep = 10, Rise = 5, Droop = 2, Beat = 32, Close = .42f, Glide = .03f, Folded = .66f, Beyond = .12f, Down = .60f, Tips = .30f,
                           Ink = new() { Coverts = white, Secondaries = Rgb(.50f, .49f, .50f), Tertials = white, Primaries = black, UnderCoverts = white, UnderSecondaries = black, UnderPrimaries = black } },
            Tail = new() { Length = .17f, Width = .17f, Shut = 14, Open = 50, Ink = (_, _, _) => white },
            Coat = Coat, Walk = .40f, Fly = 5.2f, Glide = 40, Swim = .9f, Grain = 1.5f, Scale = who == 0 ? .90f : 1,
            Extra = (m, g, lod) => { if (lod == 0) Plume(m, g, 2.12f, .10f, 172, .10f, .022f, .35f, white, white); }
        };
        return who < 3 ? adult : adult.Young(.86f, (s, a) => Blend(Rgb(.62f, .55f, .47f), white, Smooth(.4f, .85f, a)), Rgb(.55f, .47f, .39f)) with { Extra = null };
    }

    private static Form Albatross(int who)
    {
        uint white = Rgb(1, 1, .99f), black = Rgb(.12f, .115f, .115f), pink = Rgb(.94f, .74f, .64f), grey = Rgb(.70f, .71f, .72f);
        uint Coat(float s, float a) => s is > .3f and < .85f && a < .25f ? Rgb(.93f, .93f, .92f) : white;
        var adult = new Form
        {
            Body = .52f, Deep = .27f, Wide = .27f, Carriage = 6, Trunk = Trunk.Boat, Rise = .16f, Draught = .24f,
            Neck = .23f, NeckMid = .066f, NeckTop = .054f, Stand = [36, 86, 84, 46], Flight = [8, 4, 4, 0], Reach = [-6, -36, -60, -50], HeadReach = -50, Bow = -22,
            Head = .135f, HeadDeep = .105f, HeadWide = .088f, Crown = [.94f, 1, .84f],
            Beak = new(.155f, .044f, .032f, [1, .84f, .70f, .84f, .30f], [1, .86f, .74f, .66f, .14f], [1, .80f, .64f, .54f, .20f], [0, -2, 0, -28, -88], (t, _) => t > .86f ? Rgb(.88f, .74f, .60f) : pink) { Follow = .12f, Lower = .93f, Slope = -5, Rows = 6 },
            Eye = new(.0078f, Rgb(.16f, .10f, .07f)) { Along = .60f, Round = .36f, Rim = Rgb(.62f, .58f, .56f) },
            Leg = new() { Tibia = .105f, Tarsus = .115f, Toe = .150f, Thin = .0088f, Thigh = .052f, Feathered = .75f, Spread = .075f, Below = .34f, Web = true, Ink = Rgb(.84f, .70f, .66f), Feathers = white, Hind = 0 },
            // The arm is most of a very long and narrow wing.
            Wing = new() { Span = 3.25f, Chord = .225f, Arm = .60f, Round = .02f, Primaries = 9, Secondaries = 12, Sweep = 17, Rise = 5, Droop = -10, Beat = 25, Close = .30f, Glide = .02f, Folded = .72f, Beyond = .24f, Down = .56f, Tips = .30f,
                           Ink = new() { Coverts = who == 2 ? Rgb(.40f, .38f, .37f) : Rgb(.88f, .88f, .87f), Shoulder = white, Greater = who == 2 ? black : grey, Secondaries = black, Tertials = who == 2 ? black : Rgb(.52f, .51f, .51f), Primaries = black, UnderCoverts = white, UnderSecondaries = Rgb(.93f, .93f, .92f), Edge = black, UnderPrimaries = Rgb(.86f, .86f, .86f), UnderTips = black, TipFrom = .55f, TipShare = .75f } },
            Tail = new() { Length = .16f, Width = .15f, Shut = 10, Open = 52, Ink = (x, _, _) => who == 2 && x > .7f ? black : white },
            Coat = Coat, Walk = .43f, Fly = 5.6f, Glide = 60, Swim = .8f, Grain = 1.5f, Scale = who == 0 ? .94f : 1
        };
        return who < 3 ? adult : adult.Young(.90f, (s, a) => s > 2 && a > .3f ? Rgb(.92f, .90f, .88f) : Blend(Rgb(.36f, .31f, .28f), Rgb(.62f, .57f, .52f), a), Rgb(.33f, .29f, .26f));
    }
}
