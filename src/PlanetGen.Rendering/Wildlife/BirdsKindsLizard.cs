using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>Measurements and colours of crocodile, monitor and iguana.</summary>
internal static partial class Birds
{
    private static Reptile Crocodile(int who)
    {
        bool young = who == 3;
        uint back = who == 2 ? Rgb(.48f, .43f, .29f) : young ? Rgb(.60f, .56f, .34f) : Rgb(.42f, .42f, .30f), dark = young ? Rgb(.16f, .15f, .11f) : Rgb(.19f, .19f, .15f);
        uint flank = Tint.Mix(back, Rgb(.72f, .67f, .44f), .40f), belly = Rgb(.90f, .85f, .64f), horn = Rgb(.14f, .13f, .12f), teeth = Rgb(.93f, .89f, .76f);
        float Band(float s) => s < 1.05f ? Smooth(.1f, .7f, MathF.Sin(s * 34)) : Smooth(.3f, .9f, MathF.Sin(s * 19)) * .7f;
        uint Coat(float s, float a)
        {
            float under = Smooth(.60f, .82f, a) * (s < .7f ? .5f : 1);
            uint c = Blend(back, flank, Smooth(.15f, .55f, a) + .3f * Mottle(s, a, 47) - .2f);
            c = Blend(c, dark, Band(s) * (young ? .8f : .6f) * Smooth(.80f, .55f, a));
            return Blend(c, belly, under);
        }
        var big = new Reptile
        {
            Tail = 1.95f, Trunk = .98f, Neck = .42f, Head = .64f, Square = .86f, Chin = Blend(flank, belly, .40f), Coat = Coat, Bend = 11, Grain = .62f,
            Body =
            [
                (.03f, .012f, .020f, .014f), (.15f, .022f, .045f, .032f), (.30f, .036f, .062f, .048f), (.45f, .055f, .078f, .066f), (.60f, .080f, .092f, .083f), (.75f, .112f, .106f, .102f),
                (.88f, .146f, .120f, .120f), (1.0f, .178f, .130f, .134f), (1.14f, .208f, .142f, .154f), (1.32f, .252f, .150f, .176f), (1.52f, .276f, .155f, .186f), (1.72f, .264f, .154f, .180f),
                (1.90f, .224f, .148f, .164f), (2.05f, .190f, .140f, .150f), (2.35f, .162f, .126f, .134f), (2.70f, .158f, .116f, .120f), (2.92f, .166f, .108f, .098f), (3.05f, .166f, .092f, .040f),
                (3.18f, .150f, .084f, .022f), (3.29f, .128f, .080f, .017f), (3.38f, .114f, .061f, .016f), (3.52f, .102f, .050f, .016f), (3.66f, .096f, .045f, .016f), (3.80f, .086f, .041f, .016f),
                (3.91f, .092f, .046f, .017f), (3.975f, .072f, .034f, .014f)
            ],
            Jaw = [(.03f, .148f, .092f), (.16f, .140f, .080f), (.30f, .114f, .064f), (.45f, .100f, .054f), (.62f, .092f, .048f), (.78f, .081f, .043f), (.90f, .078f, .038f), (.96f, .060f, .026f)],
            Fore = new(1.93f, .21f, .20f, .09f, .12f, .066f, .034f, .345f, .06f, 5, Blend(back, flank, .35f), horn),
            Rear = new(1.07f, .27f, .25f, .14f, .15f, .090f, .042f, .375f, .05f, 4, Blend(back, flank, .35f), horn),
            Standing = new(.225f, .225f, .20f), Walking = new(.37f, .345f, .37f), Level = 0,
            Eye = (3.262f, .15f, .0175f, .052f), Iris = Rgb(.60f, .52f, .20f), Scale = who == 0 ? .76f : who == 2 ? .82f : 1,
            Extra = (m, g, lod) => Armour(m, g, lod, dark, back, teeth)
        };
        if (!young) return big;
        // Short in the snout, big in the head and the eyes.
        return big with
        {
            Scale = .30f, Head = .60f, Neck = .36f, Tail = 1.85f, Grain = 1.5f, Eye = (3.27f, .15f, .026f, .062f),
            Body = [.. big.Body.Select(b => b.S > 2.8f ? b with { Half = b.Half * 1.16f, Top = b.Top * 1.16f } : b.S is > 1 and < 2 ? b with { Half = b.Half * .84f, Low = b.Low * .86f, Top = b.Top * .92f } : b with { Half = b.Half * .9f })],
            Jaw = [.. big.Jaw.Select(j => j with { Half = j.Half * 1.16f })]
        };
    }

    /// <summary>The keels on a crocodile's back and tail, the knobs of its eyes and nostrils, and its teeth.</summary>
    private static void Armour(BirdMesh m, Crawler g, int lod, uint dark, uint back, uint teeth)
    {
        if (lod == 2) return;
        m.Skin = KitMaterial.Reptile;
        void Keel(float s, float a, float length, float width, float height, float lean)
        {
            BirdSlice c = g.Slice(s);
            Vector3 along = Vector3.Cross(c.Side, c.Up);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 at = c.At(sign > 0 ? 2 - a : a, g.F.Square), up = Vector3.Normalize(c.Up + c.Side * (sign * a * 1.6f));
                Spike(m, at, along, up, length, width, height, lean, Tint.Mix(back, dark, .35f), Tint.Mix(back, dark, .75f));
                if (a == 0) return;
            }
        }
        int trunk = lod == 0 ? 10 : 4;
        for (int i = 0; i < trunk; i++)
        {
            float s = 1.02f + .92f * i / (trunk - 1f), step = .92f * g.F.Trunk / (trunk - 1);
            Keel(s, .085f, step * .96f, .060f, .032f, .22f);
            if (lod == 0) Keel(s + .04f, .235f, step * .92f, .062f, .030f, .22f);
        }
        if (lod == 0)
        {
            foreach (var (s, a) in new[] { (2.28f, .10f), (2.46f, .10f), (2.40f, .26f), (2.72f, .12f) }) Keel(s, a, .085f, .055f, .034f, .2f);
        }
        // Two crests on the tail that run into one.
        int two = lod == 0 ? 6 : 2, one = lod == 0 ? 9 : 3;
        for (int i = 0; i < two; i++) Keel(.94f - .40f * i / (two - 1f), Mix(.20f, .10f, i / (two - 1f)), .80f / two, .030f, Mix(.045f, .072f, i / (two - 1f)), .34f);
        for (int i = 0; i < one; i++) Keel(.47f - .42f * i / (one - 1f), 0, .84f / one, .026f, Mix(.082f, .040f, i / (one - 1f)), .38f);

        // The eyes sit in knobs over the skull.
        var (ahead, side, up) = g.SkullAxes;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var (eye, _) = g.OnSkin(g.F.Eye.S, g.F.Eye.Round, sign);
            Vector3 knob = Knob(g, sign);
            float size = g.F.Eye.Knob;
            if (lod == 0) m.Dome(eye, knob, ahead, size, size * .70f, 8, [(1, back), (.72f, back), (.40f, Tint.Mix(back, dark, .4f))], 1.25f, [-.45f, .62f, .95f, 1]);
            else m.Dome(eye - knob * (size * .24f), knob, ahead, size, size * .9f, 4, [(1, back)], 1.25f);
            if (lod > 0) continue;
            m.Dome(g.OnSkin(3.925f, .13f, sign).At, up, ahead, .026f, .013f, 6, [(1, back), (.5f, back), (.42f, Black)], rise: [-.7f, .9f, 1, .6f]);
            // The upper teeth stand outside the lower jaw; some of the lower ones show in front.
            for (int i = 0; i < 9; i++)
            {
                float t = .40f + .565f * i / 8, big = i is 5 or 6 ? 1.35f : i is 3 or 8 ? 1.15f : .85f;
                var (half, _, low) = Radii(g.F, 3 + t);
                Tooth(g.Skull(t, half * .88f * sign, .004f), -g.SkullAxes.Up + side * (sign * .10f), .004f + low + .021f * big);
            }
            for (int i = 0; i < 4; i++)
            {
                float t = .50f + .14f * i;
                Tooth(g.Jaw(t, Radii(g.F, 3 + t).Half * .82f * sign, -.022f), g.JawAxes.Up + side * (sign * .15f), i == 2 ? .036f : .025f);
            }
        }

        void Tooth(Vector3 root, Vector3 way, float length)
        {
            m.Skin = KitMaterial.Skin;
            m.Rod([root, root + Vector3.Normalize(way) * length], [length * .26f, 0], 3, _ => teeth, sharpEnd: true, across: side);
            m.Skin = KitMaterial.Reptile;
        }
    }

    private static Reptile Monitor(int who)
    {
        bool young = who == 3;
        uint slate = who == 2 ? Rgb(.42f, .35f, .23f) : Rgb(.27f, .27f, .23f), yellow = young ? Rgb(1, .86f, .32f) : who == 2 ? Rgb(.84f, .70f, .40f) : Rgb(.88f, .78f, .36f), belly = Rgb(.92f, .85f, .58f);
        uint Coat(float s, float a)
        {
            if (s > 3) return Blend(slate, a > .62f ? belly : yellow, a > .62f ? .9f : .35f * Smooth(.35f, .6f, a) + (s > 3.5f ? .18f : 0));
            // Rows of yellow rings across the back, bands on the tail.
            float ring = s < 1.04f ? Smooth(.2f, .7f, MathF.Cos(s / .09f * MathF.PI)) : Smooth(.2f, .7f, MathF.Cos((s - 1.08f) / .085f * MathF.PI)) * (MathF.Cos(a * 6 * MathF.PI) > 0 ? .25f : 1);
            uint c = Blend(slate, yellow, ring * (young ? 1 : .8f) * (s < 1 ? 1 : .85f));
            return Blend(c, belly, Smooth(.66f, .86f, a) * (s < .8f ? .5f : 1));
        }
        var grown = new Reptile
        {
            Tail = 1.02f, Trunk = .44f, Neck = .20f, Head = .150f, Chin = belly, Coat = Coat, Bend = 19, Grain = 2.2f,
            Body =
            [
                (.02f, .003f, .006f, .004f), (.10f, .006f, .010f, .007f), (.19f, .009f, .014f, .010f), (.28f, .012f, .018f, .014f), (.37f, .015f, .022f, .018f), (.46f, .019f, .026f, .023f), (.55f, .023f, .029f, .027f),
                (.64f, .027f, .032f, .032f), (.73f, .031f, .035f, .036f), (.82f, .036f, .038f, .040f), (.91f, .043f, .041f, .044f), (1.0f, .051f, .044f, .049f), (1.08f, .056f, .047f, .053f), (1.165f, .061f, .050f, .057f), (1.25f, .067f, .052f, .061f), (1.335f, .072f, .054f, .064f), (1.42f, .076f, .056f, .067f),
                (1.505f, .078f, .057f, .068f), (1.59f, .077f, .057f, .067f), (1.675f, .074f, .056f, .064f), (1.76f, .070f, .055f, .061f), (1.845f, .064f, .053f, .057f), (1.93f, .058f, .051f, .054f), (2.02f, .053f, .048f, .051f), (2.25f, .043f, .041f, .044f), (2.55f, .039f, .037f, .040f), (2.85f, .041f, .034f, .036f),
                (3.03f, .041f, .032f, .013f), (3.18f, .040f, .031f, .007f), (3.36f, .034f, .029f, .005f), (3.55f, .026f, .022f, .004f), (3.76f, .019f, .017f, .004f), (3.93f, .014f, .012f, .004f)
            ],
            Jaw = [(.02f, .038f, .024f), (.22f, .036f, .022f), (.42f, .029f, .017f), (.64f, .021f, .013f), (.82f, .016f, .010f), (.95f, .010f, .007f)],
            Fore = new(1.92f, .092f, .085f, .034f, .058f, .029f, .0125f, .150f, .035f, 5, slate, Rgb(.10f, .09f, .08f)),
            Rear = new(1.06f, .108f, .100f, .050f, .066f, .036f, .0145f, .160f, .030f, 5, slate, Rgb(.10f, .09f, .08f)),
            Standing = new(.105f, .135f, .235f), Walking = new(.128f, .135f, .185f), Level = -4, Eye = (3.40f, .36f, .0064f, 0), Iris = Rgb(.50f, .36f, .14f), Scale = who == 0 ? .86f : who == 2 ? .92f : 1.05f,
            Extra = (m, g, lod) =>
            {
                if (lod > 0) return;
                m.Skin = KitMaterial.Skin;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Mark(m, g, 3.14f, .42f, sign, .0070f, Rgb(.12f, .11f, .10f));
                    Mark(m, g, 3.80f, .30f, sign, .0034f, Black);
                }
                DrawTongue(m, g.Skull(.86f, 0, -.004f), Vector3.Normalize(g.SkullAxes.Along * 3 + g.JawAxes.Along), g.SkullAxes.Side, .015f + .10f * g.P.Tongue, .0022f, Rgb(.28f, .16f, .30f));
            }
        };
        return young ? Childish(grown, .42f, 1.24f) : grown;
    }

    private static Reptile Iguana(int who)
    {
        bool young = who == 3, male = who == 1;
        uint green = who switch { 0 => Rgb(.44f, .62f, .27f), 1 => Rgb(.58f, .58f, .30f), 2 => Rgb(.48f, .60f, .50f), _ => Rgb(.42f, .82f, .24f) };
        uint pale = Tint.Mix(green, Rgb(.90f, .94f, .70f), .55f), dark = Rgb(.18f, .18f, .13f), rust = Rgb(.84f, .48f, .20f), spine = male ? Rgb(.86f, .68f, .42f) : Tint.Mix(green, pale, .6f);
        uint Coat(float s, float a)
        {
            if (s > 3) return Blend(male ? Tint.Mix(green, pale, .45f) : green, pale, Smooth(.2f, .8f, a));
            if (s < .90f) return Blend(Blend(green, pale, Smooth(.4f, .9f, a) * .6f), dark, Smooth(-.1f, .5f, MathF.Cos((s - .10f) / .08f * MathF.PI)) * .82f);
            // Dark bars down the flanks and over the shoulder.
            float bar = Smooth(.45f, .95f, MathF.Sin(s * 23 + .5f)) * Smooth(.75f, .45f, a);
            uint c = Blend(green, pale, Smooth(.55f, .85f, a));
            if (male) c = Blend(c, rust, Smooth(1.5f, 2.05f, s) * Smooth(.15f, .5f, a) * .55f);
            return Blend(c, dark, bar * (young ? .25f : .55f));
        }
        var grown = new Reptile
        {
            Tail = .98f, Trunk = .30f, Neck = .085f, Head = .088f, Chin = pale, Coat = Coat, Bend = 17, Grain = 3.6f,
            Body =
            [
                (.02f, .0025f, .003f, .003f), (.10f, .005f, .006f, .005f), (.18f, .007f, .009f, .008f), (.26f, .009f, .012f, .010f), (.34f, .011f, .015f, .013f), (.42f, .014f, .018f, .016f), (.50f, .016f, .021f, .019f),
                (.58f, .019f, .024f, .022f), (.66f, .022f, .027f, .026f), (.74f, .026f, .030f, .029f), (.82f, .030f, .034f, .034f), (.91f, .035f, .038f, .039f), (1.02f, .041f, .044f, .046f), (1.2f, .054f, .052f, .058f),
                (1.4f, .064f, .057f, .068f), (1.6f, .066f, .058f, .070f), (1.8f, .057f, .056f, .062f), (1.98f, .044f, .051f, .051f), (2.35f, .035f, .042f, .042f), (2.75f, .034f, .036f, .036f), (3.03f, .035f, .033f, .014f),
                (3.22f, .035f, .034f, .008f), (3.42f, .032f, .033f, .006f), (3.62f, .025f, .027f, .005f), (3.80f, .020f, .020f, .005f), (3.94f, .014f, .012f, .004f)
            ],
            Jaw = [(.03f, .035f, .026f), (.22f, .034f, .024f), (.42f, .030f, .018f), (.62f, .023f, .014f), (.80f, .018f, .011f), (.94f, .012f, .008f)],
            Fore = new(1.90f, .070f, .064f, .022f, .044f, .0215f, .0092f, .108f, .032f, 5, Blend(green, dark, .22f), Rgb(.12f, .11f, .10f)),
            Rear = new(1.07f, .084f, .080f, .038f, .062f, .0275f, .0105f, .112f, .022f, 5, Blend(green, dark, .22f), Rgb(.12f, .11f, .10f)),
            Standing = new(.082f, .128f, .182f), Walking = new(.098f, .112f, .145f), Level = 4, Eye = (3.44f, .36f, .0058f, 0), Iris = Rgb(.72f, .44f, .16f), Scale = who == 0 ? .92f : male ? 1.08f : 1,
            Extra = (m, g, lod) => Crest(m, g, lod, young ? .4f : male ? 1.25f : .85f, spine, pale, green)
        };
        return young ? Childish(grown, .38f, 1.30f) : grown;
    }

    /// <summary>A flat dark place on the head: the drum of an ear, a nostril.</summary>
    private static void Mark(BirdMesh m, Crawler g, float s, float round, int sign, float radius, uint ink)
    {
        var (at, outward) = g.OnSkin(s, round, sign);
        m.Skin = KitMaterial.Skin;
        m.Dome(at, outward, g.SkullAxes.Up, radius, radius * .3f, 6, [(1, ink)], 1.25f, [-.35f, 1]);
    }

    /// <summary>A young one: a big head and eyes, a slim body, thin legs.</summary>
    private static Reptile Childish(Reptile f, float scale, float head) => f with
    {
        Scale = scale, Grain = f.Grain * 1.7f, Head = f.Head * (1 + (head - 1) * .6f), Eye = f.Eye with { Radius = f.Eye.Radius * 1.55f },
        Body = [.. f.Body.Select(b => b.S > 2.8f ? b with { Half = b.Half * head, Top = b.Top * head } : b with { Half = b.Half * .82f, Top = b.Top * .88f, Low = b.Low * .86f })],
        Jaw = [.. f.Jaw.Select(j => j with { Half = j.Half * head, Low = j.Low * head * .92f })],
        Fore = f.Fore with { Thick = f.Fore.Thick * .84f }, Rear = f.Rear with { Thick = f.Rear.Thick * .84f }
    };

    /// <summary>What an iguana has of its own: spines from the neck to the tail, a flap under the throat and a round scale on the cheek.</summary>
    private static void Crest(BirdMesh m, Crawler g, int lod, float size, uint spine, uint pale, uint green)
    {
        if (lod == 2) return;
        m.Skin = KitMaterial.Skin;
        int n = lod == 0 ? 30 : 7;
        for (int i = 0; i < n; i++)
        {
            float u = i / (n - 1f), s = u < .24f ? Mix(2.96f, 2, u / .24f) : u < .72f ? Mix(2, 1, (u - .24f) / .48f) : Mix(1, .72f, (u - .72f) / .28f);
            float high = size * (u < .24f ? Mix(.018f, .038f, u / .24f) : Mix(.036f, .007f, (u - .24f) / .76f)), wide = lod == 0 ? .0135f : .05f;
            BirdSlice c = g.Slice(s);
            Spike(m, c.At(0) - c.Up * .001f, Vector3.Cross(c.Side, c.Up), c.Up, wide, .0045f, high, lod == 0 ? 1.1f : .4f, Tint.Mix(spine, green, .5f), spine);
        }

        // The flap hangs from the chin to the breast.
        m.Skin = KitMaterial.Reptile;
        Vector3 chin = g.Jaw(.55f, 0, -.014f), breast = g.Slice(2.35f).At(1) + new Vector3(0, .006f, 0), mid = (chin + breast) / 2, along = chin - breast;
        Vector3 right = -g.SkullAxes.Side;
        float drop = .052f * MathF.Min(1.1f, size);
        m.Blade(4, r =>
        {
            float t = r / 3f;
            Vector3 at = mid - Vector3.UnitY * (drop * t) - Vector3.Normalize(along) * (.010f * t);
            return (at, along * (r == 0 ? 1 : r == 1 ? .86f : .52f), right);
        }, (r, _) => Tint.Mix(green, pale, .3f + .5f * r / 3), drop, .07f, .06f);
        if (lod > 0) return;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var (_, side, up) = g.JawAxes;
            m.Skin = KitMaterial.Skin;
            m.Dome(g.Jaw(.19f, g.F.Jaw[1].Half * .84f * sign, -.0125f), side * sign - up * .30f, up, .0100f, .0036f, 8, [(1, Tint.Scale(pale, .7f)), (.8f, pale)], rise: [-.9f, .6f, 1]);
            Mark(m, g, 3.21f, .43f, sign, .0044f, Rgb(.24f, .21f, .15f));
            Mark(m, g, 3.84f, .30f, sign, .0026f, Black);
        }
    }
}
