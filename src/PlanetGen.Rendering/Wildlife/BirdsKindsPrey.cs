using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours: eagles, the buzzard, the vulture and the owl.</summary>
internal static partial class Birds
{
    /// <summary>Pulling at something held under the feet: down, a tug, up.</summary>
    private static readonly float[] Tearing = [1, 1, .94f, .82f, .62f, .60f, .75f, .92f];

    /// <summary>Broken light and dark, for feathers with pale edges.</summary>
    private static float Mottle(float s, float a, float rows = 60) => .5f + .5f * MathF.Sin(s * rows + MathF.Sin(a * 21) * 2.1f);

    private static Form GoldenEagle(int who)
    {
        uint brown = Rgb(.29f, .195f, .125f), dark = Rgb(.19f, .13f, .095f), gold = Rgb(.70f, .48f, .24f), yellow = Rgb(.92f, .70f, .20f), horn = Rgb(.17f, .16f, .17f);
        uint Coat(float s, float a) => s > 1.0f && s < 2.62f && a < .66f ? Blend(gold, brown, Smooth(.35f, .66f, a) + .25f * Mottle(s, a, 34)) : Blend(dark, brown, .3f + .7f * Mottle(s, a));
        var adult = new Form
        {
            Body = .40f, Deep = .225f, Wide = .215f, Carriage = 42, Aloft = 1, Trunk = Trunk.Chesty, Rise = .08f,
            Neck = .085f, NeckMid = .068f, NeckTop = .050f, Stand = [58, 62, 52, 26], Flight = [2, 0, -2, -6], Reach = [20, -30, -64, -80], HeadReach = -98, Bow = -40, HeadLevel = -5, HeadFlight = -8,
            Head = .098f, HeadDeep = .080f, HeadWide = .070f, Crown = [.95f, .92f, .80f], Throat = [.98f, 1, .92f],
            Beak = Hooked(.066f, .042f, .029f, (t, _) => t < .22f ? yellow : Blend(Rgb(.36f, .35f, .36f), horn, t * 1.6f)),
            Eye = new(.0078f, Rgb(.70f, .42f, .14f)) { Along = .66f, Round = .355f, Brow = 1, Ahead = 14, Rim = Rgb(.42f, .32f, .16f) },
            Leg = new() { Tibia = .115f, Tarsus = .098f, Toe = .092f, Thin = .0092f, Thigh = .056f, Feathered = 1.86f, Spread = .066f, Along = -.16f, Below = .30f, Ink = yellow, Feathers = Blend(brown, gold, .2f), Claw = .42f, Hind = .72f },
            Wing = new() { Span = 2.10f, Chord = .39f, Arm = .50f, Round = .55f, Fingers = .95f, Primaries = 9, Secondaries = 9, Sweep = 5, Rise = 9, Droop = 7, Beat = 36, Close = .45f, Glide = .04f, Folded = .56f, Beyond = .22f, Down = .56f, Tips = .14f,
                           Ink = new() { Coverts = brown, Shoulder = Blend(brown, gold, .22f), Greater = Blend(brown, gold, .42f), Secondaries = dark, Tertials = brown, Primaries = Rgb(.13f, .10f, .085f), UnderCoverts = Rgb(.33f, .22f, .15f), UnderSecondaries = Rgb(.36f, .30f, .25f), UnderPrimaries = Rgb(.40f, .35f, .31f), UnderTips = dark, TipFrom = .55f } },
            Tail = new() { Length = .29f, Width = .115f, Shut = 7, Open = 46, Wedge = .06f, Slope = 2, Ink = (x, _, _) => x > .78f ? Rgb(.13f, .10f, .08f) : Blend(Rgb(.40f, .33f, .27f), dark, .4f + .4f * MathF.Sin(x * 40)) },
            Coat = Coat, Pecks = Tearing, Walk = .36f, Fly = 4.8f, Glide = 40, Grain = 1.8f, Scale = who == 1 ? .92f : 1
        };
        // White at the root of the tail and in the wings, until it is five years old.
        return who < 3 ? adult : adult with
        {
            Scale = .90f, Eye = adult.Eye with { Iris = Rgb(.30f, .18f, .10f) }, Coat = (s, a) => s is > 1 and < 2.6f && a < .6f ? Blend(gold, dark, .45f) : dark,
            Wing = adult.Wing with { Ink = adult.Wing.Ink with { Coverts = dark, Shoulder = dark, Greater = brown, UnderPrimaries = Rgb(.90f, .88f, .85f), UnderSecondaries = Rgb(.72f, .69f, .66f), UnderTips = dark, TipFrom = .5f } },
            Tail = adult.Tail with { Ink = (x, _, _) => x > .66f ? dark : Rgb(.95f, .93f, .90f) }
        };
    }

    private static Form SeaEagle(int who)
    {
        uint brown = Rgb(.42f, .32f, .23f), dark = Rgb(.25f, .19f, .145f), pale = Rgb(.80f, .70f, .55f), yellow = Rgb(.93f, .76f, .30f), white = Rgb(.96f, .95f, .92f);
        uint Coat(float s, float a) => s > 1.05f ? Blend(pale, brown, (2.0f - s) * .5f + .22f * Mottle(s, a, 30)) : Blend(dark, Blend(brown, pale, .35f), Mottle(s, a) * (.4f + .6f * s));
        var adult = new Form
        {
            Body = .42f, Deep = .245f, Wide = .235f, Carriage = 40, Aloft = 1, Trunk = Trunk.Chesty, Rise = .08f,
            Neck = .115f, NeckMid = .070f, NeckTop = .052f, Stand = [56, 64, 54, 26], Flight = [2, 0, -2, -5], Reach = [18, -32, -64, -78], HeadReach = -96, Bow = -40, HeadLevel = -6, HeadFlight = -6,
            Head = .108f, HeadDeep = .082f, HeadWide = .072f, Crown = [.94f, .90f, .80f], Throat = [.98f, 1, .96f],
            // The biggest bill of all eagles here.
            Beak = Hooked(.096f, .060f, .037f, (_, _) => yellow),
            Eye = new(.0076f, Rgb(.88f, .74f, .34f)) { Along = .64f, Round = .355f, Brow = .85f, Ahead = 14, Rim = Rgb(.72f, .58f, .30f) },
            Leg = new() { Tibia = .110f, Tarsus = .100f, Toe = .098f, Thin = .0104f, Thigh = .056f, Feathered = 1.30f, Spread = .070f, Along = -.16f, Below = .30f, Ink = yellow, Feathers = brown, Claw = .42f, Hind = .70f },
            Wing = new() { Span = 2.35f, Chord = .47f, Arm = .52f, Round = .60f, Fingers = 1, Primaries = 9, Secondaries = 10, Sweep = 3, Rise = 4, Droop = 0, Beat = 34, Close = .42f, Glide = .02f, Folded = .62f, Beyond = .18f, Down = .58f, Tips = .12f,
                           Ink = new() { Coverts = brown, Shoulder = Blend(brown, pale, .4f), Greater = Blend(brown, pale, .22f), Secondaries = dark, Tertials = brown, Primaries = Rgb(.15f, .115f, .095f), UnderCoverts = Rgb(.35f, .265f, .20f), UnderSecondaries = Rgb(.27f, .22f, .18f), UnderPrimaries = Rgb(.25f, .20f, .17f) } },
            Tail = new() { Length = .20f, Width = .135f, Shut = 12, Open = 66, Wedge = .34f, Slope = 2, Ink = (_, _, _) => white },
            Coat = Coat, Pecks = Tearing, Walk = .37f, Fly = 5.2f, Glide = 42, Grain = 1.7f, Scale = who == 1 ? .92f : 1
        };
        return who < 3 ? adult : adult with
        {
            Scale = .90f, Coat = (s, a) => s > 1.4f ? dark : Blend(dark, Rgb(.66f, .53f, .40f), Mottle(s, a) * .8f), Beak = adult.Beak with { Ink = (t, _) => t < .2f ? Rgb(.66f, .58f, .36f) : Rgb(.24f, .22f, .21f) },
            Eye = adult.Eye with { Iris = Rgb(.32f, .20f, .12f) }, Tail = adult.Tail with { Ink = (x, _, _) => x > .75f ? dark : Rgb(.62f, .55f, .48f) }
        };
    }

    private static Form Buzzard(int who)
    {
        uint brown = who == 2 ? Rgb(.50f, .37f, .25f) : Rgb(.34f, .245f, .165f), dark = Rgb(.22f, .165f, .12f), cream = Rgb(.86f, .77f, .63f), yellow = Rgb(.92f, .70f, .22f), horn = Rgb(.18f, .17f, .18f);
        // A pale crescent across the breast, streaks above it and bars below.
        uint Coat(float s, float a)
        {
            if (s > 1) return a > .72f ? Blend(cream, brown, .35f + .4f * Mottle(s, a, 40)) : Blend(dark, brown, .4f + .6f * Mottle(s, a, 36));
            if (a < .52f) return Blend(dark, brown, .35f + .65f * Mottle(s, a));
            return s is > .60f and < .80f ? cream : Blend(cream, brown, s > .8f ? .55f + .3f * Mottle(s, a, 50) : .25f + .55f * (.5f + .5f * MathF.Sin(s * 90)));
        }
        var adult = new Form
        {
            Body = .255f, Deep = .148f, Wide = .142f, Carriage = 50, Aloft = 1, Trunk = Trunk.Chesty, Rise = .07f,
            Neck = .045f, NeckMid = .048f, NeckTop = .041f, Stand = [62, 62, 48, 20], Flight = [2, 0, -2, -6], Reach = [20, -30, -64, -80], HeadReach = -98, Bow = -46, HeadLevel = -5, HeadFlight = -8,
            Head = .068f, HeadDeep = .060f, HeadWide = .054f, Crown = [.96f, .98f, .84f], Throat = [.98f, 1, .92f],
            Beak = Hooked(.033f, .024f, .0175f, (t, _) => t < .28f ? yellow : horn),
            Eye = new(.0062f, Rgb(.50f, .30f, .13f)) { Along = .64f, Round = .36f, Brow = .8f, Ahead = 14, Rim = Rgb(.50f, .40f, .20f) },
            Leg = new() { Tibia = .078f, Tarsus = .074f, Toe = .054f, Thin = .0056f, Thigh = .034f, Feathered = 1.12f, Spread = .040f, Along = -.18f, Below = .30f, Ink = yellow, Feathers = Blend(brown, cream, .25f), Claw = .40f, Hind = .66f },
            Wing = new() { Span = 1.26f, Chord = .235f, Arm = .48f, Round = .62f, Fingers = .80f, Primaries = 9, Secondaries = 8, Sweep = 6, Rise = 9, Droop = 2, Beat = 40, Close = .48f, Glide = .05f, Folded = .375f, Beyond = .22f, Down = .56f, Tips = .12f,
                           Ink = new() { Coverts = brown, Shoulder = Blend(brown, cream, .12f), Greater = Blend(brown, cream, .30f), Secondaries = dark, Tertials = brown, Primaries = Rgb(.17f, .13f, .10f), UnderCoverts = Blend(brown, cream, .30f), Edge = dark, UnderSecondaries = Rgb(.78f, .72f, .62f), UnderPrimaries = Rgb(.88f, .83f, .75f), UnderTips = Rgb(.14f, .11f, .09f), TipFrom = .66f } },
            Tail = new() { Length = .175f, Width = .080f, Shut = 8, Open = 78, Wedge = .05f, Slope = 2, Ink = (x, _, up) => x > .86f ? dark : Blend(up ? brown : cream, dark, .30f + .30f * MathF.Sin(x * 50)) },
            Coat = Coat, Pecks = Tearing, Walk = .24f, Fly = 3.1f, Glide = 28, Grain = 2.4f, Scale = who == 1 ? .95f : 1
        };
        return who < 3 ? adult : adult with { Scale = .92f, Coat = (s, a) => a < .5f && s < 2.1f ? Blend(brown, cream, .22f * Mottle(s, a)) : Blend(cream, brown, .15f + .55f * Mottle(s, a, 70)), Eye = adult.Eye with { Iris = Rgb(.60f, .56f, .48f) } };
    }

    private static Form Vulture(int who)
    {
        uint sand = Rgb(.66f, .54f, .41f), dark = Rgb(.17f, .14f, .125f), white = Rgb(.94f, .91f, .85f), down = Rgb(.88f, .85f, .79f), horn = Rgb(.62f, .58f, .46f);
        uint Coat(float s, float a) => s > 2.16f ? Blend(down, Rgb(.72f, .70f, .66f), Smooth(2.5f, 2.95f, s)) : s > 1.05f ? Blend(Rgb(.80f, .74f, .67f), Rgb(.72f, .62f, .58f), .5f + .5f * MathF.Sin(s * 60)) : s > .93f ? white
            : a < .3f ? Blend(sand, Rgb(.50f, .39f, .29f), .5f * Mottle(s, a)) : Blend(sand, Rgb(.74f, .60f, .46f), Mottle(s, a, 40));
        var adult = new Form
        {
            Body = .50f, Deep = .30f, Wide = .29f, Carriage = 38, Aloft = 2, Trunk = Trunk.Chesty, Rise = -.02f,
            Neck = .235f, NeckLow = .060f, NeckMid = .031f, NeckTop = .029f, Stand = [30, 72, 98, 28], Flight = [24, 60, 22, -10], Reach = [0, -36, -66, -84], HeadReach = -92, Bow = -44, HeadLevel = -14, HeadFlight = -18,
            Head = .098f, HeadDeep = .064f, HeadWide = .053f, Crown = [.90f, .92f, .80f],
            Beak = Hooked(.072f, .046f, .028f, (t, _) => t < .25f ? Rgb(.40f, .39f, .40f) : Blend(horn, Rgb(.42f, .39f, .33f), t)),
            Eye = new(.0068f, Rgb(.62f, .44f, .20f)) { Along = .64f, Round = .37f, Brow = .35f, Rim = Rgb(.42f, .38f, .36f) },
            Leg = new() { Tibia = .135f, Tarsus = .110f, Toe = .100f, Thin = .0112f, Thigh = .066f, Feathered = .96f, Spread = .078f, Along = -.17f, Below = .30f, Ink = Rgb(.52f, .50f, .48f), Feathers = Blend(sand, white, .25f), Claw = .28f, Hind = .5f },
            Wing = new() { Span = 2.62f, Chord = .52f, Arm = .53f, Round = .60f, Fingers = 1, Primaries = 9, Secondaries = 11, Sweep = 3, Rise = 7, Droop = 5, Beat = 32, Close = .40f, Glide = .02f, Folded = .70f, Beyond = .16f, Down = .58f, Tips = .10f,
                           Ink = new() { Coverts = sand, Shoulder = Rgb(.72f, .60f, .46f), Greater = Blend(sand, dark, .35f), Secondaries = dark, Tertials = Rgb(.33f, .27f, .22f), Primaries = Rgb(.12f, .10f, .095f), UnderCoverts = Rgb(.72f, .62f, .50f), UnderSecondaries = Rgb(.27f, .235f, .21f), UnderPrimaries = Rgb(.22f, .19f, .175f) } },
            Tail = new() { Length = .20f, Width = .14f, Shut = 8, Open = 56, Wedge = .16f, Slope = 0, Ink = (_, _, _) => dark },
            Coat = Coat, Cuts = [.93f, 1.05f], Bare = 1.05f, Pecks = Tearing, Walk = .42f, Fly = 5.4f, Glide = 48, Grain = 1.5f, Scale = who == 0 ? 1.02f : who == 2 ? .96f : 1,
            // A ruff of loose down round the foot of the neck.
            Extra = (m, g, lod) =>
            {
                if (lod == 2) return;
                int n = lod == 0 ? 11 : 6;
                BirdSlice c = g.Slice(1.0f);
                Vector3 d = g.Along(1.0f);
                m.Skin = KitMaterial.Fur;
                for (int k = 0; k < n; k++)
                {
                    float a = 2f * k / n, len = .105f * (1 + .25f * MathF.Cos(a * MathF.PI)) * (k % 2 == 0 ? 1 : .86f);
                    Vector3 rim = c.At(a), outward = Vector3.Normalize(rim - c.Centre), root = Vector3.Lerp(c.Centre, rim, .75f), way = Vector3.Normalize(outward * .9f + d * .35f);
                    m.Blade(4, r =>
                    {
                        float t = r / 3f;
                        Vector3 along = Vector3.Normalize(way - d * (1.6f * t)), across = Vector3.Normalize(Vector3.Cross(d, outward)) * (.075f * (1 - .25f * t));
                        return (root + way * (len * t) - d * (len * .75f * t * t), across, Vector3.Cross(along, Vector3.Normalize(across)));
                    }, (r, _) => r == 0 ? Tint.Scale(white, .85f) : white, len, .07f, .35f);
                }
            }
        };
        return who < 3 ? adult : adult with { Scale = .92f, Coat = (s, a) => s > 1.05f ? Rgb(.88f, .85f, .80f) : s > .93f ? Rgb(.62f, .48f, .35f) : Blend(Rgb(.50f, .36f, .25f), Rgb(.60f, .45f, .32f), Mottle(s, a)), Beak = adult.Beak with { Ink = (_, _) => Rgb(.24f, .22f, .22f) } };
    }

    private static Form SnowyOwl(int who)
    {
        // The old male is all white; females have dark bars, the young the most of them.
        float bars = who switch { 1 => .06f, 0 => .55f, 2 => .38f, _ => .75f };
        uint white = Rgb(1, .995f, .97f), bar = Rgb(.34f, .30f, .27f), yellow = Rgb(.96f, .76f, .16f), horn = Rgb(.13f, .125f, .13f);
        // Flat round discs about the eyes, with a grey rim.
        uint Coat(float s, float a) => s is > 2.52f and < 2.70f && a > .08f ? Blend(white, Rgb(.58f, .54f, .50f), .55f) : s > 1.7f ? s < 2.45f && a < .45f ? Blend(white, bar, bars * .7f * Mottle(s, a, 40)) : white : Blend(white, bar, bars * MathF.Pow(Mottle(s, a, 74), 1.6f) * (s > .85f && a > .5f ? .3f : 1));
        uint Barred(float x) => Blend(white, bar, bars * (.5f + .5f * MathF.Sin(x * 34)));
        var adult = new Form
        {
            Body = .30f, Deep = .215f, Wide = .220f, Carriage = 50, Aloft = 1, Trunk = Trunk.Chesty, Rise = .03f,
            Neck = .035f, NeckMid = .084f, NeckTop = .083f, Stand = [66, 62, 50, 18], Flight = [2, 0, 0, 0], Reach = [30, -10, -30, -44], HeadReach = -58, Bow = -58, HeadLevel = 0, HeadFlight = -2,
            // Nearly round, flat in front.
            Head = .112f, HeadDeep = .165f, HeadWide = .176f, Crown = [1.02f, 1.04f, .90f], Throat = [.98f, .94f, .84f], Cheek = [.99f, 1.03f, .92f],
            Beak = new(.026f, .024f, .016f, [1, 1, .84f, .55f, .2f], [.8f, .7f, .5f, .3f, .1f], [1, .85f, .65f, .42f, .16f], [-26, -44, -66, -86, -104], (_, _) => horn) { Slope = -18, Lower = .75f, Follow = .6f },
            Eye = new(.0125f, yellow) { Along = .87f, Round = .33f, Rim = Rgb(.10f, .09f, .09f), Brow = .0f, Ahead = 66, Pupil = .56f },
            Leg = new() { Tibia = .070f, Tarsus = .060f, Toe = .064f, Thin = .0080f, Thigh = .046f, Feathered = 1.95f, Spread = .050f, Along = -.20f, Below = .30f, Ink = Rgb(.95f, .93f, .90f), Feathers = white, Claw = .36f, Hind = .5f },
            Wing = new() { Span = 1.50f, Chord = .275f, Arm = .48f, Round = .55f, Fingers = .55f, Primaries = 9, Secondaries = 8, Sweep = 8, Rise = 6, Droop = -2, Beat = 42, Close = .45f, Folded = .42f, Beyond = .16f, Down = .54f, Tips = .10f,
                           Ink = new() { Coverts = Blend(white, bar, bars * .42f), Shoulder = Blend(white, bar, bars * .22f), Greater = Blend(white, bar, bars * .7f), Secondaries = Blend(white, bar, bars * .35f), Tertials = Blend(white, bar, bars * .5f), Primaries = Blend(white, bar, bars * .45f), UnderCoverts = white, UnderSecondaries = white, UnderPrimaries = white } },
            Tail = new() { Length = .16f, Width = .105f, Shut = 8, Open = 52, Slope = 2, Ink = (x, _, _) => Barred(x) },
            Coat = Coat, Pecks = Tearing, Walk = .22f, Fly = 3.6f, Glide = 24, Grain = 2.0f, Scale = who == 1 ? .92f : who == 3 ? .88f : 1,
            Extra = OwlFace(white)
        };
        return adult;
    }

    /// <summary>Lids over eyes that look ahead.</summary>
    private static Action<BirdMesh, Figure, int> OwlFace(uint face) => (m, g, lod) =>
    {
        if (lod > 0) return;
        Vector3 ahead = g.Along(3);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var (at, outward) = g.Skin(2.87f, .35f, sign);
            BirdSlice c = g.Slice(2.8f);
            Vector3 way = Vector3.Normalize(ahead * .9f + outward * .45f), side = c.Side * sign;
            m.Skin = KitMaterial.Fur;
            // Lids that half cover the eye from above.
            float r = g.F.Eye.Radius;
            m.Rod([at + side * (r * 1.8f) + c.Up * (r * .5f) - way * (r * .4f), at + side * (r * 1.0f) + c.Up * (r * 1.12f) + way * (r * .34f), at - side * (r * .2f) + c.Up * (r * 1.05f) + way * (r * .62f), at - side * (r * 1.5f) + c.Up * (r * .1f) + way * (r * .2f)],
                  [r * .10f, r * .46f, r * .44f, r * .10f], 5, _ => face, true, true);
        }
    };
}
