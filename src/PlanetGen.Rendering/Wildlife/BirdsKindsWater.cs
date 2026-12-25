using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours: waterfowl and the long-legged ones.</summary>
internal static partial class Birds
{
    private static Form Goose(int who)
    {
        uint brown = Rgb(.50f, .44f, .38f), pale = Rgb(.72f, .67f, .60f), dark = Rgb(.33f, .29f, .26f), white = Rgb(.96f, .95f, .92f), orange = Rgb(.90f, .52f, .28f), grey = Rgb(.60f, .61f, .62f);
        // Dark scaled flanks, a pale breast, white under the tail.
        uint Coat(float s, float a) => s < .20f && a > .42f ? white : s > 1 ? Blend(Rgb(.52f, .46f, .40f), Rgb(.62f, .56f, .49f), a) : a < .30f ? Blend(dark, brown, .5f + .5f * MathF.Sin(s * 55))
            : s > .7f ? Blend(brown, pale, Smooth(.3f, .7f, a)) : Blend(Blend(dark, brown, .5f + .5f * MathF.Sin(s * 48)), pale, Smooth(.55f, .85f, a));
        var adult = new Form
        {
            Body = .42f, Deep = .235f, Wide = .235f, Carriage = 10, Aloft = 1, Trunk = Trunk.Boat, Rise = .20f, Draught = .28f,
            Neck = .30f, NeckMid = .037f, NeckTop = .030f, Stand = [46, 88, 88, 62], Flight = [8, 6, 4, 0], Swims = [44, 86, 88, 62], Reach = [-6, -44, -62, -58], HeadReach = -62, Bow = -14,
            Head = .092f, HeadDeep = .067f, HeadWide = .052f, Crown = [.92f, .98f, .92f], Throat = [.92f, .96f, .98f],
            Beak = new(.062f, .044f, .030f, [1, .82f, .58f, .42f, .20f], [1, .80f, .58f, .40f, .14f], [1, .90f, .84f, .80f, .42f], [-14, -8, -4, -8, -22], (t, _) => t > .90f ? Rgb(.90f, .84f, .76f) : orange) { Slope = -18, Lower = .94f },
            Eye = new(.0050f, Rgb(.20f, .13f, .09f)) { Along = .52f, Round = .345f, Rim = orange },
            Leg = new() { Tibia = .068f, Tarsus = .078f, Toe = .080f, Thin = .0066f, Thigh = .042f, Feathered = .82f, Spread = .058f, Along = -.10f, Below = .36f, Web = true, Ink = Rgb(.88f, .56f, .48f), Feathers = pale, Hind = .2f },
            Wing = new() { Span = 1.62f, Chord = .235f, Arm = .50f, Round = .22f, Fingers = .28f, Primaries = 9, Secondaries = 8, Sweep = 15, Rise = 5, Beat = 40, Close = .42f, Folded = .46f, Beyond = .24f, Down = .56f, Tips = .32f,
                           Ink = new() { Coverts = Rgb(.56f, .51f, .46f), Shoulder = grey, Greater = pale, Secondaries = dark, Tertials = brown, Primaries = Rgb(.24f, .22f, .21f), UnderCoverts = Rgb(.64f, .62f, .60f), UnderSecondaries = Rgb(.42f, .40f, .39f), UnderPrimaries = Rgb(.42f, .40f, .39f) } },
            Tail = new() { Length = .115f, Width = .10f, Shut = 12, Open = 62, Ink = (x, side, up) => !up || x > .82f || side > .85f ? white : dark },
            Coat = Coat, Walk = .31f, Fly = 3.8f, Glide = 24, Swim = .7f, Nod = .02f, Grain = 1.7f, Scale = who == 0 ? .93f : who == 2 ? .97f : 1
        };
        if (who < 3) return adult;
        uint down = Rgb(.62f, .57f, .36f), olive = Rgb(.42f, .37f, .26f);
        return adult.Young(.60f, (s, a) => Blend(olive, down, Smooth(.22f, .55f, a)), olive, Rgb(.30f, .27f, .25f)) with { Neck = .22f, NeckMid = .042f };
    }

    private static Form Swan(int who)
    {
        uint white = Rgb(1, .995f, .97f), black = Rgb(.07f, .065f, .065f), orange = Rgb(.90f, .44f, .16f);
        uint Coat(float s, float a) => s > 2.80f && a is > .15f and < .85f ? black : white;
        var adult = new Form
        {
            Body = .70f, Deep = .40f, Wide = .40f, Carriage = 9, Aloft = 1, Trunk = Trunk.Boat, Rise = .20f, Draught = .26f,
            // An S, the head bent down.
            Neck = .74f, NeckMid = .050f, NeckTop = .038f, Stand = [34, 116, 100, 36], Flight = [6, 4, 3, 0], Swims = [30, 120, 104, 30], Reach = [-4, -30, -58, -62], Bow = -10, HeadLevel = -22, HeadReach = -66,
            Head = .125f, HeadDeep = .082f, HeadWide = .066f, Crown = [.92f, .98f, .86f],
            Beak = new(.094f, .050f, .040f, [1, .74f, .54f, .42f, .20f], [.92f, .70f, .52f, .38f, .12f], [1, .84f, .86f, .88f, .52f], [-6, -4, -2, -6, -26], (t, _) => t < .05f || t > .92f ? black : orange) { Slope = -14, Lower = .95f },
            Eye = new(.0060f, Rgb(.15f, .10f, .08f)) { Along = .62f, Round = .36f, Rim = black },
            Leg = new() { Tibia = .10f, Tarsus = .108f, Toe = .145f, Thin = .0104f, Thigh = .070f, Feathered = .8f, Spread = .090f, Along = -.16f, Below = .36f, Web = true, Ink = Rgb(.13f, .125f, .12f), Feathers = white, Hind = .2f },
            Wing = new() { Span = 2.25f, Chord = .32f, Arm = .55f, Round = .26f, Fingers = .28f, Primaries = 9, Secondaries = 10, Sweep = 14, Rise = 5, Beat = 36, Close = .40f, Folded = .72f, Beyond = .16f, Down = .55f, Tips = .46f,
                           Ink = new() { Coverts = white, UnderCoverts = white, UnderSecondaries = Rgb(.94f, .93f, .90f), UnderPrimaries = Rgb(.94f, .93f, .90f), Primaries = Rgb(.98f, .97f, .94f) } },
            Tail = new() { Length = .17f, Width = .15f, Shut = 10, Open = 50, Wedge = .3f, Slope = 2, Ink = (_, _, _) => white },
            Coat = Coat, Cuts = [2.80f], Walk = .38f, Fly = 5.0f, Glide = 30, Swim = .9f, Grain = 1.4f, Scale = who == 0 ? .90f : who == 2 ? .95f : 1,
            // The knob over the bill, bigger on him.
            Extra = (m, g, lod) =>
            {
                if (lod > 0) return;
                BirdSlice c = g.Slice(2.98f);
                m.Skin = KitMaterial.Skin;
                float r = who == 1 ? .017f : .011f;
                m.Dome(c.Centre + c.Up * (c.Top * .72f) + g.Along(3) * .002f, c.Up + g.Along(3) * .9f, c.Up, r, r * 1.05f, 6, [(1, black), (.6f, black)]);
            }
        };
        if (who < 3) return adult;
        uint grey = Rgb(.60f, .56f, .51f);
        return adult.Young(.68f, (s, a) => s > 2.8f ? Tint.Scale(grey, .6f) : Blend(grey, Rgb(.84f, .81f, .76f), Smooth(.3f, .8f, a)), grey, Rgb(.42f, .38f, .38f)) with { Neck = .52f, NeckMid = .056f, Extra = null };
    }

    private static Form Duck(int who)
    {
        bool drake = who == 1;
        uint green = Rgb(.07f, .30f, .19f), white = Rgb(.95f, .95f, .93f), chestnut = Rgb(.36f, .19f, .13f), flank = Rgb(.74f, .73f, .71f), black = Rgb(.07f, .07f, .07f), back = Rgb(.42f, .37f, .32f);
        uint buff = Rgb(.70f, .57f, .41f), brown = Rgb(.38f, .28f, .20f), blue = Rgb(.20f, .29f, .62f), orange = Rgb(.93f, .46f, .13f);
        // Mottled all over: dark middles and light edges of the feathers.
        uint Hen(float s, float a)
        {
            float mottle = .5f + .5f * MathF.Sin(s * 71 + MathF.Sin(a * 23) * 2.4f);
            if (s > 2) return a < .24f || MathF.Abs(a - .385f) < .045f && s > 2.2f ? Tint.Scale(brown, .85f) : Blend(buff, Rgb(.78f, .67f, .52f), a);
            return Blend(brown, buff, mottle * .55f + .45f * Smooth(.3f, .9f, a));
        }
        uint Drake(float s, float a) => s < .14f ? black : s > 1.52f ? green : s > 1.30f ? a < .1f ? back : white : s > .76f ? a < .24f && s < .95f ? back : chestnut : a < .28f ? back : flank;
        var adult = new Form
        {
            Body = .27f, Deep = .142f, Wide = .152f, Carriage = 8, Aloft = 2, Trunk = Trunk.Boat, Rise = .20f, Draught = .28f,
            Neck = .125f, NeckMid = .031f, NeckTop = .028f, Stand = [40, 84, 88, 50], Flight = [12, 8, 4, 0], Swims = [34, 86, 90, 48], Reach = [-8, -46, -60, -50], HeadReach = -52, Bow = -20,
            Head = .068f, HeadDeep = .053f, HeadWide = .042f, Crown = [.96f, 1.02f, .84f], Throat = [.96f, 1, .94f],
            Beak = Flat(.055f, .021f, .023f, (t, up) => drake ? t > .92f ? black : Rgb(.76f, .72f, .30f) : up && t is > .2f and < .8f ? Rgb(.36f, .29f, .21f) : Rgb(.80f, .48f, .22f)),
            Eye = new(.0042f, Rgb(.14f, .09f, .06f)) { Along = .56f, Round = .335f },
            Leg = new() { Tibia = .036f, Tarsus = .042f, Toe = .054f, Thin = .0040f, Thigh = .026f, Feathered = .78f, Spread = .038f, Along = -.10f, Below = .36f, Web = true, Ink = orange, Feathers = drake ? flank : buff, Hind = .2f },
            Wing = new() { Span = .92f, Chord = .130f, Arm = .48f, Round = .10f, Primaries = 8, Secondaries = 6, Sweep = 18, Rise = 4, Beat = 46, Close = .45f, Folded = .275f, Beyond = .24f, Down = .52f, Tips = .30f,
                           Ink = new() { Coverts = drake ? Rgb(.50f, .46f, .42f) : brown, Shoulder = drake ? flank : brown, Greater = white, Patch = blue, Edge = white, Secondaries = drake ? back : brown, Tertials = drake ? Rgb(.60f, .56f, .52f) : Blend(brown, buff, .35f), Primaries = Rgb(.33f, .29f, .26f), UnderCoverts = white, UnderSecondaries = Rgb(.72f, .71f, .70f), UnderPrimaries = Rgb(.62f, .60f, .59f) } },
            Tail = new() { Length = .070f, Width = .060f, Shut = 12, Open = 56, Wedge = .25f, Slope = 4, Ink = (_, side, _) => drake ? side < .3f ? black : white : Blend(brown, buff, .6f) },
            Coat = drake ? Drake : Hen, Cuts = drake ? [.14f, .76f, 1.30f, 1.52f] : [],
            Walk = .17f, Fly = 2.3f, Swim = .45f, Nod = .012f, Grain = 2.6f, Scale = who == 0 ? .94f : who == 2 ? .92f : 1,
            // Two black feathers curl up over a drake's tail.
            Extra = !drake ? null : (m, g, lod) =>
            {
                if (lod > 0) return;
                m.Skin = KitMaterial.Skin;
                Vector3 At(float y, float z) => g.InBody(new Vector3(0, .026f + y, -.140f + z));
                m.Rod([At(-.012f, .02f), At(.002f, -.012f), At(.014f, -.022f), At(.026f, -.022f), At(.032f, -.013f), At(.028f, -.004f)], [.008f, .008f, .007f, .006f, .005f, 0], 4, _ => black, sharpEnd: true, flat: .5f);
            }
        };
        if (who < 3) return adult;
        uint yellow = Rgb(.84f, .70f, .34f), dark = Rgb(.33f, .26f, .18f);
        return adult.Young(.60f, (s, a) => a < .26f || s > 2.1f && MathF.Abs(a - .385f) < .05f ? dark : yellow, Rgb(.44f, .35f, .22f), Rgb(.38f, .32f, .28f)) with { Extra = null };
    }

    private static Form Heron(int who)
    {
        uint grey = Rgb(.52f, .56f, .60f), pale = Rgb(.88f, .88f, .87f), white = Rgb(.97f, .97f, .95f), black = Rgb(.10f, .10f, .12f), yellow = Rgb(.84f, .62f, .26f);
        uint Coat(float s, float a)
        {
            if (s > 2.12f) return a > .20f || s > 2.90f ? white : s > 2.62f ? white : black;
            if (s > 1.02f) return a > .86f ? MathF.Sin(s * 62) > .1f ? black : white : Blend(Rgb(.78f, .77f, .76f), white, a);
            return a > .74f ? white : a > .60f ? s > .5f ? black : pale : s > .86f ? Rgb(.68f, .70f, .72f) : grey;
        }
        var adult = new Form
        {
            Body = .34f, Deep = .165f, Wide = .145f, Carriage = 26, Aloft = 1, Trunk = Trunk.Slim, Rise = .16f,
            Neck = .47f, NeckMid = .023f, NeckTop = .020f, Stand = [42, 124, 82, 58], Flight = [-50, 50, 200, -10], Reach = [2, -26, -62, -66], HeadReach = -72, Bow = -26, HeadLevel = -6, HeadFlight = 0,
            Head = .105f, HeadDeep = .044f, HeadWide = .036f, Crown = [.82f, .92f, .78f], Throat = [.88f, .94f, .86f],
            Beak = Dagger(.125f, .026f, .019f, (t, up) => Blend(yellow, Rgb(.55f, .44f, .30f), up ? t * .8f : t * .3f)),
            Eye = new(.0056f, Rgb(.94f, .80f, .26f)) { Along = .74f, Round = .40f, Rim = Rgb(.70f, .66f, .32f), Pupil = .52f },
            Leg = new() { Tibia = .185f, Tarsus = .165f, Toe = .090f, Thin = .0052f, Thigh = .034f, Feathered = .46f, Spread = .040f, Along = -.12f, Below = .30f, Straight = .985f, Ink = Rgb(.50f, .43f, .31f), Feathers = pale, Hind = .7f, Trail = true },
            Wing = new() { Span = 1.88f, Chord = .345f, Arm = .52f, Round = .62f, Fingers = .55f, Primaries = 9, Secondaries = 9, Sweep = 11, Rise = 6, Droop = -14, Beat = 36, Close = .48f, Glide = .10f, Folded = .43f, Beyond = .10f, Down = .60f, Tips = .22f,
                           Ink = new() { Coverts = grey, Shoulder = Rgb(.62f, .65f, .68f), Greater = Rgb(.60f, .63f, .66f), Secondaries = Rgb(.19f, .20f, .23f), Tertials = grey, Primaries = black, UnderCoverts = Rgb(.56f, .59f, .62f), UnderSecondaries = Rgb(.30f, .31f, .34f), UnderPrimaries = Rgb(.26f, .27f, .30f) } },
            Tail = new() { Length = .135f, Width = .085f, Shut = 8, Open = 40, Slope = -4, Ink = (_, _, _) => grey },
            Coat = Coat, Cuts = [2.12f, 2.62f], Pecks = [.60f, .62f, .60f, .64f, 1, 1, .80f, .68f],
            Walk = .62f, Fly = 5.0f, Glide = 24, Grain = 2.0f, Scale = who == 0 ? .94f : who == 2 ? .97f : 1,
            Extra = (m, g, lod) =>
            {
                if (lod > 0) return;
                // Two long black feathers from the nape, and plumes that hang from the foot of the neck.
                Plume(m, g, 2.24f, .26f, 176, .17f, .0085f, .30f, black, black, 5);
                Plume(m, g, 1.0f, .80f, -120, .15f, .018f, .25f, white, pale, 4);
                Plume(m, g, .93f, .90f, -118, .13f, .020f, .2f, white, white, 4);
            }
        };
        return who < 3 ? adult : adult.Young(.84f, (s, a) => s > 2.1f && a < .32f ? Rgb(.33f, .35f, .38f) : Blend(Rgb(.52f, .53f, .55f), Rgb(.84f, .83f, .81f), Smooth(.45f, .85f, a)), Rgb(.50f, .51f, .53f), Rgb(.42f, .37f, .31f)) with { Extra = null };
    }

    private static Form Stork(int who)
    {
        uint white = Rgb(.98f, .97f, .94f), black = Rgb(.09f, .09f, .10f), red = Rgb(.84f, .22f, .12f);
        var adult = new Form
        {
            Body = .40f, Deep = .235f, Wide = .205f, Carriage = 22, Aloft = 2, Trunk = Trunk.Slim, Rise = .14f,
            Neck = .37f, NeckMid = .037f, NeckTop = .027f, Stand = [54, 98, 86, 52], Flight = [2, 0, -2, -4], Reach = [-4, -36, -62, -66], HeadReach = -74, Bow = -30, HeadLevel = -10, HeadFlight = -5,
            Head = .108f, HeadDeep = .062f, HeadWide = .050f, Crown = [.86f, .94f, .78f],
            Beak = Dagger(.19f, .034f, .024f, (t, _) => Blend(red, Rgb(.90f, .36f, .20f), t)),
            Eye = new(.0055f, Rgb(.16f, .09f, .06f)) { Along = .70f, Round = .39f, Rim = black },
            Leg = new() { Tibia = .235f, Tarsus = .225f, Toe = .080f, Thin = .0074f, Thigh = .046f, Feathered = .52f, Spread = .052f, Along = -.10f, Below = .32f, Straight = .99f, Ink = red, Feathers = white, Hind = .32f, Trail = true },
            Wing = new() { Span = 1.98f, Chord = .36f, Arm = .52f, Round = .62f, Fingers = .92f, Primaries = 9, Secondaries = 9, Sweep = 7, Rise = 5, Droop = 1, Beat = 36, Close = .46f, Glide = .02f, Folded = .53f, Beyond = .16f, Down = .56f, Tips = .16f,
                           Ink = new() { Coverts = white, Greater = black, Secondaries = black, Tertials = black, Primaries = black, UnderCoverts = white, UnderSecondaries = black, UnderPrimaries = black } },
            Tail = new() { Length = .17f, Width = .12f, Shut = 8, Open = 58, Ink = (_, _, _) => white },
            Coat = (s, a) => s > 2.88f && a is > .3f and < .7f ? black : white,
            Walk = .82f, Fly = 5.0f, Glide = 34, Grain = 1.8f, OneLegged = who == 0, Pecks = [1, .9f, 1, .7f, .5f, .55f, .9f, .95f], Scale = who == 0 ? .95f : 1,
            Extra = (m, g, lod) => { if (lod == 0) Plume(m, g, 1.02f, .80f, -118, .14f, .030f, .2f, white, white, 4); }
        };
        return who < 3 ? adult : adult.Young(.86f, (_, a) => Blend(Rgb(.88f, .86f, .81f), white, a), null, Rgb(.36f, .22f, .18f)) with { Leg = adult.Leg with { Ink = Rgb(.60f, .36f, .28f) } };
    }

    private static Form Crane(int who)
    {
        uint grey = Rgb(.58f, .60f, .62f), dark = Rgb(.24f, .24f, .26f), black = Rgb(.10f, .10f, .11f), white = Rgb(.94f, .93f, .91f), red = Rgb(.78f, .16f, .12f);
        uint Coat(float s, float a)
        {
            if (s > 2.12f) return s is > 2.30f and < 2.72f && a < .17f ? red : s < 2.45f && a is > .22f and < .62f ? white : black;
            if (s > 1.34f) return a < .40f ? white : black;
            return s > 1 ? a < .40f ? Blend(grey, white, (s - 1) * 3) : Blend(grey, black, (s - 1) * 3.4f) : grey;
        }
        var adult = new Form
        {
            Body = .46f, Deep = .235f, Wide = .205f, Carriage = 18, Aloft = 1, Trunk = Trunk.Slim, Rise = .16f,
            Neck = .47f, NeckMid = .031f, NeckTop = .025f, Stand = [54, 92, 90, 66], Flight = [2, 0, -1, -3], Reach = [-4, -36, -62, -68], HeadReach = -72, Bow = -28, HeadLevel = -5,
            Head = .098f, HeadDeep = .052f, HeadWide = .043f, Crown = [.88f, .94f, .80f],
            Beak = Dagger(.105f, .025f, .018f, (t, _) => Blend(Rgb(.50f, .47f, .38f), Rgb(.72f, .66f, .50f), t)),
            Eye = new(.0056f, Rgb(.80f, .34f, .14f)) { Along = .62f, Round = .37f, Rim = black },
            Leg = new() { Tibia = .285f, Tarsus = .255f, Toe = .092f, Thin = .0076f, Thigh = .048f, Feathered = .48f, Spread = .055f, Along = -.08f, Below = .32f, Straight = .99f, Ink = Rgb(.17f, .17f, .16f), Feathers = grey, Hind = .22f, Trail = true },
            Wing = new() { Span = 2.2f, Chord = .36f, Arm = .52f, Round = .55f, Fingers = .88f, Primaries = 9, Secondaries = 9, Sweep = 7, Rise = 5, Beat = 34, Close = .42f, Glide = .02f, Folded = .50f, Beyond = .10f, Down = .56f, Tips = .20f,
                           Ink = new() { Coverts = grey, Greater = Rgb(.64f, .66f, .68f), Secondaries = dark, Tertials = Rgb(.42f, .42f, .44f), Primaries = black, UnderCoverts = Rgb(.60f, .62f, .64f), UnderSecondaries = dark, UnderPrimaries = black } },
            Tail = new() { Length = .13f, Width = .10f, Shut = 8, Open = 44, Ink = (x, _, _) => x > .7f ? dark : grey },
            Coat = Coat, Cuts = [2.12f], Walk = .92f, Fly = 5.4f, Glide = 34, Grain = 1.8f, Nod = .05f, Scale = who == 0 ? .94f : 1,
            // The long feathers of the arm hang over the tail in a bush.
            Extra = (m, g, lod) =>
            {
                if (g.P.Spread) return;
                int n = lod == 0 ? 5 : lod == 1 ? 2 : 1;
                m.Skin = KitMaterial.Fur;
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < n; k++)
                    {
                        float u = n == 1 ? .5f : k / (n - 1f), length = Mix(.34f, .24f, u), out0 = side * Mix(.02f, .085f, u);
                        Vector3 root = g.InBody(new Vector3(out0, Mix(.105f, .03f, u), -.12f)), way = Vector3.Normalize(g.BodyWay(new Vector3(side * .10f, Mix(.34f, .10f, u), -1)));
                        m.Blade(lod == 0 ? 5 : 3, r =>
                        {
                            float t = r / (lod == 0 ? 4f : 2f);
                            Vector3 along = Vector3.Normalize(way - Vector3.UnitY * (1.9f * t)), across = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, along));
                            across = Vector3.Normalize(Vector3.Cross(Vector3.Normalize(Vector3.Cross(along, Vector3.UnitX)) + Vector3.UnitX * side * .9f, along));
                            return (root + way * (length * t) - Vector3.UnitY * (length * .80f * t * t), across * (.075f * (1 - .3f * t)), Vector3.Cross(along, across));
                        }, (r, _) => r > 1 ? dark : Rgb(.46f, .47f, .49f), length, .07f);
                    }
            }
        };
        return who < 3 ? adult : adult.Young(.84f, (s, a) => s > 1.4f ? Rgb(.62f, .46f, .33f) : Blend(Rgb(.58f, .52f, .46f), Rgb(.70f, .66f, .61f), a), Rgb(.55f, .50f, .45f)) with { Extra = null };
    }

    private static Form Flamingo(int who)
    {
        float k = who == 2 ? .5f : 0;
        uint pink = Blend(Rgb(.98f, .74f, .70f), Rgb(.97f, .52f, .45f), who == 1 ? .55f : k), pale = Blend(pink, Rgb(1, .93f, .90f), .5f), red = Rgb(.88f, .28f, .26f), black = Rgb(.10f, .085f, .09f);
        uint Coat(float s, float a) => s > 2.86f ? Rgb(.95f, .80f, .74f) : s is > 1.3f and < 2.4f ? pink : Blend(pink, pale, Smooth(.2f, .8f, a));
        var adult = new Form
        {
            Body = .34f, Deep = .205f, Wide = .185f, Carriage = 12, Aloft = 2, Trunk = Trunk.Slim, Rise = .18f,
            Neck = .84f, NeckMid = .023f, NeckTop = .020f, Stand = [24, 122, 104, 28], Flight = [2, 0, 0, 0], Reach = [-10, -52, -84, -104], HeadLevel = -26, HeadFlight = 0, HeadReach = -142, Bow = -14,
            Head = .098f, HeadDeep = .056f, HeadWide = .042f, Crown = [.88f, .98f, .86f], Throat = [.86f, .92f, .92f],
            // It bends down in the middle, and it feeds with it upside down.
            Beak = new(.128f, .046f, .024f, [1, .86f, .60f, .42f, .16f], [.80f, .84f, .92f, .60f, .18f], [1, .90f, .86f, .66f, .24f], [2, -8, -44, -66, -62], (t, _) => t > .60f ? black : Blend(Rgb(.96f, .86f, .80f), pink, t)) { Slope = -10, Lower = .98f, Rows = 6 },
            Eye = new(.0058f, Rgb(.92f, .80f, .42f)) { Along = .66f, Round = .38f, Rim = Rgb(.92f, .64f, .60f), Pupil = .48f },
            Leg = new() { Tibia = .345f, Tarsus = .335f, Toe = .082f, Thin = .0068f, Thigh = .036f, Feathered = .26f, Spread = .044f, Along = -.04f, Below = .32f, Straight = .99f, Web = true, Ink = Rgb(.92f, .50f, .50f), Feathers = pale, Hind = .12f, Trail = true },
            Wing = new() { Span = 1.55f, Chord = .245f, Arm = .50f, Round = .32f, Fingers = .25f, Primaries = 9, Secondaries = 8, Sweep = 12, Rise = 4, Beat = 38, Close = .42f, Folded = .42f, Beyond = .12f, Down = .60f, Tips = .16f,
                           Ink = new() { Coverts = Blend(pink, red, .25f), Shoulder = pink, Greater = red, Secondaries = black, Tertials = pale, Primaries = black, UnderCoverts = red, UnderSecondaries = black, UnderPrimaries = black } },
            Tail = new() { Length = .09f, Width = .07f, Shut = 10, Open = 40, Ink = (_, _, _) => pale },
            Coat = Coat, Walk = .74f, Fly = 3.4f, Glide = 24, Grain = 2.0f, OneLegged = who is 0 or 2, Pecks = [1, .97f, 1, .98f, 1, .96f, 1, .98f], Scale = who == 0 ? .90f : who == 2 ? .94f : 1
        };
        return who < 3 ? adult : adult.Young(.72f, (s, a) => Blend(Rgb(.64f, .60f, .57f), Rgb(.86f, .82f, .79f), a), Rgb(.56f, .51f, .48f), null) with { Neck = .60f, Leg = adult.Leg with { Ink = Rgb(.40f, .37f, .37f) },
            Beak = adult.Beak with { Length = .105f, Ink = (t, _) => t > .60f ? black : Rgb(.62f, .59f, .58f) } };
    }

    private static Form Ibis(int who)
    {
        uint white = Rgb(.97f, .95f, .90f), black = Rgb(.10f, .095f, .10f);
        var adult = new Form
        {
            Body = .29f, Deep = .170f, Wide = .152f, Carriage = 20, Aloft = 2, Trunk = Trunk.Slim, Rise = .12f,
            Neck = .22f, NeckMid = .027f, NeckTop = .022f, Stand = [50, 96, 82, 46], Flight = [0, -2, -2, -4], Reach = [-6, -38, -60, -54], HeadReach = -48, Bow = -26, HeadLevel = -14,
            Head = .080f, HeadDeep = .044f, HeadWide = .036f, Crown = [.88f, .94f, .80f],
            Beak = new(.165f, .024f, .018f, [1, .80f, .62f, .48f, .24f], [1, .80f, .62f, .46f, .20f], [1, .76f, .60f, .46f, .24f], [4, -14, -30, -46, -58], (_, _) => black) { Slope = 0, Lower = .98f, Rows = 6 },
            Eye = new(.0045f, Rgb(.22f, .12f, .08f)) { Along = .66f, Round = .39f, Rim = Rgb(.30f, .22f, .20f) },
            Leg = new() { Tibia = .115f, Tarsus = .105f, Toe = .078f, Thin = .0060f, Thigh = .034f, Feathered = .62f, Spread = .040f, Along = -.10f, Below = .32f, Straight = .96f, Ink = Rgb(.13f, .11f, .11f), Feathers = white, Hind = .5f, Trail = true },
            Wing = new() { Span = 1.18f, Chord = .215f, Arm = .50f, Round = .35f, Fingers = .28f, Primaries = 9, Secondaries = 7, Sweep = 14, Rise = 5, Beat = 38, Close = .48f, Folded = .36f, Beyond = .12f, Down = .58f, Tips = .20f,
                           Ink = new() { Coverts = white, Secondaries = white, Tertials = white, Primaries = white, Tips = black, TipFrom = .90f, Edge = black, UnderCoverts = white, UnderSecondaries = white, UnderPrimaries = white } },
            Tail = new() { Length = .12f, Width = .09f, Shut = 8, Open = 44, Ink = (_, _, _) => white },
            Coat = (s, _) => s > 1.18f ? black : white, Cuts = [1.18f], Bare = 1.18f,
            Walk = .46f, Fly = 3.2f, Glide = 18, Nod = .02f, Grain = 2.2f, Scale = who == 0 ? .93f : who == 2 ? .97f : 1,
            // Loose black plumes over the folded wings.
            Extra = (m, g, lod) =>
            {
                if (g.P.Spread || lod == 2) return;
                m.Skin = KitMaterial.Fur;
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < (lod == 0 ? 4 : 1); k++)
                    {
                        float u = k / 3f, length = Mix(.20f, .15f, u);
                        Vector3 root = g.InBody(new Vector3(side * Mix(.012f, .060f, u), Mix(.085f, .045f, u), -.070f)), way = g.BodyWay(Vector3.Normalize(new Vector3(side * .05f, .06f, -1)));
                        Vector3 up = Vector3.Normalize(g.BodyWay(new Vector3(side * Mix(.2f, 1.3f, u), 1, 0)));
                        m.Blade(4, r =>
                        {
                            float t = r / 3f;
                            Vector3 along = Vector3.Normalize(way - Vector3.UnitY * (1.1f * t)), across = Vector3.Normalize(Vector3.Cross(up, along));
                            return (root + way * (length * t) - Vector3.UnitY * (length * .5f * t * t), across * (.050f * (1 - .4f * t)), Vector3.Cross(along, across));
                        }, (_, _) => black, length, .05f);
                    }
            }
        };
        return who < 3 ? adult : adult.Young(.80f, (s, a) => s > 1.18f ? a > .7f ? white : MathF.Sin(s * 50) > 0 ? Rgb(.30f, .29f, .29f) : Rgb(.52f, .50f, .49f) : Rgb(.90f, .87f, .82f)) with { Bare = 9 };
    }
}
