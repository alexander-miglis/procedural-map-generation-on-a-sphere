using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

public enum CaveKind
{
    /// <summary>A cleft in a rock face or a steep hillside.</summary>
    Hillside,
    /// <summary>Cut by the waves at the foot of a sea cliff. The sea runs into it.</summary>
    SeaCave,
    /// <summary>In the wall of a river's valley.</summary>
    Gorge,
    /// <summary>Dissolved out of limestone: dripstone, halls and pools.</summary>
    Limestone,
    /// <summary>The same country where it is flat: a hollow whose floor has fallen in, with a way down.</summary>
    Sinkhole,
    /// <summary>The empty bed of an old lava stream on a volcano: long, smooth and even.</summary>
    LavaTube
}

/// <summary>A cave as the world knows it: where to find it and what to expect.</summary>
/// <param name="Id">The same for the same cave in every session.</param>
/// <param name="Kind">How it came to be.</param>
/// <param name="Mouth">Middle of its threshold, a unit vector.</param>
/// <param name="Level">Height of the threshold above the sea, metres. A sea cave's lies under water.</param>
/// <param name="Heading">The way in, radians clockwise from north.</param>
/// <param name="Width">Of the mouth, metres.</param>
/// <param name="Height">Of the mouth, metres.</param>
/// <param name="Length">Of the passage from the mouth to its far end, metres.</param>
public sealed record Cave(long Id, CaveKind Kind, Vec3 Mouth, double Level, double Heading, double Width, double Height, double Length)
{
    /// <summary>What it looks like inside.</summary>
    public required CavePlan Plan { get; init; }

    public double LatitudeDegrees => Mouth.Latitude * 180 / Math.PI;
    public double LongitudeDegrees => Mouth.Longitude * 180 / Math.PI;
    public double HeadingDegrees => Heading * 180 / Math.PI;

    /// <summary>The way in, to the right of it, and up, as unit vectors. The plan is drawn on these.</summary>
    public (Vec3 Right, Vec3 Up, Vec3 In) Axes()
    {
        Vec3.TangentFrame(Mouth, out Vec3 east, out Vec3 north);
        Vec3 into = north * Math.Cos(Heading) + east * Math.Sin(Heading);
        return (east * Math.Cos(Heading) - north * Math.Sin(Heading), Mouth, into);
    }

    /// <summary>A point of the ground as (right, in) metres from the threshold.</summary>
    public (double X, double Z) ToPlan(Vec3 p)
    {
        var (right, _, into) = Axes();
        double k = Geo.Radius / Math.Max(p.Dot(Mouth), 1e-3);
        return (p.Dot(right) * k, p.Dot(into) * k);
    }

    public Vec3 ToWorld(double x, double z)
    {
        var (right, up, into) = Axes();
        return (up + (right * x + into * z) / Geo.Radius).Normalized();
    }
}

/// <summary>One step of the passage. Metres, on the cave's own axes, heights from the threshold.</summary>
public readonly record struct Station(double X, double Z, double Floor, double Half, double Height, double Along);

/// <summary>A chamber: half an egg standing on its floor.</summary>
public readonly record struct Hall(double X, double Z, double Floor, double RadiusX, double RadiusZ, double Height);

/// <summary>Standing water around a point, or with no radius, wherever the cave is lower than its level.</summary>
public readonly record struct Pool(double X, double Z, double Radius, double Level);

/// <summary>
/// The inside of a cave as numbers: a passage of stations a metre apart, halls, and water. Where the
/// passage runs straight behind the mouth is also where the drawn ground is cut away.
/// </summary>
public sealed class CavePlan
{
    public required CaveKind Kind { get; init; }
    public required int Seed { get; init; }
    public required Station[] Way { get; init; }
    public required Hall[] Halls { get; init; }
    public required Pool[] Pools { get; init; }

    /// <summary>The mouth: half its width, its height, and how the floor falls away going in, rise over run.</summary>
    public required double Half { get; init; }
    public required double Height { get; init; }
    public required double Slant { get; init; }

    /// <summary>The stretch of the way in, metres along it, over which the ground may have to be cut.</summary>
    public required double CutFrom { get; init; }
    public required double CutTo { get; init; }

    /// <summary>A hollow in level ground around the way in: how far in its middle is, its radius and its depth.</summary>
    public double BowlAt { get; init; }
    public double BowlRadius { get; init; }
    public double BowlDepth { get; init; }

    /// <summary>The rock of the cave stands in for the ground around the mouth: how far, and about which point of the way in.</summary>
    public required double Collar { get; init; }
    public required double CollarAt { get; init; }

    /// <summary>Thinnest roof over the passage, metres, where it has left the daylight.</summary>
    public required double Cover { get; init; }

    /// <summary>The drawn ground around the mouth, heights from the threshold.</summary>
    public required GroundPatch Ground { get; init; }

    public double Length => Way[^1].Along;
}

/// <summary>Heights of the drawn ground on a cave's own axes, a square grid about the threshold.</summary>
public sealed class GroundPatch
{
    public readonly double Reach, Step;
    private readonly float[] _heights;
    private readonly int _side;

    public GroundPatch(double reach, double step, Func<double, double, double> ground)
    {
        Reach = reach;
        Step = step;
        _side = (int)Math.Ceiling(2 * reach / step) + 1;
        _heights = new float[_side * _side];
        Parallel.For(0, _side, j =>
        {
            for (int i = 0; i < _side; i++) _heights[j * _side + i] = (float)ground(-reach + i * step, -reach + j * step);
        });
    }

    private GroundPatch(GroundPatch of, float[] heights) => (Reach, Step, _side, _heights) = (of.Reach, of.Step, of._side, heights);

    /// <summary>
    /// The same ground with every cleft narrower than twice the radius filled and the teeth of its
    /// edges rounded. Open slopes stay as they are.
    /// </summary>
    public GroundPatch Filled(double radius)
    {
        int n = (int)Math.Round(radius / Step);
        float[] Pass(float[] from, bool rows, Func<float, float, float> take, float start, int reach)
        {
            var to = new float[from.Length];
            for (int j = 0; j < _side; j++)
                for (int i = 0; i < _side; i++)
                {
                    float v = start;
                    for (int k = -reach; k <= reach; k++)
                        v = take(v, rows ? from[j * _side + Math.Clamp(i + k, 0, _side - 1)] : from[Math.Clamp(j + k, 0, _side - 1) * _side + i]);
                    to[j * _side + i] = v;
                }
            return to;
        }
        float[] h = _heights;
        foreach (bool rows in new[] { true, false }) h = Pass(h, rows, Math.Max, float.MinValue, n);
        foreach (bool rows in new[] { true, false }) h = Pass(h, rows, Math.Min, float.MaxValue, n);
        foreach (bool rows in new[] { true, false }) h = Pass(h, rows, (sum, next) => sum + next / 3, 0, 1);
        return new GroundPatch(this, h);
    }

    /// <summary>Rise over run at a point, the steepest there is within a couple of metres.</summary>
    public double Steepness(double x, double z)
    {
        double gx = Math.Abs(At(x + 2, z) - At(x - 2, z)), gz = Math.Abs(At(x, z + 2) - At(x, z - 2));
        return Math.Sqrt(gx * gx + gz * gz) / 4;
    }

    public double At(double x, double z)
    {
        double u = Math.Clamp((x + Reach) / Step, 0, _side - 1.001), v = Math.Clamp((z + Reach) / Step, 0, _side - 1.001);
        int i = (int)u, j = (int)v;
        double fu = u - i, fv = v - j;
        float a = _heights[j * _side + i], b = _heights[j * _side + i + 1], c = _heights[(j + 1) * _side + i], d = _heights[(j + 1) * _side + i + 1];
        return (a + (b - a) * fu) * (1 - fv) + (c + (d - c) * fu) * fv;
    }
}
