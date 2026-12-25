using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours: birds of fields, woods and roofs.</summary>
internal static partial class Birds
{
    private static Form Raven(int who)
    {
        uint black = Rgb(.095f, .095f, .115f), gloss = Rgb(.13f, .14f, .20f), horn = Rgb(.12f, .115f, .12f);
        uint Coat(float s, float a) => s < 1 && a < .4f ? gloss : a > .7f && s < 1 ? Rgb(.10f, .10f, .11f) : black;
        var adult = new Form
        {
            Body = .27f, Deep = .148f, Wide = .140f, Carriage = 22, Aloft = 2, Rise = .10f,
            Neck = .085f, NeckMid = .050f, NeckTop = .041f, Stand = [40, 54, 52, 28], Flight = [4, 2, 0, -4], Reach = [-14, -46, -62, -56], HeadReach = -56, Bow = -34,
            Head = .082f, HeadDeep = .064f, HeadWide = .054f, Crown = [.94f, .96f, .84f], Throat = [1.16f, 1.06f, .92f],
            Beak = Strong(.078f, .032f, .021f, (_, _) => horn),
            Eye = new(.0050f, Rgb(.16f, .10f, .07f)) { Along = .64f, Round = .37f, Rim = Rgb(.13f, .12f, .12f) },
            Leg = new() { Tibia = .062f, Tarsus = .066f, Toe = .062f, Thin = .0048f, Thigh = .028f, Feathered = .92f, Spread = .036f, Along = -.12f, Below = .30f, Ink = Rgb(.10f, .095f, .095f), Feathers = black, Claw = .30f, Hind = .7f },
            Wing = new() { Span = 1.32f, Chord = .225f, Arm = .46f, Round = .45f, Fingers = .75f, Primaries = 9, Secondaries = 7, Sweep = 10, Rise = 7, Droop = -2, Beat = 38, Close = .50f, Glide = .08f, Folded = .42f, Beyond = .28f, Down = .55f, Tips = .16f,
                           Ink = new() { Coverts = gloss, Greater = Rgb(.105f, .11f, .15f), Secondaries = Rgb(.12f, .125f, .175f), Primaries = black, UnderCoverts = black, UnderSecondaries = Rgb(.16f, .16f, .18f), UnderPrimaries = Rgb(.18f, .18f, .20f) } },
            Tail = new() { Length = .215f, Width = .085f, Shut = 7, Open = 50, Wedge = .32f, Slope = -3, Ink = (_, _, _) => gloss },
            Coat = Coat, Walk = .28f, Fly = 3.2f, Glide = 24, Nod = .022f, Grain = 2.4f, Scale = who == 0 ? .95f : 1
        };
        return who < 3 ? adult : adult.Young(.86f, (s, a) => Blend(Rgb(.15f, .135f, .13f), black, .5f), Rgb(.13f, .12f, .12f));
    }

    private static Form Rook(int who)
    {
        uint black = Rgb(.10f, .095f, .125f), gloss = Rgb(.155f, .135f, .215f), face = Rgb(.70f, .67f, .62f);
        // Bare and pale round the bill.
        uint Coat(float s, float a) => s > 2.70f ? a < .16f ? Blend(face, black, .5f) : face : s > 1 ? Blend(black, gloss, .6f) : a < .4f ? gloss : black;
        var adult = new Form
        {
            Body = .205f, Deep = .112f, Wide = .106f, Carriage = 26, Aloft = 2, Rise = .10f,
            Neck = .062f, NeckMid = .036f, NeckTop = .030f, Stand = [44, 60, 58, 34], Flight = [4, 2, 0, -4], Reach = [-12, -46, -62, -60], HeadReach = -62, Bow = -36,
            Head = .062f, HeadDeep = .052f, HeadWide = .040f, Crown = [.98f, 1.06f, .80f], Throat = [.96f, .96f, .86f],
            Beak = new(.058f, .021f, .0145f, [1, .88f, .70f, .44f, .12f], [1, .84f, .64f, .40f, .12f], [1, .74f, .52f, .34f, .12f], [2, 0, -5, -10, -16], (t, _) => Blend(Rgb(.60f, .57f, .53f), Rgb(.36f, .34f, .33f), t * 1.3f)) { Follow = .5f, Slope = -7 },
            Eye = new(.0042f, Rgb(.17f, .11f, .08f)) { Along = .60f, Round = .37f },
            Leg = new() { Tibia = .055f, Tarsus = .056f, Toe = .050f, Thin = .0037f, Thigh = .026f, Feathered = .92f, Spread = .029f, Along = -.12f, Below = .30f, Ink = Rgb(.11f, .10f, .10f), Feathers = black, Claw = .30f, Hind = .7f },
            Wing = new() { Span = .92f, Chord = .165f, Arm = .46f, Round = .40f, Fingers = .65f, Primaries = 9, Secondaries = 7, Sweep = 10, Rise = 7, Beat = 40, Close = .50f, Folded = .315f, Beyond = .26f, Down = .55f, Tips = .18f,
                           Ink = new() { Coverts = gloss, Greater = Rgb(.13f, .12f, .18f), Secondaries = Rgb(.14f, .125f, .19f), Primaries = black, UnderCoverts = black, UnderSecondaries = Rgb(.16f, .16f, .18f), UnderPrimaries = Rgb(.18f, .18f, .20f) } },
            Tail = new() { Length = .15f, Width = .064f, Shut = 7, Open = 48, Wedge = .16f, Slope = -3, Ink = (_, _, _) => gloss },
            Coat = Coat, Cuts = [2.70f], Walk = .23f, Fly = 2.8f, Glide = 18, Nod = .020f, Grain = 3.0f, Scale = who == 0 ? .95f : who == 2 ? .98f : 1
        };
        return who < 3 ? adult : adult.Young(.88f, (_, _) => black, Rgb(.13f, .12f, .13f), Rgb(.16f, .15f, .15f));
    }

    private static Form Pigeon(int who)
    {
        // The rock dove; one of them is a brown one of the dovecotes.
        bool brown = who == 2;
        uint grey = brown ? Rgb(.62f, .46f, .37f) : Rgb(.58f, .61f, .66f), slate = brown ? Rgb(.47f, .31f, .23f) : Rgb(.33f, .36f, .42f), pale = brown ? Rgb(.78f, .66f, .57f) : Rgb(.72f, .74f, .78f), bar = brown ? Rgb(.34f, .19f, .13f) : Rgb(.13f, .13f, .15f);
        uint green = brown ? Rgb(.46f, .34f, .28f) : Rgb(.20f, .42f, .33f), purple = Rgb(.44f, .27f, .42f), pink = Rgb(.80f, .30f, .28f);
        uint Coat(float s, float a) => s < .22f && a < .4f ? Rgb(.90f, .90f, .90f) : s > 2.0f ? slate : s > 1.3f ? Blend(slate, green, .75f) : s > .84f ? a < .16f ? slate : Blend(purple, grey, Smooth(1.1f, .8f, s) * .5f) : a < .3f ? pale : grey;
        var adult = new Form
        {
            Body = .160f, Deep = .108f, Wide = .100f, Carriage = 18, Aloft = 2, Rise = .16f, Trunk = Trunk.Chesty,
            Neck = .066f, NeckMid = .029f, NeckTop = .0225f, Stand = [50, 78, 80, 50], Flight = [6, 4, 2, 0], Reach = [-10, -46, -62, -58], HeadReach = -58, Bow = -28,
            Head = .043f, HeadDeep = .037f, HeadWide = .030f, Crown = [.94f, 1.02f, .84f],
            Beak = new(.022f, .0088f, .0075f, [1.25f, 1.02f, .72f, .60f, .20f], [.9f, .8f, .66f, .5f, .14f], [1.15f, .84f, .60f, .5f, .2f], [2, -2, -8, -20, -34], (t, up) => up && t < .30f ? Rgb(.88f, .86f, .83f) : Rgb(.25f, .23f, .24f)) { Follow = .5f, Slope = -10 },
            Eye = new(.0040f, Rgb(.86f, .42f, .14f)) { Along = .58f, Round = .365f, Rim = Rgb(.68f, .66f, .64f), Pupil = .50f },
            Leg = new() { Tibia = .032f, Tarsus = .033f, Toe = .034f, Thin = .0032f, Thigh = .020f, Feathered = .86f, Spread = .024f, Along = -.10f, Below = .32f, Ink = pink, Feathers = grey, Claw = .2f, Hind = .55f },
            Wing = new() { Span = .67f, Chord = .125f, Arm = .40f, Round = .16f, Fingers = .15f, Primaries = 9, Secondaries = 6, Sweep = 14, Rise = 9, Droop = 2, Beat = 50, Close = .50f, Glide = .08f, Folded = .228f, Beyond = .30f, Down = .58f, Tips = .20f,
                           Ink = new() { Coverts = pale, Greater = bar, Secondaries = pale, Edge = bar, Tertials = pale, Primaries = slate, Tips = Tint.Scale(slate, .75f), UnderCoverts = Rgb(.94f, .94f, .94f), UnderSecondaries = Rgb(.84f, .85f, .87f), UnderPrimaries = Rgb(.72f, .73f, .76f) } },
            Tail = new() { Length = .112f, Width = .056f, Shut = 5, Open = 76, Wedge = .06f, Slope = -3, Ink = (x, _, _) => x > .80f ? bar : grey },
            Coat = Coat, Walk = .155f, Fly = 2.2f, Glide = 14, Nod = .030f, Grain = 3.6f, Scale = who == 0 ? .95f : 1
        };
        return who < 3 ? adult : adult.Young(.84f, (s, a) => s > .8f ? slate : a < .3f ? pale : grey, pale, Rgb(.42f, .36f, .34f)) with { Eye = adult.Eye with { Iris = Rgb(.36f, .25f, .18f) } };
    }

    private static Form Sparrow(int who)
    {
        bool cock = who == 1;
        uint chestnut = Rgb(.46f, .25f, .13f), grey = Rgb(.50f, .49f, .47f), pale = Rgb(.76f, .72f, .66f), black = Rgb(.10f, .085f, .08f), buff = Rgb(.62f, .50f, .37f), streak = Rgb(.24f, .17f, .12f);
        uint Back(float s, float a) => MathF.Sin(a * 60 + s * 3) > .25f ? streak : cock ? chestnut : buff;
        uint Coat(float s, float a)
        {
            if (cock && a > .74f && s is > .92f and < 2.9f) return black;
            if (s > 2) return a < .22f ? cock ? grey : Rgb(.45f, .38f, .30f) : a < .46f && s < 2.82f ? cock ? chestnut : s > 2.3f && a < .34f ? Rgb(.80f, .70f, .55f) : Rgb(.55f, .47f, .38f) : cock ? Rgb(.84f, .82f, .78f) : pale;
            return a < .36f ? s < .16f ? grey : s < 1 ? Back(s, a) : cock ? chestnut : buff : pale;
        }
        var adult = new Form
        {
            Body = .075f, Deep = .050f, Wide = .048f, Carriage = 26, Aloft = 2, Rise = .08f,
            Neck = .014f, NeckMid = .0195f, NeckTop = .0165f, Stand = [44, 50, 44, 22], Flight = [2, 0, 0, 0], Reach = [0, -40, -60, -60], HeadReach = -56, Bow = -42,
            Head = .0255f, HeadDeep = .0262f, HeadWide = .0222f, Crown = [.96f, 1, .84f], Throat = [1, 1, .92f],
            Beak = new(.0125f, .0098f, .0084f, [1, .82f, .58f, .32f, .08f], [1, .84f, .60f, .32f, .08f], [1, .82f, .58f, .32f, .08f], [2, -4, -10, -16, -20], (_, up) => cock ? Rgb(.17f, .16f, .16f) : up ? Rgb(.48f, .39f, .30f) : Rgb(.72f, .58f, .38f)) { Slope = -8, Rows = 4 },
            Eye = new(.0025f, Rgb(.12f, .08f, .06f)) { Along = .60f, Round = .365f, Rim = Rgb(.22f, .17f, .14f) },
            Leg = new() { Tibia = .017f, Tarsus = .0185f, Toe = .0165f, Thin = .0011f, Thigh = .0082f, Feathered = .8f, Spread = .0105f, Along = -.10f, Below = .32f, Ink = Rgb(.62f, .46f, .38f), Feathers = pale, Claw = .28f, Hind = .8f },
            Wing = new() { Span = .235f, Chord = .054f, Arm = .40f, Round = .55f, Fingers = .15f, Primaries = 6, Secondaries = 4, Sweep = 10, Rise = 6, Beat = 58, Close = .75f, Bounds = true, Folded = .078f, Beyond = .20f, Down = .54f, Tips = .16f,
                           Ink = new() { Coverts = cock ? chestnut : buff, Greater = Rgb(.90f, .87f, .80f), Secondaries = Rgb(.37f, .28f, .21f), Tertials = streak, Primaries = Rgb(.32f, .25f, .20f), UnderCoverts = pale, UnderSecondaries = Rgb(.60f, .57f, .54f), UnderPrimaries = Rgb(.56f, .53f, .50f) } },
            Tail = new() { Length = .056f, Width = .022f, Shut = 6, Open = 40, Wedge = -.05f, Slope = 0, Feathers = 5, Ink = (_, _, _) => Rgb(.32f, .25f, .20f) },
            Coat = Coat, Hops = true, Walk = .10f, Fly = .72f, Grain = 9, Pecks = [1, .5f, 1, .55f, 1, .30f, .1f, .5f]
        };
        return who < 3 ? adult : adult.Young(.88f, (s, a) => a < .38f ? s < 1 ? Back(s, a) : buff : Rgb(.80f, .76f, .69f), null, Rgb(.88f, .74f, .40f));
    }

    private static Form Starling(int who)
    {
        uint black = Rgb(.115f, .115f, .125f), green = Rgb(.13f, .26f, .20f), purple = Rgb(.27f, .15f, .32f), spot = Rgb(.80f, .72f, .58f), yellow = Rgb(.90f, .74f, .30f);
        // Oily colours, and pale spots at the feathers' ends which wear off by spring.
        float spots = who switch { 1 => .15f, 0 => .32f, _ => .62f };
        uint Coat(float s, float a) => Blend(s > 1.3f ? Blend(purple, black, .3f) : s > .75f ? Blend(green, purple, a * .8f) : Blend(green, black, a), spot, spots * MathF.Pow(MathF.Max(0, MathF.Sin(s * 47) * MathF.Sin(a * 28 + s * 9)), 1.2f));
        var adult = new Form
        {
            Body = .098f, Deep = .061f, Wide = .058f, Carriage = 34, Aloft = 2, Rise = .08f,
            Neck = .022f, NeckMid = .0215f, NeckTop = .0180f, Stand = [48, 56, 50, 26], Flight = [2, 0, 0, 0], Reach = [0, -42, -62, -62], HeadReach = -62, Bow = -46,
            Head = .031f, HeadDeep = .0275f, HeadWide = .0225f, Crown = [.92f, .92f, .72f], Throat = [1, .98f, .84f],
            Beak = Dagger(.026f, .0078f, .0068f, (t, _) => who == 1 && t < .2f ? Rgb(.52f, .58f, .64f) : yellow) with { Rows = 4 },
            Eye = new(.0027f, Rgb(.13f, .09f, .07f)) { Along = .66f, Round = .385f, Rim = black },
            Leg = new() { Tibia = .023f, Tarsus = .029f, Toe = .026f, Thin = .0016f, Thigh = .0115f, Feathered = .84f, Spread = .0150f, Along = -.12f, Below = .32f, Ink = Rgb(.72f, .44f, .34f), Feathers = black, Claw = .26f, Hind = .75f },
            Wing = new() { Span = .39f, Chord = .076f, Arm = .40f, Round = .02f, Primaries = 6, Secondaries = 4, Sweep = 16, Rise = 6, Beat = 50, Close = .62f, Folded = .130f, Beyond = .34f, Down = .52f, Tips = .16f,
                           Ink = new() { Coverts = Blend(green, black, .45f), Greater = Blend(black, spot, .35f), Secondaries = Rgb(.20f, .18f, .17f), Tertials = Rgb(.22f, .20f, .18f), Primaries = Rgb(.18f, .16f, .155f), UnderCoverts = Rgb(.33f, .29f, .26f), UnderSecondaries = Rgb(.30f, .28f, .27f), UnderPrimaries = Rgb(.30f, .28f, .27f) } },
            Tail = new() { Length = .060f, Width = .028f, Shut = 6, Open = 44, Slope = 0, Feathers = 5, Ink = (_, _, _) => Rgb(.17f, .16f, .16f) },
            Coat = Coat, Walk = .105f, Fly = 1.15f, Nod = .012f, Grain = 7, Pecks = [1, .8f, 1, .85f, 1, .4f, .3f, .7f]
        };
        return who < 3 ? adult : adult.Young(.90f, (s, a) => a > .75f && s is > 1.6f and < 2.6f ? Rgb(.72f, .66f, .58f) : Rgb(.46f, .39f, .33f), Rgb(.42f, .35f, .30f), Rgb(.27f, .23f, .21f));
    }

    private static Form Swallow(int who)
    {
        uint blue = Rgb(.095f, .14f, .30f), cream = who == 1 ? Rgb(.93f, .80f, .68f) : Rgb(.94f, .88f, .80f), red = Rgb(.56f, .19f, .11f), black = Rgb(.12f, .12f, .14f);
        float Line(float s) => s < 2 ? .50f : .48f;
        uint Coat(float s, float a) => s > 2.70f && a < .32f ? red : a < Line(s) ? blue : s > 1.55f ? red : s > .98f ? blue : cream;
        var adult = new Form
        {
            Body = .070f, Deep = .039f, Wide = .040f, Carriage = 24, Aloft = 0, Rise = .06f,
            Neck = .010f, NeckMid = .0165f, NeckTop = .0145f, Stand = [38, 40, 34, 16], Flight = [2, 0, 0, 0], Reach = [0, -30, -50, -54], HeadReach = -50, Bow = -44,
            Head = .0225f, HeadDeep = .0215f, HeadWide = .0205f, Crown = [.92f, .90f, .72f],
            Beak = new(.0075f, .0056f, .0098f, [1, .8f, .6f, .4f, .1f], [1, .8f, .6f, .4f, .1f], [1, .8f, .5f, .28f, .08f], [0, -4, -10, -24, -40], (_, _) => black) { Rows = 3 },
            Eye = new(.0024f, Rgb(.10f, .07f, .06f)) { Along = .64f, Round = .38f, Rim = black },
            Leg = new() { Tibia = .013f, Tarsus = .014f, Toe = .013f, Thin = .0009f, Thigh = .0065f, Feathered = .9f, Spread = .0085f, Along = -.12f, Below = .34f, Ink = Rgb(.20f, .15f, .13f), Feathers = cream, Claw = .32f, Hind = .7f },
            // A sickle, nearly all hand.
            Wing = new() { Span = .335f, Chord = .050f, Arm = .27f, Round = 0, Primaries = 8, Secondaries = 3, Sweep = 24, Rise = 5, Droop = -8, Beat = 48, Close = .55f, Glide = .12f, Folded = .122f, Beyond = .50f, Down = .54f, Tips = .10f,
                           Ink = new() { Coverts = blue, Secondaries = black, Tertials = blue, Primaries = black, UnderCoverts = cream, UnderSecondaries = Rgb(.38f, .37f, .38f), UnderPrimaries = Rgb(.33f, .32f, .33f) } },
            Tail = new() { Length = .046f, Width = .017f, Shut = 10, Open = 34, Wedge = who == 1 ? -1.25f : -.85f, Streamer = .22f, Slope = -2, Feathers = 6, Ink = (x, side, _) => x is > .55f and < .8f && side is > .1f and < .9f ? cream : black },
            Coat = Coat, Line = Line, Cuts = [.98f, 1.55f], Walk = .06f, Fly = 1.6f, Glide = 9, Grain = 10, Pecks = [1, .5f, 1, .55f, .3f, .3f, .1f, .5f]
        };
        return who < 3 ? adult : adult with { Scale = .92f, Coat = (s, a) => s > 2.7f && a < .32f ? cream : a < Line(s) ? Blend(blue, black, .5f) : s > 1.55f ? Rgb(.78f, .55f, .42f) : s > .98f ? black : cream, Tail = adult.Tail with { Wedge = -.45f } };
    }

    private static Form Grouse(int who)
    {
        // Black grouse: he is black with a lyre of a tail, she is barred brown.
        bool cock = who == 1;
        uint black = Rgb(.105f, .11f, .15f), blue = Rgb(.13f, .17f, .32f), white = Rgb(.96f, .95f, .92f), brown = Rgb(.50f, .33f, .19f), dark = Rgb(.19f, .13f, .095f), buff = Rgb(.72f, .56f, .38f), red = Rgb(.86f, .14f, .10f);
        uint Hen(float s, float a) => Blend(Blend(brown, buff, a * .6f), dark, .75f * MathF.Pow(.5f + .5f * MathF.Sin(s * 86 + MathF.Sin(a * 19)), 1.4f));
        uint Cock(float s, float a) => s < .10f && a > .4f ? white : s > .9f || a < .3f ? blue : black;
        var adult = new Form
        {
            Body = .235f, Deep = .158f, Wide = .150f, Carriage = 16, Aloft = 2, Rise = .18f,
            Neck = .095f, NeckMid = .036f, NeckTop = .027f, Stand = [48, 78, 78, 46], Flight = [10, 8, 4, 0], Reach = [-10, -46, -62, -56], HeadReach = -52, Bow = -26,
            Head = .052f, HeadDeep = .043f, HeadWide = .035f, Crown = [.94f, .98f, .84f],
            Beak = Strong(.022f, .0155f, .0115f, (_, _) => Rgb(.15f, .14f, .14f)),
            Eye = new(.0040f, Rgb(.16f, .10f, .07f)) { Along = .58f, Round = .37f },
            Leg = new() { Tibia = .046f, Tarsus = .046f, Toe = .044f, Thin = .0042f, Thigh = .030f, Feathered = 1.92f, Spread = .036f, Along = -.10f, Below = .32f, Ink = Rgb(.30f, .25f, .21f), Feathers = cock ? Rgb(.62f, .58f, .53f) : buff, Claw = .22f, Hind = .4f },
            Wing = new() { Span = .76f, Chord = .150f, Arm = .46f, Round = .85f, Fingers = .55f, Primaries = 8, Secondaries = 7, Sweep = 4, Rise = 4, Droop = -14, Beat = 50, Close = .45f, Folded = .235f, Beyond = .14f, Down = .58f, Tips = .20f,
                           Ink = cock ? new() { Coverts = Rgb(.13f, .12f, .14f), Shoulder = black, Greater = white, Secondaries = black, Tertials = black, Primaries = Rgb(.23f, .19f, .17f), UnderCoverts = white, UnderSecondaries = Rgb(.55f, .53f, .52f), UnderPrimaries = Rgb(.50f, .48f, .47f) }
                               : new() { Coverts = brown, Shoulder = Blend(brown, dark, .4f), Greater = buff, Secondaries = Blend(brown, dark, .4f), Tertials = brown, Primaries = Rgb(.32f, .24f, .18f), UnderCoverts = white, UnderSecondaries = Rgb(.62f, .56f, .50f), UnderPrimaries = Rgb(.58f, .52f, .46f) } },
            Tail = cock ? new() { Length = .125f, Width = .075f, Shut = 26, Open = 66, Wedge = -.55f, Lyre = .070f, Slope = 10, Ink = (_, _, _) => black }
                : new() { Length = .115f, Width = .075f, Shut = 12, Open = 66, Wedge = -.08f, Ink = (x, _, _) => Blend(brown, dark, .5f + .5f * MathF.Sin(x * 44)) },
            Coat = cock ? Cock : Hen, Walk = .18f, Fly = 2.4f, Nod = .02f, Grain = 2.8f, Scale = who == 1 ? 1 : .80f,
            Extra = !cock ? null : (m, g, lod) =>
            {
                if (lod > 0) return;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var (at, outward) = g.Skin(2.54f, .215f, sign);
                    m.Skin = KitMaterial.Skin;
                    m.Dome(at - outward * .002f, outward + g.Slice(2.5f).Up * .4f, g.Along(3), .0068f, .0085f, 6, [(1, red), (.7f, red)], 1.5f);
                }
            }
        };
        return who < 3 ? adult : adult.Young(.52f, Hen, brown);
    }
}
