using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours: birds of the hot lands, and the ostrich.</summary>
internal static partial class Birds
{
    private static Form Ostrich(int who)
    {
        bool cock = who == 1;
        uint black = Rgb(.105f, .095f, .095f), white = Rgb(.94f, .92f, .87f), brown = Rgb(.44f, .36f, .29f), skin = cock ? Rgb(.74f, .56f, .50f) : Rgb(.66f, .58f, .51f), body = cock ? black : brown;
        uint Coat(float s, float a) => s > 1.16f ? s > 2.2f && a < .16f ? Blend(skin, brown, .45f) : Blend(skin, Rgb(.80f, .72f, .66f), Smooth(.4f, .9f, a) * .6f) : a > .80f && s > .3f ? Blend(body, skin, .35f) : body;
        var adult = new Form
        {
            Body = .92f, Deep = .62f, Wide = .56f, Carriage = 6, Trunk = new([.34f, .52f, .56f, .54f, .50f, .42f, .26f], [.16f, .34f, .44f, .47f, .46f, .38f, .22f], [.50f, .84f, .98f, 1, .94f, .72f, .36f]), Rise = .10f,
            Neck = .98f, NeckMid = .052f, NeckTop = .043f, Stand = [44, 88, 94, 74], Reach = [2, -30, -62, -70], HeadReach = -76, HeadLevel = -4, Bow = -20,
            Head = .145f, HeadDeep = .092f, HeadWide = .092f, Crown = [.86f, .92f, .70f], Throat = [.84f, .86f, .76f],
            Beak = new(.110f, .042f, .076f, [1, .74f, .56f, .42f, .24f], [1, .74f, .54f, .38f, .18f], [1, .94f, .84f, .70f, .42f], [-2, -4, -6, -14, -26], (t, _) => t > .84f ? Rgb(.50f, .44f, .38f) : Blend(skin, Rgb(.70f, .60f, .48f), .5f)) { Slope = -10, Lower = .97f, Sides = 8 },
            Eye = new(.0185f, Rgb(.18f, .11f, .07f)) { Along = .56f, Round = .36f, Rim = Rgb(.24f, .19f, .17f), Pupil = .8f },
            Leg = new() { Tibia = .52f, Tarsus = .54f, Toe = .205f, Thin = .024f, Thigh = .115f, Feathered = .10f, Spread = .135f, Along = -.02f, Below = .30f, Straight = .975f, TwoToes = true, Ink = Blend(skin, Rgb(.62f, .52f, .45f), .5f), Nail = Rgb(.24f, .20f, .17f), Feathers = skin, Claw = .2f, Hind = 0 },
            Wing = new() { From = .20f, Span = 1.8f, Folded = .82f, Beyond = .20f, Down = .52f, Tips = .30f, Ink = new() { Coverts = body, Secondaries = body, Primaries = cock ? white : Rgb(.60f, .53f, .46f) } },
            Tail = new() { Length = 0 },
            Coat = Coat, Cuts = [1.16f], Bare = 1.16f, Walk = 1.5f, Run = 4.4f, Grain = .85f, Pecks = [1, .96f, 1, .97f, 1, .94f, .9f, .97f], Scale = who == 0 ? .92f : who == 2 ? .95f : 1,
            Extra = (m, g, lod) => { Drumsticks(m, g, lod); Plumes(m, g, lod, body, cock ? white : Rgb(.70f, .64f, .57f)); }
        };
        if (who < 3) return adult;
        uint down = Rgb(.60f, .50f, .37f), stripe = Rgb(.22f, .17f, .13f);
        return adult.Young(.48f, (s, a) => s > 1.16f ? a < .3f ? Rgb(.62f, .46f, .32f) : Rgb(.82f, .74f, .62f) : MathF.Sin(a * 34) > .35f && a < .6f ? stripe : down, down) with { Neck = .60f, NeckMid = .066f, Bare = 9 };
    }

    /// <summary>The bare muscular thighs of an ostrich, over the leg that all have.</summary>
    private static void Drumsticks(BirdMesh m, Figure g, int lod)
    {
        LegForm l = g.F.Leg;
        Matrix4x4 before = m.Frame;
        // Drawn like the legs, without the leaning of the body.
        Matrix4x4.Invert(g.Lean, out Matrix4x4 straight);
        m.Frame = straight * m.Frame;
        m.Skin = KitMaterial.Skin;
        for (int side = -1; side <= 1; side += 2)
        {
            Footing foot = side > 0 ? g.P.Left : g.P.Right;
            Vector3 hip = Hip(g.F) with { X = Hip(g.F).X * side };
            hip = Vector3.Transform(g.InBody(hip), g.Lean);
            Vector3 ankle = Limbs.Joint(hip, foot.At, l.Tibia, l.Tarsus, -Vector3.UnitZ), up = Vector3.UnitY * .10f;
            if (lod == 2) m.Rod([hip + up, Vector3.Lerp(hip, ankle, .8f)], [.13f, .035f], 4, _ => l.Feathers);
            else if (lod == 1) m.Rod([hip + up, Vector3.Lerp(hip, ankle, .35f), Vector3.Lerp(hip, ankle, .9f)], [.13f, .105f, .034f], 5, _ => l.Feathers, flat: 1.25f);
            else
                m.Rod([hip + up, Vector3.Lerp(hip, ankle, .12f), Vector3.Lerp(hip, ankle, .36f), Vector3.Lerp(hip, ankle, .60f), Vector3.Lerp(hip, ankle, .82f), ankle], [.125f, .125f, .108f, .074f, .042f, .036f], 9, _ => l.Feathers, flat: 1.28f);
        }
        m.Frame = before;
    }

    /// <summary>The loose plumes of an ostrich's wings and tail.</summary>
    private static void Plumes(BirdMesh m, Figure g, int lod, uint body, uint plume)
    {
        if (lod == 2) return;
        m.Skin = KitMaterial.Fur;
        int n = lod == 0 ? 7 : 3;
        for (int part = 0; part < 3; part++)
        {
            int side = part - 1;
            for (int k = 0; k < n; k++)
            {
                float u = k / (n - 1f), length = (part == 1 ? .36f : .30f) * (1 - .3f * MathF.Abs(2 * u - 1));
                Vector3 root, way, over;
                if (side == 0)
                {
                    // The tail: a tuft that hangs over.
                    float x = 2 * u - 1;
                    (root, way, over) = (new(x * .13f, .20f - .06f * MathF.Abs(x), -.44f), new(x * .7f, .55f, -1), new(x * .4f, 1, .3f));
                }
                else (root, way, over) = (new(side * .27f, Mix(.13f, -.14f, u), Mix(-.26f, -.10f, u)), new(side * .30f, Mix(.05f, -.5f, u), -1), new(side, .25f, 0));
                root = g.InBody(root);
                way = Vector3.Normalize(g.BodyWay(way));
                over = Vector3.Normalize(g.BodyWay(over));
                m.Blade(lod == 0 ? 5 : 3, r =>
                {
                    float t = r / (lod == 0 ? 4f : 2f);
                    Vector3 along = Vector3.Normalize(way - Vector3.UnitY * (1.7f * t)), across = Vector3.Normalize(Vector3.Cross(over, along));
                    return (root + way * (length * t) - Vector3.UnitY * (length * .72f * t * t), across * (.13f * (r == 0 ? .7f : 1 - .3f * t)), Vector3.Cross(along, across));
                }, (r, _) => r == 0 ? Tint.Mix(body, plume, .5f) : plume, length, .13f, .3f);
            }
        }
    }

    private static Form Macaw(int who)
    {
        // Scarlet ones, and one that is blue and yellow.
        bool blue = who == 2;
        uint red = Rgb(.80f, .13f, .10f), sky = Rgb(.14f, .38f, .70f), yellow = Rgb(.94f, .70f, .14f), white = Rgb(.95f, .92f, .87f), black = Rgb(.10f, .095f, .095f), green = Rgb(.24f, .50f, .24f), deep = Rgb(.13f, .24f, .56f);
        uint main = blue ? sky : red, belly = blue ? yellow : red;
        uint Coat(float s, float a)
        {
            if (s > 2.40f && a is > .20f and < .72f) return MathF.Abs(a - .58f) < .04f ? Blend(white, main, .3f) : white;
            if (blue) return s > 2.6f && a < .3f ? green : s > 1.7f && a > .72f ? black : a < .42f ? sky : yellow;
            return s < .16f && a < .5f ? sky : red;
        }
        var adult = new Form
        {
            Body = .235f, Deep = .135f, Wide = .130f, Carriage = 42, Aloft = 4, Trunk = Trunk.Chesty, Rise = .04f,
            Neck = .045f, NeckMid = .052f, NeckTop = .046f, Stand = [64, 66, 52, 18], Flight = [4, 0, 0, -4], Reach = [20, -30, -60, -66], HeadReach = -56, Bow = -58,
            Head = .080f, HeadDeep = .086f, HeadWide = .068f, Crown = [.94f, 1, .92f], Throat = [1, 1, .94f],
            Beak = new(.092f, .064f, .032f, [1, 1.12f, 1.04f, .72f, .16f], [.80f, .66f, .48f, .32f, .10f], [1, .92f, .72f, .46f, .16f], [22, -14, -58, -96, -124], (t, up) => !up || blue ? black : t > .82f ? black : Rgb(.92f, .85f, .72f)) { Lower = .46f, Follow = .30f, Slope = -16, Rows = 6 },
            Eye = new(.0054f, Rgb(.90f, .84f, .52f)) { Along = .56f, Round = .335f, Rim = Rgb(.80f, .77f, .72f), Pupil = .52f },
            Leg = new() { Tibia = .046f, Tarsus = .036f, Toe = .056f, Thin = .0062f, Thigh = .028f, Feathered = .95f, Spread = .034f, Along = -.24f, Below = .32f, Ink = Rgb(.20f, .19f, .19f), Feathers = belly, Claw = .3f, Hind = .8f },
            Wing = new() { Span = 1.08f, Chord = .200f, Arm = .42f, Round = .24f, Fingers = .35f, Primaries = 9, Secondaries = 7, Sweep = 16, Rise = 5, Beat = 42, Close = .45f, Glide = .08f, Folded = .37f, Beyond = .24f, Down = .55f, Tips = .10f,
                           Ink = blue ? new() { Coverts = sky, Secondaries = deep, Primaries = deep, UnderCoverts = yellow, UnderSecondaries = Rgb(.86f, .66f, .20f), UnderPrimaries = Rgb(.80f, .62f, .22f) }
                               : new() { Coverts = yellow, Shoulder = red, Greater = Blend(yellow, green, .5f), Secondaries = deep, Tertials = sky, Primaries = deep, UnderCoverts = red, UnderSecondaries = Rgb(.66f, .19f, .12f), UnderPrimaries = Rgb(.60f, .20f, .14f) } },
            // The middle feathers are twice as long as the outer ones.
            Tail = new() { Length = .52f, Width = .055f, Shut = 3, Open = 15, Wedge = .62f, Slope = 2, Feathers = 7, Ink = (x, side, up) => blue ? up ? sky : yellow : side > .5f || x > .85f ? up ? sky : Rgb(.62f, .20f, .14f) : red },
            Coat = Coat, Cuts = [2.40f], Bare = 9, Walk = .18f, Fly = 2.6f, Glide = 16, Grain = 2.8f, Scale = who == 0 ? .95f : 1
        };
        return who < 3 ? adult : adult with { Scale = .84f, Eye = adult.Eye with { Iris = Rgb(.22f, .17f, .14f), Radius = .0060f }, Tail = adult.Tail with { Length = .34f }, Head = .088f, HeadWide = .074f };
    }

    private static Form Toucan(int who)
    {
        uint black = Rgb(.085f, .08f, .085f), white = Rgb(.96f, .94f, .89f), orange = Rgb(.94f, .48f, .10f), red = Rgb(.78f, .14f, .10f);
        uint Coat(float s, float a) => s < .20f ? a > .5f ? red : white : s > 1.05f && a > (s > 2 ? .54f : .46f) ? white : s is > .90f && a > .52f ? s < 1.0f ? red : white : black;
        var adult = new Form
        {
            Body = .195f, Deep = .125f, Wide = .118f, Carriage = 34, Aloft = 3, Trunk = Trunk.Chesty, Rise = .08f,
            Neck = .060f, NeckMid = .046f, NeckTop = .038f, Stand = [54, 62, 54, 22], Flight = [6, 2, 0, -2], Reach = [10, -26, -50, -50], HeadReach = -44, Bow = -40, HeadLevel = -2,
            Head = .068f, HeadDeep = .066f, HeadWide = .054f, Crown = [.94f, .96f, .90f],
            Beak = new(.200f, .066f, .040f, [.98f, 1.10f, 1.06f, .86f, .28f], [.92f, .82f, .70f, .50f, .14f], [1, .92f, .78f, .58f, .22f], [8, 2, -7, -20, -52], (t, up) => t < .05f ? black : t > .86f && up ? black : up ? Blend(Rgb(.96f, .66f, .18f), orange, .3f + t * .6f) : Blend(orange, Rgb(.82f, .26f, .10f), t)) { Lower = .93f, Follow = .55f, Slope = -8, Rows = 7, Sides = 8 },
            Eye = new(.0048f, Rgb(.16f, .11f, .09f)) { Along = .56f, Round = .355f, Rim = Rgb(.18f, .38f, .70f), Pupil = .7f },
            Leg = new() { Tibia = .046f, Tarsus = .044f, Toe = .046f, Thin = .0044f, Thigh = .025f, Feathered = .92f, Spread = .030f, Along = -.18f, Below = .32f, Ink = Rgb(.33f, .44f, .54f), Feathers = black, Claw = .28f, Hind = .75f },
            Wing = new() { Span = .66f, Chord = .150f, Arm = .48f, Round = .80f, Fingers = .30f, Primaries = 8, Secondaries = 6, Sweep = 6, Rise = 4, Beat = 46, Close = .52f, Glide = .12f, Folded = .215f, Beyond = .10f, Down = .55f, Tips = .12f,
                           Ink = new() { Coverts = black, UnderCoverts = Rgb(.15f, .14f, .15f), UnderSecondaries = Rgb(.17f, .16f, .17f), UnderPrimaries = Rgb(.17f, .16f, .17f) } },
            Tail = new() { Length = .155f, Width = .058f, Shut = 6, Open = 34, Slope = 0, Ink = (_, _, _) => black },
            Coat = Coat, Cuts = [.20f, 1.05f], Walk = .18f, Fly = 1.7f, Glide = 8, Grain = 3.2f, Scale = who == 0 ? .92f : who == 2 ? .96f : 1
        };
        return who < 3 ? adult : adult.Young(.84f, (s, a) => s > 1.05f && a > .5f ? Rgb(.92f, .86f, .66f) : Rgb(.13f, .12f, .12f), null, Rgb(.86f, .66f, .34f));
    }

    private static Form Hornbill(int who)
    {
        uint black = Rgb(.095f, .09f, .095f), cream = Rgb(.95f, .88f, .70f), yellow = Rgb(.93f, .72f, .28f), white = Rgb(.95f, .93f, .88f);
        uint Coat(float s, float a) => s > 2.40f ? black : s > 1.02f ? Blend(cream, yellow, Smooth(.6f, .1f, a) * .5f) : s < .22f ? white : black;
        var adult = new Form
        {
            Body = .32f, Deep = .185f, Wide = .175f, Carriage = 30, Aloft = 3, Trunk = Trunk.Chesty, Rise = .10f,
            Neck = .175f, NeckMid = .044f, NeckTop = .035f, Stand = [48, 74, 70, 34], Flight = [6, 4, 2, 0], Reach = [6, -28, -52, -50], HeadReach = -40, Bow = -38, HeadLevel = -8,
            Head = .098f, HeadDeep = .078f, HeadWide = .062f, Crown = [.94f, .98f, .94f],
            Beak = new(.245f, .074f, .042f, [.96f, .90f, .76f, .54f, .16f], [.96f, .84f, .66f, .42f, .12f], [1, .84f, .64f, .42f, .16f], [2, -8, -20, -33, -44], (t, up) => t < .06f ? black : Blend(yellow, cream, Smooth(.2f, .7f, t))) { Lower = .97f, Follow = .82f, Slope = -8, Rows = 7, Sides = 8 },
            Eye = new(.0068f, who == 1 ? Rgb(.74f, .20f, .12f) : Rgb(.88f, .84f, .78f)) { Along = .60f, Round = .37f, Rim = Rgb(.66f, .36f, .30f), Pupil = .56f },
            Leg = new() { Tibia = .078f, Tarsus = .068f, Toe = .074f, Thin = .0078f, Thigh = .040f, Feathered = .94f, Spread = .046f, Along = -.18f, Below = .32f, Ink = Rgb(.34f, .36f, .33f), Feathers = black, Claw = .28f, Hind = .7f },
            Wing = new() { Span = 1.62f, Chord = .30f, Arm = .50f, Round = .80f, Fingers = .75f, Primaries = 9, Secondaries = 8, Sweep = 5, Rise = 6, Beat = 38, Close = .45f, Glide = .06f, Folded = .43f, Beyond = .12f, Down = .56f, Tips = .12f,
                           Ink = new() { Coverts = black, Greater = cream, Secondaries = black, Edge = white, Primaries = black, Tips = white, TipFrom = .86f, UnderCoverts = black, UnderSecondaries = Rgb(.16f, .15f, .16f), UnderPrimaries = Rgb(.16f, .15f, .16f) } },
            Tail = new() { Length = .38f, Width = .095f, Shut = 5, Open = 32, Wedge = .1f, Slope = 0, Ink = (x, _, _) => x is > .56f and < .84f ? black : white },
            Coat = Coat, Cuts = [.22f, 1.02f, 2.40f], Walk = .26f, Fly = 3.6f, Glide = 20, Grain = 2.4f, Scale = who == 0 ? .92f : 1,
            Extra = (m, g, lod) =>
            {
                if (lod == 2) return;
                // The casque: a hollow helmet over the bill, flat on top.
                float big = who switch { 3 => .45f, 0 => .85f, _ => 1 };
                m.Skin = KitMaterial.Skin;
                int rows = lod == 0 ? 6 : 3;
                var slices = new BirdSlice[rows];
                for (int i = 0; i < rows; i++)
                {
                    float t = i / (rows - 1f), x = Mix(-.045f, .110f, t) * (.5f + .5f * big), swell = MathF.Sin(MathF.PI * Mix(.22f, .84f, t));
                    var (at, along, up, side) = BillLine(g, MathF.Max(0, x / g.F.Beak.Length), true);
                    if (x < 0) at += g.Along(3) * x;
                    slices[i] = new(at + up * (.034f - .008f * t), side, up, .025f * MathF.Sqrt(swell), .034f * big * swell + .004f, .02f);
                }
                var (nose, _, over, _) = BillLine(g, .118f * (.5f + .5f * big) / g.F.Beak.Length, true);
                m.Loft(slices, lod == 0 ? 8 : 4, (r, a) => r == rows - 1 && who != 0 ? Blend(yellow, black, .7f) : a < .3f ? yellow : cream, r => r * .03f, .12f, slices[0].Centre - g.Along(3) * .014f + over * .012f, nose + over * .036f, power: .75f);
            }
        };
        return who < 3 ? adult : adult with { Scale = .86f, Beak = adult.Beak with { Length = .19f }, Eye = adult.Eye with { Iris = Rgb(.40f, .46f, .50f) } };
    }

    private static Form Peafowl(int who)
    {
        bool cock = who == 1;
        uint blue = Rgb(.075f, .17f, .52f), teal = Rgb(.06f, .36f, .40f), green = Rgb(.17f, .40f, .21f), bronze = Rgb(.44f, .36f, .18f), white = Rgb(.93f, .91f, .86f), black = Rgb(.10f, .095f, .10f);
        uint brown = Rgb(.44f, .35f, .26f), dun = Rgb(.60f, .52f, .42f), chestnut = Rgb(.58f, .35f, .18f);
        uint Cock(float s, float a) => s > 2.2f ? MathF.Abs(a - .29f) < .045f && s > 2.3f || MathF.Abs(a - .53f) < .06f && s > 2.35f ? white : blue : s > .84f ? blue : s > .62f ? Blend(teal, blue, a) : a < .4f ? s > .3f ? Blend(green, bronze, .35f) : green : Blend(black, teal, .35f);
        uint Hen(float s, float a) => s > 2.2f ? a > .3f ? a > .45f ? white : Rgb(.76f, .68f, .56f) : chestnut : s > 1.05f ? a < .7f ? Blend(green, brown, (2 - s) * .5f) : white : a < .5f ? Blend(brown, dun, .4f * Mottle(s, a)) : Blend(dun, white, Smooth(.55f, .8f, a));
        var hen = new Form
        {
            Body = .37f, Deep = .205f, Wide = .185f, Carriage = 14, Aloft = 4, Rise = .20f,
            Neck = .29f, NeckMid = .037f, NeckTop = .023f, Stand = [50, 88, 92, 70], Flight = [20, 14, 8, 0], Reach = [-6, -40, -62, -64], HeadReach = -64, Bow = -24,
            Head = .064f, HeadDeep = .046f, HeadWide = .037f, Crown = [.92f, .98f, .84f],
            Beak = Strong(.029f, .017f, .0125f, (_, _) => Rgb(.45f, .41f, .36f)),
            Eye = new(.0045f, Rgb(.22f, .13f, .08f)) { Along = .60f, Round = .37f },
            Leg = new() { Tibia = .115f, Tarsus = .118f, Toe = .078f, Thin = .0066f, Thigh = .048f, Feathered = .74f, Spread = .054f, Along = -.08f, Below = .32f, Straight = .95f, Ink = Rgb(.44f, .40f, .35f), Feathers = dun, Claw = .2f, Hind = .45f },
            Wing = new() { Span = 1.42f, Chord = .28f, Arm = .50f, Round = .85f, Fingers = .55f, Primaries = 9, Secondaries = 8, Sweep = 4, Rise = 5, Droop = -6, Beat = 48, Close = .45f, Folded = .37f, Beyond = .12f, Down = .56f, Tips = .20f,
                           Ink = new() { Coverts = brown, Shoulder = Blend(brown, dun, .3f), Secondaries = Rgb(.36f, .29f, .22f), Primaries = Rgb(.40f, .30f, .20f) } },
            Tail = new() { Length = .33f, Width = .13f, Shut = 10, Open = 60, Wedge = .16f, Slope = 2, Ink = (x, _, _) => x > .88f ? dun : Rgb(.33f, .27f, .21f) },
            Coat = Hen, Walk = .56f, Fly = 2.9f, Nod = .035f, Grain = 2.0f, Scale = who == 2 ? .96f : 1,
            Extra = (m, g, lod) => Crest(m, g, lod, chestnut, green)
        };
        if (who == 3) return hen.Young(.56f, (s, a) => a < .3f ? Rgb(.46f, .36f, .24f) : Rgb(.74f, .63f, .47f), Rgb(.48f, .38f, .26f)) with { Extra = null };
        return !cock ? hen : hen with
        {
            Body = .40f, Deep = .215f, Wide = .195f, Neck = .34f, NeckMid = .041f, Coat = Cock, Cuts = [.62f], Showy = true,
            Leg = hen.Leg with { Tibia = .125f, Tarsus = .130f, Feathers = Rgb(.40f, .33f, .24f) },
            Wing = hen.Wing with { Span = 1.55f, Folded = .40f, Ink = new() { Coverts = Rgb(.70f, .63f, .52f), Shoulder = Rgb(.72f, .65f, .54f), Greater = Rgb(.34f, .29f, .24f), Secondaries = Rgb(.15f, .19f, .33f), Tertials = Rgb(.62f, .55f, .45f), Primaries = Rgb(.60f, .36f, .19f), UnderCoverts = Rgb(.48f, .38f, .28f), UnderSecondaries = Rgb(.34f, .28f, .24f), UnderPrimaries = Rgb(.58f, .38f, .23f) } },
            Tail = hen.Tail with { Length = .36f, Ink = (_, _, _) => Rgb(.30f, .25f, .20f) },
            Extra = (m, g, lod) => { Crest(m, g, lod, blue, blue); Train(m, g, lod); }
        };
    }

    private static void Crest(BirdMesh m, Figure g, int lod, uint stalk, uint tip)
    {
        if (lod > 0) return;
        BirdSlice c = g.Slice(2.42f);
        Vector3 d = g.Along(3);
        m.Skin = KitMaterial.Skin;
        for (int k = 0; k < 5; k++)
        {
            float a = Rad(Mix(66, 122, k / 4f)), side = (k % 2 - .5f) * .010f;
            Vector3 way = d * MathF.Cos(a) + c.Up * MathF.Sin(a) + c.Side * side * 12, root = c.Centre + c.Up * (c.Top * .8f);
            m.Rod([root, root + way * .034f, root + way * .042f, root + way * .050f, root + way * .058f], [.0011f, .0010f, .0050f, .0062f, 0], 4, i => i > 1 ? tip : stalk, sharpEnd: true, flat: .4f);
        }
    }

    /// <summary>
    /// A peacock's train: long feathers that each end in an eye. It trails behind him, or stands up round him in a fan.
    /// </summary>
    private static void Train(BirdMesh m, Figure g, int lod)
    {
        uint green = Rgb(.20f, .42f, .20f), bronze = Rgb(.50f, .40f, .17f), gold = Rgb(.66f, .54f, .20f), blue = Rgb(.06f, .13f, .50f), sea = Rgb(.08f, .48f, .52f);
        float fan = g.P.Special;
        bool fanned = fan >= 10;
        if (fanned) fan -= 10;
        Vector3 root = g.InBody(new Vector3(0, .085f, -.15f));
        int rings = lod == 0 ? fanned ? 3 : 5 : lod == 1 ? 2 : 1;
        for (int ring = 0; ring < rings; ring++)
        {
            float far = rings == 1 ? 1 : Mix(fanned ? .50f : .42f, 1, ring / (rings - 1f)), length = 1.28f * far;
            int n = lod switch { 0 => fanned ? 13 + ring * 4 : 5 + ring, 1 => fanned ? 11 : 4, _ => fanned ? 7 : 3 };
            for (int k = 0; k < n; k++)
            {
                float side = n == 1 ? 0 : 2f * (k + (ring % 2 == 1 && fanned ? .5f : 0)) / (n - 1 + (fanned && ring % 2 == 1 ? 1 : 0)) - 1;
                Vector3 way, face, sag = default;
                if (fanned)
                {
                    // It quivers while he shows it.
                    float a = side * Rad(104) + .010f * MathF.Sin(MathF.Tau * fan * 2 + k * 2.2f), lean = Rad(-14 + 3 * MathF.Sin(MathF.Tau * fan));
                    way = new Vector3(MathF.Sin(a), MathF.Cos(a) * MathF.Cos(lean), MathF.Cos(a) * MathF.Sin(lean) + .14f);
                    way = Vector3.Normalize(way);
                    face = new Vector3(0, -MathF.Sin(lean), MathF.Cos(lean));
                    face = Vector3.Normalize(face - way * Vector3.Dot(face, way));
                }
                else
                {
                    // Down from the back until it lies along the ground, or straight behind in flight.
                    float drop = g.P.Spread ? .03f : MathF.Max(0, root.Y - .035f - .012f * (rings - ring));
                    way = Vector3.Normalize(new Vector3(side * .13f, 0, -1));
                    face = Vector3.Normalize(new Vector3(side * .9f, 1, 0));
                    sag = -Vector3.UnitY * drop;
                }
                int rows = lod == 0 ? 5 : 3;
                float width = fanned ? .070f : .075f;
                Vector3 At(float t)
                {
                    float fall = Smooth(0, .72f, t * far);
                    return root + way * (length * t) + sag * fall + face * (fanned ? .10f * t * t - .012f * (rings - ring) : .006f * (rings - ring) - MathF.Abs(side) * .02f)
                         + Vector3.UnitX * (fanned ? 0 : side * .055f * MathF.Min(1, 3 * t));
                }
                m.Skin = KitMaterial.Fur;
                m.Blade(rows, r =>
                {
                    float t = rows == 3 ? r / 2f : r switch { 0 => 0, 1 => .35f, 2 => .72f, 3 => .93f, _ => 1 };
                    Vector3 along = Vector3.Normalize(At(MathF.Min(1, t + .03f)) - At(t - .03f)), across = Vector3.Normalize(Vector3.Cross(face, along));
                    float w = t < .2f ? .5f : t < .5f ? .62f : 1;
                    if (lod > 0) w *= fanned ? 2.2f : 2;
                    return (At(t), across * (width * w * (fanned ? Mix(.8f, 1.3f, far) : 1)), Vector3.Cross(along, across));
                }, (r, upper) => fanned && !upper ? Rgb(.46f, .40f, .30f) : r == 0 ? green : r < rows - 2 ? Blend(green, bronze, .35f) : gold, length, width, 0);
                if (lod > 0) continue;

                // The eye: a dark heart in blue, in copper.
                Vector3 middle = At(.90f), out0 = Vector3.Normalize(At(.92f) - At(.88f));
                m.Skin = KitMaterial.Skin;
                m.Dome(middle + face * .0035f, face, out0, .027f * (fanned ? Mix(.85f, 1.2f, far) : 1), .0035f, 6, [(1, bronze), (.72f, bronze), (.72f, sea), (.44f, sea), (.44f, blue)], 1.25f);
            }
        }
    }
}
