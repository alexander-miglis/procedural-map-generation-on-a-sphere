using System.Numerics;
using PlanetGen.Rendering.Medieval;

namespace PlanetGen.Rendering.Wildlife;

/// <summary>How the four-legged reptiles move.</summary>
internal static partial class Birds
{
    /// <summary>
    /// Standing, eating and walking. In a walk the hips and the shoulders swing against each other, which puts the
    /// foot that lands further ahead, and the tail carries the wave on backwards.
    /// </summary>
    private static Crawl Crawling(Species s, Reptile f, int who, Motion motion, float phase, float stride)
    {
        bool goes = motion is Motion.Walk or Motion.Run, run = motion == Motion.Run;
        float a = MathF.Tau * phase, down = run ? .5f : .625f;
        // A foot is furthest ahead just before it lands.
        float beat = a - MathF.Tau * (down - .5f) / 2, swing = goes ? f.Bend * (run ? 1.25f : 1) : 0, rest = who % 2 == 0 ? 1 : -1;
        Vector3 high = goes ? f.Walking * (run ? 1.08f : 1) : f.Standing;
        float feed = motion == Motion.Feed ? Keyed([.75f, 1, .92f, 1, .85f, 1, .96f, .8f], phase) : 0;
        if (motion == Motion.Feed) high = new Vector3(high.X, high.Y * .82f, Mix(high.Z, MathF.Sin(Rad(26)) * f.Head + f.Jaw[^1].Low * 1.6f, feed));
        float bob = goes ? .012f * high.Y * MathF.Cos(2 * a) : 0;

        var p = new Crawl
        {
            Way = x => x switch
            {
                // Lying in a bow when it stands still.
                < 1 => goes ? swing * (1 + .5f * (1 - x)) * MathF.Cos(beat - MathF.Tau * .75f * (1 - x)) : rest * (1 - x) * (30 + 3 * MathF.Sin(a - 3 * (1 - x))),
                < 2 => swing * MathF.Cos(beat) * MathF.Cos((x - 1) * MathF.PI),
                _ => -swing * MathF.Cos(beat) * (1 - .8f * (x - 2))
            },
            High = x =>
            {
                float hips = high.X + bob, tail = Radii(f, MathF.Min(x, .98f)).Low * 1.02f;
                if (x < 1) return Mix(tail, hips, MathF.Pow(Smooth(run ? 0 : .30f, 1.02f, x), 1.2f));
                if (x < 2) return Mix(hips, high.Y - bob, Smooth(1, 2, x));
                return Mix(high.Y - bob, high.Z, Smooth(1.9f, 3, x));
            },
            Pitch = f.Level + (motion == Motion.Feed ? Mix(-6, -26, feed) : goes ? -2 : 2 * MathF.Sin(a)),
            Turn = goes ? swing * .2f * MathF.Cos(beat) : motion == Motion.Feed ? Keyed([0, 6, 10, 4, -4, -8, -4, 0], phase) : Keyed([0, 14, 18, 18, 2, -14, -16, -10], phase + who * .25f),
            Breath = goes ? 0 : .025f * MathF.Sin(a),
            Gape = motion == Motion.Feed ? 7 * Keyed([0, 1, 0, 1, 0, 1, 0, 1], phase) : 0, Lifts = .4f,
            Roll = goes ? 2.5f * MathF.Sin(beat) : 0,
            Tongue = s == Species.Monitor ? motion == Motion.Feed ? 0 : Keyed([0, 0, 1, .5f, 1, 0, 0, 0], phase) : 0,
            Feet = new Tread[4]
        };
        for (int i = 0; i < 4; i++)
        {
            Limb l = i < 2 ? f.Fore : f.Rear;
            int sign = i % 2 == 0 ? 1 : -1;
            float joint = (l.S - 1.5f) * f.Trunk + l.Ahead, flat = l.Thin * .62f;
            Tread t = new() { Ball = new Vector3(sign * l.Out, flat, joint), Way = i < 2 ? 18 : 30 };
            if (goes)
            {
                // The left foot in front goes with the right one behind.
                var (ahead, through, stance) = Limbs.Step(phase + (i is 0 or 3 ? 0 : .5f), stride, down);
                float lift = MathF.Sin(MathF.PI * through);
                t.Ball += new Vector3(sign * lift * l.Out * .10f, lift * l.Lower * (run ? .50f : .36f), ahead);
                t.Heel = through > 0 ? 38 * (1 - through) * (1 - through) : 34 * Smooth(.55f, 1, stance);
            }
            else t.Ball.Z += (who * 7 + i * 5) % 3 * .1f * l.Upper - .1f * l.Upper;
            p.Feet[i] = t;
        }
        return p;
    }

    /// <summary>A crocodile that lies on the bank with its mouth open, or swims with its eyes and its back out of the water.</summary>
    private static Crawl Basking(Reptile f, int who, Motion motion, float phase)
    {
        float a = MathF.Tau * phase;
        bool swims = motion == Motion.Swim;
        float rest = who % 2 == 0 ? 1 : -1;
        var p = new Crawl
        {
            Way = x => swims
                ? x < 1 ? Mix(5, 34, MathF.Pow(1 - x, .8f)) * MathF.Cos(a - MathF.Tau * .85f * (1 - x)) : 5 * MathF.Cos(a + (x - 1) * 2.2f) * (x > 2 ? 1 - .7f * (x - 2) : 1)
                : x < 1 ? rest * (1 - x) * (46 + 2 * MathF.Sin(a)) : x > 2 ? rest * (x - 2) * 7 : 0,
            High = x =>
            {
                var (_, top, low) = Radii(f, MathF.Min(x, 3));
                if (!swims) return x > 2.5f ? Mix(low, f.Jaw[1].Low + f.Body[^2].Low, Smooth(2.5f, 3, x)) : low;
                return x > 2 ? Mix(-top * .54f, -Radii(f, f.Eye.S).Top * .55f, Smooth(2, 3, x)) : -top * (x < 1 ? .80f - .26f * x : .54f);
            },
            Pitch = swims ? 1 : 0, Lifts = 1,
            Breath = swims ? 0 : .02f * MathF.Sin(a),
            Gape = swims || who > 1 ? 0 : Keyed([3, 6, 16, 22, 24, 24, 23, 10], phase),
            Feet = new Tread[4]
        };
        for (int i = 0; i < 4; i++)
        {
            Limb l = i < 2 ? f.Fore : f.Rear;
            int sign = i % 2 == 0 ? 1 : -1;
            float joint = (l.S - 1.5f) * f.Trunk;
            p.Feet[i] = swims
                // Held back along the flanks.
                ? new() { Ball = new(sign * (Radii(f, l.S).Half + l.Thick * .5f), p.High(l.S) - l.Lower * (i < 2 ? .55f : .45f) + .01f * MathF.Sin(a + i), joint - l.Upper * .5f - l.Lower * .55f), Way = 176, Trailing = true }
                : new() { Ball = new(sign * l.Out * (i < 2 ? 1.12f : 1.16f), l.Thin * .62f, joint + (i < 2 ? l.Lower * .55f : l.Foot * .4f)), Way = i < 2 ? 34 : 38 };
        }
        return p;
    }
}
